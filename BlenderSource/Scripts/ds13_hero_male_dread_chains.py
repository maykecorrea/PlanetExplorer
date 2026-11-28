# DS-13 (2026-11-28): cadeias de ossos Dread_S01..S08 (4 ossos cada) no Hero_Male_Base ATUAL + pesos de pele suaves.
# Blender 3.3.21 LTS (mesmo exportador do FBX original). Uso:
#   blender -b --python ds13_hero_male_dread_chains.py -- <Hero_Male_Base.fbx original> <saida.fbx> [8] [<albedo.png>]
# 1) máscara das dreads: cor do albedo (cinza-escuro pouco saturado) + fechamento topológico + só componentes que
#    tocam o escalpo; 2) 8 cadeias por azimute ao redor da cabeça, juntas pelo centróide das mechas em faixas de z;
# 3) pesos: azimute (gaussiana, 2 cadeias) × posição ao longo da cadeia (smoothstep), misturados à pele original
#    com transição de ~4,5 cm no cabelo / 2 cm no corpo onde a mecha encosta (sem triângulo esticado);
# 4) exporta com apply_scale_options='FBX_SCALE_UNITS' (UnitScaleFactor 100, mesmos Lcl dos 78 ossos Mixamo).
import bpy, bmesh, numpy as np, sys, math, json, colorsys, os
from mathutils import Vector, Matrix
args=sys.argv[sys.argv.index('--')+1:]
SRC,DST=os.path.abspath(args[0]),os.path.abspath(args[1])
NCH=int(args[2]) if len(args)>2 else 8
ALB=args[3] if len(args)>3 else os.path.join(os.path.dirname(SRC),'..','..','Textures','HeroPBR_V2','hero_male_v2_albedo.png')
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
me=[o for o in bpy.data.objects if o.type=='MESH'][0]; arm=me.parent
m=me.data; mw=me.matrix_world
P=np.array([tuple(mw@v.co) for v in m.vertices])
E=np.array([tuple(e.vertices) for e in m.edges]); N=len(P)
nb=[[] for _ in range(N)]
for a,b in E: nb[a].append(b); nb[b].append(a)
# --- máscara das dreads
img=bpy.data.images.load(os.path.abspath(ALB)); W_,H_=img.size
px=np.array(img.pixels[:]).reshape(H_,W_,4)
uv=m.uv_layers.active.data; acc=np.zeros((N,3)); cnt=np.zeros(N)
for l in m.loops:
    u,v=uv[l.index].uv; acc[l.vertex_index]+=px[int((v%1)*H_)%H_,int((u%1)*W_)%W_,:3]; cnt[l.vertex_index]+=1
COL=acc/np.maximum(cnt,1)[:,None]
M=np.zeros(N,bool)
for i in range(N):
    p=P[i]
    if p[2]<1.2 or abs(p[0])>0.34: continue
    h,s_,v=colorsys.rgb_to_hsv(*np.clip(COL[i],0,1))
    if v<0.55 and s_<0.33: M[i]=True
def dil(M):
    R=M.copy()
    for i in np.where(M)[0]: R[nb[i]]=True
    return R
def ero(M):
    R=M.copy()
    for i in np.where(M)[0]:
        if not all(M[j] for j in nb[i]): R[i]=False
    return R
for _ in range(2): M=dil(M)
for _ in range(2): M=ero(M)
M&=(P[:,2]>1.2)
M&=~((P[:,1]<-0.0)&(np.abs(P[:,0])<0.075)&(P[:,2]<1.75))
lab=-np.ones(N,int); k_=0
for s0 in np.where(M)[0]:
    if lab[s0]>=0: continue
    st=[s0]; lab[s0]=k_
    while st:
        i=st.pop()
        for j in nb[i]:
            if M[j] and lab[j]<0: lab[j]=k_; st.append(j)
    k_+=1
HAIR=np.zeros(N,bool)
for c in range(k_):
    idx=lab==c
    if P[idx,2].max()>1.66 and idx.sum()>20: HAIR|=idx
