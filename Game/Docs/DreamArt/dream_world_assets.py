# Planet Discover · Mundo dos Sonhos · kit de peças próprias (geradas 100% por script, sem arte reaproveitada).
# Uso: blender -b --factory-startup --python dream_world_assets.py -- <saida.fbx>
# Gera: portas ornamentadas (moldura + folha), degrau da escada espiral (com balaústre e voluta), moldura de
# ampulheta (placas com molduras, colunas torcidas, pés e remates), casulo orgânico (fios de seda + veias),
# 3 rochas de ilha flutuante (bordas erodidas, estratos) + raízes penduradas, painel ornamentado de parede,
# livro (capa + miolo), baú (corpo + tampa), chave ornamentada, viga chanfrada e uma sonda de eixos.
# Cada peça: bevels, normais com quinas vivas por ângulo, cor de vértice = oclusão (cavidades escuras) e
# alfa = máscara de aresta convexa (o shader acende um rim emissivo fino ali). LOD1 = decimate (~35%).
# Convenção: Blender Z-up; FBX exportado com bake_space_transform (Unity Y-up). Malhas centradas/na base.
import bpy, bmesh, math, random, sys
from mathutils import Vector, Matrix, Euler, noise
from mathutils.bvhtree import BVHTree

OUT = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else '/tmp/DreamKit.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
COL = bpy.context.scene.collection
STATS = []

def nz(p, s=1.0):
    return noise.noise(Vector(p) * s, noise_basis='PERLIN_ORIGINAL')

def fbm(p, s=1.0, octv=4):
    v, a, f = 0.0, 0.5, s
    for _ in range(octv):
        v += a * noise.noise(Vector(p) * f, noise_basis='PERLIN_ORIGINAL'); a *= 0.5; f *= 2.03
    return v

def ridged(p, s=1.0):
    return 1.0 - abs(noise.noise(Vector(p) * s, noise_basis='VORONOI_F2F1'))

def merge(dst, src, fix_normals=True):
    if fix_normals and src.faces:
        bmesh.ops.recalc_face_normals(src, faces=src.faces[:])
    me = bpy.data.meshes.new('tmp'); src.to_mesh(me); dst.from_mesh(me); bpy.data.meshes.remove(me); src.free()

def bevel_sharp(bm, offset, seg=2, angle=30.0):
    edges = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0.0) > math.radians(angle)]
    if edges and offset > 0:
        bmesh.ops.bevel(bm, geom=edges, offset=offset, offset_type='OFFSET', segments=seg, profile=0.5, affect='EDGES', clamp_overlap=True)

def M(loc=(0, 0, 0), rot=(0, 0, 0), scl=(1, 1, 1)):
    return Matrix.Translation(Vector(loc)) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Diagonal((scl[0], scl[1], scl[2], 1.0))

def box(dst, size, loc=(0, 0, 0), rot=(0, 0, 0), bev=0.03, seg=2):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0, matrix=M(loc, rot, size))
    if max(size) >= 0.9:   # faces grandes ganham vértices (a oclusão assada precisa de amostras no meio)
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=4, use_grid_fill=True)
    bevel_sharp(bm, min(bev, min(size) * 0.45), seg); merge(dst, bm)

def cyl(dst, r1, r2, h, loc=(0, 0, 0), rot=(0, 0, 0), segs=16, bev=0.02, seg=2):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=h, matrix=M(loc, rot))
    bevel_sharp(bm, min(bev, h * 0.45, min(r1, r2 if r2 > 0 else r1) * 0.45), seg); merge(dst, bm)

def sphere(dst, r, loc=(0, 0, 0), scl=(1, 1, 1), u=12, v=8):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=r, matrix=M(loc, (0, 0, 0), scl)); merge(dst, bm)

def lathe(dst, prof, segs=24, loc=(0, 0, 0), rot=(0, 0, 0), cap=True, wobble=None, scl=(1, 1, 1)):
    """prof: [(r,z)] de baixo pra cima. Gera anel fechado."""
    bm = bmesh.new(); rings = []
    mat = M(loc, rot, scl)
    for (r, z) in prof:
        ring = []
        for s in range(segs):
            a = s / segs * math.tau
            rr = r * (1.0 + (wobble(a, z) if wobble else 0.0))
            ring.append(bm.verts.new(mat @ Vector((math.cos(a) * rr, math.sin(a) * rr, z))))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for s in range(segs):
            a, b = rings[k][s], rings[k][(s + 1) % segs]; c, d = rings[k + 1][(s + 1) % segs], rings[k + 1][s]
            bm.faces.new((a, b, c, d))
    if cap:
        if prof[0][0] > 1e-4: bm.faces.new(list(reversed(rings[0])))
        if prof[-1][0] > 1e-4: bm.faces.new(rings[-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    merge(dst, bm)

def tube(dst, pts, radii, sides=6, twist=0.0, star=0.0, cap=True):
    """Tubo ao longo de pontos (Vector) com raio por ponto. star>0 = seção estrelada (coluna canelada)."""
    bm = bmesh.new(); rings = []; n = len(pts)
    prev_side = None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        side = prev_side if prev_side is not None else (Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0)))
        side = (side - t * side.dot(t)).normalized(); prev_side = side
        up = t.cross(side)
        ring = []
        for s in range(sides):
            a = s / sides * math.tau + twist * i
            rr = radii[i] * (1.0 + (star if s % 2 == 0 else -star))
            ring.append(bm.verts.new(p + (side * math.cos(a) + up * math.sin(a)) * rr))
        rings.append(ring)
    for k in range(n - 1):
        for s in range(sides):
            bm.faces.new((rings[k][s], rings[k][(s + 1) % sides], rings[k + 1][(s + 1) % sides], rings[k + 1][s]))
    if cap:
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    merge(dst, bm)

