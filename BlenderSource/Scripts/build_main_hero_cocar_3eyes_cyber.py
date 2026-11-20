import bpy
import bmesh
import math
import mathutils
import os
import glob
import zipfile

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS:
# REFINAMENTO DEFINITIVO DO PERSONAGEM PRINCIPAL & EXTRAÇÃO DE TODOS OS MOVIMENTOS:
# 1) Cocar Cósmico perfeitamente ajustado à anatomia do crânio (escala X=0.71,
#    Y=0.78, Z=0.76, assentado em Z=1.782m, abraçando a cabeça sem folga!).
# 2) O 3º Olho na Testa (e os 2 laterais) construídos como OLHOS ANATÔMICOS REAIS:
#    - Globo Ocular Esférico (Eyeball Orb) com Esclera Branca realista
#    - Córnea/Íris concava Azul-Ciano Profundo e Pupila Preta
#    - Pálpebra Superior e Pálpebra Inferior carnudas do tom exato da pele (0.722, 0.514, 0.463)
#      com borda interna e cílios/friso dourado sutil, integradas na testa!
# 3) Pintura Facial Antiga (Branca/Preta) 100% REMOVIDA na textura do rosto:
#    - Substituída pelo tom de pele natural do personagem
#    - Contorno BRANCO luminoso sutil ao redor dos olhos naturais e do 3º olho
#    - Pinturas tribais cibernéticas finas em AZUL CÓSMICO nas maçãs do rosto e têmporas!
# 4) Armadura Indígena Cósmica Cyberpunk Elegante (Alta-Costura Futurista):
#    - Nada de preto chapado ou zebra neon!
#    - Placas de Titânio Pérola/Marfim Acetinado + Couro Azul-Cobalto Profundo +
#      Frisos de Ouro Cósmico nos alto-relevos tribais da armadura original +
#      Filamentos finos de energia Ciano nos sulcos!
# ==============================================================================

COCAR_BLEND = r"Z:\Planet Discover\BlenderSource\Assets\cosmic_cocar_headpiece.blend"
BASE_FBX = r"Z:\Planet Discover\BlenderSource\Characters\masculinocorreepara.fbx"
HERO_BLEND = r"Z:\Planet Discover\BlenderSource\Characters\Hero_Male_Base.blend"
UNITY_HERO_FBX = r"Z:\Planet Discover\Game\Assets\Resources\Models\Characters\Hero_Male_Base.fbx"
CHAR_DIR = r"Z:\Planet Discover\BlenderSource\Characters"
UNITY_ANIM_DIR = r"Z:\Planet Discover\Game\Assets\Resources\Animations\Hero"
PREVIEW_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f"

os.makedirs(UNITY_ANIM_DIR, exist_ok=True)

def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)

