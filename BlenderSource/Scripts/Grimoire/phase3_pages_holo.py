import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.append(SCRIPT_DIR)

from phase1_blockout import (
    BLEND_OUT, W, H, T, HALF_W, HALF_H, COVER_THICK,
    get_or_create_collection, make_placeholder_mat,
    finalize_lowpoly_obj, add_extruded_polygon_z, add_box,
)

# ==============================================================================
# FASE 3 — MIOLO DE PÁGINAS LOW-POLY, TELAS/PÁGINAS LED CURVAS E HOLOGRAMAS
# ==============================================================================


def create_uv_quad_object(name, quads_spec, col_name, mat):
    """
    Cria uma malha de planos/folhas com UVMap (0..1) por plano.
    quads_spec: lista de (p0, p1, p2, p3) em 3D + opcional (u0, v0, u1, v1).
    """
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    for item in quads_spec:
        if len(item) == 5:
            p0, p1, p2, p3, uvr = item
        else:
            p0, p1, p2, p3 = item
            uvr = (0.0, 0.0, 1.0, 1.0)
        verts = [bm.verts.new(p) for p in (p0, p1, p2, p3)]
        face = bm.faces.new(verts)
        uvs = [(uvr[0], uvr[1]), (uvr[2], uvr[1]), (uvr[2], uvr[3]), (uvr[0], uvr[3])]
        for loop, uv in zip(face.loops, uvs):
            loop[uv_layer].uv = uv

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = False

    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    get_or_create_collection(col_name).objects.link(obj)
    return obj


def build_faceted_page_block(name, z_bottom, z_top, is_right_half, mat_pages, mat_cyan):
    """
    Bloco de páginas físicas low-poly com camadas escalonadas e bordas facetadas irregulares
    (igual ao Conceito 3D fechado e à Vista Aberta do blueprint).
    """
    bm = bmesh.new()
    bm_glow = bmesh.new()

    x_spine = -0.100
    x_edge_base = 0.101
    y_bot = -0.130
    y_top =  0.130

    layers = 5
    dz = (z_top - z_bottom) / layers
    # Pequenos deslocamentos low-poly nas bordas de cada camada de folhas
    edge_offsets = [0.0015, -0.0020, 0.0022, -0.0014, 0.0008]
    y_offsets    = [0.0010, -0.0015, 0.0012, -0.0010, 0.0005]

    for i in range(layers):
        zl0 = z_bottom + i * dz
        zl1 = zl0 + dz - 0.00025
        # Ligeira curvatura/afunilamento natural do miolo para perto da abertura
        x_end = x_edge_base + edge_offsets[i]
        # Dentes/degraus sutis ao longo da borda direita (+X) para look low-poly artesanal
        y0 = y_bot + y_offsets[i]
        y1 = y_top - y_offsets[(i + 2) % layers]
        mid_shift = 0.0018 if (i % 2 == 0) else -0.0016

        poly = [
            (x_spine, y0),
            (x_end - 0.001, y0),
            (x_end + mid_shift, y0 + 0.065),
            (x_end - mid_shift * 0.8, 0.0),
            (x_end + mid_shift * 0.9, y1 - 0.065),
            (x_end - 0.001, y1),
            (x_spine, y1),
        ]
        add_extruded_polygon_z(bm, poly, zl0, zl1)

    # Faixa luminosa ciano interna (na face de encontro central entre Pages_Left e Pages_Right)
    glow_z = (z_top - 0.0010) if not is_right_half else (z_bottom + 0.0010)
    add_box(bm_glow, (0.004, 0.0, glow_z), (0.194, 0.252, 0.0014))

    obj_pages = finalize_lowpoly_obj(name, bm, "03_Pages_LED", mat_pages)
    obj_glow  = finalize_lowpoly_obj(name + "_CoreGlow", bm_glow, "03_Pages_LED", mat_cyan)
    return obj_pages, obj_glow


def build_curved_led_screen(name, z_base, lift_dir, mat_led):
    """
    Folha/Tela LED curva translúcida flutuando logo acima das páginas físicas no estado aberto.
    Malha low-poly limpa (6x3 quads = 36 tris) com UVMap (0..1, 0..1) pronto para textura de código!
    """
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()

    cols = 6
    rows = 3
    x0, x1 = -0.092, 0.096
    y0, y1 = -0.122, 0.122

    grid = []
    for r in range(rows + 1):
        v_coord = r / rows
        y = y0 + (y1 - y0) * v_coord
        row_verts = []
        for c in range(cols + 1):
            u_coord = c / cols
            x = x0 + (x1 - x0) * u_coord
            # Curva elegante de página holográfica virando/flutuando acima do bloco
            arch = math.sin(u_coord * math.pi) * 0.018 + (u_coord ** 1.6) * 0.012
            z = z_base + lift_dir * (0.005 + arch)
            row_verts.append((bm.verts.new((x, y, z)), u_coord, v_coord))
        grid.append(row_verts)

    for r in range(rows):
        for c in range(cols):
            v00, u00, w00 = grid[r][c]
            v10, u10, w10 = grid[r][c + 1]
            v11, u11, w11 = grid[r + 1][c + 1]
            v01, u01, w01 = grid[r + 1][c]
            verts = (v00, v10, v11, v01) if lift_dir > 0 else (v00, v01, v11, v10)
            uvs   = ((u00, w00), (u10, w10), (u11, w11), (u01, w01)) if lift_dir > 0 else ((u00, w00), (u01, w01), (u11, w11), (u10, w10))
            face = bm.faces.new(verts)
            for loop, uv in zip(face.loops, uvs):
                loop[uv_layer].uv = uv

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = False

    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat_led)
    get_or_create_collection("03_Pages_LED").objects.link(obj)
    return obj


