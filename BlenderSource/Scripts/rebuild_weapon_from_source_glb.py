# Rebuild a weapon FBX from its original Rodin GLB: auto-align to the current FBX, decimate, bake albedo/normal/emissive.
# usage: blender -b -P rebuild_weapon_from_source_glb.py -- <current.fbx> <dir with base_basic_pbr.glb [+texture_emissive.png]> <outdir> [tris]
# env: SHADED=1 use base_basic_shaded.glb; DIFF=<png> override albedo source; BAKE=<px>

import bpy, bmesh, sys, os, math, itertools, numpy as np
from mathutils import Matrix, Vector

def nn(q,p):
    out=np.empty(len(q))
    for i in range(0,len(q),1500):
        d=((q[i:i+1500,None,:]-p[None,:,:])**2).sum(2); out[i:i+1500]=np.sqrt(d.min(1))
    return out
a=sys.argv[sys.argv.index('--')+1:]
ref_fbx, srcdir, outdir = a[0], a[1], a[2]
TARGET=int(a[3]) if len(a)>3 else 20000
BAKE=int(os.environ.get('BAKE','1024'))
name=os.path.splitext(os.path.basename(ref_fbx))[0]
os.makedirs(outdir, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=ref_fbx)
ref=[o for o in bpy.context.scene.objects if o.type=='MESH'][0]
for x in list(bpy.context.scene.objects):
    if x!=ref: bpy.data.objects.remove(x, do_unlink=True)
ref_name=ref.name; ref_mesh=ref.data.name
ref_mat=ref.data.materials[0].name if ref.data.materials and ref.data.materials[0] else name+'_Mat'
RW=np.array([ (ref.matrix_world @ v.co)[:] for v in ref.data.vertices])
glb=os.path.join(srcdir,'base_basic_pbr.glb')
if not os.path.exists(glb) or os.environ.get('SHADED'): glb=os.path.join(srcdir,'base_basic_shaded.glb')
bpy.ops.import_scene.gltf(filepath=glb)
hi=[o for o in bpy.context.scene.objects if o.type=='MESH' and o!=ref][0]
for x in list(bpy.context.scene.objects):
    if x not in (ref,hi): bpy.data.objects.remove(x, do_unlink=True)
hi.data.transform(hi.matrix_world); hi.matrix_world=Matrix.Identity(4)
HW=np.array([v.co[:] for v in hi.data.vertices])
print('HI verts',len(HW),'tris',len(hi.data.polygons))
rng=np.random.default_rng(0)
rs=RW[rng.choice(len(RW),min(3000,len(RW)),replace=False)]
hs0=HW[rng.choice(len(HW),min(3000,len(HW)),replace=False)]
rmin,rmax=RW.min(0),RW.max(0); rc=(rmin+rmax)/2; rd=rmax-rmin
best=None
for perm in itertools.permutations(range(3)):
    for signs in itertools.product([1,-1],repeat=3):
        M=np.zeros((3,3))
        for i in range(3): M[i,perm[i]]=signs[i]
        if np.linalg.det(M)<0 and not os.environ.get('MIRROR'): continue
        H=HW@M.T; hmin,hmax=H.min(0),H.max(0); hc=(hmin+hmax)/2; hd=hmax-hmin
        s=rd.max()/hd.max()
        hs=(hs0@M.T-hc)*s+rc
        d1=nn(hs,rs); d2=nn(rs,hs)
        sc=d1.mean()+d2.mean()
        if best is None or sc<best[0]: best=(sc,M,s,hc)
