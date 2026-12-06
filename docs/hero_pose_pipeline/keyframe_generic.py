# keyframe_generic.py — action com respiração a partir da pose atual
# uso: blender -b work/<id>/work.blend --python keyframe_generic.py -- <ActionName> [breath]
import bpy, math, sys
from mathutils import Quaternion
argv = sys.argv[sys.argv.index("--")+1:]
ACTION = argv[0]; BREATH = float(argv[1]) if len(argv) > 1 else 1.0
arm = bpy.data.objects["Hero_Armature"]
if bpy.context.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
old = bpy.data.actions.get(ACTION)
if old: bpy.data.actions.remove(old)
act = bpy.data.actions.new(ACTION); act.use_fake_user = True
arm.animation_data_create(); arm.animation_data.action = act
sc = bpy.context.scene; sc.render.fps = 30
base = {pb.name: (pb.rotation_mode, pb.location.copy(), pb.rotation_quaternion.copy(), pb.rotation_euler.copy()) for pb in arm.pose.bones}
def key(frame, breath=0.0):
    for pb in arm.pose.bones:
        rm, loc, q, e = base[pb.name]
        pb.rotation_mode = rm; pb.location = loc; pb.rotation_quaternion = q; pb.rotation_euler = e
        if breath and pb.name in ("mixamorig:Spine1", "mixamorig:Spine2", "mixamorig:LeftShoulder", "mixamorig:RightShoulder"):
            amt = {"mixamorig:Spine1": -1.0, "mixamorig:Spine2": -1.4, "mixamorig:LeftShoulder": 0.6, "mixamorig:RightShoulder": 0.6}[pb.name] * breath
            dq = Quaternion((1, 0, 0), math.radians(amt))
            if rm == 'QUATERNION': pb.rotation_quaternion = q @ dq
            else: pb.rotation_euler = (e.to_quaternion() @ dq).to_euler(rm)
        pb.keyframe_insert("location", frame=frame, group=pb.name)
        pb.keyframe_insert("rotation_quaternion" if rm == 'QUATERNION' else "rotation_euler", frame=frame, group=pb.name)
key(1); key(102, BREATH); key(204)
for fc in (act.fcurves if hasattr(act, "fcurves") else []):
    for kp in fc.keyframe_points: kp.interpolation = 'BEZIER'; kp.handle_left_type = kp.handle_right_type = 'AUTO_CLAMPED'
sc.frame_start, sc.frame_end = 1, 204; sc.frame_set(1)
bpy.ops.wm.save_mainfile(); print("KEYED", ACTION)
