"""
PLANET DISCOVER — Bespoke Unarmed Personality Idle Authoring Pipeline (Blender -> Unity Mixamo Humanoid)

Cria animações Idle 100% desarmadas, vivas, anatômicas e em loop perfeito (204 quadros @ 30fps, takeName="Scene"),
compatíveis com a personalidade visual de cada personagem:
  - bio_alquimista (Mulher Lótus / Alquimista Botânica)
  - luminar        (Sacerdotisa Celestial / Duplo Halo Dourado)
  - emissario      (Diplomata Vocal / Leque de Tubos Ciano)

Garante:
  - Pés firmes no chão (tornozelos nivelados, sem afundar nem flutuar)
  - Ombros, cotovelos, punhos e todos os 30 ossos dos dedos animados de forma anatômica natural
  - Movimento vivo real ao longo dos 204 quadros (respiração, troca de peso, olhar expressivo, gestual das mãos)
  - Loop periódico exato (quadro 2 == quadro 205)
  - Imprime os HandTargets exatos no espaço Unity para CharacterIdlePersonalityCatalog.cs.

Uso:
  blender --background --python BlenderSource/Scripts/author_unarmed_personality_idles.py
"""

import bpy
import math
import os
import sys
import json
from mathutils import Vector, Quaternion, Matrix, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(os.path.dirname(SCRIPT_DIR))
ANIM_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero")
TPOSE_FBX = os.path.join(ANIM_DIR, "Hero_TPose_Avatar.fbx")
CHAR_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Classes")

FRAME_START = 2
FRAME_END = 205  # 204 quadros @ 30fps (6.80s), igual aos outros Idle_Authored_*.fbx
FPS = 30


def apply_world_rot(arm, pb, axis_world, deg):
    """Aplica rotação de `deg` graus em torno de `axis_world` (Blender world space) mantendo pivô no head do osso."""
    if abs(deg) < 1e-6 or pb is None:
        return
    bpy.context.view_layer.update()
    mw = arm.matrix_world
    mw_inv = mw.inverted()
    # Matriz mundo atual do osso (somente rotação)
    b_world = mw @ pb.matrix
    loc_w, rot_w, sca_w = b_world.decompose()
    q_delta = Quaternion(Vector(axis_world).normalized(), math.radians(deg))
    new_rot_w = q_delta @ rot_w
    new_world = Matrix.Translation(loc_w) @ new_rot_w.to_matrix().to_4x4() @ Matrix.Diagonal(sca_w.to_4d())
    pb.matrix = mw_inv @ new_world
    bpy.context.view_layer.update()


def apply_local_rot(pb, axis_local, deg):
    """Aplica rotação local em torno de um eixo local do osso (+X, +Y twist, +Z)."""
    if abs(deg) < 1e-6 or pb is None:
        return
    pb.rotation_mode = 'QUATERNION'
    q = Quaternion(Vector(axis_local).normalized(), math.radians(deg))
    pb.rotation_quaternion = pb.rotation_quaternion @ q
    bpy.context.view_layer.update()


