#!/usr/bin/env python3
"""
build_conquest_units_part1.py
Procedural AAA Blender 4.0.2 generator for 6 missing Conquest units (Part 1):
  1. Game/Assets/Resources/Models/SquadBattle/Units/anu_det_probe.fbx
  2. Game/Assets/Resources/Models/SquadBattle/Units/anu_inf_stealth.fbx
  3. Game/Assets/Resources/Models/ArchonBase/Units/arc_inf_acolyte.fbx
  4. Game/Assets/Resources/Models/ArchonBase/Units/arc_inf_marksman.fbx
  5. Game/Assets/Resources/Models/ArchonBase/Units/arc_inf_stalker.fbx
  6. Game/Assets/Resources/Models/ArchonBase/Units/arc_inf_warlock.fbx

Spec:
  - Single joined static mesh per FBX (`name = unit_id`), scale (1,1,1)
  - Base flush at Blender Z=0.0 (Unity Y=0.0), facing Blender -Y (Unity +Z)
  - Export: axis_forward='-Z', axis_up='Y', bake_space_transform=True,
            apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE',
            path_mode='COPY', embed_textures=True, use_tspace=True
  - 1 material named `model` with Principled BSDF + embedded 1024x1024 PBR atlas:
      _albedo (sRGB), _metallic (Non-Color), _roughness (Non-Color),
      _normal (Non-Color via Normal Map), _emissive (sRGB -> Emission Color)
  - Target ~6k-14k tris, ~1-3 MB per FBX
  - Exact void_drone.fbx.meta template with deterministic unique SHA-256 GUIDs
    checked against ALL Game/Assets/**/*.meta (LF line endings)
  - Renders 3x2 Cycles QA contact sheet to ArtifactDir path
  - Cleans up temporary PNG texture folders after embedding
"""

from __future__ import annotations

import argparse
import hashlib
import math
import os
import pathlib
import random
import re
import shutil
import sys
import tempfile
from typing import Callable, Dict, List, Optional, Sequence, Tuple

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------

SCRIPT_DIR = pathlib.Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parent.parent
RESOURCES_DIR = REPO_ROOT / "Game" / "Assets" / "Resources"
ASSETS_DIR = REPO_ROOT / "Game" / "Assets"

QA_SHEET_DEFAULT = pathlib.Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "conquest_units_part1_qa.png"
)

ATLAS_RES = 1024
TILE_GRID = 4
TILE_PX = ATLAS_RES // TILE_GRID  # 256
TILE_UV = 1.0 / TILE_GRID         # 0.25
TILE_PAD = 0.014                  # ~14px margin on each side inside UV space

# Material-zone atlas tile coordinates: (col, row_from_top_in_PIL)
ZONES: Dict[str, Tuple[int, int]] = {
    "ARMOR_MAIN":      (0, 0),
    "UNDERSUIT":       (1, 0),
    "TRIM_METAL":      (2, 0),
    "CLOTH":           (3, 0),
    "GLOW_MAIN":       (0, 1),
    "ARMOR_VEIN":      (1, 1),
    "GUNMETAL":        (2, 1),
    "LEATHER":         (3, 1),
    "BLADE":           (0, 2),
    "SPECIAL_A":       (1, 2),
    "SPECIAL_B":       (2, 2),
    "DARK_VISOR":      (3, 2),
    "SILVER_EDGE":     (0, 3),
    "GLOW_ALT":        (1, 3),
    "ARMOR_SECONDARY": (2, 3),
    "DARK_RECESS":     (3, 3),
}

UNIT_SPECS = [
    ("anu_det_probe",    "Models/SquadBattle/Units/anu_det_probe.fbx",   1.30, "ANU Stealth Sensor Drone"),
    ("anu_inf_stealth",  "Models/SquadBattle/Units/anu_inf_stealth.fbx", 1.88, "ANU Phase Infiltrator"),
    ("arc_inf_acolyte",  "Models/ArchonBase/Units/arc_inf_acolyte.fbx",  1.75, "Archon Flagellant Acolyte"),
    ("arc_inf_marksman", "Models/ArchonBase/Units/arc_inf_marksman.fbx", 1.85, "Archon Rift Sniper"),
    ("arc_inf_stalker",  "Models/ArchonBase/Units/arc_inf_stalker.fbx",  1.88, "Archon Shadow Stalker"),
    ("arc_inf_warlock",  "Models/ArchonBase/Units/arc_inf_warlock.fbx",  1.85, "Archon Entropic Warlock"),
]

# Exact template matching Game/Assets/Resources/Models/ArchonBase/Units/void_drone.fbx.meta
FBX_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
  externalObjects: {{}}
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
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


# ---------------------------------------------------------------------------
# Procedural Noise & 1024x1024 PBR Atlas Synthesis
# ---------------------------------------------------------------------------

def _hash_noise_2d(h: int, w: int, freq: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    grid = rng.random((freq, freq), dtype=np.float32)
    y = (np.arange(h, dtype=np.float32) / h) * freq
    x = (np.arange(w, dtype=np.float32) / w) * freq
    yi = np.floor(y).astype(np.int32)
    xi = np.floor(x).astype(np.int32)
    yf = y - yi
    xf = x - xi
    # Smoothstep
    sy = yf * yf * (3.0 - 2.0 * yf)
    sx = xf * xf * (3.0 - 2.0 * xf)
    y0 = yi % freq
    y1 = (yi + 1) % freq
    x0 = xi % freq
    x1 = (xi + 1) % freq
    v00 = grid[np.ix_(y0, x0)]
    v10 = grid[np.ix_(y0, x1)]
    v01 = grid[np.ix_(y1, x0)]
    v11 = grid[np.ix_(y1, x1)]
    top = v00 * (1.0 - sx[None, :]) + v10 * sx[None, :]
    bot = v01 * (1.0 - sx[None, :]) + v11 * sx[None, :]
    return top * (1.0 - sy[:, None]) + bot * sy[:, None]


def fbm_tile(sz: int, base_freq: int = 4, octaves: int = 4, seed: int = 1) -> np.ndarray:
    acc = np.zeros((sz, sz), dtype=np.float32)
    amp = 0.5
    norm = 0.0
    for i in range(octaves):
        acc += _hash_noise_2d(sz, sz, base_freq * (2 ** i), seed + i * 97) * amp
        norm += amp
        amp *= 0.5
    return acc / max(norm, 1e-6)


def height_to_normal(height: np.ndarray, strength: float = 2.6) -> np.ndarray:
    """Convert [0,1] heightmap to OpenGL tangent-space RGB normal map (0..1)."""
    # Wrap edges inside tile cleanly via roll
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    # In PIL rows go top->bottom, so +V (up) is -row -> +dy in OpenGL
    nx = -dx
    ny = dy
    nz = np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([(nx * inv_len) * 0.5 + 0.5,
                    (ny * inv_len) * 0.5 + 0.5,
                    (nz * inv_len) * 0.5 + 0.5], axis=-1)
    return np.clip(rgb, 0.0, 1.0)


def _rgb(c: Sequence[float]) -> np.ndarray:
    return np.array(c, dtype=np.float32).reshape(1, 1, 3)


def _lerp_rgb(c0: Sequence[float], c1: Sequence[float], t: np.ndarray) -> np.ndarray:
    tt = np.clip(t, 0.0, 1.0)[..., None]
    return _rgb(c0) * (1.0 - tt) + _rgb(c1) * tt


def _tile_panel_mask(sz: int, cols: int = 2, rows: int = 2, seam_w: float = 0.018) -> Tuple[np.ndarray, np.ndarray]:
    """Returns (seam_mask 0..1 where 1=groove, bevel_height 0..1)."""
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    pu = np.abs(((uu * cols) % 1.0) - 0.5) * 2.0
    pv = np.abs(((vv * rows) % 1.0) - 0.5) * 2.0
    edge = np.maximum(pu, pv)
    seam = np.clip((edge - (1.0 - seam_w * 2.0)) / (seam_w * 1.4), 0.0, 1.0)
    bevel = 1.0 - np.clip((edge - (1.0 - seam_w * 5.0)) / (seam_w * 4.5), 0.0, 1.0)
    return seam, bevel


def _draw_cracks_veins(sz: int, seed: int, count: int = 16, width: int = 2, branch_prob: float = 0.45) -> np.ndarray:
    img = Image.new("L", (sz, sz), 0)
    draw = ImageDraw.Draw(img)
    rng = random.Random(seed)
    for _ in range(count):
        x = rng.uniform(sz * 0.08, sz * 0.92)
        y = rng.uniform(sz * 0.08, sz * 0.92)
        ang = rng.uniform(0, math.tau)
        pts = [(x, y)]
        steps = rng.randint(5, 11)
        for _s in range(steps):
            ang += rng.uniform(-0.7, 0.7)
            step = rng.uniform(sz * 0.04, sz * 0.11)
            x = max(6, min(sz - 7, x + math.cos(ang) * step))
            y = max(6, min(sz - 7, y + math.sin(ang) * step))
            pts.append((x, y))
            if rng.random() < branch_prob and len(pts) > 2:
                bx, by = x, y
                bang = ang + rng.choice([-1, 1]) * rng.uniform(0.55, 1.15)
                bpts = [(bx, by)]
                for _b in range(rng.randint(2, 5)):
                    bang += rng.uniform(-0.5, 0.5)
                    bstep = rng.uniform(sz * 0.03, sz * 0.07)
                    bx = max(6, min(sz - 7, bx + math.cos(bang) * bstep))
                    by = max(6, min(sz - 7, by + math.sin(bang) * bstep))
                    bpts.append((bx, by))
                draw.line(bpts, fill=190, width=max(1, width - 1))
        draw.line(pts, fill=255, width=width)
    arr = np.asarray(img, dtype=np.float32) / 255.0
    return arr


def _glow_blur(mask: np.ndarray, radius: float = 3.0) -> np.ndarray:
    im = Image.fromarray(np.clip(mask * 255, 0, 255).astype(np.uint8), mode="L")
    bl = im.filter(ImageFilter.GaussianBlur(radius=radius))
    return np.asarray(bl, dtype=np.float32) / 255.0


def _make_tile_armor(
    sz: int, base: Sequence[float], dark: Sequence[float], edge_hi: Sequence[float],
    metal: float, rough_base: float, seed: int, cols: int = 2, rows: int = 2,
    scratches: float = 0.08, panel_strength: float = 2.8, rivets: bool = True,
) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 4, 4, seed)
    n2 = fbm_tile(sz, 16, 2, seed + 17)
    seam, bevel = _tile_panel_mask(sz, cols, rows, 0.022)
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)

    # Fine brushed streaks
    streak = _hash_noise_2d(sz, sz, 64, seed + 31)
    streak = np.mean(np.roll(streak, i, axis=1) for i in range(-2, 3)) if False else (
        (np.roll(streak, -2, axis=1) + np.roll(streak, -1, axis=1) + streak +
         np.roll(streak, 1, axis=1) + np.roll(streak, 2, axis=1)) / 5.0
    )

    h = 0.55 + bevel * 0.25 - seam * 0.42 + (n1 - 0.5) * 0.09 + (n2 - 0.5) * 0.05 + (streak - 0.5) * 0.03
    wear = np.clip((1.0 - bevel) * 1.4 - seam * 0.8 + (n2 - 0.55) * scratches * 4.0, 0.0, 1.0)
    if rivets:
        pu = (uu * cols) % 1.0
        pv = (vv * rows) % 1.0
        for cx in (0.10, 0.90):
            for cy in (0.10, 0.90):
                d = np.sqrt((pu - cx) ** 2 + (pv - cy) ** 2)
                riv = np.clip(1.0 - d / 0.036, 0.0, 1.0)
                h += riv * 0.22
                wear = np.maximum(wear, riv * 0.65)

    albedo = _lerp_rgb(base, dark, seam * 0.85 + (1.0 - n1) * 0.22)
    albedo = albedo * (1.0 - wear[..., None] * 0.25) + _rgb(edge_hi) * (wear[..., None] * 0.35)
    # Scratch highlights
    if scratches > 0.01:
        sc = np.clip((_hash_noise_2d(sz, sz, 32, seed + 55) - 0.80) * 6.0, 0.0, 1.0)
        albedo = np.clip(albedo + sc[..., None] * scratches * 0.6, 0.0, 1.0)
        h -= sc * scratches * 0.12

    metallic = np.full((sz, sz), metal, dtype=np.float32) * (1.0 - seam * 0.6)
    roughness = np.clip(rough_base + (1.0 - n1) * 0.12 + seam * 0.28 - wear * 0.08, 0.08, 0.96)
    emissive = np.zeros((sz, sz, 3), dtype=np.float32)
    normal = height_to_normal(h, panel_strength)
    return {"albedo": np.clip(albedo, 0, 1), "metallic": metallic, "roughness": roughness,
            "normal": normal, "emissive": emissive}


def _make_tile_weave(
    sz: int, base: Sequence[float], alt: Sequence[float],
    metal: float, rough_base: float, freq: int, seed: int, hex_like: bool = False,
) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 6, 3, seed)
    if hex_like:
        a = np.sin(uu * math.tau * freq) * np.sin(vv * math.tau * freq)
        b = np.sin((uu * 0.5 + vv * 0.866) * math.tau * freq)
        pat = np.clip(0.5 + 0.5 * (0.6 * a + 0.4 * b), 0.0, 1.0)
        rib = 0.5 + 0.5 * np.sin(vv * math.tau * 8.0)
        h = 0.4 + pat * 0.32 + rib * 0.18 + (n - 0.5) * 0.08
    else:
        warp = 0.5 + 0.5 * np.sin(uu * math.tau * freq)
        weft = 0.5 + 0.5 * np.sin(vv * math.tau * freq)
        checker = ((np.floor(uu * freq * 2) + np.floor(vv * freq * 2)) % 2).astype(np.float32)
        pat = warp * checker + weft * (1.0 - checker)
        folds = 0.5 + 0.5 * np.sin(uu * math.tau * 3.0 + n * 1.6)
        h = 0.35 + pat * 0.16 + folds * 0.38 + (n - 0.5) * 0.10

    albedo = _lerp_rgb(alt, base, pat * 0.55 + n * 0.45)
    # Soft hem darkening at bottom of cloth tile (row high in PIL)
    if not hex_like:
        hem = np.clip((vv - 0.72) / 0.28, 0.0, 1.0)
        albedo = albedo * (1.0 - hem[..., None] * 0.38)
    rough = np.clip(rough_base + (1.0 - pat) * 0.10 + (1.0 - n) * 0.08, 0.15, 0.98)
    return {"albedo": np.clip(albedo, 0, 1),
            "metallic": np.full((sz, sz), metal, dtype=np.float32),
            "roughness": rough,
            "normal": height_to_normal(h, 2.2),
            "emissive": np.zeros((sz, sz, 3), dtype=np.float32)}


def _make_tile_glow(
    sz: int, core_rgb: Sequence[float], mid_rgb: Sequence[float], hot_rgb: Sequence[float],
    scan_freq: float = 18.0, seed: int = 9,
) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 3, seed)
    scan = 0.88 + 0.12 * np.sin(vv * math.tau * scan_freq + n * 2.5)
    radial = np.clip(1.0 - np.sqrt((uu - 0.5) ** 2 + (vv - 0.5) ** 2) * 1.4, 0.0, 1.0)
    energy = np.clip((0.55 + radial * 0.45) * scan + (n - 0.5) * 0.22, 0.0, 1.0)
    base_col = _lerp_rgb(mid_rgb, core_rgb, energy)
    hot_t = np.clip((energy - 0.74) * 3.4, 0.0, 1.0)[..., None]
    col = base_col * (1.0 - hot_t) + _rgb(hot_rgb) * hot_t
    return {"albedo": np.clip(col, 0, 1),
            "metallic": np.full((sz, sz), 0.10, dtype=np.float32),
            "roughness": np.full((sz, sz), 0.16, dtype=np.float32),
            "normal": height_to_normal(0.5 + 0.08 * n, 0.8),
            "emissive": np.clip(col * 1.0, 0, 1)}


