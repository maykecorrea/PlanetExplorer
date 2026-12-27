#!/usr/bin/env python3
"""
Clean, repair, and verify all 16 Khar-Dun monster FBXs in 3 groups:
  - Group 3A (10 previously VDB-repaired): surgical in-place clean (strip hollow
    inner VDB shells & confetti < 30 faces, remove_doubles(1e-5), outward normals,
    rename material slot to exact Mat_<stem> with ZERO .001 suffix, preserve UVs,
    textures, armature, bones, all actions, and .fbx.meta GUID).
  - Group 3B (4 shredded legacy): back up to /tmp/khardun_group3b_backup, run VDB v5
    reconstruction (inner-shell stripping + speck removal + zero .001 + 20k-24k tris),
    smart UV unwrap, rebake 1024 PBR PNGs (+ emissive rebake/synthesis + MS synthesis
    when absent), wire native URP/Lit Mat_<stem>.mat (unique GUID), and update
    externalObjects in .fbx.meta preserving FBX GUID.
  - Group 3C (2 merely unwelded): lossless remove_doubles(5e-4) + strip specks < 5
    faces + recalc_face_normals + outward normals + smooth shading, preserving 100%
    UVs, textures, materials, bones, and actions.

Run via:
  blender --background --python Game/BlenderSource/Scripts/clean_khardun_monsters_all16.py
  blender --background --python Game/BlenderSource/Scripts/clean_khardun_monsters_all16.py -- --groups 3a 3c
  blender --background --python Game/BlenderSource/Scripts/clean_khardun_monsters_all16.py -- --only monster_olho_cosmico
"""

import argparse
import hashlib
import json
import os
import re
import shutil
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image
from scipy.spatial import cKDTree

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import repair_shredded_khardun_monsters_aaa as v5

REPO_ROOT = v5.REPO_ROOT
ASSETS_DIR = v5.ASSETS_DIR
MODELS_DIR = v5.MODELS_DIR
TEXTURES_DIR = v5.TEXTURES_DIR
MATERIALS_DIR = v5.MATERIALS_DIR
BACKUP_3B_DIR = "/tmp/khardun_group3b_backup"
BACKUP_3C_DIR = "/tmp/khardun_group3c_backup"
URP_LIT_SHADER_GUID = v5.URP_LIT_SHADER_GUID
URP_ASSET_VERSION_GUID = v5.URP_ASSET_VERSION_GUID
RE_GUID = v5.RE_GUID

GROUP_3A = list(v5.ALL_SHREDDED_MONSTERS)
GROUP_3B = [
    "cavern_stone_monster",
    "monster_besta_crosta",
    "monster_devorador_crosta",
    "monster_olho_cosmico",
]
GROUP_3C = [
    "boss_colosso_subterraneo",
    "monster_colosso_pedra_general",
]

CFG_3B = {
    "cavern_stone_monster": dict(
        target_tris=22000, min_voxel=0.0028, voxel_mul=1.08, rad_mul=2.05,
        rad_min=1.55, rad_max=3.40, snap_w=0.72, adaptivity=0.02, threshold=0.23,
        em_suffix="_emission.png", em_color=(1.5, 3.0, 3.4), em_synth=False,
        ms_mode="stone_cyan",
    ),
    "monster_besta_crosta": dict(
        target_tris=22000, min_voxel=0.0026, voxel_mul=1.12, rad_mul=2.15,
        rad_min=1.60, rad_max=3.60, snap_w=0.70, adaptivity=0.02, threshold=0.23,
        em_suffix="_emission.png", em_color=(2.2, 1.3, 0.7), em_synth=True,
        ms_mode="basalt_magma",
    ),
    "monster_devorador_crosta": dict(
        target_tris=22000, min_voxel=0.0026, voxel_mul=1.12, rad_mul=2.15,
        rad_min=1.60, rad_max=3.60, snap_w=0.70, adaptivity=0.02, threshold=0.23,
        em_suffix=None, em_color=(0.0, 0.0, 0.0), em_synth=False,
        ms_mode="slate_crystal",
    ),
    "monster_olho_cosmico": dict(
        target_tris=22000, min_voxel=0.0022, voxel_mul=1.05, rad_mul=1.90,
        rad_min=1.40, rad_max=3.10, snap_w=0.78, adaptivity=0.015, threshold=0.22,
        em_suffix="_emissive.png", em_color=(1.8, 1.4, 1.1), em_synth=False,
        ms_mode="existing",
    ),
}


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--groups", nargs="*", default=["3a", "3b", "3c"], help="Groups to run: 3a 3b 3c")
    p.add_argument("--only", nargs="*", default=None, help="Specific monster stems")
    p.add_argument("--skip-render", action="store_true", help="Skip 4x4 contact sheet render")
    return p.parse_args(argv)


def collect_all_guids():
    used = set()
    for root, _, files in os.walk(ASSETS_DIR):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            with open(os.path.join(root, fn), errors="replace") as f:
                txt = f.read(512)
            m = RE_GUID.search(txt)
            if m:
                used.add(m.group(1))
    return used


def alloc_unique_guid(asset_path: str, used_guids: set) -> str:
    meta_path = asset_path + ".meta"
    if os.path.exists(meta_path):
        m = RE_GUID.search(open(meta_path, encoding="utf-8", errors="replace").read(512))
        if m:
            used_guids.add(m.group(1))
            return m.group(1)
    rel = os.path.relpath(asset_path, REPO_ROOT).replace("\\", "/")
    salt = 0
    while True:
        key = rel if salt == 0 else f"{rel}#{salt}"
        g = hashlib.md5(key.encode("utf-8")).hexdigest()
        if g not in used_guids:
            used_guids.add(g)
            return g
        salt += 1


