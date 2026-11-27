import bpy
import bmesh
import math
import mathutils
import numpy as np
import os
import sys
import tempfile
import zipfile

PROJECT_ROOT = r"d:\Planet Discover"
SRC_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters")
MIXAMO_TPOSE_FBX = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Hero_TPose_Avatar.fbx")
MIXAMO_RUN_FBX = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Running.fbx")
OUT_FBX_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Classes")
OUT_TEX_DIR = os.path.join(OUT_FBX_DIR, "Textures")
OUT_BLEND_DIR = os.path.join(SRC_DIR, "RiggedClasses")
PREVIEW_DIR = os.path.join(PROJECT_ROOT, "FlowAssets", "Previews", "ClassesRigged")
ARTIFACT_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24"

TARGET_HEIGHT = 1.80
TARGET_TRIS = 22000

CLASS_MAP = [
    ("1. Sucateiro",            "Class_00_Sucateiro"),
    ("2. Bio-Alquimista",       "Class_01_BioAlquimista"),
    ("3. Luminar",              "Class_02_Luminar"),
    ("4. Terraformador",        "Class_03_Terraformador"),
    ("5. Vanguarda",            "Class_04_Vanguarda"),
    ("6. Emissário",            "Class_05_Emissario"),
    ("7. Sintetizador",         "Class_06_Sintetizador"),
    ("8. Lançador Orbital",     "Class_07_LancadorOrbital"),
    ("9. Cibermonge",           "Class_08_Cibermonge"),
    ("10. Psiônico",            "Class_09_Psionico"),
    ("11. Cronomante Estelar",  "Class_10_CronomanteEstelar"),
    ("samurai warrior 3d model","Class_11_RoninCristal"),
    ("12. SAQUEADOR",           "Class_12_Saqueador"),
    ("void KINGH",              "Class_13_CavaleiroVazio"),
    ("13. Oráculo Quântico2",   "Class_14_OraculoQuantico"),
    ("14. Arcanista de Plasma", "Class_15_ArcanistaPlasma"),
    ("16. Tecelã de Néon",      "Class_17_TecelaNeon"),
    ("17. Espectro de Fase",    "Class_18_EspectroFase"),
    ("18. Invocador Cósmico",   "Class_19_InvocadorCosmico"),
    ("19. Holográfico",         "Class_20_Holografico"),
]


def resolve_input_files():
    files = sorted(os.listdir(SRC_DIR))
    resolved = []
    for prefix, out_id in CLASS_MAP:
        match = None
        for f in files:
            p = os.path.join(SRC_DIR, f)
            if not os.path.isfile(p):
                continue
            if not (f.lower().endswith(".glb") or f.lower().endswith(".zip")):
                continue
            if f.startswith(prefix):
                match = p
                break
        if match:
            resolved.append((match, out_id))
        else:
            print(f"[WARN] Arquivo nao encontrado para {prefix} -> {out_id}")
    return resolved


def import_source_glb(src_path, tmp_dir):
    emissive_path = None
    if src_path.lower().endswith(".zip") or zipfile.is_zipfile(src_path):
        with zipfile.ZipFile(src_path, 'r') as z:
            names = z.namelist()
            glb_name = next((n for n in names if "pbr" in n.lower() and n.lower().endswith(".glb")), None)
            if not glb_name:
                glb_name = next((n for n in names if n.lower().endswith(".glb")), None)
            if not glb_name:
                raise RuntimeError(f"Nenhum .glb dentro de {src_path}")
            glb_out = z.extract(glb_name, tmp_dir)
            em_name = next((n for n in names if "emissive" in n.lower() and n.lower().endswith(".png")), None)
            if em_name:
                emissive_path = z.extract(em_name, tmp_dir)
            bpy.ops.import_scene.gltf(filepath=glb_out)
    else:
        bpy.ops.import_scene.gltf(filepath=src_path)
    return emissive_path


