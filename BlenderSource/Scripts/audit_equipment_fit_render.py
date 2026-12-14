
# Render/metricas de auditoria de encaixe (emula montagem do jogo: pesos remapeados no MasterSkeleton,
# Shrink_* e undersuit/discard do PD_ModularBodyPBR) em T-pose, idle e ataque.
import bpy, sys, os, math, json, numpy as np, mathutils
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]
body_path, out_dir, items = a[0], a[1], a[2:]
ROOT='/var/tmp/pe_itemaudit/Game/Assets/Resources/'
IS_F=os.path.basename(body_path).startswith('Avatar_F')
BODY=os.path.splitext(os.path.basename(body_path))[0].replace('Avatar_','')
VIEWS=[('front',0),('q34',40),('side',90),('back',180)]
POSES=[('tpose',None,0),('idle',ROOT+'Animations/Hero/Idle_Parado_%s.fbx'%('Feminino' if IS_F else 'Masculino'),0.35),
       ('combat',ROOT+'Animations/Hero/Pro_Melee_Axe_Pack_standing melee attack horizontal.fbx',0.42)]
RX,RY=int(os.environ.get('RX','240')),int(os.environ.get('RY','300'))
SKIN=np.array([0.80,0.58,0.45]); SUIT=np.array([0.13,0.15,0.20])
ITEMCOL={'eq':(0.55,0.72,0.95),'cal':(0.55,0.85,0.55),'bot':(0.95,0.75,0.35),'luv':(0.85,0.55,0.95),'elm':(0.95,0.95,0.55)}
def slot_of(p):
    return os.path.basename(p).split('_')[0]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
bpy.ops.import_scene.fbx(filepath=body_path)
barm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; body=[o for o in bpy.data.objects if o.type=='MESH'][0]
for o in list(bpy.data.objects):
    if o not in (barm,body): bpy.data.objects.remove(o)
me=body.data; n=len(me.vertices); L=len(me.loops)
lv=np.empty(L,dtype=np.int32); me.loops.foreach_get('vertex_index',lv)
col=np.empty(L*4,dtype=np.float32); me.color_attributes['Col'].data.foreach_get('color',col); col=col.reshape(L,4)
vcol=np.zeros((n,4)); cnt=np.zeros(n)
np.add.at(vcol,lv,col); np.add.at(cnt,lv,1); vcol/=np.maximum(cnt,1)[:,None]
restV=np.array([body.matrix_world@v.co for v in me.vertices])
HEADHIDE=np.zeros(n)
if 'HeadHide' in me.uv_layers and not os.environ.get('NOHH'):
    _u=np.empty(L*2,dtype=np.float32); me.uv_layers['HeadHide'].data.foreach_get('uv',_u); np.maximum.at(HEADHIDE,lv,_u[0::2])
viz=me.color_attributes.new('Viz','FLOAT_COLOR','CORNER')
keep=body.vertex_groups.new(name='keep')
mask=body.modifiers.new('mask','MASK'); mask.vertex_group='keep'
def bone(nm,arm=barm):
    return [b for b in arm.pose.bones if b.name.split(':')[-1]==nm][0]
def bw(nm,arm=barm):
    return arm.matrix_world@bone(nm,arm).head
def smooth(e0,e1,x):
    t=np.clip((x-e0)/(e1-e0),0,1); return t*t*(3-2*t)
def coverage(slot,name):
    # espelha AvatarCoverageRules.GetCoverageForSlotAndItem
    c=dict(T=0,A=0,G=0,hands=0,feet=0,hair=0,head=0,S=0)
    if slot=='eq':
        c['T']=1
        c['S']=int(name.rsplit('_',1)[0] in [x for x in os.environ.get('SHOULDERS','').split(',') if x])
    elif slot=='cal': c['G']=1
    elif slot=='bot': c['feet']=1
    elif slot=='luv': c['hands']=1
    elif slot=='elm':
        if 'mascara' in name or 'elmo' in name: c['hair']=1; c['head']=int(os.environ.get('HIDEHEAD','1'))
        elif 'coroa' in name or 'diadema' in name: pass
        else: c['hair']=1
    return c
