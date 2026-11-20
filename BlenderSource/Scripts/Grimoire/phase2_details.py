import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Matrix, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.append(SCRIPT_DIR)

from phase1_blockout import (
    BLEND_OUT, W, H, T, HALF_W, HALF_H, COVER_THICK,
    get_or_create_collection, make_placeholder_mat,
    finalize_lowpoly_obj, add_extruded_polygon_z, add_box,
)

# ==============================================================================
# FASE 2 — DETALHES HARD-SURFACE (SÍMBOLO CENTRAL, CIRCUITOS NEON, MICROCHIPS E CABOS)
# ==============================================================================

Z_TOP_RECESS = T - COVER_THICK + 0.0075  # 0.0615 (superfície rebaixada da capa frontal)
CX = 0.004                                # centro visual X do painel da capa frontal


def add_strip_2d(bm, pts_xy, width, z0, z1, closed=False):
    """Cria uma trilha poligonal fina (sem z-fighting) seguindo um caminho 2D em XY."""
    hw = width * 0.5
    n = len(pts_xy)
    if n < 2:
        return
    segs = n if closed else (n - 1)
    for i in range(segs):
        p0 = Vector(pts_xy[i])
        p1 = Vector(pts_xy[(i + 1) % n])
        d = p1 - p0
        if d.length < 1e-6:
            continue
        dir_n = d.normalized()
        perp = Vector((-dir_n.y, dir_n.x)) * hw
        # estende levemente nos vértices para cantos limpos sem frestas
        ext = dir_n * (hw * 0.85)
        q0 = p0 - ext
        q1 = p1 + ext
        quad = [
            (q0.x - perp.x, q0.y - perp.y),
            (q1.x - perp.x, q1.y - perp.y),
            (q1.x + perp.x, q1.y + perp.y),
            (q0.x + perp.x, q0.y + perp.y),
        ]
        add_extruded_polygon_z(bm, quad, z0, z1)


def add_strip_spine(bm, pts_yz, width, x_base, depth=0.0014):
    """Cria trilhas neon finas na face externa da lombada (plano YZ em x_base)."""
    hw = width * 0.5
    for i in range(len(pts_yz) - 1):
        p0 = Vector(pts_yz[i])
        p1 = Vector(pts_yz[i + 1])
        d = p1 - p0
        if d.length < 1e-6:
            continue
        dn = d.normalized()
        perp = Vector((-dn.y, dn.x)) * hw
        ext = dn * (hw * 0.8)
        q0 = p0 - ext
        q1 = p1 + ext
        corners_yz = [
            (q0.x - perp.x, q0.y - perp.y),
            (q1.x - perp.x, q1.y - perp.y),
            (q1.x + perp.x, q1.y + perp.y),
            (q0.x + perp.x, q0.y + perp.y),
        ]
        v_in  = [bm.verts.new((x_base, y, z)) for y, z in corners_yz]
        v_out = [bm.verts.new((x_base - depth, y, z)) for y, z in corners_yz]
        bm.faces.new(v_in)
        bm.faces.new(list(reversed(v_out)))
        for k in range(4):
            kn = (k + 1) % 4
            bm.faces.new((v_in[k], v_in[kn], v_out[kn], v_out[k]))


def add_lowpoly_tube(bm, pts_3d, radius=0.0038, sides=8):
    """Cria um cabo low-poly contínuo (tubo poligonal com junções mitered suaves)."""
    rings = []
    n = len(pts_3d)
    for i, p in enumerate(pts_3d):
        v = Vector(p)
        if i == 0:
            tangent = (Vector(pts_3d[1]) - v).normalized()
        elif i == n - 1:
            tangent = (v - Vector(pts_3d[n - 2])).normalized()
        else:
            t0 = (v - Vector(pts_3d[i - 1])).normalized()
            t1 = (Vector(pts_3d[i + 1]) - v).normalized()
            tangent = (t0 + t1).normalized()
            if tangent.length < 1e-4:
                tangent = t1

        ref = Vector((0, 1, 0)) if abs(tangent.y) < 0.85 else Vector((1, 0, 0))
        u = tangent.cross(ref).normalized()
        w = tangent.cross(u).normalized()

        ring = []
        for s in range(sides):
            ang = 2.0 * math.pi * s / sides
            pt = v + (u * math.cos(ang) + w * math.sin(ang)) * radius
            ring.append(bm.verts.new(pt))
        rings.append(ring)

    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    for i in range(n - 1):
        r0 = rings[i]
        r1 = rings[i + 1]
        for s in range(sides):
            sn = (s + 1) % sides
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))


