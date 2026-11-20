import bpy
import bmesh
import math
import mathutils
import os
import random
import sys

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS:
# 1) ARVORE INDIVIDUAL DETALHADA E TEXTURIZADA (tree.blend / tree.fbx)
#    - Tronco organico esculpido com raizes torcidas que abracam rochas/cristais
#    - Galhos secundarios visiveis + 5 copas frondosas esculpidas em camadas
# 2) MAPA MUNDO 4X MAIOR (68m x 68m) COM FRONTEIRAS NATURAIS GIGANTES:
#    - Norte (+Y): Cordilheira de Montanhas Rochosas com Veios de Minerio
#    - Oeste (-X): Floresta Densa de Arvores Gigantes fechando o horizonte
#    - Leste (+X): Grandes Dunas Esculpidas de Areia Dourada e Penhascos de Arenito
#    - Sul (-Y): Muralha Colossal de Geleira, Picos de Gelo e Neve Alpina
#    - Centro: Vale da Base dos Refugiados amplo, com rio sinuoso, pontes,
#      estradas e os 7 Slots de Construcao muito bem distribuidos!
# ==============================================================================

sys.path.append(os.path.dirname(__file__))
from generate_individual_base_assets import (
    reset_scene,
    new_mesh_obj,
    finalize_bmesh,
    add_box_to_bmesh,
    add_cone_to_bmesh,
)
from rebuild_mine_and_crystals import (
    add_true_quartz_crystal,
    add_sculpted_boulder,
)
from apply_textures_and_survivor_shader import (
    TEX_MAP,
    find_tex,
    create_survivor_textured_mat,
    save_export_and_render_survivor,
)

# TEX_MAP ja vem populado de apply_textures_and_survivor_shader com as 21 texturas macro de Textures/news!

def add_organic_foliage_cluster(bm, center, rx, ry, rz, lobes=7, seed=10):
    """
    Cria uma copa de folhagem organica e volumosa (nada de cone liso simples!):
    Usa uma cupula multi-anel com gomos/lobulos naturais de galhos de pinheiro/arvore cosmica.
    """
    cx, cy, cz = center
    n_seg = 24
    n_rings = 8
    rings = []
    for r_i in range(n_rings + 1):
        t = r_i / float(n_rings)
        z_off = rz * (t - 0.25)
        profile = math.sin(t * math.pi) ** 0.72
        if r_i == 0:
            profile = 0.25
        elif r_i == n_rings:
            profile = 0.06

        ring = []
        for s_i in range(n_seg):
            ang = (s_i / float(n_seg)) * math.pi * 2.0
            lobe_wave = 1.0 + 0.16 * math.sin(ang * lobes + seed + r_i * 0.7) + 0.08 * math.cos(ang * (lobes + 3) - seed)
            droop = -0.08 * rz * (1.0 - t) * max(0.0, math.sin(ang * lobes + seed))
            px = cx + math.cos(ang) * rx * profile * lobe_wave
            py = cy + math.sin(ang) * ry * profile * lobe_wave
            pz = cz + z_off + droop
            ring.append(bm.verts.new((px, py, pz)))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        rA, rB = rings[r_i], rings[r_i + 1]
        for s_i in range(n_seg):
            ns = (s_i + 1) % n_seg
            bm.faces.new((rA[s_i], rA[ns], rB[ns], rB[s_i]))
    bm.faces.new(reversed(rings[0]))
    bm.faces.new(rings[-1])

def add_curved_trunk_or_branch(bm, pts_and_radii, sides=12):
    """
    Cria um tronco ou galho ou raiz tortuosa conectando uma lista de (x, y, z, raio, rugosidade_casca).
    """
    rings = []
    for idx, (px, py, pz, rad, bark_grove) in enumerate(pts_and_radii):
        ring = []
        for i in range(sides):
            ang = (i / float(sides)) * math.pi * 2.0
            r_mod = rad * (1.0 + bark_grove * math.sin(ang * 4.0 + idx * 0.9))
            ring.append(bm.verts.new((px + math.cos(ang) * r_mod, py + math.sin(ang) * r_mod, pz)))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        rA, rB = rings[r_i], rings[r_i + 1]
        for i in range(sides):
            ni = (i + 1) % sides
            bm.faces.new((rA[i], rA[ni], rB[ni], rB[i]))
    bm.faces.new(reversed(rings[0]))
    bm.faces.new(rings[-1])

