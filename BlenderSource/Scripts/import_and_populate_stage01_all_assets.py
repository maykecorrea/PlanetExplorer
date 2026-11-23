import math
import os
import bpy
import bmesh
from mathutils import Vector

# ==============================================================================
# PLANET DISCOVER — IMPORTAÇÃO, OTIMIZAÇÃO WEBGL & POPULAÇÃO COMPLETA DOS 22 ASSETS 3D
#   - 7 Megaestruturas da Base (BlenderSource/base/*.glb & extracted/*)
#   - 15 Props de Cenário (BlenderSource/CENARIO/*.glb)
# Exporta FBX otimizados + Texturas PBR extraídas para Unity Resources
# e popula os 60 Sockets & Âncoras do Mapa Base da 1ª Fase (Terra Nova)
# ==============================================================================

PROJECT_ROOT = r"d:\Planet Discover"
BASE_SRC_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "base")
CENARIO_SRC_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "CENARIO")

FBX_PROP_OUT_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Stage01Props")
TEX_PROP_OUT_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Textures", "Stage01Props")
STAGE01_BLEND = os.path.join(PROJECT_ROOT, "BlenderSource", "Assets", "stage01_terra_nova_base_map.blend")
STAGE01_POPULATED_BLEND = os.path.join(PROJECT_ROOT, "BlenderSource", "Assets", "stage01_terra_nova_populated.blend")
PREVIEW_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Renders", "Stage01BaseMap")

os.makedirs(FBX_PROP_OUT_DIR, exist_ok=True)
os.makedirs(TEX_PROP_OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)

# Catálogo completo dos 22 assets 3D (.glb) para importar, extrair texturas e converter em .fbx
ASSET_CATALOG = [
    # --- 7 MEGAESTRUTURAS DA BASE ---
    ("base_checkpoint_anu", os.path.join(BASE_SRC_DIR, "CHECKPOINT.glb"), 3.2, 6500, 1024),
    ("base_singularity_mine", os.path.join(BASE_SRC_DIR, "COSMIC MEGA STRUTRE.glb"), 6.2, 8500, 1024),
    ("base_warp_crucible", os.path.join(BASE_SRC_DIR, "CRISOL DE DOBRA.glb"), 5.8, 8000, 1024),
    ("base_singularity_pad", os.path.join(BASE_SRC_DIR, "SINGULARIDADE.glb"), 6.4, 8000, 1024),
    ("base_hangar_crown", os.path.join(BASE_SRC_DIR, "extracted", "COROA DA SINGULARIDADE", "base_basic_pbr.glb"), 6.6, 9000, 1024),
    ("base_cosmic_bonsai", os.path.join(BASE_SRC_DIR, "extracted", "COSMIC BONSAI", "base_basic_pbr.glb"), 6.0, 9000, 1024),
    ("base_sovereign_citadel", os.path.join(BASE_SRC_DIR, "extracted", "2", "base_basic_pbr.glb"), 6.4, 9000, 1024),

    # --- 15 PROPS DE CENÁRIO (FLORA, ROCHAS, CRISTAIS & PLATAFORMA) ---
    ("prop_tree_lush_01", os.path.join(CENARIO_SRC_DIR, "arvore.glb"), 5.4, 3200, 512),
    ("prop_tree_lush_02", os.path.join(CENARIO_SRC_DIR, "ARVORE2.glb"), 4.8, 2800, 512),
    ("prop_tree_ancient_dead", os.path.join(CENARIO_SRC_DIR, "arvore morta.glb"), 4.6, 2800, 512),
    ("prop_mushroom_bio_01", os.path.join(CENARIO_SRC_DIR, "cogumelo.glb"), 1.85, 2200, 512),
    ("prop_mushroom_bio_02", os.path.join(CENARIO_SRC_DIR, "cogumelo2.glb"), 2.10, 2200, 512),
    ("prop_flower_alien_01", os.path.join(CENARIO_SRC_DIR, "flor.glb"), 1.25, 1800, 512),
    ("prop_flower_alien_02", os.path.join(CENARIO_SRC_DIR, "flor2.glb"), 1.35, 1800, 512),
    ("prop_orange_crystal_01", os.path.join(CENARIO_SRC_DIR, "PEDRA-LARANJA.glb"), 2.40, 1800, 512),
    ("prop_orange_crystal_02", os.path.join(CENARIO_SRC_DIR, "PEDRA-LARANJA-2.glb"), 2.10, 1600, 512),
    ("prop_orange_crystal_03", os.path.join(CENARIO_SRC_DIR, "PEDRA-LARANJA-3.glb"), 1.95, 1600, 512),
    ("prop_orange_crystal_04", os.path.join(CENARIO_SRC_DIR, "PEDRA-LARANJA-4.glb"), 2.25, 1600, 512),
    ("prop_orange_crystal_05", os.path.join(CENARIO_SRC_DIR, "PEDRA-LARANJA-5.glb"), 1.80, 1600, 512),
    ("prop_orange_crystal_06", os.path.join(CENARIO_SRC_DIR, "PEDRA-LARANJA-6.glb"), 2.50, 1800, 512),
    ("prop_basalt_boulder", os.path.join(CENARIO_SRC_DIR, "pedra.glb"), 2.60, 2000, 512),
    ("prop_cyberpunk_platform", os.path.join(CENARIO_SRC_DIR, "plataforma-CYBERPUNK.glb"), 4.20, 3500, 512),
]


