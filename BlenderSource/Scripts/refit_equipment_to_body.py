
# Re-encaixe AAA generalizado de TODOS os slots skinned (_M/_F) no MasterSkeleton (DS-127).
# Uso: blender -b -P refit_equipment_to_body.py -- <dir_avatares> <out_dir> <peca.fbx> ...
# v4 (DS-137) ENTRADAS: rode SEMPRE a partir das malhas originais, nunca de uma saída já refitada (refit em cima de refit
#   acumula deformação): peitorais eq_* = b88f625e; botas/calças/luvas = 4f8ffbbe; elmos = saída atual (só borda/nuca).
#   O deslocamento é um campo VETORIAL suavizado (VS por slot) e o peitoral assenta em baixa frequência (EQ_LF).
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
EQ_LF=float(os.environ.get('EQ_LF','0.08'))
# v4 (DS-137): o VETOR de deslocamento (normal do corpo x módulo) é suavizado no espaço com este raio por slot.
# A normal do ponto mais próximo do corpo muda de direção entre vértices vizinhos (axila/ombro/dedos); sem isso os
# triângulos de poucos mm viravam do avesso (v3: 4-13% das faces dos peitorais e 3-9% das luvas) = casca em 'cacos'.
VS={'eq':EQ_LF*0.5,'luv':float(os.environ.get('LUV_VS','0.022')),'bot':0.025,'cal':0.03,'elm':0.0}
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
        if idx: out[i]=vals[idx].max(axis=0) if mode=='max' else (vals[idx].min(axis=0) if mode=='min' else vals[idx].mean(axis=0))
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
        if shrink:
            for k in shrink.split('+'):
                if k in kbs: co=co+np.array([d.co for d in kbs[k].data])-np.array([d.co for d in kbs['Basis'].data])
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
def body_rgb(b):
    L=len(b.data.loops); lv=np.empty(L,dtype=np.int32); b.data.loops.foreach_get('vertex_index',lv)
    col=np.empty(L*4,dtype=np.float32); b.data.color_attributes['Col'].data.foreach_get('color',col); col=col.reshape(L,4)
    c=np.zeros((len(b.data.vertices),4)); c[lv]=col; return c
def body_world(b,keys):
    kbs=b.data.shape_keys.key_blocks; base=np.array([d.co for d in kbs['Basis'].data]); co=base.copy()
    for k in keys:
        if k and k in kbs: co=co+np.array([d.co for d in kbs[k].data])-base
    M=np.array(b.matrix_world); V=(np.c_[co,np.ones(len(co))]@M.T)[:,:3]
    N=np.array([v.normal for v in b.data.vertices]); N=N@np.array(b.matrix_world.to_3x3()).T; N/=np.maximum(1e-9,np.linalg.norm(N,axis=1))[:,None]
    return V,N
def ray_hits(P,N,tree,maxd):
    h=np.zeros(len(P),bool)
    for i in range(len(P)):
        loc,_,_,_=tree.ray_cast(mathutils.Vector(P[i]+N[i]*0.002),mathutils.Vector(N[i]),maxd)
        h[i]=loc is not None
    return h
def deltoid_mask(rgb):
    R=rgb[:,0]; T=np.clip(2*R-1,0,1); return (T<0.05)&(np.clip(2*R,0,1)>0.5), T
def shoulder_cover(pm_V,pm_polys,body):
    D,_=deltoid_mask(body_rgb(body))
    if D.sum()<20: return 0.0
    Vb,Nb=body_world(body,[])
    t=BVHTree.FromPolygons([tuple(v) for v in pm_V],pm_polys)
    return float(ray_hits(Vb[D],Nb[D],t,0.07).mean())
