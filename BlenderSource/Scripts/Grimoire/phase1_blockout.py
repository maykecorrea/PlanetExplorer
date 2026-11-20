import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Matrix, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.append(SCRIPT_DIR)

BLEND_OUT = r"z:\Planet Discover\BlenderSource\Assets\cyberpunk_grimoire_lowpoly.blend"
os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)


# ==============================================================================
# FASE 1 — BLOCKOUT E ESTRUTURA PRINCIPAL (CAPAS, CANTONEIRAS, LOMBADA E PCB)
# Dimensões reais fechado (apoiado em Z = 0):
#   Largura X: 0.22 m  (-0.110 na lombada .. +0.110 na borda das páginas)
#   Altura  Y: 0.28 m  (-0.140 base .. +0.140 topo)
#   Espessura Z: 0.065 m (0.000 capa traseira .. 0.065 capa frontal)
# ==============================================================================

W = 0.220
H = 0.280
T = 0.065
HALF_W = W * 0.5   # 0.110
HALF_H = H * 0.5   # 0.140
COVER_THICK = 0.011


def get_or_create_collection(name):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
    return col


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for col_name in [
        "01_Covers",
        "02_Spine_Cables",
        "03_Pages_LED",
        "04_Holograms",
        "05_Rig",
        "06_Studio_Lights",
    ]:
        get_or_create_collection(col_name)


def make_placeholder_mat(name, rgba, metallic=0.75, roughness=0.42, emission=0.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emission > 0.0:
            bsdf.inputs["Emission"].default_value = rgba
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = emission
    return mat


def finalize_lowpoly_obj(name, bm, col_name, mat=None, bevel_w=0.0, location=(0, 0, 0)):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    # Low-poly aesthetic: flat shading with crisp bevel facets
    for p in mesh.polygons:
        p.use_smooth = False

    obj = bpy.data.objects.new(name, mesh)
    obj.location = location
    if mat is not None:
        obj.data.materials.append(mat)
    get_or_create_collection(col_name).objects.link(obj)

    if bevel_w > 0.0:
        bev = obj.modifiers.new("Bevel_Hard", type="BEVEL")
        bev.width = bevel_w
        bev.segments = 1
        bev.limit_method = "ANGLE"
        bev.angle_limit = math.radians(32)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=bev.name)

    return obj


def add_extruded_polygon_z(bm, pts_xy, z0, z1, inset_top=0.0, inset_bottom=0.0):
    """Cria um prisma chanfrado a partir de um polígono 2D em XY (anti-horário)."""
    cx = sum(p[0] for p in pts_xy) / len(pts_xy)
    cy = sum(p[1] for p in pts_xy) / len(pts_xy)

    def scale_pt(p, inset):
        v = Vector((p[0] - cx, p[1] - cy))
        l = v.length
        if l < 1e-6 or inset == 0.0:
            return p
        return (cx + v.x * max(0.05, (l - inset) / l), cy + v.y * max(0.05, (l - inset) / l))

    bot_v = [bm.verts.new((*scale_pt(p, inset_bottom), z0)) for p in pts_xy]
    top_v = [bm.verts.new((*scale_pt(p, inset_top), z1)) for p in pts_xy]
    n = len(pts_xy)
    bm.faces.new(list(reversed(bot_v)))
    bm.faces.new(top_v)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bot_v[i], bot_v[j], top_v[j], top_v[i]))


def add_box(bm, center, size, rot_deg=(0, 0, 0)):
    sx, sy, sz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
    rot = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ").to_matrix()
    c = Vector(center)
    pts = [
        (-sx, -sy, -sz), (sx, -sy, -sz), (sx, sy, -sz), (-sx, sy, -sz),
        (-sx, -sy,  sz), (sx, -sy,  sz), (sx, sy,  sz), (-sx, sy,  sz),
    ]
    v = [bm.verts.new(c + rot @ Vector(p)) for p in pts]
    bm.faces.new((v[0], v[3], v[2], v[1]))
    bm.faces.new((v[4], v[5], v[6], v[7]))
    bm.faces.new((v[0], v[1], v[5], v[4]))
    bm.faces.new((v[1], v[2], v[6], v[5]))
    bm.faces.new((v[2], v[3], v[7], v[6]))
    bm.faces.new((v[3], v[0], v[4], v[7]))


