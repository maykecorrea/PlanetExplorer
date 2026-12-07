# bl_bones.py -- <fbx> <out.json>: posições mundo das cabeças dos ossos no 1º quadro e a 25% da ação (clip autorado ou modelo)
import bpy,sys,json
p,o=sys.argv[sys.argv.index("--")+1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p, automatic_bone_orientation=False)
arm=next(x for x in bpy.data.objects if x.type=='ARMATURE'); sc=bpy.context.scene
act=arm.animation_data.action if arm.animation_data else None
r={"arm":arm.name,"mw_scale":list(arm.matrix_world.to_scale()),"mw_rot":list(arm.matrix_world.to_euler()),"action":act.name if act else None,"objs":[(x.name,x.type,x.parent.name if x.parent else None,list(x.matrix_world.to_scale())) for x in bpy.data.objects]}
fr=act.frame_range if act else (1,1); fs=[int(fr[0]),int(fr[0]+(fr[1]-fr[0])*0.25)]
for f in fs:
    sc.frame_set(f); r[f"f{f}"]={pb.name:[round(v,4) for v in arm.matrix_world@pb.head] for pb in arm.pose.bones}
r["frames"]=fs; json.dump(r,open(o,"w"))