def write_texture_meta_if_missing(tex_path: str, used_guids: set, is_srgb: bool = True, is_normal: bool = False):
    meta_path = tex_path + ".meta"
    if os.path.exists(meta_path):
        return alloc_unique_guid(tex_path, used_guids)
    guid = alloc_unique_guid(tex_path, used_guids)
    tex_type = 1 if is_normal else 0
    srgb_val = 0 if (is_normal or not is_srgb) else 1
    content = (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "TextureImporter:\n"
        "  internalIDToNameTable: []\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 13\n"
        "  mipmaps:\n"
        "    mipMapMode: 0\n"
        "    enableMipMap: 1\n"
        "    sRGBTexture: " + str(srgb_val) + "\n"
        "    linearTexture: 0\n"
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
        "  maxTextureSize: 1024\n"
        "  textureSettings:\n"
        "    serializedVersion: 2\n"
        "    filterMode: 1\n"
        "    aniso: 1\n"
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
        "  alphaIsTransparency: 0\n"
        "  spriteTessellationDetail: -1\n"
        "  textureType: " + str(tex_type) + "\n"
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
        "    maxTextureSize: 1024\n"
        "    resizeAlgorithm: 0\n"
        "    textureFormat: -1\n"
        "    textureCompression: 1\n"
        "    compressionQuality: 50\n"
        "    crunchedCompression: 0\n"
        "    allowsAlphaMode: 0\n"
        "    androidETC2FallbackOverride: 0\n"
        "    forceMaximumCompression: 0\n"
        "    ignoreMipmapLimit: 0\n"
        "    compressionQualitySet: 0\n"
        "    forceMaximumCompressionSet: 0\n"
        "    ignoreMipmapLimitSet: 0\n"
        "  spriteSheet:\n"
        "    serializedVersion: 2\n"
        "    sprites: []\n"
        "    outline: []\n"
        "    customData: \n"
        "    aggregates: []\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return guid


def synthesize_metallic_smoothness(alb_rgb: np.ndarray, mode: str) -> np.ndarray:
    """Synthesize clean linear URP MetallicGlossMap (R=Metallic, G=0, B=0, A=Smoothness)."""
    rgb = alb_rgb.astype(np.float32) / 255.0
    lum = 0.2126 * rgb[..., 0] + 0.7152 * rgb[..., 1] + 0.0722 * rgb[..., 2]
    sat = rgb.max(axis=2) - rgb.min(axis=2)

    if mode == "stone_cyan":
        cyan_mask = np.clip((rgb[..., 2] - rgb[..., 0] - 0.08) * 3.0, 0.0, 1.0)
        metal = np.clip(0.03 + 0.14 * cyan_mask + 0.06 * lum, 0.02, 0.28)
        smooth = np.clip(0.24 + 0.20 * lum + 0.36 * cyan_mask, 0.18, 0.78)
    elif mode == "basalt_magma":
        magma = np.clip((rgb[..., 0] - rgb[..., 2] - 0.22) * 2.5, 0.0, 1.0)
        metal = np.clip(0.04 + 0.08 * lum - 0.04 * magma, 0.02, 0.18)
        smooth = np.clip(0.22 + 0.22 * lum + 0.25 * magma, 0.16, 0.68)
    elif mode == "slate_crystal":
        crystal = np.clip((sat - 0.18) * 2.2, 0.0, 1.0)
        metal = np.clip(0.06 + 0.18 * crystal + 0.08 * lum, 0.04, 0.35)
        smooth = np.clip(0.28 + 0.26 * lum + 0.32 * crystal, 0.20, 0.80)
    else:
        metal = np.clip(0.05 + 0.10 * lum, 0.03, 0.25)
        smooth = np.clip(0.28 + 0.25 * lum, 0.20, 0.70)

    out = np.zeros((*alb_rgb.shape[:2], 4), dtype=np.uint8)
    r_u8 = np.clip(metal * 255.0, 0, 255).astype(np.uint8)
    a_u8 = np.clip(smooth * 255.0, 0, 255).astype(np.uint8)
    out[..., 0] = r_u8
    out[..., 1] = r_u8
    out[..., 2] = r_u8
    out[..., 3] = a_u8
    return out


def synthesize_magma_emission(alb_rgb: np.ndarray) -> np.ndarray:
    """Extract glowing magma veins/embers from monster_besta_crosta albedo."""
    rgb = alb_rgb.astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    hot = np.clip((r - 105.0) / 100.0, 0.0, 1.0)
    warm = np.clip((r - 1.65 * b - 18.0) / 90.0, 0.0, 1.0)
    orange = np.clip((r - 1.08 * g) / 65.0, 0.0, 1.0)
    mask = hot * warm * np.maximum(orange, 0.35)
    mask = np.power(np.clip(mask, 0.0, 1.0), 1.15)
    em = rgb * mask[..., None]
    # Push slightly warm glow so HDR _EmissionColor blooms cleanly
    em[..., 0] = np.clip(em[..., 0] * 1.15, 0.0, 255.0)
    em[..., 1] = np.clip(em[..., 1] * 0.95, 0.0, 255.0)
    em[..., 2] = np.clip(em[..., 2] * 0.70, 0.0, 255.0)
    return np.clip(em, 0, 255).astype(np.uint8)


def rebake_pbr_3b(name: str, recon_obj, orig_bvh: BVHTree, tri_verts, tri_uvs, tri_T, tri_B, tri_N, cfg: dict, res: int = 1024):
    """Rebake 1024x1024 PBR maps (+ optional emission & synthesized MS) from backup textures."""
    t0 = time.time()
    me = recon_obj.data
    me.calc_loop_triangles()

    n_v = len(me.vertices)
    P_new = np.empty(n_v * 3, dtype=np.float32)
    me.vertices.foreach_get("co", P_new)
    P_new = P_new.reshape((-1, 3))

    uv_data = me.uv_layers.active.data

    pos_buf = np.zeros((res, res, 3), dtype=np.float32)
    T_buf = np.zeros((res, res, 3), dtype=np.float32)
    B_buf = np.zeros((res, res, 3), dtype=np.float32)
    N_buf = np.zeros((res, res, 3), dtype=np.float32)
    covered = np.zeros((res, res), dtype=bool)

    for lt in me.loop_triangles:
        v0, v1, v2 = lt.vertices[0], lt.vertices[1], lt.vertices[2]
        p0, p1, p2 = P_new[v0], P_new[v1], P_new[v2]
        l0, l1, l2 = lt.loops[0], lt.loops[1], lt.loops[2]
        uv0 = np.array(uv_data[l0].uv, dtype=np.float32)
        uv1 = np.array(uv_data[l1].uv, dtype=np.float32)
        uv2 = np.array(uv_data[l2].uv, dtype=np.float32)

        x0, y0 = uv0[0] * (res - 1), (1.0 - uv0[1]) * (res - 1)
        x1, y1 = uv1[0] * (res - 1), (1.0 - uv1[1]) * (res - 1)
        x2, y2 = uv2[0] * (res - 1), (1.0 - uv2[1]) * (res - 1)

        min_x = max(0, int(np.floor(min(x0, x1, x2))))
        max_x = min(res - 1, int(np.ceil(max(x0, x1, x2))))
        min_y = max(0, int(np.floor(min(y0, y1, y2))))
        max_y = min(res - 1, int(np.ceil(max(y0, y1, y2))))
        if min_x > max_x or min_y > max_y:
            continue

        denom = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(denom) < 1e-8:
            continue
        inv_d = 1.0 / denom

        xs = np.arange(min_x, max_x + 1, dtype=np.float32)
        ys = np.arange(min_y, max_y + 1, dtype=np.float32)
        gx, gy = np.meshgrid(xs, ys)
        w0 = ((y1 - y2) * (gx - x2) + (x2 - x1) * (gy - y2)) * inv_d
        w1 = ((y2 - y0) * (gx - x2) + (x0 - x2) * (gy - y2)) * inv_d
        w2 = 1.0 - w0 - w1
        inside = (w0 >= -1e-3) & (w1 >= -1e-3) & (w2 >= -1e-3)
        t_v, b_v, n_v = v5.compute_tri_tangent_frame(p0, p1, p2, uv0, uv1, uv2)
        if not np.any(inside):
            ci_c = max(0, min(res - 1, int(round((x0 + x1 + x2) / 3.0))))
            ri_c = max(0, min(res - 1, int(round((y0 + y1 + y2) / 3.0))))
            pos_buf[ri_c, ci_c] = (p0 + p1 + p2) * (1.0 / 3.0)
            T_buf[ri_c, ci_c] = t_v
            B_buf[ri_c, ci_c] = b_v
            N_buf[ri_c, ci_c] = n_v
            covered[ri_c, ci_c] = True
            continue

        ri = gy[inside].astype(np.int32)
        ci = gx[inside].astype(np.int32)
        bw0 = w0[inside][:, None]
        bw1 = w1[inside][:, None]
        bw2 = w2[inside][:, None]
        pos_buf[ri, ci] = bw0 * p0 + bw1 * p1 + bw2 * p2
        T_buf[ri, ci] = t_v
        B_buf[ri, ci] = b_v
        N_buf[ri, ci] = n_v
        covered[ri, ci] = True

    n_cov = int(covered.sum())
    print(f"  [BAKE-3B] rasterized {n_cov}/{res*res} ({100.0*n_cov/(res*res):.1f}%) texels")

    cov_pos = pos_buf[covered]
    hit_locs = np.empty((n_cov, 3), dtype=np.float32)
    hit_fidx = np.empty(n_cov, dtype=np.int32)
    find_nearest = orig_bvh.find_nearest
    for i in range(n_cov):
        p = cov_pos[i]
        loc, _, fidx, _ = find_nearest(Vector((float(p[0]), float(p[1]), float(p[2]))))
        hit_locs[i, 0] = loc.x
        hit_locs[i, 1] = loc.y
        hit_locs[i, 2] = loc.z
        hit_fidx[i] = fidx

    hp0 = tri_verts[hit_fidx, 0, :]
    hp1 = tri_verts[hit_fidx, 1, :]
    hp2 = tri_verts[hit_fidx, 2, :]
    v0 = hp1 - hp0
    v1 = hp2 - hp0
    v2 = hit_locs - hp0
    d00 = np.sum(v0 * v0, axis=1)
    d01 = np.sum(v0 * v1, axis=1)
    d11 = np.sum(v1 * v1, axis=1)
    d20 = np.sum(v2 * v0, axis=1)
    d21 = np.sum(v2 * v1, axis=1)
    denom_b = d00 * d11 - d01 * d01
    inv_denom_b = np.where(np.abs(denom_b) > 1e-12, 1.0 / np.where(np.abs(denom_b) > 1e-12, denom_b, 1.0), 0.0)
    bw1 = np.maximum(0.0, (d11 * d20 - d01 * d21) * inv_denom_b)
    bw2 = np.maximum(0.0, (d00 * d21 - d01 * d20) * inv_denom_b)
    bw0 = np.maximum(0.0, 1.0 - bw1 - bw2)
    bsum = np.maximum(bw0 + bw1 + bw2, 1e-8)
    bw0 /= bsum
    bw1 /= bsum
    bw2 /= bsum

    huv0 = tri_uvs[hit_fidx, 0, :]
    huv1 = tri_uvs[hit_fidx, 1, :]
    huv2 = tri_uvs[hit_fidx, 2, :]
    matched_uv = bw0[:, None] * huv0 + bw1[:, None] * huv1 + bw2[:, None] * huv2

    # Albedo
    alb_orig = np.asarray(Image.open(os.path.join(BACKUP_3B_DIR, f"{name}_albedo.png")).convert("RGB"), dtype=np.float32)
    alb_new = np.zeros((res, res, 3), dtype=np.float32)
    alb_new[covered] = v5.bilinear_sample(alb_orig, matched_uv)
    alb_new = v5.dilate_buffer(alb_new, covered, iters=8)
    alb_u8 = np.clip(alb_new, 0, 255).astype(np.uint8)
    Image.fromarray(alb_u8, mode="RGB").save(os.path.join(TEXTURES_DIR, f"{name}_albedo.png"), format="PNG")

    # Metallic/Smoothness
    ms_bak_path = os.path.join(BACKUP_3B_DIR, f"{name}_metallic_smoothness.png")
    if cfg["ms_mode"] == "existing" and os.path.exists(ms_bak_path):
        ms_orig = np.asarray(Image.open(ms_bak_path).convert("RGBA"), dtype=np.float32)
        ms_new = np.zeros((res, res, 4), dtype=np.float32)
        ms_new[covered] = v5.bilinear_sample(ms_orig, matched_uv)
        ms_new = v5.dilate_buffer(ms_new, covered, iters=8)
        ms_u8 = np.clip(ms_new, 0, 255).astype(np.uint8)
    else:
        ms_u8 = synthesize_metallic_smoothness(alb_u8, cfg["ms_mode"])
    Image.fromarray(ms_u8, mode="RGBA").save(os.path.join(TEXTURES_DIR, f"{name}_metallic_smoothness.png"), format="PNG")

    # Normal (tangent space transform old TBN -> object -> new TBN)
    nrm_orig = np.asarray(Image.open(os.path.join(BACKUP_3B_DIR, f"{name}_normal.png")).convert("RGB"), dtype=np.float32)
    Tn = T_buf[covered]
    Bn = B_buf[covered]
    Nn = N_buf[covered]
    sN_src = tri_N[hit_fidx]
    flip_mask = (np.sum(sN_src * Nn, axis=1) < 0.0)[:, None]
    sN_aligned = np.where(flip_mask, -sN_src, sN_src)

    n_ts_old = (v5.bilinear_sample(nrm_orig, matched_uv) / 255.0) * 2.0 - 1.0
    n_obj = (
        tri_T[hit_fidx] * (n_ts_old[:, 0:1] * 0.65)
        + tri_B[hit_fidx] * (n_ts_old[:, 1:2] * 0.65)
        + sN_aligned * np.maximum(n_ts_old[:, 2:3], 0.25)
    )
    n_obj /= np.maximum(np.linalg.norm(n_obj, axis=1, keepdims=True), 1e-6)
    n_obj = n_obj * 0.65 + Nn * 0.35
    n_obj /= np.maximum(np.linalg.norm(n_obj, axis=1, keepdims=True), 1e-6)

    nx = np.sum(n_obj * Tn, axis=1)
    ny = np.sum(n_obj * Bn, axis=1)
    nz = np.maximum(np.sum(n_obj * Nn, axis=1), 0.45)
    nt_new = np.stack([nx, ny, nz], axis=1)
    nt_new /= np.maximum(np.linalg.norm(nt_new, axis=1, keepdims=True), 1e-6)

    nrm_new = np.zeros((res, res, 3), dtype=np.float32)
    nrm_new[:, :, 0] = 128.0
    nrm_new[:, :, 1] = 128.0
    nrm_new[:, :, 2] = 255.0
    nrm_new[covered] = (nt_new * 0.5 + 0.5) * 255.0
    nrm_new = v5.dilate_buffer(nrm_new, covered, iters=8)
    Image.fromarray(np.clip(nrm_new, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(TEXTURES_DIR, f"{name}_normal.png"), format="PNG"
    )

    # Emission (rebake existing or synthesize magma glow)
    em_suffix = cfg.get("em_suffix")
    em_written = None
    if em_suffix:
        em_bak_path = os.path.join(BACKUP_3B_DIR, f"{name}{em_suffix}")
        em_out_path = os.path.join(TEXTURES_DIR, f"{name}{em_suffix}")
        if not cfg.get("em_synth") and os.path.exists(em_bak_path):
            em_orig = np.asarray(Image.open(em_bak_path).convert("RGB"), dtype=np.float32)
            em_new = np.zeros((res, res, 3), dtype=np.float32)
            em_new[covered] = v5.bilinear_sample(em_orig, matched_uv)
            em_new = v5.dilate_buffer(em_new, covered, iters=8)
            Image.fromarray(np.clip(em_new, 0, 255).astype(np.uint8), mode="RGB").save(em_out_path, format="PNG")
            em_written = em_out_path
        elif cfg.get("em_synth"):
            em_u8 = synthesize_magma_emission(alb_u8)
            Image.fromarray(em_u8, mode="RGB").save(em_out_path, format="PNG")
            em_written = em_out_path

    print(f"  [BAKE-3B] saved 1024x1024 PBR PNGs (em={bool(em_written)}) in {time.time() - t0:.1f}s")
    return em_written


def create_urp_mat_3b_and_remap(name: str, used_guids: set, em_path: str, em_color: tuple):
    alb_path = os.path.join(TEXTURES_DIR, f"{name}_albedo.png")
    nrm_path = os.path.join(TEXTURES_DIR, f"{name}_normal.png")
    ms_path = os.path.join(TEXTURES_DIR, f"{name}_metallic_smoothness.png")

    alb_g = write_texture_meta_if_missing(alb_path, used_guids, is_srgb=True, is_normal=False)
    nrm_g = write_texture_meta_if_missing(nrm_path, used_guids, is_srgb=False, is_normal=True)
    ms_g = write_texture_meta_if_missing(ms_path, used_guids, is_srgb=False, is_normal=False)

    has_em = em_path is not None and os.path.exists(em_path)
    em_g = write_texture_meta_if_missing(em_path, used_guids, is_srgb=True, is_normal=False) if has_em else None

    mat_name = f"Mat_{name}"
    mat_path = os.path.join(MATERIALS_DIR, f"{mat_name}.mat")
    mat_meta = mat_path + ".meta"
    mat_guid = alloc_unique_guid(mat_path, used_guids)

    kw_lines = ["  - _METALLICSPECGLOSSMAP", "  - _NORMALMAP"]
    if has_em:
        kw_lines.insert(0, "  - _EMISSION")
    kw_block = "\n".join(kw_lines)

    em_tex_ref = f"{{fileID: 2800000, guid: {em_g}, type: 3}}" if has_em else "{fileID: 0}"
    er, eg, eb = em_color if has_em else (0.0, 0.0, 0.0)
    lightmap_flags = 1 if has_em else 4

    mat_yaml = (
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
        "  m_ValidKeywords:\n"
        f"{kw_block}\n"
        "  m_InvalidKeywords: []\n"
        f"  m_LightmapFlags: {lightmap_flags}\n"
        "  m_EnableInstancingVariants: 1\n"
        "  m_DoubleSidedGI: 0\n"
        "  m_CustomRenderQueue: -1\n"
        "  stringTagMap:\n"
        "    RenderType: Opaque\n"
        "  disabledShaderPasses:\n"
        "  - MOTIONVECTORS\n"
        "  m_LockedProperties: \n"
        "  m_SavedProperties:\n"
        "    serializedVersion: 3\n"
        "    m_TexEnvs:\n"
        "    - _BaseMap:\n"
        f"        m_Texture: {{fileID: 2800000, guid: {alb_g}, type: 3}}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _BumpMap:\n"
        f"        m_Texture: {{fileID: 2800000, guid: {nrm_g}, type: 3}}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _DetailAlbedoMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _DetailMask:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _DetailNormalMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _EmissionMap:\n"
        f"        m_Texture: {em_tex_ref}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _MainTex:\n"
        f"        m_Texture: {{fileID: 2800000, guid: {alb_g}, type: 3}}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _MetallicGlossMap:\n"
        f"        m_Texture: {{fileID: 2800000, guid: {ms_g}, type: 3}}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _OcclusionMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _ParallaxMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _SpecGlossMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - unity_Lightmaps:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - unity_LightmapsInd:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - unity_ShadowMasks:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    m_Ints: []\n"
        "    m_Floats:\n"
        "    - _AddPrecomputedVelocity: 0\n"
        "    - _AlphaClip: 0\n"
        "    - _AlphaToMask: 0\n"
        "    - _Blend: 0\n"
        "    - _BlendModePreserveSpecular: 1\n"
        "    - _BumpScale: 1\n"
        "    - _ClearCoatMask: 0\n"
        "    - _ClearCoatSmoothness: 0\n"
        "    - _Cull: 2\n"
        "    - _Cutoff: 0.5\n"
        "    - _DetailAlbedoMapScale: 1\n"
        "    - _DetailNormalMapScale: 1\n"
        "    - _DstBlend: 0\n"
        "    - _DstBlendAlpha: 0\n"
        "    - _EnvironmentReflections: 1\n"
        "    - _GlossMapScale: 0\n"
        "    - _Glossiness: 0\n"
        "    - _GlossyReflections: 0\n"
        "    - _Metallic: 1\n"
        "    - _OcclusionStrength: 1\n"
        "    - _Parallax: 0.005\n"
        "    - _QueueOffset: 0\n"
        "    - _ReceiveShadows: 1\n"
        "    - _Smoothness: 0.88\n"
        "    - _SmoothnessTextureChannel: 0\n"
        "    - _SpecularHighlights: 1\n"
        "    - _SrcBlend: 1\n"
        "    - _SrcBlendAlpha: 1\n"
        "    - _Surface: 0\n"
        "    - _WorkflowMode: 1\n"
        "    - _XRMotionVectorsPass: 1\n"
        "    - _ZWrite: 1\n"
        "    m_Colors:\n"
        "    - _BaseColor: {r: 1, g: 1, b: 1, a: 1}\n"
        "    - _Color: {r: 1, g: 1, b: 1, a: 1}\n"
        f"    - _EmissionColor: {{r: {er}, g: {eg}, b: {eb}, a: 1}}\n"
        "    - _SpecColor: {r: 0.19999996, g: 0.19999996, b: 0.19999996, a: 1}\n"
        "  m_BuildTextureStacks: []\n"
        "  m_AllowLocking: 1\n"
    )
    with open(mat_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(mat_yaml)
    if not os.path.exists(mat_meta):
        with open(mat_meta, "w", encoding="utf-8", newline="\n") as f:
            f.write(
                "fileFormatVersion: 2\n"
                f"guid: {mat_guid}\n"
                "NativeFormatImporter:\n"
                "  externalObjects: {}\n"
                "  mainObjectFileID: 2100000\n"
                "  userData: \n"
                "  assetBundleName: \n"
                "  assetBundleVariant: \n"
            )

    # Update externalObjects in .fbx.meta (preserve guid and everything else)
    fbx_meta = os.path.join(MODELS_DIR, f"{name}.fbx.meta")
    lines = open(fbx_meta, "r", encoding="utf-8").readlines()
    out = []
    i = 0
    replaced = False
    while i < len(lines):
        ln = lines[i]
        if not replaced and re.match(r"^  externalObjects:\s*(\{\})?\s*$", ln):
            replaced = True
            out.append("  externalObjects:\n")
            out.append("  - first:\n")
            out.append("      type: UnityEngine:Material\n")
            out.append("      assembly: UnityEngine.CoreModule\n")
            out.append(f"      name: {mat_name}\n")
            out.append(f"    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}\n")
            i += 1
            while i < len(lines) and (lines[i].startswith("  - ") or lines[i].startswith("    ")):
                i += 1
            continue
        out.append(ln)
        i += 1
    if not replaced:
        raise RuntimeError(f"Could not find externalObjects in {fbx_meta}")
    with open(fbx_meta, "w", encoding="utf-8", newline="\n") as f:
        f.writelines(out)
    print(f"  [MAT-3B] wrote {mat_name}.mat ({mat_guid}, em={has_em}) and updated {name}.fbx.meta")


def _export_fbx(fbx_out: str):
    bpy.ops.export_scene.fbx(
        filepath=fbx_out,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_NONE",
        bake_space_transform=False,
        add_leaf_bones=False,
        use_armature_deform_only=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        mesh_smooth_type="FACE",
        path_mode="AUTO",
    )


def _reset_armature_and_protect_actions(arm, strip_pipe: bool = True):
    if arm and arm.animation_data:
        arm.animation_data.action = None
    if arm:
        for pb in arm.pose.bones:
            pb.matrix_basis.identity()
    for act in bpy.data.actions:
        if strip_pipe and "|" in act.name:
            clean_name = act.name.split("|")[-1].strip()
            if clean_name:
                act.name = clean_name
        act.use_fake_user = True
    bpy.context.view_layer.update()


def _ray_crossings(bvh: BVHTree, origin: Vector, direction: Vector) -> int:
    return v5._ray_crossings(bvh, origin, direction)


def audit_fbx(stem: str, group: str):
    path = os.path.join(MODELS_DIR, f"{stem}.fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    mesh_obj = next(o for o in bpy.data.objects if o.type == "MESH")
    bones = sum(len(a.data.bones) for a in arms)
    actions = [a.name for a in bpy.data.actions]
    fbx_mats = [m.name if m else "None" for m in mesh_obj.data.materials]
    unw = sum(1 for v in mesh_obj.data.vertices if len(v.groups) == 0)

    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bm.faces.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.verts.ensure_lookup_table()

    seen = set()
    islands = []
    for f in bm.faces:
        if f.index in seen:
            continue
        st = [f]
        isl = []
        while st:
            cur = st.pop()
            if cur.index in seen:
                continue
            seen.add(cur.index)
            isl.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in seen:
                        st.append(nf)
        islands.append(isl)
    single_f = sum(1 for isl in islands if len(isl) == 1)

    verts_all = [v.co.copy() for v in bm.verts]
    polys_all = [[v.index for v in f.verts] for f in bm.faces]
    bvh_all = BVHTree.FromPolygons(verts_all, polys_all) if polys_all else None
    ray_inward_pct = 0.0
    if bvh_all and len(bm.faces) > 0:
        step = max(1, len(bm.faces) // 400)
        sample_faces = list(bm.faces)[::step][:400]
        inward = 0
        for f in sample_faces:
            c = f.calc_center_median()
            n = f.normal
            if n.length < 1e-6:
                continue
            if (_ray_crossings(bvh_all, c + n * 1e-4, n) % 2) == 1:
                inward += 1
        ray_inward_pct = 100.0 * inward / max(1, len(sample_faces))

    bnd_e = sum(1 for e in bm.edges if e.is_boundary)
    tot_e = len(bm.edges)
    nv = len(bm.verts)
    nf = len(bm.faces)
    bm.free()

    # Read externalObjects material names from .fbx.meta
    re_ext = re.compile(
        r"-\s+first:\s*\r?\n\s+type:\s*UnityEngine:Material\s*\r?\n\s+assembly:\s*UnityEngine\.CoreModule\s*\r?\n\s+name:\s*(.+?)\s*\r?\n\s+second:\s*\{fileID:\s*2100000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*2\}",
        re.M,
    )
    meta_txt = open(path + ".meta", encoding="utf-8").read()
    meta_mats = [m[0] for m in re_ext.findall(meta_txt)]
    size_kb = round(os.path.getsize(path) / 1024.0, 1)

    return dict(
        stem=stem,
        group=group,
        verts=nv,
        faces=nf,
        bnd_pct=round(100.0 * bnd_e / max(1, tot_e), 2),
        islands=len(islands),
        single_f=single_f,
        ray_inward_pct=round(ray_inward_pct, 2),
        unweighted=unw,
        bones=bones,
        actions=len(actions),
        action_names=actions,
        fbx_mats=fbx_mats,
        meta_mats=meta_mats,
        size_kb=size_kb,
    )


def clean_group_3a(stem: str):
    t0 = time.time()
    print(f"\n===== [3A] {stem} =====")
    fbx_path = os.path.join(MODELS_DIR, f"{stem}.fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    mesh_obj = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    if arm is None or mesh_obj is None:
        raise RuntimeError(f"Missing armature or mesh in {stem}")

    orig_actions = len(bpy.data.actions)
    _reset_armature_and_protect_actions(arm, strip_pipe=True)

    me = mesh_obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    v_before, f_before = len(bm.verts), len(bm.faces)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    n_in_s, n_in_f, n_sp_f = v5.strip_inner_vdb_shells_and_confetti(bm, min_speck_faces=30)
    flipped = v5.ensure_outer_shell_outward_normals(bm)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), dtype=bool))
    me.update()

    unw = sum(1 for v in me.vertices if len(v.groups) == 0)
    print(f"  [CLEAN-3A] v={v_before}->{len(me.vertices)} f={f_before}->{len(me.polygons)} | "
          f"inner_shells={n_in_s}({n_in_f}f) specks={n_sp_f}f flipped={flipped}f | unw={unw}")
    if unw > 0:
        raise RuntimeError(f"{stem}: cleaning left {unw} unweighted verts!")

    # Rename material slot to EXACT Mat_{stem} (ZERO .001!)
    mat_name = f"Mat_{stem}"
    if me.materials and me.materials[0] is not None:
        keep_mat = me.materials[0]
        for m_old in list(bpy.data.materials):
            if m_old != keep_mat and (m_old.name == mat_name or m_old.name.startswith(mat_name + ".")):
                bpy.data.materials.remove(m_old, do_unlink=True)
        keep_mat.name = mat_name
        assert keep_mat.name == mat_name, f"Expected {mat_name}, got {keep_mat.name}"
        me.materials.clear()
        me.materials.append(keep_mat)
    else:
        raise RuntimeError(f"{stem}: no material slot found!")

    _export_fbx(fbx_path)
    print(f"  [EXPORT-3A] actions={orig_actions} elapsed={time.time() - t0:.1f}s")
    return audit_fbx(stem, "3A")


def backup_3b(stem: str):
    os.makedirs(BACKUP_3B_DIR, exist_ok=True)
    fbx_src = os.path.join(MODELS_DIR, f"{stem}.fbx")
    fbx_bak = os.path.join(BACKUP_3B_DIR, f"{stem}.fbx")
    if not os.path.exists(fbx_bak):
        shutil.copy2(fbx_src, fbx_bak)
    for suf in ("_albedo.png", "_normal.png", "_metallic_smoothness.png", "_emission.png", "_emissive.png"):
        ts = os.path.join(TEXTURES_DIR, f"{name_or_stem(stem)}{suf}")
        tb = os.path.join(BACKUP_3B_DIR, f"{stem}{suf}")
        if os.path.exists(ts) and not os.path.exists(tb):
            shutil.copy2(ts, tb)
    return fbx_bak


def name_or_stem(s):
    return s


def repair_group_3b(stem: str, used_guids: set):
    t0 = time.time()
    print(f"\n===== [3B] {stem} =====")
    cfg = CFG_3B[stem]
    fbx_bak = backup_3b(stem)
    fbx_out = os.path.join(MODELS_DIR, f"{stem}.fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_bak)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    orig_mesh_obj = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    if arm is None or orig_mesh_obj is None:
        raise RuntimeError(f"Missing Armature or Mesh in {stem}")

    orig_mesh_name = orig_mesh_obj.name
    orig_mesh_data_name = orig_mesh_obj.data.name
    orig_actions_count = len(bpy.data.actions)

    _reset_armature_and_protect_actions(arm, strip_pipe=True)

    orig_P_arr, _, group_names, orig_weights, orig_bvh, tri_verts, tri_uvs, tri_T, tri_B, tri_N = v5.extract_original_data(orig_mesh_obj)
    tree_P = cKDTree(orig_P_arr)

    recon_obj, _ = v5.build_vdb_reconstructed_mesh(orig_P_arr, tree_P, tri_verts, orig_bvh, cfg)
    v5.smart_uv_unwrap(recon_obj)
    em_written = rebake_pbr_3b(stem, recon_obj, orig_bvh, tri_verts, tri_uvs, tri_T, tri_B, tri_N, cfg, res=1024)
    v5.transfer_skin_weights(recon_obj, tree_P, group_names, orig_weights)

    recon_obj.parent = arm
    recon_obj.matrix_parent_inverse = orig_mesh_obj.matrix_parent_inverse.copy()
    recon_obj.matrix_world = orig_mesh_obj.matrix_world.copy()

    # Exact material name with ZERO .001 suffix
    mat_name = f"Mat_{stem}"
    orig_mesh_obj.data.materials.clear()
    recon_obj.data.materials.clear()
    for m_old in list(bpy.data.materials):
        if m_old.name == mat_name or m_old.name.startswith(mat_name + "."):
            bpy.data.materials.remove(m_old, do_unlink=True)
    # Remove any old legacy material names on the object too
    mat = bpy.data.materials.new(name=mat_name)
    assert mat.name == mat_name
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    alb_tex = nt.nodes.new("ShaderNodeTexImage")
    alb_tex.image = bpy.data.images.load(os.path.join(TEXTURES_DIR, f"{stem}_albedo.png"), check_existing=True)
    alb_tex.image.colorspace_settings.name = "sRGB"
    nt.links.new(alb_tex.outputs["Color"], bsdf.inputs["Base Color"])
    nrm_tex = nt.nodes.new("ShaderNodeTexImage")
    nrm_tex.image = bpy.data.images.load(os.path.join(TEXTURES_DIR, f"{stem}_normal.png"), check_existing=True)
    nrm_tex.image.colorspace_settings.name = "Non-Color"
    nm_node = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nrm_tex.outputs["Color"], nm_node.inputs["Color"])
    nt.links.new(nm_node.outputs["Normal"], bsdf.inputs["Normal"])
    recon_obj.data.materials.clear()
    recon_obj.data.materials.append(mat)

    amod = recon_obj.modifiers.new(arm.name, "ARMATURE")
    amod.object = arm

    old_data = orig_mesh_obj.data
    bpy.data.objects.remove(orig_mesh_obj, do_unlink=True)
    if old_data.users == 0:
        bpy.data.meshes.remove(old_data)
    recon_obj.name = orig_mesh_name
    recon_obj.data.name = orig_mesh_data_name

    _export_fbx(fbx_out)
    create_urp_mat_3b_and_remap(stem, used_guids, em_written, cfg["em_color"])

    print(f"  [DONE-3B] orig_actions={orig_actions_count} elapsed={time.time() - t0:.1f}s")
    return audit_fbx(stem, "3B")


def clean_group_3c(stem: str):
    t0 = time.time()
    print(f"\n===== [3C] {stem} =====")
    os.makedirs(BACKUP_3C_DIR, exist_ok=True)
    fbx_path = os.path.join(MODELS_DIR, f"{stem}.fbx")
    fbx_bak = os.path.join(BACKUP_3C_DIR, f"{stem}.fbx")
    if not os.path.exists(fbx_bak):
        shutil.copy2(fbx_path, fbx_bak)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_bak)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    mesh_obj = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    if arm is None or mesh_obj is None:
        raise RuntimeError(f"Missing Armature or Mesh in {stem}")

    orig_actions = len(bpy.data.actions)
    _reset_armature_and_protect_actions(arm, strip_pipe=False)

    me = mesh_obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    v0, f0 = len(bm.verts), len(bm.faces)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=5e-4)

    # Strip micro-specks < 5 faces
    bm.faces.ensure_lookup_table()
    seen = set()
    to_del = []
    for f in bm.faces:
        if f.index in seen:
            continue
        st = [f]
        isl = []
        while st:
            cur = st.pop()
            if cur.index in seen:
                continue
            seen.add(cur.index)
            isl.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in seen:
                        st.append(nf)
        if len(isl) < 5:
            to_del.extend(isl)
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    flipped = v5.ensure_outer_shell_outward_normals(bm)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), dtype=bool))
    me.update()

    print(f"  [CLEAN-3C] v={v0}->{len(me.vertices)} f={f0}->{len(me.polygons)} specks={len(to_del)}f flipped={flipped}f")
    _export_fbx(fbx_path)
    print(f"  [EXPORT-3C] actions={orig_actions} elapsed={time.time() - t0:.1f}s")
    return audit_fbx(stem, "3C")


