# weapon_shape.py -- <model.fbx> <weapon> : eixo longo, perfil de largura ao longo do eixo (10 fatias) em mundo; bones da mão
import bpy,sys
p,wn=sys.argv[sys.argv.index("--")+1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p, automatic_bone_orientation=False)
w=bpy.data.objects[wn]; V=[w.matrix_world@v.co for v in w.data.vertices]
mn=[min(v[i] for v in V) for i in range(3)]; mx=[max(v[i] for v in V) for i in range(3)]
ax=max(range(3),key=lambda i:mx[i]-mn[i]); print("WS axis",ax,"min",mn,"max",mx,"local_scale",list(w.scale),"rot",list(w.rotation_euler),"loc",list(w.location))
for k in range(10):
    a=mn[ax]+(mx[ax]-mn[ax])*k/10; b=a+(mx[ax]-mn[ax])/10; S=[v for v in V if a<=v[ax]<=b]
    if not S: print("WS slice",k,0); continue
    o=[i for i in range(3) if i!=ax]; print("WS slice",k,len(S),"w",[round(max(v[i] for v in S)-min(v[i] for v in S),3) for i in o],"c",[round(sum(v[i] for v in S)/len(S),3) for i in o])
arm=next(x for x in bpy.data.objects if x.type=='ARMATURE')
for n in sys.argv[sys.argv.index("--")+3:]:
    b=arm.data.bones[n]; print("WS bone",n,[round(x,3) for x in arm.matrix_world@b.head_local],[round(x,3) for x in arm.matrix_world@b.tail_local],[c.name for c in b.children])