def add_complete_tree_to_bmeshes(bm_bark, bm_fol, bm_rock, bm_crys, origin, scale=1.0, seed=1, include_base_rocks=True):
    ox, oy, oz = origin
    s = scale

    # 1. Tronco principal levemente sinuoso e organico com sulcos de casca
    trunk_sections = [
        (ox + 0.00*s, oy + 0.00*s, oz + 0.00*s, 0.30*s, 0.14),
        (ox + 0.03*s, oy - 0.02*s, oz + 0.28*s, 0.22*s, 0.10),
        (ox - 0.02*s, oy + 0.03*s, oz + 0.62*s, 0.18*s, 0.08),
        (ox + 0.02*s, oy + 0.01*s, oz + 1.05*s, 0.14*s, 0.06),
        (ox + 0.00*s, oy + 0.00*s, oz + 1.55*s, 0.09*s, 0.05),
    ]
    add_curved_trunk_or_branch(bm_bark, trunk_sections, sides=14)

    # 2. 5 Raizes aparentes musgosas se espalhando no solo
    for r_i in range(5):
        ang = math.radians(r_i * 72.0 + 15.0)
        ca, sa = math.cos(ang), math.sin(ang)
        root_pts = [
            (ox + ca * 0.16*s, oy + sa * 0.16*s, oz + 0.24*s, 0.11*s, 0.08),
            (ox + ca * 0.34*s, oy + sa * 0.34*s, oz + 0.10*s, 0.08*s, 0.08),
            (ox + ca * 0.52*s, oy + sa * 0.52*s, oz + 0.01*s, 0.04*s, 0.05),
        ]
        add_curved_trunk_or_branch(bm_bark, root_pts, sides=8)

    # 3. 3 Galhos laterais robustos saindo do tronco para sustentar as copas
    branch_defs = [
        (0.65,  35.0, 0.45, 0.92),
        (0.88, 155.0, 0.42, 1.15),
        (1.08, 275.0, 0.38, 1.32),
    ]
    for z_start, ang_deg, dist, z_end in branch_defs:
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        b_pts = [
            (ox + ca * 0.08*s, oy + sa * 0.08*s, oz + z_start*s, 0.09*s, 0.06),
            (ox + ca * (dist*0.55)*s, oy + sa * (dist*0.55)*s, oz + ((z_start+z_end)*0.5)*s, 0.065*s, 0.05),
            (ox + ca * dist*s, oy + sa * dist*s, oz + z_end*s, 0.04*s, 0.04),
        ]
        add_curved_trunk_or_branch(bm_bark, b_pts, sides=8)

    # 4. Copas de Folhagem Organica em Camadas + Clusters nos Galhos Laterais
    canopy_layers = [
        (0.00,  0.00, 0.88, 0.86, 0.84, 0.52, 7, seed + 1),
        (0.36,  0.22, 0.96, 0.48, 0.46, 0.38, 6, seed + 2),
        (-0.34, 0.24, 1.16, 0.46, 0.44, 0.36, 6, seed + 3),
        (0.02, -0.32, 1.32, 0.44, 0.42, 0.36, 6, seed + 4),
        (0.00,  0.00, 1.38, 0.70, 0.68, 0.50, 7, seed + 5),
        (0.00,  0.00, 1.82, 0.52, 0.50, 0.46, 6, seed + 6),
        (0.00,  0.00, 2.20, 0.32, 0.32, 0.40, 5, seed + 7),
    ]
    for lx, ly, lz, rx, ry, rz, lobes, l_seed in canopy_layers:
        add_organic_foliage_cluster(bm_fol, (ox + lx*s, oy + ly*s, oz + lz*s), rx*s, ry*s, rz*s, lobes=lobes, seed=l_seed)

    if include_base_rocks and bm_rock is not None and bm_crys is not None:
        add_sculpted_boulder(bm_rock, (ox - 0.36*s, oy - 0.22*s, oz + 0.09*s), 0.20*s, 0.16*s, 0.14*s, subdiv=1, seed=seed+20)
        add_sculpted_boulder(bm_rock, (ox + 0.34*s, oy + 0.26*s, oz + 0.08*s), 0.18*s, 0.15*s, 0.12*s, subdiv=1, seed=seed+21)
        add_true_quartz_crystal(bm_crys, (ox - 0.40*s, oy - 0.28*s, oz + 0.08*s), 0.045*s, 0.24*s, -16.0, -18.0, 35.0, sides=6, seed=seed+30)
        add_true_quartz_crystal(bm_crys, (ox - 0.32*s, oy - 0.34*s, oz + 0.07*s), 0.035*s, 0.17*s, -22.0, -10.0, 80.0, sides=6, seed=seed+31)