def get_world_coords_np(obj):
    me = obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    mw = np.array(obj.matrix_world, dtype=np.float32)
    return co @ mw[:3, :3].T + mw[:3, 3]


def join_and_clean_hero_mesh(out_id):
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        raise RuntimeError("Nenhuma malha importada!")

    bpy.ops.object.select_all(action='DESELECT')
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = f"{out_id}_Mesh"

    # Aplica transformações pendentes (rotação/escala do glTF)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Verifica se é prancha com 3 estátuas lado a lado (W > H * 1.15)
    co = get_world_coords_np(obj)
    xmin, xmax = float(co[:, 0].min()), float(co[:, 0].max())
    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    width = xmax - xmin
    height = zmax - zmin

    if width > height * 1.15:
        print(f"  [SPLIT 3-STATUES] W={width:.3f} H={height:.3f} -> isolando estatua FRONTAL (esquerda)...")
        # Encontra o vale de densidade X entre a estátua esquerda e a central
        hist, edges = np.histogram(co[:, 0], bins=120)
        # Procura o mínimo entre 22% e 42% da largura
        i_start = int(120 * 0.22)
        i_end = int(120 * 0.42)
        valley_idx = i_start + int(np.argmin(hist[i_start:i_end]))
        split_x = float(edges[valley_idx])
        print(f"  [SPLIT X] corte automatico em X = {split_x:.4f} (min hist={hist[valley_idx]})")

        bm = bmesh.new()
        bm.from_mesh(obj.data)
        del_verts = [v for v in bm.verts if v.co.x > split_x]
        bmesh.ops.delete(bm, geom=del_verts, context='VERTS')
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()

    # Centraliza X/Y no centro de massa do tronco e ancora os pés em Z = 0.0
    co = get_world_coords_np(obj)
    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    raw_h = max(1e-4, zmax - zmin)

    # Estima altura real do corpo (99.2 percentil ignora pontas finas de asas/chifres enormes, mas mantém proporção fiel)
    z_p99 = float(np.percentile(co[:, 2], 99.2))
    eff_h = max(0.2, z_p99 - zmin)
    # Se tiver asas/chifres muito altos acima da cabeça, usa 1.82m na altura efetiva (limitando topo total a 2.18m)
    scale = TARGET_HEIGHT / eff_h
    if raw_h * scale > 2.22:
        scale = 2.22 / raw_h

    # Centro X/Y medido na faixa do tronco (35%..75% da altura) para não ser puxado por asa assimétrica!
    torso_mask = (co[:, 2] >= zmin + eff_h * 0.35) & (co[:, 2] <= zmin + eff_h * 0.72)
    if np.sum(torso_mask) > 50:
        cx = float(np.median(co[torso_mask, 0]))
        cy = float(np.median(co[torso_mask, 1]))
    else:
        cx = float((co[:, 0].min() + co[:, 0].max()) * 0.5)
        cy = float((co[:, 1].min() + co[:, 1].max()) * 0.5)

    # Translada e escala direto nos vértices
    co_new = np.empty_like(co)
    co_new[:, 0] = (co[:, 0] - cx) * scale
    co_new[:, 1] = (co[:, 1] - cy) * scale
    co_new[:, 2] = (co[:, 2] - zmin) * scale
    obj.data.vertices.foreach_set("co", co_new.ravel())
    obj.data.update()

    # 1. SOLDA VÉRTICES ANTES DO DECIMATE! (Impede que o Decimate rasgue a malha nas costuras UV!)
    bm_pre = bmesh.new()
    bm_pre.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm_pre, verts=bm_pre.verts, dist=0.0018)
    loose_v = [v for v in bm_pre.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm_pre, geom=loose_v, context='VERTS')
    bm_pre.to_mesh(obj.data)
    bm_pre.free()
    obj.data.update()
    print(f"  [PRE-WELD OK] {len(obj.data.polygons)} polys, {len(obj.data.vertices)} verts soldados")

    # 2. Decimate limpo na malha JÁ SOLDADA preservando UVs e texturas PBR (1.9M -> ~22k tris!)
    poly_count = len(obj.data.polygons)
    if poly_count > TARGET_TRIS:
        ratio = max(0.008, min(1.0, TARGET_TRIS / float(poly_count)))
        print(f"  [DECIMATE] {poly_count} polys -> ratio={ratio:.4f} (meta ~{TARGET_TRIS})")
        mod = obj.modifiers.new(name="DecimateAAA", type='DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        print(f"  [DECIMATE OK] agora {len(obj.data.polygons)} polys, {len(obj.data.vertices)} verts")

    # Suaviza normais
    for p in obj.data.polygons:
        p.use_smooth = True
    obj.data.use_auto_smooth = True
    obj.data.auto_smooth_angle = math.radians(55.0)
    return obj


def export_clean_pbr_textures(obj, out_id, extra_emissive_path=None):
    os.makedirs(OUT_TEX_DIR, exist_ok=True)
    if not obj.data.materials:
        return

    mat = obj.data.materials[0]
    mat.name = f"Mat_{out_id}"
    if not mat.use_nodes:
        return

    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = next((n for n in nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if not bsdf:
        return

    # Identifica imagens conectadas a Base Color, Normal, Roughness/Metallic
    albedo_img = None
    normal_img = None
    rm_img = None

    for n in nodes:
        if n.type != 'TEX_IMAGE' or not n.image:
            continue
        nm = n.image.name.lower()
        if "normal" in nm or "norm" in nm:
            normal_img = n.image
        elif "basecolor" in nm or "albedo" in nm or "diffuse" in nm or "color" in nm:
            albedo_img = n.image
        elif "rm" in nm or "rough" in nm or "metal" in nm or "orm" in nm:
            rm_img = n.image

    # Fallback via links se os nomes forem genéricos (ex.: Image_0, Image_1)
    if not albedo_img and bsdf.inputs["Base Color"].is_linked:
        src_n = bsdf.inputs["Base Color"].links[0].from_node
        if src_n.type == 'TEX_IMAGE' and src_n.image:
            albedo_img = src_n.image
    if not normal_img and bsdf.inputs["Normal"].is_linked:
        nm_n = bsdf.inputs["Normal"].links[0].from_node
        if nm_n.type == 'NORMAL_MAP' and nm_n.inputs["Color"].is_linked:
            src_n = nm_n.inputs["Color"].links[0].from_node
            if src_n.type == 'TEX_IMAGE' and src_n.image:
                normal_img = src_n.image

    saved_albedo = None
    saved_normal = None

    if albedo_img:
        if albedo_img.size[0] > 1024 or albedo_img.size[1] > 1024:
            albedo_img.scale(1024, 1024)
        saved_albedo = os.path.join(OUT_TEX_DIR, f"{out_id}_albedo.png")
        albedo_img.filepath_raw = saved_albedo
        albedo_img.file_format = 'PNG'
        albedo_img.save()
        print(f"  [TEX] Albedo 1024 -> {os.path.basename(saved_albedo)}")

    if normal_img:
        if normal_img.size[0] > 512 or normal_img.size[1] > 512:
            normal_img.scale(512, 512)
        saved_normal = os.path.join(OUT_TEX_DIR, f"{out_id}_normal.png")
        normal_img.filepath_raw = saved_normal
        normal_img.file_format = 'PNG'
        normal_img.save()
        print(f"  [TEX] Normal 512  -> {os.path.basename(saved_normal)}")

    saved_em = None
    if extra_emissive_path and os.path.exists(extra_emissive_path):
        em_img = bpy.data.images.load(extra_emissive_path, check_existing=True)
        if em_img.size[0] > 512 or em_img.size[1] > 512:
            em_img.scale(512, 512)
        saved_em = os.path.join(OUT_TEX_DIR, f"{out_id}_emissive.png")
        em_img.filepath_raw = saved_em
        em_img.file_format = 'PNG'
        em_img.save()
        print(f"  [TEX] Emissive 512 -> {os.path.basename(saved_em)}")

    # Reconstrói material limpo no Principled BSDF (sem nós extras que confundem o FBX exporter!)
    nodes.clear()
    out_n = nodes.new("ShaderNodeOutputMaterial"); out_n.location = (500, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (200, 0)
    bsdf.inputs["Metallic"].default_value = 0.35
    bsdf.inputs["Roughness"].default_value = 0.42
    links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

    if saved_albedo:
        ta = nodes.new("ShaderNodeTexImage"); ta.location = (-200, 160)
        ta.image = bpy.data.images.load(saved_albedo, check_existing=True)
        links.new(ta.outputs["Color"], bsdf.inputs["Base Color"])
    if saved_normal:
        tn = nodes.new("ShaderNodeTexImage"); tn.location = (-250, -140)
        img_n = bpy.data.images.load(saved_normal, check_existing=True)
        img_n.colorspace_settings.name = 'Non-Color'
        tn.image = img_n
        nm_node = nodes.new("ShaderNodeNormalMap"); nm_node.location = (-10, -140)
        nm_node.inputs["Strength"].default_value = 0.85
        links.new(tn.outputs["Color"], nm_node.inputs["Color"])
        links.new(nm_node.outputs["Normal"], bsdf.inputs["Normal"])
    if saved_em:
        te = nodes.new("ShaderNodeTexImage"); te.location = (-200, -340)
        te.image = bpy.data.images.load(saved_em, check_existing=True)
        links.new(te.outputs["Color"], bsdf.inputs["Emission"])
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = 1.4


def detect_arm_angle_deg(mesh_obj):
    """Mede o ângulo real de inclinação dos braços (A-Pose ~38-45° vs T-Pose ~0°) via regressão linear."""
    co = get_world_coords_np(mesh_obj)
    # Pega vértices dos braços (|X| entre 0.24 e 0.62, Z entre 0.85 e 1.55)
    mask = (np.abs(co[:, 0]) > 0.24) & (np.abs(co[:, 0]) < 0.65) & (co[:, 2] > 0.82) & (co[:, 2] < 1.56)
    pts = co[mask]
    if len(pts) < 40:
        return 38.0
    ax = np.abs(pts[:, 0])
    az = pts[:, 2]
    # Remove possíveis asas muito altas acima do ombro (pega a faixa inferior mediana por fatia de X)
    xs_fit, zs_fit = [], []
    for x0 in np.linspace(0.25, float(np.percentile(ax, 92)), 10):
        sl = az[(ax >= x0 - 0.03) & (ax <= x0 + 0.03)]
        if len(sl) >= 8:
            # Usa percentil 35 para pegar o eixo do braço e ignorar asas acima dele!
            xs_fit.append(x0)
            zs_fit.append(float(np.percentile(sl, 38)))
    if len(xs_fit) < 3:
        return 38.0
    slope, _ = np.polyfit(xs_fit, zs_fit, 1)
    # slope negativo = braço inclinado para baixo
    ang = -math.degrees(math.atan(slope))
    ang = max(0.0, min(52.0, ang))
    print(f"  [ARM ANGLE] detectado = {ang:.1f} deg (slope={slope:.3f})")
    return ang


def rotate_bone_subtree(edit_bones, root_name, pivot, rot_mat):
    root = edit_bones.get(root_name)
    if not root:
        return
    stack = [root]
    while stack:
        b = stack.pop()
        b.head = pivot + rot_mat @ (b.head - pivot)
        b.tail = pivot + rot_mat @ (b.tail - pivot)
        for ch in b.children:
            stack.append(ch)


def rig_to_mixamo_78(mesh_obj, out_id):
    # Importa a Armature pura Mixamo 78 ossos (Hero_TPose_Avatar.fbx)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_TPOSE_FBX)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new_objs if o.type == 'ARMATURE'), None)
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    if not arm:
        raise RuntimeError("Armature Mixamo nao encontrada em Hero_TPose_Avatar.fbx!")

    arm.name = "Armature"
    bpy.context.view_layer.update()

    # Normaliza a altura da Armature para bater com o corpo do personagem (pescoço/cabeça/pés)
    # Hero_TPose_Avatar tem topo da cabeça em ~1.76m -> ajusta escala da Armature
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    arm_angle = detect_arm_angle_deg(mesh_obj)

    # Ajusta os braços da Armature em Edit Mode para casar 100% com a A-Pose real da malha!
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones
    if arm_angle > 5.0:
        # Em espaço local da Armature (Mixamo tem Y-up e Z-forward no espaço dos ossos)
        # Descobre o eixo local correspondente ao eixo Y mundial (profundidade frontal)
        mw_inv = arm.matrix_world.to_3x3().inverted()
        axis_fwd_local = (mw_inv @ mathutils.Vector((0.0, 1.0, 0.0))).normalized()

        l_arm = eb.get("mixamorig:LeftArm")
        r_arm = eb.get("mixamorig:RightArm")
        if l_arm:
            # LeftArm vai para +X no mundo; baixar o braço gira em torno de +Y mundial
            # Testa direção da rotação para garantir que tail.z mundial DIMINUI
            piv = l_arm.head.copy()
            r_pos = mathutils.Matrix.Rotation(math.radians(arm_angle), 3, axis_fwd_local)
            r_neg = mathutils.Matrix.Rotation(math.radians(-arm_angle), 3, axis_fwd_local)
            t_pos_w = arm.matrix_world @ (piv + r_pos @ (l_arm.tail - piv))
            t_neg_w = arm.matrix_world @ (piv + r_neg @ (l_arm.tail - piv))
            chosen = r_pos if t_pos_w.z < t_neg_w.z else r_neg
            rotate_bone_subtree(eb, "mixamorig:LeftArm", piv, chosen)
        if r_arm:
            piv = r_arm.head.copy()
            r_pos = mathutils.Matrix.Rotation(math.radians(arm_angle), 3, axis_fwd_local)
            r_neg = mathutils.Matrix.Rotation(math.radians(-arm_angle), 3, axis_fwd_local)
            t_pos_w = arm.matrix_world @ (piv + r_pos @ (r_arm.tail - piv))
            t_neg_w = arm.matrix_world @ (piv + r_neg @ (r_arm.tail - piv))
            chosen = r_pos if t_pos_w.z < t_neg_w.z else r_neg
            rotate_bone_subtree(eb, "mixamorig:RightArm", piv, chosen)
    bpy.ops.object.mode_set(mode='OBJECT')

    # Parenteia sem pesos quebrados e aplica Skinning Anatômico Contínuo por Distância de Segmento (ZERO rachaduras!)
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_NAME')

    # Lista limpa de ossos principais de deformação Mixamo (22 ossos estruturais -> deformação suave sem rasgar!)
    DEFORM_BONES = [
        "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2",
        "mixamorig:Neck", "mixamorig:Head",
        "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
        "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
        "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
        "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
    ]
    bone_segs = []
    for bname in DEFORM_BONES:
        b = arm.data.bones.get(bname)
        if not b:
            continue
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float32)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float32)
        # Classificação anatômica para evitar que perna esquerda puxe direita ou tronco puxe braço
        side = 0
        if "Left" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        elif "Right" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
        is_arm = any(k in bname for k in ("Arm", "Hand"))
        is_head = (bname == "mixamorig:Head")
        # Sigma (raio de suavidade) calibrado por osso
        sigma = 0.075 if (is_arm or is_leg) else (0.11 if is_head else 0.095)
        vg = mesh_obj.vertex_groups.get(bname) or mesh_obj.vertex_groups.new(name=bname)
        bone_segs.append((bname, h, t, side, is_leg, is_arm, is_head, sigma, vg))

    # Calcula distância ponto-segmento vetorizada em NumPy (instantâneo para 22k vértices!)
    vcos = get_world_coords_np(mesh_obj)  # (N, 3)
    N = vcos.shape[0]
    B = len(bone_segs)
    weights = np.zeros((N, B), dtype=np.float32)

    # Encontra alturas de referência (virilha e pescoço) diretamente da Armature
    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)

    for bi, (bname, h, t, side, is_leg, is_arm, is_head, sigma, vg) in enumerate(bone_segs):
        ab = t - h
        ab_len2 = float(np.dot(ab, ab)) + 1e-8
        ap = vcos - h
        u = np.clip(np.sum(ap * ab, axis=1) / ab_len2, 0.0, 1.0)
        closest = h + u[:, None] * ab[None, :]
        d2 = np.sum((vcos - closest) ** 2, axis=1)
        d = np.sqrt(d2)

        # Penalidades suaves anatômicas (mantém continuidade 100%, mas impede pernas de colarem!)
        if is_leg and side != 0:
            # Penaliza vértices do lado oposto de X
            wrong_side = np.maximum(0.0, -side * vcos[:, 0])
            d = d + wrong_side * 4.5
            # Pernas não devem puxar nada acima da cintura
            above_hips = np.maximum(0.0, vcos[:, 2] - (hips_z + 0.05))
            d = d + above_hips * 3.0
        elif is_arm and side != 0:
            wrong_side = np.maximum(0.0, -side * vcos[:, 0])
            d = d + wrong_side * 4.0
        elif is_head:
            # Cabeça/elmo/chifres acima do pescoço têm prioridade suave
            above_neck = vcos[:, 2] > (neck_z + 0.04)
            d = np.where(above_neck & (np.abs(vcos[:, 0]) < 0.28), d * 0.55, d)

        weights[:, bi] = np.exp(-((d / sigma) ** 2))

    # Mantém apenas os 4 ossos mais influentes por vértice e normaliza para soma = 1.0
    top_idx = np.argpartition(-weights, 4, axis=1)[:, :4]
    row_idx = np.arange(N)[:, None]
    top_w = weights[row_idx, top_idx]
    w_sum = np.sum(top_w, axis=1, keepdims=True)
    # Fallback de segurança caso algum vértice extremo (ponta de asa/chifre) tenha exp underflow
    zero_mask = (w_sum[:, 0] < 1e-8)
    if np.any(zero_mask):
        for vi in np.where(zero_mask)[0]:
            v = vcos[vi]
            best_bi = min(range(B), key=lambda k: float(np.sum((v - 0.5 * (bone_segs[k][1] + bone_segs[k][2])) ** 2)))
            top_idx[vi] = [best_bi, best_bi, best_bi, best_bi]
            top_w[vi] = [1.0, 0.0, 0.0, 0.0]
        w_sum = np.sum(top_w, axis=1, keepdims=True)
    top_w = top_w / np.maximum(w_sum, 1e-8)

    # Aplica pesos limpos nos vertex groups
    for vi in range(N):
        seen = {}
        for slot in range(4):
            bi = int(top_idx[vi, slot])
            wval = float(top_w[vi, slot])
            if wval > 0.002:
                seen[bi] = seen.get(bi, 0.0) + wval
        for bi, wval in seen.items():
            bone_segs[bi][8].add([vi], wval, 'REPLACE')

    # Suavização topológica leve nas juntas (mantém malha 100% íntegra e macia!)
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    try:
        bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.45, repeat=3)
        bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    except Exception as e:
        print(f"  [WARN smooth] {e}")
    bpy.ops.object.mode_set(mode='OBJECT')

    return arm


