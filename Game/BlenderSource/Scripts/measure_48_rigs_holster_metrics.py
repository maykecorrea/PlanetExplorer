#!/usr/bin/env python3
"""Measure anatomical holster & grip metrics across ALL 48 character FBX rigs.

Run headless via Blender:
    blender --background --python Game/BlenderSource/Scripts/measure_48_rigs_holster_metrics.py

Outputs:
    /home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/
        983b108c-e908-451b-a069-fa2ba65ec636/scratch/weapon_audit/rigs_48_metrics.json

Blender -> Unity coordinate conversion (EMPIRICALLY VERIFIED against
CharacterWeaponAttachmentController.ResolveLeftForearmMetrics and bone axis comments
at lines 1349-1353 & 1477):
    1. When Blender imports the Mixamo-convention FBX (Y-up, cm), the Armature has
       world rotation (90, 0, 0) deg and world scale ~0.0081..0.0100:
         +X_bl_world = character LEFT
         -X_bl_world = character RIGHT
         -Y_bl_world = character FORWARD
         +Y_bl_world = character BACK
         +Z_bl_world = character UP
       Unity character world space (LH, Y-up, +Z forward):
         (X_u_world, Y_u_world, Z_u_world) = (-X_bl_world, +Z_bl_world, -Y_bl_world)
       Determinant = -1 (proper RH -> LH reflection).

    2. When Unity imports an FBX, it negates every node/bone's local X axis to flip
       handedness (RH -> LH). Therefore, for any bone's orthonormal local frame
       (X_bl, Y_bl, Z_bl) extracted from `arm.matrix_world @ bone.matrix_local`:
         x_bl = (v_world - bone_origin_world).dot(X_bl)
         y_bl = (v_world - bone_origin_world).dot(Y_bl)
         z_bl = (v_world - bone_origin_world).dot(Z_bl)
       Unity bone-local position in METERS (rootScale = 1.0) is:
         (x_u, y_u, z_u) = (-x_bl, +y_bl, +z_bl)

       Verification against CharacterWeaponAttachmentController.cs:
         - LeftForeArm: bl_neg_mid_x matches C# centerX, bl_p02_z matches -outerNegZ.
           (e.g. avatar_m01: bl -mid_x=-0.018 vs -0.024, p02_z=-0.049 vs -0.049;
                 hero_male:  bl -mid_x=-0.016 vs -0.019, p02_z=-0.054 vs -0.053;
                 hero_female:bl -mid_x=+0.001 vs +0.001, p02_z=-0.049 vs -0.048;
                 vanguarda:  bl -mid_x=-0.026 vs -0.031, p02_z=-0.117 vs -0.129)
         - Hips: +X_u = character RIGHT, -X_u = character LEFT (leftHipSignX = -1),
                 +Y_u = UP, +Z_u = FORWARD (fwdSignZ = +1).
         - Spine2: +X_u = character RIGHT (rightSignX = +1), +Y_u = UP,
                   +Z_u = FORWARD (backSignZ = -1).
         - RightHand: -X_u = thumb/front, +Y_u = along fingers, +Z_u = into palm.
         - LeftHand:  +X_u = thumb/front, +Y_u = along fingers, +Z_u = into palm.

       NOTE on Unity direction conversion from Blender world direction `d_w`:
         dx_bl = d_w.dot(X_bl); dy_bl = d_w.dot(Y_bl); dz_bl = d_w.dot(Z_bl)
         d_u_local = (-dx_bl, +dy_bl, +dz_bl)
       This replicates `bone.InverseTransformDirection(...)` in Unity exactly.
"""

from __future__ import annotations

import json
import math
import os
import re
import sys
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import bpy
import numpy as np
from mathutils import Vector

REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
CHARS_DIR = REPO_ROOT / "Game/Assets/Resources/Models/Characters"
OUT_JSON = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/weapon_audit/rigs_48_metrics.json"
)

# Exact canonical IDs & female flags matching CharacterWeaponAttachmentController.ResolveLeftForearmMetrics
# and CharacterIdlePersonalityCatalog.FemaleCanonicalIds
FEMALE_CANONICAL_IDS = {
    "avatar_f01", "avatar_f02", "avatar_f03", "avatar_f04", "avatar_f05", "avatar_f06", "avatar_f07",
    "hero_female", "hero_princess_anu",
    "paladina_solar", "hibrida_draconica", "quebradora_sistemas", "gemea_celeste",
    "bio_alquimista", "luminar", "saqueador", "oraculo_quantico",
    "atirador_fotons", "tecela_neon", "invocador_cosmico", "nucleo_primordial",
}

# Exact filename -> canonical key matching CharacterWeaponAttachmentController.ResolveLeftForearmMetrics
FILE_TO_RIG_KEY = {
    "Hero_Male_Base.fbx": "hero_male",
    "Hero_Female_Base.fbx": "hero_female",
    "Class_00_Sucateiro.fbx": "sucateiro",
    "Class_01_BioAlquimista.fbx": "bio_alquimista",
    "Class_02_Luminar.fbx": "luminar",
    "Class_03_Terraformador.fbx": "terraformador",
    "Class_04_Vanguarda.fbx": "vanguarda",
    "Class_05_Emissario.fbx": "emissario",
    "Class_06_Sintetizador.fbx": "sintetizador",
    "Class_07_LancadorOrbital.fbx": "lancador_orbital",
    "Class_08_Cibermonge.fbx": "cibermonge",
    "Class_09_Psionico.fbx": "psionico",
    "Class_10_CronomanteEstelar.fbx": "cronomante_estelar",
    "Class_11_RoninCristal.fbx": "ronin_cristal",
    "Class_12_Saqueador.fbx": "saqueador",
    "Class_13_CavaleiroVazio.fbx": "cavaleiro_vazio",
    "Class_14_OraculoQuantico.fbx": "oraculo_quantico",
    "Class_15_ArcanistaPlasma.fbx": "arcanista_plasma",
    "Class_16_AtiradorFotons.fbx": "atirador_fotons",
    "Class_17_TecelaNeon.fbx": "tecela_neon",
    "Class_18_EspectroFase.fbx": "espectro_fase",
    "Class_19_InvocadorCosmico.fbx": "invocador_cosmico",
    "Class_20_Holografico.fbx": "holografico",
    "Class_21_NucleoPrimordial.fbx": "nucleo_primordial",
    "Legendary_01_AngelicaSolis.fbx": "paladina_solar",
    "Legendary_02_ValeriusKorr.fbx": "valerius_korr",
    "Legendary_03_DanteFerros.fbx": "engenheiro_balistico",
    "Legendary_04_LucienVey.fbx": "inquisidor_psionico",
    "Legendary_05_NyraAstria.fbx": "hibrida_draconica",
    "Legendary_06_RheaVoss.fbx": "quebradora_sistemas",
    "Legendary_07_KieranAshvale.fbx": "mercenario_dimensional",
    "Legendary_08A_SeleneVaelor.fbx": "gemea_celeste",
    "Legendary_08B_NoxianVaelor.fbx": "gemeo_abissal",
    "Legendary_09_DarianLocke.fbx": "corsario_estelar",
}

