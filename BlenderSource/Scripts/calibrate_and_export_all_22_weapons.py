import bpy, os, math, zipfile
from mathutils import Vector, Euler, Matrix

SRC_UNICAS = r"d:\Planet Discover\BlenderSource\weapons\UNICAS"
SRC_LEND   = r"d:\Planet Discover\BlenderSource\weapons\lendarias"
OUT_FBX    = r"d:\Planet Discover\Game\Assets\Resources\Models\Weapons"
OUT_TEX    = r"d:\Planet Discover\Game\Assets\Resources\Textures\Weapons"
AUDIT_DIR  = r"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24\scratch\weapons_hand_test"
HERO_FBX   = r"d:\Planet Discover\Game\Assets\Resources\Models\Characters\Hero_Male_Base.fbx"
ANIM_IDLE  = r"d:\Planet Discover\Game\Assets\Resources\Animations\Hero\Sword_and_Shield_Pack_sword and shield idle.fbx"
ANIM_SLASH = r"d:\Planet Discover\Game\Assets\Resources\Animations\Hero\Sword_and_Shield_Pack_sword and shield slash.fbx"

os.makedirs(OUT_FBX, exist_ok=True)
os.makedirs(OUT_TEX, exist_ok=True)
os.makedirs(AUDIT_DIR, exist_ok=True)

# Convenção Canônica Blender (ao exportar FBX para Unity com bake_space_transform=True):
# - Origem (0, 0, 0) = centro exato da empunhadura (onde a mão direita/esquerda fecha)
# - Eixo +Z (Blender) -> +Y (Unity) = direção do cabo até a ponta da lâmina / boca do cano
# - Eixo -Y (Blender) -> +Z (Unity) = frente do fio / mira / face frontal do escudo
#
# Cada tupla:
# (src_path, out_name, target_len, max_tris, rot_xyz_deg, grip_z_frac, split_mode, is_offhand_shield)
# split_mode: None | "keep_left_x" (descarta cópia de perfil X>0) | "keep_right_x"
SPECS = [
    # ===== 9 ARMAS ÚNICAS (TIER 6 — HERÓIS LENDÁRIOS) =====
    (os.path.join(SRC_UNICAS, "ESPADA DE PENA.glb"),                 "wpn_leg_paladina_solar",     1.22, 12000, (0, 0, 0),      0.14, None, False),
    (os.path.join(SRC_UNICAS, "ESPADA PRINCIPAL.glb"),               "wpn_leg_grao_arquiteto",     1.42, 12000, (0, 0, 0),      0.14, None, False),
    (os.path.join(SRC_UNICAS, "RIFLE DE LONGO ALCANCE.glb"),         "wpn_leg_engenheiro",         1.18, 12000, (0, -90, 0),    0.26, None, False),
    (os.path.join(SRC_UNICAS, "agentic_0005_pack_glb_model.glb"),    "wpn_leg_inquisidor",         1.18, 12000, (0, -45, 0),    0.16, None, False),
    (os.path.join(SRC_UNICAS, "CHICOTE DE MATO.glb"),                "wpn_leg_hibrida",            1.30, 12000, (0, 0, 0),      0.12, None, False),
    (os.path.join(SRC_UNICAS, "ESPADA 2 VERMELHA.glb"),              "wpn_leg_quebradora",         1.38, 12000, (0, 0, 0),      0.14, None, False),
    (os.path.join(SRC_UNICAS, "amcora com faixa roxa.glb"),          "wpn_leg_mercenario",         1.50, 12000, (0, 0, 0),      0.38, None, False),
    (os.path.join(SRC_UNICAS, "esperacompapeis.usdz"),               "wpn_leg_gemeos",             0.42, 12000, (0, 0, 0),      0.50, None, False),
    (os.path.join(SRC_UNICAS, "triddente.glb"),                      "wpn_leg_corsario",           1.58, 14000, (0, -40, 0),    0.22, None, False),

    # ===== 6 ARMAS / ESCUDO ULTRA LENDÁRIOS (TIER 5) =====
    (os.path.join(SRC_UNICAS, r"foiceampulheta\base_basic_pbr.glb"), "wpn_ultra_foice_ampulheta",  1.56, 10000, (0, 0, 0),      0.35, None, False),
    (os.path.join(SRC_UNICAS, "FOICE - 7.glb"),                      "wpn_ultra_foice_abissal",    1.56, 12000, (90, 0, 0),     0.32, None, False),
    (os.path.join(SRC_UNICAS, "ESPADA LIRA.glb"),                    "wpn_ultra_espada_lira",      1.15, 10000, (0, -90, 0),    0.16, None, False),
    (os.path.join(SRC_UNICAS, "arma do batman.glb"),                 "wpn_ultra_meialua_runica",   0.78, 10000, (0, 0, 0),      0.50, None, False),
    (os.path.join(SRC_UNICAS, "leques.glb"),                         "wpn_ultra_leques_eclipse",   0.52, 10000, (0, 0, 0),      0.15, "keep_left_x", False),
    (os.path.join(SRC_UNICAS, r"ESCUDO\base_basic_pbr.usdz"),        "eq_ultra_escudo_nacar",      0.78,  9000, (0, 0, 0),      0.50, None, True),

    # ===== 7 ARMAS LENDÁRIAS (TIER 4 — BlenderSource/weapons/lendarias — removendo 2ª vista de turnaround!) =====
    (os.path.join(SRC_LEND, "ESCUDO - LENDARIO.glb"),                "eq_t4_escudo_lendario",      0.82, 10000, (0, 0, 0),      0.50, "keep_left_x", True),
    (os.path.join(SRC_LEND, "LENDARIA - LUVA.glb"),                  "wpn_t4_luva_lendaria",       0.38,  8000, (0, 0, 0),      0.40, "keep_left_x", False),
    (os.path.join(SRC_LEND, "LENDARIA ESPADA 2 MAOS.glb"),           "wpn_t4_espada_2m",           1.48, 10000, (0, 0, 0),      0.14, "keep_left_x", False),
    (os.path.join(SRC_LEND, "LENDARIA ESPADA.glb"),                  "wpn_t4_espada_1m",           1.18,  8000, (0, 0, 0),      0.14, "keep_left_x", False),
    (os.path.join(SRC_LEND, "LENDARIA LANÇA.glb"),                   "wpn_t4_lanca_lendaria",      1.78, 10000, (0, 0, 0),      0.34, "keep_left_x", False),
    (os.path.join(SRC_LEND, "LENDARIA RIFLE LONGO ALCANCE.glb"),     "wpn_t4_rifle_lendario",      1.15, 10000, (0, 0, 0),      0.24, "keep_left_x", False),
    (os.path.join(SRC_LEND, "LENDARIA STAF.glb"),                    "wpn_t4_cajado_lendario",     1.72, 10000, (0, 0, 0),      0.42, "keep_left_x", False),
]

