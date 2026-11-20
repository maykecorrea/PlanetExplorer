import bpy
import bmesh
import math
import mathutils
import os
import sys

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS:
# REFINAMENTO DEFINITIVO DOS 3 CONCEITOS DO PERSONAGEM DIVINO ALIENÍGENA:
# 1) Rosto de DIVINDADE ALIENÍGENA TRANSCENDENTAL (Anatomia Real de `Ch05` Re-esculpida
#    sem o Normal Map enrugado!):
#    - Mantém a malha anatômica real da cabeça de `Ch05` (zero máscara falsa!),
#      mas desconecta o Normal Map enrugado/carrancudo do Mixamo e aplica uma
#      remodelagem proporcional nobre + Suavização Laplaciana suave nas bochechas,
#      cenho, nariz e mandíbula!
#    - Isso deixa o rosto do personagem JOVEM, BONITO, SERENO, SIMÉTRICO E MÍSTICO!
#    - Os 2 olhos naturais de `Ch05` recebem Íris Azul-Safira Luminosa, Pupila Preta
#      Nítida e Contorno Branco Celestial ao redor das pálpebras, mais o 3º Olho
#      Anatômico na testa logo abaixo do Cocar moldado como tecido!
# 2) Calça e Botas Altas Van Helsing Cyberpunk 100% Limpas (ZERO discos nas canelas!):
#    - Calça de Couro Escuro (`slate`) e Botas Altas Blindadas (`gunmetal`) com
#      Joelheiras de Ouros Dourado (♦) cravadas na frente dos joelhos!
# 3) Capa Esfarrapada Castlevania com o Verdadeiro Símbolo de Ouros Dourado (♦).
# ==============================================================================

sys.path.append(os.path.dirname(__file__))
from generate_individual_base_assets import (
    reset_scene,
    new_mesh_obj,
    finalize_bmesh,
    add_box_to_bmesh,
    add_cone_to_bmesh,
)
from build_sleek_futuristic_hangar_and_buildings import (
    create_sleek_futuristic_mat,
    SLEEK_TEX_MAP,
    find_orig_or_news,
    PREVIEW_DIR,
)
from build_main_hero_cocar_3eyes_cyber import (
    COCAR_BLEND,
    CHAR_DIR,
    srgb_to_linear,
    create_pbr_mat,
    parent_world_object_to_bone,
    downscale_textures_to_1024,
    build_anatomical_forehead_eye_orb_and_eyelids,
)

SLEEK_TEX_MAP["fabric_woven"] = find_orig_or_news("*Blue_woven_fabric_tunic*", "*Cedar_wood_planks*")

STANDING_HERO_FBX = os.path.join(CHAR_DIR, "parado.fbx")
if not os.path.exists(STANDING_HERO_FBX):
    STANDING_HERO_FBX = os.path.join(CHAR_DIR, "masculinocorreepara.fbx")


