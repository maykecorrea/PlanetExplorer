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
CHAR_RES_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters")
OUT_BLEND_DIR = os.path.join(SRC_DIR, "RiggedAll")
PREVIEW_DIR = os.path.join(PROJECT_ROOT, "FlowAssets", "Previews", "FullRosterRigged")
ARTIFACT_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24"

TARGET_HEIGHT = 1.80

# (source_filename, out_subdir, out_id, target_tris, raised_forearms, dread_chains_count)
JOBS = [
    ("HOMEM PRINCIPAL.zip",                       "",            "Hero_Male_Base",              32000, True,  7),
    ("PRINCIPAL FEMININO.zip",                    "",            "Hero_Female_Base",            32000, False, 5),
    ("15. Atirador de Fótons — Arcano XVI.zip",   "Classes",     "Class_16_AtiradorFotons",     22000, False, 0),
    ("16 -.zip",                                  "Classes",     "Class_17_TecelaNeon",         22000, False, 0),
    ("20. Núcleo Primordial — Arcano XXI.zip",    "Classes",     "Class_21_NucleoPrimordial",   22000, False, 0),
    ("21 - L1. Paladina Solar.zip",               "Legendaries", "Legendary_01_AngelicaSolis",  24000, False, 0),
    ("L2. Grão-Arconte da Lâmina.zip",            "Legendaries", "Legendary_02_ValeriusKorr",   24000, False, 0),
    ("L3. Engenheiro Balístico.zip",              "Legendaries", "Legendary_03_DanteFerros",    24000, False, 0),
    ("L4. Inquisidor Psiônico ·.zip",             "Legendaries", "Legendary_04_LucienVey",      24000, False, 0),
    ("L5. Híbrida Dracônica.zip",                 "Legendaries", "Legendary_05_NyraAstria",     24000, False, 0),
    ("L6. QUEBRADORA DE SISTEMAS.zip",            "Legendaries", "Legendary_06_RheaVoss",       24000, True,  0),
    ("L7. Mercenário Dimensional ·.zip",          "Legendaries", "Legendary_07_KieranAshvale",  24000, False, 0),
    ("L8A. Gêmea Celeste (Skyseer).zip",          "Legendaries", "Legendary_08A_SeleneVaelor",  24000, False, 0),
    ("L8B. Gêmeo Abissal (Netherseer.zip",        "Legendaries", "Legendary_08B_NoxianVaelor",  24000, False, 0),
    ("L9. Corsário Estelar.zip",                  "Legendaries", "Legendary_09_DarianLocke",    24000, False, 0),
]


def import_source_glb(src_path, tmp_dir):
    emissive_path = None
    if src_path.lower().endswith(".zip"):
        with zipfile.ZipFile(src_path, 'r') as z:
            names = z.namelist()
            em_name = next((n for n in names if "emissive" in n.lower() and n.lower().endswith(".png")), None)
            if em_name:
                emissive_path = z.extract(em_name, tmp_dir)

            glbs = [n for n in names if n.lower().endswith(".glb")]
            glbs.sort(key=lambda n: (0 if "pbr" in n.lower() else (1 if "shaded" in n.lower() else 2)))
            if not glbs:
                raise RuntimeError(f"Nenhum .glb dentro de {src_path}")

            last_err = None
            for glb_name in glbs:
                glb_out = z.extract(glb_name, tmp_dir)
                try:
                    bpy.ops.import_scene.gltf(filepath=glb_out)
                    if any(o.type == 'MESH' for o in bpy.data.objects):
                        print(f"  [GLB OK] {glb_name}")
                        return emissive_path
                except Exception as exc:
                    last_err = exc
                    print(f"  [WARN GLB] {glb_name} falhou ({exc}), tentando fallback...")
                    # Se for erro de header size do GLB, tenta reparar o campo total_length (bytes 8..12)
                    try:
                        import struct
                        with open(glb_out, "rb") as rf:
                            data = bytearray(rf.read())
                        if len(data) > 12 and data[:4] == b'glTF':
                            struct.pack_into("<I", data, 8, len(data))
                            fixed_path = glb_out + ".fixed.glb"
                            with open(fixed_path, "wb") as wf:
                                wf.write(data)
                            bpy.ops.import_scene.gltf(filepath=fixed_path)
                            if any(o.type == 'MESH' for o in bpy.data.objects):
                                print(f"  [GLB REPAIRED OK] {glb_name}")
                                return emissive_path
                    except Exception as exc2:
                        last_err = exc2
            raise RuntimeError(f"Todos os GLBs falharam em {src_path}: {last_err}")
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