RIG_ALIASES = {
    "hero_prince_anu": "hero_male",
    "kael": "hero_male",
    "ally_kael_anu": "hero_male",
    "hero_princess_anu": "hero_female",
    "aelira": "hero_female",
    "ally_aelira_anu": "hero_female",
    "party_cibermonge": "cibermonge",
    "angelica_solis": "paladina_solar",
    "party_angelica": "paladina_solar",
    "aurelia": "paladina_solar",
    "aurelia_solis": "paladina_solar",
    "party_aurelia": "paladina_solar",
    "party_aurelia_solis": "paladina_solar",
    "party_valerius": "valerius_korr",
    "grao_arquiteto_lamina": "valerius_korr",
    "grao_arconte_lamina": "valerius_korr",
    "dante_ferros": "engenheiro_balistico",
    "party_dante": "engenheiro_balistico",
    "lucien_vey": "inquisidor_psionico",
    "party_lucien": "inquisidor_psionico",
    "nyra_astria": "hibrida_draconica",
    "party_nyra": "hibrida_draconica",
    "rhea_voss": "quebradora_sistemas",
    "party_rhea": "quebradora_sistemas",
    "kieran_ashvale": "mercenario_dimensional",
    "party_kieran": "mercenario_dimensional",
    "selene_vaelor": "gemea_celeste",
    "noxian_vaelor": "gemeo_abissal",
    "gemeos_anomalia": "gemeo_abissal",
    "darian_locke": "corsario_estelar",
    "party_darian": "corsario_estelar",
}

# Reference table from CharacterWeaponAttachmentController.ResolveLeftForearmMetrics for sanity verification
CS_FOREARM_REF = {
    "avatar_m01": (-0.024, 0.160, 0.049),
    "avatar_m02": (-0.015, 0.160, 0.029),
    "avatar_m03": (-0.026, 0.160, 0.052),
    "avatar_m04": (-0.022, 0.160, 0.045),
    "avatar_m05": (-0.015, 0.160, 0.029),
    "avatar_m06": (-0.030, 0.160, 0.026),
    "avatar_m07": (0.001, 0.160, 0.025),
    "avatar_f01": (-0.007, 0.148, 0.041),
    "avatar_f02": (0.003, 0.148, 0.024),
    "avatar_f03": (-0.020, 0.148, 0.045),
    "avatar_f04": (0.004, 0.148, 0.026),
    "avatar_f05": (0.001, 0.148, 0.033),
    "avatar_f06": (-0.002, 0.148, 0.031),
    "avatar_f07": (0.007, 0.148, 0.042),
    "hero_male": (-0.019, 0.170, 0.053),
    "hero_female": (0.001, 0.128, 0.048),
    "sucateiro": (0.005, 0.148, 0.047),
    "bio_alquimista": (-0.008, 0.146, 0.070),
    "luminar": (0.036, 0.144, 0.037),
    "terraformador": (-0.025, 0.150, 0.085),
    "vanguarda": (-0.031, 0.150, 0.129),
    "emissario": (0.004, 0.148, 0.076),
    "sintetizador": (-0.012, 0.148, 0.075),
    "lancador_orbital": (0.001, 0.146, 0.070),
    "cibermonge": (-0.042, 0.166, 0.075),
    "psionico": (-0.028, 0.148, 0.053),
    "cronomante_estelar": (-0.011, 0.148, 0.113),
    "ronin_cristal": (-0.012, 0.150, 0.074),
    "saqueador": (0.028, 0.148, 0.047),
    "cavaleiro_vazio": (0.003, 0.148, 0.128),
    "oraculo_quantico": (-0.017, 0.148, 0.037),
    "arcanista_plasma": (-0.045, 0.152, 0.097),
    "atirador_fotons": (0.002, 0.152, 0.062),
    "tecela_neon": (-0.042, 0.150, 0.067),
    "espectro_fase": (-0.004, 0.150, 0.081),
    "invocador_cosmico": (0.009, 0.152, 0.024),
    "holografico": (-0.008, 0.154, 0.050),
    "nucleo_primordial": (-0.032, 0.148, 0.035),
    "paladina_solar": (-0.028, 0.158, 0.034),
    "valerius_korr": (-0.003, 0.164, 0.116),
    "engenheiro_balistico": (-0.022, 0.160, 0.064),
    "inquisidor_psionico": (-0.001, 0.162, 0.083),
    "hibrida_draconica": (-0.010, 0.148, 0.039),
    "quebradora_sistemas": (-0.010, 0.166, 0.046),
    "mercenario_dimensional": (-0.024, 0.158, 0.063),
    "gemea_celeste": (-0.008, 0.150, 0.035),
    "gemeo_abissal": (-0.015, 0.158, 0.069),
    "corsario_estelar": (-0.034, 0.158, 0.057),
}


def r4(v: float) -> float:
    return round(float(v), 4)


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def rig_key_and_category(fbx_path: Path) -> Tuple[str, str]:
    name = fbx_path.name
    m = re.match(r"Avatar_([MF]\d\d)\.fbx$", name, re.IGNORECASE)
    if m:
        code = m.group(1).lower()
        cat = "avatar_female" if code.startswith("f") else "avatar_male"
        return f"avatar_{code}", cat
    key = FILE_TO_RIG_KEY.get(name)
    if key is None:
        raise ValueError(f"Unmapped character FBX filename: {fbx_path}")
    if name.startswith("Hero_"):
        return key, "hero"
    if name.startswith("Class_"):
        return key, "class"
    if name.startswith("Legendary_"):
        return key, "legendary"
    return key, "other"


def find_bone(arm_obj, candidates: Sequence[str]):
    bones = arm_obj.data.bones
    for cand in candidates:
        if cand in bones:
            return bones[cand]
    lower_map = {b.name.lower(): b for b in bones}
    for cand in candidates:
        b = lower_map.get(cand.lower())
        if b is not None:
            return b
    for cand in candidates:
        cl = cand.lower()
        for b in bones:
            if b.name.lower().endswith(cl):
                return b
    return None


def find_bones_matching(arm_obj, suffixes: Sequence[str]) -> List[str]:
    out = []
    sl = [s.lower() for s in suffixes]
    for b in arm_obj.data.bones:
        nl = b.name.lower()
        for s in sl:
            if nl == s or nl.endswith(":" + s) or nl.endswith("_" + s):
                out.append(b.name)
                break
    return out