def create_pbr_mat(name, base_rgb, roughness=0.28, metallic=0.0, emission_rgb=None, emission_strength=0.0, subsurface=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (400, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(base_rgb), 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if subsurface > 0.0 and "Subsurface" in bsdf.inputs:
        bsdf.inputs["Subsurface"].default_value = subsurface
        if "Subsurface Color" in bsdf.inputs:
            bsdf.inputs["Subsurface Color"].default_value = (*srgb_to_linear(base_rgb), 1.0)
    if emission_rgb and emission_strength > 0.0:
        bsdf.inputs["Emission"].default_value = (*srgb_to_linear(emission_rgb), 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat

def parent_world_object_to_bone(obj, arm_obj, bone_name):
    world_mat = obj.matrix_world.copy()
    obj.parent = arm_obj
    obj.parent_type = 'BONE'
    obj.parent_bone = bone_name
    pb = arm_obj.pose.bones[bone_name]
    bone_tail_mat = arm_obj.matrix_world @ pb.matrix @ mathutils.Matrix.Translation((0, (pb.tail - pb.head).length, 0))
    obj.matrix_parent_inverse = bone_tail_mat.inverted()
    obj.matrix_world = world_mat

def downscale_textures_to_1024():
    for img in bpy.data.images:
        if img.size[0] > 1024 or img.size[1] > 1024:
            img.scale(1024, 1024)

def repaint_face_texture_remove_old_paint_add_blue_and_white_eyes(ch_obj):
    """
    Edita os pixels da textura do rosto/corpo (file10, ja em 1024x1024) mapeando cada
    poligono 3D do rosto e peito para sua coordenada UV:
    1) Remove a tinta branca da testa/queixo/peito e a tinta preta pesada dos olhos,
       restaurando o tom natural da pele (0.722, 0.514, 0.463) com as nuances de sombreamento!
    2) Pinta um contorno BRANCO luminoso elegante em torno dos olhos naturais e da area do 3º olho!
    3) Pinta grafismos indigenas futuristas em AZUL COSMICO nas macas do rosto, temporas e nariz!
    """
    img = bpy.data.images.get("file10")
    if not img:
        for m in ch_obj.data.materials:
            if m and m.use_nodes:
                for n in m.node_tree.nodes:
                    if n.type == 'TEX_IMAGE' and n.image:
                        img = n.image
                        break
            if img:
                break
    if not img:
        return

    w, h = img.size
    px = list(img.pixels)
    mesh = ch_obj.data
    uv_layer = mesh.uv_layers.active.data

    # Coleta as regioes UV do rosto e da faixa branca do peito a partir da geometria 3D real!
    # Em Rest Pose: ch_obj.matrix_world converte vertice para metros (Z=1.65..1.83 = cabeca)
    face_boxes = []
    eye_white_uvs = []
    blue_tattoo_uvs = []

    for poly in mesh.polygons:
        if poly.material_index != 0:
            continue
        for li in poly.loop_indices:
            vi = mesh.loops[li].vertex_index
            wco = ch_obj.matrix_world @ mesh.vertices[vi].co
            uv = uv_layer[li].uv

            if (wco.z > 1.22 and wco.y < -0.06 and abs(wco.x) < 0.085):
                # Ao redor dos 2 olhos naturais (X = +-0.028, Z = 1.724) -> Contorno BRANCO fora do globo ocular!
                # IMPORTANTE: se dist <= 0.82, estamos DENTRO do olho natural (pupila/iris), entao NAO pintamos de branco!
                dist_left_eye = math.sqrt(((wco.x + 0.028)/0.021)**2 + ((wco.z - 1.724)/0.013)**2)
                dist_right_eye = math.sqrt(((wco.x - 0.028)/0.021)**2 + ((wco.z - 1.724)/0.013)**2)
                is_inside_natural_eye = (dist_left_eye <= 0.82) or (dist_right_eye <= 0.82)
                if is_inside_natural_eye:
                    continue

                face_boxes.append((uv.x, uv.y, wco.x, wco.y, wco.z))

                if (0.86 < dist_left_eye < 1.34) or (0.86 < dist_right_eye < 1.34):
                    eye_white_uvs.append((uv.x, uv.y))

                # Grafismos Indigenas Finos e Elegantes em AZUL COSMICO:
                on_cheek_line1 = (abs(wco.z - 1.700) < 0.0040 and 0.022 < abs(wco.x) < 0.056)
                on_cheek_line2 = (abs(wco.z - 1.686) < 0.0035 and 0.026 < abs(wco.x) < 0.052)
                on_temple_line = (abs(wco.z - (1.744 + (abs(wco.x)-0.025)*0.45)) < 0.0045 and 0.024 < abs(wco.x) < 0.062)
                if on_cheek_line1 or on_cheek_line2 or on_temple_line:
                    blue_tattoo_uvs.append((uv.x, uv.y))

    # 1. Limpa a pintura branca e preta antiga nos pixels de UV correspondentes ao rosto/peito
    skin_r, skin_g, skin_b = 0.722, 0.514, 0.463
    radius_px = 7
    cleaned_mask = set()
    for ux, uy, wx, wy, wz in face_boxes:
        cx_i, cy_i = int(ux * w), int(uy * h)
        for dy in range(-radius_px, radius_px + 1):
            iy = cy_i + dy
            if iy < 0 or iy >= h:
                continue
            for dx in range(-radius_px, radius_px + 1):
                ix = cx_i + dx
                if ix < 0 or ix >= w:
                    continue
                key = iy * w + ix
                if key in cleaned_mask:
                    continue
                idx = key * 4
                r, g, b = px[idx], px[idx+1], px[idx+2]
                lum = 0.299 * r + 0.587 * g + 0.114 * b
                sat = max(r, g, b) - min(r, g, b)
                # Se for tinta branca (alta luminancia/baixa saturacao) ou tinta preta/cinza ao redor dos olhos/testa:
                if (lum > 0.54 and sat < 0.22) or (lum < 0.34 and wz > 1.66):
                    # Preserva micro-variacao de poros da textura original
                    detail = (lum - 0.5) * 0.18
                    px[idx]   = min(1.0, max(0.2, skin_r + detail))
                    px[idx+1] = min(1.0, max(0.15, skin_g + detail * 0.85))
                    px[idx+2] = min(1.0, max(0.12, skin_b + detail * 0.75))
                    cleaned_mask.add(key)

    # 2. Aplica pintura Indigena AZUL COSMICO nas macas do rosto, temporas e ponte do nariz
    blue_r, blue_g, blue_b = 0.10, 0.68, 0.98
    for ux, uy in blue_tattoo_uvs:
        cx_i, cy_i = int(ux * w), int(uy * h)
        for dy in range(-4, 5):
            iy = cy_i + dy
            if 0 <= iy < h:
                for dx in range(-4, 5):
                    ix = cx_i + dx
                    if 0 <= ix < w and (dx*dx + dy*dy) <= 16:
                        idx = (iy * w + ix) * 4
                        blend = 0.82 if (dx*dx + dy*dy) <= 6 else 0.45
                        px[idx]   = px[idx]   * (1.0 - blend) + blue_r * blend
                        px[idx+1] = px[idx+1] * (1.0 - blend) + blue_g * blend
                        px[idx+2] = px[idx+2] * (1.0 - blend) + blue_b * blend

    # 3. Aplica contorno BRANCO luminoso em torno dos olhos naturais e do 3º olho
    white_r, white_g, white_b = 0.94, 0.97, 1.00
    for ux, uy in eye_white_uvs:
        cx_i, cy_i = int(ux * w), int(uy * h)
        for dy in range(-4, 5):
            iy = cy_i + dy
            if 0 <= iy < h:
                for dx in range(-4, 5):
                    ix = cx_i + dx
                    if 0 <= ix < w and (dx*dx + dy*dy) <= 16:
                        idx = (iy * w + ix) * 4
                        blend = 0.85 if (dx*dx + dy*dy) <= 6 else 0.48
                        px[idx]   = px[idx]   * (1.0 - blend) + white_r * blend
                        px[idx+1] = px[idx+1] * (1.0 - blend) + white_g * blend
                        px[idx+2] = px[idx+2] * (1.0 - blend) + white_b * blend

    img.pixels[:] = px
    img.update()
    img.pack()
    print("[HERO FACE REPAINT] Pintura antiga removida; contorno Branco nos olhos e pintura Azul Cosmica aplicados!")

def build_anatomical_forehead_eye_orb_and_eyelids(arm_obj):
    """
    Constroi o 3º Olho na Testa como um OLHO ANATOMICO REAL (Orb Esferico + Palpebras Carnudas):
    - Posicionado no centro da testa (X = 0.0, Y = -0.1585, Z = 1.756m), entre as sobrancelhas
      e a tiara do cocar!
    - 1) Globo Ocular Esferico (Orb 3D de 24x16 segmentos) com Esclera Branca Perolada
    - 2) Iris Circular Concava Azul-Safira / Ciano Bioluminescente voltada para frente (-Y)
    - 3) Pupila Circular Preta Profunda no centro da Iris + Ponto de Reflexo Corneano
    - 4) Palpebra Superior e Palpebra Inferior anatomicas esculpidas no tom exato da pele da testa,
         com contorno branco/azul sutil nas pestanas, abracando a esfera do olho!
    """
    mat_skin_lid = create_pbr_mat("Mat_Hero_ForeheadEyelidSkin", (0.722, 0.514, 0.463), roughness=0.42, metallic=0.0, subsurface=0.15)
    mat_white_rim = create_pbr_mat("Mat_Hero_EyeWhiteLiner", (0.95, 0.98, 1.0), roughness=0.25, metallic=0.1, emission_rgb=(0.85, 0.95, 1.0), emission_strength=0.6)
    mat_sclera = create_pbr_mat("Mat_Hero_EyeballScleraWhite", (0.94, 0.95, 0.97), roughness=0.12, metallic=0.0)
    mat_iris = create_pbr_mat("Mat_Hero_EyeballBlueIris", (0.06, 0.65, 1.0), roughness=0.08, metallic=0.15, emission_rgb=(0.05, 0.72, 1.0), emission_strength=2.4)
    mat_pupil = create_pbr_mat("Mat_Hero_EyeballBlackPupil", (0.01, 0.01, 0.02), roughness=0.05, metallic=0.0)

    bm_lids = bmesh.new()
    bm_white_liner = bmesh.new()
    bm_sclera = bmesh.new()
    bm_iris = bmesh.new()
    bm_pupil = bmesh.new()

    # Centro do Globo Ocular (Orb) levemente embutido na testa para que a frente da esfera
    # e as palpebras saiam organicamente da pele da testa!
    # Superficie da testa em Z=1.756m fica em Y = -0.155m.
    cx, cy, cz = 0.0, -0.1525, 1.756
    orb_r = 0.0135

    # Rotaciona o eixo polar da esfera para apontar diretamente para frente (-Y, levemente inclinado -6 graus)
    rot_eye = mathutils.Euler((math.radians(-6.0), 0.0, 0.0), 'XYZ').to_matrix()

    def pt_orb(lx, ly, lz):
        v = rot_eye @ mathutils.Vector((lx, ly, lz))
        return (cx + v.x, cy + v.y, cz + v.z)

    # 1. Constroi o Globo Ocular Esferico (Orb) dividido em aneis ao longo do eixo -Y (frente do olho):
    #    - De theta = 0 (polo frontal = pupila) ate theta = 110 graus (fundo do globo dentro da testa)
    n_seg = 28
    theta_rings = [
        (0.00, "pupil"),
        (0.16, "pupil_edge"),
        (0.42, "iris_edge"),
        (0.75, "sclera_mid"),
        (1.15, "sclera_back"),
        (1.55, "sclera_deep"),
    ]
    rings_verts = {}
    for th, r_name in theta_rings:
        # Na frente (-Y): ly = -cos(th)*orb_r, raio_xz = sin(th)*orb_r (achatado levemente na largura/altura se desejar ou 100% esferico!)
        ly = -math.cos(th) * orb_r
        rad_xz = math.sin(th) * orb_r
        rings_verts[r_name] = [
            (math.cos((i / float(n_seg)) * math.pi * 2.0) * rad_xz,
             ly,
             math.sin((i / float(n_seg)) * math.pi * 2.0) * rad_xz)
            for i in range(n_seg)
        ]

    def add_band_to_bm(bm, coords_A, coords_B):
        vA = [bm.verts.new(pt_orb(*c)) for c in coords_A]
        vB = [bm.verts.new(pt_orb(*c)) for c in coords_B]
        for i in range(n_seg):
            ni = (i + 1) % n_seg
            bm.faces.new((vA[i], vA[ni], vB[ni], vB[i]))

    # Pupila (centro ate pupil_edge)
    apex_v = bm_pupil.verts.new(pt_orb(0.0, -orb_r * 1.005, 0.0))
    p_edge_v = [bm_pupil.verts.new(pt_orb(*c)) for c in rings_verts["pupil_edge"]]
    for i in range(n_seg):
        ni = (i + 1) % n_seg
        bm_pupil.faces.new((apex_v, p_edge_v[ni], p_edge_v[i]))

    # Iris Azul-Ciano (pupil_edge ate iris_edge)
    add_band_to_bm(bm_iris, rings_verts["pupil_edge"], rings_verts["iris_edge"])

    # Esclera Branca Esferica (iris_edge ate sclera_deep)
    add_band_to_bm(bm_sclera, rings_verts["iris_edge"], rings_verts["sclera_mid"])
    add_band_to_bm(bm_sclera, rings_verts["sclera_mid"], rings_verts["sclera_back"])
    add_band_to_bm(bm_sclera, rings_verts["sclera_back"], rings_verts["sclera_deep"])

    # 2. Palpebra Superior e Palpebra Inferior Anatomicas (Horizontal ou Vertical? Um olho real horizontal na testa com cantos amendoados!)
    # Criamos as dobras carnudas da palpebra superior e inferior envolvendo o globo esferico:
    n_lid = 24
    lid_w = 0.0195 # Largura de canto a canto do olho na testa
    lid_h = 0.0085 # Abertura vertical das palpebras mostrando a iris e a esclera branca nas laterais!

    for is_upper in (True, False):
        sign_z = 1.0 if is_upper else -1.0
        # 4 curvas da palpebra:
        # r0: Borda interna encostada no globo ocular (linha d'agua branca)
        # r1: Crista frontal dos cilios / palpebra
        # r2: Dobra carnuda da palpebra (crease)
        # r3: Base fundida suavemente na pele da testa
        ring_inner, ring_lash, ring_crease, ring_skin = [], [], [], []
        w_inner, w_lash = [], []

        for i in range(n_lid + 1):
            t = (i / float(n_lid)) * 2.0 - 1.0 # -1.0 (canto esq) ate +1.0 (canto dir)
            arch = math.cos(t * math.pi * 0.5) # 0 nas pontas, 1 no meio
            lx = t * lid_w
            lz_open = sign_z * (lid_h * (arch ** 0.85))
            # Acompanha a curvatura esferica da frente do globo ocular!
            ly_sphere = -math.sqrt(max(0.00002, orb_r*orb_r - min(orb_r*orb_r*0.92, (lx*0.68)**2 + lz_open**2)))

            p_in     = pt_orb(lx * 0.96, ly_sphere + 0.0005, lz_open * 0.96)
            p_lash   = pt_orb(lx * 1.04, ly_sphere - 0.0022, lz_open * 1.08 + sign_z * 0.0018)
            p_crease = pt_orb(lx * 1.14, ly_sphere - 0.0010, lz_open * 1.25 + sign_z * 0.0052)
            p_skin   = pt_orb(lx * 1.26, 0.0045,             lz_open * 1.35 + sign_z * 0.0095)

            ring_inner.append(bm_lids.verts.new(p_in))
            ring_lash.append(bm_lids.verts.new(p_lash))
            ring_crease.append(bm_lids.verts.new(p_crease))
            ring_skin.append(bm_lids.verts.new(p_skin))

            # Friso Branco luminoso na borda da palpebra (em torno do olho!)
            w_inner.append(bm_white_liner.verts.new(pt_orb(lx * 1.05, ly_sphere - 0.0024, lz_open * 1.12 + sign_z * 0.0022)))
            w_lash.append(bm_white_liner.verts.new(pt_orb(lx * 1.12, ly_sphere - 0.0018, lz_open * 1.22 + sign_z * 0.0044)))

        for i in range(n_lid):
            if is_upper:
                bm_lids.faces.new((ring_inner[i], ring_inner[i+1], ring_lash[i+1], ring_lash[i]))
                bm_lids.faces.new((ring_lash[i], ring_lash[i+1], ring_crease[i+1], ring_crease[i]))
                bm_lids.faces.new((ring_crease[i], ring_crease[i+1], ring_skin[i+1], ring_skin[i]))
                bm_white_liner.faces.new((w_inner[i], w_inner[i+1], w_lash[i+1], w_lash[i]))
            else:
                bm_lids.faces.new((ring_inner[i+1], ring_inner[i], ring_lash[i], ring_lash[i+1]))
                bm_lids.faces.new((ring_lash[i+1], ring_lash[i], ring_crease[i], ring_crease[i+1]))
                bm_lids.faces.new((ring_crease[i+1], ring_crease[i], ring_skin[i], ring_skin[i+1]))
                bm_white_liner.faces.new((w_inner[i+1], w_inner[i], w_lash[i], w_lash[i+1]))

    for name, bm, mat in [
        ("Hero_ThirdEye_AnatomicalEyelids", bm_lids, mat_skin_lid),
        ("Hero_ThirdEye_WhiteEyeContour", bm_white_liner, mat_white_rim),
        ("Hero_ThirdEye_OrbScleraWhite", bm_sclera, mat_sclera),
        ("Hero_ThirdEye_OrbBlueIris", bm_iris, mat_iris),
        ("Hero_ThirdEye_OrbBlackPupil", bm_pupil, mat_pupil),
    ]:
        m = bpy.data.meshes.new(name)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(m)
        bm.free()
        for p in m.polygons:
            p.use_smooth = True
        o = bpy.data.objects.new(name, m)
        bpy.context.collection.objects.link(o)
        o.data.materials.append(mat)
        parent_world_object_to_bone(o, arm_obj, "mixamorig:Head")

def upgrade_armor_to_sleek_futuristic_indigenous(ch_obj):
    """
    Reestiliza a Armadura do Personagem (Ch05_body1 e Ch05_body2) com ELEGANCIA e BELEZA FUTURISTA:
    - Preserva 100% os arabescos indigenas, a serpente do cinto, as ombreiras esculpidas e a manopla!
    - Usa o MixRGB em modo COLOR / OVERLAY para que o relevo e sombreamento original da textura
      fiquem 100% visiveis e nitidos, mas com paleta nobre:
      * Slot 1 (Ombreiras, Cinto da Serpente, Manopla): Titânio Marfim/Prata Acetinado + Ouro Solar nos relevos + Fios Azul-Ciano sutis!
      * Slot 2 (Tunica Peitoral e Saiote Tribal): Couro Cibernetico Azul-Safira Profundo com bordas de Ouro e Bronze!
    """
    for slot_idx, mat in enumerate(ch_obj.data.materials):
        if not mat or not mat.use_nodes:
            continue
        nodes = mat.node_tree.nodes
        links = mat.node_tree.links
        bsdf = next((n for n in nodes if n.type == 'BSDF_PRINCIPLED'), None)
        base_tex = next((n for n in nodes if n.type == 'TEX_IMAGE' and any(l.to_socket.name == 'Base Color' for l in n.outputs['Color'].links)), None)
        if not bsdf or not base_tex:
            continue

        if slot_idx == 1:
            # ARMADURA ESCULPIDA (Ombreiras, Cinto Tribal da Serpente, Manopla):
            # Usa os valores de luminancia reais da textura (0.04..0.28) para revelar
            # Titânio Branco-Perola, Azul-Safira e Ouro Solar nos alto-relevos tribais!
            bsdf.inputs["Metallic"].default_value = 0.78
            bsdf.inputs["Roughness"].default_value = 0.24

            ramp = nodes.new(type="ShaderNodeValToRGB")
            ramp.location = (-220, 280)
            ramp.color_ramp.elements[0].position = 0.04
            ramp.color_ramp.elements[0].color = (*srgb_to_linear((0.08, 0.22, 0.42)), 1.0) # Azul-Safira nos sulcos
            ramp.color_ramp.elements[1].position = 0.22
            ramp.color_ramp.elements[1].color = (*srgb_to_linear((0.98, 0.78, 0.28)), 1.0) # Ouro Solar Nobre nos relevos!
            mid = ramp.color_ramp.elements.new(0.12)
            mid.color = (*srgb_to_linear((0.88, 0.92, 0.96)), 1.0) # Titanio Branco-Perola Acetinado!
            links.new(base_tex.outputs["Color"], ramp.inputs["Fac"])
            links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])

            em_ramp = nodes.new(type="ShaderNodeValToRGB")
            em_ramp.location = (-220, -180)
            em_ramp.color_ramp.elements[0].position = 0.20
            em_ramp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
            em_ramp.color_ramp.elements[1].position = 0.28
            em_ramp.color_ramp.elements[1].color = (*srgb_to_linear((0.15, 0.90, 1.0)), 1.0)
            links.new(base_tex.outputs["Color"], em_ramp.inputs["Fac"])
            links.new(em_ramp.outputs["Color"], bsdf.inputs["Emission"])
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = 1.15

        elif slot_idx == 2:
            # VESTIMENTA / TUNICA PEITORAL & SAIOTE INDIGENA:
            # Couro Cibernetico Azul-Real & Detalhes em Ouro e Marfim nos relevos (0.04..0.24)!
            bsdf.inputs["Metallic"].default_value = 0.42
            bsdf.inputs["Roughness"].default_value = 0.34

            ramp = nodes.new(type="ShaderNodeValToRGB")
            ramp.location = (-220, 280)
            ramp.color_ramp.elements[0].position = 0.03
            ramp.color_ramp.elements[0].color = (*srgb_to_linear((0.06, 0.18, 0.38)), 1.0) # Azul-Cobalto Profundo
            ramp.color_ramp.elements[1].position = 0.22
            ramp.color_ramp.elements[1].color = (*srgb_to_linear((0.96, 0.80, 0.34)), 1.0) # Ouro Solar nas bordas e ossos!
            mid = ramp.color_ramp.elements.new(0.11)
            mid.color = (*srgb_to_linear((0.16, 0.48, 0.78)), 1.0) # Azul-Celeste Cibernetico
            links.new(base_tex.outputs["Color"], ramp.inputs["Fac"])
            links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])

            em_ramp = nodes.new(type="ShaderNodeValToRGB")
            em_ramp.location = (-220, -180)
            em_ramp.color_ramp.elements[0].position = 0.19
            em_ramp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
            em_ramp.color_ramp.elements[1].position = 0.26
            em_ramp.color_ramp.elements[1].color = (*srgb_to_linear((0.20, 0.90, 1.0)), 1.0)
            links.new(base_tex.outputs["Color"], em_ramp.inputs["Fac"])
            links.new(em_ramp.outputs["Color"], bsdf.inputs["Emission"])
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = 0.90

