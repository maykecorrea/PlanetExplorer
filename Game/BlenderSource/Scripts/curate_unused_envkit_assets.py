#!/usr/bin/env python3
"""
Headless Blender curator/extractor for the 31 truly unused EnvironmentKit FBXs.

Moves zero raw files and never modifies the source folders (01_..19_). Instead, for each
curated asset in CURATION_MANIFEST it:
1. Imports the raw FBX into an empty Blender scene.
2. Extracts all embedded packed textures (deduplicated by SHA-256 content and clean stem,
   downscaled so max(width, height) <= --max-texture-size, default 1024px) into:
     Game/Assets/Resources/Textures/EnvironmentKit/<Phase>/
   and generates Unity 6.7 TextureImporter .png.meta files (linear for metallic,
   roughness, normal; sRGB for albedo/emissive; textureType: 1 for normals).
3. Sanitizes image filepaths to plain basenames and re-exports a stripped FBX
   (embed_textures=False, path_mode='STRIP', axis_forward='-Z', axis_up='Y',
   use_selection=True, mesh_smooth_type='FACE') into:
     Game/Assets/Resources/Models/EnvironmentKit/<Phase>/<stem>.fbx
   and writes a valid Unity 6.7 ModelImporter .fbx.meta (meshCompression: 0, unique 32-hex
   GUID, externalObjects wired to the generated URP/Lit materials).
4. Generates URP/Lit .mat + .mat.meta files matching wire_environmentkit_urp_materials.py
   under:
     Game/Assets/Resources/Materials/EnvironmentKit/<Phase>/<stem>__<sanitized_mat>.mat
   with m_EnableInstancingVariants: 1, _BaseMap bound whenever available, and a hard guard
   ensuring _Surface: 1 and _EMISSION are never combined.
5. Ensures folder .meta files exist for Phase11_SharedArenas (and target Phase folders)
   under Models/, Textures/, and Materials/.

Usage (dry-run works under standard Python 3 without Blender):
  python3 Game/BlenderSource/Scripts/curate_unused_envkit_assets.py --dry-run
  python3 Game/BlenderSource/Scripts/curate_unused_envkit_assets.py --dry-run --only Phase2 --batch-limit 4

Usage (real extraction via Blender headless):
  blender --background --python Game/BlenderSource/Scripts/curate_unused_envkit_assets.py -- \\
    --repo-root . --report-json curate_report.json
  blender --background --python Game/BlenderSource/Scripts/curate_unused_envkit_assets.py -- \\
    --only kd_boss_blade_grave_monolith,fd_ship_hull_wreck_a --batch-limit 2
"""
from __future__ import annotations

import argparse
import fnmatch
import hashlib
import json
import os
import re
import sys
import tempfile
from dataclasses import dataclass
from typing import Dict, List, Optional, Sequence, Set, Tuple

try:
    import numpy as np
except ImportError:
    np = None  # type: ignore[assignment]

try:
    from PIL import Image
except ImportError:
    Image = None  # type: ignore[assignment]


@dataclass(frozen=True)
class AssetSpec:
    target_phase: str
    source_folder: str
    stem: str

    @property
    def key(self) -> str:
        return f"{self.target_phase}/{self.stem}"


# Exact 31 truly unused EnvironmentKit FBXs (2 + 12 + 1 + 1 + 15 = 31).
CURATION_MANIFEST: Tuple[AssetSpec, ...] = (
    # Phase1 (2)
    AssetSpec("Phase1", "15_BossArenas_Campanha", "kd_boss_blade_grave_monolith"),
    AssetSpec("Phase1", "15_BossArenas_Campanha", "kd_boss_crust_gate_crown"),
    # Phase2 (12)
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_glob_abyss_dome_frame"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_glob_throne_sanctum"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_pendulum_clock_dial"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_serpent_bone_crown_gate"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_serpent_bronze_brazier"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_serpent_colossus_pillar"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_serpent_floor_medallion"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_serpent_throne_dais"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_tree_acid_cauldron"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_tree_glow_vein_slab"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_tree_root_arch_gate"),
    AssetSpec("Phase2", "14_BossArenas_VaelMora", "vm_arena_tree_runic_monolith"),
    # Phase3 (1)
    AssetSpec("Phase3", "04_Fase3_FerrumIX", "fx_ground_debris_scrap"),
    # Phase7 (1)
    AssetSpec("Phase7", "08_Fase7_FendaDestrocos", "fd_ship_hull_wreck_a"),
    # Phase11_SharedArenas (15)
    AssetSpec("Phase11_SharedArenas", "15_BossArenas_Campanha", "py_boss_clockwork_obsidian_spire"),
    AssetSpec("Phase11_SharedArenas", "15_BossArenas_Campanha", "py_boss_hydra_magma_caldera"),
    AssetSpec("Phase11_SharedArenas", "17_Conquista_Planetaria", "cq_cosmic_dragon_altar"),
    AssetSpec("Phase11_SharedArenas", "17_Conquista_Planetaria", "cq_lane_checkpoint_arch"),
    AssetSpec("Phase11_SharedArenas", "17_Conquista_Planetaria", "cq_triple_resource_node"),
    AssetSpec("Phase11_SharedArenas", "10_Interior_Cavernas", "cav_ceiling_vault_4m"),
    AssetSpec("Phase11_SharedArenas", "10_Interior_Cavernas", "cav_subterranean_bridge"),
    AssetSpec("Phase11_SharedArenas", "12_Interiores_Santuarios_PoE", "int_doorway_arch_4m"),
    AssetSpec("Phase11_SharedArenas", "12_Interiores_Santuarios_PoE", "int_floor_flagstone_4m"),
    AssetSpec("Phase11_SharedArenas", "12_Interiores_Santuarios_PoE", "int_sarcophagus_broken"),
    AssetSpec("Phase11_SharedArenas", "12_Interiores_Santuarios_PoE", "int_wall_corner_pillar_4m"),
    AssetSpec("Phase11_SharedArenas", "13_Clutter_Composicao_PoE", "clt_battlefield_weapon_rack"),
    AssetSpec("Phase11_SharedArenas", "13_Clutter_Composicao_PoE", "clt_stone_well_cistern"),
    AssetSpec("Phase11_SharedArenas", "13_Clutter_Composicao_PoE", "clt_wooden_supply_wagon"),
    AssetSpec("Phase11_SharedArenas", "01_Universal", "env_grass_tuft_a"),
)

URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
URP_ASSET_VERSION_GUID = "d0353a89b1f911e48b9e16bdc9f2e058"

IMG_EXTS = (".png", ".jpg", ".jpeg", ".tga", ".bmp", ".webp")
PNG_SIG = b"\x89PNG\r\n\x1a\n"
RE_GUID = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
RE_BLENDER_DUP = re.compile(r"\.\d{3}$")
RE_WIN_ABS = re.compile(r"^[A-Za-z]:[\\/]")
RE_IMG_TOKEN = re.compile(rb"[A-Za-z0-9_.\-/\\]{3,200}\.(?:png|jpg|jpeg|tga|bmp|webp)", re.IGNORECASE)

# Trailing role suffixes ordered longest-first to prevent partial matches.
ROLE_SUFFIXES: Tuple[Tuple[str, str], ...] = (
    ("_base_color", "albedo"),
    ("_basecolor", "albedo"),
    ("_roughness", "roughness"),
    ("_metalness", "metallic"),
    ("_emissive", "emissive"),
    ("_emission", "emissive"),
    ("_metallic", "metallic"),
    ("_diffuse", "albedo"),
    ("_albedo", "albedo"),
    ("_normal", "normal"),
    ("_color", "albedo"),
    ("_rough", "roughness"),
    ("_metal", "metallic"),
    ("_emit", "emissive"),
    ("_glow", "emissive"),
    ("_norm", "normal"),
    ("_diff", "albedo"),
    ("_bump", "normal"),
    ("_nrm", "normal"),
    ("_rgh", "roughness"),
)

CANONICAL_ROLE_SUFFIXES = ("albedo", "normal", "metallic", "roughness", "emissive")

DIELECTRIC_KEYWORDS = (
    "boulder", "rock", "stone", "tree", "trunk", "stump", "wood", "wooden", "pier",
    "plank", "flower", "fern", "grass", "moss", "mushroom", "leaf", "leaves", "branch",
    "bark", "vine", "bush", "shrub", "ground", "plastic", "cloth", "tent", "canvas",
    "bone", "sand", "dirt", "mud", "quiver", "palm", "monstera", "tropical", "flagstone",
    "sarcophagus", "cistern", "wagon", "tuft", "root", "debris_mound",
)

METALLIC_KEYWORDS = (
    "metal", "iron", "bronze", "copper", "gold", "silver", "brass", "steel", "chrome",
    "titanium", "ironwork", "chain", "_met_", "_au_", "_cop_",
)

DOUBLE_SIDED_FLORA_KEYWORDS = (
    "flower", "grass", "shrub", "fern", "leaf", "leaves", "vine", "kelp",
    "moss", "plant", "reed", "bush", "lupinus", "monstera", "banana", "palm",
    "branch", "foliage", "canopy", "treetop", "tuft",
)

TRANSPARENT_NON_EMISSIVE_KEYWORDS = (
    "water", "glass", "mirror", "puddle", "window", "ice", "lens",
)