def build_front_cover_emblem(mat_dark, mat_trim, mat_cyan, mat_mag):
    """
    Símbolo Central em Alto Relevo na Capa Frontal:
    - Escudo/moldura mecânica segmentada em 4 arcos chanfrados + 2 pontas verticais
    - 4 recortes triangulares neon magenta nas diagonais
    - Olho estilizado concêntrico (amêndoa dupla ciano + íris ciano + pupila magenta)
    """
    bm_frame = bmesh.new()
    bm_housing = bmesh.new()
    bm_cyan = bmesh.new()
    bm_mag = bmesh.new()

    z0 = Z_TOP_RECESS - 0.0005

    # 1. Base octogonal rebaixada escura sob o símbolo (para dar contraste de profundidade)
    oct_pts = []
    for i in range(8):
        ang = math.radians(22.5 + i * 45.0)
        oct_pts.append((CX + math.cos(ang) * 0.049, math.sin(ang) * 0.049))
    add_extruded_polygon_z(bm_housing, oct_pts, z0, z0 + 0.0020, inset_top=0.001)

    # 2. Moldura mecânica em 4 arcos blindados segmentados (alto relevo 5mm!)
    r_in = 0.036
    r_out = 0.053
    arc_ranges = [(16, 74), (106, 164), (196, 254), (286, 344)]
    for a_start, a_end in arc_ranges:
        steps = 4
        outer_arc = []
        inner_arc = []
        for s in range(steps + 1):
            a = math.radians(a_start + (a_end - a_start) * s / steps)
            outer_arc.append((CX + math.cos(a) * r_out, math.sin(a) * r_out))
            inner_arc.append((CX + math.cos(a) * r_in, math.sin(a) * r_in))
        poly = outer_arc + list(reversed(inner_arc))
        add_extruded_polygon_z(bm_frame, poly, z0 + 0.0010, z0 + 0.0056, inset_top=0.0014)

    # 2 pontas mecânicas superior e inferior (estilo escudo gótico-cyberpunk do conceito 3D)
    for sy in (-1.0, 1.0):
        tip_poly = [
            (CX - 0.011, sy * 0.042),
            (CX + 0.011, sy * 0.042),
            (CX + 0.006, sy * 0.059),
            (CX,         sy * 0.064),
            (CX - 0.006, sy * 0.059),
        ]
        if sy < 0:
            tip_poly.reverse()
        add_extruded_polygon_z(bm_frame, tip_poly, z0 + 0.0010, z0 + 0.0052, inset_top=0.0012)
        # Barra neon magenta no eixo vertical (entre o olho e a ponta)
        add_box(bm_mag, (CX, sy * 0.030, z0 + 0.0038), (0.0045, 0.011, 0.0022))

    # 3. 4 Recortes Triangulares Neon Magenta nas 4 diagonais (NE, NW, SE, SW)
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            tri = [
                (CX + sx * 0.022, sy * 0.019),
                (CX + sx * 0.035, sy * 0.023),
                (CX + sx * 0.026, sy * 0.034),
            ]
            # Garante orientação anti-horária em XY
            area = (tri[1][0] - tri[0][0]) * (tri[2][1] - tri[0][1]) - (tri[2][0] - tri[0][0]) * (tri[1][1] - tri[0][1])
            if area < 0:
                tri.reverse()
            add_extruded_polygon_z(bm_mag, tri, z0 + 0.0018, z0 + 0.0038, inset_top=0.0005)

    # 4. Olho Estilizado Concêntrico em Relevo (eixo longo horizontal X, igual às 2 referências)
    eye_pts = []
    segs = 6
    eye_w = 0.035
    eye_h = 0.019
    for i in range(segs + 1):
        u = -1.0 + 2.0 * i / segs
        eye_pts.append((CX + u * eye_w, eye_h * (1.0 - u * u)))
    for i in range(1, segs):
        u = 1.0 - 2.0 * i / segs
        eye_pts.append((CX + u * eye_w, -eye_h * (1.0 - u * u)))

    # Base metálica elevada do olho
    add_extruded_polygon_z(bm_housing, eye_pts, z0 + 0.0015, z0 + 0.0045, inset_top=0.0010)
    # Contorno luminoso ciano do olho (amêndoa externa)
    add_strip_2d(bm_cyan, eye_pts, width=0.0026, z0=z0 + 0.0044, z1=z0 + 0.0062, closed=True)

    # Íris circular ciano (octógono/12 lados low-poly)
    iris_pts = [(CX + math.cos(2 * math.pi * k / 12) * 0.0135, math.sin(2 * math.pi * k / 12) * 0.0135) for k in range(12)]
    add_strip_2d(bm_cyan, iris_pts, width=0.0022, z0=z0 + 0.0046, z1=z0 + 0.0065, closed=True)

    # Pupila central em relevo (anel magenta + núcleo ciano)
    pup_pts = [(CX + math.cos(2 * math.pi * k / 10) * 0.0058, math.sin(2 * math.pi * k / 10) * 0.0058) for k in range(10)]
    add_strip_2d(bm_mag, pup_pts, width=0.0020, z0=z0 + 0.0048, z1=z0 + 0.0068, closed=True)
    core_pts = [(CX + math.cos(2 * math.pi * k / 8) * 0.0028, math.sin(2 * math.pi * k / 8) * 0.0028) for k in range(8)]
    add_extruded_polygon_z(bm_cyan, core_pts, z0 + 0.0048, z0 + 0.0068)

    finalize_lowpoly_obj("Cover_Front_Emblem_Armor", bm_frame, "01_Covers", mat_trim, bevel_w=0.0007)
    finalize_lowpoly_obj("Cover_Front_Emblem_Base", bm_housing, "01_Covers", mat_dark, bevel_w=0.0005)
    finalize_lowpoly_obj("Cover_Front_Emblem_Cyan", bm_cyan, "01_Covers", mat_cyan)
    finalize_lowpoly_obj("Cover_Front_Emblem_Magenta", bm_mag, "01_Covers", mat_mag)


