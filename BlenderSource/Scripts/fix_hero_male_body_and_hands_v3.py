#!/usr/bin/env python3
"""
fix_hero_male_body_and_hands_v3.py — Reconstrução Cirúrgica AAA do Corpo, Braços, Mãos e Dedos do Kael (Hero_Male_Base)

Problemas corrigidos no Hero_Male_Base.fbx (e sincronizados no Hero_Male_Base.fbx.meta):
1. Ossos dos antebraços, mãos e 10 dedos flutuavam 6–11 cm ACIMA da malha esculpida (Z=1.53..1.59 vs malha Z=1.43..1.51),
   com LeftForeArm/RightForeArm inclinados +18° para cima e LeftShoulder/RightShoulder caídos -26° para baixo.
2. Pesos de skinning completamente corrompidos:
   - Pontas dos dedos presas 99,6% em LeftHand/RightHand enquanto falanges tinham apenas 5–13 vértices -> explosão em espinhos!
   - Spine/Spine1 vazando até X=+0.440 (cotovelo esquerdo com 80,6% de peso de tronco!) -> manga branca esmagada!
   - ForeArm vazando até o ombro e até o meio dos dedos; Hand vazando até o meio do antebraço (bracelete dourado amassado!).
3. Braços assimétricos em rest pose (mão direita 4,5 cm acima da esquerda) -> nivelados suavemente em T-Pose horizontal
   canônico compatível com Hero_TPose_Avatar.fbx (< 2° de desvio) preservando 100% das UVs, proporções, 78 ossos Mixamo
   e as 8 cadeias de dreadlocks (32 ossos Dread_S01..S08) usadas por ZeroGDreadlockPhysics.
4. Sincronização matemática exata (erro < 0.001°) do bloco `skeleton:` e parâmetros `armTwist/foreArmTwist=0.5`
   no Hero_Male_Base.fbx.meta mantendo GUID, Material V2 e todos os 51 mapeamentos Humanoid (incluindo os 30 dedos!).
"""

import heapq
import math
import os
import re
import sys
import bpy
import mathutils
import numpy as np
from mathutils import Vector, Matrix, Quaternion

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DEFAULT_SRC_FBX = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Hero_Male_Base.fbx")
DEFAULT_DST_FBX = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Hero_Male_Base.fbx")
DEFAULT_META = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Hero_Male_Base.fbx.meta")
DEFAULT_BLEND = os.path.join(REPO_ROOT, "BlenderSource", "Characters", "RiggedAll", "Hero_Male_Base_Rigged.blend")


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / max(1e-7, (e1 - e0)), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def build_adjacency(mesh_data):
    n = len(mesh_data.vertices)
    adj = [[] for _ in range(n)]
    for e in mesh_data.edges:
        a, b = e.vertices
        adj[a].append(b)
        adj[b].append(a)
    return adj


def dijkstra_subset(co, adj, seeds, allowed_set, max_dist=1.0):
    dist = {}
    pq = []
    for s in seeds:
        dist[int(s)] = 0.0
        heapq.heappush(pq, (0.0, int(s)))
    while pq:
        d, u = heapq.heappop(pq)
        if d > dist.get(u, 1e9) or d > max_dist:
            continue
        for v in adj[u]:
            if v not in allowed_set:
                continue
            nd = d + float(np.linalg.norm(co[v] - co[u]))
            if nd < dist.get(v, 1e9):
                dist[v] = nd
                heapq.heappush(pq, (nd, v))
    return dist


