
# Re-encaixe AAA dos peitorais (slot Armor) _M/_F no MasterSkeleton:
# 1) assenta a casca no tronco (folga alvo ~9mm do corpo de referência, preservando espessura/relevo via campo espacial min+suave);
# 2) remove interpenetração (push-out >=6mm);
# 3) repesa: transfere pesos do corpo (Spine*/Clavícula/Braço) -> ombreiras acompanham o braço, placas pequenas ficam rígidas.
import bpy, sys, os, numpy as np, mathutils, bmesh
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
a=sys.argv[sys.argv.index('--')+1:]
ref_m, out_dir, pieces = a[0], a[1], a[2:]
C_TARGET=0.006; C_MIN=0.006
def smoothstep(e0,e1,x):
    t=np.clip((x-e0)/(e1-e0),0,1); return t*t*(3-2*t)
def kd(P):
    t=KDTree(len(P))
    for i,p in enumerate(P): t.insert(mathutils.Vector(p),i)
    t.balance(); return t
def spatial(P,tree,vals,r,mode):
    out=vals.copy()
    for i,p in enumerate(P):
        idx=[j for (_,j,_) in tree.find_range(mathutils.Vector(p),r)]
        if not idx: continue
        out[i]=vals[idx].min(axis=0) if mode=='min' else vals[idx].mean(axis=0)
    return out
