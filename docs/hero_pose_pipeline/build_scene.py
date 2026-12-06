# Monta a cena de pose de UM personagem a partir do inventário do jogo (loadouts.json, CharacterLoadoutDump no Unity):
# modelo FBX + armas com o encaixe REAL do jogo (osso, posição, rotação, escala), texturas, chão, luzes, câmeras (4 vistas + closes das mãos).
# uso: blender -b --python build_scene.py -- <profile_id>   -> /var/tmp/hero_pose_authored/work/<id>/scene.blend
import bpy, sys, json, os, math, glob
from mathutils import Matrix, Vector, Quaternion
A = "/var/tmp/pe_heropose/Game/Assets/Resources"
ID = sys.argv[sys.argv.index("--")+1]
L = {e["id"]: e for e in json.load(open("/var/tmp/hero_pose_authored/loadouts.json"))}[ID]
OUT = f"/var/tmp/hero_pose_authored/work/{ID}/scene.blend"; os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
def imp(p):
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=p)
    return [o for o in bpy.data.objects if o not in before]
objs = imp(f"{A}/{L['model']}.fbx")
arm = [o for o in objs if o.type == 'ARMATURE'][0]; arm.name = "Hero_Armature"; arm.data.name = "Hero_Armature"
meshes = [o for o in objs if o.type == 'MESH']
mesh = max(meshes, key=lambda o: len(o.data.vertices)); mesh.name = "Hero_Male_Mesh"
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
if arm.animation_data: arm.animation_data.action = None
for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0)
bpy.context.view_layer.update()

def find_tex(model, kind):
    base = os.path.basename(model)
    if base == "Hero_Male_Base": return glob.glob(f"{A}/Textures/HeroPBR_V2/hero_male_v2_{kind}.png")
    if base == "Hero_Female_Base": return glob.glob(f"{A}/Textures/HeroPBR_V2/hero_female_v2_{kind}.png")
    return glob.glob(f"{A}/{os.path.dirname(model)}/Textures/{base}_{kind}.png")
def mat(name, alb, nrm=None, metal=0.2, rough=0.55):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    if alb:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(alb); nt.links.new(t.outputs[0], b.inputs["Base Color"])
    if nrm:
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(nrm); n.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(n.outputs[0], nm.inputs[1]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    return m
alb = find_tex(L["model"], "albedo"); nrm = find_tex(L["model"], "normal")
if alb:
    mh = mat("CharMat", alb[0], nrm[0] if nrm else None)
    for o in meshes: o.data.materials.clear(); o.data.materials.append(mh)

# ---- armas no encaixe do jogo: Unity(LH) -> Blender, como em build_blend.py (validado na espada do Kael)
Q = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0))).to_4x4(); S = Matrix(((-1, 0, 0), (0, 1, 0), (0, 0, 1))).to_4x4(); C = Q @ S
names = {"EquippedWeapon_R": ("Sword_of_R", "Sword_Grip_Socket_R"), "EquippedWeapon_L": ("Weapon_L", "Grip_Socket_L"), "EquippedShield_L": ("Shield_L", "Shield_Socket_L")}
for w in L["weapons"]:
    if not w["path"]: continue
    on, sn = names[w["slot"]]
    x, y, z, ww = w["localRot"]; Lm = Quaternion((ww, x, y, z)).to_matrix().to_4x4(); Lm.translation = Vector(w["localPosM"])
    Lb = C @ Lm @ C.inverted()
    bw = arm.matrix_world @ arm.pose.bones[w["bone"]].matrix
    hl, hr, _ = bw.decompose()
    Heq = Matrix.Translation(hl) @ (hr.to_matrix().to_4x4() @ Q.inverted())
    s = w["worldScale"]
    sock = bpy.data.objects.new(sn, None); sc.collection.objects.link(sock); sock.empty_display_size = 0.1
    sock.parent = arm; sock.parent_type = 'BONE'; sock.parent_bone = w["bone"]
    sock.matrix_world = Heq @ Lb @ Matrix.Diagonal((abs(s[0]), abs(s[1]), abs(s[2]), 1))
    wobjs = imp(f"{A}/{w['path']}.fbx")
    wm = [o for o in wobjs if o.type == 'MESH']
    for o in wobjs:
        if o.type != 'MESH' and o.parent is None and o not in wm: pass
    for i, o in enumerate(wm):
        mw = o.matrix_world.copy(); o.parent = sock; o.matrix_parent_inverse = Matrix.Identity(4); o.matrix_basis = mw
        o.name = on if i == 0 else f"{on}_part{i}"
        key = os.path.basename(w["path"])
        ta = glob.glob(f"{A}/Textures/Weapons/{key}_albedo.png") + glob.glob(f"{A}/Textures/Weapons/{key}_texture_diffuse.png")
        if ta: o.data.materials.clear(); o.data.materials.append(mat("W_" + key, ta[0], None, 0.6, 0.35))
    for o in wobjs:
        if o.type == 'EMPTY' and not o.children: bpy.data.objects.remove(o, do_unlink=True)

# ---- chão, luzes, câmeras
bpy.ops.mesh.primitive_plane_add(size=20); fl = bpy.context.active_object; fl.name = "Floor_ref(Y=0)"
fm = bpy.data.materials.new("Floor"); fm.use_nodes = True; fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.12, 0.14, 1); fl.data.materials.append(fm)
tgt = bpy.data.objects.new("CamTarget(chest)", None); sc.collection.objects.link(tgt); tgt.location = (0, 0, 1.0)
def track(o, t):
    c = o.constraints.new('TRACK_TO'); c.target = t; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
def light(name, loc, e, size, col=(1, 1, 1)):
    d = bpy.data.lights.new(name, 'AREA'); d.energy = e; d.size = size; d.color = col
    o = bpy.data.objects.new(name, d); sc.collection.objects.link(o); o.location = loc; track(o, tgt)
light("Key", (-2.2, -2.6, 3.0), 900, 2.0); light("Fill", (2.6, -1.8, 1.8), 300, 2.5, (0.85, 0.9, 1.0)); light("Rim", (0.5, 3.0, 2.8), 700, 1.5, (1.0, 0.95, 0.85))
wd = bpy.data.worlds.new("World"); sc.world = wd; wd.use_nodes = True
wd.node_tree.nodes["Background"].inputs[0].default_value = (0.25, 0.27, 0.3, 1); wd.node_tree.nodes["Background"].inputs[1].default_value = 0.6
def cam(name, t, lens=50):
    cd = bpy.data.cameras.new(name); cd.lens = lens; o = bpy.data.objects.new(name, cd); sc.collection.objects.link(o); track(o, t); return o
for n in ("CAM_Front", "CAM_ThreeQuarter", "CAM_Side", "CAM_Back"): cam(n, tgt)
for side in "RL":
    for k in "abcd":
        t = bpy.data.objects.new(f"HandTgt{side}{k}", None); sc.collection.objects.link(t); cam(f"CAM_Hand{side}{k}", t, 85)
sc.render.fps = 30; sc.render.fps_base = 1.0
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("SCENE", ID, OUT, "weapons", [(w["slot"], w["path"], w["bone"]) for w in L["weapons"]], "tex", bool(alb))