def pose_fingers(arm, side, curl_index=24.0, curl_mid=28.0, curl_ring=34.0, curl_pinky=40.0, thumb_curl=18.0, spread=0.0):
    """
    Fecha/curva dedos de forma natural e delicada (flexão palmar ao redor do eixo +X/+Z palmar).
    Em Mixamo T-Pose: dedos apontam para +X (Left) / -X (Right); palma aponta para -Z.
    Flexionar dedos para dentro da palma = girar ponta do dedo em direção à palma (eixo +X_local da mão).
    """
    s = "Left" if side == "L" else "Right"
    # Na mão Mixamo: +Y = ao longo do dedo, +Z = para fora da palma (ou -Z = palma) -> verificar sinal via direção da palma
    hand = arm.pose.bones.get(f"mixamorig:{s}Hand")
    if not hand:
        return
    # Eixo de flexão palmar no espaço local de cada falange:
    # No Hero_TPose_Avatar: LeftHandIndex1 +X=[0.45,0.88,-0.13] (frente/trás), +Y=[0.89,-0.43,0.13] (ao longo), +Z=[0.05,-0.18,-0.98] (baixo/palma!)
    # Girar +Y em direção a +Z (baixo/palma): RH em torno de +X leva +Y -> +Z! (Confirmado: Left +X aponta +Y_w; +Y_l x +Z_l = +X_l!)
    # Em RightHandIndex1: +X=[0.34,-0.93,0.14], +Y=[-0.94,-0.33,0.1], +Z=[-0.04,-0.17,-0.99] -> +Y x +Z = +X -> +X leva +Y -> +Z (palma) também!
    fingers = [
        ("Index", curl_index, -spread * 1.0),
        ("Middle", curl_mid, -spread * 0.2),
        ("Ring", curl_ring, spread * 0.4),
        ("Pinky", curl_pinky, spread * 1.1),
    ]
    for fname, total_curl, sp in fingers:
        weights = (0.34, 0.38, 0.28)
        for seg_idx, w in enumerate(weights, start=1):
            pb = arm.pose.bones.get(f"mixamorig:{s}Hand{fname}{seg_idx}")
            if pb:
                apply_local_rot(pb, (1, 0, 0), total_curl * w)
                if seg_idx == 1 and abs(sp) > 0.1:
                    apply_local_rot(pb, (0, 0, 1), sp if side == "L" else -sp)
    # Polegar relaxado em direção à palma
    for seg_idx, w in enumerate((0.40, 0.35, 0.25), start=1):
        pb = arm.pose.bones.get(f"mixamorig:{s}HandThumb{seg_idx}")
        if pb:
            apply_local_rot(pb, (0, 0, 1), (thumb_curl * w) if side == "L" else (-thumb_curl * w))
            apply_local_rot(pb, (1, 0, 0), thumb_curl * w * 0.45)


def pose_arm_natural(arm, side, down_deg, fwd_deg, out_deg, elbow_flex_deg, elbow_in_deg, forearm_twist_deg, wrist_pitch_deg, wrist_yaw_deg):
    """
    Posiciona o braço de forma 100% anatômica a partir da T-Pose canônica:
      - side: 'L' (+X) ou 'R' (-X)
      - down_deg: quanto o braço desce a partir da horizontal T-Pose (ex: 68 = relaxado ao lado, 45 = elevado)
      - fwd_deg: quanto o braço vai para frente (-Y_w)
      - out_deg: abertura lateral extra para fora (evita atravessar quadris/saias!)
      - elbow_flex_deg: flexão natural do cotovelo (sempre para frente/cima!)
      - elbow_in_deg: quanto o antebraço fecha em direção ao centro do corpo
      - forearm_twist_deg: supinação (+) / pronação (-) do antebraço (palma para cima vs para dentro)
      - wrist_pitch_deg / wrist_yaw_deg: pose suave e expressiva do punho
    """
    sgn = 1.0 if side == "L" else -1.0
    s = "Left" if side == "L" else "Right"
    sh = arm.pose.bones.get(f"mixamorig:{s}Shoulder")
    ua = arm.pose.bones.get(f"mixamorig:{s}Arm")
    fa = arm.pose.bones.get(f"mixamorig:{s}ForeArm")
    ha = arm.pose.bones.get(f"mixamorig:{s}Hand")

    # 1. Clavícula desce levemente para ombros relaxados e elegantes (nunca encolhidos!)
    apply_world_rot(arm, sh, (0, 1, 0), sgn * min(10.0, down_deg * 0.14))

    # 2. Braço superior: desce em Y_w, abre ligeiramente (-out_deg), avança em X_w
    eff_down = max(0.0, down_deg - out_deg)
    apply_world_rot(arm, ua, (0, 1, 0), sgn * eff_down)
    apply_world_rot(arm, ua, (1, 0, 0), -fwd_deg)  # -X_w leva -Z -> -Y (para frente!)

    # 3. Cotovelo: dobra para frente (-X_w) e opcionalmente para dentro (+Z_w para R, -Z_w para L)
    apply_world_rot(arm, fa, (1, 0, 0), -elbow_flex_deg)
    if abs(elbow_in_deg) > 1e-4:
        apply_world_rot(arm, fa, (0, 0, 1), -sgn * elbow_in_deg)

    # 4. Pronação / supinação ao longo do eixo do antebraço (+Y local)
    apply_local_rot(fa, (0, 1, 0), sgn * forearm_twist_deg)

    # 5. Punho suave (flexão + desvio radial/ulnar)
    apply_local_rot(ha, (1, 0, 0), wrist_pitch_deg)
    apply_local_rot(ha, (0, 0, 1), sgn * wrist_yaw_deg)