def assemble_refined_hero():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=BASE_FBX)

    for obj in list(bpy.data.objects):
        if obj.type in ('CAMERA', 'LIGHT') or obj.name == 'Cube':
            bpy.data.objects.remove(obj, do_unlink=True)

    downscale_textures_to_1024()

    arm = bpy.data.objects["Armature"]
    ch = bpy.data.objects["Ch05"]

    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()

    # 1. Remove a pintura antiga do rosto e pinta contorno Branco nos olhos + grafismos Azul Cosmico!
    repaint_face_texture_remove_old_paint_add_blue_and_white_eyes(ch)

    # 2. Importa o Cocar Cosmico e aplica escala anatomica anisotropica para ABRAÇAR o cranio sem folga!
    #    Cranio em Z=1.78m: largura X = +-0.077m, frente Y = -0.148m, nuca Y = +0.042m (centro Y = -0.053m).
    #    Tiara do cocar original: X = +-0.1177m, Y = -0.1317..+0.0924m (centro Y = -0.0196m).
    #    Com scale_x = 0.71, scale_y = 0.78, scale_z = 0.75 e offset = (0.0, -0.038, 1.782):
    #    A tiara encaixa colada nas temporas e na testa logo acima do 3º olho!
    cocar_mesh_names = [
        "Cocar_01_WhiteFeathersAndSockets",
        "Cocar_02_CosmicGoldDetails",
        "Cocar_03_ObsidianTipsAndStraps",
        "Cocar_04_WhiteTitaniumCrown",
        "Cocar_05_CyberCouplersAndCables",
        "Cocar_06_CyberCyanEnergy",
    ]
    with bpy.data.libraries.load(COCAR_BLEND, link=False) as (data_from, data_to):
        data_to.objects = [name for name in cocar_mesh_names if name in data_from.objects]

    mat_scale = mathutils.Matrix.Diagonal((0.71, 0.78, 0.75, 1.0))
    mat_rot = mathutils.Euler((math.radians(-4.0), 0.0, 0.0), 'XYZ').to_matrix().to_4x4()
    mat_trans = mathutils.Matrix.Translation(mathutils.Vector((0.0, -0.037, 1.780)))
    mat_transform = mat_trans @ mat_rot @ mat_scale

    for obj in data_to.objects:
        if obj is not None:
            bpy.context.collection.objects.link(obj)
            for mod in list(obj.modifiers):
                obj.modifiers.remove(mod)
            obj.data.transform(mat_transform)
            obj.data.update()
            obj.location = (0.0, 0.0, 0.0)
            obj.rotation_euler = (0.0, 0.0, 0.0)
            obj.scale = (1.0, 1.0, 1.0)
            parent_world_object_to_bone(obj, arm, "mixamorig:Head")

    # 3. Constroi o 3º Olho Anatomico Real (Globo Ocular Esferico Orb + Palpebras Carnudas + Contorno Branco) na testa!
    build_anatomical_forehead_eye_orb_and_eyelids(arm)

    # 4. Atualiza a Armadura do Personagem com cores e texturas elegantes (Titânio Perola, Azul-Cobalto e Ouro Solar)
    upgrade_armor_to_sleek_futuristic_indigenous(ch)

    arm.data.pose_position = 'POSE'
    bpy.context.scene.frame_set(1)
    bpy.context.view_layer.update()

    bpy.ops.wm.save_as_mainfile(filepath=HERO_BLEND)
    bpy.ops.export_scene.fbx(
        filepath=UNITY_HERO_FBX,
        use_selection=False,
        bake_anim=False,
        object_types={'ARMATURE', 'MESH'},
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True
    )

    # 5. Renderiza Close-up do Rosto (3º Olho Orb + Pintura Azul + Contorno Branco + Cocar Encaixado) e Corpo Inteiro
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.82
    scene.eevee.bloom_intensity = 0.12
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.45
    scene.eevee.taa_render_samples = 32
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("HeroSleekStudio")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*srgb_to_linear((0.06, 0.10, 0.16)), 1.0)
        bg.inputs["Strength"].default_value = 1.1

    bpy.ops.object.light_add(type='SUN', location=(2.2, -3.2, 3.8), rotation=(math.radians(52), math.radians(12), math.radians(24)))
    key = bpy.context.active_object
    key.data.energy = 3.8
    key.data.color = srgb_to_linear((1.0, 0.97, 0.92))

    bpy.ops.object.light_add(type='SUN', location=(-2.5, -2.0, 2.5), rotation=(math.radians(48), math.radians(-18), math.radians(-38)))
    fill = bpy.context.active_object
    fill.data.energy = 2.0
    fill.data.color = srgb_to_linear((0.68, 0.88, 1.0))

    bpy.ops.object.light_add(type='SUN', location=(0.0, 3.0, 3.2), rotation=(math.radians(-45), 0.0, math.radians(180)))
    rim = bpy.context.active_object
    rim.data.energy = 2.4
    rim.data.color = srgb_to_linear((0.35, 0.90, 1.0))

    head_bone_pose = arm.pose.bones.get("mixamorig:Head")
    head_world_pos = (arm.matrix_world @ head_bone_pose.head) if head_bone_pose else mathutils.Vector((0.0, 0.0, 1.65))
    face_target_pos = head_world_pos + mathutils.Vector((0.0, -0.04, 0.25))
    body_target_pos = head_world_pos + mathutils.Vector((0.0, -0.02, -0.08))

    bpy.ops.object.empty_add(type="PLAIN_AXES", location=face_target_pos)
    target = bpy.context.active_object

    bpy.ops.object.camera_add(location=(face_target_pos.x + 0.12, face_target_pos.y - 1.18, face_target_pos.z + 0.02))
    cam = bpy.context.active_object
    cam.data.lens = 56
    scene.camera = cam

    track = cam.constraints.new(type="TRACK_TO")
    track.target = target
    track.track_axis = "TRACK_NEGATIVE_Z"
    track.up_axis = "UP_Y"

    scene.render.resolution_x = 960
    scene.render.resolution_y = 960
    scene.render.filepath = os.path.join(PREVIEW_DIR, "hero_main_closeup_3eyes_cocar.png")
    bpy.ops.render.render(write_still=True)

    target.location = body_target_pos
    cam.location = (body_target_pos.x + 0.26, body_target_pos.y - 2.20, body_target_pos.z + 0.10)
    cam.data.lens = 46
    scene.render.resolution_x = 960
    scene.render.resolution_y = 1152
    scene.render.filepath = os.path.join(PREVIEW_DIR, "hero_main_full_cyber_indigenous.png")
    bpy.ops.render.render(write_still=True)

