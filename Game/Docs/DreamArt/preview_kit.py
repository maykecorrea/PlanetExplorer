import bpy, sys, math
from mathutils import Vector
fbx, out = sys.argv[sys.argv.index('--')+1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
obs = [o for o in bpy.context.scene.objects if o.type=='MESH' and o.name.endswith('_LOD0') and 'Probe' not in o.name]
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'VERTEX'
sc.display.shading.show_cavity = False
world=bpy.data.worlds.new('w'); sc.world=world; sc.display.shading.show_shadows = True
sc.render.resolution_x = 640; sc.render.resolution_y = 640
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
for o in bpy.context.scene.objects:
    if o.type=='MESH': o.hide_render = True
for o in obs:
    o.hide_render = False
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb))); mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    ctr = (mn+mx)/2; size = (mx-mn).length
    print('BOUNDS', o.name, tuple(round(x,3) for x in mn), tuple(round(x,3) for x in mx))
    d = Vector((0.9, -1.4, 0.7)).normalized()
    cam.location = ctr + d*size*1.25
    cam.rotation_euler = (ctr-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.clip_end = size*10
    sc.render.filepath = f"{out}/{o.name}.png"
    bpy.ops.render.render(write_still=True)
    o.hide_render = True
