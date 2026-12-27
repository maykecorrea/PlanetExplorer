"""
Build Onda 3 AAA Hero Architecture & Landmark Tech Props for Aurea-Nexo.

Rebuilds (preserving original .fbx.meta GUIDs):
  - building_conclave_citadel_north.fbx
  - building_hydro_aether_forge.fbx

Creates (new unique .fbx.meta GUIDs):
  - building_grand_emporium_hall.fbx
  - building_quantum_bank_vault.fbx
  - building_prismatic_exchange_spire.fbx
  - building_imperial_tavern_salon.fbx
  - tech_apothecary_aether_cauldron.fbx
  - tech_quantum_vault_terminal.fbx

Generates 12 bespoke 1024x1024 PBR texture sets in:
  Game/Assets/Resources/Textures/AureaNexo/HeroArch/

Renders an 8-panel Cycles CPU (use_denoising=False, AgX) QA sheet to:
  /home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/aurea_hero_arch_8_qa.png

Run via:
  blender --background --python BlenderSource/Scripts/build_aurea_nexo_hero_buildings_aaa.py
"""

import json
import math
import os
import re
import uuid
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image, ImageDraw, ImageFont

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------
REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS_BUILDINGS_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/AureaNexo/Buildings")
MODELS_TECH_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/AureaNexo/Tech")
MASTER_TEX_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/AureaNexo")
HERO_TEX_DIR = os.path.join(MASTER_TEX_DIR, "HeroArch")
HERO_TEX_RES_PREFIX = "Textures/AureaNexo/HeroArch/"
QA_SHEET_PATH = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "aurea_hero_arch_8_qa.png"
)
MANIFEST_OUT_PATH = "/tmp/aurea_hero_arch_manifest_entries.json"

TEX_SIZE = 1024
SKIP_TEXTURES = os.environ.get("HERO_ARCH_SKIP_TEX", "0") == "1"
SKIP_RENDER = os.environ.get("HERO_ARCH_SKIP_RENDER", "0") == "1"
ONLY_ASSETS = [s.strip() for s in os.environ.get("HERO_ARCH_ONLY", "").split(",") if s.strip()]

REBUILT_PRESERVE_META = {
    "building_conclave_citadel_north",
    "building_hydro_aether_forge",
}

# ---------------------------------------------------------------------------
# Unity GUID & .meta Utilities (collision-free across entire repo)
# ---------------------------------------------------------------------------
_USED_GUIDS = set()


def load_existing_guids():
    _USED_GUIDS.clear()
    assets_root = os.path.join(REPO_ROOT, "Game/Assets")
    for root, _, files in os.walk(assets_root):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            p = os.path.join(root, fn)
            try:
                with open(p, "r", encoding="utf-8", errors="ignore") as f:
                    head = f.read(240)
                m = re.search(r"guid:\s*([0-9a-f]{32})", head)
                if m:
                    _USED_GUIDS.add(m.group(1))
            except OSError:
                pass
    print(f"[META] Indexed {len(_USED_GUIDS)} existing repo GUIDs.")


def alloc_guid():
    while True:
        g = uuid.uuid4().hex
        if g not in _USED_GUIDS:
            _USED_GUIDS.add(g)
            return g


def read_existing_meta_guid(meta_path):
    if not os.path.isfile(meta_path):
        return None
    with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
        m = re.search(r"guid:\s*([0-9a-f]{32})", f.read(240))
    return m.group(1) if m else None


def write_folder_meta(folder_path):
    meta_path = folder_path.rstrip("/\\") + ".meta"
    if os.path.isfile(meta_path):
        return read_existing_meta_guid(meta_path)
    g = alloc_guid()
    content = f"""fileFormatVersion: 2
guid: {g}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return g


def write_png_meta(png_path, is_normal=False):
    meta_path = png_path + ".meta"
    if os.path.isfile(meta_path):
        return read_existing_meta_guid(meta_path)
    g = alloc_guid()
    srgb = 0 if is_normal else 1
    linear = 1 if is_normal else 0
    tex_type = 1 if is_normal else 0
    content = f"""fileFormatVersion: 2
guid: {g}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {srgb}
    linearTexture: {linear}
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
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 0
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
  platformSettings:
  - serializedVersion: 3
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
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return g


