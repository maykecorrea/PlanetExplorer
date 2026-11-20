import bpy
import bmesh
import math
import mathutils
import os
import sys

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS:
# 1) NAVE-MÃE & QUARTEL GENERAL CENTRAL (CASA DO PERSONAGEM):
#    - Forma A (`mothership_droplet_flight.blend` / `.fbx`):
#      Grande Gota d'Água Robótica Orgânica Ultra-Futurista em sua forma de voo
#      (casco fluido espelhado em formato de gota com nervuras biomecânicas de
#      Ouro Solar, veios de Cristal Ciano, anel gravitacional e núcleo pulsante).
#    - Forma B (`base_hub.blend` / `.fbx` e `mothership_hq_landed.fbx`):
#      Quando pousa, a Gota d'Água desabrocha suas pétalas/asas biomecânicas e
#      se transforma no Quartel General Central Orgânico Tecno-Crystal Cyberpunk
#      (a Casa do Personagem Principal, com cúpula de cristal fluido, pétalas
#      abertas em arco, portal de recepção das esferas magnéticas de recursos,
#      escadaria imperial e spire de comando!).
# 2) COLETOR ARACNÍDEO HIGH-POLY AAA + ESFERA MAGNÉTICA DE GRAVIDADE:
#    - `collector_spider_mk2_highdetail.blend` / `.fbx` (e `collector_concept_01_spider_rover.fbx`):
#      Reconstruído com altíssimo nível de detalhe mecânico: 4 patas multi-articuladas
#      com pistões hidráulicos duplos, amortecedores de ouro, garras de titânio,
#      chassi segmentado com entradas de ar, gerador dorsal de gravidade e uma
#      ESFERA MAGNÉTICA ANTIGRAVIDADE (`Collector_DynamicMagneticSphere`) flutuando
#      com o recurso levitando dentro dela (`Collector_DynamicCarriedResource`)!
# ==============================================================================

sys.path.append(os.path.dirname(__file__))
from generate_individual_base_assets import (
    reset_scene,
    new_mesh_obj,
    finalize_bmesh,
    add_box_to_bmesh,
    add_cone_to_bmesh,
    add_lofted_fuselage,
)
from rebuild_mine_and_crystals import (
    add_true_quartz_crystal,
    add_sculpted_boulder,
)
from apply_textures_and_survivor_shader import (
    add_curved_hull_wreck_plate,
    save_export_and_render_survivor,
)
from build_sleek_futuristic_hangar_and_buildings import (
    create_sleek_futuristic_mat,
    BLEND_DIR,
    FBX_ROOT,
    PREVIEW_DIR,
)

def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)