DEFAULT_MAX_TEXTURE_SIZE = 1024
GENERIC_STEM_NAMES = {
    "albedo", "basecolor", "base_color", "color", "diffuse", "diff",
    "normal", "norm", "nrm", "bump",
    "metallic", "metalness", "metal",
    "roughness", "rough", "rgh",
    "emissive", "emission", "emit", "glow",
    "texture", "image", "mat", "material",
}


def default_repo_root() -> str:
    return os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))


def parse_cli_argv(argv: Sequence[str]) -> List[str]:
    """Supports both direct python3 invocation and Blender '--background --python ... -- <args>'."""
    if "--" in argv:
        return list(argv[argv.index("--") + 1:])
    return list(argv)


def sanitize_name(name: str) -> str:
    s = re.sub(r"[^A-Za-z0-9._-]+", "_", (name or "").strip())
    s = s.strip("._")
    return s or "mat"


def sanitize_stem(name: str) -> str:
    s = re.sub(r"[^A-Za-z0-9_]+", "_", (name or "").strip().lower())
    s = re.sub(r"_+", "_", s).strip("_")
    return s or "tex"


def is_os_absolute_path(path: str) -> bool:
    if not path or path.startswith("//"):
        return False
    return path.startswith("/") or path.startswith("\\") or bool(RE_WIN_ABS.match(path))


def strip_blender_dup_suffix(name: str) -> str:
    return RE_BLENDER_DUP.sub("", (name or "").strip())


def split_clean_stem_and_role(raw_name: str, fallback_role: Optional[str] = None) -> Tuple[str, str]:
    base = os.path.basename((raw_name or "").replace("\\", "/"))
    base = strip_blender_dup_suffix(base)
    stem, ext = os.path.splitext(base)
    if ext.lower() not in IMG_EXTS:
        stem = base
    clean = sanitize_stem(strip_blender_dup_suffix(stem))

    for suffix, role in ROLE_SUFFIXES:
        if clean.endswith(suffix):
            trimmed = clean[: -len(suffix)].strip("_")
            return (trimmed or clean), role

    return clean, (fallback_role or "albedo")


def choose_texture_stem(fbx_stem: str, raw_name: str, fallback_role: Optional[str], slot_index: int) -> Tuple[str, str]:
    clean_stem, role = split_clean_stem_and_role(raw_name, fallback_role=fallback_role)
    fbx_low = sanitize_stem(fbx_stem)
    fbx_prefix = "_".join(fbx_low.split("_")[:2]) if "_" in fbx_low else fbx_low

    if clean_stem in GENERIC_STEM_NAMES or len(clean_stem) < 4:
        clean_stem = f"{fbx_low}_{slot_index}"
    elif not clean_stem.startswith(fbx_low) and not (len(fbx_prefix) >= 4 and clean_stem.startswith(fbx_prefix)):
        clean_stem = f"{fbx_low}_{clean_stem}"

    return clean_stem, role


def scan_all_guids(assets_dir: str) -> Tuple[Set[str], Dict[str, str]]:
    used: Set[str] = set()
    guid_to_path: Dict[str, str] = {}
    if not os.path.isdir(assets_dir):
        return used, guid_to_path
    for root, _dirs, files in os.walk(assets_dir):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            mp = os.path.join(root, fn)
            try:
                with open(mp, "r", encoding="utf-8", errors="replace") as f:
                    head = f.read(512)
            except OSError:
                continue
            m = RE_GUID.search(head)
            if m:
                g = m.group(1).lower()
                used.add(g)
                guid_to_path[g] = mp[:-5]
    return used, guid_to_path


def get_or_alloc_guid(meta_path: str, repo_root: str, used_guids: Set[str], guid_to_path: Dict[str, str]) -> str:
    asset_path = meta_path[:-5]
    if os.path.exists(meta_path):
        with open(meta_path, "r", encoding="utf-8", errors="replace") as f:
            head = f.read(512)
        m = RE_GUID.search(head)
        if m:
            existing = m.group(1).lower()
            owner = guid_to_path.get(existing)
            if owner is None or os.path.normcase(os.path.abspath(owner)) == os.path.normcase(os.path.abspath(asset_path)):
                used_guids.add(existing)
                guid_to_path[existing] = asset_path
                return existing

    rel = os.path.relpath(asset_path, repo_root).replace("\\", "/")
    salt = 0
    while True:
        key = rel if salt == 0 else f"{rel}#{salt}"
        g = hashlib.md5(key.encode("utf-8")).hexdigest()
        if g not in used_guids:
            used_guids.add(g)
            guid_to_path[g] = asset_path
            return g
        salt += 1


