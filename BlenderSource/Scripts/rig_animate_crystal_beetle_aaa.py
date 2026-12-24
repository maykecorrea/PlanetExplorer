#!/usr/bin/env python3
"""
Rigging AAA e animações realistas para o Besouro de Cristal / Besouro de Cristal Alfa
(Game/Assets/Resources/Models/KharDun/monster_besouro_cristal.fbx).

O que este script corrige:
  - Substitui o antigo esqueleto genérico de 16 ossos (apenas 2 ossos por perna, pés fora do chão
    e apenas 16-21 vértices nas coxas dianteiras!) por uma Armature anatômica de 31 ossos:
      * Tronco/Núcleo (7 ossos): Root, Body, Head, CrystalCluster, Antenna_L, Antenna_R, Abdomen
      * 6 patas de inseto articuladas (24 ossos = 4 por pata):
          Leg_{FL,ML,BL,FR,MR,BR}_{Coxa,Femur,Tibia,Tarsus}
  - Skinning anatômico estrito (carapaça, chifres, cristal e élitros 100% rígidos; cada pata
    dobrando apenas nos pontos reais de Coxa/Joelho/Tornozelo; top-4 normalizado, 0 vértices sem peso).
  - Solver IK analítico 3D em Python para insetos (Coxa yaw/pitch + 2-bone law-of-cosines no plano
    vertical para joelho arqueado pra cima + Tarso nivelado no chão durante apoio).
  - 5 clipes realistas @ 30 FPS preservando exatamente os nomes de take/durações do .fbx.meta:
      * idle   (frames 1..61, 2.00s loop): respiração pesada, varredura de antenas, 6 pés travados.
      * walk   (frames 1..25, 0.80s loop): marcha trípode autêntica (FL+MR+BL vs FR+ML+BR),
                                           passos altos sem patinar, balanço e rolagem do corpo.
      * attack (frames 1..25, 0.80s, impacto 0.45s / frame 14.5): agacha → empina nas 4 patas traseiras
                                           erguendo FL/FR → bote com impacto duplo de patas + chifrada ascendente!
      * hit    (frames 1..13, 0.40s): recuo pesado para trás/lado erguendo as patas dianteiras.
      * death  (frames 1..37, 1.20s): espasmo, capotamento de costas e recolhimento das 6 patas.
"""
import math
import os
from pathlib import Path
from typing import Dict, List, Tuple

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
ORIG_FBX = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/beetle/monster_besouro_cristal_orig.fbx"
)
OUT_FBX = REPO_ROOT / "Game/Assets/Resources/Models/KharDun/monster_besouro_cristal.fbx"
TEX_DIR = REPO_ROOT / "Game/Assets/Resources/Textures/KharDun"
QA_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/beetle/qa_aaa"
)

FPS = 30

# Anatomia medida diretamente na malha (Blender Z-up, frente = -Y, traseira = +Y, lado E = -X, lado D = +X).
# Cada pata tem 5 pontos (4 segmentos): coxa_head -> femur_head -> knee -> ankle -> claw_tip
LEFT_LEGS = {
    "FL": (
        Vector((-0.31, -0.46, 0.52)),  # soquete interno no tórax
        Vector((-0.46, -0.52, 0.52)),  # dobradiça coxa -> fêmur
        Vector((-0.56, -0.66, 0.49)),  # joelho (pico superior do fêmur/tíbia)
        Vector((-0.47, -0.93, 0.16)),  # tornozelo (esporão da tíbia)
        Vector((-0.60, -1.24, 0.01)),  # ponta da garra no chão
    ),
    "ML": (
        Vector((-0.38, -0.08, 0.50)),
        Vector((-0.52, -0.10, 0.50)),
        Vector((-0.68, -0.06, 0.48)),
        Vector((-0.85, +0.18, 0.15)),
        Vector((-1.10, +0.39, 0.01)),
    ),
    "BL": (
        Vector((-0.36, +0.42, 0.48)),
        Vector((-0.48, +0.48, 0.49)),
        Vector((-0.61, +0.58, 0.50)),
        Vector((-0.57, +0.98, 0.16)),
        Vector((-0.79, +1.36, 0.02)),
    ),
}

# Espelho perfeito em X=0 para as 3 patas direitas
def mirror_x(v: Vector) -> Vector:
    return Vector((-v.x, v.y, v.z))

LEG_JOINTS: Dict[str, Tuple[Vector, Vector, Vector, Vector, Vector]] = {}
for k, pts in LEFT_LEGS.items():
    LEG_JOINTS[k] = pts
    rk = k[0] + "R"
    LEG_JOINTS[rk] = tuple(mirror_x(p) for p in pts)  # type: ignore[assignment]

LEG_ORDER = ["FL", "ML", "BL", "FR", "MR", "BR"]
TRIPOD_A = {"FL", "MR", "BL"}
TRIPOD_B = {"FR", "ML", "BR"}

# Eixos centrais
ROOT_HEAD, ROOT_TAIL = Vector((0.0, 0.0, 0.0)), Vector((0.0, 0.0, 0.25))
BODY_HEAD, BODY_TAIL = Vector((0.0, -0.05, 0.58)), Vector((0.0, -0.58, 0.68))
HEAD_HEAD, HEAD_TAIL = Vector((0.0, -0.64, 0.66)), Vector((0.0, -1.28, 1.02))
CRYSTAL_HEAD, CRYSTAL_TAIL = Vector((0.0, -0.78, 1.02)), Vector((0.0, -0.82, 1.50))
ABDOMEN_HEAD, ABDOMEN_TAIL = Vector((0.0, -0.05, 0.68)), Vector((0.0, +0.98, 0.64))
ANT_L_HEAD, ANT_L_TAIL = Vector((-0.16, -0.92, 0.72)), Vector((-0.33, -1.24, 0.55))
ANT_R_HEAD, ANT_R_TAIL = Vector((+0.16, -0.92, 0.72)), Vector((+0.33, -1.24, 0.55))


def smoothstep(e0: float, e1: float, x: float) -> float:
    if abs(e1 - e0) < 1e-8:
        return 1.0 if x >= e1 else 0.0
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3.0 - 2.0 * t)


def seg_dist_t(p: Vector, a: Vector, b: Vector) -> Tuple[float, float]:
    ab = b - a
    lsq = ab.length_squared
    if lsq < 1e-10:
        return (p - a).length, 0.0
    t = max(0.0, min(1.0, (p - a).dot(ab) / lsq))
    return (p - (a + ab * t)).length, t


def leg_bone_names(leg: str) -> Tuple[str, str, str, str]:
    return (f"Leg_{leg}_Coxa", f"Leg_{leg}_Femur", f"Leg_{leg}_Tibia", f"Leg_{leg}_Tarsus")


