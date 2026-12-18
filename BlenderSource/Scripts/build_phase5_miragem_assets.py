#!/usr/bin/env python3
"""
Planet Discover — Phase 5: Miragem de Vidro (Oraculo Silencioso · Cap. V)
Master AAA 3D Asset Builder, Unity .meta Generator & Cycles Studio QA Renderer.

Exclusively owns all 31 exclusive Phase 5 3D assets + 7 PBR texture sets under:
  Game/Assets/Resources/Models/MiragemDeVidro/

Usage:
  blender --background --python BlenderSource/Scripts/build_phase5_miragem_assets.py -- [--only name1,name2] [--skip-render] [--render-only] [--metas-only] [--audit-only]
"""

import os
import sys
import math
import time
import hashlib
import argparse
import traceback

sys.path.append("/usr/lib/python3/dist-packages")

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

try:
    from PIL import Image, ImageDraw, ImageFont
    HAS_PIL = True
except Exception:
    HAS_PIL = False

# =============================================================================
# PATHS & CONSTANTS
# =============================================================================
REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MIRAGEM_ROOT = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "MiragemDeVidro")
TEX_DIR = os.path.join(MIRAGEM_ROOT, "Textures")
QA_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/phase5_miragem"
TILE_TMP_DIR = os.path.join(QA_DIR, "_tiles")

# Material slot indices (fixed across all models for clean multi-material bmesh assembly)
MAT_MARBLE = 0        # Ivory white alabaster marble with antique gold geometric relief
MAT_BLACK_GLASS = 1   # Volcanic obsidian black mirror glass with gold chessboard filigree
MAT_SAND = 2          # Golden vitrified desert sandstone with fused quartz strata
MAT_PRISM = 3         # Radiant turquoise & amethyst faceted psionic crystal (+ emissive)
MAT_BRONZE = 4        # Forged antique gilded bronze & ceremonial gold
MAT_GOLD_GLOW = 5     # Luminous golden oracle radiance (halos, third eyes, lantern flames)
MAT_CARAPACE = 6      # Obsidian-amethyst psychic chitin with neon violet-magenta neural veins (+ emissive)
MAT_LINEN = 7         # Woven ivory monastic linen embroidered with celestial desert gold
MAT_PORCELAIN = 8     # Smooth alabaster porcelain for sculpted faces, masks, hands & statues

MAT_NAMES = [
    "MAT_Miragem_WhiteMarble",
    "MAT_Miragem_BlackGlass",
    "MAT_Miragem_VitrifiedSand",
    "MAT_Miragem_TurquoisePrism",
    "MAT_Miragem_GildedBronze",
    "MAT_Miragem_GoldRadiance",
    "MAT_Miragem_PsychicCarapace",
    "MAT_Miragem_MonasticLinen",
    "MAT_Miragem_PorcelainAlabaster",
]


# =============================================================================
# DETERMINISTIC UNITY .META GENERATION
# =============================================================================
def deterministic_guid(rel_path: str) -> str:
    norm = rel_path.replace("\\", "/").lstrip("/")
    return hashlib.md5(f"pd_f5_aaa_v1:{norm}".encode("utf-8")).hexdigest()


