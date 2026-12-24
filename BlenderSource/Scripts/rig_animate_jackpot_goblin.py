#!/usr/bin/env python3
"""
Riga e anima o Coletor Dourado (Jackpot Goblin — monster_jackpot_goblin.fbx):
  - Preserva 100% da malha esculpida, UVs, material e GUID .fbx.meta;
  - Cria Armature digitígrado curvado (16 ossos) ajustado à anatomia real do modelo
    (frente = -Y Blender / +Z Unity, costas = +Y com mochila + engrenagens rígidas,
     braço esquerdo +X com manopla rúnica rígida, braço direito -X com saco de loot);
  - Skinning anatômico por região + suavização nas juntas (top-4 normalizado, 0 borracha nas rodas/manopla);
  - Exporta 4 animações Legacy via NLA tracks: Idle, Run (corrida curvada ágil!), Hit, Death;
  - Re-importa o FBX final para validar ossos/clipes e renderiza folha de contato QA em 6 frames.
"""
import math
import os
from pathlib import Path
from typing import Dict, List, Tuple

import bpy
from mathutils import Euler, Vector

REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
ORIG_FBX = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/monster_jackpot_goblin_orig.fbx"
)
OUT_FBX = REPO_ROOT / "Game/Assets/Resources/Models/Monsters/monster_jackpot_goblin.fbx"
ALBEDO_PNG = REPO_ROOT / "Game/Assets/Resources/Textures/Monsters/monster_jackpot_goblin_albedo.png"
QA_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_collector"
)


def seg_dist(p: Vector, a: Vector, b: Vector) -> float:
    ab = b - a
    lsq = ab.length_squared
    if lsq < 1e-10:
        return (p - a).length
    t = max(0.0, min(1.0, (p - a).dot(ab) / lsq))
    return (p - (a + ab * t)).length


