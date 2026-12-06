# Rig + skin + clips da planta carnívora (monster_carnivore_plant) — por script, sem arte reaproveitada.
# Cipós presos na raiz (não herdam a inclinação do caule: 17 m de cipó entrariam no chão).
# Bulbo = 2 metades (Sphere -X, Sphere.001 +X) que abrem como mandíbulas em dobradiça na base; 3 folhas; 3 cipós no chão.
import sys, os, math, numpy as np
sys.path.insert(0, '/var/tmp/locomotion_caps/rigs')
import bpy
from mathutils import Vector, Quaternion
from rig_common import *
SRC = '/var/tmp/locomotion_caps/rigs/src/monster_carnivore_plant.fbx'
OUT = '/var/tmp/locomotion_caps/rigs/out/monster_carnivore_plant.fbx'
meshes = reset_and_import(SRC); M = {o.name: o for o in meshes}
V = {k: world_verts(o) for k, o in M.items()}
spec = [('Root', (0, 0, 0), (0, -0.4, 0), None, (0, 0, 1)),
        ('Stem_Base', (0, 0, 0), (0, 0, 0.12), 'Root', (0, -1, 0)),
        ('Bulb', (0, 0, 0.12), (0, 0, 1.45), 'Stem_Base', (0, -1, 0)),
        ('Jaw_A', (-0.05, 0, 0.12), tuple(V['Sphere'].mean(0) * [1, 0, 1] + [0, 0, 0.6]), 'Bulb', (0, -1, 0)),
        ('Jaw_B', (0.05, 0, 0.12), tuple(V['Sphere.001'].mean(0) * [1, 0, 1] + [0, 0, 0.6]), 'Bulb', (0, -1, 0))]
leaves = []
for i, k in enumerate(('Icosphere.001', 'Icosphere.002', 'Icosphere.003'), 1):
    P = V[k]; r = np.linalg.norm(P[:, :2], axis=1)
    base = P[r < np.percentile(r, 4)].mean(0); tip = P[np.argmax(np.linalg.norm(P - base, axis=1))]
    mid = base + (tip - base) * 0.5
    spec += [(f'Leaf_{i}_1', tuple(base), tuple(mid), 'Stem_Base', (0, 0, 1)), (f'Leaf_{i}_2', tuple(mid), tuple(tip), f'Leaf_{i}_1', (0, 0, 1))]
    leaves.append((k, i, base, tip))
vines = []
NV = 6
for i, k in enumerate(('Cylinder', 'Cylinder.001', 'Cylinder.003'), 1):
    P = V[k]; c = P.mean(0); d = c[:2] / np.linalg.norm(c[:2]); proj = P[:, :2] @ d
    a = np.r_[d * proj.min(), 0.0]; b = np.r_[d * proj.max(), 0.0]
    # ossos curtos perto da planta, longos na ponta (a ondulação nasce na base)
    ts = np.array([0, 0.06, 0.15, 0.28, 0.45, 0.70, 1.0])
    pts = [a + (b - a) * t for t in ts]
    for j in range(NV):
        spec.append((f'Vine_{i}_{j + 1}', tuple(pts[j]), tuple(pts[j + 1]), 'Root' if j == 0 else f'Vine_{i}_{j}', (0, 0, 1)))
    vines.append((k, i))
arm = make_armature(spec)
segs = {b: (np.array(h), np.array(t)) for b, h, t, p, u in spec}
rigid(M['Sphere'], arm, 'Jaw_A'); rigid(M['Sphere.001'], arm, 'Jaw_B')
def only(prefix):
    return lambda P: {b: np.full(len(P), b.startswith(prefix)) for b in segs}
for k, i, base, tip in leaves: skin(M[k], arm, segs, only(f'Leaf_{i}_'), power=3.0, topk=2, smooth_iters=2)
for k, i in vines: skin(M[k], arm, segs, only(f'Vine_{i}_'), power=3.0, topk=2, smooth_iters=3)

FPS = 30
Y = (0, 1, 0); X = (1, 0, 0); Z = (0, 0, 1)
def jaws(open_deg):
    return {'Jaw_A': axis_q(Y, -open_deg), 'Jaw_B': axis_q(Y, open_deg)}
def leaf_rot(i, deg):
    k, _, base, tip = leaves[i - 1]; d = Vector(tip - base); d.z = 0; d.normalize()
    ax = Vector((-d.y, d.x, 0))  # eixo horizontal perpendicular à folha: deg>0 abaixa a ponta
    return ax, deg
def leaves_pose(t, amp, droop=0.0, ph=0.0):
    r = {}
    for i in (1, 2, 3):
        ax, _ = leaf_rot(i, 0)
        a = droop + amp * math.sin(2 * math.pi * (t + ph + i * 0.21))
        r[f'Leaf_{i}_1'] = Quaternion(ax, math.radians(a * 0.6)); r[f'Leaf_{i}_2'] = Quaternion(ax, math.radians(a * 0.4))
    return r
