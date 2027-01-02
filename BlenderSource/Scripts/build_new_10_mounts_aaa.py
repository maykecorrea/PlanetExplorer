#!/usr/bin/env python3
"""
build_new_10_mounts_aaa.py
Reproducible headless Blender 4.0.2 pipeline for the 10 new Google Drive mounts (18..27).

Usage:
  /usr/bin/blender --background --python-exit-code 1 \
      --python BlenderSource/Scripts/build_new_10_mounts_aaa.py -- --only mount_amethyst_wyvern
  /usr/bin/blender --background --python-exit-code 1 \
      --python BlenderSource/Scripts/build_new_10_mounts_aaa.py -- --all

Optional flags:
  --stage-dir <path>   Override /tmp/pe_mounts_stage
  --qa-dir <path>      Override /tmp/pe_mounts_qa
  --samples <int>      Cycles samples for 256x256 UI icon (default: 14)
  --skip-validate      Skip full edge-stretch check (debug only)

Outputs per mount:
  - Game/Assets/Resources/Textures/Mounts/<id>_{albedo,normal,metallic,emissive}.png (+ .meta)
  - Game/Assets/Resources/Materials/Mounts/Mat_<id>.mat (+ .meta, URP/Lit, _Cull: 0 double-sided)
  - Game/Assets/Resources/Models/Mounts/<id>.fbx (+ Legacy .fbx.meta: Idle/Run/Fly)
  - Game/Assets/Resources/Textures/UI/Mounts/<id>.png (+ Sprite .meta, 256x256 RGBA)
  - /tmp/pe_mounts_stage/<id>_seat.json (Unity-space saddle seat & bounds measurements)
  - /tmp/pe_mounts_qa/final_<id>.png (labeled QA preview tile)
"""

from __future__ import annotations

import argparse
import fcntl
import hashlib
import json
import math
import os
import shutil
import sys
import tempfile
from pathlib import Path
from typing import Dict, List, Optional, Tuple

import bpy
import numpy as np
from mathutils import Quaternion, Vector

_SCRIPTS_DIR = Path(__file__).resolve().parent
if str(_SCRIPTS_DIR) not in sys.path:
    sys.path.insert(0, str(_SCRIPTS_DIR))

import mount_anat_common as MAC  # noqa: E402


def _ensure_pil():
    """Import Pillow lazily, appending compatible Python 3.12 site-packages if needed."""
    try:
        from PIL import Image, ImageDraw, ImageFilter
        return Image, ImageDraw, ImageFilter
    except ImportError:
        py_ver = f"python{sys.version_info.major}.{sys.version_info.minor}"
        candidates = [
            Path("/usr/lib/python3/dist-packages"),
            Path("/usr/local/lib") / py_ver / "dist-packages",
            Path("/opt/pyenv/versions/3.12.16/lib/python3.12/site-packages"),
        ]
        pyenv_root = Path("/opt/pyenv/versions")
        if pyenv_root.is_dir():
            for sp in sorted(pyenv_root.glob(f"*/lib/{py_ver}/site-packages"), reverse=True):
                candidates.append(sp)
        for cand in candidates:
            if (cand / "PIL").is_dir() and str(cand) not in sys.path:
                sys.path.append(str(cand))
        from PIL import Image, ImageDraw, ImageFilter
        return Image, ImageDraw, ImageFilter


REPO_ROOT = _SCRIPTS_DIR.parents[1]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
RES_ROOT = ASSETS_ROOT / "Resources"

OUT_MODELS = RES_ROOT / "Models" / "Mounts"
OUT_MATERIALS = RES_ROOT / "Materials" / "Mounts"
OUT_TEXTURES = RES_ROOT / "Textures" / "Mounts"
OUT_UI_ICONS = RES_ROOT / "Textures" / "UI" / "Mounts"

DEFAULT_STAGE_DIR = Path("/tmp/pe_mounts_stage")
DEFAULT_QA_DIR = Path("/tmp/pe_mounts_qa")
LOCK_FILE = Path("/tmp/pe_mounts_guid_lock")

SHADER_URP_LIT_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
URP_ASSET_VERSION_SCRIPT_GUID = "d0353a89b1f911e48b9e16bdc9f2e058"

BODY_MASK_ALL = (
    "01000000010000000100000001000000010000000100000001000000"
    "010000000100000001000000010000000100000001000000"
)

# Verified facing Blender -Y (= Unity +Z) for all 10 mounts (yaw_fix_deg = 0.0).
MOUNT_SPECS: List[dict] = [
    {
        "zip": "18",
        "id": "mount_amethyst_wyvern",
        "rig": "quad_winged2",
        "extent": 4.2,
        "em_from_zip": True,
        "em_palette": ((0.78, 0.34, 0.98), (0.98, 0.62, 1.00)),
        "em_color": (1.35, 0.72, 1.55),
        "accent": (0.78, 0.42, 0.96),
    },
    {
        "zip": "19",
        "id": "mount_crystal_rhino",
        "rig": "quad_heavy",
        "extent": 3.5,
        "em_from_zip": False,
        "em_palette": ((0.74, 0.28, 0.98), (0.98, 0.56, 1.00)),
        "em_color": (1.55, 0.78, 1.85),
        "accent": (0.76, 0.34, 0.98),
    },
    {
        "zip": "20",
        "id": "mount_abyssal_eel_serpent",
        "rig": "serpent_fins",
        "extent": 4.3,
        "em_from_zip": True,
        "em_palette": ((0.18, 0.85, 1.00), (0.55, 1.00, 0.95)),
        "em_color": (0.55, 1.45, 1.75),
        "accent": (0.24, 0.85, 0.98),
    },
    {
        "zip": "21",
        "id": "mount_celestial_quadwing_dragon",
        "rig": "quad_winged4",
        "extent": 4.4,
        "em_from_zip": True,
        "em_palette": ((0.72, 0.78, 1.00), (0.95, 0.86, 1.00)),
        "em_color": (1.25, 1.15, 1.55),
        "accent": (0.75, 0.82, 1.00),
    },
    {
        "zip": "22",
        "id": "mount_chitin_stalker",
        "rig": "hexapod",
        "extent": 3.7,
        "em_from_zip": False,
        "em_palette": ((0.88, 0.42, 0.16), (0.48, 0.92, 0.28)),
        "em_color": (1.45, 0.85, 0.40),
        "accent": (0.86, 0.46, 0.22),
    },
    {
        "zip": "23",
        "id": "mount_crimson_void_drake",
        "rig": "quad_winged2",
        "extent": 4.2,
        "em_from_zip": True,
        "em_palette": ((0.98, 0.28, 0.48), (0.90, 0.48, 1.00)),
        "em_color": (1.65, 0.62, 0.88),
        "accent": (0.98, 0.32, 0.52),
    },
    {
        "zip": "24",
        "id": "mount_seraphic_sixwing_griffin",
        "rig": "biped_winged6",
        "extent": 4.2,
        "em_from_zip": False,
        "em_palette": ((1.00, 0.88, 0.58), (0.85, 0.94, 1.00)),
        "em_color": (1.45, 1.32, 0.95),
        "accent": (0.98, 0.86, 0.58),
    },
    {
        "zip": "25",
        "id": "mount_astral_kraken_glider",
        "rig": "kraken_glider",
        "extent": 4.0,
        "em_from_zip": True,
        "em_palette": ((0.42, 0.68, 1.00), (0.78, 0.58, 1.00)),
        "em_color": (0.72, 1.05, 1.75),
        "accent": (0.48, 0.68, 1.00),
    },
    {
        "zip": "26",
        "id": "mount_obsidian_arachnid",
        "rig": "hexapod_wide",
        "extent": 3.8,
        "em_from_zip": False,
        "em_palette": ((0.98, 0.36, 0.16), (0.55, 0.26, 0.92)),
        "em_color": (1.55, 0.65, 0.38),
        "accent": (0.92, 0.42, 0.22),
    },
    {
        "zip": "27",
        "id": "mount_glacial_aegis_bear",
        "rig": "quad_halo",
        "extent": 3.5,
        "em_from_zip": True,
        "em_palette": ((0.38, 0.88, 1.00), (0.82, 0.96, 1.00)),
        "em_color": (0.68, 1.38, 1.80),
        "accent": (0.38, 0.86, 1.00),
    },
]

SPEC_BY_ID: Dict[str, dict] = {s["id"]: s for s in MOUNT_SPECS}


# =============================================================================
# FILE-LOCKED GUID ALLOCATOR & UNITY .META / .MAT WRITERS
# =============================================================================

_GUID_CACHE: Optional[set] = None


def _collect_guids() -> set:
    guids = set()
    for root, _, files in os.walk(ASSETS_ROOT):
        for fname in files:
            if not fname.endswith(".meta"):
                continue
            try:
                with open(os.path.join(root, fname), "r", encoding="utf-8", errors="ignore") as fh:
                    for _ in range(4):
                        ln = fh.readline()
                        if ln.startswith("guid:"):
                            g = ln.split(":", 1)[1].strip().lower()
                            if len(g) == 32:
                                guids.add(g)
                            break
            except OSError:
                pass
    return guids


def _read_existing_meta_guid(meta_path: Path) -> Optional[str]:
    if not meta_path.exists():
        return None
    try:
        for ln in meta_path.read_text(encoding="utf-8", errors="ignore").splitlines()[:4]:
            if ln.startswith("guid:"):
                g = ln.split(":", 1)[1].strip().lower()
                if len(g) == 32:
                    return g
    except OSError:
        pass
    return None


def alloc_guid(target: Path) -> str:
    """Preserve existing .meta GUID or allocate a collision-free GUID under flock."""
    mp = Path(str(target) + ".meta")
    existing = _read_existing_meta_guid(mp)
    if existing:
        return existing

    global _GUID_CACHE
    LOCK_FILE.parent.mkdir(parents=True, exist_ok=True)
    with open(LOCK_FILE, "a+") as lf:
        fcntl.flock(lf.fileno(), fcntl.LOCK_EX)
        try:
            existing = _read_existing_meta_guid(mp)
            if existing:
                return existing
            if _GUID_CACHE is None:
                _GUID_CACHE = _collect_guids()
            rel = str(target.resolve().relative_to(REPO_ROOT.resolve())).replace("\\", "/")
            i = 0
            while True:
                h = hashlib.md5(f"pe_mount_aaa:{rel}:{i}".encode("utf-8")).hexdigest().lower()
                if h not in _GUID_CACHE:
                    _GUID_CACHE.add(h)
                    return h
                i += 1
        finally:
            fcntl.flock(lf.fileno(), fcntl.LOCK_UN)


def ensure_folder_meta(d: Path) -> None:
    d.mkdir(parents=True, exist_ok=True)
    mp = Path(str(d) + ".meta")
    if mp.exists():
        return
    g = alloc_guid(d)
    if not mp.exists():
        mp.write_text(
            f"fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n"
            f"  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
            encoding="utf-8",
            newline="\n",
        )


def write_tex_meta(p: Path, kind: str, max_size: int = 1024) -> str:
    g = alloc_guid(p)
    is_srgb = 1 if kind in ("albedo", "emissive") else 0
    tex_type = 1 if kind == "normal" else 0
    crunch = 1 if kind in ("albedo", "emissive") else 0
    dcomp = 1 if kind in ("albedo", "emissive") else 2
    cq = 85 if kind in ("albedo", "emissive", "metallic") else 100
    sprite_id = hashlib.md5((g + "s").encode("utf-8")).hexdigest().lower()
    content = f"""fileFormatVersion: 2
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
  compressionQuality: {cq}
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
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: {dcomp}
    compressionQuality: {cq}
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
    compressionQuality: {cq}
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
    compressionQuality: {cq}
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
    spriteID: {sprite_id}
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
    Path(str(p) + ".meta").write_text(content, encoding="utf-8", newline="\n")
    return g


def write_sprite_meta(p: Path, max_size: int = 256) -> str:
    g = alloc_guid(p)
    sprite_id = hashlib.md5((g + "sp").encode("utf-8")).hexdigest().lower()
    content = f"""fileFormatVersion: 2
guid: {g}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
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
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 100
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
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
    textureCompression: 1
    compressionQuality: 100
    crunchedCompression: 0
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
    textureCompression: 1
    compressionQuality: 100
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
    customData: []
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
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
    Path(str(p) + ".meta").write_text(content, encoding="utf-8", newline="\n")
    return g