def build_front_cover_circuits(mat_cyan, mat_mag, mat_trim):
    """
    Trilhas de Circuitos Neon na Capa Frontal (simétricas, finas, embutidas sem z-fighting):
    - Moldura octogonal externa magenta + trilhas paralelas internas
    - 4 chevrons/janelas luminosas ciano nos 4 cantos (entre as cantoneiras e o octógono)
    - Trilhas verticais superiores/inferiores e vias circulares nas laterais
    """
    bm_cyan = bmesh.new()
    bm_mag = bmesh.new()
    bm_vias = bmesh.new()

    z0 = Z_TOP_RECESS - 0.0002
    z1 = Z_TOP_RECESS + 0.0014

    # 1. Grande moldura octogonal neon MAGENTA (recuada com respiro limpo, SEM cruzar os chevrons ciano!)
    rx_o, ry_o, ch_o = 0.074, 0.106, 0.036
    oct_mag_outer = [
        (CX - rx_o + ch_o,  ry_o),
        (CX + rx_o - ch_o,  ry_o),
        (CX + rx_o,         ry_o - ch_o),
        (CX + rx_o,        -ry_o + ch_o),
        (CX + rx_o - ch_o, -ry_o),
        (CX - rx_o + ch_o, -ry_o),
        (CX - rx_o,        -ry_o + ch_o),
        (CX - rx_o,         ry_o - ch_o),
    ]
    add_strip_2d(bm_mag, oct_mag_outer, width=0.0020, z0=z0, z1=z1, closed=True)

    # Segunda linha fina paralela nas laterais verticais + ramificações ciano
    for sx in (-1.0, 1.0):
        add_strip_2d(
            bm_mag,
            [
                (CX + sx * 0.066, -0.060),
                (CX + sx * 0.066,  0.060),
            ],
            width=0.0015, z0=z0, z1=z1,
        )
        for sy in (-1.0, 1.0):
            add_strip_2d(
                bm_cyan,
                [
                    (CX + sx * 0.044, sy * 0.042),
                    (CX + sx * 0.056, sy * 0.054),
                    (CX + sx * 0.056, sy * 0.068),
                ],
                width=0.0014, z0=z0, z1=z1,
            )
            add_box(bm_vias, (CX + sx * 0.056, sy * 0.070, z0 + 0.0008), (0.0036, 0.0036, 0.0016))

    # 2. Canais verticais simétricos (terminam exatamente no octógono sem atravessar!)
    for sy in (-1.0, 1.0):
        for sx in (-1.0, 1.0):
            add_strip_2d(
                bm_mag,
                [
                    (CX + sx * 0.010, sy * 0.063),
                    (CX + sx * 0.010, sy * 0.094),
                    (CX + sx * 0.022, sy * 0.105),
                ],
                width=0.0017, z0=z0, z1=z1,
            )
            add_strip_2d(
                bm_cyan,
                [
                    (CX + sx * 0.019, sy * 0.066),
                    (CX + sx * 0.019, sy * 0.090),
                    (CX + sx * 0.032, sy * 0.102),
                ],
                width=0.0015, z0=z0, z1=z1,
            )

    # 3. Os 4 Painéis/Chevrons Luminosos CIANO nos 4 cantos (respiro limpo entre octógono e cantoneira!)
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            chevron = [
                (CX + sx * 0.042, sy * 0.119),
                (CX + sx * 0.056, sy * 0.119),
                (CX + sx * 0.086, sy * 0.089),
                (CX + sx * 0.086, sy * 0.074),
            ]
            add_strip_2d(bm_cyan, chevron, width=0.0020, z0=z0, z1=z1 + 0.0002, closed=True)

    # 4. Trilhas finas na lateral extrema (entre o octógono e a moldura)
    for sx in (-1.0, 1.0):
        add_strip_2d(
            bm_cyan,
            [
                (CX + sx * 0.086, -0.050),
                (CX + sx * 0.086,  0.050),
            ],
            width=0.0014, z0=z0, z1=z1,
        )

    finalize_lowpoly_obj("Cover_Front_Circuits_Cyan", bm_cyan, "01_Covers", mat_cyan)
    finalize_lowpoly_obj("Cover_Front_Circuits_Magenta", bm_mag, "01_Covers", mat_mag)
    finalize_lowpoly_obj("Cover_Front_Circuit_Vias", bm_vias, "01_Covers", mat_trim)


