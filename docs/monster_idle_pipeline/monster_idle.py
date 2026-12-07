# monster_idle.py -- <model.fbx> <id> <out.fbx> : idle Legacy autorado por espécie (species.json), em cima da pose de base
# do Idle existente: respiração no tronco, peso (balanço do quadril/raiz), olhar da cabeça; pés presos por IK na pose de base.
# Exporta só armature/empties (mesmas hierarquia e codificação de escala do FBX original), ação "Idle_Authored".
import bpy, sys, json, math, os
from mathutils import Vector, Matrix, Quaternion
a = sys.argv[sys.argv.index("--")+1:]; SRC, ID, OUT = a[0], a[1], a[2]
SP = json.load(open("/var/tmp/monster_idles/species.json")); C = dict(SP["_base"]); C.update(SP.get(ID, {}))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=SRC, automatic_bone_orientation=False)
sc = bpy.context.scene; fps = 30; sc.render.fps = fps
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); A = arm.matrix_world; PB = arm.pose.bones
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
rep = {"id": ID}
# pose de base = 1º quadro do Idle existente
idle = next((x for x in bpy.data.actions if x.name.split("|")[-1].lower() == "idle" and x.name.startswith(arm.name)), None) \
    or next((x for x in bpy.data.actions if x.name.split("|")[-1].lower() == "idle"), None)
if arm.animation_data is None: arm.animation_data_create()
if idle is not None:
    arm.animation_data.action = idle
    try: arm.animation_data.action_slot = idle.slots[0]
    except Exception: pass
    sc.frame_set(int(idle.frame_range[0]))
base = {pb.name: pb.matrix_basis.copy() for pb in PB}
arm.animation_data.action = None
for pb in PB: pb.matrix_basis = base[pb.name]
bpy.context.view_layer.update()
rep["base_from"] = idle.name if idle else "rest"
def wpos(pb, tail=False): return A @ (pb.tail if tail else pb.head)
# medidas na pose de base (malha avaliada)
dg = bpy.context.evaluated_depsgraph_get()
zs = []
for m in meshes:
    me = m.evaluated_get(dg).to_mesh(); zs += [(m.matrix_world @ v.co).z for v in me.vertices]; m.evaluated_get(dg).to_mesh_clear()
g0, H = min(zs), max(zs) - min(zs); rep["ground"] = round(g0, 4); rep["H"] = round(H, 3)
def desc(b): return [b] + [x for c in b.children for x in desc(c)]
roots = [pb for pb in PB if pb.parent is None]
main = max(roots, key=lambda b: len(desc(b)))
# espinha: da raiz principal seguindo o filho cujo ramo sobe mais
spine = [main]
while spine[-1].children:
    kids = [c for c in spine[-1].children if len(c.children) > 0 or wpos(c).z > wpos(spine[-1]).z]
    if not kids: break
    nxt = max(kids, key=lambda c: max(wpos(x, True).z for x in desc(c)))
    if wpos(nxt, True).z < wpos(spine[-1]).z - 0.05 * H: break
    spine.append(nxt)
if C.get("spine"): spine = [PB[n] for n in C["spine"]]
head = PB[C["head"]] if C.get("head") else spine[-1]
# contatos: pontas de cadeia perto do chão (pose de base)
low = [pb for pb in PB if wpos(pb, True).z < g0 + C["contact_frac"] * H and pb.parent is not None and pb not in spine]
contacts = [pb for pb in low if not any(c in low for c in pb.children)]
# âncoras soltas (ossos-alvo de IK sem pai perto do chão, ex.: Foot.L dos robôs): a perna que termina nelas recebe IK até a âncora
anchors = [pb for pb in PB if pb.parent is None and pb.name != main.name and wpos(pb).z < g0 + C["contact_frac"] * H]
anch_ik = []
for an in anchors:
    cand = [pb for pb in PB if pb not in spine and pb.parent is not None and pb.name != an.name and not pb.children]
    cand += [pb for pb in PB if pb not in spine and pb.parent is not None and pb.children and all(c in anchors for c in pb.children)]
    if not cand: continue
    leg = min(cand, key=lambda b: (wpos(b, True) - wpos(an)).length)
    if (wpos(leg, True) - wpos(an)).length < 0.25 * H and leg not in contacts: anch_ik.append((leg, an))
if C.get("hover"): contacts = []; anch_ik = []
rep["main"], rep["spine"], rep["contacts"] = main.name, [b.name for b in spine], [b.name for b in contacts]
rep["anchor_ik"] = [(l.name, an.name) for l, an in anch_ik]
for leg, an in anch_ik:
    e = bpy.data.objects.new("IKT_" + leg.name, None); sc.collection.objects.link(e); e.location = wpos(leg, True)
    k = leg.constraints.new('IK'); k.target = e; k.chain_count = C["ik_chain"]; k.use_tail = True