def write_urp_mat(
    mat_path: Path,
    mat_name: str,
    al_g: Optional[str],
    nm_g: Optional[str],
    mt_g: Optional[str],
    em_g: Optional[str],
    em_color: Tuple[float, float, float] = (1.5, 1.5, 1.5),
) -> str:
    """Write double-sided (_Cull: 0) URP/Lit material + .mat.meta matching reference YAML."""
    kws = []
    if em_g:
        kws.append("_EMISSION")
    if mt_g:
        kws.append("_METALLICSPECGLOSSMAP")
    if nm_g:
        kws.append("_NORMALMAP")
    kws = sorted(kws)
    kw_b = "  m_ValidKeywords:\n" + "".join(f"  - {k}\n" for k in kws) if kws else "  m_ValidKeywords: []\n"
    tr = lambda g: f"{{fileID: 2800000, guid: {g}, type: 3}}" if g else "{fileID: 0}"
    ec = em_color if em_g else (0.0, 0.0, 0.0)
    content = f"""%YAML 1.1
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
{kw_b}  m_InvalidKeywords: []
  m_LightmapFlags: 1
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  disabledShaderPasses:
  - MOTIONVECTORS
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {tr(al_g)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _BumpMap:
        m_Texture: {tr(nm_g)}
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
        m_Texture: {tr(em_g)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MainTex:
        m_Texture: {tr(al_g)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MetallicGlossMap:
        m_Texture: {tr(mt_g)}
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
    - _BumpScale: 1
    - _ClearCoatMask: 0
    - _ClearCoatSmoothness: 0
    - _Cull: 0
    - _Cutoff: 0.4
    - _DetailAlbedoMapScale: 1
    - _DetailNormalMapScale: 1
    - _DstBlend: 0
    - _DstBlendAlpha: 0
    - _EnvironmentReflections: 1
    - _GlossMapScale: {1.0 if mt_g else 0.0}
    - _Glossiness: 0
    - _GlossyReflections: 0
    - _Metallic: {1.0 if mt_g else 0.0}
    - _OcclusionStrength: 1
    - _Parallax: 0.005
    - _QueueOffset: 0
    - _ReceiveShadows: 1
    - _Smoothness: {1.0 if mt_g else 0.55}
    - _SmoothnessTextureChannel: 0
    - _SpecularHighlights: 1
    - _SrcBlend: 1
    - _SrcBlendAlpha: 1
    - _Surface: 0
    - _WorkflowMode: 1
    - _XRMotionVectorsPass: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
    - _Color: {{r: 1, g: 1, b: 1, a: 1}}
    - _EmissionColor: {{r: {ec[0]:.3g}, g: {ec[1]:.3g}, b: {ec[2]:.3g}, a: 1}}
    - _SpecColor: {{r: 0.19999996, g: 0.19999996, b: 0.19999996, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""
    mat_path.write_text(content, encoding="utf-8", newline="\n")
    g = alloc_guid(mat_path)
    meta_content = (
        f"fileFormatVersion: 2\nguid: {g}\nNativeFormatImporter:\n"
        f"  externalObjects: {{}}\n  mainObjectFileID: 2100000\n"
        f"  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    )
    Path(str(mat_path) + ".meta").write_text(meta_content, encoding="utf-8", newline="\n")
    return g


def _clip_internal_id(mount_id: str, clip_name: str) -> int:
    digest = hashlib.md5(f"{mount_id}:{clip_name}".encode("utf-8")).digest()
    val = int.from_bytes(digest[:8], "big", signed=True)
    return val if val != 0 else 1


def write_fbx_meta_legacy(fbx_path: Path, mount_id: str, mat_name: str, mat_guid: str) -> str:
    """Write Legacy ModelImporter .fbx.meta matching mount_anu_khor_lupine.fbx.meta exactly."""
    g = alloc_guid(fbx_path)
    clip_blocks = []
    for clip_name, f_start, f_end in MAC.CLIP_SPECS:
        cid = _clip_internal_id(mount_id, clip_name)
        clip_blocks.append(f"""    - serializedVersion: 16
      name: {clip_name}
      takeName: Armature|{clip_name}
      internalID: {cid}
      firstFrame: {f_start}
      lastFrame: {f_end}
      wrapMode: 2
      orientationOffsetY: 0
      level: 0
      cycleOffset: 0
      loop: 0
      hasAdditiveReferencePose: 0
      loopTime: 1
      loopBlend: 0
      loopBlendOrientation: 0
      loopBlendPositionY: 0
      loopBlendPositionXZ: 0
      keepOriginalOrientation: 0
      keepOriginalPositionY: 1
      keepOriginalPositionXZ: 0
      heightFromFeet: 0
      mirror: 0
      bodyMask: {BODY_MASK_ALL}
      curves: []
      events: []
      transformMask: []
      maskType: 3
      maskSource: {{instanceID: 0}}
      additiveReferencePoseFrame: 0""")
    clips_yaml = "\n".join(clip_blocks)
    content = f"""fileFormatVersion: 2
guid: {g}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
  externalObjects:
  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: {mat_name}
    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}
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
    clipAnimations:
{clips_yaml}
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
  importAnimation: 1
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
  animationType: 1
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
    Path(str(fbx_path) + ".meta").write_text(content, encoding="utf-8", newline="\n")
    return g


# =============================================================================
# UV-MASKED EMISSIVE GENERATOR (PURE NUMPY + PIL, NO SCIPY)
# =============================================================================

def _rasterize_uv_mask(obj, size: int = 1024) -> np.ndarray:
    """Rasterize mesh triangle UVs onto a binary float mask (H, W) using Pillow."""
    Image, ImageDraw, _ = _ensure_pil()
    mask_im = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(mask_im)
    me = obj.data
    uv_layer = me.uv_layers.active
    if uv_layer is None:
        return np.ones((size, size), dtype=np.float32)

    me.calc_loop_triangles()
    uvs = uv_layer.data
    scale = float(size - 1)
    for tri in me.loop_triangles:
        li0, li1, li2 = tri.loops[0], tri.loops[1], tri.loops[2]
        u0, v0 = uvs[li0].uv
        u1, v1 = uvs[li1].uv
        u2, v2 = uvs[li2].uv
        # Wrap UVs slightly outside [0,1] into [0,1] conservatively
        pts = [
            (max(0.0, min(1.0, u0)) * scale, (1.0 - max(0.0, min(1.0, v0))) * scale),
            (max(0.0, min(1.0, u1)) * scale, (1.0 - max(0.0, min(1.0, v1))) * scale),
            (max(0.0, min(1.0, u2)) * scale, (1.0 - max(0.0, min(1.0, v2))) * scale),
        ]
        draw.polygon(pts, fill=255)
    return (np.asarray(mask_im, dtype=np.float32) / 255.0)


def _dilate_rgb_inside_mask(rgb: np.ndarray, mask: np.ndarray, iters: int = 4) -> np.ndarray:
    """Dilate RGB glow outward by `iters` pixels for mipmap bleed safety (pure numpy)."""
    out = rgb.copy()
    occ = mask > 0.5
    shifts = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)]
    for _ in range(iters):
        acc = np.zeros_like(out)
        cnt = np.zeros(occ.shape, dtype=np.float32)
        for dy, dx in shifts:
            sh_occ = np.roll(np.roll(occ, dy, axis=0), dx, axis=1)
            sh_rgb = np.roll(np.roll(out, dy, axis=0), dx, axis=1)
            # Zero wrapped border artifacts
            if dy > 0:
                sh_occ[:dy, :] = False
            elif dy < 0:
                sh_occ[dy:, :] = False
            if dx > 0:
                sh_occ[:, :dx] = False
            elif dx < 0:
                sh_occ[:, dx:] = False
            m = sh_occ.astype(np.float32)
            acc += sh_rgb * m[:, :, None]
            cnt += m
        fill = (~occ) & (cnt > 0.0)
        if not np.any(fill):
            break
        out[fill] = acc[fill] / cnt[fill, None]
        occ[fill] = True
    return out


def generate_uv_masked_emissive(
    obj,
    albedo_path: Path,
    out_em_path: Path,
    em_palette: Tuple[Tuple[float, float, float], Tuple[float, float, float]],
    size: int = 1024,
) -> Tuple[int, float]:
    """Generate clean UV-masked emissive RGB PNG from albedo highlights blended with palette."""
    Image, _, ImageFilter = _ensure_pil()
    al_im = Image.open(albedo_path).convert("RGB")
    if al_im.size != (size, size):
        al_im = al_im.resize((size, size), Image.LANCZOS)
    al = np.asarray(al_im, dtype=np.float32) / 255.0

    uv_mask = _rasterize_uv_mask(obj, size=size)
    # Build smooth luminance + saturation + palette-proximity signal inside UV islands
    lum = 0.2126 * al[:, :, 0] + 0.7152 * al[:, :, 1] + 0.0722 * al[:, :, 2]
    cmax = al.max(axis=-1)
    cmin = al.min(axis=-1)
    sat = (cmax - cmin) / np.maximum(cmax, 1e-4)

    p0 = np.array(em_palette[0], dtype=np.float32)
    p1 = np.array(em_palette[1], dtype=np.float32)
    p0_n = p0 / max(1e-4, float(np.linalg.norm(p0)))
    al_norm = np.linalg.norm(al, axis=-1, keepdims=True)
    cos_sim = np.clip((al * p0_n[None, None, :]).sum(axis=-1) / np.maximum(al_norm[:, :, 0], 1e-4), 0.0, 1.0)

    # Combine saturated colored features (crystals/runes/eyes) + brightest highlights
    raw_sig = np.maximum(
        np.clip((sat - 0.30) / 0.45, 0.0, 1.0) * np.clip((lum - 0.14) / 0.45, 0.0, 1.0) * (0.45 + 0.55 * cos_sim),
        np.clip((lum - 0.62) / 0.34, 0.0, 1.0) ** 1.35,
    )
    raw_sig *= uv_mask

    # Ensure meaningful highlights even on very dark/low-saturation assets
    valid = raw_sig[uv_mask > 0.5]
    if valid.size > 0:
        p95 = float(np.percentile(valid, 95))
        p995 = float(np.percentile(valid, 99.5))
        if p995 < 0.22:
            boost_thr = float(np.percentile(lum[uv_mask > 0.5], 88))
            fallback_sig = np.clip((lum - boost_thr * 0.85) / max(0.08, 1.0 - boost_thr * 0.85), 0.0, 1.0)
            raw_sig = np.maximum(raw_sig, fallback_sig * uv_mask * 0.72)
        elif p95 > 0.40:
            # Keep emissive selective (focused on veins/crystals/trim, not full body wash)
            raw_sig = np.clip((raw_sig - 0.18) / 0.82, 0.0, 1.0) ** 1.25

    # Soft bloom blur for natural emissive falloff inside islands (PIL GaussianBlur, no scipy)
    sig_u8 = np.clip(raw_sig * 255.0, 0, 255).astype(np.uint8)
    sig_blur = np.asarray(Image.fromarray(sig_u8, mode="L").filter(ImageFilter.GaussianBlur(radius=1.4)), dtype=np.float32) / 255.0
    sig = np.maximum(raw_sig, sig_blur * 0.65) * uv_mask

    # Blend primary and secondary palette tones by intensity
    t = np.clip(sig[:, :, None], 0.0, 1.0)
    tint = p0[None, None, :] * (1.0 - t) + p1[None, None, :] * t
    em_rgb = np.clip((0.35 * al + 0.65 * tint) * (sig[:, :, None] ** 0.92), 0.0, 1.0)

    # Dilate 4px outside UV islands for clean mipmap borders while keeping background dark
    em_dilated = _dilate_rgb_inside_mask(em_rgb, uv_mask, iters=4)
    arr = np.clip(em_dilated * 255.0, 0, 255).astype(np.uint8)

    # Guarantee visible emissive peak >= 30
    peak = int(arr.max())
    if peak < 30:
        if peak > 0:
            arr = np.clip(arr.astype(np.float32) * (96.0 / float(peak)), 0, 255).astype(np.uint8)
        else:
            # Absolute fallback: center UV mask tinted lightly
            arr = np.clip((uv_mask[:, :, None] * p0[None, None, :]) * 80.0, 0, 255).astype(np.uint8)

    out_em_path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(arr, mode="RGB").save(out_em_path, optimize=True)
    return int(arr.max()), float(arr.mean())


def prepare_emissive_texture(obj, spec: dict, stage_dir: Path, dst_em: Path) -> Tuple[str, int, float]:
    """Copy staged emissive if enabled and non-black, otherwise generate UV-masked emissive."""
    Image, _, _ = _ensure_pil()
    src_em = stage_dir / "emissive.png"
    dst_al = stage_dir / "albedo.png"
    if spec["em_from_zip"] and src_em.exists():
        im = Image.open(src_em).convert("RGB")
        arr = np.asarray(im, dtype=np.uint8)
        peak = int(arr.max())
        if peak >= 10:
            if im.size != (1024, 1024):
                im = im.resize((1024, 1024), Image.LANCZOS)
            im.save(dst_em, optimize=True)
            return "zip", peak, float(arr.mean())
    peak, mean = generate_uv_masked_emissive(obj, dst_al, dst_em, spec["em_palette"], size=1024)
    return "uv_masked", peak, mean


