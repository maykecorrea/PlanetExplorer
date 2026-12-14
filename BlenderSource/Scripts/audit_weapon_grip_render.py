
# Auditoria de empunhadura (DS-127): replica CharacterWeaponAttachmentController.InstantiateOnHandBoneCore no Blender
# (Unity LH: local X espelhado; Euler Unity = Ry*Rx*Rz) e renderiza idle / guarda do preset / ataque, 4 quadros.
# uso: blender -b -P audit_weapon_grip_render.py -- <Avatar.fbx> <out_dir> <grips.json> <arma.fbx> ...
import bpy, sys, os, math, json, numpy as np, mathutils
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]
body_path,out_dir,grips_path,weapons=a[0],a[1],a[2],a[3:]
GRIPS=json.load(open(grips_path))
ROOT='/var/tmp/pe_itemaudit/Game/Assets/Resources/'
H=ROOT+'Animations/Hero/'
IS_F=os.path.basename(body_path).startswith('Avatar_F')
BODY=os.path.splitext(os.path.basename(body_path))[0].replace('Avatar_','')
RX,RY=int(os.environ.get('RX','260')),int(os.environ.get('RY','300'))
sc=bpy.context.scene
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
bpy.ops.import_scene.fbx(filepath=body_path)
barm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; body=[o for o in bpy.data.objects if o.type=='MESH'][0]
for o in list(bpy.data.objects):
    if o not in (barm,body): bpy.data.objects.remove(o)
me=body.data; n=len(me.vertices); L=len(me.loops)
viz=me.color_attributes.new('Viz','FLOAT_COLOR','CORNER'); viz.data.foreach_set('color',np.tile(np.array([0.80,0.58,0.45,1],dtype=np.float32),L)); me.color_attributes.active_color=viz
def bone(nm,arm=barm):
    return [b for b in arm.pose.bones if b.name.split(':')[-1]==nm][0]
def bw(nm,arm=barm):
    return arm.matrix_world@bone(nm,arm).head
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

def wtype(name):
    # mesma ordem de WeaponMotionStyleCatalog.ResolveStyleForWeapon + tipo de montagem do controller
    p=name.lower()
    if p.startswith('esc_') or 'escudo' in p: return 'shield'
    if 'arco' in p: return 'bow'
    if 'orbe_safira' in p or 'grimorio' in p or 'gemeos' in p: return 'relic'
    if 'luva' in p: return 'glove'
    if 'pistola' in p: return 'pistol'
    if 'rifle' in p or 'engenheiro' in p or 'canhao' in p: return 'rifle'
    if 'leques' in p or 'meialua' in p or 'hibrida' in p: return 'dual'
    if 'cajado' in p or 'gemeos' in p or 'varinha' in p: return 'staff'
    if 'corsario' in p or 'lanca' in p: return 'polearm'
    if 'foice' in p or 'espada_2m' in p or 'void_greatsword' in p or 'grao_arquiteto' in p or 'quebradora' in p or 'mercenario' in p or 'machado' in p or 'w2m_' in p: return 'twohand'
    return 'onehand'
U='Pro_Melee_Axe_Pack_'; SS='Sword_and_Shield_Pack_sword and shield '
CLIPS={'glove':(U+'unarmed idle',None,'golpedaclassemonk'),
       'shield':('parado',SS+'idle',SS+'slash'),'onehand':('parado',SS+'idle (4)',SS+'slash (2)'),
       'twohand':(U+'standing idle',U+'standing idle looking ver. 1',U+'standing melee attack horizontal'),
       'bow':('IdleSOLDADOPARADO','Longbow_Locomotion_Pack_standing idle 01','Shooting Arrow'),
       'rifle':('IdleSOLDADOPARADO','Longbow_Locomotion_Pack_standing idle 01','Shooting Arrow'),
       'pistol':('IdleSOLDADOPARADO','Longbow_Locomotion_Pack_standing idle 01','Shooting Arrow'),
       'dual':('Capoeira_Pack_ginga variation 3','Capoeira_Pack_ginga variation 2','Capoeira_Pack_meia lua de compasso'),
       'staff':('parado','IdleSOLDADOPARADO','magic cast 1'),'relic':('parado','IdleSOLDADOPARADO','magic cast 1'),
       'polearm':(U+'standing idle looking ver. 2',U+'standing idle',U+'standing melee attack backhand')}
