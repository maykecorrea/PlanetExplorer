import json
import math
import os
import bpy
import bmesh
from mathutils import Vector

# ==============================================================================
# PLANET DISCOVER — CAPÍTULO I: KHAR-DÛN (TERRA DE VALERIUS KORR)
# Gerador Blender 3.3.21 LTS dos DOIS TABULEIROS 3D OFICIAIS COM SOCKETS/ÂNCORAS:
#   MAPA 1: chapter01_map1_khardun_surface.fbx
#           Cratera da Nave -> Trilha de Destroços -> Batalha 1 (3 Fracos)
#           -> Batalha 2 (4 Fortes) -> Entrada da Caverna (Valerius Korr)
#   MAPA 2: chapter01_map2_khardun_cavern.fbx
#           Escadaria Iluminada -> Clareira Redonda -> Pista no Chão
#           -> 4 Pilares de Luz (4 lados, ordem Direita -> Esquerda)
#           -> Abismo (Ponte Caída) -> Altar do Fragmento 1 (Cristal da Matéria)
#
# Conversão Unity (ux, uy, uz) -> Blender (bx=-ux, by=-uz, bz=uy)
# compatível 100% com export_scene.fbx (-Z Forward, Y Up).
# ==============================================================================

PROJECT_ROOT = r"d:\Planet Discover"
PBR_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Textures", "PBR")
ASSETS_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Assets")
ENV_FBX_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Environment")
MANIFEST_OUT = os.path.join(ASSETS_DIR, "chapter01_khardun_sockets_manifest.json")

os.makedirs(ASSETS_DIR, exist_ok=True)
os.makedirs(ENV_FBX_DIR, exist_ok=True)

BASE_Y = 0.45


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


