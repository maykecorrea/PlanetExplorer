#!/usr/bin/env python3
"""
Planet Discover — Fase 6: Selva Venenosa de Vyr (Cap. VI · A Flor Dentro do Veneno)
Master AAA 3D Asset & PBR Texture Pipeline (Blender 4.0.2 -> Unity 6 URP)

Produces:
  - 7 Seamless 1024x1024 PBR Texture Sets (28 PNGs: _albedo, _normal, _metallic, _emissive)
    in Game/Assets/Resources/Models/SelvaVyr/Textures/
  - 33 Exclusive AAA 3D Models (.fbx) in Game/Assets/Resources/Models/SelvaVyr/{Bosses,NPCs,Architecture,Flora,Props}/
  - Deterministic Unity .meta files for all folders, textures (textureType: 1 on _normal.png) & FBX files
  - Cycles Studio QA Renders (4 labeled contact sheets, 3 hero close-ups, 1 assembled Phase 6 diorama)
  - Full headless FBX re-import & GUID collision verifier

Usage:
  blender --background --python BlenderSource/Scripts/build_phase6_vyr_assets.py -- --all
  blender --background --python BlenderSource/Scripts/build_phase6_vyr_assets.py -- --textures
  blender --background --python BlenderSource/Scripts/build_phase6_vyr_assets.py -- --build [--only id1,id2]
  blender --background --python BlenderSource/Scripts/build_phase6_vyr_assets.py -- --render
  blender --background --python BlenderSource/Scripts/build_phase6_vyr_assets.py -- --verify
"""

import os
import sys
import math
import glob
import time
import random
import hashlib
import argparse
from math import sin, cos, pi, sqrt, atan2

# Ensure PIL & numpy are importable inside Blender 4.0.2 Python
if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

# ==============================================================================
# 1. PATHS & CONSTANTS
# ==============================================================================

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game", "Assets")
VYR_ROOT = os.path.join(ASSETS_ROOT, "Resources", "Models", "SelvaVyr")
TEX_DIR = os.path.join(VYR_ROOT, "Textures")
QA_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/phase6_vyr"
SRC_IMG_DIR = "/home/antigravity/.gemini/jetski/brain/39147690f5875f04fffa60098fab234b"

TEXTURE_SPECS = [
    ("tex_vyr_biolum_bark",     "vyr_biolum_bark_*.jpg"),
    ("tex_vyr_petal_glow",      "vyr_petal_glow_*.jpg"),
    ("tex_vyr_toxic_moss",      "vyr_toxic_moss_*.jpg"),
    ("tex_vyr_dragon_scale",    "vyr_dragon_scale_*.jpg"),
    ("tex_vyr_alchemist_brass", "vyr_alchemist_brass_*.jpg"),
    ("tex_vyr_chitin_venom",    "vyr_chitin_venom_*.jpg"),
    ("tex_vyr_resin_crystal",   "vyr_resin_crystal_*.jpg"),
]

# ==============================================================================
# 2. DETERMINISTIC UNITY .META GENERATORS
# ==============================================================================

def deterministic_guid(abs_path: str) -> str:
    rel_path = os.path.relpath(abs_path, ASSETS_ROOT).replace("\\", "/")
    return hashlib.md5(f"pd_f6_aaa_v1:{rel_path}".encode("utf-8")).hexdigest()


def write_folder_meta(folder_path: str):
    meta_path = folder_path.rstrip("/\\") + ".meta"
    guid = deterministic_guid(folder_path)
    content = (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_texture_meta(png_path: str, is_normal: bool = False, is_srgb: bool = True, max_size: int = 1024):
    meta_path = png_path + ".meta"
    guid = deterministic_guid(png_path)
    tex_type = 1 if is_normal else 0
    srgb_val = 0 if (is_normal or not is_srgb) else 1
    content = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {srgb_val}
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
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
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
"""
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_fbx_meta(fbx_path: str):
    meta_path = fbx_path + ".meta"
    guid = deterministic_guid(fbx_path)
    content = f"""fileFormatVersion: 2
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
    meshCompression: 1
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 1
    importLights: 1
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
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def ensure_directories_and_metas():
    os.makedirs(VYR_ROOT, exist_ok=True)
    write_folder_meta(VYR_ROOT)
    for sub in ("Textures", "Bosses", "NPCs", "Architecture", "Flora", "Props"):
        p = os.path.join(VYR_ROOT, sub)
        os.makedirs(p, exist_ok=True)
        write_folder_meta(p)
    os.makedirs(QA_DIR, exist_ok=True)


# ==============================================================================
# 3. PBR TEXTURE PIPELINE (1024x1024 Albedo -> Normal / Metallic-Smoothness / Emissive)
# ==============================================================================

def _sobel_normal(height: np.ndarray, strength: float = 3.2) -> np.ndarray:
    """Compute tileable tangent-space OpenGL (+Y up) normal map from float32 height in [0,1]."""
    # Wrap-padded Scharr/Sobel filter at fine + medium scale for crisp AAA relief
    h = height.astype(np.float32)

    def scharr_grad(arr):
        tl = np.roll(np.roll(arr, 1, axis=0), 1, axis=1)
        t  = np.roll(arr, 1, axis=0)
        tr = np.roll(np.roll(arr, 1, axis=0), -1, axis=1)
        l  = np.roll(arr, 1, axis=1)
        r  = np.roll(arr, -1, axis=1)
        bl = np.roll(np.roll(arr, -1, axis=0), 1, axis=1)
        b  = np.roll(arr, -1, axis=0)
        br = np.roll(np.roll(arr, -1, axis=0), -1, axis=1)
        gx = (3.0 * tr + 10.0 * r + 3.0 * br - 3.0 * tl - 10.0 * l - 3.0 * bl) / 32.0
        gy = (3.0 * bl + 10.0 * b + 3.0 * br - 3.0 * tl - 10.0 * t - 3.0 * tr) / 32.0
        return gx, gy

    gx1, gy1 = scharr_grad(h)
    # 2-step broader blur pass for macro form
    h_med = (
        h * 0.25
        + (np.roll(h, 2, 0) + np.roll(h, -2, 0) + np.roll(h, 2, 1) + np.roll(h, -2, 1)) * 0.125
        + (np.roll(np.roll(h, 2, 0), 2, 1) + np.roll(np.roll(h, -2, 0), 2, 1)
           + np.roll(np.roll(h, 2, 0), -2, 1) + np.roll(np.roll(h, -2, 0), -2, 1)) * 0.0625
    )
    gx2, gy2 = scharr_grad(h_med)

    gx = gx1 * 0.65 + gx2 * 0.55
    gy = gy1 * 0.65 + gy2 * 0.55

    nx = -gx * strength
    ny =  gy * strength
    nz = np.ones_like(nx)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len

    out = np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5], axis=-1)
    return np.clip(out * 255.0, 0, 255).astype(np.uint8)


def _derive_pbr_maps(tex_name: str, rgb_u8: np.ndarray):
    """Derive material-specific Normal, Metallic(RGBA with Smoothness in A), and Emissive maps."""
    rgb = rgb_u8.astype(np.float32) / 255.0
    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = np.where(mx > 1e-4, (mx - mn) / (mx + 1e-4), 0.0)

    if tex_name == "tex_vyr_biolum_bark":
        # Glowing sap veins (turquoise/emerald or warm gold) are recessed crevices
        teal_mask = np.clip(((g - r * 1.05) * 3.0 + (b - r * 0.9) * 1.5) * np.clip(mx * 2.2 - 0.35, 0, 1), 0, 1)
        gold_mask = np.clip(((r - b * 1.65) * 2.4) * np.clip(g - b * 1.1, 0, 1) * np.clip(r * 2.5 - 0.7, 0, 1) * 4.0, 0, 1)
        glow_mask = np.clip(np.maximum(teal_mask, gold_mask), 0, 1)
        height = np.clip(lum * 1.15 - glow_mask * 0.45, 0, 1)
        normal = _sobel_normal(height, strength=4.2)
        metallic = np.clip(0.04 + gold_mask * 0.28, 0, 1)
        smoothness = np.clip(0.20 + glow_mask * 0.48 + lum * 0.12, 0, 1)
        emissive = rgb * (glow_mask[:, :, None] ** 1.15) * 1.55

    elif tex_name == "tex_vyr_petal_glow":
        # Silky orchid petals with glowing cyan/gold veins and bright violet/cyan spores
        spore_mask = np.clip((mx - 0.52) * 2.6 * np.clip(sat * 1.8, 0.25, 1.0), 0, 1)
        vein_gold = np.clip((r - b * 0.95) * 2.2 * np.clip(g * 1.6 - 0.3, 0, 1), 0, 1)
        glow_mask = np.clip(np.maximum(spore_mask, vein_gold) + 0.22 * sat * mx, 0, 1)
        height = np.clip(lum * 0.85 + vein_gold * 0.22, 0, 1)
        normal = _sobel_normal(height, strength=2.6)
        metallic = np.clip(0.06 + vein_gold * 0.32, 0, 1)
        smoothness = np.clip(0.42 + lum * 0.28 + spore_mask * 0.20, 0, 1)
        emissive = rgb * (0.18 + glow_mask[:, :, None] * 1.25)

    elif tex_name == "tex_vyr_toxic_moss":
        # Wet dark basalt rock + vivid toxic violet lichen + neon emerald glowing spore dots
        violet_mask = np.clip(((r - g * 1.12) * 3.2 + (b - g * 1.08) * 3.0) * np.clip(mx * 2.0 - 0.35, 0, 1), 0, 1)
        neon_green = np.clip((g - r * 1.22) * 3.4 * np.clip(g * 2.2 - 0.72, 0, 1), 0, 1)
        glow_mask = np.clip(np.maximum(violet_mask, neon_green), 0, 1)
        rock_mask = np.clip(1.0 - sat * 2.4, 0, 1)
        height = np.clip(lum * 1.25 + rock_mask * 0.12, 0, 1)
        normal = _sobel_normal(height, strength=4.5)
        metallic = np.clip(0.05 + rock_mask * 0.08, 0, 1)
        smoothness = np.clip(0.22 + rock_mask * 0.36 + glow_mask * 0.25, 0, 1)
        emissive = rgb * (glow_mask[:, :, None] ** 1.1) * 1.50

    elif tex_name == "tex_vyr_dragon_scale":
        # Pearlescent ivory scales + brushed gold filigree rims + turquoise stained-glass seams
        teal_mask = np.clip(((g - r * 1.06) * 4.0 + (b - r * 0.92) * 2.5) * np.clip(sat * 2.6 - 0.35, 0, 1), 0, 1)
        gold_mask = np.clip(((r - b * 1.28) * 3.0) * np.clip(1.0 - np.abs(lum - 0.52) * 2.5, 0, 1) * np.clip(sat * 2.5 - 0.25, 0, 1), 0, 1)
        pearl_mask = np.clip((lum - 0.62) * 2.8 * (1.0 - sat * 2.5), 0, 1)
        height = np.clip(lum * 1.1 - teal_mask * 0.35 + gold_mask * 0.18, 0, 1)
        normal = _sobel_normal(height, strength=3.4)
        metallic = np.clip(0.14 + gold_mask * 0.76, 0, 1)
        smoothness = np.clip(0.68 + pearl_mask * 0.22 + teal_mask * 0.15, 0, 1)
        emissive = rgb * (teal_mask[:, :, None] * 1.45 + gold_mask[:, :, None] * 0.16 + pearl_mask[:, :, None] * 0.06)

    elif tex_name == "tex_vyr_alchemist_brass":
        # Riveted blackened iron + tarnished brass + blazing magma-orange & toxic neon-green cracks
        orange_mask = np.clip(((r - b * 2.1) * 2.2) * np.clip((r - g * 1.15) * 3.0, 0, 1) * np.clip(r * 2.2 - 0.9, 0, 1), 0, 1)
        acid_mask = np.clip(((g - r * 1.15) * 3.5) * np.clip((g - b * 1.35) * 2.5, 0, 1) * np.clip(g * 2.4 - 0.65, 0, 1), 0, 1)
        glow_mask = np.clip(np.maximum(orange_mask, acid_mask), 0, 1)
        brass_mask = np.clip((r - b * 1.22) * 2.5 * (1.0 - glow_mask), 0, 1)
        height = np.clip(lum * 1.05 - glow_mask * 0.55, 0, 1)
        normal = _sobel_normal(height, strength=4.0)
        metallic = np.clip((0.76 + brass_mask * 0.18) * (1.0 - glow_mask * 0.92), 0, 1)
        smoothness = np.clip(0.45 + brass_mask * 0.22 + glow_mask * 0.32, 0, 1)
        emissive = rgb * (glow_mask[:, :, None] ** 0.95) * 1.85

    elif tex_name == "tex_vyr_chitin_venom":
        # Glossy dark emerald chitin plates + electric neon-green and neon-violet venom seams
        green_venom = np.clip(((g - r * 1.16) * 3.4) * np.clip(g * 2.3 - 0.62, 0, 1) * np.clip(sat * 2.2 - 0.45, 0, 1), 0, 1)
        violet_venom = np.clip(((b - g * 1.12) * 3.4 + (r - g * 1.04) * 2.0) * np.clip(b * 2.2 - 0.65, 0, 1), 0, 1)
        glow_mask = np.clip(np.maximum(green_venom, violet_venom), 0, 1)
        height = np.clip(lum * 1.1 - glow_mask * 0.48, 0, 1)
        normal = _sobel_normal(height, strength=3.8)
        metallic = np.clip(0.26 * (1.0 - glow_mask * 0.7), 0, 1)
        smoothness = np.clip(0.64 + lum * 0.16 + glow_mask * 0.24, 0, 1)
        emissive = rgb * (glow_mask[:, :, None] ** 1.05) * 1.65

    else:  # tex_vyr_resin_crystal
        # Faceted translucent amber-emerald resin crystal with glowing turquoise root filaments & gold veins
        cyan_root = np.clip(((g - r * 1.05) * 3.2 + (b - r * 0.95) * 2.5) * np.clip(g * 2.0 - 0.6, 0, 1), 0, 1)
        gold_vein = np.clip(((r - b * 1.85) * 2.2) * np.clip(lum * 2.1 - 0.85, 0, 1), 0, 1)
        glow_mask = np.clip(np.maximum(cyan_root, gold_vein), 0, 1)
        height = np.clip(lum * 0.95 + gold_vein * 0.15, 0, 1)
        normal = _sobel_normal(height, strength=3.0)
        metallic = np.clip(0.12 + gold_vein * 0.58, 0, 1)
        smoothness = np.clip(0.82 + lum * 0.14, 0, 1)
        emissive = rgb * (0.24 + glow_mask[:, :, None] * 1.35)

    # Slight smooth bloom on emissive for lush organic glow
    em_u8 = np.clip(emissive * 255.0, 0, 255).astype(np.uint8)
    em_img = Image.fromarray(em_u8, mode="RGB")
    em_blur = em_img.filter(ImageFilter.GaussianBlur(radius=1.5))
    em_arr = np.clip(em_u8.astype(np.float32) * 0.82 + np.asarray(em_blur, dtype=np.float32) * 0.42, 0, 255).astype(np.uint8)

    met_u8 = np.clip(metallic * 255.0, 0, 255).astype(np.uint8)
    smo_u8 = np.clip(smoothness * 255.0, 0, 255).astype(np.uint8)
    metallic_rgba = np.stack([met_u8, met_u8, met_u8, smo_u8], axis=-1)

    return normal, metallic_rgba, em_arr


def generate_all_pbr_textures():
    """Convert the 7 generated base textures into 7 complete 1024x1024 PBR sets + Unity .meta files."""
    ensure_directories_and_metas()
    print("=== [STEP 1] Generating 7 AAA PBR 1K Texture Sets (28 PNGs + .meta) ===", flush=True)
    preview_rows = []

    for tex_name, pattern in TEXTURE_SPECS:
        matches = sorted(glob.glob(os.path.join(SRC_IMG_DIR, pattern)))
        if not matches:
            raise FileNotFoundError(f"Missing generated base texture matching {pattern} in {SRC_IMG_DIR}")
        src_path = matches[-1]
        im = Image.open(src_path).convert("RGB").resize((1024, 1024), Image.LANCZOS)
        albedo_arr = np.asarray(im, dtype=np.uint8)
        normal_arr, metallic_rgba, emissive_arr = _derive_pbr_maps(tex_name, albedo_arr)

        p_alb = os.path.join(TEX_DIR, f"{tex_name}_albedo.png")
        p_nrm = os.path.join(TEX_DIR, f"{tex_name}_normal.png")
        p_met = os.path.join(TEX_DIR, f"{tex_name}_metallic.png")
        p_emi = os.path.join(TEX_DIR, f"{tex_name}_emissive.png")

        Image.fromarray(albedo_arr, "RGB").save(p_alb, optimize=True)
        Image.fromarray(normal_arr, "RGB").save(p_nrm, optimize=True)
        Image.fromarray(metallic_rgba, "RGBA").save(p_met, optimize=True)
        Image.fromarray(emissive_arr, "RGB").save(p_emi, optimize=True)

        write_texture_meta(p_alb, is_normal=False, is_srgb=True, max_size=1024)
        write_texture_meta(p_nrm, is_normal=True,  is_srgb=False, max_size=1024)
        write_texture_meta(p_met, is_normal=False, is_srgb=False, max_size=1024)
        write_texture_meta(p_emi, is_normal=False, is_srgb=True, max_size=1024)

        print(f"  [OK] {tex_name}: albedo/normal/metallic/emissive 1024x1024 + .meta", flush=True)
        # Collect 220x220 thumbnails for QA preview strip
        s = 220
        row_imgs = [
            Image.fromarray(albedo_arr, "RGB").resize((s, s), Image.LANCZOS),
            Image.fromarray(normal_arr, "RGB").resize((s, s), Image.LANCZOS),
            Image.fromarray(metallic_rgba[:, :, 0], "L").convert("RGB").resize((s, s), Image.LANCZOS),
            Image.fromarray(emissive_arr, "RGB").resize((s, s), Image.LANCZOS),
        ]
        preview_rows.append((tex_name, row_imgs))

    # Compose PBR preview sheet
    s = 220
    pad = 12
    lbl_w = 240
    header_h = 44
    W = lbl_w + 4 * (s + pad) + pad
    H = header_h + len(preview_rows) * (s + pad) + pad
    sheet = Image.new("RGB", (W, H), (16, 20, 24))
    draw = ImageDraw.Draw(sheet)
    cols = ["ALBEDO (sRGB)", "NORMAL (Tangent)", "METALLIC (R)", "EMISSIVE (HDR)"]
    for ci, cname in enumerate(cols):
        draw.text((lbl_w + ci * (s + pad) + 12, 14), cname, fill=(140, 235, 210))
    for ri, (tname, rimgs) in enumerate(preview_rows):
        y = header_h + ri * (s + pad)
        draw.text((14, y + s // 2 - 8), tname, fill=(230, 240, 245))
        for ci, thumb in enumerate(rimgs):
            sheet.paste(thumb, (lbl_w + ci * (s + pad), y))
    prev_path = os.path.join(QA_DIR, "preview_pbr_textures.png")
    sheet.save(prev_path)
    print(f"  [PREVIEW] Saved {prev_path}", flush=True)


# ==============================================================================
# 4. PBR MATERIAL LIBRARY & FBX EXPORTER (Blender 4.0.2 -> Unity 6 URP)
# ==============================================================================

# Every material directly connects Image Texture -> Principled BSDF so Blender's
# FBX exporter preserves ALL 4 relative PBR texture links cleanly into Unity!
MAT_PRESETS = {
    # key: (texture_base_name, roughness, coat_weight, emission_strength, normal_strength)
    "bark_ancient":     ("tex_vyr_biolum_bark",     0.78, 0.00, 1.30, 1.15),
    "bark_luminous":    ("tex_vyr_biolum_bark",     0.64, 0.00, 2.60, 1.20),
    "bark_scorched":    ("tex_vyr_biolum_bark",     0.86, 0.00, 1.80, 1.30),
    "petal_biolum":     ("tex_vyr_petal_glow",      0.36, 0.20, 1.50, 0.85),
    "petal_radiant":    ("tex_vyr_petal_glow",      0.28, 0.30, 2.80, 0.85),
    "moss_rock":        ("tex_vyr_toxic_moss",      0.82, 0.00, 1.15, 1.25),
    "moss_vivid":       ("tex_vyr_toxic_moss",      0.74, 0.00, 2.20, 1.20),
    "dragon_pearl":     ("tex_vyr_dragon_scale",    0.26, 0.45, 0.90, 0.95),
    "dragon_stained":   ("tex_vyr_dragon_scale",    0.20, 0.55, 2.10, 1.00),
    "brass_dredge":     ("tex_vyr_alchemist_brass", 0.38, 0.00, 1.40, 1.15),
    "brass_incendiary": ("tex_vyr_alchemist_brass", 0.32, 0.00, 3.40, 1.20),
    "chitin_dark":      ("tex_vyr_chitin_venom",    0.30, 0.35, 1.35, 1.10),
    "chitin_venom":     ("tex_vyr_chitin_venom",    0.24, 0.45, 2.90, 1.15),
    "crystal_resin":    ("tex_vyr_resin_crystal",   0.18, 0.55, 1.85, 0.90),
    "crystal_core":     ("tex_vyr_resin_crystal",   0.14, 0.65, 3.80, 0.80),
}

MAT_ORDER = list(MAT_PRESETS.keys())
MAT_IDX = {k: i for i, k in enumerate(MAT_ORDER)}


def clear_blender_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def build_material_bank():
    """Create all 15 PBR materials backed directly by the 7 1K texture sets in TEX_DIR."""
    img_cache = {}

    def load_img(filename, colorspace):
        if filename in img_cache:
            return img_cache[filename]
        p = os.path.join(TEX_DIR, filename)
        if not os.path.exists(p):
            raise FileNotFoundError(f"Missing PBR texture: {p}")
        img = bpy.data.images.load(p, check_existing=True)
        img.colorspace_settings.name = colorspace
        img_cache[filename] = img
        return img

    mats = []
    for key in MAT_ORDER:
        tex_base, rough, coat, em_str, nrm_str = MAT_PRESETS[key]
        mat = bpy.data.materials.new(name=f"MAT_Vyr_{key}")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()

        out = nt.nodes.new("ShaderNodeOutputMaterial")
        out.location = (500, 0)

        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.location = (180, 0)
        bsdf.inputs["Roughness"].default_value = rough
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = coat
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.55
        bsdf.inputs["Emission Strength"].default_value = em_str

        # Direct Image Texture -> Principled BSDF connections for 100% FBX fidelity
        t_alb = nt.nodes.new("ShaderNodeTexImage")
        t_alb.location = (-360, 260)
        t_alb.image = load_img(f"{tex_base}_albedo.png", "sRGB")
        nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

        t_met = nt.nodes.new("ShaderNodeTexImage")
        t_met.location = (-360, 0)
        t_met.image = load_img(f"{tex_base}_metallic.png", "Non-Color")
        nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])

        t_emi = nt.nodes.new("ShaderNodeTexImage")
        t_emi.location = (-360, -240)
        t_emi.image = load_img(f"{tex_base}_emissive.png", "sRGB")
        nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])

        t_nrm = nt.nodes.new("ShaderNodeTexImage")
        t_nrm.location = (-360, -500)
        t_nrm.image = load_img(f"{tex_base}_normal.png", "Non-Color")
        nrm_map = nt.nodes.new("ShaderNodeNormalMap")
        nrm_map.location = (-60, -480)
        nrm_map.inputs["Strength"].default_value = nrm_str
        nt.links.new(t_nrm.outputs["Color"], nrm_map.inputs["Color"])
        nt.links.new(nrm_map.outputs["Normal"], bsdf.inputs["Normal"])

        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        mats.append(mat)
    return mats


def ensure_clean_box_uvs(bm, uv_layer, tile_meters=2.0):
    """Fill clean triplanar box UVs for any face lacking valid explicit UVs."""
    inv = 1.0 / max(0.15, tile_meters)
    for f in bm.faces:
        # Check if explicit UVs already have non-zero spread
        us = [l[uv_layer].uv.x for l in f.loops]
        vs = [l[uv_layer].uv.y for l in f.loops]
        if (max(us) - min(us)) > 1e-4 or (max(vs) - min(vs)) > 1e-4:
            continue
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for l in f.loops:
            co = l.vert.co
            if az >= ax and az >= ay:
                l[uv_layer].uv = (co.x * inv, co.y * inv)
            elif ax >= ay:
                l[uv_layer].uv = (co.y * inv, co.z * inv)
            else:
                l[uv_layer].uv = (co.x * inv, co.z * inv)


