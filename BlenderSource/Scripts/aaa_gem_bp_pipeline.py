"""
aaa_gem_bp_pipeline.py
Shared Blender 4.0.2 -> Unity 6.7 (URP/Lit) AAA asset pipeline for:
  - 36 Socketable Gems (Game/Assets/Resources/Models/Gems/gem_*.fbx)
  - 9 Ship Forge Blueprints (Game/Assets/Resources/Models/Blueprints/bp_ship_*.fbx)

Follows repository contracts:
  - Blender 4.0 Principled BSDF (Emission Color, Emission Strength, Coat Weight, Transmission Weight)
  - FBX export: bake_space_transform=True, axis_forward='-Z', axis_up='Y', use_tspace=True, embed_textures=False
  - Unity 6.7 .fbx.meta: bakeAxisConversion: 0, externalObjects material remaps, no new AssetPostprocessor
  - PBR maps: _albedo (sRGB), _emissive (sRGB), _normal (OpenGL tangent, textureType:1, linear),
              _metallic (RGBA: R=G=B=Metallic [0 on dielectrics!], A=Smoothness, linear)
  - Headless QA: CYCLES CPU (use_denoising=False), side-by-side 2D reference vs 4-view 3D render
"""
import os
import sys
import math
import json
import uuid
import fcntl
import hashlib
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance, ImageOps

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
RES_ROOT = ASSETS_ROOT / "Resources"
UI_GEMS_DIR = RES_ROOT / "Textures" / "UI" / "Items"
JOIAS_DIR = REPO_ROOT / "BlenderSource" / "JOIAS"
SHIPFORGE_UI_DIR = RES_ROOT / "Textures" / "UI" / "ShipForge"
SPACECOMBAT_UI_DIR = RES_ROOT / "Textures" / "UI" / "SpaceCombat"

OUT_MODELS = {
    "Gems": RES_ROOT / "Models" / "Gems",
    "Blueprints": RES_ROOT / "Models" / "Blueprints",
}
OUT_TEXTURES = {
    "Gems": RES_ROOT / "Textures" / "Gems",
    "Blueprints": RES_ROOT / "Textures" / "Blueprints",
}
OUT_MATERIALS = {
    "Gems": RES_ROOT / "Materials" / "Gems",
    "Blueprints": RES_ROOT / "Materials" / "Blueprints",
}

LOCK_FILE = Path("/tmp/planet_explorer_guid_lock")
SHADER_URP_LIT_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
URP_ASSET_VERSION_SCRIPT_GUID = "d0353a89b1f911e48b9e16bdc9f2e058"

BLUEPRINT_TARGET_ICONS = {
    "bp_ship_wpn_heavy_torpedo": UI_GEMS_DIR / "ship_wpn_heavy_torpedo.png",
    "bp_ship_arm_deflector_hull": UI_GEMS_DIR / "ship_arm_deflector_hull.png",
    "bp_ship_wpn_rail_missiles": UI_GEMS_DIR / "ship_wpn_rail_missiles.png",
    "bp_ship_mod_marshal_radar": UI_GEMS_DIR / "ship_mod_marshal_radar.png",
    "bp_ship_ai_aether_core_v2": SPACECOMBAT_UI_DIR / "gear_ship_regen_aether_v2.png",
    "bp_ship_wpn_nova_plasma_cannon": SPACECOMBAT_UI_DIR / "gear_ship_weapon_supernova.png",
    "bp_ship_shield_aegis_prism": SPACECOMBAT_UI_DIR / "gear_ship_shield_prism.png",
    "bp_ship_warp_tachyon_core": SPACECOMBAT_UI_DIR / "gear_ship_warp_tachyon.png",
    "bp_ship_ai_sovereign_singularity": SPACECOMBAT_UI_DIR / "gear_ship_regen_singularity.png",
}

# =============================================================================
# DETERMINISTIC, COLLISION-FREE GUID + UNITY .META / .MAT WRITERS
# =============================================================================

_EXISTING_GUIDS_CACHE = None


def _collect_existing_guids():
    guids = set()
    for root, _, files in os.walk(ASSETS_ROOT):
        for f in files:
            if not f.endswith(".meta"):
                continue
            p = os.path.join(root, f)
            try:
                with open(p, "r", encoding="utf-8", errors="ignore") as fh:
                    for _ in range(4):
                        line = fh.readline()
                        if line.startswith("guid:"):
                            g = line.split(":", 1)[1].strip().lower()
                            if len(g) == 32:
                                guids.add(g)
                            break
            except OSError:
                pass
    return guids


def _get_existing_guid_of_meta(meta_path: Path):
    if meta_path.exists():
        try:
            with open(meta_path, "r", encoding="utf-8", errors="ignore") as fh:
                for _ in range(4):
                    line = fh.readline()
                    if line.startswith("guid:"):
                        g = line.split(":", 1)[1].strip().lower()
                        if len(g) == 32:
                            return g
        except OSError:
            pass
    return None


def alloc_guid(target_path: Path) -> str:
    """Return existing GUID if .meta exists, else allocate a deterministic collision-free 32-hex lowercase GUID."""
    meta_path = Path(str(target_path) + ".meta")
    existing = _get_existing_guid_of_meta(meta_path)
    if existing:
        return existing

    global _EXISTING_GUIDS_CACHE
    LOCK_FILE.parent.mkdir(parents=True, exist_ok=True)
    with open(LOCK_FILE, "a+") as lf:
        fcntl.flock(lf.fileno(), fcntl.LOCK_EX)
        try:
            existing = _get_existing_guid_of_meta(meta_path)
            if existing:
                return existing
            if _EXISTING_GUIDS_CACHE is None:
                _EXISTING_GUIDS_CACHE = _collect_existing_guids()
            rel = str(target_path.relative_to(REPO_ROOT)).replace("\\", "/")
            attempt = 0
            while True:
                h = hashlib.md5(f"pe_aaa_jb:{rel}:{attempt}".encode("utf-8")).hexdigest().lower()
                if h not in _EXISTING_GUIDS_CACHE:
                    _EXISTING_GUIDS_CACHE.add(h)
                    return h
                attempt += 1
        finally:
            fcntl.flock(lf.fileno(), fcntl.LOCK_UN)


def ensure_folder_meta(folder_path: Path):
    folder_path.mkdir(parents=True, exist_ok=True)
    meta_path = Path(str(folder_path) + ".meta")
    if not meta_path.exists():
        g = alloc_guid(folder_path)
        meta_path.write_text(
            f"fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n"
            f"  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
            encoding="utf-8",
        )