HEADCLIP=float(os.environ.get('HCF','1.455')) if IS_F else float(os.environ.get('HCM','1.575'))
def apply_cov(c):
    kb=me.shape_keys.key_blocks
    kb['Shrink_Torso'].value=c['T']; kb['Shrink_Arms'].value=c['A']; kb['Shrink_Legs'].value=c['G']
    kb['Shrink_Hands'].value=c['hands']; kb['Shrink_Feet'].value=c['feet']
    if 'Shrink_Shoulders' in kb: kb['Shrink_Shoulders'].value=c['S']
    if 'Shrink_ShouldersLite' in kb: kb['Shrink_ShouldersLite'].value=c['T']*(1-c['S'])
    # PD_ModularBodyPBR v3: R = 0.5*max(deltoide, smoothstep(tronco)) + 0.5*tronco; ombro só com flag Shoulders (_CoveredZones.a)
    tor=np.clip(2*vcol[:,0],0,1) if c['S'] else np.clip(2*vcol[:,0]-1,0,1)
    cov=np.clip(tor*c['T']+vcol[:,1]*c['A']+vcol[:,2]*c['G'],0,1)
    bl=smooth(0.18,0.55,cov)
    vc=SKIN[None,:]*(1-bl[:,None])+SUIT[None,:]*bl[:,None]
    al=vcol[:,3]
    disc=np.zeros(n,bool)
    if c['hair']: disc|=np.abs(al-0.35)<0.14
    if c['hands']: disc|=np.abs(al-0.70)<0.14
    if c['feet']: disc|=al>0.86
    if c['head']: disc|=(restV[:,2]>=HEADCLIP)|(np.abs(al-0.35)<0.14)|(HEADHIDE>0.5)
    lc=np.c_[vc[lv],np.ones(L)].astype(np.float32)
    viz.data.foreach_set('color',lc.ravel())
    keep.remove(list(range(n))); keep.add([int(i) for i in np.where(~disc)[0]],1.0,'REPLACE')
    return bl,disc
# ---- retarget de pose (delta de rotação no mundo, T-pose -> T-pose, como Humanoid) ----
anim_cache={}
def load_anim(path):
    if path in anim_cache: return anim_cache[path]
    before=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=path)
    new=[o for o in bpy.data.objects if o not in before]
    arm=[o for o in new if o.type=='ARMATURE'][0]
    for o in new:
        if o!=arm: bpy.data.objects.remove(o)
    arm.hide_render=True
    act=arm.animation_data.action if arm.animation_data else None
    anim_cache[path]=(arm,act); return arm,act
def depth(pb):
    d=0
    while pb.parent: pb=pb.parent; d+=1
    return d
BONES=sorted(barm.pose.bones,key=depth)
def reset_pose():
    for pb in barm.pose.bones: pb.matrix_basis=mathutils.Matrix()
    bpy.context.view_layer.update()