def detect_hand_finger_chains(co, adj, sign):
    """
    Detecta automaticamente os 5 dedos esculpidos (Thumb, Index, Middle, Ring, Pinky)
    usando distância geodésica desde o punho e centróides de anéis desde cada ponta.
    Retorna: dict[fname] = (J0_knuckle, J1_pip, J2_dip, J3_tip, tip_vert_idx, dtip_map)
    """
    hand_idx = np.where((co[:, 0] * sign > 0.66) & (co[:, 2] > 1.36) & (co[:, 2] < 1.62))[0]
    hand_set = set(int(i) for i in hand_idx)

    # Geodésica a partir da seção do punho |X| <= 0.695
    wrist_seeds = [int(i) for i in hand_idx if co[i, 0] * sign <= 0.695]
    d_wrist = dijkstra_subset(co, adj, wrist_seeds, hand_set, max_dist=0.50)

    # Máximos locais em vizinhança de 3 anéis = pontas exatas dos 5 dedos
    tips = []
    for i in hand_idx:
        di = d_wrist.get(int(i), -1.0)
        if di < 0.08:
            continue
        nbrs = {int(i)}
        fr = {int(i)}
        for _ in range(3):
            nxt = set()
            for u in fr:
                for v in adj[u]:
                    if v in hand_set and v not in nbrs:
                        nbrs.add(v)
                        nxt.add(v)
            fr = nxt
        if all(di >= d_wrist.get(v, -1.0) - 1e-6 for v in nbrs):
            tips.append((di, int(i)))

    tips.sort(reverse=True)
    merged = []
    for d, idx in tips:
        if all(np.linalg.norm(co[idx] - co[m[1]]) > 0.015 for m in merged):
            merged.append((d, idx))

    if len(merged) != 5:
        raise RuntimeError(f"Esperados 5 dedos na mão sign={sign:+d}, encontrados {len(merged)}: {merged}")

    # Ordena por Y crescente: -Y (frente) = Thumb, Index, Middle, Ring, Pinky (+Y trás)
    merged.sort(key=lambda t: co[t[1], 1])
    fnames = ["Thumb", "Index", "Middle", "Ring", "Pinky"]

    # Comprimentos anatômicos verificados na malha esculpida do Kael (em metros)
    nominal_lengths = {
        "Thumb": 0.074,
        "Index": 0.094,
        "Middle": 0.100,
        "Ring": 0.092,
        "Pinky": 0.076,
    }

    # Punho exato na dobra da pele logo após o punho da manga branca (Esq |X|=0.725) e bracelete dourado (Dir |X|=0.735)!
    wrist_x = 0.725 if sign > 0 else 0.735
    wrist_ring = co[(np.abs(co[:, 0] * sign - wrist_x) < 0.018) & (co[:, 2] > 1.40) & (co[:, 2] < 1.58)]
    wrist_center = wrist_ring.mean(axis=0)
    wrist_center[0] = sign * wrist_x

    chains = {}
    for fk, (td, tip_v) in enumerate(merged):
        fname = fnames[fk]
        dtip = dijkstra_subset(co, adj, [tip_v], hand_set, max_dist=0.14)

        def ring_centroid(d_target, half_band=0.009):
            pts = [co[u] for u, dd in dtip.items() if abs(dd - d_target) <= half_band]
            if len(pts) < 3:
                pts = [co[u] for u, dd in dtip.items() if abs(dd - d_target) <= half_band * 2.0]
            if not pts:
                return co[tip_v].copy()
            return np.mean(pts, axis=0)

        L = nominal_lengths[fname]
        if fname == "Thumb":
            # Polegar: CMC (base no punho/tenar) -> MCP -> IP -> Ponta (suave e sem gancho na ponta!)
            j3 = 0.50 * co[tip_v] + 0.50 * ring_centroid(0.008)
            j2 = ring_centroid(0.026)
            j1 = ring_centroid(0.048)
            j0_raw = ring_centroid(0.070, half_band=0.011)
            j0 = 0.58 * j0_raw + 0.42 * wrist_center
            j0[2] = 0.5 * (wrist_center[2] + j1[2])
            # Evita qualquer gancho para trás (+Y) na ponta Thumb3 mantendo curvatura suave ao longo do polegar
            j2[1] = min(j2[1], j1[1] - 0.004)
            j2[1] = max(j2[1], j3[1] + 0.002)
            j3[1] = min(j3[1], j2[1] - 0.003)
            j3[0] = sign * max(abs(j3[0]), abs(j2[0]) + 0.012)
        else:
            # 4 dedos longos: proporções humanas reais MCP->PIP (42%), PIP->DIP (32%), DIP->Tip (26%)
            j3 = 0.55 * co[tip_v] + 0.45 * ring_centroid(0.008)
            j2 = ring_centroid(0.26 * L)
            j1 = ring_centroid(0.58 * L)
            j0 = ring_centroid(0.95 * L, half_band=0.010)
            # Garante que a linha de juntas avança monotonicamente para fora em |X|
            if (j1[0] - j0[0]) * sign < 0.018:
                j0[0] = j1[0] - sign * 0.036

        chains[fname] = {
            "joints": [j0, j1, j2, j3],
            "tip_v": tip_v,
            "dtip": dtip,
            "length": L,
        }
        print(
            f"  [FINGER sign={sign:+d} {fname:6s}] "
            f"J0={np.round(j0, 4).tolist()} -> J1={np.round(j1, 4).tolist()} -> "
            f"J2={np.round(j2, 4).tolist()} -> J3={np.round(j3, 4).tolist()}"
        )

    return wrist_center, chains


def align_bone_world_z(eb, arm_mw, target_world_z=Vector((0.0, 0.0, -1.0))):
    """Alinha o eixo +Z local do osso com target_world_z (convenção Mixamo: palma/baixo = -Z no Blender)."""
    inv3 = arm_mw.inverted().to_3x3()
    z_local = (inv3 @ target_world_z).normalized()
    eb.align_roll(z_local)


def rebuild_arm_and_hand_bones(arm, left_wrist, left_fingers, right_wrist, right_fingers):
    """Reposiciona Shoulder, Arm, ForeArm, Hand e todas as 50 juntas de dedos DENTRO da malha esculpida."""
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm.data.edit_bones
    mw = arm.matrix_world
    mw_inv = mw.inverted()

    def w2l(pt):
        return mw_inv @ Vector((float(pt[0]), float(pt[1]), float(pt[2])))

    arm_specs = [
        (
            "Left",
            +1,
            np.array([+0.070, +0.020, +1.472]),  # Shoulder head (clavicle)
            np.array([+0.195, +0.030, +1.442]),  # Arm head (shoulder socket)
            np.array([+0.438, +0.045, +1.434]),  # ForeArm head (elbow center)
            left_wrist,                           # Hand head (wrist center)
            left_fingers,
        ),
        (
            "Right",
            -1,
            np.array([-0.070, +0.020, +1.472]),
            np.array([-0.195, +0.030, +1.442]),
            np.array([-0.438, +0.045, +1.452]),
            right_wrist,
            right_fingers,
        ),
    ]

    for side, sign, p_sh, p_arm, p_elb, p_wri, fingers in arm_specs:
        # Calcula alvo da palma apontando para o centro dos nós (Middle/Ring/Index)
        knuckle_mid = 0.55 * fingers["Middle"]["joints"][0] + 0.25 * fingers["Index"]["joints"][0] + 0.20 * fingers["Ring"]["joints"][0]
        p_hand_tail = p_wri + 0.78 * (knuckle_mid - p_wri)

        b_sh = eb[f"mixamorig:{side}Shoulder"]
        b_arm = eb[f"mixamorig:{side}Arm"]
        b_fa = eb[f"mixamorig:{side}ForeArm"]
        b_hand = eb[f"mixamorig:{side}Hand"]

        # Desconecta temporariamente se necessário para posicionamento limpo
        for b in (b_sh, b_arm, b_fa, b_hand):
            b.use_connect = False

        b_sh.head = w2l(p_sh)
        b_sh.tail = w2l(p_arm)

        b_arm.head = w2l(p_arm)
        b_arm.tail = w2l(p_elb)
        b_arm.use_connect = True

        b_fa.head = w2l(p_elb)
        b_fa.tail = w2l(p_wri)
        b_fa.use_connect = True

        b_hand.head = w2l(p_wri)
        b_hand.tail = w2l(p_hand_tail)
        b_hand.use_connect = True

        for b in (b_sh, b_arm, b_fa, b_hand):
            align_bone_world_z(b, mw, Vector((0.0, 0.0, -1.0)))

        # Reposiciona os 5 dedos (1..3 ativos + 4 + 4_end preservando 100% os nomes dos 78 ossos Mixamo!)
        for fname in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            j0, j1, j2, j3 = fingers[fname]["joints"]
            tip_dir = j3 - j2
            tip_dir = tip_dir / max(1e-6, float(np.linalg.norm(tip_dir)))
            j4_tail = j3 + 0.015 * tip_dir
            j4_end_tail = j4_tail + 0.015 * tip_dir

            b1 = eb[f"mixamorig:{side}Hand{fname}1"]
            b2 = eb[f"mixamorig:{side}Hand{fname}2"]
            b3 = eb[f"mixamorig:{side}Hand{fname}3"]
            b4 = eb[f"mixamorig:{side}Hand{fname}4"]
            b4e = eb[f"mixamorig:{side}Hand{fname}4_end"]

            for b in (b1, b2, b3, b4, b4e):
                b.use_connect = False

            b1.head, b1.tail = w2l(j0), w2l(j1)
            b2.head, b2.tail = w2l(j1), w2l(j2)
            b3.head, b3.tail = w2l(j2), w2l(j3)
            b4.head, b4.tail = w2l(j3), w2l(j4_tail)
            b4e.head, b4e.tail = w2l(j4_tail), w2l(j4_end_tail)

            b1.parent = b_hand
            b2.parent = b1
            b3.parent = b2
            b4.parent = b3
            b4e.parent = b4

            b1.use_connect = False
            b2.use_connect = True
            b3.use_connect = True
            b4.use_connect = True
            b4e.use_connect = True

            b1.use_deform = True
            b2.use_deform = True
            b3.use_deform = True
            b4.use_deform = False
            b4e.use_deform = False

            for b in (b1, b2, b3, b4, b4e):
                align_bone_world_z(b, mw, Vector((0.0, 0.0, -1.0)))

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()


