
# Zonas de cobertura + skin dos 14 Avatares para TODOS os slots (DS-127 v3; parte do fix_avatar_torso_coverage_zones.py original).
# Vertex color:
#   R = 0.5*max(D, s(T)) + 0.5*T   (T = tronco, D = capa do deltoide). O shader decodifica:
#        peça SEM ombreira  -> tronco = sat(2R-1)  (deltoide continua pele)
#        peça COM ombreira  -> tronco = sat(2R)    (deltoide vira segunda pele sob a ombreira)
#   G = braços (original), B = pernas só onde TODAS as calças cobrem, A = códigos de descarte (0.35 cabelo/0.70 mãos/1.0 pés).
# Shape keys: Shrink_Torso (domínio do tronco + área coberta por >=75% dos peitorais, até 50mm p/ caber no envelope do corpo 01),
#   Shrink_Shoulders (novo: só deltoide, ligado pelo flag Shoulders).
# Cabelo: cachos/franjas finos (raio interno < 3cm) ao redor de cabeça/pescoço (acima de pescoço-6cm, qualquer peso) viram 0.35.
# Dedos: pesos de Thumb/Index/Middle/Ring/Pinky 1-3 (antes a mão inteira era 100% Hand -> mão "remo", sem fechar no cabo).
# uso: blender -b -P fix_avatar_coverage_zones_all_slots.py -- <Avatar_M01 ref> <out_dir> <equip_dir> <Avatar_*.fbx...>
import bpy, sys, os, glob, numpy as np, mathutils
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
a=sys.argv[sys.argv.index('--')+1:]
ref_path, out_dir, equip_dir, bodies = a[0], a[1], a[2], a[3:]
EXPORT=dict(use_selection=False,apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",bake_space_transform=False,object_types={"ARMATURE","MESH"},use_mesh_modifiers=False,mesh_smooth_type="FACE",add_leaf_bones=False,bake_anim=False,path_mode="AUTO",embed_textures=False,axis_forward="-Z",axis_up="Y")
FINGERS=['Thumb','Index','Middle','Ring','Pinky']
def load(f):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f)
    return [o for o in bpy.data.objects if o.type=='ARMATURE'][0],[o for o in bpy.data.objects if o.type=='MESH'][0]
def world_basis(me):
    kb=me.data.shape_keys.key_blocks['Basis']; M=np.array(me.matrix_world)
    co=np.array([d.co for d in kb.data]); return (np.c_[co,np.ones(len(co))]@M.T)[:,:3]
def ref_tree(path):
    arm,me=load(path); V=world_basis(me)
    return BVHTree.FromPolygons([tuple(v) for v in V],[tuple(p.vertices) for p in me.data.polygons])
def trees_of(pattern):
    ts=[]
    for f in sorted(glob.glob(os.path.join(equip_dir,pattern))):
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f)
        o=[x for x in bpy.data.objects if x.type=='MESH'][0]
        ts.append(BVHTree.FromPolygons([tuple(o.matrix_world@v.co) for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons]))
    return ts
def smoothstep(e0,e1,x):
    t=np.clip((x-e0)/(e1-e0),0,1); return t*t*(3-2*t)
def seg_dist(P,a,b):
    ab=b-a; t=np.clip(((P-a)@ab)/max(1e-12,ab@ab),0,1); return np.linalg.norm(P-(a+t[:,None]*ab),axis=1)
def finger_weights(V,hw,bonepos,side):
    """Redistribui o peso de Hand entre Hand e as falanges (distância ao segmento, soft-min 4mm)."""
    segs=[(side+'Hand',bonepos[side+'Hand'],bonepos[side+'HandMiddle1'])]
    for f in FINGERS:
        for k in (1,2,3):
            nxt=side+'Hand%s%d'%(f,k+1)
            if nxt in bonepos: segs.append((side+'Hand%s%d'%(f,k),bonepos[side+'Hand%s%d'%(f,k)],bonepos[nxt]))
    idx=np.where(hw>0.01)[0]; P=V[idx]
    D=np.stack([seg_dist(P,np.array(s[1]),np.array(s[2])) for s in segs],1)
    E=np.exp(-(D-D.min(1,keepdims=True))/0.004)
    order=np.argsort(-E,axis=1)
    for i in range(len(idx)): E[i,order[i,2:]]=0
    E/=E.sum(1,keepdims=True)
    return idx,[s[0] for s in segs],E*hw[idx][:,None]