def render_contact_sheet(all_stems: list, out_path: str = "/tmp/qa_mfix_khardun.png"):
    """Render 4x4 contact sheet using Cycles (use_denoising=False) with Unity backface culling."""
    print(f"\n[RENDER] Building 4x4 QA contact sheet -> {out_path}")
    cell_w, cell_h = 384, 384
    tmp_dir = "/tmp/qa_mfix_khardun_cells"
    os.makedirs(tmp_dir, exist_ok=True)
    cell_imgs = []

    for idx, stem in enumerate(all_stems):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        sc.render.engine = "CYCLES"
        sc.cycles.device = "CPU"
        sc.cycles.samples = 16
        sc.cycles.use_denoising = False
        sc.cycles.max_bounces = 4
        sc.cycles.diffuse_bounces = 2
        sc.cycles.glossy_bounces = 2
        sc.cycles.transparent_max_bounces = 4
        sc.render.resolution_x = cell_w
        sc.render.resolution_y = cell_h
        sc.render.image_settings.file_format = "PNG"
        sc.view_settings.view_transform = "Filmic"
        sc.view_settings.look = "None"

        # World lighting
        world = bpy.data.worlds.new("QAWorld")
        sc.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.09, 0.10, 0.13, 1.0)
        bg.inputs["Strength"].default_value = 0.85

        bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS_DIR, f"{stem}.fbx"))
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        if not meshes:
            continue

        # Backface-culled Principled shader with real albedo (+ emission if present)
        alb_path = os.path.join(TEXTURES_DIR, f"{stem}_albedo.png")
        em_path = None
        for suf in ("_emission.png", "_emissive.png"):
            ep = os.path.join(TEXTURES_DIR, f"{stem}{suf}")
            if os.path.exists(ep):
                em_path = ep
                break

        mat = bpy.data.materials.new(f"QA_{stem}")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out_n = nt.nodes.new("ShaderNodeOutputMaterial")
        mix = nt.nodes.new("ShaderNodeMixShader")
        geom = nt.nodes.new("ShaderNodeNewGeometry")
        transp = nt.nodes.new("ShaderNodeBsdfTransparent")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Roughness"].default_value = 0.55

        if os.path.exists(alb_path):
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(alb_path, check_existing=True)
            tex.image.colorspace_settings.name = "sRGB"
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        if em_path:
            etex = nt.nodes.new("ShaderNodeTexImage")
            etex.image = bpy.data.images.load(em_path, check_existing=True)
            etex.image.colorspace_settings.name = "sRGB"
            nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.6

        # Backfacing == 1 -> Transparent (matches Unity _Cull: 2)
        nt.links.new(geom.outputs["Backfacing"], mix.inputs["Fac"])
        nt.links.new(bsdf.outputs["BSDF"], mix.inputs[1])
        nt.links.new(transp.outputs["BSDF"], mix.inputs[2])
        nt.links.new(mix.outputs["Shader"], out_n.inputs["Surface"])

        for m in meshes:
            m.data.materials.clear()
            m.data.materials.append(mat)

        # Compute world bounding box
        bpy.context.view_layer.update()
        pts = []
        for m in meshes:
            for c in m.bound_box:
                pts.append(m.matrix_world @ Vector(c))
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        center = (mn + mx) * 0.5
        size = mx - mn
        radius = max(size.x, size.y, size.z, 0.2) * 0.5

        # Camera at front-3/4 angle
        cam_data = bpy.data.cameras.new("QACam")
        cam_data.lens = 45
        cam = bpy.data.objects.new("QACam", cam_data)
        sc.collection.objects.link(cam)
        dist = radius * 3.3
        cam_pos = center + Vector((dist * 0.55, -dist * 0.85, dist * 0.35))
        cam.location = cam_pos
        direction = center - cam_pos
        cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        sc.camera = cam

        # Key + Fill + Rim lights
        for lname, lpos, energy, lsize, col in [
            ("Key", center + Vector((radius * 2.5, -radius * 2.8, radius * 2.8)), 220 * max(1.0, radius), radius * 1.5, (1.0, 0.96, 0.90)),
            ("Fill", center + Vector((-radius * 2.8, -radius * 1.5, radius * 1.4)), 95 * max(1.0, radius), radius * 2.2, (0.72, 0.84, 1.0)),
            ("Rim", center + Vector((-radius * 0.8, radius * 3.0, radius * 2.2)), 140 * max(1.0, radius), radius * 1.5, (0.95, 0.88, 1.0)),
        ]:
            ld = bpy.data.lights.new(lname, type="AREA")
            ld.energy = energy
            ld.size = lsize
            ld.color = col
            lo = bpy.data.objects.new(lname, ld)
            lo.location = lpos
            lo.rotation_euler = (center - lpos).to_track_quat("-Z", "Y").to_euler()
            sc.collection.objects.link(lo)

        cell_path = os.path.join(tmp_dir, f"{idx:02d}_{stem}.png")
        sc.render.filepath = cell_path
        bpy.ops.render.render(write_still=True)
        cell_imgs.append((stem, cell_path))
        print(f"  [RENDER] ({idx+1}/{len(all_stems)}) {stem}")

    # Stitch 4x4 grid with labels
    from PIL import ImageDraw
    cols, rows = 4, 4
    sheet = Image.new("RGB", (cols * cell_w, rows * cell_h), (18, 20, 26))
    draw = ImageDraw.Draw(sheet)
    for i, (stem, cp) in enumerate(cell_imgs[:16]):
        cx = (i % cols) * cell_w
        cy = (i // cols) * cell_h
        im = Image.open(cp).convert("RGB")
        sheet.paste(im, (cx, cy))
        draw.rectangle([cx, cy + cell_h - 24, cx + cell_w, cy + cell_h], fill=(10, 12, 18))
        draw.text((cx + 8, cy + cell_h - 18), stem, fill=(235, 240, 250))
    sheet.save(out_path, format="PNG")
    print(f"[RENDER] Saved contact sheet: {out_path}")


def main():
    args = parse_args()
    used_guids = collect_all_guids()
    only = set(args.only) if args.only else None
    groups = {g.lower() for g in args.groups}

    results = []
    if "3a" in groups:
        for stem in GROUP_3A:
            if only and stem not in only:
                continue
            results.append(clean_group_3a(stem))

    if "3b" in groups:
        for stem in GROUP_3B:
            if only and stem not in only:
                continue
            results.append(repair_group_3b(stem, used_guids))

    if "3c" in groups:
        for stem in GROUP_3C:
            if only and stem not in only:
                continue
            results.append(clean_group_3c(stem))

    out_json = "/tmp/khardun_all16_after.json"
    with open(out_json, "w") as f:
        json.dump(results, f, indent=2)

    print(f"\n=== SUMMARY ({len(results)} monsters) -> {out_json} ===")
    for r in results:
        print(
            f"{r['group']} {r['stem']:30s} | {r['size_kb']:7.1f}KB | v={r['verts']:5d} f={r['faces']:5d} | "
            f"bnd={r['bnd_pct']:5.2f}% isl={r['islands']:3d} 1f={r['single_f']:2d} in={r['ray_inward_pct']:5.2f}% | "
            f"unw={r['unweighted']} b={r['bones']:2d} act={r['actions']} | fbx_mats={r['fbx_mats']} meta_mats={r['meta_mats']}"
        )

    if not args.skip_render and not only and groups == {"3a", "3b", "3c"}:
        render_contact_sheet(GROUP_3A + GROUP_3B + GROUP_3C, "/tmp/qa_mfix_khardun.png")


if __name__ == "__main__":
    main()