def extract_usdz_textures(usdz_path, prefix):
    extracted = {}
    with zipfile.ZipFile(usdz_path, 'r') as zf:
        for info in zf.infolist():
            low = info.filename.lower()
            if low.endswith((".png", ".jpg", ".jpeg")):
                base = os.path.basename(info.filename)
                out_p = os.path.join(OUT_TEX, f"{prefix}_{base}")
                with zf.open(info) as sf, open(out_p, "wb") as df:
                    df.write(sf.read())
                if "diffuse" in low or "albedo" in low: extracted["diffuse"] = out_p
                elif "normal" in low: extracted["normal"] = out_p
                elif "rough" in low: extracted["roughness"] = out_p
                elif "metal" in low: extracted["metallic"] = out_p
    return extracted

def apply_pbr_tex(obj, tex_dict, mat_name):
    mat = bpy.data.materials.new(mat_name)
    mat.use_nodes = True
    nt = mat.node_tree; nt.nodes.clear()
    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])
    if "diffuse" in tex_dict:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(tex_dict["diffuse"], check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if "metallic" in tex_dict:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(tex_dict["metallic"], check_existing=True)
        t.image.colorspace_settings.name = 'Non-Color'; nt.links.new(t.outputs["Color"], bsdf.inputs["Metallic"])
    if "roughness" in tex_dict:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(tex_dict["roughness"], check_existing=True)
        t.image.colorspace_settings.name = 'Non-Color'; nt.links.new(t.outputs["Color"], bsdf.inputs["Roughness"])
    if "normal" in tex_dict:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(tex_dict["normal"], check_existing=True)
        t.image.colorspace_settings.name = 'Non-Color'
        nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    obj.data.materials.clear(); obj.data.materials.append(mat)

def get_world_bbox(obj):
    bpy.context.view_layer.update()
    mn = Vector((1e9,1e9,1e9)); mx = Vector((-1e9,-1e9,-1e9))
    for c in obj.bound_box:
        wc = obj.matrix_world @ Vector(c)
        for k in range(3):
            mn[k] = min(mn[k], wc[k]); mx[k] = max(mx[k], wc[k])
    return mn, mx

def keep_only_primary_half(obj, mode):
    # Para arquivos com 2 cópias lado a lado (turnaround ou 2 leques), separa por ilha/metade X e mantém apenas a cópia esquerda!
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    mn, mx = get_world_bbox(obj)
    mid_x = (mn.x + mx.x) * 0.5
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.separate(type='LOOSE')
    bpy.ops.object.mode_set(mode='OBJECT')
    parts = [o for o in bpy.data.objects if o.type == 'MESH']
    kept = []
    for p in parts:
        pmn, pmx = get_world_bbox(p)
        cx = (pmn.x + pmx.x) * 0.5
        keep = (cx <= mid_x) if mode == "keep_left_x" else (cx >= mid_x)
        if keep:
            kept.append(p)
        else:
            bpy.data.objects.remove(p, do_unlink=True)
    if not kept:
        return None
    bpy.ops.object.select_all(action='DESELECT')
    for k in kept: k.select_set(True)
    bpy.context.view_layer.objects.active = kept[0]
    if len(kept) > 1:
        bpy.ops.object.join()
    return bpy.context.view_layer.objects.active

for src_path, out_name, target_len, max_tris, rot_deg, grip_frac, split_mode, is_shield in SPECS:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ext = os.path.splitext(src_path)[1].lower()
    if ext in (".glb", ".gltf"): bpy.ops.import_scene.gltf(filepath=src_path)
    elif ext in (".usdz", ".usd"): bpy.ops.wm.usd_import(filepath=src_path)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        print(f"FAIL_NO_MESH: {out_name}")
        continue

    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active

    if split_mode:
        obj = keep_only_primary_half(obj, split_mode)
        if obj is None:
            print(f"FAIL_SPLIT: {out_name}")
            continue

    obj.name = out_name

    if out_name == "eq_ultra_escudo_nacar":
        td = extract_usdz_textures(src_path, out_name)
        apply_pbr_tex(obj, td, "Mat_Escudo_Nacar_PBR")

    if out_name == "wpn_ultra_foice_ampulheta":
        em = os.path.join(SRC_UNICAS, r"foiceampulheta\texture_emissive.png")
        if os.path.exists(em) and obj.data.materials:
            mat = obj.data.materials[0]
            if mat and mat.use_nodes:
                nt = mat.node_tree
                bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
                if bsdf:
                    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(em, check_existing=True)
                    nt.links.new(t.outputs["Color"], bsdf.inputs["Emission"])
                    bsdf.inputs["Emission Strength"].default_value = 1.8

    # Aplica rotação canônica para que +Z seja sempre do cabo -> ponta da arma
    if any(abs(a) > 0.1 for a in rot_deg):
        obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    # Decimate seguro
    pb = len(obj.data.polygons)
    if pb > max_tris:
        mod = obj.modifiers.new("Dec", type='DECIMATE')
        mod.ratio = max(0.015, min(1.0, max_tris / float(pb)))
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Escala real em metros
    mn, mx = get_world_bbox(obj)
    dims = mx - mn
    sf = target_len / max(dims.x, dims.y, dims.z, 0.001)
    obj.scale = (sf, sf, sf)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    # Posiciona pivô (0,0,0) exatamente na empunhadura!
    mn, mx = get_world_bbox(obj)
    center = (mn + mx) * 0.5
    grip_z = mn.z + (mx.z - mn.z) * grip_frac
    obj.location = (-center.x, -center.y, -grip_z)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    for o in list(bpy.data.objects):
        if o != obj: bpy.data.objects.remove(o, do_unlink=True)
    try: bpy.ops.file.pack_all()
    except Exception: pass

    out_p = os.path.join(OUT_FBX, f"{out_name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_p, use_selection=False,
        apply_scale_options='FBX_SCALE_ALL',
        path_mode='COPY', embed_textures=True,
        bake_space_transform=True
    )
    mn2, mx2 = get_world_bbox(obj)
    d2 = mx2 - mn2
    print(f"CAL_OK: {out_name}.fbx | polys={len(obj.data.polygons)} | dims=({d2.x:.2f},{d2.y:.2f},{d2.z:.2f}) | z=[{mn2.z:.2f}..{mx2.z:.2f}]")

print("ALL_22_CALIBRATED_DONE")
