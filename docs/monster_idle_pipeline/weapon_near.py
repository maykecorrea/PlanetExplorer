# weapon_near.py -- <model.fbx> <weapon mesh> <out.json>: ossos mais próximos da arma (rest e 1º quadro de cada ação), por distância vértice-segmento
import bpy,sys,json
from mathutils import Vector
from mathutils.geometry import intersect_point_line
p,wn,o=sys.argv[sys.argv.index("--")+1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p, automatic_bone_orientation=False)
arm=next(x for x in bpy.data.objects if x.type=='ARMATURE'); w=bpy.data.objects[wn]; A=arm.matrix_world
W=[w.matrix_world@v.co for v in w.data.vertices]
r={"weapon":wn,"wmw":[list(c) for c in w.matrix_world],"bbox":[list(map(min,zip(*W))),list(map(max,zip(*W)))],"actions":[a.name for a in bpy.data.actions]}
def near(tag):
    out=[]
    for pb in arm.pose.bones:
        h,t=A@pb.head,A@pb.tail; best=1e9
        for v in W[::3]:
            q,f=intersect_point_line(v,h,t); f=min(1,max(0,f)); d=(v-(h+(t-h)*f)).length; best=min(best,d)
        out.append((round(best,4),pb.name,pb.parent.name if pb.parent else None))
    r[tag]=sorted(out)[:6]
near("rest")
for a in bpy.data.actions:
    if not a.name.startswith(arm.name): continue
    arm.animation_data_create(); arm.animation_data.action=a
    try: arm.animation_data.action_slot=a.slots[0]
    except Exception: pass
    for f in (int(a.frame_range[0]), int(sum(a.frame_range)/2)):
        bpy.context.scene.frame_set(f); near(f"{a.name}@{f}")
json.dump(r,open(o,"w"),indent=1)