def torus(dst, R, r, loc=(0, 0, 0), rot=(0, 0, 0), seg=24, sides=8, arc=math.tau, squash=1.0):
    mat = M(loc, rot); pts = []; rad = []
    closed = arc >= math.tau - 1e-4
    cnt = seg if closed else seg + 1
    for i in range(cnt):
        a = i / seg * arc
        pts.append(mat @ Vector((math.cos(a) * R, 0, math.sin(a) * R * squash)))
        rad.append(r)
    if closed:
        bm = bmesh.new(); rings = []
        for i in range(seg):
            a = i / seg * arc; c = Vector((math.cos(a), 0, math.sin(a)))
            ring = []
            for s in range(sides):
                b = s / sides * math.tau
                q = c * (R + math.cos(b) * r); q.z *= squash
                q = q + Vector((0, math.sin(b) * r, 0))
                ring.append(bm.verts.new(mat @ q))
            rings.append(ring)
        for i in range(seg):
            for s in range(sides):
                j = (i + 1) % seg
                bm.faces.new((rings[i][s], rings[j][s], rings[j][(s + 1) % sides], rings[i][(s + 1) % sides]))
        merge(dst, bm)
    else:
        tube(dst, pts, rad, sides)

def finalize(bm, name, sharp=38.0, ao_dist=0.6, ao_rays=14, ao_strength=0.8, edge_k=2.5, tint=(1, 1, 1), lod=0.35, keep_lod=True):
    bm.normal_update()
    for f in bm.faces: f.smooth = True
    for e in bm.edges:
        e.smooth = not (e.is_manifold and e.calc_face_angle(0.0) > math.radians(sharp)) and e.is_manifold
    # oclusão ambiente por raios (cavidades escuras) + convexidade local (arestas vivas → máscara de rim)
    bvh = BVHTree.FromBMesh(bm)
    rnd = random.Random(7)
    dirs = []
    for i in range(ao_rays):
        u, v = rnd.random(), rnd.random()
        th = math.acos(math.sqrt(1 - u)); ph = v * math.tau
        dirs.append(Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th))))
    ao = {}; edge = {}
    for v in bm.verts:
        n = v.normal
        if n.length < 1e-6: ao[v.index] = 1; edge[v.index] = 0; continue
        t = n.orthogonal().normalized(); b = n.cross(t)
        occ = 0.0; inside = 0
        for d in dirs:
            w = (t * d.x + b * d.y + n * d.z).normalized()
            hit = bvh.ray_cast(v.co + n * (ao_dist * 0.02), w, ao_dist)
            if hit[0] is not None:
                if hit[1].dot(w) > 0.0: inside += 1          # bateu por dentro: vértice enterrado em outra peça
                else: occ += 1.0 - (hit[3] / ao_dist) * 0.6
        occ = 0.0 if inside * 2 > len(dirs) else occ / max(1, len(dirs) - inside)
        acc, c = 0.0, 0
        for e in v.link_edges:
            d = e.other_vert(v).co - v.co
            if d.length > 1e-7: acc += n.dot(d.normalized()); c += 1
        conv = acc / c if c else 0.0
        ao[v.index] = max(0.18, (1.0 - occ * ao_strength) * (1.0 - max(0.0, conv) * 0.5))
        edge[v.index] = min(1.0, max(0.0, -conv * edge_k))
    lay = bm.loops.layers.color.new('Col')
    for f in bm.faces:
        for l in f.loops:
            a = ao[l.vert.index]
            l[lay] = (a * tint[0], a * tint[1], a * tint[2], 1.0 - edge[l.vert.index])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    if me.color_attributes:
        me.color_attributes.active_color_index = 0; me.color_attributes.render_color_index = 0
    ob = bpy.data.objects.new(name + '_LOD0', me); COL.objects.link(ob)
    STATS.append((name + '_LOD0', len(me.vertices), len(me.polygons)))
    if keep_lod:
        ob1 = bpy.data.objects.new(name + '_LOD1', me); COL.objects.link(ob1)
        md = ob1.modifiers.new('dec', 'DECIMATE'); md.ratio = lod; md.use_collapse_triangulate = True
        STATS.append((name + '_LOD1', -1, int(len(me.polygons) * lod)))
    return ob

