import bpy,sys,json
p,o=sys.argv[sys.argv.index("--")+1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p, automatic_bone_orientation=False)
r={"objs":[(x.name,x.type,x.parent.name if x.parent else None) for x in bpy.data.objects],"actions":[(a.name,[round(v,1) for v in a.frame_range]) for a in bpy.data.actions]}
for x in bpy.data.objects:
    if x.type=='ARMATURE':
        r["arm"]=x.name; r["scale"]=[round(v,5) for v in x.matrix_world.to_scale()]
        r["bones"]=[(b.name,b.parent.name if b.parent else None,[round(v,3) for v in (x.matrix_world@b.head_local)]) for b in x.data.bones]
    if x.type=='MESH':
        ws=[x.matrix_world@v.co for v in x.data.vertices]; r.setdefault("mesh",[]).append((x.name,len(ws),round(min(v.z for v in ws),3),round(max(v.z for v in ws),3)))
json.dump(r,open(o,"w"))
