# PLANET DISCOVER — Fix do rig dos braços do Class_12_Saqueador (Blender 3.3.21 LTS)
#
# Bug (build Win64/Linux64 de 27/11/2026):
#   Class_12_Saqueador.fbx -> "Rig Error: Invalid Avatar Rig Configuration.
#   Required human bone 'RightHand' not found" => Avatar Humanoid inválido, classe sem animação.
# Causa raiz:
#   A malha do Saqueador NÃO está em A-Pose: cotovelos dobrados e mãos erguidas na altura do ombro.
#   batch_rig_arcana_classes.py (detect_arm_angle_deg) não detectou isso e deixou o esqueleto
#   Mixamo em T-Pose horizontal, com cotovelo/mão FORA da malha (mão em x=±0,72 m, malha termina
#   em x=-0,46/+0,57). Resultado: RightHand ficou com 0 vértices; com optimizeBones=1 a Unity
#   remove o osso sem peso -> o Humanoid perde 'RightHand'.
# Correção (mesmo padrão do rig_khardun_enemies_and_npcs_tpose.py):
#   1) encaixa Arm/ForeArm/Hand de cada lado nas juntas reais da malha (centróide local dos vértices);
#   2) refaz o skinning nos mesmos 22 ossos/sigmas do pipeline, com distância geodésica na malha;
#   3) assa a pose para a T-Pose canônica Mixamo (direções do Hero_TPose_Avatar) e aplica como rest;
#   4) exporta o FBX no MESMO caminho e com os MESMOS parâmetros do pipeline (o .meta/GUID não muda).
#
# Entrada: o Class_12_Saqueador_Rigged.blend ORIGINAL (commit e6e4609), não o já corrigido.
# Uso: blender-3.3.21 -b BlenderSource/Characters/RiggedClasses/Class_12_Saqueador_Rigged.blend \
#        --python BlenderSource/Scripts/fix_class12_saqueador_arm_rig.py -- <fbx_out> <blend_out>
import bpy, sys, math, mathutils
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
FBX_OUT = argv[0]
BLEND_OUT = argv[1] if len(argv) > 1 else None

arm = bpy.data.objects["Armature"]
mesh = next(o for o in bpy.data.objects if o.type == 'MESH')

def world_co(obj):
    me = obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    mw = np.array(obj.matrix_world)
    return co @ mw[:3, :3].T + mw[:3, 3]

V = world_co(mesh)

# Palpites das juntas (mundo, metros) medidos nas projeções frente/topo da malha (x<0 = lado direito do personagem)
GUESS = {
    "Right": {"elbow": (-0.29, -0.03, 1.29), "wrist": (-0.375, -0.15, 1.45), "tip": (-0.43, -0.19, 1.53)},
    "Left":  {"elbow": ( 0.41, -0.03, 1.28), "wrist": ( 0.50, -0.14, 1.44), "tip": ( 0.54, -0.17, 1.53)},
}

def refine(p, side_sign, r=0.055, it=4):
    p = np.array(p, dtype=np.float64)
    for _ in range(it):
        m = (np.linalg.norm(V - p, axis=1) < r) & (side_sign * V[:, 0] > 0.12)
        if m.sum() < 8:
            break
        p = V[m].mean(axis=0)
    return p

mwi = arm.matrix_world.inverted()
def to_arm(p):
    return mwi @ mathutils.Vector(tuple(float(x) for x in p))

# Direções canônicas Mixamo (antes de editar) para a T-Pose final
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.data.edit_bones
canon = {}
for s in ("Left", "Right"):
    for b in ("Arm", "ForeArm", "Hand"):
        e = eb["mixamorig:%s%s" % (s, b)]
        canon[e.name] = (e.tail - e.head).normalized()

def move_subtree_rigid(root, new_head, new_dir):
    """Move root (e filhos) rigidamente: head -> new_head e direção -> new_dir."""
    old_head = root.head.copy()
    old_dir = (root.tail - root.head).normalized()
    R = old_dir.rotation_difference(new_dir).to_matrix()
    stack = [root]
    while stack:
        b = stack.pop()
        b.head = new_head + R @ (b.head - old_head)
        b.tail = new_head + R @ (b.tail - old_head)
        stack.extend(b.children)

