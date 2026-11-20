import bpy
import bmesh
import math
import mathutils
import os
import glob
import numpy as np

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3.21 LTS — V3 MASTERPIECE AAA:
# RECONSTRUÇÃO COMPLETA DOS PROTAGONISTAS MASCULINO E FEMININO:
# - USA AS TEXTURAS PBR REAIS GERADAS NO GOOGLE FLOW (`FlowAssets/HeroTextures/`)
#   convertidas automaticamente em Albedo 1024x1024 + Normal Maps 512x512 tangentes!
# - MÁSCARAS CYBERPUNK FUTURISTAS PRIMITIVAS (SEM ROSTO HUMANO):
#   * Masculino: Máscara angular Titânio-Pérola + Obsidiana + Filigrana Ouro +
#     2 fendas ópticas Ciano + 3º Olho circular em moldura losango Ouro +
#     Diadema + 10 Penas Cristal Ciano SEPARADAS em leque aberto + ear-nodes!
#   * Feminino: Máscara elegante Titânio-Marfim + recortes Obsidiana + Filigrana Ouro +
#     2 olhos amendoados Ciano + 3º Olho losango vertical Ciano + Capuz-Coroa
#     pontiagudo com dupla borda Ouro + 10 Lâminas Cristal Ciano SEPARADAS!
# - ARMADURA CASTLEVANIA-CYBERPUNK FIEL AO PRINT:
#   * Colarinho alto aberto em V + Ombreiras aladas pontiagudas em 3 camadas +
#     Peitoral esculpido + Costelas em V de Ouro/Titânio sobre Cota Hexagonal +
#     Tassets pontiagudos em escudo + Cinturão diagonal + Braceletes com Safira +
#     Botas Van Helsing com fivelas + Capa com dobras reais por baixo das ombreiras + ♦!
# - 100% compatível com o esqueleto Mixamo Humanoid (78 ossos) e as 188 animações!
# ==============================================================================

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
BASE_FBX = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters", "Backup_Hero_Male_Base_prev.fbx")
FLOW_TEX_DIR = os.path.join(PROJECT_ROOT, "FlowAssets", "HeroTextures")
UNITY_PBR_FALLBACK = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Textures", "PBR")
HERO_TEX_OUT_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Textures", "HeroPBR")
CHAR_OUT_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters")
BLEND_OUT_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters")
ARTIFACT_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24"
PREVIEW_WORKSPACE_DIR = os.path.join(PROJECT_ROOT, "FlowAssets", "Previews")


def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)


def find_flow_tex(prefixes, fallback_pbr=None):
    for pref in prefixes:
        matches = sorted(glob.glob(os.path.join(FLOW_TEX_DIR, pref + "*")))
        if matches:
            return matches[0]
    if fallback_pbr:
        p = os.path.join(UNITY_PBR_FALLBACK, fallback_pbr)
        if os.path.exists(p):
            return p
    return None


def prepare_pbr_texture_set():
    """
    Processa todas as texturas do Google Flow em:
    - Albedo 1024x1024 PNG limpo
    - Normal Map tangente 512x512 PNG (calculado via filtro Sobel em numpy!)
    Salva tudo em `Assets/Resources/Models/Characters/Textures/HeroPBR/` para uso
    simultâneo no Blender Eevee e na Unity URP!
    """
    os.makedirs(HERO_TEX_OUT_DIR, exist_ok=True)
    sources = {
        "mask":       find_flow_tex(["Alien_deity_ceremonial_mask", "Futuristic_alien_ceremonial_mask"], "mat_titanium_hull.jpg"),
        "cocar":      find_flow_tex(["Woven_ceremonial_fabric_armor"], "mat_titanium_hull.jpg"),
        "crystal":    find_flow_tex(["Cyan_alien_techno-crystal", "Cyan_techno_crystal"], "mat_crystal_energy.jpg"),
        "titanium":   find_flow_tex(["White_titanium_armor_plating", "Titanium_armor_plating"], "mat_titanium_hull.jpg"),
        "gold":       find_flow_tex(["Gold_metallic_armor_trim"], "mat_copper_roof.jpg"),
        "hexmesh":    find_flow_tex(["Hexagonal_tactical_chainmail"], "mat_gunmetal_steel.jpg"),
        "sapphire":   find_flow_tex(["Sapphire_armored_crystal_glass", "Sapphire_crystal_glass"], "mat_crystal_energy.jpg"),
        "leather":    find_flow_tex(["Dark_tactical_ballistic_leather", "Tactical_leather_and_combat"], "mat_slate_armor.jpg"),
        "boots":      find_flow_tex(["Gunmetal_tactical_boot_armor", "Dark_tactical_boot_armor"], "mat_gunmetal_steel.jpg"),
        "cape":       find_flow_tex(["Tactical_leather_and_combat", "Dark_tactical_ballistic_leather"], "mat_fabric_royal.jpg"),
    }

    pbr_paths = {}
    for key, src_path in sources.items():
        if not src_path or not os.path.exists(src_path):
            continue
        albedo_out = os.path.join(HERO_TEX_OUT_DIR, f"hero_pbr_{key}_albedo.png")
        normal_out = os.path.join(HERO_TEX_OUT_DIR, f"hero_pbr_{key}_normal.png")

        if not (os.path.exists(albedo_out) and os.path.exists(normal_out)):
            img = bpy.data.images.load(src_path, check_existing=False)
            # 1. Salva Albedo 1024x1024
            img.scale(1024, 1024)
            img.filepath_raw = albedo_out
            img.file_format = 'PNG'
            img.save()

            # 2. Gera Normal Map Tangente 512x512 via Sobel
            img.scale(512, 512)
            w, h = 512, 512
            arr = np.array(img.pixels[:], dtype=np.float32).reshape((h, w, 4))
            gray = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]

            gx = (
                -1.0 * np.roll(np.roll(gray, 1, axis=0), 1, axis=1)
                + 1.0 * np.roll(np.roll(gray, 1, axis=0), -1, axis=1)
                - 2.0 * np.roll(gray, 1, axis=1)
                + 2.0 * np.roll(gray, -1, axis=1)
                - 1.0 * np.roll(np.roll(gray, -1, axis=0), 1, axis=1)
                + 1.0 * np.roll(np.roll(gray, -1, axis=0), -1, axis=1)
            )
            gy = (
                -1.0 * np.roll(np.roll(gray, 1, axis=0), 1, axis=1)
                - 2.0 * np.roll(gray, 1, axis=0)
                - 1.0 * np.roll(np.roll(gray, 1, axis=0), -1, axis=1)
                + 1.0 * np.roll(np.roll(gray, -1, axis=0), 1, axis=1)
                + 2.0 * np.roll(gray, -1, axis=0)
                + 1.0 * np.roll(np.roll(gray, -1, axis=0), -1, axis=1)
            )

            strength = 2.4 if key in ("hexmesh", "gold", "cocar", "mask") else 1.5
            nx = -gx * strength
            ny = -gy * strength
            nz = np.ones_like(gray)
            inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
            norm_rgba = np.ones((h, w, 4), dtype=np.float32)
            norm_rgba[:, :, 0] = (nx * inv_len) * 0.5 + 0.5
            norm_rgba[:, :, 1] = (ny * inv_len) * 0.5 + 0.5
            norm_rgba[:, :, 2] = (nz * inv_len) * 0.5 + 0.5

            n_img = bpy.data.images.new(f"tmp_norm_{key}", width=w, height=h, alpha=False)
            n_img.pixels[:] = norm_rgba.ravel()
            n_img.filepath_raw = normal_out
            n_img.file_format = 'PNG'
            n_img.save()

            bpy.data.images.remove(n_img)
            bpy.data.images.remove(img)

        pbr_paths[key] = (albedo_out, normal_out)
    return pbr_paths