# ==============================================================================
# 1. REBUILD & RENDER DA ARVORE INDIVIDUAL TEXTURIZADA (tree.blend / tree.fbx)
# ==============================================================================
def rebuild_and_render_individual_tree():
    reset_scene()
    mat_bark = create_survivor_textured_mat("MT_Bark", "bark", tex_scale=1.1, roughness=0.68, bump_strength=0.45, weathering=0.45)
    mat_fol = create_survivor_textured_mat("MT_Foliage", "foliage", tex_scale=0.95, roughness=0.52, bump_strength=0.38, weathering=0.25)
    mat_rock = create_survivor_textured_mat("MT_BaseRock", "slate", tex_scale=0.90, roughness=0.60, bump_strength=0.42, weathering=0.45)
    mat_crys = create_survivor_textured_mat("MT_RootCrystal", "crystal", tex_scale=0.90, roughness=0.15, bump_strength=0.20, weathering=0.0, emission_strength=2.6)

    bm_bark = bmesh.new()
    bm_fol = bmesh.new()
    bm_rock = bmesh.new()
    bm_crys = bmesh.new()

    add_complete_tree_to_bmeshes(bm_bark, bm_fol, bm_rock, bm_crys, (0.0, 0.0, 0.0), scale=1.0, seed=77, include_base_rocks=True)

    obj_b, m_b = new_mesh_obj("Tree_OrganicTrunkAndRoots", mat_bark, bevel_width=0.0, bevel_segments=1, subsurf_levels=1)
    finalize_bmesh(bm_bark, m_b, smooth_faces=True, auto_smooth_deg=65)

    obj_f, m_f = new_mesh_obj("Tree_LayeredFoliageCanopy", mat_fol, bevel_width=0.0, bevel_segments=1, subsurf_levels=1)
    finalize_bmesh(bm_fol, m_f, smooth_faces=True, auto_smooth_deg=65)

    obj_r, m_r = new_mesh_obj("Tree_RootBoulders", mat_rock, bevel_width=0.0, bevel_segments=1, subsurf_levels=1)
    finalize_bmesh(bm_rock, m_r, smooth_faces=True, auto_smooth_deg=60)

    obj_c, m_c = new_mesh_obj("Tree_RootQuartzSprouts", mat_crys, bevel_width=0.006, bevel_segments=2)
    finalize_bmesh(bm_crys, m_c, smooth_faces=False)

    save_export_and_render_survivor(
        "tree",
        "Props",
        "textured_tree.png",
        cam_loc=(4.1, -4.4, 2.75),
        target_loc=(0.0, 0.0, 1.15),
        lens=44,
        add_stage=True
    )

