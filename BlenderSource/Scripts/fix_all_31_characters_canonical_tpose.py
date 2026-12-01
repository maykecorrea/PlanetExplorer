# PLANET DISCOVER — Master Canonical T-Pose Re-Rig (Blender 3.3.21 LTS)
#
# Corrige o bug catastrófico do antigo rotate_bone_subtree() (que rotacionava heads conectados 2x,
# dobrando LeftForeArm para -80° e RightForeArm para -30° e rasgando braços em todas as 21 Classes + 10 Lendários)
# e assa TODOS os 31 personagens na T-Pose Canônica Mixamo (idêntica a Hero_TPose_Avatar.fbx),
# com skinning geodésico isolado por membro (zero sangramento braço/tronco/asa e >=60 verts por mão).
#
# Uso:
#   blender.exe --background --python fix_all_31_characters_canonical_tpose.py -- [--only id1,id2] [--no-render]

import bpy
import heapq
import math
import mathutils
import numpy as np
import os
import re
import sys

PROJECT_ROOT = r"D:\Planet Discover"
SRC_CHAR_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters")
MIXAMO_TPOSE_FBX = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Hero_TPose_Avatar.fbx")
IDLE_ANIM_FBX = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1.fbx")
UNITY_CHAR_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters")
PREVIEW_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\097d071c-f4d5-493b-9d96-7a8b9948cba2\scratch\char_fix_previews"