def pose_legs_and_ground(arm, hips_shift_x, hips_shift_y, hips_yaw, hips_roll, hips_pitch,
                         l_out, l_fwd, l_knee, r_out, r_fwd, r_knee, base_ankle_z):
    """Posa quadril e pernas mantendo pés sólidos, nivelados e exatamente apoiados no chão!"""
    hips = arm.pose.bones["mixamorig:Hips"]
    lul, ll, lf = arm.pose.bones["mixamorig:LeftUpLeg"], arm.pose.bones["mixamorig:LeftLeg"], arm.pose.bones["mixamorig:LeftFoot"]
    rul, rl, rf = arm.pose.bones["mixamorig:RightUpLeg"], arm.pose.bones["mixamorig:RightLeg"], arm.pose.bones["mixamorig:RightFoot"]

    # Quadril (rotação)
    apply_world_rot(arm, hips, (0, 0, 1), hips_yaw)
    apply_world_rot(arm, hips, (0, 1, 0), hips_roll)
    apply_world_rot(arm, hips, (1, 0, 0), hips_pitch)

    # Coxas: compensam inclinação do quadril + pose natural elegante (nunca pernas rígidas de boneco!)
    # Em Blender: perna aponta -Z. +X_w leva -Z -> +Y (trás); -X_w leva -Z -> -Y (frente)!
    # +Y_w leva -Z -> -X (dir); -Y_w leva -Z -> +X (esq)!
    apply_world_rot(arm, lul, (0, 1, 0), -(l_out + hips_roll * 0.7))
    apply_world_rot(arm, lul, (1, 0, 0), -(l_fwd + hips_pitch))
    apply_world_rot(arm, lul, (0, 0, 1), -hips_yaw * 0.55 + 6.0)

    apply_world_rot(arm, rul, (0, 1, 0), (r_out - hips_roll * 0.7))
    apply_world_rot(arm, rul, (1, 0, 0), -(r_fwd + hips_pitch))
    apply_world_rot(arm, rul, (0, 0, 1), -hips_yaw * 0.55 - 6.0)

    # Joelhos dobram para trás (+X_w)
    apply_world_rot(arm, ll, (1, 0, 0), l_knee)
    apply_world_rot(arm, rl, (1, 0, 0), r_knee)

    # Tornozelos nivelam a sola do pé paralela ao chão!
    apply_world_rot(arm, lf, (1, 0, 0), -(l_knee - l_fwd) * 0.85)
    apply_world_rot(arm, lf, (0, 1, 0), l_out * 0.85)
    apply_world_rot(arm, rf, (1, 0, 0), -(r_knee - r_fwd) * 0.85)
    apply_world_rot(arm, rf, (0, 1, 0), -r_out * 0.85)

    bpy.context.view_layer.update()
    # Ajusta translação mundial do Hips (convertida para local do Hips) para assentar os pés exatamente em base_ankle_z!
    lf_z = (arm.matrix_world @ lf.head).z
    rf_z = (arm.matrix_world @ rf.head).z
    min_ankle_z = min(lf_z, rf_z)
    dz_world = base_ankle_z - min_ankle_z

    # Translação desejada em mundo -> espaço local de repouso do Hips
    delta_w = Vector((hips_shift_x, hips_shift_y, dz_world))
    # Em Blender pose bone, pb.location é no espaço do osso em repouso (bone.matrix_local)
    rest_w = arm.matrix_world @ hips.bone.matrix_local
    delta_local = rest_w.to_3x3().inverted() @ delta_w
    hips.location = delta_local
    bpy.context.view_layer.update()