# ==============================================================================
# 2. MAPA MUNDO 4X MAIOR (68m x 68m) CERCADO POR MONTANHAS, FLORESTA, DUNAS E GELO
# ==============================================================================
def add_terrain_heightfield_grid(
    bm_dict,
    half_ext=34.0,
    step=1.0
):
    """
    Constroi uma malha de terreno contínua e esculpida 68m x 68m (4x a dimensao linear do anterior,
    16x a area total!) dividida por bioma para receber cada textura real sem costuras:
    - Centro (-18 a +18): Vale Verdejante da Base dos Refugiados, Rio Sinuoso, Estradas e Platôs dos 7 Slots
    - Norte (Y >= +18): Cordilheira de Montanhas Rochosas Esculpidas com Veios de Minério
    - Oeste (X <= -18): Colinas Florestais altas (onde ficam as Arvores Gigantes de Fronteira)
    - Leste (X >= +18): Grandes Dunas Onduladas de Areia Dourada do Deserto
    - Sul (Y <= -18): Muralha Colossal de Gelo Glacial e Picos Congelados
    """
    n = int((half_ext * 2.0) / step)
    min_c = -half_ext

    def get_height_and_mat(x, y):
        # Canal do Rio Sinuoso que corta o vale central de Norte a Sul (ao redor de X = -4.5 + sin(y))
        river_center_x = -4.5 + math.sin(y * 0.18) * 1.4
        dist_river = abs(x - river_center_x)
        if abs(y) < 19.5 and dist_river < 1.35:
            return 0.42, "water"

        # Estradas principais ligando os 7 Slots no Vale Central
        on_main_road = (
            (abs(y - 0.0) < 1.25 and -13.0 <= x <= 14.0) or
            (abs(x - 6.0) < 1.25 and -11.0 <= y <= 11.0) or
            (abs(x - (-9.0)) < 1.25 and -11.0 <= y <= 11.0)
        )

        # Canteiro central 3x3 / Fazenda (-3.5 <= x <= 1.5, -2.5 <= y <= 2.5)
        if -3.2 <= x <= 1.2 and -2.2 <= y <= 2.2:
            furrow = math.sin(y * 10.0) * 0.04
            return 0.52 + furrow, "tilled"

        # Platôs nivelados onde ficam os Slots da Base no Vale Central:
        # 1) Platô Nordeste da Nave & Base Hub (X de +4 a +15, Y de -7 a +12)
        if 4.0 <= x <= 15.5 and -7.0 <= y <= 12.5:
            if y >= 2.0:
                return 1.15, "stone" # Platô elevado da Doca da Nave e Arsenal
            return 0.68, "stone"     # Platô do Base Hub

        # 2) Platô Noroeste da Mina Planetária (X de -16 a -6, Y de +4 a +15)
        if -16.0 <= x <= -6.0 and 4.0 <= y <= 15.5:
            return 1.25, "slate"

        # 3) Platô Sul do Escudo Planetário (X de -3 a +5, Y de -14 a -7)
        if -3.0 <= x <= 5.0 and -14.5 <= y <= -7.0:
            return 1.05, "ice"

        # ======================================================================
        # FRONTEIRAS GIGANTES NAS 4 BORDAS DO MAPA (PARA NUNCA ACABAR NO NADA!)
        # ======================================================================
        # Fator de borda (sobe suavemente a partir de 17m do centro ate 34m)
        edge_north = max(0.0, (y - 16.0) / 18.0)   # +Y: Montanhas Rochosas
        edge_south = max(0.0, (-y - 16.0) / 18.0)  # -Y: Muralha de Gelo
        edge_east  = max(0.0, (x - 16.5) / 17.5)   # +X: Grandes Dunas de Areia
        edge_west  = max(0.0, (-x - 16.5) / 17.5)  # -X: Floresta de Arvores Gigantes

        # NORTE (+Y): Cordilheira de Montanhas Esculpidas (ate 11 metros de altura!)
        if edge_north > 0.0 and edge_north >= max(edge_east, edge_west) * 0.85:
            ridge = (
                math.sin(x * 0.28 + 0.5) * math.cos(y * 0.32) * 2.2 +
                math.cos(x * 0.65 - y * 0.45) * 1.1 +
                abs(math.sin(x * 0.18 + 1.2)) * 3.2
            )
            h = 0.75 + (edge_north ** 1.35) * 8.5 + max(0.0, ridge) * (0.4 + edge_north * 0.8)
            return h, ("slate" if h < 6.2 else "snow")

        # SUL (-Y): Muralha Colossal de Gelo & Picos Glaciais (ate 10.5 metros de altura!)
        if edge_south > 0.0 and edge_south >= max(edge_east, edge_west) * 0.85:
            glacier_spires = (
                abs(math.sin(x * 0.35 + 0.4) * math.cos(y * 0.40)) * 3.4 +
                math.sin(x * 0.80 - y * 0.60) * 0.9
            )
            # Parede escarpada em degraus de gelo
            cliff_step = math.floor((edge_south ** 1.1) * 5.0) * 1.15
            h = 0.65 + (edge_south ** 1.25) * 6.8 + cliff_step * 0.55 + glacier_spires * edge_south
            return h, ("ice" if (int(abs(x * 0.5)) % 3 != 0) else "snow")

        # LESTE (+X): Grandes Dunas Onduladas de Areia Dourada (ate 7.5 metros de altura!)
        if edge_east > 0.0:
            # Ondas de dunas varridas pelo vento (cristas diagonais suaves e altas)
            dune_wave1 = abs(math.sin(y * 0.22 + x * 0.18)) * 3.2
            dune_wave2 = math.cos(y * 0.14 - x * 0.25) * 1.6
            h = 0.55 + (edge_east ** 1.2) * 5.2 + (dune_wave1 + dune_wave2) * (0.3 + edge_east * 0.85)
            return h, "sand_dunes"

        # OESTE (-X): Colinas Altas da Floresta Gigante
        if edge_west > 0.0:
            hill = math.sin(y * 0.24) * math.cos(x * 0.28) * 1.8 + abs(math.cos(y * 0.15)) * 1.6
            h = 0.58 + (edge_west ** 1.25) * 4.8 + hill * edge_west
            return h, "grass"

        if on_main_road:
            return 0.54, "dirt"

        # Vale Central Verdejante com ondulação natural suave
        gentle = math.sin(x * 0.25) * math.cos(y * 0.25) * 0.08
        return 0.55 + gentle, "grass"

    # Gera a grade de vertices (n+1 x n+1) e cria as faces no bmesh correspondente ao bioma
    grid_h = [[0.0] * (n + 1) for _ in range(n + 1)]
    grid_m = [["grass"] * (n + 1) for _ in range(n + 1)]

    for ix in range(n + 1):
        wx = min_c + ix * step
        for iy in range(n + 1):
            wy = min_c + iy * step
            h, m_key = get_height_and_mat(wx, wy)
            grid_h[ix][iy] = h
            grid_m[ix][iy] = m_key

    for ix in range(n):
        wx0 = min_c + ix * step
        wx1 = wx0 + step
        for iy in range(n):
            wy0 = min_c + iy * step
            wy1 = wy0 + step

            m_key = grid_m[ix][iy]
            bm = bm_dict[m_key]

            if m_key == "water":
                v00 = bm.verts.new((wx0, wy0, 0.44))
                v10 = bm.verts.new((wx1, wy0, 0.44))
                v11 = bm.verts.new((wx1, wy1, 0.44))
                v01 = bm.verts.new((wx0, wy1, 0.44))
            else:
                v00 = bm.verts.new((wx0, wy0, grid_h[ix][iy]))
                v10 = bm.verts.new((wx1, wy0, grid_h[ix+1][iy]))
                v11 = bm.verts.new((wx1, wy1, grid_h[ix+1][iy+1]))
                v01 = bm.verts.new((wx0, wy1, grid_h[ix][iy+1]))
            bm.faces.new((v00, v10, v11, v01))