def finalize_and_export_fbx(asset_id, rel_subpath, bm, target_h, max_horiz=None,
                            is_interactable=False, tile_uv=2.2, auto_smooth_deg=44.0):
    """Finalize bmesh -> clean grounded Blender mesh -> export Unity FBX + .meta."""
    uv_layer = bm.loops.layers.uv.verify()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ensure_clean_box_uvs(bm, uv_layer, tile_meters=tile_uv)

    # Center X/Y and ground min_Z = 0, then scale uniformly to target_h
    verts = list(bm.verts)
    if not verts:
        raise RuntimeError(f"Empty mesh for {asset_id}")
    xs = [v.co.x for v in verts]
    ys = [v.co.y for v in verts]
    zs = [v.co.z for v in verts]
    cx = 0.5 * (min(xs) + max(xs))
    cy = 0.5 * (min(ys) + max(ys))
    min_z = min(zs)
    cur_h = max(1e-4, max(zs) - min_z)
    cur_w = max(1e-4, max(max(xs) - min(xs), max(ys) - min(ys)))

    scale = target_h / cur_h
    if is_interactable and (cur_w * scale) > 23.0:
        scale = 23.0 / cur_w
    elif max_horiz is not None and (cur_w * scale) > max_horiz:
        scale = max_horiz / cur_w

    for v in verts:
        v.co.x = (v.co.x - cx) * scale
        v.co.y = (v.co.y - cy) * scale
        v.co.z = (v.co.z - min_z) * scale

    # Remap only actually used material slots so exported FBX stays ultra-clean
    used_indices = sorted({f.material_index for f in bm.faces})
    remap = {old_i: new_i for new_i, old_i in enumerate(used_indices)}
    for f in bm.faces:
        f.material_index = remap[f.material_index]

    clear_blender_scene()
    all_mats = build_material_bank()

    mesh = bpy.data.meshes.new(f"{asset_id}_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(auto_smooth_deg)

    for old_i in used_indices:
        mesh.materials.append(all_mats[old_i])

    obj = bpy.data.objects.new(asset_id, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    # Calculate exact triangulated stats
    tri_count = sum(max(1, len(p.vertices) - 2) for p in mesh.polygons)
    bbox = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    sx = max(p.x for p in bbox) - min(p.x for p in bbox)
    sy = max(p.y for p in bbox) - min(p.y for p in bbox)
    sz = max(p.z for p in bbox) - min(p.z for p in bbox)
    mz = min(p.z for p in bbox)

    fbx_path = os.path.join(VYR_ROOT, rel_subpath)
    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        path_mode="RELATIVE",
        embed_textures=False,
        bake_anim=False,
    )
    write_fbx_meta(fbx_path)
    fkb = os.path.getsize(fbx_path) / 1024.0
    flag = " [F]" if is_interactable else ""
    print(
        f"  [EXPORT]{flag} {asset_id:34s} | {tri_count:6d} tris | "
        f"{sx:5.2f} x {sy:5.2f} x {sz:5.2f} m | minZ={mz:+.4f} | mats={len(used_indices)} | {fkb:6.1f} KB",
        flush=True,
    )
    return {
        "id": asset_id,
        "path": rel_subpath,
        "tris": tri_count,
        "dims": (sx, sy, sz),
        "min_z": mz,
        "mats": len(used_indices),
        "kb": fkb,
        "interactable": is_interactable,
    }


# ==============================================================================
# 5. AAA PARAMETRIC BMESH GEOMETRY TOOLKIT
# ==============================================================================

def _v(x, y, z):
    return Vector((float(x), float(y), float(z)))


def catmull_rom_pts(ctrl_pts, steps_per_seg=6):
    """Smooth Catmull-Rom interpolation through 3D control points."""
    pts = [Vector(p) for p in ctrl_pts]
    if len(pts) < 2:
        return pts
    if len(pts) == 2:
        return [pts[0].lerp(pts[1], i / max(1, steps_per_seg)) for i in range(steps_per_seg + 1)]
    ext = [pts[0] + (pts[0] - pts[1])] + pts + [pts[-1] + (pts[-1] - pts[-2])]
    out = []
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
        n = steps_per_seg
        for s in range(n if i < len(ext) - 3 else n + 1):
            t = s / float(n)
            t2 = t * t
            t3 = t2 * t
            p = 0.5 * (
                (2.0 * p1)
                + (-p0 + p2) * t
                + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
                + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
            )
            out.append(p)
    return out


def interp_radii(ctrl_radii, total_pts):
    """Linearly interpolate a list of radii to match sampled curve length."""
    if len(ctrl_radii) == total_pts:
        return list(ctrl_radii)
    if len(ctrl_radii) == 1:
        return [float(ctrl_radii[0])] * total_pts
    out = []
    m = len(ctrl_radii) - 1
    for i in range(total_pts):
        u = (i / max(1, total_pts - 1)) * m
        idx = min(m - 1, int(u))
        frac = u - idx
        out.append(ctrl_radii[idx] * (1.0 - frac) + ctrl_radii[idx + 1] * frac)
    return out


def _ortho_frame(tangent: Vector):
    t = tangent.normalized()
    ref = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
    n = t.cross(ref).normalized()
    b = t.cross(n).normalized()
    return n, b


def add_swept_tube(bm, pts, radii, mat_key, segs=12, fluted_amp=0.0, fluted_freq=6,
                   twist=0.0, cap_start=True, cap_end=True, uv_v_scale=0.5,
                   ellip=(1.0, 1.0), smooth=True, ring_bulge=None):
    """
    Parallel-transport (Bishop frame) swept 3D tube with tapering, radial bark/hose fluting,
    optional spiral twist, elliptical cross-section, and clean cylindrical UVs.
    """
    uv_layer = bm.loops.layers.uv.verify()
    mat_i = MAT_IDX[mat_key] if isinstance(mat_key, str) else mat_key
    p_list = [Vector(p) for p in pts]
    n_pts = len(p_list)
    if n_pts < 2:
        return
    r_list = interp_radii(radii if isinstance(radii, (list, tuple)) else [radii], n_pts)

    # Compute tangents and parallel-transported Bishop frames
    tans = []
    for i in range(n_pts):
        if i == 0:
            t = p_list[1] - p_list[0]
        elif i == n_pts - 1:
            t = p_list[-1] - p_list[-2]
        else:
            t = p_list[i + 1] - p_list[i - 1]
        if t.length < 1e-6:
            t = Vector((0, 0, 1))
        tans.append(t.normalized())

    n_vec, b_vec = _ortho_frame(tans[0])
    frames = [(n_vec, b_vec)]
    for i in range(1, n_pts):
        prev_t = tans[i - 1]
        cur_t = tans[i]
        axis = prev_t.cross(cur_t)
        if axis.length > 1e-6:
            ang = math.acos(max(-1.0, min(1.0, prev_t.dot(cur_t))))
            rot = Matrix.Rotation(ang, 3, axis.normalized())
            n_vec = (rot @ n_vec).normalized()
        n_vec = (n_vec - cur_t * n_vec.dot(cur_t))
        if n_vec.length < 1e-6:
            n_vec, b_vec = _ortho_frame(cur_t)
        else:
            n_vec.normalize()
            b_vec = cur_t.cross(n_vec).normalized()
        frames.append((n_vec, b_vec))

    # Cumulative arc length for proportional V coordinates
    arc = [0.0]
    for i in range(1, n_pts):
        arc.append(arc[-1] + (p_list[i] - p_list[i - 1]).length)

    rings = []
    for i in range(n_pts):
        u_t = i / max(1, n_pts - 1)
        rad = max(0.002, r_list[i])
        if ring_bulge is not None:
            rad *= ring_bulge(u_t)
        nv, bv = frames[i]
        ang_off = twist * u_t
        ring = []
        for s in range(segs):
            a = (2.0 * pi * s) / segs
            flute = 1.0 + fluted_amp * sin(fluted_freq * a + twist * u_t * 1.5)
            ca = cos(a + ang_off) * ellip[0] * flute
            sa = sin(a + ang_off) * ellip[1] * flute
            pos = p_list[i] + (nv * ca + bv * sa) * rad
            ring.append(bm.verts.new(pos))
        rings.append(ring)

    for i in range(n_pts - 1):
        v0 = arc[i] * uv_v_scale
        v1 = arc[i + 1] * uv_v_scale
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            u0 = s / float(segs)
            u1 = (s + 1) / float(segs)
            try:
                f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.material_index = mat_i
                f.smooth = smooth
                uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
                for lp, uv in zip(f.loops, uvs):
                    lp[uv_layer].uv = uv
            except ValueError:
                pass

    if cap_start:
        c0 = bm.verts.new(p_list[0])
        r0 = rings[0]
        for s in range(segs):
            sn = (s + 1) % segs
            try:
                f = bm.faces.new((c0, r0[sn], r0[s]))
                f.material_index = mat_i
                f.smooth = smooth
                for lp, uv in zip(f.loops, [(0.5, 0.5), (0.5 + 0.4 * cos(2 * pi * sn / segs), 0.5 + 0.4 * sin(2 * pi * sn / segs)), (0.5 + 0.4 * cos(2 * pi * s / segs), 0.5 + 0.4 * sin(2 * pi * s / segs))]):
                    lp[uv_layer].uv = uv
            except ValueError:
                pass

    if cap_end:
        c1 = bm.verts.new(p_list[-1])
        r1 = rings[-1]
        for s in range(segs):
            sn = (s + 1) % segs
            try:
                f = bm.faces.new((c1, r1[s], r1[sn]))
                f.material_index = mat_i
                f.smooth = smooth
                for lp, uv in zip(f.loops, [(0.5, 0.5), (0.5 + 0.4 * cos(2 * pi * s / segs), 0.5 + 0.4 * sin(2 * pi * s / segs)), (0.5 + 0.4 * cos(2 * pi * sn / segs), 0.5 + 0.4 * sin(2 * pi * sn / segs))]):
                    lp[uv_layer].uv = uv
            except ValueError:
                pass


def add_sculpted_petal(bm, origin, direction, up_hint, length, width, thickness,
                       cup=0.22, curl=0.35, tip_sharp=1.3, ruffle_amp=0.04,
                       ruffle_freq=5.0, mat_key="petal_radiant", u_segs=8, v_segs=12,
                       midrib_amp=0.05):
    """
    True 3D double-sided sculpted organic petal/leaf/cape-blade with cupped cross-section,
    graceful recurved tip, raised central midrib, ruffled margins, and crisp 0..1 UVs.
    """
    uv_layer = bm.loops.layers.uv.verify()
    mat_i = MAT_IDX[mat_key] if isinstance(mat_key, str) else mat_key
    orig = Vector(origin)
    fwd = Vector(direction).normalized()
    up = Vector(up_hint)
    side = fwd.cross(up)
    if side.length < 1e-5:
        side = fwd.cross(Vector((1, 0, 0)))
    side.normalize()
    up = side.cross(fwd).normalized()

    top_grid = []
    bot_grid = []
    for iv in range(v_segs + 1):
        v = iv / float(v_segs)
        # Organic teardrop width profile
        w_prof = sin(pi * (v ** 0.72)) ** (0.62 if v < 0.7 else tip_sharp * 0.65)
        if iv == 0:
            w_prof = 0.14
        elif iv == v_segs:
            w_prof = 0.0
        half_w = 0.5 * width * w_prof
        # Arch + graceful recurve along length
        arch_z = length * (0.28 * sin(pi * v) - curl * (v ** 2.2))
        reach = length * v
        t_row = []
        b_row = []
        for iu in range(u_segs + 1):
            u = (iu / float(u_segs)) * 2.0 - 1.0  # -1 .. +1
            abs_u = abs(u)
            cup_z = cup * width * (u * u) * sin(pi * v)
            rib_z = midrib_amp * width * max(0.0, 1.0 - abs_u * 3.5) * (1.0 - v * 0.7)
            ruffle = ruffle_amp * width * (abs_u ** 1.6) * sin(v * pi * ruffle_freq + u * 1.4) * sin(pi * v)
            local_thick = thickness * max(0.08, (1.0 - 0.75 * abs_u * abs_u) * (1.0 - 0.85 * v))
            center_p = orig + fwd * reach + side * (u * half_w) + up * (arch_z + cup_z + rib_z + ruffle)
            if iv == v_segs:
                vt = bm.verts.new(center_p)
                t_row.append(vt)
                b_row.append(vt)
            else:
                t_row.append(bm.verts.new(center_p + up * (0.5 * local_thick)))
                b_row.append(bm.verts.new(center_p - up * (0.5 * local_thick)))
        top_grid.append(t_row)
        bot_grid.append(b_row)

    def make_quad(verts_q, uvs_q):
        # Skip degenerate
        if len({v.index for v in verts_q}) < 3:
            pass
        try:
            f = bm.faces.new(verts_q)
            f.material_index = mat_i
            f.smooth = True
            for lp, uv in zip(f.loops, uvs_q):
                lp[uv_layer].uv = uv
        except ValueError:
            pass

    for iv in range(v_segs):
        v0 = iv / float(v_segs)
        v1 = (iv + 1) / float(v_segs)
        for iu in range(u_segs):
            u0 = iu / float(u_segs)
            u1 = (iu + 1) / float(u_segs)
            if iv == v_segs - 1:
                tip = top_grid[v_segs][0]
                make_quad((top_grid[iv][iu], top_grid[iv][iu + 1], tip), [(u0, v0), (u1, v0), (0.5, 1.0)])
                make_quad((bot_grid[iv][iu + 1], bot_grid[iv][iu], tip), [(u1, v0), (u0, v0), (0.5, 1.0)])
            else:
                make_quad((top_grid[iv][iu], top_grid[iv][iu + 1], top_grid[iv + 1][iu + 1], top_grid[iv + 1][iu]),
                          [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
                make_quad((bot_grid[iv][iu + 1], bot_grid[iv][iu], bot_grid[iv + 1][iu], bot_grid[iv + 1][iu + 1]),
                          [(u1, v0), (u0, v0), (u0, v1), (u1, v1)])

    # Stitch left/right edges & base so petal is watertight solid
    for iv in range(v_segs - 1):
        v0 = iv / float(v_segs)
        v1 = (iv + 1) / float(v_segs)
        make_quad((bot_grid[iv][0], top_grid[iv][0], top_grid[iv + 1][0], bot_grid[iv + 1][0]),
                  [(0, v0), (0.04, v0), (0.04, v1), (0, v1)])
        make_quad((top_grid[iv][u_segs], bot_grid[iv][u_segs], bot_grid[iv + 1][u_segs], top_grid[iv + 1][u_segs]),
                  [(0.96, v0), (1, v0), (1, v1), (0.96, v1)])
    for iu in range(u_segs):
        u0, u1 = iu / float(u_segs), (iu + 1) / float(u_segs)
        make_quad((bot_grid[0][iu], bot_grid[0][iu + 1], top_grid[0][iu + 1], top_grid[0][iu]),
                  [(u0, 0), (u1, 0), (u1, 0.05), (u0, 0.05)])


def add_lathe_profile(bm, center, profile_rz, mat_key, segs=24, axis="Z",
                      flute_amp=0.0, flute_freq=8, uv_scale=0.5, smooth=True,
                      rot_euler=None, cap_ends=True):
    """Revolve a list of (radius, axial_offset) points around an axis with clean UVs."""
    uv_layer = bm.loops.layers.uv.verify()
    mat_i = MAT_IDX[mat_key] if isinstance(mat_key, str) else mat_key
    ctr = Vector(center)
    if rot_euler is not None:
        rmat = Euler(rot_euler, "XYZ").to_matrix()
    elif axis == "X":
        rmat = Matrix.Rotation(pi * 0.5, 3, "Y")
    elif axis == "Y":
        rmat = Matrix.Rotation(-pi * 0.5, 3, "X")
    else:
        rmat = Matrix.Identity(3)

    n = len(profile_rz)
    rings = []
    arc = [0.0]
    for i in range(1, n):
        dr = profile_rz[i][0] - profile_rz[i - 1][0]
        dz = profile_rz[i][1] - profile_rz[i - 1][1]
        arc.append(arc[-1] + sqrt(dr * dr + dz * dz))

    for i, (r, z) in enumerate(profile_rz):
        if r <= 1e-4:
            v = bm.verts.new(ctr + rmat @ Vector((0, 0, z)))
            rings.append([v])
        else:
            ring = []
            for s in range(segs):
                a = 2.0 * pi * s / segs
                rr = r * (1.0 + flute_amp * sin(flute_freq * a))
                p = ctr + rmat @ Vector((rr * cos(a), rr * sin(a), z))
                ring.append(bm.verts.new(p))
            rings.append(ring)

    for i in range(n - 1):
        r0, r1 = rings[i], rings[i + 1]
        v0, v1 = arc[i] * uv_scale, arc[i + 1] * uv_scale
        if len(r0) == 1 and len(r1) == 1:
            continue
        elif len(r0) == 1:
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    f = bm.faces.new((r0[0], r1[sn], r1[s]))
                    f.material_index = mat_i
                    f.smooth = smooth
                    for lp, uv in zip(f.loops, [(0.5, v0), ((s + 1) / segs, v1), (s / segs, v1)]):
                        lp[uv_layer].uv = uv
                except ValueError:
                    pass
        elif len(r1) == 1:
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    f = bm.faces.new((r0[s], r0[sn], r1[0]))
                    f.material_index = mat_i
                    f.smooth = smooth
                    for lp, uv in zip(f.loops, [(s / segs, v0), ((s + 1) / segs, v0), (0.5, v1)]):
                        lp[uv_layer].uv = uv
                except ValueError:
                    pass
        else:
            for s in range(segs):
                sn = (s + 1) % segs
                u0, u1 = s / float(segs), (s + 1) / float(segs)
                try:
                    f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                    f.material_index = mat_i
                    f.smooth = smooth
                    for lp, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                        lp[uv_layer].uv = uv
                except ValueError:
                    pass

    if cap_ends:
        if len(rings[0]) > 1:
            c0 = bm.verts.new(ctr + rmat @ Vector((0, 0, profile_rz[0][1])))
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    f = bm.faces.new((c0, rings[0][sn], rings[0][s]))
                    f.material_index = mat_i
                    f.smooth = smooth
                except ValueError:
                    pass
        if len(rings[-1]) > 1:
            c1 = bm.verts.new(ctr + rmat @ Vector((0, 0, profile_rz[-1][1])))
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    f = bm.faces.new((c1, rings[-1][s], rings[-1][sn]))
                    f.material_index = mat_i
                    f.smooth = smooth
                except ValueError:
                    pass


def add_faceted_crystal(bm, base, axis, length, radius, mat_key="crystal_resin",
                        sides=6, tip_ratio=0.30, taper=0.80, skew=0.08):
    """Crisp faceted beveled hexagonal/heptagonal crystal prism with asymmetrical pointed crown."""
    uv_layer = bm.loops.layers.uv.verify()
    mat_i = MAT_IDX[mat_key] if isinstance(mat_key, str) else mat_key
    b = Vector(base)
    ax = Vector(axis).normalized()
    nv, bv = _ortho_frame(ax)

    h_mid = length * (1.0 - tip_ratio)
    h_shoulder = length * (1.0 - tip_ratio * 0.55)
    ring_b, ring_m, ring_s = [], [], []
    for i in range(sides):
        a = 2.0 * pi * i / sides
        # Subtle organic crystal asymmetry
        r_var = 1.0 + skew * sin(a * 2.0 + 0.5)
        ca, sa = cos(a) * r_var, sin(a) * r_var
        ring_b.append(bm.verts.new(b + (nv * ca + bv * sa) * radius))
        ring_m.append(bm.verts.new(b + ax * h_mid + (nv * ca + bv * sa) * (radius * taper)))
        ring_s.append(bm.verts.new(b + ax * h_shoulder + (nv * ca + bv * sa) * (radius * taper * 0.52)))
    tip = bm.verts.new(b + ax * length + nv * (radius * skew * 0.35))
    bot = bm.verts.new(b)

    for i in range(sides):
        ni = (i + 1) % sides
        u0, u1 = i / float(sides), (i + 1) / float(sides)
        for q, v0, v1 in [
            ((ring_b[i], ring_b[ni], ring_m[ni], ring_m[i]), 0.0, 0.65),
            ((ring_m[i], ring_m[ni], ring_s[ni], ring_s[i]), 0.65, 0.85),
        ]:
            try:
                f = bm.faces.new(q)
                f.material_index = mat_i
                f.smooth = False
                for lp, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                    lp[uv_layer].uv = uv
            except ValueError:
                pass
        try:
            ft = bm.faces.new((ring_s[i], ring_s[ni], tip))
            ft.material_index = mat_i
            ft.smooth = False
            for lp, uv in zip(ft.loops, [(u0, 0.85), (u1, 0.85), (0.5 * (u0 + u1), 1.0)]):
                lp[uv_layer].uv = uv
        except ValueError:
            pass
        try:
            fb = bm.faces.new((bot, ring_b[ni], ring_b[i]))
            fb.material_index = mat_i
            fb.smooth = False
        except ValueError:
            pass


def add_beveled_box(bm, center, size, mat_key, rot_euler=(0, 0, 0), bevel_w=0.04,
                    taper_top=1.0, segs=2, smooth=False):
    """Chamfered/beveled hard-surface plate, armor block, plinth, or beam."""
    mat_i = MAT_IDX[mat_key] if isinstance(mat_key, str) else mat_key
    sx, sy, sz = size
    ret = bmesh.ops.create_cube(bm, size=1.0)
    verts = ret["verts"]
    for v in verts:
        t = taper_top if v.co.z > 0 else 1.0
        v.co.x *= sx * t
        v.co.y *= sy * t
        v.co.z *= sz
    edges = list({e for v in verts for e in v.link_edges})
    bw = min(bevel_w, min(sx, sy, sz) * 0.24)
    if bw > 1e-4:
        bev = bmesh.ops.bevel(bm, geom=edges, offset=bw, segments=segs, affect="EDGES", clamp_overlap=True)
        all_verts = list({v for v in verts if v.is_valid} | {v for v in bev["verts"] if v.is_valid})
    else:
        all_verts = verts
    rmat = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    tmat = Matrix.Translation(Vector(center)) @ rmat
    bmesh.ops.transform(bm, matrix=tmat, verts=all_verts)
    faces = list({f for v in all_verts for f in v.link_faces})
    for f in faces:
        f.material_index = mat_i
        f.smooth = smooth
    return all_verts


def add_truss_beam(bm, p0, p1, width, mat_key="brass_dredge", bays=6, chord_r=None):
    """Real 3D riveted steel lattice truss beam (4 chords + diagonal cross-bracing + end collars)."""
    a = Vector(p0)
    b = Vector(p1)
    d = b - a
    L = d.length
    if L < 1e-3:
        return
    ax = d.normalized()
    nv, bv = _ortho_frame(ax)
    hw = width * 0.5
    cr = chord_r if chord_r is not None else max(0.05, width * 0.11)
    br = cr * 0.68
    corners = [
        nv * hw + bv * hw,
        nv * hw - bv * hw,
        -nv * hw - bv * hw,
        -nv * hw + bv * hw,
    ]
    # 4 longitudinal main chords
    for off in corners:
        add_swept_tube(bm, [a + off, b + off], [cr, cr], mat_key, segs=6, smooth=False)
    # Cross-frames & diagonal bracing along every bay
    for i in range(bays + 1):
        t = i / float(bays)
        base_p = a.lerp(b, t)
        for c in range(4):
            c_next = (c + 1) % 4
            add_swept_tube(bm, [base_p + corners[c], base_p + corners[c_next]],
                           [br, br], mat_key, segs=5, smooth=False)
        if i < bays:
            next_p = a.lerp(b, (i + 1) / float(bays))
            for c in range(4):
                c_next = (c + 1) % 4
                if (i + c) % 2 == 0:
                    add_swept_tube(bm, [base_p + corners[c], next_p + corners[c_next]],
                                   [br * 0.85, br * 0.85], mat_key, segs=5, smooth=False)
                else:
                    add_swept_tube(bm, [base_p + corners[c_next], next_p + corners[c]],
                                   [br * 0.85, br * 0.85], mat_key, segs=5, smooth=False)


def add_bolted_flange(bm, center, normal, radius, thickness, mat_key="brass_dredge", bolts=8):
    """Machined circular pipe flange ring with 3D arrayed hex bolts."""
    ctr = Vector(center)
    ax = Vector(normal).normalized()
    nv, bv = _ortho_frame(ax)
    # Build flange ring via lathe oriented along ax
    rmat = Matrix((nv, bv, ax)).transposed()
    rot_e = rmat.to_euler("XYZ")
    ht = thickness * 0.5
    prof = [
        (radius * 0.72, -ht), (radius, -ht), (radius * 1.03, -ht * 0.6),
        (radius * 1.03, ht * 0.6), (radius, ht), (radius * 0.72, ht),
    ]
    add_lathe_profile(bm, ctr, prof, mat_key, segs=18, rot_euler=rot_e, smooth=False, cap_ends=False)
    bolt_r = max(0.025, radius * 0.085)
    bolt_ring_r = radius * 0.87
    for i in range(bolts):
        a = 2.0 * pi * i / bolts
        bp = ctr + (nv * cos(a) + bv * sin(a)) * bolt_ring_r
        add_swept_tube(bm, [bp - ax * (ht * 1.35), bp + ax * (ht * 1.35)],
                       [bolt_r, bolt_r], mat_key, segs=6, smooth=False)


def add_valve_wheel(bm, center, normal, radius, mat_key="brass_dredge", spokes=5):
    """3D industrial hand-wheel valve with torus rim, central hub, and radial spokes."""
    ctr = Vector(center)
    ax = Vector(normal).normalized()
    nv, bv = _ortho_frame(ax)
    # Torus rim swept in closed circle
    segs = 20
    rim_pts = [ctr + (nv * cos(2 * pi * i / segs) + bv * sin(2 * pi * i / segs)) * radius for i in range(segs + 1)]
    add_swept_tube(bm, rim_pts, [radius * 0.11] * len(rim_pts), mat_key, segs=8, cap_start=False, cap_end=False)
    # Stem & hub
    add_swept_tube(bm, [ctr - ax * (radius * 0.65), ctr + ax * (radius * 0.18)],
                   [radius * 0.16, radius * 0.22], mat_key, segs=10)
    # Spokes
    for i in range(spokes):
        a = 2.0 * pi * i / spokes
        p_out = ctr + (nv * cos(a) + bv * sin(a)) * radius
        add_swept_tube(bm, [ctr, p_out], [radius * 0.08, radius * 0.06], mat_key, segs=6)


def add_mushroom_cap(bm, center, radius, height, mat_top="petal_radiant", mat_gill="crystal_resin",
                     ruffle_amp=0.08, ruffle_freq=7, segs_u=26, segs_v=10, bell=0.30,
                     tilt=(0.0, 0.0), add_veil=False, mat_veil="dragon_stained", spot_mat="crystal_core"):
    """Organic bioluminescent mushroom cap with ruffled domed top, real 3D radial underside gills, and optional veil."""
    uv_layer = bm.loops.layers.uv.verify()
    m_top = MAT_IDX[mat_top]
    m_gill = MAT_IDX[mat_gill]
    ctr = Vector(center)
    rmat = Euler((tilt[0], tilt[1], 0.0), "XYZ").to_matrix()

    # Upper dome + rolled rim -> inner gill cavity
    rings_top = []
    for iv in range(segs_v + 1):
        t = iv / float(segs_v)  # 0 at apex, 1 at rim
        r = radius * (sin(t * pi * 0.5) ** 0.85)
        z = height * (cos(t * pi * 0.5) ** (1.0 + bell))
        ring = []
        for iu in range(segs_u):
            a = 2.0 * pi * iu / segs_u
            ruf = 1.0 + ruffle_amp * (t ** 1.8) * sin(ruffle_freq * a + 0.4)
            z_ruf = ruffle_amp * height * 0.65 * (t ** 2.0) * cos(ruffle_freq * a)
            p = ctr + rmat @ Vector((r * ruf * cos(a), r * ruf * sin(a), z + z_ruf))
            ring.append(bm.verts.new(p))
        rings_top.append(ring)

    # Connect top dome
    for iv in range(segs_v):
        v0, v1 = iv / float(segs_v), (iv + 1) / float(segs_v)
        for iu in range(segs_u):
            inext = (iu + 1) % segs_u
            u0, u1 = iu / float(segs_u), (iu + 1) / float(segs_u)
            try:
                f = bm.faces.new((rings_top[iv][iu], rings_top[iv][inext],
                                  rings_top[iv + 1][inext], rings_top[iv + 1][iu]))
                f.material_index = m_top
                f.smooth = True
                for lp, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                    lp[uv_layer].uv = uv
            except ValueError:
                pass

    # Underside gill bowl (recessed upward inside cap with alternating gill ridge depth!)
    rim_ring = rings_top[-1]
    gill_mid = []
    gill_in = []
    for iu in range(segs_u):
        a = 2.0 * pi * iu / segs_u
        ridge = (0.14 * height) if (iu % 2 == 0) else (0.04 * height)
        p_m = ctr + rmat @ Vector((radius * 0.58 * cos(a), radius * 0.58 * sin(a), height * 0.14 - ridge))
        p_i = ctr + rmat @ Vector((radius * 0.16 * cos(a), radius * 0.16 * sin(a), height * 0.28 - ridge * 0.5))
        gill_mid.append(bm.verts.new(p_m))
        gill_in.append(bm.verts.new(p_i))

    for iu in range(segs_u):
        inext = (iu + 1) % segs_u
        u0, u1 = iu / float(segs_u), (iu + 1) / float(segs_u)
        for q, v0, v1 in [
            ((rim_ring[inext], rim_ring[iu], gill_mid[iu], gill_mid[inext]), 0.0, 0.5),
            ((gill_mid[inext], gill_mid[iu], gill_in[iu], gill_in[inext]), 0.5, 1.0),
        ]:
            try:
                f = bm.faces.new(q)
                f.material_index = m_gill
                f.smooth = False
                for lp, uv in zip(f.loops, [(u1, v0), (u0, v0), (u0, v1), (u1, v1)]):
                    lp[uv_layer].uv = uv
            except ValueError:
                pass

    # Sculpted bioluminescent cap nodules/spots on upper surface
    if spot_mat is not None:
        rng = random.Random(int(radius * 1000 + height * 100))
        for k in range(10):
            ang = k * 2.39996 + rng.uniform(-0.2, 0.2)
            tr = rng.uniform(0.22, 0.78)
            sr = radius * sin(tr * pi * 0.5)
            sz = height * (cos(tr * pi * 0.5) ** (1.0 + bell))
            sp_pos = ctr + rmat @ Vector((sr * cos(ang), sr * sin(ang), sz + height * 0.02))
            spot_r = radius * rng.uniform(0.055, 0.11)
            ret = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=spot_r)
            for v in ret["verts"]:
                v.co.z *= 0.45
                v.co = sp_pos + rmat @ v.co
            for f in {f for v in ret["verts"] for f in v.link_faces}:
                f.material_index = MAT_IDX[spot_mat]
                f.smooth = True

    # Optional cascading lacy luminous spore veil skirt beneath rim
    if add_veil:
        m_v = MAT_IDX[mat_veil]
        veil_len = height * 1.15
        v_rings = []
        for iv in range(5):
            t = iv / 4.0
            r_v = radius * (0.86 - 0.14 * t + 0.08 * sin(t * pi))
            z_v = -t * veil_len
            vr = []
            for iu in range(segs_u):
                a = 2.0 * pi * iu / segs_u
                pleat = 1.0 + 0.10 * t * sin(a * 13.0)
                scallop = -0.18 * veil_len * t * abs(sin(a * 6.5))
                p = ctr + rmat @ Vector((r_v * pleat * cos(a), r_v * pleat * sin(a), z_v + scallop))
                vr.append(bm.verts.new(p))
            v_rings.append(vr)
        for iv in range(4):
            for iu in range(segs_u):
                inext = (iu + 1) % segs_u
                try:
                    f = bm.faces.new((v_rings[iv][iu], v_rings[iv][inext],
                                      v_rings[iv + 1][inext], v_rings[iv + 1][iu]))
                    f.material_index = m_v
                    f.smooth = True
                except ValueError:
                    pass


def add_rock_massif(bm, center, rx, ry, rz, mat_key="moss_rock", subdivisions=3,
                    seed=42, strata=0.20, flat_base=True):
    """Stratified jagged volcanic mossy rock formation with geological ledges."""
    rng = random.Random(seed)
    mat_i = MAT_IDX[mat_key] if isinstance(mat_key, str) else mat_key
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=1.0)
    verts = ret["verts"]
    p1 = rng.uniform(0, 6.28)
    p2 = rng.uniform(0, 6.28)
    p3 = rng.uniform(0, 6.28)
    ctr = Vector(center)
    for v in verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        # Multi-frequency deterministic geological displacement + horizontal strata ledges
        n1 = sin(x * 3.1 + p1) * cos(y * 2.9 + p2) * sin(z * 3.4 + p3)
        n2 = sin((x - y) * 6.3 + p2) * cos((y + z) * 5.7 + p1) * 0.45
        step = strata * sin(z * 11.0 + x * 2.0) * 0.35
        disp = 1.0 + 0.24 * n1 + 0.12 * n2 + step
        # Taper slightly toward top like natural basalt spire
        top_taper = 1.0 - max(0.0, z) * 0.24
        vx = x * rx * disp * top_taper
        vy = y * ry * disp * top_taper
        vz = z * rz * (1.0 + 0.16 * n1)
        if flat_base and vz < -rz * 0.45:
            vz = -rz * 0.45
        v.co = ctr + Vector((vx, vy, vz))
    for f in {f for v in verts for f in v.link_faces}:
        f.material_index = mat_i
        f.smooth = False


def add_foliage_cluster(bm, center, rx, ry, rz, mat_key="chitin_dark", count=16,
                        leaf_len=2.2, leaf_w=0.95, seed=1, accent_mat=None):
    """Rich layered canopy cluster composed of sculpted curved botanical fronds (ZERO spheres!)."""
    rng = random.Random(seed)
    ctr = Vector(center)
    for i in range(count):
        az = i * 2.39996 + rng.uniform(-0.25, 0.25)
        elev = rng.uniform(-0.18, 0.58)
        r_off = rng.uniform(0.08, 0.55)
        orig = ctr + Vector((cos(az) * rx * r_off, sin(az) * ry * r_off, rng.uniform(-0.35, 0.45) * rz))
        direction = Vector((cos(az) * cos(elev), sin(az) * cos(elev), sin(elev) - 0.10)).normalized()
        mk = accent_mat if (accent_mat and i % 3 == 0) else mat_key
        add_sculpted_petal(
            bm, orig, direction, Vector((0, 0, 1)),
            length=leaf_len * rng.uniform(0.75, 1.25),
            width=leaf_w * rng.uniform(0.78, 1.22),
            thickness=leaf_w * 0.07,
            cup=0.18, curl=rng.uniform(0.28, 0.52),
            ruffle_amp=0.06, ruffle_freq=4.0,
            mat_key=mk, u_segs=4, v_segs=6,
        )


def add_stained_glass_wing(bm, root, side_sign=1.0, span=1.2, chord=0.65,
                           mat_frame="dragon_pearl", mat_glass="dragon_stained",
                           sweep_back=0.35, lift=0.45):
    """Articulated dragon wing with curved wing-arm, 5 splayed finger ribs, and translucent stained-glass webs."""
    uv_layer = bm.loops.layers.uv.verify()
    m_glass = MAT_IDX[mat_glass]
    s = float(side_sign)
    r = Vector(root)
    # Shoulder -> Elbow -> Wrist -> Tip
    elbow = r + Vector((s * span * 0.28, sweep_back * span * 0.22, lift * span * 0.32))
    wrist = r + Vector((s * span * 0.56, -sweep_back * span * 0.12, lift * span * 0.72))
    wing_tip = r + Vector((s * span * 1.05, sweep_back * span * 0.35, lift * span * 0.92))

    # Wing leading-edge bone arm
    arm_pts = catmull_rom_pts([r, elbow, wrist, wing_tip], 5)
    add_swept_tube(bm, arm_pts, [span * 0.042, span * 0.032, span * 0.026, span * 0.011], mat_frame, segs=8)
    # Tiny wrist thumb claw
    add_swept_tube(bm, [wrist, wrist + Vector((s * span * 0.05, -span * 0.10, span * 0.09))],
                   [span * 0.018, span * 0.004], "crystal_resin", segs=6)

    # 5 splayed finger ribs fanning from wrist back toward body
    rib_specs = [
        (1.00,  0.35,  0.92),  # leading edge tip
        (0.92,  0.55,  0.52),
        (0.74,  0.64,  0.14),
        (0.50,  0.60, -0.18),
        (0.22,  0.46, -0.34),  # inner root trailing edge
    ]
    rib_curves = []
    for rx, ry, rz in rib_specs:
        end_p = r + Vector((s * span * rx, chord * ry + sweep_back * span * 0.2, lift * span * rz))
        mid_p = wrist.lerp(end_p, 0.52) + Vector((0, -chord * 0.04, span * 0.06))
        cpts = catmull_rom_pts([wrist, mid_p, end_p], 4)
        rib_curves.append(cpts)
        add_swept_tube(bm, cpts, [span * 0.018, span * 0.011, span * 0.005], mat_frame, segs=6)

    # Stretched translucent stained-glass membrane panels between every adjacent rib pair
    thick = max(0.008, span * 0.012)
    for k in range(len(rib_curves) - 1):
        cA = rib_curves[k]
        cB = rib_curves[k + 1]
        n = min(len(cA), len(cB))
        # Build double-sided faceted stained-glass panel with subtle scalloped trailing edge
        for i in range(n - 1):
            t0, t1 = i / float(n - 1), (i + 1) / float(n - 1)
            a0, a1 = cA[i], cA[i + 1]
            b0, b1 = cB[i], cB[i + 1]
            # Slight concave wing camber
            mid_n = (a1 - a0).cross(b0 - a0)
            if mid_n.length < 1e-6:
                mid_n = Vector((0, 0, 1))
            else:
                mid_n.normalize()
            va0_t = bm.verts.new(a0 + mid_n * (0.5 * thick))
            va1_t = bm.verts.new(a1 + mid_n * (0.5 * thick))
            vb1_t = bm.verts.new(b1 + mid_n * (0.5 * thick))
            vb0_t = bm.verts.new(b0 + mid_n * (0.5 * thick))
            va0_b = bm.verts.new(a0 - mid_n * (0.5 * thick))
            va1_b = bm.verts.new(a1 - mid_n * (0.5 * thick))
            vb1_b = bm.verts.new(b1 - mid_n * (0.5 * thick))
            vb0_b = bm.verts.new(b0 - mid_n * (0.5 * thick))
            for verts_q, uvs_q in [
                ((va0_t, va1_t, vb1_t, vb0_t), [(k * 0.25, t0), (k * 0.25, t1), ((k + 1) * 0.25, t1), ((k + 1) * 0.25, t0)]),
                ((vb0_b, vb1_b, va1_b, va0_b), [((k + 1) * 0.25, t0), ((k + 1) * 0.25, t1), (k * 0.25, t1), (k * 0.25, t0)]),
            ]:
                try:
                    f = bm.faces.new(verts_q)
                    f.material_index = m_glass
                    f.smooth = False
                    for lp, uv in zip(f.loops, uvs_q):
                        lp[uv_layer].uv = uv
                except ValueError:
                    pass
    # Inner wing web connecting root -> elbow -> inner rib
    inner_rib = rib_curves[-1]
    for i in range(len(inner_rib) - 1):
        pA = r.lerp(elbow, i / max(1, len(inner_rib) - 1))
        pB = r.lerp(elbow, (i + 1) / max(1, len(inner_rib) - 1))
        qA, qB = inner_rib[i], inner_rib[i + 1]
        nrm = (pB - pA).cross(qA - pA)
        nrm = nrm.normalized() if nrm.length > 1e-6 else Vector((0, 0, 1))
        for sign_t in (0.5, -0.5):
            vs = [bm.verts.new(p + nrm * (sign_t * thick)) for p in (pA, pB, qB, qA)]
            if sign_t < 0:
                vs.reverse()
            try:
                f = bm.faces.new(vs)
                f.material_index = m_glass
                f.smooth = False
            except ValueError:
                pass


def add_crystal_cluster(bm, center, count=7, max_h=1.8, max_r=0.28, mat_key="crystal_resin",
                        core_mat="crystal_core", seed=7, spread_deg=36.0):
    """Dramatic bursting cluster of beveled hexagonal crystals."""
    rng = random.Random(seed)
    ctr = Vector(center)
    for i in range(count):
        if i == 0:
            ang_tilt = rng.uniform(0.0, 0.10)
            az = 0.0
            h = max_h
            r = max_r
            mk = core_mat if core_mat else mat_key
        else:
            az = (2.0 * pi * (i - 1) / max(1, count - 1)) + rng.uniform(-0.25, 0.25)
            ang_tilt = math.radians(rng.uniform(14.0, spread_deg))
            h = max_h * rng.uniform(0.45, 0.86)
            r = max_r * rng.uniform(0.55, 0.88)
            mk = core_mat if (core_mat and i % 3 == 0) else mat_key
        ax = Vector((sin(ang_tilt) * cos(az), sin(ang_tilt) * sin(az), cos(ang_tilt))).normalized()
        off = Vector((cos(az) * max_r * 0.55, sin(az) * max_r * 0.55, 0.0)) if i > 0 else Vector((0, 0, 0))
        add_faceted_crystal(bm, ctr + off, ax, h, r, mat_key=mk, sides=6)


def add_hanging_vine(bm, top_pt, length, radius=0.05, mat_key="bark_luminous",
                     bead_mat="petal_radiant", seed=1, sway=0.25):
    """Gracefully swaying hanging bioluminescent vine draped with glowing spore beads."""
    rng = random.Random(seed)
    tp = Vector(top_pt)
    pts = []
    for i in range(6):
        t = i / 5.0
        pts.append(tp + Vector((
            sin(t * pi * 1.5 + seed) * sway * t,
            cos(t * pi * 1.3 + seed * 1.7) * sway * t,
            -length * t,
        )))
    add_swept_tube(bm, pts, [radius, radius * 0.72, radius * 0.35], mat_key, segs=6)
    if bead_mat:
        for i in (2, 4, 5):
            ret = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=radius * rng.uniform(1.6, 2.4))
            for v in ret["verts"]:
                v.co.z *= 1.35
                v.co += pts[i]
            for f in {f for v in ret["verts"] for f in v.link_faces}:
                f.material_index = MAT_IDX[bead_mat]
                f.smooth = True


# ==============================================================================
# 6A. BESPOKE AAA HERO BUILDERS — BOSSES & NPC (3 MODELS)
# ==============================================================================

