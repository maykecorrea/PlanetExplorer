import bpy
import bmesh
import math
import mathutils
import os
import glob
import sys

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS SURVIVOR REBUILD & TEXTURE ENGINE
# Lore & Direcao de Arte:
# - Exilados perseguidos pela raca matriz por traicao; a Nave-Mae explodiu na fuga.
# - Todas as construcoes e a nave sao uma fusao de:
#   1) Tecnologia avancada e destrocos recuperados da Nave-Mae explodida
#      (placas de casco blindadas curvas, aneis de propulsor, reatores de plasma,
#       vigas estruturais retorcidas, cabos de energia e remendos soldados)
#   2) Recursos naturais brutos do planeta onde cairam
#      (rochas esculpidas locais, toras de madeira bruta, cristais de quartzo nativos)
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

TEX_DIR = r"z:\Planet Discover\BlenderSource\Textures"
NEWS_TEX_DIR = r"z:\Planet Discover\BlenderSource\Textures\news"
BLEND_DIR = r"z:\Planet Discover\BlenderSource\Assets"
FBX_ROOT = r"z:\Planet Discover\Game\Assets\Resources\Models"
PREVIEW_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f"

def find_tex(pattern):
    news_matches = glob.glob(os.path.join(NEWS_TEX_DIR, pattern))
    if news_matches:
        return news_matches[0]
    matches = glob.glob(os.path.join(TEX_DIR, pattern))
    return matches[0] if matches else ""

TEX_MAP = {
    # 1. Terreno & Biomas (Macro-Fotograficas de Textures/news!)
    "grass":      find_tex("*Moss_and_grass*"),
    "dirt":       find_tex("*Wet_dirt_road*"),
    "tilled":     find_tex("*Freshly_tilled_volcanic*"),
    "slate":      find_tex("*Natural_layered_dark_blue-gray*"),
    "ore_rock":   find_tex("*Volcanic_rock_with_mineral*"),
    "ice":        find_tex("*Compressed_deep_glacier_ice*"),
    "snow":       find_tex("*Alpine_mountain_snow*"),
    "sand_dunes": find_tex("*Sand_dunes_and_pebbles*"),
    "water":      find_tex("*River_water_flowing*"),

    # 2. Os 7 Componentes da Nave & Destrocos da Nave-Mae (Textures/news!)
    "hull":          find_tex("*Aerospace_titanium_hull*"),
    "nose_burned":   find_tex("*Charred_spacecraft_heat_shield*"),
    "canopy_glass":  find_tex("*Armored_spacecraft_canopy_glass*"),
    "gunmetal":      find_tex("*Military_dropship_armor*"),
    "turbine_soot":  find_tex("*Jet_turbine_exhaust*"),
    "plasma_core":   find_tex("*Plasma_reactor_containment*"),
    "concrete":      find_tex("*Corroded_steel_deck*"),
    "asphalt":       find_tex("*Corroded_steel_deck*"),

    # 3. Construcoes & Natureza (Textures/news!)
    "wood":       find_tex("*Cedar_timber_planks_with_iron*"),
    "roof":       find_tex("*Copper_and_iron_roof_shingles*"),
    "crystal":    find_tex("*Quartz_and_amethyst_crystal*"),
    "bark":       find_tex("*Pine_tree_bark_macro*"),
    "foliage":    find_tex("*Pine_tree_needles_and_cones*"),
    "sandstone":  find_tex("*Terracotta_sandstone*ad27*"),
    "terracotta": find_tex("*Terracotta_sandstone*ad27*"),
    "sky_day":    find_tex("*Vibrant_alien_planet_sky*"),
}

def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)

def add_curved_hull_wreck_plate(bm, center, radius, arc_deg, length, thickness, yaw_deg=0.0, pitch_deg=0.0, roll_deg=0.0, segs=10):
    """
    Cria uma placa curva de blindagem arrancada da Nave-Mae explodida (com espessura real),
    usada como remendo de telhado, parede de abrigo ou escudo improvisado nas construcoes.
    """
    cx, cy, cz = center
    rot = mathutils.Euler((math.radians(pitch_deg), math.radians(roll_deg), math.radians(yaw_deg)), 'XYZ').to_matrix()
    half_arc = math.radians(arc_deg) * 0.5
    hl = length * 0.5
    r_in = radius - thickness * 0.5
    r_out = radius + thickness * 0.5

    def pt(lx, ly, lz):
        v = rot @ mathutils.Vector((lx, ly, lz))
        return (cx + v.x, cy + v.y, cz + v.z)

    in_front, in_back, out_front, out_back = [], [], [], []
    for i in range(segs + 1):
        a = -half_arc + (i / float(segs)) * (half_arc * 2.0)
        ca, sa = math.cos(a), math.sin(a)
        in_front.append(bm.verts.new(pt(sa * r_in, -hl, ca * r_in - radius)))
        in_back.append(bm.verts.new(pt(sa * r_in,  hl, ca * r_in - radius)))
        out_front.append(bm.verts.new(pt(sa * r_out, -hl, ca * r_out - radius)))
        out_back.append(bm.verts.new(pt(sa * r_out,  hl, ca * r_out - radius)))

    for i in range(segs):
        bm.faces.new((out_front[i], out_front[i+1], out_back[i+1], out_back[i]))
        bm.faces.new((in_back[i], in_back[i+1], in_front[i+1], in_front[i]))
        bm.faces.new((in_front[i], out_front[i], out_front[i+1], in_front[i+1]))
        bm.faces.new((out_back[i], in_back[i], in_back[i+1], out_back[i+1]))

    bm.faces.new((in_front[0], in_back[0], out_back[0], out_front[0]))
    bm.faces.new((out_front[-1], out_back[-1], in_back[-1], in_front[-1]))

