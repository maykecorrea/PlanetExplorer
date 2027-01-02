#!/usr/bin/env python3
"""Extract packed PBR textures from SquadBattle & ArchonBase FBX models into Unity Resources.

Usage (single command):
    blender --background --python BlenderSource/Scripts/extract_conquest_fbx_pbr_textures.py

Phase 1 (inside headless Blender):
    - Recursively scans Game/Assets/Resources/Models/SquadBattle/ and
      Game/Assets/Resources/Models/ArchonBase/ for all .fbx files.
    - Checks for filename stem collisions among FBXs with packed/linked images.
    - Checks for packed FBXs with more than 1 distinct textured material slot.
      (Stops immediately with non-zero exit code if either condition is found.)
    - Classifies each image by shader socket connection and filename token.
    - Dumps raw packed bytes (img.packed_file.data) losslessly with zero Blender
      color-management gamma shifts, plus a JSON manifest, into a temp directory.

Phase 2 (Pillow post-process, runs inline if PIL is available or via system python3):
    - Converts/resizes (Lanczos) and writes:
        <stem>_albedo.png               (RGB, max 1024)
        <stem>_normal.png               (RGB, max 512, if present)
        <stem>_metallic_smoothness.png  (RGBA, max 512, R=metal[0], G=0, B=0, A=255-rough[128])
        <stem>_emissive.png             (RGB, max 512, only if max pixel > 8)
    - Scans ALL .meta files under Game/Assets/ before generating GUIDs so every
      new .meta receives a guaranteed-unique 32-char lowercase hex GUID.
    - Emits Unity 6 TextureImporter .meta files (isReadable: 0, LF line endings)
      and folder meta Models.meta.
"""

from __future__ import annotations

import collections
import json
import os
import re
import secrets
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Dict, List, Optional, Tuple


SCRIPT_DIR = Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parent.parent
MODELS_ROOTS = [
    REPO_ROOT / "Game/Assets/Resources/Models/SquadBattle",
    REPO_ROOT / "Game/Assets/Resources/Models/ArchonBase",
]
ASSETS_ROOT = REPO_ROOT / "Game/Assets"
OUTPUT_DIR = REPO_ROOT / "Game/Assets/Resources/Textures/SquadBattle/Models"
FOLDER_META_PATH = REPO_ROOT / "Game/Assets/Resources/Textures/SquadBattle/Models.meta"

GUID_RE = re.compile(r"(?m)^guid:\s*([0-9a-f]{32})\s*$")
SAFE_KEY_RE = re.compile(r"[^a-zA-Z0-9._-]+")


def classify_image(image_name: str, sockets: List[str]) -> Optional[str]:
    """Classify an image into albedo/normal/metallic/roughness/emissive."""
    joined_sockets = " | ".join(sockets).lower()
    if "normal_map->" in joined_sockets or "bump->" in joined_sockets or ".normal" in joined_sockets:
        return "normal"
    if ".base color" in joined_sockets or ".diffuse" in joined_sockets:
        return "albedo"
    if ".emission" in joined_sockets:
        return "emissive"
    if ".metallic" in joined_sockets:
        return "metallic"
    if ".roughness" in joined_sockets:
        return "roughness"

    lower = os.path.splitext(os.path.basename(image_name))[0].lower()
    if any(tok in lower for tok in ("normal", "_nrm", "-nrm", "nrm_", "bump")):
        return "normal"
    if any(tok in lower for tok in ("emissive", "emission", "_emit", "glow")):
        return "emissive"
    if any(tok in lower for tok in ("metallic", "_metal", "-metal", "metalness")):
        return "metallic"
    if any(tok in lower for tok in ("roughness", "_rough", "-rough")):
        return "roughness"
    if any(tok in lower for tok in ("albedo", "basecolor", "base_color", "_base", "color", "diffuse", "_col")):
        return "albedo"
    return None


