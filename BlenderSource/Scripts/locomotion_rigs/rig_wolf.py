# Rig + skin + clips da Besta da Crosta (monster_besta_crosta) — gerado por script, sem arte reaproveitada.
import sys, os, math, numpy as np
sys.path.insert(0, '/var/tmp/locomotion_caps/rigs')
import bpy
from mathutils import Vector, Quaternion
from rig_common import *
SRC = '/var/tmp/locomotion_caps/rigs/src/monster_besta_crosta.fbx'
OUT = '/var/tmp/locomotion_caps/rigs/out/monster_besta_crosta.fbx'
QA = '/var/tmp/locomotion_caps/rigs/out/qa_wolf'
meshes = reset_and_import(SRC); body = meshes[0]
P = world_verts(body)
# Blender: Z para cima, cabeça em -Y, cauda em +Y, X lateral. Marcos medidos da malha (ver ROUND3 notas).
def leg(side, front):
    x = 0.21 * side if front else 0.24 * side
    if front:  # ombro, cotovelo, pulso, ponta da pata
        return [(0.20 * side, -0.43, 0.60), (0.215 * side, -0.41, 0.33), (0.205 * side, -0.53, 0.12), (0.21 * side, -0.63, 0.03)]
    return [(0.17 * side, 0.15, 0.60), (0.19 * side, 0.15, 0.42), (0.19 * side, 0.26, 0.22), (0.25 * side, 0.12, 0.05)]
spec = [('Root', (0, 0, 0), (0, -0.25, 0), None, (0, 0, 1)),
        ('Pelvis', (0, 0.18, 0.62), (0, 0.0, 0.66), 'Root', (0, 0, 1)),
        ('Spine1', (0, 0.0, 0.66), (0, -0.22, 0.69), 'Pelvis', (0, 0, 1)),
        ('Chest', (0, -0.22, 0.69), (0, -0.48, 0.70), 'Spine1', (0, 0, 1)),
        ('Neck', (0, -0.48, 0.70), (0, -0.66, 0.74), 'Chest', (0, 0, 1)),
        ('Head', (0, -0.66, 0.74), (0, -0.97, 0.62), 'Neck', (0, 0, 1)),
        ('Jaw', (0, -0.70, 0.60), (0, -0.96, 0.54), 'Head', (0, 0, 1)),
        ('Tail1', (0, 0.30, 0.52), (0, 0.45, 0.46), 'Pelvis', (0, 0, 1)),
        ('Tail2', (0, 0.45, 0.46), (0.01, 0.60, 0.38), 'Tail1', (0, 0, 1)),
        ('Tail3', (0.01, 0.60, 0.38), (0.05, 0.75, 0.35), 'Tail2', (0, 0, 1)),
        ('Tail4', (0.05, 0.75, 0.35), (0.10, 0.88, 0.39), 'Tail3', (0, 0, 1)),
        ('Tail5', (0.10, 0.88, 0.39), (0.13, 1.00, 0.42), 'Tail4', (0, 0, 1))]
legs = {}
for name, side, front in (('FL', 1, True), ('FR', -1, True), ('BL', 1, False), ('BR', -1, False)):
    # +X = lado esquerdo do bicho olhando para -Y? cabeça em -Y => esquerda do bicho = +X
    j = leg(side, front); par = 'Chest' if front else 'Pelvis'
    spec += [(f'Leg_{name}_Upper', j[0], j[1], par, (0, -1, 0)),
             (f'Leg_{name}_Lower', j[1], j[2], f'Leg_{name}_Upper', (0, -1, 0)),
             (f'Leg_{name}_Foot', j[2], j[3], f'Leg_{name}_Lower', (0, -1, 0))]
    legs[name] = (side, front, j)
arm = make_armature(spec)
segs = {b: (np.array(h), np.array(t)) for b, h, t, p, u in spec if b != 'Root'}
def allowed(P):
    x, y, z = P[:, 0], P[:, 1], P[:, 2]; n = len(P)
    spine = ['Pelvis', 'Spine1', 'Chest', 'Neck']
    A = {b: np.zeros(n, bool) for b in segs}
    head = (y < -0.60) & (z > 0.42)  # as garras das patas da frente chegam a y≈-0.70 (não são cabeça)
    tail = y > 0.33
    legmask = {}
    for name, (side, front, j) in legs.items():
        yr = (-0.75, -0.30) if front else (0.0, 0.36)
        m = (z < 0.50) & (y > yr[0]) & (y < yr[1]) & (np.sign(x) == side) & (np.abs(x) > 0.07) & ~head & ~tail
        legmask[name] = m
    anyleg = np.zeros(n, bool)
    for m in legmask.values(): anyleg |= m
    torso = ~head & ~tail & ~anyleg
    for b in spine: A[b] |= torso
    for name, m in legmask.items():
        for s in ('Upper', 'Lower', 'Foot'): A[f'Leg_{name}_{s}'] |= m
        A[f'Leg_{name}_Upper'] |= torso & (z < 0.62) & (np.sign(x) == legs[name][0])  # transição ombro/quadril
        A['Chest' if legs[name][1] else 'Pelvis'] |= m & (z > 0.40)
        # round 4: pata (abaixo do pulso/jarrete) só no osso do pé — peso da canela fazia a sola varrer o chão
        # quando a perna dobra com a pata travada pelo IK
        paw = m & (z < legs[name][2][2][2] - 0.015)
        for s in ('Upper', 'Lower'): A[f'Leg_{name}_{s}'] &= ~paw
        A['Chest' if legs[name][1] else 'Pelvis'] &= ~paw
    A['Neck'] |= head & (y > -0.75); A['Head'] |= head
    jaw = head & (y < -0.72) & (z < 0.565 + (y + 0.99) * 0.05)
    A['Jaw'] |= jaw; A['Head'] &= ~jaw | (z > 0.55)
    for i in range(1, 6): A[f'Tail{i}'] |= tail
    A['Pelvis'] |= tail & (y < 0.45)
    return A