def build_armature() -> Tuple[bpy.types.Object, Dict[str, Tuple[Vector, Vector]]]:
    specs: List[Tuple[str, str, Vector, Vector, bool]] = [
        ("Root", "", ROOT_HEAD, ROOT_TAIL, False),
        ("Body", "Root", BODY_HEAD, BODY_TAIL, True),
        ("Head", "Body", HEAD_HEAD, HEAD_TAIL, True),
        ("CrystalCluster", "Head", CRYSTAL_HEAD, CRYSTAL_TAIL, True),
        ("Antenna_L", "Head", ANT_L_HEAD, ANT_L_TAIL, True),
        ("Antenna_R", "Head", ANT_R_HEAD, ANT_R_TAIL, True),
        ("Abdomen", "Body", ABDOMEN_HEAD, ABDOMEN_TAIL, True),
    ]
    for leg in LEG_ORDER:
        p0, p1, p2, p3, p4 = LEG_JOINTS[leg]
        b_coxa, b_femur, b_tibia, b_tarsus = leg_bone_names(leg)
        specs.append((b_coxa, "Body", p0, p1, True))
        specs.append((b_femur, b_coxa, p1, p2, True))
        specs.append((b_tibia, b_femur, p2, p3, True))
        specs.append((b_tarsus, b_tibia, p3, p4, True))

    arm_data = bpy.data.armatures.new("Armature")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    ebones = arm_data.edit_bones
    bone_segs: Dict[str, Tuple[Vector, Vector]] = {}
    for name, parent, head, tail, deform in specs:
        b = ebones.new(name)
        b.head = head.copy()
        b.tail = tail.copy()
        b.use_deform = deform
        if parent:
            b.parent = ebones[parent]
        # Roll estável (eixo Z local da pata aponta pra cima; tronco/cabeça Z=+Z)
        b.align_roll(Vector((0.0, 0.0, 1.0)))
        bone_segs[name] = (head.copy(), tail.copy())

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj, bone_segs


def compute_vertex_weights(co: Vector, segs: Dict[str, Tuple[Vector, Vector]]) -> Dict[str, float]:
    """Skinning anatômico preciso:
       - Antenas, cristal, cabeça/chifre, tórax e abdômen/élitros bem separados e rígidos;
       - Cada uma das 6 patas tem seus vértices isolados em Coxa -> Femur -> Tibia -> Tarsus
         com blend suave SOMENTE perto das juntas (zero borracha e zero vértices da casca roubados!)."""
    x, y, z = co.x, co.y, co.z
    ax = abs(x)

    # 1) Pequena ilha bucal solta (X=[-0.09,-0.04], Y=[-0.94,-0.90], Z=[0.46,0.49]) -> Head
    if ax < 0.16 and -1.05 < y < -0.78 and z < 0.56:
        return {"Head": 1.0}

    # 2) Antenas (esquerda/direita) — finas, saem do lado do rosto
    for side, bname, h, t in (("L", "Antenna_L", ANT_L_HEAD, ANT_L_TAIL), ("R", "Antenna_R", ANT_R_HEAD, ANT_R_TAIL)):
        if (side == "L" and x < -0.11) or (side == "R" and x > 0.11):
            if y < -0.82 and 0.42 < z < 0.88:
                d_ant, t_ant = seg_dist_t(co, h, t)
                if d_ant < 0.125 and not (ax > 0.40 and z < 0.54):
                    w_ant = 1.0 - smoothstep(0.0, 0.18, 1.0 - t_ant)
                    if t_ant > 0.16:
                        return {bname: 1.0}
                    return {bname: max(0.0, w_ant), "Head": max(0.0, 1.0 - w_ant)}

    # 3) Verificar proximidade estrita a qualquer uma das 6 patas (SOMENTE fora do casco central!)
    #    Elipse aproximada do casco/barriga (para proteger élitros/tórax/barriga):
    is_core_shell = (z > 0.60) or (ax < 0.34 and -0.46 < y < 0.78) or (z > 0.44 and ax < 0.44 and -0.35 < y < 0.82)
    if not is_core_shell or z < 0.32 or ax > 0.46:
        best_leg = None
        best_dist = 999.0
        best_seg = 0
        best_t = 0.0
        for leg in LEG_ORDER:
            # Lado estrito: nunca mistura perna esquerda com direita
            if leg.endswith("L") and x > 0.02:
                continue
            if leg.endswith("R") and x < -0.02:
                continue
            pts = LEG_JOINTS[leg]
            # Limite radial por segmento (Coxa grossa na base, Tibia média, Tarsus fino)
            max_rads = (0.145, 0.145, 0.135, 0.115)
            # Para Z < 0.28, patas são 100% isoladas no ar: permite raio maior para pegar espinhos da tíbia e garras!
            for s_idx in range(4):
                d_s, t_s = seg_dist_t(co, pts[s_idx], pts[s_idx + 1])
                rad_limit = max_rads[s_idx] + (0.09 if z < 0.28 else 0.0)
                if s_idx == 0 and is_core_shell:
                    continue
                if d_s <= rad_limit and d_s < best_dist:
                    best_dist = d_s
                    best_leg = leg
                    best_seg = s_idx
                    best_t = t_s

        if best_leg is not None:
            names = leg_bone_names(best_leg)
            # Suavização limpa nas articulações (faixa de 0.18 em torno do fim/início de cada osso)
            band = 0.18
            if best_seg == 0:
                if best_t < 0.28:
                    wb = 1.0 - smoothstep(0.0, 0.28, best_t)
                    return {names[0]: 1.0 - wb * 0.65, "Body": wb * 0.65}
                if best_t > 1.0 - band:
                    wt = smoothstep(1.0 - band, 1.0, best_t) * 0.5
                    return {names[0]: 1.0 - wt, names[1]: wt}
                return {names[0]: 1.0}
            elif best_seg == 1:
                if best_t < band:
                    wt = (1.0 - smoothstep(0.0, band, best_t)) * 0.5
                    return {names[1]: 1.0 - wt, names[0]: wt}
                if best_t > 1.0 - band:
                    wt = smoothstep(1.0 - band, 1.0, best_t) * 0.5
                    return {names[1]: 1.0 - wt, names[2]: wt}
                return {names[1]: 1.0}
            elif best_seg == 2:
                if best_t < band:
                    wt = (1.0 - smoothstep(0.0, band, best_t)) * 0.5
                    return {names[2]: 1.0 - wt, names[1]: wt}
                if best_t > 1.0 - band:
                    wt = smoothstep(1.0 - band, 1.0, best_t) * 0.5
                    return {names[2]: 1.0 - wt, names[3]: wt}
                return {names[2]: 1.0}
            else:  # Tarsus (garras no chão!)
                if best_t < band:
                    wt = (1.0 - smoothstep(0.0, band, best_t)) * 0.5
                    return {names[3]: 1.0 - wt, names[2]: wt}
                return {names[3]: 1.0}

    # 4) Tronco superior: Cristal traseiro da cabeça (z > 1.02, -1.04 < y < -0.60, |x| < 0.36)
    if z > 1.00 and -1.06 < y < -0.60 and ax < 0.38:
        tc = smoothstep(0.98, 1.12, z)
        return {"CrystalCluster": tc, "Head": 1.0 - tc} if tc < 0.99 else {"CrystalCluster": 1.0}

    # 5) Cabeça / chifre dianteiro (frente da costura do pronoto y < -0.62)
    #    Observa que os dois chifres curvados do pronoto começam em y ~ -0.35 e apontam para y ~ -0.85 com |x| > 0.24 e z > 1.08!
    is_pronotum_horns = (z > 1.06 and ax > 0.16 and y > -0.92 and y < -0.30)
    if y < -0.62 and not is_pronotum_horns:
        th = smoothstep(-0.56, -0.72, y)
        return {"Head": th, "Body": 1.0 - th} if th < 0.99 else {"Head": 1.0}

    # 6) Costura Pronoto (Body) <-> Élitros/Abdômen (Abdomen) em y ~ -0.06
    if y > -0.08:
        ta = smoothstep(-0.14, 0.06, y)
        return {"Abdomen": ta, "Body": 1.0 - ta} if ta < 0.99 else {"Abdomen": 1.0}

    return {"Body": 1.0}


