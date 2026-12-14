
# Corrige zonas de cobertura (vertex color R=Torso/G=Arms) e Shrink_Torso/Shrink_Arms dos 14 Avatares.
# Causa: clavícula (LeftShoulder/RightShoulder) inteira contava como BRAÇO -> peito superior/trapézio
# ficavam pele e não encolhiam sob o peitoral (Torso). Aqui a parte medial da clavícula vira Torso.
import bpy, sys, os, numpy as np, mathutils
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]
ref_path, out_dir, bodies = a[0], a[1], a[2:]
EXPORT=dict(use_selection=False,apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",bake_space_transform=False,object_types={"ARMATURE","MESH"},use_mesh_modifiers=False,mesh_smooth_type="FACE",add_leaf_bones=False,bake_anim=False,path_mode="AUTO",embed_textures=False,axis_forward="-Z",axis_up="Y")
def load(f):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; me=[o for o in bpy.data.objects if o.type=='MESH'][0]
    return arm, me
def world_basis(me):
    kb=me.data.shape_keys.key_blocks['Basis']
    M=np.array(me.matrix_world)
    co=np.array([d.co for d in kb.data]); h=np.c_[co,np.ones(len(co))]
    return (h@M.T)[:,:3]
def ref_tree(path):
    arm,me=load(path); V=world_basis(me)
    polys=[tuple(p.vertices) for p in me.data.polygons]
    return BVHTree.FromPolygons([tuple(v) for v in V], polys)
def smoothstep(e0,e1,x):
    t=np.clip((x-e0)/(e1-e0),0,1); return t*t*(3-2*t)
cache={}
for body in bodies:
    is_f=os.path.basename(body).startswith('Avatar_F')
    rp=ref_path.replace('_M01','_F01') if is_f else ref_path
    if rp not in cache: cache[rp]=ref_tree(rp)
    tree=cache[rp]
    arm,me=load(body); m=me.data; n=len(m.vertices)
    vg={g.index:g.name.split(':')[-1] for g in me.vertex_groups}
    W={}
    for v in m.vertices:
        for g in v.groups:
            W.setdefault(vg[g.group],np.zeros(n))[v.index]=g.weight
    z0=np.zeros(n); g_=lambda k:W.get(k,z0)
    w_spine=np.clip(g_('Spine')+g_('Spine1')+g_('Spine2'),0,1)
    w_sh=np.clip(g_('LeftShoulder')+g_('RightShoulder'),0,1)
    w_armb=np.clip(g_('LeftArm')+g_('LeftForeArm')+g_('RightArm')+g_('RightForeArm'),0,1)
    w_neck=g_('Neck')
    bp=lambda nm:(arm.matrix_world @ [b for b in arm.data.bones if b.name.split(':')[-1]==nm][0].head_local)
    armX=abs(bp('LeftArm').x); neckZ=bp('Neck').z
    V=world_basis(me)
    g=1.0-smoothstep(0.70*armX,0.92*armX,np.abs(V[:,0]))
    band=1.0-smoothstep(neckZ+0.005,neckZ+0.035,V[:,2])
    w_torso=np.clip(w_spine+w_sh*g+w_neck*band,0,1)
    w_arms=np.clip(w_sh*(1-g)+w_armb,0,1)
    old_arms=np.clip(w_sh+w_armb,0,1)
    # cores
    ca=m.color_attributes['Col']; L=len(m.loops)
    lv=np.empty(L,dtype=np.int32); m.loops.foreach_get('vertex_index',lv)
    col=np.empty(L*4,dtype=np.float32); ca.data.foreach_get('color',col); col=col.reshape(L,4)
    col[:,0]=w_torso[lv]; col[:,1]=w_arms[lv]
    ca.data.foreach_set('color',col.ravel())
    # normais (Basis)
    m.update(); nor=np.empty(n*3); m.vertices.foreach_get('normal',nor); nor=nor.reshape(n,3)
    R=np.array(me.matrix_world.to_3x3()); norw=nor@R.T; norw/=np.maximum(1e-9,np.linalg.norm(norw,axis=1))[:,None]
    # distância assinada ao corpo de referência (M01/F01), p/ todo corpo ficar abaixo do envelope das armaduras
    sref=np.zeros(n)
    for i in np.where(w_torso>0.02)[0]:
        loc,nn,_,_=tree.find_nearest(mathutils.Vector(V[i]))
        if loc is not None: sref[i]=(mathutils.Vector(V[i])-loc).dot(nn)
    depth=np.clip(sref+0.006,0.004,0.032)*np.minimum(1.0,w_torso)
    newV=V-norw*depth[:,None]
    Minv=np.array(me.matrix_world.inverted())
    kbs=m.shape_keys.key_blocks
    newLocal=(np.c_[newV,np.ones(n)]@Minv.T)[:,:3]
    basisL=np.array([d.co for d in kbs['Basis'].data])
    sel=w_torso>0.02
    tor=basisL.copy(); tor[sel]=newLocal[sel]
    kbs['Shrink_Torso'].data.foreach_set('co',tor.astype(np.float32).ravel())
    armsL=np.array([d.co for d in kbs['Shrink_Arms'].data])
    ratio=np.where(old_arms>0.05,np.clip(w_arms/np.maximum(old_arms,1e-6),0,1),0)
    armsN=basisL+(armsL-basisL)*ratio[:,None]
    kbs['Shrink_Arms'].data.foreach_set('co',armsN.astype(np.float32).ravel())
    m.update()
    out=os.path.join(out_dir,os.path.basename(body))
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=out,**EXPORT)
    print("BODYFIX %s torso>0.5=%d (antes %d) arms>0.5=%d (antes %d) depth med=%.1fmm max=%.1fmm"%(os.path.basename(body),(w_torso>0.5).sum(),(w_spine>0.5).sum(),(w_arms>0.5).sum(),(old_arms>0.5).sum(),1000*np.median(depth[sel]),1000*depth.max()))