# ─────────────────────────── sonda de eixos (verifica a conversão no Unity) ───────────────────────────
def axis_probe():
    bm = bmesh.new()
    box(bm, (0.1, 0.1, 0.1), (1.0, 0, 0), bev=0); box(bm, (0.1, 0.1, 0.1), (0, 2.0, 0), bev=0); box(bm, (0.1, 0.1, 0.1), (0, 0, 3.0), bev=0)
    finalize(bm, 'AxisProbe', ao_rays=1, keep_lod=False)

# ─────────────────────────── porta ornamentada (moldura + folha) ───────────────────────────
def door_frame():
    bm = bmesh.new(); X = 1.08
    for sx in (-1, 1):
        x = sx * X
        box(bm, (0.46, 0.52, 0.28), (x, 0, 0.14), bev=0.05)            # plinto
        box(bm, (0.38, 0.44, 0.12), (x, 0, 0.34), bev=0.03)
        cyl(bm, 0.13, 0.11, 2.7, (x, 0, 1.75), segs=12, bev=0.01)      # fuste
        for k in range(8):                                             # caneluras salientes (rosca)
            a = k / 8 * math.tau
            box(bm, (0.035, 0.035, 2.5), (x + math.cos(a) * 0.125, math.sin(a) * 0.125, 1.75), bev=0.012, seg=1)
        torus(bm, 0.14, 0.035, (x, 0, 0.45), (math.pi / 2, 0, 0), seg=16, sides=6)
        torus(bm, 0.13, 0.03, (x, 0, 3.05), (math.pi / 2, 0, 0), seg=16, sides=6)
        box(bm, (0.4, 0.46, 0.16), (x, 0, 3.18), bev=0.04)              # capitel
        lathe(bm, [(0.0, 0), (0.12, 0), (0.17, 0.08), (0.12, 0.16), (0.0, 0.17)], 10, (x, 0, 3.26))
    box(bm, (2.66, 0.5, 0.2), (0, 0, 3.36), bev=0.05)                  # verga
    box(bm, (2.4, 0.42, 0.1), (0, 0, 3.5), bev=0.03)
    torus(bm, 1.0, 0.09, (0, 0, 3.5), (0, 0, 0), seg=28, sides=8, arc=math.pi)    # arco
    torus(bm, 0.82, 0.05, (0, 0, 3.5), (0, 0, 0), seg=24, sides=6, arc=math.pi)
    for k in range(9):                                                 # raios do sol-olho no tímpano
        a = math.pi * (k + 0.5) / 9
        box(bm, (0.05, 0.08, 0.42), (math.cos(a) * 0.5, 0, 3.5 + math.sin(a) * 0.5), (0, -(a - math.pi / 2), 0), bev=0.015, seg=1)
    sphere(bm, 0.17, (0, 0, 3.62), (1, 0.55, 1), 14, 8)
    box(bm, (0.26, 0.5, 0.34), (0, 0, 4.48), bev=0.05)                 # pedra-chave
    lathe(bm, [(0.0, 0), (0.1, 0), (0.14, 0.12), (0.03, 0.42), (0.0, 0.46)], 8, (0, 0, 4.64))   # remate em chama
    for sx in (-1, 1):
        lathe(bm, [(0.0, 0), (0.09, 0), (0.12, 0.1), (0.05, 0.22), (0.02, 0.36), (0.0, 0.38)], 8, (sx * 1.2, 0, 3.6))
    finalize(bm, 'DoorFrame', ao_dist=0.5)

def door_leaf():
    bm = bmesh.new(); W, H, T = 1.9, 3.05, 0.1
    box(bm, (W, T, H), bev=0.02)
    for sy in (-1, 1):
        y = sy * (T / 2 + 0.018)
        for (cx, cz, w, h) in ((-0.45, 0.75, 0.68, 1.15), (0.45, 0.75, 0.68, 1.15), (-0.45, -0.72, 0.68, 1.1), (0.45, -0.72, 0.68, 1.1)):
            box(bm, (w, 0.03, h), (cx, y, cz), bev=0.012, seg=1)                    # almofada
            box(bm, (w - 0.18, 0.05, h - 0.18), (cx, y + sy * 0.02, cz), bev=0.02)  # relevo
        for z in (1.32, 0.0, -1.32):                                                 # ferragens
            box(bm, (W * 0.96, 0.025, 0.09), (0, y + sy * 0.01, z), bev=0.008, seg=1)
            for k in range(7):
                sphere(bm, 0.03, (-0.8 + k * 0.266, y + sy * 0.025, z), (1, 1, 1), 6, 4)
        torus(bm, 0.12, 0.022, (0.72, y + sy * 0.05, -0.02), (0, 0, 0), seg=16, sides=6)   # argola
        sphere(bm, 0.06, (0.72, y + sy * 0.04, 0.1), (1, 0.6, 1), 8, 6)
    finalize(bm, 'DoorLeaf', ao_dist=0.25)