def _make_tile_vein_armor(
    sz: int, base: Sequence[float], dark: Sequence[float], vein_rgb: Sequence[float],
    hot_rgb: Sequence[float], metal: float, rough: float, seed: int, count: int = 18,
) -> Dict[str, np.ndarray]:
    arm = _make_tile_armor(sz, base, dark, vein_rgb, metal, rough, seed, cols=2, rows=2, scratches=0.06, rivets=False)
    cracks = _draw_cracks_veins(sz, seed + 101, count=max(6, count // 2), width=2, branch_prob=0.38)
    halo = _glow_blur(cracks, radius=3.0)
    core = np.clip(cracks * 1.25, 0.0, 1.0)
    em = _rgb(vein_rgb) * halo[..., None] * 0.42 + _rgb(hot_rgb) * core[..., None] * 0.78
    albedo = arm["albedo"] * (1.0 - halo[..., None] * 0.35) + em * 0.62
    # Recess crack height
    h = np.mean(arm["normal"][..., 2:3], axis=-1) - cracks * 0.45
    n_arm = fbm_tile(sz, 8, 3, seed + 5)
    normal = height_to_normal(0.5 + n_arm * 0.15 - cracks * 0.42, 3.2)
    rough_m = np.clip(arm["roughness"] * (1.0 - core * 0.72) + core * 0.14, 0.08, 0.95)
    return {"albedo": np.clip(albedo, 0, 1), "metallic": arm["metallic"] * (1.0 - core * 0.8),
            "roughness": rough_m, "normal": normal, "emissive": np.clip(em, 0, 1)}


def _make_tile_blade(
    sz: int, spine_rgb: Sequence[float], mid_rgb: Sequence[float], edge_rgb: Sequence[float],
    hot_rgb: Sequence[float], metal_spine: float, seed: int, emit_from: float = 0.25,
) -> Dict[str, np.ndarray]:
    """U=0 is dark forged spine, U=1 is razor luminous glowing cutting edge."""
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 6, 4, seed)
    # Energy streaks along blade length V
    arc = np.clip(np.sin((vv * 11.0 + n * 3.8) * math.pi) * 0.5 + 0.5, 0.0, 1.0) ** 4
    grad = np.clip(uu + (n - 0.5) * 0.16, 0.0, 1.0)
    t1 = np.clip(grad / 0.55, 0.0, 1.0)
    t2 = np.clip((grad - 0.48) / 0.52, 0.0, 1.0)
    col = _lerp_rgb(spine_rgb, mid_rgb, t1)
    col = col * (1.0 - t2[..., None]) + _rgb(edge_rgb) * t2[..., None]
    hot = np.clip((grad - 0.78) * 4.5 + arc * grad * 0.55, 0.0, 1.0)
    col = col * (1.0 - hot[..., None] * 0.65) + _rgb(hot_rgb) * (hot[..., None] * 0.85)
    em_mask = np.clip((grad - emit_from) / max(1.0 - emit_from, 0.05), 0.0, 1.0) ** 1.3
    em_mask = np.clip(em_mask + arc * grad * 0.5, 0.0, 1.0)
    em = col * em_mask[..., None]
    # Crisp grind bevel line
    grind = 1.0 - np.abs(uu - 0.35) * 1.4
    h = np.clip(grind, 0.0, 1.0) * 0.55 + n * 0.06
    return {"albedo": np.clip(col, 0, 1),
            "metallic": np.clip(metal_spine * (1.0 - em_mask * 0.85), 0.05, 0.96),
            "roughness": np.clip(0.32 * (1.0 - em_mask * 0.65) + 0.10, 0.08, 0.55),
            "normal": height_to_normal(h, 2.2),
            "emissive": np.clip(em, 0, 1)}


def _make_tile_optical_lens(sz: int) -> Dict[str, np.ndarray]:
    u = np.linspace(-1, 1, sz, dtype=np.float32)
    v = np.linspace(-1, 1, sz, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    r = np.sqrt(uu * uu + vv * vv)
    ang = np.arctan2(vv, uu)
    ring1 = np.exp(-((r - 0.78) / 0.055) ** 2)
    ring2 = np.exp(-((r - 0.56) / 0.045) ** 2)
    ring3 = np.exp(-((r - 0.34) / 0.050) ** 2)
    core = np.exp(-(r / 0.24) ** 2.2)
    blades = (0.5 + 0.5 * np.sin(ang * 8.0 + r * 5.0)) * np.clip((r - 0.26) * 3.0, 0, 1) * np.clip((0.76 - r) * 4.0, 0, 1)
    spec = np.exp(-(((uu + 0.22) ** 2 + (vv + 0.24) ** 2) / 0.015))
    col = _rgb((0.02, 0.06, 0.12))
    col = col + _rgb((0.10, 0.55, 0.85)) * (ring1 * 0.55 + ring2 * 0.75 + blades * 0.28)[..., None]
    col = col + _rgb((0.25, 0.90, 1.0)) * (ring3 * 0.95 + core * 0.85)[..., None]
    col = col + _rgb((0.88, 0.98, 1.0)) * (core ** 2.0 * 0.85 + spec * 0.95)[..., None]
    em = _rgb((0.12, 0.65, 0.95)) * (ring2 * 0.55 + ring3 * 0.90)[..., None] + _rgb((0.55, 0.96, 1.0)) * (core * 1.1)[..., None]
    h = 0.5 - r * 0.25 + ring1 * 0.12 + ring2 * 0.06
    return {"albedo": np.clip(col, 0, 1),
            "metallic": np.clip(0.35 + (r > 0.78).astype(np.float32) * 0.5, 0, 1),
            "roughness": np.full((sz, sz), 0.06, dtype=np.float32),
            "normal": height_to_normal(h, 2.5),
            "emissive": np.clip(em, 0, 1)}


def _make_tile_rune_stole(sz: int) -> Dict[str, np.ndarray]:
    """Crimson gothic velvet stole with gold borders and glowing violet-gold arcane runes."""
    weave = _make_tile_weave(sz, (0.36, 0.06, 0.11), (0.16, 0.03, 0.06), 0.04, 0.84, 24, seed=707)
    img = Image.new("L", (sz, sz), 0)
    draw = ImageDraw.Draw(img)
    # Gold side trims
    draw.rectangle([14, 0, 30, sz], fill=255)
    draw.rectangle([sz - 30, 0, sz - 14, sz], fill=255)
    draw.rectangle([38, 0, 44, sz], fill=170)
    draw.rectangle([sz - 44, 0, sz - 38, sz], fill=170)
    # Horizontal bottom fringe bar
    draw.rectangle([14, sz - 36, sz - 14, sz - 24], fill=255)

    rune_img = Image.new("L", (sz, sz), 0)
    rd = ImageDraw.Draw(rune_img)
    cx = sz // 2
    for idx, cy in enumerate(range(38, sz - 48, 52)):
        rd.polygon([(cx, cy - 18), (cx + 16, cy), (cx, cy + 18), (cx - 16, cy)], outline=255, width=3)
        if idx % 2 == 0:
            rd.line([(cx, cy - 22), (cx, cy + 22)], fill=255, width=3)
            rd.line([(cx - 24, cy), (cx - 10, cy)], fill=220, width=2)
            rd.line([(cx + 10, cy), (cx + 24, cy)], fill=220, width=2)
        else:
            rd.ellipse([cx - 6, cy - 6, cx + 6, cy + 6], fill=255)
            rd.line([(cx - 22, cy - 14), (cx - 12, cy + 14)], fill=210, width=2)
            rd.line([(cx + 22, cy - 14), (cx + 12, cy + 14)], fill=210, width=2)

    gold_mask = np.asarray(img, dtype=np.float32) / 255.0
    rune_mask = np.asarray(rune_img, dtype=np.float32) / 255.0
    rune_glow = _glow_blur(rune_mask, 3.5)
    gold_col = _rgb((0.78, 0.60, 0.28))
    em = _rgb((0.92, 0.22, 0.62)) * rune_glow[..., None] * 0.72 + _rgb((1.0, 0.58, 0.85)) * rune_mask[..., None] * 0.90
    albedo = weave["albedo"] * (1.0 - gold_mask[..., None]) + gold_col * gold_mask[..., None]
    albedo = albedo * (1.0 - rune_mask[..., None] * 0.4) + em * 0.85
    metallic = np.clip(weave["metallic"] + gold_mask * 0.82, 0.0, 0.95)
    rough = np.clip(weave["roughness"] * (1.0 - gold_mask * 0.55) - rune_mask * 0.4, 0.14, 0.94)
    return {"albedo": np.clip(albedo, 0, 1), "metallic": metallic, "roughness": rough,
            "normal": height_to_normal(0.45 + gold_mask * 0.25 + rune_mask * 0.20, 2.4),
            "emissive": np.clip(em, 0, 1)}


def _make_tile_horn(sz: int) -> Dict[str, np.ndarray]:
    """Ribbed dark obsidian-bone horn striations."""
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 8, 3, 811)
    ribs = 0.5 + 0.5 * np.sin(vv * math.tau * 18.0 + n * 1.4)
    stripes = 0.5 + 0.5 * np.sin(uu * math.tau * 12.0 + n * 2.0)
    col = _lerp_rgb((0.12, 0.09, 0.08), (0.36, 0.28, 0.20), vv * 0.45 + ribs * 0.35 + stripes * 0.15)
    # Darken tip
    col = col * (1.0 - np.clip((vv - 0.6) / 0.4, 0, 1)[..., None] * 0.55)
    h = 0.3 + ribs * 0.45 + stripes * 0.15 + n * 0.1
    return {"albedo": np.clip(col, 0, 1),
            "metallic": np.full((sz, sz), 0.18, dtype=np.float32),
            "roughness": np.clip(0.55 - ribs * 0.12 + n * 0.15, 0.28, 0.82),
            "normal": height_to_normal(h, 3.0),
            "emissive": np.zeros((sz, sz, 3), dtype=np.float32)}


def _make_tile_vents(sz: int, panel_rgb: Sequence[float], slot_rgb: Sequence[float], glow_rgb: Sequence[float], seed: int) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 3, seed)
    louver = np.clip(np.sin(vv * math.tau * 10.0), -1.0, 1.0)
    in_slot = ((uu > 0.16) & (uu < 0.84) & (louver < -0.25)).astype(np.float32)
    glow_slit = ((uu > 0.28) & (uu < 0.72) & (vv > 0.45) & (vv < 0.55)).astype(np.float32)
    col = _lerp_rgb(panel_rgb, slot_rgb, in_slot * 0.92 + (1.0 - n) * 0.08)
    em = _rgb(glow_rgb) * _glow_blur(glow_slit, 3.0)[..., None] * 0.9
    col = np.clip(col + em * 0.75, 0, 1)
    h = 0.7 - in_slot * 0.45 + n * 0.05
    return {"albedo": col,
            "metallic": np.full((sz, sz), 0.30, dtype=np.float32),
            "roughness": np.clip(0.28 + in_slot * 0.45, 0.14, 0.85),
            "normal": height_to_normal(h, 3.5),
            "emissive": np.clip(em, 0, 1)}


def _make_tile_leather(sz: int, base: Sequence[float], dark: Sequence[float], seed: int) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 16, 3, seed)
    n2 = fbm_tile(sz, 6, 2, seed + 23)
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    stitch = (((uu < 0.08) | (uu > 0.92)) & (np.sin(vv * math.tau * 22.0) > 0.4)).astype(np.float32)
    col = _lerp_rgb(dark, base, n1 * 0.55 + n2 * 0.45)
    col = col * (1.0 - stitch[..., None] * 0.25) + _rgb((0.46, 0.36, 0.26)) * (stitch[..., None] * 0.55)
    h = 0.45 + n1 * 0.22 + stitch * 0.18
    return {"albedo": np.clip(col, 0, 1),
            "metallic": np.full((sz, sz), 0.06, dtype=np.float32),
            "roughness": np.clip(0.68 + (1.0 - n1) * 0.18, 0.45, 0.92),
            "normal": height_to_normal(h, 2.0),
            "emissive": np.zeros((sz, sz, 3), dtype=np.float32)}


def _make_tile_visor_chevron(sz: int, base_rgb: Sequence[float], glow_rgb: Sequence[float], hot_rgb: Sequence[float]) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    hexp = 0.5 + 0.5 * np.sin(uu * math.tau * 20.0) * np.sin(vv * math.tau * 18.0)
    band = np.exp(-((vv - 0.50) / 0.28) ** 2)
    col = _lerp_rgb(base_rgb, glow_rgb, band * (0.72 + 0.28 * hexp))
    hot = np.exp(-((vv - 0.48) / 0.09) ** 2) * (0.65 + 0.35 * hexp)
    col = col * (1.0 - hot[..., None] * 0.55) + _rgb(hot_rgb) * (hot[..., None] * 0.78)
    em = col * (0.55 + 0.45 * band)[..., None]
    return {"albedo": np.clip(col, 0, 1),
            "metallic": np.full((sz, sz), 0.25, dtype=np.float32),
            "roughness": np.full((sz, sz), 0.08, dtype=np.float32),
            "normal": height_to_normal(0.5 + hexp * 0.08, 1.0),
            "emissive": np.clip(em, 0, 1)}


def _make_tile_tattered(sz: int, top_rgb: Sequence[float], bot_rgb: Sequence[float], seed: int) -> Dict[str, np.ndarray]:
    w = _make_tile_weave(sz, top_rgb, bot_rgb, 0.02, 0.90, 28, seed)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)[:, None]
    n = fbm_tile(sz, 8, 3, seed + 41)
    burn = np.clip((v - 0.55) / 0.45 + (n - 0.5) * 0.35, 0.0, 1.0)
    w["albedo"] = np.clip(w["albedo"] * (1.0 - burn[..., None] * 0.58), 0, 1)
    return w


