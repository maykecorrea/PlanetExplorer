# bl_ref.py -- <id> : referência Blender (coords Unity) de quadril, cabeça, pés, mãos, ponta/pega da arma -> work/<id>/blref.json
import bpy, json, sys
from mathutils import Vector
ID = sys.argv[sys.argv.index("--")+1]
arm = bpy.data.objects["Hero_Armature"]; A = arm.matrix_world; bpy.context.scene.frame_set(1)
def u(v): return [round(-v.x, 4), round(v.z, 4), round(-v.y, 4)]
def bh(n): return u((A @ arm.pose.bones["mixamorig:" + n].matrix).translation)
o = {k: bh(n) for k, n in (("hips", "Hips"), ("head", "Head"), ("lfoot", "LeftFoot"), ("rfoot", "RightFoot"), ("rhand", "RightHand"), ("lhand", "LeftHand"))}
wo = next((x for x in bpy.data.objects if x.name.startswith("Sword_of_R") and x.type == 'MESH'), None)
if wo:
    o["grip"] = u(wo.matrix_world.translation)
    vs = [wo.matrix_world @ v.co for v in wo.data.vertices]
    ys = [v.co.y for v in wo.data.vertices]; i = max(range(len(ys)), key=lambda k: ys[k]); o["tip"] = u(vs[i])
json.dump(o, open(f"/var/tmp/hero_pose_authored/work/{ID}/blref.json", "w")); print("BLREF", ID, o)