skin(body, arm, segs, allowed, power=4.0, topk=3, smooth_iters=3)

FPS = 30
def legcycle(name, ph, amp_up, amp_low, lift_deg):
    side, front, j = legs[name]
    s = math.sin(2 * math.pi * ph); c = math.cos(2 * math.pi * ph)
    swing = max(0.0, s)  # metade do ciclo no ar
    up = axis_q((1, 0, 0), -amp_up * c)          # c>0: pata para frente (-Y)
    low = axis_q((1, 0, 0), (amp_low if front else -amp_low) * swing)  # dobra no balanço
    foot = axis_q((1, 0, 0), (-lift_deg if front else lift_deg) * swing)
    return {f'Leg_{name}_Upper': up, f'Leg_{name}_Lower': low, f'Leg_{name}_Foot': foot}
def tailwave(t, amp, k=0.18):
    return {f'Tail{i}': axis_q((0, 0, 1), amp * math.sin(2 * math.pi * (t - k * i))) for i in range(1, 6)}
def idle(t):
    w = 2 * math.pi * t
    r = {'Chest': axis_q((1, 0, 0), 1.5 * math.sin(w * 2)), 'Spine1': axis_q((1, 0, 0), -0.8 * math.sin(w * 2)),
         'Neck': axis_q((0, 0, 1), 6 * math.sin(w)) @ axis_q((1, 0, 0), 2 * math.sin(w * 2 + 1)),
         'Head': axis_q((0, 0, 1), 5 * math.sin(w + 0.6)) @ axis_q((1, 0, 0), -2 * math.sin(w * 2)),
         'Jaw': axis_q((1, 0, 0), -3.5 * (0.5 + 0.5 * math.sin(w * 2 - 1)))}
    r.update(tailwave(t, 9)); return r
def walk(t):
    r = {}
    for name, off in (('FL', 0.0), ('BR', 0.0), ('FR', 0.5), ('BL', 0.5)): r.update(legcycle(name, t + off, 16, 28, 18))
    w = 2 * math.pi * t
    r.update({'Pelvis': axis_q((0, 0, 1), 4 * math.sin(w)), 'Chest': axis_q((0, 0, 1), -4 * math.sin(w)),
              'Neck': axis_q((1, 0, 0), 2.5 * math.sin(2 * w)), 'Head': axis_q((1, 0, 0), -2 * math.sin(2 * w + 0.5)),
              'Jaw': axis_q((1, 0, 0), -2.0)})
    r.update(tailwave(t, 12)); return r
def run(t):
    r = {}
    for name, off in (('FL', 0.0), ('BR', 0.05), ('FR', 0.5), ('BL', 0.55)): r.update(legcycle(name, t + off, 28, 42, 26))
    w = 2 * math.pi * t
    r.update({'Pelvis': axis_q((1, 0, 0), 5 * math.sin(2 * w)) @ axis_q((0, 0, 1), 3 * math.sin(w)),
              'Spine1': axis_q((1, 0, 0), -6 * math.sin(2 * w)), 'Chest': axis_q((1, 0, 0), 5 * math.sin(2 * w + 0.4)),
              'Neck': axis_q((1, 0, 0), -4 * math.sin(2 * w + 0.8)), 'Head': axis_q((1, 0, 0), 3 * math.sin(2 * w + 1.2)),
              'Jaw': axis_q((1, 0, 0), -6.0)})
    r.update(tailwave(t, 8, 0.12)); return r
def bob(amp):
    return lambda t: {'Pelvis': (0, 0, amp * math.cos(4 * math.pi * t))}
acts = [make_action(arm, 'Idle', 60, FPS, idle), make_action(arm, 'Walk', 30, FPS, walk, bob(0.015)), make_action(arm, 'Run', 18, FPS, run, bob(0.03))]
os.makedirs(os.path.dirname(OUT), exist_ok=True)
for a in acts: render_frames(arm, a, f'{QA}_{a.name}', nframes=6, view=(1.0, -0.15, 0.25))
arm.animation_data.action = acts[0]
export_fbx(OUT, arm, [body])
# confere o que saiu: reimporta e lista takes/ossos
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=OUT)
print('REIMPORT actions', [a.name for a in bpy.data.actions], 'bones', len([b for o in bpy.data.objects if o.type == 'ARMATURE' for b in o.data.bones]),
      'meshes', [(o.name, len(o.vertex_groups)) for o in bpy.data.objects if o.type == 'MESH'])
with open('/var/tmp/locomotion_caps/rigs/monster_besta_crosta_bones.txt', 'w') as f:
    f.write('\n'.join(f'{b} parent={p} head={h} tail={t}' for b, h, t, p, u in spec))
print('DONE', OUT, os.path.getsize(OUT))
