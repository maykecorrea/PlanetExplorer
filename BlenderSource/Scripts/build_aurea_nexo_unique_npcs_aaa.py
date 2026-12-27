"""
Build 6 distinct AAA stylized-realistic NPC 3D models for Áurea-Nexo (Onda 3 - Pass 2 AAA):
  1. npc_archon_banker
  2. npc_prismatic_broker
  3. npc_aether_apothecary
  4. npc_star_tavern_keeper
  5. npc_citadel_sentinel
  6. npc_guild_contractor

Outputs:
  - Game/Assets/Resources/Models/AureaNexo/NPCs/<id>.fbx (+ .fbx.meta unique GUID)
  - Game/Assets/Resources/Textures/AureaNexo/NPCs/<id>_{albedo,normal,emissive}.png (+ .png.meta unique GUIDs)
  - Cycles CPU (use_denoising=False, AgX) 3-row QA lineup sheet (Front + 3/4 + Close-up Portraits)

Usage:
  blender --background --python BlenderSource/Scripts/build_aurea_nexo_unique_npcs_aaa.py
"""

import json
import math
import os
import uuid
import numpy as np
from PIL import Image, ImageDraw

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_MODELS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "AureaNexo", "NPCs")
OUT_TEX_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "AureaNexo", "NPCs")
ASSETS_DIR = os.path.join(REPO_ROOT, "Game", "Assets")
QA_OUTPUT_PATH = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/aurea_npcs_6_qa.png"

TEX_SIZE = 1024

# ---------------------------------------------------------------------------
# UV ATLAS REGIONS (PIL pixel coords x0,y0,x1,y1 in 1024x1024, y=0 is top)
#   NOTE: Pure fabric panels contain NO hard horizontal stripe so sleeves/legs
#         never show accidental bands; ornate gold hems live in `hem_border`.
# ---------------------------------------------------------------------------
ATLAS = {
    "fabric_main": (0, 0, 512, 416),       # seamless brocade / wool / velvet
    "hem_border":  (0, 416, 512, 512),     # ornate imperial chevron/filigree gold hem
    "fabric_sec":  (512, 0, 768, 416),     # secondary contrasting weave
    "hem_sec":     (512, 416, 768, 512),   # secondary subtle trim band
    "metal_gold":  (768, 0, 1024, 256),    # brushed antique gold / brass / bronze
    "metal_dark":  (768, 256, 1024, 512),  # obsidian / gunmetal armor plate w/ filigree
    "skin":        (0, 512, 256, 768),     # warm realistic skin w/ contour & blush
    "eye":         (256, 512, 384, 640),   # crisp sclera + detailed iris + pupil + catchlight
    "lips":        (256, 640, 384, 704),   # warm lip tone
    "brow":        (256, 704, 384, 768),   # brow/lash shade
    "leather":     (384, 512, 576, 768),   # pebbled supple leather w/ stitching
    "hair":        (576, 512, 768, 768),   # fine silky anisotropic hair strands
    "emissive_a":  (768, 512, 896, 768),   # primary glow (cyan)
    "emissive_b":  (896, 512, 1024, 768),  # secondary glow (amber / magenta)
    "detail_hero": (0, 768, 512, 1024),    # hero emblem / ledger / ticker / compass
    "steel_blade": (512, 768, 1024, 896),  # cold gleaming brushed blade steel
    "crimson_acc": (512, 896, 1024, 1024), # deep heraldic crimson/accent silk
}


def uv_box(region_name, pad=6.0):
    x0, y0, x1, y1 = ATLAS[region_name]
    u0 = (x0 + pad) / TEX_SIZE
    u1 = (x1 - pad) / TEX_SIZE
    v0 = 1.0 - (y1 - pad) / TEX_SIZE
    v1 = 1.0 - (y0 + pad) / TEX_SIZE
    return (u0, v0, u1, v1)


def lerp(a, b, t):
    return a + (b - a) * t


def smoothstep(edge0, edge1, x):
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0 + 1e-8)))
    return t * t * (3.0 - 2.0 * t)


# ---------------------------------------------------------------------------
# META & GUID HELPERS
# ---------------------------------------------------------------------------
def collect_existing_guids():
    guids = set()
    for root, _, files in os.walk(ASSETS_DIR):
        for fn in files:
            if fn.endswith(".meta"):
                p = os.path.join(root, fn)
                try:
                    with open(p, "r", encoding="utf-8", errors="ignore") as f:
                        for line in f:
                            if line.startswith("guid:"):
                                guids.add(line.split(":", 1)[1].strip())
                                break
                except OSError:
                    pass
    return guids


def alloc_guid(used_guids):
    while True:
        g = uuid.uuid4().hex
        if g not in used_guids:
            used_guids.add(g)
            return g


def read_existing_guid(meta_path):
    if not os.path.exists(meta_path):
        return None
    with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
        for line in f:
            if line.startswith("guid:"):
                return line.split(":", 1)[1].strip()
    return None


def write_fbx_meta(fbx_path, used_guids):
    meta_path = fbx_path + ".meta"
    guid = read_existing_guid(meta_path) or alloc_guid(used_guids)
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
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(content)
    return guid


