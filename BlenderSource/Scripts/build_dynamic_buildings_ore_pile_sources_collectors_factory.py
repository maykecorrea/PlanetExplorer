import bpy
import bmesh
import math
import mathutils
import os
import sys

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS:
# 1) UNIDADE DE PILHA DE MINÉRIO EMPILHÁVEL (ore_pile_unit.blend / .fbx)
#    - 1 elemento único esculpido (rocha bruta + drusa de cristal ciano/ouro)
#    - Na Unity, a lógica de empilhamento (Stacking Grid/Pyramid) instancia e
#      empilha esse elemento camada por camada conforme o carrinho da mina despeja!
# 2) AS 2 FONTES DE RECURSOS PLANETÁRIOS COM PARTES MÓVEIS:
#    - Fonte 1: Fenda de Metal Líquido & Veio Ferroso (resource_source_metals.blend / .fbx)
#    - Fonte 2: Nascente Bio-Orgânica & Geodo de Energia (resource_source_organics.blend / .fbx)
# 3) OS 3 CONCEITOS 3D DOS COLETORES / MINERADORES (RENDERIZADOS PARA ESCOLHA):
#    - Conceito A: Rover Escavador Aracnídeo (4 patas articuladas + broca rotativa de plasma + caçamba traseira)
#    - Conceito B: Drone Levitante de Feixe Trator (Anel antigravidade da Nave-Mãe + garras coletoras + cápsula de cristal)
#    - Conceito C: Golem / Ser Bio-Mecânico Indígena (Chassi de pedra/madeira nativa + núcleo de cristal + braços de colheita)
# 4) FÁBRICA DE NAVES / ESTALEIRO ESPACIAL (starship_factory.blend / .fbx):
#    - Prédio industrial elegante com Berço de Montagem (Gantry), 2 Braços Robóticos
#      de Solda a Laser articulados, Anel de Calibração de Motor de Dobra,
#      Guindaste de Teto Móvel e Chassi de Nave em Construção no Centro!
# 5) SEPARAÇÃO DE SUB-MESHES MÓVEIS EM TODOS OS PRÉDIOS EXISTENTES:
#    - planetary_mine: vagão separado (`Mine_DynamicCart_Body`, `Mine_DynamicCart_OreLoad`),
#      roldana do guindaste (`Mine_DynamicPulley`) e turbina de exaustão (`Mine_DynamicFan`).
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
)
from build_sleek_futuristic_hangar_and_buildings import (
    create_sleek_futuristic_mat,
    BLEND_DIR,
    FBX_ROOT,
    PREVIEW_DIR,
)

# ==============================================================================
# 1. ASSET DA UNIDADE EMPILHÁVEL DE MINÉRIO (ore_pile_unit)
# ==============================================================================
def build_stackable_ore_pile_unit():
    """
    Constrói 1 elemento individual de minério extraído (bloco orgânico de basalto
    com pepitas de ouro/titânio e pontas de quartzo ciano) + renderiza uma demonstração
    visual de como a pilha cresce (Nível 1 = 1 un, Nível 2 = 4 un, Nível 3 = 14 un em pirâmide!).
    """
    reset_scene()
    mat_rock = create_sleek_futuristic_mat("MP_OreRock", "ore_rock", noble_tint_rgb=(0.24, 0.30, 0.38), tex_influence=0.58, tex_scale=0.9, roughness=0.45, metallic=0.30, bump_strength=0.28)
    mat_gold = create_sleek_futuristic_mat("MP_GoldNugget", "gunmetal", noble_tint_rgb=(0.96, 0.78, 0.28), tex_influence=0.35, roughness=0.22, metallic=0.92, bump_strength=0.15)
    mat_crys = create_sleek_futuristic_mat("MP_CyanShard", "crystal", noble_tint_rgb=(0.15, 0.92, 1.0), tex_influence=0.38, roughness=0.10, emission_rgb=(0.12, 0.90, 1.0), emission_strength=2.8)

    bm_rock = bmesh.new()
    bm_gold = bmesh.new()
    bm_crys = bmesh.new()

    # Matriz de rocha de minério (~0.36m x 0.34m x 0.24m) ideal para empilhamento piramidal!
    add_sculpted_boulder(bm_rock, (0.0, 0.0, 0.11), 0.19, 0.17, 0.13, subdiv=2, seed=1501)
    add_sculpted_boulder(bm_gold, (0.08, -0.07, 0.15), 0.075, 0.065, 0.06, subdiv=1, seed=1502)
    add_sculpted_boulder(bm_gold, (-0.09, 0.06, 0.14), 0.065, 0.060, 0.055, subdiv=1, seed=1503)

    add_true_quartz_crystal(bm_crys, (0.02, 0.02, 0.14), 0.048, 0.22, 10.0, -8.0, 25.0, sides=6, seed=1510)
    add_true_quartz_crystal(bm_crys, (-0.07, -0.05, 0.13), 0.038, 0.17, -18.0, -14.0, 80.0, sides=6, seed=1511)
    add_true_quartz_crystal(bm_crys, (0.08, 0.05, 0.12), 0.035, 0.15, 16.0, 20.0, 145.0, sides=6, seed=1512)

    o_r, m_r = new_mesh_obj("OreUnit_RockMatrix", mat_rock, bevel_width=0.0, subsurf_levels=0)
    finalize_bmesh(bm_rock, m_r, smooth_faces=True, auto_smooth_deg=60)
    o_g, m_g = new_mesh_obj("OreUnit_GoldNuggets", mat_gold, bevel_width=0.0, subsurf_levels=0)
    finalize_bmesh(bm_gold, m_g, smooth_faces=True, auto_smooth_deg=60)
    o_c, m_c = new_mesh_obj("OreUnit_CrystalShards", mat_crys, bevel_width=0.005, bevel_segments=2)
    finalize_bmesh(bm_crys, m_c, smooth_faces=False)

    # Salva e exporta o asset unitário puro (`ore_pile_unit.fbx`) ANTES de montar a demonstração de crescimento!
    blend_path = os.path.join(BLEND_DIR, "ore_pile_unit.blend")
    fbx_path = os.path.join(FBX_ROOT, "Props", "ore_pile_unit.fbx")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        object_types={"MESH"},
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True
    )

    # Para o print de aprovação, mostramos 3 estágios lado a lado:
    # - Esquerda (-1.15m): 1 Unidade (1 despejo do vagão)
    # - Centro (0.0m): Pilha Média (5 unidades empilhadas)
    # - Direita (+1.15m): Pilha Grande Cheia (14 unidades empilhadas em pirâmide 3x3 + 2x2 + 1!)
    base_objs = [o_r, o_g, o_c]
    for o in base_objs:
        o.location.x = -1.25

    def clone_unit_at(pos, rot_z_deg, scale_f=1.0):
        for src in base_objs:
            dup = src.copy()
            dup.data = src.data
            bpy.context.collection.objects.link(dup)
            dup.location = pos
            dup.rotation_euler = (0.0, 0.0, math.radians(rot_z_deg))
            dup.scale = (scale_f, scale_f, scale_f)

    # Estágio 2 (Centro X = -0.15): 4 na base + 1 no topo
    for idx, (dx, dy) in enumerate([(-0.14, -0.14), (0.14, -0.14), (-0.14, 0.14), (0.14, 0.14)]):
        clone_unit_at((-0.15 + dx, dy, 0.0), idx * 75.0, 0.95)
    clone_unit_at((-0.15, 0.0, 0.18), 40.0, 1.0)

    # Estágio 3 (Direita X = +1.10): Pirâmide 9 na base + 4 no meio + 1 no ápice (14 unidades!)
    for ix in (-1, 0, 1):
        for iy in (-1, 0, 1):
            clone_unit_at((1.10 + ix * 0.25, iy * 0.24, 0.0), (ix * 3 + iy) * 52.0, 0.96)
    for idx, (dx, dy) in enumerate([(-0.13, -0.13), (0.13, -0.13), (-0.13, 0.13), (0.13, 0.13)]):
        clone_unit_at((1.10 + dx, dy, 0.18), idx * 85.0 + 20.0, 0.94)
    clone_unit_at((1.10, 0.0, 0.36), 15.0, 1.02)

    save_export_and_render_survivor("ore_pile_unit_preview", "Props", "textured_ore_pile_stacking.png", cam_loc=(0.0, -3.6, 2.1), target_loc=(0.0, 0.0, 0.28), lens=45)