def extract_and_save_albedo(meshes, asset_id, max_res=512):
    """Extrai a textura BaseColor/Albedo embutida no GLB e salva como PNG otimizado."""
    out_png = os.path.join(TEX_PROP_OUT_DIR, f"{asset_id}_albedo.png")
    best_img = None

    for obj in meshes:
        for slot in obj.material_slots:
            mat = slot.material
            if not mat or not mat.use_nodes:
                continue
            bsdf = None
            for n in mat.node_tree.nodes:
                if n.type == "BSDF_PRINCIPLED":
                    bsdf = n
                    break
            # Procura imagem conectada ao Base Color primeiro
            if bsdf and bsdf.inputs["Base Color"].is_linked:
                from_node = bsdf.inputs["Base Color"].links[0].from_node
                if from_node.type == "TEX_IMAGE" and from_node.image:
                    best_img = from_node.image
                    break
            # Senão pega a primeira imagem não-normal do material
            for n in mat.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    iname = n.image.name.lower()
                    if "normal" not in iname and "rough" not in iname and "metal" not in iname:
                        best_img = n.image
                        break
            if best_img:
                break
        if best_img:
            break

    if best_img is not None:
        try:
            w, h = best_img.size[0], best_img.size[1]
            if w > max_res or h > max_res:
                best_img.scale(max_res, max_res)
            best_img.filepath_raw = out_png
            best_img.file_format = "PNG"
            best_img.save()
            return out_png
        except Exception as e:
            print(f"[WARN] Falha ao salvar textura de {asset_id}: {e}")
    return None


def process_single_glb(asset_id, glb_path, target_max_dim, target_tris, tex_res):
    if not os.path.exists(glb_path):
        print(f"[SKIP] Arquivo nao encontrado: {glb_path}")
        return None

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb_path)

    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        print(f"[SKIP] Sem malhas em {glb_path}")
        return None

    albedo_png = extract_and_save_albedo(meshes, asset_id, max_res=tex_res)

    # Seleciona e junta todas as malhas do asset
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    for m in meshes:
        if m.data.users > 1:
            m.data = m.data.copy()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()

    obj = bpy.context.view_layer.objects.active
    obj.name = asset_id

    # Remove objetos não-mesh residuais (empties/armatures do GLTF)
    for o in list(bpy.context.scene.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)

    # Limpa vértices duplicados e decima se ultrapassar o orçamento WebGL
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()

    cur_tris = len(obj.data.polygons)
    if cur_tris > target_tris * 1.15:
        ratio = max(0.08, min(0.95, target_tris / float(cur_tris)))
        dec = obj.modifiers.new(name="WebGL_Decimate", type="DECIMATE")
        dec.ratio = ratio
        bpy.ops.object.modifier_apply(modifier=dec.name)

    # Centraliza X, Y = 0 e pousa a base exatamente em Z = 0.0; normaliza escala para target_max_dim
    verts = obj.data.vertices
    if len(verts) > 0:
        xs = [v.co.x for v in verts]
        ys = [v.co.y for v in verts]
        zs = [v.co.z for v in verts]
        min_x, max_x = min(xs), max(xs)
        min_y, max_y = min(ys), max(ys)
        min_z, max_z = min(zs), max(zs)

        cx = (min_x + max_x) * 0.5
        cy = (min_y + max_y) * 0.5
        span_xy = max(max_x - min_x, max_y - min_y)
        span_z = max_z - min_z
        max_span = max(0.001, span_xy, span_z)
        scale_factor = target_max_dim / max_span

        for v in verts:
            v.co.x = (v.co.x - cx) * scale_factor
            v.co.y = (v.co.y - cy) * scale_factor
            v.co.z = (v.co.z - min_z) * scale_factor
        obj.data.update()

    # Se tem textura única extraída (single-texture GLB), aplica material texturizado;
    # se for um GLB multi-material procedural (CHECKPOINT, SINGULARIDADE, CRISOL, MEGA STRUCTURE, ARVORE2),
    # PRESERVA 100% os slots multi-materiais originais (Gold, Obsidian, Titanium, Cyan Aether, Wood, Green)!
    if albedo_png and os.path.exists(albedo_png):
        mat = bpy.data.materials.new(name=f"Stage01Asset_{asset_id}")
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            tex_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
            tex_node.image = bpy.data.images.load(albedo_png, check_existing=True)
            mat.node_tree.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
            bsdf.inputs["Roughness"].default_value = 0.55
        obj.data.materials.clear()
        obj.data.materials.append(mat)

    out_fbx = os.path.join(FBX_PROP_OUT_DIR, f"{asset_id}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        object_types={"MESH"},
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        path_mode="COPY",
        embed_textures=False,
    )
    print(f"[ASSET_OK] {asset_id} -> tris={len(obj.data.polygons)} | fbx={os.path.getsize(out_fbx)/1024:.1f}KB | tex={bool(albedo_png)}")
    return out_fbx