# ─────────────────────────── painel ornamentado de parede (salão) ───────────────────────────
def wall_panel():
    bm = bmesh.new(); W, D, H = 6.5, 0.6, 4.8
    box(bm, (W - 0.3, D, H - 0.6), (0, 0, 0), bev=0.04)
    box(bm, (W, D + 0.3, 0.4), (0, 0, -H / 2 + 0.2), bev=0.06)            # plinto
    box(bm, (W - 0.1, D + 0.18, 0.14), (0, 0, -H / 2 + 0.46), bev=0.04)
    box(bm, (W + 0.1, D + 0.36, 0.22), (0, 0, H / 2 - 0.11), bev=0.06)    # cornija
    box(bm, (W - 0.05, D + 0.2, 0.14), (0, 0, H / 2 - 0.3), bev=0.04)
    for sx in (-1, 0, 1):
        x = sx * (W / 2 - 0.3) if sx else 0
        if sx == 0: continue
        box(bm, (0.5, D + 0.26, H - 0.7), (x, 0, -0.05), bev=0.05)       # pilastras
        for k in range(3):
            box(bm, (0.08, D + 0.32, H - 1.3), (x - 0.14 + k * 0.14, 0, -0.05), bev=0.02, seg=1)
    for sy in (-1, 1):
        y = sy * (D / 2 + 0.02)
        for cx in (-1.45, 1.45):                                          # nichos em arco (moldura saliente)
            box(bm, (0.12, 0.08, 2.1), (cx - 0.85, y, -0.55), bev=0.02, seg=1)
            box(bm, (0.12, 0.08, 2.1), (cx + 0.85, y, -0.55), bev=0.02, seg=1)
            torus(bm, 0.85, 0.06, (cx, y, 0.5), (0, 0, 0), seg=18, sides=6, arc=math.pi)
            box(bm, (1.6, 0.02, 2.0), (cx, y - sy * 0.005, -0.55), bev=0.005, seg=1)
            sphere(bm, 0.14, (cx, y + sy * 0.05, 1.42), (1, 0.6, 1), 10, 6)
            box(bm, (1.8, 0.1, 0.12), (cx, y, -1.62), bev=0.03, seg=1)
        lathe(bm, [(0.0, 0), (0.3, 0), (0.34, 0.06), (0.2, 0.1), (0.0, 0.12)], 16, (0, y, 0.2), (sy * math.pi / 2, 0, 0))  # medalhão
        for k in range(8):
            a = k / 8 * math.tau
            box(bm, (0.06, 0.06, 0.32), (math.cos(a) * 0.48, y, 0.2 + math.sin(a) * 0.48), (0, -a + math.pi / 2, 0), bev=0.02, seg=1)
    finalize(bm, 'WallPanel', ao_dist=0.7)

# ─────────────────────────── degrau da escada espiral ───────────────────────────
def stair_step():
    bm = bmesh.new(); L, D, T = 2.6, 1.25, 0.36
    box(bm, (L, D, T * 0.72), (0, 0, T * 0.14), bev=0.04)
    box(bm, (L + 0.06, D + 0.08, 0.08), (0, 0, T / 2 - 0.04), bev=0.03)  # bocel
    box(bm, (L - 0.2, D - 0.25, 0.08), (0, 0, -T / 2 + 0.04), bev=0.02)
    pts = []; rad = []                                                   # voluta sob a ponta externa
    for i in range(22):
        t = i / 21; a = t * math.tau * 1.25; r = 0.42 * (1 - t * 0.75)
        pts.append(Vector((L / 2 - 0.35 - math.cos(a) * r * 0.6, 0, -T / 2 - 0.42 + math.sin(a) * r))); rad.append(0.07 * (1 - t * 0.6))
    tube(bm, pts, rad, 6)
    cyl(bm, 0.06, 0.05, 0.95, (L / 2 - 0.12, 0, T / 2 + 0.47), segs=8)    # balaústre
    torus(bm, 0.07, 0.022, (L / 2 - 0.12, 0, T / 2 + 0.06), (math.pi / 2, 0, 0), seg=10, sides=5)
    torus(bm, 0.06, 0.02, (L / 2 - 0.12, 0, T / 2 + 0.55), (math.pi / 2, 0, 0), seg=10, sides=5)
    sphere(bm, 0.13, (L / 2 - 0.12, 0, T / 2 + 1.04), (1, 1, 1.2), 10, 7)
    finalize(bm, 'StairStep', ao_dist=0.4)