def set_pose(spec):
    reset_pose()
    if spec[1] is None: return
    arm,act=load_anim(spec[1])
    fr=act.frame_range; f=fr[0]+(fr[1]-fr[0])*spec[2]
    sc.frame_set(int(round(f))); bpy.context.view_layer.update()
    amap={b.name.split(':')[-1]:b for b in arm.pose.bones}
    arest={k:(arm.matrix_world@b.bone.matrix_local) for k,b in amap.items()}
    apose={k:(arm.matrix_world@b.matrix) for k,b in amap.items()}
    hA=arest['Hips'].translation; hB=(barm.matrix_world@bone('Hips').bone.matrix_local).translation
    ratio=hB.z/max(1e-6,hA.z)
    lvl={}
    for pb in BONES: lvl.setdefault(depth(pb),[]).append(pb)
    for d in sorted(lvl):
        for pb in lvl[d]:
            k=pb.name.split(':')[-1]
            if k not in amap: continue
            RB=(barm.matrix_world@pb.bone.matrix_local)
            RA=arest[k].to_quaternion(); PA=apose[k].to_quaternion(); rb=RB.to_quaternion()
            q=PA@RA.inverted()@rb
            if pb.parent is None:
                t=hB+(apose[k].translation-hA)*ratio
            else:
                Pp=barm.matrix_world@pb.parent.matrix
                Rp=barm.matrix_world@pb.parent.bone.matrix_local
                t=(Pp@Rp.inverted()@RB).translation
            sB=RB.to_scale()
            W=mathutils.Matrix.LocRotScale(t,q,sB)
            pb.matrix=barm.matrix_world.inverted()@W
        bpy.context.view_layer.update()
# ---- câmera/render ----
s=sc; s.render.engine='BLENDER_WORKBENCH'
sh=s.display.shading; sh.light='STUDIO'; sh.color_type='VERTEX'; sh.show_cavity=True; sh.cavity_type='BOTH'
s.display.shading.show_object_outline=False
s.render.resolution_x=RX; s.render.resolution_y=RY; s.render.film_transparent=False
s.view_settings.view_transform='Standard'
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); s.collection.objects.link(cam); s.camera=cam
cam.data.type='ORTHO'; cam.data.clip_end=50
def frame(slot,pts):
    P=np.array(pts); c=(P.max(0)+P.min(0))/2; ext=np.ptp(P,axis=0)
    return mathutils.Vector(c), max(ext[2]*1.18, max(ext[0],ext[1])*1.18*RY/RX)
def region_pts(slot):
    g=lambda k:list(bw(k))
    if slot=='eq': return [g('Hips'),g('Neck'),g('LeftArm'),g('RightArm'),[bw('Hips').x,bw('Hips').y,bw('Hips').z-0.12]]
    if slot=='cal': return [g('Hips'),g('LeftFoot'),g('RightFoot'),g('LeftUpLeg'),g('RightUpLeg'),[bw('Hips').x,bw('Hips').y,bw('Hips').z+0.15]]
    if slot=='bot': return [g('LeftFoot'),g('RightFoot'),g('LeftToeBase'),g('RightToeBase'),g('LeftLeg'),g('RightLeg')]
    if slot=='luv':
        h=bw('RightHand'); f=bw('RightForeArm'); return [list(h+(h-f)*0.6),list(f+(h-f)*0.35),list(h+mathutils.Vector((0,0,0.06))),list(h-mathutils.Vector((0,0,0.06)))]
    if slot=='elm':
        h=bw('Head'); return [list(h+mathutils.Vector((0,0,0.30))),list(h-mathutils.Vector((0,0,0.06))),list(h+mathutils.Vector((0.13,0.13,0))),list(h-mathutils.Vector((0.13,0.13,0)))]
def render_views(slot,tag):
    bpy.context.view_layer.update()
    c,os_=frame(slot,region_pts(slot)); cam.data.ortho_scale=os_
    yaw0=0.0
    for nm,yaw in VIEWS:
        r=math.radians(yaw+yaw0); cam.location=c+mathutils.Vector((4*math.sin(r),-4*math.cos(r),0)); cam.rotation_euler=(math.radians(90),0,r)
        s.render.filepath=os.path.join(out_dir,'tiles','%s_%s.png'%(tag,nm)); bpy.ops.render.render(write_still=True)
# ---- métricas ----
def evald(o):
    dg=bpy.context.evaluated_depsgraph_get(); oe=o.evaluated_get(dg); m=oe.to_mesh()
    V=np.array([o.matrix_world@v.co for v in m.vertices]); Nn=np.array([(o.matrix_world.to_3x3()@v.normal).normalized() for v in m.vertices])
    F=[tuple(p.vertices) for p in m.polygons]; oe.to_mesh_clear(); return V,Nn,F