def find_pillow_python() -> Optional[str]:
    """Find a python3 interpreter that can import Pillow."""
    candidates: List[str] = []
    if sys.executable:
        candidates.append(sys.executable)
    for env_path in (
        shutil.which("python3"),
        "/opt/pyenv/shims/python3",
        "/usr/local/bin/python3",
        "/usr/bin/python3",
    ):
        if env_path and env_path not in candidates:
            candidates.append(env_path)

    for exe in candidates:
        if not os.path.isfile(exe):
            continue
        try:
            proc = subprocess.run(
                [exe, "-c", "import PIL.Image"],
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
                check=False,
            )
            if proc.returncode == 0:
                return exe
        except OSError:
            continue
    return None


def build_folder_meta(guid: str) -> str:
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


def build_texture_meta(
    guid: str,
    *,
    texture_type: int,
    srgb: int,
    linear: int,
    max_size: int,
    aniso: int,
    compression_quality: int = 85,
) -> str:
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
        f"  maxTextureSize: {max_size}\n"
        "  textureSettings:\n"
        "    serializedVersion: 2\n"
        "    filterMode: 2\n"
        f"    aniso: {aniso}\n"
        "    mipBias: 0\n"
        "    wrapU: 0\n"
        "    wrapV: 0\n"
        "    wrapW: 0\n"
        "  nPOTScale: 1\n"
        "  lightmap: 0\n"
        f"  compressionQuality: {compression_quality}\n"
        "  spriteMode: 0\n"
        "  spriteExtrude: 1\n"
        "  spriteMeshType: 1\n"
        "  alignment: 0\n"
        "  spritePivot: {x: 0.5, y: 0.5}\n"
        "  spritePixelsToUnits: 100\n"
        "  spriteBorder: {x: 0, y: 0, z: 0, w: 0}\n"
        "  spriteGenerateFallbackPhysicsShape: 1\n"
        "  alphaUsage: 1\n"
        "  alphaIsTransparency: 0\n"
        "  spriteTessellationDetail: -1\n"
        f"  textureType: {texture_type}\n"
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
        f"    maxTextureSize: {max_size}\n"
        "    resizeAlgorithm: 0\n"
        "    textureFormat: -1\n"
        "    textureCompression: 1\n"
        f"    compressionQuality: {compression_quality}\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaSplitting: 0\n"
        "    overridden: 0\n"
        "    ignorePlatformSupport: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
        "  - serializedVersion: 4\n"
        "    buildTarget: Standalone\n"
        f"    maxTextureSize: {max_size}\n"
        "    resizeAlgorithm: 0\n"
        "    textureFormat: -1\n"
        "    textureCompression: 1\n"
        f"    compressionQuality: {compression_quality}\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaSplitting: 0\n"
        "    overridden: 0\n"
        "    ignorePlatformSupport: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
        "  - serializedVersion: 4\n"
        "    buildTarget: WebGL\n"
        f"    maxTextureSize: {max_size}\n"
        "    resizeAlgorithm: 0\n"
        "    textureFormat: -1\n"
        "    textureCompression: 1\n"
        f"    compressionQuality: {compression_quality}\n"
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


def collect_existing_guids(assets_root: Path) -> Tuple[set, Dict[str, str]]:
    """Return (all_guids_set, path_to_guid_map) for all .meta files under Game/Assets/."""
    all_guids = set()
    by_path: Dict[str, str] = {}
    for dp, _, fns in os.walk(assets_root):
        for fn in fns:
            if not fn.endswith(".meta"):
                continue
            meta_path = os.path.join(dp, fn)
            try:
                text = Path(meta_path).read_text(encoding="utf-8", errors="ignore")
            except OSError:
                continue
            m = GUID_RE.search(text)
            if m:
                guid = m.group(1)
                all_guids.add(guid)
                by_path[os.path.abspath(meta_path)] = guid
    return all_guids, by_path


def allocate_guid(meta_path: Path, used_guids: set, existing_by_path: Dict[str, str]) -> str:
    abs_path = os.path.abspath(str(meta_path))
    if abs_path in existing_by_path:
        return existing_by_path[abs_path]
    while True:
        candidate = secrets.token_hex(16)
        if candidate not in used_guids:
            used_guids.add(candidate)
            return candidate