def populate_stage01_and_render():
    """Abre stage01_terra_nova_base_map.blend, monta todos os 22 assets nos 60 sockets e renderiza 4 vistas!"""
    bpy.ops.wm.open_mainfile(filepath=STAGE01_BLEND)
    scene = bpy.context.scene

    col_pop = bpy.data.collections.new("Stage01_Populated_Assets")
    scene.collection.children.link(col_pop)

    # Carrega biblioteca de templates FBX recém-exportados
    templates = {}
    for asset_id, _, _, _, _ in ASSET_CATALOG:
        fbx_p = os.path.join(FBX_PROP_OUT_DIR, f"{asset_id}.fbx")
        if not os.path.exists(fbx_p):
            continue
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=fbx_p)
        added = [o for o in (set(bpy.data.objects) - before) if o.type == "MESH"]
        if added:
            tmpl = added[0]
            tmpl.name = f"Template_{asset_id}"
            # Reaplica textura extraída no Blender para o render EEVEE ficar 100% fiel
            albedo_p = os.path.join(TEX_PROP_OUT_DIR, f"{asset_id}_albedo.png")
            if os.path.exists(albedo_p) and tmpl.data.materials:
                mat = tmpl.data.materials[0]
                mat.use_nodes = True
                bsdf = mat.node_tree.nodes.get("Principled BSDF")
                if bsdf:
                    tex_n = mat.node_tree.nodes.new("ShaderNodeTexImage")
                    tex_n.image = bpy.data.images.load(albedo_p, check_existing=True)
                    mat.node_tree.links.new(tex_n.outputs["Color"], bsdf.inputs["Base Color"])
            tmpl.hide_render = True
            tmpl.hide_viewport = True
            templates[asset_id] = tmpl

    def spawn_at_socket(socket_name, asset_id, scale_mult=1.0, z_offset=0.0):
        sock = bpy.data.objects.get(socket_name)
        tmpl = templates.get(asset_id)
        if not sock or not tmpl:
            return
        inst = tmpl.copy()
        inst.data = tmpl.data
        inst.name = f"Mounted_{socket_name}_{asset_id}"
        inst.hide_render = False
        inst.hide_viewport = False
        inst.location = Vector((sock.location.x, sock.location.y, sock.location.z + z_offset))
        inst.rotation_euler = sock.rotation_euler.copy()
        inst.scale = Vector((
            tmpl.scale.x * scale_mult,
            tmpl.scale.y * scale_mult,
            tmpl.scale.z * scale_mult,
        ))
        col_pop.objects.link(inst)

    # 1. Monta as 7 Megaestruturas + Plataforma Cyberpunk nos Sockets da Base
    building_mounts = [
        ("Socket_Checkpoint_Anu", "base_checkpoint_anu", 1.0),
        ("Socket_PlanetaryMine", "base_singularity_mine", 1.05),
        ("Socket_Embassy_Comms", "base_warp_crucible", 1.0),
        ("Socket_StarshipPad", "base_singularity_pad", 1.05),
        ("Socket_Hangar_Orbital", "base_hangar_crown", 1.08),
        ("Socket_Biodome_Barn", "base_cosmic_bonsai", 1.05),
        ("Socket_BaseHub_HQ", "base_sovereign_citadel", 1.08),
        ("Socket_ArcanaBastion_Barracks", "prop_cyberpunk_platform", 1.35),
    ]
    for sock_name, aid, sc in building_mounts:
        spawn_at_socket(sock_name, aid, scale_mult=sc)

    # 2. Monta as 16 Árvores nas Âncoras Anchor_Tree_01..16
    tree_cycle = ["prop_tree_lush_01", "prop_tree_lush_02", "prop_tree_lush_01", "prop_tree_ancient_dead"]
    for i in range(1, 17):
        aid = tree_cycle[(i - 1) % len(tree_cycle)]
        sc = 0.88 + (i % 3) * 0.12
        spawn_at_socket(f"Anchor_Tree_{i:02d}", aid, scale_mult=sc)

    # 3. Monta os 8 Cogumelos Bioluminescentes em Anchor_Mushroom_01..08
    for i in range(1, 9):
        aid = "prop_mushroom_bio_01" if i % 2 == 1 else "prop_mushroom_bio_02"
        spawn_at_socket(f"Anchor_Mushroom_{i:02d}", aid, scale_mult=0.95 + (i % 2) * 0.15)

    # 4. Monta as 10 Flores Alienígenas em Anchor_Flower_01..10
    for i in range(1, 11):
        aid = "prop_flower_alien_01" if i % 2 == 1 else "prop_flower_alien_02"
        spawn_at_socket(f"Anchor_Flower_{i:02d}", aid, scale_mult=1.0)

    # 5. Monta as 10 Pedras-Cristal Laranja & Basalto em Anchor_OrangeRock_01..10
    rock_cycle = [
        "prop_orange_crystal_01", "prop_orange_crystal_02", "prop_orange_crystal_03",
        "prop_orange_crystal_04", "prop_orange_crystal_05", "prop_orange_crystal_06",
        "prop_basalt_boulder"
    ]
    for i in range(1, 11):
        aid = rock_cycle[(i - 1) % len(rock_cycle)]
        spawn_at_socket(f"Anchor_OrangeRock_{i:02d}", aid, scale_mult=1.05)

    # 6. Monta os 4 Pilares de Cristal Laranja nos 4 cantos (Anchor_CrystalPillar_01..04)
    for i in range(1, 5):
        spawn_at_socket(f"Anchor_CrystalPillar_{i:02d}", "prop_orange_crystal_06", scale_mult=1.45)

    # Remove templates temporários antes de renderizar e salvar
    for tmpl in templates.values():
        bpy.data.objects.remove(tmpl, do_unlink=True)

    # Renderiza 4 vistas AAA do Mapa 100% Populado!
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 1.05
    scene.eevee.bloom_intensity = 0.22
    scene.eevee.use_gtao = True
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720

    sun_data = bpy.data.lights.new("KeySun", type="SUN")
    sun_data.energy = 3.2
    sun_data.color = (1.0, 0.96, 0.88)
    sun_obj = bpy.data.objects.new("KeySun", sun_data)
    sun_obj.rotation_euler = (math.radians(46), math.radians(14), math.radians(-38))
    scene.collection.objects.link(sun_obj)

    fill_data = bpy.data.lights.new("SkyFill", type="SUN")
    fill_data.energy = 1.05
    fill_data.color = (0.58, 0.84, 1.0)
    fill_obj = bpy.data.objects.new("SkyFill", fill_data)
    fill_obj.rotation_euler = (math.radians(65), math.radians(-20), math.radians(140))
    scene.collection.objects.link(fill_obj)

    cam_data = bpy.data.cameras.new("PopCam")
    cam_data.clip_end = 500.0
    cam_obj = bpy.data.objects.new("PopCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    def u2b(ux, uy, uz):
        return Vector((-ux, -uz, uy))

    def look_at(pos_u, target_u, lens=30.0, ortho_scale=None):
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
        ("populated_01_topdown.png", (0.0, 96.0, 0.01), (0.0, 0.45, 0.0), 35.0, 86.0),
        ("populated_02_isometric_full.png", (42.0, 38.0, -42.0), (0.0, 1.2, 1.0), 29.0, None),
        ("populated_03_hq_checkpoint_hangar.png", (26.0, 14.0, -14.0), (4.0, 2.0, 4.0), 27.0, None),
        ("populated_04_biodome_bridge_flora.png", (-10.0, 13.5, -24.0), (-22.0, 1.8, 2.0), 27.0, None),
    ]
    for fname, pos_u, tgt_u, lens, ortho in views:
        look_at(pos_u, tgt_u, lens=lens, ortho_scale=ortho)
        scene.render.filepath = os.path.join(PREVIEW_DIR, fname)
        bpy.ops.render.render(write_still=True)

    for tmp in (sun_obj, fill_obj, cam_obj):
        bpy.data.objects.remove(tmp, do_unlink=True)

    bpy.ops.wm.save_as_mainfile(filepath=STAGE01_POPULATED_BLEND)
    print(f"[POPULATED_STAGE01] Salvo em {STAGE01_POPULATED_BLEND}")


def main():
    for asset_id, glb_path, max_dim, max_tris, tex_res in ASSET_CATALOG:
        process_single_glb(asset_id, glb_path, max_dim, max_tris, tex_res)
    populate_stage01_and_render()


if __name__ == "__main__":
    main()