def eval_bio_alquimista(arm, phase, base_ankle_z):
    """
    BIO-ALQUIMISTA (Mulher Lótus / Alquimista Botânica):
    - Postura feminina botânica esbelta e graciosa em contrapposto suave
    - Respiração orgânica profunda expandindo peito e pétalas
    - Mão direita erguida suavemente à frente do peito/cintura com palma semiaberta e dedos ondulando delicadamente (canalizando esporos bioluminescentes)
    - Braço esquerdo pousado com elegância levemente afastado do quadril, dedos suaves
    - Cabeça inclinada com curiosidade serena e olhar vivo
    """
    b = math.sin(phase)                        # ciclo 1 (respiração principal ~6.8s)
    b2 = math.sin(phase * 2.0)                 # 2 ciclos de respiração (~3.4s cada)
    b2_lag = math.sin(phase * 2.0 - 0.55)      # follow-through das mãos
    sway = math.sin(phase + 0.3)               # troca de peso suave
    look = math.sin(phase + 1.1) * 0.72 + math.sin(phase * 2.0 + 0.4) * 0.28

    # Quadril & pernas (contrapposto gracioso)
    pose_legs_and_ground(
        arm,
        hips_shift_x=0.016 + sway * 0.014,
        hips_shift_y=-0.004 + b2 * 0.004,
        hips_yaw=-6.0 + sway * 3.0,
        hips_roll=-3.2 + sway * 1.8,
        hips_pitch=1.0,
        l_out=4.5, l_fwd=3.0, l_knee=5.0,
        r_out=6.5, r_fwd=5.5, r_knee=9.0,
        base_ankle_z=base_ankle_z,
    )

    # Coluna elegante em S + respiração orgânica bem visível
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine"],  (1, 0, 0), -1.8 - b2 * 1.6)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine"],  (0, 1, 0),  2.0 - sway * 1.5)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine"],  (0, 0, 1),  3.5 - sway * 2.0)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine1"], (1, 0, 0), -2.2 - b2 * 2.4)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine1"], (0, 1, 0),  1.4 - sway * 1.2)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine2"], (1, 0, 0), -1.6 - b2 * 2.2)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine2"], (0, 0, 1),  2.5 + sway * 1.8)

    # Pescoço e cabeça: curiosidade botânica serena
    apply_world_rot(arm, arm.pose.bones["mixamorig:Neck"], (0, 0, 1), look * 5.0)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Neck"], (1, 0, 0), 1.5 + b2 * 1.2)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (0, 0, 1), -2.0 + look * 9.5)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (1, 0, 0), 2.0 + math.sin(phase * 2.0 + 0.8) * 2.2)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (0, 1, 0), 3.5 + math.sin(phase + 0.5) * 3.8)

    # Braço DIREITO: gesto gracioso de canalização botânica à frente da cintura/peito (dedos delicados!)
    pose_arm_natural(
        arm, "R",
        down_deg=60.0 - b2_lag * 3.5,
        fwd_deg=20.0 + b2_lag * 3.0,
        out_deg=11.0,
        elbow_flex_deg=56.0 + b2_lag * 5.5,
        elbow_in_deg=22.0 + sway * 3.0,
        forearm_twist_deg=48.0 + b * 6.0,   # palma suavemente voltada para cima/frente!
        wrist_pitch_deg=-10.0 + b2_lag * 6.0,
        wrist_yaw_deg=6.0,
    )
    pose_fingers(arm, "R",
                 curl_index=18.0 + b2_lag * 6.0,
                 curl_mid=24.0 + b2_lag * 7.0,
                 curl_ring=32.0 + b2_lag * 6.0,
                 curl_pinky=38.0 + b2_lag * 5.0,
                 thumb_curl=14.0, spread=4.5)

    # Braço ESQUERDO: pousado com graça ao lado do corpo, afastado das pétalas do quadril
    pose_arm_natural(
        arm, "L",
        down_deg=68.0 - b2 * 2.2,
        fwd_deg=6.0 + b2_lag * 2.0,
        out_deg=14.0 + sway * 2.0,
        elbow_flex_deg=20.0 + b2_lag * 3.5,
        elbow_in_deg=4.0,
        forearm_twist_deg=18.0,
        wrist_pitch_deg=-6.0 + b2_lag * 4.0,
        wrist_yaw_deg=-5.0,
    )
    pose_fingers(arm, "L",
                 curl_index=20.0 + b2 * 4.0,
                 curl_mid=25.0 + b2 * 4.0,
                 curl_ring=30.0 + b2 * 4.0,
                 curl_pinky=35.0 + b2 * 4.0,
                 thumb_curl=15.0, spread=3.5)


