#!/usr/bin/env python3
"""
Reusable Blender 4.0+ anatomy-aware boss rigging, animation, PBR extraction,
Unity meta generation, and lightweight QA rendering pipeline.

Design invariants:
- Reuses `BlenderSource/Scripts/weld_first_decimate_clean.py` strictly in weld-first order
  (remove_doubles -> clean -> recalc_face_normals -> DECIMATE(COLLAPSE, delimit={'UV','MATERIAL','SHARP'})).
- NO VDB remesh: preserves source GLB UVs 100% so native emissive textures stay aligned.
- Zero machine-specific absolute paths in source or exported FBXs (`path_mode='STRIP'`,
  `embed_textures=False`).
- Every generated Unity `.fbx.meta` keeps `meshCompression: 0`, `animationType: 2` (Generic),
  `importAnimation: 1`, `legacyGenerateAnimations: 4`, and deterministic collision-free 32-hex GUIDs.
- Supports 10 anatomical archetypes with zone-aware skinning, 3-pass Laplacian weight smoothing,
  max 4 influences per vertex, and zero unweighted vertices.

Example usage (headless Blender):
  blender --background --python Game/BlenderSource/Scripts/rig_boss_anatomy_pipeline.py -- \
    --input path/to/bf_39.glb \
    --emissive path/to/bf_39_emissive.png \
    --out-fbx Game/Assets/Resources/Models/DriveBosses/bf_39.fbx \
    --out-tex-dir Game/Assets/Resources/Textures/DriveBosses \
    --model-id bf_39 \
    --archetype TentacleBrain \
    --target-tris 28000 \
    --target-height 0.96 \
    --clip-set drivebosses \
    --qa-dir path/to/qa_out
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import os
import re
import sys
from typing import Dict, List, Optional, Sequence, Set, Tuple

# ---------------------------------------------------------------------------
# Constants & Clip Definitions
# ---------------------------------------------------------------------------

SUPPORTED_ARCHETYPES: Tuple[str, ...] = (
    "TentacleBrain",
    "InsectoidWingedQueen",
    "AvianWinged",
    "BipedFourArm",
    "BipedToadKing",
    "BloatedBipedTail",
    "QuadrupedFungalBrute",
    "SentinelMech",
    "BipedBruteTail",
    "SerpentineSoldier",
)

DRIVEBOSSES_CLIPS: List[Tuple[str, int, int, bool]] = [
    ("Spawn", 0, 45, False),
    ("Idle", 0, 90, True),
    ("Walk", 0, 48, True),
    ("Attack", 0, 32, False),
    ("Defend", 0, 36, False),
    ("CastMagic", 0, 48, False),
    ("Skill", 0, 54, False),
    ("Death", 0, 52, False),
]

FASE2_CLIPS: List[Tuple[str, int, int, bool]] = [
    ("idle", 0, 90, True),
    ("walk", 0, 48, True),
    ("attack", 0, 32, False),
    ("skill", 0, 54, False),
    ("skill2", 0, 48, False),
    ("hit", 0, 20, False),
    ("death", 0, 52, False),
]

EXPECTED_BODY_MASK = (
    "01000000010000000100000001000000010000000100000001000000"
    "010000000100000001000000010000000100000001000000"
)

_GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
_EXT_OBJECTS_RE = re.compile(
    r"(?ms)^  externalObjects:.*?(?=^  materials:)"
)

# ---------------------------------------------------------------------------
# Repo & Shared Helper Resolution (no hardcoded machine paths)
# ---------------------------------------------------------------------------


def find_repo_root(start_path: Optional[str] = None) -> Optional[str]:
    seeds: List[str] = []
    if start_path:
        seeds.append(os.path.abspath(start_path))
    seeds.append(os.path.dirname(os.path.abspath(__file__)))
    seeds.append(os.path.abspath(os.getcwd()))

    for seed in seeds:
        cur = seed
        for _ in range(10):
            if os.path.isfile(os.path.join(cur, "BlenderSource", "Scripts", "weld_first_decimate_clean.py")):
                return cur
            if os.path.isdir(os.path.join(cur, "Game", "Assets")):
                return cur
            parent = os.path.dirname(cur)
            if parent == cur:
                break
            cur = parent
    return None


def import_weld_helper():
    repo_root = find_repo_root(__file__)
    if repo_root is None:
        raise FileNotFoundError(
            "Unable to locate repository root containing BlenderSource/Scripts/weld_first_decimate_clean.py"
        )
    scripts_dir = os.path.join(repo_root, "BlenderSource", "Scripts")
    if scripts_dir not in sys.path:
        sys.path.insert(0, scripts_dir)
    import weld_first_decimate_clean as wfdc  # type: ignore

    return wfdc


# ---------------------------------------------------------------------------
# Deterministic GUID & Unity Meta Writers (pure Python, testable without bpy)
# ---------------------------------------------------------------------------


def _deterministic_guid(key: str, existing_guids: Set[str]) -> str:
    salt = 0
    while True:
        digest = hashlib.sha256(f"planet-discover:{key}:{salt}".encode("utf-8")).hexdigest()[:32].lower()
        if digest not in existing_guids:
            existing_guids.add(digest)
            return digest
        salt += 1


def _deterministic_signed_int64(key: str) -> int:
    raw = hashlib.sha256(f"unity-clip-id:{key}".encode("utf-8")).digest()[:8]
    val = int.from_bytes(raw, byteorder="little", signed=True)
    if val == 0:
        val = 1
    return val


def scan_existing_meta_guids(scan_root: Optional[str], exclude_paths: Optional[Set[str]] = None) -> Set[str]:
    guids: Set[str] = set()
    if not scan_root or not os.path.isdir(scan_root):
        return guids
    excluded = {os.path.abspath(p) for p in (exclude_paths or set())}
    for root, _, files in os.walk(scan_root):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            full = os.path.abspath(os.path.join(root, fn))
            if full in excluded:
                continue
            try:
                with open(full, "r", encoding="utf-8", errors="ignore") as f:
                    head = f.read(512)
                m = _GUID_RE.search(head)
                if m:
                    guids.add(m.group(1).lower())
            except OSError:
                continue
    return guids


def read_existing_meta_guid(meta_path: str) -> Optional[str]:
    if not os.path.isfile(meta_path):
        return None
    try:
        with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
            head = f.read(512)
        m = _GUID_RE.search(head)
        return m.group(1).lower() if m else None
    except OSError:
        return None


def resolve_meta_guid(
    meta_path: str,
    seed_key: str,
    existing_guids: Set[str],
    preserve_existing: bool = True,
) -> str:
    if preserve_existing:
        cur = read_existing_meta_guid(meta_path)
        if cur and cur not in existing_guids:
            existing_guids.add(cur)
            return cur
    return _deterministic_guid(seed_key, existing_guids)


def resolve_clip_specs(clip_set: str, include_skill2: bool = True) -> List[Tuple[str, int, int, bool]]:
    key = (clip_set or "drivebosses").strip().lower()
    if key == "fase2":
        if include_skill2:
            return list(FASE2_CLIPS)
        return [c for c in FASE2_CLIPS if c[0] != "skill2"]
    return list(DRIVEBOSSES_CLIPS)


def build_clip_animations_yaml(model_id: str, clip_specs: Sequence[Tuple[str, int, int, bool]]) -> str:
    lines: List[str] = ["    clipAnimations:"]
    for name, f0, f1, is_loop in clip_specs:
        iid = _deterministic_signed_int64(f"{model_id}:{name}")
        wrap_mode = 2 if is_loop else 1
        loop_time = 1 if is_loop else 0
        lines.append(
            f"    - serializedVersion: 16\n"
            f"      name: {name}\n"
            f"      takeName: {name}\n"
            f"      internalID: {iid}\n"
            f"      firstFrame: {f0}\n"
            f"      lastFrame: {f1}\n"
            f"      wrapMode: {wrap_mode}\n"
            f"      orientationOffsetY: 0\n"
            f"      level: 0\n"
            f"      cycleOffset: 0\n"
            f"      loop: 0\n"
            f"      hasAdditiveReferencePose: 0\n"
            f"      loopTime: {loop_time}\n"
            f"      loopBlend: 0\n"
            f"      loopBlendOrientation: 0\n"
            f"      loopBlendPositionY: 0\n"
            f"      loopBlendPositionXZ: 0\n"
            f"      keepOriginalOrientation: 0\n"
            f"      keepOriginalPositionY: 1\n"
            f"      keepOriginalPositionXZ: 0\n"
            f"      heightFromFeet: 0\n"
            f"      mirror: 0\n"
            f"      bodyMask: {EXPECTED_BODY_MASK}\n"
            f"      curves: []\n"
            f"      events: []\n"
            f"      transformMask: []\n"
            f"      maskType: 3\n"
            f"      maskSource: {{instanceID: 0}}\n"
            f"      additiveReferencePoseFrame: 0"
        )
    return "\n".join(lines)


def write_fbx_meta(
    fbx_path: str,
    model_id: str,
    clip_specs: Sequence[Tuple[str, int, int, bool]],
    existing_guids: Set[str],
    preserve_existing: bool = True,
) -> str:
    meta_path = fbx_path + ".meta"
    external_objects_block = "  externalObjects: {}\n"
    if preserve_existing and os.path.isfile(meta_path):
        try:
            with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
                old_txt = f.read()
            m_ext = _EXT_OBJECTS_RE.search(old_txt)
            if m_ext:
                external_objects_block = m_ext.group(0)
                if not external_objects_block.endswith("\n"):
                    external_objects_block += "\n"
        except OSError:
            pass

    guid = resolve_meta_guid(
        meta_path,
        seed_key=f"fbx:{model_id}:{os.path.basename(fbx_path)}",
        existing_guids=existing_guids,
        preserve_existing=preserve_existing,
    )
    clip_yaml = build_clip_animations_yaml(model_id, clip_specs)

    content = (
        f"fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        f"ModelImporter:\n"
        f"  serializedVersion: 24300\n"
        f"  internalIDToNameTable: []\n"
        f"{external_objects_block}"
        f"  materials:\n"
        f"    materialImportMode: 2\n"
        f"    materialName: 0\n"
        f"    materialSearch: 1\n"
        f"    materialLocation: 1\n"
        f"    searchTexturesGlobally: 0\n"
        f"  animations:\n"
        f"    legacyGenerateAnimations: 4\n"
        f"    bakeSimulation: 0\n"
        f"    resampleCurves: 1\n"
        f"    optimizeGameObjects: 0\n"
        f"    removeConstantScaleCurves: 0\n"
        f"    motionNodeName: \n"
        f"    animationImportErrors: \n"
        f"    animationImportWarnings: \n"
        f"    animationRetargetingWarnings: \n"
        f"    animationDoRetargetingWarnings: 0\n"
        f"    importAnimatedCustomProperties: 0\n"
        f"    importConstraints: 0\n"
        f"    animationCompression: 1\n"
        f"    animationRotationError: 0.5\n"
        f"    animationPositionError: 0.5\n"
        f"    animationScaleError: 0.5\n"
        f"    animationWrapMode: 0\n"
        f"    extraExposedTransformPaths: []\n"
        f"    extraUserProperties: []\n"
        f"{clip_yaml}\n"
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
        f"    generateMeshLods: 0\n"
        f"    meshLodGenerationFlags: 0\n"
        f"    maximumMeshLod: -1\n"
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
        f"  importAnimation: 1\n"
        f"  humanDescription:\n"
        f"    serializedVersion: 3\n"
        f"    human: []\n"
        f"    skeleton: []\n"
        f"    armTwist: 0.5\n"
        f"    foreArmTwist: 0.5\n"
        f"    upperLegTwist: 0.5\n"
        f"    legTwist: 0.5\n"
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
        f"  animationType: 2\n"
        f"  humanoidOversampling: 1\n"
        f"  avatarSetup: 0\n"
        f"  addHumanoidExtraRootOnlyWhenUsingAvatar: 1\n"
        f"  importBlendShapeDeformPercent: 1\n"
        f"  remapMaterialsIfMaterialImportModeIsNone: 0\n"
        f"  additionalBone: 0\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n"
    )
    os.makedirs(os.path.dirname(os.path.abspath(meta_path)), exist_ok=True)
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return meta_path


def write_png_meta(
    png_path: str,
    model_id: str,
    kind: str,
    max_texture_size: int,
    existing_guids: Set[str],
    preserve_existing: bool = True,
) -> str:
    meta_path = png_path + ".meta"
    is_srgb = 1 if kind in ("albedo", "emissive") else 0
    texture_type = 1 if kind == "normal" else 0
    is_readable = 1 if kind == "roughness" else 0

    guid = resolve_meta_guid(
        meta_path,
        seed_key=f"tex:{model_id}:{kind}:{os.path.basename(png_path)}",
        existing_guids=existing_guids,
        preserve_existing=preserve_existing,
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
        f"  isReadable: {is_readable}\n"
        f"  streamingMipmaps: 0\n"
        f"  streamingMipmapsPriority: 0\n"
        f"  vTOnly: 0\n"
        f"  ignoreMipmapLimit: 0\n"
        f"  grayScaleToAlpha: 0\n"
        f"  generateCubemap: 6\n"
        f"  cubemapConvolution: 0\n"
        f"  seamlessCubemap: 0\n"
        f"  textureFormat: 1\n"
        f"  maxTextureSize: {max_texture_size}\n"
        f"  textureSettings:\n"
        f"    serializedVersion: 2\n"
        f"    filterMode: 2\n"
        f"    aniso: 4\n"
        f"    mipBias: 0\n"
        f"    wrapU: 0\n"
        f"    wrapV: 0\n"
        f"    wrapW: 0\n"
        f"  nPOTScale: 1\n"
        f"  lightmap: 0\n"
        f"  compressionQuality: 50\n"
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
        f"  textureType: {texture_type}\n"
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
        f"  - serializedVersion: 4\n"
        f"    buildTarget: DefaultTexturePlatform\n"
        f"    maxTextureSize: {max_texture_size}\n"
        f"    resizeAlgorithm: 0\n"
        f"    textureFormat: -1\n"
        f"    textureCompression: 1\n"
        f"    compressionQuality: 50\n"
        f"    crunchedCompression: 0\n"
        f"    allowsAlphaSplitting: 0\n"
        f"    overridden: 0\n"
        f"    ignorePlatformSupport: 0\n"
        f"    androidETC2FallbackOverride: 0\n"
        f"    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
        f"  spriteSheet:\n"
        f"    serializedVersion: 2\n"
        f"    sprites: []\n"
        f"    outline: []\n"
        f"    customData: \n"
        f"    physicsShape: []\n"
        f"    bones: []\n"
        f"    spriteID: \n"
        f"    internalID: 0\n"
        f"    vertices: []\n"
        f"    indices: \n"
        f"    edges: []\n"
        f"    weights: []\n"
        f"    secondaryTextures: []\n"
        f"    spriteCustomMetadata:\n"
        f"      entries: []\n"
        f"    nameFileIdTable: {{}}\n"
        f"  mipmapLimitGroupName: \n"
        f"  pSDRemoveMatte: 0\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n"
    )
    os.makedirs(os.path.dirname(os.path.abspath(meta_path)), exist_ok=True)
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return meta_path


# ---------------------------------------------------------------------------
# Mesh Import, Join, Orientation, Normalization & Texture Extraction
# ---------------------------------------------------------------------------


def _blender_image_to_pil(img):
    import numpy as np
    from PIL import Image

    w, h = int(img.size[0]), int(img.size[1])
    if w <= 0 or h <= 0:
        return None
    buf = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    arr = buf.reshape((h, w, 4))
    arr = np.flipud(arr)
    u8 = np.clip(arr * 255.0 + 0.5, 0.0, 255.0).astype(np.uint8)
    return Image.fromarray(u8, mode="RGBA")


def _trace_socket_image(sock, depth: int = 0) -> Tuple[Optional[object], Optional[str]]:
    """
    Walks upstream shader nodes to find the source TEX_IMAGE and optional SeparateColor channel
    ('R', 'G', 'B', 'A') feeding a Principled BSDF socket.
    """
    if sock is None or not sock.is_linked or depth > 6:
        return None, None
    link = sock.links[0]
    node = link.from_node
    from_sock_name = (link.from_socket.name or "").upper()
    if node.type == "TEX_IMAGE" and getattr(node, "image", None) is not None:
        return node.image, None
    if node.type in ("NORMAL_MAP", "BUMP"):
        for inp_name in ("Color", "Height"):
            inp = node.inputs.get(inp_name)
            if inp is not None and inp.is_linked:
                return _trace_socket_image(inp, depth + 1)
    if node.type in ("SEPARATE_COLOR", "SEPRGB", "SEPXYZ"):
        channel = from_sock_name[0] if from_sock_name in ("RED", "GREEN", "BLUE", "R", "G", "B") else "G"
        for inp_name in ("Color", "Image"):
            inp = node.inputs.get(inp_name)
            if inp is not None and inp.is_linked:
                img, _ = _trace_socket_image(inp, depth + 1)
                return img, channel
    for inp in node.inputs:
        if inp.is_linked:
            img, ch = _trace_socket_image(inp, depth + 1)
            if img is not None:
                return img, ch
    return None, None


def _extract_channel_rgb(pil_img, channel: Optional[str], default_val: int, size: int):
    import numpy as np
    from PIL import Image

    if pil_img is None:
        return Image.new("RGB", (size, size), (default_val, default_val, default_val))
    rgba = pil_img.convert("RGBA")
    if rgba.size != (size, size):
        rgba = rgba.resize((size, size), Image.Resampling.LANCZOS)
    if channel in ("R", "G", "B", "A"):
        idx = {"R": 0, "G": 1, "B": 2, "A": 3}[channel]
        arr = np.asarray(rgba, dtype=np.uint8)[:, :, idx]
        rgb = np.stack([arr, arr, arr], axis=-1)
        return Image.fromarray(rgb, mode="RGB")
    arr = np.asarray(rgba.convert("L"), dtype=np.uint8)
    rgb = np.stack([arr, arr, arr], axis=-1)
    return Image.fromarray(rgb, mode="RGB")


def _extract_channel_l(pil_img, channel: Optional[str], default_val: int, size: int):
    import numpy as np
    from PIL import Image

    if pil_img is None:
        return Image.new("L", (size, size), default_val)
    rgba = pil_img.convert("RGBA")
    if rgba.size != (size, size):
        rgba = rgba.resize((size, size), Image.Resampling.LANCZOS)
    if channel in ("R", "G", "B", "A"):
        idx = {"R": 0, "G": 1, "B": 2, "A": 3}[channel]
        return Image.fromarray(np.asarray(rgba, dtype=np.uint8)[:, :, idx], mode="L")
    return rgba.convert("L")


def extract_pbr_textures_from_mesh(
    mesh_obj,
    out_tex_dir: str,
    tex_prefix: str,
    tex_size: int,
    emissive_override: str,
    write_metallic_smoothness: bool,
) -> Dict[str, str]:
    import bpy
    import numpy as np
    from PIL import Image

    os.makedirs(out_tex_dir, exist_ok=True)
    written: Dict[str, str] = {}

    alb_img = None
    nrm_img = None
    rgh_img, rgh_ch = None, None
    met_img, met_ch = None, None
    emi_img = None

    for mat in mesh_obj.data.materials:
        if mat is None or not mat.use_nodes or mat.node_tree is None:
            continue
        bsdf = None
        for n in mat.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                bsdf = n
                break
        if bsdf is None:
            continue
        if alb_img is None:
            alb_img, _ = _trace_socket_image(bsdf.inputs.get("Base Color"))
        if nrm_img is None:
            nrm_img, _ = _trace_socket_image(bsdf.inputs.get("Normal"))
        if rgh_img is None:
            rgh_img, rgh_ch = _trace_socket_image(bsdf.inputs.get("Roughness"))
        if met_img is None:
            met_img, met_ch = _trace_socket_image(bsdf.inputs.get("Metallic"))
        if emi_img is None:
            emi_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
            emi_img, _ = _trace_socket_image(emi_sock)
        if alb_img is not None:
            break

    # Fallback scan of packed images by name heuristic
    if alb_img is None:
        for img in bpy.data.images:
            lname = (img.name or "").lower()
            if any(k in lname for k in ("albedo", "basecolor", "base_color", "diffuse", "color")):
                alb_img = img
                break
    if alb_img is None and len(bpy.data.images) > 0:
        for img in bpy.data.images:
            if img.size[0] > 0 and img.size[1] > 0:
                alb_img = img
                break
    if nrm_img is None:
        for img in bpy.data.images:
            lname = (img.name or "").lower()
            if "normal" in lname or "nrm" in lname or "bump" in lname:
                nrm_img = img
                break

    pil_alb = _blender_image_to_pil(alb_img) if alb_img is not None else None
    if pil_alb is None:
        pil_alb = Image.new("RGB", (tex_size, tex_size), (140, 140, 148))
    else:
        pil_alb = pil_alb.convert("RGB").resize((tex_size, tex_size), Image.Resampling.LANCZOS)
    alb_path = os.path.join(out_tex_dir, f"{tex_prefix}_albedo.png")
    pil_alb.save(alb_path, format="PNG")
    written["albedo"] = alb_path

    pil_nrm = _blender_image_to_pil(nrm_img) if nrm_img is not None else None
    if pil_nrm is None:
        pil_nrm = Image.new("RGB", (tex_size, tex_size), (128, 128, 255))
    else:
        pil_nrm = pil_nrm.convert("RGB").resize((tex_size, tex_size), Image.Resampling.LANCZOS)
    nrm_path = os.path.join(out_tex_dir, f"{tex_prefix}_normal.png")
    pil_nrm.save(nrm_path, format="PNG")
    written["normal"] = nrm_path

    pil_rgh_src = _blender_image_to_pil(rgh_img) if rgh_img is not None else None
    pil_rgh = _extract_channel_rgb(pil_rgh_src, rgh_ch, default_val=166, size=tex_size)
    rgh_path = os.path.join(out_tex_dir, f"{tex_prefix}_roughness.png")
    pil_rgh.save(rgh_path, format="PNG")
    written["roughness"] = rgh_path

    if write_metallic_smoothness:
        pil_met_src = _blender_image_to_pil(met_img) if met_img is not None else None
        met_l = np.asarray(_extract_channel_l(pil_met_src, met_ch, default_val=38, size=tex_size), dtype=np.uint8)
        rgh_l = np.asarray(_extract_channel_l(pil_rgh_src, rgh_ch, default_val=166, size=tex_size), dtype=np.uint8)
        smooth_l = (255 - rgh_l).astype(np.uint8)
        ms_rgba = np.stack([met_l, met_l, met_l, smooth_l], axis=-1)
        ms_path = os.path.join(out_tex_dir, f"{tex_prefix}_metallic_smoothness.png")
        Image.fromarray(ms_rgba, mode="RGBA").save(ms_path, format="PNG")
        written["metallic_smoothness"] = ms_path

    if emissive_override and os.path.isfile(emissive_override) and os.path.getsize(emissive_override) > 0:
        with Image.open(emissive_override) as em_raw:
            pil_emi = em_raw.convert("RGB").resize((tex_size, tex_size), Image.Resampling.LANCZOS)
        emi_path = os.path.join(out_tex_dir, f"{tex_prefix}_emissive.png")
        pil_emi.save(emi_path, format="PNG")
        written["emissive"] = emi_path
    elif emi_img is not None:
        pil_emi_emb = _blender_image_to_pil(emi_img)
        if pil_emi_emb is not None:
            rgb_emi = pil_emi_emb.convert("RGB")
            if float(np.asarray(rgb_emi, dtype=np.float32).max()) > 4.0:
                rgb_emi = rgb_emi.resize((tex_size, tex_size), Image.Resampling.LANCZOS)
                emi_path = os.path.join(out_tex_dir, f"{tex_prefix}_emissive.png")
                rgb_emi.save(emi_path, format="PNG")
                written["emissive"] = emi_path

    return written


def assign_clean_material(mesh_obj, material_name: str, tex_paths: Dict[str, str]):
    import bpy

    mat = bpy.data.materials.get(material_name)
    if mat is None:
        mat = bpy.data.materials.new(name=material_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out_node = nt.nodes.new("ShaderNodeOutputMaterial")
    out_node.location = (400, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    nt.links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

    def _load_tex(path: str, colorspace: str, loc: Tuple[int, int]):
        img = bpy.data.images.load(path, check_existing=False)
        img.colorspace_settings.name = colorspace
        # Strip path immediately so FBX export never embeds workstation paths.
        base = os.path.basename(path)
        img.name = base
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = img
        node.location = loc
        return node

    if "albedo" in tex_paths:
        n_alb = _load_tex(tex_paths["albedo"], "sRGB", (-320, 260))
        nt.links.new(n_alb.outputs["Color"], bsdf.inputs["Base Color"])
    if "roughness" in tex_paths:
        n_rgh = _load_tex(tex_paths["roughness"], "Non-Color", (-320, 0))
        nt.links.new(n_rgh.outputs["Color"], bsdf.inputs["Roughness"])
    if "normal" in tex_paths:
        n_nrm = _load_tex(tex_paths["normal"], "Non-Color", (-520, -260))
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.location = (-200, -260)
        nt.links.new(n_nrm.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    if "emissive" in tex_paths:
        n_emi = _load_tex(tex_paths["emissive"], "sRGB", (-320, -520))
        emi_inp = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
        if emi_inp is not None:
            nt.links.new(n_emi.outputs["Color"], emi_inp)
        if bsdf.inputs.get("Emission Strength") is not None:
            bsdf.inputs["Emission Strength"].default_value = 1.6

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)
    # Remove unused legacy materials with `.001` suffixes.
    for m in list(bpy.data.materials):
        if m != mat and m.users == 0:
            bpy.data.materials.remove(m)


def measure_fbx_height(fbx_path: str) -> float:
    import bpy

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path, automatic_bone_orientation=False, anim_offset=0.0)
    z_min = float("inf")
    z_max = float("-inf")
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector_from_seq(corner)
            z_min = min(z_min, float(wc.z))
            z_max = max(z_max, float(wc.z))
    if not math.isfinite(z_min) or not math.isfinite(z_max) or z_max <= z_min:
        return 1.0
    return float(z_max - z_min)


def Vector_from_seq(seq):
    from mathutils import Vector

    return Vector((float(seq[0]), float(seq[1]), float(seq[2])))


def import_and_prepare_mesh(input_path: str, model_id: str, target_height: float, facing_yaw_deg: float):
    import bpy
    import numpy as np
    from mathutils import Matrix, Vector

    bpy.ops.wm.read_factory_settings(use_empty=True)
    ext = os.path.splitext(input_path)[1].lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=input_path)
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=input_path, automatic_bone_orientation=False)
    else:
        raise ValueError(f"Unsupported input format '{ext}'; expected .glb, .gltf, or .fbx.")

    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH" and len(o.data.vertices) > 0]
    if not mesh_objs:
        raise RuntimeError(f"No mesh geometry found in input: {input_path}")

    # Clear parents while keeping world transforms, drop imported armatures/empties/lights/cameras.
    for obj in list(mesh_objs):
        mw = obj.matrix_world.copy()
        obj.parent = None
        obj.matrix_world = mw
        for mod in list(obj.modifiers):
            if mod.type == "ARMATURE":
                obj.modifiers.remove(mod)
        obj.vertex_groups.clear()
        if obj.data.uv_layers:
            obj.data.uv_layers[0].name = "UVMap"
            obj.data.uv_layers.active_index = 0

    for obj in list(bpy.data.objects):
        if obj not in mesh_objs:
            bpy.data.objects.remove(obj, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    for obj in mesh_objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    if len(mesh_objs) > 1:
        bpy.ops.object.join()

    mesh_obj = bpy.context.view_layer.objects.active
    mesh_obj.name = f"Mesh_{model_id}"
    mesh_obj.data.name = f"Mesh_{model_id}"

    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    if abs(facing_yaw_deg) > 1e-4:
        rot = Matrix.Rotation(math.radians(facing_yaw_deg), 4, "Z")
        mesh_obj.data.transform(rot)

    n_verts = len(mesh_obj.data.vertices)
    coords = np.empty(n_verts * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get("co", coords)
    coords = coords.reshape((n_verts, 3))

    # Replace any NaN/Inf defensively
    if not np.isfinite(coords).all():
        coords = np.nan_to_num(coords, nan=0.0, posinf=0.0, neginf=0.0)

    mn = coords.min(axis=0)
    mx = coords.max(axis=0)
    raw_height = float(mx[2] - mn[2])
    if raw_height <= 1e-6:
        raise RuntimeError(f"Degenerate mesh height ({raw_height}) for {input_path}")

    scale = float(target_height) / raw_height
    cx = float(0.5 * (mn[0] + mx[0]))
    cy = float(0.5 * (mn[1] + mx[1]))
    min_z = float(mn[2])

    coords[:, 0] = (coords[:, 0] - cx) * scale
    coords[:, 1] = (coords[:, 1] - cy) * scale
    coords[:, 2] = (coords[:, 2] - min_z) * scale
    # Guarantee exact minZ == 0.0
    coords[:, 2] -= float(coords[:, 2].min())

    mesh_obj.data.vertices.foreach_set("co", coords.reshape(-1))
    mesh_obj.data.update()
    mesh_obj.location = Vector((0.0, 0.0, 0.0))
    mesh_obj.rotation_euler = (0.0, 0.0, 0.0)
    mesh_obj.scale = Vector((1.0, 1.0, 1.0))
    return mesh_obj


# ---------------------------------------------------------------------------
# Geometry Analysis & Adaptive Skeleton Specs (10 Archetypes)
# ---------------------------------------------------------------------------


def _v_stats(coords):
    import numpy as np

    mn = coords.min(axis=0)
    mx = coords.max(axis=0)
    sz = np.maximum(mx - mn, 1e-4)
    return mn, mx, sz


def _slice_centroid(coords, z0: float, z1: float, x_range=None, y_range=None, fallback=(0.0, 0.0, 0.5)):
    import numpy as np

    mask = (coords[:, 2] >= z0) & (coords[:, 2] <= z1)
    if x_range is not None:
        mask &= (coords[:, 0] >= x_range[0]) & (coords[:, 0] <= x_range[1])
    if y_range is not None:
        mask &= (coords[:, 1] >= y_range[0]) & (coords[:, 1] <= y_range[1])
    pts = coords[mask]
    if len(pts) < 4:
        return np.array(fallback, dtype=np.float32)
    return pts.mean(axis=0).astype(np.float32)


def _ang_diff(a: float, b: float) -> float:
    d = (a - b + math.pi) % (2.0 * math.pi) - math.pi
    return abs(d)


def detect_tentacle_angles_and_chains(coords, num_tentacles: int = 18):
    """
    Auto-detects radial tentacle lobes in the lower/outer silhouette using a circularly smoothed
    360-bin polar score combining radial reach, lower reach, and angular vertex density.
    Always returns exactly `num_tentacles` sorted angles and 6-bone polyline joints per tentacle.
    """
    import numpy as np

    mn, mx, sz = _v_stats(coords)
    cx = float(0.5 * (mn[0] + mx[0]))
    cy = float(0.5 * (mn[1] + mx[1]))
    h = float(sz[2])

    dx = coords[:, 0] - cx
    dy = coords[:, 1] - cy
    r = np.hypot(dx, dy)
    zn = (coords[:, 2] - mn[2]) / h
    max_r = max(float(np.percentile(r, 98)), 1e-4)

    lower_mask = (zn <= 0.62) & (r >= 0.14 * max_r)
    if int(lower_mask.sum()) < num_tentacles * 12:
        lower_mask = r >= 0.08 * max_r

    pts = coords[lower_mask]
    ang = np.arctan2(pts[:, 1] - cy, pts[:, 0] - cx)
    rad = np.hypot(pts[:, 0] - cx, pts[:, 1] - cy) / max_r
    low_w = np.clip(1.0 - ((pts[:, 2] - mn[2]) / h), 0.15, 1.0)

    n_bins = 360
    bins = np.clip(((ang + math.pi) / (2.0 * math.pi) * n_bins).astype(np.int32), 0, n_bins - 1)
    score = np.zeros(n_bins, dtype=np.float32)
    counts = np.zeros(n_bins, dtype=np.float32)
    max_reach = np.zeros(n_bins, dtype=np.float32)
    np.add.at(score, bins, rad * low_w)
    np.add.at(counts, bins, 1.0)
    np.maximum.at(max_reach, bins, rad)
    density = counts / max(float(counts.max()), 1.0)
    raw_sig = 0.55 * max_reach + 0.30 * (score / max(float(score.max()), 1e-6)) + 0.15 * density

    # Circular Gaussian smoothing
    k_half = 9
    kx = np.arange(-k_half, k_half + 1, dtype=np.float32)
    kern = np.exp(-0.5 * (kx / 3.8) ** 2)
    kern /= kern.sum()
    padded = np.concatenate([raw_sig[-k_half:], raw_sig, raw_sig[:k_half]])
    smooth = np.convolve(padded, kern, mode="valid")

    # Local peak detection sorted by prominence/score
    peaks: List[Tuple[float, int]] = []
    for i in range(n_bins):
        left = smooth[(i - 1) % n_bins]
        right = smooth[(i + 1) % n_bins]
        if smooth[i] >= left and smooth[i] >= right:
            peaks.append((float(smooth[i]), i))
    peaks.sort(key=lambda item: item[0], reverse=True)

    selected_bins: List[int] = []
    min_sep_bins = 11
    for _, b in peaks:
        if all(min((b - sb) % n_bins, (sb - b) % n_bins) >= min_sep_bins for sb in selected_bins):
            selected_bins.append(b)
            if len(selected_bins) >= num_tentacles:
                break

    # Fill any missing peaks inside largest angular gaps so count is always exactly 18.
    while len(selected_bins) < num_tentacles:
        if not selected_bins:
            selected_bins = [int(round(i * n_bins / num_tentacles)) % n_bins for i in range(num_tentacles)]
            break
        selected_bins.sort()
        best_gap = -1
        best_mid = 0
        for idx in range(len(selected_bins)):
            a = selected_bins[idx]
            b = selected_bins[(idx + 1) % len(selected_bins)]
            gap = (b - a) % n_bins
            if gap == 0:
                gap = n_bins
            if gap > best_gap:
                best_gap = gap
                best_mid = (a + gap // 2) % n_bins
        selected_bins.append(best_mid)

    selected_bins.sort()
    angles = [((b + 0.5) / n_bins) * 2.0 * math.pi - math.pi for b in selected_bins]

    # Trace 7 joint stations (producing 6 bones per tentacle chain) from mantle rim to tip.
    all_ang = np.arctan2(coords[:, 1] - cy, coords[:, 0] - cx)
    all_r = np.hypot(coords[:, 0] - cx, coords[:, 1] - cy)
    all_zn = (coords[:, 2] - mn[2]) / h

    chains: List[List[Tuple[float, float, float]]] = []
    for i, th in enumerate(angles):
        prev_th = angles[(i - 1) % num_tentacles]
        next_th = angles[(i + 1) % num_tentacles]
        gap_prev = _ang_diff(th, prev_th)
        gap_next = _ang_diff(next_th, th)
        half_wedge = max(math.radians(8.5), min(math.radians(17.5), 0.52 * min(gap_prev, gap_next)))
        diff = np.abs((all_ang - th + math.pi) % (2.0 * math.pi) - math.pi)
        wmask = (diff <= half_wedge) & (all_zn <= 0.60) & (all_r >= 0.10 * max_r)
        wpts = coords[wmask]

        root_r = 0.24 * max_r
        root_z = float(mn[2] + 0.48 * h)
        tip_r = 0.78 * max_r
        tip_z = float(mn[2] + 0.04 * h)

        if len(wpts) >= 12:
            w_r = np.hypot(wpts[:, 0] - cx, wpts[:, 1] - cy)
            w_zn = (wpts[:, 2] - mn[2]) / h
            tip_r = float(max(np.percentile(w_r, 94), 0.36 * max_r))
            tip_z = float(max(mn[2] + 0.02 * h, np.percentile(wpts[:, 2], 6)))
            high_w = wpts[w_zn >= 0.36]
            if len(high_w) >= 4:
                root_r = float(min(0.42 * max_r, max(0.16 * max_r, np.percentile(np.hypot(high_w[:, 0] - cx, high_w[:, 1] - cy), 45))))
                root_z = float(np.clip(np.median(high_w[:, 2]), mn[2] + 0.38 * h, mn[2] + 0.56 * h))

        joints: List[Tuple[float, float, float]] = []
        cos_t = math.cos(th)
        sin_t = math.sin(th)
        for s in range(7):
            u = s / 6.0
            # Arch outward slightly then curl toward the tip along the actual sector.
            rr = root_r + (tip_r - root_r) * (u ** 0.88)
            zz = root_z + (tip_z - root_z) * (u ** 1.08)
            if len(wpts) >= 18:
                u0 = max(0.0, u - 0.11)
                u1 = min(1.0, u + 0.11)
                wr = np.hypot(wpts[:, 0] - cx, wpts[:, 1] - cy)
                span_r = max(tip_r - root_r, 1e-4)
                prog = np.clip((wr - root_r) / span_r, 0.0, 1.0)
                band = wpts[(prog >= u0) & (prog <= u1)]
                if len(band) >= 4:
                    br = float(np.median(np.hypot(band[:, 0] - cx, band[:, 1] - cy)))
                    bz = float(np.median(band[:, 2]))
                    rr = 0.55 * rr + 0.45 * br
                    zz = 0.45 * zz + 0.55 * bz
            joints.append((cx + cos_t * rr, cy + sin_t * rr, float(max(mn[2] + 0.01 * h, zz))))
        chains.append(joints)
    return angles, chains


class BoneDef:
    __slots__ = ("name", "head", "tail", "parent", "zone", "deform_skin")

    def __init__(
        self,
        name: str,
        head: Tuple[float, float, float],
        tail: Tuple[float, float, float],
        parent: Optional[str],
        zone: str,
        deform_skin: bool = True,
    ):
        self.name = name
        self.head = (float(head[0]), float(head[1]), float(head[2]))
        self.tail = (float(tail[0]), float(tail[1]), float(tail[2]))
        self.parent = parent
        self.zone = zone
        self.deform_skin = deform_skin


def _add_chain(
    bones: List[BoneDef],
    prefix: str,
    points: Sequence[Tuple[float, float, float]],
    parent: str,
    zone: str,
) -> None:
    prev = parent
    for i in range(len(points) - 1):
        bname = f"{prefix}_{i + 1:02d}"
        bones.append(BoneDef(bname, points[i], points[i + 1], prev, zone))
        prev = bname


def _lerp3(a, b, t: float) -> Tuple[float, float, float]:
    return (
        float(a[0] + (b[0] - a[0]) * t),
        float(a[1] + (b[1] - a[1]) * t),
        float(a[2] + (b[2] - a[2]) * t),
    )


def _polyline_from_endpoints(p0, p1, segments: int, arc_offset=(0.0, 0.0, 0.0)):
    pts = []
    for i in range(segments + 1):
        t = i / float(segments)
        bend = math.sin(t * math.pi)
        base = _lerp3(p0, p1, t)
        pts.append((base[0] + arc_offset[0] * bend, base[1] + arc_offset[1] * bend, base[2] + arc_offset[2] * bend))
    return pts


def build_skeleton_spec(archetype: str, coords) -> Tuple[List[BoneDef], Dict[str, object]]:
    import numpy as np

    mn, mx, sz = _v_stats(coords)
    h = float(sz[2])
    wx = float(sz[0])
    wy = float(sz[1])
    cx = float(0.5 * (mn[0] + mx[0]))
    cy = float(0.5 * (mn[1] + mx[1]))
    z0 = float(mn[2])
    meta: Dict[str, object] = {
        "archetype": archetype,
        "height": h,
        "width_x": wx,
        "depth_y": wy,
        "center_xy": (cx, cy),
        "min_z": z0,
    }
    bones: List[BoneDef] = []

    def zp(frac: float) -> float:
        return z0 + frac * h

    if archetype == "TentacleBrain":
        # 23 core/crown/brain bones + 18 * 6 = 108 tentacle bones = EXACTLY 131 bones.
        angles, chains = detect_tentacle_angles_and_chains(coords, num_tentacles=18)
        meta["tentacle_angles"] = angles
        max_r = max(float(np.percentile(np.hypot(coords[:, 0] - cx, coords[:, 1] - cy), 95)), 1e-4)
        meta["max_r"] = max_r

        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Core", (cx, cy, zp(0.32)), (cx, cy, zp(0.46)), "Root", "core"))
        bones.append(BoneDef("Mantle_Base", (cx, cy, zp(0.42)), (cx, cy, zp(0.56)), "Core", "mantle"))
        bones.append(BoneDef("Brain_Center", (cx, cy, zp(0.56)), (cx, cy, zp(0.72)), "Mantle_Base", "brain"))
        bones.append(BoneDef("Brain_Upper", (cx, cy, zp(0.72)), (cx, cy, zp(0.86)), "Brain_Center", "brain"))
        bones.append(BoneDef("Brain_Apex", (cx, cy, zp(0.86)), (cx, cy, zp(0.98)), "Brain_Upper", "brain"))
        bones.append(BoneDef("Brain_Lobe_L", (cx - 0.14 * wx, cy, zp(0.68)), (cx - 0.30 * wx, cy, zp(0.78)), "Brain_Center", "brain_l"))
        bones.append(BoneDef("Brain_Lobe_R", (cx + 0.14 * wx, cy, zp(0.68)), (cx + 0.30 * wx, cy, zp(0.78)), "Brain_Center", "brain_r"))
        bones.append(BoneDef("Brain_Lobe_F", (cx, cy - 0.14 * wy, zp(0.68)), (cx, cy - 0.30 * wy, zp(0.76)), "Brain_Center", "brain_f"))
        bones.append(BoneDef("Brain_Lobe_B", (cx, cy + 0.14 * wy, zp(0.68)), (cx, cy + 0.30 * wy, zp(0.76)), "Brain_Center", "brain_b"))

        crown_dirs = [
            ("Crown_Front", 0.0, -1.0),
            ("Crown_Back", 0.0, 1.0),
            ("Crown_L", -1.0, 0.0),
            ("Crown_R", 1.0, 0.0),
            ("Crown_FL", -0.707, -0.707),
            ("Crown_FR", 0.707, -0.707),
            ("Crown_BL", -0.707, 0.707),
            ("Crown_BR", 0.707, 0.707),
        ]
        for cname, dx_d, dy_d in crown_dirs:
            bones.append(
                BoneDef(
                    cname,
                    (cx + dx_d * 0.18 * wx, cy + dy_d * 0.18 * wy, zp(0.78)),
                    (cx + dx_d * 0.30 * wx, cy + dy_d * 0.30 * wy, zp(0.92)),
                    "Brain_Upper",
                    "crown",
                )
            )

        bones.append(BoneDef("Eye_Center", (cx, cy - 0.24 * wy, zp(0.58)), (cx, cy - 0.38 * wy, zp(0.58)), "Brain_Center", "eye"))
        bones.append(BoneDef("Eye_L", (cx - 0.14 * wx, cy - 0.21 * wy, zp(0.62)), (cx - 0.24 * wx, cy - 0.32 * wy, zp(0.64)), "Brain_Center", "eye"))
        bones.append(BoneDef("Eye_R", (cx + 0.14 * wx, cy - 0.21 * wy, zp(0.62)), (cx + 0.24 * wx, cy - 0.32 * wy, zp(0.64)), "Brain_Center", "eye"))
        bones.append(BoneDef("Oral_Cavity", (cx, cy - 0.10 * wy, zp(0.42)), (cx, cy - 0.20 * wy, zp(0.32)), "Mantle_Base", "mantle"))
        bones.append(BoneDef("Aura_Anchor", (cx, cy, zp(0.96)), (cx, cy, zp(1.04)), "Brain_Apex", "brain", deform_skin=False))

        for idx, joints in enumerate(chains, start=1):
            _add_chain(bones, f"Tentacle_{idx:02d}", joints, "Mantle_Base", f"tent_{idx:02d}")
        assert len(bones) == 131, f"TentacleBrain expected 131 bones, got {len(bones)}"
        return bones, meta

    if archetype == "InsectoidWingedQueen":
        # 54 bones: 4 wings (3+3+2+2=10) + 6 legs x 4 (24) + 2 antennae x 3 (6) + abdomen (4) + core (10).
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy + 0.03 * wy, zp(0.40)), (cx, cy + 0.02 * wy, zp(0.49)), "Root", "core"))
        bones.append(BoneDef("Thorax_Lower", (cx, cy, zp(0.49)), (cx, cy - 0.04 * wy, zp(0.60)), "Pelvis", "core"))
        bones.append(BoneDef("Thorax_Upper", (cx, cy - 0.04 * wy, zp(0.60)), (cx, cy - 0.08 * wy, zp(0.71)), "Thorax_Lower", "core"))
        bones.append(BoneDef("Neck", (cx, cy - 0.08 * wy, zp(0.71)), (cx, cy - 0.12 * wy, zp(0.77)), "Thorax_Upper", "head"))
        bones.append(BoneDef("Head", (cx, cy - 0.12 * wy, zp(0.77)), (cx, cy - 0.22 * wy, zp(0.84)), "Neck", "head"))
        bones.append(BoneDef("Mandible_L", (cx - 0.04 * wx, cy - 0.18 * wy, zp(0.77)), (cx - 0.09 * wx, cy - 0.28 * wy, zp(0.74)), "Head", "head"))
        bones.append(BoneDef("Mandible_R", (cx + 0.04 * wx, cy - 0.18 * wy, zp(0.77)), (cx + 0.09 * wx, cy - 0.28 * wy, zp(0.74)), "Head", "head"))
        bones.append(BoneDef("Crown", (cx, cy - 0.11 * wy, zp(0.84)), (cx, cy - 0.08 * wy, zp(0.95)), "Head", "head"))
        ab_pts = _polyline_from_endpoints((cx, cy + 0.08 * wy, zp(0.42)), (cx, cy + 0.44 * wy, zp(0.28)), 4, arc_offset=(0.0, 0.0, 0.05 * h))
        _add_chain(bones, "Abdomen", ab_pts, "Pelvis", "abdomen")
        bones.append(BoneDef("Stinger", (cx, cy + 0.44 * wy, zp(0.28)), (cx, cy + 0.52 * wy, zp(0.20)), "Abdomen_04", "abdomen"))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            ant_pts = _polyline_from_endpoints(
                (cx + sgn * 0.04 * wx, cy - 0.16 * wy, zp(0.84)),
                (cx + sgn * 0.14 * wx, cy - 0.34 * wy, zp(0.97)),
                3,
                arc_offset=(sgn * 0.03 * wx, -0.02 * wy, 0.03 * h),
            )
            _add_chain(bones, f"Antenna_{side}", ant_pts, "Head", f"ant_{side}")

            wf_pts = _polyline_from_endpoints(
                (cx + sgn * 0.06 * wx, cy + 0.02 * wy, zp(0.68)),
                (cx + sgn * 0.48 * wx, cy + 0.18 * wy, zp(0.88)),
                3,
                arc_offset=(0.0, 0.04 * wy, 0.07 * h),
            )
            _add_chain(bones, f"Wing_Fore_{side}", wf_pts, "Thorax_Upper", f"wfore_{side}")

            wh_pts = _polyline_from_endpoints(
                (cx + sgn * 0.06 * wx, cy + 0.07 * wy, zp(0.60)),
                (cx + sgn * 0.40 * wx, cy + 0.28 * wy, zp(0.62)),
                2,
                arc_offset=(0.0, 0.03 * wy, -0.02 * h),
            )
            _add_chain(bones, f"Wing_Hind_{side}", wh_pts, "Thorax_Lower", f"whind_{side}")

            leg_specs = (
                ("Front", -0.10, -0.22, 0.52, 0.28),
                ("Mid", 0.00, 0.00, 0.48, 0.32),
                ("Rear", 0.12, 0.22, 0.44, 0.30),
            )
            for lname, y_root, y_tip, z_root, r_mid in leg_specs:
                l_pts = [
                    (cx + sgn * 0.07 * wx, cy + y_root * wy, zp(z_root)),
                    (cx + sgn * (0.20 * wx), cy + (y_root + 0.35 * (y_tip - y_root)) * wy, zp(z_root + 0.04)),
                    (cx + sgn * (r_mid * wx), cy + (y_root + 0.72 * (y_tip - y_root)) * wy, zp(0.30)),
                    (cx + sgn * (r_mid * 0.92 * wx), cy + y_tip * wy, zp(0.11)),
                    (cx + sgn * (r_mid * 0.98 * wx), cy + (y_tip - 0.02) * wy, z0 + 0.01 * h),
                ]
                _add_chain(bones, f"Leg_{lname}_{side}", l_pts, "Thorax_Lower" if lname != "Rear" else "Pelvis", f"leg_{lname}_{side}")
        return bones, meta

    if archetype == "AvianWinged":
        # 39 bones: core(4) + neck/head/beak/crest(6) + wings(14) + talon legs(8) + tail fan(7).
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy + 0.04 * wy, zp(0.42)), (cx, cy + 0.01 * wy, zp(0.52)), "Root", "core"))
        bones.append(BoneDef("Spine", (cx, cy + 0.01 * wy, zp(0.52)), (cx, cy - 0.03 * wy, zp(0.64)), "Pelvis", "core"))
        bones.append(BoneDef("Chest", (cx, cy - 0.03 * wy, zp(0.64)), (cx, cy - 0.08 * wy, zp(0.76)), "Spine", "core"))
        bones.append(BoneDef("Neck_01", (cx, cy - 0.08 * wy, zp(0.76)), (cx, cy - 0.14 * wy, zp(0.83)), "Chest", "head"))
        bones.append(BoneDef("Neck_02", (cx, cy - 0.14 * wy, zp(0.83)), (cx, cy - 0.18 * wy, zp(0.89)), "Neck_01", "head"))
        bones.append(BoneDef("Head", (cx, cy - 0.18 * wy, zp(0.89)), (cx, cy - 0.25 * wy, zp(0.93)), "Neck_02", "head"))
        bones.append(BoneDef("Beak_Upper", (cx, cy - 0.25 * wy, zp(0.91)), (cx, cy - 0.36 * wy, zp(0.88)), "Head", "head"))
        bones.append(BoneDef("Beak_Lower", (cx, cy - 0.24 * wy, zp(0.88)), (cx, cy - 0.34 * wy, zp(0.85)), "Head", "head"))
        bones.append(BoneDef("Crest", (cx, cy - 0.17 * wy, zp(0.93)), (cx, cy - 0.08 * wy, zp(0.99)), "Head", "head"))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            w_pts = _polyline_from_endpoints(
                (cx + sgn * 0.08 * wx, cy - 0.02 * wy, zp(0.72)),
                (cx + sgn * 0.49 * wx, cy + 0.12 * wy, zp(0.82)),
                5,
                arc_offset=(0.0, 0.03 * wy, 0.09 * h),
            )
            _add_chain(bones, f"Wing_{side}", w_pts, "Chest", f"wing_{side}")
            f_pts = _polyline_from_endpoints(
                (cx + sgn * 0.24 * wx, cy + 0.06 * wy, zp(0.72)),
                (cx + sgn * 0.42 * wx, cy + 0.22 * wy, zp(0.60)),
                2,
            )
            _add_chain(bones, f"Feather_{side}", f_pts, f"Wing_{side}_03", f"wing_{side}")

            l_pts = [
                (cx + sgn * 0.08 * wx, cy + 0.02 * wy, zp(0.42)),
                (cx + sgn * 0.10 * wx, cy + 0.05 * wy, zp(0.28)),
                (cx + sgn * 0.11 * wx, cy + 0.01 * wy, zp(0.14)),
                (cx + sgn * 0.11 * wx, cy - 0.04 * wy, zp(0.05)),
                (cx + sgn * 0.11 * wx, cy - 0.12 * wy, z0 + 0.01 * h),
            ]
            _add_chain(bones, f"Leg_{side}", l_pts, "Pelvis", f"leg_{side}")

        t_pts = _polyline_from_endpoints((cx, cy + 0.10 * wy, zp(0.42)), (cx, cy + 0.44 * wy, zp(0.24)), 3)
        _add_chain(bones, "Tail", t_pts, "Pelvis", "tail")
        for side, sgn in (("L", -1.0), ("R", 1.0)):
            tf_pts = _polyline_from_endpoints(
                (cx + sgn * 0.05 * wx, cy + 0.16 * wy, zp(0.38)),
                (cx + sgn * 0.20 * wx, cy + 0.40 * wy, zp(0.26)),
                2,
            )
            _add_chain(bones, f"Tail_Fan_{side}", tf_pts, "Tail_01", "tail")
        return bones, meta

    if archetype == "BipedFourArm":
        # 52 bones (within 48-62): core(8) + 4 arms x 5 (20) + 2 legs x 4 (8) + carapace/props(16).
        hip_z = zp(0.44)
        meta["hip_z"] = hip_z
        meta["upper_arm_z"] = zp(0.73)
        meta["lower_arm_z"] = zp(0.56)
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy, zp(0.42)), (cx, cy, zp(0.50)), "Root", "core"))
        bones.append(BoneDef("Spine_01", (cx, cy, zp(0.50)), (cx, cy, zp(0.59)), "Pelvis", "core"))
        bones.append(BoneDef("Spine_02", (cx, cy, zp(0.59)), (cx, cy, zp(0.68)), "Spine_01", "core"))
        bones.append(BoneDef("Chest", (cx, cy, zp(0.68)), (cx, cy, zp(0.79)), "Spine_02", "core"))
        bones.append(BoneDef("Neck", (cx, cy - 0.02 * wy, zp(0.79)), (cx, cy - 0.04 * wy, zp(0.85)), "Chest", "head"))
        bones.append(BoneDef("Head", (cx, cy - 0.04 * wy, zp(0.85)), (cx, cy - 0.08 * wy, zp(0.95)), "Neck", "head"))
        bones.append(BoneDef("Jaw", (cx, cy - 0.08 * wy, zp(0.85)), (cx, cy - 0.16 * wy, zp(0.82)), "Head", "head"))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            au_pts = [
                (cx + sgn * 0.08 * wx, cy, zp(0.75)),
                (cx + sgn * 0.18 * wx, cy, zp(0.74)),
                (cx + sgn * 0.30 * wx, cy - 0.04 * wy, zp(0.68)),
                (cx + sgn * 0.40 * wx, cy - 0.10 * wy, zp(0.63)),
                (cx + sgn * 0.46 * wx, cy - 0.16 * wy, zp(0.59)),
                (cx + sgn * 0.49 * wx, cy - 0.22 * wy, zp(0.56)),
            ]
            _add_chain(bones, f"Arm_Upper_{side}", au_pts, "Chest", f"arm_u_{side}")

            al_pts = [
                (cx + sgn * 0.08 * wx, cy + 0.02 * wy, zp(0.59)),
                (cx + sgn * 0.17 * wx, cy, zp(0.57)),
                (cx + sgn * 0.27 * wx, cy - 0.05 * wy, zp(0.50)),
                (cx + sgn * 0.35 * wx, cy - 0.12 * wy, zp(0.44)),
                (cx + sgn * 0.41 * wx, cy - 0.17 * wy, zp(0.40)),
                (cx + sgn * 0.44 * wx, cy - 0.22 * wy, zp(0.37)),
            ]
            _add_chain(bones, f"Arm_Lower_{side}", al_pts, "Spine_02", f"arm_l_{side}")

            leg_pts = [
                (cx + sgn * 0.12 * wx, cy, zp(0.43)),
                (cx + sgn * 0.14 * wx, cy - 0.02 * wy, zp(0.25)),
                (cx + sgn * 0.15 * wx, cy + 0.02 * wy, zp(0.09)),
                (cx + sgn * 0.15 * wx, cy - 0.06 * wy, zp(0.03)),
                (cx + sgn * 0.15 * wx, cy - 0.14 * wy, z0 + 0.01 * h),
            ]
            _add_chain(bones, f"Leg_{side}", leg_pts, "Pelvis", f"leg_{side}")

            bones.append(BoneDef(f"Pauldron_{side}", (cx + sgn * 0.14 * wx, cy, zp(0.79)), (cx + sgn * 0.28 * wx, cy + 0.03 * wy, zp(0.84)), "Chest", "core"))
            bones.append(BoneDef(f"Prop_Flask_{side}", (cx + sgn * 0.18 * wx, cy + 0.10 * wy, zp(0.44)), (cx + sgn * 0.23 * wx, cy + 0.14 * wy, zp(0.34)), "Pelvis", "prop"))
            bones.append(BoneDef(f"Prop_Scroll_{side}", (cx + sgn * 0.16 * wx, cy + 0.14 * wy, zp(0.58)), (cx + sgn * 0.21 * wx, cy + 0.22 * wy, zp(0.64)), "Spine_02", "prop"))

        bones.append(BoneDef("Carapace_Upper", (cx, cy + 0.12 * wy, zp(0.74)), (cx, cy + 0.28 * wy, zp(0.82)), "Chest", "back"))
        bones.append(BoneDef("Carapace_Lower", (cx, cy + 0.12 * wy, zp(0.56)), (cx, cy + 0.26 * wy, zp(0.60)), "Spine_02", "back"))
        bones.append(BoneDef("BackPack_01", (cx, cy + 0.18 * wy, zp(0.66)), (cx, cy + 0.30 * wy, zp(0.72)), "Spine_02", "back"))
        bones.append(BoneDef("BackPack_02", (cx, cy + 0.24 * wy, zp(0.72)), (cx, cy + 0.34 * wy, zp(0.86)), "BackPack_01", "back"))
        bones.append(BoneDef("Belt_Front", (cx, cy - 0.12 * wy, zp(0.44)), (cx, cy - 0.20 * wy, zp(0.36)), "Pelvis", "core"))
        bones.append(BoneDef("Belt_Back", (cx, cy + 0.12 * wy, zp(0.44)), (cx, cy + 0.20 * wy, zp(0.36)), "Pelvis", "core"))
        bones.append(BoneDef("Belt_L", (cx - 0.14 * wx, cy, zp(0.44)), (cx - 0.22 * wx, cy, zp(0.36)), "Pelvis", "core"))
        bones.append(BoneDef("Belt_R", (cx + 0.14 * wx, cy, zp(0.44)), (cx + 0.22 * wx, cy, zp(0.36)), "Pelvis", "core"))
        bones.append(BoneDef("Crest_01", (cx, cy - 0.02 * wy, zp(0.93)), (cx, cy + 0.05 * wy, zp(0.99)), "Head", "head"))
        bones.append(BoneDef("Crest_02", (cx, cy + 0.05 * wy, zp(0.99)), (cx, cy + 0.13 * wy, zp(0.94)), "Crest_01", "head"))
        return bones, meta

    if archetype == "BipedToadKing":
        # 37 bones: core/vocal/crest/eyes(16) + arms(8) + legs(8) + dorsal/tongue/hip(5).
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy, zp(0.36)), (cx, cy, zp(0.45)), "Root", "core"))
        bones.append(BoneDef("Belly", (cx, cy - 0.06 * wy, zp(0.42)), (cx, cy - 0.24 * wy, zp(0.46)), "Pelvis", "belly"))
        bones.append(BoneDef("Spine", (cx, cy, zp(0.45)), (cx, cy - 0.02 * wy, zp(0.58)), "Pelvis", "core"))
        bones.append(BoneDef("Chest", (cx, cy - 0.02 * wy, zp(0.58)), (cx, cy - 0.05 * wy, zp(0.71)), "Spine", "core"))
        bones.append(BoneDef("Neck", (cx, cy - 0.05 * wy, zp(0.71)), (cx, cy - 0.09 * wy, zp(0.77)), "Chest", "head"))
        bones.append(BoneDef("Head", (cx, cy - 0.09 * wy, zp(0.77)), (cx, cy - 0.22 * wy, zp(0.86)), "Neck", "head"))
        bones.append(BoneDef("Jaw", (cx, cy - 0.14 * wy, zp(0.77)), (cx, cy - 0.28 * wy, zp(0.72)), "Head", "head"))
        bones.append(BoneDef("VocalSac", (cx, cy - 0.14 * wy, zp(0.68)), (cx, cy - 0.34 * wy, zp(0.62)), "Jaw", "vocal"))
        bones.append(BoneDef("VocalSac_L", (cx - 0.08 * wx, cy - 0.18 * wy, zp(0.67)), (cx - 0.22 * wx, cy - 0.28 * wy, zp(0.62)), "VocalSac", "vocal"))
        bones.append(BoneDef("VocalSac_R", (cx + 0.08 * wx, cy - 0.18 * wy, zp(0.67)), (cx + 0.22 * wx, cy - 0.28 * wy, zp(0.62)), "VocalSac", "vocal"))
        bones.append(BoneDef("Crest_01", (cx, cy - 0.06 * wy, zp(0.86)), (cx, cy + 0.04 * wy, zp(0.95)), "Head", "head"))
        bones.append(BoneDef("Crest_02", (cx, cy + 0.04 * wy, zp(0.95)), (cx, cy + 0.14 * wy, zp(0.88)), "Crest_01", "head"))
        bones.append(BoneDef("Crown", (cx, cy - 0.12 * wy, zp(0.88)), (cx, cy - 0.12 * wy, zp(0.99)), "Head", "head"))
        bones.append(BoneDef("Eye_L", (cx - 0.10 * wx, cy - 0.18 * wy, zp(0.86)), (cx - 0.16 * wx, cy - 0.25 * wy, zp(0.90)), "Head", "head"))
        bones.append(BoneDef("Eye_R", (cx + 0.10 * wx, cy - 0.18 * wy, zp(0.86)), (cx + 0.16 * wx, cy - 0.25 * wy, zp(0.90)), "Head", "head"))
        bones.append(BoneDef("Tongue_01", (cx, cy - 0.20 * wy, zp(0.76)), (cx, cy - 0.30 * wy, zp(0.74)), "Jaw", "head"))
        bones.append(BoneDef("Tongue_02", (cx, cy - 0.30 * wy, zp(0.74)), (cx, cy - 0.40 * wy, zp(0.70)), "Tongue_01", "head"))
        bones.append(BoneDef("Dorsal_L", (cx - 0.10 * wx, cy + 0.10 * wy, zp(0.66)), (cx - 0.20 * wx, cy + 0.24 * wy, zp(0.74)), "Chest", "core"))
        bones.append(BoneDef("Dorsal_R", (cx + 0.10 * wx, cy + 0.10 * wy, zp(0.66)), (cx + 0.20 * wx, cy + 0.24 * wy, zp(0.74)), "Chest", "core"))
        bones.append(BoneDef("Hip_Pack", (cx, cy + 0.14 * wy, zp(0.40)), (cx, cy + 0.26 * wy, zp(0.36)), "Pelvis", "core"))
        for side, sgn in (("L", -1.0), ("R", 1.0)):
            a_pts = [
                (cx + sgn * 0.12 * wx, cy, zp(0.66)),
                (cx + sgn * 0.26 * wx, cy - 0.04 * wy, zp(0.56)),
                (cx + sgn * 0.36 * wx, cy - 0.12 * wy, zp(0.42)),
                (cx + sgn * 0.42 * wx, cy - 0.18 * wy, zp(0.30)),
                (cx + sgn * 0.46 * wx, cy - 0.22 * wy, zp(0.22)),
            ]
            _add_chain(bones, f"Arm_{side}", a_pts, "Chest", f"arm_{side}")
            l_pts = [
                (cx + sgn * 0.16 * wx, cy + 0.02 * wy, zp(0.34)),
                (cx + sgn * 0.24 * wx, cy - 0.05 * wy, zp(0.22)),
                (cx + sgn * 0.22 * wx, cy + 0.04 * wy, zp(0.10)),
                (cx + sgn * 0.24 * wx, cy - 0.06 * wy, zp(0.03)),
                (cx + sgn * 0.26 * wx, cy - 0.16 * wy, z0 + 0.01 * h),
            ]
            _add_chain(bones, f"Leg_{side}", l_pts, "Pelvis", f"leg_{side}")
        return bones, meta

    if archetype == "BloatedBipedTail":
        # 35 bones: core/belly/pustules(13) + arms(8) + legs(8) + 6-bone tail(6).
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy, zp(0.38)), (cx, cy, zp(0.47)), "Root", "core"))
        bones.append(BoneDef("Belly_Main", (cx, cy - 0.06 * wy, zp(0.46)), (cx, cy - 0.28 * wy, zp(0.49)), "Pelvis", "belly"))
        bones.append(BoneDef("Belly_Lower", (cx, cy - 0.08 * wy, zp(0.39)), (cx, cy - 0.26 * wy, zp(0.35)), "Belly_Main", "belly"))
        bones.append(BoneDef("Pustule_Front", (cx, cy - 0.24 * wy, zp(0.50)), (cx, cy - 0.36 * wy, zp(0.52)), "Belly_Main", "belly"))
        bones.append(BoneDef("Pustule_L", (cx - 0.16 * wx, cy - 0.08 * wy, zp(0.54)), (cx - 0.28 * wx, cy - 0.14 * wy, zp(0.58)), "Belly_Main", "belly"))
        bones.append(BoneDef("Pustule_R", (cx + 0.16 * wx, cy - 0.08 * wy, zp(0.54)), (cx + 0.28 * wx, cy - 0.14 * wy, zp(0.58)), "Belly_Main", "belly"))
        bones.append(BoneDef("Pustule_Back", (cx, cy + 0.14 * wy, zp(0.62)), (cx, cy + 0.28 * wy, zp(0.70)), "Pelvis", "core"))
        bones.append(BoneDef("Spine", (cx, cy, zp(0.47)), (cx, cy - 0.02 * wy, zp(0.61)), "Pelvis", "core"))
        bones.append(BoneDef("Chest", (cx, cy - 0.02 * wy, zp(0.61)), (cx, cy - 0.05 * wy, zp(0.74)), "Spine", "core"))
        bones.append(BoneDef("Neck", (cx, cy - 0.05 * wy, zp(0.74)), (cx, cy - 0.09 * wy, zp(0.81)), "Chest", "head"))
        bones.append(BoneDef("Head", (cx, cy - 0.09 * wy, zp(0.81)), (cx, cy - 0.16 * wy, zp(0.93)), "Neck", "head"))
        bones.append(BoneDef("Jaw", (cx, cy - 0.12 * wy, zp(0.81)), (cx, cy - 0.22 * wy, zp(0.76)), "Head", "head"))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            a_pts = [
                (cx + sgn * 0.14 * wx, cy, zp(0.69)),
                (cx + sgn * 0.28 * wx, cy - 0.02 * wy, zp(0.59)),
                (cx + sgn * 0.36 * wx, cy - 0.10 * wy, zp(0.44)),
                (cx + sgn * 0.42 * wx, cy - 0.16 * wy, zp(0.30)),
                (cx + sgn * 0.45 * wx, cy - 0.20 * wy, zp(0.22)),
            ]
            _add_chain(bones, f"Arm_{side}", a_pts, "Chest", f"arm_{side}")
            l_pts = [
                (cx + sgn * 0.14 * wx, cy, zp(0.37)),
                (cx + sgn * 0.16 * wx, cy - 0.03 * wy, zp(0.23)),
                (cx + sgn * 0.16 * wx, cy + 0.02 * wy, zp(0.09)),
                (cx + sgn * 0.16 * wx, cy - 0.06 * wy, zp(0.03)),
                (cx + sgn * 0.16 * wx, cy - 0.13 * wy, z0 + 0.01 * h),
            ]
            _add_chain(bones, f"Leg_{side}", l_pts, "Pelvis", f"leg_{side}")

        t_pts = _polyline_from_endpoints((cx, cy + 0.10 * wy, zp(0.34)), (cx, cy + 0.48 * wy, zp(0.08)), 6, arc_offset=(0.0, 0.0, 0.05 * h))
        _add_chain(bones, "Tail", t_pts, "Pelvis", "tail")
        return bones, meta

    if archetype == "QuadrupedFungalBrute":
        # 34 bones: core(8) + 4 legs x 4(16) + fungal cap stack(8) + tail(2).
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy + 0.16 * wy, zp(0.46)), (cx, cy + 0.04 * wy, zp(0.50)), "Root", "core"))
        bones.append(BoneDef("Spine_01", (cx, cy + 0.04 * wy, zp(0.50)), (cx, cy - 0.08 * wy, zp(0.54)), "Pelvis", "core"))
        bones.append(BoneDef("Spine_02", (cx, cy - 0.08 * wy, zp(0.54)), (cx, cy - 0.18 * wy, zp(0.58)), "Spine_01", "core"))
        bones.append(BoneDef("Chest", (cx, cy - 0.18 * wy, zp(0.58)), (cx, cy - 0.28 * wy, zp(0.60)), "Spine_02", "core"))
        bones.append(BoneDef("Neck", (cx, cy - 0.28 * wy, zp(0.60)), (cx, cy - 0.36 * wy, zp(0.64)), "Chest", "head"))
        bones.append(BoneDef("Head", (cx, cy - 0.36 * wy, zp(0.64)), (cx, cy - 0.46 * wy, zp(0.60)), "Neck", "head"))
        bones.append(BoneDef("Jaw", (cx, cy - 0.38 * wy, zp(0.58)), (cx, cy - 0.47 * wy, zp(0.50)), "Head", "head"))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            fl_pts = [
                (cx + sgn * 0.22 * wx, cy - 0.22 * wy, zp(0.52)),
                (cx + sgn * 0.26 * wx, cy - 0.20 * wy, zp(0.34)),
                (cx + sgn * 0.27 * wx, cy - 0.22 * wy, zp(0.16)),
                (cx + sgn * 0.27 * wx, cy - 0.27 * wy, zp(0.05)),
                (cx + sgn * 0.27 * wx, cy - 0.34 * wy, z0 + 0.01 * h),
            ]
            _add_chain(bones, f"Leg_Front_{side}", fl_pts, "Chest", f"leg_f_{side}")
            rl_pts = [
                (cx + sgn * 0.20 * wx, cy + 0.18 * wy, zp(0.46)),
                (cx + sgn * 0.23 * wx, cy + 0.20 * wy, zp(0.30)),
                (cx + sgn * 0.23 * wx, cy + 0.16 * wy, zp(0.15)),
                (cx + sgn * 0.23 * wx, cy + 0.12 * wy, zp(0.05)),
                (cx + sgn * 0.23 * wx, cy + 0.06 * wy, z0 + 0.01 * h),
            ]
            _add_chain(bones, f"Leg_Rear_{side}", rl_pts, "Pelvis", f"leg_r_{side}")

        bones.append(BoneDef("Cap_Stack_01", (cx, cy, zp(0.62)), (cx, cy, zp(0.75)), "Spine_02", "cap"))
        bones.append(BoneDef("Cap_Stack_02", (cx, cy, zp(0.75)), (cx, cy, zp(0.87)), "Cap_Stack_01", "cap"))
        bones.append(BoneDef("Cap_Stack_03", (cx, cy, zp(0.87)), (cx, cy, zp(0.98)), "Cap_Stack_02", "cap"))
        bones.append(BoneDef("Cap_Shelf_L_01", (cx - 0.10 * wx, cy - 0.04 * wy, zp(0.72)), (cx - 0.36 * wx, cy - 0.04 * wy, zp(0.74)), "Cap_Stack_01", "cap"))
        bones.append(BoneDef("Cap_Shelf_L_02", (cx - 0.08 * wx, cy + 0.06 * wy, zp(0.84)), (cx - 0.32 * wx, cy + 0.08 * wy, zp(0.88)), "Cap_Stack_02", "cap"))
        bones.append(BoneDef("Cap_Shelf_R_01", (cx + 0.10 * wx, cy - 0.04 * wy, zp(0.72)), (cx + 0.36 * wx, cy - 0.04 * wy, zp(0.74)), "Cap_Stack_01", "cap"))
        bones.append(BoneDef("Cap_Shelf_R_02", (cx + 0.08 * wx, cy + 0.06 * wy, zp(0.84)), (cx + 0.32 * wx, cy + 0.08 * wy, zp(0.88)), "Cap_Stack_02", "cap"))
        bones.append(BoneDef("Cap_Shelf_Back", (cx, cy + 0.14 * wy, zp(0.76)), (cx, cy + 0.38 * wy, zp(0.80)), "Cap_Stack_01", "cap"))

        t_pts = _polyline_from_endpoints((cx, cy + 0.24 * wy, zp(0.44)), (cx, cy + 0.44 * wy, zp(0.30)), 2)
        _add_chain(bones, "Tail", t_pts, "Pelvis", "tail")
        return bones, meta

    if archetype == "SentinelMech":
        # 28 bones: core/thrusters/head(11) + cannon arms(8) + fins/pods/skirt/antenna(9).
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy, zp(0.30)), (cx, cy, zp(0.44)), "Root", "core"))
        bones.append(BoneDef("Thruster_Main", (cx, cy, zp(0.28)), (cx, cy, zp(0.06)), "Pelvis", "thruster"))
        bones.append(BoneDef("Thruster_L", (cx - 0.16 * wx, cy + 0.08 * wy, zp(0.32)), (cx - 0.22 * wx, cy + 0.14 * wy, zp(0.14)), "Pelvis", "thruster"))
        bones.append(BoneDef("Thruster_R", (cx + 0.16 * wx, cy + 0.08 * wy, zp(0.32)), (cx + 0.22 * wx, cy + 0.14 * wy, zp(0.14)), "Pelvis", "thruster"))
        bones.append(BoneDef("Torso_Lower", (cx, cy, zp(0.44)), (cx, cy, zp(0.58)), "Pelvis", "core"))
        bones.append(BoneDef("Torso_Upper", (cx, cy, zp(0.58)), (cx, cy, zp(0.76)), "Torso_Lower", "core"))
        bones.append(BoneDef("Core_Lens", (cx, cy - 0.12 * wy, zp(0.64)), (cx, cy - 0.26 * wy, zp(0.64)), "Torso_Upper", "core"))
        bones.append(BoneDef("Neck", (cx, cy, zp(0.76)), (cx, cy, zp(0.83)), "Torso_Upper", "head"))
        bones.append(BoneDef("Head", (cx, cy, zp(0.83)), (cx, cy - 0.06 * wy, zp(0.95)), "Neck", "head"))
        bones.append(BoneDef("Visor", (cx, cy - 0.10 * wy, zp(0.88)), (cx, cy - 0.24 * wy, zp(0.88)), "Head", "head"))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            a_pts = [
                (cx + sgn * 0.14 * wx, cy, zp(0.70)),
                (cx + sgn * 0.26 * wx, cy - 0.02 * wy, zp(0.62)),
                (cx + sgn * 0.36 * wx, cy - 0.12 * wy, zp(0.56)),
                (cx + sgn * 0.42 * wx, cy - 0.26 * wy, zp(0.54)),
                (cx + sgn * 0.44 * wx, cy - 0.38 * wy, zp(0.54)),
            ]
            _add_chain(bones, f"Arm_Cannon_{side}", a_pts, "Torso_Upper", f"arm_{side}")
            bones.append(BoneDef(f"Fin_Upper_{side}", (cx + sgn * 0.14 * wx, cy + 0.10 * wy, zp(0.74)), (cx + sgn * 0.36 * wx, cy + 0.28 * wy, zp(0.92)), "Torso_Upper", f"fin_{side}"))
            bones.append(BoneDef(f"Fin_Lower_{side}", (cx + sgn * 0.16 * wx, cy + 0.10 * wy, zp(0.48)), (cx + sgn * 0.34 * wx, cy + 0.26 * wy, zp(0.32)), "Torso_Lower", f"fin_{side}"))
            bones.append(BoneDef(f"Shoulder_Pod_{side}", (cx + sgn * 0.18 * wx, cy + 0.04 * wy, zp(0.78)), (cx + sgn * 0.32 * wx, cy + 0.02 * wy, zp(0.86)), "Torso_Upper", f"arm_{side}"))

        bones.append(BoneDef("Skirt_Front", (cx, cy - 0.12 * wy, zp(0.42)), (cx, cy - 0.20 * wy, zp(0.24)), "Pelvis", "thruster"))
        bones.append(BoneDef("Skirt_Back", (cx, cy + 0.12 * wy, zp(0.42)), (cx, cy + 0.20 * wy, zp(0.24)), "Pelvis", "thruster"))
        bones.append(BoneDef("Antenna_Top", (cx, cy + 0.04 * wy, zp(0.92)), (cx, cy + 0.08 * wy, zp(1.01)), "Head", "head"))
        return bones, meta

    if archetype == "BipedBruteTail":
        # 32 bones: core/pauldrons(10) + heavy arms(8) + legs(8) + 6-bone tail(6).
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy, zp(0.40)), (cx, cy, zp(0.49)), "Root", "core"))
        bones.append(BoneDef("Spine_01", (cx, cy, zp(0.49)), (cx, cy, zp(0.60)), "Pelvis", "core"))
        bones.append(BoneDef("Spine_02", (cx, cy, zp(0.60)), (cx, cy, zp(0.71)), "Spine_01", "core"))
        bones.append(BoneDef("Chest", (cx, cy, zp(0.71)), (cx, cy, zp(0.81)), "Spine_02", "core"))
        bones.append(BoneDef("Neck", (cx, cy - 0.02 * wy, zp(0.81)), (cx, cy - 0.05 * wy, zp(0.86)), "Chest", "head"))
        bones.append(BoneDef("Head", (cx, cy - 0.05 * wy, zp(0.86)), (cx, cy - 0.14 * wy, zp(0.95)), "Neck", "head"))
        bones.append(BoneDef("Jaw", (cx, cy - 0.08 * wy, zp(0.85)), (cx, cy - 0.18 * wy, zp(0.80)), "Head", "head"))
        for side, sgn in (("L", -1.0), ("R", 1.0)):
            bones.append(BoneDef(f"Pauldron_{side}", (cx + sgn * 0.16 * wx, cy, zp(0.78)), (cx + sgn * 0.30 * wx, cy + 0.02 * wy, zp(0.86)), "Chest", "core"))
            a_pts = [
                (cx + sgn * 0.16 * wx, cy, zp(0.75)),
                (cx + sgn * 0.30 * wx, cy - 0.02 * wy, zp(0.62)),
                (cx + sgn * 0.38 * wx, cy - 0.08 * wy, zp(0.44)),
                (cx + sgn * 0.43 * wx, cy - 0.14 * wy, zp(0.28)),
                (cx + sgn * 0.46 * wx, cy - 0.18 * wy, zp(0.18)),
            ]
            _add_chain(bones, f"Arm_{side}", a_pts, "Chest", f"arm_{side}")
            l_pts = [
                (cx + sgn * 0.14 * wx, cy, zp(0.40)),
                (cx + sgn * 0.16 * wx, cy - 0.02 * wy, zp(0.24)),
                (cx + sgn * 0.16 * wx, cy + 0.02 * wy, zp(0.09)),
                (cx + sgn * 0.16 * wx, cy - 0.06 * wy, zp(0.03)),
                (cx + sgn * 0.16 * wx, cy - 0.14 * wy, z0 + 0.01 * h),
            ]
            _add_chain(bones, f"Leg_{side}", l_pts, "Pelvis", f"leg_{side}")
        t_pts = _polyline_from_endpoints((cx, cy + 0.10 * wy, zp(0.36)), (cx, cy + 0.48 * wy, zp(0.10)), 6, arc_offset=(0.0, 0.0, 0.06 * h))
        _add_chain(bones, "Tail", t_pts, "Pelvis", "tail")
        return bones, meta

    if archetype == "SerpentineSoldier":
        # 29 bones: core/head/hood(10) + arms(8) + 8-bone serpentine tail(8) + pauldrons/weapon(3).
        bones.append(BoneDef("Root", (cx, cy, z0), (cx, cy, zp(0.08)), None, "root", deform_skin=False))
        bones.append(BoneDef("Pelvis", (cx, cy, zp(0.42)), (cx, cy, zp(0.52)), "Root", "core"))
        bones.append(BoneDef("Abdomen", (cx, cy, zp(0.52)), (cx, cy, zp(0.64)), "Pelvis", "core"))
        bones.append(BoneDef("Chest", (cx, cy, zp(0.64)), (cx, cy, zp(0.76)), "Abdomen", "core"))
        bones.append(BoneDef("Neck", (cx, cy - 0.02 * wy, zp(0.76)), (cx, cy - 0.05 * wy, zp(0.84)), "Chest", "head"))
        bones.append(BoneDef("Head", (cx, cy - 0.05 * wy, zp(0.84)), (cx, cy - 0.14 * wy, zp(0.95)), "Neck", "head"))
        bones.append(BoneDef("Hood_L", (cx - 0.08 * wx, cy - 0.02 * wy, zp(0.86)), (cx - 0.24 * wx, cy + 0.04 * wy, zp(0.82)), "Neck", "head"))
        bones.append(BoneDef("Hood_R", (cx + 0.08 * wx, cy - 0.02 * wy, zp(0.86)), (cx + 0.24 * wx, cy + 0.04 * wy, zp(0.82)), "Neck", "head"))
        bones.append(BoneDef("Jaw", (cx, cy - 0.08 * wy, zp(0.84)), (cx, cy - 0.18 * wy, zp(0.79)), "Head", "head"))
        bones.append(BoneDef("Crest", (cx, cy - 0.06 * wy, zp(0.93)), (cx, cy + 0.06 * wy, zp(1.00)), "Head", "head"))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            bones.append(BoneDef(f"Pauldron_{side}", (cx + sgn * 0.12 * wx, cy, zp(0.74)), (cx + sgn * 0.24 * wx, cy, zp(0.79)), "Chest", "core"))
            a_pts = [
                (cx + sgn * 0.12 * wx, cy, zp(0.72)),
                (cx + sgn * 0.24 * wx, cy - 0.04 * wy, zp(0.64)),
                (cx + sgn * 0.34 * wx, cy - 0.12 * wy, zp(0.56)),
                (cx + sgn * 0.40 * wx, cy - 0.20 * wy, zp(0.50)),
                (cx + sgn * 0.44 * wx, cy - 0.28 * wy, zp(0.46)),
            ]
            _add_chain(bones, f"Arm_{side}", a_pts, "Chest", f"arm_{side}")

        bones.append(BoneDef("Weapon_Anchor_R", (cx + 0.44 * wx, cy - 0.28 * wy, zp(0.46)), (cx + 0.48 * wx, cy - 0.42 * wy, zp(0.58)), "Arm_R_04", "arm_R"))

        tail_pts = []
        for i in range(9):
            u = i / 8.0
            sx = math.sin(u * math.pi * 1.4) * 0.10 * wx
            sy = cy + (0.04 + 0.42 * (u ** 1.05)) * wy
            sz_p = zp(0.42 * (1.0 - u) ** 1.15 + 0.02 * (1.0 - u))
            tail_pts.append((cx + sx, sy, max(z0 + 0.01 * h, sz_p)))
        _add_chain(bones, "Tail", tail_pts, "Pelvis", "tail")
        return bones, meta

    raise ValueError(f"Unsupported archetype '{archetype}'. Expected one of: {', '.join(SUPPORTED_ARCHETYPES)}")


# ---------------------------------------------------------------------------
# Armature Construction & Zone-Aware Skinning (max 4 weights + 3-pass smooth)
# ---------------------------------------------------------------------------


def build_armature_object(model_id: str, bone_defs: Sequence[BoneDef]):
    import bpy
    from mathutils import Vector

    arm_data = bpy.data.armatures.new(name=f"Armature_{model_id}")
    arm_obj = bpy.data.objects.new(name=f"Armature_{model_id}", object_data=arm_data)
    bpy.context.collection.objects.link(arm_obj)

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb_map = {}
    for bd in bone_defs:
        eb = arm_data.edit_bones.new(bd.name)
        head = Vector(bd.head)
        tail = Vector(bd.tail)
        if (tail - head).length < 1e-4:
            tail = head + Vector((0.0, 0.0, 0.02))
        eb.head = head
        eb.tail = tail
        # Keep every bone deform=True so FBX export with use_armature_deform_only=True preserves full hierarchy.
        eb.use_deform = True
        eb.use_connect = False
        if bd.parent is not None and bd.parent in eb_map:
            eb.parent = eb_map[bd.parent]
        eb_map[bd.name] = eb

    bpy.ops.object.mode_set(mode="OBJECT")
    arm_data.display_type = "WIRE"
    arm_obj.show_in_front = True
    return arm_obj


def _point_to_segments_dist(pts, seg_a, seg_b):
    """Vectorized Euclidean distance from N points to M line segments -> (N, M)."""
    import numpy as np

    ab = seg_b - seg_a  # (M, 3)
    ab2 = np.maximum((ab * ab).sum(axis=1), 1e-10)  # (M,)
    # Chunk vertices to keep peak RAM tiny even on 50k+ verts x 131 bones.
    n = pts.shape[0]
    m = seg_a.shape[0]
    out = np.empty((n, m), dtype=np.float32)
    chunk = 2048
    for i0 in range(0, n, chunk):
        i1 = min(n, i0 + chunk)
        p = pts[i0:i1, None, :]  # (C, 1, 3)
        ap = p - seg_a[None, :, :]  # (C, M, 3)
        t = np.clip((ap * ab[None, :, :]).sum(axis=2) / ab2[None, :], 0.0, 1.0)
        proj = seg_a[None, :, :] + t[:, :, None] * ab[None, :, :]
        diff = p - proj
        out[i0:i1] = np.sqrt((diff * diff).sum(axis=2))
    return out


def _compute_zone_multipliers(archetype: str, coords, bone_defs: Sequence[BoneDef], meta: Dict[str, object]):
    """
    Returns an (N, B) multiplier matrix applied to point-to-bone distances before Gaussian weighting,
    so limbs/wings/tentacles/tails stay cleanly isolated with gentle parent-seam blending.
    """
    import numpy as np

    n = coords.shape[0]
    b = len(bone_defs)
    mult = np.ones((n, b), dtype=np.float32)

    cx, cy = meta["center_xy"]
    z0 = float(meta["min_z"])
    h = max(float(meta["height"]), 1e-4)
    wx = max(float(meta["width_x"]), 1e-4)
    wy = max(float(meta["depth_y"]), 1e-4)

    x = coords[:, 0] - cx
    y = coords[:, 1] - cy
    zn = (coords[:, 2] - z0) / h
    xn = x / (0.5 * wx)
    yn = y / (0.5 * wy)
    abs_x = np.abs(xn)
    zones = [bd.zone for bd in bone_defs]

    if archetype == "TentacleBrain":
        angles = meta["tentacle_angles"]
        n_t = len(angles)
        v_ang = np.arctan2(y, x)
        v_r = np.hypot(x, y) / max(float(meta["max_r"]), 1e-4)
        is_crown = zn >= 0.60
        is_tent = (zn <= 0.56) & (v_r >= 0.14)
        for j, zn_name in enumerate(zones):
            if zn_name.startswith("tent_"):
                idx = int(zn_name.split("_")[1]) - 1
                th = angles[idx]
                adiff = np.abs((v_ang - th + math.pi) % (2.0 * math.pi) - math.pi)
                # Tight cone around each tentacle sector, mild allowance for immediate neighbors
                mult[:, j] = np.where(is_tent, 1.0 + np.clip((adiff - 0.18) * 6.0, 0.0, 5.5), 4.8)
            elif zn_name.startswith("brain") or zn_name in ("crown", "eye"):
                mult[:, j] = np.where(is_crown, 0.95, 3.2)
            elif zn_name == "mantle":
                mult[:, j] = np.where((zn >= 0.36) & (zn <= 0.64), 1.05, 2.5)
            elif zn_name == "core":
                mult[:, j] = np.where(v_r <= 0.38, 1.05, 2.8)
        return mult

    if archetype == "InsectoidWingedQueen":
        for j, zn_name in enumerate(zones):
            if zn_name.startswith("wfore_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.05) & (zn >= 0.56) & (yn >= -0.25)
                mult[:, j] = np.where(ok, 0.9, 4.5)
            elif zn_name.startswith("whind_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.05) & (zn >= 0.44) & (zn <= 0.72) & (yn >= 0.0)
                mult[:, j] = np.where(ok, 0.9, 4.5)
            elif zn_name.startswith("leg_"):
                parts = zn_name.split("_")
                sgn = -1.0 if parts[2] == "L" else 1.0
                y_ok = (yn < -0.15) if parts[1] == "Front" else ((yn > 0.15) if parts[1] == "Rear" else (np.abs(yn) <= 0.25))
                ok = (xn * sgn > 0.05) & (zn <= 0.56) & y_ok
                mult[:, j] = np.where(ok, 0.9, 4.0)
            elif zn_name.startswith("ant_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn >= -0.05) & (zn >= 0.78) & (yn <= -0.15)
                mult[:, j] = np.where(ok, 0.85, 4.5)
            elif zn_name == "abdomen":
                mult[:, j] = np.where((yn >= 0.10) & (zn <= 0.58), 0.9, 3.8)
            elif zn_name == "head":
                mult[:, j] = np.where((zn >= 0.70) & (yn <= 0.08), 0.95, 3.4)
        return mult

    if archetype == "AvianWinged":
        for j, zn_name in enumerate(zones):
            if zn_name.startswith("wing_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.10) & (zn >= 0.48)
                mult[:, j] = np.where(ok, 0.88, 4.8)
            elif zn_name.startswith("leg_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > -0.04) & (zn <= 0.48) & (abs_x <= 0.55)
                mult[:, j] = np.where(ok, 0.9, 4.2)
            elif zn_name == "tail":
                mult[:, j] = np.where((yn >= 0.14) & (zn <= 0.50), 0.9, 4.0)
            elif zn_name == "head":
                mult[:, j] = np.where(zn >= 0.74, 0.92, 3.6)
        return mult

    if archetype == "BipedFourArm":
        for j, zn_name in enumerate(zones):
            if zn_name.startswith("arm_u_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.12) & (zn >= 0.58)
                mult[:, j] = np.where(ok, 0.88, 4.2)
            elif zn_name.startswith("arm_l_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.12) & (zn >= 0.34) & (zn <= 0.66)
                mult[:, j] = np.where(ok, 0.88, 4.2)
            elif zn_name.startswith("leg_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn >= -0.04) & (zn <= 0.48) & (abs_x <= 0.65)
                mult[:, j] = np.where(ok, 0.90, 4.2)
            elif zn_name == "back" or zn_name == "prop":
                mult[:, j] = np.where(yn >= 0.12, 0.95, 3.2)
            elif zn_name == "head":
                mult[:, j] = np.where(zn >= 0.78, 0.92, 3.4)
        return mult

    if archetype == "QuadrupedFungalBrute":
        for j, zn_name in enumerate(zones):
            if zn_name == "cap":
                mult[:, j] = np.where(zn >= 0.62, 0.88, 4.2)
            elif zn_name.startswith("leg_f_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.05) & (yn <= 0.05) & (zn <= 0.56)
                mult[:, j] = np.where(ok, 0.90, 4.2)
            elif zn_name.startswith("leg_r_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.05) & (yn > -0.05) & (zn <= 0.52)
                mult[:, j] = np.where(ok, 0.90, 4.2)
            elif zn_name == "tail":
                mult[:, j] = np.where((yn >= 0.25) & (zn <= 0.52), 0.9, 4.0)
        return mult

    if archetype == "SentinelMech":
        for j, zn_name in enumerate(zones):
            if zn_name.startswith("arm_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.14) & (zn >= 0.42) & (zn <= 0.86)
                mult[:, j] = np.where(ok, 0.88, 4.2)
            elif zn_name.startswith("fin_"):
                sgn = -1.0 if zn_name.endswith("_L") else 1.0
                ok = (xn * sgn > 0.10) & (yn >= 0.05)
                mult[:, j] = np.where(ok, 0.88, 4.0)
            elif zn_name == "thruster":
                mult[:, j] = np.where(zn <= 0.44, 0.90, 3.6)
            elif zn_name == "head":
                mult[:, j] = np.where(zn >= 0.78, 0.90, 3.6)
        return mult

    # BipedToadKing, BloatedBipedTail, BipedBruteTail, SerpentineSoldier
    for j, zn_name in enumerate(zones):
        if zn_name.startswith("arm_"):
            sgn = -1.0 if zn_name.endswith("_L") else 1.0
            ok = (xn * sgn > 0.12) & (zn >= 0.28)
            mult[:, j] = np.where(ok, 0.88, 4.2)
        elif zn_name.startswith("leg_"):
            sgn = -1.0 if zn_name.endswith("_L") else 1.0
            ok = (xn * sgn >= -0.05) & (zn <= 0.44) & (yn <= 0.35)
            mult[:, j] = np.where(ok, 0.90, 4.2)
        elif zn_name == "tail":
            if archetype == "SerpentineSoldier":
                ok = (zn <= 0.46) | (yn >= 0.15)
            else:
                ok = (yn >= 0.18) & (zn <= 0.46)
            mult[:, j] = np.where(ok, 0.88, 4.4)
        elif zn_name == "vocal":
            mult[:, j] = np.where((yn <= -0.15) & (zn >= 0.56) & (zn <= 0.82), 0.85, 3.6)
        elif zn_name == "belly":
            mult[:, j] = np.where((yn <= -0.05) & (zn >= 0.28) & (zn <= 0.68), 0.88, 3.4)
        elif zn_name == "head":
            mult[:, j] = np.where(zn >= 0.76, 0.92, 3.4)
    return mult


def skin_mesh_zone_aware(
    mesh_obj,
    arm_obj,
    bone_defs: Sequence[BoneDef],
    meta: Dict[str, object],
    smooth_passes: int = 3,
    max_influences: int = 4,
) -> Dict[str, object]:
    import numpy as np

    me = mesh_obj.data
    n_verts = len(me.vertices)
    coords = np.empty(n_verts * 3, dtype=np.float32)
    me.vertices.foreach_get("co", coords)
    coords = coords.reshape((n_verts, 3))

    skin_indices = [i for i, bd in enumerate(bone_defs) if bd.deform_skin]
    skin_defs = [bone_defs[i] for i in skin_indices]
    n_skin = len(skin_defs)

    seg_a = np.array([bd.head for bd in skin_defs], dtype=np.float32)
    seg_b = np.array([bd.tail for bd in skin_defs], dtype=np.float32)
    raw_dist = _point_to_segments_dist(coords, seg_a, seg_b)
    zone_mult = _compute_zone_multipliers(str(meta["archetype"]), coords, skin_defs, meta)
    eff_dist = raw_dist * zone_mult

    # Initial soft weights across top 6 closest effective bones (sigma adaptive to creature height).
    sigma = max(float(meta["height"]) * 0.085, 1e-3)
    k_init = min(6, n_skin)
    part_idx = np.argpartition(eff_dist, kth=k_init - 1, axis=1)[:, :k_init]
    weights = np.zeros((n_verts, n_skin), dtype=np.float32)
    row_arange = np.arange(n_verts)[:, None]
    d_sel = eff_dist[row_arange, part_idx]
    d_min = d_sel.min(axis=1, keepdims=True)
    w_sel = np.exp(-0.5 * ((d_sel - d_min) / sigma) ** 2).astype(np.float32)
    w_sel /= np.maximum(w_sel.sum(axis=1, keepdims=True), 1e-8)
    weights[row_arange, part_idx] = w_sel

    # Build undirected edge neighbor arrays for fast 3-pass Laplacian smoothing.
    n_edges = len(me.edges)
    if n_edges > 0 and smooth_passes > 0:
        edge_v = np.empty(n_edges * 2, dtype=np.int32)
        me.edges.foreach_get("vertices", edge_v)
        edge_v = edge_v.reshape((n_edges, 2))
        ea = edge_v[:, 0]
        eb = edge_v[:, 1]
        deg = np.zeros(n_verts, dtype=np.float32)
        np.add.at(deg, ea, 1.0)
        np.add.at(deg, eb, 1.0)
        deg = np.maximum(deg, 1.0)[:, None]
        alpha = 0.35
        for _ in range(smooth_passes):
            neigh = np.zeros_like(weights)
            np.add.at(neigh, ea, weights[eb])
            np.add.at(neigh, eb, weights[ea])
            weights = (1.0 - alpha) * weights + alpha * (neigh / deg)

    # Enforce strict max 4 influences per vertex, prune tiny weights, and renormalize to 1.0.
    k_final = min(max_influences, n_skin)
    top_idx = np.argpartition(weights, kth=n_skin - k_final, axis=1)[:, -k_final:]
    top_w = weights[row_arange, top_idx]
    # Sort descending so vertex group assignment order is deterministic.
    order = np.argsort(-top_w, axis=1)
    top_idx = np.take_along_axis(top_idx, order, axis=1)
    top_w = np.take_along_axis(top_w, order, axis=1)
    top_w = np.where(top_w >= 1e-4, top_w, 0.0).astype(np.float32)
    sums = top_w.sum(axis=1)

    # Zero unweighted vertices guarantee: repair any zero-sum vertex using absolute nearest bone.
    zero_mask = sums < 1e-6
    repaired_unweighted = int(zero_mask.sum())
    if repaired_unweighted > 0:
        nearest = np.argmin(raw_dist[zero_mask], axis=1)
        top_idx[zero_mask, :] = 0
        top_w[zero_mask, :] = 0.0
        top_idx[zero_mask, 0] = nearest
        top_w[zero_mask, 0] = 1.0
        sums = top_w.sum(axis=1)

    top_w /= np.maximum(sums[:, None], 1e-8)

    mesh_obj.vertex_groups.clear()
    vg_list = [mesh_obj.vertex_groups.new(name=bd.name) for bd in skin_defs]
    for vi in range(n_verts):
        for slot in range(k_final):
            w = float(top_w[vi, slot])
            if w > 0.0:
                vg_list[int(top_idx[vi, slot])].add([vi], w, "REPLACE")

    arm_mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True
    mesh_obj.parent = arm_obj

    max_err = float(np.abs(top_w.sum(axis=1) - 1.0).max()) if n_verts > 0 else 0.0
    max_inf = int((top_w > 0.0).sum(axis=1).max()) if n_verts > 0 else 0
    return {
        "total_verts": n_verts,
        "skin_bones": n_skin,
        "total_bones": len(bone_defs),
        "smooth_passes": smooth_passes,
        "max_influences": max_inf,
        "unweighted_repaired": repaired_unweighted,
        "unweighted_final": 0,
        "max_weight_sum_err": round(max_err, 6),
    }


# ---------------------------------------------------------------------------
# Archetype-Specific Procedural Animations (8 DriveBosses / 7 Fase2 NLA Clips)
# ---------------------------------------------------------------------------


def _canonical_clip(clip_name: str) -> str:
    c = clip_name.strip().lower()
    if c == "skill2":
        return "castmagic"
    if c == "hit":
        return "defend"
    return c


def _eval_pose(
    archetype: str,
    clip_name: str,
    frame: int,
    f0: int,
    f1: int,
    bone_names: Sequence[str],
    height: float,
) -> Dict[str, Tuple[Tuple[float, float, float], Tuple[float, float, float], Tuple[float, float, float]]]:
    """
    Returns dict[bone_name] = (world_rot_deg_xyz, local_root_loc_xyz, scale_xyz).
    Periodic loops compute purely from phase = 2*pi*(frame - f0)/(f1 - f0) so seam delta == 0.
    """
    span = max(1, f1 - f0)
    u = float(frame - f0) / float(span)
    ph = 2.0 * math.pi * u
    s1 = math.sin(ph)
    c1 = math.cos(ph)
    s2 = math.sin(2.0 * ph)
    c2 = math.cos(2.0 * ph)
    bell = math.sin(math.pi * max(0.0, min(1.0, u)))
    sharp = bell ** 2
    ease = 0.5 - 0.5 * math.cos(math.pi * max(0.0, min(1.0, u)))
    key = _canonical_clip(clip_name)
    is_skill2 = clip_name.strip().lower() == "skill2"
    is_hit = clip_name.strip().lower() == "hit"

    out: Dict[str, Tuple[Tuple[float, float, float], Tuple[float, float, float], Tuple[float, float, float]]] = {}

    def set_b(name: str, rot=(0.0, 0.0, 0.0), loc=(0.0, 0.0, 0.0), scl=(1.0, 1.0, 1.0)):
        out[name] = (rot, loc, scl)

    # Global base Root motion
    root_loc = (0.0, 0.0, 0.0)
    root_rot = (0.0, 0.0, 0.0)
    root_scl = (1.0, 1.0, 1.0)
    if key == "spawn":
        root_loc = (0.0, 0.0, -0.18 * height * (1.0 - ease))
        sc = 0.85 + 0.15 * ease + 0.05 * math.sin(u * math.pi)
        root_scl = (sc, sc, sc)
    elif key == "idle":
        root_loc = (0.0, 0.0, 0.025 * height * s1)
    elif key == "walk":
        root_loc = (0.0, 0.0, 0.045 * height * abs(s1) - 0.015 * height)
    elif key == "death":
        root_loc = (0.0, 0.0, -0.22 * height * ease)
        root_rot = (72.0 * ease, 0.0, 0.0)
    elif is_hit:
        root_loc = (0.0, 0.08 * height * bell, -0.02 * height * bell)
        root_rot = (-12.0 * bell, 0.0, 4.0 * math.sin(u * 2.0 * math.pi))

    set_b("Root", rot=root_rot, loc=root_loc, scl=root_scl)

    # --- TentacleBrain (18-tentacle traveling sinusoidal wave + brain/crown pulse) ---
    if archetype == "TentacleBrain":
        hover = 0.04 * height * s1 if key in ("idle", "walk") else 0.0
        set_b("Core", rot=(4.0 * s1 if key == "walk" else 0.0, 0.0, 0.0), loc=(0.0, 0.0, hover))
        if key == "idle":
            ps = 1.0 + 0.045 * s1
            set_b("Brain_Center", rot=(3.0 * c1, 0.0, 4.0 * s1), scl=(ps, ps, 1.0 + 0.03 * s2))
            set_b("Brain_Upper", rot=(-2.5 * s1, 0.0, -3.0 * c1), scl=(1.0 + 0.03 * c1, 1.0 + 0.03 * c1, 1.0))
            set_b("Eye_Center", rot=(4.0 * s1, 0.0, 8.0 * c1), scl=(1.0 + 0.08 * s2, 1.0, 1.0 + 0.08 * s2))
        elif key == "walk":
            set_b("Brain_Center", rot=(10.0 + 4.0 * s2, 0.0, 6.0 * s1))
        elif key == "attack":
            set_b("Brain_Center", rot=(18.0 * bell, 0.0, 0.0))
            set_b("Eye_Center", rot=(12.0 * bell, 0.0, 0.0), scl=(1.2 * bell + (1.0 - bell), 1.0, 1.2 * bell + (1.0 - bell)))
        elif key == "defend":
            set_b("Brain_Center", rot=(-10.0 * bell, 0.0, 0.0), scl=(0.94, 0.94, 0.94) if bell > 0.2 else (1.0, 1.0, 1.0))
        elif key == "castmagic":
            set_b("Brain_Center", rot=(-8.0 * bell, 0.0, 18.0 * bell), scl=(1.0 + 0.12 * bell, 1.0 + 0.12 * bell, 1.0 + 0.10 * bell))
        elif key == "skill":
            set_b("Brain_Center", rot=(12.0 * s1, 0.0, 40.0 * bell), scl=(1.0 + 0.14 * sharp, 1.0 + 0.14 * sharp, 1.0 + 0.08 * sharp))
        elif key == "death":
            set_b("Brain_Center", rot=(24.0 * ease, 0.0, 12.0 * ease), scl=(1.0 - 0.12 * ease, 1.0 - 0.12 * ease, 1.0 - 0.18 * ease))

        for bname in bone_names:
            if bname.startswith("Crown_"):
                cidx = sum(ord(ch) for ch in bname) % 7
                amp = 6.0 if key == "idle" else (16.0 if key in ("castmagic", "skill") else 9.0)
                wave = math.sin(ph + cidx * 0.9) if key in ("idle", "walk") else bell * math.sin(u * 2.0 * math.pi + cidx)
                set_b(bname, rot=(amp * wave, amp * 0.5 * math.cos(ph + cidx), 0.0))
            elif bname.startswith("Tentacle_"):
                parts = bname.split("_")
                ti = int(parts[1]) - 1
                ji = int(parts[2]) - 1
                t_phase = (2.0 * math.pi * ti) / 18.0
                prog = (ji + 1) / 6.0
                if key == "idle":
                    w1 = math.sin(ph - ji * 0.55 + t_phase)
                    w2 = math.cos(ph - ji * 0.45 + t_phase * 2.0)
                    set_b(bname, rot=(9.0 * prog * w1, 6.0 * prog * w2, 4.0 * prog * w1))
                elif key == "walk":
                    w1 = math.sin(ph * 2.0 - ji * 0.65 + t_phase)
                    set_b(bname, rot=(14.0 * prog * w1, 8.0 * prog * math.cos(ph + t_phase), 0.0))
                elif key == "attack":
                    lash = bell * (1.0 if ti < 9 else -0.65)
                    set_b(bname, rot=(22.0 * prog * lash * math.sin(u * math.pi * 2.0 - ji * 0.4), 10.0 * prog * lash, 0.0))
                elif key == "defend":
                    set_b(bname, rot=(-16.0 * prog * bell, 0.0, 6.0 * prog * bell * (1.0 if ti % 2 == 0 else -1.0)))
                elif key == "castmagic":
                    flare = math.sin(u * math.pi * 2.0 - ji * 0.5 + t_phase) * bell
                    set_b(bname, rot=(18.0 * prog * flare, 14.0 * prog * bell, 10.0 * prog * flare))
                elif key == "skill":
                    vortex = math.sin(u * math.pi * 4.0 - ji * 0.65 + t_phase) * bell
                    set_b(bname, rot=(24.0 * prog * vortex, 16.0 * prog * vortex, 18.0 * prog * bell))
                elif key == "death":
                    set_b(bname, rot=(16.0 * prog * ease, 0.0, 8.0 * prog * ease * (1.0 if ti % 2 == 0 else -1.0)))
                elif key == "spawn":
                    set_b(bname, rot=(-18.0 * prog * (1.0 - ease), 0.0, 0.0))
        return out

    # --- InsectoidWingedQueen (4-wing flapping, hover bob, 6-leg gait, antenna, abdomen) ---
    if archetype == "InsectoidWingedQueen":
        hover = 0.05 * height * s2 if key in ("idle", "walk") else 0.0
        set_b("Pelvis", rot=(6.0 * s1 if key == "idle" else 10.0 if key == "walk" else 0.0, 0.0, 0.0), loc=(0.0, 0.0, hover))
        if key == "attack":
            set_b("Thorax_Upper", rot=(22.0 * sharp, 0.0, 0.0))
            set_b("Mandible_L", rot=(0.0, 0.0, 26.0 * sharp))
            set_b("Mandible_R", rot=(0.0, 0.0, -26.0 * sharp))
        elif key == "skill":
            set_b("Abdomen_01", rot=(28.0 * sharp, 0.0, 0.0))
            set_b("Stinger", rot=(35.0 * sharp, 0.0, 0.0))
        elif key == "castmagic":
            set_b("Thorax_Upper", rot=(-14.0 * bell, 0.0, 0.0))
            set_b("Abdomen_01", rot=(16.0 * bell, 0.0, 0.0))
        elif key == "death":
            set_b("Thorax_Upper", rot=(24.0 * ease, 0.0, 0.0))
            set_b("Abdomen_01", rot=(-18.0 * ease, 0.0, 0.0))

        for bname in bone_names:
            if bname.startswith("Wing_Fore_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                freq = 3.0 if key in ("idle", "walk") else 2.0
                flap = math.sin(ph * freq - ji * 0.35)
                amp = 28.0 if key != "death" else 14.0 * (1.0 - ease)
                set_b(bname, rot=(0.0, sgn * amp * flap, 0.0))
            elif bname.startswith("Wing_Hind_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                freq = 3.0 if key in ("idle", "walk") else 2.0
                flap = math.sin(ph * freq - 0.85 - ji * 0.35)
                amp = 22.0 if key != "death" else 10.0 * (1.0 - ease)
                set_b(bname, rot=(0.0, sgn * amp * flap, 0.0))
            elif bname.startswith("Antenna_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                set_b(bname, rot=(8.0 * ji * math.sin(ph + ji * 0.4), 0.0, sgn * 7.0 * s1))
            elif bname.startswith("Abdomen_"):
                set_b(bname, rot=(5.0 * s1 if key == "idle" else 8.0 * s2, 0.0, 0.0))
            elif bname.startswith("Leg_"):
                # Tripod alternating gait for 6 insect legs
                is_l = "_L_" in bname
                is_mid = "_Mid_" in bname
                tripod = 0.0 if (is_l != is_mid) else math.pi
                ji = int(bname.split("_")[-1])
                if key == "walk":
                    sw = math.sin(ph * 2.0 + tripod)
                    set_b(bname, rot=(18.0 * sw if ji == 1 else -10.0 * abs(sw), 0.0, 0.0))
                elif key == "idle":
                    set_b(bname, rot=(4.0 * math.sin(ph + tripod), 0.0, 0.0))
                elif key == "death":
                    set_b(bname, rot=(28.0 * ease if ji <= 2 else -18.0 * ease, 0.0, 0.0))
        return out

    # --- AvianWinged (eagle wing-beat, beak lunge, tail fan, talon strike) ---
    if archetype == "AvianWinged":
        bob = 0.06 * height * s1 if key in ("idle", "walk") else 0.0
        set_b("Pelvis", rot=(5.0 * c1 if key == "walk" else 2.0 * s1, 0.0, 0.0), loc=(0.0, 0.0, bob))
        if key == "attack":
            set_b("Neck_01", rot=(24.0 * sharp, 0.0, 0.0))
            set_b("Head", rot=(20.0 * sharp, 0.0, 0.0))
            set_b("Beak_Upper", rot=(-14.0 * sharp, 0.0, 0.0))
            set_b("Beak_Lower", rot=(18.0 * sharp, 0.0, 0.0))
        elif key == "skill":
            set_b("Chest", rot=(18.0 * bell, 0.0, 0.0))
            set_b("Leg_L_01", rot=(-32.0 * sharp, 0.0, 0.0))
            set_b("Leg_R_01", rot=(-32.0 * sharp, 0.0, 0.0))
        elif key == "castmagic":
            set_b("Neck_01", rot=(-18.0 * bell, 0.0, 0.0))
            set_b("Beak_Lower", rot=(20.0 * bell, 0.0, 0.0))
        elif key == "death":
            set_b("Neck_01", rot=(28.0 * ease, 0.0, 12.0 * ease))

        for bname in bone_names:
            if bname.startswith("Wing_") or bname.startswith("Feather_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                freq = 2.0 if key == "walk" else 1.0
                flap = math.sin(ph * freq - ji * 0.30)
                amp = 24.0 if key == "idle" else (34.0 if key == "walk" else (30.0 if key in ("attack", "skill", "castmagic") else 12.0 * (1.0 - ease)))
                set_b(bname, rot=(8.0 * flap if ji == 1 else 0.0, sgn * amp * flap, 0.0))
            elif bname.startswith("Tail"):
                set_b(bname, rot=(-10.0 * s1 if key in ("idle", "walk") else -18.0 * bell, 0.0, 0.0))
            elif bname.startswith("Leg_") and key == "walk":
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                set_b(bname, rot=(14.0 * math.sin(ph + (0.0 if sgn < 0 else math.pi)) if ji <= 2 else -8.0 * c1, 0.0, 0.0))
        return out

    # --- Shared core biped/quadruped/serpentine/mech procedural baseline + specializations ---
    if key == "idle":
        set_b("Pelvis", rot=(0.0, 0.0, 2.0 * s1), loc=(0.0, 0.0, 0.015 * height * s1))
        set_b("Spine" if "Spine" in bone_names else "Spine_01", rot=(2.5 * s1, 0.0, -2.0 * s1))
        set_b("Chest" if "Chest" in bone_names else "Torso_Upper", rot=(-2.0 * s1, 0.0, 0.0))
        set_b("Head", rot=(3.0 * c1, 0.0, 4.0 * s1))
    elif key == "walk":
        set_b("Pelvis", rot=(4.0 * s2, 3.0 * s1, 6.0 * s1))
        set_b("Chest" if "Chest" in bone_names else "Torso_Upper", rot=(4.0, -2.5 * s1, -6.0 * s1))
        set_b("Head", rot=(-3.0 * s2, 0.0, 3.0 * s1))
    elif key == "attack":
        set_b("Chest" if "Chest" in bone_names else "Torso_Upper", rot=(16.0 * sharp, 0.0, -24.0 * sharp if not is_skill2 else 24.0 * sharp))
        set_b("Head", rot=(-8.0 * bell, 0.0, 12.0 * sharp))
    elif key == "defend":
        set_b("Chest" if "Chest" in bone_names else "Torso_Upper", rot=(-12.0 * bell, 0.0, 0.0))
        set_b("Head", rot=(12.0 * bell, 0.0, 0.0))
    elif key == "castmagic":
        set_b("Chest" if "Chest" in bone_names else "Torso_Upper", rot=(-14.0 * bell, 0.0, 0.0))
        set_b("Head", rot=(-12.0 * bell, 0.0, 0.0))
    elif key == "skill":
        set_b("Chest" if "Chest" in bone_names else "Torso_Upper", rot=(22.0 * sharp, 0.0, 26.0 * math.sin(u * 2.0 * math.pi)))
        set_b("Head", rot=(-10.0 * bell, 0.0, 0.0))
    elif key == "death":
        set_b("Chest" if "Chest" in bone_names else "Torso_Upper", rot=(18.0 * ease, 0.0, 8.0 * ease))
        set_b("Head", rot=(24.0 * ease, 0.0, -14.0 * ease))

    if archetype == "BipedFourArm":
        for bname in bone_names:
            if bname.startswith("Arm_Upper_") or bname.startswith("Arm_Lower_"):
                is_u = "Upper" in bname
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                phase_off = 0.0 if (is_u and sgn < 0) else (math.pi * 0.5 if is_u else (math.pi if sgn < 0 else math.pi * 1.5))
                if key == "idle":
                    set_b(bname, rot=(7.0 * math.sin(ph + phase_off), sgn * 4.0 * c1, 0.0))
                elif key == "walk":
                    set_b(bname, rot=(22.0 * math.sin(ph + phase_off) if ji <= 2 else -12.0, 0.0, 0.0))
                elif key == "attack":
                    slash = math.sin(u * 2.0 * math.pi + phase_off) * bell
                    set_b(bname, rot=(42.0 * slash if ji == 2 else 18.0 * slash, sgn * 18.0 * slash, 0.0))
                elif key == "defend":
                    set_b(bname, rot=(-36.0 * bell if ji <= 2 else -22.0 * bell, -sgn * 26.0 * bell, 0.0))
                elif key in ("castmagic", "skill"):
                    set_b(bname, rot=(-48.0 * bell if ji == 2 else -16.0 * bell, sgn * 22.0 * sharp, 0.0))
                elif key == "death":
                    set_b(bname, rot=(18.0 * ease, sgn * 24.0 * ease, 0.0))
            elif bname.startswith("Leg_") and key == "walk":
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                sw = math.sin(ph + (0.0 if sgn < 0 else math.pi))
                set_b(bname, rot=(26.0 * sw if ji == 1 else (-22.0 * max(0.0, -sw) if ji == 2 else 0.0), 0.0, 0.0))
        return out

    if archetype == "BipedToadKing":
        sac_s = 1.0 + (0.20 * (0.5 + 0.5 * s1) if key == "idle" else (0.42 * bell if key in ("castmagic", "skill") else 0.12 * s2))
        set_b("VocalSac", scl=(sac_s, sac_s, sac_s))
        set_b("VocalSac_L", scl=(sac_s, sac_s, sac_s))
        set_b("VocalSac_R", scl=(sac_s, sac_s, sac_s))
        if key == "attack":
            set_b("Jaw", rot=(28.0 * sharp, 0.0, 0.0))
            set_b("Tongue_01", scl=(1.0, 1.0 + 1.4 * sharp, 1.0))
            set_b("Tongue_02", scl=(1.0, 1.0 + 1.6 * sharp, 1.0))
        elif key == "skill":
            set_b("Jaw", rot=(34.0 * bell, 0.0, 0.0))
        for bname in bone_names:
            if bname.startswith("Arm_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                if key == "walk":
                    set_b(bname, rot=(18.0 * math.sin(ph + (0.0 if sgn < 0 else math.pi)) if ji == 1 else -8.0, 0.0, 0.0))
                elif key in ("attack", "skill"):
                    set_b(bname, rot=(-40.0 * sharp if ji == 1 else 16.0 * sharp, sgn * 18.0 * bell, 0.0))
            elif bname.startswith("Leg_") and key == "walk":
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                set_b(bname, rot=(24.0 * math.sin(ph + (0.0 if sgn < 0 else math.pi)) if ji == 1 else -14.0 * abs(s1), 0.0, 0.0))
        return out

    if archetype == "BloatedBipedTail":
        pulse = 1.0 + (0.07 * s1 if key == "idle" else (0.18 * bell if key in ("castmagic", "skill") else 0.04 * s2))
        for bn in ("Belly_Main", "Belly_Lower", "Pustule_Front", "Pustule_L", "Pustule_R", "Pustule_Back"):
            if bn in bone_names:
                set_b(bn, scl=(pulse, pulse, pulse))
        for bname in bone_names:
            if bname.startswith("Tail_"):
                ji = int(bname.split("_")[-1])
                amp = 9.0 if key == "idle" else (14.0 if key == "walk" else (24.0 if key in ("attack", "skill") else 6.0))
                set_b(bname, rot=(3.0 * c1, 0.0, amp * math.sin(ph - ji * 0.55)))
            elif bname.startswith("Arm_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                if key == "walk":
                    set_b(bname, rot=(20.0 * math.sin(ph + (0.0 if sgn < 0 else math.pi)) if ji == 1 else 0.0, 0.0, 0.0))
                elif key in ("attack", "skill"):
                    set_b(bname, rot=(-44.0 * sharp if ji == 1 else 14.0 * sharp, 0.0, 0.0))
            elif bname.startswith("Leg_") and key == "walk":
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                set_b(bname, rot=(20.0 * math.sin(ph + (0.0 if sgn < 0 else math.pi)) if ji == 1 else -10.0 * c2, 0.0, 0.0))
        return out

    if archetype == "QuadrupedFungalBrute":
        for bname in bone_names:
            if bname.startswith("Cap_"):
                amp = 3.5 if key == "idle" else (12.0 if key in ("castmagic", "skill") else 6.0)
                set_b(bname, rot=(amp * s1, amp * 0.5 * c1, 0.0), scl=(1.0 + 0.06 * s1, 1.0 + 0.06 * s1, 1.0) if key in ("idle", "castmagic") else (1.0, 1.0, 1.0))
            elif bname.startswith("Leg_"):
                is_front = "_Front_" in bname
                is_l = "_L_" in bname
                diag = 0.0 if (is_front == is_l) else math.pi
                ji = int(bname.split("_")[-1])
                if key == "walk":
                    sw = math.sin(ph + diag)
                    set_b(bname, rot=(24.0 * sw if ji == 1 else (-14.0 * max(0.0, -sw) if ji == 2 else 0.0), 0.0, 0.0))
                elif key == "attack" and is_front:
                    set_b(bname, rot=(-36.0 * sharp if ji == 1 else 18.0 * sharp, 0.0, 0.0))
        return out

    if archetype == "SentinelMech":
        hover = 0.05 * height * s1 if key in ("idle", "walk") else (0.03 * height * bell if key == "castmagic" else 0.0)
        set_b("Pelvis", rot=(10.0 if key == "walk" else 0.0, 0.0, 0.0), loc=(0.0, 0.0, hover))
        t_scl = 1.0 + 0.14 * abs(s2)
        for tn in ("Thruster_Main", "Thruster_L", "Thruster_R"):
            if tn in bone_names:
                set_b(tn, scl=(1.0, 1.0, t_scl))
        for bname in bone_names:
            if bname.startswith("Arm_Cannon_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                if key == "attack":
                    recoil = math.sin(u * 2.0 * math.pi + (0.0 if sgn < 0 else math.pi))
                    set_b(bname, rot=(-16.0 * recoil if ji == 2 else 0.0, 0.0, 0.0))
                elif key == "skill":
                    set_b(bname, rot=(-22.0 * bell if ji == 2 else 0.0, 0.0, sgn * 32.0 * math.sin(u * 2.0 * math.pi)))
                elif key == "defend":
                    set_b(bname, rot=(-28.0 * bell if ji == 2 else 0.0, -sgn * 24.0 * bell, 0.0))
            elif bname.startswith("Fin_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                set_b(bname, rot=(0.0, sgn * (12.0 * s1 if key in ("idle", "walk") else 24.0 * bell), 0.0))
        return out

    if archetype == "BipedBruteTail":
        for bname in bone_names:
            if bname.startswith("Tail_"):
                ji = int(bname.split("_")[-1])
                amp = 8.0 if key == "idle" else (14.0 if key == "walk" else (24.0 if key in ("attack", "skill") else 6.0))
                set_b(bname, rot=(2.0 * c1, 0.0, amp * math.sin(ph - ji * 0.50)))
            elif bname.startswith("Arm_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                if key == "walk":
                    set_b(bname, rot=(24.0 * math.sin(ph + (0.0 if sgn < 0 else math.pi)) if ji == 1 else -10.0, 0.0, 0.0))
                elif key == "attack":
                    set_b(bname, rot=(-54.0 * sharp if ji == 1 else 20.0 * sharp, 0.0, 0.0))
                elif key == "skill":
                    set_b(bname, rot=(-62.0 * bell if ji == 1 else 22.0 * bell, sgn * 16.0 * bell, 0.0))
            elif bname.startswith("Leg_") and key == "walk":
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                sw = math.sin(ph + (0.0 if sgn < 0 else math.pi))
                set_b(bname, rot=(24.0 * sw if ji == 1 else -16.0 * max(0.0, -sw), 0.0, 0.0))
        return out

    if archetype == "SerpentineSoldier":
        for bname in bone_names:
            if bname.startswith("Tail_"):
                ji = int(bname.split("_")[-1])
                amp = 10.0 if key == "idle" else (20.0 if key == "walk" else (26.0 if key in ("attack", "skill") else 8.0))
                set_b(bname, rot=(0.0, 0.0, amp * math.sin(ph - ji * 0.65)))
            elif bname.startswith("Hood_"):
                sgn = -1.0 if "_L" in bname else 1.0
                flare = 22.0 * bell if key in ("defend", "castmagic", "skill", "attack") else 6.0 * s1
                set_b(bname, rot=(0.0, sgn * flare, 0.0))
            elif bname.startswith("Arm_"):
                sgn = -1.0 if "_L_" in bname else 1.0
                ji = int(bname.split("_")[-1])
                if key == "attack":
                    set_b(bname, rot=(-46.0 * sharp if ji == 1 else 16.0 * sharp, 0.0, sgn * 18.0 * sharp))
                elif key == "skill":
                    set_b(bname, rot=(-36.0 * bell if ji == 1 else 14.0 * bell, 0.0, sgn * 28.0 * math.sin(u * 2.0 * math.pi)))
                elif key == "idle":
                    set_b(bname, rot=(6.0 * s1, 0.0, sgn * 4.0 * c1))
        return out

    return out


def author_nla_animations(
    arm_obj,
    archetype: str,
    clip_specs: Sequence[Tuple[str, int, int, bool]],
    fps: int,
    height: float,
) -> Dict[str, float]:
    import bpy
    from mathutils import Euler, Vector

    bpy.context.scene.render.fps = int(fps)
    arm_obj.animation_data_create()
    while arm_obj.animation_data.nla_tracks:
        arm_obj.animation_data.nla_tracks.remove(arm_obj.animation_data.nla_tracks[0])

    bone_names = [b.name for b in arm_obj.data.bones]
    rest_mats = {b.name: b.matrix_local.to_3x3().copy() for b in arm_obj.data.bones}
    rest_inv = {k: m.inverted() for k, m in rest_mats.items()}

    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"

    seam_deltas: Dict[str, float] = {}
    for clip_name, f0, f1, is_loop in clip_specs:
        act = bpy.data.actions.new(name=clip_name)
        arm_obj.animation_data.action = act

        step = 2 if (f1 - f0) > 40 else 1
        frames = list(range(f0, f1 + 1, step))
        if frames[-1] != f1:
            frames.append(f1)

        first_cache = {}
        for f in frames:
            pose_map = _eval_pose(archetype, clip_name, f, f0, f1, bone_names, height)
            for bname in bone_names:
                pb = arm_obj.pose.bones[bname]
                if is_loop and f == f1 and bname in first_cache:
                    loc_v, quat_v, scl_v = first_cache[bname]
                else:
                    rot_deg, loc_xyz, scl_xyz = pose_map.get(bname, ((0.0, 0.0, 0.0), (0.0, 0.0, 0.0), (1.0, 1.0, 1.0)))
                    rw = Euler((math.radians(rot_deg[0]), math.radians(rot_deg[1]), math.radians(rot_deg[2])), "XYZ").to_matrix()
                    rl = rest_inv[bname] @ rw @ rest_mats[bname]
                    quat_v = rl.to_quaternion().normalized()
                    loc_v = Vector(loc_xyz)
                    scl_v = Vector((max(0.05, scl_xyz[0]), max(0.05, scl_xyz[1]), max(0.05, scl_xyz[2])))
                    if f == f0:
                        first_cache[bname] = (loc_v.copy(), quat_v.copy(), scl_v.copy())

                pb.location = loc_v
                pb.rotation_quaternion = quat_v
                pb.scale = scl_v
                pb.keyframe_insert(data_path="location", frame=f)
                pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
                pb.keyframe_insert(data_path="scale", frame=f)

        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "LINEAR"

        if is_loop:
            max_d = 0.0
            for fc in act.fcurves:
                max_d = max(max_d, abs(float(fc.evaluate(f1)) - float(fc.evaluate(f0))))
            seam_deltas[clip_name] = round(max_d, 6)

        track = arm_obj.animation_data.nla_tracks.new()
        track.name = clip_name
        strip = track.strips.new(clip_name, f0, act)
        strip.name = clip_name
        strip.action_frame_start = f0
        strip.action_frame_end = f1
        strip.frame_start = f0
        strip.frame_end = f1
        track.mute = False
        arm_obj.animation_data.action = None

    return seam_deltas


# ---------------------------------------------------------------------------
# Lightweight 2-Angle QA Render (Front + Back 3/4, <= 8 samples)
# ---------------------------------------------------------------------------


def render_two_angle_qa(mesh_obj, arm_obj, qa_dir: str, model_id: str, qa_samples: int = 8) -> Optional[str]:
    import bpy
    from mathutils import Vector
    from PIL import Image

    os.makedirs(qa_dir, exist_ok=True)
    scene = bpy.context.scene
    scene.frame_set(0)

    corners = [mesh_obj.matrix_world @ Vector(c) for c in mesh_obj.bound_box]
    mn = Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners)))
    mx = Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners)))
    center = (mn + mx) * 0.5
    radius = max((mx - mn).length * 0.5, 0.25)

    cam_data = bpy.data.cameras.new("QA_Cam")
    cam_data.lens = 42.0
    cam_obj = bpy.data.objects.new("QA_Cam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    light_data = bpy.data.lights.new("QA_Sun", type="SUN")
    light_data.energy = 3.0
    light_obj = bpy.data.objects.new("QA_Sun", light_data)
    light_obj.rotation_euler = (math.radians(52.0), 0.0, math.radians(-30.0))
    bpy.context.collection.objects.link(light_obj)

    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "Standard"

    samples = max(1, min(8, int(qa_samples)))
    prev_front = os.path.join(qa_dir, f"_{model_id}_front_tmp.png")
    prev_back = os.path.join(qa_dir, f"_{model_id}_back34_tmp.png")

    def _aim_cam(eye: Vector):
        cam_obj.location = eye
        direction = center - eye
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    dist = radius * 3.1
    views = [
        (center + Vector((0.0, -dist, radius * 0.25)), prev_front),
        (center + Vector((dist * 0.72, dist * 0.72, radius * 0.45)), prev_back),
    ]

    # Hide armature helper lines during QA render so silhouette & textures are crisp.
    prev_hide = arm_obj.hide_render
    arm_obj.hide_render = True

    rendered_ok = False
    for engine in ("BLENDER_WORKBENCH", "BLENDER_EEVEE"):
        try:
            scene.render.engine = engine
            if engine == "BLENDER_WORKBENCH":
                scene.display.shading.light = "STUDIO"
                scene.display.shading.color_type = "TEXTURE"
                scene.display.shading.show_backface_culling = False
            else:
                scene.eevee.taa_render_samples = samples
            for eye, out_tmp in views:
                _aim_cam(eye)
                scene.render.filepath = out_tmp
                bpy.ops.render.render(write_still=True)
            if os.path.isfile(prev_front) and os.path.isfile(prev_back):
                rendered_ok = True
                break
        except Exception as exc:
            print(f"  [QA] Engine {engine} failed: {exc}")

    arm_obj.hide_render = prev_hide
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.objects.remove(light_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)
    bpy.data.lights.remove(light_data, do_unlink=True)

    if not rendered_ok:
        return None

    sheet = Image.new("RGB", (1024, 512), (24, 26, 32))
    with Image.open(prev_front) as im_f, Image.open(prev_back) as im_b:
        sheet.paste(im_f.convert("RGB"), (0, 0))
        sheet.paste(im_b.convert("RGB"), (512, 0))
    qa_path = os.path.join(qa_dir, f"{model_id}_qa.png")
    sheet.save(qa_path, format="PNG")
    for p in (prev_front, prev_back):
        if os.path.isfile(p):
            os.remove(p)
    return qa_path


# ---------------------------------------------------------------------------
# FBX Round-Trip Verification
# ---------------------------------------------------------------------------


def verify_fbx_roundtrip(
    fbx_path: str,
    expected_bones: int,
    expected_clips: Sequence[Tuple[str, int, int, bool]],
    fps: int,
) -> Dict[str, object]:
    import bpy
    import numpy as np

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = int(fps)
    bpy.ops.import_scene.fbx(filepath=fbx_path, automatic_bone_orientation=False, anim_offset=0.0)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if len(arms) != 1:
        raise RuntimeError(f"Round-trip expected 1 armature, got {len(arms)}")
    if len(meshes) < 1:
        raise RuntimeError(f"Round-trip expected >=1 mesh, got {len(meshes)}")

    arm = arms[0]
    mobj = meshes[0]
    bone_count = len(arm.data.bones)
    verts = len(mobj.data.vertices)
    tris = sum(max(1, len(p.vertices) - 2) for p in mobj.data.polygons)

    co = np.empty(verts * 3, dtype=np.float32)
    mobj.data.vertices.foreach_get("co", co)
    if not np.isfinite(co).all():
        raise RuntimeError("Round-trip detected NaN/Inf vertices in exported FBX!")
    co3 = co.reshape((verts, 3))
    height = float(co3[:, 2].max() - co3[:, 2].min()) if verts > 0 else 0.0
    min_z = float(co3[:, 2].min()) if verts > 0 else 0.0

    action_names = [a.name.split("|")[-1].strip() for a in bpy.data.actions]
    missing_clips = [c[0] for c in expected_clips if c[0] not in action_names]

    return {
        "fbx_bytes": int(os.path.getsize(fbx_path)),
        "armature_bones": bone_count,
        "expected_bones": expected_bones,
        "verts": verts,
        "tris": tris,
        "height": round(height, 5),
        "min_z": round(min_z, 5),
        "actions_found": sorted(set(action_names)),
        "missing_clips": missing_clips,
    }


# ---------------------------------------------------------------------------
# CLI & Main Entrypoint
# ---------------------------------------------------------------------------


def parse_args(argv: Optional[Sequence[str]] = None) -> argparse.Namespace:
    raw = list(sys.argv[1:] if argv is None else argv)
    if "--" in raw:
        raw = raw[raw.index("--") + 1 :]

    p = argparse.ArgumentParser(
        description="Anatomy-aware boss rigging, animation, texture extraction, and Unity meta pipeline."
    )
    p.add_argument("--input", required=True, help="Input GLB/GLTF/FBX sculpt path.")
    p.add_argument("--emissive", default="", help="Optional emissive PNG path (resized to 1024x1024).")
    p.add_argument("--out-fbx", required=True, help="Output FBX path.")
    p.add_argument("--out-tex-dir", required=True, help="Output directory for extracted/baked PNG textures.")
    p.add_argument("--model-id", required=True, help="Canonical model stem/ID (e.g. bf_39, monster_f2_robo_sentinela).")
    p.add_argument("--archetype", required=True, choices=SUPPORTED_ARCHETYPES, help="Anatomical rig archetype.")
    p.add_argument("--target-tris", type=int, default=26000, help="Target triangle count after weld-first decimate.")
    p.add_argument("--qa-dir", default="", help="Optional directory for 2-angle QA PNG and metrics JSON.")
    p.add_argument("--clip-set", default="drivebosses", choices=("drivebosses", "fase2"), help="Animation clip set.")
    p.add_argument("--no-skill2", action="store_true", help="Omit 'skill2' when using --clip-set fase2.")
    p.add_argument("--target-height", type=float, default=None, help="Normalized height (default 0.96 for drivebosses).")
    p.add_argument("--match-fbx-height", default="", help="Optional original FBX path whose height should be matched.")
    p.add_argument("--tex-prefix", default="", help="Texture filename prefix (auto-derived if empty).")
    p.add_argument("--tex-size", type=int, default=1024, help="Square PNG texture output resolution (default 1024).")
    p.add_argument("--write-metallic-smoothness", action="store_true", help="Also emit Unity RGBA metallic_smoothness PNG.")
    p.add_argument("--material-name", default="", help="Material name override (default Mat_<model_id>).")
    p.add_argument("--merge-dist", type=float, default=0.0001, help="Weld distance passed to remove_doubles.")
    p.add_argument("--smooth-angle", type=float, default=38.0, help="Smooth/sharp split angle in degrees.")
    p.add_argument("--facing-yaw-deg", type=float, default=0.0, help="Yaw fix in degrees so front faces -Y in Blender.")
    p.add_argument("--fps", type=int, default=30, help="Animation FPS (default 30).")
    p.add_argument("--qa-samples", type=int, default=8, help="Max render samples for QA image (capped at 8).")
    p.add_argument("--meta-scan-root", default="", help="Optional folder scanned for existing .meta GUID uniqueness.")
    p.add_argument("--no-preserve-meta", action="store_true", help="Regenerate deterministic GUIDs instead of reusing existing metas.")
    p.add_argument("--skip-meta", action="store_true", help="Skip writing .fbx.meta and .png.meta files.")
    p.add_argument("--skip-qa", action="store_true", help="Skip rendering QA PNG.")
    p.add_argument("--skip-roundtrip", action="store_true", help="Skip FBX round-trip verification.")
    p.add_argument("--dry-run", action="store_true", help="Validate CLI options and exit without importing bpy.")
    return p.parse_args(raw)


def main(argv: Optional[Sequence[str]] = None) -> int:
    args = parse_args(argv)
    clip_specs = resolve_clip_specs(args.clip_set, include_skill2=(not args.no_skill2))
    is_fase2 = args.clip_set == "fase2"
    tex_prefix = args.tex_prefix.strip() or (args.model_id if is_fase2 else f"tex_{args.model_id}")
    material_name = args.material_name.strip() or f"Mat_{args.model_id}"
    write_ms = bool(args.write_metallic_smoothness or is_fase2)
    preserve_meta = not args.no_preserve_meta

    if args.dry_run:
        summary = {
            "model_id": args.model_id,
            "archetype": args.archetype,
            "clip_set": args.clip_set,
            "clips": [c[0] for c in clip_specs],
            "tex_prefix": tex_prefix,
            "material_name": material_name,
            "write_metallic_smoothness": write_ms,
            "weld_helper_available": find_repo_root(__file__) is not None,
        }
        print(json.dumps(summary, indent=2))
        return 0

    wfdc = import_weld_helper()

    if args.target_height is not None and args.target_height > 0:
        eff_height = float(args.target_height)
    elif args.match_fbx_height and os.path.isfile(args.match_fbx_height):
        eff_height = measure_fbx_height(args.match_fbx_height)
    else:
        eff_height = 0.96

    print(f"[Pipeline] {args.model_id} | archetype={args.archetype} | clip_set={args.clip_set} | height={eff_height:.4f}")
    mesh_obj = import_and_prepare_mesh(args.input, args.model_id, eff_height, args.facing_yaw_deg)

    # Extract PBR textures directly from embedded GLB images BEFORE material cleanup/weld.
    tex_paths = extract_pbr_textures_from_mesh(
        mesh_obj=mesh_obj,
        out_tex_dir=args.out_tex_dir,
        tex_prefix=tex_prefix,
        tex_size=int(args.tex_size),
        emissive_override=args.emissive,
        write_metallic_smoothness=write_ms,
    )
    print(f"  [Tex] extracted: {sorted(tex_paths.keys())}")

    # Mandatory weld-first decimate preserving source GLB UVs (no VDB remesh).
    topo_stats = wfdc.weld_first_decimate_clean(
        mesh_obj,
        merge_dist=float(args.merge_dist),
        target_tris=int(args.target_tris),
        delimit={"UV", "MATERIAL", "SHARP"},
        recalc_normals=True,
        smooth_angle_deg=float(args.smooth_angle),
    )
    print(
        f"  [Mesh] before_tris={topo_stats['before']['tris']} "
        f"after_weld_tris={topo_stats['after_weld']['tris']} "
        f"after_tris={topo_stats['after']['tris']}"
    )

    assign_clean_material(mesh_obj, material_name, tex_paths)

    import numpy as np

    n_verts = len(mesh_obj.data.vertices)
    coords = np.empty(n_verts * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get("co", coords)
    coords = coords.reshape((n_verts, 3))

    bone_defs, rig_meta = build_skeleton_spec(args.archetype, coords)
    arm_obj = build_armature_object(args.model_id, bone_defs)
    skin_stats = skin_mesh_zone_aware(mesh_obj, arm_obj, bone_defs, rig_meta, smooth_passes=3, max_influences=4)
    print(f"  [Rig] bones={skin_stats['total_bones']} skin={skin_stats['skin_bones']} max_inf={skin_stats['max_influences']}")

    seam_deltas = author_nla_animations(arm_obj, args.archetype, clip_specs, fps=int(args.fps), height=eff_height)
    print(f"  [Anim] clips={[c[0] for c in clip_specs]} loop_seams={seam_deltas}")

    qa_png = None
    if args.qa_dir and not args.skip_qa:
        qa_png = render_two_angle_qa(mesh_obj, arm_obj, args.qa_dir, args.model_id, qa_samples=int(args.qa_samples))
        print(f"  [QA] image={qa_png}")

    # Strip image texture nodes/datablocks before FBX export so Blender never writes
    # absolute host paths into FBX Video/Texture records (Unity binds textures externally).
    import bpy  # type: ignore[import-not-found]
    for mat in list(bpy.data.materials):
        if mat.use_nodes and mat.node_tree is not None:
            nt = mat.node_tree
            for node in list(nt.nodes):
                if node.type == "TEX_IMAGE":
                    nt.nodes.remove(node)
    for img in list(bpy.data.images):
        if img.packed_file is not None:
            try:
                img.unpack(method="REMOVE")
            except RuntimeError:
                pass
        if img.users == 0:
            try:
                bpy.data.images.remove(img)
            except RuntimeError:
                pass
        else:
            img.filepath = ""
            img.filepath_raw = ""

    # Export clean FBX with stripped relative texture paths and exact bone/NLA flags.
    wfdc.export_fbx_clean(
        filepath=args.out_fbx,
        objects=[arm_obj, mesh_obj],
        sanitize_paths=True,
        bake_space_transform=False,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        object_types={"ARMATURE", "MESH"},
        use_selection=True,
        path_mode="STRIP",
        embed_textures=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        use_armature_deform_only=True,
    )
    print(f"  [FBX] exported {args.out_fbx} ({os.path.getsize(args.out_fbx)} bytes)")

    written_metas: List[str] = []
    if not args.skip_meta:
        scan_root = args.meta_scan_root.strip()
        if not scan_root:
            repo_root = find_repo_root(args.out_fbx) or find_repo_root(__file__)
            if repo_root:
                cand = os.path.join(repo_root, "Game", "Assets")
                if os.path.isdir(cand):
                    scan_root = cand
        exclude = {os.path.abspath(args.out_fbx + ".meta")}
        exclude.update(os.path.abspath(p + ".meta") for p in tex_paths.values())
        existing_guids = scan_existing_meta_guids(scan_root, exclude_paths=exclude)

        written_metas.append(
            write_fbx_meta(args.out_fbx, args.model_id, clip_specs, existing_guids, preserve_existing=preserve_meta)
        )
        for kind, tpath in tex_paths.items():
            written_metas.append(
                write_png_meta(
                    tpath,
                    args.model_id,
                    kind=kind,
                    max_texture_size=int(args.tex_size),
                    existing_guids=existing_guids,
                    preserve_existing=preserve_meta,
                )
            )
        print(f"  [Meta] wrote {len(written_metas)} Unity meta files")

    rt_stats = None
    if not args.skip_roundtrip:
        rt_stats = verify_fbx_roundtrip(args.out_fbx, len(bone_defs), clip_specs, fps=int(args.fps))
        print(f"  [Roundtrip] {rt_stats}")

    if args.qa_dir:
        os.makedirs(args.qa_dir, exist_ok=True)
        report = {
            "model_id": args.model_id,
            "archetype": args.archetype,
            "clip_set": args.clip_set,
            "target_height": eff_height,
            "topology": topo_stats,
            "skin": skin_stats,
            "loop_seams": seam_deltas,
            "textures": tex_paths,
            "metas": written_metas,
            "qa_png": qa_png,
            "roundtrip": rt_stats,
        }
        report_path = os.path.join(args.qa_dir, f"{args.model_id}_qa_metrics.json")
        with open(report_path, "w", encoding="utf-8", newline="\n") as f:
            json.dump(report, f, indent=2)
        print(f"  [Report] {report_path}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