def skin_mesh_strict(mesh_obj: bpy.types.Object, arm_obj: bpy.types.Object, segs: Dict[str, Tuple[Vector, Vector]]):
    # Limpa modifiers/groups antigos
    mesh_obj.modifiers.clear()
    mesh_obj.vertex_groups.clear()
    mesh_obj.parent = arm_obj
    mesh_obj.matrix_parent_inverse = Matrix.Identity(4)

    vg_map: Dict[str, bpy.types.VertexGroup] = {}
    for b in arm_obj.data.bones:
        if b.use_deform:
            vg_map[b.name] = mesh_obj.vertex_groups.new(name=b.name)

    for v in mesh_obj.data.vertices:
        ws = compute_vertex_weights(v.co, segs)
        # Normaliza e mantém top-4
        items = sorted([(k, val) for k, val in ws.items() if val > 1e-4 and k in vg_map], key=lambda kv: -kv[1])[:4]
        if not items:
            items = [("Body", 1.0)]
        total = sum(val for _, val in items)
        for k, val in items:
            vg_map[k].add([v.index], val / total, "REPLACE")

    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True


# ---------------------------------------------------------------------------
# Solver Analítico 3D (Mundo -> PoseBasis) para as 6 patas de inseto
# ---------------------------------------------------------------------------
class BeetleIkRig:
    def __init__(self, arm_obj: bpy.types.Object):
        self.arm = arm_obj
        self.pb = arm_obj.pose.bones
        self.bones = arm_obj.data.bones

        self.body_rest = self.bones["Body"].matrix_local.copy()
        self.body_rest_inv = self.body_rest.inverted()
        self.rest_heads: Dict[str, Vector] = {b.name: b.head_local.copy() for b in self.bones}
        self.rest_tails: Dict[str, Vector] = {b.name: b.tail_local.copy() for b in self.bones}
        self.rest_mats: Dict[str, Matrix] = {b.name: b.matrix_local.copy() for b in self.bones}
        self.rest_dirs: Dict[str, Vector] = {
            b.name: (b.tail_local - b.head_local).normalized() for b in self.bones
        }
        self.leg_lengths: Dict[str, Tuple[float, float, float, float]] = {}
        for leg in LEG_ORDER:
            p0, p1, p2, p3, p4 = LEG_JOINTS[leg]
            self.leg_lengths[leg] = (
                (p1 - p0).length,
                (p2 - p1).length,
                (p3 - p2).length,
                (p4 - p3).length,
            )

    def reset_pose(self):
        for pbone in self.pb:
            pbone.rotation_mode = "QUATERNION"
            pbone.location = Vector((0.0, 0.0, 0.0))
            pbone.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
            pbone.scale = Vector((1.0, 1.0, 1.0))

    @staticmethod
    def _aim_bone_world(pbone: bpy.types.PoseBone, rest_mat: Matrix, head_world: Vector, target_dir: Vector, up_hint: Vector) -> Matrix:
        """Constrói a matriz de mundo da pose do osso mantendo o eixo Y apontando para target_dir e Z alinhado a up_hint."""
        y_axis = target_dir.normalized()
        x_axis = y_axis.cross(up_hint)
        if x_axis.length_squared < 1e-6:
            alt = Vector((1.0, 0.0, 0.0)) if abs(y_axis.x) < 0.8 else Vector((0.0, 1.0, 0.0))
            x_axis = y_axis.cross(alt)
        x_axis.normalize()
        z_axis = x_axis.cross(y_axis).normalized()
        rot = Matrix((
            (x_axis.x, y_axis.x, z_axis.x, 0.0),
            (x_axis.y, y_axis.y, z_axis.y, 0.0),
            (x_axis.z, y_axis.z, z_axis.z, 0.0),
            (0.0, 0.0, 0.0, 1.0),
        ))
        rot.translation = head_world
        return rot

    def set_bone_world_rotation(self, name: str, parent_world: Matrix, target_dir: Vector, head_world: Vector, up_hint: Vector = Vector((0, 0, 1))) -> Matrix:
        """Define rotation_quaternion local (matrix_basis) dado parent_world e direção de mundo desejada."""
        rest_m = self.rest_mats[name]
        parent_name = self.bones[name].parent.name if self.bones[name].parent else None
        parent_rest = self.rest_mats[parent_name] if parent_name else Matrix.Identity(4)
        # No Blender: M_world = M_parent_world @ (M_parent_rest^-1 @ M_rest) @ M_basis
        local_rest_offset = parent_rest.inverted() @ rest_m
        desired_world = self._aim_bone_world(self.pb[name], rest_m, head_world, target_dir, up_hint)
        # Mantém a mesma referência de roll do rest pose projetando o eixo Z do rest pose!
        desired_rot = desired_world.to_3x3()
        basis_mat = (parent_world @ local_rest_offset).inverted() @ desired_world
        q = basis_mat.to_quaternion().normalized()
        self.pb[name].rotation_mode = "QUATERNION"
        self.pb[name].rotation_quaternion = q
        return parent_world @ local_rest_offset @ q.to_matrix().to_4x4()

    def set_local_euler(self, name: str, rx_deg: float = 0.0, ry_deg: float = 0.0, rz_deg: float = 0.0):
        q = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), "XYZ").to_quaternion()
        self.pb[name].rotation_mode = "QUATERNION"
        self.pb[name].rotation_quaternion = q

    def set_body_pose(self, offset: Vector, rx_deg: float, ry_deg: float, rz_deg: float) -> Matrix:
        """Define posição/rotação de Body (em relação à pose de repouso) e retorna sua matriz de mundo."""
        # Aplica rotação no espaço da Armature ao redor de BODY_HEAD
        rot_world = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), "XYZ").to_matrix().to_4x4()
        desired = Matrix.Translation(BODY_HEAD + offset) @ rot_world @ Matrix.Translation(-BODY_HEAD) @ self.body_rest
        basis = self.body_rest_inv @ desired
        self.pb["Body"].location = basis.to_translation()
        self.pb["Body"].rotation_mode = "QUATERNION"
        self.pb["Body"].rotation_quaternion = basis.to_quaternion().normalized()
        return desired

    def solve_leg_ik(
        self,
        leg: str,
        body_world: Matrix,
        foot_target: Vector,
        tarsus_pitch_deg: float = 0.0,
        knee_lift_bias: float = 0.25,
    ):
        """Solver IK analítico de 4 segmentos (Coxa -> Femur -> Tibia -> Tarsus):
           - Calcula o ponto do tornozelo acima/atrás de foot_target mantendo o tarso nivelado no chão
             (ou inclinado para baixo no ar durante a passada!);
           - Orienta a Coxa suavemente na direção do alvo (30% do deslocamento);
           - Resolve Fêmur/Tíbia via lei dos cossenos com joelho sempre arqueado PARA CIMA!"""
        b_coxa, b_femur, b_tibia, b_tarsus = leg_bone_names(leg)
        l_coxa, l_femur, l_tibia, l_tarsus = self.leg_lengths[leg]
        p0_r, p1_r, p2_r, p3_r, p4_r = LEG_JOINTS[leg]

        # Transforma âncoras do corpo para o mundo
        body_delta = body_world @ self.body_rest_inv
        p0_w = body_delta @ p0_r

        # Direção do tarso (em repouso -> inclinação desejada no plano vertical)
        tarsus_dir_rest = (p4_r - p3_r)
        horiz = Vector((tarsus_dir_rest.x, tarsus_dir_rest.y, 0.0))
        if horiz.length < 1e-4:
            horiz = Vector((-1.0 if leg.endswith("L") else 1.0, 0.0, 0.0))
        horiz.normalize()
        # Se a pata estiver no ar, tarsus aponta suavemente para baixo (tarsus_pitch_deg < 0)
        rest_pitch = math.atan2(tarsus_dir_rest.z, math.hypot(tarsus_dir_rest.x, tarsus_dir_rest.y))
        pitch = rest_pitch + math.radians(tarsus_pitch_deg)
        tarsus_dir = Vector((horiz.x * math.cos(pitch), horiz.y * math.cos(pitch), math.sin(pitch))).normalized()
        ankle_w = foot_target - tarsus_dir * l_tarsus

        # Coxa: mira parcialmente para o tornozelo para manter o encaixe realista
        coxa_rest_dir_w = (body_delta.to_3x3() @ (p1_r - p0_r)).normalized()
        to_ankle = (ankle_w - p0_w)
        to_ankle_dir = to_ankle.normalized() if to_ankle.length > 1e-4 else coxa_rest_dir_w
        coxa_dir = coxa_rest_dir_w.lerp(to_ankle_dir, 0.34).normalized()
        p1_w = p0_w + coxa_dir * l_coxa

        # 2-bone IK (Femur + Tibia) de p1_w até ankle_w
        vec = ankle_w - p1_w
        dist = vec.length
        max_reach = (l_femur + l_tibia) * 0.992
        min_reach = abs(l_femur - l_tibia) + 0.04
        clamped = max(min_reach, min(max_reach, dist))
        u_dir = vec / dist if dist > 1e-5 else Vector((0.0, 0.0, -1.0))
        # Plano de dobra: joelho SEMPRE arqueado para CIMA (+Z) e levemente para fora
        out_hint = Vector((-1.0 if leg.endswith("L") else 1.0, 0.0, 0.0))
        bend_hint = (Vector((0.0, 0.0, 1.0)) + out_hint * knee_lift_bias).normalized()
        # Projeção ortogonal a u_dir
        pole_n = bend_hint - u_dir * bend_hint.dot(u_dir)
        if pole_n.length < 1e-4:
            pole_n = Vector((0.0, 0.0, 1.0))
        pole_n.normalize()

        cos_a = (l_femur * l_femur + clamped * clamped - l_tibia * l_tibia) / (2.0 * l_femur * clamped)
        cos_a = max(-1.0, min(1.0, cos_a))
        sin_a = math.sqrt(max(0.0, 1.0 - cos_a * cos_a))
        knee_w = p1_w + (u_dir * cos_a + pole_n * sin_a) * l_femur
        # Se dist excedeu o alcance, re-ajusta ankle/foot suavemente ao longo do alcance
        ankle_eff = p1_w + u_dir * clamped

        # Orienta cada osso no espaço de mundo preservando o roll natural da perna
        up_leg = Vector((0.0, 0.0, 1.0))
        w_coxa = self.set_bone_world_rotation(b_coxa, body_world, coxa_dir, p0_w, up_leg)
        w_femur = self.set_bone_world_rotation(b_femur, w_coxa, knee_w - p1_w, p1_w, up_leg)
        w_tibia = self.set_bone_world_rotation(b_tibia, w_femur, ankle_eff - knee_w, knee_w, up_leg)
        self.set_bone_world_rotation(b_tarsus, w_tibia, tarsus_dir, ankle_eff, up_leg)

    def solve_leg_fk_pose(self, leg: str, body_world: Matrix, c_rot, f_rot, t_rot, ta_rot):
        """Modo FK direto para ataques no ar (pata dianteira golpeando) ou capotamento da morte."""
        b_coxa, b_femur, b_tibia, b_tarsus = leg_bone_names(leg)
        self.set_local_euler(b_coxa, *c_rot)
        self.set_local_euler(b_femur, *f_rot)
        self.set_local_euler(b_tibia, *t_rot)
        self.set_local_euler(b_tarsus, *ta_rot)

    def key_all(self, frame: int):
        for pbone in self.pb:
            pbone.keyframe_insert(data_path="rotation_quaternion", frame=frame)
            if pbone.name == "Body":
                pbone.keyframe_insert(data_path="location", frame=frame)