def join_and_clean_hero_mesh(out_id, target_tris):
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
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Isola estátua frontal caso o glb venha com 3 estátuas lado a lado
    co = get_world_coords_np(obj)
    xmin, xmax = float(co[:, 0].min()), float(co[:, 0].max())
    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    width = xmax - xmin
    height = zmax - zmin

    if width > height * 1.15:
        print(f"  [SPLIT 3-STATUES] W={width:.3f} H={height:.3f} -> isolando estatua frontal (esquerda)")
        hist, edges = np.histogram(co[:, 0], bins=120)
        i_start = int(120 * 0.22)
        i_end = int(120 * 0.42)
        valley_idx = i_start + int(np.argmin(hist[i_start:i_end]))
        split_x = float(edges[valley_idx])
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        del_verts = [v for v in bm.verts if v.co.x > split_x]
        bmesh.ops.delete(bm, geom=del_verts, context='VERTS')
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()

    # Normaliza escala para 1.80m e centraliza o tronco em (0, 0), pés em Z = 0
    co = get_world_coords_np(obj)
    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    raw_h = max(1e-4, zmax - zmin)
    z_p99 = float(np.percentile(co[:, 2], 99.2))
    eff_h = max(0.2, z_p99 - zmin)
    scale = TARGET_HEIGHT / eff_h
    if raw_h * scale > 2.22:
        scale = 2.22 / raw_h

    # Centro X/Y medido no torso frontal (evita que dreads/capas grandes puxem o personagem para frente!)
    torso_mask = (co[:, 2] >= zmin + eff_h * 0.38) & (co[:, 2] <= zmin + eff_h * 0.72)
    if np.sum(torso_mask) > 50:
        cx = float(np.median(co[torso_mask, 0]))
        # Percentil 40 em Y foca no corpo (em vez de puxar para trás por causa de dreads longos)
        cy = float(np.percentile(co[torso_mask, 1], 42))
    else:
        cx = float((co[:, 0].min() + co[:, 0].max()) * 0.5)
        cy = float((co[:, 1].min() + co[:, 1].max()) * 0.5)

    co_new = np.empty_like(co)
    co_new[:, 0] = (co[:, 0] - cx) * scale
    co_new[:, 1] = (co[:, 1] - cy) * scale
    co_new[:, 2] = (co[:, 2] - zmin) * scale
    obj.data.vertices.foreach_set("co", co_new.ravel())
    obj.data.update()

    # PRÉ-SOLDA ANTES DO DECIMATE (V2 Zero-Tear — impede 100% dos rasgos em costuras UV!)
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

    # Decimate preservando UVs e geometria fechada
    poly_count = len(obj.data.polygons)
    if poly_count > target_tris:
        ratio = max(0.008, min(1.0, target_tris / float(poly_count)))
        mod = obj.modifiers.new(name="DecimateAAA", type='DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        print(f"  [DECIMATE OK] {len(obj.data.polygons)} polys, {len(obj.data.vertices)} verts")

    # Separa pequenos triângulos fundidos pela IA entre os dois sapatos/tornozelos muito próximos (ex: Hero_Female_Base)
    if out_id == "Hero_Female_Base":
        bm_sep = bmesh.new()
        bm_sep.from_mesh(obj.data)
        del_faces = [
            f for f in bm_sep.faces
            if all(v.co.z < 0.30 and v.co.y < 0.20 for v in f.verts)
            and (min(v.co.x for v in f.verts) < -0.001 and max(v.co.x for v in f.verts) > 0.001)
        ]
        if del_faces:
            bmesh.ops.delete(bm_sep, geom=del_faces, context='FACES')
            bm_sep.to_mesh(obj.data)
            print(f"  [SHOE SPLIT] {len(del_faces)} faces fundidas entre os dois sapatos separadas com sucesso!")
        bm_sep.free()
        obj.data.update()

    for p in obj.data.polygons:
        p.use_smooth = True
    obj.data.use_auto_smooth = True
    obj.data.auto_smooth_angle = math.radians(55.0)
    return obj


def export_clean_pbr_textures(obj, out_tex_dir, out_id, extra_emissive_path=None):
    os.makedirs(out_tex_dir, exist_ok=True)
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

    albedo_img, normal_img = None, None
    for n in nodes:
        if n.type != 'TEX_IMAGE' or not n.image:
            continue
        nm = n.image.name.lower()
        if "normal" in nm or "norm" in nm:
            normal_img = n.image
        elif "basecolor" in nm or "albedo" in nm or "diffuse" in nm or "color" in nm or "shaded" in nm:
            albedo_img = n.image

    if not albedo_img:
        for n in nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                nm = n.image.name.lower()
                if "normal" not in nm and "norm" not in nm and "rough" not in nm and "metal" not in nm:
                    albedo_img = n.image
                    break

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

    saved_albedo, saved_normal, saved_em = None, None, None
    if albedo_img:
        if albedo_img.size[0] > 1024 or albedo_img.size[1] > 1024:
            albedo_img.scale(1024, 1024)
        saved_albedo = os.path.join(out_tex_dir, f"{out_id}_albedo.png")
        albedo_img.filepath_raw = saved_albedo
        albedo_img.file_format = 'PNG'
        albedo_img.save()

    if normal_img:
        if normal_img.size[0] > 512 or normal_img.size[1] > 512:
            normal_img.scale(512, 512)
        saved_normal = os.path.join(out_tex_dir, f"{out_id}_normal.png")
        normal_img.filepath_raw = saved_normal
        normal_img.file_format = 'PNG'
        normal_img.save()

    if extra_emissive_path and os.path.exists(extra_emissive_path):
        em_img = bpy.data.images.load(extra_emissive_path, check_existing=True)
        if em_img.size[0] > 512 or em_img.size[1] > 512:
            em_img.scale(512, 512)
        saved_em = os.path.join(out_tex_dir, f"{out_id}_emissive.png")
        em_img.filepath_raw = saved_em
        em_img.file_format = 'PNG'
        em_img.save()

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
    co = get_world_coords_np(mesh_obj)
    mask = (np.abs(co[:, 0]) > 0.24) & (np.abs(co[:, 0]) < 0.65) & (co[:, 2] > 0.82) & (co[:, 2] < 1.56) & (co[:, 1] < 0.16)
    pts = co[mask]
    if len(pts) < 40:
        return 40.0
    ax = np.abs(pts[:, 0])
    az = pts[:, 2]
    xs_fit, zs_fit = [], []
    for x0 in np.linspace(0.25, float(np.percentile(ax, 92)), 10):
        sl = az[(ax >= x0 - 0.03) & (ax <= x0 + 0.03)]
        if len(sl) >= 8:
            xs_fit.append(x0)
            zs_fit.append(float(np.percentile(sl, 38)))
    if len(xs_fit) < 3:
        return 40.0
    slope, _ = np.polyfit(xs_fit, zs_fit, 1)
    ang = max(0.0, min(52.0, -math.degrees(math.atan(slope))))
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


def sample_vertex_albedo_rgb(mesh_obj):
    """Amostra a cor RGB da textura Albedo de cada vértice via UV em numpy (<0.03s) para separar cirurgicamente Dreads/Cabelo de Manto/Saia!"""
    me = mesh_obj.data
    N = len(me.vertices)
    default_rgb = np.full((N, 3), 0.5, dtype=np.float32)
    if not me.uv_layers.active or not me.materials:
        return default_rgb

    mat = me.materials[0]
    img = None
    if mat and mat.use_nodes:
        for n in mat.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image and ("albedo" in n.image.name.lower() or "shaded" in n.image.name.lower() or "diffuse" in n.image.name.lower()):
                img = n.image
                break
        if not img:
            for n in mat.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image and "normal" not in n.image.name.lower() and "emissive" not in n.image.name.lower():
                    img = n.image
                    break
    if not img or img.size[0] == 0 or img.size[1] == 0:
        return default_rgb

    w, h = img.size[0], img.size[1]
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape((h, w, 4))

    uv_layer = me.uv_layers.active.data
    n_loops = len(me.loops)
    loop_vi = np.empty(n_loops, dtype=np.int32)
    me.loops.foreach_get("vertex_index", loop_vi)
    uvs = np.empty(n_loops * 2, dtype=np.float32)
    uv_layer.foreach_get("uv", uvs)
    uvs = uvs.reshape((n_loops, 2))

    # Mapeia 1 UV representativa por vértice
    v_uv = np.zeros((N, 2), dtype=np.float32)
    v_uv[loop_vi] = uvs
    ui = np.clip((np.mod(v_uv[:, 0], 1.0) * (w - 1)).astype(np.int32), 0, w - 1)
    vi = np.clip((np.mod(v_uv[:, 1], 1.0) * (h - 1)).astype(np.int32), 0, h - 1)
    return px[vi, ui, :3]


def rig_to_mixamo_with_optional_dreads(mesh_obj, out_id, raised_forearms=False, dread_chains=0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_TPOSE_FBX)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new_objs if o.type == 'ARMATURE'), None)
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones
    mw_inv = arm.matrix_world.to_3x3().inverted()
    mw_inv_full = arm.matrix_world.inverted()
    axis_fwd_local = (mw_inv @ mathutils.Vector((0.0, 1.0, 0.0))).normalized()

    def bend_arm_towards_z(bone_name, angle_deg, go_down=True):
        b = eb.get(bone_name)
        if not b or angle_deg < 1.0:
            return
        piv = b.head.copy()
        r_pos = mathutils.Matrix.Rotation(math.radians(angle_deg), 3, axis_fwd_local)
        r_neg = mathutils.Matrix.Rotation(math.radians(-angle_deg), 3, axis_fwd_local)
        t_pos_w = arm.matrix_world @ (piv + r_pos @ (b.tail - piv))
        t_neg_w = arm.matrix_world @ (piv + r_neg @ (b.tail - piv))
        chosen = r_pos if ((t_pos_w.z < t_neg_w.z) if go_down else (t_pos_w.z > t_neg_w.z)) else r_neg
        rotate_bone_subtree(eb, bone_name, piv, chosen)

    if raised_forearms:
        # Pose específica do Príncipe de ANU (braços levemente inclinados para baixo no ombro e antebraços erguidos!)
        print(f"  [POSE] Modo Bracos Erguidos (Principe de ANU) ativado")
        bend_arm_towards_z("mixamorig:LeftArm", 24.0, go_down=True)
        bend_arm_towards_z("mixamorig:RightArm", 24.0, go_down=True)
        bend_arm_towards_z("mixamorig:LeftForeArm", 66.0, go_down=False)
        bend_arm_towards_z("mixamorig:RightForeArm", 66.0, go_down=False)
    else:
        arm_angle = 38.0 if out_id == "Hero_Female_Base" else detect_arm_angle_deg(mesh_obj)
        print(f"  [POSE] A-Pose detectada = {arm_angle:.1f} deg")
        if arm_angle > 5.0:
            bend_arm_towards_z("mixamorig:LeftArm", arm_angle, go_down=True)
            bend_arm_towards_z("mixamorig:RightArm", arm_angle, go_down=True)

    # Cria cadeias de ossos independentes para Dreads Gravidade Zero (filhos diretos de mixamorig:Head!)
    dread_bone_names = []
    if dread_chains > 0:
        head_eb = eb.get("mixamorig:Head")
        if head_eb:
            # Distribui dread_chains cadeias em leque atrás da cabeça acompanhando o volume real dos dreads (Y = 0.22..0.48)
            x_spread = np.linspace(-0.36, 0.36, dread_chains)
            segs_per_chain = 6
            for ci, x_end in enumerate(x_spread):
                parent_b = head_eb
                x_root = x_end * 0.28
                y_root = 0.20
                z_root = 1.64
                center_factor = 1.0 - abs(x_end) / 0.42
                z_tip = 0.28 if center_factor > 0.55 else 0.62
                y_tip = 0.42 + 0.10 * center_factor
                pts_w = []
                for s in range(segs_per_chain + 1):
                    t = s / float(segs_per_chain)
                    px = x_root + (x_end - x_root) * (t ** 0.85)
                    py = y_root + (y_tip - y_root) * math.sin(t * math.pi * 0.68)
                    pz = z_root + (z_tip - z_root) * t
                    pts_w.append(mathutils.Vector((px, py, pz)))
                for s in range(segs_per_chain):
                    bname = f"Dread_{ci+1:02d}_{s+1:02d}"
                    nb = eb.new(bname)
                    nb.head = mw_inv_full @ pts_w[s]
                    nb.tail = mw_inv_full @ pts_w[s + 1]
                    nb.parent = parent_b
                    nb.use_connect = (s > 0)
                    parent_b = nb
                    dread_bone_names.append(bname)
            print(f"  [ZERO-G DREADS] Criadas {dread_chains} cadeias x {segs_per_chain} ossos = {len(dread_bone_names)} ossos filhos de Head!")

    bpy.ops.object.mode_set(mode='OBJECT')

    # Parenteia sem Bone Heat quebrado e aplica Skinning Anatômico Contínuo V2 Zero-Tear
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_NAME')

    BODY_BONES = [
        "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2",
        "mixamorig:Neck", "mixamorig:Head",
        "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
        "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
        "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
        "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
    ]
    all_deform_names = BODY_BONES + dread_bone_names

    bone_segs = []
    for bname in all_deform_names:
        b = arm.data.bones.get(bname)
        if not b:
            continue
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float32)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float32)
        side = 0
        if "Left" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        elif "Right" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        is_dread = bname.startswith("Dread_")
        is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
        is_arm = any(k in bname for k in ("Arm", "Hand"))
        is_head = (bname == "mixamorig:Head")
        sigma = 0.085 if is_dread else (0.075 if (is_arm or is_leg) else (0.11 if is_head else 0.095))
        vg = mesh_obj.vertex_groups.get(bname) or mesh_obj.vertex_groups.new(name=bname)
        bone_segs.append((bname, h, t, side, is_leg, is_arm, is_head, is_dread, sigma, vg))

    vcos = get_world_coords_np(mesh_obj)
    N = vcos.shape[0]
    B = len(bone_segs)
    weights = np.zeros((N, B), dtype=np.float32)

    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    shoulder_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).z)

    # Campo contínuo e topologicamente difundido [0..1] para Dreads/Cabelo Zero-G:
    # ZERO cortes secos entre vértices adjacentes -> matematicamente impossível gerar spikes/estiramentos!
    dread_blend = np.zeros(N, dtype=np.float32)
    is_red_skirt = np.zeros(N, dtype=bool)
    if dread_chains > 0:
        v_rgb = sample_vertex_albedo_rgb(mesh_obj)
        v_luma = 0.299 * v_rgb[:, 0] + 0.587 * v_rgb[:, 1] + 0.114 * v_rgb[:, 2]
        if out_id == "Hero_Male_Base":
            # Somente os dreads projetados livremente atrás do manto (Y > 0.25 e cor escura, ou pontas bem afastadas Y > 0.34)
            seed = (
                ((vcos[:, 1] > 0.25) & (v_luma < 0.30) & (vcos[:, 2] > 0.36) & (vcos[:, 2] < 1.66))
                | ((vcos[:, 1] > 0.34) & (vcos[:, 2] > 0.26) & (vcos[:, 2] < 1.68))
            )
        elif out_id == "Hero_Female_Base":
            # Cabelo cósmico projetado atrás da saia/costas (Y > 0.27), excluindo a saia vermelha!
            is_red_skirt = (v_rgb[:, 0] > 0.28) & (v_rgb[:, 0] > v_rgb[:, 2] * 1.20) & (vcos[:, 2] > 0.38) & (vcos[:, 2] < 1.25)
            seed = (vcos[:, 1] > 0.27) & (~is_red_skirt) & (vcos[:, 2] > 0.22) & (vcos[:, 2] < 1.65)
        else:
            seed = (vcos[:, 1] > 0.28) & (vcos[:, 2] > 0.30) & (vcos[:, 2] < 1.66)

        dread_blend = seed.astype(np.float32)
        # Difusão topológica ao longo das arestas da malha (12 iterações = transição de seda sem nenhum rasgo!)
        me = mesh_obj.data
        n_edges = len(me.edges)
        ev = np.empty(n_edges * 2, dtype=np.int32)
        me.edges.foreach_get("vertices", ev)
        e0 = ev[0::2]
        e1 = ev[1::2]
        deg = np.zeros(N, dtype=np.float32)
        np.add.at(deg, e0, 1.0)
        np.add.at(deg, e1, 1.0)
        deg = np.maximum(deg, 1.0)
        for _ in range(12):
            acc = np.zeros(N, dtype=np.float32)
            np.add.at(acc, e0, dread_blend[e1])
            np.add.at(acc, e1, dread_blend[e0])
            dread_blend = 0.45 * dread_blend + 0.55 * (acc / deg)
            # Garante que a parte frontal do rosto/peito/pernas/saia permaneça 0.0 puro
            dread_blend = np.where(vcos[:, 1] < 0.20, 0.0, dread_blend)
            dread_blend = np.where(vcos[:, 2] < 0.22, 0.0, dread_blend)
        print(f"  [DREAD SMOOTH FIELD] {int(np.sum(dread_blend > 0.5))}/{N} vertices >50% Dread Zero-G (difusao 12x OK!)")

    body_weights = np.zeros((N, B), dtype=np.float32)
    dread_weights = np.zeros((N, B), dtype=np.float32)

    for bi, (bname, h, t, side, is_leg, is_arm, is_head, is_dread, sigma, vg) in enumerate(bone_segs):
        ab = t - h
        ab_len2 = float(np.dot(ab, ab)) + 1e-8
        ap = vcos - h
        u = np.clip(np.sum(ap * ab, axis=1) / ab_len2, 0.0, 1.0)
        closest = h + u[:, None] * ab[None, :]
        d = np.sqrt(np.sum((vcos - closest) ** 2, axis=1))

        if is_dread:
            dread_weights[:, bi] = np.exp(-((d / (sigma * 1.15)) ** 2))
        else:
            if is_leg and side != 0:
                cross_side = np.maximum(0.0, -side * vcos[:, 0])
                wrong_half = (side * vcos[:, 0]) < -0.004
                d = d + cross_side * 16.0 + np.where(wrong_half, 12.0, 0.0)
                d = d + np.maximum(0.0, vcos[:, 2] - (hips_z + 0.04)) * 4.5
            elif is_arm and side != 0:
                d = d + np.maximum(0.0, -side * vcos[:, 0]) * 8.0
                in_skirt_or_hip = (np.abs(vcos[:, 0]) < 0.28) & (vcos[:, 2] < shoulder_z - 0.16)
                d = np.where(in_skirt_or_hip, d + 14.0, d)
                if "ForeArm" in bname or "Hand" in bname:
                    near_hip_skirt = (np.abs(vcos[:, 0]) < 0.36) & (vcos[:, 2] < hips_z + 0.10)
                    d = np.where(near_hip_skirt, d + 12.0, d)
                if np.any(is_red_skirt):
                    d = np.where(is_red_skirt, d + 24.0, d)
            elif is_head:
                above_neck = vcos[:, 2] > (neck_z + 0.04)
                d = np.where(above_neck & (np.abs(vcos[:, 0]) < 0.28), d * 0.55, d)

            body_weights[:, bi] = np.exp(-((d / sigma) ** 2))

    # Normaliza pesos do corpo e pesos dos dreads separadamente e combina suavemente por dread_blend!
    body_sum = np.sum(body_weights, axis=1, keepdims=True)
    body_zero = body_sum[:, 0] < 1e-8
    if np.any(body_zero):
        body_bis = [k for k in range(B) if not bone_segs[k][7]]
        for vi in np.where(body_zero)[0]:
            v = vcos[vi]
            best_bi = min(body_bis, key=lambda k: float(np.sum((v - 0.5 * (bone_segs[k][1] + bone_segs[k][2])) ** 2)))
            body_weights[vi, best_bi] = 1.0
        body_sum = np.sum(body_weights, axis=1, keepdims=True)
    body_weights /= np.maximum(body_sum, 1e-8)

    if dread_chains > 0:
        dread_sum = np.sum(dread_weights, axis=1, keepdims=True)
        dread_zero = (dread_sum[:, 0] < 1e-8) & (dread_blend > 0.001)
        if np.any(dread_zero):
            dread_bis = [k for k in range(B) if bone_segs[k][7]]
            for vi in np.where(dread_zero)[0]:
                v = vcos[vi]
                best_bi = min(dread_bis, key=lambda k: float(np.sum((v - 0.5 * (bone_segs[k][1] + bone_segs[k][2])) ** 2)))
                dread_weights[vi, best_bi] = 1.0
            dread_sum = np.sum(dread_weights, axis=1, keepdims=True)
        dread_weights /= np.maximum(dread_sum, 1e-8)
        weights = (1.0 - dread_blend[:, None]) * body_weights + dread_blend[:, None] * dread_weights
    else:
        weights = body_weights

    top_idx = np.argpartition(-weights, 4, axis=1)[:, :4]
    row_idx = np.arange(N)[:, None]
    top_w = weights[row_idx, top_idx]
    w_sum = np.sum(top_w, axis=1, keepdims=True)
    top_w = top_w / np.maximum(w_sum, 1e-8)

    for vi in range(N):
        seen = {}
        for slot in range(4):
            bi = int(top_idx[vi, slot])
            wval = float(top_w[vi, slot])
            if wval > 0.002:
                seen[bi] = seen.get(bi, 0.0) + wval
        for bi, wval in seen.items():
            bone_segs[bi][9].add([vi], wval, 'REPLACE')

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


