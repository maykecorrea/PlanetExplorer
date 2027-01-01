"""
Rig and animate Wave A of Planet Discover pets (30 FBXs).

Groups:
  - WINGED (12): owl, moth, wasp, gull-drone, griffin, falcon, phoenixes,
    seraph, butterfly, baby dragon, winged astrolabe orb.
  - ARTHROPOD (7): beetle, crab, scorpion, two mantises, clockwork ant,
    chronos centipede.
  - HOVER/AQUATIC/RELIC (6): steampunk jellyfish, ember cocoon, dew slime,
    compass probe, glass-dome octopus, oracle bell jellyfish.
  - MECH/SHIPS (5): 6-wheel ballista rover, valkyrie fighter, aegis frigate,
    omega dreadnought, armed valkyrie mech.

Exports each pet in place with:
  - UnitScaleFactor=100.0 (FBX_SCALE_UNITS), axis_forward='-Z', axis_up='Y'
  - add_leaf_bones=False, embed_textures=False, path_mode='STRIP'
  - Unchanged mesh dimensions (max_dim=1.0, min_z=0.0), facing (-Y Blender / +Z Unity),
    UVs, and material names.
  - Smooth normalized skin weights: max_weights <= 4, unweighted == 0.
  - 4 bare Legacy NLA animation clips @ 30 FPS:
      Idle   (0..60, loop, seam <= 1e-5)
      Walk   (0..36, loop, seam <= 1e-5)
      Run    (0..24, loop, seam <= 1e-5)
      Action (0..42, one-shot)
  - Existing .fbx.meta updated in place with guid strictly preserved.

Usage:
  env -u PYENV_ROOT -u PYENV_VERSION PYTHONDONTWRITEBYTECODE=1 \
    /usr/bin/blender --background --python-exit-code 1 \
    --python Game/BlenderSource/Scripts/rig_animate_pets_wave_a.py -- [options]
"""

from __future__ import annotations

import argparse
from collections import deque
import hashlib
import json
import math
import os
import re
import sys
from typing import Callable, Dict, List, Optional, Sequence, Set, Tuple

import bpy
import io_scene_fbx.parse_fbx as pf
from mathutils import Matrix, Quaternion, Vector
import numpy as np

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
DEFAULT_MODELS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Pets")
DEFAULT_TEX_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "Pets", "PBR")
DEFAULT_QA_PATH = "/tmp/pets_wave_a_qa.png"

FPS = 30
CLIP_SPECS: List[Tuple[str, int, int, bool]] = [
    ("Idle", 0, 60, True),
    ("Walk", 0, 36, True),
    ("Run", 0, 24, True),
    ("Action", 0, 42, False),
]

EXPECTED_BODY_MASK = (
    "01000000010000000100000001000000010000000100000001000000"
    "010000000100000001000000010000000100000001000000"
)

MAX_FBX_BYTES = 2_400_000

WINGED_IDS = [
    "pet_t1_coruja_polen",
    "pet_t2_mariposa_fosforo",
    "pet_t2_vespa_prisma",
    "pet_t2_drone_gaivota",
    "pet_t3_grifo_latao",
    "pet_t4_falcao_taquion",
    "pet_t4_fenix_postal",
    "pet_t5_serafim_plasma",
    "pet_t6_borboleta_anu",
    "pet_t6_fenix_relogio",
    "pet_t6_herdeiro_draconis",
    "pet_t6_olho_astrolabio",
]

ARTHROPOD_IDS = [
    "pet_t1_besouro_bit",
    "pet_t1_siri_salino",
    "pet_t3_escorpiao_ambar",
    "pet_t3_louva_vidro",
    "pet_t3_operaria_astrolabio",
    "pet_t5_escolopendra_crono",
    "pet_t5_mantis_eclipse",
]

HOVER_IDS = [
    "pet_t1_boia_neblina",
    "pet_t1_casulo_brasa",
    "pet_t1_mola_orvalho",
    "pet_t1_sonda_bussola",
    "pet_t2_polvo_ampola",
    "pet_t3_sino_oraculo",
]

MECH_IDS = [
    "pet_t2_rover_balista",
    "pet_t3_caca_valquiria",
    "pet_t4_fragata_aegis",
    "pet_t5_dread_omega",
    "pet_t6_valquiria_armada",
]

ALL_WAVE_A_IDS = WINGED_IDS + ARTHROPOD_IDS + HOVER_IDS + MECH_IDS

# Per-winged morphology config:
#   x_inner: inner |x| threshold where wing starts blending from Body
#   x_blend: soft blend width at shoulder
#   z_min, z_max, y_min, y_max: bounding box isolating wings from cap/legs/antennae
#   head_z, head_ymax: head zone
#   tail_ymin, tail_zmax: optional tail zone
#   leg_zmax: optional legs zone (below wings)
#   flap_idle, flap_walk, flap_run, flap_action: shoulder flap amplitude (degrees)
#   flex_deg: distal wing lag flex amplitude (degrees)
#   idle_freq, walk_freq, run_freq: cycles per clip (integer >= 1 for exact seam closure)
#   has_4legs: True for griffin/dragon
WINGED_CFG: Dict[str, Dict] = {
    "pet_t1_coruja_polen": dict(
        x_inner=0.145, x_blend=0.04, z_min=0.17, z_max=0.565, y_min=0.01, y_max=0.50,
        head_z=0.565, head_ymax=0.40, tail_ymin=0.16, tail_zmax=0.28, leg_zmax=0.17,
        flap_idle=28.0, flap_walk=42.0, flap_run=52.0, flap_action=48.0, flex_deg=14.0,
        idle_freq=2, walk_freq=3, run_freq=3, has_4legs=False, body_z=0.38,
    ),
    "pet_t2_mariposa_fosforo": dict(
        x_inner=0.115, x_blend=0.04, z_min=0.04, z_max=0.92, y_min=-0.26, y_max=0.52,
        head_z=0.54, head_ymax=-0.02, tail_ymin=0.14, tail_zmax=0.32, leg_zmax=0.14,
        flap_idle=32.0, flap_walk=46.0, flap_run=56.0, flap_action=54.0, flex_deg=16.0,
        idle_freq=2, walk_freq=2, run_freq=3, has_4legs=False, body_z=0.38,
    ),
    "pet_t2_vespa_prisma": dict(
        x_inner=0.115, x_blend=0.035, z_min=0.50, z_max=1.05, y_min=-0.02, y_max=0.55,
        head_z=0.66, head_ymax=-0.10, tail_ymin=0.08, tail_zmax=0.50, leg_zmax=0.36,
        flap_idle=26.0, flap_walk=42.0, flap_run=54.0, flap_action=48.0, flex_deg=13.0,
        idle_freq=3, walk_freq=4, run_freq=4, has_4legs=False, body_z=0.56,
    ),
    "pet_t2_drone_gaivota": dict(
        x_inner=0.12, x_blend=0.035, z_min=0.25, z_max=0.70, y_min=-0.18, y_max=0.40,
        head_z=0.42, head_ymax=-0.14, tail_ymin=0.15, tail_zmax=0.45, leg_zmax=0.23,
        flap_idle=26.0, flap_walk=40.0, flap_run=50.0, flap_action=46.0, flex_deg=14.0,
        idle_freq=2, walk_freq=2, run_freq=3, has_4legs=False, body_z=0.36,
    ),
    "pet_t3_grifo_latao": dict(
        x_inner=0.10, x_blend=0.035, z_min=0.34, z_max=0.80, y_min=-0.05, y_max=0.42,
        head_z=0.60, head_ymax=-0.08, tail_ymin=0.20, tail_zmax=0.44, leg_zmax=0.26,
        flap_idle=24.0, flap_walk=36.0, flap_run=46.0, flap_action=44.0, flex_deg=12.0,
        idle_freq=1, walk_freq=2, run_freq=2, has_4legs=True, body_z=0.44,
    ),
    "pet_t4_falcao_taquion": dict(
        x_inner=0.10, x_blend=0.055, z_min=0.24, z_max=0.72, y_min=-0.10, y_max=0.38,
        head_z=0.64, head_ymax=-0.06, tail_ymin=0.14, tail_zmax=0.42, leg_zmax=0.24,
        flap_idle=22.0, flap_walk=34.0, flap_run=42.0, flap_action=40.0, flex_deg=10.0,
        idle_freq=1, walk_freq=2, run_freq=2, has_4legs=False, body_z=0.48,
        tucked_fan=True,
    ),
    "pet_t4_fenix_postal": dict(
        x_inner=0.125, x_blend=0.04, z_min=0.22, z_max=0.98, y_min=-0.22, y_max=0.46,
        head_z=0.68, head_ymax=-0.04, tail_ymin=0.12, tail_zmax=0.42, leg_zmax=0.28,
        flap_idle=26.0, flap_walk=40.0, flap_run=50.0, flap_action=48.0, flex_deg=15.0,
        idle_freq=2, walk_freq=2, run_freq=3, has_4legs=False, body_z=0.52,
    ),
    "pet_t5_serafim_plasma": dict(
        x_inner=0.115, x_blend=0.035, z_min=0.34, z_max=0.98, y_min=-0.05, y_max=0.45,
        head_z=0.73, head_ymax=0.02, tail_ymin=0.25, tail_zmax=0.20, leg_zmax=0.35,
        flap_idle=24.0, flap_walk=38.0, flap_run=46.0, flap_action=48.0, flex_deg=13.0,
        idle_freq=1, walk_freq=2, run_freq=2, has_4legs=False, body_z=0.56,
    ),
    "pet_t6_borboleta_anu": dict(
        x_inner=0.115, x_blend=0.035, z_min=0.00, z_max=0.98, y_min=-0.28, y_max=0.52,
        head_z=0.60, head_ymax=-0.12, tail_ymin=0.12, tail_zmax=0.38, leg_zmax=0.28,
        flap_idle=34.0, flap_walk=48.0, flap_run=58.0, flap_action=56.0, flex_deg=16.0,
        idle_freq=2, walk_freq=2, run_freq=3, has_4legs=False, body_z=0.48,
    ),
    "pet_t6_fenix_relogio": dict(
        x_inner=0.125, x_blend=0.04, z_min=0.35, z_max=1.02, y_min=-0.22, y_max=0.46,
        head_z=0.68, head_ymax=-0.05, tail_ymin=0.14, tail_zmax=0.44, leg_zmax=0.28,
        flap_idle=26.0, flap_walk=40.0, flap_run=50.0, flap_action=48.0, flex_deg=14.0,
        idle_freq=2, walk_freq=2, run_freq=3, has_4legs=False, body_z=0.52,
    ),
    "pet_t6_herdeiro_draconis": dict(
        x_inner=0.125, x_blend=0.035, z_min=0.27, z_max=0.68, y_min=-0.08, y_max=0.36,
        head_z=0.45, head_ymax=-0.06, tail_ymin=0.16, tail_zmax=0.34, leg_zmax=0.24,
        flap_idle=28.0, flap_walk=42.0, flap_run=52.0, flap_action=48.0, flex_deg=14.0,
        idle_freq=2, walk_freq=2, run_freq=3, has_4legs=True, body_z=0.34,
    ),
    "pet_t6_olho_astrolabio": dict(
        x_inner=0.335, x_blend=0.035, z_min=0.08, z_max=0.72, y_min=-0.22, y_max=0.46,
        head_z=1.50, head_ymax=-1.0, tail_ymin=0.28, tail_zmax=0.36, leg_zmax=0.22,
        flap_idle=26.0, flap_walk=40.0, flap_run=50.0, flap_action=48.0, flex_deg=13.0,
        idle_freq=2, walk_freq=2, run_freq=3, has_4legs=False, body_z=0.50,
    ),
}

# ---------------------------------------------------------------------------
# General math / topology / bone helpers
# ---------------------------------------------------------------------------

def smoothstep(edge0: float, edge1: float, x: float) -> float:
    if edge1 == edge0:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def clamp01(x: float) -> float:
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def deterministic_signed_int64(key: str) -> int:
    digest = hashlib.sha256(key.encode("utf-8")).digest()
    val = int.from_bytes(digest[:8], "little", signed=True)
    if val == 0:
        return 1
    return val


def read_existing_guid(meta_path: str) -> str:
    with open(meta_path, "r", encoding="utf-8") as f:
        txt = f.read()
    m = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", txt, re.M)
    if not m:
        raise ValueError(f"Could not find 32-hex guid in {meta_path}")
    return m.group(1).lower()


