# export_idle.py — FBX Humanoid (armature only) da action atual
# uso: blender -b work/<id>/work.blend --python export_idle.py -- <ActionName> <out.fbx>
import bpy, sys
argv = sys.argv[sys.argv.index("--")+1:]
ACTION, out = argv[0], argv[1]
arm = bpy.data.objects["Hero_Armature"]
if bpy.context.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
arm.animation_data.action = bpy.data.actions[ACTION]
for o in bpy.context.view_layer.objects: o.select_set(False)
arm.name = "Armature"; arm.select_set(True); bpy.context.view_layer.objects.active = arm
sc = bpy.context.scene; sc.render.fps = 30
# Pose de ligação = T-pose de repouso do modelo: o FBX só de esqueleto grava como "repouso" a pose do frame corrente,
# e o Unity gera o avatar do clip (CreateFromThisModel) a partir dela. Chave de repouso 1 frame antes do início, fora do take.
act = arm.animation_data.action; f0 = sc.frame_start - 1
for pb in arm.pose.bones:
    pb.rotation_mode = pb.rotation_mode
    for path, val in (("location", (0, 0, 0)), ("rotation_quaternion", (1, 0, 0, 0)), ("rotation_euler", (0, 0, 0)), ("scale", (1, 1, 1))):
        dp = f'pose.bones["{pb.name}"].{path}'
        if any(fc.data_path == dp for fc in (act.fcurves if hasattr(act, "fcurves") else [])) or path in ("location", "rotation_quaternion") or (path == "rotation_euler" and pb.rotation_mode != 'QUATERNION'):
            if path == "rotation_quaternion" and pb.rotation_mode != 'QUATERNION': continue
            if path == "rotation_euler" and pb.rotation_mode == 'QUATERNION': continue
            setattr(pb, path, val); pb.keyframe_insert(path, frame=f0)
sc.frame_set(f0)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'},
  global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE',
  axis_forward='-Z', axis_up='Y', bake_space_transform=False, primary_bone_axis='Y', secondary_bone_axis='X',
  armature_nodetype='NULL', use_armature_deform_only=False, add_leaf_bones=False,
  bake_anim=True, bake_anim_use_all_bones=False, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
  bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
print("EXPORTED", out)
