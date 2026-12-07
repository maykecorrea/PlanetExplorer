# dump_targets.py — alvos de mão/lâmina em coords Unity a partir do work.blend posado
# uso: blender -b work/<id>/work.blend --python dump_targets.py -- <id>
import bpy, json, sys, math
from mathutils import Vector
argv = sys.argv[sys.argv.index("--")+1:]; ID = argv[0]
ROOT = "/var/tmp/hero_pose_authored"
arm = bpy.data.objects["Hero_Armature"]; A = arm.matrix_world
def W(pb): return A @ pb.matrix
def P(n): return arm.pose.bones["mixamorig:" + n]
def u(v): return [round(-v.x, 4), round(v.z, 4), round(-v.y, 4)]  # Blender→Unity
out = {"id": ID}
for nm in ("RightHand", "LeftHand"):
    w = W(P(nm)); m = w.to_3x3()
    out[nm] = dict(pos=u(w.translation),
                   X=u((m @ Vector((1, 0, 0))).normalized()),
                   Y=u((m @ Vector((0, 1, 0))).normalized()),
                   Z=u((m @ Vector((0, 0, 1))).normalized()))
for prefix, key in (("Sword_of_R", "R"), ("Weapon_L", "L")):
    wo = next((o for o in bpy.data.objects if o.name.startswith(prefix) and o.type == 'MESH'), None)
    if wo is None: continue
    blade = (wo.matrix_world.to_3x3() @ Vector((0, 1, 0))).normalized()
    out[f"blade_{key}"] = u(blade)
    tip = max((wo.matrix_world @ v.co for v in wo.data.vertices), key=lambda p: (p - wo.matrix_world.translation).length)
    out[f"tip_{key}"] = u(tip)
# grip unity (do report se existir)
import os
rep = f"{ROOT}/work/{ID}/approved_report.json"
if os.path.isfile(rep):
    r = json.load(open(rep)); out["unity"] = r.get("unity"); out["shift"] = r.get("shift")
dst = f"{ROOT}/work/{ID}/targets.json"; json.dump(out, open(dst, "w"), indent=1); print("DUMP", dst)