def vines_pose(t, amp):
    return {f'Vine_{i}_{j}': axis_q(Z, amp * math.sin(2 * math.pi * (t - 0.12 * j + 0.33 * i)) / j ** 0.5) for i in (1, 2, 3) for j in range(1, NV + 1)}
FWD = Vector((0, -1, 0))  # frente (Unity +Z)
def pitch(deg): return axis_q(X, deg)  # deg>0 inclina o topo para -Y? (rot +X leva +Z para +Y) -> usar negativo p/ frente
def idle(t):
    w = 2 * math.pi * t
    r = {'Bulb': pitch(2.5 * math.sin(w)) @ axis_q(Y, 2 * math.sin(w + 1.3))}
    r.update(jaws(4 + 3 * math.sin(2 * w))); r.update(leaves_pose(t, 4)); r.update(vines_pose(t, 1.2)); return r
def walk(t):
    # ciclo de salto (o deslocamento vertical vem do ProceduralRiglessGait): antecipa, estica no ar, amortece ao pousar
    s = math.sin(2 * math.pi * t)
    r = {'Bulb': pitch(-6 * s) @ axis_q(Y, 2 * math.sin(4 * math.pi * t)), 'Stem_Base': pitch(-3 * s)}
    r.update(jaws(6 + 4 * max(0, s))); r.update(leaves_pose(t, 9, droop=-4 * s)); r.update(vines_pose(t, 2.0)); return r
def attack(t):
    # 0-0.35 recua e abre; 0.35-0.5 bote para frente e fecha (estalo); 0.5-1 volta
    def sm(a, b, x): x = min(1, max(0, (x - a) / (b - a))); return x * x * (3 - 2 * x)
    lean = 10 * sm(0, 0.35, t) - 38 * sm(0.35, 0.5, t) + 28 * sm(0.55, 1.0, t)
    op = 32 * sm(0.05, 0.35, t) - 34 * sm(0.38, 0.47, t) + 6 * sm(0.6, 1.0, t)
    r = {'Bulb': pitch(lean), 'Stem_Base': pitch(lean * 0.25)}
    r.update(jaws(max(0, 4 + op))); r.update(leaves_pose(t, 3, droop=-0.3 * lean)); r.update(vines_pose(t, 1.5)); return r
def skill(t):
    s = math.sin(math.pi * t); shake = math.sin(2 * math.pi * 9 * t) * s
    r = {'Bulb': pitch(6 * s) @ axis_q(Z, 8 * shake), 'Stem_Base': axis_q(Z, 3 * shake)}
    r.update(jaws(4 + 40 * s)); r.update(leaves_pose(t, 6, droop=-14 * s)); r.update(vines_pose(t * 3, 3 * s)); return r
def hit(t):
    s = math.sin(math.pi * t) * math.exp(-1.5 * t)
    r = {'Bulb': pitch(16 * s), 'Stem_Base': pitch(5 * s)}
    r.update(jaws(4 + 14 * s)); r.update(leaves_pose(t, 2, droop=10 * s)); return r
def death(t):
    def sm(a, b, x): x = min(1, max(0, (x - a) / (b - a))); return x * x * (3 - 2 * x)
    k = sm(0.0, 0.7, t); bounce = math.sin(math.pi * sm(0.7, 1.0, t)) * 4
    r = {'Bulb': axis_q(Y, 62 * k - bounce) @ pitch(10 * k), 'Stem_Base': axis_q(Y, 12 * k)}
    r.update(jaws(4 + 22 * k)); r.update(leaves_pose(0, 0, droop=38 * k)); return r
acts = [make_action(arm, 'Idle', 60, FPS, idle), make_action(arm, 'Walk', 24, FPS, walk),
        make_action(arm, 'Attack', 30, FPS, attack), make_action(arm, 'Skill', 36, FPS, skill),
        make_action(arm, 'Hit', 15, FPS, hit, loop=False), make_action(arm, 'Death', 45, FPS, death, loop=False)]
os.makedirs(os.path.dirname(OUT), exist_ok=True)
arm.animation_data.action = acts[0]
export_fbx(OUT, arm, list(M.values()))
with open('/var/tmp/locomotion_caps/rigs/monster_carnivore_plant_bones.txt', 'w') as f:
    f.write('\n'.join(f'{b} parent={p} head={tuple(round(float(x),3) for x in h)} tail={tuple(round(float(x),3) for x in t)}' for b, h, t, p, u in spec))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=OUT)
print('REIMPORT actions', [a.name for a in bpy.data.actions], 'meshes', [(o.name, len(o.vertex_groups)) for o in bpy.data.objects if o.type == 'MESH'])
print('DONE', OUT, os.path.getsize(OUT))