def build_meta_yaml(guid: str, model_id: str) -> str:
    clip_lines = ["    clipAnimations:"]
    seen_ids: Set[int] = set()
    for name, f0, f1, is_loop in CLIP_SPECS:
        iid = deterministic_signed_int64(f"pet:{model_id}:{name}")
        while iid in seen_ids or iid == 0:
            iid += 1
        seen_ids.add(iid)
        wrap_mode = 2 if is_loop else 1
        loop_time = 1 if is_loop else 0
        clip_lines.append(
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
    clips_yaml = "\n".join(clip_lines)
    return (
        f"fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        f"ModelImporter:\n"
        f"  serializedVersion: 24300\n"
        f"  internalIDToNameTable: []\n"
        f"  externalObjects: {{}}\n"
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
        f"{clips_yaml}\n"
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
        f"    armatureScale: 0.5\n"
        f"    armaturePosition: {{x: 0, y: 0, z: 0}}\n"
        f"    armatureRotation: {{x: 0, y: 0, z: 0, w: 1}}\n"
        f"    boneDistance: 1\n"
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
        f"  autoGenerateAvatarMappingIfUnspecified: 1\n"
        f"  animationType: 1\n"
        f"  humanoidOversampling: 1\n"
        f"  avatarSetup: 0\n"
        f"  addHumanoidExtraRootOnlyWhenUsingAvatar: 1\n"
        f"  importBlendShapeDeformPercent: 1\n"
        f"  remapMaterialsIfMaterialImportModeIsNone: 0\n"
        f"  additionalBone: 0\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n"
    ).replace(
        "  autoGenerateAvatarMappingIfUnspecified: 1\n  autoGenerateAvatarMappingIfUnspecified: 1\n",
        "  autoGenerateAvatarMappingIfUnspecified: 1\n",
    )


def build_clean_mesh_adjacency(mesh_data) -> List[List[int]]:
    adj: List[Set[int]] = [set() for _ in range(len(mesh_data.vertices))]
    for e in mesh_data.edges:
        a, b = int(e.vertices[0]), int(e.vertices[1])
        adj[a].add(b)
        adj[b].add(a)
    return [sorted(s) for s in adj]


def connected_components(adj: Sequence[Sequence[int]], mask: np.ndarray, min_size: int = 12) -> List[List[int]]:
    allowed = set(np.where(mask)[0].tolist())
    seen: Set[int] = set()
    comps: List[List[int]] = []
    for s in sorted(allowed):
        if s in seen:
            continue
        q = deque([s])
        seen.add(s)
        comp: List[int] = []
        while q:
            u = q.popleft()
            comp.append(u)
            for v in adj[u]:
                if v in allowed and v not in seen:
                    seen.add(v)
                    q.append(v)
        if len(comp) >= min_size:
            comps.append(comp)
    return comps


def add_w(wdict: Dict[str, float], bone: str, val: float) -> None:
    if val > 1e-6:
        wdict[bone] = wdict.get(bone, 0.0) + float(val)


def normalize_weights_list(
    weights: List[Dict[str, float]],
    fallback_bone: str = "Body",
    max_bones: int = 4,
) -> List[Dict[str, float]]:
    out: List[Dict[str, float]] = []
    for w in weights:
        items = [(k, v) for k, v in w.items() if v > 1e-4 and math.isfinite(v)]
        if not items:
            out.append({fallback_bone: 1.0})
            continue
        items.sort(key=lambda kv: kv[1], reverse=True)
        items = items[:max_bones]
        s = sum(v for _, v in items)
        if s <= 1e-8 or not math.isfinite(s):
            out.append({fallback_bone: 1.0})
        else:
            out.append({k: v / s for k, v in items})
    return out


def smooth_weights_constrained(
    weights: List[Dict[str, float]],
    adj: Sequence[Sequence[int]],
    regions: Sequence[int],
    iterations: int = 2,
    alpha: float = 0.32,
    fallback_bone: str = "Body",
) -> List[Dict[str, float]]:
    cur = normalize_weights_list(weights, fallback_bone=fallback_bone)
    n = len(cur)
    for _ in range(iterations):
        nxt: List[Dict[str, float]] = []
        for i in range(n):
            ri = regions[i]
            if ri < 0:
                nxt.append(cur[i])
                continue
            nbrs = [j for j in adj[i] if regions[j] == ri]
            if not nbrs:
                nxt.append(cur[i])
                continue
            acc: Dict[str, float] = {}
            for k, v in cur[i].items():
                acc[k] = acc.get(k, 0.0) + v * (1.0 - alpha)
            inv = alpha / len(nbrs)
            for j in nbrs:
                for k, v in cur[j].items():
                    acc[k] = acc.get(k, 0.0) + v * inv
            nxt.append(acc)
        cur = normalize_weights_list(nxt, fallback_bone=fallback_bone)
    return cur


class RigBuilder:
    def __init__(self, arm_obj, mesh_obj):
        self.arm_obj = arm_obj
        self.mesh_obj = mesh_obj
        self.bones_spec: List[Tuple[str, Tuple[float, float, float], Tuple[float, float, float], Optional[str], bool]] = []
        self.bone_names: Set[str] = set()
        self.rest_mats: Dict[str, Matrix] = {}

    def add_bone(
        self,
        name: str,
        head: Sequence[float],
        tail: Sequence[float],
        parent: Optional[str] = None,
        connect: bool = False,
    ) -> None:
        h = (float(head[0]), float(head[1]), float(head[2]))
        t = (float(tail[0]), float(tail[1]), float(tail[2]))
        if (Vector(t) - Vector(h)).length < 0.015:
            t = (h[0], h[1], h[2] + 0.05)
        self.bones_spec.append((name, h, t, parent, connect))
        self.bone_names.add(name)

    def finalize_armature(self) -> None:
        bpy.ops.object.select_all(action="DESELECT")
        self.arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = self.arm_obj
        bpy.ops.object.mode_set(mode="EDIT")
        eb = self.arm_obj.data.edit_bones
        for b in list(eb):
            eb.remove(b)
        created: Dict[str, bpy.types.EditBone] = {}
        for name, h, t, parent, connect in self.bones_spec:
            bone = eb.new(name)
            bone.head = Vector(h)
            bone.tail = Vector(t)
            bone.use_deform = True
            if parent and parent in created:
                bone.parent = created[parent]
                bone.use_connect = connect
            created[name] = bone
        bpy.ops.object.mode_set(mode="OBJECT")
        self.rest_mats = {
            b.name: b.matrix_local.to_3x3().copy()
            for b in self.arm_obj.data.bones
        }

    def apply_weights(self, weights: List[Dict[str, float]]) -> None:
        mesh = self.mesh_obj
        for vg in list(mesh.vertex_groups):
            mesh.vertex_groups.remove(vg)
        vg_map: Dict[str, bpy.types.VertexGroup] = {}
        for name in self.bone_names:
            vg_map[name] = mesh.vertex_groups.new(name=name)
        for vi, wdict in enumerate(weights):
            for bname, w in wdict.items():
                if w > 1e-4 and bname in vg_map:
                    vg_map[bname].add([vi], float(w), "REPLACE")
        for m in list(mesh.modifiers):
            if m.type == "ARMATURE":
                mesh.modifiers.remove(m)
        mod = mesh.modifiers.new("Armature", "ARMATURE")
        mod.object = self.arm_obj
        mesh.parent = self.arm_obj
        mesh.matrix_parent_inverse = self.arm_obj.matrix_world.inverted()

    def local_quat(self, bone_name: str, world_axis: Tuple[float, float, float], angle_rad: float) -> Quaternion:
        if abs(angle_rad) < 1e-12:
            return Quaternion((1.0, 0.0, 0.0, 0.0))
        rm = self.rest_mats[bone_name]
        axis = (rm.inverted() @ Vector(world_axis)).normalized()
        return Quaternion(axis, angle_rad)

    def local_vec(self, bone_name: str, world_delta: Tuple[float, float, float]) -> Vector:
        rm = self.rest_mats[bone_name]
        return rm.inverted() @ Vector(world_delta)

    def local_scale(self, bone_name: str, world_scale_xyz: Tuple[float, float, float]) -> Vector:
        # Map world XYZ scale into bone local axes cleanly using dominant projection.
        rm = self.rest_mats[bone_name]
        sx, sy, sz = world_scale_xyz
        cols = [rm.col[i] for i in range(3)]
        res = []
        for col in cols:
            ax = abs(col[0])
            ay = abs(col[1])
            az = abs(col[2])
            s = ax * sx + ay * sy + az * sz
            denom = ax + ay + az
            res.append(s / denom if denom > 1e-6 else 1.0)
        return Vector(res)


def bake_clip_action(
    rig: RigBuilder,
    clip_name: str,
    f0: int,
    f1: int,
    is_loop: bool,
    pose_fn: Callable[[float, float], Dict[str, Tuple[Optional[Quaternion], Optional[Vector], Optional[Vector]]]],
) -> bpy.types.Action:
    """pose_fn(phase_0_1, t_0_1) -> {bone_name: (quat, loc, scale)}.
    Uses exact periodic closure at f == f1 for looping clips.
    """
    arm = rig.arm_obj
    if arm.animation_data is None:
        arm.animation_data_create()
    act = bpy.data.actions.new(name=clip_name)
    act.use_fake_user = True
    fcurves: Dict[Tuple[str, str, int], bpy.types.FCurve] = {}

    def get_fc(bname: str, prop: str, idx: int) -> bpy.types.FCurve:
        key = (bname, prop, idx)
        fc = fcurves.get(key)
        if fc is None:
            dp = f'pose.bones["{bname}"].{prop}'
            fc = act.fcurves.new(data_path=dp, index=idx)
            fcurves[key] = fc
        return fc

    span = max(1, f1 - f0)
    prev_q: Dict[str, Quaternion] = {}
    first_samples: Dict[str, Tuple[Quaternion, Vector, Vector]] = {}

    # Sample every frame for clean linear baking and zero curve overshoot.
    animated_bones: Set[str] = set()
    sampled: List[Tuple[int, Dict[str, Tuple[Quaternion, Vector, Vector]]]] = []

    for f in range(f0, f1 + 1):
        t = (f - f0) / float(span)
        phase = t * 2.0 * math.pi
        raw = pose_fn(phase, t)
        animated_bones.update(raw.keys())
        frame_data: Dict[str, Tuple[Quaternion, Vector, Vector]] = {}
        for bname, vals in raw.items():
            q, l, s = vals
            if q is None:
                q = Quaternion((1.0, 0.0, 0.0, 0.0))
            else:
                q = q.normalized()
            if l is None:
                l = Vector((0.0, 0.0, 0.0))
            if s is None:
                s = Vector((1.0, 1.0, 1.0))
            if is_loop and f == f1 and bname in first_samples:
                q, l, s = first_samples[bname]
            else:
                if bname in prev_q and prev_q[bname].dot(q) < 0.0:
                    q = Quaternion((-q.w, -q.x, -q.y, -q.z))
                prev_q[bname] = q.copy()
                if f == f0:
                    first_samples[bname] = (q.copy(), l.copy(), s.copy())
            frame_data[bname] = (q, l, s)
        sampled.append((f, frame_data))

    # Write keyframes for animated bones only (+ Root stays valid).
    for bname in sorted(animated_bones):
        if bname not in rig.bone_names:
            continue
        has_q = False
        has_l = False
        has_s = False
        for _, fd in sampled:
            if bname not in fd:
                continue
            q, l, s = fd[bname]
            if abs(q.w - 1.0) > 1e-6 or abs(q.x) > 1e-6 or abs(q.y) > 1e-6 or abs(q.z) > 1e-6:
                has_q = True
            if l.length > 1e-6:
                has_l = True
            if (s - Vector((1.0, 1.0, 1.0))).length > 1e-6:
                has_s = True
        if not (has_q or has_l or has_s):
            has_q = True

        for f, fd in sampled:
            q, l, s = fd.get(
                bname,
                (Quaternion((1.0, 0.0, 0.0, 0.0)), Vector((0.0, 0.0, 0.0)), Vector((1.0, 1.0, 1.0))),
            )
            if has_q:
                for i in range(4):
                    kp = get_fc(bname, "rotation_quaternion", i).keyframe_points.insert(f, float(q[i]), options={"FAST"})
                    kp.interpolation = "LINEAR"
            if has_l:
                for i in range(3):
                    kp = get_fc(bname, "location", i).keyframe_points.insert(f, float(l[i]), options={"FAST"})
                    kp.interpolation = "LINEAR"
            if has_s:
                for i in range(3):
                    kp = get_fc(bname, "scale", i).keyframe_points.insert(f, float(s[i]), options={"FAST"})
                    kp.interpolation = "LINEAR"

    for fc in act.fcurves:
        fc.update()

    tr = arm.animation_data.nla_tracks.new()
    tr.name = clip_name
    st = tr.strips.new(clip_name, f0, act)
    st.name = clip_name
    st.frame_start = float(f0)
    st.frame_end = float(f1)
    st.extrapolation = "NOTHING"
    st.blend_type = "REPLACE"
    return act


def add_euler_q(rig: RigBuilder, bname: str, rx: float = 0.0, ry: float = 0.0, rz: float = 0.0) -> Quaternion:
    q = Quaternion((1.0, 0.0, 0.0, 0.0))
    if abs(rz) > 1e-9:
        q = q @ rig.local_quat(bname, (0.0, 0.0, 1.0), rz)
    if abs(ry) > 1e-9:
        q = q @ rig.local_quat(bname, (0.0, 1.0, 0.0), ry)
    if abs(rx) > 1e-9:
        q = q @ rig.local_quat(bname, (1.0, 0.0, 0.0), rx)
    return q


def action_env(t: float, peak_t: float = 0.45) -> float:
    """Smooth one-shot envelope 0 -> 1 -> 0 over t in [0, 1]."""
    if t <= 0.0 or t >= 1.0:
        return 0.0
    if t < peak_t:
        return math.sin((t / peak_t) * math.pi * 0.5)
    return math.sin(((1.0 - t) / (1.0 - peak_t)) * math.pi * 0.5)


def wing_flap_q(rig: RigBuilder, bname: str, side: int, up_rad: float, sweep_rad: float = 0.0) -> Quaternion:
    """Flap wing symmetrically around world Y (roll) + optional sweep around world Z.
    side = +1 for +X wing (Wing_R), -1 for -X wing (Wing_L).
    Cross product: Y x (+X) = -Z, so -up_rad lifts +X wing UP; +up_rad lifts -X wing UP.
    """
    q = rig.local_quat(bname, (0.0, 1.0, 0.0), -side * up_rad)
    if abs(sweep_rad) > 1e-9:
        q = q @ rig.local_quat(bname, (0.0, 0.0, 1.0), side * sweep_rad)
    return q


# ---------------------------------------------------------------------------
# Family 1: WINGED (12 pets)
# ---------------------------------------------------------------------------

def rig_winged(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    cfg = WINGED_CFG[pid]
    mn = pts.min(axis=0)
    mx = pts.max(axis=0)
    body_z = float(cfg["body_z"])
    x_in = float(cfg["x_inner"])
    x_bl = float(cfg["x_blend"])
    z_min, z_max = float(cfg["z_min"]), float(cfg["z_max"])
    y_min, y_max = float(cfg["y_min"]), float(cfg["y_max"])
    head_z = float(cfg["head_z"])
    head_ymax = float(cfg["head_ymax"])
    tail_ymin = float(cfg["tail_ymin"])
    tail_zmax = float(cfg["tail_zmax"])
    leg_zmax = float(cfg["leg_zmax"])
    has_4legs = bool(cfg["has_4legs"])
    tucked_fan = bool(cfg.get("tucked_fan", False))

    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, max(0.08, body_z * 0.4)), None)
    rig.add_bone("Body", (0.0, 0.0, body_z), (0.0, 0.0, min(mx[2] - 0.05, body_z + 0.16)), "Root")

    has_head = bool(np.any((pts[:, 2] >= head_z) & (pts[:, 1] <= head_ymax)))
    if has_head:
        hpts = pts[(pts[:, 2] >= head_z) & (pts[:, 1] <= head_ymax)]
        hc = hpts.mean(axis=0)
        rig.add_bone("Head", (0.0, hc[1] * 0.5, head_z - 0.02), (0.0, hc[1], min(mx[2], head_z + 0.16)), "Body")

    # Exclude wing zone when finding tail & legs
    in_wing_box = (
        (np.abs(pts[:, 0]) >= x_in - x_bl * 0.6)
        & (pts[:, 2] >= z_min)
        & (pts[:, 2] <= z_max)
        & (pts[:, 1] >= y_min)
        & (pts[:, 1] <= y_max)
    )
    tail_mask = (~in_wing_box) & (pts[:, 1] >= tail_ymin) & (pts[:, 2] <= tail_zmax)
    has_tail = int(tail_mask.sum()) >= 35
    if has_tail:
        tc = pts[tail_mask].mean(axis=0)
        rig.add_bone("Tail", (0.0, max(0.05, tail_ymin - 0.03), min(body_z, tc[2] + 0.05)), (0.0, float(pts[tail_mask, 1].max()), float(tc[2])), "Body")

    # Legs
    leg_defs: List[Tuple[str, np.ndarray]] = []
    if has_4legs:
        for lbl, smask in [
            ("Leg_FL", (pts[:, 0] < -0.02) & (pts[:, 1] < -0.05) & (pts[:, 2] < leg_zmax)),
            ("Leg_FR", (pts[:, 0] > 0.02) & (pts[:, 1] < -0.05) & (pts[:, 2] < leg_zmax)),
            ("Leg_RL", (pts[:, 0] < -0.02) & (pts[:, 1] >= -0.05) & (pts[:, 1] < tail_ymin + 0.06) & (pts[:, 2] < leg_zmax)),
            ("Leg_RR", (pts[:, 0] > 0.02) & (pts[:, 1] >= -0.05) & (pts[:, 1] < tail_ymin + 0.06) & (pts[:, 2] < leg_zmax)),
        ]:
            if int(smask.sum()) >= 20:
                lp = pts[smask]
                top = lp[lp[:, 2] >= np.percentile(lp[:, 2], 80)].mean(axis=0)
                bot = lp[lp[:, 2] <= np.percentile(lp[:, 2], 20)].mean(axis=0)
                rig.add_bone(lbl, (top[0], top[1], min(leg_zmax, top[2] + 0.03)), (bot[0], bot[1], max(0.0, bot[2])), "Body")
                leg_defs.append((lbl, smask))
    else:
        for lbl, smask in [
            ("Leg_L", (~in_wing_box) & (pts[:, 0] < -0.02) & (pts[:, 1] < tail_ymin + 0.05) & (pts[:, 2] < leg_zmax)),
            ("Leg_R", (~in_wing_box) & (pts[:, 0] > 0.02) & (pts[:, 1] < tail_ymin + 0.05) & (pts[:, 2] < leg_zmax)),
        ]:
            if int(smask.sum()) >= 20:
                lp = pts[smask]
                top = lp[lp[:, 2] >= np.percentile(lp[:, 2], 80)].mean(axis=0)
                bot = lp[lp[:, 2] <= np.percentile(lp[:, 2], 20)].mean(axis=0)
                rig.add_bone(lbl, (top[0], top[1], min(leg_zmax + 0.02, top[2] + 0.03)), (bot[0], bot[1], max(0.0, bot[2])), "Body")
                leg_defs.append((lbl, smask))

    # Wings: Wing_L = -X side (side=-1), Wing_R = +X side (side=+1)
    wing_spans: Dict[int, Tuple[float, float]] = {}
    for side, sfx in [(-1, "L"), (1, "R")]:
        smask = in_wing_box & ((pts[:, 0] * side) > 0.0)
        wp = pts[smask]
        if len(wp) < 20:
            raise RuntimeError(f"{pid}: too few wing verts on side {sfx}: {len(wp)}")
        x_root = max(0.06, x_in - 0.01)
        x_tip = max(x_root + 0.08, float(np.max(np.abs(wp[:, 0]))))
        # Compute Y, Z centroid near root / mid / tip
        ax = np.abs(wp[:, 0])
        span = x_tip - x_root
        def slice_yz(t0: float, t1: float) -> Tuple[float, float]:
            m = (ax >= x_root + t0 * span) & (ax <= x_root + t1 * span)
            if not np.any(m):
                return float(wp[:, 1].mean()), float(wp[:, 2].mean())
            return float(wp[m, 1].mean()), float(wp[m, 2].mean())
        y0, z0 = slice_yz(0.0, 0.25)
        y1, z1 = slice_yz(0.25, 0.55)
        y2, z2 = slice_yz(0.55, 0.82)
        y3, z3 = slice_yz(0.80, 1.01)
        p0 = (side * x_root, y0, z0)
        p1 = (side * (x_root + span * 0.34), y1, z1)
        p2 = (side * (x_root + span * 0.68), y2, z2)
        p3 = (side * x_tip, y3, z3)
        rig.add_bone(f"Wing_{sfx}_1", p0, p1, "Body", False)
        rig.add_bone(f"Wing_{sfx}_2", p1, p2, f"Wing_{sfx}_1", True)
        rig.add_bone(f"Wing_{sfx}_3", p2, p3, f"Wing_{sfx}_2", True)
        wing_spans[side] = (x_root, x_tip)

    rig.finalize_armature()

    # Weights and smoothing regions (prevent cross-bleeding cap/legs/wings)
    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    leg_names = [d[0] for d in leg_defs]
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        ax = abs(x)
        w: Dict[str, float] = {}
        reg = 0  # body

        # Check wing membership with soft Z/Y margins so seam doesn't crease
        in_z = (z >= z_min) and (z <= z_max)
        in_y = (y >= y_min) and (y <= y_max)
        if in_z and in_y and ax >= x_in - x_bl:
            side = 1 if x >= 0.0 else -1
            sfx = "R" if side > 0 else "L"
            x_root, x_tip = wing_spans[side]
            w_wing = smoothstep(x_in - x_bl, x_in + x_bl, ax)
            # Soft feather fade at z_min/z_max/y_min for tucked birds & owl cap boundary
            if pid == "pet_t1_coruja_polen":
                w_wing *= 1.0 - smoothstep(z_max - 0.035, z_max, z)
                w_wing *= smoothstep(y_min, y_min + 0.04, y)
            elif pid in ("pet_t2_vespa_prisma", "pet_t3_grifo_latao", "pet_t4_falcao_taquion", "pet_t6_herdeiro_draconis"):
                w_wing *= smoothstep(z_min, z_min + 0.04, z)
                w_wing *= smoothstep(y_min, y_min + 0.04, y)
            elif pid == "pet_t5_serafim_plasma":
                w_wing *= smoothstep(z_min, z_min + 0.04, z)
                w_wing *= smoothstep(y_min, y_min + 0.04, y)
            elif pid == "pet_t6_olho_astrolabio":
                w_wing *= smoothstep(z_min, z_min + 0.04, z) * (1.0 - smoothstep(z_max - 0.04, z_max, z))

            if w_wing > 0.01:
                t = clamp01((ax - x_root) / max(1e-4, x_tip - x_root))
                w1 = (1.0 - smoothstep(0.22, 0.48, t)) * w_wing
                w2 = (smoothstep(0.18, 0.42, t) * (1.0 - smoothstep(0.56, 0.80, t))) * w_wing
                w3 = smoothstep(0.52, 0.78, t) * w_wing
                ws = w1 + w2 + w3
                if ws > 1e-6:
                    scale_w = w_wing / ws
                    add_w(w, f"Wing_{sfx}_1", w1 * scale_w)
                    add_w(w, f"Wing_{sfx}_2", w2 * scale_w)
                    add_w(w, f"Wing_{sfx}_3", w3 * scale_w)
                add_w(w, "Body", 1.0 - w_wing)
                reg = 10 if side < 0 else 11
                weights.append(w)
                regions.append(reg)
                continue

        # Head
        if has_head and z >= head_z - 0.04 and y <= head_ymax + 0.04:
            wh = smoothstep(head_z - 0.04, head_z + 0.05, z)
            if y > head_ymax - 0.04:
                wh *= 1.0 - smoothstep(head_ymax - 0.04, head_ymax + 0.04, y)
            if wh > 0.01:
                add_w(w, "Head", wh)
                add_w(w, "Body", 1.0 - wh)
                reg = 1
                weights.append(w)
                regions.append(reg)
                continue

        # Tail
        if has_tail and y >= tail_ymin - 0.04 and z <= tail_zmax + 0.04:
            wt = smoothstep(tail_ymin - 0.04, tail_ymin + 0.06, y)
            wt *= 1.0 - smoothstep(tail_zmax - 0.03, tail_zmax + 0.04, z)
            if wt > 0.01:
                add_w(w, "Tail", wt)
                add_w(w, "Body", 1.0 - wt)
                reg = 2
                weights.append(w)
                regions.append(reg)
                continue

        # Legs
        if leg_defs and z <= leg_zmax + 0.03 and y < tail_ymin + 0.05:
            wl = 1.0 - smoothstep(leg_zmax - 0.04, leg_zmax + 0.03, z)
            if has_4legs:
                if x < 0.0:
                    lname = "Leg_FL" if y < -0.05 else "Leg_RL"
                else:
                    lname = "Leg_FR" if y < -0.05 else "Leg_RR"
            else:
                lname = "Leg_L" if x < 0.0 else "Leg_R"
            if lname in leg_names and wl > 0.01:
                add_w(w, lname, wl)
                add_w(w, "Body", 1.0 - wl)
                reg = 3 + leg_names.index(lname)
                weights.append(w)
                regions.append(reg)
                continue

        add_w(w, "Body", 1.0)
        weights.append(w)
        regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.28, fallback_bone="Body")
    rig.apply_weights(weights)

    # Animation poses
    f_idle = math.radians(float(cfg["flap_idle"]))
    f_walk = math.radians(float(cfg["flap_walk"]))
    f_run = math.radians(float(cfg["flap_run"]))
    f_act = math.radians(float(cfg["flap_action"]))
    flex = math.radians(float(cfg["flex_deg"]))
    n_idle = int(cfg["idle_freq"])
    n_walk = int(cfg["walk_freq"])
    n_run = int(cfg["run_freq"])

    def apply_wings(out: Dict, ph: float, amp: float, flex_amp: float, sweep_amp: float = 0.0, bias_up: float = 0.0):
        # Asymmetric downstroke punch + soft distal lag
        s1 = math.sin(ph)
        s2 = math.sin(ph - 0.65)
        s3 = math.sin(ph - 1.25)
        for side, sfx in [(-1, "L"), (1, "R")]:
            sw = sweep_amp * math.cos(ph)
            out[f"Wing_{sfx}_1"] = (wing_flap_q(rig, f"Wing_{sfx}_1", side, bias_up + amp * s1, sw), None, None)
            out[f"Wing_{sfx}_2"] = (wing_flap_q(rig, f"Wing_{sfx}_2", side, flex_amp * 0.72 * s2, sw * 0.3), None, None)
            out[f"Wing_{sfx}_3"] = (wing_flap_q(rig, f"Wing_{sfx}_3", side, flex_amp * 0.95 * s3, sw * 0.2), None, None)

    def pose_idle(phase: float, t: float):
        ph = phase * n_idle
        out: Dict = {}
        bob = 0.022 * math.sin(ph - 0.5)
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(3.5) * math.sin(ph), rz=math.radians(3.0) * math.sin(phase)),
            rig.local_vec("Body", (0.0, 0.0, bob)),
            rig.local_scale("Body", (1.0 + 0.015 * math.sin(ph), 1.0 + 0.012 * math.sin(ph), 1.0 - 0.012 * math.sin(ph))),
        )
        fan_bias = math.radians(10.0) if tucked_fan else 0.0
        apply_wings(out, ph, f_idle, flex * 0.75, sweep_amp=math.radians(4.0), bias_up=fan_bias)
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(5.0) * math.sin(phase), rz=math.radians(8.0) * math.sin(phase - 0.7)), None, None)
        if has_tail:
            out["Tail"] = (add_euler_q(rig, "Tail", rx=math.radians(7.0) * math.sin(ph - 0.8), rz=math.radians(6.0) * math.sin(phase)), None, None)
        for ln in leg_names:
            sgn = -1.0 if ln.endswith("L") or "FL" in ln or "RL" in ln else 1.0
            out[ln] = (add_euler_q(rig, ln, rx=math.radians(5.0) * math.sin(ph + sgn * 0.4)), None, None)
        return out

    def pose_walk(phase: float, t: float):
        ph = phase * n_walk
        out: Dict = {}
        bob = 0.038 * math.sin(ph - 0.6)
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(-7.0) + math.radians(5.0) * math.sin(ph), ry=math.radians(4.0) * math.sin(phase)),
            rig.local_vec("Body", (0.0, 0.0, bob)),
            None,
        )
        fan_bias = math.radians(14.0) if tucked_fan else 0.0
        apply_wings(out, ph, f_walk, flex * 1.1, sweep_amp=math.radians(8.0), bias_up=fan_bias)
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(7.0) + math.radians(4.0) * math.sin(ph - 0.4), rz=math.radians(5.0) * math.sin(phase)), None, None)
        if has_tail:
            out["Tail"] = (add_euler_q(rig, "Tail", rx=math.radians(10.0) * math.sin(ph - 0.9), rz=math.radians(10.0) * math.sin(phase)), None, None)
        if has_4legs:
            for ln, sgn in [("Leg_FL", 1.0), ("Leg_RR", 1.0), ("Leg_FR", -1.0), ("Leg_RL", -1.0)]:
                if ln in leg_names:
                    out[ln] = (add_euler_q(rig, ln, rx=math.radians(16.0) * math.sin(ph) * sgn), None, None)
        else:
            for ln in leg_names:
                out[ln] = (add_euler_q(rig, ln, rx=math.radians(18.0) + math.radians(9.0) * math.sin(ph)), None, None)
        return out

    def pose_run(phase: float, t: float):
        ph = phase * n_run
        out: Dict = {}
        bob = 0.052 * math.sin(ph - 0.5)
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(-12.0) + math.radians(7.0) * math.sin(ph), ry=math.radians(6.0) * math.sin(phase)),
            rig.local_vec("Body", (0.0, 0.0, bob)),
            None,
        )
        fan_bias = math.radians(16.0) if tucked_fan else 0.0
        apply_wings(out, ph, f_run, flex * 1.35, sweep_amp=math.radians(11.0), bias_up=fan_bias)
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(11.0) + math.radians(5.0) * math.sin(ph - 0.3)), None, None)
        if has_tail:
            out["Tail"] = (add_euler_q(rig, "Tail", rx=math.radians(14.0) * math.sin(ph - 0.8), rz=math.radians(12.0) * math.sin(phase)), None, None)
        if has_4legs:
            for ln, sgn in [("Leg_FL", 1.0), ("Leg_FR", 1.0), ("Leg_RL", -1.0), ("Leg_RR", -1.0)]:
                if ln in leg_names:
                    out[ln] = (add_euler_q(rig, ln, rx=math.radians(22.0) * math.sin(ph) * sgn), None, None)
        else:
            for ln in leg_names:
                out[ln] = (add_euler_q(rig, ln, rx=math.radians(28.0) + math.radians(12.0) * math.sin(ph)), None, None)
        return out

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.42)
        out: Dict = {}
        hop = 0.085 * math.sin(math.pi * min(1.0, t / 0.85)) if t < 0.85 else 0.0
        spin = math.radians(18.0) * math.sin(t * math.pi * 2.0) * env
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(14.0) * math.sin(t * math.pi * 2.0) * env, rz=spin),
            rig.local_vec("Body", (0.0, 0.0, hop)),
            None,
        )
        # Dramatic wing flare + double beat
        beat = 0.55 + 0.45 * math.sin(t * math.pi * 4.0)
        apply_wings(out, t * math.pi * 4.0, f_act * 0.65 * env, flex * 1.2 * env, sweep_amp=math.radians(16.0) * env, bias_up=f_act * 0.45 * env * beat)
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(-16.0) * env, rz=math.radians(18.0) * math.sin(t * math.pi * 2.0) * env), None, None)
        if has_tail:
            out["Tail"] = (add_euler_q(rig, "Tail", rx=math.radians(22.0) * env, rz=math.radians(16.0) * math.sin(t * math.pi * 3.0) * env), None, None)
        for ln in leg_names:
            out[ln] = (add_euler_q(rig, ln, rx=math.radians(24.0) * env), None, None)
        return out

    for cname, f0, f1, is_loop in CLIP_SPECS:
        fn = {"Idle": pose_idle, "Walk": pose_walk, "Run": pose_run, "Action": pose_action}[cname]
        bake_clip_action(rig, cname, f0, f1, is_loop, fn)

    return {"wings": 6, "legs": len(leg_defs), "head": int(has_head), "tail": int(has_tail)}


