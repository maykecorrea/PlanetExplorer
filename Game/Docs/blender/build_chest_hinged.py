import bpy,bmesh,sys,math
from mathutils import Vector, Matrix
T="/workspace/games/PlanetExplorer/Game/Assets/Resources"
OUT="/workspace/pe_chestmist_run/blender/treasure_chest_anu_hinged.fbx"
SEAM=0.97
argv=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
RENDER_DEG=float(argv[0]) if argv else -1
def texmat(name,tex):
    mat=bpy.data.materials.new(name); mat.use_nodes=True
    nt=mat.node_tree; bsdf=nt.nodes["Principled BSDF"]
    im=nt.nodes.new("ShaderNodeTexImage"); im.image=bpy.data.images.load(tex)
    nt.links.new(im.outputs[0], bsdf.inputs[0]); return mat
def comps(bm):
    seen=set(); out=[]
    for v in bm.verts:
        if v.index in seen: continue
        st=[v]; seen.add(v.index); c=[]
        while st:
            x=st.pop(); c.append(x)
            for e in x.link_edges:
                y=e.other_vert(x)
                if y.index not in seen: seen.add(y.index); st.append(y)
        out.append(c)
    return out
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=T+"/Models/Props/treasure_chest_anu.fbx")
src=[o for o in bpy.context.scene.objects if o.type=='MESH'][0]
MW=src.matrix_world.copy()
closedMat=texmat("treasure_chest_anu_mat",T+"/Textures/KharDun/treasure_chest_anu_albedo.png")
openMat=texmat("treasure_chest_anu_open_mat",T+"/Textures/Props/treasure_chest_anu_open_albedo.png")

bm=bmesh.new(); bm.from_mesh(src.data); bm.verts.ensure_lookup_table()
lididx=set()
for c in comps(bm):
    ys=[p.co.y for p in c]; mn,mx=min(ys),max(ys)
    if (mn+mx)/2>SEAM or (mx>1.2 and mn>0.5 and (mn+mx)/2>SEAM-0.08): lididx.update(p.index for p in c)
lidco=[bm.verts[i].co.copy() for i in lididx]
hinge=Vector((0.0, SEAM, min(c.z for c in lidco)))
lidmin=Vector((min(c.x for c in lidco),min(c.y for c in lidco),min(c.z for c in lidco)))
lidmax=Vector((max(c.x for c in lidco),max(c.y for c in lidco),max(c.z for c in lidco)))
def make_obj(name, mesh):
    o=bpy.data.objects.new(name, mesh); bpy.context.scene.collection.objects.link(o); return o
# base
bmb=bm.copy(); bmb.verts.ensure_lookup_table()
bmesh.ops.delete(bmb, geom=[bmb.verts[i] for i in lididx], context='VERTS')
mb=bpy.data.meshes.new("ChestBase"); bmb.to_mesh(mb)
base=make_obj("ChestBase", mb); base.matrix_world=MW; mb.materials.append(closedMat)
basev=[v.co for v in mb.vertices]
bmin=Vector((min(v.x for v in basev),min(v.y for v in basev),min(v.z for v in basev)))
bmax=Vector((max(v.x for v in basev),max(v.y for v in basev),max(v.z for v in basev)))
# lid (origin at hinge)
bml=bm.copy(); bml.verts.ensure_lookup_table()
bmesh.ops.delete(bml, geom=[v for v in bml.verts if v.index not in lididx], context='VERTS')
for v in bml.verts: v.co -= hinge
# lid underside cap (faces down, i.e. -Y), UV in the dark/gray inner panel region of the atlas
U0,U1,V0,V1=0.075,0.345,0.10,0.31
def quad(bmx, pts, uv, uvl):
    vs=[bmx.verts.new(p) for p in pts]; f=bmx.faces.new(vs)
    for l,(u,w) in zip(f.loops, uv): l[uvl].uv=(u,w)
    return f