def auto_chain(pb):
    # cadeia da perna: o próprio osso + ancestrais fora da espinha, subindo até o quadril (cabeça acima de leg_frac·H), no máx. 6.
    # Nunca entra na espinha/raiz: IK que gira o tronco anula a respiração e arrasta o corpo.
    n, b = 1, pb
    while b.parent is not None and b.parent not in spine and b.parent.parent is not None and wpos(b).z < g0 + C.get("leg_frac", 0.35) * H and n < 6:
        b = b.parent; n += 1
    return min(n, C["ik_chain"]) if b.parent in spine or b.parent is None else max(C["ik_chain"], n)
rep["ik_chains"] = {}
for pb in contacts:
    e = bpy.data.objects.new("IKT_" + pb.name, None); sc.collection.objects.link(e)
    if C.get("foot_lock") and pb.parent is not None and pb.parent not in spine:
        # pé travado: IK na canela até o tornozelo (cabeça do pé) + rotação do pé fixa no mundo -> calcanhar e ponta não levantam
        e.location = wpos(pb); leg = pb.parent
        nb, b = 0, leg
        while b is not None and b not in spine and b.parent is not None and nb < 5: nb += 1; b = b.parent
        k = leg.constraints.new('IK'); k.target = e; k.chain_count = max(1, nb); k.use_tail = True
        rot = bpy.data.objects.new("IKT_rot_" + pb.name, None); sc.collection.objects.link(rot); rot.matrix_world = A @ pb.matrix
        cr = pb.constraints.new('COPY_ROTATION'); cr.target = rot; rep["ik_chains"][pb.name] = "lock+" + str(k.chain_count)
    else:
        e.location = wpos(pb, True)
        k = pb.constraints.new('IK'); k.target = e; k.chain_count = auto_chain(pb); k.use_tail = True; rep["ik_chains"][pb.name] = k.chain_count
# camadas: respiração (tronco), peso (raiz), olhar (cabeça) — loop exato em N quadros
T = C["period"]; N = int(round(T * fps * C["cycles"])); rep["frames"] = N
Ai = A.inverted(); up_w = Vector((0, 0, 1)); side_w = Vector((1, 0, 0)); fwd_w = Vector((0, -1, 0))
def w2arm(v): return (Ai.to_3x3() @ v)
act = bpy.data.actions.new("IdleLayers"); arm.animation_data.action = act
torso = spine[1:-1] if len(spine) > 2 else spine[:1]
if "torso" in C: torso = [PB[n] for n in C["torso"]]
# todas as raízes que não são âncoras de IK andam juntas (rigs com pernas/corpo em raízes separadas)
movers = [r for r in roots if r.name not in {x.name for x in anchors}] if C.get("move_all_roots", True) else [main]
rep["movers"] = [r.name for r in movers]
for f in range(N + 1):
    t = f / fps; ph = 2 * math.pi * t / T; ph2 = 2 * math.pi * t / (T * C["cycles"])
    br = 0.5 - 0.5 * math.cos(ph)                     # 0..1 inspira
    for pb in PB: pb.matrix_basis = base[pb.name]
    bpy.context.view_layer.update()
    # raiz: desce na expiração (peso) e balança de lado (troca de apoio), em espaço de mundo
    off = up_w * (-C["bob"] * H * (1 - br)) + side_w * (C["sway"] * H * math.sin(ph2)) + fwd_w * (C["surge"] * H * math.sin(ph))
    if C.get("hover"): off = up_w * (C["hover"] * H * math.sin(ph))
    for r in movers:
        M = r.matrix.copy(); M.translation = M.translation + w2arm(off); r.matrix = M
    bpy.context.view_layer.update()
    # tronco: abre (pitch para trás) na inspiração, distribuído
    for i, pb in enumerate(torso):
        axis = (Ai.to_3x3() @ side_w).normalized()
        R = Matrix.Rotation(math.radians(-C["breath_deg"] * br / max(1, len(torso))), 4, axis)
        M = pb.matrix.copy(); p = M.translation.copy(); M = R @ M; M.translation = p; pb.matrix = M; bpy.context.view_layer.update()
    # cabeça: olhar lento + compensa metade da respiração
    axis_y = (Ai.to_3x3() @ up_w).normalized(); axis_x = (Ai.to_3x3() @ side_w).normalized()
    R = Matrix.Rotation(math.radians(C["look_deg"] * math.sin(ph2 + 0.7)), 4, axis_y) @ Matrix.Rotation(math.radians(C["breath_deg"] * 0.5 * br + C["nod_deg"] * math.sin(ph * 0.5)), 4, axis_x)
    M = head.matrix.copy(); p = M.translation.copy(); M = R @ M; M.translation = p; head.matrix = M
    # extras por espécie: cadeias nomeadas oscilam (cauda, asas, capa, pescoços)
    for pat, amp, lag in C.get("extra", []):
        for pb in PB:
            if pat in pb.name:
                axis = (Ai.to_3x3() @ (up_w if C.get("extra_axis", "x") == "z" else side_w)).normalized()
                R = Matrix.Rotation(math.radians(amp * math.sin(ph + lag)), 4, axis)
                M = pb.matrix.copy(); p = M.translation.copy(); M = R @ M; M.translation = p; pb.matrix = M
    bpy.context.view_layer.update()
    for pb in PB:
        pb.keyframe_insert("location", frame=f + 1); pb.keyframe_insert("rotation_quaternion" if pb.rotation_mode == 'QUATERNION' else "rotation_euler", frame=f + 1); pb.keyframe_insert("scale", frame=f + 1)
