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
    ys = [v.co.y for v in wo.data.vertices]; i = max(range(len(ys)), key=lambda k: ys[k]); o["tip_ymax"] = u(vs[i])
    # ponta = vértice mais longe da pega (no mundo): não depende do referencial local da arma, que difere entre Blender e Unity
    g = wo.matrix_world.translation; j = max(range(len(vs)), key=lambda k: (vs[k] - g).length)
    o["tip"] = u(vs[j]); o["tip_dist"] = round((vs[j] - g).length, 4)
    # conjunto das pontas: todos os vértices a até 3 cm da distância máxima (orbe/astrolábio, meia-lua e leque têm várias pontas)
    md = (vs[j] - g).length; ex = [v for v in vs if (v - g).length >= md - 0.03]; k2 = max(1, len(ex) // 200)
    o["tips"] = [u(ex[t]) for t in range(0, len(ex), k2)]
    # amostra da forma da arma (mundo, coords Unity da raiz): ~150 vértices espaçados + a ponta -> teste de forma (Hausdorff) no Unity
    k = max(1, len(vs) // 150); o["shape"] = [u(vs[t]) for t in range(0, len(vs), k)] + [u(vs[j])]
json.dump(o, open(f"/var/tmp/hero_pose_authored/work/{ID}/blref.json", "w")); print("BLREF", ID, o)
