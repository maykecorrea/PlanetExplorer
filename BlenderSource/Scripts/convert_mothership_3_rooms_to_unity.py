import os
import json
import math
import bpy
import numpy as np
from mathutils import Matrix, Vector

SRC_ROOT = r"D:\Planet Discover\BlenderSource\ESPAÇO\NAVE PRINCIPAL"
FERREIRO_DIR = r"D:\Planet Discover\BlenderSource\FERREIRO"
OUT_MODELS = r"D:\Planet Discover\Game\Assets\Resources\Models\Ship"
OUT_TEX_SHIP = r"D:\Planet Discover\Game\Assets\Resources\Textures\Ship"
OUT_TEX_ROOMS = r"D:\Planet Discover\Game\Assets\Resources\Textures\Ship\Rooms"
RENDER_DIR = os.environ.get(
    "MOTHERSHIP_RENDER_DIR",
    r"C:\Users\mayke\.gemini\antigravity\scratch\teamwork\53ca0a44-f662-4156-a15a-7278e816ed84\.agents\teamwork\teamwork_worker_blender_m1",
)

os.makedirs(OUT_MODELS, exist_ok=True)
os.makedirs(OUT_TEX_SHIP, exist_ok=True)
os.makedirs(OUT_TEX_ROOMS, exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)

# glTF (Y-up) -> Blender (Z-up): (x, y, z)_gltf -> (x, -z, y)_blender
C_GLTF_TO_BLENDER = Matrix((
    (1.0, 0.0, 0.0, 0.0),
    (0.0, 0.0, -1.0, 0.0),
    (0.0, 1.0, 0.0, 0.0),
    (0.0, 0.0, 0.0, 1.0),
))
C_INV = C_GLTF_TO_BLENDER.inverted()


def fov_h_to_v_16_9(fov_h_deg):
    rad_h = math.radians(fov_h_deg)
    rad_v = 2.0 * math.atan(math.tan(rad_h * 0.5) * (9.0 / 16.0))
    return math.degrees(rad_v)


def blender_to_unity_local(vec3):
    """Verified FBX bake_space_transform=True -> Unity import: Unity_Local = (-X_b, +Z_b, -Y_b)."""
    return [-round(float(vec3[0]), 4), round(float(vec3[2]), 4), -round(float(vec3[1]), 4)]


def world_bbox_of_meshes(meshes):
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for obj in meshes:
        if obj.type != 'MESH' or not obj.data.vertices:
            continue
        mw = obj.matrix_world
        for v in obj.data.vertices:
            wc = mw @ v.co
            min_v.x = min(min_v.x, wc.x)
            min_v.y = min(min_v.y, wc.y)
            min_v.z = min(min_v.z, wc.z)
            max_v.x = max(max_v.x, wc.x)
            max_v.y = max(max_v.y, wc.y)
            max_v.z = max(max_v.z, wc.z)
    return min_v, max_v


def save_bpy_image_png(img, out_path, non_color=False):
    """Salva uma copia da imagem em PNG sem corromper referencias compartilhadas."""
    tmp = img.copy()
    try:
        if non_color:
            tmp.colorspace_settings.name = 'Non-Color'
        tmp.filepath_raw = out_path
        tmp.file_format = 'PNG'
        tmp.save()
    finally:
        bpy.data.images.remove(tmp)


def build_unity_metallic_from_orm(orm_img, out_path):
    """Converte glTF ORM (R=AO, G=Roughness, B=Metallic) para Unity URP MetallicGlossMap (RGB=Metallic, A=Smoothness)."""
    w, h = orm_img.size[0], orm_img.size[1]
    if w <= 0 or h <= 0:
        return False
    arr = np.empty(w * h * 4, dtype=np.float32)
    orm_img.pixels.foreach_get(arr)
    rgba = arr.reshape((h, w, 4))
    metal = np.clip(rgba[:, :, 2], 0.0, 1.0)
    smooth = np.clip(1.0 - rgba[:, :, 1], 0.0, 1.0)
    out = np.empty((h, w, 4), dtype=np.float32)
    out[:, :, 0] = metal
    out[:, :, 1] = metal
    out[:, :, 2] = metal
    out[:, :, 3] = smooth

    met_img = bpy.data.images.new("_TmpOrmToMet", width=w, height=h, alpha=True, float_buffer=False)
    try:
        met_img.colorspace_settings.name = 'Non-Color'
        met_img.pixels.foreach_set(out.ravel())
        met_img.filepath_raw = out_path
        met_img.file_format = 'PNG'
        met_img.save()
    finally:
        bpy.data.images.remove(met_img)
    return True