def write_fbx_meta_new(fbx_path):
    meta_path = fbx_path + ".meta"
    if os.path.isfile(meta_path):
        return read_existing_meta_guid(meta_path)
    g = alloc_guid()
    content = f"""fileFormatVersion: 2
guid: {g}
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
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return g


# ---------------------------------------------------------------------------
# Procedural + Master-Enhanced 1024x1024 PBR Texture Suite (HeroArch/)
# ---------------------------------------------------------------------------
def _tileable_fbm(n, octaves=(4, 8, 16, 32, 64), seed=42):
    rng = np.random.default_rng(seed)
    acc = np.zeros((n, n), dtype=np.float32)
    amp = 1.0
    total = 0.0
    for freq in octaves:
        grid = rng.random((freq, freq), dtype=np.float32)
        up = np.array(
            Image.fromarray((grid * 255).astype(np.uint8)).resize((n, n), Image.BICUBIC),
            dtype=np.float32,
        ) / 255.0
        # Slight periodic smoothing to eliminate seams
        up = gaussian_filter(up, sigma=max(0.6, n / (freq * 6.0)), mode="wrap")
        acc += up * amp
        total += amp
        amp *= 0.52
    acc /= max(total, 1e-6)
    acc = (acc - acc.min()) / max(acc.max() - acc.min(), 1e-6)
    return acc


def _height_to_normal(height, strength=4.0):
    """OpenGL tangent-space normal (+X right, +Y up, +Z out)."""
    h = height.astype(np.float32)
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    nx = -dx
    ny = dy  # image Y goes down, OpenGL normal +Y goes up
    nz = np.ones_like(nx)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([(nx * inv_len) * 0.5 + 0.5, (ny * inv_len) * 0.5 + 0.5, (nz * inv_len) * 0.5 + 0.5], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def _blend_normals(n1_u8, n2_u8, w2=0.5):
    a = n1_u8.astype(np.float32) / 255.0 * 2.0 - 1.0
    b = n2_u8.astype(np.float32) / 255.0 * 2.0 - 1.0
    v = np.stack([
        a[..., 0] * (1.0 - w2) + b[..., 0] * w2,
        a[..., 1] * (1.0 - w2) + b[..., 1] * w2,
        a[..., 2] * (1.0 - w2) + b[..., 2] * w2,
    ], axis=-1)
    ln = np.sqrt(np.sum(v * v, axis=-1, keepdims=True) + 1e-8)
    v /= ln
    return np.clip((v * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)


def _load_master_rgb(filename):
    p = os.path.join(MASTER_TEX_DIR, filename)
    im = Image.open(p).convert("RGB")
    if im.size != (TEX_SIZE, TEX_SIZE):
        im = im.resize((TEX_SIZE, TEX_SIZE), Image.LANCZOS)
    return np.asarray(im, dtype=np.float32) / 255.0


def _save_png(arr_u8, path, is_normal=False):
    Image.fromarray(arr_u8, mode="RGB").save(path, format="PNG", compress_level=6)
    write_png_meta(path, is_normal=is_normal)


def _save_set(key, albedo_f, normal_u8, emissive_f=None):
    a_u8 = np.clip(albedo_f * 255.0, 0, 255).astype(np.uint8)
    _save_png(a_u8, os.path.join(HERO_TEX_DIR, f"{key}_albedo.png"), is_normal=False)
    _save_png(normal_u8, os.path.join(HERO_TEX_DIR, f"{key}_normal.png"), is_normal=True)
    if emissive_f is not None:
        e_u8 = np.clip(emissive_f * 255.0, 0, 255).astype(np.uint8)
        _save_png(e_u8, os.path.join(HERO_TEX_DIR, f"{key}_emissive.png"), is_normal=False)


# Material catalogue specification (used both for Blender shading & JSON manifest!)
MATERIAL_DEFS = {
    "obsidian_masonry": {
        "key": "hero_obsidian_masonry",
        "metallic": 0.12,
        "smoothness": 0.44,
        "emissive": False,
        "emColor": [0.0, 0.0, 0.0],
        "emStrength": 0.0,
        "baseColor": [0.85, 0.85, 0.88, 1.0],
    },
    "obsidian_armor": {
        "key": "hero_obsidian_armor",
        "metallic": 0.42,
        "smoothness": 0.60,
        "emissive": False,
        "emColor": [0.0, 0.0, 0.0],
        "emStrength": 0.0,
        "baseColor": [0.84, 0.86, 0.90, 1.0],
    },
    "antique_gold": {
        "key": "hero_antique_gold",
        "metallic": 0.88,
        "smoothness": 0.72,
        "emissive": False,
        "emColor": [0.0, 0.0, 0.0],
        "emStrength": 0.0,
        "baseColor": [0.98, 0.92, 0.78, 1.0],
    },
    "forged_brass": {
        "key": "hero_forged_brass",
        "metallic": 0.84,
        "smoothness": 0.64,
        "emissive": False,
        "emColor": [0.0, 0.0, 0.0],
        "emStrength": 0.0,
        "baseColor": [0.96, 0.86, 0.70, 1.0],
    },
    "roof_slate_bronze": {
        "key": "hero_roof_slate_bronze",
        "metallic": 0.36,
        "smoothness": 0.54,
        "emissive": False,
        "emColor": [0.0, 0.0, 0.0],
        "emStrength": 0.0,
        "baseColor": [0.84, 0.88, 0.92, 1.0],
    },
    "stained_glass_cosmic": {
        "key": "hero_stained_glass_cosmic",
        "metallic": 0.18,
        "smoothness": 0.88,
        "emissive": True,
        "emColor": [0.46, 0.44, 1.0],
        "emStrength": 1.65,
        "baseColor": [0.95, 0.94, 1.0, 1.0],
    },
    "stained_glass_amber": {
        "key": "hero_stained_glass_amber",
        "metallic": 0.16,
        "smoothness": 0.88,
        "emissive": True,
        "emColor": [1.0, 0.72, 0.28],
        "emStrength": 1.85,
        "baseColor": [1.0, 0.94, 0.82, 1.0],
    },
    "aether_crystal_cyan": {
        "key": "hero_aether_crystal_cyan",
        "metallic": 0.15,
        "smoothness": 0.90,
        "emissive": True,
        "emColor": [0.20, 0.92, 1.0],
        "emStrength": 2.25,
        "baseColor": [0.86, 0.98, 1.0, 1.0],
    },
    "alembic_emerald": {
        "key": "hero_alembic_emerald",
        "metallic": 0.14,
        "smoothness": 0.90,
        "emissive": True,
        "emColor": [0.16, 0.96, 0.74],
        "emStrength": 2.15,
        "baseColor": [0.82, 1.0, 0.94, 1.0],
    },
    "imperial_banner_crimson": {
        "key": "hero_imperial_banner_crimson",
        "metallic": 0.10,
        "smoothness": 0.34,
        "emissive": False,
        "emColor": [0.0, 0.0, 0.0],
        "emStrength": 0.0,
        "baseColor": [0.94, 0.88, 0.88, 1.0],
    },
    "holo_ticker_cyan": {
        "key": "hero_holo_ticker_cyan",
        "metallic": 0.22,
        "smoothness": 0.92,
        "emissive": True,
        "emColor": [0.22, 0.90, 1.0],
        "emStrength": 2.05,
        "baseColor": [0.86, 0.98, 1.0, 1.0],
    },
    "dark_timber_walnut": {
        "key": "hero_dark_timber_walnut",
        "metallic": 0.05,
        "smoothness": 0.48,
        "emissive": False,
        "emColor": [0.0, 0.0, 0.0],
        "emStrength": 0.0,
        "baseColor": [0.92, 0.88, 0.84, 1.0],
    },
}


def generate_hero_textures():
    os.makedirs(HERO_TEX_DIR, exist_ok=True)
    write_folder_meta(HERO_TEX_DIR)
    if SKIP_TEXTURES and os.path.isfile(os.path.join(HERO_TEX_DIR, "hero_obsidian_masonry_albedo.png")):
        print("[TEX] Skipping texture synthesis (HERO_ARCH_SKIP_TEX=1).")
        return

    print("[TEX] Synthesizing 12 bespoke 1024x1024 PBR texture sets in HeroArch/ ...")
    N = TEX_SIZE
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    u = xx / N
    v = yy / N

    # Read master textures read-only for seamless art-direction continuity
    m_stone = _load_master_rgb("tex_wall_dark_imperial_stone.png")
    m_stone_n = np.asarray(Image.open(os.path.join(MASTER_TEX_DIR, "tex_wall_dark_imperial_stone_normal.png")).convert("RGB"), dtype=np.uint8)
    m_gold = _load_master_rgb("tex_trim_antique_gold_filigree.png")
    m_gold_n = np.asarray(Image.open(os.path.join(MASTER_TEX_DIR, "tex_trim_antique_gold_filigree_normal.png")).convert("RGB"), dtype=np.uint8)
    m_glass = _load_master_rgb("tex_dome_cosmic_stained_glass.png")
    m_glass_n = np.asarray(Image.open(os.path.join(MASTER_TEX_DIR, "tex_dome_cosmic_stained_glass_normal.png")).convert("RGB"), dtype=np.uint8)
    m_glass_e = _load_master_rgb("tex_dome_cosmic_stained_glass_emissive.png")
    m_cyan = _load_master_rgb("tex_energy_crystal_cyan_veins.png")
    m_cyan_n = np.asarray(Image.open(os.path.join(MASTER_TEX_DIR, "tex_energy_crystal_cyan_veins_normal.png")).convert("RGB"), dtype=np.uint8)
    m_cyan_e = _load_master_rgb("tex_energy_crystal_cyan_veins_emissive.png")
    m_metal = _load_master_rgb("tex_floor_dock_heavy_metal.png")
    m_metal_n = np.asarray(Image.open(os.path.join(MASTER_TEX_DIR, "tex_floor_dock_heavy_metal_normal.png")).convert("RGB"), dtype=np.uint8)

    fbm1 = _tileable_fbm(N, (4, 8, 16, 32, 64), seed=101)
    fbm2 = _tileable_fbm(N, (6, 12, 24, 48), seed=202)

    # 1. hero_obsidian_masonry — richer blue-obsidian value lift preserving master gold inlays
    albedo = np.clip(m_stone * 1.24 + np.array([0.042, 0.056, 0.082], dtype=np.float32), 0.0, 1.0)
    albedo = np.clip(albedo * (0.90 + 0.20 * fbm1[..., None]), 0.0, 1.0)
    n_h = _height_to_normal(fbm2 * 0.20, strength=4.0)
    _save_set("hero_obsidian_masonry", albedo, _blend_normals(m_stone_n, n_h, 0.25))

    # 2. hero_obsidian_armor — sleek beveled armored plates with rivets & subtle gold bevels
    rows, cols = 4, 4
    gy = (v * rows) % 1.0
    gx = ((u * cols) + 0.5 * ((np.floor(v * rows)) % 2)) % 1.0
    edge_x = np.minimum(gx, 1.0 - gx)
    edge_y = np.minimum(gy, 1.0 - gy)
    seam = np.minimum(edge_x, edge_y)
    plate_h = np.clip((seam - 0.018) / 0.035, 0.0, 1.0)
    bevel_edge = ((seam >= 0.018) & (seam < 0.036)).astype(np.float32)
    # Corner rivets
    rx = np.minimum(np.abs(gx - 0.08), np.abs(gx - 0.92))
    ry = np.minimum(np.abs(gy - 0.10), np.abs(gy - 0.90))
    rivet = np.clip(1.0 - np.sqrt(rx * rx + ry * ry) / 0.022, 0.0, 1.0)
    # Subtle per-plate value shift
    pid = (np.floor(v * rows) * 7.0 + np.floor(u * cols) * 13.0) % 11.0 / 11.0
    brush = gaussian_filter(_tileable_fbm(N, (16, 32, 64), seed=303), sigma=(0.7, 5.0), mode="wrap")
    base_col = np.array([0.19, 0.22, 0.29], dtype=np.float32)
    armor = base_col[None, None, :] * (0.85 + 0.32 * pid[..., None]) * (0.88 + 0.24 * brush[..., None])
    armor = armor * 0.52 + m_metal * 0.48
    armor = armor * (0.58 + 0.42 * plate_h[..., None])
    armor = armor * (1.0 - bevel_edge[..., None] * 0.22) + np.array([0.55, 0.44, 0.22]) * (bevel_edge[..., None] * 0.22)
    armor = np.clip(armor + np.array([0.36, 0.29, 0.16]) * (rivet[..., None] * 0.65), 0.0, 1.0)
    h_armor = plate_h * 0.75 + rivet * 0.35 + brush * 0.08
    n_armor = _blend_normals(m_metal_n, _height_to_normal(h_armor, strength=7.5), 0.72)
    _save_set("hero_obsidian_armor", armor, n_armor)

    # 3. hero_antique_gold — luminous imperial brushed gold with crisp gothic filigree
    gold = m_gold * np.array([1.14, 1.08, 0.92], dtype=np.float32) + np.array([0.06, 0.04, 0.00])
    # Add fine horizontal brushing
    g_brush = gaussian_filter(fbm2, sigma=(0.8, 7.0), mode="wrap")
    gold = np.clip(gold * (0.90 + 0.20 * g_brush[..., None]), 0.0, 1.0)
    _save_set("hero_antique_gold", gold, _blend_normals(m_gold_n, _height_to_normal(g_brush * 0.25, 2.5), 0.2))

    # 4. hero_forged_brass — crisp brushed & riveted copper-brass with isotropic rivets + metal micro-detail
    b_rows, b_cols = 4, 2
    bgy = (v * b_rows) % 1.0
    bgx = (u * b_cols + 0.5 * (np.floor(v * b_rows) % 2)) % 1.0
    b_seam = np.minimum(np.minimum(bgx, 1.0 - bgx) * (1.0 / b_cols), np.minimum(bgy, 1.0 - bgy) * (1.0 / b_rows))
    b_plate = np.clip((b_seam - 0.003) / 0.008, 0.0, 1.0)
    # Isotropic circular rivets in UV space along horizontal seams
    riv_u = (((bgx * 8.0) % 1.0) - 0.5) / (b_cols * 8.0)
    riv_v = (np.minimum(bgy, 1.0 - bgy) - 0.075) / b_rows
    riv_row = np.clip(1.0 - np.sqrt(riv_u * riv_u + riv_v * riv_v) / 0.0065, 0.0, 1.0)
    metal_luma = np.mean(m_metal, axis=-1, keepdims=True)
    metal_detail = np.clip(metal_luma / max(float(np.mean(metal_luma)), 0.1), 0.72, 1.28)
    hammer = _tileable_fbm(N, (16, 32, 64), seed=404)
    brass_base = np.array([0.78, 0.54, 0.26], dtype=np.float32)
    brass = brass_base[None, None, :] * metal_detail * (0.86 + 0.22 * hammer[..., None]) * (0.90 + 0.16 * g_brush[..., None])
    brass = brass * (0.52 + 0.48 * b_plate[..., None])
    patina = (1.0 - b_plate)[..., None] * np.array([0.08, 0.14, 0.12], dtype=np.float32)
    brass = np.clip(brass + patina + np.array([0.26, 0.19, 0.09]) * riv_row[..., None], 0.0, 1.0)
    h_brass = b_plate * 0.65 + riv_row * 0.48 + hammer * 0.12
    _save_set("hero_forged_brass", brass, _blend_normals(m_metal_n, _height_to_normal(h_brass, strength=7.5), 0.62))

    # 5. hero_roof_slate_bronze — scalloped overlapping imperial roof shingles with subtle stone grain
    sh_r, sh_c = 12, 8
    sy = (v * sh_r) % 1.0
    row_i = np.floor(v * sh_r)
    sx = (u * sh_c + 0.5 * (row_i % 2)) % 1.0
    scallop = 0.22 * np.cos((sx - 0.5) * math.pi)
    sh_h = np.clip(sy + scallop * 0.55, 0.0, 1.0)
    overlap_line = (sh_h > 0.88).astype(np.float32)
    ridge_line = np.clip(1.0 - np.abs(sx - 0.5) / 0.06, 0.0, 1.0)
    sh_id = ((row_i * 5.0 + np.floor(u * sh_c + 0.5 * (row_i % 2)) * 11.0) % 9.0) / 9.0
    stone_grain = np.clip(np.mean(m_stone, axis=-1, keepdims=True) / max(float(np.mean(m_stone)), 0.1), 0.78, 1.24)
    slate_col = np.array([0.19, 0.26, 0.33], dtype=np.float32)
    bronze_edge = np.array([0.62, 0.48, 0.26], dtype=np.float32)
    roof = slate_col[None, None, :] * stone_grain * (0.78 + 0.40 * sh_id[..., None]) * (0.72 + 0.32 * (1.0 - sh_h[..., None]))
    roof = roof * (1.0 - overlap_line[..., None] * 0.62) + bronze_edge * (overlap_line[..., None] * 0.62)
    roof = np.clip(roof + np.array([0.08, 0.07, 0.04]) * ridge_line[..., None], 0.0, 1.0)
    h_roof = (1.0 - sh_h) * 0.72 + overlap_line * 0.30 + ridge_line * 0.14 + fbm2 * 0.08
    _save_set("hero_roof_slate_bronze", roof, _blend_normals(m_stone_n, _height_to_normal(h_roof, strength=7.5), 0.72))

    # 6. hero_stained_glass_cosmic — vibrant violet-cyan gothic cathedral stained glass
    cg = np.clip(m_glass * 1.18 + np.array([0.04, 0.05, 0.12]), 0.0, 1.0)
    ce = np.clip(m_glass_e * 1.45 + cg * 0.42, 0.0, 1.0)
    mullion_mask = np.clip((cg[..., 0] - cg[..., 2] * 0.85) * 4.0, 0.0, 1.0)
    ce *= (1.0 - mullion_mask[..., None] * 0.92)
    _save_set("hero_stained_glass_cosmic", cg, m_glass_n, ce)

    # 7. hero_stained_glass_amber — warm leaded diamond amber-honey tavern/forge glass
    d1 = np.abs(((u * 8.0 + v * 8.0) % 1.0) - 0.5)
    d2 = np.abs(((u * 8.0 - v * 8.0) % 1.0) - 0.5)
    lead = ((d1 < 0.055) | (d2 < 0.055)).astype(np.float32)
    bar_v = (np.abs((u * 4.0) % 1.0 - 0.5) < 0.032).astype(np.float32)
    bar_h = (np.abs((v * 2.0) % 1.0 - 0.5) < 0.038).astype(np.float32)
    frame = np.clip(lead + bar_v + bar_h, 0.0, 1.0)
    pane_glow = 0.72 + 0.28 * fbm1
    warm_glass = np.stack([
        0.96 * pane_glow + 0.08 * fbm2,
        0.64 * pane_glow + 0.14 * fbm2,
        0.20 * pane_glow + 0.05 * fbm1,
    ], axis=-1)
    amber_albedo = warm_glass * (1.0 - frame[..., None]) + np.array([0.38, 0.28, 0.14]) * frame[..., None]
    amber_em = np.clip(warm_glass * (1.0 - frame[..., None]) * 1.15, 0.0, 1.0)
    _save_set("hero_stained_glass_amber", np.clip(amber_albedo, 0.0, 1.0), _height_to_normal(frame * 0.8 + fbm2 * 0.08, 6.5), amber_em)

    # 8. hero_aether_crystal_cyan — bright glowing faceted cyan aether crystal & conduits
    ca = np.clip(m_cyan * 1.12 + np.array([0.02, 0.10, 0.14]), 0.0, 1.0)
    ce2 = np.clip(m_cyan_e * 1.35 + ca * 0.40, 0.0, 1.0)
    _save_set("hero_aether_crystal_cyan", ca, m_cyan_n, ce2)

    # 9. hero_alembic_emerald — faceted cyan-emerald crystal energy (from master crystal) + diamond rune band
    crystal_em = np.stack([
        m_cyan[..., 0] * 0.35 + 0.04,
        np.clip(m_cyan[..., 1] * 1.08 + m_cyan[..., 2] * 0.22, 0.0, 1.0),
        np.clip(m_cyan[..., 2] * 0.74 + m_cyan[..., 1] * 0.18, 0.0, 1.0),
    ], axis=-1)
    # Crisp double gold trim & diamond rune glyphs across mid-band
    band_edge = ((np.abs(np.abs(v - 0.5) - 0.095) < 0.012) | (np.abs(np.abs(v - 0.5) - 0.068) < 0.005)).astype(np.float32)
    cell_u = ((u * 12.0) % 1.0) - 0.5
    cell_v = (v - 0.5) * 12.0
    diamond_outer = (np.abs(np.abs(cell_u) + np.abs(cell_v) - 0.34) < 0.075).astype(np.float32)
    diamond_core = ((np.abs(cell_u) + np.abs(cell_v)) < 0.13).astype(np.float32)
    rune_mask = np.clip(band_edge + diamond_outer + diamond_core, 0.0, 1.0)
    al_col = crystal_em * (1.0 - rune_mask[..., None]) + np.array([0.90, 0.72, 0.32]) * rune_mask[..., None]
    al_em = np.clip(crystal_em * (1.0 - band_edge[..., None] * 0.85) + np.array([0.22, 1.0, 0.72]) * (diamond_core[..., None] * 0.55), 0.0, 1.0)
    _save_set("hero_alembic_emerald", np.clip(al_col, 0.0, 1.0), _blend_normals(m_cyan_n, _height_to_normal(rune_mask * 0.75, 5.5), 0.55), al_em)

    # 10. hero_imperial_banner_crimson — rich brocade crimson banner with sharp 8-pt Aurea-Nexo compass star
    weave = (np.sin(u * 220 * math.pi) * np.sin(v * 220 * math.pi)) * 0.5 + 0.5
    crimson = np.array([0.54, 0.075, 0.125], dtype=np.float32)[None, None, :] * (0.82 + 0.28 * fbm1[..., None]) * (0.90 + 0.18 * weave[..., None])
    border_x = ((u < 0.09) | (u > 0.91) | (np.abs(u - 0.125) < 0.010) | (np.abs(u - 0.875) < 0.010)).astype(np.float32)
    border_y = ((v < 0.055) | (v > 0.92)).astype(np.float32)
    # Sharp 8-point compass star (4 cardinal long rays + 4 diagonal shorter rays)
    dx = (u - 0.5) * 2.4
    dy = (v - 0.45) * 2.4
    rad = np.sqrt(dx * dx + dy * dy)
    ang = np.arctan2(dy, dx)
    ray_card = np.abs(np.cos(ang * 2.0)) ** 10 * 0.68
    ray_diag = np.abs(np.sin(ang * 2.0)) ** 10 * 0.48
    star = (rad < np.maximum(ray_card, ray_diag) + 0.08).astype(np.float32)
    gem_cutout = ((np.abs(dx) + np.abs(dy)) < 0.11).astype(np.float32)
    star_ring = ((np.abs(rad - 0.54) < 0.028) | (np.abs(rad - 0.62) < 0.010)).astype(np.float32)
    gold_emb = np.clip((border_x + border_y + star + star_ring) * (1.0 - gem_cutout), 0.0, 1.0)
    b_col = crimson * (1.0 - gold_emb[..., None]) + np.array([0.86, 0.66, 0.28]) * gold_emb[..., None]
    b_col = b_col * (1.0 - gem_cutout[..., None] * 0.8) + np.array([0.16, 0.78, 0.92]) * (gem_cutout[..., None] * 0.8)
    _save_set("hero_imperial_banner_crimson", np.clip(b_col, 0.0, 1.0), _height_to_normal(gold_emb * 0.70 + weave * 0.12, 4.5))

    # 11. hero_holo_ticker_cyan — luminous midnight glass with crisp cyan/gold telemetry ticker & glyphs
    bg_t = np.array([0.04, 0.14, 0.22], dtype=np.float32)[None, None, :] * np.ones((N, N, 1), dtype=np.float32)
    grid_h = (np.abs((v * 16.0) % 1.0) < 0.045).astype(np.float32)
    grid_v = (np.abs((u * 16.0) % 1.0) < 0.045).astype(np.float32)
    grid = np.clip(grid_h + grid_v, 0.0, 1.0) * 0.55
    # Crisp horizontal ticker bars & segmented data blocks
    row_idx = np.floor(v * 12.0)
    bar_band = ((np.abs((v * 12.0) % 1.0 - 0.5) < 0.18)).astype(np.float32)
    block_hash = np.sin(np.floor(u * 28.0) * 12.9898 + row_idx * 78.233) * 43758.5453
    block_on = ((block_hash - np.floor(block_hash)) > 0.36).astype(np.float32)
    seg_gap = (np.abs((u * 28.0) % 1.0 - 0.5) < 0.36).astype(np.float32)
    data_cyan = bar_band * block_on * seg_gap
    gold_accent = (((row_idx % 4 == 0) & (bar_band > 0.5) & (block_on > 0.5) & (seg_gap > 0.5))).astype(np.float32)
    # Sine waveform overlay
    wave_y = 0.5 + 0.18 * np.sin(u * 6.0 * math.pi)
    wave_line = np.clip(1.0 - np.abs(v - wave_y) / 0.014, 0.0, 1.0)
    ticker_em = (
        grid[..., None] * np.array([0.08, 0.45, 0.58])
        + data_cyan[..., None] * (1.0 - gold_accent[..., None]) * np.array([0.18, 0.90, 1.00])
        + gold_accent[..., None] * np.array([0.96, 0.74, 0.28])
        + wave_line[..., None] * np.array([0.45, 1.0, 1.0])
    )
    ticker_al = np.clip(bg_t + ticker_em * 0.92, 0.0, 1.0)
    _save_set("hero_holo_ticker_cyan", ticker_al, _height_to_normal(data_cyan * 0.4 + grid * 0.2, 3.0), np.clip(ticker_em, 0.0, 1.0))

    # 12. hero_dark_timber_walnut — rich dark imperial walnut decking with brass pegs
    planks = 8
    py = (v * planks) % 1.0
    p_row = np.floor(v * planks)
    px = (u * 2.0 + 0.5 * (p_row % 2)) % 1.0
    p_seam = ((py < 0.035) | (px < 0.012)).astype(np.float32)
    grain = _tileable_fbm(N, (8, 16, 32, 64), seed=505)
    grain_str = np.sin((v * 38.0 + grain * 1.4) * math.pi * 2.0) * 0.5 + 0.5
    p_id = ((p_row * 7.0) % 5.0) / 5.0
    wood = np.array([0.29, 0.17, 0.10], dtype=np.float32)[None, None, :] * (0.78 + 0.36 * p_id[..., None]) * (0.75 + 0.38 * grain_str[..., None])
    wood *= (1.0 - p_seam[..., None] * 0.65)
    peg = np.clip(1.0 - np.sqrt((np.abs(px - 0.06)) ** 2 + (np.minimum(np.abs(py - 0.22), np.abs(py - 0.78))) ** 2) / 0.018, 0.0, 1.0)
    wood = np.clip(wood + np.array([0.55, 0.42, 0.18]) * peg[..., None], 0.0, 1.0)
    _save_set("hero_dark_timber_walnut", wood, _height_to_normal((1.0 - p_seam) * 0.6 + grain_str * 0.12 + peg * 0.25, 5.5))

    print("[TEX] All 12 HeroArch 1024x1024 PBR texture sets generated + .png.meta written.")


# ---------------------------------------------------------------------------
# Blender Material Builder
# ---------------------------------------------------------------------------
def build_blender_material(mat_key, asset_name, slot_idx):
    spec = MATERIAL_DEFS[mat_key]
    mat_name = f"MAT_{asset_name}_{slot_idx:02d}"
    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (550, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (180, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_key = spec["key"]
    albedo_p = os.path.join(HERO_TEX_DIR, f"{tex_key}_albedo.png")
    normal_p = os.path.join(HERO_TEX_DIR, f"{tex_key}_normal.png")
    em_p = os.path.join(HERO_TEX_DIR, f"{tex_key}_emissive.png")

    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.image = bpy.data.images.load(albedo_p, check_existing=True)
    t_alb.location = (-360, 220)
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.image = bpy.data.images.load(normal_p, check_existing=True)
    t_nrm.image.colorspace_settings.name = "Non-Color"
    t_nrm.location = (-360, -140)
    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    nrm_node.inputs["Strength"].default_value = 0.85
    nrm_node.location = (-80, -140)
    nt.links.new(t_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    bsdf.inputs["Metallic"].default_value = spec["metallic"]
    bsdf.inputs["Roughness"].default_value = max(0.08, 1.0 - spec["smoothness"])

    if spec["emissive"] and os.path.isfile(em_p):
        t_em = nt.nodes.new("ShaderNodeTexImage")
        t_em.image = bpy.data.images.load(em_p, check_existing=True)
        t_em.location = (-360, -440)
        nt.links.new(t_em.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = spec["emStrength"] * 1.15

    # Build exact manifest entry matching aurea_nexo_assets_materials.json schema
    manifest = {
        "materialName": mat_name,
        "originalName": mat_key,
        "albedo": HERO_TEX_RES_PREFIX + f"{tex_key}_albedo",
        "normal": HERO_TEX_RES_PREFIX + f"{tex_key}_normal",
        "emissive": (HERO_TEX_RES_PREFIX + f"{tex_key}_emissive") if spec["emissive"] else "",
        "baseColor": spec["baseColor"],
        "metallic": round(spec["metallic"], 3),
        "smoothness": round(spec["smoothness"], 3),
        "emissionColor": spec["emColor"] if spec["emissive"] else [1.0, 1.0, 1.0],
        "emissionStrength": round(spec["emStrength"], 3) if spec["emissive"] else 0.0,
        "assetName": asset_name,
    }
    return mat, manifest


# ---------------------------------------------------------------------------
# Clean Hard-Surface BMesh Architectural Kit
# ---------------------------------------------------------------------------
class ArchBuilder:
    """Accumulates clean beveled hard-surface architectural geometry into one mesh with clean materials & UVs."""

    def __init__(self, asset_name, uv_meters=4.5):
        self.asset_name = asset_name
        self.default_uv_meters = uv_meters
        self.bm = bmesh.new()
        self.uv_layer = self.bm.loops.layers.uv.new("UVMap")
        self.mat_keys = []
        self.mat_index = {}

    def mat(self, key):
        if key not in self.mat_index:
            self.mat_index[key] = len(self.mat_keys)
            self.mat_keys.append(key)
        return self.mat_index[key]

    def _assign_box_uv(self, faces, scale_m=None, uv_offset=(0.0, 0.0)):
        sm = scale_m or self.default_uv_meters
        inv = 1.0 / max(sm, 0.05)
        ox, oy = uv_offset
        for f in faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for lp in f.loops:
                co = lp.vert.co
                if az >= ax and az >= ay:
                    u, v = co.x * inv + ox, co.y * inv + oy
                elif ax >= ay:
                    u, v = co.y * inv + ox, co.z * inv + oy
                else:
                    u, v = co.x * inv + ox, co.z * inv + oy
                lp[self.uv_layer].uv = (u, v)

    def _finalize_faces(self, verts, mat_key, smooth=False, uv_scale=None, uv_mode="box"):
        vset = set(verts)
        faces = [f for f in self.bm.faces if all(v in vset for v in f.verts)]
        if not faces:
            return faces
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        mi = self.mat(mat_key)
        for f in faces:
            f.material_index = mi
            f.smooth = smooth
        if uv_mode == "box":
            self._assign_box_uv(faces, scale_m=uv_scale)
        return faces

    def add_box(self, center, size, mat_key, rot_euler=(0, 0, 0), bevel=0.0, bevel_seg=1, uv_scale=None):
        mat_xform = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mat_xform)
        verts = res["verts"]
        if bevel > 1e-4:
            edges = list({e for v in verts for e in v.link_edges})
            b_res = bmesh.ops.bevel(
                self.bm, geom=edges, offset=bevel, segments=bevel_seg,
                affect="EDGES", clamp_overlap=True,
            )
            verts = list({v for g in b_res["verts"] for v in [g]} | set(verts))
            # Filter dead verts
            verts = [v for v in verts if v.is_valid]
        return self._finalize_faces(verts, mat_key, smooth=False, uv_scale=uv_scale)

    def add_frustum(self, center_base, r_bot, r_top, height, segs, mat_key, rot_z=0.0, smooth_sides=True, cap=True, uv_scale=None, bevel_caps=0.0, scale_xy=(1.0, 1.0)):
        cx, cy, cz = center_base
        sx, sy = scale_xy
        bot_v = []
        top_v = []
        for i in range(segs):
            a = rot_z + (2.0 * math.pi * i) / segs
            ca, sa = math.cos(a), math.sin(a)
            bot_v.append(self.bm.verts.new((cx + ca * r_bot * sx, cy + sa * r_bot * sy, cz)))
            top_v.append(self.bm.verts.new((cx + ca * r_top * sx, cy + sa * r_top * sy, cz + height)))
        side_faces = []
        for i in range(segs):
            ni = (i + 1) % segs
            f = self.bm.faces.new((bot_v[i], bot_v[ni], top_v[ni], top_v[i]))
            side_faces.append(f)
        cap_faces = []
        if cap:
            if r_bot > 1e-4:
                cap_faces.append(self.bm.faces.new(list(reversed(bot_v))))
            if r_top > 1e-4:
                cap_faces.append(self.bm.faces.new(top_v))
        all_faces = side_faces + cap_faces
        bmesh.ops.recalc_face_normals(self.bm, faces=all_faces)
        mi = self.mat(mat_key)
        for f in side_faces:
            f.material_index = mi
            f.smooth = smooth_sides
        for f in cap_faces:
            f.material_index = mi
            f.smooth = False
        # Clean cylindrical UV on sides, planar on caps
        sm = uv_scale or self.default_uv_meters
        circ = max(2.0 * math.pi * max(r_bot, r_top, 0.2), 0.4)
        u_rep = max(1, round(circ / sm))
        for i, f in enumerate(side_faces):
            u0 = (i / segs) * u_rep
            u1 = ((i + 1) / segs) * u_rep
            v1 = height / sm
            for lp in f.loops:
                vi = lp.vert
                is_top = vi in top_v
                is_next = (vi == bot_v[(i + 1) % segs]) or (vi == top_v[(i + 1) % segs])
                lp[self.uv_layer].uv = (u1 if is_next else u0, v1 if is_top else 0.0)
        self._assign_box_uv(cap_faces, scale_m=sm)
        if bevel_caps > 1e-4 and cap_faces:
            cap_edges = list({e for f in cap_faces for e in f.edges})
            b_res = bmesh.ops.bevel(self.bm, geom=cap_edges, offset=bevel_caps, segments=1, affect="EDGES", clamp_overlap=True)
            for f in b_res["faces"]:
                f.material_index = mi
                f.smooth = False
            self._assign_box_uv(b_res["faces"], scale_m=sm)
        return all_faces

    def add_lathe(self, center, profile_rz, segs, mat_key, smooth=True, rot_z=0.0, uv_scale=None, cap_ends=True):
        """profile_rz: list of (radius, z_local). Clean closed solid of revolution."""
        cx, cy, cz = center
        rings = []
        pole_bot = None
        pole_top = None
        for idx, (r, z) in enumerate(profile_rz):
            if r < 1e-4:
                v = self.bm.verts.new((cx, cy, cz + z))
                if idx == 0:
                    pole_bot = v
                else:
                    pole_top = v
                rings.append([v])
            else:
                ring = []
                for i in range(segs):
                    a = rot_z + (2.0 * math.pi * i) / segs
                    ring.append(self.bm.verts.new((cx + math.cos(a) * r, cy + math.sin(a) * r, cz + z)))
                rings.append(ring)
        faces = []
        for k in range(len(rings) - 1):
            r0, r1 = rings[k], rings[k + 1]
            if len(r0) == 1 and len(r1) > 1:
                for i in range(segs):
                    ni = (i + 1) % segs
                    faces.append(self.bm.faces.new((r0[0], r1[ni], r1[i])))
            elif len(r1) == 1 and len(r0) > 1:
                for i in range(segs):
                    ni = (i + 1) % segs
                    faces.append(self.bm.faces.new((r0[i], r0[ni], r1[0])))
            elif len(r0) > 1 and len(r1) > 1:
                for i in range(segs):
                    ni = (i + 1) % segs
                    faces.append(self.bm.faces.new((r0[i], r0[ni], r1[ni], r1[i])))
        if cap_ends:
            if len(rings[0]) > 1:
                faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            if len(rings[-1]) > 1:
                faces.append(self.bm.faces.new(rings[-1]))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        mi = self.mat(mat_key)
        for f in faces:
            f.material_index = mi
            f.smooth = smooth and len(f.verts) >= 3 and (f.normal.z > -0.95 or len(rings[0]) == 1)
        self._assign_box_uv(faces, scale_m=uv_scale)
        return faces

    def add_torus_ring(self, center, major_r, minor_r, maj_segs, min_segs, mat_key, rot_euler=(0, 0, 0), smooth=True, uv_scale=2.0):
        xform = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        rings = []
        for i in range(maj_segs):
            th = (2.0 * math.pi * i) / maj_segs
            ct, st = math.cos(th), math.sin(th)
            ring = []
            for j in range(min_segs):
                ph = (2.0 * math.pi * j) / min_segs
                cp, sp = math.cos(ph), math.sin(ph)
                p = Vector(((major_r + minor_r * cp) * ct, (major_r + minor_r * cp) * st, minor_r * sp))
                ring.append(self.bm.verts.new(xform @ p))
            rings.append(ring)
        faces = []
        for i in range(maj_segs):
            ni = (i + 1) % maj_segs
            for j in range(min_segs):
                nj = (j + 1) % min_segs
                faces.append(self.bm.faces.new((rings[i][j], rings[ni][j], rings[ni][nj], rings[i][nj])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        mi = self.mat(mat_key)
        for f in faces:
            f.material_index = mi
            f.smooth = smooth
        self._assign_box_uv(faces, scale_m=uv_scale)
        return faces

    def add_swept_tube(self, points, radii, segs, mat_key, smooth=True, cap=True, uv_scale=2.2):
        """Sweeps a clean circular profile along 3D polyline `points`."""
        rings = []
        for k, pt in enumerate(points):
            p = Vector(pt)
            if k == 0:
                t = (Vector(points[1]) - p).normalized()
            elif k == len(points) - 1:
                t = (p - Vector(points[k - 1])).normalized()
            else:
                t = (Vector(points[k + 1]) - Vector(points[k - 1])).normalized()
            up = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
            b1 = t.cross(up).normalized()
            b2 = t.cross(b1).normalized()
            r = radii[k] if isinstance(radii, (list, tuple)) else radii
            ring = []
            for i in range(segs):
                a = (2.0 * math.pi * i) / segs
                ring.append(self.bm.verts.new(p + (b1 * math.cos(a) + b2 * math.sin(a)) * r))
            rings.append(ring)
        faces = []
        for k in range(len(rings) - 1):
            for i in range(segs):
                ni = (i + 1) % segs
                faces.append(self.bm.faces.new((rings[k][i], rings[k][ni], rings[k + 1][ni], rings[k + 1][i])))
        if cap:
            faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            faces.append(self.bm.faces.new(rings[-1]))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        mi = self.mat(mat_key)
        for f in faces:
            f.material_index = mi
            f.smooth = smooth
        self._assign_box_uv(faces, scale_m=uv_scale)
        return faces

    def add_extruded_poly_local(self, pts_xz, thickness_y, transform, mat_key, smooth=False, uv_scale=None, bevel=0.0):
        """Extrudes a 2D polygon in local (X, Z) plane along Y from -t/2 to +t/2, then places with `transform`."""
        half_y = thickness_y * 0.5
        v_front = [self.bm.verts.new(transform @ Vector((px, -half_y, pz))) for (px, pz) in pts_xz]
        v_back = [self.bm.verts.new(transform @ Vector((px, half_y, pz))) for (px, pz) in pts_xz]
        faces = [
            self.bm.faces.new(v_front),
            self.bm.faces.new(list(reversed(v_back))),
        ]
        n = len(pts_xz)
        for i in range(n):
            ni = (i + 1) % n
            faces.append(self.bm.faces.new((v_front[ni], v_front[i], v_back[i], v_back[ni])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        if bevel > 1e-4:
            all_verts = set(v_front + v_back)
            edges = list({e for f in faces for e in f.edges})
            b_res = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
            all_verts |= set(b_res["verts"])
            faces = [f for f in self.bm.faces if all(v in all_verts for v in f.verts)]
        mi = self.mat(mat_key)
        for f in faces:
            f.material_index = mi
            f.smooth = smooth
        self._assign_box_uv(faces, scale_m=uv_scale)
        return faces

    def add_corinthian_column(self, x, y, z0, height, r, mat_shaft="obsidian_masonry", mat_trim="antique_gold", segs=12):
        # Attic plinth + molded base + fluted shaft + neck collar + flared capital + abacus
        base_h = min(0.55, height * 0.10)
        cap_h = min(0.75, height * 0.13)
        self.add_box((x, y, z0 + base_h * 0.25), (r * 2.55, r * 2.55, base_h * 0.5), mat_trim, bevel=r * 0.08)
        self.add_frustum((x, y, z0 + base_h * 0.5), r * 1.24, r * 1.02, base_h * 0.5, segs, mat_trim, smooth_sides=True)
        self.add_frustum((x, y, z0 + base_h), r * 0.98, r * 0.88, height - base_h - cap_h, segs, mat_shaft, smooth_sides=True)
        self.add_frustum((x, y, z0 + height - cap_h - 0.12), r * 1.06, r * 1.06, 0.12, segs, mat_trim, smooth_sides=True)
        self.add_frustum((x, y, z0 + height - cap_h), r * 0.90, r * 1.38, cap_h * 0.68, segs, mat_trim, smooth_sides=True)
        self.add_box((x, y, z0 + height - cap_h * 0.16), (r * 2.8, r * 2.8, cap_h * 0.32), mat_trim, bevel=r * 0.07)

    def add_arched_window(self, transform, width, height, depth, mat_glass="stained_glass_cosmic", mat_frame="antique_gold", arch_segs=8, mullions=True):
        """Recessed pointed gothic stained-glass window facing local -Y of `transform`."""
        hw = width * 0.5
        spring_z = height * 0.60
        # Build pointed arch outline points in local XZ
        pts = [(-hw, 0.0), (hw, 0.0), (hw, spring_z)]
        for i in range(1, arch_segs):
            t = i / arch_segs
            ang = math.pi * 0.5 * t
            # Pointed gothic blend
            x = hw * (1.0 - t) ** 1.05 * math.cos(ang * 0.35)
            z = spring_z + (height - spring_z) * math.sin(ang)
            pts.append((x, z))
        pts.append((0.0, height))
        for i in range(arch_segs - 1, 0, -1):
            t = i / arch_segs
            ang = math.pi * 0.5 * t
            x = -hw * (1.0 - t) ** 1.05 * math.cos(ang * 0.35)
            z = spring_z + (height - spring_z) * math.sin(ang)
            pts.append((x, z))
        pts.append((-hw, spring_z))

        # Glass inset cleanly visible just proud of wall face inside deep gothic frame
        g_pts = [(px * 0.88, max(0.08, pz * 0.94)) for (px, pz) in pts]
        g_xf = transform @ Matrix.Translation((0.0, -depth * 0.10, 0.0))
        self.add_extruded_poly_local(g_pts, depth * 0.28, g_xf, mat_glass, smooth=False, uv_scale=min(width * 1.4, 3.2))

        # Left/Right jamb frames & sill
        jw = max(0.18, width * 0.12)
        for sx in (-1, 1):
            xf = transform @ Matrix.Translation((sx * (hw + jw * 0.32), -depth * 0.22, spring_z * 0.5))
            self.add_extruded_poly_local(
                [(-jw * 0.55, -spring_z * 0.5), (jw * 0.55, -spring_z * 0.5), (jw * 0.55, spring_z * 0.5), (-jw * 0.55, spring_z * 0.5)],
                depth * 1.05, xf, mat_frame, smooth=False, uv_scale=2.2,
            )
        # Sill
        sill_xf = transform @ Matrix.Translation((0.0, -depth * 0.30, 0.0))
        self.add_extruded_poly_local(
            [(-hw - jw * 1.2, -0.16), (hw + jw * 1.2, -0.16), (hw + jw * 1.2, 0.14), (-hw - jw * 1.2, 0.14)],
            depth * 1.25, sill_xf, mat_frame, smooth=False, uv_scale=2.2,
        )
        # Pointed archivolt ribs following upper half
        upper = pts[2:]
        for i in range(len(upper) - 1):
            p0 = transform @ Vector((upper[i][0], -depth * 0.36, upper[i][1]))
            p1 = transform @ Vector((upper[i + 1][0], -depth * 0.36, upper[i + 1][1]))
            self.add_swept_tube([p0, p1], jw * 0.56, 6, mat_frame, smooth=False, cap=True)
        # Vertical mullion & transom
        if mullions and width >= 1.2:
            m_xf = transform @ Matrix.Translation((0.0, -depth * 0.24, height * 0.45))
            self.add_extruded_poly_local(
                [(-jw * 0.24, -height * 0.44), (jw * 0.24, -height * 0.44), (jw * 0.24, height * 0.44), (-jw * 0.24, height * 0.44)],
                depth * 0.30, m_xf, mat_frame, smooth=False, uv_scale=2.0,
            )
            t_xf = transform @ Matrix.Translation((0.0, -depth * 0.24, spring_z * 0.58))
            self.add_extruded_poly_local(
                [(-hw * 0.90, -jw * 0.20), (hw * 0.90, -jw * 0.20), (hw * 0.90, jw * 0.20), (-hw * 0.90, jw * 0.20)],
                depth * 0.30, t_xf, mat_frame, smooth=False, uv_scale=2.0,
            )

    def add_staircase(self, x, y_front, y_back, z_bot, z_top, width, steps, mat_step="obsidian_masonry", mat_rail="antique_gold", rail=True):
        """Staircase ascending from y_front (z_bot) toward y_back (z_top)."""
        dy = (y_back - y_front) / steps
        dz = (z_top - z_bot) / steps
        for i in range(steps):
            yc = y_front + dy * (i + 0.5)
            # Solid step running down to z_bot so no underside gap exists!
            h_cur = dz * (i + 1)
            self.add_box((x, yc, z_bot + h_cur * 0.5), (width, abs(dy) * 1.06, h_cur), mat_step, uv_scale=3.8)
            # Crisp gold nosing lip
            self.add_box((x, y_front + dy * i + dy * 0.06, z_bot + h_cur - 0.04), (width + 0.06, 0.12, 0.09), mat_rail, uv_scale=2.0)
        if rail:
            for sx in (-1, 1):
                rx = x + sx * (width * 0.5 + 0.34)
                pts = [
                    (rx, y_front - 0.1, z_bot),
                    (rx, y_back + 0.1, z_bot),
                    (rx, y_back + 0.1, z_top + 0.85),
                    (rx, y_front - 0.1, z_bot + 0.85),
                ]
                xf = Matrix.Translation((rx, 0.0, 0.0)) @ Euler((0, 0, math.pi * 0.5), "XYZ").to_matrix().to_4x4()
                # Build stringer wall cleanly in XZ aligned along Y
                v_l = [self.bm.verts.new((rx - 0.32, py, pz)) for (_, py, pz) in pts]
                v_r = [self.bm.verts.new((rx + 0.32, py, pz)) for (_, py, pz) in pts]
                fs = [self.bm.faces.new(v_l), self.bm.faces.new(list(reversed(v_r)))]
                for i in range(4):
                    ni = (i + 1) % 4
                    fs.append(self.bm.faces.new((v_l[ni], v_l[i], v_r[i], v_r[ni])))
                bmesh.ops.recalc_face_normals(self.bm, faces=fs)
                mi = self.mat(mat_step)
                for f in fs:
                    f.material_index = mi
                    f.smooth = False
                self._assign_box_uv(fs, 3.5)
                # Bottom & top newel piers with glowing cyan crystal caps
                self.add_box((rx, y_front - 0.15, z_bot + 0.72), (0.88, 0.88, 1.44), mat_rail, bevel=0.06)
                self.add_crystal((rx, y_front - 0.15, z_bot + 1.44), 0.28, 0.78, 6, "aether_crystal_cyan")

    def add_crystal(self, base_center, r, height, segs=6, mat_key="aether_crystal_cyan", double_ended=False):
        cx, cy, cz = base_center
        if double_ended:
            prof = [(0.0, 0.0), (r, height * 0.45), (r * 0.92, height * 0.58), (0.0, height)]
        else:
            prof = [(r * 0.72, 0.0), (r, height * 0.32), (r * 0.78, height * 0.70), (0.0, height)]
        return self.add_lathe((cx, cy, cz), prof, segs, mat_key, smooth=False, uv_scale=2.2)

    def add_ribbed_dome(self, center, base_r, height, segs, rib_count, mat_shell="roof_slate_bronze", mat_rib="antique_gold", ogive=True, z_rings=8):
        cx, cy, cz = center
        prof = []
        for i in range(z_rings + 1):
            t = i / z_rings
            ang = t * math.pi * 0.5
            if ogive:
                # Pointed imperial ogive dome profile
                r = base_r * ((1.0 - t) ** 0.72) * math.cos(ang * 0.62)
                if i == z_rings:
                    r = 0.0
                z = height * (math.sin(ang) * 0.92 + 0.08 * t)
            else:
                r = base_r * math.cos(ang)
                if i == z_rings:
                    r = 0.0
                z = height * math.sin(ang)
            prof.append((r, z))
        self.add_lathe((cx, cy, cz), prof, segs, mat_shell, smooth=True, uv_scale=3.8, cap_ends=False)
        # Raised 3D structural gilded ribs
        for k in range(rib_count):
            a = (2.0 * math.pi * k) / rib_count
            ca, sa = math.cos(a), math.sin(a)
            pts = [(cx + ca * (r + base_r * 0.025), cy + sa * (r + base_r * 0.025), cz + z) for (r, z) in prof]
            radii = [max(0.08, base_r * (0.042 - 0.018 * (idx / len(pts)))) for idx in range(len(pts))]
            self.add_swept_tube(pts, radii, 6, mat_rib, smooth=False, cap=True)
        # Equatorial belt ring
        self.add_torus_ring((cx, cy, cz + height * 0.03), base_r * 1.02, max(0.14, base_r * 0.035), max(16, segs), 6, mat_rib, smooth=False)

    def add_banner(self, x, y, z_top, width, height, yaw=0.0, mat_fabric="imperial_banner_crimson", mat_rod="antique_gold"):
        xf = Matrix.Translation((x, y, z_top)) @ Euler((0, 0, yaw), "XYZ").to_matrix().to_4x4()
        # Crossbar rod + finials
        p0 = xf @ Vector((-width * 0.62, 0.0, 0.0))
        p1 = xf @ Vector((width * 0.62, 0.0, 0.0))
        self.add_swept_tube([p0, p1], 0.08, 6, mat_rod, smooth=True)
        # Tapered swallowtail banner cloth (UV mapped 0..1 cleanly to banner brocade!)
        hw = width * 0.5
        pts = [
            (-hw, 0.0), (hw, 0.0), (hw, -height * 0.80),
            (0.0, -height), (-hw, -height * 0.80),
        ]
        v_f = [self.bm.verts.new(xf @ Vector((px, -0.05, pz))) for (px, pz) in pts]
        v_b = [self.bm.verts.new(xf @ Vector((px, 0.05, pz))) for (px, pz) in pts]
        fs = [self.bm.faces.new(v_f), self.bm.faces.new(list(reversed(v_b)))]
        for i in range(len(pts)):
            ni = (i + 1) % len(pts)
            fs.append(self.bm.faces.new((v_f[ni], v_f[i], v_b[i], v_b[ni])))
        bmesh.ops.recalc_face_normals(self.bm, faces=fs)
        mi = self.mat(mat_fabric)
        for f in fs:
            f.material_index = mi
            f.smooth = False
            for lp in f.loops:
                lv = (xf.inverted() @ lp.vert.co)
                lp[self.uv_layer].uv = (lv.x / width + 0.5, 1.0 + lv.z / max(height, 0.1))

    def add_flying_buttress(self, p_outer_base, p_outer_top, p_inner_attach, thickness=0.95, mat_stone="obsidian_masonry", mat_trim="antique_gold"):
        """Builds a crisp outer pier + sweeping curved gold-trimmed flying arch to inner wall."""
        ob = Vector(p_outer_base)
        ot = Vector(p_outer_top)
        ia = Vector(p_inner_attach)
        pier_h = ot.z - ob.z
        self.add_box(((ob.x + ot.x) * 0.5, (ob.y + ot.y) * 0.5, ob.z + pier_h * 0.5), (thickness * 1.45, thickness * 1.45, pier_h), mat_stone, bevel=0.06)
        self.add_frustum((ot.x, ot.y, ot.z), thickness * 0.92, 0.0, thickness * 2.2, 4, mat_trim, rot_z=math.pi * 0.25, smooth_sides=False)
        # Sweeping arch beam
        pts = []
        steps = 6
        for i in range(steps + 1):
            t = i / steps
            p = ot.lerp(ia, t)
            p.z += math.sin(t * math.pi) * 1.85
            pts.append(p)
        self.add_swept_tube(pts, thickness * 0.44, 6, mat_stone, smooth=False)
        pts_cap = [Vector((p.x, p.y, p.z + thickness * 0.38)) for p in pts]
        self.add_swept_tube(pts_cap, thickness * 0.16, 6, mat_trim, smooth=False)

    def add_lantern(self, x, y, z_hang, r=0.28, h=0.68, mat_frame="forged_brass", mat_glow="stained_glass_amber"):
        # Chain / stem
        self.add_frustum((x, y, z_hang - 0.38), 0.035, 0.035, 0.38, 6, mat_frame, smooth_sides=True)
        # Cap
        self.add_frustum((x, y, z_hang - 0.52), r * 1.25, r * 0.25, 0.20, 6, mat_frame, smooth_sides=False)
        # Glowing core
        self.add_frustum((x, y, z_hang - 0.52 - h), r * 0.72, r * 0.85, h, 6, mat_glow, smooth_sides=False)
        # Bottom finial
        self.add_frustum((x, y, z_hang - 0.52 - h - 0.18), 0.0, r * 0.78, 0.18, 6, mat_frame, smooth_sides=False)

    def finalize(self):
        # Clean stray verts, recalc bounds so bottom sits EXACTLY at Z=0.0
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=0.002)
        min_z = min(v.co.z for v in self.bm.verts)
        if abs(min_z) > 1e-4:
            for v in self.bm.verts:
                v.co.z -= min_z

        mesh = bpy.data.meshes.new(self.asset_name)
        self.bm.to_mesh(mesh)
        self.bm.free()

        obj = bpy.data.objects.new(self.asset_name, mesh)
        bpy.context.collection.objects.link(obj)

        manifests = []
        for idx, mk in enumerate(self.mat_keys):
            mat, man = build_blender_material(mk, self.asset_name, idx)
            obj.data.materials.append(mat)
            manifests.append(man)

        # Stats
        tris = sum(max(0, len(p.vertices) - 2) for p in mesh.polygons)
        verts = len(mesh.vertices)
        xs = [v.co.x for v in mesh.vertices]
        ys = [v.co.y for v in mesh.vertices]
        zs = [v.co.z for v in mesh.vertices]
        bounds = {
            "min": [round(min(xs), 2), round(min(ys), 2), round(min(zs), 2)],
            "max": [round(max(xs), 2), round(max(ys), 2), round(max(zs), 2)],
            "size": [round(max(xs) - min(xs), 2), round(max(ys) - min(ys), 2), round(max(zs) - min(zs), 2)],
        }
        return obj, {"verts": verts, "tris": tris, "bounds": bounds, "materials": manifests}


# ---------------------------------------------------------------------------
# 1. building_conclave_citadel_north (33 x 34.5 x 54.0 m) — REBUILD
# ---------------------------------------------------------------------------
def build_conclave_citadel():
    b = ArchBuilder("building_conclave_citadel_north", uv_meters=5.0)

    # Stepped octagonal obsidian podium
    b.add_frustum((0, 1.0, 0.0), 15.6, 15.2, 1.8, 8, "obsidian_masonry", rot_z=math.pi / 8, smooth_sides=False, bevel_caps=0.14)
    b.add_frustum((0, 1.0, 1.8), 14.2, 13.8, 1.6, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False, bevel_caps=0.12)
    b.add_frustum((0, 1.0, 3.35), 14.4, 14.4, 0.30, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)

    # Grand ceremonial staircase on front (-Y) leading cleanly toward Door_Entrance (-19.5m)
    b.add_staircase(0.0, -17.6, -12.6, 0.0, 3.4, 9.6, 10, "obsidian_masonry", "antique_gold", rail=True)

    # Main Lower Sanctuary Hall (octagonal + projecting cruciform bays)
    b.add_frustum((0, 1.0, 3.6), 12.2, 11.8, 10.6, 8, "obsidian_masonry", rot_z=math.pi / 8, smooth_sides=False)
    b.add_frustum((0, 1.0, 14.0), 12.6, 12.3, 0.85, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False, bevel_caps=0.10)
    b.add_frustum((0, 1.0, 14.85), 12.0, 11.6, 0.85, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False)

    # Corner Buttress Piers & Stained Glass Windows around all 8 facets (skipping front portico bay)
    for k in range(8):
        ang = k * (math.pi / 4.0) + math.pi / 8.0
        px = 11.8 * math.cos(ang)
        py = 1.0 + 11.8 * math.sin(ang)
        b.add_box((px, py, 9.0), (1.85, 1.85, 11.2), "obsidian_armor", rot_euler=(0, 0, ang), bevel=0.10)
        b.add_box((px, py, 14.8), (2.25, 2.25, 0.65), "antique_gold", rot_euler=(0, 0, ang), bevel=0.06)
        b.add_frustum((px, py, 15.1), 1.05, 0.0, 2.4, 4, "antique_gold", rot_z=ang + math.pi / 4, smooth_sides=False)

        # Recessed gothic cosmic stained-glass window on facet midpoint (skip -Y front face = k=5)
        f_ang = k * (math.pi / 4.0)
        fx = 11.30 * math.cos(f_ang)
        fy = 1.0 + 11.30 * math.sin(f_ang)
        if not (fy < -8.0 and abs(fx) < 5.0):
            # Face outward along f_ang (window faces local -Y, so rotate by f_ang + pi/2)
            w_xf = Matrix.Translation((fx, fy, 5.2)) @ Euler((0, 0, f_ang + math.pi * 0.5), "XYZ").to_matrix().to_4x4()
            b.add_arched_window(w_xf, 3.6, 7.6, 0.72, "stained_glass_cosmic", "antique_gold", arch_segs=6)

    # Grand Front Corinthian Portico (-Y) with 6 fluted columns + gilded pediment + deep doorway bay
    b.add_box((0.0, -10.8, 8.8), (12.8, 4.6, 10.6), "obsidian_armor", bevel=0.12)
    # Recessed monumental sanctuary portal frame on front face (-Y)
    d_xf = Matrix.Translation((0.0, -13.15, 3.45))
    b.add_arched_window(d_xf, 5.4, 8.6, 1.15, "stained_glass_cosmic", "antique_gold", arch_segs=8, mullions=False)
    # Inner dark threshold niche
    b.add_box((0.0, -12.85, 5.8), (3.8, 0.9, 5.0), "obsidian_masonry", bevel=0.06)
    b.add_box((0.0, -13.25, 5.8), (0.14, 0.35, 5.0), "aether_crystal_cyan")

    # Portico podium floor extension
    b.add_box((0.0, -14.8, 1.7), (14.4, 5.0, 3.4), "obsidian_masonry", bevel=0.10)
    b.add_box((0.0, -14.8, 3.42), (14.7, 5.3, 0.28), "antique_gold")
    for cx in (-6.0, -3.6, -1.5, 1.5, 3.6, 6.0):
        b.add_corinthian_column(cx, -16.4, 3.45, 9.6, 0.46, "obsidian_masonry", "antique_gold", segs=12)
    # Portico entablature & triangular gilded pediment
    b.add_box((0.0, -14.9, 13.55), (14.8, 5.2, 1.05), "obsidian_armor", bevel=0.08)
    b.add_box((0.0, -14.9, 14.15), (15.3, 5.6, 0.38), "antique_gold", bevel=0.05)
    ped_pts = [(-7.8, 0.0), (7.8, 0.0), (0.0, 4.4)]
    b.add_extruded_poly_local(ped_pts, 4.9, Matrix.Translation((0.0, -14.9, 14.3)), "obsidian_armor", uv_scale=4.0, bevel=0.06)
    ped_trim = [(-8.1, -0.1), (8.1, -0.1), (0.0, 4.75), (0.0, 4.2), (6.9, 0.15), (-6.9, 0.15)]
    b.add_extruded_poly_local(ped_trim, 5.25, Matrix.Translation((0.0, -14.9, 14.3)), "antique_gold", uv_scale=2.5)
    # Glowing cyan emblem crystal in pediment center
    b.add_crystal((0.0, -17.55, 15.2), 0.72, 2.0, 6, "aether_crystal_cyan", double_ended=True)
    # Flanking crimson banners on portico piers
    b.add_banner(-5.2, -13.35, 12.6, 1.8, 5.4, yaw=0.0)
    b.add_banner(5.2, -13.35, 12.6, 1.8, 5.4, yaw=0.0)

    # Tall Colonnaded Upper Drum (Z=15.5..22.2)
    b.add_frustum((0, 1.0, 15.5), 8.8, 8.5, 6.7, 16, "obsidian_masonry", smooth_sides=True)
    b.add_frustum((0, 1.0, 22.0), 9.3, 9.5, 0.85, 16, "antique_gold", smooth_sides=True, bevel_caps=0.08)
    for k in range(8):
        ang = k * (math.pi / 4.0)
        cx, cy = 8.95 * math.cos(ang), 1.0 + 8.95 * math.sin(ang)
        b.add_corinthian_column(cx, cy, 15.5, 6.5, 0.36, "obsidian_armor", "antique_gold", segs=10)
        wa = ang + math.pi / 8.0
        wx, wy = 8.62 * math.cos(wa), 1.0 + 8.62 * math.sin(wa)
        w_xf = Matrix.Translation((wx, wy, 16.4)) @ Euler((0, 0, wa + math.pi * 0.5), "XYZ").to_matrix().to_4x4()
        b.add_arched_window(w_xf, 2.2, 4.6, 0.55, "stained_glass_cosmic", "antique_gold", arch_segs=6)

    # Soaring Ribbed Central Imperial Dome (Z=22.7..34.8)
    b.add_ribbed_dome((0, 1.0, 22.7), 8.6, 12.2, 16, 8, "roof_slate_bronze", "antique_gold", ogive=True, z_rings=6)

    # Lantern Cupola + Cyan Spire Beacon (Z=34.2..54.0m)
    b.add_frustum((0, 1.0, 34.2), 3.3, 3.0, 1.0, 10, "antique_gold", smooth_sides=True)
    b.add_frustum((0, 1.0, 35.2), 2.1, 1.75, 4.6, 8, "aether_crystal_cyan", smooth_sides=False)
    for k in range(6):
        ang = k * (math.pi / 3.0)
        b.add_corinthian_column(2.55 * math.cos(ang), 1.0 + 2.55 * math.sin(ang), 35.1, 4.8, 0.20, "obsidian_armor", "antique_gold", segs=6)
    b.add_frustum((0, 1.0, 39.8), 2.95, 2.6, 0.9, 8, "antique_gold", smooth_sides=False, bevel_caps=0.06)
    b.add_frustum((0, 1.0, 40.7), 2.5, 0.65, 5.2, 8, "obsidian_armor", smooth_sides=False)
    # Floating luminous cyan beacon spire & gold halo rings hitting 54.0m
    b.add_crystal((0, 1.0, 45.6), 1.15, 7.6, 6, "aether_crystal_cyan", double_ended=True)
    b.add_torus_ring((0, 1.0, 48.2), 2.85, 0.22, 16, 5, "antique_gold", rot_euler=(0.45, 0.28, 0.0), smooth=False)
    b.add_torus_ring((0, 1.0, 48.2), 2.15, 0.16, 14, 5, "antique_gold", rot_euler=(-0.55, 0.42, 0.0), smooth=False)
    b.add_frustum((0, 1.0, 52.8), 0.30, 0.0, 1.2, 6, "antique_gold", smooth_sides=False)

    # Twin Flanking Gothic Spire Towers (connected by real curved flying buttresses!)
    for sx in (-1, 1):
        tx, ty = sx * 12.6, 2.8
        b.add_box((tx, ty, 2.0), (5.8, 5.8, 4.0), "obsidian_masonry", bevel=0.10)
        b.add_box((tx, ty, 11.2), (4.8, 4.8, 14.6), "obsidian_armor", bevel=0.08)
        b.add_box((tx, ty, 18.7), (5.5, 5.5, 0.9), "antique_gold", bevel=0.06)
        b.add_frustum((tx, ty, 19.1), 2.45, 2.15, 11.0, 8, "obsidian_masonry", rot_z=math.pi / 8, smooth_sides=False)
        b.add_frustum((tx, ty, 29.8), 2.75, 2.75, 0.75, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)
        b.add_frustum((tx, ty, 30.5), 2.25, 0.18, 9.6, 8, "roof_slate_bronze", rot_z=math.pi / 8, smooth_sides=False)
        b.add_crystal((tx, ty, 39.8), 0.55, 2.8, 6, "aether_crystal_cyan", double_ended=True)
        for wy_off, rot_w in ((-2.45, 0.0), (2.45, math.pi)):
            w_xf = Matrix.Translation((tx, ty + wy_off, 10.5)) @ Euler((0, 0, rot_w), "XYZ").to_matrix().to_4x4()
            b.add_arched_window(w_xf, 1.5, 5.2, 0.55, "aether_crystal_cyan", "antique_gold", arch_segs=4, mullions=False)
        b.add_banner(tx, ty - 2.55, 17.6, 1.5, 4.4, yaw=0.0)
        b.add_flying_buttress((tx, ty, 18.8), (tx - sx * 1.4, ty, 20.5), (sx * 8.4, 1.2, 21.8), thickness=0.9, mat_stone="obsidian_armor", mat_trim="antique_gold")

    # Rear twin lower apse turrets for 360 silhouette richness
    for sx in (-1, 1):
        b.add_frustum((sx * 8.4, 11.2, 0.0), 3.1, 2.85, 16.5, 8, "obsidian_masonry", rot_z=math.pi / 8, smooth_sides=False)
        b.add_ribbed_dome((sx * 8.4, 11.2, 16.5), 2.95, 5.2, 10, 4, "roof_slate_bronze", "antique_gold", ogive=True, z_rings=4)
        b.add_crystal((sx * 8.4, 11.2, 21.6), 0.36, 1.4, 6, "aether_crystal_cyan", double_ended=False)

    return b.finalize()


# ---------------------------------------------------------------------------
# 2. building_hydro_aether_forge (26 x 29.6 x 22.0 m) — REBUILD
# ---------------------------------------------------------------------------
def build_hydro_aether_forge():
    b = ArchBuilder("building_hydro_aether_forge", uv_meters=4.2)

    # Stepped heavy obsidian-basalt foundation platform
    b.add_box((0.0, 0.0, 0.6), (25.2, 26.8, 1.2), "obsidian_masonry", bevel=0.14)
    b.add_box((0.0, 0.0, 1.6), (22.8, 24.4, 0.9), "obsidian_armor", bevel=0.10)
    b.add_box((0.0, 0.0, 2.02), (23.1, 24.7, 0.22), "forged_brass")
    # Front industrial entrance ramp/stairs extending to Y=-14.8m
    b.add_staircase(0.0, -14.8, -11.4, 0.0, 2.05, 8.2, 7, "obsidian_masonry", "forged_brass", rail=True)

    # Corner armored pylon bumpers
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.add_box((sx * 11.4, sy * 12.2, 2.0), (2.4, 2.4, 4.0), "obsidian_armor", bevel=0.10)
            b.add_box((sx * 11.4, sy * 12.2, 4.1), (2.7, 2.7, 0.45), "forged_brass", bevel=0.05)

    # Main Vaulted Cathedral Forge Hall
    b.add_box((0.0, 0.6, 6.2), (14.4, 18.0, 8.4), "obsidian_masonry", bevel=0.12)
    b.add_box((0.0, 0.6, 10.55), (15.1, 18.6, 0.55), "forged_brass", bevel=0.06)

    # Barrel-vaulted slate-bronze forge roof with heavy golden ribs
    for ri in range(-3, 4):
        ry = 0.6 + ri * 2.8
        pts = []
        for si in range(9):
            a = (si / 8.0) * math.pi
            pts.append((7.55 * math.cos(a), ry, 10.4 + 4.2 * math.sin(a)))
        b.add_swept_tube(pts, 0.34, 6, "forged_brass", smooth=False)
    # Vaulted roof shell (extruded semicircular arch along Y)
    arch_pts = [(7.25 * math.cos((i / 10.0) * math.pi), 4.0 * math.sin((i / 10.0) * math.pi)) for i in range(11)]
    b.add_extruded_poly_local(arch_pts, 18.0, Matrix.Translation((0.0, 0.6, 10.4)), "roof_slate_bronze", smooth=True, uv_scale=3.8)

    # Heavy stepped side buttresses + glowing amber furnace grate vents along +-X
    for sx in (-1, 1):
        for by in (-6.8, -1.8, 3.2, 8.2):
            b.add_box((sx * 7.8, by, 5.4), (1.8, 1.35, 6.8), "obsidian_armor", bevel=0.08)
            b.add_box((sx * 8.1, by, 3.2), (1.4, 1.15, 2.4), "forged_brass", bevel=0.05)
        for wy in (-4.3, 0.7, 5.7):
            w_xf = Matrix.Translation((sx * 7.22, wy, 3.2)) @ Euler((0, 0, math.pi * 0.5 * (-sx)), "XYZ").to_matrix().to_4x4()
            b.add_arched_window(w_xf, 2.8, 4.8, 0.75, "stained_glass_amber", "forged_brass", arch_segs=6)

    # Grand Recessed Forge Entry Portal (-Y)
    b.add_box((0.0, -9.8, 6.2), (10.2, 3.6, 8.4), "obsidian_armor", bevel=0.12)
    b.add_box((0.0, -11.65, 10.1), (10.8, 1.2, 0.9), "forged_brass", bevel=0.08)
    d_xf = Matrix.Translation((0.0, -11.62, 2.1))
    b.add_arched_window(d_xf, 5.2, 7.2, 1.05, "stained_glass_amber", "antique_gold", arch_segs=8, mullions=False)
    # Flanking heavy piston pillars & glowing cyan pressure bars
    for sx in (-1, 1):
        b.add_frustum((sx * 4.1, -11.4, 2.0), 0.72, 0.65, 7.8, 8, "forged_brass", smooth_sides=True)
        b.add_frustum((sx * 4.1, -11.4, 5.4), 0.88, 0.88, 1.2, 8, "aether_crystal_cyan", smooth_sides=False)
        b.add_frustum((sx * 4.1, -11.4, 6.6), 0.96, 0.96, 0.45, 8, "obsidian_armor", smooth_sides=False)
        b.add_lantern(sx * 3.1, -12.3, 8.4, 0.30, 0.70, "forged_brass", "stained_glass_amber")

    # Hero Centerpiece: Glass/Crystal Containment Tank with Glowing Cyan Aether Core!
    tank_y = -2.2
    b.add_frustum((0.0, tank_y, 12.2), 4.0, 3.7, 1.4, 12, "obsidian_armor", smooth_sides=False, bevel_caps=0.08)
    b.add_frustum((0.0, tank_y, 13.5), 3.25, 3.25, 5.8, 14, "aether_crystal_cyan", smooth_sides=False)
    # Outer brass compression rings & structural cage struts
    for rz in (13.6, 15.4, 17.2, 19.0):
        b.add_torus_ring((0.0, tank_y, rz), 3.48, 0.28, 20, 6, "forged_brass", smooth=False)
    for k in range(6):
        a = k * (math.pi / 3.0) + math.pi / 6.0
        px, py = 3.62 * math.cos(a), tank_y + 3.62 * math.sin(a)
        b.add_frustum((px, py, 13.3), 0.28, 0.24, 6.2, 6, "obsidian_armor", smooth_sides=False)
        b.add_torus_ring((0.0, tank_y, 16.3), 3.05, 0.14, 16, 6, "antique_gold", rot_euler=(0.35, 0.25, a), smooth=False)
    # Reactor dome cap & beacon needle reaching 22.0m
    b.add_ribbed_dome((0.0, tank_y, 19.3), 3.65, 1.85, 12, 6, "forged_brass", "antique_gold", ogive=False, z_rings=4)
    b.add_frustum((0.0, tank_y, 21.0), 0.42, 0.08, 1.0, 8, "antique_gold", smooth_sides=False)

    # Twin Side Brass Hydro-Turbines + Sweeping Overhead Conduit Pipes into Tank!
    for sx in (-1, 1):
        tx = sx * 9.8
        # Turbine cradle base
        b.add_box((tx, -1.6, 3.1), (4.2, 8.6, 2.2), "obsidian_armor", bevel=0.10)
        # Horizontal turbine drum oriented along Y
        t_xf = Matrix.Translation((tx, -1.6, 5.6)) @ Euler((math.pi * 0.5, 0, 0), "XYZ").to_matrix().to_4x4()
        b.add_swept_tube([(tx, -5.6, 5.6), (tx, 2.4, 5.6)], 1.95, 14, "forged_brass", smooth=True)
        # Cyan sight-glass band & turbine cooling fins
        b.add_swept_tube([(tx, -3.2, 5.6), (tx, -2.0, 5.6)], 2.08, 14, "aether_crystal_cyan", smooth=True)
        for fy in (-4.8, -0.8, 0.4, 1.6):
            b.add_swept_tube([(tx, fy - 0.18, 5.6), (tx, fy + 0.18, 5.6)], 2.28, 14, "obsidian_armor", smooth=False)
        # Glowing cyan front intake spinner dome
        b.add_frustum((tx, -5.7, 5.6), 1.35, 0.55, 0.75, 10, "antique_gold", smooth_sides=True)
        # Rear curved exhaust pipe going up into reactor manifold
        pipe_pts = [
            (tx, -2.2, 7.5),
            (tx, -2.2, 11.2),
            (tx * 0.78, -2.2, 14.2),
            (sx * 3.4, -2.2, 15.2),
        ]
        b.add_swept_tube(pipe_pts, 0.58, 10, "forged_brass", smooth=True)
        # Flange collars along pipe
        for fp in pipe_pts[1:-1]:
            b.add_frustum((fp[0], fp[1], fp[2] - 0.25), 0.76, 0.76, 0.50, 10, "antique_gold", smooth_sides=False)
        # Secondary horizontal lower feed pipe from rear furnace
        b.add_swept_tube([(tx, 2.4, 5.6), (tx, 6.2, 5.6), (sx * 6.8, 6.2, 5.6)], 0.48, 8, "forged_brass", smooth=True)

    # Twin Tall Forged-Brass Exhaust Stacks (Z=2.0..20.4m)
    for sx in (-1, 1):
        cx, cy = sx * 6.6, 7.6
        b.add_frustum((cx, cy, 2.0), 2.15, 1.45, 16.4, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False)
        for rz in (6.5, 10.5, 14.2, 17.5):
            rad = 2.15 - (rz - 2.0) / 16.4 * 0.70
            b.add_frustum((cx, cy, rz), rad + 0.22, rad + 0.22, 0.65, 8, "forged_brass", rot_z=math.pi / 8, smooth_sides=False)
        # Glowing cyan condenser ring near top
        b.add_frustum((cx, cy, 15.8), 1.66, 1.62, 1.1, 8, "aether_crystal_cyan", rot_z=math.pi / 8, smooth_sides=False)
        # Flared crown cap
        b.add_frustum((cx, cy, 18.4), 1.45, 2.05, 1.35, 8, "forged_brass", rot_z=math.pi / 8, smooth_sides=False)
        b.add_frustum((cx, cy, 19.75), 1.95, 1.65, 0.65, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)

    return b.finalize()


# ---------------------------------------------------------------------------
# 3. building_grand_emporium_hall (24 x 23 x 18.5 m) — NEW
# ---------------------------------------------------------------------------
def build_grand_emporium():
    b = ArchBuilder("building_grand_emporium_hall", uv_meters=4.2)

    # Stepped obsidian plaza base
    b.add_box((0.0, 0.0, 0.65), (23.6, 22.0, 1.3), "obsidian_masonry", bevel=0.14)
    b.add_box((0.0, 0.0, 1.34), (24.0, 22.4, 0.22), "antique_gold")
    b.add_staircase(0.0, -11.4, -8.8, 0.0, 1.42, 9.2, 5, "obsidian_masonry", "antique_gold", rail=True)

    # Main Basilica Nave Core
    b.add_box((0.0, 0.2, 5.8), (15.2, 15.6, 8.8), "obsidian_masonry", bevel=0.12)
    b.add_box((0.0, 0.2, 10.35), (16.0, 16.4, 0.65), "antique_gold", bevel=0.06)

    # Barrel-Vaulted Roof with Raised Golden Ribs & Glass Skylight Lantern!
    arch_pts = [(7.4 * math.cos((i / 10.0) * math.pi), 4.4 * math.sin((i / 10.0) * math.pi)) for i in range(11)]
    b.add_extruded_poly_local(arch_pts, 16.0, Matrix.Translation((0.0, 0.2, 10.5)), "roof_slate_bronze", smooth=True, uv_scale=3.8)
    for ri in range(-3, 4):
        ry = 0.2 + ri * 2.45
        pts = [(7.62 * math.cos((i / 8.0) * math.pi), ry, 10.5 + 4.58 * math.sin((i / 8.0) * math.pi)) for i in range(9)]
        b.add_swept_tube(pts, 0.26, 6, "antique_gold", smooth=False)

    # Bright Cosmic Skylight Ridge Monitor (Z=14.0..17.6m + gold finials to 18.5m!)
    b.add_box((0.0, 0.2, 15.1), (4.6, 13.6, 2.2), "obsidian_armor", bevel=0.06)
    for sx in (-1, 1):
        for wy in (-4.4, -1.4, 1.6, 4.6):
            w_xf = Matrix.Translation((sx * 2.34, wy, 14.3)) @ Euler((0, 0, math.pi * 0.5 * (-sx)), "XYZ").to_matrix().to_4x4()
            b.add_arched_window(w_xf, 2.2, 2.0, 0.35, "stained_glass_cosmic", "antique_gold", arch_segs=4, mullions=True)
    # Pitched glass skylight roof
    sky_pts = [(-2.6, 0.0), (2.6, 0.0), (0.0, 1.65)]
    b.add_extruded_poly_local(sky_pts, 14.0, Matrix.Translation((0.0, 0.2, 16.15)), "stained_glass_cosmic", smooth=False, uv_scale=2.8)
    # Gold ridge beam & finials hitting 18.5m
    b.add_swept_tube([(0.0, -6.9, 17.8), (0.0, 7.3, 17.8)], 0.16, 6, "antique_gold", smooth=False)
    for fy in (-6.5, 0.2, 6.9):
        b.add_frustum((0.0, fy, 17.6), 0.24, 0.0, 0.90, 6, "antique_gold", smooth_sides=False)

    # Symmetrical Perimeter Arched Colonnades & Gilded Awnings along +-X
    for sx in (-1, 1):
        col_x = sx * 9.8
        for cy in (-6.4, -3.2, 0.0, 3.2, 6.4):
            b.add_corinthian_column(col_x, cy, 1.4, 6.2, 0.34, "obsidian_armor", "antique_gold", segs=10)
        # Colonnade entablature roof beam
        b.add_box((sx * 8.8, 0.0, 7.85), (2.8, 14.6, 0.65), "obsidian_armor", bevel=0.06)
        b.add_box((sx * 10.1, 0.0, 8.20), (0.55, 14.8, 0.35), "antique_gold")
        # Angled crimson-gold merchant awnings projecting between bays
        for ay in (-4.8, -1.6, 1.6, 4.8):
            a_xf = Matrix.Translation((sx * 10.5, ay, 5.4)) @ Euler((0, sx * 0.42, 0), "XYZ").to_matrix().to_4x4()
            b.add_box((sx * 10.55, ay, 5.35), (1.75, 2.65, 0.14), "imperial_banner_crimson", rot_euler=(0, sx * 0.38, 0))
            b.add_box((sx * 11.35, ay, 5.02), (0.14, 2.72, 0.24), "antique_gold")
            # Warm arched stained-glass display window recessed behind each bay
            w_xf = Matrix.Translation((sx * 7.62, ay, 2.2)) @ Euler((0, 0, math.pi * 0.5 * (-sx)), "XYZ").to_matrix().to_4x4()
            b.add_arched_window(w_xf, 2.1, 4.8, 0.55, "stained_glass_amber", "antique_gold", arch_segs=5)
        # Imperial crimson banners flanking facade
        b.add_banner(sx * 10.25, -4.8, 7.5, 1.25, 2.9, yaw=math.pi * 0.5 * (-sx))
        b.add_banner(sx * 10.25, 4.8, 7.5, 1.25, 2.9, yaw=math.pi * 0.5 * (-sx))

    # Grand Sunburst Merchant Entrance Atrium (-Y)
    b.add_box((0.0, -8.8, 5.6), (10.6, 2.8, 8.4), "obsidian_armor", bevel=0.10)
    b.add_box((0.0, -8.8, 10.0), (11.2, 3.2, 0.58), "antique_gold", bevel=0.05)
    # Sunburst arch gable
    g_pts = [(-5.4, 0.0), (5.4, 0.0), (3.8, 2.4), (0.0, 4.1), (-3.8, 2.4)]
    b.add_extruded_poly_local(g_pts, 2.6, Matrix.Translation((0.0, -8.8, 10.2)), "obsidian_armor", bevel=0.06)
    g_xf = Matrix.Translation((0.0, -10.22, 1.45))
    b.add_arched_window(g_xf, 5.4, 7.6, 0.95, "stained_glass_amber", "antique_gold", arch_segs=8, mullions=False)
    # Sunburst radiating gold ribs above atrium
    for k in range(7):
        ang = math.pi * (0.12 + 0.76 * (k / 6.0))
        b.add_swept_tube([(0.0, -10.25, 10.5), (3.4 * math.cos(ang), -10.25, 10.5 + 3.0 * math.sin(ang))], 0.14, 6, "antique_gold", smooth=False)
    b.add_crystal((0.0, -10.4, 10.8), 0.50, 1.3, 6, "aether_crystal_cyan", double_ended=True)
    # Atrium front banners & hanging lanterns
    for sx in (-1, 1):
        b.add_banner(sx * 4.1, -10.35, 9.5, 1.4, 4.0, yaw=0.0)
        b.add_lantern(sx * 3.1, -10.8, 8.2, 0.28, 0.65, "antique_gold", "stained_glass_amber")

    # Rear facade arched window
    r_xf = Matrix.Translation((0.0, 8.05, 2.6)) @ Euler((0, 0, math.pi), "XYZ").to_matrix().to_4x4()
    b.add_arched_window(r_xf, 4.8, 6.2, 0.75, "stained_glass_cosmic", "antique_gold", arch_segs=6)

    # 4 Corner Lantern Turrets with octagonal gilded domes
    for sx in (-1, 1):
        for sy in (-1, 1):
            tx, ty = sx * 9.0, sy * 8.2
            b.add_frustum((tx, ty, 1.4), 1.95, 1.85, 8.8, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False)
            b.add_frustum((tx, ty, 10.1), 2.15, 2.15, 0.55, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)
            b.add_frustum((tx, ty, 10.65), 1.45, 1.35, 2.1, 8, "stained_glass_amber", rot_z=math.pi / 8, smooth_sides=False)
            b.add_ribbed_dome((tx, ty, 12.7), 1.85, 2.4, 10, 8, "roof_slate_bronze", "antique_gold", ogive=True, z_rings=4)
            b.add_frustum((tx, ty, 15.05), 0.22, 0.0, 0.85, 6, "antique_gold", smooth_sides=False)

    return b.finalize()


# ---------------------------------------------------------------------------
# 4. building_quantum_bank_vault (24 x 23 x 20.5 m) — NEW
# ---------------------------------------------------------------------------
def build_quantum_bank():
    b = ArchBuilder("building_quantum_bank_vault", uv_meters=3.8)

    # Heavy octagonal fortress plinth
    b.add_frustum((0, 0, 0.0), 11.8, 11.0, 2.2, 8, "obsidian_masonry", rot_z=math.pi / 8, smooth_sides=False, bevel_caps=0.16)
    b.add_frustum((0, 0, 2.15), 11.3, 11.3, 0.28, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)
    b.add_staircase(0.0, -11.4, -8.8, 0.0, 2.25, 7.8, 7, "obsidian_armor", "antique_gold", rail=True)

    # Battered octagonal armored treasury core
    b.add_frustum((0, 0, 2.3), 9.6, 8.6, 11.2, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False)
    # Subtle horizontal cyan security conduit seams encircling the fortress
    for cz, rr in ((4.8, 9.40), (8.4, 9.08), (11.6, 8.78)):
        b.add_frustum((0, 0, cz), rr + 0.06, rr + 0.06, 0.24, 8, "aether_crystal_cyan", rot_z=math.pi / 8, smooth_sides=False)
        b.add_frustum((0, 0, cz + 0.24), rr + 0.14, rr + 0.14, 0.18, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)

    # 8 Dramatic Radial Golden Shield Fins / Buttresses sweeping up to the oculus crown!
    for k in range(8):
        ang = k * (math.pi / 4.0) + math.pi / 8.0
        xf = Matrix.Translation((0, 0, 0)) @ Euler((0, 0, ang), "XYZ").to_matrix().to_4x4()
        # Swept armored shield profile in local (X=radial, Z=height)
        fin_pts = [
            (8.6, 1.8), (11.4, 1.8), (11.1, 6.2), (9.9, 11.6),
            (8.4, 15.6), (7.0, 15.8), (7.4, 13.0), (8.0, 2.2),
        ]
        # Convert radial X to local polygon rotated around Z
        fin_xf = xf @ Euler((0, 0, 0), "XYZ").to_matrix().to_4x4()
        b.add_extruded_poly_local(fin_pts, 0.92, fin_xf, "antique_gold", smooth=False, uv_scale=3.0, bevel=0.06)
        # Inner dark armor rib strip
        in_pts = [(8.8, 2.6), (10.55, 2.6), (9.6, 10.6), (8.4, 13.4)]
        b.add_extruded_poly_local(in_pts, 1.12, fin_xf, "obsidian_armor", smooth=False, uv_scale=3.2)

    # Giant Circular Beveled Vault-Ring Facade proudly projecting on front (-Y)!
    vr_y = -9.55
    vr_z = 6.9
    # Armored portal surround recessed cleanly BEHIND the circular vault ring (front face at -8.80m)
    b.add_box((0.0, -7.65, 6.8), (10.6, 2.3, 9.6), "obsidian_armor", bevel=0.14)
    # Recessed armored circular vault door disk sitting flush forward from -8.80m to -9.35m
    b.add_swept_tube([(0.0, -8.75, vr_z), (0.0, vr_y + 0.22, vr_z)], 3.35, 24, "obsidian_masonry", smooth=False)
    # Monumental outer beveled gold vault ring & inner dark collar
    b.add_torus_ring((0.0, vr_y, vr_z), 4.22, 0.56, 24, 8, "antique_gold", rot_euler=(math.pi * 0.5, 0, 0), smooth=False)
    b.add_torus_ring((0.0, vr_y - 0.14, vr_z), 3.32, 0.28, 24, 6, "obsidian_armor", rot_euler=(math.pi * 0.5, 0, 0), smooth=False)
    b.add_torus_ring((0.0, vr_y - 0.20, vr_z), 2.35, 0.18, 20, 6, "forged_brass", rot_euler=(math.pi * 0.5, 0, 0), smooth=False)
    # 12 Radial locking gear teeth, bolt lugs & 6 forged cross-spokes
    for k in range(12):
        a = k * (math.pi * 2.0 / 12.0)
        ca, sa = math.cos(a), math.sin(a)
        b.add_box((ca * 4.55, vr_y - 0.08, vr_z + sa * 4.55), (0.66, 0.58, 0.54), "antique_gold", rot_euler=(0, -a, 0), bevel=0.05)
        b.add_box((ca * 3.32, vr_y - 0.30, vr_z + sa * 3.32), (0.30, 0.30, 0.30), "antique_gold", rot_euler=(0, -a, 0), bevel=0.03)
        if k % 2 == 0:
            b.add_swept_tube([(0.0, vr_y - 0.22, vr_z), (ca * 3.15, vr_y - 0.14, vr_z + sa * 3.15)], 0.22, 6, "forged_brass", smooth=False)
    # Glowing cyan quantum lock hub in center of vault ring (pointing forward along -Y!)
    b.add_torus_ring((0.0, vr_y - 0.26, vr_z), 1.38, 0.16, 20, 6, "aether_crystal_cyan", rot_euler=(math.pi * 0.5, 0, 0), smooth=False)
    b.add_swept_tube([(0.0, vr_y + 0.10, vr_z), (0.0, vr_y - 0.42, vr_z)], 0.78, 8, "antique_gold", smooth=False)
    b.add_swept_tube([(0.0, vr_y - 0.40, vr_z), (0.0, vr_y - 0.85, vr_z)], [0.42, 0.02], 6, "aether_crystal_cyan", smooth=False)

    # Flanking security sentry pilasters with amber/cyan status slits
    for sx in (-1, 1):
        px = sx * 5.8
        b.add_box((px, -8.95, 6.2), (1.35, 1.55, 8.2), "obsidian_armor", bevel=0.08)
        b.add_box((px, -9.76, 6.6), (0.28, 0.22, 5.2), "aether_crystal_cyan")
        b.add_box((px, -8.95, 10.5), (1.65, 1.85, 0.55), "antique_gold", bevel=0.05)
        b.add_crystal((px, -8.95, 10.8), 0.34, 1.15, 6, "stained_glass_amber", double_ended=False)

    # Stepped Armored Oculus Crown & Levitating Quantum Lock Crystal (Z=13.5..20.5m)
    b.add_frustum((0, 0, 13.4), 8.2, 7.6, 1.4, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False, bevel_caps=0.12)
    b.add_frustum((0, 0, 14.8), 7.8, 7.8, 0.55, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)
    b.add_frustum((0, 0, 15.3), 6.2, 4.4, 1.9, 8, "obsidian_masonry", rot_z=math.pi / 8, smooth_sides=False)
    # 8 radial upper crown armor louvers for extra silhouette density
    for k in range(8):
        a = k * (math.pi / 4.0)
        b.add_box((5.1 * math.cos(a), 5.1 * math.sin(a), 16.0), (1.35, 0.55, 1.15), "antique_gold", rot_euler=(0, 0, a), bevel=0.05)
    b.add_torus_ring((0, 0, 17.5), 3.2, 0.26, 20, 6, "antique_gold", smooth=False)
    # 4 curved containment prongs holding glowing cyan quantum crystal
    for k in range(4):
        a = k * (math.pi * 0.5) + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        b.add_swept_tube([(3.1 * ca, 3.1 * sa, 16.8), (2.4 * ca, 2.4 * sa, 19.0), (1.1 * ca, 1.1 * sa, 20.1)], 0.22, 6, "antique_gold", smooth=False)
    b.add_crystal((0, 0, 16.9), 1.35, 3.6, 8, "aether_crystal_cyan", double_ended=True)

    return b.finalize()


# ---------------------------------------------------------------------------
# 5. building_prismatic_exchange_spire (19.6 x 19.6 x 24.0 m) — NEW
# ---------------------------------------------------------------------------
def build_prismatic_exchange():
    b = ArchBuilder("building_prismatic_exchange_spire", uv_meters=3.8)

    # Octagonal stepped podium — sleek obsidian armor with thin glowing cyan rim trim!
    b.add_frustum((0, 0, 0.0), 9.6, 9.2, 1.4, 8, "obsidian_masonry", rot_z=math.pi / 8, smooth_sides=False, bevel_caps=0.12)
    b.add_frustum((0, 0, 1.4), 8.5, 8.2, 1.0, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False)
    b.add_frustum((0, 0, 2.38), 8.35, 8.25, 0.14, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)
    b.add_torus_ring((0, 0, 2.44), 8.0, 0.10, 24, 6, "aether_crystal_cyan", smooth=False)
    b.add_staircase(0.0, -9.8, -7.4, 0.0, 2.42, 6.8, 7, "obsidian_masonry", "antique_gold", rail=True)

    # Tiered sleek glass-and-obsidian spire shafts
    b.add_frustum((0, 0, 2.5), 6.2, 5.4, 5.2, 8, "stained_glass_cosmic", rot_z=math.pi / 8, smooth_sides=False)
    b.add_frustum((0, 0, 7.7), 4.7, 3.9, 5.0, 8, "stained_glass_cosmic", rot_z=math.pi / 8, smooth_sides=False)
    b.add_frustum((0, 0, 12.7), 3.3, 2.4, 4.9, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False)

    # Sweeping Glass Ticker Balconies wrapping all 3 tiers!
    for tz, br, th in ((7.3, 6.45, 0.72), (12.4, 4.95, 0.65), (17.2, 3.65, 0.58)):
        b.add_frustum((0, 0, tz), br * 0.90, br, 0.45, 8, "obsidian_armor", rot_z=math.pi / 8, smooth_sides=False, bevel_caps=0.05)
        b.add_frustum((0, 0, tz + 0.45), br + 0.06, br + 0.14, th, 8, "holo_ticker_cyan", rot_z=math.pi / 8, smooth_sides=False, cap=False)
        b.add_torus_ring((0, 0, tz + 0.45 + th), br + 0.10, 0.10, 16, 6, "antique_gold", smooth=False)
        for a in (0.0, math.pi * 0.5, math.pi, math.pi * 1.5):
            bx, by = (br + 0.35) * math.cos(a), (br + 0.35) * math.sin(a)
            b.add_box((bx, by, tz + 0.25), (1.35, 1.35, 0.38), "antique_gold", rot_euler=(0, 0, a), bevel=0.04)

    # 8 Ascending Curved Golden Structural Ribs embracing the spire up into a chalice crown!
    for k in range(8):
        ang = k * (math.pi / 4.0) + math.pi / 8.0
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            (8.3 * ca, 8.3 * sa, 1.3),
            (6.8 * ca, 6.8 * sa, 5.2),
            (5.5 * ca, 5.5 * sa, 9.6),
            (4.1 * ca, 4.1 * sa, 13.8),
            (2.8 * ca, 2.8 * sa, 17.5),
            (4.15 * ca, 4.15 * sa, 19.6),
        ]
        radii = [0.46, 0.36, 0.30, 0.24, 0.20, 0.16]
        b.add_swept_tube(pts, radii, 6, "antique_gold", smooth=False)
        b.add_box((7.5 * ca, 7.5 * sa, 2.6), (1.4, 0.55, 2.6), "obsidian_armor", rot_euler=(0, 0, ang), bevel=0.05)

    # Grand Arched Trading Hall Entry Portal on -Y
    b.add_box((0.0, -6.5, 4.6), (5.8, 2.6, 4.6), "obsidian_armor", bevel=0.08)
    d_xf = Matrix.Translation((0.0, -7.85, 2.45))
    b.add_arched_window(d_xf, 3.8, 4.2, 0.72, "holo_ticker_cyan", "antique_gold", arch_segs=6, mullions=False)

    # Holographic Prism-Ring Crown (Z=18.2..24.0m)
    b.add_frustum((0, 0, 17.6), 2.5, 1.8, 1.1, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)
    b.add_crystal((0, 0, 18.8), 1.35, 4.4, 8, "aether_crystal_cyan", double_ended=True)
    b.add_torus_ring((0, 0, 21.0), 3.35, 0.18, 24, 6, "antique_gold", rot_euler=(0.48, 0.22, 0.0), smooth=False)
    b.add_torus_ring((0, 0, 21.0), 2.80, 0.15, 24, 6, "aether_crystal_cyan", rot_euler=(-0.55, 0.58, 0.3), smooth=False)
    b.add_torus_ring((0, 0, 21.0), 3.80, 0.10, 24, 6, "holo_ticker_cyan", rot_euler=(1.10, -0.35, 0.0), smooth=False)
    b.add_frustum((0, 0, 23.2), 0.22, 0.0, 0.80, 6, "antique_gold", smooth_sides=False)

    return b.finalize()


# ---------------------------------------------------------------------------
# 6. building_imperial_tavern_salon (20.4 x 21.0 x 23.5 m) — NEW
# ---------------------------------------------------------------------------
def build_imperial_tavern():
    b = ArchBuilder("building_imperial_tavern_salon", uv_meters=3.8)

    # Stepped circular/12-sided stone terrace topped with rich dark walnut veranda deck
    b.add_frustum((0, 0, 0.0), 10.0, 9.7, 1.35, 12, "obsidian_masonry", smooth_sides=False, bevel_caps=0.12)
    b.add_frustum((0, 0, 1.35), 9.45, 9.45, 0.26, 12, "dark_timber_walnut", smooth_sides=False)
    b.add_staircase(0.0, -10.5, -8.2, 0.0, 1.62, 6.2, 5, "obsidian_masonry", "forged_brass", rail=True)

    # Wrap-Around Lantern-Hung Veranda (12 slender brass/gold columns + scalloped bronze-slate eaves!)
    for k in range(12):
        ang = (2.0 * math.pi * k) / 12.0 + math.pi / 12.0
        ca, sa = math.cos(ang), math.sin(ang)
        cx, cy = 8.75 * ca, 8.75 * sa
        # Leave welcoming clear gap right in front of stairs (-Y around -90°)
        if not (cy < -7.5 and abs(cx) < 2.2):
            b.add_corinthian_column(cx, cy, 1.6, 4.35, 0.24, "forged_brass", "antique_gold", segs=8)
        # Hanging warm amber crystal lantern under eaves around the entire veranda!
        lx, ly = 9.05 * ca, 9.05 * sa
        b.add_lantern(lx, ly, 5.55, 0.24, 0.56, "forged_brass", "stained_glass_amber")

    # Sloped scalloped bronze-slate veranda awning roof
    b.add_lathe((0, 0, 5.5), [(9.85, 0.0), (9.65, 0.35), (6.55, 2.35), (6.40, 2.35), (6.40, 0.0)], 12, "roof_slate_bronze", smooth=False, cap_ends=False)
    b.add_torus_ring((0, 0, 5.60), 9.80, 0.16, 24, 6, "antique_gold", smooth=False)

    # Main Cylindrical/12-Sided Rotunda Salon (Z=1.6..13.2m)
    b.add_frustum((0, 0, 1.6), 6.8, 6.6, 11.4, 12, "obsidian_masonry", smooth_sides=True)
    b.add_torus_ring((0, 0, 8.1), 6.82, 0.22, 24, 6, "antique_gold", smooth=False)
    b.add_frustum((0, 0, 12.6), 7.25, 7.45, 0.72, 12, "antique_gold", smooth_sides=False, bevel_caps=0.06)

    # Lower welcoming double walnut & amber stained-glass entry arch on -Y
    b.add_box((0.0, -6.9, 3.8), (5.2, 1.8, 4.4), "dark_timber_walnut", bevel=0.08)
    d_xf = Matrix.Translation((0.0, -7.84, 1.62))
    b.add_arched_window(d_xf, 3.8, 4.0, 0.70, "stained_glass_amber", "antique_gold", arch_segs=6, mullions=True)
    for sx in (-1, 1):
        b.add_banner(sx * 2.5, -7.9, 5.4, 1.1, 2.8, yaw=0.0)

    # Tall Arched Amber Stained-Glass Windows all around the upper salon!
    for k in range(10):
        ang = (2.0 * math.pi * k) / 10.0
        wx, wy = 6.65 * math.cos(ang), 6.65 * math.sin(ang)
        w_xf = Matrix.Translation((wx, wy, 8.35)) @ Euler((0, 0, ang + math.pi * 0.5), "XYZ").to_matrix().to_4x4()
        b.add_arched_window(w_xf, 2.25, 3.9, 0.55, "stained_glass_amber", "antique_gold", arch_segs=6, mullions=True)

    # Grand Ribbed Forged-Brass & Slate-Bronze Domed Cupola (Z=13.2..19.8m)
    b.add_ribbed_dome((0, 0, 13.2), 6.9, 6.7, 18, 12, "forged_brass", "antique_gold", ogive=True, z_rings=7)
    # 6 warm eyebrow dormer lanterns around dome base
    for k in range(6):
        ang = (2.0 * math.pi * k) / 6.0 + math.pi / 6.0
        dx, dy = 6.2 * math.cos(ang), 6.2 * math.sin(ang)
        d_xf = Matrix.Translation((dx, dy, 13.65)) @ Euler((0, 0, ang + math.pi * 0.5), "XYZ").to_matrix().to_4x4()
        b.add_arched_window(d_xf, 1.45, 1.8, 0.65, "stained_glass_amber", "antique_gold", arch_segs=4, mullions=False)

    # Brass Observatory Lantern Cupola & Celestial Weathervane (Z=19.6..23.5m)
    b.add_frustum((0, 0, 19.4), 1.95, 1.75, 0.55, 10, "antique_gold", smooth_sides=False)
    b.add_frustum((0, 0, 19.95), 1.12, 1.05, 1.95, 8, "stained_glass_amber", smooth_sides=False)
    for k in range(6):
        a = k * (math.pi / 3.0)
        b.add_frustum((1.48 * math.cos(a), 1.48 * math.sin(a), 19.95), 0.12, 0.11, 1.95, 6, "forged_brass", smooth_sides=True)
    b.add_ribbed_dome((0, 0, 21.85), 1.65, 1.15, 10, 6, "roof_slate_bronze", "antique_gold", ogive=False, z_rings=4)
    b.add_frustum((0, 0, 22.95), 0.14, 0.0, 0.55, 6, "antique_gold", smooth_sides=False)

    # Ornate Flanking Brass Hearth Chimney (prominently visible from front 3/4 view!)
    chx, chy = 6.65, -2.6
    b.add_box((chx, chy, 3.2), (2.4, 2.4, 3.4), "obsidian_masonry", bevel=0.10)
    # Glowing amber hearth ember grate
    b.add_box((chx + 0.15, chy - 1.18, 2.7), (1.3, 0.25, 1.3), "stained_glass_amber")
    b.add_frustum((chx, chy, 4.9), 1.15, 0.85, 11.4, 8, "forged_brass", rot_z=math.pi / 8, smooth_sides=False)
    for rz in (8.2, 11.6, 14.8):
        b.add_frustum((chx, chy, rz), 1.05, 1.05, 0.42, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)
    b.add_frustum((chx, chy, 16.3), 0.88, 1.25, 0.95, 8, "antique_gold", rot_z=math.pi / 8, smooth_sides=False)
    b.add_frustum((chx, chy, 17.25), 1.15, 0.0, 0.72, 8, "roof_slate_bronze", rot_z=math.pi / 8, smooth_sides=False)

    return b.finalize()


# ---------------------------------------------------------------------------
# 7. tech_apothecary_aether_cauldron (2.25 x 2.25 x 2.35 m) — NEW
# ---------------------------------------------------------------------------
def build_apothecary_cauldron():
    b = ArchBuilder("tech_apothecary_aether_cauldron", uv_meters=1.6)

    # Beveled octagonal obsidian base plinth with gold rim & cyan rune inlay
    b.add_frustum((0, 0, 0.0), 1.06, 1.00, 0.14, 8, "obsidian_masonry", rot_z=math.pi / 8, smooth_sides=False, bevel_caps=0.02)
    b.add_torus_ring((0, 0, 0.14), 0.98, 0.032, 16, 6, "antique_gold", smooth=False)
    b.add_torus_ring((0, 0, 0.15), 0.72, 0.022, 16, 6, "alembic_emerald", smooth=False)

    # Central glowing stabilizer crystal suspended below cauldron
    b.add_crystal((0, 0, 0.28), 0.17, 0.56, 6, "aether_crystal_cyan", double_ended=True)
    b.add_torus_ring((0, 0, 0.56), 0.62, 0.045, 18, 6, "forged_brass", smooth=True)

    # 3 Ornate Curved Scrolled Forged-Brass Tripod Legs
    for k in range(3):
        a = k * (2.0 * math.pi / 3.0) - math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            (0.84 * ca, 0.84 * sa, 0.14),
            (0.76 * ca, 0.76 * sa, 0.42),
            (0.62 * ca, 0.62 * sa, 0.58),
            (0.82 * ca, 0.82 * sa, 0.96),
            (0.76 * ca, 0.76 * sa, 1.24),
        ]
        b.add_swept_tube(pts, [0.10, 0.075, 0.068, 0.085, 0.065], 8, "forged_brass", smooth=True)
        # Claw foot pad & bracing strut to central ring
        b.add_frustum((0.84 * ca, 0.84 * sa, 0.13), 0.14, 0.10, 0.08, 6, "antique_gold", smooth_sides=False)
        b.add_swept_tube([(0.62 * ca, 0.62 * sa, 0.56), (0.18 * ca, 0.18 * sa, 0.56)], 0.032, 6, "antique_gold", smooth=True)

    # Faceted Glowing Cyan-Emerald Alembic Basin (Z=0.80..1.52m)
    prof = [
        (0.0, 0.78), (0.42, 0.82), (0.72, 1.00), (0.80, 1.26), (0.70, 1.44), (0.82, 1.50), (0.66, 1.50), (0.62, 1.38), (0.0, 1.36)
    ]
    b.add_lathe((0, 0, 0.0), prof, 12, "forged_brass", smooth=False, uv_scale=1.6, cap_ends=False)
    # Beveled gold rim lip
    b.add_torus_ring((0, 0, 1.49), 0.76, 0.062, 18, 6, "antique_gold", smooth=False)
    # Swirling luminous emerald-cyan alembic fluid surface with crystal dome ripple
    b.add_lathe((0, 0, 1.39), [(0.65, 0.0), (0.46, 0.09), (0.24, 0.04), (0.0, 0.14)], 12, "alembic_emerald", smooth=False, uv_scale=1.4, cap_ends=False)

    # Sculpted swirling rune bands orbiting the basin waist & upper alembic ring
    b.add_torus_ring((0, 0, 1.18), 0.84, 0.038, 20, 6, "alembic_emerald", rot_euler=(0.18, 0.0, 0.0), smooth=False)
    b.add_torus_ring((0, 0, 1.22), 0.89, 0.026, 20, 6, "antique_gold", rot_euler=(-0.22, 0.14, 0.0), smooth=False)

    # 3 Swan-Neck Alembic Condenser Coils with Glowing Mini Potion Vials!
    vial_mats = ["aether_crystal_cyan", "stained_glass_amber", "stained_glass_cosmic"]
    for k in range(3):
        a = k * (2.0 * math.pi / 3.0) + math.pi / 6.0
        ca, sa = math.cos(a), math.sin(a)
        pipe = [
            (0.66 * ca, 0.66 * sa, 1.46),
            (0.86 * ca, 0.86 * sa, 1.72),
            (1.00 * ca, 1.00 * sa, 1.54),
            (1.00 * ca, 1.00 * sa, 1.32),
        ]
        b.add_swept_tube(pipe, 0.028, 6, "antique_gold", smooth=True)
        # Mini hanging glass vial
        vx, vy = 1.00 * ca, 1.00 * sa
        b.add_frustum((vx, vy, 1.10), 0.06, 0.095, 0.16, 8, vial_mats[k], smooth_sides=True)
        b.add_frustum((vx, vy, 1.26), 0.095, 0.04, 0.06, 8, vial_mats[k], smooth_sides=True)
        b.add_torus_ring((vx, vy, 1.24), 0.095, 0.015, 10, 4, "forged_brass", smooth=True)

    # Overhead hovering distillation prism halo reaching 2.35m
    b.add_torus_ring((0, 0, 1.98), 0.44, 0.026, 20, 6, "antique_gold", rot_euler=(0.45, 0.25, 0.0), smooth=False)
    b.add_torus_ring((0, 0, 1.98), 0.34, 0.020, 18, 6, "alembic_emerald", rot_euler=(-0.50, -0.35, 0.0), smooth=False)
    b.add_crystal((0, 0, 1.75), 0.14, 0.56, 6, "alembic_emerald", double_ended=True)

    return b.finalize()


# ---------------------------------------------------------------------------
# 8. tech_quantum_vault_terminal (2.30 x 1.70 x 2.55 m) — NEW
# ---------------------------------------------------------------------------
def build_quantum_vault_terminal():
    b = ArchBuilder("tech_quantum_vault_terminal", uv_meters=1.6)

    # Stepped hexagonal obsidian plinth with corner gold collar & fitted cyan rim band
    b.add_frustum((0, 0, 0.0), 1.08, 1.02, 0.14, 6, "obsidian_masonry", smooth_sides=False, bevel_caps=0.025, scale_xy=(1.0, 0.78))
    b.add_frustum((0, 0, 0.14), 0.94, 0.90, 0.08, 6, "antique_gold", smooth_sides=False, scale_xy=(1.0, 0.78))
    b.add_frustum((0, 0, 0.19), 0.92, 0.92, 0.028, 6, "aether_crystal_cyan", smooth_sides=False, scale_xy=(1.0, 0.78))
    b.add_frustum((0, 0, 0.22), 0.88, 0.86, 0.035, 6, "obsidian_armor", smooth_sides=False, scale_xy=(1.0, 0.78))

    # Armored obsidian lectern pedestal
    b.add_box((0.0, 0.10, 0.68), (0.86, 0.56, 0.92), "obsidian_armor", bevel=0.04)
    # Recessed cyan security conduit strips on front pedestal face
    for sx in (-0.28, 0.0, 0.28):
        b.add_box((sx, -0.19, 0.66), (0.05, 0.04, 0.70), "aether_crystal_cyan")

    # Flared gold side-wing shield fins
    for sx in (-1, 1):
        xf = Matrix.Translation((sx * 0.52, 0.06, 0.22)) @ Euler((0, 0, math.pi * 0.5), "XYZ").to_matrix().to_4x4()
        w_pts = [(-0.34, 0.0), (0.28, 0.0), (0.42, 0.72), (0.12, 1.08), (-0.42, 0.86)]
        b.add_extruded_poly_local(w_pts, 0.10, xf, "antique_gold", smooth=False, uv_scale=1.5, bevel=0.02)

    # Slanted console deck & glowing cyan holo-ticker screen tilted toward player (-Y)
    deck_xf = Matrix.Translation((0.0, -0.05, 1.18)) @ Euler((math.radians(32), 0, 0), "XYZ").to_matrix().to_4x4()
    b.add_box((0.0, -0.05, 1.16), (1.36, 0.74, 0.14), "obsidian_armor", rot_euler=(math.radians(32), 0, 0), bevel=0.03)
    b.add_box((0.0, -0.07, 1.23), (1.18, 0.58, 0.05), "holo_ticker_cyan", rot_euler=(math.radians(32), 0, 0))
    # Physical gold bezel frame around screen
    for sy in (-0.34, 0.34):
        p = deck_xf @ Vector((0.0, sy, 0.06))
        b.add_box(p, (1.42, 0.07, 0.08), "antique_gold", rot_euler=(math.radians(32), 0, 0), bevel=0.01)

    # Smooth arched back projector frame anchored firmly INTO the side gold shield fins & rear pedestal!
    for sx in (-1, 1):
        arch = []
        for si in range(9):
            t = si / 8.0
            ang = t * math.pi * 0.48
            # Anchors cleanly at (sx*0.52, 0.24, 0.90) inside side wing, bows gently out to 0.72, converges at apex!
            ax = sx * (0.50 * math.cos(ang) + 0.24 * math.sin(t * math.pi) + 0.10 * (1.0 - t))
            ay = 0.24 + 0.08 * math.sin(t * math.pi)
            az = 0.90 + 1.58 * math.sin(ang)
            arch.append((ax, ay, az))
        radii = [0.095 - 0.042 * (si / 8.0) for si in range(9)]
        b.add_swept_tube(arch, radii, 8, "obsidian_armor", smooth=True)
        b.add_swept_tube([(p[0] * 0.94, p[1] - 0.045, p[2]) for p in arch], 0.024, 6, "antique_gold", smooth=True)
    b.add_box((0.0, 0.26, 2.48), (0.44, 0.18, 0.11), "antique_gold", bevel=0.02)
    b.add_frustum((0.0, 0.26, 2.38), 0.12, 0.06, 0.10, 6, "aether_crystal_cyan", smooth_sides=False)

    # Glowing Cyan Holographic Prism Ring + Core Diamond (Z=1.82m)
    b.add_torus_ring((0.0, 0.04, 1.84), 0.48, 0.028, 22, 6, "aether_crystal_cyan", rot_euler=(0.35, 0.18, 0.0), smooth=False)
    b.add_torus_ring((0.0, 0.04, 1.84), 0.38, 0.022, 20, 6, "antique_gold", rot_euler=(-0.48, -0.32, 0.0), smooth=False)
    b.add_crystal((0.0, 0.04, 1.60), 0.14, 0.48, 6, "aether_crystal_cyan", double_ended=True)

    # Floating Luminous Key Glyph Tablets in crisp curved arc above console!
    for i in range(5):
        t = (i - 2) / 2.0
        gx = t * 0.56
        gy = -0.26 + abs(t) * 0.14
        gz = 1.46 + (1.0 - abs(t)) * 0.14
        yaw = -t * 0.35
        b.add_box((gx, gy, gz), (0.19, 0.025, 0.13), "holo_ticker_cyan", rot_euler=(0.25, 0.0, yaw))
        b.add_box((gx, gy + 0.01, gz - 0.07), (0.20, 0.03, 0.02), "antique_gold", rot_euler=(0.25, 0.0, yaw))

    return b.finalize()


# ---------------------------------------------------------------------------
# Export FBX (native -Y front -> Unity +Z forward via bake_space_transform=True)
# ---------------------------------------------------------------------------
def export_unity_fbx(obj, out_fbx_path, preserve_existing_meta=False):
    os.makedirs(os.path.dirname(out_fbx_path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=out_fbx_path,
        use_selection=True,
        object_types={"MESH"},
        bake_space_transform=True,
        apply_scale_options="FBX_SCALE_ALL",
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="STRIP",
        embed_textures=False,
    )
    meta_path = out_fbx_path + ".meta"
    if preserve_existing_meta:
        g = read_existing_meta_guid(meta_path)
        assert g, f"Expected existing meta GUID to preserve at {meta_path}"
        return g
    return write_fbx_meta_new(out_fbx_path)


# ---------------------------------------------------------------------------
# Cycles CPU (use_denoising=False, AgX) 8-panel QA Sheet Renderer
# ---------------------------------------------------------------------------
def render_qa_tile(obj, stats, out_png, res=(560, 420)):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = 14
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.render.resolution_x = res[0]
    scene.render.resolution_y = res[1]
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = out_png

    # Color management AgX
    try:
        scene.view_settings.view_transform = "AgX"
        scene.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        scene.view_settings.view_transform = "Filmic"
    scene.view_settings.exposure = 0.45

    # Atmospheric cosmic twilight studio world
    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    w_nt = world.node_tree
    bg = w_nt.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.075, 0.115, 0.195, 1.0)
    bg.inputs["Strength"].default_value = 1.45

    bmin = Vector(stats["bounds"]["min"])
    bmax = Vector(stats["bounds"]["max"])
    center = (bmin + bmax) * 0.5
    size = bmax - bmin
    radius = max(size.x, size.y, size.z) * 0.55

    # Ground disc scaled to asset
    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=max(radius * 4.5, 4.0), fill_type="NGON", location=(center.x, center.y, -0.01))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QAFloor")
    fmat.use_nodes = True
    bsdf = fmat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.095, 0.118, 0.172, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.52
    bsdf.inputs["Metallic"].default_value = 0.22
    floor.data.materials.append(fmat)

    # 3-Point Key (warm gold sun) + Cool Fill + Cyan Rim lights
    key_data = bpy.data.lights.new("Key", type="SUN")
    key_data.energy = 3.8
    key_data.color = (1.0, 0.93, 0.80)
    key_data.angle = math.radians(4.5)
    key_obj = bpy.data.objects.new("Key", key_data)
    bpy.context.collection.objects.link(key_obj)
    key_obj.rotation_euler = (math.radians(56), 0, math.radians(-18))

    fill_data = bpy.data.lights.new("Fill", type="AREA")
    fill_data.energy = 420.0 * (radius * radius) * 0.04
    fill_data.size = radius * 3.4
    fill_data.color = (0.62, 0.82, 1.0)
    fill_obj = bpy.data.objects.new("Fill", fill_data)
    bpy.context.collection.objects.link(fill_obj)
    fill_obj.location = (center.x + radius * 2.4, center.y - radius * 2.2, center.z + radius * 1.2)
    direction = center - fill_obj.location
    fill_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    rim_data = bpy.data.lights.new("Rim", type="AREA")
    rim_data.energy = 380.0 * (radius * radius) * 0.04
    rim_data.size = radius * 2.5
    rim_data.color = (0.38, 0.94, 1.0)
    rim_obj = bpy.data.objects.new("Rim", rim_data)
    bpy.context.collection.objects.link(rim_obj)
    rim_obj.location = (center.x - radius * 2.4, center.y + radius * 2.2, center.z + radius * 1.7)
    rim_obj.rotation_euler = (center - rim_obj.location).to_track_quat("-Z", "Y").to_euler()

    # Heroic 3/4 Front Camera tightly framing the -Y front facade!
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 38.0
    cam_data.clip_end = 1000.0
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    dist = max(size.x, size.y, size.z) * 1.78
    az = math.radians(33.0)  # 3/4 view from front-right (-Y, +X)
    el = math.radians(16.0)
    target = Vector((center.x, center.y, center.z * 0.97))
    cam_obj.location = target + Vector((
        dist * math.cos(el) * math.sin(az),
        -dist * math.cos(el) * math.cos(az),
        dist * math.sin(el),
    ))
    cam_obj.rotation_euler = (target - cam_obj.location).to_track_quat("-Z", "Y").to_euler()

    bpy.ops.render.render(write_still=True)

    # Cleanup temp lights/cam/floor
    for o in (floor, key_obj, fill_obj, rim_obj, cam_obj):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.worlds.remove(world, do_unlink=True)


def stitch_qa_sheet(tiles_meta, out_path):
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    tw, th = 640, 480
    cols, rows = 4, 2
    header_h = 56
    sheet = Image.new("RGB", (tw * cols, th * rows + header_h), (12, 16, 26))
    draw = ImageDraw.Draw(sheet)
    try:
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_title = font_lbl = font_sub = ImageFont.load_default()

    draw.text((22, 16), "AUREA-NEXO ONDA 3 — AAA HERO ARCHITECTURE & TECH PROPS QA (Cycles CPU · AgX)", fill=(235, 200, 120), font=font_title)

    for idx, info in enumerate(tiles_meta):
        if idx >= cols * rows:
            break
        cx = (idx % cols) * tw
        cy = header_h + (idx // cols) * th
        if os.path.isfile(info["png"]):
            tile = Image.open(info["png"]).convert("RGB").resize((tw, th), Image.LANCZOS)
            sheet.paste(tile, (cx, cy))
        # Crisp caption strip
        draw.rectangle([cx + 8, cy + th - 52, cx + tw - 8, cy + th - 8], fill=(10, 14, 22))
        draw.rectangle([cx + 8, cy + th - 52, cx + tw - 8, cy + th - 8], outline=(210, 170, 90), width=1)
        tag = "[REBUILD]" if info["rebuilt"] else "[NEW]"
        draw.text((cx + 16, cy + th - 47), f"{info['name']}  {tag}", fill=(242, 210, 130), font=font_lbl)
        sz = info["stats"]["bounds"]["size"]
        draw.text(
            (cx + 16, cy + th - 27),
            f"{info['stats']['tris']} tris · {info['stats']['verts']} verts · {sz[0]:.1f}x{sz[1]:.1f}x{sz[2]:.1f}m",
            fill=(150, 220, 240),
            font=font_sub,
        )

    sheet.save(out_path, format="PNG")
    print(f"[QA] Saved 8-panel QA sheet -> {out_path}")


# ---------------------------------------------------------------------------
# Main Runner
# ---------------------------------------------------------------------------
ASSETS = [
    ("building_conclave_citadel_north", MODELS_BUILDINGS_DIR, build_conclave_citadel, True),
    ("building_hydro_aether_forge", MODELS_BUILDINGS_DIR, build_hydro_aether_forge, True),
    ("building_grand_emporium_hall", MODELS_BUILDINGS_DIR, build_grand_emporium, False),
    ("building_quantum_bank_vault", MODELS_BUILDINGS_DIR, build_quantum_bank, False),
    ("building_prismatic_exchange_spire", MODELS_BUILDINGS_DIR, build_prismatic_exchange, False),
    ("building_imperial_tavern_salon", MODELS_BUILDINGS_DIR, build_imperial_tavern, False),
    ("tech_apothecary_aether_cauldron", MODELS_TECH_DIR, build_apothecary_cauldron, False),
    ("tech_quantum_vault_terminal", MODELS_TECH_DIR, build_quantum_vault_terminal, False),
]


def main():
    load_existing_guids()
    generate_hero_textures()

    all_manifest_entries = []
    report = []
    tiles_meta = []
    tile_dir = "/tmp/hero_arch_qa_tiles"
    os.makedirs(tile_dir, exist_ok=True)

    for name, out_dir, builder_fn, rebuilt in ASSETS:
        if ONLY_ASSETS and name not in ONLY_ASSETS:
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        print(f"[BUILD] {name} ...")
        obj, stats = builder_fn()
        fbx_path = os.path.join(out_dir, f"{name}.fbx")
        guid = export_unity_fbx(obj, fbx_path, preserve_existing_meta=rebuilt)
        print(
            f"  -> exported {fbx_path} | guid={guid} | tris={stats['tris']} verts={stats['verts']} "
            f"size={stats['bounds']['size']} minZ={stats['bounds']['min'][2]}"
        )
        all_manifest_entries.extend(stats["materials"])
        report.append({
            "assetName": name,
            "rebuilt": rebuilt,
            "fbxPath": os.path.relpath(fbx_path, REPO_ROOT),
            "guid": guid,
            "verts": stats["verts"],
            "tris": stats["tris"],
            "bounds": stats["bounds"],
            "materialCount": len(stats["materials"]),
        })

        tile_png = os.path.join(tile_dir, f"{name}.png")
        if not SKIP_RENDER:
            render_qa_tile(obj, stats, tile_png)
        tiles_meta.append({"name": name, "rebuilt": rebuilt, "stats": stats, "png": tile_png})

    if not ONLY_ASSETS:
        with open(MANIFEST_OUT_PATH, "w", encoding="utf-8") as f:
            json.dump({"assets": report, "manifestEntries": all_manifest_entries}, f, indent=2)
        print(f"[MANIFEST] Saved verified JSON entries -> {MANIFEST_OUT_PATH} ({len(all_manifest_entries)} material slots)")

    if not SKIP_RENDER and tiles_meta:
        stitch_qa_sheet(tiles_meta, QA_SHEET_PATH)


if __name__ == "__main__":
    main()
