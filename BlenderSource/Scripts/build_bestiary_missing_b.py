#!/usr/bin/env python3
"""
build_bestiary_missing_b.py
Procedural AAA Blender 4.0.2 generator for the 7 remaining Bestiary species FBXs:
  1. Game/Assets/Resources/Models/Monsters/rift_chrono_golem.fbx
  2. Game/Assets/Resources/Models/Monsters/rift_void_dreadnought.fbx
  3. Game/Assets/Resources/Models/Monsters/eclipse_twin_seraph.fbx
  4. Game/Assets/Resources/Models/Monsters/eclipse_umbral_warden.fbx
  5. Game/Assets/Resources/Models/Monsters/anu_omega_sentinel.fbx
  6. Game/Assets/Resources/Models/Monsters/anu_twilight_herald.fbx
  7. Game/Assets/Resources/Models/Monsters/malakor_sovereign_eclipse.fbx

Technical contract:
  - Binary FBX v7400, 1 joined static mesh (`obj.name = species_id`), unrigged (0 armatures)
  - 0 loose vertices, 1 material named `model` (Principled BSDF)
  - 5 packed/embedded 512x512 PNG PBR maps (4x4 atlas = 16 tiles of 128x128 px):
      _albedo (sRGB), _metallic (Non-Color), _roughness (Non-Color),
      _normal (Non-Color via Normal Map), _emissive (sRGB -> Emission Color)
  - Target 5k-10k tris each (~0.5-1.1 MB per FBX)
  - Grounded z_min = 0.0, facing Blender -Y / Unity +Z, scale (1, 1, 1)
  - Restrained emissives under AgX
  - Pure LF Unity .fbx.meta: animationType: 0, bakeAxisConversion: 0,
      globalScale: 1, materialLocation: 1, isReadable: 0, unique 32-hex GUIDs
  - Strips PYENV_* / pyenv from PATH when spawning Blender from system Python
  - Re-imports every exported FBX for strict audit + renders 7x2 dark-studio QA
      contact sheet (Front 3/4 + Side) under Cycles AgX; cleans all /tmp scratch files
"""

from __future__ import annotations

import argparse
import hashlib
import math
import os
import pathlib
import re
import shutil
import struct
import subprocess
import sys
import tempfile
from typing import Callable, Dict, List, Optional, Sequence, Tuple

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------

SCRIPT_DIR = pathlib.Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parent.parent
ASSETS_DIR = REPO_ROOT / "Game" / "Assets"
RESOURCES_DIR = ASSETS_DIR / "Resources"
MONSTERS_DIR = RESOURCES_DIR / "Models" / "Monsters"

QA_SHEET_DEFAULT = pathlib.Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "t1_bestiary_b_qa.png"
)

SPECIES_SPECS: List[Tuple[str, str, float, str]] = [
    ("rift_chrono_golem", "Models/Monsters/rift_chrono_golem.fbx", 2.85, "Chrono Golem (Rift)"),
    ("rift_void_dreadnought", "Models/Monsters/rift_void_dreadnought.fbx", 2.15, "Void Dreadnought Whale (Rift Boss)"),
    ("eclipse_twin_seraph", "Models/Monsters/eclipse_twin_seraph.fbx", 2.48, "Twin Seraph (Eclipse)"),
    ("eclipse_umbral_warden", "Models/Monsters/eclipse_umbral_warden.fbx", 3.20, "Umbral Warden (Eclipse Boss)"),
    ("anu_omega_sentinel", "Models/Monsters/anu_omega_sentinel.fbx", 2.38, "Omega Sentinel (ANU)"),
    ("anu_twilight_herald", "Models/Monsters/anu_twilight_herald.fbx", 2.82, "Twilight Herald (ANU)"),
    ("malakor_sovereign_eclipse", "Models/Monsters/malakor_sovereign_eclipse.fbx", 3.38, "Malakor Sovereign (Final Boss)"),
]

ATLAS_SIZE = 512
GRID_N = 4
TILE_SIZE = ATLAS_SIZE // GRID_N  # 128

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


def _strip_pyenv_env() -> Dict[str, str]:
    env = {
        k: v
        for k, v in os.environ.items()
        if not k.startswith("PYENV") and k not in ("PYTHONPATH", "PYTHONHOME", "VIRTUAL_ENV")
    }
    env["PATH"] = ":".join(
        p for p in env.get("PATH", "").split(":") if p and "pyenv" not in p.lower()
    )
    return env


def _run_as_system_driver() -> None:
    blender_bin = shutil.which("blender", path=_strip_pyenv_env().get("PATH", "/usr/bin:/bin")) or "/usr/bin/blender"
    cmd = [
        blender_bin,
        "--background",
        "--python-exit-code",
        "1",
        "--python",
        str(pathlib.Path(__file__).resolve()),
        "--",
    ] + sys.argv[1:]
    print(f"[driver] Launching Blender ({blender_bin}) with stripped PYENV env...")
    res = subprocess.run(cmd, env=_strip_pyenv_env())
    raise SystemExit(res.returncode)


# Detect whether we are running inside Blender's embedded Python
try:
    import bmesh  # type: ignore
    import bpy  # type: ignore
    from mathutils import Euler, Matrix, Vector  # type: ignore
except ImportError:
    if __name__ == "__main__":
        _run_as_system_driver()
    raise

import numpy as np  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402


# ---------------------------------------------------------------------------
# Procedural 512x512 4x4 PBR Atlas Synthesizer (16 tiles x 128x128)
# ---------------------------------------------------------------------------

def _fbm(h: int, w: int, seed: int, octaves: int = 3, base_freq: int = 6) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 1.0
    norm = 0.0
    yy = np.linspace(0.0, 1.0, h, endpoint=False, dtype=np.float32)
    xx = np.linspace(0.0, 1.0, w, endpoint=False, dtype=np.float32)
    for o in range(octaves):
        f = base_freq * (2 ** o)
        grid = rng.random((f + 1, f + 1), dtype=np.float32)
        grid[-1, :] = grid[0, :]
        grid[:, -1] = grid[:, 0]
        gy = yy * f
        gx = xx * f
        iy = np.floor(gy).astype(np.int32)
        ix = np.floor(gx).astype(np.int32)
        fy = (gy - iy)
        fx = (gx - ix)
        sy = fy * fy * (3.0 - 2.0 * fy)
        sx = fx * fx * (3.0 - 2.0 * fx)
        v00 = grid[iy[:, None], ix[None, :]]
        v10 = grid[iy[:, None], ix[None, :] + 1]
        v01 = grid[iy[:, None] + 1, ix[None, :]]
        v11 = grid[iy[:, None] + 1, ix[None, :] + 1]
        top = v00 + (v10 - v00) * sx[None, :]
        bot = v01 + (v11 - v01) * sx[None, :]
        acc += amp * (top + (bot - top) * sy[:, None])
        norm += amp
        amp *= 0.5
    return acc / max(1e-6, norm)


def _height_to_normal(height: np.ndarray, strength: float = 2.6) -> np.ndarray:
    dy = np.zeros_like(height)
    dx = np.zeros_like(height)
    dx[:, 1:-1] = (height[:, 2:] - height[:, :-2]) * 0.5
    dy[1:-1, :] = (height[2:, :] - height[:-2, :]) * 0.5
    nx = -dx * strength
    ny = dy * strength  # OpenGL tangent-space +Y up
    nz = np.ones_like(height)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([(nx * inv) * 0.5 + 0.5, (ny * inv) * 0.5 + 0.5, (nz * inv) * 0.5 + 0.5], axis=-1)
    return np.clip(rgb, 0.0, 1.0)


def _make_tile(kind: str, c_main: Tuple[float, float, float],
               c_accent: Tuple[float, float, float],
               met: float, rgh: float, seed: int,
               em_color: Tuple[float, float, float] = (0.0, 0.0, 0.0),
               em_gain: float = 0.0,
               nrm_strength: float = 2.2) -> Dict[str, np.ndarray]:
    s = TILE_SIZE
    yy, xx = np.mgrid[0:s, 0:s].astype(np.float32) / float(s)
    cx = xx - 0.5
    cy = yy - 0.5
    rad = np.sqrt(cx * cx + cy * cy)

    n1 = _fbm(s, s, seed, octaves=3, base_freq=6)
    n2 = _fbm(s, s, seed + 17, octaves=2, base_freq=14)
    col_main = np.array(c_main, dtype=np.float32)
    col_acc = np.array(c_accent, dtype=np.float32)
    col_em = np.array(em_color, dtype=np.float32)

    alb = np.broadcast_to(col_main, (s, s, 3)).copy()
    m_map = np.full((s, s), met, dtype=np.float32)
    r_map = np.full((s, s), rgh, dtype=np.float32)
    h_map = np.full((s, s), 0.5, dtype=np.float32)
    emi = np.zeros((s, s, 3), dtype=np.float32)

    # Fine surface patina/brushed grain
    streak = _fbm(s, s, seed + 31, octaves=2, base_freq=8)
    grain = (n1 - 0.5) * 0.10 + (n2 - 0.5) * 0.06
    h_map += (n1 - 0.5) * 0.16 + (n2 - 0.5) * 0.08

    if kind == "plate":
        # Clean satin armor plating with inset border bevel, panel seams, corner rivets, subtle grime
        border = np.maximum(np.abs(cx), np.abs(cy))
        seam = np.where((border > 0.415) & (border < 0.445), 1.0, 0.0)
        mid_seam = np.where((np.abs(cy) < 0.012) | ((np.abs(cx) < 0.012) & (yy > 0.5)), 1.0, 0.0)
        rivets = np.zeros((s, s), dtype=np.float32)
        for rx in (0.13, 0.87):
            for ry in (0.13, 0.87, 0.50):
                d = np.sqrt((xx - rx) ** 2 + (yy - ry) ** 2)
                rivets = np.maximum(rivets, np.clip(1.0 - d / 0.032, 0.0, 1.0))
        alb = alb * (1.0 + grain[..., None] * 0.8)
        alb = alb * (1.0 - 0.28 * seam[..., None]) + col_acc * (0.14 * rivets[..., None])
        alb = alb * (1.0 - 0.16 * mid_seam[..., None])
        # Edge highlight just inside seam
        rim = np.where((border > 0.39) & (border <= 0.415), 1.0, 0.0)
        alb += col_acc * (0.16 * rim[..., None])
        h_map += 0.22 * rivets - 0.30 * seam - 0.18 * mid_seam + 0.08 * rim
        r_map = np.clip(r_map + (n2 - 0.5) * 0.10 + 0.18 * seam - 0.08 * rim, 0.08, 0.96)
        m_map = np.clip(m_map - 0.12 * seam + 0.10 * rivets, 0.0, 1.0)

    elif kind == "metal_trim":
        # Burnished antique gold / metallic violet trim with filigree bands
        brushed = 0.5 + 0.5 * np.sin((yy * 42.0 + n1 * 4.0) * math.pi)
        band = np.where((np.abs(cy) > 0.30) & (np.abs(cy) < 0.38), 1.0, 0.0)
        rivet_row = np.zeros((s, s), dtype=np.float32)
        for rx in np.linspace(0.10, 0.90, 6):
            for ry in (0.16, 0.84):
                d = np.sqrt((xx - rx) ** 2 + (yy - ry) ** 2)
                rivet_row = np.maximum(rivet_row, np.clip(1.0 - d / 0.028, 0.0, 1.0))
        alb = alb * (0.90 + 0.16 * brushed[..., None] + grain[..., None] * 0.45)
        alb = alb * (1.0 - 0.18 * band[..., None]) + col_acc * (0.20 * rivet_row[..., None])
        h_map += 0.14 * brushed - 0.20 * band + 0.24 * rivet_row
        r_map = np.clip(r_map + (n1 - 0.5) * 0.09 - 0.06 * brushed, 0.08, 0.72)

    elif kind == "joint_rib":
        # Corrugated dark mechanical hydraulic ribbing
        ribs = np.sin(yy * 14.0 * math.pi)
        rib_pos = np.clip(ribs * 0.5 + 0.5, 0.0, 1.0)
        panel = np.where(np.abs(cx) < 0.04, 1.0, 0.0)
        alb = alb * (0.65 + 0.45 * rib_pos[..., None]) + col_acc * (0.12 * panel[..., None])
        h_map = 0.5 + 0.34 * ribs + 0.14 * panel + (n2 - 0.5) * 0.06
        r_map = np.clip(r_map + 0.16 * (1.0 - rib_pos), 0.15, 0.92)
        m_map = np.clip(m_map - 0.10 * (1.0 - rib_pos), 0.0, 1.0)

    elif kind == "gothic_chest":
        # Gothic cathedral pointed-arch tracery relief framed in gold
        arch_d = np.zeros((s, s), dtype=np.float32)
        trim_mask = np.zeros((s, s), dtype=np.float32)
        for ox in (-0.28, 0.0, 0.28):
            lx = np.abs(xx - (0.5 + ox))
            ly = yy
            w_a = 0.115
            in_body = (lx < w_a) & (ly > 0.38) & (ly < 0.88)
            in_top = (ly <= 0.38) & (ly > 0.14) & ((lx / w_a) ** 1.6 + ((0.38 - ly) / 0.24) ** 1.3 < 1.0)
            inside = in_body | in_top
            edge_body = (np.abs(lx - w_a) < 0.018) & (ly > 0.38) & (ly < 0.88)
            curve = (lx / w_a) ** 1.6 + ((0.38 - ly) / 0.24) ** 1.3
            edge_top = (ly <= 0.39) & (ly > 0.12) & (np.abs(curve - 1.0) < 0.24)
            arch_d = np.maximum(arch_d, inside.astype(np.float32))
            trim_mask = np.maximum(trim_mask, (edge_body | edge_top).astype(np.float32))
        # Outer frame
        frame = ((np.abs(cx) > 0.44) | (np.abs(cy) > 0.44)).astype(np.float32)
        trim_mask = np.maximum(trim_mask, frame)
        alb = alb * (1.0 - 0.36 * arch_d[..., None] + grain[..., None] * 0.7)
        alb = alb * (1.0 - trim_mask[..., None]) + col_acc * trim_mask[..., None]
        h_map += -0.26 * arch_d + 0.34 * trim_mask
        m_map = np.clip(m_map * (1.0 - trim_mask) + 0.90 * trim_mask, 0.0, 1.0)
        r_map = np.clip(r_map * (1.0 - trim_mask) + 0.28 * trim_mask, 0.12, 0.92)
        nrm_strength = 3.4

    elif kind == "rune_ceramic":
        # Ivory ceramic + glowing Sumerian cyan-teal geometric glyphs
        border = np.maximum(np.abs(cx), np.abs(cy))
        gold_frame = ((border > 0.40) & (border < 0.47)).astype(np.float32)
        # Geometric glyph circuit lines inside tile
        glyph = np.zeros((s, s), dtype=np.float32)
        lines = [
            (0.20, 0.28, 0.80, 0.28),
            (0.20, 0.72, 0.80, 0.72),
            (0.50, 0.28, 0.50, 0.72),
            (0.28, 0.28, 0.28, 0.50),
            (0.72, 0.50, 0.72, 0.72),
            (0.36, 0.50, 0.64, 0.50),
        ]
        for x0, y0, x1, y1 in lines:
            if abs(y0 - y1) < 1e-4:
                m = (np.abs(yy - y0) < 0.020) & (xx >= min(x0, x1)) & (xx <= max(x0, x1))
            else:
                m = (np.abs(xx - x0) < 0.020) & (yy >= min(y0, y1)) & (yy <= max(y0, y1))
            glyph = np.maximum(glyph, m.astype(np.float32))
        dia = (np.abs(cx) + np.abs(cy) < 0.13) & (np.abs(cx) + np.abs(cy) > 0.08)
        glyph = np.maximum(glyph, dia.astype(np.float32))
        alb = alb * (1.0 + grain[..., None] * 0.4)
        alb = alb * (1.0 - gold_frame[..., None]) + col_acc * gold_frame[..., None]
        alb = alb * (1.0 - 0.80 * glyph[..., None]) + col_em * (0.85 * glyph[..., None])
        h_map += 0.20 * gold_frame - 0.28 * glyph
        m_map = np.clip(m_map * (1.0 - gold_frame) + 0.90 * gold_frame, 0.0, 1.0)
        r_map = np.clip(r_map * (1.0 - gold_frame) + 0.24 * gold_frame - 0.10 * glyph, 0.08, 0.88)
        emi = glyph[..., None] * col_em * em_gain

    elif kind == "reactor_disc":
        # Radial segmented cyan turbine arc-reactor core for Chrono Golem
        ang = np.arctan2(cy, cx)
        spokes = (np.abs(np.sin(ang * 8.0)) > 0.36).astype(np.float32)
        core = np.clip(1.0 - rad / 0.20, 0.0, 1.0)
        ring = ((rad > 0.22) & (rad < 0.39)).astype(np.float32) * spokes
        bezel = ((rad >= 0.40) & (rad < 0.49)).astype(np.float32)
        glow_mask = np.clip(core * 0.95 + ring * 0.88, 0.0, 1.0)
        alb = np.broadcast_to(col_main, (s, s, 3)).copy()
        alb = alb * (1.0 - bezel[..., None]) + col_acc * bezel[..., None]
        alb = alb * (1.0 - glow_mask[..., None]) + col_em * (0.95 * glow_mask[..., None])
        h_map = 0.35 + 0.40 * bezel + 0.20 * ring + 0.15 * core
        m_map = np.clip(0.35 + 0.55 * bezel, 0.0, 1.0)
        r_map = np.clip(0.45 - 0.22 * bezel - 0.28 * glow_mask, 0.06, 0.78)
        emi = glow_mask[..., None] * col_em * em_gain

    elif kind == "whale_belly":
        # Corrugated dark cosmic navy-indigo ribbed whale skin with subtle stars
        ribs = np.sin(xx * 22.0 * math.pi + np.sin(yy * 4.0) * 0.4)
        rp = np.clip(ribs * 0.5 + 0.5, 0.0, 1.0)
        rng = np.random.default_rng(seed + 99)
        stars = (rng.random((s, s)) > 0.996).astype(np.float32)
        alb = alb * (0.72 + 0.38 * rp[..., None] + grain[..., None] * 0.5)
        alb += np.array([0.45, 0.65, 1.0], dtype=np.float32) * (0.35 * stars[..., None])
        h_map = 0.5 + 0.30 * ribs + (n1 - 0.5) * 0.08
        r_map = np.clip(r_map + 0.14 * (1.0 - rp), 0.18, 0.88)
        emi = stars[..., None] * np.array([0.22, 0.45, 0.85], dtype=np.float32) * 0.55

    elif kind == "whale_plate":
        # White ceramic + gold panel trim with subtle glowing cyan viewport slits
        border = np.maximum(np.abs(cx), np.abs(cy))
        gold_e = ((border > 0.39) & (border < 0.47)).astype(np.float32)
        slits = np.zeros((s, s), dtype=np.float32)
        for ry in (0.32, 0.68):
            m = (np.abs(yy - ry) < 0.032) & (xx > 0.22) & (xx < 0.78) & (np.sin(xx * 26.0) > -0.25)
            slits = np.maximum(slits, m.astype(np.float32))
        alb = alb * (1.0 + grain[..., None] * 0.45)
        alb = alb * (1.0 - gold_e[..., None]) + col_acc * gold_e[..., None]
        alb = alb * (1.0 - slits[..., None]) + col_em * (0.9 * slits[..., None])
        h_map += 0.20 * gold_e - 0.25 * slits
        m_map = np.clip(m_map * (1.0 - gold_e) + 0.90 * gold_e, 0.0, 1.0)
        r_map = np.clip(r_map * (1.0 - gold_e) + 0.24 * gold_e - 0.14 * slits, 0.08, 0.80)
        emi = slits[..., None] * col_em * em_gain

    elif kind == "clockwork_brass":
        # Concentric riveted clockwork bronze gear texture
        ang = np.arctan2(cy, cx)
        teeth = ((rad > 0.32) & (rad < 0.46) & (np.sin(ang * 12.0) > 0.0)).astype(np.float32)
        inner_ring = ((rad > 0.18) & (rad < 0.26)).astype(np.float32)
        spokes = ((rad >= 0.08) & (rad <= 0.33) & (np.abs(np.sin(ang * 3.0)) < 0.22)).astype(np.float32)
        gear_m = np.clip(teeth + inner_ring + spokes, 0.0, 1.0)
        alb = col_acc * (0.42 + 0.58 * (1.0 - gear_m[..., None])) + alb * gear_m[..., None]
        alb *= (0.92 + 0.14 * streak[..., None])
        h_map = 0.28 + 0.45 * gear_m + (n2 - 0.5) * 0.06
        r_map = np.clip(0.55 - 0.28 * gear_m, 0.16, 0.78)
        m_map = np.clip(0.55 + 0.40 * gear_m, 0.0, 1.0)

    elif kind == "emissive":
        # Restrained jewel-like glow (never flat blown-out white under AgX)
        vign = np.clip(1.0 - (rad / 0.68) ** 2.2, 0.38, 1.0)
        alb = col_em * (0.72 + 0.28 * vign[..., None])
        m_map = np.full((s, s), 0.12, dtype=np.float32)
        r_map = np.full((s, s), 0.18, dtype=np.float32)
        emi = col_em * vign[..., None] * em_gain

    elif kind == "gem":
        # Faceted cosmic infinity gem with crisp inner glint
        d_f = np.abs(cx) * 1.1 + np.abs(cy) * 0.75
        facet = np.clip(1.0 - d_f / 0.48, 0.18, 1.0)
        rim = np.where((d_f > 0.30) & (d_f < 0.46), 0.22, 0.0)
        alb = col_main * (0.65 + 0.55 * facet[..., None]) + col_em * rim[..., None]
        h_map = 0.5 + 0.35 * facet
        m_map = np.full((s, s), 0.25, dtype=np.float32)
        r_map = np.full((s, s), 0.09, dtype=np.float32)
        emi = col_em * (0.55 + 0.45 * facet[..., None]) * em_gain

    elif kind == "indigo_cosmos":
        # Deep royal cosmic indigo armor with subtle golden stardust + brushed edges
        rng = np.random.default_rng(seed + 77)
        stars = (rng.random((s, s)) > 0.992).astype(np.float32)
        border = np.maximum(np.abs(cx), np.abs(cy))
        gold_e = ((border > 0.415) & (border < 0.475)).astype(np.float32)
        swirl = _fbm(s, s, seed + 55, octaves=3, base_freq=4)
        alb = alb * (0.76 + 0.42 * swirl[..., None]) + np.array([0.85, 0.80, 0.55], dtype=np.float32) * (0.35 * stars[..., None])
        alb = alb * (1.0 - gold_e[..., None]) + col_acc * gold_e[..., None]
        h_map += 0.24 * gold_e
        m_map = np.clip(m_map * (1.0 - gold_e) + 0.92 * gold_e, 0.0, 1.0)
        r_map = np.clip(r_map + (swirl - 0.5) * 0.14 - 0.14 * gold_e, 0.10, 0.72)
        emi = stars[..., None] * np.array([0.35, 0.45, 0.90], dtype=np.float32) * 0.35

    elif kind == "wing_blade":
        # Metallic crimson/obsidian bladed wing panel with gold beveled spine
        spine = (np.abs(cy) < 0.08).astype(np.float32)
        edge = (np.abs(cy) > 0.39).astype(np.float32)
        ribs = np.where((np.sin(xx * 18.0 * math.pi) > 0.72) & (np.abs(cy) < 0.38), 1.0, 0.0)
        alb = alb * (0.88 + 0.18 * (n1[..., None] - 0.5) - 0.18 * ribs[..., None])
        alb = alb * (1.0 - edge[..., None]) + col_acc * edge[..., None]
        alb = alb * (1.0 - 0.70 * spine[..., None]) + col_acc * (0.75 * spine[..., None])
        h_map += 0.22 * edge + 0.16 * spine - 0.15 * ribs
        m_map = np.clip(m_map + 0.20 * (edge + spine), 0.0, 1.0)
        r_map = np.clip(r_map - 0.12 * (edge + spine), 0.10, 0.70)

    alb = np.clip(alb, 0.0, 1.0)
    m_map = np.clip(m_map, 0.0, 1.0)
    r_map = np.clip(r_map, 0.05, 0.98)
    nrm = _height_to_normal(h_map, strength=nrm_strength)
    emi = np.clip(emi, 0.0, 1.0)
    return {"albedo": alb, "metallic": m_map, "roughness": r_map, "normal": nrm, "emissive": emi}