def write_text_lf(path: str, content: str) -> None:
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def render_folder_meta(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def ensure_folder_meta(
    folder_path: str,
    repo_root: str,
    used_guids: Set[str],
    guid_to_path: Dict[str, str],
    dry_run: bool = False,
) -> Tuple[str, bool]:
    mp = folder_path + ".meta"
    existed = os.path.exists(mp)
    g = get_or_alloc_guid(mp, repo_root, used_guids, guid_to_path)
    if not dry_run:
        os.makedirs(folder_path, exist_ok=True)
        if not existed:
            write_text_lf(mp, render_folder_meta(g))
    return g, (not existed)


def render_texture_meta(
    guid: str,
    role: str,
    max_texture_size: int = DEFAULT_MAX_TEXTURE_SIZE,
    alpha_is_transparency: bool = False,
) -> str:
    if role == "normal":
        srgb = 0
        linear = 1
        tex_type = 1
        aniso = 4
    elif role in ("metallic", "roughness"):
        srgb = 0
        linear = 1
        tex_type = 0
        aniso = 1
    else:
        # albedo, emissive, or color fallback
        srgb = 1
        linear = 0
        tex_type = 0
        aniso = 4

    alpha_trans = 1 if (role == "albedo" and alpha_is_transparency) else 0
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "TextureImporter:\n"
        "  internalIDToNameTable: []\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 13\n"
        "  mipmaps:\n"
        "    mipMapMode: 0\n"
        "    enableMipMap: 1\n"
        f"    sRGBTexture: {srgb}\n"
        f"    linearTexture: {linear}\n"
        "    fadeOut: 0\n"
        "    borderMipMap: 0\n"
        "    mipMapsPreserveCoverage: 0\n"
        "    alphaTestReferenceValue: 0.5\n"
        "    mipMapFadeDistanceStart: 1\n"
        "    mipMapFadeDistanceEnd: 3\n"
        "  bumpmap:\n"
        "    convertToNormalMap: 0\n"
        "    externalNormalMap: 0\n"
        "    heightScale: 0.25\n"
        "    normalMapFilter: 0\n"
        "    flipGreenChannel: 0\n"
        "  isReadable: 0\n"
        "  streamingMipmaps: 0\n"
        "  streamingMipmapsPriority: 0\n"
        "  vTOnly: 0\n"
        "  ignoreMipmapLimit: 0\n"
        "  grayScaleToAlpha: 0\n"
        "  generateCubemap: 6\n"
        "  cubemapConvolution: 0\n"
        "  seamlessCubemap: 0\n"
        "  textureFormat: 1\n"
        f"  maxTextureSize: {max_texture_size}\n"
        "  textureSettings:\n"
        "    serializedVersion: 2\n"
        "    filterMode: 1\n"
        f"    aniso: {aniso}\n"
        "    mipBias: 0\n"
        "    wrapU: 0\n"
        "    wrapV: 0\n"
        "    wrapW: 0\n"
        "  nPOTScale: 1\n"
        "  lightmap: 0\n"
        "  compressionQuality: 50\n"
        "  spriteMode: 0\n"
        "  spriteExtrude: 1\n"
        "  spriteMeshType: 1\n"
        "  alignment: 0\n"
        "  spritePivot: {x: 0.5, y: 0.5}\n"
        "  spritePixelsToUnits: 100\n"
        "  spriteBorder: {x: 0, y: 0, z: 0, w: 0}\n"
        "  spriteGenerateFallbackPhysicsShape: 1\n"
        "  alphaUsage: 1\n"
        f"  alphaIsTransparency: {alpha_trans}\n"
        "  spriteTessellationDetail: -1\n"
        f"  textureType: {tex_type}\n"
        "  textureShape: 1\n"
        "  singleChannelComponent: 0\n"
        "  flipbookRows: 1\n"
        "  flipbookColumns: 1\n"
        "  maxTextureSizeSet: 0\n"
        "  compressionQualitySet: 0\n"
        "  textureFormatSet: 0\n"
        "  ignorePngGamma: 0\n"
        "  applyGammaDecoding: 0\n"
        "  swizzle: 50462976\n"
        "  cookieLightType: 0\n"
        "  platformSettings:\n"
        "  - serializedVersion: 4\n"
        "    buildTarget: DefaultTexturePlatform\n"
        f"    maxTextureSize: {max_texture_size}\n"
        "    resizeAlgorithm: 0\n"
        "    textureFormat: -1\n"
        "    textureCompression: 1\n"
        "    compressionQuality: 50\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaSplitting: 0\n"
        "    overridden: 0\n"
        "    ignorePlatformSupport: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
        "  - serializedVersion: 4\n"
        "    buildTarget: Standalone\n"
        f"    maxTextureSize: {max_texture_size}\n"
        "    resizeAlgorithm: 0\n"
        "    textureFormat: -1\n"
        "    textureCompression: 1\n"
        "    compressionQuality: 50\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaSplitting: 0\n"
        "    overridden: 0\n"
        "    ignorePlatformSupport: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
        "  spriteSheet:\n"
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


def render_mat_meta(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "NativeFormatImporter:\n"
        "  externalObjects: {}\n"
        "  mainObjectFileID: 2100000\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def render_external_objects_yaml(remaps: Sequence[Tuple[str, str]]) -> str:
    if not remaps:
        return "  externalObjects: {}\n"
    lines = ["  externalObjects:\n"]
    for mat_name, mat_guid in remaps:
        safe_yaml_name = mat_name
        if any(c in mat_name for c in ":#{}[],&*?|-<>=!%@`"):
            safe_yaml_name = '"' + mat_name.replace('"', '\\"') + '"'
        lines.append("  - first:\n")
        lines.append("      type: UnityEngine:Material\n")
        lines.append("      assembly: UnityEngine.CoreModule\n")
        lines.append(f"      name: {safe_yaml_name}\n")
        lines.append(f"    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}\n")
    return "".join(lines)


def render_fbx_meta(guid: str, remaps: Sequence[Tuple[str, str]]) -> str:
    ext_block = render_external_objects_yaml(remaps)
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "ModelImporter:\n"
        "  serializedVersion: 24300\n"
        "  internalIDToNameTable: []\n"
        f"{ext_block}"
        "  materials:\n"
        "    materialImportMode: 2\n"
        "    materialName: 0\n"
        "    materialSearch: 1\n"
        "    materialLocation: 1\n"
        "    searchTexturesGlobally: 0\n"
        "  animations:\n"
        "    legacyGenerateAnimations: 4\n"
        "    bakeSimulation: 0\n"
        "    resampleCurves: 1\n"
        "    optimizeGameObjects: 0\n"
        "    removeConstantScaleCurves: 0\n"
        "    motionNodeName: \n"
        "    animationImportErrors: \n"
        "    animationImportWarnings: \n"
        "    animationRetargetingWarnings: \n"
        "    animationDoRetargetingWarnings: 0\n"
        "    importAnimatedCustomProperties: 0\n"
        "    importConstraints: 0\n"
        "    animationCompression: 1\n"
        "    animationRotationError: 0.5\n"
        "    animationPositionError: 0.5\n"
        "    animationScaleError: 0.5\n"
        "    animationWrapMode: 0\n"
        "    extraExposedTransformPaths: []\n"
        "    extraUserProperties: []\n"
        "    clipAnimations: []\n"
        "    isReadable: 0\n"
        "  meshes:\n"
        "    lODScreenPercentages: []\n"
        "    globalScale: 1\n"
        "    meshCompression: 0\n"
        "    addColliders: 0\n"
        "    useSRGBMaterialColor: 1\n"
        "    sortHierarchyByName: 1\n"
        "    importPhysicalCameras: 1\n"
        "    importVisibility: 1\n"
        "    importBlendShapes: 1\n"
        "    importCameras: 0\n"
        "    importLights: 0\n"
        "    nodeNameCollisionStrategy: 1\n"
        "    fileIdsGeneration: 2\n"
        "    swapUVChannels: 0\n"
        "    generateSecondaryUV: 0\n"
        "    useFileUnits: 1\n"
        "    keepQuads: 0\n"
        "    weldVertices: 1\n"
        "    bakeAxisConversion: 0\n"
        "    preserveHierarchy: 0\n"
        "    skinWeightsMode: 0\n"
        "    maxBonesPerVertex: 4\n"
        "    minBoneWeight: 0.001\n"
        "    optimizeBones: 1\n"
        "    generateMeshLods: 0\n"
        "    meshLodGenerationFlags: 0\n"
        "    maximumMeshLod: -1\n"
        "    meshOptimizationFlags: -1\n"
        "    indexFormat: 0\n"
        "    secondaryUVAngleDistortion: 8\n"
        "    secondaryUVAreaDistortion: 15.000001\n"
        "    secondaryUVHardAngle: 88\n"
        "    secondaryUVMarginMethod: 1\n"
        "    secondaryUVMinLightmapResolution: 40\n"
        "    secondaryUVMinObjectScale: 1\n"
        "    secondaryUVPackMargin: 4\n"
        "    useFileScale: 1\n"
        "    strictVertexDataChecks: 0\n"
        "  tangentSpace:\n"
        "    normalSmoothAngle: 60\n"
        "    normalImportMode: 0\n"
        "    tangentImportMode: 3\n"
        "    normalCalculationMode: 4\n"
        "    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0\n"
        "    blendShapeNormalImportMode: 1\n"
        "    normalSmoothingSource: 0\n"
        "  referencedClips: []\n"
        "  importAnimation: 0\n"
        "  humanDescription:\n"
        "    serializedVersion: 3\n"
        "    human: []\n"
        "    skeleton: []\n"
        "    armTwist: 0.5\n"
        "    foreArmTwist: 0.5\n"
        "    upperLegTwist: 0.5\n"
        "    legTwist: 0.5\n"
        "    armStretch: 0.05\n"
        "    legStretch: 0.05\n"
        "    feetSpacing: 0\n"
        "    globalScale: 1\n"
        "    rootMotionBoneName: \n"
        "    hasTranslationDoF: 0\n"
        "    hasExtraRoot: 0\n"
        "    skeletonHasParents: 1\n"
        "  lastHumanDescriptionAvatarSource: {instanceID: 0}\n"
        "  autoGenerateAvatarMappingIfUnspecified: 1\n"
        "  animationType: 0\n"
        "  humanoidOversampling: 1\n"
        "  avatarSetup: 0\n"
        "  addHumanoidExtraRootOnlyWhenUsingAvatar: 1\n"
        "  importBlendShapeDeformPercent: 1\n"
        "  remapMaterialsIfMaterialImportModeIsNone: 0\n"
        "  additionalBone: 0\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def linear_to_srgb_ch(c: float) -> float:
    c = max(0.0, min(1.0, float(c)))
    if c <= 0.0031308:
        return 12.92 * c
    return 1.055 * (c ** (1.0 / 2.4)) - 0.055


def fmt_float(v: float) -> str:
    s = f"{v:.4f}".rstrip("0").rstrip(".")
    return s if s else "0"


def fmt_tex_env(prop_name: str, guid: Optional[str]) -> str:
    if guid:
        return (
            f"    - {prop_name}:\n"
            f"        m_Texture: {{fileID: 2800000, guid: {guid}, type: 3}}\n"
            "        m_Scale: {x: 1, y: 1}\n"
            "        m_Offset: {x: 0, y: 0}\n"
        )
    return (
        f"    - {prop_name}:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
    )


def resolve_surface_emission_conflict(
    mat_name: str,
    fbx_stem: str,
    alpha_mode: str,
    has_emission: bool,
) -> Tuple[str, bool, Optional[str]]:
    """
    Guarantees URP/Lit never combines _Surface: 1 with _EMISSION (emission ignores alpha
    and renders translucent objects as solid white blocks).
    Returns (resolved_alpha_mode, keep_emission, resolution_note).
    """
    if alpha_mode != "transparent" or not has_emission:
        return alpha_mode, has_emission, None

    blob = f"{fbx_stem} {mat_name}".lower()
    if any(k in blob for k in TRANSPARENT_NON_EMISSIVE_KEYWORDS):
        return "transparent", False, f"{fbx_stem}__{mat_name}: transparent+emission -> kept transparent, disabled _EMISSION"
    return "opaque", True, f"{fbx_stem}__{mat_name}: transparent+emission -> forced opaque (_Surface: 0) to keep _EMISSION"


def render_urp_lit_mat(
    mat_name: str,
    albedo_guid: Optional[str] = None,
    normal_guid: Optional[str] = None,
    metallic_guid: Optional[str] = None,
    emission_guid: Optional[str] = None,
    base_color: Tuple[float, float, float, float] = (1.0, 1.0, 1.0, 1.0),
    metallic: float = 0.0,
    smoothness: float = 0.25,
    emission_color: Tuple[float, float, float, float] = (0.0, 0.0, 0.0, 1.0),
    alpha_mode: str = "opaque",
    cull: int = 2,
) -> str:
    keywords: List[str] = []
    surface = 0
    alpha_clip = 0
    src_blend = 1
    dst_blend = 0
    src_blend_a = 1
    dst_blend_a = 0
    zwrite = 1
    render_type = "Opaque"
    custom_rq = -1
    lightmap_flags = 4

    has_em = bool(emission_guid) or max(emission_color[0], emission_color[1], emission_color[2]) > 0.01
    if alpha_mode == "transparent" and has_em:
        raise ValueError(f"Refusing to emit invalid URP/Lit material combining _Surface: 1 and _EMISSION: {mat_name}")

    if alpha_mode == "cutout":
        alpha_clip = 1
        cull = 0
        keywords.append("_ALPHATEST_ON")
        render_type = "TransparentCutout"
        custom_rq = 2450
    elif alpha_mode == "transparent":
        surface = 1
        src_blend = 5
        dst_blend = 10
        src_blend_a = 1
        dst_blend_a = 10
        zwrite = 0
        cull = 0
        keywords.append("_SURFACE_TYPE_TRANSPARENT")
        render_type = "Transparent"
        custom_rq = 3000

    if has_em:
        keywords.append("_EMISSION")
        lightmap_flags = 1
    if metallic_guid:
        keywords.append("_METALLICSPECGLOSSMAP")
    if normal_guid:
        keywords.append("_NORMALMAP")

    if surface == 1 and "_EMISSION" in keywords:
        raise AssertionError(f"Invariant broken: _Surface: 1 + _EMISSION on {mat_name}")

    keywords = sorted(set(keywords))
    kw_block = "  m_ValidKeywords: []\n" if not keywords else (
        "  m_ValidKeywords:\n" + "".join(f"  - {k}\n" for k in keywords)
    )

    tex_envs = "".join([
        fmt_tex_env("_BaseMap", albedo_guid),
        fmt_tex_env("_BumpMap", normal_guid),
        fmt_tex_env("_DetailAlbedoMap", None),
        fmt_tex_env("_DetailMask", None),
        fmt_tex_env("_DetailNormalMap", None),
        fmt_tex_env("_EmissionMap", emission_guid if has_em else None),
        fmt_tex_env("_MainTex", albedo_guid),
        fmt_tex_env("_MetallicGlossMap", metallic_guid),
        fmt_tex_env("_OcclusionMap", None),
        fmt_tex_env("_ParallaxMap", None),
        fmt_tex_env("_SpecGlossMap", None),
        fmt_tex_env("unity_Lightmaps", None),
        fmt_tex_env("unity_LightmapsInd", None),
        fmt_tex_env("unity_ShadowMasks", None),
    ])

    r, g, b, a = base_color
    er, eg, eb, ea = emission_color if has_em else (0.0, 0.0, 0.0, 1.0)
    return (
        "%YAML 1.1\n"
        "%TAG !u! tag:unity3d.com,2011:\n"
        "--- !u!114 &-844278884998357839\n"
        "MonoBehaviour:\n"
        "  m_ObjectHideFlags: 11\n"
        "  m_CorrespondingSourceObject: {fileID: 0}\n"
        "  m_PrefabInstance: {fileID: 0}\n"
        "  m_PrefabAsset: {fileID: 0}\n"
        "  m_GameObject: {fileID: 0}\n"
        "  m_Enabled: 1\n"
        "  m_EditorHideFlags: 0\n"
        f"  m_Script: {{fileID: 11500000, guid: {URP_ASSET_VERSION_GUID}, type: 3}}\n"
        "  m_Name: \n"
        "  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Editor::UnityEditor.Rendering.Universal.AssetVersion\n"
        "  version: 10\n"
        "--- !u!21 &2100000\n"
        "Material:\n"
        "  serializedVersion: 8\n"
        "  m_ObjectHideFlags: 0\n"
        "  m_CorrespondingSourceObject: {fileID: 0}\n"
        "  m_PrefabInstance: {fileID: 0}\n"
        "  m_PrefabAsset: {fileID: 0}\n"
        f"  m_Name: {mat_name}\n"
        f"  m_Shader: {{fileID: 4800000, guid: {URP_LIT_SHADER_GUID}, type: 3}}\n"
        "  m_Parent: {fileID: 0}\n"
        "  m_ModifiedSerializedProperties: 0\n"
        f"{kw_block}"
        "  m_InvalidKeywords: []\n"
        f"  m_LightmapFlags: {lightmap_flags}\n"
        "  m_EnableInstancingVariants: 1\n"
        "  m_DoubleSidedGI: 0\n"
        f"  m_CustomRenderQueue: {custom_rq}\n"
        "  stringTagMap:\n"
        f"    RenderType: {render_type}\n"
        "  disabledShaderPasses:\n"
        "  - MOTIONVECTORS\n"
        "  m_LockedProperties: \n"
        "  m_SavedProperties:\n"
        "    serializedVersion: 3\n"
        "    m_TexEnvs:\n"
        f"{tex_envs}"
        "    m_Ints: []\n"
        "    m_Floats:\n"
        "    - _AddPrecomputedVelocity: 0\n"
        f"    - _AlphaClip: {alpha_clip}\n"
        "    - _AlphaToMask: 0\n"
        "    - _Blend: 0\n"
        "    - _BlendModePreserveSpecular: 1\n"
        "    - _BumpScale: 1\n"
        "    - _ClearCoatMask: 0\n"
        "    - _ClearCoatSmoothness: 0\n"
        f"    - _Cull: {cull}\n"
        "    - _Cutoff: 0.4\n"
        "    - _DetailAlbedoMapScale: 1\n"
        "    - _DetailNormalMapScale: 1\n"
        f"    - _DstBlend: {dst_blend}\n"
        f"    - _DstBlendAlpha: {dst_blend_a}\n"
        "    - _EnvironmentReflections: 1\n"
        "    - _GlossMapScale: 0\n"
        "    - _Glossiness: 0\n"
        "    - _GlossyReflections: 0\n"
        f"    - _Metallic: {fmt_float(metallic)}\n"
        "    - _OcclusionStrength: 1\n"
        "    - _Parallax: 0.005\n"
        "    - _QueueOffset: 0\n"
        "    - _ReceiveShadows: 1\n"
        f"    - _Smoothness: {fmt_float(smoothness)}\n"
        "    - _SmoothnessTextureChannel: 0\n"
        "    - _SpecularHighlights: 1\n"
        f"    - _SrcBlend: {src_blend}\n"
        f"    - _SrcBlendAlpha: {src_blend_a}\n"
        f"    - _Surface: {surface}\n"
        "    - _WorkflowMode: 1\n"
        "    - _XRMotionVectorsPass: 1\n"
        f"    - _ZWrite: {zwrite}\n"
        "    m_Colors:\n"
        f"    - _BaseColor: {{r: {fmt_float(r)}, g: {fmt_float(g)}, b: {fmt_float(b)}, a: {fmt_float(a)}}}\n"
        f"    - _Color: {{r: {fmt_float(r)}, g: {fmt_float(g)}, b: {fmt_float(b)}, a: {fmt_float(a)}}}\n"
        f"    - _EmissionColor: {{r: {fmt_float(er)}, g: {fmt_float(eg)}, b: {fmt_float(eb)}, a: {fmt_float(ea)}}}\n"
        "    - _SpecColor: {r: 0.19999996, g: 0.19999996, b: 0.19999996, a: 1}\n"
        "  m_BuildTextureStacks: []\n"
        "  m_AllowLocking: 1\n"
    )


def extract_raw_fbx_material_names(fbx_path: str) -> List[str]:
    """Reads raw Material object names from a binary FBX for verification."""
    with open(fbx_path, "rb") as f:
        data = f.read()
    names: List[str] = []
    pos = 0
    marker = b"\x00\x01Material"
    while True:
        idx = data.find(marker, pos)
        if idx < 0:
            break
        for back in range(6, 160):
            s_idx = idx - back
            if s_idx < 0:
                break
            if data[s_idx : s_idx + 1] == b"S":
                ln = int.from_bytes(data[s_idx + 1 : s_idx + 5], "little")
                if ln == (idx - (s_idx + 5)) + len(marker):
                    names.append(data[s_idx + 5 : idx].decode("utf-8", errors="replace"))
                    break
        pos = idx + len(marker)
    return names


def audit_exported_fbx(fbx_path: str) -> Dict[str, object]:
    with open(fbx_path, "rb") as f:
        data = f.read()
    abs_leaks: List[str] = []
    for m in RE_IMG_TOKEN.findall(data):
        txt = m.decode("utf-8", errors="replace")
        if is_os_absolute_path(txt):
            abs_leaks.append(txt)
    return {
        "bytes": len(data),
        "embedded_png_signatures": data.count(PNG_SIG),
        "abs_image_path_leaks": sorted(set(abs_leaks)),
        "raw_material_names": extract_raw_fbx_material_names(fbx_path),
    }


def is_dielectric_texture_name(name: str) -> bool:
    stem_part, _role = split_clean_stem_and_role(name)
    padded = f"_{stem_part}_"
    if any(k in padded for k in METALLIC_KEYWORDS):
        return False
    return any(k in stem_part for k in DIELECTRIC_KEYWORDS)


def inspect_alpha_mode(albedo_path: Optional[str]) -> str:
    if not albedo_path or not os.path.exists(albedo_path):
        return "opaque"
    if not albedo_path.lower().endswith((".png", ".tga")):
        return "opaque"
    if Image is not None:
        with Image.open(albedo_path) as im:
            if "A" not in im.mode:
                return "opaque"
            a_lo, a_hi = im.getextrema()[-1]
            if a_lo >= 245:
                return "opaque"
            if a_lo <= 10 and a_hi >= 245:
                return "cutout"
            return "transparent"
    # Fallback via Blender image datablock if Pillow is unavailable
    try:
        import bpy  # type: ignore[import-not-found]
    except ImportError:
        return "opaque"
    img = bpy.data.images.load(albedo_path, check_existing=True)
    if img.channels < 4 or not img.has_data:
        return "opaque"
    count = img.size[0] * img.size[1] * 4
    if np is not None:
        buf = np.empty(count, dtype=np.float32)
        img.pixels.foreach_get(buf)
        alphas = buf[3::4]
        a_lo = float(alphas.min()) * 255.0
        a_hi = float(alphas.max()) * 255.0
    else:
        alphas = [img.pixels[i] for i in range(3, count, 4)]
        a_lo = min(alphas) * 255.0
        a_hi = max(alphas) * 255.0
    if a_lo >= 245.0:
        return "opaque"
    if a_lo <= 10.0 and a_hi >= 245.0:
        return "cutout"
    return "transparent"


def has_visible_emission(em_path: Optional[str]) -> bool:
    if not em_path or not os.path.exists(em_path):
        return False
    if Image is not None:
        with Image.open(em_path) as im:
            rgb = im.convert("RGB")
            if np is not None:
                return int(np.asarray(rgb, dtype=np.uint8).max()) > 2
            return max(max(ch) for ch in rgb.getextrema()) > 2
    try:
        import bpy  # type: ignore[import-not-found]
    except ImportError:
        return True
    img = bpy.data.images.load(em_path, check_existing=True)
    ch = img.channels
    if ch < 3 or not img.has_data:
        return False
    count = img.size[0] * img.size[1] * ch
    if np is not None:
        buf = np.empty(count, dtype=np.float32)
        img.pixels.foreach_get(buf)
        rgb_max = float(max(buf[0::ch].max(), buf[1::ch].max(), buf[2::ch].max()))
        return rgb_max * 255.0 > 2.0
    return True


def compute_smoothness_from_roughness(rough_path: Optional[str], fallback_rough: float) -> float:
    if rough_path and os.path.exists(rough_path):
        if Image is not None:
            with Image.open(rough_path) as im:
                gray = im.convert("L")
                if np is not None:
                    mean_r = float(np.asarray(gray, dtype=np.float32).mean()) / 255.0
                else:
                    vals = list(gray.getdata())
                    mean_r = (sum(vals) / max(1, len(vals))) / 255.0
            return max(0.12, min(0.88, 1.0 - mean_r))
        try:
            import bpy  # type: ignore[import-not-found]
            img = bpy.data.images.load(rough_path, check_existing=True)
            ch = img.channels
            if ch >= 1 and img.has_data:
                count = img.size[0] * img.size[1] * ch
                if np is not None:
                    buf = np.empty(count, dtype=np.float32)
                    img.pixels.foreach_get(buf)
                    mean_r = float(buf[0::ch].mean())
                    return max(0.12, min(0.88, 1.0 - mean_r))
        except ImportError:
            pass
    return max(0.12, min(0.88, 1.0 - float(fallback_rough)))


def get_linked_image_datablock(inp):
    if inp is None or not inp.is_linked:
        return None
    node = inp.links[0].from_node
    if node.type == "TEX_IMAGE" and node.image is not None:
        return node.image
    if node.type == "NORMAL_MAP" and "Color" in node.inputs:
        return get_linked_image_datablock(node.inputs["Color"])
    if node.type in ("MIX", "MIX_RGB", "MATH", "INVERT", "VALTORGB", "SEPARATE_COLOR"):
        for sub in node.inputs:
            if sub.is_linked:
                found = get_linked_image_datablock(sub)
                if found is not None:
                    return found
    return None


def _save_image_bytes_as_png(
    raw_bytes: bytes,
    out_path: str,
    role: str,
    max_texture_size: int,
    stem_hint: str,
) -> Tuple[int, int, bool, bool]:
    """
    Decodes raw image bytes, resizes if larger than max_texture_size, sanitizes R=255
    dielectric metallic maps, and writes PNG to out_path.
    Returns (width, height, was_resized, sanitized_dielectric_metal).
    """
    import io

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    if Image is not None:
        with Image.open(io.BytesIO(raw_bytes)) as im:
            im.load()
            w, h = im.size
            resized = False
            if max(w, h) > max_texture_size:
                scale = float(max_texture_size) / float(max(w, h))
                nw = max(1, int(round(w * scale)))
                nh = max(1, int(round(h * scale)))
                resample = Image.Resampling.LANCZOS if hasattr(Image, "Resampling") else Image.LANCZOS
                im = im.resize((nw, nh), resample=resample)
                w, h = nw, nh
                resized = True

            sanitized_metal = False
            if role == "metallic" and is_dielectric_texture_name(stem_hint):
                ext = im.getextrema()
                r_lo = ext[0][0] if isinstance(ext[0], tuple) else ext[0]
                if r_lo >= 250 and np is not None:
                    arr = np.array(im.convert("RGBA"), dtype=np.uint8)
                    arr[..., 0] = 0
                    arr[..., 1] = 0
                    arr[..., 2] = 0
                    im = Image.fromarray(arr, mode="RGBA")
                    sanitized_metal = True

            if im.mode not in ("RGB", "RGBA", "L", "LA"):
                im = im.convert("RGBA" if "A" in im.getbands() else "RGB")
            im.save(out_path, format="PNG")
            return w, h, resized, sanitized_metal

    # Fallback without Pillow: write temp file and normalize/resize through Blender
    import bpy  # type: ignore[import-not-found]

    fd, tmp_in = tempfile.mkstemp(suffix=".img")
    try:
        with os.fdopen(fd, "wb") as f:
            f.write(raw_bytes)
        b_img = bpy.data.images.load(tmp_in, check_existing=False)
        try:
            w, h = int(b_img.size[0]), int(b_img.size[1])
            resized = False
            if max(w, h) > max_texture_size and max(w, h) > 0:
                scale = float(max_texture_size) / float(max(w, h))
                nw = max(1, int(round(w * scale)))
                nh = max(1, int(round(h * scale)))
                b_img.scale(nw, nh)
                w, h = nw, nh
                resized = True
            b_img.file_format = "PNG"
            b_img.filepath_raw = out_path
            b_img.save()
            return w, h, resized, False
        finally:
            bpy.data.images.remove(b_img)
    finally:
        if os.path.exists(tmp_in):
            os.remove(tmp_in)


def _extract_raw_bytes_from_blender_image(img) -> Optional[bytes]:
    if img.packed_file is not None and img.packed_file.data:
        return bytes(img.packed_file.data)

    raw_fp = getattr(img, "filepath_raw", "") or getattr(img, "filepath", "") or ""
    if raw_fp:
        try:
            import bpy  # type: ignore[import-not-found]
            resolved = bpy.path.abspath(raw_fp)
        except ImportError:
            resolved = raw_fp
        if resolved and os.path.isfile(resolved):
            with open(resolved, "rb") as f:
                return f.read()

    if getattr(img, "has_data", False):
        fd, tmp_png = tempfile.mkstemp(suffix=".png")
        os.close(fd)
        prev_fmt = img.file_format
        prev_fp = img.filepath_raw
        try:
            img.file_format = "PNG"
            img.filepath_raw = tmp_png
            img.save()
            with open(tmp_png, "rb") as f:
                return f.read()
        finally:
            img.file_format = prev_fmt
            img.filepath_raw = prev_fp
            if os.path.exists(tmp_png):
                os.remove(tmp_png)
    return None


def _blender_image_role_map(mesh_mats: Sequence) -> Dict[int, str]:
    role_map: Dict[int, str] = {}
    socket_roles = (
        ("Base Color", "albedo"),
        ("Normal", "normal"),
        ("Metallic", "metallic"),
        ("Roughness", "roughness"),
        ("Emission Color", "emissive"),
        ("Emission", "emissive"),
    )
    for m in mesh_mats:
        if not m.use_nodes or not m.node_tree:
            continue
        bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is None:
            continue
        for sock_name, role in socket_roles:
            inp = bsdf.inputs.get(sock_name)
            img = get_linked_image_datablock(inp)
            if img is not None:
                role_map.setdefault(img.as_pointer(), role)
    return role_map


def _build_existing_tex_index(tex_phase_dir: str) -> Dict[str, Tuple[str, str, str]]:
    idx: Dict[str, Tuple[str, str, str]] = {}
    if not os.path.isdir(tex_phase_dir):
        return idx
    for fn in os.listdir(tex_phase_dir):
        if fn.endswith(".meta"):
            continue
        low = fn.lower()
        if not low.endswith(IMG_EXTS):
            continue
        full = os.path.join(tex_phase_dir, fn)
        mp = full + ".meta"
        if not os.path.exists(mp):
            continue
        with open(mp, "r", encoding="utf-8", errors="replace") as f:
            m = RE_GUID.search(f.read(512))
        if m:
            idx[low] = (full, m.group(1).lower(), fn)
    return idx


def _build_phase_content_hash_cache(tex_phase_dir: str) -> Dict[str, Tuple[str, str, str, str]]:
    """Maps sha256 -> (path, guid, filename, role) for deduplicating textures across assets in one phase."""
    cache: Dict[str, Tuple[str, str, str, str]] = {}
    if not os.path.isdir(tex_phase_dir):
        return cache
    for fn in sorted(os.listdir(tex_phase_dir)):
        if fn.endswith(".meta") or not fn.lower().endswith(".png"):
            continue
        full = os.path.join(tex_phase_dir, fn)
        mp = full + ".meta"
        if not os.path.exists(mp):
            continue
        with open(mp, "r", encoding="utf-8", errors="replace") as f:
            m = RE_GUID.search(f.read(512))
        if not m:
            continue
        with open(full, "rb") as f:
            digest = hashlib.sha256(f.read()).hexdigest()
        _stem, role = split_clean_stem_and_role(fn)
        cache.setdefault(digest, (full, m.group(1).lower(), fn, role))
    return cache


def _extract_images_for_asset(
    spec: AssetSpec,
    mesh_mats: Sequence,
    tex_phase_dir: str,
    repo_root: str,
    used_guids: Set[str],
    guid_to_path: Dict[str, str],
    phase_sha_cache: Dict[str, Tuple[str, str, str, str]],
    max_texture_size: int,
    report: Dict[str, object],
) -> Tuple[Dict[int, Tuple[str, str, str, str]], Dict[str, Tuple[str, str, str]]]:
    """
    Extracts every unique embedded/linked image in the current Blender scene into tex_phase_dir.
    Returns:
      - img_ptr_to_entry: {bpy_image.as_pointer(): (out_path, guid, filename, role)}
      - phase_tex_idx:    {filename_lower: (out_path, guid, filename)}
    """
    import bpy  # type: ignore[import-not-found]

    os.makedirs(tex_phase_dir, exist_ok=True)
    role_hints = _blender_image_role_map(mesh_mats)
    phase_tex_idx = _build_existing_tex_index(tex_phase_dir)
    img_ptr_to_entry: Dict[int, Tuple[str, str, str, str]] = {}

    # Preserve deterministic order across referenced images first, then any extra packed images.
    ordered_imgs = []
    seen_ptrs: Set[int] = set()
    for img in bpy.data.images:
        ptr = img.as_pointer()
        if ptr in role_hints and ptr not in seen_ptrs:
            ordered_imgs.append(img)
            seen_ptrs.add(ptr)
    for img in bpy.data.images:
        ptr = img.as_pointer()
        if ptr not in seen_ptrs and (img.packed_file is not None or img.has_data):
            ordered_imgs.append(img)
            seen_ptrs.add(ptr)

    for slot_idx, img in enumerate(ordered_imgs):
        ptr = img.as_pointer()
        raw_source = img.filepath or img.filepath_raw or img.name or f"tex_{slot_idx}"
        fallback_role = role_hints.get(ptr)
        clean_stem, role = choose_texture_stem(spec.stem, raw_source, fallback_role, slot_idx)
        raw_bytes = _extract_raw_bytes_from_blender_image(img)
        if not raw_bytes:
            report["missing_image_data"].append(f"{spec.key}:{img.name}")  # type: ignore[union-attr]
            continue

        raw_sha = hashlib.sha256(raw_bytes).hexdigest()
        # Dedup by exact raw bytes or already-extracted identical PNG in the same phase.
        if raw_sha in phase_sha_cache:
            existing_entry = phase_sha_cache[raw_sha]
            img_ptr_to_entry[ptr] = existing_entry
            report["textures_deduped"] += 1  # type: ignore[operator]
            continue

        target_fn = f"{clean_stem}_{role}.png" if role in CANONICAL_ROLE_SUFFIXES else f"{clean_stem}.png"
        out_path = os.path.join(tex_phase_dir, target_fn)

        # Write to a temp PNG in tex_phase_dir so os.replace stays atomic on the same filesystem.
        fd, tmp_out = tempfile.mkstemp(prefix=".tmp_", suffix=".png", dir=tex_phase_dir)
        os.close(fd)
        try:
            w, h, was_resized, sanitized_metal = _save_image_bytes_as_png(
                raw_bytes=raw_bytes,
                out_path=tmp_out,
                role=role,
                max_texture_size=max_texture_size,
                stem_hint=target_fn,
            )
            with open(tmp_out, "rb") as f:
                norm_bytes = f.read()
            norm_sha = hashlib.sha256(norm_bytes).hexdigest()

            if norm_sha in phase_sha_cache:
                existing_entry = phase_sha_cache[norm_sha]
                img_ptr_to_entry[ptr] = existing_entry
                phase_sha_cache[raw_sha] = existing_entry
                report["textures_deduped"] += 1  # type: ignore[operator]
                continue

            # Avoid silent overwrite if an unrelated image collides on the same filename.
            if os.path.exists(out_path):
                with open(out_path, "rb") as f:
                    cur_sha = hashlib.sha256(f.read()).hexdigest()
                if cur_sha != norm_sha:
                    short = norm_sha[:8]
                    base_no_ext, ext = os.path.splitext(target_fn)
                    target_fn = f"{base_no_ext}_{short}{ext}"
                    out_path = os.path.join(tex_phase_dir, target_fn)

            os.replace(tmp_out, out_path)

            alpha_trans = False
            if role == "albedo":
                alpha_trans = inspect_alpha_mode(out_path) in ("cutout", "transparent")

            meta_path = out_path + ".meta"
            tex_guid = get_or_alloc_guid(meta_path, repo_root, used_guids, guid_to_path)
            write_text_lf(
                meta_path,
                render_texture_meta(
                    guid=tex_guid,
                    role=role,
                    max_texture_size=max_texture_size,
                    alpha_is_transparency=alpha_trans,
                ),
            )

            entry = (out_path, tex_guid, target_fn, role)
            img_ptr_to_entry[ptr] = entry
            phase_tex_idx[target_fn.lower()] = (out_path, tex_guid, target_fn)
            phase_sha_cache[raw_sha] = entry
            phase_sha_cache[norm_sha] = entry
            report["textures_extracted"] += 1  # type: ignore[operator]
            if was_resized:
                report["textures_resized"].append(f"{spec.target_phase}/{target_fn}->{w}x{h}")  # type: ignore[union-attr]
            if sanitized_metal:
                report["dielectric_metallics_sanitized"].append(f"{spec.target_phase}/{target_fn}")  # type: ignore[union-attr]
        finally:
            if os.path.exists(tmp_out):
                os.remove(tmp_out)

    return img_ptr_to_entry, phase_tex_idx


def _find_companion(
    stem: str,
    role: str,
    phase_tex_idx: Dict[str, Tuple[str, str, str]],
) -> Optional[Tuple[str, str, str]]:
    key = f"{stem}_{role}.png".lower()
    if key in phase_tex_idx:
        return phase_tex_idx[key]
    for ext in IMG_EXTS:
        cand = f"{stem}_{role}{ext}".lower()
        if cand in phase_tex_idx:
            return phase_tex_idx[cand]
    return None


def _sanitize_blender_images_for_stripped_export() -> None:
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


def process_asset_in_blender(
    spec: AssetSpec,
    repo_root: str,
    used_guids: Set[str],
    guid_to_path: Dict[str, str],
    phase_sha_caches: Dict[str, Dict[str, Tuple[str, str, str, str]]],
    max_texture_size: int,
    skip_existing: bool,
    report: Dict[str, object],
) -> None:
    import bpy  # type: ignore[import-not-found]

    assets_dir = os.path.join(repo_root, "Game", "Assets")
    models_root = os.path.join(assets_dir, "Resources", "Models", "EnvironmentKit")
    textures_root = os.path.join(assets_dir, "Resources", "Textures", "EnvironmentKit")
    materials_root = os.path.join(assets_dir, "Resources", "Materials", "EnvironmentKit")

    src_fbx = os.path.join(models_root, spec.source_folder, f"{spec.stem}.fbx")
    if not os.path.isfile(src_fbx):
        raise FileNotFoundError(f"Missing source FBX: {src_fbx}")

    out_model_dir = os.path.join(models_root, spec.target_phase)
    out_tex_dir = os.path.join(textures_root, spec.target_phase)
    out_mat_dir = os.path.join(materials_root, spec.target_phase)
    out_fbx = os.path.join(out_model_dir, f"{spec.stem}.fbx")
    out_fbx_meta = out_fbx + ".meta"

    if skip_existing and os.path.isfile(out_fbx) and os.path.isfile(out_fbx_meta):
        report["skipped_existing"].append(spec.key)  # type: ignore[union-attr]
        return

    ensure_folder_meta(out_model_dir, repo_root, used_guids, guid_to_path, dry_run=False)
    ensure_folder_meta(out_tex_dir, repo_root, used_guids, guid_to_path, dry_run=False)
    ensure_folder_meta(out_mat_dir, repo_root, used_guids, guid_to_path, dry_run=False)

    phase_sha_cache = phase_sha_caches.setdefault(
        spec.target_phase,
        _build_phase_content_hash_cache(out_tex_dir),
    )

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_fbx)

    mesh_objs = [obj for obj in bpy.data.objects if obj.type == "MESH" and obj.data]
    if not mesh_objs:
        raise RuntimeError(f"No MESH objects found after importing {src_fbx}")

    # Collect unique materials assigned to mesh objects, preserving order.
    mesh_mats = []
    seen_mat_names: Set[str] = set()
    for obj in mesh_objs:
        for slot in obj.material_slots:
            m = slot.material
            if m is None or m.name in seen_mat_names:
                continue
            seen_mat_names.add(m.name)
            mesh_mats.append(m)

    # Step 1: Extract & deduplicate all embedded packed textures.
    img_ptr_to_entry, phase_tex_idx = _extract_images_for_asset(
        spec=spec,
        mesh_mats=mesh_mats,
        tex_phase_dir=out_tex_dir,
        repo_root=repo_root,
        used_guids=used_guids,
        guid_to_path=guid_to_path,
        phase_sha_cache=phase_sha_cache,
        max_texture_size=max_texture_size,
        report=report,
    )

    # Step 2: Generate URP/Lit .mat + .mat.meta files and collect externalObjects remaps.
    remaps: List[Tuple[str, str]] = []
    for m in mesh_mats:
        mname = m.name
        albedo_entry: Optional[Tuple[str, str, str]] = None
        normal_entry: Optional[Tuple[str, str, str]] = None
        metallic_entry: Optional[Tuple[str, str, str]] = None
        rough_entry: Optional[Tuple[str, str, str]] = None
        emissive_entry: Optional[Tuple[str, str, str]] = None

        base_col = (1.0, 1.0, 1.0, 1.0)
        met_val = 0.0
        rough_val = 0.72
        em_strength = 0.0
        em_def = (0.0, 0.0, 0.0, 1.0)

        if m.use_nodes and m.node_tree:
            bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf is not None:
                bc = bsdf.inputs["Base Color"].default_value
                base_col = (
                    linear_to_srgb_ch(bc[0]),
                    linear_to_srgb_ch(bc[1]),
                    linear_to_srgb_ch(bc[2]),
                    1.0,
                )
                met_val = max(0.0, min(1.0, float(bsdf.inputs["Metallic"].default_value)))
                rough_val = max(0.0, min(1.0, float(bsdf.inputs["Roughness"].default_value)))
                if "Emission Strength" in bsdf.inputs:
                    em_strength = float(bsdf.inputs["Emission Strength"].default_value)
                if "Emission Color" in bsdf.inputs:
                    ec_v = bsdf.inputs["Emission Color"].default_value
                    em_def = (
                        linear_to_srgb_ch(ec_v[0]),
                        linear_to_srgb_ch(ec_v[1]),
                        linear_to_srgb_ch(ec_v[2]),
                        1.0,
                    )

                for sock_name, slot_key in (
                    ("Base Color", "albedo"),
                    ("Normal", "normal"),
                    ("Metallic", "metallic"),
                    ("Roughness", "roughness"),
                    ("Emission Color", "emissive"),
                    ("Emission", "emissive"),
                ):
                    img = get_linked_image_datablock(bsdf.inputs.get(sock_name))
                    if img is None:
                        continue
                    extracted = img_ptr_to_entry.get(img.as_pointer())
                    if extracted is None:
                        continue
                    triple = (extracted[0], extracted[1], extracted[2])
                    if slot_key == "albedo" and albedo_entry is None:
                        albedo_entry = triple
                    elif slot_key == "normal" and normal_entry is None:
                        normal_entry = triple
                    elif slot_key == "metallic" and metallic_entry is None:
                        metallic_entry = triple
                    elif slot_key == "roughness" and rough_entry is None:
                        rough_entry = triple
                    elif slot_key == "emissive" and emissive_entry is None:
                        emissive_entry = triple

        # Companion lookup using extracted albedo's clean stem.
        if albedo_entry is not None:
            alb_stem, _ = split_clean_stem_and_role(albedo_entry[2])
            if normal_entry is None:
                normal_entry = _find_companion(alb_stem, "normal", phase_tex_idx)
            if metallic_entry is None:
                metallic_entry = _find_companion(alb_stem, "metallic", phase_tex_idx)
            if rough_entry is None:
                rough_entry = _find_companion(alb_stem, "roughness", phase_tex_idx)
            if emissive_entry is None:
                emissive_entry = _find_companion(alb_stem, "emissive", phase_tex_idx)

        # Fallback to FBX stem if material had no linked Base Color image.
        if albedo_entry is None:
            fbx_low = sanitize_stem(spec.stem)
            albedo_entry = _find_companion(fbx_low, "albedo", phase_tex_idx)
            if albedo_entry is not None:
                if normal_entry is None:
                    normal_entry = _find_companion(fbx_low, "normal", phase_tex_idx)
                if metallic_entry is None:
                    metallic_entry = _find_companion(fbx_low, "metallic", phase_tex_idx)
                if rough_entry is None:
                    rough_entry = _find_companion(fbx_low, "roughness", phase_tex_idx)
                if emissive_entry is None:
                    emissive_entry = _find_companion(fbx_low, "emissive", phase_tex_idx)

        alpha_mode = "opaque"
        cull = 2
        if albedo_entry is not None:
            base_col = (1.0, 1.0, 1.0, 1.0)
            alpha_mode = inspect_alpha_mode(albedo_entry[0])
            name_blob = f"{spec.stem} {mname} {albedo_entry[2]}".lower()
            if alpha_mode == "opaque" and any(k in name_blob for k in DOUBLE_SIDED_FLORA_KEYWORDS):
                cull = 0
        else:
            report["unmapped_mats"].append(f"{spec.key}::{mname}")  # type: ignore[union-attr]

        final_met = met_val
        met_guid: Optional[str] = None
        if metallic_entry is not None:
            met_guid = metallic_entry[1]
            final_met = 1.0
            final_smooth = 1.0
            report["metallic_mapped_mats"].append(f"{spec.key}__{mname}")  # type: ignore[union-attr]
        else:
            final_smooth = compute_smoothness_from_roughness(
                rough_entry[0] if rough_entry else None,
                rough_val,
            )

        em_guid: Optional[str] = None
        em_color = (0.0, 0.0, 0.0, 1.0)
        has_em = False
        if emissive_entry is not None and has_visible_emission(emissive_entry[0]):
            em_guid = emissive_entry[1]
            mult = em_strength if em_strength > 0.1 else 1.5
            mult = max(1.0, min(1.8, mult))
            em_color = (mult, mult, mult, 1.0)
            has_em = True
        elif albedo_entry is None and em_strength > 0.1 and max(em_def[0], em_def[1], em_def[2]) > 0.05:
            mult = max(0.8, min(1.8, em_strength))
            em_color = (em_def[0] * mult, em_def[1] * mult, em_def[2] * mult, 1.0)
            has_em = True

        alpha_mode, keep_em, note = resolve_surface_emission_conflict(
            mat_name=mname,
            fbx_stem=spec.stem,
            alpha_mode=alpha_mode,
            has_emission=has_em,
        )
        if note:
            report["surface_emission_resolved"].append(note)  # type: ignore[union-attr]
        if not keep_em:
            em_guid = None
            em_color = (0.0, 0.0, 0.0, 1.0)
        elif has_em:
            report["emissive_mats"].append(f"{spec.key}__{mname}")  # type: ignore[union-attr]

        if alpha_mode == "cutout":
            report["cutout_mats"].append(f"{spec.key}__{mname}")  # type: ignore[union-attr]
        elif alpha_mode == "transparent":
            report["transparent_mats"].append(f"{spec.key}__{mname}")  # type: ignore[union-attr]

        mat_file_stem = f"{spec.stem}__{sanitize_name(mname)}"
        mat_path = os.path.join(out_mat_dir, f"{mat_file_stem}.mat")
        mat_yaml = render_urp_lit_mat(
            mat_name=mat_file_stem,
            albedo_guid=albedo_entry[1] if albedo_entry else None,
            normal_guid=normal_entry[1] if normal_entry else None,
            metallic_guid=met_guid,
            emission_guid=em_guid,
            base_color=base_col,
            metallic=final_met,
            smoothness=final_smooth,
            emission_color=em_color,
            alpha_mode=alpha_mode,
            cull=cull,
        )
        write_text_lf(mat_path, mat_yaml)
        mat_meta_path = mat_path + ".meta"
        mat_guid = get_or_alloc_guid(mat_meta_path, repo_root, used_guids, guid_to_path)
        write_text_lf(mat_meta_path, render_mat_meta(mat_guid))
        remaps.append((mname, mat_guid))
        report["mats_written"] += 1  # type: ignore[operator]

    # Step 3: Strip image paths and re-export clean FBX with zero embedded textures.
    _sanitize_blender_images_for_stripped_export()
    bpy.ops.object.select_all(action="DESELECT")
    for obj in mesh_objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]

    os.makedirs(out_model_dir, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"MESH"},
        path_mode="STRIP",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
    )

    fbx_guid = get_or_alloc_guid(out_fbx_meta, repo_root, used_guids, guid_to_path)
    write_text_lf(out_fbx_meta, render_fbx_meta(fbx_guid, remaps))

    audit = audit_exported_fbx(out_fbx)
    if audit["embedded_png_signatures"] != 0:
        raise RuntimeError(f"Exported FBX still contains embedded PNG bytes: {out_fbx}")
    if audit["abs_image_path_leaks"]:
        raise RuntimeError(f"Exported FBX leaked absolute image paths: {audit['abs_image_path_leaks']}")

    report["assets_processed"] += 1  # type: ignore[operator]
    report["processed_details"].append({  # type: ignore[union-attr]
        "asset": spec.key,
        "source": os.path.relpath(src_fbx, repo_root).replace("\\", "/"),
        "output_fbx": os.path.relpath(out_fbx, repo_root).replace("\\", "/"),
        "fbx_guid": fbx_guid,
        "material_slots": len(remaps),
        "exported_bytes": audit["bytes"],
        "raw_exported_materials": audit["raw_material_names"],
    })