# (subdir, out_id, blend_path, mode)
# mode: "apose" = padrão A-Pose, "raised_forearms" = antebraços levantados (Rhea Voss)
ALL_31_TARGETS = [
    ("Classes",     "Class_00_Sucateiro",          os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_00_Sucateiro_Rigged.blend"),          "apose"),
    ("Classes",     "Class_01_BioAlquimista",      os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_01_BioAlquimista_Rigged.blend"),      "apose"),
    ("Classes",     "Class_02_Luminar",            os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_02_Luminar_Rigged.blend"),            "apose"),
    ("Classes",     "Class_03_Terraformador",      os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_03_Terraformador_Rigged.blend"),      "apose"),
    ("Classes",     "Class_04_Vanguarda",          os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_04_Vanguarda_Rigged.blend"),          "apose"),
    ("Classes",     "Class_05_Emissario",          os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_05_Emissario_Rigged.blend"),          "apose"),
    ("Classes",     "Class_06_Sintetizador",       os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_06_Sintetizador_Rigged.blend"),       "apose"),
    ("Classes",     "Class_07_LancadorOrbital",    os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_07_LancadorOrbital_Rigged.blend"),    "apose"),
    ("Classes",     "Class_08_Cibermonge",         os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_08_Cibermonge_Rigged.blend"),         "apose"),
    ("Classes",     "Class_09_Psionico",           os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_09_Psionico_Rigged.blend"),           "apose"),
    ("Classes",     "Class_10_CronomanteEstelar",  os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_10_CronomanteEstelar_Rigged.blend"),  "apose"),
    ("Classes",     "Class_11_RoninCristal",       os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_11_RoninCristal_Rigged.blend"),       "apose"),
    ("Classes",     "Class_13_CavaleiroVazio",     os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_13_CavaleiroVazio_Rigged.blend"),     "apose"),
    ("Classes",     "Class_14_OraculoQuantico",    os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_14_OraculoQuantico_Rigged.blend"),    "apose"),
    ("Classes",     "Class_15_ArcanistaPlasma",    os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_15_ArcanistaPlasma_Rigged.blend"),    "apose"),
    ("Classes",     "Class_16_AtiradorFotons",     os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Class_16_AtiradorFotons_Rigged.blend"),     "apose"),
    ("Classes",     "Class_17_TecelaNeon",         os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Class_17_TecelaNeon_Rigged.blend"),         "apose"),
    ("Classes",     "Class_18_EspectroFase",       os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_18_EspectroFase_Rigged.blend"),       "apose"),
    ("Classes",     "Class_19_InvocadorCosmico",   os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_19_InvocadorCosmico_Rigged.blend"),   "apose"),
    ("Classes",     "Class_20_Holografico",        os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_20_Holografico_Rigged.blend"),        "apose"),
    ("Classes",     "Class_21_NucleoPrimordial",   os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Class_21_NucleoPrimordial_Rigged.blend"),   "apose"),
    ("Legendaries", "Legendary_01_AngelicaSolis",  os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_01_AngelicaSolis_Rigged.blend"),  "apose"),
    ("Legendaries", "Legendary_02_ValeriusKorr",   os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_02_ValeriusKorr_Rigged.blend"),   "apose"),
    ("Legendaries", "Legendary_03_DanteFerros",    os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_03_DanteFerros_Rigged.blend"),    "apose"),
    ("Legendaries", "Legendary_04_LucienVey",      os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_04_LucienVey_Rigged.blend"),      "apose"),
    ("Legendaries", "Legendary_05_NyraAstria",     os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_05_NyraAstria_Rigged.blend"),     "apose"),
    ("Legendaries", "Legendary_06_RheaVoss",       os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_06_RheaVoss_Rigged.blend"),       "raised_forearms"),
    ("Legendaries", "Legendary_07_KieranAshvale",  os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_07_KieranAshvale_Rigged.blend"),  "apose"),
    ("Legendaries", "Legendary_08A_SeleneVaelor",  os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_08A_SeleneVaelor_Rigged.blend"),  "apose"),
    ("Legendaries", "Legendary_08B_NoxianVaelor",  os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_08B_NoxianVaelor_Rigged.blend"),  "apose"),
    ("Legendaries", "Legendary_09_DarianLocke",    os.path.join(SRC_CHAR_DIR, "RiggedAll",     "Legendary_09_DarianLocke_Rigged.blend"),    "apose"),
]

DEFORM_BONES = [
    "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2",
    "mixamorig:Neck", "mixamorig:Head",
    "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
    "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
    "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
    "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
]


def get_world_coords_np(obj):
    me = obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    mw = np.array(obj.matrix_world, dtype=np.float64)
    return co @ mw[:3, :3].T + mw[:3, 3]


def rotate_subtree_snapshot_rigid(eb, root_name, pivot, rot_mat):
    """
    Rotaciona a subárvore de `root_name` RIGIDAMENTE sem NUNCA rotacionar heads conectados 2x!
    1) Faz snapshot de (head, tail, z_axis, use_connect) de todos os ossos da subárvore;
    2) Desconecta filhos temporariamente para evitar mutação em cascata do Blender;
    3) Aplica a rotação pura a partir do snapshot original + align_roll;
    4) Restaura use_connect.
    """
    root = eb.get(root_name)
    if not root:
        return
    bones = []
    stack = [root]
    while stack:
        b = stack.pop()
        bones.append(b)
        for ch in b.children:
            stack.append(ch)

    snap = []
    for b in bones:
        snap.append((b, b.head.copy(), b.tail.copy(), b.z_axis.copy(), b.use_connect))

    for b, _, _, _, _ in snap[1:]:
        b.use_connect = False

    for b, oh, ot, oz, _ in snap:
        b.head = pivot + rot_mat @ (oh - pivot)
        b.tail = pivot + rot_mat @ (ot - pivot)
        b.align_roll(rot_mat @ oz)

    for b, _, _, _, uc in snap[1:]:
        b.use_connect = uc


def detect_side_hand_target(V, sign, shoulder_world):
    """Encontra o centroide real da mão/punho do lado `sign` (+1=Left, -1=Right) para A-Pose."""
    sx = sign * V[:, 0]
    # Faixa dos braços/mãos (ignora asas altas Z > 1.38 e tronco |X| < 0.30)
    mask = (sx > 0.30) & (sx < 0.90) & (V[:, 2] > 0.68) & (V[:, 2] < 1.36) & (V[:, 1] > -0.36) & (V[:, 1] < 0.28)
    pts = V[mask]
    if len(pts) < 25:
        return None
    xmax = float(np.percentile(sign * pts[:, 0], 98))
    # Pontas externas do braço (mão/punho): últimos 14 cm antes da ponta X
    hand_mask = (sign * pts[:, 0] >= max(0.32, xmax - 0.14)) & (sign * pts[:, 0] <= xmax + 0.02)
    hpts = pts[hand_mask]
    if len(hpts) < 8:
        hpts = pts
    # Percentil 40 em Z evita que asas baixas/ombreiras puxem o braço para cima
    hx = float(np.median(hpts[:, 0]))
    hy = float(np.median(hpts[:, 1]))
    hz = float(np.percentile(hpts[:, 2], 42))
    return np.array([hx, hy, hz], dtype=np.float64)


def detect_raised_forearm_targets(V, sign):
    """Detecta cotovelo e punho para personagens com antebraços erguidos (ex.: Rhea Voss)."""
    sx = sign * V[:, 0]
    # Cotovelo: faixa externa média (|X| 0.34..0.52, Z 1.00..1.32)
    em = (sx > 0.34) & (sx < 0.54) & (V[:, 2] > 0.98) & (V[:, 2] < 1.34) & (V[:, 1] > -0.35) & (V[:, 1] < 0.25)
    epts = V[em]
    if len(epts) < 15:
        elbow = np.array([sign * 0.43, -0.04, 1.18], dtype=np.float64)
    else:
        elbow = np.array([float(np.median(epts[:, 0])), float(np.median(epts[:, 1])), float(np.percentile(epts[:, 2], 40))], dtype=np.float64)

    # Punho/mão levantada: parte mais externa alta (|X| > 0.50, Z > 1.25)
    wm = (sx > 0.50) & (sx < 0.88) & (V[:, 2] > 1.24) & (V[:, 2] < 1.72) & (V[:, 1] > -0.35) & (V[:, 1] < 0.25)
    wpts = V[wm]
    if len(wpts) < 15:
        wrist = np.array([sign * 0.65, -0.06, 1.48], dtype=np.float64)
    else:
        xmax = float(np.percentile(sign * wpts[:, 0], 95))
        tip = wpts[sign * wpts[:, 0] >= xmax - 0.12]
        if len(tip) < 8:
            tip = wpts
        wrist = np.array([float(np.median(tip[:, 0])), float(np.median(tip[:, 1])), float(np.median(tip[:, 2]))], dtype=np.float64)
    return elbow, wrist


def build_clean_geodesic_skinning(mesh, arm):
    """Skinning geodésico nos 22 ossos estruturais Mixamo: zero sangramento tronco/braço e mãos garantidas."""
    V = get_world_coords_np(mesh)
    N = V.shape[0]
    me = mesh.data

    # Limpa grupos antigos
    for vg in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(vg)

    # Grafo de arestas para distância geodésica
    ne = len(me.edges)
    ev = np.empty(ne * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape((ne, 2))
    elen = np.linalg.norm(V[ev[:, 0]] - V[ev[:, 1]], axis=1)
    adj = [[] for _ in range(N)]
    for (a_i, b_i), l in zip(ev.tolist(), elen.tolist()):
        adj[a_i].append((b_i, l))
        adj[b_i].append((a_i, l))

    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    shoulder_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).z)

    bone_segs = []
    for bname in DEFORM_BONES:
        b = arm.data.bones.get(bname)
        if not b:
            continue
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float64)
        side = 0
        if "Left" in bname or "Right" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
        is_arm = any(k in bname for k in ("Arm", "Hand"))
        is_hand = ("Hand" in bname)
        is_head = (bname == "mixamorig:Head")
        sigma = 0.072 if is_arm else (0.078 if is_leg else (0.11 if is_head else 0.095))
        vg = mesh.vertex_groups.new(name=bname)
        bone_segs.append((bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg))

    B = len(bone_segs)
    W = np.zeros((N, B), dtype=np.float64)

    def geodesic_dist_from_seg(h, t, side, is_arm, is_hand, is_leg):
        ab = t - h
        ab2 = float(np.dot(ab, ab)) + 1e-8
        u = np.clip(np.sum((V - h) * ab, axis=1) / ab2, 0.0, 1.0)
        d_euc = np.linalg.norm(V - (h + u[:, None] * ab[None, :]), axis=1)

        # Máscara lateral para sementes nunca cruzarem para o lado oposto nem pegarem o tronco
        valid = np.ones(N, dtype=bool)
        if is_arm and side != 0:
            valid &= (side * V[:, 0] > 0.14)
            # Evita pegar asa alta muito acima do ombro como semente do braço
            valid &= (V[:, 2] < shoulder_z + 0.14)
        elif is_leg and side != 0:
            valid &= (side * V[:, 0] > -0.005) & (V[:, 2] < hips_z + 0.08)

        seeds = np.zeros(N, dtype=bool)
        bins = np.minimum((u * 8).astype(int), 7)
        for k in range(8):
            mk = valid & (bins == k)
            if not mk.any():
                continue
            dmin = d_euc[mk].min()
            if is_arm and dmin > 0.22:
                continue
            tol = 0.032 if is_hand else 0.024
            seeds |= mk & (d_euc < dmin + tol)

        # Garantia extra para mãos: pega os 80 vértices mais próximos do osso da mão no lado correto
        if is_hand and seeds.sum() < 40:
            cand = np.where(valid)[0]
            if len(cand) > 0:
                order = cand[np.argsort(d_euc[cand])[:80]]
                seeds[order] = True

        dist = np.full(N, np.inf)
        heap = []
        for vi in np.where(seeds)[0]:
            dist[vi] = d_euc[vi]
            heap.append((float(d_euc[vi]), int(vi)))
        heapq.heapify(heap)

        max_geo = 0.58 if is_arm else 0.72
        while heap:
            dv, vi = heapq.heappop(heap)
            if dv > dist[vi] or dv > max_geo:
                continue
            for wj, l in adj[vi]:
                nd = dv + l
                if nd < dist[wj]:
                    dist[wj] = nd
                    heapq.heappush(heap, (nd, wj))

        # Limites rígidos anatômicos (impede tronco/quadril de ir com o braço ou perna cruzar o meio)
        if is_arm and side != 0:
            cap = 0.34 if is_hand else 0.22
            dist[d_euc > cap] = np.inf
            dist[side * V[:, 0] < 0.16] = np.inf
            # Quadril/saia perto do tronco nunca é puxado por braço/mão
            in_torso = (np.abs(V[:, 0]) < 0.27) & (V[:, 2] < shoulder_z - 0.14)
            dist[in_torso] = np.inf
        elif is_leg and side != 0:
            dist[side * V[:, 0] < -0.005] = np.inf
            dist[V[:, 2] > hips_z + 0.06] = np.inf
        return dist, d_euc

    for bi, (bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg) in enumerate(bone_segs):
        g, d_euc = geodesic_dist_from_seg(h, t, side, is_arm, is_hand, is_leg)
        # Para tronco/cabeça/ombros, usa blend suave de distância euclidiana para cobrir ilhas desconexas (ex.: asas, ombreiras, capas!)
        if not is_arm and not is_leg:
            eff_d = np.minimum(g, d_euc * 1.12)
            if is_head:
                above_neck = V[:, 2] > (neck_z + 0.04)
                eff_d = np.where(above_neck & (np.abs(V[:, 0]) < 0.28), eff_d * 0.55, eff_d)
            W[:, bi] = np.exp(-((eff_d / sigma) ** 2))
        elif is_arm and side != 0:
            # Pontas de dedos/manoplas/punhos que sejam ilhas desconexas fora do tronco também acompanham a mão/braço do mesmo lado!
            outer_arm_zone = (side * V[:, 0] > 0.30) & (V[:, 2] > 0.62) & (V[:, 2] < shoulder_z + 0.08)
            cap = 0.34 if is_hand else 0.22
            euc_arm = np.where(outer_arm_zone & (d_euc <= cap), d_euc * 1.08, np.inf)
            eff_d = np.minimum(g, euc_arm)
            W[:, bi] = np.where(np.isfinite(eff_d), np.exp(-((eff_d / sigma) ** 2)), 0.0)
        else:
            W[:, bi] = np.where(np.isfinite(g), np.exp(-((g / sigma) ** 2)), 0.0)

    # Garante que nenhuma mão fique com < 60 vértices (evita Unity optimizeBones remover LeftHand/RightHand)
    for bi, (bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg) in enumerate(bone_segs):
        if not is_hand:
            continue
        strong = np.sum(W[:, bi] > 0.15)
        if strong < 60:
            ab = t - h
            ab2 = float(np.dot(ab, ab)) + 1e-8
            u = np.clip(np.sum((V - h) * ab, axis=1) / ab2, 0.0, 1.0)
            d_euc = np.linalg.norm(V - (h + u[:, None] * ab[None, :]), axis=1)
            cand = np.where((side * V[:, 0] > 0.28) & (V[:, 2] < shoulder_z + 0.12))[0]
            if len(cand) > 0:
                nearest = cand[np.argsort(d_euc[cand])[:120]]
                W[nearest, bi] = np.maximum(W[nearest, bi], 0.90)

    # Fallback para vértices isolados: se estiver na zona externa do braço/mão (|X| > 0.30), vai para o osso do braço do MESMO lado (nunca para Hips!); senão tronco/cabeça.
    w_sum = np.sum(W, axis=1, keepdims=True)
    zero_vs = np.where(w_sum[:, 0] < 1e-8)[0]
    if len(zero_vs) > 0:
        non_arm_bis = [k for k in range(B) if not bone_segs[k][5]]
        left_arm_bis = [k for k in range(B) if bone_segs[k][5] and bone_segs[k][3] > 0]
        right_arm_bis = [k for k in range(B) if bone_segs[k][5] and bone_segs[k][3] < 0]
        for vi in zero_vs:
            v = V[vi]
            if abs(v[0]) > 0.30 and 0.62 < v[2] < shoulder_z + 0.08:
                pool = left_arm_bis if v[0] > 0 else right_arm_bis
            else:
                pool = non_arm_bis
            if not pool:
                pool = non_arm_bis
            best_bi = min(pool, key=lambda k: float(np.sum((v - 0.5 * (bone_segs[k][1] + bone_segs[k][2])) ** 2)))
            W[vi, best_bi] = 1.0
        w_sum = np.sum(W, axis=1, keepdims=True)

    W /= np.maximum(w_sum, 1e-8)

    top_idx = np.argpartition(-W, 4, axis=1)[:, :4]
    row = np.arange(N)[:, None]
    top_w = W[row, top_idx]
    top_w /= np.maximum(np.sum(top_w, axis=1, keepdims=True), 1e-8)

    for vi in range(N):
        for slot in range(4):
            bi = int(top_idx[vi, slot])
            wv = float(top_w[vi, slot])
            if wv > 0.002:
                bone_segs[bi][9].add([vi], wv, 'REPLACE')

    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    try:
        bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.45, repeat=3)
        bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    except Exception as e:
        print(f"  [WARN smooth] {e}")
    bpy.ops.object.mode_set(mode='OBJECT')


def bake_to_canonical_tpose(mesh, arm, canon_dirs):
    """Assa a malha + armature da pose encaixada (A-Pose / antebraço erguido) para a T-Pose canônica Mixamo."""
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')

    for s in ("Left", "Right"):
        for part in ("Arm", "ForeArm", "Hand"):
            bname = f"mixamorig:{s}{part}"
            pb = arm.pose.bones.get(bname)
            if not pb or bname not in canon_dirs:
                continue
            bpy.context.view_layer.update()
            head = pb.head.copy()
            cur_dir = (pb.tail - pb.head).normalized()
            target_dir = canon_dirs[bname]
            R = cur_dir.rotation_difference(target_dir).to_matrix().to_4x4()
            pb.matrix = mathutils.Matrix.Translation(head) @ R @ mathutils.Matrix.Translation(-head) @ pb.matrix
            bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode='OBJECT')

    # Aplica deformação na malha e congela T-Pose como Rest Pose da Armature
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    mod = next((m for m in mesh.modifiers if m.type == 'ARMATURE'), None)
    if mod:
        bpy.ops.object.modifier_apply(modifier=mod.name)

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT')

    nm = mesh.modifiers.new(name="Armature", type='ARMATURE')
    nm.object = arm
    bpy.context.view_layer.update()


def reset_stale_human_description_in_meta(fbx_path):
    """
    Limpa o humanDescription.human / skeleton antigo (que tinha a pose quebrada -80°) no .fbx.meta,
    preservando 100% guid, externalObjects (materiais) e animationType: 3 + autoGenerateAvatarMappingIfUnspecified: 1
    para que a Unity gere um Avatar Humanoid 100% limpo a partir do novo FBX em T-Pose canônica.
    """
    meta_path = fbx_path + ".meta"
    if not os.path.exists(meta_path):
        return
    with open(meta_path, "r", encoding="utf-8") as rf:
        text = rf.read()

    # Substitui o bloco `human:\n    - ...` até `skeleton:` por `human: []\n    skeleton:`
    text2 = re.sub(
        r"(  humanDescription:\r?\n    serializedVersion: \d+\r?\n    human:)\r?\n(?:    - [\s\S]*?)(?=\r?\n    skeleton:)",
        r"\1 []",
        text,
        count=1,
    )
    # Substitui o bloco `skeleton:\n    - ...` até `armTwist:` por `skeleton: []`
    text3 = re.sub(
        r"(    skeleton:)\r?\n(?:    - [\s\S]*?)(?=\r?\n    armTwist:)",
        r"\1 []",
        text2,
        count=1,
    )
    if text3 != text:
        with open(meta_path, "w", encoding="utf-8", newline="\n") as wf:
            wf.write(text3)


def rerig_single_character(sub, out_id, blend_path, mode, from_blend1=False):
    src_blend = (blend_path + "1") if (from_blend1 and os.path.exists(blend_path + "1")) else blend_path
    print(f"\n=== [{out_id}] ({sub} | mode={mode} | src={os.path.basename(src_blend)}) ===")
    if not os.path.exists(src_blend):
        raise FileNotFoundError(f"Blend ausente: {src_blend}")

    bpy.ops.wm.open_mainfile(filepath=src_blend)

    # Remove câmeras/luzes/armatures antigos, mantendo apenas a malha limpa original
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        raise RuntimeError(f"Nenhuma malha em {blend_path}")
    mesh = max(meshes, key=lambda o: len(o.data.vertices))

    # Se a malha estiver sob Armature, desvincula mantendo o mesh rest-pose limpo
    for mod in list(mesh.modifiers):
        if mod.type == 'ARMATURE':
            mesh.modifiers.remove(mod)
    mesh.parent = None
    mesh.matrix_world = mathutils.Matrix.Identity(4)

    for o in list(bpy.data.objects):
        if o != mesh:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()

    # Mede altura efetiva da malha
    V = get_world_coords_np(mesh)
    zmin = float(V[:, 2].min())
    if abs(zmin) > 0.002:
        co = np.empty(len(mesh.data.vertices) * 3, dtype=np.float32)
        mesh.data.vertices.foreach_get("co", co)
        co = co.reshape((-1, 3))
        co[:, 2] -= zmin
        mesh.data.vertices.foreach_set("co", co.ravel())
        mesh.data.update()
        V = get_world_coords_np(mesh)
    eff_h = float(np.percentile(V[:, 2], 99.2))
    target_arm_h = max(1.70, min(1.94, eff_h))

    # Importa Armature Mixamo 78 ossos limpa (Hero_TPose_Avatar.fbx)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_TPOSE_FBX)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new_objs if o.type == 'ARMATURE'), None)
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    bpy.context.view_layer.update()

    # Ajusta escala do esqueleto para casar com a altura real do personagem
    head_top = arm.data.bones.get("mixamorig:HeadTop_End") or arm.data.bones.get("mixamorig:Head")
    arm_h = float((arm.matrix_world @ head_top.tail_local).z) if head_top else 1.844
    if arm_h > 0.5:
        ratio = target_arm_h / arm_h
        arm.scale = (arm.scale[0] * ratio, arm.scale[1] * ratio, arm.scale[2] * ratio)
        bpy.context.view_layer.update()

    # Captura direções canônicas da T-Pose ANTES de encaixar na A-Pose
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones

    canon_dirs = {}
    for s in ("Left", "Right"):
        for part in ("Arm", "ForeArm", "Hand"):
            b = eb.get(f"mixamorig:{s}{part}")
            if b:
                canon_dirs[b.name] = (b.tail - b.head).normalized()

    mw_inv = arm.matrix_world.to_3x3().inverted()
    axis_fwd_local = (mw_inv @ mathutils.Vector((0.0, 1.0, 0.0))).normalized()

    def bend_subtree_in_z(bone_name, angle_deg, go_down=True):
        b = eb.get(bone_name)
        if not b or abs(angle_deg) < 1.0:
            return
        piv = b.head.copy()
        r_pos = mathutils.Matrix.Rotation(math.radians(angle_deg), 3, axis_fwd_local)
        r_neg = mathutils.Matrix.Rotation(math.radians(-angle_deg), 3, axis_fwd_local)
        t_pos_w = arm.matrix_world @ (piv + r_pos @ (b.tail - piv))
        t_neg_w = arm.matrix_world @ (piv + r_neg @ (b.tail - piv))
        chosen = r_pos if ((t_pos_w.z < t_neg_w.z) if go_down else (t_pos_w.z > t_neg_w.z)) else r_neg
        rotate_subtree_snapshot_rigid(eb, bone_name, piv, chosen)

    if mode == "raised_forearms":
        # 1) Braço superior desce ~36° até o cotovelo
        bend_subtree_in_z("mixamorig:LeftArm", 36.0, go_down=True)
        bend_subtree_in_z("mixamorig:RightArm", 36.0, go_down=True)
        # 2) Antebraço sobe para encaixar nas mãos erguidas
        for s, sign in (("Left", 1.0), ("Right", -1.0)):
            _, wrist_w = detect_raised_forearm_targets(V, sign)
            fa = eb.get(f"mixamorig:{s}ForeArm")
            if fa:
                e_w = arm.matrix_world @ fa.head
                cur_w = ((arm.matrix_world @ fa.tail) - e_w).normalized()
                tgt_w = (mathutils.Vector(wrist_w.tolist()) - e_w).normalized()
                cur_l = (mw_inv @ cur_w).normalized()
                tgt_l = (mw_inv @ tgt_w).normalized()
                R = cur_l.rotation_difference(tgt_l).to_matrix()
                rotate_subtree_snapshot_rigid(eb, f"mixamorig:{s}ForeArm", fa.head.copy(), R)
        print("  [FIT] raised_forearms fitted cleanly")
    else:
        # Calcula ângulo A-Pose real a partir da posição ombro -> mão em cada lado
        angles = {}
        for s, sign in (("Left", 1.0), ("Right", -1.0)):
            b = eb.get(f"mixamorig:{s}Arm")
            sh_w = np.array(arm.matrix_world @ b.head, dtype=np.float64)
            ht = detect_side_hand_target(V, sign, sh_w)
            if ht is not None:
                dx = max(0.08, sign * (ht[0] - sh_w[0]))
                dz = sh_w[2] - ht[2]
                # O braço Mixamo já nasce inclinado ~17° para baixo no ombro; medimos o ângulo total desejado vs osso atual
                arm_dir_w = np.array((arm.matrix_world @ eb[f"mixamorig:{s}Hand"].head) - (arm.matrix_world @ b.head), dtype=np.float64)
                cur_ang = math.degrees(math.atan2(-arm_dir_w[2], max(1e-4, sign * arm_dir_w[0])))
                tgt_ang = math.degrees(math.atan2(dz, dx))
                delta = max(0.0, min(55.0, tgt_ang - cur_ang))
                angles[s] = delta
            else:
                angles[s] = 36.0
        # Se ambos os lados forem próximos (<= 10°), simetriza para estabilidade máxima (ignora asa assimétrica)
        if abs(angles["Left"] - angles["Right"]) <= 10.0:
            avg = 0.5 * (angles["Left"] + angles["Right"])
            angles["Left"] = angles["Right"] = avg
        else:
            # Se um lado tiver asa/prop distorcendo, usa o menor ângulo plausível ou média moderada
            lo, hi = min(angles["Left"], angles["Right"]), max(angles["Left"], angles["Right"])
            if hi - lo > 14.0:
                avg = 0.5 * (lo + hi)
                angles["Left"] = angles["Right"] = avg
        bend_subtree_in_z("mixamorig:LeftArm", angles["Left"], go_down=True)
        bend_subtree_in_z("mixamorig:RightArm", angles["Right"], go_down=True)
        print(f"  [FIT] A-Pose rigid bend L={angles['Left']:.1f}d R={angles['Right']:.1f}d")

    bpy.ops.object.mode_set(mode='OBJECT')

    # Parenteia e aplica skinning geodésico limpo
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_NAME')

    build_clean_geodesic_skinning(mesh, arm)

    # Assa para T-Pose Canônica Mixamo!
    bake_to_canonical_tpose(mesh, arm, canon_dirs)

    # Garante pés exatamente em Z = 0 após o bake
    V_post = get_world_coords_np(mesh)
    zmin_post = float(V_post[:, 2].min())
    if abs(zmin_post) > 0.002:
        co = np.empty(len(mesh.data.vertices) * 3, dtype=np.float32)
        mesh.data.vertices.foreach_get("co", co)
        co = co.reshape((-1, 3))
        co[:, 2] -= zmin_post
        mesh.data.vertices.foreach_set("co", co.ravel())
        mesh.data.update()
        arm.location.z -= zmin_post
        bpy.context.view_layer.update()

    # Verifica simetria pós-bake e contagem de pesos nas mãos
    def b_ang(n):
        b = arm.data.bones.get(n)
        d = ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()
        return math.degrees(math.atan2(d.z, abs(d.x)))

    vgs = {vg.name: vg.index for vg in mesh.vertex_groups}
    def vgc(n):
        idx = vgs.get(n, -1)
        if idx < 0: return 0
        return sum(1 for v in mesh.data.vertices if any(g.group == idx and g.weight > 0.05 for g in v.groups))

    la, lfa, ra, rfa = b_ang("mixamorig:LeftArm"), b_ang("mixamorig:LeftForeArm"), b_ang("mixamorig:RightArm"), b_ang("mixamorig:RightForeArm")
    wlh, wrh = vgc("mixamorig:LeftHand"), vgc("mixamorig:RightHand")
    print(f"  [BAKED T-POSE] LA={la:+.1f}d LFA={lfa:+.1f}d RA={ra:+.1f}d RFA={rfa:+.1f}d | wLH={wlh} wRH={wrh}")
    if abs(la - ra) > 2.0 or abs(lfa - rfa) > 2.0 or wlh < 40 or wrh < 40:
        raise RuntimeError(f"FALHA DE VALIDAÇÃO EM {out_id}: LA={la} RA={ra} LFA={lfa} RFA={rfa} wLH={wlh} wRH={wrh}")

    # Salva .blend atualizado (sem sobrescrever o backup .blend1 original!) e exporta .fbx no caminho oficial Unity
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    out_fbx = os.path.join(UNITY_CHAR_DIR, sub, f"{out_id}.fbx")
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=False,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,
        object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
        embed_textures=False,
        axis_forward='-Z',
        axis_up='Y',
    )
    reset_stale_human_description_in_meta(out_fbx)
    print(f"  [EXPORTED] {out_fbx} ({os.path.getsize(out_fbx)/1024/1024:.2f} MB) + .meta humanDescription reset OK")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only_set = None
    from_blend1 = ("--from-blend1" in argv)
    for i, a in enumerate(argv):
        if a == "--only" and i + 1 < len(argv):
            only_set = set(x.strip() for x in argv[i + 1].split(",") if x.strip())

    targets = [t for t in ALL_31_TARGETS if (only_set is None or t[1] in only_set)]
    print(f"[MASTER RE-RIG] Processing {len(targets)} character(s) (from_blend1={from_blend1})...")
    ok, fail = 0, []
    for sub, out_id, bp, mode in targets:
        try:
            rerig_single_character(sub, out_id, bp, mode, from_blend1=from_blend1)
            ok += 1
        except Exception as exc:
            print(f"  [ERROR] {out_id}: {exc}")
            fail.append((out_id, str(exc)))

    print(f"\n[SUMMARY] OK={ok}/{len(targets)} FAIL={len(fail)}")
    for fid, msg in fail:
        print(f"  FAIL {fid}: {msg}")
    if fail:
        sys.exit(1)


if __name__ == "__main__":
    main()