class BoneFrameUnity:
    """Orthonormal Blender bone frame with direct conversion into Unity bone-local meters."""

    def __init__(self, arm_obj, bone):
        mw = arm_obj.matrix_world @ bone.matrix_local
        m3 = mw.to_3x3()
        self.origin = np.array([mw[0][3], mw[1][3], mw[2][3]], dtype=np.float64)
        c0 = Vector((m3[0][0], m3[1][0], m3[2][0]))
        c1 = Vector((m3[0][1], m3[1][1], m3[2][1]))
        c2 = Vector((m3[0][2], m3[1][2], m3[2][2]))
        self.scale_vec = np.array([c0.length, c1.length, c2.length], dtype=np.float64)
        self.scale = float(np.mean(self.scale_vec))
        # Normalized Blender bone-local basis vectors expressed in Blender world space
        self.x_bl = np.array(c0.normalized(), dtype=np.float64)
        self.y_bl = np.array(c1.normalized(), dtype=np.float64)
        self.z_bl = np.array(c2.normalized(), dtype=np.float64)
        # Rows transform (p_world - origin) into Unity bone-local meters: (-x_bl, +y_bl, +z_bl)
        self.world_to_unity_local_rot = np.vstack([-self.x_bl, self.y_bl, self.z_bl])
        self.length_m = float(bone.length * self.scale_vec[1])

    def points_to_unity_local(self, pts_world: np.ndarray) -> np.ndarray:
        return (pts_world - self.origin) @ self.world_to_unity_local_rot.T

    def point_to_unity_local(self, pt_world: np.ndarray) -> np.ndarray:
        return self.world_to_unity_local_rot @ (pt_world - self.origin)

    def dir_to_unity_local(self, d_world: np.ndarray) -> np.ndarray:
        return self.world_to_unity_local_rot @ d_world


def extract_evaluated_vertices_and_weights(
    meshes: Sequence[bpy.types.Object],
) -> Tuple[np.ndarray, Dict[str, np.ndarray]]:
    """Return world-space vertices (N, 3) in meters and per-bone weight arrays (N,)."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    all_pts: List[np.ndarray] = []
    # Collect per-mesh sparse weight dicts first
    mesh_counts: List[int] = []
    mesh_vg_names: List[List[str]] = []
    mesh_weights: List[Dict[str, np.ndarray]] = []
    all_vg_names = set()

    for mobj in meshes:
        eval_obj = mobj.evaluated_get(depsgraph)
        me = eval_obj.to_mesh()
        n = len(me.vertices)
        if n == 0:
            eval_obj.to_mesh_clear()
            continue
        mw = np.array(eval_obj.matrix_world, dtype=np.float64)
        co = np.empty(n * 3, dtype=np.float64)
        me.vertices.foreach_get("co", co)
        co = co.reshape(n, 3)
        pts_w = co @ mw[:3, :3].T + mw[:3, 3]
        all_pts.append(pts_w)
        mesh_counts.append(n)

        idx_to_name = {vg.index: vg.name for vg in mobj.vertex_groups}
        wdict: Dict[str, np.ndarray] = {}
        # Read weights from original mesh data (vertex group topology is preserved in rest pose)
        orig_me = mobj.data
        if len(orig_me.vertices) == n:
            for v_i, v in enumerate(orig_me.vertices):
                for g in v.groups:
                    bname = idx_to_name.get(g.group)
                    if not bname or g.weight <= 0.0:
                        continue
                    arr = wdict.get(bname)
                    if arr is None:
                        arr = np.zeros(n, dtype=np.float32)
                        wdict[bname] = arr
                    arr[v_i] = g.weight
        mesh_weights.append(wdict)
        mesh_vg_names.append(list(wdict.keys()))
        all_vg_names.update(wdict.keys())
        eval_obj.to_mesh_clear()

    pts = np.vstack(all_pts) if all_pts else np.zeros((0, 3), dtype=np.float64)
    total_n = len(pts)
    combined_weights: Dict[str, np.ndarray] = {}
    for bname in all_vg_names:
        combined_weights[bname] = np.zeros(total_n, dtype=np.float32)

    offset = 0
    for n, wdict in zip(mesh_counts, mesh_weights):
        for bname, arr in wdict.items():
            combined_weights[bname][offset : offset + n] = arr
        offset += n

    return pts, combined_weights


def sum_weights(weights_map: Dict[str, np.ndarray], bone_names: Sequence[str], total_n: int) -> np.ndarray:
    acc = np.zeros(total_n, dtype=np.float32)
    for bn in bone_names:
        arr = weights_map.get(bn)
        if arr is not None:
            acc += arr
    return acc


def pct(arr: np.ndarray, q: float, fallback: float = 0.0) -> float:
    if len(arr) == 0:
        return fallback
    return float(np.percentile(arr, q))


def infer_character_world_axes(arm_obj, hips_bone, left_upleg, right_upleg, spine2_bone) -> Tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Infer true Blender world-space character axes (right, up, forward) directly from skeleton anatomy."""
    up = np.array([0.0, 0.0, 1.0], dtype=np.float64)

    if left_upleg is not None and right_upleg is not None:
        lp = np.array((arm_obj.matrix_world @ left_upleg.matrix_local).to_translation(), dtype=np.float64)
        rp = np.array((arm_obj.matrix_world @ right_upleg.matrix_local).to_translation(), dtype=np.float64)
        right = rp - lp
        right[2] = 0.0
        n = np.linalg.norm(right)
        if n > 1e-5:
            right = right / n
        else:
            right = np.array([-1.0, 0.0, 0.0], dtype=np.float64)
    else:
        right = np.array([-1.0, 0.0, 0.0], dtype=np.float64)

    # In Blender RH Z-up: right x up = forward? Wait:
    # Check: right = (-1, 0, 0), up = (0, 0, 1) -> (-1,0,0) x (0,0,1) = (0, +1, 0) = BACK!
    # Therefore forward = up x right = (0,0,1) x (-1,0,0) = (0, -1, 0) = FRONT!
    fwd = np.cross(up, right)
    fn = np.linalg.norm(fwd)
    fwd = fwd / fn if fn > 1e-5 else np.array([0.0, -1.0, 0.0], dtype=np.float64)
    return right, up, fwd