# =============================================================================
# GEOMETRY MEASUREMENT & ANATOMICAL RIG BUILDERS
# =============================================================================

def _pts_np(obj) -> np.ndarray:
    n = len(obj.data.vertices)
    buf = np.empty(n * 3, dtype=np.float32)
    obj.data.vertices.foreach_get("co", buf)
    return buf.reshape((n, 3))


def _dorsal_z(pts: np.ndarray, W: float, y_center: float, y_half: float, pct: float = 78.0, x_frac: float = 0.14) -> float:
    m = (np.abs(pts[:, 0]) <= x_frac * W) & (np.abs(pts[:, 1] - y_center) <= y_half)
    sl = pts[m]
    if len(sl) < 8:
        m2 = np.abs(pts[:, 1] - y_center) <= max(y_half * 1.5, 0.25)
        sl = pts[m2]
    if len(sl) == 0:
        return float(np.percentile(pts[:, 2], 65))
    return float(np.percentile(sl[:, 2], pct))


def _mid_z(pts: np.ndarray, W: float, y_center: float, y_half: float, x_frac: float = 0.16) -> float:
    m = (np.abs(pts[:, 0]) <= x_frac * W) & (np.abs(pts[:, 1] - y_center) <= y_half)
    sl = pts[m]
    if len(sl) < 8:
        m2 = np.abs(pts[:, 1] - y_center) <= max(y_half * 1.6, 0.25)
        sl = pts[m2]
    if len(sl) == 0:
        return float(np.percentile(pts[:, 2], 50))
    return float(0.5 * (np.percentile(sl[:, 2], 25) + np.percentile(sl[:, 2], 78)))


def _detect_foot_clusters_pos_x(pts: np.ndarray, L: float, z_max: float = 0.24, min_count: int = 35) -> List[Tuple[float, float, float]]:
    """Find +X lower-limb anchor centroids ordered front (-Y) -> back (+Y)."""
    low = pts[(pts[:, 2] <= z_max) & (pts[:, 0] >= 0.05)]
    if len(low) < min_count:
        return []
    ys = np.sort(low[:, 1])
    # Group contiguous Y clusters separated by >= 0.09*L air gaps
    gap = max(0.18, 0.08 * L)
    groups = [[0]]
    for i in range(1, len(ys)):
        if ys[i] - ys[i - 1] > gap:
            groups.append([i])
        else:
            groups[-1].append(i)
    order = np.argsort(low[:, 1])
    clusters = []
    for g in groups:
        if len(g) < min_count:
            continue
        sl = low[order[g]]
        clusters.append((float(sl[:, 0].mean()), float(sl[:, 1].mean()), float(max(0.02, np.percentile(sl[:, 2], 15)))))
    return clusters


def _pick_n_leg_anchors(
    pts: np.ndarray,
    L: float,
    W: float,
    expected_n: int,
    fallback_fracs: List[Tuple[float, float]],
    z_max: float = 0.26,
) -> List[Tuple[float, float, float]]:
    """Return `expected_n` +X foot anchors (x, y, z) from mesh clusters or safe proportional fallbacks."""
    found = _detect_foot_clusters_pos_x(pts, L, z_max=z_max, min_count=30)
    if len(found) == expected_n:
        return found
    # Retry with tighter gap/threshold for close-set feet
    if len(found) < expected_n:
        low = pts[(pts[:, 2] <= z_max + 0.08) & (pts[:, 0] >= 0.05)]
        if len(low) >= expected_n * 20:
            # Slice by fallback Y midpoints
            ys_fb = [yf * L for _, yf in fallback_fracs]
            picked = []
            for idx, (xf, yf) in enumerate(fallback_fracs):
                y_lo = -0.6 * L if idx == 0 else 0.5 * (ys_fb[idx - 1] + ys_fb[idx])
                y_hi = 0.6 * L if idx == expected_n - 1 else 0.5 * (ys_fb[idx] + ys_fb[idx + 1])
                sl = low[(low[:, 1] >= y_lo) & (low[:, 1] <= y_hi)]
                if len(sl) >= 12:
                    picked.append((float(sl[:, 0].mean()), float(sl[:, 1].mean()), float(max(0.02, np.percentile(sl[:, 2], 15)))))
                else:
                    picked.append((xf * W, yf * L, 0.02))
            return picked
    if len(found) > expected_n:
        # Match each fallback Y to the closest unique detected cluster
        used = set()
        picked = []
        for xf, yf in fallback_fracs:
            ty = yf * L
            best_i = min((i for i in range(len(found)) if i not in used), key=lambda i: abs(found[i][1] - ty))
            used.add(best_i)
            picked.append(found[best_i])
        picked.sort(key=lambda t: t[1])
        return picked
    return [(xf * W, yf * L, 0.02) for xf, yf in fallback_fracs]


def _wing_tip_in_band(
    pts: np.ndarray,
    z_lo: float,
    z_hi: float,
    default_tip: Tuple[float, float, float],
    min_x: float = 0.45,
) -> Tuple[float, float, float]:
    sl = pts[(pts[:, 2] >= z_lo) & (pts[:, 2] <= z_hi) & (pts[:, 0] >= min_x)]
    if len(sl) < 25:
        return default_tip
    # Use p96 of X for stable wingtip anchor avoiding isolated spikes
    x_thr = float(np.percentile(sl[:, 0], 90))
    tip_sl = sl[sl[:, 0] >= x_thr]
    return (
        float(np.percentile(tip_sl[:, 0], 85)),
        float(np.median(tip_sl[:, 1])),
        float(np.median(tip_sl[:, 2])),
    )


def _mir(xyz: Tuple[float, float, float]) -> Tuple[float, float, float]:
    return (-xyz[0], xyz[1], xyz[2])


def _make_leg_chain(
    prefix: str,
    parent: str,
    hip: Tuple[float, float, float],
    foot: Tuple[float, float, float],
    outward_bulge: float = 0.0,
    fwd_knee_shift: float = 0.0,
) -> List[tuple]:
    """Create a 3-segment anatomical leg chain (hip -> knee -> ankle -> foot)."""
    h = Vector(hip)
    f = Vector(foot)
    mid1 = h.lerp(f, 0.38) + Vector((outward_bulge, fwd_knee_shift, 0.06 * abs(h.z - f.z)))
    mid2 = h.lerp(f, 0.72) + Vector((outward_bulge * 0.45, -fwd_knee_shift * 0.55, 0.02 * abs(h.z - f.z)))
    return [
        (f"{prefix}_1", parent, tuple(h), tuple(mid1)),
        (f"{prefix}_2", f"{prefix}_1", tuple(mid1), tuple(mid2)),
        (f"{prefix}_3", f"{prefix}_2", tuple(mid2), tuple(f)),
    ]


def _make_wing_chain(
    prefix: str,
    parent: str,
    root: Tuple[float, float, float],
    tip: Tuple[float, float, float],
    arch_z: float = 0.08,
    back_sweep: float = 0.08,
) -> List[tuple]:
    """Create a 3-segment articulated wing chain (shoulder -> elbow -> wrist -> tip)."""
    r = Vector(root)
    t = Vector(tip)
    p1 = r.lerp(t, 0.34) + Vector((0.0, -back_sweep * 0.35, arch_z))
    p2 = r.lerp(t, 0.70) + Vector((0.0, back_sweep * 0.45, arch_z * 0.45))
    return [
        (f"{prefix}_1", parent, tuple(r), tuple(p1)),
        (f"{prefix}_2", f"{prefix}_1", tuple(p1), tuple(p2)),
        (f"{prefix}_3", f"{prefix}_2", tuple(p2), tuple(t)),
    ]


def _find_bear_halo_and_floating_islands(obj, pts: np.ndarray) -> Tuple[set, List[List[int]]]:
    """Identify detached rear concentric golden halo ring islands and shoulder floating islands on mount 27."""
    islands = MAC.compute_welded_islands(obj, weld_dist=0.015)
    halo_verts = set()
    floating_rigid_islands: List[List[int]] = []
    for isl in islands:
        if len(isl) < 20:
            continue
        arr = pts[isl]
        zc = float(arr[:, 2].mean())
        yc = float(arr[:, 1].mean())
        xc = float(abs(arr[:, 0].mean()))
        # Rear floating golden halo rings centered around (0, +1.22, 2.20)
        if yc > 0.62 and zc > 1.85 and xc < 0.30 and len(isl) >= 80:
            halo_verts.update(isl)
        elif zc > 2.00 and xc > 0.55 and 100 <= len(isl) <= 1200:
            # Side floating golden shoulder halo rings (kept rigid so they never warp!)
            floating_rigid_islands.append(isl)
        elif len(isl) < 55:
            floating_rigid_islands.append(isl)
    return halo_verts, floating_rigid_islands