def write_texture_meta(png_path: Path, kind: str = "albedo", max_size: int = 1024, alpha_is_trans: bool = False) -> str:
    """kind in {'albedo', 'emissive', 'normal', 'metallic'}"""
    meta_path = Path(str(png_path) + ".meta")
    g = alloc_guid(png_path)
    is_srgb = 1 if kind in ("albedo", "emissive") else 0
    tex_type = 1 if kind == "normal" else 0
    crunch = 1 if kind in ("albedo", "emissive") else 0
    def_comp = 1 if kind in ("albedo", "emissive") else 2
    comp_q = 85 if kind in ("albedo", "emissive", "metallic") else 100
    alpha_tr = 1 if (alpha_is_trans and kind == "albedo") else 0

    yaml = f"""fileFormatVersion: 2
guid: {g}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {is_srgb}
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
  compressionQuality: {comp_q}
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: {alpha_tr}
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
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: {def_comp}
    compressionQuality: {comp_q}
    crunchedCompression: {crunch}
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 2
    compressionQuality: {comp_q}
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: {comp_q}
    crunchedCompression: {crunch}
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: []
    physicsShape: []
    bones: []
    spriteID: {hashlib.md5((g + 'spr').encode()).hexdigest().lower()}
    internalID: 0
    vertices: []
    indices: []
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    meta_path.write_text(yaml, encoding="utf-8")
    return g


def write_urp_lit_mat(
    mat_path: Path,
    mat_name: str,
    albedo_guid: str = None,
    normal_guid: str = None,
    metallic_guid: str = None,
    emissive_guid: str = None,
    base_color=(1.0, 1.0, 1.0, 1.0),
    emission_color=(0.0, 0.0, 0.0),
    metallic: float = 0.0,
    smoothness: float = 0.85,
    bump_scale: float = 1.0,
    clear_coat_mask: float = 0.0,
    clear_coat_smooth: float = 0.9,
    transparent: bool = False,
    double_sided: bool = False,
) -> str:
    mat_path.parent.mkdir(parents=True, exist_ok=True)
    keywords = []
    if emissive_guid or any(c > 0.001 for c in emission_color):
        keywords.append("_EMISSION")
    if metallic_guid:
        keywords.append("_METALLICSPECGLOSSMAP")
    if normal_guid:
        keywords.append("_NORMALMAP")
    if transparent:
        keywords.append("_SURFACE_TYPE_TRANSPARENT")
    keywords = sorted(set(keywords))
    kw_block = "  m_ValidKeywords:\n" + "".join(f"  - {k}\n" for k in keywords) if keywords else "  m_ValidKeywords: []\n"

    tex_ref = lambda g: f"{{fileID: 2800000, guid: {g}, type: 3}}" if g else "{fileID: 0}"
    queue = 3000 if transparent else -1
    render_type = "Transparent" if transparent else "Opaque"
    disabled_passes = "  disabledShaderPasses:\n  - MOTIONVECTORS\n  - DepthOnly\n  - SHADOWCASTER\n" if transparent else "  disabledShaderPasses:\n  - MOTIONVECTORS\n"
    src_blend = 5 if transparent else 1
    dst_blend = 10 if transparent else 0
    zwrite = 0 if transparent else 1
    surface = 1 if transparent else 0
    cull = 0 if (double_sided or transparent) else 2
    eff_metallic = 1.0 if metallic_guid else metallic
    eff_smooth = 1.0 if metallic_guid else smoothness

    yaml = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &-844278884998357839
MonoBehaviour:
  m_ObjectHideFlags: 11
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {URP_ASSET_VERSION_SCRIPT_GUID}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Editor::UnityEditor.Rendering.Universal.AssetVersion
  version: 10
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {mat_name}
  m_Shader: {{fileID: 4800000, guid: {SHADER_URP_LIT_GUID}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
{kw_block}  m_InvalidKeywords: []
  m_LightmapFlags: 1
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: {queue}
  stringTagMap:
    RenderType: {render_type}
{disabled_passes}  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {tex_ref(albedo_guid)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _BumpMap:
        m_Texture: {tex_ref(normal_guid)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailAlbedoMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailMask:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailNormalMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _EmissionMap:
        m_Texture: {tex_ref(emissive_guid)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MainTex:
        m_Texture: {tex_ref(albedo_guid)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MetallicGlossMap:
        m_Texture: {tex_ref(metallic_guid)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _OcclusionMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _ParallaxMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _SpecGlossMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_Lightmaps:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_LightmapsInd:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_ShadowMasks:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _AddPrecomputedVelocity: 0
    - _AlphaClip: 0
    - _AlphaToMask: 0
    - _Blend: 0
    - _BlendModePreserveSpecular: 1
    - _BumpScale: {bump_scale:.4g}
    - _ClearCoatMask: {clear_coat_mask:.4g}
    - _ClearCoatSmoothness: {clear_coat_smooth:.4g}
    - _Cull: {cull}
    - _Cutoff: 0.4
    - _DetailAlbedoMapScale: 1
    - _DetailNormalMapScale: 1
    - _DstBlend: {dst_blend}
    - _DstBlendAlpha: {dst_blend}
    - _EnvironmentReflections: 1
    - _GlossMapScale: {1.0 if metallic_guid else 0.0}
    - _Glossiness: 0
    - _GlossyReflections: 0
    - _Metallic: {eff_metallic:.4g}
    - _OcclusionStrength: 1
    - _Parallax: 0.005
    - _QueueOffset: 0
    - _ReceiveShadows: {0 if transparent else 1}
    - _Smoothness: {eff_smooth:.4g}
    - _SmoothnessTextureChannel: 0
    - _SpecularHighlights: 1
    - _SrcBlend: {src_blend}
    - _SrcBlendAlpha: 1
    - _Surface: {surface}
    - _WorkflowMode: 1
    - _XRMotionVectorsPass: 1
    - _ZWrite: {zwrite}
    m_Colors:
    - _BaseColor: {{r: {base_color[0]:.4g}, g: {base_color[1]:.4g}, b: {base_color[2]:.4g}, a: {base_color[3]:.4g}}}
    - _Color: {{r: {base_color[0]:.4g}, g: {base_color[1]:.4g}, b: {base_color[2]:.4g}, a: {base_color[3]:.4g}}}
    - _EmissionColor: {{r: {emission_color[0]:.4g}, g: {emission_color[1]:.4g}, b: {emission_color[2]:.4g}, a: 1}}
    - _SpecColor: {{r: 0.19999996, g: 0.19999996, b: 0.19999996, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""
    mat_path.write_text(yaml, encoding="utf-8")
    meta_path = Path(str(mat_path) + ".meta")
    g = alloc_guid(mat_path)
    meta_path.write_text(
        f"fileFormatVersion: 2\nguid: {g}\nNativeFormatImporter:\n"
        f"  externalObjects: {{}}\n  mainObjectFileID: 2100000\n"
        f"  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
        encoding="utf-8",
    )
    return g


def write_fbx_meta(fbx_path: Path, mat_remaps: dict) -> str:
    """mat_remaps: {fbx_material_slot_name: mat_guid}"""
    g = alloc_guid(fbx_path)
    if mat_remaps:
        ext_lines = ["  externalObjects:"]
        for mname, mguid in sorted(mat_remaps.items()):
            ext_lines.append(
                f"  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n"
                f"      name: {mname}\n    second: {{fileID: 2100000, guid: {mguid}, type: 2}}"
            )
        ext_block = "\n".join(ext_lines) + "\n"
    else:
        ext_block = "  externalObjects: {}\n"

    yaml = f"""fileFormatVersion: 2
guid: {g}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
{ext_block}  materials:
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
    Path(str(fbx_path) + ".meta").write_text(yaml, encoding="utf-8")
    return g


# =============================================================================
# PROCEDURAL + 2D-PROJECTED PBR TEXTURE GENERATORS (PIL + NUMPY)
# =============================================================================

def _height_to_normal_map(height: np.ndarray, strength: float = 2.4) -> Image.Image:
    """Convert float32 heightfield [0..1] to OpenGL tangent-space normal map RGB uint8."""
    h = height.astype(np.float32)
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(h, 1, axis=0) - np.roll(h, -1, axis=0)) * 0.5 * strength  # OpenGL +Y up
    nx = -dx
    ny = -dy
    nz = np.ones_like(h)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-8
    rgb = np.stack([(nx / ln) * 0.5 + 0.5, (ny / ln) * 0.5 + 0.5, (nz / ln) * 0.5 + 0.5], axis=-1)
    return Image.fromarray(np.clip(rgb * 255.0, 0, 255).astype(np.uint8), mode="RGB")


def _fbm_noise(size: int, seed: int = 0, octaves: int = 5, base_freq: int = 4) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 0.5
    tot = 0.0
    for o in range(octaves):
        f = base_freq * (2 ** o)
        grid = rng.random((f, f), dtype=np.float32)
        im = Image.fromarray((grid * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
        acc += (np.asarray(im, dtype=np.float32) / 255.0) * amp
        tot += amp
        amp *= 0.5
    return acc / max(tot, 1e-6)


def _bleed_fill_rgba(img: Image.Image, iterations: int = 256) -> Image.Image:
    """Propagate opaque border pixels outward into ALL transparent regions without wrapping opposite edges."""
    arr = np.asarray(img.convert("RGBA"), dtype=np.uint8).copy()
    rgb = arr[:, :, :3].astype(np.float32)
    mask = arr[:, :, 3] > 32
    if mask.all() or not mask.any():
        return img.convert("RGB")
    h, w = mask.shape
    max_iters = max(iterations, h, w)
    for _ in range(max_iters):
        if mask.all():
            break
        acc = np.zeros_like(rgb)
        cnt = np.zeros((h, w), dtype=np.float32)
        # Non-wrapping 4-neighbor dilation (never wraps bottom rock onto top crystal tip!)
        # Up neighbor (y-1 -> y)
        m = mask[:-1, :]
        acc[1:, :] += rgb[:-1, :] * m[:, :, None]
        cnt[1:, :] += m.astype(np.float32)
        # Down neighbor (y+1 -> y)
        m = mask[1:, :]
        acc[:-1, :] += rgb[1:, :] * m[:, :, None]
        cnt[:-1, :] += m.astype(np.float32)
        # Left neighbor (x-1 -> x)
        m = mask[:, :-1]
        acc[:, 1:] += rgb[:, :-1] * m[:, :, None]
        cnt[:, 1:] += m.astype(np.float32)
        # Right neighbor (x+1 -> x)
        m = mask[:, 1:]
        acc[:, :-1] += rgb[:, 1:] * m[:, :, None]
        cnt[:, :-1] += m.astype(np.float32)

        fill = (~mask) & (cnt > 0)
        if not fill.any():
            break
        rgb[fill] = acc[fill] / cnt[fill, None]
        mask[fill] = True
    return Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), mode="RGB")


def ensure_shared_trim_pbr(kind: str = "Gems") -> dict:
    """Create shared metallic & dielectric trim PBR texture sets once per category."""
    tex_dir = OUT_TEXTURES[kind]
    ensure_folder_meta(tex_dir)
    mat_dir = OUT_MATERIALS[kind]
    ensure_folder_meta(mat_dir)

    size = 512
    trims = {
        "gold": {
            "albedo": (218, 172, 72),
            "albedo_hi": (246, 214, 128),
            "metal": 248,
            "smooth_lo": 182,
            "smooth_hi": 236,
            "bump": 1.8,
            "seed": 11,
            "emissive": (0, 0, 0),
        },
        "bronze": {
            "albedo": (118, 86, 52),
            "albedo_hi": (176, 134, 82),
            "metal": 225,
            "smooth_lo": 135,
            "smooth_hi": 198,
            "bump": 2.4,
            "seed": 23,
            "emissive": (0, 0, 0),
        },
        "silver": {
            "albedo": (182, 198, 216),
            "albedo_hi": (235, 244, 252),
            "metal": 246,
            "smooth_lo": 192,
            "smooth_hi": 242,
            "bump": 1.4,
            "seed": 37,
            "emissive": (0, 0, 0),
        },
        "obsidian_steel": {
            "albedo": (34, 38, 46),
            "albedo_hi": (72, 80, 96),
            "metal": 215,
            "smooth_lo": 130,
            "smooth_hi": 200,
            "bump": 2.6,
            "seed": 53,
            "emissive": (0, 0, 0),
        },
        "rock_matrix": {
            "albedo": (32, 28, 30),
            "albedo_hi": (86, 78, 76),
            "metal": 0,  # STRICT dielectric RGB=0!
            "smooth_lo": 24,
            "smooth_hi": 82,
            "bump": 5.2,
            "seed": 71,
            "emissive": (0, 0, 0),
        },
    }

    result = {}
    for tname, cfg in trims.items():
        prefix = tex_dir / f"trim_{tname}"
        al_p = Path(f"{prefix}_albedo.png")
        nm_p = Path(f"{prefix}_normal.png")
        mt_p = Path(f"{prefix}_metallic.png")
        if not (al_p.exists() and nm_p.exists() and mt_p.exists()):
            n1 = _fbm_noise(size, seed=cfg["seed"], octaves=5, base_freq=6)
            # Subtle brushed micro-streaks for metals
            if cfg["metal"] > 0:
                streak_rng = np.random.default_rng(cfg["seed"] + 99)
                row_noise = streak_rng.normal(0.0, 0.08, (size, 1)).astype(np.float32)
                n_h = np.clip(n1 * 0.72 + np.repeat(row_noise, size, axis=1) + 0.14, 0.0, 1.0)
            else:
                n_h = n1
            c0 = np.array(cfg["albedo"], dtype=np.float32)
            c1 = np.array(cfg["albedo_hi"], dtype=np.float32)
            alb = c0[None, None, :] * (1.0 - n_h[:, :, None]) + c1[None, None, :] * n_h[:, :, None]
            Image.fromarray(np.clip(alb, 0, 255).astype(np.uint8), "RGB").save(al_p, optimize=True)
            _height_to_normal_map(n_h, strength=cfg["bump"]).save(nm_p, optimize=True)
            sm = np.clip(cfg["smooth_lo"] + n_h * (cfg["smooth_hi"] - cfg["smooth_lo"]), 0, 255).astype(np.uint8)
            mval = np.full((size, size), cfg["metal"], dtype=np.uint8)
            rgba = np.stack([mval, mval, mval, sm], axis=-1)
            Image.fromarray(rgba, "RGBA").save(mt_p, optimize=True)

        al_g = write_texture_meta(al_p, "albedo", max_size=512)
        nm_g = write_texture_meta(nm_p, "normal", max_size=512)
        mt_g = write_texture_meta(mt_p, "metallic", max_size=512)
        mat_name = f"Mat_{kind}_Trim_{tname}"
        mat_p = mat_dir / f"{mat_name}.mat"
        mat_g = write_urp_lit_mat(
            mat_p, mat_name,
            albedo_guid=al_g, normal_guid=nm_g, metallic_guid=mt_g,
            metallic=cfg["metal"] / 255.0,
            smoothness=(cfg["smooth_hi"] / 255.0),
            bump_scale=1.15 if cfg["metal"] == 0 else 0.72,
            clear_coat_mask=0.35 if tname in ("gold", "silver") else 0.0,
        )
        result[tname] = {
            "albedo": al_p, "normal": nm_p, "metallic": mt_p,
            "mat_name": mat_name, "mat_path": mat_p, "mat_guid": mat_g,
            "metal_float": cfg["metal"] / 255.0,
            "rough_float": 1.0 - (cfg["smooth_hi"] / 255.0),
            "base_rgb": tuple(c / 255.0 for c in cfg["albedo"]),
        }
    return result