# ─────────────────────────── moldura de ampulheta ───────────────────────────
def hourglass_frame():
    bm = bmesh.new()
    def plate(z0, up):
        s = 1 if up else -1
        lathe(bm, [(0.0, z0), (4.15, z0), (4.15, z0 + s * 0.18), (3.95, z0 + s * 0.24), (3.95, z0 + s * 0.38), (3.6, z0 + s * 0.46), (3.4, z0 + s * 0.6), (0.0, z0 + s * 0.6)] if up else
              [(0.0, z0 + s * 0.6), (3.4, z0 + s * 0.6), (3.6, z0 + s * 0.46), (3.95, z0 + s * 0.38), (3.95, z0 + s * 0.24), (4.15, z0 + s * 0.18), (4.15, z0), (0.0, z0)], 8)
        torus(bm, 4.18, 0.07, (0, 0, z0 + s * 0.09), (math.pi / 2, 0, 0), seg=32, sides=6)   # filete
        for k in range(16):                                                          # dentículos
            a = k / 16 * math.tau + 0.2
            box(bm, (0.22, 0.16, 0.16), (math.cos(a) * 4.0, math.sin(a) * 4.0, z0 + s * 0.31), (0, 0, a), bev=0.03, seg=1)
    plate(0.0, True); plate(15.0, False)
    for k in range(4):                                                               # colunas torcidas
        a = k * math.pi * 0.5 + 0.4; x, y = math.cos(a) * 3.7, math.sin(a) * 3.7
        pts = [Vector((x, y, 0.55 + i * (13.9 / 40))) for i in range(41)]
        rad = [0.3 + 0.08 * math.sin(i / 40 * math.pi * 6) ** 2 for i in range(41)]
        tube(bm, pts, rad, 8, twist=0.16, star=0.2)
        for z in (0.7, 7.5, 14.3):
            cyl(bm, 0.48, 0.48, 0.22, (x, y, z), segs=12, bev=0.05)
            torus(bm, 0.46, 0.07, (x, y, z), (math.pi / 2, 0, 0), seg=14, sides=6)
        lathe(bm, [(0.0, 0), (0.3, 0), (0.42, 0.25), (0.25, 0.6), (0.08, 1.0), (0.0, 1.15)], 10, (x, y, 15.6))   # remate
        sphere(bm, 0.5, (x, y, -0.25), (1, 1, 0.7), 12, 8)                           # pé em bola
        for c in range(3):                                                           # garras
            b = c / 3 * math.tau + a
            tube(bm, [Vector((x + math.cos(b) * 0.25, y + math.sin(b) * 0.25, 0.0)), Vector((x + math.cos(b) * 0.6, y + math.sin(b) * 0.6, -0.25)),
                      Vector((x + math.cos(b) * 0.72, y + math.sin(b) * 0.72, -0.5))], [0.12, 0.09, 0.03], 5)
    torus(bm, 3.75, 0.09, (0, 0, 7.5), (math.pi / 2, 0, 0), seg=40, sides=6)                  # cinta do gargalo
    for k in range(4):
        a = k * math.pi * 0.5 + 0.4 + math.pi / 4
        tube(bm, [Vector((math.cos(a) * 3.75, math.sin(a) * 3.75, 7.5)), Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, 7.5)), Vector((math.cos(a) * 0.75, math.sin(a) * 0.75, 7.5))], [0.08, 0.07, 0.06], 6)
    finalize(bm, 'HourglassFrame', ao_dist=1.5, sharp=45)

# ─────────────────────────── casulo orgânico ───────────────────────────
def cocoon():
    bm = bmesh.new()
    prof = []
    for i in range(34):
        t = i / 33; z = t * 16.5
        r = 5.4 * math.sin(math.pi * min(1, t * 1.05)) ** 0.8 * (1 - 0.25 * t)
        prof.append((max(0.0, r) + (0.12 if i == 0 else 0), z))
    prof[-1] = (0.0, 16.5)
    def wob(a, z):
        return 0.1 * fbm((math.cos(a) * 2, math.sin(a) * 2, z * 0.25), 1.0) + 0.05 * math.sin(a * 7 + z * 0.9) + 0.03 * ridged((math.cos(a) * 3, math.sin(a) * 3, z * 0.4))
    lathe(bm, prof, 48, wobble=wob)
    # fios de seda em espiral (saem um pouco da superfície)
    for s in range(7):
        pts, rad = [], []
        for i in range(60):
            t = i / 59; z = 0.6 + t * 15.0
            r = 5.4 * math.sin(math.pi * min(1, (z / 16.5) * 1.05)) ** 0.8 * (1 - 0.25 * z / 16.5) + 0.12
            a = s / 7 * math.tau + t * math.tau * (1.2 + 0.15 * s) * (1 if s % 2 else -1)
            pts.append(Vector((math.cos(a) * r, math.sin(a) * r, z))); rad.append(0.09 + 0.05 * math.sin(t * math.pi))
        tube(bm, pts, rad, 6)
    # raízes/fios que prendem o casulo ao chão
    rnd = random.Random(4)
    for k in range(9):
        a = k / 9 * math.tau + rnd.uniform(-0.2, 0.2)
        p0 = Vector((math.cos(a) * 3.0, math.sin(a) * 3.0, 1.2)); p2 = Vector((math.cos(a) * 6.8, math.sin(a) * 6.8, -0.1))
        p1 = (p0 + p2) * 0.5 + Vector((0, 0, 0.9))
        pts = [p0.lerp(p1, t * 2) if t < 0.5 else p1.lerp(p2, (t - 0.5) * 2) for t in [i / 9 for i in range(10)]]
        tube(bm, pts, [0.32 - i * 0.025 for i in range(10)], 6)
    finalize(bm, 'Cocoon', ao_dist=2.0, ao_strength=0.85, sharp=60)