def smoothstep(edge0: float, edge1: float, x: float) -> float:
    if abs(edge1 - edge0) < 1e-6:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def build_armature() -> Tuple[bpy.types.Object, Dict[str, Tuple[Vector, Vector]]]:
    # Anatomia medida diretamente na malha (Blender Z-up, frente = -Y, costas = +Y):
    #   Pé D (-X) avançado ~(-0.48, -0.14, 0.02); Pé E (+X) recuado ~(0.20, 0.48, 0.02)
    #   Manopla gigante (+X): x=[0.46, 0.95], z=[0.07, 1.20]
    #   Saco de loot (-X): x=[-0.95, -0.46], z=[0.00, 1.20]
    #   Engrenagens/Mochila (+Y): y>0.16, z>0.72
    specs = [
        # (nome, pai, head, tail, deform)
        ("Root", "", Vector((0.0, 0.05, 0.0)), Vector((0.0, 0.05, 0.18)), False),
        ("Hips", "Root", Vector((-0.04, 0.14, 0.68)), Vector((-0.04, 0.08, 0.84)), True),
        ("Spine", "Hips", Vector((-0.04, 0.08, 0.84)), Vector((-0.04, -0.02, 1.06)), True),
        ("Chest", "Spine", Vector((-0.04, -0.02, 1.06)), Vector((-0.06, -0.18, 1.22)), True),
        ("Head", "Chest", Vector((-0.06, -0.26, 1.08)), Vector((-0.08, -0.68, 1.12)), True),
        ("Backpack", "Chest", Vector((-0.04, 0.22, 1.06)), Vector((-0.04, 0.44, 1.56)), True),
        # Braço esquerdo (+X) com manopla pesada rúnica
        ("Arm_L", "Chest", Vector((0.26, 0.06, 1.14)), Vector((0.52, 0.06, 0.96)), True),
        ("Forearm_L", "Arm_L", Vector((0.52, 0.06, 0.96)), Vector((0.72, 0.08, 0.36)), True),
        # Braço direito (-X) com saco de tesouros
        ("Arm_R", "Chest", Vector((-0.28, 0.04, 1.14)), Vector((-0.52, 0.04, 0.96)), True),
        ("Forearm_R", "Arm_R", Vector((-0.52, 0.04, 0.96)), Vector((-0.68, 0.06, 0.42)), True),
        # Perna direita (-X, esculpida à frente)
        ("Thigh_R", "Hips", Vector((-0.22, 0.08, 0.68)), Vector((-0.36, -0.04, 0.44)), True),
        ("Shin_R", "Thigh_R", Vector((-0.36, -0.04, 0.44)), Vector((-0.34, 0.26, 0.22)), True),
        ("Foot_R", "Shin_R", Vector((-0.34, 0.26, 0.22)), Vector((-0.48, -0.18, 0.04)), True),
        # Perna esquerda (+X, esculpida atrás)
        ("Thigh_L", "Hips", Vector((0.18, 0.18, 0.68)), Vector((0.28, 0.20, 0.44)), True),
        ("Shin_L", "Thigh_L", Vector((0.28, 0.20, 0.44)), Vector((0.24, 0.42, 0.24)), True),
        ("Foot_L", "Shin_L", Vector((0.24, 0.42, 0.24)), Vector((0.18, 0.50, 0.04)), True),
    ]

    arm_data = bpy.data.armatures.new("JackpotGoblin_Armature")
    arm_obj = bpy.data.objects.new("JackpotGoblin_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    ebones = arm_data.edit_bones
    bone_segs: Dict[str, Tuple[Vector, Vector]] = {}
    for name, parent, head, tail, deform in specs:
        b = ebones.new(name)
        b.head = head
        b.tail = tail
        b.use_deform = deform
        b.roll = 0.0
        if parent:
            b.parent = ebones[parent]
        bone_segs[name] = (head.copy(), tail.copy())

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj, bone_segs


def compute_vertex_weights(co: Vector, segs: Dict[str, Tuple[Vector, Vector]]) -> Dict[str, float]:
    """Skinning anatômico determinístico: rodas/mochila, cabeça, manopla e saco ficam rígidos; pernas/tronco dobram limpos."""
    x, y, z = co.x, co.y, co.z

    # 1) Engrenagens & mochila nas costas -> rígido no Backpack (zero efeito borracha!)
    if (z > 1.28 and y > -0.14) or (y > 0.23 and z > 0.72 and abs(x) < 0.47):
        blend_chest = 0.0
        if z < 1.32 and y < 0.30:
            blend_chest = 0.35 * (1.0 - smoothstep(0.22, 0.30, y))
        return {"Backpack": 1.0 - blend_chest, "Chest": blend_chest} if blend_chest > 0.01 else {"Backpack": 1.0}

    # 2) Cabeça / focinho / chifres -> rígido na Head com transição suave no pescoço
    if y < -0.32 and z > 0.76 and abs(x) < 0.32:
        t_neck = smoothstep(-0.32, -0.44, y)
        return {"Head": max(0.0, t_neck), "Chest": max(0.0, 1.0 - t_neck)} if t_neck < 0.99 else {"Head": 1.0}

    # 3) Braço esquerdo (+X) & manopla rúnica gigante + chaminé traseira (y até 0.58) -> rígida no Forearm_L
    #    (engrenagens traseiras terminam em x=0.394; manopla começa em x=0.46)
    if x > 0.43 and z < 1.24 and y < 0.58:
        t_elbow = smoothstep(1.06, 0.86, z)
        return {"Forearm_L": t_elbow, "Arm_L": 1.0 - t_elbow} if t_elbow < 0.98 else {"Forearm_L": 1.0}

    # 4) Ombro esquerdo (+X)
    if x > 0.25 and z >= 0.84 and y < 0.24:
        t_sh = smoothstep(0.25, 0.44, x)
        return {"Arm_L": t_sh, "Chest": 1.0 - t_sh}

    # 5) Braço direito (-X) & saco de loot -> rígido no Forearm_R abaixo do cotovelo
    #    (pé/perna direita fica em z<0.40, x>-0.68, y<0.36)
    if x < -0.45 and z < 1.24 and z > 0.16 and y < 0.50:
        is_right_leg = (z < 0.40 and x > -0.68 and y < 0.36)
        if not is_right_leg:
            t_elbow = smoothstep(1.06, 0.86, z)
            return {"Forearm_R": t_elbow, "Arm_R": 1.0 - t_elbow} if t_elbow < 0.98 else {"Forearm_R": 1.0}

    # 6) Ombro direito (-X)
    if x < -0.25 and z >= 0.84 and y < 0.24:
        t_sh = smoothstep(-0.25, -0.44, x)
        return {"Arm_R": t_sh, "Chest": 1.0 - t_sh}

    # 7) Pernas digitígradas (separadas estritamente pelo sinal de X!)
    if z < 0.72:
        # Manopla baixa residual (+X fora da área do pé esquerdo)
        if x > 0.35 and y < 0.24:
            return {"Forearm_L": 1.0}

        side = "R" if x < -0.02 else "L"
        d_thigh = seg_dist(co, *segs[f"Thigh_{side}"])
        d_shin = seg_dist(co, *segs[f"Shin_{side}"])
        d_foot = seg_dist(co, *segs[f"Foot_{side}"])

        if z < 0.16:
            return {f"Foot_{side}": 1.0}

        # Pesos inversos nítidos ao longo da perna
        raw = {
            f"Thigh_{side}": 1.0 / ((d_thigh + 0.045) ** 3.0),
            f"Shin_{side}": 1.0 / ((d_shin + 0.045) ** 3.0),
            f"Foot_{side}": 1.0 / ((d_foot + 0.045) ** 3.0),
        }
        if z > 0.56:
            t_hip = smoothstep(0.56, 0.72, z)
            w_leg_scale = 1.0 - t_hip * 0.75
            for k in list(raw.keys()):
                raw[k] *= w_leg_scale
            raw["Hips"] = sum(raw.values()) * (t_hip / max(0.25, 1.0 - t_hip))
        total = sum(raw.values())
        top = sorted(raw.items(), key=lambda kv: kv[1], reverse=True)[:4]
        s = sum(v for _, v in top)
        return {k: v / s for k, v in top if v / s > 0.005}

    # 8) Tronco (Hips / Spine / Chest)
    raw_t = {
        "Hips": 1.0 / ((seg_dist(co, *segs["Hips"]) + 0.07) ** 2.6),
        "Spine": 1.0 / ((seg_dist(co, *segs["Spine"]) + 0.07) ** 2.6),
        "Chest": 1.0 / ((seg_dist(co, *segs["Chest"]) + 0.07) ** 2.6),
    }
    top = sorted(raw_t.items(), key=lambda kv: kv[1], reverse=True)[:3]
    s = sum(v for _, v in top)
    return {k: v / s for k, v in top if v / s > 0.005}


def skin_mesh(mesh_obj: bpy.types.Object, arm_obj: bpy.types.Object, segs: Dict[str, Tuple[Vector, Vector]]) -> None:
    mesh_obj.vertex_groups.clear()
    vgroups = {name: mesh_obj.vertex_groups.new(name=name) for name in segs if name != "Root"}
    for v in mesh_obj.data.vertices:
        weights = compute_vertex_weights(v.co, segs)
        for bname, w in weights.items():
            if w > 0.001 and bname in vgroups:
                vgroups[bname].add([v.index], w, "REPLACE")

    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj


def key_pose(arm_obj: bpy.types.Object, frame: int, loc_map: Dict[str, Tuple[float, float, float]], rot_deg_map: Dict[str, Tuple[float, float, float]]) -> None:
    bpy.context.scene.frame_set(frame)
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        l = loc_map.get(pb.name, (0.0, 0.0, 0.0))
        r = rot_deg_map.get(pb.name, (0.0, 0.0, 0.0))
        pb.location = l
        pb.rotation_euler = Euler((math.radians(r[0]), math.radians(r[1]), math.radians(r[2])), "XYZ")
        pb.keyframe_insert(data_path="location", frame=frame)
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)