def build_boss_vyr_corrupted_alchemist():
    """F6-01 (P0): Final Boss Lv.78 — Corrupted Order Alchemist (2.8 x 3.60 x 2.6 m, >= 16k tris)."""
    bm = bmesh.new()

    # 1. DYNAMIC MARTIAL STANCE LEGS, CHAMFERED KNEE-COPS, SABATONS & CREEPING CORRUPTED ROOTS
    leg_configs = [
        # (side, foot_x, foot_y, knee_y, hip_x, yaw)
        (-1.0, -0.48, -0.18, -0.26, -0.32,  0.22),  # Left leg stepped forward-out in battle stride
        ( 1.0,  0.48,  0.12, -0.06,  0.32, -0.28),  # Right leg braced powerfully back-right
    ]
    for side, fx, fy, ky, hx, yaw in leg_configs:
        # Heavy multi-plate armored sabaton boot planted firmly at Z=0
        add_beveled_box(bm, (fx, fy - 0.06, 0.11), (0.31, 0.54, 0.22), "brass_dredge",
                        rot_euler=(0, 0, yaw), bevel_w=0.04, taper_top=0.84)
        add_beveled_box(bm, (fx - sin(yaw) * 0.22, fy - cos(yaw) * 0.28, 0.08),
                        (0.26, 0.22, 0.15), "brass_incendiary",
                        rot_euler=(0.14, 0, yaw), bevel_w=0.03, taper_top=0.74)
        # Anatomical bent-knee muscular leg armature (ankle -> flexed knee -> tapered hip)
        leg_pts = catmull_rom_pts([
            (fx, fy + 0.04, 0.14),
            (fx * 1.04, (fy + ky) * 0.5, 0.56),
            (fx * 0.96, ky, 0.96),
            (hx, (ky + 0.02) * 0.35, 1.38),
            (hx * 0.85, 0.02, 1.66),
        ], 5)
        add_swept_tube(bm, leg_pts, [0.14, 0.17, 0.19, 0.21, 0.19], "chitin_dark", segs=12, fluted_amp=0.06, fluted_freq=6)
        # Angled sculpted shin greave armor + chamfered diamond knee-cop + armored thigh cuisse!
        add_beveled_box(bm, (fx * 1.02, (fy + ky) * 0.5 - 0.13, 0.54), (0.27, 0.16, 0.54), "brass_dredge",
                        rot_euler=(-0.18, side * 0.06, yaw), bevel_w=0.04, taper_top=1.14)
        # Chamfered diamond knee-cop with brass ridge
        add_beveled_box(bm, (fx * 0.96, ky - 0.16, 0.96), (0.28, 0.22, 0.28), "brass_incendiary",
                        rot_euler=(0.20, 0, yaw + pi * 0.25), bevel_w=0.05, taper_top=0.72)
        # Sculpted front thigh armor cuisse
        add_beveled_box(bm, ((fx + hx) * 0.5, ky * 0.65 - 0.12, 1.32), (0.30, 0.20, 0.44), "brass_dredge",
                        rot_euler=(0.16, side * 0.10, yaw * 0.7), bevel_w=0.04, taper_top=0.88)
        # Rear hydraulic calf strut
        add_swept_tube(bm, [(fx * 1.08, fy + 0.18, 0.20), (fx * 1.00, ky + 0.18, 0.92)], [0.042, 0.032], "brass_dredge", segs=8)
        # Corrupted glowing Vyr jungle roots coiling up both greaves!
        for k in range(3):
            rpts = []
            for s in range(12):
                t = s / 11.0
                ang = side * (t * pi * 2.4 + k * 2.1)
                rad = 0.21 + 0.04 * (1.0 - t)
                cx_t = fx * (1.0 - t * 0.18) + hx * (t * 0.18)
                cy_t = fy * (1.0 - t) + ky * t
                rpts.append((cx_t + cos(ang) * rad, cy_t + sin(ang) * rad, 0.04 + t * 1.20))
            add_swept_tube(bm, rpts, [0.044, 0.032, 0.012],
                           "bark_luminous" if k % 2 == 0 else "chitin_venom", segs=7, fluted_amp=0.10)

    # 2. LAYERED CHARRED ALCHEMICAL WAR-ROBE / COAT TAILS (flaring cleanly from cinched waist)
    for i in range(8):
        ang = (2.0 * pi * i / 8.0) + pi / 8.0
        # Wider front opening so armored thighs & martial knee stance read boldly!
        if sin(ang) < -0.68:
            continue
        ox = cos(ang) * 0.36
        oy = sin(ang) * 0.30
        dir_v = Vector((cos(ang) * 0.44, sin(ang) * 0.44, -0.89)).normalized()
        up_v = Vector((cos(ang), sin(ang), 0.28)).normalized()
        add_sculpted_petal(bm, (ox, oy, 1.66), dir_v, up_v,
                           length=1.22, width=0.52, thickness=0.052,
                           cup=-0.16, curl=-0.18, tip_sharp=0.78,
                           ruffle_amp=0.04, ruffle_freq=3.0,
                           mat_key="chitin_dark", u_segs=6, v_segs=10)
        add_beveled_box(bm, (ox * 1.15, oy * 1.15, 1.56), (0.30, 0.10, 0.28), "brass_dredge",
                        rot_euler=(0.18 * sin(ang), -0.18 * cos(ang), ang + pi * 0.5), bevel_w=0.025)

    # 3. HEROIC V-TAPERED HAZMAT EXOSUIT TORSO (cinched waist -> broad armored cuirass chest!)
    torso_prof = [
        (0.38, 1.52), (0.35, 1.72), (0.38, 1.94), (0.54, 2.22),
        (0.68, 2.50), (0.62, 2.70), (0.34, 2.86),
    ]
    add_lathe_profile(bm, (0, 0, 0), torso_prof, "brass_dredge", segs=20, flute_amp=0.04, flute_freq=6)
    # V-tapered riveted breastplate (narrower at waist, broad & menacing across upper chest!)
    add_beveled_box(bm, (0, -0.32, 2.38), (0.86, 0.36, 0.62), "brass_dredge",
                    rot_euler=(-0.10, 0, 0), bevel_w=0.05, taper_top=1.26)
    add_beveled_box(bm, (0, -0.28, 1.92), (0.64, 0.30, 0.34), "chitin_dark",
                    rot_euler=(0.06, 0, 0), bevel_w=0.04, taper_top=1.18)
    for side in (-1.0, 1.0):
        # Sculpted angled pectoral armor plates
        add_beveled_box(bm, (side * 0.36, -0.44, 2.46), (0.42, 0.24, 0.42), "brass_dredge",
                        rot_euler=(-0.12, side * 0.18, side * 0.24), bevel_w=0.04, taper_top=0.96)
        # Angled abdominal rib-plates tapering inward toward belt
        add_beveled_box(bm, (side * 0.24, -0.34, 1.96), (0.28, 0.20, 0.26), "brass_incendiary",
                        rot_euler=(0.08, -side * 0.14, side * 0.20), bevel_w=0.03)
    # Prominent blazing molten-amber alchemical heart furnace window in chest center!
    add_bolted_flange(bm, (0, -0.58, 2.36), (0, -1, 0), radius=0.22, thickness=0.09, mat_key="brass_dredge", bolts=8)
    add_lathe_profile(bm, (0, -0.60, 2.36), [(0.0, -0.05), (0.16, -0.03), (0.17, 0.06), (0.0, 0.12)],
                      "crystal_core", segs=18, axis="Y")
    # Cinched armored belt + 6 hanging glowing chemical vials
    add_lathe_profile(bm, (0, 0, 1.68), [(0.42, -0.10), (0.46, -0.08), (0.46, 0.08), (0.42, 0.10)],
                      "brass_dredge", segs=22, smooth=False)
    add_beveled_box(bm, (0, -0.47, 1.68), (0.28, 0.14, 0.24), "brass_incendiary", bevel_w=0.03)
    for i in range(6):
        ang = -pi * 0.78 + (i / 5.0) * (pi * 0.56)
        vx, vy = cos(ang) * 0.48, sin(ang) * 0.40
        add_lathe_profile(bm, (vx, vy, 1.48),
                          [(0.0, -0.16), (0.054, -0.13), (0.060, 0.08), (0.040, 0.13), (0.0, 0.15)],
                          "crystal_core" if i % 2 == 0 else "crystal_resin", segs=10)
        add_lathe_profile(bm, (vx, vy, 1.62), [(0.064, -0.03), (0.064, 0.03)], "brass_dredge", segs=10)

    # Tall beveled armored gorget collar framing the elevated plague-beak mask (open at front!)
    for i in range(7):
        ang = 0.02 * pi + (i / 6.0) * (0.96 * pi)
        gx, gy = cos(ang) * 0.46, sin(ang) * 0.42
        add_beveled_box(bm, (gx, gy, 2.86), (0.24, 0.09, 0.36), "brass_dredge",
                        rot_euler=(0.24 * sin(ang), -0.24 * cos(ang), ang + pi * 0.5), bevel_w=0.025)

    # 4. COLOSSAL LAYERED PAULDRONS + TWIN SHOULDER TOXIC CHIMNEYS
    for side in (-1.0, 1.0):
        for tier in range(3):
            add_sculpted_petal(bm, (side * (0.58 + tier * 0.08), 0.02, 2.76 - tier * 0.14),
                               (side * 0.90, -0.08, -0.42), (0, 0, 1),
                               length=0.70 - tier * 0.08, width=0.74 - tier * 0.06, thickness=0.09,
                               cup=-0.26, curl=0.35, tip_sharp=0.7,
                               mat_key="brass_dredge" if tier != 1 else "brass_incendiary",
                               u_segs=6, v_segs=8)
        c_base = Vector((side * 0.76, 0.18, 2.82))
        c_top = Vector((side * 1.06, 0.34, 3.54))
        add_swept_tube(bm, [c_base, c_base.lerp(c_top, 0.5), c_top],
                       [0.14, 0.11, 0.15], "brass_dredge", segs=12, fluted_amp=0.08, fluted_freq=6)
        add_bolted_flange(bm, c_base.lerp(c_top, 0.86), (c_top - c_base), 0.18, 0.06, "brass_incendiary", bolts=6)
        add_lathe_profile(bm, c_top, [(0.11, -0.04), (0.11, 0.04), (0.0, 0.07)], "crystal_core",
                          segs=10, rot_euler=(0.22, side * 0.38, 0))

    # 5. SINISTER HOODED CORRODED-BRONZE & OBSIDIAN PLAGUE-BEAK GAS MASK HELMET!
    head_c = Vector((0.0, -0.08, 3.12))
    # Armored cranial dome
    helm_prof = [(0.0, -0.22), (0.24, -0.16), (0.29, 0.0), (0.28, 0.18), (0.20, 0.30), (0.0, 0.36)]
    add_lathe_profile(bm, head_c, helm_prof, "brass_dredge", segs=20, flute_amp=0.03, flute_freq=8)
    # Sinister sculpted dark obsidian-bronze inquisitor hood cowl sweeping over the crown & temples (ZERO rooster crest!)
    add_sculpted_petal(bm, (0.0, 0.14, 3.36), (0.0, -0.82, 0.20), (0.0, 0.20, 0.98),
                       length=0.66, width=0.72, thickness=0.065, cup=-0.38, curl=0.22, tip_sharp=1.15,
                       mat_key="chitin_dark", u_segs=8, v_segs=10)
    # Angular corroded-bronze armored brow visor & low-profile riveted inquisitor crown band
    add_beveled_box(bm, (0.0, -0.22, 3.32), (0.50, 0.32, 0.10), "brass_dredge",
                    rot_euler=(0.22, 0, 0), bevel_w=0.025, taper_top=0.82)
    for side in (-1.0, 1.0):
        # Swept side hood flaps framing the mask cheeks
        add_sculpted_petal(bm, (side * 0.24, 0.08, 3.30), (side * 0.28, -0.62, -0.72), (side, 0, 0.2),
                           length=0.58, width=0.34, thickness=0.05, cup=-0.22, curl=0.14,
                           mat_key="chitin_dark", u_segs=5, v_segs=8)
    # Menacing dark-bronze central ridge bolt seam (low, flat, industrial — NOT a white fin!)
    add_swept_tube(bm, [(0.0, -0.24, 3.38), (0.0, 0.04, 3.49), (0.0, 0.24, 3.36)],
                   [0.038, 0.044, 0.036], "brass_incendiary", segs=8, smooth=False)
    # Dramatic sculpted curved plague-doctor gas mask beak facing -Y (in tarnished brass-pearl filigree!)
    beak_pts = catmull_rom_pts([
        (0.0, -0.28, 3.12), (0.0, -0.52, 3.07), (0.0, -0.72, 2.94), (0.0, -0.84, 2.78)
    ], 6)
    add_swept_tube(bm, beak_pts, [0.175, 0.13, 0.078, 0.024], "dragon_pearl",
                   segs=14, ellip=(0.76, 1.08), fluted_amp=0.08, fluted_freq=4)
    # Riveted bronze nasal spine along top of beak
    add_swept_tube(bm, [(0.0, -0.28, 3.24), (0.0, -0.56, 3.16), (0.0, -0.82, 2.86)],
                   [0.032, 0.026, 0.014], "brass_dredge", segs=6, smooth=False)
    # Dual cheek respirator air-filter canisters & glowing golden-green optical goggles
    for side in (-1.0, 1.0):
        fc = Vector((side * 0.25, -0.40, 2.98))
        add_lathe_profile(bm, fc,
                          [(0.0, -0.09), (0.105, -0.09), (0.115, 0.04), (0.095, 0.10), (0.0, 0.10)],
                          "brass_dredge", segs=14, rot_euler=(0.35, -side * 0.55, 0))
        add_bolted_flange(bm, fc + Vector((side * 0.05, -0.05, -0.02)),
                          Vector((side * 0.6, -0.7, -0.2)), 0.11, 0.038, "brass_incendiary", bolts=6)
        eye_p = Vector((side * 0.165, -0.37, 3.19))
        eye_n = Vector((side * 0.42, -0.90, 0.06)).normalized()
        add_bolted_flange(bm, eye_p, eye_n, 0.112, 0.055, "brass_dredge", bolts=6)
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.088)
        for v in ret["verts"]:
            v.co += eye_p + eye_n * 0.040
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = MAT_IDX["crystal_core"]
            f.smooth = True

    # 6. DORSAL 3-CYLINDER PRESSURIZED CHEMICAL TANK RIG (Y = +0.42..+0.82)
    add_beveled_box(bm, (0, 0.44, 2.38), (0.86, 0.24, 0.94), "brass_dredge", bevel_w=0.04)
    tank_specs = [
        (0.00, 0.68, 2.52, 0.20, 1.36, 0.0),    # center tall main tank
        (-0.34, 0.62, 2.42, 0.16, 1.12, -0.14), # left angled tank
        (0.34, 0.62, 2.42, 0.16, 1.12, 0.14),   # right angled tank
    ]
    for tx, ty, tz, tr, th, roll in tank_specs:
        # Glowing pressurized glass cylinder core
        g_prof = [(0.0, -th * 0.46), (tr * 0.88, -th * 0.42), (tr * 0.88, th * 0.42), (0.0, th * 0.46)]
        add_lathe_profile(bm, (tx, ty, tz), g_prof, "crystal_core", segs=16, rot_euler=(0, roll, 0))
        # Riveted brass top & bottom containment domes + clamp rings
        for sgn in (-1.0, 1.0):
            cap_p = Vector((tx + sin(roll) * sgn * th * 0.42, ty, tz + cos(roll) * sgn * th * 0.42))
            add_lathe_profile(bm, cap_p,
                              [(tr * 1.08, -0.10), (tr * 1.12, 0.0), (tr * 0.88, 0.12), (0.0, 0.18)],
                              "brass_dredge", segs=16, rot_euler=(0, roll + (pi if sgn < 0 else 0), 0))
        # Protective cage ribs around glass tank
        for r_k in range(4):
            ra = r_k * pi * 0.5 + pi * 0.25
            p_bot = Vector((tx + cos(ra) * tr * 1.02 - sin(roll) * th * 0.40, ty + sin(ra) * tr * 1.02, tz - cos(roll) * th * 0.40))
            p_top = Vector((tx + cos(ra) * tr * 1.02 + sin(roll) * th * 0.40, ty + sin(ra) * tr * 1.02, tz + cos(roll) * th * 0.40))
            add_swept_tube(bm, [p_bot, p_top], [0.024, 0.024], "brass_dredge", segs=6)
    # Manifold bridge & dorsal valve wheel
    add_swept_tube(bm, [(-0.38, 0.62, 3.04), (0.0, 0.68, 3.24), (0.38, 0.62, 3.04)], [0.055, 0.065, 0.055], "brass_dredge", segs=10)
    add_valve_wheel(bm, (0.0, 0.90, 2.52), (0, 1, 0), 0.18, "brass_incendiary", spokes=5)

    # 7. ARMS, GAUNTLETS, LEFT SPRAYER & RIGHT TWIN-NOZZLE INCENDIARY CANNON STAFF
    l_arm = catmull_rom_pts([(-0.68, 0.02, 2.52), (-0.98, -0.14, 2.08), (-0.88, -0.58, 1.88)], 5)
    add_swept_tube(bm, l_arm, [0.18, 0.15, 0.13], "chitin_dark", segs=10, fluted_amp=0.05)
    add_beveled_box(bm, (-0.98, -0.16, 2.08), (0.24, 0.24, 0.22), "brass_dredge", bevel_w=0.03)
    add_beveled_box(bm, (-0.88, -0.56, 1.88), (0.24, 0.34, 0.22), "brass_dredge", rot_euler=(0.1, 0, -0.25), bevel_w=0.03)
    add_swept_tube(bm, [(-0.90, -0.68, 1.88), (-0.94, -1.16, 1.82)], [0.10, 0.13], "brass_incendiary", segs=12)
    add_bolted_flange(bm, (-0.94, -1.14, 1.82), (0, -1, 0), 0.16, 0.05, "brass_dredge", bolts=6)
    add_lathe_profile(bm, (-0.94, -1.17, 1.82), [(0.09, -0.02), (0.08, 0.05), (0.0, 0.08)], "crystal_core", segs=10, axis="Y")

    r_arm = catmull_rom_pts([(0.68, 0.02, 2.52), (1.02, -0.12, 2.12), (0.98, -0.44, 1.86)], 5)
    add_swept_tube(bm, r_arm, [0.18, 0.15, 0.13], "chitin_dark", segs=10, fluted_amp=0.05)
    add_beveled_box(bm, (1.02, -0.12, 2.12), (0.24, 0.24, 0.22), "brass_dredge", bevel_w=0.03)
    add_beveled_box(bm, (0.98, -0.46, 1.86), (0.24, 0.28, 0.24), "brass_dredge", bevel_w=0.03)

    sx_st, sy_st = 0.98, -0.52
    add_swept_tube(bm, [(sx_st, sy_st, 0.06), (sx_st, sy_st - 0.04, 1.85), (sx_st, sy_st - 0.12, 2.95)],
                   [0.06, 0.075, 0.09], "brass_dredge", segs=12, fluted_amp=0.07, fluted_freq=6)
    add_faceted_crystal(bm, (sx_st, sy_st, 0.30), (0, 0, -1), 0.26, 0.09, "brass_incendiary", sides=6)
    for cz in (1.35, 2.30, 2.75):
        add_bolted_flange(bm, (sx_st, sy_st - 0.06, cz), (0, 0, 1), 0.13, 0.06, "brass_dredge", bolts=6)
    add_beveled_box(bm, (sx_st, sy_st - 0.14, 3.04), (0.38, 0.36, 0.42), "brass_dredge", bevel_w=0.04)
    for noz_s in (-1.0, 1.0):
        nx = sx_st + noz_s * 0.14
        add_swept_tube(bm, [(nx, sy_st - 0.14, 2.90), (nx, sy_st - 0.26, 3.36)],
                       [0.085, 0.115], "brass_incendiary", segs=12)
        add_lathe_profile(bm, (nx, sy_st - 0.20, 3.12), [(0.08, -0.14), (0.095, 0.0), (0.08, 0.14)],
                          "crystal_core", segs=12, rot_euler=(0.24, 0, 0))
        add_bolted_flange(bm, (nx, sy_st - 0.26, 3.35), (0, -0.25, 1), 0.13, 0.05, "brass_dredge", bolts=6)
        add_sculpted_petal(bm, (sx_st + noz_s * 0.18, sy_st - 0.14, 3.04),
                           (noz_s * 0.72, -0.30, 0.62), (0, -1, 0),
                           length=0.58, width=0.22, thickness=0.04, cup=0.08, curl=-0.25,
                           mat_key="brass_dredge", u_segs=4, v_segs=6)

    # 8. FOUR CURVED RIBBED CHEMICAL HOSES ROUTING DORSAL TANKS -> WEAPONS & MASK
    hose_paths = [
        [(0.34, 0.62, 3.02), (0.72, 0.46, 3.18), (1.16, 0.04, 2.86), (1.14, -0.34, 2.74), (sx_st + 0.10, sy_st - 0.10, 2.94)],
        [(0.12, 0.66, 2.02), (0.64, 0.48, 1.88), (1.14, 0.10, 1.72), (1.12, -0.32, 2.02), (sx_st + 0.04, sy_st - 0.06, 2.48)],
        [(-0.34, 0.62, 3.02), (-0.78, 0.44, 3.12), (-1.18, -0.05, 2.52), (-1.10, -0.52, 2.08), (-0.90, -0.80, 1.88)],
        [(0.0, 0.66, 3.22), (0.28, 0.44, 3.30), (0.36, -0.06, 3.16), (0.25, -0.36, 2.98)],
    ]
    for hi, hctrl in enumerate(hose_paths):
        hpts = catmull_rom_pts(hctrl, 6)
        add_swept_tube(bm, hpts, [0.048, 0.042, 0.044],
                       "brass_incendiary" if hi % 2 == 0 else "chitin_venom",
                       segs=10, fluted_amp=0.14, fluted_freq=8, twist=pi * 2.0)

    return finalize_and_export_fbx(
        "boss_vyr_corrupted_alchemist",
        "Bosses/boss_vyr_corrupted_alchemist.fbx",
        bm, target_h=3.60, max_horiz=3.10, is_interactable=False, tile_uv=1.4,
    )


def build_boss_vyr_bio_sovereign():
    """F6-02 (P0): Mini-Boss Lv.75 — Bioluminescent Sovereign of Vyr (3.6 x 3.70 x 3.6 m, >= 16k tris)."""
    bm = bmesh.new()

    # 1. ORGANIC SINUOUS INTERTWINED ROOT-GOWN & MOSSY ROOT-CRYSTAL PEDESTAL (ZERO straight sticks!)
    add_rock_massif(bm, (0, 0, 0.24), 1.15, 1.08, 0.36, "moss_vivid", subdivisions=3, seed=602, strata=0.10)
    for i in range(10):
        ang = 2.0 * pi * i / 10.0 + 0.12 * sin(i * 1.9)
        r_out = 1.34 + 0.18 * sin(i * 2.3)
        # Dramatic organic S-curved braided mangrove root sweeping outward along the floor then twisting into waist!
        pts = catmull_rom_pts([
            (cos(ang - 0.12) * (r_out * 1.06), sin(ang - 0.12) * (r_out * 1.06), 0.02),
            (cos(ang + 0.06) * (r_out * 0.80), sin(ang + 0.06) * (r_out * 0.80), 0.22 + 0.12 * (i % 2)),
            (cos(ang + 0.32) * 0.62, sin(ang + 0.32) * 0.62, 0.68),
            (cos(ang + 0.65) * 0.42, sin(ang + 0.65) * 0.42, 1.15),
            (cos(ang + 0.90) * 0.28, sin(ang + 0.90) * 0.28, 1.54),
        ], 6)
        add_swept_tube(bm, pts, [0.06, 0.15, 0.13, 0.10, 0.08],
                       "bark_luminous" if i % 2 == 0 else "bark_ancient",
                       segs=10, fluted_amp=0.16, fluted_freq=6, twist=2.1)
        # Double-tier flowing royal botanical gown petals cascading seamlessly down over the coiled roots!
        p_dir = Vector((cos(ang) * 0.46, sin(ang) * 0.46, -0.88)).normalized()
        p_up = Vector((cos(ang), sin(ang), 0.40)).normalized()
        add_sculpted_petal(bm, (cos(ang) * 0.32, sin(ang) * 0.32, 1.48), p_dir, p_up,
                           length=1.48, width=0.56, thickness=0.055,
                           cup=0.22, curl=-0.26, ruffle_amp=0.07, ruffle_freq=5.0,
                           mat_key="chitin_dark" if i % 2 == 0 else "petal_biolum",
                           u_segs=6, v_segs=10)
        if i % 2 == 0:
            # Upper flared orchid hip-peplum tier
            p2_dir = Vector((cos(ang + 0.3) * 0.72, sin(ang + 0.3) * 0.72, -0.68)).normalized()
            add_sculpted_petal(bm, (cos(ang + 0.3) * 0.34, sin(ang + 0.3) * 0.34, 1.54), p2_dir, p_up,
                               length=0.88, width=0.46, thickness=0.045, cup=0.26, curl=0.20,
                               mat_key="petal_radiant", u_segs=6, v_segs=8)
    # Glowing crystal accents nestled between the coiled root toes
    for ci in range(4):
        ca = ci * pi * 0.5 + 0.45
        add_crystal_cluster(bm, (cos(ca) * 1.05, sin(ca) * 1.05, 0.12), count=3, max_h=0.58, max_r=0.10,
                            mat_key="crystal_resin", core_mat="crystal_core", seed=610 + ci, spread_deg=36.0)

    # Central braided root core spine rising from base to neck (Z = 0.25..2.58)
    spine_pts = catmull_rom_pts([
        (0, 0.06, 0.25), (0, 0.12, 1.05), (0, 0.18, 1.65),
        (0, 0.14, 2.15), (0, 0.04, 2.58)
    ], 5)
    add_swept_tube(bm, spine_pts, [0.34, 0.26, 0.22, 0.24, 0.14], "bark_luminous",
                   segs=14, fluted_amp=0.12, fluted_freq=6, twist=2.2)

    # 2. SCULPTED CHITIN RIBCAGE TORSO AROUND RADIANT HEART CORE
    for r_i in range(6):
        rz = 1.56 + r_i * 0.14
        w_s = 0.38 + 0.16 * sin((r_i / 5.0) * pi)
        for side in (-1.0, 1.0):
            rib_pts = catmull_rom_pts([
                (side * 0.12, 0.24, rz + 0.05),
                (side * w_s, 0.06, rz),
                (side * (w_s * 0.85), -0.34, rz - 0.04),
                (side * 0.14, -0.44, rz - 0.08),
            ], 5)
            add_swept_tube(bm, rib_pts, [0.065, 0.075, 0.058, 0.024],
                           "chitin_dark" if r_i % 2 == 0 else "chitin_venom", segs=8)

    # Radiant multi-faceted crystal heart core suspended inside hollow ribcage!
    heart_c = Vector((0.0, -0.14, 1.96))
    add_crystal_cluster(bm, heart_c - Vector((0, 0, 0.18)), count=7, max_h=0.52, max_r=0.15,
                        mat_key="crystal_core", core_mat="crystal_core", seed=62, spread_deg=55.0)
    for k in range(5):
        ka = 2.0 * pi * k / 5.0
        add_sculpted_petal(bm, heart_c + Vector((0, -0.08, -0.12)),
                           (cos(ka) * 0.55, -0.78, sin(ka) * 0.55 + 0.15), (0, -0.3, 1),
                           length=0.40, width=0.22, thickness=0.03, cup=0.28, curl=0.22,
                           mat_key="petal_radiant", u_segs=5, v_segs=7)

    # 3. REGAL LUMINOUS SOVEREIGN HEAD, PEARL-CRYSTAL TIARA & COLOSSAL 8-PETAL ORCHID CROWN
    head_c = Vector((0.0, -0.10, 2.74))
    head_prof = [(0.0, -0.17), (0.18, -0.11), (0.24, 0.02), (0.22, 0.17), (0.13, 0.30), (0.0, 0.36)]
    add_lathe_profile(bm, head_c, head_prof, "dragon_pearl", segs=18, flute_amp=0.05, flute_freq=6)
    # Sculpted botanical tiara brow-crest & piercing glowing sovereign eyes
    add_faceted_crystal(bm, (0.0, -0.22, 2.94), (0.0, -0.25, 0.96), 0.34, 0.08, "crystal_core", sides=6)
    for ex, ey, ez, er in [(-0.10, -0.28, 2.79, 0.048), (0.10, -0.28, 2.79, 0.048), (0.0, -0.29, 2.89, 0.056)]:
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=er)
        for v in ret["verts"]:
            v.co += Vector((ex, ey, ez))
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = MAT_IDX["crystal_core"]
            f.smooth = True

    # Colossal 8-Petal Outer Radiant Orchid Halo Crown + 8-Petal Inner Crown!
    crown_o = Vector((0.0, 0.10, 2.78))
    for tier, (n_pet, p_len, p_wid, tilt_y, mk) in enumerate([
        (8, 1.18, 0.54, 0.24, "petal_radiant"),
        (8, 0.80, 0.38, -0.12, "petal_biolum"),
    ]):
        for i in range(n_pet):
            a = (2.0 * pi * i / n_pet) + (pi / n_pet if tier == 1 else 0.0)
            dx = cos(a) * 0.92
            dz = sin(a) * 0.85 + 0.32
            dy = tilt_y + 0.12 * abs(sin(a))
            d_vec = Vector((dx, dy, dz)).normalized()
            u_vec = Vector((0.0, -1.0, 0.25)).normalized()
            add_sculpted_petal(bm, crown_o + Vector((cos(a) * 0.14, 0.04 * tier, sin(a) * 0.10)),
                               d_vec, u_vec,
                               length=p_len, width=p_wid, thickness=0.055 - tier * 0.012,
                               cup=0.26, curl=0.34, tip_sharp=1.45,
                               ruffle_amp=0.07, ruffle_freq=6.0,
                               mat_key=mk, u_segs=8, v_segs=12)

    for i in range(6):
        a = -0.35 * pi + (i / 5.0) * (1.70 * pi)
        st_pts = catmull_rom_pts([
            (cos(a) * 0.12, 0.04, 2.98),
            (cos(a) * 0.42, -0.06, 3.36),
            (cos(a) * 0.68, -0.22, 3.60),
        ], 5)
        add_swept_tube(bm, st_pts, [0.028, 0.018, 0.010], "crystal_resin", segs=6)
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.065)
        for v in ret["verts"]:
            v.co += st_pts[-1]
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = MAT_IDX["crystal_core"]
            f.smooth = True

    for side in (-1.0, 1.0):
        add_mushroom_cap(bm, (side * 0.58, 0.06, 2.40), radius=0.42, height=0.22,
                         mat_top="petal_biolum", mat_gill="crystal_resin",
                         ruffle_amp=0.10, ruffle_freq=6, segs_u=18, segs_v=7,
                         tilt=(0.15, -side * 0.35), spot_mat="crystal_core")

    # 4. FOUR ARTICULATED THORNY WHIP-VINE LIMBS (2 Primary Arms + 2 Colossal Dorsal Whips!)
    for side in (-1.0, 1.0):
        arm_pts = catmull_rom_pts([
            (side * 0.48, 0.02, 2.34),
            (side * 0.94, -0.14, 2.02),
            (side * 1.18, -0.52, 1.72),
            (side * 1.08, -0.84, 1.62),
        ], 6)
        add_swept_tube(bm, arm_pts, [0.15, 0.11, 0.085, 0.065], "chitin_dark",
                       segs=10, fluted_amp=0.10, fluted_freq=6, twist=1.6)
        hand = arm_pts[-1]
        for fi in range(4):
            fa = (fi - 1.5) * 0.28
            f_dir = Vector((side * 0.35 + sin(fa) * 0.4, -0.85, -0.25 + cos(fa) * 0.2)).normalized()
            f_pts = catmull_rom_pts([hand, hand + f_dir * 0.22, hand + f_dir * 0.44 + Vector((0, 0, -0.10))], 4)
            add_swept_tube(bm, f_pts, [0.028, 0.018, 0.005], "crystal_resin", segs=6)

        whip_ctrl = [
            (side * 0.32, 0.26, 2.24),
            (side * 0.95, 0.46, 2.68),
            (side * 1.58, 0.14, 2.34),
            (side * 1.72, -0.46, 1.68),
            (side * 1.46, -0.96, 1.18),
            (side * 1.64, -1.26, 1.44),
        ]
        w_pts = catmull_rom_pts(whip_ctrl, 6)
        add_swept_tube(bm, w_pts, [0.13, 0.11, 0.085, 0.062, 0.042, 0.018],
                       "bark_luminous", segs=10, fluted_amp=0.14, fluted_freq=5, twist=3.2)
        for wi in range(4, len(w_pts) - 2, 4):
            p = w_pts[wi]
            t_dir = (w_pts[wi + 1] - w_pts[wi - 1]).normalized()
            n_dir, b_dir = _ortho_frame(t_dir)
            s_dir = (n_dir * cos(wi * 1.3) + b_dir * sin(wi * 1.3) + Vector((0, 0, 0.4))).normalized()
            add_faceted_crystal(bm, p, s_dir, 0.24, 0.048, "crystal_resin", sides=5)
        tip = w_pts[-1]
        for bp in range(4):
            ba = bp * pi * 0.5
            add_sculpted_petal(bm, tip, (cos(ba) * 0.5, -0.7, sin(ba) * 0.5), (0, 0, 1),
                               length=0.28, width=0.14, thickness=0.025, cup=0.25, curl=0.2,
                               mat_key="chitin_venom", u_segs=4, v_segs=6)

    for si in range(7):
        sz = 1.28 + si * 0.20
        add_faceted_crystal(bm, (0.0, 0.26, sz), (0.0, 0.85, 0.52),
                            0.36 + 0.14 * sin((si / 6.0) * pi), 0.075,
                            "crystal_core" if si % 2 == 0 else "crystal_resin", sides=6)

    return finalize_and_export_fbx(
        "boss_vyr_bio_sovereign",
        "Bosses/boss_vyr_bio_sovereign.fbx",
        bm, target_h=3.70, max_horiz=3.80, is_interactable=False, tile_uv=1.4,
    )