def create_action(arm_obj: bpy.types.Object, name: str) -> bpy.types.Action:
    act = bpy.data.actions.new(name=name)
    act.use_fake_user = True
    arm_obj.animation_data.action = act
    return act


def push_to_nla(arm_obj: bpy.types.Object, act: bpy.types.Action):
    track = arm_obj.animation_data.nla_tracks.new()
    track.name = act.name
    strip = track.strips.new(act.name, int(act.frame_range[0]), act)
    strip.action_frame_start = act.frame_range[0]
    strip.action_frame_end = act.frame_range[1]
    arm_obj.animation_data.action = None


def foot_rest(leg: str) -> Vector:
    return LEG_JOINTS[leg][4].copy()


def build_all_animations(arm_obj: bpy.types.Object) -> List[bpy.types.Action]:
    rig = BeetleIkRig(arm_obj)
    arm_obj.animation_data_create()
    actions: List[bpy.types.Action] = []

    # ------------------------------------------------------------------
    # 1. IDLE (frames 1..61 = 2.00s loop @ 30 FPS)
    # ------------------------------------------------------------------
    act_idle = create_action(arm_obj, "idle")
    for f in range(1, 62):
        t = (f - 1) / 60.0
        a = t * 2.0 * math.pi
        rig.reset_pose()
        bob = math.sin(a) * 0.022
        pitch = math.sin(a - 0.5) * 2.1
        roll = math.sin(a * 0.5) * 1.4
        bw = rig.set_body_pose(Vector((0.0, math.sin(a) * 0.012, bob)), pitch, roll, math.sin(a * 0.5) * 1.1)

        # Respiração pesada do abdômen e varredura ameaçadora da cabeça/antenas
        rig.set_local_euler("Abdomen", rx_deg=-math.sin(a) * 3.8, rz_deg=math.sin(a * 0.5) * 1.2)
        rig.set_local_euler("Head", rx_deg=math.sin(a - 0.8) * 5.2 - 1.5, rz_deg=math.sin(a * 1.0) * 4.5)
        rig.set_local_euler("CrystalCluster", rx_deg=math.sin(a * 2.0) * 1.6, ry_deg=math.cos(a * 2.0) * 1.4)
        rig.set_local_euler("Antenna_L", rx_deg=math.sin(a * 2.0) * 11.0, rz_deg=math.cos(a * 1.0) * 14.0)
        rig.set_local_euler("Antenna_R", rx_deg=math.sin(a * 2.0 + 1.1) * 11.0, rz_deg=-math.cos(a * 1.0 + 0.6) * 14.0)

        # 6 patas 100% travadas no chão (Z = 0.01) enquanto o corpo respira por cima!
        for leg in LEG_ORDER:
            rig.solve_leg_ik(leg, bw, foot_rest(leg), tarsus_pitch_deg=0.0)
        rig.key_all(f)
    actions.append(act_idle)
    push_to_nla(arm_obj, act_idle)

    # ------------------------------------------------------------------
    # 2. WALK (frames 1..25 = 0.80s loop @ 30 FPS) — Marcha Trípode Autêntica!
    # ------------------------------------------------------------------
    #   Tripod A: FL, MR, BL  |  Tripod B: FR, ML, BR
    #   Apoio: pata varre para trás linearmente no chão (+Y no Blender pois frente = -Y!)
    #   Balanço: pata sobe em arco parabólico alto (+0.22m), dobra tarso pra baixo e crava à frente!
    act_walk = create_action(arm_obj, "walk")
    stride_half = 0.24  # curso total 0.48 u/ciclo -> passos bem visíveis e fortes!
    lift_height = 0.23
    for f in range(1, 26):
        t = (f - 1) / 24.0
        a = t * 2.0 * math.pi
        rig.reset_pose()
        # Corpo com pulso duplo vertical (1 pico por trípode!), leve roll lateral e pitch de caminhada pesada
        bob = abs(math.sin(a)) * 0.042 - 0.015
        roll = math.sin(a) * 4.2
        pitch = math.cos(a * 2.0) * 2.4 + 1.8
        yaw = math.sin(a) * 3.0
        bw = rig.set_body_pose(Vector((math.sin(a) * 0.025, math.cos(a * 2.0) * 0.018, bob)), pitch, roll, yaw)

        rig.set_local_euler("Abdomen", rx_deg=math.sin(a * 2.0) * 3.2 - 1.5, rz_deg=-math.sin(a) * 3.8)
        rig.set_local_euler("Head", rx_deg=-pitch * 0.65 + math.cos(a * 2.0) * 3.0, rz_deg=-yaw * 0.9)
        rig.set_local_euler("CrystalCluster", rx_deg=math.sin(a * 2.0 + 0.7) * 2.4)
        rig.set_local_euler("Antenna_L", rx_deg=math.sin(a * 2.0) * 14.0 + 4.0, rz_deg=math.sin(a) * 18.0)
        rig.set_local_euler("Antenna_R", rx_deg=math.sin(a * 2.0 + 0.9) * 14.0 + 4.0, rz_deg=math.sin(a + math.pi) * 18.0)

        for leg in LEG_ORDER:
            phase = (t + (0.0 if leg in TRIPOD_A else 0.5)) % 1.0
            base = foot_rest(leg)
            # 0.00..0.52 = APOIO (chão, desliza para +Y); 0.52..1.00 = PASSADA (no ar, vai para -Y)
            if phase < 0.52:
                u = phase / 0.52
                dy = (-stride_half) + (2.0 * stride_half) * u
                dz = 0.0
                dx = 0.0
                tpitch = 0.0
            else:
                u = (phase - 0.52) / 0.48
                # Smoothstep horizontal + arco senoidal bem alto!
                su = u * u * (3.0 - 2.0 * u)
                dy = stride_half - (2.0 * stride_half) * su
                dz = math.sin(u * math.pi) * lift_height
                # Abre levemente a pata para fora durante a passada (mecânica real de escaravelho!)
                dx = (-0.065 if leg.endswith("L") else 0.065) * math.sin(u * math.pi)
                tpitch = -26.0 * math.sin(u * math.pi)
            target = Vector((base.x + dx, base.y + dy, base.z + dz))
            rig.solve_leg_ik(leg, bw, target, tarsus_pitch_deg=tpitch, knee_lift_bias=0.30)
        rig.key_all(f)
    actions.append(act_walk)
    push_to_nla(arm_obj, act_walk)

    # ------------------------------------------------------------------
    # 3. ATTACK (frames 1..25 = 0.80s @ 30 FPS — IMPACTO EM 0.45s = frame 14.5!)
    # ------------------------------------------------------------------
    #   f1..7   (0.00..0.20s): Agacha fundo para trás, abaixa o chifre preparando o bote.
    #   f7..13  (0.20..0.40s): EMPINA brutalmente nas patas ML/MR/BL/BR e ergue FL/FR no ar!
    #   f13..15 (0.40..0.47s): BOTE EXPLOSIVO (-0.34 Y), patada dupla no chão + CHIFRADA ASCENDENTE!
    #   f15..20 (0.47..0.63s): Impacto, recuo/tremor do cristal e estabilização.
    #   f20..25 (0.63..0.80s): Retorno suave exato para a postura idle.
    act_atk = create_action(arm_obj, "attack")
    for f in range(1, 26):
        rig.reset_pose()
        if f <= 7:
            k = smoothstep(1.0, 7.0, float(f))
            body_off = Vector((0.0, 0.16 * k, -0.09 * k))
            b_pitch = -11.0 * k   # inclina cabeça pra baixo (-Y abaixa quando rx < 0? vamos testar signo!)
            b_roll = 0.0
            h_pitch = -18.0 * k   # abaixa o chifre até quase raspar no chão
            abd_pitch = 6.0 * k
            fl_air = 0.0
            lunge = 0.0
            ant_rx = -18.0 * k
            cryst_rx = -4.0 * k
        elif f <= 13:
            k = smoothstep(7.0, 13.0, float(f))
            body_off = Vector((0.0, 0.16 * (1.0 - k) - 0.05 * k, -0.09 * (1.0 - k) + 0.24 * k))
            b_pitch = -11.0 * (1.0 - k) + 25.0 * k   # EMPINA! (frente sobe!)
            b_roll = math.sin(k * math.pi) * 2.5
            h_pitch = -18.0 * (1.0 - k) - 10.0 * k   # mantém chifre engatilhado baixo antes do chicote!
            abd_pitch = 6.0 * (1.0 - k) - 12.0 * k
            fl_air = k
            lunge = k * 0.25
            ant_rx = -18.0 * (1.0 - k) + 28.0 * k
            cryst_rx = 6.0 * k
        elif f <= 15:
            # Chicote explosivo do bote + impacto das patas dianteiras em frame 14.5!
            k = smoothstep(13.0, 14.7, float(f))
            body_off = Vector((0.0, -0.05 - 0.31 * k, 0.24 - 0.28 * k))
            b_pitch = 25.0 * (1.0 - k) - 5.0 * k
            b_roll = 0.0
            h_pitch = -10.0 * (1.0 - k) + 26.0 * k   # CHIFRADA EXPLOSIVA PARA CIMA/FRENTE!
            abd_pitch = -12.0 * (1.0 - k) + 8.0 * k
            fl_air = 1.0 - k
            lunge = 0.25 + 0.75 * k
            ant_rx = 28.0 * (1.0 - k) - 30.0 * k
            cryst_rx = 6.0 * (1.0 - k) - 8.0 * k
        elif f <= 20:
            k = smoothstep(15.0, 20.0, float(f))
            shudder = math.sin((f - 15.0) * 2.4) * (1.0 - k) * 0.015
            body_off = Vector((0.0, -0.36 * (1.0 - k * 0.55), -0.04 * (1.0 - k) + shudder))
            b_pitch = -5.0 * (1.0 - k) + 2.0 * (1.0 - k)
            b_roll = math.sin((f - 15.0) * 2.2) * (1.0 - k) * 3.0
            h_pitch = 26.0 * (1.0 - k) + 4.0 * math.sin(k * math.pi)
            abd_pitch = 8.0 * (1.0 - k)
            fl_air = 0.0
            lunge = 1.0 - k * 0.55
            ant_rx = -30.0 * (1.0 - k)
            cryst_rx = -8.0 * (1.0 - k) + math.sin((f - 15.0) * 3.5) * 4.0 * (1.0 - k)
        else:
            k = smoothstep(20.0, 25.0, float(f))
            body_off = Vector((0.0, -0.16 * (1.0 - k), 0.0))
            b_pitch = 0.0
            b_roll = 0.0
            h_pitch = 0.0
            abd_pitch = 0.0
            fl_air = 0.0
            lunge = 0.45 * (1.0 - k)
            ant_rx = 0.0
            cryst_rx = 0.0

        # NOTA SOBRE SINAL DE RX NO BLENDER (Z-up, frente=-Y):
        # Regra da mão direita em +X: rotação POSITIVA leva +Y -> +Z e -Y -> -Z (abaixa a cabeça)!
        # Portanto para EMPINAR (-Y sobe para +Z), RX deve ser NEGATIVO!
        bw = rig.set_body_pose(body_off, -b_pitch, b_roll, 0.0)
        rig.set_local_euler("Head", rx_deg=-h_pitch)
        rig.set_local_euler("Abdomen", rx_deg=-abd_pitch)
        rig.set_local_euler("CrystalCluster", rx_deg=-cryst_rx)
        rig.set_local_euler("Antenna_L", rx_deg=-ant_rx, rz_deg=18.0 * max(fl_air, lunge * 0.4))
        rig.set_local_euler("Antenna_R", rx_deg=-ant_rx, rz_deg=-18.0 * max(fl_air, lunge * 0.4))

        for leg in LEG_ORDER:
            base = foot_rest(leg)
            if leg in ("FL", "FR"):
                sx = -1.0 if leg == "FL" else 1.0
                if fl_air > 0.01:
                    # Ergue as duas patas dianteiras abertas e flexionadas no ar, prontas para esmagar!
                    target = Vector((
                        base.x + sx * 0.24 * fl_air,
                        base.y + 0.06 * fl_air - 0.14 * lunge,
                        base.z + 0.62 * fl_air,
                    ))
                    rig.solve_leg_ik(leg, bw, target, tarsus_pitch_deg=-38.0 * fl_air, knee_lift_bias=0.55)
                else:
                    # Bate no chão avançado no impacto!
                    target = Vector((
                        base.x + sx * 0.07 * lunge,
                        base.y - 0.22 * lunge,
                        base.z,
                    ))
                    rig.solve_leg_ik(leg, bw, target, tarsus_pitch_deg=0.0, knee_lift_bias=0.30)
            else:
                # As 4 patas de suporte (ML, MR, BL, BR) permanecem 100% CRAVADAS no chão segurando o empinão!
                rig.solve_leg_ik(leg, bw, base, tarsus_pitch_deg=0.0, knee_lift_bias=0.25)
        rig.key_all(f)
    actions.append(act_atk)
    push_to_nla(arm_obj, act_atk)

    # ------------------------------------------------------------------
    # 4. HIT (frames 1..13 = 0.40s @ 30 FPS)
    # ------------------------------------------------------------------
    act_hit = create_action(arm_obj, "hit")
    for f in range(1, 14):
        rig.reset_pose()
        t = (f - 1) / 12.0
        snap = math.sin(t * math.pi)
        peak = smoothstep(0.0, 0.28, t) * (1.0 - smoothstep(0.32, 1.0, t))
        body_off = Vector((0.05 * peak, 0.22 * peak, 0.09 * peak))
        bw = rig.set_body_pose(body_off, -14.0 * peak, 10.0 * peak, -7.0 * peak)
        rig.set_local_euler("Head", rx_deg=-18.0 * peak, rz_deg=11.0 * peak)
        rig.set_local_euler("Abdomen", rx_deg=8.0 * peak)
        rig.set_local_euler("CrystalCluster", rx_deg=7.0 * snap)
        rig.set_local_euler("Antenna_L", rx_deg=-24.0 * peak, rz_deg=22.0 * peak)
        rig.set_local_euler("Antenna_R", rx_deg=-24.0 * peak, rz_deg=-22.0 * peak)

        for leg in LEG_ORDER:
            base = foot_rest(leg)
            if leg in ("FL", "FR"):
                lift = (0.20 if leg == "FL" else 0.12) * peak
                rig.solve_leg_ik(leg, bw, Vector((base.x, base.y + 0.08 * peak, base.z + lift)), tarsus_pitch_deg=-22.0 * peak)
            else:
                rig.solve_leg_ik(leg, bw, base, tarsus_pitch_deg=0.0)
        rig.key_all(f)
    actions.append(act_hit)
    push_to_nla(arm_obj, act_hit)

    # ------------------------------------------------------------------
    # 5. DEATH (frames 1..37 = 1.20s @ 30 FPS — Capota de costas e encolhe patas!)
    # ------------------------------------------------------------------
    act_death = create_action(arm_obj, "death")
    mesh_obj = bpy.data.objects.get("monster_besouro_cristal")
    for f in range(1, 38):
        rig.reset_pose()
        t = (f - 1) / 36.0
        if t < 0.22:
            k = smoothstep(0.0, 0.22, t)
            body_off = Vector((0.0, 0.12 * k, 0.24 * k))
            b_rx = -20.0 * k
            b_ry = -18.0 * k
            h_rx = -16.0 * k
            curl = 0.0
            spasm = math.sin(t * 55.0) * 0.08 * k
        elif t < 0.62:
            k = smoothstep(0.22, 0.62, t)
            # Capota para o lado esquerdo e repousa as costas/élitros no chão (auto-grounding garante minZ >= 0!)
            body_off = Vector((-0.14 * k, 0.12 + 0.08 * k, 0.24 + 0.34 * k + math.sin(k * math.pi) * 0.18))
            b_rx = -20.0 * (1.0 - k) + 6.0 * k
            b_ry = -18.0 * (1.0 - k) - 166.0 * k
            h_rx = -16.0 * (1.0 - k) + 18.0 * k
            curl = k * 0.55
            spasm = math.sin(t * 48.0) * 0.12 * (1.0 - k * 0.5)
        else:
            k = smoothstep(0.62, 1.0, t)
            body_off = Vector((-0.14, 0.20, 0.58 - 0.10 * k))
            b_rx = 6.0 - 2.0 * k
            b_ry = -166.0 - 10.0 * k
            h_rx = 18.0 + 6.0 * k
            curl = 0.55 + 0.45 * k
            spasm = math.sin(t * 36.0) * 0.04 * (1.0 - k)

        bw = rig.set_body_pose(body_off, b_rx, b_ry, 0.0)
        rig.set_local_euler("Head", rx_deg=h_rx)
        rig.set_local_euler("Abdomen", rx_deg=12.0 * curl)
        rig.set_local_euler("Antenna_L", rx_deg=26.0 * curl)
        rig.set_local_euler("Antenna_R", rx_deg=26.0 * curl)

        # Pernas se debatem e depois encolhem bem recolhidas para dentro do tórax!
        for i, leg in enumerate(LEG_ORDER):
            sx = -1.0 if leg.endswith("L") else 1.0
            wig = spasm * (1.0 if i % 2 == 0 else -1.0) * 140.0
            c_rot = (wig * 0.2, 0.0, sx * (-12.0 * curl))
            f_rot = (0.0, sx * (42.0 * curl + wig * 0.35), 0.0)
            t_rot = (0.0, sx * (-68.0 * curl - wig * 0.45), 0.0)
            ta_rot = (0.0, sx * (-45.0 * curl), 0.0)
            rig.solve_leg_fk_pose(leg, bw, c_rot, f_rot, t_rot, ta_rot)

        # Auto-ground exato pela malha avaliada: garante que élitros/cristal/patas NUNCA afundem abaixo de Z = 0!
        if mesh_obj is not None:
            bpy.context.view_layer.update()
            dg = bpy.context.evaluated_depsgraph_get()
            ev = mesh_obj.evaluated_get(dg)
            tmp = ev.to_mesh()
            min_z = min((ev.matrix_world @ v.co).z for v in tmp.vertices)
            ev.to_mesh_clear()
            if min_z < 0.0:
                body_off.z += -min_z
                rig.set_body_pose(body_off, b_rx, b_ry, 0.0)

        rig.key_all(f)
    actions.append(act_death)
    push_to_nla(arm_obj, act_death)

    return actions