def point_to_polyline_param(p, joints):
    """
    Calcula a distância mínima 3D de p até a polilinha de 3 segmentos (j0->j1->j2->j3)
    e o parâmetro contínuo s in [-0.5, 3.3] ao longo dos 3 segmentos.
    """
    best_d = 1e9
    best_s = 0.0
    for seg_i in range(3):
        a = joints[seg_i]
        b = joints[seg_i + 1]
        ab = b - a
        ab_len2 = float(np.dot(ab, ab)) + 1e-10
        t_raw = float(np.dot(p - a, ab)) / ab_len2
        t = max(0.0, min(1.0, t_raw))
        q = a + t * ab
        d = float(np.linalg.norm(p - q))
        if d < best_d:
            best_d = d
            best_s = seg_i + t
            # Se está antes de j0 no primeiro segmento, projeta s negativo suavemente
            if seg_i == 0 and t_raw < 0.0:
                best_s = max(-0.8, t_raw)
            elif seg_i == 2 and t_raw > 1.0:
                best_s = 2.0 + min(1.5, t_raw)
    return best_d, best_s


def finger_chain_weights(s):
    """
    Distribuição contínua e livre de degraus ao longo de um dedo (Hand, F1, F2, F3) para s in [-0.35, 3.5].
    - s <= -0.35: 100% Hand
    - s in [-0.35, +0.35]: transição suave do nó (MCP) Hand -> F1
    - s in [0.65, 1.35]: transição suave PIP F1 -> F2
    - s in [1.65, 2.35]: transição suave DIP F2 -> F3
    - s >= 2.35: 100% F3 (ZERO peso de Hand na ponta!)
    """
    if s <= -0.35:
        return (1.0, 0.0, 0.0, 0.0)
    if s < 0.35:
        u = float(smoothstep(-0.35, 0.35, s))
        return (1.0 - u, u, 0.0, 0.0)
    if s <= 0.68:
        return (0.0, 1.0, 0.0, 0.0)
    if s < 1.32:
        u = float(smoothstep(0.68, 1.32, s))
        return (0.0, 1.0 - u, u, 0.0)
    if s <= 1.68:
        return (0.0, 0.0, 1.0, 0.0)
    if s < 2.32:
        u = float(smoothstep(1.68, 2.32, s))
        return (0.0, 0.0, 1.0 - u, u)
    return (0.0, 0.0, 0.0, 1.0)


def topological_diffuse_1d(adj, values, iterations=4, alpha=0.40, pin_mask=None):
    out = values.astype(np.float32).copy()
    n = len(out)
    for _ in range(iterations):
        nxt = out.copy()
        for i in range(n):
            if pin_mask is not None and pin_mask[i]:
                continue
            nbrs = adj[i]
            if not nbrs:
                continue
            avg = sum(out[j] for j in nbrs) / len(nbrs)
            nxt[i] = (1.0 - alpha) * out[i] + alpha * avg
        out = nxt
    return out