def finalize_action_to_nla(arm_obj: bpy.types.Object, action: bpy.types.Action, start_frame: int) -> None:
    for fc in action.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "BEZIER"
            kp.handle_left_type = "AUTO_CLAMPED"
            kp.handle_right_type = "AUTO_CLAMPED"
    track = arm_obj.animation_data.nla_tracks.new()
    track.name = action.name
    strip = track.strips.new(action.name, start_frame, action)
    strip.action_frame_start = action.frame_range[0]
    strip.action_frame_end = action.frame_range[1]
    arm_obj.animation_data.action = None


def author_animations(arm_obj: bpy.types.Object) -> List[bpy.types.Action]:
    arm_obj.animation_data_create()
    actions: List[bpy.types.Action] = []

    # 1) IDLE (48 frames, loop): agachado espreitando, respirando, olhando em volta, saco e mochila pulsando!
    act_idle = bpy.data.actions.new("Idle")
    arm_obj.animation_data.action = act_idle
    for f in (1, 13, 25, 37, 49):
        ph = ((f - 1) / 48.0) * math.tau
        s = math.sin(ph)
        s2 = math.sin(ph * 2.0)
        key_pose(
            arm_obj, f,
            loc_map={"Hips": (0.0, 0.0, -0.045 + 0.018 * s)},
            rot_deg_map={
                "Hips": (6.0 + 1.5 * s, 0.0, 2.0 * s),
                "Spine": (8.0 + 2.0 * s, 0.0, 0.0),
                "Chest": (6.0 + 1.5 * s, 0.0, -2.5 * s),
                "Head": (4.0 + 2.5 * s2, 0.0, 10.0 * math.sin(ph + 0.4)),
                "Backpack": (2.5 * s, 2.0 * s2, 0.0),
                "Arm_L": (4.0 + 3.0 * s, 0.0, 2.5 * s),
                "Forearm_L": (-8.0 + 3.0 * s, 0.0, 0.0),
                "Arm_R": (6.0 - 3.0 * s, 0.0, -2.5 * s),
                "Forearm_R": (-10.0 + 4.0 * s2, 0.0, 3.0 * s),
                # Compensa levemente a pose de passo para parecer agachado equilibrado
                "Thigh_R": (-6.0 - 2.0 * s, 0.0, 0.0),
                "Shin_R": (8.0 + 2.0 * s, 0.0, 0.0),
                "Foot_R": (-2.0, 0.0, 0.0),
                "Thigh_L": (10.0 - 2.0 * s, 0.0, 0.0),
                "Shin_L": (4.0 + 2.0 * s, 0.0, 0.0),
                "Foot_L": (-8.0, 0.0, 0.0),
            },
        )
    finalize_action_to_nla(arm_obj, act_idle, 1)
    actions.append(act_idle)

    # 2) RUN (16 frames, loop @ 24fps = 0.67s): corrida CURVADA frenética de goblin coletor!
    #    Pernas digitígradas alternando bem abertas + braços em contra-balanço + mochila chacoalhando!
    act_run = bpy.data.actions.new("Run")
    arm_obj.animation_data.action = act_run
    for f in (1, 3, 5, 7, 9, 11, 13, 15, 17):
        ph = ((f - 1) / 16.0) * math.tau
        sL = math.sin(ph)
        sR = math.sin(ph + math.pi)
        c2 = math.cos(ph * 2.0)
        # Elevação dupla (2 contatos por ciclo)
        bob = -0.045 + 0.055 * (-c2)
        key_pose(
            arm_obj, f,
            loc_map={"Hips": (0.022 * sL, 0.0, bob)},
            rot_deg_map={
                # Corpo bem inclinado para frente em disparada curvada (olhar para a frente!)
                "Hips": (12.0 + 3.0 * c2, 3.5 * sL, 5.5 * sL),
                "Spine": (10.0 + 2.5 * (-c2), 0.0, -4.5 * sL),
                "Chest": (7.0 + 2.5 * (-c2), 2.5 * sR, -6.0 * sL),
                "Head": (-2.0 + 3.0 * c2, 0.0, 5.0 * sL),
                "Backpack": (4.5 * (-c2), 4.0 * sL, -3.0 * sL),
                # Braços em contra-balanço forte (manopla pesada e saco pulando!)
                "Arm_L": (32.0 * sR, 0.0, 8.0 + 5.0 * sR),
                "Forearm_L": (-26.0 - 12.0 * max(0.0, -sR), 0.0, 0.0),
                "Arm_R": (36.0 * sL, 0.0, -8.0 - 6.0 * sL),
                "Forearm_R": (-22.0 - 14.0 * max(0.0, sL), 0.0, 7.0 * sR),
                # Pernas digitígradas com passada ampla e dobra de joelho/tornozelo
                "Thigh_R": (38.0 * sR - 14.0, 0.0, 0.0),
                "Shin_R": (26.0 + 30.0 * max(0.0, -sR), 0.0, 0.0),
                "Foot_R": (-16.0 - 20.0 * max(0.0, sR) + 18.0 * max(0.0, -sR), 0.0, 0.0),
                "Thigh_L": (38.0 * sL + 8.0, 0.0, 0.0),
                "Shin_L": (24.0 + 30.0 * max(0.0, -sL), 0.0, 0.0),
                "Foot_L": (-14.0 - 20.0 * max(0.0, sL) + 18.0 * max(0.0, -sL), 0.0, 0.0),
            },
        )
    finalize_action_to_nla(arm_obj, act_run, 1)
    actions.append(act_run)

    # 3) HIT (12 frames, once): tranco compacto de impacto para trás (sem abrir junta do pescoço)
    act_hit = bpy.data.actions.new("Hit")
    arm_obj.animation_data.action = act_hit
    hit_frames = [
        (1, (0.0, 0.0, -0.04), {"Hips": (8, 0, 0), "Spine": (8, 0, 0), "Chest": (5, 0, 0), "Head": (0, 0, 0)}),
        (4, (0.0, 0.05, -0.06), {"Hips": (-4, 0, -4), "Spine": (-9, 3, -6), "Chest": (-9, 4, -7), "Head": (-8, 0, 8), "Arm_L": (-24, 0, 16), "Arm_R": (-28, 0, -18), "Backpack": (-8, 5, 0)}),
        (8, (0.0, 0.02, -0.05), {"Hips": (3, 0, -2), "Spine": (2, 2, -2), "Chest": (1, 2, -2), "Head": (-3, 0, 3), "Arm_L": (-10, 0, 6), "Arm_R": (-12, 0, -8)}),
        (13, (0.0, 0.0, -0.04), {"Hips": (8, 0, 0), "Spine": (8, 0, 0), "Chest": (5, 0, 0), "Head": (0, 0, 0)}),
    ]
    for f, hloc, rmap in hit_frames:
        key_pose(arm_obj, f, {"Hips": hloc}, rmap)
    finalize_action_to_nla(arm_obj, act_hit, 1)
    actions.append(act_hit)

    # 4) DEATH (28 frames, once): cai de joelhos e tomba apoiado no chão (sem afundar no solo)
    act_death = bpy.data.actions.new("Death")
    arm_obj.animation_data.action = act_death
    death_frames = [
        (1, (0.0, 0.0, -0.04), {"Hips": (8, 0, 0), "Spine": (8, 0, 0), "Chest": (5, 0, 0), "Head": (0, 0, 0)}),
        (9, (0.0, 0.06, -0.18), {"Hips": (22, 6, 10), "Spine": (18, 5, 6), "Chest": (10, 4, 6), "Head": (10, 0, -10), "Thigh_R": (-38, 0, 0), "Shin_R": (58, 0, 0), "Thigh_L": (-32, 0, 0), "Shin_L": (54, 0, 0), "Arm_L": (-24, 0, 18), "Arm_R": (-28, 0, -20)}),
        (20, (0.04, 0.10, -0.31), {"Hips": (62, 16, 18), "Spine": (12, 6, 5), "Chest": (8, 3, 5), "Head": (14, 0, -12), "Thigh_R": (-28, 0, 8), "Shin_R": (42, 0, 0), "Thigh_L": (-16, 0, -8), "Shin_L": (36, 0, 0), "Arm_L": (-40, 0, 26), "Arm_R": (-38, 0, -28)}),
        (29, (0.06, 0.12, -0.34), {"Hips": (74, 18, 20), "Spine": (10, 6, 4), "Chest": (7, 3, 4), "Head": (16, 0, -14), "Thigh_R": (-22, 0, 10), "Shin_R": (32, 0, 0), "Thigh_L": (-10, 0, -10), "Shin_L": (26, 0, 0), "Arm_L": (-46, 0, 28), "Arm_R": (-42, 0, -30)}),
    ]
    for f, hloc, rmap in death_frames:
        key_pose(arm_obj, f, {"Hips": hloc}, rmap)
    finalize_action_to_nla(arm_obj, act_death, 1)
    actions.append(act_death)

    return actions