def resize_max_dim(img, max_dim: int, resample):
    w, h = img.size
    m = max(w, h)
    if m <= max_dim:
        return img
    scale = max_dim / float(m)
    nw = max(1, int(round(w * scale)))
    nh = max(1, int(round(h * scale)))
    return img.resize((nw, nh), resample)


def run_postprocess(manifest_path: str) -> None:
    from PIL import Image, ImageOps, ImageStat

    manifest = json.loads(Path(manifest_path).read_text(encoding="utf-8"))
    models = manifest["models"]
    output_dir = Path(manifest["output_dir"])
    folder_meta_path = Path(manifest["folder_meta_path"])
    assets_root = Path(manifest["assets_root"])

    output_dir.mkdir(parents=True, exist_ok=True)
    used_guids, existing_by_path = collect_existing_guids(assets_root)
    print(f"[postprocess] Pre-existing .meta files scanned: {len(existing_by_path)} (unique GUIDs: {len(used_guids)})")

    folder_guid = allocate_guid(folder_meta_path, used_guids, existing_by_path)
    folder_meta_path.write_text(build_folder_meta(folder_guid), encoding="utf-8", newline="\n")

    resample = Image.Resampling.LANCZOS
    counts = collections.Counter()
    skipped_emissive = []
    warnings = []
    rgba_alpha_notes = []
    written_files: List[Path] = []
    total_png_bytes = 0

    for entry in models:
        stem = entry["stem"]
        channels: Dict[str, str] = entry["channels"]

        # 1. Albedo
        if "albedo" in channels:
            raw_path = channels["albedo"]
            with Image.open(raw_path) as im:
                if im.mode == "RGBA":
                    ext = im.getextrema()
                    if len(ext) >= 4 and ext[3][0] < 250:
                        rgba_alpha_notes.append(f"{stem}: albedo alpha min={ext[3][0]}")
                rgb = im.convert("RGB")
                rgb = resize_max_dim(rgb, 1024, resample)
                out_png = output_dir / f"{stem}_albedo.png"
                rgb.save(out_png, format="PNG", optimize=True)
                meta_path = output_dir / f"{stem}_albedo.png.meta"
                guid = allocate_guid(meta_path, used_guids, existing_by_path)
                meta_path.write_text(
                    build_texture_meta(
                        guid,
                        texture_type=0,
                        srgb=1,
                        linear=0,
                        max_size=1024,
                        aniso=8,
                        compression_quality=85,
                    ),
                    encoding="utf-8",
                    newline="\n",
                )
                counts["albedo"] += 1
                total_png_bytes += out_png.stat().st_size
                written_files.append(out_png)
        else:
            warnings.append(f"{stem}: NO albedo image found")

        # 2. Normal
        if "normal" in channels:
            raw_path = channels["normal"]
            with Image.open(raw_path) as im:
                rgb = im.convert("RGB")
                rgb = resize_max_dim(rgb, 512, resample)
                out_png = output_dir / f"{stem}_normal.png"
                rgb.save(out_png, format="PNG", optimize=True)
                meta_path = output_dir / f"{stem}_normal.png.meta"
                guid = allocate_guid(meta_path, used_guids, existing_by_path)
                meta_path.write_text(
                    build_texture_meta(
                        guid,
                        texture_type=1,
                        srgb=0,
                        linear=1,
                        max_size=512,
                        aniso=8,
                        compression_quality=85,
                    ),
                    encoding="utf-8",
                    newline="\n",
                )
                counts["normal"] += 1
                total_png_bytes += out_png.stat().st_size
                written_files.append(out_png)

        # 3. Metallic / Smoothness (emit if metallic OR roughness exists)
        has_metal = "metallic" in channels
        has_rough = "roughness" in channels
        if has_metal or has_rough:
            metal_img = None
            rough_img = None
            if has_metal:
                with Image.open(channels["metallic"]) as im:
                    metal_img = resize_max_dim(im.convert("L"), 512, resample)
            if has_rough:
                with Image.open(channels["roughness"]) as im:
                    rough_img = resize_max_dim(im.convert("L"), 512, resample)

            if metal_img is not None and rough_img is not None:
                if metal_img.size != rough_img.size:
                    tw = max(metal_img.size[0], rough_img.size[0])
                    th = max(metal_img.size[1], rough_img.size[1])
                    if metal_img.size != (tw, th):
                        metal_img = metal_img.resize((tw, th), resample)
                    if rough_img.size != (tw, th):
                        rough_img = rough_img.resize((tw, th), resample)
                target_size = metal_img.size
            elif metal_img is not None:
                target_size = metal_img.size
            else:
                target_size = rough_img.size

            m_ch = metal_img if metal_img is not None else Image.new("L", target_size, 0)
            s_ch = ImageOps.invert(rough_img) if rough_img is not None else Image.new("L", target_size, 128)
            z_ch = Image.new("L", target_size, 0)
            rgba = Image.merge("RGBA", (m_ch, z_ch, z_ch, s_ch))
            out_png = output_dir / f"{stem}_metallic_smoothness.png"
            rgba.save(out_png, format="PNG", optimize=True)
            meta_path = output_dir / f"{stem}_metallic_smoothness.png.meta"
            guid = allocate_guid(meta_path, used_guids, existing_by_path)
            meta_path.write_text(
                build_texture_meta(
                    guid,
                    texture_type=0,
                    srgb=0,
                    linear=1,
                    max_size=512,
                    aniso=4,
                    compression_quality=85,
                ),
                encoding="utf-8",
                newline="\n",
            )
            counts["metallic_smoothness"] += 1
            total_png_bytes += out_png.stat().st_size
            written_files.append(out_png)

        # 4. Emissive (only if max pixel > 8)
        if "emissive" in channels:
            raw_path = channels["emissive"]
            with Image.open(raw_path) as im:
                rgb = im.convert("RGB")
                ext = rgb.getextrema()
                max_px = max(ch[1] for ch in ext)
                if max_px > 8:
                    rgb = resize_max_dim(rgb, 512, resample)
                    out_png = output_dir / f"{stem}_emissive.png"
                    rgb.save(out_png, format="PNG", optimize=True)
                    meta_path = output_dir / f"{stem}_emissive.png.meta"
                    guid = allocate_guid(meta_path, used_guids, existing_by_path)
                    meta_path.write_text(
                        build_texture_meta(
                            guid,
                            texture_type=0,
                            srgb=1,
                            linear=0,
                            max_size=512,
                            aniso=4,
                            compression_quality=85,
                        ),
                        encoding="utf-8",
                        newline="\n",
                    )
                    counts["emissive"] += 1
                    total_png_bytes += out_png.stat().st_size
                    written_files.append(out_png)
                else:
                    skipped_emissive.append(f"{stem} (max={max_px})")

    print(f"[postprocess] Wrote folder meta: {folder_meta_path} (guid={folder_guid})")
    print(f"[postprocess] Models processed: {len(models)}")
    print(
        "[postprocess] PNG counts: "
        f"total={len(written_files)}, "
        f"albedo={counts['albedo']}, "
        f"normal={counts['normal']}, "
        f"metallic_smoothness={counts['metallic_smoothness']}, "
        f"emissive={counts['emissive']}"
    )
    print(f"[postprocess] Total PNG disk size: {total_png_bytes:,} bytes ({total_png_bytes / (1024 * 1024):.2f} MiB)")
    if skipped_emissive:
        print(f"[postprocess] Skipped dark emissives (max <= 8): {len(skipped_emissive)} -> {skipped_emissive}")
    if rgba_alpha_notes:
        print(f"[postprocess] RGBA albedo alpha notes: {rgba_alpha_notes}")
    if warnings:
        print(f"[postprocess] WARNINGS ({len(warnings)}): {warnings}")

    # Spot-check requested albedo textures
    spot_checks = [
        "anu_citadel_albedo.png",
        "exp_coletor_albedo.png",
        "archon_cathedral_citadel_albedo.png",
        "gen_archon_malakor_avatar_albedo.png",
    ]
    print("[postprocess] Spot-check RGB stats:")
    for name in spot_checks:
        p = output_dir / name
        if not p.exists():
            print(f"  MISSING: {name}")
            continue
        with Image.open(p) as im:
            stat = ImageStat.Stat(im.convert("RGB"))
            means = [round(v, 2) for v in stat.mean]
            stddevs = [round(v, 2) for v in stat.stddev]
            print(f"  {name}: size={im.size}, mode={im.mode}, bytes={p.stat().st_size:,}, mean={means}, stddev={stddevs}")


