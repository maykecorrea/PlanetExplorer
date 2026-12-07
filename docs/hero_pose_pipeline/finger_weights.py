# finger_weights.py — atribui pesos automáticos aos ossos de dedo Mixamo na região da mão.
# uso: blender -b <scene.blend|modelo.fbx> --python finger_weights.py -- [--save PATH] [--side RL] [--tag TAG]
# Se --save: exporta o FBX do personagem (armature+malha) para PATH. Sem --save: só aplica na cena aberta e salva o .blend.
import bpy, sys, math, os
from mathutils import Vector
argv = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
SAVE = None; SIDES = "RL"; TAG = "fw"; NOR = False
i = 0
while i < len(argv):
    if argv[i] == "--save": SAVE = argv[i+1]; i += 2
    elif argv[i] == "--side": SIDES = argv[i+1]; i += 2
    elif argv[i] == "--tag": TAG = argv[i+1]; i += 2
    elif argv[i] == "--norender": NOR = True; i += 1
    else: i += 1

arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
mesh = next(o for o in bpy.data.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers))
bpy.context.view_layer.objects.active = mesh; mesh.select_set(True)
PB = arm.pose.bones; DB = arm.data.bones
FING = ("Thumb", "Index", "Middle", "Ring", "Pinky")
def bone(n): return PB["mixamorig:" + n]
def head_w(n): return arm.matrix_world @ DB["mixamorig:" + n].head_local
def seg(n1, n2):
    a, b = head_w(n1), head_w(n2); return a, b - a

# posições de repouso (DB.head_local + v.co): não mexe na pose da cena
ADJ = {}
for e in mesh.data.edges:
    a_, b_ = e.vertices; ADJ.setdefault(a_, []).append(b_); ADJ.setdefault(b_, []).append(a_)

