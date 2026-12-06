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
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE'},
  global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE',
  axis_forward='-Z', axis_up='Y', bake_space_transform=False, primary_bone_axis='Y', secondary_bone_axis='X',
  armature_nodetype='NULL', use_armature_deform_only=False, add_leaf_bones=False,
  bake_anim=True, bake_anim_use_all_bones=False, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
  bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
print("EXPORTED", out)