print('HAIRVERTS',int(HAIR.sum()))
x,y,z=P.T
C0=np.array([0.0,0.03])
az=np.degrees(np.arctan2(x-C0[0],y-C0[1]))
# --- centros das cadeias: k-means 1D no azimute das mechas penduradas
hang=HAIR&(z<1.64)&(az<25)
A=az[hang]
cent=np.linspace(A.min()+8,A.max()-8,NCH)
for _ in range(100):
    l=np.abs(A[:,None]-cent[None]).argmin(1)
    cent=np.array([A[l==i].mean() if (l==i).any() else cent[i] for i in range(NCH)])
cent=np.sort(cent)
print('CENTERS',np.round(cent,1))
SIG=max(8.0, float(np.diff(cent).mean())*0.55)
# --- caminho de cada cadeia por faixas de z
chains=[]
for k,c in enumerate(cent):
    w=np.exp(-((az-c)/SIG)**2)*HAIR
    pts=[]
    for zt in np.arange(1.70,1.15,-0.025):
        band=(np.abs(z-zt)<0.02)
        ww=w*band
        if ww.sum()<2.0: 
            if zt<1.6: break
            continue
        pts.append((P*ww[:,None]).sum(0)/ww.sum())
    pts=np.array(pts)
    # suaviza
    sm=pts.copy()
    for _ in range(3): sm[1:-1]=(sm[:-2]+2*sm[1:-1]+sm[2:])/4
    # reamostra 3 segmentos iguais por comprimento
    seg=np.linalg.norm(np.diff(sm,axis=0),axis=1); L=np.concatenate([[0],np.cumsum(seg)])
    J=[sm[0]]
    for t in (1/3,2/3,1.0):
        tt=t*L[-1]; i=min(np.searchsorted(L,tt)-1,len(seg)-1); i=max(i,0)
        f=(tt-L[i])/max(seg[i],1e-6); J.append(sm[i]*(1-f)+sm[i+1]*f)
    chains.append(np.array(J))
    print('CHAIN',k,'az',round(c,1),'len',round(L[-1],3),'J',np.round(np.array(J),3).tolist())
# --- cria ossos
bpy.context.view_layer.objects.active=arm
bpy.ops.object.mode_set(mode='EDIT')
eb=arm.data.edit_bones; head=eb['mixamorig:Head']
inv=arm.matrix_world.inverted()
names=[]
for k,J in enumerate(chains):
    parent=head; cn=[]
    for i in range(4):
        nm=f'Dread_S{k+1:02d}_{i+1}'
        b=eb.new(nm)
        a=Vector(J[i]) if i<3 else Vector(J[3])
        if i<3: t=Vector(J[i+1])
        else: t=Vector(J[3])+(Vector(J[3])-Vector(J[2])).normalized()*0.03
        b.head=inv@a; b.tail=inv@t; b.roll=0
        b.parent=parent; b.use_connect=(i>0); b.use_deform=(i<3)
        parent=b; cn.append(nm)
    names.append(cn)
bpy.ops.object.mode_set(mode='OBJECT')
# --- pesos
def seg_param(p,J):
    best=(1e9,0.0)
    for i in range(3):
        a,b=J[i],J[i+1]; ab=b-a; t=np.clip(np.dot(p-a,ab)/np.dot(ab,ab),0,1)
        d=np.linalg.norm(a+ab*t-p)
        if d<best[0]: best=(d,i+t)
    # antes da raiz (acima no escalpo)
    a,b=J[0],J[1]; ab=b-a; t0=np.dot(p-a,ab)/np.dot(ab,ab)
    if t0<0: return 0.0,best[0]
    return best[1],best[0]
def along(s):
    # pesos (head,b1,b2,b3) em funcao do parametro s em [0,3]
    sm=lambda u: u*u*(3-2*u)
    if s<=0.5: u=sm(s/0.5); return (1-u,u,0,0)
    if s<=1.5: u=sm(s-0.5); return (0,1-u,u,0)
    if s<=2.5: u=sm(s-1.5); return (0,0,1-u,u)
    return (0,0,0,1)
