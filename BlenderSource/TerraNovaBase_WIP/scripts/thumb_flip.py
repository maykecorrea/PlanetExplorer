import bpy, sys, math, os
from mathutils import Vector
ARGS=sys.argv[sys.argv.index('--')+1:]
MODEL=ARGS[0]; OUT=ARGS[1]
AZ=float(ARGS[2]) if len(ARGS)>2 else 35.0
EL=float(ARGS[3]) if len(ARGS)>3 else 35.0
FILL=float(ARGS[4]) if len(ARGS)>4 else 0.80
EXTRA=ARGS[5] if len(ARGS)>5 else ''
S='/var/tmp/tnb_work/src/Game/Assets/Resources/Models/Stage01Props/'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=S+MODEL+'.fbx')
ms=[o for o in bpy.data.objects if o.type=='MESH']
import mathutils
for o in ms:
    o.matrix_world = mathutils.Matrix.Rotation(math.pi,4,'X') @ o.matrix_world
bpy.context.view_layer.update()
# materials
for o in ms:
    for s in o.material_slots:
        m=s.material
        if not m: continue
        m.use_nodes=True
        nt=m.node_tree
        bsdf=next((n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'),None)
        if bsdf is None: continue
        img=None
        for n in nt.nodes:
            if n.type=='TEX_IMAGE' and n.image:
                p=bpy.path.abspath(n.image.filepath)
                if os.path.exists(p): img=n.image
        fbm=S+MODEL+'.fbm/'
        if img is None and os.path.isdir(fbm):
            cand=[x for x in os.listdir(fbm) if x.endswith('.png')]
            if cand and len(o.data.uv_layers)>0: img=bpy.data.images.load(fbm+cand[0])
        if img is not None:
            t=nt.nodes.new('ShaderNodeTexImage'); t.image=img
            for l in list(bsdf.inputs['Base Color'].links): nt.links.remove(l)
            nt.links.new(t.outputs['Color'],bsdf.inputs['Base Color'])
            bsdf.inputs['Roughness'].default_value=0.5
        else:
            bsdf.inputs['Roughness'].default_value=0.38
            nm=m.name.lower()
            if any(k in nm for k in ('gold','electrum','champagne')):
                bsdf.inputs['Metallic'].default_value=0.9; bsdf.inputs['Roughness'].default_value=0.28
            elif any(k in nm for k in ('silver','platinum','steel','titanium','gunmetal','zirconium','bezel')):
                bsdf.inputs['Metallic'].default_value=0.85; bsdf.inputs['Roughness'].default_value=0.32
            elif any(k in nm for k in ('discharge','star script','aether','field')):
                bsdf.inputs['Emission Color'].default_value=tuple(bsdf.inputs['Base Color'].default_value[:3])+(1,)
                bsdf.inputs['Emission Strength'].default_value=2.5
            elif 'heart' in nm:
                bsdf.inputs['Emission Color'].default_value=tuple(bsdf.inputs['Base Color'].default_value[:3])+(1,)
                bsdf.inputs['Emission Strength'].default_value=0.8
        for inp in ('Alpha',):
            for l in list(bsdf.inputs[inp].links): nt.links.remove(l)
            bsdf.inputs[inp].default_value=1.0
        if hasattr(m,'surface_render_method'): m.surface_render_method='DITHERED'

pts=[o.matrix_world@Vector(c) for o in ms for c in o.bound_box]
mn=Vector([min(p[i] for p in pts) for i in range(3)]); mx=Vector([max(p[i] for p in pts) for i in range(3)])
c=(mn+mx)/2; size=max(mx-mn)
sc=bpy.context.scene
W,H=512,328
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera=cam
cam.data.type='ORTHO'
az=math.radians(AZ); el=math.radians(EL)
dirv=Vector((math.sin(az)*math.cos(el), -math.cos(az)*math.cos(el), math.sin(el)))
cam.location=c+dirv*size*4
cam.rotation_euler=(-dirv).to_track_quat('-Z','Y').to_euler()
cam.data.clip_end=size*20
bpy.context.view_layer.update()
# fit: project bbox corners into camera plane
inv=cam.matrix_world.inverted()
cp=[inv@(o.matrix_world@Vector(cn)) for o in ms for cn in o.bound_box]
xs=[p.x for p in cp]; ys=[p.y for p in cp]
cx=(min(xs)+max(xs))/2; cy=(min(ys)+max(ys))/2
# recenter camera
right=cam.matrix_world.to_3x3()@Vector((1,0,0)); up=cam.matrix_world.to_3x3()@Vector((0,1,0))
cam.location += right*cx + up*cy
ext_x=max(xs)-min(xs); ext_y=max(ys)-min(ys)
aspect=W/H
# ortho_scale is width
cam.data.ortho_scale=max(ext_x, ext_y*aspect)/FILL*0.90

def area(name, loc_dir, energy, color, sz):
    l=bpy.data.lights.new(name,'AREA'); l.energy=energy; l.color=color; l.size=sz*size
    ob=bpy.data.objects.new(name,l); sc.collection.objects.link(ob)
    ob.location=c+Vector(loc_dir).normalized()*size*3
    ob.rotation_euler=(c-ob.location).to_track_quat('-Z','Y').to_euler()
    return ob
# key: warm gold, front-left-high
area('key',(-1.2,-1.4,1.8),650*size*size,(1.0,0.78,0.45),1.6)
# fill: soft cool front-right
area('fill',(1.6,-1.2,0.6),160*size*size,(0.55,0.7,1.0),3.0)
# rim: cyan from behind
area('rim_l',(-1.0,1.6,1.0),700*size*size,(0.25,0.85,1.0),1.0)
area('rim_r',(1.3,1.4,0.8),500*size*size,(0.3,0.9,1.0),1.0)
area('under',(0.2,-1.5,-0.9),140*size*size,(0.55,0.75,1.0),2.5)

# background gradient via world
w=bpy.data.worlds.new('bg'); sc.world=w; w.use_nodes=True
nt=w.node_tree; bg=nt.nodes['Background']
tc=nt.nodes.new('ShaderNodeTexCoord'); sep=nt.nodes.new('ShaderNodeSeparateXYZ')
nt.links.new(tc.outputs['Window'],sep.inputs[0])
ramp=nt.nodes.new('ShaderNodeValToRGB')
ramp.color_ramp.elements[0].position=0.0; ramp.color_ramp.elements[0].color=(0.0015,0.003,0.010,1)
ramp.color_ramp.elements[1].position=1.0; ramp.color_ramp.elements[1].color=(0.012,0.026,0.070,1)
mid=ramp.color_ramp.elements.new(0.45); mid.color=(0.005,0.011,0.032,1)
nt.links.new(sep.outputs['Y'],ramp.inputs['Fac'])
# radial glow behind model
sub=nt.nodes.new('ShaderNodeVectorMath'); sub.operation='SUBTRACT'; sub.inputs[1].default_value=(0.5,0.52,0)
nt.links.new(tc.outputs['Window'],sub.inputs[0])
ln=nt.nodes.new('ShaderNodeVectorMath'); ln.operation='LENGTH'; nt.links.new(sub.outputs[0],ln.inputs[0])
mr=nt.nodes.new('ShaderNodeMapRange'); mr.inputs['From Min'].default_value=0.0; mr.inputs['From Max'].default_value=0.55
mr.inputs['To Min'].default_value=1.0; mr.inputs['To Max'].default_value=0.0
nt.links.new(ln.outputs['Value'],mr.inputs['Value'])
mix=nt.nodes.new('ShaderNodeMix'); mix.data_type='RGBA'
glow=nt.nodes.new('ShaderNodeMix'); 
nt.links.new(mr.outputs['Result'],mix.inputs['Factor'])
mix.inputs['A'].default_value=(0,0,0,1)
nt.links.new(ramp.outputs['Color'],mix.inputs['A'])
mix.inputs['B'].default_value=(0.012,0.045,0.095,1)
nt.links.new(mix.outputs['Result'],bg.inputs['Color'])
bg.inputs['Strength'].default_value=1.0

sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=96; sc.cycles.use_denoising=True
sc.cycles.max_bounces=6
sc.render.resolution_x=W; sc.render.resolution_y=H; sc.render.resolution_percentage=100
sc.render.film_transparent=False
sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGB'
sc.view_settings.view_transform='AgX'
try: sc.view_settings.look='AgX - Medium High Contrast'
except Exception: pass
sc.view_settings.exposure=0.0
sc.render.threads_mode='FIXED'; sc.render.threads=8
sc.render.filepath=OUT
bpy.ops.render.render(write_still=True)
print('OK',OUT,'dims',[round(v,2) for v in (mx-mn)])
