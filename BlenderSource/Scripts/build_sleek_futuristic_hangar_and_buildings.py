import bpy
import bmesh
import math
import mathutils
import os
import glob
import sys

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS:
# REFINAMENTO ELEGANTE DAS CONSTRUÇÕES ("RECICLAGEM FUTURISTA COM ELEGÂNCIA")
# + NOVO PRÉDIO 3D DO HANGAR DAS NAVES:
# - Remove o aspecto poluído/carregado/"favela" das texturas brutas:
#   * Combina as texturas reais com shaders arquitetônicos limpos de Titânio
#     Branco/Pérola Acetinado, Aço Gunmetal Anodizado, Detalhes em Ouro Solar,
#     Madeira Nobre Aplainada e Energia Ciano/Safira Cristalina!
# - Constrói o PRÉDIO DO HANGAR DAS NAVES (starship_hangar_building / starship_pad):
#   * Grande Hangar Aeroespacial em Arco Curvo (arcos estruturais da Nave-Mãe
#     recondicionados com elegância), Claraboia de Vidro Blindado Fumê no teto,
#     Pórtico de Hangar com Luzes Guia, Ponte Rolante/Guindaste Superior de
#     Manutenção, Passarela Técnica Lateral, Torres de Comunicação/Combustível
#     e a Nave dos Exilados estacionada na baia frontal!
# ==============================================================================

sys.path.append(os.path.dirname(__file__))
from generate_individual_base_assets import (
    reset_scene,
    new_mesh_obj,
    finalize_bmesh,
    add_box_to_bmesh,
    add_cone_to_bmesh,
    add_lofted_fuselage,
    add_swept_aerofoil_wing,
    add_cylindrical_nacelle,
)
from rebuild_mine_and_crystals import (
    add_true_quartz_crystal,
    add_sculpted_boulder,
    add_organic_rounded_mine_mountain,
    build_hollow_detailed_minecart,
)
from apply_textures_and_survivor_shader import (
    add_curved_hull_wreck_plate,
    save_export_and_render_survivor,
    TEX_MAP,
)

TEX_DIR = r"z:\Planet Discover\BlenderSource\Textures"
NEWS_TEX_DIR = r"z:\Planet Discover\BlenderSource\Textures\news"
BLEND_DIR = r"z:\Planet Discover\BlenderSource\Assets"
FBX_ROOT = r"z:\Planet Discover\Game\Assets\Resources\Models"
PREVIEW_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f"

def find_orig_or_news(pattern_orig, pattern_news=""):
    matches = glob.glob(os.path.join(TEX_DIR, pattern_orig))
    if matches:
        return matches[0]
    if pattern_news:
        nm = glob.glob(os.path.join(NEWS_TEX_DIR, pattern_news))
        if nm:
            return nm[0]
    return ""

# Usamos as texturas mais limpas e elegantes, misturadas com tintura arquitetônica nobre!
SLEEK_TEX_MAP = {
    "hull_clean":   find_orig_or_news("*Spacecraft_hull*", "*Aerospace_titanium*"),
    "gunmetal":     find_orig_or_news("*Gunmetal_steel*", "*Military_dropship*"),
    "slate":        find_orig_or_news("*quarry_slate*", "*Natural_layered_dark_blue-gray*"),
    "ore_rock":     find_orig_or_news("*Volcanic_rock*", "*Basalt_rock*"),
    "wood_clean":   find_orig_or_news("*Cedar_wood_planks*", "*Cedar_timber*"),
    "roof_clean":   find_orig_or_news("*Chestnut_and_copper*", "*Copper_and_iron*"),
    "canopy_glass": find_orig_or_news("*Armored_spacecraft_canopy*", "*glacier_ice*"),
    "crystal":      find_orig_or_news("*Quartz_and_amethyst*", "*Glowing_magic_crystal*"),
    "grass":        find_orig_or_news("*green_grass*", "*Moss_and_grass*"),
    "dirt":         find_orig_or_news("*Wet_dirt_road*", "*Plowed_farmland*"),
    "tilled":       find_orig_or_news("*Freshly_tilled*", "*Plowed_farmland*"),
    "ice":          find_orig_or_news("*Compressed_deep_glacier*", "*glacier_ice*"),
    "snow":         find_orig_or_news("*Alpine_mountain_snow*", "*Alpine_snow*"),
    "sand_dunes":   find_orig_or_news("*Golden_desert_sand*", "*Sand_dunes*"),
    "water":        find_orig_or_news("*River_water*", "*Cosmic_ocean_water*"),
    "bark":         find_orig_or_news("*Pine_tree_bark_texture*", "*Pine_tree_bark_macro*"),
    "foliage":      find_orig_or_news("*Seamless_pine_needles*", "*Pine_tree_needles*"),
}

def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)