# ---------------------------------------------------------------------------
# Family 2: ARTHROPODS (7 pets)
# ---------------------------------------------------------------------------

def rig_arthropod_hex(
    pid: str,
    rig: RigBuilder,
    pts: np.ndarray,
    adj: List[List[int]],
    leg_z: float,
    leg_x: float,
    has_claws: bool = False,
    claw_y_max: float = -0.14,
    claw_x_min: float = 0.13,
    claw_z_max: float = 0.34,
    has_stinger: bool = False,
    has_abdomen: bool = False,
    is_crab: bool = False,
) -> Dict[str, int]:
    body_z = float(np.median(pts[:, 2]))
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, max(0.08, body_z * 0.4)), None)
    rig.add_bone("Body", (0.0, 0.0, body_z), (0.0, -0.05, body_z + 0.10), "Root")

    # Head
    head_y = -0.18 if not is_crab else -0.14
    head_mask = (pts[:, 1] < head_y) & (pts[:, 2] >= leg_z)
    has_head = int(head_mask.sum()) >= 25 and not is_crab
    if has_head:
        hc = pts[head_mask].mean(axis=0)
        rig.add_bone("Head", (0.0, head_y + 0.04, float(hc[2])), (0.0, float(pts[head_mask, 1].min()), float(hc[2])), "Body")

    # Abdomen
    abd_mask = (pts[:, 1] > 0.12) & (pts[:, 2] >= leg_z)
    if has_abdomen and int(abd_mask.sum()) >= 30:
        ac = pts[abd_mask].mean(axis=0)
        rig.add_bone("Abdomen", (0.0, 0.10, float(ac[2])), (0.0, float(pts[abd_mask, 1].max()), float(ac[2])), "Body")
    else:
        has_abdomen = False

    # Stinger tail (4 bones arcing over back for scorpion)
    tail_nodes: List[Tuple[str, np.ndarray]] = []
    if has_stinger:
        tmask = (pts[:, 1] > 0.05) & (pts[:, 2] > 0.24)
        tp = pts[tmask]
        if len(tp) >= 40:
            # Order along arc angle around center (y=0.08, z=0.42)
            # Base (low z, +y) -> tip (high z, fwd)
            # Split into 4 quantiles along z
            qs = np.quantile(tp[:, 2], [0.0, 0.25, 0.50, 0.75, 1.0])
            centers = []
            for k in range(4):
                sl = tp[(tp[:, 2] >= qs[k]) & (tp[:, 2] <= qs[k + 1] + 1e-6)]
                centers.append(sl.mean(axis=0))
            tip = tp[tp[:, 2] >= np.percentile(tp[:, 2], 95)].mean(axis=0)
            pts_chain = centers + [tip]
            for k in range(4):
                bname = f"Tail_{k+1}"
                parent = "Body" if k == 0 else f"Tail_{k}"
                rig.add_bone(bname, pts_chain[k], pts_chain[k + 1], parent, k > 0)
                tail_nodes.append((bname, pts_chain[k]))

    # Claws (front pincers for crab/scorpion)
    claw_info: List[Tuple[str, str, int, np.ndarray, np.ndarray]] = []
    if has_claws:
        for side, sfx in [(-1, "L"), (1, "R")]:
            cmask = ((pts[:, 0] * side) > claw_x_min) & (pts[:, 1] < claw_y_max) & (pts[:, 2] < claw_z_max)
            cp = pts[cmask]
            if len(cp) >= 25:
                root = cp[np.abs(cp[:, 0]) <= np.percentile(np.abs(cp[:, 0]), 30)].mean(axis=0)
                mid = cp.mean(axis=0)
                tip = cp[cp[:, 1] <= np.percentile(cp[:, 1], 15)].mean(axis=0)
                b1, b2 = f"Claw_{sfx}_1", f"Claw_{sfx}_2"
                rig.add_bone(b1, root, mid, "Body", False)
                rig.add_bone(b2, mid, tip, b1, True)
                claw_info.append((b1, b2, side, root, tip))

    # Cluster walking legs strictly from connected components below leg_z
    lmask = (pts[:, 2] < leg_z) & (np.abs(pts[:, 0]) > leg_x)
    if has_claws:
        lmask = lmask & ~((pts[:, 1] < claw_y_max) & (np.abs(pts[:, 0]) > claw_x_min) & (pts[:, 2] < claw_z_max))
    comps = connected_components(adj, lmask, min_size=20)
    # Pair into left/right sorted front-to-back (ascending Y)
    left_legs = sorted([c for c in comps if pts[c, 0].mean() < 0], key=lambda c: pts[c, 1].mean())
    right_legs = sorted([c for c in comps if pts[c, 0].mean() > 0], key=lambda c: pts[c, 1].mean())
    # If crab or beetle had extra tiny clusters, keep up to 4 per side closest to largest
    if len(left_legs) > 3:
        left_legs = sorted(sorted(left_legs, key=len, reverse=True)[:3], key=lambda c: pts[c, 1].mean())
    if len(right_legs) > 3:
        right_legs = sorted(sorted(right_legs, key=len, reverse=True)[:3], key=lambda c: pts[c, 1].mean())

    leg_records: List[Tuple[str, int, int, np.ndarray, np.ndarray]] = []  # (name, side, idx, root, foot)
    for side, sfx, lst in [(-1, "L", left_legs), (1, "R", right_legs)]:
        for idx, comp in enumerate(lst):
            lp = pts[comp]
            foot = lp[lp[:, 2] <= np.percentile(lp[:, 2], 25)].mean(axis=0)
            root = lp[np.abs(lp[:, 0]) <= np.percentile(np.abs(lp[:, 0]), 25)].mean(axis=0)
            root[2] = max(root[2], leg_z * 0.85)
            bname = f"Leg_{sfx}_{idx+1}"
            rig.add_bone(bname, root, foot, "Body", False)
            leg_records.append((bname, side, idx, root, foot))

    rig.finalize_armature()

    # Weights
    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    leg_centers = [pts[c].mean(axis=0) for c in (left_legs + right_legs)]
    leg_names_all = [r[0] for r in leg_records]
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        ax = abs(x)
        w: Dict[str, float] = {}
        reg = 0

        if has_stinger and tail_nodes and y > 0.04 and z > 0.22:
            wt = smoothstep(0.22, 0.30, z) * smoothstep(0.04, 0.12, y)
            if wt > 0.01:
                # Assign to nearest tail bone along arc
                dists = [float(np.linalg.norm(pts[i] - c)) for _, c in tail_nodes]
                bi = int(np.argmin(dists))
                add_w(w, tail_nodes[bi][0], wt)
                if bi + 1 < len(tail_nodes):
                    add_w(w, tail_nodes[bi + 1][0], 0.25 * wt)
                add_w(w, "Body", 1.0 - wt)
                weights.append(w)
                regions.append(30 + bi)
                continue

        if claw_info and y < claw_y_max + 0.04 and ax > claw_x_min - 0.03 and z < claw_z_max + 0.03:
            side = 1 if x >= 0 else -1
            match = [c for c in claw_info if c[2] == side]
            if match:
                b1, b2, _, root, tip = match[0]
                wc = smoothstep(claw_x_min - 0.03, claw_x_min + 0.04, ax) * (1.0 - smoothstep(claw_y_max, claw_y_max + 0.05, y))
                if wc > 0.01:
                    t = clamp01((float(root[1]) - y) / max(1e-4, float(root[1] - tip[1])))
                    add_w(w, b1, wc * (1.0 - smoothstep(0.35, 0.70, t)))
                    add_w(w, b2, wc * smoothstep(0.35, 0.70, t))
                    add_w(w, "Body", 1.0 - wc)
                    weights.append(w)
                    regions.append(20 if side < 0 else 21)
                    continue

        if leg_records and z < leg_z + 0.05 and ax > leg_x - 0.04:
            wl = (1.0 - smoothstep(leg_z - 0.02, leg_z + 0.05, z)) * smoothstep(leg_x - 0.04, leg_x + 0.04, ax)
            if wl > 0.01:
                side = 1 if x >= 0 else -1
                cands = [(k, r) for k, r in enumerate(leg_records) if r[1] == side]
                if cands:
                    best_k, best_r = min(cands, key=lambda kr: abs(y - float(kr[1][3][1])) + abs(y - float(kr[1][4][1])))
                    add_w(w, best_r[0], wl)
                    add_w(w, "Body", 1.0 - wl)
                    weights.append(w)
                    regions.append(40 + best_k)
                    continue

        if has_head and y < head_y + 0.04 and z >= leg_z:
            wh = 1.0 - smoothstep(head_y - 0.05, head_y + 0.04, y)
            if wh > 0.01:
                add_w(w, "Head", wh)
                add_w(w, "Body", 1.0 - wh)
                weights.append(w)
                regions.append(1)
                continue

        if has_abdomen and y > 0.08 and z >= leg_z:
            wa = smoothstep(0.08, 0.18, y)
            if wa > 0.01:
                add_w(w, "Abdomen", wa)
                add_w(w, "Body", 1.0 - wa)
                weights.append(w)
                regions.append(2)
                continue

        add_w(w, "Body", 1.0)
        weights.append(w)
        regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.25, fallback_bone="Body")
    rig.apply_weights(weights)

    def leg_phase_sign(side: int, idx: int) -> float:
        # Alternating tripod gait: L0+R1+L2 vs R0+L1+R2
        return 1.0 if ((idx + (0 if side < 0 else 1)) % 2 == 0) else -1.0

    def pose_idle(phase: float, t: float):
        out: Dict = {}
        bob = 0.012 * math.sin(phase * 2.0)
        sway_x = 0.012 * math.sin(phase) if is_crab else 0.0
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(2.5) * math.sin(phase * 2.0), rz=math.radians(3.0) * math.sin(phase)),
            rig.local_vec("Body", (sway_x, 0.0, bob)),
            rig.local_scale("Body", (1.0 + 0.018 * math.sin(phase * 2.0), 1.0 + 0.012 * math.sin(phase * 2.0), 1.0 - 0.014 * math.sin(phase * 2.0))),
        )
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(5.0) * math.sin(phase), rz=math.radians(6.0) * math.sin(phase - 0.5)), None, None)
        if has_abdomen:
            out["Abdomen"] = (add_euler_q(rig, "Abdomen", rx=math.radians(5.0) * math.sin(phase * 2.0 - 0.4)), None, None)
        for k, (tb, _) in enumerate(tail_nodes):
            out[tb] = (add_euler_q(rig, tb, rx=math.radians(7.0) * math.sin(phase * 2.0 - k * 0.45), rz=math.radians(5.0) * math.sin(phase - k * 0.4)), None, None)
        for b1, b2, side, _, _ in claw_info:
            out[b1] = (add_euler_q(rig, b1, rx=math.radians(6.0) * math.sin(phase * 2.0), rz=side * math.radians(8.0) * math.sin(phase)), None, None)
            out[b2] = (add_euler_q(rig, b2, rz=side * math.radians(10.0) * math.sin(phase * 2.0 - 0.4)), None, None)
        for bname, side, idx, _, _ in leg_records:
            out[bname] = (add_euler_q(rig, bname, ry=side * math.radians(3.5) * math.sin(phase * 2.0 + idx * 0.6)), None, None)
        return out

    def pose_walk(phase: float, t: float):
        out: Dict = {}
        ph = phase * 2.0
        if is_crab:
            out["Body"] = (
                add_euler_q(rig, "Body", ry=math.radians(6.0) * math.sin(ph), rz=math.radians(5.0) * math.sin(phase)),
                rig.local_vec("Body", (0.045 * math.sin(phase), 0.0, 0.022 * abs(math.sin(ph)) - 0.01)),
                None,
            )
        else:
            out["Body"] = (
                add_euler_q(rig, "Body", rx=math.radians(4.5) * math.sin(ph), ry=math.radians(5.0) * math.sin(phase)),
                rig.local_vec("Body", (0.0, 0.0, 0.022 * math.sin(ph))),
                None,
            )
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rz=math.radians(8.0) * math.sin(phase - 0.4)), None, None)
        if has_abdomen:
            out["Abdomen"] = (add_euler_q(rig, "Abdomen", rx=math.radians(6.0) * math.sin(ph - 0.5), rz=math.radians(7.0) * math.sin(phase)), None, None)
        for k, (tb, _) in enumerate(tail_nodes):
            out[tb] = (add_euler_q(rig, tb, rx=math.radians(10.0) * math.sin(ph - k * 0.5), rz=math.radians(10.0) * math.sin(phase - k * 0.4)), None, None)
        for b1, b2, side, _, _ in claw_info:
            out[b1] = (add_euler_q(rig, b1, rx=math.radians(-8.0) * math.sin(phase * 2.0), rz=side * math.radians(12.0) * math.sin(phase)), None, None)
            out[b2] = (add_euler_q(rig, b2, rz=side * math.radians(14.0) * math.sin(ph - 0.3)), None, None)
        for bname, side, idx, _, _ in leg_records:
            ps = leg_phase_sign(side, idx)
            if is_crab:
                out[bname] = (add_euler_q(rig, bname, ry=side * math.radians(18.0) * math.sin(ph) * ps, rz=math.radians(10.0) * math.cos(ph) * ps), None, None)
            else:
                out[bname] = (add_euler_q(rig, bname, rx=math.radians(20.0) * math.sin(ph) * ps, ry=side * math.radians(11.0) * max(0.0, math.cos(ph) * ps)), None, None)
        return out

    def pose_run(phase: float, t: float):
        out: Dict = {}
        ph = phase * 3.0
        if is_crab:
            out["Body"] = (
                add_euler_q(rig, "Body", ry=math.radians(9.0) * math.sin(ph), rz=math.radians(8.0) * math.sin(phase)),
                rig.local_vec("Body", (0.068 * math.sin(phase), 0.0, 0.028 * math.sin(ph))),
                None,
            )
        else:
            out["Body"] = (
                add_euler_q(rig, "Body", rx=math.radians(7.0) * math.sin(ph), ry=math.radians(7.0) * math.sin(phase)),
                rig.local_vec("Body", (0.0, 0.0, 0.032 * math.sin(ph))),
                None,
            )
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rz=math.radians(10.0) * math.sin(phase - 0.3)), None, None)
        if has_abdomen:
            out["Abdomen"] = (add_euler_q(rig, "Abdomen", rx=math.radians(9.0) * math.sin(ph - 0.4), rz=math.radians(10.0) * math.sin(phase)), None, None)
        for k, (tb, _) in enumerate(tail_nodes):
            out[tb] = (add_euler_q(rig, tb, rx=math.radians(-10.0) + math.radians(12.0) * math.sin(ph - k * 0.45)), None, None)
        for b1, b2, side, _, _ in claw_info:
            out[b1] = (add_euler_q(rig, b1, rz=side * math.radians(18.0) * math.sin(ph)), None, None)
            out[b2] = (add_euler_q(rig, b2, rz=side * math.radians(20.0) * math.sin(ph - 0.3)), None, None)
        for bname, side, idx, _, _ in leg_records:
            ps = leg_phase_sign(side, idx)
            if is_crab:
                out[bname] = (add_euler_q(rig, bname, ry=side * math.radians(26.0) * math.sin(ph) * ps, rz=math.radians(14.0) * math.cos(ph) * ps), None, None)
            else:
                out[bname] = (add_euler_q(rig, bname, rx=math.radians(28.0) * math.sin(ph) * ps, ry=side * math.radians(16.0) * max(0.0, math.cos(ph) * ps)), None, None)
        return out

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.38)
        out: Dict = {}
        hop = 0.065 * env
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(-14.0) * env),
            rig.local_vec("Body", (0.0, 0.0, hop)),
            None,
        )
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(-12.0) * env, rz=math.radians(14.0) * math.sin(t * math.pi * 2.0) * env), None, None)
        if has_abdomen:
            out["Abdomen"] = (add_euler_q(rig, "Abdomen", rx=math.radians(16.0) * env), None, None)
        # Scorpion stinger overhead strike forward (-Y -> -X rotation)
        for k, (tb, _) in enumerate(tail_nodes):
            strike = -math.radians(17.0 + k * 4.0) * env * math.sin(min(1.0, t / 0.7) * math.pi)
            out[tb] = (add_euler_q(rig, tb, rx=strike), None, None)
        # Snapping pincers
        for b1, b2, side, _, _ in claw_info:
            snap = math.sin(t * math.pi * 4.0)
            out[b1] = (add_euler_q(rig, b1, rx=math.radians(-22.0) * env, rz=-side * math.radians(18.0) * env), None, None)
            out[b2] = (add_euler_q(rig, b2, rz=side * math.radians(28.0) * snap * env), None, None)
        for bname, side, idx, _, _ in leg_records:
            out[bname] = (add_euler_q(rig, bname, ry=side * math.radians(18.0) * env), None, None)
        return out

    for cname, f0, f1, is_loop in CLIP_SPECS:
        fn = {"Idle": pose_idle, "Walk": pose_walk, "Run": pose_run, "Action": pose_action}[cname]
        bake_clip_action(rig, cname, f0, f1, is_loop, fn)

    return {"legs": len(leg_records), "claws": len(claw_info), "tail": len(tail_nodes)}