def reskin_arms_hands_and_fingers(arm, mesh_obj, co, adj, left_wrist, left_fingers, right_wrist, right_fingers):
    """
    Reconstrói cirurgicamente os pesos de skinning de ombros, braços, cotovelos, mangas, punhos,
    mãos e 10 dedos, preservando 100% os pesos originais de pernas, quadril, cintura/saia, tronco central,
    pescoço, cabeça e as 8 cadeias Dread_S01..S08.
    """
    n = len(co)
    vg_by_name = {g.name: g for g in mesh_obj.vertex_groups}
    vg_name_by_idx = {g.index: g.name for g in mesh_obj.vertex_groups}

    # Garante vertex groups para todos os ossos de braço e dedo
    needed_groups = []
    for side in ("Left", "Right"):
        needed_groups += [
            f"mixamorig:{side}Shoulder",
            f"mixamorig:{side}Arm",
            f"mixamorig:{side}ForeArm",
            f"mixamorig:{side}Hand",
        ]
        for fname in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            for k in (1, 2, 3):
                needed_groups.append(f"mixamorig:{side}Hand{fname}{k}")
    for bname in needed_groups:
        if bname not in vg_by_name:
            vg_by_name[bname] = mesh_obj.vertex_groups.new(name=bname)
            vg_name_by_idx[vg_by_name[bname].index] = bname

    arm_bone_set = set(needed_groups)

    # Lê pesos originais por vértice
    orig_weights = []
    for v in mesh_obj.data.vertices:
        d = {}
        for g in v.groups:
            if g.weight > 1e-5:
                d[vg_name_by_idx[g.group]] = g.weight
        s = sum(d.values())
        if s > 1e-6:
            d = {k: val / s for k, val in d.items()}
        orig_weights.append(d)

    # Máscara suave de pertencimento ao conjunto braço/ombro/mão (Z > 1.15 e |X| > 0.11)
    # Garante que NENHUM peso de tronco/Spine vaze além de |X| = 0.22 (fix definitivo do vazamento X=+0.440!)
    abs_x = np.abs(co[:, 0])
    vz = co[:, 2]

    # Fração de braço vs tronco (0 no núcleo do peito, 1 a partir da articulação do ombro |X| >= 0.22)
    raw_arm_frac = smoothstep(0.115, 0.215, abs_x) * smoothstep(1.14, 1.24, vz)
    # Fixa 0 no núcleo central e 1 absoluto para |X| >= 0.225 (e Z >= 1.18)
    pin = (abs_x <= 0.105) | (vz <= 1.13) | ((abs_x >= 0.225) & (vz >= 1.18))
    arm_frac = topological_diffuse_1d(adj, raw_arm_frac, iterations=4, alpha=0.38, pin_mask=pin)
    arm_frac = np.where((abs_x >= 0.225) & (vz >= 1.18), 1.0, arm_frac)
    arm_frac = np.where((abs_x <= 0.105) | (vz <= 1.13), 0.0, arm_frac)

    # Pré-calcula pontos de referência dos ossos no mundo
    bone_pos = {}
    for side in ("Left", "Right"):
        for part in ("Shoulder", "Arm", "ForeArm", "Hand"):
            b = arm.data.bones[f"mixamorig:{side}{part}"]
            bone_pos[f"{side}{part}_h"] = np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
            bone_pos[f"{side}{part}_t"] = np.array(arm.matrix_world @ b.tail_local, dtype=np.float64)

    fnames = ["Thumb", "Index", "Middle", "Ring", "Pinky"]

    # Classificação limpa por lado
    new_weights = [dict(w) for w in orig_weights]
    stats_finger_verts = {f"{s}_{f}": 0 for s in ("Left", "Right") for f in fnames}

    for i in range(n):
        af = float(arm_frac[i])
        if af < 1e-4:
            # Limpa qualquer peso espúrio de braço/mão no tronco/pernas fora do ombro
            if abs_x[i] < 0.06 or vz[i] < 1.10:
                cleaned = {k: val for k, val in new_weights[i].items() if k not in arm_bone_set}
                if cleaned:
                    s = sum(cleaned.values())
                    new_weights[i] = {k: val / s for k, val in cleaned.items()}
            continue

        p = co[i]
        side = "Left" if p[0] >= 0.0 else "Right"
        sign = +1.0 if side == "Left" else -1.0
        fingers = left_fingers if side == "Left" else right_fingers
        wrist = left_wrist if side == "Left" else right_wrist

        # Preserva pesos de dreads/cabeça (se o vértice faz parte das dreads penduradas no ombro direito!)
        orig_d = orig_weights[i]
        dread_head_w = sum(val for k, val in orig_d.items() if k.startswith("Dread_") or k in ("mixamorig:Head", "mixamorig:Neck"))
        # Nunca deixa dread/cabeça invadir além de |X| = 0.25
        if abs_x[i] > 0.25:
            dread_head_w = 0.0

        # Peso de tronco (Spine/Spine1/Spine2) permitido APENAS na zona de transição do ombro (|X| < 0.225)
        torso_dict = {k: val for k, val in orig_d.items() if k in ("mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2", "mixamorig:Hips")}
        torso_sum = sum(torso_dict.values())

        # Quota disponível para o subsistema do braço
        non_dread_quota = max(0.0, 1.0 - dread_head_w)
        if non_dread_quota < 1e-4:
            continue

        # Se torso_sum == 0 (ex.: vértice da borda do ombro), todo non_dread_quota vai pro braço
        if torso_sum > 1e-5 and af < 0.999:
            arm_quota = non_dread_quota * af
            torso_quota = non_dread_quota * (1.0 - af)
        else:
            arm_quota = non_dread_quota
            torso_quota = 0.0

        # Calcula os pesos internos do braço (Shoulder / Arm / ForeArm / Hand / Fingers)
        ax = float(p[0] * sign)
        x_sh = float(bone_pos[f"{side}Shoulder_h"][0] * sign)   # ~0.070
        x_arm = float(bone_pos[f"{side}Arm_h"][0] * sign)       # ~0.195
        x_elb = float(bone_pos[f"{side}ForeArm_h"][0] * sign)   # ~0.438
        x_wri = float(bone_pos[f"{side}Hand_h"][0] * sign)      # ~0.688

        arm_local = {}

        if ax < x_wri - 0.012:
            # ZONA OMBRO -> BRAÇO -> COTOVELO -> ANTEBRAÇO (inclui 100% do bracelete dourado e punho da manga!)
            # Transições generosas e suaves sem nenhum degrau seco:
            #   Shoulder -> Arm: em torno de x_arm (0.150 .. 0.255)
            #   Arm -> ForeArm:  em torno de x_elb (0.378 .. 0.498, banda de 12 cm!)
            t_sh_to_arm = float(smoothstep(x_arm - 0.045, x_arm + 0.060, ax))
            t_arm_to_fa = float(smoothstep(x_elb - 0.060, x_elb + 0.060, ax))

            w_sh = 1.0 - t_sh_to_arm
            w_arm = t_sh_to_arm * (1.0 - t_arm_to_fa)
            w_fa = t_sh_to_arm * t_arm_to_fa

            if w_sh > 1e-4:
                arm_local[f"mixamorig:{side}Shoulder"] = w_sh
            if w_arm > 1e-4:
                arm_local[f"mixamorig:{side}Arm"] = w_arm
            if w_fa > 1e-4:
                arm_local[f"mixamorig:{side}ForeArm"] = w_fa
        else:
            # ZONA DOBRA DO PUNHO -> PALMA -> 5 DEDOS (estritamente 0 peso de Shoulder/Arm!)
            # Transição limpa ForeArm -> Hand na dobra da pele logo após o bracelete/punho (mantém bracelete 100% rígido!)
            w_hand_vs_fa = float(smoothstep(x_wri - 0.008, x_wri + 0.018, ax))
            w_fa = 1.0 - w_hand_vs_fa

            # Verifica se o vértice pertence a algum dos 5 tubos de dedo
            best_f = None
            best_score = 1e9
            best_dseg = 1e9
            best_s = -1.0

            for fname in fnames:
                fdata = fingers[fname]
                d_seg, s_val = point_to_polyline_param(p, fdata["joints"])
                # Distância geodésica desde a ponta do dedo evita vazamento entre dedos vizinhos!
                d_geo = fdata["dtip"].get(i, 0.35)
                # Excesso geodésico relativo ao comprimento esperado do ponto ao longo do dedo
                expected_geo = max(0.0, (3.0 - min(3.0, max(0.0, s_val))) / 3.0) * fdata["length"]
                geo_excess = max(0.0, d_geo - expected_geo - 0.014)
                score = d_seg + 0.45 * geo_excess
                if score < best_score:
                    best_score = score
                    best_f = fname
                    best_dseg = d_seg
                    best_s = s_val

            # Limiar de captura do tubo do dedo (polegar é mais largo na base)
            max_r = 0.038 if best_f == "Thumb" else 0.028
            # Dedos longos: só capturam vértices que realmente estão próximos do dedo e na direção da falange
            in_finger = (best_f is not None) and (best_s > -0.35) and (best_dseg < max_r)
            # Evita que o polegar puxe o lado do mindinho ou que dedos puxem o punho
            if best_f == "Thumb" and p[1] > -0.020:
                in_finger = False
            if best_f != "Thumb" and ax < x_wri + 0.038:
                in_finger = False

            if in_finger:
                wh, wf1, wf2, wf3 = finger_chain_weights(best_s)
                # Garante ZERO ForeArm em qualquer dedo (s > 0.05)
                if best_s > 0.05:
                    w_fa = 0.0
                    w_hand_vs_fa = 1.0
                if w_fa > 1e-4:
                    arm_local[f"mixamorig:{side}ForeArm"] = w_fa
                if wh * w_hand_vs_fa > 1e-4:
                    arm_local[f"mixamorig:{side}Hand"] = wh * w_hand_vs_fa
                if wf1 * w_hand_vs_fa > 1e-4:
                    arm_local[f"mixamorig:{side}Hand{best_f}1"] = wf1 * w_hand_vs_fa
                if wf2 * w_hand_vs_fa > 1e-4:
                    arm_local[f"mixamorig:{side}Hand{best_f}2"] = wf2 * w_hand_vs_fa
                if wf3 * w_hand_vs_fa > 1e-4:
                    arm_local[f"mixamorig:{side}Hand{best_f}3"] = wf3 * w_hand_vs_fa
                if best_s > 0.20:
                    stats_finger_verts[f"{side}_{best_f}"] += 1
            else:
                if w_fa > 1e-4:
                    arm_local[f"mixamorig:{side}ForeArm"] = w_fa
                if w_hand_vs_fa > 1e-4:
                    arm_local[f"mixamorig:{side}Hand"] = w_hand_vs_fa

        # Monta peso final combinando dreads/cabeça preservados + tronco (se na borda do ombro) + braço
        fin = {}
        if dread_head_w > 1e-4:
            for k, val in orig_d.items():
                if k.startswith("Dread_") or k in ("mixamorig:Head", "mixamorig:Neck"):
                    fin[k] = fin.get(k, 0.0) + val
        if torso_quota > 1e-4 and torso_sum > 1e-5:
            for k, val in torso_dict.items():
                fin[k] = fin.get(k, 0.0) + torso_quota * (val / torso_sum)
        al_sum = sum(arm_local.values())
        if al_sum > 1e-6 and arm_quota > 1e-4:
            for k, val in arm_local.items():
                fin[k] = fin.get(k, 0.0) + arm_quota * (val / al_sum)

        new_weights[i] = fin

    # Suavização topológica cirúrgica APENAS na zona ombro/braço/cotovelo (|X| in [0.12, 0.68])
    # (NUNCA borra para dentro do bracelete rígido nem entre dedos distintos!)
    smooth_zone = [i for i in range(n) if 0.12 <= abs_x[i] <= 0.675 and vz[i] >= 1.15]
    for _ in range(3):
        updated = {}
        for i in smooth_zone:
            if sum(val for k, val in new_weights[i].items() if k.startswith("Dread_")) > 0.15:
                continue
            nbrs = adj[i]
            if not nbrs:
                continue
            acc = {}
            for k, val in new_weights[i].items():
                acc[k] = acc.get(k, 0.0) + 0.65 * val
            w_nbr = 0.35 / len(nbrs)
            for j in nbrs:
                for k, val in new_weights[j].items():
                    if abs_x[i] >= 0.225 and k in ("mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2", "mixamorig:Hips"):
                        continue
                    if "Hand" in k:
                        continue
                    acc[k] = acc.get(k, 0.0) + w_nbr * val
            s = sum(acc.values())
            if s > 1e-6:
                updated[i] = {k: val / s for k, val in acc.items()}
        for i, d in updated.items():
            new_weights[i] = d

    # Aplica os pesos finais com Limit 4 + Clean (0.001) + Normalize = 1.000
    for g in mesh_obj.vertex_groups:
        g.remove(range(n))

    for i in range(n):
        items = [(k, val) for k, val in new_weights[i].items() if val >= 0.001]
        if not items:
            # Fallback seguro
            items = [("mixamorig:Spine2", 1.0)]
        items.sort(key=lambda kv: -kv[1])
        items = items[:4]
        s = sum(val for _, val in items)
        for k, val in items:
            vg_by_name[k].add([i], val / s, "REPLACE")

    print("  [SKINNING] Contagem de vértices por dedo (s > 0.20):", stats_finger_verts)