def build_gem_pbr_from_icon(
    gem_id: str,
    icon_path: Path,
    size: int = 512,
    emissive_thresh: float = 0.56,
    emissive_boost: float = 1.45,
    smooth_base: int = 238,
    smooth_rough: int = 135,
    is_rough_raw: bool = False,
    normal_strength: float = 3.2,
    saturation: float = 1.12,
    contrast: float = 1.08,
    border_pad: float = 0.03,
) -> dict:
    """
    Generate crisp dielectric PBR maps directly from a real 2D gem icon PNG:
      - tight bbox crop + edge color bleed-fill (no black border seams!)
      - sRGB _albedo.png
      - tangent-space OpenGL _normal.png capturing internal facet creases & carvings
      - linear dielectric _metallic.png (R=G=B=0 STRICTLY! A=Smoothness!)
      - sRGB _emissive.png isolating bright cores, runes, lava veins, galaxy stars & highlights
    """
    tex_dir = OUT_TEXTURES["Gems"]
    ensure_folder_meta(tex_dir)
    al_p = tex_dir / f"{gem_id}_albedo.png"
    nm_p = tex_dir / f"{gem_id}_normal.png"
    mt_p = tex_dir / f"{gem_id}_metallic.png"
    em_p = tex_dir / f"{gem_id}_emissive.png"

    raw = Image.open(icon_path).convert("RGBA")
    alpha = np.asarray(raw.split()[3])
    ys, xs = np.where(alpha > 20)
    if len(xs) > 0:
        x0, x1 = int(xs.min()), int(xs.max()) + 1
        y0, y1 = int(ys.min()), int(ys.max()) + 1
        raw = raw.crop((x0, y0, x1, y1))

    # Pad onto square canvas preserving aspect ratio slightly inside [border_pad..1-border_pad]
    w, h = raw.size
    inner = int(round(size * (1.0 - 2.0 * border_pad)))
    scale = inner / max(w, h)
    nw, nh = max(1, int(round(w * scale))), max(1, int(round(h * scale)))
    raw_rs = raw.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.paste(raw_rs, ((size - nw) // 2, (size - nh) // 2), raw_rs)

    alb_img = _bleed_fill_rgba(canvas, iterations=32)
    alb_img = ImageEnhance.Color(alb_img).enhance(saturation)
    alb_img = ImageEnhance.Contrast(alb_img).enhance(contrast)
    alb_img.save(al_p, optimize=True)

    arr = np.asarray(alb_img, dtype=np.float32) / 255.0
    luma = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]

    # Micro-facet normal from luminance edges + subtle high-freq crystalline grain
    blur_lo = np.asarray(Image.fromarray((luma * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), dtype=np.float32) / 255.0
    grain = _fbm_noise(size, seed=int(hashlib.md5(gem_id.encode()).hexdigest()[:6], 16), octaves=4, base_freq=8)
    if is_rough_raw:
        height = np.clip(blur_lo * 0.65 + grain * 0.35, 0.0, 1.0)
    else:
        height = np.clip(blur_lo * 0.88 + grain * 0.12, 0.0, 1.0)
    _height_to_normal_map(height, strength=normal_strength).save(nm_p, optimize=True)

    # STRICT DIELECTRIC: R=G=B=0! Smoothness in A channel!
    zeros = np.zeros((size, size), dtype=np.uint8)
    if is_rough_raw:
        sm = np.clip(smooth_rough + luma * (smooth_base - smooth_rough) + (grain - 0.5) * 40, 28, 225).astype(np.uint8)
    else:
        sm = np.clip(smooth_base - (1.0 - luma) * 32 + (grain - 0.5) * 14, 185, 250).astype(np.uint8)
    Image.fromarray(np.stack([zeros, zeros, zeros, sm], axis=-1), "RGBA").save(mt_p, optimize=True)

    # Emissive isolating radiant highlights, runes, galaxies, molten veins
    em_mask = np.clip((luma - emissive_thresh) / max(1.0 - emissive_thresh, 1e-4), 0.0, 1.0) ** 1.35
    sat_rgb = np.clip(arr * em_mask[:, :, None] * emissive_boost, 0.0, 1.0)
    # Soft glow spread so emissive veins/stars look luminous not pixelated
    em_img = Image.fromarray((sat_rgb * 255).astype(np.uint8), "RGB")
    em_bloom = em_img.filter(ImageFilter.GaussianBlur(2.2))
    em_final = np.clip(np.asarray(em_img, dtype=np.float32) * 0.78 + np.asarray(em_bloom, dtype=np.float32) * 0.38, 0, 255).astype(np.uint8)
    Image.fromarray(em_final, "RGB").save(em_p, optimize=True)

    al_g = write_texture_meta(al_p, "albedo", max_size=size)
    nm_g = write_texture_meta(nm_p, "normal", max_size=size)
    mt_g = write_texture_meta(mt_p, "metallic", max_size=size)
    em_g = write_texture_meta(em_p, "emissive", max_size=size)

    return {
        "albedo": al_p, "normal": nm_p, "metallic": mt_p, "emissive": em_p,
        "albedo_guid": al_g, "normal_guid": nm_g, "metallic_guid": mt_g, "emissive_guid": em_g,
        "uv_aspect": (nw / size, nh / size),
    }


def build_blueprint_schematic_textures(
    bp_id: str,
    target_icon_path: Path,
    primary_rgb=(45, 215, 255),
    accent_rgb=(130, 245, 255),
    bg_rgb=(6, 28, 52),
    circular: bool = False,
    size: int = 512,
    ring_style: str = "tech",
) -> dict:
    """
    Create crisp glowing holographic schematic PBR maps customized with the REAL target ship module 2D icon!
      - Technical drafting grid / polar astrolabe rings + degree ticks + callout lines
      - Sobel/edge-glow wireframe blueprint extraction of the actual target weapon/shield/engine/AI art
      - Returns transparent-capable _albedo.png (RGBA), _emissive.png (RGB), _normal.png, _metallic.png (RGB=0!)
    """
    tex_dir = OUT_TEXTURES["Blueprints"]
    ensure_folder_meta(tex_dir)
    al_p = tex_dir / f"{bp_id}_holo_albedo.png"
    em_p = tex_dir / f"{bp_id}_holo_emissive.png"
    nm_p = tex_dir / f"{bp_id}_holo_normal.png"
    mt_p = tex_dir / f"{bp_id}_holo_metallic.png"

    # Base drafting canvas
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) / size
    cx, cy = 0.5, 0.5
    rr = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) * 2.0

    # Background alpha + gradient
    if circular:
        alpha = np.clip((1.0 - rr) * 9.0, 0.0, 1.0) * 0.78
        rim = np.exp(-((rr - 0.94) / 0.032) ** 2)
    else:
        edge_x = np.minimum(xx, 1.0 - xx)
        edge_y = np.minimum(yy, 1.0 - yy)
        edge_d = np.minimum(edge_x, edge_y)
        alpha = np.clip(edge_d * 24.0, 0.0, 1.0) * 0.86
        rim = np.clip(1.0 - edge_d * 40.0, 0.0, 1.0) * (edge_d > 0.008)

    grid = np.zeros((size, size), dtype=np.float32)
    if circular:
        for rad in (0.28, 0.46, 0.64, 0.82, 0.94):
            grid = np.maximum(grid, np.exp(-((rr - rad) / 0.008) ** 2) * 0.85)
        ang = np.arctan2(yy - cy, xx - cx)
        ticks_12 = (np.abs(np.sin(ang * 6.0)) < 0.025) & (rr > 0.46) & (rr < 0.95)
        ticks_36 = (np.abs(np.sin(ang * 18.0)) < 0.045) & (rr > 0.86) & (rr < 0.95)
        grid = np.maximum(grid, ticks_12.astype(np.float32) * 0.55)
        grid = np.maximum(grid, ticks_36.astype(np.float32) * 0.9)
    else:
        px = np.arange(size)
        for step, wt in ((32, 0.25), (128, 0.55)):
            mask = (px % step == 0)
            grid[mask, :] = np.maximum(grid[mask, :], wt)
            grid[:, mask] = np.maximum(grid[:, mask], wt)

    # Extract crisp holographic wireframe from real target module icon
    tgt_raw = Image.open(target_icon_path).convert("RGBA")
    t_alpha = np.asarray(tgt_raw.split()[3])
    ys, xs = np.where(t_alpha > 20)
    if len(xs) > 0:
        tgt_raw = tgt_raw.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))
    tw, th = tgt_raw.size
    fit = int(size * (0.64 if circular else 0.72))
    sc = fit / max(tw, th)
    nw, nh = max(1, int(tw * sc)), max(1, int(th * sc))
    tgt_rs = tgt_raw.resize((nw, nh), Image.LANCZOS)
    tgt_canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    tgt_canvas.paste(tgt_rs, ((size - nw) // 2, (size - nh) // 2), tgt_rs)

    t_arr = np.asarray(tgt_canvas, dtype=np.float32) / 255.0
    t_a = t_arr[:, :, 3]
    t_luma = (0.299 * t_arr[:, :, 0] + 0.587 * t_arr[:, :, 1] + 0.114 * t_arr[:, :, 2]) * t_a
    # Sobel edge detection for crisp blueprint drafting lines
    gx = np.abs(np.roll(t_luma, -1, axis=1) - np.roll(t_luma, 1, axis=1))
    gy = np.abs(np.roll(t_luma, -1, axis=0) - np.roll(t_luma, 1, axis=0))
    edges = np.clip(np.sqrt(gx * gx + gy * gy) * 5.2, 0.0, 1.0)
    edge_blur = np.asarray(Image.fromarray((edges * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.0)), dtype=np.float32) / 255.0

    # Combine hologram plate: tinted translucent module silhouette + razor-sharp wireframe edges + drafting grid
    p_col = np.array(primary_rgb, dtype=np.float32) / 255.0
    a_col = np.array(accent_rgb, dtype=np.float32) / 255.0
    b_col = np.array(bg_rgb, dtype=np.float32) / 255.0

    rgb = np.zeros((size, size, 3), dtype=np.float32)
    rgb += b_col[None, None, :] * (0.95 if not circular else 0.88)
    rgb += p_col[None, None, :] * (grid[:, :, None] * 0.42 + t_luma[:, :, None] * 0.14 + edge_blur[:, :, None] * 0.36 + rim[:, :, None] * 0.58)
    rgb += a_col[None, None, :] * (edges[:, :, None] * 0.92 + rim[:, :, None] * 0.32)
    # Subtle hint of target module color inside wireframe so silhouette reads richly without clipping white
    rgb = rgb * (1.0 - t_a[:, :, None] * 0.14) + (t_arr[:, :, :3] * 0.42 + p_col[None, None, :] * 0.20) * (t_a[:, :, None] * 0.22)
    # Technical scanlines
    scan = 0.90 + 0.10 * np.sin(np.arange(size)[:, None] * 0.78)
    rgb = np.clip(rgb * scan[:, :, None], 0.0, 0.88)

    # Drafting corner brackets & crosshairs via PIL overlay
    al_rgb_img = Image.fromarray((rgb * 255).astype(np.uint8), "RGB")
    dr = ImageDraw.Draw(al_rgb_img)
    acc_tu = tuple(int(c) for c in accent_rgb)
    pri_tu = tuple(int(c) for c in primary_rgb)
    if circular:
        c = size // 2
        dr.line((c, 18, c, 54), fill=acc_tu, width=2)
        dr.line((c, size - 54, c, size - 18), fill=acc_tu, width=2)
        dr.line((18, c, 54, c), fill=acc_tu, width=2)
        dr.line((size - 54, c, size - 18, c), fill=acc_tu, width=2)
        # Small glowing callout nodes around rim
        for deg in (30, 150, 210, 330):
            rad_a = math.radians(deg)
            x1 = int(c + math.cos(rad_a) * size * 0.34)
            y1 = int(c + math.sin(rad_a) * size * 0.34)
            x2 = int(c + math.cos(rad_a) * size * 0.44)
            y2 = int(c + math.sin(rad_a) * size * 0.44)
            dr.line((x1, y1, x2, y2), fill=acc_tu, width=2)
            dr.ellipse((x2 - 4, y2 - 4, x2 + 4, y2 + 4), fill=acc_tu)
    else:
        pad = 22
        L = 42
        for (ox, oy, sx, sy) in ((pad, pad, 1, 1), (size - pad, pad, -1, 1), (pad, size - pad, 1, -1), (size - pad, size - pad, -1, -1)):
            dr.line((ox, oy, ox + sx * L, oy), fill=acc_tu, width=3)
            dr.line((ox, oy, ox, oy + sy * L), fill=acc_tu, width=3)
        # Blueprint telemetry bar markings at top and bottom
        for i in range(6):
            bx = 90 + i * 24
            dr.rectangle((bx, 34, bx + 14, 42), fill=pri_tu if i % 2 == 0 else acc_tu)
            dr.rectangle((size - bx - 14, size - 42, size - bx, size - 34), fill=acc_tu if i < 4 else pri_tu)
        dr.line((28, 56, size - 28, 56), fill=pri_tu, width=1)
        dr.line((28, size - 56, size - 28, size - 56), fill=pri_tu, width=1)

    rgb_final = np.asarray(al_rgb_img, dtype=np.float32) / 255.0
    # Boost alpha on bright lines/edges for super crisp translucent holo look
    line_boost = np.clip(edges * 0.8 + grid * 0.45 + rim * 0.7 + t_a * 0.35, 0.0, 1.0)
    alpha_final = np.clip(np.maximum(alpha * 0.76, line_boost * (0.98 if not circular else (rr < 0.99))), 0.0, 1.0)
    rgba_final = np.concatenate([np.clip(rgb_final * 255, 0, 255), (alpha_final[:, :, None] * 255)], axis=-1).astype(np.uint8)
    Image.fromarray(rgba_final, "RGBA").save(al_p, optimize=True)

    # Emissive map (pure RGB sRGB)
    em_rgb = np.clip((rgb_final ** 1.05) * (0.85 + line_boost[:, :, None] * 0.55), 0.0, 1.0)
    Image.fromarray((em_rgb * 255).astype(np.uint8), "RGB").save(em_p, optimize=True)

    # Subtle holographic etching normal map
    h_map = np.clip(edges * 0.65 + grid * 0.35 + rim * 0.5, 0.0, 1.0)
    _height_to_normal_map(h_map, strength=1.8).save(nm_p, optimize=True)

    # STRICT DIELECTRIC RGB=0! High glass smoothness in alpha.
    zeros = np.zeros((size, size), dtype=np.uint8)
    sm = np.clip(218 + h_map * 32, 0, 255).astype(np.uint8)
    Image.fromarray(np.stack([zeros, zeros, zeros, sm], axis=-1), "RGBA").save(mt_p, optimize=True)

    return {
        "albedo": al_p, "emissive": em_p, "normal": nm_p, "metallic": mt_p,
        "albedo_guid": write_texture_meta(al_p, "albedo", max_size=size, alpha_is_trans=True),
        "emissive_guid": write_texture_meta(em_p, "emissive", max_size=size),
        "normal_guid": write_texture_meta(nm_p, "normal", max_size=size),
        "metallic_guid": write_texture_meta(mt_p, "metallic", max_size=size),
    }


# =============================================================================
# BLENDER 4.0.2 MATERIAL & SCENE HELPERS
# =============================================================================

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0


def make_blender_pbr_mat(
    name: str,
    albedo_path: Path = None,
    normal_path: Path = None,
    metallic_path: Path = None,
    emissive_path: Path = None,
    base_color=(1.0, 1.0, 1.0, 1.0),
    emission_color=(0.0, 0.0, 0.0),
    emission_strength: float = 1.0,
    metallic: float = 0.0,
    roughness: float = 0.14,
    ior: float = 1.75,
    transmission: float = 0.0,
    coat_weight: float = 0.0,
    alpha_val: float = 1.0,
    alpha_from_tex: bool = False,
    double_sided: bool = False,
    bump_strength: float = 0.65,
):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    mat.use_backface_culling = not double_sided
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (600, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (220, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # Defaults (Blender 4.0.2 socket names!)
    bsdf.inputs["Base Color"].default_value = base_color
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["IOR"].default_value = ior
    if "Transmission Weight" in bsdf.inputs:
        bsdf.inputs["Transmission Weight"].default_value = transmission
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat_weight
    if "Coat Roughness" in bsdf.inputs:
        bsdf.inputs["Coat Roughness"].default_value = 0.04
    if "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha_val

    tex_coord = nt.nodes.new("ShaderNodeTexCoord")
    tex_coord.location = (-780, 0)

    if albedo_path and Path(albedo_path).exists():
        img = bpy.data.images.load(str(albedo_path), check_existing=True)
        img.colorspace_settings.name = "sRGB"
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = img
        t.location = (-360, 260)
        nt.links.new(tex_coord.outputs["UV"], t.inputs["Vector"])
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
        if alpha_from_tex and "Alpha" in bsdf.inputs:
            nt.links.new(t.outputs["Alpha"], bsdf.inputs["Alpha"])

    if metallic_path and Path(metallic_path).exists():
        img_m = bpy.data.images.load(str(metallic_path), check_existing=True)
        img_m.colorspace_settings.name = "Non-Color"
        tm = nt.nodes.new("ShaderNodeTexImage")
        tm.image = img_m
        tm.location = (-460, 20)
        nt.links.new(tex_coord.outputs["UV"], tm.inputs["Vector"])
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        sep.location = (-200, 40)
        nt.links.new(tm.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
        # Invert Smoothness (Alpha) -> Roughness
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1.0
        inv.location = (-20, -40)
        nt.links.new(tm.outputs["Alpha"], inv.inputs[1])
        nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])

    if normal_path and Path(normal_path).exists():
        img_n = bpy.data.images.load(str(normal_path), check_existing=True)
        img_n.colorspace_settings.name = "Non-Color"
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = img_n
        tn.location = (-460, -260)
        nt.links.new(tex_coord.outputs["UV"], tn.inputs["Vector"])
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = bump_strength
        nm.location = (-80, -260)
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    if emissive_path and Path(emissive_path).exists():
        img_e = bpy.data.images.load(str(emissive_path), check_existing=True)
        img_e.colorspace_settings.name = "sRGB"
        te = nt.nodes.new("ShaderNodeTexImage")
        te.image = img_e
        te.location = (-360, -520)
        nt.links.new(tex_coord.outputs["UV"], te.inputs["Vector"])
        if "Emission Color" in bsdf.inputs:
            nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    elif any(c > 0.001 for c in emission_color) and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (*emission_color, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    return mat


def make_mat_from_trim(trim_info: dict, mat_name_override: str = None):
    return make_blender_pbr_mat(
        name=mat_name_override or trim_info["mat_name"],
        albedo_path=trim_info["albedo"],
        normal_path=trim_info["normal"],
        metallic_path=trim_info["metallic"],
        metallic=trim_info["metal_float"],
        roughness=trim_info["rough_float"],
        coat_weight=0.35 if trim_info["metal_float"] > 0.8 else 0.0,
        bump_strength=0.45 if trim_info["metal_float"] > 0.5 else 1.25,
    )


def register_unity_mat_spec(
    mat_name: str,
    kind: str,
    albedo_guid: str = None,
    normal_guid: str = None,
    metallic_guid: str = None,
    emissive_guid: str = None,
    base_color=(1.0, 1.0, 1.0, 1.0),
    emission_color=(0.0, 0.0, 0.0),
    metallic: float = 0.0,
    smoothness: float = 0.88,
    bump_scale: float = 1.0,
    clear_coat_mask: float = 0.0,
    transparent: bool = False,
    double_sided: bool = False,
    existing_mat_guid: str = None,
) -> dict:
    return {
        "mat_name": mat_name,
        "kind": kind,
        "albedo_guid": albedo_guid,
        "normal_guid": normal_guid,
        "metallic_guid": metallic_guid,
        "emissive_guid": emissive_guid,
        "base_color": base_color,
        "emission_color": emission_color,
        "metallic": metallic,
        "smoothness": smoothness,
        "bump_scale": bump_scale,
        "clear_coat_mask": clear_coat_mask,
        "transparent": transparent,
        "double_sided": double_sided,
        "existing_mat_guid": existing_mat_guid,
    }


# =============================================================================
# 2D SILHOUETTE GENERATORS (IN X-Z PLANE, FACING -Y IN BLENDER)
# =============================================================================

def poly_oval(n=48, rx=0.38, rz=0.50):
    return [(math.cos(2 * math.pi * i / n) * rx, math.sin(2 * math.pi * i / n) * rz) for i in range(n)]


def poly_cushion(n=48, rx=0.45, rz=0.45, corner_pow=0.42):
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        ca, sa = math.cos(a), math.sin(a)
        x = math.copysign(abs(ca) ** corner_pow, ca) * rx
        z = math.copysign(abs(sa) ** corner_pow, sa) * rz
        pts.append((x, z))
    return pts


def poly_chamfer_rect(rx=0.40, rz=0.48, ch=0.12):
    return [
        (rx - ch, rz), (rx, rz - ch),
        (rx, -rz + ch), (rx - ch, -rz),
        (-rx + ch, -rz), (-rx, -rz + ch),
        (-rx, rz - ch), (-rx + ch, rz),
    ]


def poly_octagon(rx=0.46, rz=0.46, rot_deg=22.5):
    pts = []
    for i in range(8):
        a = math.radians(i * 45.0 + rot_deg)
        pts.append((math.cos(a) * rx, math.sin(a) * rz))
    return pts


def poly_ngon(n=12, rx=0.48, rz=0.48, rot_deg=0.0):
    return [(math.cos(math.radians(i * 360.0 / n + rot_deg)) * rx,
             math.sin(math.radians(i * 360.0 / n + rot_deg)) * rz) for i in range(n)]


def poly_star(points=5, outer_r=0.50, inner_r=0.25, rot_deg=90.0):
    pts = []
    total = points * 2
    for i in range(total):
        a = math.radians(rot_deg + i * 360.0 / total)
        r = outer_r if i % 2 == 0 else inner_r
        pts.append((math.cos(a) * r, math.sin(a) * r))
    return pts


def poly_heart(n=48, rx=0.48, rz=0.48):
    pts = []
    for i in range(n):
        t = 2 * math.pi * i / n
        x = 16.0 * (math.sin(t) ** 3)
        z = 13.0 * math.cos(t) - 5.0 * math.cos(2 * t) - 2.0 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((x / 17.5 * rx, (z + 2.2) / 17.0 * rz))
    return pts


def poly_pear(n=48, rx=0.38, rz=0.50, sharpness=0.82):
    pts = []
    for i in range(n):
        t = 2 * math.pi * i / n
        st, ct = math.sin(t), math.cos(t)
        # Teardrop wider at bottom (ct < 0), crisp point at top (ct > 0)
        pinch = (1.0 - sharpness * 0.48 * ct)
        x = st * rx * pinch
        z = ct * rz
        # Sharpen top apex slightly
        if ct > 0.3:
            x *= max(0.08, 1.0 - ((ct - 0.3) / 0.7) ** 1.45 * 0.72)
        pts.append((x, z))
    return pts


def poly_marquise(n=40, rx=0.24, rz=0.52, curve_s=0.0):
    pts = []
    for i in range(n):
        t = 2 * math.pi * i / n
        ct, st = math.cos(t), math.sin(t)
        x = math.copysign(abs(st) ** 1.35, st) * rx
        z = ct * rz
        if abs(curve_s) > 1e-5:
            x += math.sin(ct * math.pi) * curve_s * rz
        pts.append((x, z))
    return pts


def poly_trillion(n_per_side=10, r=0.50, bulge=0.14):
    verts = [(0.0, r), (-r * 0.88, -r * 0.56), (r * 0.88, -r * 0.56)]
    pts = []
    for s in range(3):
        a = Vector((verts[s][0], verts[s][1]))
        b = Vector((verts[(s + 1) % 3][0], verts[(s + 1) % 3][1]))
        mid = (a + b) * 0.5
        out = mid.normalized()
        for k in range(n_per_side):
            t = k / n_per_side
            p = a.lerp(b, t) + out * (math.sin(t * math.pi) * bulge * r)
            pts.append((p.x, p.y))
    return pts


def poly_kite(rx=0.38, rz_top=0.50, rz_bot=0.50, mid_z=0.05):
    return [(0.0, rz_top), (rx, mid_z), (0.0, -rz_bot), (-rx, mid_z)]


def poly_crescent(n=36, outer_r=0.50, inner_r=0.35, inner_offset_x=0.22):
    pts = []
    # Outer arc (left side from top to bottom)
    for i in range(n):
        a = math.radians(65.0 + i * (230.0 / (n - 1)))
        pts.append((math.cos(a) * outer_r, math.sin(a) * outer_r))
    # Inner arc back from bottom to top
    for i in range(n - 2, 0, -1):
        a = math.radians(-115.0 + i * (230.0 / (n - 1)))
        # Solve intersection nicely by mapping angle on inner circle shifted +X
        px = inner_offset_x + math.cos(math.pi - a) * inner_r
        pz = math.sin(math.pi - a) * inner_r
        pts.append((px, pz))
    return pts


def poly_lotus_pinwheel(petals=6, n_total=72, outer_r=0.50, inner_r=0.33, swirl=0.28):
    pts = []
    for i in range(n_total):
        t = i / n_total
        a = 2 * math.pi * t
        wave = (math.sin(petals * a + swirl * math.cos(petals * a)) * 0.5 + 0.5)
        r = inner_r + (outer_r - inner_r) * (wave ** 0.75)
        sa = a + swirl * (1.0 - wave) * 0.45
        pts.append((math.cos(sa) * r, math.sin(sa) * r))
    return pts


# =============================================================================
# HIGH-CRAFT BMESH GEOMETRY HELPERS
# =============================================================================

def _finalize_bmesh(name: str, bm: bmesh.types.BMesh, mat=None, flat_shade: bool = True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:
        poly.use_smooth = not flat_shade
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def apply_bevel(obj, width=0.008, segments=1, angle_limit_deg=26.0):
    mod = obj.modifiers.new(name="Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(angle_limit_deg)
    mod.harden_normals = False
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def assign_front_planar_uv(obj, pad: float = 0.03, fit_square: bool = True, bbox_override=None):
    """Map world X,Z cleanly to [pad..1-pad] UV space matching front/back 2D reference image layout."""
    bpy.context.view_layer.update()
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    mw = obj.matrix_world

    if bbox_override is not None:
        x0, x1, z0, z1 = bbox_override
    else:
        wpts = [mw @ v.co for v in mesh.vertices]
        xs = [p.x for p in wpts]
        zs = [p.z for p in wpts]
        x0, x1 = min(xs), max(xs)
        z0, z1 = min(zs), max(zs)

    cx, cz = 0.5 * (x0 + x1), 0.5 * (z0 + z1)
    dx, dz = max(x1 - x0, 1e-5), max(z1 - z0, 1e-5)
    span = max(dx, dz) if fit_square else None
    avail = 1.0 - 2.0 * pad

    for poly in mesh.polygons:
        for li in poly.loop_indices:
            v = mw @ mesh.vertices[mesh.loops[li].vertex_index].co
            if fit_square:
                u = 0.5 + ((v.x - cx) / span) * avail
                w = 0.5 + ((v.z - cz) / span) * avail
            else:
                u = pad + ((v.x - x0) / dx) * avail
                w = pad + ((v.z - z0) / dz) * avail
            uv_layer[li].uv = (max(0.0, min(1.0, u)), max(0.0, min(1.0, w)))


def assign_box_uv(obj, scale: float = 1.4):
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    for poly in mesh.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            if az >= ax and az >= ay:
                uv = (co.x * scale + 0.5, co.y * scale + 0.5)
            elif ax >= ay:
                uv = (co.y * scale + 0.5, co.z * scale + 0.5)
            else:
                uv = (co.x * scale + 0.5, co.z * scale + 0.5)
            uv_layer[li].uv = uv


def make_cut_gem(
    name: str,
    poly_2d,
    depth_front: float = 0.16,
    depth_back: float = 0.24,
    table_scale: float = 0.56,
    pav_mid_scale: float = 0.68,
    pav_mid_y: float = 0.58,
    crown_mid_scale: float = 0.80,
    crown_mid_y: float = 0.55,
    girdle_thick: float = 0.045,
    culet_scale: float = 0.04,
    back_is_dome: bool = False,
    dome_rings: int = 5,
    mat=None,
    flat_shade: bool = True,
    bevel_w: float = 0.005,
    step_tiers: int = 0,
    twist_deg: float = 0.0,
    dome_front: bool = False,
    center_offset=(0.0, 0.0),
):
    """
    Build a precision multi-tier faceted gemstone upright in the X-Z plane (front facing -Y, back facing +Y).
    Supports brilliant cuts, emerald/Asscher step-cuts, cabochon domes, and twisted star cuts.
    """
    bm = bmesh.new()
    n = len(poly_2d)
    cx, cz = center_offset

    # Profile slices: (y_coord, scale, rot_rad) from front apex (-Y) to back apex (+Y)
    slices = []
    if dome_front:
        for k in range(dome_rings, 0, -1):
            frac = k / dome_rings
            ang = frac * (math.pi * 0.5)
            sc = max(0.06, math.cos(ang))
            yy = -depth_front * math.sin(ang)
            slices.append((yy, sc, 0.0))
    elif step_tiers > 0:
        for k in range(step_tiers, 0, -1):
            f = k / step_tiers
            sc = table_scale + (1.0 - table_scale) * (1.0 - f ** 0.9)
            yy = -depth_front * (0.28 + 0.72 * f)
            slices.append((yy, sc, 0.0))
    else:
        slices.append((-depth_front, table_scale, 0.0))
        slices.append((-depth_front * crown_mid_y, crown_mid_scale, math.radians(twist_deg * 0.5)))

    # Girdle band
    slices.append((-girdle_thick * 0.5, 1.0, 0.0))
    slices.append((girdle_thick * 0.5, 1.0, 0.0))

    if back_is_dome:
        for k in range(1, dome_rings + 1):
            frac = k / dome_rings
            ang = frac * (math.pi * 0.5)
            sc = max(0.06, math.cos(ang))
            yy = depth_back * math.sin(ang)
            slices.append((yy, sc, 0.0))
    elif step_tiers > 0:
        for k in range(1, step_tiers + 1):
            f = k / step_tiers
            sc = max(culet_scale, 1.0 - (1.0 - culet_scale) * (f ** 1.05))
            yy = depth_back * (0.22 + 0.78 * f)
            slices.append((yy, sc, 0.0))
    else:
        slices.append((depth_back * pav_mid_y, pav_mid_scale, math.radians(twist_deg * 0.5)))
        slices.append((depth_back, culet_scale, math.radians(twist_deg)))

    rings = []
    for (yy, sc, rot) in slices:
        cr, sr = math.cos(rot), math.sin(rot)
        ring = []
        for (px, pz) in poly_2d:
            lx, lz = (px - cx) * sc, (pz - cz) * sc
            rx = lx * cr - lz * sr + cx
            rz = lx * sr + lz * cr + cz
            ring.append(bm.verts.new((rx, yy, rz)))
        rings.append(ring)

    # Front cap (table center fan so facets triangulate symmetrically!)
    front_center = bm.verts.new((cx, -depth_front - (0.006 if not dome_front else 0.01), cz))
    for i in range(n):
        j = (i + 1) % n
        try:
            bm.faces.new((front_center, rings[0][j], rings[0][i]))
        except ValueError:
            pass

    # Side rings
    for r_idx in range(len(rings) - 1):
        r0 = rings[r_idx]
        r1 = rings[r_idx + 1]
        for i in range(n):
            j = (i + 1) % n
            try:
                bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
            except ValueError:
                pass

    # Back cap
    back_center = bm.verts.new((cx, depth_back + (0.008 if not back_is_dome else 0.012), cz))
    for i in range(n):
        j = (i + 1) % n
        try:
            bm.faces.new((back_center, rings[-1][i], rings[-1][j]))
        except ValueError:
            pass

    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=flat_shade)
    if bevel_w > 0 and flat_shade:
        apply_bevel(obj, width=bevel_w, segments=1, angle_limit_deg=22.0)
    assign_front_planar_uv(obj, pad=0.03, fit_square=True)
    return obj


def make_bezel_frame(
    name: str,
    poly_2d,
    radius: float = 0.026,
    y_pos: float = 0.0,
    scale_xz: float = 1.015,
    minor_seg: int = 10,
    mat=None,
    closed: bool = True,
    depth_scale: float = 1.0,
):
    """Create a sculpted metallic bezel collar hugging any 2D gem contour."""
    pts = [(x * scale_xz, y_pos, z * scale_xz) for (x, z) in poly_2d]
    obj = make_curve_tube(name, pts, radius=radius, segs=minor_seg, mat=mat, closed=closed, depth_scale=depth_scale)
    assign_box_uv(obj, scale=2.2)
    return obj


def make_curve_tube(
    name: str,
    points,
    radius: float = 0.02,
    radii=None,
    segs: int = 10,
    mat=None,
    closed: bool = False,
    depth_scale: float = 1.0,
):
    """Sweep a smooth circular/elliptical tube along a 3D polyline with optional per-point radius."""
    pts = [Vector(p) for p in points]
    n_pts = len(pts)
    bm = bmesh.new()
    rings = []
    up_ref = Vector((0.0, 1.0, 0.0))

    for i in range(n_pts):
        if closed:
            p_prev = pts[(i - 1) % n_pts]
            p_next = pts[(i + 1) % n_pts]
            tang = (p_next - p_prev)
        elif i == 0:
            tang = pts[1] - pts[0]
        elif i == n_pts - 1:
            tang = pts[-1] - pts[-2]
        else:
            tang = pts[i + 1] - pts[i - 1]
        if tang.length < 1e-6:
            tang = Vector((0.0, 0.0, 1.0))
        tang.normalize()

        ref = up_ref if abs(tang.dot(up_ref)) < 0.9 else Vector((1.0, 0.0, 0.0))
        n1 = tang.cross(ref).normalized()
        n2 = tang.cross(n1).normalized()
        r = radii[i] if radii is not None else radius
        ring = []
        for s in range(segs):
            a = 2 * math.pi * s / segs
            offset = n1 * (math.cos(a) * r) + n2 * (math.sin(a) * r * depth_scale)
            ring.append(bm.verts.new(pts[i] + offset))
        rings.append(ring)

    count = n_pts if closed else n_pts - 1
    for i in range(count):
        r0 = rings[i]
        r1 = rings[(i + 1) % n_pts]
        for s in range(segs):
            t = (s + 1) % segs
            try:
                bm.faces.new((r0[s], r0[t], r1[t], r1[s]))
            except ValueError:
                pass
    if not closed:
        bm.faces.new(reversed(rings[0]))
        bm.faces.new(rings[-1])

    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=False)
    assign_box_uv(obj, scale=2.0)
    return obj


def make_torus_ring(name: str, major_r=0.45, minor_r=0.025, major_seg=48, minor_seg=14, mat=None, rot_deg=(0, 0, 0), loc=(0, 0, 0)):
    bm = bmesh.new()
    rings = []
    for i in range(major_seg):
        a = 2 * math.pi * i / major_seg
        cx, cz = math.cos(a) * major_r, math.sin(a) * major_r
        r_dir = Vector((math.cos(a), 0.0, math.sin(a)))
        y_dir = Vector((0.0, 1.0, 0.0))
        ring = []
        for j in range(minor_seg):
            b = 2 * math.pi * j / minor_seg
            p = Vector((cx, 0.0, cz)) + r_dir * (math.cos(b) * minor_r) + y_dir * (math.sin(b) * minor_r)
            ring.append(bm.verts.new(p))
        rings.append(ring)
    for i in range(major_seg):
        r0, r1 = rings[i], rings[(i + 1) % major_seg]
        for j in range(minor_seg):
            k = (j + 1) % minor_seg
            bm.faces.new((r0[j], r1[j], r1[k], r0[k]))
    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=False)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_box_uv(obj, scale=2.0)
    return obj


def make_gear_ring(name: str, outer_r=0.14, inner_r=0.08, teeth=12, thickness=0.03, tooth_depth=0.022, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    bm = bmesh.new()
    segs = teeth * 4
    pts = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        slot = i % 4
        r = outer_r + (tooth_depth if slot in (1, 2) else 0.0)
        pts.append((math.cos(a) * r, math.sin(a) * r))
    in_pts = [(math.cos(2 * math.pi * i / segs) * inner_r, math.sin(2 * math.pi * i / segs) * inner_r) for i in range(segs)]
    hy = thickness * 0.5
    f_out = [bm.verts.new((x, -hy, z)) for (x, z) in pts]
    b_out = [bm.verts.new((x, hy, z)) for (x, z) in pts]
    f_in = [bm.verts.new((x, -hy, z)) for (x, z) in in_pts]
    b_in = [bm.verts.new((x, hy, z)) for (x, z) in in_pts]
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((f_out[i], f_out[j], b_out[j], b_out[i]))
        bm.faces.new((f_in[j], f_in[i], b_in[i], b_in[j]))
        bm.faces.new((f_in[i], f_in[j], f_out[j], f_out[i]))
        bm.faces.new((b_out[i], b_out[j], b_in[j], b_in[i]))
    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_box_uv(obj, scale=2.5)
    return obj


def make_beveled_box(name: str, size=(0.1, 0.1, 0.1), bevel=0.008, segs=2, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    if bevel > 0:
        apply_bevel(obj, width=bevel, segments=segs, angle_limit_deg=25.0)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_box_uv(obj, scale=2.0)
    return obj


def make_cylinder(name: str, radius=0.05, length=0.3, segs=28, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0), bevel=0.004, cap=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=radius, radius2=radius, depth=length)
    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=False)
    if bevel > 0 and cap:
        apply_bevel(obj, width=bevel, segments=1, angle_limit_deg=40.0)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_box_uv(obj, scale=2.2)
    return obj


def make_uv_sphere(name: str, radius=0.14, segs=24, rings=16, mat=None, loc=(0, 0, 0), flat_shade=False, scale=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=flat_shade)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_front_planar_uv(obj, pad=0.04, fit_square=True)
    return obj


def make_crystal_prism(name: str, sides=6, radius=0.16, height=0.52, tip_h=0.20, base_taper=0.86, tip_skew=(0.0, 0.0), seed=0, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Natural faceted mineral crystal spire with organic facet asymmetry."""
    rng = random.Random(seed)
    bm = bmesh.new()
    r_bot = [radius * base_taper * rng.uniform(0.86, 1.12) for _ in range(sides)]
    r_top = [radius * rng.uniform(0.85, 1.14) for _ in range(sides)]
    z_sh = [height + rng.uniform(-0.045, 0.045) * height for _ in range(sides)]
    angs = [2 * math.pi * i / sides + rng.uniform(-0.08, 0.08) for i in range(sides)]

    bot_v = [bm.verts.new((math.cos(angs[i]) * r_bot[i], math.sin(angs[i]) * r_bot[i], 0.0)) for i in range(sides)]
    mid_v = [bm.verts.new((math.cos(angs[i]) * (r_bot[i] + r_top[i]) * 0.52, math.sin(angs[i]) * (r_bot[i] + r_top[i]) * 0.52, height * 0.52)) for i in range(sides)]
    top_v = [bm.verts.new((math.cos(angs[i]) * r_top[i], math.sin(angs[i]) * r_top[i], z_sh[i])) for i in range(sides)]
    apex = bm.verts.new((tip_skew[0], tip_skew[1], height + tip_h))
    base_c = bm.verts.new((0.0, 0.0, -0.025))

    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((bot_v[i], bot_v[j], mid_v[j], mid_v[i]))
        bm.faces.new((mid_v[i], mid_v[j], top_v[j], top_v[i]))
        bm.faces.new((top_v[i], top_v[j], apex))
        bm.faces.new((base_c, bot_v[j], bot_v[i]))

    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    apply_bevel(obj, width=radius * 0.035, segments=1, angle_limit_deg=24.0)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_front_planar_uv(obj, pad=0.04, fit_square=True)
    return obj


def make_rock_matrix(name: str, scale_xyz=(0.30, 0.22, 0.20), seed=42, subdivisions=3, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Organic craggy mineral host rock (strictly dielectric)."""
    rng = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=1.0)
    freqs = [(rng.uniform(1.6, 3.8), rng.uniform(1.6, 3.8), rng.uniform(1.6, 3.8), rng.uniform(0, 6.28), rng.uniform(0.08, 0.19)) for _ in range(4)]
    for v in bm.verts:
        p = v.co
        d = 1.0
        for fx, fy, fz, ph, amp in freqs:
            d += math.sin(p.x * fx + ph) * math.cos(p.y * fy - ph * 0.7) * math.sin(p.z * fz + ph * 0.5) * amp
        # Slight flat fracture planes
        d *= rng.uniform(0.95, 1.04)
        v.co = Vector((p.x * scale_xyz[0] * d, p.y * scale_xyz[1] * d, p.z * scale_xyz[2] * d))
    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_box_uv(obj, scale=2.2)
    return obj


def make_sculpted_feather(name: str, length=0.28, width=0.065, thick=0.016, curve_z=0.045, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Individually modeled curved feather blade with central rachis ridge (for Legendary Blueprint wings)."""
    bm = bmesh.new()
    steps = 7
    rings = []
    for i in range(steps):
        t = i / (steps - 1)
        x = t * length
        # Taper softly then crisp tip
        w = width * math.sin(max(0.05, t) * math.pi * 0.92) ** 0.72 * (1.0 - 0.15 * t)
        th = thick * (1.0 - 0.55 * t)
        z_c = math.sin(t * math.pi * 0.75) * curve_z
        y_c = (t ** 1.6) * 0.028
        # Diamond cross-section for sharp sculpted feather ridge
        ring = [
            bm.verts.new((x, y_c - th, z_c)),          # front spine
            bm.verts.new((x, y_c, z_c + w * 0.5)),     # upper barb
            bm.verts.new((x, y_c + th * 0.7, z_c)),    # back spine
            bm.verts.new((x, y_c, z_c - w * 0.5)),     # lower barb
        ]
        rings.append(ring)
    for i in range(steps - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(4):
            t = (s + 1) % 4
            bm.faces.new((r0[s], r0[t], r1[t], r1[s]))
    bm.faces.new(reversed(rings[0]))
    bm.faces.new(rings[-1])
    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_box_uv(obj, scale=2.5)
    return obj


def make_uv_plane(name: str, width=0.55, height=0.72, segs_x=10, segs_z=14, curve_y=0.0, double_sided_solid=0.006, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Slightly curved thin 3D holographic schematic plate with exact [0..1] UVs on both front & back."""
    bm = bmesh.new()
    verts_f = []
    verts_b = []
    hy = max(0.001, double_sided_solid * 0.5)
    for iz in range(segs_z + 1):
        vz = iz / segs_z
        z = (vz - 0.5) * height
        row_f = []
        row_b = []
        for ix in range(segs_x + 1):
            ux = ix / segs_x
            x = (ux - 0.5) * width
            yc = math.sin(vz * math.pi) * curve_y
            row_f.append(bm.verts.new((x, yc - hy, z)))
            row_b.append(bm.verts.new((x, yc + hy, z)))
        verts_f.append(row_f)
        verts_b.append(row_b)

    for iz in range(segs_z):
        for ix in range(segs_x):
            bm.faces.new((verts_f[iz][ix], verts_f[iz][ix + 1], verts_f[iz + 1][ix + 1], verts_f[iz + 1][ix]))
            bm.faces.new((verts_b[iz][ix + 1], verts_b[iz][ix], verts_b[iz + 1][ix], verts_b[iz + 1][ix + 1]))
    # Edge rim
    for ix in range(segs_x):
        bm.faces.new((verts_f[0][ix + 1], verts_f[0][ix], verts_b[0][ix], verts_b[0][ix + 1]))
        bm.faces.new((verts_f[segs_z][ix], verts_f[segs_z][ix + 1], verts_b[segs_z][ix + 1], verts_b[segs_z][ix]))
    for iz in range(segs_z):
        bm.faces.new((verts_f[iz][0], verts_f[iz + 1][0], verts_b[iz + 1][0], verts_b[iz][0]))
        bm.faces.new((verts_f[iz + 1][segs_x], verts_f[iz][segs_x], verts_b[iz][segs_x], verts_b[iz + 1][segs_x]))

    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=False)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    assign_front_planar_uv(obj, pad=0.0, fit_square=False)
    return obj


def make_uv_disc(name: str, radius=0.35, segs=48, thick=0.008, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Thin holographic circular schematic disc with crisp planar [0..1] UVs on both sides."""
    bm = bmesh.new()
    hy = thick * 0.5
    cf = bm.verts.new((0, -hy, 0))
    cb = bm.verts.new((0, hy, 0))
    rf = [bm.verts.new((math.cos(2 * math.pi * i / segs) * radius, -hy, math.sin(2 * math.pi * i / segs) * radius)) for i in range(segs)]
    rb = [bm.verts.new((math.cos(2 * math.pi * i / segs) * radius, hy, math.sin(2 * math.pi * i / segs) * radius)) for i in range(segs)]
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((cf, rf[j], rf[i]))
        bm.faces.new((cb, rb[i], rb[j]))
        bm.faces.new((rf[i], rf[j], rb[j], rb[i]))
    obj = _finalize_bmesh(name, bm, mat=mat, flat_shade=False)
    assign_front_planar_uv(obj, pad=0.0, fit_square=True)
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.location = loc
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return obj


def join_objects_by_material(objs, base_name: str):
    """Join objects into one clean mesh preserving material slots, or keep cleanly parented."""
    valid = [o for o in objs if o is not None and o.type == "MESH"]
    if not valid:
        raise RuntimeError(f"No mesh objects for {base_name}")
    bpy.ops.object.select_all(action="DESELECT")
    for o in valid:
        o.select_set(True)
    bpy.context.view_layer.objects.active = valid[0]
    if len(valid) > 1:
        bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = base_name
    joined.data.name = base_name + "_Mesh"
    return joined


def normalize_and_seat(objs, target_extent: float = 1.0, ground_z: float = 0.0):
    """Uniformly scale and translate objects so combined bbox centers on X=0, Y=0, minZ=ground_z, maxExtent=target_extent."""
    bpy.context.view_layer.update()
    pts = []
    for o in objs:
        if o.type != "MESH":
            continue
        for corner in o.bound_box:
            pts.append(o.matrix_world @ Vector(corner))
    xs = [p.x for p in pts]
    ys = [p.y for p in pts]
    zs = [p.z for p in pts]
    cx, cy = 0.5 * (min(xs) + max(xs)), 0.5 * (min(ys) + max(ys))
    zmin = min(zs)
    span = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs), 1e-5)
    sc = target_extent / span

    for o in objs:
        o.location = Vector(((o.location.x - cx) * sc, (o.location.y - cy) * sc, (o.location.z - zmin) * sc + ground_z))
        o.scale = o.scale * sc
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def mesh_stats(obj):
    deps = bpy.context.evaluated_depsgraph_get()
    eo = obj.evaluated_get(deps)
    me = eo.to_mesh()
    me.calc_loop_triangles()
    nv = len(me.vertices)
    nt = len(me.loop_triangles)
    eo.to_mesh_clear()
    return nv, nt


# =============================================================================
# CYCLES CPU MULTI-VIEW STUDIO QA RENDERER + SIDE-BY-SIDE COMPOSER
# =============================================================================

def _setup_qa_studio():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.threads_mode = "AUTO"
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.04
    scene.cycles.samples = 14
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transmission_bounces = 4
    scene.cycles.transparent_max_bounces = 6

    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.20

    world = bpy.data.worlds.new("QAStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.042, 0.046, 0.068, 1.0)
        bg.inputs["Strength"].default_value = 0.78

    def add_area(name, loc, target, energy, color, size):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.location = loc
        direction = Vector(target) - Vector(loc)
        lo.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        return lo

    # Crisp 4-point jewelry studio lighting
    objs = []
    objs.append(add_area("KeyLight", (1.6, -2.0, 2.2), (0, 0, 0.5), 95.0, (1.0, 0.96, 0.90), 1.5))
    objs.append(add_area("FillLight", (-2.1, -1.6, 1.2), (0, 0, 0.5), 48.0, (0.76, 0.88, 1.0), 1.9))
    objs.append(add_area("RimLight", (0.2, 2.2, 1.9), (0, 0, 0.5), 88.0, (0.90, 0.95, 1.0), 1.5))
    objs.append(add_area("FrontGlint", (-0.5, -2.5, 0.5), (0, 0, 0.5), 16.0, (1.0, 1.0, 1.0), 0.9))

    # Subtle matte dark turntable disc
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=0.95, radius2=0.95, depth=0.04)
    gmat = bpy.data.materials.new("QAStudioGround")
    gmat.use_nodes = True
    bsdf = gmat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.045, 0.048, 0.058, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.62
        bsdf.inputs["Metallic"].default_value = 0.1
    ground = _finalize_bmesh("QAStudioGround", bm, mat=gmat, flat_shade=False)
    ground.location = (0, 0, -0.025)
    objs.append(ground)
    return objs


def render_asset_qa_row(obj, asset_id: str, ref_2d_path: Path, out_row_path: Path, tile: int = 320, samples: int = 12):
    """Render [2D Ref | Front | 3/4 Hero | Back | Top] contact row for immediate side-by-side visual QA."""
    scene = bpy.context.scene
    studio_objs = _setup_qa_studio()
    scene.cycles.samples = samples
    scene.render.resolution_x = tile
    scene.render.resolution_y = tile
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 52
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    studio_objs.append(cam_obj)

    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs, ys, zs = [c.x for c in corners], [c.y for c in corners], [c.z for c in corners]
    center = Vector(((min(xs) + max(xs)) * 0.5, (min(ys) + max(ys)) * 0.5, (min(zs) + max(zs)) * 0.5))
    radius = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)) * 0.56
    dist = radius * 3.45

    views = [
        ("FRONT", Vector((0.0, -dist, 0.08 * dist))),
        ("HERO 3/4", Vector((0.55 * dist, -0.82 * dist, 0.34 * dist))),
        ("BACK", Vector((0.12 * dist, dist, 0.14 * dist))),
        ("TOP", Vector((0.0, -0.18 * dist, dist * 1.05))),
    ]

    nv, nt = mesh_stats(obj)
    row = Image.new("RGB", (tile * 5, tile + 30), (14, 15, 20))
    dr = ImageDraw.Draw(row)

    # Column 0: 2D Reference
    if ref_2d_path and Path(ref_2d_path).exists():
        ref = Image.open(ref_2d_path).convert("RGBA")
        ref.thumbnail((tile - 16, tile - 16), Image.LANCZOS)
        bg = Image.new("RGBA", (tile, tile), (16, 17, 22, 255))
        bg.paste(ref, ((tile - ref.width) // 2, (tile - ref.height) // 2), ref)
        row.paste(bg.convert("RGB"), (0, 28))
    dr.text((10, 8), f"2D REF: {asset_id}", fill=(255, 218, 120))

    tmp_dir = Path("/tmp/pe_jb_qa")
    tmp_dir.mkdir(parents=True, exist_ok=True)
    for idx, (vlabel, offset) in enumerate(views, start=1):
        cam_obj.location = center + offset
        cam_obj.rotation_euler = (center - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
        tmp_png = tmp_dir / f"{asset_id}_{idx}.png"
        scene.render.filepath = str(tmp_png)
        bpy.ops.render.render(write_still=True)
        if tmp_png.exists():
            tile_im = Image.open(tmp_png).convert("RGB")
            row.paste(tile_im, (idx * tile, 28))
            tmp_png.unlink(missing_ok=True)
        dr.text((idx * tile + 10, 8), f"{vlabel}  ({nt} tris / {nv} verts)", fill=(220, 232, 248))

    out_row_path.parent.mkdir(parents=True, exist_ok=True)
    row.save(out_row_path, optimize=True)

    # Cleanup studio helper objects
    for so in studio_objs:
        bpy.data.objects.remove(so, do_unlink=True)


def compose_vertical_sheet(row_paths, out_sheet_path: Path):
    rows = [Image.open(p).convert("RGB") for p in row_paths if Path(p).exists()]
    if not rows:
        return
    w = max(r.width for r in rows)
    h = sum(r.height for r in rows)
    sheet = Image.new("RGB", (w, h), (10, 11, 16))
    y = 0
    for r in rows:
        sheet.paste(r, (0, y))
        y += r.height
    out_sheet_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_sheet_path, optimize=True)


# =============================================================================
# FULL ASSET EXPORT BUNDLE (FBX + URP/LIT .MAT + .META + QA)
# =============================================================================

def export_asset_bundle(
    asset_id: str,
    kind: str,
    mesh_objs,
    mat_specs: list,
    target_extent: float = 1.0,
    ref_2d_path: Path = None,
    qa_out_row: Path = None,
    qa_tile: int = 280,
    qa_samples: int = 12,
    do_qa: bool = True,
) -> dict:
    """
    Join mesh objects into <asset_id>, normalize & seat on Z=0, write Unity URP/Lit .mat + .meta,
    export FBX with repository #4496 flags, write .fbx.meta with externalObjects remaps,
    and optionally render side-by-side 2D-vs-3D Cycles QA row.
    """
    ensure_folder_meta(OUT_MODELS[kind])
    ensure_folder_meta(OUT_TEXTURES[kind])
    ensure_folder_meta(OUT_MATERIALS[kind])

    joined = join_objects_by_material(mesh_objs, asset_id)
    normalize_and_seat([joined], target_extent=target_extent, ground_z=0.0)

    # Triangulate n-gons (>4 verts) cleanly so Blender FBX exporter writes complete tangent space for Unity
    bm_tri = bmesh.new()
    bm_tri.from_mesh(joined.data)
    ngons = [f for f in bm_tri.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm_tri, faces=ngons, quad_method="BEAUTY", ngon_method="BEAUTY")
        bm_tri.to_mesh(joined.data)
        joined.data.update()
    bm_tri.free()

    # Write Unity URP/Lit materials & collect FBX slot remaps
    mat_remaps = {}
    for spec in mat_specs:
        mname = spec["mat_name"]
        if spec.get("existing_mat_guid"):
            mat_remaps[mname] = spec["existing_mat_guid"]
        else:
            mat_p = OUT_MATERIALS[kind] / f"{mname}.mat"
            mg = write_urp_lit_mat(
                mat_p, mname,
                albedo_guid=spec.get("albedo_guid"),
                normal_guid=spec.get("normal_guid"),
                metallic_guid=spec.get("metallic_guid"),
                emissive_guid=spec.get("emissive_guid"),
                base_color=spec.get("base_color", (1, 1, 1, 1)),
                emission_color=spec.get("emission_color", (0, 0, 0)),
                metallic=spec.get("metallic", 0.0),
                smoothness=spec.get("smoothness", 0.88),
                bump_scale=spec.get("bump_scale", 1.0),
                clear_coat_mask=spec.get("clear_coat_mask", 0.0),
                transparent=spec.get("transparent", False),
                double_sided=spec.get("double_sided", False),
            )
            mat_remaps[mname] = mg

    # Verify every material slot on joined mesh is in mat_remaps
    active_remaps = {}
    for slot in joined.material_slots:
        if slot.material and slot.material.name in mat_remaps:
            active_remaps[slot.material.name] = mat_remaps[slot.material.name]

    fbx_path = OUT_MODELS[kind] / f"{asset_id}.fbx"
    bpy.ops.object.select_all(action="DESELECT")
    joined.select_set(True)
    bpy.context.view_layer.objects.active = joined

    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        object_types={"MESH"},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        path_mode="RELATIVE",
        embed_textures=False,
    )
    write_fbx_meta(fbx_path, active_remaps)

    nv, nt = mesh_stats(joined)
    fsize = fbx_path.stat().st_size if fbx_path.exists() else 0
    print(f"[AAA_EXPORT] {kind}/{asset_id}.fbx | verts={nv} tris={nt} bytes={fsize} mats={len(active_remaps)}")

    if do_qa and qa_out_row is not None:
        render_asset_qa_row(joined, asset_id, ref_2d_path, qa_out_row, tile=qa_tile, samples=qa_samples)

    return {"id": asset_id, "verts": nv, "tris": nt, "bytes": fsize, "fbx": str(fbx_path)}
