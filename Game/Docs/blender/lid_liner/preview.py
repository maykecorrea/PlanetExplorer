import bpy, math, sys
from mathutils import Vector, Euler
T="/workspace/games/PlanetExplorer/Game/Assets/Resources"; L="/workspace/pe_chestmist_run/liner/tex/treasure_chest_anu_lid_liner_"
deg=float(sys.argv[sys.argv.index('--')+1]); tag=sys.argv[sys.argv.index('--')+2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath="/workspace/pe_chestmist_run/blender/treasure_chest_anu_hinged.fbx")
def img(p,nc=False):
    i=bpy.data.images.load(p)
    if nc: i.colorspace_settings.name='Non-Color'
    return i
def mat(name, alb, nrm=None, mg=None, em=None, emk=0):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; b=nt.nodes["Principled BSDF"]
    t=nt.nodes.new("ShaderNodeTexImage"); t.image=img(alb); nt.links.new(t.outputs[0],b.inputs["Base Color"])
    b.inputs["Roughness"].default_value=0.6
    if nrm:
        tn=nt.nodes.new("ShaderNodeTexImage"); tn.image=img(nrm,True); nm=nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tn.outputs[0],nm.inputs[1]); nt.links.new(nm.outputs[0],b.inputs["Normal"])
    if mg:
        tm=nt.nodes.new("ShaderNodeTexImage"); tm.image=img(mg,True); sep=nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(tm.outputs[0],sep.inputs[0]); nt.links.new(sep.outputs[0],b.inputs["Metallic"])
        inv=nt.nodes.new("ShaderNodeMath"); inv.operation='SUBTRACT'; inv.inputs[0].default_value=1
        nt.links.new(tm.outputs[1],inv.inputs[1]); nt.links.new(inv.outputs[0],b.inputs["Roughness"])
    if em:
        te=nt.nodes.new("ShaderNodeTexImage"); te.image=img(em)
        nt.links.new(te.outputs[0],b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value=emk
    return m
closed=mat("closed",T+"/Textures/KharDun/treasure_chest_anu_albedo.png",T+"/Textures/KharDun/treasure_chest_anu_normal.png")
openm=mat("open",T+"/Textures/Props/treasure_chest_anu_open_albedo.png",em=T+"/Textures/Props/treasure_chest_anu_open_emissive.png",emk=2)
liner=mat("liner",L+"albedo.png",L+"normal.png",L+"metallic.png",L+"emissive.png",1.6)
lid=bpy.data.objects["ChestLid"]; ln=bpy.data.objects["ChestLidLiner"]
for o in bpy.data.objects:
    if o.type!='MESH': continue
    o.data.materials.clear(); o.data.materials.append(liner if o.name.startswith("ChestLidLiner") else openm if o.name.startswith("ChestLoot") else closed)
m=ln.matrix_world.copy(); ln.parent=lid; ln.matrix_world=m
lid.rotation_euler.rotate_axis('X', math.radians(-deg))
sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=48; sc.cycles.device='CPU'
sc.render.resolution_x=1100; sc.render.resolution_y=800; sc.view_settings.view_transform='AgX'
w=bpy.data.worlds.new("w"); sc.world=w; w.use_nodes=True; w.node_tree.nodes["Background"].inputs[0].default_value=(0.35,0.28,0.2,1); w.node_tree.nodes["Background"].inputs[1].default_value=0.6
sun=bpy.data.objects.new("sun",bpy.data.lights.new("sun",'SUN')); sun.data.energy=3.5; sun.rotation_euler=Euler((math.radians(50),0,math.radians(-30))); sc.collection.objects.link(sun)
pl=bpy.data.objects.new("pl",bpy.data.lights.new("pl",'POINT')); pl.data.energy=60; pl.data.color=(1,0.75,0.4); pl.location=(0,0.2,1.0); sc.collection.objects.link(pl)
cam=bpy.data.objects.new("cam",bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera=cam
def look(pos,tgt):
    cam.location=pos; d=Vector(tgt)-Vector(pos); cam.rotation_euler=d.to_track_quat('-Z','Y').to_euler()
# Blender: Z up, frente do baú = -Y (após import do FBX)
for n,pos in [("q",(-3.2,-4.6,4.2)),("front",(0,-4.2,2.4))]:
    look(pos,(0,0.2,1.1)); sc.render.filepath=f"/workspace/pe_chestmist_run/liner/prev_{tag}_{n}.png"; bpy.ops.render.render(write_still=True)