def _save_atlas(tiles: Sequence[Dict[str, np.ndarray]], out_dir: pathlib.Path, species_id: str) -> Dict[str, pathlib.Path]:
    assert len(tiles) == 16, f"Expected 16 tiles, got {len(tiles)}"
    out_dir.mkdir(parents=True, exist_ok=True)
    paths: Dict[str, pathlib.Path] = {}
    for ch, mode in (("albedo", "RGB"), ("metallic", "L"), ("roughness", "L"), ("normal", "RGB"), ("emissive", "RGB")):
        if mode == "RGB":
            canvas = np.zeros((ATLAS_SIZE, ATLAS_SIZE, 3), dtype=np.float32)
        else:
            canvas = np.zeros((ATLAS_SIZE, ATLAS_SIZE), dtype=np.float32)
        for idx, t in enumerate(tiles):
            row = idx // GRID_N
            col = idx % GRID_N
            # Note: UV v=0 is bottom of image, so row=0 maps to bottom in _tile_uv!
            # Flip row placement to match standard top-down PNG layout:
            y0 = (GRID_N - 1 - row) * TILE_SIZE
            x0 = col * TILE_SIZE
            canvas[y0:y0 + TILE_SIZE, x0:x0 + TILE_SIZE] = t[ch]
        u8 = np.clip(canvas * 255.0 + 0.5, 0, 255).astype(np.uint8)
        im = Image.fromarray(u8, mode=mode)
        p = out_dir / f"{species_id}_{ch}.png"
        im.save(p, format="PNG", optimize=True, compress_level=9)
        paths[ch] = p
    return paths


def build_species_atlas(species_id: str, out_dir: pathlib.Path) -> Dict[str, pathlib.Path]:
    """Build faithful 4x4 512x512 PBR atlas matching each species' _3d_ref.jpg + 2D portrait."""
    if species_id == "rift_chrono_golem":
        # 0: warm ceramic armor, 1: slate gunmetal, 2: burnished brass gold, 3: dark joint ribs
        # 4: cyan radial reactor disc, 5: cyan glow eyes, 6: clockwork bronze gear, 7: dark iron trim
        tiles = [
            _make_tile("plate", (0.64, 0.64, 0.62), (0.86, 0.82, 0.72), 0.16, 0.36, 101),
            _make_tile("plate", (0.24, 0.28, 0.33), (0.48, 0.52, 0.58), 0.74, 0.40, 102),
            _make_tile("metal_trim", (0.70, 0.55, 0.24), (0.94, 0.80, 0.44), 0.92, 0.26, 103),
            _make_tile("joint_rib", (0.14, 0.16, 0.19), (0.34, 0.38, 0.44), 0.78, 0.46, 104),
            _make_tile("reactor_disc", (0.06, 0.12, 0.16), (0.68, 0.54, 0.24), 0.28, 0.18, 105, (0.18, 0.88, 1.00), 1.0),
            _make_tile("emissive", (0.18, 0.86, 1.00), (0.50, 0.96, 1.00), 0.10, 0.15, 106, (0.18, 0.86, 1.00), 0.98),
            _make_tile("clockwork_brass", (0.64, 0.47, 0.20), (0.16, 0.16, 0.18), 0.86, 0.32, 107),
            _make_tile("plate", (0.19, 0.22, 0.27), (0.42, 0.46, 0.52), 0.82, 0.36, 108),
        ]
    elif species_id == "rift_void_dreadnought":
        # 0: pearl-ceramic dorsal carapace, 1: antique gold plating, 2: corrugated navy whale belly
        # 3: dark indigo flank skin, 4: whale_plate w/ cyan slits, 5: cyan glow eyes/gill/maw
        # 6: gunmetal thruster vents, 7: dark obsidian spine accents
        tiles = [
            _make_tile("plate", (0.66, 0.67, 0.66), (0.90, 0.84, 0.72), 0.22, 0.32, 201),
            _make_tile("metal_trim", (0.72, 0.57, 0.26), (0.94, 0.80, 0.46), 0.92, 0.25, 202),
            _make_tile("whale_belly", (0.11, 0.14, 0.28), (0.26, 0.30, 0.48), 0.34, 0.42, 203),
            _make_tile("indigo_cosmos", (0.13, 0.16, 0.36), (0.70, 0.58, 0.30), 0.42, 0.34, 204),
            _make_tile("whale_plate", (0.66, 0.66, 0.65), (0.72, 0.57, 0.26), 0.28, 0.30, 205, (0.18, 0.86, 1.00), 0.95),
            _make_tile("emissive", (0.16, 0.86, 1.00), (0.50, 0.95, 1.00), 0.10, 0.14, 206, (0.16, 0.86, 1.00), 0.96),
            _make_tile("joint_rib", (0.13, 0.14, 0.19), (0.36, 0.39, 0.48), 0.82, 0.40, 207),
            _make_tile("plate", (0.18, 0.21, 0.34), (0.48, 0.52, 0.66), 0.72, 0.34, 208),
        ]
    elif species_id == "eclipse_twin_seraph":
        # Left (-X): 0=ivory solar armor, 1=radiant gold trim, 2=solar amber eye, 3=ivory pearl rib
        # Right (+X): 4=obsidian void armor, 5=metallic violet trim, 6=amethyst eye, 7=obsidian rib
        tiles = [
            _make_tile("plate", (0.70, 0.69, 0.66), (0.94, 0.82, 0.46), 0.22, 0.30, 301),
            _make_tile("metal_trim", (0.80, 0.62, 0.22), (0.98, 0.86, 0.46), 0.94, 0.22, 302),
            _make_tile("emissive", (1.00, 0.78, 0.24), (1.00, 0.92, 0.62), 0.12, 0.14, 303, (1.00, 0.76, 0.22), 0.96),
            _make_tile("joint_rib", (0.54, 0.50, 0.42), (0.84, 0.72, 0.40), 0.52, 0.38, 304),
            _make_tile("plate", (0.15, 0.13, 0.20), (0.50, 0.36, 0.72), 0.76, 0.32, 305),
            _make_tile("metal_trim", (0.42, 0.30, 0.64), (0.68, 0.54, 0.92), 0.92, 0.24, 306),
            _make_tile("emissive", (0.72, 0.34, 1.00), (0.90, 0.60, 1.00), 0.12, 0.14, 307, (0.70, 0.32, 1.00), 0.98),
            _make_tile("joint_rib", (0.11, 0.10, 0.16), (0.36, 0.28, 0.54), 0.76, 0.40, 308),
        ]
    elif species_id == "eclipse_umbral_warden":
        # 0: hammered obsidian-iron, 1: tarnished antique gold, 2: gothic cathedral chest tracery
        # 3: dark iron joint ribs, 4: deep horn obsidian, 5: crimson glow eye slits, 6: warm eclipse amber rim, 7: aged iron plates
        tiles = [
            _make_tile("plate", (0.17, 0.17, 0.20), (0.42, 0.38, 0.31), 0.82, 0.36, 401),
            _make_tile("metal_trim", (0.66, 0.51, 0.23), (0.90, 0.74, 0.38), 0.92, 0.28, 402),
            _make_tile("gothic_chest", (0.17, 0.17, 0.20), (0.70, 0.54, 0.24), 0.82, 0.34, 403),
            _make_tile("joint_rib", (0.11, 0.11, 0.14), (0.32, 0.29, 0.23), 0.80, 0.44, 404),
            _make_tile("plate", (0.12, 0.11, 0.14), (0.32, 0.28, 0.28), 0.50, 0.32, 405),
            _make_tile("emissive", (0.98, 0.18, 0.14), (1.00, 0.40, 0.22), 0.10, 0.14, 406, (0.96, 0.16, 0.12), 1.00),
            _make_tile("emissive", (0.92, 0.58, 0.18), (1.00, 0.80, 0.38), 0.15, 0.18, 407, (0.90, 0.54, 0.16), 0.76),
            _make_tile("plate", (0.24, 0.23, 0.26), (0.48, 0.44, 0.38), 0.86, 0.34, 408),
        ]
    elif species_id == "anu_omega_sentinel":
        # 0: cool ivory-pearl ceramic, 1: antique gold filigree, 2: rune ceramic w/ vivid cyan glyphs
        # 3: dark slate-titanium under-joints, 4: electric cyan glow eye/core, 5: brushed silver-white edge
        # 6: gold rune emblem, 7: satin dark inner rib
        tiles = [
            _make_tile("plate", (0.64, 0.65, 0.65), (0.88, 0.80, 0.58), 0.16, 0.30, 501),
            _make_tile("metal_trim", (0.74, 0.57, 0.22), (0.96, 0.84, 0.46), 0.94, 0.23, 502),
            _make_tile("rune_ceramic", (0.63, 0.65, 0.66), (0.74, 0.57, 0.22), 0.18, 0.30, 503, (0.12, 0.78, 0.98), 0.92),
            _make_tile("joint_rib", (0.22, 0.24, 0.29), (0.46, 0.48, 0.54), 0.76, 0.38, 504),
            _make_tile("emissive", (0.14, 0.80, 1.00), (0.52, 0.95, 1.00), 0.10, 0.14, 505, (0.14, 0.80, 1.00), 0.98),
            _make_tile("plate", (0.58, 0.60, 0.64), (0.84, 0.86, 0.86), 0.36, 0.26, 506),
            _make_tile("metal_trim", (0.80, 0.64, 0.28), (0.22, 0.82, 0.98), 0.92, 0.22, 507),
            _make_tile("joint_rib", (0.16, 0.18, 0.23), (0.36, 0.38, 0.44), 0.80, 0.42, 508),
        ]
    elif species_id == "anu_twilight_herald":
        # 0: dark obsidian-black armor, 1: rich crimson-burgundy armor, 2: antique gold trim
        # 3: wing_blade (crimson w/ gold edge), 4: dark gunmetal joint ribs, 5: glowing crimson eyes/core
        # 6: spiked crown dark steel, 7: wing_blade (obsidian w/ gold spine)
        tiles = [
            _make_tile("plate", (0.14, 0.14, 0.16), (0.34, 0.31, 0.28), 0.82, 0.36, 601),
            _make_tile("plate", (0.56, 0.11, 0.15), (0.82, 0.60, 0.28), 0.70, 0.30, 602),
            _make_tile("metal_trim", (0.72, 0.56, 0.24), (0.94, 0.78, 0.42), 0.92, 0.24, 603),
            _make_tile("wing_blade", (0.58, 0.11, 0.16), (0.76, 0.59, 0.26), 0.76, 0.28, 604),
            _make_tile("joint_rib", (0.11, 0.11, 0.14), (0.30, 0.28, 0.26), 0.80, 0.44, 605),
            _make_tile("emissive", (0.98, 0.16, 0.18), (1.00, 0.44, 0.32), 0.10, 0.14, 606, (0.98, 0.14, 0.16), 1.00),
            _make_tile("plate", (0.20, 0.19, 0.22), (0.48, 0.44, 0.40), 0.88, 0.28, 607),
            _make_tile("wing_blade", (0.18, 0.15, 0.19), (0.72, 0.56, 0.24), 0.82, 0.32, 608),
        ]
    elif species_id == "malakor_sovereign_eclipse":
        # 0: obsidian-black royal plate, 1: royal cosmic indigo-navy, 2: burnished antique gold filigree
        # 3: gothic_chest tracery, 4: dark gunmetal joints, 5: glowing cyan T-visor (2D portrait iconic!)
        # 6: indigo_cosmos cloak skirt, 7: burnished silver steel (hands/toes)
        # 8..13: 6 distinct Infinity Cosmic Gems! (Red, Orange, Yellow, Green, Blue, Violet)
        tiles = [
            _make_tile("plate", (0.14, 0.14, 0.18), (0.40, 0.35, 0.28), 0.84, 0.34, 701),
            _make_tile("indigo_cosmos", (0.19, 0.24, 0.48), (0.80, 0.64, 0.28), 0.66, 0.28, 702),
            _make_tile("metal_trim", (0.78, 0.62, 0.24), (0.98, 0.86, 0.46), 0.94, 0.22, 703),
            _make_tile("gothic_chest", (0.15, 0.17, 0.30), (0.80, 0.64, 0.25), 0.82, 0.30, 704),
            _make_tile("joint_rib", (0.11, 0.12, 0.16), (0.34, 0.36, 0.44), 0.82, 0.40, 705),
            _make_tile("emissive", (0.18, 0.90, 1.00), (0.64, 0.98, 1.00), 0.10, 0.12, 706, (0.18, 0.90, 1.00), 1.00),
            _make_tile("indigo_cosmos", (0.15, 0.20, 0.42), (0.80, 0.64, 0.26), 0.50, 0.34, 707),
            _make_tile("plate", (0.44, 0.46, 0.52), (0.78, 0.80, 0.84), 0.90, 0.26, 708),
            _make_tile("gem", (0.96, 0.12, 0.16), (1.00, 0.48, 0.40), 0.25, 0.08, 709, (1.00, 0.14, 0.18), 1.00),  # 8: Red
            _make_tile("gem", (0.98, 0.46, 0.08), (1.00, 0.74, 0.30), 0.25, 0.08, 710, (1.00, 0.48, 0.10), 1.00),  # 9: Orange
            _make_tile("gem", (0.98, 0.84, 0.12), (1.00, 0.96, 0.54), 0.25, 0.08, 711, (1.00, 0.86, 0.14), 0.96),  # 10: Yellow
            _make_tile("gem", (0.12, 0.84, 0.30), (0.44, 0.98, 0.58), 0.25, 0.08, 712, (0.14, 0.90, 0.32), 1.00),  # 11: Green
            _make_tile("gem", (0.12, 0.48, 0.98), (0.44, 0.78, 1.00), 0.25, 0.08, 713, (0.16, 0.56, 1.00), 1.00),  # 12: Blue
            _make_tile("gem", (0.66, 0.20, 0.98), (0.88, 0.54, 1.00), 0.25, 0.08, 714, (0.70, 0.22, 1.00), 1.00),  # 13: Violet
        ]
    else:
        raise ValueError(f"Unknown species: {species_id}")

    # Pad remaining unused slots cleanly up to 16
    while len(tiles) < 16:
        tiles.append(tiles[len(tiles) % 4])
    return _save_atlas(tiles, out_dir, species_id)