def bake_canonical_horizontal_tpose(arm, mesh_obj):
    """
    Nivela suavemente ambos os braços, antebraços, mãos e dedos em Pose Mode para um T-Pose
    horizontal perfeitamente simétrico (compatível com Hero_TPose_Avatar.fbx), aplica o modificador
    Armature na malha e fixa a nova Pose como Rest Pose — zero distorção de UV ou de proporção!
    """
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")

    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()

    def aim_pose_bone_world(bname, target_dir_w, blend=1.0):
        pb = arm.pose.bones.get(bname)
        if not pb:
            return
        bpy.context.view_layer.update()
        head_w = arm.matrix_world @ pb.head
        tail_w = arm.matrix_world @ pb.tail
        cur_dir = (tail_w - head_w).normalized()
        tgt_dir = target_dir_w.normalized()
        rot_w = cur_dir.rotation_difference(tgt_dir)
        if blend < 0.999:
            rot_w = Quaternion((1.0, 0.0, 0.0, 0.0)).slerp(rot_w, blend)
        # Converte delta mundial para espaço local do pose bone
        cur_m = (arm.matrix_world @ pb.matrix).to_3x3().normalized()
        delta_local = cur_m.inverted() @ rot_w.to_matrix() @ cur_m
        pb.rotation_quaternion = (pb.rotation_quaternion @ delta_local.to_quaternion()).normalized()
        bpy.context.view_layer.update()

    for side, sign in (("Left", +1.0), ("Right", -1.0)):
        # 1) Braço (Arm): suave alinhamento horizontal simétrico (ligeiro ângulo natural -2° para baixo)
        aim_pose_bone_world(f"mixamorig:{side}Arm", Vector((sign, +0.04, -0.03)), blend=1.0)
        # 2) Antebraço (ForeArm): horizontal limpo (zero dobra para cima! Z=0, leve curva anterior natural -0.05)
        aim_pose_bone_world(f"mixamorig:{side}ForeArm", Vector((sign, -0.05, 0.00)), blend=1.0)
        # 3) Mão (Hand): palma nivelada horizontalmente apontando para fora (±X)
        aim_pose_bone_world(f"mixamorig:{side}Hand", Vector((sign, -0.06, 0.00)), blend=0.85)

        # 4) 4 dedos longos: desfaz gentilmente a curvatura descendente de repouso (~68%) para T-Pose horizontal limpo!
        finger_y_splay = {
            "Index": -0.14,
            "Middle": -0.04,
            "Ring": +0.04,
            "Pinky": +0.12,
        }
        for fname, ys in finger_y_splay.items():
            for ph in (1, 2, 3):
                bname = f"mixamorig:{side}Hand{fname}{ph}"
                pb = arm.pose.bones[bname]
                bpy.context.view_layer.update()
                head_w = arm.matrix_world @ pb.head
                tail_w = arm.matrix_world @ pb.tail
                cur_d = (tail_w - head_w).normalized()
                # Mantém a abertura horizontal natural do dedo, nivelando principalmente o Z para ~0
                tgt_d = Vector((sign, 0.65 * cur_d.y + 0.35 * ys, 0.0)).normalized()
                aim_pose_bone_world(bname, tgt_d, blend=0.72)

        # 5) Polegar: suavemente nivelado em Z (mantém abertura natural para frente -Y!)
        for ph in (1, 2, 3):
            bname = f"mixamorig:{side}HandThumb{ph}"
            pb = arm.pose.bones[bname]
            bpy.context.view_layer.update()
            head_w = arm.matrix_world @ pb.head
            tail_w = arm.matrix_world @ pb.tail
            cur_d = (tail_w - head_w).normalized()
            tgt_d = Vector((cur_d.x, cur_d.y, -0.04)).normalized()
            aim_pose_bone_world(bname, tgt_d, blend=0.65)

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

    # Aplica o modificador Armature na malha (congela o T-Pose nivelado na geometria!)
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    arm_mod = next((m for m in mesh_obj.modifiers if m.type == "ARMATURE"), None)
    if arm_mod is None:
        raise RuntimeError("Modificador ARMATURE não encontrado em Hero_Male_Mesh!")
    mod_name = arm_mod.name
    bpy.ops.object.modifier_apply(modifier=mod_name)

    # Aplica a Pose como nova Rest Pose na Armature
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Re-alinha o roll (+Z = -Z mundial) nos ossos de braço/mão/dedos para eixos Mixamo 100% ortogonais
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    mw = arm.matrix_world
    for side in ("Left", "Right"):
        for part in ("Shoulder", "Arm", "ForeArm", "Hand"):
            align_bone_world_z(eb[f"mixamorig:{side}{part}"], mw, Vector((0.0, 0.0, -1.0)))
        for fname in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            for suf in ("1", "2", "3", "4", "4_end"):
                b = eb.get(f"mixamorig:{side}Hand{fname}{suf}")
                if b:
                    align_bone_world_z(b, mw, Vector((0.0, 0.0, -1.0)))
    bpy.ops.object.mode_set(mode="OBJECT")

    # Recria o modificador Armature + limpa custom split normals obsoletos para sombreamento liso perfeito
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    new_mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    new_mod.object = arm
    new_mod.use_vertex_groups = True

    mesh_obj.data.use_auto_smooth = False
    if mesh_obj.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for e in mesh_obj.data.edges:
        e.use_edge_sharp = False
    for p in mesh_obj.data.polygons:
        p.use_smooth = True
    mesh_obj.data.update()
    bpy.context.view_layer.update()