def create_sleek_futuristic_mat(
    name,
    tex_key,
    noble_tint_rgb=(0.88, 0.92, 0.96),
    tex_influence=0.42,
    tex_scale=1.0,
    roughness=0.28,
    metallic=0.65,
    bump_strength=0.16,
    emission_rgb=None,
    emission_strength=0.0
):
    """
    Cria um material PBR de "Reciclagem Futurista Elegante":
    - NUNCA fica visualmente carregado, sujo demais ou com aspecto de "favela"!
    - Combina o micro-detalhe da textura real (42% de influencia) com uma cor
      arquitetônica nobre e limpa (Titânio Pérola, Azul-Safira, Ouro Solar, Madeira Nobre),
      com reflexos acetinados e relevo suave.
    """
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (650, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (320, 0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    coord = nodes.new(type="ShaderNodeTexCoord")
    coord.location = (-850, 100)

    mapping = nodes.new(type="ShaderNodeMapping")
    mapping.location = (-650, 100)
    mapping.inputs["Scale"].default_value = (tex_scale, tex_scale, tex_scale)
    links.new(coord.outputs["Object"], mapping.inputs["Vector"])

    tex_path = SLEEK_TEX_MAP.get(tex_key, "") or TEX_MAP.get(tex_key, "")
    if tex_path and os.path.exists(tex_path):
        img_node = nodes.new(type="ShaderNodeTexImage")
        img_node.location = (-380, 200)
        img_node.image = bpy.data.images.load(tex_path)
        img_node.projection = "BOX"
        img_node.projection_blend = 0.25
        links.new(mapping.outputs["Vector"], img_node.inputs["Vector"])

        mix_noble = nodes.new(type="ShaderNodeMixRGB")
        mix_noble.location = (40, 160)
        mix_noble.blend_type = "MIX"
        mix_noble.inputs["Fac"].default_value = 1.0 - tex_influence
        links.new(img_node.outputs["Color"], mix_noble.inputs["Color1"])
        mix_noble.inputs["Color2"].default_value = (*srgb_to_linear(noble_tint_rgb), 1.0)
        links.new(mix_noble.outputs["Color"], bsdf.inputs["Base Color"])

        if bump_strength > 0:
            bump = nodes.new(type="ShaderNodeBump")
            bump.location = (40, -180)
            bump.inputs["Strength"].default_value = bump_strength
            bump.inputs["Distance"].default_value = 0.02
            links.new(img_node.outputs["Color"], bump.inputs["Height"])
            links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    else:
        bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(noble_tint_rgb), 1.0)

    if emission_strength > 0.0:
        em_c = emission_rgb if emission_rgb else noble_tint_rgb
        bsdf.inputs["Emission"].default_value = (*srgb_to_linear(em_c), 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength

    return mat

# ==============================================================================
# 1. PRÉDIO DO HANGAR DAS NAVES + NAVE DOS EXILADOS (starship_pad)
# ==============================================================================
def build_sleek_starship_hangar_and_ship():
    """
    Constrói o PRÉDIO DO HANGAR DAS NAVES + NAVE ESPACIAL com estética de
    Reciclagem Futurista Elegante:
    - Plataforma de Hangar Octogonal chanfrada em Ardósia Escura, Titânio e Frisos de Luz Ciano
    - Grande Prédio do Hangar cobrindo a Baia Traseira/Superior (Y = -0.35 a +1.45):
      * 3 Arcos Monumentais Curvos recuperados do anel estrutural da Nave-Mãe (Titânio Branco-Pérola & Ouro)
      * Cobertura Abobadada do Hangar com Claraboia Central de Vidro Blindado Azul-Safira
      * Ponte Rolante / Guindaste Técnico Superior com Braços Robóticos de Manutenção sob o teto
      * Paredes Laterais de Hangar com Painéis Modulares, Venezianas de Ventilação, Tanques de
        Combustível de Dobra (Warp Fuel) e Torre de Controle/Radar no topo do Hangar!
    - Nave Espacial estacionada na baia do Hangar com pintura limpa e elegante (Titânio Pérola,
      Bico Carbono-Dourado, Cockpit Safira, Asas Gunmetal/Ouro e Propulsores de Plasma Ciano)!
    """
    reset_scene()

    mat_titanium = create_sleek_futuristic_mat("Mat_Hangar_TitaniumWhite", "hull_clean", noble_tint_rgb=(0.88, 0.91, 0.95), tex_influence=0.45, tex_scale=0.75, roughness=0.26, metallic=0.72, bump_strength=0.15)
    mat_nose_dark = create_sleek_futuristic_mat("Mat_Hangar_CarbonGold", "gunmetal", noble_tint_rgb=(0.16, 0.19, 0.25), tex_influence=0.45, tex_scale=0.90, roughness=0.30, metallic=0.80, bump_strength=0.16)
    mat_glass = create_sleek_futuristic_mat("Mat_Hangar_SapphireGlass", "canopy_glass", noble_tint_rgb=(0.10, 0.42, 0.68), tex_influence=0.35, tex_scale=0.90, roughness=0.10, metallic=0.25, bump_strength=0.08)
    mat_gold_trim = create_sleek_futuristic_mat("Mat_Hangar_CosmicGold", "gunmetal", noble_tint_rgb=(0.94, 0.74, 0.28), tex_influence=0.30, tex_scale=0.80, roughness=0.24, metallic=0.90, bump_strength=0.12)
    mat_gunmetal = create_sleek_futuristic_mat("Mat_Hangar_AnodizedSteel", "gunmetal", noble_tint_rgb=(0.22, 0.27, 0.34), tex_influence=0.42, tex_scale=0.80, roughness=0.34, metallic=0.82, bump_strength=0.18)
    mat_plasma = create_sleek_futuristic_mat("Mat_Hangar_CyanPlasma", "crystal", noble_tint_rgb=(0.10, 0.92, 1.0), tex_influence=0.30, roughness=0.12, metallic=0.10, bump_strength=0.05, emission_rgb=(0.08, 0.90, 1.0), emission_strength=3.2)
    mat_deck = create_sleek_futuristic_mat("Mat_Hangar_DeckSlate", "slate", noble_tint_rgb=(0.24, 0.28, 0.34), tex_influence=0.50, tex_scale=0.65, roughness=0.42, metallic=0.40, bump_strength=0.22)

    bm_fuselage = bmesh.new() # Casco da nave + Cobertura de Titânio Branco do Prédio do Hangar
    bm_nose = bmesh.new()     # Bico da nave + Vigas Carbono do Hangar
    bm_canopy = bmesh.new()   # Cockpit da nave + Claraboia e Janelas da Torre de Controle do Hangar
    bm_wings = bmesh.new()    # Asas da nave + Detalhes em Ouro Cósmico do Hangar
    bm_nacelles = bmesh.new() # Turbinas da nave + Colunas, Ponte Rolante e Silos do Hangar
    bm_plasma = bmesh.new()   # Propulsores + Luzes Guia da Pista e Emissores do Hangar
    bm_dock = bmesh.new()     # Piso da Doca/Hangar + Fundações de Pedra Polida

    # ==========================================================================
    # A) PISO E FUNDAÇÃO DO COMPLEXO DO HANGAR (Plataforma Ampla com Rampa Frontal)
    # ==========================================================================
    add_cone_to_bmesh(bm_dock, (0, 0.05, 0.0), 1.92, 1.78, 0.14, sides=8, yaw_deg=22.5)
    add_cone_to_bmesh(bm_nacelles, (0, 0.05, 0.14), 1.68, 1.62, 0.04, sides=8, yaw_deg=22.5)
    # Rampa Frontal de Desembarque (-Y) com Frisos Luminosos Guia de Pouso
    add_box_to_bmesh(bm_dock, (0.0, -1.52, 0.08), (1.15, 0.46, 0.12), pitch_deg=14.0)
    for side in (-1.0, 1.0):
        add_box_to_bmesh(bm_plasma, (side * 0.52, -0.75, 0.185), (0.045, 1.65, 0.02))
        add_box_to_bmesh(bm_wings,  (side * 0.58, -0.75, 0.180), (0.05,  1.65, 0.025))

    # Rochas Planetárias Esculpidas integradas harmoniosamente nos cantos traseiros da fundação
    for bx, by, rx, ry, rz, seed in [
        (-1.58,  0.95, 0.36, 0.34, 0.28, 701),
        ( 1.58,  0.95, 0.36, 0.34, 0.28, 702),
        (-1.62, -0.55, 0.30, 0.28, 0.22, 703),
        ( 1.62, -0.55, 0.30, 0.28, 0.22, 704),
    ]:
        add_sculpted_boulder(bm_dock, (bx, by, 0.10), rx, ry, rz, subdiv=1, seed=seed)

    # ==========================================================================
    # B) O PRÉDIO DO HANGAR DAS NAVES (Cobertura em Arco Aeroespacial sobre a Nave!)
    # ==========================================================================
    # 1. 3 Grandes Arcos Estruturais Curvos do Hangar (Y = -0.35, Y = +0.42, Y = +1.18)
    #    Cada arco sobe das colunas laterais (X = +-1.48) até o ápice (Z = 1.98m), cobrindo a nave com folga!
    hangar_arch_ys = (-0.32, 0.44, 1.18)
    for ay in hangar_arch_ys:
        # Pilares base de cada arco
        for side in (-1.0, 1.0):
            add_box_to_bmesh(bm_nacelles, (side * 1.44, ay, 0.62), (0.16, 0.22, 0.96), roll_deg if False else 0.0)
            add_box_to_bmesh(bm_wings,    (side * 1.45, ay, 0.62), (0.18, 0.06, 0.90)) # Friso de Ouro Solar no pilar
        # Arco superior curvo de Titânio da Nave-Mãe (110 graus)
        add_curved_hull_wreck_plate(bm_fuselage, (0.0, ay, 1.98), radius=1.54, arc_deg=116, length=0.24, thickness=0.09, yaw_deg=0.0, pitch_deg=0.0, roll_deg=0.0, segs=16)
        add_curved_hull_wreck_plate(bm_wings,    (0.0, ay, 2.02), radius=1.55, arc_deg=90,  length=0.08, thickness=0.04, yaw_deg=0.0, pitch_deg=0.0, roll_deg=0.0, segs=14)

    # 2. Teto Abobadado do Prédio do Hangar (Painéis de Titânio Branco + Claraboia Central de Vidro Safira)
    #    Painéis laterais esquerdo e direito do teto do hangar (de Y = -0.42 a Y = +1.28)
    for side in (-1.0, 1.0):
        add_curved_hull_wreck_plate(bm_fuselage, (side * 0.72, 0.43, 1.78), radius=1.50, arc_deg=44, length=1.68, thickness=0.055, yaw_deg=0.0, pitch_deg=0.0, roll_deg=side * 28.0, segs=10)
    # Claraboia Central Curva de Vidro Blindado Azul-Safira no topo do Hangar
    add_curved_hull_wreck_plate(bm_canopy, (0.0, 0.43, 1.96), radius=1.51, arc_deg=38, length=1.64, thickness=0.04, yaw_deg=0.0, pitch_deg=0.0, roll_deg=0.0, segs=10)

    # 3. Paredes Laterais Técnicas do Hangar + Passarela Interna + Silos de Combustível de Dobra
    for side in (-1.0, 1.0):
        # Parede lateral fechando a baia entre os 3 arcos
        add_box_to_bmesh(bm_fuselage, (side * 1.42, 0.43, 0.62), (0.08, 1.54, 0.88))
        # Janela panorâmica lateral do hangar
        add_box_to_bmesh(bm_canopy,   (side * 1.43, 0.43, 0.72), (0.10, 1.18, 0.28))
        # Viga horizontal longitudinal ligando o topo dos pilares
        add_box_to_bmesh(bm_nacelles, (side * 1.38, 0.43, 1.12), (0.16, 1.72, 0.12))
        add_box_to_bmesh(bm_plasma,   (side * 1.30, 0.43, 1.12), (0.03, 1.56, 0.04))

    # 4. Parede de Fundo Traseira do Hangar (Y = +1.26) com Portal de Oficina & Silos Duplos de Warp Fuel
    add_box_to_bmesh(bm_nacelles, (0.0, 1.26, 0.78), (2.45, 0.12, 1.28))
    add_box_to_bmesh(bm_fuselage, (0.0, 1.22, 0.68), (1.35, 0.14, 1.02))
    add_box_to_bmesh(bm_plasma,   (0.0, 1.14, 1.15), (1.10, 0.04, 0.05))
    for side in (-1.0, 1.0):
        # 2 Cilindros de Combustível Quântico / Reatores nas laterais traseiras do Hangar
        add_cone_to_bmesh(bm_fuselage, (side * 1.62, 0.42, 0.16), 0.22, 0.22, 0.92, sides=16)
        add_cone_to_bmesh(bm_wings,    (side * 1.62, 0.42, 1.08), 0.23, 0.12, 0.16, sides=16)
        add_cone_to_bmesh(bm_plasma,   (side * 1.62, 0.42, 0.60), 0.23, 0.23, 0.12, sides=16)

    # 5. Ponte Rolante / Guindaste Superior de Manutenção suspenso sob o teto do Hangar + Pórtico Frontal
    add_box_to_bmesh(bm_wings,    (0.0, -0.45, 1.96), (0.86, 0.10, 0.16)) # Placa de Comando no topo do Arco Frontal
    add_box_to_bmesh(bm_plasma,   (0.0, -0.51, 1.96), (0.68, 0.03, 0.06)) # Letreiro holográfico ciano do Hangar
    # Trilho da ponte rolante no teto
    add_box_to_bmesh(bm_nacelles, (0.0,  0.43, 1.80), (0.14, 1.56, 0.08))

    # 6. Torre de Controle de Voo & Radar Aeroespacial na lateral superior esquerda do Hangar (-X)
    add_cone_to_bmesh(bm_nacelles, (-1.18, -0.32, 1.52), 0.22, 0.16, 0.56, sides=12)
    add_cone_to_bmesh(bm_canopy,   (-1.18, -0.32, 2.08), 0.24, 0.28, 0.22, sides=12)
    add_cone_to_bmesh(bm_fuselage, (-1.18, -0.32, 2.30), 0.30, 0.08, 0.12, sides=12)
    add_cone_to_bmesh(bm_wings,    (-1.18, -0.32, 2.42), 0.03, 0.22, 0.12, sides=14, tilt_x_deg=32.0)
    add_cone_to_bmesh(bm_plasma,   (-1.18, -0.32, 2.54), 0.06, 0.01, 0.18, sides=10)

    # ==========================================================================
    # C) NAVE ESPACIAL DOS EXILADOS ESTACIONADA NO HANGAR (Elegante e Alinhada!)
    # ==========================================================================
    for lx, ly in ((0.0, -0.78), (-0.42, 0.26), (0.42, 0.26)):
        add_cone_to_bmesh(bm_nacelles, (lx, ly, 0.18), 0.05, 0.035, 0.28, sides=12, tilt_x_deg=8.0)
        add_box_to_bmesh(bm_dock, (lx, ly, 0.20), (0.18, 0.24, 0.045))

    ship_z = 0.58
    ship_y_off = -0.18 # Levemente avançada na boca do Hangar para ficar 100% visível e imponente!
    full_hull_sections = [
        (-1.28 + ship_y_off, -0.05, 0.025, 0.020, 0.2),
        (-1.08 + ship_y_off, -0.03, 0.165, 0.110, 0.4),
        (-0.82 + ship_y_off, -0.01, 0.315, 0.205, 0.5),
        (-0.62 + ship_y_off,  0.01, 0.385, 0.250, 0.6),
        (-0.24 + ship_y_off,  0.04, 0.480, 0.310, 0.7),
        ( 0.28 + ship_y_off,  0.05, 0.500, 0.330, 0.7),
        ( 0.74 + ship_y_off,  0.03, 0.420, 0.260, 0.6),
        ( 0.98 + ship_y_off,  0.02, 0.300, 0.190, 0.5),
    ]
    add_lofted_fuselage(bm_fuselage, (0, 0, ship_z), full_hull_sections, closed_caps=True)

    canopy_sections = [
        (-0.84 + ship_y_off, 0.10, 0.08, 0.04, 0.8),
        (-0.62 + ship_y_off, 0.20, 0.22, 0.16, 0.9),
        (-0.22 + ship_y_off, 0.25, 0.25, 0.20, 0.9),
        ( 0.10 + ship_y_off, 0.21, 0.16, 0.12, 0.9),
        ( 0.24 + ship_y_off, 0.15, 0.05, 0.03, 0.9),
    ]
    add_lofted_fuselage(bm_canopy, (0, 0, ship_z), canopy_sections, closed_caps=True)

    spine_sections = [
        (0.08 + ship_y_off, 0.28, 0.15, 0.12, 0.8),
        (0.48 + ship_y_off, 0.30, 0.20, 0.15, 0.8),
        (0.88 + ship_y_off, 0.23, 0.13, 0.09, 0.8),
    ]
    add_lofted_fuselage(bm_nacelles, (0, 0, ship_z), spine_sections, closed_caps=True)

    for side in (-1.0, 1.0):
        add_swept_aerofoil_wing(
            bm_wings,
            root_pos=(side * 0.38, 0.02 + ship_y_off, ship_z - 0.02),
            tip_pos=(side * 1.18, 0.36 + ship_y_off, ship_z + 0.06),
            root_chord=0.82, tip_chord=0.38,
            root_thick=0.12, tip_thick=0.05,
            winglet_h=0.26
        )
        add_swept_aerofoil_wing(
            bm_nose,
            root_pos=(side * 0.20, 0.68 + ship_y_off, ship_z + 0.12),
            tip_pos=(side * 0.52, 0.92 + ship_y_off, ship_z + 0.44),
            root_chord=0.38, tip_chord=0.18,
            root_thick=0.06, tip_thick=0.03,
            winglet_h=0.02
        )
        nx, ny, nz = side * 0.58, 0.22 + ship_y_off, ship_z - 0.04
        add_cylindrical_nacelle(bm_nacelles, (nx, ny, nz), length=1.18, r_front=0.16, r_mid=0.20, r_back=0.18, nozzle_inset=0.15)
        add_cone_to_bmesh(bm_plasma, (nx, ny + 0.48, nz), 0.12, 0.04, 0.22, sides=16, tilt_x_deg=-90.0)
        add_cone_to_bmesh(bm_plasma, (nx, ny - 0.56, nz), 0.12, 0.08, 0.06, sides=16, tilt_x_deg=90.0)

    parts = [
        ("Starship_01_MainFuselage", bm_fuselage, mat_titanium, 0.012, 2, 0, True),
        ("Starship_02_NoseRadome", bm_nose, mat_nose_dark, 0.012, 2, 0, True),
        ("Starship_03_CockpitGlass", bm_canopy, mat_glass, 0.010, 2, 0, True),
        ("Starship_04_SweptWings", bm_wings, mat_gold_trim, 0.012, 2, 0, True),
        ("Starship_05_EngineNacelles", bm_nacelles, mat_gunmetal, 0.012, 2, 0, True),
        ("Starship_06_ThrusterPlasmaCores", bm_plasma, mat_plasma, 0.008, 1, 0, True),
        ("Starship_07_LandingGearAndDock", bm_dock, mat_deck, 0.015, 2, 0, False),
    ]
    for p_name, bm, mat, bw, bseg, sub_l, sm in parts:
        obj, m = new_mesh_obj(p_name, mat, bevel_width=bw, bevel_segments=bseg, subsurf_levels=sub_l)
        finalize_bmesh(bm, m, smooth_faces=sm)

    save_export_and_render_survivor("starship_pad", "Buildings", "textured_starship_pad.png", cam_loc=(4.2, -4.5, 3.0), target_loc=(0.0, 0.10, 0.95), lens=44)

# ==============================================================================
# 2. REFINAMENTO ELEGANTE DAS DEMAIS CONSTRUÇÕES (Base Hub, Celeiro, Mina, Cristal, Árvore)
# ==============================================================================
def beautify_existing_buildings_with_sleek_materials():
    """
    Substitui os materiais pesados/sujos do Base Hub, Celeiro Cósmico, Mina Planetária,
    Cluster de Cristais, Árvore e Mapa Mundo por materiais elegantes de Reciclagem
    Futurista (Titânio Pérola Limpo, Ouro Cósmico, Madeira Nobre Aplainada, Cobre
    Arquitetônico Polido e Vidro Safira)!
    """
    # A) BASE HUB ELEGANTE
    bpy.ops.wm.open_mainfile(filepath=os.path.join(BLEND_DIR, "base_hub.blend"))
    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY') or o.name.startswith("Cylinder"):
            bpy.data.objects.remove(o, do_unlink=True)

    mh_hull = create_sleek_futuristic_mat("MH_SleekTitanium", "hull_clean", noble_tint_rgb=(0.90, 0.93, 0.97), tex_influence=0.40, tex_scale=0.80, roughness=0.25, metallic=0.70, bump_strength=0.14)
    mh_gold = create_sleek_futuristic_mat("MH_SleekGold", "gunmetal", noble_tint_rgb=(0.90, 0.72, 0.30), tex_influence=0.35, tex_scale=0.85, roughness=0.26, metallic=0.88, bump_strength=0.14)
    mh_rock = create_sleek_futuristic_mat("MH_SleekBasalt", "ore_rock", noble_tint_rgb=(0.22, 0.28, 0.34), tex_influence=0.55, tex_scale=0.75, roughness=0.48, metallic=0.20, bump_strength=0.25)
    mh_wood = create_sleek_futuristic_mat("MH_SleekCedar", "wood_clean", noble_tint_rgb=(0.68, 0.42, 0.22), tex_influence=0.50, tex_scale=0.85, roughness=0.42, metallic=0.05, bump_strength=0.20)
    mh_glass = create_sleek_futuristic_mat("MH_SleekSapphireVisor", "canopy_glass", noble_tint_rgb=(0.12, 0.55, 0.85), tex_influence=0.30, roughness=0.10, metallic=0.25, bump_strength=0.06)
    mh_glow = create_sleek_futuristic_mat("MH_SleekCyanCore", "crystal", noble_tint_rgb=(0.15, 0.92, 1.0), tex_influence=0.35, roughness=0.12, emission_rgb=(0.10, 0.90, 1.0), emission_strength=2.8)

    hub_map = {
        "BaseHub_SalvagedCommandDome": mh_hull,
        "BaseHub_MothershipWreckageArmor": mh_gold,
        "BaseHub_PlanetRockFoundation": mh_rock,
        "BaseHub_LocalTimberBracing": mh_wood,
        "BaseHub_ArmoredVisorGlass": mh_glass,
        "BaseHub_QuartzAndPlasmaCore": mh_glow,
    }
    for oname, mat in hub_map.items():
        obj = bpy.data.objects.get(oname)
        if obj and obj.type == 'MESH':
            obj.data.materials.clear()
            obj.data.materials.append(mat)
    save_export_and_render_survivor("base_hub", "Buildings", "textured_base_hub.png", cam_loc=(3.4, -3.8, 2.6), target_loc=(0.0, 0.0, 0.90), lens=48)

    # B) CELEIRO CÓSMICO ELEGANTE (Madeira de Cedro Nobre + Telhas de Cobre e Bronze Polido + Placas de Titânio Branco da Nave-Mãe)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(BLEND_DIR, "barn_building.blend"))
    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY') or o.name.startswith("Cylinder"):
            bpy.data.objects.remove(o, do_unlink=True)

    mb_wood = create_sleek_futuristic_mat("MB_NobleCedar", "wood_clean", noble_tint_rgb=(0.72, 0.45, 0.24), tex_influence=0.48, tex_scale=0.75, roughness=0.38, metallic=0.05, bump_strength=0.18)
    mb_roof = create_sleek_futuristic_mat("MB_CopperBronzeRoof", "roof_clean", noble_tint_rgb=(0.58, 0.34, 0.20), tex_influence=0.45, tex_scale=0.80, roughness=0.32, metallic=0.62, bump_strength=0.20)
    mb_metal = create_sleek_futuristic_mat("MB_GoldSteelFrame", "gunmetal", noble_tint_rgb=(0.28, 0.34, 0.42), tex_influence=0.38, tex_scale=0.85, roughness=0.30, metallic=0.82, bump_strength=0.15)
    mb_hull = create_sleek_futuristic_mat("MB_SleekMothershipWing", "hull_clean", noble_tint_rgb=(0.90, 0.93, 0.97), tex_influence=0.38, tex_scale=0.80, roughness=0.24, metallic=0.72, bump_strength=0.14)
    mb_rock = create_sleek_futuristic_mat("MB_PolishedSlate", "slate", noble_tint_rgb=(0.34, 0.40, 0.48), tex_influence=0.48, roughness=0.45, bump_strength=0.20)
    mb_glow = create_sleek_futuristic_mat("MB_SleekCyanTrim", "crystal", noble_tint_rgb=(0.15, 0.92, 1.0), tex_influence=0.30, roughness=0.12, emission_rgb=(0.12, 0.90, 1.0), emission_strength=2.6)

    barn_map = {
        "Barn_WoodWalls": mb_wood,
        "Barn_GambrelRoof": mb_roof,
        "Barn_TimberFrameAndHoist": mb_metal,
        "Barn_MothershipHullPatches": mb_hull,
        "Barn_LocalStoneFoundation": mb_rock,
        "Barn_HoloTrimAndCrystals": mb_glow,
    }
    for oname, mat in barn_map.items():
        obj = bpy.data.objects.get(oname)
        if obj and obj.type == 'MESH':
            obj.data.materials.clear()
            obj.data.materials.append(mat)
    save_export_and_render_survivor("barn_building", "Buildings", "textured_barn_building.png", cam_loc=(3.6, -3.9, 2.55), target_loc=(0.10, 0.0, 0.85), lens=48)

    # C) MINA PLANETÁRIA ELEGANTE (Montanha de Basalto com Veios Turquesa/Ouro + Arco de Titânio Pérola da Nave-Mãe + Vagão Dourado/Aço)
    bpy.ops.wm.open_mainfile(filepath=os.path.join(BLEND_DIR, "planetary_mine.blend"))
    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY') or o.name.startswith("Cylinder"):
            bpy.data.objects.remove(o, do_unlink=True)

    mm_slate = create_sleek_futuristic_mat("MM_SleekOreMountain", "ore_rock", noble_tint_rgb=(0.24, 0.30, 0.36), tex_influence=0.58, tex_scale=0.65, roughness=0.45, metallic=0.25, bump_strength=0.28)
    mm_wood = create_sleek_futuristic_mat("MM_SleekTimber", "wood_clean", noble_tint_rgb=(0.72, 0.45, 0.24), tex_influence=0.48, tex_scale=0.80, roughness=0.38, bump_strength=0.18)
    mm_metal = create_sleek_futuristic_mat("MM_SleekAnodizedCart", "gunmetal", noble_tint_rgb=(0.26, 0.32, 0.40), tex_influence=0.42, tex_scale=0.85, roughness=0.30, metallic=0.82, bump_strength=0.16)
    mm_hull = create_sleek_futuristic_mat("MM_SleekBulkheadArch", "hull_clean", noble_tint_rgb=(0.90, 0.93, 0.97), tex_influence=0.38, tex_scale=0.80, roughness=0.24, metallic=0.72, bump_strength=0.14)
    mm_crys = create_sleek_futuristic_mat("MM_SleekQuartz", "crystal", noble_tint_rgb=(0.25, 0.90, 1.0), tex_influence=0.42, roughness=0.10, emission_rgb=(0.15, 0.88, 1.0), emission_strength=2.8)
    mm_cave = create_sleek_futuristic_mat("MM_CaveDark", "slate", noble_tint_rgb=(0.04, 0.05, 0.08), tex_influence=0.10, roughness=0.85)

    mine_map = {
        "Mine_RoundedMountain": mm_slate,
        "Mine_CaveShadow": mm_cave,
        "Mine_TimberFraming": mm_wood,
        "Mine_CartRailsAndPipes": mm_metal,
        "Mine_MothershipBulkheadSalvage": mm_hull,
        "Mine_QuartzCrystals": mm_crys,
    }
    for oname, mat in mine_map.items():
        obj = bpy.data.objects.get(oname)
        if obj and obj.type == 'MESH':
            obj.data.materials.clear()
            obj.data.materials.append(mat)
    save_export_and_render_survivor("planetary_mine", "Buildings", "textured_planetary_mine.png", cam_loc=(3.25, -3.75, 2.35), target_loc=(0.0, -0.15, 0.65), lens=48)

    # D) MAPA MUNDO 4X MAIOR COM CORES VIBRANTES, LIMPAS E HARMÔNICAS
    bpy.ops.wm.open_mainfile(filepath=os.path.join(BLEND_DIR, "Env_01_InitialBaseMap_Terrain.blend"))
    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY'):
            bpy.data.objects.remove(o, do_unlink=True)

    world_map_mats = {
        "Terrain_GrassCap": create_sleek_futuristic_mat("MW_VibrantMeadow", "grass", noble_tint_rgb=(0.24, 0.58, 0.22), tex_influence=0.52, tex_scale=0.18, roughness=0.58, metallic=0.0, bump_strength=0.18),
        "Terrain_DirtSubsoil": create_sleek_futuristic_mat("MW_CleanRoad", "dirt", noble_tint_rgb=(0.54, 0.36, 0.22), tex_influence=0.48, tex_scale=0.22, roughness=0.65, metallic=0.0, bump_strength=0.20),
        "Terrain_TilledFurrows": create_sleek_futuristic_mat("MW_FertileSoil", "tilled", noble_tint_rgb=(0.34, 0.22, 0.14), tex_influence=0.52, tex_scale=0.35, roughness=0.55, metallic=0.0, bump_strength=0.25),
        "Terrain_StonePlatforms": create_sleek_futuristic_mat("MW_SleekPlazas", "slate", noble_tint_rgb=(0.42, 0.48, 0.56), tex_influence=0.45, tex_scale=0.20, roughness=0.42, metallic=0.25, bump_strength=0.18),
        "Terrain_MineSlateMountains": create_sleek_futuristic_mat("MW_NorthMountains", "ore_rock", noble_tint_rgb=(0.28, 0.34, 0.42), tex_influence=0.55, tex_scale=0.18, roughness=0.48, metallic=0.22, bump_strength=0.25),
        "Terrain_SouthGlacierIceWall": create_sleek_futuristic_mat("MW_SouthGlacier", "ice", noble_tint_rgb=(0.32, 0.72, 0.94), tex_influence=0.48, tex_scale=0.18, roughness=0.18, metallic=0.15, bump_strength=0.20),
        "Terrain_AlpineSnowCaps": create_sleek_futuristic_mat("MW_SnowCaps", "snow", noble_tint_rgb=(0.94, 0.97, 1.0), tex_influence=0.40, tex_scale=0.20, roughness=0.45, metallic=0.0, bump_strength=0.15),
        "Terrain_EastGoldenSandDunes": create_sleek_futuristic_mat("MW_GoldenDunes", "sand_dunes", noble_tint_rgb=(0.92, 0.74, 0.42), tex_influence=0.50, tex_scale=0.16, roughness=0.52, metallic=0.0, bump_strength=0.22),
        "Terrain_WaterCanal": create_sleek_futuristic_mat("MW_CrystalRiver", "water", noble_tint_rgb=(0.12, 0.68, 0.92), tex_influence=0.45, tex_scale=0.20, roughness=0.08, metallic=0.10, bump_strength=0.12),
        "Border_WestGiantForestTrunks": create_sleek_futuristic_mat("MW_ForestBark", "bark", noble_tint_rgb=(0.48, 0.28, 0.16), tex_influence=0.52, tex_scale=0.80, roughness=0.58, metallic=0.0, bump_strength=0.22),
        "Border_WestGiantForestCanopy": create_sleek_futuristic_mat("MW_ForestCanopy", "foliage", noble_tint_rgb=(0.18, 0.52, 0.22), tex_influence=0.52, tex_scale=0.70, roughness=0.48, metallic=0.0, bump_strength=0.20),
        "Slots_FoundationPads": create_sleek_futuristic_mat("MW_SlotTitaniumPad", "hull_clean", noble_tint_rgb=(0.82, 0.87, 0.93), tex_influence=0.35, tex_scale=0.40, roughness=0.30, metallic=0.65, bump_strength=0.14),
        "Slots_RimBorders": create_sleek_futuristic_mat("MW_SlotCyanBorder", "crystal", noble_tint_rgb=(0.15, 0.92, 1.0), tex_influence=0.25, roughness=0.12, emission_rgb=(0.12, 0.90, 1.0), emission_strength=2.6),
        "Slots_CornerAnchors": create_sleek_futuristic_mat("MW_SlotGoldAnchors", "gunmetal", noble_tint_rgb=(0.92, 0.72, 0.28), tex_influence=0.30, roughness=0.28, metallic=0.88),
    }
    for oname, mat in world_map_mats.items():
        obj = bpy.data.objects.get(oname)
        if obj and obj.type == 'MESH':
            obj.data.materials.clear()
            obj.data.materials.append(mat)
    save_export_and_render_survivor("Env_01_InitialBaseMap_Terrain", "Environments", "textured_Env_01_InitialBaseMap_Terrain.png", cam_loc=(44.0, -46.0, 36.0), target_loc=(0.0, 1.5, 1.8), lens=32, add_stage=False)

if __name__ == "__main__":
    build_sleek_starship_hangar_and_ship()
    beautify_existing_buildings_with_sleek_materials()
    print("[BLENDER AAA] Predio do Hangar das Naves + Construcoes Elegantes Futuristas renderizadas e exportadas!")
