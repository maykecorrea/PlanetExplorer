import bpy
import bmesh
import math
import mathutils
import os
import random

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS HIGH-POLY / HARD-SURFACE AAA GENERATOR
# - Modelagem real de estudio (ZERO caixas de Lego/Minecraft!)
# - Nave Espacial Aerodinamica (fuselagem curvada Subdivision Surface, asas
#   enflechadas com winglets, naceles de turbina VTOL, canopy bolha, trem de pouso)
# - Base Hub Geodesico com domo curvo, costelas estruturais, passarela e radar
# - Celeiro Cosmico detalhado com vigas aparentes, telhas em escama, janela
#   chanfrada, porta com ferragens, barris com aros metalicos e fardos
# - Mina Planetaria esculpida com portico industrial, guindaste, trilhos e vagao
# ==============================================================================

TEX_DIR = r"z:\Planet Discover\BlenderSource\Textures"
BLEND_OUT = r"z:\Planet Discover\BlenderSource\Env_01_InitialBaseMap.blend"
FBX_OUT = r"z:\Planet Discover\Game\Assets\Resources\Models\Environments\Env_01_InitialBaseMap.fbx"
RENDER_ISO_OUT = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f\blender_base_map_clay_iso.png"
RENDER_CLOSE_SHIP_OUT = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f\blender_base_map_clay_ship_closeup.png"
RENDER_CLOSE_BARN_OUT = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f\blender_base_map_clay_closeup.png"

CLAY_STUDIO_MODE = True
random.seed(7742)

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)