# campo f (fração dinâmica): mechas encostadas no corpo ficam "apoiadas" (atrito) e a transição
# cabelo->corpo é espalhada por ~4 cm no cabelo e ~2 cm no corpo (sem triângulos esticados)
import heapq
def dijkstra(src,allowed,maxd):
    d=np.full(N,np.inf); h=[]
    for s0 in src: d[s0]=0; h.append((0.0,s0))
    heapq.heapify(h)
    while h:
        dd,i=heapq.heappop(h)
        if dd>d[i] or dd>maxd: continue
        for j in nb[i]:
            if not allowed[j]: continue
            nd=dd+float(np.linalg.norm(P[i]-P[j]))
            if nd<d[j]: d[j]=nd; heapq.heappush(h,(nd,j))
    return d
region=(z>1.12)
contact_h=[i for i in np.where(HAIR&region)[0] if any(not HAIR[j] for j in nb[i])]
contact_b=[j for i in contact_h for j in nb[i] if not HAIR[j]]
dh=dijkstra(contact_h,HAIR,0.06); db=dijkstra(list(set(contact_b)),(~HAIR)&region,0.03)
ss=lambda u: np.clip(u,0,1)**2*(3-2*np.clip(u,0,1))
FH=0.045
f=np.zeros(N)
f[HAIR]=0.30+0.70*ss(dh[HAIR]/FH)
bm_=(~HAIR)&region&np.isfinite(db)
f[bm_]=0.30*(1-ss(db[bm_]/0.02))
f[~region]=0
print('CONTACT',len(contact_h),len(set(contact_b)))
vg={g.name:g for g in me.vertex_groups}
for cn in names:
    for nm in cn[:3]: vg[nm]=me.vertex_groups.new(name=nm)
gidx={g.index:g.name for g in me.vertex_groups}
changed=0; stats=[]
for i in (int(q) for q in np.where(f>0.001)[0]):
    v=m.vertices[i]
    orig={gidx[g.group]:g.weight for g in v.groups if g.weight>0}
    so=sum(orig.values()) or 1; orig={k:w/so for k,w in orig.items()}
    cw=np.exp(-((az[i]-cent)/SIG)**2)
    top=np.argsort(cw)[::-1][:2]; cw2=cw[top]; 
    if cw2.sum()<1e-6: continue
    cw2=cw2/cw2.sum()
    dyn={}
    for ci,wc in zip(top,cw2):
        s,_=seg_param(P[i],chains[ci])
        h,b1,b2,b3=along(s)
        for nm,ww in (('mixamorig:Head',h),(names[ci][0],b1),(names[ci][1],b2),(names[ci][2],b3)):
            if ww*wc>0: dyn[nm]=dyn.get(nm,0)+ww*wc
    fin={}
    for k2,w2 in orig.items(): fin[k2]=fin.get(k2,0)+(1-f[i])*w2
    for k2,w2 in dyn.items(): fin[k2]=fin.get(k2,0)+f[i]*w2
    top4=sorted(fin.items(),key=lambda kv:-kv[1])[:4]; s4=sum(w for _,w in top4)
    for g in list(v.groups): me.vertex_groups[gidx[g.group]].remove([i])
    for k2,w2 in top4:
        if w2/s4>0.001: vg[k2].add([i],w2/s4,'REPLACE')
    changed+=1
print('CHANGED',changed,'HAIR',int(HAIR.sum()))
json.dump({'chains':[c.tolist() for c in chains],'names':names,'centers':cent.tolist(),'sigma':SIG},open(os.path.splitext(DST)[0]+'_chains.json','w'))
bpy.data.images.remove(img)
bpy.ops.wm.save_as_mainfile(filepath=os.path.splitext(DST)[0]+'.blend')
bpy.ops.export_scene.fbx(filepath=DST, use_selection=False, object_types={'ARMATURE','MESH'}, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', apply_scale_options='FBX_SCALE_UNITS')
print('EXPORTED',DST)