def create_survivor_textured_mat(
    name,
    tex_key,
    fallback_rgb=(0.5, 0.5, 0.5),
    tex_scale=1.5,
    roughness=0.55,
    metallic=0.0,
    bump_strength=0.35,
    weathering=0.35,
    soot_tint=(0.08, 0.06, 0.05),
    emission_strength=0.0
):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (800, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (450, 0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    coord = nodes.new(type="ShaderNodeTexCoord")
    coord.location = (-950, 100)

    mapping = nodes.new(type="ShaderNodeMapping")
    mapping.location = (-750, 100)
    mapping.inputs["Scale"].default_value = (tex_scale, tex_scale, tex_scale)
    links.new(coord.outputs["Object"], mapping.inputs["Vector"])

    tex_path = TEX_MAP.get(tex_key, "")
    if tex_path and os.path.exists(tex_path):
        img_node = nodes.new(type="ShaderNodeTexImage")
        img_node.location = (-450, 200)
        img_node.image = bpy.data.images.load(tex_path)
        img_node.projection = "BOX"
        img_node.projection_blend = 0.25
        links.new(mapping.outputs["Vector"], img_node.inputs["Vector"])
        base_color_socket = img_node.outputs["Color"]

        if bump_strength > 0:
            bump = nodes.new(type="ShaderNodeBump")
            bump.location = (150, -220)
            bump.inputs["Strength"].default_value = bump_strength
            bump.inputs["Distance"].default_value = 0.03
            links.new(img_node.outputs["Color"], bump.inputs["Height"])
            links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    else:
        rgb_node = nodes.new(type="ShaderNodeRGB")
        rgb_node.outputs[0].default_value = (*srgb_to_linear(fallback_rgb), 1.0)
        base_color_socket = rgb_node.outputs[0]

    if weathering > 0.0:
        ao = nodes.new(type="ShaderNodeAmbientOcclusion")
        ao.location = (-450, -120)
        ao.inputs["Distance"].default_value = 0.55

        grime_noise = nodes.new(type="ShaderNodeTexNoise")
        grime_noise.location = (-450, -320)
        grime_noise.inputs["Scale"].default_value = 4.5
        grime_noise.inputs["Detail"].default_value = 8.0
        grime_noise.inputs["Roughness"].default_value = 0.72
        links.new(coord.outputs["Object"], grime_noise.inputs["Vector"])

        mix_grime = nodes.new(type="ShaderNodeMixRGB")
        mix_grime.location = (120, 180)
        mix_grime.blend_type = "MULTIPLY"
        mix_grime.inputs["Fac"].default_value = weathering
        links.new(base_color_socket, mix_grime.inputs["Color1"])

        ramp = nodes.new(type="ShaderNodeValToRGB")
        ramp.location = (-160, -180)
        ramp.color_ramp.elements[0].position = 0.32
        ramp.color_ramp.elements[0].color = (*srgb_to_linear(soot_tint), 1.0)
        ramp.color_ramp.elements[1].position = 0.82
        ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
        links.new(grime_noise.outputs["Fac"], ramp.inputs["Fac"])

        ao_mult = nodes.new(type="ShaderNodeMixRGB")
        ao_mult.location = (0, 20)
        ao_mult.blend_type = "MULTIPLY"
        ao_mult.inputs["Fac"].default_value = 0.85
        links.new(ao.outputs["Color"], ao_mult.inputs["Color1"])
        links.new(ramp.outputs["Color"], ao_mult.inputs["Color2"])

        links.new(ao_mult.outputs["Color"], mix_grime.inputs["Color2"])
        links.new(mix_grime.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        links.new(base_color_socket, bsdf.inputs["Base Color"])

    if emission_strength > 0.0:
        links.new(base_color_socket, bsdf.inputs["Emission"])
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength

    return mat

def save_export_and_render_survivor(asset_name, category_sub, out_png_name, cam_loc, target_loc, lens=48, add_stage=True):
    blend_path = os.path.join(BLEND_DIR, f"{asset_name}.blend")
    fbx_path = os.path.join(FBX_ROOT, category_sub, f"{asset_name}.fbx")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        object_types={"MESH"},
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True
    )

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.82
    scene.eevee.bloom_intensity = 0.14
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.85
    scene.eevee.use_ssr = True
    scene.eevee.taa_render_samples = 48
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("TexturedSurvivorWorld")
    scene.world = world
    world.use_nodes = True
    wnodes = world.node_tree.nodes
    wlinks = world.node_tree.links
    wnodes.clear()
    w_out = wnodes.new(type="ShaderNodeOutputWorld")
    w_bg = wnodes.new(type="ShaderNodeBackground")
    w_bg.inputs["Strength"].default_value = 0.55
    sky_path = TEX_MAP.get("sky_day", "")
    if sky_path and os.path.exists(sky_path):
        w_env = wnodes.new(type="ShaderNodeTexEnvironment")
        w_env.image = bpy.data.images.load(sky_path)
        wlinks.new(w_env.outputs["Color"], w_bg.inputs["Color"])
    else:
        w_bg.inputs["Color"].default_value = (0.05, 0.07, 0.10, 1.0)
    wlinks.new(w_bg.outputs["Background"], w_out.inputs["Surface"])

    if add_stage:
        mat_stage = create_survivor_textured_mat("StageAsphalt", "asphalt", tex_scale=0.6, roughness=0.75, weathering=0.5)
        bpy.ops.mesh.primitive_cylinder_add(vertices=36, radius=2.55, depth=0.06, location=(0, 0, -0.03))
        st = bpy.context.active_object
        st.data.materials.append(mat_stage)

    bpy.ops.object.light_add(type="SUN", location=(8, -10, 14), rotation=(math.radians(46), math.radians(16), math.radians(34)))
    sun = bpy.context.active_object
    sun.data.energy = 3.8
    sun.data.color = srgb_to_linear((1.0, 0.94, 0.84))
    sun.data.angle = math.radians(2.5)

    bpy.ops.object.light_add(type="SUN", location=(-8, 8, 10), rotation=(math.radians(-42), math.radians(-22), math.radians(-125)))
    fill = bpy.context.active_object
    fill.data.energy = 1.0
    fill.data.color = srgb_to_linear((0.65, 0.80, 1.0))

    bpy.ops.object.empty_add(type="PLAIN_AXES", location=target_loc)
    target = bpy.context.active_object

    bpy.ops.object.camera_add(location=cam_loc)
    cam = bpy.context.active_object
    cam.data.lens = lens
    scene.camera = cam

    track = cam.constraints.new(type="TRACK_TO")
    track.target = target
    track.track_axis = "TRACK_NEGATIVE_Z"
    track.up_axis = "UP_Y"

    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = os.path.join(PREVIEW_DIR, out_png_name)
    bpy.ops.render.render(write_still=True)

# ==============================================================================
# 1. NAVE DOS REFUGIADOS EXILADOS (starship_pad) - 7 COMPONENTES SURVIVOR
# ==============================================================================
def rebuild_starship_with_7_survivor_components():
    """
    A nave de fuga foi remendada com chapas da Nave-Mae explodida e pousada sobre
    uma doca improvisada feita com pedras locais do planeta, toras de escora e
    grelhas metalicas da nave-mae.
    """
    reset_scene()

    mat_fuselage = create_survivor_textured_mat("Mat_Ship_01_Fuselage", "hull", tex_scale=0.8, roughness=0.46, metallic=0.65, bump_strength=0.42, weathering=0.35, soot_tint=(0.10, 0.08, 0.06))
    mat_nose = create_survivor_textured_mat("Mat_Ship_02_NoseRadome", "nose_burned", tex_scale=1.1, roughness=0.55, metallic=0.60, bump_strength=0.45, weathering=0.35, soot_tint=(0.04, 0.03, 0.03))
    mat_canopy = create_survivor_textured_mat("Mat_Ship_03_Canopy", "canopy_glass", tex_scale=1.0, roughness=0.14, metallic=0.30, bump_strength=0.18, weathering=0.20, soot_tint=(0.14, 0.12, 0.06))
    mat_wings = create_survivor_textured_mat("Mat_Ship_04_Wings", "gunmetal", tex_scale=0.75, roughness=0.48, metallic=0.70, bump_strength=0.42, weathering=0.35, soot_tint=(0.12, 0.08, 0.05))
    mat_nacelles = create_survivor_textured_mat("Mat_Ship_05_Nacelles", "turbine_soot", tex_scale=1.0, roughness=0.45, metallic=0.82, bump_strength=0.45, weathering=0.35, soot_tint=(0.05, 0.04, 0.04))
    mat_plasma = create_survivor_textured_mat("Mat_Ship_06_PlasmaCores", "plasma_core", tex_scale=1.0, roughness=0.15, bump_strength=0.15, weathering=0.0, emission_strength=3.4)
    mat_dock = create_survivor_textured_mat("Mat_Ship_07_DockAndGear", "concrete", tex_scale=0.70, roughness=0.62, metallic=0.55, bump_strength=0.48, weathering=0.35, soot_tint=(0.12, 0.08, 0.05))

    bm_fuselage = bmesh.new()
    bm_nose = bmesh.new()
    bm_canopy = bmesh.new()
    bm_wings = bmesh.new()
    bm_nacelles = bmesh.new()
    bm_plasma = bmesh.new()
    bm_dock = bmesh.new()

    # 7. Doca Improvisada: Base de rochas locais do planeta + Placas octogonais da Nave-Mae + Vigas de ancoragem
    for b_idx, (bx, by, rx, ry, rz) in enumerate([
        (-1.12, -0.78, 0.38, 0.32, 0.18),
        ( 1.15, -0.72, 0.36, 0.34, 0.19),
        (-1.18,  0.76, 0.42, 0.35, 0.22),
        ( 1.14,  0.82, 0.40, 0.36, 0.20),
        ( 0.00,  1.18, 0.46, 0.32, 0.18),
    ]):
        add_sculpted_boulder(bm_dock, (bx, by, 0.08), rx, ry, rz, subdiv=1, seed=700 + b_idx)

    add_cone_to_bmesh(bm_dock, (0, 0, 0.0), 1.38, 1.24, 0.14, sides=8, yaw_deg=22.5)
    add_cone_to_bmesh(bm_nacelles, (0, 0, 0.14), 1.16, 1.10, 0.04, sides=8, yaw_deg=22.5)
    # Grelhas de convés recuperadas e cilindros de combustível nas bordas da doca
    for gx in (-0.65, -0.22, 0.22, 0.65):
        add_box_to_bmesh(bm_dock, (gx, -0.98, 0.15), (0.28, 0.24, 0.04))
    add_cone_to_bmesh(bm_wings, (-1.05, -0.15, 0.14), 0.11, 0.11, 0.34, sides=12)
    add_cone_to_bmesh(bm_plasma, (-1.05, -0.15, 0.26), 0.115, 0.115, 0.08, sides=12)

    for lx, ly in ((0.0, -0.62), (-0.42, 0.42), (0.42, 0.42)):
        add_cone_to_bmesh(bm_nacelles, (lx, ly, 0.18), 0.05, 0.035, 0.28, sides=12, tilt_x_deg=8.0)
        add_box_to_bmesh(bm_dock, (lx, ly, 0.20), (0.18, 0.24, 0.045))

    ship_z = 0.58
    # Construimos o casco inteiro continuo (do bico Y=-1.28 ate a popa Y=+0.98) na mesma malha
    # para que o Subdivision Surface deixe a curvatura 100% alinhada e simetrica (ZERO bico torto!),
    # e atribuimos slot de material 0 (Fuselage) para o corpo e slot 1 (NoseRadome) para os aneis do bico!
    full_hull_sections = [
        (-1.28, -0.05, 0.025, 0.020, 0.2), # 0: Ponta do bico 100% reta e centralizada (X=0)
        (-1.08, -0.03, 0.165, 0.110, 0.4), # 1: Meio do bico (Radome)
        (-0.82, -0.01, 0.315, 0.205, 0.5), # 2: Base do bico / Divisa do Radome
        (-0.62,  0.01, 0.385, 0.250, 0.6), # 3: Secao dianteira do cockpit
        (-0.24,  0.04, 0.480, 0.310, 0.7), # 4: Corpo central
        ( 0.28,  0.05, 0.500, 0.330, 0.7), # 5: Compartimento do reator
        ( 0.74,  0.03, 0.420, 0.260, 0.6), # 6: Popa
        ( 0.98,  0.02, 0.300, 0.190, 0.5), # 7: Fechamento traseiro
    ]
    add_lofted_fuselage(bm_fuselage, (0, 0, ship_z), full_hull_sections, closed_caps=True)
    for f in bm_fuselage.faces:
        cy = sum(v.co.y for v in f.verts) / float(len(f.verts))
        f.material_index = 1 if cy < -0.81 else 0

    # Placas de remendo/blindagem soldada ("Salvaged Mothership Armor Patches") + Tubulação externa exposta
    add_curved_hull_wreck_plate(bm_wings, (-0.34, -0.10, ship_z + 0.28), radius=0.52, arc_deg=48, length=0.48, thickness=0.035, yaw_deg=8.0, roll_deg=-32.0)
    add_curved_hull_wreck_plate(bm_wings, ( 0.36,  0.18, ship_z + 0.26), radius=0.54, arc_deg=52, length=0.52, thickness=0.035, yaw_deg=-6.0, roll_deg=35.0)
    # Dutos externos de refrigeração improvisados ligando o reator às turbinas
    for side in (-1.0, 1.0):
        add_box_to_bmesh(bm_nacelles, (side * 0.42, 0.36, ship_z + 0.14), (0.06, 0.62, 0.06), yaw_deg=side * 14.0, pitch_deg=-6.0)

    # 3. Canopy / Para-brisa Blindado com Barras de Reforço Soldadas
    canopy_sections = [
        (-0.84, 0.10, 0.08, 0.04, 0.8),
        (-0.62, 0.20, 0.22, 0.16, 0.9),
        (-0.22, 0.25, 0.25, 0.20, 0.9),
        ( 0.10, 0.21, 0.16, 0.12, 0.9),
        ( 0.24, 0.15, 0.05, 0.03, 0.9),
    ]
    add_lofted_fuselage(bm_canopy, (0, 0, ship_z), canopy_sections, closed_caps=True)
    add_box_to_bmesh(bm_nacelles, (0, -0.52, ship_z + 0.24), (0.44, 0.05, 0.16), pitch_deg=-28.0)
    add_box_to_bmesh(bm_nacelles, (0, -0.18, ship_z + 0.34), (0.50, 0.05, 0.14), pitch_deg=5.0)

    spine_sections = [
        (0.08, 0.28, 0.15, 0.12, 0.8),
        (0.48, 0.30, 0.20, 0.15, 0.8),
        (0.88, 0.23, 0.13, 0.09, 0.8),
    ]
    add_lofted_fuselage(bm_nacelles, (0, 0, ship_z), spine_sections, closed_caps=True)

    # 4. Asas Enflechadas com Remendos Assimétricos + 5. Naceles + 6. Núcleos de Plasma
    for side in (-1.0, 1.0):
        add_swept_aerofoil_wing(
            bm_wings,
            root_pos=(side * 0.38, 0.02, ship_z - 0.02),
            tip_pos=(side * 1.28, 0.40, ship_z + 0.06),
            root_chord=0.86, tip_chord=0.40,
            root_thick=0.13, tip_thick=0.055,
            winglet_h=0.28
        )
        # Chapa de reparo rebitada sobre a asa
        add_box_to_bmesh(bm_dock, (side * 0.82, 0.18, ship_z + 0.06), (0.34, 0.28, 0.035), yaw_deg=side * 22.0)

        add_swept_aerofoil_wing(
            bm_nose,
            root_pos=(side * 0.20, 0.68, ship_z + 0.12),
            tip_pos=(side * 0.54, 0.94, ship_z + 0.46),
            root_chord=0.40, tip_chord=0.18,
            root_thick=0.065, tip_thick=0.03,
            winglet_h=0.02
        )
        nx, ny, nz = side * 0.60, 0.22, ship_z - 0.04
        add_cylindrical_nacelle(bm_nacelles, (nx, ny, nz), length=1.22, r_front=0.17, r_mid=0.21, r_back=0.19, nozzle_inset=0.16)
        add_cone_to_bmesh(bm_plasma, (nx, ny + 0.50, nz), 0.13, 0.04, 0.24, sides=16, tilt_x_deg=-90.0)
        add_cone_to_bmesh(bm_plasma, (nx, ny - 0.58, nz), 0.13, 0.08, 0.06, sides=16, tilt_x_deg=90.0)

    parts = [
        ("Starship_01_MainFuselage", bm_fuselage, mat_fuselage, 0.012, 2, 1, True),
        ("Starship_02_NoseRadome", bm_nose, mat_nose, 0.012, 2, 1, True),
        ("Starship_03_CockpitGlass", bm_canopy, mat_canopy, 0.010, 2, 1, True),
        ("Starship_04_SweptWings", bm_wings, mat_wings, 0.012, 2, 0, True),
        ("Starship_05_EngineNacelles", bm_nacelles, mat_nacelles, 0.012, 2, 0, True),
        ("Starship_06_ThrusterPlasmaCores", bm_plasma, mat_plasma, 0.008, 1, 0, True),
        ("Starship_07_LandingGearAndDock", bm_dock, mat_dock, 0.015, 2, 0, False),
    ]
    for p_name, bm, mat, bw, bseg, sub_l, sm in parts:
        obj, m = new_mesh_obj(p_name, mat, bevel_width=bw, bevel_segments=bseg, subsurf_levels=sub_l)
        if p_name == "Starship_01_MainFuselage":
            obj.data.materials.append(mat_nose)
        finalize_bmesh(bm, m, smooth_faces=sm)

    save_export_and_render_survivor("starship_pad", "Buildings", "textured_starship_pad.png", cam_loc=(3.4, -3.6, 2.3), target_loc=(0.0, 0.05, 0.55), lens=48)

# ==============================================================================
# 2. BASE HUB SURVIVOR (base_hub) - MODULO DE COMANDO DA NAVE-MAE + ROCHAS E TORAS LOCAIS
# ==============================================================================
def rebuild_survivor_base_hub():
    """
    O Comando Central (Base Hub) foi construído ao redor do Módulo de Comando / Cápsula de Fuga
    da Nave-Mãe que caiu no planeta:
    - O domo geodésico da Nave-Mãe está cravado entre formações rochosas locais e escorado por
      toras de madeira nativa e vigas de aço recuperadas dos destroços.
    - Placas curvas de blindagem da Nave-Mãe formam um escudo protetor assimétrico no teto.
    - Um reator auxiliar externo de cristal nativo alimenta a antena de radar improvisada.
    """
    reset_scene()

    mat_hull = create_survivor_textured_mat("MH_SalvagedHull", "hull", tex_scale=0.85, roughness=0.50, metallic=0.55, bump_strength=0.40, weathering=0.70, soot_tint=(0.13, 0.09, 0.07))
    mat_metal = create_survivor_textured_mat("MH_WreckageSteel", "gunmetal", tex_scale=0.90, roughness=0.48, metallic=0.75, bump_strength=0.42, weathering=0.72, soot_tint=(0.08, 0.06, 0.05))
    mat_rock = create_survivor_textured_mat("MH_LocalPlanetRock", "ore_rock", tex_scale=0.75, roughness=0.60, bump_strength=0.45, weathering=0.50)
    mat_wood = create_survivor_textured_mat("MH_LocalTimber", "wood", tex_scale=0.85, roughness=0.62, bump_strength=0.38, weathering=0.55)
    mat_glass = create_survivor_textured_mat("MH_ArmoredVisor", "canopy_glass", tex_scale=1.0, roughness=0.16, metallic=0.28, bump_strength=0.18, weathering=0.25)
    mat_glow = create_survivor_textured_mat("MH_PlasmaAndQuartz", "crystal", tex_scale=0.90, roughness=0.15, bump_strength=0.20, weathering=0.0, emission_strength=3.0)

    bm_hull = bmesh.new()
    bm_metal = bmesh.new()
    bm_rock = bmesh.new()
    bm_wood = bmesh.new()
    bm_glass = bmesh.new()
    bm_glow = bmesh.new()

    # 1. Fundação de Rochas Naturais do Planeta que amorteceram o impacto do Módulo da Nave-Mãe
    rock_ring = [
        (-0.92, -0.52, 0.24, 0.44, 0.38, 0.34, 801),
        ( 0.94, -0.48, 0.22, 0.42, 0.36, 0.32, 802),
        (-0.88,  0.65, 0.32, 0.52, 0.46, 0.48, 803),
        ( 0.86,  0.68, 0.30, 0.50, 0.44, 0.45, 804),
        ( 0.00,  0.98, 0.36, 0.58, 0.42, 0.54, 805),
    ]
    for rx, ry, rz, sx, sy, sz, seed in rock_ring:
        add_sculpted_boulder(bm_rock, (rx, ry, rz), sx, sy, sz, subdiv=2, seed=seed)

    # Cristais de Quartzo Nativos do Planeta brotando das rochas e conectados por cabos ao Hub!
    hub_crystals = [
        (-1.05,  0.45, 0.28, 0.085, 0.52, -18.0, -22.0, 25.0, 811),
        (-1.16,  0.32, 0.24, 0.065, 0.38, -24.0, -15.0, 60.0, 812),
        ( 1.08,  0.42, 0.26, 0.080, 0.48,  16.0,  24.0, 140.0, 813),
        ( 0.96, -0.62, 0.22, 0.065, 0.36,  20.0, -18.0, 210.0, 814),
    ]
    for cx, cy, cz, rad, h, tx, ty, yaw, seed in hub_crystals:
        add_true_quartz_crystal(bm_glow, (cx, cy, cz), rad, h, tx, ty, yaw, sides=6, seed=seed)

    # 2. Anel de Pouso da Cápsula de Comando da Nave-Mãe + Domo Principal
    add_cone_to_bmesh(bm_metal, (0, 0, 0.0), 1.12, 1.04, 0.16, sides=16)
    add_cone_to_bmesh(bm_hull, (0, 0, 0.16), 0.98, 0.94, 0.08, sides=16)

    dome_rings = [(0.24, 0.90), (0.68, 0.86), (1.02, 0.74), (1.28, 0.52), (1.46, 0.24)]
    n_s = 16
    rings = []
    for z_off, rad in dome_rings:
        ring = [bm_hull.verts.new((math.cos((i / float(n_s)) * math.pi * 2.0) * rad, math.sin((i / float(n_s)) * math.pi * 2.0) * rad, z_off)) for i in range(n_s)]
        rings.append(ring)
    for r in range(len(rings) - 1):
        rA, rB = rings[r], rings[r + 1]
        for i in range(n_s):
            ni = (i + 1) % n_s
            bm_hull.faces.new((rA[i], rA[ni], rB[ni], rB[i]))
    bm_hull.faces.new(rings[-1])

    # 3. Placas Curvas de Blindagem da Nave-Mãe Explodida soldadas por cima do Domo como Escudo Térmico Survivor
    add_curved_hull_wreck_plate(bm_metal, (-0.32, 0.18, 1.18), radius=0.92, arc_deg=68, length=0.95, thickness=0.05, yaw_deg=25.0, pitch_deg=18.0, roll_deg=-28.0)
    add_curved_hull_wreck_plate(bm_hull,  ( 0.36, 0.22, 1.14), radius=0.94, arc_deg=62, length=0.88, thickness=0.05, yaw_deg=-20.0, pitch_deg=14.0, roll_deg=32.0)

    # 4. Costelas de Aço da Nave-Mãe + Escoras de Toras de Madeira Nativa do Planeta segurando a estrutura
    for i in range(8):
        ang_deg = i * 45.0 + 22.5
        ang = math.radians(ang_deg)
        add_box_to_bmesh(bm_metal, (math.cos(ang) * 0.88, math.sin(ang) * 0.88, 0.64), (0.11, 0.20, 0.90), yaw_deg=ang_deg + 90.0, pitch_deg=12.0)

    # Toras de madeira bruta amarradas/parafusadas como contrafortes externos e rampa de entrada
    for side in (-1.0, 1.0):
        add_cone_to_bmesh(bm_wood, (side * 1.12, -0.25, 0.0), 0.09, 0.07, 1.05, sides=8, tilt_y_deg=-side * 24.0)
        add_cone_to_bmesh(bm_wood, (side * 0.95,  0.55, 0.0), 0.095, 0.075, 1.12, sides=8, tilt_y_deg=-side * 22.0, tilt_x_deg=-14.0)

    # 5. Airlock Blindado Frontal (-Y) + Passarela de Pranchas de Madeira Local sobre Vigas de Aço
    add_box_to_bmesh(bm_metal, (0, -0.88, 0.44), (0.64, 0.38, 0.60))
    add_box_to_bmesh(bm_glass, (0, -1.06, 0.42), (0.44, 0.06, 0.46))
    for step in range(4):
        sy = -1.12 - step * 0.13
        sz = 0.04 + (3 - step) * 0.04
        add_box_to_bmesh(bm_wood, (0, sy, sz), (0.62, 0.11, 0.045))
    add_box_to_bmesh(bm_metal, (-0.28, -1.28, 0.08), (0.06, 0.52, 0.06), pitch_deg=14.0)
    add_box_to_bmesh(bm_metal, ( 0.28, -1.28, 0.08), (0.06, 0.52, 0.06), pitch_deg=14.0)

    # Janelas laterais com venezianas de blindagem
    for i in (0, 1, 2):
        ang_deg = i * 90.0
        ang = math.radians(ang_deg)
        add_box_to_bmesh(bm_glass, (math.cos(ang) * 0.86, math.sin(ang) * 0.86, 0.64), (0.10, 0.48, 0.26), yaw_deg=ang_deg)

    # 6. Torre de Radar Improvisada com Destroços de Antena da Nave-Mãe + Núcleo Sinalizador
    add_cone_to_bmesh(bm_metal, (0, 0, 1.46), 0.16, 0.06, 0.62, sides=12)
    add_cone_to_bmesh(bm_hull, (0.16, -0.10, 1.82), 0.05, 0.34, 0.16, sides=16, tilt_x_deg=35.0, tilt_y_deg=-20.0)
    add_cone_to_bmesh(bm_glow, (0, 0, 2.08), 0.12, 0.02, 0.26, sides=12)

    obj_h, m_h = new_mesh_obj("BaseHub_SalvagedCommandDome", mat_hull, bevel_width=0.015, bevel_segments=2, subsurf_levels=1)
    finalize_bmesh(bm_hull, m_h, smooth_faces=True)
    obj_m, m_m = new_mesh_obj("BaseHub_MothershipWreckageArmor", mat_metal, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_metal, m_m, smooth_faces=False)
    obj_r, m_r = new_mesh_obj("BaseHub_PlanetRockFoundation", mat_rock, bevel_width=0.0, bevel_segments=1, subsurf_levels=1)
    finalize_bmesh(bm_rock, m_r, smooth_faces=True, auto_smooth_deg=60)
    obj_w, m_w = new_mesh_obj("BaseHub_LocalTimberBracing", mat_wood, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_wood, m_w, smooth_faces=False)
    obj_g, m_g = new_mesh_obj("BaseHub_ArmoredVisorGlass", mat_glass, bevel_width=0.010, bevel_segments=2)
    finalize_bmesh(bm_glass, m_g, smooth_faces=False)
    obj_e, m_e = new_mesh_obj("BaseHub_QuartzAndPlasmaCore", mat_glow, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_glow, m_e, smooth_faces=False)

    save_export_and_render_survivor("base_hub", "Buildings", "textured_base_hub.png", cam_loc=(3.4, -3.8, 2.6), target_loc=(0.0, 0.0, 0.90), lens=48)

# ==============================================================================
# 3. CELEIRO COSMICO SURVIVOR (barn_building) - MADEIRA E PEDRA LOCAL + BLINDAGEM DA NAVE-MAE
# ==============================================================================
def rebuild_survivor_cosmic_barn():
    """
    O Celeiro / Abrigo de Criaturas combina carpintaria rústica com destroços da Nave-Mãe:
    - Fundação de pedras esculpidas locais + paredes de tábuas de madeira nativa e vigas aparentes.
    - O telhado Gambrel é remendado com grandes placas curvas de blindagem arrancadas da Nave-Mãe explodida!
    - Uma unidade de contenção/climatização de cápsula criogênica da Nave-Mãe está acoplada na lateral,
      junto com cristais nativos que aquecem o abrigo.
    """
    reset_scene()

    mat_wood = create_survivor_textured_mat("MB_Wood", "wood", tex_scale=0.75, roughness=0.58, bump_strength=0.38, weathering=0.58)
    mat_roof = create_survivor_textured_mat("MB_Roof", "roof", tex_scale=0.80, roughness=0.50, metallic=0.35, bump_strength=0.40, weathering=0.58)
    mat_metal = create_survivor_textured_mat("MB_WreckSteel", "gunmetal", tex_scale=0.85, roughness=0.45, metallic=0.75, bump_strength=0.38, weathering=0.68)
    mat_hull = create_survivor_textured_mat("MB_MothershipPlate", "hull", tex_scale=0.85, roughness=0.48, metallic=0.58, bump_strength=0.40, weathering=0.72, soot_tint=(0.14, 0.09, 0.06))
    mat_rock = create_survivor_textured_mat("MB_LocalStone", "slate", tex_scale=0.80, roughness=0.62, bump_strength=0.44, weathering=0.50)
    mat_glow = create_survivor_textured_mat("MB_Glow", "crystal", tex_scale=0.8, roughness=0.20, weathering=0.0, emission_strength=2.6)

    bm_wood = bmesh.new()
    bm_roof = bmesh.new()
    bm_metal = bmesh.new()
    bm_hull = bmesh.new()
    bm_rock = bmesh.new()
    bm_glow = bmesh.new()

    from generate_env_01_base_map import build_detailed_cosmic_barn
    build_detailed_cosmic_barn(bm_wood, bm_roof, bm_metal, bm_glow, (0.0, 0.0, 0.0))

    # 1. Mureta e Matacões de Pedra Natural do Planeta ao redor da fundação do Celeiro
    barn_rocks = [
        (-0.92, -0.82, 0.14, 0.28, 0.24, 0.20, 901),
        ( 0.92, -0.82, 0.14, 0.28, 0.24, 0.20, 902),
        (-0.95,  0.25, 0.18, 0.34, 0.30, 0.26, 903),
        (-0.92,  0.78, 0.20, 0.38, 0.32, 0.28, 904),
        ( 1.28,  0.68, 0.16, 0.30, 0.28, 0.22, 905),
    ]
    for rx, ry, rz, sx, sy, sz, seed in barn_rocks:
        add_sculpted_boulder(bm_rock, (rx, ry, rz), sx, sy, sz, subdiv=1, seed=seed)

    # 2. Placas Curvas de Blindagem da Nave-Mãe Explodida Aparafusadas BEM VISÍVEIS sobre o Telhado Gambrel e Alpendre
    add_curved_hull_wreck_plate(bm_hull, (-0.58, -0.22, 1.56), radius=1.08, arc_deg=54, length=1.18, thickness=0.075, yaw_deg=3.0, roll_deg=-36.0)
    add_curved_hull_wreck_plate(bm_hull, ( 0.56,  0.18, 1.58), radius=1.08, arc_deg=52, length=1.12, thickness=0.075, yaw_deg=-4.0, roll_deg=36.0)
    # Placa curva da Nave-Mãe cobrindo parte do toldo do alpendre lateral (+X) como telha blindada improvisada
    add_curved_hull_wreck_plate(bm_hull, ( 1.06, -0.10, 0.85), radius=0.85, arc_deg=48, length=1.16, thickness=0.055, yaw_deg=0.0, roll_deg=12.0)
    # Vigas de contenção com faixas de alerta prendendo as placas da Nave-Mãe sobre o telhado
    add_box_to_bmesh(bm_metal, (-0.52, -0.22, 1.58), (0.56, 0.10, 0.08), roll_deg if False else 0.0, pitch_deg=0.0)
    add_box_to_bmesh(bm_metal, ( 0.52,  0.18, 1.60), (0.56, 0.10, 0.08), 0.0, pitch_deg=0.0)
    # Chapa de blindagem da Nave-Mãe reforçando a parede frontal (-Y) e lateral (-X)
    add_box_to_bmesh(bm_hull, (-0.58, -0.78, 0.62), (0.42, 0.08, 0.54), yaw_deg=2.0)
    add_box_to_bmesh(bm_hull, (-0.80, -0.15, 0.54), (0.08, 0.92, 0.64), pitch_deg=2.0)

    # 3. Cilindro de Reator Criogênico / Silo da Nave-Mãe adaptado na Esquina Frontal Esquerda (-X, -Y) BEM VISÍVEL + Cristais Nativos
    add_cone_to_bmesh(bm_metal, (-1.06, -0.38, 0.08), 0.24, 0.24, 0.96, sides=16)
    add_cone_to_bmesh(bm_hull,  (-1.06, -0.38, 1.04), 0.26, 0.12, 0.20, sides=16)
    add_cone_to_bmesh(bm_glow,  (-1.06, -0.38, 0.52), 0.255, 0.255, 0.18, sides=16)
    # Cristais de quartzo nativos ao pé do silo e junto das rochas frontais
    add_true_quartz_crystal(bm_glow, (-1.14, -0.72, 0.12), 0.075, 0.46, -16.0, -22.0, 40.0, sides=6, seed=911)
    add_true_quartz_crystal(bm_glow, (-0.98, -0.86, 0.10), 0.060, 0.34, -22.0, -14.0, 85.0, sides=6, seed=912)
    add_true_quartz_crystal(bm_glow, ( 1.38, -0.68, 0.10), 0.065, 0.38,  18.0,  22.0, 125.0, sides=6, seed=913)

    obj_w, m_w = new_mesh_obj("Barn_WoodWalls", mat_wood, bevel_width=0.018, bevel_segments=2)
    finalize_bmesh(bm_wood, m_w, smooth_faces=False)
    obj_r, m_r = new_mesh_obj("Barn_GambrelRoof", mat_roof, bevel_width=0.022, bevel_segments=2)
    finalize_bmesh(bm_roof, m_r, smooth_faces=False)
    obj_m, m_m = new_mesh_obj("Barn_TimberFrameAndHoist", mat_metal, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_metal, m_m, smooth_faces=False)
    obj_h, m_h = new_mesh_obj("Barn_MothershipHullPatches", mat_hull, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_hull, m_h, smooth_faces=True)
    obj_rk, m_rk = new_mesh_obj("Barn_LocalStoneFoundation", mat_rock, bevel_width=0.0, bevel_segments=1, subsurf_levels=1)
    finalize_bmesh(bm_rock, m_rk, smooth_faces=True, auto_smooth_deg=60)
    obj_g, m_g = new_mesh_obj("Barn_HoloTrimAndCrystals", mat_glow, bevel_width=0.010, bevel_segments=2)
    finalize_bmesh(bm_glow, m_g, smooth_faces=False)

    save_export_and_render_survivor("barn_building", "Buildings", "textured_barn_building.png", cam_loc=(3.6, -3.9, 2.55), target_loc=(0.10, 0.0, 0.85), lens=48)

# ==============================================================================
# 4. MINA PLANETARIA SURVIVOR (planetary_mine) - MONTANHA ARREDONDADA + DESTROÇOS DA NAVE-MAE
# ==============================================================================
def rebuild_survivor_planetary_mine():
    """
    A Mina Planetária une a montanha arredondada natural e o escoramento de madeira com
    peças pesadas recuperadas da Nave-Mãe explodida:
    - Um arco de antepara blindada / anel de propulsor da Nave-Mãe reforça a boca do túnel de pedra.
    - Placas curvas de casco da Nave-Mãe cobrem o gerador de extração lateral.
    - O vagão cavo na frente está carregado de rochas brutas e 9 cristais de quartzo multi-facetados.
    """
    reset_scene()

    mm_slate = create_survivor_textured_mat("MM_Slate", "ore_rock", tex_scale=0.65, roughness=0.55, bump_strength=0.48, weathering=0.50)
    mm_wood = create_survivor_textured_mat("MM_Wood", "wood", tex_scale=0.85, roughness=0.62, bump_strength=0.38, weathering=0.58)
    mm_metal = create_survivor_textured_mat("MM_Metal", "gunmetal", tex_scale=0.90, roughness=0.45, metallic=0.75, bump_strength=0.38, weathering=0.68)
    mm_hull = create_survivor_textured_mat("MM_MothershipWreck", "hull", tex_scale=0.85, roughness=0.48, metallic=0.58, bump_strength=0.40, weathering=0.72, soot_tint=(0.14, 0.09, 0.06))
    mm_crys = create_survivor_textured_mat("MM_Crys", "crystal", tex_scale=0.90, roughness=0.15, bump_strength=0.20, weathering=0.0, emission_strength=2.8)
    mm_cave = create_survivor_textured_mat("MM_Cave", "asphalt", tex_scale=1.0, roughness=0.90, weathering=0.90, soot_tint=(0.02, 0.02, 0.02))

    bm_slate = bmesh.new()
    bm_wood = bmesh.new()
    bm_metal = bmesh.new()
    bm_hull = bmesh.new()
    bm_crys = bmesh.new()
    bm_cave = bmesh.new()

    # 1. Montanha Arredondada Orgânica com Contrafortes e Pedras Esculpidas
    add_organic_rounded_mine_mountain(bm_slate, center=(0.0, 0.22, 0.0))

    # 2. Escuridão da Galeria + Arco de Cantaria de Pedra + Anel de Antepara da Nave-Mãe Explodida
    add_cone_to_bmesh(bm_cave, (0.0, -0.38, 0.36), 0.42, 0.36, 0.20, sides=16, tilt_x_deg=90.0)
    for a_i in range(9):
        ang = math.radians(-80.0 + a_i * 20.0)
        ax = math.sin(ang) * 0.48
        az = 0.38 + math.cos(ang) * 0.44
        is_keystone = (a_i == 4)
        stone_sz = (0.16, 0.22, 0.18) if is_keystone else (0.14, 0.18, 0.14)
        add_box_to_bmesh(bm_slate, (ax, -0.52, az), stone_sz, yaw_deg=90.0, pitch_deg=-80.0 + a_i * 20.0)

    # Placa Curva de Blindagem de Antepara da Nave-Mãe soldada sobre o arco do túnel e flanco da montanha!
    add_curved_hull_wreck_plate(bm_hull, (0.0, -0.58, 0.92), radius=0.62, arc_deg=110, length=0.32, thickness=0.055, yaw_deg=0.0, pitch_deg=0.0, roll_deg=0.0)
    add_curved_hull_wreck_plate(bm_hull, (0.68, 0.05, 0.92), radius=0.75, arc_deg=55, length=0.68, thickness=0.045, yaw_deg=-25.0, pitch_deg=12.0, roll_deg=42.0)

    # 3 Pórticos de Madeira Nativa Chanfrados + Escoras
    for p_idx, py_off in enumerate((-0.62, -0.50, -0.38)):
        sc = 1.0 - p_idx * 0.08
        pw = 0.45 * sc
        ph = 0.80 * sc
        add_box_to_bmesh(bm_wood, (-pw, py_off, ph * 0.5), (0.13 * sc, 0.13 * sc, ph), pitch_deg=2.0)
        add_box_to_bmesh(bm_wood, ( pw, py_off, ph * 0.5), (0.13 * sc, 0.13 * sc, ph), pitch_deg=2.0)
        add_box_to_bmesh(bm_wood, (0.0, py_off, ph + 0.04), (pw * 2.38, 0.16 * sc, 0.13 * sc))
        add_box_to_bmesh(bm_wood, (-pw + 0.12 * sc, py_off, ph - 0.08 * sc), (0.08 * sc, 0.10 * sc, 0.26 * sc), yaw_deg=90.0, pitch_deg=45.0)
        add_box_to_bmesh(bm_wood, ( pw - 0.12 * sc, py_off, ph - 0.08 * sc), (0.08 * sc, 0.10 * sc, 0.26 * sc), yaw_deg=90.0, pitch_deg=-45.0)

    add_box_to_bmesh(bm_metal, (-0.45, -0.62, 0.78), (0.15, 0.15, 0.08))
    add_box_to_bmesh(bm_metal, ( 0.45, -0.62, 0.78), (0.15, 0.15, 0.08))
    add_box_to_bmesh(bm_hull,  ( 0.00, -0.72, 0.86), (0.54, 0.07, 0.15))

    for side in (-1.0, 1.0):
        lx = side * 0.57
        add_box_to_bmesh(bm_metal, (lx, -0.66, 0.66), (0.12, 0.06, 0.05))
        add_cone_to_bmesh(bm_crys, (lx, -0.68, 0.52), 0.055, 0.04, 0.13, sides=8)
        add_cone_to_bmesh(bm_metal, (lx, -0.68, 0.64), 0.075, 0.02, 0.05, sides=8)

    # Turbina / Exaustor recuperado da Nave-Mãe usado como Ventilação da Mina (+X) + Guindaste de Madeira (-X)
    add_cone_to_bmesh(bm_metal, (0.86, -0.22, 0.0), 0.18, 0.15, 0.68, sides=16)
    add_cone_to_bmesh(bm_hull,  (0.86, -0.22, 0.68), 0.20, 0.20, 0.08, sides=16)
    add_cone_to_bmesh(bm_metal, (0.86, -0.22, 0.76), 0.14, 0.14, 0.36, sides=16)
    add_cone_to_bmesh(bm_hull,  (0.86, -0.22, 1.12), 0.21, 0.05, 0.14, sides=16)

    add_box_to_bmesh(bm_wood, (-0.72, -0.58, 0.55), (0.11, 0.11, 1.10))
    add_box_to_bmesh(bm_wood, (-0.56, -0.76, 1.02), (0.38, 0.48, 0.09), yaw_deg=25.0)
    add_cone_to_bmesh(bm_metal, (-0.44, -0.92, 0.94), 0.09, 0.09, 0.04, sides=14, tilt_y_deg=90.0)

    # Trilhos + Vagão Cavo Detalhado Carregado de Minério e 9 Cristais de Quartzo
    for i in range(8):
        ty = -0.44 - i * 0.14
        add_box_to_bmesh(bm_wood, (0.0, ty, 0.02), (0.62, 0.075, 0.035))
        add_box_to_bmesh(bm_metal, (-0.19, ty, 0.045), (0.06, 0.05, 0.02))
        add_box_to_bmesh(bm_metal, ( 0.19, ty, 0.045), (0.06, 0.05, 0.02))
    add_box_to_bmesh(bm_metal, (-0.19, -0.92, 0.06), (0.045, 1.12, 0.045))
    add_box_to_bmesh(bm_metal, ( 0.19, -0.92, 0.06), (0.045, 1.12, 0.045))

    build_hollow_detailed_minecart(bm_metal, bm_wood, bm_slate, bm_crys, (0.0, -1.06, 0.06))

    mountain_crystals = [
        ( 0.72, -0.58, 0.24, 0.09, 0.48,  22.0,  26.0,  30.0, 301),
        ( 0.84, -0.50, 0.20, 0.07, 0.34,  32.0,  34.0,  65.0, 302),
        ( 0.62, -0.66, 0.18, 0.06, 0.28,  16.0,  18.0,  10.0, 303),
        (-0.62, -0.25, 0.82, 0.085, 0.46, -22.0, -28.0, 120.0, 304),
        (-0.74, -0.15, 0.72, 0.065, 0.34, -28.0, -22.0, 155.0, 305),
        ( 0.48, -0.18, 1.05, 0.085, 0.46,  14.0,  26.0, 210.0, 306),
        ( 0.58, -0.10, 0.96, 0.065, 0.32,  20.0,  32.0, 245.0, 307),
    ]
    for cx_m, cy_m, cz_m, rad, h, tx, ty, yaw, seed in mountain_crystals:
        add_true_quartz_crystal(bm_crys, (cx_m, cy_m, cz_m), rad, h, tx, ty, yaw, sides=6, seed=seed)

    obj_s, m_s = new_mesh_obj("Mine_RoundedMountain", mm_slate, bevel_width=0.0, bevel_segments=1, subsurf_levels=1)
    finalize_bmesh(bm_slate, m_s, smooth_faces=True, auto_smooth_deg=65)
    obj_c, m_c = new_mesh_obj("Mine_CaveShadow", mm_cave, bevel_width=0.0, bevel_segments=1)
    finalize_bmesh(bm_cave, m_c, smooth_faces=True)
    obj_w, m_w = new_mesh_obj("Mine_TimberFraming", mm_wood, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_wood, m_w, smooth_faces=False)
    obj_m, m_m = new_mesh_obj("Mine_CartRailsAndPipes", mm_metal, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_metal, m_m, smooth_faces=True, auto_smooth_deg=38)
    obj_h, m_h = new_mesh_obj("Mine_MothershipBulkheadSalvage", mm_hull, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_hull, m_h, smooth_faces=True)
    obj_g, m_g = new_mesh_obj("Mine_QuartzCrystals", mm_crys, bevel_width=0.008, bevel_segments=2)
    finalize_bmesh(bm_crys, m_g, smooth_faces=False)

    save_export_and_render_survivor("planetary_mine", "Buildings", "textured_planetary_mine.png", cam_loc=(3.25, -3.75, 2.35), target_loc=(0.0, -0.15, 0.65), lens=48)

def apply_existing_materials_and_render(blend_filename, out_png_name, mat_specs, cam_loc, target_loc, lens=48, add_stage=True):
    blend_path = os.path.join(BLEND_DIR, blend_filename)
    bpy.ops.wm.open_mainfile(filepath=blend_path)
    for obj_name, kwargs in mat_specs.items():
        obj = bpy.data.objects.get(obj_name)
        if obj and obj.type == "MESH":
            mat = create_survivor_textured_mat(**kwargs)
            obj.data.materials.clear()
            obj.data.materials.append(mat)
    asset_name = os.path.splitext(blend_filename)[0]
    cat = "Environments" if "Terrain" in asset_name else "Props"
    save_export_and_render_survivor(asset_name, cat, out_png_name, cam_loc, target_loc, lens=lens, add_stage=add_stage)

if __name__ == "__main__":
    # 1. Nave Espacial Survivor (7 Componentes com as 7 Novas Texturas Macro Dedicadas!)
    rebuild_starship_with_7_survivor_components()

    # 2. Base Hub Survivor
    rebuild_survivor_base_hub()

    # 3. Celeiro Cosmico Survivor
    rebuild_survivor_cosmic_barn()

    # 4. Mina Planetaria Survivor
    rebuild_survivor_planetary_mine()

    # 5. CrystalCluster com a Nova Textura Geologica Macro de Quartzo e Ametista
    apply_existing_materials_and_render(
        "CrystalCluster.blend",
        "textured_CrystalCluster.png",
        {
            "Crystal_SculptedRockMatrix": dict(name="MC_Rock", tex_key="slate", tex_scale=0.85, roughness=0.58, bump_strength=0.45, weathering=0.30),
            "Crystal_PrimaryQuartzSpire": dict(name="MC_Crys1", tex_key="crystal", tex_scale=0.75, roughness=0.12, bump_strength=0.28, weathering=0.0, emission_strength=2.2),
            "Crystal_SecondaryDruseShards": dict(name="MC_Crys2", tex_key="crystal", tex_scale=1.10, roughness=0.16, bump_strength=0.30, weathering=0.0, emission_strength=1.5),
        },
        cam_loc=(3.2, -3.5, 2.25),
        target_loc=(0.0, 0.0, 0.78),
        lens=46,
        add_stage=True
    )

    # 6. Arvore Individual + Mapa Mundo 4X Maior (68m x 68m) com todas as Novas Texturas Macro!
    from rebuild_tree_and_4x_world_map import (
        rebuild_and_render_individual_tree,
        rebuild_4x_world_base_map_with_natural_borders,
    )
    rebuild_and_render_individual_tree()
    rebuild_4x_world_base_map_with_natural_borders()

    print("[BLENDER AAA] Todos os 7 Assets + Mapa Mundo 4X atualizados com as 21 Novas Texturas Macro de Textures/news!")
