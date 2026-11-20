import bpy
import bmesh
import math
import mathutils
import os
import random

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS HIGH-DETAIL REBUILD:
# ITEM 5 (planetary_mine) & ITEM 7 (CrystalCluster)
# - Montanha organica arredondada e esculpida (Subdivision + Noise 3D + Cavidade
#   profunda de caverna escavada em arco)
# - Arco da entrada da mina com pedras de cantaria (keystones), vigas internas
#   escalonadas, tubulacao de ventilacao lateral, guindaste com polia e lanternas
# - Vagao de minerio (Minecart) cavo com borda rebiteada, eixo, rodas com aro,
#   para-choques, empilhado de rochas brutas e geodos de quartzo multi-facetados
# - Cristais reais estilo Quartzo/Ametista (corpo prismatico hexagonal com
#   degraus de crescimento + pontas romboedricas assimetricas + micro-cristais na base)
# ==============================================================================

import sys
sys.path.append(os.path.dirname(__file__))
from generate_individual_base_assets import (
    reset_scene,
    create_clay_or_pbr_mat,
    new_mesh_obj,
    finalize_bmesh,
    add_box_to_bmesh,
    add_cone_to_bmesh,
    render_studio_turntable_and_export,
)

def add_true_quartz_crystal(bm, base_pos, radius, height, tilt_x_deg=0.0, tilt_y_deg=0.0, yaw_deg=0.0, sides=6, seed=1):
    """
    Constroi um cristal de quartzo / mineral real de estudio (NUNCA um cone simples!):
    - Base alargada engastada na matriz rochosa
    - Corpo prismatico hexagonal com 3 aneis e leves facetas de crescimento (growth striations)
    - Terminacao piramidal dupla assimetrica (faces romboedricas alternadas como quartzo real)
    """
    rng = random.Random(seed)
    cx, cy, cz = base_pos
    rot = mathutils.Euler((math.radians(tilt_x_deg), math.radians(tilt_y_deg), math.radians(yaw_deg)), 'XYZ').to_matrix()

    def pt(lx, ly, lz):
        v = rot @ mathutils.Vector((lx, ly, lz))
        return (cx + v.x, cy + v.y, cz + v.z)

    # Assimetria natural de cada face do prisma hexagonal
    face_scales = [1.0 + rng.uniform(-0.14, 0.14) for _ in range(sides)]

    # 4 secoes ao longo do corpo + coroa inferior/superior da ponta
    levels = [
        (0.00, 0.88),
        (height * 0.22, 1.04),
        (height * 0.52, 0.98),
        (height * 0.72, 0.90),
        (height * 0.86, 0.54),
    ]
    rings = []
    for l_idx, (z_h, r_mult) in enumerate(levels):
        ring = []
        for i in range(sides):
            ang = (i / float(sides)) * math.pi * 2.0
            r_local = radius * r_mult * face_scales[i]
            # Na coroa (ultimo anel antes do apice), alterna a altura dos vertices (efeito romboedrico real do quartzo!)
            z_local = z_h
            if l_idx == 3:
                z_local += (0.04 if i % 2 == 0 else -0.03) * height
            elif l_idx == 4:
                z_local += (0.03 if i % 2 == 0 else -0.02) * height
            ring.append(bm.verts.new(pt(math.cos(ang) * r_local, math.sin(ang) * r_local, z_local)))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        rA, rB = rings[r_i], rings[r_i + 1]
        for i in range(sides):
            ni = (i + 1) % sides
            bm.faces.new((rA[i], rA[ni], rB[ni], rB[i]))

    # Ponta cinzelada / apice levemente deslocado
    apex = bm.verts.new(pt(radius * 0.06, -radius * 0.04, height))
    top_ring = rings[-1]
    for i in range(sides):
        ni = (i + 1) % sides
        bm.faces.new((top_ring[i], top_ring[ni], apex))

    bm.faces.new(reversed(rings[0]))

