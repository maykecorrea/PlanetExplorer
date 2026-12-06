# Rig + skin + clips da wyvern de cristal (monster_crystal_wyvern) — só asas e pescoço animados (Idle = pairar, Fly = voo).
import sys, os, math, numpy as np
sys.path.insert(0, '/var/tmp/locomotion_caps/rigs')
import bpy
from mathutils import Vector, Quaternion
from rig_common import *
SRC = '/var/tmp/locomotion_caps/rigs/src/monster_crystal_wyvern.fbx'
OUT = '/var/tmp/locomotion_caps/rigs/out/monster_crystal_wyvern.fbx'
meshes = reset_and_import(SRC); body = meshes[0]
# cabeça em -Y, +X = lado esquerdo; asas em V (pontas em z≈2). Marcos da borda de ataque medidos por faixa de altura.
def wing(s):
    return [(0.12 * s, -0.25, 0.42), (0.45 * s, -0.20, 0.66), (0.80 * s, -0.25, 1.12), (0.95 * s, 0.00, 1.55), (1.06 * s, 0.22, 1.99)]
spec = [('Root', (0, 0, 0), (0, -0.3, 0), None, (0, 0, 1)),
        ('Pelvis', (0, 0.25, 0.20), (0, -0.05, 0.30), 'Root', (0, 0, 1)),
        ('Chest', (0, -0.05, 0.30), (0, -0.30, 0.33), 'Pelvis', (0, 0, 1)),
        ('Neck1', (0, -0.30, 0.33), (0, -0.44, 0.33), 'Chest', (0, 0, 1)),
        ('Neck2', (0, -0.44, 0.33), (0, -0.57, 0.32), 'Neck1', (0, 0, 1)),
        ('Head', (0, -0.57, 0.32), (0, -0.80, 0.26), 'Neck2', (0, 0, 1))]
for n, s in (('L', 1), ('R', -1)):
    j = wing(s)
    spec += [(f'Wing_{n}_Shoulder', j[0], j[1], 'Chest', (0, -1, 0)), (f'Wing_{n}_Elbow', j[1], j[2], f'Wing_{n}_Shoulder', (0, -1, 0)),
             (f'Wing_{n}_Hand', j[2], j[3], f'Wing_{n}_Elbow', (0, -1, 0)), (f'Wing_{n}_Finger', j[3], j[4], f'Wing_{n}_Hand', (0, -1, 0)),
             (f'Wing_{n}_Thumb', (0.84 * s, -0.30, 1.20), (0.89 * s, -0.28, 1.70), f'Wing_{n}_Elbow', (0, -1, 0))]
arm = make_armature(spec)
segs = {b: (np.array(h), np.array(t)) for b, h, t, p, u in spec if b != 'Root'}
def allowed(P):
    x, y, z = P[:, 0], P[:, 1], P[:, 2]; n = len(P)
    A = {b: np.zeros(n, bool) for b in segs}
    wingL = (x > 0.13) & (z > 0.40); wingR = (x < -0.13) & (z > 0.40)
    root = (np.abs(x) > 0.08) & (np.abs(x) <= 0.13) & (z > 0.36) & (y > -0.35) & (y < 0.05)
    head = y < -0.55; neck = (y >= -0.55) & (y < -0.30) & ~wingL & ~wingR
    torso = ~wingL & ~wingR & ~head & ~neck
    A['Pelvis'] |= torso & (y > -0.05); A['Chest'] |= torso & (y < 0.15) | neck & (y > -0.40) | root
    A['Neck1'] |= neck; A['Neck2'] |= neck & (y < -0.38) | head & (y > -0.62); A['Head'] |= head
    for n, m in (('L', wingL), ('R', wingR)):
        for b in ('Shoulder', 'Elbow', 'Hand', 'Finger', 'Thumb'): A[f'Wing_{n}_{b}'] |= m
        A[f'Wing_{n}_Shoulder'] |= root & (np.sign(x) == (1 if n == 'L' else -1))
    return A