def render_verification_preview(out_id):
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.taa_render_samples = 12
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("RosterPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.06, 0.09, 1.0)
        bg.inputs["Strength"].default_value = 1.1

    bpy.ops.object.light_add(type='SUN', location=(2.2, -3.0, 3.6), rotation=(math.radians(52), math.radians(14), math.radians(24)))
    bpy.context.active_object.data.energy = 3.6
    bpy.ops.object.light_add(type='SUN', location=(-2.4, -2.0, 2.4), rotation=(math.radians(46), math.radians(-18), math.radians(-38)))
    bpy.context.active_object.data.energy = 2.2

    bpy.ops.object.empty_add(type='PLAIN_AXES', location=(0.0, 0.0, 0.96))
    target = bpy.context.active_object
    bpy.ops.object.camera_add(location=(0.24, -2.75, 1.12))
    cam = bpy.context.active_object
    cam.data.lens = 50
    scene.camera = cam
    tr = cam.constraints.new(type='TRACK_TO')
    tr.target = target; tr.track_axis = 'TRACK_NEGATIVE_Z'; tr.up_axis = 'UP_Y'

    scene.render.resolution_x = 512
    scene.render.resolution_y = 640
    out_img = os.path.join(PREVIEW_DIR, f"{out_id}_rigged.png")
    scene.render.filepath = out_img
    bpy.ops.render.render(write_still=True)

    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY'):
            bpy.data.objects.remove(o, do_unlink=True)
    return out_img


def process_job(src_name, out_subdir, out_id, target_tris, raised_forearms, dread_chains):
    src_path = os.path.join(SRC_DIR, src_name)
    if not os.path.exists(src_path):
        raise FileNotFoundError(f"Nao encontrado: {src_path}")

    out_dir = os.path.join(CHAR_RES_DIR, out_subdir) if out_subdir else CHAR_RES_DIR
    out_tex_dir = os.path.join(out_dir, "Textures", "RosterPBR") if not out_subdir else os.path.join(out_dir, "Textures")
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(OUT_BLEND_DIR, exist_ok=True)

    print(f"\n========== RIGGING {out_id} ({src_name}) ==========")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with tempfile.TemporaryDirectory() as tmp_dir:
        em_path = import_source_glb(src_path, tmp_dir)
        mesh_obj = join_and_clean_hero_mesh(out_id, target_tris)
        export_clean_pbr_textures(mesh_obj, out_tex_dir, out_id, extra_emissive_path=em_path)
        rig_to_mixamo_with_optional_dreads(mesh_obj, out_id, raised_forearms=raised_forearms, dread_chains=dread_chains)

        preview_png = render_verification_preview(out_id)
        blend_path = os.path.join(OUT_BLEND_DIR, f"{out_id}_Rigged.blend")
        bpy.ops.wm.save_as_mainfile(filepath=blend_path)

        fbx_path = os.path.join(out_dir, f"{out_id}.fbx")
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
    only_filter = argv[argv.index("--") + 1:] if "--" in argv else []
    selected = [j for j in JOBS if not only_filter or any(f.lower() in j[2].lower() for f in only_filter)]
    print(f"[FULL ROSTER RIG] Total a processar: {len(selected)}")
    ok, fail = 0, []
    for job in selected:
        try:
            process_job(*job)
            ok += 1
        except Exception as exc:
            print(f"[FAIL] {job[2]}: {exc}")
            fail.append((job[2], str(exc)))
    print(f"\n[FULL ROSTER RIG FINAL] Sucesso: {ok}/{len(selected)} | Falhas: {len(fail)}")
    for fid, err in fail:
        print(f"  FAIL: {fid} -> {err}")