def rig_mantis(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.14), None)
    rig.add_bone("Body", (0.0, 0.04, 0.42), (0.0, -0.02, 0.62), "Root")
    rig.add_bone("Head", (0.0, -0.08, 0.74), (0.0, -0.14, 0.96), "Body")
    rig.add_bone("Abdomen", (0.0, 0.08, 0.42), (0.0, 0.42, 0.18), "Body")

    # 2 raptorial scythe arms (y < -0.08, z in [0.30, 0.85])
    for side, sfx in [(-1, "L"), (1, "R")]:
        rig.add_bone(f"Arm_{sfx}_1", (side * 0.06, -0.06, 0.66), (side * 0.11, -0.22, 0.56), "Body", False)
        rig.add_bone(f"Arm_{sfx}_2", (side * 0.11, -0.22, 0.56), (side * 0.12, -0.34, 0.36), f"Arm_{sfx}_1", True)

    # 4 tall walking legs via connected components
    lmask = (pts[:, 2] < 0.32) & (np.abs(pts[:, 0]) > 0.10)
    comps = sorted(connected_components(adj, lmask, min_size=50), key=len, reverse=True)[:4]
    leg_records = []
    for comp in comps:
        lp = pts[comp]
        side = -1 if lp[:, 0].mean() < 0 else 1
        sfx = "L" if side < 0 else "R"
        fb = "F" if lp[:, 1].mean() < 0 else "R"
        bname = f"Leg_{fb}{sfx}"
        root = lp[lp[:, 2] >= np.percentile(lp[:, 2], 80)].mean(axis=0)
        foot = lp[lp[:, 2] <= np.percentile(lp[:, 2], 20)].mean(axis=0)
        rig.add_bone(bname, root, foot, "Body", False)
        leg_records.append((bname, side, 0 if fb == "F" else 1, lp.mean(axis=0)))

    rig.finalize_armature()

    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        w: Dict[str, float] = {}
        if z >= 0.72 and y < 0.02:
            wh = smoothstep(0.70, 0.78, z)
            add_w(w, "Head", wh)
            add_w(w, "Body", 1.0 - wh)
            weights.append(w); regions.append(1); continue
        if y < -0.09 and z >= 0.30 and z < 0.80:
            side = 1 if x >= 0 else -1
            sfx = "R" if side > 0 else "L"
            wa = smoothstep(-0.09, -0.15, y)
            if y < -0.22 or z < 0.48:
                add_w(w, f"Arm_{sfx}_2", wa * 0.75)
                add_w(w, f"Arm_{sfx}_1", wa * 0.25)
            else:
                add_w(w, f"Arm_{sfx}_1", wa)
            add_w(w, "Body", 1.0 - wa)
            weights.append(w); regions.append(10 if side < 0 else 11); continue
        if z < 0.38 and abs(x) > 0.08:
            side = 1 if x >= 0 else -1
            cands = [r for r in leg_records if r[1] == side]
            if cands:
                best = min(cands, key=lambda r: abs(y - float(r[3][1])))
                wl = (1.0 - smoothstep(0.30, 0.38, z)) * smoothstep(0.08, 0.14, abs(x))
                add_w(w, best[0], wl)
                add_w(w, "Body", 1.0 - wl)
                weights.append(w); regions.append(20 + (0 if side < 0 else 2) + best[2]); continue
        if y > 0.09 and z < 0.56:
            wb = smoothstep(0.09, 0.18, y)
            add_w(w, "Abdomen", wb)
            add_w(w, "Body", 1.0 - wb)
            weights.append(w); regions.append(2); continue
        add_w(w, "Body", 1.0)
        weights.append(w); regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.25, fallback_bone="Body")
    rig.apply_weights(weights)

    def pose_idle(phase: float, t: float):
        out: Dict = {}
        out["Body"] = (
            add_euler_q(rig, "Body", ry=math.radians(5.0) * math.sin(phase), rz=math.radians(6.0) * math.sin(phase)),
            rig.local_vec("Body", (0.018 * math.sin(phase), 0.0, 0.014 * math.sin(phase * 2.0))),
            None,
        )
        out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(6.0) * math.sin(phase * 2.0), rz=math.radians(-10.0) * math.sin(phase)), None, None)
        out["Abdomen"] = (add_euler_q(rig, "Abdomen", rx=math.radians(7.0) * math.sin(phase * 2.0 - 0.5)), None, None)
        for side, sfx in [(-1, "L"), (1, "R")]:
            out[f"Arm_{sfx}_1"] = (add_euler_q(rig, f"Arm_{sfx}_1", rx=math.radians(8.0) * math.sin(phase * 2.0), rz=side * math.radians(6.0) * math.sin(phase)), None, None)
            out[f"Arm_{sfx}_2"] = (add_euler_q(rig, f"Arm_{sfx}_2", rx=math.radians(10.0) * math.sin(phase * 2.0 - 0.4)), None, None)
        for bname, side, idx, _ in leg_records:
            out[bname] = (add_euler_q(rig, bname, ry=side * math.radians(3.0) * math.sin(phase + idx)), None, None)
        return out

    def pose_walk(phase: float, t: float):
        out: Dict = {}
        ph = phase * 2.0
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(-5.0) + math.radians(4.0) * math.sin(ph), ry=math.radians(6.0) * math.sin(phase)),
            rig.local_vec("Body", (0.0, 0.0, 0.025 * math.sin(ph))),
            None,
        )
        out["Head"] = (add_euler_q(rig, "Head", rz=math.radians(10.0) * math.sin(phase)), None, None)
        out["Abdomen"] = (add_euler_q(rig, "Abdomen", rx=math.radians(8.0) * math.sin(ph - 0.5), rz=math.radians(8.0) * math.sin(phase)), None, None)
        for side, sfx in [(-1, "L"), (1, "R")]:
            out[f"Arm_{sfx}_1"] = (add_euler_q(rig, f"Arm_{sfx}_1", rx=math.radians(14.0) * math.sin(ph + side * 0.5)), None, None)
            out[f"Arm_{sfx}_2"] = (add_euler_q(rig, f"Arm_{sfx}_2", rx=math.radians(12.0) * math.sin(ph - 0.3)), None, None)
        for bname, side, idx, _ in leg_records:
            ps = 1.0 if ((idx + (0 if side < 0 else 1)) % 2 == 0) else -1.0
            out[bname] = (add_euler_q(rig, bname, rx=math.radians(22.0) * math.sin(ph) * ps), None, None)
        return out

    def pose_run(phase: float, t: float):
        out: Dict = {}
        ph = phase * 3.0
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(-10.0) + math.radians(6.0) * math.sin(ph), ry=math.radians(8.0) * math.sin(phase)),
            rig.local_vec("Body", (0.0, 0.0, 0.036 * math.sin(ph))),
            None,
        )
        out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(8.0)), None, None)
        out["Abdomen"] = (add_euler_q(rig, "Abdomen", rx=math.radians(12.0) * math.sin(ph - 0.5)), None, None)
        for side, sfx in [(-1, "L"), (1, "R")]:
            out[f"Arm_{sfx}_1"] = (add_euler_q(rig, f"Arm_{sfx}_1", rx=math.radians(20.0) * math.sin(ph)), None, None)
            out[f"Arm_{sfx}_2"] = (add_euler_q(rig, f"Arm_{sfx}_2", rx=math.radians(16.0) * math.sin(ph - 0.3)), None, None)
        for bname, side, idx, _ in leg_records:
            ps = 1.0 if ((idx + (0 if side < 0 else 1)) % 2 == 0) else -1.0
            out[bname] = (add_euler_q(rig, bname, rx=math.radians(30.0) * math.sin(ph) * ps), None, None)
        return out

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.35)
        slash = math.sin(min(1.0, t / 0.7) * math.pi * 2.0) * env
        out: Dict = {}
        out["Body"] = (add_euler_q(rig, "Body", rx=math.radians(-16.0) * env), rig.local_vec("Body", (0.0, 0.0, 0.055 * env)), None)
        out["Head"] = (add_euler_q(rig, "Head", rx=math.radians(-10.0) * env, rz=math.radians(18.0) * math.sin(t * math.pi * 2.0) * env), None, None)
        out["Abdomen"] = (add_euler_q(rig, "Abdomen", rx=math.radians(14.0) * env), None, None)
        for side, sfx in [(-1, "L"), (1, "R")]:
            out[f"Arm_{sfx}_1"] = (add_euler_q(rig, f"Arm_{sfx}_1", rx=math.radians(-38.0) * env + math.radians(18.0) * slash, rz=-side * math.radians(16.0) * env), None, None)
            out[f"Arm_{sfx}_2"] = (add_euler_q(rig, f"Arm_{sfx}_2", rx=math.radians(-26.0) * env - math.radians(24.0) * slash), None, None)
        for bname, side, idx, _ in leg_records:
            out[bname] = (add_euler_q(rig, bname, rx=math.radians(14.0) * env), None, None)
        return out

    for cname, f0, f1, is_loop in CLIP_SPECS:
        fn = {"Idle": pose_idle, "Walk": pose_walk, "Run": pose_run, "Action": pose_action}[cname]
        bake_clip_action(rig, cname, f0, f1, is_loop, fn)

    return {"legs": len(leg_records), "arms": 4}