def fix_non_uv0_layers(meshes):
    """
    Detecta qualquer shader node (UVMAP/ATTRIBUTE) que leia uma camada diferente da UV0 (uv_layers[0]),
    copia essas coordenadas por loop de poligono para UV0 ('UVMap'), atualiza os nos para 'UVMap'
    e ativa UV0 para renderizacao/exportacao FBX.
    """
    fixed_meshes = 0
    for obj in meshes:
        me = obj.data
        if not me or len(me.uv_layers) == 0:
            continue

        # Descobre qual camada UV cada slot de material referencia
        slot_target_uv = {}
        for s_idx, slot in enumerate(obj.material_slots):
            mat = slot.material
            if not mat or not mat.use_nodes or not mat.node_tree:
                continue
            for node in mat.node_tree.nodes:
                req = None
                if node.type == 'UVMAP' and node.uv_map:
                    req = node.uv_map
                elif node.type == 'ATTRIBUTE' and node.attribute_name:
                    req = node.attribute_name
                if req and req in me.uv_layers:
                    slot_target_uv[s_idx] = req
                    break

        uv0 = me.uv_layers[0]
        if slot_target_uv:
            copied_any = False
            for poly in me.polygons:
                req_name = slot_target_uv.get(poly.material_index)
                if req_name and req_name != uv0.name and req_name in me.uv_layers:
                    src_uv = me.uv_layers[req_name]
                    for li in poly.loop_indices:
                        uv0.data[li].uv = src_uv.data[li].uv
                    copied_any = True
            if copied_any:
                fixed_meshes += 1

        # Garante nome canonico "UVMap" na camada 0 e atualiza nos para apontar para ela
        if uv0.name != "UVMap":
            existing_uvmap = me.uv_layers.get("UVMap")
            if existing_uvmap and existing_uvmap != uv0:
                existing_uvmap.name = "_UVMap_old"
            uv0.name = "UVMap"

        for slot in obj.material_slots:
            mat = slot.material
            if not mat or not mat.use_nodes or not mat.node_tree:
                continue
            for node in mat.node_tree.nodes:
                if node.type == 'UVMAP' and node.uv_map:
                    node.uv_map = uv0.name
                elif node.type == 'ATTRIBUTE' and node.attribute_name in [u.name for u in me.uv_layers]:
                    node.attribute_name = uv0.name

        me.uv_layers.active_index = 0
        uv0.active_render = True

        # Remove camadas extras redundantes para que FBX/Unity leia apenas UV0 inequivocamente
        while len(me.uv_layers) > 1:
            me.uv_layers.remove(me.uv_layers[1])

    print(f"  [UV0_FIX] {fixed_meshes} malhas tiveram coordenadas UVMap.002+ copiadas para UV0 ('UVMap')")
    return fixed_meshes


