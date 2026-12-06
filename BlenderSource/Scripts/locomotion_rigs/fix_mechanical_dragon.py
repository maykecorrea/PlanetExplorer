# DS-15 round 7 — Mechanical Dragon (hidra de 4 patas): correção técnica do skin + cadeia de perna para IK.
# Uso: blender -b --factory-startup --python fix_mechanical_dragon.py -- <in.fbx> <out.fbx> <qa_prefix>
# 1) Pesos: a malha não é simétrica (a pata traseira esquerda foi esculpida dobrada no meio do passo), então não dá para
#    copiar peso vértice a vértice do lado direito. Em vez disso, o peso TOTAL de perna de cada vértice vai para a perna do
#    lado (x) e da metade (y: frente < 0,30 m < trás) dele — a mesma estrutura do lado direito (FR só na frente, BR só atrás).
#    Corrige a pata dianteira esquerda com 15–36% em Leg_BL (e 1–4% de Leg_FL nas pernas direitas).
# 2) Cadeia: cada perna era 1 osso só. Leg_X fica IGUAL (os clips continuam valendo) e ganha filhos Leg_X_Lower (joelho →
#    tornozelo) e Leg_X_Foot (tornozelo → sola), posicionados pela geometria da própria perna; o peso de perna do vértice é
#    repartido entre os 3 pela distância aos segmentos (os pesos de Chest/Torso/Tail não mudam).
# 3) Exporta com as mesmas 6 ações (24 fps; takes "HydraArmature|<Ação>").
import bpy, sys, numpy as np, math
from mathutils import Vector
argv = sys.argv[sys.argv.index('--') + 1:]
src, dst, qa = argv[0], argv[1], argv[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
sc = bpy.context.scene; sc.render.fps = 24
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
me_o = [o for o in bpy.data.objects if o.type == 'MESH'][0]; me = me_o.data
mw = me_o.matrix_world
co = np.array([list(mw @ v.co) for v in me.vertices]); n = len(co)
names = [g.name for g in me_o.vertex_groups]
W = np.zeros((n, len(names)))
for v in me.vertices:
    for g in v.groups: W[v.index, g.group] = g.weight
LEGS = ['Leg_FL', 'Leg_FR', 'Leg_BL', 'Leg_BR']
li = {l: names.index(l) for l in LEGS}
SPLIT_Y = 0.30
before = {l: int((W.argmax(1) == li[l]).sum()) for l in LEGS}
T = sum(W[:, li[l]] for l in LEGS)
side_left = co[:, 0] > 0.05; side_right = co[:, 0] < -0.05; front = co[:, 1] < SPLIT_Y
target = np.where(side_left & front, li['Leg_FL'], np.where(side_left & ~front, li['Leg_BL'],
         np.where(side_right & front, li['Leg_FR'], np.where(side_right & ~front, li['Leg_BR'], -1))))
moved = 0
for i in np.nonzero((T > 0) & (target >= 0))[0]:
    t = target[i]
    if abs(W[i, t] - T[i]) > 1e-6: moved += 1
    for l in LEGS: W[i, li[l]] = 0.0
    W[i, t] = T[i]
# canela/pé com peso do corpo (Tail_1/2 até 30% na traseira direita, Chest/Torso nas dianteiras): o rabo/peito animados
# arrastam o pé plantado. Abaixo de Z_FULL tudo vai para a perna; entre Z_FULL e Z_BODY mistura linear (coxa segue o corpo).
Z_FULL, Z_BODY = 0.45, 0.65
T = sum(W[:, li[l]] for l in LEGS)
legcols = [li[l] for l in LEGS]
r = np.clip((Z_BODY - co[:, 2]) / (Z_BODY - Z_FULL), 0.0, 1.0)
cleaned = 0
for i in np.nonzero((T >= 0.4) & (r > 0))[0]:
    t = int(np.argmax(W[i, legcols])); lc = legcols[t]
    other = 1.0 - T[i]
    if other <= 1e-6: continue
    take = other * r[i]
    mask = np.ones(W.shape[1], bool); mask[legcols] = False
    W[i, mask] *= (1.0 - r[i])
    W[i, lc] += take; cleaned += 1
print('[fix] canela/pé sem peso do corpo:', cleaned, 'vértices')
after = {l: int((W.argmax(1) == li[l]).sum()) for l in LEGS}
print('[fix] dominant before', before, 'after', after, 'vertices changed', moved)

# geometria de cada perna (vértices com >= 40% de peso na perna)
bones_w = {b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in arm.data.bones}
chain = {}
for l in LEGS:
    idx = np.nonzero(W[:, li[l]] >= 0.4)[0]; P = co[idx]
    H = np.array(bones_w[l][0])
    zmin = P[:, 2].min(); sole = P[P[:, 2] <= zmin + 0.04]
    S = np.array([sole[:, 0].mean(), sole[:, 1].mean(), zmin])
    A = S + np.array([0, 0, 0.09])
    mid = 0.5 * (H[2] + A[2]); band = P[np.abs(P[:, 2] - mid) < 0.06]
    K = band.mean(0) if len(band) > 5 else 0.5 * (H + A)
    # o joelho precisa sair da reta quadril-tornozelo (plano de dobra p/ o IK): mínimo 4 cm
    d = A - H; t = np.clip(np.dot(K - H, d) / np.dot(d, d), 0.2, 0.8); foot_line = H + t * d; off = K - foot_line
    if np.linalg.norm(off) < 0.04:
        fwd = np.array([0, -1.0 if l[-2] == 'F' else 1.0, 0]); K = foot_line + 0.05 * fwd
    toe = S + np.array([0, -0.06, 0])
    chain[l] = (H, K, A, S, toe)
    print('[fix]', l, 'hip', H.round(3), 'knee', np.round(K, 3), 'ankle', A.round(3), 'sole', S.round(3), 'verts', len(idx))

bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.data.edit_bones; inv = arm.matrix_world.inverted()
for l in LEGS:
    H, K, A, S, toe = chain[l]
    lo = eb.new(l + '_Lower'); lo.head = inv @ Vector(K); lo.tail = inv @ Vector(A); lo.parent = eb[l]; lo.use_connect = False
    lo.align_roll(Vector((1, 0, 0)))
    ft = eb.new(l + '_Foot'); ft.head = inv @ Vector(A); ft.tail = inv @ Vector(toe); ft.parent = lo; ft.use_connect = False
    ft.align_roll(Vector((0, 0, 1)))
bpy.ops.object.mode_set(mode='OBJECT')

def seg_dist(P, a, b):
    ab = b - a; L2 = max(float(ab @ ab), 1e-12); t = np.clip(((P - a) @ ab) / L2, 0, 1)
    return np.linalg.norm(P - (a + t[:, None] * ab), axis=1)
newcols = []
for l in LEGS:
    H, K, A, S, toe = chain[l]
    idx = np.nonzero(W[:, li[l]] > 0)[0]; P = co[idx]
    D = np.stack([seg_dist(P, H, K), seg_dist(P, K, A), seg_dist(P, A, S + np.array([0, 0, 0.001]))], 1)
    # perto do joelho/tornozelo mistura; longe, um osso só
    R = 1.0 / np.maximum(D, 1e-3) ** 6; R /= R.sum(1, keepdims=True)
    # sola rígida no pé: abaixo do tornozelo 100% Foot (sola em parte na canela varria o chão quando o joelho dobra);
    # 4 cm acima do tornozelo mistura de volta para o split por distância
    f = np.clip((A[2] + 0.04 - P[:, 2]) / 0.04, 0.0, 1.0)[:, None]
    R = R * (1.0 - f) + np.array([0.0, 0.0, 1.0])[None, :] * f
    wl = W[idx, li[l]]
    for k, nm in enumerate([l, l + '_Lower', l + '_Foot']):
        col = np.zeros(n); col[idx] = wl * R[:, k]
        newcols.append((nm, col))
for nm, col in newcols:
    vg = me_o.vertex_groups.get(nm) or me_o.vertex_groups.new(name=nm)
    j = names.index(nm) if nm in names else None
    if j is not None: W[:, j] = col
for vg in list(me_o.vertex_groups): me_o.vertex_groups.remove(vg)
allnames = names + [l + s for l in LEGS for s in ('_Lower', '_Foot')]
cols = {nm: W[:, k] for k, nm in enumerate(names)}
for nm, col in newcols: cols[nm] = col
for nm in allnames:
    vg = me_o.vertex_groups.new(name=nm); c = cols[nm]
    for i in np.nonzero(c > 0.002)[0]: vg.add([int(i)], float(c[i]), 'REPLACE')
tot = sum(cols.values()); print('[fix] weight sum min/max', round(float(tot.min()), 4), round(float(tot.max()), 4))

# ações: "HydraArmature|Walk" -> "Walk" (o take sai "HydraArmature|Walk")
for a in bpy.data.actions:
    if '|' in a.name: a.name = a.name.split('|')[-1]
print('[fix] actions', [a.name for a in bpy.data.actions])

# QA: render das pernas (cor = osso dominante) em repouso e no meio do Walk
import colorsys
ca = me.color_attributes.new('dom', 'FLOAT_COLOR', 'POINT')
M = np.stack([cols[nm] for nm in allnames], 1); dom = M.argmax(1)
pal = {nm: colorsys.hsv_to_rgb((k * 0.618) % 1, 0.75, 1) for k, nm in enumerate(allnames)}
for i in range(n): c = pal[allnames[dom[i]]]; ca.data[i].color = (c[0], c[1], c[2], 1)
sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = sc.render.resolution_y = 640
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'VERTEX'
cam = bpy.data.objects.new('qa_cam', bpy.data.cameras.new('qa_cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; c = Vector(co.mean(0)); size = float((co.max(0) - co.min(0)).max()); cam.data.ortho_scale = size * 1.1; cam.data.clip_end = size * 10
walk = bpy.data.actions.get('Walk')
for tag, act, frame in (('rest', None, 1), ('walk10', walk, 10), ('walk30', walk, 30)):
    arm.animation_data_create(); arm.animation_data.action = act
    if act is not None:
        arm.animation_data.action_slot = act.slots[0] if len(act.slots) else None
    sc.frame_set(frame)
    for nm, v in (('left', (1, 0, 0.0001)), ('right', (-1, 0, 0.0001)), ('bottom', (0, 0.0001, -1))):
        dv = Vector(v).normalized(); cam.location = c + dv * size * 3; cam.rotation_euler = (-dv).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f'{qa}_{tag}_{nm}.png'; bpy.ops.render.render(write_still=True)
me.color_attributes.remove(me.color_attributes['dom'])
arm.animation_data.action = None

for pb in arm.pose.bones:
    pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); me_o.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    path_mode='COPY', embed_textures=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', global_scale=1.0,
    use_armature_deform_only=False, mesh_smooth_type='FACE', axis_forward='-Z', axis_up='Y')
print('[fix] exported', dst)