def add_sculpted_boulder(bm, center, rx, ry, rz, subdiv=2, seed=42):
    """
    Cria uma rocha organica arredondada e esculpida (usando IcoSphere + deslocamento 3D suave).
    """
    rng = random.Random(seed)
    temp = bmesh.new()
    bmesh.ops.create_icosphere(temp, subdivisions=subdiv, radius=1.0)

    cx, cy, cz = center
    vert_map = {}
    for v in temp.verts:
        nx, ny, nz = v.co.x, v.co.y, v.co.z
        # Deformacao organica suave multi-frequencia
        n1 = math.sin(nx * 2.7 + seed) * math.cos(ny * 2.5 - seed) * 0.14
        n2 = math.cos(nz * 3.2 + nx * 2.1) * 0.10
        scale_f = 1.0 + n1 + n2
        px = cx + nx * rx * scale_f
        py = cy + ny * ry * scale_f
        # Achata a base se estiver abaixo de zero
        pz = cz + (nz * rz * scale_f if nz >= -0.2 else nz * rz * 0.45)
        vert_map[v] = bm.verts.new((px, py, pz))

    for f in temp.faces:
        bm.faces.new([vert_map[v] for v in f.verts])
    temp.free()

def add_organic_rounded_mine_mountain(bm, center=(0, 0.28, 0)):
    """
    Constroi um domo de montanha arredondado, organico e detalhado (36 segmentos x 14 aneis)
    com uma cavidade de tunel em arco profundo escavada na face frontal (-Y) para que o portico
    e o interior escuro da galeria fiquem 100% visiveis na frente!
    """
    cx, cy, cz = center
    n_seg = 40
    n_rings = 16
    max_h = 1.56
    base_r = 1.12

    rings = []
    for r_i in range(n_rings + 1):
        t = r_i / float(n_rings)
        z_h = max_h * math.sin(t * math.pi * 0.5)
        rad_base = base_r * math.cos(t * math.pi * 0.46)
        if r_i == n_rings:
            rad_base = 0.08

        ring = []
        for s_i in range(n_seg):
            ang = (s_i / float(n_seg)) * math.pi * 2.0
            ca, sa = math.cos(ang), math.sin(ang)

            lobe1 = math.sin(ang * 3.0 + 0.6) * 0.10 * (1.0 - t * 0.5)
            lobe2 = math.cos(ang * 5.0 - t * 3.0) * 0.05 * (1.0 - t * 0.4)
            shelf = math.sin(t * math.pi * 4.0) * 0.03

            r_curr = max(0.05, rad_base + lobe1 + lobe2 + shelf)
            px = cx + ca * r_curr
            py = cy + sa * r_curr
            pz = cz + z_h + math.cos(ang * 4.0 + t * 5.0) * 0.025 * (1.0 - t)

            # Achata a fachada frontal (-Y) e escava uma abobada profunda para dentro (+Y) na boca do tunel!
            if sa < -0.20:
                if py < -0.46:
                    py = -0.46 + (py + 0.46) * 0.25
                arch_w = abs(px - cx)
                if arch_w < 0.52 and pz < cz + 0.90:
                    norm_w = arch_w / 0.52
                    arch_top = 0.86 * math.sqrt(max(0.0, 1.0 - norm_w * norm_w))
                    if pz < cz + arch_top:
                        depth_factor = (1.0 - norm_w * norm_w) * (1.0 - (pz / (cz + arch_top + 0.02)) ** 2)
                        py = max(py, -0.44 + 0.85 * depth_factor)

            ring.append(bm.verts.new((px, py, pz)))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        rA, rB = rings[r_i], rings[r_i + 1]
        for s_i in range(n_seg):
            ns = (s_i + 1) % n_seg
            bm.faces.new((rA[s_i], rA[ns], rB[ns], rB[s_i]))

    bm.faces.new(reversed(rings[0]))
    bm.faces.new(rings[-1])

    # Contrafortes e matacoes arredondados ao redor da montanha (sem bloquear a frente -Y!)
    add_sculpted_boulder(bm, (cx - 0.84, cy + 0.15, cz + 0.34), 0.46, 0.42, 0.50, subdiv=2, seed=11)
    add_sculpted_boulder(bm, (cx + 0.82, cy + 0.18, cz + 0.32), 0.44, 0.40, 0.48, subdiv=2, seed=23)
    add_sculpted_boulder(bm, (cx - 0.50, cy + 0.72, cz + 0.44), 0.50, 0.45, 0.60, subdiv=2, seed=37)
    add_sculpted_boulder(bm, (cx + 0.66, cy - 0.42, cz + 0.20), 0.28, 0.24, 0.26, subdiv=2, seed=51)
    add_sculpted_boulder(bm, (cx - 0.68, cy - 0.40, cz + 0.20), 0.28, 0.24, 0.25, subdiv=2, seed=67)