def build_unit_atlas(unit_id: str, out_dir: pathlib.Path) -> Dict[str, pathlib.Path]:
    """Generates 5 seamless 1024x1024 PBR PNGs for the given unit."""
    out_dir.mkdir(parents=True, exist_ok=True)
    sz = TILE_PX

    anu_cyan = (0.20, 0.85, 1.00)
    anu_hot = (0.76, 0.98, 1.00)
    anu_gold = (0.88, 0.68, 0.28)
    anu_gold_hi = (1.00, 0.84, 0.44)

    arc_crimson = (0.94, 0.14, 0.20)
    arc_magenta = (0.86, 0.22, 0.95)
    arc_violet = (0.48, 0.12, 0.82)
    arc_bronze = (0.56, 0.44, 0.24)
    arc_bronze_hi = (0.80, 0.64, 0.34)

    tiles: Dict[str, Dict[str, np.ndarray]] = {}

    if unit_id == "anu_det_probe":
        tiles["ARMOR_MAIN"]      = _make_tile_armor(sz, (0.87, 0.89, 0.92), (0.52, 0.56, 0.62), (0.98, 0.99, 1.00), 0.18, 0.24, 11, 2, 2, 0.03, 2.5, True)
        tiles["UNDERSUIT"]       = _make_tile_weave(sz, (0.17, 0.20, 0.25), (0.09, 0.11, 0.15), 0.45, 0.48, 16, 12, hex_like=True)
        tiles["TRIM_METAL"]      = _make_tile_armor(sz, anu_gold, (0.46, 0.34, 0.12), anu_gold_hi, 0.92, 0.22, 13, 2, 1, 0.04, 2.0, False)
        tiles["CLOTH"]           = _make_tile_armor(sz, (0.72, 0.77, 0.83), (0.42, 0.48, 0.56), (0.92, 0.95, 0.98), 0.35, 0.28, 14, 2, 2, 0.02, 2.0, False)
        tiles["GLOW_MAIN"]       = _make_tile_glow(sz, anu_cyan, (0.04, 0.42, 0.68), anu_hot, 22.0, 15)
        tiles["ARMOR_VEIN"]      = _make_tile_vein_armor(sz, (0.82, 0.86, 0.90), (0.46, 0.52, 0.58), anu_cyan, anu_hot, 0.20, 0.25, 16, count=10)
        tiles["GUNMETAL"]        = _make_tile_armor(sz, (0.28, 0.32, 0.37), (0.12, 0.15, 0.19), (0.58, 0.64, 0.70), 0.82, 0.32, 17, 2, 2, 0.05, 2.6, True)
        tiles["LEATHER"]         = _make_tile_leather(sz, (0.22, 0.24, 0.27), (0.10, 0.11, 0.14), 18)
        tiles["BLADE"]           = _make_tile_blade(sz, (0.20, 0.26, 0.32), (0.15, 0.68, 0.92), anu_cyan, anu_hot, 0.55, 19, 0.20)
        tiles["SPECIAL_A"]       = _make_tile_optical_lens(sz)
        tiles["SPECIAL_B"]       = _make_tile_vents(sz, (0.84, 0.87, 0.90), (0.10, 0.13, 0.18), anu_cyan, 20)
        tiles["DARK_VISOR"]      = _make_tile_armor(sz, (0.05, 0.09, 0.14), (0.02, 0.04, 0.07), (0.20, 0.42, 0.55), 0.55, 0.08, 21, 1, 1, 0.0, 0.5, False)
        tiles["SILVER_EDGE"]     = _make_tile_armor(sz, (0.76, 0.80, 0.86), (0.45, 0.50, 0.56), (0.95, 0.97, 1.00), 0.94, 0.18, 22, 1, 1, 0.03, 1.2, False)
        tiles["GLOW_ALT"]        = _make_tile_glow(sz, anu_gold_hi, anu_gold, (1.0, 0.97, 0.85), 14.0, 23)
        tiles["ARMOR_SECONDARY"] = _make_tile_armor(sz, (0.64, 0.69, 0.75), (0.36, 0.41, 0.48), (0.88, 0.92, 0.96), 0.28, 0.30, 24, 2, 2, 0.03, 2.4, False)
        tiles["DARK_RECESS"]     = _make_tile_armor(sz, (0.08, 0.10, 0.13), (0.03, 0.04, 0.06), (0.16, 0.20, 0.26), 0.35, 0.62, 25, 1, 1, 0.0, 0.8, False)

    elif unit_id == "anu_inf_stealth":
        tiles["ARMOR_MAIN"]      = _make_tile_armor(sz, (0.88, 0.90, 0.93), (0.50, 0.55, 0.62), (0.99, 1.00, 1.00), 0.16, 0.26, 31, 2, 2, 0.03, 2.7, False)
        tiles["UNDERSUIT"]       = _make_tile_weave(sz, (0.16, 0.19, 0.24), (0.08, 0.10, 0.13), 0.28, 0.56, 22, 32, hex_like=True)
        tiles["TRIM_METAL"]      = _make_tile_armor(sz, anu_gold, (0.48, 0.35, 0.12), anu_gold_hi, 0.93, 0.22, 33, 2, 1, 0.03, 2.0, False)
        tiles["CLOTH"]           = _make_tile_weave(sz, (0.18, 0.30, 0.40), (0.08, 0.14, 0.20), 0.06, 0.80, 26, 34, hex_like=False)
        tiles["GLOW_MAIN"]       = _make_tile_glow(sz, anu_cyan, (0.06, 0.45, 0.72), anu_hot, 20.0, 35)
        tiles["ARMOR_VEIN"]      = _make_tile_vein_armor(sz, (0.82, 0.86, 0.90), (0.42, 0.48, 0.56), anu_cyan, anu_hot, 0.20, 0.26, 36, count=12)
        tiles["GUNMETAL"]        = _make_tile_armor(sz, (0.26, 0.30, 0.36), (0.12, 0.14, 0.18), (0.56, 0.62, 0.68), 0.80, 0.34, 37, 2, 2, 0.05, 2.4, True)
        tiles["LEATHER"]         = _make_tile_leather(sz, (0.18, 0.20, 0.24), (0.09, 0.10, 0.12), 38)
        tiles["BLADE"]           = _make_tile_blade(sz, (0.22, 0.42, 0.56), (0.14, 0.74, 0.96), anu_cyan, anu_hot, 0.45, 39, 0.08)
        tiles["SPECIAL_A"]       = _make_tile_visor_chevron(sz, (0.04, 0.24, 0.40), anu_cyan, anu_hot)
        tiles["SPECIAL_B"]       = _make_tile_vents(sz, (0.76, 0.81, 0.87), (0.12, 0.16, 0.22), anu_cyan, 40)
        tiles["DARK_VISOR"]      = _make_tile_armor(sz, (0.06, 0.10, 0.16), (0.02, 0.04, 0.08), (0.20, 0.52, 0.68), 0.55, 0.09, 41, 1, 1, 0.0, 0.5, False)
        tiles["SILVER_EDGE"]     = _make_tile_armor(sz, (0.75, 0.79, 0.85), (0.44, 0.49, 0.56), (0.94, 0.97, 1.00), 0.92, 0.20, 42, 1, 1, 0.03, 1.2, False)
        tiles["GLOW_ALT"]        = _make_tile_glow(sz, anu_gold_hi, anu_gold, (1.0, 0.96, 0.82), 14.0, 43)
        tiles["ARMOR_SECONDARY"] = _make_tile_armor(sz, (0.58, 0.64, 0.71), (0.32, 0.37, 0.44), (0.84, 0.89, 0.94), 0.32, 0.32, 44, 2, 2, 0.04, 2.4, False)
        tiles["DARK_RECESS"]     = _make_tile_armor(sz, (0.08, 0.10, 0.14), (0.03, 0.04, 0.06), (0.15, 0.20, 0.25), 0.25, 0.66, 45, 1, 1, 0.0, 0.8, False)

    elif unit_id == "arc_inf_acolyte":
        tiles["ARMOR_MAIN"]      = _make_tile_armor(sz, (0.17, 0.16, 0.18), (0.07, 0.06, 0.08), (0.42, 0.36, 0.36), 0.84, 0.38, 51, 2, 2, 0.14, 3.0, True)
        tiles["UNDERSUIT"]       = _make_tile_weave(sz, (0.19, 0.08, 0.09), (0.08, 0.03, 0.04), 0.10, 0.80, 24, 52, hex_like=False)
        tiles["TRIM_METAL"]      = _make_tile_armor(sz, arc_bronze, (0.28, 0.20, 0.10), arc_bronze_hi, 0.90, 0.32, 53, 2, 1, 0.08, 2.2, False)
        tiles["CLOTH"]           = _make_tile_tattered(sz, (0.38, 0.08, 0.10), (0.16, 0.03, 0.04), 54)
        tiles["GLOW_MAIN"]       = _make_tile_glow(sz, arc_crimson, (0.46, 0.03, 0.06), (1.0, 0.56, 0.44), 16.0, 55)
        tiles["ARMOR_VEIN"]      = _make_tile_vein_armor(sz, (0.16, 0.15, 0.17), (0.06, 0.05, 0.07), arc_crimson, (1.0, 0.48, 0.42), 0.82, 0.36, 56, count=22)
        tiles["GUNMETAL"]        = _make_tile_armor(sz, (0.24, 0.22, 0.24), (0.10, 0.09, 0.11), (0.50, 0.44, 0.44), 0.86, 0.36, 57, 2, 2, 0.12, 2.8, True)
        tiles["LEATHER"]         = _make_tile_leather(sz, (0.20, 0.12, 0.10), (0.09, 0.05, 0.04), 58)
        tiles["BLADE"]           = _make_tile_blade(sz, (0.12, 0.06, 0.07), (0.42, 0.05, 0.08), arc_crimson, (1.0, 0.56, 0.42), 0.84, 59, 0.46)
        tiles["SPECIAL_A"]       = _make_tile_vein_armor(sz, (0.19, 0.16, 0.17), (0.07, 0.05, 0.06), arc_crimson, (1.0, 0.42, 0.32), 0.80, 0.35, 60, count=26)
        tiles["SPECIAL_B"]       = _make_tile_tattered(sz, (0.44, 0.09, 0.10), (0.14, 0.03, 0.04), 61)
        tiles["DARK_VISOR"]      = _make_tile_armor(sz, (0.06, 0.04, 0.05), (0.02, 0.01, 0.02), (0.28, 0.12, 0.14), 0.55, 0.12, 62, 1, 1, 0.0, 0.5, False)
        tiles["SILVER_EDGE"]     = _make_tile_armor(sz, (0.56, 0.50, 0.48), (0.28, 0.24, 0.24), (0.82, 0.76, 0.74), 0.92, 0.24, 63, 1, 1, 0.08, 1.5, False)
        tiles["GLOW_ALT"]        = _make_tile_glow(sz, (1.0, 0.32, 0.14), (0.58, 0.06, 0.04), (1.0, 0.78, 0.56), 14.0, 64)
        tiles["ARMOR_SECONDARY"] = _make_tile_armor(sz, (0.25, 0.21, 0.21), (0.11, 0.09, 0.10), (0.48, 0.40, 0.38), 0.78, 0.40, 65, 2, 2, 0.10, 2.8, True)
        tiles["DARK_RECESS"]     = _make_tile_armor(sz, (0.06, 0.04, 0.05), (0.02, 0.02, 0.02), (0.12, 0.08, 0.09), 0.20, 0.75, 66, 1, 1, 0.0, 0.8, False)

    elif unit_id == "arc_inf_marksman":
        tiles["ARMOR_MAIN"]      = _make_tile_armor(sz, (0.16, 0.17, 0.19), (0.07, 0.07, 0.09), (0.38, 0.36, 0.40), 0.78, 0.40, 71, 2, 2, 0.09, 2.8, True)
        tiles["UNDERSUIT"]       = _make_tile_weave(sz, (0.14, 0.15, 0.14), (0.07, 0.08, 0.07), 0.14, 0.78, 22, 72, hex_like=True)
        tiles["TRIM_METAL"]      = _make_tile_armor(sz, arc_bronze, (0.28, 0.21, 0.11), arc_bronze_hi, 0.88, 0.34, 73, 2, 1, 0.06, 2.2, False)
        tiles["CLOTH"]           = _make_tile_tattered(sz, (0.19, 0.19, 0.18), (0.08, 0.08, 0.09), 74)
        tiles["GLOW_MAIN"]       = _make_tile_glow(sz, arc_magenta, (0.42, 0.05, 0.46), (1.0, 0.68, 0.96), 22.0, 75)
        tiles["ARMOR_VEIN"]      = _make_tile_vein_armor(sz, (0.15, 0.15, 0.18), (0.06, 0.06, 0.08), arc_magenta, (1.0, 0.56, 0.92), 0.76, 0.36, 76, count=14)
        tiles["GUNMETAL"]        = _make_tile_armor(sz, (0.23, 0.24, 0.27), (0.10, 0.10, 0.13), (0.48, 0.50, 0.54), 0.88, 0.32, 77, 2, 2, 0.08, 2.6, True)
        tiles["LEATHER"]         = _make_tile_leather(sz, (0.25, 0.19, 0.14), (0.12, 0.08, 0.06), 78)
        tiles["BLADE"]           = _make_tile_blade(sz, (0.18, 0.18, 0.22), (0.68, 0.12, 0.68), arc_magenta, (1.0, 0.68, 0.96), 0.72, 79, 0.25)
        tiles["SPECIAL_A"]       = _make_tile_weave(sz, (0.17, 0.18, 0.16), (0.09, 0.10, 0.09), 0.08, 0.84, 24, 80, hex_like=False)
        tiles["SPECIAL_B"]       = _make_tile_glow(sz, (0.94, 0.16, 0.48), (0.38, 0.04, 0.52), (1.0, 0.64, 0.88), 28.0, 81)
        tiles["DARK_VISOR"]      = _make_tile_armor(sz, (0.06, 0.05, 0.08), (0.02, 0.02, 0.03), (0.26, 0.16, 0.28), 0.60, 0.08, 82, 1, 1, 0.0, 0.5, False)
        tiles["SILVER_EDGE"]     = _make_tile_armor(sz, (0.58, 0.58, 0.62), (0.30, 0.30, 0.34), (0.84, 0.84, 0.88), 0.92, 0.24, 83, 1, 1, 0.06, 1.5, False)
        tiles["GLOW_ALT"]        = _make_tile_glow(sz, (0.95, 0.18, 0.32), (0.48, 0.04, 0.14), (1.0, 0.64, 0.66), 16.0, 84)
        tiles["ARMOR_SECONDARY"] = _make_tile_armor(sz, (0.23, 0.22, 0.25), (0.10, 0.10, 0.12), (0.44, 0.42, 0.48), 0.72, 0.42, 85, 2, 2, 0.07, 2.5, True)
        tiles["DARK_RECESS"]     = _make_tile_armor(sz, (0.06, 0.05, 0.07), (0.02, 0.02, 0.03), (0.13, 0.11, 0.15), 0.22, 0.74, 86, 1, 1, 0.0, 0.8, False)

    elif unit_id == "arc_inf_stalker":
        tiles["ARMOR_MAIN"]      = _make_tile_armor(sz, (0.19, 0.19, 0.23), (0.07, 0.07, 0.10), (0.46, 0.44, 0.54), 0.82, 0.34, 91, 2, 2, 0.08, 2.8, False)
        tiles["UNDERSUIT"]       = _make_tile_weave(sz, (0.11, 0.10, 0.14), (0.05, 0.04, 0.07), 0.16, 0.72, 26, 92, hex_like=True)
        tiles["TRIM_METAL"]      = _make_tile_armor(sz, (0.42, 0.36, 0.48), (0.18, 0.14, 0.22), (0.72, 0.64, 0.82), 0.90, 0.26, 93, 2, 1, 0.06, 2.0, False)
        tiles["CLOTH"]           = _make_tile_tattered(sz, (0.28, 0.19, 0.31), (0.11, 0.07, 0.14), 94)
        tiles["GLOW_MAIN"]       = _make_tile_glow(sz, arc_magenta, arc_violet, (1.0, 0.68, 0.98), 18.0, 95)
        tiles["ARMOR_VEIN"]      = _make_tile_vein_armor(sz, (0.16, 0.14, 0.20), (0.06, 0.05, 0.09), arc_magenta, (1.0, 0.60, 0.96), 0.78, 0.34, 96, count=16)
        tiles["GUNMETAL"]        = _make_tile_armor(sz, (0.24, 0.23, 0.28), (0.10, 0.10, 0.14), (0.50, 0.48, 0.58), 0.86, 0.30, 97, 2, 2, 0.07, 2.6, True)
        tiles["LEATHER"]         = _make_tile_leather(sz, (0.24, 0.17, 0.14), (0.10, 0.07, 0.06), 98)
        tiles["BLADE"]           = _make_tile_blade(sz, (0.09, 0.07, 0.12), (0.28, 0.08, 0.34), (0.90, 0.18, 0.62), (1.0, 0.64, 0.92), 0.86, 99, 0.52)
        tiles["SPECIAL_A"]       = _make_tile_tattered(sz, (0.28, 0.18, 0.33), (0.10, 0.06, 0.14), 100)
        tiles["SPECIAL_B"]       = _make_tile_blade(sz, (0.08, 0.06, 0.11), (0.24, 0.07, 0.32), (0.92, 0.16, 0.58), (1.0, 0.62, 0.90), 0.86, 101, 0.54)
        tiles["DARK_VISOR"]      = _make_tile_armor(sz, (0.05, 0.04, 0.07), (0.02, 0.02, 0.03), (0.26, 0.18, 0.32), 0.58, 0.10, 102, 1, 1, 0.0, 0.5, False)
        tiles["SILVER_EDGE"]     = _make_tile_armor(sz, (0.62, 0.58, 0.68), (0.32, 0.30, 0.38), (0.86, 0.82, 0.92), 0.92, 0.22, 103, 1, 1, 0.06, 1.5, False)
        tiles["GLOW_ALT"]        = _make_tile_glow(sz, (0.95, 0.18, 0.44), (0.46, 0.05, 0.24), (1.0, 0.66, 0.82), 14.0, 104)
        tiles["ARMOR_SECONDARY"] = _make_tile_armor(sz, (0.26, 0.24, 0.30), (0.11, 0.10, 0.14), (0.48, 0.45, 0.56), 0.74, 0.38, 105, 2, 2, 0.06, 2.5, False)
        tiles["DARK_RECESS"]     = _make_tile_armor(sz, (0.06, 0.04, 0.07), (0.02, 0.02, 0.03), (0.13, 0.09, 0.16), 0.20, 0.76, 106, 1, 1, 0.0, 0.8, False)

    else:  # arc_inf_warlock
        tiles["ARMOR_MAIN"]      = _make_tile_armor(sz, (0.16, 0.15, 0.19), (0.06, 0.05, 0.09), (0.44, 0.38, 0.32), 0.80, 0.36, 111, 2, 2, 0.08, 2.8, False)
        tiles["UNDERSUIT"]       = _make_tile_weave(sz, (0.14, 0.10, 0.16), (0.06, 0.04, 0.08), 0.10, 0.84, 24, 112, hex_like=False)
        tiles["TRIM_METAL"]      = _make_tile_armor(sz, (0.72, 0.56, 0.26), (0.34, 0.24, 0.10), (0.96, 0.80, 0.42), 0.92, 0.26, 113, 2, 1, 0.05, 2.4, False)
        tiles["CLOTH"]           = _make_tile_tattered(sz, (0.17, 0.14, 0.20), (0.07, 0.05, 0.09), 114)
        tiles["GLOW_MAIN"]       = _make_tile_glow(sz, (0.95, 0.24, 0.62), (0.44, 0.04, 0.46), (1.0, 0.72, 0.92), 18.0, 115)
        tiles["ARMOR_VEIN"]      = _make_tile_vein_armor(sz, (0.15, 0.13, 0.18), (0.06, 0.05, 0.08), (0.88, 0.22, 0.64), (1.0, 0.62, 0.90), 0.78, 0.34, 116, count=20)
        tiles["GUNMETAL"]        = _make_tile_armor(sz, (0.22, 0.20, 0.26), (0.09, 0.08, 0.12), (0.48, 0.44, 0.54), 0.86, 0.32, 117, 2, 2, 0.07, 2.6, True)
        tiles["LEATHER"]         = _make_tile_leather(sz, (0.26, 0.12, 0.14), (0.11, 0.05, 0.06), 118)
        tiles["BLADE"]           = _make_tile_blade(sz, (0.18, 0.12, 0.22), (0.64, 0.12, 0.56), (0.96, 0.26, 0.66), (1.0, 0.70, 0.94), 0.72, 119, 0.28)
        tiles["SPECIAL_A"]       = _make_tile_rune_stole(sz)
        tiles["SPECIAL_B"]       = _make_tile_horn(sz)
        tiles["DARK_VISOR"]      = _make_tile_armor(sz, (0.05, 0.04, 0.07), (0.02, 0.01, 0.03), (0.26, 0.16, 0.28), 0.55, 0.12, 122, 1, 1, 0.0, 0.5, False)
        tiles["SILVER_EDGE"]     = _make_tile_armor(sz, (0.64, 0.58, 0.64), (0.34, 0.30, 0.36), (0.88, 0.82, 0.88), 0.92, 0.22, 123, 1, 1, 0.06, 1.5, False)
        tiles["GLOW_ALT"]        = _make_tile_glow(sz, (0.66, 0.22, 0.98), (0.26, 0.04, 0.52), (0.96, 0.74, 1.0), 16.0, 124)
        tiles["ARMOR_SECONDARY"] = _make_tile_armor(sz, (0.28, 0.12, 0.16), (0.13, 0.05, 0.08), (0.58, 0.32, 0.36), 0.42, 0.56, 125, 2, 2, 0.05, 2.2, False)
        tiles["DARK_RECESS"]     = _make_tile_armor(sz, (0.05, 0.04, 0.06), (0.02, 0.01, 0.02), (0.12, 0.08, 0.14), 0.18, 0.82, 126, 1, 1, 0.0, 0.8, False)

    # Assemble 4x4 atlases
    albedo = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)
    metallic = np.zeros((ATLAS_RES, ATLAS_RES), dtype=np.float32)
    roughness = np.ones((ATLAS_RES, ATLAS_RES), dtype=np.float32) * 0.5
    normal = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)
    normal[..., 0] = 0.5
    normal[..., 1] = 0.5
    normal[..., 2] = 1.0
    emissive = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)

    for zname, (col, row) in ZONES.items():
        t = tiles[zname]
        x0, x1 = col * sz, (col + 1) * sz
        y0, y1 = row * sz, (row + 1) * sz
        albedo[y0:y1, x0:x1] = t["albedo"]
        metallic[y0:y1, x0:x1] = t["metallic"]
        roughness[y0:y1, x0:x1] = t["roughness"]
        normal[y0:y1, x0:x1] = t["normal"]
        emissive[y0:y1, x0:x1] = t["emissive"]

    paths: Dict[str, pathlib.Path] = {}
    def _save_rgb(name: str, arr: np.ndarray) -> pathlib.Path:
        p = out_dir / f"{unit_id}_{name}.png"
        u8 = np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8)
        Image.fromarray(u8, mode="RGB").save(p, format="PNG", optimize=True, compress_level=9)
        return p

    def _save_gray_rgb(name: str, arr: np.ndarray) -> pathlib.Path:
        rgb = np.repeat(arr[..., None], 3, axis=-1)
        return _save_rgb(name, rgb)

    paths["albedo"] = _save_rgb("albedo", albedo)
    paths["metallic"] = _save_gray_rgb("metallic", metallic)
    paths["roughness"] = _save_gray_rgb("roughness", roughness)
    paths["normal"] = _save_rgb("normal", normal)
    paths["emissive"] = _save_rgb("emissive", emissive)
    return paths


# ---------------------------------------------------------------------------
# UV Zone Mapping & BMesh Geometry Helpers
# ---------------------------------------------------------------------------

def tile_uv(zone: str, u: float, v: float, clamp: bool = True) -> Tuple[float, float]:
    """Map local (u, v) in [0,1] into padded tile UV inside Blender UV space (V=0 bottom)."""
    if clamp:
        u = max(0.0, min(1.0, u))
        v = max(0.0, min(1.0, v))
    else:
        u = u % 1.0
        v = v % 1.0
    col, row_pil = ZONES[zone]
    row_uv = (TILE_GRID - 1) - row_pil
    u0 = col * TILE_UV + TILE_PAD
    u1 = (col + 1) * TILE_UV - TILE_PAD
    v0 = row_uv * TILE_UV + TILE_PAD
    v1 = (row_uv + 1) * TILE_UV - TILE_PAD
    return (u0 + u * (u1 - u0), v0 + v * (v1 - v0))


def _ensure_uv(bm: bmesh.types.BMesh):
    layer = bm.loops.layers.uv.get("UVMap")
    if layer is None:
        layer = bm.loops.layers.uv.new("UVMap")
    return layer


def _assign_box_uv(bm: bmesh.types.BMesh, faces: Sequence[bmesh.types.BMFace], zone: str, scale: float = 2.0):
    uv_layer = _ensure_uv(bm)
    for f in faces:
        f.smooth = True
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                lu, lv = co.x * scale + 0.5, co.y * scale + 0.5
            elif ax >= ay:
                lu, lv = co.y * scale + 0.5, co.z * scale + 0.5
            else:
                lu, lv = co.x * scale + 0.5, co.z * scale + 0.5
            # Ping-pong wrap to avoid harsh tile seams
            lu = abs(((lu % 2.0) - 1.0))
            lv = abs(((lv % 2.0) - 1.0))
            loop[uv_layer].uv = tile_uv(zone, lu, lv, clamp=True)