def measure_hips(
    arm_obj,
    pts_w: np.ndarray,
    weights_map: Dict[str, np.ndarray],
    char_fwd_w: np.ndarray,
    left_upleg,
    right_upleg,
) -> Dict:
    hips_bone = find_bone(arm_obj, ["mixamorig:Hips", "Hips", "Pelvis", "Bip01 Pelvis"])
    if hips_bone is None:
        raise RuntimeError("Missing Hips bone")
    hf = BoneFrameUnity(arm_obj, hips_bone)
    pts_l = hf.points_to_unity_local(pts_w)
    total_n = len(pts_l)

    hip_bone_names = find_bones_matching(arm_obj, ["Hips", "Pelvis", "Spine", "LeftUpLeg", "RightUpLeg", "UpLeg"])
    # Include Spine1/Spine2 only lightly? No — keep core hip/pelvis/thigh + Spine (waist) so floating shoulder capes stay out
    w_hip = sum_weights(weights_map, hip_bone_names, total_n)
    weighted_mask = w_hip >= 0.25

    # Determine bone axis signs matching CharacterWeaponAttachmentController.cs:2287-2290
    if left_upleg is not None:
        lp_w = np.array((arm_obj.matrix_world @ left_upleg.matrix_local).to_translation(), dtype=np.float64)
        left_hip_local = hf.point_to_unity_local(lp_w)
        left_hip_sign_x = 1.0 if left_hip_local[0] >= 0.0 else -1.0
        left_upleg_y = float(left_hip_local[1])
    else:
        left_hip_sign_x = -1.0
        left_upleg_y = -0.06

    fwd_local = hf.dir_to_unity_local(char_fwd_w)
    fwd_sign_z = 1.0 if fwd_local[2] >= 0.0 else -1.0

    # Belt band: y in [-0.04, +0.06] m relative to Hips origin
    belt_y_mask = (pts_l[:, 1] >= -0.04) & (pts_l[:, 1] <= 0.06)
    belt_core = pts_l[belt_y_mask & weighted_mask & (np.abs(pts_l[:, 0]) <= 0.48)]
    belt_all = pts_l[belt_y_mask & (np.abs(pts_l[:, 0]) <= 0.48)]
    if len(belt_core) < 20:
        belt_core = belt_all

    # Check if wide skirts/tassets/belts weighted to Spine1/etc. exist in belt band
    belt_use = belt_core
    hip_half_x = pct(np.abs(belt_use[:, 0]), 95)
    hip_half_x_p98 = pct(np.abs(belt_use[:, 0]), 98)
    hip_half_x_all = pct(np.abs(belt_all[:, 0]), 95)
    hip_left_vals = (-belt_use[:, 0] if left_hip_sign_x < 0 else belt_use[:, 0])
    hip_left_pos = hip_left_vals[hip_left_vals > 0.02]
    hip_right_vals = (belt_use[:, 0] if left_hip_sign_x < 0 else -belt_use[:, 0])
    hip_right_pos = hip_right_vals[hip_right_vals > 0.02]
    hip_left_half_x = pct(hip_left_pos, 95, hip_half_x)
    hip_right_half_x = pct(hip_right_pos, 95, hip_half_x)
    hip_center_x = 0.5 * (pct(belt_use[:, 0], 5) + pct(belt_use[:, 0], 95))

    # Anterior (+fwd) and posterior (-fwd) surfaces
    fwd_vals_belt = belt_use[:, 2] * fwd_sign_z
    hip_fwd_z = pct(fwd_vals_belt[fwd_vals_belt > 0], 95, pct(fwd_vals_belt, 95))
    hip_back_z_belt = pct((-fwd_vals_belt)[(-fwd_vals_belt) > 0], 95, pct(-fwd_vals_belt, 95))

    # Glute/posterior full band y in [-0.08, +0.06]
    glute_mask = (pts_l[:, 1] >= -0.08) & (pts_l[:, 1] <= 0.06) & weighted_mask & (np.abs(pts_l[:, 0]) <= 0.48)
    glute_pts = pts_l[glute_mask] if np.sum(glute_mask) >= 20 else belt_use
    back_vals_glute = -glute_pts[:, 2] * fwd_sign_z
    hip_back_z = pct(back_vals_glute[back_vals_glute > 0], 95, hip_back_z_belt)

    # All-mesh belt width delta check (detects armor/coat flaps weighted to Spine1/Spine2/etc.)
    # Compare weighted vs all-mesh lateral distance with a tight cap excluding T-pose arms/capes
    all_fwd_z = pct((belt_all[:, 2] * fwd_sign_z), 95, hip_fwd_z)
    all_back_z = pct((-belt_all[:, 2] * fwd_sign_z), 95, hip_back_z)

    # Upper-thigh band: y in [-0.18, -0.06] m relative to Hips origin
    thigh_mask = (pts_l[:, 1] >= -0.18) & (pts_l[:, 1] <= -0.06) & weighted_mask & (np.abs(pts_l[:, 0]) <= 0.50)
    thigh_pts = pts_l[thigh_mask]
    if len(thigh_pts) < 20:
        thigh_pts = pts_l[(pts_l[:, 1] >= -0.18) & (pts_l[:, 1] <= -0.06) & (np.abs(pts_l[:, 0]) <= 0.50)]
    thigh_half_x = pct(np.abs(thigh_pts[:, 0]), 95, hip_half_x)
    thigh_left_vals = (-thigh_pts[:, 0] if left_hip_sign_x < 0 else thigh_pts[:, 0])
    thigh_right_vals = (thigh_pts[:, 0] if left_hip_sign_x < 0 else -thigh_pts[:, 0])
    thigh_left_half_x = pct(thigh_left_vals[thigh_left_vals > 0.02], 95, thigh_half_x)
    thigh_right_half_x = pct(thigh_right_vals[thigh_right_vals > 0.02], 95, thigh_half_x)

    # Natural waist/belt height offset from Hips origin:
    # Slice torso/hip lateral half-width from y=-0.04 to +0.16 (step 0.01m).
    # Sword belt rides near the iliac crest / upper hip where torso narrows above pelvis
    # (typically +0.02m..+0.07m above Mixamo Hips origin, below Spine1).
    waist_y_candidates = []
    waist_bone_names = find_bones_matching(arm_obj, ["Hips", "Pelvis", "Spine", "Spine1", "LeftUpLeg", "RightUpLeg"])
    w_waist = sum_weights(weights_map, waist_bone_names, total_n) >= 0.25
    for yi in range(-4, 17):
        y0 = yi * 0.01 - 0.008
        y1 = yi * 0.01 + 0.008
        sl = pts_l[(pts_l[:, 1] >= y0) & (pts_l[:, 1] <= y1) & w_waist & (np.abs(pts_l[:, 0]) <= 0.48)]
        if len(sl) >= 12:
            waist_y_candidates.append((yi * 0.01, pct(np.abs(sl[:, 0]), 95)))

    spine_bone = find_bone(arm_obj, ["mixamorig:Spine", "Spine"])
    spine_y = float(hf.point_to_unity_local(np.array((arm_obj.matrix_world @ spine_bone.matrix_local).to_translation()))[1]) if spine_bone else 0.10

    # Find widest hip level in [-0.04, +0.04] and narrowest waist above it in [+0.02, min(0.16, spine_y + 0.06)]
    max_waist_y = min(0.16, spine_y + 0.06)
    narrow_candidates = [(y, hx) for (y, hx) in waist_y_candidates if 0.02 <= y <= max_waist_y]
    if narrow_candidates:
        waist_min_y, waist_min_hx = min(narrow_candidates, key=lambda t: t[1])
        # Sword belt naturally sits at the upper iliac crest (roughly halfway between Hips
        # and the narrowest ribcage/waist indentation, clamped cleanly to [0.02, 0.08]m).
        #Wait: if waist_min_y is already low (e.g. 0.04-0.07), use it directly!
        hip_belt_y = float(np.clip(0.5 * (max(0.0, 0.02) + waist_min_y), 0.02, 0.08))
    else:
        waist_min_y = 0.06
        waist_min_hx = hip_half_x
        hip_belt_y = float(np.clip(spine_y * 0.45, 0.02, 0.07))

    return {
        "boneName": hips_bone.name,
        "worldY": r4(hf.origin[2]),
        "boneLen": r4(hf.length_m),
        "boneLossyScale": round(hf.scale, 6),
        "boneLossyScaleVec": [round(float(x), 6) for x in hf.scale_vec],
        "leftHipSignX": int(left_hip_sign_x),
        "fwdSignZ": int(fwd_sign_z),
        "hipHalfX": r4(hip_half_x),
        "hipHalfXp98": r4(hip_half_x_p98),
        "hipHalfXAllMesh": r4(hip_half_x_all),
        "hipLeftHalfX": r4(hip_left_half_x),
        "hipRightHalfX": r4(hip_right_half_x),
        "hipCenterX": r4(hip_center_x),
        "hipBeltY": r4(hip_belt_y),
        "waistMinY": r4(waist_min_y),
        "waistMinHalfX": r4(waist_min_hx),
        "spineOriginLocalY": r4(spine_y),
        "leftUpLegLocalY": r4(left_upleg_y),
        "hipFwdZ": r4(hip_fwd_z),
        "hipBackZ": r4(hip_back_z),
        "hipBackZBelt": r4(hip_back_z_belt),
        "hipFwdZAllMesh": r4(all_fwd_z),
        "hipBackZAllMesh": r4(all_back_z),
        "thighHalfX": r4(thigh_half_x),
        "thighLeftHalfX": r4(thigh_left_half_x),
        "thighRightHalfX": r4(thigh_right_half_x),
        "beltVertCount": int(len(belt_use)),
        "beltAllVertCount": int(len(belt_all)),
        "thighVertCount": int(len(thigh_pts)),
    }