def poses(t):
    rel,own,atk=CLIPS[t]
    out=[('tpose',None,0)] if os.environ.get('TPOSE')=='1' else []
    # 'parado' (rig A-pose) não retargeta bem no Blender -> idle relaxado equivalente do avatar
    if rel=='parado': rel='Idle_Parado_'+('Feminino' if IS_F else 'Masculino')
    out+=[('idle',H+rel+'.fbx',0.35)]
    if t not in ('shield','twohand','bow','rifle','pistol'): out.append(('guarda',H+'Idle_Combate_Guarda.fbx',0.3))
    if own: out.append(('preset',H+own+'.fbx',0.3))
    out.append(('ataque',H+atk+'.fbx',0.45))
    return [p for p in out if p[1] is None or os.path.exists(p[1])]
M=np.diag([-1.0,1.0,1.0])
def euler_u(x,y,z):
    x,y,z=map(math.radians,(x,y,z))
    Rx=np.array([[1,0,0],[0,math.cos(x),-math.sin(x)],[0,math.sin(x),math.cos(x)]])
    Ry=np.array([[math.cos(y),0,math.sin(y)],[0,1,0],[-math.sin(y),0,math.cos(y)]])
    Rz=np.array([[math.cos(z),-math.sin(z),0],[math.sin(z),math.cos(z),0],[0,0,1]])
    return Ry@Rx@Rz
GC={}
if os.environ.get('GRIPC'): GC=json.load(open(os.environ['GRIPC']))
def place(wobj,F,t,key):
    g=GRIPS[t] if key not in GRIPS else GRIPS[key]
    if key in GC: F=F-np.array([GC[key][0],0.0,GC[key][1]])[None,:]   # centro do cabo -> pivô (coords FBX: x=cx, z=-cy)
    bn={'shield':'LeftForeArm','bow':'LeftHand'}.get(t,'RightHand')
    pb=bone(bn); Wm=barm.matrix_world@pb.matrix
    loc,rot,_=Wm.decompose(); Rh=np.array(rot.to_matrix()); ph=np.array(loc)
    s=g['scale_f'] if IS_F else g['scale_m']
    p=np.array(g['pos_f'] if IS_F and 'pos_f' in g else g['pos'])
    R=euler_u(*g['euler'])
    if 'pre_euler' in g: R=euler_u(*g['pre_euler'])@R
    Rb=M@R@M; q=(M@p)[None,:]+(s*F)@Rb.T
    Vw=ph[None,:]+q@Rh.T
    wobj.data.vertices.foreach_set('co',Vw.astype(np.float32).ravel()); wobj.data.update()
    return Vw
s_=sc; s_.render.engine='BLENDER_WORKBENCH'
sh=s_.display.shading; sh.light='STUDIO'; sh.color_type='VERTEX'; sh.show_cavity=True; sh.cavity_type='BOTH'
s_.render.resolution_x=RX; s_.render.resolution_y=RY; s_.view_settings.view_transform='Standard'
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); s_.collection.objects.link(cam); s_.camera=cam; cam.data.type='ORTHO'; cam.data.clip_end=50
def shoot(center,osz,yaw,pitch,path):
    r=math.radians(yaw); p=math.radians(pitch)
    d=mathutils.Vector((math.sin(r)*math.cos(p),-math.cos(r)*math.cos(p),math.sin(p)))
    cam.location=center+d*4; cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler(); cam.data.ortho_scale=osz
    s_.render.filepath=path; bpy.ops.render.render(write_still=True)
