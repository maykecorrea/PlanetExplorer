# fw_render.py — render dos closes da mão + métrica de rasgo (estiramento de arestas / triângulos virados) na região da mão
# uso: blender -b work.blend --python fw_render.py -- OUTDIR TAG
import bpy, sys, json, bmesh
from mathutils import Vector
OUT, TAG = sys.argv[sys.argv.index("--")+1:][:2]
sc = bpy.context.scene; sc.frame_set(1)
mesh = next(o for o in bpy.data.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers))
dg = bpy.context.evaluated_depsgraph_get()
ev = mesh.evaluated_get(dg).to_mesh()
rest = mesh.data
res = {}
for SN in ("Right", "Left"):
    gi = mesh.vertex_groups["mixamorig:" + SN + "Hand"].index
    fgi = {g.index for g in mesh.vertex_groups if g.name.startswith("mixamorig:" + SN + "Hand") and g.name != "mixamorig:" + SN + "Hand"}
    region = set()
    for v in rest.vertices:
        if any((g.group == gi or g.group in fgi) and g.weight > 0.05 for g in v.groups): region.add(v.index)
    sx = mesh.matrix_world.to_scale().x
    worst = 0; n_bad = 0; n = 0
    for e in rest.edges:
        a, b = e.vertices
        if a in region and b in region:
            L0 = (rest.vertices[a].co - rest.vertices[b].co).length
            L1 = (ev.vertices[a].co - ev.vertices[b].co).length
            if L0 > 1e-7:
                r = L1 / L0; n += 1; worst = max(worst, r, 1/r if r > 0 else 99)
                if r > 1.6 or r < 0.5: n_bad += 1
    flips = 0
    for p in rest.polygons:
        if all(vi in region for vi in p.vertices):
            vs = list(p.vertices)
            def nrm(M):
                c = [M.vertices[i].co for i in vs]; return (c[1]-c[0]).cross(c[2]-c[0])
            n0, n1 = nrm(rest), nrm(ev)
            # compara com a normal transformada pelo osso dominante é caro; usa critério local: área encolhida >90 % ou inversão vs vizinhança
            if n1.length < 0.1 * n0.length: flips += 1
    res[SN] = dict(edges=n, bad_edges=n_bad, worst_ratio=round(worst, 2), collapsed_faces=flips, region=len(region))
mesh.evaluated_get(dg).to_mesh_clear()
print("TEAR", TAG, json.dumps(res))
json.dump(res, open(f"{OUT}/{TAG}_tear.json", "w"), indent=1)
for n in ("CAM_HandRa", "CAM_HandRc", "CAM_HandLa", "CAM_HandLc"):
    if n in bpy.data.objects:
        sc.camera = bpy.data.objects[n]; sc.render.resolution_x, sc.render.resolution_y = 540, 675
        sc.render.filepath = f"{OUT}/{TAG}_{n[4:]}.png"; bpy.ops.render.render(write_still=True)
print("RENDERED", TAG)