# ==============================================================================
# 2. MINA PLANETÁRIA ATUALIZADA COM VAGÃO ANIMÁVEL SEPARADO + ZONA DE BASCULAMENTO
# ==============================================================================
def rebuild_mine_with_animatable_cart_and_dump_chute():
    """
    Atualiza planetary_mine.blend/.fbx para que:
    - Os trilhos saiam de dentro do túnel escuro (Y = +0.15) até a frente (Y = -1.18)
      e terminem em um Para-Choque Basculante Lateral (+X) com Calha de Despejo (Dump Chute),
      onde o vagão inclina/rola lateralmente e joga os minérios no chão formando a pilha!
    - O Vagão (`Mine_DynamicCart_Body`), a Carga Interna do Vagão (`Mine_DynamicCart_OreLoad`),
      a Roldana do Guindaste (`Mine_DynamicCranePulley`) e a Turbina de Exaustão (`Mine_DynamicExhaustFan`)
      sejam objetos separados com pivô local perfeito para o script C# animar!
    """
    reset_scene()

    mm_slate = create_sleek_futuristic_mat("MM_SleekOreMountain", "ore_rock", noble_tint_rgb=(0.24, 0.30, 0.36), tex_influence=0.58, tex_scale=0.65, roughness=0.45, metallic=0.25, bump_strength=0.28)
    mm_wood = create_sleek_futuristic_mat("MM_SleekTimber", "wood_clean", noble_tint_rgb=(0.72, 0.45, 0.24), tex_influence=0.48, tex_scale=0.80, roughness=0.38, bump_strength=0.18)
    mm_metal = create_sleek_futuristic_mat("MM_SleekAnodizedCart", "gunmetal", noble_tint_rgb=(0.26, 0.32, 0.40), tex_influence=0.42, tex_scale=0.85, roughness=0.30, metallic=0.82, bump_strength=0.16)
    mm_gold = create_sleek_futuristic_mat("MM_SleekGoldTrim", "gunmetal", noble_tint_rgb=(0.94, 0.74, 0.28), tex_influence=0.32, roughness=0.24, metallic=0.90)
    mm_hull = create_sleek_futuristic_mat("MM_SleekBulkheadArch", "hull_clean", noble_tint_rgb=(0.90, 0.93, 0.97), tex_influence=0.38, tex_scale=0.80, roughness=0.24, metallic=0.72, bump_strength=0.14)
    mm_crys = create_sleek_futuristic_mat("MM_SleekQuartz", "crystal", noble_tint_rgb=(0.25, 0.90, 1.0), tex_influence=0.42, roughness=0.10, emission_rgb=(0.15, 0.88, 1.0), emission_strength=2.8)
    mm_cave = create_sleek_futuristic_mat("MM_CaveDark", "slate", noble_tint_rgb=(0.04, 0.05, 0.08), tex_influence=0.10, roughness=0.85)

    bm_slate = bmesh.new()
    bm_wood = bmesh.new()
    bm_metal = bmesh.new()
    bm_hull = bmesh.new()
    bm_crys = bmesh.new()
    bm_cave = bmesh.new()

    add_organic_rounded_mine_mountain(bm_slate, center=(0.0, 0.22, 0.0))
    add_cone_to_bmesh(bm_cave, (0.0, -0.38, 0.36), 0.42, 0.36, 0.20, sides=16, tilt_x_deg=90.0)

    for a_i in range(9):
        ang = math.radians(-80.0 + a_i * 20.0)
        ax = math.sin(ang) * 0.48
        az = 0.38 + math.cos(ang) * 0.44
        stone_sz = (0.16, 0.22, 0.18) if (a_i == 4) else (0.14, 0.18, 0.14)
        add_box_to_bmesh(bm_slate, (ax, -0.52, az), stone_sz, yaw_deg=90.0, pitch_deg=-80.0 + a_i * 20.0)

    add_curved_hull_wreck_plate(bm_hull, (0.0, -0.58, 0.92), radius=0.62, arc_deg=110, length=0.32, thickness=0.055)
    add_curved_hull_wreck_plate(bm_hull, (0.68, 0.05, 0.92), radius=0.75, arc_deg=55, length=0.68, thickness=0.045, yaw_deg=-25.0, pitch_deg=12.0, roll_deg=42.0)

    for p_idx, py_off in enumerate((-0.62, -0.50, -0.38)):
        sc = 1.0 - p_idx * 0.08
        pw, ph = 0.45 * sc, 0.80 * sc
        add_box_to_bmesh(bm_wood, (-pw, py_off, ph * 0.5), (0.13 * sc, 0.13 * sc, ph), pitch_deg=2.0)
        add_box_to_bmesh(bm_wood, ( pw, py_off, ph * 0.5), (0.13 * sc, 0.13 * sc, ph), pitch_deg=2.0)
        add_box_to_bmesh(bm_wood, (0.0, py_off, ph + 0.04), (pw * 2.38, 0.16 * sc, 0.13 * sc))

    add_box_to_bmesh(bm_hull, (0.00, -0.72, 0.86), (0.54, 0.07, 0.15))

    for side in (-1.0, 1.0):
        lx = side * 0.57
        add_box_to_bmesh(bm_metal, (lx, -0.66, 0.66), (0.12, 0.06, 0.05))
        add_cone_to_bmesh(bm_crys, (lx, -0.68, 0.52), 0.055, 0.04, 0.13, sides=8)

    # Torre de Exaustão Lateral (+X) + Guindaste (-X)
    add_cone_to_bmesh(bm_metal, (0.86, -0.22, 0.0), 0.18, 0.15, 0.68, sides=16)
    add_cone_to_bmesh(bm_hull,  (0.86, -0.22, 0.68), 0.20, 0.20, 0.08, sides=16)
    add_cone_to_bmesh(bm_metal, (0.86, -0.22, 0.76), 0.14, 0.14, 0.36, sides=16)

    # Pás rotativas do exaustor (Sub-mesh animável `Mine_DynamicExhaustFan`)
    bm_fan = bmesh.new()
    add_cone_to_bmesh(bm_fan, (0.0, 0.0, 0.0), 0.21, 0.05, 0.14, sides=12)
    for b_i in range(6):
        add_box_to_bmesh(bm_fan, (0.0, 0.0, -0.02), (0.36, 0.05, 0.04), yaw_deg=b_i * 30.0)

    add_box_to_bmesh(bm_wood, (-0.72, -0.58, 0.55), (0.11, 0.11, 1.10))
    add_box_to_bmesh(bm_wood, (-0.56, -0.76, 1.02), (0.38, 0.48, 0.09), yaw_deg=25.0)

    # Roldana rotativa do guindaste (Sub-mesh animável `Mine_DynamicCranePulley`)
    bm_pulley = bmesh.new()
    add_cone_to_bmesh(bm_pulley, (0.0, 0.0, 0.0), 0.10, 0.10, 0.04, sides=14, tilt_y_deg=90.0)

    # Trilhos Longos (de dentro do túnel Y=+0.10 até a estação de basculamento Y=-1.24) + Calha de Despejo (+X)
    for i in range(10):
        ty = 0.04 - i * 0.14
        add_box_to_bmesh(bm_wood, (0.0, ty, 0.02), (0.62, 0.075, 0.035))
    add_box_to_bmesh(bm_metal, (-0.19, -0.60, 0.06), (0.045, 1.42, 0.045))
    add_box_to_bmesh(bm_metal, ( 0.19, -0.60, 0.06), (0.045, 1.42, 0.045))
    # Calha / Rampa Lateral de Basculamento em (X = +0.42, Y = -1.06) onde o carrinho despeja para formar a pilha!
    add_box_to_bmesh(bm_hull,  (0.42, -1.06, 0.08), (0.36, 0.48, 0.04), pitch_deg=0.0)
    add_box_to_bmesh(bm_metal, (0.00, -1.32, 0.12), (0.50, 0.06, 0.14)) # Batente final do trilho

    # Sub-Mesh Independente 1: Corpo do Vagão (`Mine_DynamicCart_Body`) com pivô em (0.0, -1.06, 0.06)
    bm_cart_body = bmesh.new()
    bm_cart_load = bmesh.new()
    build_hollow_detailed_minecart(bm_cart_body, bm_cart_body, bm_cart_load, bm_cart_load, (0.0, 0.0, 0.0))

    mountain_crystals = [
        ( 0.72, -0.58, 0.24, 0.09, 0.48,  22.0,  26.0,  30.0, 301),
        ( 0.84, -0.50, 0.20, 0.07, 0.34,  32.0,  34.0,  65.0, 302),
        (-0.62, -0.25, 0.82, 0.085, 0.46, -22.0, -28.0, 120.0, 304),
        ( 0.48, -0.18, 1.05, 0.085, 0.46,  14.0,  26.0, 210.0, 306),
    ]
    for cx_m, cy_m, cz_m, rad, h, tx, ty, yaw, seed in mountain_crystals:
        add_true_quartz_crystal(bm_crys, (cx_m, cy_m, cz_m), rad, h, tx, ty, yaw, sides=6, seed=seed)

    obj_s, m_s = new_mesh_obj("Mine_RoundedMountain", mm_slate, bevel_width=0.0, subsurf_levels=1)
    finalize_bmesh(bm_slate, m_s, smooth_faces=True, auto_smooth_deg=65)
    obj_c, m_c = new_mesh_obj("Mine_CaveShadow", mm_cave, bevel_width=0.0)
    finalize_bmesh(bm_cave, m_c, smooth_faces=True)
    obj_w, m_w = new_mesh_obj("Mine_TimberFraming", mm_wood, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_wood, m_w, smooth_faces=False)
    obj_m, m_m = new_mesh_obj("Mine_CartRailsAndPipes", mm_metal, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_metal, m_m, smooth_faces=True, auto_smooth_deg=38)
    obj_h, m_h = new_mesh_obj("Mine_MothershipBulkheadSalvage", mm_hull, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_hull, m_h, smooth_faces=True)
    obj_g, m_g = new_mesh_obj("Mine_QuartzCrystals", mm_crys, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_crys, m_g, smooth_faces=False)

    # Peças móveis com pivôs locais exatos para animação contínua no Unity:
    obj_cb, m_cb = new_mesh_obj("Mine_DynamicCart_Body", mm_metal, bevel_width=0.010, bevel_segments=2)
    finalize_bmesh(bm_cart_body, m_cb, smooth_faces=True, auto_smooth_deg=38)
    obj_cb.location = (0.0, -1.06, 0.06)

    obj_cl, m_cl = new_mesh_obj("Mine_DynamicCart_OreLoad", mm_crys, bevel_width=0.006, bevel_segments=2)
    finalize_bmesh(bm_cart_load, m_cl, smooth_faces=False)
    obj_cl.parent = obj_cb
    obj_cl.location = (0.0, 0.0, 0.0)

    obj_fan, m_fan = new_mesh_obj("Mine_DynamicExhaustFan", mm_hull, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_fan, m_fan, smooth_faces=True)
    obj_fan.location = (0.86, -0.22, 1.12)

    obj_pul, m_pul = new_mesh_obj("Mine_DynamicCranePulley", mm_gold, bevel_width=0.006, bevel_segments=2)
    finalize_bmesh(bm_pulley, m_pul, smooth_faces=True)
    obj_pul.location = (-0.44, -0.92, 0.94)

    save_export_and_render_survivor("planetary_mine", "Buildings", "textured_planetary_mine.png", cam_loc=(3.25, -3.75, 2.35), target_loc=(0.0, -0.15, 0.65), lens=48)