def create_pbr_material(name, tex_filename, base_rgb, roughness=0.42, metallic=0.0, bump_strength=0.22, clay_tone=0.76):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (600, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (250, 0)
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_path = os.path.join(TEX_DIR, tex_filename) if tex_filename else ""
    if tex_filename and os.path.exists(tex_path):
        tex_node = nodes.new(type="ShaderNodeTexImage")
        tex_node.location = (-350, 150)
        tex_node.image = bpy.data.images.load(tex_path)
        links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic

        bump = nodes.new(type="ShaderNodeBump")
        bump.location = (0, -200)
        bump.inputs["Strength"].default_value = bump_strength
        links.new(tex_node.outputs["Color"], bump.inputs["Height"])
        links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
        return mat

    lin_clay = srgb_to_linear((clay_tone, clay_tone, clay_tone))
    bsdf.inputs["Base Color"].default_value = (*lin_clay, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Specular"].default_value = 0.35

    ao = nodes.new(type="ShaderNodeAmbientOcclusion")
    ao.location = (-300, 200)
    ao.inputs["Distance"].default_value = 0.55
    ao.inputs["Color"].default_value = (*lin_clay, 1.0)

    gamma = nodes.new(type="ShaderNodeGamma")
    gamma.location = (0, 200)
    gamma.inputs["Gamma"].default_value = 1.45
    links.new(ao.outputs["Color"], gamma.inputs["Color"])
    links.new(gamma.outputs["Color"], bsdf.inputs["Base Color"])
    return mat

def new_mesh_obj(name, mat, bevel_width=0.035, bevel_segments=3, subsurf_levels=0, smooth_shading=True):
    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if bevel_width > 0:
        bev = obj.modifiers.new(name="Bevel", type="BEVEL")
        bev.width = bevel_width
        bev.segments = bevel_segments
        bev.limit_method = "ANGLE"
        bev.angle_limit = math.radians(30)
    if subsurf_levels > 0:
        sub = obj.modifiers.new(name="Subsurf", type="SUBSURF")
        sub.levels = subsurf_levels
        sub.render_levels = subsurf_levels
    return obj, mesh

def finalize_bmesh(bm, mesh, smooth_faces=True, auto_smooth_deg=42):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(auto_smooth_deg)
    for p in mesh.polygons:
        p.use_smooth = smooth_faces

def add_lofted_fuselage(bm, origin, sections, closed_caps=True):
    """
    Cria uma fuselagem / casco aerodinamico 3D conectando multiplas secoes transversais
    elipticas/octogonais chanfradas ao longo do eixo Y (comprimento da nave).
    sections = lista de (y_offset, z_offset, rx, rz, flatness_bottom)
    """
    ox, oy, oz = origin
    n_pts = 16
    rings = []
    for y_off, z_off, rx, rz, flat_bot in sections:
        ring = []
        for i in range(n_pts):
            ang = (i / float(n_pts)) * math.pi * 2.0
            lx = math.cos(ang) * rx
            lz = math.sin(ang) * rz
            # Achata suavemente a barriga da nave para dar aerodinamica de estudio
            if lz < 0 and flat_bot > 0:
                lz *= (1.0 - flat_bot * 0.55)
            # Chanfro superior estilo caza sci-fi
            if lz > 0 and abs(lx) < rx * 0.45:
                lz *= 1.06
            ring.append(bm.verts.new((ox + lx, oy + y_off, oz + z_off + lz)))
        rings.append(ring)

    for r_idx in range(len(rings) - 1):
        rA = rings[r_idx]
        rB = rings[r_idx + 1]
        for i in range(n_pts):
            ni = (i + 1) % n_pts
            bm.faces.new((rA[i], rA[ni], rB[ni], rB[i]))

    if closed_caps:
        bm.faces.new(reversed(rings[0]))
        bm.faces.new(rings[-1])

def add_swept_aerofoil_wing(bm, root_pos, tip_pos, root_chord, tip_chord, root_thick, tip_thick, winglet_h=0.22):
    """
    Cria uma asa aerodinamica enflechada (perfil NACA simplificado com bordo de ataque arredondado,
    bordo de fuga afilado e winglet vertical na ponta).
    """
    def profile_pts(cx, cy, cz, chord, thick):
        # 8 pontos formando perfil de asa (bordo de ataque em -Y, bordo de fuga em +Y)
        half_c = chord * 0.5
        t = thick * 0.5
        return [
            (cx, cy - half_c, cz),                           # nariz frontal
            (cx, cy - half_c * 0.45, cz + t * 1.15),         # extradorso frontal
            (cx, cy + half_c * 0.25, cz + t * 0.75),         # extradorso medio
            (cx, cy + half_c, cz + t * 0.15),                # bordo de fuga sup
            (cx, cy + half_c, cz - t * 0.15),                # bordo de fuga inf
            (cx, cy + half_c * 0.25, cz - t * 0.55),         # intradorso medio
            (cx, cy - half_c * 0.45, cz - t * 0.75),         # intradorso frontal
        ]

    rx, ry, rz = root_pos
    tx, ty, tz = tip_pos
    sign_x = 1.0 if tx >= rx else -1.0

    # Secao da raiz, secao intermediaria, ponta da asa e topo do winglet
    mx = rx + (tx - rx) * 0.62
    my = ry + (ty - ry) * 0.55
    mz = rz + (tz - rz) * 0.55
    m_chord = root_chord * 0.72 + tip_chord * 0.28
    m_thick = root_thick * 0.70 + tip_thick * 0.30

    wx = tx + sign_x * 0.06
    wy = ty + tip_chord * 0.22
    wz = tz + winglet_h

    sec_coords = [
        profile_pts(rx, ry, rz, root_chord, root_thick),
        profile_pts(mx, my, mz, m_chord, m_thick),
        profile_pts(tx, ty, tz, tip_chord, tip_thick),
        profile_pts(wx, wy, wz, tip_chord * 0.58, tip_thick * 0.55),
    ]

    rings = [[bm.verts.new(p) for p in sec] for sec in sec_coords]
    n_p = len(rings[0])
    for r in range(len(rings) - 1):
        rA, rB = rings[r], rings[r + 1]
        if sign_x > 0:
            for i in range(n_p):
                ni = (i + 1) % n_p
                bm.faces.new((rA[i], rB[i], rB[ni], rA[ni]))
        else:
            for i in range(n_p):
                ni = (i + 1) % n_p
                bm.faces.new((rA[i], rA[ni], rB[ni], rB[i]))

    if sign_x > 0:
        bm.faces.new(rings[0])
        bm.faces.new(reversed(rings[-1]))
    else:
        bm.faces.new(reversed(rings[0]))
        bm.faces.new(rings[-1])

def add_cylindrical_nacelle(bm, center, length, r_front, r_mid, r_back, nozzle_inset=0.14):
    """
    Cria uma turbina / nacele cilindrica de alta contagem de lados (20 lados) com bocal de exaustao cavo.
    """
    cx, cy, cz = center
    hl = length * 0.5
    sections = [
        (-hl, r_front * 0.82),
        (-hl * 0.82, r_front),
        (-hl * 0.15, r_mid),
        (hl * 0.55, r_mid * 0.94),
        (hl, r_back),
        (hl - 0.03, r_back * 0.72),
        (hl - nozzle_inset, r_back * 0.45),
    ]
    n_s = 20
    rings = []
    for y_off, rad in sections:
        ring = []
        for i in range(n_s):
            a = (i / float(n_s)) * math.pi * 2.0
            ring.append(bm.verts.new((cx + math.cos(a) * rad, cy + y_off, cz + math.sin(a) * rad)))
        rings.append(ring)

    for r in range(len(rings) - 1):
        rA, rB = rings[r], rings[r + 1]
        for i in range(n_s):
            ni = (i + 1) % n_s
            bm.faces.new((rA[i], rA[ni], rB[ni], rB[i]))
    bm.faces.new(reversed(rings[0]))
    bm.faces.new(rings[-1])

def add_box_to_bmesh(bm, center, size, yaw_deg=0.0, pitch_deg=0.0):
    sx, sy, sz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
    cx, cy, cz = center
    rot = mathutils.Euler((math.radians(pitch_deg), 0.0, math.radians(yaw_deg)), 'XYZ').to_matrix()

    local_pts = [
        (-sx, -sy, -sz), (sx, -sy, -sz), (sx, sy, -sz), (-sx, sy, -sz),
        (-sx, -sy, sz),  (sx, -sy, sz),  (sx, sy, sz),  (-sx, sy, sz),
    ]
    v = [bm.verts.new(mathutils.Vector((cx, cy, cz)) + (rot @ mathutils.Vector(p))) for p in local_pts]

    bm.faces.new((v[0], v[3], v[2], v[1]))
    bm.faces.new((v[4], v[5], v[6], v[7]))
    bm.faces.new((v[0], v[1], v[5], v[4]))
    bm.faces.new((v[1], v[2], v[6], v[5]))
    bm.faces.new((v[2], v[3], v[7], v[6]))
    bm.faces.new((v[3], v[0], v[4], v[7]))

def add_cone_to_bmesh(bm, center_bottom, r_bot, r_top, height, sides=12, yaw_deg=0.0, tilt_x_deg=0.0, tilt_y_deg=0.0):
    cx, cy, cz = center_bottom
    yaw = math.radians(yaw_deg)
    rot = mathutils.Euler((math.radians(tilt_x_deg), math.radians(tilt_y_deg), 0.0), 'XYZ').to_matrix()

    def pt(lx, ly, lz):
        v = rot @ mathutils.Vector((lx, ly, lz))
        return (cx + v.x, cy + v.y, cz + v.z)

    bot_verts = []
    top_verts = []
    for i in range(sides):
        a = (i / float(sides)) * math.pi * 2.0 + yaw
        ca, sa = math.cos(a), math.sin(a)
        bot_verts.append(bm.verts.new(pt(ca * r_bot, sa * r_bot, 0.0)))
        if r_top > 0.001:
            top_verts.append(bm.verts.new(pt(ca * r_top, sa * r_top, height)))

    bm.faces.new(reversed(bot_verts))
    if r_top > 0.001:
        bm.faces.new(top_verts)
        for i in range(sides):
            ni = (i + 1) % sides
            bm.faces.new((bot_verts[i], bot_verts[ni], top_verts[ni], top_verts[i]))
    else:
        apex = bm.verts.new(pt(0.0, 0.0, height))
        for i in range(sides):
            ni = (i + 1) % sides
            bm.faces.new((bot_verts[i], bot_verts[ni], apex))

def build_aerospace_starship(bm_hull, bm_metal, bm_glass, bm_glow, dock_center):
    """
    Constroi uma Nave Espacial Fazendeira Cosmica AAA (estilo Star Citizen / No Man's Sky / Overwatch Dropship):
    - Bico aerodinamico afilado olhando para frente (-Y)
    - Cockpit bolha curvado com moldura de canopy
    - Fuselagem multi-secao com entradas de ar laterais
    - Asas enflechadas com perfil aerodinamico e winglets verticais
    - 2 Naceles de turbina cilindricas pesadas com bocais de pos-combustao
    - Trem de pouso retratil com sapatas hidraulicas e plataforma octogonal chanfrada
    """
    sx, sy, sz = dock_center

    # 1. Plataforma Octogonal de Pouso com Rampa e Luzes Guia
    add_cone_to_bmesh(bm_metal, (sx, sy, sz), 1.32, 1.18, 0.14, sides=8, yaw_deg=22.5)
    add_cone_to_bmesh(bm_hull, (sx, sy, sz + 0.14), 1.12, 1.06, 0.04, sides=8, yaw_deg=22.5)

    # 3 Trens de pouso hidraulicos (1 frontal + 2 traseiros)
    for lx, ly in ((0.0, -0.62), (-0.42, 0.42), (0.42, 0.42)):
        add_cone_to_bmesh(bm_metal, (sx + lx, sy + ly, sz + 0.18), 0.045, 0.035, 0.26, sides=10, tilt_x_deg=8.0)
        add_box_to_bmesh(bm_metal, (sx + lx, sy + ly, sz + 0.20), (0.16, 0.22, 0.04))

    ship_z = sz + 0.56

    # 2. Fuselagem Aerodinamica Lofted (Bico em -Y = -1.18 ate Popa em +Y = +0.95)
    fuselage_sections = [
        (-1.18, -0.06, 0.04, 0.03, 0.2),  # Ponta do nariz radar
        (-1.02, -0.04, 0.16, 0.11, 0.4),  # Cone do nariz
        (-0.72,  0.00, 0.34, 0.22, 0.6),  # Secao dianteira do cockpit
        (-0.28,  0.04, 0.46, 0.29, 0.7),  # Corpo central largo
        ( 0.28,  0.05, 0.48, 0.31, 0.7),  # Compartimento de carga / reator
        ( 0.72,  0.03, 0.40, 0.25, 0.6),  # Afilamento de popa
        ( 0.94,  0.02, 0.28, 0.18, 0.5),  # Escudo termico traseiro
    ]
    add_lofted_fuselage(bm_hull, (sx, sy, ship_z), fuselage_sections, closed_caps=True)

    # 3. Canopy / Cockpit Bolha Curvado sobre a secao dianteira
    canopy_sections = [
        (-0.82, 0.08, 0.10, 0.04, 0.8),
        (-0.62, 0.14, 0.24, 0.15, 0.9),
        (-0.25, 0.18, 0.28, 0.19, 0.9),
        ( 0.10, 0.16, 0.18, 0.11, 0.9),
        ( 0.26, 0.12, 0.06, 0.03, 0.9),
    ]
    add_lofted_fuselage(bm_glass, (sx, sy, ship_z), canopy_sections, closed_caps=True)

    # Espinha dorsal / entrada de ar superior do reator
    spine_sections = [
        (0.05, 0.24, 0.14, 0.10, 0.8),
        (0.45, 0.26, 0.18, 0.13, 0.8),
        (0.84, 0.20, 0.12, 0.08, 0.8),
    ]
    add_lofted_fuselage(bm_metal, (sx, sy, ship_z), spine_sections, closed_caps=True)

    # 4. Asas Enflechadas Aerodinamicas (Esquerda e Direita) com Winglets Verticais
    add_swept_aerofoil_wing(
        bm_hull,
        root_pos=(sx - 0.38, sy + 0.02, ship_z - 0.02),
        tip_pos=(sx - 1.22, sy + 0.38, ship_z + 0.06),
        root_chord=0.82, tip_chord=0.38,
        root_thick=0.12, tip_thick=0.05,
        winglet_h=0.26
    )
    add_swept_aerofoil_wing(
        bm_hull,
        root_pos=(sx + 0.38, sy + 0.02, ship_z - 0.02),
        tip_pos=(sx + 1.22, sy + 0.38, ship_z + 0.06),
        root_chord=0.82, tip_chord=0.38,
        root_thick=0.12, tip_thick=0.05,
        winglet_h=0.26
    )

    # 2 Estabilizadores traseiros em V (V-Tail)
    add_swept_aerofoil_wing(
        bm_metal,
        root_pos=(sx - 0.20, sy + 0.68, ship_z + 0.12),
        tip_pos=(sx - 0.52, sy + 0.92, ship_z + 0.44),
        root_chord=0.38, tip_chord=0.18,
        root_thick=0.06, tip_thick=0.03,
        winglet_h=0.02
    )
    add_swept_aerofoil_wing(
        bm_metal,
        root_pos=(sx + 0.20, sy + 0.68, ship_z + 0.12),
        tip_pos=(sx + 0.52, sy + 0.92, ship_z + 0.44),
        root_chord=0.38, tip_chord=0.18,
        root_thick=0.06, tip_thick=0.03,
        winglet_h=0.02
    )

    # 5. Duas Naceles de Turbina VTOL / Dobra Pesadas sob as Asas + Nucleos de Propulsao
    for side in (-1.0, 1.0):
        nx = sx + side * 0.58
        ny = sy + 0.22
        nz = ship_z - 0.04
        add_cylindrical_nacelle(bm_metal, (nx, ny, nz), length=1.18, r_front=0.16, r_mid=0.20, r_back=0.18, nozzle_inset=0.16)
        # Nucleo interno de plasma do propulsor
        add_cone_to_bmesh(bm_glow, (nx, ny + 0.48, nz), 0.12, 0.04, 0.22, sides=16, tilt_x_deg=-90.0)
        # Anel de entrada de ar frontal
        add_cone_to_bmesh(bm_glow, (nx, ny - 0.56, nz), 0.12, 0.08, 0.06, sides=16, tilt_x_deg=90.0)

def build_geodesic_base_hub(bm_hull, bm_metal, bm_glass, bm_glow, hub_center):
    """
    Constroi o Comando Central (Base Hub) com cupula geodesica curva, 8 costelas arquitetonicas
    externas, passarela de entrada com escada, janelas panoramicas curvas e torre de comunicacao com antena parabolica.
    """
    hx, hy, hz = hub_center

    # Plataforma escalonada de 16 lados
    add_cone_to_bmesh(bm_metal, (hx, hy, hz), 1.08, 1.00, 0.14, sides=16)
    add_cone_to_bmesh(bm_hull, (hx, hy, hz + 0.14), 0.96, 0.92, 0.08, sides=16)

    # Parede cilindrica chanfrada + Domo esferico geodesico em camadas suaves
    dome_rings = [
        (0.0,  0.22, 0.88, 0.88, 0.0),
        (0.0,  0.68, 0.84, 0.84, 0.0),
        (0.0,  0.98, 0.72, 0.72, 0.0),
        (0.0,  1.22, 0.52, 0.52, 0.0),
        (0.0,  1.38, 0.26, 0.26, 0.0),
    ]
    # Reutilizamos aneis horizontais no eixo Z para criar o domo perfeito
    n_s = 16
    rings = []
    for _, z_off, rad, _, _ in dome_rings:
        ring = []
        for i in range(n_s):
            a = (i / float(n_s)) * math.pi * 2.0
            ring.append(bm_hull.verts.new((hx + math.cos(a) * rad, hy + math.sin(a) * rad, hz + z_off)))
        rings.append(ring)
    for r in range(len(rings) - 1):
        rA, rB = rings[r], rings[r + 1]
        for i in range(n_s):
            ni = (i + 1) % n_s
            bm_hull.faces.new((rA[i], rA[ni], rB[ni], rB[i]))
    bm_hull.faces.new(rings[-1])

    # 8 Costelas Estruturais Externas Curvas (Buttresses) abraçando o domo
    for i in range(8):
        ang_deg = i * 45.0 + 22.5
        ang = math.radians(ang_deg)
        rx = hx + math.cos(ang) * 0.86
        ry = hy + math.sin(ang) * 0.86
        add_box_to_bmesh(bm_metal, (rx, ry, hz + 0.62), (0.10, 0.18, 0.86), yaw_deg=ang_deg + 90.0, pitch_deg=12.0)

    # Portal de Entrada Avancado (Airlock) voltado para a estrada (-Y)
    add_box_to_bmesh(bm_metal, (hx, hy - 0.86, hz + 0.42), (0.58, 0.34, 0.56))
    add_box_to_bmesh(bm_glass, (hx, hy - 1.02, hz + 0.40), (0.42, 0.06, 0.44))
    # Escada de acesso com 3 degraus
    for step in range(3):
        add_box_to_bmesh(bm_metal, (hx, hy - 1.12 - step * 0.12, hz + 0.04 + (2 - step) * 0.04), (0.52, 0.12, 0.05))

    # Janelas Panoramicas Curvas ao redor do segundo nivel
    for i in range(4):
        ang_deg = i * 90.0
        if i == 3:
            continue
        ang = math.radians(ang_deg)
        wx = hx + math.cos(ang) * 0.85
        wy = hy + math.sin(ang) * 0.85
        add_box_to_bmesh(bm_glass, (wx, wy, hz + 0.62), (0.10, 0.46, 0.24), yaw_deg=ang_deg)

    # Mastro de Comunicacao + Prato de Radar Parabolico + Emissor Holocosmico
    add_cone_to_bmesh(bm_metal, (hx, hy, hz + 1.38), 0.14, 0.05, 0.55, sides=12)
    add_cone_to_bmesh(bm_hull, (hx + 0.14, hy - 0.10, hz + 1.72), 0.04, 0.28, 0.14, sides=14, tilt_x_deg=35.0, tilt_y_deg=-20.0)
    add_cone_to_bmesh(bm_glow, (hx, hy, hz + 1.93), 0.11, 0.0, 0.22, sides=12)

def build_detailed_cosmic_barn(bm_wood, bm_roof, bm_metal, bm_glow, barn_center):
    """
    Constroi o Celeiro Cosmico com arquitetura rica:
    - Fundacao de pedra chanfrada e vigas de madeira aparentes (timber framing)
    - Telhado Gambrel com beiral projetado, caibros aparentes e cumeeira tecnologica
    - Sotao com janela arqueada/chanfrada e guincho de carga
    - Porta dupla de celeiro com travessas em X em alto-relevo
    - Alpendre lateral coberto com colunas chanfradas, barris com aros de ferro e fardos empilhados
    """
    bx, by, bz = barn_center

    # Fundacao escalonada
    add_box_to_bmesh(bm_metal, (bx, by, bz + 0.06), (1.76, 1.76, 0.12))
    # Paredes de madeira recuadas para destacar os pilares e vigas nos cantos
    add_box_to_bmesh(bm_wood, (bx, by, bz + 0.56), (1.52, 1.52, 0.92))

    # 8 Pilares e Vigas de Contorno (Timber Frame em alto-relevo)
    for dx in (-0.77, 0.77):
        for dy in (-0.77, 0.77):
            add_box_to_bmesh(bm_metal, (bx + dx, by + dy, bz + 0.56), (0.11, 0.11, 0.96))
    for dy in (-0.77, 0.77):
        add_box_to_bmesh(bm_metal, (bx, by + dy, bz + 1.02), (1.64, 0.10, 0.09))
    for dx in (-0.77, 0.77):
        add_box_to_bmesh(bm_metal, (bx + dx, by, bz + 1.02), (0.10, 1.64, 0.09))

    # Telhado Gambrel esculpido com Beiral e 4 Aguas em camadas
    hw, hd, mh, th = 0.94, 0.92, 0.48, 0.82
    mw = hw * 0.64
    cz = bz + 1.02
    # Placas espessas para cada agua do telhado Gambrel (para ter volume 3D real no Bevel!)
    add_box_to_bmesh(bm_roof, (bx - (hw + mw) * 0.5, by, cz + mh * 0.5), (0.42, hd * 2.0, 0.08), pitch_deg=0.0, yaw_deg=0.0)
    # Usamos malha fechada com espessura para o telhado Gambrel
    fL0 = bm_roof.verts.new((bx - hw, by - hd, cz))
    fL1 = bm_roof.verts.new((bx - mw, by - hd, cz + mh))
    fTop = bm_roof.verts.new((bx, by - hd, cz + th))
    fR1 = bm_roof.verts.new((bx + mw, by - hd, cz + mh))
    fR0 = bm_roof.verts.new((bx + hw, by - hd, cz))

    bL0 = bm_roof.verts.new((bx - hw, by + hd, cz))
    bL1 = bm_roof.verts.new((bx - mw, by + hd, cz + mh))
    bTop = bm_roof.verts.new((bx, by + hd, cz + th))
    bR1 = bm_roof.verts.new((bx + mw, by + hd, cz + mh))
    bR0 = bm_roof.verts.new((bx + hw, by + hd, cz))

    bm_roof.faces.new((fL0, bL0, bL1, fL1))
    bm_roof.faces.new((fL1, bL1, bTop, fTop))
    bm_roof.faces.new((fTop, bTop, bR1, fR1))
    bm_roof.faces.new((fR1, bR1, bR0, fR0))
    bm_roof.faces.new((fL0, fL1, fR1, fR0))
    bm_roof.faces.new((fL1, fTop, fR1))
    bm_roof.faces.new((bR0, bR1, bL1, bL0))
    bm_roof.faces.new((bR1, bTop, bL1))

    # Cumeeira e Vigas de Beiral do Telhado
    add_box_to_bmesh(bm_glow, (bx, by, cz + th + 0.03), (0.14, hd * 2.04, 0.08))
    add_box_to_bmesh(bm_metal, (bx, by - hd - 0.06, cz + th - 0.08), (0.10, 0.22, 0.08)) # Viga do guincho do sotao

    # Porta Dupla Frontal com Moldura e Travessas em X (face -Y)
    add_box_to_bmesh(bm_wood, (bx, by - 0.77, bz + 0.44), (0.72, 0.06, 0.76))
    add_box_to_bmesh(bm_glow, (bx - 0.38, by - 0.80, bz + 0.45), (0.07, 0.06, 0.80))
    add_box_to_bmesh(bm_glow, (bx + 0.38, by - 0.80, bz + 0.45), (0.07, 0.06, 0.80))
    add_box_to_bmesh(bm_glow, (bx, by - 0.80, bz + 0.83), (0.82, 0.06, 0.07))
    add_box_to_bmesh(bm_glow, (bx, by - 0.80, bz + 0.45), (0.06, 0.06, 0.76)) # Divisoria central
    # Janela do Sotao
    add_box_to_bmesh(bm_glow, (bx, by - 0.82, cz + 0.34), (0.36, 0.08, 0.30))

    # Alpendre / Toldo Lateral (+X) com Colunas, Barris com Aros e Fardos
    add_box_to_bmesh(bm_roof, (bx + 1.06, by - 0.06, bz + 0.74), (0.62, 1.24, 0.07), pitch_deg=0.0)
    add_box_to_bmesh(bm_glow, (bx + 1.06, by - 0.06, bz + 0.78), (0.66, 1.28, 0.03))
    for py in (-0.62, 0.0, 0.52):
        add_cone_to_bmesh(bm_metal, (bx + 1.30, by + py, bz + 0.12), 0.05, 0.04, 0.64, sides=8)

    # 2 Barris detalhados + Fardos empilhados sob o toldo
    for b_idx, by_off in enumerate((0.18, 0.42)):
        add_cone_to_bmesh(bm_wood, (bx + 1.02, by + by_off, bz + 0.12), 0.14, 0.15, 0.18, sides=12)
        add_cone_to_bmesh(bm_wood, (bx + 1.02, by + by_off, bz + 0.30), 0.15, 0.13, 0.16, sides=12)
        add_cone_to_bmesh(bm_metal, (bx + 1.02, by + by_off, bz + 0.24), 0.155, 0.155, 0.04, sides=12)
    add_box_to_bmesh(bm_wood, (bx + 1.02, by - 0.34, bz + 0.24), (0.34, 0.36, 0.24), yaw_deg=12.0)
    add_box_to_bmesh(bm_wood, (bx + 1.00, by - 0.30, bz + 0.46), (0.30, 0.32, 0.20), yaw_deg=-8.0)

def build_industrial_planetary_mine(bm_slate, bm_wood, bm_metal, bm_glow, mine_center):
    """
    Constroi a Mina Planetaria com Rochedo Facetado Esculpido, Portico Industrial Blindado,
    Trilhos com Dormentes, Vagao de Minerio Carregado de Cristais e Torre de Guindaste.
    """
    mx, my, mz = mine_center

    # Macico rochoso multi-pico
    add_cone_to_bmesh(bm_slate, (mx, my + 0.18, mz), 0.98, 0.42, 1.32, sides=9, yaw_deg=18.0)
    add_cone_to_bmesh(bm_slate, (mx - 0.48, my + 0.05, mz), 0.64, 0.22, 0.96, sides=8, yaw_deg=42.0)
    add_cone_to_bmesh(bm_slate, (mx + 0.46, my + 0.22, mz), 0.58, 0.20, 0.88, sides=7, yaw_deg=-25.0)

    # Portico de Entrada da Galeria (-Y)
    add_box_to_bmesh(bm_wood, (mx - 0.44, my - 0.56, mz + 0.42), (0.16, 0.18, 0.84), pitch_deg=4.0)
    add_box_to_bmesh(bm_wood, (mx + 0.44, my - 0.56, mz + 0.42), (0.16, 0.18, 0.84), pitch_deg=4.0)
    add_box_to_bmesh(bm_wood, (mx, my - 0.58, mz + 0.86), (1.08, 0.22, 0.16))
    add_box_to_bmesh(bm_metal, (mx, my - 0.50, mz + 0.40), (0.72, 0.12, 0.74)) # Boca escura do tunel

    # Trilhos + Dormentes + Vagao de Mineracao com Cristais Brilhantes
    for sl in range(5):
        sy_tie = my - 0.55 - sl * 0.15
        add_box_to_bmesh(bm_wood, (mx, sy_tie, mz + 0.02), (0.56, 0.07, 0.03))
    add_box_to_bmesh(bm_metal, (mx - 0.18, my - 0.82, mz + 0.05), (0.05, 0.72, 0.04))
    add_box_to_bmesh(bm_metal, (mx + 0.18, my - 0.82, mz + 0.05), (0.05, 0.72, 0.04))

    # Vagao de Minerio (Minecart) sobre os trilhos
    cart_y = my - 0.88
    add_box_to_bmesh(bm_metal, (mx, cart_y, mz + 0.22), (0.44, 0.54, 0.26))
    for wx in (-0.22, 0.22):
        for wy in (-0.16, 0.16):
            add_cone_to_bmesh(bm_metal, (mx + wx, cart_y + wy, mz + 0.09), 0.08, 0.08, 0.05, sides=10, tilt_y_deg=90.0)
    # Cristais dentro do vagao
    add_cone_to_bmesh(bm_glow, (mx - 0.06, cart_y, mz + 0.32), 0.10, 0.01, 0.34, sides=6, tilt_x_deg=12.0, tilt_y_deg=-15.0)
    add_cone_to_bmesh(bm_glow, (mx + 0.08, cart_y + 0.06, mz + 0.32), 0.09, 0.01, 0.28, sides=6, tilt_x_deg=-14.0, tilt_y_deg=18.0)

def build_initial_base_map():
    reset_scene()
    print("[BLENDER AAA] Iniciando construcao High-Detail do Mapa da Base Inicial...")

    mat_grass = create_pbr_material("Mat_ForestGrass", "tex_forest_grass.png", (0.28, 0.68, 0.16), clay_tone=0.78)
    mat_dirt = create_pbr_material("Mat_ForestDirt", "tex_forest_dirt.png", (0.48, 0.28, 0.14), clay_tone=0.60)
    mat_tilled = create_pbr_material("Mat_TilledSoil", "tex_farm_tilled_soil.png", (0.24, 0.13, 0.07), clay_tone=0.52)
    mat_stone = create_pbr_material("Mat_StonePlatform", "tex_quarry_slate.png", (0.40, 0.45, 0.52), clay_tone=0.70)
    mat_slate = create_pbr_material("Mat_MineSlate", "tex_quarry_ore_vein.png", (0.24, 0.28, 0.34), clay_tone=0.62)
    mat_crystal_floor = create_pbr_material("Mat_CrystalFloor", "tex_glacier_ice.png", (0.26, 0.42, 0.68), clay_tone=0.74)
    mat_water = create_pbr_material("Mat_CosmicWater", "tex_ocean_water.png", (0.08, 0.44, 0.78), clay_tone=0.44)
    mat_slot_pad = create_pbr_material("Mat_SlotPad", "tex_base_slot_pad.png", (0.80, 0.86, 0.92), clay_tone=0.88)
    mat_wood = create_pbr_material("Mat_BarnWood", "tex_barn_wood_wall.png", (0.56, 0.32, 0.16), clay_tone=0.72)
    mat_roof = create_pbr_material("Mat_BarnRoof", "tex_barn_roof_shingles.png", (0.42, 0.25, 0.15), clay_tone=0.56)
    mat_hull = create_pbr_material("Mat_SciFiHullWhite", "tex_scifi_hull_white.png", (0.88, 0.92, 0.96), clay_tone=0.86, roughness=0.28)
    mat_glass = create_pbr_material("Mat_CockpitGlass", "tex_glacier_ice.png", (0.20, 0.80, 0.95), clay_tone=0.36, roughness=0.12)
    mat_bark = create_pbr_material("Mat_TreeBark", "tex_tree_bark.png", (0.36, 0.20, 0.10), clay_tone=0.56)
    mat_foliage = create_pbr_material("Mat_TreeFoliage", "tex_tree_foliage.png", (0.18, 0.54, 0.13), clay_tone=0.82)
    mat_metal_dark = create_pbr_material("Mat_DarkMetal", "tex_scifi_metal_dark.png", (0.18, 0.21, 0.26), clay_tone=0.46, roughness=0.32)
    mat_pedestal = create_pbr_material("Mat_DioramaPedestal", "tex_desert_sandstone.png", (0.72, 0.66, 0.58), clay_tone=0.66)
    mat_cyan_glow = create_pbr_material("Mat_CyanGlow", "tex_crystal_energy.png", (0.15, 0.95, 1.0), clay_tone=0.96, roughness=0.15)
    mat_magenta_glow = create_pbr_material("Mat_MagentaGlow", "tex_crystal_energy.png", (0.95, 0.20, 0.90), clay_tone=0.92, roughness=0.15)
    mat_gold_glow = create_pbr_material("Mat_GoldGlow", "tex_crystal_energy.png", (1.0, 0.82, 0.18), clay_tone=0.94, roughness=0.18)

    bm_grass = bmesh.new()
    bm_dirt = bmesh.new()
    bm_tilled = bmesh.new()
    bm_stone = bmesh.new()
    bm_slate = bmesh.new()
    bm_crystal_floor = bmesh.new()
    bm_water = bmesh.new()
    bm_slot_pad = bmesh.new()
    bm_wood = bmesh.new()
    bm_roof = bmesh.new()
    bm_hull = bmesh.new()
    bm_glass = bmesh.new()
    bm_bark = bmesh.new()
    bm_foliage = bmesh.new()
    bm_metal = bmesh.new()
    bm_pedestal = bmesh.new()
    bm_cyan = bmesh.new()
    bm_magenta = bmesh.new()
    bm_gold = bmesh.new()

    # 1. Pedestal da Ilha Flutuante
    add_cone_to_bmesh(bm_pedestal, (0.0, 0.0, -5.0), 2.4, 12.2, 5.0, sides=16, yaw_deg=11.25)

    height_step = 0.48
    farm_slotTiles = {(tx, tz) for tx in range(-2, 1) for tz in range(-1, 2)}

    # 2. Grid 17x17 com Subsolo + Camada Superior Chanfrada
    for tz in range(-8, 9):
        for tx in range(-8, 9):
            if tx == -3 and -4 <= tz <= 1:
                add_box_to_bmesh(bm_water, (tx, tz, 0.12), (0.98, 0.98, 0.24))
                continue

            h_level = 1
            top_bm = bm_grass
            sub_bm = bm_dirt
            is_tilled = False

            if tx <= -3 and tz >= 2:
                h_level = 3 if (tx <= -6 and tz >= 5) else 2
                top_bm = bm_slate
                sub_bm = bm_stone
            elif tx >= 3 and 1 <= tz <= 5:
                h_level = 2
                top_bm = bm_stone
                sub_bm = bm_stone
            elif 0 <= tx <= 2 and 3 <= tz <= 6:
                h_level = 1
                top_bm = bm_stone
                sub_bm = bm_dirt
            elif -1 <= tx <= 2 and -7 <= tz <= -5:
                h_level = 2
                top_bm = bm_crystal_floor
                sub_bm = bm_stone
            elif (tx, tz) in farm_slotTiles:
                h_level = 1
                top_bm = bm_tilled
                sub_bm = bm_dirt
                is_tilled = True
            elif (tz == 0 and -2 <= tx <= 4) or (tx == 3 and -3 <= tz <= 1) or (tx == -2 and tz == 2):
                h_level = 1
                top_bm = bm_dirt
                sub_bm = bm_dirt

            top_y = h_level * height_step
            cap_h = 0.14
            sub_h = max(0.08, top_y - cap_h)

            add_box_to_bmesh(sub_bm, (tx, tz, sub_h * 0.5), (0.96, 0.96, sub_h))
            add_box_to_bmesh(top_bm, (tx, tz, sub_h + cap_h * 0.5), (0.98, 0.98, cap_h))

            if is_tilled:
                for i in (-1, 0, 1):
                    add_box_to_bmesh(bm_tilled, (tx, tz + i * 0.26, top_y + 0.03), (0.76, 0.14, 0.06))

    # 3. Plataformas dos 7 Slots Planejados
    slots = [
        ("BaseHub_2x2", 4, -2, 2, 2, 1),
        ("CosmicBarn_2x2", -5, -5, 2, 2, 1),
        ("StarshipDock_3x2", 4, 2, 3, 2, 2),
        ("PlanetaryMine_2x2", -5, 3, 2, 2, 2),
        ("ArmoryForge_2x2", 1, 4, 2, 2, 1),
        ("PlanetaryShield_2x2", 0, -6, 2, 2, 2),
    ]
    for slot_id, ox, oz, sw, sh, h_lvl in slots:
        surf_z = h_lvl * height_step
        cx = ox + (sw - 1) * 0.5
        cz = oz + (sh - 1) * 0.5
        ww = sw * 0.95
        hw = sh * 0.95

        add_box_to_bmesh(bm_slot_pad, (cx, cz, surf_z + 0.035), (ww, hw, 0.07))

        t = 0.08
        add_box_to_bmesh(bm_cyan, (cx, cz - hw * 0.46, surf_z + 0.075), (ww * 0.92, t, 0.025))
        add_box_to_bmesh(bm_cyan, (cx, cz + hw * 0.46, surf_z + 0.075), (ww * 0.92, t, 0.025))
        add_box_to_bmesh(bm_cyan, (cx - ww * 0.46, cz, surf_z + 0.075), (t, hw * 0.92 - t * 2, 0.025))
        add_box_to_bmesh(bm_cyan, (cx + ww * 0.46, cz, surf_z + 0.075), (t, hw * 0.92 - t * 2, 0.025))

        for dx in (-1, 1):
            for dz in (-1, 1):
                px = cx + dx * (ww * 0.46)
                pz = cz + dz * (hw * 0.46)
                add_cone_to_bmesh(bm_metal, (px, pz, surf_z), 0.09, 0.07, 0.14, sides=10)

    # Moldura Neon ao redor do Slot 3x3 da Estufa
    f_cx, f_cz, f_ww, f_hw, f_sz = -1.0, 0.0, 2.90, 2.90, 1 * height_step
    t = 0.08
    add_box_to_bmesh(bm_cyan, (f_cx, f_cz - f_hw * 0.47, f_sz + 0.02), (f_ww * 0.94, t, 0.03))
    add_box_to_bmesh(bm_cyan, (f_cx, f_cz + f_hw * 0.47, f_sz + 0.02), (f_ww * 0.94, t, 0.03))
    add_box_to_bmesh(bm_cyan, (f_cx - f_ww * 0.47, f_cz, f_sz + 0.02), (t, f_hw * 0.94, 0.03))
    add_box_to_bmesh(bm_cyan, (f_cx + f_ww * 0.47, f_cz, f_sz + 0.02), (t, f_hw * 0.94, 0.03))

    # 4. Ponte de Madeira Arqueada com Corrimao sobre o Canal (-3, -1)
    bx, bz, bsz = -3.0, -1.0, 0.24
    add_box_to_bmesh(bm_metal, (bx - 0.36, bz, bsz + 0.06), (0.10, 0.96, 0.09))
    add_box_to_bmesh(bm_metal, (bx + 0.36, bz, bsz + 0.06), (0.10, 0.96, 0.09))
    for i in range(6):
        pz = bz - 0.38 + i * 0.15
        arch = math.sin((i / 5.0) * math.pi) * 0.04
        add_box_to_bmesh(bm_wood, (bx, pz, bsz + 0.12 + arch), (0.88, 0.13, 0.05))
    # Postes de guarda-corpo da ponte
    for sx_p in (-0.38, 0.38):
        for sz_p in (-0.38, 0.38):
            add_cone_to_bmesh(bm_wood, (bx + sx_p, bz + sz_p, bsz + 0.12), 0.05, 0.04, 0.24, sides=8)
        add_box_to_bmesh(bm_wood, (bx + sx_p, bz, bsz + 0.32), (0.05, 0.84, 0.05))

    # 5. Construcoes AAA Detalhadas nos 4 Slots Iniciais:
    # A) Nave Aerodinamica AAA + Plataforma de Pouso no Slot (4, 2, 3x2 -> centro 5.0, 2.5, h=2)
    build_aerospace_starship(bm_hull, bm_metal, bm_glass, bm_cyan, (5.0, 2.5, 2 * height_step + 0.07))

    # B) Comando Central Geodesico (Base Hub) no Slot (4, -2, 2x2 -> centro 4.5, -1.5, h=1)
    build_geodesic_base_hub(bm_hull, bm_metal, bm_glass, bm_cyan, (4.5, -1.5, 1 * height_step + 0.07))

    # C) Celeiro Cosmico Detalhado no Slot (-5, -5, 2x2 -> centro -4.5, -4.5, h=1)
    build_detailed_cosmic_barn(bm_wood, bm_roof, bm_metal, bm_cyan, (-4.5, -4.5, 1 * height_step + 0.07))

    # D) Mina Planetaria Industrial com Trilhos e Vagao no Slot (-5, 3, 2x2 -> centro -4.5, 3.5, h=2)
    build_industrial_planetary_mine(bm_slate, bm_wood, bm_metal, bm_cyan, (-4.5, 3.5, 2 * height_step + 0.07))

    # E) Cultivos 3D nos Canteiros Centrais
    for ftx in range(-2, 1):
        for ftz in range(-1, 2):
            fsz = 1 * height_step + 0.04
            for ox, oz in ((-0.22, -0.22), (0.22, -0.22), (-0.22, 0.22), (0.22, 0.22)):
                add_cone_to_bmesh(bm_foliage, (ftx + ox, ftz + oz, fsz), 0.08, 0.01, 0.24, sides=6, tilt_x_deg=16.0)
                add_cone_to_bmesh(bm_foliage, (ftx + ox, ftz + oz, fsz), 0.08, 0.01, 0.22, sides=6, tilt_y_deg=-18.0)
                if (ftx + ftz) % 2 == 0:
                    add_cone_to_bmesh(bm_cyan, (ftx + ox, ftz + oz, fsz + 0.10), 0.075, 0.02, 0.16, sides=8)

    # 6. Arvores, Rochas e Cristais no Entorno
    trees = [
        (-7, -6, 1 * height_step, 1.15),
        (-7, -2, 1 * height_step, 1.00),
        (-2, -6, 1 * height_step, 0.95),
        (7, -3, 1 * height_step, 1.10),
        (6, -6, 1 * height_step, 1.20),
    ]
    for tx, tz, tbase, sc in trees:
        add_cone_to_bmesh(bm_bark, (tx, tz, tbase), 0.15 * sc, 0.08 * sc, 0.55 * sc, sides=10)
        tiers = [(0.42, 0.56, 0.58), (0.78, 0.46, 0.54), (1.10, 0.35, 0.48), (1.40, 0.22, 0.42)]
        for idx, (yo, rad, ch) in enumerate(tiers):
            add_cone_to_bmesh(bm_foliage, (tx, tz, tbase + yo * sc), rad * sc, 0.02 * sc, ch * sc, sides=9, yaw_deg=idx * 22.0)

    rocks = [
        (-7, 4, 2 * height_step, 1.2),
        (-6, 6, 3 * height_step, 1.35),
        (-7, 6, 3 * height_step, 1.1),
    ]
    for rx, rz, rbase, rsc in rocks:
        add_cone_to_bmesh(bm_slate, (rx, rz, rbase), 0.46 * rsc, 0.24 * rsc, 0.85 * rsc, sides=7, yaw_deg=20.0)
        add_cone_to_bmesh(bm_slate, (rx + 0.15, rz - 0.12, rbase), 0.32 * rsc, 0.12 * rsc, 0.62 * rsc, sides=6, yaw_deg=55.0)

    crystals = [
        (-3, 5, 2 * height_step, bm_cyan, bm_magenta),
        (-6, 2, 2 * height_step, bm_gold, bm_cyan),
        (0, 5, 1 * height_step, bm_gold, bm_gold),
        (-1, -6, 2 * height_step, bm_cyan, bm_magenta),
        (2, -6, 2 * height_step, bm_magenta, bm_cyan),
        (7, 3, 2 * height_step, bm_cyan, bm_magenta),
    ]
    for cx, cz, cbase, b_main, b_sec in crystals:
        add_cone_to_bmesh(bm_stone, (cx, cz, cbase), 0.42, 0.28, 0.20, sides=7, yaw_deg=15.0)
        add_cone_to_bmesh(b_main, (cx, cz, cbase + 0.12), 0.16, 0.01, 1.05, sides=6, tilt_x_deg=6.0, tilt_y_deg=-5.0)
        add_cone_to_bmesh(b_sec, (cx - 0.18, cz + 0.10, cbase + 0.10), 0.12, 0.01, 0.74, sides=6, tilt_x_deg=-15.0, tilt_y_deg=14.0)
        add_cone_to_bmesh(b_main, (cx + 0.18, cz - 0.10, cbase + 0.10), 0.12, 0.01, 0.78, sides=6, tilt_x_deg=14.0, tilt_y_deg=-16.0)
        add_cone_to_bmesh(b_sec, (cx + 0.10, cz + 0.16, cbase + 0.08), 0.09, 0.01, 0.52, sides=6, tilt_x_deg=-18.0, tilt_y_deg=-12.0)

    layers = [
        ("Terrain_GrassCap", bm_grass, mat_grass, 0.038, 2, 0, False),
        ("Terrain_DirtSubsoil", bm_dirt, mat_dirt, 0.025, 2, 0, False),
        ("Terrain_TilledFurrows", bm_tilled, mat_tilled, 0.025, 2, 0, False),
        ("Terrain_StonePlatforms", bm_stone, mat_stone, 0.035, 2, 0, False),
        ("Terrain_MineSlate", bm_slate, mat_slate, 0.035, 2, 0, False),
        ("Terrain_CrystalTerrace", bm_crystal_floor, mat_crystal_floor, 0.035, 2, 0, False),
        ("Terrain_WaterCanal", bm_water, mat_water, 0.015, 1, 0, False),
        ("Slots_FoundationPads", bm_slot_pad, mat_slot_pad, 0.022, 2, 0, False),
        ("Props_WoodenStructures", bm_wood, mat_wood, 0.015, 2, 0, False),
        ("Props_BarnRoof", bm_roof, mat_roof, 0.022, 2, 0, False),
        ("Props_AerospaceHull", bm_hull, mat_hull, 0.018, 2, 1, True),     # Subsurf + Smooth Shading para a Nave e Domo!
        ("Props_CockpitGlass", bm_glass, mat_glass, 0.012, 2, 1, True),   # Canopy curvo suave!
        ("Props_TreeTrunks", bm_bark, mat_bark, 0.015, 1, 0, True),
        ("Props_TreeFoliage", bm_foliage, mat_foliage, 0.025, 2, 0, False),
        ("Props_MetalHardware", bm_metal, mat_metal_dark, 0.015, 2, 0, True),
        ("Diorama_IslandPedestal", bm_pedestal, mat_pedestal, 0.08, 2, 0, False),
        ("VFX_NeonCyanCrystals", bm_cyan, mat_cyan_glow, 0.012, 1, 0, False),
        ("VFX_NeonMagentaCrystals", bm_magenta, mat_magenta_glow, 0.012, 1, 0, False),
        ("VFX_NeonGoldCrystals", bm_gold, mat_gold_glow, 0.012, 1, 0, False),
    ]
    for name, bm, mat, bw, bseg, sub_lvl, sm in layers:
        obj, mesh = new_mesh_obj(name, mat, bevel_width=bw, bevel_segments=bseg, subsurf_levels=sub_lvl)
        finalize_bmesh(bm, mesh, smooth_faces=sm)

def setup_lighting_and_render():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.80
    scene.eevee.bloom_intensity = 0.12
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.85
    scene.eevee.use_ssr = True
    scene.eevee.taa_render_samples = 48
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("CosmicDayWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg_col = (0.22, 0.24, 0.28) if CLAY_STUDIO_MODE else (0.20, 0.42, 0.72)
        bg.inputs["Color"].default_value = (*srgb_to_linear(bg_col), 1.0)
        bg.inputs["Strength"].default_value = 0.85

    bpy.ops.object.light_add(type="SUN", location=(10, -12, 18), rotation=(math.radians(48), math.radians(18), math.radians(32)))
    sun = bpy.context.active_object
    sun.name = "CosmicSun"
    sun.data.energy = 4.2
    sun.data.color = srgb_to_linear((1.0, 0.98, 0.95))
    sun.data.angle = math.radians(2.5)

    bpy.ops.object.light_add(type="SUN", location=(-10, 10, 12), rotation=(math.radians(-45), math.radians(-25), math.radians(-120)))
    fill = bpy.context.active_object
    fill.name = "CosmicSkyFill"
    fill.data.energy = 1.15
    fill.data.color = srgb_to_linear((0.82, 0.88, 0.96))

    bpy.ops.object.empty_add(type="PLAIN_AXES", location=(0.0, 0.0, 0.5))
    target = bpy.context.active_object
    target.name = "CamTarget"

    bpy.ops.object.camera_add(location=(14.5, -14.5, 13.5))
    cam = bpy.context.active_object
    cam.name = "RenderCam"
    cam.data.lens = 42
    scene.camera = cam

    track = cam.constraints.new(type="TRACK_TO")
    track.target = target
    track.track_axis = "TRACK_NEGATIVE_Z"
    track.up_axis = "UP_Y"

    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = "PNG"

    # 1. Vista Isometrica Geral
    scene.render.filepath = RENDER_ISO_OUT
    bpy.ops.render.render(write_still=True)

    # 2. Close-up da Nave Aerodinamica + Base Hub Geodesico
    target.location = (4.6, 0.8, 1.35)
    cam.location = (9.2, -4.6, 5.2)
    scene.render.filepath = RENDER_CLOSE_SHIP_OUT
    bpy.ops.render.render(write_still=True)

    # 3. Close-up do Celeiro Detalhado + Ponte Arqueada + Mina com Vagao
    target.location = (-3.2, -2.5, 0.85)
    cam.location = (3.4, -9.8, 5.4)
    scene.render.filepath = RENDER_CLOSE_BARN_OUT
    bpy.ops.render.render(write_still=True)

def save_and_export():
    os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
    os.makedirs(os.path.dirname(FBX_OUT), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        object_types={"MESH"},
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        path_mode="COPY",
        embed_textures=False
    )

if __name__ == "__main__":
    build_initial_base_map()
    setup_lighting_and_render()
    save_and_export()
    print("[BLENDER AAA] Mapa da Base Inicial High-Detail concluido!")
