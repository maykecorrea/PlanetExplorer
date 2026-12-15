"""Renderiza no Blender (Cycles CPU) os arbustos secos gerados por shrub_geometry.py.
blender -b -P render_shrubs.py -- <pasta_texturas> <saida_png> <modo> [res_x res_y samples]
modo: "variants" (3 variacoes LOD0 lado a lado), "lods" (3 LODs da variacao 0), "closeup" (variacao 0, camera baixa e proxima)
"""
import sys, os, math
import bpy, mathutils
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, shrub_geometry as G
importlib.reload(G)

argv = sys.argv[sys.argv.index("--") + 1:]
TEX, OUT, MODE = argv[0], argv[1], argv[2]
RX = int(argv[3]) if len(argv) > 3 else 1400
RY = int(argv[4]) if len(argv) > 4 else 700
SAMPLES = int(argv[5]) if len(argv) > 5 else 48
BYTES = argv[6] if len(argv) > 6 else None
CACHE = G.load_bytes(BYTES) if BYTES else None


def get(v, l):
    if CACHE:
        return CACHE[G.Mesh and f"S{v+1}_L{l}_Wood"], CACHE[f"S{v+1}_L{l}_Leaf"]
    return G.build_shrub(v, l)


bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"
sc.cycles.samples = SAMPLES
sc.cycles.use_denoising = True
sc.cycles.max_bounces = 6
sc.render.resolution_x, sc.render.resolution_y = RX, RY
sc.render.image_settings.file_format = "PNG"
sc.render.filepath = OUT
sc.view_settings.view_transform = "AgX" if "AgX" in [v.identifier for v in bpy.types.ColorManagedViewSettings.bl_rna.properties["view_transform"].enum_items] else "Standard"

# mundo: ceu quente de deserto
w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
bg = w.node_tree.nodes["Background"]
sky = w.node_tree.nodes.new("ShaderNodeTexSky")
USE_SKY = False
try:
    if not USE_SKY: raise RuntimeError
    sky.sky_type = "NISHITA"; sky.sun_elevation = math.radians(38); sky.sun_rotation = math.radians(215); sky.sun_size = math.radians(1.2); sky.sun_intensity = 1.0
    w.node_tree.links.new(sky.outputs[0], bg.inputs[0])
except Exception:
    bg.inputs[0].default_value = (0.30, 0.45, 0.75, 1)
bg.inputs[1].default_value = 1.5


def img_node(nt, path, cs="sRGB"):
    n = nt.nodes.new("ShaderNodeTexImage")
    n.image = bpy.data.images.load(path); n.image.colorspace_settings.name = cs
    n.interpolation = "Smart" if False else "Linear"
    return n


def mat_leaf(atlas):
    m = bpy.data.materials.new("Leaf"); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tex = img_node(nt, atlas)
    col = nt.nodes.new("ShaderNodeVertexColor"); col.layer_name = "Col"
    mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1.0
    gain = nt.nodes.new("ShaderNodeMix"); gain.data_type = "RGBA"; gain.blend_type = "MULTIPLY"; gain.inputs[0].default_value = 1.0; gain.inputs[7].default_value = (1.25, 1.25, 1.25, 1)
    nt.links.new(col.outputs[0], gain.inputs[6])
    nt.links.new(tex.outputs[0], mul.inputs[6]); nt.links.new(gain.outputs[2], mul.inputs[7])
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(mul.outputs[2], diff.inputs[0])
    tr = nt.nodes.new("ShaderNodeBsdfTranslucent"); nt.links.new(mul.outputs[2], tr.inputs[0])
    mixt = nt.nodes.new("ShaderNodeMixShader"); mixt.inputs[0].default_value = 0.45
    nt.links.new(diff.outputs[0], mixt.inputs[1]); nt.links.new(tr.outputs[0], mixt.inputs[2])
    tp = nt.nodes.new("ShaderNodeBsdfTransparent")
    cut = nt.nodes.new("ShaderNodeMath"); cut.operation = "GREATER_THAN"; cut.inputs[1].default_value = 0.5
    nt.links.new(tex.outputs[1], cut.inputs[0])
    mx = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(cut.outputs[0], mx.inputs[0]); nt.links.new(tp.outputs[0], mx.inputs[1]); nt.links.new(mixt.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], out.inputs[0])
    return m


def mat_wood(bark):
    m = bpy.data.materials.new("Wood"); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tex = img_node(nt, bark)
    col = nt.nodes.new("ShaderNodeVertexColor"); col.layer_name = "Col"
    gain = nt.nodes.new("ShaderNodeMix"); gain.data_type = "RGBA"; gain.blend_type = "MULTIPLY"; gain.inputs[0].default_value = 1.0; gain.inputs[7].default_value = (1.25, 1.25, 1.25, 1)
    nt.links.new(col.outputs[0], gain.inputs[6])
    mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1.0
    nt.links.new(tex.outputs[0], mul.inputs[6]); nt.links.new(gain.outputs[2], mul.inputs[7])
    d = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(mul.outputs[2], d.inputs[0])
    nt.links.new(d.outputs[0], out.inputs[0])
    return m