def build_cover_assembly(prefix, z_base, is_top, mat_dark, mat_trim):
    """
    Constrói uma capa completa (placa base + moldura perimetral com rebaixo interno +
    4 cantoneiras blindadas chanfradas + 2 travas laterais).
    """
    bm_main = bmesh.new()
    bm_trim = bmesh.new()

    x0 = -HALF_W + 0.005   # -0.105 (junto à dobradiça da lombada)
    x1 =  HALF_W           # +0.110 (borda direita)
    y0 = -HALF_H           # -0.140
    y1 =  HALF_H           # +0.140
    chamfer = 0.010        # chanfro sutil nos 4 cantos da placa principal

    outer_poly = [
        (x0 + chamfer * 0.5, y0),
        (x1 - chamfer, y0),
        (x1, y0 + chamfer),
        (x1, y1 - chamfer),
        (x1 - chamfer, y1),
        (x0 + chamfer * 0.5, y1),
        (x0, y1 - chamfer * 0.5),
        (x0, y0 + chamfer * 0.5),
    ]

    if is_top:
        # Placa base interna (Z = z_base .. z_base + 0.0075) -> cria rebaixo de 3.5mm no topo
        add_extruded_polygon_z(bm_main, outer_poly, z_base, z_base + 0.0075, inset_top=0.001, inset_bottom=0.001)
        # Moldura perimetral elevada em 4 barras chanfradas (cria o rebaixo interno para os circuitos!)
        frame_z0 = z_base + 0.0072
        frame_z1 = z_base + COVER_THICK
        # Barra superior e inferior
        add_box(bm_main, ((x0 + x1) * 0.5, y1 - 0.008, (frame_z0 + frame_z1) * 0.5), (x1 - x0 - 0.014, 0.014, frame_z1 - frame_z0))
        add_box(bm_main, ((x0 + x1) * 0.5, y0 + 0.008, (frame_z0 + frame_z1) * 0.5), (x1 - x0 - 0.014, 0.014, frame_z1 - frame_z0))
        # Barra esquerda (lombada) e direita
        add_box(bm_main, (x0 + 0.007, 0.0, (frame_z0 + frame_z1) * 0.5), (0.014, H - 0.022, frame_z1 - frame_z0))
        add_box(bm_main, (x1 - 0.007, 0.0, (frame_z0 + frame_z1) * 0.5), (0.014, H - 0.022, frame_z1 - frame_z0))
    else:
        # Capa traseira: placa principal + moldura voltada para baixo (Z = 0)
        add_extruded_polygon_z(bm_main, outer_poly, z_base + 0.0035, z_base + COVER_THICK, inset_top=0.001, inset_bottom=0.001)
        frame_z0 = z_base
        frame_z1 = z_base + 0.0038
        add_box(bm_main, ((x0 + x1) * 0.5, y1 - 0.008, (frame_z0 + frame_z1) * 0.5), (x1 - x0 - 0.014, 0.014, frame_z1 - frame_z0))
        add_box(bm_main, ((x0 + x1) * 0.5, y0 + 0.008, (frame_z0 + frame_z1) * 0.5), (x1 - x0 - 0.014, 0.014, frame_z1 - frame_z0))
        add_box(bm_main, (x0 + 0.007, 0.0, (frame_z0 + frame_z1) * 0.5), (0.014, H - 0.022, frame_z1 - frame_z0))
        add_box(bm_main, (x1 - 0.007, 0.0, (frame_z0 + frame_z1) * 0.5), (0.014, H - 0.022, frame_z1 - frame_z0))

    # 4 Cantoneiras blindadas chanfradas (formato robusto de armadura em L chanfrado igual ao conceito 3D!)
    cz0 = (z_base + 0.0045) if is_top else (z_base - 0.0012)
    cz1 = (z_base + COVER_THICK + 0.0032) if is_top else (z_base + 0.0065)
    cs = 0.052  # alcance maior das cantoneiras igual ao conceito 3D
    ck = 0.017  # largura das abas da cantoneira
    corners = [
        # Top-Right (+X, +Y)
        [(x1 - cs, y1 + 0.0015), (x1 - 0.005, y1 + 0.0015), (x1 + 0.0015, y1 - 0.005), (x1 + 0.0015, y1 - cs), (x1 - ck, y1 - cs + 0.009), (x1 - cs + 0.009, y1 - ck)],
        # Bottom-Right (+X, -Y)
        [(x1 + 0.0015, y0 + cs), (x1 + 0.0015, y0 + 0.005), (x1 - 0.005, y0 - 0.0015), (x1 - cs, y0 - 0.0015), (x1 - cs + 0.009, y0 + ck), (x1 - ck, y0 + cs - 0.009)],
        # Top-Left (-X, +Y)
        [(x0 - 0.0015, y1 - cs), (x0 - 0.0015, y1 - 0.005), (x0 + 0.005, y1 + 0.0015), (x0 + cs, y1 + 0.0015), (x0 + cs - 0.009, y1 - ck), (x0 + ck, y1 - cs + 0.009)],
        # Bottom-Left (-X, -Y)
        [(x0 + cs, y0 - 0.0015), (x0 + 0.005, y0 - 0.0015), (x0 - 0.0015, y0 + 0.005), (x0 - 0.0015, y0 + cs), (x0 + ck, y0 + cs - 0.009), (x0 + cs - 0.009, y0 + ck)],
    ]
    for poly in corners:
        add_extruded_polygon_z(
            bm_trim, poly, cz0, cz1,
            inset_top=0.0028 if is_top else 0.0006,
            inset_bottom=0.0006 if is_top else 0.0028,
        )

    # 2 Travas / presilhas blindadas na borda direita (+X) como visto na Vista Frontal e Aberta
    for ty in (-0.068, 0.068):
        add_box(bm_trim, (x1 + 0.002, ty, z_base + COVER_THICK * 0.5), (0.007, 0.016, COVER_THICK + 0.002))

    # Moldura chanfrada interna na borda da lombada (dobradiça visual)
    add_box(bm_trim, (x0 + 0.002, 0.0, z_base + COVER_THICK * 0.5), (0.008, H - 0.016, COVER_THICK + 0.001))

    obj_main = finalize_lowpoly_obj(f"{prefix}_Plate", bm_main, "01_Covers", mat_dark, bevel_w=0.0012)
    obj_trim = finalize_lowpoly_obj(f"{prefix}_ArmorTrim", bm_trim, "01_Covers", mat_trim, bevel_w=0.0010)
    return obj_main, obj_trim