def build_liner(V2,polys,body,keys,covers):
    # forro interno: em vez de mostrar a segunda pele por frestas entre placas (costas/peito/flancos), uma camada fina
    # do próprio material da peça 2mm acima do corpo, só DENTRO da área coberta pela peça (mapa cilíndrico ângulo x altura
    # com fechamento de 2 células: fecha frestas < ~8cm, não invade gola/cava/barra, nunca sobe no pescoço/trapézio).
    rgb=body_rgb(body); D,T=deltoid_mask(rgb)
    cand=(T>0.5)|(D if covers else np.zeros(len(T),bool))
    Vb,Nb=body_world(body,keys)
    cx=0.0; cy=float(np.median(Vb[cand,1])) if cand.any() else 0.0
    NA,DZ=48,0.015
    def cell(P):
        a=((np.arctan2(P[:,1]-cy,P[:,0]-cx)+np.pi)/(2*np.pi)*NA).astype(int)%NA
        return a,np.floor(P[:,2]/DZ).astype(int)
    ia,iz=cell(V2); z0=iz.min()-3; H=iz.max()-z0+4
    cov=np.zeros((NA,H),bool); cov[ia,iz-z0]=True
    def dil(m):
        o=m.copy(); o[:,1:]|=m[:,:-1]; o[:,:-1]|=m[:,1:]; o|=np.roll(m,1,0)|np.roll(m,-1,0); return o
    def ero(m):
        o=m.copy(); o[:,1:]&=m[:,:-1]; o[:,:-1]&=m[:,1:]; o&=np.roll(m,1,0)&np.roll(m,-1,0); return o
    cl=ero(ero(dil(dil(cov))))
    # nunca acima/abaixo do que a coluna da peça cobre (gola/barra abertas ficam abertas)
    for a in range(NA):
        zz=np.where(cov[a])[0]
        if len(zz)==0: cl[a]=False; continue
        cl[a,:zz.min()+1]=False; cl[a,zz.max()-1:]=False
    ba,bz=cell(Vb); bz=bz-z0; ok=(bz>=0)&(bz<H)
    sel=np.zeros(len(Vb),bool); sel[ok]=cl[ba[ok],bz[ok]]; sel&=cand
    fl=[tuple(p.vertices) for p in body.data.polygons if all(sel[list(p.vertices)])]
    if not fl: return None
    used=sorted(set(v for f in fl for v in f)); mp={v:k for k,v in enumerate(used)}
    P=Vb[used]+Nb[used]*0.002
    return P,[tuple(mp[v] for v in f) for f in fl],int(sel.sum())