for pf in pieces:
    is_f=os.path.basename(pf).endswith('_F.fbx')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=ref_m.replace('_M01','_F01') if is_f else ref_m)
    barm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; body=[o for o in bpy.data.objects if o.type=='MESH'][0]
    kb=body.data.shape_keys.key_blocks['Basis']; BM=np.array(body.matrix_world)
    BV=(np.c_[np.array([d.co for d in kb.data]),np.ones(len(kb.data))]@BM.T)[:,:3]
    btree=BVHTree.FromPolygons([tuple(v) for v in BV],[tuple(p.vertices) for p in body.data.polygons])
    bp=lambda nm:(barm.matrix_world @ [b for b in barm.data.bones if b.name.split(':')[-1]==nm][0].head_local)
    armX=abs(bp('LeftArm').x); hipsZ=bp('Hips').z; neckZ=bp('Neck').z
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=pf)
    new=[o for o in bpy.data.objects if o not in before]
    parm=[o for o in new if o.type=='ARMATURE'][0]; pm=[o for o in new if o.type=='MESH'][0]
    me=pm.data; n=len(me.vertices)
    PM=np.array(pm.matrix_world); PMi=np.linalg.inv(PM)
    L=np.array([v.co for v in me.vertices]); V=(np.c_[L,np.ones(n)]@PM.T)[:,:3]
    def signed(V):
        s=np.zeros(n); N=np.zeros((n,3))
        for i in range(n):
            loc,nn,_,_=btree.find_nearest(mathutils.Vector(V[i]))
            s[i]=(mathutils.Vector(V[i])-loc).dot(nn); N[i]=nn
        return s,N
    s0,N=signed(V)
    tree=kd(V)
    # 1) assentar: campo d = min espacial (2.5cm) de (s - alvo), suavizado (4cm x2), limitado
    region=(V[:,2]>hipsZ-0.30)&(V[:,2]<neckZ+0.09)
    d=np.where(region,np.clip(s0-C_TARGET,0,0.022),0.0)
    d=spatial(V,tree,d,0.014,'min')
    for _ in range(2): d=spatial(V,tree,d,0.04,'mean')
    V1=V-N*d[:,None]
    # 2) push-out contra interpenetração
    s1,N1=signed(V1)
    push=np.clip(C_MIN-s1,0,0.03)*(s1>-0.06)
    push=spatial(V1,tree,push,0.02,'max_') if False else push
    for _ in range(2): push=np.maximum(push*0.6, spatial(V1,tree,push,0.03,'mean'))
    V2=V1+N1*push[:,None]
    s2,_=signed(V2)
    # 3) pesos: transferência do corpo (nearest face interp), whitelist e regras
    for g in list(pm.vertex_groups): pm.vertex_groups.remove(g)
    for g in body.vertex_groups: pm.vertex_groups.new(name=g.name)
    me.vertices.foreach_set('co',((np.c_[V2,np.ones(n)]@PMi.T)[:,:3]).astype(np.float32).ravel()); me.update()
    # alinhar mundo do corpo e da peça p/ a transferência (mesma matriz de mundo das duas)
    bpy.context.view_layer.objects.active=pm
    for o in bpy.data.objects: o.select_set(o==pm)
    for mod in list(pm.modifiers): pm.modifiers.remove(mod)
    dt=pm.modifiers.new('WT','DATA_TRANSFER'); dt.object=body; dt.use_vert_data=True
    dt.data_types_verts={'VGROUP_WEIGHTS'}; dt.vert_mapping='POLYINTERP_NEAREST'
    dt.use_object_transform=True
    bpy.ops.object.datalayout_transfer(modifier=dt.name); bpy.ops.object.modifier_apply(modifier=dt.name)
    names=[g.name for g in pm.vertex_groups]; short=[x.split(':')[-1] for x in names]
    Wt=np.zeros((n,len(names)))
    for v in me.vertices:
        for g in v.groups: Wt[v.index,g.group]=g.weight
    allowed=['Hips','Spine','Spine1','Spine2','LeftShoulder','RightShoulder','LeftArm','RightArm','LeftUpLeg','RightUpLeg']
    keep=[short.index(k) for k in allowed if k in short]
    W=Wt[:,keep]; ks=[short[i] for i in keep]; col=lambda k:ks.index(k)
    # tudo que não está na whitelist (Neck/Head/ForeArm...) volta pro Spine2/braço mais próximo
    lost=np.clip(1-W.sum(1),0,1)
    W[:,col('Spine2')]+=lost
    ax=np.abs(V2[:,0])
    armMul=smoothstep(0.80*armX,1.02*armX,ax)*0.85
    for side,sgn in (('Left',1),('Right',-1)):
        ia=col(side+'Arm'); ish=col(side+'Shoulder')
        moved=W[:,ia]*(1-armMul); W[:,ia]-=moved; W[:,ish]+=moved
        wrong=(V2[:,0]*sgn)< -0.01
        for k in (side+'Arm',side+'Shoulder',side+'UpLeg'):
            j=col(k); W[wrong,col('Spine2') if 'UpLeg' not in k else col('Hips')]+=W[wrong,j]; W[wrong,j]=0
    # ilhas pequenas (placas/rebites) ficam rígidas; resto suavizado no espaço (cascas interna/externa iguais)
    bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
    comp=-np.ones(n,dtype=int); c=0
    for v0 in bm.verts:
        if comp[v0.index]>=0: continue
        st=[v0]; comp[v0.index]=c
        while st:
            v=st.pop()
            for e in v.link_edges:
                o=e.other_vert(v)
                if comp[o.index]<0: comp[o.index]=c; st.append(o)
        c+=1
    bm.free()
    W=spatial(V2,tree,W,0.03,'mean')
    rigid=0
    for ci in range(c):
        idx=np.where(comp==ci)[0]; P=V2[idx]
        if np.linalg.norm(P.max(0)-P.min(0))<0.10:
            W[idx]=W[idx].mean(0); rigid+=1
    # limita 4 influências e normaliza
    order=np.argsort(-W,axis=1)
    for i in range(n): W[i,order[i,4:]]=0
    W[W<0.01]=0; W/=np.maximum(1e-9,W.sum(1))[:,None]
    for g in list(pm.vertex_groups): pm.vertex_groups.remove(g)
    for j,k in enumerate(ks):
        nm=[x for x in names if x.split(':')[-1]==k][0]
        vgp=pm.vertex_groups.new(name=nm)
        for i in np.where(W[:,j]>0)[0]: vgp.add([int(i)],float(W[i,j]),'REPLACE')
    mod=pm.modifiers.new('Armature','ARMATURE'); mod.object=parm
    orig_mesh_name=os.path.splitext(os.path.basename(pf))[0]
    bpy.data.objects.remove(body); bpy.data.objects.remove(barm)
    parm.name='Armature'; parm.data.name='Armature'; pm.name=orig_mesh_name
    for o in bpy.data.objects: o.select_set(o in (pm,parm))
    bpy.context.view_layer.objects.active=parm
    out=os.path.join(out_dir,os.path.basename(pf))
    bpy.ops.export_scene.fbx(filepath=out,use_selection=True,apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",bake_space_transform=False,object_types={"ARMATURE","MESH"},use_mesh_modifiers=False,mesh_smooth_type="FACE",add_leaf_bones=False,bake_anim=False,path_mode="AUTO",embed_textures=False,axis_forward="-Z",axis_up="Y")
    def st(s): return "in=%.1f%% p10=%.1f med=%.1f"%(100*np.mean(s<0),1000*np.percentile(s,10),1000*np.median(s))
    print("ARMORFIX %-28s antes[%s] depois[%s] assentou med=%.1fmm pushed=%d ilhas=%d rigidas=%d"%(os.path.basename(pf),st(s0),st(s2),1000*np.median(d[region]),int((push>0.0005).sum()),c,rigid))