def eval_luminar(arm, phase, base_ankle_z):
    """
    LUMINAR (Sacerdotisa Celestial / Duplo Halo Dourado & Asas Azuis):
    - Postura majestosa, serena e luminosa: coluna altiva, peito aberto exibindo a estrela estelar
    - Respiração celestial profunda e calma com leve balanço etéreo
    - Ambos os braços abertos com suavidade ao lado da cintura, antebraços levemente à frente com palmas abertas acolhedoras (bênção estelar!)
    - Olhar calmo e soberano emoldurado pelos halos dourados rígidos (sem distorção!)
    """
    b = math.sin(phase)
    b2 = math.sin(phase * 2.0)
    b2_lag = math.sin(phase * 2.0 - 0.5)
    sway = math.sin(phase + 0.2)
    look = math.sin(phase + 0.8) * 0.78 + math.sin(phase * 2.0 + 1.5) * 0.22

    # Base equilibrada e régia (saia constelada cai reta e simétrica!)
    pose_legs_and_ground(
        arm,
        hips_shift_x=sway * 0.011,
        hips_shift_y=b2 * 0.005,
        hips_yaw=sway * 2.5,
        hips_roll=sway * 1.4,
        hips_pitch=0.0,
        l_out=4.5, l_fwd=2.0, l_knee=4.0,
        r_out=4.5, r_fwd=3.5, r_knee=5.5,
        base_ankle_z=base_ankle_z,
    )

    # Coluna erguida e peito aberto com respiração serena luminosa
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine"],  (1, 0, 0), -2.0 - b2 * 1.8)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine"],  (0, 1, 0), -sway * 1.3)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine1"], (1, 0, 0), -2.5 - b2 * 2.6)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine2"], (1, 0, 0), -2.0 - b2 * 2.4)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine2"], (0, 0, 1), sway * 2.2)

    # Cabeça serena com queixo levemente erguido
    apply_world_rot(arm, arm.pose.bones["mixamorig:Neck"], (0, 0, 1), look * 4.5)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Neck"], (1, 0, 0), -1.0 + b2 * 1.0)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (0, 0, 1), look * 8.5)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (1, 0, 0), -1.5 + math.sin(phase * 2.0 + 0.5) * 1.8)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (0, 1, 0), math.sin(phase + 1.2) * 3.0)

    # Ambos os braços: bênção estelar acolhedora (afastados da saia constelada, palmas suaves voltadas para frente/cima)
    pose_arm_natural(
        arm, "R",
        down_deg=60.0 - b2_lag * 3.8,
        fwd_deg=12.0 + b2_lag * 3.0,
        out_deg=19.0 + b2 * 2.2,
        elbow_flex_deg=34.0 + b2_lag * 5.0,
        elbow_in_deg=-4.0,                  # abre suavemente em gesto acolhedor
        forearm_twist_deg=55.0 + b * 6.0,   # palma voltada suavemente para frente/cima!
        wrist_pitch_deg=-12.0 + b2_lag * 5.0,
        wrist_yaw_deg=-6.0,
    )
    pose_fingers(arm, "R",
                 curl_index=14.0 + b2_lag * 5.0,
                 curl_mid=18.0 + b2_lag * 5.5,
                 curl_ring=24.0 + b2_lag * 5.0,
                 curl_pinky=28.0 + b2_lag * 5.0,
                 thumb_curl=12.0, spread=5.5)

    pose_arm_natural(
        arm, "L",
        down_deg=62.0 - b2_lag * 3.5,
        fwd_deg=10.0 + b2_lag * 2.5,
        out_deg=18.0 + b2 * 2.0,
        elbow_flex_deg=30.0 + b2_lag * 4.5,
        elbow_in_deg=-3.0,
        forearm_twist_deg=52.0 - b * 5.0,
        wrist_pitch_deg=-10.0 + b2_lag * 4.5,
        wrist_yaw_deg=-5.0,
    )
    pose_fingers(arm, "L",
                 curl_index=15.0 + b2_lag * 4.5,
                 curl_mid=19.0 + b2_lag * 5.0,
                 curl_ring=25.0 + b2_lag * 4.5,
                 curl_pinky=29.0 + b2_lag * 4.5,
                 thumb_curl=12.0, spread=5.0)