def measure_spine2(
    arm_obj,
    pts_w: np.ndarray,
    weights_map: Dict[str, np.ndarray],
    char_fwd_w: np.ndarray,
    char_right_w: np.ndarray,
) -> Dict:
    spine2_bone = find_bone(
        arm_obj,
        ["mixamorig:Spine2", "Spine2", "UpperChest", "mixamorig:Spine1", "Spine1", "Chest"],
    )
    if spine2_bone is None:
        raise RuntimeError("Missing Spine2/Spine1/Chest bone")
    sf = BoneFrameUnity(arm_obj, spine2_bone)
    pts_l = sf.points_to_unity_local(pts_w)
    total_n = len(pts_l)

    back_local = sf.dir_to_unity_local(-char_fwd_w)
    back_sign_z = -1.0 if back_local[2] <= 0.0 else 1.0
    right_local = sf.dir_to_unity_local(char_right_w)
    right_sign_x = 1.0 if right_local[0] >= 0.0 else -1.0

    # Find shoulder bone X span so we can exclude T-pose upper arms/elbows/hands
    l_arm = find_bone(arm_obj, ["mixamorig:LeftArm", "LeftArm", "UpperArm_L", "Bip01 L UpperArm"])
    r_arm = find_bone(arm_obj, ["mixamorig:RightArm", "RightArm", "UpperArm_R", "Bip01 R UpperArm"])
    if l_arm is not None and r_arm is not None:
        la_x = abs(float(sf.point_to_unity_local(np.array((arm_obj.matrix_world @ l_arm.matrix_local).to_translation()))[0]))
        ra_x = abs(float(sf.point_to_unity_local(np.array((arm_obj.matrix_world @ r_arm.matrix_local).to_translation()))[0]))
        arm_origin_half_x = 0.5 * (la_x + ra_x)
    else:
        arm_origin_half_x = 0.19

    torso_names = find_bones_matching(
        arm_obj,
        ["Spine", "Spine1", "Spine2", "Chest", "UpperChest", "Neck", "LeftShoulder", "RightShoulder"],
    )
    w_torso = sum_weights(weights_map, torso_names, total_n) >= 0.25

    # Dorsal band: y in [-0.08, +0.12] m relative to Spine2
    y_mask = (pts_l[:, 1] >= -0.08) & (pts_l[:, 1] <= 0.12)
    # Central dorsal strip (|x| <= min(0.18, arm_origin_half_x * 0.90)) avoids pauldrons/arms/wings
    core_x_cap = max(0.12, min(0.18, arm_origin_half_x * 0.95))
    torso_core = pts_l[y_mask & w_torso & (np.abs(pts_l[:, 0]) <= core_x_cap)]
    all_core = pts_l[y_mask & (np.abs(pts_l[:, 0]) <= core_x_cap)]
    torso_wide = pts_l[y_mask & w_torso & (np.abs(pts_l[:, 0]) <= arm_origin_half_x + 0.10)]
    if len(torso_core) < 15:
        torso_core = all_core

    # Signed dorsal depth along character's back direction (-character_forward)
    # In Spine2 local space, back_sign_z is the sign of (-character_forward).z
    back_vals_core = torso_core[:, 2] * back_sign_z
    back_vals_all = all_core[:, 2] * back_sign_z
    front_vals_core = -torso_core[:, 2] * back_sign_z

    back_depth_z = pct(back_vals_core[back_vals_core > 0], 95, pct(back_vals_core, 95))
    back_depth_z_p50 = pct(back_vals_core[back_vals_core > 0], 50, back_depth_z)
    back_depth_z_p98 = pct(back_vals_core[back_vals_core > 0], 98, back_depth_z)
    back_depth_z_all_mesh = pct(back_vals_all[back_vals_all > 0], 95, back_depth_z)
    chest_front_z = pct(front_vals_core[front_vals_core > 0], 95, pct(front_vals_core, 95))

    # Spine center X from torso vertices in dorsal band
    spine_center_x = 0.5 * (pct(torso_wide[:, 0], 5) + pct(torso_wide[:, 0], 95)) if len(torso_wide) >= 15 else 0.0

    # Shoulder half-width: torso/shoulder-weighted vertices in y in [-0.05, +0.20] up to arm_origin + 0.14m
    # (captures wide pauldrons while excluding T-pose elbows/hands!)
    sh_names = find_bones_matching(
        arm_obj,
        ["Spine2", "Chest", "UpperChest", "LeftShoulder", "RightShoulder"],
    )
    w_sh = sum_weights(weights_map, sh_names, total_n) >= 0.25
    sh_cap = arm_origin_half_x + 0.14
    sh_pts = pts_l[(pts_l[:, 1] >= -0.05) & (pts_l[:, 1] <= 0.20) & w_sh & (np.abs(pts_l[:, 0]) <= sh_cap)]
    if len(sh_pts) < 15:
        sh_pts = pts_l[(pts_l[:, 1] >= -0.05) & (pts_l[:, 1] <= 0.20) & w_torso & (np.abs(pts_l[:, 0]) <= sh_cap)]
    shoulder_half_x = pct(np.abs(sh_pts[:, 0]), 95, arm_origin_half_x)

    return {
        "boneName": spine2_bone.name,
        "worldY": r4(sf.origin[2]),
        "boneLen": r4(sf.length_m),
        "boneLossyScale": round(sf.scale, 6),
        "boneLossyScaleVec": [round(float(x), 6) for x in sf.scale_vec],
        "backSignZ": int(back_sign_z),
        "rightSignX": int(right_sign_x),
        "backDepthZ": r4(back_depth_z),
        "backDepthZp50": r4(back_depth_z_p50),
        "backDepthZp98": r4(back_depth_z_p98),
        "backDepthZAllMesh": r4(back_depth_z_all_mesh),
        "chestFrontZ": r4(chest_front_z),
        "spineCenterX": r4(spine_center_x),
        "shoulderHalfX": r4(shoulder_half_x),
        "armOriginHalfX": r4(arm_origin_half_x),
        "coreVertCount": int(len(torso_core)),
        "allCoreVertCount": int(len(all_core)),
    }