# ─────────────────────────── ilhas de rocha flutuante (normalizadas: raio 1, topo z=0, prof. 1) ───────────────────────────
def island(name, seed):
    rnd = random.Random(seed); off = Vector((seed * 3.1, seed * 1.7, seed * 0.9))
    bm = bmesh.new(); segs = 96
    rimR = lambda a: 1.0 + 0.09 * fbm((math.cos(a) * 1.5 + off.x, math.sin(a) * 1.5 + off.y, off.z), 1.0, 4) + 0.04 * ridged((math.cos(a) * 4 + off.x, math.sin(a) * 4, 0))
    # perfil: topo plano (anéis internos), borda erodida com lábio, depois corpo afunilando até a ponta
    top_rings = [0.0, 0.2, 0.42, 0.62, 0.78, 0.9, 0.97]
    body = [(1.0, -0.03), (1.02, -0.07), (0.98, -0.12), (0.93, -0.18), (0.9, -0.25), (0.82, -0.33), (0.76, -0.42), (0.66, -0.52), (0.56, -0.62), (0.44, -0.72), (0.32, -0.82), (0.2, -0.9), (0.1, -0.96), (0.03, -1.0)]
    rings = []
    center = bm.verts.new((0, 0, 0.0))
    for ri, rr in enumerate(top_rings[1:] + [1.0]):
        ring = []
        for s in range(segs):
            a = s / segs * math.tau; R = rimR(a) * rr
            p = Vector((math.cos(a) * R, math.sin(a) * R, 0))
            p.z = 0.006 * fbm((p.x * 3 + off.x, p.y * 3 + off.y, 0), 1.0, 3) - (0.012 if rr >= 1.0 else 0)
            ring.append(bm.verts.new(p))
        rings.append(ring)
    for (rr, z) in body:
        ring = []
        for s in range(segs):
            a = s / segs * math.tau
            base = rimR(a) * rr
            d = Vector((math.cos(a), math.sin(a), 0))
            q = Vector((d.x * base, d.y * base, z)) + off
            ero = 0.22 * fbm(q * 2.2, 1.0, 5) + 0.12 * (ridged(q * 3.0) - 0.5) + 0.03 * math.sin(z * 38 + fbm(q * 4, 1.0, 2) * 6)   # facetas + estratos
            R = max(0.01, base * (1 + ero * (0.4 + 0.6 * (1 - rr))))
            zz = z + 0.06 * fbm(q * 3.0 + Vector((5, 5, 5)), 1.0, 3)
            ring.append(bm.verts.new((d.x * R, d.y * R, zz)))
        rings.append(ring)
    tip = bm.verts.new((0.05 * rnd.uniform(-1, 1), 0.05 * rnd.uniform(-1, 1), -1.08))
    for s in range(segs):
        bm.faces.new((center, rings[0][s], rings[0][(s + 1) % segs]))
    for k in range(len(rings) - 1):
        for s in range(segs):
            bm.faces.new((rings[k][s], rings[k + 1][s], rings[k + 1][(s + 1) % segs], rings[k][(s + 1) % segs]))
    for s in range(segs):
        bm.faces.new((rings[-1][s], tip, rings[-1][(s + 1) % segs]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # estalactites de rocha sob a ilha (silhueta dramática)
    for k in range(7):
        a = rnd.uniform(0, math.tau); rr = rnd.uniform(0.2, 0.6)
        zt = next((z for (r, z) in body if r <= rr + 0.1), -0.6) + 0.1
        L = rnd.uniform(0.25, 0.6)
        sb = bmesh.new()
        bmesh.ops.create_cone(sb, cap_ends=True, cap_tris=False, segments=7, radius1=rnd.uniform(0.05, 0.11), radius2=0.004, depth=L,
                              matrix=M((math.cos(a) * rr, math.sin(a) * rr, zt - L / 2), (math.pi + rnd.uniform(-0.25, 0.25), rnd.uniform(-0.25, 0.25), 0)))
        for v in sb.verts:
            v.co += Vector((nz(v.co * 9 + off), nz(v.co * 9 + off + Vector((3, 0, 0))), 0)) * 0.015
        merge(bm, sb)
    # lascas/pedras soltas presas na borda (silhueta quebrada)
    for k in range(9):
        a = rnd.uniform(0, math.tau); R = rimR(a)
        c = Vector((math.cos(a) * R * 0.97, math.sin(a) * R * 0.97, -0.05 - rnd.uniform(0, 0.12)))
        sb = bmesh.new(); bmesh.ops.create_icosphere(sb, subdivisions=1, radius=1.0, matrix=M(c, (rnd.random(), rnd.random(), rnd.random()), (rnd.uniform(0.04, 0.08), rnd.uniform(0.04, 0.08), rnd.uniform(0.05, 0.12))))
        merge(bm, sb)
    finalize(bm, name, ao_dist=0.25, ao_strength=0.85, sharp=50, lod=0.3)
    # raízes penduradas (objeto separado, sem colisão)
    rb = bmesh.new()
    for k in range(22):
        a = rnd.uniform(0, math.tau); rr = rnd.uniform(0.25, 0.85)
        prof_r = next((r for (r, z) in body if r <= rr), 0.3)
        zt = -0.1 - (1 - rr) * 0.75
        p = Vector((math.cos(a) * rr * 0.95, math.sin(a) * rr * 0.95, zt)); L = rnd.uniform(0.25, 0.9); pts = []; rad = []
        sway = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0)) * 0.12
        n = 9
        for i in range(n):
            t = i / (n - 1)
            pts.append(p + Vector((0, 0, -L * t)) + sway * (t * t) + Vector((nz((t * 3 + k, 0, 0)), nz((0, t * 3 + k, 1)), 0)) * 0.04 * t)
            rad.append(0.016 * (1 - t) + 0.002)
        tube(rb, pts, rad, 5)
        if rnd.random() < 0.6:   # galho lateral
            j = rnd.randint(2, 5); q = pts[j]; L2 = L * 0.4
            pts2 = [q + Vector((sway.y, -sway.x, -L2 * t)) * (1 if i else 0) * t for i, t in enumerate([i / 5 for i in range(6)])]
            pts2 = [q + (Vector((sway.y * 2, -sway.x * 2, -L2)) * (i / 5)) for i in range(6)]
            tube(rb, pts2, [0.008 * (1 - i / 5) + 0.0015 for i in range(6)], 4)
    finalize(rb, name + '_Roots', ao_rays=4, ao_dist=0.1, sharp=80, lod=0.5)