def eval_emissario(arm, phase, base_ankle_z):
    """
    EMISSÁRIO (Diplomata Vocal / Leque de Tubos Ciano Ressonantes):
    - Postura aristocrática e imponente de estrategista diplomático
    - Coluna alta e confiante, ombros firmes mantendo o leque de tubos ciano perfeitamente alinhado
    - Mão esquerda pousada com compostura próxima ao cinto/quadril esquerdo
    - Mão direita erguida com elegância à altura do peito/abdômen em gesto retórico/regente vocal (palma expressiva e dedos articulados)
    - Olhar analítico calmo varrendo o horizonte com aceno diplomático sutil
    """
    b = math.sin(phase)
    b2 = math.sin(phase * 2.0)
    b2_lag = math.sin(phase * 2.0 - 0.5)
    sway = math.sin(phase - 0.3)
    look = math.sin(phase + 0.5) * 0.70 + math.sin(phase * 2.0 + 1.1) * 0.30
    gesture = math.sin(phase + 0.6) * 0.6 + math.sin(phase * 2.0 - 0.4) * 0.4

    # Base confiante de diplomata (ombros largos, pés firmes)
    pose_legs_and_ground(
        arm,
        hips_shift_x=-0.012 + sway * 0.013,
        hips_shift_y=b2 * 0.004,
        hips_yaw=7.0 + sway * 3.0,
        hips_roll=2.2 + sway * 1.4,
        hips_pitch=0.0,
        l_out=6.0, l_fwd=4.5, l_knee=6.0,
        r_out=5.0, r_fwd=2.0, r_knee=4.0,
        base_ankle_z=base_ankle_z,
    )

    # Coluna altiva e controlada
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine"],  (1, 0, 0), -1.5 - b2 * 1.5)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine"],  (0, 0, 1), -3.5 + sway * 2.0)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine1"], (1, 0, 0), -1.8 - b2 * 2.2)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine2"], (1, 0, 0), -1.4 - b2 * 2.0)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Spine2"], (0, 0, 1), -2.5 + sway * 1.8)

    # Cabeça analítica e segura
    apply_world_rot(arm, arm.pose.bones["mixamorig:Neck"], (0, 0, 1), look * 5.0)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (0, 0, 1), 3.0 + look * 10.0)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (1, 0, 0), 1.0 + math.sin(phase * 2.0 + 0.3) * 2.5)
    apply_world_rot(arm, arm.pose.bones["mixamorig:Head"], (0, 1, 0), -1.5 + math.sin(phase + 0.9) * 2.8)

    # Braço DIREITO: gesto retórico / regência vocal elegante à frente do peito (sem atravessar o tronco!)
    pose_arm_natural(
        arm, "R",
        down_deg=58.0 - gesture * 4.5,
        fwd_deg=22.0 + gesture * 4.0,
        out_deg=14.0,
        elbow_flex_deg=62.0 + gesture * 6.5,
        elbow_in_deg=16.0 + sway * 3.0,
        forearm_twist_deg=50.0 + gesture * 8.0,
        wrist_pitch_deg=-12.0 + gesture * 7.0,
        wrist_yaw_deg=5.0,
    )
    pose_fingers(arm, "R",
                 curl_index=16.0 + gesture * 7.0,
                 curl_mid=22.0 + gesture * 7.5,
                 curl_ring=30.0 + gesture * 6.5,
                 curl_pinky=36.0 + gesture * 6.0,
                 thumb_curl=14.0, spread=4.5)

    # Braço ESQUERDO: pousado com compostura aristocrática ao lado da cintura, livre das abas do manto
    pose_arm_natural(
        arm, "L",
        down_deg=67.0 - b2 * 2.2,
        fwd_deg=10.0 + b2_lag * 2.0,
        out_deg=16.0,
        elbow_flex_deg=26.0 + b2_lag * 3.5,
        elbow_in_deg=8.0,
        forearm_twist_deg=22.0,
        wrist_pitch_deg=-5.0 + b2_lag * 3.0,
        wrist_yaw_deg=-4.0,
    )
    pose_fingers(arm, "L",
                 curl_index=24.0 + b2 * 4.0,
                 curl_mid=28.0 + b2 * 4.0,
                 curl_ring=34.0 + b2 * 4.0,
                 curl_pinky=40.0 + b2 * 4.0,
                 thumb_curl=18.0, spread=2.5)


