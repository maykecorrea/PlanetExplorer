import bpy, os, math, zipfile
from mathutils import Vector

SRC_ROOT = r"d:\Planet Discover\BlenderSource\weapons\UNICAS"
OUT_FBX_DIR = r"d:\Planet Discover\Game\Assets\Resources\Models\Weapons"
OUT_TEX_DIR = r"d:\Planet Discover\Game\Assets\Resources\Textures\Weapons"
os.makedirs(OUT_FBX_DIR, exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)

# (rel_source_path, out_fbx_basename, target_length_meters, max_tris)
WEAPONS = [
    # 9 Armas Únicas (Tier 6 — Heróis Lendários)
    ("ESPADA DE PENA.glb",                 "wpn_leg_paladina_solar",       1.25, 12000),
    ("ESPADA PRINCIPAL.glb",               "wpn_leg_grao_arquiteto",       1.48, 12000),
    ("RIFLE DE LONGO ALCANCE.glb",         "wpn_leg_engenheiro",           1.22, 12000),
    ("agentic_0005_pack_glb_model.glb",    "wpn_leg_inquisidor",           1.18, 12000),
    ("CHICOTE DE MATO.glb",                "wpn_leg_hibrida",              1.35, 12000),
    ("ESPADA 2 VERMELHA.glb",              "wpn_leg_quebradora",           1.52, 12000),
    ("amcora com faixa roxa.glb",          "wpn_leg_mercenario",           1.58, 12000),
    ("esperacompapeis.usdz",               "wpn_leg_gemeos",               0.52, 12000),
    ("triddente.glb",                      "wpn_leg_corsario",             1.68, 14000),

    # 6 Ultra Lendárias (Tier 5)
    (r"foiceampulheta\base_basic_pbr.glb", "wpn_ultra_foice_ampulheta",    1.62, 10000),
    ("FOICE - 7.glb",                      "wpn_ultra_foice_abissal",      1.58, 12000),
    ("ESPADA LIRA.glb",                    "wpn_ultra_espada_lira",        1.15, 10000),
    ("arma do batman.glb",                 "wpn_ultra_meialua_runica",     0.85, 10000),
    ("leques.glb",                         "wpn_ultra_leques_eclipse",     0.58, 12000),
    (r"ESCUDO\base_basic_pbr.usdz",        "eq_ultra_escudo_nacar",        0.88,  9000),
]

def extract_usdz_textures(usdz_path, prefix):
    extracted = {}
    with zipfile.ZipFile(usdz_path, 'r') as zf:
        for info in zf.infolist():
            low = info.filename.lower()
            if low.endswith((".png", ".jpg", ".jpeg")):
                base = os.path.basename(info.filename)
                out_p = os.path.join(OUT_TEX_DIR, f"{prefix}_{base}")
                with zf.open(info) as src_f, open(out_p, "wb") as dst_f:
                    dst_f.write(src_f.read())
                if "diffuse" in low or "albedo" in low or "color" in low:
                    extracted["diffuse"] = out_p
                elif "normal" in low:
                    extracted["normal"] = out_p
                elif "rough" in low:
                    extracted["roughness"] = out_p
                elif "metal" in low:
                    extracted["metallic"] = out_p
    return extracted