def filter_manifest(
    manifest: Sequence[AssetSpec],
    only_tokens: Sequence[str],
    batch_limit: int,
) -> List[AssetSpec]:
    items = list(manifest)
    if only_tokens:
        wanted: List[str] = []
        for raw in only_tokens:
            for part in raw.split(","):
                tok = part.strip()
                if tok:
                    wanted.append(tok)

        filtered: List[AssetSpec] = []
        for spec in items:
            matched = False
            for tok in wanted:
                tok_low = tok.lower()
                if (
                    spec.stem.lower() == tok_low
                    or spec.target_phase.lower() == tok_low
                    or spec.key.lower() == tok_low
                    or spec.source_folder.lower() == tok_low
                    or fnmatch.fnmatch(spec.stem.lower(), tok_low)
                    or fnmatch.fnmatch(spec.key.lower(), tok_low)
                ):
                    matched = True
                    break
            if matched:
                filtered.append(spec)
        items = filtered

    if batch_limit > 0:
        items = items[:batch_limit]
    return items


def validate_manifest_dry_run(
    specs: Sequence[AssetSpec],
    repo_root: str,
    used_guids: Set[str],
    guid_to_path: Dict[str, str],
) -> Dict[str, object]:
    assets_dir = os.path.join(repo_root, "Game", "Assets")
    models_root = os.path.join(assets_dir, "Resources", "Models", "EnvironmentKit")
    textures_root = os.path.join(assets_dir, "Resources", "Textures", "EnvironmentKit")
    materials_root = os.path.join(assets_dir, "Resources", "Materials", "EnvironmentKit")

    missing_sources: List[str] = []
    missing_folder_metas: List[str] = []
    planned_assets: List[Dict[str, object]] = []

    target_phases = sorted({s.target_phase for s in specs} | {"Phase11_SharedArenas"})
    for root in (models_root, textures_root, materials_root):
        _g, created = ensure_folder_meta(root, repo_root, used_guids, guid_to_path, dry_run=True)
        if created:
            missing_folder_metas.append(os.path.relpath(root + ".meta", repo_root).replace("\\", "/"))
        for phase in target_phases:
            pdir = os.path.join(root, phase)
            _g, created = ensure_folder_meta(pdir, repo_root, used_guids, guid_to_path, dry_run=True)
            if created:
                missing_folder_metas.append(os.path.relpath(pdir + ".meta", repo_root).replace("\\", "/"))

    for spec in specs:
        src_fbx = os.path.join(models_root, spec.source_folder, f"{spec.stem}.fbx")
        exists = os.path.isfile(src_fbx)
        if not exists:
            missing_sources.append(os.path.relpath(src_fbx, repo_root).replace("\\", "/"))
        out_fbx = os.path.join(models_root, spec.target_phase, f"{spec.stem}.fbx")
        out_fbx_meta = out_fbx + ".meta"
        planned_guid = get_or_alloc_guid(out_fbx_meta, repo_root, used_guids, guid_to_path)
        raw_mats = extract_raw_fbx_material_names(src_fbx) if exists else []
        planned_assets.append({
            "asset": spec.key,
            "source_exists": exists,
            "source": os.path.relpath(src_fbx, repo_root).replace("\\", "/"),
            "target_fbx": os.path.relpath(out_fbx, repo_root).replace("\\", "/"),
            "planned_fbx_guid": planned_guid,
            "raw_material_count": len(raw_mats),
            "raw_material_duplicates": len(raw_mats) != len(set(raw_mats)),
            "raw_materials": raw_mats,
        })

    return {
        "dry_run": True,
        "manifest_total": len(CURATION_MANIFEST),
        "selected_count": len(specs),
        "missing_sources": missing_sources,
        "missing_folder_metas": missing_folder_metas,
        "planned_assets": planned_assets,
    }