def metrics(item,slot,bl,disc):
    BV,BN,BF=evald(body); IV,IN,IF=evald(item)
    keepidx=np.where(~disc)[0] if len(BV)==n else np.arange(len(BV))
    bt=BVHTree.FromPolygons([tuple(v) for v in BV],BF); it=BVHTree.FromPolygons([tuple(v) for v in IV],IF)
    sd=[]
    for p in IV:
        loc,nn,_,dist=bt.find_nearest(mathutils.Vector(p),0.06)
        if loc is not None: sd.append((mathutils.Vector(p)-loc).dot(nn))
    sd=np.array(sd) if sd else np.zeros(1)
    if os.environ.get('DUMPIN'):
        _P=np.array([p for p in IV]); _m=[]
        for p in IV:
            loc,nn,_,dist=bt.find_nearest(mathutils.Vector(p),0.06); _m.append(loc is not None and (mathutils.Vector(p)-loc).dot(nn)<-0.0015)
        metrics.k=getattr(metrics,'k',0)+1; np.save(os.environ['DUMPIN']+'_%d.npy'%metrics.k,_P[np.array(_m,bool)])
    # poke: corpo fora da peça onde há peça logo abaixo
    lo=IV.min(0)-0.01; hi=IV.max(0)+0.01
    cand=[i for i in keepidx if np.all(BV[i]>lo) and np.all(BV[i]<hi)]
    poke=0; exp=0; region=0
    for i in cand:
        p=mathutils.Vector(BV[i]); nv=mathutils.Vector(BN[i])
        out=it.ray_cast(p+nv*0.0005,nv,0.08)[0]
        if out is None:
            inn=it.ray_cast(p-nv*0.0005,-nv,0.03)[0]
            if inn is not None: poke+=1
            elif bl[i]<0.5 if len(BV)==n else False: exp+=1
        region+=1
    return dict(inside=float(np.mean(sd<-0.0015)),p5=float(np.percentile(sd,5)),gap50=float(np.median(np.abs(sd))),poke=poke,skin_uncov=exp,region=region)
os.makedirs(os.path.join(out_dir,'tiles'),exist_ok=True)
res={}
for ip in items:
    slot=slot_of(ip); name=os.path.basename(ip).lower()
    before=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=ip)
    new=[o for o in bpy.data.objects if o not in before]
    item=[o for o in new if o.type=='MESH'][0]; iarm=[o for o in new if o.type=='ARMATURE'][0]
    # mesmo esqueleto de repouso (verificado) -> remapeia direto para o MasterSkeleton do corpo
    mw=item.matrix_world.copy()
    for m in item.modifiers:
        if m.type=='ARMATURE': m.object=barm
    item.parent=barm; item.matrix_world=mw
    bpy.data.objects.remove(iarm)
    ic=ITEMCOL.get(slot,(0.7,0.7,0.7)); vi=item.data.color_attributes.new('Viz','FLOAT_COLOR','CORNER')
    vi.data.foreach_set('color',np.tile(np.array(ic+(1,),dtype=np.float32),len(item.data.loops)))
    item.data.color_attributes.active_color=vi; me.color_attributes.active_color=viz
    bl,disc=apply_cov(coverage(slot,name))
    base=os.path.splitext(os.path.basename(ip))[0]
    for pose in POSES:
        set_pose(pose)
        tag='%s__%s__%s'%(base,BODY,pose[0])
        render_views(slot,tag)
        if os.environ.get('NOMET')!='1':
            res[tag]=metrics(item,slot,bl,disc); print('MET',tag,json.dumps(res[tag]))
    bpy.data.objects.remove(item)
json.dump(res,open(os.path.join(out_dir,'met_%s_%d.json'%(BODY,os.getpid())),'w'))