def build_spine_tech_and_cables(mat_dark, mat_trim, mat_pcb, mat_cable, mat_cyan, mat_mag):
    """
    Lombada tecnológica + Cabos de dados low-poly sem atravessar as capas:
    - 2 módulos de Microchips + LEDs nas extremidades superior e inferior da lombada
    - Circuitos neon na face central da lombada
    - 2 cabos grossos trançados envolvendo a lombada com abraçadeiras/conectores LED
    - 1 cabo intermediário curto + 1 cabo auxiliar inferior entrando nas páginas
    """
    bm_pcb = bmesh.new()
    bm_trim = bmesh.new()
    bm_cyan = bmesh.new()
    bm_mag = bmesh.new()
    bm_cables = bmesh.new()

    x_outer_end = -0.119
    x_outer_mid = -0.117

    # 1. Dois módulos de Microchips + fileira de 5 LEDs nas extremidades da lombada
    for idx, my in enumerate((-0.109, 0.109)):
        # Moldura do módulo na face externa da lombada
        add_box(bm_trim, (x_outer_end - 0.0005, my, T * 0.5), (0.0030, 0.032, 0.028))
        # Chip quadrado central escuro
        add_box(bm_pcb,  (x_outer_end - 0.0016, my, T * 0.5), (0.0026, 0.017, 0.016))
        # Pinos metálicos superior/inferior do chip
        for p in range(-2, 3):
            pz = T * 0.5 + p * 0.0032
            add_box(bm_trim, (x_outer_end - 0.0015, my - 0.010, pz), (0.0018, 0.0032, 0.0014))
            add_box(bm_trim, (x_outer_end - 0.0015, my + 0.010, pz), (0.0018, 0.0032, 0.0014))
        # Fileira de 5 micro-LEDs brilhantes ao lado do chip (Ciano na base, Magenta no topo como no conceito 3D!)
        led_bm = bm_cyan if idx == 0 else bm_mag
        led_y = my + (0.012 if idx == 0 else -0.012)
        for p in range(-2, 3):
            add_box(led_bm, (x_outer_end - 0.0022, led_y, T * 0.5 + p * 0.0032), (0.0014, 0.0030, 0.0018))

    # 2. Trilhas de Circuitos Neon na face central da lombada (plano YZ em x_outer_mid)
    add_strip_spine(bm_cyan, [(-0.048, 0.022), (-0.018, 0.022), (-0.006, 0.030), (0.026, 0.030), (0.042, 0.022)], 0.0016, x_outer_mid)
    add_strip_spine(bm_cyan, [(-0.045, 0.038), (-0.012, 0.038), (0.002, 0.045), (0.044, 0.045)], 0.0016, x_outer_mid)
    add_strip_spine(bm_mag,  [(-0.048, 0.028), (-0.022, 0.028), (-0.010, 0.035), (0.020, 0.035), (0.038, 0.042)], 0.0015, x_outer_mid)
    add_strip_spine(bm_mag,  [(-0.042, 0.018), ( 0.018, 0.018), ( 0.030, 0.025)], 0.0015, x_outer_mid)

    # 3. Dois Cabos Grossos Trançados envolvendo a lombada (folga limpa na lombada, ancorados firme nas abraçadeiras!)
    for idx, cy in enumerate((-0.062, 0.062)):
        pts = [
            (-0.095, cy,  0.0025),
            (-0.112, cy,  0.0010),
            (-0.123, cy,  0.0105),
            (-0.124, cy,  T * 0.5),
            (-0.123, cy,  T - 0.0105),
            (-0.112, cy,  T - 0.0010),
            (-0.095, cy,  T - 0.0025),
        ]
        add_lowpoly_tube(bm_cables, pts, radius=0.0036, sides=6)

        # Abraçadeiras / conectores metálicos assentados firmes na borda superior e inferior
        add_box(bm_trim, (-0.098, cy,  T - 0.0010), (0.014, 0.011, 0.008))
        add_box(bm_trim, (-0.098, cy,  0.0010),     (0.014, 0.011, 0.008))

        # Módulo conector iluminado na face externa da lombada
        conn_z = 0.038 if idx == 0 else 0.027
        add_box(bm_trim, (-0.123, cy, conn_z), (0.009, 0.015, 0.014))
        add_box(bm_cyan if idx == 0 else bm_mag, (-0.1265, cy, conn_z + 0.0025), (0.003, 0.009, 0.006))
        add_box(bm_mag if idx == 0 else bm_cyan, (-0.1265, cy, conn_z - 0.0035), (0.003, 0.009, 0.004))

    # 4. Cabo intermediário curto na face da lombada
    mid_cable_pts = [
        (-0.120, -0.018, 0.026),
        (-0.125, -0.018, 0.020),
        (-0.124, -0.018, 0.008),
        (-0.114, -0.018, 0.001),
        (-0.102, -0.018, 0.003),
    ]
    add_lowpoly_tube(bm_cables, mid_cable_pts, radius=0.0026, sides=6)
    add_box(bm_trim, (-0.121, -0.018, 0.028), (0.007, 0.010, 0.008))
    add_box(bm_cyan, (-0.1235, -0.018, 0.028), (0.003, 0.006, 0.005))

    # 5. Cabo Auxiliar Inferior entrando na lateral inferior do bloco de páginas
    aux_pts = [
        (-0.072, -0.132, 0.028),
        (-0.072, -0.144, 0.026),
        (-0.074, -0.149, 0.014),
        (-0.086, -0.145, 0.003),
        (-0.098, -0.136, 0.005),
    ]
    add_lowpoly_tube(bm_cables, aux_pts, radius=0.0025, sides=6)
    add_box(bm_trim, (-0.072, -0.138, 0.027), (0.009, 0.014, 0.008))
    add_box(bm_cyan, (-0.072, -0.139, 0.0315), (0.007, 0.008, 0.0018))

    # Sem Bevel nos micro-pinos e chips para manter o orçamento game-ready (3.000-6.500 tris)!
    finalize_lowpoly_obj("Spine_Microchips_PCB", bm_pcb, "02_Spine_Cables", mat_pcb)
    finalize_lowpoly_obj("Spine_Tech_Trim", bm_trim, "02_Spine_Cables", mat_trim)
    finalize_lowpoly_obj("Spine_Circuits_Cyan", bm_cyan, "02_Spine_Cables", mat_cyan)
    finalize_lowpoly_obj("Spine_Circuits_Magenta", bm_mag, "02_Spine_Cables", mat_mag)
    finalize_lowpoly_obj("Spine_Data_Cables", bm_cables, "02_Spine_Cables", mat_cable)