os.makedirs(os.path.join(out_dir,'tiles'),exist_ok=True)
res={}
for wp in weapons:
    name=os.path.splitext(os.path.basename(wp))[0]; t=wtype(name)
    before=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=wp)
    new=[o for o in bpy.data.objects if o not in before]
    dg=bpy.context.evaluated_depsgraph_get()
    Vs=[];Fs=[];off=0
    for o in new:
        if o.type!='MESH': continue
        oe=o.evaluated_get(dg); mm=oe.to_mesh()
        Vs.append(np.array([o.matrix_world@v.co for v in mm.vertices])); Fs+= [tuple(i+off for i in p.vertices) for p in mm.polygons]; off+=len(mm.vertices); oe.to_mesh_clear()
    for o in new: bpy.data.objects.remove(o)
    Vb=np.concatenate(Vs); F=np.c_[Vb[:,0],Vb[:,2],-Vb[:,1]]   # Blender -> FBX local (Y-up)
    wm=bpy.data.meshes.new(name); wm.from_pydata(Vb.tolist(),[],[list(f) for f in Fs]); wobj=bpy.data.objects.new(name,wm); sc.collection.objects.link(wobj)
    vc=wm.color_attributes.new('Viz','FLOAT_COLOR','CORNER'); vc.data.foreach_set('color',np.tile(np.array([0.85,0.25,0.25,1],dtype=np.float32),len(wm.loops))); wm.color_attributes.active_color=vc
    for pose in poses(t):
        set_pose(pose); Vw=place(wobj,F,t,name)
        tag='%s__%s__%s'%(name,BODY,pose[0])
        hb={'shield':'LeftForeArm','bow':'LeftHand'}.get(t,'RightHand')
        hand=bw(hb); hand2=bw('LeftHand' if hb!='RightHand' else 'RightHand')
        P=np.vstack([Vw,np.array([list(bw('Head')),list(bw('Hips')),list(bw('LeftFoot'))*0+list(bw('Hips')-mathutils.Vector((0,0,0.5)))])])
        c=mathutils.Vector((P.max(0)+P.min(0))/2); ext=np.ptp(P,0); osz=max(ext[2],ext[0],ext[1])*1.1
        shoot(c,osz,0,0,os.path.join(out_dir,'tiles',tag+'_front.png'))
        shoot(c,osz,90,0,os.path.join(out_dir,'tiles',tag+'_q34.png'))
        hc=hand+(bw('RightHandMiddle1' if hb=='RightHand' else 'LeftHandMiddle1')-hand)*0.5 if hb!='LeftForeArm' else bw('LeftForeArm')*0.5+bw('LeftHand')*0.5
        shoot(hc,0.30 if t!='shield' else 0.6,35,15,os.path.join(out_dir,'tiles',tag+'_side.png'))
        shoot(hc,0.30 if t!='shield' else 0.6,215,-10,os.path.join(out_dir,'tiles',tag+'_back.png'))
        # métricas: distância do cabo ao centro da palma e penetração da arma no corpo (fora mão/dedos)
        dgb=bpy.context.evaluated_depsgraph_get(); be=body.evaluated_get(dgb); bm_=be.to_mesh()
        BV=np.array([body.matrix_world@v.co for v in bm_.vertices]); bt=BVHTree.FromPolygons([tuple(v) for v in BV],[tuple(p.vertices) for p in bm_.polygons]); be.to_mesh_clear()
        wt=BVHTree.FromPolygons([tuple(v) for v in Vw],Fs)
        palm=np.array(hc)
        loc,_,_,dpalm=wt.find_nearest(mathutils.Vector(palm))
        handzone=lambda p:min((p-np.array(bw(k))).dot(p-np.array(bw(k))) for k in ('RightHand','LeftHand','LeftForeArm'))<0.12**2
        pen=0
        for v in Vw[::3]:
            l2,nn,_,dd=bt.find_nearest(mathutils.Vector(v),0.05)
            if l2 is not None and (mathutils.Vector(v)-l2).dot(nn)<-0.004 and not handzone(np.array(l2)): pen+=1
        res[tag]=dict(type=t,palm_mm=round(1000*(dpalm if dpalm is not None else 9),1),pen=pen)
        print('WMET',tag,json.dumps(res[tag]))
    bpy.data.objects.remove(wobj)
json.dump(res,open(os.path.join(out_dir,'wmet_%s_%d.json'%(BODY,os.getpid())),'w'))