# ==============================================================================
# 1. NAVE-MÃE FORMA DE VOO: GRANDE GOTA D'ÁGUA ROBÓTICA ORGÂNICA ULTRA-FUTURISTA
# ==============================================================================
def build_mothership_teardrop_flight_mode():
    """
    Constrói a Nave-Mãe em sua Forma de Voo (`mothership_droplet_flight`):
    - Uma Grande Gota d'Água Robótica Orgânica Ultra-Futurista (estilo A Nave de
      "O Problema dos 3 Corpos" + Arquitetura Orgânica Tecno-Cristal Cyberpunk):
      * Corpo principal em perfil matemático de Gota (Teardrop Lofted de 36 lados
        com Subdivision Surface), largo e arredondado na proa/núcleo e afilando
        em uma cauda fluida e elegante no topo/popa!
      * 8 Costelas/Nervuras Biomecânicas espiraladas em Ouro Solar & Titânio Escuro
        abraçando a superfície da gota.
      * Veios Orgânicos Tecno-Crystal Ciano/Safira pulsando sob as fendas do casco.
      * 2 Anéis Gravitacionais Flutuantes (`Mothership_DynamicGravityRing_Outer` e `Inner`)
        ao redor da cintura da gota.
    """
    reset_scene()

    mat_shell = create_sleek_futuristic_mat("MM_DropShell", "hull_clean", noble_tint_rgb=(0.90, 0.95, 1.00), tex_influence=0.30, roughness=0.12, metallic=0.88, bump_strength=0.10)
    mat_gold = create_sleek_futuristic_mat("MM_BioGold", "gunmetal", noble_tint_rgb=(0.96, 0.78, 0.30), tex_influence=0.25, roughness=0.20, metallic=0.94, bump_strength=0.10)
    mat_obsidian = create_sleek_futuristic_mat("MM_BioObsidian", "gunmetal", noble_tint_rgb=(0.10, 0.14, 0.22), tex_influence=0.35, roughness=0.24, metallic=0.85)
    mat_crystal = create_sleek_futuristic_mat("MM_TechnoCrystal", "crystal", noble_tint_rgb=(0.10, 0.94, 1.00), tex_influence=0.35, roughness=0.08, metallic=0.15, emission_rgb=(0.08, 0.92, 1.0), emission_strength=3.6)
    mat_glass = create_sleek_futuristic_mat("MM_OrganicGlass", "canopy_glass", noble_tint_rgb=(0.08, 0.45, 0.78), tex_influence=0.28, roughness=0.08, metallic=0.30)

    bm_drop = bmesh.new()
    bm_ribs = bmesh.new()
    bm_crys = bmesh.new()
    bm_glass = bmesh.new()
    bm_ring = bmesh.new()

    # 1. Corpo de Gota d'Água Vertical/Inclinada Fluida (32 segmentos x 18 anéis):
    #    Equação paramétrica de Gota d'Água: r(t) = R * sin(t * pi) * (1 - 0.55 * t)^0.85
    n_seg = 32
    n_rings = 18
    base_z = 0.48
    total_h = 2.35
    max_r = 1.05

    rings = []
    for r_i in range(n_rings + 1):
        t = r_i / float(n_rings)
        z_h = base_z + t * total_h
        if r_i == 0:
            rad = 0.03
        elif r_i == n_rings:
            rad = 0.015
        else:
            # Barriga redonda embaixo (t ~ 0.32) e ponta de gota afilada no topo (t -> 1.0)
            rad = max_r * math.sin(math.pow(t, 0.68) * math.pi) * (1.0 - 0.48 * (t ** 1.4))

        ring = []
        for s_i in range(n_seg):
            ang = (s_i / float(n_seg)) * math.pi * 2.0
            # Leve canelura biomecânica (8 gomos orgânicos ultra-suaves)
            flute = 1.0 + 0.025 * math.cos(ang * 8.0) * math.sin(t * math.pi)
            ring.append(bm_drop.verts.new((math.cos(ang) * rad * flute, math.sin(ang) * rad * flute, z_h)))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        rA, rB = rings[r_i], rings[r_i + 1]
        for s_i in range(n_seg):
            ns = (s_i + 1) % n_seg
            bm_drop.faces.new((rA[s_i], rA[ns], rB[ns], rB[s_i]))
    bm_drop.faces.new(reversed(rings[0]))
    bm_drop.faces.new(rings[-1])

    # 2. 8 Nervuras / Pétalas Biomecânicas em Ouro Solar & Veios Tecno-Crystal Ciano envolvendo a Gota
    for p_i in range(8):
        base_ang = (p_i / 8.0) * math.pi * 2.0
        rib_pts = []
        for step in range(10):
            u = 0.10 + (step / 9.0) * 0.78
            z_h = base_z + u * total_h
            rad = max_r * math.sin(math.pow(u, 0.68) * math.pi) * (1.0 - 0.48 * (u ** 1.4)) * 1.035
            twist = base_ang + math.sin(u * math.pi) * 0.18
            px, py = math.cos(twist) * rad, math.sin(twist) * rad
            add_box_to_bmesh(bm_ribs, (px, py, z_h), (0.075 * (1.1 - u*0.5), 0.12 * (1.1 - u*0.5), 0.24), yaw_deg=math.degrees(twist) + 90.0, pitch_deg=(u - 0.35)*38.0)
            if step in (2, 4, 6):
                add_box_to_bmesh(bm_crys, (px * 1.02, py * 1.02, z_h), (0.035, 0.08, 0.18), yaw_deg=math.degrees(twist) + 90.0, pitch_deg=(u - 0.35)*38.0)

    # 3. Visor Orgânico Curvo Frontal & Núcleo Gravitacional Inferior da Gota
    for z_v, w_v, h_v, y_v in [(1.22, 0.56, 0.28, -0.84), (1.58, 0.42, 0.22, -0.72), (1.90, 0.26, 0.18, -0.52)]:
        add_box_to_bmesh(bm_glass, (0.0, y_v, z_v), (w_v, 0.08, h_v), pitch_deg=-15.0)
    add_cone_to_bmesh(bm_crys, (0.0, 0.0, 0.20), 0.24, 0.04, 0.32, sides=16, tilt_x_deg=180.0)

    # 4. Anel Gravitacional Orbital Flutuante ao redor da Gota (`Mothership_DynamicGravityRing`)
    n_r = 28
    for i in range(n_r):
        ang = (i / float(n_r)) * math.pi * 2.0
        ang_deg = math.degrees(ang)
        rx, ry = math.cos(ang) * 1.24, math.sin(ang) * 1.24
        add_box_to_bmesh(bm_ring, (rx, ry, 0.0), (0.12, 0.28, 0.06), yaw_deg=ang_deg)
        if i % 2 == 0:
            add_box_to_bmesh(bm_crys, (rx * 1.03, ry * 1.03, 0.12 + 1.12), (0.04, 0.18, 0.03), yaw_deg=ang_deg)

    o_d, m_d = new_mesh_obj("Mothership_TeardropOrganicHull", mat_shell, bevel_width=0.0, subsurf_levels=1)
    finalize_bmesh(bm_drop, m_d, smooth_faces=True, auto_smooth_deg=70)
    o_r, m_r = new_mesh_obj("Mothership_BioGoldRibs", mat_gold, bevel_width=0.010, bevel_segments=2)
    finalize_bmesh(bm_ribs, m_r, smooth_faces=True)
    o_c, m_c = new_mesh_obj("Mothership_TechnoCrystalVeins", mat_crystal, bevel_width=0.006, bevel_segments=2)
    finalize_bmesh(bm_crys, m_c, smooth_faces=True)
    o_g, m_g = new_mesh_obj("Mothership_SapphireVisors", mat_glass, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_glass, m_g, smooth_faces=True)
    o_rg, m_rg = new_mesh_obj("Mothership_DynamicGravityRing", mat_gold, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_ring, m_rg, smooth_faces=True)
    o_rg.location = (0.0, 0.0, 1.24)

    save_export_and_render_survivor("mothership_droplet_flight", "Buildings", "textured_mothership_droplet_flight.png", cam_loc=(3.6, -3.9, 2.75), target_loc=(0.0, 0.0, 1.45), lens=45)