def apply_pbr_textures_to_object(obj, tex_dict, mat_name):
    mat = bpy.data.materials.new(mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

    if "diffuse" in tex_dict:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(tex_dict["diffuse"], check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if "metallic" in tex_dict:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(tex_dict["metallic"], check_existing=True)
        t.image.colorspace_settings.name = 'Non-Color'
        nt.links.new(t.outputs["Color"], bsdf.inputs["Metallic"])
    if "roughness" in tex_dict:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(tex_dict["roughness"], check_existing=True)
        t.image.colorspace_settings.name = 'Non-Color'
        nt.links.new(t.outputs["Color"], bsdf.inputs["Roughness"])
    if "normal" in tex_dict:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(tex_dict["normal"], check_existing=True)
        t.image.colorspace_settings.name = 'Non-Color'
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    obj.data.materials.clear()
    obj.data.materials.append(mat)

def process_one(rel_src, out_name, target_len, max_tris):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    src_path = os.path.join(SRC_ROOT, rel_src)
    ext = os.path.splitext(src_path)[1].lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=src_path)
    elif ext in (".usdz", ".usd"):
        bpy.ops.wm.usd_import(filepath=src_path)
    else:
        print(f"UNSUPPORTED: {rel_src}")
        return

    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        print(f"NO_MESH: {rel_src}")
        return

    # Remove transforms pai / aplica matrizes e une todas as sub-meshes em 1 único objeto limpo!
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()

    obj = bpy.context.view_layer.objects.active
    obj.name = out_name

    # Se for o Escudo USDZ, extrai e aplica as texturas PBR reais!
    if out_name == "eq_ultra_escudo_nacar":
        tex_dict = extract_usdz_textures(src_path, out_name)
        apply_pbr_textures_to_object(obj, tex_dict, "Mat_Escudo_Nacar_PBR")
        print(f"SHIELD_TEX_EXTRACTED={list(tex_dict.keys())}")

    # Se for foiceampulheta, vincula emissive se existir
    if out_name == "wpn_ultra_foice_ampulheta":
        em_path = os.path.join(SRC_ROOT, r"foiceampulheta\texture_emissive.png")
        if os.path.exists(em_path) and obj.data.materials:
            mat = obj.data.materials[0]
            if mat and mat.use_nodes:
                nt = mat.node_tree
                bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
                if bsdf:
                    t = nt.nodes.new("ShaderNodeTexImage")
                    t.image = bpy.data.images.load(em_path, check_existing=True)
                    nt.links.new(t.outputs["Color"], bsdf.inputs["Emission"])
                    bsdf.inputs["Emission Strength"].default_value = 1.8

    # Reduz polígonos se passar do orçamento WebGL (mantendo UVs e silhueta)
    poly_before = len(obj.data.polygons)
    if poly_before > max_tris:
        ratio = max(0.015, min(1.0, max_tris / float(poly_before)))
        mod = obj.modifiers.new("WebGLDecimate", type='DECIMATE')
        mod.ratio = ratio
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Normaliza escala para tamanho real de arma em metros e centraliza pivô na base/empunhadura
    bpy.context.view_layer.update()
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for c in obj.bound_box:
        wc = obj.matrix_world @ Vector(c)
        min_v.x = min(min_v.x, wc.x); min_v.y = min(min_v.y, wc.y); min_v.z = min(min_v.z, wc.z)
        max_v.x = max(max_v.x, wc.x); max_v.y = max(max_v.y, wc.y); max_v.z = max(max_v.z, wc.z)
    dims = max_v - min_v
    cur_max = max(dims.x, dims.y, dims.z, 0.001)
    sf = target_len / cur_max
    obj.scale = (sf, sf, sf)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    # Recalcula bounds pós-escala e traz centro XY para 0 e base Z para -0.15 (empunhadura)
    bpy.context.view_layer.update()
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for c in obj.bound_box:
        wc = obj.matrix_world @ Vector(c)
        min_v.x = min(min_v.x, wc.x); min_v.y = min(min_v.y, wc.y); min_v.z = min(min_v.z, wc.z)
        max_v.x = max(max_v.x, wc.x); max_v.y = max(max_v.y, wc.y); max_v.z = max(max_v.z, wc.z)
    center = (min_v + max_v) * 0.5
    if out_name in ("eq_ultra_escudo_nacar", "wpn_leg_gemeos"):
        obj.location = (-center.x, -center.y, -center.z)
    else:
        grip_z = min_v.z + (max_v.z - min_v.z) * 0.18
        obj.location = (-center.x, -center.y, -grip_z)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Remove objetos extras (empties, luzes, etc.)
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)

    # Empacota texturas dentro do FBX (COPY + embed_textures=True) para Unity importar PBR automático!
    try:
        bpy.ops.file.pack_all()
    except Exception:
        pass

    out_fbx = os.path.join(OUT_FBX_DIR, f"{out_name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=False,
        apply_scale_options='FBX_SCALE_ALL',
        path_mode='COPY',
        embed_textures=True,
        bake_space_transform=True
    )
    poly_after = len(obj.data.polygons)
    kb = os.path.getsize(out_fbx) / 1024.0
    print(f"EXPORTED_OK: {out_name}.fbx | polys {poly_before}->{poly_after} | mats={len(obj.data.materials)} | {kb:.0f} KB")

for item in WEAPONS:
    try:
        process_one(*item)
    except Exception as e:
        print(f"EXPORT_FAIL: {item[1]} -> {e}")
print("ALL_15_WEAPONS_DONE")
