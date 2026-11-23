import json
import math
import os
import random
import bpy
import bmesh
from mathutils import Vector, Matrix

# ==============================================================================
# PLANET DISCOVER — MAPA BASE 3D COMPLETO v2 AAA DA 1ª FASE (TERRA NOVA — COLÔNIA DE ANU)
# Direção de Arte: Astro-Arqueologia Soberana de ANU (Reciclagem Futurista AAA)
# Sincronizado milimetricamente com GameSession.cs & PlanetSurfaceRenderer.cs:
#   TileScale = 1.60m | HeightStep = 0.45m | Base Plateau Y = 0.45m
# Conversão exata Unity (ux, uy, uz) -> Blender (bx=-ux, by=-uz, bz=uy)
#   para exportação FBX padrão (-Z Forward, Y Up) -> Unity Left-Handed Y-Up!
# ==============================================================================

PROJECT_ROOT = r"d:\Planet Discover"
PBR_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Textures", "PBR")
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Assets", "stage01_terra_nova_base_map.blend")
FBX_OUT = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Environment", "stage01_terra_nova_base_map.fbx")
PREVIEW_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Renders", "Stage01BaseMap")
MANIFEST_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Assets", "stage01_terra_nova_sockets_manifest.json")

os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
os.makedirs(os.path.dirname(FBX_OUT), exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)

BASE_Y = 0.45  # Height = 1 * 0.45m em PlanetSurfaceRenderer.cs


def u2b(ux, uy, uz):
    """Converte coordenada Unity (ux, uy, uz) para Blender (bx, by, bz)."""
    return Vector((-ux, -uz, uy))


def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 0.0 if x < edge0 else 1.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def hash2(ix, iz):
    n = (ix * 374761393 + iz * 668265263 + 1442695041) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    n ^= (n >> 16)
    return n / 4294967296.0


def value_noise(x, z):
    ix = math.floor(x)
    iz = math.floor(z)
    fx = x - ix
    fz = z - iz
    ux = fx * fx * (3.0 - 2.0 * fx)
    uz = fz * fz * (3.0 - 2.0 * fz)
    n00 = hash2(ix, iz)
    n10 = hash2(ix + 1, iz)
    n01 = hash2(ix, iz + 1)
    n11 = hash2(ix + 1, iz + 1)
    a = n00 + (n10 - n00) * ux
    b = n01 + (n11 - n01) * ux
    return a + (b - a) * uz


def fbm(x, z, octaves=4):
    val = 0.0
    amp = 0.5
    freq = 1.0
    for _ in range(octaves):
        val += amp * value_noise(x * freq, z * freq)
        freq *= 2.05
        amp *= 0.5
    return val


# ==============================================================================
# SOCKETS OFICIAIS DA 1ª FASE (100% SEM SOBREPOSIÇÃO, ALINHADOS A GameSession.cs)
# ==============================================================================

BUILDING_SOCKETS = [
    # (name, ux, uz, shape, rx, rz, kind)
    ("Socket_BaseHub_HQ", 15.20, -2.40, "oct", 3.55, 3.55, "hq"),
    ("Socket_Hangar_Orbital", 0.80, 20.00, "rect", 3.90, 3.30, "hangar"),
    ("Socket_StarshipPad", 17.60, 13.60, "rect", 3.95, 3.10, "pad"),
    ("Socket_PlanetaryMine", -18.40, 16.80, "oct", 3.70, 3.70, "mine"),
    ("Socket_Biodome_Barn", -18.40, -15.20, "oct", 3.55, 3.55, "biodome"),
    ("Socket_ArcanaBastion_Barracks", 0.80, -18.40, "oct", 3.70, 3.70, "bastion"),
    ("Socket_Embassy_Comms", 15.20, -16.80, "oct", 3.45, 3.45, "embassy"),
    ("Socket_Checkpoint_Anu", 10.40, 7.20, "oct", 2.35, 2.35, "checkpoint"),
    ("Socket_Resource_Metals", -8.00, 10.80, "oct", 1.95, 1.95, "metals"),
    ("Socket_Resource_Organics", 6.20, -12.80, "oct", 1.95, 1.95, "organics"),
    ("Socket_CosmicFarm_Center", -1.60, 0.00, "farm", 8.10, 8.10, "farm"),
    ("Socket_Livestock_Pasture", -21.20, -6.60, "pasture", 2.55, 2.20, "pasture"),
]


def river_center_x(uz):
    """Curva orgânica elegante do Riacho Cristalino na borda oeste da colônia."""
    return -30.5 + 3.4 * math.sin(uz * 0.075 + 0.35) - 1.5 * math.cos(uz * 0.042)


def sample_stage01_height(ux, uz):
    """Relevo orgânico circular-anfiteatro (zero parede quadrada artificial) com bacia da colônia plana em BASE_Y."""
    ang = math.atan2(uz, ux)
    rad = math.hypot(ux, uz)

    # Contorno orgânico do vale da colônia (em vez de quadrado seco)
    organic_rim = 30.5 + 3.8 * math.sin(ang * 3.0 + 0.6) + 2.4 * math.cos(ang * 5.0 - 0.8)
    # Garante margem generosa nos 4 cantos onde ficam Mina, Biodomo, Starship Pad e Embaixada
    corner_boost = 4.5 * (abs(math.sin(2.0 * ang)) ** 1.5)
    valley_radius = organic_rim + corner_boost

    outer_t = smoothstep(valley_radius - 3.0, valley_radius + 10.5, rad)
    far_t = smoothstep(valley_radius + 8.0, 62.0, rad)

    micro = (fbm(ux * 0.085 + 11.3, uz * 0.085 - 7.1, 3) - 0.5) * 0.09
    n_macro = fbm(ux * 0.038 + 3.7, uz * 0.038 + 8.2, 4)
    n_ridge = abs(fbm(ux * 0.068 - 5.1, uz * 0.068 + 2.4, 3) - 0.5) * 2.0

    # 3 Passagens panorâmicas naturais esculpidas no anfiteatro:
    pass_north = (1.0 - smoothstep(4.8, 12.0, abs(ux - 0.8))) * smoothstep(22.0, 34.0, uz)
    pass_west = (1.0 - smoothstep(4.2, 10.5, abs(uz - 0.8))) * smoothstep(20.0, 32.0, -ux)
    pass_se = (1.0 - smoothstep(5.5, 13.0, abs(ux - 14.0))) * smoothstep(22.0, 36.0, -uz)
    pass_carve = max(pass_north * 0.90, pass_west * 0.94, pass_se * 0.82)

    raw_cliff = (3.0 + n_macro * 8.2 + n_ridge * 3.2) * outer_t + far_t * 3.8
    # Terraços suaves de basalto alienígena
    terrace = math.floor(raw_cliff / 2.2) * 2.2 + smoothstep(0.18, 0.82, (raw_cliff % 2.2) / 2.2) * 2.2
    cliff_h = (raw_cliff * 0.55 + terrace * 0.45) * (1.0 - pass_carve)

    # Encosta rochosa suave atrás da Mina Planetária (NW)
    mine_back_d = math.hypot(ux - (-25.5), uz - 24.5)
    mine_hill = (1.0 - smoothstep(4.5, 11.5, mine_back_d)) * 2.6

    y = BASE_Y + micro * (1.0 - outer_t) + cliff_h + mine_hill

    # Leito esculpido suavemente do Riacho Cristalino (Oeste)
    rcx = river_center_x(uz)
    river_dist = abs(ux - rcx)
    river_z_mask = 1.0 - smoothstep(44.0, 58.0, abs(uz))
    river_t = (1.0 - smoothstep(2.2, 6.8, river_dist)) * river_z_mask
    if river_t > 0.001:
        river_bed = -0.62 + (n_macro - 0.5) * 0.14
        y = y * (1.0 - river_t) + river_bed * river_t

    # Nivelamento cirúrgico (BASE_Y = 0.45m) nos 12 sockets, fazenda e corredores viários
    flat_mask = 0.0
    dx_f = max(0.0, max(-9.9 - ux, ux - 6.7))
    dz_f = max(0.0, max(-8.3 - uz, uz - 8.3))
    flat_mask = max(flat_mask, 1.0 - smoothstep(0.0, 2.0, math.hypot(dx_f, dz_f)))

    # Corredor principal N-S e E-W
    d_ns = max(abs(ux - 10.4) - 2.4, max(0.0, abs(uz) - 21.5))
    flat_mask = max(flat_mask, 1.0 - smoothstep(0.0, 2.0, max(0.0, d_ns)))
    d_ew = max(abs(uz - 0.8) - 2.2, max(0.0, max(-24.8 - ux, ux - 18.0)))
    flat_mask = max(flat_mask, 1.0 - smoothstep(0.0, 2.0, max(0.0, d_ew)))

    for _, sx, sz, _, rx, rz, _ in BUILDING_SOCKETS:
        nd = math.hypot((ux - sx) / (rx + 1.4), (uz - sz) / (rz + 1.4))
        flat_mask = max(flat_mask, 1.0 - smoothstep(0.76, 1.28, nd))

    y = y * (1.0 - flat_mask) + BASE_Y * flat_mask

    # Leve rebaixo fértil dentro da bacia da fazenda
    if -9.55 <= ux <= 6.35 and -7.95 <= uz <= 7.95:
        y = BASE_Y - 0.015

    return y