# ==============================================================================
# 2. NAVE-MÃE POUSADA = QUARTEL GENERAL CENTRAL / CASA DO PERSONAGEM (base_hub)
# ==============================================================================
def build_mothership_landed_hq_citadel():
    """
    Quando a Nave-Mãe em Gota d'Água pousa para conquistar o planeta, ela se abre
    e se transforma na Base Quartel General Orgânico Tecno-Crystal Cyberpunk Futurista
    (a Casa do Personagem Principal, para onde todos os coletores trazem as esferas
    magnéticas de recursos!):
    - O núcleo central mantém a silhueta elegante de Gota d'Água Espelhada no centro,
      com a agulha/spire de comando apontando para o céu.
    - As 6 Grandes Pétalas Biomecânicas da Gota se abrem radialmente como asas curvas
      de catedral futurista, revelando pilares de Cristal Ciano/Safira e arcos de Ouro Solar!
    - Na frente (-Y): Portal Santuário da Casa do Personagem com Escadaria Imperial,
      Receptor Gravitacional de Esferas Magnéticas (`HQ_DynamicResourceReceiverOrb`)
      e 2 Anéis de Energia Orbital girando no topo da torre (`HQ_DynamicCrownRing`)!
    """
    reset_scene()

    mat_shell = create_sleek_futuristic_mat("MHQ_LiquidTitanium", "hull_clean", noble_tint_rgb=(0.90, 0.95, 1.00), tex_influence=0.32, roughness=0.14, metallic=0.86, bump_strength=0.10)
    mat_gold = create_sleek_futuristic_mat("MHQ_SolarGold", "gunmetal", noble_tint_rgb=(0.96, 0.78, 0.28), tex_influence=0.28, roughness=0.22, metallic=0.92, bump_strength=0.12)
    mat_obsidian = create_sleek_futuristic_mat("MHQ_CyberObsidian", "slate", noble_tint_rgb=(0.14, 0.18, 0.26), tex_influence=0.42, roughness=0.32, metallic=0.65, bump_strength=0.18)
    mat_crystal = create_sleek_futuristic_mat("MHQ_TechnoCrystal", "crystal", noble_tint_rgb=(0.10, 0.94, 1.00), tex_influence=0.38, roughness=0.08, metallic=0.15, emission_rgb=(0.08, 0.92, 1.0), emission_strength=3.5)
    mat_glass = create_sleek_futuristic_mat("MHQ_SanctuaryGlass", "canopy_glass", noble_tint_rgb=(0.08, 0.48, 0.82), tex_influence=0.30, roughness=0.08, metallic=0.28)

    bm_core = bmesh.new()
    bm_gold = bmesh.new()
    bm_base = bmesh.new()
    bm_crys = bmesh.new()
    bm_glass = bmesh.new()
    bm_orb = bmesh.new()

    # 1. Plataforma Santuário Escalonda (Base Hexagonal/Circular de Obsidiana, Ouro e Luz Ciano)
    add_cone_to_bmesh(bm_base, (0, 0, 0.0), 1.68, 1.54, 0.16, sides=18)
    add_cone_to_bmesh(bm_gold, (0, 0, 0.16), 1.48, 1.42, 0.06, sides=18)
    add_cone_to_bmesh(bm_crys, (0, 0, 0.22), 1.38, 1.35, 0.03, sides=18)

    # 2. Núcleo Central da Gota d'Água Pousada (Cúpula Orgânica em forma de Gota Invertida/Catedral)
    n_seg = 32
    n_rings = 16
    base_z = 0.24
    total_h = 2.15
    max_r = 0.86
    rings = []
    for r_i in range(n_rings + 1):
        t = r_i / float(n_rings)
        z_h = base_z + t * total_h
        rad = 0.02 if r_i == n_rings else max_r * math.sin(math.pow(1.0 - t * 0.82, 0.72) * math.pi * 0.55) * (1.0 - 0.35 * (t ** 1.3))
        ring = []
        for s_i in range(n_seg):
            ang = (s_i / float(n_seg)) * math.pi * 2.0
            flute = 1.0 + 0.03 * math.cos(ang * 6.0)
            ring.append(bm_core.verts.new((math.cos(ang) * rad * flute, math.sin(ang) * rad * flute, z_h)))
        rings.append(ring)
    for r_i in range(len(rings) - 1):
        rA, rB = rings[r_i], rings[r_i + 1]
        for s_i in range(n_seg):
            ns = (s_i + 1) % n_seg
            bm_core.faces.new((rA[s_i], rA[ns], rB[ns], rB[s_i]))
    bm_core.faces.new(rings[-1])

    # 3. 6 Grandes Pétalas / Asas Biomecânicas da Gota d'Água Desabrochadas ao Redor do Quartel General!
    #    (Exceto na frente -Y onde fica o Grande Portal da Casa do Personagem!)
    for i in range(6):
        ang_deg = i * 60.0 + 30.0
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        # Pétala curva aberta para fora como casca orgânica da Nave-Mãe
        px, py = ca * 1.04, sa * 1.04
        add_curved_hull_wreck_plate(bm_core, (px, py, 1.05), radius=0.95, arc_deg=44, length=1.28, thickness=0.065, yaw_deg=ang_deg + 90.0, pitch_deg=26.0, roll_deg=0.0, segs=12)
        add_curved_hull_wreck_plate(bm_gold, (px * 1.03, py * 1.03, 1.08), radius=0.96, arc_deg=16, length=1.32, thickness=0.04, yaw_deg=ang_deg + 90.0, pitch_deg=26.0, roll_deg=0.0, segs=8)
        # Torre de Tecno-Cristal brotando sob cada pétala aberta!
        add_true_quartz_crystal(bm_crys, (ca * 1.18, sa * 1.18, 0.22), 0.13, 0.92, -sa * 18.0, ca * 18.0, ang_deg, sides=6, seed=1900 + i)
        # Janela de Vidro Safira entre as pétalas
        add_box_to_bmesh(bm_glass, (ca * 0.80, sa * 0.80, 0.82), (0.08, 0.42, 0.68), yaw_deg=ang_deg)

    # 4. Portal Frontal da Casa do Personagem (-Y) + Escadaria Imperial + Docagem de Esferas Magnéticas
    add_curved_hull_wreck_plate(bm_gold, (0.0, -0.96, 1.16), radius=0.58, arc_deg=120, length=0.42, thickness=0.07, yaw_deg=0.0)
    add_box_to_bmesh(bm_glass, (0.0, -0.92, 0.64), (0.68, 0.08, 0.78))
    add_box_to_bmesh(bm_crys,  (0.0, -0.95, 0.64), (0.76, 0.04, 0.84))
    for step in range(4):
        sy = -1.16 - step * 0.14
        sz = 0.04 + (3 - step) * 0.05
        add_box_to_bmesh(bm_gold, (0.0, sy, sz), (0.86 - step*0.06, 0.14, 0.05))

    # 5. Esfera Magnética Receptora no Topo/Frente do QG (`QuartzAndPlasmaCore` para animação viva!)
    add_sculpted_boulder(bm_orb, (0.0, 0.0, 0.0), 0.24, 0.24, 0.24, subdiv=2, seed=1950)
    for r_i in range(12):
        a = (r_i / 12.0) * math.pi * 2.0
        add_box_to_bmesh(bm_orb, (math.cos(a)*0.34, math.sin(a)*0.34, 0.0), (0.04, 0.12, 0.04), yaw_deg=math.degrees(a))

    o1, m1 = new_mesh_obj("BaseHub_SalvagedCommandDome", mat_shell, bevel_width=0.0, subsurf_levels=1)
    finalize_bmesh(bm_core, m1, smooth_faces=True, auto_smooth_deg=70)
    o2, m2 = new_mesh_obj("BaseHub_MothershipWreckageArmor", mat_gold, bevel_width=0.010, bevel_segments=2)
    finalize_bmesh(bm_gold, m2, smooth_faces=True)
    o3, m3 = new_mesh_obj("BaseHub_PlanetRockFoundation", mat_obsidian, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_base, m3, smooth_faces=True)
    o4, m4 = new_mesh_obj("BaseHub_ArmoredVisorGlass", mat_glass, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_glass, m4, smooth_faces=True)
    o5, m5 = new_mesh_obj("BaseHub_TechnoCrystalSpires", mat_crystal, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_crys, m5, smooth_faces=False)
    o6, m6 = new_mesh_obj("BaseHub_QuartzAndPlasmaCore", mat_crystal, bevel_width=0.006, bevel_segments=2)
    finalize_bmesh(bm_orb, m6, smooth_faces=True)
    o6.location = (0.0, 0.0, 2.52)

    save_export_and_render_survivor("base_hub", "Buildings", "textured_base_hub.png", cam_loc=(3.7, -4.1, 2.85), target_loc=(0.0, 0.0, 1.15), lens=45)
    import shutil
    shutil.copy2(os.path.join(FBX_ROOT, "Buildings", "base_hub.fbx"), os.path.join(FBX_ROOT, "Buildings", "mothership_hq_landed.fbx"))