def render_qa_sheet(arm_obj: bpy.types.Object, mesh_obj: bpy.types.Object, actions: List[bpy.types.Action]) -> None:
    QA_DIR.mkdir(parents=True, exist_ok=True)
    # Aplica textura albedo para visualização nítida
    mat = bpy.data.materials.new("QA_Tex")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if ALBEDO_PNG.is_file():
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(str(ALBEDO_PNG))
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)

    sc = bpy.context.scene
    sc.world = bpy.data.worlds.new("QAWorld")
    sc.world.color = (0.14, 0.16, 0.22)
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.color_type = "TEXTURE"
    sc.display.shading.light = "STUDIO"
    sc.render.resolution_x = 360
    sc.render.resolution_y = 360

    cd = bpy.data.cameras.new("QACam")
    cd.type = "ORTHO"
    cd.ortho_scale = 2.65
    co = bpy.data.objects.new("QACam", cd)
    sc.collection.objects.link(co)
    sc.camera = co

    center = Vector((0.0, 0.0, 0.85))
    co.location = (3.4, -1.6, 1.05)  # 3/4 lateral direita mostrando curva do tronco e passada das pernas!
    co.rotation_euler = (center - co.location).to_track_quat("-Z", "Y").to_euler()

    # Desativa NLA durante preview para inspecionar cada Action isolada
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = True

    act_by_name = {a.name: a for a in actions}
    samples = [
        ("Idle_f1", act_by_name["Idle"], 1),
        ("Run_f1", act_by_name["Run"], 1),
        ("Run_f5", act_by_name["Run"], 5),
        ("Run_f13", act_by_name["Run"], 13),
        ("Hit_f4", act_by_name["Hit"], 4),
        ("Death_f29", act_by_name["Death"], 29),
    ]
    paths = []
    for label, act, fr in samples:
        arm_obj.animation_data.action = act
        sc.frame_set(fr)
        p = QA_DIR / f"{label}.png"
        sc.render.filepath = str(p)
        bpy.ops.render.render(write_still=True)
        paths.append((label, p))

    # Reativa NLA para export
    arm_obj.animation_data.action = None
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False

    try:
        from PIL import Image, ImageDraw
        sheet = Image.new("RGB", (3 * 360, 2 * 360), (16, 20, 26))
        draw = ImageDraw.Draw(sheet)
        for i, (label, p) in enumerate(paths):
            im = Image.open(p).convert("RGB")
            x, y = (i % 3) * 360, (i // 3) * 360
            sheet.paste(im, (x, y))
            draw.rectangle([x, y, x + 150, y + 24], fill=(10, 12, 18))
            draw.text((x + 8, y + 6), label, fill=(255, 224, 96))
        out_sheet = QA_DIR / "collector_rig_qa_6frames.png"
        sheet.save(out_sheet)
        print(f"[QA] Saved {out_sheet}")
    except Exception as ex:
        print(f"[QA] Stitch warning: {ex}")


def main() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(ORIG_FBX))
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(mesh_objs) >= 1, "Expected mesh in original FBX"

    bpy.ops.object.select_all(action="DESELECT")
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    for o in list(bpy.context.scene.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)

    mesh_obj = mesh_objs[0]
    arm_obj, segs = build_armature()
    skin_mesh(mesh_obj, arm_obj, segs)
    actions = author_animations(arm_obj)

    # Exporta FBX in-place com todas as 4 ações NLA (Legacy Unity)
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=str(OUT_FBX),
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="AUTO",
    )
    print(f"[EXPORT] Wrote {OUT_FBX} ({OUT_FBX.stat().st_size:,} bytes)")

    render_qa_sheet(arm_obj, mesh_obj, actions)

    # Validação de re-importação!
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(OUT_FBX))
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    acts = [(a.name, tuple(round(v, 1) for v in a.frame_range)) for a in bpy.data.actions]
    print(f"[VERIFY] armatures={len(arms)} bones={len(arms[0].data.bones) if arms else 0} actions={acts}")


if __name__ == "__main__":
    main()
