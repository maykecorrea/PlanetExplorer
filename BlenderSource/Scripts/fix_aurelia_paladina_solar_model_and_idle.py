"""
PLANET DISCOVER — Fix Aurelia Solis (Legendary_01_AngelicaSolis / paladina_solar):
  1. Cleanly restores a symmetrical, noble royal cape drape (eliminates the baked
     right-side protruding cape wing and left hem spike without touching armor/body).
  2. Surgically cleans skin weights so the cape follows ONLY Spine2->Spine1->Spine->Hips
     (0.0 weight from arms/forearms/hands/legs), helmet/crown stays rigid on Head,
     waist/hips have zero arm pinch, and front tabard drapes smoothly.
  3. Exports repaired `Legendary_01_AngelicaSolis.fbx` (keeping exact material slot
     `Mat_Legendary_01_AngelicaSolis` and bone hierarchy).
  4. Authors a brand-new razor-straight epic paladin idle `Idle_Authored_paladina_solar.fbx`
     via `arcana_pipeline.idle_core` (Frame 0 T-pose, Frames 1..204 bit-exact loop,
     0.0 mm Foot-IK slide, zero arm/wrist twist, zero cape distortion).
  5. Renders 4-angle verification views (front, left, right, back) for visual QA.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
from typing import Dict, List, Set, Tuple

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline import ANIM_HERO_DIR, PROJECT_ROOT
from arcana_pipeline.idle_core import (
    ArmSpec,
    FingerSpec,
    IdleProfile,
    PoseSpec,
    RigContext,
    author_character_idle,
    upright_spine_eulers,
)

MODEL_FBX = os.path.join(
    PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Legendaries", "Legendary_01_AngelicaSolis.fbx"
)
SOURCE_BLEND = os.path.join(
    PROJECT_ROOT, "BlenderSource", "Characters", "RiggedAll", "Legendary_01_AngelicaSolis_Rigged.blend"
)
ALBEDO_PNG = os.path.join(
    PROJECT_ROOT,
    "Game",
    "Assets",
    "Resources",
    "Models",
    "Characters",
    "Legendaries",
    "Textures",
    "Legendary_01_AngelicaSolis_albedo.png",
)
OUT_IDLE_FBX = os.path.join(ANIM_HERO_DIR, "Idle_Authored_paladina_solar.fbx")


def _smoothstep(edge0: float, edge1: float, x: float) -> float:
    if abs(edge1 - edge0) < 1e-8:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def repair_aurelia_model_fbx(in_fbx: str, out_fbx: str) -> Dict[str, int]:
    """Repair cape drape geometry and skin weights on Legendary_01_AngelicaSolis.fbx."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=in_fbx)

    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = next(o for o in bpy.data.objects if o.type == "MESH")

    # Ensure clean material slot name expected by Legendary_01_AngelicaSolis.fbx.meta externalObjects
    if len(mesh.data.materials) == 0:
        mat = bpy.data.materials.new("Mat_Legendary_01_AngelicaSolis")
        mesh.data.materials.append(mat)
    else:
        mesh.data.materials[0].name = "Mat_Legendary_01_AngelicaSolis"

    mw = mesh.matrix_world.copy()
    mw_inv = mw.inverted()
    me = mesh.data
    n_verts = len(me.vertices)

    # Build vertex adjacency for exact topological BFS & smooth relaxation
    adj: List[List[int]] = [[] for _ in range(n_verts)]
    for e in me.edges:
        a, b = e.vertices[0], e.vertices[1]
        adj[a].append(b)
        adj[b].append(a)

    W = [mw @ v.co for v in me.vertices]

    # ------------------------------------------------------------------
    # 0. EXACT TOPOLOGICAL CAPE IDENTIFICATION (BFS across verified Y=0.155 air gap!)
    #    - Never touches hip armor (|x| <= 0.295, y <= 0.15)
    #    - Never touches thighs, knees, or calves (y <= 0.145)
    #    - Captures 100% of the royal cloak including bottom tip (z down to 0.20)
    #      AND the entire protruding right cape wing (x down to -0.685) & left spike!
    # ------------------------------------------------------------------
    def _cape_bfs_allowed(p: Vector) -> bool:
        x, y, z = p.x, p.y, p.z
        if z >= 1.31:
            return False
        # Exclude outstretched T-pose arms near shoulder height
        if z > 1.14 and abs(x) > 0.22:
            return False
        # Main hanging cloak behind body/legs (clean air gap at y ~ 0.155!)
        if y > 0.152:
            return True
        # Upper-back cloak attachment just below collar (z in [1.05, 1.31])
        if z >= 1.05 and y > 0.130 and abs(x) < 0.23:
            return True
        # Outward-curling wing tip of the right cape flap (strictly outside hip armor minX = -0.284!)
        if x < -0.295 and z < 1.08 and y > -0.04:
            return True
        return False

    cape_verts: Set[int] = set()
    seeds = [i for i, p in enumerate(W) if abs(p.x) < 0.12 and p.y > 0.21 and 0.35 < p.z < 1.05]
    stack = list(seeds)
    cape_verts.update(seeds)
    while stack:
        cur = stack.pop()
        for nb in adj[cur]:
            if nb not in cape_verts and _cape_bfs_allowed(W[nb]):
                cape_verts.add(nb)
                stack.append(nb)

    # ------------------------------------------------------------------
    # 1. SYMMETRICAL ROYAL CAPE DRAPE REPAIR (operates STRICTLY inside cape_verts!)
    # ------------------------------------------------------------------
    moved_cape: Set[int] = set()
    for i in cape_verts:
        p = W[i]
        x, y, z = p.x, p.y, p.z
        if z >= 1.12:
            continue

        # Target symmetrical cloak half-width profile along Z
        t_h = max(0.0, min(1.0, (1.10 - z) / (1.10 - 0.48)))
        max_w = 0.215 + 0.085 * t_h  # 0.215 at upper back -> 0.300 at lower hem
        if z < 0.48:
            t_bot = max(0.0, min(1.0, (0.48 - z) / 0.22))
            max_w = max_w * (1.0 - 0.58 * t_bot)

        ax = abs(x)
        if ax > max_w:
            excess = ax - max_w
            new_ax = max_w + 0.016 * math.tanh(excess / 0.14)
            new_x = math.copysign(new_ax, x)
            target_y = 0.185 + 0.100 * t_h
            pull = _smoothstep(0.0, 0.07, excess)
            new_y = y * (1.0 - pull) + max(y, target_y) * pull
            new_z = z - 0.045 * math.tanh(excess / 0.22) if x < 0 else z
            W[i] = Vector((new_x, new_y, new_z))
            moved_cape.add(i)

    # Expand smooth mask by 2 edge rings strictly inside cape_verts
    smooth_mask: Set[int] = set(moved_cape)
    for _ in range(2):
        extra = set()
        for vi in smooth_mask:
            for nb in adj[vi]:
                if nb in cape_verts and W[nb].z < 1.12:
                    extra.add(nb)
        smooth_mask.update(extra)

    # 8 iterations of gentle tangential Laplacian relaxation strictly inside cape_verts
    for _ in range(8):
        W_next = list(W)
        for vi in smooth_mask:
            nbs = [nb for nb in adj[vi] if nb in cape_verts]
            if not nbs:
                continue
            avg = Vector((0.0, 0.0, 0.0))
            for nb in nbs:
                avg += W[nb]
            avg /= len(nbs)
            lam = 0.42 if vi in moved_cape else 0.20
            p_new = W[vi].lerp(avg, lam)
            if vi in moved_cape and p_new.z < 1.00:
                t_h = max(0.0, min(1.0, (1.10 - p_new.z) / (1.10 - 0.48)))
                min_y = 0.180 + 0.095 * t_h
                if p_new.y < min_y:
                    p_new.y = min_y
            W_next[vi] = p_new
        W = W_next

    for i, wp in enumerate(W):
        me.vertices[i].co = mw_inv @ wp
    me.update()

    # ------------------------------------------------------------------
    # 2. SURGICAL SKIN WEIGHT REPAIR
    #    - Cape (exact BFS sheet): 100% Spine2/Spine1/Spine/Hips only! ZERO arm/hand/leg leakage!
    #    - Helmet/Solar Crown: 100% rigid Head
    #    - Waist/Hip Armor/Torso: strip stray arm/forearm/hand weights
    #    - Front Tabard: Hips-dominant with gentle upper-leg follow, zero arm leakage
    # ------------------------------------------------------------------
    vg_by_name = {vg.name: vg.index for vg in mesh.vertex_groups}
    arm_bones = {
        "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
        "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
    }
    arm_limb_bones = {
        "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
        "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
    }
    leg_bones = {
        "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
        "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
    }

    n_groups = len(mesh.vertex_groups)
    weights = np.zeros((n_verts, n_groups), dtype=np.float64)
    for vi, v in enumerate(me.vertices):
        for g in v.groups:
            if 0 <= g.group < n_groups:
                weights[vi, g.group] = g.weight

    cape_fixed = 0
    head_fixed = 0
    torso_fixed = 0
    tabard_fixed = 0
    weight_modified: Set[int] = set()

    idx_hips = vg_by_name["mixamorig:Hips"]
    idx_spine = vg_by_name["mixamorig:Spine"]
    idx_spine1 = vg_by_name["mixamorig:Spine1"]
    idx_spine2 = vg_by_name["mixamorig:Spine2"]
    idx_head = vg_by_name["mixamorig:Head"]
    idx_luleg = vg_by_name["mixamorig:LeftUpLeg"]
    idx_ruleg = vg_by_name["mixamorig:RightUpLeg"]

    for vi, p in enumerate(W):
        x, y, z = p.x, p.y, p.z

        # (a) Helmet & Solar Crown: 100% rigid Head
        if z > 1.40 and abs(x) < 0.24:
            weights[vi, :] = 0.0
            weights[vi, idx_head] = 1.0
            head_fixed += 1
            continue

        # (b) Exact BFS Back Royal Cloak (all cape vertices down to bottom hem tip!)
        if vi in cape_verts:
            weights[vi, :] = 0.0
            if z >= 1.18:
                t = _smoothstep(1.18, 1.30, z)
                weights[vi, idx_spine2] = 0.65 + 0.35 * t
                weights[vi, idx_spine1] = 0.35 * (1.0 - t)
            elif z >= 1.02:
                t = _smoothstep(1.02, 1.18, z)
                weights[vi, idx_spine2] = 0.65 * t
                weights[vi, idx_spine1] = 0.65 * (1.0 - t) + 0.35 * t
                weights[vi, idx_spine] = 0.35 * (1.0 - t)
            elif z >= 0.84:
                t = _smoothstep(0.84, 1.02, z)
                weights[vi, idx_spine1] = 0.65 * t
                weights[vi, idx_spine] = 0.65 * (1.0 - t) + 0.35 * t
                weights[vi, idx_hips] = 0.35 * (1.0 - t)
            elif z >= 0.60:
                t = _smoothstep(0.60, 0.84, z)
                weights[vi, idx_spine] = 0.65 * t + 0.15 * (1.0 - t)
                weights[vi, idx_hips] = 0.35 * t + 0.85 * (1.0 - t)
            else:
                weights[vi, idx_hips] = 0.90
                weights[vi, idx_spine] = 0.10
            cape_fixed += 1
            weight_modified.add(vi)
            continue

        # (c) Front Royal Tabard: hangs gracefully between legs, Hips-dominant, ZERO arm leakage
        if abs(x) < 0.115 and y < -0.055 and 0.38 < z < 0.88:
            weights[vi, :] = 0.0
            t_low = _smoothstep(0.84, 0.46, z)
            leg_share = 0.22 * t_low
            hip_share = 1.0 - leg_share
            weights[vi, idx_hips] = hip_share
            if x >= 0:
                w_l = 0.5 + 0.5 * min(1.0, x / 0.09)
                weights[vi, idx_luleg] = leg_share * w_l
                weights[vi, idx_ruleg] = leg_share * (1.0 - w_l)
            else:
                w_r = 0.5 + 0.5 * min(1.0, -x / 0.09)
                weights[vi, idx_ruleg] = leg_share * w_r
                weights[vi, idx_luleg] = leg_share * (1.0 - w_r)
            tabard_fixed += 1
            weight_modified.add(vi)
            continue

        # (d) Torso, Waist & Hip Armor: remove stray Arm/ForeArm/Hand contamination
        if abs(x) < 0.225 and 0.64 < z < 1.24:
            removed = 0.0
            for bn in arm_limb_bones:
                gi = vg_by_name.get(bn)
                if gi is not None and weights[vi, gi] > 0.0:
                    removed += weights[vi, gi]
                    weights[vi, gi] = 0.0
            if removed > 1e-4:
                rem_sum = float(weights[vi].sum())
                if rem_sum > 1e-4:
                    weights[vi] /= rem_sum
                else:
                    target_gi = idx_hips if z < 0.90 else (idx_spine if z < 1.05 else idx_spine1)
                    weights[vi, target_gi] = 1.0
                torso_fixed += 1
                weight_modified.add(vi)

    # Smooth transition boundary (strictly inside each surface: NEVER blend cape weights onto legs/hips!)
    for _ in range(3):
        w_next = weights.copy()
        for vi in weight_modified:
            in_cape = vi in cape_verts
            nbs = [nb for nb in adj[vi] if (nb in cape_verts) == in_cape and W[nb].z <= 1.38]
            if not nbs:
                continue
            avg_w = weights[nbs].mean(axis=0)
            blended = 0.65 * weights[vi] + 0.35 * avg_w
            if in_cape:
                for bn in (arm_bones | leg_bones):
                    gi = vg_by_name.get(bn)
                    if gi is not None:
                        blended[gi] = 0.0
            s = float(blended.sum())
            if s > 1e-6:
                w_next[vi] = blended / s
        weights = w_next

    # Clamp to top 4 weights per vertex (Unity maxBonesPerVertex = 4) and write back
    for vg in mesh.vertex_groups:
        vg.remove(list(range(n_verts)))

    for vi in range(n_verts):
        row = weights[vi]
        nz = np.where(row > 0.001)[0]
        if len(nz) == 0:
            mesh.vertex_groups[idx_hips].add([vi], 1.0, "REPLACE")
            continue
        if len(nz) > 4:
            top4 = nz[np.argsort(row[nz])[-4:]]
            vals = row[top4]
            vals = vals / vals.sum()
            nz = top4
        else:
            vals = row[nz]
            vals = vals / vals.sum()
        for gi, wv in zip(nz, vals):
            mesh.vertex_groups[int(gi)].add([vi], float(wv), "REPLACE")

    # Recalculate smooth normals cleanly
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.update_edit_mesh(me)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Export clean Unity FBX
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm

    os.makedirs(os.path.dirname(os.path.abspath(out_fbx)), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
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

    stats = {
        "moved_cape_verts": len(moved_cape),
        "cape_weight_fixed": cape_fixed,
        "head_weight_fixed": head_fixed,
        "torso_weight_fixed": torso_fixed,
        "tabard_weight_fixed": tabard_fixed,
    }
    print("[REPAIRED MODEL]", out_fbx, stats)
    return stats


def eval_paladina_solar_upright(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Aurelia / Angelica Solis (Paladina Solar — Postura Ereta, Nobre e Alinhada):
    - Coluna 100% reta e altiva (peito solar aberto, ombros simétricos recuados, zero curvatura/torção);
    - Base quadrada firme e nivelada no pedestal (0,0 mm de deslize, ambos os saltos apoiados no chão);
    - Braços em guarda nobre e simétrica fora das placas do quadril (zero pinça, zero torção de punho);
    - Respiração serena majestosa (3,4 s), troca de peso orgânica (6,8 s) e olhar vigilante pelo horizonte.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.45)
    l_lag = math.sin(ph * 2.0 - 0.25)
    sway = math.sin(ph + 0.15)
    look = math.sin(ph + 0.65) * 0.72 + math.sin(ph * 2.0 + 1.25) * 0.28
    hs = ctx.hs

    # Grounded, symmetrical paladin stance (both boots planted flat and even!)
    half_x = 0.158 * hs
    l_foot = Vector((+half_x, -0.028 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.024 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: commanding, straight, relaxed outside right hip plate (unarmed-noble & sword-ready)
    r_pos = Vector((
        (-0.318 + sway * 0.004) * hs,
        (-0.082 - b2_lag * 0.006) * hs,
        (0.910 + b2_lag * 0.010) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.36, 0.89, -0.26)).normalized(),
        fingers_dir_w=Vector((0.05, -0.22, -0.97)).normalized(),
        palm_dir_w=Vector((0.96, -0.14, -0.24)).normalized(),
        clav_down_deg=3.4 - b2 * 0.55,
        clav_back_deg=4.8,
        min_elbow_deg=122.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(
            curl_index=38.0 + b2_lag * 3.0,
            curl_mid=44.0 + b2_lag * 3.5,
            curl_ring=50.0 + b2_lag * 3.0,
            curl_pinky=56.0 + b2_lag * 3.0,
            thumb_curl=30.0,
            spread=0.8,
        ),
    )

    # Left arm: noble balanced paladin poise outside left hip plate (clean unarmed & shield-ready)
    l_pos = Vector((
        (+0.312 + sway * 0.004) * hs,
        (-0.135 - l_lag * 0.007) * hs,
        (0.942 + l_lag * 0.011) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.44, 0.86, -0.26)).normalized(),
        fingers_dir_w=Vector((-0.10, -0.36, -0.93)).normalized(),
        palm_dir_w=Vector((-0.95, -0.16, -0.26)).normalized(),
        clav_down_deg=3.4 - b2 * 0.55,
        clav_back_deg=4.8,
        min_elbow_deg=118.0,
        max_elbow_deg=160.0,
        fingers=FingerSpec(
            curl_index=36.0 + l_lag * 3.0,
            curl_mid=42.0 + l_lag * 3.5,
            curl_ring=48.0 + l_lag * 3.0,
            curl_pinky=54.0 + l_lag * 3.0,
            thumb_curl=28.0,
            spread=0.8,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.005 * hs, b2 * 0.0018 * hs, 0.0)),
        hips_yaw_deg=-0.8 + sway * 1.1,
        hips_roll_deg=sway * 0.55,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=8.0,
        right_toe_out_deg=9.0,
        knee_ratio=0.988,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=1.65,
            breath_pitch_amp=0.72,
            roll_amp=0.42,
            yaw_amp=0.58,
        ),
        neck_euler=(-0.8 + b2 * 0.25, sway * 0.28, look * 2.4),
        head_euler=(-1.6 + b2 * 0.45, math.sin(ph + 0.30) * 0.75, look * 6.4),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0022 * hs,
    )


