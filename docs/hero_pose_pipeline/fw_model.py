# fw_model.py -- <model.fbx> <out.fbx|-> <mode: roundtrip|move|move+weights> [report.json]
# Importa o FBX do modelo, (move) põe as juntas 2/3/4 dos dedos no centro do dedo da malha (raio pela normal e na
# transversal), (weights) pesos de dedo por distância (finger_weights.py) e exporta o FBX do modelo.
import bpy, sys, json, math, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[sys.argv.index("--")+1:]; SRC, OUT, MODE = a[0], a[1], a[2]; REP = a[3] if len(a) > 3 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC, automatic_bone_orientation=False)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
mesh = next(o for o in bpy.data.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers))
FING = ("Thumb", "Index", "Middle", "Ring", "Pinky")
rep = {"src": SRC, "mode": MODE, "moves": {}}
def dump():
    return {b.name: [round(x, 6) for x in (arm.matrix_world @ b.head_local)] + [round(x, 6) for x in (arm.matrix_world @ b.tail_local)] for b in arm.data.bones}
rep["before"] = dump()
def align_stats():
    mw = mesh.matrix_world; bvh = BVHTree.FromPolygons([mw @ v.co for v in mesh.data.vertices], [list(p.vertices) for p in mesh.data.polygons])
    out = {}
    for SN in ("Right", "Left"):
        ins = 0; ds = []
        for f in FING:
            for k in (2, 3, 4):
                p = arm.matrix_world @ arm.data.bones[f"mixamorig:{SN}Hand{f}{k}"].head_local
                loc, nrm, _, d = bvh.find_nearest(p); inside = (p - loc).dot(nrm) < 0
                ins += inside; ds.append(round((d if not inside else 0) * 100, 1))
        out[SN] = {"inside": ins, "outside_cm_max": max(ds)}
    return out, bvh
st, bvh = align_stats(); rep["align_before"] = st
if MODE.startswith("move"):
    Mi = arm.matrix_world.inverted(); new = {}
    for SN in ("Right", "Left"):
        for f in FING:
            for k in (2, 3, 4):
                n = f"mixamorig:{SN}Hand{f}{k}"; b = arm.data.bones[n]
                q = arm.matrix_world @ b.head_local
                prev = arm.matrix_world @ arm.data.bones[f"mixamorig:{SN}Hand{f}{k-1}"].head_local
                d = (q - prev).normalized()
                loc, nrm, _, dist = bvh.find_nearest(q)
                hit = bvh.ray_cast(loc - nrm*1e-4, -nrm, 0.04)
                if hit[0] is None: rep["moves"][n] = "no_hit"; continue
                c = (loc + hit[0]) / 2
                t = d.cross(nrm)
                if t.length > 1e-6:
                    t.normalize(); hp = bvh.ray_cast(c, t, 0.03); hm = bvh.ray_cast(c, -t, 0.03)
                    if hp[0] is not None and hm[0] is not None: c = c + t * ((hp[3] - hm[3]) / 2)
                if (c - q).length > 0.06: rep["moves"][n] = f"too_far {(c-q).length:.3f}"; continue
                new[n] = c; rep["moves"][n] = round((c - q).length * 100, 2)
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
    for n, c in new.items():
        e = eb[n]; old_head = e.head.copy(); off = e.tail - e.head; e.head = Mi @ c
        if not e.use_connect and e.parent is not None and e.parent.name in new or True:
            if e.parent is not None and e.parent.name.startswith("mixamorig:") and "Hand" in e.parent.name and e.parent.name != n:
                e.parent.tail = e.head.copy()
        if not any(ch.name in new for ch in e.children): e.tail = e.head + off   # junta 4 (ponta): mantém o comprimento
    bpy.ops.object.mode_set(mode='OBJECT')
    rep["align_after"] = align_stats()[0]
if "heat" in MODE:
    # pesos de calor do Blender numa CÓPIA da malha; só a região da mão (Hand + dedos) é copiada de volta, renormalizada
    import bmesh
    dup = mesh.copy(); dup.data = mesh.data.copy(); bpy.context.scene.collection.objects.link(dup)
    for m in list(dup.modifiers): dup.modifiers.remove(m)
    dup.vertex_groups.clear(); dup.parent = None; dup.matrix_world = mesh.matrix_world.copy()
    bpy.ops.object.select_all(action='DESELECT'); dup.select_set(True); arm.select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    heat = {}
    for SN in ("Right", "Left"):
        names = ["mixamorig:" + SN + "Hand"] + [f"mixamorig:{SN}Hand{f}{k}" for f in FING for k in range(1, 5)]
        for n in names:
            if n not in mesh.vertex_groups: mesh.vertex_groups.new(name=n)
        gd = {g.index: g.name for g in dup.vertex_groups}; gm = {g.name: g for g in mesh.vertex_groups}
        hand_idx = gm["mixamorig:" + SN + "Hand"].index; changed = 0
        for v, vd in zip(mesh.data.vertices, dup.data.vertices):
            hw = next((g.weight for g in v.groups if g.group == hand_idx), 0.0)
            if hw <= 0.0: continue                                   # só onde o original já é mão
            hd = {gd[g.group]: g.weight for g in vd.groups if gd[g.group] in names}
            tot = sum(hd.values())
            if tot < 1e-4: continue
            fing = {k: w / tot for k, w in hd.items() if k != names[0] and w / tot > 0.02}
            if not fing: continue
            fs = sum(fing.values())
            gm[names[0]].add([v.index], hw * (1 - fs), 'REPLACE')
            for k, w in fing.items(): gm[k].add([v.index], hw * w, 'REPLACE')
            changed += 1
        heat[SN] = changed
    bpy.data.objects.remove(dup); rep["heat_changed"] = heat; print("HEAT", heat)
if "weights" in MODE:
    sys.argv = [sys.argv[0], "--", "--norender"]
    exec(open("/var/tmp/hero_pose_authored/finger_weights.py").read(), {"__name__": "__fw__"})
rep["after"] = dump()
if OUT != "-":
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=False, object_types={'ARMATURE', 'MESH', 'EMPTY'}, add_leaf_bones=False,
                             bake_anim=False, use_armature_deform_only=False, primary_bone_axis='Y', secondary_bone_axis='X',
                             mesh_smooth_type='OFF', path_mode='AUTO')
    rep["exported"] = OUT
if REP: json.dump(rep, open(REP, "w"))
print("FWMODEL", json.dumps({k: rep[k] for k in rep if k.startswith("align") or k in ("moves","heat_changed")}))