# ─────────────────────────── livro (capa + miolo), normalizado 1×1×1 (x largura, y espessura, z altura) ───────────────────────────
def book():
    bm = bmesh.new()
    for sy in (-1, 1):
        box(bm, (1.0, 0.09, 1.0), (0, sy * 0.455, 0), bev=0.025)                          # capas
        box(bm, (0.72, 0.02, 0.72), (0.04, sy * 0.505, 0), bev=0.008, seg=1)              # placa em relevo
        for cx, cz in ((-0.44, -0.44), (-0.44, 0.44), (0.44, -0.44), (0.44, 0.44)):       # cantoneiras
            box(bm, (0.13, 0.11, 0.13), (cx, sy * 0.46, cz), bev=0.02, seg=1)
        sphere(bm, 0.09, (0.04, sy * 0.52, 0), (1, 0.4, 1), 10, 6)
    lathe(bm, [(0.0, -0.5), (0.5, -0.5), (0.5, 0.5), (0.0, 0.5)], 16, (-0.47, 0, 0), (0, 0, 0), scl=(0.16, 1.02, 1))   # lombada arredondada
    for z in (-0.32, -0.1, 0.12, 0.34):
        box(bm, (0.05, 0.9, 0.05), (-0.53, 0, z), bev=0.015, seg=1)                       # nervuras
    box(bm, (0.2, 0.12, 0.1), (0.5, 0, 0), bev=0.02, seg=1)                                # fecho
    finalize(bm, 'BookCover', ao_dist=0.2)
    pb = bmesh.new()
    box(pb, (0.93, 0.82, 0.94), (0.02, 0, 0), bev=0.012, seg=1)
    for k in range(9):
        box(pb, (0.935, 0.004, 0.945), (0.02, -0.38 + k * 0.095, 0), bev=0.0, seg=1)
    finalize(pb, 'BookPages', ao_dist=0.15, ao_rays=8, lod=0.5)

# ─────────────────────────── baú (corpo + tampa) ───────────────────────────
def chest():
    bm = bmesh.new(); W, D, H = 1.3, 0.85, 0.8
    box(bm, (W, D, H), bev=0.04)
    for x in (-0.48, 0.48):
        box(bm, (0.1, D + 0.05, H + 0.02), (x, 0, 0), bev=0.02, seg=1)
    box(bm, (W + 0.05, D + 0.05, 0.08), (0, 0, -H / 2 + 0.06), bev=0.02, seg=1)
    box(bm, (W + 0.04, D + 0.04, 0.06), (0, 0, H / 2 - 0.04), bev=0.02, seg=1)
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(bm, (0.14, 0.14, H + 0.04), (sx * (W / 2 - 0.02), sy * (D / 2 - 0.02), 0), bev=0.03, seg=1)
            sphere(bm, 0.08, (sx * (W / 2 - 0.02), sy * (D / 2 - 0.02), -H / 2 - 0.05), (1, 1, 0.7), 8, 6)
    box(bm, (0.26, 0.06, 0.3), (0, -D / 2 - 0.03, 0.18), bev=0.02)                 # fechadura
    sphere(bm, 0.05, (0, -D / 2 - 0.07, 0.2), (1, 0.6, 1), 8, 6)
    for sx in (-1, 1):
        torus(bm, 0.11, 0.025, (sx * (W / 2 + 0.04), 0, 0.05), (0, 0, math.pi / 2), seg=12, sides=5)   # alças
    finalize(bm, 'ChestBody', ao_dist=0.35)
    lb = bmesh.new()
    prof = []
    for i in range(9):
        a = math.pi * i / 8
        prof.append((-math.cos(a) * 0.45, math.sin(a) * 0.2))
    # tampa abaulada: extrusão do perfil (y,z) ao longo de x
    bmv = []
    for sx in (-1, 1):
        row = [lb.verts.new((sx * 0.68, p[0], p[1])) for p in prof]; bmv.append(row)
    for i in range(len(prof) - 1):
        lb.faces.new((bmv[0][i], bmv[0][i + 1], bmv[1][i + 1], bmv[1][i]))
    lb.faces.new(list(reversed(bmv[0]))); lb.faces.new(bmv[1])
    bmesh.ops.recalc_face_normals(lb, faces=lb.faces[:])
    bevel_sharp(lb, 0.03, 2)
    for x in (-0.48, 0, 0.48):
        tube(lb, [Vector((x, -0.47 * math.cos(math.pi * i / 10), 0.215 * math.sin(math.pi * i / 10))) for i in range(11)], [0.035] * 11, 5)
    box(lb, (0.22, 0.05, 0.16), (0, -0.47, 0.0), bev=0.02, seg=1)
    finalize(lb, 'ChestLid', ao_dist=0.3)

