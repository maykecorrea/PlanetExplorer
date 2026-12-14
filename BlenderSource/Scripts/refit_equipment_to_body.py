
# Re-encaixe AAA generalizado de TODOS os slots skinned (_M/_F) no MasterSkeleton (DS-127).
# Uso: blender -b -P refit_equipment_to_body.py -- <dir_avatares> <out_dir> <peca.fbx> ...
# Por peça:
#  1) envelope = TODOS os 7 corpos do gênero com o Shrink_* do slot aplicado (como o jogo faz);
#  2) push-out: nenhuma parte da casca fica a menos de C_MIN do envelope (campo espacial suave -> preserva relevo/espessura);
#  3) assentar (pull-in) só onde a peça flutua: peitoral inteiro (alvo 8mm do envelope), boca da luva, cano da bota, cós da calça;
#  4) pesos: peitoral recebe os pesos do corpo (transferência POLYINTERP) -> ombreiras seguem clavícula+deltoide sem "abrir";
#     demais slots mantêm os pesos originais (já seguem os ossos certos); elmo continua 100% Head.
import bpy, sys, os, glob, numpy as np, mathutils, bmesh
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
a=sys.argv[sys.argv.index('--')+1:]
av_dir, out_dir, pieces = a[0], a[1], a[2:]
SHRINK={'eq':'Shrink_Torso','cal':'Shrink_Legs','bot':'Shrink_Feet','luv':'Shrink_Hands','elm':None}
C_MIN={'eq':0.007,'cal':0.006,'bot':0.006,'luv':0.005,'elm':0.006}
EXPORT=dict(use_selection=True,apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",bake_space_transform=False,object_types={"ARMATURE","MESH"},use_mesh_modifiers=False,mesh_smooth_type="FACE",add_leaf_bones=False,bake_anim=False,path_mode="AUTO",embed_textures=False,axis_forward="-Z",axis_up="Y")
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
        if idx: out[i]=vals[idx].max(axis=0) if mode=='max' else vals[idx].mean(axis=0)
    return out
env_cache={}
def envelope(gender,shrink,headonly=False,refonly=False):
    key=(gender,shrink,headonly,refonly)
    if key in env_cache: return env_cache[key]
    trees=[]; ref=None
    for f in sorted(glob.glob(os.path.join(av_dir,'Avatar_%s0*.fbx'%gender))):
        if refonly and not f.endswith('01.fbx'): continue
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f)
        arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; b=[o for o in bpy.data.objects if o.type=='MESH'][0]
        kbs=b.data.shape_keys.key_blocks; co=np.array([d.co for d in kbs['Basis'].data])
        if shrink: co=np.array([d.co for d in kbs[shrink].data])
        M=np.array(b.matrix_world); V=(np.c_[co,np.ones(len(co))]@M.T)[:,:3]
        L=len(b.data.loops); lv=np.empty(L,dtype=np.int32); b.data.loops.foreach_get('vertex_index',lv)
        col=np.empty(L*4,dtype=np.float32); b.data.color_attributes['Col'].data.foreach_get('color',col); col=col.reshape(L,4)
        al=np.zeros(len(V)); al[lv]=col[:,3]
        hair=(np.abs(al-0.35)<0.14) if headonly else np.zeros(len(V),bool)
        if headonly:  # elmo fechado: só mandíbula/rosto/pescoço que ficam abaixo do _HeadClipY (o resto é descartado no shader)
            nz=(arm.matrix_world@[bb for bb in arm.data.bones if bb.name.endswith('Neck')][0].head_local).z
            clip=1.455 if '_F0' in f else 1.575   # = _HeadClipY do PD_ModularBodyPBR (assembler)
            hair|=(V[:,2]<nz-0.03)|(V[:,2]>=clip)
        polys=[tuple(p.vertices) for p in b.data.polygons if not any(hair[list(p.vertices)])]
        trees.append(BVHTree.FromPolygons([tuple(v) for v in V],polys))
        if f.endswith('01.fbx'):
            bones={bb.name.split(':')[-1]:np.array(arm.matrix_world@bb.head_local) for bb in arm.data.bones}
            ref=dict(path=f,bones=bones)
    env_cache[key]=(trees,ref); return trees,ref