cache={}; pants_cache={}; chest_cache={}
for body in bodies:
    is_f=os.path.basename(body).startswith('Avatar_F'); G='F' if is_f else 'M'
    rp=ref_path.replace('_M01','_F01') if is_f else ref_path
    if rp not in cache: cache[rp]=ref_tree(rp)
    if G not in pants_cache: pants_cache[G]=trees_of('cal_*_%s.fbx'%G)
    if G not in chest_cache: chest_cache[G]=trees_of('eq_*_%s.fbx'%G)
    tree=cache[rp]; pants=pants_cache[G]; chests=chest_cache[G]
    arm,me=load(body); m=me.data; n=len(m.vertices)
    vg={g.index:g.name.split(':')[-1] for g in me.vertex_groups}
    W={}
    for v in m.vertices:
        for g in v.groups: W.setdefault(vg[g.group],np.zeros(n))[v.index]=g.weight
    z0=np.zeros(n); g_=lambda k:W.get(k,z0)
    w_spine=np.clip(g_('Spine')+g_('Spine1')+g_('Spine2'),0,1)
    w_sh=np.clip(g_('LeftShoulder')+g_('RightShoulder'),0,1)
    w_up=np.clip(g_('LeftArm')+g_('RightArm'),0,1)
    w_armb=np.clip(w_up+g_('LeftForeArm')+g_('RightForeArm'),0,1)
    w_neck=g_('Neck')
    bonepos={b.name.split(':')[-1]:np.array(arm.matrix_world@b.head_local) for b in arm.data.bones}
    bp=lambda nm:mathutils.Vector(bonepos[nm])
    armX=abs(bp('LeftArm').x); neckZ=bp('Neck').z; hipsZ=bp('Hips').z; k=armX/0.205
    V=world_basis(me)
    m.update(); nor=np.empty(n*3); m.vertices.foreach_get('normal',nor); nor=nor.reshape(n,3)
    R3=np.array(me.matrix_world.to_3x3()); nw=nor@R3.T; nw/=np.maximum(1e-9,np.linalg.norm(nw,axis=1))[:,None]
    btree=BVHTree.FromPolygons([tuple(v) for v in V],[tuple(p.vertices) for p in m.polygons])
    # ---- zonas ----
    g=1.0-smoothstep(0.70*armX,0.92*armX,np.abs(V[:,0]))
    band=1.0-smoothstep(neckZ+0.005,neckZ+0.035,V[:,2])
    T=np.clip(w_spine+w_sh*g+w_neck*band,0,1)
    dl=1.0-smoothstep(armX+0.065*k,armX+0.095*k,np.abs(V[:,0]))
    D=np.clip((w_sh*(1-g)+w_up)*dl,0,1)*(1-np.clip(T,0,1))
    Rv=0.5*np.maximum(D,smoothstep(0.0,0.3,T))+0.5*T
    ca=m.color_attributes['Col']; L=len(m.loops)
    lv=np.empty(L,dtype=np.int32); m.loops.foreach_get('vertex_index',lv)
    col=np.empty(L*4,dtype=np.float32); ca.data.foreach_get('color',col); col=col.reshape(L,4)
    col[:,0]=Rv[lv]
    col[:,1]=np.clip(w_sh*(1-g)+w_armb,0,1)[lv]
    # B = interseção das calças
    vb=np.zeros(n); vb[lv]=col[:,2]; legs=np.where(vb>0.02)[0]; cov=np.ones(n)
    for i in legs:
        p=mathutils.Vector(V[i]); d=mathutils.Vector(nw[i])
        for t in pants:
            if t.ray_cast(p+d*0.0005,d,0.09)[0] is None: cov[i]=0; break
    kt=KDTree(len(legs))
    for j,i in enumerate(legs): kt.insert(mathutils.Vector(V[i]),j)
    kt.balance(); cs=cov.copy()
    for i in legs: cs[i]=cov[[legs[q] for (_,q,_) in kt.find_range(mathutils.Vector(V[i]),0.03)]].min()
    vb2=np.minimum(vb,cs); col[:,2]=vb2[lv]
    # cabelo (A): manchas antigas abaixo do crânio removidas; cachos finos ao redor da cabeça/pescoço = 0.35
    al=np.zeros(n); al[lv]=col[:,3]; head=bp('Head')
    rad=np.hypot(V[:,0]-head.x,V[:,1]-head.y)
    notface=(V[:,1]>head.y-0.02)|(np.abs(V[:,0]-head.x)>0.075*k)
    # cachos (inclusive os inferiores do F01, pesados em Spine2/ombro): finos, fora do crânio, acima da base do pescoço
    cand=np.where((V[:,2]<head.z+0.22*k)&(V[:,2]>neckZ-0.06)&(rad>0.095*k)&(rad<0.26*k)&notface&(al<0.86)&(np.abs(al-0.70)>0.14))[0]
    curls=np.zeros(n,bool)
    for i in cand:
        p=mathutils.Vector(V[i]); d=-mathutils.Vector(nw[i])
        if btree.ray_cast(p+d*0.0005,d,0.03)[0] is not None: curls[i]=True
    # cabelo abaixo do clip: um vértice é cabelo se, saindo do eixo pescoço->cabeça na mesma altura, o raio horizontal
    # atravessa a pele ANTES de chegar nele (cacho por fora do pescoço/trapézio/mandíbula). Orelhas preservadas.
    clipz=1.455 if '_F0' in os.path.basename(body) else 1.575
    nb=bp('Neck'); hb_=bp('Head')
    zone=(V[:,2]>neckZ-0.30)&(V[:,2]<clipz+0.01)&(rad<0.30*k)&(al<0.86)&(np.abs(al-0.70)>0.14)&notface
    ear=(np.abs(np.abs(V[:,0]-head.x)-0.075*k)<0.025*k)&(np.abs(V[:,1]-head.y)<0.035*k)&(V[:,2]>clipz-0.06)
    behind=np.zeros(n,bool)
    for i in np.where(zone&~ear)[0]:
        t_=np.clip((V[i,2]-nb.z)/max(1e-4,hb_.z-nb.z),0,1); ax=nb+(hb_-nb)*t_
        a3=mathutils.Vector((ax.x,ax.y,V[i,2])); d=mathutils.Vector(V[i])-a3; L_=d.length
        if L_<0.05: continue
        d.normalize(); hit=btree.ray_cast(a3+d*0.035,d,L_-0.045)   # começa a 3.5cm: ignora boca/garganta internas
        if hit[0] is not None: behind[i]=True
    # acima da base do pescoço: 'atrás da pele' OU fino (<6cm: massa de cachos); abaixo: só por conectividade com fios finos (<3cm)
    # (côncavo da clavícula / top da roupa também ficam 'atrás' -> não usados abaixo do pescoço)
    upper=zone&~ear&(V[:,2]>=neckZ+0.02)
    thin6=np.zeros(n,bool); thin3=np.zeros(n,bool); thinA=np.zeros(n,bool)
    for i in np.where(zone)[0]:
        p=mathutils.Vector(V[i]); d=-mathutils.Vector(nw[i])
        h=btree.ray_cast(p+d*0.0005,d,0.06)
        if h[0] is not None:
            thinA[i]=h[3]<0.03
            if ear[i]: continue
            thin6[i]=True; thin3[i]=(h[3]<0.03)&(h[3]>0.006)   # roupa colada (top/alças) fica a <6mm da pele: não é cacho
    hairset=curls.copy()
    adj=[[] for _ in range(n)]
    for e in m.edges:
        a_,b_=e.vertices; adj[a_].append(b_); adj[b_].append(a_)
    grow=zone&~ear&thin3&(rad>0.075*k)
    st=list(np.where(hairset)[0])
    while st:
        i=st.pop()
        for j in adj[i]:
            if not hairset[j] and grow[j]: hairset[j]=True; st.append(j)
    h0=hairset.copy()   # fecho por face a partir de cópia congelada (senão vaza em cascata pelos quads)
    for p in m.polygons:
        vs=list(p.vertices)
        if h0[vs].sum()*2>=len(vs) and zone[vs].all(): hairset[vs]=True
    curls=hairset
    # cachos que caem nos ombros (F01) não têm pele por baixo: ficam visíveis (saindo sob o protetor de nuca) em vez de abrir buraco
    if curls.sum()>=2000: curls&=~(V[:,2]<neckZ+0.035)
    stray=(np.abs(al-0.35)<0.14)&(V[:,2]<head.z)&~curls
    al[stray]=0.0; al[curls]=0.35; col[:,3]=al[lv]
    ca.data.foreach_set('color',col.ravel())
    # ---- shrink ----
    sref=np.zeros(n)
    tb=(V[:,2]>hipsZ-0.15)&(V[:,2]<neckZ+0.06)
    chest_cov=np.zeros(n)
    for i in np.where(tb)[0]:
        p=mathutils.Vector(V[i]); d=mathutils.Vector(nw[i])
        chest_cov[i]=np.mean([t.ray_cast(p+d*0.0005,d,0.10)[0] is not None for t in chests])
        loc,nn,_,_=tree.find_nearest(p)
        if loc is not None: sref[i]=(p-loc).dot(nn)
    dom_t=np.maximum(np.minimum(1,T*4)*(T>0.02),smoothstep(0.6,0.75,chest_cov))*tb
    dom_d=np.minimum(1,D*3)*tb
    depth=np.clip(sref+0.006,0.004,0.050)
    Minv=np.array(me.matrix_world.inverted()); kbs=m.shape_keys.key_blocks
    basisL=np.array([d.co for d in kbs['Basis'].data])
    def setkey(name,w,dep=None):
        newV=V-nw*((depth if dep is None else dep)*w)[:,None]; L_=(np.c_[newV,np.ones(n)]@Minv.T)[:,:3]
        if name not in kbs: me.shape_key_add(name=name,from_mix=False)
        kbs[name].data.foreach_set('co',L_.astype(np.float32).ravel())
    setkey('Shrink_Torso',dom_t); setkey('Shrink_Shoulders',dom_d*(1-dom_t))
    # deltoide sob qualquer peitoral (sem ombreira): recuo leve (<=12mm) só para as golas/abas não serem atravessadas;
    # a pele continua pele. O recuo total + segunda pele fica no Shrink_Shoulders (peças que cobrem o ombro).
    setkey('Shrink_ShouldersLite',dom_d*(1-dom_t),np.minimum(depth,0.012))
    # HeadHide (elmo fechado / HideHead): na faixa base do pescoço..clip, tudo além da primeira pele vista do eixo (cachos e
    # massa de cabelo colados no pescoço, lóbulo) é marcado no UV2 e some sob a borda do elmo, independente da classificação
    # de cabelo. Braços/ombros excluídos por peso. Raios começam a 3.5cm do eixo (ignora boca/garganta internas).
    hk=np.zeros((n,3)); zlo=neckZ+0.035; zhi=clipz+0.02; zlo2=neckZ+0.035
    nbin=int(np.ceil((zhi-zlo)/0.005)); NS=24
    coreg=np.full((nbin,NS),9.0)
    for zb_ in range(nbin):
        zc=zlo+(zb_+0.5)*0.005
        for s_ in range(NS):
            th_=-np.pi+(s_+0.5)*2*np.pi/NS; d=mathutils.Vector((np.cos(th_),np.sin(th_),0.0))
            o=mathutils.Vector((head.x,head.y,zc))+d*0.035
            h=btree.ray_cast(o,d,0.30)
            if h[0] is not None: coreg[zb_,s_]=0.035+h[3]
    # a massa de cabelo penetra a nuca: atrás (y>0) usa a seção da frente espelhada (pescoço ~simétrico frente/trás)
    angc=-np.pi+(np.arange(NS)+0.5)*2*np.pi/NS
    for s_ in range(NS):
        if np.sin(angc[s_])>0.05:
            mi=int(np.argmin(np.abs(np.angle(np.exp(1j*(angc+angc[s_]))))))
            coreg[:,s_]=np.minimum(coreg[:,s_],coreg[:,mi])
    angv=np.arctan2(V[:,1]-head.y,V[:,0]-head.x)
    inb=(V[:,2]>=zlo2)&(V[:,2]<zhi)&(al<0.86)&(np.abs(al-0.70)>0.14)&(w_armb<0.2)&(rad<0.16*k)
    hide=np.zeros(n)
    nh=0
    for i in np.where(inb)[0]:
        zb_=max(0,min(nbin-1,int((V[i,2]-zlo)/0.005))); sf=(angv[i]+np.pi)/(2*np.pi/NS)-0.5; s0_=int(np.floor(sf))%NS; s1_=(s0_+1)%NS; w_=sf-np.floor(sf)
        rc=coreg[zb_,s0_]*(1-w_)+coreg[zb_,s1_]*w_
        if V[i,2]<zlo:
            if not thin3[i]: continue
        elif not ((thinA[i] and V[i,2]>neckZ+0.02) or thin3[i] or (rc<=8 and rad[i]>rc+0.005)): continue
        hide[i]=1.0; nh+=1
    # só corpos com massa de cachos colada (F01) precisam disso; nos demais o cabelo já é codificado e a regra abriria buracos
    if curls.sum()<2000: hide[:]=0
    # rosto inferior (boca/lábios/nariz) sob a máscara fechada: some à frente do pescoço acima do queixo
    face_=(V[:,2]>neckZ+0.085)&(V[:,2]<zhi)&(V[:,1]<head.y-0.05)&(w_armb<0.2)&(rad<0.16*k)
    # pontas de cacho coladas ao corpo: cresce a ocultação pelas arestas enquanto a malha for fina (mecha), nunca pele/braço
    ev=np.empty(len(m.edges)*2,dtype=np.int32); m.edges.foreach_get('vertices',ev); ev=ev.reshape(-1,2)
    okg=(thin3|thinA)&(w_armb<0.2)&(al<0.86)&(np.abs(al-0.70)>0.14)&(curls.sum()>=2000)&(V[:,2]>=zlo2); isl=0
    for _ in range(60):
        h_=hide>0.5
        e1=h_[ev[:,0]]&~h_[ev[:,1]]&okg[ev[:,1]]; e2=h_[ev[:,1]]&~h_[ev[:,0]]&okg[ev[:,0]]
        new=np.unique(np.r_[ev[e1,1],ev[e2,0]])
        if len(new)==0: break
        hide[new]=1.0; isl+=len(new)
    hide[face_]=1.0
    nh=int(hide.sum())
    # UV2.x = 1 -> o shader soma 100 ao posOSY: descartado só com HideHead (elmo fechado), como a cabeça acima do clip
    uvh=m.uv_layers.get('HeadHide') or m.uv_layers.new(name='HeadHide')
    m.uv_layers.active=m.uv_layers[0]
    try: m.uv_layers[0].active_render=True
    except Exception: pass
    uvd=np.zeros((L,2),dtype=np.float32); uvd[:,0]=hide[lv]; uvh.data.foreach_set('uv',uvd.ravel())
    # ---- dedos ----
    added=0
    for side in ('Left','Right'):
        hw=g_(side+'Hand').copy()
        idx,names,E=finger_weights(V,hw,bonepos,side)
        full={b.name.split(':')[-1]:b.name for b in arm.data.bones}
        for j,nm in enumerate(names):
            grp=me.vertex_groups.get(full[nm]) or me.vertex_groups.new(name=full[nm])
            for q,i in enumerate(idx):
                if E[q,j]>0.001: grp.add([int(i)],float(E[q,j]),'REPLACE'); added+=1
    m.update()
    out=os.path.join(out_dir,os.path.basename(body))
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=out,**EXPORT)
    print("BODYFIX3 %s T>0.5=%d D>0.5=%d curls=%d B %d->%d shrinkT=%d(max %.0fmm) shrinkD=%d headhide=%d isl=%d finger_w=%d"%(os.path.basename(body),(T>0.5).sum(),(D>0.5).sum(),curls.sum(),(vb>0.5).sum(),(vb2>0.5).sum(),(dom_t>0.5).sum(),1000*(depth*dom_t).max(),(dom_d>0.5).sum(),nh,isl,added))