def rig_centipede(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    ymin, ymax = float(pts[:, 1].min()), float(pts[:, 1].max())
    zmid = float(np.median(pts[:, 2]))
    n_seg = 7
    ys = np.linspace(ymin, ymax, n_seg + 1)
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.08), None)
    # Build spine from front (index 0, -Y) to back (index 6, +Y) anchored at center seg 3
    seg_centers = [(0.0, float((ys[k] + ys[k + 1]) * 0.5), zmid) for k in range(n_seg)]
    for k in range(n_seg):
        parent = "Root" if k == 0 else f"Spine_{k}"
        rig.add_bone(f"Spine_{k+1}", (0.0, float(ys[k]), zmid), (0.0, float(ys[k + 1]), zmid), parent, k > 0)

    lmask = (pts[:, 2] < 0.13) & (np.abs(pts[:, 0]) > 0.10)
    comps = connected_components(adj, lmask, min_size=15)
    left_legs = sorted([c for c in comps if pts[c, 0].mean() < 0], key=lambda c: pts[c, 1].mean())
    right_legs = sorted([c for c in comps if pts[c, 0].mean() > 0], key=lambda c: pts[c, 1].mean())
    leg_records = []
    for side, sfx, lst in [(-1, "L", left_legs), (1, "R", right_legs)]:
        for idx, comp in enumerate(lst):
            lp = pts[comp]
            cy = float(lp[:, 1].mean())
            seg_i = int(np.clip(np.searchsorted(ys, cy) - 1, 0, n_seg - 1))
            root = lp[np.abs(lp[:, 0]) <= np.percentile(np.abs(lp[:, 0]), 25)].mean(axis=0)
            tip = lp[np.abs(lp[:, 0]) >= np.percentile(np.abs(lp[:, 0]), 80)].mean(axis=0)
            bname = f"Leg_{sfx}_{idx+1}"
            rig.add_bone(bname, root, tip, f"Spine_{seg_i+1}", False)
            leg_records.append((bname, side, idx, seg_i, cy))

    rig.finalize_armature()

    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        ax = abs(x)
        w: Dict[str, float] = {}
        t_pos = clamp01((y - ymin) / max(1e-4, ymax - ymin)) * (n_seg - 1)
        si = int(min(n_seg - 2, max(0, math.floor(t_pos))))
        sf = t_pos - si
        if z < 0.14 and ax > 0.09:
            side = 1 if x >= 0 else -1
            cands = [r for r in leg_records if r[1] == side]
            if cands:
                best = min(cands, key=lambda r: abs(y - r[4]))
                wl = (1.0 - smoothstep(0.10, 0.14, z)) * smoothstep(0.09, 0.13, ax)
                add_w(w, best[0], wl)
                add_w(w, f"Spine_{best[3]+1}", 1.0 - wl)
                weights.append(w); regions.append(20 + best[2] + (0 if side < 0 else 10)); continue
        add_w(w, f"Spine_{si+1}", 1.0 - sf)
        add_w(w, f"Spine_{si+2}", sf)
        weights.append(w); regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.25, fallback_bone="Spine_4")
    rig.apply_weights(weights)

    def pose_idle(phase: float, t: float):
        out: Dict = {}
        for k in range(n_seg):
            out[f"Spine_{k+1}"] = (
                add_euler_q(rig, f"Spine_{k+1}", rx=math.radians(2.5) * math.sin(phase - k * 0.6), rz=math.radians(5.5) * math.sin(phase - k * 0.7)),
                rig.local_vec(f"Spine_{k+1}", (0.0, 0.0, 0.012 * math.sin(phase))) if k == 0 else None,
                None,
            )
        for bname, side, idx, _, _ in leg_records:
            out[bname] = (add_euler_q(rig, bname, rz=side * math.radians(6.0) * math.sin(phase * 2.0 - idx * 0.7)), None, None)
        return out

    def pose_walk(phase: float, t: float):
        out: Dict = {}
        ph = phase * 2.0
        for k in range(n_seg):
            out[f"Spine_{k+1}"] = (
                add_euler_q(rig, f"Spine_{k+1}", rx=math.radians(3.0) * math.sin(ph - k * 0.7), rz=math.radians(12.0) * math.sin(phase - k * 0.85)),
                rig.local_vec(f"Spine_{k+1}", (0.0, 0.0, 0.018 * math.sin(ph))) if k == 0 else None,
                None,
            )
        for bname, side, idx, _, _ in leg_records:
            out[bname] = (add_euler_q(rig, bname, rz=side * math.radians(22.0) * math.sin(ph - idx * 0.85), ry=side * math.radians(14.0) * math.cos(ph - idx * 0.85)), None, None)
        return out

    def pose_run(phase: float, t: float):
        out: Dict = {}
        ph = phase * 3.0
        for k in range(n_seg):
            out[f"Spine_{k+1}"] = (
                add_euler_q(rig, f"Spine_{k+1}", rx=math.radians(5.0) * math.sin(ph - k * 0.7), rz=math.radians(18.0) * math.sin(ph * 0.6667 - k * 0.9)),
                rig.local_vec(f"Spine_{k+1}", (0.0, 0.0, 0.025 * math.sin(ph))) if k == 0 else None,
                None,
            )
        for bname, side, idx, _, _ in leg_records:
            out[bname] = (add_euler_q(rig, bname, rz=side * math.radians(30.0) * math.sin(ph - idx * 0.9), ry=side * math.radians(18.0) * math.cos(ph - idx * 0.9)), None, None)
        return out

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.40)
        out: Dict = {}
        for k in range(n_seg):
            # Front rears up!
            rear = -math.radians(22.0) * env if k == 0 else (math.radians(6.0) * env if k == 1 else math.radians(14.0) * math.sin(t * math.pi * 3.0 - k * 0.6) * env)
            out[f"Spine_{k+1}"] = (
                add_euler_q(rig, f"Spine_{k+1}", rx=rear, rz=math.radians(20.0) * math.sin(t * math.pi * 2.0 - k * 0.65) * env),
                rig.local_vec(f"Spine_{k+1}", (0.0, 0.0, 0.08 * env)) if k == 0 else None,
                None,
            )
        for bname, side, idx, _, _ in leg_records:
            out[bname] = (add_euler_q(rig, bname, ry=side * math.radians(24.0) * env), None, None)
        return out

    for cname, f0, f1, is_loop in CLIP_SPECS:
        fn = {"Idle": pose_idle, "Walk": pose_walk, "Run": pose_run, "Action": pose_action}[cname]
        bake_clip_action(rig, cname, f0, f1, is_loop, fn)

    return {"spine": n_seg, "legs": len(leg_records)}


# ---------------------------------------------------------------------------
# Family 3: HOVER / AQUATIC / RELICS (6 pets)
# ---------------------------------------------------------------------------

def rig_jellyfish(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]], bell_z: float) -> Dict[str, int]:
    top_z = float(pts[:, 2].max())
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.14), None)
    rig.add_bone("Bell", (0.0, 0.0, bell_z), (0.0, 0.0, top_z - 0.06), "Root")

    tmask = pts[:, 2] < bell_z - 0.03
    comps = connected_components(adj, tmask, min_size=18)
    comps.sort(key=lambda c: math.atan2(float(pts[c, 1].mean()), float(pts[c, 0].mean())))
    # Create 2-bone chain per tentacle (or 3 for 4-tentacle boia_neblina)
    n_seg = 3 if len(comps) <= 4 else 2
    tents = []
    for ti, comp in enumerate(comps):
        tp = pts[comp]
        z_hi = float(tp[:, 2].max())
        z_lo = float(tp[:, 2].min())
        zs = np.linspace(z_hi, z_lo, n_seg + 1)
        ctrs = []
        for k in range(n_seg + 1):
            m = np.abs(tp[:, 2] - zs[k]) <= 0.06
            ctrs.append(tp[m].mean(axis=0) if np.any(m) else np.array([tp[:, 0].mean(), tp[:, 1].mean(), zs[k]]))
        bnames = []
        for k in range(n_seg):
            bname = f"Tent_{ti}_{k+1}"
            parent = "Bell" if k == 0 else f"Tent_{ti}_{k}"
            rig.add_bone(bname, ctrs[k], ctrs[k + 1], parent, k > 0)
            bnames.append(bname)
        ang = math.atan2(float(tp[:, 1].mean()), float(tp[:, 0].mean()))
        tents.append((bnames, set(comp), z_hi, z_lo, ang))

    rig.finalize_armature()

    v_to_tent: Dict[int, int] = {}
    for ti, (_, cset, _, _, _) in enumerate(tents):
        for vi in cset:
            v_to_tent[vi] = ti

    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        w: Dict[str, float] = {}
        if i in v_to_tent:
            ti = v_to_tent[i]
            bnames, _, z_hi, z_lo, _ = tents[ti]
            t = clamp01((z_hi - z) / max(1e-4, z_hi - z_lo))
            if n_seg == 3:
                w1 = 1.0 - smoothstep(0.22, 0.45, t)
                w2 = smoothstep(0.20, 0.42, t) * (1.0 - smoothstep(0.58, 0.80, t))
                w3 = smoothstep(0.55, 0.78, t)
                add_w(w, bnames[0], w1)
                add_w(w, bnames[1], w2)
                add_w(w, bnames[2], w3)
            else:
                w1 = 1.0 - smoothstep(0.35, 0.65, t)
                w2 = smoothstep(0.35, 0.65, t)
                add_w(w, bnames[0], w1)
                add_w(w, bnames[1], w2)
            # Smooth tie at bell rim
            if z > bell_z - 0.09:
                wb = smoothstep(bell_z - 0.09, bell_z - 0.03, z)
                for k in list(w.keys()):
                    w[k] *= (1.0 - wb)
                add_w(w, "Bell", wb)
            weights.append(w); regions.append(10 + ti); continue
        add_w(w, "Bell", 1.0)
        weights.append(w); regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.25, fallback_bone="Bell")
    rig.apply_weights(weights)

    def pose_wave(phase: float, bell_sq: float, bob: float, amp_deg: float, freq: int, flare: float = 0.0):
        ph = phase * freq
        out: Dict = {}
        out["Bell"] = (
            add_euler_q(rig, "Bell", rx=math.radians(3.5) * math.sin(phase), ry=math.radians(3.0) * math.cos(phase)),
            rig.local_vec("Bell", (0.0, 0.0, bob * math.sin(ph))),
            rig.local_scale("Bell", (1.0 + bell_sq * math.sin(ph), 1.0 + bell_sq * math.sin(ph), 1.0 - bell_sq * 1.15 * math.sin(ph))),
        )
        for ti, (bnames, _, _, _, ang) in enumerate(tents):
            ax = -math.sin(ang)
            ay = math.cos(ang)
            p_off = ti * (2.0 * math.pi / max(1, len(tents)))
            for k, bname in enumerate(bnames):
                rad = math.radians(amp_deg * (0.75 + 0.45 * k)) * math.sin(ph + p_off - k * 0.75)
                flare_rad = math.radians(flare) * (1.0 if k == 0 else 0.5)
                out[bname] = (rig.local_quat(bname, (ax, ay, 0.0), rad + flare_rad), None, None)
        return out

    bake_clip_action(rig, "Idle", 0, 60, True, lambda ph, t: pose_wave(ph, 0.065, 0.032, 16.0, 2))
    bake_clip_action(rig, "Walk", 0, 36, True, lambda ph, t: pose_wave(ph, 0.095, 0.052, 24.0, 2))
    bake_clip_action(rig, "Run", 0, 24, True, lambda ph, t: pose_wave(ph, 0.125, 0.068, 30.0, 2))

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.40)
        return pose_wave(t * math.pi * 2.0, 0.14 * env, 0.08 * env, 26.0 * env, 2, flare=26.0 * env)

    bake_clip_action(rig, "Action", 0, 42, False, pose_action)
    return {"tents": len(tents), "seg": n_seg}