def build_rig_plan(obj, spec: dict, pts: np.ndarray) -> dict:
    """
    Build bone_specs, metadata maps, and animation style tuned to the mount's real scaled geometry.
    ALL 10 rigs include: Root -> Spine_Rear -> Spine_Mid -> Chest -> Neck_1 -> Neck_2 -> Head.
    """
    rig_type = spec["rig"]
    x0, x1 = float(pts[:, 0].min()), float(pts[:, 0].max())
    y0, y1 = float(pts[:, 1].min()), float(pts[:, 1].max())
    z0, z1 = float(pts[:, 2].min()), float(pts[:, 2].max())
    W, L, H = max(0.1, x1 - x0), max(0.1, y1 - y0), max(0.1, z1 - z0)

    bone_specs: List[tuple] = []
    leg_groups: List[str] = []
    wing_groups: List[str] = []
    fin_groups: List[str] = []
    tent_groups: List[str] = []
    tail_bones: List[str] = []
    halo_verts: set = set()
    rigid_islands: List[List[int]] = []

    def add_core(yr: float, ym: float, yc: float, yn1: float, yn2: float, yh: float, yt: float,
                 zr: float, zm: float, zc: float, zn1: float, zn2: float, zh: float, zt: float):
        bone_specs.extend([
            ("Root",       None,         (0.0, 0.0, 0.0), (0.0, 0.0, max(0.35, 0.45 * zm))),
            ("Spine_Rear", "Root",       (0.0, yr, zr),   (0.0, ym, zm)),
            ("Spine_Mid",  "Spine_Rear", (0.0, ym, zm),   (0.0, yc, zc)),
            ("Chest",      "Spine_Mid",  (0.0, yc, zc),   (0.0, yn1, zn1)),
            ("Neck_1",     "Chest",      (0.0, yn1, zn1), (0.0, yn2, zn2)),
            ("Neck_2",     "Neck_1",     (0.0, yn2, zn2), (0.0, yh, zh)),
            ("Head",       "Neck_2",     (0.0, yh, zh),   (0.0, yt, zt)),
        ])

    def add_tail(start_y: float, start_z: float, end_y: float, n_segs: int):
        ys = np.linspace(start_y, end_y, n_segs + 1)
        prev = "Spine_Rear"
        for i in range(n_segs):
            ya, yb = float(ys[i]), float(ys[i + 1])
            za = start_z if i == 0 else _mid_z(pts, W, ya, 0.14, x_frac=0.14)
            zb = _mid_z(pts, W, yb, 0.14, x_frac=0.14)
            bn = f"Tail_{i + 1}"
            bone_specs.append((bn, prev, (0.0, ya, za), (0.0, yb, zb)))
            tail_bones.append(bn)
            prev = bn

    if rig_type == "quad_winged2":
        feet = _pick_n_leg_anchors(pts, L, W, 2, [(0.14, -0.27), (0.12, 0.08)], z_max=0.25)
        fx, fy, fz = feet[0]
        bx, by, bz = feet[1]
        z_body = _mid_z(pts, W, 0.5 * (fy + by), 0.25, x_frac=0.14)
        z_sh = _mid_z(pts, W, fy, 0.22, x_frac=0.14)
        z_hip = _mid_z(pts, W, by, 0.22, x_frac=0.14)
        yr = by + 0.10
        ym = 0.5 * (fy + by)
        yc = fy + 0.18
        yn1 = fy - 0.16
        yn2 = 0.5 * (yn1 + y0) + 0.12
        yh = y0 + 0.28
        yt = y0 + 0.04
        add_core(
            yr, ym, yc, yn1, yn2, yh, yt,
            z_hip, z_body, z_sh,
            _mid_z(pts, W, yn1, 0.18, 0.12),
            _mid_z(pts, W, yn2, 0.16, 0.12),
            _mid_z(pts, W, yh, 0.16, 0.12),
            _mid_z(pts, W, yt, 0.14, 0.12),
        )
        add_tail(yr, z_hip * 0.94, y1 - 0.06, 4)

        hip_f = (max(0.24, fx * 0.85), fy + 0.08, z_sh * 0.92)
        hip_b = (max(0.24, bx * 0.85), by - 0.06, z_hip * 0.94)
        bone_specs.extend(_make_leg_chain("Leg_FL", "Chest", hip_f, (fx, fy, fz), outward_bulge=0.04, fwd_knee_shift=0.08))
        bone_specs.extend(_make_leg_chain("Leg_FR", "Chest", _mir(hip_f), _mir((fx, fy, fz)), outward_bulge=-0.04, fwd_knee_shift=0.08))
        bone_specs.extend(_make_leg_chain("Leg_BL", "Spine_Rear", hip_b, (bx, by, bz), outward_bulge=0.04, fwd_knee_shift=-0.10))
        bone_specs.extend(_make_leg_chain("Leg_BR", "Spine_Rear", _mir(hip_b), _mir((bx, by, bz)), outward_bulge=-0.04, fwd_knee_shift=-0.10))
        leg_groups = ["FL", "FR", "BL", "BR"]

        w_root = (0.30, ym - 0.18, _dorsal_z(pts, W, ym - 0.18, 0.25, pct=70) * 0.98)
        w_tip = _wing_tip_in_band(pts, max(z_sh + 0.25, 0.35 * H), z1, (x1 * 0.90, ym + 0.05, 0.72 * H), min_x=0.50)
        bone_specs.extend(_make_wing_chain("Wing_L", "Chest", w_root, w_tip, arch_z=0.14, back_sweep=0.08))
        bone_specs.extend(_make_wing_chain("Wing_R", "Chest", _mir(w_root), _mir(w_tip), arch_z=0.14, back_sweep=0.08))
        wing_groups = ["Wing_L", "Wing_R"]

    elif rig_type == "quad_winged4":
        feet = _pick_n_leg_anchors(pts, L, W, 2, [(0.10, -0.25), (0.10, 0.06)], z_max=0.25)
        fx, fy, fz = feet[0]
        bx, by, bz = feet[1]
        z_body = _mid_z(pts, W, 0.5 * (fy + by), 0.25, x_frac=0.14)
        z_sh = _mid_z(pts, W, fy, 0.22, x_frac=0.14)
        z_hip = _mid_z(pts, W, by, 0.22, x_frac=0.14)
        yr, ym, yc = by + 0.10, 0.5 * (fy + by), fy + 0.20
        yn1 = fy - 0.18
        yn2 = 0.5 * (yn1 + y0) + 0.14
        yh = y0 + 0.30
        yt = y0 + 0.04
        add_core(
            yr, ym, yc, yn1, yn2, yh, yt,
            z_hip, z_body, z_sh,
            _mid_z(pts, W, yn1, 0.18, 0.12),
            _mid_z(pts, W, yn2, 0.18, 0.12),
            _mid_z(pts, W, yh, 0.18, 0.12),
            _mid_z(pts, W, yt, 0.14, 0.12),
        )
        add_tail(yr, z_hip * 0.92, y1 - 0.06, 4)

        hip_f = (max(0.24, fx * 0.85), fy + 0.08, z_sh * 0.90)
        hip_b = (max(0.24, bx * 0.85), by - 0.06, z_hip * 0.92)
        bone_specs.extend(_make_leg_chain("Leg_FL", "Chest", hip_f, (fx, fy, fz), outward_bulge=0.04, fwd_knee_shift=0.08))
        bone_specs.extend(_make_leg_chain("Leg_FR", "Chest", _mir(hip_f), _mir((fx, fy, fz)), outward_bulge=-0.04, fwd_knee_shift=0.08))
        bone_specs.extend(_make_leg_chain("Leg_BL", "Spine_Rear", hip_b, (bx, by, bz), outward_bulge=0.04, fwd_knee_shift=-0.10))
        bone_specs.extend(_make_leg_chain("Leg_BR", "Spine_Rear", _mir(hip_b), _mir((bx, by, bz)), outward_bulge=-0.04, fwd_knee_shift=-0.10))
        leg_groups = ["FL", "FR", "BL", "BR"]

        # Upper primary pair + lower secondary pair
        w_root_u = (0.28, ym - 0.18, max(z_sh + 0.35, 0.50 * H))
        w_tip_u = _wing_tip_in_band(pts, 0.62 * H, z1, (x1 * 0.92, ym - 0.02, 0.84 * H), min_x=0.55)
        w_root_l = (0.28, ym - 0.02, max(z_sh + 0.08, 0.36 * H))
        w_tip_l = _wing_tip_in_band(pts, 0.30 * H, 0.60 * H, (x1 * 0.82, ym + 0.24, 0.44 * H), min_x=0.55)
        bone_specs.extend(_make_wing_chain("Wing_L", "Chest", w_root_u, w_tip_u, arch_z=0.14, back_sweep=0.08))
        bone_specs.extend(_make_wing_chain("Wing_R", "Chest", _mir(w_root_u), _mir(w_tip_u), arch_z=0.14, back_sweep=0.08))
        bone_specs.extend(_make_wing_chain("Wing2_L", "Spine_Mid", w_root_l, w_tip_l, arch_z=0.06, back_sweep=0.10))
        bone_specs.extend(_make_wing_chain("Wing2_R", "Spine_Mid", _mir(w_root_l), _mir(w_tip_l), arch_z=0.06, back_sweep=0.10))
        wing_groups = ["Wing_L", "Wing_R", "Wing2_L", "Wing2_R"]

    elif rig_type == "quad_heavy":
        # Mount 19 (crystal rhino) actually has 3 sturdy pairs of legs (6 total!).
        feet = _pick_n_leg_anchors(pts, L, W, 3, [(0.30, -0.23), (0.38, 0.06), (0.27, 0.35)], z_max=0.30)
        (fx, fy, fz), (mx, my, mz), (bx, by, bz) = feet
        yr, ym, yc = by - 0.14, my, fy + 0.16
        yn1, yn2, yh, yt = fy - 0.28, y0 + 0.50, y0 + 0.28, y0 + 0.04
        z_body = _mid_z(pts, W, my, 0.30, x_frac=0.22)
        add_core(
            yr, ym, yc, yn1, yn2, yh, yt,
            _mid_z(pts, W, yr, 0.22, 0.20),
            z_body,
            _mid_z(pts, W, yc, 0.22, 0.20),
            _mid_z(pts, W, yn1, 0.18, 0.18),
            _mid_z(pts, W, yn2, 0.18, 0.16),
            _mid_z(pts, W, yh, 0.16, 0.16),
            _mid_z(pts, W, yt, 0.14, 0.14),
        )
        add_tail(by + 0.08, _mid_z(pts, W, by + 0.08, 0.15, 0.16), y1 - 0.04, 2)
        hip_f = (fx * 0.72, fy + 0.04, z_body * 0.88)
        hip_m = (mx * 0.70, my, z_body * 0.86)
        hip_b = (bx * 0.72, by - 0.04, z_body * 0.88)
        for key, parent, hp, ft, blg in (
            ("FL", "Chest", hip_f, (fx, fy, fz), 0.06),
            ("FR", "Chest", _mir(hip_f), _mir((fx, fy, fz)), -0.06),
            ("ML", "Spine_Mid", hip_m, (mx, my, mz), 0.08),
            ("MR", "Spine_Mid", _mir(hip_m), _mir((mx, my, mz)), -0.08),
            ("BL", "Spine_Rear", hip_b, (bx, by, bz), 0.06),
            ("BR", "Spine_Rear", _mir(hip_b), _mir((bx, by, bz)), -0.06),
        ):
            bone_specs.extend(_make_leg_chain(f"Leg_{key}", parent, hp, ft, outward_bulge=blg))
            leg_groups.append(key)

    elif rig_type == "quad_halo":
        halo_verts, rigid_islands = _find_bear_halo_and_floating_islands(obj, pts)
        feet = _pick_n_leg_anchors(pts, L, W, 2, [(0.28, -0.22), (0.21, 0.36)], z_max=0.28)
        fx, fy, fz = feet[0]
        bx, by, bz = feet[1]
        yr, ym, yc = by - 0.18, 0.5 * (fy + by), fy + 0.18
        yn1, yn2, yh, yt = fy - 0.24, y0 + 0.48, y0 + 0.26, y0 + 0.04
        z_body = _mid_z(pts, W, ym, 0.28, x_frac=0.20)
        add_core(
            yr, ym, yc, yn1, yn2, yh, yt,
            _mid_z(pts, W, yr, 0.20, 0.18),
            z_body,
            _mid_z(pts, W, yc, 0.22, 0.18),
            _mid_z(pts, W, yn1, 0.18, 0.16),
            _mid_z(pts, W, yn2, 0.16, 0.16),
            _mid_z(pts, W, yh, 0.16, 0.14),
            _mid_z(pts, W, yt, 0.14, 0.14),
        )
        add_tail(by + 0.08, _mid_z(pts, W, by + 0.08, 0.15, 0.16) * 0.90, y1 - 0.04, 2)
        if halo_verts:
            h_pts = pts[list(halo_verts)]
            hc = tuple(float(v) for v in h_pts.mean(axis=0))
            bone_specs.append(("HaloRing", "Spine_Rear", hc, (hc[0], hc[1], hc[2] + 0.24)))
        hip_f = (fx * 0.72, fy + 0.04, z_body * 0.88)
        hip_b = (bx * 0.74, by - 0.04, z_body * 0.88)
        bone_specs.extend(_make_leg_chain("Leg_FL", "Chest", hip_f, (fx, fy, fz), outward_bulge=0.05))
        bone_specs.extend(_make_leg_chain("Leg_FR", "Chest", _mir(hip_f), _mir((fx, fy, fz)), outward_bulge=-0.05))
        bone_specs.extend(_make_leg_chain("Leg_BL", "Spine_Rear", hip_b, (bx, by, bz), outward_bulge=0.05))
        bone_specs.extend(_make_leg_chain("Leg_BR", "Spine_Rear", _mir(hip_b), _mir((bx, by, bz)), outward_bulge=-0.05))
        leg_groups = ["FL", "FR", "BL", "BR"]

    elif rig_type in ("hexapod", "hexapod_wide"):
        # Mounts 22 and 26 actually have 4 articulated leg pairs (8 legs total!).
        is_wide = rig_type == "hexapod_wide"
        fb = (
            [(0.38, -0.34), (0.46, -0.11), (0.44, 0.04), (0.35, 0.18)]
            if is_wide
            else [(0.34, -0.35), (0.45, -0.13), (0.45, 0.03), (0.34, 0.20)]
        )
        feet = _pick_n_leg_anchors(pts, L, W, 4, fb, z_max=0.28)
        (fx, fy, fz), (mfx, mfy, mfz), (mbx, mby, mbz), (bx, by, bz) = feet
        yr, ym, yc = mby + 0.12, 0.5 * (mfy + mby), mfy - 0.18
        yn1, yn2, yh, yt = fy - 0.10, y0 + 0.36, y0 + 0.20, y0 + 0.04
        z_body = _mid_z(pts, W, ym, 0.24, x_frac=0.18)
        add_core(
            yr, ym, yc, yn1, yn2, yh, yt,
            _mid_z(pts, W, yr, 0.20, 0.18),
            z_body,
            _mid_z(pts, W, yc, 0.20, 0.18),
            _mid_z(pts, W, yn1, 0.18, 0.16),
            _mid_z(pts, W, yn2, 0.16, 0.14),
            _mid_z(pts, W, yh, 0.14, 0.14),
            _mid_z(pts, W, yt, 0.12, 0.12),
        )
        add_tail(by + 0.10, _mid_z(pts, W, by + 0.10, 0.14, 0.16), y1 - 0.05, 3)

        bulge = 0.22 if is_wide else 0.14
        leg_defs = [
            ("FL", "Chest", (fx * 0.45, fy + 0.16, z_body * 0.88), (fx, fy, fz), bulge * 0.85),
            ("MFL", "Chest", (mfx * 0.42, mfy + 0.08, z_body * 0.86), (mfx, mfy, mfz), bulge),
            ("MBL", "Spine_Mid", (mbx * 0.42, mby + 0.02, z_body * 0.86), (mbx, mby, mbz), bulge),
            ("BL", "Spine_Rear", (bx * 0.44, by - 0.08, z_body * 0.86), (bx, by, bz), bulge * 0.85),
        ]
        for key, parent, hp, ft, blg in leg_defs:
            bone_specs.extend(_make_leg_chain(f"Leg_{key}", parent, hp, ft, outward_bulge=blg))
            bone_specs.extend(_make_leg_chain(f"Leg_{key.replace('L', 'R')}", parent, _mir(hp), _mir(ft), outward_bulge=-blg))
            leg_groups.extend([key, key.replace("L", "R")])

    elif rig_type == "biped_winged6":
        feet = _pick_n_leg_anchors(pts, L, W, 1, [(0.12, -0.03)], z_max=0.28)
        fx, fy, fz = feet[0]
        yr, ym, yc = fy + 0.20, fy + 0.04, fy - 0.14
        yn1, yn2, yh, yt = fy - 0.42, y0 + 0.62, y0 + 0.34, y0 + 0.04
        z_r = 0.34 * H
        z_m = 0.46 * H
        z_c = 0.56 * H
        z_n1 = 0.66 * H
        z_n2 = 0.72 * H
        z_h = 0.76 * H
        z_t = 0.74 * H
        add_core(yr, ym, yc, yn1, yn2, yh, yt, z_r, z_m, z_c, z_n1, z_n2, z_h, z_t)
        add_tail(yr + 0.08, z_r * 0.90, y1 - 0.08, 4)

        hip_b = (max(0.22, fx * 0.78), fy + 0.06, z_r * 0.95)
        bone_specs.extend(_make_leg_chain("Leg_BL", "Spine_Rear", hip_b, (fx, fy, fz), outward_bulge=0.05, fwd_knee_shift=0.10))
        bone_specs.extend(_make_leg_chain("Leg_BR", "Spine_Rear", _mir(hip_b), _mir((fx, fy, fz)), outward_bulge=-0.05, fwd_knee_shift=0.10))
        leg_groups = ["BL", "BR"]

        # 3 stacked feathered wing pairs (Upper, Mid, Lower)
        w_tiers = [
            ("Wing1", "Chest",      (0.28, yc - 0.05, 0.65 * H), (0.70 * H, z1,       (x1 * 0.92, 0.05, 0.88 * H))),
            ("Wing2", "Chest",      (0.30, ym + 0.02, 0.54 * H), (0.50 * H, 0.70 * H, (x1 * 0.94, 0.14, 0.60 * H))),
            ("Wing3", "Spine_Mid",  (0.30, yr + 0.02, 0.43 * H), (0.28 * H, 0.50 * H, (x1 * 0.84, 0.28, 0.40 * H))),
        ]
        for pref, parent, wr, (zlo, zhi, dtip) in w_tiers:
            wt = _wing_tip_in_band(pts, zlo, zhi, dtip, min_x=0.55)
            bone_specs.extend(_make_wing_chain(f"{pref}_L", parent, wr, wt, arch_z=0.10, back_sweep=0.06))
            bone_specs.extend(_make_wing_chain(f"{pref}_R", parent, _mir(wr), _mir(wt), arch_z=0.10, back_sweep=0.06))
            wing_groups.extend([f"{pref}_L", f"{pref}_R"])

    elif rig_type == "serpent_fins":
        yr, ym, yc = 0.05 * L, -0.09 * L, -0.22 * L
        yn1, yn2, yh, yt = -0.32 * L, -0.39 * L, -0.44 * L, y0 + 0.04
        add_core(
            yr, ym, yc, yn1, yn2, yh, yt,
            _mid_z(pts, W, yr, 0.20, 0.16),
            _mid_z(pts, W, ym, 0.20, 0.16),
            _mid_z(pts, W, yc, 0.20, 0.16),
            _mid_z(pts, W, yn1, 0.16, 0.16),
            _mid_z(pts, W, yn2, 0.16, 0.16),
            _mid_z(pts, W, yh, 0.14, 0.14),
            _mid_z(pts, W, yt, 0.12, 0.12),
        )
        add_tail(yr + 0.08, _mid_z(pts, W, yr + 0.08, 0.16, 0.14), y1 - 0.05, 5)
        # Side pectoral fins detected around y=[-0.40..-0.15]
        fin_tip = _wing_tip_in_band(pts, 0.0, 0.55 * H, (x1 * 0.92, -0.30, 0.18), min_x=0.35)
        fin_root = (0.24, -0.58, _mid_z(pts, W, -0.58, 0.18, 0.18) * 0.85)
        f_mid = tuple(Vector(fin_root).lerp(Vector(fin_tip), 0.52))
        bone_specs.extend([
            ("Fin_L_1", "Chest", fin_root, f_mid),
            ("Fin_L_2", "Fin_L_1", f_mid, fin_tip),
            ("Fin_R_1", "Chest", _mir(fin_root), _mir(f_mid)),
            ("Fin_R_2", "Fin_R_1", _mir(f_mid), _mir(fin_tip)),
        ])
        fin_groups = ["Fin_L", "Fin_R"]

    elif rig_type == "kraken_glider":
        yr, ym, yc = 0.08 * L, -0.06 * L, -0.20 * L
        yn1, yn2, yh, yt = -0.30 * L, -0.36 * L, -0.42 * L, y0 + 0.06
        add_core(
            yr, ym, yc, yn1, yn2, yh, yt,
            _mid_z(pts, W, yr, 0.22, 0.18),
            _mid_z(pts, W, ym, 0.22, 0.18),
            _mid_z(pts, W, yc, 0.22, 0.18),
            _mid_z(pts, W, yn1, 0.18, 0.16),
            _mid_z(pts, W, yn2, 0.16, 0.16),
            _mid_z(pts, W, yh, 0.16, 0.14),
            _mid_z(pts, W, yt, 0.14, 0.14),
        )
        add_tail(yr + 0.10, _mid_z(pts, W, yr + 0.10, 0.16, 0.16), y1 - 0.08, 4)
        # Side mantle flippers/glider fins
        f_root = (0.34, -0.45, _mid_z(pts, W, -0.45, 0.22, 0.20) * 0.90)
        f_tip = _wing_tip_in_band(pts, 0.05, 0.65 * H, (x1 * 0.92, -0.25, 0.32), min_x=0.45)
        f_mid = tuple(Vector(f_root).lerp(Vector(f_tip), 0.52))
        bone_specs.extend([
            ("Fin_L_1", "Chest", f_root, f_mid),
            ("Fin_L_2", "Fin_L_1", f_mid, f_tip),
            ("Fin_R_1", "Chest", _mir(f_root), _mir(f_mid)),
            ("Fin_R_2", "Fin_R_1", _mir(f_mid), _mir(f_tip)),
        ])
        fin_groups = ["Fin_L", "Fin_R"]

        # Front beard tentacles + trailing outer rear tentacles
        tf_r = (0.20, -1.25, 0.68)
        tf_t = (0.22, -1.72, 0.16)
        tf_m = tuple(Vector(tf_r).lerp(Vector(tf_t), 0.50))
        bone_specs.extend([
            ("Tent_FL_1", "Head", tf_r, tf_m),
            ("Tent_FL_2", "Tent_FL_1", tf_m, tf_t),
            ("Tent_FR_1", "Head", _mir(tf_r), _mir(tf_m)),
            ("Tent_FR_2", "Tent_FR_1", _mir(tf_m), _mir(tf_t)),
        ])
        tb_r = (0.36, 0.32, 0.95)
        tb_m1 = (0.58, 0.85, 0.62)
        tb_m2 = (0.64, 1.32, 0.42)
        tb_t = (0.52, 1.72, 0.28)
        bone_specs.extend([
            ("Tent_BL_1", "Spine_Rear", tb_r, tb_m1),
            ("Tent_BL_2", "Tent_BL_1", tb_m1, tb_m2),
            ("Tent_BL_3", "Tent_BL_2", tb_m2, tb_t),
            ("Tent_BR_1", "Spine_Rear", _mir(tb_r), _mir(tb_m1)),
            ("Tent_BR_2", "Tent_BR_1", _mir(tb_m1), _mir(tb_m2)),
            ("Tent_BR_3", "Tent_BR_2", _mir(tb_m2), _mir(tb_t)),
        ])
        tent_groups = ["Tent_FL", "Tent_FR", "Tent_BL", "Tent_BR"]

    else:
        raise ValueError(f"Unsupported rig type: {rig_type}")

    return {
        "bone_specs": bone_specs,
        "bone_names": [b[0] for b in bone_specs],
        "leg_groups": leg_groups,
        "wing_groups": wing_groups,
        "fin_groups": fin_groups,
        "tent_groups": tent_groups,
        "tail_bones": tail_bones,
        "halo_verts": halo_verts,
        "rigid_islands": rigid_islands,
        "bounds": (x0, x1, y0, y1, z0, z1, W, L, H),
    }