def make_pbr_tex_mat(
    name, pbr_pair, tint_rgb=(1.0, 1.0, 1.0), tint_mix=0.20,
    uv_scale=2.0, roughness=0.26, metallic=0.80, normal_strength=0.65,
    emission_rgb=None, emission_strength=0.0
):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial"); out.location = (720, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (400, 0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if pbr_pair and os.path.exists(pbr_pair[0]):
        tc = nodes.new("ShaderNodeTexCoord"); tc.location = (-620, 0)
        mp = nodes.new("ShaderNodeMapping"); mp.location = (-420, 0)
        mp.inputs["Scale"].default_value = (uv_scale, uv_scale, uv_scale)
        links.new(tc.outputs["UV"], mp.inputs["Vector"])

        tex_alb = nodes.new("ShaderNodeTexImage"); tex_alb.location = (-160, 180)
        img_a = bpy.data.images.load(pbr_pair[0], check_existing=True)
        tex_alb.image = img_a
        links.new(mp.outputs["Vector"], tex_alb.inputs["Vector"])

        if tint_mix > 0.001:
            mix = nodes.new("ShaderNodeMixRGB"); mix.location = (140, 180)
            mix.blend_type = 'MIX'
            mix.inputs["Fac"].default_value = tint_mix
            mix.inputs["Color2"].default_value = (*srgb_to_linear(tint_rgb), 1.0)
            links.new(tex_alb.outputs["Color"], mix.inputs["Color1"])
            links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])
        else:
            links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

        if pbr_pair[1] and os.path.exists(pbr_pair[1]):
            tex_n = nodes.new("ShaderNodeTexImage"); tex_n.location = (-160, -180)
            img_n = bpy.data.images.load(pbr_pair[1], check_existing=True)
            img_n.colorspace_settings.name = 'Non-Color'
            tex_n.image = img_n
            links.new(mp.outputs["Vector"], tex_n.inputs["Vector"])

            nmap = nodes.new("ShaderNodeNormalMap"); nmap.location = (140, -180)
            nmap.inputs["Strength"].default_value = normal_strength
            links.new(tex_n.outputs["Color"], nmap.inputs["Color"])
            links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    else:
        bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(tint_rgb), 1.0)

    if emission_rgb and emission_strength > 0.0:
        if pbr_pair and os.path.exists(pbr_pair[0]):
            # Conecta a própria textura de cristal na emissão para preservar TODAS as facetas brilhantes!
            em_mix = nodes.new("ShaderNodeMixRGB"); em_mix.location = (180, -20)
            em_mix.blend_type = 'MULTIPLY'
            em_mix.inputs["Fac"].default_value = 0.65
            em_mix.inputs["Color2"].default_value = (*srgb_to_linear(emission_rgb), 1.0)
            links.new(tex_alb.outputs["Color"], em_mix.inputs["Color1"])
            links.new(em_mix.outputs["Color"], bsdf.inputs["Emission"])
        else:
            bsdf.inputs["Emission"].default_value = (*srgb_to_linear(emission_rgb), 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def apply_box_uvs(mesh, scale=2.2, world_mat=None):
    """Gera UVs cúbicos/triplanares em ESPAÇO MUNDO (corrige escala 0.01 do Ch05 Mixamo!)."""
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv_layer = bm.loops.layers.uv.verify()
    rot_m = world_mat.to_3x3() if world_mat is not None else None
    for f in bm.faces:
        n = (rot_m @ f.normal).normalized() if rot_m is not None else f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = (world_mat @ loop.vert.co) if world_mat is not None else loop.vert.co
            if ax >= ay and ax >= az:
                u, v = co.y * scale, co.z * scale
            elif ay >= ax and ay >= az:
                u, v = co.x * scale, co.z * scale
            else:
                u, v = co.x * scale, co.y * scale
            loop[uv_layer].uv = (u, v)
    bm.to_mesh(mesh)
    bm.free()


def parent_world_to_bone(obj, arm_obj, bone_name):
    world_mat = obj.matrix_world.copy()
    obj.parent = arm_obj
    obj.parent_type = 'BONE'
    obj.parent_bone = bone_name
    pb = arm_obj.pose.bones[bone_name]
    bone_tail_mat = arm_obj.matrix_world @ pb.matrix @ mathutils.Matrix.Translation((0.0, (pb.tail - pb.head).length, 0.0))
    obj.matrix_parent_inverse = bone_tail_mat.inverted()
    obj.matrix_world = world_mat


def finalize_bone_mesh(name, bm, mat, arm_obj, bone_name, auto_smooth_deg=50.0, subsurf_lvl=0, uv_scale=3.0):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    apply_box_uvs(mesh, scale=uv_scale)
    for p in mesh.polygons:
        p.use_smooth = True
    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(auto_smooth_deg)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if subsurf_lvl > 0:
        mod = obj.modifiers.new(name="Subsurf", type='SUBSURF')
        mod.levels = subsurf_lvl
        mod.render_levels = subsurf_lvl
    parent_world_to_bone(obj, arm_obj, bone_name)
    return obj


def add_box(bm, center, size, euler_deg=(0.0, 0.0, 0.0)):
    mat = (
        mathutils.Matrix.Translation(center)
        @ mathutils.Euler(tuple(math.radians(a) for a in euler_deg), 'XYZ').to_matrix().to_4x4()
        @ mathutils.Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    )
    bmesh.ops.create_cube(bm, size=1.0, matrix=mat)


def add_cyl(bm, center, r1, r2, depth, sides=18, euler_deg=(0.0, 0.0, 0.0)):
    mat = (
        mathutils.Matrix.Translation(center)
        @ mathutils.Euler(tuple(math.radians(a) for a in euler_deg), 'XYZ').to_matrix().to_4x4()
    )
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=r1, radius2=r2, depth=depth, matrix=mat)


def add_curved_plate(bm, rows_pts, thickness=0.012, dir_vec=(0.0, -1.0, 0.0)):
    """Constrói uma placa de armadura curva com espessura real e bordas chanfradas."""
    dv = mathutils.Vector(dir_vec).normalized() * thickness
    n_r = len(rows_pts)
    n_c = len(rows_pts[0])
    vf = [[bm.verts.new(p) for p in row] for row in rows_pts]
    vb = [[bm.verts.new(mathutils.Vector(p) - dv) for p in row] for row in rows_pts]
    for r in range(n_r - 1):
        for c in range(n_c - 1):
            bm.faces.new((vf[r][c], vf[r][c + 1], vf[r + 1][c + 1], vf[r + 1][c]))
            bm.faces.new((vb[r][c + 1], vb[r][c], vb[r + 1][c], vb[r + 1][c + 1]))
    # Bordas perimetrais
    for c in range(n_c - 1):
        bm.faces.new((vb[0][c], vb[0][c + 1], vf[0][c + 1], vf[0][c]))
        bm.faces.new((vf[-1][c], vf[-1][c + 1], vb[-1][c + 1], vb[-1][c]))
    for r in range(n_r - 1):
        bm.faces.new((vf[r][0], vb[r][0], vb[r + 1][0], vf[r + 1][0]))
        bm.faces.new((vb[r][-1], vf[r][-1], vf[r + 1][-1], vb[r + 1][-1]))


def add_crystal_blade(bm, base_pos, direction, length, width, thickness):
    """Pena/lâmina de Tecno-Cristal Ciano facetada com 6 faces nítidas (estilo quartzo lapidado do print!)."""
    d = mathutils.Vector(direction).normalized()
    ref = mathutils.Vector((0.0, -1.0, 0.0)) if abs(d.y) < 0.9 else mathutils.Vector((1.0, 0.0, 0.0))
    side = d.cross(ref).normalized()
    fwd = side.cross(d).normalized()
    p0 = mathutils.Vector(base_pos)

    sections = [
        (0.00, width * 0.34, thickness * 0.65),
        (0.18, width * 0.80, thickness * 1.00),
        (0.62, width * 1.00, thickness * 0.90),
        (0.84, width * 0.58, thickness * 0.55),
    ]
    rings = []
    for t, w, th in sections:
        c = p0 + d * (length * t)
        rings.append([
            bm.verts.new(c + side * w),
            bm.verts.new(c + side * (w * 0.45) + fwd * th),
            bm.verts.new(c - side * (w * 0.45) + fwd * th),
            bm.verts.new(c - side * w),
            bm.verts.new(c - side * (w * 0.45) - fwd * th),
            bm.verts.new(c + side * (w * 0.45) - fwd * th),
        ])
    tip = bm.verts.new(p0 + d * length)
    for i in range(len(rings) - 1):
        rA, rB = rings[i], rings[i + 1]
        for k in range(6):
            nk = (k + 1) % 6
            bm.faces.new((rA[k], rA[nk], rB[nk], rB[k]))
    bm.faces.new(reversed(rings[0]))
    for k in range(6):
        nk = (k + 1) % 6
        bm.faces.new((rings[-1][k], rings[-1][nk], tip))


def add_concave_diamond_plate(bm_gold, bm_dark, center, rw, rh, depth, facing_y=1.0, pitch_deg=0.0):
    cx, cy, cz = center
    rot = mathutils.Euler((math.radians(pitch_deg), 0.0, 0.0), 'XYZ').to_matrix()

    def build_dia(bm, sw, sh, y_off, thick):
        w, h = rw * sw, rh * sh
        n_arc = 5
        pts = []
        corners = [(0.0, h), (w, 0.0), (0.0, -h), (-w, 0.0)]
        for ci in range(4):
            pA, pB = corners[ci], corners[(ci + 1) % 4]
            for s in range(n_arc):
                t = s / float(n_arc)
                mx = pA[0] * (1.0 - t) + pB[0] * t
                mz = pA[1] * (1.0 - t) + pB[1] * t
                curve = math.sin(t * math.pi) * 0.12
                pts.append((mx * (1.0 - curve), mz * (1.0 - curve)))
        fr, br = [], []
        for lx, lz in pts:
            vf = rot @ mathutils.Vector((lx, facing_y * (y_off + thick), lz))
            vb = rot @ mathutils.Vector((lx, facing_y * y_off, lz))
            fr.append(bm.verts.new((cx + vf.x, cy + vf.y, cz + vf.z)))
            br.append(bm.verts.new((cx + vb.x, cy + vb.y, cz + vb.z)))
        cf = rot @ mathutils.Vector((0.0, facing_y * (y_off + thick * 1.2), 0.0))
        cb = rot @ mathutils.Vector((0.0, facing_y * y_off, 0.0))
        vfc = bm.verts.new((cx + cf.x, cy + cf.y, cz + cf.z))
        vbc = bm.verts.new((cx + cb.x, cy + cb.y, cz + cb.z))
        n = len(pts)
        for i in range(n):
            ni = (i + 1) % n
            bm.faces.new((fr[i], fr[ni], vfc))
            bm.faces.new((br[ni], br[i], vbc))
            bm.faces.new((br[i], br[ni], fr[ni], fr[i]))

    build_dia(bm_gold, 1.00, 1.00, 0.0, depth * 0.55)
    build_dia(bm_dark, 0.72, 0.72, depth * 0.45, depth * 0.42)
    build_dia(bm_gold, 0.46, 0.46, depth * 0.78, depth * 0.45)