uvl=bml.loops.layers.uv.active or bml.loops.layers.uv.new()
ins=0.04
x0,x1=lidmin.x+ins,lidmax.x-ins; z0,z1=lidmin.z+ins-hinge.z,lidmax.z-ins-hinge.z; yc=0.005
# lado de dentro da tampa: forro próprio (ChestLidLiner, filho da tampa) — moldura com bisel/rebites, couro
# azul-petróleo, friso dourado e medalhão com runa teal; texturas procedurais em liner/gen_tex.py
sys.path.insert(0,'/workspace/pe_chestmist_run/liner'); import liner_geo
ml=bpy.data.meshes.new("ChestLid"); bml.to_mesh(ml)
lid=make_obj("ChestLid", ml); lid.matrix_world=MW @ Matrix.Translation(hinge); ml.materials.append(closedMat)
LINER_TEX="/workspace/pe_chestmist_run/liner/tex/treasure_chest_anu_lid_liner_albedo.png"
linerMat=texmat("treasure_chest_anu_lid_liner_mat",LINER_TEX)
mlin=liner_geo.build("ChestLidLiner"); mlin.materials.append(linerMat)
liner=make_obj("ChestLidLiner", mlin); liner.matrix_world=lid.matrix_world.copy()
# interior liner: 4 inward walls + floor, inset, from floor to rim
bmi=bmesh.new(); uvi=bmi.loops.layers.uv.new()
ii=0.07
X0,X1=-0.85,0.85; Z0,Z1=-0.66,0.62; Y0,Y1=0.30,bmax.y-0.03
def wall(a,b,c,d): quad(bmi,[a,b,c,d],[(U0,V0),(U0,V1),(U1,V1),(U1,V0)],uvi)
V=Vector
wall(V((X0,Y0,Z1)),V((X0,Y1,Z1)),V((X1,Y1,Z1)),V((X1,Y0,Z1)))   # front wall, normal -z (inward)
wall(V((X1,Y0,Z0)),V((X1,Y1,Z0)),V((X0,Y1,Z0)),V((X0,Y0,Z0)))   # back wall
wall(V((X0,Y0,Z0)),V((X0,Y1,Z0)),V((X0,Y1,Z1)),V((X0,Y0,Z1)))   # left
wall(V((X1,Y0,Z1)),V((X1,Y1,Z1)),V((X1,Y1,Z0)),V((X1,Y0,Z0)))   # right
wall(V((X0,Y0,Z1)),V((X1,Y0,Z1)),V((X1,Y0,Z0)),V((X0,Y0,Z0)))   # floor, normal +y
bmesh.ops.recalc_face_normals(bmi, faces=bmi.faces)  # closed-ish box: points outward -> flip to inward
for f in bmi.faces: f.normal_flip()
mi=bpy.data.meshes.new("ChestInterior"); bmi.to_mesh(mi)
inter=make_obj("ChestInterior", mi); inter.matrix_world=MW; mi.materials.append(closedMat)
# loot from open model
bpy.ops.import_scene.fbx(filepath=T+"/Models/Props/treasure_chest_anu_open.fbx")
op=[o for o in bpy.context.selected_objects if o.type=='MESH'][0]
bmo=bmesh.new(); bmo.from_mesh(op.data)
def keep(f):
    c=f.calc_center_median()
    if not (abs(c.x)<0.84 and abs(c.z)<0.62 and 0.45<c.y<1.30): return False
    if c.z < -0.48 and c.y > 0.95: return False
    return True
bmesh.ops.delete(bmo, geom=[f for f in bmo.faces if not keep(f)], context='FACES')
# remove ilhas soltas que flutuam acima da pilha (lascas do interior da tampa do modelo aberto)
seenf=set(); drop=[]
for f in bmo.faces:
    if f.index in seenf: continue
    st=[f]; seenf.add(f.index); isl=[]
    while st:
        x=st.pop(); isl.append(x)
        for e in x.edges:
            for g in e.link_faces:
                if g.index not in seenf: seenf.add(g.index); st.append(g)
    if min(v.co.y for g in isl for v in g.verts) > 1.0: drop+=isl
print("RES dropped islands faces",len(drop))
bmesh.ops.delete(bmo, geom=drop, context='FACES')
mo=bpy.data.meshes.new("ChestLoot_treasure_chest_anu_open"); bmo.to_mesh(mo)
loot=make_obj("ChestLoot_treasure_chest_anu_open", mo); loot.matrix_world=op.matrix_world.copy(); mo.materials.clear(); mo.materials.append(openMat)
bpy.data.objects.remove(op); bpy.data.objects.remove(src)
print("RES hinge",tuple(round(x,3) for x in hinge),"lid",len(ml.vertices),"base",len(mb.vertices),"loot",len(mo.vertices),"bmax",tuple(round(x,3) for x in bmax))
root=bpy.data.objects.new("treasure_chest_anu_hinged", None); bpy.context.scene.collection.objects.link(root)
for o in (base,lid,inter,loot):
    m=o.matrix_world.copy(); o.parent=root; o.matrix_world=m
if RENDER_DEG<0:
    # Unity descarta o transform do nó raiz: deixa raiz e filhos sem rotação/escala
    # (rotação aplicada na malha; a tampa fica só transladada até a dobradiça) e
    # grava a unidade no FBX (UnitScaleFactor=100, igual ao treasure_chest_anu.fbx).
    import mathutils
    for o in (base,lid,inter,loot,liner):
        mw=o.matrix_world.copy(); loc=mw.to_translation()
        rs=mw.to_3x3().to_4x4()
        o.data.transform(rs)
        o.parent=None; o.matrix_world=mathutils.Matrix.Translation(loc)
        o.parent=root; o.matrix_parent_inverse=mathutils.Matrix.Identity(4); o.location=loc; o.rotation_euler=(0,0,0); o.scale=(1,1,1)
    # forro fica irmão da tampa no FBX (mesmo pivô); o ChestLidHinge o prende na tampa em runtime
    bpy.ops.object.select_all(action='DESELECT')
    for o in (root,base,lid,inter,loot,liner): o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'EMPTY','MESH'}, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
    print("RES exported", OUT)
else:
    # rotate lid about local X (lid local frame = mesh local; hinge at origin)
    lid.rotation_euler.x += math.radians(-RENDER_DEG)
    sc=bpy.context.scene
    sc.render.engine='BLENDER_WORKBENCH'; sc.display.shading.light='STUDIO'; sc.display.shading.color_type='TEXTURE'
    sc.display.shading.show_backface_culling=True
    sc.render.resolution_x=800; sc.render.resolution_y=600
    cam=bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera=cam
    for n,p in {"q":(2.6,-3.4,3.0),"front":(0.0,-4.2,2.6),"side":(4.2,0.3,1.6)}.items():
        cam.location=Vector(p); d=Vector((0,0,0.9))-cam.location
        cam.rotation_euler=d.to_track_quat('-Z','Y').to_euler()
        sc.render.filepath=f"/workspace/pe_chestmist_run/blender/hinged_{int(RENDER_DEG)}_{n}.png"; bpy.ops.render.render(write_still=True)