def rig_octopus(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.12), None)
    rig.add_bone("Bell", (0.0, 0.0, 0.36), (0.0, 0.06, 0.85), "Root")
    n_tents = 8
    # Detect 8 angular sectors around the octopus base (z < 0.30, r > 0.14)
    base_pts = pts[(pts[:, 2] < 0.30) & (np.hypot(pts[:, 0], pts[:, 1]) > 0.14)]
    angs = np.arctan2(base_pts[:, 1], base_pts[:, 0])
    # Sector centers evenly distributed at observed peaks (~20, 65, 115, 160, -155, -115, -65, -20)
    sec_degs = [18, 64, 116, 162, -156, -116, -64, -22]
    sec_rads = [math.radians(d) for d in sec_degs]
    t_info = []
    for ti, a0 in enumerate(sec_rads):
        da = np.abs(np.arctan2(np.sin(angs - a0), np.cos(angs - a0)))
        sub = base_pts[da < math.radians(22)]
        r_vals = np.hypot(sub[:, 0], sub[:, 1])
        r_min, r_max = 0.12, float(np.max(r_vals)) if len(sub) else 0.45
        p0 = (r_min * math.cos(a0), r_min * math.sin(a0), 0.24)
        p1 = ((r_min + 0.50 * (r_max - r_min)) * math.cos(a0), (r_min + 0.50 * (r_max - r_min)) * math.sin(a0), 0.11)
        p2 = (r_max * math.cos(a0), r_max * math.sin(a0), 0.03)
        b1, b2 = f"Tent_{ti}_1", f"Tent_{ti}_2"
        rig.add_bone(b1, p0, p1, "Bell", False)
        rig.add_bone(b2, p1, p2, b1, True)
        t_info.append((b1, b2, a0, r_min, r_max))

    rig.finalize_armature()

    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        r = math.hypot(x, y)
        w: Dict[str, float] = {}
        if z < 0.34 and r > 0.11:
            ang = math.atan2(y, x)
            ang_dists = sorted(
                ((abs(math.atan2(math.sin(ang - sec_rads[k]), math.cos(ang - sec_rads[k]))), k) for k in range(n_tents)),
                key=lambda tk: tk[0],
            )
            wt = (1.0 - smoothstep(0.20, 0.33, z)) * smoothstep(0.12, 0.20, r)
            d0, k0 = ang_dists[0]
            d1, k1 = ang_dists[1]
            # Smoothly blend across neighboring sectors when close to boundary
            s_blend = smoothstep(0.0, 0.22, d1 - d0)
            w_s0 = 0.5 + 0.5 * s_blend
            w_s1 = 1.0 - w_s0
            for sk, sw in ((k0, w_s0), (k1, w_s1)):
                if sw <= 0.02:
                    continue
                b1, b2, _, r_min, r_max = t_info[sk]
                tr = clamp01((r - r_min) / max(1e-4, r_max - r_min))
                add_w(w, b1, wt * sw * (1.0 - smoothstep(0.32, 0.68, tr)))
                add_w(w, b2, wt * sw * smoothstep(0.32, 0.68, tr))
            add_w(w, "Bell", 1.0 - wt)
            weights.append(w); regions.append(10 + k0); continue
        add_w(w, "Bell", 1.0)
        weights.append(w); regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.28, fallback_bone="Bell")
    rig.apply_weights(weights)

    def pose_octo(phase: float, sq: float, bob: float, amp: float, freq: int, lift: float = 0.0):
        ph = phase * freq
        out: Dict = {}
        out["Bell"] = (
            add_euler_q(rig, "Bell", rx=math.radians(4.5) * math.sin(phase), rz=math.radians(5.0) * math.cos(phase)),
            rig.local_vec("Bell", (0.0, 0.0, bob * math.sin(ph))),
            rig.local_scale("Bell", (1.0 + sq * math.sin(ph), 1.0 + sq * math.sin(ph), 1.0 - sq * 1.1 * math.sin(ph))),
        )
        for ti, (b1, b2, a0, _, _) in enumerate(t_info):
            ax = -math.sin(a0)
            ay = math.cos(a0)
            po = ti * 0.785
            r1 = math.radians(amp) * math.sin(ph + po) + math.radians(lift)
            r2 = math.radians(amp * 1.25) * math.sin(ph + po - 0.8) + math.radians(lift * 0.6)
            out[b1] = (rig.local_quat(b1, (ax, ay, 0.0), r1), None, None)
            out[b2] = (rig.local_quat(b2, (ax, ay, 0.0), r2), None, None)
        return out

    bake_clip_action(rig, "Idle", 0, 60, True, lambda ph, t: pose_octo(ph, 0.06, 0.03, 18.0, 2))
    bake_clip_action(rig, "Walk", 0, 36, True, lambda ph, t: pose_octo(ph, 0.085, 0.05, 28.0, 2))
    bake_clip_action(rig, "Run", 0, 24, True, lambda ph, t: pose_octo(ph, 0.11, 0.068, 36.0, 2))
    bake_clip_action(rig, "Action", 0, 42, False, lambda ph, t: pose_octo(t * math.pi * 2.0, 0.12 * action_env(t), 0.08 * action_env(t), 28.0 * action_env(t), 2, lift=26.0 * action_env(t)))
    return {"tents": n_tents}


def rig_slime(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.10), None)
    rig.add_bone("Body", (0.0, 0.0, 0.18), (0.0, 0.0, 0.56), "Root")
    rig.add_bone("Top", (0.0, 0.0, 0.56), (0.0, 0.0, 0.78), "Body", True)
    rig.add_bone("Sprout_L", (-0.04, 0.0, 0.74), (-0.18, 0.0, 0.96), "Top", False)
    rig.add_bone("Sprout_R", (0.04, 0.0, 0.74), (0.18, 0.0, 0.96), "Top", False)
    rig.finalize_armature()

    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        w: Dict[str, float] = {}
        if z > 0.72 and abs(x) > 0.02:
            ws = smoothstep(0.72, 0.79, z)
            sp = "Sprout_L" if x < 0 else "Sprout_R"
            add_w(w, sp, ws)
            add_w(w, "Top", 1.0 - ws)
            weights.append(w); regions.append(10 if x < 0 else 11); continue
        wt = smoothstep(0.42, 0.65, z)
        add_w(w, "Top", wt)
        add_w(w, "Body", 1.0 - wt)
        weights.append(w); regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.30, fallback_bone="Body")
    rig.apply_weights(weights)

    def pose_slime(phase: float, sq: float, hop: float, tilt_deg: float, sprout_deg: float, freq: int):
        ph = phase * freq
        out: Dict = {}
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(tilt_deg) * math.sin(ph)),
            rig.local_vec("Body", (0.0, 0.0, hop * abs(math.sin(ph * 0.5)) if hop > 0.03 else hop * math.sin(ph))),
            rig.local_scale("Body", (1.0 + sq * math.sin(ph), 1.0 + sq * math.sin(ph), 1.0 - sq * 1.3 * math.sin(ph))),
        )
        out["Top"] = (add_euler_q(rig, "Top", rx=math.radians(tilt_deg * 0.8) * math.sin(ph - 0.5), rz=math.radians(tilt_deg) * math.sin(phase)), None, None)
        for side, bn in [(-1, "Sprout_L"), (1, "Sprout_R")]:
            out[bn] = (add_euler_q(rig, bn, ry=-side * math.radians(sprout_deg) * math.sin(ph - 0.7), rx=math.radians(sprout_deg * 0.7) * math.cos(ph - 0.5)), None, None)
        return out

    bake_clip_action(rig, "Idle", 0, 60, True, lambda ph, t: pose_slime(ph, 0.065, 0.015, 3.5, 16.0, 2))
    bake_clip_action(rig, "Walk", 0, 36, True, lambda ph, t: pose_slime(ph, 0.11, 0.065, 7.0, 24.0, 2))
    bake_clip_action(rig, "Run", 0, 24, True, lambda ph, t: pose_slime(ph, 0.15, 0.095, 11.0, 32.0, 2))

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.42)
        out = pose_slime(t * math.pi * 2.0, 0.14 * env, 0.11 * env, 10.0 * env, 34.0 * env, 2)
        out["Body"] = (
            add_euler_q(rig, "Body", rz=math.radians(30.0) * math.sin(t * math.pi * 2.0) * env),
            rig.local_vec("Body", (0.0, 0.0, 0.11 * env)),
            rig.local_scale("Body", (1.0 - 0.12 * env + 0.18 * (1.0 - env) * math.sin(t * math.pi), 1.0 - 0.12 * env, 1.0 + 0.16 * env)),
        )
        return out

    bake_clip_action(rig, "Action", 0, 42, False, pose_action)
    return {"sprouts": 2}


def rig_cocoon(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.15), None)
    rig.add_bone("Body", (0.0, 0.0, 0.48), (0.0, 0.0, 0.72), "Root")
    rig.add_bone("Shell_L", (-0.16, 0.04, 0.56), (-0.40, 0.18, 0.86), "Body", False)
    rig.add_bone("Shell_R", (0.16, 0.04, 0.56), (0.40, 0.18, 0.86), "Body", False)
    rig.add_bone("Tail", (0.0, 0.24, 0.44), (0.0, 0.46, 0.30), "Body", False)
    rig.add_bone("Jaw_L", (-0.12, -0.18, 0.28), (-0.22, -0.34, 0.16), "Body", False)
    rig.add_bone("Jaw_R", (0.12, -0.18, 0.28), (0.22, -0.34, 0.16), "Body", False)
    rig.finalize_armature()

    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        w: Dict[str, float] = {}
        if z > 0.54 and abs(x) > 0.16:
            ws = smoothstep(0.16, 0.28, abs(x)) * smoothstep(0.54, 0.68, z)
            add_w(w, "Shell_L" if x < 0 else "Shell_R", ws)
            add_w(w, "Body", 1.0 - ws)
            weights.append(w); regions.append(10 if x < 0 else 11); continue
        if y < -0.14 and z < 0.38 and abs(x) > 0.08:
            wj = smoothstep(-0.14, -0.24, y) * (1.0 - smoothstep(0.30, 0.38, z))
            add_w(w, "Jaw_L" if x < 0 else "Jaw_R", wj)
            add_w(w, "Body", 1.0 - wj)
            weights.append(w); regions.append(20 if x < 0 else 21); continue
        if y > 0.22 and z < 0.55:
            wt = smoothstep(0.22, 0.34, y)
            add_w(w, "Tail", wt)
            add_w(w, "Body", 1.0 - wt)
            weights.append(w); regions.append(2); continue
        add_w(w, "Body", 1.0)
        weights.append(w); regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.25, fallback_bone="Body")
    rig.apply_weights(weights)

    def pose_cocoon(phase: float, sq: float, bob: float, plate_deg: float, jaw_deg: float, freq: int):
        ph = phase * freq
        out: Dict = {}
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(4.0) * math.sin(phase), rz=math.radians(4.0) * math.cos(phase)),
            rig.local_vec("Body", (0.0, 0.0, bob * math.sin(ph))),
            rig.local_scale("Body", (1.0 + sq * math.sin(ph), 1.0 + sq * 0.8 * math.sin(ph), 1.0 - sq * math.sin(ph))),
        )
        for side, bn in [(-1, "Shell_L"), (1, "Shell_R")]:
            out[bn] = (add_euler_q(rig, bn, ry=-side * math.radians(plate_deg) * (0.5 + 0.5 * math.sin(ph))), None, None)
        for side, bn in [(-1, "Jaw_L"), (1, "Jaw_R")]:
            out[bn] = (add_euler_q(rig, bn, rz=side * math.radians(jaw_deg) * math.sin(ph)), None, None)
        out["Tail"] = (add_euler_q(rig, "Tail", rx=math.radians(plate_deg * 0.7) * math.sin(ph - 0.5)), None, None)
        return out

    bake_clip_action(rig, "Idle", 0, 60, True, lambda ph, t: pose_cocoon(ph, 0.04, 0.025, 10.0, 12.0, 2))
    bake_clip_action(rig, "Walk", 0, 36, True, lambda ph, t: pose_cocoon(ph, 0.06, 0.045, 16.0, 18.0, 2))
    bake_clip_action(rig, "Run", 0, 24, True, lambda ph, t: pose_cocoon(ph, 0.08, 0.06, 22.0, 24.0, 2))
    bake_clip_action(rig, "Action", 0, 42, False, lambda ph, t: pose_cocoon(t * math.pi * 2.0, 0.09 * action_env(t), 0.08 * action_env(t), 28.0 * action_env(t), 28.0 * action_env(t), 2))
    return {"plates": 2, "jaws": 2}


def rig_probe(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.14), None)
    rig.add_bone("Body", (0.0, 0.0, 0.48), (0.0, 0.0, 0.80), "Root")
    rig.add_bone("Fin_L", (-0.28, -0.10, 0.30), (-0.48, -0.22, 0.04), "Body", False)
    rig.add_bone("Fin_R", (0.28, -0.10, 0.30), (0.48, -0.22, 0.04), "Body", False)
    rig.add_bone("Fin_B", (0.0, 0.24, 0.28), (0.0, 0.40, 0.04), "Body", False)
    rig.finalize_armature()

    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        w: Dict[str, float] = {}
        r = math.hypot(x, y)
        if z < 0.36 and r > 0.20:
            wf = (1.0 - smoothstep(0.28, 0.36, z)) * smoothstep(0.20, 0.28, r)
            if y > 0.14 and abs(x) < 0.16:
                add_w(w, "Fin_B", wf); reg = 12
            elif x < 0:
                add_w(w, "Fin_L", wf); reg = 10
            else:
                add_w(w, "Fin_R", wf); reg = 11
            add_w(w, "Body", 1.0 - wf)
            weights.append(w); regions.append(reg); continue
        add_w(w, "Body", 1.0)
        weights.append(w); regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.25, fallback_bone="Body")
    rig.apply_weights(weights)

    def pose_probe(phase: float, bob: float, tilt: float, fin_deg: float, freq: int):
        ph = phase * freq
        out: Dict = {}
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(tilt) * math.sin(ph), ry=math.radians(tilt) * math.cos(phase), rz=math.radians(tilt * 1.4) * math.sin(phase)),
            rig.local_vec("Body", (0.0, 0.0, bob * math.sin(ph))),
            None,
        )
        out["Fin_L"] = (add_euler_q(rig, "Fin_L", ry=math.radians(fin_deg) * math.sin(ph)), None, None)
        out["Fin_R"] = (add_euler_q(rig, "Fin_R", ry=-math.radians(fin_deg) * math.sin(ph)), None, None)
        out["Fin_B"] = (add_euler_q(rig, "Fin_B", rx=math.radians(fin_deg) * math.sin(ph - 0.5)), None, None)
        return out

    bake_clip_action(rig, "Idle", 0, 60, True, lambda ph, t: pose_probe(ph, 0.03, 5.0, 12.0, 2))
    bake_clip_action(rig, "Walk", 0, 36, True, lambda ph, t: pose_probe(ph, 0.05, 9.0, 22.0, 2))
    bake_clip_action(rig, "Run", 0, 24, True, lambda ph, t: pose_probe(ph, 0.065, 13.0, 28.0, 2))

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.45)
        out = pose_probe(t * math.pi * 2.0, 0.08 * env, 12.0 * env, 30.0 * env, 2)
        out["Body"] = (
            add_euler_q(rig, "Body", rz=math.radians(40.0) * math.sin(t * math.pi * 2.0) * env),
            rig.local_vec("Body", (0.0, 0.0, 0.08 * env)),
            None,
        )
        return out

    bake_clip_action(rig, "Action", 0, 42, False, pose_action)
    return {"fins": 3}


# ---------------------------------------------------------------------------
# Family 4: MECH / SHIPS (5 pets)
# ---------------------------------------------------------------------------

