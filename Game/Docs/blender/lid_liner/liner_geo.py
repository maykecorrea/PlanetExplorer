# Geometria do forro interno da tampa (bisel externo dourado, moldura com rebites, painel rebaixado de couro,
# friso dourado e medalhão da runa). Frame local da tampa: y para cima; a face visível aponta para -y.
import bmesh, math
from mathutils import Vector, Matrix
import sys; sys.path.insert(0, '/workspace/pe_chestmist_run/liner')
from liner_layout import *

def build(bm_mesh_name="ChestLidLiner"):
    import bpy
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    vs = [bm.verts.new((X0, Y_LIP, Z0)), bm.verts.new((X1, Y_LIP, Z0)), bm.verts.new((X1, Y_LIP, Z1)), bm.verts.new((X0, Y_LIP, Z1))]
    f = bm.faces.new(vs); f.normal_update()
    if f.normal.y > 0: f.normal_flip()
    face = f
    # depth > 0 = em relevo (para -y, na direção do observador)
    for t, d in [(CH_OUT, CH_OUT_DEPTH), (FRAME, 0.0), (CH_IN, CH_IN_DEPTH), (MARGIN, 0.0),
                 (BEAD_UP, BEAD_H), (BEAD_TOP, 0.0), (BEAD_DN, -BEAD_H)]:
        bmesh.ops.inset_region(bm, faces=[face], thickness=t, depth=d, use_even_offset=True, use_boundary=True)
    panel_y = face.verts[0].co.y
    # medalhão: disco levemente saliente com saia chanfrada
    N = 48; ytop = panel_y - 0.004
    ring_o = [bm.verts.new((CX + MED_R1 * math.cos(2 * math.pi * k / N), panel_y + 0.0005, CZ + MED_R1 * math.sin(2 * math.pi * k / N))) for k in range(N)]
    ring_i = [bm.verts.new((CX + MED_R0 * math.cos(2 * math.pi * k / N), ytop, CZ + MED_R0 * math.sin(2 * math.pi * k / N))) for k in range(N)]
    for k in range(N):
        a, b = k, (k + 1) % N
        q = bm.faces.new([ring_o[a], ring_o[b], ring_i[b], ring_i[a]]); q.normal_update()
        mid = (ring_o[a].co + ring_o[b].co) * 0.5 - Vector((CX, mid_y_dummy := ring_o[a].co.y, CZ))
        if q.normal.dot(Vector((mid.x, 0, mid.z))) < 0: q.normal_flip()
    cap = bm.faces.new(ring_i); cap.normal_update()
    if cap.normal.y > 0: cap.normal_flip()
    # rebites (cúpulas achatadas)
    for (rx, rz) in rivets():
        res = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=RIVET_R)
        for v in res['verts']:
            co = v.co.copy(); v.co = Vector((rx + co.x, Y_LIP - CH_OUT_DEPTH + co.y * 0.55, rz + co.z))
        for g in {fc for v in res['verts'] for fc in v.link_faces}: g.smooth = True
    bm.normal_update()
    # normais da face visível para -y (para baixo); conserta só faces horizontais viradas para cima
    up = [g for g in bm.faces if not g.smooth and g.normal.y > 0.7]
    assert not up, "faces viradas para cima: %d" % len(up)
    for g in bm.faces:
        for l in g.loops:
            l[uvl].uv = uv(l.vert.co.x, l.vert.co.z)
    me = bpy.data.meshes.new(bm_mesh_name); bm.to_mesh(me); bm.free()
    return me