skin(body, arm, segs, allowed, power=4.0, topk=3, smooth_iters=2)
FPS = 30
Yax = (0, 1, 0)
def wings(t, down, fold, sweep, lag=0.12):
    # down: ângulo do batimento (0 = posição de repouso em V, + = asa desce); fold: dobra cotovelo/mão na subida
    r = {}
    for n, s in (('L', 1), ('R', -1)):
        ph = 2 * math.pi * t
        a = down[0] + down[1] * (0.5 - 0.5 * math.cos(ph))          # desce na 1ª metade
        up = max(0.0, math.sin(ph))                                   # subida (segunda metade dobra)
        up = max(0.0, -math.sin(ph))
        e = down[1] * 0.35 * (0.5 - 0.5 * math.cos(ph - 2 * math.pi * lag)) - fold * up
        h = down[1] * 0.25 * (0.5 - 0.5 * math.cos(ph - 4 * math.pi * lag)) - fold * 0.8 * up
        f = down[1] * 0.15 * (0.5 - 0.5 * math.cos(ph - 6 * math.pi * lag))
        sw = sweep * math.sin(ph)
        r[f'Wing_{n}_Shoulder'] = axis_q(Yax, s * a) @ axis_q((0, 0, 1), s * sw)
        r[f'Wing_{n}_Elbow'] = axis_q(Yax, s * e)
        r[f'Wing_{n}_Hand'] = axis_q(Yax, s * h) @ axis_q((0, 0, 1), -s * fold * 0.4 * up)
        r[f'Wing_{n}_Finger'] = axis_q(Yax, s * f)
        r[f'Wing_{n}_Thumb'] = axis_q(Yax, -s * 0.3 * h)
    return r
def neck(t, pitch0, amp, yaw):
    ph = 2 * math.pi * t
    return {'Neck1': axis_q((1, 0, 0), pitch0 + amp * math.sin(ph + 0.6)) @ axis_q((0, 0, 1), yaw * math.sin(ph * 0.5)),
            'Neck2': axis_q((1, 0, 0), 0.6 * pitch0 + amp * math.sin(ph + 1.2)) @ axis_q((0, 0, 1), yaw * math.sin(ph * 0.5 + 0.7)),
            'Head': axis_q((1, 0, 0), -amp * 0.8 * math.sin(ph + 1.8)) @ axis_q((0, 0, 1), yaw * 0.8 * math.sin(ph * 0.5 + 1.4))}
def idle(t):
    r = wings(t, (2.0, 46.0), 14.0, 6.0); r.update(neck(t, 0.0, 4.0, 10.0)); return r
def fly(t):
    r = wings(t, (4.0, 62.0), 24.0, 10.0, 0.1); r.update(neck(t, -6.0, 3.0, 0.0)); return r
def bob(amp):
    # o corpo sobe na batida para baixo (sustentação), em fase com a asa
    return lambda t: {'Pelvis': (0, 0, amp * (0.5 - 0.5 * math.cos(2 * math.pi * (t - 0.15))))}
# Idle precisa de nº par de "metades": 48 quadros = 1,6 s; Fly 24 quadros = 0,8 s
acts = [make_action(arm, 'Idle', 48, FPS, idle, bob(0.04)), make_action(arm, 'Fly', 24, FPS, fly, bob(0.05))]
arm.animation_data.action = acts[0]
export_fbx(OUT, arm, [body])
with open('/var/tmp/locomotion_caps/rigs/monster_crystal_wyvern_bones.txt', 'w') as f:
    f.write('\n'.join(f'{b} parent={p} head={h} tail={t}' for b, h, t, p, u in spec))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=OUT)
print('REIMPORT actions', [a.name for a in bpy.data.actions], 'meshes', [(o.name, len(o.vertex_groups)) for o in bpy.data.objects if o.type == 'MESH'])
print('DONE', OUT, os.path.getsize(OUT))