def rig_rover(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.14), None)
    rig.add_bone("Chassis", (0.0, 0.0, 0.34), (0.0, 0.0, 0.52), "Root")
    rig.add_bone("Turret_Yaw", (0.0, 0.06, 0.52), (0.0, 0.06, 0.72), "Chassis", False)
    rig.add_bone("Turret_Barrel", (0.0, -0.02, 0.70), (0.0, -0.31, 0.78), "Turret_Yaw", False)

    wmask = (pts[:, 2] < 0.25) & (np.abs(pts[:, 0]) > 0.22)
    comps = connected_components(adj, wmask, min_size=100)
    left_w = sorted([c for c in comps if pts[c, 0].mean() < 0], key=lambda c: pts[c, 1].mean())
    right_w = sorted([c for c in comps if pts[c, 0].mean() > 0], key=lambda c: pts[c, 1].mean())
    wheels = []
    for side, sfx, lst in [(-1, "L", left_w), (1, "R", right_w)]:
        for idx, comp in enumerate(lst):
            wp = pts[comp]
            ctr = wp.mean(axis=0)
            bname = f"Wheel_{sfx}_{idx+1}"
            rig.add_bone(bname, (float(ctr[0]), float(ctr[1]), float(ctr[2])), (float(ctr[0]) + side * 0.08, float(ctr[1]), float(ctr[2])), "Chassis", False)
            wheels.append((bname, side, float(ctr[1]), float(ctr[2])))

    rig.finalize_armature()

    # Expand wheel assignment slightly upward to cover full wheel cylinder (z < 0.30, |x| > 0.21)
    weights: List[Dict[str, float]] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        w: Dict[str, float] = {}
        if z < 0.31 and abs(x) > 0.215:
            side = 1 if x >= 0 else -1
            cands = [r for r in wheels if r[1] == side]
            if cands:
                best = min(cands, key=lambda r: abs(y - r[2]))
                if abs(y - best[2]) < 0.145 and abs(z - best[3]) < 0.165:
                    add_w(w, best[0], 1.0)
                    weights.append(w); continue
        if z > 0.515:
            wt = smoothstep(0.515, 0.565, z)
            if z > 0.63 and y < -0.04:
                wb = smoothstep(0.63, 0.67, z) * (1.0 - smoothstep(-0.08, -0.02, y))
                add_w(w, "Turret_Barrel", wt * wb)
                add_w(w, "Turret_Yaw", wt * (1.0 - wb))
            else:
                add_w(w, "Turret_Yaw", wt)
            add_w(w, "Chassis", 1.0 - wt)
            weights.append(w); continue
        add_w(w, "Chassis", 1.0)
        weights.append(w)

    weights = normalize_weights_list(weights, fallback_bone="Chassis")
    rig.apply_weights(weights)

    def pose_idle(phase: float, t: float):
        out: Dict = {}
        out["Chassis"] = (None, rig.local_vec("Chassis", (0.0, 0.0, 0.010 * math.sin(phase * 2.0))), None)
        out["Turret_Yaw"] = (add_euler_q(rig, "Turret_Yaw", rz=math.radians(24.0) * math.sin(phase)), None, None)
        out["Turret_Barrel"] = (add_euler_q(rig, "Turret_Barrel", rx=math.radians(7.0) * math.sin(phase * 2.0)), None, None)
        return out

    def pose_walk(phase: float, t: float):
        out: Dict = {}
        out["Chassis"] = (add_euler_q(rig, "Chassis", rx=math.radians(2.0) * math.sin(phase * 4.0)), rig.local_vec("Chassis", (0.0, 0.0, 0.014 * math.sin(phase * 4.0))), None)
        # 2 full 360-deg revolutions = exact seam!
        spin = phase * 2.0
        for bn, _, _, _ in wheels:
            out[bn] = (rig.local_quat(bn, (1.0, 0.0, 0.0), spin), None, None)
        out["Turret_Yaw"] = (add_euler_q(rig, "Turret_Yaw", rz=math.radians(16.0) * math.sin(phase)), None, None)
        return out

    def pose_run(phase: float, t: float):
        out: Dict = {}
        out["Chassis"] = (add_euler_q(rig, "Chassis", rx=math.radians(3.5) * math.sin(phase * 4.0)), rig.local_vec("Chassis", (0.0, 0.0, 0.022 * math.sin(phase * 4.0))), None)
        spin = phase * 4.0
        for bn, _, _, _ in wheels:
            out[bn] = (rig.local_quat(bn, (1.0, 0.0, 0.0), spin), None, None)
        out["Turret_Yaw"] = (add_euler_q(rig, "Turret_Yaw", rz=math.radians(20.0) * math.sin(phase)), None, None)
        return out

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.40)
        out: Dict = {}
        out["Chassis"] = (add_euler_q(rig, "Chassis", rx=math.radians(5.0) * math.sin(t * math.pi * 2.0) * env), rig.local_vec("Chassis", (0.0, 0.0, 0.02 * env)), None)
        out["Turret_Yaw"] = (add_euler_q(rig, "Turret_Yaw", rz=math.radians(42.0) * math.sin(t * math.pi * 2.0) * env), None, None)
        out["Turret_Barrel"] = (add_euler_q(rig, "Turret_Barrel", rx=math.radians(-18.0) * env), rig.local_vec("Turret_Barrel", (0.0, 0.05 * math.sin(t * math.pi * 4.0) * env, 0.0)), None)
        for bn, _, _, _ in wheels:
            out[bn] = (rig.local_quat(bn, (1.0, 0.0, 0.0), t * math.pi * 2.0), None, None)
        return out

    for cname, f0, f1, is_loop in CLIP_SPECS:
        fn = {"Idle": pose_idle, "Walk": pose_walk, "Run": pose_run, "Action": pose_action}[cname]
        bake_clip_action(rig, cname, f0, f1, is_loop, fn)

    return {"wheels": len(wheels)}


def rig_ship_or_mech(
    pid: str,
    rig: RigBuilder,
    pts: np.ndarray,
    adj: List[List[int]],
    wing_x: float,
    wing_zmin: float,
    leg_zmax: float,
    has_head: bool = False,
    flap_idle: float = 10.0,
    flap_walk: float = 20.0,
    flap_run: float = 28.0,
) -> Dict[str, int]:
    body_z = float(np.median(pts[:, 2]))
    rig.add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.14), None)
    rig.add_bone("Body", (0.0, 0.0, body_z), (0.0, 0.0, body_z + 0.18), "Root")
    if has_head:
        rig.add_bone("Head", (0.0, -0.10, 0.56), (0.0, -0.22, 0.80), "Body", False)
    rig.add_bone("Tail", (0.0, 0.18, body_z), (0.0, float(pts[:, 1].max()), body_z + 0.06), "Body", False)

    for side, sfx in [(-1, "L"), (1, "R")]:
        wpts = pts[(pts[:, 0] * side >= wing_x) & (pts[:, 2] >= wing_zmin)]
        xmax = float(np.max(np.abs(wpts[:, 0]))) if len(wpts) else 0.45
        ym = float(wpts[:, 1].mean()) if len(wpts) else 0.0
        zm = float(wpts[:, 2].mean()) if len(wpts) else body_z
        p0 = (side * wing_x, ym, zm)
        p1 = (side * (wing_x + 0.5 * (xmax - wing_x)), ym, zm)
        p2 = (side * xmax, ym, zm)
        rig.add_bone(f"Wing_{sfx}_1", p0, p1, "Body", False)
        rig.add_bone(f"Wing_{sfx}_2", p1, p2, f"Wing_{sfx}_1", True)

    has_legs = leg_zmax > 0.05
    if has_legs:
        for side, sfx in [(-1, "L"), (1, "R")]:
            lp = pts[(pts[:, 2] < leg_zmax) & (pts[:, 0] * side > 0.02)]
            if len(lp) >= 20:
                top = lp[lp[:, 2] >= np.percentile(lp[:, 2], 80)].mean(axis=0)
                bot = lp[lp[:, 2] <= np.percentile(lp[:, 2], 20)].mean(axis=0)
                rig.add_bone(f"Leg_{sfx}", top, bot, "Body", False)

    rig.finalize_armature()

    weights: List[Dict[str, float]] = []
    regions: List[int] = []
    for i in range(len(pts)):
        x, y, z = float(pts[i, 0]), float(pts[i, 1]), float(pts[i, 2])
        ax = abs(x)
        w: Dict[str, float] = {}
        if ax >= wing_x - 0.04 and z >= wing_zmin - 0.03:
            side = 1 if x >= 0 else -1
            sfx = "R" if side > 0 else "L"
            ww = smoothstep(wing_x - 0.04, wing_x + 0.04, ax) * smoothstep(wing_zmin - 0.03, wing_zmin + 0.04, z)
            t = clamp01((ax - wing_x) / max(1e-4, 0.50 - wing_x))
            add_w(w, f"Wing_{sfx}_1", ww * (1.0 - smoothstep(0.35, 0.70, t)))
            add_w(w, f"Wing_{sfx}_2", ww * smoothstep(0.35, 0.70, t))
            add_w(w, "Body", 1.0 - ww)
            weights.append(w); regions.append(10 if side < 0 else 11); continue
        if has_legs and z < leg_zmax + 0.03 and ax > 0.02:
            wl = 1.0 - smoothstep(leg_zmax - 0.03, leg_zmax + 0.03, z)
            lname = "Leg_L" if x < 0 else "Leg_R"
            if lname in rig.bone_names:
                add_w(w, lname, wl)
                add_w(w, "Body", 1.0 - wl)
                weights.append(w); regions.append(20 if x < 0 else 21); continue
        if has_head and z > 0.54 and y < 0.04:
            wh = smoothstep(0.54, 0.64, z)
            add_w(w, "Head", wh)
            add_w(w, "Body", 1.0 - wh)
            weights.append(w); regions.append(1); continue
        if y > 0.22:
            wt = smoothstep(0.22, 0.34, y)
            add_w(w, "Tail", wt)
            add_w(w, "Body", 1.0 - wt)
            weights.append(w); regions.append(2); continue
        add_w(w, "Body", 1.0)
        weights.append(w); regions.append(0)

    weights = smooth_weights_constrained(weights, adj, regions, iterations=2, alpha=0.25, fallback_bone="Body")
    rig.apply_weights(weights)

    def pose_ship(phase: float, bob: float, pitch_deg: float, roll_deg: float, flap_deg: float, sweep_deg: float, freq: int):
        ph = phase * freq
        out: Dict = {}
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(pitch_deg) + math.radians(4.0) * math.sin(ph), ry=math.radians(roll_deg) * math.sin(phase)),
            rig.local_vec("Body", (0.0, 0.0, bob * math.sin(ph))),
            None,
        )
        for side, sfx in [(-1, "L"), (1, "R")]:
            out[f"Wing_{sfx}_1"] = (wing_flap_q(rig, f"Wing_{sfx}_1", side, math.radians(flap_deg) * math.sin(ph), math.radians(sweep_deg) * math.cos(ph)), None, None)
            out[f"Wing_{sfx}_2"] = (wing_flap_q(rig, f"Wing_{sfx}_2", side, math.radians(flap_deg * 0.5) * math.sin(ph - 0.5)), None, None)
        if has_head:
            out["Head"] = (add_euler_q(rig, "Head", rz=math.radians(10.0) * math.sin(phase)), None, None)
        out["Tail"] = (add_euler_q(rig, "Tail", rx=math.radians(6.0) * math.sin(ph - 0.5)), None, None)
        for bn, sgn in [("Leg_L", 1.0), ("Leg_R", -1.0)]:
            if bn in rig.bone_names:
                out[bn] = (add_euler_q(rig, bn, rx=math.radians(12.0) * math.sin(ph) * sgn), None, None)
        return out

    bake_clip_action(rig, "Idle", 0, 60, True, lambda ph, t: pose_ship(ph, 0.025, 0.0, 4.0, flap_idle, 4.0, 2))
    bake_clip_action(rig, "Walk", 0, 36, True, lambda ph, t: pose_ship(ph, 0.04, -6.0, 8.0, flap_walk, 10.0, 2))
    bake_clip_action(rig, "Run", 0, 24, True, lambda ph, t: pose_ship(ph, 0.055, -11.0, 12.0, flap_run, 16.0, 2))

    def pose_action(phase: float, t: float):
        env = action_env(t, 0.42)
        out = pose_ship(t * math.pi * 2.0, 0.07 * env, -12.0 * env, 22.0 * env, flap_run * 1.15 * env, 20.0 * env, 2)
        out["Body"] = (
            add_euler_q(rig, "Body", rx=math.radians(-10.0) * env, ry=math.radians(22.0) * math.sin(t * math.pi * 2.0) * env),
            rig.local_vec("Body", (0.0, 0.0, 0.075 * env)),
            None,
        )
        return out

    bake_clip_action(rig, "Action", 0, 42, False, pose_action)
    return {"wings": 4, "legs": int(has_legs) * 2}


# ---------------------------------------------------------------------------
# Dispatcher
# ---------------------------------------------------------------------------

def build_rig_for_pet(pid: str, rig: RigBuilder, pts: np.ndarray, adj: List[List[int]]) -> Dict[str, int]:
    if pid in WINGED_CFG:
        return rig_winged(pid, rig, pts, adj)
    if pid == "pet_t1_besouro_bit":
        return rig_arthropod_hex(pid, rig, pts, adj, leg_z=0.24, leg_x=0.23, has_claws=False)
    if pid == "pet_t1_siri_salino":
        return rig_arthropod_hex(pid, rig, pts, adj, leg_z=0.24, leg_x=0.24, has_claws=True, claw_y_max=-0.12, claw_x_min=0.14, claw_z_max=0.38, is_crab=True)
    if pid == "pet_t3_escorpiao_ambar":
        return rig_arthropod_hex(pid, rig, pts, adj, leg_z=0.22, leg_x=0.17, has_claws=True, claw_y_max=-0.12, claw_x_min=0.13, claw_z_max=0.34, has_stinger=True)
    if pid in ("pet_t3_louva_vidro", "pet_t5_mantis_eclipse"):
        return rig_mantis(pid, rig, pts, adj)
    if pid == "pet_t3_operaria_astrolabio":
        return rig_arthropod_hex(pid, rig, pts, adj, leg_z=0.24, leg_x=0.15, has_claws=False, has_abdomen=True)
    if pid == "pet_t5_escolopendra_crono":
        return rig_centipede(pid, rig, pts, adj)
    if pid == "pet_t1_boia_neblina":
        return rig_jellyfish(pid, rig, pts, adj, bell_z=0.52)
    if pid == "pet_t3_sino_oraculo":
        return rig_jellyfish(pid, rig, pts, adj, bell_z=0.50)
    if pid == "pet_t2_polvo_ampola":
        return rig_octopus(pid, rig, pts, adj)
    if pid == "pet_t1_mola_orvalho":
        return rig_slime(pid, rig, pts, adj)
    if pid == "pet_t1_casulo_brasa":
        return rig_cocoon(pid, rig, pts, adj)
    if pid == "pet_t1_sonda_bussola":
        return rig_probe(pid, rig, pts, adj)
    if pid == "pet_t2_rover_balista":
        return rig_rover(pid, rig, pts, adj)
    if pid in ("pet_t3_caca_valquiria", "pet_t4_fragata_aegis"):
        return rig_ship_or_mech(pid, rig, pts, adj, wing_x=0.17, wing_zmin=0.22, leg_zmax=0.22, has_head=False, flap_idle=11.0, flap_walk=22.0, flap_run=30.0)
    if pid == "pet_t5_dread_omega":
        return rig_ship_or_mech(pid, rig, pts, adj, wing_x=0.20, wing_zmin=0.14, leg_zmax=0.0, has_head=False, flap_idle=8.0, flap_walk=15.0, flap_run=22.0)
    if pid == "pet_t6_valquiria_armada":
        return rig_ship_or_mech(pid, rig, pts, adj, wing_x=0.18, wing_zmin=0.26, leg_zmax=0.30, has_head=True, flap_idle=12.0, flap_walk=24.0, flap_run=32.0)
    raise ValueError(f"Unknown pet id: {pid}")


# ---------------------------------------------------------------------------
# Verification & QA rendering
# ---------------------------------------------------------------------------

def eval_mesh_verts(obj) -> np.ndarray:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eo = obj.evaluated_get(depsgraph)
    me = eo.to_mesh()
    n = len(me.vertices)
    arr = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", arr)
    pts = arr.reshape((n, 3))
    mw = np.array(eo.matrix_world, dtype=np.float64)
    pts_w = pts @ mw[:3, :3].T + mw[:3, 3]
    eo.to_mesh_clear()
    return pts_w


def parse_fbx_summary(fbx_path: str) -> Dict:
    elem, _ = pf.parse(fbx_path)
    usf = None
    stacks: List[str] = []
    skins = 0
    limb_nodes = 0
    for c in elem.elems:
        if c.id == b"GlobalSettings":
            for p in c.elems:
                if p.id == b"Properties70":
                    for p70 in p.elems:
                        if p70.props and p70.props[0] == b"UnitScaleFactor":
                            usf = float(p70.props[4])
        elif c.id == b"Objects":
            for o in c.elems:
                if o.id == b"AnimationStack":
                    stacks.append(o.props[1].decode("utf-8", "ignore").split("\x00")[0])
                elif o.id == b"Deformer" and o.props[2] == b"Skin":
                    skins += 1
                elif o.id == b"NodeAttribute" and o.props[2] == b"LimbNode":
                    limb_nodes += 1
    return {"usf": usf, "stacks": stacks, "skins": skins, "limb_nodes": limb_nodes}