def build_hollow_detailed_minecart(bm_metal, bm_wood, bm_rock, bm_crys, cart_center):
    """
    Constroi um Vagao de Mineracao (Minecart) rico em detalhes:
    - Cacamba metalica CAVA por dentro (paredes com espessura, borda superior reforcada e cintas laterais)
    - Chassi inferior de vigas de aco + para-choques dianteiro/traseiro
    - 4 Rodas flangeadas com cubo central e eixos passantes
    - Interior cheio de pedras de minerio esculpidas e multiplos cristais de quartzo reais brotando!
    """
    mx, my, mz = cart_center

    # Chassi inferior + para-choques
    add_box_to_bmesh(bm_metal, (mx, my, mz + 0.11), (0.42, 0.62, 0.05))
    add_box_to_bmesh(bm_metal, (mx, my - 0.33, mz + 0.11), (0.34, 0.05, 0.06))
    add_box_to_bmesh(bm_metal, (mx, my + 0.33, mz + 0.11), (0.34, 0.05, 0.06))

    # Eixos e 4 Rodas Flangeadas de 16 lados com calota central
    for wy in (-0.18, 0.18):
        add_cone_to_bmesh(bm_metal, (mx - 0.25, my + wy, mz + 0.09), 0.03, 0.03, 0.50, sides=12, tilt_y_deg=90.0)
        for side in (-1.0, 1.0):
            wx = mx + side * 0.23
            # Flange interna maior + banda de rodagem + cubo
            add_cone_to_bmesh(bm_metal, (wx, my + wy, mz + 0.09), 0.10, 0.10, 0.025, sides=16, tilt_y_deg=90.0 * side)
            add_cone_to_bmesh(bm_metal, (wx + side * 0.02, my + wy, mz + 0.09), 0.085, 0.085, 0.035, sides=16, tilt_y_deg=90.0 * side)
            add_cone_to_bmesh(bm_metal, (wx + side * 0.05, my + wy, mz + 0.09), 0.035, 0.03, 0.025, sides=12, tilt_y_deg=90.0 * side)

    # Cacamba Trapezoidal Cava (Fundo + 4 Paredes inclinadas + Borda tubular superior + Cintas de rebite)
    add_box_to_bmesh(bm_metal, (mx, my, mz + 0.15), (0.44, 0.54, 0.04)) # Fundo
    # Paredes laterais esquerda/direita
    add_box_to_bmesh(bm_metal, (mx - 0.22, my, mz + 0.28), (0.04, 0.56, 0.26), yaw_deg=0.0)
    add_box_to_bmesh(bm_metal, (mx + 0.22, my, mz + 0.28), (0.04, 0.56, 0.26), yaw_deg=0.0)
    # Paredes frontal e traseira
    add_box_to_bmesh(bm_metal, (mx, my - 0.27, mz + 0.28), (0.46, 0.04, 0.26), pitch_deg=-5.0)
    add_box_to_bmesh(bm_metal, (mx, my + 0.27, mz + 0.28), (0.46, 0.04, 0.26), pitch_deg=5.0)

    # Borda superior reforcada (Lip) ao redor da cacamba
    add_box_to_bmesh(bm_metal, (mx - 0.23, my, mz + 0.41), (0.065, 0.60, 0.04))
    add_box_to_bmesh(bm_metal, (mx + 0.23, my, mz + 0.41), (0.065, 0.60, 0.04))
    add_box_to_bmesh(bm_metal, (mx, my - 0.28, mz + 0.41), (0.52, 0.065, 0.04))
    add_box_to_bmesh(bm_metal, (mx, my + 0.28, mz + 0.41), (0.52, 0.065, 0.04))

    # Cintas metalicas verticais nas laterais da cacamba
    for sy_s in (-0.14, 0.0, 0.14):
        add_box_to_bmesh(bm_metal, (mx, my + sy_s, mz + 0.28), (0.49, 0.035, 0.25))

    # Leito de pedras de minerio esculpidas dentro da cacamba
    ore_positions = [
        (-0.10, -0.12, 0.30, 0.13, 0.12, 0.10, 101),
        ( 0.10, -0.10, 0.31, 0.14, 0.12, 0.11, 102),
        ( 0.00,  0.02, 0.33, 0.16, 0.15, 0.12, 103),
        (-0.11,  0.12, 0.30, 0.13, 0.13, 0.10, 104),
        ( 0.11,  0.13, 0.31, 0.13, 0.12, 0.10, 105),
    ]
    for ox, oy, oz, rx, ry, rz, s_id in ore_positions:
        add_sculpted_boulder(bm_rock, (mx + ox, my + oy, mz + oz), rx, ry, rz, subdiv=1, seed=s_id)

    # 9 Cristais de Quartzo Mult-Facetados Brotando em Diferentes Angulos dentro do Vagao!
    cart_crystals = [
        ( 0.00,  0.00, 0.34, 0.075, 0.34,  8.0,  -6.0,  15.0, 201),
        (-0.11, -0.08, 0.32, 0.060, 0.27, -18.0, -14.0, 45.0, 202),
        ( 0.12, -0.06, 0.32, 0.062, 0.29,  16.0,  18.0, 80.0, 203),
        (-0.08,  0.12, 0.32, 0.058, 0.25, -14.0,  20.0, 110.0, 204),
        ( 0.10,  0.11, 0.32, 0.055, 0.24,  20.0, -16.0, 145.0, 205),
        ( 0.02, -0.15, 0.31, 0.045, 0.19, -24.0,   5.0, 190.0, 206),
        (-0.14,  0.02, 0.31, 0.044, 0.18,   6.0, -25.0, 230.0, 207),
        ( 0.14,  0.02, 0.31, 0.044, 0.18,  -6.0,  25.0, 270.0, 208),
        ( 0.00,  0.15, 0.31, 0.048, 0.20,  22.0,   4.0, 310.0, 209),
    ]
    for cx_o, cy_o, cz_o, rad, h, tx, ty, yaw, seed in cart_crystals:
        add_true_quartz_crystal(bm_crys, (mx + cx_o, my + cy_o, mz + cz_o), rad, h, tx, ty, yaw, sides=6, seed=seed)