def _soft_capsule_weights(p: Vector, segs: List[Tuple[str, Vector, Vector]], sigma: float = 0.22) -> Dict[str, float]:
    dists = [MAC.point_to_segment_dist(p, a, b)[0] for _, a, b in segs]
    dmin = min(dists)
    inv2s2 = 1.0 / max(1e-6, 2.0 * sigma * sigma)
    raw = [math.exp(-max(0.0, d * d - dmin * dmin) * inv2s2) for d in dists]
    s = sum(raw)
    if s <= 1e-12:
        return {segs[0][0]: 1.0}
    return {segs[i][0]: raw[i] / s for i in range(len(segs))}


def compute_anatomical_weights(obj, plan: dict, rig_type: str) -> List[Dict[str, float]]:
    """Assign smooth, C1-continuous, side-segregated vertex weights across all bones."""
    seg_map = {bn: (Vector(h), Vector(t)) for bn, _, h, t in plan["bone_specs"]}
    leg_groups = plan["leg_groups"]
    wing_groups = plan["wing_groups"]
    fin_groups = plan["fin_groups"]
    tent_groups = plan["tent_groups"]
    tail_bones = plan["tail_bones"]
    halo_verts = plan["halo_verts"]
    rigid_islands = plan["rigid_islands"]
    _, _, y0, y1, _, _, W, L, H = plan["bounds"]

    core_chain = [
        (bn, seg_map[bn][0], seg_map[bn][1])
        for bn in ("Spine_Rear", "Spine_Mid", "Chest", "Neck_1", "Neck_2", "Head")
    ]
    tail_segs = [(bn, seg_map[bn][0], seg_map[bn][1]) for bn in tail_bones]

    # Pre-group limb segments
    def group_segs(prefixes: List[str], suffixes: Tuple[str, ...]):
        out = {}
        for pref in prefixes:
            segs = []
            for sf in suffixes:
                bn = f"{pref}_{sf}"
                if bn in seg_map:
                    segs.append((bn, seg_map[bn][0], seg_map[bn][1]))
            if segs:
                out[pref] = segs
        return out

    leg_segs = group_segs([f"Leg_{lg}" for lg in leg_groups], ("1", "2", "3"))
    wing_segs = group_segs(wing_groups, ("1", "2", "3"))
    fin_segs = group_segs(fin_groups, ("1", "2"))
    tent_segs = group_segs(tent_groups, ("1", "2", "3"))

    sigma_core = max(0.18, 0.08 * L)
    sigma_limb = max(0.13, 0.055 * L)
    sigma_wing = max(0.24, 0.08 * W)

    # Side and base X thresholds so wings/legs never bleed across midline or onto spine
    wing_root_min_x = 0.24 if rig_type != "biped_winged6" else 0.26
    tail_start_y = seg_map[tail_bones[0]][0].y if tail_bones else y1 + 1.0
    neck_start_y = seg_map["Neck_1"][0].y
    torso_z_ref = 0.5 * (seg_map["Spine_Mid"][0].z + seg_map["Chest"][0].z)

    def eval_pt(p: Vector) -> Dict[str, float]:
        side = "L" if p.x >= 0.0 else "R"
        ax = abs(p.x)

        # 1. Core / tail axial weight
        axial_segs = list(core_chain)
        if tail_segs and p.y > tail_start_y - 0.30:
            axial_segs.extend(tail_segs)
        w_axial = _soft_capsule_weights(p, axial_segs, sigma=sigma_core)
        d_axial = min(MAC.point_to_segment_dist(p, a, b)[0] for _, a, b in axial_segs)

        # 2. Candidate wing blend (same side only, elevated / outward from torso)
        w_wing = None
        wing_blend = 0.0
        if wing_segs and ax > wing_root_min_x - 0.06:
            cands = []
            for pref, segs in wing_segs.items():
                if not pref.endswith(f"_{side}"):
                    continue
                d_w = min(MAC.point_to_segment_dist(p, a, b)[0] for _, a, b in segs)
                cands.append((d_w, pref, segs))
            if cands:
                d_w, _, best_wsegs = min(cands, key=lambda t: t[0])
                w_min_z = min(min(a.z, b.z) for _, a, b in best_wsegs) - 0.55
                # Protect lower legs and central chest from wing pull
                elev_gate = MAC.smoothstep(w_min_z, w_min_z + 0.38, p.z)
                out_gate = MAC.smoothstep(wing_root_min_x, wing_root_min_x + 0.30, ax)
                if rig_type == "biped_winged6":
                    out_gate = max(out_gate, MAC.smoothstep(0.28, 0.52, ax))
                    elev_gate = MAC.smoothstep(0.24 * H, 0.34 * H, p.z)
                prox_gate = MAC.smoothstep(d_axial + 0.25, d_axial - 0.25, d_w)
                wing_blend = elev_gate * max(out_gate, prox_gate * MAC.smoothstep(0.20, 0.42, ax))
                if wing_blend > 1e-4:
                    w_wing = _soft_capsule_weights(p, best_wsegs, sigma=sigma_wing)

        # 3. Candidate leg blend (same side only, below/flanking torso)
        w_leg = None
        leg_blend = 0.0
        if leg_segs and wing_blend < 0.85:
            cands = []
            for pref, segs in leg_segs.items():
                if not pref.endswith(f"{side}"):
                    continue
                d_l = min(MAC.point_to_segment_dist(p, a, b)[0] for _, a, b in segs)
                cands.append((d_l, pref, segs))
            if cands:
                d_l, _, best_lsegs = min(cands, key=lambda t: t[0])
                hip_z = best_lsegs[0][1].z
                low_gate = MAC.smoothstep(hip_z + 0.22, hip_z - 0.28, p.z)
                side_gate = MAC.smoothstep(0.04, 0.20, ax)
                prox_gate = MAC.smoothstep(d_axial + 0.14, d_axial - 0.18, d_l)
                # Always bind feet/shanks cleanly to the closest leg
                leg_blend = max(low_gate * max(prox_gate, side_gate * MAC.smoothstep(0.55, 0.15, p.z)), MAC.smoothstep(0.42, 0.18, p.z))
                # Don't steal tail tip (including low sweeping feathers on bipedal mounts) behind rear leg
                if tail_segs and p.y > seg_map[tail_bones[0]][0].y + 0.30:
                    leg_blend *= MAC.smoothstep(seg_map[tail_bones[0]][0].y + 0.65, seg_map[tail_bones[0]][0].y + 0.25, p.y)
                leg_blend *= (1.0 - wing_blend)
                if leg_blend > 1e-4:
                    w_leg = _soft_capsule_weights(p, best_lsegs, sigma=sigma_limb)

        # 4. Candidate pectoral / mantle fin blend (serpent & kraken)
        w_fin = None
        fin_blend = 0.0
        if fin_segs and ax > 0.18:
            cands = []
            for pref, segs in fin_segs.items():
                if not pref.endswith(f"_{side}"):
                    continue
                d_f = min(MAC.point_to_segment_dist(p, a, b)[0] for _, a, b in segs)
                cands.append((d_f, pref, segs))
            if cands:
                d_f, _, best_fsegs = min(cands, key=lambda t: t[0])
                out_gate = MAC.smoothstep(0.24, 0.48, ax)
                prox_gate = MAC.smoothstep(d_axial + 0.15, d_axial - 0.15, d_f)
                fin_blend = max(out_gate * prox_gate, MAC.smoothstep(0.38, 0.62, ax)) * (1.0 - leg_blend)
                if fin_blend > 1e-4:
                    w_fin = _soft_capsule_weights(p, best_fsegs, sigma=sigma_limb)

        # 5. Candidate tentacle blend (kraken_glider)
        w_tent = None
        tent_blend = 0.0
        if tent_segs:
            cands = []
            for pref, segs in tent_segs.items():
                if not pref.endswith(f"{side}"):
                    continue
                d_t = min(MAC.point_to_segment_dist(p, a, b)[0] for _, a, b in segs)
                cands.append((d_t, pref, segs))
            if cands:
                d_t, pref, best_tsegs = min(cands, key=lambda t: t[0])
                if "FL" in pref or "FR" in pref:
                    region = MAC.smoothstep(neck_start_y + 0.15, neck_start_y - 0.25, p.y) * MAC.smoothstep(torso_z_ref + 0.05, torso_z_ref - 0.35, p.z)
                else:
                    region = MAC.smoothstep(0.10, 0.55, p.y) * MAC.smoothstep(0.22, 0.48, ax)
                prox_gate = MAC.smoothstep(d_axial + 0.18, d_axial - 0.12, d_t)
                tent_blend = region * max(prox_gate, MAC.smoothstep(0.32, 0.58, ax)) * (1.0 - fin_blend)
                if tent_blend > 1e-4:
                    w_tent = _soft_capsule_weights(p, best_tsegs, sigma=sigma_limb)

        # Combine cleanly
        rem = max(0.0, 1.0 - wing_blend - leg_blend - fin_blend - tent_blend)
        out: Dict[str, float] = {}
        for bn, bw in w_axial.items():
            if rem > 1e-5:
                out[bn] = out.get(bn, 0.0) + bw * rem
        for weight_map, factor in ((w_wing, wing_blend), (w_leg, leg_blend), (w_fin, fin_blend), (w_tent, tent_blend)):
            if weight_map and factor > 1e-5:
                for bn, bw in weight_map.items():
                    out[bn] = out.get(bn, 0.0) + bw * factor
        return out

    verts = obj.data.vertices
    weights: List[Dict[str, float]] = [{} for _ in range(len(verts))]
    for i, v in enumerate(verts):
        if i in halo_verts:
            weights[i] = {"HaloRing": 1.0}
        else:
            weights[i] = eval_pt(v.co)

    # Pin detached small armor shards & bear shoulder floating rings rigidly so they never tear
    for isl in rigid_islands:
        c = sum((verts[i].co for i in isl), Vector((0.0, 0.0, 0.0))) / float(len(isl))
        cw = eval_pt(c)
        # Keep only dominant bone for shoulder floating halo rings so they never stretch
        if len(isl) >= 80 and cw:
            dom = max(cw.items(), key=lambda kv: kv[1])[0]
            cw = {dom: 1.0}
        for i in isl:
            if i not in halo_verts:
                weights[i] = dict(cw)

    return weights