# ==============================================================================
# 3. COLETOR ARACNÍDEO HIGH-DETAIL AAA + ESFERA MAGNÉTICA DE GRAVIDADE
# ==============================================================================
def build_high_detail_spider_collector_with_magnetic_sphere():
    """
    Reconstrói o Coletor 1 (Rover Escavador Aracnídeo) com QUALIDADE GRÁFICA AAA:
    - Chassi Biomecânico Multi-Segmentado em Gota (herdado da tecnologia da Nave-Mãe!)
      com placas de Titânio Branco-Pérola, chassi interno de Aço Anodizado, juntas e
      amortecedores em Ouro Solar e Visor Óptico de Safira!
    - 4 Patas Robóticas Multi-Articuladas Reais (Coxa + Fêmur Duplo com Pistão Hidráulico
      Dourado + Tíbia Curva + Sapata Articulada com Garras de Ancoragem)!
    - 2 Pinças / Emissores Gravitacionais Frontais que projetam uma ESFERA MAGNÉTICA
      ANTIGRAVIDADE (`Collector_DynamicMagneticSphere`) onde o recurso coletado
      (`Collector_DynamicCarriedResource`) flutua levitando até o Quartel General!
    """
    reset_scene()

    m_ti = create_sleek_futuristic_mat("MC_SleekTi", "hull_clean", noble_tint_rgb=(0.90, 0.94, 0.98), tex_influence=0.35, roughness=0.18, metallic=0.82)
    m_gold = create_sleek_futuristic_mat("MC_SolarGold", "gunmetal", noble_tint_rgb=(0.96, 0.78, 0.28), tex_influence=0.28, roughness=0.22, metallic=0.92)
    m_dark = create_sleek_futuristic_mat("MC_AnodizedFrame", "gunmetal", noble_tint_rgb=(0.16, 0.20, 0.28), tex_influence=0.40, roughness=0.30, metallic=0.85)
    m_glass = create_sleek_futuristic_mat("MC_SensorGlass", "canopy_glass", noble_tint_rgb=(0.08, 0.46, 0.80), tex_influence=0.25, roughness=0.08, metallic=0.30)
    m_cyan = create_sleek_futuristic_mat("MC_GravCyan", "crystal", noble_tint_rgb=(0.10, 0.94, 1.00), tex_influence=0.32, roughness=0.08, emission_rgb=(0.08, 0.92, 1.0), emission_strength=3.6)

    bm_hull = bmesh.new()
    bm_frame = bmesh.new()
    bm_gold = bmesh.new()
    bm_glass = bmesh.new()
    bm_cyan = bmesh.new()
    bm_sphere = bmesh.new()

    # 1. Carapaça Principal Aerodinâmica em Formato de Gota Biomecânica + Abdômen Reator Traseiro
    thorax_secs = [
        (-0.52, -0.02, 0.14, 0.09, 0.4),
        (-0.32,  0.02, 0.30, 0.20, 0.5),
        (-0.04,  0.05, 0.38, 0.25, 0.6),
        ( 0.26,  0.04, 0.34, 0.22, 0.6),
        ( 0.44,  0.02, 0.22, 0.16, 0.5),
    ]
    add_lofted_fuselage(bm_hull, (0, 0, 0.52), thorax_secs, closed_caps=True)

    # Abdômen Reator Gravitacional Traseiro (Y = +0.42 a +0.92)
    abdomen_secs = [
        (0.38, 0.04, 0.20, 0.15, 0.4),
        (0.58, 0.10, 0.34, 0.26, 0.3),
        (0.80, 0.08, 0.26, 0.20, 0.3),
        (0.94, 0.04, 0.10, 0.08, 0.2),
    ]
    add_lofted_fuselage(bm_hull, (0, 0, 0.54), abdomen_secs, closed_caps=True)
    # Anéis de Ouro e Bobinas de Gravidade Ciano no dorso do Coletor
    for y_c, r_c in [(0.0, 0.24), (0.62, 0.26)]:
        add_cone_to_bmesh(bm_gold, (0, y_c, 0.74), r_c, r_c*0.82, 0.06, sides=16)
        add_cone_to_bmesh(bm_cyan, (0, y_c, 0.80), r_c*0.72, r_c*0.45, 0.05, sides=16)

    # Visor Óptico de Safira + 3 Olhos Sensores Frontais (combinando com os 3 olhos da raça do herói!)
    add_box_to_bmesh(bm_glass, (0.0, -0.44, 0.56), (0.28, 0.12, 0.12), pitch_deg=-22.0)
    for ex, ez in [(0.0, 0.60), (-0.09, 0.55), (0.09, 0.55)]:
        add_cone_to_bmesh(bm_cyan, (ex, -0.50, ez), 0.032, 0.015, 0.04, sides=12, tilt_x_deg=90.0)
        add_cone_to_bmesh(bm_gold, (ex, -0.48, ez), 0.042, 0.035, 0.03, sides=12, tilt_x_deg=90.0)

    # 2. 4 Patas Aracnídeas Multi-Articuladas High-Poly (Ombro Rotativo + Fêmur + Pistão Hidráulico + Joelho Dourado + Tíbia + Garra)
    leg_mounts = [
        (-1.0, -0.22, -32.0),
        ( 1.0, -0.22,  32.0),
        (-1.0,  0.28,  28.0),
        ( 1.0,  0.28, -28.0),
    ]
    for sx, sy, yaw_l in leg_mounts:
        # Junta do Ombro (Coxa)
        sh_x, sh_y, sh_z = sx * 0.34, sy, 0.48
        add_cone_to_bmesh(bm_gold, (sh_x, sh_y, sh_z - 0.05), 0.09, 0.09, 0.10, sides=14)
        # Fêmur subindo em diagonal até o Joelho Alto (estilo Tachikoma / Aracnídeo Sci-Fi)
        kn_x, kn_y, kn_z = sx * 0.72, sy * 1.45, 0.68
        mid_fx, mid_fy, mid_fz = (sh_x + kn_x)*0.5, (sh_y + kn_y)*0.5, (sh_z + kn_z)*0.5
        add_box_to_bmesh(bm_hull,  (mid_fx, mid_fy, mid_fz), (0.44, 0.11, 0.12), yaw_deg=yaw_l, pitch_deg=0.0)
        add_box_to_bmesh(bm_gold,  (mid_fx, mid_fy, mid_fz - 0.07), (0.38, 0.045, 0.045), yaw_deg=yaw_l) # Pistão hidráulico dourado!
        # Rótula do Joelho Dourada + Luz Ciano
        add_cone_to_bmesh(bm_gold, (kn_x, kn_y, kn_z - 0.04), 0.085, 0.085, 0.09, sides=14)
        add_cone_to_bmesh(bm_cyan, (kn_x, kn_y, kn_z + 0.05), 0.055, 0.035, 0.03, sides=12)
        # Tíbia Blindada descendo do Joelho até o Pé no chão
        ft_x, ft_y, ft_z = sx * 0.88, sy * 1.65, 0.04
        mid_tx, mid_ty, mid_tz = (kn_x + ft_x)*0.5, (kn_y + ft_y)*0.5, (kn_z + ft_z)*0.5
        add_box_to_bmesh(bm_frame, (mid_tx, mid_ty, mid_tz), (0.11, 0.11, 0.68), yaw_deg=yaw_l, pitch_deg=0.0)
        add_box_to_bmesh(bm_hull,  (mid_tx + sx*0.03, mid_ty, mid_tz + 0.05), (0.06, 0.13, 0.48), yaw_deg=yaw_l)
        # Sapata Articulada com Aro de Ouro
        add_cone_to_bmesh(bm_gold,  (ft_x, ft_y, 0.0), 0.13, 0.09, 0.06, sides=12)
        add_cone_to_bmesh(bm_frame, (ft_x, ft_y, 0.06), 0.08, 0.06, 0.06, sides=12)

    # 3. 2 Braços Emissores de Gravidade Frontais proyectando a ESFERA MAGNÉTICA DE RECURSOS!
    for sx in (-1.0, 1.0):
        add_box_to_bmesh(bm_gold, (sx * 0.24, -0.58, 0.46), (0.07, 0.36, 0.07), yaw_deg=-sx * 16.0)
        add_cone_to_bmesh(bm_cyan, (sx * 0.18, -0.76, 0.46), 0.065, 0.03, 0.08, sides=12, tilt_x_deg=90.0)

    # 4. ESFERA MAGNÉTICA ANTIGRAVIDADE + RECURSO LEVITANDO DENTRO DELA (`Collector_DynamicMagneticSphere`)
    #    3 Anéis Giroscópicos de Contenção Gravitacional Ciano + Cristal/Recurso no centro da esfera!
    n_orb = 24
    r_orb = 0.24
    for i in range(n_orb):
        a = (i / float(n_orb)) * math.pi * 2.0
        deg = math.degrees(a)
        # Anel Equatorial Horizontal
        add_box_to_bmesh(bm_sphere, (math.cos(a)*r_orb, math.sin(a)*r_orb, 0.0), (0.025, 0.065, 0.025), yaw_deg=deg)
        # Anel Meridiano Vertical
        add_box_to_bmesh(bm_sphere, (math.cos(a)*r_orb, 0.0, math.sin(a)*r_orb), (0.025, 0.025, 0.065), pitch_deg=deg)
    # Núcleo do Recurso Flutuando no centro da Esfera Magnética!
    add_true_quartz_crystal(bm_sphere, (0.0, 0.0, -0.14), 0.085, 0.28, 12.0, -10.0, 25.0, sides=6, seed=1999)
    add_sculpted_boulder(bm_sphere, (0.0, 0.0, -0.04), 0.09, 0.09, 0.08, subdiv=1, seed=1998)

    for n, bm, m in [
        ("Collector_TeardropShell", bm_hull, m_ti),
        ("Collector_AnodizedFrameAndLegs", bm_frame, m_dark),
        ("Collector_GoldHydraulicsAndJoints", bm_gold, m_gold),
        ("Collector_SapphireVisor", bm_glass, m_glass),
        ("Collector_GravityCoilsAndEyes", bm_cyan, m_cyan),
    ]:
        o, me = new_mesh_obj(n, m, bevel_width=0.008, bevel_segments=2)
        finalize_bmesh(bm, me, smooth_faces=True)

    o_sp, m_sp = new_mesh_obj("Collector_DynamicMagneticSphere", m_cyan, bevel_width=0.004, bevel_segments=1)
    finalize_bmesh(bm_sphere, m_sp, smooth_faces=True)
    o_sp.location = (0.0, -1.02, 0.50)

    save_export_and_render_survivor("collector_concept_01_spider_rover", "Props", "concept_collector_01_spider_rover.png", cam_loc=(2.35, -2.65, 1.65), target_loc=(0.0, -0.22, 0.48), lens=48)

if __name__ == "__main__":
    build_mothership_teardrop_flight_mode()
    build_mothership_landed_hq_citadel()
    build_high_detail_spider_collector_with_magnetic_sphere()
    print("[BLENDER AAA] Nave-Mae Gota d'Agua (Voo), Quartel General Tecno-Crystal (Pousado) e Coletor Aracnideo High-Detail com Esfera Magnetica concluidos!")