# ==============================================================================
# ITEM 5 REFEITO: MINA PLANETARIA ARREDONDADA E ULTRA-DETALHADA (planetary_mine)
# ==============================================================================
def rebuild_asset_05_planetary_mine():
    reset_scene()
    mat_slate = create_clay_or_pbr_mat("Mat_MineSlate", "tex_quarry_ore_vein.png", clay_tone=0.62, roughness=0.52)
    mat_wood = create_clay_or_pbr_mat("Mat_BarnWood", "tex_barn_wood_wall.png", clay_tone=0.76, roughness=0.50)
    mat_metal = create_clay_or_pbr_mat("Mat_DarkMetal", "tex_scifi_metal_dark.png", clay_tone=0.44, roughness=0.34)
    mat_crys = create_clay_or_pbr_mat("Mat_CyanGlow", "tex_crystal_energy.png", clay_tone=0.96, roughness=0.16)
    mat_dark_cave = create_clay_or_pbr_mat("Mat_CaveShadow", "", clay_tone=0.14, roughness=0.85)

    bm_slate = bmesh.new()
    bm_wood = bmesh.new()
    bm_metal = bmesh.new()
    bm_crys = bmesh.new()
    bm_cave = bmesh.new()

    # 1. Montanha Arredondada Organica com Contrafortes e Pedras Esculpidas
    add_organic_rounded_mine_mountain(bm_slate, center=(0.0, 0.22, 0.0))

    # 2. Arco de Entrada em Cantaria de Pedra + Vigas Escalonadas do Tunel + Escuridao Interna
    # Fundo escuro curvo da galeria em Y = -0.38
    add_cone_to_bmesh(bm_cave, (0.0, -0.38, 0.36), 0.42, 0.36, 0.20, sides=16, tilt_x_deg=90.0)

    # Arco de blocos de cantaria de pedra (Stone Archway + Keystone central) na fachada frontal (Y = -0.52)
    for a_i in range(9):
        ang = math.radians(-80.0 + a_i * 20.0)
        ax = math.sin(ang) * 0.48
        az = 0.38 + math.cos(ang) * 0.44
        is_keystone = (a_i == 4)
        stone_sz = (0.16, 0.22, 0.18) if is_keystone else (0.14, 0.18, 0.14)
        add_box_to_bmesh(bm_slate, (ax, -0.52, az), stone_sz, yaw_deg=90.0, pitch_deg=-80.0 + a_i * 20.0)

    # 3 Porticos de Madeira Chanfrados visiveis (Y = -0.62, -0.50, -0.38) + Escoras diagonais (Knee Braces)
    for p_idx, py_off in enumerate((-0.62, -0.50, -0.38)):
        sc = 1.0 - p_idx * 0.08
        pw = 0.45 * sc
        ph = 0.80 * sc
        add_box_to_bmesh(bm_wood, (-pw, py_off, ph * 0.5), (0.13 * sc, 0.13 * sc, ph), pitch_deg=2.0)
        add_box_to_bmesh(bm_wood, ( pw, py_off, ph * 0.5), (0.13 * sc, 0.13 * sc, ph), pitch_deg=2.0)
        add_box_to_bmesh(bm_wood, (0.0, py_off, ph + 0.04), (pw * 2.38, 0.16 * sc, 0.13 * sc))
        add_box_to_bmesh(bm_wood, (-pw + 0.12 * sc, py_off, ph - 0.08 * sc), (0.08 * sc, 0.10 * sc, 0.26 * sc), yaw_deg=90.0, pitch_deg=45.0)
        add_box_to_bmesh(bm_wood, ( pw - 0.12 * sc, py_off, ph - 0.08 * sc), (0.08 * sc, 0.10 * sc, 0.26 * sc), yaw_deg=90.0, pitch_deg=-45.0)

    # Cinta Metalica Rebiteada e Placa Tecnologica no Topo do Portico Principal
    add_box_to_bmesh(bm_metal, (-0.45, -0.62, 0.78), (0.15, 0.15, 0.08))
    add_box_to_bmesh(bm_metal, ( 0.45, -0.62, 0.78), (0.15, 0.15, 0.08))
    add_box_to_bmesh(bm_metal, ( 0.00, -0.71, 0.85), (0.50, 0.06, 0.14))

    # 2 Lanternas / Balizas de Mineracao Penduradas nas Laterais do Portico
    for side in (-1.0, 1.0):
        lx = side * 0.57
        add_box_to_bmesh(bm_metal, (lx, -0.66, 0.66), (0.12, 0.06, 0.05))
        add_cone_to_bmesh(bm_crys, (lx, -0.68, 0.52), 0.055, 0.04, 0.13, sides=8)
        add_cone_to_bmesh(bm_metal, (lx, -0.68, 0.64), 0.075, 0.02, 0.05, sides=8)

    # 3. Tubulacao Industrial de Ventilacao / Extracao na Lateral Direita (+X) e Guindaste com Polia na Esquerda (-X)
    add_cone_to_bmesh(bm_metal, (0.86, -0.22, 0.0), 0.16, 0.14, 0.68, sides=16)
    add_cone_to_bmesh(bm_metal, (0.86, -0.22, 0.68), 0.18, 0.18, 0.06, sides=16)
    add_cone_to_bmesh(bm_metal, (0.86, -0.22, 0.74), 0.13, 0.13, 0.38, sides=16)
    add_cone_to_bmesh(bm_metal, (0.86, -0.22, 1.12), 0.19, 0.04, 0.12, sides=16) # Chapeu exaustor

    # Braco de Guindaste Lateral (-X) com Roldana
    add_box_to_bmesh(bm_wood, (-0.72, -0.58, 0.55), (0.11, 0.11, 1.10))
    add_box_to_bmesh(bm_wood, (-0.56, -0.76, 1.02), (0.38, 0.48, 0.09), yaw_deg=25.0)
    add_cone_to_bmesh(bm_metal, (-0.44, -0.92, 0.94), 0.09, 0.09, 0.04, sides=14, tilt_y_deg=90.0)

    # 4. Trilhos Ferroviarios de Perfil I + Dormentes de Madeira + Vagao Detalhado
    for i in range(8):
        ty = -0.44 - i * 0.14
        add_box_to_bmesh(bm_wood, (0.0, ty, 0.02), (0.62, 0.075, 0.035))
        add_box_to_bmesh(bm_metal, (-0.19, ty, 0.045), (0.06, 0.05, 0.02))
        add_box_to_bmesh(bm_metal, ( 0.19, ty, 0.045), (0.06, 0.05, 0.02))
    add_box_to_bmesh(bm_metal, (-0.19, -0.92, 0.06), (0.045, 1.12, 0.045))
    add_box_to_bmesh(bm_metal, ( 0.19, -0.92, 0.06), (0.045, 1.12, 0.045))

    build_hollow_detailed_minecart(bm_metal, bm_wood, bm_slate, bm_crys, (0.0, -1.06, 0.06))

    # 5. Veios e Clusters de Cristais de Quartzo Brotando FORA da superficie da Montanha Arredondada
    mountain_crystals = [
        # Cluster lateral direito visivel
        ( 0.72, -0.58, 0.24, 0.09, 0.48,  22.0,  26.0,  30.0, 301),
        ( 0.84, -0.50, 0.20, 0.07, 0.34,  32.0,  34.0,  65.0, 302),
        ( 0.62, -0.66, 0.18, 0.06, 0.28,  16.0,  18.0,  10.0, 303),
        # Cluster superior esquerdo na rocha
        (-0.62, -0.25, 0.82, 0.085, 0.46, -22.0, -28.0, 120.0, 304),
        (-0.74, -0.15, 0.72, 0.065, 0.34, -28.0, -22.0, 155.0, 305),
        # Cluster no topo/ombro direito da montanha
        ( 0.48, -0.18, 1.05, 0.085, 0.46,  14.0,  26.0, 210.0, 306),
        ( 0.58, -0.10, 0.96, 0.065, 0.32,  20.0,  32.0, 245.0, 307),
    ]
    for cx_m, cy_m, cz_m, rad, h, tx, ty, yaw, seed in mountain_crystals:
        add_true_quartz_crystal(bm_crys, (cx_m, cy_m, cz_m), rad, h, tx, ty, yaw, sides=6, seed=seed)

    # Montanha usa Subdivision Surface + Smooth Shading para ficar redonda e organica!
    obj_s, m_s = new_mesh_obj("Mine_RoundedMountain", mat_slate, bevel_width=0.0, bevel_segments=1, subsurf_levels=1)
    finalize_bmesh(bm_slate, m_s, smooth_faces=True, auto_smooth_deg=65)

    obj_c, m_c = new_mesh_obj("Mine_CaveShadow", mat_dark_cave, bevel_width=0.0, bevel_segments=1)
    finalize_bmesh(bm_cave, m_c, smooth_faces=True)

    obj_w, m_w = new_mesh_obj("Mine_TimberFraming", mat_wood, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_wood, m_w, smooth_faces=False)

    obj_m, m_m = new_mesh_obj("Mine_CartRailsAndPipes", mat_metal, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_metal, m_m, smooth_faces=True, auto_smooth_deg=38)

    obj_g, m_g = new_mesh_obj("Mine_QuartzCrystals", mat_crys, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_crys, m_g, smooth_faces=False)

    render_studio_turntable_and_export(
        "planetary_mine",
        "Buildings",
        cam_loc=(3.25, -3.75, 2.35),
        target_loc=(0.0, -0.15, 0.65),
        lens=48,
        add_ground_disc=True
    )