joints = {}
for s, sign in (("Right", -1.0), ("Left", 1.0)):
    g = GUESS[s]
    elbow = refine(g["elbow"], sign)
    wrist = refine(g["wrist"], sign)
    tip = refine(g["tip"], sign, r=0.035)
    joints[s] = (elbow, wrist, tip)
    a_ = eb["mixamorig:%sArm" % s]
    f_ = eb["mixamorig:%sForeArm" % s]
    h_ = eb["mixamorig:%sHand" % s]
    E, W, T = to_arm(elbow), to_arm(wrist), to_arm(tip)
    # Hand (+dedos) primeiro, depois ForeArm, depois a cauda do Arm
    hand_len = (h_.tail - h_.head).length
    move_subtree_rigid(h_, W, (T - W).normalized())
    f_.head = E; f_.tail = W
    a_.tail = E
    print("[JOINTS] %s elbow=%s wrist=%s tip=%s" % (s, np.round(elbow, 3), np.round(wrist, 3), np.round(tip, 3)))
bpy.ops.object.mode_set(mode='OBJECT')

# ---- Skinning ----
# Mesmos 22 ossos, mesmos sigmas e mesmo pós-processo (4 influências, suavizar, normalizar) do
# batch_rig_arcana_classes.py, mas com distância GEODÉSICA (ao longo das arestas da malha) em vez de
# euclidiana. Motivo: o cotovelo direito do Saqueador fica a ~7 cm do tronco e do rabo de cavalo;
# com distância em linha reta o braço puxava tronco e cabelo junto. (Bone Heat do Blender falha
# nessa malha Rodin: "failed to find solution".)
import heapq
DEFORM_BONES = [
    "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2",
    "mixamorig:Neck", "mixamorig:Head",
    "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
    "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
    "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
    "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
]
for vg in list(mesh.vertex_groups):
    mesh.vertex_groups.remove(vg)
me = mesh.data
ne = len(me.edges)
ev = np.empty(ne * 2, dtype=np.int64); me.edges.foreach_get("vertices", ev); ev = ev.reshape((ne, 2))
elen = np.linalg.norm(V[ev[:, 0]] - V[ev[:, 1]], axis=1)
N = V.shape[0]
adj = [[] for _ in range(N)]
for (a_, b_), l in zip(ev.tolist(), elen.tolist()):
    adj[a_].append((b_, l)); adj[b_].append((a_, l))

ARM_EUCLID_CAP = 0.10   # m: braço/antebraço não pegam vértices a mais de 10 cm do osso
HAND_EUCLID_CAP = 0.10  # m: mão + garras

def geodesic_from_segment(h, t, cap=None):
    ab = t - h; ab2 = float(np.dot(ab, ab)) + 1e-8
    u = np.clip(np.sum((V - h) * ab, axis=1) / ab2, 0.0, 1.0)
    d = np.linalg.norm(V - (h + u[:, None] * ab[None, :]), axis=1)
    # Sementes: o anel de vértices mais próximo do osso em 8 fatias ao longo do segmento
    seeds = np.zeros(N, dtype=bool)
    bins = np.minimum((u * 8).astype(int), 7)
    for k in range(8):
        mk = bins == k
        if not mk.any():
            continue
        dmin = d[mk].min()
        seeds |= mk & (d < dmin + 0.02)
    dist = np.full(N, np.inf)
    heap = []
    for vi in np.where(seeds)[0]:
        dist[vi] = d[vi]; heap.append((float(d[vi]), int(vi)))
    heapq.heapify(heap)
    while heap:
        dv, vi = heapq.heappop(heap)
        if dv > dist[vi] or dv > 0.6:
            continue
        for wj, l in adj[vi]:
            nd = dv + l
            if nd < dist[wj]:
                dist[wj] = nd; heapq.heappush(heap, (nd, wj))
    if cap is not None:
        dist[d > cap] = np.inf
    return dist

