"""
PLANET DISCOVER — Reusable AAA Realistic Character Face Upgrade Pipeline
(`upgrade_character_faces_aaa.py`).

Two-stage CLI invoked via Blender 4.0.2:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python \
      BlenderSource/Scripts/upgrade_character_faces_aaa.py -- --mode prepare ...

  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python \
      BlenderSource/Scripts/upgrade_character_faces_aaa.py -- --mode finalize ...

Key guarantees:
  - Preserves 100% of rig bones (78 on Avatars), all shape keys (Basis + 7 Shrink_*),
    vertex color `Col`, `UV2` `HeadHide`, Slot 0 material name & UVs, canonical height,
    and existing `.fbx.meta` GUID + Slot 0 mapping.
  - Creates clean Slot 1 (`Mat_<Stem>_Face`) with dedicated 2048x2048 PBR maps driven
    by `PlanetDiscover/Characters/ModularBodyPBR` (`_UseFaceAAA = 1`).
  - Always sets `sc.cycles.use_denoising = False` (no OIDN in this build).
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import os
import re
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from PIL import Image, ImageDraw, ImageFilter

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SHADER_GUID = "1a0870c8216b4a41aa3d2d63fa9cc204"
SHARED_DETAIL_NORMAL_PATH = os.path.join(
    REPO_ROOT, "Game/Assets/Resources/Textures/Characters/Shared/skin_micropore_detail_normal.png"
)
SHARED_DETAIL_NORMAL_GUID = "3b970f81402f6ee766aacbebea699043"

AVATAR_EXPORT = dict(
    use_selection=False,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=False,
    object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    bake_anim=False,
    path_mode="AUTO",
    embed_textures=False,
    axis_forward="-Z",
    axis_up="Y",
)

# ---------------------------------------------------------------------------
# Deterministic Unity GUID & YAML writers
# ---------------------------------------------------------------------------

def collect_existing_guids(assets_root: str) -> set[str]:
    guids: set[str] = set()
    pat = re.compile(r"^guid:\s*([0-9a-fA-F]{32})", re.M)
    for root, _, files in os.walk(assets_root):
        for fn in files:
            if fn.endswith(".meta"):
                try:
                    with open(os.path.join(root, fn), "r", encoding="utf-8", errors="ignore") as f:
                        txt = f.read(256)
                    m = pat.search(txt)
                    if m:
                        guids.add(m.group(1).lower())
                except OSError:
                    pass
    return guids


def read_meta_guid(meta_path: str) -> str | None:
    if not os.path.isfile(meta_path):
        return None
    with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
        txt = f.read(256)
    m = re.search(r"^guid:\s*([0-9a-fA-F]{32})", txt, re.M)
    return m.group(1).lower() if m else None


def alloc_guid(seed: str, existing_guids: set[str], existing_meta_path: str | None = None) -> str:
    if existing_meta_path:
        old = read_meta_guid(existing_meta_path)
        if old:
            existing_guids.add(old)
            return old
    h = hashlib.md5(seed.encode("utf-8")).hexdigest().lower()
    idx = 0
    while h in existing_guids:
        idx += 1
        h = hashlib.md5(f"{seed}:v{idx}".encode("utf-8")).hexdigest().lower()
    existing_guids.add(h)
    return h


def write_texture_meta(meta_path: str, guid: str, is_normal: bool = False, is_srgb: bool = True, max_size: int = 2048) -> None:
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
    wrapU: 1
    wrapV: 1
    wrapW: 1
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
    maxTextureSize: {max_size}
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
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_face_material_yaml(
    mat_path: str,
    mat_name: str,
    albedo_guid: str,
    normal_guid: str,
    mg_guid: str,
    ao_guid: str,
    mask_guid: str,
    detail_normal_guid: str,
    emissive_guid: str | None = None,
    metallic_scale: float = 0.0,
) -> None:
    em_ref = f"{{fileID: 2800000, guid: {emissive_guid}, type: 3}}" if emissive_guid else "{fileID: 0}"
    em_col = "{r: 1, g: 1, b: 1, a: 1}" if emissive_guid else "{r: 0, g: 0, b: 0, a: 1}"
    content = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {mat_name}
  m_Shader: {{fileID: 4800000, guid: {SHADER_GUID}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {{fileID: 2800000, guid: {albedo_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _BumpMap:
        m_Texture: {{fileID: 2800000, guid: {normal_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _EmissionMap:
        m_Texture: {em_ref}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _FaceFeatureMask:
        m_Texture: {{fileID: 2800000, guid: {mask_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MetallicGlossMap:
        m_Texture: {{fileID: 2800000, guid: {mg_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _OcclusionMap:
        m_Texture: {{fileID: 2800000, guid: {ao_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _SkinDetailNormalMap:
        m_Texture: {{fileID: 2800000, guid: {detail_normal_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _BumpScale: 0.72
    - _EyeCatchlightStrength: 0.72
    - _EyeGlossBoost: 0.96
    - _HairAnisoStrength: 0.28
    - _HeadClipY: 1.4
    - _LipSheenBoost: 0.66
    - _Metallic: {metallic_scale}
    - _OcclusionStrength: 0.55
    - _SkinAmbientFloor: 0.24
    - _SkinDetailScale: 0.32
    - _SkinDetailTiling: 16
    - _SkinSubsurfaceWrap: 0.24
    - _SkinVelvetRim: 0.14
    - _Smoothness: 1
    - _UndersuitMetallic: 0.06
    - _UndersuitSmoothness: 0.14
    - _UseFaceAAA: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
    - _CoveredZones: {{r: 0, g: 0, b: 0, a: 0}}
    - _DiscardMask: {{r: 0, g: 0, b: 0, a: 0}}
    - _EmissionColor: {em_col}
    - _SkinScatterColor: {{r: 0.94, g: 0.32, b: 0.2, a: 1}}
    - _UndersuitColor: {{r: 0.0627451, g: 0.07058824, b: 0.09411765, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""
    with open(mat_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_mat_meta(meta_path: str, guid: str) -> None:
    content = f"""fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 2100000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def append_fbx_meta_material_mapping(fbx_meta_path: str, mat_name: str, mat_guid: str) -> None:
    """Safely adds/updates a material externalObjects entry without modifying FBX guid or existing slots."""
    if not os.path.isfile(fbx_meta_path):
        print(f"[WARN] FBX meta not found: {fbx_meta_path}")
        return
    with open(fbx_meta_path, "r", encoding="utf-8") as f:
        txt = f.read()

    # If mapping already exists for mat_name, update its guid in place
    pat = re.compile(
        r"(-\s+first:\s*\n\s+type:\s*UnityEngine:Material\s*\n\s+assembly:\s*UnityEngine\.CoreModule\s*\n\s+name:\s*"
        + re.escape(mat_name)
        + r"\s*\n\s+second:\s*\{fileID:\s*2100000,\s*guid:\s*)[0-9a-fA-F]{32}(,\s*type:\s*2\})",
        re.M,
    )
    if pat.search(txt):
        new_txt = pat.sub(rf"\g<1>{mat_guid}\g<2>", txt)
        with open(fbx_meta_path, "w", encoding="utf-8", newline="\n") as f:
            f.write(new_txt)
        return

    entry = (
        f"  - first:\n"
        f"      type: UnityEngine:Material\n"
        f"      assembly: UnityEngine.CoreModule\n"
        f"      name: {mat_name}\n"
        f"    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}\n"
    )
    if "externalObjects: {}" in txt:
        new_txt = txt.replace("externalObjects: {}", "externalObjects:\n" + entry.rstrip("\n"), 1)
    elif "\n  materials:\n" in txt:
        new_txt = txt.replace("\n  materials:\n", "\n" + entry + "  materials:\n", 1)
    else:
        raise RuntimeError(f"Could not locate externalObjects / materials block in {fbx_meta_path}")

    with open(fbx_meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(new_txt)


# ---------------------------------------------------------------------------
# Geometry & image helpers
# ---------------------------------------------------------------------------

def smoothstep(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    denom = float(e1 - e0)
    if abs(denom) < 1e-9:
        denom = 1e-9 if denom >= 0.0 else -1e-9
    t = np.clip((x - e0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def find_primary_armature_and_mesh():
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError("No MESH object found in FBX.")
    meshes.sort(key=lambda o: len(o.data.vertices), reverse=True)
    return arm, meshes[0]


def find_bone_world_pos(arm, names: list[str]) -> np.ndarray | None:
    if arm is None:
        return None
    for n in names:
        if n in arm.data.bones:
            return np.array(arm.matrix_world @ arm.data.bones[n].head_local, dtype=np.float64)
        for b in arm.data.bones:
            if b.name.lower().endswith(n.lower().split(":")[-1]):
                return np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
    return None


def resolve_body_texture(fbx_path: str, explicit_tex: str | None) -> str:
    if explicit_tex and os.path.isfile(explicit_tex):
        return explicit_tex
    stem = os.path.splitext(os.path.basename(fbx_path))[0]
    fbx_dir = os.path.dirname(fbx_path)
    candidates = [
        os.path.join(fbx_dir, "Textures", f"{stem}_albedo.png"),
        os.path.join(fbx_dir, "Textures", f"{stem.lower()}_albedo.png"),
        os.path.join(fbx_dir, f"{stem}_albedo.png"),
        os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/HeroPBR_V2", f"{stem.lower().replace('_base', '_v2')}_albedo.png"),
    ]
    for c in candidates:
        if os.path.isfile(c):
            return c
    raise RuntimeError(f"Could not locate body albedo texture for {fbx_path}. Pass --body-tex explicitly.")


def get_hair_alpha_mask(me_data: bpy.types.Mesh) -> np.ndarray:
    n = len(me_data.vertices)
    hair = np.zeros(n, dtype=bool)
    if not me_data.color_attributes:
        return hair
    L = len(me_data.loops)
    lv = np.empty(L, dtype=np.int32)
    me_data.loops.foreach_get("vertex_index", lv)
    col = np.empty(L * 4, dtype=np.float32)
    me_data.color_attributes[0].data.foreach_get("color", col)
    col = col.reshape((L, 4))
    al = np.zeros(n, dtype=np.float64)
    al[lv] = col[:, 3]
    return np.abs(al - 0.35) < 0.14


def get_world_verts(me_obj: bpy.types.Object) -> np.ndarray:
    m = me_obj.data
    n = len(m.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    m.vertices.foreach_get("co", co)
    co = co.reshape((n, 3)).astype(np.float64)
    M = np.array(me_obj.matrix_world, dtype=np.float64)
    return (np.c_[co, np.ones(n)] @ M.T)[:, :3]


def sample_vertex_albedo(me_obj: bpy.types.Object, tex_path: str) -> np.ndarray:
    m = me_obj.data
    img = np.array(Image.open(tex_path).convert("RGB"), dtype=np.float32)
    H, W, _ = img.shape
    L = len(m.loops)
    uvs = np.empty(L * 2, dtype=np.float32)
    m.uv_layers[0].data.foreach_get("uv", uvs)
    uvs = uvs.reshape((L, 2))
    lv = np.empty(L, dtype=np.int32)
    m.loops.foreach_get("vertex_index", lv)
    px = np.clip((uvs[:, 0] * (W - 1)).astype(np.int32), 0, W - 1)
    py = np.clip(((1.0 - uvs[:, 1]) * (H - 1)).astype(np.int32), 0, H - 1)
    lcol = img[py, px]
    vcol = np.zeros((len(m.vertices), 3), dtype=np.float64)
    vcnt = np.zeros(len(m.vertices), dtype=np.float64)
    np.add.at(vcol, lv, lcol)
    np.add.at(vcnt, lv, 1.0)
    vcol /= np.maximum(1.0, vcnt)[:, None]
    return vcol


def dilate_rgb_and_mask(arr: np.ndarray, valid_mask: np.ndarray, iterations: int = 18) -> np.ndarray:
    """Fast iterative 4-neighbor gutter bleed dilation in numpy (eliminates black mip seams)."""
    out = arr.astype(np.float32).copy()
    m = valid_mask.astype(np.float32).copy()
    if out.ndim == 2:
        out = out[..., None]
        squeeze = True
    else:
        squeeze = False
    for _ in range(iterations):
        # 4 neighbors
        s = np.zeros_like(out)
        w = np.zeros_like(m)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            sy = np.roll(out, dy, axis=0)
            my = np.roll(m, dy, axis=0)
            if dx != 0:
                sy = np.roll(sy, dx, axis=1)
                my = np.roll(my, dx, axis=1)
            s += sy * my[..., None]
            w += my
        fill = (m < 0.5) & (w > 0.0)
        if not np.any(fill):
            break
        out[fill] = s[fill] / w[fill, None]
        m[fill] = 1.0
    return out[..., 0] if squeeze else out


def rasterize_uv_bary_maps(me_obj: bpy.types.Object, slot_idx: int, res: int):
    """
    Fast pure-numpy scanline rasterizer for all polygons in `slot_idx` onto UV0 [0,1]^2.
    Returns:
      valid (H, W) bool
      pos_map (H, W, 3) float32 (world pos)
      nrm_map (H, W, 3) float32 (world normal)
      tan_map (H, W, 3) float32 (world tangent along +U)
      bit_map (H, W, 3) float32 (world bitangent along +V)
      orig_uv_map (H, W, 2) float32 (only meaningful if stored before unwrap; else current UV)
      poly_map (H, W) int32
    """
    m = me_obj.data
    M = np.array(me_obj.matrix_world, dtype=np.float64)
    R3 = np.array(me_obj.matrix_world.to_3x3(), dtype=np.float64)
    # Normal matrix (inverse transpose)
    Nmat = np.linalg.inv(R3).T

    # Ensure triangulation info without modifying original mesh
    bm = bmesh.new()
    bm.from_mesh(m)
    bm.faces.ensure_lookup_table()
    # Map each face's original polygon index and material_index
    uv_lay = bm.loops.layers.uv[0]
    vert_nrms = np.empty(len(m.vertices) * 3, dtype=np.float32)
    m.vertices.foreach_get("normal", vert_nrms)
    vert_nrms = vert_nrms.reshape((-1, 3)).astype(np.float64) @ Nmat.T
    vert_nrms /= np.maximum(1e-9, np.linalg.norm(vert_nrms, axis=1))[:, None]

    # Collect world verts
    co_all = np.empty(len(m.vertices) * 3, dtype=np.float32)
    m.vertices.foreach_get("co", co_all)
    co_all = co_all.reshape((-1, 3)).astype(np.float64)
    V_all = (np.c_[co_all, np.ones(len(co_all))] @ M.T)[:, :3]

    valid = np.zeros((res, res), dtype=bool)
    pos_map = np.zeros((res, res, 3), dtype=np.float32)
    nrm_map = np.zeros((res, res, 3), dtype=np.float32)
    tan_map = np.zeros((res, res, 3), dtype=np.float32)
    bit_map = np.zeros((res, res, 3), dtype=np.float32)
    poly_map = np.full((res, res), -1, dtype=np.int32)

    for f in bm.faces:
        if f.material_index != slot_idx:
            continue
        loops = f.loops
        if len(loops) < 3:
            continue
        p_idx = f.index
        # Fan triangulate polygon
        l0 = loops[0]
        i0 = l0.vert.index
        uv0 = np.array(l0[uv_lay].uv, dtype=np.float64)
        for k in range(1, len(loops) - 1):
            l1 = loops[k]
            l2 = loops[k + 1]
            i1, i2 = l1.vert.index, l2.vert.index
            uv1 = np.array(l1[uv_lay].uv, dtype=np.float64)
            uv2 = np.array(l2[uv_lay].uv, dtype=np.float64)

            p0, p1, p2 = V_all[i0], V_all[i1], V_all[i2]
            n0, n1, n2 = vert_nrms[i0], vert_nrms[i1], vert_nrms[i2]

            # Tangent / bitangent per triangle
            dp1 = p1 - p0
            dp2 = p2 - p0
            du1 = uv1 - uv0
            du2 = uv2 - uv0
            det = du1[0] * du2[1] - du1[1] * du2[0]
            if abs(det) > 1e-12:
                invd = 1.0 / det
                t_vec = (dp1 * du2[1] - dp2 * du1[1]) * invd
                b_vec = (dp2 * du1[0] - dp1 * du2[0]) * invd
                tn = np.linalg.norm(t_vec)
                bn = np.linalg.norm(b_vec)
                t_vec = t_vec / tn if tn > 1e-12 else np.array([1.0, 0.0, 0.0])
                b_vec = b_vec / bn if bn > 1e-12 else np.array([0.0, 0.0, 1.0])
            else:
                t_vec = np.array([1.0, 0.0, 0.0])
                b_vec = np.array([0.0, 0.0, 1.0])

            # Convert UV to pixel coords (row 0 = top, V = 1)
            x0, y0 = uv0[0] * (res - 1), (1.0 - uv0[1]) * (res - 1)
            x1, y1 = uv1[0] * (res - 1), (1.0 - uv1[1]) * (res - 1)
            x2, y2 = uv2[0] * (res - 1), (1.0 - uv2[1]) * (res - 1)

            xmin = max(0, int(math.floor(min(x0, x1, x2))))
            xmax = min(res - 1, int(math.ceil(max(x0, x1, x2))))
            ymin = max(0, int(math.floor(min(y0, y1, y2))))
            ymax = min(res - 1, int(math.ceil(max(y0, y1, y2))))
            if xmin > xmax or ymin > ymax:
                continue

            denom = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
            if abs(denom) < 1e-10:
                continue

            ys = np.arange(ymin, ymax + 1, dtype=np.float64)[:, None] + 0.0
            xs = np.arange(xmin, xmax + 1, dtype=np.float64)[None, :] + 0.0
            w0 = ((y1 - y2) * (xs - x2) + (x2 - x1) * (ys - y2)) / denom
            w1 = ((y2 - y0) * (xs - x2) + (x0 - x2) * (ys - y2)) / denom
            w2 = 1.0 - w0 - w1
            eps = -1e-4
            inside = (w0 >= eps) & (w1 >= eps) & (w2 >= eps)
            if not np.any(inside):
                continue

            sub_w0 = w0[inside][:, None]
            sub_w1 = w1[inside][:, None]
            sub_w2 = w2[inside][:, None]
            p_interp = sub_w0 * p0 + sub_w1 * p1 + sub_w2 * p2
            n_interp = sub_w0 * n0 + sub_w1 * n1 + sub_w2 * n2
            nl = np.linalg.norm(n_interp, axis=1, keepdims=True)
            n_interp = n_interp / np.maximum(1e-9, nl)

            ry, rx = np.nonzero(inside)
            ry += ymin
            rx += xmin
            valid[ry, rx] = True
            pos_map[ry, rx] = p_interp.astype(np.float32)
            nrm_map[ry, rx] = n_interp.astype(np.float32)
            tan_map[ry, rx] = t_vec.astype(np.float32)
            bit_map[ry, rx] = b_vec.astype(np.float32)
            poly_map[ry, rx] = p_idx

    bm.free()
    return valid, pos_map, nrm_map, tan_map, bit_map, poly_map


def build_world_bvh(me_obj: bpy.types.Object) -> BVHTree:
    m = me_obj.data
    M = me_obj.matrix_world
    bm = bmesh.new()
    bm.from_mesh(m)
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
    bvh = BVHTree.FromBMesh(bm, epsilon=1e-5)
    bm.free()
    return bvh


# ---------------------------------------------------------------------------
# Cycles preview & baking helpers
# ---------------------------------------------------------------------------

def setup_cycles(samples: int = 24):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 4
    sc.cycles.diffuse_bounces = 2
    sc.cycles.glossy_bounces = 2
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = 0.0
    return sc


def make_ortho_camera(name: str, center: tuple[float, float, float], ortho_scale: float, cam_dist: float = 1.6):
    cam_data = bpy.data.cameras.new(name)
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.05
    cam_data.clip_end = 10.0
    cam_obj = bpy.data.objects.new(name, cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    cx, cy, cz = center
    cam_obj.location = (cx, cy - cam_dist, cz)
    # Look along +Y (facing front of character whose face looks toward -Y)
    cam_obj.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    return cam_obj


def make_persp_camera(name: str, loc: tuple[float, float, float], target: tuple[float, float, float], lens_mm: float = 70.0):
    cam_data = bpy.data.cameras.new(name)
    cam_data.type = "PERSP"
    cam_data.lens = lens_mm
    cam_data.clip_start = 0.05
    cam_data.clip_end = 20.0
    cam_obj = bpy.data.objects.new(name, cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    cam_obj.location = Vector(loc)
    direction = Vector(target) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    return cam_obj


def clear_scene_lights():
    for o in list(bpy.data.objects):
        if o.type in {"LIGHT", "CAMERA"}:
            bpy.data.objects.remove(o, do_unlink=True)


def add_studio_light(name: str, ltype: str, loc, target, energy: float, color, size: float = 0.6):
    ld = bpy.data.lights.new(name, type=ltype)
    ld.energy = energy
    ld.color = color
    if ltype == "AREA":
        ld.size = size
    lo = bpy.data.objects.new(name, ld)
    bpy.context.scene.collection.objects.link(lo)
    lo.location = Vector(loc)
    direction = Vector(target) - lo.location
    lo.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    return lo


# ---------------------------------------------------------------------------
# Prepare Stage
# ---------------------------------------------------------------------------

def cmd_prepare(args):
    fbx_path = os.path.abspath(args.fbx)
    work_dir = os.path.abspath(args.work_dir)
    os.makedirs(work_dir, exist_ok=True)
    stem = os.path.splitext(os.path.basename(fbx_path))[0]
    body_tex_path = resolve_body_texture(fbx_path, args.body_tex)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arm, me = find_primary_armature_and_mesh()
    m = me.data

    orig_mat_name = m.materials[0].name if m.materials and m.materials[0] else f"Mat_{stem}"
    face_mat_name = f"Mat_{stem}_Face"
    bone_count = len(arm.data.bones) if arm else 0
    shape_keys_before = [kb.name for kb in m.shape_keys.key_blocks] if m.shape_keys else []

    V = get_world_verts(me)
    z_min, z_max = float(V[:, 2].min()), float(V[:, 2].max())
    height = z_max - z_min

    neck_pos = find_bone_world_pos(arm, ["mixamorig:Neck", "Neck"])
    head_pos = find_bone_world_pos(arm, ["mixamorig:Head", "Head"])
    if neck_pos is None:
        neck_pos = np.array([0.0, 0.0, z_min + height * 0.79], dtype=np.float64)
    if head_pos is None:
        head_pos = np.array([0.0, 0.0, z_min + height * 0.80], dtype=np.float64)

    neck_z = float(neck_pos[2])
    head_top_z = z_max
    neck_cx = float(neck_pos[0])
    neck_cy = float(neck_pos[1])

    # Collar cut strictly across clean cylindrical mid-neck (well above clavicles/chest straps, safely below chin)
    z_cut = neck_z + args.neck_cut_frac * (head_top_z - neck_z)
    # Clamp upward only slightly above neck bone, never climbing into jaw/chin
    z_cut = max(neck_z + 0.032, min(z_cut, neck_z + 0.072))
    print(f"[PREPARE] {stem}: height={height:.4f}m bones={bone_count} neck_z={neck_z:.4f} z_cut={z_cut:.4f} head_top={head_top_z:.4f}")

    # Sample body texture luminance per vertex to identify skin vs hair + collar RGB
    vcol_rgb = sample_vertex_albedo(me, body_tex_path)
    vcol_luma = 0.299 * vcol_rgb[:, 0] + 0.587 * vcol_rgb[:, 1] + 0.114 * vcol_rgb[:, 2]
    hair_alpha = get_hair_alpha_mask(m)

    # Identify Slot 0 neck skin mean RGB (clean skin right around z_cut - 0.03 .. z_cut + 0.02)
    neck_skin_sel = (
        (V[:, 2] >= z_cut - 0.035)
        & (V[:, 2] <= z_cut + 0.020)
        & (np.abs(V[:, 0] - neck_cx) < 0.075)
        & (V[:, 1] < neck_cy - 0.01)
        & (~hair_alpha)
        & (vcol_luma > 95.0)
    )
    if int(neck_skin_sel.sum()) < 8:
        neck_skin_sel = (
            (V[:, 2] >= z_cut - 0.06)
            & (V[:, 2] <= z_cut + 0.04)
            & (np.abs(V[:, 0] - neck_cx) < 0.09)
            & (~hair_alpha)
            & (vcol_luma > 85.0)
        )
    if int(neck_skin_sel.sum()) > 0:
        neck_rgb = np.median(vcol_rgb[neck_skin_sel], axis=0).tolist()
    else:
        neck_rgb = [195.0, 148.0, 122.0]
    print(f"[PREPARE] Slot 0 neck skin median RGB: {[round(x, 1) for x in neck_rgb]} (n={int(neck_skin_sel.sum())})")

    # Store original UV0 coordinates before modifying Slot 1 UVs (for baking original body atlas!)
    L = len(m.loops)
    orig_uv0 = np.empty(L * 2, dtype=np.float32)
    m.uv_layers[0].data.foreach_get("uv", orig_uv0)
    orig_uv0 = orig_uv0.reshape((L, 2))
    loop_verts = np.empty(L, dtype=np.int32)
    m.loops.foreach_get("vertex_index", loop_verts)

    # Identify Slot 1 polygons: head/face/ears/upper-neck inside central column + hanging hair curls
    max_head_r = 0.25 if args.char_type in {"avatar", "hero"} else 0.30
    poly_slot1 = np.zeros(len(m.polygons), dtype=bool)
    for pi, poly in enumerate(m.polygons):
        vidx = list(poly.vertices)
        pts = V[vidx]
        c = pts.mean(axis=0)
        r_xy = math.hypot(c[0] - neck_cx, c[1] - neck_cy)
        is_hair_p = bool(np.mean(hair_alpha[vidx]) > 0.5)
        if c[2] >= z_cut and r_xy <= max_head_r:
            poly_slot1[pi] = True
        elif is_hair_p and c[2] >= neck_z - 0.08 and r_xy <= max_head_r:
            poly_slot1[pi] = True

    # Ensure clean face slot1 vertex set
    slot1_verts = np.zeros(len(V), dtype=bool)
    slot0_verts = np.zeros(len(V), dtype=bool)
    for pi, poly in enumerate(m.polygons):
        if poly_slot1[pi]:
            slot1_verts[list(poly.vertices)] = True
        else:
            slot0_verts[list(poly.vertices)] = True
    collar_verts = slot1_verts & slot0_verts

    # Create Slot 1 material while keeping Slot 0 intact
    while len(m.materials) < 2:
        m.materials.append(bpy.data.materials.new(face_mat_name))
    m.materials[0].name = orig_mat_name
    m.materials[1].name = face_mat_name
    for pi, poly in enumerate(m.polygons):
        poly.material_index = 1 if poly_slot1[pi] else 0

    print(f"[PREPARE] Slot 1 polys: {int(poly_slot1.sum())} / {len(m.polygons)} (collar verts: {int(collar_verts.sum())})")

    # Save original UV0 into a temporary layer to bake exact original diffuse onto new UV0!
    orig_uv_name = m.uv_layers[0].name
    tmp_uv = m.uv_layers.new(name="_OrigBakeUV")
    tmp_uv.data.foreach_set("uv", orig_uv0.ravel())
    m.uv_layers[0].active = True
    m.uv_layers[0].active_render = True

    # Clear noisy custom split normals + set smooth shading
    bpy.context.view_layer.objects.active = me
    bpy.ops.object.select_all(action="DESELECT")
    me.select_set(True)
    if m.has_custom_normals:
        try:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        except Exception:
            pass
    smooth_arr = np.ones(len(m.polygons), dtype=bool)
    m.polygons.foreach_set("use_smooth", smooth_arr)

    # Locate front face core bounds (for smooth Taubin + UV layout + ortho camera!)
    face_skin_sel = (
        slot1_verts
        & (~hair_alpha)
        & (V[:, 2] >= z_cut + 0.01)
        & (V[:, 2] <= head_top_z - 0.05)
        & (V[:, 1] < neck_cy - 0.025)
        & (np.abs(V[:, 0] - neck_cx) < 0.115)
        & (vcol_luma > 92.0)
    )
    if int(face_skin_sel.sum()) < 40:
        face_skin_sel = slot1_verts & (V[:, 1] < neck_cy - 0.03) & (np.abs(V[:, 0] - neck_cx) < 0.105)

    # Compute front-face nose/chin/brow box cleanly (use robust percentiles so stray curls don't skew)
    fs = V[face_skin_sel]
    fx_lo, fx_hi = float(np.percentile(fs[:, 0], 4)), float(np.percentile(fs[:, 0], 96))
    fz_lo, fz_hi = float(np.percentile(fs[:, 2], 3)), float(np.percentile(fs[:, 2], 97))
    face_cx = 0.5 * (fx_lo + fx_hi)
    face_w = max(0.135, fx_hi - fx_lo)
    face_h = max(0.19, fz_hi - fz_lo)
    # Use full head bounds for ortho camera framing
    hs = V[slot1_verts]
    hx_min, hx_max = float(hs[:, 0].min()), float(hs[:, 0].max())
    hz_min, hz_max = float(hs[:, 2].min()), float(hs[:, 2].max())
    hy_min, hy_max = float(hs[:, 1].min()), float(hs[:, 1].max())
    print(f"[PREPARE] Face core x=[{fx_lo:.4f},{fx_hi:.4f}] z=[{fz_lo:.4f},{fz_hi:.4f}] (w={face_w:.3f}, h={face_h:.3f})")
    print(f"[PREPARE] Head full x=[{hx_min:.4f},{hx_max:.4f}] y=[{hy_min:.4f},{hy_max:.4f}] z=[{hz_min:.4f},{hz_max:.4f}]")

    # Build vertex adjacency on Slot 1 for feature-preserving Taubin smoothing
    n_verts = len(V)
    edges = np.array([(e.vertices[0], e.vertices[1]) for e in m.edges], dtype=np.int32)
    eu = np.concatenate([edges[:, 0], edges[:, 1]])
    ev = np.concatenate([edges[:, 1], edges[:, 0]])
    deg = np.bincount(eu, minlength=n_verts).astype(np.float64)
    inv_deg = 1.0 / np.maximum(1.0, deg)

    # Protect collar ring + sharp anatomical ridges (high Laplacian curvature)
    V_cur = V.copy()
    avg_nb = np.zeros_like(V_cur)
    for c in range(3):
        avg_nb[:, c] = np.bincount(eu, weights=V_cur[ev, c], minlength=n_verts) * inv_deg
    curv = np.linalg.norm(avg_nb - V_cur, axis=1)
    curv_thresh = float(np.percentile(curv[slot1_verts], 82)) if np.any(slot1_verts) else 0.005
    # Lock collar, hair tips, and sharp eyelid/lip/nostril edges
    lock = collar_verts.astype(np.float64)
    lock = np.maximum(lock, (~slot1_verts).astype(np.float64))
    lock = np.maximum(lock, np.clip((curv - curv_thresh * 0.7) / max(1e-5, curv_thresh * 1.1), 0.0, 0.85))
    # Strongly lock eyes/lips/nostrils center region curvature slightly more
    smooth_w = (1.0 - lock)[:, None]

    # Taubin smooth (lambda=0.32, mu=-0.34, 4 iterations) — zero volume shrinkage!
    V_smooth = V.copy()
    for _ in range(4):
        for factor in (0.32, -0.34):
            nb = np.zeros_like(V_smooth)
            for c in range(3):
                nb[:, c] = np.bincount(eu, weights=V_smooth[ev, c], minlength=n_verts) * inv_deg
            V_smooth = V_smooth + factor * smooth_w * (nb - V_smooth)

    delta_V = V_smooth - V
    # Convert delta_V back to object space so ALL shape keys preserve exact relative deltas!
    R3_inv = np.array(me.matrix_world.to_3x3().inverted(), dtype=np.float64)
    delta_local = delta_V @ R3_inv.T

    if m.shape_keys and "Basis" in m.shape_keys.key_blocks:
        for kb in m.shape_keys.key_blocks:
            cur_co = np.empty(n_verts * 3, dtype=np.float32)
            kb.data.foreach_get("co", cur_co)
            cur_co = cur_co.reshape((n_verts, 3)).astype(np.float64)
            kb.data.foreach_set("co", (cur_co + delta_local).astype(np.float32).ravel())
        basis_co = np.empty(n_verts * 3, dtype=np.float32)
        m.shape_keys.key_blocks["Basis"].data.foreach_get("co", basis_co)
        m.vertices.foreach_set("co", basis_co)
    else:
        cur_co = np.empty(n_verts * 3, dtype=np.float32)
        m.vertices.foreach_get("co", cur_co)
        cur_co = cur_co.reshape((n_verts, 3)).astype(np.float64)
        m.vertices.foreach_set("co", (cur_co + delta_local).astype(np.float32).ravel())
    m.update()

    # Recompute world verts after smooth
    V = get_world_verts(me)

    # Refresh clean weighted vertex normals (never leave custom split normals)
    m.update()

    # ------------------------------------------------------------------
    # Clean Two-Region UV0 Layout for Slot 1:
    #   Hero Front Face (skin, continuous, ZERO seam, centered at u=0.50):
    #     u in [0.22, 0.78], v in [0.19, 0.87] -> ~1150 x 1390 px (~190-220 px per eye!)
    #   Outer Hair / Ears / Back-of-Head:
    #     Smart-projected islands cleanly packed into the outer frame strips
    #     (left/right/top/bottom) so ZERO overlap with face skin & 75-85% total UV fill!
    # ------------------------------------------------------------------
    # Build BVH to distinguish front-visible face skin from occluded/back polygons
    bvh = build_world_bvh(me)
    face_skin_poly = np.zeros(len(m.polygons), dtype=bool)
    f_u_min, f_u_max = 0.18, 0.82
    f_v_min, f_v_max = 0.16, 0.88
    # Define generous smooth cylindrical-frontal bounds for front skin island (covers ENTIRE forehead to hairline!)
    face_z_lo = max(z_cut - 0.005, fz_lo - 0.055)
    face_z_hi = min(head_top_z - 0.015, fz_hi + 0.072)
    face_x_half = max(0.095, face_w * 0.65)
    # Cylindrical center slightly behind nose tip
    cyl_cx = face_cx
    cyl_cy = float(np.median(fs[:, 1])) + 0.055

    R3 = np.array(me.matrix_world.to_3x3(), dtype=np.float64)
    Nmat = np.linalg.inv(R3).T

    for pi, poly in enumerate(m.polygons):
        if not poly_slot1[pi]:
            continue
        vidx = list(poly.vertices)
        pts = V[vidx]
        c = pts.mean(axis=0)
        n_w = Nmat @ np.array(poly.normal, dtype=np.float64)
        nl = np.linalg.norm(n_w)
        if nl > 1e-9:
            n_w /= nl
        mean_l = float(np.mean(vcol_luma[vidx]))
        ang = math.atan2(c[0] - cyl_cx, -(c[1] - cyl_cy))
        # Core anatomical front face oval: NEVER drop forehead/cheek/brow/nose/mouth polys based on hair_alpha!
        in_core_face = (
            abs(c[0] - cyl_cx) <= face_x_half * 0.96
            and (face_z_lo <= c[2] <= min(head_top_z - 0.025, fz_hi + 0.068))
            and c[1] < cyl_cy - 0.015
            and (mean_l >= 48.0 or c[2] <= fz_hi + 0.015)
        )
        if in_core_face:
            face_skin_poly[pi] = True
            continue
        # Outer temples / ears / neck sides: exclude definite hair curls
        is_hair_p = bool(np.mean(hair_alpha[vidx]) > 0.50)
        is_dark_p = (mean_l < 65.0) and (c[2] > fz_hi + 0.010 or abs(c[0] - cyl_cx) > face_x_half * 0.80)
        if is_hair_p or is_dark_p:
            continue
        if abs(ang) <= math.radians(82.0) and n_w[1] < 0.30 and face_z_lo <= c[2] <= face_z_hi and abs(c[0] - cyl_cx) <= face_x_half * 1.25:
            face_skin_poly[pi] = True

    # 3-pass topological hole-fill & isolated-speck removal so the front face is ONE uncut continuous UV island!
    poly_adj: list[list[int]] = [[] for _ in range(len(m.polygons))]
    edge_to_polys: dict[tuple[int, int], list[int]] = {}
    for pi, poly in enumerate(m.polygons):
        if not poly_slot1[pi]:
            continue
        vs_p = list(poly.vertices)
        for k in range(len(vs_p)):
            a, b = vs_p[k], vs_p[(k + 1) % len(vs_p)]
            ek = (a, b) if a < b else (b, a)
            edge_to_polys.setdefault(ek, []).append(pi)
    for plist in edge_to_polys.values():
        if len(plist) == 2:
            p0, p1 = plist
            poly_adj[p0].append(p1)
            poly_adj[p1].append(p0)

    for _ in range(3):
        new_mask = face_skin_poly.copy()
        for pi in np.nonzero(poly_slot1)[0]:
            nbs = poly_adj[pi]
            if not nbs:
                continue
            in_cnt = sum(1 for nb in nbs if face_skin_poly[nb])
            if not face_skin_poly[pi] and in_cnt >= 2:
                # Don't swallow giant overhanging dark curls far outside face core
                c = V[list(m.polygons[pi].vertices)].mean(axis=0)
                if abs(c[0] - cyl_cx) <= face_x_half * 1.05 and c[2] <= fz_hi + 0.068:
                    new_mask[pi] = True
            elif face_skin_poly[pi] and in_cnt == 0:
                new_mask[pi] = False
        face_skin_poly = new_mask

    # Ensure every forehead triangle in the front skin oval (below hairline) stays in face_skin_poly
    sel_vs = []
    for pi in np.nonzero(face_skin_poly)[0]:
        sel_vs.extend(m.polygons[pi].vertices)
    if sel_vs:
        sel_V = V[np.unique(sel_vs)]
        face_z_lo = max(z_cut - 0.005, float(sel_V[:, 2].min()))
        face_z_hi = float(sel_V[:, 2].max()) + 0.004

    # Assign continuous cylindrical-planar hybrid UVs to face_skin_poly
    max_ang = math.radians(82.0)
    uv_data = m.uv_layers[0].data
    for pi, poly in enumerate(m.polygons):
        if not face_skin_poly[pi]:
            continue
        for li in poly.loop_indices:
            vi = m.loops[li].vertex_index
            p = V[vi]
            ang = math.atan2(p[0] - cyl_cx, -(p[1] - cyl_cy))
            ang = max(-max_ang, min(max_ang, ang))
            u_cyl = 0.5 + 0.5 * (ang / max_ang)
            u_lin = 0.5 + 0.5 * ((p[0] - cyl_cx) / (face_x_half * 1.18))
            u_lin = max(0.0, min(1.0, u_lin))
            # 55% planar + 45% cylindrical gives super low distortion on nose, eyes, lips AND ears/cheeks!
            u_n = 0.55 * u_lin + 0.45 * u_cyl
            v_n = (p[2] - face_z_lo) / max(1e-5, (face_z_hi - face_z_lo))
            v_n = max(0.0, min(1.0, v_n))
            u_out = f_u_min + (f_u_max - f_u_min) * u_n
            v_out = f_v_min + (f_v_max - f_v_min) * v_n
            uv_data[li].uv = (u_out, v_out)

    # Smart-project all OTHER Slot 1 polygons (hair, back-of-head, ears/sides, neck back)
    # and pack compact UV-connected islands cleanly into the 4 outer border strips around the hero face!
    other_slot1_polys = [pi for pi in range(len(m.polygons)) if poly_slot1[pi] and not face_skin_poly[pi]]
    print(f"[PREPARE] Front face skin polys: {int(face_skin_poly.sum())}, outer hair/back polys: {len(other_slot1_polys)}")

    if other_slot1_polys:
        bpy.ops.object.mode_set(mode="EDIT")
        bm_e = bmesh.from_edit_mesh(m)
        bm_e.faces.ensure_lookup_table()
        for f in bm_e.faces:
            f.select = (f.material_index == 1 and not face_skin_poly[f.index])
        bpy.ops.uv.smart_project(angle_limit=math.radians(58.0), island_margin=0.004, area_weight=0.0, correct_aspect=True, scale_to_bounds=True)
        bpy.ops.uv.pack_islands(margin=0.002, rotate=True)
        bmesh.update_edit_mesh(m)
        bpy.ops.object.mode_set(mode="OBJECT")

        # Partition smart_project [0,1]^2 into 4 clean non-overlapping border tiles using UV-connected islands!
        bm = bmesh.new()
        bm.from_mesh(m)
        bm.faces.ensure_lookup_table()
        uv_lay = bm.loops.layers.uv[0]

        target_faces = [f for f in bm.faces if f.material_index == 1 and not face_skin_poly[f.index]]
        # Group by shared quantized UV coordinates (actual smart-project islands, NOT full 3D hair shell!)
        uv_key_to_faces: dict[tuple[int, int], list[int]] = {}
        face_by_idx = {f.index: f for f in target_faces}
        for f in target_faces:
            for lp in f.loops:
                k = (int(round(lp[uv_lay].uv.x * 2000)), int(round(lp[uv_lay].uv.y * 2000)))
                uv_key_to_faces.setdefault(k, []).append(f.index)

        parent = {f.index: f.index for f in target_faces}
        def ufind(x):
            while parent[x] != x:
                parent[x] = parent[parent[x]]
                x = parent[x]
            return x
        def uunion(a, b):
            ra, rb = ufind(a), ufind(b)
            if ra != rb:
                parent[rb] = ra

        for flist in uv_key_to_faces.values():
            f0 = flist[0]
            for fj in flist[1:]:
                uunion(f0, fj)

        groups: dict[int, list] = {}
        for f in target_faces:
            groups.setdefault(ufind(f.index), []).append(f)

        strips = [
            (0.005, 0.170, 0.005, 0.995),  # Left strip   (0.165 x 0.990)
            (0.830, 0.995, 0.005, 0.995),  # Right strip  (0.165 x 0.990)
            (0.176, 0.824, 0.005, 0.150),  # Bottom strip (0.648 x 0.145)
            (0.176, 0.824, 0.890, 0.995),  # Top strip    (0.648 x 0.105)
        ]
        # Map each UV island cleanly into the best-matching strip by sorting largest first + allowing 90-deg rotate
        island_infos = []
        for comp in groups.values():
            us = [lp[uv_lay].uv.x for cf in comp for lp in cf.loops]
            vs_uv = [lp[uv_lay].uv.y for cf in comp for lp in cf.loops]
            u0, u1 = min(us), max(us)
            v0, v1 = min(vs_uv), max(vs_uv)
            du = max(1e-5, u1 - u0)
            dv = max(1e-5, v1 - v0)
            island_infos.append((du * dv, comp, u0, v0, du, dv))
        island_infos.sort(key=lambda x: x[0], reverse=True)
        total_uv_area = sum(x[0] for x in island_infos)
        total_strip_uv = sum((x1 - x0) * (y1 - y0) for (x0, x1, y0, y1) in strips)

        pad = 0.0015
        def try_pack(k_scale: float, apply: bool = False) -> bool:
            states = [[x0 + pad, y0 + pad, 0.0] for (x0, x1, y0, y1) in strips]
            for _, comp, u0, v0, du, dv in island_infos:
                iw_orig = du * k_scale
                ih_orig = dv * k_scale
                placed = False
                # Try both unrotated and 90-deg rotated orientation
                orients = [(False, iw_orig, ih_orig), (True, ih_orig, iw_orig)]
                for rot, iw, ih in orients:
                    if placed:
                        break
                    # Sort strips favoring tight fit & fuller strips balanced
                    order = [0, 1, 2, 3] if ih >= iw else [2, 3, 0, 1]
                    for si in order:
                        sx0, sx1, sy0, sy1 = strips[si]
                        cx_s, cy_s, sh_s = states[si]
                        if iw > (sx1 - sx0 - 2 * pad) or ih > (sy1 - sy0 - 2 * pad):
                            continue
                        if cx_s + iw <= sx1 - pad and cy_s + ih <= sy1 - pad:
                            px_s, py_s = cx_s, cy_s
                            states[si][0] = cx_s + iw + pad
                            states[si][2] = max(sh_s, ih)
                            placed = True
                        elif cy_s + sh_s + pad + ih <= sy1 - pad:
                            px_s = sx0 + pad
                            py_s = cy_s + sh_s + pad
                            states[si][0] = px_s + iw + pad
                            states[si][1] = py_s
                            states[si][2] = ih
                            placed = True
                        if placed:
                            if apply:
                                for cf in comp:
                                    for lp in cf.loops:
                                        lu = (lp[uv_lay].uv.x - u0) * k_scale
                                        lv = (lp[uv_lay].uv.y - v0) * k_scale
                                        if rot:
                                            lp[uv_lay].uv.x = px_s + lv
                                            lp[uv_lay].uv.y = py_s + (iw_orig - lu)
                                        else:
                                            lp[uv_lay].uv.x = px_s + lu
                                            lp[uv_lay].uv.y = py_s + lv
                            break
                if not placed:
                    return False
            return True

        est = math.sqrt(total_strip_uv / max(1e-8, total_uv_area)) * 0.90
        lo_s, hi_s = est * 0.08, est * 1.45
        best_s = lo_s
        for _ in range(18):
            mid = 0.5 * (lo_s + hi_s)
            if try_pack(mid, apply=False):
                best_s = mid
                lo_s = mid
            else:
                hi_s = mid
        try_pack(best_s, apply=True)
        print(f"[PREPARE] Packed {len(island_infos)} UV-connected hair/back islands with scale={best_s:.3f}")
        bm.to_mesh(m)
        bm.free()
        m.update()

    # Check UV fill % of Slot 1 at 512 quick raster
    v512, _, _, _, _, _ = rasterize_uv_bary_maps(me, slot_idx=1, res=512)
    uv_fill_pct = float(v512.mean() * 100.0)
    print(f"[PREPARE] Slot 1 UV0 fill: {uv_fill_pct:.1f}% (target ~70-85%)")

    # ------------------------------------------------------------------
    # Bake original body-atlas diffuse onto the new 2048x2048 Face UV0!
    # Bake on a standalone Slot-1-only duplicate mesh to avoid any circular dependency with Slot 0!
    # ------------------------------------------------------------------
    orig_bake_path = os.path.join(work_dir, f"{stem}_orig_face_bake.png")
    print("[PREPARE] Baking original body-atlas diffuse onto new 2048x2048 Face UV...")
    sc = setup_cycles(samples=4)
    bake_img = bpy.data.images.new(f"{stem}_OrigFaceBake", width=2048, height=2048, alpha=False)
    body_img = bpy.data.images.load(body_tex_path, check_existing=True)

    tmp_mat = bpy.data.materials.new("_TmpOrigBakeMat")
    tmp_mat.use_nodes = True
    nt = tmp_mat.node_tree
    nt.nodes.clear()
    n_out = nt.nodes.new("ShaderNodeOutputMaterial")
    n_em = nt.nodes.new("ShaderNodeEmission")
    n_tex = nt.nodes.new("ShaderNodeTexImage")
    n_tex.image = body_img
    n_uv = nt.nodes.new("ShaderNodeUVMap")
    n_uv.uv_map = "_OrigBakeUV"
    n_target = nt.nodes.new("ShaderNodeTexImage")
    n_target.image = bake_img
    nt.links.new(n_uv.outputs["UV"], n_tex.inputs["Vector"])
    nt.links.new(n_tex.outputs["Color"], n_em.inputs["Color"])
    nt.links.new(n_em.outputs["Emission"], n_out.inputs["Surface"])
    nt.nodes.active = n_target

    # Build temporary Slot-1-only object
    bake_mesh = m.copy()
    bm_b = bmesh.new()
    bm_b.from_mesh(bake_mesh)
    del_faces = [f for f in bm_b.faces if f.material_index != 1]
    if del_faces:
        bmesh.ops.delete(bm_b, geom=del_faces, context="FACES")
    for f in bm_b.faces:
        f.material_index = 0
    bm_b.to_mesh(bake_mesh)
    bm_b.free()
    bake_mesh.materials.clear()
    bake_mesh.materials.append(tmp_mat)
    bake_mesh.uv_layers[0].active = True
    bake_obj = bpy.data.objects.new("_TmpOrigBakeObj", bake_mesh)
    bake_obj.matrix_world = me.matrix_world.copy()
    bpy.context.scene.collection.objects.link(bake_obj)

    bpy.ops.object.select_all(action="DESELECT")
    bake_obj.select_set(True)
    bpy.context.view_layer.objects.active = bake_obj
    bpy.ops.object.bake(type="EMIT", use_selected_to_active=False, margin=16, use_clear=True)
    bake_img.filepath_raw = orig_bake_path
    bake_img.file_format = "PNG"
    bake_img.save()

    # Cleanup temp bake object, mesh, material & temp UV!
    bpy.data.objects.remove(bake_obj, do_unlink=True)
    bpy.data.meshes.remove(bake_mesh, do_unlink=True)
    bpy.data.materials.remove(tmp_mat, do_unlink=True)
    if "_OrigBakeUV" in m.uv_layers:
        m.uv_layers.remove(m.uv_layers["_OrigBakeUV"])
    saved_mat1 = m.materials[1]

    # ------------------------------------------------------------------
    # Render crisp 1024x1024 flat evenly-lit orthographic frontal guide!
    # ------------------------------------------------------------------
    ortho_path = os.path.join(work_dir, f"{stem}_ortho_front.png")
    head_cx = 0.5 * (hx_min + hx_max)
    head_cy = 0.5 * (hy_min + hy_max)
    head_cz = 0.5 * (max(z_cut - 0.02, hz_min) + hz_max)
    span_x = hx_max - hx_min
    span_z = hz_max - max(z_cut - 0.02, hz_min)
    ortho_scale = max(span_x, span_z) * 1.18

    # Temporarily display original baked diffuse (Emission + tiny diffuse shading) for crystal-clear guide!
    clear_scene_lights()
    guide_mat = bpy.data.materials.new("_TmpGuideMat")
    guide_mat.use_nodes = True
    gnt = guide_mat.node_tree
    gnt.nodes.clear()
    g_out = gnt.nodes.new("ShaderNodeOutputMaterial")
    g_em = gnt.nodes.new("ShaderNodeEmission")
    g_bsdf = gnt.nodes.new("ShaderNodeBsdfDiffuse")
    g_mix = gnt.nodes.new("ShaderNodeMixShader")
    g_mix.inputs["Fac"].default_value = 0.30
    g_tex = gnt.nodes.new("ShaderNodeTexImage")
    g_tex.image = bake_img
    gnt.links.new(g_tex.outputs["Color"], g_em.inputs["Color"])
    gnt.links.new(g_tex.outputs["Color"], g_bsdf.inputs["Color"])
    gnt.links.new(g_em.outputs["Emission"], g_mix.inputs[1])
    gnt.links.new(g_bsdf.outputs["BSDF"], g_mix.inputs[2])
    gnt.links.new(g_mix.outputs["Shader"], g_out.inputs["Surface"])

    saved_mat0 = m.materials[0]
    m.materials[1] = guide_mat
    # Hide Slot 0 body only via temp mask? No, keep neck continuous; just frame tight on head/neck!
    orig_body_mat = bpy.data.materials.new("_TmpBodyGuideMat")
    orig_body_mat.use_nodes = True
    bnt = orig_body_mat.node_tree
    bnt.nodes.clear()
    b_out = bnt.nodes.new("ShaderNodeOutputMaterial")
    b_em = bnt.nodes.new("ShaderNodeEmission")
    b_tex = bnt.nodes.new("ShaderNodeTexImage")
    b_tex.image = body_img
    bnt.links.new(b_tex.outputs["Color"], b_em.inputs["Color"])
    bnt.links.new(b_em.outputs["Emission"], b_out.inputs["Surface"])
    m.materials[0] = orig_body_mat

    world = sc.world or bpy.data.worlds.new("GuideWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.22, 0.22, 0.24, 1.0)
        bg.inputs["Strength"].default_value = 1.0
    add_studio_light("GuideKey", "AREA", (head_cx + 0.3, hy_min - 1.2, head_cz + 0.2), (head_cx, head_cy, head_cz), 28.0, (1.0, 0.99, 0.98), size=1.4)
    add_studio_light("GuideFill", "AREA", (head_cx - 0.5, hy_min - 1.0, head_cz), (head_cx, head_cy, head_cz), 22.0, (0.98, 0.98, 1.0), size=1.4)

    cam_dist = 1.8
    cam_obj = make_ortho_camera("OrthoGuideCam", (head_cx, head_cy, head_cz), ortho_scale, cam_dist=cam_dist)
    sc.camera = cam_obj
    sc.render.resolution_x = 1024
    sc.render.resolution_y = 1024
    sc.cycles.samples = 16
    sc.render.filepath = ortho_path
    bpy.ops.render.render(write_still=True)

    # Restore real materials & remove guide artifacts before saving prepared blend
    m.materials[0] = saved_mat0
    m.materials[1] = saved_mat1
    bpy.data.materials.remove(guide_mat, do_unlink=True)
    bpy.data.materials.remove(orig_body_mat, do_unlink=True)
    clear_scene_lights()

    # Save camera/geometry metadata JSON
    cam_meta = {
        "stem": stem,
        "fbx_path": fbx_path,
        "body_tex_path": body_tex_path,
        "orig_mat_name": orig_mat_name,
        "face_mat_name": face_mat_name,
        "char_type": args.char_type,
        "height_m": height,
        "bone_count": bone_count,
        "shape_keys": shape_keys_before,
        "neck_z": neck_z,
        "z_cut": z_cut,
        "neck_skin_rgb": neck_rgb,
        "face_bounds": {
            "x_min": fx_lo, "x_max": fx_hi,
            "z_min": fz_lo, "z_max": fz_hi,
            "cx": face_cx, "w": face_w, "h": face_h,
        },
        "head_bounds": {
            "x_min": hx_min, "x_max": hx_max,
            "y_min": hy_min, "y_max": hy_max,
            "z_min": hz_min, "z_max": hz_max,
        },
        "ortho_cam": {
            "center": [head_cx, head_cy, head_cz],
            "ortho_scale": ortho_scale,
            "cam_dist": cam_dist,
            "res": 1024,
        },
        "slot1_uv_fill_pct": uv_fill_pct,
        "orig_bake_path": orig_bake_path,
        "ortho_front_path": ortho_path,
        "uv0_name": orig_uv_name,
        "face_uv_rect": [f_u_min, f_u_max, f_v_min, f_v_max],
    }
    meta_path = os.path.join(work_dir, f"{stem}_cam_meta.json")
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump(cam_meta, f, indent=2)

    blend_path = os.path.join(work_dir, f"{stem}_prepared.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"[PREPARE DONE] Saved {blend_path}, {ortho_path}, {orig_bake_path}, {meta_path}")


# ---------------------------------------------------------------------------
# Portrait alignment, delighting, PBR mask synthesis
# ---------------------------------------------------------------------------

def extract_fg_mask_from_render(rgb: np.ndarray) -> np.ndarray:
    """Detect foreground head/hair mask from border background color."""
    H, W, _ = rgb.shape
    border = np.concatenate([
        rgb[:16, :, :].reshape(-1, 3),
        rgb[-16:, :, :].reshape(-1, 3),
        rgb[:, :16, :].reshape(-1, 3),
        rgb[:, -16:, :].reshape(-1, 3),
    ], axis=0)
    bg = np.median(border, axis=0)
    diff = np.linalg.norm(rgb.astype(np.float32) - bg[None, None, :], axis=2)
    mask = diff > 14.0
    return mask


def detect_skin_mask_rgb(rgb: np.ndarray) -> np.ndarray:
    r, g, b = rgb[..., 0].astype(np.float32), rgb[..., 1].astype(np.float32), rgb[..., 2].astype(np.float32)
    luma = 0.299 * r + 0.587 * g + 0.114 * b
    # Broad human skin detector across fair, olive, tan, brown, deep tones
    return (luma > 55.0) & (r > b + 12.0) & (r >= g - 4.0) & ((r - b) / np.maximum(1.0, r) > 0.12) & ((r - b) / np.maximum(1.0, r) < 0.72)


def align_portrait_to_ortho(ortho_rgb: np.ndarray, port_rgb: np.ndarray, work_dir: str, stem: str) -> tuple[np.ndarray, dict]:
    """
    Registers the generated photorealistic portrait onto the exact silhouette/head bbox
    of the orthographic guide render. Prints clear metrics and warns if drift is excessive.
    """
    H, W, _ = ortho_rgb.shape
    if port_rgb.shape[:2] != (H, W):
        port_rgb = np.array(Image.fromarray(port_rgb).resize((W, H), Image.Resampling.LANCZOS))

    fg_o = extract_fg_mask_from_render(ortho_rgb)
    fg_p = extract_fg_mask_from_render(port_rgb)

    ys_o, xs_o = np.nonzero(fg_o)
    ys_p, xs_p = np.nonzero(fg_p)
    if len(xs_o) < 500 or len(xs_p) < 500:
        raise RuntimeError("Failed to segment foreground head in ortho or portrait image.")

    # Align using head/hair silhouette bounding box + center-of-mass X for exact symmetry
    ox0, ox1, oy0, oy1 = xs_o.min(), xs_o.max(), ys_o.min(), ys_o.max()
    px0, px1, py0, py1 = xs_p.min(), xs_p.max(), ys_p.min(), ys_p.max()

    ow, oh = max(1.0, ox1 - ox0), max(1.0, oy1 - oy0)
    pw, ph = max(1.0, px1 - px0), max(1.0, py1 - py0)

    # Also compute skin-only centroids so internal facial features (eyes/nose/lips) align tightly!
    sk_o = fg_o & detect_skin_mask_rgb(ortho_rgb)
    sk_p = fg_p & detect_skin_mask_rgb(port_rgb)

    if sk_o.sum() > 200 and sk_p.sum() > 200:
        so_y, so_x = np.nonzero(sk_o)
        sp_y, sp_x = np.nonzero(sk_p)
        # Robust face skin box (use central 90% ignoring neck tip/stray ear edge)
        so_h = np.percentile(so_y, 94) - np.percentile(so_y, 4)
        sp_h = np.percentile(sp_y, 94) - np.percentile(sp_y, 4)
        so_w = np.percentile(so_x, 96) - np.percentile(so_x, 4)
        sp_w = np.percentile(sp_x, 96) - np.percentile(sp_x, 4)
        # Blend silhouette scale (45%) + face skin scale (55%) so hair volume never distorts face scale!
        sx = 0.45 * (ow / pw) + 0.55 * (so_w / max(1.0, sp_w))
        sy = 0.45 * (oh / ph) + 0.55 * (so_h / max(1.0, sp_h))
        s = 0.5 * (sx + sy)
        # Center on face skin X & blended Y
        ocx = 0.5 * (np.percentile(so_x, 5) + np.percentile(so_x, 95))
        pcx = 0.5 * (np.percentile(sp_x, 5) + np.percentile(sp_x, 95))
        ocy = 0.35 * (0.5 * (oy0 + oy1)) + 0.65 * (0.5 * (np.percentile(so_y, 5) + np.percentile(so_y, 92)))
        pcy = 0.35 * (0.5 * (py0 + py1)) + 0.65 * (0.5 * (np.percentile(sp_y, 5) + np.percentile(sp_y, 92)))
    else:
        s = 0.5 * ((ow / pw) + (oh / ph))
        ocx, ocy = 0.5 * (ox0 + ox1), 0.5 * (oy0 + oy1)
        pcx, pcy = 0.5 * (px0 + px1), 0.5 * (py0 + py1)

    dx = ocx - s * pcx
    dy = ocy - s * pcy

    # Warp portrait using inverse affine mapping
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    src_x = np.clip((xx - dx) / max(1e-4, s), 0, W - 1)
    src_y = np.clip((yy - dy) / max(1e-4, s), 0, H - 1)

    # Bilinear sample
    x0 = np.floor(src_x).astype(np.int32)
    y0 = np.floor(src_y).astype(np.int32)
    x1 = np.minimum(x0 + 1, W - 1)
    y1 = np.minimum(y0 + 1, H - 1)
    fx = (src_x - x0)[..., None]
    fy = (src_y - y0)[..., None]
    p_f = port_rgb.astype(np.float32)
    aligned = (
        p_f[y0, x0] * (1 - fx) * (1 - fy)
        + p_f[y0, x1] * fx * (1 - fy)
        + p_f[y1, x0] * (1 - fx) * fy
        + p_f[y1, x1] * fx * fy
    )
    aligned_u8 = np.clip(np.round(aligned), 0, 255).astype(np.uint8)

    fg_a = extract_fg_mask_from_render(aligned_u8)
    inter = np.logical_and(fg_o, fg_a).sum()
    union = np.logical_or(fg_o, fg_a).sum()
    iou = float(inter / max(1, union))

    metrics = {
        "scale": round(float(s), 4),
        "dx_px": round(float(dx), 2),
        "dy_px": round(float(dy), 2),
        "silhouette_iou": round(iou, 4),
    }
    print(f"[ALIGN] {stem}: scale={metrics['scale']} dx={metrics['dx_px']}px dy={metrics['dy_px']}px silhouette_iou={metrics['silhouette_iou']}")
    if abs(s - 1.0) > 0.35 or abs(dx) > W * 0.16 or abs(dy) > H * 0.16:
        print(f"[WARN] Large alignment correction on {stem}! Double-check aligned overlay.")

    # Save aligned portrait + 50/50 QA overlay
    Image.fromarray(aligned_u8).save(os.path.join(work_dir, f"{stem}_aligned_portrait.png"))
    ov = np.clip(0.5 * ortho_rgb.astype(np.float32) + 0.5 * aligned_u8.astype(np.float32), 0, 255).astype(np.uint8)
    Image.fromarray(ov).save(os.path.join(work_dir, f"{stem}_align_overlay.png"))
    return aligned_u8, metrics


def delight_and_color_match_portrait(
    port_u8: np.ndarray,
    neck_target_rgb: list[float],
    ortho_rgb: np.ndarray,
) -> np.ndarray:
    """
    Gently equalizes left/right shading gradients inside face skin and smoothly color-matches
    the lower neck collar transition to Slot 0's exact neck skin RGB.
    """
    img = port_u8.astype(np.float32)
    fg = extract_fg_mask_from_render(port_u8)
    skin = fg & detect_skin_mask_rgb(port_u8)

    if skin.sum() > 400:
        luma = 0.299 * img[..., 0] + 0.587 * img[..., 1] + 0.114 * img[..., 2]
        # Very smooth low-frequency illumination field (radius ~48px on 1024px)
        luma_valid = dilate_rgb_and_mask(luma, skin, iterations=20)
        low = np.array(Image.fromarray(np.clip(luma_valid, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=46)), dtype=np.float32)
        target_l = float(np.median(luma[skin]))
        # Gently flatten extreme shading (strength 0.55 so natural nose/cheekbone form stays rich, not flat chalk!)
        gain = np.clip((target_l / np.maximum(24.0, low)), 0.72, 1.38) ** 0.55
        # Apply ONLY on skin pixels
        sk_f = np.array(Image.fromarray((skin * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=6)), dtype=np.float32) / 255.0
        for c in range(3):
            img[..., c] = img[..., c] * (1.0 + (gain - 1.0) * sk_f)

        # Match lower neck skin gently toward Slot 0 neck collar RGB
        ys, xs = np.nonzero(skin)
        y_lo = int(np.percentile(ys, 78))
        y_hi = int(np.percentile(ys, 98))
        neck_band = skin.copy()
        neck_band[:y_lo, :] = False
        if neck_band.sum() > 60:
            cur_neck = np.median(img[neck_band], axis=0)
            tgt_neck = np.array(neck_target_rgb, dtype=np.float32)
            # Safe per-channel ratio (clamped so lighting mismatch never shifts skin neon)
            ratio = np.clip(tgt_neck / np.maximum(20.0, cur_neck), 0.78, 1.28)
            H, W, _ = img.shape
            yy = np.arange(H, dtype=np.float32)[:, None]
            ramp = smoothstep(float(y_lo - 40), float(max(y_lo + 10, y_hi)), yy) * sk_f
            # Apply strong neck match at bottom edge, soft global warmth blend (35%) across face
            global_tint = 1.0 + (ratio - 1.0) * 0.25
            for c in range(3):
                local_m = ratio[c] * ramp + global_tint[c] * (1.0 - ramp)
                img[..., c] = img[..., c] * (1.0 + (local_m - 1.0) * sk_f)

    return np.clip(img, 0, 255).astype(np.uint8)


def detect_face_feature_masks_portrait(
    port_u8: np.ndarray,
    skin_target_rgb: list[float],
    cam_meta: dict | None = None,
) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """
    Returns float32 [0..1] portrait-space masks: (skin_m, eye_m, lip_m, hair_m).
    Segments the exact hairline -> chin face oval from the skin-width profile (excluding
    shoulders/neck/hair) so eye & lip masks land dead-center across all characters.
    """
    H, W, _ = port_u8.shape
    rgb = port_u8.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    luma = 0.299 * r + 0.587 * g + 0.114 * b

    fg = extract_fg_mask_from_render(port_u8)
    raw_skin = fg & detect_skin_mask_rgb(port_u8)

    if raw_skin.sum() < 200:
        skin_m = np.ones((H, W), dtype=np.float32)
        z = np.zeros((H, W), dtype=np.float32)
        return skin_m, z, z, z

    # Measure bright skin width in the central head column [26%..74% W] to find exact hairline -> jaw -> neck
    # Exclude dark warm brown hair strands peeking through curls!
    fg_luma_med = float(np.median(luma[raw_skin]))
    bright_skin = raw_skin & (luma >= max(88.0, fg_luma_med * 0.72))
    c0, c1 = int(W * 0.26), int(W * 0.74)
    row_sw = bright_skin[:, c0:c1].sum(axis=1).astype(np.float32)
    row_sw_sm = np.convolve(row_sw, np.ones(11) / 11.0, mode="same")

    # Hairline (fy0): first row below 15% H where central solid bright skin width reaches >= 28% of column width
    col_w = float(c1 - c0)
    cand_top = np.nonzero((np.arange(H) >= int(H * 0.15)) & (row_sw_sm >= col_w * 0.28))[0]
    fy0 = float(cand_top[0]) if len(cand_top) else float(H * 0.28)

    # Peak face width (cheeks) in [fy0 + 0.08H .. fy0 + 0.34H]
    pk_lo = int(min(H - 2, fy0 + H * 0.08))
    pk_hi = int(min(H - 1, fy0 + H * 0.34))
    peak_sw = float(row_sw_sm[pk_lo:pk_hi].max()) if pk_hi > pk_lo else col_w * 0.60

    # Neck narrowest point below cheeks (search [fy0 + 0.32H .. min(H-1, fy0 + 0.56H)])
    nk_lo = int(min(H - 2, fy0 + H * 0.32))
    nk_hi = int(min(H - 1, fy0 + H * 0.56))
    if nk_hi > nk_lo + 4:
        neck_rel = int(np.argmin(row_sw_sm[nk_lo:nk_hi]))
        y_neck = float(nk_lo + neck_rel)
        # Chin sits right above the narrowest neck column (~0.95 of hairline->neck span)
        fy1 = fy0 + (y_neck - fy0) * 0.95
    else:
        fy1 = fy0 + peak_sw * 1.25
    # Safety clamp for realistic face aspect ratio
    fh = float(np.clip(fy1 - fy0, H * 0.30, H * 0.50))
    fy1 = fy0 + fh

    # Exact horizontal face center & cheek width across [ny in 0.28..0.64] using bright_skin
    mid_lo, mid_hi = int(fy0 + 0.28 * fh), int(min(H, fy0 + 0.64 * fh))
    sk_mid = bright_skin[mid_lo:mid_hi, c0:c1]
    if sk_mid.sum() > 200:
        _, xs_m = np.nonzero(sk_mid)
        fx0 = float(c0 + np.percentile(xs_m, 2))
        fx1 = float(c0 + np.percentile(xs_m, 98))
    else:
        fx0, fx1 = float(W * 0.32), float(W * 0.68)

    fcx = 0.5 * (fx0 + fx1)
    fw = max(60.0, fx1 - fx0)

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx = (xx - fcx) / (fw * 0.5)
    ny = (yy - fy0) / fh

    # 1) Hair / brow / lash / beard mask: non-skin foreground OR significantly darker than skin
    face_skin_ref = raw_skin & (ny >= 0.10) & (ny <= 0.75) & (np.abs(nx) <= 0.85)
    skin_med = float(np.median(luma[face_skin_ref if face_skin_ref.sum() > 200 else raw_skin]))
    dark_hair = fg & (luma < skin_med * 0.56)
    outside_face = fg & ((nx * nx + ((ny - 0.45) / 0.58) ** 2) > 1.22) & (~raw_skin)
    hair_raw = (dark_hair | outside_face).astype(np.float32)

    # 2) Eye mask: search STRICTLY inside upper-mid eye band [ny in 0.22..0.54]
    #    Separate upper brow peak from lower eye (iris/pupil/lash) peak!
    chroma = np.max(rgb, axis=2) - np.min(rgb, axis=2)
    # Dark pupil/lash pixels OR crisp contrast iris pixels
    eye_dark = (luma < skin_med * 0.68) & (chroma < 95.0) & fg
    # Also detect sclera (bright low-sat pixels inside eye opening!)
    eye_m = np.zeros((H, W), dtype=np.float32)
    eye_centers = []
    for (nx_lo, nx_hi) in ((-0.70, -0.14), (0.14, 0.70)):
        # Narrow strictly to true eye vertical window [0.24..0.54] -> CANNOT ever touch lips/nostrils!
        ez = (ny >= 0.24) & (ny <= 0.54) & (nx >= nx_lo) & (nx <= nx_hi) & fg
        cand = ez & eye_dark
        row_cnt = cand.sum(axis=1).astype(np.float32)
        if row_cnt.max() < 5:
            continue
        # Smooth rows lightly to cleanly separate brow band (~0.30) from eye band (~0.41)
        rc_sm = np.convolve(row_cnt, np.ones(5) / 5.0, mode="same")
        # Only look at lower eye sub-band [0.34..0.52] so we skip brows completely!
        eye_sub_y = (ny[:, 0] >= 0.34) & (ny[:, 0] <= 0.52)
        sub_rc = np.where(eye_sub_y, rc_sm, 0.0)
        if sub_rc.max() >= 4.0:
            y_peak = int(np.argmax(sub_rc))
            y_lo_e = max(0, y_peak - int(fh * 0.04))
            y_hi_e = min(H - 1, y_peak + int(fh * 0.04))
            sub_cand = cand[y_lo_e:y_hi_e + 1, :]
            cy_pts, cx_pts = np.nonzero(sub_cand)
            if len(cx_pts) > 8:
                ecx = float(np.median(cx_pts))
                ecy = float(y_lo_e + np.median(cy_pts))
                eye_centers.append((ecx, ecy))
                # Tight almond cornea + sclera opening (zero brow/cheek spill!)
                erx = fw * 0.145
                ery = fh * 0.044
                d = np.sqrt(((xx - ecx) / erx) ** 2 + ((yy - ecy) / ery) ** 2)
                e_mask = smoothstep(1.02, 0.42, d)
                eye_m = np.maximum(eye_m, e_mask)

    # 3) Lip mask: lower-mid mouth band [ny in 0.70..0.91], |nx| <= 0.42
    #    Use normalized redness ratio R/(R+G+B) minus cheek baseline + soft mouth ellipse!
    rgb_sum = np.maximum(1.0, r + g + b)
    r_norm = r / rgb_sum
    cheek_ref = raw_skin & (ny >= 0.46) & (ny <= 0.68) & (np.abs(nx) >= 0.25) & (np.abs(nx) <= 0.72)
    ref_m = cheek_ref if cheek_ref.sum() > 200 else face_skin_ref
    rn_base = float(np.median(r_norm[ref_m]))
    rg_excess = (r_norm - rn_base) * 255.0  # subtle rose lip shift ~ +3..+16
    lip_zone = (ny >= 0.70) & (ny <= 0.91) & (np.abs(nx) <= 0.44) & fg
    # Mouth parting line: horizontal dark dip inside lip_zone
    mouth_dark = (luma < skin_med * 0.72) & lip_zone
    lip_rc = mouth_dark.sum(axis=1).astype(np.float32)
    lip_m = np.zeros((H, W), dtype=np.float32)
    if lip_rc.max() >= 6:
        ly_mid = float(np.argmax(np.convolve(lip_rc, np.ones(5) / 5.0, mode="same")))
        lx_pts = np.nonzero(mouth_dark[max(0, int(ly_mid) - 10):min(H, int(ly_mid) + 11), :])[1]
        lcx = float(np.median(lx_pts)) if len(lx_pts) > 5 else fcx
        lrx = fw * 0.26
        lry = fh * 0.068
        ld = np.sqrt(((xx - lcx) / lrx) ** 2 + ((yy - ly_mid) / lry) ** 2)
        geo_lip = smoothstep(1.12, 0.55, ld)
        # Refine tightly using natural rose chroma excess so upper/lower cupid bow edges stay razor-clean!
        chroma_w = smoothstep(-0.5, 4.5, rg_excess)
        lip_m = np.clip(geo_lip * (0.45 + 0.55 * chroma_w), 0.0, 1.0)
        lip_m = np.array(Image.fromarray((lip_m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=2.5)), dtype=np.float32) / 255.0

    # Clear hair mask inside eye opening so cornea stays razor glossy!
    hair_m = np.clip(hair_raw * (1.0 - eye_m * 0.92), 0.0, 1.0)
    hair_m = np.array(Image.fromarray((hair_m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=2)), dtype=np.float32) / 255.0
    skin_m = np.clip((1.0 - np.maximum(eye_m, hair_m)) * fg.astype(np.float32), 0.0, 1.0)
    print(f"[MASK] Face oval y=[{fy0:.0f}..{fy1:.0f}] x=[{fx0:.0f}..{fx1:.0f}] eyes={[(round(x,0), round(y,0)) for x,y in eye_centers]} lip_px={(lip_m>0.3).sum()}")
    return skin_m, eye_m, lip_m, hair_m


# ---------------------------------------------------------------------------
# Finalize Stage
# ---------------------------------------------------------------------------

def cmd_finalize(args):
    work_dir = os.path.abspath(args.work_dir)
    fbx_path = os.path.abspath(args.fbx)
    portrait_path = os.path.abspath(args.portrait)
    tex_out_dir = os.path.abspath(args.tex_out_dir)
    mat_out_path = os.path.abspath(args.mat_out_path)
    stem = os.path.splitext(os.path.basename(fbx_path))[0]
    tex_prefix = args.tex_prefix or stem.lower()

    os.makedirs(tex_out_dir, exist_ok=True)
    os.makedirs(os.path.dirname(mat_out_path), exist_ok=True)

    meta_path = os.path.join(work_dir, f"{stem}_cam_meta.json")
    with open(meta_path, "r", encoding="utf-8") as f:
        cam_meta = json.load(f)

    blend_path = os.path.join(work_dir, f"{stem}_prepared.blend")
    bpy.ops.wm.open_mainfile(filepath=blend_path)
    arm, me = find_primary_armature_and_mesh()
    m = me.data

    ortho_rgb = np.array(Image.open(cam_meta["ortho_front_path"]).convert("RGB"))
    port_raw = np.array(Image.open(portrait_path).convert("RGB"))
    orig_bake_rgb = np.array(Image.open(cam_meta["orig_bake_path"]).convert("RGB"), dtype=np.float32)

    # 1) Align portrait -> exact ortho guide frame
    aligned_port, align_metrics = align_portrait_to_ortho(ortho_rgb, port_raw, work_dir, stem)

    # 2) Delight & color-match neck transition to Slot 0
    clean_port = delight_and_color_match_portrait(aligned_port, cam_meta["neck_skin_rgb"], ortho_rgb)
    Image.fromarray(clean_port).save(os.path.join(work_dir, f"{stem}_delighted_portrait.png"))

    # 3) Portrait-space anatomical masks (Skin, Eye, Lip, Hair)
    p_skin, p_eye, p_lip, p_hair = detect_face_feature_masks_portrait(clean_port, cam_meta["neck_skin_rgb"], cam_meta=cam_meta)
    # Save mask debug preview
    dbg_mask = np.stack([
        np.clip(p_skin * 255, 0, 255),
        np.clip(p_eye * 255, 0, 255),
        np.clip(p_lip * 255, 0, 255),
    ], axis=-1).astype(np.uint8)
    Image.fromarray(dbg_mask).save(os.path.join(work_dir, f"{stem}_portrait_mask_dbg.png"))

    # 4) Rasterize 2048x2048 UV maps of Slot 1 (world pos, normal, tangent, bitangent)
    RES = 2048
    print(f"[FINALIZE] Rasterizing {RES}x{RES} UV0 geometry buffers for Slot 1...")
    valid, pos_map, nrm_map, tan_map, bit_map, _ = rasterize_uv_bary_maps(me, slot_idx=1, res=RES)
    uv_fill_pct = float(valid.mean() * 100.0)
    print(f"[FINALIZE] Slot 1 UV0 fill @ {RES}: {uv_fill_pct:.1f}%")

    # 5) Visibility-checked orthographic camera projection (BVHTree prevents hair-over-cheek ghosting!)
    bvh = build_world_bvh(me)
    cx, cy, cz = cam_meta["ortho_cam"]["center"]
    ortho_scale = float(cam_meta["ortho_cam"]["ortho_scale"])
    cam_dist = float(cam_meta["ortho_cam"]["cam_dist"])
    PH, PW, _ = clean_port.shape
    cam_y = cy - cam_dist

    # Base texture starts as cleaned & gently sharpened original head bake (for back hair, behind ears, neck back)
    if orig_bake_rgb.shape[:2] != (RES, RES):
        orig_bake_rgb = np.array(Image.fromarray(orig_bake_rgb.astype(np.uint8)).resize((RES, RES), Image.Resampling.LANCZOS), dtype=np.float32)
    orig_u8 = np.clip(orig_bake_rgb, 0, 255).astype(np.uint8)
    orig_sharp = np.array(Image.fromarray(orig_u8).filter(ImageFilter.UnsharpMask(radius=1.4, percent=70, threshold=3)), dtype=np.float32)
    # Gently enrich dark back hair tone to match front hair portrait
    fg_p = extract_fg_mask_from_render(clean_port)
    hair_px_p = fg_p & (p_hair > 0.55)
    if hair_px_p.sum() > 200:
        front_hair_med = np.median(clean_port[hair_px_p], axis=0)
        orig_luma = 0.299 * orig_sharp[..., 0] + 0.587 * orig_sharp[..., 1] + 0.114 * orig_sharp[..., 2]
        oh_mask = valid & (orig_luma < 85.0)
        if oh_mask.sum() > 200:
            back_hair_med = np.median(orig_sharp[oh_mask], axis=0)
            h_ratio = np.clip(front_hair_med / np.maximum(15.0, back_hair_med), 0.72, 1.35)
            h_blend = smoothstep(100.0, 55.0, orig_luma)[..., None] * 0.45
            orig_sharp = orig_sharp * (1.0 - h_blend + h_blend * h_ratio[None, None, :])

    albedo = orig_sharp.copy()
    mask_skin = np.zeros((RES, RES), dtype=np.float32)
    mask_eye = np.zeros((RES, RES), dtype=np.float32)
    mask_lip = np.zeros((RES, RES), dtype=np.float32)
    mask_hair = np.zeros((RES, RES), dtype=np.float32)

    # Default back-of-head mask from original bake luminance (skin vs hair)
    orig_luma_all = 0.299 * orig_sharp[..., 0] + 0.587 * orig_sharp[..., 1] + 0.114 * orig_sharp[..., 2]
    back_hair_est = smoothstep(102.0, 62.0, orig_luma_all)
    mask_hair[valid] = back_hair_est[valid]
    mask_skin[valid] = 1.0 - back_hair_est[valid]

    # Sample coordinates in orthographic portrait image for every valid texel
    vy, vx = np.nonzero(valid)
    P = pos_map[vy, vx]
    N = nrm_map[vy, vx]

    # Identify hero face UV island pixels (central face box) for zero-seam projection!
    uv_yy, uv_xx = np.mgrid[0:RES, 0:RES].astype(np.float32)
    uv_u = uv_xx / float(RES - 1)
    uv_v = 1.0 - (uv_yy / float(RES - 1))
    f_rect = cam_meta.get("face_uv_rect", [0.18, 0.82, 0.16, 0.88])
    in_hero_uv = valid & (uv_u >= f_rect[0] - 0.005) & (uv_u <= f_rect[1] + 0.005) & (uv_v >= f_rect[2] - 0.005) & (uv_v <= f_rect[3] + 0.005)
    # Inner core face oval (forehead -> eyes -> cheeks -> nose -> lips -> chin): 100% portrait projection!
    in_core_uv = in_hero_uv & (uv_u >= 0.23) & (uv_u <= 0.77) & (uv_v >= 0.22) & (uv_v <= 0.84)

    u_cam = (P[:, 0] - cx) / ortho_scale + 0.5
    v_cam = (P[:, 2] - cz) / ortho_scale + 0.5
    # Allow steep eyelid/nostril/mouth creases inside front hemisphere (ny < 0.25)
    in_cam = (u_cam >= 0.002) & (u_cam <= 0.998) & (v_cam >= 0.002) & (v_cam <= 0.998) & (N[:, 1] < 0.25)

    zbuf_res = 512
    ortho_zbuf = np.full((zbuf_res, zbuf_res), 1e9, dtype=np.float32)
    ray_dir = Vector((0.0, 1.0, 0.0))
    for iy in range(zbuf_res):
        wz = cz + (0.5 - (iy + 0.5) / zbuf_res) * ortho_scale
        for ix in range(zbuf_res):
            wx = cx + ((ix + 0.5) / zbuf_res - 0.5) * ortho_scale
            hit, _, _, dist = bvh.ray_cast(Vector((wx, cam_y, wz)), ray_dir, 5.0)
            if hit is not None:
                ortho_zbuf[iy, ix] = dist

    # Conservative 5x5 max-depth dilation eliminates ALL self-occlusion holes in sockets/nostrils/mouth corners
    z_pad = np.pad(ortho_zbuf, 2, mode="edge")
    z_max5 = np.maximum.reduce([
        z_pad[dy:dy + zbuf_res, dx:dx + zbuf_res]
        for dy in range(5) for dx in range(5)
    ])

    idx_in = np.nonzero(in_cam)[0]
    pu = u_cam[idx_in]
    pv = v_cam[idx_in]
    zx = np.clip((pu * (zbuf_res - 1)).astype(np.int32), 0, zbuf_res - 1)
    zy = np.clip(((1.0 - pv) * (zbuf_res - 1)).astype(np.int32), 0, zbuf_res - 1)
    tex_dist = P[idx_in, 1] - cam_y
    z_front = z_max5[zy, zx]
    ry_in, rx_in = vy[idx_in], vx[idx_in]
    core_flag = in_core_uv[ry_in, rx_in]

    # Generous smooth continuous visibility weight (zero hard binary cutoff inside face!)
    # Outside core face: reject genuine outer hair occlusion > 4.5cm (ramped smoothly over 2.2cm)
    # Inside core face: ultra-generous 6.5cm tolerance so under-eye, nostril wing & mouth corner stay 100% seamless!
    depth_tol = np.where(core_flag, 0.068, 0.048)
    vis_w = np.clip((depth_tol - (tex_dist - z_front)) / 0.022, 0.0, 1.0)
    ndot = -N[idx_in, 1]
    # Inside core face oval, keep full weight across steep nostril/eyelid folds (ndot >= -0.15)
    norm_w_outer = smoothstep(-0.10, 0.34, ndot)
    norm_w_core = smoothstep(-0.22, 0.08, ndot)
    face_w = np.where(core_flag, np.maximum(norm_w_core * vis_w, 0.96 * smoothstep(-0.20, 0.02, ndot)), norm_w_outer * vis_w)

    # Bilinear sample aligned delighted portrait + masks
    sx = np.clip(pu * (PW - 1), 0.0, PW - 1.001)
    sy = np.clip((1.0 - pv) * (PH - 1), 0.0, PH - 1.001)
    x0 = np.floor(sx).astype(np.int32)
    y0 = np.floor(sy).astype(np.int32)
    x1 = x0 + 1
    y1 = y0 + 1
    fx = (sx - x0)
    fy = (sy - y0)

    def bilerp(arr2d_or_3d):
        if arr2d_or_3d.ndim == 2:
            return (
                arr2d_or_3d[y0, x0] * (1 - fx) * (1 - fy)
                + arr2d_or_3d[y0, x1] * fx * (1 - fy)
                + arr2d_or_3d[y1, x0] * (1 - fx) * fy
                + arr2d_or_3d[y1, x1] * fx * fy
            )
        fxx = fx[:, None]
        fyy = fy[:, None]
        return (
            arr2d_or_3d[y0, x0] * (1 - fxx) * (1 - fyy)
            + arr2d_or_3d[y0, x1] * fxx * (1 - fyy)
            + arr2d_or_3d[y1, x0] * (1 - fxx) * fyy
            + arr2d_or_3d[y1, x1] * fxx * fyy
        )

    sampled_rgb = bilerp(clean_port.astype(np.float32))
    sampled_fg = bilerp(fg_p.astype(np.float32))
    sampled_sk = bilerp(p_skin)
    sampled_ey = bilerp(p_eye)
    sampled_lp = bilerp(p_lip)
    sampled_hr = bilerp(p_hair)

    # Gate out background pixels so zero grey studio backdrop ever bleeds onto hair/ears
    w_raw = face_w * smoothstep(0.35, 0.85, sampled_fg)

    # Hair-bleed guard: outside core face oval, prevent bright skin portrait pixels from painting onto dark curls!
    orig_l_in = orig_luma_all[ry_in, rx_in]
    hair_curl_conflict = (~core_flag) & (orig_l_in < 95.0) & (sampled_sk > 0.40) & (sampled_hr < 0.55)
    w_raw = np.where(hair_curl_conflict, w_raw * smoothstep(48.0, 102.0, orig_l_in), w_raw)

    # Build full 2D UV-space blend weight map and Gaussian-feather (sigma ~ 18px) for silky invisible transitions!
    w_map = np.zeros((RES, RES), dtype=np.float32)
    w_map[ry_in, rx_in] = w_raw
    w_blur = np.array(
        Image.fromarray(np.clip(w_map * 255.0, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=16)),
        dtype=np.float32,
    ) / 255.0
    # Keep 100% razor-clean weight inside core face while feathering hairline, temples, ears & jaw softly!
    w_final_map = np.where(in_core_uv, np.maximum(w_map, w_blur), w_blur)
    w = np.clip(w_final_map[ry_in, rx_in], 0.0, 1.0)

    w3 = w[:, None]
    albedo[ry_in, rx_in] = albedo[ry_in, rx_in] * (1.0 - w3) + sampled_rgb * w3
    mask_skin[ry_in, rx_in] = mask_skin[ry_in, rx_in] * (1.0 - w) + sampled_sk * w
    mask_eye[ry_in, rx_in] = mask_eye[ry_in, rx_in] * (1.0 - w) + sampled_ey * w
    mask_lip[ry_in, rx_in] = mask_lip[ry_in, rx_in] * (1.0 - w) + sampled_lp * w
    mask_hair[ry_in, rx_in] = mask_hair[ry_in, rx_in] * (1.0 - w) + sampled_hr * w

    # Invisible Neck-to-Slot-0 cross-fade: smooth vertical ramp across bottom ~20% of neck (z_cut -> z_cut + 0.058m)
    # blends projected portrait RGB directly into EXACT original Slot 0 skin RGB per texel (`orig_sharp`)!
    z_cut = float(cam_meta["z_cut"])
    tgt_neck = np.array(cam_meta["neck_skin_rgb"], dtype=np.float32)
    neck_ramp = (1.0 - smoothstep(z_cut + 0.004, z_cut + 0.058, P[:, 2])) * (1.0 - mask_hair[vy, vx])
    # Cross-fade toward original exact neck texture (plus 25% median Slot 0 warmth anchor so zero hue step!)
    orig_neck_target = 0.72 * orig_sharp[vy, vx] + 0.28 * tgt_neck[None, :]
    nr3 = (neck_ramp ** 1.15)[:, None]
    albedo[vy, vx] = albedo[vy, vx] * (1.0 - nr3) + orig_neck_target * nr3

    # Dilate gutters (28 px) for clean mipmapping
    albedo_dil = dilate_rgb_and_mask(albedo, valid, iterations=28)
    mask_skin = dilate_rgb_and_mask(mask_skin, valid, iterations=18)
    mask_eye = dilate_rgb_and_mask(mask_eye, valid, iterations=12)
    mask_lip = dilate_rgb_and_mask(mask_lip, valid, iterations=12)
    mask_hair = dilate_rgb_and_mask(mask_hair, valid, iterations=18)

    # 6) Synthesize CLEAN OpenGL tangent-space Normal Map (zero craters, zero old noisy normal, clean borders!)
    alb_luma = (0.299 * albedo_dil[..., 0] + 0.587 * albedo_dil[..., 1] + 0.114 * albedo_dil[..., 2]) / 255.0
    alb_blur = np.array(Image.fromarray(np.clip(alb_luma * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=14)), dtype=np.float32) / 255.0
    detail_hp = np.clip((alb_luma - alb_blur), -0.18, 0.18)

    # Erode valid slightly so UV island edges NEVER produce fake tangent-space normal spikes
    v_erode = valid.copy()
    for _ in range(2):
        vp = np.pad(v_erode, 1, mode="constant", constant_values=False)
        v_erode = vp[:-2, 1:-1] & vp[2:, 1:-1] & vp[1:-1, :-2] & vp[1:-1, 2:] & v_erode

    # Subtle fine dermal grain only on skin (NOT eyes, NOT craters!)
    rng = np.random.default_rng(1337)
    fine_noise = rng.normal(0.0, 1.0, (RES, RES)).astype(np.float32)
    fine_smooth = np.array(Image.fromarray(np.clip(fine_noise * 30 + 128, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=1.1)), dtype=np.float32) / 255.0 - 0.5

    hp_w = (0.22 * mask_skin * (1.0 - mask_eye) + 0.38 * mask_lip + 0.90 * mask_hair + 0.04 * mask_eye) * v_erode.astype(np.float32)
    h_field = detail_hp * hp_w + fine_smooth * (0.042 * mask_skin * (1.0 - mask_eye) * (1.0 - mask_hair) * v_erode.astype(np.float32))

    dH_dx = (np.roll(h_field, -1, axis=1) - np.roll(h_field, 1, axis=1)) * 0.5 * 3.5
    dH_dy = -(np.roll(h_field, -1, axis=0) - np.roll(h_field, 1, axis=0)) * 0.5 * 3.5
    nx_t = -dH_dx
    ny_t = -dH_dy
    nz_t = np.ones_like(h_field)
    inv_l = 1.0 / np.sqrt(nx_t * nx_t + ny_t * ny_t + nz_t * nz_t)
    normal_rgb = np.stack([
        np.clip(np.round(nx_t * inv_l * 127.0 + 128.0), 0, 255),
        np.clip(np.round(ny_t * inv_l * 127.0 + 128.0), 0, 255),
        np.clip(np.round(nz_t * inv_l * 127.0 + 128.0), 0, 255),
    ], axis=-1).astype(np.uint8)
    # Flatten normal cleanly in empty gutters
    normal_rgb[~valid] = (128, 128, 255)

    # 7) Synthesize Metallic/Smoothness Map (R=Metallic, A=Smoothness)
    # Smoothness: cornea=0.96, lips=0.66, T-zone skin=0.47, cheeks/neck=0.38, brows/hair=0.22
    smooth_map = np.full((RES, RES), 0.38, dtype=np.float32)
    # Slight T-zone shine on forehead/nose bridge
    tzone_w = np.clip(1.0 - (np.abs(pos_map[..., 0] - cam_meta["face_bounds"]["cx"]) / 0.042), 0.0, 1.0)
    tzone_w *= smoothstep(cam_meta["face_bounds"]["z_min"] + 0.06, cam_meta["face_bounds"]["z_max"] - 0.02, pos_map[..., 2])
    smooth_map = 0.38 + 0.09 * tzone_w * mask_skin
    smooth_map = smooth_map * (1.0 - mask_lip) + np.maximum(smooth_map, 0.66) * mask_lip
    smooth_map = smooth_map * (1.0 - mask_hair) + 0.22 * mask_hair
    smooth_map = smooth_map * (1.0 - mask_eye) + 0.96 * mask_eye
    smooth_map = np.clip(smooth_map, 0.12, 0.98)

    metal_map = np.zeros((RES, RES), dtype=np.float32)
    if args.metallic_mask_mode == "gold_bindi":
        # Bright gold ornament pixels inside upper-center forehead
        r_a, g_a, b_a = albedo_dil[..., 0], albedo_dil[..., 1], albedo_dil[..., 2]
        gold = (r_a > 170) & (g_a > 130) & (b_a < 110) & ((r_a - b_a) > 70)
        metal_map[gold] = 0.88
        smooth_map[gold] = 0.82
    elif args.metallic_mask_mode == "mask_trim":
        r_a, g_a, b_a = albedo_dil[..., 0], albedo_dil[..., 1], albedo_dil[..., 2]
        gold = (r_a > 165) & (g_a > 135) & ((r_a - b_a) > 45)
        metal_map[gold] = 0.82
        smooth_map[gold] = 0.78

    mg_rgba = np.stack([
        np.clip(np.round(metal_map * 255.0), 0, 255),
        np.zeros((RES, RES)),
        np.zeros((RES, RES)),
        np.clip(np.round(smooth_map * 255.0), 0, 255),
    ], axis=-1).astype(np.uint8)

    # 8) Clean Cycles AO bake on a standalone Slot 1 copy (zero circular dependency with Slot 0!)
    print("[FINALIZE] Baking clean Cycles AO...")
    ao_img = bpy.data.images.new(f"{stem}_FaceAO", width=1024, height=1024, alpha=False)
    ao_mat = bpy.data.materials.new("_TmpAOMat")
    ao_mat.use_nodes = True
    ant = ao_mat.node_tree
    ant.nodes.clear()
    a_out = ant.nodes.new("ShaderNodeOutputMaterial")
    a_em = ant.nodes.new("ShaderNodeEmission")
    a_ao = ant.nodes.new("ShaderNodeAmbientOcclusion")
    a_ao.samples = 8
    a_ao.only_local = True
    a_ao.inputs["Distance"].default_value = 0.04
    a_tgt = ant.nodes.new("ShaderNodeTexImage")
    a_tgt.image = ao_img
    ant.links.new(a_ao.outputs["AO"], a_em.inputs["Color"])
    ant.links.new(a_em.outputs["Emission"], a_out.inputs["Surface"])
    ant.nodes.active = a_tgt

    ao_mesh = m.copy()
    bm_a = bmesh.new()
    bm_a.from_mesh(ao_mesh)
    del_fa = [f for f in bm_a.faces if f.material_index != 1]
    if del_fa:
        bmesh.ops.delete(bm_a, geom=del_fa, context="FACES")
    for f in bm_a.faces:
        f.material_index = 0
    bm_a.to_mesh(ao_mesh)
    bm_a.free()
    ao_mesh.materials.clear()
    ao_mesh.materials.append(ao_mat)
    ao_mesh.uv_layers[0].active = True
    ao_obj = bpy.data.objects.new("_TmpAOBakeObj", ao_mesh)
    ao_obj.matrix_world = me.matrix_world.copy()
    bpy.context.scene.collection.objects.link(ao_obj)

    sc = setup_cycles(samples=8)
    bpy.ops.object.select_all(action="DESELECT")
    ao_obj.select_set(True)
    bpy.context.view_layer.objects.active = ao_obj
    bpy.ops.object.bake(type="EMIT", margin=12, use_clear=True)
    ao_tmp_path = os.path.join(work_dir, f"{stem}_ao_raw.png")
    ao_img.filepath_raw = ao_tmp_path
    ao_img.file_format = "PNG"
    ao_img.save()

    bpy.data.objects.remove(ao_obj, do_unlink=True)
    bpy.data.meshes.remove(ao_mesh, do_unlink=True)
    bpy.data.materials.remove(ao_mat, do_unlink=True)

    ao_geo = np.array(Image.open(ao_tmp_path).convert("L").resize((RES, RES), Image.Resampling.BILINEAR), dtype=np.float32) / 255.0
    ao_geo = np.array(Image.fromarray(np.clip(ao_geo * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=10)), dtype=np.float32) / 255.0
    # Clean soft cavity occlusion from portrait luma depression (nostrils, eyelid fold, lip line, ears)
    ao_cav = np.clip(1.0 + np.minimum(0.0, detail_hp) * 1.45, 0.72, 1.0)
    # Blend heavily toward smooth cavity + tight geo AO so internal inverted scan faces never leave black blotches!
    ao_arr = 0.28 * np.clip(0.75 + 0.25 * ao_geo, 0.75, 1.0) + 0.72 * ao_cav
    ao_arr = np.clip(ao_arr, 0.76, 1.0)
    # Keep eyes luminous and clean!
    ao_arr = ao_arr * (1.0 - mask_eye * 0.92) + 0.99 * (mask_eye * 0.92)
    ao_arr[~valid] = 1.0
    ao_u8 = np.clip(np.round(ao_arr * 255.0), 0, 255).astype(np.uint8)
    ao_rgb = np.stack([ao_u8, ao_u8, ao_u8], axis=-1)

    # 9) Face Feature Mask RGBA (R=Skin, G=Eye, B=Lip, A=Hair)
    mask_rgba = np.stack([
        np.clip(np.round(mask_skin * 255.0), 0, 255),
        np.clip(np.round(mask_eye * 255.0), 0, 255),
        np.clip(np.round(mask_lip * 255.0), 0, 255),
        np.clip(np.round(mask_hair * 255.0), 0, 255),
    ], axis=-1).astype(np.uint8)

    # Save all 5 dedicated 2048x2048 PBR maps!
    alb_path = os.path.join(tex_out_dir, f"{tex_prefix}_face_albedo.png")
    nrm_path = os.path.join(tex_out_dir, f"{tex_prefix}_face_normal.png")
    mg_path = os.path.join(tex_out_dir, f"{tex_prefix}_face_metallic_smoothness.png")
    occ_path = os.path.join(tex_out_dir, f"{tex_prefix}_face_occlusion.png")
    msk_path = os.path.join(tex_out_dir, f"{tex_prefix}_face_mask.png")

    Image.fromarray(np.clip(albedo_dil, 0, 255).astype(np.uint8), mode="RGB").save(alb_path, optimize=True)
    Image.fromarray(normal_rgb, mode="RGB").save(nrm_path, optimize=True)
    Image.fromarray(mg_rgba, mode="RGBA").save(mg_path, optimize=True)
    Image.fromarray(ao_rgb, mode="RGB").save(occ_path, optimize=True)
    Image.fromarray(mask_rgba, mode="RGBA").save(msk_path, optimize=True)
    print(f"[FINALIZE] Saved 5x 2048x2048 PBR maps to {tex_out_dir}")

    # 10) Create Unity `.meta` files & `Mat_<Stem>_Face.mat` + append Slot 1 mapping to `<Stem>.fbx.meta`
    assets_root = os.path.join(REPO_ROOT, "Game/Assets")
    guids = collect_existing_guids(assets_root)
    rel_tex = os.path.relpath(tex_out_dir, REPO_ROOT).replace("\\", "/")
    rel_mat = os.path.relpath(mat_out_path, REPO_ROOT).replace("\\", "/")

    alb_guid = alloc_guid(f"tex:{rel_tex}/{tex_prefix}_face_albedo.png", guids, alb_path + ".meta")
    nrm_guid = alloc_guid(f"tex:{rel_tex}/{tex_prefix}_face_normal.png", guids, nrm_path + ".meta")
    mg_guid = alloc_guid(f"tex:{rel_tex}/{tex_prefix}_face_metallic_smoothness.png", guids, mg_path + ".meta")
    occ_guid = alloc_guid(f"tex:{rel_tex}/{tex_prefix}_face_occlusion.png", guids, occ_path + ".meta")
    msk_guid = alloc_guid(f"tex:{rel_tex}/{tex_prefix}_face_mask.png", guids, msk_path + ".meta")
    mat_guid = alloc_guid(f"mat:{rel_mat}", guids, mat_out_path + ".meta")

    write_texture_meta(alb_path + ".meta", alb_guid, is_normal=False, is_srgb=True, max_size=2048)
    write_texture_meta(nrm_path + ".meta", nrm_guid, is_normal=True, is_srgb=False, max_size=2048)
    write_texture_meta(mg_path + ".meta", mg_guid, is_normal=False, is_srgb=False, max_size=2048)
    write_texture_meta(occ_path + ".meta", occ_guid, is_normal=False, is_srgb=False, max_size=2048)
    write_texture_meta(msk_path + ".meta", msk_guid, is_normal=False, is_srgb=False, max_size=2048)

    detail_guid = read_meta_guid(SHARED_DETAIL_NORMAL_PATH + ".meta") or SHARED_DETAIL_NORMAL_GUID
    face_mat_name = cam_meta["face_mat_name"]
    write_face_material_yaml(
        mat_out_path, face_mat_name,
        alb_guid, nrm_guid, mg_guid, occ_guid, msk_guid, detail_guid,
        metallic_scale=1.0 if args.metallic_mask_mode != "none" else 0.0,
    )
    write_mat_meta(mat_out_path + ".meta", mat_guid)
    append_fbx_meta_material_mapping(fbx_path + ".meta", face_mat_name, mat_guid)
    print(f"[FINALIZE] Material {face_mat_name} guid={mat_guid} mapped in {os.path.basename(fbx_path)}.meta")

    # 10.5) Smooth Slot 1 custom split normals (6-pass Laplacian vertex normal smoothing, collar ring locked!)
    #       Eliminates ALL faceted low-poly / AI-scan normal creases on forehead, under-eyes, nose, lips & hair curls
    #       with ZERO vertex drift and ZERO shape-key delta drift! Exports directly into Unity (normalImportMode: 0).
    if "sharp_edge" in m.attributes:
        m.attributes.remove(m.attributes["sharp_edge"])
    if "sharp_face" in m.attributes:
        m.attributes.remove(m.attributes["sharp_face"])
    n_v_all = len(m.vertices)
    m.polygons.foreach_set("use_smooth", np.ones(len(m.polygons), dtype=bool))
    m.update()
    vn_raw = np.empty(n_v_all * 3, dtype=np.float32)
    m.vertices.foreach_get("normal", vn_raw)
    vn_s = vn_raw.reshape((-1, 3)).astype(np.float64)
    edges_n = np.array([(e.vertices[0], e.vertices[1]) for e in m.edges], dtype=np.int32)
    eu_n = np.concatenate([edges_n[:, 0], edges_n[:, 1]])
    ev_n = np.concatenate([edges_n[:, 1], edges_n[:, 0]])
    deg_n = np.bincount(eu_n, minlength=n_v_all).astype(np.float64)
    inv_deg_n = 1.0 / np.maximum(1.0, deg_n)
    s1_v = np.zeros(n_v_all, dtype=bool)
    s0_v = np.zeros(n_v_all, dtype=bool)
    for p in m.polygons:
        (s1_v if p.material_index == 1 else s0_v)[list(p.vertices)] = True
    w_ns = (s1_v & (~s0_v)).astype(np.float64)[:, None]
    for _ in range(6):
        nb_n = np.zeros_like(vn_s)
        for c_i in range(3):
            nb_n[:, c_i] = np.bincount(eu_n, weights=vn_s[ev_n, c_i], minlength=n_v_all) * inv_deg_n
        vn_s = vn_s + 0.65 * w_ns * (nb_n - vn_s)
        vn_s /= np.maximum(1e-8, np.linalg.norm(vn_s, axis=1))[:, None]
    m.normals_split_custom_set_from_vertices(vn_s.tolist())
    m.update()
    print(f"[FINALIZE] Applied 6-pass smoothed custom vertex normals to {int(w_ns.sum())} Slot 1 interior verts.")

    # 11) Export updated FBX cleanly with exact AVATAR_EXPORT flags
    # Ensure exact 2 materials with original Slot 0 name and new Slot 1 name
    m.materials[0].name = cam_meta["orig_mat_name"]
    m.materials[1].name = face_mat_name
    bpy.ops.export_scene.fbx(filepath=fbx_path, **AVATAR_EXPORT)
    print(f"[FINALIZE] Exported updated FBX: {fbx_path}")

    # 12) Render crisp 512x512 front + 3/4 Cycles close-up previews!
    def build_preview_mat():
        pm = bpy.data.materials.new("_PreviewFaceMat")
        pm.use_nodes = True
        pnt = pm.node_tree
        pnt.nodes.clear()
        p_out = pnt.nodes.new("ShaderNodeOutputMaterial")
        p_bsdf = pnt.nodes.new("ShaderNodeBsdfPrincipled")
        t_alb = pnt.nodes.new("ShaderNodeTexImage")
        t_alb.image = bpy.data.images.load(alb_path, check_existing=False)
        t_nrm = pnt.nodes.new("ShaderNodeTexImage")
        t_nrm.image = bpy.data.images.load(nrm_path, check_existing=False)
        t_nrm.image.colorspace_settings.name = "Non-Color"
        n_nmap = pnt.nodes.new("ShaderNodeNormalMap")
        n_nmap.inputs["Strength"].default_value = 0.65
        t_mg = pnt.nodes.new("ShaderNodeTexImage")
        t_mg.image = bpy.data.images.load(mg_path, check_existing=False)
        t_mg.image.colorspace_settings.name = "Non-Color"
        t_msk = pnt.nodes.new("ShaderNodeTexImage")
        t_msk.image = bpy.data.images.load(msk_path, check_existing=False)
        t_msk.image.colorspace_settings.name = "Non-Color"
        n_sep = pnt.nodes.new("ShaderNodeSeparateColor")
        pnt.links.new(t_msk.outputs["Color"], n_sep.inputs["Color"])
        n_inv = pnt.nodes.new("ShaderNodeMath")
        n_inv.operation = "SUBTRACT"
        n_inv.inputs[0].default_value = 1.0
        n_rclamp = pnt.nodes.new("ShaderNodeMath")
        n_rclamp.operation = "MAXIMUM"
        n_rclamp.inputs[1].default_value = 0.18
        pnt.links.new(t_alb.outputs["Color"], p_bsdf.inputs["Base Color"])
        pnt.links.new(t_nrm.outputs["Color"], n_nmap.inputs["Color"])
        pnt.links.new(n_nmap.outputs["Normal"], p_bsdf.inputs["Normal"])
        pnt.links.new(t_mg.outputs["Alpha"], n_inv.inputs[1])
        pnt.links.new(n_inv.outputs["Value"], n_rclamp.inputs[0])
        pnt.links.new(n_rclamp.outputs["Value"], p_bsdf.inputs["Roughness"])
        if "Subsurface Weight" in p_bsdf.inputs:
            n_sub_m = pnt.nodes.new("ShaderNodeMath")
            n_sub_m.operation = "SUBTRACT"
            n_sub_m.inputs[0].default_value = 1.0
            n_sss_w = pnt.nodes.new("ShaderNodeMath")
            n_sss_w.operation = "MULTIPLY"
            n_sss_w.inputs[1].default_value = 0.14
            pnt.links.new(n_sep.outputs["Green"], n_sub_m.inputs[1])
            pnt.links.new(n_sub_m.outputs["Value"], n_sss_w.inputs[0])
            pnt.links.new(n_sss_w.outputs["Value"], p_bsdf.inputs["Subsurface Weight"])
        if "Coat Weight" in p_bsdf.inputs:
            n_cm = pnt.nodes.new("ShaderNodeMath")
            n_cm.operation = "MULTIPLY"
            n_cm.inputs[1].default_value = 0.60
            pnt.links.new(n_sep.outputs["Green"], n_cm.inputs[0])
            pnt.links.new(n_cm.outputs["Value"], p_bsdf.inputs["Coat Weight"])
            p_bsdf.inputs["Coat Roughness"].default_value = 0.02
        pnt.links.new(p_bsdf.outputs["BSDF"], p_out.inputs["Surface"])
        return pm

    def build_body_preview_mat():
        bm_p = bpy.data.materials.new("_PreviewBodyMat")
        bm_p.use_nodes = True
        bnt = bm_p.node_tree
        bnt.nodes.clear()
        bo = bnt.nodes.new("ShaderNodeOutputMaterial")
        bb = bnt.nodes.new("ShaderNodeBsdfPrincipled")
        bt = bnt.nodes.new("ShaderNodeTexImage")
        bt.image = bpy.data.images.load(cam_meta["body_tex_path"], check_existing=False)
        bnt.links.new(bt.outputs["Color"], bb.inputs["Base Color"])
        bb.inputs["Roughness"].default_value = 0.46
        if "Subsurface Weight" in bb.inputs:
            bb.inputs["Subsurface Weight"].default_value = 0.14
        bnt.links.new(bb.outputs["BSDF"], bo.inputs["Surface"])
        return bm_p

    m.materials[0] = build_body_preview_mat()
    m.materials[1] = build_preview_mat()

    clear_scene_lights()
    sc = setup_cycles(samples=32)
    sc.render.resolution_x = 512
    sc.render.resolution_y = 512
    world = sc.world or bpy.data.worlds.new("PrevWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.10, 0.14, 0.21, 1.0)
        bg.inputs["Strength"].default_value = 0.48

    hb = cam_meta["head_bounds"]
    tx, ty, tz = 0.5 * (hb["x_min"] + hb["x_max"]), hb["y_min"] + 0.07, 0.5 * (max(z_cut, hb["z_min"]) + hb["z_max"])
    # Studio 4-point beauty portrait lighting matching Hero3DInspectionStage (calibrated exposure + pinpoint eye catchlights!)
    add_studio_light("Key", "AREA", (tx + 0.55, ty - 0.88, tz + 0.42), (tx, ty, tz), 13.5, (1.0, 0.95, 0.90), size=0.55)
    add_studio_light("Fill", "AREA", (tx - 0.98, ty - 0.65, tz + 0.12), (tx, ty, tz), 7.5, (0.94, 0.91, 0.93), size=0.75)
    add_studio_light("Beauty", "AREA", (tx + 0.14, ty - 0.82, tz + 0.12), (tx, ty, tz), 2.8, (1.0, 0.96, 0.92), size=0.12)
    add_studio_light("Rim", "AREA", (tx - 0.50, ty + 0.75, tz + 0.35), (tx, ty, tz), 11.0, (0.42, 0.88, 1.0), size=0.55)

    after_front_path = os.path.join(work_dir, f"{stem}_after_front.png")
    after_34_path = os.path.join(work_dir, f"{stem}_after_34.png")

    cam_f = make_persp_camera("PrevFront", (tx + 0.02, ty - 0.82, tz + 0.02), (tx, ty, tz + 0.01), lens_mm=78.0)
    sc.camera = cam_f
    sc.render.filepath = after_front_path
    bpy.ops.render.render(write_still=True)

    cam_34 = make_persp_camera("Prev34", (tx + 0.36, ty - 0.74, tz + 0.04), (tx, ty, tz + 0.01), lens_mm=78.0)
    sc.camera = cam_34
    sc.render.filepath = after_34_path
    bpy.ops.render.render(write_still=True)

    # 13) Immediate re-import integrity verification on exported FBX!
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arm2, me2 = find_primary_armature_and_mesh()
    m2 = me2.data
    V2 = get_world_verts(me2)
    height2 = float(V2[:, 2].max() - V2[:, 2].min())
    bones2 = len(arm2.data.bones) if arm2 else 0
    sk2 = [kb.name for kb in m2.shape_keys.key_blocks] if m2.shape_keys else []
    uvs2 = [u.name for u in m2.uv_layers]
    cols2 = [c.name for c in m2.color_attributes]
    mats2 = [ms.name for ms in m2.materials]

    v_chk, _, _, _, _, _ = rasterize_uv_bary_maps(me2, slot_idx=1, res=512)
    uv_fill_verify = float(v_chk.mean() * 100.0)

    report = {
        "stem": stem,
        "fbx_path": fbx_path,
        "bones_before": cam_meta["bone_count"],
        "bones_after": bones2,
        "shape_keys_before": cam_meta["shape_keys"],
        "shape_keys_after": sk2,
        "height_before_m": round(cam_meta["height_m"], 5),
        "height_after_m": round(height2, 5),
        "height_diff_mm": round((height2 - cam_meta["height_m"]) * 1000.0, 2),
        "uv_layers_after": uvs2,
        "color_attrs_after": cols2,
        "materials_after": mats2,
        "slot1_uv_fill_pct": round(uv_fill_verify, 2),
        "align_metrics": align_metrics,
        "guids": {
            "albedo": alb_guid,
            "normal": nrm_guid,
            "metallic_smoothness": mg_guid,
            "occlusion": occ_guid,
            "face_mask": msk_guid,
            "material": mat_guid,
            "detail_normal": detail_guid,
        },
        "after_front": after_front_path,
        "after_34": after_34_path,
    }
    report_path = os.path.join(work_dir, f"{stem}_verify_report.json")
    with open(report_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2)
    print("[VERIFY REPORT]", json.dumps(report, indent=2))


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    p = argparse.ArgumentParser(description="Planet Discover AAA Face Upgrade Pipeline")
    p.add_argument("--mode", required=True, choices=["prepare", "finalize"])
    p.add_argument("--fbx", required=True)
    p.add_argument("--work-dir", required=True)
    p.add_argument("--char-type", default="avatar", choices=["avatar", "hero", "legendary", "class"])
    p.add_argument("--body-tex", default=None)
    p.add_argument("--neck-cut-frac", type=float, default=0.135)
    p.add_argument("--portrait", default=None)
    p.add_argument("--tex-out-dir", default=None)
    p.add_argument("--mat-out-path", default=None)
    p.add_argument("--tex-prefix", default=None)
    p.add_argument("--emission-out", default=None)
    p.add_argument("--metallic-mask-mode", default="none", choices=["none", "gold_bindi", "mask_trim"])
    return p.parse_args(argv)


if __name__ == "__main__":
    args = parse_args()
    if args.mode == "prepare":
        cmd_prepare(args)
    else:
        for req in ("portrait", "tex_out_dir", "mat_out_path"):
            if not getattr(args, req):
                raise SystemExit(f"--{req.replace('_', '-')} is required for --mode finalize")
        cmd_finalize(args)
