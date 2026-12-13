"""
Pipeline AAA High-to-Low Bake para a moeda 3D oficial SOB (`sob - moeda.zip`):
- Importa a malha original high-poly (~500k triângulos, 35 MB) com texturas PBR 2K + emissive.
- Constrói uma malha low-poly perfeitamente simétrica de moeda chanfrada (32 segmentos radiais = apenas ~384 triângulos / ~226 vértices)
  com UVs limpos sem sobreposição (Face Frontal Cara + Face Traseira Coroa + Borda Lateral Facetada).
- Executa Cycles Bake (Selected to Active) transferindo 100% do relevo 3D, filigrana dourada, runas ciano emissivas,
  normal map tangente e mapa Metallic/Smoothness da malha de 500k triângulos para 4 texturas 1K otimizadas para Unity URP:
  - Game/Assets/Resources/Textures/Currency/sob_coin_albedo.png
  - Game/Assets/Resources/Textures/Currency/sob_coin_normal.png
  - Game/Assets/Resources/Textures/Currency/sob_coin_metallic.png (R=Metallic, A=Smoothness para URP _MetallicGlossMap)
  - Game/Assets/Resources/Textures/Currency/sob_coin_emissive.png
- Normaliza a moeda deitada no plano horizontal (face dourada +Z Blender -> +Y Unity) no tamanho real de moeda
  (diâmetro 0,058 m = 5,8 cm; espessura 0,0102 m = 1,02 cm) com pivô exato em (0, 0, 0).
- Exporta `Game/Assets/Resources/Models/Currency/sob_coin.fbx` (`isReadable: 1`, ~25 KB) + todos os `.meta` sem colisão de GUID.
- Gera renders de inspeção (close-up frente/verso/3-4 + comparativo real das pilhas 150 / 250 / 750 / 1500 / 4000 SOB ao lado do Avatar_M01).
"""

import math
import os
import uuid

import bpy
import bmesh
import numpy as np
from mathutils import Euler, Matrix, Vector
from PIL import Image

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SCRATCH_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/sob_coin"
INPUT_GLB = os.path.join(SCRATCH_DIR, "extracted", "base_basic_pbr.glb")
INPUT_EMISSIVE = os.path.join(SCRATCH_DIR, "extracted", "texture_emissive.png")
AVATAR_M01_FBX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars/Avatar_M01.fbx")

OUT_MODEL_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Currency")
OUT_TEX_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/Currency")
OUT_FBX = os.path.join(OUT_MODEL_DIR, "sob_coin.fbx")

COIN_DIAMETER_M = 0.058
COIN_THICKNESS_M = 0.0102
TEX_SIZE = 1024
RADIAL_SEGS = 32


def load_existing_guids():
    guids = set()
    assets_root = os.path.join(REPO_ROOT, "Game/Assets")
    for root, _, files in os.walk(assets_root):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            p = os.path.join(root, fn)
            try:
                with open(p, "r", encoding="utf-8", errors="ignore") as f:
                    for _ in range(5):
                        line = f.readline()
                        if line.startswith("guid:"):
                            guids.add(line.split(":", 1)[1].strip())
                            break
            except OSError:
                pass
    return guids


def fresh_guid(existing, existing_meta_path=None):
    if existing_meta_path and os.path.exists(existing_meta_path):
        try:
            with open(existing_meta_path, "r", encoding="utf-8", errors="ignore") as f:
                for _ in range(5):
                    line = f.readline()
                    if line.startswith("guid:"):
                        g = line.split(":", 1)[1].strip()
                        if len(g) == 32:
                            return g
        except OSError:
            pass
    while True:
        g = uuid.uuid4().hex
        if g not in existing:
            existing.add(g)
            return g


