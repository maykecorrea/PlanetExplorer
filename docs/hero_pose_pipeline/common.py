import bpy, math, os
from mathutils import Vector, Matrix, Quaternion, Euler
from mathutils.bvhtree import BVHTree

arm = bpy.data.objects["Hero_Armature"]
A = arm.matrix_world.copy()
Ai = A.inverted()
sc = bpy.context.scene
MESH = bpy.data.objects["Hero_Male_Mesh"]
SWORD = [o for o in bpy.data.objects if o.name.startswith("Sword_of")][0]
SOCK = [o for o in bpy.data.objects if o.name.startswith("Sword_Grip")][0]
PB = arm.pose.bones
def P(n): return PB["mixamorig:" + n]
def upd(): bpy.context.view_layer.update()

# hero frame (Blender world): faces -Y, hero's right = -X, up = +Z
F = Vector((0, -1, 0)); R = Vector((-1, 0, 0)); U = Vector((0, 0, 1))

def reset_pose():
    for pb in PB:
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
    upd()

def W(pb):  # world matrix of pose bone
    return A @ pb.matrix
def head(pb): return W(pb).translation.copy()
def ydir(pb): return (W(pb).to_3x3() @ Vector((0, 1, 0))).normalized()
def tail(pb): return head(pb) + ydir(pb) * pb.length * A.to_scale()[0]

def set_world(pb, Wnew):
    pb.matrix = Ai @ Wnew
    upd()

def rot_about(pb, axis, deg, pivot=None):
    """rotate bone (and children follow) by deg about world axis through pivot (default: bone head)"""
    w = W(pb); p = head(pb) if pivot is None else pivot
    Rm = Matrix.Rotation(math.radians(deg), 4, axis.normalized())
    T = Matrix.Translation(p)
    set_world(pb, T @ Rm @ T.inverted() @ w)

def swing_to(pb, target_dir):
    cur = ydir(pb); tq = cur.rotation_difference(target_dir.normalized())
    w = W(pb); p = head(pb); T = Matrix.Translation(p)
    set_world(pb, T @ tq.to_matrix().to_4x4() @ T.inverted() @ w)

def twist(pb, deg):
    rot_about(pb, ydir(pb), deg)

def set_orient(pb, Rw3):
    """absolute world orientation (3x3), keep head position"""
    w = W(pb); p = w.translation.copy(); s = w.to_scale()
    M = Rw3.to_4x4() @ Matrix.Diagonal((s.x, s.y, s.z, 1)); M.translation = p
    set_world(pb, M)

def move_to(pb, pos):
    w = W(pb); w.translation = pos; set_world(pb, w)

def ang(a, b): return math.degrees(a.angle(b)) if a.length > 1e-9 and b.length > 1e-9 else 0.0

def two_bone(S, Wt, L1, L2, pole):
    """elbow/knee position for chain S->E->Wt"""
    v = Wt - S; d = v.length; d = min(max(d, abs(L1 - L2) + 1e-4), L1 + L2 - 1e-4)
    vh = v.normalized()
    a = (L1*L1 + d*d - L2*L2) / (2*L1*d); a = max(-1, min(1, a)); al = math.acos(a)
    n = pole - vh * pole.dot(vh)
    if n.length < 1e-6: n = Vector((0, 0, 1)).cross(vh)
    n.normalize()
    return S + (vh * math.cos(al) + n * math.sin(al)) * L1

# ----------------------------------------------------------------- rendering
def ensure_cams():
    tgt = bpy.data.objects.get("CamTarget(chest)")
    if tgt: tgt.location = (0, 0, 0.95)
    for n, a in (("CAM_Front", 0), ("CAM_ThreeQuarter", 45), ("CAM_Side", 90), ("CAM_Back", 180)):
        o = bpy.data.objects[n]; D = 3.2; ar = math.radians(a)
        o.location = (D*math.sin(ar), -D*math.cos(ar), 0.98)
    # side camera sees the sword (right) side: hero's right = -X, camera at +X looks at left side -> use -X for side
    bpy.data.objects["CAM_Side"].location = (-3.2, 0, 0.98)
    # hand closeup rigs
    for side in ("R", "L"):
        for k in ("a", "b", "c", "d"):
            n = f"CAM_Hand{side}{k}"
            if n not in bpy.data.objects:
                cd = bpy.data.cameras.new(n); cd.lens = 85
                o = bpy.data.objects.new(n, cd); sc.collection.objects.link(o)
                t = bpy.data.objects.new(f"HandTgt{side}{k}", None); sc.collection.objects.link(t)
                c = o.constraints.new('TRACK_TO'); c.target = t; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'

def render_set(tag, outdir, handR=None, handL=None, res=(540, 675)):
    os.makedirs(outdir, exist_ok=True)
    ensure_cams()
    sc.render.engine = 'BLENDER_EEVEE'; sc.eevee.taa_render_samples = 12
    sc.render.resolution_x, sc.render.resolution_y = res
    outs = []
    def shot(cam, name):
        sc.camera = cam; sc.render.filepath = f"{outdir}/{tag}_{name}.png"
        bpy.ops.render.render(write_still=True); outs.append(sc.render.filepath)
    for n in ("CAM_Front", "CAM_ThreeQuarter", "CAM_Side", "CAM_Back"):
        shot(bpy.data.objects[n], n.replace("CAM_", ""))
    sc.render.resolution_x, sc.render.resolution_y = 600, 600
    for side, hp in (("R", handR), ("L", handL)):
        if hp is None: continue
        # two views each: from front-outside and from behind-outside
        sg = -1 if side == "R" else 1
        offs = {"a": Vector((sg, -0.8, 0.35)), "b": Vector((sg, 0.9, 0.2)), "c": Vector((-sg, -1.0, 0.25)), "d": Vector((-sg*0.3, -0.3, 1.0))}
        for k, off in offs.items():
            cam = bpy.data.objects[f"CAM_Hand{side}{k}"]; t = bpy.data.objects[f"HandTgt{side}{k}"]
            t.location = hp; cam.location = hp + off.normalized() * 0.8
            shot(cam, f"hand{side}{k}")
    return outs

def sheet(files, out, cols):
    from PIL import Image
    ims = [Image.open(f) for f in files]
    w, h = ims[0].size
    rows = (len(ims) + cols - 1) // cols
    s = Image.new("RGB", (w*cols, h*rows))
    for i, im in enumerate(ims): s.paste(im.resize((w, h)), ((i % cols)*w, (i//cols)*h))
    s.save(out)