# ==============================================================================
# 3. AS 2 FONTES DE RECURSOS PLANETÁRIOS (Metais & Matéria Bio-Orgânica/Cristal)
# ==============================================================================
def build_two_planetary_resource_sources():
    """
    Cria os 2 assets das Fontes Naturais de Recursos onde os coletores trabalham:
    1) resource_source_metals.blend / .fbx:
       Afloramento de Basalto Ferrífero + Anel Extrator da Nave-Mãe + Broca/Cabeçote
       Laser Pulsante (`SourceMetals_DynamicExtractorHead`) e Cristais de Titânio-Ouro.
    2) resource_source_organics.blend / .fbx:
       Geodo/Nascente Bio-Orgânica Luminosa + Cápsulas de Esporos Flutuantes
       (`SourceOrganics_DynamicBioCore`) e Anel Coletor Hidropônico da Nave-Mãe.
    """
    # FONTE 1: METAIS & TITÂNIO
    reset_scene()
    m_rock = create_sleek_futuristic_mat("MS1_Rock", "ore_rock", noble_tint_rgb=(0.22, 0.28, 0.35), tex_influence=0.58, roughness=0.45, metallic=0.30, bump_strength=0.28)
    m_gold = create_sleek_futuristic_mat("MS1_GoldOre", "gunmetal", noble_tint_rgb=(0.95, 0.76, 0.26), tex_influence=0.38, roughness=0.22, metallic=0.92)
    m_ti = create_sleek_futuristic_mat("MS1_Titanium", "hull_clean", noble_tint_rgb=(0.88, 0.92, 0.96), tex_influence=0.40, roughness=0.25, metallic=0.75)
    m_laser = create_sleek_futuristic_mat("MS1_Laser", "crystal", noble_tint_rgb=(1.0, 0.68, 0.15), tex_influence=0.25, roughness=0.10, emission_rgb=(1.0, 0.62, 0.10), emission_strength=3.4)

    bm_r1, bm_g1, bm_t1, bm_head1 = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    add_sculpted_boulder(bm_r1, (0.0, 0.0, 0.24), 0.85, 0.80, 0.36, subdiv=2, seed=1601)
    add_sculpted_boulder(bm_r1, (-0.45, 0.32, 0.28), 0.46, 0.42, 0.42, subdiv=2, seed=1602)
    add_sculpted_boulder(bm_r1, ( 0.48, 0.28, 0.26), 0.44, 0.40, 0.38, subdiv=2, seed=1603)

    # Veios e Lingotes Naturais de Ouro/Titânio aflorando da rocha
    for ox, oy, oz, rad, h, tx, ty, yaw, seed in [
        ( 0.00,  0.00, 0.28, 0.18, 0.85,  4.0, -4.0,  20.0, 1610),
        (-0.26, -0.14, 0.22, 0.13, 0.68, -16.0, -12.0, 65.0, 1611),
        ( 0.28, -0.12, 0.22, 0.14, 0.72,  18.0,  14.0, 110.0, 1612),
        (-0.18,  0.24, 0.24, 0.12, 0.62,  14.0, -18.0, 165.0, 1613),
        ( 0.22,  0.22, 0.24, 0.12, 0.60, -15.0,  16.0, 215.0, 1614),
    ]:
        add_true_quartz_crystal(bm_g1, (ox, oy, oz), rad, h, tx, ty, yaw, sides=6, seed=seed)

    # Tripé & Anel de Contenção da Nave-Mãe ao redor do veio metálico
    add_cone_to_bmesh(bm_t1, (0.0, 0.0, 0.42), 0.72, 0.68, 0.10, sides=12)
    for i in range(3):
        ang = math.radians(i * 120.0 + 30.0)
        ca, sa = math.cos(ang), math.sin(ang)
        add_box_to_bmesh(bm_t1, (ca * 0.75, sa * 0.75, 0.62), (0.12, 0.16, 1.15), yaw_deg=i*120.0+120.0, pitch_deg=18.0)

    # Cabeçote Extrator Rotativo/Flutuante no Topo (`SourceMetals_DynamicExtractorHead`)
    add_cone_to_bmesh(bm_head1, (0.0, 0.0, 0.22), 0.28, 0.16, 0.24, sides=12)
    add_cone_to_bmesh(bm_head1, (0.0, 0.0, 0.00), 0.02, 0.14, 0.22, sides=12)

    o1, m1 = new_mesh_obj("SourceMetals_BasaltBed", m_rock, subsurf_levels=1)
    finalize_bmesh(bm_r1, m1, smooth_faces=True, auto_smooth_deg=60)
    o2, m2 = new_mesh_obj("SourceMetals_GoldTitaniumVeins", m_gold, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_g1, m2, smooth_faces=False)
    o3, m3 = new_mesh_obj("SourceMetals_SalvagedRig", m_ti, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_t1, m3, smooth_faces=True)
    o4, m4 = new_mesh_obj("SourceMetals_DynamicExtractorHead", m_laser, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_head1, m4, smooth_faces=True)
    o4.location = (0.0, 0.0, 1.05)

    save_export_and_render_survivor("resource_source_metals", "Props", "textured_resource_source_metals.png", cam_loc=(3.1, -3.4, 2.2), target_loc=(0.0, 0.0, 0.65), lens=46)

    # FONTE 2: MATÉRIA BIO-ORGÂNICA & CRISTAL DE MANA
    reset_scene()
    m_moss = create_sleek_futuristic_mat("MS2_BioMoss", "grass", noble_tint_rgb=(0.14, 0.48, 0.34), tex_influence=0.52, roughness=0.48, bump_strength=0.22)
    m_crys_bio = create_sleek_futuristic_mat("MS2_BioCrystal", "crystal", noble_tint_rgb=(0.12, 0.96, 0.78), tex_influence=0.38, roughness=0.10, emission_rgb=(0.10, 0.95, 0.75), emission_strength=3.0)
    m_ring = create_sleek_futuristic_mat("MS2_HydroRing", "hull_clean", noble_tint_rgb=(0.90, 0.94, 0.98), tex_influence=0.35, roughness=0.24, metallic=0.72)

    bm_b1, bm_bc, bm_br, bm_bcore = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    add_sculpted_boulder(bm_b1, (0.0, 0.0, 0.20), 0.88, 0.84, 0.30, subdiv=2, seed=1701)
    add_cone_to_bmesh(bm_br, (0.0, 0.0, 0.30), 0.74, 0.66, 0.14, sides=16)

    # Flora/Cristais Bio-Luminescentes ao redor da nascente
    for i in range(8):
        ang_deg = i * 45.0 + 15.0
        ang = math.radians(ang_deg)
        add_true_quartz_crystal(bm_bc, (math.cos(ang)*0.44, math.sin(ang)*0.44, 0.24), 0.09, 0.58, math.sin(ang)*22.0, -math.cos(ang)*22.0, ang_deg, sides=6, seed=1710+i)

    # Núcleo Bio-Orgânico Pulsante Central (`SourceOrganics_DynamicBioCore`)
    add_sculpted_boulder(bm_bcore, (0.0, 0.0, 0.0), 0.28, 0.28, 0.42, subdiv=2, seed=1725)

    ob1, mb1 = new_mesh_obj("SourceOrganics_BioBasin", m_moss, subsurf_levels=1)
    finalize_bmesh(bm_b1, mb1, smooth_faces=True, auto_smooth_deg=60)
    ob2, mb2 = new_mesh_obj("SourceOrganics_HydroRing", m_ring, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_br, mb2, smooth_faces=True)
    ob3, mb3 = new_mesh_obj("SourceOrganics_FloraCrystals", m_crys_bio, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_bc, mb3, smooth_faces=False)
    ob4, mb4 = new_mesh_obj("SourceOrganics_DynamicBioCore", m_crys_bio, subsurf_levels=1)
    finalize_bmesh(bm_bcore, mb4, smooth_faces=True)
    ob4.location = (0.0, 0.0, 0.68)

    save_export_and_render_survivor("resource_source_organics", "Props", "textured_resource_source_organics.png", cam_loc=(3.1, -3.4, 2.2), target_loc=(0.0, 0.0, 0.60), lens=46)