def measure_hand(
    arm_obj,
    pts_w: np.ndarray,
    weights_map: Dict[str, np.ndarray],
    side: str,  # "Right" or "Left"
) -> Dict:
    prefix = f"mixamorig:{side}Hand"
    hand_bone = find_bone(arm_obj, [prefix, f"{side}Hand", f"Hand_{side[0]}", f"Bip01 {side[0]} Hand"])
    if hand_bone is None:
        return {"found": False}

    hframe = BoneFrameUnity(arm_obj, hand_bone)
    pts_l = hframe.points_to_unity_local(pts_w)
    total_n = len(pts_l)

    mid1 = find_bone(arm_obj, [f"{prefix}Middle1", f"{side}HandMiddle1", f"Bip01 {side[0]} Finger2"])
    idx1 = find_bone(arm_obj, [f"{prefix}Index1", f"{side}HandIndex1", f"Bip01 {side[0]} Finger1"])
    rng1 = find_bone(arm_obj, [f"{prefix}Ring1", f"{side}HandRing1", f"Bip01 {side[0]} Finger3"])
    pnk1 = find_bone(arm_obj, [f"{prefix}Pinky1", f"{side}HandPinky1", f"Bip01 {side[0]} Finger4"])
    thb1 = find_bone(arm_obj, [f"{prefix}Thumb1", f"{side}HandThumb1", f"Bip01 {side[0]} Finger0"])

    knuckle_pts = []
    knuckle_names = []
    for bn, bo in [("Middle1", mid1), ("Index1", idx1)]:
        if bo is not None:
            kp = hframe.point_to_unity_local(np.array((arm_obj.matrix_world @ bo.matrix_local).to_translation()))
            knuckle_pts.append(kp)
            knuckle_names.append(bn)

    if knuckle_pts:
        knuckle_mid = np.mean(np.vstack(knuckle_pts), axis=0)
    else:
        knuckle_mid = np.array([0.0, hframe.length_m, 0.0], dtype=np.float64)

    # Raw skeletal midpoint between wrist (0,0,0) and proximal knuckles (middle/index MCP)
    skel_palm = 0.5 * knuckle_mid
    wrist_to_knuckle_len = float(np.linalg.norm(knuckle_mid))

    # Measure palm mesh cross-section using Hand-weighted vertices around palmY
    hand_names = [hand_bone.name]
    w_hand = sum_weights(weights_map, hand_names, total_n) >= 0.25
    py_lo = max(0.01, skel_palm[1] - 0.022)
    py_hi = max(py_lo + 0.015, skel_palm[1] + 0.022)
    palm_slice = pts_l[w_hand & (pts_l[:, 1] >= py_lo) & (pts_l[:, 1] <= py_hi)]

    if len(palm_slice) < 10:
        # Include slight finger weights only in the metacarpal region
        hand_and_mcp = [hand_bone.name]
        for bo in (mid1, idx1, rng1, pnk1, thb1):
            if bo is not None:
                hand_and_mcp.append(bo.name)
        w_h2 = sum_weights(weights_map, hand_and_mcp, total_n) >= 0.25
        palm_slice = pts_l[w_h2 & (pts_l[:, 1] >= py_lo) & (pts_l[:, 1] <= py_hi)]

    # Exclude outliers from bulky gauntlets? No — gauntlets are real geometry for handWidth/thickness,
    # so use p05..p95 for clean width/thickness without single-spike artifacts.
    if len(palm_slice) >= 8:
        # Determine thumb sign X from Thumb1 bone (fallback expected sign: Right=-1, Left=+1)
        if thb1 is not None:
            thb_l = hframe.point_to_unity_local(np.array((arm_obj.matrix_world @ thb1.matrix_local).to_translation()))
            thumb_sign_x = 1.0 if thb_l[0] >= 0.0 else -1.0
        else:
            thumb_sign_x = 1.0 if side == "Left" else -1.0

        x_lo, x_hi = pct(palm_slice[:, 0], 5), pct(palm_slice[:, 0], 95)
        z_lo, z_hi = pct(palm_slice[:, 2], 5), pct(palm_slice[:, 2], 95)
        hand_width = max(0.0, x_hi - x_lo)
        hand_thickness = max(0.0, z_hi - z_lo)
        palm_mesh_center_x = 0.5 * (x_lo + x_hi)
        palm_mesh_center_z = 0.5 * (z_lo + z_hi)
        # Inner palm surface is along +Z in Unity hand local space (comments lines 1349-1350)
        palm_inner_z = z_hi
        palm_dorsal_z = z_lo
    else:
        thumb_sign_x = 1.0 if side == "Left" else -1.0
        hand_width = 0.0
        hand_thickness = 0.0
        palm_mesh_center_x = float(skel_palm[0])
        palm_mesh_center_z = float(skel_palm[2])
        palm_inner_z = float(skel_palm[2])
        palm_dorsal_z = float(skel_palm[2])

    # Midpoint grip center: X/Y from skeletal wrist->MCP midpoint, Z refined from palm cross-section
    # (also expose raw skelPalm and meshPalmCenterZ / palmInnerZ explicitly!)
    palm_x = float(skel_palm[0])
    palm_y = float(skel_palm[1])
    palm_z = float(palm_mesh_center_z)

    return {
        "found": True,
        "boneName": hand_bone.name,
        "boneLossyScale": round(hframe.scale, 6),
        "boneLen": r4(hframe.length_m),
        "knuckleBonesUsed": knuckle_names,
        "knuckleMid": [r4(knuckle_mid[0]), r4(knuckle_mid[1]), r4(knuckle_mid[2])],
        "wristToKnuckleLen": r4(wrist_to_knuckle_len),
        "palmX": r4(palm_x),
        "palmY": r4(palm_y),
        "palmZ": r4(palm_z),
        "skelPalmZ": r4(skel_palm[2]),
        "meshPalmCenterX": r4(palm_mesh_center_x),
        "meshPalmCenterZ": r4(palm_mesh_center_z),
        "palmInnerSurfaceZ": r4(palm_inner_z),
        "palmDorsalSurfaceZ": r4(palm_dorsal_z),
        "handWidth": r4(hand_width),
        "handThickness": r4(hand_thickness),
        "thumbSignX": int(thumb_sign_x),
        "palmVertCount": int(len(palm_slice)),
    }