def to_obj(gm, mat, loc, rot=0.0, scale=1.0):
    me = bpy.data.meshes.new(gm.name)
    me.from_pydata([(x, z, y) for (x, y, z) in gm.P], [], [(t[0], t[2], t[1]) for t in gm.T])
    me.update()
    uv = me.uv_layers.new(name="UVMap")
    ca = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="POINT")
    for i, c in enumerate(gm.C):
        ca.data[i].color = c
    for li, lp in enumerate(me.loops):
        uv.data[li].uv = gm.UV[lp.vertex_index]
    me.normals_split_custom_set_from_vertices([mathutils.Vector((n[0], n[2], n[1])) for n in gm.N])
    me.materials.append(mat)
    ob = bpy.data.objects.new(gm.name, me)
    sc.collection.objects.link(ob)
    ob.location = loc; ob.rotation_euler = (0, 0, rot); ob.scale = (scale,) * 3
    return ob


def ground(size=60):
    me = bpy.data.meshes.new("G"); 
    me.from_pydata([(-size, -size, 0), (size, -size, 0), (size, size, 0), (-size, size, 0)], [], [(0, 1, 2, 3)])
    ob = bpy.data.objects.new("Ground", me); sc.collection.objects.link(ob)
    m = bpy.data.materials.new("Sand"); m.use_nodes = True; nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    noise = nt.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 3.0; noise.inputs["Detail"].default_value = 8
    noise2 = nt.nodes.new("ShaderNodeTexNoise"); noise2.inputs["Scale"].default_value = 60.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (0.46, 0.17, 0.045, 1); ramp.color_ramp.elements[1].color = (0.70, 0.30, 0.09, 1)
    mapc = nt.nodes.new("ShaderNodeMapping")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    nt.links.new(tc.outputs["Object"], noise.inputs["Vector"]); nt.links.new(tc.outputs["Object"], noise2.inputs["Vector"])
    mx = nt.nodes.new("ShaderNodeMath"); mx.operation = "ADD"
    nt.links.new(noise.outputs["Fac"], mx.inputs[0]); nt.links.new(noise2.outputs["Fac"], mx.inputs[1]); mx.inputs[1].default_value = 0
    nt.links.new(noise.outputs["Fac"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.95
    ob.data.materials.append(m)
    return ob


def sun():
    ld = bpy.data.lights.new("Sun", "SUN"); ld.energy = 5.5; ld.angle = math.radians(1.5); ld.color = (1.0, 0.92, 0.80)
    ob = bpy.data.objects.new("Sun", ld); sc.collection.objects.link(ob)
    ob.rotation_euler = (math.radians(52), 0, math.radians(215 - 180 + 20))
    return ob


def camera(loc, target, lens=50):
    cd = bpy.data.cameras.new("Cam"); cd.lens = lens
    ob = bpy.data.objects.new("Cam", cd); sc.collection.objects.link(ob); sc.camera = ob
    ob.location = loc
    d = mathutils.Vector(target) - mathutils.Vector(loc)
    ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return ob


def mat_vcol():
    m = bpy.data.materials.new("VC"); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial"); col = nt.nodes.new("ShaderNodeVertexColor"); col.layer_name = "Col"
    d = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(col.outputs[0], d.inputs[0]); nt.links.new(d.outputs[0], out.inputs[0])
    return m


import random as _rnd
import old_shrub_port as OLD
atlas = os.path.join(TEX, "zoneA_shrub_leaf_atlas.png"); bark = os.path.join(TEX, "zoneA_shrub_bark.png")
ML, MW = mat_leaf(atlas), mat_wood(bark)
ground(); sun()
if MODE == "variants":
    for v in range(3):
        w_, l_ = get(v, 0)
        x = (v - 1) * 2.6
        to_obj(w_, MW, (x, 0, 0), 0.0, 1.8); to_obj(l_, ML, (x, 0, 0), 0.0, 1.8)
    camera((0.0, -8.5, 1.6), (0, 0, 1.0), 42)
elif MODE == "lods":
    for l in range(3):
        w_, l_ = get(0, l)
        x = (l - 1) * 2.6
        to_obj(w_, MW, (x, 0, 0), 0.0, 1.8); to_obj(l_, ML, (x, 0, 0), 0.0, 1.8)
    camera((0.0, -8.5, 1.6), (0, 0, 1.0), 42)
elif MODE in ("field", "field_old"):
    rr = _rnd.Random(11)
    olds = [OLD.build_old(303, 0), OLD.build_old(331, 1)]
    MV = mat_vcol()
    spots = []
    for i in range(16):
        spots.append(((rr.random() - 0.5) * 16, 2.0 + rr.random() * 22, rr.uniform(1.3, 2.5), rr.random() * 6.28))
    for (x, y, scl, rot) in spots:
        d = math.hypot(x - 0, y + 6.0)
        if MODE == "field_old":
            o = olds[int(abs(x * 7 + y * 3)) % 2]
            to_obj(o, MV, (x, y, 0), rot, scl)
        else:
            v = int(abs(x * 7 + y * 3)) % 3
            lod = 0 if d < 14 else (1 if d < 22 else 2)
            w_, l_ = get(v, lod)
            to_obj(w_, MW, (x, y, 0), rot, scl); to_obj(l_, ML, (x, y, 0), rot, scl)
    camera((0.0, -6.0, 1.5), (0.0, 8.0, 0.9), 36)
elif MODE == "closeup":
    w_, l_ = get(0, 0)
    to_obj(w_, MW, (0, 0, 0), 0.4, 2.0); to_obj(l_, ML, (0, 0, 0), 0.4, 2.0)
    camera((2.2, -5.0, 1.3), (0, 0, 1.0), 50)
bpy.ops.render.render(write_still=True)
print("rendered", OUT)
