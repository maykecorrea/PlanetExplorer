#!/usr/bin/env python3
"""Gera TODOS os assets dos arbustos secos do deserto (Zona A) dentro do projeto Unity (sem Unity, sem arte reaproveitada):
  texturas (atlas de folhas + casca) + metas, malhas (.bytes: 3 variacoes x 3 LODs x madeira/folha), materiais + metas.
Uso: python3 build_desert_shrubs.py <raiz_do_repo>
"""
import os, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import shrub_geometry as G

ROOT = sys.argv[1]
RES = os.path.join(ROOT, "Game/Assets/Resources")
TEX_DIR = os.path.join(RES, "Textures/KharDun/ZoneA/Shrubs")
MESH_DIR = os.path.join(RES, "Meshes/KharDun/ZoneA/Shrubs")
MAT_DIR = os.path.join(RES, "Materials/KharDun/ZoneA")
GUID = dict(shader="754a984672304a56b4888d7e22985d46", leafMat="6b2f8bdf416e49ee998ce30a1d6f49a6", woodMat="15b4ec0df42d4752ae452c562255b924",
            atlas="2808451bda1e4eff9e3470c7e708116a", bark="c9885b81e6a74333a9f22bf9a7b0e348", bytes="baa1557d52f641aba8bfedaf9c9fc170",
            dirTex="6c8d026cb0a647e69ef45e660a12746e", dirMesh="b831e9a809614c448252756e5c4225a4")

os.makedirs(TEX_DIR, exist_ok=True); os.makedirs(MESH_DIR, exist_ok=True)
subprocess.check_call([sys.executable, os.path.join(HERE, "gen_shrub_textures.py"), TEX_DIR])


def w(path, text):
    with open(path, "w", newline="\n") as f:
        f.write(text)


def folder_meta(path, guid):
    w(path + ".meta", f"fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")


def tex_meta(path, guid, srgb=1, alpha_cov=0, alpha_transp=0, aniso=8, max_size=1024):
    w(path + ".meta", f"""fileFormatVersion: 2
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
    mipMapsPreserveCoverage: {alpha_cov}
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
    aniso: {aniso}
    mipBias: 0
    wrapU: {0 if alpha_cov else 0}
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 90
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: {alpha_transp}
  spriteTessellationDetail: -1
  textureType: 0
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
    compressionQuality: 90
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
""")


def mat(path, name, tex_guid, cutoff, flip, tint, wind, trans, aobase, fade0=95, fade1=120):
    w(path, f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {GUID['shader']}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 1
  m_CustomRenderQueue: -1
  stringTagMap: {{}}
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _MainTex:
        m_Texture: {{fileID: 2800000, guid: {tex_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _AOBase: {aobase}
    - _BackNormalFlip: {flip}
    - _Cutoff: {cutoff}
    - _FadeEnd: {fade1}
    - _FadeStart: {fade0}
    - _TintGain: 1.25
    - _Translucency: {trans}
    - _WindScale: 9
    - _WindSpeed: 1.25
    - _WindStrength: {wind}
    - _Wrap: 0.5
    m_Colors:
    - _LodFade: {{r: -100, g: -99, b: 100000, a: 100001}}
    - _BaseColor: {{r: {tint[0]}, g: {tint[1]}, b: {tint[2]}, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
""")


def mat_meta(path, guid):
    w(path + ".meta", f"fileFormatVersion: 2\nguid: {guid}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")


folder_meta(TEX_DIR, GUID["dirTex"]); folder_meta(MESH_DIR, GUID["dirMesh"])
tex_meta(os.path.join(TEX_DIR, "zoneA_shrub_leaf_atlas.png"), GUID["atlas"], srgb=1, alpha_cov=1, alpha_transp=1, aniso=4, max_size=1024)
tex_meta(os.path.join(TEX_DIR, "zoneA_shrub_bark.png"), GUID["bark"], srgb=1, alpha_cov=0, alpha_transp=0, aniso=4, max_size=256)

mat(os.path.join(MAT_DIR, "Mat_ZoneA_Shrub_Leaf.mat"), "Mat_ZoneA_Shrub_Leaf", GUID["atlas"], 0.5, 0, (1, 1, 1), 0.075, 0.55, 0.30)
mat(os.path.join(MAT_DIR, "Mat_ZoneA_Shrub_Wood.mat"), "Mat_ZoneA_Shrub_Wood", GUID["bark"], 0.0, 1, (1, 1, 1), 0.04, 0.0, 0.55)
mat_meta(os.path.join(MAT_DIR, "Mat_ZoneA_Shrub_Leaf.mat"), GUID["leafMat"]); mat_meta(os.path.join(MAT_DIR, "Mat_ZoneA_Shrub_Wood.mat"), GUID["woodMat"])

meshes = []
for v in range(3):
    for l in range(3):
        wood, leaf = G.build_shrub(v, l)
        meshes += [wood, leaf]
n = G.export_bytes(meshes, os.path.join(MESH_DIR, "ZA_Shrubs.bytes"))
w(os.path.join(MESH_DIR, "ZA_Shrubs.bytes.meta"), f"fileFormatVersion: 2\nguid: {GUID['bytes']}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
tris = {m.name: len(m.T) for m in meshes}
print("bytes", n, "meshes", len(meshes)); print(tris)