# ---------------------------------------------------------------------------
# Composable BMesh Sculpting Toolkit
# ---------------------------------------------------------------------------

def _tile_uv(tile_idx: int, u: float, v: float) -> Tuple[float, float]:
    row = tile_idx // GRID_N
    col = tile_idx % GRID_N
    pad = 0.012
    u = max(0.0, min(1.0, u))
    v = max(0.0, min(1.0, v))
    tu = (col + pad + u * (1.0 - 2.0 * pad)) / float(GRID_N)
    tv = (row + pad + v * (1.0 - 2.0 * pad)) / float(GRID_N)
    return (tu, tv)


class MeshBuilder:
    def __init__(self) -> None:
        self.bm = bmesh.new()
        self.uv_layer = self.bm.loops.layers.uv.new("UVMap")

    def _finish_face(self, face: bmesh.types.BMFace, uvs: Sequence[Tuple[float, float]],
                     tile: int, smooth: bool) -> None:
        face.smooth = smooth
        for loop, (u, v) in zip(face.loops, uvs):
            loop[self.uv_layer].uv = _tile_uv(tile, u, v)

    def _add_face_safe(self, verts: Sequence[bmesh.types.BMVert],
                       uvs: Sequence[Tuple[float, float]], tile: int, smooth: bool) -> Optional[bmesh.types.BMFace]:
        if len(verts) < 3:
            return None
        try:
            f = self.bm.faces.new(verts)
        except ValueError:
            return None
        self._finish_face(f, uvs, tile, smooth)
        return f

    def _box_uv(self, co: Vector, mn: Vector, mx: Vector, n: Vector) -> Tuple[float, float]:
        sx = max(1e-4, mx.x - mn.x)
        sy = max(1e-4, mx.y - mn.y)
        sz = max(1e-4, mx.z - mn.z)
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        if az >= ax and az >= ay:
            return ((co.x - mn.x) / sx, (co.y - mn.y) / sy)
        if ax >= ay:
            return ((co.y - mn.y) / sy, (co.z - mn.z) / sz)
        return ((co.x - mn.x) / sx, (co.z - mn.z) / sz)

    def _assign_bbox_uvs(self, faces: Sequence[bmesh.types.BMFace], verts: Sequence[bmesh.types.BMVert],
                         tile: int, smooth: bool) -> None:
        if not verts:
            return
        mn = Vector((min(v.co.x for v in verts), min(v.co.y for v in verts), min(v.co.z for v in verts)))
        mx = Vector((max(v.co.x for v in verts), max(v.co.y for v in verts), max(v.co.z for v in verts)))
        for f in faces:
            f.normal_update()
            f.smooth = smooth
            n = f.normal
            for loop in f.loops:
                u, v = self._box_uv(loop.vert.co, mn, mx, n)
                loop[self.uv_layer].uv = _tile_uv(tile, u, v)

    def loft(self, rings: Sequence[Tuple[Vector, Vector, Vector, float, float]],
             segs: int = 12, tile: int = 0, sq: float = 2.0,
             cap_start: bool = True, cap_end: bool = True,
             smooth: bool = True, v_tile: float = 1.0,
             ridge_amp: float = 0.0, ridge_freq: int = 0,
             tile_fn: Optional[Callable[[Vector], int]] = None) -> List[bmesh.types.BMVert]:
        """
        Loft a sculpted tube/torso/hull across cross-section rings.
        Each ring = (center, axis_u, axis_v, radius_u, radius_v).
        `sq` > 2 creates crisp beveled squircle armor cross-sections.
        """
        all_rings: List[List[bmesh.types.BMVert]] = []
        created: List[bmesh.types.BMVert] = []
        for ri, (ctr, au, av, ru, rv) in enumerate(rings):
            ring_v: List[bmesh.types.BMVert] = []
            u_n = au.normalized()
            v_n = av.normalized()
            for si in range(segs):
                a = 2.0 * math.pi * si / segs
                ca, sa = math.cos(a), math.sin(a)
                if abs(sq - 2.0) > 1e-3:
                    p = 2.0 / sq
                    ca = math.copysign(abs(ca) ** p, ca)
                    sa = math.copysign(abs(sa) ** p, sa)
                mod = 1.0 + (ridge_amp * math.cos(a * ridge_freq) if ridge_freq > 0 else 0.0)
                pos = ctr + u_n * (ca * ru * mod) + v_n * (sa * rv * mod)
                vert = self.bm.verts.new(pos)
                ring_v.append(vert)
                created.append(vert)
            all_rings.append(ring_v)

        nr = len(all_rings)
        for ri in range(nr - 1):
            r0 = all_rings[ri]
            r1 = all_rings[ri + 1]
            v0 = (ri / max(1, nr - 1)) * v_tile
            v1 = ((ri + 1) / max(1, nr - 1)) * v_tile
            for si in range(segs):
                sn = (si + 1) % segs
                vs = [r0[si], r0[sn], r1[sn], r1[si]]
                u0 = si / segs
                u1 = (si + 1) / segs
                t_use = tile if tile_fn is None else tile_fn((vs[0].co + vs[1].co + vs[2].co + vs[3].co) * 0.25)
                self._add_face_safe(vs, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], t_use, smooth)

        if cap_start and segs >= 3:
            c0 = self.bm.verts.new(rings[0][0])
            created.append(c0)
            for si in range(segs):
                sn = (si + 1) % segs
                vs = [c0, all_rings[0][sn], all_rings[0][si]]
                t_use = tile if tile_fn is None else tile_fn((vs[0].co + vs[1].co + vs[2].co) * (1.0 / 3.0))
                self._add_face_safe(vs, [(0.5, 0.5), (0.8, 0.2), (0.2, 0.2)], t_use, smooth)
        if cap_end and segs >= 3:
            c1 = self.bm.verts.new(rings[-1][0])
            created.append(c1)
            for si in range(segs):
                sn = (si + 1) % segs
                vs = [c1, all_rings[-1][si], all_rings[-1][sn]]
                t_use = tile if tile_fn is None else tile_fn((vs[0].co + vs[1].co + vs[2].co) * (1.0 / 3.0))
                self._add_face_safe(vs, [(0.5, 0.5), (0.2, 0.8), (0.8, 0.8)], t_use, smooth)
        return created

    def _ortho_basis(self, axis: Vector) -> Tuple[Vector, Vector]:
        a = axis.normalized()
        ref = Vector((0.0, 1.0, 0.0)) if abs(a.y) < 0.85 else Vector((1.0, 0.0, 0.0))
        u = ref.cross(a).normalized()
        v = a.cross(u).normalized()
        return u, v

    def limb(self, p0: Vector, p1: Vector, r0: float, r1: float,
             segs: int = 10, bulge: float = 1.08, squash_y: float = 1.0,
             sq: float = 2.0, tile: int = 0, smooth: bool = True,
             cap: bool = True) -> List[bmesh.types.BMVert]:
        d = p1 - p0
        if d.length < 1e-5:
            return []
        u, v = self._ortho_basis(d)
        rings = [
            (p0, u, v, r0, r0 * squash_y),
            (p0.lerp(p1, 0.28), u, v, (r0 * 0.72 + r1 * 0.28) * bulge, (r0 * 0.72 + r1 * 0.28) * bulge * squash_y),
            (p0.lerp(p1, 0.70), u, v, (r0 * 0.30 + r1 * 0.70) * (1.0 + (bulge - 1.0) * 0.55), (r0 * 0.30 + r1 * 0.70) * (1.0 + (bulge - 1.0) * 0.55) * squash_y),
            (p1, u, v, r1, r1 * squash_y),
        ]
        return self.loft(rings, segs=segs, tile=tile, sq=sq, cap_start=cap, cap_end=cap, smooth=smooth)

    def sphere(self, center: Vector, rx: float, ry: float, rz: float,
               segs: int = 12, rings: int = 8, tile: int = 0,
               smooth: bool = True, squash_sq: float = 2.0,
               tile_fn: Optional[Callable[[Vector], int]] = None) -> List[bmesh.types.BMVert]:
        prof = []
        for i in range(1, rings):
            phi = -math.pi * 0.5 + math.pi * (i / rings)
            cp = math.cos(phi)
            sp = math.sin(phi)
            c = center + Vector((0.0, 0.0, sp * rz))
            prof.append((c, Vector((1.0, 0.0, 0.0)), Vector((0.0, 1.0, 0.0)), max(0.002, rx * cp), max(0.002, ry * cp)))
        # Add poles via caps close to pole radius
        p_bot = (center + Vector((0.0, 0.0, -rz * 0.992)), Vector((1.0, 0.0, 0.0)), Vector((0.0, 1.0, 0.0)), rx * 0.08, ry * 0.08)
        p_top = (center + Vector((0.0, 0.0, rz * 0.992)), Vector((1.0, 0.0, 0.0)), Vector((0.0, 1.0, 0.0)), rx * 0.08, ry * 0.08)
        return self.loft([p_bot] + prof + [p_top], segs=segs, tile=tile, sq=squash_sq,
                         cap_start=True, cap_end=True, smooth=smooth, tile_fn=tile_fn)

    def bevel_box(self, center: Vector, size: Tuple[float, float, float],
                  rot_deg: Tuple[float, float, float] = (0.0, 0.0, 0.0),
                  bevel: float = 0.025, segs: int = 1, tile: int = 0,
                  smooth: bool = False) -> List[bmesh.types.BMVert]:
        mat_r = Euler([math.radians(a) for a in rot_deg], 'XYZ').to_matrix().to_4x4()
        mat_s = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        mat = Matrix.Translation(center) @ mat_r @ mat_s
        ret = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mat)
        verts = ret["verts"]
        vset = set(verts)
        edges = [e for e in self.bm.edges if e.verts[0] in vset and e.verts[1] in vset]
        if bevel > 0.0:
            bw = min(bevel, min(size) * 0.32)
            bev = bmesh.ops.bevel(self.bm, geom=edges, offset=bw, segments=segs,
                                  affect='EDGES', clamp_overlap=True)
            new_v = {v for v in bev["verts"] if v.is_valid}
            new_f = {f for f in bev["faces"] if f.is_valid}
            for f in list(new_f):
                for v in f.verts:
                    if v.is_valid:
                        new_v.add(v)
            verts = list(new_v)
            faces = list({f for v in verts for f in v.link_faces if f.is_valid} | new_f)
        else:
            faces = [f for f in self.bm.faces if all(v in vset for v in f.verts)]
        self._assign_bbox_uvs(faces, verts, tile, smooth)
        return verts

    def curved_tube(self, pts: Sequence[Vector], radii: Sequence[float],
                    segs: int = 8, tile: int = 0, sq: float = 2.0,
                    squash_x: float = 1.0, smooth: bool = True,
                    cap_start: bool = True, cap_end: bool = True) -> List[bmesh.types.BMVert]:
        rings = []
        n = len(pts)
        for i in range(n):
            if i == 0:
                tang = pts[1] - pts[0]
            elif i == n - 1:
                tang = pts[-1] - pts[-2]
            else:
                tang = pts[i + 1] - pts[i - 1]
            u, v = self._ortho_basis(tang)
            r = max(0.002, radii[i])
            rings.append((pts[i], u, v, r * squash_x, r))
        return self.loft(rings, segs=segs, tile=tile, sq=sq,
                         cap_start=cap_start, cap_end=cap_end, smooth=smooth)

    def arch_ring(self, center: Vector, radius: float, tube_r: float, tube_d: float,
                  ang_start_deg: float, ang_end_deg: float, segs: int = 18,
                  tile: int = 0, smooth: bool = False, cap: bool = True) -> List[bmesh.types.BMVert]:
        """Flat-beveled or rectangular arch ring lying in the X-Z plane (facing -Y)."""
        rings = []
        for i in range(segs + 1):
            t = i / segs
            a = math.radians(ang_start_deg + (ang_end_deg - ang_start_deg) * t)
            c = center + Vector((math.cos(a) * radius, 0.0, math.sin(a) * radius))
            au = Vector((math.cos(a), 0.0, math.sin(a)))
            av = Vector((0.0, 1.0, 0.0))
            rings.append((c, au, av, tube_r, tube_d))
        return self.loft(rings, segs=6, tile=tile, sq=3.5, cap_start=cap, cap_end=cap, smooth=smooth)

    def radial_disc(self, center: Vector, normal: Vector, radius: float, thickness: float,
                    segs: int = 20, tile: int = 0, side_tile: Optional[int] = None) -> List[bmesh.types.BMVert]:
        n = normal.normalized()
        u, v = self._ortho_basis(n)
        st = tile if side_tile is None else side_tile
        f_ring: List[bmesh.types.BMVert] = []
        b_ring: List[bmesh.types.BMVert] = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            off = u * (math.cos(a) * radius) + v * (math.sin(a) * radius)
            f_ring.append(self.bm.verts.new(center + n * (thickness * 0.5) + off))
            b_ring.append(self.bm.verts.new(center - n * (thickness * 0.5) + off))
        fc = self.bm.verts.new(center + n * (thickness * 0.5))
        bc = self.bm.verts.new(center - n * (thickness * 0.5))
        for i in range(segs):
            ni = (i + 1) % segs
            a0 = 2.0 * math.pi * i / segs
            a1 = 2.0 * math.pi * ni / segs
            p0 = (0.5 + 0.46 * math.cos(a0), 0.5 + 0.46 * math.sin(a0))
            p1 = (0.5 + 0.46 * math.cos(a1), 0.5 + 0.46 * math.sin(a1))
            self._add_face_safe([fc, f_ring[i], f_ring[ni]], [(0.5, 0.5), p0, p1], tile, False)
            self._add_face_safe([bc, b_ring[ni], b_ring[i]], [(0.5, 0.5), p1, p0], tile, False)
            self._add_face_safe([f_ring[i], b_ring[i], b_ring[ni], f_ring[ni]],
                                [(i / segs, 0.0), (i / segs, 1.0), ((i + 1) / segs, 1.0), ((i + 1) / segs, 0.0)],
                                st, True)
        return f_ring + b_ring + [fc, bc]

    def blade_wing(self, root: Vector, tip: Vector, up_dir: Vector,
                   chord_root: float, chord_tip: float, thick: float,
                   tile: int = 0, edge_tile: int = 1) -> None:
        """Sharp beveled armored blade wing with subtle double-bevel diamond profile."""
        span = tip - root
        sdir = span.normalized()
        udir = (up_dir - sdir * up_dir.dot(sdir)).normalized()
        fdir = sdir.cross(udir).normalized()
        # 6-point sharp hex-blade cross section along span
        stations = [0.0, 0.25, 0.68, 1.0]
        rings = []
        for t in stations:
            ch = chord_root * (1.0 - t) + chord_tip * t
            tk = thick * (1.0 - 0.58 * t)
            arch = math.sin(t * math.pi) * chord_root * 0.08
            c = root.lerp(tip, t) + udir * arch
            # diamond/hex points
            pts = [
                c + udir * (ch * 0.52),
                c + udir * (ch * 0.22) + fdir * (tk * 0.5),
                c - udir * (ch * 0.22) + fdir * (tk * 0.5),
                c - udir * (ch * 0.52),
                c - udir * (ch * 0.22) - fdir * (tk * 0.5),
                c + udir * (ch * 0.22) - fdir * (tk * 0.5),
            ]
            rings.append([self.bm.verts.new(p) for p in pts])
        for ri in range(len(rings) - 1):
            r0, r1 = rings[ri], rings[ri + 1]
            v0, v1 = ri / (len(rings) - 1), (ri + 1) / (len(rings) - 1)
            for si in range(6):
                sn = (si + 1) % 6
                t_use = edge_tile if si in (0, 2, 3, 5) else tile
                self._add_face_safe([r0[si], r0[sn], r1[sn], r1[si]],
                                    [(0.15, v0), (0.85, v0), (0.85, v1), (0.15, v1)], t_use, False)
        # Caps
        self._add_face_safe(list(reversed(rings[0])), [(0.5, 0.1)] * 6, edge_tile, False)
        self._add_face_safe(rings[-1], [(0.5, 0.9)] * 6, edge_tile, False)

    def gem_octa(self, center: Vector, rx: float, ry: float, rz: float,
                 rot_deg: Tuple[float, float, float] = (0.0, 0.0, 0.0), tile: int = 8) -> None:
        rot = Euler([math.radians(a) for a in rot_deg], 'XYZ').to_matrix()
        top = self.bm.verts.new(center + rot @ Vector((0.0, 0.0, rz)))
        bot = self.bm.verts.new(center + rot @ Vector((0.0, 0.0, -rz)))
        ring = []
        for i in range(6):
            a = math.pi / 3.0 * i
            p = Vector((math.cos(a) * rx, math.sin(a) * ry, 0.0))
            ring.append(self.bm.verts.new(center + rot @ p))
        for i in range(6):
            ni = (i + 1) % 6
            self._add_face_safe([top, ring[i], ring[ni]], [(0.5, 0.9), (0.15, 0.5), (0.85, 0.5)], tile, False)
            self._add_face_safe([bot, ring[ni], ring[i]], [(0.5, 0.1), (0.85, 0.5), (0.15, 0.5)], tile, False)

    def spire_cone(self, base: Vector, tip: Vector, r_base: float, r_tip: float = 0.005,
                   segs: int = 6, tile: int = 0, squash_y: float = 1.0, smooth: bool = False) -> None:
        d = tip - base
        if d.length < 1e-5:
            return
        u, v = self._ortho_basis(d)
        rings = [
            (base, u, v, r_base, r_base * squash_y),
            (base.lerp(tip, 0.55), u, v, r_base * 0.48 + r_tip * 0.52, (r_base * 0.48 + r_tip * 0.52) * squash_y),
            (tip, u, v, max(0.003, r_tip), max(0.003, r_tip * squash_y)),
        ]
        self.loft(rings, segs=segs, tile=tile, cap_start=True, cap_end=True, smooth=smooth)

    def gear_wheel(self, center: Vector, normal: Vector, r_in: float, r_out: float,
                   thickness: float, n_teeth: int = 12, tile: int = 6) -> None:
        n = normal.normalized()
        u, v = self._ortho_basis(n)
        pts_in_f, pts_out_f = [], []
        pts_in_b, pts_out_b = [], []
        steps = n_teeth * 2
        for i in range(steps):
            a = 2.0 * math.pi * i / steps
            rr = r_out if (i % 2 == 0) else (r_in * 0.35 + r_out * 0.65)
            d_out = u * (math.cos(a) * rr) + v * (math.sin(a) * rr)
            d_in = u * (math.cos(a) * r_in) + v * (math.sin(a) * r_in)
            pts_out_f.append(self.bm.verts.new(center + n * (thickness * 0.5) + d_out))
            pts_in_f.append(self.bm.verts.new(center + n * (thickness * 0.5) + d_in))
            pts_out_b.append(self.bm.verts.new(center - n * (thickness * 0.5) + d_out))
            pts_in_b.append(self.bm.verts.new(center - n * (thickness * 0.5) + d_in))
        for i in range(steps):
            ni = (i + 1) % steps
            uvs = [(0.1, 0.2), (0.9, 0.2), (0.9, 0.8), (0.1, 0.8)]
            self._add_face_safe([pts_in_f[i], pts_out_f[i], pts_out_f[ni], pts_in_f[ni]], uvs, tile, False)
            self._add_face_safe([pts_out_b[i], pts_in_b[i], pts_in_b[ni], pts_out_b[ni]], uvs, tile, False)
            self._add_face_safe([pts_out_f[i], pts_out_b[i], pts_out_b[ni], pts_out_f[ni]], uvs, tile, False)
            self._add_face_safe([pts_in_b[i], pts_in_f[i], pts_in_f[ni], pts_in_b[ni]], uvs, tile, False)

    def boot_sabaton(self, ankle: Vector, foot_len: float, foot_w: float, foot_h: float,
                     tile: int = 0, trim_tile: int = 1, sole_tile: int = 3) -> None:
        """Broad sculpted armored boot facing -Y with flat grounded sole at ankle.z - foot_h."""
        z0 = ankle.z - foot_h
        # Flat sole base plate
        self.bevel_box(
            Vector((ankle.x, ankle.y - foot_len * 0.22, z0 + foot_h * 0.20)),
            (foot_w * 1.06, foot_len, foot_h * 0.40),
            bevel=foot_h * 0.14, segs=1, tile=sole_tile, smooth=False,
        )
        # Sculpted domed toe-box
        rings = [
            (Vector((ankle.x, ankle.y + foot_len * 0.24, z0 + foot_h * 0.48)), Vector((1, 0, 0)), Vector((0, 0, 1)), foot_w * 0.44, foot_h * 0.42),
            (Vector((ankle.x, ankle.y - foot_len * 0.08, z0 + foot_h * 0.56)), Vector((1, 0, 0)), Vector((0, 0, 1)), foot_w * 0.50, foot_h * 0.46),
            (Vector((ankle.x, ankle.y - foot_len * 0.44, z0 + foot_h * 0.42)), Vector((1, 0, 0)), Vector((0, 0, 1)), foot_w * 0.46, foot_h * 0.34),
            (Vector((ankle.x, ankle.y - foot_len * 0.68, z0 + foot_h * 0.24)), Vector((1, 0, 0)), Vector((0, 0, 1)), foot_w * 0.34, foot_h * 0.20),
        ]
        self.loft(rings, segs=10, tile=tile, sq=2.8, cap_start=True, cap_end=True, smooth=True)
        # Gold instep band
        self.bevel_box(
            Vector((ankle.x, ankle.y - foot_len * 0.28, z0 + foot_h * 0.56)),
            (foot_w * 0.96, foot_len * 0.18, foot_h * 0.26),
            rot_deg=(18.0, 0.0, 0.0), bevel=0.015, segs=1, tile=trim_tile, smooth=False,
        )

    def finalize_object(self, species_id: str, target_h: float, mat: bpy.types.Material) -> Tuple[bpy.types.Object, int, Tuple[float, float, float]]:
        # Remove loose vertices & recalc outward normals
        loose = [v for v in self.bm.verts if not v.link_faces]
        for v in loose:
            self.bm.verts.remove(v)
        ngons = [f for f in self.bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(self.bm, faces=ngons)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)

        # Normalize exact height + center XY + flush Z=0.0
        xs = [v.co.x for v in self.bm.verts]
        ys = [v.co.y for v in self.bm.verts]
        zs = [v.co.z for v in self.bm.verts]
        cx = 0.5 * (min(xs) + max(xs))
        cy = 0.5 * (min(ys) + max(ys))
        zmin = min(zs)
        cur_h = max(1e-4, max(zs) - zmin)
        sc = target_h / cur_h
        for v in self.bm.verts:
            v.co.x = (v.co.x - cx) * sc
            v.co.y = (v.co.y - cy) * sc
            v.co.z = (v.co.z - zmin) * sc

        me = bpy.data.meshes.new(species_id)
        self.bm.to_mesh(me)
        self.bm.free()
        me.materials.append(mat)
        me.calc_loop_triangles()
        tri_count = len(me.loop_triangles)

        obj = bpy.data.objects.new(species_id, me)
        bpy.context.collection.objects.link(obj)
        obj.scale = (1.0, 1.0, 1.0)
        obj.rotation_euler = (0.0, 0.0, 0.0)
        obj.location = (0.0, 0.0, 0.0)

        xs = [v.co.x for v in me.vertices]
        ys = [v.co.y for v in me.vertices]
        zs = [v.co.z for v in me.vertices]
        dims = (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))
        return obj, tri_count, dims