def _parallel_transport_frames(pts: Sequence[Vector]) -> List[Tuple[Vector, Vector, Vector]]:
    n = len(pts)
    tangents: List[Vector] = []
    for i in range(n):
        if i == 0:
            t = (pts[1] - pts[0])
        elif i == n - 1:
            t = (pts[-1] - pts[-2])
        else:
            t = (pts[i + 1] - pts[i - 1])
        tangents.append(t.normalized() if t.length > 1e-6 else Vector((0, 0, 1)))
    t0 = tangents[0]
    ref = Vector((0, 1, 0)) if abs(t0.y) < 0.85 else Vector((1, 0, 0))
    norm = t0.cross(ref).normalized()
    binorm = t0.cross(norm).normalized()
    frames = [(t0, norm, binorm)]
    for i in range(1, n):
        ti = tangents[i]
        axis = frames[-1][0].cross(ti)
        if axis.length > 1e-6:
            ang = math.acos(max(-1.0, min(1.0, frames[-1][0].dot(ti))))
            rot = Matrix.Rotation(ang, 3, axis.normalized())
            norm = (rot @ norm).normalized()
            binorm = ti.cross(norm).normalized()
        frames.append((ti, norm, binorm))
    return frames


def add_loft(
    bm: bmesh.types.BMesh,
    rings: Sequence[Sequence[Vector]],
    zone: str,
    close_u: bool = True,
    cap_bottom: bool = True,
    cap_top: bool = True,
    uv_flip_v: bool = False,
    smooth: bool = True,
) -> List[bmesh.types.BMFace]:
    uv_layer = _ensure_uv(bm)
    nr = len(rings)
    ns = len(rings[0])
    verts = [[bm.verts.new(p) for p in ring] for ring in rings]
    faces: List[bmesh.types.BMFace] = []
    col_count = ns if close_u else (ns - 1)
    for r in range(nr - 1):
        v0 = r / max(nr - 1, 1)
        v1 = (r + 1) / max(nr - 1, 1)
        if uv_flip_v:
            v0, v1 = 1.0 - v0, 1.0 - v1
        for s in range(col_count):
            s_next = (s + 1) % ns
            u0 = s / max(col_count, 1)
            u1 = (s + 1) / max(col_count, 1)
            try:
                f = bm.faces.new((verts[r][s], verts[r][s_next], verts[r + 1][s_next], verts[r + 1][s]))
                f.smooth = smooth
                uvs = [tile_uv(zone, u0, v0), tile_uv(zone, u1, v0), tile_uv(zone, u1, v1), tile_uv(zone, u0, v1)]
                for lp, uv in zip(f.loops, uvs):
                    lp[uv_layer].uv = uv
                faces.append(f)
            except ValueError:
                pass
    if close_u and cap_bottom and ns >= 3:
        c = sum(rings[0], Vector((0, 0, 0))) / ns
        cv = bm.verts.new(c)
        for s in range(ns):
            sn = (s + 1) % ns
            try:
                f = bm.faces.new((verts[0][sn], verts[0][s], cv))
                f.smooth = smooth
                for lp in f.loops:
                    lp[uv_layer].uv = tile_uv(zone, 0.5, 0.05)
                faces.append(f)
            except ValueError:
                pass
    if close_u and cap_top and ns >= 3:
        c = sum(rings[-1], Vector((0, 0, 0))) / ns
        cv = bm.verts.new(c)
        for s in range(ns):
            sn = (s + 1) % ns
            try:
                f = bm.faces.new((verts[-1][s], verts[-1][sn], cv))
                f.smooth = smooth
                for lp in f.loops:
                    lp[uv_layer].uv = tile_uv(zone, 0.5, 0.95)
                faces.append(f)
            except ValueError:
                pass
    return faces


def make_ellipse_ring(center: Vector, rx: float, ry: float, sides: int, rot_euler=(0.0, 0.0, 0.0),
                      front_pinch: float = 0.0, sq_power: float = 1.0, wave_amp: float = 0.0, wave_freq: int = 0) -> List[Vector]:
    rot = Euler(rot_euler, "XYZ").to_matrix()
    pts: List[Vector] = []
    for i in range(sides):
        ang = (i / sides) * math.tau
        ca = math.cos(ang)
        sa = math.sin(ang)
        if sq_power != 1.0:
            ca = math.copysign(abs(ca) ** sq_power, ca)
            sa = math.copysign(abs(sa) ** sq_power, sa)
        r_mod = 1.0 + (wave_amp * math.cos(ang * wave_freq) if wave_freq > 0 else 0.0)
        x = ca * rx * r_mod
        y = sa * ry * r_mod
        if front_pinch != 0.0 and sa < 0.0:
            # Sharpen front (-Y) edge like breastplate/helm ridge
            x *= (1.0 - front_pinch * (-sa) * 0.28)
            y -= front_pinch * ((-sa) ** 1.6) * ry * 0.22
        pts.append(center + rot @ Vector((x, y, 0.0)))
    return pts


def add_tube(
    bm: bmesh.types.BMesh,
    pts: Sequence[Vector],
    radii: Sequence[Tuple[float, float] | float],
    sides: int,
    zone: str,
    cap_bottom: bool = True,
    cap_top: bool = True,
    sq_power: float = 1.0,
    rib_amp: float = 0.0,
    smooth: bool = True,
) -> List[bmesh.types.BMFace]:
    frames = _parallel_transport_frames(pts)
    if isinstance(radii, (int, float)):
        radii_seq = [float(radii)] * len(pts)
    else:
        radii_seq = list(radii)
    rings: List[List[Vector]] = []
    for i, (p, (t, n, b)) in enumerate(zip(pts, frames)):
        r = radii_seq[min(i, len(radii_seq) - 1)]
        rx, ry = (r, r) if isinstance(r, (int, float)) else r
        if rib_amp != 0.0:
            m = 1.0 + rib_amp * math.sin(i * 1.9)
            rx *= m
            ry *= m
        ring: List[Vector] = []
        for s in range(sides):
            ang = (s / sides) * math.tau
            ca, sa = math.cos(ang), math.sin(ang)
            if sq_power != 1.0:
                ca = math.copysign(abs(ca) ** sq_power, ca)
                sa = math.copysign(abs(sa) ** sq_power, sa)
            ring.append(p + n * (ca * rx) + b * (sa * ry))
        rings.append(ring)
    return add_loft(bm, rings, zone, True, cap_bottom, cap_top, smooth=smooth)


def add_beveled_box(
    bm: bmesh.types.BMesh,
    center: Vector,
    size: Tuple[float, float, float],
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    bevel: float = 0.012,
    segs: int = 2,
    taper_top: Tuple[float, float] = (1.0, 1.0),
    arch_y: float = 0.0,
    uv_scale: float = 2.6,
) -> List[bmesh.types.BMFace]:
    temp = bmesh.new()
    bmesh.ops.create_cube(temp, size=1.0)
    sx, sy, sz = size
    for v in temp.verts:
        x = v.co.x * sx
        y = v.co.y * sy
        z = v.co.z * sz
        if z > 0:
            x *= taper_top[0]
            y *= taper_top[1]
        if arch_y != 0.0:
            y -= arch_y * (1.0 - (v.co.x * 2.0) ** 2)
        v.co = Vector((x, y, z))
    if bevel > 0.0:
        b_amt = min(bevel, min(sx, sy, sz) * 0.42)
        bmesh.ops.bevel(temp, geom=list(temp.edges), offset=b_amt, segments=segs,
                        affect='EDGES', clamp_overlap=True, profile=0.55)
    xf = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(temp, matrix=xf, verts=list(temp.verts))
    # Copy into main bm
    uv_layer = _ensure_uv(bm)
    vmap = {v: bm.verts.new(v.co) for v in temp.verts}
    new_faces = []
    for f in temp.faces:
        nf = bm.faces.new([vmap[v] for v in f.verts])
        nf.smooth = True
        new_faces.append(nf)
    bm.normal_update()
    _assign_box_uv(bm, new_faces, zone, scale=uv_scale)
    temp.free()
    return new_faces


def add_sphere(
    bm: bmesh.types.BMesh,
    center: Vector,
    radii: Tuple[float, float, float] | float,
    zone: str,
    segs: int = 20,
    rings: int = 14,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    planar_front_uv: bool = False,
) -> List[bmesh.types.BMFace]:
    temp = bmesh.new()
    bmesh.ops.create_uvsphere(temp, u_segments=segs, v_segments=rings, radius=1.0)
    rx, ry, rz = (radii, radii, radii) if isinstance(radii, (int, float)) else radii
    rot = Euler(rot_euler, "XYZ").to_matrix()
    for v in temp.verts:
        p = Vector((v.co.x * rx, v.co.y * ry, v.co.z * rz))
        v.co = center + rot @ p
    uv_layer = _ensure_uv(bm)
    vmap = {v: bm.verts.new(v.co) for v in temp.verts}
    new_faces = []
    for f in temp.faces:
        nf = bm.faces.new([vmap[v] for v in f.verts])
        nf.smooth = True
        if planar_front_uv:
            for lp in nf.loops:
                local = rot.inverted() @ (lp.vert.co - center)
                lu = 0.5 + local.x / max(2.0 * rx, 1e-4)
                lv = 0.5 + local.z / max(2.0 * rz, 1e-4)
                lp[uv_layer].uv = tile_uv(zone, lu, lv)
        new_faces.append(nf)
    if not planar_front_uv:
        bm.normal_update()
        _assign_box_uv(bm, new_faces, zone, scale=2.2)
    temp.free()
    return new_faces


def add_torus_arc(
    bm: bmesh.types.BMesh,
    center: Vector,
    major_r: float,
    minor_rx: float,
    minor_ry: float,
    maj_segs: int,
    min_segs: int,
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    arc_start: float = 0.0,
    arc_end: float = math.tau,
    rect_power: float = 1.0,
) -> List[bmesh.types.BMFace]:
    closed = abs((arc_end - arc_start) - math.tau) < 1e-3
    rot = Euler(rot_euler, "XYZ").to_matrix()
    rings: List[List[Vector]] = []
    steps = maj_segs if closed else (maj_segs + 1)
    for i in range(steps):
        t = i / maj_segs
        ang = arc_start + t * (arc_end - arc_start)
        ca, sa = math.cos(ang), math.sin(ang)
        rad_dir = Vector((ca, sa, 0.0))
        up_dir = Vector((0.0, 0.0, 1.0))
        c = rad_dir * major_r
        ring: List[Vector] = []
        for j in range(min_segs):
            pa = (j / min_segs) * math.tau
            cp, sp = math.cos(pa), math.sin(pa)
            if rect_power != 1.0:
                cp = math.copysign(abs(cp) ** rect_power, cp)
                sp = math.copysign(abs(sp) ** rect_power, sp)
            ring.append(center + rot @ (c + rad_dir * (cp * minor_rx) + up_dir * (sp * minor_ry)))
        rings.append(ring)
    if closed:
        rings.append(rings[0])
    return add_loft(bm, rings, zone, close_u=True, cap_bottom=not closed, cap_top=not closed, smooth=True)


def add_blade(
    bm: bmesh.types.BMesh,
    base: Vector,
    fwd: Vector,
    edge_dir: Vector,
    length: float,
    widths: Sequence[float],
    thick: float,
    zone: str,
    curve: float = 0.0,
    serrated: float = 0.0,
) -> List[bmesh.types.BMFace]:
    """Diamond cross-section curved/serrated blade. U=0 spine -> U=1 cutting edge."""
    fwd = fwd.normalized()
    edge = (edge_dir - fwd * edge_dir.dot(fwd)).normalized()
    side = fwd.cross(edge).normalized()
    uv_layer = _ensure_uv(bm)

    nr = len(widths)
    rings: List[List[Vector]] = []
    for i in range(nr):
        t = i / max(nr - 1, 1)
        w = widths[i]
        # Curve gracefully toward spine/edge
        c_off = curve * math.sin(t * math.pi * 0.92) * t * length
        center = base + fwd * (t * length) + edge * c_off
        th = thick * (1.0 - 0.80 * (t ** 1.4))
        serr = 0.0
        if serrated > 0.0 and 0.14 < t < 0.90:
            serr = serrated * w * (0.5 + 0.5 * math.sin(t * math.tau * 5.0))
        if i == nr - 1:
            tip = center + edge * (w * 0.15)
            ring = [tip, tip, tip, tip]
        else:
            p_spine = center - edge * (w * 0.28)
            p_s1 = center + edge * (w * 0.18) + side * (th * 0.5)
            p_edge = center + edge * (w * 0.72 + serr)
            p_s2 = center + edge * (w * 0.18) - side * (th * 0.5)
            ring = [p_spine, p_s1, p_edge, p_s2]
        rings.append(ring)

    # Custom UV: U=0 spine, U=1 cutting edge; V=0 base -> V=1 tip
    verts = [[bm.verts.new(p) for p in r] for r in rings]
    u_coords = [0.04, 0.36, 0.98, 0.36]
    faces: List[bmesh.types.BMFace] = []
    for r in range(nr - 1):
        v0 = r / max(nr - 1, 1)
        v1 = (r + 1) / max(nr - 1, 1)
        for s in range(4):
            sn = (s + 1) % 4
            if r == nr - 2:
                # Tip triangles
                try:
                    f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][0]))
                    f.smooth = False
                    f.loops[0][uv_layer].uv = tile_uv(zone, u_coords[s], v0)
                    f.loops[1][uv_layer].uv = tile_uv(zone, u_coords[sn], v0)
                    f.loops[2][uv_layer].uv = tile_uv(zone, 0.85, 0.98)
                    faces.append(f)
                except ValueError:
                    pass
            else:
                try:
                    f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][sn], verts[r + 1][s]))
                    f.smooth = False
                    uvs = [tile_uv(zone, u_coords[s], v0), tile_uv(zone, u_coords[sn], v0),
                           tile_uv(zone, u_coords[sn], v1), tile_uv(zone, u_coords[s], v1)]
                    for lp, uv in zip(f.loops, uvs):
                        lp[uv_layer].uv = uv
                    faces.append(f)
                except ValueError:
                    pass
    return faces


def add_cloth_panel(
    bm: bmesh.types.BMesh,
    cols: int,
    rows: int,
    pos_fn: Callable[[float, float], Vector],
    zone: str,
    thickness: float = 0.012,
    tatter_fn: Optional[Callable[[float], float]] = None,
) -> List[bmesh.types.BMFace]:
    """Double-sided solidified cloth/cape/scarf/tabard with folds & optional tattered hem."""
    uv_layer = _ensure_uv(bm)
    grid_p: List[List[Vector]] = []
    for r in range(rows + 1):
        v = r / rows
        row_pts: List[Vector] = []
        for c in range(cols + 1):
            u = c / cols
            tv = v * (tatter_fn(u) if tatter_fn else 1.0)
            row_pts.append(pos_fn(u, tv))
        grid_p.append(row_pts)

    # Compute vertex normals from surface grid
    front_v: List[List[bmesh.types.BMVert]] = []
    back_v: List[List[bmesh.types.BMVert]] = []
    for r in range(rows + 1):
        fv_row, bv_row = [], []
        for c in range(cols + 1):
            p = grid_p[r][c]
            pu = grid_p[r][min(cols, c + 1)] - grid_p[r][max(0, c - 1)]
            pv = grid_p[min(rows, r + 1)][c] - grid_p[max(0, r - 1)][c]
            n = pu.cross(pv)
            n = n.normalized() if n.length > 1e-6 else Vector((0, 1, 0))
            fv_row.append(bm.verts.new(p + n * (thickness * 0.5)))
            bv_row.append(bm.verts.new(p - n * (thickness * 0.5)))
        front_v.append(fv_row)
        back_v.append(bv_row)

    faces: List[bmesh.types.BMFace] = []
    for r in range(rows):
        v0, v1 = 1.0 - r / rows, 1.0 - (r + 1) / rows  # top=V=1 (clean), hem=V=0 (darkened)
        for c in range(cols):
            u0, u1 = c / cols, (c + 1) / cols
            try:
                ff = bm.faces.new((front_v[r][c], front_v[r][c + 1], front_v[r + 1][c + 1], front_v[r + 1][c]))
                fb = bm.faces.new((back_v[r][c + 1], back_v[r][c], back_v[r + 1][c], back_v[r + 1][c + 1]))
                for f, uvs in (
                    (ff, [tile_uv(zone, u0, v0), tile_uv(zone, u1, v0), tile_uv(zone, u1, v1), tile_uv(zone, u0, v1)]),
                    (fb, [tile_uv(zone, u1, v0), tile_uv(zone, u0, v0), tile_uv(zone, u0, v1), tile_uv(zone, u1, v1)]),
                ):
                    f.smooth = True
                    for lp, uv in zip(f.loops, uvs):
                        lp[uv_layer].uv = uv
                    faces.append(f)
            except ValueError:
                pass
    # Stitch outer rim so solid mesh with zero thin-edge gaps
    def _stitch(a0, a1, b0, b1):
        try:
            f = bm.faces.new((a0, a1, b1, b0))
            f.smooth = True
            for lp in f.loops:
                lp[uv_layer].uv = tile_uv(zone, 0.5, 0.1)
            faces.append(f)
        except ValueError:
            pass

    for c in range(cols):
        _stitch(front_v[0][c + 1], front_v[0][c], back_v[0][c + 1], back_v[0][c])
        _stitch(front_v[rows][c], front_v[rows][c + 1], back_v[rows][c], back_v[rows][c + 1])
    for r in range(rows):
        _stitch(front_v[r][0], front_v[r + 1][0], back_v[r][0], back_v[r + 1][0])
        _stitch(front_v[r + 1][cols], front_v[r][cols], back_v[r + 1][cols], back_v[r][cols])
    return faces


def add_spike(
    bm: bmesh.types.BMesh,
    base: Vector,
    direction: Vector,
    length: float,
    base_r: float,
    zone: str,
    curve_vec: Vector = Vector((0, 0, 0)),
    segs: int = 7,
    sides: int = 8,
    rib_amp: float = 0.0,
):
    d = direction.normalized()
    pts = []
    radii = []
    for i in range(segs):
        t = i / (segs - 1)
        p = base + d * (t * length) + curve_vec * (t * t)
        r = max(0.0025, base_r * ((1.0 - t) ** 0.85))
        pts.append(p)
        radii.append(r)
    add_tube(bm, pts, radii, sides, zone, cap_bottom=True, cap_top=True, rib_amp=rib_amp)


