import bpy
import bmesh
import math
import mathutils
import os
import glob
import numpy as np

# ==============================================================================
# PLANET DISCOVER - UPGRADE AAA DE TEXTURAS PBR (ALBEDO + NORMAL MAP) E
# RESOLUÇÃO GEOMÉTRICA / UVs DE TODAS AS CONSTRUÇÕES PARA UNITY URP & WEBGL!
# ==============================================================================

TEX_SRC = r"z:\Planet Discover\BlenderSource\Textures"
TEX_NEWS = r"z:\Planet Discover\BlenderSource\Textures\news"
BLEND_DIR = r"z:\Planet Discover\BlenderSource\Assets"
UNITY_PBR_DIR = r"z:\Planet Discover\Game\Assets\Resources\Textures\PBR"
UNITY_MODELS_ROOT = r"z:\Planet Discover\Game\Assets\Resources\Models"

os.makedirs(UNITY_PBR_DIR, exist_ok=True)


def find_tex(pattern_primary, pattern_fallback=""):
    for folder, pat in [(TEX_SRC, pattern_primary), (TEX_NEWS, pattern_fallback or pattern_primary)]:
        if not pat:
            continue
        m = glob.glob(os.path.join(folder, pat))
        if m:
            return m[0]
    return ""


def generate_albedo_and_normal_map(src_path, out_stem, size_albedo=1024, size_normal=512, normal_strength=2.4, make_normal=True):
    """
    Carrega uma textura de alta resolução, salva uma versão WebGL AAA (1024x1024)
    em Assets/Resources/Textures/PBR/<out_stem>.jpg e gera um Tangent-Space Normal Map
    real via gradiente Sobel (512x512) em <out_stem>_normal.png!
    """
    if not src_path or not os.path.exists(src_path):
        print(f"[SKIP] Textura não encontrada para {out_stem}")
        return

    out_albedo = os.path.join(UNITY_PBR_DIR, f"{out_stem}.jpg")
    out_normal = os.path.join(UNITY_PBR_DIR, f"{out_stem}_normal.png")

    img = bpy.data.images.load(src_path, check_existing=False)
    img.scale(size_albedo, size_albedo)

    scene = bpy.context.scene
    scene.render.image_settings.file_format = 'JPEG'
    scene.render.image_settings.quality = 88
    img.save_render(out_albedo, scene=scene)
    print(f"[PBR ALBEDO] {out_stem}.jpg ({size_albedo}x{size_albedo})")

    if make_normal:
        # Gera Normal Map tangente nítido com filtro Sobel circular (seamless tiling!)
        img.scale(size_normal, size_normal)
        w, h = img.size
        px = np.array(img.pixels[:], dtype=np.float32).reshape((h, w, 4))
        lum = 0.299 * px[:, :, 0] + 0.587 * px[:, :, 1] + 0.114 * px[:, :, 2]

        # Sobel seamless (usando np.roll para manter 100% tileable sem emendas!)
        tl = np.roll(np.roll(lum,  1, axis=0),  1, axis=1)
        tc = np.roll(lum,          1, axis=0)
        tr = np.roll(np.roll(lum,  1, axis=0), -1, axis=1)
        ml = np.roll(lum,          1, axis=1)
        mr = np.roll(lum,         -1, axis=1)
        bl = np.roll(np.roll(lum, -1, axis=0),  1, axis=1)
        bc = np.roll(lum,         -1, axis=0)
        br = np.roll(np.roll(lum, -1, axis=0), -1, axis=1)

        dx = (tr + 2.0 * mr + br) - (tl + 2.0 * ml + bl)
        dy = (bl + 2.0 * bc + br) - (tl + 2.0 * tc + tr)

        nx = -dx * normal_strength
        ny = -dy * normal_strength
        nz = np.ones_like(nx)
        inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
        nx = (nx * inv_len) * 0.5 + 0.5
        ny = (ny * inv_len) * 0.5 + 0.5
        nz = (nz * inv_len) * 0.5 + 0.5

        n_rgba = np.ones((h, w, 4), dtype=np.float32)
        n_rgba[:, :, 0] = np.clip(nx, 0.0, 1.0)
        n_rgba[:, :, 1] = np.clip(ny, 0.0, 1.0)
        n_rgba[:, :, 2] = np.clip(nz, 0.0, 1.0)

        n_img = bpy.data.images.new(f"{out_stem}_normal", width=w, height=h, alpha=False)
        n_img.colorspace_settings.name = 'Non-Color'
        n_img.pixels[:] = n_rgba.ravel()
        n_img.filepath_raw = out_normal
        n_img.file_format = 'PNG'
        n_img.save()
        bpy.data.images.remove(n_img)
        print(f"[PBR NORMAL] {out_stem}_normal.png ({w}x{h})")

    bpy.data.images.remove(img)