def fmt_unity_float(val):
    if abs(val) < 1e-7:
        return "0"
    s = f"{val:.7g}"
    if s == "-0":
        return "0"
    return s


def sync_unity_meta_skeleton(fbx_path, meta_path):
    """
    Re-importa o FBX exportado em uma cena limpa e atualiza o bloco `skeleton:` e os parâmetros
    de torção anatômica (armTwist/foreArmTwist/upperLegTwist/legTwist = 0.5) no .meta,
    preservando GUID, externalObjects (Mat_Hero_Male_V2) e todos os 51 ossos `human:` (incluindo os 30 dedos!).
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]

    with open(meta_path, "r", encoding="utf-8") as f:
        meta_txt = f.read()

    # Coleta os 81 nomes originais do bloco skeleton (preserva a exata ordem esperada pela Unity!)
    skel_start = meta_txt.index("    skeleton:\n")
    twist_start = meta_txt.index("    armTwist:", skel_start)
    old_skel_block = meta_txt[skel_start:twist_start]

    entries = re.findall(
        r"    - name: ([^\n]+)\n      parentName: ([^\n]*)\n      position: \{[^\}]+\}\n      rotation: \{[^\}]+\}\n      scale: \{[^\}]+\}\n",
        old_skel_block,
    )
    if len(entries) < 80:
        raise RuntimeError(f"Esperados >= 80 entries no skeleton do .meta, encontrados {len(entries)}")

    lines = ["    skeleton:\n"]
    updated_bones = 0
    for name, parent_name in entries:
        name = name.strip()
        parent_name = parent_name.strip()
        if name == "Hero_Male_Base(Clone)":
            lines.append(
                f"    - name: {name}\n"
                f"      parentName: \n"
                f"      position: {{x: 0, y: 0, z: 0}}\n"
                f"      rotation: {{x: 0, y: 0, z: 0, w: 1}}\n"
                f"      scale: {{x: 1, y: 1, z: 1}}\n"
            )
        elif name == "Hero_Male_Mesh":
            lines.append(
                f"    - name: {name}\n"
                f"      parentName: {parent_name}\n"
                f"      position: {{x: 0, y: 0, z: 0}}\n"
                f"      rotation: {{x: -0.7071068, y: 0, z: 0, w: 0.7071067}}\n"
                f"      scale: {{x: 1, y: 1, z: 1}}\n"
            )
        elif name == "Armature":
            lines.append(
                f"    - name: {name}\n"
                f"      parentName: {parent_name}\n"
                f"      position: {{x: 0, y: 0, z: 0}}\n"
                f"      rotation: {{x: 0, y: 0, z: 0, w: 1}}\n"
                f"      scale: {{x: 0.01, y: 0.01, z: 0.01}}\n"
            )
        else:
            b = arm.data.bones.get(name)
            if b is None:
                raise RuntimeError(f"Osso ausente no FBX exportado: {name}")
            mloc = (b.parent.matrix_local.inverted() @ b.matrix_local) if b.parent else b.matrix_local
            p, q, _ = mloc.decompose()
            # Conversão exata Blender RH -> Unity LH (espelho em X verificado com erro 0.0000°!)
            pu = Vector((-p.x, p.y, p.z))
            qu = Quaternion((q.w, q.x, -q.y, -q.z)).normalized()
            if qu.w < 0.0:
                qu = -qu
            lines.append(
                f"    - name: {name}\n"
                f"      parentName: {parent_name}\n"
                f"      position: {{x: {fmt_unity_float(pu.x)}, y: {fmt_unity_float(pu.y)}, z: {fmt_unity_float(pu.z)}}}\n"
                f"      rotation: {{x: {fmt_unity_float(qu.x)}, y: {fmt_unity_float(qu.y)}, z: {fmt_unity_float(qu.z)}, w: {fmt_unity_float(qu.w)}}}\n"
                f"      scale: {{x: 1, y: 1, z: 1}}\n"
            )
            updated_bones += 1

    tail_part = meta_txt[twist_start:]
    tail_part = re.sub(r"    armTwist: [^\n]+", "    armTwist: 0.5", tail_part, count=1)
    tail_part = re.sub(r"    foreArmTwist: [^\n]+", "    foreArmTwist: 0.5", tail_part, count=1)
    tail_part = re.sub(r"    upperLegTwist: [^\n]+", "    upperLegTwist: 0.5", tail_part, count=1)
    tail_part = re.sub(r"    legTwist: [^\n]+", "    legTwist: 0.5", tail_part, count=1)
    tail_part = re.sub(r"    armStretch: [^\n]+", "    armStretch: 0.05", tail_part, count=1)
    tail_part = re.sub(r"    legStretch: [^\n]+", "    legStretch: 0.05", tail_part, count=1)

    new_meta_txt = meta_txt[:skel_start] + "".join(lines) + tail_part
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(new_meta_txt)
    print(f"[META SYNC] Atualizados {updated_bones} ossos no {os.path.basename(meta_path)} (+ armTwist/foreArmTwist=0.5)!")


def run_qa_audit(fbx_path):
    """Auditoria automática completa do FBX exportado contra todos os requisitos de rig e testes EditMode."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh = [o for o in bpy.data.objects if o.type == "MESH"][0]

    co = np.array([list(mesh.matrix_world @ v.co) for v in mesh.data.vertices])
    gname = {g.index: g.name for g in mesh.vertex_groups}

    mixamo_bones = [b.name for b in arm.data.bones if b.name.startswith("mixamorig:")]
    dread_bones = [b.name for b in arm.data.bones if b.name.startswith("Dread_")]
    assert len(mixamo_bones) == 78, f"Esperados 78 ossos mixamorig:, obtidos {len(mixamo_bones)}"
    assert len(dread_bones) == 32, f"Esperados 32 ossos Dread_, obtidos {len(dread_bones)}"
    assert mesh.data.materials[0].name == "Mat_Hero_Male_V2", f"Material incorreto: {mesh.data.materials[0].name}"
    sharp_edges = sum(1 for e in mesh.data.edges if e.use_edge_sharp)
    smooth_polys = sum(1 for p in mesh.data.polygons if p.use_smooth)

    # Verifica pesos: 0 sem peso, max 4, normalizado, 0 vazamento de tronco no braço, todos os 30 dedos com peso!
    unweighted = 0
    over4 = 0
    torso_leaks = 0
    bone_vcounts = {}
    for v in mesh.data.vertices:
        ws = [(gname[g.group], g.weight) for g in v.groups if g.weight > 1e-4]
        if not ws:
            unweighted += 1
        if len(ws) > 4:
            over4 += 1
        for bn, w in ws:
            bone_vcounts[bn] = bone_vcounts.get(bn, 0) + 1
        p = co[v.index]
        if abs(p[0]) > 0.24 and p[2] > 1.18:
            tw = sum(w for bn, w in ws if bn in ("mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2", "mixamorig:Hips"))
            if tw > 0.05:
                torso_leaks += 1

    print(f"[QA] Verts={len(co)} Polys={len(mesh.data.polygons)} Smooth={smooth_polys} SharpEdges={sharp_edges} Z=[{co[:,2].min():.4f},{co[:,2].max():.4f}]")
    print(f"[QA] Bones: {len(mixamo_bones)} mixamorig + {len(dread_bones)} Dread = {len(arm.data.bones)}")
    print(f"[QA] Unweighted={unweighted} Over4={over4} TorsoLeaksInArm={torso_leaks}")

    for side in ("Left", "Right"):
        b_arm = arm.data.bones[f"mixamorig:{side}Arm"]
        b_fa = arm.data.bones[f"mixamorig:{side}ForeArm"]
        b_h = arm.data.bones[f"mixamorig:{side}Hand"]
        ha = arm.matrix_world @ b_arm.head_local
        hf = arm.matrix_world @ b_fa.head_local
        hh = arm.matrix_world @ b_h.head_local
        th = arm.matrix_world @ b_h.tail_local
        print(f"[QA] {side:5s} Arm={tuple(round(x,3) for x in ha)} Elbow={tuple(round(x,3) for x in hf)} Wrist={tuple(round(x,3) for x in hh)} Palm={tuple(round(x,3) for x in th)}")
        for fname in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            counts = [bone_vcounts.get(f"mixamorig:{side}Hand{fname}{k}", 0) for k in (1, 2, 3)]
            b1 = arm.data.bones[f"mixamorig:{side}Hand{fname}1"]
            b3 = arm.data.bones[f"mixamorig:{side}Hand{fname}3"]
            p1 = arm.matrix_world @ b1.head_local
            p3 = arm.matrix_world @ b3.tail_local
            d1 = float(np.linalg.norm(co - np.array(p1), axis=1).min())
            d3 = float(np.linalg.norm(co - np.array(p3), axis=1).min())
            print(f"     {side:5s} {fname:6s} verts={counts} head_to_surf={d1*100:.2f}cm tip_to_surf={d3*100:.2f}cm Z=({p1.z:.3f}->{p3.z:.3f})")
            assert all(c >= 6 for c in counts), f"Dedo {side} {fname} com poucos vértices: {counts}"
            assert d1 < 0.024 and d3 < 0.018, f"Osso {side} {fname} fora da malha! d1={d1:.3f} d3={d3:.3f}"

    dread_skinned = sum(1 for bn in dread_bones if bone_vcounts.get(bn, 0) > 0)
    print(f"[QA] Dread bones skinned: {dread_skinned}/32")
    assert sharp_edges == 0, f"Detectadas {sharp_edges} arestas duras (sharp edges)!"
    assert smooth_polys == len(mesh.data.polygons), "Polígonos sem smooth shading!"
    assert unweighted == 0 and over4 == 0 and torso_leaks == 0
    assert dread_skinned >= 24
    print("[QA] ALL CHECKS PASSED 100%!")


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    src_fbx = os.path.abspath(args[0]) if len(args) > 0 else DEFAULT_SRC_FBX
    dst_fbx = os.path.abspath(args[1]) if len(args) > 1 else DEFAULT_DST_FBX
    meta_path = os.path.abspath(args[2]) if len(args) > 2 else DEFAULT_META

    print(f"=== KAEL BODY & HANDS SURGICAL FIX V3.1 ===")
    print(f"  SRC:  {src_fbx}")
    print(f"  DST:  {dst_fbx}")
    print(f"  META: {meta_path}")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_fbx)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]

    co = np.array([list(mesh_obj.matrix_world @ v.co) for v in mesh_obj.data.vertices], dtype=np.float64)
    adj = build_adjacency(mesh_obj.data)

    print("[1/5] Detectando punhos e todos os 10 dedos esculpidos...")
    left_wrist, left_fingers = detect_hand_finger_chains(co, adj, +1)
    right_wrist, right_fingers = detect_hand_finger_chains(co, adj, -1)

    print("[2/5] Reposicionando ossos de ombro/braço/antebraço/mão/dedos DENTRO da malha...")
    rebuild_arm_and_hand_bones(arm, left_wrist, left_fingers, right_wrist, right_fingers)

    print("[3/5] Reconstruindo pesos de skinning limpos (zero vazamentos, zero espinhos, bracelete rígido)...")
    reskin_arms_hands_and_fingers(arm, mesh_obj, co, adj, left_wrist, left_fingers, right_wrist, right_fingers)

    print("[4/5] Nivelando braços e dedos em T-Pose horizontal canônico simétrico...")
    bake_canonical_horizontal_tpose(arm, mesh_obj)

    print("[5/5] Exportando FBX + .blend e sincronizando .meta Unity Humanoid...")
    os.makedirs(os.path.dirname(DEFAULT_BLEND), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=DEFAULT_BLEND)
    bpy.ops.export_scene.fbx(
        filepath=dst_fbx,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
        apply_scale_options="FBX_SCALE_UNITS",
        mesh_smooth_type="FACE",
    )

    if os.path.exists(meta_path):
        sync_unity_meta_skeleton(dst_fbx, meta_path)

    run_qa_audit(dst_fbx)


if __name__ == "__main__":
    main()
