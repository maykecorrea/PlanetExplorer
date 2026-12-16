import bpy, sys, os, json, math
from mathutils import Vector
A='/var/tmp/tnb_work/src/Game/Assets/'
files=[l.strip() for l in open('/var/tmp/tnb_work/cat_files.txt') if l.strip()]
out={}
if os.path.exists('/var/tmp/tnb_work/cat_info.json'): out=json.load(open('/var/tmp/tnb_work/cat_info.json'))
for f in files:
    key=f.replace('/', '__').rsplit('.',1)[0]
    png='/var/tmp/tnb_work/cat_renders/'+key+'.png'
    if os.path.exists(png): continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try:
        bpy.ops.import_scene.fbx(filepath=A+f)
    except Exception as e:
        out[f]={'err':str(e)}; continue
    ms=[o for o in bpy.data.objects if o.type=='MESH']
    if not ms: out[f]={'err':'nomesh'}; continue
    pts=[o.matrix_world@Vector(c) for o in ms for c in o.bound_box]
    mn=Vector([min(p[i] for p in pts) for i in range(3)]); mx=Vector([max(p[i] for p in pts) for i in range(3)])
    c=(mn+mx)/2; d=mx-mn; size=max(d)
    tex=set(); mats=set()
    for o in ms:
        for s in o.material_slots:
            m=s.material
            if not m: continue
            mats.add(m.name)
            if m.use_nodes:
                for n in m.node_tree.nodes:
                    if n.type=='TEX_IMAGE' and n.image:
                        p=bpy.path.abspath(n.image.filepath)
                        if n.image.packed_file or os.path.exists(p): tex.add(n.image.name)
    out[f]={'dims':[round(v,2) for v in d],'meshes':len(ms),'verts':sum(len(o.data.vertices) for o in ms),'mats':len(mats),'tex':len(tex),'meshnames':[o.name for o in ms][:40]}
    sc=bpy.context.scene
    sc.render.engine='BLENDER_WORKBENCH'
    sc.display.shading.light='STUDIO'; sc.display.shading.color_type='TEXTURE'
    sc.display.shading.show_cavity=True
    sc.render.resolution_x=256; sc.render.resolution_y=256
    sc.display.render_aa='8'
    w=bpy.data.worlds.new('w'); sc.world=w; w.color=(0.25,0.27,0.3)
    cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam
    cam.data.type='ORTHO'; cam.data.ortho_scale=size*1.25; cam.data.clip_end=size*20+100; cam.data.clip_start=size*0.001
    dv=Vector((1,-1.2,0.75)).normalized()*size*4
    cam.location=c+dv; cam.rotation_euler=(-dv).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=png
    bpy.ops.render.render(write_still=True)
json.dump(out,open('/var/tmp/tnb_work/cat_info.json','w'),indent=0)