def write_folder_meta(folder_path, existing_guids):
    meta_path = folder_path.rstrip("/") + ".meta"
    g = fresh_guid(existing_guids, meta_path)
    content = f"""fileFormatVersion: 2
guid: {g}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_fbx_meta(fbx_path, existing_guids, is_readable=1):
    meta_path = fbx_path + ".meta"
    g = fresh_guid(existing_guids, meta_path)
    template_path = os.path.join(
        REPO_ROOT,
        "Game/Assets/Resources/Models/Equipment/eq_t4_hv_tita_solar.fbx.meta",
    )
    with open(template_path, "r", encoding="utf-8") as f:
        text = f.read()
    out_lines = []
    for line in text.splitlines():
        if line.startswith("guid:"):
            out_lines.append(f"guid: {g}")
        elif line.strip().startswith("isReadable:"):
            indent = line[: len(line) - len(line.lstrip())]
            out_lines.append(f"{indent}isReadable: {is_readable}")
        else:
            out_lines.append(line)
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out_lines) + "\n")


def write_tex_meta(png_path, existing_guids, kind="albedo"):
    meta_path = png_path + ".meta"
    g = fresh_guid(existing_guids, meta_path)
    template_path = os.path.join(
        REPO_ROOT,
        "Game/Assets/Resources/Textures/Equipment/"
        + ("eq_t4_hv_tita_solar_normal.png.meta" if kind == "normal" else "eq_t4_hv_tita_solar_albedo.png.meta"),
    )
    with open(template_path, "r", encoding="utf-8") as f:
        text = f.read()
    out_lines = []
    for line in text.splitlines():
        if line.startswith("guid:"):
            out_lines.append(f"guid: {g}")
        elif kind == "metallic" and line.strip().startswith("sRGBTexture:"):
            indent = line[: len(line) - len(line.lstrip())]
            out_lines.append(f"{indent}sRGBTexture: 0")
        elif kind == "metallic" and line.strip().startswith("crunchedCompression:"):
            indent = line[: len(line) - len(line.lstrip())]
            out_lines.append(f"{indent}crunchedCompression: 0")
        elif kind == "metallic" and line.strip().startswith("textureCompression:"):
            indent = line[: len(line) - len(line.lstrip())]
            out_lines.append(f"{indent}textureCompression: 2")
        else:
            out_lines.append(line)
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out_lines) + "\n")


def build_lowpoly_coin_mesh(radius_xy, half_height_z, n_segs=RADIAL_SEGS):
    """
    Constrói moeda low-poly chanfrada limpa deitada no plano XY, centrada em (0,0,0),
    com perfil facetado combinando perfeitamente com a moeda original e UVs sem sobreposição:
      - Face superior + chanfro superior: disco UV em [0.02..0.48] x [0.36..0.96]
      - Face inferior + chanfro inferior: disco UV em [0.52..0.98] x [0.36..0.96]
      - Faixa lateral facetada: tira contínua UV em [0.02..0.98] x [0.04..0.30]
    """
    mesh = bpy.data.meshes.new("SOB_CoinMesh")
    obj = bpy.data.objects.new("SOB_Coin", mesh)
    bpy.context.scene.collection.objects.link(obj)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Perfil radial (r_frac, z_frac) correspondendo ao chanfro real do modelo high-poly
    r_mid = radius_xy * 0.48
    r_inner_bevel = radius_xy * 0.805
    r_outer = radius_xy * 1.000
    z_face = half_height_z * 1.000
    z_side = half_height_z * 0.560

    v_top_c = bm.verts.new((0.0, 0.0, z_face))
    v_bot_c = bm.verts.new((0.0, 0.0, -z_face))

    ring_specs = [
        (r_mid, z_face),          # 0: top mid
        (r_inner_bevel, z_face),  # 1: top bevel inner
        (r_outer, z_side),        # 2: top outer edge
        (r_outer, -z_side),       # 3: bottom outer edge
        (r_inner_bevel, -z_face), # 4: bottom bevel inner
        (r_mid, -z_face),         # 5: bottom mid
    ]
    rings = []
    for rad, zval in ring_specs:
        ring = []
        for i in range(n_segs):
            ang = (2.0 * math.pi * i) / n_segs
            ring.append(bm.verts.new((rad * math.cos(ang), rad * math.sin(ang), zval)))
        rings.append(ring)

    def top_uv(co):
        nx = co.x / (r_outer * 1.02)
        ny = co.y / (r_outer * 1.02)
        return (0.25 + nx * 0.225, 0.67 + ny * 0.285)

    def bot_uv(co):
        nx = -co.x / (r_outer * 1.02)
        ny = co.y / (r_outer * 1.02)
        return (0.75 + nx * 0.225, 0.67 + ny * 0.285)

    # Top cap fan + mid ring + top bevel (normal +Z)
    for i in range(n_segs):
        j = (i + 1) % n_segs
        f = bm.faces.new((v_top_c, rings[0][i], rings[0][j]))
        for lp in f.loops:
            lp[uv_layer].uv = top_uv(lp.vert.co)

        for r_idx in (0, 1):
            f1 = bm.faces.new((rings[r_idx][i], rings[r_idx + 1][i], rings[r_idx + 1][j]))
            f2 = bm.faces.new((rings[r_idx][i], rings[r_idx + 1][j], rings[r_idx][j]))
            for face in (f1, f2):
                for lp in face.loops:
                    lp[uv_layer].uv = top_uv(lp.vert.co)

    # Side cylindrical edge strip (rings[2] <-> rings[3])
    for i in range(n_segs):
        j = (i + 1) % n_segs
        u0 = 0.02 + 0.96 * (i / n_segs)
        u1 = 0.02 + 0.96 * ((i + 1) / n_segs)
        f1 = bm.faces.new((rings[2][i], rings[3][i], rings[3][j]))
        f2 = bm.faces.new((rings[2][i], rings[3][j], rings[2][j]))
        uvs_f1 = [(u0, 0.29), (u0, 0.04), (u1, 0.04)]
        uvs_f2 = [(u0, 0.29), (u1, 0.04), (u1, 0.29)]
        for lp, uv in zip(f1.loops, uvs_f1):
            lp[uv_layer].uv = uv
        for lp, uv in zip(f2.loops, uvs_f2):
            lp[uv_layer].uv = uv

    # Bottom bevel + bottom mid ring + bottom cap fan (normal -Z)
    for i in range(n_segs):
        j = (i + 1) % n_segs
        for r_idx in (3, 4):
            f1 = bm.faces.new((rings[r_idx][i], rings[r_idx + 1][i], rings[r_idx + 1][j]))
            f2 = bm.faces.new((rings[r_idx][i], rings[r_idx + 1][j], rings[r_idx][j]))
            for face in (f1, f2):
                for lp in face.loops:
                    lp[uv_layer].uv = bot_uv(lp.vert.co)

        f = bm.faces.new((v_bot_c, rings[5][j], rings[5][i]))
        for lp in f.loops:
            lp[uv_layer].uv = bot_uv(lp.vert.co)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    for poly in mesh.polygons:
        poly.use_smooth = True
    mesh.update()
    return obj


def set_highpoly_emission_source(hp_mat, image, is_linear=False):
    nt = hp_mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 1.0
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = image
    if is_linear:
        image.colorspace_settings.name = "Non-Color"
    else:
        image.colorspace_settings.name = "sRGB"
    nt.links.new(tex.outputs["Color"], em.inputs["Color"])
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])


def set_highpoly_normal_source(hp_mat, normal_image):
    nt = hp_mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = normal_image
    normal_image.colorspace_settings.name = "Non-Color"
    nrm = nt.nodes.new("ShaderNodeNormalMap")
    nrm.inputs["Strength"].default_value = 1.0
    nt.links.new(tex.outputs["Color"], nrm.inputs["Color"])
    nt.links.new(nrm.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])


def bake_pass(hp_obj, lp_obj, bake_type, img_name, is_non_color=False, cage_extrusion=0.14):
    bake_img = bpy.data.images.new(img_name, width=TEX_SIZE, height=TEX_SIZE, alpha=False, float_buffer=is_non_color)
    bake_img.colorspace_settings.name = "Non-Color" if is_non_color else "sRGB"

    lp_mat = lp_obj.data.materials[0]
    nt = lp_mat.node_tree
    tex_node = None
    for n in nt.nodes:
        if n.type == "TEX_IMAGE":
            tex_node = n
            break
    if tex_node is None:
        tex_node = nt.nodes.new("ShaderNodeTexImage")
    tex_node.image = bake_img
    for n in nt.nodes:
        n.select = False
    tex_node.select = True
    nt.nodes.active = tex_node

    bpy.ops.object.select_all(action="DESELECT")
    hp_obj.select_set(True)
    lp_obj.select_set(True)
    bpy.context.view_layer.objects.active = lp_obj

    scene = bpy.context.scene
    scene.render.bake.use_selected_to_active = True
    scene.render.bake.cage_extrusion = cage_extrusion
    scene.render.bake.max_ray_distance = cage_extrusion * 2.5
    scene.render.bake.margin = 12
    scene.render.bake.margin_type = "EXTEND"

    bpy.ops.object.bake(type=bake_type)
    arr = np.empty(TEX_SIZE * TEX_SIZE * 4, dtype=np.float32)
    bake_img.pixels.foreach_get(arr)
    arr = np.flipud(arr.reshape((TEX_SIZE, TEX_SIZE, 4)))
    return np.clip(arr, 0.0, 1.0)


def linear_to_srgb_u8(arr_rgb):
    # Blender EMIT bake pixels ficam em linear -> converte para sRGB antes de salvar PNG!
    a = np.clip(arr_rgb, 0.0, 1.0)
    srgb = np.where(a <= 0.0031308, a * 12.92, 1.055 * np.power(np.maximum(a, 1e-8), 1.0 / 2.4) - 0.055)
    return (np.clip(srgb, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)


def run_bake_and_export():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=INPUT_GLB)

    hp_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for m in hp_meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = hp_meshes[0]
    if len(hp_meshes) > 1:
        bpy.ops.object.join()
    hp_obj = bpy.context.view_layer.objects.active
    hp_obj.name = "SOB_Coin_HighPoly"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Deita o high-poly no plano XY (Rx(-90°): face dourada frontal -Y -> +Z cima em Blender -> +Y cima em Unity)
    rot_m = Euler((math.radians(-90.0), 0.0, 0.0), "XYZ").to_matrix().to_4x4()
    hp_obj.data.transform(rot_m)
    hp_obj.data.update()

    # Centraliza exatamente em (0, 0, 0) mantendo escala ~1,90 m para máxima precisão do raycast de bake
    xs = [v.co.x for v in hp_obj.data.vertices]
    ys = [v.co.y for v in hp_obj.data.vertices]
    zs = [v.co.z for v in hp_obj.data.vertices]
    cx = 0.5 * (min(xs) + max(xs))
    cy = 0.5 * (min(ys) + max(ys))
    cz = 0.5 * (min(zs) + max(zs))
    for v in hp_obj.data.vertices:
        v.co.x -= cx
        v.co.y -= cy
        v.co.z -= cz
    hp_obj.data.update()

    rad_xy = 0.5 * max(max(xs) - min(xs), max(ys) - min(ys))
    half_z = 0.5 * (max(zs) - min(zs))
    print(f"High-poly laid flat & centered: rad_xy={rad_xy:.4f}m, half_z={half_z:.4f}m, polys={len(hp_obj.data.polygons)}")

    # Localiza imagens originais do GLB + emissive externo
    diffuse_img = None
    mr_img = None
    normal_img = None
    for img in bpy.data.images:
        nm = img.name.lower()
        if "diffuse" in nm or "basecolor" in nm or "albedo" in nm:
            diffuse_img = img
        elif "metallic" in nm or "roughness" in nm:
            mr_img = img
        elif "normal" in nm:
            normal_img = img

    emissive_img = bpy.data.images.load(INPUT_EMISSIVE)

    # Constrói moeda low-poly limpa exatamente no envelope da moeda high-poly
    lp_obj = build_lowpoly_coin_mesh(rad_xy, half_z, n_segs=RADIAL_SEGS)
    lp_mat = bpy.data.materials.new("Mat_SOB_Coin")
    lp_mat.use_nodes = True
    lp_obj.data.materials.append(lp_mat)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 8
    scene.cycles.use_denoising = False
    scene.view_settings.view_transform = "Standard"

    hp_mat = hp_obj.data.materials[0]
    hp_mat.use_nodes = True

    os.makedirs(OUT_TEX_DIR, exist_ok=True)

    # 1) Bake Albedo 1K
    set_highpoly_emission_source(hp_mat, diffuse_img, is_linear=False)
    alb_lin = bake_pass(hp_obj, lp_obj, "EMIT", "Bake_Albedo", is_non_color=False)
    alb_u8 = linear_to_srgb_u8(alb_lin[:, :, :3])
    Image.fromarray(alb_u8, mode="RGB").save(os.path.join(OUT_TEX_DIR, "sob_coin_albedo.png"), compress_level=4)
    print("Baked sob_coin_albedo.png")

    # 2) Bake Emissive 1K
    set_highpoly_emission_source(hp_mat, emissive_img, is_linear=False)
    em_lin = bake_pass(hp_obj, lp_obj, "EMIT", "Bake_Emissive", is_non_color=False)
    em_u8 = linear_to_srgb_u8(em_lin[:, :, :3])
    Image.fromarray(em_u8, mode="RGB").save(os.path.join(OUT_TEX_DIR, "sob_coin_emissive.png"), compress_level=4)
    print("Baked sob_coin_emissive.png")

    # 3) Bake Metallic/Roughness 1K linear -> Unity URP _MetallicGlossMap (R=G=B=Metallic, A=1-Roughness)
    set_highpoly_emission_source(hp_mat, mr_img, is_linear=True)
    mr_lin = bake_pass(hp_obj, lp_obj, "EMIT", "Bake_MR", is_non_color=True)
    metallic = np.clip(mr_lin[:, :, 2] * 1.15, 0.0, 1.0)
    roughness = np.clip(mr_lin[:, :, 1], 0.08, 0.92)
    smoothness = np.clip(1.0 - roughness, 0.14, 0.94)
    unity_ms = np.zeros((TEX_SIZE, TEX_SIZE, 4), dtype=np.uint8)
    m_u8 = (metallic * 255.0 + 0.5).astype(np.uint8)
    s_u8 = (smoothness * 255.0 + 0.5).astype(np.uint8)
    unity_ms[:, :, 0] = m_u8
    unity_ms[:, :, 1] = m_u8
    unity_ms[:, :, 2] = m_u8
    unity_ms[:, :, 3] = s_u8
    Image.fromarray(unity_ms, mode="RGBA").save(os.path.join(OUT_TEX_DIR, "sob_coin_metallic.png"), compress_level=4)
    print("Baked sob_coin_metallic.png")

    # 4) Bake Normal Tangent 1K (captura relevo real 500k + micro-normal original!)
    scene.cycles.samples = 16
    set_highpoly_normal_source(hp_mat, normal_img)
    nrm_lin = bake_pass(hp_obj, lp_obj, "NORMAL", "Bake_Normal", is_non_color=True)
    nrm_u8 = (np.clip(nrm_lin[:, :, :3], 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)
    Image.fromarray(nrm_u8, mode="RGB").save(os.path.join(OUT_TEX_DIR, "sob_coin_normal.png"), compress_level=4)
    print("Baked sob_coin_normal.png")

    # Escala moeda low-poly para dimensões reais de moeda (5,8 cm x 1,02 cm)
    sx = (COIN_DIAMETER_M * 0.5) / rad_xy
    sz = (COIN_THICKNESS_M * 0.5) / half_z
    for v in lp_obj.data.vertices:
        v.co.x *= sx
        v.co.y *= sx
        v.co.z *= sz
    lp_obj.data.update()

    # Limpa shader do material da moeda para exportação limpa
    lp_mat.node_tree.nodes.clear()
    out = lp_mat.node_tree.nodes.new("ShaderNodeOutputMaterial")
    bsdf = lp_mat.node_tree.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Metallic"].default_value = 0.72
    bsdf.inputs["Roughness"].default_value = 0.28
    lp_mat.node_tree.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # Exporta FBX binário para Unity
    os.makedirs(OUT_MODEL_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    lp_obj.select_set(True)
    bpy.context.view_layer.objects.active = lp_obj
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="AUTO",
        embed_textures=False,
    )
    print(
        f"Exported clean low-poly SOB coin FBX: {OUT_FBX} ({os.path.getsize(OUT_FBX):,} bytes), "
        f"verts={len(lp_obj.data.vertices)}, polys={len(lp_obj.data.polygons)}"
    )

    # Gera metas sem colisão de GUID
    existing = load_existing_guids()
    write_folder_meta(OUT_MODEL_DIR, existing)
    write_folder_meta(OUT_TEX_DIR, existing)
    write_fbx_meta(OUT_FBX, existing, is_readable=1)
    write_tex_meta(os.path.join(OUT_TEX_DIR, "sob_coin_albedo.png"), existing, kind="albedo")
    write_tex_meta(os.path.join(OUT_TEX_DIR, "sob_coin_normal.png"), existing, kind="normal")
    write_tex_meta(os.path.join(OUT_TEX_DIR, "sob_coin_metallic.png"), existing, kind="metallic")
    write_tex_meta(os.path.join(OUT_TEX_DIR, "sob_coin_emissive.png"), existing, kind="emissive")
    print("Generated all .meta files cleanly.")


def build_coin_material_for_render():
    mat = bpy.data.materials.new("Mat_SOB_Coin_Render")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_alb = nt.nodes.new("ShaderNodeTexImage")
    tex_alb.image = bpy.data.images.load(os.path.join(OUT_TEX_DIR, "sob_coin_albedo.png"))
    nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    tex_nrm = nt.nodes.new("ShaderNodeTexImage")
    tex_nrm.image = bpy.data.images.load(os.path.join(OUT_TEX_DIR, "sob_coin_normal.png"))
    tex_nrm.image.colorspace_settings.name = "Non-Color"
    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    tex_ms = nt.nodes.new("ShaderNodeTexImage")
    tex_ms.image = bpy.data.images.load(os.path.join(OUT_TEX_DIR, "sob_coin_metallic.png"))
    tex_ms.image.colorspace_settings.name = "Non-Color"
    nt.links.new(tex_ms.outputs["Color"], bsdf.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(tex_ms.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])

    tex_em = nt.nodes.new("ShaderNodeTexImage")
    tex_em.image = bpy.data.images.load(os.path.join(OUT_TEX_DIR, "sob_coin_emissive.png"))
    nt.links.new(tex_em.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 2.0
    return mat


def hash01(seed):
    n = ((seed & 0xFFFFFFFF) * 747796405 + 2891336453) & 0xFFFFFFFF
    shift = ((n >> 28) + 4) & 31
    n = (((n >> shift) ^ n) * 277803737) & 0xFFFFFFFF
    n = ((n >> 22) ^ n) & 0xFFFFFFFF
    return (n & 0x00FFFFFF) / 16777215.0


def compute_pile_coin_count(sob):
    if sob <= 0: return 0
    if sob <= 5: return sob
    if sob <= 25: return 6 + int(math.floor(((sob - 6.0) / 19.0) * 7.99))
    if sob <= 249: return 14 + int(math.floor(((sob - 26.0) / 223.0) * 38.99))
    if sob <= 749: return 58 + int(math.floor(((sob - 250.0) / 499.0) * 54.99))
    if sob <= 1499: return 118 + int(math.floor(((sob - 750.0) / 749.0) * 60.99))
    if sob <= 2999: return 184 + int(math.floor(((sob - 1500.0) / 1499.0) * 48.99))
    hi = min(1.0, math.log(sob / 3000.0 + 1.0) / math.log(9.5))
    return min(280, 236 + int(math.floor(hi * (280 - 236))))


def build_pile_plan_py(sob, seed=42):
    """Espelho fiel em Python de WorldLootDropRules.BuildSobCoinPilePlan para renderizar exatamente o que o Unity monta."""
    count = compute_pile_coin_count(sob)
    D, R, T = COIN_DIAMETER_M, COIN_DIAMETER_M * 0.5, COIN_THICKNESS_M
    golden = 2.39996323
    coins = []
    support = []
    max_r = R

    if count == 1:
        coins.append((0.0, T * 0.5, 0.0, 0.0, hash01(seed * 31 + 7) * 360.0, 0.0))
        return coins

    stack_budget = max(2, count - 1) if count <= 4 else max(3, int(round(count * 0.62)))
    target_cols = (
        1 if count <= 6 else
        2 if count <= 14 else
        4 if count <= 26 else
        7 if count <= 54 else
        11 if count <= 95 else
        16 if count <= 145 else
        22 if count <= 205 else 28
    )
    target_cols = min(target_cols, max(1, stack_budget // 2))
    hex_sp = D * 1.07
    base_rot = hash01(seed * 23 + 5) * 2.0 * math.pi
    cos_b, sin_b = math.cos(base_rot), math.sin(base_rot)
    max_ring = 0 if target_cols <= 1 else (1 if target_cols <= 7 else (2 if target_cols <= 19 else 3))

    cands = []
    for q in range(-max_ring, max_ring + 1):
        for rh in range(-max_ring, max_ring + 1):
            sh = -q - rh
            ring = max(abs(q), abs(rh), abs(sh))
            if ring > max_ring:
                continue
            lx = hex_sp * (q + rh * 0.5)
            lz = hex_sp * (rh * 0.8660254)
            wx = lx * cos_b - lz * sin_b
            wz = lx * sin_b + lz * cos_b
            ch = seed + q * 97 + rh * 193
            if ring > 0:
                wx += (hash01(ch + 11) - 0.5) * D * 0.05
                wz += (hash01(ch + 29) - 0.5) * D * 0.05
            dist = math.hypot(wx, wz) + hash01(ch + 43) * 0.002
            cands.append((wx, wz, dist))
    cands.sort(key=lambda t: t[2])
    num_cols = min(target_cols, len(cands))
    max_col_d = max(hex_sp, cands[num_cols - 1][2]) if num_cols > 1 else hex_sp

    weights = []
    for c in range(num_cols):
        nr = 0.0 if num_cols == 1 else cands[c][2] / (max_col_d * 1.12)
        cone = max(0.22, 1.0 - (nr ** 1.15) * 0.72)
        jit = 0.88 + hash01(seed + c * 61 + 17) * 0.24
        weights.append(cone * jit)
    wsum = sum(weights)
    heights = [max(2, int(round(stack_budget * (w / wsum)))) for w in weights]
    idx = 0
    while sum(heights) < stack_budget:
        heights[idx % num_cols] += 1
        idx += 1
    idx = num_cols - 1
    while sum(heights) > stack_budget and any(h > 1 for h in heights):
        k = idx % num_cols
        if heights[k] > 1:
            heights[k] -= 1
        idx -= 1

    placed = 0
    for c in range(num_cols):
        bx, bz, _ = cands[c]
        dx = dz = 0.0
        for h in range(heights[c]):
            if placed >= count:
                break
            if h > 0:
                dx = max(-D * 0.08, min(D * 0.08, dx + (hash01(seed + placed * 41 + 3) - 0.5) * D * 0.045))
                dz = max(-D * 0.08, min(D * 0.08, dz + (hash01(seed + placed * 53 + 11) - 0.5) * D * 0.045))
            cx, cz = bx + dx, bz + dz
            cy = T * (0.5 + h * 0.985)
            tx = 0.0 if h == 0 else (hash01(seed + placed * 67 + 1) - 0.5) * 2.4
            tz = 0.0 if h == 0 else (hash01(seed + placed * 71 + 2) - 0.5) * 2.4
            yaw = hash01(seed + placed * 89 + 5) * 360.0
            flip = 180.0 if hash01(seed + placed * 97 + 7) < 0.42 else 0.0
            coins.append((cx, cy, cz, tx, yaw, flip + tz))
            support.append((cx, cz, cy + T * 0.5))
            max_r = max(max_r, math.hypot(cx, cz) + R)
            placed += 1

    core_r = max(D * 0.85, max_r - R * 0.35)
    rem = count - placed
    slope_cnt = int(round(rem * 0.60))

    def sample_h(px, pz):
        best = 0.0
        r2 = (R * 1.04) ** 2
        for sx, sz, sy in support:
            if (px - sx) ** 2 + (pz - sz) ** 2 <= r2 and sy > best:
                best = sy
        return best

    off = R * 0.78
    span = off * 2.0
    for i in range(rem):
        is_slope = i < slope_cnt and count >= 6
        if is_slope:
            u = 0.5 if slope_cnt <= 1 else i / (slope_cnt - 1)
            ang = (i + placed) * golden + hash01(seed + i * 37 + 13) * 0.45
            rad = core_r * (0.28 + 0.88 * math.sqrt(u))
        else:
            si = i - (slope_cnt if count >= 6 else 0)
            st = max(1, rem - (slope_cnt if count >= 6 else 0))
            u = 0.45 if st <= 1 else si / (st - 1)
            ang = (si + 3) * golden + hash01(seed + si * 59 + 19) * 0.52
            mn = core_r * 0.96 + R * 0.35
            mx = core_r * 1.44 + D * 0.85
            rad = mn + (mx - mn) * (0.12 + 0.88 * math.sqrt(u))
        cx, cz = math.cos(ang) * rad, math.sin(ang) * rad
        hc = sample_h(cx, cz)
        hpx, hnx = sample_h(cx + off, cz), sample_h(cx - off, cz)
        hpz, hnz = sample_h(cx, cz + off), sample_h(cx, cz - off)
        sx_s = (hpx - hnx) / span
        sz_s = (hpz - hnz) / span
        smag = math.hypot(sx_s, sz_s)
        if smag > 0.6745:
            sc = 0.6745 / smag
            sx_s *= sc
            sz_s *= sc
        invl = 1.0 / math.sqrt(sx_s * sx_s + 1.0 + sz_s * sz_s)
        nx, ny, nz = -sx_s * invl, invl, -sz_s * invl
        trad = math.acos(max(-1.0, min(1.0, ny)))
        tdeg = math.degrees(trad)
        yaw = math.degrees(math.atan2(nx, nz)) if tdeg > 1.5 else hash01(seed + placed * 107 + 9) * 360.0
        flip = 180.0 if hash01(seed + placed * 113 + 3) < 0.45 else 0.0
        mx_s = max(hc, hpx, hnx, hpz, hnz)
        mn_s = (hc * 2.0 + hpx + hnx + hpz + hnz) / 6.0
        min_cl = R * math.sin(trad) + (T * 0.5) * math.cos(trad)
        cy = max(min_cl, max(mn_s, mx_s - R * 0.58 * math.sin(trad)) + T * 0.50)
        coins.append((cx, cy, cz, tdeg, yaw, flip))
        support.append((cx, cz, cy + T * 0.50))
        placed += 1

    return coins


def render_verifications():
    # 1) Close-ups da moeda re-importada do FBX
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=OUT_FBX)
    coin_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    coin_obj.data.transform(coin_obj.matrix_world)
    coin_obj.matrix_world = Matrix.Identity(4)
    coin_obj.data.update()
    coin_mat = build_coin_material_for_render()
    coin_obj.data.materials.clear()
    coin_obj.data.materials.append(coin_mat)

    bb = [coin_obj.matrix_world @ Vector(c) for c in coin_obj.bound_box]
    sz = [max(v[i] for v in bb) - min(v[i] for v in bb) for i in range(3)]
    print(f"Verified re-imported FBX: verts={len(coin_obj.data.vertices)}, polys={len(coin_obj.data.polygons)}, size={[round(x,5) for x in sz]}")

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.world = bpy.data.worlds.new("W")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.10, 0.12, 0.16, 1.0)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 1.4

    ld = bpy.data.lights.new("Sun", type="SUN")
    ld.energy = 3.2
    lo = bpy.data.objects.new("Sun", ld)
    lo.rotation_euler = (math.radians(38), math.radians(15), math.radians(-35))
    scene.collection.objects.link(lo)

    cd = bpy.data.cameras.new("Cam")
    cd.clip_start = 0.002
    co = bpy.data.objects.new("Cam", cd)
    scene.collection.objects.link(co)
    scene.camera = co

    for tag, pos in [
        ("final_top", Vector((0.0, -0.008, 0.095))),
        ("final_iso", Vector((0.058, -0.064, 0.048))),
        ("final_bottom", Vector((0.0, 0.008, -0.095))),
    ]:
        co.location = pos
        co.rotation_euler = (Vector((0, 0, 0)) - pos).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(SCRATCH_DIR, f"{tag}.png")
        bpy.ops.render.render(write_still=True)

    # 2) Comparativo real das 5 pilhas (150, 250, 750, 1500, 4000 SOB) ao lado do Avatar_M01 (1,82 m)!
    coin_mesh_data = coin_obj.data
    bpy.data.objects.remove(coin_obj, do_unlink=True)

    # Chão escuro metálico
    bpy.ops.mesh.primitive_plane_add(size=8.0, location=(0, 0, 0))
    ground = bpy.context.active_object
    gmat = bpy.data.materials.new("Ground")
    gmat.use_nodes = True
    gmat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.07, 0.08, 0.10, 1.0)
    gmat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.80
    ground.data.materials.append(gmat)

    # Importa Avatar_M01 como referência real de escala humana (1,82 m)
    if os.path.exists(AVATAR_M01_FBX):
        bpy.ops.import_scene.fbx(filepath=AVATAR_M01_FBX)
        for o in bpy.data.objects:
            if o.name not in ("Sun", "Cam", "Plane") and o.parent is None:
                o.location = Vector((-1.05, 0.15, 0.0))

    # Monta as 5 pilhas lado a lado em linha para inspeção visual direta!
    pile_specs = [
        (150, -0.52, 0.0),
        (250, -0.10, 0.0),
        (750, 0.38, 0.0),
        (1500, 0.94, 0.0),
        (4000, 1.54, 0.0),
    ]
    for sob_amt, ox, oy in pile_specs:
        plan = build_pile_plan_py(sob_amt, seed=42)
        for idx, (ux, uy, uz, pitch, yaw, roll) in enumerate(plan):
            c_obj = bpy.data.objects.new(f"Coin_{sob_amt}_{idx}", coin_mesh_data)
            c_obj.location = Vector((ox + ux, oy + uz, uy))
            m_rot = (
                Matrix.Rotation(math.radians(-yaw), 4, "Z")
                @ Matrix.Rotation(math.radians(-pitch), 4, "X")
                @ Matrix.Rotation(math.radians(-roll), 4, "Y")
            )
            c_obj.rotation_euler = m_rot.to_euler()
            scene.collection.objects.link(c_obj)
        print(f"Spawned visual verification pile {sob_amt} SOB: {len(plan)} real coins")

    scene.render.resolution_x = 1280
    scene.render.resolution_y = 640
    scene.cycles.samples = 24
    co.location = Vector((0.40, -2.55, 1.15))
    co.rotation_euler = (Vector((0.35, 0.05, 0.32)) - co.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(SCRATCH_DIR, "verify_piles_vs_avatar.png")
    bpy.ops.render.render(write_still=True)

    # Close-up detalhado nos 3 morros centrais (250, 750, 1500 SOB)
    co.location = Vector((0.42, -1.15, 0.42))
    co.rotation_euler = (Vector((0.42, 0.0, 0.08)) - co.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(SCRATCH_DIR, "verify_piles_closeup.png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    run_bake_and_export()
    render_verifications()