def verify_left_forearm(arm_obj, pts_w: np.ndarray, weights_map: Dict[str, np.ndarray], rig_key: str) -> Dict:
    b = find_bone(arm_obj, ["mixamorig:LeftForeArm", "LeftForeArm", "ForeArm_L", "Bip01 L Forearm"])
    ref = CS_FOREARM_REF.get(rig_key)
    if b is None or ref is None:
        return {"ok": False}
    ff = BoneFrameUnity(arm_obj, b)
    pts_l = ff.points_to_unity_local(pts_w)
    w = weights_map.get(b.name)
    if w is None:
        return {"ok": False}
    exp_cx, exp_y, exp_nz = ref
    sel = pts_l[(w > 0.30) & (pts_l[:, 1] >= exp_y - 0.04) & (pts_l[:, 1] <= exp_y + 0.04)]
    if len(sel) < 8:
        sel = pts_l[w > 0.30]
    if len(sel) == 0:
        return {"ok": False}
    cx = 0.5 * (pct(sel[:, 0], 5) + pct(sel[:, 0], 95))
    outer_neg_z = -pct(sel[:, 2], 2)
    return {
        "ok": True,
        "measuredCenterX": r4(cx),
        "csCenterX": r4(exp_cx),
        "diffCenterX": r4(cx - exp_cx),
        "measuredOuterNegZ": r4(outer_neg_z),
        "csOuterNegZ": r4(exp_nz),
        "diffOuterNegZ": r4(outer_neg_z - exp_nz),
        "vertCount": int(len(sel)),
    }


def measure_rig(fbx_path: Path) -> Tuple[str, Dict]:
    rig_key, category = rig_key_and_category(fbx_path)
    is_female = rig_key in FEMALE_CANONICAL_IDS

    clear_scene()
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not arms:
        raise RuntimeError(f"No armature in {fbx_path}")
    if not meshes:
        raise RuntimeError(f"No mesh in {fbx_path}")
    arm_obj = arms[0]
    # Force pure rest/T-pose even if the FBX carries an embedded action/pose
    arm_obj.data.pose_position = "REST"
    bpy.context.view_layer.update()

    pts_w, weights_map = extract_evaluated_vertices_and_weights(meshes)
    if len(pts_w) == 0:
        raise RuntimeError(f"Empty mesh vertices in {fbx_path}")

    left_upleg = find_bone(arm_obj, ["mixamorig:LeftUpLeg", "LeftUpLeg", "UpLeg_L", "Bip01 L Thigh"])
    right_upleg = find_bone(arm_obj, ["mixamorig:RightUpLeg", "RightUpLeg", "UpLeg_R", "Bip01 R Thigh"])
    hips_bone = find_bone(arm_obj, ["mixamorig:Hips", "Hips", "Pelvis", "Bip01 Pelvis"])
    spine2_bone = find_bone(arm_obj, ["mixamorig:Spine2", "Spine2", "UpperChest", "mixamorig:Spine1", "Spine1", "Chest"])

    char_right_w, char_up_w, char_fwd_w = infer_character_world_axes(arm_obj, hips_bone, left_upleg, right_upleg, spine2_bone)

    hips = measure_hips(arm_obj, pts_w, weights_map, char_fwd_w, left_upleg, right_upleg)
    spine2 = measure_spine2(arm_obj, pts_w, weights_map, char_fwd_w, char_right_w)
    right_hand = measure_hand(arm_obj, pts_w, weights_map, "Right")
    left_hand = measure_hand(arm_obj, pts_w, weights_map, "Left")
    forearm_check = verify_left_forearm(arm_obj, pts_w, weights_map, rig_key)

    min_z = float(np.min(pts_w[:, 2]))
    max_z = float(np.max(pts_w[:, 2]))
    total_height = max_z - min_z

    rel_fbx = str(fbx_path.relative_to(REPO_ROOT)).replace("\\", "/")

    entry = {
        "rigId": rig_key,
        "sourceFbx": rel_fbx,
        "category": category,
        "isFemale": is_female,
        "totalHeightM": r4(total_height),
        "vertCount": int(len(pts_w)),
        "meshCount": int(len(meshes)),
        "meshNames": [m.name for m in meshes],
        "hasEmbeddedAction": bool(arm_obj.animation_data and arm_obj.animation_data.action),
        "charForwardBlenderWorld": [r4(x) for x in char_fwd_w],
        "charRightBlenderWorld": [r4(x) for x in char_right_w],
        "hips": hips,
        "spine2": spine2,
        "rightHand": right_hand,
        "leftHand": left_hand,
        "leftForearmCheck": forearm_check,
    }
    return rig_key, entry


def collect_all_48_fbxs() -> List[Path]:
    fbxs = sorted(CHARS_DIR.rglob("*.fbx"))
    return fbxs