# ==============================================================================
# 4. OS 3 CONCEITOS 3D DOS COLETORES / MINERADORES (PARA O USUÁRIO ESCOLHER)
# ==============================================================================
def build_three_collector_concepts_showcase():
    """
    Constrói e renderiza os 3 Conceitos de Coletores (Robôs/Seres que vão até as
    2 fontes e trazem recursos para a base):
    - CONCEITO 1 (collector_concept_01_spider_rover):
      Rover Escavador Aracnídeo Futurista (Chassi de Titânio Branco & Ouro da Nave-Mãe,
      4 Patas Articuladas Hidráulicas, Feixe/Broca de Plasma Frontal e Caçamba de Cristais).
    - CONCEITO 2 (collector_concept_02_hover_drone):
      Drone Coletor Antigravidade (Turbina Anelar Levitante Ciano, Domo Óptico Safira,
      2 Braços Manipuladores Articulados e Cápsula Inferior de Coleta Magnética).
    - CONCEITO 3 (collector_concept_03_indigenous_golem):
      Autômato / Golem Xamânico Bio-Mecânico (Fusão de Rochas Polidas e Madeira do Planeta
      com Máscara/Cocar Tecnológico da Nave-Mãe, Olho Oracular Ciano e Mochila de Minério).
    """
    # CONCEITO 1: ROVER ESCAVADOR ARACNÍDEO
    reset_scene()
    m_ti = create_sleek_futuristic_mat("MC1_Ti", "hull_clean", noble_tint_rgb=(0.90, 0.93, 0.97), tex_influence=0.38, roughness=0.24, metallic=0.75)
    m_gold = create_sleek_futuristic_mat("MC1_Gold", "gunmetal", noble_tint_rgb=(0.94, 0.74, 0.28), tex_influence=0.30, roughness=0.24, metallic=0.90)
    m_dark = create_sleek_futuristic_mat("MC1_Dark", "gunmetal", noble_tint_rgb=(0.20, 0.25, 0.32), tex_influence=0.40, roughness=0.32, metallic=0.82)
    m_cyan = create_sleek_futuristic_mat("MC1_Cyan", "crystal", noble_tint_rgb=(0.12, 0.92, 1.0), tex_influence=0.30, roughness=0.10, emission_rgb=(0.10, 0.90, 1.0), emission_strength=3.0)

    bm_body, bm_legs, bm_trim, bm_glow = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    # Corpo aerodinâmico do Rover
    rover_secs = [(-0.48, 0.0, 0.14, 0.10, 0.3), (-0.22, 0.02, 0.28, 0.18, 0.5), (0.24, 0.04, 0.32, 0.20, 0.5), (0.52, 0.02, 0.22, 0.14, 0.4)]
    add_lofted_fuselage(bm_body, (0, 0, 0.44), rover_secs, closed_caps=True)
    # Olho sensor frontal + Broca de Plasma
    add_cone_to_bmesh(bm_glow, (0, -0.48, 0.44), 0.10, 0.02, 0.22, sides=12, tilt_x_deg=90.0)
    add_cone_to_bmesh(bm_trim, (0, -0.42, 0.44), 0.14, 0.11, 0.10, sides=12, tilt_x_deg=90.0)
    # 4 Patas Articuladas Aracnídeas + Caçamba Traseira com Cristais
    for sx in (-1.0, 1.0):
        for sy in (-0.24, 0.24):
            add_box_to_bmesh(bm_trim, (sx * 0.36, sy, 0.46), (0.22, 0.09, 0.09), yaw_deg=sx*sy*35.0)
            add_box_to_bmesh(bm_legs, (sx * 0.54, sy*1.25, 0.24), (0.08, 0.08, 0.44), pitch_deg=12.0*sy)
            add_cone_to_bmesh(bm_trim, (sx * 0.56, sy*1.30, 0.0), 0.10, 0.07, 0.06, sides=10)
    add_true_quartz_crystal(bm_glow, (0.0, 0.26, 0.58), 0.07, 0.32, -14.0, 8.0, 20.0, sides=6, seed=1801)
    add_true_quartz_crystal(bm_glow, (-0.10, 0.30, 0.56), 0.055, 0.25, -18.0, -14.0, 75.0, sides=6, seed=1802)

    for n, bm, m in [("Rover_Hull", bm_body, m_ti), ("Rover_Legs", bm_legs, m_dark), ("Rover_GoldJoints", bm_trim, m_gold), ("Rover_PlasmaAndOre", bm_glow, m_cyan)]:
        o, me = new_mesh_obj(n, m, bevel_width=0.010, bevel_segments=2)
        finalize_bmesh(bm, me, smooth_faces=True)
    save_export_and_render_survivor("collector_concept_01_spider_rover", "Props", "concept_collector_01_spider_rover.png", cam_loc=(2.1, -2.3, 1.55), target_loc=(0.0, 0.0, 0.45), lens=50)

    # CONCEITO 2: DRONE COLETOR LEVITANTE DE FEIXE TRATOR
    reset_scene()
    m_ti = create_sleek_futuristic_mat("MC2_Ti", "hull_clean", noble_tint_rgb=(0.90, 0.93, 0.97), tex_influence=0.38, roughness=0.24, metallic=0.75)
    m_gold = create_sleek_futuristic_mat("MC2_Gold", "gunmetal", noble_tint_rgb=(0.94, 0.74, 0.28), tex_influence=0.30, roughness=0.24, metallic=0.90)
    m_dark = create_sleek_futuristic_mat("MC2_Dark", "gunmetal", noble_tint_rgb=(0.20, 0.25, 0.32), tex_influence=0.40, roughness=0.32, metallic=0.82)
    m_cyan = create_sleek_futuristic_mat("MC2_Cyan", "crystal", noble_tint_rgb=(0.12, 0.92, 1.0), tex_influence=0.30, roughness=0.10, emission_rgb=(0.10, 0.90, 1.0), emission_strength=3.0)
    bm_dbody, bm_dgold, bm_ddark, bm_dglow = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    # Anel antigravidade superior + Domo central
    add_cone_to_bmesh(bm_dbody, (0, 0, 0.82), 0.56, 0.48, 0.12, sides=20)
    add_cone_to_bmesh(bm_dgold, (0, 0, 0.94), 0.48, 0.22, 0.16, sides=20)
    add_cone_to_bmesh(bm_dglow, (0, 0, 0.76), 0.44, 0.36, 0.08, sides=20)
    # Visor óptico frontal + 3 Garras Coletoras segurando um Cristal Flutuante no Feixe Trator!
    add_cone_to_bmesh(bm_dglow, (0, -0.46, 0.88), 0.11, 0.06, 0.12, sides=14, tilt_x_deg=90.0)
    for i in range(3):
        ang = math.radians(i * 120.0 + 30.0)
        add_box_to_bmesh(bm_ddark, (math.cos(ang)*0.34, math.sin(ang)*0.34, 0.56), (0.06, 0.08, 0.42), yaw_deg=i*120.0+120.0, pitch_deg=-18.0)
    add_true_quartz_crystal(bm_dglow, (0.0, 0.0, 0.24), 0.12, 0.46, 6.0, -5.0, 30.0, sides=6, seed=1810)

    for n, bm, m in [("Drone_TitaniumRing", bm_dbody, m_ti), ("Drone_GoldCrown", bm_dgold, m_gold), ("Drone_Claws", bm_ddark, m_dark), ("Drone_TractorBeamAndOre", bm_dglow, m_cyan)]:
        o, me = new_mesh_obj(n, m, bevel_width=0.010, bevel_segments=2)
        finalize_bmesh(bm, me, smooth_faces=True)
    save_export_and_render_survivor("collector_concept_02_hover_drone", "Props", "concept_collector_02_hover_drone.png", cam_loc=(2.1, -2.3, 1.55), target_loc=(0.0, 0.0, 0.62), lens=50)

    # CONCEITO 3: GOLEM / AUTÔMATO XAMÂNICO INDÍGENA FUTURISTA
    reset_scene()
    m_ti = create_sleek_futuristic_mat("MC3_Ti", "hull_clean", noble_tint_rgb=(0.90, 0.93, 0.97), tex_influence=0.38, roughness=0.24, metallic=0.75)
    m_gold = create_sleek_futuristic_mat("MC3_Gold", "gunmetal", noble_tint_rgb=(0.94, 0.74, 0.28), tex_influence=0.30, roughness=0.24, metallic=0.90)
    m_cyan = create_sleek_futuristic_mat("MC3_Cyan", "crystal", noble_tint_rgb=(0.12, 0.92, 1.0), tex_influence=0.30, roughness=0.10, emission_rgb=(0.10, 0.90, 1.0), emission_strength=3.0)
    m_wood = create_sleek_futuristic_mat("MC3_Wood", "wood_clean", noble_tint_rgb=(0.68, 0.42, 0.22), tex_influence=0.48, roughness=0.38)
    bm_gbody, bm_gwood, bm_ggold, bm_gglow = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    # Torso robusto de Titânio & Madeira Esculpida + Penacho/Cocar Tecnológico Dourado
    add_sculpted_boulder(bm_gbody, (0.0, 0.0, 0.68), 0.34, 0.26, 0.36, subdiv=2, seed=1820)
    add_cone_to_bmesh(bm_ggold, (0.0, 0.0, 0.98), 0.22, 0.26, 0.12, sides=12)
    # 5 Penas de Luz e Ouro do Cocar do Golem + Olho Central Ciano
    for i in range(-2, 3):
        add_box_to_bmesh(bm_gglow if i % 2 == 0 else bm_ggold, (i * 0.09, 0.02, 1.18 + (2-abs(i))*0.05), (0.06, 0.025, 0.26))
    add_cone_to_bmesh(bm_gglow, (0.0, -0.25, 0.88), 0.08, 0.04, 0.08, sides=12, tilt_x_deg=90.0)
    add_cone_to_bmesh(bm_gglow, (0.0, -0.26, 0.64), 0.11, 0.08, 0.06, sides=6, tilt_x_deg=90.0) # Núcleo Peitoral
    # Braços e Pernas de Madeira Nobre & Aros de Ouro + Cesto Traseiro Carregado de Cristais
    for sx in (-1.0, 1.0):
        add_cone_to_bmesh(bm_gwood, (sx * 0.18, 0.0, 0.0), 0.11, 0.09, 0.42, sides=10)
        add_sculpted_boulder(bm_gbody, (sx * 0.44, -0.05, 0.72), 0.16, 0.15, 0.18, subdiv=1, seed=1822)
        add_cone_to_bmesh(bm_gwood, (sx * 0.46, -0.14, 0.36), 0.10, 0.08, 0.38, sides=10, tilt_x_deg=18.0)
    add_box_to_bmesh(bm_gwood, (0.0, 0.28, 0.72), (0.38, 0.24, 0.34))
    add_true_quartz_crystal(bm_gglow, (0.0, 0.30, 0.88), 0.08, 0.34, -18.0, 5.0, 15.0, sides=6, seed=1830)
    add_true_quartz_crystal(bm_gglow, (0.12, 0.28, 0.86), 0.06, 0.26, -22.0, 16.0, 65.0, sides=6, seed=1831)

    for n, bm, m in [("Golem_TitaniumStoneBody", bm_gbody, m_ti), ("Golem_TimberLimbsAndPack", bm_gwood, m_wood), ("Golem_GoldCrownAndRings", bm_ggold, m_gold), ("Golem_CosmicEyeAndCrystals", bm_gglow, m_cyan)]:
        o, me = new_mesh_obj(n, m, bevel_width=0.008, bevel_segments=2)
        finalize_bmesh(bm, me, smooth_faces=True)
    save_export_and_render_survivor("collector_concept_03_indigenous_golem", "Props", "concept_collector_03_indigenous_golem.png", cam_loc=(2.1, -2.3, 1.65), target_loc=(0.0, 0.0, 0.68), lens=50)