def write_png_meta(png_path, used_guids, is_normal=False):
    meta_path = png_path + ".meta"
    guid = read_existing_guid(meta_path) or alloc_guid(used_guids)
    srgb = 0 if is_normal else 1
    linear = 1 if is_normal else 0
    tex_type = 1 if is_normal else 0
    content = f"""fileFormatVersion: 2
guid: {guid}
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
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(content)
    return guid


# ---------------------------------------------------------------------------
# PROCEDURAL 1024x1024 PBR TEXTURE AUTHORING (ALBEDO + NORMAL + EMISSIVE)
# ---------------------------------------------------------------------------
def _tileable_fbm(h, w, freqs=(4, 8, 16, 32), seed=0):
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 1.0
    amp_sum = 0.0
    for f in freqs:
        gh = max(2, f)
        gw = max(2, int(f * w / h))
        grid = rng.random((gh, gw), dtype=np.float32)
        im = Image.fromarray((grid * 255).astype(np.uint8), mode="L").resize((w, h), resample=Image.BICUBIC)
        acc += (np.asarray(im, dtype=np.float32) / 255.0) * amp
        amp_sum += amp
        amp *= 0.5
    return acc / amp_sum


def _height_to_normal(height_01, strength=2.6):
    dx = np.zeros_like(height_01)
    dy = np.zeros_like(height_01)
    dx[:, 1:-1] = (height_01[:, 2:] - height_01[:, :-2]) * 0.5
    dy[1:-1, :] = (height_01[2:, :] - height_01[:-2, :]) * 0.5
    nx = -dx * strength
    ny = dy * strength
    nz = np.ones_like(height_01)
    length = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-8
    rgb = np.stack([(nx / length) * 0.5 + 0.5, (ny / length) * 0.5 + 0.5, (nz / length) * 0.5 + 0.5], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def _c(hex_or_rgb):
    if isinstance(hex_or_rgb, str):
        h = hex_or_rgb.lstrip("#")
        return np.array([int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)], dtype=np.float32)
    return np.array(hex_or_rgb, dtype=np.float32)


def generate_npc_textures(spec):
    os.makedirs(OUT_TEX_DIR, exist_ok=True)
    name = spec["id"]
    seed = spec["seed"]

    albedo = np.zeros((TEX_SIZE, TEX_SIZE, 3), dtype=np.float32)
    height = np.full((TEX_SIZE, TEX_SIZE), 0.5, dtype=np.float32)
    emissive = np.zeros((TEX_SIZE, TEX_SIZE, 3), dtype=np.float32)

    pal = spec["palette"]
    c_fab1 = _c(pal["fabric_main"])
    c_fab1_alt = _c(pal["fabric_main_alt"])
    c_fab2 = _c(pal["fabric_sec"])
    c_fab2_alt = _c(pal["fabric_sec_alt"])
    c_gold = _c(pal["metal_gold"])
    c_dark_m = _c(pal["metal_dark"])
    c_skin = _c(pal["skin"])
    c_skin_sh = _c(pal["skin_shadow"])
    c_iris = _c(pal["iris"])
    c_lip = _c(pal["lip"])
    c_leather = _c(pal["leather"])
    c_hair = _c(pal["hair"])
    c_hair_hi = _c(pal["hair_hi"])
    c_em_a = _c(pal["emissive_a"])
    c_em_b = _c(pal["emissive_b"])
    c_accent = _c(pal["detail_accent"])

    # 1) PURE FABRIC MAIN (0,0,512,416) - seamless jacquard brocade + soft drapery folds (NO chunky stripe!)
    x0, y0, x1, y1 = ATLAS["fabric_main"]
    fh, fw = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:fh, 0:fw].astype(np.float32)
    u, v = xx / fw, yy / fh
    n1 = _tileable_fbm(fh, fw, (6, 12, 24, 48), seed + 1)
    weave = 0.5 + 0.25 * np.sin(xx * 1.1) * np.cos(yy * 1.1) + 0.25 * np.sin((xx + yy) * 0.6)
    du = np.abs(((u * 10.0) % 1.0) - 0.5)
    dv = np.abs(((v * 8.0) % 1.0) - 0.5)
    brocade = np.clip(1.0 - np.abs((du + dv) - 0.34) * 26.0, 0.0, 1.0) * 0.52
    inner_dia = np.clip(1.0 - np.abs((du + dv) - 0.16) * 32.0, 0.0, 1.0) * 0.28
    folds = 0.90 + 0.10 * np.sin(u * math.pi * 10.0 + n1 * 1.8)
    base = (c_fab1[None, None, :] * (1.0 - 0.22 * n1[:, :, None])
            + c_fab1_alt[None, None, :] * (0.22 * n1[:, :, None] + brocade[:, :, None] * 0.42 + inner_dia[:, :, None] * 0.35))
    base *= folds[:, :, None] * (0.95 + 0.07 * weave[:, :, None])
    albedo[y0:y1, x0:x1] = base
    height[y0:y1, x0:x1] = 0.49 + 0.07 * weave + 0.08 * brocade + 0.04 * n1

    # 1b) HEM BORDER (0,416,512,512) - ornate imperial Anunnaki chevron & filigree gold embroidery
    x0, y0, x1, y1 = ATLAS["hem_border"]
    bh, bw = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:bh, 0:bw].astype(np.float32)
    u, v = xx / bw, yy / bh
    nb = _tileable_fbm(bh, bw, (6, 24), seed + 21)
    hbg = c_fab1[None, None, :] * (0.82 + 0.18 * nb[:, :, None])
    thin_top = ((v > 0.10) & (v < 0.16)).astype(np.float32)
    thin_bot = ((v > 0.80) & (v < 0.90)).astype(np.float32)
    # Intricate diamond-chevron lattice between 0.24..0.72
    px = (u * 14.0) % 1.0
    py = (v - 0.24) / 0.48
    in_band = (v >= 0.24) & (v <= 0.72)
    chevron = np.abs(py - np.abs(px * 2.0 - 1.0))
    lat = (in_band & ((chevron < 0.18) | (np.abs((1.0 - py) - np.abs(px * 2.0 - 1.0)) < 0.14))).astype(np.float32)
    pip = (in_band & (np.abs(px - 0.5) < 0.10) & (np.abs(py - 0.5) < 0.16)).astype(np.float32)
    gold_m = np.clip(thin_top + thin_bot + lat * 0.92 + pip, 0.0, 1.0)
    hcol = hbg * (1.0 - gold_m[:, :, None]) + c_gold[None, None, :] * (0.86 + 0.24 * nb[:, :, None]) * gold_m[:, :, None]
    albedo[y0:y1, x0:x1] = hcol
    height[y0:y1, x0:x1] = 0.48 + 0.28 * gold_m + 0.04 * nb

    # 2) FABRIC SEC (512,0,768,416) - fine herringbone contrasting weave
    x0, y0, x1, y1 = ATLAS["fabric_sec"]
    sh, sw = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:sh, 0:sw].astype(np.float32)
    u, v = xx / sw, yy / sh
    n2 = _tileable_fbm(sh, sw, (6, 12, 24, 48), seed + 2)
    herr = 0.5 + 0.5 * np.sin((xx * 0.95 + np.abs((yy % 14) - 7) * 1.15))
    folds2 = 0.91 + 0.09 * np.sin(u * math.pi * 8.0 + n2 * 1.4)
    sec = (c_fab2[None, None, :] * (0.88 + 0.16 * n2[:, :, None]) + c_fab2_alt[None, None, :] * (0.18 * herr[:, :, None])) * folds2[:, :, None]
    albedo[y0:y1, x0:x1] = sec
    height[y0:y1, x0:x1] = 0.49 + 0.06 * herr + 0.04 * n2

    # 2b) HEM SEC (512,416,768,512) - secondary fine double-line gold trim
    x0, y0, x1, y1 = ATLAS["hem_sec"]
    hh, hw = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:hh, 0:hw].astype(np.float32)
    u, v = xx / hw, yy / hh
    t_mask = (((v > 0.18) & (v < 0.28)) | ((v > 0.66) & (v < 0.86))).astype(np.float32)
    albedo[y0:y1, x0:x1] = c_fab2[None, None, :] * (1.0 - t_mask[:, :, None]) + c_gold[None, None, :] * t_mask[:, :, None]
    height[y0:y1, x0:x1] = 0.48 + 0.24 * t_mask

    # 3) METAL GOLD (768,0,1024,256) - brushed imperial gold/brass/bronze + subtle arabesque
    x0, y0, x1, y1 = ATLAS["metal_gold"]
    mh, mw = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:mh, 0:mw].astype(np.float32)
    u, v = xx / mw, yy / mh
    nm = _tileable_fbm(mh, mw, (8, 16, 32), seed + 3)
    brush = _tileable_fbm(mh, mw, (4, 64), seed + 4)
    brush_h = np.mean(np.stack([brush, np.roll(brush, 3, axis=1), np.roll(brush, 7, axis=1)]), axis=0)
    engrave = np.clip(np.sin(u * math.pi * 12.0) * np.sin(v * math.pi * 8.0), -1, 1)
    groove = (np.abs(engrave) > 0.86).astype(np.float32) * 0.45
    mcol = c_gold[None, None, :] * (0.88 + 0.22 * brush_h[:, :, None] - 0.16 * groove[:, :, None] + 0.08 * nm[:, :, None])
    albedo[y0:y1, x0:x1] = mcol
    height[y0:y1, x0:x1] = 0.56 + 0.08 * brush_h - 0.20 * groove

    # 4) METAL DARK (768,256,1024,512) - brushed obsidian armor w/ fine bevel seam & subtle gold inlay
    x0, y0, x1, y1 = ATLAS["metal_dark"]
    nm2 = _tileable_fbm(mh, mw, (8, 16, 32), seed + 5)
    plate_line = ((np.abs(v - 0.5) < 0.012) | (np.abs(u - 0.5) < 0.012)).astype(np.float32)
    gold_inlay = ((np.abs(v - 0.08) < 0.018) | (np.abs(v - 0.92) < 0.018)).astype(np.float32)
    dm = c_dark_m[None, None, :] * (0.86 + 0.26 * nm2[:, :, None] + 0.14 * brush_h[:, :, None] - 0.24 * plate_line[:, :, None])
    dm = dm * (1.0 - gold_inlay[:, :, None]) + c_gold[None, None, :] * gold_inlay[:, :, None]
    albedo[y0:y1, x0:x1] = dm
    height[y0:y1, x0:x1] = 0.56 + 0.06 * brush_h - 0.26 * plate_line + 0.14 * gold_inlay

    # 5) SKIN (0,512,256,768) - warm stylized-realistic skin + gentle cheek blush & forehead tone
    x0, y0, x1, y1 = ATLAS["skin"]
    kh, kw = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:kh, 0:kw].astype(np.float32)
    u, v = xx / kw, yy / kh
    ns = _tileable_fbm(kh, kw, (6, 12, 24), seed + 6)
    blush = np.exp(-(((u - 0.26) ** 2 + (v - 0.50) ** 2) / 0.032)) + np.exp(-(((u - 0.74) ** 2 + (v - 0.50) ** 2) / 0.032))
    blush = np.clip(blush, 0.0, 1.0) * 0.20
    grad = np.clip((v - 0.60) * 1.3, 0.0, 1.0) * 0.28
    sk = c_skin[None, None, :] * (1.0 - grad[:, :, None]) + c_skin_sh[None, None, :] * grad[:, :, None]
    sk = sk * (0.97 + 0.05 * ns[:, :, None])
    sk += np.array([32.0, -8.0, -10.0], dtype=np.float32)[None, None, :] * blush[:, :, None]
    albedo[y0:y1, x0:x1] = sk
    height[y0:y1, x0:x1] = 0.5 + 0.02 * ns

    # 6) EYE (256,512,384,640) - bright expressive sclera + larger vivid iris + pupil + dual catchlight
    x0, y0, x1, y1 = ATLAS["eye"]
    eh, ew = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:eh, 0:ew].astype(np.float32)
    du = (xx - ew * 0.5) / (ew * 0.5)
    dv = (yy - eh * 0.5) / (eh * 0.5)
    r = np.sqrt(du * du + dv * dv)
    ang = np.arctan2(dv, du)
    sclera = np.array([242.0, 239.0, 235.0], dtype=np.float32)[None, None, :] * (1.0 - 0.16 * np.clip(-dv - 0.2, 0, 1)[:, :, None])
    iris_r = 0.64
    iris_mask = (r < iris_r).astype(np.float32)
    limbal = np.clip((r - 0.50) / 0.14, 0.0, 1.0) * iris_mask
    rays = 0.88 + 0.24 * np.sin(ang * 26.0) * np.clip(r * 1.8, 0.0, 1.0)
    iris_col = c_iris[None, None, :] * rays[:, :, None] * (1.0 - 0.70 * limbal[:, :, None])
    ring_glow = np.exp(-((r - 0.34) ** 2) / 0.015) * 0.52
    iris_col += (np.array([255.0, 255.0, 255.0]) - iris_col) * ring_glow[:, :, None]
    pupil = (r < 0.26).astype(np.float32)
    catch1 = np.exp(-(((du + 0.22) ** 2 + (dv + 0.24) ** 2) / 0.012))
    catch2 = np.exp(-(((du - 0.20) ** 2 + (dv - 0.18) ** 2) / 0.005)) * 0.65
    eye = sclera * (1.0 - iris_mask[:, :, None]) + iris_col * iris_mask[:, :, None]
    eye = eye * (1.0 - pupil[:, :, None]) + np.array([8.0, 8.0, 12.0])[None, None, :] * pupil[:, :, None]
    eye = eye + np.clip(catch1 + catch2, 0.0, 1.0)[:, :, None] * np.array([255.0, 255.0, 255.0])[None, None, :]
    albedo[y0:y1, x0:x1] = eye
    height[y0:y1, x0:x1] = 0.5

    # 7) LIPS & BROW
    x0, y0, x1, y1 = ATLAS["lips"]
    lh, lw = y1 - y0, x1 - x0
    yy, _ = np.mgrid[0:lh, 0:lw].astype(np.float32)
    v = yy / lh
    albedo[y0:y1, x0:x1] = c_lip[None, None, :] * (0.86 + 0.20 * np.sin(v * math.pi)[:, :, None])
    height[y0:y1, x0:x1] = 0.5 + 0.07 * np.sin(v * math.pi)

    x0, y0, x1, y1 = ATLAS["brow"]
    bh, bw = y1 - y0, x1 - x0
    nb = _tileable_fbm(bh, bw, (4, 16), seed + 7)
    albedo[y0:y1, x0:x1] = (c_hair * 0.68)[None, None, :] * (0.85 + 0.25 * nb[:, :, None])
    height[y0:y1, x0:x1] = 0.5 + 0.09 * nb

    # 8) LEATHER (384,512,576,768) - supple pebbled leather w/ fine gold stitching
    x0, y0, x1, y1 = ATLAS["leather"]
    lh, lw = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:lh, 0:lw].astype(np.float32)
    nl = _tileable_fbm(lh, lw, (8, 16, 32, 64), seed + 8)
    pebble = _tileable_fbm(lh, lw, (24, 48), seed + 9)
    stitch = (((yy > 14) & (yy < 18)) | ((yy > lh - 18) & (yy < lh - 14))) & ((xx % 16) < 9)
    le = c_leather[None, None, :] * (0.80 + 0.26 * nl[:, :, None] + 0.10 * pebble[:, :, None])
    le = le * (1.0 - stitch.astype(np.float32)[:, :, None]) + (c_gold * 0.85)[None, None, :] * stitch.astype(np.float32)[:, :, None]
    albedo[y0:y1, x0:x1] = le
    height[y0:y1, x0:x1] = 0.48 + 0.13 * pebble + 0.14 * stitch.astype(np.float32)

    # 9) HAIR (576,512,768,768) - ULTRA-FINE silky directional strands (no zebra stripes!)
    x0, y0, x1, y1 = ATLAS["hair"]
    hh, hw = y1 - y0, x1 - x0
    yy, xx = np.mgrid[0:hh, 0:hw].astype(np.float32)
    u, v = xx / hw, yy / hh
    nh_fine = _tileable_fbm(hh, hw, (4, 64), seed + 10)
    nh_micro = _tileable_fbm(hh, hw, (6, 96), seed + 30)
    strands = 0.52 * nh_fine + 0.48 * nh_micro
    sheen = np.exp(-((v - 0.34) ** 2) / 0.04) * 0.34
    root_ao = 0.72 + 0.28 * np.sin(np.clip(v, 0.0, 1.0) * math.pi * 0.85)
    hr = c_hair[None, None, :] * (0.84 + 0.30 * strands[:, :, None]) + c_hair_hi[None, None, :] * (sheen[:, :, None] * (0.5 + 0.5 * strands[:, :, None]))
    hr *= root_ao[:, :, None]
    albedo[y0:y1, x0:x1] = hr
    height[y0:y1, x0:x1] = 0.48 + 0.18 * strands

    # 10) EMISSIVE A & B
    for rkey, ecol, eseed in [("emissive_a", c_em_a, seed + 11), ("emissive_b", c_em_b, seed + 12)]:
        x0, y0, x1, y1 = ATLAS[rkey]
        eh, ew = y1 - y0, x1 - x0
        yy, xx = np.mgrid[0:eh, 0:ew].astype(np.float32)
        du = (xx - ew * 0.5) / (ew * 0.5)
        dv = (yy - eh * 0.5) / (eh * 0.5)
        dist = np.sqrt(du * du + dv * dv)
        ne = _tileable_fbm(eh, ew, (6, 12, 24), eseed)
        core = np.clip(1.0 - dist * 0.58, 0.28, 1.0)
        vein = np.clip(1.0 - np.abs(ne - 0.5) * 10.0, 0.0, 1.0) * 0.40
        glow = ecol[None, None, :] * (0.68 + 0.60 * core[:, :, None]) + np.array([255.0, 255.0, 255.0])[None, None, :] * (vein[:, :, None] * 0.32 + np.power(core, 3.0)[:, :, None] * 0.38)
        albedo[y0:y1, x0:x1] = np.clip(glow, 0, 255)
        emissive[y0:y1, x0:x1] = np.clip(glow, 0, 255)
        height[y0:y1, x0:x1] = 0.5 + 0.12 * ne

    # 11) DETAIL HERO (0,768,512,1024)
    x0, y0, x1, y1 = ATLAS["detail_hero"]
    dh, dw = y1 - y0, x1 - x0
    dimg = Image.new("RGB", (dw, dh), tuple(int(v) for v in np.clip(c_fab2, 0, 255)))
    ddraw = ImageDraw.Draw(dimg)
    gold_t = tuple(int(v) for v in np.clip(c_gold, 0, 255))
    acc_t = tuple(int(v) for v in np.clip(c_accent, 0, 255))
    ema_t = tuple(int(v) for v in np.clip(c_em_a, 0, 255))

    kind = spec["detail_kind"]
    if kind == "ledger":
        # Rich royal navy-and-gold embossed vault tome cover + cream pages along right edge
        ddraw.rectangle([0, 0, dw, dh], fill=(20, 34, 68))
        ddraw.rectangle([16, 16, dw - 16, dh - 16], outline=gold_t, width=10)
        ddraw.rectangle([38, 38, dw - 38, dh - 38], outline=gold_t, width=4)
        # Ornate gilded corners + central vault-key emblem
        for cx, cy in [(38, 38), (dw - 38, 38), (38, dh - 38), (dw - 38, dh - 38)]:
            ddraw.ellipse([cx - 22, cy - 22, cx + 22, cy + 22], fill=gold_t)
        ddraw.ellipse([dw // 2 - 58, dh // 2 - 58, dw // 2 + 58, dh // 2 + 58], outline=gold_t, width=10)
        ddraw.polygon([(dw // 2, dh // 2 - 38), (dw // 2 + 30, dh // 2), (dw // 2, dh // 2 + 38), (dw // 2 - 30, dh // 2)], fill=ema_t, outline=gold_t)
    elif kind == "prism_grid":
        ddraw.rectangle([0, 0, dw, dh], fill=(10, 24, 38))
        for gx in range(0, dw, 32):
            ddraw.line([gx, 0, gx, dh], fill=(22, 118, 148), width=2)
        for gy in range(0, dh, 32):
            ddraw.line([0, gy, dw, gy], fill=(22, 118, 148), width=2)
        pts = [(22, 206), (92, 166), (156, 186), (220, 112), (295, 138), (370, 68), (445, 92), (492, 34)]
        ddraw.line(pts, fill=ema_t, width=7)
        em_grid = Image.new("RGB", (dw, dh), (0, 0, 0))
        edraw = ImageDraw.Draw(em_grid)
        edraw.line(pts, fill=ema_t, width=7)
        edraw.ellipse([360, 58, 380, 78], fill=(235, 110, 255))
        edraw.ellipse([482, 24, 502, 44], fill=(40, 245, 255))
        emissive[y0:y1, x0:x1] = np.asarray(em_grid, dtype=np.float32)
    elif kind == "botanical":
        ddraw.rectangle([0, 0, dw, dh], fill=(22, 74, 54))
        for i in range(14):
            cx = int(42 + (i * 43) % (dw - 84))
            cy = int(34 + (i * 59) % (dh - 68))
            ddraw.ellipse([cx - 22, cy - 10, cx + 22, cy + 10], fill=(42, 138, 92), outline=gold_t, width=2)
            ddraw.line([cx - 20, cy, cx + 20, cy], fill=(138, 232, 180), width=2)
    elif kind == "tavern_star":
        ddraw.rectangle([0, 0, dw, dh], fill=(120, 82, 34))
        ddraw.rectangle([10, 10, dw - 10, dh - 10], outline=gold_t, width=12)
        cx, cy = dw // 2, dh // 2
        pts = [(cx + (88 if k % 2 == 0 else 36) * math.cos(k * math.pi / 8.0),
                cy + (88 if k % 2 == 0 else 36) * math.sin(k * math.pi / 8.0)) for k in range(16)]
        ddraw.polygon(pts, fill=gold_t, outline=(255, 235, 165))
        ddraw.ellipse([cx - 22, cy - 22, cx + 22, cy + 22], fill=(255, 178, 52))
    elif kind == "sentinel_crest":
        # Centered 8-point imperial starburst compensated horizontally for vertical tabard mapping
        ddraw.rectangle([0, 0, dw, dh], fill=tuple(int(v) for v in np.clip(c_fab2, 0, 255)))
        ddraw.rectangle([12, 12, dw - 12, dh - 12], outline=gold_t, width=14)
        ddraw.rectangle([34, 34, dw - 34, dh - 34], outline=gold_t, width=4)
        cx, cy = dw // 2, dh // 2
        pts = [(cx + (128 if k % 2 == 0 else 50) * math.cos(k * math.pi / 8.0 - math.pi / 2.0),
                cy + (68 if k % 2 == 0 else 28) * math.sin(k * math.pi / 8.0 - math.pi / 2.0)) for k in range(16)]
        ddraw.polygon(pts, fill=gold_t, outline=(255, 238, 178))
        ddraw.ellipse([cx - 34, cy - 20, cx + 34, cy + 20], fill=ema_t, outline=(255, 255, 255), width=4)
    elif kind == "compass_map":
        ddraw.rectangle([0, 0, dw, dh], fill=(228, 210, 174))
        ddraw.rectangle([8, 8, dw - 8, dh - 8], outline=acc_t, width=8)
        cx, cy = dw // 2, dh // 2
        for rad in (92, 76, 36):
            ddraw.ellipse([cx - rad, cy - rad, cx + rad, cy + rad], outline=acc_t, width=4)
        pts = [(cx + (90 if k % 2 == 0 else 28) * math.cos(k * math.pi / 8.0 - math.pi / 2.0),
                cy + (90 if k % 2 == 0 else 28) * math.sin(k * math.pi / 8.0 - math.pi / 2.0)) for k in range(16)]
        ddraw.polygon(pts, fill=gold_t, outline=(90, 56, 26))
        ddraw.ellipse([cx - 14, cy - 14, cx + 14, cy + 14], fill=ema_t)
    darr = np.asarray(dimg, dtype=np.float32)
    albedo[y0:y1, x0:x1] = darr
    height[y0:y1, x0:x1] = 0.5 + 0.14 * (np.mean(darr, axis=-1) / 255.0 - 0.5)

    # 12) STEEL BLADE (512,768,1024,896) - pure cold brushed polished silver steel
    x0, y0, x1, y1 = ATLAS["steel_blade"]
    th, tw = y1 - y0, x1 - x0
    nt = _tileable_fbm(th, tw, (6, 48), seed + 13)
    albedo[y0:y1, x0:x1] = np.array([196.0, 206.0, 220.0])[None, None, :] * (0.86 + 0.24 * nt[:, :, None])
    height[y0:y1, x0:x1] = 0.54 + 0.10 * nt

    # 13) CRIMSON ACCENT (512,896,1024,1024) - rich silk accent w/ subtle gold edge
    x0, y0, x1, y1 = ATLAS["crimson_acc"]
    nt2 = _tileable_fbm(th, tw, (8, 32), seed + 14)
    albedo[y0:y1, x0:x1] = c_accent[None, None, :] * (0.85 + 0.25 * nt2[:, :, None])
    height[y0:y1, x0:x1] = 0.50 + 0.08 * nt2

    alb_u8 = np.clip(albedo, 0, 255).astype(np.uint8)
    nrm_u8 = _height_to_normal(height, strength=3.0)
    emi_u8 = np.clip(emissive, 0, 255).astype(np.uint8)

    alb_path = os.path.join(OUT_TEX_DIR, f"{name}_albedo.png")
    nrm_path = os.path.join(OUT_TEX_DIR, f"{name}_normal.png")
    emi_path = os.path.join(OUT_TEX_DIR, f"{name}_emissive.png")

    Image.fromarray(alb_u8, mode="RGB").save(alb_path, optimize=True)
    Image.fromarray(nrm_u8, mode="RGB").save(nrm_path, optimize=True)
    Image.fromarray(emi_u8, mode="RGB").save(emi_path, optimize=True)
    return alb_path, nrm_path, emi_path


# ---------------------------------------------------------------------------
# BLENDER MATERIALS
# ---------------------------------------------------------------------------
def build_npc_materials(spec, alb_path, nrm_path, emi_path):
    name = spec["id"]
    img_alb = bpy.data.images.load(alb_path, check_existing=True); img_alb.colorspace_settings.name = "sRGB"
    img_nrm = bpy.data.images.load(nrm_path, check_existing=True); img_nrm.colorspace_settings.name = "Non-Color"
    img_emi = bpy.data.images.load(emi_path, check_existing=True); img_emi.colorspace_settings.name = "sRGB"

    def make_mat(mat_name, metallic, smoothness, is_emissive=False, em_str=0.0):
        mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = max(0.06, 1.0 - smoothness)
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.55

        t_alb = nt.nodes.new("ShaderNodeTexImage"); t_alb.image = img_alb
        nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

        t_nrm = nt.nodes.new("ShaderNodeTexImage"); t_nrm.image = img_nrm
        nrm_node = nt.nodes.new("ShaderNodeNormalMap")
        nrm_node.inputs["Strength"].default_value = 0.72 if not is_emissive else 0.30
        nt.links.new(t_nrm.outputs["Color"], nrm_node.inputs["Color"])
        nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

        if is_emissive and em_str > 0.01:
            t_emi = nt.nodes.new("ShaderNodeTexImage"); t_emi.image = img_emi
            nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = em_str

        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        return mat

    mats = [
        make_mat(f"MAT_{name}_fabric",   metallic=0.02, smoothness=0.30),
        make_mat(f"MAT_{name}_skin",     metallic=0.0,  smoothness=0.42),
        make_mat(f"MAT_{name}_metal",    metallic=0.88, smoothness=0.76),
        make_mat(f"MAT_{name}_emissive", metallic=0.12, smoothness=0.88, is_emissive=True, em_str=2.1),
    ]
    if spec.get("extra_armor_mat"):
        mats.append(make_mat(f"MAT_{name}_armor", metallic=0.78, smoothness=0.68))

    mat_meta = [
        {"materialName": f"MAT_{name}_fabric", "originalName": f"MAT_{name}_fabric",
         "albedo": f"Textures/AureaNexo/NPCs/{name}_albedo", "normal": f"Textures/AureaNexo/NPCs/{name}_normal", "emissive": "",
         "baseColor": [1.0, 1.0, 1.0, 1.0], "metallic": 0.02, "smoothness": 0.30,
         "emissionColor": [0.0, 0.0, 0.0], "emissionStrength": 0.0, "assetName": name},
        {"materialName": f"MAT_{name}_skin", "originalName": f"MAT_{name}_skin",
         "albedo": f"Textures/AureaNexo/NPCs/{name}_albedo", "normal": f"Textures/AureaNexo/NPCs/{name}_normal", "emissive": "",
         "baseColor": [1.0, 1.0, 1.0, 1.0], "metallic": 0.0, "smoothness": 0.42,
         "emissionColor": [0.0, 0.0, 0.0], "emissionStrength": 0.0, "assetName": name},
        {"materialName": f"MAT_{name}_metal", "originalName": f"MAT_{name}_metal",
         "albedo": f"Textures/AureaNexo/NPCs/{name}_albedo", "normal": f"Textures/AureaNexo/NPCs/{name}_normal", "emissive": "",
         "baseColor": [1.0, 1.0, 1.0, 1.0], "metallic": 0.88, "smoothness": 0.76,
         "emissionColor": [0.0, 0.0, 0.0], "emissionStrength": 0.0, "assetName": name},
        {"materialName": f"MAT_{name}_emissive", "originalName": f"MAT_{name}_emissive",
         "albedo": f"Textures/AureaNexo/NPCs/{name}_albedo", "normal": f"Textures/AureaNexo/NPCs/{name}_normal",
         "emissive": f"Textures/AureaNexo/NPCs/{name}_emissive",
         "baseColor": [1.0, 1.0, 1.0, 1.0], "metallic": 0.12, "smoothness": 0.88,
         "emissionColor": [1.0, 1.0, 1.0], "emissionStrength": 2.1, "assetName": name},
    ]
    if spec.get("extra_armor_mat"):
        mat_meta.append({
            "materialName": f"MAT_{name}_armor", "originalName": f"MAT_{name}_armor",
            "albedo": f"Textures/AureaNexo/NPCs/{name}_albedo", "normal": f"Textures/AureaNexo/NPCs/{name}_normal", "emissive": "",
            "baseColor": [1.0, 1.0, 1.0, 1.0], "metallic": 0.78, "smoothness": 0.68,
            "emissionColor": [0.0, 0.0, 0.0], "emissionStrength": 0.0, "assetName": name,
        })
    return mats, mat_meta


# ---------------------------------------------------------------------------
# CLEAN BMESH SCULPTING HELPERS
# ---------------------------------------------------------------------------
M_FAB, M_SKIN, M_METAL, M_EMI, M_ARMOR = 0, 1, 2, 3, 4


def add_loft(bm, uv_layer, rings, region, mat_idx, cap_start=True, cap_end=True,
             u_range=(0.0, 1.0), v_range=(0.0, 1.0), smooth=True, pad=6.0, closed_u=True):
    u0, v0, u1, v1 = uv_box(region, pad=pad)
    uu0, uu1 = lerp(u0, u1, u_range[0]), lerp(u0, u1, u_range[1])
    vv0, vv1 = lerp(v0, v1, v_range[0]), lerp(v0, v1, v_range[1])

    nr = len(rings)
    ns = len(rings[0])
    vrings = [[bm.verts.new(Vector(p)) for p in r] for r in rings]
    created_faces = []
    col_count = ns if closed_u else ns - 1
    for ri in range(nr - 1):
        vf0 = vv0 + (vv1 - vv0) * (ri / (nr - 1))
        vf1 = vv0 + (vv1 - vv0) * ((ri + 1) / (nr - 1))
        for si in range(col_count):
            sn = (si + 1) % ns
            uf0 = uu0 + (uu1 - uu0) * (si / max(1, col_count))
            uf1 = uu0 + (uu1 - uu0) * ((si + 1) / max(1, col_count))
            try:
                f = bm.faces.new((vrings[ri][si], vrings[ri][sn], vrings[ri + 1][sn], vrings[ri + 1][si]))
                f.material_index = mat_idx
                f.smooth = smooth
                for lp, uv in zip(f.loops, [(uf0, vf0), (uf1, vf0), (uf1, vf1), (uf0, vf1)]):
                    lp[uv_layer].uv = uv
                created_faces.append(f)
            except ValueError:
                pass
    if cap_start and ns >= 3 and closed_u:
        try:
            f = bm.faces.new(list(reversed(vrings[0])))
            f.material_index = mat_idx; f.smooth = smooth
            for lp in f.loops:
                lp[uv_layer].uv = ((uu0 + uu1) * 0.5, vv0)
            created_faces.append(f)
        except ValueError:
            pass
    if cap_end and ns >= 3 and closed_u:
        try:
            f = bm.faces.new(vrings[-1])
            f.material_index = mat_idx; f.smooth = smooth
            for lp in f.loops:
                lp[uv_layer].uv = ((uu0 + uu1) * 0.5, vv1)
            created_faces.append(f)
        except ValueError:
            pass
    if cap_start and cap_end and closed_u and created_faces:
        bmesh.ops.recalc_face_normals(bm, faces=created_faces)
    return created_faces


def _ring_ellipse(cx, cy, cz, rx, ry, n=18, rot_z=0.0, rot_x=0.0, rot_y=0.0, fold_amp=0.0, fold_n=8):
    rot = Euler((rot_x, rot_y, rot_z), "XYZ").to_matrix()
    pts = []
    for i in range(n):
        a = 2.0 * math.pi * i / n
        fmod = 1.0 + fold_amp * math.sin(a * fold_n)
        lx = math.cos(a) * rx * fmod
        ly = math.sin(a) * ry * fmod
        pts.append(rot @ Vector((lx, ly, 0.0)) + Vector((cx, cy, cz)))
    return pts


def add_tube(bm, uv_layer, waypoints, segs=12, region="fabric_main", mat_idx=M_FAB,
             cap_start=True, cap_end=True, smooth=True, v_range=(0.0, 1.0), pad=6.0):
    pts, radii = [], []
    for wp in waypoints:
        pts.append(Vector(wp[0]))
        radii.append((wp[1], wp[1]) if len(wp) == 2 else (wp[1], wp[2]))
    n = len(pts)
    tans = []
    for i in range(n):
        t = (pts[min(n - 1, i + 1)] - pts[max(0, i - 1)]).normalized()
        tans.append(t if t.length > 1e-6 else Vector((0, 0, 1)))
    up_ref = Vector((0, -1, 0)) if abs(tans[0].dot(Vector((0, -1, 0)))) < 0.9 else Vector((1, 0, 0))
    b1 = tans[0].cross(up_ref).normalized()
    b2 = tans[0].cross(b1).normalized()
    rings = []
    for i in range(n):
        if i > 0:
            axis = tans[i - 1].cross(tans[i])
            sin_a = axis.length
            cos_a = max(-1.0, min(1.0, tans[i - 1].dot(tans[i])))
            if sin_a > 1e-5:
                rot = Matrix.Rotation(math.atan2(sin_a, cos_a), 3, axis.normalized())
                b1 = (rot @ b1).normalized()
                b2 = tans[i].cross(b1).normalized()
        rx, ry = radii[i]
        rings.append([pts[i] + b1 * (math.cos(2.0 * math.pi * s / segs) * rx) + b2 * (math.sin(2.0 * math.pi * s / segs) * ry)
                      for s in range(segs)])
    return add_loft(bm, uv_layer, rings, region, mat_idx, cap_start=cap_start, cap_end=cap_end,
                    v_range=v_range, smooth=smooth, pad=pad)


def add_solid_sheet(bm, uv_layer, grid_pts, thickness, region, mat_idx, smooth=True, pad=6.0,
                    u_range=(0.0, 1.0), v_range=(0.0, 1.0)):
    nr, nc = len(grid_pts), len(grid_pts[0])
    u0, v0, u1, v1 = uv_box(region, pad=pad)
    uu0, uu1 = lerp(u0, u1, u_range[0]), lerp(u0, u1, u_range[1])
    vv0, vv1 = lerp(v0, v1, v_range[0]), lerp(v0, v1, v_range[1])

    norms = [[Vector((0, 0, 0)) for _ in range(nc)] for _ in range(nr)]
    for r in range(nr):
        for c in range(nc):
            du = Vector(grid_pts[r][min(nc - 1, c + 1)]) - Vector(grid_pts[r][max(0, c - 1)])
            dv = Vector(grid_pts[min(nr - 1, r + 1)][c]) - Vector(grid_pts[max(0, r - 1)][c])
            nrm = du.cross(dv)
            norms[r][c] = nrm.normalized() if nrm.length > 1e-6 else Vector((0, -1, 0))

    front = [[bm.verts.new(Vector(grid_pts[r][c]) + norms[r][c] * (thickness * 0.5)) for c in range(nc)] for r in range(nr)]
    back  = [[bm.verts.new(Vector(grid_pts[r][c]) - norms[r][c] * (thickness * 0.5)) for c in range(nc)] for r in range(nr)]
    faces = []

    def mkf(verts, uvs):
        try:
            f = bm.faces.new(verts)
            f.material_index = mat_idx; f.smooth = smooth
            for lp, uv in zip(f.loops, uvs):
                lp[uv_layer].uv = uv
            faces.append(f)
        except ValueError:
            pass

    for r in range(nr - 1):
        vf0 = vv0 + (vv1 - vv0) * (r / (nr - 1))
        vf1 = vv0 + (vv1 - vv0) * ((r + 1) / (nr - 1))
        for c in range(nc - 1):
            uf0 = uu0 + (uu1 - uu0) * (c / (nc - 1))
            uf1 = uu0 + (uu1 - uu0) * ((c + 1) / (nc - 1))
            mkf((front[r][c], front[r][c + 1], front[r + 1][c + 1], front[r + 1][c]), [(uf0, vf0), (uf1, vf0), (uf1, vf1), (uf0, vf1)])
            mkf((back[r][c], back[r + 1][c], back[r + 1][c + 1], back[r][c + 1]), [(uf0, vf0), (uf0, vf1), (uf1, vf1), (uf1, vf0)])
    for c in range(nc - 1):
        uf = lerp(uu0, uu1, c / max(1, nc - 1))
        mkf((front[0][c], back[0][c], back[0][c + 1], front[0][c + 1]), [(uf, vv0)] * 4)
        mkf((front[-1][c], front[-1][c + 1], back[-1][c + 1], back[-1][c]), [(uf, vv1)] * 4)
    for r in range(nr - 1):
        vf = lerp(vv0, vv1, r / max(1, nr - 1))
        mkf((front[r][0], front[r + 1][0], back[r + 1][0], back[r][0]), [(uu0, vf)] * 4)
        mkf((front[r][-1], back[r][-1], back[r + 1][-1], front[r + 1][-1]), [(uu1, vf)] * 4)
    if faces:
        bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def add_box(bm, uv_layer, center, size, rot_euler=(0, 0, 0), bevel=0.0, region="metal_gold",
            mat_idx=M_METAL, smooth=False, pad=6.0):
    sx, sy, sz = size
    geom = bmesh.ops.create_cube(bm, size=1.0)
    verts = geom["verts"]
    ctr = Vector(center)
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    rot_inv = rot_m.transposed()
    mat_t = Matrix.Translation(ctr) @ rot_m.to_4x4() @ Matrix.Diagonal((sx, sy, sz, 1.0))
    for v in verts:
        v.co = mat_t @ v.co
    edges = list({e for v in verts for e in v.link_edges})
    faces = list({f for v in verts for f in v.link_faces})
    if bevel > 0.0:
        res = bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
        faces = list(set(faces) | set(res.get("faces", [])))
    bm.normal_update()
    u0, v0, u1, v1 = uv_box(region, pad=pad)
    for f in faces:
        if not f.is_valid:
            continue
        f.material_index = mat_idx; f.smooth = smooth
        ln = rot_inv @ f.normal
        for lp in f.loops:
            lco = rot_inv @ (lp.vert.co - ctr)
            if abs(ln.z) > 0.65:
                tx = lco.x / max(0.01, sx) + 0.5
                ty = lco.y / max(0.01, sy) + 0.5
            elif abs(ln.x) > 0.65:
                tx = lco.y / max(0.01, sy) + 0.5
                ty = lco.z / max(0.01, sz) + 0.5
            else:
                tx = lco.x / max(0.01, sx) + 0.5
                ty = lco.z / max(0.01, sz) + 0.5
            lp[uv_layer].uv = (lerp(u0, u1, max(0.0, min(1.0, tx))), lerp(v0, v1, max(0.0, min(1.0, ty))))
    return faces


def add_uv_sphere(bm, uv_layer, center, radii, u_segs=12, v_segs=10, rot_euler=(0, 0, 0),
                  region="emissive_a", mat_idx=M_EMI, smooth=True, front_map_eye=False):
    rx, ry, rz = radii
    rot = Euler(rot_euler, "XYZ").to_matrix()
    ctr = Vector(center)
    u0, v0, u1, v1 = uv_box(region, pad=3.0)
    rings = []
    for vi in range(1, v_segs):
        theta = math.pi * vi / v_segs
        st, ct = math.sin(theta), math.cos(theta)
        rings.append([bm.verts.new(ctr + rot @ Vector((st * math.cos(2 * math.pi * ui / u_segs) * rx,
                                                       st * math.sin(2 * math.pi * ui / u_segs) * ry,
                                                       ct * rz))) for ui in range(u_segs)])
    top_v = bm.verts.new(ctr + rot @ Vector((0, 0, rz)))
    bot_v = bm.verts.new(ctr + rot @ Vector((0, 0, -rz)))

    def assign_uv(f):
        for lp in f.loops:
            local = rot.transposed() @ (lp.vert.co - ctr)
            if front_map_eye:
                tu = max(0.0, min(1.0, (local.x / max(1e-5, rx)) * 0.55 + 0.5))
                tv = max(0.0, min(1.0, (local.z / max(1e-5, rz)) * 0.55 + 0.5))
                lp[uv_layer].uv = (lerp(u0, u1, tu), lerp(v0, v1, tv))
            else:
                tu = (math.atan2(local.y, local.x) / (2.0 * math.pi)) + 0.5
                tv = (local.z / max(1e-5, rz)) * 0.5 + 0.5
                lp[uv_layer].uv = (lerp(u0, u1, max(0.0, min(1.0, tu))), lerp(v0, v1, max(0.0, min(1.0, tv))))

    faces = []
    for ui in range(u_segs):
        un = (ui + 1) % u_segs
        f1 = bm.faces.new((top_v, rings[0][un], rings[0][ui])); f1.material_index = mat_idx; f1.smooth = smooth; assign_uv(f1); faces.append(f1)
        f2 = bm.faces.new((bot_v, rings[-1][ui], rings[-1][un])); f2.material_index = mat_idx; f2.smooth = smooth; assign_uv(f2); faces.append(f2)
    for ri in range(len(rings) - 1):
        for ui in range(u_segs):
            un = (ui + 1) % u_segs
            f = bm.faces.new((rings[ri][ui], rings[ri][un], rings[ri + 1][un], rings[ri + 1][ui]))
            f.material_index = mat_idx; f.smooth = smooth; assign_uv(f); faces.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def add_gem_octa(bm, uv_layer, center, rx, ry, rz, rot_euler=(0, 0, 0), region="emissive_a", mat_idx=M_EMI):
    rot = Euler(rot_euler, "XYZ").to_matrix()
    ctr = Vector(center)
    u0, v0, u1, v1 = uv_box(region, pad=6.0)
    top = bm.verts.new(ctr + rot @ Vector((0, 0, rz)))
    bot = bm.verts.new(ctr + rot @ Vector((0, 0, -rz)))
    mid = [bm.verts.new(ctr + rot @ Vector((rx, 0, 0))), bm.verts.new(ctr + rot @ Vector((0, ry, 0))),
           bm.verts.new(ctr + rot @ Vector((-rx, 0, 0))), bm.verts.new(ctr + rot @ Vector((0, -ry, 0)))]
    faces = []
    for i in range(4):
        ni = (i + 1) % 4
        for tri in [(top, mid[i], mid[ni]), (bot, mid[ni], mid[i])]:
            f = bm.faces.new(tri); f.material_index = mat_idx; f.smooth = False
            for lp, uv in zip(f.loops, [((u0 + u1) * 0.5, v1), (u0, v0), (u1, v0)]):
                lp[uv_layer].uv = uv
            faces.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def add_torus(bm, uv_layer, center, major_r, minor_r, maj_seg=22, min_seg=7, rot_euler=(0, 0, 0),
              region="metal_gold", mat_idx=M_METAL, smooth=True):
    rot = Euler(rot_euler, "XYZ").to_matrix()
    ctr = Vector(center)
    rings = []
    for i in range(maj_seg):
        a = 2.0 * math.pi * i / maj_seg
        ca, sa = math.cos(a), math.sin(a)
        rings.append([ctr + rot @ Vector(((major_r + math.cos(2 * math.pi * j / min_seg) * minor_r) * ca,
                                          (major_r + math.cos(2 * math.pi * j / min_seg) * minor_r) * sa,
                                          math.sin(2 * math.pi * j / min_seg) * minor_r)) for j in range(min_seg)])
    rings.append(rings[0])
    return add_loft(bm, uv_layer, rings, region, mat_idx, cap_start=False, cap_end=False, smooth=smooth)


# ---------------------------------------------------------------------------
# ANATOMICAL HEAD (SILKY SMOOTH + CLEAR EXPRESSIVE EYES!), HANDS, BOOTS, HAIR
# ---------------------------------------------------------------------------
def add_stylized_head(bm, uv_layer, head_center, scale_x=1.0, scale_y=1.0, scale_z=1.0,
                      jaw_width=1.0, cheek_full=1.0, yaw=0.0, pitch=0.0,
                      show_ears=True, skin_mat=M_SKIN, brow_offset_z=0.0, stern_brow=0.0, hair_mat=M_FAB):
    """High-craft stylized-realistic humanoid head facing -Y with prominent clear eyes."""
    hc = Vector(head_center)
    rot = Euler((pitch, 0.0, yaw), "XYZ").to_matrix()

    n_lat, n_lon = 17, 22
    rings = []
    for li in range(n_lat):
        t = li / (n_lat - 1)
        ang_z = -math.pi * 0.48 + t * math.pi * 0.96
        z_local = math.sin(ang_z) * 0.124 * scale_z
        base_r = math.cos(ang_z)
        rx = (0.091 * base_r + 0.011 * (1.0 - t) * (1.0 - abs(t - 0.35))) * scale_x
        ry = (0.105 * base_r + 0.008 * smoothstep(0.3, 0.9, t)) * scale_y
        jaw_fac = 1.0 - (1.0 - jaw_width) * smoothstep(0.45, 0.05, t)
        rx *= lerp(0.76, 1.0, smoothstep(0.0, 0.35, t)) * jaw_fac

        ring = []
        for si in range(n_lon):
            phi = 2.0 * math.pi * si / n_lon
            cx, sy = math.cos(phi), math.sin(phi)
            lx, ly = cx * rx, sy * ry
            if sy < 0:
                f_abs = -sy
                ly *= 0.92 + 0.08 * (1.0 - f_abs)
                chin = math.exp(-((t - 0.13) / 0.08) ** 2) * math.pow(f_abs, 3.0)
                ly -= 0.016 * chin * scale_y
                cheek = math.exp(-((t - 0.42) / 0.10) ** 2) * math.exp(-((abs(cx) - 0.65) / 0.25) ** 2) * cheek_full
                lx += (0.011 * cheek * (1 if cx >= 0 else -1)) * scale_x
                ly -= 0.010 * cheek * scale_y
                brow = math.exp(-((t - 0.64) / 0.06) ** 2) * math.pow(f_abs, 1.4)
                ly -= 0.013 * brow * scale_y
                # Subtle eye recess (never burying the eyeballs!)
                eye_sock = math.exp(-((t - 0.54) / 0.06) ** 2) * math.exp(-((abs(cx) - 0.38) / 0.16) ** 2)
                ly += 0.007 * eye_sock * scale_y
                # Defined nose bridge & tip
                nose_w = math.exp(-((cx) / 0.14) ** 2)
                nose_h = math.exp(-((t - 0.42) / 0.08) ** 2) * smoothstep(0.28, 0.38, t)
                nose_bridge = math.exp(-((t - 0.52) / 0.07) ** 2) * math.exp(-((cx) / 0.10) ** 2) * 0.62
                ly -= (0.028 * nose_w * nose_h + 0.011 * nose_bridge) * scale_y
                mouth_w = math.exp(-((cx) / 0.24) ** 2)
                upper_lip = math.exp(-((t - 0.295) / 0.028) ** 2) * mouth_w
                lower_lip = math.exp(-((t - 0.240) / 0.032) ** 2) * mouth_w
                ly -= (0.011 * upper_lip + 0.010 * lower_lip) * scale_y
            else:
                ly += 0.014 * math.exp(-((t - 0.58) / 0.28) ** 2) * sy * scale_y
            ring.append(hc + rot @ Vector((lx, ly, z_local)))
        rings.append(ring)
    add_loft(bm, uv_layer, rings, "skin", skin_mat, cap_start=True, cap_end=True, smooth=True, v_range=(0.1, 0.9))

    # Neck column blending cleanly into collar
    nr = 0.056 * scale_x
    add_loft(bm, uv_layer, [
        [hc + rot @ p for p in _ring_ellipse(0, 0.012, -0.165 * scale_z, nr * 1.18, nr * 1.12, 12)],
        [hc + rot @ p for p in _ring_ellipse(0, 0.008, -0.115 * scale_z, nr * 0.96, nr * 0.96, 12)],
        [hc + rot @ p for p in _ring_ellipse(0, 0.004, -0.072 * scale_z, nr * 0.92, nr * 0.94, 12)],
    ], "skin", skin_mat, cap_start=True, cap_end=False, smooth=True, v_range=(0.0, 0.35))

    # Prominent glossy 3D eyeballs cleanly seated in orbital sockets facing -Y!
    for sgn in (-1.0, 1.0):
        ep = hc + rot @ Vector((sgn * 0.034 * scale_x, -0.088 * scale_y, 0.013 * scale_z))
        add_uv_sphere(bm, uv_layer, ep, (0.0175 * scale_x, 0.0135 * scale_y, 0.0150 * scale_z),
                      u_segs=10, v_segs=8, rot_euler=(pitch, 0.0, yaw),
                      region="eye", mat_idx=M_SKIN, smooth=True, front_map_eye=True)
        # Sculpted upper lash/eyelid arc framing top edge cleanly (never covering iris!)
        lid_pts = [(hc + rot @ Vector((sgn * lerp(0.017, 0.050, k / 4.0) * scale_x,
                                       (-0.098 + 0.011 * (k / 4.0 - 0.35) ** 2) * scale_y,
                                       (0.023 + 0.006 * math.sin(k / 4.0 * math.pi)) * scale_z)), 0.0032)
                   for k in range(5)]
        add_tube(bm, uv_layer, lid_pts, segs=5, region="brow", mat_idx=hair_mat)
        # Expressive curved eyebrow arch
        br_pts = [(hc + rot @ Vector((sgn * lerp(0.013, 0.054, k / 4.0) * scale_x,
                                      (-0.097 + 0.014 * (k / 4.0) ** 2) * scale_y,
                                      (0.038 + brow_offset_z + 0.007 * math.sin(k / 4.0 * math.pi) - stern_brow * (1.0 - k / 4.0) * 0.008) * scale_z)),
                   0.0052 if k < 3 else 0.0032) for k in range(5)]
        add_tube(bm, uv_layer, br_pts, segs=5, region="brow", mat_idx=hair_mat)

    # Prominent sculpted lips
    lip_pts = [
        (hc + rot @ Vector((-0.021 * scale_x, -0.088 * scale_y, -0.049 * scale_z)), 0.0042),
        (hc + rot @ Vector((-0.008 * scale_x, -0.097 * scale_y, -0.047 * scale_z)), 0.0064),
        (hc + rot @ Vector((0.0,              -0.098 * scale_y, -0.048 * scale_z)), 0.0058),
        (hc + rot @ Vector((0.008 * scale_x,  -0.097 * scale_y, -0.047 * scale_z)), 0.0064),
        (hc + rot @ Vector((0.021 * scale_x,  -0.088 * scale_y, -0.049 * scale_z)), 0.0042),
    ]
    add_tube(bm, uv_layer, lip_pts, segs=6, region="lips", mat_idx=skin_mat)

    if show_ears:
        for sgn in (-1.0, 1.0):
            add_tube(bm, uv_layer, [
                (hc + rot @ Vector((sgn * 0.088 * scale_x, 0.008 * scale_y, 0.022 * scale_z)), 0.009, 0.016),
                (hc + rot @ Vector((sgn * 0.099 * scale_x, 0.016 * scale_y, 0.002 * scale_z)), 0.010, 0.015),
                (hc + rot @ Vector((sgn * 0.089 * scale_x, 0.012 * scale_y, -0.021 * scale_z)), 0.006, 0.010),
            ], segs=6, region="skin", mat_idx=skin_mat)


def add_sculpted_hand(bm, uv_layer, wrist_pos, dir_vec, palm_normal, scale=1.0,
                      region="skin", mat_idx=M_SKIN, curled=0.45):
    w = Vector(wrist_pos)
    d = Vector(dir_vec).normalized()
    n = Vector(palm_normal).normalized()
    side = d.cross(n).normalized()
    n = side.cross(d).normalized()
    rings = [
        [w + side * (-0.024 * scale) + n * (-0.013 * scale), w + side * (0.024 * scale) + n * (-0.013 * scale),
         w + side * (0.024 * scale) + n * (0.013 * scale),  w + side * (-0.024 * scale) + n * (0.013 * scale)],
        [w + d * (0.048 * scale) + side * (-0.036 * scale) + n * (-0.016 * scale),
         w + d * (0.048 * scale) + side * (0.036 * scale) + n * (-0.016 * scale),
         w + d * (0.048 * scale) + side * (0.036 * scale) + n * (0.016 * scale),
         w + d * (0.048 * scale) + side * (-0.036 * scale) + n * (0.016 * scale)],
        [w + d * (0.088 * scale) + side * (-0.034 * scale) + n * (-0.012 * scale),
         w + d * (0.088 * scale) + side * (0.034 * scale) + n * (-0.012 * scale),
         w + d * (0.088 * scale) + side * (0.034 * scale) + n * (0.013 * scale),
         w + d * (0.088 * scale) + side * (-0.034 * scale) + n * (0.013 * scale)],
    ]
    add_loft(bm, uv_layer, rings, region, mat_idx, cap_start=True, cap_end=True, smooth=True)
    f_len = 0.068 * scale
    bend1, bend2 = math.radians(22 + 52 * curled), math.radians(32 + 65 * curled)
    d1 = (d * math.cos(bend1) + n * math.sin(bend1)).normalized()
    d2 = (d * math.cos(bend2) + n * math.sin(bend2)).normalized()
    for fi, off_s in enumerate([-0.026, -0.009, 0.009, 0.026]):
        len_m = (0.94, 1.04, 0.99, 0.84)[fi]
        p0 = w + d * (0.084 * scale) + side * (off_s * scale)
        p1 = p0 + d1 * (f_len * 0.52 * len_m)
        p2 = p1 + d2 * (f_len * 0.48 * len_m)
        add_tube(bm, uv_layer, [(p0, 0.0080 * scale), (p1, 0.0070 * scale), (p2, 0.0054 * scale)],
                 segs=6, region=region, mat_idx=mat_idx)
    sgn_thumb = -1.0 if side.x < 0 else 1.0
    tp0 = w + d * (0.032 * scale) + side * (sgn_thumb * 0.032 * scale) + n * (0.008 * scale)
    tp1 = tp0 + (d * 0.6 + side * (sgn_thumb * 0.55) + n * 0.5).normalized() * (0.042 * scale)
    tp2 = tp1 + (d * 0.65 + n * 0.55).normalized() * (0.032 * scale)
    add_tube(bm, uv_layer, [(tp0, 0.0095 * scale), (tp1, 0.0082 * scale), (tp2, 0.0065 * scale)],
             segs=6, region=region, mat_idx=mat_idx)


def add_sculpted_boot(bm, uv_layer, foot_x, foot_y, yaw=0.0, top_z=0.38, calf_r=0.072, ankle_r=0.056,
                      region="leather", mat_idx=M_FAB, trim_mat=M_METAL, is_armor=False):
    rot = Euler((0, 0, yaw), "XYZ").to_matrix()
    base = Vector((foot_x, foot_y, 0.0))

    def wp(lx, ly, lz):
        return base + rot @ Vector((lx, ly, lz))

    angs = [2 * math.pi * i / 14 for i in range(14)]
    add_loft(bm, uv_layer, [
        [wp(math.cos(a) * ankle_r, 0.02 + math.sin(a) * (ankle_r * 1.12), 0.06) for a in angs],
        [wp(math.cos(a) * (ankle_r * 1.06), 0.025 + math.sin(a) * (ankle_r * 1.14), top_z * 0.50) for a in angs],
        [wp(math.cos(a) * calf_r, 0.025 + math.sin(a) * (calf_r * 1.08), top_z) for a in angs],
    ], "metal_dark" if is_armor else region, mat_idx, cap_start=False, cap_end=True)

    # Boot cuff & gold buckle collar
    add_loft(bm, uv_layer, [
        [wp(math.cos(a) * (calf_r * 1.08), 0.022 + math.sin(a) * (calf_r * 1.14), top_z - 0.032) for a in angs],
        [wp(math.cos(a) * (calf_r * 1.14), 0.020 + math.sin(a) * (calf_r * 1.20), top_z + 0.015) for a in angs],
    ], "metal_gold", trim_mat, cap_start=True, cap_end=True)

    # Sculpted rounded foot & sole grounded squarely at Z=0.0
    foot_rings = [
        [wp(-0.048, 0.075, 0.0), wp(0.048, 0.075, 0.0), wp(0.052, 0.075, 0.088), wp(-0.052, 0.075, 0.088)],
        [wp(-0.056, -0.020, 0.0), wp(0.056, -0.020, 0.0), wp(0.058, -0.025, 0.095), wp(-0.058, -0.025, 0.095)],
        [wp(-0.058, -0.115, 0.0), wp(0.058, -0.115, 0.0), wp(0.050, -0.115, 0.062), wp(-0.050, -0.115, 0.062)],
        [wp(-0.032, -0.175, 0.008), wp(0.032, -0.175, 0.008), wp(0.026, -0.172, 0.040), wp(-0.026, -0.172, 0.040)],
    ]
    add_loft(bm, uv_layer, foot_rings, "metal_dark" if is_armor else region, mat_idx, cap_start=True, cap_end=True, smooth=True)


def add_hair_cap_and_locks(bm, uv_layer, head_center, style, scale_x=1.0, scale_y=1.0, scale_z=1.0,
                           yaw=0.0, pitch=0.0, mat_idx=M_FAB, trim_mat=M_METAL):
    hc = Vector(head_center)
    rot = Euler((pitch, 0.0, yaw), "XYZ").to_matrix()

    def wp(x, y, z):
        return hc + rot @ Vector((x * scale_x, y * scale_y, z * scale_z))

    if style in ("banker_slick", "broker_asym", "tavern_tousled", "contractor_pony"):
        rings = []
        n_lat, n_lon = 9, 18
        for li in range(n_lat):
            t = li / (n_lat - 1)
            z = lerp(-0.02, 0.142, t)
            r_fac = math.cos((t - 0.18) * math.pi * 0.56)
            ring = []
            for si in range(n_lon):
                phi = 2.0 * math.pi * si / n_lon
                cx, sy = math.cos(phi), math.sin(phi)
                if sy < -0.15 and t < 0.72:
                    z_eff = lerp(0.078, z, smoothstep(0.35, 0.90, t))
                    y_eff = sy * (0.098 * r_fac) + 0.015 * (1.0 - t)
                else:
                    z_eff = z
                    y_eff = sy * (0.120 * r_fac + 0.012) + 0.010
                ring.append(wp(cx * (0.105 * r_fac + 0.008), y_eff, z_eff))
            rings.append(ring)
        add_loft(bm, uv_layer, rings, "hair", mat_idx, cap_start=False, cap_end=True, smooth=True)

    if style == "banker_slick":
        for off_x in (-0.056, -0.028, 0.0, 0.028, 0.056):
            add_tube(bm, uv_layer, [
                (wp(off_x, -0.076, 0.096), 0.019),
                (wp(off_x * 1.15, -0.015, 0.142), 0.022),
                (wp(off_x * 1.25, 0.075, 0.110), 0.020),
                (wp(off_x * 1.15, 0.120, 0.032), 0.017),
                (wp(off_x * 0.95, 0.104, -0.048), 0.013),
            ], segs=7, region="hair", mat_idx=mat_idx)
        for sgn in (-1, 1):
            add_tube(bm, uv_layer, [
                (wp(0.0, -0.100, -0.038), 0.009),
                (wp(sgn * 0.024, -0.094, -0.043), 0.010),
                (wp(sgn * 0.042, -0.078, -0.056), 0.006),
            ], segs=6, region="hair", mat_idx=mat_idx)
        add_tube(bm, uv_layer, [
            (wp(0.0, -0.088, -0.072), 0.026, 0.019),
            (wp(0.0, -0.092, -0.112), 0.020, 0.016),
            (wp(0.0, -0.090, -0.152), 0.008, 0.008),
        ], segs=8, region="hair", mat_idx=mat_idx)

    elif style == "broker_asym":
        for ox in [-0.090, -0.072, -0.048, 0.052, 0.078, 0.094]:
            if ox < 0:
                pts = [(wp(ox * 0.8, -0.042, 0.098), 0.020), (wp(ox * 1.15, -0.032, 0.022), 0.022),
                       (wp(ox * 1.12, -0.026, -0.058), 0.016), (wp(ox * 0.95, -0.028, -0.122), 0.008)]
            else:
                pts = [(wp(ox * 0.85, 0.010, 0.098), 0.019), (wp(ox * 1.14, 0.028, 0.022), 0.021),
                       (wp(ox * 1.06, 0.032, -0.046), 0.015)]
            add_tube(bm, uv_layer, pts, segs=7, region="hair", mat_idx=mat_idx)
        # Dramatic swoop framing right temple + cyan glowing streak
        add_tube(bm, uv_layer, [
            (wp(0.052, -0.072, 0.116), 0.019), (wp(-0.005, -0.100, 0.094), 0.021),
            (wp(-0.064, -0.092, 0.046), 0.017), (wp(-0.088, -0.068, -0.025), 0.009),
        ], segs=7, region="hair", mat_idx=mat_idx)
        add_tube(bm, uv_layer, [
            (wp(0.038, -0.082, 0.110), 0.006), (wp(-0.024, -0.108, 0.082), 0.006),
            (wp(-0.076, -0.098, 0.028), 0.005),
        ], segs=5, region="emissive_a", mat_idx=M_EMI)

    elif style == "tavern_tousled":
        for ox in [-0.078, -0.050, -0.018, 0.018, 0.050, 0.078]:
            add_tube(bm, uv_layer, [
                (wp(ox * 0.9, -0.068 if abs(ox) < 0.05 else -0.02, 0.106), 0.024),
                (wp(ox * 1.15, -0.01, 0.136 - abs(ox) * 0.25), 0.025),
                (wp(ox * 1.22, 0.075, 0.092), 0.023),
                (wp(ox * 1.12, 0.104, 0.006), 0.020),
            ], segs=7, region="hair", mat_idx=mat_idx)
        for ox, dz in [(0.0, -0.148), (-0.036, -0.128), (0.036, -0.128), (-0.064, -0.094), (0.064, -0.094)]:
            add_tube(bm, uv_layer, [
                (wp(ox * 1.1, -0.072 + abs(ox) * 0.52, -0.042), 0.027 if abs(ox) < 0.04 else 0.023),
                (wp(ox * 1.05, -0.078 + abs(ox) * 0.52, -0.092), 0.028 if abs(ox) < 0.04 else 0.022),
                (wp(ox * 0.85, -0.072 + abs(ox) * 0.45, dz), 0.018 if abs(ox) < 0.04 else 0.014),
            ], segs=7, region="hair", mat_idx=mat_idx)
        for sgn in (-1, 1):
            add_tube(bm, uv_layer, [
                (wp(0.0, -0.104, -0.034), 0.0125),
                (wp(sgn * 0.030, -0.098, -0.042), 0.0125),
                (wp(sgn * 0.056, -0.074, -0.052), 0.0085),
            ], segs=6, region="hair", mat_idx=mat_idx)

    elif style == "contractor_pony":
        # Sleek side-parted swept-back waves hugging forehead cleanly (no spiky comb!)
        for sgn in (-1, 1):
            for ox, oz, r0 in [(0.020, 0.088, 0.022), (0.052, 0.072, 0.020)]:
                add_tube(bm, uv_layer, [
                    (wp(sgn * ox, -0.080, oz), r0),
                    (wp(sgn * (ox + 0.022), -0.025, oz + 0.036), r0 * 1.05),
                    (wp(sgn * (ox + 0.025), 0.065, oz + 0.015), r0),
                    (wp(sgn * (ox * 0.45), 0.125, 0.024), r0 * 0.85),
                ], segs=7, region="hair", mat_idx=mat_idx)
        add_torus(bm, uv_layer, wp(0.0, 0.130, 0.018), 0.029, 0.009, maj_seg=12, min_seg=5,
                  rot_euler=(math.pi * 0.35, 0, yaw), region="metal_gold", mat_idx=trim_mat)
        add_tube(bm, uv_layer, [
            (wp(0.0, 0.134, 0.018), 0.030), (wp(0.016, 0.184, -0.048), 0.038),
            (wp(0.028, 0.198, -0.150), 0.032), (wp(0.038, 0.184, -0.260), 0.020),
            (wp(0.045, 0.168, -0.328), 0.008),
        ], segs=9, region="hair", mat_idx=mat_idx)
        for sgn in (-1, 1):
            add_tube(bm, uv_layer, [
                (wp(sgn * 0.076, -0.044, 0.074), 0.014),
                (wp(sgn * 0.090, -0.046, 0.004), 0.012),
                (wp(sgn * 0.080, -0.056, -0.072), 0.006),
            ], segs=6, region="hair", mat_idx=mat_idx)


# ---------------------------------------------------------------------------
# 6 DISTINCT HERO NPC BUILDERS (Target: ~4,800 – 6,800 tris each!)
# ---------------------------------------------------------------------------
def build_archon_banker(bm, uv_layer):
    add_sculpted_boot(bm, uv_layer, -0.115, 0.0, yaw=0.14, top_z=0.30, calf_r=0.068, region="leather", mat_idx=M_FAB)
    add_sculpted_boot(bm, uv_layer, 0.115, 0.02, yaw=-0.16, top_z=0.30, calf_r=0.068, region="leather", mat_idx=M_FAB)

    # Ornate lower imperial filigree hem band (Z=0.035..0.19) separated from pure brocade robe body!
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.01, 0.035, 0.345, 0.252, 22, fold_amp=0.035, fold_n=9),
        _ring_ellipse(0, 0.01, 0.20,  0.315, 0.230, 22, fold_amp=0.030, fold_n=9),
    ], "hem_border", M_FAB, cap_start=True, cap_end=False)
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.01, 0.20,  0.315, 0.230, 22, fold_amp=0.030, fold_n=9),
        _ring_ellipse(0, 0.01, 0.54,  0.255, 0.196, 22, fold_amp=0.020, fold_n=9),
        _ring_ellipse(0, 0.005, 0.92, 0.212, 0.166, 22),
        _ring_ellipse(0, 0.005, 1.06, 0.202, 0.162, 22),
        _ring_ellipse(0, 0.005, 1.24, 0.232, 0.168, 22),
        _ring_ellipse(0, 0.005, 1.44, 0.278, 0.172, 22),
        _ring_ellipse(0, 0.01, 1.54,  0.190, 0.138, 22),
        _ring_ellipse(0, 0.01, 1.58,  0.098, 0.094, 22),
    ], "fabric_main", M_FAB, cap_start=False, cap_end=True)

    # Front embroidered stole + ornate hem tip
    stole_grid = [[Vector((-lerp(0.082, 0.118, ri / 7.0),
                            (-0.172 if ri / 7.0 < 0.35 else lerp(-0.172, -0.242, (ri / 7.0 - 0.35) / 0.65)) + 0.012,
                            lerp(1.48, 0.16, ri / 7.0))),
                   Vector((0.0, (-0.172 if ri / 7.0 < 0.35 else lerp(-0.172, -0.242, (ri / 7.0 - 0.35) / 0.65)),
                           lerp(1.48, 0.16, ri / 7.0))),
                   Vector((lerp(0.082, 0.118, ri / 7.0),
                           (-0.172 if ri / 7.0 < 0.35 else lerp(-0.172, -0.242, (ri / 7.0 - 0.35) / 0.65)) + 0.012,
                           lerp(1.48, 0.16, ri / 7.0)))]
                  for ri in range(8)]
    add_solid_sheet(bm, uv_layer, stole_grid, 0.018, "fabric_sec", M_FAB)
    add_box(bm, uv_layer, (0.0, -0.240, 0.135), (0.24, 0.022, 0.075), bevel=0.005, region="hem_border", mat_idx=M_FAB)

    # Golden belt & cyan vault buckle
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.005, 0.98, 0.216, 0.175, 20),
        _ring_ellipse(0, 0.005, 1.09, 0.216, 0.175, 20),
    ], "metal_gold", M_METAL)
    add_box(bm, uv_layer, (0.0, -0.178, 1.035), (0.115, 0.032, 0.125), bevel=0.010, region="metal_gold", mat_idx=M_METAL, smooth=True)
    add_gem_octa(bm, uv_layer, (0.0, -0.194, 1.035), 0.040, 0.022, 0.056, region="emissive_a", mat_idx=M_EMI)

    # Curved royal shoulder mantle hugging chest & deltoids (rounded drape, NOT stiff tube!)
    mantle_rings = [
        _ring_ellipse(0, 0.015, 1.24, 0.335, 0.215, 22, fold_amp=0.025, fold_n=6),
        _ring_ellipse(0, 0.012, 1.38, 0.332, 0.208, 22, fold_amp=0.015, fold_n=6),
        _ring_ellipse(0, 0.010, 1.50, 0.258, 0.165, 22),
        _ring_ellipse(0, 0.010, 1.56, 0.115, 0.108, 22),
    ]
    add_loft(bm, uv_layer, mantle_rings, "fabric_sec", M_FAB, cap_start=True, cap_end=True)
    add_torus(bm, uv_layer, (0, 0.015, 1.248), 0.278, 0.018, maj_seg=22, min_seg=6, region="metal_gold", mat_idx=M_METAL)
    for sgn in (-1, 1):
        add_loft(bm, uv_layer, [
            _ring_ellipse(sgn * 0.255, 0.01, 1.44, 0.115, 0.125, 14, rot_y=sgn * 0.32),
            _ring_ellipse(sgn * 0.295, 0.01, 1.50, 0.110, 0.118, 14, rot_y=sgn * 0.40),
            _ring_ellipse(sgn * 0.275, 0.01, 1.545, 0.055, 0.060, 14, rot_y=sgn * 0.40),
        ], "metal_gold", M_METAL)
    add_gem_octa(bm, uv_layer, (0.0, -0.195, 1.425), 0.032, 0.018, 0.044, region="emissive_a", mat_idx=M_EMI)
    # Ornate curved gold front lapel piping down the royal magistrate mantle
    for sgn in (-1, 1):
        add_tube(bm, uv_layer, [
            (Vector((sgn * 0.048, -0.162, 1.505)), 0.010),
            (Vector((sgn * 0.082, -0.205, 1.385)), 0.010),
            (Vector((sgn * 0.092, -0.214, 1.252)), 0.011),
        ], segs=6, region="metal_gold", mat_idx=M_METAL)

    # Tall standing Anunnaki collar behind head
    col_grid = [[Vector((math.cos(lerp(-0.14 * math.pi, 1.14 * math.pi, ci / 10.0)) * lerp(0.125, 0.205, ri / 4.0),
                         math.sin(lerp(-0.14 * math.pi, 1.14 * math.pi, ci / 10.0)) * lerp(0.125, 0.205, ri / 4.0) + 0.028,
                         lerp(1.50, 1.81, ri / 4.0))) for ci in range(11)] for ri in range(5)]
    add_solid_sheet(bm, uv_layer, col_grid, 0.020, "metal_gold", M_METAL)

    # Sweeping back cape with smooth folds
    cape_grid = [[Vector((((ci / 6.0) * 2.0 - 1.0) * lerp(0.24, 0.39, ri / 7.0),
                          lerp(0.175, 0.32, ri / 7.0) - 0.05 * ((ci / 6.0) * 2.0 - 1.0) ** 2 + 0.018 * math.sin(ci * 1.6),
                          lerp(1.48, 0.10, ri / 7.0))) for ci in range(7)] for ri in range(8)]
    add_solid_sheet(bm, uv_layer, cape_grid, 0.018, "fabric_main", M_FAB)

    # Sleeves + cuffs + sculpted hands
    add_tube(bm, uv_layer, [
        (Vector((-0.265, 0.01, 1.44)), 0.088), (Vector((-0.345, -0.04, 1.24)), 0.082),
        (Vector((-0.365, -0.18, 1.12)), 0.092), (Vector((-0.345, -0.27, 1.10)), 0.104),
    ], segs=14, region="fabric_main", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (-0.348, -0.26, 1.10), 0.095, 0.016, maj_seg=16, min_seg=6, rot_euler=(1.42, 0.1, 0.0), region="metal_gold", mat_idx=M_METAL)
    add_sculpted_hand(bm, uv_layer, (-0.345, -0.275, 1.095), (0.05, -0.95, -0.15), (0.95, 0.0, 0.1), scale=1.02, curled=0.85)

    add_tube(bm, uv_layer, [
        (Vector((0.265, 0.01, 1.44)), 0.088), (Vector((0.335, 0.02, 1.22)), 0.082),
        (Vector((0.265, -0.16, 1.08)), 0.090), (Vector((0.185, -0.23, 1.11)), 0.094),
    ], segs=14, region="fabric_main", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (0.195, -0.22, 1.11), 0.088, 0.015, maj_seg=16, min_seg=6, rot_euler=(1.2, -0.4, 0.35), region="metal_gold", mat_idx=M_METAL)
    add_sculpted_hand(bm, uv_layer, (0.180, -0.235, 1.112), (-0.45, -0.82, 0.28), (0.0, 0.25, 0.96), scale=1.0, curled=0.45)

    # Head + slick silver hair + beard + golden monocle
    hc = Vector((0.0, -0.005, 1.718))
    add_stylized_head(bm, uv_layer, hc, scale_x=0.98, scale_y=1.02, scale_z=1.02,
                      jaw_width=1.08, cheek_full=0.95, yaw=-0.06, pitch=0.02, stern_brow=0.65, hair_mat=M_FAB)
    add_hair_cap_and_locks(bm, uv_layer, hc, "banker_slick", scale_x=0.98, scale_y=1.02, scale_z=1.02, yaw=-0.06, pitch=0.02, mat_idx=M_FAB)
    mono_pos = hc + Vector((-0.036, -0.105, 0.015))
    add_torus(bm, uv_layer, mono_pos, 0.022, 0.0040, maj_seg=16, min_seg=5, rot_euler=(math.pi * 0.5, 0, -0.10), region="metal_gold", mat_idx=M_METAL)
    add_uv_sphere(bm, uv_layer, mono_pos + Vector((0, 0.002, 0)), (0.018, 0.003, 0.018), u_segs=10, v_segs=6, region="emissive_a", mat_idx=M_EMI)
    add_tube(bm, uv_layer, [
        (mono_pos + Vector((-0.022, 0.005, -0.004)), 0.0024),
        (hc + Vector((-0.072, -0.065, -0.022)), 0.0024),
        (hc + Vector((-0.088, 0.000, -0.016)), 0.0024),
    ], segs=5, region="metal_gold", mat_idx=M_METAL)

    # Golden vault-key staff grounded at Z=0.0
    sx, sy = -0.345, -0.335
    add_tube(bm, uv_layer, [
        (Vector((sx, sy, 0.0)), 0.022), (Vector((sx, sy, 0.14)), 0.018),
        (Vector((sx, sy, 1.56)), 0.018), (Vector((sx, sy, 1.66)), 0.029),
    ], segs=12, region="metal_gold", mat_idx=M_METAL)
    add_torus(bm, uv_layer, (sx, sy, 1.77), 0.095, 0.019, maj_seg=20, min_seg=6, rot_euler=(math.pi * 0.5, 0, 0.25), region="metal_gold", mat_idx=M_METAL)
    add_gem_octa(bm, uv_layer, (sx, sy, 1.77), 0.048, 0.028, 0.068, region="emissive_a", mat_idx=M_EMI)
    for kz in (1.58, 1.52):
        add_box(bm, uv_layer, (sx - 0.055, sy, kz), (0.095, 0.024, 0.028), bevel=0.005, region="metal_gold", mat_idx=M_METAL)

    # Rich embossed royal navy-gold treasury ledger cradled in left arm
    add_box(bm, uv_layer, (0.215, -0.252, 1.195), (0.22, 0.050, 0.28), rot_euler=(0.35, -0.18, 0.35), bevel=0.007, region="detail_hero", mat_idx=M_FAB)
    add_gem_octa(bm, uv_layer, (0.205, -0.286, 1.204), 0.028, 0.012, 0.038, rot_euler=(0.35, -0.18, 0.35), region="emissive_a", mat_idx=M_EMI)


def build_prismatic_broker(bm, uv_layer):
    add_sculpted_boot(bm, uv_layer, -0.105, -0.02, yaw=0.10, top_z=0.44, calf_r=0.062, ankle_r=0.046, region="leather", mat_idx=M_FAB)
    add_sculpted_boot(bm, uv_layer, 0.112, 0.03, yaw=-0.18, top_z=0.44, calf_r=0.062, ankle_r=0.046, region="leather", mat_idx=M_FAB)
    for sgn, fx, fy in [(-1, -0.105, -0.02), (1, 0.112, 0.03)]:
        add_loft(bm, uv_layer, [
            _ring_ellipse(fx, fy + 0.015, 0.42, 0.068, 0.075, 14),
            _ring_ellipse(fx * 0.90, fy * 0.4, 0.68, 0.080, 0.086, 14),
            _ring_ellipse(sgn * 0.085, 0.005, 0.90, 0.094, 0.100, 14),
        ], "fabric_main", M_FAB)

    # Tailored hourglass obsidian-teal tailcoat torso
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.005, 0.88, 0.176, 0.136, 20),
        _ring_ellipse(0, 0.005, 1.04, 0.136, 0.110, 20),
        _ring_ellipse(0, 0.000, 1.24, 0.168, 0.130, 20),
        _ring_ellipse(0, 0.005, 1.38, 0.214, 0.134, 20),
        _ring_ellipse(0, 0.010, 1.46, 0.168, 0.112, 20),
        _ring_ellipse(0, 0.010, 1.50, 0.078, 0.076, 20),
    ], "fabric_main", M_FAB, cap_start=True, cap_end=True)

    # Teal vest panel + gold coat lapels + double-breasted buttons
    vest_grid = [
        [Vector((-0.072, -0.126, 1.42)), Vector((0.0, -0.140, 1.40)), Vector((0.072, -0.126, 1.42))],
        [Vector((-0.068, -0.134, 1.24)), Vector((0.0, -0.148, 1.24)), Vector((0.068, -0.134, 1.24))],
        [Vector((-0.056, -0.116, 1.05)), Vector((0.0, -0.124, 1.04)), Vector((0.056, -0.116, 1.05))],
    ]
    add_solid_sheet(bm, uv_layer, vest_grid, 0.016, "fabric_sec", M_FAB)
    for sgn in (-1, 1):
        add_tube(bm, uv_layer, [
            (Vector((sgn * 0.065, -0.130, 1.43)), 0.014, 0.008),
            (Vector((sgn * 0.088, -0.142, 1.28)), 0.016, 0.008),
            (Vector((sgn * 0.072, -0.124, 1.06)), 0.013, 0.008),
        ], segs=6, region="metal_gold", mat_idx=M_METAL)
    for bz in (1.14, 1.24, 1.34):
        for sgn in (-1, 1):
            add_uv_sphere(bm, uv_layer, (sgn * 0.044, -0.148, bz), (0.010, 0.008, 0.010), u_segs=6, v_segs=5, region="metal_gold", mat_idx=M_METAL)

    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.005, 1.00, 0.146, 0.118, 20),
        _ring_ellipse(0, 0.005, 1.07, 0.148, 0.120, 20),
    ], "metal_gold", M_METAL)
    col_grid = [[Vector((math.cos(lerp(-0.18 * math.pi, 1.18 * math.pi, c / 8.0)) * lerp(0.088, 0.128, ri / 2.0),
                         math.sin(lerp(-0.18 * math.pi, 1.18 * math.pi, c / 8.0)) * lerp(0.088, 0.128, ri / 2.0) + 0.016,
                         lerp(1.45, 1.565, ri / 2.0))) for c in range(9)] for ri in range(3)]
    add_solid_sheet(bm, uv_layer, col_grid, 0.015, "metal_gold", M_METAL)

    # Billowing split swallowtail coat tails w/ subtle gold trim bottom
    for sgn in (-1, 1):
        tail_grid = [[Vector((sgn * lerp(0.025, 0.068, ri / 6.0), lerp(0.120, 0.270, ri / 6.0) + 0.028 * math.sin(ri / 6.0 * math.pi), lerp(0.98, 0.20, ri / 6.0))),
                      Vector((sgn * lerp(0.100, 0.155, ri / 6.0), lerp(0.095, 0.242, ri / 6.0) + 0.028 * math.sin(ri / 6.0 * math.pi), lerp(0.98, 0.20, ri / 6.0))),
                      Vector((sgn * lerp(0.175, 0.238, ri / 6.0), lerp(0.055, 0.190, ri / 6.0) + 0.028 * math.sin(ri / 6.0 * math.pi), lerp(0.98, 0.22, ri / 6.0)))]
                     for ri in range(7)]
        add_solid_sheet(bm, uv_layer, tail_grid, 0.016, "fabric_main", M_FAB)

    # Hugged curved asymmetrical left (+X) shoulder epaulet + draped scarf capelet (NO stiff board!)
    add_loft(bm, uv_layer, [
        _ring_ellipse(0.195, 0.005, 1.385, 0.095, 0.128, 16, rot_y=0.45),
        _ring_ellipse(0.225, 0.005, 1.445, 0.090, 0.120, 16, rot_y=0.40),
        _ring_ellipse(0.205, 0.005, 1.482, 0.048, 0.065, 16, rot_y=0.35),
    ], "metal_gold", M_METAL)
    scarf_grid = []
    for ri in range(5):
        t = ri / 4.0
        row = []
        for ci in range(7):
            a = lerp(-0.55 * math.pi, 0.85 * math.pi, ci / 6.0)
            rad = lerp(0.125, 0.228, t)
            x = 0.065 + math.cos(a) * rad * (1.0 if math.cos(a) > 0 else 0.72)
            y = math.sin(a) * rad * 0.78 + 0.015
            z = lerp(1.465, 1.24, t) - 0.06 * t * abs(math.cos(a))
            row.append(Vector((x, y, z)))
        scarf_grid.append(row)
    add_solid_sheet(bm, uv_layer, scarf_grid, 0.016, "fabric_sec", M_FAB)
    add_gem_octa(bm, uv_layer, (0.142, -0.148, 1.385), 0.026, 0.016, 0.040, region="emissive_b", mat_idx=M_EMI)

    # Arms + gold cuffs + hands
    add_tube(bm, uv_layer, [
        (Vector((-0.205, 0.005, 1.39)), 0.062), (Vector((-0.285, -0.04, 1.21)), 0.052),
        (Vector((-0.305, -0.22, 1.19)), 0.048), (Vector((-0.285, -0.34, 1.24)), 0.042),
    ], segs=12, region="fabric_main", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (-0.288, -0.32, 1.23), 0.048, 0.010, maj_seg=14, min_seg=5, rot_euler=(1.4, 0.0, 0.15), region="metal_gold", mat_idx=M_METAL)
    add_sculpted_hand(bm, uv_layer, (-0.285, -0.345, 1.242), (0.04, -0.92, 0.35), (0.0, 0.35, 0.94), scale=0.92, curled=0.22)

    add_tube(bm, uv_layer, [
        (Vector((0.205, 0.005, 1.39)), 0.062), (Vector((0.265, -0.02, 1.20)), 0.052),
        (Vector((0.225, -0.20, 1.12)), 0.048), (Vector((0.155, -0.29, 1.16)), 0.040),
    ], segs=12, region="fabric_main", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (0.165, -0.275, 1.155), 0.046, 0.010, maj_seg=14, min_seg=5, rot_euler=(1.2, -0.3, 0.4), region="metal_gold", mat_idx=M_METAL)
    add_sculpted_hand(bm, uv_layer, (0.150, -0.295, 1.162), (-0.42, -0.82, 0.38), (0.0, 0.42, 0.91), scale=0.92, curled=0.38)

    # Head + asymmetric hair + ear prism
    hc = Vector((0.0, -0.008, 1.638))
    add_stylized_head(bm, uv_layer, hc, scale_x=0.92, scale_y=0.96, scale_z=0.98,
                      jaw_width=0.84, cheek_full=0.88, yaw=0.10, pitch=-0.02, brow_offset_z=0.003, hair_mat=M_FAB)
    add_hair_cap_and_locks(bm, uv_layer, hc, "broker_asym", scale_x=0.92, scale_y=0.96, scale_z=0.98, yaw=0.10, pitch=-0.02, mat_idx=M_FAB)
    add_gem_octa(bm, uv_layer, hc + Vector((0.095, -0.015, 0.015)), 0.012, 0.012, 0.032, region="emissive_a", mat_idx=M_EMI)

    # Orbiting glowing prism orbs + golden astrolabe rings
    orb_ctr = Vector((-0.285, -0.405, 1.41))
    add_torus(bm, uv_layer, orb_ctr, 0.098, 0.006, maj_seg=22, min_seg=5, rot_euler=(0.45, -0.25, 0.2), region="metal_gold", mat_idx=M_METAL)
    add_torus(bm, uv_layer, orb_ctr, 0.072, 0.005, maj_seg=20, min_seg=5, rot_euler=(-0.55, 0.65, 0.1), region="emissive_a", mat_idx=M_EMI)
    add_gem_octa(bm, uv_layer, orb_ctr, 0.038, 0.038, 0.062, rot_euler=(0.15, 0.18, 0.4), region="emissive_a", mat_idx=M_EMI)
    add_gem_octa(bm, uv_layer, orb_ctr + Vector((-0.072, -0.025, 0.055)), 0.018, 0.018, 0.028, region="emissive_b", mat_idx=M_EMI)
    add_gem_octa(bm, uv_layer, orb_ctr + Vector((0.068, 0.018, -0.048)), 0.016, 0.016, 0.025, region="emissive_b", mat_idx=M_EMI)

    # Holographic prism datapad
    dp_c = Vector((0.125, -0.355, 1.245))
    dp_rot = (0.78, -0.18, 0.36)
    add_box(bm, uv_layer, dp_c, (0.21, 0.15, 0.018), rot_euler=dp_rot, bevel=0.004, region="metal_gold", mat_idx=M_METAL)
    add_box(bm, uv_layer, dp_c + Vector((0.0, -0.006, 0.012)), (0.185, 0.126, 0.006), rot_euler=dp_rot, region="detail_hero", mat_idx=M_EMI)


def build_aether_apothecary(bm, uv_layer):
    add_sculpted_boot(bm, uv_layer, -0.105, 0.01, yaw=0.14, top_z=0.34, calf_r=0.064, ankle_r=0.048, region="leather", mat_idx=M_FAB)
    add_sculpted_boot(bm, uv_layer, 0.105, -0.02, yaw=-0.10, top_z=0.34, calf_r=0.064, ankle_r=0.048, region="leather", mat_idx=M_FAB)

    # Plum dress hem border + pure plum skirt & bodice
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.01, 0.09, 0.335, 0.245, 22, fold_amp=0.04, fold_n=8),
        _ring_ellipse(0, 0.01, 0.23, 0.302, 0.222, 22, fold_amp=0.032, fold_n=8),
    ], "hem_border", M_FAB, cap_start=True, cap_end=False)
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.01, 0.23, 0.302, 0.222, 22, fold_amp=0.032, fold_n=8),
        _ring_ellipse(0, 0.01, 0.46, 0.252, 0.188, 22, fold_amp=0.022, fold_n=8),
        _ring_ellipse(0, 0.005, 0.72, 0.198, 0.155, 22),
        _ring_ellipse(0, 0.005, 0.94, 0.148, 0.122, 22),
        _ring_ellipse(0, 0.00, 1.22, 0.165, 0.128, 22),
        _ring_ellipse(0, 0.005, 1.38, 0.208, 0.132, 22),
        _ring_ellipse(0, 0.01, 1.46, 0.084, 0.082, 22),
    ], "fabric_main", M_FAB, cap_start=False, cap_end=True)

    # Clean emerald overskirt strictly +0.026m proud of plum skirt (ZERO z-fighting!)
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.01, 0.46, 0.285, 0.215, 22, fold_amp=0.025, fold_n=8),
        _ring_ellipse(0, 0.006, 0.72, 0.226, 0.180, 22, fold_amp=0.018, fold_n=8),
        _ring_ellipse(0, 0.005, 0.95, 0.165, 0.136, 22),
    ], "fabric_sec", M_FAB, cap_start=False, cap_end=True)
    # Fine gold rim around emerald overskirt bottom edge
    add_torus(bm, uv_layer, (0, 0.01, 0.462), 0.246, 0.011, maj_seg=22, min_seg=5, region="metal_gold", mat_idx=M_METAL)

    # Wide leather corset belt + gold clasp
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.005, 0.90, 0.172, 0.144, 20),
        _ring_ellipse(0, 0.005, 1.07, 0.158, 0.130, 20),
    ], "leather", M_FAB)
    add_box(bm, uv_layer, (0.0, -0.142, 0.985), (0.075, 0.024, 0.075), bevel=0.006, region="metal_gold", mat_idx=M_METAL)

    # 5 glowing belt potion vials (cyan & amber) with brass rings & corks
    for vx, vy, vz, emreg in [
        (-0.158, -0.095, 0.895, "emissive_a"), (-0.090, -0.150, 0.885, "emissive_b"),
        (0.084,  -0.150, 0.890, "emissive_a"), (0.156,  -0.098, 0.895, "emissive_b"),
        (-0.184,  0.005, 0.885, "emissive_a"),
    ]:
        add_tube(bm, uv_layer, [(Vector((vx, vy, vz + 0.036)), 0.012), (Vector((vx, vy, vz + 0.068)), 0.014)],
                 segs=8, region="metal_gold", mat_idx=M_METAL)
        add_uv_sphere(bm, uv_layer, (vx, vy, vz), (0.027, 0.027, 0.038), u_segs=10, v_segs=8, region=emreg, mat_idx=M_EMI)

    # Botanical leather satchel at left hip (+X) with herb sprigs
    sat_c = Vector((0.232, -0.015, 0.835))
    add_box(bm, uv_layer, sat_c, (0.11, 0.17, 0.16), rot_euler=(0.08, -0.12, -0.22), bevel=0.012, region="leather", mat_idx=M_FAB)
    add_box(bm, uv_layer, sat_c + Vector((0.048, 0.0, 0.02)), (0.022, 0.04, 0.045), rot_euler=(0.08, -0.12, -0.22), bevel=0.004, region="metal_gold", mat_idx=M_METAL)
    for ang, dz in [(-0.4, 0.088), (0.0, 0.105), (0.4, 0.090)]:
        add_box(bm, uv_layer, sat_c + Vector((0.01, ang * 0.08, dz)), (0.012, 0.044, 0.096),
                rot_euler=(ang * 0.7, 0.25, 0.0), region="detail_hero", mat_idx=M_FAB)

    # Graceful draped open-front shoulder shawl cape curving down into chest brooch!
    shawl_grid = []
    for ri in range(6):
        t = ri / 5.0
        z = lerp(1.47, 1.15, t)
        rad_x = lerp(0.118, 0.285, t)
        rad_y = lerp(0.108, 0.195, t)
        row = []
        for ci in range(13):
            # Leaves a flattering open V gap right down the center front
            a = lerp(-math.pi * 0.42, math.pi * 1.42, ci / 12.0)
            drop = 0.055 * t * math.sin(a * 0.5)
            row.append(Vector((math.cos(a) * rad_x, math.sin(a) * rad_y + 0.012, z - drop)))
        shawl_grid.append(row)
    add_solid_sheet(bm, uv_layer, shawl_grid, 0.016, "fabric_sec", M_FAB)
    add_gem_octa(bm, uv_layer, (0.0, -0.155, 1.37), 0.024, 0.015, 0.035, region="emissive_a", mat_idx=M_EMI)
    # Shoulder gold trim edge
    add_torus(bm, uv_layer, (0.0, 0.012, 1.462), 0.122, 0.012, maj_seg=18, min_seg=5, region="metal_gold", mat_idx=M_METAL)

    # Head inside deep pointed alchemist hood
    hc = Vector((0.0, -0.010, 1.595))
    add_stylized_head(bm, uv_layer, hc, scale_x=0.91, scale_y=0.95, scale_z=0.96,
                      jaw_width=0.82, cheek_full=0.92, yaw=-0.05, pitch=0.02, show_ears=False, hair_mat=M_FAB)
    for sgn in (-1, 1):
        add_tube(bm, uv_layer, [
            (hc + Vector((sgn * 0.070, -0.042, 0.060)), 0.016),
            (hc + Vector((sgn * 0.084, -0.056, -0.015)), 0.015),
            (hc + Vector((sgn * 0.080, -0.048, -0.105)), 0.011),
        ], segs=6, region="hair", mat_idx=M_FAB)

    hood_rings = []
    for cx, cy, cz, rx, rz, rx_tilt in [
        (0.0, -0.050, 1.595, 0.138, 0.150, 0.0), (0.0, -0.005, 1.615, 0.152, 0.162, 0.08),
        (0.0,  0.062, 1.628, 0.148, 0.148, 0.25), (0.0,  0.145, 1.622, 0.112, 0.112, 0.45),
        (0.0,  0.228, 1.588, 0.058, 0.060, 0.72), (0.0,  0.298, 1.525, 0.016, 0.016, 0.92),
    ]:
        rot_h = Euler((math.pi * 0.5 + rx_tilt, 0, 0), "XYZ").to_matrix()
        hood_rings.append([Vector((cx, cy, cz)) + rot_h @ Vector((math.cos(2 * math.pi * s / 16) * rx, math.sin(2 * math.pi * s / 16) * rz, 0.0))
                           for s in range(16)])
    add_loft(bm, uv_layer, hood_rings, "fabric_sec", M_FAB, cap_start=False, cap_end=True, smooth=True)
    add_torus(bm, uv_layer, (0.0, -0.048, 1.595), 0.142, 0.012, maj_seg=20, min_seg=5, rot_euler=(math.pi * 0.48, 0, 0), region="metal_gold", mat_idx=M_METAL)

    # Arms + gold wrist cuffs + hands
    add_tube(bm, uv_layer, [
        (Vector((-0.20, 0.005, 1.35)), 0.068), (Vector((-0.29, -0.05, 1.18)), 0.064), (Vector((-0.34, -0.22, 1.15)), 0.070),
    ], segs=12, region="fabric_main", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (-0.338, -0.21, 1.152), 0.064, 0.010, maj_seg=14, min_seg=5, rot_euler=(1.45, 0, 0), region="metal_gold", mat_idx=M_METAL)
    add_sculpted_hand(bm, uv_layer, (-0.345, -0.225, 1.15), (0.0, -0.95, -0.1), (0.95, 0.0, 0.0), scale=0.90, curled=0.85)

    add_tube(bm, uv_layer, [
        (Vector((0.20, 0.005, 1.35)), 0.068), (Vector((0.26, -0.04, 1.17)), 0.064), (Vector((0.21, -0.23, 1.19)), 0.066),
    ], segs=12, region="fabric_main", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (0.214, -0.22, 1.188), 0.062, 0.010, maj_seg=14, min_seg=5, rot_euler=(1.4, -0.2, 0.25), region="metal_gold", mat_idx=M_METAL)
    add_sculpted_hand(bm, uv_layer, (0.205, -0.24, 1.195), (-0.25, -0.88, 0.35), (0.0, 0.35, 0.94), scale=0.90, curled=0.7)

    # Raised amber elixir flask
    fl_c = Vector((0.185, -0.32, 1.255))
    add_uv_sphere(bm, uv_layer, fl_c, (0.044, 0.044, 0.050), u_segs=12, v_segs=9, region="emissive_b", mat_idx=M_EMI)
    add_tube(bm, uv_layer, [(fl_c + Vector((0, 0, 0.040)), 0.016), (fl_c + Vector((0, 0, 0.090)), 0.019)],
             segs=8, region="metal_gold", mat_idx=M_METAL)

    # Ornate crooked brass lantern-staff grounded at Z=0.0
    sx, sy = -0.345, -0.285
    add_tube(bm, uv_layer, [
        (Vector((sx, sy, 0.0)), 0.020), (Vector((sx, sy, 1.15)), 0.017), (Vector((sx, sy, 1.56)), 0.018),
        (Vector((sx - 0.01, sy - 0.04, 1.72)), 0.017), (Vector((sx - 0.02, sy - 0.14, 1.78)), 0.015),
        (Vector((sx - 0.02, sy - 0.24, 1.70)), 0.012),
    ], segs=10, region="metal_gold", mat_idx=M_METAL)
    lan_c = Vector((sx - 0.02, sy - 0.24, 1.52))
    add_tube(bm, uv_layer, [(Vector((sx - 0.02, sy - 0.24, 1.70)), 0.006), (lan_c + Vector((0, 0, 0.088)), 0.006)],
             segs=6, region="metal_gold", mat_idx=M_METAL)
    add_torus(bm, uv_layer, lan_c + Vector((0, 0, 0.055)), 0.064, 0.011, maj_seg=14, min_seg=5, region="metal_gold", mat_idx=M_METAL)
    add_torus(bm, uv_layer, lan_c - Vector((0, 0, 0.055)), 0.064, 0.011, maj_seg=14, min_seg=5, region="metal_gold", mat_idx=M_METAL)
    add_gem_octa(bm, uv_layer, lan_c, 0.058, 0.058, 0.084, region="emissive_a", mat_idx=M_EMI)


def build_star_tavern_keeper(bm, uv_layer):
    add_sculpted_boot(bm, uv_layer, -0.145, -0.01, yaw=0.16, top_z=0.35, calf_r=0.078, ankle_r=0.060, region="leather", mat_idx=M_FAB)
    add_sculpted_boot(bm, uv_layer, 0.145, 0.01, yaw=-0.16, top_z=0.35, calf_r=0.078, ankle_r=0.060, region="leather", mat_idx=M_FAB)
    for sgn, fx in [(-1, -0.145), (1, 0.145)]:
        add_loft(bm, uv_layer, [
            _ring_ellipse(fx, 0.01, 0.34, 0.088, 0.095, 14),
            _ring_ellipse(fx * 0.88, 0.01, 0.65, 0.105, 0.112, 14),
            _ring_ellipse(sgn * 0.11, 0.01, 0.90, 0.118, 0.125, 14),
        ], "leather", M_FAB)

    # Sturdy barrel-chested burgundy waistcoat torso
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.00,  0.88, 0.238, 0.198, 22),
        _ring_ellipse(0, -0.01, 1.06, 0.258, 0.222, 22),
        _ring_ellipse(0, -0.005, 1.28, 0.270, 0.208, 22),
        _ring_ellipse(0, 0.005, 1.44, 0.288, 0.186, 22),
        _ring_ellipse(0, 0.010, 1.52, 0.195, 0.140, 22),
        _ring_ellipse(0, 0.010, 1.56, 0.098, 0.095, 22),
    ], "fabric_main", M_FAB, cap_start=True, cap_end=True)

    # Snug tailored cream V-neck shirt collar + warm brass brooch clasp
    add_solid_sheet(bm, uv_layer, [
        [Vector((-0.068, -0.180, 1.485)), Vector((0.0, -0.194, 1.490)), Vector((0.068, -0.180, 1.485))],
        [Vector((-0.022, -0.204, 1.385)), Vector((0.0, -0.208, 1.375)), Vector((0.022, -0.204, 1.385))],
    ], 0.010, "fabric_sec", M_FAB)
    add_uv_sphere(bm, uv_layer, (0.0, -0.211, 1.385), (0.020, 0.012, 0.022), u_segs=8, v_segs=6, region="metal_gold", mat_idx=M_METAL)
    for sgn in (-1, 1):
        add_tube(bm, uv_layer, [
            (Vector((sgn * 0.078, -0.178, 1.488)), 0.014, 0.008),
            (Vector((sgn * 0.032, -0.208, 1.380)), 0.013, 0.008),
        ], segs=6, region="metal_gold", mat_idx=M_METAL)
    for bz in (1.03, 1.13, 1.23, 1.33):
        by = -0.228 if bz < 1.22 else -0.216
        add_uv_sphere(bm, uv_layer, (0.0, by, bz), (0.016, 0.012, 0.016), u_segs=8, v_segs=6, region="metal_gold", mat_idx=M_METAL)

    # Sturdy full apron wrapped cleanly around waist/legs w/ gold hem strip
    apron_grid = [[Vector((math.cos(lerp(math.pi * 1.14, math.pi * 1.86, ci / 8.0)) * lerp(0.268, 0.305, ri / 6.0),
                           math.sin(lerp(math.pi * 1.14, math.pi * 1.86, ci / 8.0)) * lerp(0.236, 0.248, ri / 6.0),
                           lerp(0.96, 0.34, ri / 6.0))) for ci in range(9)] for ri in range(7)]
    add_solid_sheet(bm, uv_layer, apron_grid, 0.018, "fabric_sec", M_FAB)
    # Apron bottom trim band
    apron_hem = [[Vector((math.cos(lerp(math.pi * 1.14, math.pi * 1.86, ci / 8.0)) * 0.306,
                          math.sin(lerp(math.pi * 1.14, math.pi * 1.86, ci / 8.0)) * 0.249,
                          lerp(0.34, 0.27, ri))) for ci in range(9)] for ri in (0.0, 1.0)]
    add_solid_sheet(bm, uv_layer, apron_hem, 0.020, "hem_sec", M_FAB)

    # Thick leather belt + gleaming brass star emblem buckle!
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, -0.01, 0.92, 0.262, 0.232, 20),
        _ring_ellipse(0, -0.01, 1.00, 0.265, 0.235, 20),
    ], "leather", M_FAB)
    add_box(bm, uv_layer, (0.0, -0.242, 0.96), (0.125, 0.028, 0.096), bevel=0.008, region="metal_gold", mat_idx=M_METAL, smooth=True)
    add_gem_octa(bm, uv_layer, (0.0, -0.258, 0.96), 0.024, 0.012, 0.028, region="emissive_b", mat_idx=M_EMI)

    # Rolled-up cream shirt sleeves + cuffs + sturdy bare forearms + leather wrist bracer
    add_tube(bm, uv_layer, [(Vector((-0.265, 0.005, 1.42)), 0.096), (Vector((-0.365, 0.00, 1.24)), 0.088)],
             segs=12, region="fabric_sec", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (-0.362, 0.00, 1.245), 0.084, 0.018, maj_seg=14, min_seg=6, rot_euler=(0.0, 0.50, 0.0), region="fabric_sec", mat_idx=M_FAB)
    add_tube(bm, uv_layer, [(Vector((-0.365, 0.00, 1.24)), 0.072), (Vector((-0.385, -0.16, 1.10)), 0.058)],
             segs=10, region="skin", mat_idx=M_SKIN)
    add_sculpted_hand(bm, uv_layer, (-0.388, -0.168, 1.095), (-0.1, -0.92, -0.22), (0.92, -0.1, 0.2), scale=1.08, curled=0.35)

    add_tube(bm, uv_layer, [(Vector((0.265, 0.005, 1.42)), 0.096), (Vector((0.365, -0.04, 1.24)), 0.088)],
             segs=12, region="fabric_sec", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (0.362, -0.038, 1.245), 0.084, 0.018, maj_seg=14, min_seg=6, rot_euler=(0.15, -0.50, 0.0), region="fabric_sec", mat_idx=M_FAB)
    add_tube(bm, uv_layer, [(Vector((0.365, -0.04, 1.24)), 0.072), (Vector((0.305, -0.23, 1.28)), 0.058)],
             segs=10, region="skin", mat_idx=M_SKIN)
    add_sculpted_hand(bm, uv_layer, (0.302, -0.235, 1.285), (0.05, -0.88, 0.28), (0.0, 0.25, 0.96), scale=1.08, curled=0.18)

    # Jovial head + thick auburn hair & beard
    hc = Vector((0.0, -0.006, 1.678))
    add_stylized_head(bm, uv_layer, hc, scale_x=1.08, scale_y=1.05, scale_z=1.00,
                      jaw_width=1.18, cheek_full=1.22, yaw=0.04, pitch=-0.02, brow_offset_z=0.006, stern_brow=-0.35, hair_mat=M_FAB)
    add_hair_cap_and_locks(bm, uv_layer, hc, "tavern_tousled", scale_x=1.08, scale_y=1.05, scale_z=1.00, yaw=0.04, pitch=-0.02, mat_idx=M_FAB)

    # Polished brass starlight tray + tall glowing amber tankard + cyan tonic decanter
    tray_c = Vector((0.295, -0.325, 1.325))
    add_loft(bm, uv_layer, [
        _ring_ellipse(tray_c.x, tray_c.y, tray_c.z - 0.012, 0.165, 0.165, 22),
        _ring_ellipse(tray_c.x, tray_c.y, tray_c.z + 0.002, 0.188, 0.188, 22),
        _ring_ellipse(tray_c.x, tray_c.y, tray_c.z + 0.024, 0.195, 0.195, 22),
    ], "metal_gold", M_METAL, cap_start=True, cap_end=True)

    mc = tray_c + Vector((-0.055, -0.025, 0.005))
    add_loft(bm, uv_layer, [
        _ring_ellipse(mc.x, mc.y, mc.z, 0.062, 0.062, 16),
        _ring_ellipse(mc.x, mc.y, mc.z + 0.165, 0.054, 0.054, 16),
    ], "emissive_b", M_EMI, cap_start=True, cap_end=True)
    for hz in (0.025, 0.145):
        add_torus(bm, uv_layer, (mc.x, mc.y, mc.z + hz), 0.060, 0.009, maj_seg=16, min_seg=5, region="metal_gold", mat_idx=M_METAL)
    add_uv_sphere(bm, uv_layer, (mc.x, mc.y, mc.z + 0.175), (0.058, 0.058, 0.028), u_segs=12, v_segs=6, region="emissive_b", mat_idx=M_EMI)
    add_tube(bm, uv_layer, [
        (Vector((mc.x + 0.055, mc.y, mc.z + 0.14)), 0.011), (Vector((mc.x + 0.095, mc.y, mc.z + 0.10)), 0.011),
        (Vector((mc.x + 0.095, mc.y, mc.z + 0.05)), 0.011), (Vector((mc.x + 0.058, mc.y, mc.z + 0.028)), 0.011),
    ], segs=7, region="metal_gold", mat_idx=M_METAL)

    dc = tray_c + Vector((0.085, 0.045, 0.005))
    add_loft(bm, uv_layer, [
        _ring_ellipse(dc.x, dc.y, dc.z, 0.045, 0.045, 14),
        _ring_ellipse(dc.x, dc.y, dc.z + 0.085, 0.048, 0.048, 14),
        _ring_ellipse(dc.x, dc.y, dc.z + 0.15, 0.018, 0.018, 14),
        _ring_ellipse(dc.x, dc.y, dc.z + 0.195, 0.022, 0.022, 14),
    ], "emissive_a", M_EMI, cap_start=True, cap_end=True)


def build_citadel_sentinel(bm, uv_layer):
    add_sculpted_boot(bm, uv_layer, -0.145, -0.01, yaw=0.14, top_z=0.46, calf_r=0.084, ankle_r=0.062,
                      region="metal_dark", mat_idx=M_ARMOR, trim_mat=M_METAL, is_armor=True)
    add_sculpted_boot(bm, uv_layer, 0.145, 0.01, yaw=-0.14, top_z=0.46, calf_r=0.084, ankle_r=0.062,
                      region="metal_dark", mat_idx=M_ARMOR, trim_mat=M_METAL, is_armor=True)
    for sgn, fx in [(-1, -0.142), (1, 0.142)]:
        add_box(bm, uv_layer, (fx, -0.095, 0.49), (0.100, 0.056, 0.115), bevel=0.014, region="metal_gold", mat_idx=M_METAL, smooth=True)
        add_loft(bm, uv_layer, [
            _ring_ellipse(fx, 0.01, 0.49, 0.094, 0.100, 16),
            _ring_ellipse(fx * 0.90, 0.01, 0.92, 0.114, 0.120, 16),
        ], "fabric_main", M_FAB)

    # Strong sculpted V-taper armored obsidian cuirass
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.005, 0.90, 0.196, 0.156, 22),
        _ring_ellipse(0, 0.005, 1.06, 0.186, 0.150, 22),
        _ring_ellipse(0, -0.012, 1.28, 0.248, 0.178, 22),
        _ring_ellipse(0, 0.00, 1.46, 0.298, 0.178, 22),
        _ring_ellipse(0, 0.008, 1.54, 0.186, 0.132, 22),
    ], "metal_dark", M_ARMOR, cap_start=True, cap_end=True)

    # Layered gold pectoral plate + cyan arcane core + beveled ribs
    add_box(bm, uv_layer, (0.0, -0.168, 1.335), (0.29, 0.056, 0.205), rot_euler=(-0.12, 0, 0), bevel=0.018, region="metal_gold", mat_idx=M_METAL, smooth=True)
    add_gem_octa(bm, uv_layer, (0.0, -0.202, 1.34), 0.038, 0.020, 0.056, region="emissive_a", mat_idx=M_EMI)
    for rz in (1.12, 1.20):
        add_torus(bm, uv_layer, (0, 0.002, rz), 0.190, 0.010, maj_seg=20, min_seg=5, region="metal_gold", mat_idx=M_METAL)

    # Golden segmented armored waist belt + snugly fitted flared hip tassets!
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.005, 0.92, 0.206, 0.166, 20),
        _ring_ellipse(0, 0.005, 1.02, 0.206, 0.164, 20),
    ], "metal_gold", M_METAL)
    for sgn in (-1, 1):
        add_box(bm, uv_layer, (sgn * 0.192, 0.0, 0.80), (0.044, 0.235, 0.28), rot_euler=(0, sgn * 0.14, 0), bevel=0.012, region="metal_dark", mat_idx=M_ARMOR, smooth=True)
        add_box(bm, uv_layer, (sgn * 0.212, 0.0, 0.80), (0.016, 0.240, 0.24), rot_euler=(0, sgn * 0.14, 0), bevel=0.006, region="metal_gold", mat_idx=M_METAL, smooth=True)

    # Heraldic crimson front & back tabards (properly aspect-mapped starburst crest!)
    for sgn_y in (-1, 1):
        tab_grid = [[Vector((-lerp(0.118, 0.145, ri / 5.0), sgn_y * lerp(0.172, 0.196, ri / 5.0), lerp(0.95, 0.24, ri / 5.0))),
                     Vector((0, sgn_y * (lerp(0.172, 0.196, ri / 5.0) + 0.015), lerp(0.95, 0.24, ri / 5.0))),
                     Vector((lerp(0.118, 0.145, ri / 5.0), sgn_y * lerp(0.172, 0.196, ri / 5.0), lerp(0.95, 0.24, ri / 5.0)))]
                    for ri in range(6)]
        add_solid_sheet(bm, uv_layer, tab_grid, 0.018, "detail_hero" if sgn_y < 0 else "fabric_sec", M_FAB,
                        u_range=(0.20, 0.80), v_range=(0.04, 0.96))

    # Dramatic layered ceremonial pauldrons
    for sgn in (-1, 1):
        add_loft(bm, uv_layer, [
            _ring_ellipse(sgn * 0.305, 0.0, 1.38, 0.138, 0.158, 16, rot_y=sgn * 0.55),
            _ring_ellipse(sgn * 0.348, 0.0, 1.49, 0.128, 0.146, 16, rot_y=sgn * 0.35),
            _ring_ellipse(sgn * 0.295, 0.0, 1.565, 0.090, 0.098, 16, rot_y=sgn * 0.20),
        ], "metal_dark", M_ARMOR)
        add_torus(bm, uv_layer, (sgn * 0.315, 0.0, 1.405), 0.144, 0.020, maj_seg=18, min_seg=6, rot_euler=(0, sgn * 0.55, 0), region="metal_gold", mat_idx=M_METAL)
        add_torus(bm, uv_layer, (sgn * 0.340, 0.0, 1.495), 0.132, 0.014, maj_seg=16, min_seg=5, rot_euler=(0, sgn * 0.35, 0), region="metal_gold", mat_idx=M_METAL)

    # Armored arms + gauntlets
    add_tube(bm, uv_layer, [
        (Vector((-0.29, 0.0, 1.42)), 0.084), (Vector((-0.38, -0.02, 1.24)), 0.074), (Vector((-0.40, -0.18, 1.22)), 0.080),
    ], segs=12, region="metal_dark", mat_idx=M_ARMOR)
    add_sculpted_hand(bm, uv_layer, (-0.402, -0.188, 1.22), (0.0, -0.95, 0.0), (0.95, 0.0, 0.0), scale=1.05, region="metal_gold", mat_idx=M_METAL, curled=0.88)

    add_tube(bm, uv_layer, [
        (Vector((0.29, 0.0, 1.42)), 0.084), (Vector((0.37, 0.02, 1.22)), 0.074), (Vector((0.24, -0.08, 1.00)), 0.078),
    ], segs=12, region="metal_dark", mat_idx=M_ARMOR)
    add_sculpted_hand(bm, uv_layer, (0.232, -0.095, 0.992), (-0.75, -0.60, -0.15), (0.0, -0.25, 0.96), scale=1.05, region="metal_gold", mat_idx=M_METAL, curled=0.75)

    # Armored gorget collar + Corinthian plumed helm with BOLD glowing cyan visor slit!
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.008, 1.50, 0.138, 0.128, 18),
        _ring_ellipse(0, 0.008, 1.59, 0.120, 0.116, 18),
    ], "metal_gold", M_METAL)
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, -0.002, 1.59, 0.116, 0.128, 22),
        _ring_ellipse(0,  0.000, 1.68, 0.130, 0.140, 22),
        _ring_ellipse(0,  0.004, 1.77, 0.128, 0.138, 22),
        _ring_ellipse(0,  0.008, 1.84, 0.086, 0.094, 22),
        _ring_ellipse(0,  0.010, 1.878, 0.026, 0.032, 22),
    ], "metal_dark", M_ARMOR, cap_start=True, cap_end=True)
    # Prominent glowing cyan visor slit clearly visible ABOVE cheek guards!
    add_box(bm, uv_layer, (0.0, -0.138, 1.732), (0.162, 0.024, 0.032), bevel=0.005, region="emissive_a", mat_idx=M_EMI)
    # Sleek golden cheek guards below visor + brow V-arch above visor
    for sgn in (-1, 1):
        add_box(bm, uv_layer, (sgn * 0.068, -0.114, 1.652), (0.072, 0.036, 0.092), rot_euler=(0.08, 0, sgn * 0.35), bevel=0.008, region="metal_gold", mat_idx=M_METAL, smooth=True)
    add_box(bm, uv_layer, (0.0, -0.142, 1.762), (0.168, 0.028, 0.022), bevel=0.005, region="metal_gold", mat_idx=M_METAL)
    add_box(bm, uv_layer, (0.0, -0.148, 1.678), (0.020, 0.022, 0.068), bevel=0.004, region="metal_gold", mat_idx=M_METAL)
    add_box(bm, uv_layer, (0.0, 0.010, 1.886), (0.028, 0.195, 0.044), bevel=0.006, region="metal_gold", mat_idx=M_METAL)

    # Tall sweeping ceremonial teal-cyan horsehair plume crest
    add_tube(bm, uv_layer, [
        (Vector((0.0, -0.095, 1.87)), 0.020, 0.028), (Vector((0.0, -0.025, 1.918)), 0.028, 0.044),
        (Vector((0.0,  0.075, 1.922)), 0.030, 0.050), (Vector((0.0,  0.175, 1.845)), 0.026, 0.044),
        (Vector((0.0,  0.232, 1.685)), 0.022, 0.038), (Vector((0.0,  0.248, 1.535)), 0.014, 0.024),
    ], segs=12, region="hair", mat_idx=M_FAB)

    # Sweeping crimson heraldic cape
    cape = [[Vector((-lerp(0.25, 0.36, ri / 6.0), lerp(0.175, 0.315, ri / 6.0) - 0.04, lerp(1.50, 0.22, ri / 6.0))),
             Vector((0, lerp(0.175, 0.315, ri / 6.0) + 0.015, lerp(1.50, 0.22, ri / 6.0))),
             Vector((lerp(0.25, 0.36, ri / 6.0), lerp(0.175, 0.315, ri / 6.0) - 0.04, lerp(1.50, 0.22, ri / 6.0)))]
            for ri in range(7)]
    add_solid_sheet(bm, uv_layer, cape, 0.018, "fabric_sec", M_FAB)

    # Tall ornate Imperial Halberd with gleaming cold steel blade!
    hx, hy = -0.405, -0.255
    add_tube(bm, uv_layer, [(Vector((hx, hy, 0.0)), 0.020), (Vector((hx, hy, 1.72)), 0.018), (Vector((hx, hy, 1.88)), 0.026)],
             segs=10, region="metal_dark", mat_idx=M_ARMOR)
    add_gem_octa(bm, uv_layer, (hx, hy, 1.895), 0.036, 0.026, 0.056, region="emissive_a", mat_idx=M_EMI)
    # Gleaming brushed silver-steel spearhead & crescent axe blade!
    add_loft(bm, uv_layer, [
        [Vector((hx - 0.034, hy, 1.94)), Vector((hx, hy - 0.020, 1.94)), Vector((hx + 0.034, hy, 1.94)), Vector((hx, hy + 0.020, 1.94))],
        [Vector((hx - 0.022, hy, 2.08)), Vector((hx, hy - 0.012, 2.08)), Vector((hx + 0.022, hy, 2.08)), Vector((hx, hy + 0.012, 2.08))],
        [Vector((hx, hy, 2.24)), Vector((hx, hy, 2.24)), Vector((hx, hy, 2.24)), Vector((hx, hy, 2.24))],
    ], "steel_blade", M_METAL, cap_start=True, cap_end=False, smooth=False)
    axe_grid = [
        [Vector((hx - 0.02, hy, 1.77)), Vector((hx - 0.14, hy, 1.73)), Vector((hx - 0.22, hy, 1.64))],
        [Vector((hx - 0.02, hy, 1.88)), Vector((hx - 0.18, hy, 1.88)), Vector((hx - 0.26, hy, 1.86))],
        [Vector((hx - 0.02, hy, 1.97)), Vector((hx - 0.14, hy, 2.01)), Vector((hx - 0.21, hy, 2.08))],
    ]
    add_solid_sheet(bm, uv_layer, axe_grid, 0.016, "steel_blade", M_METAL, smooth=False)
    add_box(bm, uv_layer, (hx + 0.095, hy, 1.88), (0.145, 0.018, 0.042), rot_euler=(0, -0.25, 0), bevel=0.005, region="metal_gold", mat_idx=M_METAL)


def build_guild_contractor(bm, uv_layer):
    add_sculpted_boot(bm, uv_layer, -0.115, -0.02, yaw=0.12, top_z=0.45, calf_r=0.068, ankle_r=0.050, region="leather", mat_idx=M_FAB)
    add_sculpted_boot(bm, uv_layer, 0.120, 0.025, yaw=-0.16, top_z=0.45, calf_r=0.068, ankle_r=0.050, region="leather", mat_idx=M_FAB)
    for sgn, fx, fy in [(-1, -0.115, -0.02), (1, 0.120, 0.025)]:
        add_loft(bm, uv_layer, [
            _ring_ellipse(fx, fy + 0.01, 0.43, 0.072, 0.078, 14),
            _ring_ellipse(fx * 0.88, fy * 0.5, 0.68, 0.084, 0.090, 14),
            _ring_ellipse(sgn * 0.09, 0.005, 0.92, 0.096, 0.102, 14),
        ], "leather", M_FAB)

    # Belted slate expedition coat w/ bronze hem border
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.01, 0.46, 0.288, 0.218, 22, fold_amp=0.03, fold_n=8),
        _ring_ellipse(0, 0.01, 0.56, 0.268, 0.204, 22, fold_amp=0.024, fold_n=8),
    ], "hem_border", M_FAB, cap_start=True, cap_end=False)
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.01, 0.56, 0.268, 0.204, 22, fold_amp=0.024, fold_n=8),
        _ring_ellipse(0, 0.01, 0.74, 0.232, 0.178, 22),
        _ring_ellipse(0, 0.005, 0.96, 0.165, 0.132, 22),
        _ring_ellipse(0, 0.00, 1.24, 0.188, 0.146, 22),
        _ring_ellipse(0, 0.005, 1.42, 0.232, 0.148, 22),
        _ring_ellipse(0, 0.01, 1.49, 0.105, 0.096, 22),
    ], "fabric_main", M_FAB, cap_start=False, cap_end=True)

    # Coat lapels & bronze buttons
    for bz in (1.08, 1.19, 1.30):
        for sgn in (-1, 1):
            add_uv_sphere(bm, uv_layer, (sgn * 0.055, -0.148, bz), (0.011, 0.008, 0.011), u_segs=6, v_segs=5, region="metal_gold", mat_idx=M_METAL)

    # Wide expedition belt + bronze buckle + crossbody bandolier strap
    add_loft(bm, uv_layer, [
        _ring_ellipse(0, 0.005, 0.95, 0.176, 0.142, 20),
        _ring_ellipse(0, 0.005, 1.04, 0.172, 0.138, 20),
    ], "leather", M_FAB)
    add_box(bm, uv_layer, (0.0, -0.148, 0.995), (0.092, 0.026, 0.084), bevel=0.008, region="metal_gold", mat_idx=M_METAL, smooth=True)
    add_tube(bm, uv_layer, [
        (Vector((-0.148, -0.128, 1.43)), 0.025, 0.010),
        (Vector((-0.02, -0.160, 1.25)), 0.025, 0.010),
        (Vector((0.128, -0.150, 1.02)), 0.025, 0.010),
    ], segs=8, region="leather", mat_idx=M_FAB)

    # Tailored open-front weathered leather shoulder capelet with bronze edge trim
    c_grid = []
    for ri in range(6):
        t = ri / 5.0
        z = lerp(1.50, 1.21, t)
        rx = lerp(0.115, 0.282, t)
        ry = lerp(0.105, 0.192, t)
        row = []
        for ci in range(13):
            a = lerp(-math.pi * 0.36, math.pi * 1.36, ci / 12.0)
            drop = 0.045 * t * math.sin(a * 0.5)
            row.append(Vector((math.cos(a) * rx, math.sin(a) * ry + 0.012, z - drop)))
        c_grid.append(row)
    add_solid_sheet(bm, uv_layer, c_grid, 0.016, "fabric_sec", M_FAB)
    add_torus(bm, uv_layer, (0.0, 0.010, 1.502), 0.118, 0.012, maj_seg=18, min_seg=5, region="metal_gold", mat_idx=M_METAL)
    for sgn in (-1, 1):
        add_tube(bm, uv_layer, [
            (Vector((sgn * 0.052, -0.102, 1.49)), 0.010),
            (Vector((sgn * 0.108, -0.162, 1.35)), 0.010),
            (Vector((sgn * 0.125, -0.168, 1.23)), 0.010),
        ], segs=6, region="metal_gold", mat_idx=M_METAL)

    # Oversized gleaming brass compass rose badge on left chest (+X)
    bc = Vector((0.118, -0.176, 1.355))
    add_torus(bm, uv_layer, bc, 0.044, 0.010, maj_seg=18, min_seg=5, rot_euler=(math.pi * 0.45, -0.18, 0.28), region="metal_gold", mat_idx=M_METAL)
    add_uv_sphere(bm, uv_layer, bc + Vector((0, -0.002, 0)), (0.036, 0.009, 0.036), u_segs=12, v_segs=7, region="detail_hero", mat_idx=M_METAL)
    add_gem_octa(bm, uv_layer, bc + Vector((0, -0.012, 0)), 0.013, 0.009, 0.020, region="emissive_b", mat_idx=M_EMI)

    # Scroll quiver strapped at rear-left hip holding 3 rolled parchment charter scrolls
    qc = Vector((0.212, 0.068, 0.90))
    add_tube(bm, uv_layer, [(qc + Vector((0, 0, -0.14)), 0.056), (qc + Vector((0.02, 0.04, 0.12)), 0.062)],
             segs=12, region="leather", mat_idx=M_FAB)
    for ox, oy, oz in [(-0.022, 0.015, 0.18), (0.020, 0.025, 0.195), (0.0, -0.012, 0.165)]:
        add_tube(bm, uv_layer, [(qc + Vector((ox, oy, 0.08)), 0.020), (qc + Vector((ox + 0.025, oy + 0.04, oz + 0.09)), 0.020)],
                 segs=8, region="detail_hero", mat_idx=M_FAB)

    # Arms + leather field gloves + cuffs
    add_tube(bm, uv_layer, [(Vector((-0.22, 0.005, 1.41)), 0.068), (Vector((-0.285, -0.04, 1.21)), 0.058), (Vector((-0.225, -0.23, 1.16)), 0.052)],
             segs=12, region="fabric_main", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (-0.230, -0.215, 1.165), 0.052, 0.010, maj_seg=14, min_seg=5, rot_euler=(1.35, 0, -0.25), region="metal_gold", mat_idx=M_METAL)
    add_sculpted_hand(bm, uv_layer, (-0.220, -0.238, 1.162), (0.28, -0.88, 0.25), (0.0, 0.25, 0.96), scale=0.95, region="leather", mat_idx=M_FAB, curled=0.35)

    add_tube(bm, uv_layer, [(Vector((0.22, 0.005, 1.41)), 0.068), (Vector((0.295, -0.02, 1.21)), 0.058), (Vector((0.205, -0.20, 1.12)), 0.052)],
             segs=12, region="fabric_main", mat_idx=M_FAB)
    add_torus(bm, uv_layer, (0.212, -0.188, 1.125), 0.052, 0.010, maj_seg=14, min_seg=5, rot_euler=(1.3, 0, 0.35), region="metal_gold", mat_idx=M_METAL)
    add_sculpted_hand(bm, uv_layer, (0.198, -0.208, 1.125), (-0.45, -0.82, 0.25), (0.0, 0.28, 0.95), scale=0.95, region="leather", mat_idx=M_FAB, curled=0.72)

    # Head + windswept chestnut ponytail
    hc = Vector((0.0, -0.006, 1.655))
    add_stylized_head(bm, uv_layer, hc, scale_x=0.94, scale_y=0.98, scale_z=0.98,
                      jaw_width=0.90, cheek_full=0.94, yaw=-0.08, pitch=0.01, stern_brow=0.25, hair_mat=M_FAB)
    add_hair_cap_and_locks(bm, uv_layer, hc, "contractor_pony", scale_x=0.94, scale_y=0.98, scale_z=0.98,
                           yaw=-0.08, pitch=0.01, mat_idx=M_FAB, trim_mat=M_METAL)

    # Open illuminated brass expedition compass in right hand
    cp = Vector((-0.185, -0.325, 1.205))
    add_loft(bm, uv_layer, [
        _ring_ellipse(cp.x, cp.y, cp.z - 0.012, 0.058, 0.058, 16),
        _ring_ellipse(cp.x, cp.y, cp.z + 0.010, 0.062, 0.062, 16),
    ], "metal_gold", M_METAL, cap_start=True, cap_end=True)
    add_uv_sphere(bm, uv_layer, (cp.x, cp.y, cp.z + 0.014), (0.048, 0.048, 0.008), u_segs=12, v_segs=5, region="emissive_b", mat_idx=M_EMI)
    add_box(bm, uv_layer, (cp.x, cp.y + 0.055, cp.z + 0.058), (0.092, 0.012, 0.092), rot_euler=(-0.38, 0, 0.12), bevel=0.004, region="metal_gold", mat_idx=M_METAL)

    # Bundle of rolled parchment charter scrolls bound w/ crimson ribbon & gold wax seal
    for idx_s, oz in enumerate([0.0, 0.055]):
        p0 = Vector((0.26, -0.18, 1.15 + oz))
        p1 = Vector((0.06, -0.31, 1.24 + oz))
        add_tube(bm, uv_layer, [(p0, 0.028), (p1, 0.028)], segs=10, region="detail_hero", mat_idx=M_FAB)
        mid = (p0 + p1) * 0.5
        add_tube(bm, uv_layer, [(mid + (p0 - p1).normalized() * 0.016, 0.032), (mid - (p0 - p1).normalized() * 0.016, 0.032)],
                 segs=10, region="crimson_acc", mat_idx=M_FAB)
        if idx_s == 0:
            add_uv_sphere(bm, uv_layer, mid + Vector((0, -0.030, 0.015)), (0.018, 0.010, 0.018), u_segs=8, v_segs=6, region="emissive_b", mat_idx=M_EMI)


# ---------------------------------------------------------------------------
# 6 NPC SPECS
# ---------------------------------------------------------------------------
NPC_SPECS = [
    {"id": "npc_archon_banker", "builder": build_archon_banker, "seed": 101, "detail_kind": "ledger", "extra_armor_mat": False,
     "palette": {"fabric_main": "#18274a", "fabric_main_alt": "#29417a", "fabric_sec": "#203056", "fabric_sec_alt": "#d4a448",
                 "metal_gold": "#e0b350", "metal_dark": "#232a38", "skin": "#d6b092", "skin_shadow": "#ad8163",
                 "iris": "#38b4df", "lip": "#a8645a", "leather": "#3d2820", "hair": "#d5dae2", "hair_hi": "#f4f7ff",
                 "emissive_a": "#26e2ff", "emissive_b": "#ffd258", "detail_accent": "#1e3a6e"},
     "assigned_roles": ["Npc_Bank_Magister_NE", "Npc_Clan_Herald"]},
    {"id": "npc_prismatic_broker", "builder": build_prismatic_broker, "seed": 202, "detail_kind": "prism_grid", "extra_armor_mat": False,
     "palette": {"fabric_main": "#1a2430", "fabric_main_alt": "#105766", "fabric_sec": "#126d7a", "fabric_sec_alt": "#22a8b8",
                 "metal_gold": "#e6c068", "metal_dark": "#202736", "skin": "#cc9972", "skin_shadow": "#9b6b4b",
                 "iris": "#2ae6f2", "lip": "#aa5258", "leather": "#1f222c", "hair": "#1b2234", "hair_hi": "#3f94b8",
                 "emissive_a": "#28f0ff", "emissive_b": "#d456ff", "detail_accent": "#138090"},
     "assigned_roles": ["Npc_MasterBroker_Exchange", "Npc_Plaza_Merchant_W"]},
    {"id": "npc_aether_apothecary", "builder": build_aether_apothecary, "seed": 303, "detail_kind": "botanical", "extra_armor_mat": False,
     "palette": {"fabric_main": "#462258", "fabric_main_alt": "#66367e", "fabric_sec": "#196650", "fabric_sec_alt": "#2d9678",
                 "metal_gold": "#d2a24f", "metal_dark": "#2a3030", "skin": "#e6c3aa", "skin_shadow": "#bd9077",
                 "iris": "#24d4b8", "lip": "#b86870", "leather": "#603925", "hair": "#321c3c", "hair_hi": "#7f5098",
                 "emissive_a": "#2bf5e8", "emissive_b": "#ffae2c", "detail_accent": "#1d7a5e"},
     "assigned_roles": ["Npc_Apothecary_Alchemist_NW"]},
    {"id": "npc_star_tavern_keeper", "builder": build_star_tavern_keeper, "seed": 404, "detail_kind": "tavern_star", "extra_armor_mat": False,
     "palette": {"fabric_main": "#7c222e", "fabric_main_alt": "#a03644", "fabric_sec": "#e2d8c4", "fabric_sec_alt": "#bfb096",
                 "metal_gold": "#daa44a", "metal_dark": "#332a28", "skin": "#d6a078", "skin_shadow": "#aa6e4e",
                 "iris": "#54b052", "lip": "#ae6458", "leather": "#4f3222", "hair": "#8f4426", "hair_hi": "#d07440",
                 "emissive_a": "#36e2ff", "emissive_b": "#ffaa24", "detail_accent": "#9e2b38"},
     "assigned_roles": ["Npc_Tavern_Master_SW"]},
    {"id": "npc_citadel_sentinel", "builder": build_citadel_sentinel, "seed": 505, "detail_kind": "sentinel_crest", "extra_armor_mat": True,
     "palette": {"fabric_main": "#182438", "fabric_main_alt": "#283956", "fabric_sec": "#741d2b", "fabric_sec_alt": "#a02b3c",
                 "metal_gold": "#e8bc54", "metal_dark": "#262f40", "skin": "#c8a082", "skin_shadow": "#9c7458",
                 "iris": "#2ee8ff", "lip": "#a06058", "leather": "#262832", "hair": "#16a8be", "hair_hi": "#62f4ff",
                 "emissive_a": "#2ef0ff", "emissive_b": "#ffd25a", "detail_accent": "#7e1e2d"},
     "assigned_roles": ["Npc_Plaza_Sentinel_N", "Npc_DockAdmiral_Starport"]},
    {"id": "npc_guild_contractor", "builder": build_guild_contractor, "seed": 606, "detail_kind": "compass_map", "extra_armor_mat": False,
     "palette": {"fabric_main": "#2c4050", "fabric_main_alt": "#435e73", "fabric_sec": "#4e2d1b", "fabric_sec_alt": "#7a4a2c",
                 "metal_gold": "#d09248", "metal_dark": "#323a44", "skin": "#d1a27d", "skin_shadow": "#a17252",
                 "iris": "#52b480", "lip": "#a8625e", "leather": "#462918", "hair": "#5a3121", "hair_hi": "#9c5e3e",
                 "emissive_a": "#36dfff", "emissive_b": "#ffbe40", "detail_accent": "#98242c"},
     "assigned_roles": ["Npc_Magistrate_Contracts", "Npc_Forge_Artificer_SE"]},
]


# ---------------------------------------------------------------------------
# BUILD, EXPORT, 3-ROW QA SHEET
# ---------------------------------------------------------------------------
def build_single_npc(spec, used_guids):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    name = spec["id"]
    alb_path, nrm_path, emi_path = generate_npc_textures(spec)
    mats, mat_meta = build_npc_materials(spec, alb_path, nrm_path, emi_path)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    spec["builder"](bm, uv_layer)

    bm.verts.ensure_lookup_table()
    min_z = min(v.co.z for v in bm.verts)
    if abs(min_z) > 1e-4:
        bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0, 0, -min_z)))

    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    if hasattr(me, "use_auto_smooth"):
        me.use_auto_smooth = True
        me.auto_smooth_angle = math.radians(48.0)

    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    me.calc_loop_triangles()
    verts, polys, tris = len(me.vertices), len(me.polygons), len(me.loop_triangles)
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    mn = Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners)))
    mx = Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners)))
    size = mx - mn

    os.makedirs(OUT_MODELS_DIR, exist_ok=True)
    fbx_path = os.path.join(OUT_MODELS_DIR, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"MESH"},
        bake_space_transform=True,
        apply_scale_options="FBX_SCALE_ALL",
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="STRIP",
        embed_textures=False,
    )

    fbx_guid = write_fbx_meta(fbx_path, used_guids)
    alb_guid = write_png_meta(alb_path, used_guids, is_normal=False)
    nrm_guid = write_png_meta(nrm_path, used_guids, is_normal=True)
    emi_guid = write_png_meta(emi_path, used_guids, is_normal=False)

    assert 3000 <= tris <= 7200, f"{name} tri count {tris} outside 3k-7k target!"
    print(f"[BUILT] {name}: verts={verts} polys={polys} tris={tris} size=({size.x:.3f},{size.y:.3f},{size.z:.3f}) fbx_kb={os.path.getsize(fbx_path)/1024:.1f} guid={fbx_guid}", flush=True)

    return {
        "id": name, "fbx_path": fbx_path, "fbx_kb": round(os.path.getsize(fbx_path) / 1024.0, 1),
        "verts": verts, "polys": polys, "tris": tris,
        "min": [round(c, 3) for c in mn], "max": [round(c, 3) for c in mx], "size": [round(c, 3) for c in size],
        "fbx_guid": fbx_guid, "tex_guids": {"albedo": alb_guid, "normal": nrm_guid, "emissive": emi_guid},
        "assigned_roles": spec["assigned_roles"], "manifest_entries": mat_meta,
    }


def _rebind_materials_for_qa(obj, npc_id):
    img_alb = bpy.data.images.load(os.path.join(OUT_TEX_DIR, f"{npc_id}_albedo.png"), check_existing=True); img_alb.colorspace_settings.name = "sRGB"
    img_nrm = bpy.data.images.load(os.path.join(OUT_TEX_DIR, f"{npc_id}_normal.png"), check_existing=True); img_nrm.colorspace_settings.name = "Non-Color"
    img_emi = bpy.data.images.load(os.path.join(OUT_TEX_DIR, f"{npc_id}_emissive.png"), check_existing=True); img_emi.colorspace_settings.name = "sRGB"
    for mat in obj.data.materials:
        if mat is None:
            continue
        mat.use_nodes = True; nt = mat.node_tree; nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        mn = mat.name.lower()
        if "emissive" in mn:
            bsdf.inputs["Metallic"].default_value = 0.12; bsdf.inputs["Roughness"].default_value = 0.12
            te = nt.nodes.new("ShaderNodeTexImage"); te.image = img_emi
            nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 2.4
        elif "metal" in mn:
            bsdf.inputs["Metallic"].default_value = 0.88; bsdf.inputs["Roughness"].default_value = 0.24
        elif "armor" in mn:
            bsdf.inputs["Metallic"].default_value = 0.78; bsdf.inputs["Roughness"].default_value = 0.32
        elif "skin" in mn:
            bsdf.inputs["Metallic"].default_value = 0.0; bsdf.inputs["Roughness"].default_value = 0.56
        else:
            bsdf.inputs["Metallic"].default_value = 0.02; bsdf.inputs["Roughness"].default_value = 0.68
        ta = nt.nodes.new("ShaderNodeTexImage"); ta.image = img_alb; nt.links.new(ta.outputs["Color"], bsdf.inputs["Base Color"])
        tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = img_nrm
        nrm = nt.nodes.new("ShaderNodeNormalMap"); nrm.inputs["Strength"].default_value = 0.70
        nt.links.new(tn.outputs["Color"], nrm.inputs["Color"])
        nt.links.new(nrm.outputs["Normal"], bsdf.inputs["Normal"])
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])


def render_qa_sheet(reports):
    os.makedirs(os.path.dirname(QA_OUTPUT_PATH), exist_ok=True)
    scratch_dir = "/home/antigravity/.gemini/jetski/brain/4d2400144bcc824da39d28054af3a4dc/scratch"
    os.makedirs(scratch_dir, exist_ok=True)

    panels = [
        ("front",    (0.0, -9.85, 1.14), (math.radians(89.5), 0.0, 0.0), 43, 0.0,   1680, 600, "FRONT LINEUP (-Y -> Unity +Z)"),
        ("threeq",   (0.0, -9.85, 1.20), (math.radians(86.2), 0.0, 0.0), 43, -38.0, 1680, 600, "3/4 PROFILE LINEUP (Depth / Capes / Props)"),
        ("portrait", (0.0, -6.45, 1.59), (math.radians(89.2), 0.0, 0.0), 49, 6.0,   1680, 520, "CLOSE-UP PORTRAIT CHECK (Faces / Eyes / Headgear)"),
    ]
    imgs = []
    for tag, cam_loc, cam_rot, lens, yaw_deg, rx, ry, label in panels:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 16; sc.cycles.use_denoising = False
        sc.cycles.max_bounces = 2; sc.cycles.diffuse_bounces = 1; sc.cycles.glossy_bounces = 2; sc.cycles.transparent_max_bounces = 0
        sc.render.resolution_x = rx; sc.render.resolution_y = ry
        sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "None"; sc.view_settings.exposure = 0.22

        fbm = bmesh.new(); bmesh.ops.create_grid(fbm, x_segments=1, y_segments=1, size=14.0)
        fme = bpy.data.meshes.new("QA_Floor"); fbm.to_mesh(fme); fbm.free()
        fo_fl = bpy.data.objects.new("QA_Floor", fme); sc.collection.objects.link(fo_fl)
        fm = bpy.data.materials.new("QA_Floor_Mat"); fm.use_nodes = True
        fb = fm.node_tree.nodes["Principled BSDF"]
        fb.inputs["Base Color"].default_value = (0.10, 0.12, 0.17, 1.0); fb.inputs["Roughness"].default_value = 0.52; fb.inputs["Metallic"].default_value = 0.12
        fme.materials.append(fm)

        w = bpy.data.worlds.new("QA_World"); w.use_nodes = True
        bg = w.node_tree.nodes["Background"]; bg.inputs["Color"].default_value = (0.15, 0.18, 0.25, 1.0); bg.inputs["Strength"].default_value = 1.0; sc.world = w

        key = bpy.data.lights.new("Key", "SUN"); key.energy = 3.2; key.color = (1.0, 0.96, 0.90)
        ko = bpy.data.objects.new("Key", key); ko.rotation_euler = (math.radians(52), math.radians(-12), math.radians(28)); sc.collection.objects.link(ko)
        fill = bpy.data.lights.new("Fill", "AREA"); fill.energy = 210.0; fill.size = 6.5; fill.color = (0.86, 0.93, 1.0)
        fo = bpy.data.objects.new("Fill", fill); fo.location = (-3.5, -6.0, 2.5); fo.rotation_euler = (math.radians(72), 0, math.radians(-26)); sc.collection.objects.link(fo)
        rim = bpy.data.lights.new("Rim", "AREA"); rim.energy = 270.0; rim.size = 8.0; rim.color = (0.72, 0.88, 1.0)
        ro = bpy.data.objects.new("Rim", rim); ro.location = (0.5, 4.8, 3.0); ro.rotation_euler = (math.radians(-68), 0, math.radians(180)); sc.collection.objects.link(ro)

        spacing = 1.18 if tag != "portrait" else 0.98
        start_x = -spacing * 2.5
        for idx, rep in enumerate(reports):
            bpy.ops.import_scene.fbx(filepath=rep["fbx_path"])
            imported = [o for o in bpy.context.selected_objects if o.type == "MESH"]
            if not imported:
                continue
            obj = imported[0]
            obj.location = (start_x + idx * spacing, 0.0, 0.0)
            obj.rotation_euler = (obj.rotation_euler.x, obj.rotation_euler.y, obj.rotation_euler.z + math.radians(yaw_deg))
            _rebind_materials_for_qa(obj, rep["id"])

        cam_d = bpy.data.cameras.new("Cam"); cam_d.lens = lens
        cam_o = bpy.data.objects.new("Cam", cam_d); cam_o.location = cam_loc; cam_o.rotation_euler = cam_rot
        sc.collection.objects.link(cam_o); sc.camera = cam_o

        out_p = os.path.join(scratch_dir, f"qa_{tag}.png")
        sc.render.filepath = out_p; bpy.ops.render.render(write_still=True)
        im = Image.open(out_p).convert("RGB")
        draw = ImageDraw.Draw(im)
        draw.rectangle([12, 10, 560, 38], fill=(12, 16, 26))
        draw.text((22, 17), label, fill=(235, 212, 148))
        if tag == "front":
            for idx, rep in enumerate(reports):
                tx = int(1680 * ((idx + 0.5) / 6.0)) - 76
                draw.rectangle([tx - 6, 556, tx + 162, 592], fill=(10, 14, 22))
                draw.text((tx, 561), f"{rep['id']}", fill=(245, 224, 165))
                draw.text((tx, 576), f"{rep['tris']} tris | {rep['size'][2]:.2f}m", fill=(140, 220, 240))
        imgs.append(im)

    sheet = Image.new("RGB", (1680, 600 + 600 + 520), (14, 18, 28))
    sheet.paste(imgs[0], (0, 0))
    sheet.paste(imgs[1], (0, 600))
    sheet.paste(imgs[2], (0, 1200))
    sheet.save(QA_OUTPUT_PATH, optimize=True)
    print(f"[QA SHEET] Saved {QA_OUTPUT_PATH}", flush=True)


def main():
    used_guids = collect_existing_guids()
    print(f"Indexed {len(used_guids)} existing Unity GUIDs.", flush=True)
    reports = [build_single_npc(spec, used_guids) for spec in NPC_SPECS]
    report_json = "/home/antigravity/.gemini/jetski/brain/4d2400144bcc824da39d28054af3a4dc/scratch/npc_cast_report.json"
    os.makedirs(os.path.dirname(report_json), exist_ok=True)
    with open(report_json, "w", encoding="utf-8") as f:
        json.dump(reports, f, indent=2)
    print(f"[REPORT] Saved {report_json}", flush=True)
    render_qa_sheet(reports)


if __name__ == "__main__":
    main()