def add_pauldron_dome(
    bm: bmesh.types.BMesh,
    shoulder: Vector,
    side: float,
    scale_xyz: Tuple[float, float, float],
    zone_main: str,
    zone_trim: str,
    layers: int = 2,
    spikes: bool = False,
):
    """Curved armored shoulder dome hugging tightly around the deltoid."""
    sx, sy, sz = scale_xyz
    for layer in range(layers):
        rad_m = 1.0 + layer * 0.10
        v_start = 0.08 + layer * 0.18
        v_end = 0.62 + layer * 0.14
        rings = []
        nr, ns = 6, 12
        for r in range(nr):
            vt = v_start + (r / (nr - 1)) * (v_end - v_start)
            ang_v = vt * math.pi  # wraps smoothly from top-inner down around outer bicep!
            ring = []
            for s in range(ns):
                ut = s / (ns - 1)
                ang_u = -math.pi * 0.56 + ut * math.pi * 1.12
                px = side * (math.sin(ang_v) * sx * rad_m * (0.72 + 0.28 * math.cos(ang_u)))
                py = math.sin(ang_u) * sy * rad_m * (0.55 + 0.45 * math.sin(ang_v))
                pz = math.cos(ang_v) * sz * (1.0 - 0.10 * layer) + 0.015 - layer * 0.022
                ring.append(shoulder + Vector((px, py, pz)))
            rings.append(ring)
        add_loft(bm, rings, zone_main, close_u=False, cap_bottom=False, cap_top=False)
        inner = [[p + Vector((-side * 0.014, 0.0, -0.006)) for p in ring] for ring in rings]
        add_loft(bm, list(reversed(inner)), "DARK_RECESS", close_u=False, cap_bottom=False, cap_top=False)
        add_tube(bm, rings[-1], 0.011, 6, zone_trim, cap_bottom=True, cap_top=True)
    if spikes:
        add_spike(bm, shoulder + Vector((side * sx * 0.58, 0.0, sz * 0.62)),
                  Vector((side * 0.52, 0.02, 0.85)), 0.125, 0.023, zone_main,
                  curve_vec=Vector((side * 0.02, 0.02, 0.01)), sides=7)
        add_spike(bm, shoulder + Vector((side * sx * 0.90, -0.02, sz * 0.25)),
                  Vector((side * 0.85, -0.08, 0.52)), 0.095, 0.018, zone_main, sides=6)


def add_open_hood(
    bm: bmesh.types.BMesh,
    hc: Vector,
    zone_outer: str,
    zone_trim: Optional[str] = None,
    point_h: float = 0.08,
    point_back: float = 0.16,
    brow_fwd: float = 0.125,
    width: float = 0.148,
):
    """
    Foolproof open-front U-shaped gothic/tactical hood.
    Sweeps from the open front rim (brow peak -> cheeks -> collar sides) back to a pointed trailing cowl!
    Mathematically NEVER blocks the face, eyes, respirator, half-mask, or temple horns.
    """
    def hood_pos(u: float, v: float) -> Vector:
        # u=0..1 -> t in [-1, 1] (right collar -> brow peak -> left collar)
        t = u * 2.0 - 1.0
        at = abs(t)
        # Front rim curve (frames eyes/cheeks cleanly while leaving center face open!)
        rx = t * width * (1.0 - 0.10 * t * t)
        ry = -brow_fwd + (brow_fwd + 0.025) * (t * t)
        rz = hc.z + 0.155 - 0.285 * (t * t)
        rim = Vector((rx, ry, rz))

        # Back spine / pointed cowl peak
        bx = t * width * 0.16
        by = 0.145 + point_back * (1.0 - t * t)
        bz = hc.z + 0.135 - 0.255 * (t * t) + point_h * ((1.0 - t * t) ** 1.3)
        back = Vector((bx, by, bz))

        p = rim.lerp(back, v)
        # Smooth skull dome bulge around the middle
        bulge = math.sin(v * math.pi)
        p.x += math.copysign(math.sin(at * math.pi * 0.5), t) * 0.055 * bulge * (1.0 - 0.35 * at)
        p.z += 0.045 * bulge * (1.0 - t * t)
        p.y += 0.028 * bulge * (1.0 - t * t)
        return p

    add_cloth_panel(bm, 12, 8, hood_pos, zone_outer, thickness=0.018)
    # Crisp rolled rim trim framing the hood face opening!
    if zone_trim:
        rim_pts = [hood_pos(i / 12.0, 0.0) for i in range(13)]
        add_tube(bm, rim_pts, 0.013, 6, zone_trim, cap_bottom=True, cap_top=True)


# ---------------------------------------------------------------------------
# Heroic Humanoid Rig Builder (Legs, Torso, Arms, Head)
# ---------------------------------------------------------------------------

def build_humanoid_core(
    bm: bmesh.types.BMesh,
    stance: Dict[str, float],
    zones: Dict[str, str],
    bulk: float = 1.0,
    robe_legs: bool = False,
) -> Dict[str, Vector]:
    """
    Constructs sculpted anatomical heroic base body (~1.84m before helm crests).
    Blender convention: faces -Y, UP is +Z, RIGHT arm is -X, LEFT arm is +X.
    """
    pelvis_z = stance.get("pelvis_z", 0.94)
    st_x = stance.get("foot_x", 0.185)
    l_fwd = stance.get("l_foot_y", -0.09)
    r_fwd = stance.get("r_foot_y", 0.07)
    waist_z = pelvis_z + 0.16
    chest_z = pelvis_z + 0.41
    sh_z = pelvis_z + 0.54
    neck_z = sh_z + 0.08
    head_z = neck_z + 0.165

    foot_anchors = {}
    for side, fy in ((-1.0, r_fwd), (1.0, l_fwd)):
        hip = Vector((side * 0.112 * bulk, 0.0, pelvis_z))
        knee = Vector((side * (0.150 + 0.018 * bulk), fy * 0.62 - 0.055, 0.51))
        ankle = Vector((side * st_x, fy, 0.095))
        foot_anchors["r_foot" if side < 0 else "l_foot"] = ankle

        if not robe_legs:
            # Muscular/armored thigh
            th_pts = [hip, hip.lerp(knee, 0.35) + Vector((side * 0.014, -0.018, 0)),
                      hip.lerp(knee, 0.72) + Vector((0, -0.012, 0)), knee]
            th_rad = [(0.100 * bulk, 0.106 * bulk), (0.092 * bulk, 0.098 * bulk),
                      (0.076 * bulk, 0.082 * bulk), (0.064 * bulk, 0.068 * bulk)]
            add_tube(bm, th_pts, th_rad, 12, zones["thigh"], sq_power=0.86)
            mid_th = hip.lerp(knee, 0.46) + Vector((side * 0.030 * bulk, -0.048 * bulk, 0.0))
            add_beveled_box(bm, mid_th, (0.102 * bulk, 0.056 * bulk, 0.25), zones["armor"],
                            rot_euler=(0.14, side * -0.10, side * -0.18), bevel=0.016,
                            taper_top=(1.14, 1.0), arch_y=0.018)
            add_beveled_box(bm, knee + Vector((0.0, -0.064 * bulk, 0.005)),
                            (0.094 * bulk, 0.056 * bulk, 0.104), zones["armor_sec"],
                            rot_euler=(0.10, 0.0, side * -0.12), bevel=0.018, taper_top=(0.86, 0.90), arch_y=0.018)
            # Athletic calf & armored greave
            sh_pts = [knee, knee.lerp(ankle, 0.30) + Vector((side * 0.010, 0.022, 0)),
                      knee.lerp(ankle, 0.70) + Vector((0, 0.006, 0)), ankle]
            sh_rad = [(0.066 * bulk, 0.070 * bulk), (0.074 * bulk, 0.082 * bulk),
                      (0.056 * bulk, 0.062 * bulk), (0.048 * bulk, 0.054 * bulk)]
            add_tube(bm, sh_pts, sh_rad, 12, zones["greave"], sq_power=0.86)
            mid_sh = knee.lerp(ankle, 0.48) + Vector((0.0, -0.046 * bulk, 0.0))
            add_beveled_box(bm, mid_sh, (0.084 * bulk, 0.046 * bulk, 0.27), zones["armor"],
                            rot_euler=(-0.08, 0.0, side * -0.14), bevel=0.014,
                            taper_top=(1.16, 1.0), arch_y=0.016)

        # Heavy grounded tactical boot (sole flat at Z=0.0!)
        boot_rot = (0.0, 0.0, side * -0.19)
        add_beveled_box(bm, Vector((ankle.x, ankle.y - 0.042, 0.036)),
                        (0.114 * bulk, 0.255, 0.072), zones["boot"],
                        rot_euler=boot_rot, bevel=0.018, taper_top=(0.84, 0.78))
        add_beveled_box(bm, Vector((ankle.x + side * 0.016, ankle.y - 0.130, 0.046)),
                        (0.100 * bulk, 0.112, 0.068), zones["armor_sec"],
                        rot_euler=(0.14, 0.0, side * -0.19), bevel=0.016, taper_top=(0.76, 0.70))
        add_tube(bm, [ankle + Vector((0, 0, -0.04)), ankle + Vector((0, 0, 0.06))],
                 [(0.062 * bulk, 0.072 * bulk), (0.064 * bulk, 0.070 * bulk)], 10, zones["armor_sec"])

    # Strong heroic V-taper torso
    torso_rings = [
        make_ellipse_ring(Vector((0, 0.00, pelvis_z - 0.08)), 0.156 * bulk, 0.116 * bulk, 16, sq_power=0.86),
        make_ellipse_ring(Vector((0, 0.00, pelvis_z + 0.03)), 0.168 * bulk, 0.124 * bulk, 16, sq_power=0.84),
        make_ellipse_ring(Vector((0, -0.006, waist_z)),       0.142 * bulk, 0.106 * bulk, 16, sq_power=0.86),
        make_ellipse_ring(Vector((0, -0.016, waist_z + 0.12)),0.178 * bulk, 0.128 * bulk, 16, sq_power=0.82, front_pinch=0.40),
        make_ellipse_ring(Vector((0, -0.022, chest_z)),       0.220 * bulk, 0.144 * bulk, 16, sq_power=0.80, front_pinch=0.60),
        make_ellipse_ring(Vector((0, -0.010, sh_z - 0.02)),   0.232 * bulk, 0.132 * bulk, 16, sq_power=0.82, front_pinch=0.35),
        make_ellipse_ring(Vector((0, 0.005, neck_z - 0.02)),  0.098 * bulk, 0.088 * bulk, 16),
    ]
    add_loft(bm, torso_rings, zones["undersuit"], True, True, True)
    add_tube(bm, [Vector((0, 0.005, neck_z - 0.04)), Vector((0, -0.005, neck_z + 0.09))],
             [(0.068, 0.072), (0.058, 0.064)], 12, zones["undersuit"])

    # Angled twin-pectoral sculpted chestplate (heroic silhouette instead of flat rectangle!)
    for side in (-1.0, 1.0):
        add_beveled_box(bm, Vector((side * 0.082 * bulk, -0.108 * bulk, chest_z - 0.005)),
                        (0.168 * bulk, 0.104 * bulk, 0.195), zones["armor"],
                        rot_euler=(-0.16, side * 0.14, side * -0.22), bevel=0.026, segs=2, taper_top=(1.12, 0.90), arch_y=0.026)
    # Tapered sternal ab plates
    add_beveled_box(bm, Vector((0, -0.098 * bulk, waist_z + 0.09)),
                    (0.190 * bulk, 0.074 * bulk, 0.145), zones["armor_sec"],
                    rot_euler=(0.06, 0.0, 0.0), bevel=0.018, segs=2, taper_top=(1.22, 1.0), arch_y=0.020)
    # Back carapace
    add_beveled_box(bm, Vector((0, 0.102 * bulk, chest_z - 0.02)),
                    (0.310 * bulk, 0.100 * bulk, 0.270), zones["armor_sec"],
                    rot_euler=(0.08, 0.0, 0.0), bevel=0.024, segs=2, taper_top=(1.18, 0.90), arch_y=-0.028)

    # Belt + diamond buckle
    add_tube(bm, [Vector((0, -0.005, pelvis_z + 0.048)), Vector((0, -0.005, pelvis_z + 0.118))],
             [(0.178 * bulk, 0.136 * bulk), (0.172 * bulk, 0.130 * bulk)], 16, zones["belt"], sq_power=0.84)
    add_beveled_box(bm, Vector((0, -0.140 * bulk, pelvis_z + 0.082)),
                    (0.086 * bulk, 0.038, 0.080), zones["trim"],
                    rot_euler=(0.0, math.pi * 0.25, 0.0), bevel=0.010, segs=1)

    return {
        "pelvis": Vector((0, 0, pelvis_z)),
        "waist": Vector((0, 0, waist_z)),
        "chest": Vector((0, -0.02, chest_z)),
        "sh_r": Vector((-0.256 * bulk, 0.0, sh_z - 0.015)),
        "sh_l": Vector(( 0.256 * bulk, 0.0, sh_z - 0.015)),
        "neck": Vector((0, 0.0, neck_z)),
        "head": Vector((0, -0.01, head_z)),
        **foot_anchors,
    }


def add_arm(
    bm: bmesh.types.BMesh,
    shoulder: Vector,
    elbow: Vector,
    wrist: Vector,
    zones: Dict[str, str],
    bulk: float = 1.0,
) -> Tuple[Vector, Vector, Vector, Vector]:
    fore = (wrist - elbow).normalized()
    add_tube(bm, [shoulder, shoulder.lerp(elbow, 0.5), elbow],
             [(0.070 * bulk, 0.072 * bulk), (0.062 * bulk, 0.066 * bulk), (0.052 * bulk, 0.056 * bulk)],
             10, zones["undersuit"])
    add_sphere(bm, elbow + Vector((0, 0.020, 0)), (0.058 * bulk, 0.056 * bulk, 0.060 * bulk),
               zones["armor_sec"], segs=10, rings=8)
    add_tube(bm, [elbow, elbow.lerp(wrist, 0.45), wrist],
             [(0.058 * bulk, 0.060 * bulk), (0.054 * bulk, 0.056 * bulk), (0.042 * bulk, 0.045 * bulk)],
             10, zones["armor"], sq_power=0.86)
    add_tube(bm, [wrist - fore * 0.032, wrist - fore * 0.004],
             [(0.048 * bulk, 0.050 * bulk), (0.044 * bulk, 0.046 * bulk)], 10, zones["trim"])
    hand_side = fore.cross(Vector((0, 0, 1)))
    hand_side = hand_side.normalized() if hand_side.length > 1e-4 else Vector((1, 0, 0))
    hand_up = hand_side.cross(fore).normalized()
    palm = wrist + fore * 0.048
    add_sphere(bm, palm, (0.042 * bulk, 0.048 * bulk, 0.040 * bulk), zones["hand"], segs=10, rings=8)
    add_beveled_box(bm, palm + fore * 0.028 + hand_up * 0.014,
                    (0.054 * bulk, 0.044 * bulk, 0.028 * bulk), zones["armor_sec"], bevel=0.008, segs=1)
    return palm, fore, hand_up, hand_side


def add_helm_head(bm: bmesh.types.BMesh, head_center: Vector, zone_shell: str, zone_face: str,
                  sx: float = 0.102, sy: float = 0.122, sz: float = 0.130):
    add_sphere(bm, head_center, (sx, sy, sz), zone_shell, segs=18, rings=14)
    add_beveled_box(bm, head_center + Vector((0, -sy * 0.54, -sz * 0.34)),
                    (sx * 1.18, sy * 0.72, sz * 0.88), zone_face,
                    rot_euler=(0.18, 0.0, 0.0), bevel=0.022, segs=2, taper_top=(1.18, 1.05), arch_y=0.024)


# ---------------------------------------------------------------------------
# 1. ANU T2 Stealth Sensor Drone (`anu_det_probe`, H=1.30m)
# ---------------------------------------------------------------------------