def build_spine_and_internal_pcb(mat_dark, mat_trim, mat_pcb, mat_cyan, mat_mag):
    """
    Constrói a lombada poligonal segmentada em 3 blocos (Superior, Central, Inferior) +
    Núcleo Interno PCB em relevo (2 microchips + trilhas) visível quando o livro abre.
    """
    bm_spine = bmesh.new()
    bm_trim = bmesh.new()

    # Perfil em C poligonal (3 facetas externas) ao longo de Y, ligando Z=0.002 .. Z=0.063
    # X externo máximo da lombada: -0.119; X interno (encosto das dobradiças): -0.104
    def add_spine_segment(y_start, y_end, x_outer=-0.119, z_pad=0.0015):
        prof = [
            (-0.103, z_pad),
            (x_outer + 0.008, z_pad),
            (x_outer, 0.014),
            (x_outer, T - 0.014),
            (x_outer + 0.008, T - z_pad),
            (-0.103, T - z_pad),
            (-0.103, T - 0.011),
            (-0.109, T - 0.015),
            (-0.109, 0.015),
            (-0.103, 0.011),
        ]
        v0 = [bm_spine.verts.new((px, y_start, pz)) for px, pz in prof]
        v1 = [bm_spine.verts.new((px, y_end, pz)) for px, pz in prof]
        n = len(prof)
        bm_spine.faces.new(v0)
        bm_spine.faces.new(list(reversed(v1)))
        for i in range(n):
            j = (i + 1) % n
            bm_spine.faces.new((v0[i], v1[i], v1[j], v0[j]))

    # 3 segmentos com fendas sutis de armadura entre si (como na Vista Lateral do blueprint)
    add_spine_segment(-HALF_H + 0.002, -0.079, x_outer=-0.119, z_pad=0.0015)  # Módulo Inferior
    add_spine_segment(-0.076,  0.076, x_outer=-0.117, z_pad=0.0025)          # Módulo Central (levemente recuado para circuitos/cabos)
    add_spine_segment( 0.079,  HALF_H - 0.002, x_outer=-0.119, z_pad=0.0015) # Módulo Superior

    # Costelas / anéis separadores rentes ao perfil da lombada
    for gy in (-0.0775, 0.0775):
        add_box(bm_trim, (-0.1115, gy, T * 0.5), (0.012, 0.0045, T - 0.009))

    # Molduras finais no topo e base da lombada
    for ey in (-HALF_H + 0.003, HALF_H - 0.003):
        add_box(bm_trim, (-0.111, ey, T * 0.5), (0.012, 0.0045, T - 0.010))

    finalize_lowpoly_obj("Spine_Body", bm_spine, "02_Spine_Cables", mat_dark, bevel_w=0.0009)
    finalize_lowpoly_obj("Spine_JointTrim", bm_trim, "02_Spine_Cables", mat_trim, bevel_w=0.0007)

    # Núcleo Interno da Lombada (PCB em relevo na face interna X = -0.107, visível quando abre em 155°!)
    bm_pcb = bmesh.new()
    bm_pcb_cyan = bmesh.new()
    bm_pcb_mag = bmesh.new()
    bm_pcb_pins = bmesh.new()

    # Placa PCB principal cobrindo o interior da lombada
    add_box(bm_pcb, (-0.107, 0.0, T * 0.5), (0.004, H - 0.024, 0.036))

    # 2 Microchips internos elevados (igual à vista "DELA ABERTO" do blueprint!)
    for chip_y in (-0.045, 0.045):
        add_box(bm_pcb, (-0.1035, chip_y, T * 0.5), (0.0035, 0.024, 0.018))
        # Pinos metálicos laterais do microchip
        for p_idx in range(-2, 3):
            py = chip_y + p_idx * 0.0042
            add_box(bm_pcb_pins, (-0.1045, py, T * 0.5 - 0.011), (0.002, 0.0018, 0.004))
            add_box(bm_pcb_pins, (-0.1045, py, T * 0.5 + 0.011), (0.002, 0.0018, 0.004))

    # Trilhas neon na placa PCB interna (ciano + magenta)
    for tz, target_bm in [(-0.012, bm_pcb_cyan), (-0.006, bm_pcb_mag), (0.006, bm_pcb_cyan), (0.012, bm_pcb_mag)]:
        add_box(target_bm, (-0.1046, 0.0, T * 0.5 + tz), (0.0014, H - 0.046, 0.0018))

    finalize_lowpoly_obj("Spine_Internal_PCB", bm_pcb, "02_Spine_Cables", mat_pcb)
    finalize_lowpoly_obj("Spine_Internal_PCB_Pins", bm_pcb_pins, "02_Spine_Cables", mat_trim)
    finalize_lowpoly_obj("Spine_Internal_PCB_Cyan", bm_pcb_cyan, "02_Spine_Cables", mat_cyan)
    finalize_lowpoly_obj("Spine_Internal_PCB_Magenta", bm_pcb_mag, "02_Spine_Cables", mat_mag)