def convert_blacksmith_anvil():
    """
    Converte D:\\Planet Discover\\BlenderSource\\FERREIRO\\hammer_on_anvil.glb
    para Game/Assets/Resources/Models/Ship/prop_dwarf_blacksmith_anvil.fbx
    (h = 0.92m, pivo em min_z = 0, zero shells/estilhacos flutuantes, atlas 2048px + PBR normal/metallic).
    """
    print("\n=== CONVERTENDO BIGORNA + MARTELO (hammer_on_anvil.glb) ===")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    glb_path = os.path.join(FERREIRO_DIR, "hammer_on_anvil.glb")
    if not os.path.exists(glb_path):
        raise FileNotFoundError(f"Nao encontrado: {glb_path}")

    bpy.ops.import_scene.gltf(filepath=glb_path)

    # Remove as 2 cascas pretas com normais invertidas (.002 outline shells)
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and ('.002' in o.name or (o.material_slots and o.material_slots[0].material and '.002' in o.material_slots[0].material.name)):
            bpy.data.objects.remove(o, do_unlink=True)

    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if len(meshes) != 2:
        print(f"  [WARN] Esperado 2 malhas (Anvil + Hammer), encontrado {len(meshes)}: {[m.name for m in meshes]}")

    # Desvincula hierarquia preservando transformacoes e converte rotation_mode para XYZ
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.rotation_mode = 'XYZ'
        o.matrix_world = mw
    for o in list(bpy.data.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.view_layer.update()

    # Normaliza para h = 0.92m, centralizado em XY=0, apoiado em min_z = 0
    mn, mx = world_bbox_of_meshes(meshes)
    h = max(0.001, mx.z - mn.z)
    sc = 0.92 / h
    cx = (mn.x + mx.x) * 0.5
    cy = (mn.y + mx.y) * 0.5
    for o in meshes:
        o.scale = (sc, sc, sc)
        o.location = (-cx * sc, -cy * sc, -mn.z * sc)
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.view_layer.update()

    # Localiza Image_0 (Anvil) e Image_1 (Hammer)
    anvil_obj = next((o for o in meshes if 'anvil' in o.name.lower()), meshes[0])
    hammer_obj = next((o for o in meshes if o != anvil_obj), meshes[-1])

    def find_tex(obj):
        for sl in obj.material_slots:
            if sl.material and sl.material.use_nodes:
                for n in sl.material.node_tree.nodes:
                    if n.type == 'TEX_IMAGE' and n.image:
                        return n.image
        return None

    img_anvil = find_tex(anvil_obj)
    img_hammer = find_tex(hammer_obj)

    # Combina Image_0 (esquerda U=[0..0.5]) e Image_1 (direita U=[0.5..1.0]) em atlas 2048x2048
    W, H = 2048, 2048
    atlas = np.ones((H, W, 4), dtype=np.float32)

    def read_half_width(img):
        iw, ih = img.size[0], img.size[1]
        arr = np.empty(iw * ih * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        rgba = arr.reshape((ih, iw, 4))
        if ih != H:
            y_idx = (np.arange(H) * ih // H).astype(int)
            rgba = rgba[y_idx, :, :]
        # Redimensiona largura para 1024px (media 2x quando 2048px)
        if iw == 2048:
            rgba = rgba.reshape((H, 1024, 2, 4)).mean(axis=2)
        else:
            x_idx = (np.arange(1024) * iw // 1024).astype(int)
            rgba = rgba[:, x_idx, :]
        return rgba

    if img_anvil:
        atlas[:, :1024, :] = read_half_width(img_anvil)
    if img_hammer:
        atlas[:, 1024:, :] = read_half_width(img_hammer)

    # Salva Albedo PNG
    albedo_path = os.path.join(OUT_TEX_SHIP, "prop_dwarf_blacksmith_anvil_albedo.png")
    alb_img = bpy.data.images.new("Anvil_Atlas_Albedo", width=W, height=H, alpha=False, float_buffer=False)
    alb_img.colorspace_settings.name = 'sRGB'
    alb_img.pixels.foreach_set(atlas.ravel())
    alb_img.filepath_raw = albedo_path
    alb_img.file_format = 'PNG'
    alb_img.save()

    # Gera Normal Map tangente (Sobel na luminancia do atlas)
    lum = 0.2126 * atlas[:, :, 0] + 0.7152 * atlas[:, :, 1] + 0.0722 * atlas[:, :, 2]
    pad = np.pad(lum, 1, mode='edge')
    dx = (pad[1:-1, 2:] - pad[1:-1, :-2]) * 2.4
    dy = (pad[2:, 1:-1] - pad[:-2, 1:-1]) * 2.4
    nx = -dx
    ny = -dy
    nz = np.ones_like(nx)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nrm_rgba = np.ones((H, W, 4), dtype=np.float32)
    nrm_rgba[:, :, 0] = np.clip((nx * inv_len) * 0.5 + 0.5, 0.0, 1.0)
    nrm_rgba[:, :, 1] = np.clip((ny * inv_len) * 0.5 + 0.5, 0.0, 1.0)
    nrm_rgba[:, :, 2] = np.clip((nz * inv_len) * 0.5 + 0.5, 0.0, 1.0)
    normal_path = os.path.join(OUT_TEX_SHIP, "prop_dwarf_blacksmith_anvil_normal.png")
    nrm_img = bpy.data.images.new("Anvil_Atlas_Normal", width=W, height=H, alpha=False, float_buffer=False)
    nrm_img.colorspace_settings.name = 'Non-Color'
    nrm_img.pixels.foreach_set(nrm_rgba.ravel())
    nrm_img.filepath_raw = normal_path
    nrm_img.file_format = 'PNG'
    nrm_img.save()

    # Gera Metallic/Smoothness Map (RGB=Metallic, A=Smoothness): aco forjado vs cabo madeira/pedestal
    r, g, b = atlas[:, :, 0], atlas[:, :, 1], atlas[:, :, 2]
    is_wood = (r > b * 1.28) & ((r - b) > 0.055)
    metal = np.where(is_wood, 0.06, 0.84).astype(np.float32)
    smooth = np.where(is_wood, 0.28, 0.58 + 0.14 * lum).clip(0.15, 0.82).astype(np.float32)
    met_rgba = np.empty((H, W, 4), dtype=np.float32)
    met_rgba[:, :, 0] = metal
    met_rgba[:, :, 1] = metal
    met_rgba[:, :, 2] = metal
    met_rgba[:, :, 3] = smooth
    metallic_path = os.path.join(OUT_TEX_SHIP, "prop_dwarf_blacksmith_anvil_metallic.png")
    met_img = bpy.data.images.new("Anvil_Atlas_Metallic", width=W, height=H, alpha=True, float_buffer=False)
    met_img.colorspace_settings.name = 'Non-Color'
    met_img.pixels.foreach_set(met_rgba.ravel())
    met_img.filepath_raw = metallic_path
    met_img.file_format = 'PNG'
    met_img.save()

    # Remapeia UV0 da Bigorna (U -> U*0.496 + 0.002) e Martelo (U -> U*0.496 + 0.502)
    for obj, u_off in [(anvil_obj, 0.002), (hammer_obj, 0.502)]:
        me = obj.data
        uv0 = me.uv_layers[0]
        uv0.name = "UVMap"
        for loop_uv in uv0.data:
            loop_uv.uv.x = loop_uv.uv.x * 0.496 + u_off
        while len(me.uv_layers) > 1:
            me.uv_layers.remove(me.uv_layers[1])

    # Cria material PBR unico e junta as 2 malhas limpas em 1 objeto unificado
    mat = bpy.data.materials.new("Ship_DwarfAnvil_PBR")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_alb = nt.nodes.new("ShaderNodeTexImage")
    tex_alb.image = bpy.data.images.load(albedo_path)
    nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    tex_met = nt.nodes.new("ShaderNodeTexImage")
    tex_met.image = bpy.data.images.load(metallic_path)
    tex_met.image.colorspace_settings.name = 'Non-Color'
    nt.links.new(tex_met.outputs["Color"], bsdf.inputs["Metallic"])

    tex_nrm = nt.nodes.new("ShaderNodeTexImage")
    tex_nrm.image = bpy.data.images.load(normal_path)
    tex_nrm.image.colorspace_settings.name = 'Non-Color'
    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    for obj in meshes:
        obj.data.materials.clear()
        obj.data.materials.append(mat)

    bpy.ops.object.select_all(action='DESELECT')
    anvil_obj.select_set(True)
    hammer_obj.select_set(True)
    bpy.context.view_layer.objects.active = anvil_obj
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = "prop_dwarf_blacksmith_anvil"
    joined.data.name = "prop_dwarf_blacksmith_anvil_mesh"

    # Recalcula/limpa geometria e verifica bounds finais
    joined.data.calc_loop_triangles()
    mn2, mx2 = world_bbox_of_meshes([joined])
    sz = mx2 - mn2
    print(f"  [ANVIL_CLEAN] tris={len(joined.data.loop_triangles)} verts={len(joined.data.vertices)} min={tuple(round(v,4) for v in mn2)} max={tuple(round(v,4) for v in mx2)} size=({sz.x:.3f}x{sz.y:.3f}x{sz.z:.3f}m)")

    out_fbx = os.path.join(OUT_MODELS, "prop_dwarf_blacksmith_anvil.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    joined.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={'MESH'},
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='STRIP',
        embed_textures=False,
    )
    print(f"  [FBX_OK] {out_fbx} ({os.path.getsize(out_fbx)/1024:.1f} KB)")
    return out_fbx


def import_separated_worldgen_room(sep_glb_dir):
    """Importa todos os object_XXXX/model_pbr.glb aplicando transform_matrix.json no espaco Z-up do Blender."""
    subfolders = sorted(
        d for d in os.listdir(sep_glb_dir)
        if os.path.isdir(os.path.join(sep_glb_dir, d))
    )
    imported_meshes = []
    for sub in subfolders:
        sub_path = os.path.join(sep_glb_dir, sub)
        glb_file = os.path.join(sub_path, "model_pbr.glb")
        mat_file = os.path.join(sub_path, "transform_matrix.json")
        if not os.path.exists(glb_file):
            continue

        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=glb_file)
        new_objs = [o for o in bpy.data.objects if o not in before]

        M_blender = Matrix.Identity(4)
        if os.path.exists(mat_file):
            with open(mat_file, "r", encoding="utf-8") as f:
                raw = json.load(f)
            M_blender = C_GLTF_TO_BLENDER @ Matrix(raw) @ C_INV

        roots = [o for o in new_objs if o.parent not in new_objs]
        for r in roots:
            r.matrix_world = M_blender @ r.matrix_world

        for o in new_objs:
            if o.type == 'MESH':
                o.name = f"{sub}_{o.name}"
                imported_meshes.append(o)

    bpy.context.view_layer.update()
    return imported_meshes


def import_combined_glb_room(glb_path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    new_objs = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    return [o for o in new_objs if o.type == 'MESH']


def create_camera_anchors_from_json(cam_json_path):
    """Cria Anchor_FixedCamera e Anchor_FixedCameraTarget no espaco Z-up do Blender ANTES da normalizacao."""
    with open(cam_json_path, "r", encoding="utf-8") as f:
        M_gltf = Matrix(json.load(f))
    cam_pos_gltf = M_gltf @ Vector((0.0, 0.0, 0.0))
    cam_tgt_gltf = M_gltf @ Vector((0.0, 0.0, -5.0))
    cam_pos_b = (C_GLTF_TO_BLENDER @ cam_pos_gltf.to_4d()).xyz
    cam_tgt_b = (C_GLTF_TO_BLENDER @ cam_tgt_gltf.to_4d()).xyz

    a_pos = bpy.data.objects.new("Anchor_FixedCamera", None)
    a_pos.location = cam_pos_b
    bpy.context.scene.collection.objects.link(a_pos)

    a_tgt = bpy.data.objects.new("Anchor_FixedCameraTarget", None)
    a_tgt.location = cam_tgt_b
    bpy.context.scene.collection.objects.link(a_tgt)
    return a_pos, a_tgt


def decimate_if_needed(meshes, max_tris):
    total = 0
    counts = []
    for m in meshes:
        m.data.calc_loop_triangles()
        t = len(m.data.loop_triangles)
        total += t
        counts.append((m, t))
    print(f"  [TRIS_BEFORE] {len(meshes)} meshes | total={total}")
    if total <= max_tris:
        return total
    ratio = float(max_tris) / float(total)
    new_total = 0
    for m, t in counts:
        if t > 4000 and ratio < 0.92:
            bpy.ops.object.select_all(action='DESELECT')
            m.select_set(True)
            bpy.context.view_layer.objects.active = m
            mod = m.modifiers.new("OptDec", type='DECIMATE')
            mod.ratio = max(0.22, min(0.95, ratio))
            bpy.ops.object.modifier_apply(modifier=mod.name)
            m.data.calc_loop_triangles()
        new_total += len(m.data.loop_triangles)
    print(f"  [TRIS_AFTER] total={new_total}")
    return new_total


def normalize_with_anchors(meshes, cam_anchors, target_span_xy):
    piv = bpy.data.objects.new("_RoomPivot", None)
    bpy.context.scene.collection.objects.link(piv)
    for r in [o for o in bpy.data.objects if o != piv and o.parent is None]:
        mw = r.matrix_world.copy()
        r.parent = piv
        r.matrix_world = mw
    bpy.context.view_layer.update()

    mn, mx = world_bbox_of_meshes(meshes)
    s = target_span_xy / max(0.01, max(mx.x - mn.x, mx.y - mn.y))
    piv.scale = (s, s, s)
    bpy.context.view_layer.update()

    mn, mx = world_bbox_of_meshes(meshes)
    piv.location = (-(mn.x + mx.x) * 0.5, -(mn.y + mx.y) * 0.5, -mn.z)
    bpy.context.view_layer.update()

    keep_empties = set(cam_anchors)
    for o in list(meshes) + list(cam_anchors):
        mw = o.matrix_world.copy()
        o.parent = None
        o.rotation_mode = 'XYZ'
        o.matrix_world = mw

    bpy.ops.object.select_all(action='DESELECT')
    for m in meshes:
        m.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    for a in cam_anchors:
        pos = a.matrix_world.translation.copy()
        a.matrix_world = Matrix.Translation(pos)

    bpy.data.objects.remove(piv, do_unlink=True)
    for o in list(bpy.data.objects):
        if o.type == 'EMPTY' and o not in keep_empties:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()
    mn2, mx2 = world_bbox_of_meshes(meshes)
    s2 = mx2 - mn2
    print(f"  [NORM_BOUNDS] min=({mn2.x:.3f},{mn2.y:.3f},{mn2.z:.3f}) max=({mx2.x:.3f},{mx2.y:.3f},{mx2.z:.3f}) | size=({s2.x:.2f}x{s2.y:.2f}x{s2.z:.2f}m)")
    return mn2, mx2


def extract_full_materials_and_manifest(
    room_key, meshes, anchors, bounds_mn, bounds_mx, floor_z, fov_h_deg
):
    """
    Extrai texturas reais (Albedo, Normal, Emissive e ORM->MetallicGlossMap)
    e grava TODOS os parametros PBR (baseColor, metallic, smoothness, alpha, blendMode, emissionColor, emissionStrength)
    + metadados de camera, bounding box, floor Z e ancoras no manifesto JSON.
    """
    used_mats = []
    for obj in meshes:
        for slot in obj.material_slots:
            if slot.material and slot.material not in used_mats:
                used_mats.append(slot.material)

    entries = []
    for idx, mat in enumerate(used_mats):
        orig_name = mat.name
        clean_mat_name = f"{room_key}_mat_{idx:02d}"
        mat.name = clean_mat_name

        albedo_res = ""
        normal_res = ""
        emissive_res = ""
        metallic_res = ""

        bsdf = None
        if mat.use_nodes and mat.node_tree:
            for node in mat.node_tree.nodes:
                if node.type == 'BSDF_PRINCIPLED':
                    bsdf = node
                elif node.type == 'TEX_IMAGE' and node.image:
                    img = node.image
                    for out in node.outputs:
                        for link in out.links:
                            tn = link.to_node.type
                            sn = link.to_socket.name.lower()
                            if tn == 'BSDF_PRINCIPLED' and sn == 'base color':
                                out_p = os.path.join(OUT_TEX_ROOMS, f"{clean_mat_name}_albedo.png")
                                save_bpy_image_png(img, out_p, non_color=False)
                                albedo_res = f"Textures/Ship/Rooms/{clean_mat_name}_albedo"
                            elif tn == 'NORMAL_MAP' or sn == 'normal':
                                out_p = os.path.join(OUT_TEX_ROOMS, f"{clean_mat_name}_normal.png")
                                save_bpy_image_png(img, out_p, non_color=True)
                                normal_res = f"Textures/Ship/Rooms/{clean_mat_name}_normal"
                            elif tn == 'BSDF_PRINCIPLED' and 'emission' in sn:
                                out_p = os.path.join(OUT_TEX_ROOMS, f"{clean_mat_name}_emissive.png")
                                save_bpy_image_png(img, out_p, non_color=False)
                                emissive_res = f"Textures/Ship/Rooms/{clean_mat_name}_emissive"
                            elif tn in ('SEPARATE_COLOR', 'SEPARATE_RGB') or 'orm' in img.name.lower():
                                out_p = os.path.join(OUT_TEX_ROOMS, f"{clean_mat_name}_metallic.png")
                                if build_unity_metallic_from_orm(img, out_p):
                                    metallic_res = f"Textures/Ship/Rooms/{clean_mat_name}_metallic"

        if bsdf is not None:
            bc_raw = list(bsdf.inputs['Base Color'].default_value)
            met_raw = float(bsdf.inputs['Metallic'].default_value)
            rough_raw = float(bsdf.inputs['Roughness'].default_value)
            alpha_raw = float(bsdf.inputs['Alpha'].default_value)
            emi_raw = list(bsdf.inputs['Emission'].default_value)[:3]
            emi_str_raw = float(bsdf.inputs['Emission Strength'].default_value)
        else:
            bc_raw = [0.8, 0.8, 0.8, 1.0]
            met_raw = 0.0
            rough_raw = 0.5
            alpha_raw = 1.0
            emi_raw = [0.0, 0.0, 0.0]
            emi_str_raw = 0.0

        alpha_clamped = round(max(0.0, min(1.0, alpha_raw)), 4)
        metallic_clamped = round(max(0.0, min(1.0, met_raw)), 4)
        smoothness_clamped = round(max(0.0, min(1.0, 1.0 - max(0.0, min(1.0, rough_raw)))), 4)

        blend_method = getattr(mat, "blend_method", "OPAQUE")
        blend_mode = "BLEND" if (blend_method == 'BLEND' or alpha_clamped < 0.99) else "OPAQUE"

        if albedo_res:
            base_color = [1.0, 1.0, 1.0, alpha_clamped]
        else:
            base_color = [
                round(max(0.0, min(1.0, float(bc_raw[0]))), 4),
                round(max(0.0, min(1.0, float(bc_raw[1]))), 4),
                round(max(0.0, min(1.0, float(bc_raw[2]))), 4),
                alpha_clamped,
            ]

        if emissive_res:
            emission_color = [1.0, 1.0, 1.0]
            emission_strength = round(max(0.0, emi_str_raw), 4)
        elif max(emi_raw) > 0.001 and emi_str_raw > 0.001:
            emission_color = [
                round(max(0.0, float(emi_raw[0])), 4),
                round(max(0.0, float(emi_raw[1])), 4),
                round(max(0.0, float(emi_raw[2])), 4),
            ]
            emission_strength = round(max(0.0, emi_str_raw), 4)
        else:
            emission_color = [0.0, 0.0, 0.0]
            emission_strength = 0.0

        entries.append({
            "index": idx,
            "name": clean_mat_name,
            "materialName": clean_mat_name,
            "originalName": orig_name,
            "albedo": albedo_res,
            "normal": normal_res,
            "emissive": emissive_res,
            "metallicMap": metallic_res,
            "baseColor": base_color,
            "metallic": metallic_clamped,
            "smoothness": smoothness_clamped,
            "alpha": alpha_clamped,
            "blendMode": blend_mode,
            "emissionColor": emission_color,
            "emissionStrength": emission_strength,
        })

    fov_v_deg = round(fov_h_to_v_16_9(fov_h_deg), 3)
    anchors_meta = {}
    for a in anchors:
        anchors_meta[a.name] = {
            "blender": [round(float(a.location.x), 4), round(float(a.location.y), 4), round(float(a.location.z), 4)],
            "unityLocal": blender_to_unity_local(a.location),
            "rotZ_deg": round(math.degrees(float(a.rotation_euler.z)), 2),
        }

    manifest = {
        "roomKey": room_key,
        "materialCount": len(entries),
        "camera_fov_horizontal_deg": round(float(fov_h_deg), 3),
        "camera_fov_vertical_deg_16_9": fov_v_deg,
        "bounds_blender_min": [round(float(bounds_mn.x), 4), round(float(bounds_mn.y), 4), round(float(bounds_mn.z), 4)],
        "bounds_blender_max": [round(float(bounds_mx.x), 4), round(float(bounds_mx.y), 4), round(float(bounds_mx.z), 4)],
        "bounds_unity_min": [round(-float(bounds_mx.x), 4), round(float(bounds_mn.z), 4), round(-float(bounds_mx.y), 4)],
        "bounds_unity_max": [round(-float(bounds_mn.x), 4), round(float(bounds_mx.z), 4), round(-float(bounds_mn.y), 4)],
        "floor_z_blender": round(float(floor_z), 4),
        "floor_y_unity": round(float(floor_z), 4),
        "anchors": anchors_meta,
        "items": entries,
    }

    manifest_path = os.path.join(OUT_TEX_ROOMS, f"{room_key}_materials.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print(f"  [MATS] {room_key}: {len(entries)} materiais + FOV(H={fov_h_deg}/V={fov_v_deg}) -> {manifest_path}")
    return manifest


def add_empty(name, pos, rot_z_deg=0.0):
    e = bpy.data.objects.new(name, None)
    e.rotation_mode = 'XYZ'
    e.location = Vector(pos)
    e.rotation_euler = (0.0, 0.0, math.radians(rot_z_deg))
    bpy.context.scene.collection.objects.link(e)
    return e


def export_room_fbx(room_key, meshes, anchors):
    bpy.ops.object.select_all(action='DESELECT')
    for m in meshes:
        m.select_set(True)
    for a in anchors:
        a.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    out_fbx = os.path.join(OUT_MODELS, f"{room_key}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={'MESH', 'EMPTY'},
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='STRIP',
        embed_textures=False,
    )
    sz = os.path.getsize(out_fbx) / (1024 * 1024)
    print(f"  [FBX_OK] {out_fbx} ({sz:.2f} MB) | cam={tuple(round(v, 4) for v in anchors[0].location)} -> tgt={tuple(round(v, 4) for v in anchors[1].location)}")
    return out_fbx


def process_deck1_cockpit():
    print("\n=== DECK 1: CABINE DE CONTROLE (COCKPIT) ===")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pack = os.path.join(SRC_ROOT, "CABINE DE CONTROLE", "pack")
    meshes = import_combined_glb_room(os.path.join(pack, "combined_world", "glb", "scene_pbr.glb"))
    cam_a = create_camera_anchors_from_json(os.path.join(pack, "camera.json"))
    decimate_if_needed(meshes, 120000)
    mn, mx = normalize_with_anchors(meshes, cam_a, target_span_xy=18.5)
    fix_non_uv0_layers(meshes)

    anchors = list(cam_a) + [
        add_empty("Anchor_HeroSpawn",   (0.00, -3.50, 0.145),   0.0),
        add_empty("Anchor_StarMapHolo", (-0.41, -0.93, 0.145),  0.0),
        add_empty("Anchor_HelmConsole", (-3.80,  1.60, 0.660),  0.0),
        add_empty("Anchor_Elevator",    ( 3.85,  5.80, 0.185), -135.0),
    ]
    extract_full_materials_and_manifest(
        "mothership_deck1_cockpit", meshes, anchors, mn, mx, floor_z=0.145, fov_h_deg=60.0
    )
    export_room_fbx("mothership_deck1_cockpit", meshes, anchors)


def process_deck2_engineroom():
    print("\n=== DECK 2: SALA DE MAQUINAS (+ NICHO DO FERREIRO) ===")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pack = os.path.join(SRC_ROOT, "salademaquinas", "pack")
    meshes = import_separated_worldgen_room(os.path.join(pack, "separated_objects", "glb"))
    cam_a = create_camera_anchors_from_json(os.path.join(pack, "camera.json"))
    decimate_if_needed(meshes, 135000)
    mn, mx = normalize_with_anchors(meshes, cam_a, target_span_xy=32.5)
    fix_non_uv0_layers(meshes)

    # Calibra camera fixa do Deck 2 para enquadrar Elevador (esq), Reator+Turbinas (centro)
    # e TODA a oficina do Ferreiro (Anvil+Hammer, Counter, Dwarf inteiro sem corte na borda dir)
    cam_a[0].location = Vector((-0.82, -16.00, 2.05))
    cam_a[1].location = Vector((0.88, -4.00, 1.55))

    anchors = list(cam_a) + [
        add_empty("Anchor_DwarfCounter",   ( 4.42,  -8.55, 0.3644),    0.0),
        add_empty("Anchor_DwarfNpc",       ( 4.98,  -8.55, 0.3644),  -90.0),
        add_empty("Anchor_DwarfAnvil",     ( 4.58,  -6.15, 0.3644), -110.0),
        add_empty("Anchor_DwarfTrigger",   ( 2.85,  -7.45, 0.2320),   90.0),
        add_empty("Anchor_Elevator",       (-4.00,  -8.54, 0.2320),   90.0),
        add_empty("Anchor_HeroSpawn",      (-2.20,  -8.60, 0.2320),   90.0),
        add_empty("Anchor_ReactorCore",    (-0.22,  -1.37, 0.2320),  180.0),
        add_empty("Anchor_ShipCheckpoint", ( 0.00, -12.50, 0.2320),    0.0),
    ]
    extract_full_materials_and_manifest(
        "mothership_deck2_engineroom", meshes, anchors, mn, mx, floor_z=0.232, fov_h_deg=68.0
    )
    export_room_fbx("mothership_deck2_engineroom", meshes, anchors)


def process_deck3_quarters():
    print("\n=== DECK 3: DORMITORIOS E COZINHA (CAMERA FIXA RETA INALTERADA) ===")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pack = os.path.join(SRC_ROOT, "dormitorios e cozinha", "pack")
    meshes = import_separated_worldgen_room(os.path.join(pack, "separated_objects", "glb"))
    cam_a = create_camera_anchors_from_json(os.path.join(pack, "camera.json"))
    decimate_if_needed(meshes, 130000)
    mn, mx = normalize_with_anchors(meshes, cam_a, target_span_xy=25.0)
    fix_non_uv0_layers(meshes)

    # Garante camera reta inalterada de camera.json: [0.4933, -11.6900, 2.0880] -> [0.5374, -6.2271, 2.0390]
    anchors = list(cam_a) + [
        add_empty("Anchor_HeroSpawn",      ( 0.00, -5.50, 0.250),   0.0),
        add_empty("Anchor_Elevator",       ( 2.42, 11.40, 0.250), 180.0),
        add_empty("Anchor_KitchenCounter", (-2.50, -6.00, 0.250),  90.0),
        add_empty("Anchor_DiningTable",    (-2.00, -3.50, 0.250),   0.0),
        add_empty("Anchor_Cabins",         ( 3.80, -3.00, 0.250), -90.0),
    ]
    extract_full_materials_and_manifest(
        "mothership_deck3_quarters", meshes, anchors, mn, mx, floor_z=0.250, fov_h_deg=58.0
    )
    export_room_fbx("mothership_deck3_quarters", meshes, anchors)


def main():
    convert_blacksmith_anvil()
    process_deck1_cockpit()
    process_deck2_engineroom()
    process_deck3_quarters()
    print("\n=== ALL MOTHERSHIP ASSETS, UV0, MATERIALS & ANCHORS CONVERTED ===")


if __name__ == "__main__":
    main()