def build_anu_det_probe(bm: bmesh.types.BMesh):
    c = Vector((0.0, 0.0, 0.65))
    add_sphere(bm, c, (0.345, 0.355, 0.340), "ARMOR_MAIN", segs=28, rings=20)
    add_torus_arc(bm, c, 0.356, 0.016, 0.022, 32, 8, "TRIM_METAL",
                  arc_start=math.radians(-58), arc_end=math.radians(238), rect_power=0.72)
    add_torus_arc(bm, c, 0.352, 0.008, 0.009, 28, 6, "GLOW_MAIN",
                  arc_start=math.radians(-55), arc_end=math.radians(235))
    crown_rings = [
        make_ellipse_ring(c + Vector((0, 0, 0.290)), 0.195, 0.205, 16, sq_power=0.86),
        make_ellipse_ring(c + Vector((0, 0, 0.340)), 0.155, 0.165, 16, sq_power=0.86),
        make_ellipse_ring(c + Vector((0, 0, 0.365)), 0.105, 0.115, 16),
    ]
    add_loft(bm, crown_rings, "SPECIAL_B")
    add_torus_arc(bm, c, 0.352, 0.012, 0.016, 28, 8, "TRIM_METAL",
                  rot_euler=(0.0, math.pi * 0.5, 0.0), arc_start=math.radians(-68), arc_end=math.radians(68), rect_power=0.7)
    add_torus_arc(bm, c, 0.352, 0.012, 0.016, 28, 8, "TRIM_METAL",
                  rot_euler=(0.0, math.pi * 0.5, math.pi), arc_start=math.radians(-68), arc_end=math.radians(68), rect_power=0.7)
    add_sphere(bm, c + Vector((0, 0, -0.32)), (0.145, 0.145, 0.055), "ARMOR_SECONDARY", segs=18, rings=8)
    add_sphere(bm, c + Vector((0, -0.02, -0.355)), (0.072, 0.072, 0.024), "GLOW_MAIN", segs=14, rings=6)

    eye_base = c + Vector((0.0, -0.295, 0.0))
    add_torus_arc(bm, eye_base + Vector((0, -0.025, 0)), 0.168, 0.036, 0.038, 28, 12, "TRIM_METAL",
                  rot_euler=(math.pi * 0.5, 0.0, 0.0), rect_power=0.75)
    add_torus_arc(bm, eye_base + Vector((0, -0.055, 0)), 0.132, 0.018, 0.018, 28, 10, "GUNMETAL",
                  rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_torus_arc(bm, eye_base + Vector((0, -0.068, 0)), 0.106, 0.010, 0.010, 24, 8, "GLOW_MAIN",
                  rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_sphere(bm, eye_base + Vector((0, -0.036, 0)), (0.118, 0.052, 0.118), "SPECIAL_A",
               segs=24, rings=12, planar_front_uv=True)

    for side in (-1.0, 1.0):
        px = side * 0.34
        pod_c = c + Vector((px, 0.0, 0.0))
        add_torus_arc(bm, pod_c, 0.155, 0.026, 0.028, 22, 10, "TRIM_METAL",
                      rot_euler=(0.0, math.pi * 0.5, 0.0), rect_power=0.76)
        add_tube(bm, [pod_c + Vector((side * -0.02, 0, 0)), pod_c + Vector((side * 0.095, 0, 0))],
                 [(0.140, 0.140), (0.088, 0.088)], 18, "ARMOR_MAIN")
        add_torus_arc(bm, pod_c + Vector((side * 0.055, 0, 0)), 0.106, 0.010, 0.012, 20, 8, "GLOW_MAIN",
                      rot_euler=(0.0, math.pi * 0.5, 0.0))
        add_tube(bm, [pod_c + Vector((side * 0.08, 0, 0)), pod_c + Vector((side * 0.255, 0, 0))],
                 [(0.034, 0.034), (0.020, 0.020)], 12, "TRIM_METAL")
        add_sphere(bm, c + Vector((side * 0.585, 0.0, 0.0)), (0.044, 0.044, 0.044), "TRIM_METAL", segs=12, rings=8)
        add_sphere(bm, c + Vector((side * 0.618, 0.0, 0.0)), (0.020, 0.020, 0.020), "GLOW_MAIN", segs=10, rings=6)

    add_torus_arc(bm, c, 0.575, 0.018, 0.022, 48, 8, "TRIM_METAL",
                  rot_euler=(math.pi * 0.5, 0.0, 0.0), rect_power=0.68)
    for i in range(8):
        ang = (i / 8.0) * math.tau
        r_dir = Vector((math.cos(ang), 0.0, math.sin(ang)))
        if abs(r_dir.x) > 0.95:
            continue
        pin_len = 0.068 if abs(r_dir.z) < 0.95 else 0.038
        p0 = c + r_dir * 0.585
        add_tube(bm, [p0 - r_dir * 0.015, p0 + r_dir * pin_len],
                 [(0.019, 0.019), (0.008, 0.008)], 8, "TRIM_METAL")
        add_sphere(bm, p0 + r_dir * (pin_len + 0.006), 0.014, "GLOW_MAIN" if i % 2 == 0 else "SILVER_EDGE", segs=8, rings=6)

    add_torus_arc(bm, c, 0.595, 0.018, 0.030, 44, 8, "TRIM_METAL",
                  rot_euler=(0.08, 0.0, 0.0), arc_start=math.radians(-64), arc_end=math.radians(244), rect_power=0.62)
    add_torus_arc(bm, c, 0.612, 0.006, 0.010, 38, 6, "GLOW_MAIN",
                  rot_euler=(0.08, 0.0, 0.0), arc_start=math.radians(-62), arc_end=math.radians(242))

    # 3 prominent swept finned sensor pods & stabilizers
    add_blade(bm, c + Vector((0, 0.22, 0.20)), Vector((0, 0.62, 0.78)), Vector((0, 0.78, -0.62)),
              0.36, [0.18, 0.16, 0.12, 0.06, 0.012], 0.028, "ARMOR_MAIN", curve=-0.04)
    add_blade(bm, c + Vector((0, 0.26, 0.21)), Vector((0, 0.62, 0.78)), Vector((0, 0.78, -0.62)),
              0.28, [0.044, 0.038, 0.030, 0.018, 0.008], 0.032, "GLOW_MAIN", curve=-0.04)
    for side in (-1.0, 1.0):
        fin_base = c + Vector((side * 0.22, 0.22, -0.14))
        add_blade(bm, fin_base, Vector((side * 0.56, 0.78, -0.26)), Vector((side * 0.22, -0.18, 0.96)),
                  0.38, [0.17, 0.15, 0.10, 0.05, 0.012], 0.026, "ARMOR_MAIN", curve=0.05)
        add_blade(bm, fin_base + Vector((0, 0.02, 0.01)), Vector((side * 0.56, 0.78, -0.26)),
                  Vector((side * 0.22, -0.18, 0.96)),
                  0.30, [0.040, 0.034, 0.024, 0.016, 0.008], 0.030, "GLOW_MAIN", curve=0.05)
        add_tube(bm, [c + Vector((side * 0.16, 0.28, 0.04)), c + Vector((side * 0.23, 0.44, 0.02))],
                 [(0.054, 0.054), (0.028, 0.028)], 12, "GUNMETAL")
        add_sphere(bm, c + Vector((side * 0.23, 0.445, 0.02)), 0.024, "GLOW_MAIN", segs=10, rings=6)
    add_tube(bm, [c + Vector((0, 0.28, -0.02)), c + Vector((0, 0.42, -0.02))],
             [(0.115, 0.115), (0.078, 0.078)], 16, "GUNMETAL")
    add_sphere(bm, c + Vector((0, 0.405, -0.02)), (0.064, 0.026, 0.064), "GLOW_MAIN", segs=14, rings=6)


# ---------------------------------------------------------------------------
# 2. ANU T3 Phase Infiltrator (`anu_inf_stealth`, H=1.88m)
# ---------------------------------------------------------------------------

def build_anu_inf_stealth(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "UNDERSUIT", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_MAIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "UNDERSUIT", "trim": "TRIM_METAL",
        "hand": "UNDERSUIT",
    }
    anc = build_humanoid_core(bm, {"pelvis_z": 0.94, "foot_x": 0.21, "l_foot_y": -0.11, "r_foot_y": 0.09},
                              zones, bulk=1.02, robe_legs=False)
    chest = anc["chest"]
    # Cyan core diamond + gold V-collar armor harness
    add_beveled_box(bm, chest + Vector((0, -0.156, 0.005)), (0.062, 0.026, 0.078), "GLOW_MAIN",
                    rot_euler=(-0.14, math.pi * 0.25, 0.0), bevel=0.008, segs=1)
    for side in (-1.0, 1.0):
        add_beveled_box(bm, chest + Vector((side * 0.115, -0.088, 0.115)),
                        (0.135, 0.085, 0.032), "TRIM_METAL",
                        rot_euler=(-0.18, side * -0.45, side * -0.18), bevel=0.008, segs=1)
        # Cyan thigh & forearm accent strips
        add_beveled_box(bm, Vector((side * 0.215, -0.055, anc["pelvis"].z - 0.19)),
                        (0.016, 0.044, 0.085), "GLOW_MAIN", rot_euler=(0.12, side * -0.12, 0.0), bevel=0.004, segs=1)
        # Sleek angled utility pouches
        add_beveled_box(bm, Vector((side * 0.182, -0.035, anc["pelvis"].z + 0.08)),
                        (0.060, 0.098, 0.088), "ARMOR_SECONDARY", rot_euler=(0, 0, side * 0.15), bevel=0.010)

    # Domed stealth helmet + flush curved V-visor (no floating goggles or top marble!)
    hc = anc["head"]
    add_helm_head(bm, hc, "ARMOR_MAIN", "ARMOR_MAIN", sx=0.102, sy=0.124, sz=0.134)
    # Recessed contoured cyan V-visor flush across the faceplate!
    add_sphere(bm, hc + Vector((0, -0.068, 0.006)), (0.094, 0.068, 0.056), "SPECIAL_A",
               segs=18, rings=12, rot_euler=(0.18, 0.0, 0.0), planar_front_uv=True)
    # Swept aerodynamic pearl & gold dorsal helmet fin
    add_beveled_box(bm, hc + Vector((0, 0.015, 0.124)), (0.032, 0.205, 0.034), "ARMOR_SECONDARY",
                    rot_euler=(-0.18, 0.0, 0.0), bevel=0.009, taper_top=(0.65, 0.85))
    add_beveled_box(bm, hc + Vector((0, 0.015, 0.136)), (0.018, 0.185, 0.014), "TRIM_METAL",
                    rot_euler=(-0.18, 0.0, 0.0), bevel=0.004, segs=1)
    for side in (-1.0, 1.0):
        add_tube(bm, [hc + Vector((side * 0.088, 0.0, 0.010)), hc + Vector((side * 0.118, 0.0, 0.010))],
                 [(0.036, 0.036), (0.028, 0.028)], 12, "ARMOR_SECONDARY")
        add_torus_arc(bm, hc + Vector((side * 0.116, 0.0, 0.010)), 0.022, 0.006, 0.006, 12, 6, "GLOW_MAIN",
                      rot_euler=(0.0, math.pi * 0.5, 0.0))

    # Tightly contoured gold-trimmed pauldrons
    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_dome(bm, sh, side, (0.118, 0.122, 0.098), "ARMOR_MAIN", "TRIM_METAL", layers=2, spikes=False)
        add_sphere(bm, sh + Vector((side * 0.095, -0.025, 0.048)), (0.020, 0.028, 0.016), "GLOW_MAIN", segs=10, rings=6)

    # Prominent swept jump/stealth wing-pack fins matching portrait!
    pack_c = chest + Vector((0, 0.165, 0.05))
    add_beveled_box(bm, pack_c, (0.26, 0.11, 0.25), "ARMOR_SECONDARY", bevel=0.020, taper_top=(1.12, 0.85))
    for side in (-1.0, 1.0):
        add_blade(bm, pack_c + Vector((side * 0.09, 0.01, 0.08)),
                  Vector((side * 0.90, 0.26, -0.18)), Vector((0.0, -0.20, 0.98)),
                  0.58, [0.18, 0.16, 0.12, 0.075, 0.024], 0.036, "SPECIAL_B", curve=-0.03)
        add_blade(bm, pack_c + Vector((side * 0.11, -0.01, 0.02)),
                  Vector((side * 0.90, 0.26, -0.18)), Vector((0.0, -0.20, 0.98)),
                  0.46, [0.036, 0.030, 0.022, 0.014, 0.008], 0.042, "GLOW_MAIN", curve=-0.03)
        add_tube(bm, [pack_c + Vector((side * 0.08, 0.04, -0.10)),
                      pack_c + Vector((side * 0.095, 0.10, -0.24))],
                 [(0.046, 0.046), (0.024, 0.024)], 12, "GUNMETAL")
        add_sphere(bm, pack_c + Vector((side * 0.095, 0.10, -0.24)), (0.028, 0.028, 0.046), "GLOW_MAIN", segs=10, rings=6)

    # Asymmetric sleek cloak scarf sweeping over left shoulder (+X, +Y)!
    add_torus_arc(bm, anc["neck"] + Vector((0, 0.005, 0.005)), 0.104, 0.022, 0.024, 20, 8, "CLOTH",
                  rot_euler=(0.18, 0.06, 0.0))
    def scarf_pos(u: float, v: float) -> Vector:
        x = 0.06 + v * 0.26 + (u - 0.5) * (0.14 + 0.09 * math.sin(v * math.pi))
        y = 0.11 + v * 0.36 + 0.026 * math.sin(u * math.tau * 1.5 + v * 4.0)
        z = (anc["neck"].z + 0.005) - v * 0.78 + 0.04 * (u - 0.5) * v
        return Vector((x, y, z))
    add_cloth_panel(bm, 6, 10, scarf_pos, "CLOTH", thickness=0.012,
                    tatter_fn=lambda u: 0.84 + 0.16 * math.sin(u * math.pi * 2.5))

    # Dynamic heroic dual cyan phase-blade ready pose!
    r_el = anc["sh_r"] + Vector((-0.11, -0.10, -0.24))
    r_wr = r_el + Vector((-0.06, -0.22, -0.12))
    r_palm, _, _, _ = add_arm(bm, anc["sh_r"], r_el, r_wr, zones, bulk=1.0)
    b_dir_r = Vector((-0.38, -0.82, -0.43)).normalized()
    b_edge_r = Vector((0.12, -0.46, 0.88)).normalized()
    add_tube(bm, [r_palm - b_dir_r * 0.12, r_palm + b_dir_r * 0.14], [(0.024, 0.024), (0.032, 0.026)], 10, "GUNMETAL")
    add_beveled_box(bm, r_palm + b_dir_r * 0.13, (0.056, 0.042, 0.105), "TRIM_METAL",
                    rot_euler=(0.45, -0.25, 0.35), bevel=0.008, segs=1)
    add_blade(bm, r_palm + b_dir_r * 0.14, b_dir_r, b_edge_r, 0.74,
              [0.094, 0.106, 0.094, 0.072, 0.042, 0.012], 0.024, "BLADE", curve=0.14)

    l_el = anc["sh_l"] + Vector((0.12, -0.06, -0.22))
    l_wr = l_el + Vector((0.06, -0.20, -0.10))
    l_palm, _, _, _ = add_arm(bm, anc["sh_l"], l_el, l_wr, zones, bulk=1.0)
    b_dir_l = Vector((0.52, -0.78, -0.34)).normalized()
    b_edge_l = Vector((-0.14, -0.40, 0.90)).normalized()
    add_tube(bm, [l_palm - b_dir_l * 0.12, l_palm + b_dir_l * 0.14], [(0.024, 0.024), (0.032, 0.026)], 10, "GUNMETAL")
    add_beveled_box(bm, l_palm + b_dir_l * 0.13, (0.056, 0.042, 0.105), "TRIM_METAL",
                    rot_euler=(0.45, 0.25, -0.35), bevel=0.008, segs=1)
    add_blade(bm, l_palm + b_dir_l * 0.14, b_dir_l, b_edge_l, 0.70,
              [0.088, 0.100, 0.088, 0.068, 0.040, 0.012], 0.024, "BLADE", curve=0.14)


# ---------------------------------------------------------------------------
# 3. Archon T1 Flagellant Acolyte (`arc_inf_acolyte`, H=1.75m)
# ---------------------------------------------------------------------------

def build_arc_inf_acolyte(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "ARMOR_MAIN", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_MAIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "LEATHER", "trim": "TRIM_METAL",
        "hand": "GUNMETAL",
    }
    anc = build_humanoid_core(bm, {"pelvis_z": 0.93, "foot_x": 0.20, "l_foot_y": -0.10, "r_foot_y": 0.08},
                              zones, bulk=1.06, robe_legs=False)
    chest = anc["chest"]
    for i in range(4):
        rz = chest.z - 0.17 + i * 0.068
        rw = 0.24 + i * 0.036
        add_beveled_box(bm, Vector((0, -0.128 - i * 0.008, rz)),
                        (rw, 0.066, 0.058), "ARMOR_VEIN" if i >= 2 else "ARMOR_MAIN",
                        rot_euler=(-0.18, 0.0, 0.0), bevel=0.012, segs=1, arch_y=0.036)
    add_beveled_box(bm, chest + Vector((0, -0.168, 0.02)), (0.054, 0.032, 0.070), "GLOW_MAIN",
                    rot_euler=(-0.14, math.pi * 0.25, 0.0), bevel=0.006, segs=1)
    add_beveled_box(bm, Vector((0, -0.162, anc["pelvis"].z + 0.082)), (0.046, 0.026, 0.054), "GLOW_MAIN",
                    rot_euler=(0.0, math.pi * 0.25, 0.0), bevel=0.005, segs=1)

    def tabard_pos(u: float, v: float) -> Vector:
        x = (u - 0.5) * (0.20 - 0.03 * v)
        y = -0.142 - 0.028 * math.sin(v * math.pi) + 0.016 * math.sin(u * math.tau * 2.0)
        z = (anc["pelvis"].z + 0.06) - v * 0.54
        return Vector((x, y, z))
    add_cloth_panel(bm, 6, 8, tabard_pos, "SPECIAL_B", thickness=0.012,
                    tatter_fn=lambda u: 0.72 + 0.28 * (1.0 - abs(u - 0.5) * 1.4) + 0.08 * math.sin(u * 17.0))
    for side in (-1.0, 1.0):
        add_beveled_box(bm, Vector((side * 0.175, -0.058, anc["pelvis"].z - 0.075)),
                        (0.092, 0.168, 0.245), "ARMOR_VEIN",
                        rot_euler=(0.10, side * -0.26, side * 0.18), bevel=0.014, taper_top=(0.9, 1.1), arch_y=0.016)
        add_beveled_box(bm, Vector((side * 0.185, -0.058, anc["pelvis"].z - 0.075)),
                        (0.098, 0.176, 0.036), "TRIM_METAL",
                        rot_euler=(0.10, side * -0.26, side * 0.18), bevel=0.008, segs=1)

    # Spiked crimson-rimmed gothic helm/hood + dark recessed eyes + sharp spikes
    hc = anc["head"]
    add_helm_head(bm, hc, "ARMOR_MAIN", "ARMOR_MAIN", sx=0.106, sy=0.128, sz=0.138)
    add_beveled_box(bm, hc + Vector((0, -0.126, -0.010)), (0.028, 0.044, 0.132), "TRIM_METAL",
                    rot_euler=(0.10, 0.0, 0.0), bevel=0.006, segs=1)
    for side in (-1.0, 1.0):
        add_beveled_box(bm, hc + Vector((side * 0.042, -0.116, 0.014)),
                        (0.046, 0.018, 0.015), "GLOW_MAIN",
                        rot_euler=(0.10, side * 0.26, side * -0.22), bevel=0.004, segs=1)
    add_spike(bm, hc + Vector((0, -0.055, 0.110)), Vector((0, -0.15, 0.99)), 0.140, 0.026, "TRIM_METAL", sides=7)
    for side in (-1.0, 1.0):
        add_spike(bm, hc + Vector((side * 0.076, -0.035, 0.090)), Vector((side * 0.42, -0.12, 0.90)), 0.115, 0.020, "TRIM_METAL", sides=6)
        add_spike(bm, hc + Vector((side * 0.096, 0.025, 0.058)), Vector((side * 0.58, 0.20, 0.78)), 0.088, 0.016, "ARMOR_MAIN", sides=6)
    add_torus_arc(bm, anc["neck"] + Vector((0, 0.01, 0.0)), 0.126, 0.032, 0.034, 18, 8, "CLOTH",
                  rot_euler=(0.18, 0.0, 0.0))

    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_dome(bm, sh, side, (0.136, 0.140, 0.116), "ARMOR_VEIN", "TRIM_METAL", layers=2, spikes=True)

    r_el = anc["sh_r"] + Vector((-0.11, -0.08, -0.25))
    r_wr = r_el + Vector((-0.09, -0.19, -0.12))
    r_palm, _, _, _ = add_arm(bm, anc["sh_r"], r_el, r_wr, zones, bulk=1.06)
    b_dir = Vector((-0.28, -0.78, 0.56)).normalized()
    b_edge = Vector((-0.82, 0.10, -0.56)).normalized()
    add_tube(bm, [r_palm - b_dir * 0.14, r_palm + b_dir * 0.10], [(0.024, 0.024), (0.030, 0.030)], 10, "LEATHER")
    add_sphere(bm, r_palm - b_dir * 0.15, 0.032, "TRIM_METAL", segs=10, rings=6)
    add_beveled_box(bm, r_palm + b_dir * 0.10, (0.045, 0.155, 0.056), "TRIM_METAL",
                    rot_euler=(-0.55, 0.18, -0.22), bevel=0.010, segs=1)
    add_blade(bm, r_palm + b_dir * 0.11, b_dir, b_edge, 0.80,
              [0.098, 0.132, 0.144, 0.124, 0.096, 0.058, 0.024, 0.008], 0.034, "BLADE", curve=-0.16, serrated=0.26)

    l_el = anc["sh_l"] + Vector((0.11, -0.10, -0.22))
    l_wr = l_el + Vector((-0.02, -0.22, -0.06))
    add_arm(bm, anc["sh_l"], l_el, l_wr, zones, bulk=1.06)
    sh_c = l_el.lerp(l_wr, 0.65) + Vector((0.092, -0.044, 0.01))
    sh_rot = (0.18, 0.42, -0.52)
    add_beveled_box(bm, sh_c, (0.044, 0.35, 0.42), "ARMOR_MAIN", rot_euler=sh_rot, bevel=0.016, taper_top=(1.0, 0.76))
    add_torus_arc(bm, sh_c + Vector((0.020, -0.01, 0.0)), 0.158, 0.018, 0.022, 16, 8, "TRIM_METAL",
                  rot_euler=(sh_rot[0], sh_rot[1] + math.pi * 0.5, sh_rot[2]), rect_power=0.72)
    add_sphere(bm, sh_c + Vector((0.034, -0.02, 0.0)), (0.044, 0.058, 0.058), "GLOW_MAIN", segs=12, rings=8)
    smat = Euler(sh_rot, "XYZ").to_matrix()
    for i in range(6):
        ang = (i / 6.0) * math.tau + 0.3
        r_vec = smat @ Vector((0.28, math.cos(ang) * 0.90, math.sin(ang) * 1.0))
        base = sh_c + smat @ Vector((0.01, math.cos(ang) * 0.145, math.sin(ang) * 0.175))
        add_spike(bm, base, r_vec, 0.110, 0.021, "TRIM_METAL", sides=6)


# ---------------------------------------------------------------------------
# 4. Archon T2 Rift Sniper (`arc_inf_marksman`, H=1.85m)
# ---------------------------------------------------------------------------

def build_arc_inf_marksman(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "SPECIAL_A", "greave": "SPECIAL_A", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_MAIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "LEATHER", "trim": "TRIM_METAL",
        "hand": "LEATHER",
    }
    anc = build_humanoid_core(bm, {"pelvis_z": 0.94, "foot_x": 0.20, "l_foot_y": -0.11, "r_foot_y": 0.09},
                              zones, bulk=1.02, robe_legs=False)
    for px, py in ((-0.178, -0.05), (-0.100, -0.142), (0.100, -0.142), (0.178, -0.05)):
        add_beveled_box(bm, Vector((px, py, anc["pelvis"].z + 0.085)),
                        (0.070, 0.066, 0.094), "LEATHER", bevel=0.010, segs=1)
    add_beveled_box(bm, Vector((-0.215, -0.02, anc["pelvis"].z - 0.18)),
                    (0.064, 0.094, 0.175), "LEATHER", rot_euler=(0.06, 0.12, 0.0), bevel=0.012)
    add_beveled_box(bm, Vector((0.212, -0.02, anc["pelvis"].z - 0.22)),
                    (0.060, 0.108, 0.145), "LEATHER", rot_euler=(0.06, -0.12, 0.0), bevel=0.012)
    for side in (-1.0, 1.0):
        add_beveled_box(bm, Vector((side * 0.102, -0.140, anc["chest"].z + 0.06)),
                        (0.036, 0.026, 0.21), "LEATHER", rot_euler=(-0.12, side * 0.16, 0.0), bevel=0.006, segs=1)
        add_beveled_box(bm, Vector((side * 0.088, -0.165, anc["chest"].z - 0.01)),
                        (0.058, 0.014, 0.015), "GLOW_MAIN", rot_euler=(0.0, side * 0.28, 0.0), bevel=0.003, segs=1)

    # Sculpted tactical respirator mask + glowing magenta eyes + OPEN-FRONT HOOD!
    hc = anc["head"]
    add_helm_head(bm, hc, "DARK_VISOR", "ARMOR_MAIN", sx=0.098, sy=0.124, sz=0.130)
    # Sculpted respirator nose/chin ridge + twin cheek filters
    add_beveled_box(bm, hc + Vector((0, -0.126, -0.052)), (0.068, 0.054, 0.078), "GUNMETAL",
                    rot_euler=(0.24, 0.0, 0.0), bevel=0.012, segs=1, taper_top=(0.76, 0.80))
    for side in (-1.0, 1.0):
        add_tube(bm, [hc + Vector((side * 0.056, -0.088, -0.058)),
                      hc + Vector((side * 0.074, -0.132, -0.070))],
                 [(0.030, 0.030), (0.025, 0.025)], 10, "GUNMETAL")
        add_beveled_box(bm, hc + Vector((side * 0.044, -0.118, 0.020)),
                        (0.048, 0.020, 0.020), "GLOW_MAIN",
                        rot_euler=(0.12, side * 0.18, side * -0.18), bevel=0.004, segs=1)
    # OPEN-FRONT sniper cowl hood revealing entire mask & eyes!
    add_open_hood(bm, hc, "CLOTH", zone_trim="ARMOR_SECONDARY", point_h=0.04, point_back=0.14, brow_fwd=0.128, width=0.146)
    add_torus_arc(bm, anc["neck"] + Vector((0, 0.01, 0.010)), 0.132, 0.034, 0.036, 20, 8, "CLOTH",
                  rot_euler=(0.18, 0.0, 0.0))

    def cape_pos(u: float, v: float) -> Vector:
        w = 0.25 + v * 0.24
        x = (u - 0.5) * w * 2.0 + v * 0.12
        y = 0.12 + v * 0.28 + 0.032 * math.sin(u * math.tau * 2.5) * v
        z = (anc["sh_l"].z + 0.04) - v * 1.15
        return Vector((x, y, z))
    add_cloth_panel(bm, 8, 10, cape_pos, "CLOTH", thickness=0.014,
                    tatter_fn=lambda u: 0.78 + 0.22 * math.sin(u * math.pi * 3.0) + 0.06 * math.cos(u * 23.0))

    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_dome(bm, sh, side, (0.126, 0.132, 0.106), "ARMOR_MAIN", "TRIM_METAL", layers=2, spikes=False)

    # Pose arms cleanly holding LONG diagonal obsidian rift rail-rifle across chest!
    r_el = anc["sh_r"] + Vector((-0.09, -0.14, -0.22))
    r_wr = Vector((-0.14, -0.26, anc["chest"].z - 0.10))
    r_palm, _, _, _ = add_arm(bm, anc["sh_r"], r_el, r_wr, zones, bulk=1.0)
    l_el = anc["sh_l"] + Vector((0.08, -0.14, -0.24))
    l_wr = Vector((0.06, -0.44, anc["chest"].z - 0.18))
    l_palm, _, _, _ = add_arm(bm, anc["sh_l"], l_el, l_wr, zones, bulk=1.0)

    # Diagonal aim sweeping cleanly across front (right -> left-front-down) so full length reads clearly!
    rf_dir = Vector((0.54, -0.80, -0.26)).normalized()
    rf_up = Vector((0, 0, 1))
    rf_side = rf_dir.cross(rf_up).normalized()
    rf_up = rf_side.cross(rf_dir).normalized()
    rf_rot = Matrix((rf_side, rf_dir, rf_up)).transposed().to_euler("XYZ")
    gun_origin = r_palm + rf_up * 0.045

    def _gp(fwd: float, up: float = 0.0, side: float = 0.0) -> Vector:
        return gun_origin + rf_dir * fwd + rf_up * up + rf_side * side

    add_beveled_box(bm, _gp(-0.26, -0.015), (0.046, 0.28, 0.112), "ARMOR_MAIN", rot_euler=rf_rot, bevel=0.009)
    add_beveled_box(bm, _gp(-0.39, -0.02), (0.052, 0.048, 0.142), "GUNMETAL", rot_euler=rf_rot, bevel=0.008)
    add_beveled_box(bm, _gp(0.08, 0.01), (0.062, 0.46, 0.108), "GUNMETAL", rot_euler=rf_rot, bevel=0.010)
    add_beveled_box(bm, _gp(-0.02, -0.088), (0.038, 0.058, 0.135), "LEATHER", rot_euler=(rf_rot.x - 0.35, rf_rot.y, rf_rot.z), bevel=0.006, segs=1)
    add_beveled_box(bm, _gp(0.18, -0.098), (0.044, 0.100, 0.144), "ARMOR_SECONDARY", rot_euler=(rf_rot.x + 0.14, rf_rot.y, rf_rot.z), bevel=0.008, segs=1)
    add_beveled_box(bm, _gp(0.26, 0.070), (0.034, 0.66, 0.018), "SILVER_EDGE", rot_euler=rf_rot, bevel=0.003, segs=1)

    for f_off in (0.06, 0.24):
        add_beveled_box(bm, _gp(f_off, 0.096), (0.042, 0.038, 0.054), "GUNMETAL", rot_euler=rf_rot, bevel=0.006, segs=1)
    add_tube(bm, [_gp(-0.04, 0.130), _gp(0.12, 0.130), _gp(0.26, 0.130), _gp(0.35, 0.130)],
             [(0.032, 0.032), (0.026, 0.026), (0.030, 0.030), (0.038, 0.038)], 14, "ARMOR_MAIN")
    add_sphere(bm, _gp(0.355, 0.130), (0.030, 0.030, 0.030), "GLOW_ALT", segs=12, rings=8)

    # Split twin-rail shroud exposing blazing VIOLET-MAGENTA core!
    add_beveled_box(bm, _gp(0.50, 0.044), (0.054, 0.48, 0.030), "ARMOR_MAIN", rot_euler=rf_rot, bevel=0.006)
    add_beveled_box(bm, _gp(0.50, -0.026), (0.054, 0.48, 0.030), "ARMOR_MAIN", rot_euler=rf_rot, bevel=0.006)
    add_tube(bm, [_gp(0.06, 0.009), _gp(0.76, 0.009)], [(0.024, 0.024), (0.021, 0.021)], 12, "SPECIAL_B")
    for rib_f in (0.34, 0.48, 0.62, 0.72):
        add_beveled_box(bm, _gp(rib_f, 0.009), (0.064, 0.022, 0.092), "TRIM_METAL", rot_euler=rf_rot, bevel=0.005, segs=1)
    add_tube(bm, [_gp(0.74, 0.009), _gp(0.94, 0.009)], [(0.017, 0.017), (0.016, 0.016)], 12, "GUNMETAL")
    add_beveled_box(bm, _gp(0.98, 0.009), (0.038, 0.092, 0.048), "ARMOR_MAIN", rot_euler=rf_rot, bevel=0.007, segs=1)
    add_sphere(bm, _gp(1.028, 0.009), 0.016, "GLOW_MAIN", segs=10, rings=6)


# ---------------------------------------------------------------------------
# 5. Archon T3 Shadow Eclipse Assassin (`arc_inf_stalker`, H=1.88m)
# ---------------------------------------------------------------------------

def build_arc_inf_stalker(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "UNDERSUIT", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_MAIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "LEATHER", "trim": "TRIM_METAL",
        "hand": "LEATHER",
    }
    anc = build_humanoid_core(bm, {"pelvis_z": 0.91, "foot_x": 0.21, "l_foot_y": -0.12, "r_foot_y": 0.10},
                              zones, bulk=0.98, robe_legs=False)
    chest = anc["chest"]
    for i in range(4):
        rz = anc["waist"].z + 0.04 + i * 0.068
        rw = 0.195 + i * 0.036
        add_beveled_box(bm, Vector((0, -0.116 - i * 0.010, rz)),
                        (rw, 0.058, 0.058), "ARMOR_MAIN",
                        rot_euler=(-0.16, 0.0, 0.0), bevel=0.013, segs=1, taper_top=(1.12, 0.95), arch_y=0.032)
    for side in (-1.0, 1.0):
        add_beveled_box(bm, Vector((side * 0.168, -0.055, anc["pelvis"].z + 0.085)),
                        (0.068, 0.064, 0.090), "LEATHER", bevel=0.009, segs=1)
        add_beveled_box(bm, Vector((side * 0.206, -0.02, anc["pelvis"].z - 0.14)),
                        (0.050, 0.090, 0.155), "LEATHER", rot_euler=(0.06, side * -0.12, 0.0), bevel=0.010)
    add_beveled_box(bm, Vector((-0.02, -0.142, chest.z - 0.05)),
                    (0.34, 0.026, 0.030), "LEATHER", rot_euler=(-0.10, -0.58, 0.0), bevel=0.005, segs=1)

    # Angular matte obsidian half-mask + glowing violet slit eyes + OPEN-FRONT POINTED COWL!
    hc = anc["head"]
    add_helm_head(bm, hc, "DARK_VISOR", "ARMOR_MAIN", sx=0.098, sy=0.120, sz=0.128)
    for side in (-1.0, 1.0):
        add_beveled_box(bm, hc + Vector((side * 0.040, -0.114, 0.018)),
                        (0.048, 0.018, 0.016), "GLOW_MAIN",
                        rot_euler=(0.12, side * 0.28, side * -0.22), bevel=0.004, segs=1)
    add_open_hood(bm, hc, "SPECIAL_A", zone_trim="CLOTH", point_h=0.12, point_back=0.22, brow_fwd=0.132, width=0.150)

    # Dramatic billowing dusty-violet shadow scarf & shoulder wrap
    add_torus_arc(bm, anc["neck"] + Vector((0, 0.01, 0.012)), 0.136, 0.038, 0.040, 22, 10, "CLOTH",
                  rot_euler=(0.16, 0.08, 0.0))
    def cape_pos(u: float, v: float) -> Vector:
        x = -0.16 + u * 0.38 + v * 0.44
        y = 0.11 + v * 0.30 + 0.048 * math.sin(u * math.tau * 2.0 + v * 3.0)
        z = (anc["sh_l"].z + 0.04) - v * 0.85 + 0.06 * math.sin(v * math.pi)
        return Vector((x, y, z))
    add_cloth_panel(bm, 8, 10, cape_pos, "CLOTH", thickness=0.013,
                    tatter_fn=lambda u: 0.72 + 0.28 * math.sin(u * math.pi * 2.8) + 0.08 * math.cos(u * 19.0))
    for side in (-1.0, 1.0):
        def tail_pos(u: float, v: float, sd=side) -> Vector:
            x = sd * (0.04 + u * 0.19 + v * 0.08)
            y = 0.11 + v * 0.18 + 0.02 * math.sin(u * math.tau * 2.0)
            z = (anc["pelvis"].z + 0.04) - v * 0.65
            return Vector((x, y, z))
        add_cloth_panel(bm, 5, 8, tail_pos, "CLOTH", thickness=0.012,
                        tatter_fn=lambda u: 0.76 + 0.24 * math.sin(u * math.pi * 2.0))

    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_dome(bm, sh, side, (0.118, 0.122, 0.096), "ARMOR_MAIN", "TRIM_METAL", layers=2, spikes=False)

    # Agile dual dark-violet eclipse daggers!
    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        el = sh + Vector((side * 0.12, -0.05, -0.24))
        wr = el + Vector((side * 0.06, -0.18, -0.15))
        palm, _, _, _ = add_arm(bm, sh, el, wr, zones, bulk=0.96)
        d_dir = Vector((side * 0.68, -0.64, -0.35)).normalized()
        d_edge = Vector((side * 0.25, -0.30, 0.92)).normalized()
        add_tube(bm, [palm - d_dir * 0.12, palm + d_dir * 0.10],
                 [(0.022, 0.022), (0.028, 0.028)], 10, "LEATHER")
        add_sphere(bm, palm - d_dir * 0.13, 0.026, "TRIM_METAL", segs=8, rings=6)
        add_beveled_box(bm, palm + d_dir * 0.10, (0.044, 0.120, 0.048), "TRIM_METAL",
                        rot_euler=(0.35, side * -0.45, side * 0.45), bevel=0.008, segs=1)
        add_blade(bm, palm + d_dir * 0.105, d_dir, d_edge, 0.56,
                  [0.092, 0.114, 0.100, 0.072, 0.038, 0.010], 0.026, "SPECIAL_B", curve=-0.12, serrated=0.16)


# ---------------------------------------------------------------------------
# 6. Archon T2 Entropic Warlock (`arc_inf_warlock`, H=1.85m)
# ---------------------------------------------------------------------------

def build_arc_inf_warlock(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "ARMOR_MAIN", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_MAIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "TRIM_METAL", "trim": "TRIM_METAL",
        "hand": "TRIM_METAL",
    }
    anc = build_humanoid_core(bm, {"pelvis_z": 0.91, "foot_x": 0.16, "l_foot_y": -0.04, "r_foot_y": 0.02},
                              zones, bulk=1.0, robe_legs=True)

    robe_rings = [
        make_ellipse_ring(Vector((0, 0.03, 0.02)),  0.36, 0.31, 24, wave_amp=0.10, wave_freq=8),
        make_ellipse_ring(Vector((0, 0.02, 0.24)),  0.30, 0.26, 24, wave_amp=0.08, wave_freq=8),
        make_ellipse_ring(Vector((0, 0.01, 0.50)),  0.24, 0.20, 24, wave_amp=0.06, wave_freq=8),
        make_ellipse_ring(Vector((0, 0.00, 0.74)),  0.198, 0.158, 24, wave_amp=0.03, wave_freq=6),
        make_ellipse_ring(Vector((0, 0.00, 0.92)),  0.176, 0.138, 24),
    ]
    add_loft(bm, robe_rings, "CLOTH", True, cap_bottom=True, cap_top=False)

    def stole_pos(u: float, v: float) -> Vector:
        w = 0.11 + v * 0.095
        x = (u - 0.5) * w * 2.0
        y = -0.155 - v * 0.178 + 0.014 * math.sin(u * math.tau * 2.0)
        z = (anc["chest"].z - 0.02) - v * 1.18
        return Vector((x, y, max(0.06, z)))
    add_cloth_panel(bm, 6, 12, stole_pos, "SPECIAL_A", thickness=0.014,
                    tatter_fn=lambda u: 0.94 + 0.06 * (1.0 - abs(u - 0.5) * 2.0))

    for side in (-1.0, 1.0):
        add_beveled_box(bm, Vector((side * 0.185, -0.068, anc["pelvis"].z - 0.16)),
                        (0.118, 0.202, 0.34), "ARMOR_MAIN",
                        rot_euler=(0.12, side * -0.22, side * 0.20), bevel=0.016, taper_top=(0.88, 1.06), arch_y=0.022)
        add_beveled_box(bm, Vector((side * 0.195, -0.070, anc["pelvis"].z - 0.16)),
                        (0.124, 0.208, 0.042), "TRIM_METAL",
                        rot_euler=(0.12, side * -0.22, side * 0.20), bevel=0.008, segs=1)
    add_beveled_box(bm, Vector((-0.215, 0.02, anc["pelvis"].z - 0.06)),
                    (0.060, 0.150, 0.185), "LEATHER", rot_euler=(0.12, 0.24, 0.12), bevel=0.012)
    add_beveled_box(bm, Vector((-0.246, 0.02, anc["pelvis"].z - 0.06)),
                    (0.016, 0.130, 0.165), "TRIM_METAL", rot_euler=(0.12, 0.24, 0.12), bevel=0.004, segs=1)

    chest = anc["chest"]
    for i in range(3):
        rz = chest.z - 0.16 + i * 0.072
        add_beveled_box(bm, Vector((0, -0.134 - i * 0.008, rz)),
                        (0.25 + i * 0.04, 0.048, 0.036), "TRIM_METAL",
                        rot_euler=(-0.15, 0.0, 0.0), bevel=0.008, segs=1, arch_y=0.034)
    add_beveled_box(bm, chest + Vector((0, -0.166, 0.03)), (0.048, 0.028, 0.066), "GLOW_MAIN",
                    rot_euler=(-0.12, math.pi * 0.25, 0.0), bevel=0.006, segs=1)
    for side in (-1.0, 1.0):
        add_sphere(bm, Vector((side * 0.138, -0.128, chest.z + 0.092)), (0.040, 0.028, 0.040), "TRIM_METAL", segs=12, rings=8)

    # Ornate antique-gold & obsidian miter-mask + glowing eyes + OPEN-FRONT HOOD + DEMONIC HORNS!
    hc = anc["head"]
    add_helm_head(bm, hc, "ARMOR_MAIN", "TRIM_METAL", sx=0.098, sy=0.124, sz=0.134)
    # Peaked gold brow crown
    add_spike(bm, hc + Vector((0, -0.102, 0.090)), Vector((0, -0.10, 0.99)), 0.105, 0.032, "TRIM_METAL", sides=5)
    for side in (-1.0, 1.0):
        add_beveled_box(bm, hc + Vector((side * 0.042, -0.118, 0.016)),
                        (0.046, 0.018, 0.016), "GLOW_MAIN",
                        rot_euler=(0.12, side * 0.24, side * -0.20), bevel=0.004, segs=1)
    add_open_hood(bm, hc, "CLOTH", zone_trim="TRIM_METAL", point_h=0.14, point_back=0.18, brow_fwd=0.132, width=0.150)
    # Iconic curved ribbed demonic crown horns bursting clearly OUT of the open hood!
    for side in (-1.0, 1.0):
        h_pts = [
            hc + Vector((side * 0.095, -0.04, 0.072)),
            hc + Vector((side * 0.165, -0.035, 0.160)),
            hc + Vector((side * 0.178, -0.005, 0.265)),
            hc + Vector((side * 0.125,  0.015, 0.365)),
        ]
        add_tube(bm, h_pts, [0.034, 0.025, 0.016, 0.004], 10, "SPECIAL_B", rib_amp=0.15)
        add_spike(bm, hc + Vector((side * 0.128, -0.01, 0.052)),
                  Vector((side * 0.88, 0.05, 0.46)), 0.125, 0.022, "SPECIAL_B",
                  curve_vec=Vector((side * -0.02, 0.0, 0.06)), sides=8, rib_amp=0.12)

    # Tightly contoured multi-tiered spiked gothic shoulder mantle
    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_dome(bm, sh + Vector((0, 0, 0.01)), side, (0.155, 0.152, 0.124),
                          "ARMOR_MAIN", "TRIM_METAL", layers=3, spikes=True)

    def cloak_pos(u: float, v: float) -> Vector:
        w = 0.26 + v * 0.36
        x = (u - 0.5) * w * 2.0
        y = 0.12 + v * 0.30 + 0.038 * math.sin(u * math.tau * 3.0) * v
        z = (anc["sh_l"].z + 0.04) - v * 1.40
        return Vector((x, y, max(0.05, z)))
    add_cloth_panel(bm, 10, 10, cloak_pos, "CLOTH", thickness=0.014,
                    tatter_fn=lambda u: 0.78 + 0.22 * math.sin(u * math.pi * 3.5) + 0.06 * math.cos(u * 21.0))

    r_el = anc["sh_r"] + Vector((-0.14, -0.06, -0.22))
    r_wr = r_el + Vector((-0.07, -0.18, -0.04))
    r_palm, _, _, _ = add_arm(bm, anc["sh_r"], r_el, r_wr, zones, bulk=1.0)
    l_el = anc["sh_l"] + Vector((0.12, -0.04, -0.24))
    l_wr = l_el + Vector((0.06, -0.14, -0.16))
    l_palm, _, _, _ = add_arm(bm, anc["sh_l"], l_el, l_wr, zones, bulk=1.0)
    add_sphere(bm, l_palm + Vector((0.03, -0.06, 0.05)), 0.026, "GLOW_ALT", segs=10, rings=8)

    sx, sy = r_palm.x - 0.01, r_palm.y - 0.01
    add_tube(bm, [Vector((sx, sy, 0.04)), Vector((sx, sy, 0.50)), Vector((sx, sy, 1.00)), Vector((sx, sy, 1.42))],
             [0.016, 0.020, 0.022, 0.028], 10, "LEATHER")
    add_spike(bm, Vector((sx, sy, 0.14)), Vector((0, 0, -1)), 0.12, 0.024, "TRIM_METAL", sides=6)
    for fz in (0.48, 0.90, 1.38):
        add_torus_arc(bm, Vector((sx, sy, fz)), 0.028, 0.008, 0.012, 12, 6, "TRIM_METAL")

    ring_c = Vector((sx, sy, 1.58))
    add_torus_arc(bm, ring_c, 0.155, 0.020, 0.024, 28, 8, "ARMOR_MAIN",
                  rot_euler=(math.pi * 0.5, 0.0, 0.0), rect_power=0.72)
    add_torus_arc(bm, ring_c, 0.132, 0.008, 0.010, 24, 6, "GLOW_MAIN",
                  rot_euler=(math.pi * 0.5, 0.0, 0.0))
    for i in range(8):
        ang = (i / 8.0) * math.tau
        rv = Vector((math.cos(ang), 0.0, math.sin(ang)))
        if abs(rv.z + 1.0) < 0.1:
            continue
        sp_len = 0.14 if rv.z > 0.75 else 0.095
        add_spike(bm, ring_c + rv * 0.155, rv, sp_len, 0.022, "ARMOR_MAIN", sides=5)
    add_sphere(bm, ring_c, (0.064, 0.064, 0.064), "GLOW_MAIN", segs=16, rings=12)
    add_torus_arc(bm, ring_c, 0.096, 0.007, 0.007, 22, 6, "GLOW_ALT", rot_euler=(0.65, 0.42, 0.0))
    add_torus_arc(bm, ring_c, 0.106, 0.006, 0.006, 22, 6, "GLOW_ALT", rot_euler=(-0.72, 0.50, 0.4))


BUILDERS = {
    "anu_det_probe":    build_anu_det_probe,
    "anu_inf_stealth":  build_anu_inf_stealth,
    "arc_inf_acolyte":  build_arc_inf_acolyte,
    "arc_inf_marksman": build_arc_inf_marksman,
    "arc_inf_stalker":  build_arc_inf_stalker,
    "arc_inf_warlock":  build_arc_inf_warlock,
}


# ---------------------------------------------------------------------------
# Material, Scene, Export & Meta Handling
# ---------------------------------------------------------------------------

def create_model_material(tex_paths: Dict[str, pathlib.Path]) -> bpy.types.Material:
    mat = bpy.data.materials.new(name="model")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (600, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (260, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def _tex(key: str, colorspace: str, loc: Tuple[int, int]):
        img = bpy.data.images.load(str(tex_paths[key]), check_existing=False)
        img.colorspace_settings.name = colorspace
        img.pack()
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = img
        node.location = loc
        node.extension = 'CLIP'
        return node

    t_alb = _tex("albedo", "sRGB", (-300, 320))
    t_met = _tex("metallic", "Non-Color", (-300, 60))
    t_rgh = _tex("roughness", "Non-Color", (-300, -190))
    t_nrm = _tex("normal", "Non-Color", (-520, -450))
    t_emi = _tex("emissive", "sRGB", (-300, -700))

    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    nrm_node.location = (-120, -450)
    nrm_node.inputs["Strength"].default_value = 1.0

    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])
    nt.links.new(t_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 2.0
    return mat


def collect_existing_guids(exclude_paths: Sequence[pathlib.Path]) -> set[str]:
    excl = {p.resolve() for p in exclude_paths}
    guids: set[str] = set()
    pat = re.compile(r"^guid:\s*([0-9a-f]{32})", re.M)
    for mp in ASSETS_DIR.rglob("*.meta"):
        if mp.resolve() in excl:
            continue
        try:
            m = pat.search(mp.read_text(errors="ignore")[:320])
            if m:
                guids.add(m.group(1))
        except OSError:
            pass
    return guids


def deterministic_unique_guid(rel_fbx_path: str, used: set[str]) -> str:
    salt = 0
    while True:
        seed = f"PlanetExplorer::ConquestUnitsPart1::{rel_fbx_path}" + ("" if salt == 0 else f"::{salt}")
        cand = hashlib.sha256(seed.encode("utf-8")).hexdigest()[:32]
        if cand not in used:
            used.add(cand)
            return cand
        salt += 1


def normalize_and_build_object(unit_id: str, target_h: float, mat: bpy.types.Material) -> Tuple[bpy.types.Object, int, Tuple[float, float, float]]:
    bm = bmesh.new()
    BUILDERS[unit_id](bm)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))

    # Ground base strictly at Z=0.0, center X/Y mildly, scale uniformly to target_h
    zs = [v.co.z for v in bm.verts]
    xs = [v.co.x for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    min_z, max_z = min(zs), max(zs)
    cur_h = max(max_z - min_z, 1e-4)
    sc = target_h / cur_h
    cx = (min(xs) + max(xs)) * 0.5
    # Keep character feet/body pivot centered naturally at X=0 (only shift Z flush + scale)
    for v in bm.verts:
        v.co.z = (v.co.z - min_z) * sc
        v.co.x = v.co.x * sc
        v.co.y = v.co.y * sc

    me = bpy.data.meshes.new(unit_id)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    me.calc_loop_triangles()
    tri_count = len(me.loop_triangles)

    obj = bpy.data.objects.new(unit_id, me)
    bpy.context.collection.objects.link(obj)
    obj.scale = (1.0, 1.0, 1.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.location = (0.0, 0.0, 0.0)

    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    dims = (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))
    return obj, tri_count, dims


def export_unit_fbx(obj: bpy.types.Object, out_path: pathlib.Path):
    out_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(out_path),
        use_selection=True,
        object_types={'MESH'},
        axis_forward='-Z',
        axis_up='Y',
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='COPY',
        embed_textures=True,
    )


# ---------------------------------------------------------------------------
# Cycles 3x2 Studio QA Contact Sheet
# ---------------------------------------------------------------------------

def render_unit_tile(obj: bpy.types.Object, dims: Tuple[float, float, float], out_png: pathlib.Path, res: int = 512):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 20
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 4
    sc.cycles.diffuse_bounces = 2
    sc.cycles.glossy_bounces = 2
    sc.cycles.sample_clamp_indirect = 2.0
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
    sc.view_settings.exposure = 0.25

    # Neutral dark studio world
    world = bpy.data.worlds.new("QAWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.045, 0.052, 0.072, 1.0)
        bg.inputs["Strength"].default_value = 0.9

    # Ground disc
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=1.25, depth=0.02, location=(0, 0, -0.01))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QAFloor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes["Principled BSDF"]
    fbsdf.inputs["Base Color"].default_value = (0.07, 0.08, 0.11, 1.0)
    fbsdf.inputs["Roughness"].default_value = 0.65
    floor.data.materials.append(fmat)

    # Frame object cleanly from front 3/4 view (front is -Y!)
    h = dims[2]
    max_span = max(dims[0], dims[1], dims[2])
    target = Vector((0.0, 0.0, h * 0.50))
    dist = max(2.5, max_span * 2.28)
    cam_pos = target + Vector((dist * 0.42, -dist * 0.90, h * 0.12))
    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 48.0
    cam = bpy.data.objects.new("QACam", cam_data)
    sc.collection.objects.link(cam)
    cam.location = cam_pos
    direction = (target - cam_pos).normalized()
    cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    sc.camera = cam

    # 3-point studio lighting + crisp rim light
    def _area(name, loc, power, size, color):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = power
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        sc.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (target - Vector(loc)).normalized().to_track_quat('-Z', 'Y').to_euler()

    _area("Key",  (2.4, -2.6, 2.8), 260.0, 1.8, (1.00, 0.96, 0.92))
    _area("Fill", (-2.6, -1.8, 1.8), 110.0, 2.4, (0.72, 0.84, 1.00))
    _area("Rim",  (-1.8,  2.8, 2.6), 240.0, 1.6, (0.86, 0.92, 1.00))

    sc.render.filepath = str(out_png)
    bpy.ops.render.render(write_still=True)


def compose_contact_sheet(tile_infos: List[Tuple[str, str, int, pathlib.Path]], out_path: pathlib.Path):
    tw, th = 512, 512
    cols, rows = 3, 2
    hdr = 52
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (14, 16, 22))
    draw = ImageDraw.Draw(sheet)
    draw.text((18, 16), "Conquest Units Part 1 - Procedural PBR 3D QA Contact Sheet (Front 3/4, Blender 4.0.2 Cycles)",
              fill=(230, 236, 248))
    for i, (unit_id, label, tris, png_path) in enumerate(tile_infos):
        c = i % cols
        r = i // cols
        x0, y0 = c * tw, hdr + r * th
        if png_path.exists():
            im = Image.open(png_path).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
            sheet.paste(im, (x0, y0))
        # Subtle label bar at bottom of each tile
        draw.rectangle([x0, y0 + th - 36, x0 + tw, y0 + th], fill=(10, 12, 18))
        draw.text((x0 + 12, y0 + th - 25), f"{unit_id}  |  {label}  |  {tris:,} tris", fill=(210, 225, 245))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, format="PNG", optimize=True)