# =============================================================================
# WORLD-AXIS POSE HELPERS & LOOPABLE LEGACY CLIPS (IDLE / RUN / FLY)
# =============================================================================

def _world_axis_q(arm_obj, bone_name: str, world_axis: Tuple[float, float, float], deg: float) -> Quaternion:
    bone = arm_obj.data.bones.get(bone_name)
    if bone is None or abs(deg) < 1e-6:
        return Quaternion((1.0, 0.0, 0.0, 0.0))
    r_rest = bone.matrix_local.to_3x3().normalized()
    local_axis = r_rest.transposed() @ Vector(world_axis).normalized()
    return Quaternion(local_axis, math.radians(deg))


def _compose_q(arm_obj, bone_name: str, rx: float = 0.0, ry: float = 0.0, rz: float = 0.0) -> Quaternion:
    """Compose gentle world-space X (pitch), Y (flap/roll), Z (yaw) rotations in bone rest space."""
    q = Quaternion((1.0, 0.0, 0.0, 0.0))
    if abs(rz) > 1e-6:
        q = q @ _world_axis_q(arm_obj, bone_name, (0.0, 0.0, 1.0), rz)
    if abs(ry) > 1e-6:
        q = q @ _world_axis_q(arm_obj, bone_name, (0.0, 1.0, 0.0), ry)
    if abs(rx) > 1e-6:
        q = q @ _world_axis_q(arm_obj, bone_name, (1.0, 0.0, 0.0), rx)
    return q.normalized()


def _world_loc_to_bone_local(arm_obj, bone_name: str, world_delta: Tuple[float, float, float]) -> Tuple[float, float, float]:
    """Transform a world-space translation delta into the bone's rest-local pose location."""
    bone = arm_obj.data.bones.get(bone_name)
    if bone is None:
        return (0.0, 0.0, 0.0)
    r_rest = bone.matrix_local.to_3x3().normalized()
    local_v = r_rest.transposed() @ Vector(world_delta)
    return (float(local_v.x), float(local_v.y), float(local_v.z))


def _side_sign(name: str) -> float:
    return 1.0 if ("_L" in name or name.endswith("L")) else -1.0


def _leg_phase(leg_key: str) -> float:
    """Alternating diagonal/tetrapod phase in [0, 1)."""
    mapping = {
        "FL": 0.00, "BR": 0.00,
        "FR": 0.50, "BL": 0.50,
        "ML": 0.50, "MR": 0.00,
        "MFL": 0.50, "MFR": 0.00,
        "MBL": 0.00, "MBR": 0.50,
    }
    return mapping.get(leg_key, 0.0)


