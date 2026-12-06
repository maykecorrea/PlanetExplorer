# weights.py -- <model.fbx> <out.json>: por malha, osso dominante por vértice (contagem), deformação (armature mod) e parentesco
import bpy,sys,json
p,o=sys.argv[sys.argv.index("--")+1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p, automatic_bone_orientation=False)
arm=next(x for x in bpy.data.objects if x.type=='ARMATURE')
r={"arm":arm.name,"arm_scale":[round(v,5) for v in arm.matrix_world.to_scale()],"arm_parent":arm.parent.name if arm.parent else None,"meshes":[]}
bones=set(b.name for b in arm.data.bones)
def chain(b):
    c=[];x=arm.data.bones.get(b)
    while x: c.append(x.name); x=x.parent
    return c
for m in [x for x in bpy.data.objects if x.type=='MESH']:
    gi={g.index:g.name for g in m.vertex_groups}; dom={}
    for v in m.data.vertices:
        ws=[(g.weight,gi[g.group]) for g in v.groups if gi.get(g.group) in bones and g.weight>0]
        k=max(ws)[1] if ws else "<none>"; dom[k]=dom.get(k,0)+1
    r["meshes"].append({"name":m.name,"verts":len(m.data.vertices),"parent":m.parent.name if m.parent else None,"ptype":m.parent_type,"pbone":m.parent_bone,
      "armmods":[md.object.name for md in m.modifiers if md.type=='ARMATURE' and md.object],"scale":[round(v,4) for v in m.matrix_world.to_scale()],
      "dominant":sorted(dom.items(),key=lambda t:-t[1])[:25],"chains":{k:chain(k) for k,_ in sorted(dom.items(),key=lambda t:-t[1])[:8] if k in bones}})
json.dump(r,open(o,"w"),indent=1)