def bind_pbr_textures(mesh_obj: bpy.types.Object):
    """Aponta o material para os PNGs reais de Game/Assets/Resources/Textures/KharDun/."""
    mat = bpy.data.materials.get("Mat_monster_besouro_cristal")
    if mat is None:
        mat = bpy.data.materials.new("Mat_monster_besouro_cristal")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    albedo = TEX_DIR / "monster_besouro_cristal_albedo.png"
    normal = TEX_DIR / "monster_besouro_cristal_normal.png"
    emissive = TEX_DIR / "monster_besouro_cristal_emissive.png"
    if albedo.exists():
        tex_a = nt.nodes.new("ShaderNodeTexImage")
        tex_a.image = bpy.data.images.load(str(albedo), check_existing=True)
        nt.links.new(tex_a.outputs["Color"], bsdf.inputs["Base Color"])
    if normal.exists():
        tex_n = nt.nodes.new("ShaderNodeTexImage")
        tex_n.image = bpy.data.images.load(str(normal), check_existing=True)
        tex_n.image.colorspace_settings.name = "Non-Color"
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tex_n.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    if emissive.exists():
        tex_e = nt.nodes.new("ShaderNodeTexImage")
        tex_e.image = bpy.data.images.load(str(emissive), check_existing=True)
        if "Emission Color" in bsdf.inputs:
            nt.links.new(tex_e.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.6
    bsdf.inputs["Roughness"].default_value = 0.36
    bsdf.inputs["Metallic"].default_value = 0.45

    if len(mesh_obj.data.materials) == 0:
        mesh_obj.data.materials.append(mat)
    else:
        mesh_obj.data.materials[0] = mat


def render_qa_sheet(arm_obj: bpy.types.Object, mesh_obj: bpy.types.Object, actions: List[bpy.types.Action]):
    QA_DIR.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x = 640
    scene.render.resolution_y = 460
    scene.render.image_settings.file_format = "PNG"

    # Chão de referência cinza escuro com grade visual para validar que as patas NÃO patinam nem afundam!
    bpy.ops.mesh.primitive_plane_add(size=8.0, location=(0.0, 0.0, -0.002))
    floor = bpy.context.active_object
    floor.name = "QA_Floor"
    fmat = bpy.data.materials.new("QA_Floor_Mat")
    fmat.diffuse_color = (0.14, 0.16, 0.20, 1.0)
    floor.data.materials.append(fmat)

    cam_d = bpy.data.cameras.new("QA_Cam")
    cam_d.lens = 38.0
    cam = bpy.data.objects.new("QA_Cam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam

    def aim_cam(loc, target):
        cam.location = Vector(loc)
        direction = Vector(target) - cam.location
        cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    # Limpa NLA temporariamente só durante os snapshots de QA (depois restaura antes do export? Não: renderizar DEPOIS do export!)
    shots = [
        ("walk", 1, "walk_f01_tripodA_side", (4.0, 0.0, 1.15), (0.0, 0.0, 0.60)),
        ("walk", 7, "walk_f07_swingA_side", (4.0, 0.0, 1.15), (0.0, 0.0, 0.60)),
        ("walk", 13, "walk_f13_tripodB_side", (4.0, 0.0, 1.15), (0.0, 0.0, 0.60)),
        ("walk", 19, "walk_f19_swingB_side", (4.0, 0.0, 1.15), (0.0, 0.0, 0.60)),
        ("attack", 7, "atk_f07_crouch_34", (3.2, -2.5, 1.35), (0.0, -0.1, 0.62)),
        ("attack", 13, "atk_f13_rearup_34", (3.2, -2.5, 1.35), (0.0, -0.1, 0.72)),
        ("attack", 15, "atk_f15_impact_34", (3.2, -2.5, 1.35), (0.0, -0.3, 0.62)),
        ("hit", 5, "hit_f05_recoil_34", (3.2, -2.5, 1.35), (0.0, 0.1, 0.65)),
        ("death", 18, "death_f18_flip_34", (3.6, -2.6, 1.75), (0.0, 0.1, 0.60)),
        ("death", 37, "death_f37_dead_34", (3.6, -2.6, 1.60), (0.0, 0.15, 0.50)),
        ("idle", 1, "idle_f01_front34", (2.8, -2.8, 1.25), (0.0, -0.1, 0.62)),
        ("attack", 13, "atk_f13_rearup_side", (4.1, -0.1, 1.15), (0.0, -0.1, 0.75)),
    ]

    act_map = {a.name: a for a in actions}
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = True
    for act_name, frame, fname, cloc, ctgt in shots:
        arm_obj.animation_data.action = act_map[act_name]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        aim_cam(cloc, ctgt)
        scene.render.filepath = str(QA_DIR / f"{fname}.png")
        bpy.ops.render.render(write_still=True)

    # Render close-up dos ossos nas patas (pose de repouso, In-Front)
    arm_obj.animation_data.action = None
    for pb in arm_obj.pose.bones:
        pb.location = Vector((0, 0, 0))
        pb.rotation_quaternion = Quaternion((1, 0, 0, 0))
    scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.hide_viewport = False
    arm_obj.data.display_type = "OCTAHEDRAL"
    arm_obj.show_in_front = True
    scene.render.filepath = str(QA_DIR / "bones_close_side.png")
    aim_cam((3.8, -0.1, 0.95), (0.0, -0.05, 0.52))
    # Remove QA floor/cam helpers after rendering
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(floor, do_unlink=True)
    bpy.data.objects.remove(cam, do_unlink=True)


def export_and_validate():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.render.fps_base = 1.0

    bpy.ops.import_scene.fbx(filepath=str(ORIG_FBX))
    # Descarta a Armature antiga (2 ossos por perna) e actions antigas
    mesh_obj = bpy.data.objects["monster_besouro_cristal"]
    old_arm = bpy.data.objects.get("Armature")
    mesh_obj.parent = None
    mesh_obj.matrix_world = Matrix.Identity(4)
    mesh_obj.modifiers.clear()
    mesh_obj.vertex_groups.clear()
    if old_arm is not None:
        bpy.data.objects.remove(old_arm, do_unlink=True)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)

    bind_pbr_textures(mesh_obj)
    arm_obj, segs = build_armature()
    skin_mesh_strict(mesh_obj, arm_obj, segs)

    # Verifica pesos de CADA um dos 30 ossos deformadores antes de animar
    counts = {b.name: 0 for b in arm_obj.data.bones if b.use_deform}
    unweighted = 0
    for v in mesh_obj.data.vertices:
        ws = [g for g in v.groups if g.weight > 0.05]
        if not ws:
            unweighted += 1
        else:
            best = max(ws, key=lambda g: g.weight)
            counts[mesh_obj.vertex_groups[best.group].name] += 1
    print("=== SKIN WEIGHT AUDIT (dominant verts) ===")
    for k, c in counts.items():
        print(f"  {k:16s}: {c:5d}")
    print(f"unweighted verts: {unweighted}")
    assert unweighted == 0, "Há vértices sem peso!"

    actions = build_all_animations(arm_obj)

    # Garante NLA tracks ativas e sem Action solta antes de exportar
    arm_obj.animation_data.action = None
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=str(OUT_FBX),
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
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
        apply_scale_options="FBX_SCALE_ALL",
        path_mode="AUTO",
    )
    print(f"Exported AAA FBX to {OUT_FBX} ({OUT_FBX.stat().st_size} bytes)")

    # Renderiza os snapshots QA a partir dos actions gerados
    render_qa_sheet(arm_obj, mesh_obj, actions)

    # Validação final: reimporta o FBX exportado em cena limpa
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(OUT_FBX))
    v_arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    v_mesh = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    assert v_arm is not None and v_mesh is not None
    print("=== RE-IMPORT VALIDATION ===")
    print(f"Armature: {v_arm.name}, bones={len(v_arm.data.bones)}")
    print(f"Mesh: {v_mesh.name}, verts={len(v_mesh.data.vertices)}, vgroups={len(v_mesh.vertex_groups)}")
    for act in bpy.data.actions:
        print(f"  Action: {act.name:20s} range=({act.frame_range[0]:.0f}..{act.frame_range[1]:.0f})")
    assert len(v_arm.data.bones) == 31, f"Esperava 31 ossos, achei {len(v_arm.data.bones)}"
    assert len(bpy.data.actions) == 5, f"Esperava 5 actions, achei {len(bpy.data.actions)}"
    print("ALL ASSERTIONS PASSED!")


if __name__ == "__main__":
    export_and_validate()