def signed_env(V,trees):
    n=len(V); s=np.full(n,1e9); N=np.zeros((n,3))
    for t in trees:
        for i in range(n):
            loc,nn,_,_=t.find_nearest(mathutils.Vector(V[i]),0.25)
            if loc is None: continue
            d=(mathutils.Vector(V[i])-loc).dot(nn)
            if d<s[i]: s[i]=d; N[i]=nn
    s[s>1e8]=1.0
    return s,N
for pf in pieces:
    base=os.path.basename(pf); slot=base.split('_')[0]; gender='F' if base.endswith('_F.fbx') else 'M'
    # peitoral: Shrink_Torso já leva TODOS os corpos para dentro do envelope do corpo 01 -> referência só o 01
    # (envelope de 7 corpos empurrava casca interna através da externa nas femininas = 'cacos')
    trees,ref=envelope(gender,SHRINK[slot],headonly=(slot=='elm'),refonly=(slot=='eq')); B=ref['bones']
    ftrees=envelope(gender,None)[0] if slot=='elm' else trees
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if slot=='eq': bpy.ops.import_scene.fbx(filepath=ref['path'])
    before=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=pf)
    new=[o for o in bpy.data.objects if o not in before]
    parm=[o for o in new if o.type=='ARMATURE'][0]; pm=[o for o in new if o.type=='MESH'][0]
    me=pm.data; n=len(me.vertices)
    PM=np.array(pm.matrix_world); PMi=np.linalg.inv(PM)
    V=(np.c_[np.array([v.co for v in me.vertices]),np.ones(n)]@PM.T)[:,:3]
    tree=kd(V)
    s0,N0=signed_env(V,trees)
    if slot=='elm': s0f,N0f=signed_env(V,ftrees)
    # --- 3) assentar onde flutua ---
    pull=np.zeros(n)
    if slot=='eq':
        region=(V[:,2]>B['Hips'][2]-0.30)&(V[:,2]<B['Neck'][2]+0.09)
        pull=np.where(region,np.clip(s0-0.008,0,0.022),0)
    elif slot=='luv':
        # boca da luva: 6cm mais próximos do cotovelo, ao longo do antebraço
        for side in ('Left','Right'):
            h=B[side+'Hand']; f=B[side+'ForeArm']; ax=(h-f)/np.linalg.norm(h-f)
            t=(V-h)@ax
            m=smoothstep(-0.10,-0.04,-t)*((V[:,0]*np.sign(h[0]))>0)
            pull=np.maximum(pull,m*np.clip(s0-0.009,0,0.02))
    elif slot=='bot':
        top=V[:,2].max(); m=smoothstep(top-0.07,top-0.02,V[:,2])
        pull=m*np.clip(s0-0.009,0,0.02)
    elif slot=='cal':
        top=V[:,2].max(); m=smoothstep(top-0.07,top-0.02,V[:,2])
        pull=m*np.clip(s0-0.009,0,0.02)
    elif slot=='elm':
        # borda do pescoço do elmo fechado: aperta até 7mm do pescoço (sem fresta mostrando o vazio do HideHead)
        bot=V[:,2].min(); m=1-smoothstep(bot+0.02,bot+0.06,V[:,2])
        pull=m*np.clip(s0f-0.007,0,0.06); N0=np.where((m>0)[:,None],N0f,N0)
        if not ('elmo' in base or 'mascara' in base): pull[:]=0
    pull=spatial(V,tree,pull,0.014,'mean')
    for _ in range(2): pull=spatial(V,tree,pull,0.035,'mean')
    V1=V-N0*pull[:,None]
    # --- 2) push-out contra o envelope ---
    s1,N1=signed_env(V1,trees)
    cm=C_MIN[slot]
    push=np.clip(cm-s1,0,0.035)*(s1>-0.08)
    if slot=='elm': push[:]=0  # elmo: campo assinado da cabeça cortada no clip é instável -> não deformar (só aperta a borda)
    push=spatial(V1,tree,push,0.012,'max')
    for _ in range(2): push=np.maximum(push*0.7,spatial(V1,tree,push,0.03,'mean'))
    V2=V1+N1*push[:,None]
    s2,_=signed_env(V2,trees)
    # segunda passada para resíduos
    res=np.clip(cm-s2,0,0.035)*(s2>-0.08)
    if slot=='elm': res[:]=0
    if res.max()>0.0005:
        res=spatial(V2,tree,res,0.012,'max'); res=spatial(V2,tree,res,0.02,'mean')
        _,N2=signed_env(V2,trees); V2=V2+N2*res[:,None]*1.2; s2,_=signed_env(V2,trees)
    me.vertices.foreach_set('co',((np.c_[V2,np.ones(n)]@PMi.T)[:,:3]).astype(np.float32).ravel()); me.update()
    # --- 4) pesos do peitoral ---
    if slot=='eq':
        body=[o for o in bpy.data.objects if o.type=='MESH' and o!=pm][0]; barm=[o for o in bpy.data.objects if o.type=='ARMATURE' and o!=parm][0]
        for g in list(pm.vertex_groups): pm.vertex_groups.remove(g)
        for g in body.vertex_groups: pm.vertex_groups.new(name=g.name)
        bpy.context.view_layer.objects.active=pm
        for o in bpy.data.objects: o.select_set(o==pm)
        for mod in list(pm.modifiers): pm.modifiers.remove(mod)
        dt=pm.modifiers.new('WT','DATA_TRANSFER'); dt.object=body; dt.use_vert_data=True
        dt.data_types_verts={'VGROUP_WEIGHTS'}; dt.vert_mapping='POLYINTERP_NEAREST'; dt.use_object_transform=True
        bpy.ops.object.datalayout_transfer(modifier=dt.name); bpy.ops.object.modifier_apply(modifier=dt.name)
        names=[g.name for g in pm.vertex_groups]; short=[x.split(':')[-1] for x in names]
        Wt=np.zeros((n,len(names)))
        for v in me.vertices:
            for g in v.groups: Wt[v.index,g.group]=g.weight
        allowed=['Hips','Spine','Spine1','Spine2','LeftShoulder','RightShoulder','LeftArm','RightArm','LeftUpLeg','RightUpLeg']
        remap={'Neck':'Spine2','Head':'Spine2','LeftForeArm':'LeftArm','RightForeArm':'RightArm','LeftLeg':'LeftUpLeg','RightLeg':'RightUpLeg'}
        ks=[k for k in allowed if k in short]; W=np.zeros((n,len(ks)))
        for j,k in enumerate(short):
            t=k if k in ks else remap.get(k)
            if t in ks: W[:,ks.index(t)]+=Wt[:,j]
        lost=np.clip(1-W.sum(1),0,1); W[:,ks.index('Spine2')]+=lost
        for side,sgn in (('Left',1),('Right',-1)):
            wrong=(V2[:,0]*sgn)<-0.01
            for k in (side+'Arm',side+'Shoulder'):
                j=ks.index(k); W[wrong,ks.index('Spine2')]+=W[wrong,j]; W[wrong,j]=0
            j=ks.index(side+'UpLeg'); W[wrong,ks.index('Hips')]+=W[wrong,j]; W[wrong,j]=0
        # cascas interna/externa com o mesmo peso; ilhas minúsculas (<5cm: rebites/gemas) rígidas
        W=spatial(V2,tree,W,0.022,'mean')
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
        for ci in range(c):
            idx=np.where(comp==ci)[0]
            if np.linalg.norm(np.ptp(V2[idx],axis=0))<0.05: W[idx]=W[idx].mean(0)
        order=np.argsort(-W,axis=1)
        for i in range(n): W[i,order[i,4:]]=0
        W[W<0.01]=0; W/=np.maximum(1e-9,W.sum(1))[:,None]
        for g in list(pm.vertex_groups): pm.vertex_groups.remove(g)
        for j,k in enumerate(ks):
            nm=[x for x in names if x.split(':')[-1]==k][0]; vgp=pm.vertex_groups.new(name=nm)
            for i in np.where(W[:,j]>0)[0]: vgp.add([int(i)],float(W[i,j]),'REPLACE')
        mod=pm.modifiers.new('Armature','ARMATURE'); mod.object=parm
        bpy.data.objects.remove(body); bpy.data.objects.remove(barm)
    parm.name='Armature'; parm.data.name='Armature'; pm.name=os.path.splitext(base)[0]
    for o in bpy.data.objects: o.select_set(o in (pm,parm))
    bpy.context.view_layer.objects.active=parm
    bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir,base),**EXPORT)
    st=lambda s:"in=%.1f%% min=%.1f p10=%.1f med=%.1f"%(100*np.mean(s<0),1000*s.min(),1000*np.percentile(s,10),1000*np.median(s))
    print("REFIT %-36s antes[%s] depois[%s] pull_med=%.1fmm pushed=%d"%(base,st(s0),st(s2),1000*np.median(pull[pull>0]) if (pull>0).any() else 0,int((push>0.0005).sum())))