def build_holograms(mat_holo):
    """
    Hologramas Flutuantes:
    1) Holo_Closed_Edge: painéis de código/glifos saindo da borda direita e inferior das páginas
       (visível no Frame 1 Fechado, exatamente igual ao Conceito 3D!).
    2) Holo_Open_Left & Holo_Open_Right: blocos de código e runas flutuando acima das telas LED
       quando o livro está aberto (Frame 30, igual ao Blueprint!).
    """
    def make_panel(center, size_wh, rot_deg, uvr=(0.0, 0.0, 1.0, 1.0)):
        hw, hh = size_wh[0] * 0.5, size_wh[1] * 0.5
        c = Vector(center)
        rot = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ").to_matrix()
        pts = [c + rot @ Vector(p) for p in [(-hw, -hh, 0), (hw, -hh, 0), (hw, hh, 0), (-hw, hh, 0)]]
        return (pts[0], pts[1], pts[2], pts[3], uvr)

    # 1. Hologramas da borda no estado FECHADO (saem da borda direita +X e inferior -Y!)
    closed_quads = [
        # Painel de código flutuando ao lado da borda direita superior
        make_panel((0.132,  0.072, 0.048), (0.046, 0.028), (78, 0, -90), (0.0, 0.5, 0.5, 1.0)),
        # Painel de código flutuando ao lado da borda direita inferior
        make_panel((0.128, -0.055, 0.036), (0.044, 0.026), (82, 0, -90), (0.5, 0.5, 1.0, 1.0)),
        # Painel flutuando na frente da borda inferior das páginas (como no Conceito 3D!)
        make_panel((0.025, -0.156, 0.034), (0.058, 0.030), (84, 0,   0), (0.0, 0.5, 0.5, 1.0)),
        make_panel((-0.022,-0.150, 0.042), (0.034, 0.022), (82, 0,  10), (0.5, 0.5, 1.0, 1.0)),
    ]
    # Pequenos glifos/runas flutuantes low-poly acompanhando as bordas
    glyph_spots_closed = [
        ((0.122,  0.020, 0.056), 0.011, (75, 0, -85)),
        ((0.136, -0.008, 0.045), 0.010, (82, 0, -95)),
        ((0.126,  0.112, 0.040), 0.010, (80, 0, -80)),
        ((0.120, -0.105, 0.032), 0.011, (85, 0, -75)),
        ((0.088, -0.152, 0.024), 0.010, (84, 0, -15)),
        ((0.055, -0.158, 0.048), 0.009, (80, 0,  12)),
        ((-0.045,-0.156, 0.022), 0.010, (84, 0,  18)),
        ((0.138,  0.042, 0.028), 0.009, (86, 0, -90)),
    ]
    for idx, (pos, sz, rot) in enumerate(glyph_spots_closed):
        col_i = idx % 4
        uvr = (col_i * 0.25, 0.0, (col_i + 1) * 0.25, 0.45)
        closed_quads.append(make_panel(pos, (sz, sz), rot, uvr))

    create_uv_quad_object("Holo_Closed_Edge", closed_quads, "04_Holograms", mat_holo)

    # 2. Hologramas do estado ABERTO (flutuam acima do livro aberto em Frame 30!)
    # Serão parenteados ao osso Holo_Group na Fase 4 (escala 0 no Frame 1 -> escala 1 no Frame 30)
    open_quads = [
        # Blocos de código flutuantes lado esquerdo e direito acima das páginas LED
        make_panel((-0.115,  0.065, 0.135), (0.075, 0.042), (72, 0,  18), (0.0, 0.5, 0.5, 1.0)),
        make_panel(( 0.120,  0.078, 0.145), (0.070, 0.040), (74, 0, -18), (0.5, 0.5, 1.0, 1.0)),
        make_panel(( 0.000,  0.095, 0.165), (0.062, 0.032), (78, 0,   0), (0.0, 0.5, 0.5, 1.0)),
        make_panel((-0.155, -0.040, 0.095), (0.052, 0.028), (68, 0,  25), (0.5, 0.5, 1.0, 1.0)),
        make_panel(( 0.155, -0.035, 0.098), (0.054, 0.030), (68, 0, -25), (0.0, 0.5, 0.5, 1.0)),
    ]
    glyph_spots_open = [
        ((-0.075,  0.020, 0.115), 0.014, (75, 0,  10)),
        (( 0.082,  0.030, 0.120), 0.015, (75, 0, -12)),
        (( 0.145,  0.040, 0.110), 0.013, (78, 0, -25)),
        ((-0.140,  0.030, 0.105), 0.013, (78, 0,  22)),
        (( 0.035, -0.055, 0.105), 0.012, (72, 0,  -8)),
        ((-0.042, -0.050, 0.102), 0.012, (72, 0,   8)),
        (( 0.105, -0.075, 0.085), 0.012, (76, 0, -15)),
        ((-0.100, -0.078, 0.082), 0.012, (76, 0,  15)),
    ]
    for idx, (pos, sz, rot) in enumerate(glyph_spots_open):
        col_i = idx % 4
        uvr = (col_i * 0.25, 0.0, (col_i + 1) * 0.25, 0.45)
        open_quads.append(make_panel(pos, (sz, sz), rot, uvr))

    create_uv_quad_object("Holo_Open_Floating", open_quads, "04_Holograms", mat_holo)