def validate_rigged_scene(arm_obj, mesh_obj, orig_mats: List[str]) -> Dict:
    # Check weights on mesh
    unweighted = 0
    max_w = 0
    for v in mesh_obj.data.vertices:
        gs = [g for g in v.groups if g.weight > 1e-4]
        if len(gs) == 0:
            unweighted += 1
        if len(gs) > max_w:
            max_w = len(gs)
    if unweighted != 0:
        raise AssertionError(f"unweighted={unweighted}")
    if max_w > 4:
        raise AssertionError(f"max_weights={max_w}")

    # Check material preservation
    cur_mats = [m.name if m else "" for m in mesh_obj.data.materials]
    if cur_mats != orig_mats:
        raise AssertionError(f"materials changed: {orig_mats} -> {cur_mats}")

    # Edge list for stretch check
    edges = np.array([(e.vertices[0], e.vertices[1]) for e in mesh_obj.data.edges], dtype=np.int32)

    # Rest pose vertices
    arm_obj.animation_data.action = None
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = True
    bpy.context.view_layer.update()
    rest_pts = eval_mesh_verts(mesh_obj)
    if not np.all(np.isfinite(rest_pts)):
        raise AssertionError("NaN/Inf in rest mesh")
    rest_elen = np.linalg.norm(rest_pts[edges[:, 0]] - rest_pts[edges[:, 1]], axis=1)
    valid_e = rest_elen > 1e-4

    # Evaluate each clip via NLA solo
    seams: Dict[str, float] = {}
    deltas: Dict[str, float] = {}
    stretch: Dict[str, float] = {}
    nans = 0
    for cname, f0, f1, is_loop in CLIP_SPECS:
        tr = next(t for t in arm_obj.animation_data.nla_tracks if t.name == cname)
        tr.mute = False
        bpy.context.scene.frame_set(f0)
        p0 = eval_mesh_verts(mesh_obj)
        if not np.all(np.isfinite(p0)):
            nans += 1
        max_d = 0.0
        max_st = 1.0
        sample_frames = sorted(set(list(range(f0, f1 + 1, 2)) + [f1]))
        p_end = p0
        for fr in sample_frames:
            bpy.context.scene.frame_set(fr)
            pf_pts = eval_mesh_verts(mesh_obj)
            if not np.all(np.isfinite(pf_pts)):
                nans += 1
            d = float(np.linalg.norm(pf_pts - rest_pts, axis=1).max())
            if d > max_d:
                max_d = d
            el = np.linalg.norm(pf_pts[edges[valid_e, 0]] - pf_pts[edges[valid_e, 1]], axis=1)
            p99_st = float(np.percentile(el / rest_elen[valid_e], 99.5))
            if p99_st > max_st:
                max_st = p99_st
            if fr == f1:
                p_end = pf_pts
        tr.mute = True
        deltas[cname] = round(max_d, 4)
        stretch[cname] = round(max_st, 2)
        if is_loop:
            seams[cname] = float(np.linalg.norm(p_end - p0, axis=1).max())

    # Restore unmuted tracks for export
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False
    bpy.context.scene.frame_set(0)

    if nans != 0:
        raise AssertionError(f"nans={nans}")
    for cname in ("Idle", "Walk", "Run"):
        if seams[cname] > 1e-5:
            raise AssertionError(f"seam({cname})={seams[cname]:.2e} > 1e-5")
    if deltas["Idle"] <= 0.006:
        raise AssertionError(f"motion_delta(Idle)={deltas['Idle']} <= 0.006")
    for cname in ("Walk", "Run", "Action"):
        if deltas[cname] <= 0.012:
            raise AssertionError(f"motion_delta({cname})={deltas[cname]} <= 0.012")

    return {
        "unweighted": unweighted,
        "max_weights": max_w,
        "nans": nans,
        "seams": {k: round(v, 7) for k, v in seams.items()},
        "deltas": deltas,
        "stretch_p995": stretch,
    }


def render_qa_pair(pid: str, arm_obj, mesh_obj, tex_dir: str, out_dir: str, clip_name: str, peak_frame: int) -> Tuple[str, str]:
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 10
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 180
    scene.render.resolution_y = 180
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.12, 0.14, 0.19, 1.0)
        bg.inputs[1].default_value = 1.3

    albedo_path = os.path.join(tex_dir, f"{pid}_albedo.png")
    if os.path.isfile(albedo_path) and mesh_obj.data.materials:
        mat = mesh_obj.data.materials[0]
        if mat:
            mat.use_nodes = True
            nt = mat.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf:
                tex = nt.nodes.new("ShaderNodeTexImage")
                tex.image = bpy.data.images.load(albedo_path, check_existing=True)
                nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
                bsdf.inputs["Roughness"].default_value = 0.55

    pts = eval_mesh_verts(mesh_obj)
    mn = pts.min(axis=0)
    mx = pts.max(axis=0)
    ctr = (mn + mx) * 0.5
    span = float(np.max(mx - mn))
    dist = max(2.0, span * 2.2)

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = span * 1.38
    cam = bpy.data.objects.new("QACam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    # 3/4 front-above angle shows wing flaps, legs, claws, tentacles, turret cleanly!
    pos = Vector((ctr[0] + dist * 0.42, ctr[1] - dist * 0.88, ctr[2] + dist * 0.25))
    cam.location = pos
    cam.rotation_euler = (Vector(ctr) - pos).to_track_quat("-Z", "Y").to_euler()

    light_data = bpy.data.lights.new("QALight", type="SUN")
    light_data.energy = 3.2
    light = bpy.data.objects.new("QALight", light_data)
    light.rotation_euler = (math.radians(52), math.radians(15), math.radians(-28))
    scene.collection.objects.link(light)

    # Rest render (muted NLA)
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = True
    for pb in arm_obj.pose.bones:
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    scene.frame_set(0)
    p_rest = os.path.join(out_dir, f"{pid}_rest.png")
    scene.render.filepath = p_rest
    bpy.ops.render.render(write_still=True)

    # Peak motion render (find frame with max displacement in clip)
    tr = next(t for t in arm_obj.animation_data.nla_tracks if t.name == clip_name)
    tr.mute = False
    scene.frame_set(peak_frame)
    p_move = os.path.join(out_dir, f"{pid}_move.png")
    scene.render.filepath = p_move
    bpy.ops.render.render(write_still=True)
    return p_rest, p_move


def find_peak_frame(arm_obj, mesh_obj, clip_name: str) -> int:
    spec = next(s for s in CLIP_SPECS if s[0] == clip_name)
    _, f0, f1, _ = spec
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = (tr.name != clip_name)
    bpy.context.scene.frame_set(f0)
    rest = eval_mesh_verts(mesh_obj)
    best_f = (f0 + f1) // 2
    best_d = -1.0
    for f in range(f0 + 1, f1 + 1, 2):
        bpy.context.scene.frame_set(f)
        pts = eval_mesh_verts(mesh_obj)
        d = float(np.linalg.norm(pts - rest, axis=1).max())
        if d > best_d:
            best_d = d
            best_f = f
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False
    return best_f


def process_pet(
    pid: str,
    src_dir: str,
    dst_dir: str,
    tex_dir: str,
    qa_dir: Optional[str],
    write_output: bool,
) -> Dict:
    src_fbx = os.path.join(src_dir, f"{pid}.fbx")
    dst_fbx = os.path.join(dst_dir, f"{pid}.fbx")
    dst_meta = dst_fbx + ".meta"
    guid = read_existing_guid(dst_meta)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.render.fps_base = 1.0
    bpy.ops.import_scene.fbx(filepath=src_fbx, use_anim=False)

    # Remove any old armatures if re-running on an already rigged file
    for o in list(bpy.data.objects):
        if o.type == "ARMATURE":
            bpy.data.objects.remove(o, do_unlink=True)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if len(meshes) != 1:
        raise RuntimeError(f"{pid}: expected 1 mesh, got {len(meshes)}")
    mesh_obj = meshes[0]
    for m in list(mesh_obj.modifiers):
        mesh_obj.modifiers.remove(m)
    mesh_obj.parent = None

    # Apply world transforms to mesh data cleanly while preserving world coords
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    orig_mats = [m.name if m else "" for m in mesh_obj.data.materials]
    # Remove any stray TEX_IMAGE nodes (keep material names intact)
    for mat in mesh_obj.data.materials:
        if mat and mat.use_nodes and mat.node_tree:
            for n in list(mat.node_tree.nodes):
                if n.type == "TEX_IMAGE":
                    mat.node_tree.nodes.remove(n)

    pts = np.array([(v.co.x, v.co.y, v.co.z) for v in mesh_obj.data.vertices], dtype=np.float64)
    adj = build_clean_mesh_adjacency(mesh_obj.data)
    orig_dims = pts.max(axis=0) - pts.min(axis=0)
    orig_max_dim = float(orig_dims.max())
    orig_min_z = float(pts[:, 2].min())

    # Create clean Armature
    arm_data = bpy.data.armatures.new(f"{pid}_ArmatureData")
    arm_obj = bpy.data.objects.new("PetArmature", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    rig = RigBuilder(arm_obj, mesh_obj)
    extra = build_rig_for_pet(pid, rig, pts, adj)

    # Set quaternion mode on all pose bones
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
    arm_obj.animation_data.action = None

    # Validate before export
    stats = validate_rigged_scene(arm_obj, mesh_obj, orig_mats)
    bone_count = len(arm_obj.data.bones)

    # Render QA pair on posed rig (optional)
    qa_clip = "Walk"
    if qa_dir is not None:
        os.makedirs(qa_dir, exist_ok=True)
        pk = find_peak_frame(arm_obj, mesh_obj, qa_clip)
        render_qa_pair(pid, arm_obj, mesh_obj, tex_dir, qa_dir, qa_clip, pk)
        stats["qa_clip"] = qa_clip
        stats["qa_frame"] = pk
        # Strip temporary albedo image node before FBX export
        for mat in mesh_obj.data.materials:
            if mat and mat.use_nodes and mat.node_tree:
                for n in list(mat.node_tree.nodes):
                    if n.type == "TEX_IMAGE":
                        mat.node_tree.nodes.remove(n)

    # Ensure all NLA tracks are unmuted and no active action remains before export
    arm_obj.animation_data.action = None
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False

    # Export FBX
    tmp_fbx = dst_fbx if write_output else f"/tmp/{pid}_dry.fbx"
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.context.scene.frame_start = 0
    bpy.context.scene.frame_end = 60

    bpy.ops.export_scene.fbx(
        filepath=tmp_fbx,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        path_mode="STRIP",
        embed_textures=False,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=False,
        use_armature_deform_only=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )

    fbx_bytes = os.path.getsize(tmp_fbx)
    if fbx_bytes >= MAX_FBX_BYTES:
        raise AssertionError(f"{pid}: fbx_bytes={fbx_bytes} >= {MAX_FBX_BYTES}")

    # Binary FBX verification
    fbx_info = parse_fbx_summary(tmp_fbx)
    if fbx_info["usf"] != 100.0:
        raise AssertionError(f"{pid}: UnitScaleFactor={fbx_info['usf']} != 100.0")
    expected_stacks = [c[0] for c in CLIP_SPECS]
    if sorted(fbx_info["stacks"]) != sorted(expected_stacks):
        raise AssertionError(f"{pid}: stacks={fbx_info['stacks']} != {expected_stacks}")
    if fbx_info["skins"] < 1 or fbx_info["limb_nodes"] < 2:
        raise AssertionError(f"{pid}: missing Skin/LimbNode {fbx_info}")

    # Round-trip import verification (dims, minZ, materials, clip ranges, seam)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=tmp_fbx, use_anim=True, anim_offset=0.0)
    rt_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    rt_arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if len(rt_meshes) != 1 or len(rt_arms) != 1:
        raise AssertionError(f"{pid}: roundtrip counts meshes={len(rt_meshes)} arms={len(rt_arms)}")
    rt_m = rt_meshes[0]
    rt_arm = rt_arms[0]
    rt_arm.data.pose_position = "REST"
    bpy.context.view_layer.update()
    rt_pts = eval_mesh_verts(rt_m)
    rt_dims = rt_pts.max(axis=0) - rt_pts.min(axis=0)
    rt_max_dim = float(rt_dims.max())
    rt_min_z = float(rt_pts[:, 2].min())
    if abs(rt_max_dim - orig_max_dim) > 0.015:
        raise AssertionError(f"{pid}: roundtrip max_dim drift {orig_max_dim:.4f} -> {rt_max_dim:.4f}")
    if abs(rt_min_z - orig_min_z) > 0.015:
        raise AssertionError(f"{pid}: roundtrip min_z drift {orig_min_z:.4f} -> {rt_min_z:.4f}")
    rt_arm.data.pose_position = "POSE"
    rt_amap = {a.name.split("|")[-1]: a for a in bpy.data.actions}
    rt_seams = {}
    for cname, f0, f1, is_loop in CLIP_SPECS:
        if cname not in rt_amap:
            raise AssertionError(f"{pid}: roundtrip missing action {cname} (have {sorted(rt_amap.keys())})")
        act = rt_amap[cname]
        rt_arm.animation_data.action = act
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        p0 = eval_mesh_verts(rt_m)
        bpy.context.scene.frame_set(f1)
        bpy.context.view_layer.update()
        p1 = eval_mesh_verts(rt_m)
        if is_loop:
            sm = float(np.linalg.norm(p1 - p0, axis=1).max())
            rt_seams[cname] = round(sm, 7)
            if sm > 1e-5:
                raise AssertionError(f"{pid}: roundtrip seam({cname})={sm:.2e} > 1e-5")
    rt_mats = [m.name if m else "" for m in rt_m.data.materials]
    if rt_mats != orig_mats:
        raise AssertionError(f"{pid}: roundtrip mats {orig_mats} -> {rt_mats}")

    # Write .fbx.meta preserving exact GUID
    if write_output:
        meta_yaml = build_meta_yaml(guid, pid)
        with open(dst_meta, "w", encoding="utf-8", newline="\n") as f:
            f.write(meta_yaml)
        if read_existing_guid(dst_meta) != guid:
            raise AssertionError(f"{pid}: GUID mutated!")

    return {
        "id": pid,
        "bones": bone_count,
        "fbx_bytes": fbx_bytes,
        "usf": fbx_info["usf"],
        "stacks": fbx_info["stacks"],
        "max_dim": round(rt_max_dim, 4),
        "min_z": round(rt_min_z, 4),
        "mats": rt_mats,
        "extra": extra,
        **stats,
    }


def parse_args() -> argparse.Namespace:
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--pets", default="", help="Comma-separated pet IDs (default: all 30)")
    p.add_argument("--src-dir", default=DEFAULT_MODELS_DIR)
    p.add_argument("--dst-dir", default=DEFAULT_MODELS_DIR)
    p.add_argument("--tex-dir", default=DEFAULT_TEX_DIR)
    p.add_argument("--qa-dir", default="/tmp/wave_a_qa_frames")
    p.add_argument("--no-render", action="store_true")
    p.add_argument("--dry-run", action="store_true")
    p.add_argument("--report-json", default="/tmp/wave_a_report.json")
    return p.parse_args(argv)


def main() -> int:
    args = parse_args()
    targets = [s.strip() for s in args.pets.split(",") if s.strip()] if args.pets else list(ALL_WAVE_A_IDS)
    qa_dir = None if args.no_render else args.qa_dir
    results = []
    for pid in targets:
        res = process_pet(pid, args.src_dir, args.dst_dir, args.tex_dir, qa_dir, write_output=not args.dry_run)
        results.append(res)
        print(
            f"[OK] {pid:28s} bones={res['bones']:2d} bytes={res['fbx_bytes']:7d} "
            f"unw={res['unweighted']} mw={res['max_weights']} "
            f"dI={res['deltas']['Idle']:.3f} dW={res['deltas']['Walk']:.3f} "
            f"dR={res['deltas']['Run']:.3f} dA={res['deltas']['Action']:.3f} "
            f"stW={res['stretch_p995']['Walk']:.2f} "
            f"seamMax={max(res['seams'].values()):.1e}"
        )
    with open(args.report_json, "w", encoding="utf-8", newline="\n") as f:
        json.dump(results, f, indent=2)
    print(f"WAVE_A_DONE count={len(results)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