# ---------------------------------------------------------------------------
# Entrypoint
# ---------------------------------------------------------------------------

def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--only", type=str, default="", help="Comma-separated unit IDs")
    p.add_argument("--no-render", action="store_true", help="Skip QA contact sheet render")
    p.add_argument("--qa-out", type=str, default=str(QA_SHEET_DEFAULT))
    return p.parse_args(argv)


def main():
    args = parse_args()
    only_set = {s.strip() for s in args.only.split(",") if s.strip()} if args.only else None

    target_metas = [RESOURCES_DIR / (rel + ".meta") for _, rel, _, _ in UNIT_SPECS]
    used_guids = collect_existing_guids(target_metas)
    tmp_root = pathlib.Path(tempfile.mkdtemp(prefix="cq_units_part1_"))
    qa_tiles: List[Tuple[str, str, int, pathlib.Path]] = []
    summary = []

    try:
        for unit_id, rel_fbx, target_h, label in UNIT_SPECS:
            if only_set and unit_id not in only_set:
                continue
            bpy.ops.wm.read_factory_settings(use_empty=True)
            tex_dir = tmp_root / f"tex_{unit_id}"
            tex_paths = build_unit_atlas(unit_id, tex_dir)
            mat = create_model_material(tex_paths)
            obj, tris, dims = normalize_and_build_object(unit_id, target_h, mat)

            out_fbx = RESOURCES_DIR / rel_fbx
            export_unit_fbx(obj, out_fbx)

            # Write deterministic collision-free .fbx.meta (LF line endings)
            guid = deterministic_unique_guid(rel_fbx, used_guids)
            out_meta = pathlib.Path(str(out_fbx) + ".meta")
            meta_txt = FBX_META_TEMPLATE.format(guid=guid).replace("\r\n", "\n")
            out_meta.write_bytes(meta_txt.encode("utf-8"))

            tile_png = tmp_root / f"qa_{unit_id}.png"
            if not args.no_render:
                render_unit_tile(obj, dims, tile_png, res=512)
                qa_tiles.append((unit_id, label, tris, tile_png))

            size_mb = out_fbx.stat().st_size / (1024 * 1024)
            summary.append((unit_id, str(rel_fbx), tris, size_mb, dims, guid))
            print(f"[BUILT] {unit_id}: tris={tris}, size={size_mb:.2f}MB, "
                  f"dims=({dims[0]:.2f},{dims[1]:.2f},{dims[2]:.2f})m, guid={guid}")

        if not args.no_render and qa_tiles:
            qa_out = pathlib.Path(args.qa_out)
            compose_contact_sheet(qa_tiles, qa_out)
            print(f"[QA SHEET] {qa_out} ({qa_out.stat().st_size / 1024:.1f} KB)")
    finally:
        # Remove temporary PNG texture & render folders completely
        shutil.rmtree(tmp_root, ignore_errors=True)

    print("=== SUMMARY ===")
    for row in summary:
        print(f"  {row[0]} | {row[1]} | tris={row[2]} | {row[3]:.2f} MB | H={row[4][2]:.3f}m | guid={row[5]}")


if __name__ == "__main__":
    main()