def sculpt_authentic_ch05_into_handsome_serene_alien_deity(arm_obj, ch_obj, skin_rgb, accent_blue_rgb, iris_rgb):
    """
    Transforma a própria cabeça anatômica `Ch05` em uma Divindade Alienígena Bonita,
    Harmônica, Jovem e Transcendental:
    1) Desconecta o Normal Map facial do slot 0 (`Ch05_body`), que era o responsável
       por 90% das rugas de velhice, cenho franzido e aspecto bruto!
    2) Remodela suavemente as proporções dos vértices da face de `Ch05`:
       - Levanta o centro das sobrancelhas (tirando a expressão de raiva)
       - Afina a ponte e as abas do nariz em 35% (nariz fino e nobre)
       - Suaviza as dobras nasolabiais ao redor da boca e levanta levemente os cantos dos lábios
       - Afina a mandíbula inferior e o queixo em V harmônico estilo Alucard
    3) Aplica 4 passadas de Suavização Laplaciana nos vértices da pele do rosto
       (preservando olhos, lábios e ponta do nariz) para uma pele celestial lisa e escultural!
    4) Posiciona a Íris Azul-Safira Luminosa e a Pupila Preta Nítida exatamente nos
       dois olhos anatômicos de `Ch05`, com Contorno Branco Celestial e Grafismos Azuis!
    """
    # 1. Remove o Normal Map enrugado do material de pele (slot 0)
    mat_skin_body = ch_obj.data.materials[0]
    if mat_skin_body and mat_skin_body.use_nodes:
        nodes = mat_skin_body.node_tree.nodes
        links = mat_skin_body.node_tree.links
        bsdf = next((n for n in nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            for l in list(bsdf.inputs["Normal"].links):
                links.remove(l)
            bsdf.inputs["Roughness"].default_value = 0.34
            if "Subsurface" in bsdf.inputs:
                bsdf.inputs["Subsurface"].default_value = 0.16
                if "Subsurface Color" in bsdf.inputs:
                    bsdf.inputs["Subsurface Color"].default_value = (*srgb_to_linear(skin_rgb), 1.0)

    mesh = ch_obj.data
    world_to_local = ch_obj.matrix_world.inverted()

    # 2. Remodelagem harmônica dos vértices reais do rosto de Ch05
    for v in mesh.vertices:
        wco = ch_obj.matrix_world @ v.co
        if 1.630 < wco.z < 1.820 and wco.y < -0.045:
            # A) Tira o cenho franzido entre as sobrancelhas (Z = 1.720..1.750, |X| < 0.045)
            if 1.718 < wco.z < 1.752 and abs(wco.x) < 0.046 and wco.y < -0.130:
                cf = max(0.0, 1.0 - abs(wco.x) / 0.046)
                wco.z += 0.0065 * cf
                wco.y += 0.0055 * cf
            # B) Afina o nariz (Z = 1.680..1.728, |X| < 0.026)
            if 1.680 < wco.z < 1.728 and abs(wco.x) < 0.026 and wco.y < -0.140:
                wco.x *= 0.62
            # C) Preenche os sulcos profundos das bochechas/boca para rosto jovem e sereno
            if 1.658 < wco.z < 1.712 and 0.015 < abs(wco.x) < 0.052 and wco.y < -0.120:
                wco.y -= 0.0038
            # D) Afina a boca larga e levanta sutilmente os cantos dos lábios (expressão serena transcendental)
            if 1.658 < wco.z < 1.684 and abs(wco.x) < 0.032 and wco.y < -0.138:
                wco.x *= 0.84
                corner = min(1.0, abs(wco.x) / 0.022)
                wco.z += 0.0028 * corner
            # E) Afina a mandíbula quadrada e o queixo largo em um V elegante e simétrico (Z = 1.630..1.700)
            if 1.630 < wco.z < 1.702 and abs(wco.x) > 0.008:
                t_jaw = max(0.0, min(1.0, (1.702 - wco.z) / 0.068))
                wco.x *= (1.0 - 0.26 * t_jaw)

            v.co = world_to_local @ wco

    mesh.update()

    # 3. Suavização Laplaciana localizada nas bochechas e testa do Ch05 (PRESERVANDO 100% os lábios, nariz e olhos!)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.verts.ensure_lookup_table()
    smooth_verts = []
    for v in bm.verts:
        wco = ch_obj.matrix_world @ v.co
        if 1.642 < wco.z < 1.765 and wco.y < -0.105 and abs(wco.x) < 0.068:
            # Preserva 100% a definição das pálpebras dos olhos, ponta do nariz e LÁBIOS/BOCA!
            in_eyes = (1.715 < wco.z < 1.733 and 0.010 < abs(wco.x) < 0.046)
            in_nose = (1.682 < wco.z < 1.725 and abs(wco.x) < 0.016 and wco.y < -0.148)
            in_lips = (1.656 < wco.z < 1.685 and abs(wco.x) < 0.030 and wco.y < -0.140)
            if not in_eyes and not in_nose and not in_lips:
                smooth_verts.append(v)
    for _ in range(2):
        bmesh.ops.smooth_vert(bm, verts=smooth_verts, factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

    # 4. Pinta a textura facial (file10) com Pele Celestial Uniforme, Íris Safira + Pupila Preta nos olhos naturais,
    #    Contorno Branco Celestial nas pálpebras e Grafismos Finos em Azul Cósmico nas maçãs do rosto!
    img = bpy.data.images.get("file10")
    if img:
        w, h = img.size
        px = list(img.pixels)
        uv_layer = mesh.uv_layers.active.data

        eye_white_uvs = []
        blue_mark_uvs = []
        lip_uvs = []

        for poly in mesh.polygons:
            if poly.material_index != 0:
                continue
            for li in poly.loop_indices:
                vi = mesh.loops[li].vertex_index
                wco = ch_obj.matrix_world @ mesh.vertices[vi].co
                uv = uv_layer[li].uv

                if wco.z > 1.635 and wco.y < -0.06:
                    dist_L = math.sqrt(((wco.x + 0.0275)/0.017)**2 + ((wco.z - 1.724)/0.0095)**2)
                    dist_R = math.sqrt(((wco.x - 0.0275)/0.017)**2 + ((wco.z - 1.724)/0.0095)**2)

                    if (0.78 < dist_L < 1.25) or (0.78 < dist_R < 1.25):
                        eye_white_uvs.append((uv.x, uv.y))

                    c1 = (abs(wco.z - 1.704) < 0.0024 and 0.024 < abs(wco.x) < 0.050)
                    c2 = (abs(wco.z - 1.693) < 0.0020 and 0.028 < abs(wco.x) < 0.046)
                    t1 = (abs(wco.z - (1.742 + (abs(wco.x)-0.024)*0.38)) < 0.0026 and 0.024 < abs(wco.x) < 0.054)
                    if c1 or c2 or t1:
                        blue_mark_uvs.append((uv.x, uv.y))

                    if 1.665 < wco.z < 1.679 and abs(wco.x) < 0.020 and wco.y < -0.150:
                        lip_uvs.append((uv.x, uv.y))

        sr, sg, sb = skin_rgb
        for key in range(w * h):
            idx = key * 4
            r, g, b = px[idx], px[idx+1], px[idx+2]
            lum = 0.299 * r + 0.587 * g + 0.114 * b
            shade = (lum - 0.52) * 0.16
            px[idx]   = min(1.0, max(0.18, sr + shade))
            px[idx+1] = min(1.0, max(0.18, sg + shade * 0.94))
            px[idx+2] = min(1.0, max(0.18, sb + shade * 0.92))

        for ux, uy in lip_uvs:
            cx_i, cy_i = int(ux * w), int(uy * h)
            for dy in range(-3, 4):
                iy = cy_i + dy
                if 0 <= iy < h:
                    for dx in range(-3, 4):
                        ix = cx_i + dx
                        if 0 <= ix < w and (dx*dx + dy*dy) <= 9:
                            idx = (iy * w + ix) * 4
                            px[idx], px[idx+1], px[idx+2] = sr * 0.68, sg * 0.56, sb * 0.64

        br, bg_c, bb = accent_blue_rgb
        for ux, uy in blue_mark_uvs:
            cx_i, cy_i = int(ux * w), int(uy * h)
            for dy in range(-2, 3):
                iy = cy_i + dy
                if 0 <= iy < h:
                    for dx in range(-2, 3):
                        ix = cx_i + dx
                        if 0 <= ix < w and (dx*dx + dy*dy) <= 5:
                            idx = (iy * w + ix) * 4
                            px[idx], px[idx+1], px[idx+2] = br, bg_c, bb

        for ux, uy in eye_white_uvs:
            cx_i, cy_i = int(ux * w), int(uy * h)
            for dy in range(-2, 3):
                iy = cy_i + dy
                if 0 <= iy < h:
                    for dx in range(-2, 3):
                        ix = cx_i + dx
                        if 0 <= ix < w and (dx*dx + dy*dy) <= 5:
                            idx = (iy * w + ix) * 4
                            px[idx], px[idx+1], px[idx+2] = 0.96, 0.99, 1.00

        img.pixels[:] = px
        img.update()

    # 5. Constrói a Íris Azul-Safira e a Pupila Preta Nítida encaixadas exatamente na córnea dos 2 olhos naturais de Ch05
    mat_iris = create_pbr_mat("Mat_Hero_NaturalEyeIris", iris_rgb, roughness=0.06, metallic=0.15, emission_rgb=iris_rgb, emission_strength=1.8)
    mat_pupil = create_pbr_mat("Mat_Hero_NaturalEyePupil", (0.01, 0.01, 0.02), roughness=0.04, metallic=0.0)
    bm_nat_iris = bmesh.new()
    bm_nat_pupil = bmesh.new()

    for side in (-1.0, 1.0):
        ex, ey, ez = side * 0.0272, -0.1455, 1.7242
        n_s = 20
        r_pupil = 0.0024
        r_iris = 0.0050
        p_center = bm_nat_pupil.verts.new((ex, ey - 0.0014, ez))
        p_ring = [bm_nat_pupil.verts.new((ex + math.cos(i*2*math.pi/n_s)*r_pupil, ey - 0.0012, ez + math.sin(i*2*math.pi/n_s)*r_pupil*0.90)) for i in range(n_s)]
        i_in = [bm_nat_iris.verts.new((ex + math.cos(i*2*math.pi/n_s)*(r_pupil*0.95), ey - 0.0011, ez + math.sin(i*2*math.pi/n_s)*(r_pupil*0.86))) for i in range(n_s)]
        i_out = [bm_nat_iris.verts.new((ex + math.cos(i*2*math.pi/n_s)*r_iris, ey - 0.0004, ez + math.sin(i*2*math.pi/n_s)*(r_iris*0.80))) for i in range(n_s)]
        for i in range(n_s):
            ni = (i + 1) % n_s
            bm_nat_pupil.faces.new((p_center, p_ring[ni], p_ring[i]))
            bm_nat_iris.faces.new((i_in[i], i_in[ni], i_out[ni], i_out[i]))

    for name, bm_p, mat_p in [
        ("Hero_NaturalEyes_BlueIris", bm_nat_iris, mat_iris),
        ("Hero_NaturalEyes_BlackPupil", bm_nat_pupil, mat_pupil),
    ]:
        m_p = bpy.data.meshes.new(name)
        bmesh.ops.recalc_face_normals(bm_p, faces=bm_p.faces)
        bm_p.to_mesh(m_p)
        bm_p.free()
        for p in m_p.polygons:
            p.use_smooth = True
        o_p = bpy.data.objects.new(name, m_p)
        bpy.context.collection.objects.link(o_p)
        o_p.data.materials.append(mat_p)
        parent_world_object_to_bone(o_p, arm_obj, "mixamorig:Head")


def convert_skinned_legs_into_clean_vanhelsing_pants_and_boots(arm_obj, ch_obj, pants_rgb, boots_rgb, gold_rgb, add_diamond_fn):
    """
    Converte as pernas da malha `Ch05` em Calça de Couro Escuro e Botas Altas Blindadas
    Van Helsing Cyberpunk (ZERO discos amarelos!), adicionando apenas 1 Joelheira Gótica
    em Formato de Ouros Dourado (♦) na frente de cada joelho e 2 Fivelas Finas na lateral externa da bota!
    """
    mat_pants = create_sleek_futuristic_mat(
        "Mat_Hero_CleanVanHelsingPants",
        "slate",
        noble_tint_rgb=pants_rgb,
        tex_influence=0.25,
        tex_scale=3.0,
        roughness=0.52,
        metallic=0.15,
        bump_strength=0.14
    )
    mat_boots = create_sleek_futuristic_mat(
        "Mat_Hero_CleanVanHelsingBoots",
        "gunmetal",
        noble_tint_rgb=boots_rgb,
        tex_influence=0.28,
        tex_scale=2.5,
        roughness=0.26,
        metallic=0.68,
        bump_strength=0.16
    )
    mat_boot_gold = create_sleek_futuristic_mat(
        "Mat_Hero_CleanBootGold",
        "gunmetal",
        noble_tint_rgb=gold_rgb,
        tex_influence=0.18,
        roughness=0.18,
        metallic=0.94,
        bump_strength=0.08
    )
    mat_boot_inlay = create_pbr_mat(
        "Mat_Hero_BootDiamondInlay",
        (0.04, 0.04, 0.06),
        roughness=0.22,
        metallic=0.80
    )

    mesh = ch_obj.data
    idx_pants = len(mesh.materials)
    mesh.materials.append(mat_pants)
    idx_boots = len(mesh.materials)
    mesh.materials.append(mat_boots)

    world_to_local = ch_obj.matrix_world.inverted()
    for v in mesh.vertices:
        wco = ch_obj.matrix_world @ v.co
        if wco.z < 0.94:
            wnorm = (ch_obj.matrix_world.to_3x3() @ v.normal).normalized()
            offset = 0.0085 if wco.z < 0.50 else 0.0040
            wco_new = wco + mathutils.Vector((wnorm.x * offset, wnorm.y * offset, 0.0))
            v.co = world_to_local @ wco_new

    for poly in mesh.polygons:
        if poly.material_index == 0:
            avg_z = sum((ch_obj.matrix_world @ mesh.vertices[vi].co).z for vi in poly.vertices) / len(poly.vertices)
            if avg_z < 0.95:
                poly.material_index = idx_boots if avg_z < 0.50 else idx_pants

    mesh.update()

    # Joelheira Esculpida em Formato de Ouros Dourado (♦) na frente de cada joelho + 2 Fivelas Finas na lateral da bota
    for side, bone_shin in [(-1.0, "mixamorig:RightLeg"), (1.0, "mixamorig:LeftLeg")]:
        lx = side * 0.095
        bm_b_gold = bmesh.new()
        bm_b_dark = bmesh.new()
        add_diamond_fn(bm_b_gold, bm_b_dark, (lx, -0.092, 0.49), radius_w=0.036, radius_h=0.054, depth_y=0.014, tilt_pitch_deg=4.0)
        # 2 Presilhas de fivela discretas na borda externa do cano da bota
        for bz in (0.24, 0.36):
            add_box_to_bmesh(bm_b_gold, (lx + side * 0.068, -0.045, bz), (0.022, 0.032, 0.014), yaw_deg=side * -25.0)

        for p_name, bm_p, mat_p in [
            (f"Hero_VanHelsing_KneeDiamondGold_{side}", bm_b_gold, mat_boot_gold),
            (f"Hero_VanHelsing_KneeDiamondInlay_{side}", bm_b_dark, mat_boot_inlay),
        ]:
            m_bg = bpy.data.meshes.new(p_name)
            bmesh.ops.recalc_face_normals(bm_p, faces=bm_p.faces)
            bm_p.to_mesh(m_bg)
            bm_p.free()
            for p in m_bg.polygons:
                p.use_smooth = True
            o_bg = bpy.data.objects.new(p_name, m_bg)
            bpy.context.collection.objects.link(o_bg)
            o_bg.data.materials.append(mat_p)
            parent_world_object_to_bone(o_bg, arm_obj, bone_shin)


def import_and_mold_cocar_like_fabric_without_black_braids(arm_obj):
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

    mat_scale = mathutils.Matrix.Diagonal((0.68, 0.75, 0.74, 1.0))
    mat_rot = mathutils.Euler((math.radians(-2.0), 0.0, 0.0), 'XYZ').to_matrix().to_4x4()
    mat_trans = mathutils.Matrix.Translation(mathutils.Vector((0.0, -0.044, 1.766)))
    mat_transform = mat_trans @ mat_rot @ mat_scale
    head_center = mathutils.Vector((0.0, -0.052, 1.766))

    for obj in data_to.objects:
        if obj is None:
            continue
        bpy.context.collection.objects.link(obj)
        for mod in list(obj.modifiers):
            obj.modifiers.remove(mod)

        bm = bmesh.new()
        bm.from_mesh(obj.data)
        verts_to_delete = [v for v in bm.verts if v.co.z < -0.022]
        if verts_to_delete:
            bmesh.ops.delete(bm, geom=verts_to_delete, context='VERTS')

        for v in bm.verts:
            wco = mat_transform @ v.co
            if wco.z < 1.805:
                dx = wco.x - head_center.x
                dy = wco.y - head_center.y
                ang = math.atan2(dy, dx)
                ca, sa = math.cos(ang), math.sin(ang)
                rx_skull = 0.0762
                ry_skull = 0.1032 if sa < 0 else 0.090
                skull_r = 1.0 / math.sqrt((ca / rx_skull)**2 + (sa / ry_skull)**2)
                curr_r = math.sqrt(dx*dx + dy*dy)
                if curr_r > 0.001:
                    thickness_offset = max(0.0, min(0.0075, (curr_r - 0.072) * 0.35))
                    blend_fabric = max(0.0, min(1.0, (1.805 - wco.z) / 0.035))
                    target_r = skull_r + thickness_offset
                    final_r = curr_r * (1.0 - blend_fabric * 0.88) + target_r * (blend_fabric * 0.88)
                    wco.x = head_center.x + ca * final_r
                    wco.y = head_center.y + sa * final_r
                    if sa < -0.5:
                        wco.z -= 0.0042 * abs(sa) * blend_fabric
            v.co = wco

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()
        obj.location = (0.0, 0.0, 0.0)
        obj.rotation_euler = (0.0, 0.0, 0.0)
        obj.scale = (1.0, 1.0, 1.0)
        parent_world_object_to_bone(obj, arm_obj, "mixamorig:Head")


def add_true_concave_diamond_suit_symbol(bm_gold_out, bm_dark_out, center, radius_w, radius_h, depth_y, tilt_pitch_deg=0.0):
    cx, cy, cz = center
    rot = mathutils.Euler((math.radians(tilt_pitch_deg), 0.0, 0.0), 'XYZ').to_matrix()

    def pt(lx, ly, lz):
        v = rot @ mathutils.Vector((lx, ly, lz))
        return (cx + v.x, cy + v.y, cz + v.z)

    def true_diamond_xy(step_idx, total_steps, rw, rh):
        q_f = (step_idx / float(total_steps)) * 4.0
        q_i = int(q_f) % 4
        t = q_f - int(q_f)
        corners = [(rw, 0.0), (0.0, rh), (-rw, 0.0), (0.0, -rh)]
        pA = corners[q_i]
        pB = corners[(q_i + 1) % 4]
        lx = pA[0] * (1.0 - t) + pB[0] * t
        lz = pA[1] * (1.0 - t) + pB[1] * t
        concave = 1.0 - 0.18 * math.sin(t * math.pi)
        return lx * concave, lz * concave

    n_pts = 32
    d_outer, d_front = [], []
    for i in range(n_pts):
        px, pz = true_diamond_xy(i, n_pts, radius_w * 1.12, radius_h * 1.12)
        d_outer.append(bm_dark_out.verts.new(pt(px, 0.004, pz)))
        d_front.append(bm_dark_out.verts.new(pt(px * 0.96, -depth_y * 0.35, pz * 0.96)))
    d_center = bm_dark_out.verts.new(pt(0.0, -depth_y * 0.35, 0.0))
    for i in range(n_pts):
        ni = (i + 1) % n_pts
        bm_dark_out.faces.new((d_outer[i], d_outer[ni], d_front[ni], d_front[i]))
        bm_dark_out.faces.new((d_front[i], d_front[ni], d_center))

    r_out, r_crest, r_in = [], [], []
    for i in range(n_pts):
        px_o, pz_o = true_diamond_xy(i, n_pts, radius_w, radius_h)
        px_c, pz_c = true_diamond_xy(i, n_pts, radius_w * 0.78, radius_h * 0.78)
        px_i, pz_i = true_diamond_xy(i, n_pts, radius_w * 0.58, radius_h * 0.58)
        r_out.append(bm_gold_out.verts.new(pt(px_o, -depth_y * 0.30, pz_o)))
        r_crest.append(bm_gold_out.verts.new(pt(px_c, -depth_y * 0.95, pz_c)))
        r_in.append(bm_gold_out.verts.new(pt(px_i, -depth_y * 0.40, pz_i)))
    for i in range(n_pts):
        ni = (i + 1) % n_pts
        bm_gold_out.faces.new((r_out[i], r_out[ni], r_crest[ni], r_crest[i]))
        bm_gold_out.faces.new((r_crest[i], r_crest[ni], r_in[ni], r_in[i]))

    c_ring = []
    for i in range(n_pts):
        px_m, pz_m = true_diamond_xy(i, n_pts, radius_w * 0.42, radius_h * 0.42)
        c_ring.append(bm_gold_out.verts.new(pt(px_m, -depth_y * 0.42, pz_m)))
    c_apex = bm_gold_out.verts.new(pt(0.0, -depth_y * 1.15, 0.0))
    for i in range(n_pts):
        ni = (i + 1) % n_pts
        bm_gold_out.faces.new((c_ring[i], c_ring[ni], c_apex))


def build_castlevania_tattered_cape_and_true_golden_diamond_emblem(
    arm_obj,
    cape_rgb,
    gold_rgb,
    cyan_rgb
):
    mat_cape = create_sleek_futuristic_mat(
        "Mat_Hero_CastlevaniaCape",
        "fabric_woven",
        noble_tint_rgb=cape_rgb,
        tex_influence=0.35,
        tex_scale=3.0,
        roughness=0.58,
        metallic=0.08,
        bump_strength=0.22
    )
    mat_gold = create_sleek_futuristic_mat(
        "Mat_Hero_DiamondGold",
        "gunmetal",
        noble_tint_rgb=gold_rgb,
        tex_influence=0.18,
        roughness=0.16,
        metallic=0.95,
        bump_strength=0.08,
        emission_rgb=gold_rgb,
        emission_strength=0.28
    )
    mat_dark_inlay = create_pbr_mat(
        "Mat_Hero_DiamondObsidianInlay",
        (0.04, 0.04, 0.06),
        roughness=0.22,
        metallic=0.80
    )
    mat_cyan = create_pbr_mat(
        "Mat_Hero_CyberSeam",
        cyan_rgb,
        roughness=0.12,
        metallic=0.2,
        emission_rgb=cyan_rgb,
        emission_strength=2.2
    )

    def make_bound_part(name, bm, mat, bone_name):
        m = bpy.data.meshes.new(name)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(m)
        bm.free()
        for p in m.polygons:
            p.use_smooth = True
        o = bpy.data.objects.new(name, m)
        bpy.context.collection.objects.link(o)
        o.data.materials.append(mat)
        parent_world_object_to_bone(o, arm_obj, bone_name)
        return o

    bm_cape = bmesh.new()
    bm_gold_diamond = bmesh.new()
    bm_dark_plate = bmesh.new()

    n_col = 16
    col_bot, col_top = [], []
    for i in range(n_col + 1):
        ang = math.radians(-18.0 + (i / float(n_col)) * 216.0)
        ca, sa = math.cos(ang), math.sin(ang)
        col_bot.append(bm_cape.verts.new((ca * 0.175, sa * 0.135 + 0.025, 1.48)))
        col_top.append(bm_cape.verts.new((ca * 0.225, sa * 0.185 + 0.045, 1.635 + math.sin((i/float(n_col))*math.pi)*0.045)))
    for i in range(n_col):
        bm_cape.faces.new((col_bot[i], col_bot[i+1], col_top[i+1], col_top[i]))
    bmesh.ops.solidify(bm_cape, geom=list(bm_cape.faces), thickness=0.012)

    n_w = 22
    n_h = 12
    cape_grid = []
    for r_i in range(n_h + 1):
        v_t = r_i / float(n_h)
        row = []
        for c_i in range(n_w + 1):
            u_t = (c_i / float(n_w)) * 2.0 - 1.0
            width_at_z = 0.24 + v_t * 0.36
            px = u_t * width_at_z
            fold = math.sin(u_t * math.pi * 5.0) * 0.024 * v_t
            arch_y = (1.0 - u_t*u_t) * 0.06
            wrap_front = -(abs(u_t) ** 2.2) * (0.10 + 0.08 * (1.0 - v_t))
            py = 0.13 + v_t * 0.14 + arch_y + fold + wrap_front
            tatter = 0.0
            if r_i >= n_h - 2:
                jag = abs(math.sin(c_i * 2.15)) * 0.16 + (0.07 if c_i % 2 == 0 else -0.05)
                tatter = -jag * ((r_i - (n_h - 3)) / 3.0)
            pz = 1.48 - v_t * 1.28 + tatter
            row.append(bm_cape.verts.new((px, py, pz)))
        cape_grid.append(row)

    new_cape_faces = []
    for r_i in range(n_h):
        for c_i in range(n_w):
            f = bm_cape.faces.new((cape_grid[r_i][c_i], cape_grid[r_i][c_i+1], cape_grid[r_i+1][c_i+1], cape_grid[r_i+1][c_i]))
            new_cape_faces.append(f)
    bmesh.ops.solidify(bm_cape, geom=new_cape_faces, thickness=0.010)

    add_true_concave_diamond_suit_symbol(bm_gold_diamond, bm_dark_plate, (0.0, -0.188, 1.41), radius_w=0.064, radius_h=0.092, depth_y=0.016, tilt_pitch_deg=8.0)
    for side in (-1.0, 1.0):
        add_true_concave_diamond_suit_symbol(bm_gold_diamond, bm_dark_plate, (side * 0.142, -0.152, 1.465), radius_w=0.036, radius_h=0.052, depth_y=0.013, tilt_pitch_deg=6.0)
    add_true_concave_diamond_suit_symbol(bm_gold_diamond, bm_dark_plate, (0.0, 0.235, 1.18), radius_w=0.16, radius_h=0.23, depth_y=-0.016, tilt_pitch_deg=-8.0)

    make_bound_part("Hero_Castlevania_TatteredCape", bm_cape, mat_cape, "mixamorig:Spine2")
    make_bound_part("Hero_Castlevania_DiamondInlay", bm_dark_plate, mat_dark_inlay, "mixamorig:Spine2")
    make_bound_part("Hero_Castlevania_GoldenDiamondSymbol", bm_gold_diamond, mat_gold, "mixamorig:Spine2")

    bm_cuirass_gold = bmesh.new()
    bm_cuirass_cyan = bmesh.new()
    for side in (-1.0, 1.0):
        for z_r, w_r, ang_r in [(1.35, 0.088, -6.0), (1.29, 0.078, 6.0), (1.23, 0.066, 14.0)]:
            add_box_to_bmesh(bm_cuirass_gold, (side * 0.092, -0.184, z_r), (w_r, 0.016, 0.015), yaw_deg=side * 18.0, pitch_deg=side * ang_r)
            add_box_to_bmesh(bm_cuirass_cyan, (side * 0.095, -0.190, z_r), (w_r * 0.72, 0.010, 0.006), yaw_deg=side * 18.0, pitch_deg=side * ang_r)
    make_bound_part("Hero_Castlevania_GoldFiligree", bm_cuirass_gold, mat_gold, "mixamorig:Spine2")
    make_bound_part("Hero_Castlevania_CyanCircuits", bm_cuirass_cyan, mat_cyan, "mixamorig:Spine2")


def configure_concept_base_materials(ch_obj, armor_slot1_colors, armor_slot2_colors, gold_rgb):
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
            c_dark, c_mid = armor_slot1_colors
            bsdf.inputs["Metallic"].default_value = 0.84
            bsdf.inputs["Roughness"].default_value = 0.22
            ramp = nodes.new(type="ShaderNodeValToRGB")
            ramp.location = (-220, 280)
            ramp.color_ramp.elements[0].position = 0.04
            ramp.color_ramp.elements[0].color = (*srgb_to_linear(c_dark), 1.0)
            ramp.color_ramp.elements[1].position = 0.20
            ramp.color_ramp.elements[1].color = (*srgb_to_linear(gold_rgb), 1.0)
            mid = ramp.color_ramp.elements.new(0.11)
            mid.color = (*srgb_to_linear(c_mid), 1.0)
            links.new(base_tex.outputs["Color"], ramp.inputs["Fac"])
            links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])

        elif slot_idx == 2:
            c_dark, c_mid = armor_slot2_colors
            bsdf.inputs["Metallic"].default_value = 0.35
            bsdf.inputs["Roughness"].default_value = 0.38
            ramp = nodes.new(type="ShaderNodeValToRGB")
            ramp.location = (-220, 280)
            ramp.color_ramp.elements[0].position = 0.03
            ramp.color_ramp.elements[0].color = (*srgb_to_linear(c_dark), 1.0)
            ramp.color_ramp.elements[1].position = 0.22
            ramp.color_ramp.elements[1].color = (*srgb_to_linear(gold_rgb), 1.0)
            mid = ramp.color_ramp.elements.new(0.11)
            mid.color = (*srgb_to_linear(c_mid), 1.0)
            links.new(base_tex.outputs["Color"], ramp.inputs["Fac"])
            links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])