def build_npc_vyr_cria_albina():
    """F6-13 (P0) [F]: Albino Hatchling of the Mother-Canopy (1.6 x 1.55 x 1.6 m, >= 7k tris)."""
    bm = bmesh.new()

    body_ctrl = [
        (0.0, -0.58, 1.06), (0.0, -0.44, 0.88), (0.0, -0.34, 0.64),
        (0.0, -0.14, 0.54), (0.0,  0.14, 0.50), (0.0,  0.40, 0.54),
        (0.0,  0.66, 0.44), (0.18, 0.90, 0.30), (0.44, 0.92, 0.24),
        (0.62, 0.68, 0.32),
    ]
    b_pts = catmull_rom_pts(body_ctrl, 6)
    b_rads = [0.095, 0.088, 0.145, 0.205, 0.160, 0.195, 0.125, 0.082, 0.052, 0.020]
    add_swept_tube(bm, b_pts, b_rads, "dragon_pearl", segs=16, ellip=(0.90, 1.05),
                   fluted_amp=0.025, fluted_freq=6, uv_v_scale=1.2)

    for idx in range(6, len(b_pts) - 6, 4):
        p = b_pts[idx]
        t_val = idx / float(len(b_pts))
        h_sp = 0.13 * (1.0 - 0.55 * t_val)
        add_faceted_crystal(bm, p + Vector((0, 0, 0.06)), (0.0, 0.45, 0.88),
                            h_sp, 0.026, "crystal_resin" if idx % 8 == 0 else "dragon_stained", sides=5)

    t_tip = b_pts[-1]
    t_dir = (b_pts[-1] - b_pts[-3]).normalized()
    for sgn in (-1.0, 1.0):
        fd = (t_dir + Vector((0.35 * sgn, -0.25, 0.15))).normalized()
        add_sculpted_petal(bm, t_tip - t_dir * 0.08, fd, (0, 0, 1),
                           length=0.28, width=0.14, thickness=0.018, cup=0.12, curl=0.15,
                           mat_key="dragon_stained", u_segs=5, v_segs=7)

    snout_pts = catmull_rom_pts([
        (0.0, -0.50, 1.10), (0.0, -0.64, 1.09), (0.0, -0.82, 1.04), (0.0, -0.94, 1.02)
    ], 5)
    add_swept_tube(bm, snout_pts, [0.135, 0.145, 0.095, 0.048], "dragon_pearl", segs=16, ellip=(0.95, 0.84))
    jaw_pts = catmull_rom_pts([(0.0, -0.58, 1.00), (0.0, -0.76, 0.96), (0.0, -0.89, 0.97)], 4)
    add_swept_tube(bm, jaw_pts, [0.095, 0.068, 0.036], "dragon_pearl", segs=12, ellip=(0.95, 0.65))
    for side in (-1.0, 1.0):
        h_pts = catmull_rom_pts([
            (side * 0.075, -0.60, 1.18), (side * 0.13, -0.46, 1.29), (side * 0.16, -0.30, 1.38),
        ], 5)
        add_swept_tube(bm, h_pts, [0.036, 0.024, 0.006], "crystal_resin", segs=10, fluted_amp=0.06, fluted_freq=5)
        add_sculpted_petal(bm, (side * 0.11, -0.56, 1.06),
                           (side * 0.72, 0.66, 0.18), (0, 0, 1),
                           length=0.22, width=0.11, thickness=0.016, cup=0.15, curl=0.18,
                           mat_key="dragon_stained", u_segs=4, v_segs=6)
        eye_p = Vector((side * 0.105, -0.72, 1.11))
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.046)
        for v in ret["verts"]:
            v.co += eye_p
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = MAT_IDX["crystal_core"]
            f.smooth = True
        add_swept_tube(bm, [(side * 0.07, -0.78, 1.14), (side * 0.125, -0.68, 1.16)],
                       [0.018, 0.020], "dragon_pearl", segs=8)
    add_faceted_crystal(bm, (0.0, -0.72, 1.16), (0.0, -0.6, 0.8), 0.075, 0.025, "crystal_core", sides=6)

    for side in (-1.0, 1.0):
        f_leg = catmull_rom_pts([
            (side * 0.16, -0.22, 0.54), (side * 0.22, -0.16, 0.34),
            (side * 0.22, -0.26, 0.14), (side * 0.23, -0.32, 0.03),
        ], 5)
        add_swept_tube(bm, f_leg, [0.095, 0.072, 0.056, 0.062], "dragon_pearl", segs=12)
        h_leg = catmull_rom_pts([
            (side * 0.18, 0.36, 0.54), (side * 0.26, 0.24, 0.34),
            (side * 0.26, 0.44, 0.18), (side * 0.25, 0.36, 0.03),
        ], 5)
        add_swept_tube(bm, h_leg, [0.115, 0.084, 0.060, 0.064], "dragon_pearl", segs=12)
        for paw in (f_leg[-1], h_leg[-1]):
            for ti in (-1, 0, 1):
                ta = ti * 0.35
                t_end = paw + Vector((sin(ta) * 0.09, -cos(ta) * 0.11, -0.02))
                add_swept_tube(bm, [paw, paw.lerp(t_end, 0.65) + Vector((0, 0, 0.015)), t_end],
                               [0.024, 0.018, 0.008], "crystal_resin", segs=7)

    # Spread cathedral stained-glass wings lifted gracefully higher to hit 1.55m spec height!
    for side in (-1.0, 1.0):
        add_stained_glass_wing(
            bm, root=(side * 0.14, -0.06, 0.68), side_sign=side,
            span=0.80, chord=0.60,
            mat_frame="dragon_pearl", mat_glass="dragon_stained",
            sweep_back=0.32, lift=1.18,
        )

    return finalize_and_export_fbx(
        "npc_vyr_cria_albina",
        "NPCs/npc_vyr_cria_albina.fbx",
        bm, target_h=1.55, max_horiz=1.95, is_interactable=True, tile_uv=0.9,
    )


# ==============================================================================
# 6B. BESPOKE AAA ARCHITECTURE BUILDERS (7 MONUMENTAL MODELS)
# ==============================================================================

