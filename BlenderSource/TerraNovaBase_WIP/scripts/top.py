import bpy, json, math
from mathutils import Vector
B='/var/tmp/tnb_build'
bpy.ops.wm.open_mainfile(filepath=B+'/terra_nova_base_world.blend')
sc=bpy.context.scene
def u2b(x,y,z): return Vector((-x,-z,y))
pm=json.load(open(B+'/propmap.json'))
for p in json.load(open(B+'/layout.json')):
    src=bpy.data.objects[pm[p['asset']]]
    o=bpy.data.objects.new('i',src.data); sc.collection.objects.link(o)
    o.location=u2b(p['x'],p['y'],p['z']); o.rotation_euler=(0,0,math.radians(p['yaw'])); o.scale=(p['s'],)*3
for n,o in bpy.data.objects.items():
    if n.startswith('tnb_prop_'): o.hide_render=True
bpy.data.objects['tnb_water_farfill'].location.z=0.18
sun=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN')); sc.collection.objects.link(sun)
sun.data.energy=3.5; sun.rotation_euler=(math.radians(50),0,math.radians(220))
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[1].default_value=0.8
w.node_tree.nodes['Background'].inputs[0].default_value=(0.5,0.65,0.9,1)
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera=cam
cam.data.type='ORTHO'; cam.data.ortho_scale=140; cam.location=(0,0,100); cam.rotation_euler=(0,0,0); cam.data.clip_end=500
sc.render.engine='BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'CYCLES'
sc.render.resolution_x=1400; sc.render.resolution_y=1400
sc.render.filepath='/var/tmp/tnb_work/top_current.png'
bpy.ops.render.render(write_still=True)
print('ENG',sc.render.engine)
