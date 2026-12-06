# DS-15 round 7 — Colosso Subterrâneo: rig por script a partir da malha existente (sem arte nova).
# Uso: blender -b --factory-startup --python rig_colosso_subterraneo.py -- <in.fbx> <out.fbx> <qa_prefix>
# Malha estática (19 434 vértices, 2,0 m, frente = -Y, esquerda = +X). Cadeias:
#   Hips → Spine → Chest → Neck → Head (coluna); UpperLeg → LowerLeg → Foot (.L/.R) com juntas tiradas da geometria
#   (centróides das fatias da perna: quadril z≈0,70, joelho z≈0,39, tornozelo z≈0,13, sola = 4% mais baixos).
# Braços (|x| ≥ 0,47 acima de 0,35 m) ficam no Chest (sem cadeia de braço: fora do escopo "perna e coluna").
# Skin: 1/d⁴ aos segmentos entre os ossos permitidos por região, top-3, 2 passadas de suavização pela malha.
import bpy, sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector, Quaternion
import rig_common as rc
argv = sys.argv[sys.argv.index('--') + 1:]
src, dst, qa = argv[0], argv[1], argv[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
sc = bpy.context.scene; sc.render.fps = 24
me_o = [o for o in bpy.data.objects if o.type == 'MESH'][0]
P = rc.world_verts(me_o); ax = np.abs(P[:, 0])
yc = float(np.median(P[(P[:, 2] > 0.8) & (P[:, 2] < 1.2), 1]))
def leg_pts(sign):
    m = (P[:, 0] * sign > 0.03) & (P[:, 2] < 0.75) & ((P[:, 2] < 0.35) | (ax < 0.47))
    L = P[m]
    def band(z0, z1):
        b = L[(L[:, 2] >= z0) & (L[:, 2] < z1)]; return b.mean(0)
    zmin = L[:, 2].min(); sole = L[L[:, 2] <= zmin + 0.04]
    S = np.array([sole[:, 0].mean(), sole[:, 1].mean(), zmin])
    A = band(0.10, 0.16); A[2] = 0.13
    K = band(0.36, 0.42); K[2] = 0.39; K[1] -= 0.04   # joelho levemente à frente: plano de dobra do IK
    Hh = band(0.58, 0.66); H = np.array([Hh[0], yc, 0.70])
    T = np.array([S[0], sole[:, 1].min() * 0.6 + S[1] * 0.4, zmin + 0.03])
    return H, K, A, S, T
HL, KL, AL, SL, TL = leg_pts(1); HR, KR, AR, SR, TR = leg_pts(-1)
for nm, v in (('L', (HL, KL, AL, SL, TL)), ('R', (HR, KR, AR, SR, TR))): print('[colosso] leg', nm, [np.round(x, 3).tolist() for x in v])
c = lambda x, z: (x, yc, z)
spec = [
    ('Hips', c(0, 0.70), c(0, 0.92), None, (0, -1, 0)),
    ('Spine', c(0, 0.92), c(0, 1.22), 'Hips', (0, -1, 0)),
    ('Chest', c(0, 1.22), c(0, 1.58), 'Spine', (0, -1, 0)),
    ('Neck', c(0, 1.58), c(0, 1.72), 'Chest', (0, -1, 0)),
    ('Head', c(0, 1.72), c(0, 2.0), 'Neck', (0, -1, 0)),
]
for s, (H, K, A, S, T) in (('L', (HL, KL, AL, SL, TL)), ('R', (HR, KR, AR, SR, TR))):
    spec += [('UpperLeg.' + s, tuple(H), tuple(K), 'Hips', (0, -1, 0)), ('LowerLeg.' + s, tuple(K), tuple(A), 'UpperLeg.' + s, (0, -1, 0)),
             ('Foot.' + s, tuple(A), tuple(T), 'LowerLeg.' + s, (0, 0, 1))]
arm = rc.make_armature(spec, 'ColossoSubterraneo_Armature')
segs = {b: (np.array(h), np.array(t)) for b, h, t, _, _ in spec}
segs['Foot.L'] = (AL, SL + (TL - SL) * 0.5); segs['Foot.R'] = (AR, SR + (TR - SR) * 0.5)
def allowed(Q):
    a = np.abs(Q[:, 0]); z = Q[:, 2]
    armv = (a >= 0.47) & (z >= 0.35)
    legL = (Q[:, 0] > 0.03) & (z < 0.78) & ~armv; legR = (Q[:, 0] < -0.03) & (z < 0.78) & ~armv
    mid = (a <= 0.03) & (z < 0.78)
    m = {'Hips': ((z > 0.5) & (z < 1.05) & ~armv) | mid, 'Spine': (z > 0.78) & ~armv, 'Chest': (z > 1.0) | armv, 'Neck': z > 1.45, 'Head': z > 1.55}
    for s, lg in (('L', legL | mid), ('R', legR | mid)):
        m['UpperLeg.' + s] = lg & (z > 0.25); m['LowerLeg.' + s] = lg & (z < 0.55); m['Foot.' + s] = lg & (z < 0.22)
    return m
W = rc.skin(me_o, arm, segs, allowed, power=4.0, topk=3, smooth_iters=2)
names_idx = {b: k for k, b in enumerate(segs.keys())}
# sola rígida no pé: abaixo do tornozelo a canela passa para o Foot (rampa de 4 cm acima)
moved = 0
for s_, A_ in (('L', AL), ('R', AR)):
    gl, gf = me_o.vertex_groups['LowerLeg.' + s_], me_o.vertex_groups['Foot.' + s_]
    for v in me_o.data.vertices:
        f = min(1.0, max(0.0, (A_[2] + 0.04 - P[v.index, 2]) / 0.04))
        if f <= 0: continue
        wl = next((g.weight for g in v.groups if g.group == gl.index), 0.0)
        if wl <= 0: continue
        wf = next((g.weight for g in v.groups if g.group == gf.index), 0.0)
        gl.add([v.index], wl * (1 - f), 'REPLACE'); gf.add([v.index], wf + wl * f, 'REPLACE'); moved += 1
        W[v.index, names_idx['LowerLeg.' + s_]] = wl * (1 - f); W[v.index, names_idx['Foot.' + s_]] = wf + wl * f
print('[colosso] sola -> Foot:', moved)
print('[colosso] bones', len(segs), 'verts', len(P), 'min weight sum', float(W.sum(1).min()))

# QA: pose de teste (joelho esquerdo dobrado, perna direita para trás, tronco girado) + repouso
import colorsys
me = me_o.data; ca = me.color_attributes.new('dom', 'FLOAT_COLOR', 'POINT'); names = list(segs.keys()); dom = W.argmax(1)
pal = [colorsys.hsv_to_rgb((k * 0.618) % 1, 0.7, 1) for k in range(len(names))]
for i in range(len(P)): col = pal[dom[i]]; ca.data[i].color = (col[0], col[1], col[2], 1)
def pose(test):
    for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0)
    if test:
        arm.pose.bones['UpperLeg.L'].rotation_quaternion = rc.arm_rot_to_local(arm, 'UpperLeg.L', rc.axis_q((1, 0, 0), 35))
        arm.pose.bones['LowerLeg.L'].rotation_quaternion = rc.arm_rot_to_local(arm, 'LowerLeg.L', rc.axis_q((1, 0, 0), -60))
        arm.pose.bones['UpperLeg.R'].rotation_quaternion = rc.arm_rot_to_local(arm, 'UpperLeg.R', rc.axis_q((1, 0, 0), -20))
        arm.pose.bones['Spine'].rotation_quaternion = rc.arm_rot_to_local(arm, 'Spine', rc.axis_q((0, 0, 1), 20))
    bpy.context.view_layer.update()
sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = sc.render.resolution_y = 560
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'VERTEX'
cam = bpy.data.objects.new('qa_cam', bpy.data.cameras.new('qa_cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; ctr = Vector(P.mean(0)); size = float((P.max(0) - P.min(0)).max()); cam.data.ortho_scale = size * 1.15; cam.data.clip_end = size * 10
for tag, test in (('rest', False), ('pose', True)):
    pose(test)
    for nm, v in (('front', (0, -1, 0.0001)), ('side', (1, 0, 0.0001))):
        dv = Vector(v).normalized(); cam.location = ctr + dv * size * 3; cam.rotation_euler = (-dv).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f'{qa}_{tag}_{nm}.png'; bpy.ops.render.render(write_still=True)
pose(False); me.color_attributes.remove(me.color_attributes['dom'])
bpy.data.objects.remove(cam)
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); me_o.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False,
    path_mode='COPY', embed_textures=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', global_scale=1.0,
    use_armature_deform_only=False, mesh_smooth_type='FACE', axis_forward='-Z', axis_up='Y')
print('[colosso] exported', dst)
