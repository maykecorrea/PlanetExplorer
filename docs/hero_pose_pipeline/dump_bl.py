import bpy, json
from mathutils import Vector
exec(open("/var/tmp/hero_pose_scratch/bl/common.py").read().split("# ----------------------------------------------------------------- rendering")[0])
sc.frame_set(1); upd()
def u(v): return [round(-v.x,4), round(v.z,4), round(-v.y,4)]
out={}
for nm in ("RightHand","LeftHand","Head"):
    w=W(P(nm)); m=w.to_3x3()
    out[nm]=dict(pos=u(w.translation), X=u((m@Vector((1,0,0))).normalized()), Y=u((m@Vector((0,1,0))).normalized()), Z=u((m@Vector((0,0,1))).normalized()))
sw=SWORD; me=sw.data; mw=sw.matrix_world
vs=[mw@v.co for v in me.vertices]; tip=max(vs,key=lambda v:(v-SOCK.matrix_world.translation).length)
out["tip"]=u(tip); out["sock"]=u(SOCK.matrix_world.translation)
m=SOCK.matrix_world.to_3x3()
out["sockX"]=u((m@Vector((1,0,0))).normalized()); out["sockY"]=u((m@Vector((0,1,0))).normalized()); out["sockZ"]=u((m@Vector((0,0,1))).normalized())
out["sword_parent"]=SWORD.parent.name if SWORD.parent else None; out["sock_parent"]=SOCK.parent.name if SOCK.parent else None
out["sock_parent_bone"]=SOCK.parent_bone
import sys
A2 = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
dst = A2[0] if A2 else "/var/tmp/hero_pose_scratch/bl_ref.json"
json.dump(out,open(dst,"w"),indent=1); print("DUMPED", dst)
