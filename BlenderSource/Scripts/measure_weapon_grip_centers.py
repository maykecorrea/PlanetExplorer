# Mede o centro real do cabo (empunhadura) de cada arma perto do pivô (z Blender ~ 0 = Y Unity ~ 0).
# Fatias horizontais finas em torno do pivô -> componentes conexos 2D (grade de 4 mm) -> componente mais próximo do eixo
# -> centro (mediana entre fatias). Saída: JSON {arma: {"cx","cy","w","ok"}} em coordenadas Blender (Unity = (-cx, 0, -cy)).
import bpy,glob,os,sys,json,numpy as np
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
out=args[0] if args else '/tmp/grip_centers.json'
W=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','Game','Assets','Resources','Models','Weapons')
if len(args)>1: W=args[1]
CELL=0.004
def comps(P):
    g={}
    for i,(x,y) in enumerate(P): g.setdefault((int(np.floor(x/CELL)),int(np.floor(y/CELL))),[]).append(i)
    seen=set(); res=[]
    for k in g:
        if k in seen: continue
        st=[k]; seen.add(k); idx=[]
        while st:
            c=st.pop(); idx+=g[c]
            for dx in (-1,0,1):
                for dy in (-1,0,1):
                    n=(c[0]+dx,c[1]+dy)
                    if n in g and n not in seen: seen.add(n); st.append(n)
        res.append(P[idx])
    return res
R={}
for f in sorted(glob.glob(os.path.join(W,'*.fbx'))):
    n=os.path.basename(f)[:-4]
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f)
    dg=bpy.context.evaluated_depsgraph_get(); V=[]; T=[]
    for o in bpy.data.objects:
        if o.type!='MESH': continue
        m=o.evaluated_get(dg).to_mesh(); m.calc_loop_triangles()
        base=sum(len(v) for v in V)
        V.append(np.array([o.matrix_world@v.co for v in m.vertices])); T.append(np.array([[base+i for i in t.vertices] for t in m.loop_triangles]))
    V=np.concatenate(V); T=np.concatenate(T)
    cs=[]
    for z0 in np.arange(-0.04,0.0801,0.02):
        # interseção exata triângulos x plano z=z0 (pontos amostrados nos segmentos)
        A=V[T]; s=A[:,:,2]-z0
        cut=(s.min(1)<0)&(s.max(1)>0); A=A[cut]; s=s[cut]
        segp=[]
        for a,b in ((0,1),(1,2),(2,0)):
            m_=(s[:,a]*s[:,b])<0
            t=np.where(m_, s[:,a]/np.where(m_, s[:,a]-s[:,b], 1), 0)[:,None]
            segp.append((A[:,a]+(A[:,b]-A[:,a])*t)[:,:2]); segp.append(m_)
        p0,m0,p1,m1,p2,m2=segp
        # os dois pontos de corte de cada triângulo
        Pa=np.where(m0[:,None],p0,p1); Pb=np.where(m2[:,None],p2,p1)
        P=np.concatenate([Pa+(Pb-Pa)*u for u in np.linspace(0,1,6)]) if len(Pa) else np.zeros((0,2))
        if len(P)<6: continue
        C=comps(P)
        C=[c for c in C if len(c)>=6]
        if not C: continue
        best=min(C,key=lambda c:np.hypot(*((c.max(0)+c.min(0))/2)))
        mid=(best.max(0)+best.min(0))/2; w=np.ptp(best,0)
        cs.append((mid[0],mid[1],max(w)))
    if not cs: R[n]=dict(cx=0,cy=0,w=-1,ok=False); continue
    cs=np.array(cs); cx,cy,w=np.median(cs,0)
    R[n]=dict(cx=round(float(cx),4),cy=round(float(cy),4),w=round(float(w),3),ok=bool(w<0.11))
    print('GC',n.ljust(34),'c=(%+.3f,%+.3f) w=%.3f'%(cx,cy,w),'OK' if w<0.11 else 'WIDE', len(cs))
json.dump(R,open(out,'w'),indent=1)