def collect_material_image_sockets(bpy) -> Tuple[List[Dict], Dict[str, List[str]]]:
    """Inspect all mesh materials and return (textured_materials, image_name -> socket_labels)."""
    used_mats = set()
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            for slot in obj.material_slots:
                if slot.material is not None:
                    used_mats.add(slot.material)

    textured_mats: List[Dict] = []
    img_sockets: Dict[str, List[str]] = collections.defaultdict(list)

    for mat in sorted(used_mats, key=lambda m: m.name):
        if not mat.use_nodes or not mat.node_tree:
            continue
        mat_images = []
        for node in mat.node_tree.nodes:
            if node.type != "TEX_IMAGE" or node.image is None:
                continue
            outs: List[str] = []
            for out_s in node.outputs:
                for lk in out_s.links:
                    to_node = lk.to_node
                    if to_node.type in ("NORMAL_MAP", "BUMP"):
                        for o2 in to_node.outputs:
                            for lk2 in o2.links:
                                outs.append(f"{to_node.type}->{lk2.to_node.type}.{lk2.to_socket.name}")
                    else:
                        outs.append(f"{to_node.type}.{lk.to_socket.name}")
            uniq_outs = sorted(set(outs))
            mat_images.append({"image": node.image.name, "sockets": uniq_outs})
            img_sockets[node.image.name].extend(uniq_outs)
        if mat_images:
            textured_mats.append({"material": mat.name, "images": mat_images})

    return textured_mats, {k: sorted(set(v)) for k, v in img_sockets.items()}