def build_arg_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(
        description="Extract embedded textures, strip FBXs, and generate URP/Lit materials for the 31 unused EnvironmentKit assets.",
    )
    p.add_argument(
        "--repo-root",
        default=default_repo_root(),
        help="Path to repository root (defaults relative to script location).",
    )
    p.add_argument(
        "--report-json",
        default="",
        help="Optional output path for JSON summary report.",
    )
    p.add_argument(
        "--only",
        action="append",
        default=[],
        help="Filter by stem, Phase, Phase/stem, source folder, or glob (repeatable or comma-separated).",
    )
    p.add_argument(
        "--batch-limit",
        type=int,
        default=0,
        help="Maximum number of assets to process after filtering (0 = all).",
    )
    p.add_argument(
        "--max-texture-size",
        type=int,
        default=DEFAULT_MAX_TEXTURE_SIZE,
        help="Maximum extracted texture width/height in pixels (default: 1024).",
    )
    p.add_argument(
        "--skip-existing",
        action="store_true",
        help="Skip assets whose target .fbx and .fbx.meta already exist.",
    )
    p.add_argument(
        "--dry-run",
        action="store_true",
        help="Plan and validate manifest without invoking Blender or writing asset files.",
    )
    return p


def main(argv: Optional[Sequence[str]] = None) -> int:
    parser = build_arg_parser()
    args = parser.parse_args(parse_cli_argv(sys.argv[1:] if argv is None else argv))

    if args.max_texture_size <= 0:
        parser.error("--max-texture-size must be a positive integer.")

    repo_root = os.path.abspath(args.repo_root)
    assets_dir = os.path.join(repo_root, "Game", "Assets")
    if not os.path.isdir(assets_dir):
        print(f"[curate_envkit] ERROR: Game/Assets not found under --repo-root={repo_root}", file=sys.stderr)
        return 2

    specs = filter_manifest(CURATION_MANIFEST, args.only, args.batch_limit)
    if not specs:
        print("[curate_envkit] ERROR: No manifest assets matched filters.", file=sys.stderr)
        return 2

    used_guids, guid_to_path = scan_all_guids(assets_dir)
    print(f"[curate_envkit] Scanned {len(used_guids)} existing GUIDs; selected {len(specs)}/{len(CURATION_MANIFEST)} assets.")

    if args.dry_run:
        report = validate_manifest_dry_run(specs, repo_root, used_guids, guid_to_path)
        if args.report_json:
            write_text_lf(os.path.abspath(args.report_json), json.dumps(report, indent=2) + "\n")
        print(f"[curate_envkit] DRY-RUN missing sources     : {len(report['missing_sources'])}")
        print(f"[curate_envkit] DRY-RUN missing folder metas: {len(report['missing_folder_metas'])}")
        for fm in report["missing_folder_metas"]:
            print(f"  + folder meta: {fm}")
        dups = [a["asset"] for a in report["planned_assets"] if a["raw_material_duplicates"]]
        print(f"[curate_envkit] DRY-RUN raw mat dup assets  : {len(dups)} {dups}")
        return 1 if report["missing_sources"] else 0

    try:
        import bpy as _bpy  # type: ignore[import-not-found]  # noqa: F401
    except ImportError:
        print(
            "[curate_envkit] ERROR: bpy not available. Run with 'blender --background --python ... -- <args>' or pass --dry-run.",
            file=sys.stderr,
        )
        return 2

    models_root = os.path.join(assets_dir, "Resources", "Models", "EnvironmentKit")
    textures_root = os.path.join(assets_dir, "Resources", "Textures", "EnvironmentKit")
    materials_root = os.path.join(assets_dir, "Resources", "Materials", "EnvironmentKit")

    created_folder_metas: List[str] = []
    for root in (models_root, textures_root, materials_root):
        _g, created = ensure_folder_meta(root, repo_root, used_guids, guid_to_path, dry_run=False)
        if created:
            created_folder_metas.append(os.path.relpath(root + ".meta", repo_root).replace("\\", "/"))
        # Always ensure Phase11_SharedArenas folder meta exists alongside selected phases.
        for phase in sorted({s.target_phase for s in specs} | {"Phase11_SharedArenas"}):
            pdir = os.path.join(root, phase)
            _g, created = ensure_folder_meta(pdir, repo_root, used_guids, guid_to_path, dry_run=False)
            if created:
                created_folder_metas.append(os.path.relpath(pdir + ".meta", repo_root).replace("\\", "/"))

    report_data: Dict[str, object] = {
        "dry_run": False,
        "manifest_total": len(CURATION_MANIFEST),
        "selected_count": len(specs),
        "assets_processed": 0,
        "skipped_existing": [],
        "created_folder_metas": created_folder_metas,
        "textures_extracted": 0,
        "textures_deduped": 0,
        "textures_resized": [],
        "dielectric_metallics_sanitized": [],
        "missing_image_data": [],
        "mats_written": 0,
        "unmapped_mats": [],
        "metallic_mapped_mats": [],
        "emissive_mats": [],
        "cutout_mats": [],
        "transparent_mats": [],
        "surface_emission_resolved": [],
        "processed_details": [],
    }

    phase_sha_caches: Dict[str, Dict[str, Tuple[str, str, str, str]]] = {}
    for spec in specs:
        print(f"[curate_envkit] Processing {spec.key} <- {spec.source_folder}/{spec.stem}.fbx ...")
        process_asset_in_blender(
            spec=spec,
            repo_root=repo_root,
            used_guids=used_guids,
            guid_to_path=guid_to_path,
            phase_sha_caches=phase_sha_caches,
            max_texture_size=args.max_texture_size,
            skip_existing=args.skip_existing,
            report=report_data,
        )

    report_path = (
        os.path.abspath(args.report_json)
        if args.report_json
        else os.path.join(tempfile.gettempdir(), "curate_unused_envkit_report.json")
    )
    write_text_lf(report_path, json.dumps(report_data, indent=2) + "\n")

    print("\n=== CURATE ENV_KIT SUMMARY ===")
    print(f"Assets processed       : {report_data['assets_processed']} / {len(specs)}")
    print(f"Skipped existing       : {len(report_data['skipped_existing'])}")
    print(f"Created folder metas   : {len(created_folder_metas)}")
    print(f"Textures extracted     : {report_data['textures_extracted']}")
    print(f"Textures deduped       : {report_data['textures_deduped']}")
    print(f"Textures resized       : {len(report_data['textures_resized'])}")
    print(f"Materials written      : {report_data['mats_written']}")
    print(f"Unmapped materials     : {len(report_data['unmapped_mats'])}")
    print(f"Surface+Emiss resolved : {len(report_data['surface_emission_resolved'])}")
    print(f"Report saved to        : {report_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