sc.frame_start, sc.frame_end = 1, N + 1
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.select_all(action='SELECT')
bpy.ops.nla.bake(frame_start=1, frame_end=N + 1, only_selected=False, visual_keying=True, clear_constraints=True, use_current_action=False, bake_types={'POSE'})
bpy.ops.object.mode_set(mode='OBJECT')
baked = arm.animation_data.action; baked.name = "Idle_Authored"
for x in list(bpy.data.actions):
    if x != baked: bpy.data.actions.remove(x)
# métricas no Blender: deslize dos contatos e pé/malha no chão ao longo do ciclo
slide = 0.0; zmin = []; chest = []; mamp = 0.0; v0 = None
MC = contacts + [l for l, _ in anch_ik]
c0 = {pb.name: wpos(pb, True) for pb in MC}
for f in range(1, N + 2, 3):
    sc.frame_set(f)
    for pb in MC: slide = max(slide, (wpos(pb, True) - c0[pb.name]).length)
    dg = bpy.context.evaluated_depsgraph_get(); zz = []
    for m in meshes:
        me = m.evaluated_get(dg).to_mesh(); ws_ = [m.matrix_world @ v.co for v in me.vertices]; zz.append(min(w.z for w in ws_)); m.evaluated_get(dg).to_mesh_clear()
        key = m.name
        if v0 is None: v0 = {}
        if key not in v0: v0[key] = ws_
        else: mamp = max(mamp, max((a - b).length for a, b in zip(ws_[::5], v0[key][::5])))
    zmin.append(min(zz)); chest.append(wpos(torso[-1] if torso else head).z)
rep["contact_slide_cm"] = round(slide * 100, 2); rep["mesh_zmin_range_cm"] = [round((min(zmin) - g0) * 100, 2), round((max(zmin) - g0) * 100, 2)]
rep["torso_amp_cm"] = round((max(chest) - min(chest)) * 100, 2); rep["mesh_amp_pct"] = round(mamp / H * 100, 2)
if os.environ.get("MI_RENDER"):
    # revisão visual: lateral e frente, quadro 1 (expira) e meio do ciclo (inspira), Workbench, chão em g0
    import bpy_extras
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = 360; sc.render.resolution_y = 360; sc.display.shading.light = 'STUDIO'
    bpy.ops.mesh.primitive_plane_add(size=H * 3, location=(0, 0, g0)); fl = bpy.context.object
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = H * 1.5
    cx = sum((m.matrix_world.translation.x for m in meshes)) / max(1, len(meshes))
    for view, loc, rot in (("side", (H * 3, 0, g0 + H / 2), (math.pi / 2, 0, math.pi / 2)), ("front", (0, -H * 3, g0 + H / 2), (math.pi / 2, 0, 0))):
        cam.location = loc; cam.rotation_euler = rot
        for f in (1, N // 2 + 1):
            sc.frame_set(f); sc.render.filepath = OUT[:-4] + f"_{view}_{f}.png"; bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(fl); bpy.data.objects.remove(cam)
for e in [o for o in bpy.data.objects if o.name.startswith("IKT_")]: bpy.data.objects.remove(e)
# malha -> Empty de mesmo nome/pai/matriz: a hierarquia de topo do FBX do clip fica igual à do modelo (o Unity colapsa raiz única
# do mesmo jeito nos dois arquivos e os caminhos das curvas Legacy batem)
for m in meshes:
    nm, par, mw = m.name, m.parent, m.matrix_world.copy(); pbone, ptype = m.parent_bone, m.parent_type
    bpy.data.objects.remove(m)
    e = bpy.data.objects.new(nm, None); sc.collection.objects.link(e); e.parent = par
    if ptype == 'BONE': e.parent_type = 'BONE'; e.parent_bone = pbone
    e.matrix_world = mw
scale_opt = C.get("scale_opt") or ("FBX_SCALE_UNITS" if C.get("unit100") else "FBX_SCALE_NONE")
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=False, object_types={'ARMATURE', 'EMPTY'}, add_leaf_bones=False, bake_anim=True,
                         bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                         primary_bone_axis='Y', secondary_bone_axis='X', apply_scale_options=scale_opt)
rep["out"] = OUT; json.dump(rep, open(OUT + ".json", "w")); print("MIDLE", json.dumps(rep))