def run_blender_extract() -> int:
    import bpy

    fbx_paths: List[Path] = []
    for root in MODELS_ROOTS:
        if not root.is_dir():
            print(f"[extract] ERROR: missing models root: {root}", file=sys.stderr)
            return 2
        for dp, _, fns in os.walk(root):
            for fn in fns:
                if fn.lower().endswith(".fbx"):
                    fbx_paths.append(Path(dp) / fn)
    fbx_paths.sort()
    print(f"[extract] Scanning {len(fbx_paths)} FBX files...")

    stem_to_paths: Dict[str, List[str]] = collections.defaultdict(list)
    multi_mat_fbxs: List[Dict] = []
    solid_color_fbxs: List[str] = []
    unpacked_only_fbxs: List[Dict] = []
    unclassified_images: List[str] = []
    duplicate_channel_notes: List[str] = []
    manifest_models: List[Dict] = []

    with tempfile.TemporaryDirectory(prefix="conquest_pbr_") as tmp_root:
        raw_dir = Path(tmp_root) / "raw"
        raw_dir.mkdir(parents=True, exist_ok=True)

        for idx, fbx_path in enumerate(fbx_paths):
            rel_fbx = fbx_path.relative_to(REPO_ROOT).as_posix()
            stem = fbx_path.stem

            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=str(fbx_path), use_image_search=False)

            images = list(bpy.data.images)
            if not images:
                solid_color_fbxs.append(rel_fbx)
                continue

            stem_to_paths[stem.lower()].append(rel_fbx)
            textured_mats, img_sockets = collect_material_image_sockets(bpy)
            if len(textured_mats) > 1:
                multi_mat_fbxs.append({"fbx": rel_fbx, "textured_materials": textured_mats})

            packed_count = sum(1 for im in images if im.packed_file is not None)
            if packed_count == 0:
                unpacked_only_fbxs.append(
                    {
                        "fbx": rel_fbx,
                        "images": [{"name": im.name, "filepath": im.filepath} for im in images],
                    }
                )

            channels: Dict[str, str] = {}
            for img_idx, im in enumerate(images):
                sockets = img_sockets.get(im.name, [])
                channel = classify_image(im.name, sockets)
                if channel is None:
                    unclassified_images.append(f"{rel_fbx} :: {im.name} (sockets={sockets})")
                    continue

                ext = os.path.splitext(im.name)[1].lower() or ".bin"
                safe_stem = SAFE_KEY_RE.sub("_", stem)
                raw_file = raw_dir / f"{idx:03d}_{safe_stem}_{img_idx}_{channel}{ext}"

                if im.packed_file is not None:
                    raw_file.write_bytes(bytes(im.packed_file.data))
                else:
                    src = Path(bpy.path.abspath(im.filepath))
                    if not src.is_file():
                        unclassified_images.append(f"{rel_fbx} :: MISSING unpacked file {im.filepath}")
                        continue
                    shutil.copy2(src, raw_file)

                if channel in channels:
                    duplicate_channel_notes.append(f"{rel_fbx}: duplicate {channel} ({im.name})")
                    continue
                channels[channel] = str(raw_file)

            manifest_models.append(
                {
                    "stem": stem,
                    "fbx": rel_fbx,
                    "packed_count": packed_count,
                    "image_count": len(images),
                    "channels": channels,
                }
            )

        collisions = {k: v for k, v in stem_to_paths.items() if len(v) > 1}
        print(f"[extract] Summary: total={len(fbx_paths)}, with_images={len(manifest_models)}, solid_color={len(solid_color_fbxs)}, unpacked_only={len(unpacked_only_fbxs)}")
        print(f"[extract] Stem collisions (with images): {len(collisions)}")
        print(f"[extract] Multi-textured-material FBXs (>1): {len(multi_mat_fbxs)}")
        if duplicate_channel_notes:
            print(f"[extract] Duplicate channel notes ({len(duplicate_channel_notes)}): {duplicate_channel_notes}")
        if unclassified_images:
            print(f"[extract] Unclassified/missing images ({len(unclassified_images)}): {unclassified_images}")

        if collisions:
            print("[extract] STOP: Filename stem collisions detected:", file=sys.stderr)
            print(json.dumps(collisions, indent=2), file=sys.stderr)
            return 3

        if multi_mat_fbxs:
            print("[extract] STOP: Multi-textured-material FBXs detected:", file=sys.stderr)
            print(json.dumps(multi_mat_fbxs, indent=2), file=sys.stderr)
            return 4

        manifest_path = Path(tmp_root) / "manifest.json"
        manifest_path.write_text(
            json.dumps(
                {
                    "assets_root": str(ASSETS_ROOT),
                    "output_dir": str(OUTPUT_DIR),
                    "folder_meta_path": str(FOLDER_META_PATH),
                    "models": manifest_models,
                    "solid_color_fbxs": solid_color_fbxs,
                },
                indent=2,
            ),
            encoding="utf-8",
        )

        # Check if Pillow is available inline inside Blender Python
        try:
            import PIL.Image  # noqa: F401

            run_postprocess(str(manifest_path))
        except ImportError:
            pil_py = find_pillow_python()
            if pil_py is None:
                print("[extract] ERROR: Pillow (PIL) not found in Blender Python or system python3.", file=sys.stderr)
                return 5
            print(f"[extract] Running Phase 2 post-process with Pillow Python: {pil_py}")
            subprocess.run([pil_py, str(Path(__file__).resolve()), "--postprocess", str(manifest_path)], check=True)

    return 0


def main() -> int:
    if len(sys.argv) >= 3 and sys.argv[1] == "--postprocess":
        run_postprocess(sys.argv[2])
        return 0
    return run_blender_extract()


if __name__ == "__main__":
    raise SystemExit(main())