# ---------------------------------------------------------------------------
# Species Sculpt Builders (7 Faithful Bestiary Silhouettes)
# ---------------------------------------------------------------------------

def _hand_clawed(mb: MeshBuilder, wrist: Vector, side: float, scale: float,
                 arm_dir: Vector, tile_main: int, tile_trim: int, tile_joint: int) -> None:
    d = arm_dir.normalized()
    palm = wrist + d * (0.095 * scale)
    mb.bevel_box(palm, (0.13 * scale, 0.14 * scale, 0.15 * scale),
                 rot_deg=(0.0, -side * 18.0, 0.0), bevel=0.022 * scale, tile=tile_main, smooth=True)
    # 3 articulated armored fingers + thumb
    for fi, off_y in enumerate((-0.048, 0.0, 0.048)):
        kn = palm + Vector((side * 0.02 * scale, off_y * scale, -0.07 * scale))
        mid = kn + Vector((-side * 0.03 * scale, 0.0, -0.08 * scale))
        tip = mid + Vector((-side * 0.07 * scale, 0.0, -0.05 * scale))
        mb.limb(kn, mid, 0.026 * scale, 0.022 * scale, segs=6, tile=tile_joint, smooth=False)
        mb.limb(mid, tip, 0.021 * scale, 0.015 * scale, segs=6, tile=tile_trim, smooth=False)
    th0 = palm + Vector((-side * 0.04 * scale, -0.068 * scale, -0.01 * scale))
    th1 = th0 + Vector((-side * 0.05 * scale, -0.04 * scale, -0.06 * scale))
    mb.limb(th0, th1, 0.026 * scale, 0.018 * scale, segs=6, tile=tile_main, smooth=False)


