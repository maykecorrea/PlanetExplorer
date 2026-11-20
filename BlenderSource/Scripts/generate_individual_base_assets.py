import bpy
import bmesh
import math
import mathutils
import os
import random

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS INDIVIDUAL ASSET PIPELINE (CLAY STUDIO AAA)
# Regra de Arquitetura:
# - Cada objeto e 1 asset individual sob medida (.blend + .fbx + print Clay propio)
# - O Mapa da Base Inicial contem APENAS o terreno/ilha e os 7 Slots demarcados
# ==============================================================================

TEX_DIR = r"z:\Planet Discover\BlenderSource\Textures"
BLEND_DIR = r"z:\Planet Discover\BlenderSource\Assets"
FBX_ROOT = r"z:\Planet Discover\Game\Assets\Resources\Models"
PREVIEW_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f"

os.makedirs(BLEND_DIR, exist_ok=True)
os.makedirs(os.path.join(FBX_ROOT, "Environments"), exist_ok=True)
os.makedirs(os.path.join(FBX_ROOT, "Buildings"), exist_ok=True)
os.makedirs(os.path.join(FBX_ROOT, "Props"), exist_ok=True)

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)

def create_clay_or_pbr_mat(name, tex_filename, clay_tone=0.76, roughness=0.48, metallic=0.0, bump_strength=0.22):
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
    ao.inputs["Distance"].default_value = 0.45
    ao.inputs["Color"].default_value = (*lin_clay, 1.0)

    gamma = nodes.new(type="ShaderNodeGamma")
    gamma.location = (0, 200)
    gamma.inputs["Gamma"].default_value = 1.45
    links.new(ao.outputs["Color"], gamma.inputs["Color"])
    links.new(gamma.outputs["Color"], bsdf.inputs["Base Color"])
    return mat

def new_mesh_obj(name, mat, bevel_width=0.025, bevel_segments=3, subsurf_levels=0):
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

def add_cone_to_bmesh(bm, center_bottom, r_bot, r_top, height, sides=14, yaw_deg=0.0, tilt_x_deg=0.0, tilt_y_deg=0.0):
    cx, cy, cz = center_bottom
    yaw = math.radians(yaw_deg)
    rot = mathutils.Euler((math.radians(tilt_x_deg), math.radians(tilt_y_deg), 0.0), 'XYZ').to_matrix()

    def pt(lx, ly, lz):
        v = rot @ mathutils.Vector((lx, ly, lz))
        return (cx + v.x, cy + v.y, cz + v.z)

    bot_verts, top_verts = [], []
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

def add_lofted_fuselage(bm, origin, sections, closed_caps=True):
    ox, oy, oz = origin
    n_pts = 20
    rings = []
    for y_off, z_off, rx, rz, flat_bot in sections:
        ring = []
        for i in range(n_pts):
            ang = (i / float(n_pts)) * math.pi * 2.0
            lx = math.cos(ang) * rx
            lz = math.sin(ang) * rz
            if lz < 0 and flat_bot > 0:
                lz *= (1.0 - flat_bot * 0.55)
            if lz > 0 and abs(lx) < rx * 0.45:
                lz *= 1.06
            ring.append(bm.verts.new((ox + lx, oy + y_off, oz + z_off + lz)))
        rings.append(ring)

    for r_idx in range(len(rings) - 1):
        rA, rB = rings[r_idx], rings[r_idx + 1]
        for i in range(n_pts):
            ni = (i + 1) % n_pts
            bm.faces.new((rA[i], rA[ni], rB[ni], rB[i]))

    if closed_caps:
        bm.faces.new(reversed(rings[0]))
        bm.faces.new(rings[-1])

def add_swept_aerofoil_wing(bm, root_pos, tip_pos, root_chord, tip_chord, root_thick, tip_thick, winglet_h=0.26):
    def profile_pts(cx, cy, cz, chord, thick):
        half_c = chord * 0.5
        t = thick * 0.5
        return [
            (cx, cy - half_c, cz),
            (cx, cy - half_c * 0.45, cz + t * 1.15),
            (cx, cy + half_c * 0.25, cz + t * 0.75),
            (cx, cy + half_c, cz + t * 0.15),
            (cx, cy + half_c, cz - t * 0.15),
            (cx, cy + half_c * 0.25, cz - t * 0.55),
            (cx, cy - half_c * 0.45, cz - t * 0.75),
        ]

    rx, ry, rz = root_pos
    tx, ty, tz = tip_pos
    sign_x = 1.0 if tx >= rx else -1.0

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
        for i in range(n_p):
            ni = (i + 1) % n_p
            if sign_x > 0:
                bm.faces.new((rA[i], rB[i], rB[ni], rA[ni]))
            else:
                bm.faces.new((rA[i], rA[ni], rB[ni], rB[i]))
    if sign_x > 0:
        bm.faces.new(rings[0])
        bm.faces.new(reversed(rings[-1]))
    else:
        bm.faces.new(reversed(rings[0]))
        bm.faces.new(rings[-1])