# ==============================================================================
# MATERIAIS PBR AAA + SHADER DE BLEND SUAVE PARA O TERRENO (ZERO QUADRO PIXELADO)
# ==============================================================================

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_pbr_material(name, albedo_file, normal_file=None, tint=(1, 1, 1, 1),
                      metallic=0.0, roughness=0.65, emission=None, emission_strength=0.0,
                      uv_scale=(1.0, 1.0), alpha=1.0):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    out.location = (650, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (280, 0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if alpha < 0.999:
        bsdf.inputs["Alpha"].default_value = alpha
        mat.blend_method = "BLEND"
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_coord = nodes.new("ShaderNodeTexCoord")
    tex_coord.location = (-750, 0)
    mapping = nodes.new("ShaderNodeMapping")
    mapping.location = (-550, 0)
    mapping.inputs["Scale"].default_value = (uv_scale[0], uv_scale[1], 1.0)
    links.new(tex_coord.outputs["UV"], mapping.inputs["Vector"])

    albedo_path = os.path.join(PBR_DIR, albedo_file) if albedo_file else None
    if albedo_path and os.path.exists(albedo_path):
        img_node = nodes.new("ShaderNodeTexImage")
        img_node.location = (-300, 180)
        img_node.image = bpy.data.images.load(albedo_path, check_existing=True)
        links.new(mapping.outputs["Vector"], img_node.inputs["Vector"])
        if tint != (1, 1, 1, 1):
            mix = nodes.new("ShaderNodeMixRGB")
            mix.blend_type = "MULTIPLY"
            mix.inputs["Fac"].default_value = 1.0
            mix.inputs["Color2"].default_value = tint
            mix.location = (-10, 180)
            links.new(img_node.outputs["Color"], mix.inputs["Color1"])
            links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])
        else:
            links.new(img_node.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = tint

    normal_path = os.path.join(PBR_DIR, normal_file) if normal_file else None
    if normal_path and os.path.exists(normal_path):
        n_img = nodes.new("ShaderNodeTexImage")
        n_img.location = (-300, -140)
        n_img.image = bpy.data.images.load(normal_path, check_existing=True)
        n_img.image.colorspace_settings.name = "Non-Color"
        links.new(mapping.outputs["Vector"], n_img.inputs["Vector"])
        nmap = nodes.new("ShaderNodeNormalMap")
        nmap.location = (-10, -140)
        nmap.inputs["Strength"].default_value = 0.78
        links.new(n_img.outputs["Color"], nmap.inputs["Color"])
        links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    if emission is not None and emission_strength > 0.0:
        bsdf.inputs["Emission"].default_value = (emission[0], emission[1], emission[2], 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    return mat


def make_blended_terrain_material(name):
    """
    Material PBR com Splat-Blending suave por Vertex Color (R=Rock, G=Sand, B=SovereignPlaza)
    combinando as 4 novas texturas PBR de terreno do Grupo F sem emendas:
      - Base: ground_pbr_02_bioluminescent_meadow.jpg (Musgo Esmeralda & Trevo Bioluminescente)
      - G:    ground_pbr_04_quartz_singing_sand.jpg (Areia de Quartzo Cantante)
      - B:    ground_pbr_01_sovereign_plaza.jpg (Pavimento Soberano da Cidadela de ANU)
      - R:    ground_pbr_03_crystal_vein_bedrock.jpg (Rocha Basáltica com Veios de Cristal Ciano-Ouro)
    """
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    out.location = (1150, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (840, 0)
    bsdf.inputs["Metallic"].default_value = 0.08
    bsdf.inputs["Roughness"].default_value = 0.68
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tc = nodes.new("ShaderNodeTexCoord")
    tc.location = (-1150, 0)
    mp = nodes.new("ShaderNodeMapping")
    mp.location = (-940, 0)
    mp.inputs["Scale"].default_value = (1.0, 1.0, 1.0)
    links.new(tc.outputs["UV"], mp.inputs["Vector"])

    vcol = nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "SplatMask"
    vcol.location = (-740, 460)
    sep = nodes.new("ShaderNodeSeparateRGB")
    sep.location = (-500, 460)
    links.new(vcol.outputs["Color"], sep.inputs["Image"])

    def load_tex(fname, loc, non_color=False):
        n = nodes.new("ShaderNodeTexImage")
        n.location = loc
        p = os.path.join(PBR_DIR, fname)
        if os.path.exists(p):
            n.image = bpy.data.images.load(p, check_existing=True)
            if non_color:
                n.image.colorspace_settings.name = "Non-Color"
        links.new(mp.outputs["Vector"], n.inputs["Vector"])
        return n

    tex_grass = load_tex("ground_pbr_02_bioluminescent_meadow.jpg", (-660, 240))
    tex_sand = load_tex("ground_pbr_04_quartz_singing_sand.jpg", (-660, 0))
    tex_plaza = load_tex("ground_pbr_01_sovereign_plaza.jpg", (-660, -240))
    tex_rock = load_tex("ground_pbr_03_crystal_vein_bedrock.jpg", (-660, -480))

    # Mistura suave de Albedo: Meadow -> Sand (G) -> Sovereign Plaza (B) -> Crystal Bedrock (R)
    mix_gs = nodes.new("ShaderNodeMixRGB")
    mix_gs.location = (-120, 180)
    links.new(sep.outputs["G"], mix_gs.inputs["Fac"])
    links.new(tex_grass.outputs["Color"], mix_gs.inputs["Color1"])
    links.new(tex_sand.outputs["Color"], mix_gs.inputs["Color2"])

    mix_gsp = nodes.new("ShaderNodeMixRGB")
    mix_gsp.location = (160, 140)
    links.new(sep.outputs["B"], mix_gsp.inputs["Fac"])
    links.new(mix_gs.outputs["Color"], mix_gsp.inputs["Color1"])
    links.new(tex_plaza.outputs["Color"], mix_gsp.inputs["Color2"])

    mix_gspr = nodes.new("ShaderNodeMixRGB")
    mix_gspr.location = (440, 120)
    links.new(sep.outputs["R"], mix_gspr.inputs["Fac"])
    links.new(mix_gsp.outputs["Color"], mix_gspr.inputs["Color1"])
    links.new(tex_rock.outputs["Color"], mix_gspr.inputs["Color2"])
    links.new(mix_gspr.outputs["Color"], bsdf.inputs["Base Color"])

    # Normal Map Blend (Meadow -> Plaza (B) -> Bedrock (R))
    n_grass = load_tex("ground_pbr_02_bioluminescent_meadow_normal.png", (-660, -740), True)
    n_plaza = load_tex("ground_pbr_01_sovereign_plaza_normal.png", (-660, -980), True)
    n_rock = load_tex("ground_pbr_03_crystal_vein_bedrock_normal.png", (-660, -1220), True)

    mix_np = nodes.new("ShaderNodeMixRGB")
    mix_np.location = (-80, -820)
    links.new(sep.outputs["B"], mix_np.inputs["Fac"])
    links.new(n_grass.outputs["Color"], mix_np.inputs["Color1"])
    links.new(n_plaza.outputs["Color"], mix_np.inputs["Color2"])

    mix_npr = nodes.new("ShaderNodeMixRGB")
    mix_npr.location = (180, -820)
    links.new(sep.outputs["R"], mix_npr.inputs["Fac"])
    links.new(mix_np.outputs["Color"], mix_npr.inputs["Color1"])
    links.new(n_rock.outputs["Color"], mix_npr.inputs["Color2"])

    nmap = nodes.new("ShaderNodeNormalMap")
    nmap.location = (460, -820)
    nmap.inputs["Strength"].default_value = 0.90
    links.new(mix_npr.outputs["Color"], nmap.inputs["Color"])
    links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def create_all_materials():
    mats = {}
    # Os 4 slots de bioma do terreno usam o shader Splat-Blend 4 camadas no Blender (0 costuras quadradas)
    # e exportam slots nomeados distintos no FBX para o AAAVisualMaterialUpgrader da Unity!
    mats["terrain_blend"] = make_blended_terrain_material("Stage01_Terrain_Grass")
    mats["terrain_rock_slot"] = make_blended_terrain_material("Stage01_Terrain_RockBasalt")
    mats["terrain_sand_slot"] = make_blended_terrain_material("Stage01_Terrain_QuartzSand")
    mats["terrain_plaza_slot"] = make_blended_terrain_material("Stage01_Sovereign_Plaza")

    mats["farm_soil"] = make_pbr_material(
        "Stage01_Terrain_FarmSoil", "ground_irrigated.jpg", "ground_irrigated_normal.png",
        tint=(0.78, 0.66, 0.54, 1.0), metallic=0.0, roughness=0.84
    )
    mats["rock"] = make_pbr_material(
        "Stage01_Rock_Bedrock", "ground_pbr_03_crystal_vein_bedrock.jpg", "ground_pbr_03_crystal_vein_bedrock_normal.png",
        tint=(0.98, 0.99, 1.00, 1.0), metallic=0.16, roughness=0.64
    )
    mats["crystal_vein"] = make_pbr_material(
        "Stage01_Crystal_Vein", "mat_crystal_energy.jpg", "mat_crystal_energy_normal.png",
        tint=(0.18, 0.88, 1.00, 1.0), metallic=0.22, roughness=0.14,
        emission=(0.06, 0.68, 0.88), emission_strength=1.75
    )
    mats["water"] = make_pbr_material(
        "Stage01_Terrain_Water", "ground_pbr_06_liquid_aether_shallows.jpg", "ground_pbr_06_liquid_aether_shallows_normal.png",
        tint=(0.94, 0.99, 1.00, 1.0), metallic=0.08, roughness=0.10,
        emission=(0.04, 0.20, 0.24), emission_strength=0.38, alpha=0.92
    )
    mats["road"] = make_pbr_material(
        "Stage01_Road_Asphalt", "ground_pbr_05_collector_grav_road.jpg", "ground_pbr_05_collector_grav_road_normal.png",
        tint=(0.98, 0.99, 1.00, 1.0), metallic=0.34, roughness=0.42,
        emission=(0.02, 0.14, 0.18), emission_strength=0.28
    )
    mats["pearl_titanium"] = make_pbr_material(
        "Stage01_PearlTitanium_Hull", "mat_titanium_hull.jpg", "mat_titanium_hull_normal.png",
        tint=(0.92, 0.95, 0.99, 1.0), metallic=0.52, roughness=0.26
    )
    mats["obsidian"] = make_pbr_material(
        "Stage01_Obsidian_DarkSteel", "mat_slate_armor.jpg", "mat_slate_armor_normal.png",
        tint=(0.24, 0.28, 0.36, 1.0), metallic=0.76, roughness=0.34
    )
    mats["solar_gold"] = make_pbr_material(
        "Stage01_SolarGold_Trim", "mat_gunmetal_steel.jpg", "mat_gunmetal_steel_normal.png",
        tint=(0.98, 0.78, 0.28, 1.0), metallic=0.92, roughness=0.20,
        emission=(0.24, 0.16, 0.02), emission_strength=0.32
    )
    mats["neon_cyan"] = make_pbr_material(
        "Stage01_NeonCyan_Strip", "mat_crystal_energy.jpg", "mat_crystal_energy_normal.png",
        tint=(0.10, 0.94, 1.00, 1.0), metallic=0.15, roughness=0.10,
        emission=(0.08, 0.90, 1.00), emission_strength=2.4
    )
    mats["amber_beacon"] = make_pbr_material(
        "Stage01_Amber_Beacon", None, None,
        tint=(1.00, 0.64, 0.16, 1.0), metallic=0.15, roughness=0.16,
        emission=(1.00, 0.56, 0.08), emission_strength=2.3
    )
    mats["cedar"] = make_pbr_material(
        "Stage01_Wood_Cedar", "mat_wood_cedar.jpg", "mat_wood_cedar_normal.png",
        tint=(0.88, 0.68, 0.48, 1.0), metallic=0.04, roughness=0.62
    )
    mats["pad_steel"] = make_pbr_material(
        "Stage01_LandingPad_Concrete", "ground_pbr_01_sovereign_plaza.jpg", "ground_pbr_01_sovereign_plaza_normal.png",
        tint=(0.98, 0.99, 1.00, 1.0), metallic=0.36, roughness=0.34
    )
    return mats


# ==============================================================================
# 1. MALHA PRINCIPAL DE TERRENO CONTÍNUO ESCULPIDO (144×144 quads, BLEND SUAVE)
# ==============================================================================

def build_terrain_mesh(col, mats):
    N = 144
    half_size = 64.0
    step = (half_size * 2.0) / N

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    col_layer = bm.loops.layers.color.new("SplatMask")

    grid_verts = [[None] * (N + 1) for _ in range(N + 1)]
    grid_heights = [[0.0] * (N + 1) for _ in range(N + 1)]
    for iz in range(N + 1):
        uz = -half_size + iz * step
        for ix in range(N + 1):
            ux = -half_size + ix * step
            uy = sample_stage01_height(ux, uz)
            grid_heights[iz][ix] = uy
            grid_verts[iz][ix] = bm.verts.new(u2b(ux, uy, uz))

    bm.verts.ensure_lookup_table()
    # 0 = Grass (Bioluminescent Meadow), 1 = FarmSoil, 2 = RockBasalt (Crystal Vein Bedrock),
    # 3 = QuartzSand, 4 = Sovereign Plaza
    mat_list = [
        mats["terrain_blend"],
        mats["farm_soil"],
        mats["terrain_rock_slot"],
        mats["terrain_sand_slot"],
        mats["terrain_plaza_slot"],
    ]

    def vertex_splat(ix, iz):
        ux = -half_size + ix * step
        uz = -half_size + iz * step
        uy = grid_heights[iz][ix]
        # Gradiente suave de inclinação
        ix0, ix1 = max(0, ix - 1), min(N, ix + 1)
        iz0, iz1 = max(0, iz - 1), min(N, iz + 1)
        gx = (grid_heights[iz][ix1] - grid_heights[iz][ix0]) / (step * max(1, ix1 - ix0))
        gz = (grid_heights[iz1][ix] - grid_heights[iz0][ix]) / (step * max(1, iz1 - iz0))
        slope = math.hypot(gx, gz)

        rock_w = max(smoothstep(0.18, 0.45, slope), smoothstep(1.30, 3.2, uy))
        rcx = river_center_x(uz)
        rdist = abs(ux - rcx)
        sand_w = (1.0 - smoothstep(3.4, 7.6, rdist)) * (1.0 - smoothstep(42.0, 56.0, abs(uz))) * (1.0 - smoothstep(0.32, 0.56, uy))

        # Praça Soberana (canal B) ao redor dos sockets arquitetônicos da Cidadela e eixo imperial Leste
        plaza_w = 0.0
        for _, sx, sz, _, rx, rz, kind in BUILDING_SOCKETS:
            if kind in ("farm", "pasture"):
                continue
            nd = math.hypot((ux - sx) / (rx + 2.8), (uz - sz) / (rz + 2.8))
            plaza_w = max(plaza_w, (1.0 - smoothstep(0.82, 1.38, nd)) * 0.92)
        # Pátio Imperial no entorno do Checkpoint, QG e Hangar
        d_citadel_axis = max(abs(ux - 10.4) - 4.4, max(0.0, abs(uz - 1.0) - 20.5))
        plaza_w = max(plaza_w, (1.0 - smoothstep(0.0, 2.8, max(0.0, d_citadel_axis))) * 0.78)
        plaza_w *= (1.0 - min(1.0, rock_w * 1.5))

        return (min(1.0, rock_w), min(1.0, sand_w), min(1.0, plaza_w), 1.0)

    splat_cache = [[vertex_splat(ix, iz) for ix in range(N + 1)] for iz in range(N + 1)]

    for iz in range(N):
        for ix in range(N):
            v00 = grid_verts[iz][ix]
            v10 = grid_verts[iz][ix + 1]
            v11 = grid_verts[iz + 1][ix + 1]
            v01 = grid_verts[iz + 1][ix]
            f = bm.faces.new((v00, v01, v11, v10))
            f.smooth = True

            cx = -half_size + (ix + 0.5) * step
            cz = -half_size + (iz + 0.5) * step
            corner_splats = [
                splat_cache[iz][ix],
                splat_cache[iz + 1][ix],
                splat_cache[iz + 1][ix + 1],
                splat_cache[iz][ix + 1],
            ]
            avg_r = sum(c[0] for c in corner_splats) * 0.25
            avg_g = sum(c[1] for c in corner_splats) * 0.25
            avg_b = sum(c[2] for c in corner_splats) * 0.25

            if -9.6 <= cx <= 6.4 and -8.0 <= cz <= 8.0:
                f.material_index = 1  # FarmSoil
            elif avg_r >= 0.48:
                f.material_index = 2  # RockBasalt (Crystal Vein Bedrock)
            elif avg_g >= 0.42:
                f.material_index = 3  # QuartzSand
            elif avg_b >= 0.46:
                f.material_index = 4  # Sovereign Plaza
            else:
                f.material_index = 0  # Bioluminescent Meadow

            uv_scale = 1.0 / 5.2
            for li, loop in enumerate(f.loops):
                v = loop.vert.co
                loop[uv_layer].uv = (v.x * uv_scale, v.y * uv_scale)
                loop[col_layer] = corner_splats[li]

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Terrain_Stage01_TerraNova_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Terrain_Stage01_TerraNova", mesh)
    for m in mat_list:
        obj.data.materials.append(m)
    col.objects.link(obj)
    return obj


# ==============================================================================
# 2. RIACHO CRISTALINO DE ÉTER LÍQUIDO
# ==============================================================================

def build_crystal_river(col, mats):
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    segs_z = 64
    segs_x = 8
    z_min, z_max = -54.0, 54.0
    water_y = 0.16

    grid = []
    for iz in range(segs_z + 1):
        uz = z_min + (z_max - z_min) * (iz / segs_z)
        rcx = river_center_x(uz)
        row = []
        for ix in range(segs_x + 1):
            t = (ix / segs_x) * 2.0 - 1.0
            ux = rcx + t * 5.8
            row.append(bm.verts.new(u2b(ux, water_y, uz)))
        grid.append(row)

    for iz in range(segs_z):
        for ix in range(segs_x):
            f = bm.faces.new((grid[iz][ix], grid[iz + 1][ix], grid[iz + 1][ix + 1], grid[iz][ix + 1]))
            f.smooth = True
            for loop in f.loops:
                v = loop.vert.co
                loop[uv_layer].uv = (v.x * 0.22, v.y * 0.22)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Water_CrystalRiver_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Water_CrystalRiver", mesh)
    obj.data.materials.append(mats["water"])
    col.objects.link(obj)
    return obj


# ==============================================================================
# HELPERS GEOMÉTRICOS DE PRECISÃO ARQUITETÔNICA
# ==============================================================================

def add_box_uv(bm, uv_layer, center_u, size_u, rot_z_rad=0.0, mat_idx=0, uv_tile=2.5):
    cx, cy, cz = center_u
    sx, sy, sz = size_u
    bcenter = u2b(cx, cy, cz)
    mat_t = Matrix.Translation(bcenter) @ Matrix.Rotation(rot_z_rad, 4, 'Z') @ Matrix.Diagonal((sx, sz, sy, 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat_t)
    vset = set(res["verts"])
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_idx
            for loop in f.loops:
                co = loop.vert.co
                n = f.normal
                if abs(n.z) > 0.6:
                    loop[uv_layer].uv = (co.x / uv_tile, co.y / uv_tile)
                elif abs(n.x) > 0.6:
                    loop[uv_layer].uv = (co.y / uv_tile, co.z / uv_tile)
                else:
                    loop[uv_layer].uv = (co.x / uv_tile, co.z / uv_tile)


def add_prism_uv(bm, uv_layer, center_u, radius_top, radius_bot, height, sides=8,
                 rot_z_rad=0.0, mat_idx=0, uv_tile=2.5):
    cx, cy, cz = center_u
    bcenter = u2b(cx, cy, cz)
    mat_t = Matrix.Translation(bcenter) @ Matrix.Rotation(rot_z_rad, 4, 'Z')
    res = bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=sides,
        radius1=radius_bot, radius2=radius_top, depth=height, matrix=mat_t
    )
    vset = set(res["verts"])
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_idx
            for loop in f.loops:
                co = loop.vert.co
                n = f.normal
                if abs(n.z) > 0.6:
                    loop[uv_layer].uv = (co.x / uv_tile, co.y / uv_tile)
                else:
                    ang = math.atan2(co.y - bcenter.y, co.x - bcenter.x)
                    loop[uv_layer].uv = (ang * max(0.2, radius_top) / uv_tile, co.z / uv_tile)


def add_ring_uv(bm, uv_layer, center_u, r_outer, r_inner, height, sides=24,
                rot_z_rad=0.0, mat_idx=0, uv_tile=2.5):
    cx, cy, cz = center_u
    bc = u2b(cx, cy, cz)
    hz = height * 0.5
    top_out, top_in, bot_out, bot_in = [], [], [], []
    for i in range(sides):
        a = rot_z_rad + (2.0 * math.pi * i) / sides
        ca, sa = math.cos(a), math.sin(a)
        top_out.append(bm.verts.new(Vector((bc.x + ca * r_outer, bc.y + sa * r_outer, bc.z + hz))))
        top_in.append(bm.verts.new(Vector((bc.x + ca * r_inner, bc.y + sa * r_inner, bc.z + hz))))
        bot_out.append(bm.verts.new(Vector((bc.x + ca * r_outer, bc.y + sa * r_outer, bc.z - hz))))
        bot_in.append(bm.verts.new(Vector((bc.x + ca * r_inner, bc.y + sa * r_inner, bc.z - hz))))
    for i in range(sides):
        j = (i + 1) % sides
        for quad in (
            (top_in[i], top_out[i], top_out[j], top_in[j]),
            (bot_out[i], bot_in[i], bot_in[j], bot_out[j]),
            (bot_out[i], bot_out[j], top_out[j], top_out[i]),
            (top_in[i], top_in[j], bot_in[j], bot_in[i]),
        ):
            f = bm.faces.new(quad)
            f.material_index = mat_idx
            for loop in f.loops:
                co = loop.vert.co
                loop[uv_layer].uv = (co.x / uv_tile, co.y / uv_tile)


def add_road_trimmed(bm, uv_layer, p0_u, p1_u, trim0, trim1, width, base_y, idx_road, idx_gold, idx_cyan):
    """Cria segmento de estrada aparado exatamente na borda dos pads/rotatórias com UVs alinhados ao trilho da estrada!"""
    x0, z0 = p0_u
    x1, z1 = p1_u
    dx = x1 - x0
    dz = z1 - z0
    total_len = math.hypot(dx, dz)
    usable = total_len - trim0 - trim1
    if usable < 0.25:
        return
    ux_dir, uz_dir = dx / total_len, dz / total_len
    sx0, sz0 = x0 + ux_dir * trim0, z0 + uz_dir * trim0
    sx1, sz1 = x1 - ux_dir * trim1, z1 - uz_dir * trim1
    mx, mz = (sx0 + sx1) * 0.5, (sz0 + sz1) * 0.5
    ang = math.atan2(-dz, -dx)

    # Pavimento com UVs locais orientados ao longo da via (U = transversal 0..1, V = longitudinal)
    bcenter = u2b(mx, base_y - 0.075, mz)
    mat_t = Matrix.Translation(bcenter) @ Matrix.Rotation(ang, 4, 'Z') @ Matrix.Diagonal((usable, width, 0.20, 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat_t)
    vset = set(res["verts"])
    ca, sa = math.cos(ang), math.sin(ang)
    b_along = Vector((ca, sa, 0.0))
    b_across = Vector((-sa, ca, 0.0))
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = idx_road
            for loop in f.loops:
                rel = loop.vert.co - bcenter
                u_coord = (rel.dot(b_across) / max(0.2, width)) + 0.5
                v_coord = (rel.dot(b_along) / max(0.2, width))
                loop[uv_layer].uv = (u_coord, v_coord)

    # Meio-fio Ouro Solar + faixa de indução Ciano
    nx, nz = -uz_dir, ux_dir
    for s in (-1.0, 1.0):
        off_curb = s * (width * 0.5 + 0.10)
        add_box_uv(bm, uv_layer, (mx + nx * off_curb, base_y - 0.03, mz + nz * off_curb),
                   (usable, 0.16, 0.20), rot_z_rad=ang, mat_idx=idx_gold, uv_tile=2.0)
        off_strip = s * (width * 0.5 - 0.24)
        add_box_uv(bm, uv_layer, (mx + nx * off_strip, base_y + 0.027, mz + nz * off_strip),
                   (usable - 0.12, 0.016, 0.08), rot_z_rad=ang, mat_idx=idx_cyan, uv_tile=2.0)


def add_road_hub(bm, uv_layer, cx, cz, radius, base_y, idx_road, idx_pearl, idx_gold, idx_cyan):
    """Rotatória limpa de junção viária — elimina 100% os meios-fios cruzando sobre o asfalto!"""
    add_prism_uv(bm, uv_layer, (cx, base_y - 0.06, cz), radius * 1.04, radius * 1.12, 0.19,
                 sides=8, rot_z_rad=math.pi / 8.0, mat_idx=idx_road)
    add_prism_uv(bm, uv_layer, (cx, base_y + 0.034, cz), radius * 0.56, radius * 0.60, 0.024,
                 sides=16, mat_idx=idx_pearl)
    add_ring_uv(bm, uv_layer, (cx, base_y + 0.044, cz), radius * 0.64, radius * 0.54, 0.020,
                sides=16, mat_idx=idx_gold)
    add_ring_uv(bm, uv_layer, (cx, base_y + 0.046, cz), radius * 0.40, radius * 0.34, 0.018,
                sides=16, mat_idx=idx_cyan)


# ==============================================================================
# 3. REDE VIÁRIA LIMPA + 12 SOCKETS ARQUITETÔNICOS AAA + FAZENDA + PONTE
# ==============================================================================

def build_sockets_and_roads(col, mats):
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    mat_list = [
        mats["pearl_titanium"], mats["obsidian"], mats["solar_gold"], mats["neon_cyan"],
        mats["road"], mats["pad_steel"], mats["cedar"], mats["amber_beacon"]
    ]
    I_PEARL, I_OBS, I_GOLD, I_CYAN, I_ROAD, I_PAD, I_CEDAR, I_AMBER = range(8)

    # --- A) JUNÇÕES / ROTATÓRIAS VIÁRIAS LIMPAS (ZERO CRUZAMENTO FEIO) ---
    hubs = [
        (10.4, 20.0, 2.0),    # H1: Cruzamento Norte (Hangar)
        (10.4, 13.6, 2.0),    # H2: Cruzamento Starship Pad
        (10.4, 0.8, 1.95),    # H3: Cruzamento Leste da Fazenda
        (10.4, -2.4, 1.95),   # H4: Acesso ao Quartel General HQ
        (10.4, -12.8, 1.85),  # H5: Acesso Fonte Orgânicos
        (10.4, -18.4, 2.0),   # H6: Cruzamento Sul (Bastion / Embassy)
        (-13.2, 0.8, 1.90),   # H7: Cruzamento Oeste da Fazenda (Mina/Metais/Biodomo)
        (-13.2, 10.8, 1.75),  # H8: Entroncamento Mina <-> Metais
    ]
    for hx, hz, hr in hubs:
        add_road_hub(bm, uv_layer, hx, hz, hr, BASE_Y, I_ROAD, I_PEARL, I_GOLD, I_CYAN)

    # --- B) SEGMENTOS VIÁRIOS APARADOS EXATAMENTE NAS BORDAS (ZERO INVASÃO DE PADS OU FAZENDA!) ---
    # Eixo Principal Norte-Sul (X = 10.4) dividido entre rotatórias e Praça do Checkpoint (10.4, 7.2, r=2.35)
    add_road_trimmed(bm, uv_layer, (10.4, 20.0), (10.4, 13.6), 1.85, 1.85, 2.8, BASE_Y, I_ROAD, I_GOLD, I_CYAN)
    add_road_trimmed(bm, uv_layer, (10.4, 13.6), (10.4, 7.2), 1.85, 2.30, 2.8, BASE_Y, I_ROAD, I_GOLD, I_CYAN)
    add_road_trimmed(bm, uv_layer, (10.4, 7.2), (10.4, 0.8), 2.30, 1.80, 2.8, BASE_Y, I_ROAD, I_GOLD, I_CYAN)
    add_road_trimmed(bm, uv_layer, (10.4, 0.8), (10.4, -2.4), 1.80, 1.80, 2.8, BASE_Y, I_ROAD, I_GOLD, I_CYAN)
    add_road_trimmed(bm, uv_layer, (10.4, -2.4), (10.4, -12.8), 1.80, 1.75, 2.8, BASE_Y, I_ROAD, I_GOLD, I_CYAN)
    add_road_trimmed(bm, uv_layer, (10.4, -12.8), (10.4, -18.4), 1.75, 1.85, 2.8, BASE_Y, I_ROAD, I_GOLD, I_CYAN)

    # Ramais Leste/Norte/Sul conectados à borda exata de cada socket
    add_road_trimmed(bm, uv_layer, (10.4, 20.0), (0.8, 20.0), 1.85, 3.85, 2.6, BASE_Y, I_ROAD, I_GOLD, I_CYAN)      # -> Hangar
    add_road_trimmed(bm, uv_layer, (10.4, 13.6), (17.6, 13.6), 1.85, 3.90, 2.6, BASE_Y, I_ROAD, I_GOLD, I_CYAN)     # -> Starship Pad
    add_road_trimmed(bm, uv_layer, (10.4, -2.4), (15.2, -2.4), 1.80, 3.45, 2.6, BASE_Y, I_ROAD, I_GOLD, I_CYAN)     # -> HQ
    add_road_trimmed(bm, uv_layer, (10.4, 0.8), (6.55, 0.8), 1.80, 0.05, 2.6, BASE_Y, I_ROAD, I_GOLD, I_CYAN)       # -> Portão Leste Fazenda
    add_road_trimmed(bm, uv_layer, (10.4, -12.8), (6.2, -12.8), 1.70, 1.90, 2.0, BASE_Y, I_ROAD, I_GOLD, I_CYAN)    # -> Fonte Orgânicos
    add_road_trimmed(bm, uv_layer, (10.4, -18.4), (0.8, -18.4), 1.85, 3.65, 2.5, BASE_Y, I_ROAD, I_GOLD, I_CYAN)    # -> Bastion
    add_road_trimmed(bm, uv_layer, (10.4, -18.4), (15.2, -16.8), 1.85, 3.40, 2.3, BASE_Y, I_ROAD, I_GOLD, I_CYAN)   # -> Embassy

    # Eixo Oeste (Portão Oeste Fazenda -> H7 -> Ponte Cristalina) + Rota dos Coletores (ZERO invasão da Fazenda!)
    add_road_trimmed(bm, uv_layer, (-9.75, 0.8), (-13.2, 0.8), 0.05, 1.75, 2.6, BASE_Y, I_ROAD, I_GOLD, I_CYAN)
    add_road_trimmed(bm, uv_layer, (-13.2, 0.8), (-24.6, 0.8), 1.75, 0.0, 2.6, BASE_Y, I_ROAD, I_GOLD, I_CYAN)
    # Ramal NW (H7 -> H8 -> Metais & Mina) contornando totalmente fora da fazenda!
    add_road_trimmed(bm, uv_layer, (-13.2, 0.8), (-13.2, 10.8), 1.75, 1.65, 2.1, BASE_Y, I_ROAD, I_GOLD, I_CYAN)
    add_road_trimmed(bm, uv_layer, (-13.2, 10.8), (-8.0, 10.8), 1.65, 1.90, 2.0, BASE_Y, I_ROAD, I_GOLD, I_CYAN)    # -> Fonte Metais
    add_road_trimmed(bm, uv_layer, (-13.2, 10.8), (-18.4, 16.8), 1.65, 3.65, 2.2, BASE_Y, I_ROAD, I_GOLD, I_CYAN)   # -> Mina Planetária
    # Ramal SW (H7 -> Biodomo -> Bastion) contornando o Pasto limpo!
    add_road_trimmed(bm, uv_layer, (-13.2, 0.8), (-18.4, -15.2), 1.75, 3.50, 2.1, BASE_Y, I_ROAD, I_GOLD, I_CYAN)   # -> Biodomo
    add_road_trimmed(bm, uv_layer, (-18.4, -15.2), (0.8, -18.4), 3.50, 3.65, 2.0, BASE_Y, I_ROAD, I_GOLD, I_CYAN)   # Biodomo -> Bastion

    # --- C) OS 12 SOCKETS ARQUITETÔNICOS AAA (TITÂNIO-PÉROLA NO TOPO + OURO SOLAR + CIANO!) ---
    for name, sx, sz, shape, rx, rz, kind in BUILDING_SOCKETS:
        if kind == "farm":
            fx0, fx1 = -9.75, 6.55
            fz0, fz1 = -8.15, 8.15
            fw, fd = fx1 - fx0, fz1 - fz0
            fmx, fmz = (fx0 + fx1) * 0.5, (fz0 + fz1) * 0.5

            for fz_edge in (fz0, fz1):
                add_box_uv(bm, uv_layer, (fmx, BASE_Y + 0.06, fz_edge), (fw + 0.45, 0.34, 0.42), 0.0, I_PEARL)
                add_box_uv(bm, uv_layer, (fmx, BASE_Y + 0.25, fz_edge), (fw + 0.30, 0.05, 0.14), 0.0, I_GOLD)
                inner_z = fz_edge + (0.28 if fz_edge == fz0 else -0.28)
                add_box_uv(bm, uv_layer, (fmx, BASE_Y + 0.015, inner_z), (fw - 0.3, 0.05, 0.14), 0.0, I_CYAN)

            for fx_edge in (fx0, fx1):
                add_box_uv(bm, uv_layer, (fx_edge, BASE_Y + 0.06, -4.6), (0.42, 0.34, 7.1), 0.0, I_PEARL)
                add_box_uv(bm, uv_layer, (fx_edge, BASE_Y + 0.25, -4.6), (0.14, 0.05, 7.0), 0.0, I_GOLD)
                add_box_uv(bm, uv_layer, (fx_edge, BASE_Y + 0.06, 5.4), (0.42, 0.34, 5.6), 0.0, I_PEARL)
                add_box_uv(bm, uv_layer, (fx_edge, BASE_Y + 0.25, 5.4), (0.14, 0.05, 5.5), 0.0, I_GOLD)
                for gz in (-1.0, 2.6):
                    add_box_uv(bm, uv_layer, (fx_edge, BASE_Y + 0.56, gz), (0.54, 1.24, 0.54), 0.0, I_OBS)
                    add_box_uv(bm, uv_layer, (fx_edge, BASE_Y + 1.22, gz), (0.62, 0.10, 0.62), 0.0, I_GOLD)
                    add_box_uv(bm, uv_layer, (fx_edge, BASE_Y + 1.38, gz), (0.28, 0.22, 0.28), 0.0, I_CYAN)

            for cx_c in (fx0, fx1):
                for cz_c in (fz0, fz1):
                    add_box_uv(bm, uv_layer, (cx_c, BASE_Y + 0.34, cz_c), (0.72, 0.86, 0.72), 0.0, I_CEDAR)
                    add_box_uv(bm, uv_layer, (cx_c, BASE_Y + 0.80, cz_c), (0.78, 0.10, 0.78), 0.0, I_GOLD)
            continue

        if kind == "pasture":
            # Cercado limpo sem invadir nenhuma estrada nem o Biodomo
            px0, px1 = sx - rx, sx + rx
            pz0, pz1 = sz - rz, sz + rz
            posts = []
            for t in range(5):
                px = px0 + (px1 - px0) * (t / 4.0)
                posts.append((px, pz0))
                posts.append((px, pz1))
            for t in (1, 2):
                pz = pz0 + (pz1 - pz0) * (t / 3.0)
                posts.append((px0, pz))
            for px, pz in posts:
                add_box_uv(bm, uv_layer, (px, BASE_Y + 0.42, pz), (0.22, 0.94, 0.22), 0.0, I_CEDAR)
                add_box_uv(bm, uv_layer, (px, BASE_Y + 0.92, pz), (0.26, 0.08, 0.26), 0.0, I_GOLD)
            add_box_uv(bm, uv_layer, (sx, BASE_Y + 0.62, pz0), (rx * 2.0, 0.10, 0.10), 0.0, I_CEDAR)
            add_box_uv(bm, uv_layer, (sx, BASE_Y + 0.62, pz1), (rx * 2.0, 0.10, 0.10), 0.0, I_CEDAR)
            add_box_uv(bm, uv_layer, (px0, BASE_Y + 0.62, sz), (0.10, 0.10, rz * 2.0), 0.0, I_CEDAR)
            continue

        if shape == "oct":
            r = rx
            # 1) Saia de Obsidiana ancorada abaixo do terreno (topo exato em BASE_Y + 0.005m)
            add_prism_uv(bm, uv_layer, (sx, BASE_Y - 0.25, sz), r * 1.03, r * 1.12, 0.51,
                         sides=8, rot_z_rad=math.pi / 8.0, mat_idx=I_OBS)
            # 2) Laje Nobre Pavimento Soberano de ANU (ground_pbr_01_sovereign_plaza) BEM ACIMA da obsidiana
            add_prism_uv(bm, uv_layer, (sx, BASE_Y + 0.040, sz), r * 0.94, r * 0.98, 0.070,
                         sides=8, rot_z_rad=math.pi / 8.0, mat_idx=I_PAD, uv_tile=3.2)
            # 3) Medalhão interno de Obsidiana contrastante
            add_prism_uv(bm, uv_layer, (sx, BASE_Y + 0.078, sz), r * 0.62, r * 0.64, 0.012,
                         sides=16, mat_idx=I_OBS)
            # 4) Aro heráldico Ouro Solar limpo no topo (BASE_Y + 0.085m)
            add_ring_uv(bm, uv_layer, (sx, BASE_Y + 0.084, sz), r * 0.93, r * 0.85, 0.022,
                        sides=16 if kind == "checkpoint" else 8,
                        rot_z_rad=math.pi / 8.0, mat_idx=I_GOLD)
            # 5) Anel Ciano interno luminoso
            add_ring_uv(bm, uv_layer, (sx, BASE_Y + 0.088, sz), r * 0.66, r * 0.61, 0.018,
                        sides=24, mat_idx=I_CYAN)

            if kind == "checkpoint":
                add_ring_uv(bm, uv_layer, (sx, BASE_Y + 0.092, sz), 0.95, 0.80, 0.020, sides=24, mat_idx=I_GOLD)
                for a_deg in (45, 135, 225, 315):
                    rad_a = math.radians(a_deg)
                    lx = sx + math.cos(rad_a) * (r * 0.88)
                    lz = sz + math.sin(rad_a) * (r * 0.88)
                    add_box_uv(bm, uv_layer, (lx, BASE_Y + 0.38, lz), (0.30, 0.66, 0.30), rad_a, I_OBS)
                    add_box_uv(bm, uv_layer, (lx, BASE_Y + 0.78, lz), (0.20, 0.20, 0.20), rad_a, I_CYAN)
                    add_box_uv(bm, uv_layer, (lx, BASE_Y + 0.92, lz), (0.34, 0.07, 0.34), rad_a, I_GOLD)
            elif kind == "hq":
                for a_deg in (45, 135, 225, 315):
                    rad_a = math.radians(a_deg)
                    lx = sx + math.cos(rad_a) * (r * 0.92)
                    lz = sz + math.sin(rad_a) * (r * 0.92)
                    add_box_uv(bm, uv_layer, (lx, BASE_Y + 0.44, lz), (0.42, 0.84, 0.42), rad_a, I_PEARL)
                    add_box_uv(bm, uv_layer, (lx, BASE_Y + 0.92, lz), (0.28, 0.20, 0.28), rad_a, I_AMBER)
            elif kind == "bastion":
                for a_deg in (35, 145, 215, 325):
                    rad_a = math.radians(a_deg)
                    lx = sx + math.cos(rad_a) * (r * 0.90)
                    lz = sz + math.sin(rad_a) * (r * 0.90)
                    add_box_uv(bm, uv_layer, (lx, BASE_Y + 0.68, lz), (0.40, 1.32, 0.40), rad_a, I_OBS)
                    add_box_uv(bm, uv_layer, (lx, BASE_Y + 1.38, lz), (0.46, 0.10, 0.46), rad_a, I_GOLD)

        elif shape == "rect":
            w, d = rx * 2.0, rz * 2.0
            add_box_uv(bm, uv_layer, (sx, BASE_Y - 0.25, sz), (w + 0.7, 0.51, d + 0.7), 0.0, I_OBS)
            add_box_uv(bm, uv_layer, (sx, BASE_Y + 0.040, sz), (w, 0.070, d), 0.0, I_PEARL)
            add_box_uv(bm, uv_layer, (sx, BASE_Y + 0.078, sz), (w - 1.0, 0.014, d - 1.0), 0.0, I_PAD)
            for z_off in (-rz + 0.14, rz - 0.14):
                add_box_uv(bm, uv_layer, (sx, BASE_Y + 0.086, sz + z_off), (w - 0.1, 0.025, 0.22), 0.0, I_GOLD)
            for x_off in (-rx + 0.14, rx - 0.14):
                add_box_uv(bm, uv_layer, (sx + x_off, BASE_Y + 0.086, sz), (0.22, 0.025, d - 0.1), 0.0, I_GOLD)
            add_ring_uv(bm, uv_layer, (sx, BASE_Y + 0.090, sz), min(rx, rz) * 0.70, min(rx, rz) * 0.62, 0.018,
                        sides=24, mat_idx=I_CYAN)
            for cx_s in (-1.0, 1.0):
                for cz_s in (-1.0, 1.0):
                    bx = sx + cx_s * (rx - 0.32)
                    bz = sz + cz_s * (rz - 0.32)
                    add_box_uv(bm, uv_layer, (bx, BASE_Y + 0.36, bz), (0.42, 0.64, 0.42), 0.0, I_OBS)
                    add_box_uv(bm, uv_layer, (bx, BASE_Y + 0.72, bz), (0.28, 0.16, 0.28), 0.0, I_AMBER)

    # --- D) PONTE CRISTALINA OESTE ---
    bx_mid = river_center_x(0.8)
    bz_mid = 0.8
    bridge_len = 13.8
    bridge_w = 3.6
    add_box_uv(bm, uv_layer, (bx_mid, BASE_Y + 0.04, bz_mid), (bridge_len, 0.26, bridge_w), 0.0, I_CEDAR)
    add_box_uv(bm, uv_layer, (bx_mid, BASE_Y - 0.15, bz_mid), (bridge_len + 0.4, 0.22, bridge_w + 0.36), 0.0, I_OBS)
    for px_off in (-4.4, 0.0, 4.4):
        for pz_off in (-1.6, 1.6):
            add_box_uv(bm, uv_layer, (bx_mid + px_off, BASE_Y - 0.85, bz_mid + pz_off), (0.56, 1.75, 0.56), 0.0, I_PEARL)
    for pz_off in (-1.74, 1.74):
        add_box_uv(bm, uv_layer, (bx_mid, BASE_Y + 0.72, bz_mid + pz_off), (bridge_len, 0.09, 0.11), 0.0, I_GOLD)
        add_box_uv(bm, uv_layer, (bx_mid, BASE_Y + 0.24, bz_mid + pz_off), (bridge_len, 0.15, 0.16), 0.0, I_PEARL)
        for px_off in (-6.4, -3.2, 0.0, 3.2, 6.4):
            add_box_uv(bm, uv_layer, (bx_mid + px_off, BASE_Y + 0.55, bz_mid + pz_off), (0.26, 0.88, 0.26), 0.0, I_OBS)
            add_box_uv(bm, uv_layer, (bx_mid + px_off, BASE_Y + 1.04, bz_mid + pz_off), (0.18, 0.18, 0.18), 0.0, I_CYAN)

    # --- E) 14 FARÓIS SOBERANOS DE ANU ---
    lamp_positions = [
        (8.2, 16.5), (12.6, 16.5), (8.2, 8.8), (12.6, 8.8),
        (8.2, -7.5), (12.6, -7.5), (8.2, -15.5), (12.6, -15.5),
        (-16.2, 2.7), (-16.2, -1.1), (-21.8, 2.7), (-21.8, -1.1),
        (5.6, 18.2), (5.6, -16.6)
    ]
    for lx, lz in lamp_positions:
        ly = sample_stage01_height(lx, lz)
        add_prism_uv(bm, uv_layer, (lx, ly + 0.15, lz), 0.22, 0.32, 0.36, sides=6, mat_idx=I_OBS)
        add_prism_uv(bm, uv_layer, (lx, ly + 1.42, lz), 0.08, 0.14, 2.24, sides=6, mat_idx=I_PEARL)
        add_prism_uv(bm, uv_layer, (lx, ly + 2.62, lz), 0.22, 0.13, 0.22, sides=6, mat_idx=I_GOLD)
        add_prism_uv(bm, uv_layer, (lx, ly + 2.88, lz), 0.11, 0.15, 0.34, sides=6, mat_idx=I_CYAN)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Architecture_SocketsAndRoads_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Architecture_SocketsAndRoads", mesh)
    for m in mat_list:
        obj.data.materials.append(m)
    col.objects.link(obj)
    return obj


# ==============================================================================
# 4. PORTAIS MONOLÍTICOS DE ANU & AGLOMERADOS 3D DE CRISTAIS DE ÉTER NO HORIZONTE
# ==============================================================================

def build_horizon_landmarks(col, mats):
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    mat_list = [mats["pearl_titanium"], mats["obsidian"], mats["solar_gold"], mats["crystal_vein"], mats["neon_cyan"]]
    I_PEARL, I_OBS, I_GOLD, I_CRYS, I_CYAN = range(5)

    gate_specs = [
        (0.8, 33.5, 0.0, 10.0),
        (-39.0, 0.8, math.pi * 0.5, 9.0),
        (14.0, -33.0, 0.0, 9.6),
    ]

    for gx, gz, yaw, span in gate_specs:
        sx_dir, sz_dir = math.cos(yaw), math.sin(yaw)
        for side in (-1.0, 1.0):
            px = gx + sx_dir * (span * 0.5) * side
            pz = gz + sz_dir * (span * 0.5) * side
            py = sample_stage01_height(px, pz)
            add_prism_uv(bm, uv_layer, (px, py + 0.5, pz), 1.40, 1.95, 2.2, sides=6, rot_z_rad=yaw, mat_idx=I_OBS)
            add_prism_uv(bm, uv_layer, (px, py + 4.3, pz), 0.68, 1.24, 6.0, sides=6, rot_z_rad=yaw, mat_idx=I_PEARL)
            add_ring_uv(bm, uv_layer, (px, py + 6.7, pz), 1.12, 0.80, 0.26, sides=16, mat_idx=I_GOLD)
            add_prism_uv(bm, uv_layer, (px, py + 7.9, pz), 0.14, 0.54, 1.60, sides=6, rot_z_rad=yaw, mat_idx=I_CYAN)
        cy = sample_stage01_height(gx, gz) + 6.7
        add_ring_uv(bm, uv_layer, (gx, cy, gz), 2.15, 1.76, 0.32, sides=24, mat_idx=I_GOLD)

    # Aglomerados 3D de Cristais Facetados nas encostas rochosas (muito mais elegantes que quads pintados!)
    rng = random.Random(202602)
    crystal_clusters = [
        (-25.0, 24.0), (-21.0, 29.0), (-35.0, 19.0), (28.0, 25.0), (34.0, 11.0),
        (34.0, -11.0), (27.0, -28.0), (-11.0, -33.0), (-29.0, -26.0), (-37.0, -15.0),
        (19.0, 32.0), (-13.0, 32.5)
    ]
    for cx, cz in crystal_clusters:
        for k in range(4):
            ox = cx + rng.uniform(-1.5, 1.5)
            oz = cz + rng.uniform(-1.5, 1.5)
            oy = sample_stage01_height(ox, oz)
            h = rng.uniform(1.8, 4.4)
            r = rng.uniform(0.32, 0.72)
            add_prism_uv(bm, uv_layer, (ox, oy + h * 0.40, oz), r * 0.12, r, h,
                         sides=6, rot_z_rad=rng.uniform(0, 6.28), mat_idx=I_CRYS)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Landmarks_ANU_Horizon_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Landmarks_ANU_Horizon", mesh)
    for m in mat_list:
        obj.data.materials.append(m)
    col.objects.link(obj)
    return obj


# ==============================================================================
# 5. 60 SOCKETS / ÂNCORAS EMPTY EXPORTADOS NO FBX + MANIFESTO JSON
# ==============================================================================

def create_empty_socket(col, name, ux, uy, uz, scale=1.0, yaw_deg=0.0):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "ARROWS"
    empty.empty_display_size = scale
    empty.location = u2b(ux, uy, uz)
    empty.rotation_euler = (0.0, 0.0, math.radians(-yaw_deg))
    col.objects.link(empty)
    return {
        "name": name,
        "unity_pos": [round(ux, 3), round(uy, 3), round(uz, 3)],
        "yaw_deg": round(yaw_deg, 1),
        "scale": round(scale, 2),
    }


def build_all_sockets_and_anchors(col):
    manifest = {"stage": "Stage01_TerraNova", "base_y": BASE_Y, "buildings": [], "props": []}

    for name, sx, sz, _, rx, rz, kind in BUILDING_SOCKETS:
        sy = BASE_Y + (0.075 if kind not in ("farm", "pasture") else 0.0)
        yaw = 180.0 if kind == "hangar" else (-90.0 if kind == "hq" else 0.0)
        manifest["buildings"].append(create_empty_socket(col, name, sx, sy, sz, scale=1.5, yaw_deg=yaw))

    tree_coords = [
        (-22.5, 7.5), (-24.8, -12.2), (-23.0, -21.5), (-11.5, -23.5), (-6.5, -14.0),
        (5.5, -24.0), (22.5, -22.0), (24.0, -9.5), (24.0, 4.5), (24.0, 20.5),
        (9.5, 26.0), (-8.5, 22.5), (-14.5, 24.5), (-37.5, 9.5), (-37.5, -8.5), (27.5, -2.5)
    ]
    for i, (px, pz) in enumerate(tree_coords, 1):
        py = sample_stage01_height(px, pz)
        manifest["props"].append(create_empty_socket(col, f"Anchor_Tree_{i:02d}", px, py, pz, 1.0, (i * 47) % 360))

    mushroom_coords = [
        (-24.2, 4.2), (-24.0, -2.8), (-24.2, -10.5), (-13.0, -19.5),
        (-13.5, 13.5), (-10.5, 17.5), (-24.5, 12.0), (4.5, -9.5)
    ]
    for i, (px, pz) in enumerate(mushroom_coords, 1):
        py = sample_stage01_height(px, pz)
        manifest["props"].append(create_empty_socket(col, f"Anchor_Mushroom_{i:02d}", px, py, pz, 0.7, (i * 63) % 360))

    flower_coords = [
        (-11.2, 4.2), (-11.0, -3.5), (-6.0, -10.2), (1.5, -10.2), (7.5, -6.5),
        (14.5, 5.2), (7.2, 11.5), (-2.5, 12.2), (-15.0, -4.0), (20.0, -8.5)
    ]
    for i, (px, pz) in enumerate(flower_coords, 1):
        py = sample_stage01_height(px, pz)
        manifest["props"].append(create_empty_socket(col, f"Anchor_Flower_{i:02d}", px, py, pz, 0.55, (i * 39) % 360))

    orange_rock_coords = [
        (-23.5, 21.5), (-14.5, 21.5), (-12.5, 15.5), (-24.0, 14.0), (23.0, 18.0),
        (23.5, 8.5), (22.5, -13.5), (-7.0, -23.0), (-25.0, -19.0), (19.0, -23.0)
    ]
    for i, (px, pz) in enumerate(orange_rock_coords, 1):
        py = sample_stage01_height(px, pz)
        manifest["props"].append(create_empty_socket(col, f"Anchor_OrangeRock_{i:02d}", px, py, pz, 0.9, (i * 53) % 360))

    crystal_pillar_coords = [
        (-25.5, 22.5), (25.0, 22.0), (25.0, -21.5), (-25.0, -22.5)
    ]
    for i, (px, pz) in enumerate(crystal_pillar_coords, 1):
        py = sample_stage01_height(px, pz)
        manifest["props"].append(create_empty_socket(col, f"Anchor_CrystalPillar_{i:02d}", px, py, pz, 1.2, (i * 90) % 360))

    with open(MANIFEST_OUT, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    return manifest


# ==============================================================================
# 6. RENDER DE INSPEÇÃO VISUAL AAA (4 VISTAS)
# ==============================================================================

def setup_studio_lighting_and_render(scene):
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 1.05
    scene.eevee.bloom_intensity = 0.20
    scene.eevee.use_gtao = True
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("Stage01World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.06, 0.11, 0.19, 1.0)
        bg.inputs[1].default_value = 0.90

    sun_data = bpy.data.lights.new("KeySun", type="SUN")
    sun_data.energy = 3.2
    sun_data.color = (1.0, 0.96, 0.88)
    sun_obj = bpy.data.objects.new("KeySun", sun_data)
    sun_obj.rotation_euler = (math.radians(46), math.radians(14), math.radians(-38))
    scene.collection.objects.link(sun_obj)

    fill_data = bpy.data.lights.new("SkyFill", type="SUN")
    fill_data.energy = 1.0
    fill_data.color = (0.58, 0.84, 1.0)
    fill_obj = bpy.data.objects.new("SkyFill", fill_data)
    fill_obj.rotation_euler = (math.radians(65), math.radians(-20), math.radians(140))
    scene.collection.objects.link(fill_obj)

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.clip_end = 500.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    def look_at(pos_u, target_u, lens=32.0, ortho_scale=None):
        p = u2b(*pos_u)
        t = u2b(*target_u)
        cam_obj.location = p
        cam_obj.rotation_euler = (t - p).to_track_quat("-Z", "Y").to_euler()
        if ortho_scale is not None:
            cam_data.type = "ORTHO"
            cam_data.ortho_scale = ortho_scale
        else:
            cam_data.type = "PERSP"
            cam_data.lens = lens

    views = [
        ("view_01_topdown_blueprint.png", (0.0, 96.0, 0.01), (0.0, 0.45, 0.0), 35.0, 86.0),
        ("view_02_isometric_colony_overview.png", (40.0, 38.0, -42.0), (0.0, 0.45, 1.0), 30.0, None),
        ("view_03_checkpoint_hq_farm_vista.png", (24.0, 12.5, -13.0), (4.0, 1.0, 1.5), 28.0, None),
        ("view_04_west_crystal_river_bridge.png", (-13.0, 12.0, -16.0), (-29.5, 1.0, 4.0), 28.0, None),
    ]
    rendered = []
    for fname, pos_u, tgt_u, lens, ortho in views:
        look_at(pos_u, tgt_u, lens=lens, ortho_scale=ortho)
        out_path = os.path.join(PREVIEW_DIR, fname)
        scene.render.filepath = out_path
        bpy.ops.render.render(write_still=True)
        rendered.append(out_path)

    for tmp in (sun_obj, fill_obj, cam_obj):
        bpy.data.objects.remove(tmp, do_unlink=True)
    return rendered


def main():
    clear_scene()
    scene = bpy.context.scene

    col_env = bpy.data.collections.new("Stage01_TerraNova_Environment")
    col_sockets = bpy.data.collections.new("Stage01_Sockets_And_Anchors")
    scene.collection.children.link(col_env)
    scene.collection.children.link(col_sockets)

    mats = create_all_materials()

    terrain_obj = build_terrain_mesh(col_env, mats)
    water_obj = build_crystal_river(col_env, mats)
    arch_obj = build_sockets_and_roads(col_env, mats)
    land_obj = build_horizon_landmarks(col_env, mats)
    manifest = build_all_sockets_and_anchors(col_sockets)

    rendered = setup_studio_lighting_and_render(scene)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)

    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        object_types={"MESH", "EMPTY"},
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        path_mode="COPY",
        embed_textures=False,
    )

    total_tris = sum(len(o.data.polygons) * 2 for o in (terrain_obj, water_obj, arch_obj, land_obj))
    print(f"[STAGE01_MAP_V2] OK! Blend={BLEND_OUT}")
    print(f"[STAGE01_MAP_V2] FBX={FBX_OUT} ({os.path.getsize(FBX_OUT)/1024:.1f} KB)")
    print(f"[STAGE01_MAP_V2] Approx Tris={total_tris} | BuildingSockets={len(manifest['buildings'])} | PropAnchors={len(manifest['props'])}")
    for r in rendered:
        print(f"[STAGE01_MAP_V2] Render={r}")


if __name__ == "__main__":
    main()