# ==============================================================================
# 5. FÁBRICA DE NAVES / ESTALEIRO ESPACIAL (starship_factory / barracks_factory)
# ==============================================================================
def build_sleek_starship_factory_building():
    """
    Constrói o PRÉDIO DA FÁBRICA DE NAVES (Estaleiro Aeroespacial Futurista Elegante)
    com componentes móveis separados para animação contínua no Unity:
    - Plataforma Industrial Escalonada em Ardósia, Titânio Branco-Pérola e Ouro Solar
    - Pórtico Duplo de Montagem (Gantry) com 4 Torres de Sustentação e Passarela Superior
    - `Factory_DynamicAssemblyRing`: Anel Magnético Holográfico Rotativo no centro da baia
    - `Factory_DynamicWelderArm_Left` e `Factory_DynamicWelderArm_Right`: 2 Braços Robóticos
      Articulados com Pontas de Solda a Laser Ciano que se movem soldando a nave!
    - `Factory_DynamicPrototypeShip`: Chassi de Nave em Construção suspenso no berço magnético!
    """
    reset_scene()

    mat_ti = create_sleek_futuristic_mat("MF_Titanium", "hull_clean", noble_tint_rgb=(0.90, 0.93, 0.97), tex_influence=0.40, roughness=0.25, metallic=0.72)
    mat_gold = create_sleek_futuristic_mat("MF_CosmicGold", "gunmetal", noble_tint_rgb=(0.94, 0.74, 0.28), tex_influence=0.32, roughness=0.24, metallic=0.90)
    mat_steel = create_sleek_futuristic_mat("MF_AnodizedSteel", "gunmetal", noble_tint_rgb=(0.22, 0.27, 0.34), tex_influence=0.42, roughness=0.32, metallic=0.82)
    mat_glass = create_sleek_futuristic_mat("MF_SapphireGlass", "canopy_glass", noble_tint_rgb=(0.12, 0.50, 0.82), tex_influence=0.30, roughness=0.10, metallic=0.25)
    mat_cyan = create_sleek_futuristic_mat("MF_LaserCyan", "crystal", noble_tint_rgb=(0.12, 0.94, 1.0), tex_influence=0.30, roughness=0.10, emission_rgb=(0.10, 0.92, 1.0), emission_strength=3.4)
    mat_deck = create_sleek_futuristic_mat("MF_SlateDeck", "slate", noble_tint_rgb=(0.24, 0.28, 0.34), tex_influence=0.48, roughness=0.42, metallic=0.40)

    bm_ti = bmesh.new()
    bm_gold = bmesh.new()
    bm_steel = bmesh.new()
    bm_glass = bmesh.new()
    bm_cyan = bmesh.new()
    bm_deck = bmesh.new()

    # 1. Plataforma Base do Estaleiro + Berço Magnético Central Iluminado
    add_box_to_bmesh(bm_deck,  (0.0, 0.0, 0.07), (3.10, 2.70, 0.14))
    add_box_to_bmesh(bm_steel, (0.0, 0.0, 0.16), (2.76, 2.36, 0.04))
    add_cone_to_bmesh(bm_gold, (0.0, -0.10, 0.18), 0.72, 0.66, 0.05, sides=16)
    add_cone_to_bmesh(bm_cyan, (0.0, -0.10, 0.23), 0.58, 0.54, 0.02, sides=16)

    # 2. Prédio Traseiro da Fábrica (Centro de Engenharia & Forja de Fuselagem em Y = +0.72)
    add_box_to_bmesh(bm_ti,    (0.0, 0.76, 0.78), (2.56, 0.86, 1.24))
    add_box_to_bmesh(bm_glass, (0.0, 0.32, 0.92), (1.84, 0.06, 0.42)) # Vidraça da Sala de Controle olhando para a baia
    add_curved_hull_wreck_plate(bm_ti,   (0.0, 0.76, 1.58), radius=1.42, arc_deg=96, length=0.92, thickness=0.08, yaw_deg=90.0)
    add_curved_hull_wreck_plate(bm_gold, (0.0, 0.76, 1.63), radius=1.44, arc_deg=76, length=0.22, thickness=0.05, yaw_deg=90.0)

    # 2 Reatores / Silos de Plasma nas extremidades do prédio traseiro
    for side in (-1.0, 1.0):
        add_cone_to_bmesh(bm_steel, (side * 1.38, 0.76, 0.18), 0.24, 0.22, 1.18, sides=16)
        add_cone_to_bmesh(bm_gold,  (side * 1.38, 0.76, 1.36), 0.25, 0.10, 0.20, sides=16)
        add_cone_to_bmesh(bm_cyan,  (side * 1.38, 0.76, 0.74), 0.25, 0.25, 0.16, sides=16)

    # 3. Pórtico Gantry Frontal (Colunas + Viga de Ponte Rolante sobre a Baia de Montagem em Y = -0.68)
    for side in (-1.0, 1.0):
        add_box_to_bmesh(bm_steel, (side * 1.24, -0.68, 0.82), (0.20, 0.24, 1.32))
        add_box_to_bmesh(bm_gold,  (side * 1.25, -0.68, 0.82), (0.22, 0.08, 1.22))
        # Vigas longitudinais conectando o prédio traseiro ao pórtico frontal
        add_box_to_bmesh(bm_ti,    (side * 1.24, -0.10, 1.46), (0.22, 1.42, 0.16))
        add_box_to_bmesh(bm_cyan,  (side * 1.14, -0.10, 1.46), (0.03, 1.28, 0.05))
    # Viga Transversal Frontal do Gantry + Letreiro Holográfico da Fábrica
    add_box_to_bmesh(bm_ti,   (0.0, -0.68, 1.54), (2.68, 0.22, 0.18))
    add_box_to_bmesh(bm_gold, (0.0, -0.80, 1.56), (1.12, 0.08, 0.22))
    add_box_to_bmesh(bm_cyan, (0.0, -0.85, 1.56), (0.92, 0.03, 0.10))

    # ==========================================================================
    # 4. SUB-MESHES MÓVEIS SEPARADOS DA FÁBRICA DE NAVES (PARA ANIMAÇÃO VIVA!)
    # ==========================================================================
    # A) `Factory_DynamicAssemblyRing`: Anel de Calibração Rotativo ao redor da nave em construção
    bm_ring = bmesh.new()
    n_r = 24
    r_out, r_in, thick = 0.78, 0.68, 0.08
    for i in range(n_r):
        a0 = (i / float(n_r)) * math.pi * 2.0
        a1 = ((i + 1) / float(n_r)) * math.pi * 2.0
        cx_m = math.cos((a0 + a1) * 0.5) * ((r_out + r_in) * 0.5)
        cz_m = math.sin((a0 + a1) * 0.5) * ((r_out + r_in) * 0.5)
        add_box_to_bmesh(bm_ring, (cx_m, 0.0, cz_m), (0.12, thick, 0.20))

    # B) `Factory_DynamicWelderArm_Left` e `Right`: 2 Braços Robóticos Articulados de Solda a Laser
    bm_arm_l = bmesh.new()
    bm_arm_r = bmesh.new()
    for side, bm_a in ((-1.0, bm_arm_l), (1.0, bm_arm_r)):
        add_box_to_bmesh(bm_a, (0.0, 0.0, 0.22), (0.14, 0.14, 0.44))
        add_box_to_bmesh(bm_a, (-side * 0.24, 0.0, 0.42), (0.48, 0.10, 0.10))
        add_cone_to_bmesh(bm_a, (-side * 0.46, 0.0, 0.34), 0.06, 0.015, 0.18, sides=10, tilt_y_deg=side * 45.0)

    # C) `Factory_DynamicPrototypeShip`: Nave sendo construída/levitando no centro da Fábrica!
    bm_proto = bmesh.new()
    proto_secs = [
        (-0.82, -0.03, 0.02, 0.02, 0.2),
        (-0.56,  0.00, 0.20, 0.14, 0.5),
        (-0.12,  0.03, 0.32, 0.21, 0.7),
        ( 0.36,  0.03, 0.30, 0.20, 0.6),
        ( 0.62,  0.01, 0.20, 0.13, 0.5),
    ]
    add_lofted_fuselage(bm_proto, (0, 0, 0), proto_secs, closed_caps=True)
    for side in (-1.0, 1.0):
        add_swept_aerofoil_wing(bm_proto, (side*0.26, 0.0, 0.0), (side*0.78, 0.24, 0.04), 0.52, 0.24, 0.08, 0.035, winglet_h=0.16)

    for n, bm, m in [
        ("Factory_TitaniumBuilding", bm_ti, mat_ti),
        ("Factory_CosmicGoldTrim", bm_gold, mat_gold),
        ("Factory_AnodizedGantry", bm_steel, mat_steel),
        ("Factory_ControlGlass", bm_glass, mat_glass),
        ("Factory_HoloEmitters", bm_cyan, mat_cyan),
        ("Factory_SlateFoundation", bm_deck, mat_deck),
    ]:
        o, me = new_mesh_obj(n, m, bevel_width=0.012, bevel_segments=2)
        finalize_bmesh(bm, me, smooth_faces=True)

    o_ring, m_ring = new_mesh_obj("Factory_DynamicAssemblyRing", mat_gold, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_ring, m_ring, smooth_faces=True)
    o_ring.location = (0.0, -0.15, 0.78)

    o_al, m_al = new_mesh_obj("Factory_DynamicWelderArm_Left", mat_cyan, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_arm_l, m_al, smooth_faces=True)
    o_al.location = (-0.92, -0.25, 0.42)

    o_ar, m_ar = new_mesh_obj("Factory_DynamicWelderArm_Right", mat_cyan, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_arm_r, m_ar, smooth_faces=True)
    o_ar.location = (0.92, -0.25, 0.42)

    o_pr, m_pr = new_mesh_obj("Factory_DynamicPrototypeShip", mat_ti, bevel_width=0.010, bevel_segments=2)
    finalize_bmesh(bm_proto, m_pr, smooth_faces=True)
    o_pr.location = (0.0, -0.15, 0.76)

    # Salva tanto como `starship_factory` quanto `barracks_factory` na pasta Buildings da Unity!
    save_export_and_render_survivor("starship_factory", "Buildings", "textured_starship_factory.png", cam_loc=(3.9, -4.2, 2.85), target_loc=(0.0, 0.0, 0.85), lens=45)
    import shutil
    shutil.copy2(os.path.join(FBX_ROOT, "Buildings", "starship_factory.fbx"), os.path.join(FBX_ROOT, "Buildings", "barracks_factory.fbx"))

if __name__ == "__main__":
    build_three_collector_concepts_showcase()
    build_sleek_starship_factory_building()
    print("[BLENDER AAA] 3 Conceitos de Coletores e Fabrica de Naves concluidos!")
