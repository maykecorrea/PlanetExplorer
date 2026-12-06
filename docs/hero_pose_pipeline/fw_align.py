# fw_align.py — mede se os ossos de dedo do esqueleto ficam DENTRO dos dedos da malha (pré-requisito para pesos de dedo).
# Para cada junta 2/3/4 de Index..Pinky e Thumb: distância ao vértice mais próximo e se está dentro (ray parity via BVH normal).
import bpy, sys, json
from mathutils.bvhtree import BVHTree
ID = sys.argv[sys.argv.index("--")+1]
m = next(o for o in bpy.data.objects if o.type == 'MESH' and any(md.type == 'ARMATURE' for md in o.modifiers))
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); mw = m.matrix_world
dg = bpy.context.evaluated_depsgraph_get()
# BVH em repouso (coordenadas de v.co no mundo)
verts = [mw @ v.co for v in m.data.vertices]; polys = [list(p.vertices) for p in m.data.polygons]
bvh = BVHTree.FromPolygons(verts, polys)
out = {}
for SN in ("Right", "Left"):
    ds = []; ins = 0; n = 0
    for f in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
        for k in (2, 3, 4):
            p = arm.matrix_world @ arm.data.bones[f"mixamorig:{SN}Hand{f}{k}"].head_local
            loc, nrm, _, d = bvh.find_nearest(p)
            inside = loc is not None and (p - loc).dot(nrm) < 0
            ds.append(round(d * 100, 1)); ins += inside; n += 1
    out[SN] = dict(inside=f"{ins}/{n}", max_cm=max(ds), mean_cm=round(sum(ds)/len(ds), 1), d_cm=ds)
print("ALIGN", ID, json.dumps(out))