def add_upright_diamond_gem(bm, center, rw, rh, depth, facing_y=-1.0, tilt_x_deg=0.0):
    """Cria uma joia losango 100% SIMÉTRICA e RETA (zero rotação torta por Euler!)."""
    cx, cy, cz = center
    rot = mathutils.Euler((math.radians(tilt_x_deg), 0.0, 0.0), 'XYZ').to_matrix()
    corners = [(0.0, rh), (rw, 0.0), (0.0, -rh), (-rw, 0.0)]
    back_v = []
    mid_v = []
    for lx, lz in corners:
        vb = rot @ mathutils.Vector((lx, 0.0, lz))
        vm = rot @ mathutils.Vector((lx * 0.72, facing_y * depth * 0.55, lz * 0.72))
        back_v.append(bm.verts.new((cx + vb.x, cy + vb.y, cz + vb.z)))
        mid_v.append(bm.verts.new((cx + vm.x, cy + vm.y, cz + vm.z)))
    apex_off = rot @ mathutils.Vector((0.0, facing_y * depth, 0.0))
    apex = bm.verts.new((cx + apex_off.x, cy + apex_off.y, cz + apex_off.z))
    for i in range(4):
        ni = (i + 1) % 4
        bm.faces.new((back_v[i], back_v[ni], mid_v[ni], mid_v[i]))
        bm.faces.new((mid_v[i], mid_v[ni], apex))
    bm.faces.new(reversed(back_v))


def build_cyberpunk_primitive_mask_and_cocar(arm_obj, is_female, m_mask, m_cocar, m_ti, m_gold, m_obs, m_cyan, m_glow_eye):
    """
    ESCULPE A MÁSCARA CYBERPUNK FUTURISTA PRIMITIVA (ZERO ROSTO HUMANO!) + COCAR COM 10 PENAS SEPARADAS
    100% fiel às 2 referências enviadas pelo usuário:
    - Feminina: Capuz-Coroa pontiagudo + Máscara marfim-obsidiana + filigrana ouro +
      2 olhos amendoados ciano + 3º olho losango vertical ciano + 10 lâminas cristal separadas!
    - Masculina: Capacete/Máscara angular branca-obsidiana + ear-nodes + pescoço cibernético +
      2 fendas ópticas ciano + 3º olho circular em moldura losango ouro + Diadema + 10 penas separadas!
    """
    cx, cy, cz = 0.0, -0.048, 1.725

    # 1. CRÂNIO / CAPACETE INTERNO EM OBSIDIANA ANODIZADA + PESCOÇO CIBERNÉTICO
    bm_obs = bmesh.new()
    # Esfera craniana esculpida (formato anatômico elegante com queixo afunilado!)
    bmesh.ops.create_uvsphere(bm_obs, u_segments=28, v_segments=20, radius=1.0)
    for v in bm_obs.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        # Esculpe o formato exato de uma cabeça/capacete nobre sem traços humanos moles
        rx = 0.078 if is_female else 0.083
        ry = 0.098 if is_female else 0.104
        rz = 0.114 if is_female else 0.118
        # Afunila a mandíbula/queixo para frente e em V elegante (como nas 2 máscaras!)
        if z < 0.0:
            t_chin = min(1.0, -z)
            rx *= (1.0 - 0.44 * (t_chin ** 1.25))
            if y < 0.0:
                ry *= (1.0 - 0.10 * t_chin)
        # Projeção suave da crista central da máscara na frente (-Y)
        if y < -0.25:
            ridge = max(0.0, 1.0 - abs(x) * 2.2) * (0.012 if not is_female else 0.008)
            y_out = y * ry - ridge
        else:
            y_out = y * ry
        v.co = mathutils.Vector((x * rx + cx, y_out + cy, z * rz + cz))

    # Pescoço cibernético escuro com anéis/hastes ligando a máscara ao colarinho
    add_cyl(bm_obs, (cx, cy + 0.025, 1.600), 0.056 if is_female else 0.062, 0.050 if is_female else 0.056, 0.105, sides=18)
    for sx in (-1.0, 1.0):
        # Pistões/hastes laterais do pescoço cibernético (como no perfil masculino!)
        add_cyl(bm_obs, (sx * 0.045, cy + 0.005, 1.595), 0.011, 0.009, 0.095, sides=10, euler_deg=(12, sx * -10, 0))
        if not is_female:
            # Ear-nodes circulares cibernéticos no capacete masculino!
            add_cyl(bm_obs, (sx * 0.084, cy + 0.008, cz - 0.006), 0.024, 0.020, 0.016, sides=18, euler_deg=(0, 90, 0))

    # 2. FACEPLATE CERIMONIAL ESCULPIDA EM TITÂNIO-PÉROLA + FILIGRANAS EM OURO SOLAR (SEM BOCA, SEM NARINAS!)
    bm_face = bmesh.new()
    bm_gold_m = bmesh.new()
    bm_eyes = bmesh.new()

    # Constrói a placa frontal da máscara acompanhando a curvatura exata da cabeça (com recortes laterais de obsidiana!)
    n_u, n_v = 14, 16
    face_rows = []
    for r in range(n_v + 1):
        tv = r / float(n_v)  # 0 = queixo, 1 = topo testa
        z_norm = -0.96 + tv * 1.76  # -0.96 .. +0.80
        z = cz + z_norm * (0.114 if is_female else 0.118)
        # Largura da faceplate em função da altura (forma oval contínua que acompanha o crânio — ZERO topo reto!)
        if z_norm < 0.0:
            t_ch = -z_norm
            max_ang = math.radians((54.0 if is_female else 58.0) * (1.0 - 0.56 * (t_ch ** 1.25)))
        else:
            # Afina suavemente em arco elíptico até o topo da testa (encaixando dentro do cocar!)
            t_top = min(1.0, z_norm / 0.88)
            max_ang = math.radians((54.0 if is_female else 58.0) * math.sqrt(max(0.04, 1.0 - (t_top ** 2.1) * 0.88)))

        rx = (0.081 if is_female else 0.086) * (1.0 - 0.42 * max(0.0, -z_norm) ** 1.25) * (1.0 - 0.14 * max(0.0, z_norm))
        ry = (0.104 if is_female else 0.110) * (1.0 - 0.10 * max(0.0, -z_norm)) * (1.0 - 0.18 * max(0.0, z_norm) ** 1.8)
        row = []
        for c in range(n_u + 1):
            tu = (c / float(n_u)) * 2.0 - 1.0  # -1..+1
            ang = tu * max_ang
            px = math.sin(ang) * rx
            # Crista frontal suave (nariz escultural minimalista sem narinas!)
            ridge = max(0.0, 1.0 - abs(tu) * 2.1) * (0.014 if not is_female else 0.010) * math.sin(tv * math.pi)
            py = cy - math.cos(ang) * ry - ridge
            # Leve curvatura para cima no centro do topo da testa (arco oval perfeito!)
            z_curved = z + (1.0 - tu * tu) * max(0.0, z_norm) * 0.014
            row.append((px, py, z_curved))
        face_rows.append(row)
    add_curved_plate(bm_face, face_rows, thickness=0.008, dir_vec=(0.0, -1.0, 0.0))

    # Moldura de Ouro Solar acompanhando todo o contorno da faceplate + linhas faciais geométricas primitivas!
    for r in range(n_v):
        for side_idx in (0, -1):
            pA = mathutils.Vector(face_rows[r][side_idx])
            pB = mathutils.Vector(face_rows[r + 1][side_idx])
            mid = (pA + pB) * 0.5 + mathutils.Vector((0.0, -0.002, 0.0))
            diff = pB - pA
            if diff.length > 1e-4:
                q = mathutils.Vector((0, 0, 1)).rotation_difference(diff.normalized())
                m = mathutils.Matrix.Translation(mid) @ q.to_matrix().to_4x4() @ mathutils.Matrix.Diagonal((0.0065, 0.0065, diff.length * 1.12, 1.0))
                bmesh.ops.create_cube(bm_gold_m, size=1.0, matrix=m)

    # Linhas de filigrana dourada simétricas nas maçãs do rosto e arco das sobrancelhas (idênticas às 2 máscaras!)
    for sx in (-1.0, 1.0):
        # Arco dourado sobre o olho e descendo pela bochecha
        add_box(bm_gold_m, (sx * 0.032, cy - 0.106, cz + 0.014), (0.038, 0.006, 0.0045), (0, sx * -12, sx * -16))
        add_box(bm_gold_m, (sx * 0.034, cy - 0.104, cz - 0.012), (0.036, 0.006, 0.0040), (0, sx * 8, sx * -20))
        add_box(bm_gold_m, (sx * 0.044, cy - 0.088, cz - 0.045), (0.005, 0.006, 0.055), (14, sx * 20, sx * -14))
        # Fendas ópticas dos 2 olhos brilhando em Ciano-Safira dentro de recesso escuro!
        eye_z = cz + 0.002
        eye_x = sx * (0.029 if is_female else 0.030)
        eye_y = cy - (0.102 if is_female else 0.107)
        # Moldura escura do olho
        add_box(bm_obs, (eye_x, eye_y + 0.002, eye_z), (0.032, 0.009, 0.014 if is_female else 0.011), (0, sx * -14, sx * -16))
        # Lente óptica luminosa Ciano
        add_box(bm_eyes, (eye_x, eye_y - 0.003, eye_z), (0.024, 0.007, 0.0085 if is_female else 0.0062), (0, sx * -14, sx * -16))

    # 3. O 3º OLHO CRISTALINO NA TESTA — 100% RETO E SIMÉTRICO (usando `add_upright_diamond_gem`, ZERO inclinação torta!)
    e3_y = cy - (0.109 if is_female else 0.114)
    e3_z = cz + 0.044
    if is_female:
        add_upright_diamond_gem(bm_gold_m, (0.0, e3_y + 0.002, e3_z), rw=0.015, rh=0.025, depth=0.009, facing_y=-1.0, tilt_x_deg=-10.0)
        add_upright_diamond_gem(bm_eyes,   (0.0, e3_y - 0.002, e3_z), rw=0.010, rh=0.018, depth=0.009, facing_y=-1.0, tilt_x_deg=-10.0)
        add_box(bm_gold_m, (0.0, e3_y + 0.005, e3_z + 0.029), (0.004, 0.005, 0.024), (-16, 0, 0))
    else:
        add_upright_diamond_gem(bm_gold_m, (0.0, e3_y + 0.002, e3_z), rw=0.019, rh=0.024, depth=0.008, facing_y=-1.0, tilt_x_deg=-10.0)
        add_cyl(bm_gold_m, (0.0, e3_y - 0.002, e3_z), 0.014, 0.013, 0.008, sides=16, euler_deg=(80, 0, 0))
        add_cyl(bm_eyes,   (0.0, e3_y - 0.006, e3_z), 0.010, 0.008, 0.008, sides=12, euler_deg=(80, 0, 0))
        for sx in (-1.0, 1.0):
            add_cyl(bm_gold_m, (sx * 0.088, cy + 0.008, cz - 0.006), 0.020, 0.020, 0.006, sides=16, euler_deg=(0, 90, 0))

    # 4. COCAR CÓSMICO CONTÍNUO (Capuz-Coroa Pontiagudo Feminino vs Diadema Craniano Masculino)
    bm_cocar = bmesh.new()
    bm_cocar_gold = bmesh.new()
    bm_feathers = bmesh.new()

    if is_female:
        ang_min, ang_max = -126.0, 126.0
        n_steps = 30
        y_f, y_b = -0.072, 0.082
    else:
        ang_min, ang_max = -78.0, 78.0
        n_steps = 24
        y_f, y_b = -0.076, 0.030

    c_rings, g_rings, g_outer_rings = [], [], []
    for i in range(n_steps + 1):
        t = i / float(n_steps)
        a = math.radians(ang_min + t * (ang_max - ang_min))
        sa, ca = math.sin(a), math.cos(a)
        peak = (max(0.0, ca) ** 3.2) * (0.036 if is_female else 0.020)
        rx = 0.090 if is_female else 0.086
        rz = (0.112 if is_female else 0.106) + peak
        rad_w = (0.024 if is_female else 0.021) + max(0.0, ca) * 0.009

        ix, iz = sa * rx, cz + ca * rz
        ox, oz = sa * (rx + rad_w), cz + ca * (rz + rad_w)
        c_rings.append([
            bm_cocar.verts.new((ix, cy + y_f + 0.008, iz)),
            bm_cocar.verts.new((ox, cy + y_f + 0.012, oz)),
            bm_cocar.verts.new((ox, cy + y_b, oz + 0.005)),
            bm_cocar.verts.new((ix, cy + y_b, iz)),
        ])
        gw = 0.009
        g_rings.append([
            bm_cocar_gold.verts.new((ix, cy + y_f - 0.002, iz)),
            bm_cocar_gold.verts.new((ix + sa * gw, cy + y_f - 0.004, iz + ca * gw)),
            bm_cocar_gold.verts.new((ix + sa * gw, cy + y_f + 0.012, iz + ca * gw)),
            bm_cocar_gold.verts.new((ix, cy + y_f + 0.010, iz)),
        ])
        # Segunda borda dourada externa CONTÍNUA E SUAVE (zero bloquinhos/dentes!)
        if is_female:
            g_outer_rings.append([
                bm_cocar_gold.verts.new((ox - sa * 0.004, cy + y_f + 0.006, oz - ca * 0.004)),
                bm_cocar_gold.verts.new((ox + sa * 0.007, cy + y_f + 0.006, oz + ca * 0.007)),
                bm_cocar_gold.verts.new((ox + sa * 0.007, cy + y_f + 0.022, oz + ca * 0.007)),
                bm_cocar_gold.verts.new((ox - sa * 0.004, cy + y_f + 0.022, oz - ca * 0.004)),
            ])

    loft_sets = [(c_rings, bm_cocar), (g_rings, bm_cocar_gold)]
    if g_outer_rings:
        loft_sets.append((g_outer_rings, bm_cocar_gold))
    for rings, bm in loft_sets:
        for i in range(len(rings) - 1):
            rA, rB = rings[i], rings[i + 1]
            for k in range(4):
                nk = (k + 1) % 4
                bm.faces.new((rA[k], rA[nk], rB[nk], rB[k]))
        bm.faces.new(reversed(rings[0]))
        bm.faces.new(rings[-1])

    # Casca traseira de Titânio Branco-Pérola (fechando elegantemente a parte de trás do capacete/capuz)
    bmesh.ops.create_uvsphere(
        bm_cocar, u_segments=22, v_segments=14, radius=0.088,
        matrix=mathutils.Matrix.Translation((0.0, cy + 0.022, cz + 0.014)) @ mathutils.Matrix.Diagonal((0.98, 1.06, 1.12, 1.0))
    )
    del_f = [f for f in bm_cocar.faces if all(v.co.y < (cy - 0.025) for v in f.verts) and all(v.co.z < (cz + 0.092) for v in f.verts)]
    if del_f:
        bmesh.ops.delete(bm_cocar, geom=del_f, context='FACES')

    # 5. AS 10 PENAS / LÂMINAS DE TECNO-CRISTAL CIANO INDIVIDUAIS E SEPARADAS EM LEQUE ABERTO!
    #    (Exatamente como nos 2 prints — espaço limpo entre cada pena + soquete de lótus dourado!)
    if is_female:
        # 5 lâminas cristalinas bem espaçadas de cada lado do capuz-coroa (ângulos de 24° até 88°!)
        feather_specs = [
            (24.0, 0.165, 0.016, 0.014),
            (40.0, 0.175, 0.016, 0.018),
            (56.0, 0.162, 0.015, 0.020),
            (72.0, 0.145, 0.014, 0.022),
            (88.0, 0.118, 0.012, 0.024),
        ]
    else:
        # 5 penas de cristal radiantes de cada lado em leque sunburst completo (ângulos de 13° até 84°!)
        feather_specs = [
            (13.0, 0.185, 0.015, -0.006),
            (29.0, 0.195, 0.016, -0.002),
            (46.0, 0.185, 0.016,  0.004),
            (64.0, 0.165, 0.015,  0.010),
            (82.0, 0.140, 0.013,  0.014),
        ]

    for sx in (-1.0, 1.0):
        for ang_deg, flen, fw, y_off in feather_specs:
            rad = math.radians(ang_deg)
            sa, ca = math.sin(rad), math.cos(rad)
            rx_b = 0.116 if is_female else 0.106
            rz_b = 0.132 if is_female else 0.124
            bx = sx * sa * rx_b
            by = cy + y_off
            bz = cz + ca * rz_b
            fdir = (sx * sa, 0.24, ca)
            add_crystal_blade(bm_feathers, (bx, by, bz), fdir, flen, fw, 0.0075)
            # Soquete dourado lapidado na base de cada pena
            add_cyl(bm_cocar_gold, (bx, by, bz), 0.013, 0.008, 0.024, sides=8, euler_deg=(-14.0, sx * ang_deg, 0.0))

    finalize_bone_mesh("Hero_Mask_ObsidianHelmet", bm_obs, m_obs, arm_obj, "mixamorig:Head", auto_smooth_deg=55.0, uv_scale=4.0)
    finalize_bone_mesh("Hero_Mask_CeremonialFaceplate", bm_face, m_mask, arm_obj, "mixamorig:Head", auto_smooth_deg=60.0, subsurf_lvl=1, uv_scale=3.8)
    finalize_bone_mesh("Hero_Mask_GoldFiligree", bm_gold_m, m_gold, arm_obj, "mixamorig:Head", auto_smooth_deg=45.0, uv_scale=5.0)
    finalize_bone_mesh("Hero_Mask_OpticEyesAnd3rdEye", bm_eyes, m_glow_eye, arm_obj, "mixamorig:Head", auto_smooth_deg=35.0, uv_scale=5.0)
    finalize_bone_mesh("Hero_Cocar_WovenCrown", bm_cocar, m_cocar, arm_obj, "mixamorig:Head", auto_smooth_deg=58.0, subsurf_lvl=1, uv_scale=4.2)
    finalize_bone_mesh("Hero_Cocar_GoldRim", bm_cocar_gold, m_gold, arm_obj, "mixamorig:Head", auto_smooth_deg=48.0, uv_scale=5.0)
    finalize_bone_mesh("Hero_Cocar_CyanCrystalFeathers", bm_feathers, m_cyan, arm_obj, "mixamorig:Head", auto_smooth_deg=20.0, uv_scale=4.0)