def bake_all_clips(arm_obj, plan: dict, rig_type: str) -> None:
    leg_groups = plan["leg_groups"]
    wing_groups = plan["wing_groups"]
    fin_groups = plan["fin_groups"]
    tent_groups = plan["tent_groups"]
    tail_bones = plan["tail_bones"]
    has_halo = "HaloRing" in plan["bone_names"]
    is_serpent = rig_type == "serpent_fins"
    is_kraken = rig_type == "kraken_glider"
    is_biped = rig_type == "biped_winged6"
    is_hex = rig_type in ("hexapod", "hexapod_wide")

    def eval_idle(t: float):
        a = t * 2.0 * math.pi
        p = {}
        # Gentle breathing bob + subtle head alertness
        bob = 0.028 * math.sin(a)
        p["Spine_Rear"] = (_world_loc_to_bone_local(arm_obj, "Spine_Rear", (0.0, 0.0, bob)), _compose_q(arm_obj, "Spine_Rear", rx=1.4 * math.sin(a)))
        p["Spine_Mid"] = (None, _compose_q(arm_obj, "Spine_Mid", rx=1.6 * math.sin(a - 0.3)))
        p["Chest"] = (None, _compose_q(arm_obj, "Chest", rx=1.8 * math.sin(a - 0.6)))
        p["Neck_1"] = (None, _compose_q(arm_obj, "Neck_1", rx=2.2 * math.sin(a - 0.8), rz=1.5 * math.sin(a)))
        p["Neck_2"] = (None, _compose_q(arm_obj, "Neck_2", rx=-1.5 * math.sin(a - 1.0)))
        p["Head"] = (None, _compose_q(arm_obj, "Head", rx=2.4 * math.sin(a - 1.2), rz=2.0 * math.cos(a)))

        for i, tb in enumerate(tail_bones):
            amp = 2.8 + 1.4 * i
            p[tb] = (None, _compose_q(arm_obj, tb, rx=1.2 * math.sin(a - 0.5 * i), rz=amp * math.sin(a - 0.7 * i)))

        for wi, wg in enumerate(wing_groups):
            s = _side_sign(wg)
            tier = 0 if ("Wing2" not in wg and "Wing3" not in wg) else (1 if "Wing2" in wg else 2)
            flap = (5.0 - 0.8 * tier) * math.sin(a - 0.35 * tier)
            p[f"{wg}_1"] = (None, _compose_q(arm_obj, f"{wg}_1", ry=-s * flap))
            p[f"{wg}_2"] = (None, _compose_q(arm_obj, f"{wg}_2", ry=-s * flap * 0.65))
            p[f"{wg}_3"] = (None, _compose_q(arm_obj, f"{wg}_3", ry=-s * flap * 0.45))

        for fg in fin_groups:
            s = _side_sign(fg)
            fl = 6.0 * math.sin(a - 0.3)
            p[f"{fg}_1"] = (None, _compose_q(arm_obj, f"{fg}_1", ry=-s * fl))
            p[f"{fg}_2"] = (None, _compose_q(arm_obj, f"{fg}_2", ry=-s * fl * 0.6))

        for ti, tg in enumerate(tent_groups):
            s = _side_sign(tg)
            sw = 5.5 * math.sin(a - 0.6 * ti)
            p[f"{tg}_1"] = (None, _compose_q(arm_obj, f"{tg}_1", rx=sw * 0.6, rz=s * sw * 0.5))
            if f"{tg}_2" in plan["bone_names"]:
                p[f"{tg}_2"] = (None, _compose_q(arm_obj, f"{tg}_2", rx=sw * 0.8, rz=s * sw * 0.7))
            if f"{tg}_3" in plan["bone_names"]:
                p[f"{tg}_3"] = (None, _compose_q(arm_obj, f"{tg}_3", rx=sw, rz=s * sw * 0.8))

        if has_halo:
            p["HaloRing"] = (_world_loc_to_bone_local(arm_obj, "HaloRing", (0.0, 0.0, 0.045 * math.sin(a))), _compose_q(arm_obj, "HaloRing", ry=8.0 * math.sin(a), rz=12.0 * math.cos(a)))
        return p

    def eval_run(t: float):
        a = t * 2.0 * math.pi
        p = {}
        if is_serpent or is_kraken:
            # Sinuous horizontal swimming/gliding undulation
            bob = 0.045 * math.sin(a)
            p["Spine_Rear"] = (_world_loc_to_bone_local(arm_obj, "Spine_Rear", (0.0, 0.0, bob)), _compose_q(arm_obj, "Spine_Rear", rz=6.5 * math.sin(a), rx=2.5 * math.cos(a)))
            p["Spine_Mid"] = (None, _compose_q(arm_obj, "Spine_Mid", rz=-7.5 * math.sin(a - 0.7)))
            p["Chest"] = (None, _compose_q(arm_obj, "Chest", rz=6.0 * math.sin(a - 1.3), rx=3.0 * math.sin(a)))
            p["Neck_1"] = (None, _compose_q(arm_obj, "Neck_1", rz=-4.5 * math.sin(a - 1.8)))
            p["Neck_2"] = (None, _compose_q(arm_obj, "Neck_2", rz=3.0 * math.sin(a - 2.2)))
            p["Head"] = (None, _compose_q(arm_obj, "Head", rx=-3.0 * math.sin(a)))
            for i, tb in enumerate(tail_bones):
                amp = 9.0 + 2.5 * i
                p[tb] = (None, _compose_q(arm_obj, tb, rz=amp * math.sin(a - 0.75 * (i + 1))))
            for fg in fin_groups:
                s = _side_sign(fg)
                fl = 14.0 * math.sin(a - 0.25)
                p[f"{fg}_1"] = (None, _compose_q(arm_obj, f"{fg}_1", ry=-s * fl, rx=5.0 * math.cos(a)))
                p[f"{fg}_2"] = (None, _compose_q(arm_obj, f"{fg}_2", ry=-s * fl * 0.7))
            for ti, tg in enumerate(tent_groups):
                s = _side_sign(tg)
                sw = 10.0 * math.sin(a - 0.65 * ti)
                p[f"{tg}_1"] = (None, _compose_q(arm_obj, f"{tg}_1", rx=sw * 0.6, rz=s * sw * 0.6))
                if f"{tg}_2" in plan["bone_names"]:
                    p[f"{tg}_2"] = (None, _compose_q(arm_obj, f"{tg}_2", rx=sw * 0.9, rz=s * sw * 0.8))
                if f"{tg}_3" in plan["bone_names"]:
                    p[f"{tg}_3"] = (None, _compose_q(arm_obj, f"{tg}_3", rx=sw * 1.1, rz=s * sw))
            return p

        # Ground stride for quadrupeds / hexapods / bipeds (clamped to avoid mesh stretch)
        bob = 0.055 * abs(math.sin(a)) if not is_hex else 0.025 * abs(math.sin(a))
        pitch_body = 3.5 * math.sin(2.0 * a) if not is_hex else 1.5 * math.sin(2.0 * a)
        p["Spine_Rear"] = (_world_loc_to_bone_local(arm_obj, "Spine_Rear", (0.0, 0.0, bob)), _compose_q(arm_obj, "Spine_Rear", rx=pitch_body))
        p["Spine_Mid"] = (None, _compose_q(arm_obj, "Spine_Mid", rx=-pitch_body * 0.7))
        p["Chest"] = (None, _compose_q(arm_obj, "Chest", rx=-pitch_body * 0.5))
        p["Neck_1"] = (None, _compose_q(arm_obj, "Neck_1", rx=4.5 * math.sin(a)))
        p["Neck_2"] = (None, _compose_q(arm_obj, "Neck_2", rx=-3.0 * math.sin(a)))
        p["Head"] = (None, _compose_q(arm_obj, "Head", rx=3.5 * math.cos(a)))

        stride_amp = 15.0 if is_hex else (16.0 if is_biped else 17.5)
        knee_amp = 12.0 if is_hex else 14.0
        for lg in leg_groups:
            ph = (t + _leg_phase(lg)) * 2.0 * math.pi
            swing = math.sin(ph)
            lift = max(0.0, math.cos(ph))
            p[f"Leg_{lg}_1"] = (None, _compose_q(arm_obj, f"Leg_{lg}_1", rx=stride_amp * swing))
            p[f"Leg_{lg}_2"] = (None, _compose_q(arm_obj, f"Leg_{lg}_2", rx=-knee_amp * lift))
            p[f"Leg_{lg}_3"] = (None, _compose_q(arm_obj, f"Leg_{lg}_3", rx=8.0 * lift))

        for i, tb in enumerate(tail_bones):
            amp = 5.0 + 1.8 * i
            p[tb] = (None, _compose_q(arm_obj, tb, rz=amp * math.sin(a - 0.65 * i), rx=2.5 * math.cos(a - 0.5 * i)))

        for wg in wing_groups:
            s = _side_sign(wg)
            tier = 0 if ("Wing2" not in wg and "Wing3" not in wg) else (1 if "Wing2" in wg else 2)
            flap = (10.0 - 1.5 * tier) * math.sin(a - 0.3 * tier)
            p[f"{wg}_1"] = (None, _compose_q(arm_obj, f"{wg}_1", ry=-s * flap))
            p[f"{wg}_2"] = (None, _compose_q(arm_obj, f"{wg}_2", ry=-s * flap * 0.5))
            p[f"{wg}_3"] = (None, _compose_q(arm_obj, f"{wg}_3", ry=-s * flap * 0.35))

        if has_halo:
            p["HaloRing"] = (_world_loc_to_bone_local(arm_obj, "HaloRing", (0.0, 0.0, 0.06 * math.sin(a))), _compose_q(arm_obj, "HaloRing", ry=14.0 * math.sin(a), rz=22.0 * math.sin(a * 1.0)))
        return p

    def eval_fly(t: float):
        a = t * 2.0 * math.pi
        p = {}
        hover = 0.08 * math.sin(a)
        p["Spine_Rear"] = (_world_loc_to_bone_local(arm_obj, "Spine_Rear", (0.0, 0.0, hover)), _compose_q(arm_obj, "Spine_Rear", rx=-4.0 + 3.0 * math.sin(a)))
        p["Spine_Mid"] = (None, _compose_q(arm_obj, "Spine_Mid", rx=2.5 * math.sin(a - 0.4)))
        p["Chest"] = (None, _compose_q(arm_obj, "Chest", rx=3.5 * math.sin(a - 0.7)))
        p["Neck_1"] = (None, _compose_q(arm_obj, "Neck_1", rx=4.0 * math.sin(a - 0.9)))
        p["Neck_2"] = (None, _compose_q(arm_obj, "Neck_2", rx=-2.5 * math.sin(a - 1.1)))
        p["Head"] = (None, _compose_q(arm_obj, "Head", rx=3.0 * math.cos(a)))

        for i, tb in enumerate(tail_bones):
            amp = (7.5 if (is_serpent or is_kraken) else 5.5) + 1.8 * i
            p[tb] = (None, _compose_q(arm_obj, tb, rx=amp * 0.65 * math.sin(a - 0.65 * i), rz=amp * math.cos(a - 0.65 * i)))

        # Majestic wing beats with secondary lag along span
        for wg in wing_groups:
            s = _side_sign(wg)
            tier = 0 if ("Wing2" not in wg and "Wing3" not in wg) else (1 if "Wing2" in wg else 2)
            ph = a - 0.45 * tier
            flap1 = (24.0 - 3.0 * tier) * math.sin(ph)
            flap2 = (14.0 - 2.0 * tier) * math.sin(ph - 0.55)
            flap3 = (10.0 - 1.5 * tier) * math.sin(ph - 1.00)
            p[f"{wg}_1"] = (None, _compose_q(arm_obj, f"{wg}_1", ry=-s * flap1))
            p[f"{wg}_2"] = (None, _compose_q(arm_obj, f"{wg}_2", ry=-s * flap2))
            p[f"{wg}_3"] = (None, _compose_q(arm_obj, f"{wg}_3", ry=-s * flap3))

        # Streamlined tucked legs in flight
        tuck = 18.0 if not is_hex else 14.0
        for lg in leg_groups:
            ph = (t + _leg_phase(lg) * 0.25) * 2.0 * math.pi
            p[f"Leg_{lg}_1"] = (None, _compose_q(arm_obj, f"Leg_{lg}_1", rx=-tuck + 3.5 * math.sin(ph)))
            p[f"Leg_{lg}_2"] = (None, _compose_q(arm_obj, f"Leg_{lg}_2", rx=-10.0))
            p[f"Leg_{lg}_3"] = (None, _compose_q(arm_obj, f"Leg_{lg}_3", rx=6.0))

        for fg in fin_groups:
            s = _side_sign(fg)
            fl = 20.0 * math.sin(a - 0.2)
            p[f"{fg}_1"] = (None, _compose_q(arm_obj, f"{fg}_1", ry=-s * fl))
            p[f"{fg}_2"] = (None, _compose_q(arm_obj, f"{fg}_2", ry=-s * fl * 0.7))

        for ti, tg in enumerate(tent_groups):
            s = _side_sign(tg)
            sw = 12.0 * math.sin(a - 0.6 * ti)
            p[f"{tg}_1"] = (None, _compose_q(arm_obj, f"{tg}_1", rx=-10.0 + sw * 0.5, rz=s * sw * 0.6))
            if f"{tg}_2" in plan["bone_names"]:
                p[f"{tg}_2"] = (None, _compose_q(arm_obj, f"{tg}_2", rx=sw * 0.8, rz=s * sw * 0.8))
            if f"{tg}_3" in plan["bone_names"]:
                p[f"{tg}_3"] = (None, _compose_q(arm_obj, f"{tg}_3", rx=sw, rz=s * sw))

        if has_halo:
            p["HaloRing"] = (_world_loc_to_bone_local(arm_obj, "HaloRing", (0.0, 0.0, 0.08 * math.sin(a))), _compose_q(arm_obj, "HaloRing", ry=18.0 * math.sin(a), rz=28.0 * math.cos(a)))
        return p

    MAC.bake_action(arm_obj, "Idle", 1, 61, eval_idle)
    MAC.bake_action(arm_obj, "Run", 1, 31, eval_run)
    MAC.bake_action(arm_obj, "Fly", 1, 41, eval_fly)


# =============================================================================
# SEAT MEASUREMENT JSON (UNITY Y-UP, +Z FORWARD)
# =============================================================================

def measure_seat_json(
    pts: np.ndarray,
    spec: dict,
    plan: dict,
    stats: dict,
    em_source: str,
    out_json: Path,
) -> dict:
    x0, x1, y0, y1, z0, z1, W, L, H = plan["bounds"]
    halo_verts = plan["halo_verts"]
    if halo_verts:
        keep = np.ones(len(pts), dtype=bool)
        keep[list(halo_verts)] = False
        body_pts = pts[keep]
    else:
        body_pts = pts

    # Dorsal saddle sampling in Blender coordinates (-Y = Unity +Z forward, +Z = Unity +Y up)
    y_lo = -0.28 * L
    y_hi = 0.28 * L
    if spec["rig"] == "biped_winged6":
        y_lo, y_hi = -0.26 * L, 0.14 * L
    elif spec["rig"] == "serpent_fins":
        y_lo, y_hi = -0.28 * L, 0.12 * L
    elif spec["rig"] == "kraken_glider":
        y_lo, y_hi = -0.26 * L, 0.16 * L

    dorsal_mask = (
        (body_pts[:, 1] >= y_lo)
        & (body_pts[:, 1] <= y_hi)
        & (np.abs(body_pts[:, 0]) <= 0.14 * W)
    )
    dorsal = body_pts[dorsal_mask]
    if len(dorsal) < 20:
        dorsal = body_pts[np.abs(body_pts[:, 0]) <= 0.20 * W]

    # Exclude tall crests/wing arches above the central saddle using 55..82 percentile band
    z_p55 = float(np.percentile(dorsal[:, 2], 55))
    z_p82 = float(np.percentile(dorsal[:, 2], 82))
    saddle_band = dorsal[(dorsal[:, 2] >= z_p55) & (dorsal[:, 2] <= max(z_p55 + 0.08, z_p82))]
    if len(saddle_band) < 10:
        saddle_band = dorsal

    seat_blender_z = float(np.median(saddle_band[:, 2]))
    seat_blender_y = float(np.median(saddle_band[:, 1]))

    # Clamp seat height conservatively for tall vertical quadrupeds/wings
    seat_local_y = round(max(0.45, min(H * 0.92, seat_blender_z)), 3)
    seat_local_z = round(-seat_blender_y, 3)

    # Flank half-width just below saddle (excluding outstretched wings/fins)
    flank_mask = (
        (np.abs(body_pts[:, 1] - seat_blender_y) <= 0.28)
        & (body_pts[:, 2] >= seat_blender_z - 0.35)
        & (body_pts[:, 2] <= seat_blender_z + 0.02)
        & (np.abs(body_pts[:, 0]) <= 0.58)
    )
    flank = body_pts[flank_mask]
    if len(flank) >= 12:
        max_flank_half_width = round(float(np.percentile(np.abs(flank[:, 0]), 90)), 3)
    else:
        max_flank_half_width = round(min(0.42, max(0.22, W * 0.14)), 3)

    payload = {
        "mount_id": spec["id"],
        "zip_stem": spec["zip"],
        "rig": spec["rig"],
        "seat_local_x": 0.0,
        "seat_local_y": seat_local_y,
        "seat_local_z": seat_local_z,
        "max_flank_half_width_m": max_flank_half_width,
        "width_m": round(W, 3),
        "height_m": round(H, 3),
        "length_m": round(L, 3),
        "saddle_anchor_bone": "Spine_Mid",
        "bones": int(stats["bones"]),
        "verts": int(stats["verts"]),
        "max_stretch": float(stats["max_stretch"]),
        "em_source": em_source,
    }
    out_json.parent.mkdir(parents=True, exist_ok=True)
    tmp = out_json.with_suffix(".json.tmp")
    tmp.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8", newline="\n")
    os.replace(tmp, out_json)
    return payload