def run_phase1():
    clear_scene()
    mat_dark = make_placeholder_mat("MAT_Armor_Dark", (0.08, 0.10, 0.17, 1.0), metallic=0.80, roughness=0.42)
    mat_trim = make_placeholder_mat("MAT_Armor_Trim", (0.18, 0.22, 0.31, 1.0), metallic=0.88, roughness=0.30)
    mat_pcb  = make_placeholder_mat("MAT_PCB_Dark",   (0.05, 0.07, 0.12, 1.0), metallic=0.50, roughness=0.45)
    mat_cyan = make_placeholder_mat("MAT_Neon_Cyan",  (0.0, 0.94, 1.0, 1.0), metallic=0.1, roughness=0.2, emission=9.0)
    mat_mag  = make_placeholder_mat("MAT_Neon_Magenta", (1.0, 0.08, 0.74, 1.0), metallic=0.1, roughness=0.2, emission=9.0)

    # Capa traseira (inferior, Z = 0.000 .. 0.011) e Capa frontal (superior, Z = 0.054 .. 0.065)
    build_cover_assembly("Cover_Back",  0.000, is_top=False, mat_dark=mat_dark, mat_trim=mat_trim)
    build_cover_assembly("Cover_Front", T - COVER_THICK, is_top=True, mat_dark=mat_dark, mat_trim=mat_trim)
    build_spine_and_internal_pcb(mat_dark, mat_trim, mat_pcb, mat_cyan, mat_mag)

    # Garantir transformações aplicadas (escala=1, rot=0)
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
            obj.select_set(False)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[FASE 1] Blockout salvo em {BLEND_OUT}")


if __name__ == "__main__":
    run_phase1()
    import render_checkpoint
    render_checkpoint.render_views(
        BLEND_OUT,
        [
            ("grimoire_p1_top.png",   (0.0, 0.0, 0.55),     (0.0, 0.0, 0.032), 50, 0.36),
            ("grimoire_p1_spine.png", (-0.55, 0.0, 0.032),  (-0.11, 0.0, 0.032), 50, 0.34),
            ("grimoire_p1_34.png",    (-0.28, -0.30, 0.28), (0.0, 0.0, 0.032), 55, None),
        ],
        frame=1,
    )