def add_cylindrical_nacelle(bm, center, length, r_front, r_mid, r_back, nozzle_inset=0.16):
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

def render_studio_turntable_and_export(asset_name, category_sub, cam_loc, target_loc, lens=50, add_ground_disc=True):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.75
    scene.eevee.use_ssr = True
    scene.eevee.taa_render_samples = 48
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    # Salva .blend e exporta .fbx ANTES de adicionar o pedestal de estudio temporario do print!
    blend_path = os.path.join(BLEND_DIR, f"{asset_name}.blend")
    fbx_path = os.path.join(FBX_ROOT, category_sub, f"{asset_name}.fbx")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        object_types={"MESH"},
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        path_mode="COPY",
        embed_textures=False
    )

    # Configura estudio de iluminacao Clay para o print de aprovacao
    world = bpy.data.worlds.new("ClayStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*srgb_to_linear((0.18, 0.20, 0.24)), 1.0)
        bg.inputs["Strength"].default_value = 0.85

    if add_ground_disc:
        mat_stage = create_clay_or_pbr_mat("Mat_StudioStage", "", clay_tone=0.32, roughness=0.75)
        bm_st = bmesh.new()
        add_cone_to_bmesh(bm_st, (0, 0, -0.04), 2.4, 2.35, 0.04, sides=32)
        st_obj, st_mesh = new_mesh_obj("StudioTurntable", mat_stage, bevel_width=0.01, bevel_segments=2)
        finalize_bmesh(bm_st, st_mesh, smooth_faces=True)

    bpy.ops.object.light_add(type="SUN", location=(8, -10, 14), rotation=(math.radians(46), math.radians(16), math.radians(34)))
    sun = bpy.context.active_object
    sun.data.energy = 4.2
    sun.data.color = srgb_to_linear((1.0, 0.98, 0.95))
    sun.data.angle = math.radians(2.5)

    bpy.ops.object.light_add(type="SUN", location=(-8, 8, 10), rotation=(math.radians(-42), math.radians(-22), math.radians(-125)))
    fill = bpy.context.active_object
    fill.data.energy = 1.25
    fill.data.color = srgb_to_linear((0.80, 0.88, 0.98))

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
    scene.render.filepath = os.path.join(PREVIEW_DIR, f"clay_{asset_name}.png")
    bpy.ops.render.render(write_still=True)

# ==============================================================================
# ASSET 1: MAPA DA BASE INICIAL (SOMENTE O TERRENO + OS 7 SLOTS DEMARCADOS)
# ==============================================================================
def build_asset_01_base_map_terrain_only():
    reset_scene()
    mat_grass = create_clay_or_pbr_mat("Mat_ForestGrass", "tex_forest_grass.png", clay_tone=0.78)
    mat_dirt = create_clay_or_pbr_mat("Mat_ForestDirt", "tex_forest_dirt.png", clay_tone=0.58)
    mat_tilled = create_clay_or_pbr_mat("Mat_TilledSoil", "tex_farm_tilled_soil.png", clay_tone=0.48)
    mat_stone = create_clay_or_pbr_mat("Mat_StonePlatform", "tex_quarry_slate.png", clay_tone=0.70)
    mat_slate = create_clay_or_pbr_mat("Mat_MineSlate", "tex_quarry_ore_vein.png", clay_tone=0.60)
    mat_crystal_floor = create_clay_or_pbr_mat("Mat_CrystalFloor", "tex_glacier_ice.png", clay_tone=0.74)
    mat_water = create_clay_or_pbr_mat("Mat_CosmicWater", "tex_ocean_water.png", clay_tone=0.42, roughness=0.15)
    mat_slot_pad = create_clay_or_pbr_mat("Mat_SlotPad", "tex_base_slot_pad.png", clay_tone=0.90, roughness=0.30)
    mat_slot_border = create_clay_or_pbr_mat("Mat_SlotBorder", "tex_crystal_energy.png", clay_tone=0.98, roughness=0.15)
    mat_metal = create_clay_or_pbr_mat("Mat_DarkMetal", "tex_scifi_metal_dark.png", clay_tone=0.45, roughness=0.35)
    mat_pedestal = create_clay_or_pbr_mat("Mat_DioramaPedestal", "tex_desert_sandstone.png", clay_tone=0.64)

    bm_grass, bm_dirt, bm_tilled = bmesh.new(), bmesh.new(), bmesh.new()
    bm_stone, bm_slate, bm_crystal_floor = bmesh.new(), bmesh.new(), bmesh.new()
    bm_water, bm_slot_pad, bm_slot_border = bmesh.new(), bmesh.new(), bmesh.new()
    bm_metal, bm_pedestal = bmesh.new(), bmesh.new()

    add_cone_to_bmesh(bm_pedestal, (0.0, 0.0, -5.0), 2.4, 12.2, 5.0, sides=16, yaw_deg=11.25)

    height_step = 0.48
    farm_slotTiles = {(tx, tz) for tx in range(-2, 1) for tz in range(-1, 2)}

    for tz in range(-8, 9):
        for tx in range(-8, 9):
            if tx == -3 and -4 <= tz <= 1:
                add_box_to_bmesh(bm_water, (tx, tz, 0.12), (0.98, 0.98, 0.24))
                continue

            h_level = 1
            top_bm, sub_bm = bm_grass, bm_dirt
            is_tilled = False

            if tx <= -3 and tz >= 2:
                h_level = 3 if (tx <= -6 and tz >= 5) else 2
                top_bm, sub_bm = bm_slate, bm_stone
            elif tx >= 3 and 1 <= tz <= 5:
                h_level = 2
                top_bm, sub_bm = bm_stone, bm_stone
            elif 0 <= tx <= 2 and 3 <= tz <= 6:
                h_level = 1
                top_bm, sub_bm = bm_stone, bm_dirt
            elif -1 <= tx <= 2 and -7 <= tz <= -5:
                h_level = 2
                top_bm, sub_bm = bm_crystal_floor, bm_stone
            elif (tx, tz) in farm_slotTiles:
                h_level = 1
                top_bm, sub_bm = bm_tilled, bm_dirt
                is_tilled = True
            elif (tz == 0 and -2 <= tx <= 4) or (tx == 3 and -3 <= tz <= 1) or (tx == -2 and tz == 2):
                h_level = 1
                top_bm, sub_bm = bm_dirt, bm_dirt

            top_y = h_level * height_step
            cap_h = 0.14
            sub_h = max(0.08, top_y - cap_h)
            add_box_to_bmesh(sub_bm, (tx, tz, sub_h * 0.5), (0.96, 0.96, sub_h))
            add_box_to_bmesh(top_bm, (tx, tz, sub_h + cap_h * 0.5), (0.98, 0.98, cap_h))

            if is_tilled:
                for i in (-1, 0, 1):
                    add_box_to_bmesh(bm_tilled, (tx, tz + i * 0.26, top_y + 0.03), (0.76, 0.14, 0.06))

    # Os 7 Slots de Construcao 100% Limpos e Demarcados no Mapa da Base
    slots = [
        ("Slot_BaseHub_2x2", 4, -2, 2, 2, 1),
        ("Slot_CosmicBarn_2x2", -5, -5, 2, 2, 1),
        ("Slot_StarshipDock_3x2", 4, 2, 3, 2, 2),
        ("Slot_PlanetaryMine_2x2", -5, 3, 2, 2, 2),
        ("Slot_ArmoryForge_2x2", 1, 4, 2, 2, 1),
        ("Slot_PlanetaryShield_2x2", 0, -6, 2, 2, 2),
    ]
    for slot_id, ox, oz, sw, sh, h_lvl in slots:
        surf_z = h_lvl * height_step
        cx = ox + (sw - 1) * 0.5
        cz = oz + (sh - 1) * 0.5
        ww, hw = sw * 0.95, sh * 0.95
        add_box_to_bmesh(bm_slot_pad, (cx, cz, surf_z + 0.035), (ww, hw, 0.07))
        t = 0.08
        add_box_to_bmesh(bm_slot_border, (cx, cz - hw * 0.46, surf_z + 0.075), (ww * 0.92, t, 0.025))
        add_box_to_bmesh(bm_slot_border, (cx, cz + hw * 0.46, surf_z + 0.075), (ww * 0.92, t, 0.025))
        add_box_to_bmesh(bm_slot_border, (cx - ww * 0.46, cz, surf_z + 0.075), (t, hw * 0.92 - t * 2, 0.025))
        add_box_to_bmesh(bm_slot_border, (cx + ww * 0.46, cz, surf_z + 0.075), (t, hw * 0.92 - t * 2, 0.025))
        for dx in (-1, 1):
            for dz in (-1, 1):
                add_cone_to_bmesh(bm_metal, (cx + dx * ww * 0.46, cz + dz * hw * 0.46, surf_z), 0.09, 0.07, 0.14, sides=10)

    # Moldura do 7º Slot (Estufa / Canteiro Agricola 3x3)
    f_cx, f_cz, f_ww, f_hw, f_sz = -1.0, 0.0, 2.90, 2.90, 1 * height_step
    t = 0.08
    add_box_to_bmesh(bm_slot_border, (f_cx, f_cz - f_hw * 0.47, f_sz + 0.02), (f_ww * 0.94, t, 0.03))
    add_box_to_bmesh(bm_slot_border, (f_cx, f_cz + f_hw * 0.47, f_sz + 0.02), (f_ww * 0.94, t, 0.03))
    add_box_to_bmesh(bm_slot_border, (f_cx - f_ww * 0.47, f_cz, f_sz + 0.02), (t, f_hw * 0.94, 0.03))
    add_box_to_bmesh(bm_slot_border, (f_cx + f_ww * 0.47, f_cz, f_sz + 0.02), (t, f_hw * 0.94, 0.03))

    layers = [
        ("Terrain_GrassCap", bm_grass, mat_grass, 0.038, 2),
        ("Terrain_DirtSubsoil", bm_dirt, mat_dirt, 0.025, 2),
        ("Terrain_TilledFurrows", bm_tilled, mat_tilled, 0.025, 2),
        ("Terrain_StonePlatforms", bm_stone, mat_stone, 0.035, 2),
        ("Terrain_MineSlate", bm_slate, mat_slate, 0.035, 2),
        ("Terrain_CrystalTerrace", bm_crystal_floor, mat_crystal_floor, 0.035, 2),
        ("Terrain_WaterCanal", bm_water, mat_water, 0.015, 1),
        ("Slots_FoundationPads", bm_slot_pad, mat_slot_pad, 0.022, 2),
        ("Slots_RimBorders", bm_slot_border, mat_slot_border, 0.012, 1),
        ("Slots_CornerAnchors", bm_metal, mat_metal, 0.015, 2),
        ("Diorama_IslandPedestal", bm_pedestal, mat_pedestal, 0.08, 2),
    ]
    for name, bm, mat, bw, bseg in layers:
        obj, mesh = new_mesh_obj(name, mat, bevel_width=bw, bevel_segments=bseg)
        finalize_bmesh(bm, mesh, smooth_faces=False)

    render_studio_turntable_and_export(
        "Env_01_InitialBaseMap_Terrain",
        "Environments",
        cam_loc=(14.5, -14.5, 13.5),
        target_loc=(0.0, 0.0, 0.4),
        lens=42,
        add_ground_disc=False
    )

# ==============================================================================
# ASSET 2: NAVE ESPACIAL + DOCA (OBJETO UNICO SOB MEDIDA - HARD-SURFACE AAA)
# ==============================================================================
def build_asset_02_starship_and_dock():
    reset_scene()
    mat_hull = create_clay_or_pbr_mat("Mat_SciFiHullWhite", "tex_scifi_hull_white.png", clay_tone=0.86, roughness=0.28)
    mat_metal = create_clay_or_pbr_mat("Mat_DarkMetal", "tex_scifi_metal_dark.png", clay_tone=0.48, roughness=0.35)
    mat_glass = create_clay_or_pbr_mat("Mat_CockpitGlass", "tex_glacier_ice.png", clay_tone=0.32, roughness=0.12)
    mat_glow = create_clay_or_pbr_mat("Mat_CyanGlow", "tex_crystal_energy.png", clay_tone=0.98, roughness=0.15)

    bm_hull, bm_metal, bm_glass, bm_glow = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()

    # Plataforma de Pouso Octogonal com Rampa e Sapata Hidraulica
    add_cone_to_bmesh(bm_metal, (0, 0, 0.0), 1.38, 1.24, 0.14, sides=8, yaw_deg=22.5)
    add_cone_to_bmesh(bm_hull, (0, 0, 0.14), 1.16, 1.10, 0.04, sides=8, yaw_deg=22.5)

    for lx, ly in ((0.0, -0.62), (-0.42, 0.42), (0.42, 0.42)):
        add_cone_to_bmesh(bm_metal, (lx, ly, 0.18), 0.05, 0.035, 0.28, sides=12, tilt_x_deg=8.0)
        add_box_to_bmesh(bm_metal, (lx, ly, 0.20), (0.18, 0.24, 0.045))

    ship_z = 0.58
    fuselage_sections = [
        (-1.25, -0.06, 0.04, 0.03, 0.2),
        (-1.05, -0.04, 0.18, 0.12, 0.4),
        (-0.72,  0.00, 0.36, 0.24, 0.6),
        (-0.26,  0.04, 0.48, 0.31, 0.7),
        ( 0.28,  0.05, 0.50, 0.33, 0.7),
        ( 0.74,  0.03, 0.42, 0.26, 0.6),
        ( 0.98,  0.02, 0.30, 0.19, 0.5),
    ]
    add_lofted_fuselage(bm_hull, (0, 0, ship_z), fuselage_sections, closed_caps=True)

    canopy_sections = [
        (-0.84, 0.10, 0.08, 0.04, 0.8),
        (-0.62, 0.20, 0.22, 0.16, 0.9),
        (-0.22, 0.25, 0.25, 0.20, 0.9),
        ( 0.10, 0.21, 0.16, 0.12, 0.9),
        ( 0.24, 0.15, 0.05, 0.03, 0.9),
    ]
    add_lofted_fuselage(bm_glass, (0, 0, ship_z), canopy_sections, closed_caps=True)
    # Moldura metalica do parabrisa do canopy
    add_box_to_bmesh(bm_metal, (0, -0.52, ship_z + 0.24), (0.44, 0.05, 0.16), pitch_deg=-28.0)
    add_box_to_bmesh(bm_metal, (0, -0.18, ship_z + 0.34), (0.50, 0.05, 0.14), pitch_deg=5.0)

    spine_sections = [
        (0.08, 0.28, 0.15, 0.12, 0.8),
        (0.48, 0.30, 0.20, 0.15, 0.8),
        (0.88, 0.23, 0.13, 0.09, 0.8),
    ]
    add_lofted_fuselage(bm_metal, (0, 0, ship_z), spine_sections, closed_caps=True)

    # Asas Enflechadas Aerodinamicas + Winglets
    for side in (-1.0, 1.0):
        add_swept_aerofoil_wing(
            bm_hull,
            root_pos=(side * 0.38, 0.02, ship_z - 0.02),
            tip_pos=(side * 1.28, 0.40, ship_z + 0.06),
            root_chord=0.86, tip_chord=0.40,
            root_thick=0.13, tip_thick=0.055,
            winglet_h=0.28
        )
        add_swept_aerofoil_wing(
            bm_metal,
            root_pos=(side * 0.20, 0.68, ship_z + 0.12),
            tip_pos=(side * 0.54, 0.94, ship_z + 0.46),
            root_chord=0.40, tip_chord=0.18,
            root_thick=0.065, tip_thick=0.03,
            winglet_h=0.02
        )
        nx, ny, nz = side * 0.60, 0.22, ship_z - 0.04
        add_cylindrical_nacelle(bm_metal, (nx, ny, nz), length=1.22, r_front=0.17, r_mid=0.21, r_back=0.19, nozzle_inset=0.16)
        add_cone_to_bmesh(bm_glow, (nx, ny + 0.50, nz), 0.13, 0.04, 0.24, sides=16, tilt_x_deg=-90.0)
        add_cone_to_bmesh(bm_glow, (nx, ny - 0.58, nz), 0.13, 0.08, 0.06, sides=16, tilt_x_deg=90.0)

    obj_h, m_h = new_mesh_obj("Starship_Hull", mat_hull, bevel_width=0.015, bevel_segments=2, subsurf_levels=1)
    finalize_bmesh(bm_hull, m_h, smooth_faces=True)
    obj_g, m_g = new_mesh_obj("Starship_Canopy", mat_glass, bevel_width=0.01, bevel_segments=2, subsurf_levels=1)
    finalize_bmesh(bm_glass, m_g, smooth_faces=True)
    obj_m, m_m = new_mesh_obj("Starship_EnginesAndDock", mat_metal, bevel_width=0.015, bevel_segments=2, subsurf_levels=0)
    finalize_bmesh(bm_metal, m_m, smooth_faces=True)
    obj_e, m_e = new_mesh_obj("Starship_ThrusterCores", mat_glow, bevel_width=0.01, bevel_segments=1, subsurf_levels=0)
    finalize_bmesh(bm_glow, m_e, smooth_faces=True)

    render_studio_turntable_and_export(
        "starship_pad",
        "Buildings",
        cam_loc=(3.4, -3.6, 2.3),
        target_loc=(0.0, 0.05, 0.55),
        lens=48,
        add_ground_disc=True
    )

# ==============================================================================
# ASSET 3: BASE HUB GEODESICO (OBJETO UNICO SOB MEDIDA)
# ==============================================================================
def build_asset_03_base_hub():
    reset_scene()
    mat_hull = create_clay_or_pbr_mat("Mat_SciFiHullWhite", "tex_scifi_hull_white.png", clay_tone=0.86, roughness=0.28)
    mat_metal = create_clay_or_pbr_mat("Mat_DarkMetal", "tex_scifi_metal_dark.png", clay_tone=0.46, roughness=0.35)
    mat_glass = create_clay_or_pbr_mat("Mat_VisorGlass", "tex_glacier_ice.png", clay_tone=0.34, roughness=0.12)
    mat_glow = create_clay_or_pbr_mat("Mat_CyanGlow", "tex_crystal_energy.png", clay_tone=0.98, roughness=0.15)

    bm_hull, bm_metal, bm_glass, bm_glow = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()

    add_cone_to_bmesh(bm_metal, (0, 0, 0), 1.12, 1.04, 0.14, sides=16)
    add_cone_to_bmesh(bm_hull, (0, 0, 0.14), 0.98, 0.94, 0.08, sides=16)

    dome_rings = [(0.22, 0.90), (0.68, 0.86), (1.02, 0.74), (1.28, 0.52), (1.46, 0.24)]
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

    for i in range(8):
        ang_deg = i * 45.0 + 22.5
        ang = math.radians(ang_deg)
        add_box_to_bmesh(bm_metal, (math.cos(ang) * 0.88, math.sin(ang) * 0.88, 0.64), (0.11, 0.20, 0.90), yaw_deg=ang_deg + 90.0, pitch_deg=12.0)

    add_box_to_bmesh(bm_metal, (0, -0.88, 0.44), (0.62, 0.36, 0.58))
    add_box_to_bmesh(bm_glass, (0, -1.05, 0.42), (0.44, 0.06, 0.46))
    for step in range(3):
        add_box_to_bmesh(bm_metal, (0, -1.14 - step * 0.12, 0.04 + (2 - step) * 0.04), (0.54, 0.12, 0.05))

    for i in (0, 1, 2):
        ang_deg = i * 90.0
        ang = math.radians(ang_deg)
        add_box_to_bmesh(bm_glass, (math.cos(ang) * 0.86, math.sin(ang) * 0.86, 0.64), (0.10, 0.48, 0.26), yaw_deg=ang_deg)

    add_cone_to_bmesh(bm_metal, (0, 0, 1.46), 0.15, 0.05, 0.58, sides=12)
    add_cone_to_bmesh(bm_hull, (0.15, -0.10, 1.80), 0.04, 0.30, 0.15, sides=16, tilt_x_deg=35.0, tilt_y_deg=-20.0)
    add_cone_to_bmesh(bm_glow, (0, 0, 2.04), 0.12, 0.0, 0.24, sides=12)

    obj_h, m_h = new_mesh_obj("BaseHub_Dome", mat_hull, bevel_width=0.015, bevel_segments=2, subsurf_levels=1)
    finalize_bmesh(bm_hull, m_h, smooth_faces=True)
    obj_m, m_m = new_mesh_obj("BaseHub_RibsAndAirlock", mat_metal, bevel_width=0.018, bevel_segments=2)
    finalize_bmesh(bm_metal, m_m, smooth_faces=False)
    obj_g, m_g = new_mesh_obj("BaseHub_Windows", mat_glass, bevel_width=0.01, bevel_segments=2)
    finalize_bmesh(bm_glass, m_g, smooth_faces=False)
    obj_e, m_e = new_mesh_obj("BaseHub_Beacon", mat_glow, bevel_width=0.01, bevel_segments=1)
    finalize_bmesh(bm_glow, m_e, smooth_faces=True)

    render_studio_turntable_and_export(
        "base_hub",
        "Buildings",
        cam_loc=(3.4, -3.8, 2.6),
        target_loc=(0.0, 0.0, 0.90),
        lens=48,
        add_ground_disc=True
    )

# ==============================================================================
# ASSET 4: CELEIRO COSMICO (OBJETO UNICO SOB MEDIDA)
# ==============================================================================
def build_asset_04_cosmic_barn():
    reset_scene()
    mat_wood = create_clay_or_pbr_mat("Mat_BarnWood", "tex_barn_wood_wall.png", clay_tone=0.74, roughness=0.52)
    mat_roof = create_clay_or_pbr_mat("Mat_BarnRoof", "tex_barn_roof_shingles.png", clay_tone=0.56, roughness=0.55)
    mat_metal = create_clay_or_pbr_mat("Mat_DarkMetal", "tex_scifi_metal_dark.png", clay_tone=0.46, roughness=0.35)
    mat_glow = create_clay_or_pbr_mat("Mat_CyanGlow", "tex_crystal_energy.png", clay_tone=0.96, roughness=0.18)

    bm_wood, bm_roof, bm_metal, bm_glow = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()

    from generate_env_01_base_map import build_detailed_cosmic_barn
    build_detailed_cosmic_barn(bm_wood, bm_roof, bm_metal, bm_glow, (0.0, 0.0, 0.0))

    obj_w, m_w = new_mesh_obj("Barn_WoodWalls", mat_wood, bevel_width=0.018, bevel_segments=2)
    finalize_bmesh(bm_wood, m_w, smooth_faces=False)
    obj_r, m_r = new_mesh_obj("Barn_GambrelRoof", mat_roof, bevel_width=0.022, bevel_segments=2)
    finalize_bmesh(bm_roof, m_r, smooth_faces=False)
    obj_m, m_m = new_mesh_obj("Barn_TimberFrameAndHoist", mat_metal, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_metal, m_m, smooth_faces=False)
    obj_g, m_g = new_mesh_obj("Barn_HoloTrim", mat_glow, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_glow, m_g, smooth_faces=False)

    render_studio_turntable_and_export(
        "barn_building",
        "Buildings",
        cam_loc=(3.6, -3.9, 2.55),
        target_loc=(0.15, 0.0, 0.85),
        lens=48,
        add_ground_disc=True
    )

# ==============================================================================
# ASSET 5: MINA PLANETARIA COM TRILHOS E VAGAO (OBJETO UNICO SOB MEDIDA)
# ==============================================================================
def build_asset_05_planetary_mine():
    reset_scene()
    mat_slate = create_clay_or_pbr_mat("Mat_MineSlate", "tex_quarry_ore_vein.png", clay_tone=0.62, roughness=0.48)
    mat_wood = create_clay_or_pbr_mat("Mat_BarnWood", "tex_barn_wood_wall.png", clay_tone=0.74, roughness=0.52)
    mat_metal = create_clay_or_pbr_mat("Mat_DarkMetal", "tex_scifi_metal_dark.png", clay_tone=0.45, roughness=0.35)
    mat_glow = create_clay_or_pbr_mat("Mat_CyanGlow", "tex_crystal_energy.png", clay_tone=0.96, roughness=0.18)

    bm_slate, bm_wood, bm_metal, bm_glow = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()

    from generate_env_01_base_map import build_industrial_planetary_mine
    build_industrial_planetary_mine(bm_slate, bm_wood, bm_metal, bm_glow, (0.0, 0.0, 0.0))

    obj_s, m_s = new_mesh_obj("Mine_RockMassif", mat_slate, bevel_width=0.025, bevel_segments=2)
    finalize_bmesh(bm_slate, m_s, smooth_faces=False)
    obj_w, m_w = new_mesh_obj("Mine_PortalTimbers", mat_wood, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_wood, m_w, smooth_faces=False)
    obj_m, m_m = new_mesh_obj("Mine_RailsAndCart", mat_metal, bevel_width=0.012, bevel_segments=2)
    finalize_bmesh(bm_metal, m_m, smooth_faces=False)
    obj_g, m_g = new_mesh_obj("Mine_OreCrystals", mat_glow, bevel_width=0.01, bevel_segments=1)
    finalize_bmesh(bm_glow, m_g, smooth_faces=False)

    render_studio_turntable_and_export(
        "planetary_mine",
        "Buildings",
        cam_loc=(3.2, -3.7, 2.35),
        target_loc=(0.0, -0.15, 0.62),
        lens=48,
        add_ground_disc=True
    )

# ==============================================================================
# ASSET 6: PINHEIRO ESTILIZADO (OBJETO UNICO SOB MEDIDA)
# ==============================================================================
def build_asset_06_pine_tree():
    reset_scene()
    mat_bark = create_clay_or_pbr_mat("Mat_TreeBark", "tex_tree_bark.png", clay_tone=0.55, roughness=0.68)
    mat_foliage = create_clay_or_pbr_mat("Mat_TreeFoliage", "tex_tree_foliage.png", clay_tone=0.82, roughness=0.50)

    bm_bark, bm_fol = bmesh.new(), bmesh.new()
    # Tronco com raizes aparentes na base
    add_cone_to_bmesh(bm_bark, (0, 0, 0), 0.22, 0.11, 0.72, sides=10)
    for r_i in range(5):
        ang = math.radians(r_i * 72.0)
        add_cone_to_bmesh(bm_bark, (math.cos(ang) * 0.16, math.sin(ang) * 0.16, 0.0), 0.10, 0.03, 0.28, sides=6, tilt_x_deg=-math.sin(ang)*22, tilt_y_deg=math.cos(ang)*22)

    tiers = [
        (0.52, 0.78, 0.72, 9, 0.0),
        (1.02, 0.64, 0.66, 9, 20.0),
        (1.48, 0.48, 0.58, 8, 40.0),
        (1.88, 0.30, 0.50, 8, 60.0),
    ]
    for z_o, rad, h, s_cnt, y_deg in tiers:
        add_cone_to_bmesh(bm_fol, (0, 0, z_o), rad, 0.03, h, sides=s_cnt, yaw_deg=y_deg)

    obj_b, m_b = new_mesh_obj("Tree_Trunk", mat_bark, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_bark, m_b, smooth_faces=True)
    obj_f, m_f = new_mesh_obj("Tree_FoliageCanopy", mat_foliage, bevel_width=0.025, bevel_segments=2)
    finalize_bmesh(bm_fol, m_f, smooth_faces=False)

    render_studio_turntable_and_export(
        "tree",
        "Props",
        cam_loc=(3.4, -3.7, 2.45),
        target_loc=(0.0, 0.0, 1.15),
        lens=48,
        add_ground_disc=True
    )

# ==============================================================================
# ASSET 7: CLUSTER DE CRISTAIS ENERGETICOS (OBJETO UNICO SOB MEDIDA)
# ==============================================================================
def build_asset_07_crystal_cluster():
    reset_scene()
    mat_rock = create_clay_or_pbr_mat("Mat_StonePlatform", "tex_quarry_slate.png", clay_tone=0.58, roughness=0.55)
    mat_crys = create_clay_or_pbr_mat("Mat_CyanGlow", "tex_crystal_energy.png", clay_tone=0.92, roughness=0.18)

    bm_rock, bm_crys = bmesh.new(), bmesh.new()
    add_cone_to_bmesh(bm_rock, (0, 0, 0), 0.62, 0.42, 0.28, sides=8, yaw_deg=15.0)
    add_cone_to_bmesh(bm_rock, (0.22, -0.16, 0), 0.38, 0.22, 0.22, sides=7, yaw_deg=45.0)

    shards = [
        (0.0, 0.0, 0.14, 0.24, 1.45, 6.0, -5.0),
        (-0.24, 0.14, 0.12, 0.17, 1.02, -16.0, 15.0),
        (0.24, -0.14, 0.12, 0.18, 1.08, 15.0, -18.0),
        (0.14, 0.22, 0.10, 0.13, 0.76, -20.0, -14.0),
        (-0.18, -0.20, 0.08, 0.12, 0.68, 22.0, 16.0),
    ]
    for ox, oy, oz, rad, h, tx, ty in shards:
        add_cone_to_bmesh(bm_crys, (ox, oy, oz), rad, 0.01, h, sides=6, tilt_x_deg=tx, tilt_y_deg=ty)

    obj_r, m_r = new_mesh_obj("Crystal_RockBed", mat_rock, bevel_width=0.02, bevel_segments=2)
    finalize_bmesh(bm_rock, m_r, smooth_faces=False)
    obj_c, m_c = new_mesh_obj("Crystal_FacetedShards", mat_crys, bevel_width=0.015, bevel_segments=2)
    finalize_bmesh(bm_crys, m_c, smooth_faces=False)

    render_studio_turntable_and_export(
        "CrystalCluster",
        "Props",
        cam_loc=(2.9, -3.2, 2.05),
        target_loc=(0.0, 0.0, 0.72),
        lens=48,
        add_ground_disc=True
    )

if __name__ == "__main__":
    import sys
    sys.path.append(os.path.dirname(__file__))
    build_asset_01_base_map_terrain_only()
    build_asset_02_starship_and_dock()
    build_asset_03_base_hub()
    build_asset_04_cosmic_barn()
    build_asset_05_planetary_mine()
    build_asset_06_pine_tree()
    build_asset_07_crystal_cluster()
    print("[BLENDER AAA] Todos os 7 Assets Individuais da Base Inicial modelados, renderizados e exportados!")