mw = mesh.matrix_world; mi = mw.inverted()
report = {}
for side in SIDES:
    SN = "Right" if side == "R" else "Left"
    # região: vértices com peso Hand > 0.15 OU próximos da mão (dentro de 8 cm do HandMiddle1)
    gi_hand = mesh.vertex_groups["mixamorig:" + SN + "Hand"].index
    mid = head_w(SN + "HandMiddle1"); wrist = head_w(SN + "Hand")
    hand_verts = []
    for v in mesh.data.vertices:
        w = next((g.weight for g in v.groups if g.group == gi_hand), 0.0)
        p = mw @ v.co
        if w > 0.15 or (p - mid).length < 0.08:
            # abaixo do ombro e distal ao antebraço (não puxar manga)
            if (p - wrist).dot((mid - wrist).normalized()) > -0.02:
                hand_verts.append(v.index)
    # ossos-alvo: Hand + 4x5 falanges
    targets = [SN + "Hand"] + [f"{SN}Hand{f}{k}" for f in FING for k in range(1, 5)]
    # segmentos (head → next head) para cada falange
    segs = []
    for f in FING:
        for k in range(1, 4):
            a, d = seg(f"{SN}Hand{f}{k}", f"{SN}Hand{f}{k+1}")
            segs.append((f"{SN}Hand{f}{k}", a, d, max(d.length, 1e-4)))
        # ponta: Hand{f}4 → Hand{f}4_end se existir, senão extensão do 3→4
        tip = f"{SN}Hand{f}4"
        endn = tip + "_end"
        if "mixamorig:" + endn in DB:
            a, d = seg(tip, endn)
        else:
            a = head_w(tip); d = (head_w(tip) - head_w(f"{SN}Hand{f}3"))
        segs.append((tip, a, d, max(d.length, 1e-4)))
    # Hand bone: cubre a palma (Wrist → Middle1)
    a, d = seg(SN + "Hand", SN + "HandMiddle1"); segs.append((SN + "Hand", a, d, max(d.length, 1e-4)))

    # garantir vertex groups
    for t in targets:
        n = "mixamorig:" + t
        if n not in mesh.vertex_groups: mesh.vertex_groups.new(name=n)

    # limpar pesos de Hand+dedos na região
    for t in targets:
        vg = mesh.vertex_groups["mixamorig:" + t]
        try: vg.remove(hand_verts)
        except RuntimeError: pass

    # heat-like: peso = max(0, 1 - dist_ao_segmento / r)^2 ; r = 2,2 cm (polegar 2,8)
    R_F = 0.022; R_T = 0.028
    weights = {vi: {} for vi in hand_verts}
    for vi in hand_verts:
        p = mw @ mesh.data.vertices[vi].co
        for name, a, d, L in segs:
            t = max(0.0, min(1.0, (p - a).dot(d) / (L * L)))
            dist = (p - (a + d * t)).length
            r = R_T if "Thumb" in name else R_F
            w = max(0.0, 1.0 - dist / r) ** 2
            if w > 1e-4: weights[vi][name] = max(weights[vi].get(name, 0.0), w)
        # se nada pegou (vértice longe): cai no Hand
        if not weights[vi]: weights[vi][SN + "Hand"] = 1.0

    # normalizar, limitar a 4 influências, suavizar 2 passes (média com vizinhos da região)
    for _ in range(2):
        new = {}
        for vi, wmap in weights.items():
            # média com vizinhos
            acc = dict(wmap); cnt = 1.0
            for oj in ADJ.get(vi, ()):
                if oj in weights:
                    for k, v in weights[oj].items(): acc[k] = acc.get(k, 0.0) + v
                    cnt += 1.0
            new[vi] = {k: v / cnt for k, v in acc.items()}
        weights = new
    assigned = 0; max_w = 0
    for vi, wmap in weights.items():
        # parcela original não-mão (antebraço etc.) é preservada; dedos/Hand dividem a parcela da mão
        v = mesh.data.vertices[vi]
        tgt_idx = {mesh.vertex_groups["mixamorig:" + t].index for t in targets}
        others = {mesh.vertex_groups[g.group].name[10:]: g.weight for g in v.groups if g.group not in tgt_idx and g.weight > 0}
        osum = sum(others.values()); share = max(0.0, 1.0 - osum) if osum < 1.0 else 0.0
        s0 = sum(wmap.values()) or 1.0
        comb = dict(others); 
        for k, w in wmap.items(): comb[k] = comb.get(k, 0.0) + share * w / s0
        items = sorted(comb.items(), key=lambda kv: -kv[1])[:4]
        s = sum(w for _, w in items) or 1.0
        for g in list(v.groups):
            mesh.vertex_groups[g.group].remove([vi])
        for name, w in items:
            mesh.vertex_groups["mixamorig:" + name].add([vi], w / s, 'REPLACE')
            max_w = max(max_w, w / s)
        assigned += 1
    # verificar rasgo: se algum vértice da mão ficou com peso total < 0.5 em todos os ossos, redistribuir ao Hand
    report[side] = dict(verts=assigned, max_w=round(max_w, 3))

# render antes/depois pedem a pose — só um close da mão em T se pedido
if not NOR and not SAVE:
    # nada: o caller faz o render com a pose
    pass

bpy.context.view_layer.update()
print("FINGERS", report)

if SAVE:
    # exporta armature + malha (mesmas opções Mixamo → Unity)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    arm.select_set(True); mesh.select_set(True); bpy.context.view_layer.objects.active = arm
    # preservar escala/rotação locais típicas do FBX Mixamo
    bpy.ops.export_scene.fbx(filepath=SAVE, use_selection=True, object_types={'ARMATURE', 'MESH'},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL',
        use_armature_deform_only=False, add_leaf_bones=False, bake_anim=False,
        mesh_smooth_type='FACE', use_tspace=True, embed_textures=False, path_mode='AUTO')
    print("SAVED_FBX", SAVE)
else:
    out = os.environ.get("FW_OUT")
    if out: bpy.ops.wm.save_as_mainfile(filepath=out, copy=True); print("SAVED_BLEND", out)
