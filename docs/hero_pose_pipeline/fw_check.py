# fw_check.py -- <model.fbx> <outprefix> : dedos dobrados (fecha a mão ~punho) + métrica de rasgo + render das duas mãos
import bpy, sys, json, math
from mathutils import Vector, Matrix
p, OUT = sys.argv[sys.argv.index("--")+1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p, automatic_bone_orientation=False)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); mesh = next(o for o in bpy.data.objects if o.type == 'MESH')
sc = bpy.context.scene; PB = arm.pose.bones
# arma em T: dobra cada falange em volta do eixo perpendicular à palma (aprox.: eixo X local do osso), polegar menos
def curl(deg):
    for SN in ("Right", "Left"):
        for f in ("Index", "Middle", "Ring", "Pinky", "Thumb"):
            for k in (1, 2, 3):
                b = PB.get(f"mixamorig:{SN}Hand{f}{k}")
                if b is None: continue
                b.rotation_mode = 'XYZ'; b.rotation_euler = (math.radians(deg * (0.5 if f == "Thumb" else 1.0)), 0, 0)
import os; CD = float(os.environ.get("FW_CURL", "55")); curl(CD); bpy.context.view_layer.update()
def coords():
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); m = mesh.evaluated_get(dg).to_mesh()
    c = [v.co.copy() for v in m.vertices]; mesh.evaluated_get(dg).to_mesh_clear(); return c
EV = coords(); curl(0); EV0 = coords(); curl(CD); rest = mesh.data
res = {}
mw = mesh.matrix_world
for SN in ("Right", "Left"):
    hand = arm.matrix_world @ arm.data.bones[f"mixamorig:{SN}Hand"].head_local
    region = {v.index for v in rest.vertices if (mw @ v.co - hand).length < 0.20}
    n = bad = 0; worst = 1; moved = 0
    for e in rest.edges:
        a, b = e.vertices
        if a in region and b in region:
            L0 = (rest.vertices[a].co - rest.vertices[b].co).length; L1 = (EV[a] - EV[b]).length
            if L0 > 1e-7:
                r = L1 / L0; n += 1; worst = max(worst, r, 1/r if r > 0 else 99); bad += (r > 1.6 or r < 0.5)
    # deslocamento médio dos vértices da mão em relação à malha com dedos retos (quanto a mão fechou)
    ds = sorted(((EV[i] - EV0[i]).length * mw.to_scale().x for i in region))
    res[SN] = dict(edges=n, bad_edges=bad, worst_ratio=round(worst, 2), moved_p90_cm=round(ds[int(len(ds)*0.9)]*100, 2) if ds else 0)
print("FWCHECK", OUT, json.dumps(res)); json.dump(res, open(OUT + "_check.json", "w"))
# render
sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = 640; sc.render.resolution_y = 640
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 50
for SN in ("Right", "Left"):
    b = PB[f"mixamorig:{SN}HandMiddle1"]; c = arm.matrix_world @ b.head
    for tag, off in (("front", Vector((0, -0.38, 0.03))), ("top", Vector((0, -0.06, 0.38)))):
        cam.location = c + off; d = (c - cam.location).normalized(); cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = f"{OUT}_{SN}_{tag}.png"; bpy.ops.render.render(write_still=True)