# =============================================================================
# CYCLES PBR PREVIEW, 256x256 UI ICON & LABELED QA TILE
# =============================================================================

def _bind_cycles_pbr_mat(mat, al_p: Path, nm_p: Path, mt_p: Path, em_p: Path) -> None:
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    tc = nt.nodes.new("ShaderNodeTexCoord")

    def add_tex(path: Path, colorspace: str):
        img = bpy.data.images.load(str(path), check_existing=True)
        img.colorspace_settings.name = colorspace
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = img
        nt.links.new(tc.outputs["UV"], node.inputs["Vector"])
        return node

    if al_p.exists():
        ta = add_tex(al_p, "sRGB")
        nt.links.new(ta.outputs["Color"], bsdf.inputs["Base Color"])
    if mt_p.exists():
        tm = add_tex(mt_p, "Non-Color")
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(tm.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1.0
        nt.links.new(tm.outputs["Alpha"], inv.inputs[1])
        nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])
    if nm_p.exists():
        tn = add_tex(nm_p, "Non-Color")
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 1.0
        nt.links.new(tn.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    if em_p.exists() and "Emission Color" in bsdf.inputs:
        te = add_tex(em_p, "sRGB")
        nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.35


def _render_ui_icon_and_final_qa(
    obj,
    arm_obj,
    spec: dict,
    stats: dict,
    em_source: str,
    al_p: Path,
    nm_p: Path,
    mt_p: Path,
    em_p: Path,
    icon_path: Path,
    qa_tile_path: Path,
    icon_size: int = 256,
    samples: int = 14,
) -> None:
    Image, ImageDraw, _ = _ensure_pil()
    mid = spec["id"]
    accent_rgb = spec["accent"]

    # Render in calm Idle frame 1
    if "Idle" in bpy.data.actions:
        arm_obj.animation_data.action = bpy.data.actions["Idle"]
    scene = bpy.context.scene
    scene.frame_set(1)
    bpy.context.view_layer.update()

    _bind_cycles_pbr_mat(obj.data.materials[0], al_p, nm_p, mt_p, em_p)

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.25

    world = bpy.data.worlds.new("MountIconWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.045, 0.055, 1.0)
        bg.inputs["Strength"].default_value = 0.9

    def add_sun(nm: str, rot: Tuple[float, float, float], energy: float, color: Tuple[float, float, float]):
        ld = bpy.data.lights.new(nm, type="SUN")
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(nm, ld)
        bpy.context.collection.objects.link(lo)
        lo.rotation_euler = tuple(math.radians(a) for a in rot)
        return lo

    rim_col = (
        max(0.25, min(1.0, accent_rgb[0] * 0.75 + 0.25)),
        max(0.25, min(1.0, accent_rgb[1] * 0.75 + 0.25)),
        max(0.25, min(1.0, accent_rgb[2] * 0.75 + 0.25)),
    )
    helpers = [
        add_sun("Key", (48, 0, 32), 3.4, (1.0, 0.97, 0.92)),
        add_sun("Fill", (65, 0, -135), 1.6, (0.85, 0.90, 1.0)),
        add_sun("Rim", (40, 0, 152), 2.8, rim_col),
    ]

    cam_d = bpy.data.cameras.new("IconCam")
    cam_d.lens = 50
    cam = bpy.data.objects.new("IconCam", cam_d)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    helpers.append(cam)

    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs, ys, zs = [p.x for p in pts], [p.y for p in pts], [p.z for p in pts]
    center = Vector(((min(xs) + max(xs)) * 0.5, (min(ys) + max(ys)) * 0.5, (min(zs) + max(zs)) * 0.5))
    radius = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)) * 0.56
    dist = radius * 2.75

    # Front-right hero 3/4 view (Blender -Y = Unity +Z forward)
    cam.location = center + Vector((-0.72 * dist, -0.74 * dist, 0.34 * dist))
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()

    scene.render.resolution_x = icon_size
    scene.render.resolution_y = icon_size
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    icon_path.parent.mkdir(parents=True, exist_ok=True)
    scene.render.filepath = str(icon_path)
    bpy.ops.render.render(write_still=True)

    # Composite obsidian labeled QA tile
    fg = Image.open(icon_path).convert("RGBA")
    bg_im = Image.new("RGBA", (icon_size, icon_size + 42), (10, 11, 14, 255))
    bg_im.alpha_composite(fg, (0, 42))
    dr = ImageDraw.Draw(bg_im)
    dr.text((8, 6), mid, fill=(255, 224, 150, 255))
    dr.text(
        (8, 22),
        f"b={stats['bones']} st={stats['max_stretch']:.2f} em={em_source}",
        fill=(180, 220, 255, 255),
    )
    qa_tile_path.parent.mkdir(parents=True, exist_ok=True)
    bg_im.convert("RGB").save(qa_tile_path, optimize=True)

    for h in helpers:
        bpy.data.objects.remove(h, do_unlink=True)


# =============================================================================
# PER-MOUNT PIPELINE ENTRYPOINT
# =============================================================================

def process_mount(
    spec: dict,
    stage_root: Path,
    qa_dir: Path,
    samples: int = 14,
    skip_validate: bool = False,
) -> dict:
    mid = spec["id"]
    stem = spec["zip"]
    mat_name = f"Mat_{mid}"
    sdir = stage_root / stem
    staged_fbx = sdir / "staged.fbx"
    if not staged_fbx.is_file():
        raise FileNotFoundError(f"Missing staged FBX: {staged_fbx}")

    ensure_folder_meta(OUT_MODELS)
    ensure_folder_meta(OUT_MATERIALS)
    ensure_folder_meta(OUT_TEXTURES)
    ensure_folder_meta(OUT_UI_ICONS)
    qa_dir.mkdir(parents=True, exist_ok=True)

    # 1. Load clean mesh, scale to exact riding extent, center X/Y=0, seat minZ=0
    obj = MAC.load_clean_mesh(str(staged_fbx), mat_name)
    obj.name = mid
    obj.data.name = f"{mid}_Mesh"

    (x0, x1), (y0, y1), (z0, z1) = MAC.detect_mesh_bounds(obj)
    cx = 0.5 * (x0 + x1)
    cy = 0.5 * (y0 + y1)
    span = max(x1 - x0, y1 - y0, z1 - z0, 1e-5)
    sc = float(spec["extent"]) / span
    obj.location = Vector((-cx * sc, -cy * sc, -z0 * sc))
    obj.scale = Vector((sc, sc, sc))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    obj.data.update()

    # 2. Copy base PBR textures + prepare/generate emissive texture
    dst_al = OUT_TEXTURES / f"{mid}_albedo.png"
    dst_nm = OUT_TEXTURES / f"{mid}_normal.png"
    dst_mt = OUT_TEXTURES / f"{mid}_metallic.png"
    dst_em = OUT_TEXTURES / f"{mid}_emissive.png"
    for src_name, dst_p in (("albedo.png", dst_al), ("normal.png", dst_nm), ("metallic.png", dst_mt)):
        src_p = sdir / src_name
        if not src_p.is_file():
            raise FileNotFoundError(f"Missing staged texture: {src_p}")
        shutil.copy2(src_p, dst_p)

    em_source, em_peak, em_mean = prepare_emissive_texture(obj, spec, sdir, dst_em)

    al_g = write_tex_meta(dst_al, "albedo", max_size=1024)
    nm_g = write_tex_meta(dst_nm, "normal", max_size=1024)
    mt_g = write_tex_meta(dst_mt, "metallic", max_size=1024)
    em_g = write_tex_meta(dst_em, "emissive", max_size=1024)

    # 3. Write double-sided (_Cull: 0) URP/Lit material + .mat.meta
    mat_path = OUT_MATERIALS / f"{mat_name}.mat"
    mat_g = write_urp_mat(mat_path, mat_name, al_g, nm_g, mt_g, em_g, em_color=spec["em_color"])

    # 4. Build anatomical rig, compute smooth weights, bake Idle/Run/Fly Legacy clips
    pts = _pts_np(obj)
    plan = build_rig_plan(obj, spec, pts)
    arm_obj = MAC.build_armature("Armature", plan["bone_specs"])
    weights = compute_anatomical_weights(obj, plan, spec["rig"])
    MAC.normalize_and_apply_weights(obj, arm_obj, plan["bone_names"], weights, "Spine_Mid")
    bake_all_clips(arm_obj, plan, spec["rig"])

    if skip_validate:
        stats = {"verts": len(obj.data.vertices), "bones": len(arm_obj.data.bones), "max_stretch": 1.0, "max_stretch_info": "skipped"}
    else:
        stats = MAC.validate_exported_rig(obj, arm_obj)

    # 5. Export rigged FBX + exact Legacy .fbx.meta
    out_fbx = OUT_MODELS / f"{mid}.fbx"
    MAC.export_mount_fbx(obj, arm_obj, str(out_fbx))
    write_fbx_meta_legacy(out_fbx, mid, mat_name, mat_g)

    # 6. Measure and write Unity-space seat JSON
    seat_json = stage_root / f"{mid}_seat.json"
    seat = measure_seat_json(pts, spec, plan, stats, em_source, seat_json)

    # 7. Render 256x256 transparent UI icon + Sprite .meta + labeled QA tile
    icon_path = OUT_UI_ICONS / f"{mid}.png"
    qa_tile_path = qa_dir / f"final_{mid}.png"
    _render_ui_icon_and_final_qa(
        obj, arm_obj, spec, stats, em_source,
        dst_al, dst_nm, dst_mt, dst_em,
        icon_path, qa_tile_path,
        icon_size=256, samples=samples,
    )
    write_sprite_meta(icon_path, max_size=256)

    print(
        f"[OK] {mid} (zip={stem}, rig={spec['rig']}) | bones={stats['bones']} verts={stats['verts']} "
        f"max_stretch={stats['max_stretch']:.2f} ({stats['max_stretch_info']}) | "
        f"em={em_source}(max={em_peak},mean={em_mean:.1f}) | "
        f"size=({seat['width_m']},{seat['height_m']},{seat['length_m']})m "
        f"seat=({seat['seat_local_y']},{seat['seat_local_z']}) flank={seat['max_flank_half_width_m']} | "
        f"fbx={out_fbx.stat().st_size // 1024}KB",
        flush=True,
    )
    return seat


def parse_args(argv: List[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Build 10 new AAA rigged mounts (18..27) headlessly.")
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--only", choices=list(SPEC_BY_ID.keys()), help="Build a single mount by ID.")
    group.add_argument("--all", action="store_true", help="Build all 10 mounts sequentially.")
    parser.add_argument("--stage-dir", type=Path, default=DEFAULT_STAGE_DIR)
    parser.add_argument("--qa-dir", type=Path, default=DEFAULT_QA_DIR)
    parser.add_argument("--samples", type=int, default=14)
    parser.add_argument("--skip-validate", action="store_true")
    return parser.parse_args(argv)


def main() -> int:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    args = parse_args(argv)
    targets = [SPEC_BY_ID[args.only]] if args.only else list(MOUNT_SPECS)
    for spec in targets:
        process_mount(
            spec,
            stage_root=args.stage_dir,
            qa_dir=args.qa_dir,
            samples=args.samples,
            skip_validate=args.skip_validate,
        )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