def install_all_aaa_pbr_textures():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # 1. Texturas de Terreno & Biomas AAA (1024x1024 + Normal Maps 512x512)
    catalog = [
        ("ground_grass",      "*Seamless_green_grass*",           2.2, True),
        ("ground_soil",       "*Seamless_game_soil*",             2.6, True),
        ("ground_irrigated",  "*Plowed_farmland_soil*",           3.0, True),
        ("ground_sand",       "*Golden_desert_sand_dunes*",       2.0, True),
        ("ground_water",      "*Tropical_ocean_water_surface*",   1.8, True),
        ("ground_rock",       "*Basalt_rock_with_crystalline*",   3.2, True),
        ("ground_snow",       "*Alpine_snow_game*",               1.8, True),
        ("ground_ice",        "*Seamless_glacier_ice*",           2.2, True),
        ("ground_mud",        "*Seamless_swamp_mud*",             2.4, True),
        ("ground_asphalt",    "*Dark_charcoal_sci-fi_city*",      2.5, True),
        ("ground_wood_path",  "*Cedar_wood_planks*",              2.8, True),
        ("ground_crystal",    "*Glowing_magic_crystal*",          2.4, True),
        ("ground_terracotta", "*Seamless_terracotta_rock*",       3.0, True),

        # 2. Texturas de Construções, Naves, Árvores e Props AAA
        ("mat_titanium_hull", "*Spacecraft_hull_armor_plating*",  2.8, True),
        ("mat_gunmetal_steel","*Gunmetal_steel_plating*",         3.0, True),
        ("mat_slate_armor",   "*Dark_blue-gray_quarry_slate*",    2.8, True),
        ("mat_copper_roof",   "*Chestnut_and_copper_roof*",       3.2, True),
        ("mat_wood_cedar",    "*Cedar_wood_planks*",              2.8, True),
        ("mat_crystal_energy","*Glowing_magic_crystal*",          2.4, True),
        ("mat_tree_bark",     "*Pine_tree_bark_texture*",         3.4, True),
        ("mat_tree_needles",  "*Seamless_pine_needles*",          2.6, True),
        ("mat_basalt_ore",    "*Basalt_rock_with_crystalline*",   3.4, True),
        ("mat_concrete",      "*Weathered_concrete_slabs*",       2.6, True),
        ("mat_fabric_royal",  "*Blue_woven_fabric_tunic*",        2.2, True),
        ("mat_alien_chitin",  "*Alien_chitin_texture*",           2.8, True),

        # 3. Panoramas de Céu AAA (sem normal map)
        ("sky_alien_day",     "*Vibrant_alien_planet_sky*",       0.0, False),
        ("sky_cosmic_night",  "*Cosmic_night_sky_with_auroras*",  0.0, False),
    ]

    for stem, pat, n_str, mk_norm in catalog:
        src = find_tex(pat)
        generate_albedo_and_normal_map(src, stem, size_albedo=1024, size_normal=512, normal_strength=n_str, make_normal=mk_norm)


def apply_triplanar_world_box_uvs(mesh_obj, tile_meters=1.35):
    """
    Gera UVs limpas de projeção cúbica (Box Projection) em escala mundial real (1.35m)
    para cada polígono do objeto, eliminando 100% texturas esticadas ou sem UV na Unity!
    """
    mesh = mesh_obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data

    inv_tile = 1.0 / max(0.25, tile_meters)
    for poly in mesh.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            vi = mesh.loops[li].vertex_index
            co = mesh.vertices[vi].co
            if az >= ax and az >= ay:
                u, v = co.x * inv_tile, co.y * inv_tile
            elif ax >= ay and ax >= az:
                u, v = co.y * inv_tile, co.z * inv_tile
            else:
                u, v = co.x * inv_tile, co.z * inv_tile
            uv_layer[li].uv = (u, v)