def build_profile() -> IdleProfile:
    return IdleProfile(
        class_id="paladina_solar",
        model_stem="Legendary_01_AngelicaSolis",
        summary_pt=(
            "Aurelia / Angelica Solis (Paladina Solar): postura perfeitamente reta, nobre e simétrica, "
            "capa real sem deformação, pés plantados no chão e braços naturais fora da armadura"
        ),
        stance_half_x=0.158,
        foot_y_offset_l=-0.028,
        foot_y_offset_r=0.024,
        toe_out_l=8.0,
        toe_out_r=9.0,
        eval_pose=eval_paladina_solar_upright,
    )


def render_verification_views(model_fbx: str, anim_fbx: str, render_dir: str, frame: int = 1) -> None:
    os.makedirs(render_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=model_fbx)
    arm_m = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh_obj = next(o for o in bpy.data.objects if o.type == "MESH")

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=anim_fbx)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm_a = next(o for o in new_objs if o.type == "ARMATURE")
    act = arm_a.animation_data.action
    arm_m.animation_data_clear()
    arm_m.animation_data_create()
    arm_m.animation_data.action = act
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)

    # Bind albedo texture
    mat = bpy.data.materials.new("AureliaVerifyMat")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(ALBEDO_PNG)
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)

    scene = bpy.context.scene
    scene.frame_set(frame)
    bpy.context.view_layer.update()

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 460
    scene.render.resolution_y = 600
    scene.world = bpy.data.worlds.new("W")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.08, 0.15, 1.0)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 1.35

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 52
    cam = bpy.data.objects.new("Cam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam

    lt_d = bpy.data.lights.new("Sun", "SUN")
    lt_d.energy = 3.2
    lt = bpy.data.objects.new("Sun", lt_d)
    lt.rotation_euler = (math.radians(42), 0, math.radians(-28))
    scene.collection.objects.link(lt)

    views = [
        ("front", Vector((0.0, -3.25, 0.98))),
        ("left_side", Vector((3.25, 0.0, 0.98))),
        ("right_side", Vector((-3.25, 0.0, 0.98))),
        ("back", Vector((0.0, 3.25, 0.98))),
    ]
    for vname, pos in views:
        cam.location = pos
        direction = Vector((0.0, 0.0, 0.95)) - cam.location
        cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(render_dir, f"aurelia_fixed_f{frame}_{vname}.png")
        bpy.ops.render.render(write_still=True)


def main() -> None:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--in-fbx", default=MODEL_FBX)
    ap.add_argument("--out-fbx", default=MODEL_FBX)
    ap.add_argument("--out-idle-fbx", default=OUT_IDLE_FBX)
    ap.add_argument("--hand-targets-out", default="")
    ap.add_argument("--render-dir", default="")
    args = ap.parse_args(argv)

    repair_aurelia_model_fbx(args.in_fbx, args.out_fbx)

    profile = build_profile()
    result = author_character_idle(
        profile=profile,
        model_fbx=args.out_fbx,
        out_fbx=args.out_idle_fbx,
        strict_invariants=True,
    )
    print("[AUTHORED IDLE METRICS]", json.dumps(result, indent=2, ensure_ascii=False))
    if args.hand_targets_out:
        os.makedirs(os.path.dirname(os.path.abspath(args.hand_targets_out)), exist_ok=True)
        with open(args.hand_targets_out, "w", encoding="utf-8") as wf:
            json.dump(result, wf, indent=2, ensure_ascii=False)

    if args.render_dir:
        render_verification_views(args.out_fbx, args.out_idle_fbx, args.render_dir, frame=1)
        print("[RENDERED VERIFICATION VIEWS]", args.render_dir)


if __name__ == "__main__":
    main()