def process_all_new_character_animations_and_packs():
    """
    Processa todos os novos arquivos .fbx (e descompacta os clips leves dos 4 pacotes .zip)
    em z:\Planet Discover\BlenderSource\Characters para Assets/Resources/Animations/Hero!
    - Se o arquivo .fbx ja for leve (< 2 MB, sem skin), copia direto em 0.01s!
    - Se tiver malha pesada (> 2 MB, como parado.fbx e Mutant Walking.fbx), remove a malha
      no Blender e exporta apenas o Armature leve (< 600 KB)!
    """
    import shutil

    # 1. Descompacta os FBX de animacao (ignorando Ch05_nonPBR.fbx de 120MB) dos 4 zips
    for zip_path in glob.glob(os.path.join(CHAR_DIR, "*.zip")):
        pack_prefix = os.path.splitext(os.path.basename(zip_path))[0].replace(" ", "_")
        with zipfile.ZipFile(zip_path, 'r') as zf:
            for member in zf.infolist():
                if not member.filename.lower().endswith(".fbx"):
                    continue
                if member.file_size > 5_000_000: # Ignora a skin duplicada de 120 MB dentro do zip
                    continue
                clean_name = f"{pack_prefix}_{os.path.basename(member.filename)}"
                dest_path = os.path.join(UNITY_ANIM_DIR, clean_name)
                if not os.path.exists(dest_path):
                    with zf.open(member) as src, open(dest_path, "wb") as dst:
                        shutil.copyfileobj(src, dst)

    # 2. Processa todos os .fbx soltos na pasta Characters
    for fbx_path in sorted(glob.glob(os.path.join(CHAR_DIR, "*.fbx"))):
        fname = os.path.splitext(os.path.basename(fbx_path))[0]
        out_anim_fbx = os.path.join(UNITY_ANIM_DIR, f"{fname}.fbx")
        if os.path.exists(out_anim_fbx) and os.path.getsize(out_anim_fbx) < 2_500_000:
            continue

        file_sz = os.path.getsize(fbx_path)
        if file_sz < 2_500_000:
            shutil.copy2(fbx_path, out_anim_fbx)
            print(f"[CLIP LEVE COPIADO] {fname} ({file_sz/1024.0:.1f} KB)")
        else:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=fbx_path)
            for m in [o for o in bpy.data.objects if o.type == 'MESH']:
                bpy.data.objects.remove(m, do_unlink=True)
            bpy.ops.export_scene.fbx(
                filepath=out_anim_fbx,
                use_selection=False,
                bake_anim=True,
                object_types={'ARMATURE'},
                bake_anim_use_nla_strips=False,
                bake_anim_use_all_actions=False
            )
            print(f"[CLIP PESADO OTIMIZADO] {fname} -> {os.path.getsize(out_anim_fbx)/1024.0:.1f} KB")

if __name__ == "__main__":
    assemble_refined_hero()
    print("[BLENDER AAA] Personagem Principal refinado com 3o Olho Anatomico, Olhos Naturais intactos com contorno Branco e Armadura Titanio/Ouro/Safira!")