# ==============================================================================
# ITEM 7 REFEITO: CLUSTER DE CRISTAIS DE QUARTZO / GEODO NATURAL (CrystalCluster)
# ==============================================================================
def rebuild_asset_07_crystal_cluster():
    reset_scene()
    mat_rock = create_clay_or_pbr_mat("Mat_GeodeMatrixRock", "tex_quarry_slate.png", clay_tone=0.52, roughness=0.58)
    mat_crys_main = create_clay_or_pbr_mat("Mat_QuartzCrystalMain", "tex_crystal_energy.png", clay_tone=0.94, roughness=0.14)
    mat_crys_sub = create_clay_or_pbr_mat("Mat_QuartzCrystalSub", "tex_crystal_energy.png", clay_tone=0.82, roughness=0.20)

    bm_rock = bmesh.new()
    bm_crys_main = bmesh.new()
    bm_crys_sub = bmesh.new()

    # 1. Base de Matriz Rochosa Esculpida e Arredondada (Geodo aberto com multiplas pedras organicas)
    add_sculpted_boulder(bm_rock, (0.0, 0.0, 0.16), 0.72, 0.68, 0.28, subdiv=2, seed=401)
    add_sculpted_boulder(bm_rock, (-0.38, -0.26, 0.14), 0.36, 0.32, 0.22, subdiv=2, seed=402)
    add_sculpted_boulder(bm_rock, ( 0.42, -0.22, 0.13), 0.34, 0.30, 0.20, subdiv=2, seed=403)
    add_sculpted_boulder(bm_rock, ( 0.26,  0.38, 0.15), 0.38, 0.34, 0.24, subdiv=2, seed=404)
    add_sculpted_boulder(bm_rock, (-0.32,  0.34, 0.14), 0.32, 0.30, 0.20, subdiv=2, seed=405)

    # 2. Formacao Principal de Quartzo Hexagonal com Terminacao Romboedrica Assimetrica (7 Torres Principais)
    main_formation = [
        ( 0.00,  0.00, 0.18, 0.22, 1.58,   4.0,  -3.0,  15.0, 501),
        (-0.22, -0.10, 0.16, 0.17, 1.22, -16.0, -14.0,  55.0, 502),
        ( 0.24, -0.08, 0.16, 0.18, 1.28,  15.0,  18.0,  95.0, 503),
        (-0.14,  0.22, 0.16, 0.16, 1.14,  14.0, -18.0, 140.0, 504),
        ( 0.18,  0.20, 0.16, 0.15, 1.06, -18.0,  14.0, 185.0, 505),
        (-0.36,  0.06, 0.14, 0.13, 0.88,  -8.0, -28.0, 225.0, 506),
        ( 0.36,  0.08, 0.14, 0.13, 0.84,   9.0,  28.0, 265.0, 507),
    ]
    for ox, oy, oz, rad, h, tx, ty, yaw, seed in main_formation:
        add_true_quartz_crystal(bm_crys_main, (ox, oy, oz), rad, h, tx, ty, yaw, sides=6, seed=seed)

    # 3. Coroa de 12 Cristais Secundarios e Micro-Drusas Brotando na Base em Angulos Radiais
    for i in range(12):
        ang_deg = i * 30.0 + 12.0
        ang = math.radians(ang_deg)
        dist = 0.36 + (i % 3) * 0.08
        ox = math.cos(ang) * dist
        oy = math.sin(ang) * dist
        oz = 0.12 + (i % 2) * 0.03
        rad = 0.075 + (i % 3) * 0.018
        h = 0.38 + (i % 4) * 0.11
        tilt_out = 26.0 + (i % 3) * 8.0
        tx = math.sin(ang) * tilt_out
        ty = -math.cos(ang) * tilt_out
        add_true_quartz_crystal(bm_crys_sub, (ox, oy, oz), rad, h, tx, ty, ang_deg, sides=6, seed=600 + i)

    obj_r, m_r = new_mesh_obj("Crystal_SculptedRockMatrix", mat_rock, bevel_width=0.0, bevel_segments=1, subsurf_levels=1)
    finalize_bmesh(bm_rock, m_r, smooth_faces=True, auto_smooth_deg=60)

    obj_cm, m_cm = new_mesh_obj("Crystal_PrimaryQuartzSpire", mat_crys_main, bevel_width=0.010, bevel_segments=2)
    finalize_bmesh(bm_crys_main, m_cm, smooth_faces=False)

    obj_cs, m_cs = new_mesh_obj("Crystal_SecondaryDruseShards", mat_crys_sub, bevel_width=0.007, bevel_segments=2)
    finalize_bmesh(bm_crys_sub, m_cs, smooth_faces=False)

    render_studio_turntable_and_export(
        "CrystalCluster",
        "Props",
        cam_loc=(3.2, -3.5, 2.25),
        target_loc=(0.0, 0.0, 0.78),
        lens=46,
        add_ground_disc=True
    )

if __name__ == "__main__":
    rebuild_asset_05_planetary_mine()
    rebuild_asset_07_crystal_cluster()
    print("[BLENDER AAA] Item 5 (Mina Planetaria) e Item 7 (CrystalCluster) reconstruidos com alto detalhe!")