def render_hero_deity_concept_variant(
    out_filename,
    skin_rgb,
    accent_blue_rgb,
    iris_rgb,
    cape_rgb,
    slot1_colors,
    slot2_colors,
    pants_rgb,
    boots_rgb,
    gold_rgb,
    cyan_rgb
):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=STANDING_HERO_FBX)

    for obj in list(bpy.data.objects):
        if obj.type in ('CAMERA', 'LIGHT') or obj.name == 'Cube':
            bpy.data.objects.remove(obj, do_unlink=True)

    downscale_textures_to_1024()
    arm = bpy.data.objects["Armature"]
    ch = bpy.data.objects["Ch05"]

    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()

    # 1. Re-esculpe a própria cabeça anatômica Ch05 (sem Normal Map enrugado!) em uma Divindade Alienígena Harmônica e Serena
    sculpt_authentic_ch05_into_handsome_serene_alien_deity(arm, ch, skin_rgb, accent_blue_rgb, iris_rgb)

    # 2. Cocar sem os 2 negócios pretos laterais e moldado na testa como tecido
    import_and_mold_cocar_like_fabric_without_black_braids(arm)

    # 3. 3º Olho Anatômico na testa (Orb Esférico + Pálpebras Carnudas do tom exato da pele celestial!)
    build_anatomical_forehead_eye_orb_and_eyelids(arm)
    lid_mat = bpy.data.materials.get("Mat_Hero_ForeheadEyelidSkin")
    if lid_mat and lid_mat.use_nodes:
        bsdf = next((n for n in lid_mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(skin_rgb), 1.0)

    # 4. Calça de Couro Escuro e Botas Altas Blindadas Van Helsing Cyberpunk com Joelheiras de Ouros Dourado (♦)!
    convert_skinned_legs_into_clean_vanhelsing_pants_and_boots(
        arm, ch, pants_rgb, boots_rgb, gold_rgb, add_true_concave_diamond_suit_symbol
    )

    # 5. Armadura Multi-Material + Capa Esfarrapada Castlevania com Símbolo de Ouros Dourado (♦) Côncavo!
    configure_concept_base_materials(ch, slot1_colors, slot2_colors, gold_rgb)
    build_castlevania_tattered_cape_and_true_golden_diamond_emblem(
        arm,
        cape_rgb=cape_rgb,
        gold_rgb=gold_rgb,
        cyan_rgb=cyan_rgb
    )

    arm.data.pose_position = 'POSE'
    bpy.context.scene.frame_set(1)
    bpy.context.view_layer.update()

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.85
    scene.eevee.bloom_intensity = 0.10
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.45
    scene.eevee.taa_render_samples = 32
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("DeityConceptWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*srgb_to_linear((0.05, 0.08, 0.14)), 1.0)
        bg.inputs["Strength"].default_value = 1.10

    bpy.ops.object.light_add(type='SUN', location=(2.2, -3.2, 3.8), rotation=(math.radians(52), math.radians(12), math.radians(24)))
    key = bpy.context.active_object
    key.data.energy = 3.8
    key.data.color = srgb_to_linear((1.0, 0.97, 0.92))

    bpy.ops.object.light_add(type='SUN', location=(-2.5, -2.0, 2.5), rotation=(math.radians(48), math.radians(-18), math.radians(-38)))
    fill = bpy.context.active_object
    fill.data.energy = 2.1
    fill.data.color = srgb_to_linear((0.72, 0.88, 1.0))

    bpy.ops.object.light_add(type='SUN', location=(0.0, 3.0, 3.2), rotation=(math.radians(-45), 0.0, math.radians(180)))
    rim = bpy.context.active_object
    rim.data.energy = 2.5
    rim.data.color = srgb_to_linear((0.95, 0.80, 0.40))

    head_bone_pose = arm.pose.bones.get("mixamorig:Head")
    head_world_pos = (arm.matrix_world @ head_bone_pose.head) if head_bone_pose else mathutils.Vector((0.0, 0.0, 1.68))
    body_target_pos = mathutils.Vector((head_world_pos.x, head_world_pos.y, 1.04))

    bpy.ops.object.empty_add(type="PLAIN_AXES", location=body_target_pos)
    target = bpy.context.active_object

    bpy.ops.object.camera_add(location=(body_target_pos.x + 0.28, body_target_pos.y - 2.48, body_target_pos.z + 0.20))
    cam = bpy.context.active_object
    cam.data.lens = 48
    scene.camera = cam

    track = cam.constraints.new(type="TRACK_TO")
    track.target = target
    track.track_axis = "TRACK_NEGATIVE_Z"
    track.up_axis = "UP_Y"

    scene.render.resolution_x = 960
    scene.render.resolution_y = 1200
    scene.render.filepath = os.path.join(PREVIEW_DIR, out_filename)
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    # CONCEITO 1: DIVINDADE ALUCARD IMPERIAL (Castlevania Carmesim & Obsidiana + Símbolo de Ouros Dourado ♦ + Calça e Botas Van Helsing Pretas/Ouro)
    render_hero_deity_concept_variant(
        "hero_concept_01_castlevania_alucard_deity.png",
        skin_rgb=(0.86, 0.80, 0.78),
        accent_blue_rgb=(0.12, 0.78, 1.0),
        iris_rgb=(0.08, 0.75, 1.0),
        cape_rgb=(0.45, 0.05, 0.08),
        slot1_colors=((0.08, 0.09, 0.12), (0.24, 0.26, 0.32)),
        slot2_colors=((0.22, 0.04, 0.06), (0.42, 0.08, 0.11)),
        pants_rgb=(0.10, 0.11, 0.14),
        boots_rgb=(0.12, 0.10, 0.10),
        gold_rgb=(0.98, 0.78, 0.24),
        cyan_rgb=(0.10, 0.90, 1.0)
    )

    # CONCEITO 2: DIVINDADE ARCONTE SOLAR VAN HELSING (Pele Dourada Celestial, Armadura Titânio Branco-Pérola & Ouro Solar, Capa Azul-Meia-Noite com Ouros Dourado ♦, Calça de Couro Escuro e Botas Blindadas)
    render_hero_deity_concept_variant(
        "hero_concept_02_solar_archon_vanhelsing.png",
        skin_rgb=(0.88, 0.76, 0.66),
        accent_blue_rgb=(0.10, 0.85, 1.0),
        iris_rgb=(0.15, 0.88, 1.0),
        cape_rgb=(0.06, 0.14, 0.30),
        slot1_colors=((0.26, 0.30, 0.38), (0.86, 0.90, 0.96)),
        slot2_colors=((0.10, 0.14, 0.22), (0.20, 0.28, 0.42)),
        pants_rgb=(0.12, 0.14, 0.18),
        boots_rgb=(0.16, 0.13, 0.11),
        gold_rgb=(1.00, 0.80, 0.26),
        cyan_rgb=(0.15, 0.95, 1.0)
    )

    # CONCEITO 3: DIVINDADE ASTRAL MÍSTICA (Pele Azul-Prateada Celestial Etérea, Armadura Prata Escovada & Ametista Real com Ouro Antigo, Capa Violeta-Obsidiana Esfarrapada com Ouros Dourado ♦, Botas Van Helsing)
    render_hero_deity_concept_variant(
        "hero_concept_03_astral_shaman_lord.png",
        skin_rgb=(0.74, 0.85, 0.95),
        accent_blue_rgb=(0.20, 0.92, 1.0),
        iris_rgb=(0.25, 0.95, 1.0),
        cape_rgb=(0.18, 0.06, 0.28),
        slot1_colors=((0.14, 0.12, 0.22), (0.74, 0.80, 0.90)),
        slot2_colors=((0.12, 0.07, 0.18), (0.28, 0.14, 0.38)),
        pants_rgb=(0.11, 0.10, 0.16),
        boots_rgb=(0.13, 0.12, 0.18),
        gold_rgb=(0.96, 0.76, 0.28),
        cyan_rgb=(0.20, 0.96, 1.0)
    )

    print("[BLENDER AAA] Rosto Anatomico Divino Suavizado + Joelheiras de Ouros Dourado + 3 Conceitos renderizados!")