def build_rift_chrono_golem(mb: MeshBuilder) -> None:
    """Bulky white-ceramic/slate/brass hulking mech golem with cyan radial chest core & curved wrist anchor-guards."""
    T_W, T_SL, T_GLD, T_J, T_CORE, T_EYE, T_GEAR, T_DK = 0, 1, 2, 3, 4, 5, 6, 7

    # Pelvis & waist piston column (richer mechanical armor)
    mb.bevel_box(Vector((0.0, 0.0, 1.06)), (0.72, 0.56, 0.28), bevel=0.06, segs=2, tile=T_W, smooth=True)
    mb.bevel_box(Vector((0.0, -0.11, 0.96)), (0.34, 0.44, 0.34), bevel=0.05, segs=1, tile=T_W, smooth=True)
    mb.limb(Vector((0.0, 0.0, 1.14)), Vector((0.0, 0.0, 1.44)), 0.36, 0.46, segs=14, sq=2.6, tile=T_J)
    for z in (1.23, 1.37):
        mb.bevel_box(Vector((0.0, -0.22, z)), (0.60, 0.24, 0.09), bevel=0.02, tile=T_GLD, smooth=False)
    for side in (-1.0, 1.0):
        mb.bevel_box(Vector((side * 0.40, 0.0, 1.02)), (0.14, 0.48, 0.24),
                     rot_deg=(0.0, side * 12.0, 0.0), bevel=0.03, tile=T_SL, smooth=True)

    # Massive rounded chest hull
    chest_rings = [
        (Vector((0.0, 0.02, 1.34)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.50, 0.42),
        (Vector((0.0, 0.00, 1.60)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.72, 0.56),
        (Vector((0.0, -0.02, 1.94)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.78, 0.62),
        (Vector((0.0, 0.04, 2.24)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.60, 0.52),
        (Vector((0.0, 0.08, 2.40)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.44, 0.42),
    ]
    mb.loft(chest_rings, segs=16, sq=2.4, tile=T_W, smooth=True)
    # Slate armor breast wedges & gold straps flanking chest reactor
    for side in (-1.0, 1.0):
        mb.bevel_box(Vector((side * 0.42, -0.35, 1.92)), (0.34, 0.28, 0.44),
                     rot_deg=(12.0, side * 14.0, side * 18.0), bevel=0.04, tile=T_SL, smooth=True)
        mb.bevel_box(Vector((side * 0.40, -0.36, 1.56)), (0.36, 0.22, 0.13),
                     rot_deg=(0.0, side * 26.0, side * 14.0), bevel=0.02, tile=T_GLD, smooth=False)
        mb.bevel_box(Vector((side * 0.34, -0.39, 2.16)), (0.36, 0.22, 0.12),
                     rot_deg=(0.0, -side * 24.0, side * 12.0), bevel=0.02, tile=T_GLD, smooth=False)

    # Radial glowing cyan turbine reactor core on chest (-Y)
    core_c = Vector((0.0, -0.60, 1.84))
    mb.radial_disc(core_c + Vector((0.0, -0.05, 0.0)), Vector((0.0, -1.0, 0.0)), 0.25, 0.06, segs=22, tile=T_CORE, side_tile=T_DK)
    mb.arch_ring(core_c + Vector((0.0, -0.02, 0.0)), 0.29, 0.055, 0.065, 0, 360, segs=22, tile=T_DK, smooth=True, cap=False)
    for ang_d in range(0, 360, 45):
        a = math.radians(ang_d)
        px = core_c + Vector((math.cos(a) * 0.29, -0.05, math.sin(a) * 0.29))
        mb.bevel_box(px, (0.06, 0.08, 0.06), bevel=0.01, tile=T_GLD, smooth=False)

    # Heavy collar cowling protecting proud domed robot head pulled slightly forward
    for i in range(13):
        a = math.radians(-18.0 + i * 216.0 / 12.0)
        p = Vector((math.cos(a) * 0.36, 0.08 - math.sin(a) * 0.14, 2.28 + abs(math.cos(a)) * 0.16))
        mb.bevel_box(p, (0.14, 0.34, 0.22), rot_deg=(0.0, 0.0, math.degrees(a)), bevel=0.03, tile=T_SL, smooth=True)
    head_c = Vector((0.0, -0.22, 2.38))
    mb.sphere(head_c, 0.22, 0.23, 0.23, segs=14, rings=8, tile=T_W, smooth=True)
    mb.bevel_box(head_c + Vector((0.0, -0.15, -0.06)), (0.25, 0.15, 0.14), bevel=0.02, tile=T_SL, smooth=False)
    mb.bevel_box(head_c + Vector((0.0, -0.14, 0.09)), (0.16, 0.10, 0.06), bevel=0.01, tile=T_GLD, smooth=False)
    for side in (-1.0, 1.0):
        mb.bevel_box(head_c + Vector((side * 0.08, -0.225, 0.02)), (0.082, 0.04, 0.036),
                     rot_deg=(0.0, -side * 10.0, 0.0), bevel=0.004, tile=T_EYE, smooth=False)
        mb.radial_disc(head_c + Vector((side * 0.215, 0.0, 0.01)), Vector((side, 0.0, 0.0)), 0.068, 0.04, segs=12, tile=T_DK)

    # Back clockwork astrolabe gear + twin exhaust turbines
    mb.gear_wheel(Vector((0.0, 0.64, 1.98)), Vector((0.0, 1.0, 0.0)), 0.22, 0.44, 0.10, n_teeth=12, tile=T_GEAR)
    for side in (-1.0, 1.0):
        mb.limb(Vector((side * 0.40, 0.56, 2.08)), Vector((side * 0.44, 0.64, 2.42)), 0.12, 0.10, segs=10, tile=T_DK)
        mb.bevel_box(Vector((side * 0.44, 0.64, 2.42)), (0.22, 0.22, 0.06), bevel=0.01, tile=T_GLD)

    # Flatter hugging domed pauldrons + slate cap + brass rim + tighter tanky arms
    for side in (-1.0, 1.0):
        sh = Vector((side * 0.78, 0.0, 2.00))
        mb.sphere(sh, 0.24, 0.26, 0.26, segs=10, rings=6, tile=T_J)
        mb.gear_wheel(sh + Vector((side * 0.18, 0.0, 0.02)), Vector((side, 0.0, 0.0)), 0.11, 0.22, 0.06, n_teeth=10, tile=T_GEAR)
        # Compact wide hugging pauldron (less bulbous ball!)
        mb.sphere(sh + Vector((side * 0.08, 0.0, 0.14)), 0.36, 0.46, 0.34, segs=14, rings=8, tile=T_W, smooth=True)
        mb.sphere(sh + Vector((side * 0.18, 0.0, 0.13)), 0.29, 0.38, 0.27, segs=12, rings=6, tile=T_SL, smooth=True)
        mb.arch_ring(sh + Vector((side * 0.08, 0.0, 0.08)), 0.38, 0.048, 0.17, 10, 170, segs=14, tile=T_GLD, smooth=True)
        mb.bevel_box(sh + Vector((side * 0.24, 0.0, -0.05)), (0.28, 0.72, 0.095), rot_deg=(0.0, side * 16.0, 0.0), bevel=0.02, tile=T_GLD)

        # Compact hulking arms with curved bumper-anchor wrist guards
        elbow = Vector((side * 0.99, 0.02, 1.44))
        wrist = Vector((side * 1.10, -0.10, 0.90))
        mb.limb(sh + Vector((side * 0.08, 0.0, -0.08)), elbow, 0.20, 0.18, segs=12, bulge=1.08, tile=T_J)
        mb.sphere(elbow, 0.19, 0.21, 0.19, segs=10, rings=6, tile=T_DK)
        mb.limb(elbow, wrist, 0.25, 0.27, segs=12, sq=2.6, bulge=1.18, tile=T_W)
        mb.bevel_box(elbow.lerp(wrist, 0.34) + Vector((side * 0.15, 0.0, 0.04)), (0.14, 0.40, 0.30),
                     rot_deg=(0.0, side * 14.0, 0.0), bevel=0.03, tile=T_GLD)
        mb.bevel_box(wrist + Vector((side * 0.02, 0.0, 0.04)), (0.39, 0.41, 0.12), bevel=0.02, tile=T_SL)
        anchor_pts = [
            wrist + Vector((side * 0.21, -0.16, -0.02)),
            wrist + Vector((side * 0.33, -0.02, -0.22)),
            wrist + Vector((side * 0.25, 0.16, -0.34)),
            wrist + Vector((side * 0.11, 0.04, -0.30)),
        ]
        mb.curved_tube(anchor_pts, [0.075, 0.11, 0.09, 0.05], segs=6, sq=3.0, squash_x=0.65, tile=T_SL, smooth=False)
        _hand_clawed(mb, wrist, side, 1.36, wrist - elbow, T_W, T_GLD, T_J)

    # Stout heavy legs, brass-trimmed knees, broad flat boots w/ toe-cap ridges
    for side in (-1.0, 1.0):
        hip = Vector((side * 0.39, 0.0, 0.96))
        knee = Vector((side * 0.43, -0.04, 0.56))
        ankle = Vector((side * 0.44, 0.02, 0.18))
        mb.limb(hip, knee, 0.26, 0.24, segs=12, sq=2.6, bulge=1.10, tile=T_W)
        mb.bevel_box(hip.lerp(knee, 0.42) + Vector((side * 0.14, 0.0, 0.0)), (0.14, 0.34, 0.30), bevel=0.03, tile=T_SL)
        mb.sphere(knee + Vector((0.0, -0.10, 0.02)), 0.22, 0.19, 0.21, segs=12, rings=6, tile=T_W)
        mb.arch_ring(knee + Vector((0.0, -0.12, 0.0)), 0.21, 0.032, 0.05, 0, 180, segs=12, tile=T_GLD)
        mb.limb(knee, ankle, 0.25, 0.29, segs=12, sq=2.8, bulge=1.12, tile=T_W)
        mb.bevel_box(ankle + Vector((0.0, 0.0, 0.12)), (0.44, 0.44, 0.09), bevel=0.02, tile=T_GLD)
        mb.boot_sabaton(ankle, foot_len=0.58, foot_w=0.44, foot_h=0.22, tile=T_W, trim_tile=T_GLD, sole_tile=T_DK)
        mb.bevel_box(ankle + Vector((0.0, -0.26, -0.08)), (0.30, 0.16, 0.10), bevel=0.02, tile=T_SL)


def build_rift_void_dreadnought(mb: MeshBuilder) -> None:
    """Colossal cosmic space whale armored in pearl-ceramic & antique gold over dark indigo ribbed skin."""
    T_W, T_GLD, T_BEL, T_IND, T_PLT, T_EYE, T_DK, T_SL = 0, 1, 2, 3, 4, 5, 6, 7

    # High-res sculpted whale fuselage loft along Y (-Y bow snout -> +Y tail peduncle)
    body_stations = [
        (-2.22, 0.90, 0.20, 0.14),
        (-2.02, 0.94, 0.36, 0.26),
        (-1.74, 0.99, 0.54, 0.39),
        (-1.40, 1.05, 0.72, 0.55),
        (-1.02, 1.10, 0.84, 0.68),
        (-0.60, 1.13, 0.90, 0.76),
        (-0.14, 1.12, 0.88, 0.75),
        (0.32, 1.09, 0.79, 0.68),
        (0.76, 1.06, 0.65, 0.56),
        (1.18, 1.04, 0.48, 0.43),
        (1.56, 1.04, 0.34, 0.31),
        (1.88, 1.06, 0.24, 0.22),
        (2.14, 1.08, 0.16, 0.14),
    ]
    rings = [
        (Vector((0.0, y, z)), Vector((1, 0, 0)), Vector((0, 0, 1)), rx, rz)
        for y, z, rx, rz in body_stations
    ]

    def _whale_tile(pos: Vector) -> int:
        if pos.z > 1.08 - pos.y * 0.04:
            if abs(pos.x) > 0.34 and -1.3 < pos.y < 0.9:
                return T_PLT
            return T_W
        if pos.z < 0.84:
            return T_BEL
        return T_IND

    mb.loft(rings, segs=26, sq=2.25, tile=T_W, cap_start=True, cap_end=True, smooth=True, tile_fn=_whale_tile)

    # Overlapping segmented dorsal carapace armor + gold keel ridge wrapping gracefully along back
    dorsal_specs = [
        (-1.82, 0.54, 1.16, 14.0),
        (-1.42, 0.84, 1.36, 10.0),
        (-0.98, 1.10, 1.58, 6.0),
        (-0.50, 1.24, 1.72, 1.0),
        (-0.02, 1.18, 1.72, -3.0),
        (0.46, 0.98, 1.60, -7.0),
        (0.92, 0.72, 1.44, -9.0),
        (1.34, 0.48, 1.30, -8.0),
        (1.70, 0.32, 1.20, -4.0),
    ]
    for i, (yy, ww, zz, pitch) in enumerate(dorsal_specs):
        mb.bevel_box(Vector((0.0, yy, zz)), (ww, 0.44, 0.16 if i < 6 else 0.12),
                     rot_deg=(pitch, 0.0, 0.0), bevel=0.045, segs=2,
                     tile=T_W if i % 2 == 0 else T_PLT, smooth=True)
        mb.bevel_box(Vector((0.0, yy, zz + 0.09)), (ww * 0.30, 0.42, 0.085),
                     rot_deg=(pitch, 0.0, 0.0), bevel=0.02, tile=T_GLD, smooth=False)

    # Sculpted gothic bridge citadel spires on mid-back + dorsal tail fin crest
    mb.bevel_box(Vector((0.0, -0.34, 1.82)), (0.58, 0.72, 0.16), bevel=0.035, segs=2, tile=T_GLD, smooth=True)
    for yy, hh, ww in ((-0.54, 0.42, 0.13), (-0.22, 0.34, 0.11), (0.08, 0.28, 0.10)):
        mb.spire_cone(Vector((0.0, yy, 1.84)), Vector((0.0, yy, 1.84 + hh)), ww, 0.012, segs=8, tile=T_GLD, squash_y=1.15)
    # Rear dorsal fin sweeping back
    mb.blade_wing(Vector((0.0, 0.88, 1.48)), Vector((0.0, 1.38, 1.88)),
                  Vector((0.0, -0.4, 0.9)), chord_root=0.44, chord_tip=0.10, thick=0.10, tile=T_W, edge_tile=T_GLD)
    for side in (-1.0, 1.0):
        mb.spire_cone(Vector((side * 0.22, -0.46, 1.82)), Vector((side * 0.22, -0.46, 2.12)), 0.075, 0.010, segs=6, tile=T_W)
        mb.spire_cone(Vector((side * 0.20, -0.14, 1.80)), Vector((side * 0.20, -0.14, 2.02)), 0.060, 0.008, segs=6, tile=T_PLT)
        # Layered flank/brow armor plates & armored eye-socket hoods
        mb.bevel_box(Vector((side * 0.42, -1.62, 1.08)), (0.32, 0.86, 0.22),
                     rot_deg=(8.0, side * 22.0, -side * 24.0), bevel=0.045, segs=2, tile=T_GLD, smooth=True)
        mb.bevel_box(Vector((side * 0.68, -0.96, 1.24)), (0.34, 0.92, 0.28),
                     rot_deg=(4.0, side * 34.0, -side * 12.0), bevel=0.045, segs=2, tile=T_PLT, smooth=True)
        mb.bevel_box(Vector((side * 0.72, -0.16, 1.18)), (0.28, 0.76, 0.24),
                     rot_deg=(-2.0, side * 38.0, side * 6.0), bevel=0.04, segs=2, tile=T_W, smooth=True)
        # Eye socket cowl + glowing cyan whale eye
        mb.arch_ring(Vector((side * 0.69, -1.06, 1.02)), 0.11, 0.025, 0.04, 0, 180, segs=10, tile=T_GLD)
        mb.sphere(Vector((side * 0.70, -1.06, 1.00)), 0.085, 0.13, 0.065, segs=10, rings=6, tile=T_EYE)
        # Ribbed belly baleen gill-slits glowing cyan
        for gi in range(4):
            gy = -1.42 + gi * 0.23
            gz = 0.78 - gi * 0.035
            mb.bevel_box(Vector((side * 0.56 + side * gi * 0.03, gy, gz)), (0.065, 0.14, 0.045),
                         rot_deg=(28.0, 0.0, -side * 20.0), bevel=0.008, tile=T_EYE, smooth=False)
        # Lower flank golden keel trim rib
        f_pts = [
            Vector((side * 0.34, -1.80, 0.80)),
            Vector((side * 0.74, -0.82, 0.88)),
            Vector((side * 0.78, 0.20, 0.84)),
            Vector((side * 0.48, 1.12, 0.88)),
        ]
        mb.curved_tube(f_pts, [0.035, 0.055, 0.050, 0.030], segs=8, tile=T_GLD, smooth=True)

    # Glowing cyan visor/maw jaw line curving around front snout + armored chin prow
    maw_pts = [
        Vector((-0.62, -1.16, 0.94)),
        Vector((-0.46, -1.78, 0.92)),
        Vector((0.0, -2.20, 0.90)),
        Vector((0.46, -1.78, 0.92)),
        Vector((0.62, -1.16, 0.94)),
    ]
    mb.curved_tube(maw_pts, [0.038, 0.044, 0.050, 0.044, 0.038], segs=8, tile=T_EYE, smooth=False)
    mb.bevel_box(Vector((0.0, -2.02, 0.76)), (0.40, 0.48, 0.18), rot_deg=(-18.0, 0.0, 0.0), bevel=0.04, segs=2, tile=T_GLD, smooth=True)

    # Swept multi-segment pectoral armored wing-flippers (tips touch z=0.0 cleanly)
    for side in (-1.0, 1.0):
        sh = Vector((side * 0.74, -0.46, 0.88))
        mid = Vector((side * 1.28, 0.06, 0.44))
        tip = Vector((side * 1.82, 0.62, 0.06))
        mb.sphere(sh, 0.24, 0.24, 0.24, segs=14, rings=8, tile=T_DK)
        mb.arch_ring(sh + Vector((side * 0.09, 0.0, 0.0)), 0.21, 0.042, 0.055, 0, 360, segs=14, tile=T_GLD)
        mb.blade_wing(sh, mid, Vector((0.0, 0.0, 1.0)), chord_root=0.48, chord_tip=0.40, thick=0.19, tile=T_W, edge_tile=T_GLD)
        mb.blade_wing(mid, tip, Vector((0.0, 0.0, 1.0)), chord_root=0.40, chord_tip=0.22, thick=0.14, tile=T_PLT, edge_tile=T_GLD)
        # Thruster pod + cyan glow ring on flipper joint
        mb.bevel_box(mid + Vector((0.0, 0.06, -0.07)), (0.20, 0.38, 0.15), rot_deg=(12.0, -side * 22.0, -side * 34.0), bevel=0.025, segs=2, tile=T_DK)
        mb.sphere(mid + Vector((side * 0.04, 0.24, -0.08)), 0.065, 0.05, 0.055, segs=8, rings=6, tile=T_EYE)
        # Pelvic flippers rear-lower
        ps = Vector((side * 0.50, 0.56, 0.74))
        pt = Vector((side * 1.06, 1.08, 0.38))
        mb.sphere(ps, 0.13, 0.13, 0.13, segs=10, rings=6, tile=T_DK)
        mb.blade_wing(ps, pt, Vector((0.0, 0.0, 1.0)), chord_root=0.28, chord_tip=0.14, thick=0.11, tile=T_W, edge_tile=T_GLD)

    # Wide gracefully swept twin-nacelle armored tail flukes
    for side in (-1.0, 1.0):
        t0 = Vector((side * 0.08, 1.88, 1.06))
        t1 = Vector((side * 0.82, 2.22, 1.15))
        t2 = Vector((side * 1.38, 2.48, 1.24))
        mb.blade_wing(t0, t1, Vector((0.0, 0.0, 1.0)), chord_root=0.46, chord_tip=0.52, thick=0.15, tile=T_W, edge_tile=T_GLD)
        mb.blade_wing(t1, t2, Vector((0.0, 0.0, 1.0)), chord_root=0.52, chord_tip=0.30, thick=0.11, tile=T_PLT, edge_tile=T_GLD)
        mb.bevel_box(t2 + Vector((0.0, 0.04, 0.0)), (0.18, 0.52, 0.15), bevel=0.03, segs=2, tile=T_DK)
        mb.bevel_box(t2 + Vector((0.0, 0.30, 0.0)), (0.11, 0.05, 0.09), bevel=0.01, tile=T_EYE)


def build_eclipse_twin_seraph(mb: MeshBuilder) -> None:
    """Split-duality Eclipse Twin Seraph: viewer LEFT (-X) ivory-gold solar vs RIGHT (+X) obsidian-violet void."""
    def _p(side: float) -> Tuple[int, int, int, int]:
        return (0, 1, 2, 3) if side < 0 else (4, 5, 6, 7)

    def _side_tile(pt: Vector, t_sol: int, t_umb: int) -> int:
        return t_sol if pt.x < 0.0 else t_umb

    # Deeper athletic heroic torso with pronounced front-to-back chest/back depth
    torso_rings = [
        (Vector((0.0, 0.0, 1.00)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.25, 0.22),
        (Vector((0.0, 0.0, 1.24)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.24, 0.21),
        (Vector((0.0, -0.01, 1.50)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.36, 0.27),
        (Vector((0.0, -0.01, 1.72)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.39, 0.28),
        (Vector((0.0, 0.02, 1.88)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.23, 0.20),
    ]
    mb.loft(torso_rings, segs=20, sq=2.4, cap_start=True, cap_end=True, smooth=True,
            tile_fn=lambda p: _side_tile(p, 0, 4))

    # Central razor vertical seam bar dividing light/dark
    mb.bevel_box(Vector((0.0, -0.275, 1.48)), (0.024, 0.045, 0.72), bevel=0.005, tile=1, smooth=False)
    mb.bevel_box(Vector((0.0, 0.265, 1.48)), (0.024, 0.045, 0.72), bevel=0.005, tile=5, smooth=False)

    # Sculpted knight helmet + prominent brow visor + split crescent eclipse halo horns
    head_c = Vector((0.0, -0.02, 1.99))
    mb.sphere(head_c, 0.145, 0.175, 0.195, segs=18, rings=10, smooth=True,
              tile_fn=lambda p: _side_tile(p, 0, 4))
    mb.bevel_box(head_c + Vector((0.0, -0.155, -0.08)), (0.14, 0.09, 0.10), bevel=0.02, tile=0 if False else 1, smooth=False)
    for side in (-1.0, 1.0):
        tm, tt, te, tr = _p(side)
        mb.bevel_box(head_c + Vector((side * 0.055, -0.165, 0.015)), (0.060, 0.032, 0.024),
                     rot_deg=(0.0, -side * 12.0, 0.0), bevel=0.003, tile=te, smooth=False)
        mb.bevel_box(head_c + Vector((side * 0.06, -0.15, 0.055)), (0.10, 0.045, 0.035),
                     rot_deg=(0.0, -side * 14.0, 0.0), bevel=0.008, tile=tt, smooth=False)
        # Gorget half
        mb.bevel_box(Vector((side * 0.12, -0.03, 1.84)), (0.22, 0.34, 0.16),
                     rot_deg=(0.0, -side * 12.0, side * 14.0), bevel=0.03, segs=2, tile=tt, smooth=True)
        # Sharp scythe-like crescent eclipse halo horn!
        c_pts = [
            Vector((side * 0.12, 0.01, 2.02)),
            Vector((side * 0.30, 0.01, 2.07)),
            Vector((side * 0.40, 0.01, 2.24)),
            Vector((side * 0.31, 0.01, 2.42)),
            Vector((side * 0.13, 0.01, 2.50)),
            Vector((side * 0.045, 0.01, 2.44)),
        ]
        mb.curved_tube(c_pts, [0.058, 0.095, 0.102, 0.076, 0.044, 0.018], segs=10, sq=3.0, squash_x=0.45, tile=tt, smooth=False)

        # Chest relief plates + back shoulder blades + gold/violet filigree bands + sculpted abs
        mb.bevel_box(Vector((side * 0.19, -0.22, 1.62)), (0.26, 0.14, 0.25),
                     rot_deg=(8.0, side * 10.0, side * 14.0), bevel=0.035, segs=2, tile=tm, smooth=True)
        mb.bevel_box(Vector((side * 0.18, -0.26, 1.50)), (0.24, 0.06, 0.045),
                     rot_deg=(0.0, -side * 16.0, side * 10.0), bevel=0.009, tile=tt, smooth=False)
        mb.bevel_box(Vector((side * 0.17, 0.22, 1.64)), (0.24, 0.12, 0.30),
                     rot_deg=(-6.0, side * 8.0, -side * 12.0), bevel=0.03, segs=2, tile=tm, smooth=True)
        for ai, az in enumerate((1.38, 1.27, 1.15)):
            mb.bevel_box(Vector((side * 0.105, -0.21, az)), (0.17 - ai * 0.012, 0.07, 0.074),
                         rot_deg=(0.0, -side * 8.0, side * 6.0), bevel=0.016, segs=2, tile=tt if ai == 2 else tm, smooth=True)

        # Multi-tier overlapping ornate pauldrons + sharper taller upward blade-wing!
        sh = Vector((side * 0.43, 0.0, 1.69))
        mb.sphere(sh, 0.18, 0.22, 0.18, segs=12, rings=8, tile=tm, smooth=True)
        mb.arch_ring(sh + Vector((side * 0.04, 0.0, 0.03)), 0.195, 0.030, 0.12, 10, 170, segs=14, tile=tt)
        mb.arch_ring(sh + Vector((side * 0.09, 0.0, -0.05)), 0.205, 0.025, 0.10, 15, 165, segs=12, tile=tm)
        mb.blade_wing(
            Vector((side * 0.40, 0.12, 1.72)),
            Vector((side * 0.72, 0.20, 2.34)),
            Vector((side * 0.72, 0.0, 0.68)),
            chord_root=0.22, chord_tip=0.032, thick=0.068, tile=tm, edge_tile=tt,
        )

        # Arms in heroic A-pose with sculpted vambrace rims
        elbow = Vector((side * 0.63, 0.02, 1.32))
        wrist = Vector((side * 0.80, -0.08, 0.98))
        mb.limb(sh, elbow, 0.118, 0.102, segs=12, tile=tr)
        mb.limb(elbow, wrist, 0.112, 0.088, segs=12, sq=2.4, tile=tm)
        mb.bevel_box(elbow.lerp(wrist, 0.42), (0.18, 0.18, 0.062), rot_deg=(0.0, -side * 28.0, 0.0), bevel=0.012, tile=tt)
        _hand_clawed(mb, wrist, side, 0.90, wrist - elbow, tm, tt, tr)

        # Flared ornate hip tassets (front & side curves)
        mb.bevel_box(Vector((side * 0.30, -0.02, 0.98)), (0.12, 0.38, 0.38),
                     rot_deg=(0.0, side * 18.0, side * 6.0), bevel=0.025, segs=2, tile=tm, smooth=True)
        mb.bevel_box(Vector((side * 0.32, -0.02, 0.98)), (0.042, 0.40, 0.40),
                     rot_deg=(0.0, side * 18.0, side * 6.0), bevel=0.008, tile=tt, smooth=False)

        # Armored muscular legs, knees, greaves, boots
        hip = Vector((side * 0.18, 0.0, 0.98))
        knee = Vector((side * 0.21, -0.03, 0.56))
        ankle = Vector((side * 0.22, 0.01, 0.14))
        mb.limb(hip, knee, 0.145, 0.125, segs=12, sq=2.4, bulge=1.08, tile=tm)
        mb.sphere(knee + Vector((0.0, -0.08, 0.02)), 0.112, 0.092, 0.118, segs=12, rings=8, tile=tt)
        mb.limb(knee, ankle, 0.130, 0.108, segs=12, sq=2.5, bulge=1.08, tile=tm)
        mb.bevel_box(knee.lerp(ankle, 0.32) + Vector((0.0, -0.09, 0.0)), (0.15, 0.07, 0.11), bevel=0.014, segs=2, tile=tt)
        mb.boot_sabaton(ankle, foot_len=0.36, foot_w=0.22, foot_h=0.14, tile=tm, trim_tile=tt, sole_tile=tr)


def build_eclipse_umbral_warden(mb: MeshBuilder) -> None:
    """Colossal gothic cathedral knight in dark charcoal-iron & antique gold with riveted eclipse halo arch."""
    T_IR, T_GLD, T_CH, T_J, T_HRN, T_EYE, T_AMB, T_LT = 0, 1, 2, 3, 4, 5, 6, 7

    # Massive curved cathedral torso (deeper front-to-back!)
    torso_rings = [
        (Vector((0.0, 0.0, 1.18)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.38, 0.31),
        (Vector((0.0, 0.0, 1.48)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.45, 0.36),
        (Vector((0.0, -0.02, 1.84)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.56, 0.43),
        (Vector((0.0, -0.02, 2.16)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.58, 0.44),
        (Vector((0.0, 0.03, 2.34)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.34, 0.32),
    ]
    mb.loft(torso_rings, segs=18, sq=2.5, tile=T_IR, smooth=True)
    # Curved cathedral gothic tracery breastplate wrapping snugly (no flat box!)
    for side in (-1.0, 1.0):
        mb.bevel_box(Vector((side * 0.21, -0.37, 1.88)), (0.40, 0.14, 0.52),
                     rot_deg=(6.0, 0.0, side * 14.0), bevel=0.04, segs=2, tile=T_CH, smooth=False)
    for rx, ry in ((-0.34, -0.40), (-0.14, -0.45), (0.14, -0.45), (0.34, -0.40)):
        mb.bevel_box(Vector((rx, ry, 1.88)), (0.045, 0.055, 0.52), bevel=0.008, tile=T_GLD, smooth=False)
    # Back cathedral spine plating
    mb.bevel_box(Vector((0.0, 0.38, 1.84)), (0.58, 0.18, 0.68), bevel=0.04, segs=2, tile=T_CH, smooth=False)
    # High gothic ringed gorget
    mb.limb(Vector((0.0, 0.0, 2.18)), Vector((0.0, 0.0, 2.38)), 0.38, 0.36, segs=16, tile=T_IR, smooth=True)
    mb.arch_ring(Vector((0.0, -0.02, 2.34)), 0.36, 0.036, 0.06, 190, 350, segs=16, tile=T_GLD)
    # Layered waist belt + gold buckle + gothic front tabard
    mb.bevel_box(Vector((0.0, 0.0, 1.24)), (0.86, 0.68, 0.14), bevel=0.03, segs=2, tile=T_GLD, smooth=False)
    mb.bevel_box(Vector((0.0, -0.35, 1.24)), (0.28, 0.10, 0.24), bevel=0.02, tile=T_CH, smooth=False)
    mb.bevel_box(Vector((0.0, -0.31, 0.90)), (0.34, 0.08, 0.62), rot_deg=(-4.0, 0.0, 0.0), bevel=0.015, segs=2, tile=T_CH, smooth=False)
    mb.bevel_box(Vector((0.0, -0.33, 0.60)), (0.22, 0.07, 0.12), rot_deg=(0.0, 45.0, 0.0), bevel=0.01, tile=T_GLD, smooth=False)

    # Massive riveted semicircular eclipse halo arch behind pauldrons
    arch_c = Vector((0.0, 0.20, 2.18))
    mb.arch_ring(arch_c, 0.94, 0.075, 0.105, -4, 184, segs=24, tile=T_GLD, smooth=False)
    mb.arch_ring(arch_c, 0.85, 0.055, 0.085, 0, 180, segs=22, tile=T_IR, smooth=False)
    mb.arch_ring(arch_c, 0.77, 0.032, 0.07, 2, 178, segs=22, tile=T_GLD, smooth=False)
    for ang_d in (18, 54, 90, 126, 162):
        a = math.radians(ang_d)
        p0 = arch_c + Vector((math.cos(a) * 0.96, 0.0, math.sin(a) * 0.96))
        p1 = arch_c + Vector((math.cos(a) * 1.22, 0.0, math.sin(a) * 1.22))
        mb.spire_cone(p0, p1, 0.058, 0.008, segs=4, tile=T_GLD)
    for side in (-1.0, 1.0):
        mb.limb(Vector((side * 0.56, 0.14, 2.12)), Vector((side * 0.82, 0.20, 2.40)), 0.06, 0.055, segs=6, tile=T_LT, smooth=False)
        mb.bevel_box(Vector((side * 0.92, 0.20, 2.16)), (0.14, 0.20, 0.32), bevel=0.02, tile=T_GLD)
        # Circular shoulder medallion boss (echoing 2D portrait!)
        mb.radial_disc(Vector((side * 0.44, -0.36, 2.02)), Vector((0.0, -1.0, 0.0)), 0.09, 0.05, segs=12, tile=T_GLD, side_tile=T_IR)

    # Crowned horned greathelm + ferocious wider bull horns + angry crimson eye slits
    head_c = Vector((0.0, -0.02, 2.48))
    mb.limb(head_c - Vector((0, 0, 0.18)), head_c + Vector((0, 0, 0.18)), 0.20, 0.18, segs=14, sq=2.4, tile=T_IR)
    mb.bevel_box(head_c + Vector((0.0, -0.175, -0.02)), (0.045, 0.06, 0.28), bevel=0.008, tile=T_GLD, smooth=False)
    mb.bevel_box(head_c + Vector((0.0, -0.165, 0.085)), (0.29, 0.07, 0.045), bevel=0.008, tile=T_GLD, smooth=False)
    for side in (-1.0, 1.0):
        mb.bevel_box(head_c + Vector((side * 0.07, -0.19, 0.022)), (0.072, 0.030, 0.026),
                     rot_deg=(0.0, -side * 16.0, 0.0), bevel=0.003, tile=T_EYE, smooth=False)
        h_pts = [
            head_c + Vector((side * 0.16, 0.0, 0.10)),
            head_c + Vector((side * 0.38, 0.02, 0.17)),
            head_c + Vector((side * 0.44, 0.04, 0.40)),
            head_c + Vector((side * 0.32, 0.05, 0.58)),
        ]
        mb.curved_tube(h_pts, [0.072, 0.056, 0.038, 0.012], segs=10, tile=T_HRN, smooth=True)
    for ang_d, hh in ((-64, 0.20), (-32, 0.28), (0, 0.36), (32, 0.28), (64, 0.20)):
        a = math.radians(ang_d)
        b = head_c + Vector((math.sin(a) * 0.175, -math.cos(a) * 0.165, 0.16))
        mb.spire_cone(b, b + Vector((math.sin(a) * 0.03, -math.cos(a) * 0.02, hh)), 0.048, 0.008, segs=4, tile=T_GLD)

    # Heavy multi-tier pauldrons + stout gauntleted arms
    for side in (-1.0, 1.0):
        sh = Vector((side * 0.68, 0.0, 2.02))
        mb.sphere(sh + Vector((side * 0.06, 0.0, 0.10)), 0.30, 0.35, 0.28, segs=14, rings=8, tile=T_IR, smooth=True)
        mb.arch_ring(sh + Vector((side * 0.06, 0.0, 0.06)), 0.32, 0.045, 0.18, 12, 168, segs=14, tile=T_GLD)
        mb.bevel_box(sh + Vector((side * 0.16, 0.0, -0.06)), (0.34, 0.54, 0.10), rot_deg=(0.0, side * 18.0, 0.0), bevel=0.02, tile=T_GLD)
        mb.spire_cone(sh + Vector((side * 0.22, 0.0, 0.26)), sh + Vector((side * 0.38, 0.0, 0.46)), 0.058, 0.01, segs=4, tile=T_GLD)

        elbow = Vector((side * 0.96, 0.02, 1.54))
        wrist = Vector((side * 1.16, -0.08, 1.10))
        mb.limb(sh, elbow, 0.185, 0.165, segs=12, tile=T_J)
        mb.limb(elbow, wrist, 0.185, 0.155, segs=12, sq=2.6, tile=T_IR)
        mb.bevel_box(elbow.lerp(wrist, 0.25), (0.32, 0.32, 0.08), rot_deg=(0.0, -side * 28.0, 0.0), bevel=0.015, tile=T_GLD)
        mb.bevel_box(wrist + Vector((0.0, 0.0, 0.04)), (0.28, 0.28, 0.07), rot_deg=(0.0, -side * 28.0, 0.0), bevel=0.015, tile=T_GLD)
        _hand_clawed(mb, wrist, side, 1.12, wrist - elbow, T_IR, T_GLD, T_J)

        # Snugged cathedral hip tassets
        mb.bevel_box(Vector((side * 0.45, -0.02, 1.00)), (0.14, 0.50, 0.50),
                     rot_deg=(0.0, side * 18.0, side * 8.0), bevel=0.025, segs=2, tile=T_CH, smooth=False)
        mb.bevel_box(Vector((side * 0.48, -0.02, 1.00)), (0.045, 0.52, 0.52),
                     rot_deg=(0.0, side * 18.0, side * 8.0), bevel=0.01, tile=T_GLD, smooth=False)

        hip = Vector((side * 0.30, 0.0, 1.12))
        knee = Vector((side * 0.36, -0.04, 0.68))
        ankle = Vector((side * 0.38, 0.02, 0.20))
        mb.limb(hip, knee, 0.23, 0.21, segs=14, sq=2.4, tile=T_IR)
        mb.sphere(knee + Vector((0.0, -0.14, 0.0)), 0.17, 0.14, 0.17, segs=12, rings=6, tile=T_IR)
        mb.arch_ring(knee + Vector((0.0, -0.16, 0.0)), 0.17, 0.028, 0.04, 0, 360, segs=14, tile=T_GLD)
        mb.limb(knee, ankle, 0.21, 0.24, segs=14, sq=2.6, bulge=1.08, tile=T_IR)
        mb.bevel_box(ankle + Vector((0.0, 0.0, 0.14)), (0.40, 0.42, 0.08), bevel=0.015, tile=T_GLD)
        mb.boot_sabaton(ankle, foot_len=0.52, foot_w=0.38, foot_h=0.22, tile=T_IR, trim_tile=T_GLD, sole_tile=T_J)


def build_anu_omega_sentinel(mb: MeshBuilder) -> None:
    """Sleek cool-ivory ceramic & gold Sumerian-sci-fi sentinel with vivid cyan geometric glyphs."""
    T_W, T_GLD, T_RUNE, T_J, T_EYE, T_SLV, T_EMBG, T_DK = 0, 1, 2, 3, 4, 5, 6, 7

    # Sculpted curved athletic torso (no boxy abs!)
    torso_rings = [
        (Vector((0.0, 0.0, 1.00)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.26, 0.23),
        (Vector((0.0, 0.0, 1.24)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.24, 0.22),
        (Vector((0.0, -0.01, 1.54)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.38, 0.28),
        (Vector((0.0, -0.01, 1.78)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.42, 0.30),
        (Vector((0.0, 0.03, 1.94)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.24, 0.21),
    ]
    mb.loft(torso_rings, segs=20, sq=2.4, tile=T_RUNE, smooth=True)
    # Sculpted curved chest plate + glowing cyan-gold diamond emblem + gold chevron collar
    mb.gem_octa(Vector((0.0, -0.29, 1.63)), 0.072, 0.045, 0.115, tile=T_EYE)
    mb.bevel_box(Vector((0.0, -0.265, 1.61)), (0.14, 0.06, 0.28), bevel=0.02, segs=2, tile=T_GLD, smooth=True)
    mb.arch_ring(Vector((0.0, 0.0, 1.90)), 0.26, 0.034, 0.065, 180, 360, segs=16, tile=T_GLD)
    mb.bevel_box(Vector((0.0, -0.23, 1.04)), (0.50, 0.13, 0.095), bevel=0.025, segs=2, tile=T_GLD, smooth=True)
    # Curved pectoral wedges & back spine housing
    for side in (-1.0, 1.0):
        mb.bevel_box(Vector((side * 0.22, -0.24, 1.72)), (0.28, 0.11, 0.20),
                     rot_deg=(8.0, -side * 12.0, side * 14.0), bevel=0.03, segs=2, tile=T_W, smooth=True)
        mb.bevel_box(Vector((side * 0.18, 0.24, 1.68)), (0.26, 0.12, 0.34),
                     rot_deg=(-6.0, side * 8.0, -side * 12.0), bevel=0.03, segs=2, tile=T_W, smooth=True)

    # Smooth featureless white domed visor helmet w/ gold diamond brow crest & side ears
    head_c = Vector((0.0, -0.02, 2.08))
    mb.sphere(head_c, 0.145, 0.175, 0.20, segs=18, rings=10, tile=T_W, smooth=True)
    mb.gem_octa(head_c + Vector((0.0, -0.15, 0.08)), 0.045, 0.03, 0.072, tile=T_GLD)
    mb.gem_octa(head_c + Vector((0.0, -0.17, 0.08)), 0.024, 0.022, 0.042, tile=T_EYE)
    for side in (-1.0, 1.0):
        mb.bevel_box(head_c + Vector((side * 0.06, -0.155, 0.02)), (0.058, 0.025, 0.018),
                     rot_deg=(0.0, -side * 12.0, 0.0), bevel=0.002, tile=T_EYE, smooth=False)
        mb.radial_disc(head_c + Vector((side * 0.142, 0.0, 0.0)), Vector((side, 0.0, 0.0)), 0.045, 0.03, segs=12, tile=T_GLD)

    # Clean Sumerian sacred geometric diamond arch + dual wing-crest behind head (anchored to back hub!)
    mb.bevel_box(Vector((0.0, 0.29, 1.82)), (0.24, 0.12, 0.36), bevel=0.03, tile=T_GLD)
    mb.arch_ring(Vector((0.0, 0.32, 1.98)), 0.44, 0.026, 0.042, -15, 195, segs=22, tile=T_GLD, smooth=True)
    for side in (-1.0, 1.0):
        mb.blade_wing(Vector((side * 0.12, 0.31, 1.98)), Vector((side * 0.56, 0.35, 2.34)),
                      Vector((0.0, 0.0, 1.0)), chord_root=0.16, chord_tip=0.028, thick=0.048, tile=T_W, edge_tile=T_GLD)
        mb.blade_wing(Vector((side * 0.16, 0.31, 1.86)), Vector((side * 0.48, 0.35, 2.08)),
                      Vector((0.0, 0.0, 1.0)), chord_root=0.12, chord_tip=0.024, thick=0.040, tile=T_RUNE, edge_tile=T_GLD)

    # High-arched Sumerian pauldrons with cyan glyph strips + athletic limbs
    for side in (-1.0, 1.0):
        sh = Vector((side * 0.46, 0.0, 1.72))
        mb.sphere(sh + Vector((side * 0.06, 0.0, 0.10)), 0.24, 0.29, 0.28, segs=14, rings=8, tile=T_RUNE, smooth=True)
        mb.arch_ring(sh + Vector((side * 0.04, 0.0, 0.06)), 0.26, 0.036, 0.15, 10, 170, segs=14, tile=T_GLD)
        mb.bevel_box(sh + Vector((side * 0.14, 0.0, -0.06)), (0.28, 0.46, 0.075), rot_deg=(0.0, side * 16.0, 0.0), bevel=0.015, tile=T_GLD)

        elbow = Vector((side * 0.67, 0.02, 1.36))
        wrist = Vector((side * 0.84, -0.06, 1.00))
        mb.limb(sh, elbow, 0.125, 0.108, segs=12, tile=T_J)
        mb.limb(elbow, wrist, 0.122, 0.098, segs=12, sq=2.4, tile=T_RUNE)
        mb.bevel_box(wrist + Vector((0.0, 0.0, 0.03)), (0.19, 0.19, 0.058), rot_deg=(0.0, -side * 28.0, 0.0), bevel=0.012, tile=T_GLD)
        _hand_clawed(mb, wrist, side, 0.90, wrist - elbow, T_W, T_GLD, T_J)

        hip = Vector((side * 0.19, 0.0, 0.98))
        knee = Vector((side * 0.23, -0.03, 0.56))
        ankle = Vector((side * 0.24, 0.01, 0.15))
        mb.limb(hip, knee, 0.165, 0.145, segs=14, sq=2.4, bulge=1.08, tile=T_RUNE)
        mb.sphere(knee + Vector((0.0, -0.10, 0.01)), 0.125, 0.10, 0.13, segs=12, rings=8, tile=T_W)
        mb.arch_ring(knee + Vector((0.0, -0.105, 0.0)), 0.128, 0.024, 0.042, 0, 180, segs=12, tile=T_GLD)
        mb.limb(knee, ankle, 0.145, 0.128, segs=14, sq=2.5, bulge=1.08, tile=T_RUNE)
        mb.bevel_box(ankle + Vector((0.0, 0.0, 0.08)), (0.26, 0.27, 0.058), bevel=0.012, tile=T_GLD)
        mb.boot_sabaton(ankle, foot_len=0.39, foot_w=0.24, foot_h=0.16, tile=T_W, trim_tile=T_GLD, sole_tile=T_DK)


def build_anu_twilight_herald(mb: MeshBuilder) -> None:
    """Crimson-and-black spiked archon-templar with 8 mechanical bladed wings on twin dorsal pylons."""
    T_BLK, T_CRM, T_GLD, T_WNG, T_J, T_EYE, T_STL, T_WDK = 0, 1, 2, 3, 4, 5, 6, 7

    # Sleek V-tapered layered armored torso (deeper front-back, no Lego abs!)
    torso_rings = [
        (Vector((0.0, 0.0, 1.08)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.25, 0.22),
        (Vector((0.0, 0.0, 1.34)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.25, 0.22),
        (Vector((0.0, -0.01, 1.66)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.38, 0.29),
        (Vector((0.0, -0.01, 1.92)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.41, 0.31),
        (Vector((0.0, 0.02, 2.08)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.25, 0.22),
    ]
    mb.loft(torso_rings, segs=18, sq=2.5, tile=T_BLK, smooth=True)
    # Angled crimson chevron breastplates & tapered ab lames
    for side in (-1.0, 1.0):
        mb.bevel_box(Vector((side * 0.20, -0.24, 1.76)), (0.26, 0.13, 0.24),
                     rot_deg=(10.0, side * 12.0, side * 14.0), bevel=0.03, segs=2, tile=T_CRM, smooth=True)
        mb.bevel_box(Vector((side * 0.19, -0.27, 1.64)), (0.24, 0.055, 0.038),
                     rot_deg=(0.0, -side * 16.0, side * 10.0), bevel=0.008, tile=T_GLD)
        mb.bevel_box(Vector((side * 0.11, -0.225, 1.46)), (0.17, 0.075, 0.10),
                     rot_deg=(0.0, -side * 18.0, side * 8.0), bevel=0.016, segs=2, tile=T_CRM, smooth=True)
        mb.bevel_box(Vector((side * 0.10, -0.22, 1.32)), (0.15, 0.07, 0.095),
                     rot_deg=(0.0, -side * 18.0, side * 8.0), bevel=0.015, segs=2, tile=T_CRM, smooth=True)
    mb.gem_octa(Vector((0.0, -0.28, 1.72)), 0.05, 0.035, 0.078, tile=T_EYE)
    mb.bevel_box(Vector((0.0, -0.24, 1.12)), (0.50, 0.15, 0.095), bevel=0.02, tile=T_GLD)
    mb.limb(Vector((0.0, 0.0, 1.96)), Vector((0.0, 0.0, 2.16)), 0.28, 0.27, segs=14, tile=T_BLK)
    mb.arch_ring(Vector((0.0, 0.0, 2.14)), 0.27, 0.028, 0.055, 190, 350, segs=14, tile=T_GLD)

    # Tall spiked dark-iron crown helmet + glowing crimson eyes & brow gem
    head_c = Vector((0.0, -0.02, 2.26))
    mb.limb(head_c - Vector((0, 0, 0.14)), head_c + Vector((0, 0, 0.16)), 0.148, 0.138, segs=14, sq=2.4, tile=T_STL)
    mb.bevel_box(head_c + Vector((0.0, -0.145, -0.02)), (0.038, 0.055, 0.22), bevel=0.006, tile=T_GLD)
    mb.gem_octa(head_c + Vector((0.0, -0.15, 0.095)), 0.026, 0.022, 0.038, tile=T_EYE)
    for side in (-1.0, 1.0):
        mb.bevel_box(head_c + Vector((side * 0.055, -0.15, 0.015)), (0.050, 0.026, 0.022),
                     rot_deg=(0.0, -side * 14.0, 0.0), bevel=0.003, tile=T_EYE, smooth=False)
    for ang_d, hh in ((-72, 0.19), (-48, 0.25), (-24, 0.31), (0, 0.39), (24, 0.31), (48, 0.25), (72, 0.19)):
        a = math.radians(ang_d)
        b = head_c + Vector((math.sin(a) * 0.135, -math.cos(a) * 0.125, 0.14))
        mb.spire_cone(b, b + Vector((math.sin(a) * 0.045, -math.cos(a) * 0.02, hh)), 0.036, 0.006, segs=4, tile=T_STL)

    # Twin dorsal mechanical wing-pylons + riveted pivot rings + 8 SWEEPING BLADED WINGS
    for side in (-1.0, 1.0):
        mb.bevel_box(Vector((side * 0.34, 0.30, 1.76)), (0.20, 0.26, 0.78), bevel=0.035, segs=2, tile=T_BLK, smooth=False)
        wing_specs = [
            (2.02, 1.78, 0.68, 2.76, 0.28, 0.038, 0.082, T_WNG),  # Upper dramatic sweep
            (1.82, 1.82, 0.64, 2.12, 0.25, 0.034, 0.074, T_WNG),  # Mid flare
            (1.62, 1.44, 0.56, 1.46, 0.22, 0.032, 0.068, T_WNG),  # Lower flare
            (1.48, 0.90, 0.48, 0.54, 0.22, 0.032, 0.066, T_WDK),  # Downward tail-blade pair
        ]
        for rz, tx, ty, tz, cr, ct, tk, wt in wing_specs:
            rt = Vector((side * 0.40, 0.34, rz))
            tp = Vector((side * tx, ty, tz))
            mb.radial_disc(rt, Vector((0.0, 1.0, 0.0)), 0.10, 0.08, segs=12, tile=T_GLD, side_tile=T_BLK)
            mb.blade_wing(rt, tp, Vector((0.0, 0.0, 1.0)), chord_root=cr, chord_tip=ct, thick=tk, tile=wt, edge_tile=T_GLD)

        # Larger jagged multi-tiered pauldrons + upward spikes
        sh = Vector((side * 0.46, 0.0, 1.84))
        mb.sphere(sh + Vector((side * 0.05, 0.0, 0.07)), 0.22, 0.26, 0.21, segs=12, rings=8, tile=T_CRM, smooth=True)
        mb.arch_ring(sh + Vector((side * 0.04, 0.0, 0.05)), 0.23, 0.032, 0.14, 10, 170, segs=12, tile=T_GLD)
        mb.spire_cone(sh + Vector((side * 0.06, 0.0, 0.20)), sh + Vector((side * 0.18, 0.0, 0.44)), 0.055, 0.008, segs=4, tile=T_GLD)

        elbow = Vector((side * 0.68, 0.02, 1.44))
        wrist = Vector((side * 0.87, -0.08, 1.06))
        mb.limb(sh, elbow, 0.125, 0.105, segs=12, tile=T_J)
        mb.limb(elbow, wrist, 0.118, 0.092, segs=12, sq=2.4, tile=T_CRM)
        mb.bevel_box(wrist + Vector((0.0, 0.0, 0.03)), (0.17, 0.17, 0.05), rot_deg=(0.0, -side * 28.0, 0.0), bevel=0.01, tile=T_GLD)
        _hand_clawed(mb, wrist, side, 0.90, wrist - elbow, T_BLK, T_GLD, T_J)

        mb.bevel_box(Vector((side * 0.31, -0.02, 1.00)), (0.10, 0.36, 0.42),
                     rot_deg=(0.0, side * 18.0, side * 6.0), bevel=0.02, segs=2, tile=T_CRM, smooth=False)
        mb.bevel_box(Vector((side * 0.33, -0.02, 1.00)), (0.032, 0.38, 0.44),
                     rot_deg=(0.0, side * 18.0, side * 6.0), bevel=0.006, tile=T_GLD, smooth=False)

        hip = Vector((side * 0.18, 0.0, 1.06))
        knee = Vector((side * 0.22, -0.03, 0.60))
        ankle = Vector((side * 0.23, 0.01, 0.16))
        mb.limb(hip, knee, 0.15, 0.13, segs=12, sq=2.4, bulge=1.08, tile=T_BLK)
        mb.sphere(knee + Vector((0.0, -0.095, 0.0)), 0.115, 0.095, 0.125, segs=12, rings=6, tile=T_CRM)
        mb.arch_ring(knee + Vector((0.0, -0.095, 0.0)), 0.12, 0.022, 0.038, 0, 180, segs=12, tile=T_GLD)
        mb.limb(knee, ankle, 0.135, 0.118, segs=12, sq=2.5, bulge=1.08, tile=T_BLK)
        mb.bevel_box(knee.lerp(ankle, 0.55) + Vector((0.0, -0.10, 0.0)), (0.12, 0.05, 0.22), bevel=0.01, tile=T_CRM)
        mb.boot_sabaton(ankle, foot_len=0.39, foot_w=0.23, foot_h=0.16, tile=T_BLK, trim_tile=T_GLD, sole_tile=T_J)


def build_malakor_sovereign_eclipse(mb: MeshBuilder) -> None:
    """Supreme Final Boss: 7-spire gold crown, cyan Y/T-visor, 6 vivid infinity chest gems, flowing lofted royal war-skirt."""
    T_OBS, T_IND, T_GLD, T_CH, T_J, T_VIS, T_SKT, T_STL = 0, 1, 2, 3, 4, 5, 6, 7

    # Commanding royal torso (deeper V-taper + back mantle core)
    torso_rings = [
        (Vector((0.0, 0.0, 1.32)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.30, 0.26),
        (Vector((0.0, 0.0, 1.62)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.34, 0.29),
        (Vector((0.0, -0.01, 1.98)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.48, 0.35),
        (Vector((0.0, -0.01, 2.26)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.50, 0.36),
        (Vector((0.0, 0.02, 2.44)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.29, 0.26),
    ]
    mb.loft(torso_rings, segs=20, sq=2.5, tile=T_CH, smooth=True)
    # High sculpted royal gorget
    mb.limb(Vector((0.0, 0.0, 2.30)), Vector((0.0, 0.0, 2.52)), 0.31, 0.30, segs=16, tile=T_IND)
    mb.arch_ring(Vector((0.0, 0.0, 2.49)), 0.32, 0.034, 0.065, 180, 360, segs=16, tile=T_GLD)
    # Ornate diamond waist belt
    mb.bevel_box(Vector((0.0, 0.0, 1.38)), (0.68, 0.56, 0.14), bevel=0.03, segs=2, tile=T_GLD, smooth=False)
    mb.bevel_box(Vector((0.0, -0.29, 1.38)), (0.24, 0.10, 0.24), rot_deg=(0.0, 45.0, 0.0), bevel=0.02, tile=T_GLD, smooth=False)

    # 6 BIGGER VIVID GLOWING COSMIC INFINITY GEMS arched across upper chest!
    gem_specs = [
        (-0.30, -0.325, 2.11, 8),   # Red
        (-0.19, -0.355, 2.05, 9),   # Orange
        (-0.095, -0.372, 1.98, 10), # Yellow
        (0.00, -0.382, 1.91, 11),   # Green (center lower apex)
        (0.115, -0.370, 2.00, 12),  # Blue
        (0.25, -0.335, 2.08, 13),   # Violet
    ]
    for gx, gy, gz, gtile in gem_specs:
        mb.gem_octa(Vector((gx, gy + 0.018, gz)), 0.056, 0.038, 0.078, tile=T_GLD)
        mb.gem_octa(Vector((gx, gy - 0.010, gz)), 0.042, 0.036, 0.062, tile=gtile)

    # Royal T-visor indigo helm + bold glowing cyan Y-visor + TALL 7-SPIRE GOLDEN CROWN
    head_c = Vector((0.0, -0.02, 2.66))
    mb.limb(head_c - Vector((0, 0, 0.18)), head_c + Vector((0, 0, 0.18)), 0.178, 0.168, segs=16, sq=2.4, tile=T_IND)
    mb.bevel_box(head_c + Vector((0.0, -0.175, -0.02)), (0.042, 0.055, 0.25), bevel=0.006, tile=T_OBS)
    mb.bevel_box(head_c + Vector((0.0, -0.192, 0.012)), (0.034, 0.026, 0.105), bevel=0.003, tile=T_VIS)
    for side in (-1.0, 1.0):
        mb.bevel_box(head_c + Vector((side * 0.065, -0.188, 0.058)), (0.115, 0.026, 0.030),
                     rot_deg=(0.0, -side * 16.0, 0.0), bevel=0.003, tile=T_VIS)
    mb.arch_ring(head_c + Vector((0.0, 0.0, 0.15)), 0.178, 0.034, 0.065, 0, 360, segs=18, tile=T_GLD, smooth=False)
    for ang_d, hh in ((-78, 0.34), (-48, 0.44), (-22, 0.50), (0, 0.62), (22, 0.50), (48, 0.44), (78, 0.34)):
        a = math.radians(ang_d)
        b = head_c + Vector((math.sin(a) * 0.178, -math.cos(a) * 0.168, 0.16))
        mb.spire_cone(b, b + Vector((math.sin(a) * 0.04, -math.cos(a) * 0.02, hh)), 0.046, 0.007, segs=4, tile=T_GLD)

    # Rear solid armored mantle collar + twin gothic spire fins anchored cleanly to back
    mb.bevel_box(Vector((0.0, 0.30, 2.02)), (0.82, 0.20, 0.64), bevel=0.045, segs=2, tile=T_OBS, smooth=True)
    for side in (-1.0, 1.0):
        mb.spire_cone(Vector((side * 0.40, 0.31, 2.22)), Vector((side * 0.48, 0.33, 2.92)), 0.082, 0.010, segs=4, tile=T_OBS)
        mb.spire_cone(Vector((side * 0.56, 0.31, 2.16)), Vector((side * 0.62, 0.33, 2.70)), 0.060, 0.008, segs=4, tile=T_GLD)

    # Broad stacked spiked royal shoulder pauldrons & sweeping armored sleeves
    for side in (-1.0, 1.0):
        sh = Vector((side * 0.59, 0.0, 2.16))
        mb.sphere(sh + Vector((side * 0.07, 0.0, 0.08)), 0.28, 0.32, 0.26, segs=14, rings=8, tile=T_IND, smooth=True)
        mb.arch_ring(sh + Vector((side * 0.05, 0.0, 0.05)), 0.30, 0.038, 0.17, 10, 170, segs=14, tile=T_GLD)
        mb.arch_ring(sh + Vector((side * 0.12, 0.0, -0.06)), 0.28, 0.030, 0.14, 14, 166, segs=12, tile=T_OBS)
        mb.spire_cone(sh + Vector((side * 0.08, 0.0, 0.24)), sh + Vector((side * 0.20, 0.0, 0.58)), 0.074, 0.008, segs=4, tile=T_GLD)
        mb.spire_cone(sh + Vector((side * 0.26, 0.0, 0.12)), sh + Vector((side * 0.46, 0.0, 0.34)), 0.064, 0.008, segs=4, tile=T_GLD)

        elbow = Vector((side * 0.83, 0.02, 1.72))
        wrist = Vector((side * 1.06, -0.08, 1.24))
        mb.limb(sh, elbow, 0.15, 0.13, segs=12, tile=T_J)
        mb.limb(elbow, wrist, 0.16, 0.122, segs=12, sq=2.5, tile=T_IND)
        mb.bevel_box(elbow.lerp(wrist, 0.36) + Vector((side * 0.08, 0.0, 0.06)), (0.15, 0.27, 0.32),
                     rot_deg=(0.0, -side * 24.0, 0.0), bevel=0.025, segs=2, tile=T_GLD)
        _hand_clawed(mb, wrist, side, 1.04, wrist - elbow, T_STL, T_GLD, T_J)

    # Smoothly lofted flowing royal war-skirt draping continuously from belt down toward ankles!
    # Rear/side majestic flowing flared mantle coat-shell (leaves front split open to show legs!)
    skirt_rings = [
        (Vector((0.0, 0.02, 1.36)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.34, 0.26),
        (Vector((0.0, 0.06, 1.06)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.46, 0.34),
        (Vector((0.0, 0.10, 0.68)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.58, 0.42),
        (Vector((0.0, 0.14, 0.28)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.66, 0.46),
    ]
    # Build rear+side arc manually (angles from -28° to +208° leaving clean front gap!)
    skirt_v = []
    segs_sk = 18
    for ctr, au, av, ru, rv in skirt_rings:
        ring = []
        for si in range(segs_sk + 1):
            a = math.radians(-26.0 + 232.0 * si / segs_sk)
            pos = ctr + au * (math.cos(a) * ru) + av * (math.sin(a) * rv)
            ring.append(mb.bm.verts.new(pos))
        skirt_v.append(ring)
    # Thickened solid shell offset inward so double-sided in Unity
    inner_v = []
    for ri, (ctr, au, av, ru, rv) in enumerate(skirt_rings):
        ring = []
        for si in range(segs_sk + 1):
            a = math.radians(-26.0 + 232.0 * si / segs_sk)
            pos = ctr + au * (math.cos(a) * (ru - 0.055)) + av * (math.sin(a) * (rv - 0.055))
            ring.append(mb.bm.verts.new(pos))
        inner_v.append(ring)
    for ri in range(len(skirt_v) - 1):
        for si in range(segs_sk):
            u0, u1 = si / segs_sk, (si + 1) / segs_sk
            v0, v1 = ri / (len(skirt_v) - 1), (ri + 1) / (len(skirt_v) - 1)
            t_use = T_GLD if (si in (0, segs_sk - 1) or ri == len(skirt_v) - 2) else (T_SKT if si % 2 == 0 else T_OBS)
            mb._add_face_safe([skirt_v[ri][si], skirt_v[ri][si + 1], skirt_v[ri + 1][si + 1], skirt_v[ri + 1][si]],
                              [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], t_use, True)
            mb._add_face_safe([inner_v[ri][si + 1], inner_v[ri][si], inner_v[ri + 1][si], inner_v[ri + 1][si + 1]],
                              [(u1, v0), (u0, v0), (u0, v1), (u1, v1)], T_OBS, True)
    # Stitch vertical front slit edges + bottom hem cleanly
    for ri in range(len(skirt_v) - 1):
        mb._add_face_safe([skirt_v[ri][0], inner_v[ri][0], inner_v[ri + 1][0], skirt_v[ri + 1][0]],
                          [(0, 0), (1, 0), (1, 1), (0, 1)], T_GLD, False)
        mb._add_face_safe([inner_v[ri][-1], skirt_v[ri][-1], skirt_v[ri + 1][-1], inner_v[ri + 1][-1]],
                          [(0, 0), (1, 0), (1, 1), (0, 1)], T_GLD, False)
    for si in range(segs_sk):
        mb._add_face_safe([skirt_v[-1][si], skirt_v[-1][si + 1], inner_v[-1][si + 1], inner_v[-1][si]],
                          [(0, 0), (1, 0), (1, 1), (0, 1)], T_GLD, False)
        mb._add_face_safe([inner_v[0][si], inner_v[0][si + 1], skirt_v[0][si + 1], skirt_v[0][si]],
                          [(0, 0), (1, 0), (1, 1), (0, 1)], T_GLD, False)

    # Slender front royal tabard hanging gracefully between legs
    tab_rings = [
        (Vector((0.0, -0.26, 1.32)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.14, 0.036),
        (Vector((0.0, -0.29, 0.90)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.15, 0.032),
        (Vector((0.0, -0.32, 0.44)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.12, 0.028),
        (Vector((0.0, -0.34, 0.28)), Vector((1, 0, 0)), Vector((0, 1, 0)), 0.02, 0.020),
    ]
    mb.loft(tab_rings, segs=8, sq=3.2, tile=T_SKT, cap_start=True, cap_end=True, smooth=False)
    mb.bevel_box(Vector((0.0, -0.30, 0.90)), (0.045, 0.075, 0.84), rot_deg=(-4.0, 0.0, 0.0), bevel=0.008, tile=T_GLD)

    # Sturdy regal armored legs, gold kneecaps, flared greaves, steel sabatons
    for side in (-1.0, 1.0):
        hip = Vector((side * 0.22, 0.0, 1.24))
        knee = Vector((side * 0.26, -0.04, 0.72))
        ankle = Vector((side * 0.27, 0.02, 0.18))
        mb.limb(hip, knee, 0.17, 0.148, segs=14, sq=2.4, tile=T_OBS)
        mb.sphere(knee + Vector((0.0, -0.115, 0.0)), 0.135, 0.105, 0.145, segs=12, rings=8, tile=T_GLD)
        mb.limb(knee, ankle, 0.158, 0.138, segs=14, sq=2.5, bulge=1.08, tile=T_IND)
        mb.bevel_box(ankle + Vector((0.0, 0.0, 0.10)), (0.28, 0.30, 0.06), bevel=0.012, tile=T_GLD)
        mb.boot_sabaton(ankle, foot_len=0.44, foot_w=0.27, foot_h=0.18, tile=T_STL, trim_tile=T_GLD, sole_tile=T_OBS)


BUILDERS: Dict[str, Callable[[MeshBuilder], None]] = {
    "rift_chrono_golem": build_rift_chrono_golem,
    "rift_void_dreadnought": build_rift_void_dreadnought,
    "eclipse_twin_seraph": build_eclipse_twin_seraph,
    "eclipse_umbral_warden": build_eclipse_umbral_warden,
    "anu_omega_sentinel": build_anu_omega_sentinel,
    "anu_twilight_herald": build_anu_twilight_herald,
    "malakor_sovereign_eclipse": build_malakor_sovereign_eclipse,
}


# ---------------------------------------------------------------------------
# Material, Export, Audit & Unity .fbx.meta Writer
# ---------------------------------------------------------------------------

def create_model_material(tex_paths: Dict[str, pathlib.Path]) -> bpy.types.Material:
    mat = bpy.data.materials.new(name="model")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (560, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (220, 0)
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

    t_alb = _tex("albedo", "sRGB", (-320, 320))
    t_met = _tex("metallic", "Non-Color", (-320, 60))
    t_rgh = _tex("roughness", "Non-Color", (-320, -190))
    t_nrm = _tex("normal", "Non-Color", (-540, -450))
    t_emi = _tex("emissive", "sRGB", (-320, -700))

    nrm = nt.nodes.new("ShaderNodeNormalMap")
    nrm.location = (-120, -450)
    nrm.inputs["Strength"].default_value = 1.0

    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])
    nt.links.new(t_nrm.outputs["Color"], nrm.inputs["Color"])
    nt.links.new(nrm.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])
    # Restrained emission strength under AgX (glows richly without blooming to white!)
    bsdf.inputs["Emission Strength"].default_value = 1.15
    return mat


def collect_existing_guids(exclude_paths: Sequence[pathlib.Path]) -> set[str]:
    excl = {p.resolve() for p in exclude_paths}
    guids: set[str] = set()
    pat = re.compile(r"^guid:\s*([0-9a-f]{32})", re.M)
    for mp in ASSETS_DIR.rglob("*.meta"):
        if mp.resolve() in excl:
            continue
        try:
            txt = mp.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = pat.search(txt)
        if m:
            guids.add(m.group(1))
    return guids


def deterministic_unique_guid(rel_fbx: str, used: set[str]) -> str:
    salt = 0
    while True:
        g = hashlib.sha256(f"planetdiscover:bestiary_b:{rel_fbx}:{salt}".encode("utf-8")).hexdigest()[:32]
        if g not in used:
            used.add(g)
            return g
        salt += 1


def export_fbx(obj: bpy.types.Object, out_path: pathlib.Path) -> None:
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


def reimport_and_audit(fbx_path: pathlib.Path, species_id: str, target_h: float) -> Tuple[bpy.types.Object, Dict]:
    hdr = fbx_path.read_bytes()[:27]
    assert hdr[:18] == b"Kaydara FBX Binary", f"{species_id}: not binary FBX"
    fbx_ver = struct.unpack("<I", hdr[23:27])[0]
    assert fbx_ver == 7400, f"{species_id}: expected Binary FBX v7400, got {fbx_ver}"

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    objs = list(bpy.data.objects)
    meshes = [o for o in objs if o.type == 'MESH']
    armatures = [o for o in objs if o.type == 'ARMATURE']
    assert len(meshes) == 1, f"{species_id}: expected 1 mesh, got {len(meshes)}"
    assert len(armatures) == 0, f"{species_id}: expected 0 armatures, got {len(armatures)}"
    obj = meshes[0]
    me = obj.data
    me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    used_verts = {vi for p in me.polygons for vi in p.vertices}
    loose_verts = len(me.vertices) - len(used_verts)
    mats = [m.name for m in me.materials if m]
    imgs = [(im.name, tuple(im.size), im.packed_file is not None) for im in bpy.data.images if im.type == 'IMAGE']

    mw = obj.matrix_world
    pts = [mw @ Vector(corner) for corner in obj.bound_box]
    min_x, max_x = min(p.x for p in pts), max(p.x for p in pts)
    min_y, max_y = min(p.y for p in pts), max(p.y for p in pts)
    min_z, max_z = min(p.z for p in pts), max(p.z for p in pts)

    audit = {
        "fbx_ver": fbx_ver,
        "name": obj.name,
        "tris": tris,
        "loose_verts": loose_verts,
        "mats": mats,
        "imgs": imgs,
        "uv_layers": len(me.uv_layers),
        "scale": tuple(round(c, 4) for c in obj.scale),
        "world_z": (round(min_z, 4), round(max_z, 4)),
        "dims": (max_x - min_x, max_y - min_y, max_z - min_z),
        "center_xy": ((min_x + max_x) * 0.5, (min_y + max_y) * 0.5),
    }
    assert loose_verts == 0, f"{species_id}: {loose_verts} loose verts"
    assert len(mats) == 1 and mats[0] == "model", f"{species_id}: bad mats {mats}"
    assert len(imgs) == 5 and all(sz == (ATLAS_SIZE, ATLAS_SIZE) and pk for _, sz, pk in imgs), f"{species_id}: bad imgs {imgs}"
    assert abs(min_z) < 0.01 and abs(max_z - target_h) < 0.03, f"{species_id}: bad z bounds {audit['world_z']} (target {target_h})"
    if not (5000 <= tris <= 10000):
        print(f"  [WARN] {species_id}: tris={tris} outside [5000, 10000]")
    return obj, audit


# ---------------------------------------------------------------------------
# Dark Studio 7x2 Cycles AgX Contact Sheet (Front 3/4 + Side)
# ---------------------------------------------------------------------------

def render_2angles(obj: bpy.types.Object, audit: Dict, out_dir: pathlib.Path,
                   species_id: str, res: int = 360) -> List[pathlib.Path]:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 16
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 3
    sc.cycles.diffuse_bounces = 2
    sc.cycles.glossy_bounces = 2
    sc.cycles.sample_clamp_indirect = 2.0
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.film_transparent = False
    try:
        sc.view_settings.view_transform = 'AgX'
    except Exception:
        sc.view_settings.view_transform = 'Filmic'
    sc.view_settings.exposure = 0.02

    if obj.data.materials and obj.data.materials[0].use_nodes:
        for n in obj.data.materials[0].node_tree.nodes:
            if n.type == 'BSDF_PRINCIPLED':
                n.inputs["Emission Strength"].default_value = 1.25

    world = bpy.data.worlds.new("QAWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.014, 0.017, 0.028, 1.0)
        bg.inputs["Strength"].default_value = 0.52

    dims = audit["dims"]
    cx, cy = audit["center_xy"]
    h = dims[2]
    max_span = max(dims[0], dims[1], dims[2])

    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=max(1.25, max_span * 0.62), depth=0.04, location=(cx, cy, -0.02))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QAFloor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes["Principled BSDF"]
    fbsdf.inputs["Base Color"].default_value = (0.016, 0.018, 0.028, 1.0)
    fbsdf.inputs["Roughness"].default_value = 0.86
    floor.data.materials.append(fmat)

    target = Vector((cx, cy, h * 0.49))
    dist = max(2.8, max_span * 1.72)

    def _area(name: str, offset: Tuple[float, float, float], power: float, size: float, color: Tuple[float, float, float]):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = power
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        sc.collection.objects.link(lo)
        loc = target + Vector(offset)
        lo.location = loc
        lo.rotation_euler = (target - loc).normalized().to_track_quat('-Z', 'Y').to_euler()

    s = max(1.0, max_span / 2.2)
    _area("Key", (2.4 * s, -2.5 * s, 2.2 * s), 330.0 * s * s, 2.1 * s, (1.00, 0.96, 0.92))
    _area("Fill", (-2.6 * s, -1.7 * s, 1.5 * s), 165.0 * s * s, 2.6 * s, (0.70, 0.84, 1.00))
    _area("Rim", (-1.8 * s, 2.7 * s, 2.2 * s), 440.0 * s * s, 1.7 * s, (0.86, 0.82, 1.00))

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 50.0
    cam = bpy.data.objects.new("QACam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam

    views = [
        ("front34", Vector((0.44 * dist, -0.88 * dist, 0.14 * dist))),
        ("side", Vector((0.98 * dist, -0.10 * dist, 0.10 * dist))),
    ]
    paths: List[pathlib.Path] = []
    for tag, offset in views:
        cam.location = target + offset
        cam.rotation_euler = (target - cam.location).normalized().to_track_quat('-Z', 'Y').to_euler()
        out_png = out_dir / f"{species_id}_{tag}.png"
        sc.render.filepath = str(out_png)
        bpy.ops.render.render(write_still=True)
        paths.append(out_png)
    return paths


def compose_contact_sheet(rows_data: List[Dict], out_path: pathlib.Path) -> None:
    tw, th = 360, 360
    pad = 8
    lbl_h = 34
    hdr_h = 62
    w = 2 * tw + 3 * pad
    h = hdr_h + len(rows_data) * (th + lbl_h + pad) + pad
    sheet = Image.new("RGB", (w, h), (10, 12, 19))
    draw = ImageDraw.Draw(sheet)
    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_hdr = ImageFont.load_default()
        font_lbl = ImageFont.load_default()

    draw.text((14, 12), "Bestiary Missing Pack B (7 FBXs) — Binary v7400 · 512px PBR · Cycles AgX", fill=(238, 240, 250), font=font_hdr)
    for ci, col_lbl in enumerate(("FRONT 3/4  (-Y / Unity +Z)", "SIDE PROFILE  (+X)")):
        draw.text((pad + ci * (tw + pad) + 12, 36), col_lbl, fill=(168, 190, 228), font=font_lbl)

    for ri, row in enumerate(rows_data):
        y0 = hdr_h + ri * (th + lbl_h + pad)
        for ci, png_path in enumerate(row["pngs"]):
            x0 = pad + ci * (tw + pad)
            if png_path.exists():
                im = Image.open(png_path).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
                sheet.paste(im, (x0, y0))
        draw.rectangle([pad, y0 + th, w - pad, y0 + th + lbl_h], fill=(16, 20, 30))
        info = (f"{row['id']}  |  {row['tris']:,} tris  |  {row['size_kb']:.0f} KB  |  "
                f"W={row['dims'][0]:.2f} L={row['dims'][1]:.2f} H={row['dims'][2]:.2f}m  |  {row['guid'][:10]}...")
        draw.text((pad + 10, y0 + th + 10), info, fill=(224, 222, 245), font=font_lbl)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, format="PNG", optimize=True)


def parse_args() -> argparse.Namespace:
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--only", type=str, default="")
    p.add_argument("--no-render", action="store_true")
    p.add_argument("--qa-out", type=str, default=str(QA_SHEET_DEFAULT))
    return p.parse_args(argv)


def main() -> None:
    args = parse_args()
    only_set = {s.strip() for s in args.only.split(",") if s.strip()} if args.only else None

    target_metas = [RESOURCES_DIR / (rel + ".meta") for _, rel, _, _ in SPECIES_SPECS]
    used_guids = collect_existing_guids(target_metas)
    tmp_root = pathlib.Path(tempfile.mkdtemp(prefix="bestiary_b_"))
    rows_data: List[Dict] = []

    try:
        for species_id, rel_fbx, target_h, label in SPECIES_SPECS:
            if only_set and species_id not in only_set:
                continue
            bpy.ops.wm.read_factory_settings(use_empty=True)
            tex_dir = tmp_root / f"tex_{species_id}"
            tex_paths = build_species_atlas(species_id, tex_dir)
            mat = create_model_material(tex_paths)

            mb = MeshBuilder()
            BUILDERS[species_id](mb)
            obj, src_tris, _dims = mb.finalize_object(species_id, target_h, mat)

            out_fbx = RESOURCES_DIR / rel_fbx
            export_fbx(obj, out_fbx)

            guid = deterministic_unique_guid(rel_fbx, used_guids)
            out_meta = pathlib.Path(str(out_fbx) + ".meta")
            meta_txt = FBX_META_TEMPLATE.format(guid=guid).replace("\r\n", "\n")
            out_meta.write_bytes(meta_txt.encode("utf-8"))

            re_obj, audit = reimport_and_audit(out_fbx, species_id, target_h)
            pngs: List[pathlib.Path] = []
            if not args.no_render:
                pngs = render_2angles(re_obj, audit, tmp_root, species_id, res=360)

            nbytes = out_fbx.stat().st_size
            rows_data.append({
                "id": species_id,
                "rel": rel_fbx,
                "label": label,
                "tris": audit["tris"],
                "src_tris": src_tris,
                "size_kb": nbytes / 1024.0,
                "size_mb": nbytes / (1024.0 * 1024.0),
                "bytes": nbytes,
                "dims": audit["dims"],
                "z": audit["world_z"],
                "scale": audit["scale"],
                "guid": guid,
                "pngs": pngs,
            })
            print(
                f"[BUILT+AUDITED] {species_id}: v{audit['fbx_ver']} tris={audit['tris']} "
                f"(src={src_tris}), loose={audit['loose_verts']}, size={nbytes / 1024:.1f} KB, "
                f"dims=({audit['dims'][0]:.2f},{audit['dims'][1]:.2f},{audit['dims'][2]:.2f})m, "
                f"z={audit['world_z']}, scale={audit['scale']}, guid={guid}"
            )

        if not args.no_render and rows_data:
            qa_out = pathlib.Path(args.qa_out)
            compose_contact_sheet(rows_data, qa_out)
            print(f"[QA SHEET] {qa_out} ({qa_out.stat().st_size / 1024:.1f} KB)")
    finally:
        shutil.rmtree(tmp_root, ignore_errors=True)

    print("\n=== SUMMARY ===")
    total_b = sum(r["bytes"] for r in rows_data)
    print(f"Total: {len(rows_data)} FBXs | {total_b / (1024 * 1024):.2f} MB")
    for r in rows_data:
        print(
            f"  {r['id']:26s} | {r['size_kb']:6.1f} KB | tris={r['tris']:5d} | "
            f"W={r['dims'][0]:.2f} L={r['dims'][1]:.2f} H={r['dims'][2]:.2f}m | "
            f"z={r['z']} | guid={r['guid']}"
        )


if __name__ == "__main__":
    main()