def build_arch_vyr_mother_canopy_trunk():
    """F6-06 (P0): Colossal Mother-Canopy World-Tree Trunk (58 x 108 x 58 m, inspired 1:1 by loading_selva_vyr.jpg)."""
    bm = bmesh.new()

    # 1. MASSIVE SPIRALING ANCIENT IRONWOOD CENTRAL TRUNK (Z = 0..72m)
    trunk_pts = catmull_rom_pts([
        (0.0, 0.0, 0.0), (0.8, -0.6, 18.0), (-0.9, 0.8, 38.0),
        (0.6, -0.4, 56.0), (0.0, 0.0, 74.0)
    ], 6)
    trunk_rads = [11.5, 8.2, 6.8, 7.6, 5.2]
    add_swept_tube(bm, trunk_pts, trunk_rads, "bark_luminous", segs=22,
                   fluted_amp=0.18, fluted_freq=8, twist=pi * 1.15, uv_v_scale=0.09)

    # 2. EIGHT COLOSSAL ARCHED BUTTRESS ROOTS GRIPPING EARTH TO R=28m (iconic loading art silhouette!)
    for i in range(8):
        ang = 2.0 * pi * i / 8.0 + 0.22 * sin(i * 1.7)
        r_far = 25.5 + 3.0 * cos(i * 2.3)
        r_mid = 14.5 + 2.0 * sin(i * 1.5)
        h_join = 22.0 + (i % 3) * 6.5
        ctrl = [
            (cos(ang - 0.14) * 5.2, sin(ang - 0.14) * 5.2, h_join),
            (cos(ang - 0.05) * r_mid, sin(ang - 0.05) * r_mid, h_join * 0.44),
            (cos(ang + 0.06) * (r_far * 0.82), sin(ang + 0.06) * (r_far * 0.82), 5.2),
            (cos(ang + 0.10) * r_far, sin(ang + 0.10) * r_far, 0.0),
        ]
        rpts = catmull_rom_pts(ctrl, 6)
        add_swept_tube(bm, rpts, [3.6, 2.7, 2.0, 1.15],
                       "bark_luminous" if i % 2 == 0 else "bark_ancient",
                       segs=12, fluted_amp=0.16, fluted_freq=5, twist=0.8, uv_v_scale=0.10)
        # Secondary root fork arching off each main buttress
        s_ang = ang + 0.30
        s_ctrl = [
            rpts[len(rpts) // 2],
            (cos(s_ang) * (r_far * 0.72), sin(s_ang) * (r_far * 0.72), 4.2),
            (cos(s_ang + 0.08) * (r_far * 0.94), sin(s_ang + 0.08) * (r_far * 0.94), 0.0),
        ]
        add_swept_tube(bm, catmull_rom_pts(s_ctrl, 5), [1.7, 1.2, 0.7], "bark_ancient", segs=9, fluted_amp=0.12)

    # 3. GLOWING AQUAMARINE-EMERALD CATHEDRAL CRYSTAL CLUSTER AT TRUNK CROWN FORK (Z = 60..84m!)
    add_crystal_cluster(bm, (0.0, 0.0, 62.0), count=9, max_h=22.0, max_r=3.2,
                        mat_key="crystal_resin", core_mat="crystal_core", seed=106, spread_deg=32.0)

    # 4. EIGHT COLOSSAL SPREADING BOUGHS + LAYERED LUMINOUS CANOPY FROND CLUSTERS (Z = 58..108m!)
    for i in range(8):
        ang = 2.0 * pi * i / 8.0 + pi / 8.0
        b_len = 24.0 + (i % 2) * 5.0
        b_h0 = 56.0 + (i % 3) * 5.0
        b_h1 = 84.0 + (i % 2) * 10.0
        b_ctrl = [
            (cos(ang) * 3.8, sin(ang) * 3.8, b_h0),
            (cos(ang + 0.08) * (b_len * 0.52), sin(ang + 0.08) * (b_len * 0.52), b_h0 + (b_h1 - b_h0) * 0.62),
            (cos(ang - 0.06) * b_len, sin(ang - 0.06) * b_len, b_h1),
        ]
        b_pts = catmull_rom_pts(b_ctrl, 6)
        add_swept_tube(bm, b_pts, [3.2, 2.0, 0.95], "bark_luminous", segs=10, fluted_amp=0.14, twist=1.0, uv_v_scale=0.10)
        # Sculpted frost-aquamarine/emerald foliage frond canopy clusters (NOT spheres!)
        tip = b_pts[-1]
        mid = b_pts[len(b_pts) // 2]
        add_foliage_cluster(bm, tip + Vector((0, 0, 3.0)), 9.5, 9.5, 6.0,
                            mat_key="petal_biolum", count=14, leaf_len=9.5, leaf_w=4.2,
                            seed=100 + i, accent_mat="dragon_stained")
        add_foliage_cluster(bm, mid + Vector((0, 0, 4.5)), 7.5, 7.5, 4.8,
                            mat_key="chitin_dark", count=10, leaf_len=7.8, leaf_w=3.6,
                            seed=200 + i, accent_mat="petal_radiant")
        # Cascading hanging bioluminescent vines from boughs
        for vi in range(2):
            vp = b_pts[3 + vi * 4]
            add_hanging_vine(bm, vp, length=14.0 + vi * 5.0, radius=0.38,
                             mat_key="bark_luminous", bead_mat="crystal_core", seed=i * 7 + vi, sway=1.8)

    # Crown apex canopy dome cluster reaching Z = 108m
    add_foliage_cluster(bm, (0, 0, 94.0), 16.0, 16.0, 10.0,
                        mat_key="dragon_stained", count=20, leaf_len=12.5, leaf_w=5.2,
                        seed=309, accent_mat="petal_radiant")

    # Giant bioluminescent shelf-fungi rings along trunk
    for fi in range(6):
        fa = fi * 1.18
        fz = 16.0 + fi * 7.2
        add_mushroom_cap(bm, (cos(fa) * 7.4, sin(fa) * 7.4, fz), radius=3.6, height=1.6,
                         mat_top="petal_radiant", mat_gill="crystal_resin",
                         segs_u=16, segs_v=6, tilt=(0.22 * sin(fa), -0.22 * cos(fa)), spot_mat=None)

    return finalize_and_export_fbx(
        "arch_vyr_mother_canopy_trunk",
        "Architecture/arch_vyr_mother_canopy_trunk.fbx",
        bm, target_h=108.0, max_horiz=62.0, is_interactable=False, tile_uv=8.0,
    )


def build_arch_vyr_dredge_spore_gate():
    """F6-07 (P0) [F]: Alchemical Floodgate & Living Spore Barrier (14.0 x 10.2 x 4.0 m, < 24m)."""
    bm = bmesh.new()

    # 1. HEAVY BLACKENED-IRON & BRASS ORDER BULKHEAD FRAME (X=-7..+7, Z=0..10.2, Y=-2..+2)
    for side in (-1.0, 1.0):
        px = side * 5.6
        # Stepped buttressed steel pier
        add_beveled_box(bm, (px, 0.0, 0.7), (2.8, 3.8, 1.4), "brass_dredge", bevel_w=0.12, taper_top=0.92)
        add_beveled_box(bm, (px, 0.0, 4.8), (2.2, 3.2, 7.2), "brass_dredge", bevel_w=0.10, taper_top=0.88)
        add_beveled_box(bm, (px, 0.0, 8.9), (2.6, 3.6, 1.2), "brass_dredge", bevel_w=0.10)
        # Angled outer hydraulic buttress strut + pressure piston
        add_truss_beam(bm, (side * 6.8, 0.0, 0.4), (side * 5.8, 0.0, 7.8), 0.72, "brass_dredge", bays=5)
        add_swept_tube(bm, [(side * 4.4, -1.55, 1.4), (side * 4.4, -1.55, 7.6)], [0.22, 0.16], "brass_incendiary", segs=12)
        add_bolted_flange(bm, (side * 4.4, -1.55, 4.5), (0, 0, 1), 0.34, 0.14, "brass_dredge", bolts=8)
        # Top hazard warning beacon
        add_lathe_profile(bm, (px, 0.0, 9.75), [(0.45, -0.25), (0.38, 0.15), (0.28, 0.45), (0.0, 0.52)],
                          "crystal_core", segs=12)

    # Massive overhead gantry lintel beam + top crenellated armor plates
    add_beveled_box(bm, (0.0, 0.0, 9.0), (13.6, 3.4, 1.9), "brass_dredge", bevel_w=0.12)
    add_beveled_box(bm, (0.0, -1.55, 9.0), (8.2, 0.65, 1.15), "brass_incendiary", bevel_w=0.08)
    for hx in (-4.0, -2.0, 0.0, 2.0, 4.0):
        add_beveled_box(bm, (hx, 0.0, 10.0), (1.1, 2.2, 0.55), "brass_dredge", bevel_w=0.06, taper_top=0.78)

    # 2. TWIN INTERLOCKING ARMORED CHEMICAL BULKHEAD DOORS WITH CENTRAL LOCK SEAL
    for side in (-1.0, 1.0):
        dx = side * 2.25
        add_beveled_box(bm, (dx, 0.0, 4.15), (4.35, 1.35, 7.9), "brass_dredge", bevel_w=0.10)
        # Chevron armored blast ribs across door face (front & back)
        for rz in (1.4, 3.0, 4.6, 6.2):
            for fy in (-0.72, 0.72):
                add_beveled_box(bm, (dx, fy, rz), (3.8, 0.28, 0.42), "brass_incendiary",
                                rot_euler=(0, side * 0.14, 0), bevel_w=0.04)
    # Central circular hydraulic pressure lock seal (front & back)
    for fy, ny in ((-0.82, -1.0), (0.82, 1.0)):
        add_bolted_flange(bm, (0.0, fy, 4.3), (0, ny, 0), 1.65, 0.28, "brass_dredge", bolts=12)
        add_lathe_profile(bm, (0.0, fy + ny * 0.12, 4.3),
                          [(0.0, -0.10), (1.12, -0.06), (1.12, 0.08), (0.0, 0.22)],
                          "crystal_core", segs=18, axis="Y")
        add_valve_wheel(bm, (0.0, fy + ny * 0.36, 4.3), (0, ny, 0), 0.92, "brass_dredge", spokes=6)

    # 3. CHOKING LIVING BIOLUMINESCENT SPORE VINE BARRIER OVERGROWING THE GATE!
    vine_curves = [
        [(-6.6, -1.6, 0.1), (-4.2, -1.4, 2.6), (-1.4, -1.1, 5.2), (2.2, -1.1, 3.4), (5.8, -1.5, 0.2)],
        [(6.5, -1.4, 0.2), (3.6, -1.3, 4.4), (0.2, -1.2, 6.8), (-3.8, -1.4, 7.6), (-6.2, -1.2, 9.6)],
        [(-5.4, 1.5, 0.1), (-2.4, 1.2, 3.6), (1.8, 1.1, 6.0), (5.6, 1.5, 8.2)],
        [(5.2, 1.4, 0.1), (1.6, 1.1, 2.5), (-2.0, 1.2, 4.8), (-5.8, 1.5, 6.6)],
    ]
    for vi, vc in enumerate(vine_curves):
        vpts = catmull_rom_pts(vc, 6)
        add_swept_tube(bm, vpts, [0.42, 0.34, 0.28, 0.24, 0.18],
                       "bark_luminous" if vi % 2 == 0 else "chitin_venom",
                       segs=10, fluted_amp=0.14, fluted_freq=5, twist=2.4)
        # Glowing spore pods & crystal blooms bursting along the vines
        for k in range(3, len(vpts) - 2, 5):
            add_crystal_cluster(bm, vpts[k], count=4, max_h=0.95, max_r=0.22,
                                mat_key="petal_radiant", core_mat="crystal_core", seed=vi * 17 + k, spread_deg=48.0)

    return finalize_and_export_fbx(
        "arch_vyr_dredge_spore_gate",
        "Architecture/arch_vyr_dredge_spore_gate.fbx",
        bm, target_h=10.2, max_horiz=14.0, is_interactable=True, tile_uv=2.4,
    )


def build_arch_vyr_alchemical_dredge_crane():
    """F6-08 (P0): Order Incendiary Chemical Dredge Gantry Crane (14 x 17 x 10 m)."""
    bm = bmesh.new()

    # 1. FOUR ANGLED A-FRAME STEEL LATTICE TRUSS LEGS ON HEAVY BEVELED FOOTPLATES
    leg_bases = [(-6.2, -4.2, 0.0), (-6.2, 4.2, 0.0), (6.2, -4.2, 0.0), (6.2, 4.2, 0.0)]
    leg_tops  = [(-4.8, -1.6, 14.2), (-4.8, 1.6, 14.2), (4.8, -1.6, 14.2), (4.8, 1.6, 14.2)]
    for b, t in zip(leg_bases, leg_tops):
        add_beveled_box(bm, (b[0], b[1], 0.45), (2.2, 2.2, 0.9), "brass_dredge", bevel_w=0.10, taper_top=0.82)
        add_truss_beam(bm, (b[0], b[1], 0.8), t, width=1.15, mat_key="brass_dredge", bays=8)
    # Side horizontal tie-trusses connecting front & back legs on each side
    for sx in (-5.5, 5.5):
        add_truss_beam(bm, (sx, -2.9, 7.2), (sx, 2.9, 7.2), width=0.85, mat_key="brass_dredge", bays=4)
        add_truss_beam(bm, (sx * 0.88, -1.6, 14.2), (sx * 0.88, 1.6, 14.2), width=0.95, mat_key="brass_dredge", bays=3)

    # 2. OVERHEAD BOX-TRUSS GANTRY BRIDGE, CATWALK & TWIN SMOKESTACKS
    add_truss_beam(bm, (-6.8, -1.4, 14.4), (6.8, -1.4, 14.4), width=1.25, mat_key="brass_dredge", bays=9)
    add_truss_beam(bm, (-6.8,  1.4, 14.4), (6.8,  1.4, 14.4), width=1.25, mat_key="brass_dredge", bays=9)
    add_beveled_box(bm, (0.0, 0.0, 15.25), (13.8, 3.6, 0.55), "brass_dredge", bevel_w=0.06)
    # Twin elevated alchemical exhaust smokestacks & side pressurized fuel tanks
    for sx in (-5.0, 5.0):
        add_swept_tube(bm, [(sx, 0.0, 15.4), (sx, 0.0, 17.6)], [0.58, 0.48], "brass_incendiary", segs=14)
        add_bolted_flange(bm, (sx, 0.0, 17.3), (0, 0, 1), 0.68, 0.16, "brass_dredge", bolts=8)
        # Side reserve chemical tank strapped to leg side
        add_lathe_profile(bm, (sx * 1.15, 0.0, 8.8),
                          [(0.0, -2.1), (0.92, -1.8), (0.96, 1.8), (0.0, 2.1)], "crystal_core", segs=16)
        for rz in (7.4, 8.8, 10.2):
            add_bolted_flange(bm, (sx * 1.15, 0.0, rz), (0, 0, 1), 1.08, 0.16, "brass_dredge", bolts=8)
        # Draped heavy chemical siphon hose from reserve tank up to gantry trolley
        hpts = catmull_rom_pts([(sx * 1.15, 0.0, 10.8), (sx * 0.72, -1.1, 13.4), (sx * 0.18, -0.4, 13.8)], 6)
        add_swept_tube(bm, hpts, [0.22, 0.19, 0.18], "brass_incendiary", segs=10, fluted_amp=0.14, fluted_freq=8)

    # 3. MOBILE TROLLEY CARRIAGE & SUSPENDED GLOWING INCENDIARY TANK CLAW
    add_beveled_box(bm, (0.0, 0.0, 13.6), (3.4, 3.2, 1.4), "brass_dredge", bevel_w=0.10)
    # Twin steel hoist cables down to claw assembly
    for cy in (-0.7, 0.7):
        add_swept_tube(bm, [(0.0, cy, 13.0), (0.0, cy, 8.2)], [0.09, 0.09], "brass_dredge", segs=8)
    # Claw hub + 4 articulated gripping jaws cradling a massive glowing orange-amber incendiary tank!
    add_beveled_box(bm, (0.0, 0.0, 8.0), (2.4, 2.4, 0.85), "brass_dredge", bevel_w=0.08)
    add_lathe_profile(bm, (0.0, 0.0, 5.4),
                      [(0.0, -2.2), (1.35, -1.8), (1.42, 1.8), (0.0, 2.2)], "crystal_core", segs=20)
    for rz in (3.9, 5.4, 6.9):
        add_bolted_flange(bm, (0.0, 0.0, rz), (0, 0, 1), 1.56, 0.18, "brass_dredge", bolts=10)
    for ci in range(4):
        ca = ci * pi * 0.5 + pi * 0.25
        c_pts = catmull_rom_pts([
            (cos(ca) * 1.1, sin(ca) * 1.1, 7.8),
            (cos(ca) * 2.1, sin(ca) * 2.1, 6.2),
            (cos(ca) * 1.85, sin(ca) * 1.85, 4.1),
            (cos(ca) * 1.25, sin(ca) * 1.25, 3.1),
        ], 5)
        add_swept_tube(bm, c_pts, [0.24, 0.20, 0.17, 0.09], "brass_dredge", segs=8, smooth=False)

    # 4. ENCROACHING BIOLUMINESCENT JUNGLE VINES COILING UP WEST LEG (environmental storytelling!)
    v_pts = catmull_rom_pts([
        (-7.0, -4.8, 0.0), (-6.0, -3.5, 2.8), (-6.3, -4.4, 5.6), (-5.4, -3.1, 8.4)
    ], 6)
    add_swept_tube(bm, v_pts, [0.34, 0.24, 0.18, 0.10], "bark_luminous", segs=8, fluted_amp=0.14)

    return finalize_and_export_fbx(
        "arch_vyr_alchemical_dredge_crane",
        "Architecture/arch_vyr_alchemical_dredge_crane.fbx",
        bm, target_h=17.0, max_horiz=15.0, is_interactable=False, tile_uv=2.8,
    )


def build_arch_vyr_root_arch():
    """F6-09 (P1): Monumental Living Root Bridge Arch (19 x 12.5 x 8 m, wide clear walkthrough)."""
    bm = bmesh.new()

    # 1. SIX MASSIVE BRAIDED GNARLED BANYAN ROOTS FORMING A SOARING CATHEDRAL ARCH
    # Clean central walkthrough ~11.5m wide x 8.5m tall!
    for i in range(6):
        y_off = (i - 2.5) * 1.10
        h_peak = 11.4 + 1.1 * sin(i * 1.3)
        x_span = 9.0 + 0.65 * cos(i * 1.7)
        ctrl = [
            (-x_span, y_off * 1.25, 0.0),
            (-x_span * 0.84, y_off * 0.95 + sin(i) * 0.6, h_peak * 0.56),
            (-x_span * 0.36, y_off * 0.72 - cos(i) * 0.5, h_peak * 0.96),
            (0.0, y_off * 0.65 + sin(i * 2.0) * 0.4, h_peak),
            (x_span * 0.36, y_off * 0.72 + cos(i) * 0.5, h_peak * 0.95),
            (x_span * 0.84, y_off * 0.95 - sin(i) * 0.6, h_peak * 0.56),
            (x_span, y_off * 1.25, 0.0),
        ]
        pts = catmull_rom_pts(ctrl, 6)
        rads = [1.35, 1.05, 0.85, 0.78, 0.85, 1.05, 1.35]
        add_swept_tube(bm, pts, rads,
                       "bark_luminous" if i % 2 == 0 else "bark_ancient",
                       segs=11, fluted_amp=0.16, fluted_freq=6, twist=pi * 1.6, uv_v_scale=0.22)

    # 2. BUTTRESSED MOSSY PIER FOOTINGS & SPIRAL TENDRILS (matching loading_selva_vyr.jpg!)
    for side in (-1.0, 1.0):
        add_rock_massif(bm, (side * 8.8, 0.0, 1.5), 3.2, 4.2, 2.2, "moss_rock", subdivisions=3, seed=int(side * 10 + 50))
        # Sweeping buttress anchor roots flaring out
        for k in (-1, 0, 1):
            b_ctrl = [
                (side * 7.6, k * 1.8, 4.2),
                (side * 9.8, k * 2.6, 1.8),
                (side * 10.6, k * 3.1, 0.0),
            ]
            add_swept_tube(bm, catmull_rom_pts(b_ctrl, 5), [0.85, 0.65, 0.40], "bark_luminous", segs=9, fluted_amp=0.14)
        # Iconic curling spiral bioluminescent violet-cyan crest tendril soaring off the arch shoulders!
        sp_ctrl = [
            (side * 4.8, -1.2, 9.6),
            (side * 7.2, -1.6, 11.4),
            (side * 8.6, -1.4, 12.6),
            (side * 8.0, -1.1, 13.3),
            (side * 7.1, -1.0, 12.6),
        ]
        add_swept_tube(bm, catmull_rom_pts(sp_ctrl, 6), [0.44, 0.30, 0.20, 0.14, 0.06],
                       "chitin_venom" if side < 0 else "petal_radiant", segs=8, fluted_amp=0.08)

    # 3. GLOWING TURQUOISE SHELF-FUNGI & HANGING MOSS VINES FRAMING SIDES (center clear!)
    for side in (-1.0, 1.0):
        for fz, fx, fr in [(3.2, 7.6, 1.15), (5.8, 6.8, 1.35), (8.4, 5.2, 1.05)]:
            add_mushroom_cap(bm, (side * fx, -2.4, fz), radius=fr, height=fr * 0.42,
                             mat_top="petal_radiant", mat_gill="crystal_resin",
                             segs_u=16, segs_v=6, tilt=(0.18, -side * 0.25), spot_mat="crystal_core")
        # Hanging bioluminescent vines framing outer edges (keeping X in [-4.5..4.5] clear for players)
        for vx in (5.2, 6.4):
            add_hanging_vine(bm, (side * vx, -1.8, 8.8), length=3.8, radius=0.12,
                             mat_key="bark_luminous", bead_mat="petal_radiant", seed=int(vx * 10 + side), sway=0.45)

    return finalize_and_export_fbx(
        "arch_vyr_root_arch",
        "Architecture/arch_vyr_root_arch.fbx",
        bm, target_h=12.5, max_horiz=20.0, is_interactable=False, tile_uv=2.8,
    )


def build_arch_vyr_nursery_stained_arch():
    """F6-10 (P1): Organic Stained-Glass Draconic Nursery Archway (12 x 11 x 3.6 m)."""
    bm = bmesh.new()

    # 1. LIVING PALE SILVER-GOLD TWISTED BRANCH COLUMNS & POINTED GOTHIC-ORGANIC ARCH
    # Clean central walkthrough ~6.4m wide x 7.6m tall!
    for side in (-1.0, 1.0):
        # Stepped pearlescent stone & root plinth
        add_beveled_box(bm, (side * 4.5, 0.0, 0.45), (2.6, 3.2, 0.9), "dragon_pearl", bevel_w=0.10, taper_top=0.90)
        # 3 braided pale silver-gold living trunks rising & curving to pointed Gothic apex
        for k in range(3):
            yo = (k - 1) * 0.72
            ctrl = [
                (side * (4.8 + k * 0.18), yo, 0.6),
                (side * (4.6 - k * 0.12), yo * 0.85, 4.6),
                (side * 3.1, yo * 0.65, 8.2),
                (side * 0.15, yo * 0.40, 10.6),
            ]
            add_swept_tube(bm, catmull_rom_pts(ctrl, 6), [0.46, 0.36, 0.28, 0.22],
                           "dragon_pearl" if k != 1 else "bark_luminous",
                           segs=10, fluted_amp=0.10, fluted_freq=5, twist=1.5)
        # Outer Gothic buttress branch framing stained-glass wing lancet bay
        o_ctrl = [
            (side * 5.7, 0.0, 0.4),
            (side * 5.8, 0.0, 4.4),
            (side * 4.5, 0.0, 7.6),
            (side * 2.1, 0.0, 9.6),
            (0.0, 0.0, 10.9),
        ]
        add_swept_tube(bm, catmull_rom_pts(o_ctrl, 6), [0.42, 0.34, 0.28, 0.24, 0.18], "dragon_pearl", segs=10)

        # 2. TRANSLUCENT STAINED-GLASS DRAGON-WING MOTIF LANCET PANELS IN SIDE BAYS
        # Sculpted translucent wing-panel filling the bay between inner & outer column (X=4.6..5.6, Z=1.2..7.0)
        add_beveled_box(bm, (side * 5.15, 0.0, 4.1), (0.95, 0.22, 5.6), "dragon_stained", bevel_w=0.04)
        # Diagonal filigree gold rib tracery across side lancet
        for tz in (2.2, 3.8, 5.4):
            add_swept_tube(bm, [(side * 4.6, 0.0, tz), (side * 5.7, 0.0, tz + 0.9)], [0.06, 0.06], "dragon_pearl", segs=6)
            add_swept_tube(bm, [(side * 5.7, 0.0, tz), (side * 4.6, 0.0, tz + 0.9)], [0.06, 0.06], "dragon_pearl", segs=6)
        # Stained-glass dragon wing spandrel fanning from upper shoulder!
        add_stained_glass_wing(bm, (side * 3.6, 0.0, 7.4), side_sign=side, span=2.4, chord=0.9,
                               mat_frame="dragon_pearl", mat_glass="crystal_resin", sweep_back=0.05, lift=0.55)
        # Glowing crystal buds at plinth feet
        add_crystal_cluster(bm, (side * 4.8, -1.25, 0.8), count=5, max_h=1.45, max_r=0.22,
                            mat_key="crystal_resin", core_mat="crystal_core", seed=40 + int(side * 5))

    # 3. CENTRAL GOTHIC ROSE MEDALLION & RADIANT CRYSTAL KEYSTONE AT APEX (Z = 8.4..11.2m)
    add_bolted_flange(bm, (0.0, 0.0, 9.4), (0, 1, 0), 1.15, 0.36, "dragon_pearl", bolts=10)
    add_lathe_profile(bm, (0.0, 0.0, 9.4), [(0.0, -0.18), (0.88, -0.14), (0.88, 0.14), (0.0, 0.18)],
                      "crystal_core", segs=16, axis="Y")
    add_crystal_cluster(bm, (0.0, 0.0, 10.2), count=5, max_h=1.6, max_r=0.28,
                        mat_key="crystal_resin", core_mat="crystal_core", seed=99, spread_deg=28.0)

    return finalize_and_export_fbx(
        "arch_vyr_nursery_stained_arch",
        "Architecture/arch_vyr_nursery_stained_arch.fbx",
        bm, target_h=11.0, max_horiz=12.4, is_interactable=False, tile_uv=2.2,
    )


def build_arch_vyr_sanctuary_arch():
    """F6-11 (P1): Ancient Anunnaki Jungle Sanctuary Stone Arch (13 x 12 x 4 m)."""
    bm = bmesh.new()

    # 1. WEATHERED MOSSY BASALT STEPPED PILLARS WITH BRONZE ANUNNAKI CAPITALS (clear span 7.4m x 8.4m)
    for side in (-1.0, 1.0):
        px = side * 4.85
        # 2-tier stepped stone plinth
        add_beveled_box(bm, (px, 0.0, 0.45), (3.0, 3.8, 0.9), "moss_rock", bevel_w=0.12, taper_top=0.92)
        add_beveled_box(bm, (px, 0.0, 1.25), (2.5, 3.2, 0.75), "moss_rock", bevel_w=0.10, taper_top=0.94)
        # Fluted carved basalt monolith shaft
        add_beveled_box(bm, (px, 0.0, 4.9), (2.15, 2.65, 6.6), "moss_rock", bevel_w=0.14, taper_top=0.90)
        # Inlaid Anunnaki bronze rune plates on front & back of pillar
        for fy in (-1.34, 1.34):
            add_beveled_box(bm, (px, fy, 4.8), (1.05, 0.18, 4.6), "brass_dredge", bevel_w=0.04)
            add_beveled_box(bm, (px, fy + (0.08 if fy > 0 else -0.08), 4.8), (0.36, 0.10, 3.8), "crystal_core", bevel_w=0.02)
        # Stepped bronze & stone capital
        add_beveled_box(bm, (px, 0.0, 8.55), (2.65, 3.25, 0.85), "brass_dredge", bevel_w=0.09, taper_top=1.08)

        # Coiling golden-veined ancient roots gripping each stone pillar!
        r_pts = []
        for s in range(14):
            t = s / 13.0
            a = side * (t * pi * 2.2)
            r_pts.append((px + cos(a) * 1.45, sin(a) * 1.65, 0.1 + t * 9.2))
        add_swept_tube(bm, r_pts, [0.42, 0.34, 0.24, 0.12], "bark_luminous", segs=9, fluted_amp=0.14)
        # Mossy rock outcrop + crystal sprout at pillar base
        add_rock_massif(bm, (px + side * 1.2, -0.6, 0.9), 1.35, 1.45, 1.1, "moss_vivid", subdivisions=2, seed=int(px * 10))
        add_crystal_cluster(bm, (px + side * 0.9, -1.4, 0.8), count=4, max_h=1.5, max_r=0.22,
                            mat_key="crystal_resin", core_mat="crystal_core", seed=77 + int(side * 3))

    # 2. VAULTED ANUNNAKI STONE & BRONZE ARCH LINTEL + RADIANT KEYSTONE CRYSTAL
    arch_ctrl = [(-5.4, 0.0, 8.6), (-3.2, 0.0, 10.6), (0.0, 0.0, 11.4), (3.2, 0.0, 10.6), (5.4, 0.0, 8.6)]
    apts = catmull_rom_pts(arch_ctrl, 6)
    add_swept_tube(bm, apts, [1.45, 1.35, 1.48, 1.35, 1.45], "moss_rock",
                   segs=8, ellip=(1.0, 1.25), smooth=False)
    # Recessed inner golden bronze arch rib
    inner_ctrl = [(-4.4, 0.0, 8.1), (-2.6, 0.0, 9.7), (0.0, 0.0, 10.3), (2.6, 0.0, 9.7), (4.4, 0.0, 8.1)]
    add_swept_tube(bm, catmull_rom_pts(inner_ctrl, 6), [0.42, 0.36, 0.44, 0.36, 0.42], "brass_dredge", segs=8, smooth=False)
    # Carved stepped crown pediment & glowing life-crystal keystone
    add_beveled_box(bm, (0.0, 0.0, 11.4), (3.2, 3.0, 1.2), "moss_rock", bevel_w=0.10, taper_top=0.72)
    add_crystal_cluster(bm, (0.0, 0.0, 11.4), count=5, max_h=1.9, max_r=0.36,
                        mat_key="crystal_resin", core_mat="crystal_core", seed=111, spread_deg=30.0)
    # Glowing shelf fungi on arch crown
    for fx, fz in [(-3.4, 10.2), (3.6, 10.0)]:
        add_mushroom_cap(bm, (fx, -1.5, fz), radius=0.95, height=0.45,
                         mat_top="petal_biolum", mat_gill="crystal_resin", segs_u=14, segs_v=5, spot_mat="crystal_core")

    return finalize_and_export_fbx(
        "arch_vyr_sanctuary_arch",
        "Architecture/arch_vyr_sanctuary_arch.fbx",
        bm, target_h=12.0, max_horiz=13.5, is_interactable=False, tile_uv=2.6,
    )


def build_arch_vyr_alchemical_pipeline():
    """F6-12 (P1): Order Alchemical Extraction Pipeline Wall (15.0 x 8.5 x 3.6 m)."""
    bm = bmesh.new()

    # 1. FOUR HEAVY RIVETED SUPPORT STANCHIONS WITH A-FRAME GUSSETS & FOOTING PADS
    stanchion_xs = [-6.4, -2.15, 2.15, 6.4]
    for sx in stanchion_xs:
        add_beveled_box(bm, (sx, 0.0, 0.45), (1.5, 3.4, 0.9), "brass_dredge", bevel_w=0.08, taper_top=0.88)
        add_beveled_box(bm, (sx, 0.0, 4.35), (0.95, 2.6, 7.2), "brass_dredge", bevel_w=0.07, taper_top=0.78)
        # Angled steel bracing struts front & back
        for sy in (-1.0, 1.0):
            add_swept_tube(bm, [(sx, sy * 1.55, 0.7), (sx, sy * 0.85, 6.8)], [0.16, 0.14], "brass_dredge", segs=8)
        # Top cap beacon & pressure gauge tower
        add_beveled_box(bm, (sx, 0.0, 8.15), (1.35, 2.35, 0.65), "brass_dredge", bevel_w=0.06)
        add_lathe_profile(bm, (sx, 0.0, 8.6), [(0.26, -0.14), (0.24, 0.14), (0.0, 0.25)], "crystal_core", segs=10)

    # Retaining lower armored blast wall & upper catwalk girder
    add_beveled_box(bm, (0.0, 0.35, 1.35), (14.4, 1.25, 2.7), "brass_dredge", bevel_w=0.08)
    add_beveled_box(bm, (0.0, 0.0, 7.65), (14.8, 2.1, 0.45), "brass_dredge", bevel_w=0.05)

    # 2. THREE TIERED MASSIVE CHEMICAL CONDUIT PIPES + BOLTED FLANGES + VALVES + GLASS SIGHT-TUBES
    pipe_specs = [
        (2.6, -0.55, 0.62, "brass_dredge"),
        (4.6, -0.40, 0.72, "brass_dredge"),
        (6.4, -0.30, 0.54, "brass_incendiary"),
    ]
    for pz, py, pr, pmat in pipe_specs:
        # Left & right armored pipe spans flanking central glowing glass sight-tubes!
        add_swept_tube(bm, [(-7.5, py, pz), (-2.1, py, pz)], [pr, pr], pmat, segs=16)
        add_swept_tube(bm, [(2.1, py, pz), (7.5, py, pz)], [pr, pr], pmat, segs=16)
        # Central glowing volatile fluid glass sight-tube (X = -2.1..+2.1)
        add_swept_tube(bm, [(-2.1, py, pz), (2.1, py, pz)], [pr * 0.88, pr * 0.88], "crystal_core", segs=16)
        # Protective steel cage ribs over glass sight-tube
        for ca in (0.4, 1.9, 3.5, 5.1):
            add_swept_tube(bm, [(-2.1, py + cos(ca) * pr * 1.02, pz + sin(ca) * pr * 1.02),
                                (2.1, py + cos(ca) * pr * 1.02, pz + sin(ca) * pr * 1.02)],
                           [0.06, 0.06], "brass_dredge", segs=6)
        # Bolted flanges along entire pipe run
        for fx in (-7.2, -4.3, -2.1, 0.0, 2.1, 4.3, 7.2):
            add_bolted_flange(bm, (fx, py, pz), (1, 0, 0), pr * 1.24, 0.18, "brass_dredge", bolts=8)

    # 3D spoked brass hand-wheel valves + curved bypass pipes + pressure gauges on front
    for vx, vz in [(-4.3, 2.6), (0.0, 4.6), (4.3, 2.6), (-4.3, 6.4), (4.3, 6.4)]:
        add_valve_wheel(bm, (vx, -1.45, vz), (0, -1, 0), 0.56, "brass_incendiary", spokes=5)
    for bx in (-4.3, 4.3):
        bpts = catmull_rom_pts([(bx, -0.55, 2.6), (bx + 0.65, -1.20, 3.6), (bx, -0.40, 4.6)], 5)
        add_swept_tube(bm, bpts, [0.18, 0.16, 0.18], "brass_dredge", segs=10)

    # 3. BIOLUMINESCENT JUNGLE VINES & SPORES INVADING THE PIPELINE STANCHIONS
    for side in (-1.0, 1.0):
        vpts = catmull_rom_pts([
            (side * 6.8, -1.6, 0.0), (side * 5.8, -1.3, 2.4),
            (side * 4.5, -1.1, 4.8), (side * 2.8, -1.1, 6.6),
        ], 6)
        add_swept_tube(bm, vpts, [0.30, 0.24, 0.18, 0.10], "bark_luminous", segs=8, fluted_amp=0.14)
        add_crystal_cluster(bm, (side * 6.4, -1.6, 0.5), count=4, max_h=1.25, max_r=0.22,
                            mat_key="chitin_venom", core_mat="petal_radiant", seed=int(side * 20 + 80))

    return finalize_and_export_fbx(
        "arch_vyr_alchemical_pipeline",
        "Architecture/arch_vyr_alchemical_pipeline.fbx",
        bm, target_h=8.5, max_horiz=15.4, is_interactable=False, tile_uv=2.4,
    )

# ==============================================================================
# 6C. BESPOKE AAA FLORA & PUZZLE BUILDERS (13 MODELS)
# ==============================================================================

def _add_braided_root_pedestal(bm, base_r=1.35, top_r=0.45, h=1.25, count=7, seed=1):
    """Shared organic braided mossy root pedestal base with tapered sinuous toes for Mother-Flowers."""
    add_rock_massif(bm, (0, 0, h * 0.24), base_r * 0.88, base_r * 0.88, h * 0.42, "moss_vivid", subdivisions=3, seed=seed)
    for i in range(count):
        a = 2.0 * pi * i / count + 0.15 * sin(i + seed)
        ctrl = [
            (cos(a - 0.10) * (base_r * 1.08), sin(a - 0.10) * (base_r * 1.08), 0.01),
            (cos(a + 0.06) * (base_r * 0.82), sin(a + 0.06) * (base_r * 0.82), h * 0.26),
            (cos(a + 0.30) * (base_r * 0.54), sin(a + 0.30) * (base_r * 0.54), h * 0.62),
            (cos(a + 0.60) * top_r, sin(a + 0.60) * top_r, h),
        ]
        add_swept_tube(bm, catmull_rom_pts(ctrl, 5), [0.05, 0.18, 0.15, 0.10],
                       "bark_luminous" if i % 2 == 0 else "bark_ancient", segs=9, fluted_amp=0.16, twist=1.5)


def build_flora_vyr_mother_flower_alpha():
    """F6-14 (P0) [F]: Mother-Flower Alpha — Biological Winds (3.4 x 3.8 x 3.4 m)."""
    bm = bmesh.new()
    _add_braided_root_pedestal(bm, base_r=1.38, top_r=0.42, h=1.20, count=7, seed=14)

    # Sinuous fluted emerald floral stem rising to chalice heart (Z = 0.8..2.35)
    stem_pts = catmull_rom_pts([(0, 0, 0.7), (0.14, -0.10, 1.45), (-0.08, 0.08, 2.05), (0, 0, 2.45)], 5)
    add_swept_tube(bm, stem_pts, [0.36, 0.26, 0.22, 0.34], "chitin_dark", segs=14, fluted_amp=0.12, fluted_freq=6, twist=1.5)
    # Sculpted green calyx sepals cradling blossom base
    for i in range(6):
        a = 2.0 * pi * i / 6.0
        add_sculpted_petal(bm, (cos(a) * 0.22, sin(a) * 0.22, 2.25),
                           (cos(a) * 0.92, sin(a) * 0.92, -0.22), (0, 0, 1),
                           length=1.15, width=0.52, thickness=0.06, cup=0.16, curl=0.42,
                           mat_key="chitin_dark", u_segs=6, v_segs=8)

    # 3 Tiered Whorls of Sweeping Wind-Sail Turquoise-Emerald Lotus-Orchid Petals!
    tiers = [
        (6, 0.0,       1.68, 0.86, 0.32, 0.24, 0.38, "petal_biolum"),
        (6, pi / 6.0,  1.45, 0.72, 0.62, 0.30, 0.26, "petal_radiant"),
        (6, 0.0,       1.10, 0.50, 0.86, 0.36, 0.14, "petal_radiant"),
    ]
    for n, off, plen, pwid, elev, cup, curl, mk in tiers:
        for i in range(n):
            a = 2.0 * pi * i / n + off
            d = Vector((cos(a) * cos(elev), sin(a) * cos(elev), sin(elev))).normalized()
            add_sculpted_petal(bm, (cos(a) * 0.18, sin(a) * 0.18, 2.42), d, (0, 0, 1),
                               length=plen, width=pwid, thickness=0.055,
                               cup=cup, curl=curl, ruffle_amp=0.07, ruffle_freq=6.0,
                               mat_key=mk, u_segs=8, v_segs=11)

    # 8 Curving Golden-Cyan Stamen Filaments surrounding a Levitating Faceted Pollen Crystal Orb!
    for i in range(8):
        a = 2.0 * pi * i / 8.0
        st = catmull_rom_pts([
            (cos(a) * 0.12, sin(a) * 0.12, 2.45),
            (cos(a + 0.18) * 0.56, sin(a + 0.18) * 0.56, 3.05),
            (cos(a + 0.35) * 0.42, sin(a + 0.35) * 0.42, 3.55),
        ], 5)
        add_swept_tube(bm, st, [0.036, 0.024, 0.014], "crystal_resin", segs=6)
        ret = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.075)
        for v in ret["verts"]:
            v.co += st[-1]
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = MAT_IDX["crystal_core"]
            f.smooth = True

    # Levitating Central Radiant Pollen Crystal Orb (Z = 3.12m)
    add_crystal_cluster(bm, (0, 0, 2.75), count=7, max_h=0.88, max_r=0.22,
                        mat_key="crystal_core", core_mat="crystal_core", seed=141, spread_deg=52.0)

    return finalize_and_export_fbx(
        "flora_vyr_mother_flower_alpha",
        "Flora/flora_vyr_mother_flower_alpha.fbx",
        bm, target_h=3.80, max_horiz=3.60, is_interactable=True, tile_uv=1.4,
    )


def build_flora_vyr_mother_flower_beta():
    """F6-15 (P0) [F]: Mother-Flower Beta — Canopy Ducts (3.4 x 3.8 x 3.4 m)."""
    bm = bmesh.new()
    _add_braided_root_pedestal(bm, base_r=1.35, top_r=0.46, h=1.10, count=6, seed=15)

    # Sculpted acoustic trumpet-bell chalice blossom rising from Z=0.9 to Z=3.45!
    bell_prof = [
        (0.42, 0.85), (0.34, 1.35), (0.48, 1.85), (0.78, 2.35),
        (1.18, 2.78), (1.42, 3.05), (1.28, 3.18), (0.85, 2.82), (0.42, 2.15), (0.0, 1.95),
    ]
    add_lathe_profile(bm, (0, 0, 0), bell_prof, "petal_radiant", segs=24, flute_amp=0.14, flute_freq=6)

    # 6 Flaring Scalloped Outer Trumpet Petals framing the chalice rim
    for i in range(6):
        a = 2.0 * pi * i / 6.0
        add_sculpted_petal(bm, (cos(a) * 0.92, sin(a) * 0.92, 2.65),
                           (cos(a) * 0.72, sin(a) * 0.72, 0.68), (0, 0, 1),
                           length=1.18, width=0.82, thickness=0.06, cup=0.24, curl=0.45,
                           ruffle_amp=0.08, ruffle_freq=5.0,
                           mat_key="petal_biolum" if i % 2 == 0 else "crystal_resin", u_segs=7, v_segs=10)

    # 6 Coiled Bioluminescent Jade-Violet Wind-Flute Tendrils curving upward like organ pipes!
    for i in range(6):
        a = 2.0 * pi * i / 6.0 + pi / 6.0
        h_flute = 3.25 + (i % 3) * 0.28
        f_ctrl = [
            (cos(a) * 1.15, sin(a) * 1.15, 0.45),
            (cos(a + 0.30) * 1.35, sin(a + 0.30) * 1.35, 1.55),
            (cos(a + 0.50) * 1.12, sin(a + 0.50) * 1.12, 2.65),
            (cos(a + 0.40) * 0.88, sin(a + 0.40) * 0.88, h_flute),
        ]
        fpts = catmull_rom_pts(f_ctrl, 6)
        add_swept_tube(bm, fpts, [0.16, 0.13, 0.11, 0.16], "chitin_venom", segs=10, fluted_amp=0.10)
        # Flared glowing amber acoustic mouth at flute tip
        add_lathe_profile(bm, fpts[-1], [(0.12, -0.05), (0.20, 0.08), (0.14, 0.14), (0.0, 0.05)],
                          "crystal_core", segs=12)

    # Honeycombed Glowing Golden-Amber Crystal Pollen Chamber nestled inside the chalice!
    add_crystal_cluster(bm, (0, 0, 2.25), count=9, max_h=1.25, max_r=0.22,
                        mat_key="crystal_resin", core_mat="crystal_core", seed=152, spread_deg=36.0)

    return finalize_and_export_fbx(
        "flora_vyr_mother_flower_beta",
        "Flora/flora_vyr_mother_flower_beta.fbx",
        bm, target_h=3.80, max_horiz=3.60, is_interactable=True, tile_uv=1.4,
    )


def build_flora_vyr_mother_flower_gamma():
    """F6-16 (P0) [F]: Mother-Flower Gamma — Toxic Cloud Seal (3.6 x 4.0 x 3.6 m)."""
    bm = bmesh.new()
    _add_braided_root_pedestal(bm, base_r=1.48, top_r=0.52, h=1.18, count=8, seed=16)

    # Crystal-inlaid root plinth crown
    add_crystal_cluster(bm, (0, 0, 0.72), count=8, max_h=1.35, max_r=0.24,
                        mat_key="crystal_resin", core_mat="crystal_core", seed=160, spread_deg=60.0)

    # Sculpted crystal-veined floral pedestal column
    add_lathe_profile(bm, (0, 0, 1.05),
                      [(0.52, 0.0), (0.38, 0.45), (0.44, 0.95), (0.72, 1.32), (0.52, 1.48)],
                      "dragon_pearl", segs=18, flute_amp=0.08, flute_freq=8)

    # 3 Concentric Crystalline Crown Petal Tiers (alternating frosted opal stained-glass & radiant emerald-violet!)
    crown_tiers = [
        (8, 0.0,       1.72, 0.74, 0.25, 0.26, 0.28, "dragon_stained"),
        (8, pi / 8.0,  1.48, 0.62, 0.64, 0.30, 0.16, "petal_radiant"),
        (6, 0.0,       1.18, 0.46, 1.02, 0.28, 0.04, "dragon_stained"),
    ]
    for n, off, plen, pwid, elev, cup, curl, mk in crown_tiers:
        for i in range(n):
            a = 2.0 * pi * i / n + off
            d = Vector((cos(a) * cos(elev), sin(a) * cos(elev), sin(elev))).normalized()
            add_sculpted_petal(bm, (cos(a) * 0.24, sin(a) * 0.24, 2.38), d, (0, 0, 1),
                               length=plen, width=pwid, thickness=0.06,
                               cup=cup, curl=curl, tip_sharp=1.55,
                               ruffle_amp=0.05, ruffle_freq=5.0,
                               mat_key=mk, u_segs=7, v_segs=10)

    # Purifying Multi-Faceted Aquamarine-Gold Crystal Heart Spire reaching Z=4.0m!
    add_crystal_cluster(bm, (0, 0, 2.42), count=7, max_h=1.58, max_r=0.26,
                        mat_key="crystal_core", core_mat="crystal_core", seed=166, spread_deg=26.0)
    # Sweeping halo of 4 luminous spore tendrils arcing above the crystal crown
    for i in range(4):
        a = pi * 0.5 * i + pi * 0.25
        h_ctrl = [
            (cos(a) * 0.85, sin(a) * 0.85, 2.35),
            (cos(a + 0.4) * 1.15, sin(a + 0.4) * 1.15, 3.25),
            (cos(a + 0.9) * 0.65, sin(a + 0.9) * 0.65, 3.85),
        ]
        add_swept_tube(bm, catmull_rom_pts(h_ctrl, 6), [0.075, 0.05, 0.02], "petal_radiant", segs=7)

    return finalize_and_export_fbx(
        "flora_vyr_mother_flower_gamma",
        "Flora/flora_vyr_mother_flower_gamma.fbx",
        bm, target_h=4.00, max_horiz=3.80, is_interactable=True, tile_uv=1.4,
    )


def build_flora_vyr_canopy_tree_01():
    """F6-21 (P1): Giant Vyr Canopy Tree 01 (11 x 19 x 11 m — buttressed roots & layered sculpted fronds)."""
    bm = bmesh.new()

    # S-curved furrowed trunk (Z = 0..13.5m)
    t_pts = catmull_rom_pts([(0, 0, 0.0), (0.45, -0.35, 4.5), (-0.40, 0.30, 9.2), (0.15, -0.10, 13.8)], 6)
    add_swept_tube(bm, t_pts, [1.55, 1.12, 0.92, 0.68], "bark_luminous",
                   segs=14, fluted_amp=0.16, fluted_freq=6, twist=1.4, uv_v_scale=0.22)

    # 6 Wide Buttressed Roots gripping Z=0
    for i in range(6):
        a = 2.0 * pi * i / 6.0 + 0.2 * sin(i)
        r_ctrl = [
            (cos(a) * 0.85, sin(a) * 0.85, 3.8),
            (cos(a + 0.12) * 2.45, sin(a + 0.12) * 2.45, 1.4),
            (cos(a + 0.18) * 3.85, sin(a + 0.18) * 3.85, 0.0),
        ]
        add_swept_tube(bm, catmull_rom_pts(r_ctrl, 5), [0.68, 0.45, 0.22],
                       "bark_luminous" if i % 2 == 0 else "bark_ancient", segs=9, fluted_amp=0.14)

    # 6 Spreading Primary Boughs + Layered Sculpted Botanical Frond Clusters (ZERO spheres!)
    for i in range(6):
        a = 2.0 * pi * i / 6.0 + pi / 6.0
        b_h0 = 10.5 + (i % 3) * 1.1
        b_len = 4.6 + (i % 2) * 0.8
        b_h1 = 15.6 + (i % 2) * 1.4
        b_ctrl = [
            (cos(a) * 0.45, sin(a) * 0.45, b_h0),
            (cos(a + 0.10) * (b_len * 0.55), sin(a + 0.10) * (b_len * 0.55), b_h0 + 3.2),
            (cos(a - 0.05) * b_len, sin(a - 0.05) * b_len, b_h1),
        ]
        b_pts = catmull_rom_pts(b_ctrl, 5)
        add_swept_tube(bm, b_pts, [0.52, 0.34, 0.18], "bark_ancient", segs=8, fluted_amp=0.10)
        add_foliage_cluster(bm, b_pts[-1] + Vector((0, 0, 0.6)), 2.8, 2.8, 1.8,
                            mat_key="chitin_dark", count=14, leaf_len=2.9, leaf_w=1.35,
                            seed=210 + i, accent_mat="petal_biolum")
        # Hanging luminous cyan moss vine curtains
        add_hanging_vine(bm, b_pts[len(b_pts) // 2], length=4.2 + (i % 2) * 1.5, radius=0.08,
                         mat_key="bark_luminous", bead_mat="petal_radiant", seed=210 + i, sway=0.45)

    # Upper crown canopy dome cluster reaching Z=19m
    add_foliage_cluster(bm, (0, 0, 17.2), 3.6, 3.6, 2.2,
                        mat_key="chitin_dark", count=18, leaf_len=3.4, leaf_w=1.55,
                        seed=219, accent_mat="petal_radiant")
    # Glowing shelf fungi on lower trunk
    for fi in range(4):
        fa = fi * 1.65
        add_mushroom_cap(bm, (cos(fa) * 1.15, sin(fa) * 1.15, 2.8 + fi * 1.6), radius=0.62, height=0.28,
                         mat_top="petal_radiant", mat_gill="crystal_resin", segs_u=14, segs_v=5, spot_mat=None)

    return finalize_and_export_fbx(
        "flora_vyr_canopy_tree_01",
        "Flora/flora_vyr_canopy_tree_01.fbx",
        bm, target_h=19.0, max_horiz=12.0, is_interactable=False, tile_uv=2.8,
    )


def build_flora_vyr_canopy_tree_02():
    """F6-22 (P1): Giant Vyr Canopy Tree 02 (11 x 20 x 11 m — overarching mangrove stilt-roots & umbrella crown)."""
    bm = bmesh.new()

    # Overarching twisted mangrove trunk leaning dramatically and arching back
    t_pts = catmull_rom_pts([
        (0.0, 0.0, 2.4), (-0.9, 0.5, 6.2), (-1.4, -0.4, 10.6),
        (-0.5, -0.6, 14.5), (0.4, 0.2, 17.4),
    ], 6)
    add_swept_tube(bm, t_pts, [1.25, 1.05, 0.88, 0.72, 0.45], "bark_ancient",
                   segs=14, fluted_amp=0.18, fluted_freq=7, twist=2.2, uv_v_scale=0.22)

    # 7 High Arching Mangrove Stilt-Roots lifting trunk off ground
    for i in range(7):
        a = 2.0 * pi * i / 7.0
        s_ctrl = [
            (-0.2 + cos(a) * 0.6, sin(a) * 0.6, 4.6 + (i % 2) * 1.2),
            (cos(a + 0.15) * 2.4, sin(a + 0.15) * 2.4, 2.8),
            (cos(a + 0.08) * 3.6, sin(a + 0.08) * 3.6, 0.0),
        ]
        add_swept_tube(bm, catmull_rom_pts(s_ctrl, 6), [0.46, 0.36, 0.24],
                       "bark_luminous" if i % 2 == 0 else "bark_ancient", segs=9, fluted_amp=0.12)

    # Ascending spiral rings of glowing turquoise shelf-fungi climbing the trunk
    for fi in range(8):
        t = (fi + 1) / 9.5
        idx = min(len(t_pts) - 1, int(t * (len(t_pts) - 1)))
        p = t_pts[idx]
        fa = fi * 1.15
        add_mushroom_cap(bm, p + Vector((cos(fa) * 0.95, sin(fa) * 0.95, 0.0)),
                         radius=0.72 - fi * 0.03, height=0.30,
                         mat_top="petal_biolum", mat_gill="crystal_resin",
                         segs_u=14, segs_v=5, tilt=(0.15 * sin(fa), -0.15 * cos(fa)), spot_mat="crystal_core")

    # Broad Umbrella Crown of 7 Sweeping Boughs + Emerald & Violet-Spore Fronds
    for i in range(7):
        a = 2.0 * pi * i / 7.0
        b_len = 5.0 + 0.7 * cos(i * 2.0)
        b_ctrl = [
            t_pts[-5],
            t_pts[-3] + Vector((cos(a) * b_len * 0.55, sin(a) * b_len * 0.55, 1.8)),
            t_pts[-1] + Vector((cos(a) * b_len, sin(a) * b_len, 1.2 + (i % 2) * 0.8)),
        ]
        b_pts = catmull_rom_pts(b_ctrl, 5)
        add_swept_tube(bm, b_pts, [0.46, 0.28, 0.14], "bark_luminous", segs=8)
        add_foliage_cluster(bm, b_pts[-1] + Vector((0, 0, 0.5)), 2.7, 2.7, 1.4,
                            mat_key="chitin_dark", count=13, leaf_len=2.8, leaf_w=1.25,
                            seed=220 + i, accent_mat="chitin_venom")
        add_hanging_vine(bm, b_pts[-2], length=5.2, radius=0.075,
                         mat_key="bark_luminous", bead_mat="petal_biolum", seed=225 + i, sway=0.55)

    add_foliage_cluster(bm, t_pts[-1] + Vector((0, 0, 1.6)), 3.8, 3.8, 1.8,
                        mat_key="moss_vivid", count=16, leaf_len=3.2, leaf_w=1.45,
                        seed=229, accent_mat="petal_radiant")

    return finalize_and_export_fbx(
        "flora_vyr_canopy_tree_02",
        "Flora/flora_vyr_canopy_tree_02.fbx",
        bm, target_h=20.0, max_horiz=12.0, is_interactable=False, tile_uv=2.8,
    )


def build_flora_vyr_glass_canopy_a():
    """F6-23 (P1): Bioluminescent Stained-Glass Tree A (9 x 15 x 9 m — calligraphic silver trunk & glass fronds)."""
    bm = bmesh.new()

    # Graceful braided pale silver-jade twin-spiral trunk (Z = 0..10.2m)
    for strand in (-1.0, 1.0):
        pts = []
        for s in range(14):
            t = s / 13.0
            a = strand * (t * pi * 1.4) + (0 if strand > 0 else pi)
            rad = 0.42 * (1.0 - 0.55 * t)
            pts.append((cos(a) * rad, sin(a) * rad, t * 10.2))
        add_swept_tube(bm, pts, [0.58, 0.46, 0.34, 0.24], "dragon_pearl", segs=12, fluted_amp=0.08, twist=1.2)

    # 5 Sculpted silver-pearl buttress roots + crystal base buds
    for i in range(5):
        a = 2.0 * pi * i / 5.0
        add_swept_tube(bm, catmull_rom_pts([(cos(a) * 0.5, sin(a) * 0.5, 2.4),
                                            (cos(a) * 1.8, sin(a) * 1.8, 0.9),
                                            (cos(a) * 2.8, sin(a) * 2.8, 0.0)], 5),
                       [0.36, 0.24, 0.12], "dragon_pearl", segs=8)
    add_crystal_cluster(bm, (0, 0, 0.4), count=6, max_h=1.9, max_r=0.28,
                        mat_key="crystal_resin", core_mat="crystal_core", seed=230, spread_deg=44.0)

    # 6 Sweeping Calligraphic Branches bearing Cathedral Stained-Glass Wing-Fronds!
    for i in range(6):
        a = 2.0 * pi * i / 6.0
        b_h0 = 7.2 + (i % 3) * 0.9
        b_len = 3.8 + (i % 2) * 0.6
        b_ctrl = [
            (cos(a) * 0.3, sin(a) * 0.3, b_h0),
            (cos(a + 0.15) * (b_len * 0.55), sin(a + 0.15) * (b_len * 0.55), b_h0 + 2.8),
            (cos(a) * b_len, sin(a) * b_len, b_h0 + 4.4),
        ]
        b_pts = catmull_rom_pts(b_ctrl, 5)
        add_swept_tube(bm, b_pts, [0.32, 0.22, 0.11], "dragon_pearl", segs=8)
        tip = b_pts[-1]
        # Lush layered stained-glass cathedral frond crown on every branch!
        add_foliage_cluster(bm, tip + Vector((0, 0, 0.45)), 2.2, 2.2, 1.4,
                            mat_key="dragon_stained", count=11, leaf_len=2.65, leaf_w=1.18,
                            seed=231 + i, accent_mat="petal_radiant")
        for fi in range(5):
            fa = a + (fi - 2) * 0.44
            elev = 0.22 + (2 - abs(fi - 2)) * 0.18
            d = Vector((cos(fa) * cos(elev), sin(fa) * cos(elev), sin(elev))).normalized()
            add_sculpted_petal(bm, tip - d * 0.3, d, (0, 0, 1),
                               length=2.85, width=1.28, thickness=0.07,
                               cup=0.18, curl=0.22, tip_sharp=1.55,
                               mat_key="crystal_resin" if fi % 2 == 0 else "dragon_stained",
                               u_segs=5, v_segs=8)
        add_faceted_crystal(bm, b_pts[len(b_pts) // 2], (cos(a), sin(a), 1.4), 1.65, 0.24, "crystal_core", sides=6)

    # Full lush crown stained-glass lotus canopy at apex (Z=15m)
    add_foliage_cluster(bm, (0, 0, 12.6), 3.2, 3.2, 1.9,
                        mat_key="petal_radiant", count=14, leaf_len=3.1, leaf_w=1.35,
                        seed=239, accent_mat="dragon_stained")
    for i in range(6):
        a = 2.0 * pi * i / 6.0
        add_sculpted_petal(bm, (0, 0, 11.4), (cos(a) * 0.55, sin(a) * 0.55, 0.82), (0, 0, 1),
                           length=3.4, width=1.38, thickness=0.08, cup=0.22, curl=0.16,
                           mat_key="dragon_stained", u_segs=5, v_segs=8)

    return finalize_and_export_fbx(
        "flora_vyr_glass_canopy_a",
        "Flora/flora_vyr_glass_canopy_a.fbx",
        bm, target_h=15.0, max_horiz=9.5, is_interactable=False, tile_uv=2.4,
    )


def build_flora_vyr_glass_canopy_b():
    """F6-24 (P1): Bioluminescent Stained-Glass Tree B (9 x 15.5 x 9 m — weeping willow crystal prism curtains)."""
    bm = bmesh.new()

    # Graceful arching silver-jade willow trunk
    t_pts = catmull_rom_pts([(0, 0, 0.0), (0.35, 0.2, 4.2), (-0.25, -0.15, 8.8), (0.0, 0.0, 12.6)], 6)
    add_swept_tube(bm, t_pts, [1.15, 0.85, 0.65, 0.42], "dragon_pearl", segs=14, fluted_amp=0.10, twist=1.6)
    for i in range(5):
        a = 2.0 * pi * i / 5.0
        add_swept_tube(bm, catmull_rom_pts([(cos(a) * 0.6, sin(a) * 0.6, 2.2),
                                            (cos(a) * 2.2, sin(a) * 2.2, 0.7),
                                            (cos(a) * 3.1, sin(a) * 3.1, 0.0)], 5),
                       [0.40, 0.26, 0.14], "bark_luminous", segs=8)

    # 8 Arching Weeping Willow Boughs + 24 Hanging Faceted Crystal Prism Chime Curtains!
    for i in range(8):
        a = 2.0 * pi * i / 8.0
        b_len = 4.2 + (i % 2) * 0.5
        b_h = 11.4 + (i % 3) * 0.7
        b_ctrl = [
            (cos(a) * 0.3, sin(a) * 0.3, b_h),
            (cos(a) * (b_len * 0.52), sin(a) * (b_len * 0.52), b_h + 2.6),
            (cos(a) * b_len, sin(a) * b_len, b_h + 1.0),
            (cos(a) * (b_len * 1.06), sin(a) * (b_len * 1.06), b_h - 1.2),
        ]
        b_pts = catmull_rom_pts(b_ctrl, 5)
        add_swept_tube(bm, b_pts, [0.34, 0.24, 0.14, 0.08], "dragon_pearl", segs=8)
        # Crown stained-glass leaves atop arch crest
        add_foliage_cluster(bm, b_pts[len(b_pts) // 2] + Vector((0, 0, 0.6)), 1.8, 1.8, 1.0,
                            mat_key="dragon_stained", count=7, leaf_len=2.1, leaf_w=0.92,
                            seed=240 + i, accent_mat="petal_biolum")
        # 3 Hanging Crystal Prism Chime Curtains per bough!
        for ci, idx_p in enumerate((len(b_pts) // 2, len(b_pts) - 4, len(b_pts) - 1)):
            top_p = b_pts[idx_p]
            drop_len = 4.2 + (ci + i) % 3 * 1.15
            add_swept_tube(bm, [top_p, top_p - Vector((0, 0, drop_len))], [0.04, 0.025], "dragon_pearl", segs=5)
            # 3 faceted crystal prism pendants strung vertically along each hanging chime!
            for pi_k in range(3):
                pz = top_p.z - drop_len * (0.30 + pi_k * 0.32)
                mk = ["crystal_resin", "dragon_stained", "crystal_core"][(i + ci + pi_k) % 3]
                add_faceted_crystal(bm, (top_p.x, top_p.y, pz + 0.45), (0, 0, -1), 0.92, 0.16, mk, sides=6)

    # Crown apex crystal chandelier
    add_crystal_cluster(bm, (0, 0, 12.6), count=6, max_h=2.8, max_r=0.35,
                        mat_key="dragon_stained", core_mat="crystal_core", seed=249, spread_deg=35.0)

    return finalize_and_export_fbx(
        "flora_vyr_glass_canopy_b",
        "Flora/flora_vyr_glass_canopy_b.fbx",
        bm, target_h=15.5, max_horiz=9.6, is_interactable=False, tile_uv=2.4,
    )


def build_flora_vyr_giant_mushroom_01():
    """F6-25 (P1): Giant Bioluminescent Mushroom Cluster 01 (4.6 x 6.0 x 4.6 m — umbrella caps & 3D gills)."""
    bm = bmesh.new()

    # Mossy root base mound
    add_rock_massif(bm, (0, 0, 0.42), 1.65, 1.55, 0.65, "moss_rock", subdivisions=3, seed=25)

    # 1 Colossal Hero Mushroom + 2 Medium Flanking + 3 Baby Mushrooms
    mush_specs = [
        # (base_xy, mid_xy, top_xyz, stalk_r_bot, stalk_r_top, cap_r, cap_h, tilt, mat_top)
        ((0.0, 0.0),   (0.28, -0.18), (0.12, -0.10, 4.95), 0.56, 0.36, 2.25, 1.15, (0.08, -0.10), "petal_radiant"),
        ((-1.15, -0.55), (-1.45, -0.68), (-1.42, -0.65, 3.25), 0.36, 0.24, 1.42, 0.78, (0.16, 0.24), "petal_biolum"),
        ((1.10, 0.62),  (1.38, 0.80),  (1.32, 0.78, 2.65), 0.32, 0.21, 1.24, 0.68, (-0.18, -0.22), "petal_radiant"),
        ((0.85, -1.05), (1.02, -1.20), (1.05, -1.18, 1.48), 0.18, 0.12, 0.68, 0.40, (0.20, -0.15), "petal_biolum"),
        ((-0.88, 0.98), (-1.05, 1.15), (-1.08, 1.12, 1.25), 0.16, 0.10, 0.58, 0.35, (-0.18, 0.18), "petal_radiant"),
    ]
    for (bx, by), (mx, my), (tx, ty, tz), rb, rt, cr, ch, tilt, mtop in mush_specs:
        s_pts = catmull_rom_pts([(bx, by, 0.0), (mx, my, tz * 0.48), (tx, ty, tz + ch * 0.22)], 6)
        add_swept_tube(bm, s_pts, [rb * 1.15, rb * 0.78, rt], "dragon_pearl",
                       segs=14, fluted_amp=0.08, fluted_freq=8, uv_v_scale=0.6)
        # Sculpted mushroom annulus ring collar on main stalks
        if cr > 1.0:
            ring_p = s_pts[len(s_pts) * 2 // 3]
            add_lathe_profile(bm, ring_p, [(rt * 0.9, -0.08), (rt * 1.55, 0.0), (rt * 1.15, 0.12), (rt * 0.85, 0.16)],
                              "petal_biolum", segs=16)
        add_mushroom_cap(bm, (tx, ty, tz), radius=cr, height=ch,
                         mat_top=mtop, mat_gill="crystal_resin",
                         ruffle_amp=0.09, ruffle_freq=7, segs_u=26, segs_v=10,
                         bell=0.25, tilt=tilt, add_veil=False, spot_mat="crystal_core")

    return finalize_and_export_fbx(
        "flora_vyr_giant_mushroom_01",
        "Flora/flora_vyr_giant_mushroom_01.fbx",
        bm, target_h=6.00, max_horiz=4.80, is_interactable=False, tile_uv=1.8,
    )


def build_flora_vyr_giant_mushroom_02():
    """F6-26 (P1): Giant Bioluminescent Mushroom Cluster 02 (4.6 x 6.2 x 4.6 m — tiered bell caps & lacy spore veils)."""
    bm = bmesh.new()
    add_rock_massif(bm, (0, 0, 0.45), 1.65, 1.65, 0.70, "moss_vivid", subdivisions=3, seed=26)

    # 3 Graceful Arching Stalks with Bell Caps + Cascading Lacy Spore Veils + Tiered Shelf Sub-Caps!
    specs = [
        ((0.0, 0.0),   (-0.22, 0.18), (0.05, -0.08, 4.95), 0.48, 0.30, 1.85, 1.30, (0.08, 0.08), "chitin_venom"),
        ((-1.05, 0.48), (-1.42, 0.65), (-1.35, 0.60, 3.45), 0.34, 0.22, 1.32, 0.96, (-0.12, 0.22), "petal_biolum"),
        ((1.05, -0.52), (1.38, -0.68), (1.30, -0.64, 2.75), 0.30, 0.20, 1.18, 0.85, (0.18, -0.20), "chitin_venom"),
    ]
    for idx, ((bx, by), (mx, my), (tx, ty, tz), rb, rt, cr, ch, tilt, mtop) in enumerate(specs):
        s_pts = catmull_rom_pts([(bx, by, 0.0), (mx, my, tz * 0.52), (tx, ty, tz + ch * 0.28)], 6)
        add_swept_tube(bm, s_pts, [rb * 1.1, rb * 0.72, rt], "bark_luminous",
                       segs=14, fluted_amp=0.10, fluted_freq=7, twist=1.0)
        # Main bell cap with lacy translucent spore veil skirt cascading underneath!
        add_mushroom_cap(bm, (tx, ty, tz), radius=cr, height=ch,
                         mat_top=mtop, mat_gill="crystal_core",
                         ruffle_amp=0.12, ruffle_freq=9, segs_u=26, segs_v=10,
                         bell=0.58, tilt=tilt, add_veil=True, mat_veil="dragon_stained", spot_mat="crystal_core")
        # Secondary pagoda shelf cap halfway up stalk
        mid_p = s_pts[len(s_pts) // 2]
        add_mushroom_cap(bm, mid_p + Vector((0.35 * (1 if idx == 0 else -1), -0.25, 0.0)),
                         radius=cr * 0.52, height=ch * 0.42,
                         mat_top="petal_radiant", mat_gill="crystal_resin",
                         segs_u=18, segs_v=6, bell=0.40, add_veil=False, spot_mat=None)

    return finalize_and_export_fbx(
        "flora_vyr_giant_mushroom_02",
        "Flora/flora_vyr_giant_mushroom_02.fbx",
        bm, target_h=6.20, max_horiz=4.80, is_interactable=False, tile_uv=1.8,
    )


def build_flora_vyr_scorched_root_tree():
    """F6-27 (P2): Ancient Scorched Root Tree in 06d (9 x 14 x 9 m — charred split trunk & glowing ember fissures)."""
    bm = bmesh.new()

    # Split hollowed charred trunk built from 3 twisted gnarled bark shell-pillars revealing glowing ember core!
    for i in range(3):
        a = 2.0 * pi * i / 3.0
        ctrl = [
            (cos(a) * 1.15, sin(a) * 1.15, 0.0),
            (cos(a + 0.35) * 0.92, sin(a + 0.35) * 0.92, 4.0),
            (cos(a + 0.70) * 0.76, sin(a + 0.70) * 0.76, 8.2),
            (cos(a + 0.95) * 1.45, sin(a + 0.95) * 1.45, 11.4),
        ]
        add_swept_tube(bm, catmull_rom_pts(ctrl, 6), [0.85, 0.64, 0.48, 0.24],
                       "bark_scorched", segs=10, fluted_amp=0.22, fluted_freq=5, twist=1.6)

    # Smoldering glowing orange-amber ember heart fissure inside the hollow split trunk!
    add_swept_tube(bm, catmull_rom_pts([(0, 0, 0.6), (0.15, -0.1, 3.8), (-0.12, 0.1, 7.2)], 5),
                   [0.52, 0.44, 0.22], "brass_incendiary", segs=10, fluted_amp=0.18, fluted_freq=6)
    add_crystal_cluster(bm, (0, 0, 1.4), count=5, max_h=4.2, max_r=0.35,
                        mat_key="crystal_core", core_mat="brass_incendiary", seed=27, spread_deg=18.0)

    # 6 Gnarled Charred Buttress Roots gripping ground
    for i in range(6):
        a = 2.0 * pi * i / 6.0 + 0.25
        add_swept_tube(bm, catmull_rom_pts([(cos(a) * 0.9, sin(a) * 0.9, 2.8),
                                            (cos(a + 0.1) * 2.5, sin(a + 0.1) * 2.5, 1.1),
                                            (cos(a + 0.15) * 3.8, sin(a + 0.15) * 3.8, 0.0)], 5),
                       [0.54, 0.36, 0.16], "bark_scorched", segs=8, fluted_amp=0.18)

    # 7 Stark Claw-Like Bare Charred Dead Branches reaching skyward + fractured secondary twigs
    for i in range(7):
        a = 2.0 * pi * i / 7.0
        b_h0 = 7.2 + (i % 3) * 1.2
        b_len = 3.8 + (i % 2) * 0.9
        b_ctrl = [
            (cos(a) * 0.55, sin(a) * 0.55, b_h0),
            (cos(a + 0.18) * (b_len * 0.58), sin(a + 0.18) * (b_len * 0.58), b_h0 + 2.4),
            (cos(a - 0.10) * b_len, sin(a - 0.10) * b_len, b_h0 + 4.8 + (i % 2) * 0.9),
        ]
        b_pts = catmull_rom_pts(b_ctrl, 5)
        add_swept_tube(bm, b_pts, [0.36, 0.20, 0.06], "bark_scorched", segs=8, fluted_amp=0.16)
        # Clawed fork twig
        fork_p = b_pts[len(b_pts) // 2]
        f_end = fork_p + Vector((cos(a + 0.55) * 1.9, sin(a + 0.55) * 1.9, 1.8))
        add_swept_tube(bm, [fork_p, fork_p.lerp(f_end, 0.5) + Vector((0, 0, 0.4)), f_end],
                       [0.18, 0.11, 0.04], "bark_scorched", segs=6)

    return finalize_and_export_fbx(
        "flora_vyr_scorched_root_tree",
        "Flora/flora_vyr_scorched_root_tree.fbx",
        bm, target_h=14.0, max_horiz=9.4, is_interactable=False, tile_uv=2.4,
    )


def build_flora_vyr_venom_orchid_01():
    """F6-28 (P2): Venomous Bioluminescent Pitcher-Orchid 01 (3.0 x 2.8 x 3.0 m)."""
    bm = bmesh.new()
    add_rock_massif(bm, (0, 0, 0.22), 0.95, 0.95, 0.35, "moss_rock", subdivisions=2, seed=28)

    # Basal rosette of 7 glossy dark-emerald broad curving leaves
    for i in range(7):
        a = 2.0 * pi * i / 7.0
        add_sculpted_petal(bm, (cos(a) * 0.22, sin(a) * 0.22, 0.28),
                           (cos(a) * 0.90, sin(a) * 0.90, 0.42), (0, 0, 1),
                           length=1.45, width=0.64, thickness=0.05, cup=0.20, curl=0.52,
                           mat_key="chitin_dark", u_segs=6, v_segs=9)

    # Arched thorny stalk curving gracefully forward-up
    st_pts = catmull_rom_pts([(0, 0.22, 0.15), (0, 0.38, 1.15), (0, 0.12, 2.05), (0, -0.45, 2.45)], 6)
    add_swept_tube(bm, st_pts, [0.16, 0.12, 0.095, 0.075], "bark_ancient", segs=10, fluted_amp=0.10)
    # Thorns along curved stalk
    for k in range(3, len(st_pts) - 3, 3):
        add_faceted_crystal(bm, st_pts[k], (0.3 if k % 2 == 0 else -0.3, 0.7, 0.4), 0.22, 0.045, "chitin_venom", sides=5)

    # Bulbous glowing chartreuse-purple ribbed nectar pitcher pouch suspended beneath hood!
    pouch_c = Vector((0.0, -0.52, 1.55))
    pouch_prof = [
        (0.0, -0.68), (0.36, -0.52), (0.56, -0.15), (0.52, 0.28),
        (0.38, 0.56), (0.50, 0.68), (0.34, 0.66), (0.28, 0.35), (0.0, 0.15),
    ]
    add_lathe_profile(bm, pouch_c, pouch_prof, "crystal_core", segs=20, flute_amp=0.08, flute_freq=10)
    # Overhanging hooded orchid petals (deep-violet & neon-emerald)
    add_sculpted_petal(bm, (0, -0.35, 2.38), (0, -0.82, 0.35), (0, 0.2, 1),
                       length=1.25, width=0.98, thickness=0.055, cup=-0.34, curl=0.45,
                       ruffle_amp=0.08, ruffle_freq=6.0, mat_key="chitin_venom", u_segs=8, v_segs=10)
    for side in (-1.0, 1.0):
        add_sculpted_petal(bm, (side * 0.18, -0.38, 2.24), (side * 0.85, -0.45, 0.25), (0, 0, 1),
                           length=1.18, width=0.58, thickness=0.045, cup=0.22, curl=0.32,
                           mat_key="petal_biolum", u_segs=6, v_segs=9)
        # Curled venomous nectar tendril hanging from rim
        t_pts = catmull_rom_pts([(side * 0.32, -0.62, 2.15), (side * 0.68, -0.88, 1.75),
                                 (side * 0.52, -0.95, 1.20), (side * 0.72, -0.78, 0.98)], 5)
        add_swept_tube(bm, t_pts, [0.042, 0.028, 0.018, 0.008], "chitin_venom", segs=7)

    return finalize_and_export_fbx(
        "flora_vyr_venom_orchid_01",
        "Flora/flora_vyr_venom_orchid_01.fbx",
        bm, target_h=2.80, max_horiz=3.10, is_interactable=False, tile_uv=1.2,
    )


def build_flora_vyr_venom_orchid_02():
    """F6-29 (P2): Bioluminescent Star-Orchid Bouquet 02 (3.0 x 2.8 x 3.0 m)."""
    bm = bmesh.new()
    add_rock_massif(bm, (0, 0, 0.20), 0.95, 0.95, 0.32, "moss_vivid", subdivisions=2, seed=29)

    # 8 Arching glossy dark-emerald broad basal leaves
    for i in range(8):
        a = 2.0 * pi * i / 8.0
        add_sculpted_petal(bm, (cos(a) * 0.18, sin(a) * 0.18, 0.22),
                           (cos(a) * 0.88, sin(a) * 0.88, 0.45), (0, 0, 1),
                           length=1.42, width=0.54, thickness=0.045, cup=0.18, curl=0.50,
                           mat_key="chitin_dark", u_segs=5, v_segs=8)

    # Bouquet of 3 graceful Star-Shaped 6-Petal Aquamarine & Gold-Tipped Alien Orchids!
    bloom_specs = [
        ((0.0, 0.0, 0.2),   (0.10, -0.18, 1.45), (0.05, -0.25, 2.38), 0.96, Vector((0, -0.5, 0.86))),
        ((-0.18, 0.12, 0.2), (-0.75, 0.32, 1.20), (-0.92, 0.42, 1.85), 0.78, Vector((-0.65, 0.35, 0.68))),
        ((0.18, 0.10, 0.2),  (0.72, 0.26, 1.05),  (0.88, 0.35, 1.62),  0.74, Vector((0.68, 0.30, 0.66))),
    ]
    for b0, bm_pt, b1, b_rad, b_axis in bloom_specs:
        add_swept_tube(bm, catmull_rom_pts([b0, bm_pt, b1], 5), [0.11, 0.075, 0.055], "bark_luminous", segs=8)
        ax = b_axis.normalized()
        nv, bv = _ortho_frame(ax)
        for pi_k in range(6):
            pa = 2.0 * pi * pi_k / 6.0
            rad_dir = (nv * cos(pa) + bv * sin(pa))
            p_dir = (rad_dir * 0.86 + ax * 0.48).normalized()
            add_sculpted_petal(bm, b1, p_dir, ax,
                               length=b_rad, width=b_rad * 0.42, thickness=0.036,
                               cup=0.22, curl=0.25, tip_sharp=1.6,
                               mat_key="petal_radiant" if pi_k % 2 == 0 else "dragon_stained",
                               u_segs=6, v_segs=9)
        # Glowing golden crystal pollen core & 3 curled filaments
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=b_rad * 0.16)
        for v in ret["verts"]:
            v.co += Vector(b1) + ax * (b_rad * 0.14)
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = MAT_IDX["crystal_core"]
            f.smooth = True

    return finalize_and_export_fbx(
        "flora_vyr_venom_orchid_02",
        "Flora/flora_vyr_venom_orchid_02.fbx",
        bm, target_h=2.80, max_horiz=3.10, is_interactable=False, tile_uv=1.2,
    )


def build_flora_vyr_spore_bed():
    """F6-30 (P2): Glowing Spore Bed & Fungal Cluster (3.8 x 2.2 x 3.8 m)."""
    bm = bmesh.new()
    # Sculpted undulating mossy soil & volcanic rock mound
    add_rock_massif(bm, (0, 0, 0.42), 1.85, 1.80, 0.65, "moss_vivid", subdivisions=3, seed=30, strata=0.12)
    add_rock_massif(bm, (-0.85, 0.55, 0.36), 1.05, 0.95, 0.52, "moss_rock", subdivisions=2, seed=31)
    add_rock_massif(bm, (0.90, -0.45, 0.32), 0.95, 1.05, 0.48, "moss_rock", subdivisions=2, seed=32)

    # 9 Bulbous Ribbed Glowing Spore Pods + Open-Tipped Cups
    rng = random.Random(300)
    for i in range(9):
        a = i * 2.39996
        r_off = 0.25 + (i / 9.0) * 1.25
        px, py = cos(a) * r_off, sin(a) * r_off
        h = rng.uniform(0.65, 1.48) * (1.15 - 0.35 * (r_off / 1.5))
        rad = rng.uniform(0.22, 0.38)
        prof = [(0.0, 0.0), (rad * 0.72, 0.08), (rad * 1.05, h * 0.48),
                (rad * 0.85, h * 0.82), (rad * 0.42, h * 0.96), (0.0, h * 0.80)]
        mk = ["petal_radiant", "chitin_venom", "crystal_core"][i % 3]
        add_lathe_profile(bm, (px, py, 0.45), prof, mk, segs=14,
                          flute_amp=0.14, flute_freq=7, rot_euler=(rng.uniform(-0.22, 0.22), rng.uniform(-0.22, 0.22), 0))

    # 10 Arched Jungle Fern Fronds framing the perimeter
    for i in range(10):
        a = 2.0 * pi * i / 10.0 + 0.12
        add_sculpted_petal(bm, (cos(a) * 1.12, sin(a) * 1.12, 0.42),
                           (cos(a) * 0.85, sin(a) * 0.85, 0.52), (0, 0, 1),
                           length=1.25, width=0.44, thickness=0.04, cup=0.15, curl=0.55,
                           ruffle_amp=0.12, ruffle_freq=9.0, mat_key="chitin_dark", u_segs=5, v_segs=9)

    # 4 Miniature Glowing Mushrooms tucked on the edges
    for i in range(4):
        a = pi * 0.5 * i + 0.45
        mx, my = cos(a) * 1.38, sin(a) * 1.38
        add_swept_tube(bm, [(mx, my, 0.2), (mx * 1.08, my * 1.08, 0.92)], [0.10, 0.07], "dragon_pearl", segs=8)
        add_mushroom_cap(bm, (mx * 1.08, my * 1.08, 0.88), radius=0.42, height=0.26,
                         mat_top="petal_biolum", mat_gill="crystal_resin", segs_u=14, segs_v=5, spot_mat="crystal_core")

    return finalize_and_export_fbx(
        "flora_vyr_spore_bed",
        "Flora/flora_vyr_spore_bed.fbx",
        bm, target_h=2.20, max_horiz=3.90, is_interactable=False, tile_uv=1.4,
    )


# ==============================================================================
# 6D. BESPOKE AAA PROP & INTERACTABLE [F] BUILDERS (10 MODELS)
# ==============================================================================

def build_prop_vyr_nectar_fountain():
    """F6-17 (P1) [F]: Purifying Nectar Fountain in 06b (4.2 x 3.4 x 4.2 m)."""
    bm = bmesh.new()

    # 1. TERRACED OCTAGONAL MOSSY LIMESTONE LOWER BASIN & LIVING GOLD-VEINED ROOT CRADLE
    lower_prof = [
        (2.05, 0.0), (2.10, 0.24), (1.92, 0.42), (1.98, 0.88),
        (2.08, 1.02), (1.82, 1.05), (1.72, 0.68), (0.0, 0.62),
    ]
    add_lathe_profile(bm, (0, 0, 0), lower_prof, "moss_rock", segs=16, flute_amp=0.04, flute_freq=8, smooth=False)
    # Glowing healing nectar pool filling lower basin
    add_lathe_profile(bm, (0, 0, 0.86), [(0.0, -0.02), (1.76, -0.02), (1.76, 0.04), (0.0, 0.06)],
                      "crystal_core", segs=24)

    # 8 Living Golden-Veined Roots embracing the limestone basin & lifting the upper chalice
    for i in range(8):
        a = 2.0 * pi * i / 8.0
        r_ctrl = [
            (cos(a) * 2.18, sin(a) * 2.18, 0.0),
            (cos(a + 0.14) * 1.98, sin(a + 0.14) * 1.98, 1.05),
            (cos(a + 0.35) * 0.72, sin(a + 0.35) * 0.72, 1.55),
            (cos(a + 0.50) * 0.96, sin(a + 0.50) * 0.96, 2.08),
        ]
        add_swept_tube(bm, catmull_rom_pts(r_ctrl, 5), [0.24, 0.18, 0.16, 0.12], "bark_luminous", segs=8, fluted_amp=0.12)

    # 2. ELEVATED UPPER CHALICE BOWL + 4 SCULPTED OVERFLOWING NECTAR WATERFALL STREAMS
    ped_prof = [
        (0.68, 0.62), (0.48, 1.25), (0.58, 1.72), (1.18, 2.02),
        (1.25, 2.22), (1.06, 2.24), (0.96, 1.95), (0.0, 1.90),
    ]
    add_lathe_profile(bm, (0, 0, 0), ped_prof, "moss_rock", segs=16, flute_amp=0.05, flute_freq=8, smooth=False)
    add_lathe_profile(bm, (0, 0, 2.12), [(0.0, -0.02), (1.04, -0.02), (1.04, 0.04), (0.0, 0.06)],
                      "crystal_core", segs=20)

    # 4 Cascading glowing golden-turquoise nectar overflow arcs pouring from upper lip to lower pool!
    for i in range(4):
        a = pi * 0.5 * i + pi * 0.25
        w_ctrl = [
            (cos(a) * 1.02, sin(a) * 1.02, 2.18),
            (cos(a) * 1.38, sin(a) * 1.38, 1.95),
            (cos(a) * 1.48, sin(a) * 1.48, 1.35),
            (cos(a) * 1.44, sin(a) * 1.44, 0.85),
        ]
        add_swept_tube(bm, catmull_rom_pts(w_ctrl, 6), [0.16, 0.14, 0.12, 0.18], "crystal_core",
                       segs=10, ellip=(1.2, 0.55))

    # 3. CROWN BLOOMING CRYSTAL LOTUS SPOUT (Z = 2.15..3.40m)
    for tier, (n, off, plen, pwid, elev, mk) in enumerate([
        (6, 0.0,      1.05, 0.56, 0.36, "dragon_stained"),
        (6, pi / 6.0, 0.82, 0.42, 0.82, "petal_radiant"),
    ]):
        for i in range(n):
            a = 2.0 * pi * i / n + off
            d = Vector((cos(a) * cos(elev), sin(a) * cos(elev), sin(elev))).normalized()
            add_sculpted_petal(bm, (cos(a) * 0.18, sin(a) * 0.18, 2.18), d, (0, 0, 1),
                               length=plen, width=pwid, thickness=0.045, cup=0.28, curl=0.22,
                               mat_key=mk, u_segs=6, v_segs=9)
    add_crystal_cluster(bm, (0, 0, 2.18), count=5, max_h=1.22, max_r=0.22,
                        mat_key="crystal_resin", core_mat="crystal_core", seed=17, spread_deg=24.0)

    return finalize_and_export_fbx(
        "prop_vyr_nectar_fountain",
        "Props/prop_vyr_nectar_fountain.fbx",
        bm, target_h=3.40, max_horiz=4.30, is_interactable=True, tile_uv=1.6,
    )


def build_prop_vyr_extraction_beacon():
    """F6-18 (P1) [F]: Orbital Mothership Extraction Beacon (3.4 x 4.6 x 3.4 m)."""
    bm = bmesh.new()

    # 1. OCTAGONAL STEPPED BRUSHED-GOLD & DARK TITANIUM ANUNNAKI TRANSPONDER PLINTH
    plinth_prof = [
        (1.68, 0.0), (1.68, 0.24), (1.42, 0.38), (1.36, 0.62),
        (1.10, 0.82), (0.98, 1.18), (0.76, 1.38), (0.0, 1.42),
    ]
    add_lathe_profile(bm, (0, 0, 0), plinth_prof, "brass_dredge", segs=8, smooth=False)
    # Inlaid pearl-gold Anunnaki telemetry deck ring
    add_bolted_flange(bm, (0, 0, 1.36), (0, 0, 1), 0.92, 0.12, "dragon_pearl", bolts=8)

    # 2. THREE ANGLED CANTILEVERED CONTAINMENT PYLONS CRADLING CENTRAL CRYSTAL SPIRE
    for i in range(3):
        a = 2.0 * pi * i / 3.0 + pi / 6.0
        p_ctrl = [
            (cos(a) * 1.32, sin(a) * 1.32, 0.45),
            (cos(a) * 1.12, sin(a) * 1.12, 1.85),
            (cos(a) * 0.72, sin(a) * 0.72, 3.15),
            (cos(a) * 0.44, sin(a) * 0.44, 4.18),
        ]
        p_pts = catmull_rom_pts(p_ctrl, 5)
        add_swept_tube(bm, p_pts, [0.26, 0.22, 0.16, 0.09], "brass_dredge", segs=6, smooth=False)
        # Gold-pearl inner energy emitter fin on each pylon
        add_beveled_box(bm, (cos(a) * 0.78, sin(a) * 0.78, 2.55), (0.14, 0.34, 1.35), "dragon_stained",
                        rot_euler=(0, 0, a + pi * 0.5), bevel_w=0.025)

    # 3. LEVITATING FACETED CYAN-GOLD ENERGY CORE, CONCENTRIC ASTROLABE RINGS & VERTICAL SPIRE
    add_faceted_crystal(bm, (0, 0, 1.75), (0, 0, 1), 1.65, 0.36, "crystal_core", sides=6, tip_ratio=0.42)
    add_faceted_crystal(bm, (0, 0, 2.55), (0, 0, -1), 0.95, 0.34, "crystal_core", sides=6, tip_ratio=0.55)
    # 2 Tilted golden astrolabe gyro rings hovering around crystal core
    for rz, tilt_e, rad in [(2.55, (0.32, 0.18, 0.0), 0.88), (3.48, (-0.28, 0.24, 0.6), 0.58)]:
        rm = Euler(tilt_e, "XYZ").to_matrix()
        rpts = [Vector((0, 0, rz)) + rm @ Vector((cos(2 * pi * s / 24) * rad, sin(2 * pi * s / 24) * rad, 0)) for s in range(25)]
        add_swept_tube(bm, rpts, [0.055] * len(rpts), "dragon_pearl", segs=8, cap_start=False, cap_end=False)
    # Clean telescoping upper beacon spire tip reaching Z=4.60m
    add_faceted_crystal(bm, (0, 0, 3.60), (0, 0, 1), 1.00, 0.14, "crystal_core", sides=6)

    # 4. OVERGROWN BIOLUMINESCENT VINES & MINI GLOWING SPORE MUSHROOMS AROUND BASE!
    for i in range(3):
        a = 2.0 * pi * i / 3.0
        v_pts = catmull_rom_pts([
            (cos(a) * 1.65, sin(a) * 1.65, 0.02),
            (cos(a + 0.4) * 1.25, sin(a + 0.4) * 1.25, 0.95),
            (cos(a + 0.85) * 0.85, sin(a + 0.85) * 0.85, 2.15),
        ], 5)
        add_swept_tube(bm, v_pts, [0.11, 0.08, 0.04], "bark_luminous", segs=7, fluted_amp=0.12)
        mx, my = cos(a + 0.35) * 1.45, sin(a + 0.35) * 1.45
        add_swept_tube(bm, [(mx, my, 0.0), (mx * 1.05, my * 1.05, 0.55)], [0.07, 0.045], "dragon_pearl", segs=7)
        add_mushroom_cap(bm, (mx * 1.05, my * 1.05, 0.52), radius=0.30, height=0.18,
                         mat_top="petal_radiant", mat_gill="crystal_resin", segs_u=14, segs_v=5, spot_mat=None)

    return finalize_and_export_fbx(
        "prop_vyr_extraction_beacon",
        "Props/prop_vyr_extraction_beacon.fbx",
        bm, target_h=4.60, max_horiz=3.50, is_interactable=True, tile_uv=1.5,
    )


def build_prop_vyr_checkpoint_monolith():
    """F6-19 (P1) [F]: Living Jungle Checkpoint Monolith (2.6 x 3.0 x 2.6 m)."""
    bm = bmesh.new()

    # 1. STEPPED OCTAGONAL MOSSY BASALT PLINTH & GOLD ANUNNAKI RUNE RING
    add_lathe_profile(bm, (0, 0, 0),
                      [(1.28, 0.0), (1.28, 0.18), (1.06, 0.30), (1.02, 0.48), (0.82, 0.58), (0.0, 0.60)],
                      "moss_rock", segs=8, smooth=False)
    add_bolted_flange(bm, (0, 0, 0.54), (0, 0, 1), 0.96, 0.08, "brass_dredge", bolts=8)

    # 2. TWIN SPLIT CARVED OBSIDIAN-BASALT OBELISK WINGS + GOLD RUNE BANDS
    for side in (-1.0, 1.0):
        add_beveled_box(bm, (side * 0.40, 0.0, 1.56), (0.34, 0.56, 2.02), "moss_rock",
                        rot_euler=(0, -side * 0.07, 0), bevel_w=0.05, taper_top=0.58)
        # Carved golden Anunnaki claw-brace gripping the floating life crystal
        c_pts = catmull_rom_pts([
            (side * 0.72, 0.0, 0.52), (side * 0.68, 0.0, 1.55), (side * 0.38, 0.0, 2.68)
        ], 5)
        add_swept_tube(bm, c_pts, [0.14, 0.11, 0.06], "brass_dredge", segs=6, smooth=False)

    # 3. LEVITATING FACETED EMERALD-GOLD LIFE CRYSTAL CORE + 3 ORBITING CRYSTAL SHARDS
    add_faceted_crystal(bm, (0, 0, 1.65), (0, 0, 1), 1.32, 0.28, "crystal_core", sides=6, tip_ratio=0.38)
    add_faceted_crystal(bm, (0, 0, 1.65), (0, 0, -1), 0.85, 0.28, "crystal_core", sides=6, tip_ratio=0.45)
    for i in range(3):
        a = 2.0 * pi * i / 3.0 + 0.4
        ox, oy, oz = cos(a) * 0.66, sin(a) * 0.66, 1.55 + i * 0.32
        add_faceted_crystal(bm, (ox, oy, oz), (cos(a) * 0.25, sin(a) * 0.25, 0.95), 0.44, 0.09, "crystal_resin", sides=5)

    # 4. SPIRALING BIOLUMINESCENT TURQUOISE ROOTS EMBRACING THE MONOLITH
    for i in range(3):
        rpts = []
        for s in range(12):
            t = s / 11.0
            a = t * pi * 1.9 + i * (2.0 * pi / 3.0)
            rad = 1.18 * (1.0 - t * 0.58)
            rpts.append((cos(a) * rad, sin(a) * rad, 0.05 + t * 2.15))
        add_swept_tube(bm, rpts, [0.14, 0.10, 0.045], "bark_luminous", segs=8, fluted_amp=0.14)

    return finalize_and_export_fbx(
        "prop_vyr_checkpoint_monolith",
        "Props/prop_vyr_checkpoint_monolith.fbx",
        bm, target_h=3.00, max_horiz=2.65, is_interactable=True, tile_uv=1.3,
    )


def build_prop_vyr_chemical_vat():
    """F6-20 (P1): Order Alchemical Dredge Chemical Vat in 06d (8.5 x 7.5 x 8.5 m)."""
    bm = bmesh.new()

    # 1. HEAVY RIVETED CAST-IRON & BRASS CAULDRON ELEVATED ON 6 BUTTRESSED IRON LEGS
    vat_prof = [
        (0.0, 1.15), (2.25, 1.25), (3.15, 2.05), (3.45, 3.35),
        (3.38, 4.75), (3.65, 5.05), (3.65, 5.42), (3.08, 5.42),
        (2.98, 4.75), (0.0, 4.65),
    ]
    add_lathe_profile(bm, (0, 0, 0), vat_prof, "brass_dredge", segs=24, flute_amp=0.025, flute_freq=12)
    # Reinforcement girth bands & catwalk collar ring
    for rz, rr in [(2.25, 3.42), (3.65, 3.60), (4.85, 3.78)]:
        add_bolted_flange(bm, (0, 0, rz), (0, 0, 1), rr, 0.24, "brass_dredge", bolts=16)

    # 6 Heavy Buttressed Support Legs gripping Z=0
    for i in range(6):
        a = 2.0 * pi * i / 6.0
        add_swept_tube(bm, [(cos(a) * 3.95, sin(a) * 3.95, 0.0), (cos(a) * 3.25, sin(a) * 3.25, 3.65)],
                       [0.48, 0.36], "brass_dredge", segs=8, smooth=False)
        add_beveled_box(bm, (cos(a) * 3.98, sin(a) * 3.98, 0.25), (1.15, 1.15, 0.50), "brass_dredge",
                        rot_euler=(0, 0, a), bevel_w=0.06)

    # 2. SCULPTED BUBBLING GLOWING INCENDIARY TOXIC SLUDGE SURFACE (Z = 4.95m)
    add_lathe_profile(bm, (0, 0, 4.92),
                      [(0.0, 0.32), (0.95, 0.14), (1.95, 0.22), (2.98, 0.04), (3.05, -0.05)],
                      "crystal_core", segs=24, flute_amp=0.04, flute_freq=7)
    rng = random.Random(200)
    for k in range(14):
        ka = k * 2.39996
        kr = rng.uniform(0.3, 2.55)
        br = rng.uniform(0.22, 0.58)
        ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=br)
        for v in ret["verts"]:
            v.co.z *= 0.72
            v.co += Vector((cos(ka) * kr, sin(ka) * kr, 5.02))
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.material_index = MAT_IDX["crystal_core" if k % 2 == 0 else "brass_incendiary"]
            f.smooth = True

    # 3. TWIN TALL EXHAUST SMOKESTACKS, CURVED SIPHON MANIFOLDS & BRASS HAND-VALVES
    for side in (-1.0, 1.0):
        # Twin angled chimney exhaust towers reaching Z = 7.5m
        c_pts = catmull_rom_pts([
            (side * 3.25, 0.0, 3.45), (side * 3.75, 0.0, 5.25), (side * 3.55, 0.0, 7.35)
        ], 5)
        add_swept_tube(bm, c_pts, [0.55, 0.48, 0.58], "brass_incendiary", segs=14)
        add_bolted_flange(bm, (side * 3.55, 0.0, 7.25), (0, 0, 1), 0.72, 0.18, "brass_dredge", bolts=8)
        # Curved external siphon pipe + glowing glass sight gauge + hand-wheel valve on front/back
        s_pts = catmull_rom_pts([
            (0.0, side * 3.45, 2.15), (0.0, side * 4.15, 3.35), (0.0, side * 3.45, 4.65)
        ], 5)
        add_swept_tube(bm, s_pts, [0.32, 0.28, 0.32], "brass_dredge", segs=12)
        add_lathe_profile(bm, (0.0, side * 4.15, 3.35), [(0.26, -0.55), (0.28, 0.55)], "crystal_core", segs=12)
        add_valve_wheel(bm, (0.72, side * 3.85, 2.85), (0.3, side, 0), 0.58, "brass_incendiary", spokes=5)

    return finalize_and_export_fbx(
        "prop_vyr_chemical_vat",
        "Props/prop_vyr_chemical_vat.fbx",
        bm, target_h=7.50, max_horiz=8.60, is_interactable=False, tile_uv=2.4,
    )


def build_prop_vyr_spore_chest():
    """F6-31 (P2) [F]: Vyr Jungle Spore Treasure Chest (2.0 x 1.5 x 1.6 m)."""
    bm = bmesh.new()

    # 1. CHAMFERED ANUNNAKI BRONZE & DARK-IRONWOOD COFFER BODY + ARCHED BANDED LID
    # Grounded corner bronze feet
    for sx in (-0.82, 0.82):
        for sy in (-0.56, 0.56):
            add_beveled_box(bm, (sx, sy, 0.09), (0.26, 0.24, 0.18), "brass_dredge", bevel_w=0.03)
    # Main wooden-bark body
    add_beveled_box(bm, (0, 0, 0.54), (1.84, 1.24, 0.82), "bark_ancient", bevel_w=0.05, taper_top=1.06)
    # Arched half-cylinder lid swept along X
    lid_segs = 14
    l_pts = [(-0.94, 0.0, 0.96), (0.94, 0.0, 0.96)]
    # Build curved arched lid using swept elliptical profile along X (sliced top half by placing slightly embedded)
    add_swept_tube(bm, l_pts, [0.62, 0.62], "bark_ancient", segs=16, ellip=(0.76, 1.02))

    # Ornate Beveled Bronze Corner Brackets, Filigree Straps & Side Carry Rings
    for bx in (-0.88, -0.32, 0.32, 0.88):
        add_beveled_box(bm, (bx, 0, 0.54), (0.14, 1.32, 0.86), "brass_dredge", bevel_w=0.025)
        # Arched bronze strap hugging lid curvature
        s_pts = [(bx, cos(pi * s / 10.0) * 0.66, 0.96 + sin(pi * s / 10.0) * 0.49) for s in range(11)]
        add_swept_tube(bm, s_pts, [0.07] * len(s_pts), "brass_dredge", segs=8, smooth=False)
    for sx in (-0.98, 0.98):
        add_valve_wheel(bm, (sx, 0, 0.58), (sx, 0, 0), 0.18, "dragon_pearl", spokes=3)

    # Radiant Emerald Amber-Sap Crystal Lock Clasp on Front (-Y)!
    add_beveled_box(bm, (0, -0.68, 0.88), (0.38, 0.14, 0.44), "dragon_pearl", bevel_w=0.03)
    add_faceted_crystal(bm, (0, -0.74, 0.72), (0, -0.3, 1), 0.34, 0.11, "crystal_core", sides=6)

    # 2. OVERGROWN GLOWING TURQUOISE MOSS CUSHIONS, CREEPING VINES & MINI MUSHROOMS!
    add_rock_massif(bm, (-0.56, -0.32, 1.36), 0.46, 0.36, 0.18, "moss_vivid", subdivisions=2, seed=310)
    add_rock_massif(bm, (0.64, 0.25, 1.28), 0.42, 0.34, 0.16, "moss_vivid", subdivisions=2, seed=311)
    v_pts = catmull_rom_pts([(-1.02, -0.58, 0.04), (-0.78, -0.68, 0.62), (-0.42, -0.58, 1.28), (0.28, 0.35, 1.44)], 5)
    add_swept_tube(bm, v_pts, [0.065, 0.05, 0.038, 0.024], "bark_luminous", segs=7)
    for mx, my, mz, mr in [(-0.74, -0.42, 1.48, 0.18), (0.82, 0.45, 0.42, 0.22)]:
        add_swept_tube(bm, [(mx, my, mz - 0.18), (mx, my, mz)], [0.045, 0.035], "dragon_pearl", segs=7)
        add_mushroom_cap(bm, (mx, my, mz), radius=mr, height=mr * 0.58,
                         mat_top="petal_radiant", mat_gill="crystal_resin", segs_u=12, segs_v=5, spot_mat=None)

    return finalize_and_export_fbx(
        "prop_vyr_spore_chest",
        "Props/prop_vyr_spore_chest.fbx",
        bm, target_h=1.50, max_horiz=2.05, is_interactable=True, tile_uv=1.1,
    )


def build_prop_vyr_dredge_super_chest():
    """F6-32 (P2) [F]: Alchemical Dredge Armored Super Chest (2.4 x 1.9 x 2.0 m)."""
    bm = bmesh.new()

    # 1. HEAVY ARMORED BLACKENED-STEEL & BRUSHED-GOLD ORDER VAULT COFFER
    # Wide armored stabilizer feet
    for sx in (-1.02, 1.02):
        for sy in (-0.78, 0.78):
            add_beveled_box(bm, (sx, sy, 0.12), (0.38, 0.36, 0.24), "brass_dredge", bevel_w=0.04, taper_top=0.82)
    # Armored octagonal-chamfered vault body
    add_beveled_box(bm, (0, 0, 0.66), (2.18, 1.62, 0.96), "brass_dredge", bevel_w=0.10, taper_top=1.05)
    # Stepped reinforced vaulted containment lid with heavy pressure ribs
    add_beveled_box(bm, (0, 0, 1.38), (2.28, 1.72, 0.52), "brass_dredge", bevel_w=0.12, taper_top=0.82)
    add_beveled_box(bm, (0, 0, 1.72), (1.68, 1.18, 0.26), "dragon_pearl", bevel_w=0.06, taper_top=0.84)
    for rx in (-0.78, -0.26, 0.26, 0.78):
        add_beveled_box(bm, (rx, 0, 1.46), (0.16, 1.78, 0.58), "brass_incendiary", bevel_w=0.03, taper_top=0.84)

    # Twin Side Hydraulic Strut Pistons & Glowing Pressure Vials
    for sx in (-1.14, 1.14):
        for sy in (-0.42, 0.42):
            add_swept_tube(bm, [(sx, sy, 0.28), (sx * 0.96, sy, 1.42)], [0.09, 0.065], "dragon_pearl", segs=10)
            add_bolted_flange(bm, (sx * 0.98, sy, 0.85), (0, 0, 1), 0.13, 0.06, "brass_dredge", bolts=6)
        add_lathe_profile(bm, (sx * 1.02, 0.0, 0.86), [(0.11, -0.32), (0.12, 0.32)], "crystal_core", segs=12)

    # Illuminated Crystal-Core Circular Bio-Hazard Vault Lock Emblem on Front (-Y)!
    add_bolted_flange(bm, (0, -0.88, 1.02), (0, -1, 0), 0.42, 0.14, "dragon_pearl", bolts=8)
    add_lathe_profile(bm, (0, -0.92, 1.02), [(0.0, -0.05), (0.28, -0.03), (0.28, 0.06), (0.0, 0.14)],
                      "crystal_core", segs=16, axis="Y")
    add_valve_wheel(bm, (0, -1.00, 1.02), (0, -1, 0), 0.26, "brass_incendiary", spokes=4)

    # 2. GLOWING EMERALD JUNGLE ROOTS & CRYSTAL BUDS WRAPPING THE VAULT CORNERS!
    for side in (-1.0, 1.0):
        r_pts = catmull_rom_pts([
            (side * 1.24, -0.88, 0.04), (side * 1.15, -0.58, 0.72),
            (side * 0.95, 0.12, 1.46), (side * 0.45, 0.62, 1.82),
        ], 5)
        add_swept_tube(bm, r_pts, [0.10, 0.08, 0.06, 0.035], "bark_luminous", segs=8, fluted_amp=0.12)
        add_crystal_cluster(bm, (side * 0.95, 0.55, 1.56), count=4, max_h=0.52, max_r=0.09,
                            mat_key="crystal_resin", core_mat="crystal_core", seed=320 + int(side * 5))

    return finalize_and_export_fbx(
        "prop_vyr_dredge_super_chest",
        "Props/prop_vyr_dredge_super_chest.fbx",
        bm, target_h=1.90, max_horiz=2.48, is_interactable=True, tile_uv=1.2,
    )


def build_prop_vyr_incendiary_canister():
    """F6-33 (P2): Order Incendiary Chemical Drop-Canister (3.2 x 2.6 x 2.4 m)."""
    bm = bmesh.new()

    # 1. RUGGED STEEL IMPACT SKID CRADLE & 4 STABILIZING FIN LEGS
    for sy in (-0.82, 0.82):
        add_beveled_box(bm, (0, sy, 0.14), (2.95, 0.32, 0.28), "brass_dredge", bevel_w=0.04)
    for sx in (-1.05, 1.05):
        add_beveled_box(bm, (sx, 0, 0.42), (0.34, 1.92, 0.56), "brass_dredge", bevel_w=0.04)
        for sy in (-1.0, 1.0):
            add_swept_tube(bm, [(sx, sy * 1.05, 0.12), (sx * 0.88, sy * 0.68, 1.35)], [0.14, 0.11], "brass_dredge", segs=8)

    # 2. SLIGHTLY TILTED PRESSURIZED INCENDIARY GLASS TANK & ARMORED RIB CAGE (along X axis)
    tilt = (0.0, -0.18, 0.0)
    ctr = Vector((0.0, 0.0, 1.38))
    rm = Euler(tilt, "XYZ").to_matrix()
    # Glowing volatile orange-amber / violet chemical glass core cylinder
    add_lathe_profile(bm, ctr,
                      [(0.0, -1.28), (0.76, -1.12), (0.78, 1.12), (0.0, 1.28)],
                      "crystal_core", segs=22, rot_euler=(0.0, pi * 0.5 - 0.18, 0.0))
    # Armored end-cap domes & bolted collar rings
    for sgn in (-1.0, 1.0):
        ep = ctr + rm @ Vector((sgn * 1.15, 0, 0))
        add_lathe_profile(bm, ep, [(0.88, -0.22), (0.92, 0.0), (0.72, 0.28), (0.0, 0.42)],
                          "brass_dredge", segs=20,
                          rot_euler=(0.0, (pi * 0.5 if sgn > 0 else -pi * 0.5) - 0.18, 0.0))
        add_bolted_flange(bm, ctr + rm @ Vector((sgn * 0.88, 0, 0)), rm @ Vector((1, 0, 0)),
                          0.94, 0.14, "brass_incendiary", bolts=10)
    # 6 Protective armored steel rib bars framing the glowing glass chamber
    for k in range(6):
        ka = 2.0 * pi * k / 6.0
        p0 = ctr + rm @ Vector((-1.05, cos(ka) * 0.88, sin(ka) * 0.88))
        p1 = ctr + rm @ Vector((1.05, cos(ka) * 0.88, sin(ka) * 0.88))
        add_swept_tube(bm, [p0, p1], [0.075, 0.075], "brass_dredge", segs=6, smooth=False)

    # Top exhaust vent stack + front spoked brass valve wheel + pressure gauge!
    v_top = ctr + rm @ Vector((0.35, 0, 0.88))
    add_swept_tube(bm, [v_top, v_top + Vector((0, 0, 0.68))], [0.18, 0.14], "brass_incendiary", segs=10)
    add_valve_wheel(bm, ctr + rm @ Vector((-1.58, 0, 0)), rm @ Vector((-1, 0, 0)), 0.42, "brass_incendiary", spokes=5)
    add_valve_wheel(bm, ctr + rm @ Vector((0.0, -0.98, 0.12)), (0, -1, 0), 0.34, "brass_dredge", spokes=4)

    return finalize_and_export_fbx(
        "prop_vyr_incendiary_canister",
        "Props/prop_vyr_incendiary_canister.fbx",
        bm, target_h=2.60, max_horiz=3.30, is_interactable=False, tile_uv=1.4,
    )


def build_prop_vyr_nursery_nest_planter():
    """F6-34 (P2): Crystalline Draconic Nursery Nest Planter in 06c (4.2 x 2.8 x 4.2 m)."""
    bm = bmesh.new()

    # 1. SCULPTURAL WOVEN BASKET OF INTERTWINED PALE SILVER-GOLD LIVING ROOTS
    for ring_i in range(4):
        rz = 0.22 + ring_i * 0.30
        rr = 1.55 + ring_i * 0.15
        pts = []
        for s in range(25):
            a = 2.0 * pi * s / 24.0
            wave = 0.10 * sin(a * 6.0 + ring_i * 1.4)
            pts.append((cos(a) * (rr + wave), sin(a) * (rr + wave), rz + 0.08 * cos(a * 6.0 + ring_i)))
        add_swept_tube(bm, pts, [0.18 - ring_i * 0.018] * len(pts),
                       "dragon_pearl" if ring_i % 2 == 0 else "bark_luminous",
                       segs=9, fluted_amp=0.12, cap_start=False, cap_end=False)

    # 8 Arching vertical root ribs cradling the nest basket down to Z=0
    for i in range(8):
        a = 2.0 * pi * i / 8.0
        r_ctrl = [
            (cos(a) * 2.08, sin(a) * 2.08, 0.0),
            (cos(a + 0.15) * 1.98, sin(a + 0.15) * 1.98, 0.85),
            (cos(a + 0.30) * 1.88, sin(a + 0.30) * 1.88, 1.48),
        ]
        add_swept_tube(bm, catmull_rom_pts(r_ctrl, 5), [0.22, 0.16, 0.10], "dragon_pearl", segs=8)

    # Glowing iridescent moss nest cushion inside basket
    add_rock_massif(bm, (0, 0, 0.65), 1.65, 1.65, 0.58, "moss_vivid", subdivisions=3, seed=34, strata=0.08)

    # 2. THREE PEARLESCENT FACETED DRAGON EGGS NESTLED IN THE GLOWING MOSS!
    egg_specs = [
        ((-0.38, -0.25, 1.05), 0.44, 1.15, (0.14, -0.18, 0.2), "dragon_pearl"),
        ((0.46, -0.12, 1.00),  0.40, 1.05, (-0.12, 0.22, -0.3), "dragon_stained"),
        ((0.02, 0.46, 0.98),   0.38, 0.98, (0.20, 0.08, 0.5), "dragon_pearl"),
    ]
    for epos, er, eh, erot, emat in egg_specs:
        e_prof = [
            (0.0, -eh * 0.45), (er * 0.72, -eh * 0.34), (er * 1.00, -eh * 0.08),
            (er * 0.94, eh * 0.20), (er * 0.64, eh * 0.44), (0.0, eh * 0.55),
        ]
        add_lathe_profile(bm, epos, e_prof, emat, segs=20, rot_euler=erot)

    # 3. TRANSLUCENT TURQUOISE CRYSTAL BLOOMS & LOTUS PETALS RISING AROUND RIM (up to Z=2.8m)
    for i in range(6):
        a = 2.0 * pi * i / 6.0 + 0.2
        bx, by = cos(a) * 1.62, sin(a) * 1.62
        add_crystal_cluster(bm, (bx, by, 1.15), count=4, max_h=1.45, max_r=0.20,
                            mat_key="crystal_resin", core_mat="crystal_core", seed=340 + i, spread_deg=32.0)
        add_sculpted_petal(bm, (bx, by, 1.25), (cos(a) * 0.65, sin(a) * 0.65, 0.75), (0, 0, 1),
                           length=1.18, width=0.58, thickness=0.045, cup=0.26, curl=0.24,
                           mat_key="petal_radiant" if i % 2 == 0 else "dragon_stained", u_segs=6, v_segs=8)

    return finalize_and_export_fbx(
        "prop_vyr_nursery_nest_planter",
        "Props/prop_vyr_nursery_nest_planter.fbx",
        bm, target_h=2.80, max_horiz=4.30, is_interactable=False, tile_uv=1.5,
    )


def build_prop_vyr_crystal_root_node():
    """F6-35 (P2): Cyan-Emerald Crystal Root Node (3.2 x 4.4 x 3.2 m)."""
    bm = bmesh.new()

    # Mossy volcanic boulder base
    add_rock_massif(bm, (0, 0, 0.58), 1.38, 1.32, 0.78, "moss_rock", subdivisions=3, seed=35)

    # 9 Jagged Beveled Hexagonal Sea-Emerald & Amber-Gold Crystals bursting skyward!
    add_crystal_cluster(bm, (0, 0, 0.52), count=9, max_h=3.88, max_r=0.46,
                        mat_key="crystal_resin", core_mat="crystal_core", seed=355, spread_deg=38.0)

    # 6 Tightly Coiled Ancient Dark Jungle Roots laced with golden sap veins gripping the crystals!
    for i in range(6):
        a = 2.0 * pi * i / 6.0
        rpts = []
        for s in range(11):
            t = s / 10.0
            ang = a + t * 1.45
            rad = 1.55 * (1.0 - t * 0.62)
            rpts.append((cos(ang) * rad, sin(ang) * rad, 0.02 + t * 2.45))
        add_swept_tube(bm, rpts, [0.24, 0.17, 0.08],
                       "bark_luminous" if i % 2 == 0 else "bark_ancient", segs=9, fluted_amp=0.14)

    return finalize_and_export_fbx(
        "prop_vyr_crystal_root_node",
        "Props/prop_vyr_crystal_root_node.fbx",
        bm, target_h=4.40, max_horiz=3.35, is_interactable=False, tile_uv=1.6,
    )


def build_prop_vyr_ravine_cliff():
    """F6-36 (P2): Towering Jagged Volcanic Basalt Jungle Ravine Cliff (24 x 32 x 24 m)."""
    bm = bmesh.new()

    def add_basalt_crag_column(cx, cy, h_top, rad_b, rad_t, sides=6, tilt_x=0.0, tilt_y=0.0,
                               mat_side="moss_rock", mat_top="moss_vivid", step_count=4, seed=1):
        """Angular stepped basalt cliff column with fractured strata ledges and mossy cap."""
        rng = random.Random(seed)
        prev_r = rad_b
        for si in range(step_count):
            t0 = si / float(step_count)
            t1 = (si + 1) / float(step_count)
            z0 = h_top * t0
            z1 = h_top * t1
            r_cur = rad_b * (1.0 - t0) + rad_t * t0
            r_nxt = rad_b * (1.0 - t1) + rad_t * t1
            # Occasional dramatic outward strata overhang ledge!
            overhang = 1.12 if (si == step_count - 1 or si % 2 == 1) else 0.94
            p0 = Vector((cx + tilt_x * z0, cy + tilt_y * z0, z0))
            p1 = Vector((cx + tilt_x * z1, cy + tilt_y * z1, z1))
            add_swept_tube(
                bm, [p0, p0.lerp(p1, 0.5), p1],
                [r_cur * rng.uniform(0.95, 1.06), r_cur * 0.96, r_nxt * overhang],
                mat_side if si < step_count - 1 else mat_top,
                segs=sides, fluted_amp=0.14, fluted_freq=sides // 2,
                twist=rng.uniform(-0.22, 0.22), smooth=False, uv_v_scale=0.14,
            )
            prev_r = r_nxt
        # Jagged fractured cap shelf rock on top of column
        top_p = Vector((cx + tilt_x * h_top, cy + tilt_y * h_top, h_top))
        add_beveled_box(bm, top_p - Vector((0, 0, 0.6)), (rad_t * 1.9, rad_t * 1.7, 1.4),
                        mat_top, rot_euler=(rng.uniform(-0.18, 0.18), rng.uniform(-0.18, 0.18), rng.uniform(0, 3.14)),
                        bevel_w=0.22, taper_top=0.76, smooth=False)

    # 1. TWENTY-TWO INTERLOCKING STEPPED VOLCANIC BASALT CLIFF COLUMNS & CANTILEVERED TERRACES!
    # Creates unmistakable jagged crag silhouette, deep vertical shadow fissures & terraced ledges!
    cliff_columns = [
        # Central towering fractured peak spire (32m)
        ( 0.0,  1.2, 32.0, 5.2, 3.2, 6,  0.03, -0.02, "moss_rock",  "moss_vivid", 5, 3601),
        (-3.6,  2.8, 28.5, 4.6, 2.8, 7, -0.05,  0.03, "moss_rock",  "moss_vivid", 5, 3602),
        ( 4.2,  2.2, 26.0, 4.5, 2.6, 6,  0.06,  0.02, "moss_rock",  "moss_rock",  4, 3603),
        ( 0.5, -2.5, 24.5, 4.4, 2.7, 6,  0.02, -0.06, "moss_rock",  "moss_vivid", 4, 3604),
        # Mid-elevation dramatic overhanging cliff terraces & flanking bastions (14-22m)
        (-6.8, -1.8, 21.0, 4.2, 3.1, 6, -0.08, -0.04, "moss_rock",  "moss_vivid", 4, 3605),
        ( 7.2, -1.2, 19.8, 4.4, 3.0, 7,  0.08, -0.05, "moss_rock",  "moss_vivid", 4, 3606),
        (-4.2, -5.6, 16.5, 4.0, 2.9, 6, -0.04, -0.09, "moss_rock",  "moss_vivid", 4, 3607),
        ( 4.4, -5.2, 17.5, 3.8, 2.8, 6,  0.05, -0.08, "moss_rock",  "moss_vivid", 4, 3608),
        (-6.2,  5.6, 20.5, 4.4, 2.6, 6, -0.06,  0.06, "moss_rock",  "moss_rock",  4, 3609),
        ( 6.0,  6.2, 18.2, 4.2, 2.5, 6,  0.05,  0.07, "moss_rock",  "moss_vivid", 4, 3610),
        ( 0.0,  7.4, 22.8, 4.8, 2.9, 7,  0.00,  0.06, "moss_rock",  "moss_vivid", 4, 3611),
        # Lower stepped crag buttresses & terraced foothills (6-13m)
        (-9.4, -4.2, 12.8, 3.6, 2.5, 6, -0.09, -0.06, "moss_rock",  "moss_vivid", 3, 3612),
        ( 9.2, -3.8, 11.4, 3.8, 2.6, 6,  0.09, -0.05, "moss_rock",  "moss_vivid", 3, 3613),
        (-0.8, -8.2, 10.6, 4.2, 3.0, 6, -0.02, -0.10, "moss_rock",  "moss_vivid", 3, 3614),
        (-8.6,  2.4, 13.5, 3.8, 2.4, 6, -0.08,  0.03, "moss_rock",  "moss_vivid", 3, 3615),
        ( 8.8,  3.0, 12.2, 3.6, 2.4, 6,  0.08,  0.04, "moss_rock",  "moss_vivid", 3, 3616),
        (-4.5, -8.8,  7.8, 3.4, 2.4, 6, -0.05, -0.08, "moss_vivid", "moss_vivid", 3, 3617),
        ( 4.8, -8.5,  8.4, 3.2, 2.3, 6,  0.06, -0.08, "moss_vivid", "moss_vivid", 3, 3618),
        (-2.2,  9.6, 11.5, 3.6, 2.2, 6, -0.03,  0.08, "moss_rock",  "moss_vivid", 3, 3619),
        ( 3.2,  9.4,  9.8, 3.4, 2.2, 6,  0.04,  0.08, "moss_rock",  "moss_vivid", 3, 3620),
    ]
    for cfg in cliff_columns:
        add_basalt_crag_column(*cfg)

    # 3 Dramatic Cantilevered Horizontal Rock Strata Overhang Slabs jutting out from the cliff face!
    slab_specs = [
        ((-5.2, -5.8, 15.8), (6.4, 4.8, 1.8), (0.08, -0.10, 0.25)),
        (( 5.5, -5.2, 16.8), (6.2, 4.6, 1.8), (0.10,  0.12, -0.30)),
        (( 0.2, -7.8, 10.2), (7.4, 5.0, 1.6), (0.06,  0.04,  0.10)),
    ]
    for sp, sz, srot in slab_specs:
        add_beveled_box(bm, sp, sz, "moss_vivid", rot_euler=srot, bevel_w=0.35, taper_top=1.12, smooth=False)

    # 2. SEVEN ORGANIC SINUOUS TWISTED ROOTS CASCADING DOWN THE TERRACED CREVICES (ZERO straight sticks!)
    root_paths = [
        [(-1.2, -2.0, 25.0), (-4.2, -4.6, 19.5), (-6.8, -6.2, 14.2), (-5.2, -8.2, 7.6), (-8.4, -9.8, 0.0)],
        [( 1.8, -1.8, 24.2), ( 5.0, -4.2, 18.0), ( 7.6, -5.6, 12.0), ( 6.2, -8.4, 5.8), ( 9.2, -9.4, 0.0)],
        [(-3.4,  2.2, 27.5), (-7.2,  0.6, 20.4), (-9.8, -1.2, 13.5), (-10.8, -3.5, 6.2), (-11.6, -5.2, 0.0)],
        [( 3.8,  1.8, 25.5), ( 7.4,  0.8, 18.8), ( 9.6, -0.8, 11.8), ( 10.6, -3.2, 5.4), ( 11.4, -4.8, 0.0)],
        [( 0.0, -3.2, 22.0), (-1.8, -6.4, 15.2), ( 1.4, -8.6, 9.5), (-0.8, -10.2, 4.2), ( 1.6, -11.4, 0.0)],
        [(-2.5,  6.5, 22.0), (-5.8,  8.2, 14.5), (-4.2, 10.2, 6.8), (-7.4, 11.2, 0.0)],
        [( 2.8,  6.8, 20.5), ( 6.2,  8.4, 13.2), ( 4.8, 10.4, 6.0), ( 7.8, 11.0, 0.0)],
    ]
    for ri, rctrl in enumerate(root_paths):
        rpts = catmull_rom_pts(rctrl, 6)
        add_swept_tube(bm, rpts, [0.95, 0.80, 0.72, 0.65, 0.32],
                       "bark_luminous" if ri % 2 == 0 else "bark_ancient",
                       segs=10, fluted_amp=0.18, fluted_freq=5, twist=2.4, uv_v_scale=0.14)

    # 3. HANGING TURQUOISE LICHEN VINES, FERN FROND LEDGES, GLOWING MUSHROOMS & CRYSTAL SEAMS!
    mush_ledges = [
        (-6.2, -6.8, 16.4, 2.3), ( 6.4, -6.2, 17.4, 2.5), ( 0.4, -9.2, 10.8, 2.2),
        (-9.6, -4.6, 13.0, 2.0), ( 9.4, -4.2, 11.8, 2.1), (-4.8, -9.4,  8.2, 1.8),
        ( 5.2, -9.0,  8.8, 1.9), (-4.4,  7.8, 19.5, 2.2),
    ]
    for idx, (fx, fy, fz, fr) in enumerate(mush_ledges):
        add_mushroom_cap(bm, (fx, fy, fz), radius=fr, height=fr * 0.45,
                         mat_top="petal_radiant" if idx % 2 == 0 else "petal_biolum",
                         mat_gill="crystal_resin", segs_u=16, segs_v=6,
                         tilt=(0.14, 0.16 if fx > 0 else -0.16), spot_mat="crystal_core")
        # Hanging luminous moss/lichen vines cascading beneath overhanging ledges
        if idx < 5:
            add_hanging_vine(bm, (fx * 0.92, fy * 0.96, fz - 0.5), length=4.8 + idx * 0.6,
                             radius=0.18, mat_key="bark_luminous", bead_mat="petal_radiant",
                             seed=3650 + idx, sway=0.75)

    # Sculpted jungle fern fronds bursting from cliff terraces
    for fx, fy, fz in [(-5.4, -6.2, 16.5), (5.6, -5.6, 17.4), (0.0, -8.2, 10.8), (-1.5, -2.8, 24.8)]:
        add_foliage_cluster(bm, (fx, fy, fz), 2.4, 2.0, 1.2, mat_key="chitin_dark",
                            count=7, leaf_len=3.2, leaf_w=1.25, seed=int(abs(fx * 10 + fz)), accent_mat="chitin_venom")

    # 4 Dramatic glowing cyan-emerald crystal clusters erupting from cliff rock seams!
    for cx, cy, cz, ch in [
        (-2.8, -7.8,  9.2, 5.2), ( 6.8, -5.0, 13.5, 5.0),
        (-6.5, -2.5, 20.5, 4.8), ( 1.4, -2.8, 24.5, 5.4),
    ]:
        add_crystal_cluster(bm, (cx, cy, cz), count=5, max_h=ch, max_r=0.78,
                            mat_key="crystal_resin", core_mat="crystal_core",
                            seed=int(abs(cx * 17 + cz)), spread_deg=38.0)

    return finalize_and_export_fbx(
        "prop_vyr_ravine_cliff",
        "Props/prop_vyr_ravine_cliff.fbx",
        bm, target_h=32.0, max_horiz=25.0, is_interactable=False, tile_uv=5.0,
    )

# ==============================================================================
# 7. ASSET REGISTRY & CYCLES STUDIO QA RENDER SUITE
# ==============================================================================

ASSET_REGISTRY = [
    # (id, rel_subpath, category, is_interactable, min_tris, builder_fn)
    # --- Bosses & NPC (3) ---
    ("boss_vyr_corrupted_alchemist",  "Bosses/boss_vyr_corrupted_alchemist.fbx",         "Boss",         False, 9000, build_boss_vyr_corrupted_alchemist),
    ("boss_vyr_bio_sovereign",        "Bosses/boss_vyr_bio_sovereign.fbx",               "Boss",         False, 10000, build_boss_vyr_bio_sovereign),
    ("npc_vyr_cria_albina",           "NPCs/npc_vyr_cria_albina.fbx",                    "NPC",          True,  5000, build_npc_vyr_cria_albina),
    # --- Architecture (7) ---
    ("arch_vyr_mother_canopy_trunk",  "Architecture/arch_vyr_mother_canopy_trunk.fbx",   "Architecture", False, 6000, build_arch_vyr_mother_canopy_trunk),
    ("arch_vyr_dredge_spore_gate",    "Architecture/arch_vyr_dredge_spore_gate.fbx",     "Architecture", True,  3000, build_arch_vyr_dredge_spore_gate),
    ("arch_vyr_alchemical_dredge_crane", "Architecture/arch_vyr_alchemical_dredge_crane.fbx", "Architecture", False, 3000, build_arch_vyr_alchemical_dredge_crane),
    ("arch_vyr_root_arch",            "Architecture/arch_vyr_root_arch.fbx",             "Architecture", False, 2500, build_arch_vyr_root_arch),
    ("arch_vyr_nursery_stained_arch", "Architecture/arch_vyr_nursery_stained_arch.fbx",  "Architecture", False, 2500, build_arch_vyr_nursery_stained_arch),
    ("arch_vyr_sanctuary_arch",       "Architecture/arch_vyr_sanctuary_arch.fbx",        "Architecture", False, 2000, build_arch_vyr_sanctuary_arch),
    ("arch_vyr_alchemical_pipeline",  "Architecture/arch_vyr_alchemical_pipeline.fbx",   "Architecture", False, 2500, build_arch_vyr_alchemical_pipeline),
    # --- Flora & Puzzle [F] (13) ---
    ("flora_vyr_mother_flower_alpha", "Flora/flora_vyr_mother_flower_alpha.fbx",         "Flora",        True,  2000, build_flora_vyr_mother_flower_alpha),
    ("flora_vyr_mother_flower_beta",  "Flora/flora_vyr_mother_flower_beta.fbx",          "Flora",        True,  2000, build_flora_vyr_mother_flower_beta),
    ("flora_vyr_mother_flower_gamma", "Flora/flora_vyr_mother_flower_gamma.fbx",         "Flora",        True,  2000, build_flora_vyr_mother_flower_gamma),
    ("flora_vyr_canopy_tree_01",      "Flora/flora_vyr_canopy_tree_01.fbx",              "Flora",        False, 2000, build_flora_vyr_canopy_tree_01),
    ("flora_vyr_canopy_tree_02",      "Flora/flora_vyr_canopy_tree_02.fbx",              "Flora",        False, 2000, build_flora_vyr_canopy_tree_02),
    ("flora_vyr_glass_canopy_a",      "Flora/flora_vyr_glass_canopy_a.fbx",              "Flora",        False, 2000, build_flora_vyr_glass_canopy_a),
    ("flora_vyr_glass_canopy_b",      "Flora/flora_vyr_glass_canopy_b.fbx",              "Flora",        False, 2000, build_flora_vyr_glass_canopy_b),
    ("flora_vyr_giant_mushroom_01",   "Flora/flora_vyr_giant_mushroom_01.fbx",           "Flora",        False, 1500, build_flora_vyr_giant_mushroom_01),
    ("flora_vyr_giant_mushroom_02",   "Flora/flora_vyr_giant_mushroom_02.fbx",           "Flora",        False, 1500, build_flora_vyr_giant_mushroom_02),
    ("flora_vyr_scorched_root_tree",  "Flora/flora_vyr_scorched_root_tree.fbx",          "Flora",        False, 1500, build_flora_vyr_scorched_root_tree),
    ("flora_vyr_venom_orchid_01",     "Flora/flora_vyr_venom_orchid_01.fbx",             "Flora",        False, 1200, build_flora_vyr_venom_orchid_01),
    ("flora_vyr_venom_orchid_02",     "Flora/flora_vyr_venom_orchid_02.fbx",             "Flora",        False, 1200, build_flora_vyr_venom_orchid_02),
    ("flora_vyr_spore_bed",           "Flora/flora_vyr_spore_bed.fbx",                   "Flora",        False, 1200, build_flora_vyr_spore_bed),
    # --- Props & Interactables [F] (10) ---
    ("prop_vyr_nectar_fountain",      "Props/prop_vyr_nectar_fountain.fbx",              "Prop",         True,  1500, build_prop_vyr_nectar_fountain),
    ("prop_vyr_extraction_beacon",    "Props/prop_vyr_extraction_beacon.fbx",            "Prop",         True,  1500, build_prop_vyr_extraction_beacon),
    ("prop_vyr_checkpoint_monolith",  "Props/prop_vyr_checkpoint_monolith.fbx",          "Prop",         True,  1200, build_prop_vyr_checkpoint_monolith),
    ("prop_vyr_chemical_vat",         "Props/prop_vyr_chemical_vat.fbx",                 "Prop",         False, 1500, build_prop_vyr_chemical_vat),
    ("prop_vyr_spore_chest",          "Props/prop_vyr_spore_chest.fbx",                  "Prop",         True,  1000, build_prop_vyr_spore_chest),
    ("prop_vyr_dredge_super_chest",   "Props/prop_vyr_dredge_super_chest.fbx",           "Prop",         True,  1200, build_prop_vyr_dredge_super_chest),
    ("prop_vyr_incendiary_canister",  "Props/prop_vyr_incendiary_canister.fbx",          "Prop",         False, 1000, build_prop_vyr_incendiary_canister),
    ("prop_vyr_nursery_nest_planter", "Props/prop_vyr_nursery_nest_planter.fbx",         "Prop",         False, 1200, build_prop_vyr_nursery_nest_planter),
    ("prop_vyr_crystal_root_node",    "Props/prop_vyr_crystal_root_node.fbx",            "Prop",         False, 1000, build_prop_vyr_crystal_root_node),
    ("prop_vyr_ravine_cliff",         "Props/prop_vyr_ravine_cliff.fbx",                 "Prop",         False, 1500, build_prop_vyr_ravine_cliff),
]


def build_all_assets(only_ids=None):
    ensure_directories_and_metas()
    print(f"=== [STEP 2] Building Phase 6 Selva de Vyr 3D Assets ({len(ASSET_REGISTRY)} total) ===", flush=True)
    results = {}
    for aid, rel_p, cat, is_f, min_t, fn in ASSET_REGISTRY:
        if only_ids and aid not in only_ids:
            continue
        t0 = time.time()
        info = fn()
        info["cat"] = cat
        info["elapsed"] = time.time() - t0
        results[aid] = info
    return results


# --- CYCLES STUDIO RENDERING HELPERS ---

def _setup_cycles_studio(res_x, res_y, samples=24, bg_color=(0.022, 0.036, 0.044)):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.075
    scene.cycles.max_bounces = 1
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transmission_bounces = 1
    scene.cycles.transparent_max_bounces = 1
    scene.cycles.sample_clamp_direct = 6.0
    scene.cycles.sample_clamp_indirect = 3.5
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    scene.view_settings.exposure = 0.30

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (*bg_color, 1.0)
        bg.inputs[1].default_value = 0.90


def _add_studio_lights_and_floor(bounds_center, bounds_radius, add_floor=True):
    r = max(1.0, bounds_radius)
    c = Vector(bounds_center)

    def make_sun(name, dir_vec, energy, color, angle_deg=6.0):
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = color
        ld.angle = math.radians(angle_deg)
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.rotation_euler = Vector(dir_vec).normalized().to_track_quat("-Z", "Y").to_euler()
        lo.visible_camera = False
        return lo

    # Crisp, low-noise 3-Point Studio Rig (fast in Cycles CPU with use_denoising=False!)
    make_sun("KeySun",  (-0.55,  0.65, -0.70), 3.4, (1.00, 0.97, 0.92), angle_deg=7.0)
    make_sun("FillSun", ( 0.72,  0.48, -0.45), 1.4, (0.62, 0.92, 1.00), angle_deg=16.0)
    make_sun("RimSun",  ( 0.25, -0.82, -0.52), 2.5, (0.52, 1.00, 0.84), angle_deg=10.0)

    if add_floor:
        # Sleek dark matte studio turntable plinth directly beneath asset (fast adaptive backdrop convergence!)
        bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=r * 1.38, depth=0.05, location=(c.x, c.y, -0.026))
        fl = bpy.context.active_object
        fl.name = "StudioFloor"
        fmat = bpy.data.materials.new("StudioFloorMat")
        fmat.use_nodes = True
        bsdf = fmat.node_tree.nodes["Principled BSDF"]
        bsdf.inputs["Base Color"].default_value = (0.024, 0.036, 0.044, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.86
        bsdf.inputs["Metallic"].default_value = 0.0
        fl.data.materials.append(fmat)


def _import_fbx_objs(rel_subpath):
    fbx_path = os.path.join(VYR_ROOT, rel_subpath)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    new_objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    # Restore material emission/roughness presets from material name for accurate Cycles look
    for o in new_objs:
        for mat in o.data.materials:
            if not mat or not mat.use_nodes:
                continue
            bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if not bsdf:
                continue
            for key, (_, rough, coat, em_str, _) in MAT_PRESETS.items():
                if mat.name.startswith(f"MAT_Vyr_{key}"):
                    bsdf.inputs["Roughness"].default_value = rough
                    if "Coat Weight" in bsdf.inputs:
                        bsdf.inputs["Coat Weight"].default_value = coat
                    if "Coat Roughness" in bsdf.inputs:
                        bsdf.inputs["Coat Roughness"].default_value = 0.28
                    bsdf.inputs["Emission Strength"].default_value = em_str
                    break
    return new_objs


def _objs_bounds(objs):
    pts = []
    for o in objs:
        for c in o.bound_box:
            pts.append(o.matrix_world @ Vector(c))
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    ctr = 0.5 * (mn + mx)
    rad = max(0.35, 0.5 * (mx - mn).length)
    return mn, mx, ctr, rad


def _render_single_tile(rel_subpath, out_png, res_x=300, res_y=300, az_deg=34.0, elev_deg=20.0, samples=24, dist_mult=2.45, use_cache=True):
    fbx_path = os.path.join(VYR_ROOT, rel_subpath)
    clear_blender_scene()
    objs = _import_fbx_objs(rel_subpath)
    mn, mx, ctr, rad = _objs_bounds(objs)
    tris = sum(sum(max(1, len(p.vertices) - 2) for p in o.data.polygons) for o in objs)
    sz = mx - mn

    if use_cache and os.path.exists(out_png) and os.path.getsize(out_png) > 4096:
        if os.path.getmtime(out_png) >= os.path.getmtime(fbx_path):
            print(f"  [CACHE] Reusing {os.path.basename(out_png)}", flush=True)
            return tris, (sz.x, sz.y, sz.z)

    _setup_cycles_studio(res_x, res_y, samples=samples)
    _add_studio_lights_and_floor(ctr, rad, add_floor=True)

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 50.0
    cam_d.clip_start = 0.05
    cam_d.clip_end = 1000.0
    cam_o = bpy.data.objects.new("Cam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    bpy.context.scene.camera = cam_o

    az = math.radians(az_deg)
    el = math.radians(elev_deg)
    dist = rad * dist_mult
    cam_pos = ctr + Vector((sin(az) * cos(el) * dist, -cos(az) * cos(el) * dist, sin(el) * dist))
    cam_o.location = cam_pos
    cam_o.rotation_euler = (ctr - cam_pos).normalized().to_track_quat("-Z", "Y").to_euler()

    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    return tris, (sz.x, sz.y, sz.z)


def _compose_contact_sheet(title, tiles, cols, out_path, tile_w=320, tile_h=320):
    """Compose labeled dark studio contact sheet from rendered tile PNGs."""
    pad = 14
    hdr_h = 56
    lbl_h = 52
    rows = math.ceil(len(tiles) / float(cols))
    W = pad + cols * (tile_w + pad)
    H = hdr_h + pad + rows * (tile_h + lbl_h + pad)
    canvas = Image.new("RGB", (W, H), (12, 17, 22))
    draw = ImageDraw.Draw(canvas)

    try:
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        font_name = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_title = font_name = font_sub = ImageFont.load_default()

    draw.rectangle([(0, 0), (W, hdr_h)], fill=(18, 28, 34))
    draw.line([(0, hdr_h - 1), (W, hdr_h - 1)], fill=(48, 195, 160), width=2)
    draw.text((18, 16), title, fill=(175, 248, 225), font=font_title)

    for idx, tinfo in enumerate(tiles):
        r = idx // cols
        c = idx % cols
        x = pad + c * (tile_w + pad)
        y = hdr_h + pad + r * (tile_h + lbl_h + pad)
        draw.rectangle([(x - 2, y - 2), (x + tile_w + 1, y + tile_h + lbl_h + 1)],
                       fill=(20, 27, 33), outline=(45, 78, 86), width=1)
        im = Image.open(tinfo["png"]).convert("RGB").resize((tile_w, tile_h), Image.LANCZOS)
        canvas.paste(im, (x, y))
        badge = " [F]" if tinfo.get("interactable") else ""
        label = f"{tinfo['label']}{badge}"
        sx, sy, sz = tinfo["dims"]
        sub = f"{tinfo['tris']:,} tris  |  {sx:.1f} x {sy:.1f} x {sz:.1f} m"
        draw.text((x + 10, y + tile_h + 7), label, fill=(235, 248, 245) if not badge else (120, 255, 200), font=font_name)
        draw.text((x + 10, y + tile_h + 28), sub, fill=(145, 185, 195), font=font_sub)

    canvas.save(out_path)
    print(f"  [SHEET] Saved {out_path} ({W}x{H})", flush=True)


def _place_fbx_instance(rel_subpath, pos, yaw_deg=0.0, sc=1.0):
    """Import an FBX upright by parenting its meshes to a clean Z-up Empty pivot."""
    piv = bpy.data.objects.new(f"Piv_{os.path.basename(rel_subpath)}", None)
    bpy.context.collection.objects.link(piv)
    piv.location = Vector(pos)
    piv.rotation_euler = (0.0, 0.0, math.radians(yaw_deg))
    piv.scale = Vector((sc, sc, sc))
    objs = _import_fbx_objs(rel_subpath)
    for o in objs:
        o.parent = piv
    return objs


def render_hero_cria_and_flowers(out_png):
    """Hero 3/4 composite close-up: Cria Albina perched among the 3 Mother-Flowers & Nursery Nest."""
    clear_blender_scene()
    _setup_cycles_studio(800, 600, samples=24, bg_color=(0.018, 0.032, 0.042))
    placements = [
        ("NPCs/npc_vyr_cria_albina.fbx",           (0.0,  -1.45, 0.0),  20.0, 1.05),
        ("Flora/flora_vyr_mother_flower_alpha.fbx", (-3.1, 1.25, 0.0), -25.0, 1.00),
        ("Flora/flora_vyr_mother_flower_beta.fbx",  (0.0,  2.65, 0.0),  10.0, 1.00),
        ("Flora/flora_vyr_mother_flower_gamma.fbx", (3.1,  1.25, 0.0),  30.0, 1.00),
        ("Props/prop_vyr_nursery_nest_planter.fbx", (-2.6, -1.55, 0.0), -35.0, 0.72),
    ]
    all_objs = []
    for rel, pos, yaw, sc in placements:
        all_objs.extend(_place_fbx_instance(rel, pos, yaw, sc))
    bpy.context.view_layer.update()
    _, _, ctr, rad = _objs_bounds(all_objs)
    _add_studio_lights_and_floor(ctr, rad, add_floor=True)

    cam_d = bpy.data.cameras.new("HeroCam")
    cam_d.lens = 42.0
    cam_o = bpy.data.objects.new("HeroCam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    bpy.context.scene.camera = cam_o
    cam_pos = Vector((3.2, -9.2, 3.4))
    target = Vector((-0.2, 0.4, 1.65))
    cam_o.location = cam_pos
    cam_o.rotation_euler = (target - cam_pos).normalized().to_track_quat("-Z", "Y").to_euler()

    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print(f"  [HERO] Saved {out_png}", flush=True)


def render_phase6_diorama(out_png):
    """Full Assembled Phase 6 Selva Venenosa de Vyr Diorama (1280x720 Cycles — full uncropped Mother-Canopy!)."""
    clear_blender_scene()
    _setup_cycles_studio(1280, 720, samples=24, bg_color=(0.014, 0.028, 0.038))
    bpy.context.scene.cycles.sample_clamp_direct = 5.0
    bpy.context.scene.cycles.sample_clamp_indirect = 3.0

    # Organic dark mossy jungle valley floor + sinuous winding glowing bioluminescent lagoon stream (ZERO rectangular tiling!)
    bm_fl = bmesh.new()
    add_beveled_box(bm_fl, (0, 22, -0.5), (160, 180, 1.0), "moss_rock", bevel_w=0.05)
    river_ctrl = [
        (-2.5, -24.0, 0.05), (1.8, -12.0, 0.05), (-1.4, 0.0, 0.05),
        (1.6, 12.0, 0.05), (0.0, 26.0, 0.05), (-1.2, 42.0, 0.05),
    ]
    r_pts = catmull_rom_pts(river_ctrl, 8)
    r_wids = [5.2, 4.4, 5.8, 4.8, 6.2, 7.0]
    add_swept_tube(bm_fl, r_pts, r_wids, "petal_biolum", segs=12, ellip=(1.0, 0.02), uv_v_scale=0.08)
    # Irregular mossy stepping stones & organic shoreline embankments framing the glowing stream!
    bank_rocks = [
        (-5.8, -14.0, 2.2, 2.8, 0.65, 901), ( 6.2, -13.5, 2.4, 2.6, 0.60, 902),
        (-6.5,  -4.5, 2.6, 3.2, 0.72, 903), ( 6.8,  -3.8, 2.5, 2.9, 0.68, 904),
        (-5.6,   7.5, 2.8, 3.0, 0.75, 905), ( 6.4,   8.2, 2.7, 3.1, 0.72, 906),
        (-6.2,  16.5, 3.2, 3.4, 0.85, 907), ( 6.6,  17.0, 3.1, 3.2, 0.80, 908),
    ]
    for bx, by, brx, bry, brz, bsd in bank_rocks:
        add_rock_massif(bm_fl, (bx, by, brz * 0.35), brx, bry, brz, "moss_vivid", subdivisions=2, seed=bsd, strata=0.10)
    uv_l = bm_fl.loops.layers.uv.verify()
    ensure_clean_box_uvs(bm_fl, uv_l, tile_meters=11.0)
    fl_mesh = bpy.data.meshes.new("DioramaGround")
    bm_fl.to_mesh(fl_mesh)
    bm_fl.free()
    all_mats = build_material_bank()
    for m in all_mats:
        fl_mesh.materials.append(m)
    fl_obj = bpy.data.objects.new("DioramaGround", fl_mesh)
    bpy.context.collection.objects.link(fl_obj)

    scene_items = [
        # Background monumental Mother-Canopy Tree (FULL UNCROPPED CROWN!) & Jagged Basalt Ravine Cliffs
        ("Architecture/arch_vyr_mother_canopy_trunk.fbx", (0.0,  56.0, 0.0), 180.0, 0.56),
        ("Props/prop_vyr_ravine_cliff.fbx",               (-34.0, 44.0, 0.0),  28.0, 0.92),
        ("Props/prop_vyr_ravine_cliff.fbx",               ( 34.0, 42.0, 0.0), -32.0, 0.88),
        # Midground Root Bridge Arch + Spore Gate
        ("Architecture/arch_vyr_root_arch.fbx",           (0.0,  22.0, 0.0),   0.0, 1.00),
        ("Architecture/arch_vyr_dredge_spore_gate.fbx",   (0.0,  34.0, 0.0),   0.0, 0.95),
        # Left Sanctuary (06b/06c)
        ("Architecture/arch_vyr_nursery_stained_arch.fbx", (-15.5, 11.5, 0.0), 32.0, 0.92),
        ("Architecture/arch_vyr_sanctuary_arch.fbx",       (-17.5, 27.0, 0.0), 22.0, 0.95),
        ("NPCs/npc_vyr_cria_albina.fbx",                   (-10.2,  2.8, 0.0), 38.0, 1.40),
        ("Props/prop_vyr_nursery_nest_planter.fbx",        (-14.2,  5.5, 0.0), 20.0, 1.00),
        ("Flora/flora_vyr_mother_flower_alpha.fbx",        (-12.5, -3.8, 0.0), 25.0, 1.00),
        ("Flora/flora_vyr_mother_flower_beta.fbx",         (-17.2,  1.2, 0.0), 40.0, 1.00),
        ("Flora/flora_vyr_mother_flower_gamma.fbx",        (-8.6,   9.2, 0.0), 15.0, 1.00),
        ("Props/prop_vyr_nectar_fountain.fbx",             (-6.8,  -3.5, 0.0),  0.0, 0.95),
        ("Flora/flora_vyr_glass_canopy_a.fbx",             (-24.0, 16.5, 0.0), 20.0, 0.95),
        ("Flora/flora_vyr_glass_canopy_b.fbx",             (-23.0,  1.5, 0.0), -30.0, 0.90),
        # Right Order Dredge Invasion (06d)
        ("Architecture/arch_vyr_alchemical_dredge_crane.fbx", (16.0, 14.5, 0.0), -28.0, 0.88),
        ("Architecture/arch_vyr_alchemical_pipeline.fbx",     (19.5,  2.2, 0.0), -52.0, 0.90),
        ("Props/prop_vyr_chemical_vat.fbx",                   (12.6,  8.5, 0.0), -20.0, 0.88),
        ("Props/prop_vyr_incendiary_canister.fbx",            (10.8, -2.8, 0.0), -35.0, 1.00),
        ("Props/prop_vyr_dredge_super_chest.fbx",             (12.8, -6.0, 0.0), -40.0, 1.00),
        ("Flora/flora_vyr_scorched_root_tree.fbx",            (23.5, 23.0, 0.0),  15.0, 0.98),
        # Center Foreground Boss Showdown: Sovereign vs Corrupted Alchemist!
        ("Bosses/boss_vyr_corrupted_alchemist.fbx",           ( 4.6,  1.4, 0.0), -34.0, 1.32),
        ("Bosses/boss_vyr_bio_sovereign.fbx",                 (-4.4,  2.4, 0.0),  34.0, 1.32),
        # Foreground Lush Flora, Giant Mushrooms, Orchids, Spore Beds, Beacons & Chests
        ("Flora/flora_vyr_giant_mushroom_01.fbx",             (-16.5, -9.2, 0.0), 15.0, 1.00),
        ("Flora/flora_vyr_giant_mushroom_02.fbx",             ( 16.0, -8.8, 0.0), -25.0, 0.95),
        ("Flora/flora_vyr_canopy_tree_01.fbx",                (-26.5, 29.0, 0.0), 10.0, 1.05),
        ("Flora/flora_vyr_canopy_tree_02.fbx",                ( 27.5, 29.0, 0.0), -20.0, 1.05),
        ("Flora/flora_vyr_venom_orchid_01.fbx",               (-9.2,  -8.8, 0.0), 30.0, 1.00),
        ("Flora/flora_vyr_venom_orchid_02.fbx",               ( 8.6,  -8.6, 0.0), -20.0, 1.00),
        ("Flora/flora_vyr_spore_bed.fbx",                     (-2.8,  -9.2, 0.0), 15.0, 1.00),
        ("Props/prop_vyr_checkpoint_monolith.fbx",            (-5.2, -11.5, 0.0), 18.0, 1.00),
        ("Props/prop_vyr_extraction_beacon.fbx",              ( 4.8, -11.8, 0.0), -18.0, 0.95),
        ("Props/prop_vyr_spore_chest.fbx",                    (-12.0, -10.2, 0.0), 28.0, 1.05),
        ("Props/prop_vyr_crystal_root_node.fbx",              ( 8.8,   5.2, 0.0), -15.0, 0.98),
    ]
    for rel, pos, yaw, sc in scene_items:
        _place_fbx_instance(rel, pos, yaw, sc)

    def add_sun(name, rot_deg, energy, color):
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = color
        ld.angle = math.radians(10.0)
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        lo.visible_camera = False

    add_sun("JungleKeySun", (52, -18, 32), 2.5, (0.96, 0.96, 0.90))
    add_sun("BioRimSun",    (38, 16, -155), 1.6, (0.45, 0.98, 0.85))
    # All local accent lights explicitly invisible to camera & glossy rays (ZERO floating light rectangles!)
    for pname, ppos, pcol, peng in [
        ("DredgeGlow",     (12.0, 4.0, 8.5),  (1.00, 0.48, 0.16), 11000.0),
        ("SanctuaryGlow",  (-12.0, 3.0, 7.5), (0.30, 0.98, 0.85), 10000.0),
        ("CanopyBackGlow", (0.0, 38.0, 28.0), (0.42, 1.00, 0.82), 38000.0),
    ]:
        ld = bpy.data.lights.new(pname, type="POINT")
        ld.energy = peng
        ld.color = pcol
        ld.shadow_soft_size = 2.5
        lo = bpy.data.objects.new(pname, ld)
        bpy.context.collection.objects.link(lo)
        lo.location = Vector(ppos)
        lo.visible_camera = False
        lo.visible_glossy = False

    # Sweeping 22mm panoramic hero framing showing FULL uncropped Mother-Canopy crown + whole valley!
    cam_d = bpy.data.cameras.new("DioramaCam")
    cam_d.lens = 22.0
    cam_d.clip_end = 500.0
    cam_o = bpy.data.objects.new("DioramaCam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    bpy.context.scene.camera = cam_o
    cam_pos = Vector((0.0, -34.5, 13.5))
    target = Vector((0.0, 18.0, 14.5))
    cam_o.location = cam_pos
    cam_o.rotation_euler = (target - cam_pos).normalized().to_track_quat("-Z", "Y").to_euler()

    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print(f"  [DIORAMA] Saved {out_png}", flush=True)


def render_all_qa_sheets(parts=None):
    os.makedirs(QA_DIR, exist_ok=True)
    tmp_dir = os.path.join(QA_DIR, "_tiles")
    os.makedirs(tmp_dir, exist_ok=True)
    want = set(parts) if parts else {"sheet1", "sheet2", "sheet3", "sheet4", "heroes", "diorama"}
    print(f"=== [STEP 3] Rendering Cycles Studio QA Suite (parts={sorted(want)}) ===", flush=True)

    reg_map = {r[0]: r for r in ASSET_REGISTRY}

    def render_tile_entry(aid, label=None, az=34.0, elev=20.0, dist_mult=2.45, res=300):
        _, rel_p, _, is_f, _, _ = reg_map[aid]
        tag = f"{aid}_{int(az)}"
        tp = os.path.join(tmp_dir, f"{tag}.png")
        tris, dims = _render_single_tile(rel_p, tp, res_x=res, res_y=res, az_deg=az, elev_deg=elev, samples=24, dist_mult=dist_mult, use_cache=True)
        return {"png": tp, "label": label or aid, "tris": tris, "dims": dims, "interactable": is_f}

    if "sheet1" in want:
        s1_tiles = [
            render_tile_entry("boss_vyr_corrupted_alchemist", "boss_vyr_corrupted_alchemist (Front 3/4)", az=30.0, elev=15.0, dist_mult=2.35, res=340),
            render_tile_entry("boss_vyr_bio_sovereign",       "boss_vyr_bio_sovereign (Front 3/4)",       az=30.0, elev=15.0, dist_mult=2.35, res=340),
            render_tile_entry("npc_vyr_cria_albina",          "npc_vyr_cria_albina (Front 3/4)",          az=38.0, elev=18.0, dist_mult=2.30, res=340),
            render_tile_entry("boss_vyr_corrupted_alchemist", "boss_vyr_corrupted_alchemist (Back 3/4)",  az=148.0, elev=18.0, dist_mult=2.35, res=340),
            render_tile_entry("boss_vyr_bio_sovereign",       "boss_vyr_bio_sovereign (Back 3/4)",        az=148.0, elev=18.0, dist_mult=2.35, res=340),
            render_tile_entry("npc_vyr_cria_albina",          "npc_vyr_cria_albina (Back 3/4)",           az=142.0, elev=20.0, dist_mult=2.30, res=340),
        ]
        _compose_contact_sheet("FASE 6 · SELVA DE VYR — SHEET 01: BOSSES & NPC (FRONT & BACK 3/4)",
                               s1_tiles, cols=3, out_path=os.path.join(QA_DIR, "sheet_01_bosses_npc.png"), tile_w=340, tile_h=340)

    if "sheet2" in want:
        arch_ids = [r[0] for r in ASSET_REGISTRY if r[2] == "Architecture"]
        s2_tiles = [render_tile_entry(aid, az=30.0, elev=18.0, dist_mult=2.40, res=300) for aid in arch_ids]
        s2_tiles.append(render_tile_entry("arch_vyr_dredge_spore_gate", "arch_vyr_dredge_spore_gate (Rear 3/4)", az=152.0, elev=18.0, dist_mult=2.40, res=300))
        _compose_contact_sheet("FASE 6 · SELVA DE VYR — SHEET 02: ARCHITECTURE (7 MONUMENTAL ASSETS)",
                               s2_tiles, cols=4, out_path=os.path.join(QA_DIR, "sheet_02_architecture.png"), tile_w=300, tile_h=300)

    if "sheet3" in want:
        flora_ids = [r[0] for r in ASSET_REGISTRY if r[2] == "Flora"]
        s3_tiles = [render_tile_entry(aid, az=34.0, elev=22.0, dist_mult=2.45, res=290) for aid in flora_ids]
        _compose_contact_sheet("FASE 6 · SELVA DE VYR — SHEET 03: FLORA & MOTHER-FLOWERS PUZZLE (13 ASSETS)",
                               s3_tiles, cols=4, out_path=os.path.join(QA_DIR, "sheet_03_flora_puzzle.png"), tile_w=290, tile_h=290)

    if "sheet4" in want:
        prop_ids = [r[0] for r in ASSET_REGISTRY if r[2] == "Prop"]
        s4_tiles = [render_tile_entry(aid, az=34.0, elev=22.0, dist_mult=2.40, res=290) for aid in prop_ids]
        _compose_contact_sheet("FASE 6 · SELVA DE VYR — SHEET 04: PROPS & INTERACTABLES [F] (10 ASSETS)",
                               s4_tiles, cols=4, out_path=os.path.join(QA_DIR, "sheet_04_props.png"), tile_w=290, tile_h=290)

    if "heroes" in want or "alchemist_hero" in want:
        _render_single_tile("Bosses/boss_vyr_corrupted_alchemist.fbx",
                            os.path.join(QA_DIR, "hero_corrupted_alchemist.png"),
                            res_x=800, res_y=600, az_deg=24.0, elev_deg=13.0, samples=24, dist_mult=2.95, use_cache=False)
        print(f"  [HERO] Saved {os.path.join(QA_DIR, 'hero_corrupted_alchemist.png')}", flush=True)

    if "heroes" in want:
        _render_single_tile("Bosses/boss_vyr_bio_sovereign.fbx",
                            os.path.join(QA_DIR, "hero_bio_sovereign.png"),
                            res_x=800, res_y=600, az_deg=24.0, elev_deg=14.0, samples=24, dist_mult=2.95, use_cache=False)
        print(f"  [HERO] Saved {os.path.join(QA_DIR, 'hero_bio_sovereign.png')}", flush=True)

        render_hero_cria_and_flowers(os.path.join(QA_DIR, "hero_cria_albina_and_mother_flowers.png"))

    if "cria_hero" in want:
        render_hero_cria_and_flowers(os.path.join(QA_DIR, "hero_cria_albina_and_mother_flowers.png"))

    if "diorama" in want:
        render_phase6_diorama(os.path.join(QA_DIR, "diorama_selva_vyr.png"))


# ==============================================================================
# 8. HEADLESS FBX RE-IMPORT & GLOBAL UNITY .META / GUID SELF-AUDIT
# ==============================================================================

def verify_all_assets():
    print("=== [STEP 4] Headless FBX Re-Import & Global Unity .meta/GUID Verification ===", flush=True)
    failures = []

    tex_count = 0
    for tex_base, _ in TEXTURE_SPECS:
        for suf in ("albedo", "normal", "metallic", "emissive"):
            p = os.path.join(TEX_DIR, f"{tex_base}_{suf}.png")
            pm = p + ".meta"
            if not os.path.exists(p) or os.path.getsize(p) < 1024:
                failures.append(f"MISSING/TINY TEXTURE: {p}")
            else:
                tex_count += 1
            if not os.path.exists(pm):
                failures.append(f"MISSING TEXTURE META: {pm}")
            elif suf == "normal":
                txt = open(pm, encoding="utf-8").read()
                if "textureType: 1" not in txt:
                    failures.append(f"NORMAL META MISSING textureType: 1 -> {pm}")

    ok_models = 0
    for aid, rel_p, cat, is_f, min_t, _ in ASSET_REGISTRY:
        fbx_path = os.path.join(VYR_ROOT, rel_p)
        meta_path = fbx_path + ".meta"
        if not os.path.exists(fbx_path):
            failures.append(f"MISSING FBX: {fbx_path}")
            continue
        if not os.path.exists(meta_path):
            failures.append(f"MISSING FBX META: {meta_path}")
        fkb = os.path.getsize(fbx_path) / 1024.0
        if fkb < 5.0:
            failures.append(f"TINY FBX (<5KB): {aid} ({fkb:.1f} KB)")

        clear_blender_scene()
        objs = _import_fbx_objs(rel_p)
        if not objs:
            failures.append(f"NO MESHES ON REIMPORT: {aid}")
            continue

        tris = 0
        uv_ok = True
        tex_ok = True
        mat_count = 0
        for o in objs:
            tris += sum(max(1, len(p.vertices) - 2) for p in o.data.polygons)
            if len(o.data.uv_layers) == 0:
                uv_ok = False
            if len(o.data.materials) == 0:
                tex_ok = False
            for m in o.data.materials:
                if m is None or not m.use_nodes:
                    tex_ok = False
                    continue
                mat_count += 1
                img_nodes = [n for n in m.node_tree.nodes if n.type == "TEX_IMAGE"]
                if not img_nodes:
                    tex_ok = False
                for n in img_nodes:
                    if not n.image or not os.path.exists(bpy.path.abspath(n.image.filepath)):
                        tex_ok = False

        mn, mx, _, _ = _objs_bounds(objs)
        sx, sy, sz = mx.x - mn.x, mx.y - mn.y, mx.z - mn.z
        if tris < min_t:
            failures.append(f"LOW TRIS: {aid} has {tris} < {min_t}")
        if not uv_ok:
            failures.append(f"MISSING UV: {aid}")
        if not tex_ok:
            failures.append(f"BROKEN/MISSING PBR TEXTURES ON REIMPORT: {aid}")
        if abs(mn.z) > 0.25:
            failures.append(f"BAD GROUNDING: {aid} minZ={mn.z:.3f}")
        if is_f and (sx >= 24.0 or sy >= 24.0):
            failures.append(f"INTERACTABLE VISUAL GUARD VIOLATION (>=24m): {aid} ({sx:.2f}x{sy:.2f})")
        ok_models += 1
        print(
            f"  [VERIFY] {aid:34s} | {tris:6d} tris | {sx:5.2f}x{sy:5.2f}x{sz:5.2f}m | "
            f"minZ={mn.z:+.4f} | mats={mat_count} | UV={'OK' if uv_ok else 'FAIL'} | PBR={'OK' if tex_ok else 'FAIL'}",
            flush=True,
        )

    for sub in ("", "Textures", "Bosses", "NPCs", "Architecture", "Flora", "Props"):
        fp = os.path.join(VYR_ROOT, sub) if sub else VYR_ROOT
        if not os.path.exists(fp.rstrip("/\\") + ".meta"):
            failures.append(f"MISSING FOLDER META: {fp}.meta")

    guid_map = {}
    dups = []
    for root, _, files in os.walk(ASSETS_ROOT):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            mp = os.path.join(root, fn)
            try:
                with open(mp, "r", encoding="utf-8", errors="ignore") as f:
                    for line in f:
                        if line.startswith("guid:"):
                            g = line.split(":", 1)[1].strip()
                            if g in guid_map:
                                dups.append((g, guid_map[g], mp))
                            else:
                                guid_map[g] = mp
                            break
            except OSError:
                pass
    vyr_dups = [d for d in dups if "SelvaVyr" in d[1] or "SelvaVyr" in d[2]]
    if vyr_dups:
        for g, p1, p2 in vyr_dups:
            failures.append(f"GUID COLLISION {g}: {p1} vs {p2}")

    print(
        f"=== VERIFY SUMMARY: {ok_models}/33 FBX OK | {tex_count}/28 PBR PNG OK | "
        f"SelvaVyr GUID collisions={len(vyr_dups)} | Failures={len(failures)} ===",
        flush=True,
    )
    for fmsg in failures:
        print(f"  [FAIL] {fmsg}", flush=True)
    return len(failures) == 0


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--all", action="store_true")
    parser.add_argument("--textures", action="store_true")
    parser.add_argument("--build", action="store_true")
    parser.add_argument("--render", action="store_true")
    parser.add_argument("--render-part", type=str, default="")
    parser.add_argument("--verify", action="store_true")
    parser.add_argument("--only", type=str, default="")
    args, _ = parser.parse_known_args(argv)

    run_all = args.all or not (args.textures or args.build or args.render or args.render_part or args.verify)
    only_ids = {s.strip() for s in args.only.split(",") if s.strip()} if args.only else None

    if run_all or args.textures:
        generate_all_pbr_textures()
    if run_all or args.build:
        build_all_assets(only_ids=only_ids)
    if run_all or args.verify:
        ok = verify_all_assets()
        if not ok:
            print("WARNING: Verification detected issues above!", flush=True)
    if run_all or args.render or args.render_part:
        parts = [p.strip() for p in args.render_part.split(",") if p.strip()] if args.render_part else None
        render_all_qa_sheets(parts=parts)


if __name__ == "__main__":
    main()
