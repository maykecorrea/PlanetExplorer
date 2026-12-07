# weapon_track.py -- <model.fbx> <weapon> <out.json>: com a ação da armature E a ação própria da arma, por clip e quadro:
# posição do pivô da arma, osso mais próximo e a distância; e se a arma segue rigidamente algum osso (matriz relativa constante)
import bpy,sys,json
from mathutils.geometry import intersect_point_line
p,wn,o=sys.argv[sys.argv.index("--")+1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p, automatic_bone_orientation=False)
arm=next(x for x in bpy.data.objects if x.type=='ARMATURE'); w=bpy.data.objects[wn]; A=arm.matrix_world; sc=bpy.context.scene
W=[v.co.copy() for v in w.data.vertices][::5]
def setact(ob,a):
    ob.animation_data_create(); ob.animation_data.action=a
    try: ob.animation_data.action_slot=a.slots[0]
    except Exception: pass
r={"clips":{}}
for clip in ["Idle","Walk","Attack","Skill","Hit","Death"]:
    aa=bpy.data.actions.get(f"{arm.name}|{clip}"); wa=bpy.data.actions.get(f"{wn}|{clip}")
    if not aa: continue
    setact(arm,aa)
    if wa: setact(w,wa)
    fr=[int(f) for f in range(int(aa.frame_range[0]),int(aa.frame_range[1])+1,max(1,int((aa.frame_range[1]-aa.frame_range[0])/6)))]
    rows=[]; rel={}
    for f in fr:
        sc.frame_set(f); M=w.matrix_world
        WV=[M@v for v in W]; best=(1e9,None)
        for pb in arm.pose.bones:
            h,t=A@pb.head,A@pb.tail
            for v in WV:
                q,fx=intersect_point_line(v,h,t); fx=min(1,max(0,fx)); d=(v-(h+(t-h)*fx)).length
                if d<best[0]: best=(d,pb.name)
            R=(A@pb.matrix).inverted()@M; rel.setdefault(pb.name,[]).append(R)
        rows.append((f,[round(x,3) for x in M.translation],round(best[0],3),best[1]))
    # osso com matriz relativa mais constante
    def spread(L): return max(max(abs(a-b) for a,b in zip([x for c in L[0] for x in c],[x for c in m for x in c])) for m in L)
    rig=sorted((round(spread(L),4),n) for n,L in rel.items())[:3]
    r["clips"][clip]={"has_weapon_action":bool(wa),"rows":rows,"most_rigid_bone":rig}
json.dump(r,open(o,"w"),indent=1)