def run_phase3():
    bpy.ops.wm.open_mainfile(filepath=BLEND_OUT)

    mat_pages = make_placeholder_mat("MAT_Pages_Paper", (0.58, 0.72, 0.84, 1.0), metallic=0.05, roughness=0.62)
    mat_cyan  = make_placeholder_mat("MAT_Neon_Cyan", (0.0, 0.94, 1.0, 1.0), metallic=0.1, roughness=0.2, emission=10.0)
    mat_led   = make_placeholder_mat("MAT_Pages_LED", (0.10, 0.88, 1.0, 1.0), metallic=0.0, roughness=0.15, emission=3.5)
    mat_holo  = make_placeholder_mat("MAT_Hologram_Glyphs", (0.08, 0.94, 1.0, 1.0), metallic=0.0, roughness=0.15, emission=5.0)

    # Limpa objetos antigos da Fase 3 se reexecutada
    for name in [
        "Pages_Block_Left", "Pages_Block_Left_CoreGlow",
        "Pages_Block_Right", "Pages_Block_Right_CoreGlow",
        "LED_Screen_Left", "LED_Screen_Right",
        "Holo_Closed_Edge", "Holo_Open_Floating",
    ]:
        old = bpy.data.objects.get(name)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)

    # 1. Miolo dividido em Esquerdo (Z=0.0115..0.0318) e Direito (Z=0.0332..0.0535)
    build_faceted_page_block("Pages_Block_Left",  0.0115, 0.0318, is_right_half=False, mat_pages=mat_pages, mat_cyan=mat_cyan)
    build_faceted_page_block("Pages_Block_Right", 0.0332, 0.0535, is_right_half=True,  mat_pages=mat_pages, mat_cyan=mat_cyan)

    # 2. Telas/Páginas LED Curvas (no estado fechado ficam no meio do livro; serão ocultadas/escaladas pelo Rig no Frame 1 e mostradas no Frame 30!)
    build_curved_led_screen("LED_Screen_Left",  0.0315, lift_dir= 1.0, mat_led=mat_led)
    build_curved_led_screen("LED_Screen_Right", 0.0335, lift_dir=-1.0, mat_led=mat_led)

    # 3. Hologramas flutuantes (borda fechada + nuvem aberta)
    build_holograms(mat_holo)

    for obj in bpy.data.objects:
        if obj.type == "MESH":
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
            obj.select_set(False)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[FASE 3] Miolo, Telas LED e Hologramas salvos em {BLEND_OUT}")


if __name__ == "__main__":
    run_phase3()
    import render_checkpoint
    # Oculta temporariamente telas/holos do estado aberto só no preview do estado fechado da Fase 3
    bpy.ops.wm.open_mainfile(filepath=BLEND_OUT)
    for n in ("LED_Screen_Left", "LED_Screen_Right", "Holo_Open_Floating"):
        o = bpy.data.objects.get(n)
        if o:
            o.hide_render = True
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT + ".p3tmp.blend")
    render_checkpoint.render_views(
        BLEND_OUT + ".p3tmp.blend",
        [
            ("grimoire_p3_closed_34.png",    ( 0.25, -0.32, 0.22), (0.01, -0.01, 0.032), 55, None),
            ("grimoire_p3_pages_edge.png",   ( 0.42, -0.10, 0.04), (0.00,  0.00, 0.032), 55, None),
            ("grimoire_p3_top_clean.png",    ( 0.00,  0.00, 0.65), (0.00,  0.00, 0.032), 50, 0.48),
        ],
        frame=1,
    )
    if os.path.exists(BLEND_OUT + ".p3tmp.blend"):
        os.remove(BLEND_OUT + ".p3tmp.blend")