def upgrade_building_blend_resolution_and_reexport(blend_name, out_targets, allow_subsurf=True):
    """
    Abre o arquivo .blend da construção/prop, aumenta a resolução geométrica de forma
    inteligente (Bevel suave + Subdivision controlada respeitando orçamento WebGL),
    projeta UVs perfeitas sem distorção em todas as faces, garante Auto-Smooth AAA
    e reexporta para Unity (.fbx)!
    """
    blend_path = os.path.join(BLEND_DIR, f"{blend_name}.blend")
    if not os.path.exists(blend_path):
        print(f"[SKIP BLEND] {blend_path} não existe")
        return

    bpy.ops.wm.open_mainfile(filepath=blend_path)
    total_tris = 0

    for obj in list(bpy.data.objects):
        if obj.type != 'MESH' or obj.data is None:
            continue

        # Remove modifiers antigos que possam estourar contagem ou duplicar
        bpy.context.view_layer.objects.active = obj
        mesh = obj.data
        poly_count = len(mesh.polygons)

        # Aplica bevel + subsurf moderado apenas onde melhora a silhueta sem pesar no WebGL
        has_bevel = any(m.type == 'BEVEL' for m in obj.modifiers)
        has_sub = any(m.type == 'SUBSURF' for m in obj.modifiers)

        if not has_bevel and poly_count < 1200:
            bev = obj.modifiers.new(name="AAA_Bevel", type='BEVEL')
            bev.width = 0.012
            bev.segments = 2
            bev.limit_method = 'ANGLE'
            bev.angle_limit = math.radians(32.0)

        if allow_subsurf and not has_sub and poly_count < 650:
            sub = obj.modifiers.new(name="AAA_Subsurf", type='SUBSURF')
            sub.levels = 1
            sub.render_levels = 1

        # Aplica todos os modifiers para assar a alta resolução real na malha
        deps = bpy.context.evaluated_depsgraph_get()
        eval_obj = obj.evaluated_get(deps)
        new_mesh = bpy.data.meshes.new_from_object(eval_obj)
        for mod in list(obj.modifiers):
            obj.modifiers.remove(mod)
        old_mesh = obj.data
        obj.data = new_mesh
        if old_mesh.users == 0:
            bpy.data.meshes.remove(old_mesh)

        # Suavização AAA com Auto-Smooth 42° + Recálculo de normais + UVs de projeção cúbica limpa!
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(obj.data)
        bm.free()

        for p in obj.data.polygons:
            p.use_smooth = True
        obj.data.use_auto_smooth = True
        obj.data.auto_smooth_angle = math.radians(42.0)

        apply_triplanar_world_box_uvs(obj, tile_meters=1.35)
        obj.data.update()
        total_tris += len(obj.data.polygons)

    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    for rel_folder, fbx_stem in out_targets:
        out_fbx = os.path.join(UNITY_MODELS_ROOT, rel_folder, f"{fbx_stem}.fbx")
        os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
        # Seleciona apenas malhas (sem câmeras/luzes)
        bpy.ops.object.select_all(action='DESELECT')
        for o in bpy.data.objects:
            if o.type == 'MESH':
                o.select_set(True)
        bpy.ops.export_scene.fbx(
            filepath=out_fbx,
            use_selection=True,
            bake_anim=False,
            object_types={'MESH'},
            mesh_smooth_type='FACE',
            use_mesh_modifiers=True,
            add_leaf_bones=False
        )
        print(f"[AAA MESH EXPORTED] {rel_folder}/{fbx_stem}.fbx (~{total_tris} faces, UV+Smooth AAA)")


if __name__ == "__main__":
    install_all_aaa_pbr_textures()

    assets_to_upgrade = [
        ("base_hub", [("Buildings", "base_hub"), ("Buildings", "mothership_hq_landed")], True),
        ("mothership_droplet_flight", [("Buildings", "mothership_droplet_flight")], True),
        ("starship_pad", [("Buildings", "starship_pad")], True),
        ("planetary_mine", [("Buildings", "planetary_mine")], True),
        ("starship_factory", [("Buildings", "starship_factory"), ("Buildings", "barracks_factory")], True),
        ("barn_building", [("Buildings", "barn_building")], True),
        ("collector_concept_01_spider_rover", [("Props", "collector_concept_01_spider_rover")], True),
        ("resource_source_metals", [("Props", "resource_source_metals")], True),
        ("resource_source_organics", [("Props", "resource_source_organics")], True),
        ("ore_pile_unit", [("Props", "ore_pile_unit")], False),
        ("tree", [("Props", "tree")], False),
        ("CrystalCluster", [("Props", "CrystalCluster")], False),
    ]
    for blend_name, targets, sub in assets_to_upgrade:
        upgrade_building_blend_resolution_and_reexport(blend_name, targets, allow_subsurf=sub)

    print("[BLENDER AAA] TODAS AS TEXTURAS PBR (ALBEDO+NORMAL) E CONSTRUCOES HIGH-RES EXPORTADAS COM SUCESSO!")