# ─────────────────────────── chave ornamentada (anel no z=0, haste até z=-17) ───────────────────────────
def key():
    bm = bmesh.new()
    torus(bm, 3.0, 0.55, (0, 0, 0), (0, 0, 0), seg=40, sides=10)                     # anel (plano XZ)
    for k in range(4):                                                                 # quadrifólio interno
        a = k * math.pi / 2 + math.pi / 4
        torus(bm, 0.95, 0.22, (math.cos(a) * 1.2, 0, math.sin(a) * 1.2), (0, 0, 0), seg=20, sides=6)
    sphere(bm, 0.55, (0, 0, 0), (1, 0.7, 1), 14, 10)
    for k in range(8):
        a = k / 8 * math.tau
        lathe(bm, [(0.0, 0), (0.3, 0), (0.14, 0.7), (0.0, 0.85)], 6, (math.cos(a) * 3.5, 0, math.sin(a) * 3.5), (0, -a + math.pi / 2, 0))
    lathe(bm, [(0.0, -2.8), (0.75, -2.8), (0.9, -3.2), (0.55, -3.6), (0.45, -4.0), (0.6, -4.3), (0.45, -4.6), (0.45, -16.6), (0.6, -16.8), (0.6, -17.2), (0.0, -17.3)], 14)   # haste com colares
    for z in (-8.0, -11.0):
        torus(bm, 0.52, 0.12, (0, 0, z), (math.pi / 2, 0, 0), seg=16, sides=6)
    box(bm, (2.4, 0.6, 1.0), (1.4, 0, -15.6), bev=0.12)                                # palhetão
    box(bm, (0.6, 0.6, 0.5), (2.3, 0, -14.9), bev=0.08)
    box(bm, (1.8, 0.6, 0.7), (1.1, 0, -13.9), bev=0.1)
    box(bm, (0.5, 0.62, 0.35), (1.6, 0, -16.3), bev=0.06)
    finalize(bm, 'Key', ao_dist=1.0, sharp=50)

def beam():
    bm = bmesh.new()
    box(bm, (1.0, 1.0, 1.0), bev=0.14, seg=2)
    for sz in (-1, 1):
        box(bm, (1.12, 1.12, 0.06), (0, 0, sz * 0.47), bev=0.02, seg=1)
    finalize(bm, 'Beam', ao_dist=0.3, ao_rays=8)

def abyss_pillar():
    """Pilar quebrado do abismo (normalizado: raio 1, altura 2, centro z=0)."""
    bm = bmesh.new()
    def wob(a, z): return 0.06 * fbm((math.cos(a) * 2, math.sin(a) * 2, z), 1.0, 3) + (0.05 if (int(a / math.tau * 12) % 2) else 0)
    lathe(bm, [(1.15, -1.0), (1.15, -0.92), (1.0, -0.86), (1.0, 0.75), (1.1, 0.82), (1.1, 0.9), (0.95, 0.97), (0.0, 1.0)], 24, wobble=wob)
    finalize(bm, 'AbyssPillar', ao_dist=0.4)

axis_probe(); door_frame(); door_leaf(); wall_panel(); stair_step(); hourglass_frame(); cocoon()
island('IslandA', 11); island('IslandB', 23); island('IslandC', 37)
book(); chest(); key(); beam(); abyss_pillar()

bpy.ops.export_scene.fbx(filepath=OUT, use_selection=False, object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='OFF',
                         use_tspace=False, colors_type='LINEAR', apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         bake_space_transform=True, add_leaf_bones=False, bake_anim=False, use_custom_props=False, path_mode='AUTO')
for s in STATS: print('STAT', *s)
print('EXPORTED', OUT)