def rebuild_4x_world_base_map_with_natural_borders():
    reset_scene()

    m_grass = create_survivor_textured_mat("M_Grass", "grass", tex_scale=0.18, roughness=0.65, bump_strength=0.28, weathering=0.22)
    m_dirt = create_survivor_textured_mat("M_Dirt", "dirt", tex_scale=0.22, roughness=0.75, bump_strength=0.35, weathering=0.35)
    m_tilled = create_survivor_textured_mat("M_Tilled", "tilled", tex_scale=0.35, roughness=0.60, bump_strength=0.45, weathering=0.20)
    m_stone = create_survivor_textured_mat("M_Stone", "slate", tex_scale=0.20, roughness=0.55, bump_strength=0.38, weathering=0.40)
    m_slate = create_survivor_textured_mat("M_Slate", "ore_rock", tex_scale=0.18, roughness=0.50, bump_strength=0.48, weathering=0.35)
    m_ice = create_survivor_textured_mat("M_GlacierIce", "ice", tex_scale=0.18, roughness=0.20, bump_strength=0.35, weathering=0.15)
    m_snow = create_survivor_textured_mat("M_AlpineSnow", "snow", tex_scale=0.20, roughness=0.55, bump_strength=0.30, weathering=0.10)
    m_dunes = create_survivor_textured_mat("M_GoldenSandDunes", "sand_dunes", tex_scale=0.16, roughness=0.62, bump_strength=0.42, weathering=0.18)
    m_water = create_survivor_textured_mat("M_Water", "water", tex_scale=0.20, roughness=0.08, bump_strength=0.18, weathering=0.0)
    m_slot = create_survivor_textured_mat("M_Slot", "concrete", tex_scale=0.42, roughness=0.55, metallic=0.35, bump_strength=0.38, weathering=0.45)
    m_border = create_survivor_textured_mat("M_Border", "crystal", tex_scale=0.5, roughness=0.18, weathering=0.0, emission_strength=2.6)
    m_metal = create_survivor_textured_mat("M_Metal", "gunmetal", tex_scale=0.5, roughness=0.45, metallic=0.75, weathering=0.55)
    m_bark = create_survivor_textured_mat("M_BorderTreeBark", "bark", tex_scale=0.8, roughness=0.68, bump_strength=0.40, weathering=0.40)
    m_fol = create_survivor_textured_mat("M_BorderTreeFoliage", "foliage", tex_scale=0.7, roughness=0.52, bump_strength=0.35, weathering=0.22)
    m_ped = create_survivor_textured_mat("M_Ped", "terracotta", tex_scale=0.08, roughness=0.68, bump_strength=0.42, weathering=0.45)

    bm_dict = {
        "grass": bmesh.new(),
        "dirt": bmesh.new(),
        "tilled": bmesh.new(),
        "stone": bmesh.new(),
        "slate": bmesh.new(),
        "ice": bmesh.new(),
        "snow": bmesh.new(),
        "sand_dunes": bmesh.new(),
        "water": bmesh.new(),
    }
    bm_slot_pad = bmesh.new()
    bm_slot_border = bmesh.new()
    bm_metal = bmesh.new()
    bm_bark = bmesh.new()
    bm_fol = bmesh.new()
    bm_pedestal = bmesh.new()

    # 1. Terreno Continuo 68m x 68m (4X Maior!) com Vale Central + 4 Fronteiras Naturais
    add_terrain_heightfield_grid(bm_dict, half_ext=34.0, step=1.0)

    # Pedestal Rochoso sob o Mapa Mundo 68x68
    add_cone_to_bmesh(bm_pedestal, (0.0, 0.0, -14.0), 16.0, 49.0, 14.2, sides=24, yaw_deg=7.5)

    # 2. ELEMENTOS ESCULPIDOS EXTRAS NAS 4 FRONTEIRAS DO MAPA MUNDO:
    # A) NORTE (+Y): Picos de Montanha Esculpidos Gigantes fechando o horizonte Norte
    north_peaks = [
        (-24.0, 27.0, 3.5, 6.5, 5.5, 8.5, 1001),
        (-14.0, 28.5, 4.0, 7.0, 6.0, 9.8, 1002),
        ( -3.0, 29.0, 4.2, 7.5, 6.2, 10.5, 1003),
        (  8.0, 28.5, 4.0, 7.2, 6.0, 9.6, 1004),
        ( 19.0, 27.5, 3.8, 6.8, 5.8, 8.8, 1005),
        ( 27.0, 25.5, 3.2, 5.8, 5.2, 7.5, 1006),
    ]
    for px, py, pz, rx, ry, rz, seed in north_peaks:
        add_sculpted_boulder(bm_dict["slate"], (px, py, pz), rx, ry, rz, subdiv=2, seed=seed)

    # B) OESTE (-X): Floresta de Arvores Gigantes + Matacoes fechando o lado Oeste e Noroeste
    west_giant_trees = [
        (-25.0, -20.0, 3.2, 2.4, 1101),
        (-27.5, -13.0, 3.8, 2.8, 1102),
        (-23.5,  -7.0, 2.6, 2.2, 1103),
        (-28.0,  -1.0, 4.1, 3.0, 1104),
        (-24.0,   5.5, 2.8, 2.3, 1105),
        (-27.5,  12.0, 3.9, 2.9, 1106),
        (-24.5,  18.5, 3.4, 2.5, 1107),
        (-20.0, -15.5, 1.9, 1.8, 1108),
        (-19.5,   9.0, 1.8, 1.7, 1109),
        (-21.0,  22.0, 3.6, 2.4, 1110),
    ]
    for tx, ty, tz, sc, seed in west_giant_trees:
        add_complete_tree_to_bmeshes(bm_bark, bm_fol, None, None, (tx, ty, tz), scale=sc, seed=seed, include_base_rocks=False)

    # C) LESTE (+X): Grandes Dunas Esculpidas de Areia Dourada e Cristas do Deserto fechando o Leste
    east_mega_dunes = [
        (25.5, -19.0, 2.2, 6.2, 8.5, 4.5, 1201),
        (28.0,  -9.0, 2.8, 6.8, 9.5, 5.4, 1202),
        (24.0,   0.0, 2.0, 5.5, 7.8, 3.8, 1203),
        (28.5,   8.5, 3.0, 7.0, 9.2, 5.6, 1204),
        (25.5,  18.0, 2.5, 6.4, 8.4, 4.8, 1205),
    ]
    for dx, dy, dz, rx, ry, rz, seed in east_mega_dunes:
        add_sculpted_boulder(bm_dict["sand_dunes"], (dx, dy, dz), rx, ry, rz, subdiv=2, seed=seed)

    # D) SUL (-Y): Muralha Colossal de Gelo Glacial, Torres de Gelo Facetadas e Maciços Congelados
    south_ice_walls = [
        (-24.0, -27.0, 3.0, 6.0, 5.0, 8.2, 1301),
        (-13.0, -28.5, 3.5, 6.8, 5.4, 9.4, 1302),
        ( -1.5, -29.0, 3.8, 7.2, 5.6, 10.2, 1303),
        ( 10.5, -28.5, 3.5, 6.8, 5.4, 9.2, 1304),
        ( 21.5, -27.0, 3.0, 6.2, 5.0, 8.0, 1305),
    ]
    for gx, gy, gz, rx, ry, rz, seed in south_ice_walls:
        add_sculpted_boulder(bm_dict["ice"], (gx, gy, gz), rx, ry, rz, subdiv=2, seed=seed)
        # Torres de Cristal de Gelo Pontiagudas na Muralha Sul
        add_true_quartz_crystal(bm_dict["ice"], (gx - 2.2, gy + 2.5, gz - 0.5), 1.45, 7.5, -12.0, 8.0, 25.0, sides=6, seed=seed+50)
        add_true_quartz_crystal(bm_dict["ice"], (gx + 2.4, gy + 2.2, gz - 0.5), 1.25, 6.8, -14.0, -10.0, 75.0, sides=6, seed=seed+51)

    # 3. OS 7 SLOTS DE CONSTRUCAO BEM ESPACADOS NO VALE CENTRAL (4X MAIS AMPLO):
    slots = [
        # (id, center_x, center_y, width, depth, surface_z)
        ("Slot_BaseHub_2x2",          7.5,  -3.5, 3.2, 3.2, 0.70),
        ("Slot_CosmicBarn_2x2",     -10.5,  -8.5, 3.2, 3.2, 0.58),
        ("Slot_StarshipDock_3x2",    10.0,   6.5, 4.6, 3.4, 1.17),
        ("Slot_PlanetaryMine_2x2",  -11.0,   9.5, 3.6, 3.6, 1.27),
        ("Slot_ArmoryForge_2x2",      5.5,   8.5, 3.2, 3.2, 1.17),
        ("Slot_PlanetaryShield_2x2",  1.0, -10.5, 3.4, 3.4, 1.07),
    ]
    for slot_id, cx, cy, ww, hw, surf_z in slots:
        add_box_to_bmesh(bm_slot_pad, (cx, cy, surf_z + 0.05), (ww, hw, 0.10))
        t = 0.12
        add_box_to_bmesh(bm_slot_border, (cx, cy - hw * 0.46, surf_z + 0.11), (ww * 0.92, t, 0.04))
        add_box_to_bmesh(bm_slot_border, (cx, cy + hw * 0.46, surf_z + 0.11), (ww * 0.92, t, 0.04))
        add_box_to_bmesh(bm_slot_border, (cx - ww * 0.46, cy, surf_z + 0.11), (t, hw * 0.92 - t * 2, 0.04))
        add_box_to_bmesh(bm_slot_border, (cx + ww * 0.46, cy, surf_z + 0.11), (t, hw * 0.92 - t * 2, 0.04))
        for dx in (-1, 1):
            for dy in (-1, 1):
                add_cone_to_bmesh(bm_metal, (cx + dx * ww * 0.46, cy + dy * hw * 0.46, surf_z), 0.14, 0.11, 0.22, sides=10)

    # 7º Slot: Moldura da Estufa / Canteiro Agricola Central (-1.0, 0.0)
    f_cx, f_cy, f_ww, f_hw, f_sz = -1.0, 0.0, 4.6, 4.6, 0.54
    t = 0.12
    add_box_to_bmesh(bm_slot_border, (f_cx, f_cy - f_hw * 0.47, f_sz + 0.04), (f_ww * 0.94, t, 0.05))
    add_box_to_bmesh(bm_slot_border, (f_cx, f_cy + f_hw * 0.47, f_sz + 0.04), (f_ww * 0.94, t, 0.05))
    add_box_to_bmesh(bm_slot_border, (f_cx - f_ww * 0.47, f_cy, f_sz + 0.04), (t, f_hw * 0.94, 0.05))
    add_box_to_bmesh(bm_slot_border, (f_cx + f_ww * 0.47, f_cy, f_sz + 0.04), (t, f_hw * 0.94, 0.05))

    # Ponte sobre o Rio Sinuoso ligando o Centro ao Lado Oeste (em X=-4.5, Y=0.0)
    add_box_to_bmesh(bm_slot_pad, (-4.5, 0.0, 0.62), (3.4, 2.2, 0.12))
    add_box_to_bmesh(bm_metal, (-4.5, -1.05, 0.78), (3.4, 0.14, 0.24))
    add_box_to_bmesh(bm_metal, (-4.5,  1.05, 0.78), (3.4, 0.14, 0.24))

    layers = [
        ("Terrain_GrassCap", bm_dict["grass"], m_grass, True),
        ("Terrain_DirtSubsoil", bm_dict["dirt"], m_dirt, True),
        ("Terrain_TilledFurrows", bm_dict["tilled"], m_tilled, True),
        ("Terrain_StonePlatforms", bm_dict["stone"], m_stone, True),
        ("Terrain_MineSlateMountains", bm_dict["slate"], m_slate, True),
        ("Terrain_SouthGlacierIceWall", bm_dict["ice"], m_ice, False),
        ("Terrain_AlpineSnowCaps", bm_dict["snow"], m_snow, True),
        ("Terrain_EastGoldenSandDunes", bm_dict["sand_dunes"], m_dunes, True),
        ("Terrain_WaterCanal", bm_dict["water"], m_water, True),
        ("Border_WestGiantForestTrunks", bm_bark, m_bark, True),
        ("Border_WestGiantForestCanopy", bm_fol, m_fol, True),
        ("Slots_FoundationPads", bm_slot_pad, m_slot, False),
        ("Slots_RimBorders", bm_slot_border, m_border, False),
        ("Slots_CornerAnchors", bm_metal, m_metal, False),
        ("Diorama_IslandPedestal", bm_pedestal, m_ped, False),
    ]
    for name, bm, mat, sm in layers:
        obj, mesh = new_mesh_obj(name, mat, bevel_width=0.0, bevel_segments=1, subsurf_levels=0)
        finalize_bmesh(bm, mesh, smooth_faces=sm, auto_smooth_deg=55)

    save_export_and_render_survivor(
        "Env_01_InitialBaseMap_Terrain",
        "Environments",
        "textured_Env_01_InitialBaseMap_Terrain.png",
        cam_loc=(44.0, -46.0, 36.0),
        target_loc=(0.0, 1.5, 1.8),
        lens=32,
        add_stage=False
    )

if __name__ == "__main__":
    rebuild_and_render_individual_tree()
    rebuild_4x_world_base_map_with_natural_borders()
    print("[BLENDER AAA] Arvore individual e Mapa Mundo 4X cercado por Montanhas, Floresta, Dunas e Muralha de Gelo concluidos!")