def render_verification_preview(arm, mesh_obj, out_id):
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.taa_render_samples = 12
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("RigPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.06, 0.09, 1.0)
        bg.inputs["Strength"].default_value = 1.1

    bpy.ops.object.light_add(type='SUN', location=(2.2, -3.0, 3.6), rotation=(math.radians(52), math.radians(14), math.radians(24)))
    bpy.context.active_object.data.energy = 3.5
    bpy.ops.object.light_add(type='SUN', location=(-2.4, -2.0, 2.4), rotation=(math.radians(46), math.radians(-18), math.radians(-38)))
    bpy.context.active_object.data.energy = 2.0

    bpy.ops.object.empty_add(type='PLAIN_AXES', location=(0.0, 0.0, 0.96))
    target = bpy.context.active_object
    bpy.ops.object.camera_add(location=(0.20, -2.70, 1.10))
    cam = bpy.context.active_object
    cam.data.lens = 50
    scene.camera = cam
    tr = cam.constraints.new(type='TRACK_TO')
    tr.target = target
    tr.track_axis = 'TRACK_NEGATIVE_Z'
    tr.up_axis = 'UP_Y'

    scene.render.resolution_x = 512
    scene.render.resolution_y = 640
    out_img = os.path.join(PREVIEW_DIR, f"{out_id}_rigged_front.png")
    scene.render.filepath = out_img
    bpy.ops.render.render(write_still=True)

    # Limpa câmeras/luzes antes de exportar FBX
    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY'):
            bpy.data.objects.remove(o, do_unlink=True)
    return out_img


def process_one(src_path, out_id):
    print(f"\n========== RIGGING {out_id} ({os.path.basename(src_path)}) ==========")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with tempfile.TemporaryDirectory() as tmp_dir:
        em_path = import_source_glb(src_path, tmp_dir)
        mesh_obj = join_and_clean_hero_mesh(out_id)
        export_clean_pbr_textures(mesh_obj, out_id, extra_emissive_path=em_path)
        arm = rig_to_mixamo_78(mesh_obj, out_id)

        preview_png = render_verification_preview(arm, mesh_obj, out_id)

        os.makedirs(OUT_FBX_DIR, exist_ok=True)
        os.makedirs(OUT_BLEND_DIR, exist_ok=True)

        blend_path = os.path.join(OUT_BLEND_DIR, f"{out_id}_Rigged.blend")
        bpy.ops.wm.save_as_mainfile(filepath=blend_path)

        fbx_path = os.path.join(OUT_FBX_DIR, f"{out_id}.fbx")
        bpy.ops.export_scene.fbx(
            filepath=fbx_path,
            use_selection=False,
            apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_UNITS',
            bake_space_transform=False,
            object_types={'ARMATURE', 'MESH'},
            use_mesh_modifiers=True,
            mesh_smooth_type='FACE',
            add_leaf_bones=False,
            bake_anim=False,
            path_mode='AUTO',
            embed_textures=False,
            axis_forward='-Z',
            axis_up='Y',
        )
        print(f"[OK] {out_id} -> {fbx_path} ({os.path.getsize(fbx_path)/1024/1024:.2f} MB) | preview: {preview_png}")


if __name__ == "__main__":
    argv = sys.argv
    only_filter = []
    if "--" in argv:
        only_filter = argv[argv.index("--") + 1:]

    items = resolve_input_files()
    if only_filter:
        items = [it for it in items if any(flt.lower() in it[1].lower() for flt in only_filter)]

    print(f"[BATCH RIG] Total a processar: {len(items)}")
    ok, fail = 0, []
    for src_path, out_id in items:
        try:
            process_one(src_path, out_id)
            ok += 1
        except Exception as exc:
            print(f"[FAIL] {out_id}: {exc}")
            fail.append((out_id, str(exc)))
    print(f"\n[BATCH RIG FINAL] Sucesso: {ok}/{len(items)} | Falhas: {len(fail)}")
    for fid, err in fail:
        print(f"  FAIL: {fid} -> {err}")