bone_segs = []
for bname in DEFORM_BONES:
    b = arm.data.bones.get(bname)
    h = np.array(arm.matrix_world @ b.head_local); t = np.array(arm.matrix_world @ b.tail_local)
    is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
    is_arm = any(k in bname for k in ("Arm", "Hand"))
    is_head = (bname == "mixamorig:Head")
    sigma = 0.075 if (is_arm or is_leg) else (0.11 if is_head else 0.095)
    vg = mesh.vertex_groups.new(name=bname)
    bone_segs.append((bname, h, t, sigma, vg))
B = len(bone_segs)
W8 = np.zeros((N, B))
for bi, (bname, h, t, sigma, vg) in enumerate(bone_segs):
    is_arm_chain = any(k in bname for k in ("Arm", "Hand"))
    cap = (HAND_EUCLID_CAP if "Hand" in bname else ARM_EUCLID_CAP) if is_arm_chain else None
    g = geodesic_from_segment(h, t, cap)
    W8[:, bi] = np.where(np.isfinite(g), np.exp(-((g / sigma) ** 2)), 0.0)
top_idx = np.argpartition(-W8, 4, axis=1)[:, :4]
row = np.arange(N)[:, None]
top_w = W8[row, top_idx]
ws = top_w.sum(axis=1, keepdims=True)
for vi in np.where(ws[:, 0] < 1e-8)[0]:
    v = V[vi]
    best = min(range(B), key=lambda k: float(np.sum((v - 0.5 * (bone_segs[k][1] + bone_segs[k][2])) ** 2)))
    top_idx[vi] = [best] * 4; top_w[vi] = [1.0, 0, 0, 0]
ws = top_w.sum(axis=1, keepdims=True)
top_w = top_w / np.maximum(ws, 1e-8)
for vi in range(N):
    seen = {}
    for s_ in range(4):
        bi = int(top_idx[vi, s_]); w = float(top_w[vi, s_])
        if w > 0.002:
            seen[bi] = seen.get(bi, 0.0) + w
    for bi, w in seen.items():
        bone_segs[bi][4].add([int(vi)], w, 'REPLACE')
bpy.ops.object.select_all(action='DESELECT')
mesh.select_set(True); bpy.context.view_layer.objects.active = mesh
bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.45, repeat=3)
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
bpy.ops.object.mode_set(mode='OBJECT')
print("[SKIN] vertices sem peso:", sum(1 for v in mesh.data.vertices if not v.groups))

# ---- Assa a pose para a T-Pose canônica Mixamo ----
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
for s in ("Left", "Right"):
    for b in ("Arm", "ForeArm", "Hand"):
        pb = arm.pose.bones["mixamorig:%s%s" % (s, b)]
        bpy.context.view_layer.update()
        head = pb.head.copy(); cur = (pb.tail - pb.head).normalized()
        R = cur.rotation_difference(canon[pb.name]).to_matrix().to_4x4()
        pb.matrix = mathutils.Matrix.Translation(head) @ R @ mathutils.Matrix.Translation(-head) @ pb.matrix
        bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode='OBJECT')

bpy.ops.object.select_all(action='DESELECT')
mesh.select_set(True); bpy.context.view_layer.objects.active = mesh
mod = next(m for m in mesh.modifiers if m.type == 'ARMATURE')
bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')
nm = mesh.modifiers.new(name="Armature", type='ARMATURE'); nm.object = arm
bpy.context.view_layer.update()

if BLEND_OUT:
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)

bpy.ops.export_scene.fbx(
    filepath=FBX_OUT, use_selection=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
    bake_space_transform=False, object_types={'ARMATURE', 'MESH'}, use_mesh_modifiers=True,
    mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO',
    embed_textures=False, axis_forward='-Z', axis_up='Y',
)
print("[OK] Class_12_Saqueador arm rig fixed ->", FBX_OUT)