PROFILES = {
    "bio_alquimista": {
        "fbx_out": os.path.join(ANIM_DIR, "Idle_Authored_bio_alquimista.fbx"),
        "char_fbx": os.path.join(CHAR_DIR, "Class_01_BioAlquimista.fbx"),
        "eval_fn": eval_bio_alquimista,
    },
    "luminar": {
        "fbx_out": os.path.join(ANIM_DIR, "Idle_Authored_luminar.fbx"),
        "char_fbx": os.path.join(CHAR_DIR, "Class_02_Luminar.fbx"),
        "eval_fn": eval_luminar,
    },
    "emissario": {
        "fbx_out": os.path.join(ANIM_DIR, "Idle_Authored_emissario.fbx"),
        "char_fbx": os.path.join(CHAR_DIR, "Class_05_Emissario.fbx"),
        "eval_fn": eval_emissario,
    },
}


def bl_to_unity_vec(v):
    return Vector((-v.x, v.z, -v.y))


def author_idle(profile_id):
    cfg = PROFILES[profile_id]
    print(f"\n========== AUTORANDO IDLE DESARMADO: {profile_id} ==========")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.frame_start = FRAME_START
    scene.frame_end = FRAME_END

    # Importa a Armature do próprio personagem (se já existir) ou Hero_TPose_Avatar.fbx para match perfeito de escala/ossos!
    src_rig = cfg["char_fbx"] if os.path.exists(cfg["char_fbx"]) else TPOSE_FBX
    bpy.ops.import_scene.fbx(filepath=src_rig)
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    for o in list(bpy.data.objects):
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    bpy.context.view_layer.update()

    # Altura canônica do tornozelo em repouso (pés firmes no chão!)
    lf_rest_z = (arm.matrix_world @ arm.pose.bones["mixamorig:LeftFoot"].head).z
    rf_rest_z = (arm.matrix_world @ arm.pose.bones["mixamorig:RightFoot"].head).z
    base_ankle_z = max(0.085, min(lf_rest_z, rf_rest_z))
    print(f"  [RIG] {os.path.basename(src_rig)} bones={len(arm.data.bones)} scale={arm.scale.y:.5f} base_ankle_z={base_ankle_z:.3f}m")

    # Limpa qualquer action antes de amostrar (evita que depsgraph reavalie keyframes antigos durante view_layer.update()!)
    arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'

    # Amostra a cada 6 quadros (34 keyframes + quadro final exato para loop perfeito!)
    key_frames = list(range(FRAME_START, FRAME_END, 6))
    if key_frames[-1] != FRAME_END:
        key_frames.append(FRAME_END)

    mid_frame = FRAME_START + (FRAME_END - FRAME_START) // 2
    mid_targets = None
    sampled = {}  # frame -> {bone_name: (loc_copy, quat_copy)}

    for f in key_frames:
        # Reseta pose limpa
        for pb in arm.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
            pb.scale = (1.0, 1.0, 1.0)
        bpy.context.view_layer.update()

        t_norm = float(f - FRAME_START) / float(FRAME_END - FRAME_START)
        phase = t_norm * math.pi * 2.0
        cfg["eval_fn"](arm, phase, base_ankle_z)
        bpy.context.view_layer.update()

        # Captura local location + rotation_quaternion de todos os ossos (sem action ligada!)
        frame_data = {}
        for pb in arm.pose.bones:
            frame_data[pb.name] = (pb.location.copy(), pb.rotation_quaternion.copy())
        sampled[f] = frame_data

        if abs(f - mid_frame) <= 3 and mid_targets is None:
            rh = arm.pose.bones["mixamorig:RightHand"]
            lh = arm.pose.bones["mixamorig:LeftHand"]
            lf = arm.pose.bones["mixamorig:LeftFoot"]
            rf = arm.pose.bones["mixamorig:RightFoot"]
            def extract_hand(pb):
                mw = arm.matrix_world @ pb.matrix
                pos = bl_to_unity_vec(mw.translation)
                M = mw.to_3x3().normalized()
                up_u = bl_to_unity_vec(M @ Vector((0, 1, 0))).normalized()
                fwd_u = bl_to_unity_vec(M @ Vector((0, 0, 1))).normalized()
                return pos, up_u, fwd_u
            rp, ru, rfwd = extract_hand(rh)
            lp, lu, lfwd = extract_hand(lh)
            lf_y = (arm.matrix_world @ lf.head).z
            rf_y = (arm.matrix_world @ rf.head).z
            ra_q = arm.pose.bones["mixamorig:RightArm"].rotation_quaternion
            la_q = arm.pose.bones["mixamorig:LeftArm"].rotation_quaternion
            print(f"  [POSE CHECK mid f={f}] RightArm_ang={math.degrees(ra_q.angle):.1f}d LeftArm_ang={math.degrees(la_q.angle):.1f}d")
            mid_targets = {
                "rPos": [round(c, 4) for c in rp], "rUp": [round(c, 4) for c in ru], "rFwd": [round(c, 4) for c in rfwd],
                "lPos": [round(c, 4) for c in lp], "lUp": [round(c, 4) for c in lu], "lFwd": [round(c, 4) for c in lfwd],
                "lf_y": round(lf_y, 4), "rf_y": round(rf_y, 4),
            }

    # Escreve os fcurves diretamente na Action "Scene" (100% determinístico, sem briga com depsgraph!)
    # CRÍTICO: Frame 1 = T-Pose canônica (identidade) para que o FBX exporte rest pose em T-Pose,
    # e Frames 2..205 = loop contínuo do idle (compatível 100% com .fbx.meta da Unity e preview no Blender!).
    arm.animation_data_create()
    act = bpy.data.actions.new(name="Scene")
    arm.animation_data.action = act

    for pb in arm.pose.bones:
        bname = pb.name
        dp_rot = f'pose.bones["{bname}"].rotation_quaternion'
        fcs_rot = [act.fcurves.new(data_path=dp_rot, index=i) for i in range(4)]
        # Frame 1: T-Pose identidade (CONSTANT -> pula limpo para o início do loop no Frame 2)
        id_q = Quaternion((1.0, 0.0, 0.0, 0.0))
        for i in range(4):
            kp0 = fcs_rot[i].keyframe_points.insert(1, id_q[i])
            kp0.interpolation = 'CONSTANT'
        # Garante continuidade de sinal de quaternion (sem flip 360° entre quadros!)
        prev_q = id_q
        for f in key_frames:
            q = sampled[f][bname][1].copy()
            if prev_q is not None and prev_q.dot(q) < 0.0:
                q = -q
            prev_q = q
            for i in range(4):
                kp = fcs_rot[i].keyframe_points.insert(f, q[i])
                kp.interpolation = 'BEZIER'
                kp.handle_left_type = 'AUTO_CLAMPED'
                kp.handle_right_type = 'AUTO_CLAMPED'
        if bname == "mixamorig:Hips":
            dp_loc = f'pose.bones["{bname}"].location'
            fcs_loc = [act.fcurves.new(data_path=dp_loc, index=i) for i in range(3)]
            for i in range(3):
                kp0 = fcs_loc[i].keyframe_points.insert(1, 0.0)
                kp0.interpolation = 'CONSTANT'
            for f in key_frames:
                loc = sampled[f][bname][0]
                for i in range(3):
                    kp = fcs_loc[i].keyframe_points.insert(f, loc[i])
                    kp.interpolation = 'BEZIER'
                    kp.handle_left_type = 'AUTO_CLAMPED'
                    kp.handle_right_type = 'AUTO_CLAMPED'

    for fc in act.fcurves:
        fc.update()

    # Coloca a cena no Frame 1 (T-Pose limpa!) antes de exportar o FBX para garantir bind/rest pose em T-Pose!
    scene.frame_start = 1
    scene.frame_end = FRAME_END
    scene.frame_set(1)
    bpy.context.view_layer.update()

    # Exporta FBX com takeName="Scene" (compatível 100% com .fbx.meta da Unity!)
    out_fbx = cfg["fbx_out"]
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,
        object_types={'ARMATURE'},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.05,
        axis_forward='-Z',
        axis_up='Y',
    )
    print(f"  [EXPORTED IDLE] {out_fbx} ({os.path.getsize(out_fbx)/1024:.1f} KB)")
    print(f"  [UNITY HAND TARGETS] {json.dumps(mid_targets)}")
    return mid_targets


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    targets = argv if argv else ["bio_alquimista", "luminar", "emissario"]
    summary = {}
    for pid in targets:
        summary[pid] = author_idle(pid)
    print("\n=== ALL HAND TARGETS ===")
    print(json.dumps(summary, indent=2))