def summarize(rigs: Dict[str, Dict]) -> Dict:
    def rng(getter):
        vals = [getter(v) for v in rigs.values()]
        min_k = min(rigs.keys(), key=lambda k: getter(rigs[k]))
        max_k = max(rigs.keys(), key=lambda k: getter(rigs[k]))
        return {
            "min": r4(min(vals)),
            "minRig": min_k,
            "max": r4(max(vals)),
            "maxRig": max_k,
            "mean": r4(float(np.mean(vals))),
        }

    cats: Dict[str, int] = {}
    for v in rigs.values():
        cats[v["category"]] = cats.get(v["category"], 0) + 1

    fc_x_diffs = [abs(v["leftForearmCheck"]["diffCenterX"]) for v in rigs.values() if v["leftForearmCheck"].get("ok")]
    fc_z_diffs = [abs(v["leftForearmCheck"]["diffOuterNegZ"]) for v in rigs.values() if v["leftForearmCheck"].get("ok")]

    # Check axis sign consistency across all 48 rigs
    axis_combos = sorted({
        (
            v["hips"]["leftHipSignX"],
            v["hips"]["fwdSignZ"],
            v["spine2"]["backSignZ"],
            v["spine2"]["rightSignX"],
        )
        for v in rigs.values()
    })

    return {
        "countsByCategory": cats,
        "femaleCount": sum(1 for v in rigs.values() if v["isFemale"]),
        "maleCount": sum(1 for v in rigs.values() if not v["isFemale"]),
        "axisSignCombos_leftHip_fwd_back_right": [list(c) for c in axis_combos],
        "ranges": {
            "totalHeightM": rng(lambda v: v["totalHeightM"]),
            "hipHalfX": rng(lambda v: v["hips"]["hipHalfX"]),
            "hipBeltY": rng(lambda v: v["hips"]["hipBeltY"]),
            "hipFwdZ": rng(lambda v: v["hips"]["hipFwdZ"]),
            "hipBackZ": rng(lambda v: v["hips"]["hipBackZ"]),
            "thighHalfX": rng(lambda v: v["hips"]["thighHalfX"]),
            "backDepthZ": rng(lambda v: v["spine2"]["backDepthZ"]),
            "backDepthZAllMesh": rng(lambda v: v["spine2"]["backDepthZAllMesh"]),
            "spineCenterX": rng(lambda v: v["spine2"]["spineCenterX"]),
            "shoulderHalfX": rng(lambda v: v["spine2"]["shoulderHalfX"]),
            "rightHandPalmY": rng(lambda v: v["rightHand"]["palmY"]),
            "rightHandWidth": rng(lambda v: v["rightHand"]["handWidth"]),
            "rightHandThickness": rng(lambda v: v["rightHand"]["handThickness"]),
            "leftHandPalmY": rng(lambda v: v["leftHand"]["palmY"]),
            "leftHandWidth": rng(lambda v: v["leftHand"]["handWidth"]),
            "leftHandThickness": rng(lambda v: v["leftHand"]["handThickness"]),
        },
        "leftForearmCrossCheck": {
            "verifiedCount": len(fc_z_diffs),
            "meanAbsDiffCenterX": r4(float(np.mean(fc_x_diffs))) if fc_x_diffs else None,
            "maxAbsDiffCenterX": r4(float(np.max(fc_x_diffs))) if fc_x_diffs else None,
            "meanAbsDiffOuterNegZ": r4(float(np.mean(fc_z_diffs))) if fc_z_diffs else None,
            "maxAbsDiffOuterNegZ": r4(float(np.max(fc_z_diffs))) if fc_z_diffs else None,
        },
        "sanityChecks": {
            "avatar_m01_hipHalfX": rigs["avatar_m01"]["hips"]["hipHalfX"] if "avatar_m01" in rigs else None,
            "avatar_f01_hipHalfX": rigs["avatar_f01"]["hips"]["hipHalfX"] if "avatar_f01" in rigs else None,
            "vanguarda_hipHalfX": rigs["vanguarda"]["hips"]["hipHalfX"] if "vanguarda" in rigs else None,
            "hero_male_backDepthZ": rigs["hero_male"]["spine2"]["backDepthZ"] if "hero_male" in rigs else None,
            "avatar_m01_backDepthZ": rigs["avatar_m01"]["spine2"]["backDepthZ"] if "avatar_m01" in rigs else None,
            "hero_female_backDepthZ": rigs["hero_female"]["spine2"]["backDepthZ"] if "hero_female" in rigs else None,
            "existingHardcodedMaleBackDepthZ": 0.165,
            "existingHardcodedFemaleBackDepthZ": 0.145,
        },
    }


def main() -> None:
    fbxs = collect_all_48_fbxs()
    print(f"[measure_48_rigs] Found {len(fbxs)} character FBX files under {CHARS_DIR}")
    if len(fbxs) != 48:
        print(f"[measure_48_rigs] WARNING: expected 48 FBXs, got {len(fbxs)}")

    rigs: Dict[str, Dict] = {}
    for i, fbx in enumerate(fbxs, 1):
        key, entry = measure_rig(fbx)
        if key in rigs:
            raise RuntimeError(f"Duplicate rig key '{key}' from {fbx}")
        rigs[key] = entry
        h = entry["hips"]
        s = entry["spine2"]
        rh = entry["rightHand"]
        fc = entry["leftForearmCheck"]
        print(
            f"[{i:02d}/{len(fbxs)}] {key:22s} H={entry['totalHeightM']:.2f} "
            f"hipX={h['hipHalfX']:.3f}(all={h['hipHalfXAllMesh']:.3f}) beltY={h['hipBeltY']:+.3f} "
            f"hipFZ={h['hipFwdZ']:.3f} hipBZ={h['hipBackZ']:.3f} thighX={h['thighHalfX']:.3f} | "
            f"backZ={s['backDepthZ']:.3f}(all={s['backDepthZAllMesh']:.3f}) spCX={s['spineCenterX']:+.3f} shX={s['shoulderHalfX']:.3f} | "
            f"rPalm=({rh['palmX']:+.3f},{rh['palmY']:+.3f},{rh['palmZ']:+.3f}) w={rh['handWidth']:.3f} t={rh['handThickness']:.3f} | "
            f"fcDiff=({fc.get('diffCenterX', 0):+.3f},{fc.get('diffOuterNegZ', 0):+.3f})"
        )

    summary = summarize(rigs)
    payload = {
        "metadata": {
            "schemaVersion": "1.0",
            "blenderVersion": bpy.app.version_string,
            "totalRigs": len(rigs),
            "coordinateConversion": {
                "blenderWorldToUnityWorld": "(-X_bl_w, +Z_bl_w, -Y_bl_w)",
                "blenderBoneLocalToUnityBoneLocal": "(-x_bl_local, +y_bl_local, +z_bl_local)",
                "verificationNote": (
                    "Verified empirically against CharacterWeaponAttachmentController.ResolveLeftForearmMetrics "
                    "and bone-axis comments (lines 1349-1353, 1477)."
                ),
            },
            "units": "meters (Unity rootScale = 1.0)",
            "summary": summary,
        },
        "aliases": RIG_ALIASES,
        "rigs": rigs,
    }

    OUT_JSON.parent.mkdir(parents=True, exist_ok=True)
    with OUT_JSON.open("w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2, ensure_ascii=False)

    print(f"\n[measure_48_rigs] Wrote {len(rigs)} rigs to {OUT_JSON}")
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