def fbm(x, z, octaves=3):
    val = 0.0
    amp = 0.5
    freq = 1.0
    for _ in range(octaves):
        val += amp * value_noise(x * freq, z * freq)
        freq *= 2.05
        amp *= 0.5
    return val


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_pbr_material(name, tex_filename, tint=(1.0, 1.0, 1.0, 1.0), metallic=0.05, roughness=0.82,
                      emission_color=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_path = os.path.join(PBR_DIR, tex_filename) if tex_filename else ""
    if tex_path and os.path.exists(tex_path):
        img = bpy.data.images.load(tex_path, check_existing=True)
        tex_node = nodes.new("ShaderNodeTexImage")
        tex_node.image = img
        mix = nodes.new("ShaderNodeMixRGB")
        mix.blend_type = "MULTIPLY"
        mix.inputs["Fac"].default_value = 1.0
        mix.inputs["Color2"].default_value = tint
        links.new(tex_node.outputs["Color"], mix.inputs["Color1"])
        links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = tint

    if emission_color is not None and emission_strength > 0.0:
        bsdf.inputs["Emission"].default_value = (emission_color[0], emission_color[1], emission_color[2], 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    return mat


def create_socket_empty(name, ux, uy, uz, parent_col, yaw_deg=0.0, size=0.8):
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_type = "ARROWS"
    emp.empty_display_size = size
    emp.location = u2b(ux, uy, uz)
    emp.rotation_euler = (0.0, 0.0, math.radians(-yaw_deg))
    parent_col.objects.link(emp)
    return {"name": name, "x": round(ux, 3), "y": round(uy, 3), "z": round(uz, 3), "yaw": round(yaw_deg, 1)}


def build_box_mesh(name, ux, uy, uz, sx, sy, sz, mat, col, rot_z_deg=0.0, rot_x_deg=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= sx
        v.co.y *= sz
        v.co.z *= sy
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            loop[uv_layer].uv = (co.x * 0.25 + co.y * 0.15, co.z * 0.25 + co.y * 0.15)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = u2b(ux, uy, uz)
    obj.rotation_euler = (math.radians(rot_x_deg), 0.0, math.radians(-rot_z_deg))
    obj.data.materials.append(mat)
    col.objects.link(obj)
    return obj


def build_cylinder_mesh(name, ux, uy, uz, radius_bottom, radius_top, height, segments, mat, col):
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=radius_bottom,
        radius2=radius_top,
        depth=height,
    )
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            loop[uv_layer].uv = (co.x * 0.35 + 0.5, co.y * 0.35 + co.z * 0.25 + 0.5)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = u2b(ux, uy + height * 0.5, uz)
    obj.data.materials.append(mat)
    col.objects.link(obj)
    return obj


# ==============================================================================
# MAPA 1 — SUPERFÍCIE DE KHAR-DÛN (QUEDA DA NAVE -> TRILHA -> CAVERN ENTRANCE)
# ==============================================================================

def map1_trail_center_x(uz):
    """Curva orgânica da trilha da nave caída (-24) até a caverna (+26)."""
    if uz <= -16.0:
        return 0.0
    if uz >= 20.0:
        return 0.0
    t = (uz + 16.0) / 36.0
    return -2.4 * math.sin(t * math.pi * 2.0)


def sample_map1_height(ux, uz):
    cx = map1_trail_center_x(uz)
    dist_trail = abs(ux - cx)

    # Largura generosa nas clareiras (Cratera, Batalha 1, Batalha 2, Pátio Valerius)
    half_width = 5.4
    if -27.0 <= uz <= -17.0:
        half_width = 9.2
    elif -11.5 <= uz <= -1.5:
        half_width = 8.4
    elif 4.5 <= uz <= 14.5:
        half_width = 8.8
    elif 18.0 <= uz <= 28.0:
        half_width = 9.0

    # Distância radial para suavizar transições
    canyon_t = smoothstep(half_width, half_width + 7.5, dist_trail)

    # Parede da montanha da caverna atrás de uz > 27.5
    north_wall_t = smoothstep(26.8, 33.5, uz)
    # Borda sul atrás da nave caída
    south_rim_t = smoothstep(-27.0, -33.0, uz)

    ridge_noise = fbm(ux * 0.09 + 4.1, uz * 0.09 - 2.3, 3)
    crater_dip = 0.0
    d_crater = math.hypot(ux - 0.0, uz + 24.0)
    if d_crater < 7.0:
        crater_dip = -0.32 * (1.0 - smoothstep(2.0, 7.0, d_crater))

    y = BASE_Y + crater_dip
    y += canyon_t * (4.6 + ridge_noise * 4.2)
    y += north_wall_t * (7.5 + ridge_noise * 3.8)
    y += south_rim_t * (3.2 + ridge_noise * 2.2)

    # Micro relevo suave apenas fora da faixa central caminhável
    if dist_trail > half_width * 0.85:
        y += (ridge_noise - 0.5) * 0.25

    return y


def build_map1_khardun_surface():
    clear_scene()
    col = bpy.context.scene.collection

    mat_iron_ground = make_pbr_material("Mat_KharDun_IronGround", "ground_terracotta.jpg", tint=(0.76, 0.54, 0.44, 1.0), roughness=0.88)
    mat_canyon_rock = make_pbr_material("Mat_KharDun_CanyonRock", "mat_basalt_ore.jpg", tint=(0.45, 0.42, 0.44, 1.0), roughness=0.90)
    mat_trail_path = make_pbr_material("Mat_KharDun_TrailBedrock", "ground_pbr_03_crystal_vein_bedrock.jpg", tint=(0.68, 0.58, 0.52, 1.0), roughness=0.84)
    mat_cave_arch = make_pbr_material("Mat_KharDun_CaveArch", "mat_slate_armor.jpg", tint=(0.30, 0.30, 0.34, 1.0), metallic=0.18, roughness=0.72)
    mat_portal_dark = make_pbr_material("Mat_KharDun_CaveDarkPortal", None, tint=(0.03, 0.03, 0.05, 1.0), roughness=0.98)
    mat_rune_cyan = make_pbr_material("Mat_KharDun_RuneCyan", "mat_crystal_energy.jpg", tint=(0.18, 0.82, 0.96, 1.0),
                                      emission_color=(0.15, 0.78, 0.98), emission_strength=2.2)

    # 1. Malha de terreno principal (56m x 72m, grid 76 x 96)
    nx, nz = 76, 96
    min_x, max_x = -28.0, 28.0
    min_z, max_z = -34.0, 36.0
    bm = bmesh.new()
    verts = [[None] * (nx + 1) for _ in range(nz + 1)]
    for iz in range(nz + 1):
        uz = min_z + (max_z - min_z) * (iz / nz)
        for ix in range(nx + 1):
            ux = min_x + (max_x - min_x) * (ix / nx)
            uy = sample_map1_height(ux, uz)
            verts[iz][ix] = bm.verts.new(u2b(ux, uy, uz))
    bm.verts.ensure_lookup_table()

    uv_layer = bm.loops.layers.uv.new("UVMap")
    for iz in range(nz):
        for ix in range(nx):
            v00 = verts[iz][ix]
            v10 = verts[iz][ix + 1]
            v11 = verts[iz + 1][ix + 1]
            v01 = verts[iz + 1][ix]
            face = bm.faces.new((v00, v01, v11, v10))
            cx_b = (v00.co.x + v11.co.x) * 0.5
            cy_b = (v00.co.y + v11.co.y) * 0.5
            avg_y = (v00.co.z + v10.co.z + v11.co.z + v01.co.z) * 0.25
            ux_mid = -cx_b
            uz_mid = -cy_b
            dist_tr = abs(ux_mid - map1_trail_center_x(uz_mid))
            if avg_y > BASE_Y + 1.35:
                face.material_index = 1  # Canyon rock
            elif dist_tr < 3.6 and -24.0 <= uz_mid <= 26.0:
                face.material_index = 2  # Trail bedrock
            else:
                face.material_index = 0  # Iron ground
            for loop in face.loops:
                co = loop.vert.co
                loop[uv_layer].uv = (co.x * 0.14, co.y * 0.14)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    terrain_mesh = bpy.data.meshes.new("Map1_KharDun_Terrain")
    bm.to_mesh(terrain_mesh)
    bm.free()
    terrain_obj = bpy.data.objects.new("Map1_KharDun_Terrain", terrain_mesh)
    terrain_obj.data.materials.append(mat_iron_ground)
    terrain_obj.data.materials.append(mat_canyon_rock)
    terrain_obj.data.materials.append(mat_trail_path)
    col.objects.link(terrain_obj)

    # 2. Arco Monumental da Entrada da Caverna ao Norte (uz = 26.8)
    build_box_mesh("CaveEntrance_PillarLeft", -3.6, BASE_Y + 3.2, 26.8, 2.2, 6.6, 3.2, mat_cave_arch, col, rot_z_deg=6.0)
    build_box_mesh("CaveEntrance_PillarRight", 3.6, BASE_Y + 3.2, 26.8, 2.2, 6.6, 3.2, mat_cave_arch, col, rot_z_deg=-6.0)
    build_box_mesh("CaveEntrance_LintelTop", 0.0, BASE_Y + 6.4, 26.8, 9.8, 2.2, 3.8, mat_cave_arch, col)
    build_box_mesh("CaveEntrance_DarkInterior", 0.0, BASE_Y + 2.9, 27.6, 5.4, 5.8, 0.9, mat_portal_dark, col)
    build_box_mesh("CaveEntrance_RuneStripLeft", -2.55, BASE_Y + 2.8, 25.25, 0.25, 4.8, 0.25, mat_rune_cyan, col)
    build_box_mesh("CaveEntrance_RuneStripRight", 2.55, BASE_Y + 2.8, 25.25, 0.25, 4.8, 0.25, mat_rune_cyan, col)

    # 3. Plataforma sutil da cratera e marcações das 2 zonas de batalha
    build_cylinder_mesh("CrashZone_RimMarker", 0.0, BASE_Y - 0.14, -24.0, 6.4, 6.0, 0.16, 24, mat_cave_arch, col)
    build_cylinder_mesh("ValeriusMeditationPad", 0.0, BASE_Y - 0.05, 22.8, 2.6, 2.3, 0.14, 16, mat_cave_arch, col)

    # 4. Sockets Oficiais (Gameplay + Assets novos) & Âncoras CENARIO
    sockets = []
    # Gameplay & Story Sockets
    sockets.append(create_socket_empty("Socket_CrashedShip", 0.0, BASE_Y, -24.0, col, yaw_deg=22.0, size=1.6))
    sockets.append(create_socket_empty("Socket_HeroSpawn_CrashExit", 0.0, BASE_Y, -18.5, col, yaw_deg=0.0, size=1.0))
    sockets.append(create_socket_empty("Socket_Checkpoint_Crash", 4.4, BASE_Y, -20.5, col, yaw_deg=0.0, size=1.0))

    # Destroços da nave espalhados na trilha
    wreckage_coords = [
        (-4.5, -16.8, 35.0),
        (3.8, -14.5, -48.0),
        (-3.2, -10.2, 18.0),
        (3.6, -8.4, 112.0),
        (-1.2, -6.4, 65.0),  # Pilha principal da Batalha 1
        (-4.8, 1.5, -24.0),
        (4.2, 4.2, 82.0),
        (-3.5, 15.8, -60.0),
    ]
    for i, (wx, wz, wyaw) in enumerate(wreckage_coords, start=1):
        sockets.append(create_socket_empty(f"Socket_Wreckage_{i:02d}", wx, BASE_Y, wz, col, yaw_deg=wyaw, size=0.9))

    # Batalha 1 — 3 Batedores Fracos saqueando escombros
    sockets.append(create_socket_empty("Socket_Battle1_Trigger", -1.5, BASE_Y, -6.5, col, yaw_deg=0.0, size=1.4))
    sockets.append(create_socket_empty("Socket_Battle1_Enemy_01", -4.2, BASE_Y, -5.2, col, yaw_deg=165.0, size=0.9))
    sockets.append(create_socket_empty("Socket_Battle1_Enemy_02", -1.2, BASE_Y, -4.4, col, yaw_deg=180.0, size=0.9))
    sockets.append(create_socket_empty("Socket_Battle1_Enemy_03", 1.8, BASE_Y, -5.6, col, yaw_deg=-160.0, size=0.9))

    # Batalha 2 — 4 Batedores Fortes (total = 7 batedores citados por Valerius Korr!)
    sockets.append(create_socket_empty("Socket_Battle2_Trigger", 2.0, BASE_Y, 9.5, col, yaw_deg=0.0, size=1.4))
    sockets.append(create_socket_empty("Socket_Battle2_Enemy_01", -1.8, BASE_Y, 10.5, col, yaw_deg=155.0, size=1.0))
    sockets.append(create_socket_empty("Socket_Battle2_Enemy_02", 1.2, BASE_Y, 12.2, col, yaw_deg=180.0, size=1.0))
    sockets.append(create_socket_empty("Socket_Battle2_Enemy_03", 4.6, BASE_Y, 11.4, col, yaw_deg=-155.0, size=1.0))
    sockets.append(create_socket_empty("Socket_Battle2_Enemy_04", 5.5, BASE_Y, 8.8, col, yaw_deg=-125.0, size=1.0))

    # Encontro com Valerius Korr & Entrada da Caverna
    sockets.append(create_socket_empty("Socket_ValeriusKorr_Gate", 0.0, BASE_Y, 22.8, col, yaw_deg=180.0, size=1.2))
    sockets.append(create_socket_empty("Socket_CaveEntrance_Arch", 0.0, BASE_Y, 26.8, col, yaw_deg=180.0, size=1.5))
    sockets.append(create_socket_empty("Socket_CaveEntrance_Portal", 0.0, BASE_Y, 25.8, col, yaw_deg=180.0, size=1.3))

    # Âncoras que recebem automaticamente os modelos de BlenderSource/CENARIO
    rock_anchors = [
        (-9.5, -23.0), (9.5, -22.5), (-8.8, -14.5), (8.2, -13.0),
        (-9.6, -5.5), (7.8, -4.8), (-7.2, 2.0), (8.4, 3.0),
        (-8.6, 10.2), (10.4, 11.0), (-7.8, 19.0), (8.2, 19.5),
        (-7.4, 25.5), (7.4, 25.5),
    ]
    for i, (ax, az) in enumerate(rock_anchors, start=1):
        ay = sample_map1_height(ax, az)
        sockets.append(create_socket_empty(f"Anchor_CENARIO_Rock_{i:02d}", ax, ay, az, col, yaw_deg=(i * 47) % 360, size=0.8))

    crystal_anchors = [
        (-7.4, -20.0), (7.6, -18.5), (-6.8, -9.8), (6.5, -9.0),
        (-7.8, -1.8), (6.8, 0.5), (-6.2, 7.2), (8.2, 7.6),
        (-6.8, 15.2), (7.2, 15.8), (-5.8, 22.6), (5.8, 22.6),
    ]
    for i, (ax, az) in enumerate(crystal_anchors, start=1):
        ay = sample_map1_height(ax, az)
        sockets.append(create_socket_empty(f"Anchor_CENARIO_OrangeCrystal_{i:02d}", ax, ay, az, col, yaw_deg=(i * 63) % 360, size=0.8))

    dead_tree_anchors = [
        (-8.2, -17.2), (8.6, -15.5), (-8.4, -2.5),
        (7.9, 5.5), (-7.5, 16.8), (7.8, 21.0),
    ]
    for i, (ax, az) in enumerate(dead_tree_anchors, start=1):
        ay = sample_map1_height(ax, az)
        sockets.append(create_socket_empty(f"Anchor_CENARIO_DeadTree_{i:02d}", ax, ay, az, col, yaw_deg=(i * 71) % 360, size=0.9))

    sockets.append(create_socket_empty("Anchor_CENARIO_Platform_01", 4.4, BASE_Y, -20.5, col, yaw_deg=0.0, size=1.0))

    blend_path = os.path.join(ASSETS_DIR, "chapter01_map1_khardun_surface.blend")
    fbx_path = os.path.join(ENV_FBX_DIR, "chapter01_map1_khardun_surface.fbx")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        object_types={"MESH", "EMPTY"},
        mesh_smooth_type="FACE",
        path_mode="COPY",
        embed_textures=False,
    )
    print(f"[OK] Map 1 exported: {fbx_path} ({len(sockets)} sockets/anchors)")
    return sockets


# ==============================================================================
# MAPA 2 — CAVERNA SUBTERRÂNEA DE KHAR-DÛN
# (ESCADARIA -> CLAREIRA REDONDA -> 4 PILARES DE LUZ -> ABISMO -> FRAGMENTO 1)
# ==============================================================================

def sample_map2_height(ux, uz):
    # 1. Escadaria de entrada (uz de -24.0 até -10.5, largura ±3.6m)
    if uz <= -10.5:
        t = smoothstep(-10.5, -22.5, uz)  # 0 no pé da escada, 1 no topo
        stair_y = BASE_Y + t * 2.40
        wall_t = smoothstep(3.6, 7.5, abs(ux))
        return stair_y + wall_t * 6.5

    # 2. Clareira Redonda Principal (centro (0, 0), raio 10.8m)
    d_clearing = math.hypot(ux, uz)
    if d_clearing <= 10.6 and uz <= 9.2:
        return BASE_Y

    # 3. Ilha do Altar do Fragmento 1 (centro (0, 23.0), raio 5.8m)
    d_altar = math.hypot(ux, uz - 23.0)
    if d_altar <= 5.8:
        return BASE_Y

    # 4. Abismo entre a clareira e o altar (uz de 9.2 até 18.2, |ux| < 12)
    if 8.8 <= uz <= 18.4 and abs(ux) <= 12.2:
        chasm_t = smoothstep(8.8, 10.5, uz) * smoothstep(18.4, 16.8, uz)
        return BASE_Y - 6.8 * chasm_t

    # 5. Paredes escuras da caverna ao redor (anfiteatro sem tampar a câmera)
    d_min = min(
        max(0.0, d_clearing - 10.2),
        max(0.0, d_altar - 5.4),
        max(0.0, abs(ux) - 11.0) if 8.8 <= uz <= 18.4 else 99.0,
    )
    wall_t = smoothstep(0.0, 6.2, d_min)
    n = fbm(ux * 0.11 + 2.7, uz * 0.11 + 5.1, 3)
    return BASE_Y + wall_t * (6.8 + n * 4.5)


def build_map2_khardun_cavern():
    clear_scene()
    col = bpy.context.scene.collection

    mat_cave_floor = make_pbr_material("Mat_Cavern_DarkBasaltFloor", "mat_basalt_ore.jpg", tint=(0.24, 0.25, 0.30, 1.0), roughness=0.86)
    mat_cave_wall = make_pbr_material("Mat_Cavern_ObsidianWall", "ground_rock.jpg", tint=(0.14, 0.15, 0.19, 1.0), roughness=0.92)
    mat_stairs = make_pbr_material("Mat_Cavern_StairStone", "mat_slate_armor.jpg", tint=(0.30, 0.32, 0.38, 1.0), metallic=0.14, roughness=0.72)
    mat_abyss = make_pbr_material("Mat_Cavern_AbyssVoid", None, tint=(0.02, 0.03, 0.06, 1.0), roughness=0.98)
    mat_gold_trim = make_pbr_material("Mat_Cavern_AnuGoldTrim", "mat_copper_roof.jpg", tint=(0.88, 0.72, 0.36, 1.0), metallic=0.72, roughness=0.35)
    mat_rune_floor = make_pbr_material("Mat_Cavern_RuneFloorGlow", "mat_crystal_energy.jpg", tint=(0.25, 0.85, 1.0, 1.0),
                                       emission_color=(0.20, 0.78, 1.0), emission_strength=1.8)

    # 1. Malha principal da caverna (44m x 62m)
    nx, nz = 68, 92
    min_x, max_x = -22.0, 22.0
    min_z, max_z = -26.0, 34.0
    bm = bmesh.new()
    verts = [[None] * (nx + 1) for _ in range(nz + 1)]
    for iz in range(nz + 1):
        uz = min_z + (max_z - min_z) * (iz / nz)
        for ix in range(nx + 1):
            ux = min_x + (max_x - min_x) * (ix / nx)
            uy = sample_map2_height(ux, uz)
            verts[iz][ix] = bm.verts.new(u2b(ux, uy, uz))
    bm.verts.ensure_lookup_table()

    uv_layer = bm.loops.layers.uv.new("UVMap")
    for iz in range(nz):
        for ix in range(nx):
            v00 = verts[iz][ix]
            v10 = verts[iz][ix + 1]
            v11 = verts[iz + 1][ix + 1]
            v01 = verts[iz + 1][ix]
            face = bm.faces.new((v00, v01, v11, v10))
            avg_y = (v00.co.z + v10.co.z + v11.co.z + v01.co.z) * 0.25
            if avg_y < BASE_Y - 1.2:
                face.material_index = 2  # Abyss
            elif avg_y > BASE_Y + 2.9:
                face.material_index = 1  # Dark walls
            else:
                face.material_index = 0  # Cave floor
            for loop in face.loops:
                co = loop.vert.co
                loop[uv_layer].uv = (co.x * 0.16, co.y * 0.16)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    cavern_mesh = bpy.data.meshes.new("Map2_KharDun_CavernTerrain")
    bm.to_mesh(cavern_mesh)
    bm.free()
    cavern_obj = bpy.data.objects.new("Map2_KharDun_CavernTerrain", cavern_mesh)
    cavern_obj.data.materials.append(mat_cave_floor)
    cavern_obj.data.materials.append(mat_cave_wall)
    cavern_obj.data.materials.append(mat_abyss)
    col.objects.link(cavern_obj)

    # 2. Escadaria esculpida em 12 degraus reais (uz = -22.5 -> -10.5)
    num_steps = 12
    for s in range(num_steps):
        frac = s / float(num_steps - 1)
        sz = -22.2 + frac * 11.4
        sy = BASE_Y + (1.0 - frac) * 2.35
        build_box_mesh(f"Cavern_StairStep_{s + 1:02d}", 0.0, sy - 0.12, sz, 6.2, 0.26, 1.05, mat_stairs, col)
    # Corrimões/muretas da escadaria
    build_box_mesh("Cavern_StairWall_Left", -3.35, BASE_Y + 1.55, -16.5, 0.55, 2.2, 12.2, mat_cave_wall, col, rot_x_deg=-11.5)
    build_box_mesh("Cavern_StairWall_Right", 3.35, BASE_Y + 1.55, -16.5, 0.55, 2.2, 12.2, mat_cave_wall, col, rot_x_deg=-11.5)

    # 3. Disco Central da Clareira + Placa de Inscrição no Chão + 4 Bases dos Pilares de Luz
    build_cylinder_mesh("Cavern_ClearingCircle", 0.0, BASE_Y - 0.06, 0.0, 9.6, 9.4, 0.10, 32, mat_stairs, col)
    build_box_mesh("Cavern_FloorInscriptionTablet", 0.0, BASE_Y + 0.05, -3.5, 7.6, 0.08, 2.1, mat_rune_floor, col)
    build_cylinder_mesh("Cavern_ConfirmPedestalBase", 0.0, BASE_Y, 1.2, 1.15, 0.95, 0.55, 12, mat_gold_trim, col)

    # 4 Bases dos Pilares (Direita -> Esquerda!)
    pillar_coords = [
        ("Socket_Pillar_01_Right", 6.2, 3.2),
        ("Socket_Pillar_02_MidRight", 2.1, 4.8),
        ("Socket_Pillar_03_MidLeft", -2.1, 4.8),
        ("Socket_Pillar_04_Left", -6.2, 3.2),
    ]
    for pname, px, pz in pillar_coords:
        build_cylinder_mesh(f"Base_{pname}", px, BASE_Y, pz, 1.35, 1.15, 0.30, 8, mat_gold_trim, col)

    # Cabeceiras quebradas da ponte (mostrando que a ponte está caída!)
    build_box_mesh("Cavern_BrokenBridgeStub_South", 0.0, BASE_Y - 0.05, 9.4, 4.2, 0.35, 1.4, mat_stairs, col)
    build_box_mesh("Cavern_BrokenBridgeStub_North", 0.0, BASE_Y - 0.05, 17.6, 4.2, 0.35, 1.4, mat_stairs, col)

    # Plataforma do Altar do Fragmento 1
    build_cylinder_mesh("Cavern_Fragment1AltarBase", 0.0, BASE_Y, 23.0, 4.6, 4.2, 0.25, 24, mat_gold_trim, col)

    # 4. Sockets Oficiais (Gameplay + Puzzle + Assets novos) & Âncoras CENARIO
    sockets = []
    sockets.append(create_socket_empty("Socket_Map2_HeroSpawn", 0.0, BASE_Y + 2.35, -21.5, col, yaw_deg=0.0, size=1.0))
    sockets.append(create_socket_empty("Socket_Map2_ExitPortal", 0.0, BASE_Y + 2.40, -23.4, col, yaw_deg=180.0, size=1.1))

    # Luzes cinematográficas da escadaria
    for i, (lx, ly, lz) in enumerate([(-2.8, 3.4, -20.5), (2.8, 2.8, -17.5), (-2.8, 2.2, -14.5), (2.8, 1.7, -11.5)], start=1):
        sockets.append(create_socket_empty(f"Socket_StairLight_{i:02d}", lx, ly, lz, col, size=0.6))

    # Pista no chão, Pedestal de confirmação e os 4 Pilares (Direita -> Esquerda)
    sockets.append(create_socket_empty("Socket_FloorInscription_Clue", 0.0, BASE_Y + 0.12, -3.5, col, yaw_deg=0.0, size=1.2))
    sockets.append(create_socket_empty("Socket_PuzzleConfirm_Pedestal", 0.0, BASE_Y + 0.55, 1.2, col, yaw_deg=0.0, size=1.0))
    for pname, px, pz in pillar_coords:
        sockets.append(create_socket_empty(pname, px, BASE_Y + 0.30, pz, col, yaw_deg=180.0, size=1.1))

    # Ponte de Luz (desativada até acertar os 4 pilares) + Altar do Fragmento 1
    sockets.append(create_socket_empty("Socket_LightBridge", 0.0, BASE_Y, 13.5, col, yaw_deg=0.0, size=1.5))
    sockets.append(create_socket_empty("Socket_Fragment1_Altar", 0.0, BASE_Y + 0.25, 23.0, col, yaw_deg=180.0, size=1.4))

    # Pontos de queda dos Monstros de Pedra do teto quando o jogador ERRA o puzzle
    for i, (dx, dy, dz) in enumerate([(-4.0, 8.5, -1.0), (0.0, 9.0, 0.5), (4.0, 8.5, -1.0)], start=1):
        sockets.append(create_socket_empty(f"Socket_StoneMonster_Drop_{i:02d}", dx, dy, dz, col, yaw_deg=180.0, size=1.0))

    # Âncoras que recebem automaticamente os modelos de BlenderSource/CENARIO
    cave_rocks = [
        (-9.8, -6.5), (9.8, -6.5), (-10.8, 0.0), (10.8, 0.0),
        (-9.6, 6.2), (9.6, 6.2), (-6.8, 20.5), (6.8, 20.5),
        (-6.2, 26.2), (6.2, 26.2), (-5.5, -13.5), (5.5, -13.5),
    ]
    for i, (ax, az) in enumerate(cave_rocks, start=1):
        ay = sample_map2_height(ax, az)
        sockets.append(create_socket_empty(f"Anchor_CENARIO_CaveRock_{i:02d}", ax, ay, az, col, yaw_deg=(i * 53) % 360, size=0.8))

    cave_crystals = [
        (-8.6, -4.2), (8.6, -4.2), (-9.2, 2.5), (9.2, 2.5),
        (-7.6, 7.2), (7.6, 7.2), (-4.8, 21.5), (4.8, 21.5),
        (-3.8, 25.8), (3.8, 25.8),
    ]
    for i, (ax, az) in enumerate(cave_crystals, start=1):
        ay = sample_map2_height(ax, az)
        sockets.append(create_socket_empty(f"Anchor_CENARIO_CaveCrystal_{i:02d}", ax, ay, az, col, yaw_deg=(i * 67) % 360, size=0.8))

    cave_mushrooms = [
        (-4.2, -11.2), (4.2, -11.2), (-8.2, -2.0), (8.2, -2.0),
        (-7.4, 5.2), (7.4, 5.2), (-4.2, 23.8), (4.2, 23.8),
    ]
    for i, (ax, az) in enumerate(cave_mushrooms, start=1):
        ay = BASE_Y
        sockets.append(create_socket_empty(f"Anchor_CENARIO_CaveMushroom_{i:02d}", ax, ay, az, col, yaw_deg=(i * 41) % 360, size=0.7))

    sockets.append(create_socket_empty("Anchor_CENARIO_AltarPlatform", 0.0, BASE_Y + 0.12, 23.0, col, yaw_deg=0.0, size=1.2))

    blend_path = os.path.join(ASSETS_DIR, "chapter01_map2_khardun_cavern.blend")
    fbx_path = os.path.join(ENV_FBX_DIR, "chapter01_map2_khardun_cavern.fbx")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        object_types={"MESH", "EMPTY"},
        mesh_smooth_type="FACE",
        path_mode="COPY",
        embed_textures=False,
    )
    print(f"[OK] Map 2 exported: {fbx_path} ({len(sockets)} sockets/anchors)")
    return sockets


def main():
    map1_sockets = build_map1_khardun_surface()
    map2_sockets = build_map2_khardun_cavern()

    manifest = {
        "chapter": "Chapter 01 — Khar-Dun (Terra de Valerius Korr)",
        "coordinate_system": "Unity World Meters (Y-Up, TileScale=1.60m, BaseY=0.45m)",
        "map1_surface": {
            "fbx": "Resources/Models/Environment/chapter01_map1_khardun_surface.fbx",
            "blend": "BlenderSource/Assets/chapter01_map1_khardun_surface.blend",
            "sockets": map1_sockets,
        },
        "map2_cavern": {
            "fbx": "Resources/Models/Environment/chapter01_map2_khardun_cavern.fbx",
            "blend": "BlenderSource/Assets/chapter01_map2_khardun_cavern.blend",
            "sockets": map2_sockets,
        },
    }
    with open(MANIFEST_OUT, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    print(f"[OK] Manifest saved: {MANIFEST_OUT}")


if __name__ == "__main__":
    main()