def extract_skinned_shell(source_ch, name, predicate_fn, mat, thickness=0.012, inflate=0.006, uv_scale=3.5):
    armor_obj = source_ch.copy()
    armor_obj.data = source_ch.data.copy()
    armor_obj.name = name
    bpy.context.collection.objects.link(armor_obj)

    mw = armor_obj.matrix_world
    bm = bmesh.new()
    bm.from_mesh(armor_obj.data)
    del_f = [f for f in bm.faces if not predicate_fn(sum((mw @ v.co for v in f.verts), mathutils.Vector()) / len(f.verts))]
    if del_f:
        bmesh.ops.delete(bm, geom=del_f, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
    if len(bm.faces) == 0:
        bm.free()
        bpy.data.objects.remove(armor_obj, do_unlink=True)
        return None

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.42, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    w2l_rot = mw.to_3x3().inverted()
    for v in bm.verts:
        wn = (mw.to_3x3() @ v.normal).normalized()
        v.co += w2l_rot @ (wn * inflate)
    bm.to_mesh(armor_obj.data)
    bm.free()

    apply_box_uvs(armor_obj.data, scale=uv_scale)
    armor_obj.data.materials.clear()
    armor_obj.data.materials.append(mat)
    for p in armor_obj.data.polygons:
        p.use_smooth = True
    armor_obj.data.use_auto_smooth = True
    armor_obj.data.auto_smooth_angle = math.radians(56.0)

    sol = armor_obj.modifiers.new(name="Solidify", type='SOLIDIFY')
    sol.thickness = thickness
    sol.offset = 1.0
    sol.use_even_offset = True
    return armor_obj


def build_castlevania_armor_v3(arm_obj, ch_obj, is_female, m_ti, m_gold, m_obs, m_saph, m_cyan, m_glow, m_boots, m_cape):
    """
    V4 — ZERO CORTES SERRILHADOS!
    TODAS as placas de armadura são esculpidas parametricamente com curvas suaves,
    bordas chanfradas contínuas de Ouro Solar e UVs nítidos das texturas reais do Flow:
    - Peitoral esculpido anatômico em Titânio + borda contínua Ouro + Núcleo Ciano (reto!)
    - Costelas em V suaves sobre a Cota Hexagonal do abdômen (100% nítida!)
    - Colarinho alto aberto em V + Gema Safira nas costas
    - Ombreiras aladas pontiagudas em 3 camadas suaves + Safira
    - Braceletes cônicos esculpidos nos antebraços + Gema Safira + Punhos Ouro
    - Cinturão tático + Tira diagonal + Tassets pontiagudos em escudo
    - Joelheiras pontiagudas + Caneleiras curvas Van Helsing + Fenda Ciano + Fivelas
    - Capa de tecido carvão com dobras profundas por baixo das ombreiras + Ouros Dourado ♦!
    """
    # 1. PEITORAL ESCULPIDO SUAVE + BORDA DE OURO SOLAR CONTÍNUA (`mixamorig:Spine2`)
    bm_ch_ti, bm_ch_g = bmesh.new(), bmesh.new()
    n_u, n_v = 14, 8
    ch_w = 0.215 if is_female else 0.232
    ch_y = -0.178 if is_female else -0.168
    chest_rows = []
    for r in range(n_v + 1):
        tv = r / float(n_v)  # 0 = base em V do peitoral, 1 = clavícula
        row = []
        for c in range(n_u + 1):
            tu = (c / float(n_u)) * 2.0 - 1.0  # -1..+1
            au = abs(tu)
            # Curva em V elegante na base do peitoral + abertura em V no pescoço
            z_bot = 1.325 + (au ** 1.35) * 0.060
            z_top = 1.535 + (au ** 1.2) * 0.032
            z = z_bot + tv * (z_top - z_bot)
            # Largura expandindo do esterno para o peito superior cobrindo 100% os peitorais!
            w_scale = 0.82 + 0.28 * tv
            px = tu * ch_w * w_scale
            # Curvatura cilíndrica generosa abraçando 100% o peitoral/busto sem nenhum clipping!
            base_y = ch_y + (au ** 1.95) * 0.132
            pec_bump = math.sin(tv * math.pi) * (1.0 - min(1.0, abs(au - 0.36) / 0.45)) * (0.042 if is_female else 0.024)
            py = base_y - max(0.0, pec_bump)
            row.append((px, py, z))
        chest_rows.append(row)
    add_curved_plate(bm_ch_ti, chest_rows, thickness=0.014, dir_vec=(0.0, -1.0, 0.0))

    # Borda de Ouro Solar CONTÍNUA acompanhando o contorno superior e inferior do peitoral (ZERO dentes!)
    for edge_row, dz_off in [(chest_rows[0], -0.004), (chest_rows[-1], 0.004)]:
        g_rows = [
            [(p[0], p[1] - 0.005, p[2] + dz_off - 0.009) for p in edge_row],
            [(p[0], p[1] - 0.005, p[2] + dz_off + 0.009) for p in edge_row],
        ]
        add_curved_plate(bm_ch_g, g_rows, thickness=0.010, dir_vec=(0.0, -1.0, 0.0))

    # Placa dorsal superior elegante (atrás dos ombros, onde encaixa a capa!)
    back_rows = [
        [(-ch_w * 0.85, 0.095, 1.38), (0.0, 0.125, 1.38), (ch_w * 0.85, 0.095, 1.38)],
        [(-ch_w * 0.95, 0.092, 1.535), (0.0, 0.120, 1.545), (ch_w * 0.95, 0.092, 1.535)],
    ]
    add_curved_plate(bm_ch_ti, back_rows, thickness=0.014, dir_vec=(0.0, 1.0, 0.0))

    finalize_bone_mesh("Hero_V3_UpperPectoralTi", bm_ch_ti, m_ti, arm_obj, "mixamorig:Spine2", subsurf_lvl=1, uv_scale=3.2)
    finalize_bone_mesh("Hero_V3_ChestGoldFiligree", bm_ch_g, m_gold, arm_obj, "mixamorig:Spine2", subsurf_lvl=1, uv_scale=4.8)

    # 2. COSTELAS EM V (CHEVRON) SUAVES SOBRE A COTA HEXAGONAL DO ABDÔMEN (`mixamorig:Spine1`)
    bm_rib_ti, bm_rib_g = bmesh.new(), bmesh.new()
    rib_y = -0.172 if is_female else -0.168
    rib_w = 0.145 if is_female else 0.165
    for rz_c in (1.262, 1.190):
        r_pts = [[], []]
        for s in range(11):
            u = (s / 10.0) * 2.0 - 1.0
            px = u * rib_w
            py = rib_y + (u * u) * 0.065
            pz = rz_c + abs(u) * 0.052
            r_pts[0].append((px, py, pz - 0.013))
            r_pts[1].append((px, py, pz + 0.013))
        add_curved_plate(bm_rib_ti, r_pts, thickness=0.010, dir_vec=(0.0, -1.0, 0.0))
        g_pts = [[(p[0], p[1] - 0.004, p[2] + 0.008) for p in r_pts[1]], [(p[0], p[1] - 0.004, p[2] + 0.015) for p in r_pts[1]]]
        add_curved_plate(bm_rib_g, g_pts, thickness=0.008, dir_vec=(0.0, -1.0, 0.0))
    finalize_bone_mesh("Hero_V3_AbdomenChevronTi", bm_rib_ti, m_ti, arm_obj, "mixamorig:Spine1", subsurf_lvl=1, uv_scale=4.0)
    finalize_bone_mesh("Hero_V3_AbdomenChevronGold", bm_rib_g, m_gold, arm_obj, "mixamorig:Spine1", subsurf_lvl=1, uv_scale=5.2)

    # 3. COLARINHO ALTO ARISTOCRÁTICO ABERTO EM V NA FRENTE (`mixamorig:Spine2`)
    bm_col_ti, bm_col_g, bm_col_s = bmesh.new(), bmesh.new(), bmesh.new()
    n_c = 22
    c_r_bot = 0.088 if is_female else 0.094
    c_r_top = 0.104 if is_female else 0.110
    col_rows = [[], []]
    for i in range(n_c + 1):
        a = math.radians(24.0 + (i / float(n_c)) * 312.0)
        sa, ca = math.sin(a), math.cos(a)
        col_rows[0].append((sa * c_r_bot, -0.018 - ca * c_r_bot, 1.535))
        col_rows[1].append((sa * c_r_top, -0.018 - ca * c_r_top, 1.612))
    add_curved_plate(bm_col_ti, col_rows, thickness=0.010, dir_vec=(0.0, 0.0, -1.0))
    # Borda dourada contínua suave no topo do colarinho
    cg_rows = [
        [(p[0], p[1], p[2] - 0.004) for p in col_rows[1]],
        [(p[0] * 1.03, p[1] * 1.03, p[2] + 0.008) for p in col_rows[1]],
    ]
    add_curved_plate(bm_col_g, cg_rows, thickness=0.012, dir_vec=(0.0, 0.0, -1.0))
    add_upright_diamond_gem(bm_col_s, (0.0, 0.105, 1.532), rw=0.022, rh=0.028, depth=0.012, facing_y=1.0)
    add_upright_diamond_gem(bm_col_g, (0.0, 0.098, 1.532), rw=0.028, rh=0.035, depth=0.010, facing_y=1.0)
    finalize_bone_mesh("Hero_V3_StandingCollarTi", bm_col_ti, m_ti, arm_obj, "mixamorig:Spine2", uv_scale=3.8)
    finalize_bone_mesh("Hero_V3_StandingCollarGold", bm_col_g, m_gold, arm_obj, "mixamorig:Spine2", uv_scale=5.0)
    finalize_bone_mesh("Hero_V3_CollarSapphireGem", bm_col_s, m_saph, arm_obj, "mixamorig:Spine2", uv_scale=5.0)

    # 4. NÚCLEO TECNO-CRISTAL CIANO NO CENTRO DO PEITO — 100% RETO E SIMÉTRICO! (`mixamorig:Spine2`)
    bm_cg, bm_cc, bm_cs = bmesh.new(), bmesh.new(), bmesh.new()
    cy_f = -0.190 if is_female else -0.184
    if is_female:
        add_cyl(bm_cg, (0.0, cy_f, 1.458), 0.036, 0.031, 0.016, sides=20, euler_deg=(90, 0, 0))
        add_cyl(bm_cc, (0.0, cy_f - 0.007, 1.458), 0.024, 0.018, 0.014, sides=20, euler_deg=(90, 0, 0))
        add_upright_diamond_gem(bm_cs, (0.0, cy_f + 0.006, 1.352), rw=0.019, rh=0.028, depth=0.014, facing_y=-1.0)
        add_upright_diamond_gem(bm_cg, (0.0, cy_f + 0.011, 1.352), rw=0.026, rh=0.036, depth=0.012, facing_y=-1.0)
    else:
        add_upright_diamond_gem(bm_cg, (0.0, cy_f + 0.005, 1.445), rw=0.044, rh=0.062, depth=0.016, facing_y=-1.0)
        add_upright_diamond_gem(bm_cc, (0.0, cy_f - 0.003, 1.445), rw=0.030, rh=0.044, depth=0.016, facing_y=-1.0)
    finalize_bone_mesh("Hero_V3_ChestCoreGold", bm_cg, m_gold, arm_obj, "mixamorig:Spine2", uv_scale=5.0)
    finalize_bone_mesh("Hero_V3_ChestCoreCyan", bm_cc, m_glow, arm_obj, "mixamorig:Spine2", uv_scale=4.5)
    if len(bm_cs.verts) > 0:
        finalize_bone_mesh("Hero_V3_ChestSapphire", bm_cs, m_saph, arm_obj, "mixamorig:Spine2", uv_scale=5.0)
    else:
        bm_cs.free()

    # 5. OMBREIRAS ALADAS CURVAS EM 3 CAMADAS SUAVES (`LeftArm`/`RightArm`)
    for sx, bone_arm in [(1.0, "mixamorig:LeftArm"), (-1.0, "mixamorig:RightArm")]:
        bm_pt, bm_pg, bm_ps = bmesh.new(), bmesh.new(), bmesh.new()
        sh_x = sx * (0.178 if is_female else 0.195)
        # Camada 1: Domo principal alado curvado sobre o ombro
        wing_rows = [
            [(sh_x - sx * 0.02, -0.095, 1.525), (sh_x + sx * 0.06, -0.082, 1.562), (sh_x + sx * 0.15, -0.050, 1.540)],
            [(sh_x - sx * 0.02,  0.015, 1.568), (sh_x + sx * 0.07,  0.015, 1.596), (sh_x + sx * 0.18,  0.015, 1.558)],
            [(sh_x - sx * 0.02,  0.118, 1.525), (sh_x + sx * 0.06,  0.105, 1.562), (sh_x + sx * 0.15,  0.075, 1.540)],
        ]
        add_curved_plate(bm_pt, wing_rows, thickness=0.016, dir_vec=(0.0, 0.0, 1.0))
        rim_rows = [
            [(p[0] + sx * 0.005, p[1], p[2] + 0.004) for p in [wing_rows[0][1], wing_rows[1][1], wing_rows[2][1]]],
            [(p[0] + sx * 0.010, p[1], p[2] + 0.002) for p in [wing_rows[0][2], wing_rows[1][2], wing_rows[2][2]]],
        ]
        add_curved_plate(bm_pg, rim_rows, thickness=0.012, dir_vec=(0.0, 0.0, 1.0))
        # Camada 2 & 3: Lâminas curvas escalonadas (arcos suaves!) sobre o deltoide
        for tier, (dx, dz, rad_y) in enumerate([(0.125, 1.510, 0.085), (0.175, 1.472, 0.074)]):
            lame_rows = [[], []]
            for s in range(7):
                a = math.radians(-70.0 + (s / 6.0) * 140.0)
                py = 0.018 + math.sin(a) * rad_y
                pz = dz + math.cos(a) * 0.048
                lame_rows[0].append((sh_x + sx * (dx - 0.022), py, pz + 0.012))
                lame_rows[1].append((sh_x + sx * (dx + 0.032), py, pz - 0.016))
            add_curved_plate(bm_pt, lame_rows, thickness=0.011, dir_vec=(sx, 0.0, 0.5))
            lg_rows = [[(p[0] + sx * 0.004, p[1], p[2] - 0.003) for p in lame_rows[1]], [(p[0] + sx * 0.012, p[1], p[2] - 0.008) for p in lame_rows[1]]]
            add_curved_plate(bm_pg, lg_rows, thickness=0.009, dir_vec=(sx, 0.0, 0.5))
        add_upright_diamond_gem(bm_ps, (sh_x + sx * 0.075, -0.068, 1.540), rw=0.018, rh=0.024, depth=0.012, facing_y=-1.0)

        finalize_bone_mesh(f"Hero_V3_WingPauldronTi_{sx}", bm_pt, m_ti, arm_obj, bone_arm, subsurf_lvl=1, uv_scale=3.6)
        finalize_bone_mesh(f"Hero_V3_WingPauldronGold_{sx}", bm_pg, m_gold, arm_obj, bone_arm, subsurf_lvl=1, uv_scale=5.0)
        finalize_bone_mesh(f"Hero_V3_WingPauldronSaph_{sx}", bm_ps, m_saph, arm_obj, bone_arm, uv_scale=5.0)

    # 6. BRACELETES CÔNICOS ESCULPIDOS + GEMA SAFIRA + PUNHOS OURO (`LeftForeArm`/`RightForeArm` — ZERO serrilhado!)
    for sx, bone_fa in [(1.0, "mixamorig:LeftForeArm"), (-1.0, "mixamorig:RightForeArm")]:
        bm_vt, bm_vg, bm_vs = bmesh.new(), bmesh.new(), bmesh.new()
        fx = sx * 0.578
        r_el = 0.056 if is_female else 0.064
        r_wr = 0.042 if is_female else 0.048
        # Braçadeira cônica limpa em Titânio Branco-Pérola
        add_cyl(bm_vt, (fx, 0.025, 1.462), r_el if sx > 0 else r_wr, r_wr if sx > 0 else r_el, 0.240, sides=18, euler_deg=(0, 90, 0))
        # Punhos chanfrados em Ouro Solar no cotovelo e pulso
        add_cyl(bm_vg, (sx * 0.460, 0.025, 1.462), r_el + 0.005, r_el + 0.005, 0.022, sides=18, euler_deg=(0, 90, 0))
        add_cyl(bm_vg, (sx * 0.696, 0.025, 1.462), r_wr + 0.005, r_wr + 0.005, 0.020, sides=18, euler_deg=(0, 90, 0))
        # Gema Safira oval no topo do bracelete
        add_cyl(bm_vs, (sx * 0.525, 0.025, 1.462 + r_el + 0.002), 0.020, 0.014, 0.012, sides=14)
        add_cyl(bm_vg, (sx * 0.525, 0.025, 1.462 + r_el - 0.002), 0.025, 0.023, 0.010, sides=14)
        finalize_bone_mesh(f"Hero_V3_VambraceTi_{sx}", bm_vt, m_ti, arm_obj, bone_fa, uv_scale=3.8)
        finalize_bone_mesh(f"Hero_V3_VambraceGold_{sx}", bm_vg, m_gold, arm_obj, bone_fa, uv_scale=5.2)
        finalize_bone_mesh(f"Hero_V3_VambraceSapphire_{sx}", bm_vs, m_saph, arm_obj, bone_fa, uv_scale=5.0)

    # 7. CINTURÃO TÁTICO + TIRA DIAGONAL + TASSETS PONTIAGUDOS EM ESCUDO (`Hips` + `LeftUpLeg`/`RightUpLeg`)
    bm_belt_d, bm_belt_g = bmesh.new(), bmesh.new()
    add_cyl(bm_belt_d, (0.0, -0.020, 1.032), 0.168, 0.162, 0.052, sides=24)
    add_box(bm_belt_g, (0.0, -0.175, 1.032), (0.064, 0.024, 0.046))
    add_box(bm_belt_d, (0.045, -0.158, 0.975), (0.245, 0.026, 0.032), (0, -18, 0))
    add_box(bm_belt_g, (0.115, -0.155, 0.955), (0.034, 0.032, 0.036), (0, -18, 0))
    finalize_bone_mesh("Hero_V3_TacticalBeltDark", bm_belt_d, m_obs, arm_obj, "mixamorig:Hips", uv_scale=4.5)
    finalize_bone_mesh("Hero_V3_TacticalBeltGold", bm_belt_g, m_gold, arm_obj, "mixamorig:Hips", uv_scale=5.5)

    for sx, bone_leg in [(1.0, "mixamorig:LeftUpLeg"), (-1.0, "mixamorig:RightUpLeg")]:
        bm_tt, bm_tg = bmesh.new(), bmesh.new()
        tx = sx * (0.195 if is_female else 0.202)
        t_rows = [
            [(tx - sx * 0.015, -0.088, 1.028), (tx + sx * 0.016,  0.005, 1.038), (tx - sx * 0.015,  0.095, 1.028)],
            [(tx + sx * 0.008, -0.098, 0.892), (tx + sx * 0.038,  0.005, 0.892), (tx + sx * 0.008,  0.098, 0.892)],
            [(tx + sx * 0.024, -0.032, 0.742), (tx + sx * 0.040,  0.005, 0.715), (tx + sx * 0.024,  0.042, 0.742)],
        ]
        add_curved_plate(bm_tt, t_rows, thickness=0.013, dir_vec=(sx, 0.0, 0.0))
        tg_rows = [[(p[0] + sx * 0.005, p[1], p[2] + 0.004) for p in t_rows[0]], [(p[0] + sx * 0.005, p[1], p[2] - 0.012) for p in t_rows[0]]]
        add_curved_plate(bm_tg, tg_rows, thickness=0.012, dir_vec=(sx, 0.0, 0.0))
        finalize_bone_mesh(f"Hero_V3_HipTassetTi_{sx}", bm_tt, m_ti, arm_obj, bone_leg, subsurf_lvl=1, uv_scale=3.8)
        finalize_bone_mesh(f"Hero_V3_HipTassetGold_{sx}", bm_tg, m_gold, arm_obj, bone_leg, subsurf_lvl=1, uv_scale=5.0)

    # 8. JOELHEIRAS PONTIAGUDAS + CANELEIRAS CURVAS VAN HELSING (ZERO serrilhado!)
    for sx, bone_shin, bone_foot in [(1.0, "mixamorig:LeftLeg", "mixamorig:LeftFoot"), (-1.0, "mixamorig:RightLeg", "mixamorig:RightFoot")]:
        bm_gt, bm_gg, bm_gc, bm_fg = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
        # Eixo real da canela de (0.142, 0.021, 0.493) até (0.183, 0.066, 0.130)
        # Constrói caneleira frontal curva + joelheira pontiaguda abraçando 180° frontais da perna!
        greave_rows = []
        for r in range(8):
            tv = r / 7.0  # 0 = tornozelo (Z=0.14), 1 = topo joelheira (Z=0.55)
            z = 0.140 + tv * 0.410
            cx_l = sx * (0.178 - tv * 0.036)
            cy_l = 0.060 - tv * 0.044
            rad_l = (0.062 + tv * 0.016) * (0.94 if is_female else 1.02)
            row = []
            for s in range(7):
                a = math.radians(-78.0 + (s / 6.0) * 156.0)
                px = cx_l + math.sin(a) * rad_l
                py = cy_l - math.cos(a) * (rad_l + (0.012 if tv > 0.78 else 0.004))
                # Topo pontiagudo suave na joelheira
                pz = z + (math.cos(a) * 0.018 if tv > 0.85 else 0.0)
                row.append((px, py, pz))
            greave_rows.append(row)
        add_curved_plate(bm_gt, greave_rows, thickness=0.011, dir_vec=(0.0, -1.0, 0.0))

        # Moldura Ouro Solar no topo da joelheira + crista frontal
        kb_rows = [
            [(p[0], p[1] - 0.004, p[2] - 0.016) for p in greave_rows[-1]],
            [(p[0], p[1] - 0.004, p[2] + 0.005) for p in greave_rows[-1]],
        ]
        add_curved_plate(bm_gg, kb_rows, thickness=0.010, dir_vec=(0.0, -1.0, 0.0))

        lx = sx * 0.154
        # Fenda vertical luminosa Ciano logo abaixo da joelheira (limpa e à frente da caneleira!)
        add_box(bm_gc, (lx, -0.048, 0.425), (0.013, 0.014, 0.046), (6, 0, sx * -10))
        # Fivelas laterais Van Helsing em Ouro Solar
        buckle_zs = (0.17, 0.25, 0.33, 0.41) if is_female else (0.19, 0.29, 0.39)
        for bz in buckle_zs:
            add_box(bm_gg, (lx + sx * 0.072, 0.035, bz), (0.020, 0.052, 0.016), (0, 0, sx * -14))
        # Fivela inclinada dourada no peito do pé
        add_box(bm_fg, (sx * 0.205, -0.015, 0.082), (0.095, 0.024, 0.020), (22, 0, sx * -12))

        finalize_bone_mesh(f"Hero_V3_GreavesGunmetal_{sx}", bm_gt, m_boots, arm_obj, bone_shin, subsurf_lvl=1, uv_scale=3.8)
        finalize_bone_mesh(f"Hero_V3_BootGoldTrim_{sx}", bm_gg, m_gold, arm_obj, bone_shin, uv_scale=5.2)
        finalize_bone_mesh(f"Hero_V3_BootCyanSlit_{sx}", bm_gc, m_glow, arm_obj, bone_shin, uv_scale=5.0)
        finalize_bone_mesh(f"Hero_V3_BootInstepStrap_{sx}", bm_fg, m_gold, arm_obj, bone_foot, uv_scale=5.2)

    # 9. CAPA ESFARRAPADA CASTLEVANIA COM DOBRAS PROFUNDAS POR BAIXO DAS OMBREIRAS + OUROS DOURADO (♦)
    bm_cape = bmesh.new()
    cols, rows = 20, 16
    z_top, z_bot = 1.505, 0.310
    tatter_offsets = [0.22, 0.06, 0.28, 0.02, 0.18, 0.04, 0.12, 0.00, 0.14, 0.02, 0.00, 0.14, 0.00, 0.12, 0.04, 0.18, 0.02, 0.28, 0.06, 0.22, 0.26]
    gf, gb = [], []
    for r in range(rows + 1):
        vt = r / float(rows)
        rf, rb = [], []
        for c in range(cols + 1):
            u = (c / float(cols)) * 2.0 - 1.0
            tatter = tatter_offsets[c % len(tatter_offsets)] * (vt ** 2.1)
            z = z_top - vt * (z_top - z_bot) + tatter
            half_w = 0.195 + vt * 0.235
            x = u * half_w
            pleat = (math.sin(u * math.pi * 5.0) * 0.022 + math.cos(u * math.pi * 3.0) * 0.012) * (0.25 + 0.75 * vt)
            arch = (1.0 - u * u) * 0.038
            y = 0.138 + vt * 0.115 + arch + pleat
            rf.append(bm_cape.verts.new((x, y, z)))
            rb.append(bm_cape.verts.new((x, y + 0.010, z)))
        gf.append(rf)
        gb.append(rb)
    for r in range(rows):
        for c in range(cols):
            bm_cape.faces.new((gb[r][c], gb[r][c + 1], gb[r + 1][c + 1], gb[r + 1][c]))
            bm_cape.faces.new((gf[r][c + 1], gf[r][c], gf[r + 1][c], gf[r + 1][c + 1]))
    finalize_bone_mesh("Hero_V3_CastlevaniaCape", bm_cape, m_cape, arm_obj, "mixamorig:Spine2", auto_smooth_deg=65.0, uv_scale=2.2)

    bm_dg, bm_dd = bmesh.new(), bmesh.new()
    add_concave_diamond_plate(bm_dg, bm_dd, (0.0, 0.236, 1.215), rw=0.095, rh=0.148, depth=0.016, facing_y=1.0, pitch_deg=-5.0)
    finalize_bone_mesh("Hero_V3_CapeGoldenDiamond", bm_dg, m_gold, arm_obj, "mixamorig:Spine2", uv_scale=5.0)
    finalize_bone_mesh("Hero_V3_CapeDiamondDark", bm_dd, m_obs, arm_obj, "mixamorig:Spine2", uv_scale=5.0)


def render_v3_studio_previews(out_front, out_back, out_mask_closeup):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 1.15
    scene.eevee.bloom_intensity = 0.06
    scene.eevee.use_gtao = True
    scene.eevee.taa_render_samples = 32
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("HeroV3World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*srgb_to_linear((0.08, 0.11, 0.15)), 1.0)
        bg.inputs["Strength"].default_value = 1.15

    bpy.ops.object.light_add(type='SUN', location=(2.2, -3.0, 3.6), rotation=(math.radians(52), math.radians(14), math.radians(24)))
    bpy.context.active_object.data.energy = 3.8
    bpy.ops.object.light_add(type='SUN', location=(-2.4, -2.0, 2.4), rotation=(math.radians(46), math.radians(-18), math.radians(-38)))
    bpy.context.active_object.data.energy = 2.2
    bpy.ops.object.light_add(type='SUN', location=(0.0, 3.2, 3.0), rotation=(math.radians(48), 0.0, math.radians(180)))
    bpy.context.active_object.data.energy = 3.6

    bpy.ops.object.empty_add(type='PLAIN_AXES', location=(0.0, 0.0, 1.02))
    target = bpy.context.active_object
    bpy.ops.object.camera_add(location=(0.24, -2.62, 1.22))
    cam = bpy.context.active_object
    cam.data.lens = 50
    scene.camera = cam
    tr = cam.constraints.new(type='TRACK_TO')
    tr.target = target
    tr.track_axis = 'TRACK_NEGATIVE_Z'
    tr.up_axis = 'UP_Y'

    scene.render.resolution_x = 768
    scene.render.resolution_y = 960
    scene.render.filepath = out_front
    bpy.ops.render.render(write_still=True)

    cam.location = (-0.22, 2.65, 1.22)
    scene.render.filepath = out_back
    bpy.ops.render.render(write_still=True)

    # Close-up da Máscara Cyberpunk Futurista Primitiva + 10 Penas Ciano!
    target.location = (0.0, -0.04, 1.72)
    cam.location = (0.28, -0.82, 1.76)
    cam.data.lens = 60
    scene.render.resolution_x = 768
    scene.render.resolution_y = 768
    scene.render.filepath = out_mask_closeup
    bpy.ops.render.render(write_still=True)

    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY'):
            bpy.data.objects.remove(o, do_unlink=True)


def build_hero_v3(is_female, pbr_paths):
    tag = "Female" if is_female else "Male"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=BASE_FBX)

    # Remove o cocar antigo e o 3º olho orgânico antigo (agora temos a Máscara Cyberpunk Futurista Primitiva!)
    for obj in list(bpy.data.objects):
        if obj.type in ('CAMERA', 'LIGHT') or obj.name.startswith("Cocar_") or obj.name.startswith("Hero_ThirdEye"):
            bpy.data.objects.remove(obj, do_unlink=True)

    arm = bpy.data.objects["Armature"]
    ch = bpy.data.objects["Ch05"]
    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()

    # 1. Remove TODO lixo tribal antigo + REMOVE A CABEÇA ORGÂNICA (Z > 1.595) para encaixar a Máscara!
    bm = bmesh.new()
    bm.from_mesh(ch.data)
    mw = ch.matrix_world
    del_f = []
    for f in bm.faces:
        c = sum((mw @ v.co for v in f.verts), mathutils.Vector()) / len(f.verts)
        if f.material_index == 2:
            del_f.append(f)
        elif f.material_index == 1 and 0.465 <= c.z <= 0.975:
            del_f.append(f)
        elif c.z > 1.590 and abs(c.x) < 0.16:
            del_f.append(f)
    if del_f:
        bmesh.ops.delete(bm, geom=del_f, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ch.data)
    bm.free()

    # Remodelagem anatômica feminina (ampulheta elegante)
    if is_female:
        w2l = ch.matrix_world.inverted()
        for v in ch.data.vertices:
            wco = ch.matrix_world @ v.co
            if 1.38 < wco.z < 1.59 and abs(wco.x) < 0.26:
                t_sh = math.sin(max(0.0, min(1.0, (wco.z - 1.38) / 0.21)) * math.pi)
                wco.x *= (1.0 - 0.11 * t_sh)
            if 1.04 < wco.z < 1.32 and abs(wco.x) < 0.22:
                t_w = math.sin(max(0.0, min(1.0, (wco.z - 1.04) / 0.28)) * math.pi)
                wco.x *= (1.0 - 0.19 * t_w)
                wco.y *= (1.0 - 0.09 * t_w)
            if 0.80 < wco.z < 1.06 and abs(wco.x) < 0.26:
                t_h = math.sin(max(0.0, min(1.0, (wco.z - 0.80) / 0.26)) * math.pi)
                wco.x *= (1.0 + 0.095 * t_h)
                if wco.y > 0.02:
                    wco.y += 0.016 * t_h
            if 1.31 < wco.z < 1.48 and wco.y < -0.05 and abs(wco.x) < 0.15:
                bx = (abs(wco.x) - 0.056) / 0.068
                bz = (wco.z - 1.395) / 0.072
                d2 = bx * bx + bz * bz
                if d2 < 1.0:
                    wco.y -= 0.042 * ((1.0 - d2) ** 1.3)
            if abs(wco.x) > 0.22 and 1.30 < wco.z < 1.62:
                wco.z = 1.47 + (wco.z - 1.47) * 0.86
                wco.y = 0.025 + (wco.y - 0.025) * 0.86
            v.co = w2l @ wco
    ch.data.update()

    # 2. Cria todos os Materiais PBR com as TEXTURAS REAIS DO GOOGLE FLOW (Albedo 1024 + Normal 512!)
    m_mask     = make_pbr_tex_mat(f"Mat_V3_{tag}_Mask",     pbr_paths.get("mask"),     (0.92, 0.91, 0.88), tint_mix=0.28, uv_scale=1.6, roughness=0.22, metallic=0.68, normal_strength=0.75)
    m_cocar    = make_pbr_tex_mat(f"Mat_V3_{tag}_Cocar",    pbr_paths.get("cocar"),    (0.92, 0.90, 0.86), tint_mix=0.20, uv_scale=2.2, roughness=0.28, metallic=0.55, normal_strength=0.80)
    m_ti       = make_pbr_tex_mat(f"Mat_V3_{tag}_Titanium", pbr_paths.get("titanium"), (0.90, 0.92, 0.95), tint_mix=0.18, uv_scale=2.0, roughness=0.22, metallic=0.84, normal_strength=0.55)
    m_gold     = make_pbr_tex_mat(f"Mat_V3_{tag}_Gold",     pbr_paths.get("gold"),     (0.95, 0.78, 0.30), tint_mix=0.22, uv_scale=2.4, roughness=0.22, metallic=0.92, normal_strength=0.85)
    m_hexmesh  = make_pbr_tex_mat(f"Mat_V3_{tag}_HexMesh",  pbr_paths.get("hexmesh"),  (0.16, 0.18, 0.22), tint_mix=0.25, uv_scale=5.5, roughness=0.38, metallic=0.72, normal_strength=0.95)
    m_obs      = make_pbr_tex_mat(f"Mat_V3_{tag}_Obsidian", pbr_paths.get("boots"),    (0.11, 0.13, 0.17), tint_mix=0.45, uv_scale=2.5, roughness=0.28, metallic=0.82, normal_strength=0.55)
    m_saph     = make_pbr_tex_mat(f"Mat_V3_{tag}_Sapphire", pbr_paths.get("sapphire"), (0.10, 0.45, 0.92), tint_mix=0.15, uv_scale=2.0, roughness=0.08, metallic=0.30, normal_strength=0.60, emission_rgb=(0.08, 0.35, 0.85), emission_strength=0.55)
    m_cyan     = make_pbr_tex_mat(f"Mat_V3_{tag}_Crystal",  pbr_paths.get("crystal"),  (0.12, 0.90, 0.98), tint_mix=0.18, uv_scale=1.8, roughness=0.10, metallic=0.18, normal_strength=0.65, emission_rgb=(0.10, 0.88, 0.98), emission_strength=1.45)
    m_glow_eye = make_pbr_tex_mat(f"Mat_V3_{tag}_OpticCyan",pbr_paths.get("crystal"),  (0.16, 0.95, 1.00), tint_mix=0.35, uv_scale=2.0, roughness=0.06, metallic=0.10, normal_strength=0.30, emission_rgb=(0.12, 0.94, 1.00), emission_strength=2.20)
    m_leather  = make_pbr_tex_mat(f"Mat_V3_{tag}_Leather",  pbr_paths.get("leather"),  (0.11, 0.12, 0.15), tint_mix=0.32, uv_scale=4.0, roughness=0.54, metallic=0.12, normal_strength=0.75)
    m_boots    = make_pbr_tex_mat(f"Mat_V3_{tag}_Boots",    pbr_paths.get("boots"),    (0.20, 0.22, 0.26), tint_mix=0.22, uv_scale=2.8, roughness=0.30, metallic=0.78, normal_strength=0.70)
    m_cape     = make_pbr_tex_mat(f"Mat_V3_{tag}_CapeCloth",pbr_paths.get("cape"),     (0.13, 0.14, 0.17), tint_mix=0.45, uv_scale=3.8, roughness=0.76, metallic=0.06, normal_strength=0.80)

    # Reaplica UVs box EM ESPAÇO MUNDO (corrige escala 0.01 do Mixamo!) -> texturas Flow 100% NÍTIDAS no corpo todo!
    apply_box_uvs(ch.data, scale=3.2, world_mat=ch.matrix_world)
    ch.data.materials.clear()
    ch.data.materials.append(m_hexmesh)  # 0: tronco/braços (Cota Hexagonal!)
    ch.data.materials.append(m_leather)  # 1: calça tática de couro
    ch.data.materials.append(m_boots)    # 2: botas altas
    ch.data.materials.append(m_ti)       # 3: mãos/manoplas
    for poly in ch.data.polygons:
        c = sum((ch.matrix_world @ ch.data.vertices[vi].co for vi in poly.vertices), mathutils.Vector()) / len(poly.vertices)
        if c.z < 0.48:
            poly.material_index = 2
        elif c.z < 0.98:
            poly.material_index = 1
        elif abs(c.x) > 0.68 and c.z > 1.34:
            poly.material_index = 3
        else:
            poly.material_index = 0
    ch.data.update()

    # 3. Máscara Cyberpunk Futurista Primitiva (Sem Rosto!) + Cocar com 10 Penas Cristal Ciano Separadas
    build_cyberpunk_primitive_mask_and_cocar(arm, is_female, m_mask, m_cocar, m_ti, m_gold, m_obs, m_cyan, m_glow_eye)

    # 4. Armadura Castlevania-Cyberpunk V3 + Capa Esfarrapada + Ouros Dourado ♦
    build_castlevania_armor_v3(arm, ch, is_female, m_ti, m_gold, m_obs, m_saph, m_cyan, m_glow_eye, m_boots, m_cape)

    # Remove imagens antigas órfãs do Mixamo (`Z:\home\app\mixamo-mini...`) mantendo apenas nossas PBRs!
    for img in list(bpy.data.images):
        if "mixamo-mini" in img.filepath or not os.path.exists(bpy.path.abspath(img.filepath)):
            bpy.data.images.remove(img)

    os.makedirs(BLEND_OUT_DIR, exist_ok=True)
    os.makedirs(CHAR_OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_WORKSPACE_DIR, exist_ok=True)

    # Renderiza Frente, Costas e Close-up da Máscara!
    pf = os.path.join(ARTIFACT_DIR, f"preview_hero_{tag.lower()}_v3_front.png")
    pb = os.path.join(ARTIFACT_DIR, f"preview_hero_{tag.lower()}_v3_back.png")
    pm = os.path.join(ARTIFACT_DIR, f"preview_hero_{tag.lower()}_v3_mask.png")
    render_v3_studio_previews(pf, pb, pm)

    # Copia também para FlowAssets/Previews para acesso direto no Explorer
    import shutil
    for src in (pf, pb, pm):
        shutil.copy2(src, os.path.join(PREVIEW_WORKSPACE_DIR, os.path.basename(src)))

    # Salva .blend mestre com texturas linkadas e exporta FBX Humanoid para Unity!
    blend_path = os.path.join(BLEND_OUT_DIR, f"Hero_{tag}_Deity_AAA.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    fbx_path = os.path.join(CHAR_OUT_DIR, f"Hero_{tag}_Base.fbx")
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
        path_mode='COPY',
        embed_textures=True,
        axis_forward='-Z',
        axis_up='Y',
    )
    print(f"[BLENDER AAA V3] Hero_{tag}_Base (Mascara Primitiva Cyber + Texturas Flow PBR) -> {fbx_path}")


if __name__ == "__main__":
    pbr_paths = prepare_pbr_texture_set()
    print("[BLENDER AAA V3] Texturas PBR preparadas (1024 Albedo + 512 Normal):", list(pbr_paths.keys()))
    build_hero_v3(is_female=False, pbr_paths=pbr_paths)
    build_hero_v3(is_female=True, pbr_paths=pbr_paths)
    print("[BLENDER AAA V3] Concluido com sucesso!")