def run_phase2():
    bpy.ops.wm.open_mainfile(filepath=BLEND_OUT)

    mat_dark  = make_placeholder_mat("MAT_Armor_Dark", (0.08, 0.10, 0.17, 1.0), metallic=0.80, roughness=0.42)
    mat_trim  = make_placeholder_mat("MAT_Armor_Trim", (0.18, 0.22, 0.31, 1.0), metallic=0.88, roughness=0.30)
    mat_pcb   = make_placeholder_mat("MAT_PCB_Dark",   (0.05, 0.07, 0.12, 1.0), metallic=0.50, roughness=0.45)
    mat_cable = make_placeholder_mat("MAT_Cable_Braided", (0.14, 0.10, 0.26, 1.0), metallic=0.20, roughness=0.65)
    mat_cyan  = make_placeholder_mat("MAT_Neon_Cyan",  (0.0, 0.94, 1.0, 1.0), metallic=0.1, roughness=0.2, emission=10.0)
    mat_mag   = make_placeholder_mat("MAT_Neon_Magenta", (1.0, 0.08, 0.74, 1.0), metallic=0.1, roughness=0.2, emission=10.0)

    # Limpa objetos antigos da Fase 2 se reexecutada
    for name in [
        "Cover_Front_Emblem_Armor", "Cover_Front_Emblem_Base",
        "Cover_Front_Emblem_Cyan", "Cover_Front_Emblem_Magenta",
        "Cover_Front_Circuits_Cyan", "Cover_Front_Circuits_Magenta", "Cover_Front_Circuit_Vias",
        "Spine_Microchips_PCB", "Spine_Tech_Trim",
        "Spine_Circuits_Cyan", "Spine_Circuits_Magenta", "Spine_Data_Cables",
    ]:
        old = bpy.data.objects.get(name)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)

    build_front_cover_emblem(mat_dark, mat_trim, mat_cyan, mat_mag)
    build_front_cover_circuits(mat_cyan, mat_mag, mat_trim)
    build_spine_tech_and_cables(mat_dark, mat_trim, mat_pcb, mat_cable, mat_cyan, mat_mag)

    for obj in bpy.data.objects:
        if obj.type == "MESH":
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
            obj.select_set(False)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[FASE 2] Detalhes Hard-Surface salvos em {BLEND_OUT}")


if __name__ == "__main__":
    run_phase2()
    import render_checkpoint
    render_checkpoint.render_views(
        BLEND_OUT,
        [
            ("grimoire_p2_top.png",   (0.0, 0.0, 0.65),     (0.0, 0.0, 0.032), 50, 0.48),
            ("grimoire_p2_spine.png", (-0.55, 0.0, 0.032),  (-0.11, 0.0, 0.032), 50, 0.36),
            ("grimoire_p2_34.png",    (-0.27, -0.32, 0.25), (0.0, 0.0, 0.032), 55, None),
        ],
        frame=1,
    )