for pf in pieces:
    base=os.path.basename(pf); slot=base.split('_')[0]; gender='F' if base.endswith('_F.fbx') else 'M'
    # peitoral: Shrink_Torso já leva TODOS os corpos para dentro do envelope do corpo 01 -> referência só o 01
    # (envelope de 7 corpos empurrava casca interna através da externa nas femininas = 'cacos')
    covers=False
    if slot=='eq':
        _,ref0=envelope(gender,SHRINK[slot],refonly=True)
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=ref0['path'])
        body0=[o for o in bpy.data.objects if o.type=='MESH'][0]
        bfs=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=pf)
        pm0=[o for o in bpy.data.objects if o not in bfs and o.type=='MESH'][0]
        V0=np.array([pm0.matrix_world@v.co for v in pm0.data.vertices]); P0=[tuple(p.vertices) for p in pm0.data.polygons]
        frac=shoulder_cover(V0,P0,body0); covers=frac>0.6
        print('SHOULDER %s %.2f %s'%(base,frac,'COVERS' if covers else 'open'))
    skey=SHRINK[slot]+('+Shrink_Shoulders' if covers else '') if SHRINK[slot] else None
    trees,ref=envelope(gender,skey,headonly=(slot=='elm'),refonly=(slot=='eq')); B=ref['bones']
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
        # v4 (DS-137): entrada = peitoral ORIGINAL (b88f625e, nunca uma saída já assentada). O assentamento é um campo de
        # BAIXA frequência (raio EQ_LF ~8cm, maior que qualquer placa): a casca inteira desliza junto, sem amassar relevo.
        # v3 usava média de 1.4-3.5cm por vértice sobre uma malha já assentada -> placas dobradas em 'cacos'.
        region=(V[:,2]>B['Hips'][2]-0.30)&(V[:,2]<B['Neck'][2]+0.09)
        d=np.where(region,np.clip(s0-0.008,0,0.022),0)
        d=spatial(V,tree,d,0.02,'min')  # min: casca externa nunca anda mais que a interna (espessura preservada)
        for _ in range(3): d=spatial(V,tree,d,EQ_LF,'mean')
        pull=d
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
        closed=('elmo' in base or 'mascara' in base)
        # nuca: a borda de trás da máscara ficava acima do _HeadClipY -> vazio visível. Estica a faixa inferior por azimute
        # até clip-4cm e depois aperta a borda local (não só o ponto mais baixo do rosto) contra o pescoço.
        clipz=1.455 if gender=='F' else 1.575
        cxy=V[:,:2].mean(0); ang=np.arctan2(V[:,1]-cxy[1],V[:,0]-cxy[0])
        bins=np.linspace(-np.pi,np.pi,25); hb=np.array([V[(ang>=bins[k])&(ang<bins[k+1]),2].min() if ((ang>=bins[k])&(ang<bins[k+1])).any() else V[:,2].min() for k in range(24)])
        hb=np.minimum(hb,np.roll(hb,1)*0+hb); bc=(bins[:-1]+bins[1:])/2
        hbs=(np.roll(hb,1)+2*hb+np.roll(hb,-1))/4
        h=np.interp(ang,np.r_[bc-2*np.pi,bc,bc+2*np.pi],np.r_[hbs,hbs,hbs])
        if closed:
            # F: nuca/laterais descem até a base do pescoço (protetor de nuca) -> cobre a nuca sem pele dos corpos de cachos (F01)
            backw=smoothstep(-0.6,0.4,np.sin(ang)) if gender=='F' else 0*ang
            dz=np.clip(h-(clipz-0.04-0.05*backw),0,0.12); band=1-smoothstep(h,h+0.11+0.04*backw,V[:,2])
            V=V.copy(); V[:,2]-=dz*band; h=h-dz
            s0f,N0f=signed_env(V,ftrees); s0,N0=signed_env(V,trees)
            print('ELMSTRETCH %s max=%.1fmm'%(base,1000*dz.max()))
        m=1-smoothstep(h+0.02,h+0.06,V[:,2])
        pull=m*np.clip(s0f-0.007,0,0.06); N0=np.where((m>0)[:,None],N0f,N0)
        if not closed: pull[:]=0
    if slot!='eq':
        pull=spatial(V,tree,pull,0.014,'mean')
        for _ in range(2): pull=spatial(V,tree,pull,0.035,'mean')
    D1=-N0*pull[:,None]
    if VS[slot]>0:
        for _ in range(2): D1=spatial(V,tree,D1,VS[slot],'mean')
    V1=V+D1
    # --- 2) push-out contra o envelope ---
    s1,N1=signed_env(V1,trees)
    cm=C_MIN[slot]
    push=np.clip(cm-s1,0,0.035)*(s1>-0.08)
    if slot=='elm': push[:]=0  # elmo: campo assinado da cabeça cortada no clip é instável -> não deformar (só aperta a borda)
    if slot=='eq':
        # peitoral: empurrão também em baixa frequência (o 'max' local de 1.2cm criava degraus entre placas vizinhas)
        push=spatial(V1,tree,push,0.03,'max')
        for _ in range(3): push=spatial(V1,tree,push,EQ_LF*0.75,'mean')
    else:
        push=spatial(V1,tree,push,0.012,'max')
        for _ in range(2): push=np.maximum(push*0.7,spatial(V1,tree,push,0.03,'mean'))
    D2=N1*push[:,None]
    if VS[slot]>0:
        for _ in range(2): D2=spatial(V1,tree,D2,VS[slot],'mean')
    V2=V1+D2
    s2,_=signed_env(V2,trees)
    # segunda passada para resíduos
    res=np.clip(cm-s2,0,0.035)*(s2>-0.08)
    if slot=='elm': res[:]=0
    if res.max()>0.0005:
        if slot=='eq': res=spatial(V2,tree,res,0.03,'max'); res=spatial(V2,tree,res,0.05,'mean'); res=spatial(V2,tree,res,0.05,'mean')
        else: res=spatial(V2,tree,res,0.012,'max'); res=spatial(V2,tree,res,0.02,'mean')
        _,N2=signed_env(V2,trees); D3=N2*res[:,None]*1.2
        if VS[slot]>0: D3=spatial(V2,tree,D3,VS[slot],'mean')
        V2=V2+D3; s2,_=signed_env(V2,trees)
    # métrica de amassado: desvio angular das normais de face (original -> refit); 'cacos' = p95 alto
    _F=[tuple(p.vertices)[:3] for p in me.polygons]; _F=np.array(_F)
    def _fn(P):
        nn=np.cross(P[_F[:,1]]-P[_F[:,0]],P[_F[:,2]]-P[_F[:,0]]); return nn/np.maximum(1e-12,np.linalg.norm(nn,axis=1))[:,None]
    _ang=np.degrees(np.arccos(np.clip((_fn(V)*_fn(V2)).sum(1),-1,1)))
    print('DISTORT %-36s p50=%.1f p95=%.1f p99=%.1f deg'%(base,np.percentile(_ang,50),np.percentile(_ang,95),np.percentile(_ang,99)))
    me.vertices.foreach_set('co',((np.c_[V2,np.ones(n)]@PMi.T)[:,:3]).astype(np.float32).ravel()); me.update()
    if slot=='eq' and not os.environ.get('NOLINER'):
        body=[o for o in bpy.data.objects if o.type=='MESH' and o!=pm][0]
        lin=build_liner(V2,[tuple(p.vertices) for p in me.polygons],body,skey.split('+'),covers)
        if lin is not None:
            LP,LF,nh=lin
            it=BVHTree.FromPolygons([tuple(v) for v in V2],[tuple(p.vertices) for p in me.polygons])
            bm=bmesh.new(); bm.from_mesh(me); uvl=bm.loops.layers.uv.active; bm.faces.ensure_lookup_table()
            nv=[]
            for p in LP: nv.append(bm.verts.new(tuple((PMi@np.r_[p,1])[:3])))
            # UV/material do ponto mais próximo da casca (textura contínua por dentro)
            near=[]
            for p in LP:
                loc,_,fi,_=it.find_nearest(mathutils.Vector(p)); f=bm.faces[fi]
                best=min(f.loops,key=lambda l:(PM@np.r_[np.array(l.vert.co),1])[:3].__sub__(np.array(loc)).dot((PM@np.r_[np.array(l.vert.co),1])[:3]-np.array(loc)))
                near.append((tuple(best[uvl].uv) if uvl else (0,0),f.material_index))
            for fv in LF:
                try: nf=bm.faces.new([nv[k] for k in fv])
                except ValueError: continue
                nf.material_index=max(set(near[k][1] for k in fv),key=[near[k][1] for k in fv].count); nf.smooth=False
                if uvl:
                    for l,k in zip(nf.loops,fv): l[uvl].uv=near[k][0]
            bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()
            V2=np.r_[V2,LP]; n=len(me.vertices); tree=kd(V2)
            print('LINER %s holes=%d verts=%d faces=%d'%(base,nh,len(LP),len(LF)))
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
        # v4 (DS-137): ombreira segue a CLAVÍCULA; só a ponta lateral (além do ombro) recebe parte do braço.
        # Com o peso cru do braço (v3) a ombreira descia junto com o úmero no idle e se dobrava sobre o tronco ('cacos').
        armX=abs(B['LeftArm'][0]); ax=np.abs(V2[:,0])
        armMul=smoothstep(0.80*armX,1.02*armX,ax)*0.85
        for side in ('Left','Right'):
            ia=ks.index(side+'Arm'); ish=ks.index(side+'Shoulder')
            mv=W[:,ia]*(1-armMul); W[:,ia]-=mv; W[:,ish]+=mv
        for side,sgn in (('Left',1),('Right',-1)):
            wrong=(V2[:,0]*sgn)<-0.01
            for k in (side+'Arm',side+'Shoulder'):
                j=ks.index(k); W[wrong,ks.index('Spine2')]+=W[wrong,j]; W[wrong,j]=0
            j=ks.index(side+'UpLeg'); W[wrong,ks.index('Hips')]+=W[wrong,j]; W[wrong,j]=0
        # cascas interna/externa com o mesmo peso; ilhas minúsculas (<5cm: rebites/gemas) rígidas
        W=spatial(V2,tree,W,0.03,'mean')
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
            if np.linalg.norm(np.ptp(V2[idx],axis=0))<0.10: W[idx]=W[idx].mean(0)  # placas de até 10cm rígidas (v4)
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