def write_folder_meta(abs_folder_path: str):
    rel = os.path.relpath(abs_folder_path, REPO_ROOT).replace("\\", "/")
    guid = deterministic_guid(rel)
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
    with open(abs_folder_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_texture_meta(abs_png_path: str):
    rel = os.path.relpath(abs_png_path, REPO_ROOT).replace("\\", "/")
    guid = deterministic_guid(rel)
    fname = os.path.basename(abs_png_path).lower()
    is_normal = fname.endswith("_normal.png")
    is_linear = is_normal or fname.endswith("_metallic.png")
    srgb = 0 if is_linear else 1
    tex_type = 1 if is_normal else 0
    content = f"""fileFormatVersion: 2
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
    with open(abs_png_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_fbx_meta(abs_fbx_path: str):
    rel = os.path.relpath(abs_fbx_path, REPO_ROOT).replace("\\", "/")
    guid = deterministic_guid(rel)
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
    with open(abs_fbx_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def generate_all_metas():
    write_folder_meta(MIRAGEM_ROOT)
    for sub in ["Textures", "Bosses", "NPCs", "Architecture", "Puzzle", "Props"]:
        sub_dir = os.path.join(MIRAGEM_ROOT, sub)
        if os.path.isdir(sub_dir):
            write_folder_meta(sub_dir)
    if os.path.isdir(TEX_DIR):
        for fn in sorted(os.listdir(TEX_DIR)):
            if fn.lower().endswith(".png"):
                write_texture_meta(os.path.join(TEX_DIR, fn))
    for sub in ["Bosses", "NPCs", "Architecture", "Puzzle", "Props"]:
        sub_dir = os.path.join(MIRAGEM_ROOT, sub)
        if os.path.isdir(sub_dir):
            for fn in sorted(os.listdir(sub_dir)):
                if fn.lower().endswith(".fbx"):
                    write_fbx_meta(os.path.join(sub_dir, fn))


# =============================================================================
# PBR MATERIAL LIBRARY (Blender 4.0.2 Principled BSDF -> Unity 6 URP Ready)
# =============================================================================
_IMG_CACHE = {}


def _load_image(filename: str, colorspace: str = "sRGB"):
    path = os.path.abspath(os.path.join(TEX_DIR, filename))
    if not os.path.exists(path):
        raise FileNotFoundError(f"Missing Phase 5 PBR texture: {path}")
    key = (path, colorspace)
    if key in _IMG_CACHE and _IMG_CACHE[key].name in bpy.data.images:
        return _IMG_CACHE[key]
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = colorspace
    _IMG_CACHE[key] = img
    return img


def _make_pbr_mat(name: str, tex_prefix: str, roughness: float, coat: float = 0.0,
                  coat_rough: float = 0.1, emissive_file: str = None,
                  emissive_strength: float = 0.0, normal_strength: float = 0.85,
                  sheen: float = 0.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (400, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (80, 0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Coat Weight"].default_value = coat
    bsdf.inputs["Coat Roughness"].default_value = coat_rough
    if sheen > 0.0:
        bsdf.inputs["Sheen Weight"].default_value = sheen
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # Albedo
    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.location = (-360, 260)
    t_alb.image = _load_image(f"{tex_prefix}_albedo.png", "sRGB")
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    # Metallic (Unity URP MetallicGlossMap R=Metallic, A=Smoothness)
    t_met = nt.nodes.new("ShaderNodeTexImage")
    t_met.location = (-360, 0)
    t_met.image = _load_image(f"{tex_prefix}_metallic.png", "Non-Color")
    nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])

    # Normal
    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.location = (-560, -260)
    t_nrm.image = _load_image(f"{tex_prefix}_normal.png", "Non-Color")
    nrm_map = nt.nodes.new("ShaderNodeNormalMap")
    nrm_map.location = (-220, -260)
    nrm_map.inputs["Strength"].default_value = normal_strength
    nt.links.new(t_nrm.outputs["Color"], nrm_map.inputs["Color"])
    nt.links.new(nrm_map.outputs["Normal"], bsdf.inputs["Normal"])

    # Optional Emissive
    if emissive_file and emissive_strength > 0.0:
        t_em = nt.nodes.new("ShaderNodeTexImage")
        t_em.location = (-360, -520)
        t_em.image = _load_image(emissive_file, "sRGB")
        nt.links.new(t_em.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emissive_strength

    return mat


def get_miragem_materials():
    return [
        _make_pbr_mat(MAT_NAMES[MAT_MARBLE], "tex_miragem_white_marble", roughness=0.26, coat=0.18, normal_strength=0.8),
        _make_pbr_mat(MAT_NAMES[MAT_BLACK_GLASS], "tex_miragem_black_glass", roughness=0.12, coat=0.70, coat_rough=0.05, normal_strength=0.85),
        _make_pbr_mat(MAT_NAMES[MAT_SAND], "tex_miragem_vitrified_sand", roughness=0.45, coat=0.22, normal_strength=1.0),
        _make_pbr_mat(MAT_NAMES[MAT_PRISM], "tex_miragem_turquoise_prism", roughness=0.14, coat=0.85, coat_rough=0.04,
                      emissive_file="tex_miragem_turquoise_prism_emissive.png", emissive_strength=2.2, normal_strength=0.9),
        _make_pbr_mat(MAT_NAMES[MAT_BRONZE], "tex_miragem_gilded_bronze", roughness=0.25, coat=0.15, normal_strength=0.95),
        _make_pbr_mat(MAT_NAMES[MAT_GOLD_GLOW], "tex_miragem_gilded_bronze", roughness=0.18, coat=0.40,
                      emissive_file="tex_miragem_gilded_bronze_albedo.png", emissive_strength=1.9, normal_strength=0.6),
        _make_pbr_mat(MAT_NAMES[MAT_CARAPACE], "tex_miragem_psychic_carapace", roughness=0.24, coat=0.60, coat_rough=0.08,
                      emissive_file="tex_miragem_psychic_carapace_emissive.png", emissive_strength=3.2, normal_strength=1.0),
        _make_pbr_mat(MAT_NAMES[MAT_LINEN], "tex_miragem_monastic_linen", roughness=0.80, sheen=0.45, normal_strength=0.75),
        _make_pbr_mat(MAT_NAMES[MAT_PORCELAIN], "tex_miragem_white_marble", roughness=0.30, coat=0.35, normal_strength=0.28),
    ]


# =============================================================================
# AAA BMESH PROCEDURAL GEOMETRY TOOLKIT
# =============================================================================
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _IMG_CACHE.clear()


def new_bm():
    return bmesh.new()


def _tag_faces(faces, mat_idx: int, smooth: bool = True):
    for f in faces:
        f.material_index = mat_idx
        f.smooth = smooth


def bm_add_box(bm, center, size, mat_idx=0, rot_euler=(0.0, 0.0, 0.0), bevel=0.0, bevel_segs=2, smooth=False):
    sx, sy, sz = size
    prev_faces = set(bm.faces)
    m = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((sx, sy, sz, 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
    verts = ret["verts"]
    vset = set(verts)
    orig_faces = [f for f in bm.faces if f not in prev_faces]
    _tag_faces(orig_faces, mat_idx, smooth=smooth)
    if bevel > 0.0:
        edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
        b = min(bevel, min(abs(sx), abs(sy), abs(sz)) * 0.35)
        if b > 1e-5:
            bmesh.ops.bevel(bm, geom=edges, offset=b, segments=bevel_segs, profile=0.5, affect="EDGES", clamp_overlap=True)
    new_faces = [f for f in bm.faces if f not in prev_faces and f.is_valid]
    _tag_faces(new_faces, mat_idx, smooth=smooth or (bevel > 0.0 and bevel_segs >= 2))
    return verts


def bm_add_prism_poly(bm, center, radius_bot, radius_top, height, sides=8, mat_idx=0,
                      rot_euler=(0.0, 0.0, 0.0), bevel=0.0, smooth=False):
    prev_faces = set(bm.faces)
    m = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    ret = bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=sides,
        radius1=max(1e-4, radius_bot), radius2=max(1e-4, radius_top), depth=max(1e-4, height),
        matrix=m
    )
    verts = ret["verts"]
    vset = set(verts)
    orig_faces = [f for f in bm.faces if f not in prev_faces]
    _tag_faces(orig_faces, mat_idx, smooth=smooth)
    if bevel > 0.0:
        edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, profile=0.5, affect="EDGES", clamp_overlap=True)
    new_faces = [f for f in bm.faces if f not in prev_faces and f.is_valid]
    _tag_faces(new_faces, mat_idx, smooth=smooth)
    return verts


def bm_add_sphere(bm, center, radius, segs=24, rings=16, scale=(1.0, 1.0, 1.0), mat_idx=0,
                  rot_euler=(0.0, 0.0, 0.0), smooth=True):
    m = (Matrix.Translation(Vector(center))
         @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
         @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0)))
    ret = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius, matrix=m)
    vset = set(ret["verts"])
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    _tag_faces(faces, mat_idx, smooth=smooth)
    return ret["verts"]


def bm_add_icosphere(bm, center, radius, subdiv=2, scale=(1.0, 1.0, 1.0), mat_idx=0,
                     rot_euler=(0.0, 0.0, 0.0), smooth=False):
    m = (Matrix.Translation(Vector(center))
         @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
         @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0)))
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius, matrix=m)
    vset = set(ret["verts"])
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    _tag_faces(faces, mat_idx, smooth=smooth)
    return ret["verts"]


def bm_add_lathe(bm, profile_rz, segs=32, center=(0.0, 0.0, 0.0), mat_idx=0,
                 cap_bot=True, cap_top=True, twist_rad=0.0, flute_amp=0.0, flute_freq=0,
                 rot_euler=(0.0, 0.0, 0.0), smooth=True, scale_xy=(1.0, 1.0)):
    """Revolve a 2D (radius, z) profile with optional classical fluting and helical twist."""
    mat = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    rings = []
    n_prof = len(profile_rz)
    for pi, (r, z) in enumerate(profile_rz):
        t = pi / max(1, n_prof - 1)
        ring = []
        for si in range(segs):
            ang = 2.0 * math.pi * si / segs
            rr = r
            if flute_freq > 0 and flute_amp != 0.0 and r > 1e-4:
                rr = max(1e-4, r + flute_amp * math.cos(flute_freq * ang))
            a2 = ang + twist_rad * t
            p = Vector((rr * math.cos(a2) * scale_xy[0], rr * math.sin(a2) * scale_xy[1], z))
            ring.append(bm.verts.new(mat @ p))
        rings.append(ring)

    new_faces = []
    for ri in range(len(rings) - 1):
        r0, r1 = rings[ri], rings[ri + 1]
        for si in range(segs):
            s2 = (si + 1) % segs
            try:
                f = bm.faces.new((r0[si], r0[s2], r1[s2], r1[si]))
                new_faces.append(f)
            except ValueError:
                pass
    if cap_bot and profile_rz[0][0] > 1e-4:
        c = bm.verts.new(mat @ Vector((0.0, 0.0, profile_rz[0][1])))
        for si in range(segs):
            s2 = (si + 1) % segs
            try:
                new_faces.append(bm.faces.new((rings[0][s2], rings[0][si], c)))
            except ValueError:
                pass
    if cap_top and profile_rz[-1][0] > 1e-4:
        c = bm.verts.new(mat @ Vector((0.0, 0.0, profile_rz[-1][1])))
        for si in range(segs):
            s2 = (si + 1) % segs
            try:
                new_faces.append(bm.faces.new((rings[-1][si], rings[-1][s2], c)))
            except ValueError:
                pass
    _tag_faces(new_faces, mat_idx, smooth=smooth)
    return rings


def _compute_bishop_frames(pts):
    """Parallel-transport (Bishop) frames along a 3D polyline — zero twist flips."""
    n = len(pts)
    tangents = []
    for i in range(n):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        if t.length < 1e-7:
            t = Vector((0.0, 0.0, 1.0))
        else:
            t = t.normalized()
        tangents.append(t)

    ref = Vector((0.0, 0.0, 1.0)) if abs(tangents[0].z) < 0.92 else Vector((1.0, 0.0, 0.0))
    normal = tangents[0].cross(ref).normalized()
    binormal = tangents[0].cross(normal).normalized()
    frames = [(tangents[0], normal, binormal)]

    for i in range(1, n):
        t_prev, n_prev, _ = frames[-1]
        t_cur = tangents[i]
        rot_axis = t_prev.cross(t_cur)
        if rot_axis.length > 1e-6:
            dot = max(-1.0, min(1.0, t_prev.dot(t_cur)))
            angle = math.acos(dot)
            q = Matrix.Rotation(angle, 3, rot_axis.normalized())
            n_cur = (q @ n_prev).normalized()
        else:
            n_cur = n_prev
        n_cur = (n_cur - t_cur * n_cur.dot(t_cur))
        if n_cur.length < 1e-6:
            ref2 = Vector((1.0, 0.0, 0.0)) if abs(t_cur.x) < 0.9 else Vector((0.0, 1.0, 0.0))
            n_cur = t_cur.cross(ref2).normalized()
        else:
            n_cur = n_cur.normalized()
        b_cur = t_cur.cross(n_cur).normalized()
        frames.append((t_cur, n_cur, b_cur))
    return frames


def bm_sweep_tube(bm, points, radii, segs=12, mat_idx=0, closed=False, cap_ends=True,
                  smooth=True, aspect=(1.0, 1.0), rib_amp=0.0, rib_freq=0, profile_2d=None):
    """Sweep a circular, ribbed, or custom 2D profile cleanly along any 3D curve."""
    pts = [Vector(p) for p in points]
    if len(pts) < 2:
        return []
    frames = _compute_bishop_frames(pts)
    if isinstance(radii, (int, float)):
        rads = [float(radii)] * len(pts)
    else:
        rads = list(radii)

    rings = []
    for i, (pt, (t, n, b)) in enumerate(zip(pts, frames)):
        r = max(1e-4, rads[i])
        ring = []
        if profile_2d is not None:
            for (px, py) in profile_2d:
                pos = pt + n * (px * r * aspect[0]) + b * (py * r * aspect[1])
                ring.append(bm.verts.new(pos))
        else:
            for si in range(segs):
                ang = 2.0 * math.pi * si / segs
                rr = r * (1.0 + rib_amp * math.cos(rib_freq * ang)) if rib_freq > 0 else r
                pos = pt + n * (math.cos(ang) * rr * aspect[0]) + b * (math.sin(ang) * rr * aspect[1])
                ring.append(bm.verts.new(pos))
        rings.append(ring)

    n_ring = len(rings[0])
    new_faces = []
    count = len(rings) if closed else len(rings) - 1
    for i in range(count):
        r0 = rings[i]
        r1 = rings[(i + 1) % len(rings)]
        for si in range(n_ring):
            s2 = (si + 1) % n_ring
            try:
                new_faces.append(bm.faces.new((r0[si], r0[s2], r1[s2], r1[si])))
            except ValueError:
                pass
    if not closed and cap_ends:
        c0 = bm.verts.new(pts[0])
        c1 = bm.verts.new(pts[-1])
        for si in range(n_ring):
            s2 = (si + 1) % n_ring
            try:
                new_faces.append(bm.faces.new((rings[0][s2], rings[0][si], c0)))
                new_faces.append(bm.faces.new((rings[-1][si], rings[-1][s2], c1)))
            except ValueError:
                pass
    _tag_faces(new_faces, mat_idx, smooth=smooth)
    return rings


def eval_cubic_bezier(p0, p1, p2, p3, steps=16):
    p0, p1, p2, p3 = Vector(p0), Vector(p1), Vector(p2), Vector(p3)
    pts = []
    for i in range(steps + 1):
        t = i / steps
        u = 1.0 - t
        p = (u**3) * p0 + 3 * (u**2) * t * p1 + 3 * u * (t**2) * p2 + (t**3) * p3
        pts.append(p)
    return pts


def bm_add_crystal_prism(bm, base_pos, direction, length, radius, sides=6, tip_ratio=0.28,
                         taper=0.80, mat_idx=MAT_PRISM):
    """Sharp faceted crystalline quartz prism spire with pyramidal faceted tip."""
    d = Vector(direction)
    if d.length < 1e-6:
        d = Vector((0.0, 0.0, 1.0))
    else:
        d = d.normalized()
    quat = Vector((0.0, 0.0, 1.0)).rotation_difference(d)
    m = Matrix.Translation(Vector(base_pos)) @ quat.to_matrix().to_4x4()

    h_body = length * (1.0 - tip_ratio)
    r_mid = radius * taper
    bot = [bm.verts.new(m @ Vector((radius * math.cos(2 * math.pi * i / sides),
                                    radius * math.sin(2 * math.pi * i / sides), 0.0))) for i in range(sides)]
    mid = [bm.verts.new(m @ Vector((r_mid * math.cos(2 * math.pi * i / sides),
                                    r_mid * math.sin(2 * math.pi * i / sides), h_body))) for i in range(sides)]
    tip = bm.verts.new(m @ Vector((0.0, 0.0, length)))
    c_bot = bm.verts.new(m @ Vector((0.0, 0.0, 0.0)))

    faces = []
    for i in range(sides):
        j = (i + 1) % sides
        try:
            faces.append(bm.faces.new((bot[i], bot[j], mid[j], mid[i])))
            faces.append(bm.faces.new((mid[i], mid[j], tip)))
            faces.append(bm.faces.new((bot[j], bot[i], c_bot)))
        except ValueError:
            pass
    _tag_faces(faces, mat_idx, smooth=False)


def bm_add_ring(bm, center, radius, width, thick, segs=48, rot_euler=(0.0, 0.0, 0.0),
                mat_idx=MAT_BRONZE, notches=0, smooth=True):
    """Beveled architectural/astronomical ring (armillary / halo / collar) with optional degree notches."""
    m = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    pts = [m @ Vector((radius * math.cos(2 * math.pi * i / segs),
                       radius * math.sin(2 * math.pi * i / segs), 0.0)) for i in range(segs)]
    hw = width * 0.5
    ht = thick * 0.5
    ch = min(hw, ht) * 0.28
    # Octagonal chamfered rectangular cross-section in local (n=radial, b=axial)
    prof = [
        (hw - ch, -ht), (hw, -ht + ch), (hw, ht - ch), (hw - ch, ht),
        (-hw + ch, ht), (-hw, ht - ch), (-hw, -ht + ch), (-hw + ch, -ht),
    ]
    bm_sweep_tube(bm, pts, 1.0, mat_idx=mat_idx, closed=True, cap_ends=False, smooth=smooth, profile_2d=prof)
    if notches > 0:
        for i in range(notches):
            ang = 2.0 * math.pi * i / notches
            p_loc = Vector(((radius + hw * 0.85) * math.cos(ang), (radius + hw * 0.85) * math.sin(ang), 0.0))
            p_w = m @ p_loc
            r_mat = Euler(rot_euler, "XYZ").to_matrix() @ Matrix.Rotation(ang, 3, "Z")
            bm_add_box(bm, p_w, (hw * 0.55, thick * 0.42, thick * 1.15), mat_idx=mat_idx,
                       rot_euler=r_mat.to_euler(), bevel=thick * 0.08, bevel_segs=1)


def bm_add_chain_link(bm, matrix, length, width, thickness, mat_idx=MAT_BRONZE):
    """Single real 3D forged stadium-shaped chain link."""
    straight = max(0.02, length - width) * 0.5
    r = width * 0.5
    pts = []
    n_arc = 7
    for i in range(n_arc):
        a = -math.pi * 0.5 + math.pi * i / (n_arc - 1)
        pts.append(matrix @ Vector((straight + r * math.cos(a), r * math.sin(a), 0.0)))
    for i in range(n_arc):
        a = math.pi * 0.5 + math.pi * i / (n_arc - 1)
        pts.append(matrix @ Vector((-straight + r * math.cos(a), r * math.sin(a), 0.0)))
    bm_sweep_tube(bm, pts, thickness * 0.5, segs=8, mat_idx=mat_idx, closed=True, cap_ends=False, smooth=True)


def bm_add_chain_catenary(bm, p0, p1, sag, link_len, link_w, link_t, mat_idx=MAT_BRONZE):
    """True 3D interlocking chain links alternating 90 degrees along a catenary curve."""
    p0, p1 = Vector(p0), Vector(p1)
    dist = (p1 - p0).length
    arc_est = dist + 2.2 * abs(sag)
    step = max(0.05, link_len * 0.64)
    n_links = max(3, int(arc_est / step))

    def cat_pt(t):
        p = p0.lerp(p1, t)
        p.z -= sag * 4.0 * t * (1.0 - t)
        return p

    for i in range(n_links):
        t0 = i / n_links
        t1 = (i + 1) / n_links
        tm = 0.5 * (t0 + t1)
        pm = cat_pt(tm)
        tang = (cat_pt(min(1.0, tm + 0.01)) - cat_pt(max(0.0, tm - 0.01))).normalized()
        up = Vector((0.0, 0.0, 1.0)) if abs(tang.z) < 0.92 else Vector((1.0, 0.0, 0.0))
        side = tang.cross(up).normalized()
        up2 = side.cross(tang).normalized()
        rot = Matrix((tang, side, up2)).transposed().to_4x4()
        if i % 2 == 1:
            rot = rot @ Matrix.Rotation(math.pi * 0.5, 4, "X")
        m = Matrix.Translation(pm) @ rot
        bm_add_chain_link(bm, m, link_len, link_w, link_t, mat_idx=mat_idx)


def bm_add_pointed_arch(bm, center, span_w, spring_h, apex_h, depth, thickness,
                        mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, segs=16, rot_z=0.0,
                        add_keystone=True):
    """True circular-arc Gothic pointed ogive arch with stepped voussoir profile and gilded intrados."""
    cx, cy, cz = center
    rot_m = Matrix.Translation(Vector((cx, cy, cz))) @ Matrix.Rotation(rot_z, 4, "Z")
    half_w = span_w * 0.5
    rise = max(0.35, apex_h - spring_h)

    # Exact circular ogive arc passing through (-half_w, spring_h) with vertical tangent up to (0, apex_h)
    R = (half_w * half_w + rise * rise) / (2.0 * half_w)
    xc_l = R - half_w  # center of left arc lies to the right
    ang_top = math.atan2(rise, xc_l)

    def _ogive_curves(w_half, r_val, z_sp, overshoot=0.0):
        r_arc = (w_half * w_half + r_val * r_val) / (2.0 * max(1e-4, w_half))
        xc = r_arc - w_half
        a_max = math.atan2(r_val, xc) + overshoot
        l_pts, r_pts = [], []
        for i in range(segs + 1):
            a = math.pi - (i / segs) * a_max
            xl = xc + r_arc * math.cos(a)
            zl = z_sp + r_arc * math.sin(a)
            l_pts.append(rot_m @ Vector((xl, 0.0, zl)))
        for i in range(segs, -1, -1):
            a = (i / segs) * a_max
            xr = -xc + r_arc * math.cos(a)
            zr = z_sp + r_arc * math.sin(a)
            r_pts.append(rot_m @ Vector((xr, 0.0, zr)))
        return l_pts, r_pts

    # Slight angular overshoot seals the inner apex miter cleanly with zero gap
    ov = min(0.08, (thickness * 0.42) / max(0.5, R))
    left_pts, right_pts = _ogive_curves(half_w, rise, spring_h, overshoot=ov)

    # Sleek stepped architectural voussoir cross-section (n = radial in XZ, b = Y depth)
    ht = thickness * 0.42
    hd = depth * 0.5
    prof_stone = [
        (-ht, -hd * 0.78), (-ht * 0.65, -hd), (ht * 0.85, -hd), (ht, -hd * 0.80),
        (ht, hd * 0.80), (ht * 0.85, hd), (-ht * 0.65, hd), (-ht, hd * 0.78),
    ]
    bm_sweep_tube(bm, left_pts, 1.0, mat_idx=mat_main, smooth=False, profile_2d=prof_stone)
    bm_sweep_tube(bm, right_pts, 1.0, mat_idx=mat_main, smooth=False, profile_2d=prof_stone)

    # Solid welded stone keystone plug closing the exact apex seam completely
    bm_add_box(bm, rot_m @ Vector((0.0, 0.0, apex_h)),
               (thickness * 0.92, depth * 0.98, thickness * 1.15),
               mat_idx=mat_main, rot_euler=(0.0, 0.0, rot_z), bevel=thickness * 0.10)

    # Gilded inner intrados trim rib hugging the inner arch curve cleanly
    in_off = thickness * 0.40
    left_in, right_in = _ogive_curves(max(0.2, half_w - in_off), max(0.2, rise - in_off * 0.85), spring_h, overshoot=ov * 0.6)
    bm_sweep_tube(bm, left_in, thickness * 0.16, segs=8, mat_idx=mat_trim, aspect=(0.85, 1.35), smooth=True)
    bm_sweep_tube(bm, right_in, thickness * 0.16, segs=8, mat_idx=mat_trim, aspect=(0.85, 1.35), smooth=True)

    # Outer gilded extrados bead molding
    out_off = thickness * 0.42
    left_out, right_out = _ogive_curves(half_w + out_off, rise + out_off * 0.78, spring_h, overshoot=ov * 0.5)
    bm_sweep_tube(bm, left_out, thickness * 0.11, segs=6, mat_idx=mat_trim, aspect=(0.9, 1.2), smooth=True)
    bm_sweep_tube(bm, right_out, thickness * 0.11, segs=6, mat_idx=mat_trim, aspect=(0.9, 1.2), smooth=True)

    # Slender sculpted diamond keystone crest at apex (optional)
    if add_keystone:
        bm_add_crystal_prism(bm, rot_m @ Vector((0.0, 0.0, apex_h - thickness * 0.20)),
                             (0.0, 0.0, 1.0), thickness * 1.15, thickness * 0.36, sides=6,
                             tip_ratio=0.45, mat_idx=mat_trim)


def bm_add_rose_window(bm, center, radius, depth, mat_frame=MAT_BRONZE, mat_glass=MAT_PRISM,
                       spokes=12, rot_euler=(math.pi * 0.5, 0.0, 0.0)):
    """Gothic celestial rose window with concentric gilded tracery rings, spokes & glowing eye core."""
    m = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    # Translucent stained glass disc behind tracery
    bm_add_prism_poly(bm, center, radius * 0.96, radius * 0.96, depth * 0.35, sides=24,
                      mat_idx=mat_glass, rot_euler=rot_euler, smooth=False)
    # Outer, middle, inner gilded rings
    bm_add_ring(bm, center, radius, radius * 0.13, depth, segs=36, rot_euler=rot_euler, mat_idx=mat_frame, notches=spokes)
    bm_add_ring(bm, center, radius * 0.62, radius * 0.075, depth * 0.85, segs=32, rot_euler=rot_euler, mat_idx=mat_frame)
    bm_add_ring(bm, center, radius * 0.28, radius * 0.065, depth * 0.95, segs=24, rot_euler=rot_euler, mat_idx=MAT_GOLD_GLOW)
    # Radial spokes
    for i in range(spokes):
        ang = 2.0 * math.pi * i / spokes
        p0 = m @ Vector((radius * 0.28 * math.cos(ang), radius * 0.28 * math.sin(ang), 0.0))
        p1 = m @ Vector((radius * 0.98 * math.cos(ang), radius * 0.98 * math.sin(ang), 0.0))
        bm_sweep_tube(bm, [p0, p1], radius * 0.032, segs=6, mat_idx=mat_frame, smooth=False)
    # Celestial blindfolded eye iris diamond at center
    bm_add_icosphere(bm, center, radius * 0.20, subdiv=1, scale=(1.0, 1.0, 0.55),
                     mat_idx=MAT_GOLD_GLOW, rot_euler=rot_euler, smooth=False)


def bm_add_octagonal_plinth(bm, center_xy, z0, tiers, mat_stone=MAT_MARBLE, mat_trim=MAT_BRONZE):
    """Multi-tiered carved octagonal architectural plinth. tiers = [(radius, height, is_trim), ...]."""
    z = z0
    for r, h, is_trim in tiers:
        bm_add_prism_poly(bm, (center_xy[0], center_xy[1], z + h * 0.5), r, r * 0.97, h,
                          sides=8, mat_idx=mat_trim if is_trim else mat_stone,
                          bevel=min(r, h) * 0.14, smooth=False)
        z += h
    return z


def bm_add_stained_wing_feather(bm, origin, direction, up_dir, length, width, thick,
                                mat_frame=MAT_BRONZE, mat_vane=MAT_PRISM):
    """Sculpted architectural stained-glass wing blade with beveled gold frame & faceted crystal vane."""
    d = Vector(direction).normalized()
    u = Vector(up_dir)
    u = (u - d * u.dot(d))
    u = u.normalized() if u.length > 1e-6 else Vector((0.0, 0.0, 1.0))
    s = d.cross(u).normalized()

    # Tapered blade spine + faceted glass vane
    p0 = Vector(origin)
    p1 = p0 + d * (length * 0.22) + u * (length * 0.03)
    p2 = p0 + d * (length * 0.68) + u * (length * 0.02)
    p3 = p0 + d * length - u * (length * 0.04)

    # Gold central quill
    bm_sweep_tube(bm, [p0, p1, p2, p3], [thick * 0.65, thick * 0.55, thick * 0.35, thick * 0.12],
                  segs=6, mat_idx=mat_frame, smooth=False)

    # Faceted crystal vane quad-strip with raised central ridge (diamond cross-section)
    def vane_pt(t, side_f, z_off):
        base = p0.lerp(p3, t) + u * (math.sin(t * math.pi) * length * 0.04)
        w = width * math.sin(max(0.05, t) * math.pi * 0.88) * (1.0 - 0.15 * t)
        return base + s * (side_f * w) + u * z_off

    ts = [0.08, 0.30, 0.58, 0.82, 0.98]
    rings = []
    for t in ts:
        ht = thick * (0.42 if t < 0.7 else 0.24)
        rings.append([
            bm.verts.new(vane_pt(t, -1.0, 0.0)),
            bm.verts.new(vane_pt(t, 0.0, ht)),
            bm.verts.new(vane_pt(t, 1.0, 0.0)),
            bm.verts.new(vane_pt(t, 0.0, -ht)),
        ])
    tip_v = bm.verts.new(p3 + d * (length * 0.04))
    faces = []
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(4):
            k2 = (k + 1) % 4
            try:
                faces.append(bm.faces.new((r0[k], r0[k2], r1[k2], r1[k])))
            except ValueError:
                pass
    for k in range(4):
        k2 = (k + 1) % 4
        try:
            faces.append(bm.faces.new((rings[-1][k], rings[-1][k2], tip_v)))
        except ValueError:
            pass
    _tag_faces(faces, mat_vane, smooth=False)

    # Gold outer border edge trims
    left_edge = [vane_pt(t, -1.0, 0.0) for t in ts] + [p3]
    right_edge = [vane_pt(t, 1.0, 0.0) for t in ts] + [p3]
    bm_sweep_tube(bm, left_edge, thick * 0.24, segs=5, mat_idx=mat_frame, smooth=False)
    bm_sweep_tube(bm, right_edge, thick * 0.24, segs=5, mat_idx=mat_frame, smooth=False)


def bm_add_draped_robe(bm, z_bot, z_top, r_bot, r_top, folds=12, fold_depth=0.045,
                       segs=56, rings_n=14, sway_y=0.04, mat_idx=MAT_LINEN,
                       scale_xy=(1.0, 0.85), trim_mat=MAT_BRONZE):
    """Sculpted monastic robe/skirt with genuine vertical gravity pleats, flared hem & embroidered gold hem trim."""
    rings = []
    for ri in range(rings_n + 1):
        t = ri / rings_n
        z = z_bot + (z_top - z_bot) * t
        # Bell flare toward bottom + waist cinch near top
        r_base = r_bot * ((1.0 - t) ** 0.75) + r_top * (1.0 - (1.0 - t) ** 0.75)
        f_amp = fold_depth * (1.0 - 0.72 * t)
        cy = sway_y * ((1.0 - t) ** 1.6)
        ring = []
        for si in range(segs):
            ang = 2.0 * math.pi * si / segs
            pleat = f_amp * (0.65 * math.sin(folds * ang) + 0.35 * math.cos((folds // 2) * ang + 0.7))
            rr = max(0.02, r_base + pleat)
            ring.append(bm.verts.new(Vector((rr * math.cos(ang) * scale_xy[0],
                                             cy + rr * math.sin(ang) * scale_xy[1], z))))
        rings.append(ring)

    faces = []
    trim_faces = []
    for ri in range(rings_n):
        r0, r1 = rings[ri], rings[ri + 1]
        is_hem = (ri == 0)
        for si in range(segs):
            s2 = (si + 1) % segs
            try:
                f = bm.faces.new((r0[si], r0[s2], r1[s2], r1[si]))
                if is_hem and trim_mat is not None:
                    trim_faces.append(f)
                else:
                    faces.append(f)
            except ValueError:
                pass
    # Cap bottom slightly recessed for watertight mesh
    c_bot = bm.verts.new(Vector((0.0, sway_y, z_bot + 0.02)))
    for si in range(segs):
        s2 = (si + 1) % segs
        try:
            faces.append(bm.faces.new((rings[0][s2], rings[0][si], c_bot)))
        except ValueError:
            pass
    _tag_faces(faces, mat_idx, smooth=True)
    if trim_faces:
        _tag_faces(trim_faces, trim_mat, smooth=True)


# =============================================================================
# UV PROJECTION, NORMALIZATION, GROUNDING & FBX EXPORT
# =============================================================================
def apply_triplanar_uv(bm, tile_size=1.5):
    """Deterministic world-space Triplanar Box UV projection — crisp texel density, zero distortion."""
    uv_layer = bm.loops.layers.uv.verify()
    inv = 1.0 / max(0.05, tile_size)
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * inv, co.y * inv
            elif ax >= ay and ax >= az:
                u, v = co.y * inv, co.z * inv
            else:
                u, v = co.x * inv, co.z * inv
            loop[uv_layer].uv = (u, v)


def finalize_and_export_model(bm, rel_fbx_path: str, target_dims, uv_tile: float = 1.6,
                              is_interactable: bool = False, smooth_angle_deg: float = 40.0,
                              exact_height: bool = True):
    """
    Normalizes geometry so:
      - X/Y centered at (0, 0), base grounded cleanly at Z = 0.0
      - Height matches target_dims[1] (Unity Y = Blender Z) accurately
      - Footprint strictly < 23.2m if is_interactable (InteractableVisualGuard safety margin!)
      - Valid triplanar UV map on 100% of polygons
      - Only used PBR materials assigned (zero empty slots)
      - Exports FBX (FBX_SCALE_ALL, bake_space_transform=True, RELATIVE textures, Unity +Z forward)
    """
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # Compute current bounds
    xs = [v.co.x for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    zs = [v.co.z for v in bm.verts]
    if not xs:
        raise RuntimeError(f"Empty mesh for {rel_fbx_path}")

    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    min_z, max_z = min(zs), max(zs)
    cx = 0.5 * (min_x + max_x)
    cy = 0.5 * (min_y + max_y)
    cur_h = max(1e-4, max_z - min_z)
    cur_x = max(1e-4, max_x - min_x)
    cur_y = max(1e-4, max_y - min_y)

    # Translate to center XY and ground Z=0
    for v in bm.verts:
        v.co.x -= cx
        v.co.y -= cy
        v.co.z -= min_z

    # Uniform scale to exact target height while keeping proportions & InteractableVisualGuard safe
    tx, ty, tz = target_dims  # (Unity X, Unity Y=height, Unity Z)
    scale = (ty / cur_h) if exact_height else 1.0
    if is_interactable:
        max_h = max(cur_x, cur_y) * scale
        if max_h > 23.0:
            scale = 23.0 / max(cur_x, cur_y)
    if abs(scale - 1.0) > 1e-4:
        for v in bm.verts:
            v.co *= scale

    # Generate crisp triplanar UVs in final meter space
    apply_triplanar_uv(bm, tile_size=uv_tile)

    # Compact material slots to only actually used indices
    used_slots = sorted({f.material_index for f in bm.faces})
    remap = {old: new for new, old in enumerate(used_slots)}
    for f in bm.faces:
        f.material_index = remap[f.material_index]

    # Build Blender object
    model_name = os.path.splitext(os.path.basename(rel_fbx_path))[0]
    mesh = bpy.data.meshes.new(model_name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(smooth_angle_deg)

    all_mats = get_miragem_materials()
    for slot_id in used_slots:
        mesh.materials.append(all_mats[slot_id])

    obj = bpy.data.objects.new(model_name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    # Compute final stats
    tri_count = sum(len(p.vertices) - 2 for p in mesh.polygons)
    bb = [Vector(c) for c in obj.bound_box]
    bmin = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    bmax = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    bsize = bmax - bmin

    # Export FBX
    abs_fbx = os.path.join(MIRAGEM_ROOT, rel_fbx_path)
    os.makedirs(os.path.dirname(abs_fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=abs_fbx,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="RELATIVE",
        embed_textures=False,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
    )
    write_fbx_meta(abs_fbx)

    return {
        "name": model_name,
        "rel_path": rel_fbx_path,
        "abs_path": abs_fbx,
        "tris": tri_count,
        "size": (round(bsize.x, 2), round(bsize.y, 2), round(bsize.z, 2)),
        "min_z": round(bmin.z, 4),
        "mats": len(used_slots),
        "interactable": is_interactable,
    }


# =============================================================================
# PART 2 — HERO BOSSES (2), NPCs (2) & CAUSALITY CHESS PUZZLE PIECES (3)
# =============================================================================

def build_boss_psychic_parasite():
    """F5-01 · Boss Final: Parasita Psiquico da Noite Eterna (3.8 x 3.70 x 3.5 m, >=14k tris)."""
    bm = new_bm()

    # 1. Six sinuous ground-anchored lower psychic root-tentacles (grounding at Z=0.0 in hex stance)
    for i in range(6):
        ang = (i / 6.0) * 2.0 * math.pi + math.pi / 6.0
        ca, sa = math.cos(ang), math.sin(ang)
        p0 = Vector((ca * 0.28, sa * 0.28, 1.32))
        p1 = Vector((ca * 0.95 - sa * 0.22, sa * 0.95 + ca * 0.22, 0.95))
        p2 = Vector((ca * 1.48 + sa * 0.25, sa * 1.48 - ca * 0.25, 0.34))
        p3 = Vector((ca * 1.18, sa * 1.18, 0.03))
        pts = eval_cubic_bezier(p0, p1, p2, p3, steps=20)
        rads = [0.16 * (1.0 - 0.58 * (k / 20.0)) * (1.0 + 0.14 * math.sin(k * 1.1)) for k in range(21)]
        bm_sweep_tube(bm, pts, rads, segs=12, mat_idx=MAT_CARAPACE, rib_amp=0.14, rib_freq=6, smooth=True)
        # Gilded bronze binding collars & psychic prism spikes along each lower tentacle
        for idx in (5, 11, 16):
            tang = (pts[min(20, idx + 1)] - pts[max(0, idx - 1)]).normalized()
            quat = Vector((0, 0, 1)).rotation_difference(tang)
            bm_add_ring(bm, pts[idx], rads[idx] * 1.18, rads[idx] * 0.42, rads[idx] * 0.36,
                        segs=16, rot_euler=quat.to_euler(), mat_idx=MAT_BRONZE)
        # Clawed obsidian crystal anchor tip touching ground Z=0.0
        bm_add_crystal_prism(bm, p3 + Vector((0, 0, -0.03)), Vector((ca * 0.5, sa * 0.5, -0.15)),
                             0.26, 0.08, sides=6, mat_idx=MAT_BLACK_GLASS)

    # 2. Central levitating sacral spine & hijacked porcelain oracle pelvis/waist
    spine_pts = eval_cubic_bezier((0, 0.06, 1.05), (0, 0.16, 1.65), (0, 0.12, 2.35), (0, 0.0, 2.95), steps=18)
    spine_rads = [0.14 - 0.04 * (k / 18.0) + 0.035 * math.sin(k * 1.5) for k in range(19)]
    bm_sweep_tube(bm, spine_pts, spine_rads, segs=12, mat_idx=MAT_PORCELAIN, rib_amp=0.18, rib_freq=6, smooth=True)

    # Sculpted porcelain-and-gold monastic waist corset + carapace mantle
    bm_add_lathe(bm, [
        (0.18, 1.12), (0.34, 1.24), (0.28, 1.44), (0.38, 1.62), (0.24, 1.72)
    ], segs=24, mat_idx=MAT_PORCELAIN, flute_amp=0.018, flute_freq=12)
    bm_add_ring(bm, (0, 0, 1.42), 0.33, 0.07, 0.09, segs=28, mat_idx=MAT_BRONZE, notches=12)

    # 3. Four frayed flowing white-and-gold monastic stoles cascading down from the hijacked waist
    for i, ang in enumerate((-2.35, -0.79, 0.79, 2.35)):
        ca, sa = math.cos(ang), math.sin(ang)
        pts = eval_cubic_bezier(
            (ca * 0.34, sa * 0.34, 1.42),
            (ca * 0.52, sa * 0.52, 0.96),
            (ca * 0.44 + sa * 0.12, sa * 0.44 - ca * 0.12, 0.48),
            (ca * 0.62, sa * 0.62, 0.10),
            steps=16
        )
        rads = [0.12 + 0.05 * (k / 16.0) for k in range(17)]
        bm_sweep_tube(bm, pts, rads, segs=10, mat_idx=MAT_LINEN, aspect=(1.55, 0.24), smooth=True)
        # Gold hem tassel
        bm_add_crystal_prism(bm, pts[-1], Vector((ca * 0.2, sa * 0.2, -1.0)), 0.14, 0.045, sides=6, mat_idx=MAT_BRONZE)

    # 4. Gothic Black-Glass & Gilded Ribcage enclosing the Pulsing Psychic Brain/Eye Core
    for side in (-1.0, 1.0):
        for ri in range(6):
            t = ri / 5.0
            z_back = 1.68 + t * 0.96
            spread = 0.56 + 0.20 * math.sin(t * math.pi)
            p0 = Vector((side * 0.09, 0.16, z_back))
            p1 = Vector((side * spread * 0.85, 0.22, z_back + 0.06))
            p2 = Vector((side * spread, -0.32, z_back - 0.06))
            p3 = Vector((side * (0.24 + 0.08 * (1.0 - t)), -0.52 + 0.08 * t, z_back - 0.14))
            rpts = eval_cubic_bezier(p0, p1, p2, p3, steps=14)
            rrads = [0.055 * (1.0 - 0.35 * (k / 14.0)) for k in range(15)]
            bm_sweep_tube(bm, rpts, rrads, segs=8, mat_idx=MAT_BLACK_GLASS, aspect=(0.75, 1.35), smooth=False)
            # Gold rib claw tips framing the exposed heart
            bm_add_crystal_prism(bm, p3, Vector((-side * 0.4, -0.6, 0.2)), 0.16, 0.042, sides=6, mat_idx=MAT_BRONZE)

    # Massive Pulsing Crystalline Amethyst-Turquoise Psychic Brain/Ocular Core inside the ribcage
    core_c = Vector((0.0, -0.10, 2.08))
    bm_add_icosphere(bm, core_c, 0.38, subdiv=2, scale=(0.95, 0.88, 1.12), mat_idx=MAT_PRISM, smooth=False)
    # Brain/neural carapace lobes hugging the glowing crystal core
    for k in range(8):
        a = k * math.pi * 0.25
        off = Vector((math.cos(a) * 0.24, -0.10 + math.sin(a) * 0.20, 2.08 + 0.14 * math.sin(k * 1.7)))
        bm_add_sphere(bm, off, 0.16, segs=12, rings=8, scale=(1.1, 0.85, 1.25), mat_idx=MAT_CARAPACE)
    # Blazing golden-violet abyssal core iris facing forward (-Y)
    bm_add_ring(bm, (0, -0.42, 2.08), 0.21, 0.045, 0.05, segs=24, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE)
    bm_add_icosphere(bm, (0, -0.43, 2.08), 0.14, subdiv=1, scale=(1.0, 0.55, 1.35), mat_idx=MAT_GOLD_GLOW, smooth=False)

    # Ornate hijacked gothic obsidian-and-bronze winged shoulder pauldrons
    for side in (-1.0, 1.0):
        # Swept arched black-glass pauldron crest framed in gold
        p_pts = eval_cubic_bezier(
            (side * 0.24, 0.04, 2.74),
            (side * 0.56, 0.02, 2.86),
            (side * 0.78, 0.00, 2.66),
            (side * 0.74, -0.08, 2.42),
            steps=10
        )
        bm_sweep_tube(bm, p_pts, [0.10, 0.14, 0.17, 0.19, 0.18, 0.16, 0.14, 0.12, 0.10, 0.08, 0.05],
                      segs=8, mat_idx=MAT_BLACK_GLASS, aspect=(0.55, 1.45), smooth=False)
        bm_sweep_tube(bm, [p + Vector((0, 0, 0.06)) for p in p_pts],
                      [0.045] * len(p_pts), segs=6, mat_idx=MAT_BRONZE, smooth=False)
        bm_add_crystal_prism(bm, (side * 0.62, 0.02, 2.76), (side * 0.55, 0.0, 0.85), 0.34, 0.065, sides=6, mat_idx=MAT_PRISM)

    # 5. Six Sweeping Upper Synaptic Tentacles / Claw-Tendrils with Gold Rings & Prism Pincers
    upper_specs = [
        (-1, 0.55, 2.62, -1.68, -0.35, 3.12, -1.78, -0.82, 2.48),
        ( 1, 0.55, 2.62,  1.68, -0.35, 3.12,  1.78, -0.82, 2.48),
        (-1, 0.46, 2.38, -1.52,  0.32, 2.52, -1.70, -0.42, 1.72),
        ( 1, 0.46, 2.38,  1.52,  0.32, 2.52,  1.70, -0.42, 1.72),
        (-1, 0.34, 2.75, -1.18,  0.65, 3.45, -1.35,  0.15, 3.62),
        ( 1, 0.34, 2.75,  1.18,  0.65, 3.45,  1.35,  0.15, 3.62),
    ]
    for side, sx, sz, mx, my, mz, ex, ey, ez in upper_specs:
        p0 = Vector((side * sx, 0.08, sz))
        p1 = Vector((mx * 0.72, my + 0.25, mz + 0.18))
        p2 = Vector((mx * 1.05, my - 0.15, mz - 0.12))
        p3 = Vector((ex, ey, ez))
        pts = eval_cubic_bezier(p0, p1, p2, p3, steps=18)
        rads = [0.115 * (1.0 - 0.62 * (k / 18.0)) * (1.0 + 0.15 * math.sin(k * 1.3)) for k in range(19)]
        bm_sweep_tube(bm, pts, rads, segs=10, mat_idx=MAT_CARAPACE, rib_amp=0.14, rib_freq=5, smooth=True)
        for idx in (4, 9, 14):
            tang = (pts[min(18, idx + 1)] - pts[max(0, idx - 1)]).normalized()
            quat = Vector((0, 0, 1)).rotation_difference(tang)
            bm_add_ring(bm, pts[idx], rads[idx] * 1.24, rads[idx] * 0.42, rads[idx] * 0.38,
                        segs=14, rot_euler=quat.to_euler(), mat_idx=MAT_BRONZE)
        # Forked psychic crystal pincer tip
        tip_dir = (pts[-1] - pts[-3]).normalized()
        for fsign in (-1.0, 1.0):
            fdir = (tip_dir + Vector((0, 0, fsign * 0.38))).normalized()
            bm_add_crystal_prism(bm, pts[-1], fdir, 0.28, 0.042, sides=6, mat_idx=MAT_PRISM)

    # 6. Cleft Blindfolded Porcelain Oracle Head & Razor Psychic Mandibles (Z = 2.82..3.38)
    head_c = Vector((0.0, -0.06, 3.04))
    # Split left & right alabaster porcelain mask halves pulled apart by the parasite
    for side in (-1.0, 1.0):
        bm_add_sphere(bm, head_c + Vector((side * 0.11, -0.03, 0.0)), 0.21, segs=16, rings=12,
                      scale=(0.68, 0.92, 1.32), mat_idx=MAT_PORCELAIN, rot_euler=(0.0, side * 0.16, side * 0.18))
        # Fractured silk-and-gold blindfold wrap across each cleft half
        bm_add_box(bm, head_c + Vector((side * 0.16, -0.14, 0.05)), (0.19, 0.12, 0.095),
                   mat_idx=MAT_LINEN, rot_euler=(0.0, side * 0.14, side * 0.28), bevel=0.015)
        # Sculpted psychic crystal mandibles erupting from the split jaw
        for mi in range(2):
            m_base = head_c + Vector((side * (0.09 + mi * 0.05), -0.14, -0.14 - mi * 0.04))
            m_pts = eval_cubic_bezier(
                m_base,
                m_base + Vector((side * 0.16, -0.18, -0.05)),
                m_base + Vector((side * 0.10, -0.34, -0.14)),
                m_base + Vector((-side * 0.03, -0.38, -0.22)),
                steps=10
            )
            bm_sweep_tube(bm, m_pts, [0.038 * (1.0 - 0.72 * (k / 10.0)) for k in range(11)],
                          segs=6, mat_idx=MAT_CARAPACE, smooth=False)
    # Blazing Ultraviolet-Turquoise Psychic Abyss Eye inside the split head!
    bm_add_icosphere(bm, head_c + Vector((0, -0.14, 0.02)), 0.14, subdiv=2, scale=(0.85, 0.95, 1.25),
                     mat_idx=MAT_PRISM, smooth=False)
    bm_add_icosphere(bm, head_c + Vector((0, -0.23, 0.03)), 0.068, subdiv=1, scale=(0.55, 0.65, 1.35),
                     mat_idx=MAT_GOLD_GLOW, smooth=False)

    # 7. Crown of Shattered Floating Eye-Mirrors & Dual Celestial Halo Rings (Z = 2.9..3.70)
    halo_c = Vector((0.0, 0.18, 3.06))
    bm_add_ring(bm, halo_c, 0.88, 0.068, 0.055, segs=44, rot_euler=(math.pi * 0.5, 0.0, 0.0),
                mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, halo_c, 0.66, 0.045, 0.042, segs=36, rot_euler=(math.pi * 0.44, 0.25, 0.15),
                mat_idx=MAT_GOLD_GLOW, notches=12)

    # 11 jagged floating black-glass mirror shards forming an iconic radial crown
    for i in range(11):
        ang = -math.pi * 0.72 + (i / 10.0) * math.pi * 1.44
        r_sh = 0.72 + (0.16 if i % 2 == 0 else 0.04)
        p_sh = Vector((math.sin(ang) * r_sh, 0.16 - 0.12 * abs(math.sin(ang)), 3.08 + math.cos(ang) * r_sh * 0.78))
        sh_len = 0.48 if i % 2 == 0 else 0.34
        sh_dir = Vector((math.sin(ang) * 0.75, -0.18, math.cos(ang) * 0.85)).normalized()
        # Beveled obsidian mirror shard
        bm_add_crystal_prism(bm, p_sh - sh_dir * 0.12, sh_dir, sh_len, 0.11, sides=4, tip_ratio=0.38, mat_idx=MAT_BLACK_GLASS)
        # Gold frame bar + glowing eye-prism jewel embedded in each shard
        bm_add_crystal_prism(bm, p_sh + Vector((0, -0.05, 0)), sh_dir, sh_len * 0.55, 0.048, sides=4, mat_idx=MAT_PRISM)
        bm_add_ring(bm, p_sh + sh_dir * 0.08, 0.065, 0.018, 0.025, segs=12,
                    rot_euler=(math.pi * 0.5, 0.0, -ang * 0.3), mat_idx=MAT_BRONZE)

    return finalize_and_export_model(
        bm, "Bosses/boss_miragem_psychic_parasite.fbx",
        target_dims=(3.8, 3.70, 3.5), uv_tile=0.95, is_interactable=False
    )


def build_boss_oracle_sphinx():
    """F5-02 · Mini-Boss: Esfinge de Vidro da Miragem (3.4 x 3.45 x 4.4 m) — True feline anatomy & exposed alabaster face."""
    bm = new_bm()

    # Facing -Y (Unity +Z).
    # 1. TRUE ANATOMICAL FELINE LIONESS TORSO (deep chest keel -> narrow tucked-up waist -> muscular hindquarters!)
    # Each slice: (y, z_bottom, z_top, rx_half_width, spine_ridge)
    anatomy_slices = [
        (-1.34, 1.24, 1.84, 0.36, 0.03),  # Sternum prow
        (-1.05, 1.02, 1.94, 0.54, 0.05),  # Deep muscular feline chest & scapulae
        (-0.68, 0.98, 1.92, 0.56, 0.05),  # Ribcage maximum depth
        (-0.30, 1.12, 1.84, 0.44, 0.04),  # Posterior ribcage taper
        ( 0.08, 1.28, 1.78, 0.31, 0.03),  # Narrow feline waist (strong abdominal tuck-up!)
        ( 0.46, 1.32, 1.77, 0.29, 0.03),  # Tight tucked flank
        ( 0.84, 1.22, 1.82, 0.44, 0.04),  # Muscular pelvic crest & haunches
        ( 1.18, 1.16, 1.76, 0.46, 0.03),  # Sculpted rump
        ( 1.44, 1.24, 1.56, 0.24, 0.02),  # Tail base taper
    ]
    segs_t = 28
    torso_rings = []
    for (sy, zb, zt, rx, sridge) in anatomy_slices:
        zc = 0.5 * (zb + zt)
        rz = 0.5 * (zt - zb)
        ring = []
        for si in range(segs_t):
            ang = 2.0 * math.pi * si / segs_t
            ca, sa = math.cos(ang), math.sin(ang)
            # Subtle keel on sternum/chest and dorsal spine ridge on back
            x = ca * rx * (1.0 + 0.08 * math.sin(ang))
            z = zc + sa * rz + (sridge if sa > 0.7 else 0.0)
            ring.append(bm.verts.new(Vector((x, sy, z))))
        torso_rings.append(ring)
    t_faces = []
    for ri in range(len(torso_rings) - 1):
        r0, r1 = torso_rings[ri], torso_rings[ri + 1]
        for si in range(segs_t):
            s2 = (si + 1) % segs_t
            t_faces.append(bm.faces.new((r0[si], r0[s2], r1[s2], r1[si])))
    c_f = bm.verts.new(Vector((0.0, -1.42, 1.54)))
    c_b = bm.verts.new(Vector((0.0,  1.50, 1.40)))
    for si in range(segs_t):
        s2 = (si + 1) % segs_t
        t_faces.append(bm.faces.new((torso_rings[0][s2], torso_rings[0][si], c_f)))
        t_faces.append(bm.faces.new((torso_rings[-1][si], torso_rings[-1][s2], c_b)))
    _tag_faces(t_faces, MAT_MARBLE, smooth=True)

    # Sculpted muscular shoulder blades (scapulae) & gilded Anunnaki waist harness
    for side in (-1.0, 1.0):
        bm_add_sphere(bm, (side * 0.44, -0.86, 1.58), 0.30, segs=16, rings=12, scale=(0.68, 1.15, 1.18), mat_idx=MAT_MARBLE)
    bm_add_ring(bm, (0.0, 0.25, 1.54), 0.32, 0.055, 0.065, segs=28, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE, notches=12)

    # Faceted frosted crystal dorsal armor plates & gilded bronze spine crest
    for ty, tz, sc in ((-0.82, 1.98, 1.0), (-0.34, 1.88, 0.90), (0.18, 1.82, 0.78), (0.76, 1.84, 0.88)):
        bm_add_box(bm, (0.0, ty, tz), (0.44 * sc, 0.40 * sc, 0.14 * sc),
                   mat_idx=MAT_PRISM, rot_euler=(0.10, 0.0, 0.0), bevel=0.035, bevel_segs=2, smooth=False)
        bm_add_crystal_prism(bm, (0.0, ty, tz + 0.05), (0.0, 0.35, 1.0), 0.26 * sc, 0.055 * sc, sides=6, mat_idx=MAT_BRONZE)

    # Anunnaki Gilded Pectoral Collar & Radiant Faceted Crystal Heart Medallion
    bm_add_lathe(bm, [
        (0.50, 0.0), (0.56, 0.10), (0.46, 0.28), (0.32, 0.42)
    ], segs=24, center=(0.0, -1.16, 1.48), rot_euler=(-0.58, 0.0, 0.0), mat_idx=MAT_BRONZE, flute_amp=0.02, flute_freq=12)
    bm_add_icosphere(bm, (0.0, -1.56, 1.50), 0.19, subdiv=2, scale=(1.0, 0.55, 1.25), mat_idx=MAT_PRISM, smooth=False)
    bm_add_ring(bm, (0.0, -1.60, 1.50), 0.22, 0.045, 0.05, segs=24, rot_euler=(math.pi * 0.42, 0.0, 0.0), mat_idx=MAT_GOLD_GLOW)

    # 2. Four Articulated Muscular Leonine Legs + Razor Crystal Claws (Left planted, Right heroically raised!)
    # Left Foreleg (muscular elbow angle -> forearm -> planted paw)
    l_fore = eval_cubic_bezier((-0.46, -0.88, 1.42), (-0.54, -0.78, 0.86), (-0.48, -1.24, 0.38), (-0.46, -1.58, 0.12), steps=14)
    bm_sweep_tube(bm, l_fore, [0.24 - 0.11 * (k / 14.0) for k in range(15)], segs=14, mat_idx=MAT_MARBLE, smooth=True)
    bm_add_ring(bm, l_fore[10], 0.15, 0.055, 0.13, segs=18, rot_euler=(0.35, 0, 0), mat_idx=MAT_BRONZE)
    bm_add_sphere(bm, (-0.46, -1.66, 0.11), 0.19, segs=14, rings=10, scale=(0.95, 1.38, 0.62), mat_idx=MAT_MARBLE)
    for ci in (-1.5, -0.5, 0.5, 1.5):
        bm_add_crystal_prism(bm, (-0.46 + ci * 0.075, -1.82, 0.08), (ci * 0.08, -1.0, -0.25), 0.22, 0.036, sides=5, mat_idx=MAT_PRISM)

    # Right Foreleg (raised in majestic striking/guarding pose!)
    r_fore = eval_cubic_bezier((0.46, -0.88, 1.42), (0.60, -1.16, 1.14), (0.56, -1.72, 1.00), (0.48, -1.96, 0.72), steps=14)
    bm_sweep_tube(bm, r_fore, [0.24 - 0.11 * (k / 14.0) for k in range(15)], segs=14, mat_idx=MAT_MARBLE, smooth=True)
    bm_add_ring(bm, r_fore[10], 0.145, 0.05, 0.12, segs=18, rot_euler=(0.85, 0, 0), mat_idx=MAT_BRONZE)
    bm_add_sphere(bm, (0.48, -1.98, 0.70), 0.18, segs=14, rings=10, scale=(0.95, 1.25, 0.68), mat_idx=MAT_MARBLE)
    for ci in (-1.5, -0.5, 0.5, 1.5):
        bm_add_crystal_prism(bm, (0.48 + ci * 0.072, -2.10, 0.66), (ci * 0.10, -0.85, -0.55), 0.26, 0.038, sides=5, mat_idx=MAT_PRISM)

    # Left & Right Muscular Hindquarters & Articulated Hock Legs (both grounded solidly at Z = 0.0)
    for side in (-1.0, 1.0):
        bm_add_sphere(bm, (side * 0.44, 0.94, 1.32), 0.36, segs=16, rings=12, scale=(0.72, 1.22, 1.24), mat_idx=MAT_MARBLE)
        h_pts = eval_cubic_bezier(
            (side * 0.44, 0.94, 1.16),
            (side * 0.50, 1.44, 0.72),
            (side * 0.48, 1.32, 0.32),
            (side * 0.46, 0.98, 0.11),
            steps=14
        )
        bm_sweep_tube(bm, h_pts, [0.22 - 0.10 * (k / 14.0) for k in range(15)], segs=14, mat_idx=MAT_MARBLE, smooth=True)
        bm_add_ring(bm, h_pts[10], 0.145, 0.05, 0.12, segs=16, rot_euler=(-0.3, 0, 0), mat_idx=MAT_BRONZE)
        bm_add_sphere(bm, (side * 0.46, 0.90, 0.10), 0.18, segs=14, rings=10, scale=(0.95, 1.35, 0.60), mat_idx=MAT_MARBLE)
        for ci in (-1.5, -0.5, 0.5, 1.5):
            bm_add_crystal_prism(bm, (side * 0.46 + ci * 0.07, 0.72, 0.08), (ci * 0.06, -1.0, -0.2), 0.20, 0.034, sides=5, mat_idx=MAT_PRISM)

    # 3. Sinuous Armored Feline Tail Sweeping Back & Curling Upward into a Faceted Crystal Spear
    tail_pts = eval_cubic_bezier((0.0, 1.44, 1.38), (0.0, 2.08, 1.12), (0.28, 2.28, 1.72), (0.12, 2.00, 2.34), steps=18)
    tail_rads = [0.105 * (1.0 - 0.62 * (k / 18.0)) for k in range(19)]
    bm_sweep_tube(bm, tail_pts, tail_rads, segs=10, mat_idx=MAT_BRONZE, rib_amp=0.12, rib_freq=6, smooth=True)
    bm_add_crystal_prism(bm, tail_pts[-1], (-0.25, -0.45, 0.9), 0.42, 0.09, sides=6, mat_idx=MAT_PRISM)

    # 4. Soaring Cathedral-Angel Fan Wings — Dual-Tier 12+7 Broad Stained-Glass & Gold Blades per Side!
    for side in (-1.0, 1.0):
        w_root = Vector((side * 0.44, -0.55, 1.82))
        spar_pts = eval_cubic_bezier(
            w_root,
            w_root + Vector((side * 0.58, -0.05, 0.95)),
            w_root + Vector((side * 1.18, 0.42, 1.68)),
            w_root + Vector((side * 1.62, 1.05, 1.88)),
            steps=14
        )
        bm_sweep_tube(bm, spar_pts, [0.12 * (1.0 - 0.55 * (k / 14.0)) for k in range(15)],
                      segs=10, mat_idx=MAT_BRONZE, smooth=True)
        for fi in range(12):
            t = fi / 11.0
            orig = spar_pts[int(1 + t * 12)]
            f_len = 0.95 + 0.85 * math.sin(t * math.pi * 0.85)
            f_dir = Vector((side * (0.36 + 0.48 * t), 0.72 + 0.20 * t, 0.62 - 0.75 * t)).normalized()
            f_up = Vector((-side * 0.30, 0.12, 0.94)).normalized()
            bm_add_stained_wing_feather(bm, orig, f_dir, f_up, f_len, 0.18, 0.042,
                                        mat_frame=MAT_BRONZE, mat_vane=MAT_PRISM if fi % 3 != 1 else MAT_BLACK_GLASS)
        for fi in range(7):
            t = fi / 6.0
            orig = spar_pts[int(1 + t * 9)] + Vector((0, 0.05, -0.14))
            f_len = 0.62 + 0.34 * math.sin(t * math.pi)
            f_dir = Vector((side * (0.28 + 0.34 * t), 0.84, 0.25 - 0.58 * t)).normalized()
            f_up = Vector((-side * 0.25, 0.10, 0.96)).normalized()
            bm_add_stained_wing_feather(bm, orig, f_dir, f_up, f_len, 0.14, 0.034,
                                        mat_frame=MAT_BRONZE, mat_vane=MAT_PRISM)

    # 5. Regal Sphinx Neck & OPEN EXPOSED SERENE ALABASTER FACE + Classic Swept-Back Nemes + Solar Halo!
    neck_pts = eval_cubic_bezier((0.0, -1.16, 1.76), (0.0, -1.32, 2.08), (0.0, -1.42, 2.34), (0.0, -1.48, 2.56), steps=10)
    bm_sweep_tube(bm, neck_pts, [0.28 - 0.08 * (k / 10.0) for k in range(11)], segs=18, mat_idx=MAT_PORCELAIN, smooth=True)

    # Sculpted noble alabaster sphinx face (completely unobstructed in front & 3/4 views!)
    hc = Vector((0.0, -1.52, 2.68))
    bm_add_sphere(bm, hc, 0.25, segs=24, rings=16, scale=(0.86, 0.96, 1.18), mat_idx=MAT_PORCELAIN)
    # Refined jawline, noble cheekbones, sculpted nose bridge & serene lips facing -Y
    bm_add_sphere(bm, hc + Vector((0, -0.13, -0.16)), 0.12, segs=14, rings=10, scale=(0.76, 0.92, 1.05), mat_idx=MAT_PORCELAIN)
    for side in (-1.0, 1.0):
        bm_add_sphere(bm, hc + Vector((side * 0.125, -0.14, -0.02)), 0.075, segs=12, rings=8, scale=(0.9, 0.85, 0.9), mat_idx=MAT_PORCELAIN)
    bm_add_box(bm, hc + Vector((0, -0.235, -0.01)), (0.044, 0.085, 0.125), mat_idx=MAT_PORCELAIN, rot_euler=(-0.12, 0, 0), bevel=0.015)
    bm_add_sphere(bm, hc + Vector((0, -0.215, -0.115)), 0.042, segs=12, rings=8, scale=(1.55, 0.65, 0.55), mat_idx=MAT_PORCELAIN)

    # Sleek Brushed-Gold Monastic Blindfold cleanly wrapping the eyes + Glowing Third Eye on brow
    bm_add_lathe(bm, [
        (0.225, -0.044), (0.240, -0.036), (0.240, 0.036), (0.225, 0.044)
    ], segs=28, center=hc + Vector((0, -0.02, 0.048)), scale_xy=(0.90, 1.04), mat_idx=MAT_BRONZE)
    bm_add_icosphere(bm, hc + Vector((0, -0.245, 0.14)), 0.068, subdiv=1, scale=(0.72, 0.55, 1.25), mat_idx=MAT_GOLD_GLOW, smooth=False)
    bm_add_ring(bm, hc + Vector((0, -0.245, 0.14)), 0.086, 0.020, 0.024, segs=18, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE)

    # Classic Open Anunnaki-Egyptian Nemes Headdress (swept cleanly BEHIND the cheekbones & ears — never covering the face!)
    nemes_pts = eval_cubic_bezier(
        hc + Vector((0.0, 0.04, 0.22)),
        hc + Vector((0.0, 0.22, 0.28)),
        hc + Vector((0.0, 0.42, 0.12)),
        hc + Vector((0.0, 0.48, -0.24)),
        steps=12
    )
    bm_sweep_tube(bm, nemes_pts, [0.22, 0.30, 0.34, 0.35, 0.34, 0.31, 0.28, 0.25, 0.22, 0.18, 0.15, 0.11, 0.07],
                  segs=18, mat_idx=MAT_MARBLE, aspect=(1.15, 0.84), rib_amp=0.04, rib_freq=10, smooth=False)
    # Gilded brow diadem framing the open forehead + striped Nemes lappets curving cleanly BEHIND the jaw onto the shoulders!
    bm_add_ring(bm, hc + Vector((0, 0.02, 0.17)), 0.255, 0.040, 0.044, segs=28, rot_euler=(0.24, 0, 0), mat_idx=MAT_BRONZE, notches=12)
    for side in (-1.0, 1.0):
        lap_pts = eval_cubic_bezier(
            hc + Vector((side * 0.24, 0.06, 0.16)),
            hc + Vector((side * 0.36, 0.10, -0.14)),
            hc + Vector((side * 0.34, 0.04, -0.50)),
            hc + Vector((side * 0.28, -0.06, -0.82)),
            steps=12
        )
        bm_sweep_tube(bm, lap_pts, [0.105 - 0.03 * (k / 12.0) for k in range(13)],
                      segs=8, mat_idx=MAT_BRONZE, aspect=(1.35, 0.42), smooth=False)

    # Crown uraeus prism spire + Floating Prophetic Solar Halo framed cleanly BEHIND the head!
    bm_add_crystal_prism(bm, hc + Vector((0, -0.10, 0.26)), (0, -0.15, 1.0), 0.34, 0.062, sides=6, mat_idx=MAT_PRISM)
    halo_pos = hc + Vector((0.0, 0.28, 0.26))
    bm_add_ring(bm, halo_pos, 0.66, 0.055, 0.045, segs=40, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, halo_pos, 0.48, 0.035, 0.035, segs=32, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_GOLD_GLOW)
    for si in range(12):
        a = 2.0 * math.pi * si / 12
        p_s = halo_pos + Vector((math.cos(a) * 0.67, 0.0, math.sin(a) * 0.67))
        bm_add_crystal_prism(bm, p_s, (math.cos(a), 0.0, math.sin(a)), 0.19 if si % 2 == 0 else 0.11,
                             0.028, sides=4, mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Bosses/boss_miragem_oracle_sphinx.fbx",
        target_dims=(3.4, 3.45, 4.4), uv_tile=1.0, is_interactable=False
    )


def _add_sculpted_hand(bm, wrist_pos, palm_dir, up_dir, scale=1.0, mat_idx=MAT_PORCELAIN):
    """Articulated sculpted human palm + 4 curled fingers + thumb."""
    d = Vector(palm_dir).normalized()
    u = Vector(up_dir)
    u = (u - d * u.dot(d)).normalized() if (u - d * u.dot(d)).length > 1e-5 else Vector((0, 0, 1))
    s = d.cross(u).normalized()
    p = Vector(wrist_pos)
    bm_add_sphere(bm, p + d * (0.035 * scale), 0.036 * scale, segs=10, rings=8, scale=(1.1, 1.1, 0.72), mat_idx=mat_idx)
    for fi, off_s in enumerate((-0.024, -0.008, 0.008, 0.022)):
        flen = (0.052 if fi in (1, 2) else 0.044) * scale
        f0 = p + d * (0.058 * scale) + s * (off_s * scale)
        f1 = f0 + d * (flen * 0.65) - u * (flen * 0.35)
        f2 = f1 + d * (flen * 0.35) - u * (flen * 0.55)
        bm_sweep_tube(bm, [f0, f1, f2], [0.009 * scale, 0.0075 * scale, 0.0055 * scale], segs=6, mat_idx=mat_idx)
    # Thumb
    t0 = p + d * (0.032 * scale) + s * (-0.030 * scale)
    t1 = t0 + d * (0.032 * scale) + s * (-0.014 * scale) - u * (0.012 * scale)
    bm_sweep_tube(bm, [t0, t1], [0.010 * scale, 0.007 * scale], segs=6, mat_idx=mat_idx)


def build_npc_novico_elien():
    """F5-17 · NPC Dilema [F]: Novico Cego Elien (1.0 x 1.76 x 1.0 m) — Sculpted anatomy, deep cloth pleats & Astrolabe Staff."""
    bm = new_bm()

    # 1. Detailed Strapped Monastic Sandals & Ankles grounded at Z = 0.0
    for side in (-1.0, 1.0):
        fx = side * 0.11
        bm_add_box(bm, (fx, -0.04, 0.018), (0.088, 0.21, 0.028), mat_idx=MAT_BRONZE, bevel=0.008)
        bm_add_sphere(bm, (fx, -0.045, 0.048), 0.052, segs=12, rings=8, scale=(0.82, 1.65, 0.68), mat_idx=MAT_PORCELAIN)
        bm_add_ring(bm, (fx, -0.06, 0.055), 0.046, 0.014, 0.012, segs=14, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE)
        bm_add_prism_poly(bm, (fx, 0.0, 0.11), 0.042, 0.044, 0.14, sides=12, mat_idx=MAT_PORCELAIN, smooth=True)

    # 2. Deeply Pleated Flowing Monastic Robe Skirt (high-relief organic pleats + flowing rear train, Z = 0.06..1.00!)
    bm_add_draped_robe(bm, 0.06, 1.00, 0.30, 0.148, folds=16, fold_depth=0.038,
                       segs=64, rings_n=18, sway_y=0.055, mat_idx=MAT_LINEN, scale_xy=(0.98, 0.88), trim_mat=MAT_BRONZE)
    # Sculpted overlapping outer cloak split panels cascading over left & right thighs with deep motion folds
    for side in (-1.0, 1.0):
        for fi in range(3):
            ang = (side * (0.45 + fi * 0.42)) - math.pi * 0.5
            ca, sa = math.cos(ang), math.sin(ang)
            pl = eval_cubic_bezier(
                (ca * 0.155, sa * 0.14, 0.98),
                (ca * 0.23,  sa * 0.20, 0.66),
                (ca * 0.29,  sa * 0.25, 0.34),
                (ca * 0.33,  sa * 0.29 + 0.04, 0.08),
                steps=12
            )
            bm_sweep_tube(bm, pl, [0.032 + 0.020 * (k / 12.0) for k in range(13)],
                          segs=8, mat_idx=MAT_LINEN, aspect=(1.4, 0.55), smooth=True)

    # Embroidered front ceremonial stole hanging smoothly from waist sash to hem
    stole_pts = eval_cubic_bezier((0, -0.148, 0.99), (0, -0.205, 0.68), (0, -0.26, 0.38), (0, -0.295, 0.11), steps=14)
    bm_sweep_tube(bm, stole_pts, [0.058 + 0.022 * (k / 14.0) for k in range(15)],
                  segs=8, mat_idx=MAT_BRONZE, aspect=(1.6, 0.20), smooth=False)

    # 3. Sculpted Human Torso, Sloped Natural Shoulders & Draped Monastic Stole (ZERO stiff cone capelet!)
    bm_add_lathe(bm, [
        (0.145, 0.98), (0.152, 1.08), (0.188, 1.24), (0.202, 1.37), (0.165, 1.43), (0.072, 1.47)
    ], segs=32, scale_xy=(1.08, 0.72), mat_idx=MAT_LINEN, flute_amp=0.010, flute_freq=10)
    # Anatomical sloped human shoulders + collar clavicle molding
    for side in (-1.0, 1.0):
        bm_add_sphere(bm, (side * 0.20, 0.0, 1.375), 0.078, segs=14, rings=10, scale=(1.12, 0.88, 0.86), mat_idx=MAT_LINEN)
        # Flowing draped monastic shoulder stole/scarf hugging each shoulder cleanly down chest & back!
        sh_stole = eval_cubic_bezier(
            (side * 0.085, -0.155, 1.02),
            (side * 0.145, -0.145, 1.28),
            (side * 0.155,  0.02,  1.45),
            (side * 0.125,  0.19,  1.05),
            steps=16
        )
        bm_sweep_tube(bm, sh_stole, 0.056, segs=8, mat_idx=MAT_LINEN, aspect=(1.55, 0.28), smooth=True)
        # Gold edge embroidery along stole
        bm_sweep_tube(bm, [p + Vector((side * 0.04, -0.01, 0.005)) for p in sh_stole], 0.012, segs=6, mat_idx=MAT_BRONZE)

    # Knotted gilded waist sash + flowing cord tassels + glowing prophetic rosary loop
    bm_add_ring(bm, (0, 0, 0.995), 0.162, 0.036, 0.048, segs=28, mat_idx=MAT_BRONZE, notches=12)
    rosary_pts = eval_cubic_bezier((-0.13, -0.10, 0.97), (-0.22, -0.15, 0.76), (-0.18, -0.17, 0.56), (-0.08, -0.19, 0.66), steps=14)
    bm_sweep_tube(bm, rosary_pts, 0.007, segs=6, mat_idx=MAT_BRONZE)
    for k in range(1, 14):
        bm_add_sphere(bm, rosary_pts[k], 0.017 if k % 3 == 0 else 0.012, segs=8, rings=6,
                      mat_idx=MAT_PRISM if k % 3 == 0 else MAT_BRONZE)
    # Soft folded back hood draped behind neck
    bm_add_sphere(bm, (0.0, 0.13, 1.40), 0.115, segs=16, rings=10, scale=(1.22, 0.72, 0.62), mat_idx=MAT_LINEN)
    bm_add_ring(bm, (0.0, 0.0, 1.455), 0.082, 0.016, 0.018, segs=22, mat_idx=MAT_BRONZE)

    # 4. Anatomically Tapered Draped Sleeves & Articulated Sculpted Hands
    # Left arm bent naturally across solar plexus
    l_arm = eval_cubic_bezier((-0.21, 0.0, 1.37), (-0.28, -0.03, 1.18), (-0.23, -0.16, 1.07), (-0.09, -0.20, 1.11), steps=14)
    bm_sweep_tube(bm, l_arm, [0.060, 0.058, 0.056, 0.058, 0.062, 0.065, 0.066, 0.064, 0.060, 0.056, 0.050, 0.042, 0.035, 0.032, 0.028],
                  segs=12, mat_idx=MAT_LINEN, rib_amp=0.06, rib_freq=5, smooth=True)
    bm_add_ring(bm, l_arm[-2], 0.038, 0.012, 0.015, segs=14, rot_euler=(0, math.pi * 0.45, 0.3), mat_idx=MAT_BRONZE)
    _add_sculpted_hand(bm, l_arm[-1], (0.85, -0.2, 0.15), (0, 0, 1), scale=0.95)

    # Right arm extending gracefully to grip the Glass Astrolabe Staff
    r_arm = eval_cubic_bezier((0.21, 0.0, 1.37), (0.29, -0.02, 1.20), (0.34, -0.11, 1.08), (0.38, -0.16, 1.06), steps=14)
    bm_sweep_tube(bm, r_arm, [0.060, 0.058, 0.056, 0.058, 0.062, 0.064, 0.064, 0.060, 0.056, 0.052, 0.046, 0.040, 0.034, 0.030, 0.028],
                  segs=12, mat_idx=MAT_LINEN, rib_amp=0.06, rib_freq=5, smooth=True)
    bm_add_ring(bm, r_arm[-2], 0.036, 0.012, 0.015, segs=14, rot_euler=(0.3, 0.5, 0), mat_idx=MAT_BRONZE)
    _add_sculpted_hand(bm, r_arm[-1], (0.45, -0.85, -0.1), (0, 0, 1), scale=0.95)

    # 5. Sculpted Human Head, Defined Jaw/Nose/Lips, Swept Hair Locks & Blindfold (Z = 1.45..1.74)
    bm_add_prism_poly(bm, (0, 0, 1.50), 0.052, 0.048, 0.10, sides=16, mat_idx=MAT_PORCELAIN, smooth=True)
    hc = Vector((0.0, -0.01, 1.625))
    # Cranium + defined tapered jaw & chin + cheekbones + nose + sculpted lips + ears
    bm_add_sphere(bm, hc + Vector((0, 0.008, 0.015)), 0.104, segs=22, rings=16, scale=(0.86, 0.96, 1.06), mat_idx=MAT_PORCELAIN)
    bm_add_sphere(bm, hc + Vector((0, -0.038, -0.058)), 0.068, segs=16, rings=12, scale=(0.82, 0.95, 1.04), mat_idx=MAT_PORCELAIN)
    bm_add_box(bm, hc + Vector((0, -0.102, -0.012)), (0.022, 0.038, 0.048), mat_idx=MAT_PORCELAIN, rot_euler=(-0.14, 0, 0), bevel=0.006)
    bm_add_sphere(bm, hc + Vector((0, -0.092, -0.055)), 0.022, segs=10, rings=8, scale=(1.5, 0.6, 0.55), mat_idx=MAT_PORCELAIN)
    for side in (-1.0, 1.0):
        bm_add_sphere(bm, hc + Vector((side * 0.092, 0.0, -0.01)), 0.024, segs=10, rings=8, scale=(0.45, 0.85, 1.35), mat_idx=MAT_PORCELAIN)

    # Layered swept hair locks under a golden monastic circlet (zero smooth egg cap!)
    for hi in range(11):
        ha = -math.pi * 0.55 + (hi / 10.0) * math.pi * 1.10
        hx, hy = math.sin(ha) * 0.085, math.cos(ha) * 0.085
        h_pts = eval_cubic_bezier(
            hc + Vector((hx * 0.3, -0.04, 0.11)),
            hc + Vector((hx * 1.05, hy * 0.9 + 0.02, 0.09)),
            hc + Vector((hx * 1.15, hy * 1.15 + 0.04, 0.01)),
            hc + Vector((hx * 0.95, hy * 1.10 + 0.06, -0.09)),
            steps=8
        )
        bm_sweep_tube(bm, h_pts, [0.024, 0.028, 0.030, 0.028, 0.026, 0.022, 0.018, 0.014, 0.008], segs=6, mat_idx=MAT_SAND, smooth=True)
    bm_add_ring(bm, hc + Vector((0, 0.0, 0.068)), 0.098, 0.010, 0.012, segs=24, rot_euler=(0.14, 0, 0), mat_idx=MAT_BRONZE)

    # White silk blindfold wrapped cleanly across eyes + golden eye brooch + ribbon tails + psychic filaments
    bm_add_lathe(bm, [
        (0.096, -0.026), (0.106, -0.022), (0.106, 0.022), (0.096, 0.026)
    ], segs=28, center=hc + Vector((0, -0.005, 0.014)), scale_xy=(0.94, 1.04), mat_idx=MAT_LINEN)
    bm_add_ring(bm, hc + Vector((0, -0.108, 0.014)), 0.026, 0.007, 0.009, segs=16, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE)
    bm_add_icosphere(bm, hc + Vector((0, -0.112, 0.014)), 0.015, subdiv=1, scale=(1.0, 0.5, 1.2), mat_idx=MAT_PRISM, smooth=False)
    for side in (-1.0, 1.0):
        rb = eval_cubic_bezier(hc + Vector((side * 0.03, 0.10, 0.0)), hc + Vector((side * 0.08, 0.17, -0.08)),
                               hc + Vector((side * 0.12, 0.21, -0.22)), hc + Vector((side * 0.09, 0.24, -0.34)), steps=10)
        bm_sweep_tube(bm, rb, 0.019, segs=6, mat_idx=MAT_LINEN, aspect=(1.4, 0.25))
        fil = eval_cubic_bezier(hc + Vector((side * 0.09, -0.04, 0.02)), hc + Vector((side * 0.18, 0.02, 0.08)),
                                hc + Vector((side * 0.21, 0.10, 0.04)), hc + Vector((side * 0.15, 0.16, 0.14)), steps=10)
        bm_sweep_tube(bm, fil, [0.009 * (1.0 - 0.6 * (k / 10.0)) for k in range(11)], segs=6, mat_idx=MAT_CARAPACE)

    # 6. Signature Glass-Astrolabe Staff (Z = 0.0..1.76 in right hand!)
    sx, sy = 0.41, -0.18
    bm_add_lathe(bm, [
        (0.012, 0.0), (0.026, 0.08), (0.022, 0.65), (0.030, 0.98), (0.022, 1.12), (0.026, 1.40), (0.048, 1.46)
    ], segs=16, center=(sx, sy, 0.0), mat_idx=MAT_BRONZE, flute_amp=0.003, flute_freq=8)
    orb_c = Vector((sx, sy, 1.60))
    bm_add_icosphere(bm, orb_c, 0.056, subdiv=2, mat_idx=MAT_PRISM, smooth=False)
    bm_add_ring(bm, orb_c, 0.135, 0.016, 0.014, segs=28, rot_euler=(math.pi * 0.5, 0.0, 0.0), mat_idx=MAT_BRONZE, notches=8)
    bm_add_ring(bm, orb_c, 0.112, 0.013, 0.012, segs=24, rot_euler=(0.45, 0.65, 0.2), mat_idx=MAT_GOLD_GLOW)
    bm_add_ring(bm, orb_c, 0.090, 0.011, 0.010, segs=20, rot_euler=(-0.55, 0.35, 0.8), mat_idx=MAT_BRONZE)
    bm_add_crystal_prism(bm, orb_c + Vector((0, 0, 0.135)), (0, 0, 1), 0.065, 0.018, sides=6, mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "NPCs/npc_miragem_novico_elien.fbx",
        target_dims=(1.0, 1.76, 1.0), uv_tile=0.55, is_interactable=True
    )


def build_npc_monk_novice():
    """F5-21 · NPC Monge: Novico Silencioso (0.95 x 1.74 x 0.95 m) — Deep pleated robes & TRUE HOLLOW hooded cavity."""
    bm = new_bm()

    # 1. Grounded Monastic Boots at Z = 0.0
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 0.10, -0.04, 0.02), (0.085, 0.20, 0.032), mat_idx=MAT_BLACK_GLASS, bevel=0.008)
        bm_add_sphere(bm, (side * 0.10, -0.03, 0.055), 0.062, segs=12, rings=8, scale=(0.82, 1.55, 0.72), mat_idx=MAT_BLACK_GLASS)

    # 2. Deeply Pleated Flowing Alabaster Monastic Robe + Sloped Natural Shoulders (ZERO stiff lampshade cone!)
    bm_add_draped_robe(bm, 0.05, 1.02, 0.31, 0.158, folds=16, fold_depth=0.040,
                       segs=64, rings_n=18, sway_y=0.045, mat_idx=MAT_LINEN, scale_xy=(0.98, 0.88), trim_mat=MAT_BRONZE)
    # Sculpted vertical mantle folds cascading down sides
    for side in (-1.0, 1.0):
        for fi in range(2):
            ang = side * (0.65 + fi * 0.55) - math.pi * 0.5
            ca, sa = math.cos(ang), math.sin(ang)
            pl = eval_cubic_bezier((ca * 0.16, sa * 0.14, 1.00), (ca * 0.24, sa * 0.21, 0.66),
                                   (ca * 0.29, sa * 0.26, 0.34), (ca * 0.33, sa * 0.30, 0.07), steps=12)
            bm_sweep_tube(bm, pl, [0.030 + 0.022 * (k / 12.0) for k in range(13)],
                          segs=8, mat_idx=MAT_LINEN, aspect=(1.35, 0.55), smooth=True)

    # Anatomical upper torso & naturally sloped shoulders (NO stiff wide lampshade!)
    bm_add_lathe(bm, [
        (0.158, 1.00), (0.172, 1.14), (0.205, 1.28), (0.208, 1.38), (0.162, 1.44), (0.102, 1.48)
    ], segs=32, scale_xy=(1.05, 0.76), mat_idx=MAT_LINEN, flute_amp=0.012, flute_freq=10)
    for side in (-1.0, 1.0):
        bm_add_sphere(bm, (side * 0.205, 0.0, 1.375), 0.080, segs=14, rings=10, scale=(1.12, 0.86, 0.85), mat_idx=MAT_LINEN)

    # Sculpted Gilded-Bronze Scapular Tabard (front & back vertical embroidered panels) + waist cincture cords
    for y_dir in (-1.0, 1.0):
        pts = eval_cubic_bezier((0, y_dir * 0.165, 1.42), (0, y_dir * 0.215, 1.02),
                                (0, y_dir * 0.255, 0.56), (0, y_dir * 0.29, 0.10), steps=14)
        bm_sweep_tube(bm, pts, 0.056, segs=8, mat_idx=MAT_BRONZE, aspect=(1.6, 0.18), smooth=False)
    bm_add_ring(bm, (0, 0, 1.015), 0.172, 0.034, 0.044, segs=28, mat_idx=MAT_BRONZE, notches=12)
    # Hanging knotted waist cords
    for side in (-1.0, 1.0):
        cd = eval_cubic_bezier((side * 0.07, -0.175, 1.00), (side * 0.11, -0.21, 0.78),
                               (side * 0.12, -0.24, 0.58), (side * 0.10, -0.26, 0.42), steps=10)
        bm_sweep_tube(bm, cd, 0.010, segs=6, mat_idx=MAT_BRONZE)
        bm_add_crystal_prism(bm, cd[-1], (0, 0, -1), 0.05, 0.016, sides=6, mat_idx=MAT_GOLD_GLOW)

    # 3. TRUE HOLLOW DEEP CATHEDRAL HOOD WITH AUTHENTIC SHADOW CAVITY & SCULPTED LOWER FACE!
    hc = Vector((0.0, -0.01, 1.565))
    # Recessed dark shadow cavity sphere inside hood + sculpted alabaster lower face (chin, lips, nose tip emerging from shadow!)
    bm_add_sphere(bm, hc + Vector((0, 0.015, 0.01)), 0.102, segs=18, rings=12, scale=(0.86, 0.94, 1.12), mat_idx=MAT_BLACK_GLASS)
    bm_add_sphere(bm, hc + Vector((0, -0.035, -0.048)), 0.068, segs=14, rings=10, scale=(0.80, 0.95, 0.98), mat_idx=MAT_PORCELAIN)
    bm_add_box(bm, hc + Vector((0, -0.095, -0.025)), (0.022, 0.034, 0.040), mat_idx=MAT_PORCELAIN, rot_euler=(-0.15, 0, 0), bevel=0.006)
    bm_add_sphere(bm, hc + Vector((0, -0.086, -0.062)), 0.020, segs=10, rings=6, scale=(1.4, 0.6, 0.55), mat_idx=MAT_PORCELAIN)

    # Hollow pointed open-front Cathedral Hood built from arched outer & inner horseshoe cowl ribs (GENUINE deep brow overhang!)
    hood_y_slices = [
        (-0.155, 1.565, 0.132, 0.165, 0.024, True),   # Deep pointed overhanging front brow lip!
        (-0.085, 1.575, 0.145, 0.175, 0.026, False),
        ( 0.005, 1.585, 0.152, 0.178, 0.026, False),
        ( 0.095, 1.575, 0.138, 0.162, 0.026, False),
        ( 0.175, 1.545, 0.102, 0.125, 0.024, False),
        ( 0.245, 1.495, 0.048, 0.064, 0.020, False),  # Pointed cowl tail tapering down back!
    ]
    n_u = 18
    outer_rings = []
    inner_rings = []
    for (hy, hz, rx, rz, thick, is_front) in hood_y_slices:
        o_r, i_r = [], []
        for ui in range(n_u):
            # Horseshoe arch from -130 deg (left jaw) over top (0 deg) to +130 deg (right jaw)
            a = -math.radians(126) + (ui / (n_u - 1)) * math.radians(252)
            # Pointed cathedral gable peak at top (a ~ 0)
            peak = 0.034 * (math.cos(a) ** 4) if math.cos(a) > 0 else 0.0
            sx = math.sin(a)
            cz = math.cos(a)
            o_r.append(bm.verts.new(Vector((sx * rx, hy, hz + cz * rz + peak))))
            i_r.append(bm.verts.new(Vector((sx * max(0.02, rx - thick), hy + 0.01, hz + cz * max(0.02, rz - thick) + peak * 0.6))))
        outer_rings.append(o_r)
        inner_rings.append(i_r)
    h_out_faces, h_in_faces, h_trim_faces = [], [], []
    for si in range(len(outer_rings) - 1):
        for ui in range(n_u - 1):
            h_out_faces.append(bm.faces.new((outer_rings[si][ui], outer_rings[si + 1][ui], outer_rings[si + 1][ui + 1], outer_rings[si][ui + 1])))
            h_in_faces.append(bm.faces.new((inner_rings[si][ui], inner_rings[si][ui + 1], inner_rings[si + 1][ui + 1], inner_rings[si + 1][ui])))
    # Front hood lip rim (gold embroidered brow border!)
    for ui in range(n_u - 1):
        h_trim_faces.append(bm.faces.new((outer_rings[0][ui], outer_rings[0][ui + 1], inner_rings[0][ui + 1], inner_rings[0][ui])))
    # Close rear tip
    tip_v = bm.verts.new(Vector((0.0, 0.275, 1.465)))
    for ui in range(n_u - 1):
        h_out_faces.append(bm.faces.new((outer_rings[-1][ui], tip_v, outer_rings[-1][ui + 1])))
    _tag_faces(h_out_faces, MAT_LINEN, smooth=True)
    _tag_faces(h_in_faces, MAT_BLACK_GLASS, smooth=True)
    _tag_faces(h_trim_faces, MAT_BRONZE, smooth=True)

    # Soft draped cowl folds wrapping smoothly around the neck/collar
    bm_add_ring(bm, (0.0, 0.0, 1.455), 0.138, 0.036, 0.034, segs=24, rot_euler=(0.14, 0, 0), mat_idx=MAT_LINEN)
    bm_add_ring(bm, (0.0, -0.01, 1.430), 0.148, 0.018, 0.018, segs=24, rot_euler=(0.14, 0, 0), mat_idx=MAT_BRONZE)

    # 4. Graceful Draped Bell Sleeves & Articulated Sculpted Hands cradling the Glowing Prayer Tablet
    for side in (-1.0, 1.0):
        a_pts = eval_cubic_bezier(
            (side * 0.21, 0.0, 1.36),
            (side * 0.26, -0.05, 1.15),
            (side * 0.21, -0.20, 1.02),
            (side * 0.115, -0.26, 1.07),
            steps=14
        )
        bm_sweep_tube(bm, a_pts, [0.060, 0.060, 0.062, 0.066, 0.072, 0.076, 0.078, 0.076, 0.072, 0.068, 0.064, 0.058, 0.050, 0.044, 0.038],
                      segs=12, mat_idx=MAT_LINEN, rib_amp=0.07, rib_freq=5, smooth=True)
        bm_add_ring(bm, a_pts[-2], 0.046, 0.014, 0.016, segs=16, rot_euler=(0, math.pi * 0.45, -side * 0.3), mat_idx=MAT_BRONZE)
        _add_sculpted_hand(bm, a_pts[-1], (-side * 0.85, -0.4, 0.15), (0, 0, 1), scale=0.95)

    # Glowing Translucent Crystal Prayer Tablet framed in brushed gold held before chest
    tab_c = Vector((0.0, -0.30, 1.09))
    bm_add_box(bm, tab_c, (0.24, 0.036, 0.32), mat_idx=MAT_BRONZE, rot_euler=(-0.22, 0, 0), bevel=0.010)
    bm_add_box(bm, tab_c + Vector((0, -0.012, 0)), (0.19, 0.024, 0.26), mat_idx=MAT_PRISM, rot_euler=(-0.22, 0, 0), bevel=0.006)
    bm_add_ring(bm, tab_c + Vector((0, -0.026, 0.02)), 0.055, 0.012, 0.012, segs=16, rot_euler=(math.pi * 0.5 - 0.22, 0, 0), mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "NPCs/npc_miragem_monk_novice.fbx",
        target_dims=(0.95, 1.74, 0.95), uv_tile=0.55, is_interactable=False
    )


def build_puzzle_chess_rook():
    """F5-18 · Enigma [F]: Torre do Destino — Xadrez da Causalidade Invertida (2.6 x 3.8 x 2.6 m)."""
    bm = new_bm()

    # 1. Stepped Octagonal White-Marble & Gold Plinth (Z = 0.0..0.68)
    z = bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (1.28, 0.24, False),
        (1.20, 0.08, True),
        (1.08, 0.26, False),
        (1.00, 0.10, True),
    ])
    # 8 carved corner bronze buttress clasps gripping the plinth
    for i in range(8):
        a = i * math.pi * 0.25 + math.pi * 0.125
        bm_add_box(bm, (math.cos(a) * 1.12, math.sin(a) * 1.12, 0.28), (0.18, 0.34, 0.42),
                   mat_idx=MAT_BRONZE, rot_euler=(0.0, 0.22, a), bevel=0.025)

    # 2. Staunton-Anunnaki Concave Black-Glass Tower Shaft (Z = 0.68..2.52)
    bm_add_lathe(bm, [
        (0.92, 0.68), (0.86, 0.86), (0.72, 1.12), (0.62, 1.56),
        (0.58, 1.98), (0.68, 2.28), (0.84, 2.46), (0.94, 2.58)
    ], segs=32, mat_idx=MAT_BLACK_GLASS, flute_amp=0.025, flute_freq=16)

    # Heavy Gilded Collars & 8 Vertical Structural Ribs + Glowing Prism Rune Channels
    bm_add_ring(bm, (0, 0, 0.90), 0.86, 0.11, 0.10, segs=32, mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, (0, 0, 2.42), 0.85, 0.12, 0.11, segs=32, mat_idx=MAT_BRONZE, notches=16)
    for i in range(8):
        a = i * math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        r_pts = [
            Vector((ca * 0.90, sa * 0.90, 0.72)),
            Vector((ca * 0.68, sa * 0.68, 1.38)),
            Vector((ca * 0.63, sa * 0.63, 1.98)),
            Vector((ca * 0.88, sa * 0.88, 2.50)),
        ]
        bm_sweep_tube(bm, r_pts, 0.055, segs=6, mat_idx=MAT_BRONZE, smooth=False)
        # Glowing turquoise-amethyst psychic rune fissure inlay between ribs
        a2 = a + math.pi * 0.125
        bm_add_crystal_prism(bm, (math.cos(a2) * 0.62, math.sin(a2) * 0.62, 1.15),
                             (0, 0, 1), 1.05, 0.052, sides=4, tip_ratio=0.18, mat_idx=MAT_PRISM)

    # 3. Crenellated Gothic Bastion Crown — 6 Sculpted Obsidian & Gold Merlons (Z = 2.56..3.32)
    bm_add_prism_poly(bm, (0, 0, 2.74), 0.94, 0.98, 0.36, sides=24, mat_idx=MAT_BLACK_GLASS, bevel=0.03)
    for i in range(6):
        a = i * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        # Beveled obsidian bastion merlon
        bm_add_box(bm, (ca * 0.82, sa * 0.82, 3.08), (0.34, 0.56, 0.46),
                   mat_idx=MAT_BLACK_GLASS, rot_euler=(0, 0, a), bevel=0.035)
        # Gold coping cap & arrow-slit prism core
        bm_add_box(bm, (ca * 0.82, sa * 0.82, 3.33), (0.38, 0.60, 0.08),
                   mat_idx=MAT_BRONZE, rot_euler=(0, 0, a), bevel=0.015)
        bm_add_crystal_prism(bm, (ca * 0.98, sa * 0.98, 2.94), (0, 0, 1), 0.28, 0.038, sides=4, mat_idx=MAT_PRISM)

    # 4. Levitating Fractured Crown Ring & Glowing Prism Keystone Core (Z = 3.25..3.80)
    bm_add_crystal_prism(bm, (0, 0, 2.86), (0, 0, 1), 0.92, 0.22, sides=6, tip_ratio=0.35, mat_idx=MAT_PRISM)
    bm_add_ring(bm, (0, 0, 3.48), 0.72, 0.095, 0.075, segs=36, rot_euler=(0.24, -0.14, 0.0), mat_idx=MAT_BRONZE, notches=12)
    bm_add_ring(bm, (0, 0, 3.56), 0.46, 0.055, 0.050, segs=28, rot_euler=(-0.32, 0.22, 0.0), mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Puzzle/puzzle_miragem_chess_rook.fbx",
        target_dims=(2.6, 3.8, 2.6), uv_tile=1.0, is_interactable=True
    )


def build_puzzle_chess_bishop():
    """F5-19 · Enigma [F]: Bispo do Espelho (2.6 x 3.9 x 2.6 m) — Cohesive Staunton-Anunnaki cleft miter with glowing prism core."""
    bm = new_bm()

    # 1. Stepped Octagonal Marble & Gold Sanctuary Base (Z = 0.0..0.68)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (1.24, 0.22, False),
        (1.14, 0.08, True),
        (1.02, 0.26, False),
        (0.92, 0.12, True),
    ])
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        bm_add_box(bm, (math.cos(a) * 1.06, math.sin(a) * 1.06, 0.30), (0.16, 0.32, 0.42),
                   mat_idx=MAT_BRONZE, rot_euler=(0, 0.22, a), bevel=0.025)

    # 2. Slender Sculpted Staunton-Anunnaki Concave Body (Z = 0.68..2.28)
    bm_add_lathe(bm, [
        (0.88, 0.68), (0.80, 0.88), (0.58, 1.18), (0.46, 1.58),
        (0.42, 1.92), (0.64, 2.10), (0.74, 2.20), (0.54, 2.30)
    ], segs=36, mat_idx=MAT_BLACK_GLASS, flute_amp=0.022, flute_freq=16)
    bm_add_ring(bm, (0, 0, 0.90), 0.82, 0.095, 0.085, segs=36, mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, (0, 0, 2.16), 0.76, 0.115, 0.095, segs=36, mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, (0, 0, 2.30), 0.56, 0.068, 0.062, segs=32, mat_idx=MAT_GOLD_GLOW)
    for i in range(6):
        a = i * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        pts = [Vector((ca * 0.84, sa * 0.84, 0.72)), Vector((ca * 0.52, sa * 0.52, 1.48)), Vector((ca * 0.72, sa * 0.72, 2.16))]
        bm_sweep_tube(bm, pts, 0.048, segs=6, mat_idx=MAT_BRONZE, smooth=False)

    # 3. COHESIVE SLEEK STAUNTON-ANUNNAKI BISHOP MITER WITH CLEAN DIAGONAL V-CLEFT REVEALING PRISM CORE!
    # Build the iconic teardrop miter directly on the central vertical axis (0, 0, Z=2.30..3.64)
    # Carve the classic diagonal Bishop's notch along plane (x * 0.72 + z * 0.70 - y * 0.25) cleanly on front-right!
    miter_prof = [
        (0.46, 2.30), (0.58, 2.46), (0.66, 2.68), (0.67, 2.90),
        (0.60, 3.12), (0.48, 3.32), (0.31, 3.49), (0.14, 3.60), (0.04, 3.66)
    ]
    segs_m = 36
    # Construct lower-back solid miter shell + upper-left miter hood separated by a razor-crisp 42-deg diagonal V-cleft!
    def _add_cleft_miter_shell(keep_above: bool):
        rings_m = []
        for (r, z) in miter_prof:
            ring = []
            for si in range(segs_m):
                a = 2.0 * math.pi * si / segs_m
                x, y = r * math.cos(a), r * math.sin(a)
                # Diagonal cleft plane: passes through (0.14, -0.05, 3.04) sloped at ~42 deg
                # Positive = front-right upper notch region; Negative = solid back/lower body
                cleft_d = (x - 0.10) * 0.68 + (-y - 0.05) * 0.25 + (z - 3.04) * 0.68
                in_slot = (-0.11 < cleft_d < 0.13) and (x > -0.18) and (y < 0.28)
                # Indent vertices smoothly inside the diagonal V-cleft without breaking silhouette cohesion!
                if in_slot:
                    r_in = r * 0.42
                    x, y = r_in * math.cos(a), r_in * math.sin(a)
                ring.append(bm.verts.new(Vector((x, y, z))))
            rings_m.append(ring)
        faces_m = []
        for ri in range(len(rings_m) - 1):
            r0, r1 = rings_m[ri], rings_m[ri + 1]
            for si in range(segs_m):
                s2 = (si + 1) % segs_m
                faces_m.append(bm.faces.new((r0[si], r0[s2], r1[s2], r1[si])))
        c_top = bm.verts.new(Vector((0.0, 0.0, 3.68)))
        for si in range(segs_m):
            s2 = (si + 1) % segs_m
            faces_m.append(bm.faces.new((rings_m[-1][si], rings_m[-1][s2], c_top)))
        _tag_faces(faces_m, MAT_BLACK_GLASS, smooth=True)

    _add_cleft_miter_shell(True)

    # Hammered gilded-bronze diagonal collar bezel framing the Bishop's cleft & 6 meridian gold ribs on miter
    bm_add_ring(bm, (0.04, -0.02, 3.04), 0.64, 0.068, 0.062, segs=36, rot_euler=(-0.18, 0.72, -0.25), mat_idx=MAT_BRONZE, notches=12)
    bm_add_ring(bm, (0.04, -0.02, 3.04), 0.56, 0.042, 0.040, segs=32, rot_euler=(-0.18, 0.72, -0.25), mat_idx=MAT_GOLD_GLOW)
    for i in range(6):
        a = i * math.pi / 3.0 + math.pi / 6.0
        ca, sa = math.cos(a), math.sin(a)
        rib = [Vector((ca * (r + 0.02), sa * (r + 0.02), z)) for (r, z) in miter_prof[:-1]] + [Vector((0, 0, 3.66))]
        bm_sweep_tube(bm, rib, 0.032, segs=6, mat_idx=MAT_BRONZE, smooth=False)

    # Radiant Faceted Turquoise-Amethyst Diamond Prism Core gleaming cleanly INSIDE the diagonal Bishop cleft!
    bm_add_icosphere(bm, (0.14, -0.10, 3.04), 0.34, subdiv=2, scale=(0.92, 0.92, 1.32), mat_idx=MAT_PRISM, smooth=False)
    bm_add_crystal_prism(bm, (0.18, -0.14, 2.86), (0.55, -0.35, 0.75), 0.52, 0.16, sides=6, tip_ratio=0.45, mat_idx=MAT_PRISM)

    # 4. Iconic Staunton Gilded Celestial Orb & Finial Spire atop the Miter Peak (Z = 3.66..3.94)
    bm_add_ring(bm, (0.0, 0.0, 3.65), 0.16, 0.045, 0.042, segs=20, mat_idx=MAT_BRONZE)
    bm_add_sphere(bm, (0.0, 0.0, 3.77), 0.125, segs=18, rings=12, mat_idx=MAT_BRONZE)
    bm_add_crystal_prism(bm, (0.0, 0.0, 3.84), (0, 0, 1), 0.24, 0.058, sides=6, mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Puzzle/puzzle_miragem_chess_bishop.fbx",
        target_dims=(2.6, 3.9, 2.6), uv_tile=1.0, is_interactable=True
    )


def build_puzzle_chess_king():
    """F5-20 · Enigma [F]: Rei Invertido — Xadrez da Causalidade Invertida (3.2 x 4.4 x 3.2 m)."""
    bm = new_bm()

    # 1. Monumental Multi-Tiered Marble & Chessboard Plinth + 4 Corner Obelisk Posts (Z = 0.0..0.78)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (1.56, 0.24, False),
        (1.46, 0.09, True),
        (1.34, 0.24, False),
        (1.22, 0.12, True),
    ])
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        px, py = math.cos(a) * 1.28, math.sin(a) * 1.28
        bm_add_prism_poly(bm, (px, py, 0.62), 0.16, 0.11, 0.88, sides=4, mat_idx=MAT_MARBLE, rot_euler=(0, 0, a), bevel=0.02)
        bm_add_crystal_prism(bm, (px, py, 1.06), (0, 0, 1), 0.34, 0.09, sides=4, mat_idx=MAT_PRISM)

    # 2. Imperial Fluted Black-Mirror Sovereign Column Torso (Z = 0.69..2.74)
    bm_add_lathe(bm, [
        (1.12, 0.69), (1.02, 0.92), (0.80, 1.25), (0.68, 1.72),
        (0.64, 2.16), (0.82, 2.48), (0.98, 2.68), (1.06, 2.82)
    ], segs=36, mat_idx=MAT_BLACK_GLASS, flute_amp=0.032, flute_freq=16)

    # Three heavy imperial gilded collars + 8 vertical gold lattice pilasters
    for cz, cr in ((0.95, 1.04), (1.76, 0.72), (2.56, 0.96)):
        bm_add_ring(bm, (0, 0, cz), cr, 0.11, 0.10, segs=36, mat_idx=MAT_BRONZE, notches=16)
    for i in range(8):
        a = i * math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            Vector((ca * 1.08, sa * 1.08, 0.74)),
            Vector((ca * 0.74, sa * 0.74, 1.48)),
            Vector((ca * 0.70, sa * 0.70, 2.12)),
            Vector((ca * 1.02, sa * 1.02, 2.76)),
        ]
        bm_sweep_tube(bm, pts, 0.055, segs=6, mat_idx=MAT_BRONZE, smooth=False)
        if i % 2 == 0:
            bm_add_crystal_prism(bm, (ca * 0.72, sa * 0.72, 1.18), (0, 0, 1), 1.15, 0.052, sides=4, mat_idx=MAT_PRISM)

    # 3. Flared Royal Gallery Chalice with 8 Pointed Crown Arches (Z = 2.76..3.28)
    bm_add_lathe(bm, [
        (0.98, 2.76), (1.14, 3.04), (1.18, 3.24), (1.02, 3.28)
    ], segs=32, mat_idx=MAT_MARBLE, flute_amp=0.025, flute_freq=16)
    bm_add_ring(bm, (0, 0, 3.24), 1.16, 0.10, 0.09, segs=32, mat_idx=MAT_BRONZE, notches=16)

    # 4. SIGNATURE UPSIDE-DOWN FLOATING CELESTIAL ASTROLABE CROWN (Z = 3.30..4.40)!
    # Suspended radiant inverted crystal scepter core between chalice and inverted crown
    bm_add_crystal_prism(bm, (0, 0, 3.92), (0, 0, -1), 0.78, 0.24, sides=6, tip_ratio=0.45, mat_idx=MAT_PRISM)
    bm_add_crystal_prism(bm, (0, 0, 3.90), (0, 0, 1), 0.48, 0.24, sides=6, tip_ratio=0.55, mat_idx=MAT_GOLD_GLOW)

    # Inverted royal crown band at top (Z = 4.18) with 8 pointed spikes plunging DOWNWARD!
    bm_add_ring(bm, (0, 0, 4.18), 0.88, 0.14, 0.16, segs=36, mat_idx=MAT_BRONZE, notches=16)
    for i in range(8):
        a = i * math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        # Downward-pointing crown spire (inverted causality!)
        bm_add_crystal_prism(bm, (ca * 0.86, sa * 0.86, 4.12), (-ca * 0.16, -sa * 0.16, -1.0),
                             0.64 if i % 2 == 0 else 0.44, 0.085, sides=4, mat_idx=MAT_BRONZE)
        bm_add_sphere(bm, (ca * 0.76, sa * 0.76, 3.52 if i % 2 == 0 else 3.70), 0.055, segs=10, rings=8, mat_idx=MAT_GOLD_GLOW)

    # Twin tilted interlocking gilded astrolabe rings orbiting the inverted crown
    bm_add_ring(bm, (0, 0, 3.84), 1.06, 0.075, 0.065, segs=40, rot_euler=(0.48, 0.32, 0.0), mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, (0, 0, 3.84), 0.92, 0.055, 0.050, segs=36, rot_euler=(-0.55, 0.42, 0.6), mat_idx=MAT_GOLD_GLOW, notches=12)

    return finalize_and_export_model(
        bm, "Puzzle/puzzle_miragem_chess_king.fbx",
        target_dims=(3.2, 4.4, 3.2), uv_tile=1.05, is_interactable=True
    )


# =============================================================================
# PART 3 — MONUMENTAL ARCHITECTURE (11 MODELS)
# =============================================================================

def build_arch_oracle_cathedral():
    """F5-06 · Catedral do Oraculo Silencioso (54 x 94 x 54 m, ~34k tris) — Grand Gothic crystal cathedral masterpiece."""
    bm = new_bm()

    # 1. Massive Terraced Vitrified-Sand & Marble Sanctuary Podium + Ceremonial Steps (Z = 0..11)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (27.0, 3.8, False),
        (25.6, 0.8, True),
        (23.5, 4.4, False),
        (22.2, 1.0, True),
    ], mat_stone=MAT_SAND, mat_trim=MAT_BRONZE)
    bm_add_box(bm, (0, 0, 10.6), (42.0, 44.0, 1.6), mat_idx=MAT_MARBLE, bevel=0.35)
    for si in range(7):
        bm_add_box(bm, (0, -23.2 + si * 1.15, 0.75 + si * 1.45),
                   (18.5 - si * 0.75, 2.2, 1.5), mat_idx=MAT_MARBLE, bevel=0.08)

    # 2. Iconic Faceted Crystal Pyramid Cathedral Core WITH GOTHIC TRACERY EXOSKELETON (Z = 11..71!)
    bm_add_prism_poly(bm, (0, 2.5, 41.0), 19.8, 2.6, 60.0, sides=4,
                      mat_idx=MAT_PRISM, rot_euler=(0, 0, math.pi * 0.25), smooth=False)
    # 4 corner marble/bronze spine buttress ribs + 12 intermediate gilded tracery ribs climbing the pyramid!
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        rib_pts = [
            Vector((ca * 20.4, 2.5 + sa * 20.4, 11.0)),
            Vector((ca * 14.2, 2.5 + sa * 14.2, 33.5)),
            Vector((ca * 7.6,  2.5 + sa * 7.6,  54.0)),
            Vector((ca * 2.8,  2.5 + sa * 2.8,  71.0)),
        ]
        bm_sweep_tube(bm, rib_pts, [1.55, 1.25, 0.92, 0.60], segs=8, mat_idx=MAT_MARBLE, smooth=False)
        bm_sweep_tube(bm, [p + Vector((ca * 0.90, sa * 0.90, 0)) for p in rib_pts],
                      [0.48, 0.40, 0.32, 0.24], segs=6, mat_idx=MAT_BRONZE, smooth=False)
        # 3 gilded face mullions climbing each of the 4 sloped crystal faces
        a_next = a + math.pi * 0.5
        c2, s2 = math.cos(a_next), math.sin(a_next)
        for frac in (0.28, 0.50, 0.72):
            bx = (ca * (1.0 - frac) + c2 * frac)
            by = (sa * (1.0 - frac) + s2 * frac)
            m_pts = [
                Vector((bx * 20.2, 2.5 + by * 20.2, 11.5)),
                Vector((bx * 11.6, 2.5 + by * 11.6, 41.0)),
                Vector((bx * 2.8,  2.5 + by * 2.8,  70.5)),
            ]
            bm_sweep_tube(bm, m_pts, [0.38, 0.30, 0.22], segs=6, mat_idx=MAT_BRONZE, smooth=False)

    # 4 Stepped Horizontal Gothic Gallery Belt Rings wrapping the Crystal Pyramid
    for gz, gr in ((26.0, 15.8), (40.5, 11.6), (54.5, 7.6), (66.5, 4.3)):
        bm_add_ring(bm, (0, 2.5, gz), gr * 1.04, 0.85, 0.95, segs=4,
                    rot_euler=(0, 0, math.pi * 0.25), mat_idx=MAT_BRONZE, notches=12)

    # 3. DEEPLY ARTICULATED GOTHIC WEST FACADE & RIBBED CRYSTAL NAVE (facing -Y, Z = 11..52)
    bm_add_box(bm, (0, -13.0, 25.0), (23.0, 14.5, 28.0), mat_idx=MAT_MARBLE, bevel=0.35)
    # 4 Tall Fluted Facade Buttress Pilasters dividing the west front into 3 Gothic bays!
    for bx in (-11.2, -5.6, 5.6, 11.2):
        bm_add_box(bm, (bx, -20.5, 25.5), (1.7, 2.2, 29.0), mat_idx=MAT_MARBLE, bevel=0.14)
        bm_add_box(bm, (bx, -21.2, 25.5), (0.65, 1.0, 27.5), mat_idx=MAT_BRONZE, bevel=0.06)
        bm_add_crystal_prism(bm, (bx, -20.5, 40.0), (0, 0, 1), 6.2, 0.72, sides=6, mat_idx=MAT_BRONZE)

    # Multi-Order Recessed Gothic Portal Archivolts (3 concentric stepped pointed arches cleanly BELOW Rose Window!)
    bm_add_pointed_arch(bm, (0, -21.2, 11.0), 10.6, 5.2, 12.2, 2.2, 1.15, mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, add_keystone=False)
    bm_add_pointed_arch(bm, (0, -20.8, 11.0), 9.0,  4.9, 10.9, 1.8, 0.80, mat_main=MAT_BRONZE, mat_trim=MAT_GOLD_GLOW, add_keystone=False)
    bm_add_pointed_arch(bm, (0, -20.4, 11.0), 7.6,  4.6, 9.7,  1.4, 0.58, mat_main=MAT_BLACK_GLASS, mat_trim=MAT_BRONZE, add_keystone=True)
    bm_add_box(bm, (0, -20.1, 16.0), (7.6, 0.8, 10.0), mat_idx=MAT_BLACK_GLASS, bevel=0.08)

    # Tall Flanking Stained-Glass Pointed Lancet Windows on Left & Right West Bays (X = ±8.4)
    for side in (-1.0, 1.0):
        lx = side * 8.4
        bm_add_box(bm, (lx, -20.4, 21.5), (3.2, 0.7, 15.5), mat_idx=MAT_BLACK_GLASS, bevel=0.08)
        bm_add_box(bm, (lx, -20.6, 21.8), (2.2, 0.5, 13.8), mat_idx=MAT_PRISM, bevel=0.06)
        bm_add_pointed_arch(bm, (lx, -20.7, 11.0), 3.4, 15.8, 19.2, 0.9, 0.45, mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, add_keystone=False)
        bm_add_box(bm, (lx, -20.8, 21.8), (0.24, 0.35, 14.0), mat_idx=MAT_BRONZE)

    # Sculpted King's Arcade Gallery (9 miniature Gothic arches + colonnettes spanning between Portal & Rose Window, Z = 24..27.8!)
    bm_add_box(bm, (0, -20.8, 24.4), (22.6, 2.0, 0.85), mat_idx=MAT_BRONZE, bevel=0.08)
    bm_add_box(bm, (0, -20.8, 27.6), (22.6, 2.0, 0.85), mat_idx=MAT_BRONZE, bevel=0.08)
    for gi in range(10):
        gx = -9.9 + gi * 2.2
        bm_add_prism_poly(bm, (gx, -21.1, 26.0), 0.26, 0.24, 2.6, sides=8, mat_idx=MAT_MARBLE)
        if gi < 9:
            bm_add_box(bm, (gx + 1.1, -20.6, 26.0), (1.7, 0.4, 2.5), mat_idx=MAT_BLACK_GLASS)

    # DEEP RECESSED CELESTIAL EYE ROSE WINDOW with Golden Sunburst Rays (Z = 34.0)
    bm_add_ring(bm, (0, -20.9, 34.0), 5.6, 1.2, 2.0, segs=36, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_MARBLE, notches=16)
    bm_add_rose_window(bm, (0, -20.7, 34.0), 5.1, 1.3, mat_frame=MAT_BRONZE, mat_glass=MAT_PRISM, spokes=16)
    for ri in range(16):
        ra = ri * (2.0 * math.pi / 16.0)
        bm_add_crystal_prism(bm, (math.cos(ra) * 5.2, -21.2, 34.0 + math.sin(ra) * 5.2),
                             (math.cos(ra), -0.15, math.sin(ra)), 1.65 if ri % 2 == 0 else 1.0,
                             0.24, sides=4, mat_idx=MAT_GOLD_GLOW)

    # Steeply Pitched Ribbed Crystalline Nave Roof + Gilded Ridge Cresting + Front Gothic Gable (Z = 39..51)
    bm_add_pointed_arch(bm, (0, -20.6, 38.5), 22.4, 0.5, 11.2, 2.2, 1.25, mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, add_keystone=True)
    bm_add_box(bm, (0, -20.1, 43.2), (11.8, 0.9, 7.6), mat_idx=MAT_PRISM, bevel=0.10)
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 5.4, -13.0, 44.5), (12.8, 14.5, 0.65),
                   mat_idx=MAT_PRISM, rot_euler=(0.0, side * 0.72, 0.0), bevel=0.10)
    for ri in range(5):
        ry = -19.5 + ri * 3.2
        bm_sweep_tube(bm, [
            Vector((-10.8, ry, 39.2)), Vector((-5.5, ry, 44.8)),
            Vector((0.0, ry, 49.4)), Vector((5.5, ry, 44.8)), Vector((10.8, ry, 39.2))
        ], 0.48, segs=6, mat_idx=MAT_BRONZE, smooth=False)
    bm_add_box(bm, (0, -13.0, 49.6), (0.95, 15.0, 1.0), mat_idx=MAT_BRONZE, bevel=0.12)

    # 4. FOUR FLUTED OCTAGONAL GOTHIC BELL-TOWERS WITH CORNER PINNACLES & RIBBED SPIRES (Front + Rear!)
    tower_specs = [
        (-17.8, -11.5, 67.5, 5.4),  # Front-left grand bell tower
        ( 17.8, -11.5, 67.5, 5.4),  # Front-right grand bell tower
        (-18.5,  14.5, 59.0, 4.6),  # Rear-left transept tower
        ( 18.5,  14.5, 59.0, 4.6),  # Rear-right transept tower
    ]
    for tx, ty, top_h, rad in tower_specs:
        shaft_top = top_h - 21.0
        # 16-fluted octagonal tapered marble tower shaft (zero smooth plain cylinder!)
        bm_add_lathe(bm, [
            (rad * 1.12, 10.5), (rad * 1.02, 22.0), (rad * 0.94, 34.0), (rad * 0.88, shaft_top)
        ], segs=24, center=(tx, ty, 0.0), mat_idx=MAT_MARBLE, flute_amp=0.22, flute_freq=16)
        # 3 Stepped Gilded Cornice Galleries along tower shaft
        for frac in (0.35, 0.68, 1.0):
            gz = 10.5 + (shaft_top - 10.5) * frac
            bm_add_ring(bm, (tx, ty, gz), rad * (1.10 - 0.16 * frac), 0.85, 0.95, segs=24, mat_idx=MAT_BRONZE, notches=16)
        # Tall recessed black-glass & glowing prism Gothic lancets on 4 cardinal faces
        for ang_i in range(4):
            ang = ang_i * math.pi * 0.5
            ca, sa = math.cos(ang), math.sin(ang)
            bm_add_box(bm, (tx + ca * (rad * 0.92), ty + sa * (rad * 0.92), 10.5 + (shaft_top - 10.5) * 0.52),
                       (0.95, rad * 0.45, (shaft_top - 14.0) * 0.72), mat_idx=MAT_BLACK_GLASS, rot_euler=(0, 0, ang), bevel=0.10)
            bm_add_box(bm, (tx + ca * (rad * 0.98), ty + sa * (rad * 0.98), 10.5 + (shaft_top - 10.5) * 0.52),
                       (0.45, rad * 0.22, (shaft_top - 16.0) * 0.62), mat_idx=MAT_PRISM, rot_euler=(0, 0, ang), bevel=0.05)
        # Open Gothic Belfry Lantern + 8 Fluted Columns + 8 Corner Pinnacle Turrets!
        belfry_h = 8.8
        bm_add_crystal_prism(bm, (tx, ty, shaft_top), (0, 0, 1), belfry_h + 1.2, rad * 0.52, sides=8, mat_idx=MAT_PRISM)
        for ci in range(8):
            ca, sa = math.cos(ci * math.pi * 0.25), math.sin(ci * math.pi * 0.25)
            bm_add_prism_poly(bm, (tx + ca * rad * 0.80, ty + sa * rad * 0.80, shaft_top + belfry_h * 0.5),
                              0.46, 0.38, belfry_h, sides=8, mat_idx=MAT_MARBLE)
            # Corner spire pinnacle turret crowning every belfry corner!
            bm_add_crystal_prism(bm, (tx + ca * rad * 0.86, ty + sa * rad * 0.86, shaft_top + belfry_h),
                                 (0, 0, 1), 3.8, 0.48, sides=6, mat_idx=MAT_BRONZE)
        bm_add_ring(bm, (tx, ty, shaft_top + belfry_h), rad * 0.90, 0.78, 0.88, segs=24, mat_idx=MAT_BRONZE, notches=16)
        # Ribbed Gothic Openwork Spire (8 gilded ribs + stepped crocket rings + crystal finial!)
        spire_z0 = shaft_top + belfry_h
        spire_h = top_h - spire_z0
        bm_add_prism_poly(bm, (tx, ty, spire_z0 + spire_h * 0.48), rad * 0.72, 0.16, spire_h * 0.96, sides=8, mat_idx=MAT_BLACK_GLASS)
        for ci in range(8):
            ca, sa = math.cos(ci * math.pi * 0.25), math.sin(ci * math.pi * 0.25)
            bm_sweep_tube(bm, [
                Vector((tx + ca * rad * 0.76, ty + sa * rad * 0.76, spire_z0)),
                Vector((tx + ca * rad * 0.38, ty + sa * rad * 0.38, spire_z0 + spire_h * 0.55)),
                Vector((tx, ty, top_h)),
            ], [0.34, 0.24, 0.14], segs=6, mat_idx=MAT_BRONZE, smooth=False)
        bm_add_ring(bm, (tx, ty, spire_z0 + spire_h * 0.42), rad * 0.44, 0.42, 0.36, segs=16, mat_idx=MAT_GOLD_GLOW)
        bm_add_crystal_prism(bm, (tx, ty, top_h - 0.8), (0, 0, 1), 2.8, 0.42, sides=6, mat_idx=MAT_GOLD_GLOW)

    # 5. DOUBLE-TIERED GOTHIC FLYING BUTTRESSES along both flanks (4 bays x 2 vertical tiers!)
    for side in (-1.0, 1.0):
        for by in (-3.5, 2.5, 8.5):
            bm_add_box(bm, (side * 23.2, by, 21.5), (3.8, 2.8, 22.5), mat_idx=MAT_MARBLE, bevel=0.18)
            bm_add_box(bm, (side * 24.4, by, 18.0), (1.4, 1.8, 15.0), mat_idx=MAT_BLACK_GLASS, bevel=0.08)
            bm_add_crystal_prism(bm, (side * 23.2, by, 32.8), (0, 0, 1), 6.2, 1.05, sides=6, mat_idx=MAT_BRONZE)
            # Lower & upper arched flying buttress flyers
            for z0, z1 in ((22.5, 31.5), (29.5, 41.5)):
                f_pts = eval_cubic_bezier(
                    (side * 21.8, by, z0),
                    (side * 18.2, by, z0 + 5.5),
                    (side * 14.2, by, z1 - 1.5),
                    (side * 10.6, by, z1),
                    steps=10
                )
                bm_sweep_tube(bm, f_pts, 0.78, segs=6, mat_idx=MAT_MARBLE, aspect=(0.72, 1.35), smooth=False)
                bm_sweep_tube(bm, [p + Vector((0, 0, 0.65)) for p in f_pts], 0.24, segs=6, mat_idx=MAT_BRONZE, smooth=False)

    # 6. Soaring Central Gothic Spire Crown with 8 Gilded Climbing Ribs & Twin Floating Halo Rings (Z = 70..94)
    bm_add_ring(bm, (0, 2.5, 70.5), 4.2, 1.0, 1.2, segs=24, mat_idx=MAT_BRONZE, notches=16)
    bm_add_prism_poly(bm, (0, 2.5, 81.8), 3.4, 0.16, 23.2, sides=8, mat_idx=MAT_MARBLE)
    for ci in range(8):
        ca, sa = math.cos(ci * math.pi * 0.25), math.sin(ci * math.pi * 0.25)
        bm_sweep_tube(bm, [
            Vector((ca * 3.6, 2.5 + sa * 3.6, 70.5)),
            Vector((ca * 1.8, 2.5 + sa * 1.8, 82.0)),
            Vector((0.0, 2.5, 93.4)),
        ], [0.34, 0.24, 0.14], segs=6, mat_idx=MAT_BRONZE, smooth=False)
    bm_add_crystal_prism(bm, (0, 2.5, 86.5), (0, 0, 1), 7.8, 1.25, sides=6, mat_idx=MAT_GOLD_GLOW)
    bm_add_ring(bm, (0, 2.5, 78.5), 12.6, 1.05, 0.85, segs=48, rot_euler=(0.32, 0.18, 0.0), mat_idx=MAT_BRONZE, notches=24)
    bm_add_ring(bm, (0, 2.5, 81.5), 9.2, 0.72, 0.62, segs=40, rot_euler=(-0.38, 0.28, 0.5), mat_idx=MAT_GOLD_GLOW, notches=16)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_oracle_cathedral.fbx",
        target_dims=(54.0, 94.0, 54.0), uv_tile=5.5, is_interactable=False
    )


def build_arch_blindspot_seal():
    """F5-07 · Selo do Ponto Cego [F] (14.0 x 11.0 x 4.2 m — STRICTLY < 24 m!) — Solid welded keystone + Eye/Eclipse crest."""
    bm = new_bm()

    # 1. Twin Monumental Marble & Obsidian Flank Pylons (span total width ~13.6 m < 24 m!)
    for side in (-1.0, 1.0):
        px = side * 5.25
        bm_add_box(bm, (px, 0, 0.65), (3.1, 3.8, 1.3), mat_idx=MAT_MARBLE, bevel=0.14)
        bm_add_box(bm, (px, 0, 1.42), (2.7, 3.3, 0.28), mat_idx=MAT_BRONZE, bevel=0.05)
        bm_add_box(bm, (px, 0, 5.2), (2.3, 2.8, 7.4), mat_idx=MAT_MARBLE, bevel=0.14)
        bm_add_box(bm, (px, 0, 5.2), (1.3, 3.02, 6.2), mat_idx=MAT_BLACK_GLASS, bevel=0.08)
        for fy in (-1.35, 1.35):
            bm_add_prism_poly(bm, (px - side * 0.75, fy, 5.2), 0.34, 0.28, 7.4, sides=12, mat_idx=MAT_MARBLE, smooth=True)
            bm_add_ring(bm, (px - side * 0.75, fy, 8.7), 0.42, 0.14, 0.16, segs=16, mat_idx=MAT_BRONZE)
        bm_add_box(bm, (px, 0, 9.25), (2.9, 3.4, 0.72), mat_idx=MAT_BRONZE, bevel=0.10)
        bm_add_crystal_prism(bm, (px, 0, 9.6), (0, 0, 1), 1.45, 0.46, sides=6, mat_idx=MAT_PRISM)

    # 2. Airtight Double Circular-Arc Gothic Archway (ZERO apex notch!) + Sculpted Gilded Eye/Eclipse Keystone Medallion!
    bm_add_pointed_arch(bm, (0, 0, 0.0), 8.6, 5.0, 9.75, 2.4, 0.90,
                        mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, segs=18, add_keystone=False)
    bm_add_pointed_arch(bm, (0, 0, 0.0), 7.6, 4.9, 8.95, 1.5, 0.46,
                        mat_main=MAT_BLACK_GLASS, mat_trim=MAT_GOLD_GLOW, segs=16, add_keystone=False)

    # Sculpted Gilded-Bronze & Obsidian Celestial Eye / Eclipse Keystone Medallion sealing the arch crown (Z = 9.45)
    bm_add_box(bm, (0, 0, 9.45), (1.65, 2.55, 1.65), mat_idx=MAT_BRONZE, bevel=0.14)
    bm_add_rose_window(bm, (0, 0, 9.45), 0.98, 2.72, mat_frame=MAT_BRONZE, mat_glass=MAT_GOLD_GLOW, spokes=8)
    bm_add_sphere(bm, (0, 0, 9.45), 0.36, segs=16, rings=12, scale=(1.0, 3.9, 1.0), mat_idx=MAT_BLACK_GLASS)
    # Sunburst apex spire crowning the Eye Medallion (Z = 10.2..11.2)
    bm_add_crystal_prism(bm, (0, 0, 10.15), (0, 0, 1), 1.15, 0.28, sides=6, mat_idx=MAT_GOLD_GLOW)
    for side in (-1.0, 1.0):
        bm_add_crystal_prism(bm, (side * 0.72, 0, 9.95), (side * 0.48, 0, 0.88), 0.72, 0.16, sides=4, mat_idx=MAT_BRONZE)

    # 3. Signature Blind-Spot Eclipse Eye Holographic Seal suspended in the archway (Z = 4.65)
    eye_c = Vector((0.0, 0.0, 4.65))
    bm_add_prism_poly(bm, eye_c, 3.25, 3.25, 0.18, sides=24, mat_idx=MAT_PRISM, rot_euler=(math.pi * 0.5, 0, 0), smooth=False)
    bm_add_ring(bm, eye_c, 3.35, 0.24, 0.32, segs=40, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, eye_c, 2.35, 0.16, 0.26, segs=36, rot_euler=(math.pi * 0.5, 0.2, 0), mat_idx=MAT_GOLD_GLOW, notches=12)
    bm_add_ring(bm, eye_c, 1.25, 0.14, 0.28, segs=28, rot_euler=(math.pi * 0.5, -0.25, 0), mat_idx=MAT_BRONZE, notches=8)
    for i in range(8):
        a = i * math.pi * 0.25
        p0 = eye_c + Vector((math.cos(a) * 1.25, 0, math.sin(a) * 1.25))
        p1 = eye_c + Vector((math.cos(a) * 3.35, 0, math.sin(a) * 3.35))
        bm_sweep_tube(bm, [p0, p1], 0.075, segs=6, mat_idx=MAT_BRONZE, smooth=False)
    bm_add_sphere(bm, eye_c, 0.72, segs=20, rings=14, scale=(1.0, 0.45, 1.0), mat_idx=MAT_BLACK_GLASS)
    bm_add_ring(bm, eye_c, 0.78, 0.12, 0.18, segs=28, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_GOLD_GLOW)

    # 3 Floating Geometric Crystalline Key Sigils orbiting the Blind-Spot Seal
    for i in range(3):
        a = math.pi * 0.5 + i * (2.0 * math.pi / 3.0)
        kc = eye_c + Vector((math.cos(a) * 2.35, -0.38, math.sin(a) * 2.35))
        bm_add_ring(bm, kc, 0.34, 0.08, 0.08, segs=16, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_GOLD_GLOW)
        bm_add_crystal_prism(bm, kc + Vector((0, 0, -0.35)), (0, 0, 1), 0.72, 0.16, sides=6, mat_idx=MAT_PRISM)

    # Low threshold mirror-glass sill slab grounding the entire archway cleanly at Z = 0.0
    bm_add_box(bm, (0, 0, 0.18), (10.4, 3.2, 0.36), mat_idx=MAT_BLACK_GLASS, bevel=0.06)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_blindspot_seal.fbx",
        target_dims=(14.0, 11.0, 4.2), uv_tile=1.6, is_interactable=True
    )


def build_arch_mirror_spire():
    """F5-08 · Torre Espelhada de Marmore e Ouro (30 x 60 x 30 m)."""
    bm = new_bm()

    # 1. Battered Octagonal Vitrified-Sand & Marble Base with 8 Flying Buttress Fins (Z = 0..14)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (14.5, 4.0, False),
        (13.2, 0.9, True),
        (11.4, 5.2, False),
        (10.2, 1.0, True),
    ], mat_stone=MAT_SAND, mat_trim=MAT_BRONZE)
    for i in range(8):
        a = i * math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            Vector((ca * 13.8, sa * 13.8, 0.8)),
            Vector((ca * 11.2, sa * 11.2, 8.5)),
            Vector((ca * 7.6,  sa * 7.6,  16.5)),
        ]
        bm_sweep_tube(bm, pts, [1.55, 1.25, 0.85], segs=6, mat_idx=MAT_MARBLE, aspect=(0.65, 1.45), smooth=False)
        bm_add_crystal_prism(bm, (ca * 12.2, sa * 12.2, 10.5), (0, 0, 1), 3.4, 0.65, sides=6, mat_idx=MAT_BRONZE)

    # 2. Tapered Fluted Ivory-Marble Tower Shaft with Recessed Mirror-Glass Lancets (Z = 11..42)
    bm_add_lathe(bm, [
        (9.4, 11.0), (8.2, 18.0), (7.2, 26.0), (6.4, 34.0), (5.8, 42.0)
    ], segs=32, mat_idx=MAT_MARBLE, flute_amp=0.28, flute_freq=16)

    # 3 Gilded Stringcourse Gallery Rings & 8 Tall Mirror-Black Glass Vertical Facets
    for gz, gr in ((18.5, 8.5), (29.5, 7.1), (41.5, 6.2)):
        bm_add_ring(bm, (0, 0, gz), gr, 0.95, 1.05, segs=32, mat_idx=MAT_BRONZE, notches=16)
    for i in range(8):
        a = i * math.pi * 0.25 + math.pi * 0.125
        ca, sa = math.cos(a), math.sin(a)
        bm_add_box(bm, (ca * 6.8, sa * 6.8, 26.5), (1.4, 2.2, 26.0),
                   mat_idx=MAT_BLACK_GLASS, rot_euler=(0, 0, a), bevel=0.14)
        bm_add_crystal_prism(bm, (ca * 7.3, sa * 7.3, 18.0), (0, 0, 1), 16.0, 0.36, sides=4, mat_idx=MAT_PRISM)

    # 3. Open Gothic Prism-Lantern Belfry (Z = 42..50.5)
    bm_add_crystal_prism(bm, (0, 0, 41.5), (0, 0, 1), 10.2, 3.1, sides=8, tip_ratio=0.35, mat_idx=MAT_PRISM)
    for i in range(8):
        a = i * math.pi * 0.25
        bm_add_prism_poly(bm, (math.cos(a) * 5.2, math.sin(a) * 5.2, 46.2), 0.58, 0.48, 8.8, sides=8, mat_idx=MAT_MARBLE)
    bm_add_ring(bm, (0, 0, 50.5), 5.6, 0.85, 0.95, segs=28, mat_idx=MAT_BRONZE, notches=12)

    # 4. Soaring Needle Spire Pinnacle & Floating Celestial Halo (Z = 50.5..60.0)
    bm_add_prism_poly(bm, (0, 0, 55.2), 4.6, 0.18, 9.6, sides=8, mat_idx=MAT_BRONZE)
    bm_add_crystal_prism(bm, (0, 0, 56.5), (0, 0, 1), 3.6, 0.72, sides=6, mat_idx=MAT_GOLD_GLOW)
    bm_add_ring(bm, (0, 0, 54.0), 8.2, 0.65, 0.55, segs=36, rot_euler=(0.35, -0.22, 0.0), mat_idx=MAT_GOLD_GLOW, notches=16)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_mirror_spire.fbx",
        target_dims=(30.0, 60.0, 30.0), uv_tile=4.0, is_interactable=False
    )


def build_arch_glass_rotunda():
    """F5-09 · Rotunda do Mosteiro de Vidro (38 x 34 x 38 m) — Geodesic crystal dome from loading art."""
    bm = new_bm()

    # 1. Stepped Circular Marble Peristyle Base + 4 Cardinal Stair Porticos (Z = 0..3.6)
    bm_add_lathe(bm, [
        (19.0, 0.0), (18.8, 1.1), (17.8, 1.2), (17.5, 2.3), (16.6, 2.4), (16.4, 3.5)
    ], segs=36, mat_idx=MAT_MARBLE)
    bm_add_ring(bm, (0, 0, 3.5), 16.6, 0.75, 0.55, segs=36, mat_idx=MAT_BRONZE, notches=16)
    for i in range(4):
        a = i * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        bm_add_box(bm, (ca * 17.5, sa * 17.5, 1.75), (6.5, 7.2, 3.5),
                   mat_idx=MAT_MARBLE, rot_euler=(0, 0, a), bevel=0.18)
        # Portico entrance pointed Gothic arch cleanly fitting under cornice (Z = 3.5..13.5)
        bm_add_pointed_arch(bm, (ca * 15.8, sa * 15.8, 3.5), 6.8, 4.8, 10.2, 1.9, 0.82,
                            mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, rot_z=a + math.pi * 0.5, add_keystone=False)

    # 2. Colonnade Drum: 16 Fluted Marble Columns & Recessed Stained-Glass Lancets (Z = 3.5..16.8)
    bm_add_prism_poly(bm, (0, 0, 10.1), 13.8, 13.8, 13.2, sides=16, mat_idx=MAT_BLACK_GLASS, smooth=False)
    for i in range(16):
        a = i * (2.0 * math.pi / 16.0)
        ca, sa = math.cos(a), math.sin(a)
        # Outer fluted marble column
        bm_add_lathe(bm, [
            (0.95, 3.5), (0.78, 4.3), (0.68, 15.2), (0.98, 16.2)
        ], segs=16, center=(ca * 15.2, sa * 15.2, 0.0), mat_idx=MAT_MARBLE, flute_amp=0.05, flute_freq=10)
        bm_add_ring(bm, (ca * 15.2, sa * 15.2, 16.1), 0.92, 0.25, 0.28, segs=16, mat_idx=MAT_BRONZE)
        # Faceted prism stained-glass lancet panel between columns
        a2 = a + math.pi / 16.0
        bm_add_box(bm, (math.cos(a2) * 14.0, math.sin(a2) * 14.0, 10.2), (0.7, 3.4, 10.6),
                   mat_idx=MAT_PRISM, rot_euler=(0, 0, a2), bevel=0.08)

    # Ornate Entablature Cornice Ring (Z = 16.2..17.8)
    bm_add_ring(bm, (0, 0, 16.8), 15.6, 1.8, 1.4, segs=36, mat_idx=MAT_MARBLE)
    bm_add_ring(bm, (0, 0, 17.6), 16.0, 0.9, 0.65, segs=36, mat_idx=MAT_BRONZE, notches=32)

    # 3. Signature Faceted Geodesic Crystal Dome with 16 Gilded Meridional Ribs (Z = 17.2..30.2)
    dome_prof = []
    for k in range(11):
        t = k / 10.0
        ang = t * math.pi * 0.46
        r = 15.0 * math.cos(ang)
        z = 17.2 + 12.8 * math.sin(ang)
        dome_prof.append((max(2.2, r), z))
    bm_add_lathe(bm, dome_prof, segs=16, mat_idx=MAT_PRISM, smooth=False)

    # 16 sculpted gilded-bronze meridional dome ribs + 3 horizontal geodesic rings
    for i in range(16):
        a = i * (2.0 * math.pi / 16.0)
        ca, sa = math.cos(a), math.sin(a)
        rib_pts = [Vector((ca * (r + 0.25), sa * (r + 0.25), z)) for (r, z) in dome_prof]
        bm_sweep_tube(bm, rib_pts, 0.36, segs=6, mat_idx=MAT_BRONZE, smooth=False)
    for k in (3, 6, 8):
        r, z = dome_prof[k]
        bm_add_ring(bm, (0, 0, z), r + 0.22, 0.45, 0.38, segs=32, mat_idx=MAT_BRONZE)

    # 4. Open Marble-and-Gold Cupola Lantern & Crystal Finial (Z = 29.8..34.0)
    bm_add_ring(bm, (0, 0, 29.8), 3.4, 0.75, 0.7, segs=24, mat_idx=MAT_BRONZE)
    for i in range(8):
        a = i * math.pi * 0.25
        bm_add_prism_poly(bm, (math.cos(a) * 2.8, math.sin(a) * 2.8, 31.4), 0.28, 0.24, 2.8, sides=8, mat_idx=MAT_MARBLE)
    bm_add_crystal_prism(bm, (0, 0, 30.0), (0, 0, 1), 4.1, 1.25, sides=8, mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_glass_rotunda.fbx",
        target_dims=(38.0, 34.0, 38.0), uv_tile=3.8, is_interactable=False
    )


def build_arch_crypt_dome():
    """F5-10 · Cupula da Cripta Branca (40 x 38 x 40 m) — Alabaster sanctuary rotunda + ogival filigree dome."""
    bm = new_bm()

    # 1. Grand Octagonal Alabaster Stepped Sanctuary Terrace + 8 Buttress Piers (Z = 0..4.5)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (20.0, 1.5, False),
        (19.2, 0.5, True),
        (18.0, 1.8, False),
        (17.2, 0.6, True),
    ])

    # 2. Double-Story Alabaster Sanctuary Drum with Pointed Blind-Arcades & Black-Glass Niches (Z = 4.4..20.0)
    bm_add_prism_poly(bm, (0, 0, 12.2), 16.0, 15.4, 15.6, sides=8, mat_idx=MAT_MARBLE, bevel=0.35)
    bm_add_ring(bm, (0, 0, 12.2), 16.1, 0.9, 0.8, segs=32, mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, (0, 0, 19.8), 16.2, 1.4, 1.1, segs=32, mat_idx=MAT_MARBLE)
    bm_add_ring(bm, (0, 0, 20.5), 16.5, 0.85, 0.65, segs=32, mat_idx=MAT_BRONZE, notches=24)

    for i in range(8):
        a = i * math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        # Massive corner buttress pier topped with spire pinnacle
        bm_add_box(bm, (ca * 16.6, sa * 16.6, 12.4), (3.4, 3.2, 16.4),
                   mat_idx=MAT_MARBLE, rot_euler=(0, 0, a), bevel=0.22)
        bm_add_box(bm, (ca * 17.5, sa * 17.5, 10.0), (1.4, 1.6, 11.0),
                   mat_idx=MAT_BRONZE, rot_euler=(0, 0, a), bevel=0.10)
        bm_add_crystal_prism(bm, (ca * 16.6, sa * 16.6, 20.6), (0, 0, 1), 4.6, 1.15, sides=6, mat_idx=MAT_BRONZE)

        # Face bay: tall gothic blind-arcade niche + black mirror & amethyst prism lancet
        a_mid = a + math.pi * 0.125
        cm, sm = math.cos(a_mid), math.sin(a_mid)
        bm_add_pointed_arch(bm, (cm * 14.8, sm * 14.8, 4.4), 7.8, 6.2, 13.6, 1.6, 0.80,
                            mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, rot_z=a_mid + math.pi * 0.5, add_keystone=False)
        bm_add_box(bm, (cm * 14.4, sm * 14.4, 10.8), (0.8, 5.4, 11.2),
                   mat_idx=MAT_BLACK_GLASS, rot_euler=(0, 0, a_mid), bevel=0.10)
        bm_add_box(bm, (cm * 14.7, sm * 14.7, 11.5), (0.45, 2.2, 9.2),
                   mat_idx=MAT_PRISM, rot_euler=(0, 0, a_mid), bevel=0.06)

    # 3. Tall Pointed Ogival Cathedral Glass-and-Gold Filigree Dome (Z = 20.2..34.2)
    ogive_prof = [
        (14.8, 20.2), (14.4, 22.8), (13.0, 25.6), (10.6, 28.4),
        (7.4, 31.0), (4.0, 33.2), (1.8, 34.6)
    ]
    bm_add_lathe(bm, ogive_prof, segs=24, mat_idx=MAT_PRISM, smooth=True)
    for i in range(12):
        a = i * (2.0 * math.pi / 12.0)
        ca, sa = math.cos(a), math.sin(a)
        rpts = [Vector((ca * (r + 0.28), sa * (r + 0.28), z)) for (r, z) in ogive_prof]
        bm_sweep_tube(bm, rpts, 0.42, segs=6, mat_idx=MAT_BRONZE, smooth=False)
    bm_add_ring(bm, (0, 0, 27.5), 11.8, 0.55, 0.45, segs=32, mat_idx=MAT_BRONZE, notches=16)

    # 4. Soaring Crystal Spire Cupola & Celestial Ring (Z = 34.2..38.0)
    bm_add_ring(bm, (0, 0, 34.4), 2.8, 0.65, 0.6, segs=24, mat_idx=MAT_BRONZE)
    bm_add_crystal_prism(bm, (0, 0, 34.5), (0, 0, 1), 3.6, 1.05, sides=6, mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_crypt_dome.fbx",
        target_dims=(40.0, 38.0, 40.0), uv_tile=4.0, is_interactable=False
    )


def build_arch_white_crypt_hall():
    """F5-11 · Nave Translucida da Cripta Branca (28 x 24 x 24 m) — Rhythmic flying buttresses & stained glass."""
    bm = new_bm()

    # 1. Stepped White-Marble Nave Foundation (27.6 x 23.6 m, Z = 0..2.2)
    bm_add_box(bm, (0, 0, 0.6), (27.6, 23.6, 1.2), mat_idx=MAT_MARBLE, bevel=0.18)
    bm_add_box(bm, (0, 0, 1.65), (25.6, 21.8, 1.0), mat_idx=MAT_MARBLE, bevel=0.14)
    bm_add_box(bm, (0, 0, 2.2), (24.8, 21.2, 0.28), mat_idx=MAT_BRONZE, bevel=0.05)

    # 2. Central Monastic Nave Core & Tall Pointed Stained-Glass Clerestory (Z = 2.2..16.5)
    bm_add_box(bm, (0, 0, 9.2), (16.4, 18.8, 14.0), mat_idx=MAT_MARBLE, bevel=0.25)

    # 5 Rhythmic Nave Bays on Both Sides: Flying Buttresses + Tall Smoked-Crystal Stained-Glass Lancets!
    for side in (-1.0, 1.0):
        for bi in range(5):
            by = -7.6 + bi * 3.8
            # Outer buttress pier + bronze finial pinnacle
            bm_add_box(bm, (side * 11.4, by, 7.6), (2.4, 1.5, 11.2), mat_idx=MAT_MARBLE, bevel=0.14)
            bm_add_crystal_prism(bm, (side * 11.4, by, 13.2), (0, 0, 1), 3.4, 0.58, sides=6, mat_idx=MAT_BRONZE)
            # Sweeping upper & lower flying buttress arcs
            for z_lo, z_hi in ((8.5, 11.8), (11.5, 15.2)):
                pts = eval_cubic_bezier(
                    (side * 10.6, by, z_lo),
                    (side * 9.6, by, z_lo + 1.8),
                    (side * 8.8, by, z_hi - 0.5),
                    (side * 8.0, by, z_hi),
                    steps=8
                )
                bm_sweep_tube(bm, pts, 0.45, segs=6, mat_idx=MAT_MARBLE, aspect=(0.75, 1.3), smooth=False)
            # Stained-glass lancet window bay between piers
            if bi < 4:
                wy = by + 1.9
                bm_add_box(bm, (side * 8.25, wy, 9.4), (0.45, 2.4, 10.4), mat_idx=MAT_BLACK_GLASS, bevel=0.06)
                bm_add_box(bm, (side * 8.42, wy, 9.6), (0.28, 1.4, 8.6), mat_idx=MAT_PRISM, bevel=0.04)
                bm_add_box(bm, (side * 8.55, wy, 9.6), (0.18, 0.18, 9.0), mat_idx=MAT_BRONZE)

    # 3. Grand Front & Rear Gothic Entrance Portals cleanly BELOW the Rose Windows (Y = ±9.6)
    for y_dir in (-1.0, 1.0):
        # Portal arch rises Z = 2.2..11.2, Rose Window sits cleanly above at Z = 15.6!
        bm_add_pointed_arch(bm, (0, y_dir * 9.65, 2.2), 8.6, 4.4, 9.0, 1.5, 0.85,
                            mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, add_keystone=False)
        for sx in (-4.3, 4.3):
            bm_add_prism_poly(bm, (sx, y_dir * 9.65, 4.4), 0.52, 0.46, 4.4, sides=12, mat_idx=MAT_MARBLE)
        bm_add_box(bm, (0, y_dir * 9.45, 6.4), (7.2, 0.65, 8.2), mat_idx=MAT_BLACK_GLASS, bevel=0.08)
        bm_add_rose_window(bm, (0, y_dir * 9.85, 15.6), 2.75, 0.75, mat_frame=MAT_BRONZE, mat_glass=MAT_PRISM, spokes=12)

    # 4. Steeply Pitched Ribbed Crystalline Cathedral Roof & Rooftop Skylight Lantern (Z = 16.0..24.0)
    for ri in range(6):
        ry = -9.2 + ri * 3.68
        bm_sweep_tube(bm, [
            Vector((-8.4, ry, 16.0)), Vector((-4.5, ry, 19.6)),
            Vector((0.0, ry, 21.8)), Vector((4.5, ry, 19.6)), Vector((8.4, ry, 16.0))
        ], 0.42, segs=6, mat_idx=MAT_BRONZE, smooth=False)
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 4.2, 0.0, 18.8), (9.8, 18.4, 0.55),
                   mat_idx=MAT_PRISM, rot_euler=(0.0, side * 0.62, 0.0), bevel=0.08)
    bm_add_box(bm, (0, 0, 21.8), (0.85, 19.0, 0.85), mat_idx=MAT_BRONZE, bevel=0.10)
    bm_add_crystal_prism(bm, (0, 0, 21.6), (0, 0, 1), 2.5, 1.45, sides=6, mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_white_crypt_hall.fbx",
        target_dims=(28.0, 24.0, 24.0), uv_tile=3.2, is_interactable=False
    )


def build_arch_chain_portal():
    """F5-12 · Portal Gotico da Ponte de Correntes (16 x 12 x 4 m) — REAL 3D interlocking bridge chains!"""
    bm = new_bm()

    # 1. Twin Monumental Tapered Marble & Obsidian Suspension Bridge Towers (X = ±6.1, clear span ~10.0m!)
    for side in (-1.0, 1.0):
        tx = side * 6.15
        # Stepped bridge pier plinth
        bm_add_box(bm, (tx, 0, 0.65), (3.4, 3.8, 1.3), mat_idx=MAT_MARBLE, bevel=0.14)
        bm_add_box(bm, (tx, 0, 1.45), (3.0, 3.4, 0.32), mat_idx=MAT_BRONZE, bevel=0.05)
        # Tapered tower body with black-glass mirror inlays & gilded anchor collars
        bm_add_prism_poly(bm, (tx, 0, 5.6), 1.85, 1.50, 8.2, sides=4,
                          mat_idx=MAT_MARBLE, rot_euler=(0, 0, math.pi * 0.25), bevel=0.14)
        bm_add_box(bm, (tx, 0, 5.6), (1.15, 2.75, 6.8), mat_idx=MAT_BLACK_GLASS, bevel=0.06)
        bm_add_ring(bm, (tx, 0, 8.6), 1.55, 0.35, 0.38, segs=20, mat_idx=MAT_BRONZE, notches=8)
        # Tower cornice & pointed bronze-and-crystal spire turret (Z = 9.6..12.0)
        bm_add_box(bm, (tx, 0, 9.75), (2.7, 3.1, 0.65), mat_idx=MAT_BRONZE, bevel=0.08)
        bm_add_prism_poly(bm, (tx, 0, 11.05), 1.25, 0.08, 2.0, sides=8, mat_idx=MAT_MARBLE)
        bm_add_crystal_prism(bm, (tx, 0, 11.5), (0, 0, 1), 0.75, 0.25, sides=6, mat_idx=MAT_GOLD_GLOW)

        # Outer heavy chain-anchor bollard pedestal on the wing (X = ±7.8)
        bx = side * 7.85
        bm_add_box(bm, (bx, 0, 0.85), (1.2, 1.8, 1.7), mat_idx=MAT_MARBLE, bevel=0.10)
        bm_add_ring(bm, (bx, 0, 1.75), 0.42, 0.14, 0.14, segs=16, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE)

    # 2. True Circular-Arc Gothic Pointed Arch Span (clear opening ~10.0m x 8.8m!)
    bm_add_pointed_arch(bm, (0, 0, 0.0), 10.4, 5.2, 9.6, 2.3, 0.92,
                        mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, segs=18, add_keystone=False)
    # Ornate celestial eye medallion perched cleanly ABOVE the pointed arch apex!
    bm_add_rose_window(bm, (0, 0, 10.65), 1.05, 1.5, mat_frame=MAT_BRONZE, mat_glass=MAT_PRISM, spokes=8)

    # 3. HERO DETAIL — REAL 3D INTERLOCKING GILDED BRIDGE CHAINS (bm_add_chain_catenary)!
    for side in (-1.0, 1.0):
        # Heavy upper-to-bollard suspension chains on both front and back faces
        for fy in (-1.15, 1.15):
            bm_add_ring(bm, (side * 6.95, fy, 8.6), 0.34, 0.12, 0.12, segs=14,
                        rot_euler=(0, math.pi * 0.5, 0), mat_idx=MAT_BRONZE)
            bm_add_chain_catenary(bm, (side * 6.95, fy, 8.6), (side * 7.85, fy * 0.65, 1.8),
                                  sag=0.55, link_len=0.58, link_w=0.34, link_t=0.105, mat_idx=MAT_BRONZE)
        # Dramatic swooping catenary chains connecting upper tower crown to central medallion!
        bm_add_chain_catenary(bm, (side * 5.3, 0.0, 9.5), (side * 1.15, 0.0, 10.55),
                              sag=1.05, link_len=0.52, link_w=0.30, link_t=0.095, mat_idx=MAT_BRONZE)

        # Twin Hanging Incense-Crystal Braziers suspended prominently inside the open archway (Z = 4.3..5.3)!
        hx = side * 3.55
        bm_add_chain_catenary(bm, (hx, 0.0, 7.6), (hx, 0.0, 5.05),
                              sag=0.02, link_len=0.38, link_w=0.22, link_t=0.075, mat_idx=MAT_BRONZE)
        bm_add_lathe(bm, [
            (0.06, 4.15), (0.42, 4.42), (0.56, 4.74), (0.46, 5.00), (0.14, 5.08)
        ], segs=16, center=(hx, 0.0, 0.0), mat_idx=MAT_BRONZE)
        bm_add_icosphere(bm, (hx, 0.0, 4.82), 0.34, subdiv=1, mat_idx=MAT_PRISM, smooth=False)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_chain_portal.fbx",
        target_dims=(16.0, 12.0, 4.0), uv_tile=1.8, is_interactable=False
    )


def build_arch_prism_arch():
    """F5-13 · Arco de Vitral Prismatico (16 x 11.5 x 4 m) — Faceted diamond stained-glass spandrels."""
    bm = new_bm()

    # 1. Twin Clustered Fluted Marble Pilasters reaching cleanly up to Z = 10.1 to support the entablature!
    for side in (-1.0, 1.0):
        px = side * 6.3
        bm_add_box(bm, (px, 0, 0.65), (3.1, 3.6, 1.3), mat_idx=MAT_MARBLE, bevel=0.14)
        bm_add_box(bm, (px, 0, 5.55), (2.4, 2.8, 8.8), mat_idx=MAT_MARBLE, bevel=0.12)
        bm_add_box(bm, (px, 0, 5.25), (1.3, 3.04, 6.8), mat_idx=MAT_BLACK_GLASS, bevel=0.08)
        # 4 engaged fluted marble colonnettes clustering each pier cleanly to cornice
        for dx, dy in ((-1.05, -1.05), (1.05, -1.05), (-1.05, 1.05), (1.05, 1.05)):
            bm_add_lathe(bm, [
                (0.36, 1.25), (0.28, 1.65), (0.26, 9.35), (0.40, 9.85)
            ], segs=12, center=(px + dx, dy, 0.0), mat_idx=MAT_MARBLE, flute_amp=0.02, flute_freq=8)
        bm_add_box(bm, (px, 0, 9.95), (3.0, 3.4, 0.42), mat_idx=MAT_BRONZE, bevel=0.06)

    # 2. True Circular-Arc Gothic Pointed Arch + Stained-Glass Diamond Spandrels (Z = 5.2..10.5)
    bm_add_pointed_arch(bm, (0, 0, 0.0), 10.4, 5.0, 9.75, 2.4, 0.88,
                        mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, segs=18, add_keystone=False)
    # Upper rectangular marble & gilded cornice entablature resting solidly atop piers!
    bm_add_box(bm, (0, 0, 10.52), (15.8, 3.3, 0.68), mat_idx=MAT_MARBLE, bevel=0.10)
    bm_add_box(bm, (0, 0, 10.12), (16.0, 3.45, 0.22), mat_idx=MAT_BRONZE, bevel=0.04)

    # Faceted turquoise-amethyst diamond stained glass spandrels + filigree medallions!
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 4.0, 0, 9.05), (3.4, 1.0, 1.9), mat_idx=MAT_PRISM, bevel=0.08)
        bm_add_rose_window(bm, (side * 4.0, 0, 9.05), 0.88, 1.35, mat_frame=MAT_BRONZE, mat_glass=MAT_PRISM, spokes=8)

    # 3. Three Prism Crystal Spire Finials crowning the cornice (Z = 10.8..11.6)
    for fx, fh, fr in ((-6.3, 1.25, 0.42), (0.0, 1.65, 0.52), (6.3, 1.25, 0.42)):
        bm_add_prism_poly(bm, (fx, 0, 10.95), fr * 1.4, fr * 1.1, 0.35, sides=6, mat_idx=MAT_BRONZE)
        bm_add_crystal_prism(bm, (fx, 0, 11.05), (0, 0, 1), fh, fr, sides=6, mat_idx=MAT_PRISM if fx != 0 else MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_prism_arch.fbx",
        target_dims=(16.0, 11.5, 4.0), uv_tile=1.8, is_interactable=False
    )


def build_arch_labyrinth_arch():
    """F5-14 · Arco do Viaduto de Prisma do Labirinto (18 x 12.5 x 4 m) — Mirrored pylons + prism vault + celestial rings."""
    bm = new_bm()

    # 1. Twin Dramatic Inward-Sweeping Sculptural Marble & Obsidian Mirrored Pylons (span ~17.8m)
    for side in (-1.0, 1.0):
        # Stepped base footing
        bm_add_box(bm, (side * 7.4, 0, 0.65), (3.2, 3.8, 1.3), mat_idx=MAT_MARBLE, bevel=0.14)
        # Swept curving pylon rising inward toward the prism vault
        p_pts = eval_cubic_bezier(
            (side * 7.4, 0, 1.1),
            (side * 7.1, 0, 4.8),
            (side * 5.8, 0, 8.2),
            (side * 2.4, 0, 10.4),
            steps=16
        )
        bm_sweep_tube(bm, p_pts, [1.45 - 0.55 * (k / 16.0) for k in range(17)],
                      segs=8, mat_idx=MAT_MARBLE, aspect=(0.95, 1.15), smooth=False)
        # Recessed obsidian mirror-glass spine inlaid along the outer face
        m_pts = [p + Vector((side * 0.45, 0, 0.25)) for p in p_pts[1:-1]]
        bm_sweep_tube(bm, m_pts, [0.75 - 0.28 * (k / 14.0) for k in range(15)],
                      segs=6, mat_idx=MAT_BLACK_GLASS, aspect=(0.55, 1.35), smooth=False)
        # Diagonal gilded bronze structural bracing ribs
        for k in (4, 8, 12):
            bm_add_ring(bm, p_pts[k], 1.48 - 0.04 * k, 0.26, 0.28, segs=16,
                        rot_euler=(0, side * 0.35, 0), mat_idx=MAT_BRONZE)
        # Outer razor crystal fin jutting upward from each pylon shoulder
        bm_add_crystal_prism(bm, (side * 7.4, 0, 6.2), (side * 0.25, 0, 1.0), 4.6, 0.72, sides=6, mat_idx=MAT_PRISM)

    # 2. Overhead Sculpted Faceted Crystal-Prism Keystone Vault (Z = 8.6..11.4)
    bm_add_box(bm, (0, 0, 10.3), (7.6, 2.8, 1.5), mat_idx=MAT_BRONZE, bevel=0.18)
    # Hanging crystalline stalactite-prism teeth forming the luminous soffit vault!
    for ix, slen, srad in ((-2.4, 1.4, 0.45), (-1.2, 1.9, 0.55), (0.0, 2.4, 0.68), (1.2, 1.9, 0.55), (2.4, 1.4, 0.45)):
        bm_add_crystal_prism(bm, (ix, 0, 10.1), (0, 0, -1), slen, srad, sides=6, tip_ratio=0.45, mat_idx=MAT_PRISM)
    # Upward central prism crown spire
    bm_add_crystal_prism(bm, (0, 0, 10.7), (0, 0, 1), 2.1, 0.72, sides=6, mat_idx=MAT_PRISM)

    # 3. Two Floating Tilted Gilded Celestial Rings crowning the viaduct apex (Z = 11.4..12.6)
    bm_add_ring(bm, (0, 0, 11.2), 3.6, 0.32, 0.26, segs=36, rot_euler=(0.35, 0.15, 0.0), mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, (0, 0, 11.4), 2.5, 0.22, 0.18, segs=32, rot_euler=(-0.42, 0.22, 0.4), mat_idx=MAT_GOLD_GLOW, notches=12)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_labyrinth_arch.fbx",
        target_dims=(18.0, 12.5, 4.0), uv_tile=2.0, is_interactable=False
    )


def build_arch_marble_pillar():
    """F5-15 · Coluna de Marmore Branco e Ouro (3.4 x 11.5 x 3.4 m) — Fluted shaft + crystal capital."""
    bm = new_bm()

    # 1. Multi-Tiered Octagonal Carved Marble Plinth + 4 Gold Corner Buttress Scrolls (Z = 0..1.55)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (1.68, 0.45, False),
        (1.56, 0.16, True),
        (1.36, 0.52, False),
        (1.22, 0.18, True),
        (1.06, 0.24, False),
    ])
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        bm_add_box(bm, (ca * 1.32, sa * 1.32, 0.65), (0.36, 0.52, 0.92),
                   mat_idx=MAT_BRONZE, rot_euler=(0, 0.25, a), bevel=0.05)

    # 2. Gracefully Tapered 16-Fluted Ivory Marble Column Shaft (Z = 1.55..9.05)
    bm_add_lathe(bm, [
        (0.96, 1.55), (0.86, 2.2), (0.82, 5.2), (0.76, 8.2), (0.74, 9.05)
    ], segs=40, mat_idx=MAT_MARBLE, flute_amp=0.065, flute_freq=16)

    # 4 Vertical Brushed-Gold Channel Ribs + Mid-Shaft Astrolabe Collar Medallions
    for i in range(4):
        a = i * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        bm_sweep_tube(bm, [Vector((ca * 0.92, sa * 0.92, 1.6)), Vector((ca * 0.78, sa * 0.78, 9.0))],
                      0.095, segs=6, mat_idx=MAT_BRONZE, smooth=False)
    for cz, cr in ((2.05, 0.92), (5.25, 0.87), (8.65, 0.82)):
        bm_add_ring(bm, (0, 0, cz), cr, 0.14, 0.16, segs=32, mat_idx=MAT_BRONZE, notches=16)

    # 3. Sculpted Flared Corinthian-Lotus Capital cradling a Glowing Prism Crystal Crown (Z = 9.05..11.5)
    bm_add_lathe(bm, [
        (0.76, 9.05), (0.92, 9.45), (1.18, 9.95), (1.32, 10.25), (1.14, 10.35)
    ], segs=28, mat_idx=MAT_MARBLE, flute_amp=0.05, flute_freq=8)
    for i in range(8):
        a = i * math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        p_pts = eval_cubic_bezier((ca * 0.76, sa * 0.76, 9.0), (ca * 1.15, sa * 1.15, 9.65),
                                  (ca * 1.38, sa * 1.38, 10.15), (ca * 1.24, sa * 1.24, 10.45), steps=8)
        bm_sweep_tube(bm, p_pts, 0.085, segs=6, mat_idx=MAT_BRONZE, smooth=False)

    # Radiant Octagonal Faceted Prism Crystal Capital Core + Top Beveled Abacus Slab
    bm_add_prism_poly(bm, (0, 0, 10.75), 0.92, 1.05, 0.88, sides=8, mat_idx=MAT_PRISM, smooth=False)
    bm_add_box(bm, (0, 0, 11.32), (2.75, 2.75, 0.36), mat_idx=MAT_MARBLE, bevel=0.06)
    bm_add_box(bm, (0, 0, 11.12), (2.50, 2.50, 0.14), mat_idx=MAT_BRONZE, bevel=0.03)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_marble_pillar.fbx",
        target_dims=(3.4, 11.5, 3.4), uv_tile=1.6, is_interactable=False
    )


def build_arch_oracle_niche():
    """F5-16 · Nicho de Vidro da Arena do Oraculo (10 x 11 x 5 m) — Pointed Gothic ribbed apse canopy + black-mirror slab."""
    bm = new_bm()

    # 1. Curved Semicircular Stepped Marble Sanctuary Dais (Z = 0..0.95)
    bm_add_box(bm, (0, 0.2, 0.25), (9.8, 4.6, 0.50), mat_idx=MAT_MARBLE, bevel=0.10)
    bm_add_box(bm, (0, 0.4, 0.72), (8.8, 3.9, 0.46), mat_idx=MAT_MARBLE, bevel=0.08)
    bm_add_box(bm, (0, 0.4, 0.96), (8.6, 3.7, 0.10), mat_idx=MAT_BRONZE, bevel=0.02)

    # 2. Concave Curved Apse Wall & 5 Fluted Pilasters with Gilded Cornice Molding (Z = 0.95..7.8)
    segs_arc = 14
    r_out = 4.4
    for i in range(segs_arc):
        a0 = (i / segs_arc) * math.pi
        a1 = ((i + 1) / segs_arc) * math.pi
        am = 0.5 * (a0 + a1)
        w = r_out * (a1 - a0) * 1.06
        bm_add_box(bm, (math.cos(am) * 4.05, -0.6 + math.sin(am) * 2.55, 4.35),
                   (w, 0.68, 6.8), mat_idx=MAT_MARBLE, rot_euler=(0, 0, am - math.pi * 0.5), bevel=0.06)
        # Recessed stained-glass clerestory panels along upper apse drum
        if 2 <= i <= 11 and i % 2 == 0:
            bm_add_box(bm, (math.cos(am) * 3.85, -0.6 + math.sin(am) * 2.40, 6.2),
                       (w * 0.72, 0.35, 2.2), mat_idx=MAT_PRISM, rot_euler=(0, 0, am - math.pi * 0.5), bevel=0.04)

    # 5 Vertical fluted marble apse pilasters + gilded cornice caps + corner pinnacles
    for i in range(5):
        a = (i / 4.0) * math.pi
        px = math.cos(a) * 3.95
        py = -0.6 + math.sin(a) * 2.45
        bm_add_lathe(bm, [(0.42, 0.95), (0.34, 1.35), (0.32, 7.35), (0.48, 7.85)],
                     segs=12, center=(px, py, 0.0), mat_idx=MAT_MARBLE, flute_amp=0.025, flute_freq=8)
        bm_add_ring(bm, (px, py, 7.80), 0.48, 0.14, 0.16, segs=14, mat_idx=MAT_BRONZE)
        if i in (0, 4):
            bm_add_crystal_prism(bm, (px, py, 7.90), (0, 0, 1), 1.65, 0.34, sides=6, mat_idx=MAT_BRONZE)

    # Semicircular gilded cornice band capping apse wall (Z = 7.75)
    corn_pts = [Vector((math.cos(i / 14.0 * math.pi) * 4.18, -0.6 + math.sin(i / 14.0 * math.pi) * 2.68, 7.78)) for i in range(15)]
    bm_sweep_tube(bm, corn_pts, 0.24, segs=8, mat_idx=MAT_BRONZE, smooth=False)

    # 3. SCULPTED POINTED GOTHIC RIBBED OGIVAL APSE CANOPY & PINNACLE SPIRE (ZERO puffy sphere!)
    # Front grand pointed Gothic arch with sculpted rose crest
    bm_add_pointed_arch(bm, (0, -0.65, 0.0), 8.2, 5.8, 9.85, 1.35, 0.76,
                        mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, segs=16, add_keystone=False)
    bm_add_rose_window(bm, (0, -0.78, 9.65), 0.85, 1.15, mat_frame=MAT_BRONZE, mat_glass=MAT_PRISM, spokes=8)

    # Faceted pointed ogival ribbed half-vault converging sharply to apex (0, -0.15, 10.35)!
    apex = Vector((0.0, -0.15, 10.35))
    n_ribs = 7
    rib_curves = []
    for ri in range(n_ribs):
        a = (ri / (n_ribs - 1)) * math.pi
        p0 = Vector((math.cos(a) * 4.10, -0.60 + math.sin(a) * 2.60, 7.78))
        p1 = Vector((math.cos(a) * 3.45, -0.48 + math.sin(a) * 2.15, 9.05))
        p2 = Vector((math.cos(a) * 1.80, -0.30 + math.sin(a) * 1.10, 9.95))
        rpts = eval_cubic_bezier(p0, p1, p2, apex, steps=8)
        rib_curves.append(rpts)
        # Sculpted gilded-bronze Gothic vault rib
        bm_sweep_tube(bm, rpts, [0.22 - 0.10 * (k / 8.0) for k in range(9)], segs=6, mat_idx=MAT_BRONZE, smooth=False)

    # Vault web panels spanning cleanly between adjacent Gothic ribs (alternating marble & glowing crystal ribs!)
    v_marble, v_prism = [], []
    for ri in range(n_ribs - 1):
        c0, c1 = rib_curves[ri], rib_curves[ri + 1]
        for k in range(len(c0) - 1):
            va = bm.verts.new(c0[k])
            vb = bm.verts.new(c1[k])
            vc = bm.verts.new(c1[k + 1])
            vd = bm.verts.new(c0[k + 1])
            try:
                f = bm.faces.new((va, vb, vc, vd))
                (v_prism if ri in (2, 3) else v_marble).append(f)
            except ValueError:
                pass
    _tag_faces(v_marble, MAT_MARBLE, smooth=False)
    _tag_faces(v_prism, MAT_PRISM, smooth=False)

    # Soaring sculpted Gothic pinnacle spire crowning the pointed canopy apex (Z = 10.2..11.4)
    bm_add_ring(bm, apex + Vector((0, 0, 0.05)), 0.52, 0.14, 0.16, segs=16, mat_idx=MAT_BRONZE)
    bm_add_crystal_prism(bm, apex, (0, 0, 1), 1.35, 0.32, sides=6, mat_idx=MAT_GOLD_GLOW)

    # 4. Towering Central Beveled Black-Mirror Glass Monolith Slab inside the Alcove
    bm_add_box(bm, (0, 0.85, 4.75), (3.4, 0.45, 7.2), mat_idx=MAT_BRONZE, bevel=0.08)
    bm_add_box(bm, (0, 0.68, 4.75), (2.8, 0.36, 6.5), mat_idx=MAT_BLACK_GLASS, bevel=0.05)
    bm_add_ring(bm, (0, 0.45, 6.4), 0.82, 0.12, 0.12, segs=24, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_GOLD_GLOW)

    # 5. Twin Flanking Slim Gilded-Bronze & Glowing Prism Candelabras (X = ±3.8, Z = 0.95..5.6)
    for side in (-1.0, 1.0):
        cx, cy = side * 3.85, -1.25
        bm_add_lathe(bm, [
            (0.45, 0.95), (0.34, 1.25), (0.14, 1.85), (0.11, 4.4), (0.38, 4.75), (0.28, 4.9)
        ], segs=16, center=(cx, cy, 0.0), mat_idx=MAT_BRONZE)
        bm_add_crystal_prism(bm, (cx, cy, 4.85), (0, 0, 1), 0.85, 0.22, sides=6, mat_idx=MAT_PRISM)
        for bside in (-1.0, 1.0):
            arm = eval_cubic_bezier((cx, cy, 4.35), (cx + bside * 0.42, cy, 4.30),
                                    (cx + bside * 0.55, cy, 4.65), (cx + bside * 0.55, cy, 4.92), steps=8)
            bm_sweep_tube(bm, arm, 0.045, segs=6, mat_idx=MAT_BRONZE)
            bm_add_crystal_prism(bm, (cx + bside * 0.55, cy, 4.92), (0, 0, 1), 0.48, 0.11, sides=6, mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Architecture/arch_miragem_oracle_niche.fbx",
        target_dims=(10.0, 11.0, 5.0), uv_tile=1.8, is_interactable=False
    )


# =============================================================================
# PART 4A — PROPS & INTERACTABLES [F] (13 MODELS)
# =============================================================================

def build_prop_silence_fountain():
    """F5-22 · Fonte de Silencio [F] (4.8 x 3.6 x 4.8 m) — Octagonal mirror basin + 16-petal crystal lotus."""
    bm = new_bm()

    # 1. Stepped Octagonal Marble Sanctuary Base & Molded Outer Basin Parapet (Z = 0..1.05)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (2.38, 0.24, False),
        (2.26, 0.09, True),
        (2.12, 0.24, False),
    ])
    # Hollow octagonal basin rim wall built from 8 sculpted beveled segments + bronze coping
    for i in range(8):
        a = i * math.pi * 0.25 + math.pi * 0.125
        ca, sa = math.cos(a), math.sin(a)
        bm_add_box(bm, (ca * 1.96, sa * 1.96, 0.80), (0.34, 1.68, 0.48),
                   mat_idx=MAT_MARBLE, rot_euler=(0, 0, a), bevel=0.05)
        bm_add_box(bm, (ca * 1.96, sa * 1.96, 1.06), (0.42, 1.72, 0.10),
                   mat_idx=MAT_BRONZE, rot_euler=(0, 0, a), bevel=0.02)
        # Corner finial pedestal & bronze water-channel spout
        a_c = i * math.pi * 0.25
        cc, sc = math.cos(a_c), math.sin(a_c)
        bm_add_prism_poly(bm, (cc * 2.02, sc * 2.02, 0.84), 0.24, 0.20, 0.62, sides=6, mat_idx=MAT_BRONZE, bevel=0.02)
        bm_add_sphere(bm, (cc * 2.02, sc * 2.02, 1.20), 0.12, segs=10, rings=8, mat_idx=MAT_PRISM)

    # Shimmering mirror-pool water surface inside the octagonal basin
    bm_add_prism_poly(bm, (0, 0, 0.86), 1.88, 1.88, 0.08, sides=16, mat_idx=MAT_BLACK_GLASS)
    bm_add_ring(bm, (0, 0, 0.91), 1.48, 0.14, 0.04, segs=32, mat_idx=MAT_PRISM)

    # 2. Central Fluted Pedestal rising from the Mirror Pool (Z = 0.85..2.15)
    bm_add_lathe(bm, [
        (0.76, 0.86), (0.64, 1.05), (0.42, 1.38), (0.34, 1.72), (0.58, 1.98), (0.72, 2.12)
    ], segs=24, mat_idx=MAT_MARBLE, flute_amp=0.03, flute_freq=12)
    bm_add_ring(bm, (0, 0, 2.06), 0.74, 0.12, 0.10, segs=24, mat_idx=MAT_BRONZE, notches=16)

    # 3. Two Concentric Tiers of 16 Curved Sculpted Lotus Petals (Outer Marble-Gold + Inner Glowing Quartz!)
    for tier, (n_pet, z0, r0, plen, pwid, pitch, mat_p, mat_f) in enumerate([
        (8, 1.82, 0.56, 1.05, 0.30, 0.42, MAT_MARBLE, MAT_BRONZE),
        (8, 2.04, 0.42, 0.92, 0.24, 0.86, MAT_PRISM,  MAT_GOLD_GLOW),
    ]):
        for i in range(n_pet):
            a = i * (2.0 * math.pi / n_pet) + (tier * math.pi / n_pet)
            ca, sa = math.cos(a), math.sin(a)
            orig = Vector((ca * r0, sa * r0, z0))
            pdir = Vector((ca * math.cos(pitch), sa * math.cos(pitch), math.sin(pitch))).normalized()
            pup = Vector((-ca * math.sin(pitch), -sa * math.sin(pitch), math.cos(pitch))).normalized()
            bm_add_stained_wing_feather(bm, orig, pdir, pup, plen, pwid, 0.065, mat_frame=mat_f, mat_vane=mat_p)

    # 4. Levitating Radiant Diamond Prism Core & Twin Tilted Golden Halo Rings (Z = 2.35..3.60)
    bm_add_crystal_prism(bm, (0, 0, 2.32), (0, 0, 1), 1.25, 0.32, sides=6, tip_ratio=0.40, mat_idx=MAT_PRISM)
    bm_add_crystal_prism(bm, (0, 0, 2.55), (0, 0, -1), 0.42, 0.28, sides=6, tip_ratio=0.65, mat_idx=MAT_PRISM)
    bm_add_ring(bm, (0, 0, 2.86), 0.72, 0.065, 0.055, segs=36, rot_euler=(0.35, -0.20, 0.0), mat_idx=MAT_BRONZE, notches=12)
    bm_add_ring(bm, (0, 0, 2.90), 0.52, 0.045, 0.042, segs=28, rot_euler=(-0.42, 0.30, 0.5), mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_silence_fountain.fbx",
        target_dims=(4.8, 3.6, 4.8), uv_tile=1.3, is_interactable=True
    )


def build_beacon_orbital_extraction():
    """F5-23 · Farol de Extracao Orbital [F] (3.4 x 4.6 x 3.4 m)."""
    bm = new_bm()

    # 1. Octagonal Marble & Black-Glass Sanctuary Transponder Plinth (Z = 0..0.72)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (1.68, 0.24, False),
        (1.56, 0.09, True),
        (1.42, 0.28, False),
        (1.30, 0.11, True),
    ])
    bm_add_prism_poly(bm, (0, 0, 0.75), 1.18, 1.18, 0.08, sides=8, mat_idx=MAT_BLACK_GLASS)

    # 4 Angled Gilded-Bronze & Marble Perimeter Anchor Pylons leaning gracefully inward
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        pts = eval_cubic_bezier(
            (ca * 1.48, sa * 1.48, 0.24),
            (ca * 1.38, sa * 1.38, 1.25),
            (ca * 1.05, sa * 1.05, 2.10),
            (ca * 0.68, sa * 0.68, 2.65),
            steps=10
        )
        bm_sweep_tube(bm, pts, [0.18, 0.17, 0.15, 0.14, 0.13, 0.12, 0.11, 0.10, 0.09, 0.08, 0.06],
                      segs=6, mat_idx=MAT_MARBLE, smooth=False)
        bm_add_crystal_prism(bm, pts[-1], (ca * 0.2, sa * 0.2, 1.0), 0.42, 0.075, sides=6, mat_idx=MAT_GOLD_GLOW)

    # 2. Central Fluted Marble-and-Bronze Transponder Mast (Z = 0.72..3.45)
    bm_add_lathe(bm, [
        (0.46, 0.72), (0.34, 1.10), (0.24, 2.05), (0.20, 3.15), (0.32, 3.40)
    ], segs=24, mat_idx=MAT_MARBLE, flute_amp=0.02, flute_freq=12)

    # 4 Graduated Suspended Mirrored-Glass & Gold Harmonic Rings (Z = 1.65..3.75)
    for rz, rr, tilt in ((1.68, 0.92, 0.08), (2.32, 0.78, -0.10), (2.94, 0.64, 0.12), (3.54, 0.52, -0.08)):
        bm_add_ring(bm, (0, 0, rz), rr, 0.11, 0.09, segs=32, rot_euler=(tilt, tilt * 0.6, 0), mat_idx=MAT_BRONZE, notches=12)
        bm_add_ring(bm, (0, 0, rz), rr * 0.84, 0.06, 0.05, segs=28, rot_euler=(-tilt, tilt, 0), mat_idx=MAT_PRISM)

    # 3. Blazing Faceted Turquoise-Gold Beacon Spear & 3 Transmitter Prongs (Z = 3.35..4.60)
    bm_add_crystal_prism(bm, (0, 0, 3.38), (0, 0, 1), 1.24, 0.24, sides=6, tip_ratio=0.38, mat_idx=MAT_PRISM)
    for i in range(3):
        a = i * (2.0 * math.pi / 3.0)
        ca, sa = math.cos(a), math.sin(a)
        p_pts = eval_cubic_bezier((ca * 0.30, sa * 0.30, 3.32), (ca * 0.52, sa * 0.52, 3.72),
                                  (ca * 0.44, sa * 0.44, 4.18), (ca * 0.22, sa * 0.22, 4.46), steps=10)
        bm_sweep_tube(bm, p_pts, [0.055 * (1.0 - 0.55 * (k / 10.0)) for k in range(11)], segs=6, mat_idx=MAT_BRONZE, smooth=False)

    return finalize_and_export_model(
        bm, "Props/beacon_miragem_orbital_extraction.fbx",
        target_dims=(3.4, 4.6, 3.4), uv_tile=1.1, is_interactable=True
    )


def build_checkpoint_miragem_monolith():
    """F5-24 · Monolito de Checkpoint de Marmore e Vidro [F] (2.6 x 3.0 x 2.6 m)."""
    bm = new_bm()

    # 1. Stepped Circular Marble & Gold Dais + 3 Sculpted Gothic Claw Buttresses (Z = 0..0.46)
    bm_add_lathe(bm, [
        (1.28, 0.0), (1.26, 0.18), (1.14, 0.20), (1.10, 0.38), (0.98, 0.42), (0.94, 0.46)
    ], segs=32, mat_idx=MAT_MARBLE)
    bm_add_ring(bm, (0, 0, 0.43), 1.04, 0.12, 0.09, segs=32, mat_idx=MAT_BRONZE, notches=12)
    for i in range(3):
        a = i * (2.0 * math.pi / 3.0) + math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        c_pts = eval_cubic_bezier((ca * 1.18, sa * 1.18, 0.16), (ca * 1.05, sa * 1.05, 0.65),
                                  (ca * 0.72, sa * 0.72, 1.05), (ca * 0.52, sa * 0.52, 1.32), steps=10)
        bm_sweep_tube(bm, c_pts, [0.16 * (1.0 - 0.5 * (k / 10.0)) for k in range(11)], segs=6, mat_idx=MAT_BRONZE, smooth=False)

    # 2. Split Twin Fluted White-Marble Obelisk Frame Columns arching into a Pointed Pinnacle (Z = 0.44..3.00)
    for side in (-1.0, 1.0):
        f_pts = eval_cubic_bezier(
            (side * 0.66, 0.0, 0.44),
            (side * 0.74, 0.0, 1.35),
            (side * 0.62, 0.0, 2.28),
            (side * 0.08, 0.0, 2.94),
            steps=14
        )
        bm_sweep_tube(bm, f_pts, [0.22 - 0.12 * (k / 14.0) for k in range(15)],
                      segs=8, mat_idx=MAT_MARBLE, aspect=(0.85, 1.25), smooth=False)
        # Gilded outer spine molding
        g_pts = [p + Vector((side * 0.10, 0, 0)) for p in f_pts]
        bm_sweep_tube(bm, g_pts, [0.065 * (1.0 - 0.4 * (k / 14.0)) for k in range(15)], segs=6, mat_idx=MAT_BRONZE, smooth=False)
    bm_add_crystal_prism(bm, (0, 0, 2.84), (0, 0, 1), 0.32, 0.11, sides=6, mat_idx=MAT_GOLD_GLOW)

    # 3. Levitating Vertical Faceted Prism Crystal Core + 3 Orbiting Splinters + Tilted Astrolabe Collar
    bm_add_crystal_prism(bm, (0, 0, 1.15), (0, 0, 1), 1.35, 0.28, sides=6, tip_ratio=0.30, mat_idx=MAT_PRISM)
    bm_add_crystal_prism(bm, (0, 0, 1.18), (0, 0, -1), 0.52, 0.28, sides=6, tip_ratio=0.58, mat_idx=MAT_PRISM)
    bm_add_ring(bm, (0, 0, 1.56), 0.54, 0.065, 0.055, segs=32, rot_euler=(0.42, -0.28, 0.0), mat_idx=MAT_GOLD_GLOW, notches=12)
    for i in range(3):
        a = i * (2.0 * math.pi / 3.0) + 0.4
        bm_add_crystal_prism(bm, (math.cos(a) * 0.56, math.sin(a) * 0.56, 1.35 + i * 0.18),
                             (0, 0, 1), 0.36, 0.065, sides=4, mat_idx=MAT_PRISM)

    return finalize_and_export_model(
        bm, "Props/checkpoint_miragem_monolith.fbx",
        target_dims=(2.6, 3.0, 2.6), uv_tile=0.95, is_interactable=True
    )


def build_chest_miragem_reliquary():
    """F5-27 · Bau Relicario da Miragem [F] (2.0 x 1.5 x 1.6 m) — Marble & obsidian coffer with gold clasps."""
    bm = new_bm()

    # 1. Sculpted Claw-Foot Marble Plinth Base (Z = 0..0.24)
    bm_add_box(bm, (0, 0, 0.11), (1.94, 1.46, 0.22), mat_idx=MAT_MARBLE, bevel=0.04)
    for sx in (-0.86, 0.86):
        for sy in (-0.62, 0.62):
            bm_add_sphere(bm, (sx, sy, 0.12), 0.16, segs=12, rings=8, scale=(1.1, 1.1, 0.78), mat_idx=MAT_BRONZE)

    # 2. Beveled Sarcophagus Coffer Body (Z = 0.22..0.96)
    bm_add_box(bm, (0, 0, 0.59), (1.76, 1.28, 0.74), mat_idx=MAT_MARBLE, bevel=0.05)
    # Recessed dark obsidian mirror-glass side panels
    bm_add_box(bm, (0, 0, 0.59), (1.46, 1.32, 0.50), mat_idx=MAT_BLACK_GLASS, bevel=0.03)
    bm_add_box(bm, (0, 0, 0.59), (1.80, 0.96, 0.50), mat_idx=MAT_BLACK_GLASS, bevel=0.03)

    # 4 Hammered Gilded-Bronze Straps wrapping body + Heavy Side Carry Rings
    for bx in (-0.76, -0.26, 0.26, 0.76):
        bm_add_box(bm, (bx, 0, 0.59), (0.14, 1.36, 0.78), mat_idx=MAT_BRONZE, bevel=0.025)
    for side in (-1.0, 1.0):
        bm_add_ring(bm, (side * 0.95, 0, 0.58), 0.18, 0.045, 0.045, segs=16,
                    rot_euler=(0, math.pi * 0.5, 0), mat_idx=MAT_BRONZE)

    # 3. Vaulted Gothic-Arched Domed Lid (Z = 0.94..1.50)
    bm_add_box(bm, (0, 0, 1.00), (1.86, 1.38, 0.14), mat_idx=MAT_BRONZE, bevel=0.03)
    # Curved barrel-vault lid swept along X axis
    lid_pts = [Vector((-0.88 + i * (1.76 / 10.0), 0.0, 1.04)) for i in range(11)]
    lid_prof = [(-0.62, 0.0), (-0.58, 0.18), (-0.38, 0.36), (0.0, 0.44), (0.38, 0.36), (0.58, 0.18), (0.62, 0.0)]
    # Orient lid profile cleanly (note sweep n/b: tangent along +X -> n=(0,0,1), b=(0,-1,0) so build directly!)
    for ix, (x_off, w_x, mat_l) in enumerate([(0.0, 1.72, MAT_MARBLE), (-0.76, 0.15, MAT_BRONZE),
                                               (-0.26, 0.13, MAT_BRONZE), (0.26, 0.13, MAT_BRONZE), (0.76, 0.15, MAT_BRONZE)]):
        # Extruded vaulted arch ribs along X
        sc_y = 1.0 if ix == 0 else 1.05
        sc_z = 1.0 if ix == 0 else 1.07
        bm_add_prism_poly(bm, (x_off, 0, 1.18), 0.64 * sc_y, 0.64 * sc_y, w_x, sides=16,
                          mat_idx=mat_l, rot_euler=(0, math.pi * 0.5, 0), smooth=True)
    # Gold ridge crest along lid apex + 4 corner finials
    bm_add_box(bm, (0, 0, 1.48), (1.78, 0.14, 0.10), mat_idx=MAT_BRONZE, bevel=0.02)
    for sx in (-0.82, 0.82):
        for sy in (-0.58, 0.58):
            bm_add_crystal_prism(bm, (sx, sy, 1.06), (0, 0, 1), 0.24, 0.065, sides=6, mat_idx=MAT_GOLD_GLOW)

    # 4. Front Sculpted Celestial Eye Seal Clasp Lock (facing -Y!)
    bm_add_box(bm, (0, -0.68, 0.94), (0.44, 0.12, 0.48), mat_idx=MAT_BRONZE, bevel=0.03)
    bm_add_ring(bm, (0, -0.75, 0.94), 0.17, 0.04, 0.045, segs=20, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_GOLD_GLOW)
    bm_add_icosphere(bm, (0, -0.76, 0.94), 0.11, subdiv=1, scale=(1.0, 0.55, 1.25), mat_idx=MAT_PRISM, smooth=False)

    return finalize_and_export_model(
        bm, "Props/chest_miragem_reliquary.fbx",
        target_dims=(2.0, 1.5, 1.6), uv_tile=0.85, is_interactable=True
    )


def build_super_chest_oracle_vault():
    """F5-28 · Super Bau Cofre do Oraculo Silencioso [F] (2.4 x 1.9 x 2.0 m) — Celestial vault coffer."""
    bm = new_bm()

    # 1. Grand Stepped Marble & Gold Sanctuary Dais with 4 Corner Buttresses (Z = 0..0.32)
    bm_add_box(bm, (0, 0, 0.10), (2.38, 1.96, 0.20), mat_idx=MAT_MARBLE, bevel=0.04)
    bm_add_box(bm, (0, 0, 0.25), (2.22, 1.80, 0.12), mat_idx=MAT_BRONZE, bevel=0.025)

    # 2. Multi-Layered Obsidian Chessboard & White-Marble Vault Coffer (Z = 0.30..1.18)
    bm_add_box(bm, (0, 0, 0.74), (2.06, 1.56, 0.88), mat_idx=MAT_BLACK_GLASS, bevel=0.06)
    bm_add_box(bm, (0, 0, 0.74), (1.92, 1.62, 0.72), mat_idx=MAT_MARBLE, bevel=0.05)
    bm_add_box(bm, (0, 0, 0.74), (1.56, 1.66, 0.52), mat_idx=MAT_BLACK_GLASS, bevel=0.03)

    # Heavy Winged Corner Guards + Hydraulic Gold Lock Struts + Side Prism Sconces
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            bm_add_box(bm, (sx * 0.98, sy * 0.74, 0.76), (0.28, 0.28, 0.96), mat_idx=MAT_BRONZE, bevel=0.04)
            bm_add_crystal_prism(bm, (sx * 1.02, sy * 0.78, 1.24), (sx * 0.15, sy * 0.15, 1.0), 0.32, 0.085, sides=6, mat_idx=MAT_PRISM)
        bm_add_ring(bm, (sx * 1.12, 0, 0.74), 0.24, 0.055, 0.055, segs=20, rot_euler=(0, math.pi * 0.5, 0), mat_idx=MAT_BRONZE)

    # 3. Imperial Double-Tiered Vaulted Reliquary Lid (Z = 1.18..1.64)
    bm_add_box(bm, (0, 0, 1.22), (2.18, 1.68, 0.14), mat_idx=MAT_BRONZE, bevel=0.03)
    bm_add_box(bm, (0, 0, 1.40), (1.92, 1.44, 0.28), mat_idx=MAT_MARBLE, bevel=0.08)
    bm_add_box(bm, (0, 0, 1.56), (1.58, 1.12, 0.18), mat_idx=MAT_BRONZE, bevel=0.05)
    # 5 arched gold filigree lid ribs
    for bx in (-0.82, -0.41, 0.0, 0.41, 0.82):
        bm_add_box(bm, (bx, 0, 1.44), (0.12, 1.54, 0.36), mat_idx=MAT_BRONZE, bevel=0.025)

    # 4. Miniature Intersecting Celestial Armillary Rings & Blazing Prism Crown Jewel atop Lid (Z = 1.58..1.94)
    crown_c = Vector((0, 0, 1.72))
    bm_add_icosphere(bm, crown_c, 0.18, subdiv=2, scale=(1.0, 1.0, 1.22), mat_idx=MAT_PRISM, smooth=False)
    bm_add_ring(bm, crown_c, 0.34, 0.042, 0.038, segs=28, rot_euler=(0.45, 0.25, 0), mat_idx=MAT_BRONZE, notches=12)
    bm_add_ring(bm, crown_c, 0.28, 0.034, 0.032, segs=24, rot_euler=(-0.55, 0.38, 0.6), mat_idx=MAT_GOLD_GLOW)

    # 5. Oversized Front Radiant Faceted Diamond-Prism Heart Lock (facing -Y!)
    bm_add_box(bm, (0, -0.84, 1.02), (0.62, 0.16, 0.64), mat_idx=MAT_BRONZE, bevel=0.04)
    bm_add_ring(bm, (0, -0.94, 1.02), 0.25, 0.05, 0.05, segs=24, rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_GOLD_GLOW, notches=8)
    bm_add_icosphere(bm, (0, -0.95, 1.02), 0.16, subdiv=2, scale=(0.95, 0.55, 1.35), mat_idx=MAT_PRISM, smooth=False)

    return finalize_and_export_model(
        bm, "Props/super_chest_miragem_oracle_vault.fbx",
        target_dims=(2.4, 1.9, 2.0), uv_tile=0.90, is_interactable=True
    )


def build_prop_mirror_obelisk():
    """F5-25 · Obelisco Espelhado do Tabuleiro (4.2 x 12.5 x 4.2 m) — Obsidian-gold lattice cage + floating spire."""
    bm = new_bm()

    # 1. Stepped Chessboard Marble & Black-Glass Pedestal + 4 Angled Buttress Fins (Z = 0..2.1)
    bm_add_box(bm, (0, 0, 0.45), (4.1, 4.1, 0.90), mat_idx=MAT_MARBLE, bevel=0.12)
    bm_add_box(bm, (0, 0, 1.05), (3.5, 3.5, 0.30), mat_idx=MAT_BRONZE, bevel=0.06)
    bm_add_box(bm, (0, 0, 1.62), (3.0, 3.0, 0.85), mat_idx=MAT_BLACK_GLASS, bevel=0.10)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        bm_add_box(bm, (ca * 1.95, sa * 1.95, 1.15), (0.55, 0.95, 2.1),
                   mat_idx=MAT_MARBLE, rot_euler=(0, 0.24, a), bevel=0.06)

    # 2. Four Slender Tapered Obsidian-and-Gold Lattice Corner Cage Ribs (Z = 1.9..10.2)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            Vector((ca * 1.62, sa * 1.62, 1.85)),
            Vector((ca * 1.32, sa * 1.32, 5.2)),
            Vector((ca * 1.02, sa * 1.02, 8.6)),
            Vector((ca * 0.72, sa * 0.72, 10.2)),
        ]
        bm_sweep_tube(bm, pts, [0.30, 0.24, 0.19, 0.14], segs=6, mat_idx=MAT_BLACK_GLASS, smooth=False)
        g_pts = [p + Vector((ca * 0.14, sa * 0.14, 0)) for p in pts]
        bm_sweep_tube(bm, g_pts, [0.12, 0.10, 0.08, 0.06], segs=6, mat_idx=MAT_BRONZE, smooth=False)

    # 4 Horizontal Gilded Geometric Collar Frames bracing the hollow lattice cage
    for cz, cw in ((3.2, 2.45), (5.6, 2.10), (8.0, 1.72), (10.0, 1.32)):
        bm_add_ring(bm, (0, 0, cz), cw * 0.64, 0.18, 0.22, segs=4, rot_euler=(0, 0, math.pi * 0.25), mat_idx=MAT_BRONZE)

    # 3. Floating Faceted Crystal Prism Spire piercing up the hollow axis + Tilted Halo Ring (Z = 2.6..12.5)
    bm_add_crystal_prism(bm, (0, 0, 4.2), (0, 0, 1), 8.3, 0.72, sides=6, tip_ratio=0.26, mat_idx=MAT_PRISM)
    bm_add_crystal_prism(bm, (0, 0, 4.3), (0, 0, -1), 1.85, 0.72, sides=6, tip_ratio=0.65, mat_idx=MAT_PRISM)
    bm_add_ring(bm, (0, 0, 10.75), 1.38, 0.14, 0.12, segs=36, rot_euler=(0.38, -0.25, 0.0), mat_idx=MAT_GOLD_GLOW, notches=12)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_mirror_obelisk.fbx",
        target_dims=(4.2, 12.5, 4.2), uv_tile=1.6, is_interactable=False
    )


def build_prop_vitrified_shard():
    """F5-26 · Lasca Gigante de Areia Vitrificada (14 x 24 x 14 m) — Cohesive organic desert-glass crystal eruption."""
    bm = new_bm()

    # 1. Wind-Sculpted Stratified Vitrified Sandstone Dune Mound (grounded organically at Z = 0..4.2, ZERO eye-notches!)
    dune_prof = [
        (7.1, 0.0), (6.7, 0.65), (6.0, 1.35), (5.2, 2.05),
        (4.2, 2.75), (3.1, 3.45), (2.0, 3.95), (0.8, 4.25)
    ]
    bm_add_lathe(bm, dune_prof, segs=48, mat_idx=MAT_SAND, flute_amp=0.58, flute_freq=7, smooth=True)

    # Organic radiating wind-scoured sandstone & molten obsidian-glass ridges hugging the dune floor
    for i in range(12):
        a = i * (2.0 * math.pi / 12.0) + 0.12
        ca, sa = math.cos(a), math.sin(a)
        sp_pts = [
            Vector((ca * 1.2, sa * 1.2, 3.6)),
            Vector((ca * 3.2, sa * 3.2, 2.2)),
            Vector((ca * 5.0, sa * 5.0, 0.95)),
            Vector((ca * 6.8, sa * 6.8, 0.10)),
        ]
        bm_sweep_tube(bm, sp_pts, [1.05, 0.85, 0.58, 0.22], segs=7,
                      mat_idx=MAT_SAND if i % 3 != 0 else MAT_BLACK_GLASS, aspect=(0.72, 1.38), smooth=False)

    # 2. COHESIVE MULTI-FACETED VITRIFIED QUARTZ & SANDSTONE CRYSTAL ERUPTION (100% grounded, ZERO floating splinters!)
    # Primary sweeping razor-faceted crystal sheaf leaning dynamically along (+X, +Y) like wind-fused lightning glass!
    cluster_specs = [
        # (base_pos, direction, length, radius, sides, tip_ratio, mat)
        # Towering 24m master crystal blade (base wrapped tightly by flanking quartz & vitrified sandstone ribs)
        ((-0.8, -0.4, 0.4), ( 0.18,  0.10, 1.00), 24.0, 2.35, 6, 0.34, MAT_PRISM),
        (( 0.8, -0.9, 0.3), ( 0.28, -0.14, 1.00), 18.8, 1.85, 6, 0.38, MAT_PRISM),
        ((-1.8,  0.9, 0.3), (-0.22,  0.20, 1.00), 17.6, 1.75, 6, 0.36, MAT_PRISM),
        (( 1.5,  1.2, 0.3), ( 0.30,  0.24, 1.00), 15.2, 1.55, 6, 0.40, MAT_BLACK_GLASS),
        ((-1.9, -1.6, 0.2), (-0.30, -0.22, 1.00), 13.4, 1.45, 5, 0.42, MAT_SAND),
        (( 0.1,  2.1, 0.2), ( 0.08,  0.38, 1.00), 12.6, 1.35, 6, 0.38, MAT_PRISM),
        (( 2.4, -0.3, 0.2), ( 0.42, -0.05, 1.00), 11.8, 1.28, 6, 0.40, MAT_SAND),
        ((-0.4, -2.5, 0.2), (-0.08, -0.44, 1.00), 11.2, 1.25, 5, 0.42, MAT_PRISM),
        # Mid-height fused sandstone & obsidian crystal shoulder spurs tightly sheathing the eruption base
        ((-2.8,  0.1, 0.1), (-0.48,  0.04, 1.00),  9.8, 1.25, 5, 0.44, MAT_SAND),
        (( 2.6,  1.9, 0.1), ( 0.44,  0.34, 1.00),  9.2, 1.15, 6, 0.42, MAT_PRISM),
        (( 1.9, -2.6, 0.1), ( 0.34, -0.46, 1.00),  8.8, 1.12, 6, 0.44, MAT_BLACK_GLASS),
        ((-2.1,  2.6, 0.1), (-0.36,  0.44, 1.00),  8.4, 1.08, 5, 0.44, MAT_SAND),
        # Lower razor crystal teeth erupting around the dune perimeter (all cleanly rooted in the dune!)
        ((-3.8, -1.8, 0.0), (-0.62, -0.28, 0.90),  6.6, 0.95, 5, 0.46, MAT_PRISM),
        (( 3.9, -1.6, 0.0), ( 0.60, -0.26, 0.90),  6.4, 0.92, 5, 0.46, MAT_SAND),
        (( 0.8,  3.8, 0.0), ( 0.14,  0.64, 0.88),  6.2, 0.90, 6, 0.45, MAT_BLACK_GLASS),
        ((-1.2, -3.9, 0.0), (-0.22, -0.62, 0.88),  6.0, 0.88, 5, 0.46, MAT_SAND),
        # Subtle gilded mineral quartz veins embedded tightly inside the crystal cluster base
        (( 0.5, -0.1, 0.5), ( 0.22,  0.06, 1.00), 10.6, 0.72, 6, 0.42, MAT_BRONZE),
        ((-0.9,  0.6, 0.5), (-0.14,  0.18, 1.00),  9.4, 0.65, 6, 0.44, MAT_BRONZE),
    ]
    for pos, d, ln, rd, sides, tip_r, mt in cluster_specs:
        bm_add_crystal_prism(bm, pos, d, ln, rd, sides=sides, tip_ratio=tip_r, taper=0.76, mat_idx=mt)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_vitrified_shard.fbx",
        target_dims=(14.0, 24.0, 14.0), uv_tile=3.0, is_interactable=False
    )


def build_prop_celestial_armillary():
    """F5-29 · Esfera Armilar Celestial do Oraculo (4.2 x 5.2 x 4.2 m) — 5 interlocking astronomical rings."""
    bm = new_bm()

    # 1. Stepped Circular Marble & Gold Astronomical Dais (Z = 0..0.75)
    bm_add_lathe(bm, [
        (1.88, 0.0), (1.84, 0.24), (1.68, 0.28), (1.62, 0.56), (1.42, 0.62), (1.36, 0.74)
    ], segs=36, mat_idx=MAT_MARBLE)
    bm_add_ring(bm, (0, 0, 0.66), 1.50, 0.14, 0.10, segs=36, mat_idx=MAT_BRONZE, notches=16)

    # 2. Fluted Marble Pedestal + 4 Scrolled Zodiac Bracket Legs + Gilded Cradle Fork (Z = 0.72..2.25)
    bm_add_lathe(bm, [
        (0.68, 0.72), (0.48, 0.96), (0.40, 1.56), (0.58, 1.88), (0.46, 2.02)
    ], segs=24, mat_idx=MAT_MARBLE, flute_amp=0.025, flute_freq=12)
    for i in range(4):
        a = i * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        leg = eval_cubic_bezier((ca * 1.48, sa * 1.48, 0.34), (ca * 1.25, sa * 1.25, 1.05),
                                (ca * 0.75, sa * 0.75, 1.45), (ca * 0.48, sa * 0.48, 1.82), steps=10)
        bm_sweep_tube(bm, leg, [0.14, 0.13, 0.12, 0.11, 0.10, 0.10, 0.09, 0.09, 0.08, 0.08, 0.07],
                      segs=8, mat_idx=MAT_BRONZE, smooth=True)
        # Cradle fork curving up to hold outer horizon ring
        cr = eval_cubic_bezier((ca * 0.42, sa * 0.42, 1.94), (ca * 1.15, sa * 1.15, 2.18),
                               (ca * 1.62, sa * 1.62, 2.75), (ca * 1.66, sa * 1.66, 3.55), steps=12)
        bm_sweep_tube(bm, cr, 0.075, segs=8, mat_idx=MAT_BRONZE, smooth=True)

    # 3. Five Interlocking Beveled Gilded-Bronze Astronomical Rings (centered at Z = 3.55)
    sc = Vector((0.0, 0.0, 3.55))
    bm_add_ring(bm, sc, 1.66, 0.15, 0.11, segs=48, rot_euler=(0.0, 0.0, 0.0), mat_idx=MAT_BRONZE, notches=24)
    bm_add_ring(bm, sc, 1.50, 0.13, 0.10, segs=44, rot_euler=(math.pi * 0.5, 0.0, 0.0), mat_idx=MAT_BRONZE, notches=20)
    bm_add_ring(bm, sc, 1.32, 0.12, 0.09, segs=40, rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), mat_idx=MAT_BRONZE, notches=16)
    bm_add_ring(bm, sc, 1.12, 0.11, 0.08, segs=36, rot_euler=(0.48, 0.34, 0.2), mat_idx=MAT_GOLD_GLOW, notches=16)
    bm_add_ring(bm, sc, 0.88, 0.085, 0.07, segs=32, rot_euler=(-0.55, 0.44, 0.8), mat_idx=MAT_BRONZE, notches=12)

    # 4. Faceted Geodesic Mirrored Oracle Orb + Diagonal Meridian Axis Spear (Z = 2.0..5.20)
    bm_add_icosphere(bm, sc, 0.54, subdiv=2, mat_idx=MAT_PRISM, smooth=False)
    axis_dir = Vector((0.24, -0.18, 0.95)).normalized()
    bm_sweep_tube(bm, [sc - axis_dir * 1.55, sc + axis_dir * 1.62], 0.045, segs=8, mat_idx=MAT_BRONZE)
    bm_add_crystal_prism(bm, sc + axis_dir * 1.48, axis_dir, 0.36, 0.095, sides=6, mat_idx=MAT_GOLD_GLOW)
    # 4 cardinal outer pointer finials on horizon ring
    for i in range(4):
        a = i * math.pi * 0.5
        bm_add_crystal_prism(bm, sc + Vector((math.cos(a) * 1.72, math.sin(a) * 1.72, 0)),
                             (math.cos(a), math.sin(a), 0), 0.34, 0.075, sides=4, mat_idx=MAT_BRONZE)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_celestial_armillary.fbx",
        target_dims=(4.2, 5.2, 4.2), uv_tile=1.2, is_interactable=False
    )


def build_prop_oracle_lectern():
    """F5-30 · Pulpito Holografico do Oraculo (3.0 x 2.2 x 2.4 m) — Marble-gold lectern + prophecy hologram."""
    bm = new_bm()

    # 1. Stepped Beveled Marble Plinth (Z = 0..0.28)
    bm_add_box(bm, (0, 0, 0.10), (2.85, 2.15, 0.20), mat_idx=MAT_MARBLE, bevel=0.04)
    bm_add_box(bm, (0, 0, 0.23), (2.55, 1.85, 0.09), mat_idx=MAT_BRONZE, bevel=0.02)

    # 2. Twin Sculpted Scroll Marble-and-Gold Stanchion Legs + Gothic Stretcher Arch (Z = 0.26..1.26)
    for side in (-1.0, 1.0):
        lx = side * 0.98
        bm_add_box(bm, (lx, 0.0, 0.76), (0.38, 1.15, 0.98), mat_idx=MAT_MARBLE, bevel=0.06)
        bm_add_box(bm, (lx, 0.0, 0.76), (0.44, 0.52, 0.78), mat_idx=MAT_BLACK_GLASS, bevel=0.03)
        # Curved bronze scroll volutes front & back of leg
        for fy in (-0.64, 0.64):
            sc_pts = eval_cubic_bezier((lx, fy * 1.2, 0.28), (lx, fy * 1.35, 0.62),
                                       (lx, fy * 0.95, 0.98), (lx, fy * 1.12, 1.24), steps=10)
            bm_sweep_tube(bm, sc_pts, 0.068, segs=8, mat_idx=MAT_BRONZE, smooth=True)
    # Stretcher arch linking legs
    bm_add_pointed_arch(bm, (0, 0, 0.26), 1.65, 0.42, 0.88, 0.42, 0.18, mat_main=MAT_MARBLE, mat_trim=MAT_BRONZE, segs=10)

    # 3. Broad Angled Obsidian-Mirror & Gilded-Bronze Reading Desk Slab (tilt 22 deg toward -Y!)
    tilt = 0.36
    desk_c = Vector((0.0, 0.0, 1.36))
    bm_add_box(bm, desk_c, (2.72, 1.54, 0.16), mat_idx=MAT_BRONZE, rot_euler=(-tilt, 0, 0), bevel=0.03)
    bm_add_box(bm, desk_c + Vector((0, -0.02, 0.04)), (2.42, 1.26, 0.12), mat_idx=MAT_BLACK_GLASS, rot_euler=(-tilt, 0, 0), bevel=0.02)
    # Sculpted gold book-stop rail along front lip + twin side scroll trays
    bm_add_box(bm, desk_c + Vector((0, -0.68, -0.18)), (2.68, 0.10, 0.14), mat_idx=MAT_BRONZE, rot_euler=(-tilt, 0, 0), bevel=0.02)
    for side in (-1.0, 1.0):
        bm_add_crystal_prism(bm, (side * 1.32, 0.56, 1.56), (0, 0, 1), 0.34, 0.075, sides=6, mat_idx=MAT_PRISM)

    # 4. Hovering 3D Crystalline Prophecy Hologram Diagram above Mirror Slab (Z = 1.55..2.22)
    holo_c = Vector((0.0, -0.05, 1.84))
    bm_add_ring(bm, holo_c, 0.48, 0.036, 0.030, segs=32, rot_euler=(0.35, 0.18, 0), mat_idx=MAT_GOLD_GLOW, notches=12)
    bm_add_ring(bm, holo_c, 0.34, 0.028, 0.024, segs=28, rot_euler=(-0.55, 0.42, 0.4), mat_idx=MAT_PRISM, notches=8)
    bm_add_icosphere(bm, holo_c, 0.17, subdiv=2, scale=(1.0, 1.0, 1.35), mat_idx=MAT_PRISM, smooth=False)
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        bm_add_crystal_prism(bm, holo_c + Vector((math.cos(a) * 0.52, math.sin(a) * 0.42, 0.02)),
                             (math.cos(a), math.sin(a), 0.35), 0.24, 0.042, sides=4, mat_idx=MAT_GOLD_GLOW)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_oracle_lectern.fbx",
        target_dims=(3.0, 2.2, 2.4), uv_tile=0.95, is_interactable=False
    )


def build_prop_oracle_statue():
    """F5-31 · Estatua de Monge Silencioso / Guardiao Alado (3.2 x 6.2 x 3.2 m) — Winged blindfolded guardian."""
    bm = new_bm()

    # 1. Monumental Carved Octagonal Marble & Gold Pedestal with Black-Glass Plaques (Z = 0..1.78)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (1.56, 0.36, False),
        (1.42, 0.14, True),
        (1.18, 0.96, False),
        (1.30, 0.16, True),
        (1.22, 0.16, False),
    ])
    for i in range(4):
        a = i * math.pi * 0.5
        bm_add_box(bm, (math.cos(a) * 1.12, math.sin(a) * 1.12, 0.96), (0.14, 0.68, 0.72),
                   mat_idx=MAT_BLACK_GLASS, rot_euler=(0, 0, a), bevel=0.02)

    # 2. Sculpted 4.4m Robed Monastic Guardian Figure (Z = 1.78..5.75)
    # Deeply pleated carved marble robes cascading onto the pedestal
    bm_add_draped_robe(bm, 1.78, 3.72, 0.86, 0.44, folds=14, fold_depth=0.065,
                       segs=52, rings_n=14, sway_y=0.06, mat_idx=MAT_MARBLE, scale_xy=(1.02, 0.88), trim_mat=MAT_BRONZE)
    # Upper sculpted torso & broad monastic mantle shoulders
    bm_add_lathe(bm, [
        (0.44, 3.68), (0.48, 4.08), (0.58, 4.48), (0.56, 4.72), (0.30, 4.92)
    ], segs=28, scale_xy=(1.08, 0.80), mat_idx=MAT_MARBLE, flute_amp=0.025, flute_freq=10)
    bm_add_ring(bm, (0, 0, 3.74), 0.47, 0.09, 0.12, segs=28, mat_idx=MAT_BRONZE, notches=12)

    # Sculpted draped arms & hands cradling an Open Mirror-Glass Prophetic Tome across chest!
    for side in (-1.0, 1.0):
        a_pts = eval_cubic_bezier(
            (side * 0.56, 0.0, 4.66),
            (side * 0.72, -0.18, 4.18),
            (side * 0.58, -0.48, 3.88),
            (side * 0.28, -0.58, 3.98),
            steps=12
        )
        bm_sweep_tube(bm, a_pts, [0.18, 0.20, 0.22, 0.23, 0.23, 0.22, 0.20, 0.19, 0.17, 0.14, 0.11, 0.095, 0.085],
                      segs=12, mat_idx=MAT_MARBLE, smooth=True)
        bm_add_sphere(bm, a_pts[-1], 0.095, segs=12, rings=8, mat_idx=MAT_PORCELAIN)

    # Open Hinged Mirror-Glass & Glowing Prism Book held horizontally across chest
    book_c = Vector((0.0, -0.62, 4.10))
    for side in (-1.0, 1.0):
        bm_add_box(bm, book_c + Vector((side * 0.24, -0.04, 0.0)), (0.48, 0.08, 0.62),
                   mat_idx=MAT_BRONZE, rot_euler=(-0.38, 0, side * 0.28), bevel=0.018)
        bm_add_box(bm, book_c + Vector((side * 0.23, -0.075, 0.0)), (0.40, 0.04, 0.52),
                   mat_idx=MAT_PRISM, rot_euler=(-0.38, 0, side * 0.28), bevel=0.01)

    # 3. Serene Noble Head, Sculpted Golden Blindfold & Vertical Crescent Halo (Z = 4.90..6.20)
    bm_add_prism_poly(bm, (0, 0, 5.02), 0.15, 0.14, 0.24, sides=16, mat_idx=MAT_PORCELAIN, smooth=True)
    hc = Vector((0.0, -0.04, 5.32))
    bm_add_sphere(bm, hc, 0.26, segs=22, rings=16, scale=(0.88, 0.96, 1.18), mat_idx=MAT_PORCELAIN)
    bm_add_box(bm, hc + Vector((0, -0.24, -0.03)), (0.055, 0.08, 0.12), mat_idx=MAT_PORCELAIN, bevel=0.015)
    # Sculpted gilded blindfold band + eye crest
    bm_add_lathe(bm, [
        (0.245, -0.065), (0.268, -0.055), (0.268, 0.055), (0.245, 0.065)
    ], segs=28, center=hc + Vector((0, -0.01, 0.03)), scale_xy=(0.94, 1.02), mat_idx=MAT_BRONZE)
    # Vertical Golden Crescent Halo crowning the statue (Z = 5.3..6.20)
    bm_add_ring(bm, hc + Vector((0, 0.16, 0.16)), 0.64, 0.085, 0.07, segs=36,
                rot_euler=(math.pi * 0.5, 0, 0), mat_idx=MAT_BRONZE, notches=16)
    bm_add_crystal_prism(bm, hc + Vector((0, 0.16, 0.80)), (0, 0, 1), 0.28, 0.065, sides=6, mat_idx=MAT_GOLD_GLOW)

    # 4. Pair of Sweeping Architectural Carved Marble & Gold Feathered Wings (10 feathers per wing!)
    for side in (-1.0, 1.0):
        w_root = Vector((side * 0.36, 0.28, 4.58))
        spar = eval_cubic_bezier(
            w_root,
            w_root + Vector((side * 0.55, 0.25, 0.68)),
            w_root + Vector((side * 1.08, 0.55, 1.15)),
            w_root + Vector((side * 1.32, 0.78, 1.38)),
            steps=12
        )
        bm_sweep_tube(bm, spar, [0.12 * (1.0 - 0.55 * (k / 12.0)) for k in range(13)], segs=8, mat_idx=MAT_BRONZE, smooth=True)
        for fi in range(10):
            t = fi / 9.0
            orig = spar[int(1 + t * 10)]
            flen = 0.95 + 0.78 * math.sin(t * math.pi * 0.85)
            fdir = Vector((side * (0.28 + 0.42 * t), 0.36 + 0.25 * t, -0.78 + 0.55 * t)).normalized()
            fup = Vector((-side * 0.35, 0.90, 0.22)).normalized()
            bm_add_stained_wing_feather(bm, orig, fdir, fup, flen, 0.16, 0.045,
                                        mat_frame=MAT_BRONZE, mat_vane=MAT_MARBLE if fi % 3 != 0 else MAT_PRISM)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_oracle_statue.fbx",
        target_dims=(3.2, 6.2, 3.2), uv_tile=1.3, is_interactable=False
    )


def build_prop_prism_lamp():
    """F5-32 · Luminaria Dourada Prismatica (1.6 x 5.4 x 1.6 m) — Imperial gold streetlamp + crystal flame."""
    bm = new_bm()

    # 1. Carved Octagonal Marble & Bronze Pedestal Base + 4 Scrolled Feet (Z = 0..1.02)
    bm_add_octagonal_plinth(bm, (0, 0), 0.0, [
        (0.74, 0.24, False),
        (0.62, 0.10, True),
        (0.48, 0.52, False),
        (0.42, 0.12, True),
    ])
    for i in range(4):
        a = i * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        pts = eval_cubic_bezier((ca * 0.72, sa * 0.72, 0.14), (ca * 0.68, sa * 0.68, 0.55),
                                (ca * 0.46, sa * 0.46, 0.80), (ca * 0.24, sa * 0.24, 1.02), steps=8)
        bm_sweep_tube(bm, pts, 0.068, segs=6, mat_idx=MAT_BRONZE, smooth=True)

    # 2. Slender Fluted Gilded-Bronze & Marble Standard + Swan-Neck Filigree Brackets (Z = 0.98..4.12)
    bm_add_lathe(bm, [
        (0.24, 0.98), (0.17, 1.35), (0.14, 2.45), (0.21, 2.65),
        (0.14, 2.85), (0.12, 3.85), (0.26, 4.08), (0.36, 4.16)
    ], segs=20, mat_idx=MAT_BRONZE, flute_amp=0.012, flute_freq=10)
    bm_add_ring(bm, (0, 0, 2.65), 0.24, 0.06, 0.06, segs=20, mat_idx=MAT_MARBLE)

    # 4 S-Curved Swan-Neck Filigree Brackets supporting the lantern crown
    for i in range(4):
        a = i * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        sc = eval_cubic_bezier((ca * 0.13, sa * 0.13, 3.45), (ca * 0.52, sa * 0.52, 3.68),
                               (ca * 0.64, sa * 0.64, 4.05), (ca * 0.44, sa * 0.44, 4.22), steps=10)
        bm_sweep_tube(bm, sc, 0.036, segs=6, mat_idx=MAT_BRONZE, smooth=True)

    # 3. Hexagonal Gothic Open-Cage Lantern Crown enclosing a Glowing Prism Crystal Flame (Z = 4.14..5.40)
    bm_add_ring(bm, (0, 0, 4.18), 0.42, 0.08, 0.07, segs=6, mat_idx=MAT_BRONZE)
    bm_add_ring(bm, (0, 0, 4.96), 0.48, 0.09, 0.08, segs=6, mat_idx=MAT_BRONZE)
    for i in range(6):
        a = i * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        rib = eval_cubic_bezier((ca * 0.40, sa * 0.40, 4.18), (ca * 0.52, sa * 0.52, 4.55),
                                (ca * 0.48, sa * 0.48, 4.94), (ca * 0.06, sa * 0.06, 5.34), steps=10)
        bm_sweep_tube(bm, rib, 0.034, segs=6, mat_idx=MAT_BRONZE, smooth=False)
    # Radiant faceted crystal-prism lantern flame inside cage + spire tip
    bm_add_crystal_prism(bm, (0, 0, 4.24), (0, 0, 1), 0.72, 0.22, sides=6, tip_ratio=0.45, mat_idx=MAT_GOLD_GLOW)
    bm_add_icosphere(bm, (0, 0, 4.56), 0.22, subdiv=2, scale=(0.85, 0.85, 1.35), mat_idx=MAT_PRISM, smooth=False)
    bm_add_crystal_prism(bm, (0, 0, 5.24), (0, 0, 1), 0.24, 0.055, sides=6, mat_idx=MAT_BRONZE)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_prism_lamp.fbx",
        target_dims=(1.6, 5.4, 1.6), uv_tile=0.85, is_interactable=False
    )


def build_prop_glass_tree():
    """F5-33 · Arvore Esculpida de Vidro e Ouro (5.0 x 8.5 x 5.0 m) — Twisted bronze trunk + 150+ glass crystal leaves."""
    bm = new_bm()

    # 1. Six Sinuous Gnarled Gilded-Bronze Buttress Roots firmly planted at Z = 0.0
    for i in range(6):
        a = i * (2.0 * math.pi / 6.0) + 0.2
        ca, sa = math.cos(a), math.sin(a)
        r_pts = eval_cubic_bezier(
            (ca * 0.30, sa * 0.30, 1.15),
            (ca * 0.65 - sa * 0.18, sa * 0.65 + ca * 0.18, 0.58),
            (ca * 1.12 + sa * 0.14, sa * 1.12 - ca * 0.14, 0.16),
            (ca * 1.48, sa * 1.48, 0.03),
            steps=10
        )
        bm_sweep_tube(bm, r_pts, [0.22 * (1.0 - 0.72 * (k / 10.0)) for k in range(11)], segs=8, mat_idx=MAT_BRONZE, smooth=True)

    # 2. Gracefully Twisted Organic Gilded-Bronze Main Trunk (Z = 0.05..3.95)
    trunk_pts = eval_cubic_bezier((0.0, 0.0, 0.04), (0.28, -0.18, 1.35), (-0.22, 0.24, 2.75), (0.08, -0.05, 3.95), steps=18)
    trunk_rads = [0.46 - 0.22 * (k / 18.0) for k in range(19)]
    bm_sweep_tube(bm, trunk_pts, trunk_rads, segs=14, mat_idx=MAT_BRONZE, rib_amp=0.14, rib_freq=6, smooth=True)

    # 3. Five Sweeping Primary Boughs & 15 Forked Secondary Branches + 150+ Faceted Glass Crystal Leaf Clusters!
    bough_tips = []
    for bi in range(5):
        a = bi * (2.0 * math.pi / 5.0) + 0.35
        ca, sa = math.cos(a), math.sin(a)
        z_start = 3.1 + (bi % 3) * 0.38
        b_rad_out = 1.65 + (bi % 2) * 0.45
        z_end = 6.2 + (bi % 3) * 0.55
        b_pts = eval_cubic_bezier(
            (ca * 0.18, sa * 0.18, z_start),
            (ca * b_rad_out * 0.55 - sa * 0.28, sa * b_rad_out * 0.55 + ca * 0.28, z_start + 1.15),
            (ca * b_rad_out * 0.92 + sa * 0.18, sa * b_rad_out * 0.92 - ca * 0.18, z_end - 0.55),
            (ca * b_rad_out, sa * b_rad_out, z_end),
            steps=12
        )
        bm_sweep_tube(bm, b_pts, [0.18 * (1.0 - 0.65 * (k / 12.0)) for k in range(13)], segs=8, mat_idx=MAT_BRONZE, smooth=True)
        bough_tips.append((b_pts[-1], Vector((ca, sa, 0.5)).normalized()))

        # 3 Secondary forked twigs branching off each primary bough
        for si in range(3):
            idx = 5 + si * 3
            a2 = a + (si - 1) * 0.68
            c2, s2 = math.cos(a2), math.sin(a2)
            t0 = b_pts[idx]
            t3 = t0 + Vector((c2 * 0.95, s2 * 0.95, 0.95 + (si % 2) * 0.55))
            t_pts = eval_cubic_bezier(t0, t0 + Vector((c2 * 0.45, s2 * 0.45, 0.45)),
                                      t3 - Vector((c2 * 0.25, s2 * 0.25, 0.15)), t3, steps=8)
            bm_sweep_tube(bm, t_pts, [0.08 * (1.0 - 0.65 * (k / 8.0)) for k in range(9)], segs=6, mat_idx=MAT_BRONZE, smooth=True)
            bough_tips.append((t3, Vector((c2, s2, 0.6)).normalized()))

    # Central crown spire bough reaching Z = 7.9
    top_pts = eval_cubic_bezier((0.08, -0.05, 3.85), (-0.12, 0.15, 5.2), (0.14, -0.10, 6.6), (0.0, 0.0, 7.65), steps=12)
    bm_sweep_tube(bm, top_pts, [0.16 * (1.0 - 0.65 * (k / 12.0)) for k in range(13)], segs=8, mat_idx=MAT_BRONZE, smooth=True)
    bough_tips.append((Vector((0.0, 0.0, 7.65)), Vector((0, 0, 1))))

    # Shimmering Diamond/Teardrop Crystalline Glass Leaf Clusters (~168 faceted crystal blossoms!)
    for ti, (tip, tdir) in enumerate(bough_tips):
        for li in range(8):
            la = li * (2.0 * math.pi / 8.0) + ti * 0.7
            rad_l = 0.22 + (li % 3) * 0.18
            off = Vector((math.cos(la) * rad_l, math.sin(la) * rad_l, 0.12 + (li % 2) * 0.24 - 0.10 * (li % 3)))
            ldir = (off.normalized() + Vector((0, 0, 0.45))).normalized()
            lmat = MAT_PRISM if (ti + li) % 3 != 0 else (MAT_PORCELAIN if li % 2 == 0 else MAT_GOLD_GLOW)
            bm_add_crystal_prism(bm, tip + off * 0.45, ldir, 0.56 + (li % 3) * 0.14, 0.15, sides=4, tip_ratio=0.45, mat_idx=lmat)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_glass_tree.fbx",
        target_dims=(5.0, 8.5, 5.0), uv_tile=1.4, is_interactable=False
    )


def build_prop_marble_bench():
    """F5-34 · Banco de Marmore e Cristal (3.2 x 1.6 x 1.6 m) — Cloister bench with gold armrests & prism strip."""
    bm = new_bm()

    # 1. Twin Sculpted Scroll Marble & Gilded-Bronze Pedestal Legs + Under-Stretcher (Z = 0..0.54)
    for side in (-1.0, 1.0):
        lx = side * 1.24
        bm_add_box(bm, (lx, 0, 0.08), (0.42, 1.06, 0.16), mat_idx=MAT_MARBLE, bevel=0.03)
        bm_add_box(bm, (lx, 0, 0.30), (0.30, 0.86, 0.36), mat_idx=MAT_MARBLE, bevel=0.04)
        for fy in (-0.48, 0.48):
            vol = eval_cubic_bezier((lx, fy * 1.05, 0.12), (lx, fy * 1.22, 0.30),
                                    (lx, fy * 0.92, 0.44), (lx, fy * 1.02, 0.52), steps=8)
            bm_sweep_tube(bm, vol, 0.058, segs=8, mat_idx=MAT_BRONZE, smooth=True)
    # Beveled gold under-stretcher bar & Gothic brace
    bm_add_box(bm, (0, 0, 0.28), (2.25, 0.14, 0.12), mat_idx=MAT_BRONZE, bevel=0.025)

    # 2. Contoured Chamfered White-Marble Seat Slab with Recessed Obsidian & Gold Border Inlay (Z = 0.48..0.64)
    bm_add_box(bm, (0, -0.04, 0.56), (3.12, 0.96, 0.15), mat_idx=MAT_MARBLE, bevel=0.04)
    bm_add_box(bm, (0, -0.04, 0.62), (2.72, 0.64, 0.05), mat_idx=MAT_BLACK_GLASS, bevel=0.015)
    bm_add_box(bm, (0, -0.49, 0.56), (3.16, 0.08, 0.08), mat_idx=MAT_BRONZE, bevel=0.02)

    # 3. Sweeping Scrolled Gilded-Bronze Armrests (X = ±1.46, Z = 0.62..1.04)
    for side in (-1.0, 1.0):
        ax = side * 1.46
        arm_pts = eval_cubic_bezier((ax, -0.44, 0.62), (ax, -0.52, 0.96), (ax, -0.05, 1.02), (ax, 0.44, 0.96), steps=14)
        bm_sweep_tube(bm, arm_pts, 0.062, segs=10, mat_idx=MAT_BRONZE, aspect=(1.2, 0.85), smooth=True)
        # Front armrest vertical scroll support
        bm_add_prism_poly(bm, (ax, -0.44, 0.78), 0.055, 0.048, 0.34, sides=10, mat_idx=MAT_BRONZE, smooth=True)
        bm_add_sphere(bm, (ax, -0.46, 0.96), 0.072, segs=12, rings=8, mat_idx=MAT_GOLD_GLOW)

    # 4. Gently Reclined Carved Marble Gothic-Arched Backrest with Glowing Inlaid Crystal Strip (Z = 0.62..1.58)
    recline = 0.16
    # 4 vertical marble backrest posts framing 3 Gothic bays
    for px in (-1.42, -0.48, 0.48, 1.42):
        bm_add_box(bm, (px, 0.46, 1.08), (0.22, 0.18, 0.96), mat_idx=MAT_MARBLE, rot_euler=(recline, 0, 0), bevel=0.03)
        bm_add_crystal_prism(bm, (px, 0.54, 1.54), (0, 0.15, 1.0), 0.18, 0.065, sides=6, mat_idx=MAT_BRONZE)
    # Sculpted crest rail & lower rail
    bm_add_box(bm, (0, 0.52, 1.48), (3.06, 0.18, 0.16), mat_idx=MAT_MARBLE, rot_euler=(recline, 0, 0), bevel=0.03)
    bm_add_box(bm, (0, 0.54, 1.56), (3.12, 0.12, 0.07), mat_idx=MAT_BRONZE, rot_euler=(recline, 0, 0), bevel=0.02)
    bm_add_box(bm, (0, 0.40, 0.72), (2.94, 0.16, 0.14), mat_idx=MAT_MARBLE, rot_euler=(recline, 0, 0), bevel=0.025)
    # Continuous Glowing Translucent Turquoise-Amethyst Prism Crystal Strip & Gothic Bay Arches!
    bm_add_box(bm, (0, 0.46, 1.10), (2.78, 0.09, 0.24), mat_idx=MAT_PRISM, rot_euler=(recline, 0, 0), bevel=0.02)
    for bx in (-0.95, 0.0, 0.95):
        bm_add_pointed_arch(bm, (bx, 0.46, 0.64), 0.84, 0.42, 0.78, 0.14, 0.08, mat_main=MAT_BRONZE, mat_trim=MAT_GOLD_GLOW, segs=8)

    return finalize_and_export_model(
        bm, "Props/prop_miragem_marble_bench.fbx",
        target_dims=(3.2, 1.6, 1.6), uv_tile=0.90, is_interactable=False
    )


# =============================================================================
# PART 4B — REGISTRY, AUTO-AUDIT & CYCLES STUDIO QA RENDERER + DIORAMA
# =============================================================================

ASSET_REGISTRY = [
    # --- SHEET 1: BOSSES, NPCS & PUZZLE (7 models) ---
    ("boss_miragem_psychic_parasite", "Bosses/boss_miragem_psychic_parasite.fbx", "sheet_01", False, 10000, build_boss_psychic_parasite),
    ("boss_miragem_oracle_sphinx",    "Bosses/boss_miragem_oracle_sphinx.fbx",    "sheet_01", False,  9000, build_boss_oracle_sphinx),
    ("npc_miragem_novico_elien",      "NPCs/npc_miragem_novico_elien.fbx",        "sheet_01", True,   4000, build_npc_novico_elien),
    ("npc_miragem_monk_novice",       "NPCs/npc_miragem_monk_novice.fbx",         "sheet_01", False,  3500, build_npc_monk_novice),
    ("puzzle_miragem_chess_rook",     "Puzzle/puzzle_miragem_chess_rook.fbx",     "sheet_01", True,   3000, build_puzzle_chess_rook),
    ("puzzle_miragem_chess_bishop",   "Puzzle/puzzle_miragem_chess_bishop.fbx",   "sheet_01", True,   3000, build_puzzle_chess_bishop),
    ("puzzle_miragem_chess_king",     "Puzzle/puzzle_miragem_chess_king.fbx",     "sheet_01", True,   3500, build_puzzle_chess_king),

    # --- SHEET 2: ARCHITECTURE (11 models) ---
    ("arch_miragem_oracle_cathedral", "Architecture/arch_miragem_oracle_cathedral.fbx", "sheet_02", False, 4000, build_arch_oracle_cathedral),
    ("arch_miragem_blindspot_seal",   "Architecture/arch_miragem_blindspot_seal.fbx",   "sheet_02", True,  3000, build_arch_blindspot_seal),
    ("arch_miragem_mirror_spire",     "Architecture/arch_miragem_mirror_spire.fbx",     "sheet_02", False, 3000, build_arch_mirror_spire),
    ("arch_miragem_glass_rotunda",    "Architecture/arch_miragem_glass_rotunda.fbx",    "sheet_02", False, 4000, build_arch_glass_rotunda),
    ("arch_miragem_crypt_dome",       "Architecture/arch_miragem_crypt_dome.fbx",       "sheet_02", False, 4000, build_arch_crypt_dome),
    ("arch_miragem_white_crypt_hall", "Architecture/arch_miragem_white_crypt_hall.fbx", "sheet_02", False, 3000, build_arch_white_crypt_hall),
    ("arch_miragem_chain_portal",     "Architecture/arch_miragem_chain_portal.fbx",     "sheet_02", False, 3500, build_arch_chain_portal),
    ("arch_miragem_prism_arch",       "Architecture/arch_miragem_prism_arch.fbx",       "sheet_02", False, 2500, build_arch_prism_arch),
    ("arch_miragem_labyrinth_arch",   "Architecture/arch_miragem_labyrinth_arch.fbx",   "sheet_02", False, 2500, build_arch_labyrinth_arch),
    ("arch_miragem_marble_pillar",    "Architecture/arch_miragem_marble_pillar.fbx",    "sheet_02", False, 2000, build_arch_marble_pillar),
    ("arch_miragem_oracle_niche",     "Architecture/arch_miragem_oracle_niche.fbx",     "sheet_02", False, 2500, build_arch_oracle_niche),

    # --- SHEET 3: PROPS & INTERACTABLES (13 models) ---
    ("prop_miragem_silence_fountain",      "Props/prop_miragem_silence_fountain.fbx",      "sheet_03", True,  2500, build_prop_silence_fountain),
    ("beacon_miragem_orbital_extraction",  "Props/beacon_miragem_orbital_extraction.fbx",  "sheet_03", True,  2000, build_beacon_orbital_extraction),
    ("checkpoint_miragem_monolith",        "Props/checkpoint_miragem_monolith.fbx",        "sheet_03", True,  2000, build_checkpoint_miragem_monolith),
    ("chest_miragem_reliquary",            "Props/chest_miragem_reliquary.fbx",            "sheet_03", True,  1500, build_chest_miragem_reliquary),
    ("super_chest_miragem_oracle_vault",   "Props/super_chest_miragem_oracle_vault.fbx",   "sheet_03", True,  2000, build_super_chest_oracle_vault),
    ("prop_miragem_mirror_obelisk",        "Props/prop_miragem_mirror_obelisk.fbx",        "sheet_03", False, 2000, build_prop_mirror_obelisk),
    ("prop_miragem_vitrified_shard",       "Props/prop_miragem_vitrified_shard.fbx",       "sheet_03", False, 1000, build_prop_vitrified_shard),
    ("prop_miragem_celestial_armillary",   "Props/prop_miragem_celestial_armillary.fbx",   "sheet_03", False, 3000, build_prop_celestial_armillary),
    ("prop_miragem_oracle_lectern",        "Props/prop_miragem_oracle_lectern.fbx",        "sheet_03", False, 1500, build_prop_oracle_lectern),
    ("prop_miragem_oracle_statue",         "Props/prop_miragem_oracle_statue.fbx",         "sheet_03", False, 4000, build_prop_oracle_statue),
    ("prop_miragem_prism_lamp",            "Props/prop_miragem_prism_lamp.fbx",            "sheet_03", False, 1500, build_prop_prism_lamp),
    ("prop_miragem_glass_tree",            "Props/prop_miragem_glass_tree.fbx",            "sheet_03", False, 2500, build_prop_glass_tree),
    ("prop_miragem_marble_bench",          "Props/prop_miragem_marble_bench.fbx",          "sheet_03", False, 1500, build_prop_marble_bench),
]


def _import_fbx_clean(abs_fbx_path: str):
    """Import FBX and return all newly imported MESH objects + combined world bounds."""
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=abs_fbx_path)
    new_objs = [o for o in bpy.context.scene.objects if o not in before]
    meshes = [o for o in new_objs if o.type == "MESH"]
    # Ensure emissive materials glow cleanly after FBX re-import (FBX doesn't always preserve Emission Strength > 1)
    for o in meshes:
        for mat in o.data.materials:
            if not mat or not mat.use_nodes:
                continue
            nt = mat.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if not bsdf:
                continue
            mlow = mat.name.lower()
            if "turquoiseprism" in mlow:
                bsdf.inputs["Emission Strength"].default_value = 2.1
                bsdf.inputs["Roughness"].default_value = 0.14
            elif "psychiccarapace" in mlow:
                bsdf.inputs["Emission Strength"].default_value = 3.0
                bsdf.inputs["Roughness"].default_value = 0.24
            elif "goldradiance" in mlow:
                bsdf.inputs["Emission Strength"].default_value = 1.85
                bsdf.inputs["Roughness"].default_value = 0.18
            elif "blackglass" in mlow:
                bsdf.inputs["Roughness"].default_value = 0.12
                bsdf.inputs["Coat Weight"].default_value = 0.65
            elif "gildedbronze" in mlow:
                bsdf.inputs["Roughness"].default_value = 0.24
            elif "whitemarble" in mlow:
                bsdf.inputs["Roughness"].default_value = 0.26
    return new_objs, meshes


def _world_bounds(objs):
    bmin = Vector((1e9, 1e9, 1e9))
    bmax = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        if o.type != "MESH":
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            bmin.x = min(bmin.x, w.x); bmin.y = min(bmin.y, w.y); bmin.z = min(bmin.z, w.z)
            bmax.x = max(bmax.x, w.x); bmax.y = max(bmax.y, w.y); bmax.z = max(bmax.z, w.z)
    return bmin, bmax


def audit_all_fbx():
    """Re-import every single one of the 31 FBXs and validate mesh, UVs, PBR textures, bounds & metas."""
    print("\n" + "=" * 78)
    print("PHASE 5 MIRAGEM DE VIDRO — AUTOMATED FBX RE-IMPORT & GUARDRAIL AUDIT")
    print("=" * 78)
    issues = []
    report = {}
    for name, rel, sheet, is_inter, min_tris, _ in ASSET_REGISTRY:
        abs_fbx = os.path.join(MIRAGEM_ROOT, rel)
        if not os.path.exists(abs_fbx):
            issues.append(f"MISSING FBX: {rel}")
            continue
        fsize = os.path.getsize(abs_fbx)
        if fsize < 5000:
            issues.append(f"TINY FBX (<5KB): {rel} ({fsize}B)")
        if not os.path.exists(abs_fbx + ".meta"):
            issues.append(f"MISSING META: {rel}.meta")

        clear_scene()
        _, meshes = _import_fbx_clean(abs_fbx)
        tris = 0
        uv_ok = True
        mat_ok = True
        tex_broken = []
        for o in meshes:
            tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
            if len(o.data.uv_layers) == 0:
                uv_ok = False
            if len(o.data.materials) == 0:
                mat_ok = False
            for m in o.data.materials:
                if m is None:
                    mat_ok = False
                elif m.use_nodes:
                    for n in m.node_tree.nodes:
                        if n.type == "TEX_IMAGE" and n.image:
                            fp = bpy.path.abspath(n.image.filepath)
                            if not os.path.exists(fp):
                                tex_broken.append(fp)

        bmin, bmax = _world_bounds(meshes)
        bs = bmax - bmin
        if tris < min_tris:
            issues.append(f"LOW TRIS: {name} has {tris} < min {min_tris}")
        if not uv_ok:
            issues.append(f"NO UV: {name}")
        if not mat_ok:
            issues.append(f"BAD MAT: {name}")
        if tex_broken:
            issues.append(f"BROKEN TEX: {name} -> {tex_broken[:2]}")
        if abs(bmin.z) > 0.18:
            issues.append(f"BAD GROUNDING: {name} min_z={bmin.z:.3f}")
        if is_inter and (bs.x >= 24.0 or bs.y >= 24.0):
            issues.append(f"INTERACTABLE GUARD FAIL (>=24m): {name} ({bs.x:.2f}x{bs.y:.2f}x{bs.z:.2f})")

        report[name] = {
            "tris": tris,
            "size": (round(bs.x, 2), round(bs.y, 2), round(bs.z, 2)),
            "min_z": round(bmin.z, 3),
            "kb": round(fsize / 1024.0, 1),
            "inter": is_inter,
        }
        flag = "[F]" if is_inter else "   "
        print(f"  OK {flag} {name:38s} | {tris:6d} tris | {bs.x:5.2f}x{bs.y:5.2f}x{bs.z:5.2f}m | minZ={bmin.z:+.3f} | {fsize/1024:6.1f} KB")

    # Verify GUID uniqueness across MiragemDeVidro
    guids = {}
    for root, dirs, files in os.walk(MIRAGEM_ROOT):
        for fn in files:
            if fn.endswith(".meta"):
                p = os.path.join(root, fn)
                with open(p, "r", encoding="utf-8") as f:
                    txt = f.read()
                for line in txt.splitlines():
                    if line.startswith("guid:"):
                        g = line.split(":", 1)[1].strip()
                        if g in guids:
                            issues.append(f"DUPLICATE GUID {g}: {p} vs {guids[g]}")
                        guids[g] = p
                if fn.endswith("_normal.png.meta") and "textureType: 1" not in txt:
                    issues.append(f"NORMAL META MISSING textureType: 1 -> {p}")

    print(f"\nAudit complete: {len(report)}/31 FBXs checked, {len(guids)} unique GUIDs, {len(issues)} issues.")
    for iss in issues:
        print("  [ISSUE]", iss)
    return report, issues


# =============================================================================
# CYCLES CPU STUDIO RENDERING (CONTACT SHEETS, HERO CLOSE-UPS & DIORAMA)
# =============================================================================
def _setup_cycles_studio(res_x, res_y, samples=24, bg_color=(0.022, 0.028, 0.050, 1.0)):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.035
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transmission_bounces = 2
    scene.cycles.sample_clamp_direct = 10.0
    scene.cycles.sample_clamp_indirect = 2.4
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    try:
        scene.view_settings.look = "AgX - Medium High Contrast" if scene.view_settings.view_transform == "AgX" else "Medium High Contrast"
    except Exception:
        pass
    scene.view_settings.exposure = -0.10

    world = bpy.data.worlds.new("MiragemStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = bg_color
        bg.inputs["Strength"].default_value = 0.42


def _add_area_light(name, loc, target, energy, color, size):
    ldata = bpy.data.lights.new(name=name, type="AREA")
    ldata.energy = energy
    ldata.color = color
    ldata.size = size
    lobj = bpy.data.objects.new(name, ldata)
    bpy.context.scene.collection.objects.link(lobj)
    lobj.location = Vector(loc)
    direction = Vector(target) - Vector(loc)
    lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    return lobj


def _frame_camera_on_bounds(bmin, bmax, azim_deg=-35.0, elev_deg=22.0, pad=1.32, lens=46.0):
    center = (bmin + bmax) * 0.5
    size = bmax - bmin
    radius = max(0.5, size.length * 0.5)
    az = math.radians(azim_deg)
    el = math.radians(elev_deg)
    # Direction from target to camera (front is -Y!)
    cam_dir = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))).normalized()
    fov_rad = 2.0 * math.atan(18.0 / lens)
    dist = (radius / math.tan(fov_rad * 0.46)) * pad

    cam_data = bpy.data.cameras.new("StudioCam")
    cam_data.lens = lens
    cam_data.clip_start = max(0.05, dist * 0.01)
    cam_data.clip_end = max(500.0, dist * 12.0)
    cam_obj = bpy.data.objects.new("StudioCam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    cam_obj.location = center + cam_dir * dist
    cam_obj.rotation_euler = (center - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam_obj

    # 3-Point Desert-Oracle Studio Lights scaled dynamically to asset radius!
    e_scale = (dist / 6.0) ** 2
    # Warm champagne sun key (front-right-high)
    _add_area_light("KeyLight", center + Vector((dist * 0.85, -dist * 0.78, dist * 0.85)),
                    center, 980.0 * e_scale, (1.0, 0.93, 0.82), radius * 1.6)
    # Cool desert-turquoise / amethyst aurora fill (front-left)
    _add_area_light("FillLight", center + Vector((-dist * 0.95, -dist * 0.45, dist * 0.42)),
                    center, 460.0 * e_scale, (0.55, 0.86, 1.0), radius * 2.0)
    # Warm gold rim backlight (back-high to carve silhouette!)
    _add_area_light("RimLight", center + Vector((-dist * 0.25, dist * 1.05, dist * 0.75)),
                    center, 820.0 * e_scale, (1.0, 0.84, 0.56), radius * 1.4)

    # Dark satin studio floor disc at Z = 0
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=radius * 2.8, depth=max(0.02, radius * 0.02),
                                        location=(center.x, center.y, -max(0.01, radius * 0.01)))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("StudioFloor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes["Principled BSDF"]
    fbsdf.inputs["Base Color"].default_value = (0.032, 0.038, 0.062, 1.0)
    fbsdf.inputs["Metallic"].default_value = 0.15
    fbsdf.inputs["Roughness"].default_value = 0.46
    floor.data.materials.append(fmat)
    return cam_obj


def render_single_asset_tile(name, rel_fbx, out_png, res_x=360, res_y=360, samples=24,
                             azim_deg=-34.0, elev_deg=20.0, pad=1.22):
    clear_scene()
    _setup_cycles_studio(res_x, res_y, samples=samples)
    abs_fbx = os.path.join(MIRAGEM_ROOT, rel_fbx)
    _, meshes = _import_fbx_clean(abs_fbx)
    bmin, bmax = _world_bounds(meshes)
    _frame_camera_on_bounds(bmin, bmax, azim_deg=azim_deg, elev_deg=elev_deg, pad=pad)
    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


def compose_contact_sheet(title, subtitle, items, stats, out_png, cols=4, tile_w=360, tile_h=360):
    if not HAS_PIL:
        print("[WARN] PIL missing; skipping contact sheet composition.")
        return
    rows = math.ceil(len(items) / cols)
    pad = 16
    header_h = 68
    label_h = 42
    W = cols * tile_w + (cols + 1) * pad
    H = header_h + rows * (tile_h + label_h + pad) + pad
    canvas = Image.new("RGB", (W, H), (14, 17, 27))
    draw = ImageDraw.Draw(canvas)

    try:
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 24)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 14)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        font_meta = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_title = font_sub = font_lbl = font_meta = ImageFont.load_default()

    # Gold accent top bar
    draw.rectangle([0, 0, W, header_h - 4], fill=(20, 24, 38))
    draw.rectangle([0, header_h - 4, W, header_h], fill=(208, 172, 92))
    draw.text((pad, 12), title, fill=(248, 236, 206), font=font_title)
    draw.text((pad, 42), subtitle, fill=(142, 204, 212), font=font_sub)

    for idx, (name, tile_png) in enumerate(items):
        r = idx // cols
        c = idx % cols
        x0 = pad + c * (tile_w + pad)
        y0 = header_h + pad + r * (tile_h + label_h + pad)
        draw.rectangle([x0 - 2, y0 - 2, x0 + tile_w + 2, y0 + tile_h + label_h + 2],
                       outline=(92, 84, 62), fill=(22, 26, 40))
        if os.path.exists(tile_png):
            im = Image.open(tile_png).convert("RGB").resize((tile_w, tile_h), Image.Resampling.LANCZOS)
            canvas.paste(im, (x0, y0))
        st = stats.get(name, {})
        sz = st.get("size", (0, 0, 0))
        tris = st.get("tris", 0)
        inter_tag = " [F]" if st.get("inter") else ""
        draw.text((x0 + 8, y0 + tile_h + 5), f"{name}{inter_tag}", fill=(246, 232, 198), font=font_lbl)
        draw.text((x0 + 8, y0 + tile_h + 23), f"{tris:,} tris  |  {sz[0]}x{sz[1]}x{sz[2]} m",
                  fill=(145, 206, 216), font=font_meta)

    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    canvas.save(out_png, optimize=True)
    print("Saved Contact Sheet:", out_png)


def _place_fbx_in_scene(rel_fbx, loc=(0, 0, 0), rot_z_deg=0.0, scale=1.0):
    abs_fbx = os.path.join(MIRAGEM_ROOT, rel_fbx)
    new_objs, meshes = _import_fbx_clean(abs_fbx)
    parent = bpy.data.objects.new(os.path.splitext(os.path.basename(rel_fbx))[0] + "_Inst", None)
    bpy.context.scene.collection.objects.link(parent)
    for o in new_objs:
        if o.parent is None:
            o.parent = parent
    parent.location = Vector(loc)
    parent.rotation_euler = Euler((0.0, 0.0, math.radians(rot_z_deg)), "XYZ")
    parent.scale = Vector((scale, scale, scale))
    return parent


def render_hero_chess_and_crypt(out_png):
    """Hero Close-up #3: 3 Giant Causality Chess Pieces + Elien + Silence Fountain + White Crypt Dome & Blind-Spot Seal."""
    clear_scene()
    _setup_cycles_studio(960, 640, samples=24, bg_color=(0.02, 0.028, 0.055, 1.0))
    bpy.context.scene.cycles.max_bounces = 3
    bpy.context.scene.cycles.diffuse_bounces = 1
    bpy.context.scene.cycles.glossy_bounces = 2
    bpy.context.scene.cycles.adaptive_threshold = 0.045

    # Glossy Chessboard Courtyard ground slab using our black_glass PBR texture!
    bm = new_bm()
    bm_add_box(bm, (0, 2, -0.25), (36, 36, 0.5), mat_idx=MAT_BLACK_GLASS, bevel=0.04)
    apply_triplanar_uv(bm, tile_size=2.4)
    m = bpy.data.meshes.new("ChessFloor")
    bm.to_mesh(m); bm.free()
    m.materials.append(get_miragem_materials()[MAT_BLACK_GLASS])
    fo = bpy.data.objects.new("ChessFloor", m)
    bpy.context.scene.collection.objects.link(fo)

    # Hero foreground trio: Rook (left), King (center-back), Bishop (right) + Blind Novice Elien + Silence Fountain
    _place_fbx_in_scene("Puzzle/puzzle_miragem_chess_rook.fbx",   (-4.2, -1.2, 0.0), rot_z_deg=20)
    _place_fbx_in_scene("Puzzle/puzzle_miragem_chess_king.fbx",   ( 0.0,  1.2, 0.0), rot_z_deg=-8)
    _place_fbx_in_scene("Puzzle/puzzle_miragem_chess_bishop.fbx", ( 4.2, -1.0, 0.0), rot_z_deg=-25)
    _place_fbx_in_scene("NPCs/npc_miragem_novico_elien.fbx",      (-1.7, -3.4, 0.0), rot_z_deg=18)
    _place_fbx_in_scene("Props/prop_miragem_silence_fountain.fbx",( 2.4, -4.6, 0.0), rot_z_deg=0, scale=0.65)
    _place_fbx_in_scene("Props/prop_miragem_prism_lamp.fbx",      (-7.0, -2.5, 0.0), rot_z_deg=0)
    _place_fbx_in_scene("Props/prop_miragem_prism_lamp.fbx",      ( 7.0, -2.5, 0.0), rot_z_deg=0)

    # Background framing: Blind-Spot Seal + White Crypt Dome + Marble Pillars
    _place_fbx_in_scene("Architecture/arch_miragem_blindspot_seal.fbx", (0.0, 9.5, 0.0), rot_z_deg=0, scale=0.85)
    _place_fbx_in_scene("Architecture/arch_miragem_crypt_dome.fbx", (11.5, 19.5, 0.0), rot_z_deg=-30, scale=0.45)
    _place_fbx_in_scene("Architecture/arch_miragem_marble_pillar.fbx", (-9.0, 6.0, 0.0), rot_z_deg=0, scale=0.85)
    _place_fbx_in_scene("Architecture/arch_miragem_marble_pillar.fbx", ( 9.0, 6.0, 0.0), rot_z_deg=0, scale=0.85)

    # Camera & Dramatic 3-Point Desert-Oracle Lighting
    cam_data = bpy.data.cameras.new("HeroCam")
    cam_data.lens = 38.0
    cam_obj = bpy.data.objects.new("HeroCam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    cam_obj.location = Vector((-4.8, -12.6, 4.2))
    target = Vector((0.2, 1.5, 2.8))
    cam_obj.rotation_euler = (target - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam_obj

    _add_area_light("SunKey", (14, -14, 16), target, 18000, (1.0, 0.92, 0.80), 8.0)
    _add_area_light("CyanFill", (-14, -8, 9), target, 9000, (0.50, 0.88, 1.0), 10.0)
    _add_area_light("GoldRim", (0, 16, 14), target, 14000, (0.95, 0.72, 1.0), 10.0)

    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print("Saved Hero Chess & Crypt:", out_png)


def render_phase5_diorama(out_png):
    """Assembled Phase 5 Diorama (1280x720): Chain Bridge + Chess Courtyard + White Crypt + Sphinx + Psychic Parasite!"""
    clear_scene()
    _setup_cycles_studio(1280, 720, samples=24, bg_color=(0.015, 0.022, 0.048, 1.0))
    bpy.context.scene.cycles.max_bounces = 3
    bpy.context.scene.cycles.diffuse_bounces = 1
    bpy.context.scene.cycles.glossy_bounces = 2
    bpy.context.scene.cycles.adaptive_threshold = 0.045
    bpy.context.scene.cycles.sample_clamp_direct = 8.0
    bpy.context.scene.cycles.sample_clamp_indirect = 1.6
    bpy.context.scene.view_settings.exposure = -0.45
    mats = get_miragem_materials()

    # 1. Atmospheric Diorama Base: Vitrified Mirror Sea + Elevated Chessboard Courtyard + Chain Bridge Deck!
    bm = new_bm()
    bm_add_box(bm, (0, 28, -2.25), (140, 140, 0.5), mat_idx=MAT_SAND, bevel=0.0)
    bm_add_box(bm, (0, -13, -0.35), (11.5, 16.0, 0.70), mat_idx=MAT_MARBLE, bevel=0.08)
    bm_add_box(bm, (0, 9, -0.40), (46.0, 32.0, 0.80), mat_idx=MAT_BLACK_GLASS, bevel=0.12)
    bm_add_box(bm, (17.5, 10, 0.20), (16.0, 18.0, 0.55), mat_idx=MAT_MARBLE, bevel=0.08)
    bm_add_lathe(bm, [(15.5, -1.8), (15.0, 0.75), (14.2, 1.10)], segs=36, center=(0, 30, 0), mat_idx=MAT_MARBLE)
    bm_add_ring(bm, (0, 30, 1.12), 14.3, 0.65, 0.25, segs=36, mat_idx=MAT_BRONZE)
    for side in (-1.0, 1.0):
        bm_add_chain_catenary(bm, (side * 6.0, -19.0, 6.2), (side * 6.0, -6.5, 6.2),
                              sag=2.1, link_len=0.72, link_w=0.42, link_t=0.12, mat_idx=MAT_BRONZE)
    apply_triplanar_uv(bm, tile_size=3.2)
    dm = bpy.data.meshes.new("DioramaBase")
    bm.to_mesh(dm); bm.free()
    for mt in mats:
        dm.materials.append(mt)
    do = bpy.data.objects.new("DioramaBase", dm)
    bpy.context.scene.collection.objects.link(do)

    # 2. Foreground: Chain Bridge Portal + Prism Lamps + Vitrified Sand Shards piercing the Mirror Sea!
    _place_fbx_in_scene("Architecture/arch_miragem_chain_portal.fbx", (0.0, -10.5, 0.0), rot_z_deg=0, scale=0.78)
    _place_fbx_in_scene("Props/prop_miragem_prism_lamp.fbx", (-6.2, -7.5, 0.0), rot_z_deg=0, scale=0.9)
    _place_fbx_in_scene("Props/prop_miragem_prism_lamp.fbx", ( 6.2, -7.5, 0.0), rot_z_deg=0, scale=0.9)
    _place_fbx_in_scene("Props/prop_miragem_vitrified_shard.fbx", (-24.0, -7.0, -2.0), rot_z_deg=25, scale=0.62)
    _place_fbx_in_scene("Props/prop_miragem_vitrified_shard.fbx", ( 25.0, -8.0, -2.0), rot_z_deg=-40, scale=0.65)
    _place_fbx_in_scene("Props/prop_miragem_glass_tree.fbx", (-17.5, -2.0, 0.0), rot_z_deg=20, scale=0.95)
    _place_fbx_in_scene("Props/prop_miragem_glass_tree.fbx", ( 17.5, -2.0, 0.0), rot_z_deg=-35, scale=0.95)

    # 3. Midground-Left: Giant Chessboard Courtyard with 3 Chess Pieces + Elien + Silence Fountain + Mirror Obelisk!
    _place_fbx_in_scene("Puzzle/puzzle_miragem_chess_rook.fbx",   (-14.5,  5.5, 0.0), rot_z_deg=35, scale=1.08)
    _place_fbx_in_scene("Puzzle/puzzle_miragem_chess_bishop.fbx", (-10.2,  9.5, 0.0), rot_z_deg=20, scale=1.08)
    _place_fbx_in_scene("Puzzle/puzzle_miragem_chess_king.fbx",   (-14.8, 13.5, 0.0), rot_z_deg=42, scale=1.12)
    _place_fbx_in_scene("NPCs/npc_miragem_novico_elien.fbx",      ( -7.8,  3.2, 0.0), rot_z_deg=-25, scale=1.25)
    _place_fbx_in_scene("Props/prop_miragem_silence_fountain.fbx",(-18.8,  9.0, 0.0), rot_z_deg=0, scale=0.95)
    _place_fbx_in_scene("Props/prop_miragem_mirror_obelisk.fbx",  (-21.5, 17.0, 0.0), rot_z_deg=20, scale=0.90)
    _place_fbx_in_scene("Props/chest_miragem_reliquary.fbx",      ( -8.5, -2.0, 0.0), rot_z_deg=35, scale=1.1)

    # 4. Midground-Right: White Crypt Sanctuary + Oracle Sphinx Mini-Boss + Statue + Armillary + Pillars!
    _place_fbx_in_scene("Bosses/boss_miragem_oracle_sphinx.fbx",     ( 11.2,  5.8, 0.45), rot_z_deg=-38, scale=1.35)
    _place_fbx_in_scene("Props/prop_miragem_celestial_armillary.fbx",(  6.2,  0.8, 0.0),  rot_z_deg=15, scale=0.95)
    _place_fbx_in_scene("Props/prop_miragem_oracle_statue.fbx",      ( 18.8,  2.5, 0.45), rot_z_deg=-55, scale=0.95)
    _place_fbx_in_scene("Architecture/arch_miragem_crypt_dome.fbx",  ( 24.5, 16.5, 0.45), rot_z_deg=-45, scale=0.50)
    _place_fbx_in_scene("Architecture/arch_miragem_marble_pillar.fbx",( 12.0, 15.0, 0.45), rot_z_deg=0, scale=0.85)
    _place_fbx_in_scene("Props/super_chest_miragem_oracle_vault.fbx",(  8.5, 12.5, 0.0),  rot_z_deg=-35, scale=1.1)

    # 5. Center-North: Blind-Spot Seal + Oracle Arena + Final Boss Psychic Parasite + Glass Cathedral & Spires!
    _place_fbx_in_scene("Architecture/arch_miragem_blindspot_seal.fbx",   ( 0.0, 14.5, 0.0), rot_z_deg=0, scale=0.82)
    _place_fbx_in_scene("Bosses/boss_miragem_psychic_parasite.fbx",       ( 0.0, 26.5, 1.1), rot_z_deg=0, scale=1.85)
    _place_fbx_in_scene("Architecture/arch_miragem_oracle_niche.fbx",     (-11.5, 29.5, 1.1), rot_z_deg=55, scale=0.82)
    _place_fbx_in_scene("Architecture/arch_miragem_oracle_niche.fbx",     ( 11.5, 29.5, 1.1), rot_z_deg=-55, scale=0.82)
    _place_fbx_in_scene("Architecture/arch_miragem_oracle_cathedral.fbx", ( 0.0, 58.0, -0.5), rot_z_deg=0, scale=0.47)
    _place_fbx_in_scene("Architecture/arch_miragem_glass_rotunda.fbx",    (-27.0, 34.0, -0.5), rot_z_deg=35, scale=0.52)
    _place_fbx_in_scene("Architecture/arch_miragem_mirror_spire.fbx",     (-25.0, 50.0, -1.5), rot_z_deg=15, scale=0.50)
    _place_fbx_in_scene("Architecture/arch_miragem_mirror_spire.fbx",     ( 26.0, 50.0, -1.5), rot_z_deg=-20, scale=0.50)

    # 6. Dramatic Wide 16:9 Establishing Camera & Warm Balanced Golden-Hour Aurora Lighting
    cam_data = bpy.data.cameras.new("DioramaCam")
    cam_data.lens = 22.0
    cam_data.clip_end = 400.0
    cam_obj = bpy.data.objects.new("DioramaCam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    cam_obj.location = Vector((-2.5, -43.0, 17.5))
    target = Vector((0.0, 15.0, 12.2))
    cam_obj.rotation_euler = (target - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam_obj

    _add_area_light("DesertSun", (44, -28, 42), target, 145000, (1.0, 0.88, 0.72), 28.0)
    _add_area_light("AuroraCyan", (-40, 12, 38), target, 85000, (0.38, 0.88, 1.0), 30.0)
    _add_area_light("OracleAmethystRim", (0, 72, 44), target, 110000, (0.85, 0.56, 1.0), 32.0)

    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    print("Saved Phase 5 Diorama:", out_png)


def render_all_qa_visuals(stats, only_names=None, resume=False, target="all"):
    os.makedirs(QA_DIR, exist_ok=True)
    os.makedirs(TILE_TMP_DIR, exist_ok=True)

    # 1. Render individual FBX tiles & compose 3 Contact Sheets
    if target in ("all", "sheets"):
        sheets = {"sheet_01": [], "sheet_02": [], "sheet_03": []}
        for name, rel, sheet, is_inter, _, _ in ASSET_REGISTRY:
            tile_png = os.path.join(TILE_TMP_DIR, f"{name}.png")
            sheets[sheet].append((name, tile_png))
            if resume and os.path.exists(tile_png) and os.path.getsize(tile_png) > 5000:
                continue
            if only_names is not None and name not in only_names and os.path.exists(tile_png):
                continue
            az = -32.0 if "boss" not in name else -28.0
            el = 18.0 if "arch_" in name else 20.0
            if "oracle_sphinx" in name:
                az, el = -52.0, 18.0  # Show dramatic 3/4 side profile of lion body & stained-glass wings!
            elif "oracle_niche" in name or "marble_bench" in name or "oracle_lectern" in name:
                az, el = -24.0, 22.0
            print(f"  Rendering tile: {name}...")
            render_single_asset_tile(name, rel, tile_png, res_x=360, res_y=360, samples=24, azim_deg=az, elev_deg=el)

        compose_contact_sheet(
            "PHASE 5 · MIRAGEM DE VIDRO — BOSSES, NPCs & CAUSALITY CHESS (7 ASSETS)",
            "Blender 4.0.2 Cycles CPU · 1K Custom PBR Textures · Unity 6 URP Plug-and-Play",
            sheets["sheet_01"], stats, os.path.join(QA_DIR, "sheet_01_bosses_npcs_puzzle.png"), cols=4, tile_w=360, tile_h=360
        )
        compose_contact_sheet(
            "PHASE 5 · MIRAGEM DE VIDRO — MONUMENTAL ARCHITECTURE (11 ASSETS)",
            "Silent Oracle Cathedral · Blind-Spot Seal [F] < 24m · Chain Portal 3D Chains · White Crypt",
            sheets["sheet_02"], stats, os.path.join(QA_DIR, "sheet_02_architecture.png"), cols=4, tile_w=360, tile_h=360
        )
        compose_contact_sheet(
            "PHASE 5 · MIRAGEM DE VIDRO — PROPS & INTERACTABLES [F] (13 ASSETS)",
            "Silence Fountain · Reliquary Chests · Armillary Sphere · Oracle Statue · Glass Tree",
            sheets["sheet_03"], stats, os.path.join(QA_DIR, "sheet_03_props.png"), cols=5, tile_w=340, tile_h=340
        )

    # 2. Three Hero 3/4 Close-Up Renders
    if target in ("all", "heroes"):
        if only_names is None or "boss_miragem_psychic_parasite" in only_names:
            print("  Rendering hero_psychic_parasite.png...")
            render_single_asset_tile(
                "boss_miragem_psychic_parasite", "Bosses/boss_miragem_psychic_parasite.fbx",
                os.path.join(QA_DIR, "hero_psychic_parasite.png"),
                res_x=960, res_y=960, samples=24, azim_deg=-26.0, elev_deg=14.0, pad=1.16
            )
        if only_names is None or "boss_miragem_oracle_sphinx" in only_names:
            print("  Rendering hero_oracle_sphinx.png...")
            render_single_asset_tile(
                "boss_miragem_oracle_sphinx", "Bosses/boss_miragem_oracle_sphinx.fbx",
                os.path.join(QA_DIR, "hero_oracle_sphinx.png"),
                res_x=960, res_y=960, samples=24, azim_deg=-48.0, elev_deg=16.0, pad=1.16
            )
    if target in ("all", "heroes", "hero_chess"):
        print("  Rendering hero_chess_and_crypt.png...")
        render_hero_chess_and_crypt(os.path.join(QA_DIR, "hero_chess_and_crypt.png"))

    # 3. Assembled Phase 5 Diorama (1280x720)
    if target in ("all", "diorama"):
        print("  Rendering diorama_miragem_vidro.png (1280x720)...")
        render_phase5_diorama(os.path.join(QA_DIR, "diorama_miragem_vidro.png"))


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(description="Phase 5 Miragem de Vidro AAA 3D Asset Builder")
    parser.add_argument("--only", type=str, default=None, help="Comma-separated model names to build/re-render")
    parser.add_argument("--skip-render", action="store_true", help="Build FBX + metas + audit only")
    parser.add_argument("--render-only", action="store_true", help="Render QA sheets/heroes/diorama from existing FBXs")
    parser.add_argument("--resume", action="store_true", help="Skip already-rendered tile PNGs in _tiles/")
    parser.add_argument("--target", type=str, default="all", choices=["all", "sheets", "heroes", "hero_chess", "diorama"],
                        help="Select render target subset")
    parser.add_argument("--metas-only", action="store_true", help="Regenerate Unity .meta files only")
    parser.add_argument("--audit-only", action="store_true", help="Run FBX re-import audit only")
    args = parser.parse_args(argv)

    t0 = time.time()
    only_set = set(x.strip() for x in args.only.split(",") if x.strip()) if args.only else None

    if args.metas_only:
        generate_all_metas()
        print("All Unity .meta files regenerated.")
        return

    if not args.render_only and not args.audit_only:
        print("=" * 78)
        print("BUILDING PHASE 5 MIRAGEM DE VIDRO — 31 EXCLUSIVE AAA 3D ASSETS")
        print("=" * 78)
        for name, rel, sheet, is_inter, min_tris, fn in ASSET_REGISTRY:
            if only_set and name not in only_set:
                continue
            clear_scene()
            res = fn()
            print(f"  BUILT {res['name']:38s} | {res['tris']:6d} tris | {res['size']} | minZ={res['min_z']:+.4f}")
        generate_all_metas()

    if args.render_only and args.target in ("diorama", "hero_chess", "heroes"):
        stats, issues = {}, []
    else:
        stats, issues = audit_all_fbx()

    if not args.skip_render and not args.audit_only:
        print("\n" + "=" * 78)
        print(f"RENDERING CYCLES CPU STUDIO QA VISUALS (target={args.target}, resume={args.resume})")
        print("=" * 78)
        render_all_qa_visuals(stats, only_names=only_set, resume=args.resume, target=args.target)

    print(f"\nDONE in {time.time() - t0:.1f}s | Audit issues: {len(issues)}")
    if issues:
        sys.exit(2)


if __name__ == "__main__":
    main()