sc,M,s,hc=best
print('ALIGN score',sc/rd.max(),'scale',s)
T=np.eye(4); T[:3,:3]=M*s; T[:3,3]=rc-s*hc
hi.data.transform(Matrix(T.tolist()))
# fix normals after potential flip
lo=hi.copy(); lo.data=hi.data.copy(); lo.name='LO'; bpy.context.scene.collection.objects.link(lo)
def act(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
act(lo)
bm=bmesh.new(); bm.from_mesh(lo.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=rd.max()*1e-6)
bm.to_mesh(lo.data); bm.free()
nt=len(lo.data.polygons)
d=lo.modifiers.new('d','DECIMATE'); d.ratio=min(1.0,TARGET/nt); d.use_collapse_triangulate=True
bpy.ops.object.modifier_apply(modifier='d')
try: bpy.ops.object.shade_smooth_by_angle(angle=math.radians(45))
except Exception: bpy.ops.object.shade_smooth()
print('LO tris',len(lo.data.polygons))
# textures
sc_=bpy.context.scene; sc_.render.engine='CYCLES'; sc_.cycles.device='CPU'; sc_.cycles.samples=1
bk=sc_.render.bake; bk.use_selected_to_active=True; bk.cage_extrusion=rd.max()*0.004; bk.max_ray_distance=rd.max()*0.02; bk.margin=8
himat=hi.data.materials[0]
nodes=himat.node_tree.nodes; bsdf=[n for n in nodes if n.type=='BSDF_PRINCIPLED'][0]
def img_of(inp):
    l=bsdf.inputs[inp].links
    if not l: return None
    n=l[0].from_node
    while n.type!='TEX_IMAGE' and n.inputs and n.inputs[0].links: n=n.inputs[0].links[0].from_node
    return n.image if n.type=='TEX_IMAGE' else None
diff=img_of('Base Color')
if os.environ.get('DIFF'): diff=bpy.data.images.load(os.environ['DIFF'])
emis_path=os.path.join(srcdir,'texture_emissive.png')
lomat=bpy.data.materials.new(ref_mat); lomat.use_nodes=True
lo.data.materials.clear(); lo.data.materials.append(lomat)
tn=lomat.node_tree.nodes.new('ShaderNodeTexImage'); lomat.node_tree.nodes.active=tn
def emit_from(img):
    mt=bpy.data.materials.new('E'); mt.use_nodes=True; t=mt.node_tree
    for n in list(t.nodes): t.nodes.remove(n)
    o=t.nodes.new('ShaderNodeOutputMaterial'); e=t.nodes.new('ShaderNodeEmission'); tx=t.nodes.new('ShaderNodeTexImage'); tx.image=img
    t.links.new(tx.outputs[0],e.inputs[0]); t.links.new(e.outputs[0],o.inputs[0]); return mt
jobs=[('normal',None)]
if diff: jobs.insert(0,('albedo',diff))
if os.path.exists(emis_path): jobs.append(('emissive',bpy.data.images.load(emis_path)))
for k,img in jobs:
    out=bpy.data.images.new(name+'_'+k,BAKE,BAKE,alpha=False,float_buffer=(k=='normal'))
    if k=='normal': out.colorspace_settings.name='Non-Color'
    tn.image=out
    act(lo); hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active=lo
    if k=='normal':
        hi.data.materials.clear(); hi.data.materials.append(himat)
        bk.normal_space='TANGENT'; bpy.ops.object.bake(type='NORMAL')
    else:
        hi.data.materials.clear(); hi.data.materials.append(emit_from(img))
        bpy.ops.object.bake(type='EMIT')
    p=os.path.join(outdir,name+'_'+k+'.png')
    out.filepath_raw=p; out.file_format='PNG'
    if k=='normal': out.save_render(filepath=p)
    else: out.save()
    print('BAKED',k)
tn.image=None
bpy.data.objects.remove(hi, do_unlink=True)
# put lo mesh into ref object space
lo.data.transform(ref.matrix_world.inverted())
old=ref.data; ref.data=lo.data; ref.data.name=ref_mesh
bpy.data.objects.remove(lo, do_unlink=True)
ref.name=ref_name
act(ref)
bpy.ops.export_scene.fbx(filepath=os.path.join(outdir,name+'.fbx'), use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False, add_leaf_bones=False, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False)
print('EXPORTED',name)
