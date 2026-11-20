import bpy
import bmesh
import math
import mathutils
import os
import glob
import shutil
import numpy as np

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3.21 LTS — V5 FULL-BODY AAA MASTERPIECE
# - Mantém as MÁSCARAS CYBERPUNK PRIMITIVAS APROVADAS (com 3º Olho 100% reto!)
#   e os 10 cristais facetados com emissão pela própria textura de cristal.
# - REVISÃO COMPLETA AAA DO CORPO INTEIRO (fiel ao turnaround oficial):
#   1) Encolhe suavemente o sub-traje Ch05 (-1.4cm) sob peitoral, ombros,
#      antebraços e canelas (técnica padrão AAA: ZERO clipping + silhueta esguia!)
#   2) Peitoral Castlevania-Cyberpunk completo em Titânio Branco-Pérola com
#      bordas contínuas espessas de Ouro Solar + Costelas em V + Placas Oblíquas
#      emoldurando o espartilho central de Cota Hexagonal micro-detalhada!
#   3) Ombreiras Aladas Majestosas em 3 camadas curvas cobrindo 100% o deltoide
#      com bordas chanfradas em Ouro Solar e incrustação Safira facetada!
#   4) Braceletes afunilados com barbatana de cotovelo + Safira + Manoplas com
#      placas de dedos douradas articuladas!
#   5) Cinturão tático multicamada + fivela chevron dourada + tira diagonal +
#      Tassets largos em escudo envolvendo a frente-lateral das coxas com borda Ouro!
#   6) Calça tática de couro fosco com tiras de coldre nas coxas + Joelheiras
#      facetadas com topo Ouro + fenda vertical Ciano + Caneleiras lisas de aço
#      gunmetal escovado + 3–4 tiras de couro com fivelas Ouro + fivela no pé!
#   7) Capa de tecido carvão pesado (mat_fabric_royal) franzida sob as ombreiras
#      e colarinho (sem linha reta artificial!), dobras orgânicas profundas e
#      Símbolo Duplo de Ouros Dourado (♦) nítido!
# ==============================================================================

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
BASE_FBX = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters", "Backup_Hero_Male_Base_prev.fbx")
HERO_TEX_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Textures", "HeroPBR")
UNITY_PBR_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Textures", "PBR")
CHAR_OUT_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters")
BLEND_OUT_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters")
ARTIFACT_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24"
PREVIEW_DIR = os.path.join(PROJECT_ROOT, "FlowAssets", "Previews")


def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)


def pbr_pair(key):
    a = os.path.join(HERO_TEX_DIR, f"hero_pbr_{key}_albedo.png")
    n = os.path.join(HERO_TEX_DIR, f"hero_pbr_{key}_normal.png")
    return (a if os.path.exists(a) else None, n if os.path.exists(n) else None)


def make_mat(
    name, tex_pair, tint_rgb=(1.0, 1.0, 1.0), tint_mix=0.20,
    uv_scale=2.0, roughness=0.26, metallic=0.80, normal_strength=0.55,
    emission_rgb=None, emission_strength=0.0
):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial"); out.location = (740, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (420, 0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_alb = None
    if tex_pair and tex_pair[0] and os.path.exists(tex_pair[0]):
        tc = nodes.new("ShaderNodeTexCoord"); tc.location = (-620, 0)
        mp = nodes.new("ShaderNodeMapping"); mp.location = (-420, 0)
        mp.inputs["Scale"].default_value = (uv_scale, uv_scale, uv_scale)
        links.new(tc.outputs["UV"], mp.inputs["Vector"])

        tex_alb = nodes.new("ShaderNodeTexImage"); tex_alb.location = (-160, 180)
        tex_alb.image = bpy.data.images.load(tex_pair[0], check_existing=True)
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

        if tex_pair[1] and os.path.exists(tex_pair[1]) and normal_strength > 0.01:
            tex_n = nodes.new("ShaderNodeTexImage"); tex_n.location = (-160, -180)
            img_n = bpy.data.images.load(tex_pair[1], check_existing=True)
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
        if tex_alb is not None:
            em_mix = nodes.new("ShaderNodeMixRGB"); em_mix.location = (180, -20)
            em_mix.blend_type = 'MULTIPLY'
            em_mix.inputs["Fac"].default_value = 0.60
            em_mix.inputs["Color2"].default_value = (*srgb_to_linear(emission_rgb), 1.0)
            links.new(tex_alb.outputs["Color"], em_mix.inputs["Color1"])
            links.new(em_mix.outputs["Color"], bsdf.inputs["Emission"])
        else:
            bsdf.inputs["Emission"].default_value = (*srgb_to_linear(emission_rgb), 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def apply_world_box_uvs(mesh, scale=2.2, world_mat=None):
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


def finalize_bone_mesh(name, bm, mat, arm_obj, bone_name, auto_smooth_deg=50.0, subsurf_lvl=0, uv_scale=2.4):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    apply_world_box_uvs(mesh, scale=uv_scale)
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
    dv = mathutils.Vector(dir_vec).normalized() * thickness
    n_r, n_c = len(rows_pts), len(rows_pts[0])
    vf = [[bm.verts.new(p) for p in row] for row in rows_pts]
    vb = [[bm.verts.new(mathutils.Vector(p) - dv) for p in row] for row in rows_pts]
    for r in range(n_r - 1):
        for c in range(n_c - 1):
            bm.faces.new((vf[r][c], vf[r][c + 1], vf[r + 1][c + 1], vf[r + 1][c]))
            bm.faces.new((vb[r][c + 1], vb[r][c], vb[r + 1][c], vb[r + 1][c + 1]))
    for c in range(n_c - 1):
        bm.faces.new((vb[0][c], vb[0][c + 1], vf[0][c + 1], vf[0][c]))
        bm.faces.new((vf[-1][c], vf[-1][c + 1], vb[-1][c + 1], vb[-1][c]))
    for r in range(n_r - 1):
        bm.faces.new((vf[r][0], vb[r][0], vb[r + 1][0], vf[r + 1][0]))
        bm.faces.new((vb[r][-1], vf[r][-1], vf[r + 1][-1], vb[r + 1][-1]))


def add_ribbon_along_curve(bm, pts, width=0.012, depth=0.010, out_vec=(0.0, -1.0, 0.0)):
    """Cria um friso metálico contínuo de Ouro Solar ao longo de qualquer curva 3D (ZERO dentes!)."""
    ov = mathutils.Vector(out_vec).normalized()
    rings = []
    n = len(pts)
    for i, p in enumerate(pts):
        p_vec = mathutils.Vector(p)
        if i == 0:
            tan = (mathutils.Vector(pts[1]) - p_vec).normalized()
        elif i == n - 1:
            tan = (p_vec - mathutils.Vector(pts[-2])).normalized()
        else:
            tan = (mathutils.Vector(pts[i + 1]) - mathutils.Vector(pts[i - 1])).normalized()
        side = tan.cross(ov)
        if side.length < 1e-4:
            side = mathutils.Vector((0.0, 0.0, 1.0))
        else:
            side.normalize()
        hw = width * 0.5
        rings.append([
            bm.verts.new(p_vec - side * hw + ov * depth),
            bm.verts.new(p_vec + side * hw + ov * depth),
            bm.verts.new(p_vec + side * hw - ov * (depth * 0.3)),
            bm.verts.new(p_vec - side * hw - ov * (depth * 0.3)),
        ])
    for i in range(n - 1):
        rA, rB = rings[i], rings[i + 1]
        for k in range(4):
            nk = (k + 1) % 4
            bm.faces.new((rA[k], rA[nk], rB[nk], rB[k]))
    bm.faces.new(reversed(rings[0]))
    bm.faces.new(rings[-1])


def add_upright_diamond_gem(bm, center, rw, rh, depth, facing_y=-1.0, tilt_x_deg=0.0):
    cx, cy, cz = center
    rot = mathutils.Euler((math.radians(tilt_x_deg), 0.0, 0.0), 'XYZ').to_matrix()
    corners = [(0.0, rh), (rw, 0.0), (0.0, -rh), (-rw, 0.0)]
    back_v, mid_v = [], []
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


def add_crystal_blade(bm, base_pos, direction, length, width, thickness):
    d = mathutils.Vector(direction).normalized()
    ref = mathutils.Vector((0.0, -1.0, 0.0)) if abs(d.y) < 0.9 else mathutils.Vector((1.0, 0.0, 0.0))
    side = d.cross(ref).normalized()
    fwd = side.cross(d).normalized()
    p0 = mathutils.Vector(base_pos)
    sections = [(0.00, width * 0.34, thickness * 0.65), (0.18, width * 0.80, thickness * 1.00), (0.62, width * 1.00, thickness * 0.90), (0.84, width * 0.58, thickness * 0.55)]
    rings = []
    for t, w, th in sections:
        c = p0 + d * (length * t)
        rings.append([
            bm.verts.new(c + side * w), bm.verts.new(c + side * (w * 0.45) + fwd * th),
            bm.verts.new(c - side * (w * 0.45) + fwd * th), bm.verts.new(c - side * w),
            bm.verts.new(c - side * (w * 0.45) - fwd * th), bm.verts.new(c + side * (w * 0.45) - fwd * th),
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
        pts = []
        corners = [(0.0, h), (w, 0.0), (0.0, -h), (-w, 0.0)]
        for ci in range(4):
            pA, pB = corners[ci], corners[(ci + 1) % 4]
            for s in range(5):
                t = s / 5.0
                mx, mz = pA[0] * (1.0 - t) + pB[0] * t, pA[1] * (1.0 - t) + pB[1] * t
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


# ==============================================================================
# 1. MÁSCARA CYBERPUNK FUTURISTA PRIMITIVA (APROVADA!) + 3º OLHO 100% RETO
# ==============================================================================
def build_approved_mask_and_cocar(arm_obj, is_female, m_mask, m_cocar, m_gold, m_obs, m_cyan, m_glow):
    cx, cy, cz = 0.0, -0.048, 1.725
    bm_obs, bm_face, bm_gold_m, bm_eyes = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()

    bmesh.ops.create_uvsphere(bm_obs, u_segments=28, v_segments=20, radius=1.0)
    for v in bm_obs.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        rx = 0.078 if is_female else 0.083
        ry = 0.098 if is_female else 0.104
        rz = 0.114 if is_female else 0.118
        if z < 0.0:
            tc = min(1.0, -z)
            rx *= (1.0 - 0.44 * (tc ** 1.25))
            if y < 0.0:
                ry *= (1.0 - 0.10 * tc)
        ridge = max(0.0, 1.0 - abs(x) * 2.2) * (0.012 if not is_female else 0.008) if y < -0.25 else 0.0
        v.co = mathutils.Vector((x * rx + cx, y * ry - ridge + cy, z * rz + cz))

    add_cyl(bm_obs, (cx, cy + 0.025, 1.598), 0.056 if is_female else 0.062, 0.050 if is_female else 0.056, 0.108, sides=18)
    for sx in (-1.0, 1.0):
        add_cyl(bm_obs, (sx * 0.045, cy + 0.005, 1.595), 0.011, 0.009, 0.095, sides=10, euler_deg=(12, sx * -10, 0))
        if not is_female:
            add_cyl(bm_obs, (sx * 0.084, cy + 0.008, cz - 0.006), 0.024, 0.020, 0.016, sides=18, euler_deg=(0, 90, 0))

    n_u, n_v = 14, 16
    face_rows = []
    for r in range(n_v + 1):
        tv = r / float(n_v)
        z_norm = -0.96 + tv * 1.76
        z = cz + z_norm * (0.114 if is_female else 0.118)
        if z_norm < 0.0:
            max_ang = math.radians((54.0 if is_female else 58.0) * (1.0 - 0.56 * ((-z_norm) ** 1.25)))
        else:
            t_top = min(1.0, z_norm / 0.88)
            max_ang = math.radians((54.0 if is_female else 58.0) * math.sqrt(max(0.04, 1.0 - (t_top ** 2.1) * 0.88)))
        rx = (0.081 if is_female else 0.086) * (1.0 - 0.42 * max(0.0, -z_norm) ** 1.25) * (1.0 - 0.14 * max(0.0, z_norm))
        ry = (0.104 if is_female else 0.110) * (1.0 - 0.10 * max(0.0, -z_norm)) * (1.0 - 0.18 * max(0.0, z_norm) ** 1.8)
        row = []
        for c in range(n_u + 1):
            tu = (c / float(n_u)) * 2.0 - 1.0
            ang = tu * max_ang
            px = math.sin(ang) * rx
            ridge = max(0.0, 1.0 - abs(tu) * 2.1) * (0.014 if not is_female else 0.010) * math.sin(tv * math.pi)
            py = cy - math.cos(ang) * ry - ridge
            zc = z + (1.0 - tu * tu) * max(0.0, z_norm) * 0.014
            row.append((px, py, zc))
        face_rows.append(row)
    add_curved_plate(bm_face, face_rows, thickness=0.008, dir_vec=(0.0, -1.0, 0.0))

    for side_idx in (0, -1):
        add_ribbon_along_curve(bm_gold_m, [row[side_idx] for row in face_rows], width=0.007, depth=0.006, out_vec=(0.0, -1.0, 0.0))

    for sx in (-1.0, 1.0):
        add_box(bm_gold_m, (sx * 0.032, cy - 0.106, cz + 0.014), (0.038, 0.006, 0.0045), (0, sx * -12, sx * -16))
        add_box(bm_gold_m, (sx * 0.034, cy - 0.104, cz - 0.012), (0.036, 0.006, 0.0040), (0, sx * 8, sx * -20))
        add_box(bm_gold_m, (sx * 0.044, cy - 0.088, cz - 0.045), (0.005, 0.006, 0.055), (14, sx * 20, sx * -14))
        eye_x, eye_y, eye_z = sx * (0.029 if is_female else 0.030), cy - (0.102 if is_female else 0.107), cz + 0.002
        add_box(bm_obs,  (eye_x, eye_y + 0.002, eye_z), (0.032, 0.009, 0.014 if is_female else 0.011), (0, sx * -14, sx * -16))
        add_box(bm_eyes, (eye_x, eye_y - 0.003, eye_z), (0.024, 0.007, 0.0085 if is_female else 0.0062), (0, sx * -14, sx * -16))

    # 3º Olho 100% reto e simétrico!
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

    # Cocar contínuo + 10 Penas Cristal Ciano Separadas
    bm_cocar, bm_cgold, bm_feath = bmesh.new(), bmesh.new(), bmesh.new()
    ang_min, ang_max = (-126.0, 126.0) if is_female else (-78.0, 78.0)
    n_steps = 30 if is_female else 24
    y_f, y_b = (-0.072, 0.082) if is_female else (-0.076, 0.030)
    c_rings, g_rings, g_out_rings = [], [], []
    for i in range(n_steps + 1):
        a = math.radians(ang_min + (i / float(n_steps)) * (ang_max - ang_min))
        sa, ca = math.sin(a), math.cos(a)
        peak = (max(0.0, ca) ** 3.2) * (0.036 if is_female else 0.020)
        rx = 0.090 if is_female else 0.086
        rz = (0.112 if is_female else 0.106) + peak
        rad_w = (0.024 if is_female else 0.021) + max(0.0, ca) * 0.009
        ix, iz = sa * rx, cz + ca * rz
        ox, oz = sa * (rx + rad_w), cz + ca * (rz + rad_w)
        c_rings.append([bm_cocar.verts.new((ix, cy + y_f + 0.008, iz)), bm_cocar.verts.new((ox, cy + y_f + 0.012, oz)), bm_cocar.verts.new((ox, cy + y_b, oz + 0.005)), bm_cocar.verts.new((ix, cy + y_b, iz))])
        gw = 0.009
        g_rings.append([bm_cgold.verts.new((ix, cy + y_f - 0.002, iz)), bm_cgold.verts.new((ix + sa * gw, cy + y_f - 0.004, iz + ca * gw)), bm_cgold.verts.new((ix + sa * gw, cy + y_f + 0.012, iz + ca * gw)), bm_cgold.verts.new((ix, cy + y_f + 0.010, iz))])
        if is_female:
            g_out_rings.append([bm_cgold.verts.new((ox - sa * 0.004, cy + y_f + 0.006, oz - ca * 0.004)), bm_cgold.verts.new((ox + sa * 0.007, cy + y_f + 0.006, oz + ca * 0.007)), bm_cgold.verts.new((ox + sa * 0.007, cy + y_f + 0.022, oz + ca * 0.007)), bm_cgold.verts.new((ox - sa * 0.004, cy + y_f + 0.022, oz - ca * 0.004))])
    for rings, bm in [(c_rings, bm_cocar), (g_rings, bm_cgold)] + ([(g_out_rings, bm_cgold)] if g_out_rings else []):
        for i in range(len(rings) - 1):
            rA, rB = rings[i], rings[i + 1]
            for k in range(4):
                nk = (k + 1) % 4
                bm.faces.new((rA[k], rA[nk], rB[nk], rB[k]))
        bm.faces.new(reversed(rings[0]))
        bm.faces.new(rings[-1])

    bmesh.ops.create_uvsphere(bm_cocar, u_segments=22, v_segments=14, radius=0.088, matrix=mathutils.Matrix.Translation((0.0, cy + 0.022, cz + 0.014)) @ mathutils.Matrix.Diagonal((0.98, 1.06, 1.12, 1.0)))
    del_f = [f for f in bm_cocar.faces if all(v.co.y < (cy - 0.025) for v in f.verts) and all(v.co.z < (cz + 0.092) for v in f.verts)]
    if del_f:
        bmesh.ops.delete(bm_cocar, geom=del_f, context='FACES')

    feather_specs = [(24, 0.165, 0.016, 0.014), (40, 0.175, 0.016, 0.018), (56, 0.162, 0.015, 0.020), (72, 0.145, 0.014, 0.022), (88, 0.118, 0.012, 0.024)] if is_female else [(13, 0.185, 0.015, -0.006), (29, 0.195, 0.016, -0.002), (46, 0.185, 0.016, 0.004), (64, 0.165, 0.015, 0.010), (82, 0.140, 0.013, 0.014)]
    for sx in (-1.0, 1.0):
        for ang_deg, flen, fw, y_off in feather_specs:
            rad = math.radians(ang_deg)
            sa, ca = math.sin(rad), math.cos(rad)
            bx, by, bz = sx * sa * (0.116 if is_female else 0.106), cy + y_off, cz + ca * (0.132 if is_female else 0.124)
            add_crystal_blade(bm_feath, (bx, by, bz), (sx * sa, 0.24, ca), flen, fw, 0.0075)
            add_cyl(bm_cgold, (bx, by, bz), 0.013, 0.008, 0.024, sides=8, euler_deg=(-14.0, sx * ang_deg, 0.0))

    finalize_bone_mesh("Hero_Mask_ObsidianHelmet", bm_obs, m_obs, arm_obj, "mixamorig:Head", 55.0, 0, 3.6)
    finalize_bone_mesh("Hero_Mask_CeremonialFaceplate", bm_face, m_mask, arm_obj, "mixamorig:Head", 60.0, 1, 3.8)
    finalize_bone_mesh("Hero_Mask_GoldFiligree", bm_gold_m, m_gold, arm_obj, "mixamorig:Head", 45.0, 0, 4.8)
    finalize_bone_mesh("Hero_Mask_OpticEyesAnd3rdEye", bm_eyes, m_glow, arm_obj, "mixamorig:Head", 35.0, 0, 4.8)
    finalize_bone_mesh("Hero_Cocar_WovenCrown", bm_cocar, m_cocar, arm_obj, "mixamorig:Head", 58.0, 1, 4.0)
    finalize_bone_mesh("Hero_Cocar_GoldRim", bm_cgold, m_gold, arm_obj, "mixamorig:Head", 48.0, 0, 4.8)
    finalize_bone_mesh("Hero_Cocar_CyanCrystalFeathers", bm_feath, m_cyan, arm_obj, "mixamorig:Head", 20.0, 0, 3.5)


# ==============================================================================
# 2. CORPO INTEIRO V5 AAA — ARMADURA CASTLEVANIA-CYBERPUNK FIEL AO PRINT!
# ==============================================================================
def build_v5_aaa_body_armor(arm_obj, is_female, m_ti, m_gold, m_obs, m_saph, m_glow, m_boots, m_leather, m_cape):
    # --------------------------------------------------------------------------
    # A) COLARINHO ARISTOCRÁTICO EM V + GEMA SAFIRA NAS COSTAS (`mixamorig:Spine2`)
    # --------------------------------------------------------------------------
    bm_col_ti, bm_col_g, bm_col_s = bmesh.new(), bmesh.new(), bmesh.new()
    n_c = 24
    r_bot = 0.086 if is_female else 0.094
    r_top = 0.106 if is_female else 0.114
    col_rows = [[], []]
    for i in range(n_c + 1):
        a = math.radians(26.0 + (i / float(n_c)) * 308.0)
        sa, ca = math.sin(a), math.cos(a)
        col_rows[0].append((sa * r_bot, -0.016 - ca * r_bot, 1.530))
        col_rows[1].append((sa * r_top, -0.016 - ca * r_top, 1.610))
    add_curved_plate(bm_col_ti, col_rows, thickness=0.010, dir_vec=(0.0, 0.0, -1.0))
    add_ribbon_along_curve(bm_col_g, col_rows[1], width=0.014, depth=0.011, out_vec=(0.0, 0.0, 1.0))
    add_upright_diamond_gem(bm_col_s, (0.0, 0.108, 1.532), rw=0.024, rh=0.032, depth=0.013, facing_y=1.0)
    add_upright_diamond_gem(bm_col_g, (0.0, 0.100, 1.532), rw=0.031, rh=0.040, depth=0.011, facing_y=1.0)
    finalize_bone_mesh("Hero_V5_CollarTi", bm_col_ti, m_ti, arm_obj, "mixamorig:Spine2", 52.0, 0, 3.0)
    finalize_bone_mesh("Hero_V5_CollarGold", bm_col_g, m_gold, arm_obj, "mixamorig:Spine2", 48.0, 0, 4.5)
    finalize_bone_mesh("Hero_V5_CollarSapphire", bm_col_s, m_saph, arm_obj, "mixamorig:Spine2", 35.0, 0, 4.0)

    # --------------------------------------------------------------------------
    # B) PEITORAL ESCULPIDO HEROICO + COSTELAS OBLÍQUAS EM V + NÚCLEO CIANO (`Spine2` / `Spine1`)
    #    Cobre 100% o peitoral em formato de escudo/V sem nenhum clipping do sub-traje!
    # --------------------------------------------------------------------------
    bm_ch_ti, bm_ch_g, bm_ch_c, bm_ch_s = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    n_u, n_v = 16, 10
    ch_w = 0.215 if is_female else 0.242
    chest_rows = []
    for r in range(n_v + 1):
        tv = r / float(n_v)  # 0 = borda inferior em V, 1 = clavícula
        row = []
        for c in range(n_u + 1):
            tu = (c / float(n_u)) * 2.0 - 1.0  # -1..+1
            au = abs(tu)
            # Curva elegante em V no centro inferior do peitoral (fiel ao print!)
            z_bot = 1.320 + (au ** 1.25) * 0.075
            z_top = 1.532 + (au ** 1.15) * 0.030
            z = z_bot + tv * (z_top - z_bot)
            # Envolve suavemente até as laterais das costelas (ângulo -92°..+92°)
            ang = tu * math.radians(82.0)
            rx = ch_w * (0.80 + 0.24 * tv)
            ry = (0.168 if is_female else 0.164) * (0.94 + 0.08 * tv)
            # Volume peitoral esculpido (busto feminino ou peitoral heróico masculino)
            pec = math.sin(tv * math.pi) * max(0.0, 1.0 - abs(au - 0.34) / 0.42) * (0.036 if is_female else 0.018)
            px = math.sin(ang) * rx
            py = -0.010 - math.cos(ang) * (ry + pec)
            row.append((px, py, z))
        chest_rows.append(row)
    add_curved_plate(bm_ch_ti, chest_rows, thickness=0.014, dir_vec=(0.0, -1.0, 0.0))

    # Frisos contínuos espessos de Ouro Solar em TODAS as bordas do peitoral + V central!
    add_ribbon_along_curve(bm_ch_g, chest_rows[0],  width=0.016, depth=0.012, out_vec=(0.0, -1.0, 0.0))
    add_ribbon_along_curve(bm_ch_g, chest_rows[-1], width=0.015, depth=0.012, out_vec=(0.0, -1.0, 0.0))
    # Linha dourada elegante cruzando sob os peitorais em arco duplo
    add_ribbon_along_curve(bm_ch_g, chest_rows[3],  width=0.011, depth=0.010, out_vec=(0.0, -1.0, 0.0))

    # Placa dorsal unindo as ombreiras atrás das costas (embaixo do colarinho, acima da capa!)
    back_rows = [
        [(-ch_w * 0.90, 0.115, 1.375), (0.0, 0.145, 1.375), (ch_w * 0.90, 0.115, 1.375)],
        [(-ch_w * 0.98, 0.108, 1.545), (0.0, 0.132, 1.555), (ch_w * 0.98, 0.108, 1.545)],
    ]
    add_curved_plate(bm_ch_ti, back_rows, thickness=0.014, dir_vec=(0.0, 1.0, 0.0))
    add_ribbon_along_curve(bm_ch_g, back_rows[1], width=0.014, depth=0.010, out_vec=(0.0, 1.0, 0.0))

    # Núcleo de Tecno-Cristal Ciano 100% reto no centro do peitoral!
    cy_core = -0.186 if is_female else -0.184
    if is_female:
        add_cyl(bm_ch_g, (0.0, cy_core, 1.462), 0.038, 0.032, 0.018, sides=20, euler_deg=(90, 0, 0))
        add_cyl(bm_ch_c, (0.0, cy_core - 0.008, 1.462), 0.025, 0.018, 0.016, sides=20, euler_deg=(90, 0, 0))
        add_upright_diamond_gem(bm_ch_s, (0.0, cy_core + 0.006, 1.350), rw=0.020, rh=0.030, depth=0.015, facing_y=-1.0)
        add_upright_diamond_gem(bm_ch_g, (0.0, cy_core + 0.011, 1.350), rw=0.027, rh=0.038, depth=0.013, facing_y=-1.0)
    else:
        add_upright_diamond_gem(bm_ch_g, (0.0, cy_core + 0.006, 1.448), rw=0.046, rh=0.064, depth=0.017, facing_y=-1.0)
        add_upright_diamond_gem(bm_ch_c, (0.0, cy_core - 0.003, 1.448), rw=0.032, rh=0.046, depth=0.017, facing_y=-1.0)

    finalize_bone_mesh("Hero_V5_ChestCuirassTi", bm_ch_ti, m_ti, arm_obj, "mixamorig:Spine2", 58.0, 1, 2.2)
    finalize_bone_mesh("Hero_V5_ChestFiligreeGold", bm_ch_g, m_gold, arm_obj, "mixamorig:Spine2", 48.0, 0, 4.5)
    finalize_bone_mesh("Hero_V5_ChestCoreCyan", bm_ch_c, m_glow, arm_obj, "mixamorig:Spine2", 35.0, 0, 4.0)
    if len(bm_ch_s.verts) > 0:
        finalize_bone_mesh("Hero_V5_ChestSapphire", bm_ch_s, m_saph, arm_obj, "mixamorig:Spine2", 35.0, 0, 4.0)
    else:
        bm_ch_s.free()

    # Placas Oblíquas Laterais + 2 Costelas em V de Ouro/Titânio emoldurando a Cota Hexagonal do Abdômen (`Spine1`)!
    bm_ab_ti, bm_ab_g = bmesh.new(), bmesh.new()
    ab_rx = 0.145 if is_female else 0.168
    ab_ry = 0.148 if is_female else 0.156
    for rz_c in (1.268, 1.192):
        r_pts = [[], []]
        for s in range(13):
            u = (s / 12.0) * 2.0 - 1.0
            ang = u * math.radians(74.0)
            px = math.sin(ang) * ab_rx
            py = -0.014 - math.cos(ang) * ab_ry
            pz = rz_c + (abs(u) ** 1.15) * 0.068
            r_pts[0].append((px, py, pz - 0.014))
            r_pts[1].append((px, py, pz + 0.014))
        add_curved_plate(bm_ab_ti, r_pts, thickness=0.011, dir_vec=(0.0, -1.0, 0.0))
        add_ribbon_along_curve(bm_ab_g, r_pts[1], width=0.010, depth=0.009, out_vec=(0.0, -1.0, 0.0))
        add_ribbon_along_curve(bm_ab_g, r_pts[0], width=0.009, depth=0.008, out_vec=(0.0, -1.0, 0.0))
    # Placas oblíquas laterais da cintura em Titânio + Ouro (emoldurando a silhueta em ampulheta/V!)
    for sx in (-1.0, 1.0):
        ob_rows = [[], []]
        for s in range(6):
            tv = s / 5.0
            z = 1.065 + tv * 0.255
            rx_s = (0.148 if is_female else 0.166) * (0.96 + 0.14 * tv)
            ob_rows[0].append((sx * rx_s * 0.90, -0.095, z))
            ob_rows[1].append((sx * rx_s * 1.05,  0.070, z))
        add_curved_plate(bm_ab_ti, ob_rows, thickness=0.012, dir_vec=(sx, 0.0, 0.0))
        add_ribbon_along_curve(bm_ab_g, ob_rows[0], width=0.011, depth=0.009, out_vec=(sx, -0.5, 0.0))
    finalize_bone_mesh("Hero_V5_AbdomenArmorTi", bm_ab_ti, m_ti, arm_obj, "mixamorig:Spine1", 55.0, 1, 2.8)
    finalize_bone_mesh("Hero_V5_AbdomenArmorGold", bm_ab_g, m_gold, arm_obj, "mixamorig:Spine1", 48.0, 0, 4.8)

    # --------------------------------------------------------------------------
    # C) OMBREIRAS ALADAS MAJESTOSAS EM 3 CAMADAS COBRINDO 100% OS OMBROS (`LeftArm`/`RightArm`)
    # --------------------------------------------------------------------------
    for sx, bone_arm in [(1.0, "mixamorig:LeftArm"), (-1.0, "mixamorig:RightArm")]:
        bm_pt, bm_pg, bm_ps = bmesh.new(), bmesh.new(), bmesh.new()
        sh_in = sx * (0.135 if is_female else 0.155)
        # Camada 1: Grande Asa Superior Castlevania cobrindo da clavícula até além do deltoide!
        w_rows = []
        for ri, (ya, zb_off, rad_z) in enumerate([(-0.118, -0.020, 0.010), (-0.048, 0.016, 0.024), (0.025, 0.022, 0.028), (0.098, 0.014, 0.020), (0.145, -0.018, 0.008)]):
            w_rows.append([
                (sh_in,                 ya, 1.540 + zb_off),
                (sh_in + sx * 0.085,    ya * 0.94, 1.588 + rad_z),
                (sh_in + sx * 0.175,    ya * 0.80, 1.568 + zb_off * 0.6),
                (sh_in + sx * 0.235,    ya * 0.56, 1.522 + zb_off * 0.4),
            ])
        add_curved_plate(bm_pt, w_rows, thickness=0.016, dir_vec=(0.0, 0.0, 1.0))
        # Borda espessa contínua de Ouro Solar na extremidade externa, frontal e traseira da ombreira!
        add_ribbon_along_curve(bm_pg, [row[-1] for row in w_rows], width=0.016, depth=0.012, out_vec=(sx, 0.0, 0.4))
        add_ribbon_along_curve(bm_pg, w_rows[0],  width=0.014, depth=0.011, out_vec=(0.0, -1.0, 0.4))
        add_ribbon_along_curve(bm_pg, w_rows[-1], width=0.014, depth=0.011, out_vec=(0.0,  1.0, 0.4))

        # Camadas 2 & 3: Lâminas curvas escalonadas descendo pelo deltoide/bíceps superior
        for tier, (dx_c, dz_c, r_arm) in enumerate([(0.190, 1.495, 0.092), (0.245, 1.468, 0.080)]):
            l_rows = [[], []]
            for s in range(9):
                a = math.radians(-85.0 + (s / 8.0) * 170.0)
                py = 0.020 + math.sin(a) * r_arm
                pz = dz_c + math.cos(a) * 0.062
                l_rows[0].append((sh_in + sx * (dx_c - 0.028), py, pz + 0.012))
                l_rows[1].append((sh_in + sx * (dx_c + 0.036), py, pz - 0.016))
            add_curved_plate(bm_pt, l_rows, thickness=0.012, dir_vec=(sx, 0.0, 0.5))
            add_ribbon_along_curve(bm_pg, l_rows[1], width=0.012, depth=0.009, out_vec=(sx, 0.0, 0.5))

        # Gema Safira facetada na frente da ombreira
        add_upright_diamond_gem(bm_ps, (sh_in + sx * 0.115, -0.096, 1.548), rw=0.022, rh=0.030, depth=0.013, facing_y=-1.0)
        add_upright_diamond_gem(bm_pg, (sh_in + sx * 0.115, -0.090, 1.548), rw=0.029, rh=0.038, depth=0.011, facing_y=-1.0)

        finalize_bone_mesh(f"Hero_V5_PauldronTi_{sx}", bm_pt, m_ti, arm_obj, bone_arm, 58.0, 1, 2.2)
        finalize_bone_mesh(f"Hero_V5_PauldronGold_{sx}", bm_pg, m_gold, arm_obj, bone_arm, 48.0, 0, 4.5)
        finalize_bone_mesh(f"Hero_V5_PauldronSapphire_{sx}", bm_ps, m_saph, arm_obj, bone_arm, 35.0, 0, 4.0)

    # --------------------------------------------------------------------------
    # D) BRACELETES ESCULPIDOS COM BARBATANA DE COTOVELO + SAFIRA + MANOPLAS (`ForeArm` / `Hand`)
    # --------------------------------------------------------------------------
    for sx, bone_fa, bone_hd in [(1.0, "mixamorig:LeftForeArm", "mixamorig:LeftHand"), (-1.0, "mixamorig:RightForeArm", "mixamorig:RightHand")]:
        bm_vt, bm_vg, bm_vs = bmesh.new(), bmesh.new(), bmesh.new()
        r_el = 0.056 if is_female else 0.064
        r_wr = 0.040 if is_female else 0.046
        # Cone anatômico elegante + crista/barbatana apontando para o cotovelo
        v_rows = []
        for r in range(6):
            tv = r / 5.0
            x = sx * (0.445 + tv * 0.255)
            rad = r_el * (1.0 - tv) + r_wr * tv
            row = []
            for s in range(15):
                a = (s / 14.0) * math.pi * 2.0
                # Leve crista externa no antebraço
                fin = (0.014 * (1.0 - tv)) if abs(math.cos(a)) > 0.7 and math.sin(a) > 0.0 else 0.0
                row.append((x, 0.024 + math.sin(a) * rad, 1.462 + math.cos(a) * (rad + fin)))
            v_rows.append(row)
        add_curved_plate(bm_vt, v_rows, thickness=0.009, dir_vec=(0.0, 0.0, 1.0))
        add_ribbon_along_curve(bm_vg, v_rows[0],  width=0.016, depth=0.010, out_vec=(-sx, 0.0, 0.0))
        add_ribbon_along_curve(bm_vg, v_rows[-1], width=0.015, depth=0.010, out_vec=(sx, 0.0, 0.0))
        # Gema Safira oval no topo do bracelete
        add_cyl(bm_vs, (sx * 0.525, 0.024, 1.462 + r_el + 0.005), 0.020, 0.014, 0.012, sides=14)
        add_cyl(bm_vg, (sx * 0.525, 0.024, 1.462 + r_el),         0.026, 0.024, 0.010, sides=14)
        finalize_bone_mesh(f"Hero_V5_VambraceTi_{sx}", bm_vt, m_ti, arm_obj, bone_fa, 55.0, 1, 2.8)
        finalize_bone_mesh(f"Hero_V5_VambraceGold_{sx}", bm_vg, m_gold, arm_obj, bone_fa, 48.0, 0, 4.8)
        finalize_bone_mesh(f"Hero_V5_VambraceSapphire_{sx}", bm_vs, m_saph, arm_obj, bone_fa, 35.0, 0, 4.0)

        # Manopla: placa dorsal da mão + juntas douradas dos dedos!
        bm_ht, bm_hg = bmesh.new(), bmesh.new()
        add_box(bm_ht, (sx * 0.765, 0.012, 1.474), (0.075, 0.068, 0.018))
        for k_x in (0.795, 0.825):
            add_box(bm_hg, (sx * k_x, 0.012, 1.474), (0.016, 0.068, 0.020))
        finalize_bone_mesh(f"Hero_V5_GauntletBack_{sx}", bm_ht, m_ti, arm_obj, bone_hd, 48.0, 0, 3.5)
        finalize_bone_mesh(f"Hero_V5_GauntletKnuckles_{sx}", bm_hg, m_gold, arm_obj, bone_hd, 45.0, 0, 5.0)

    # --------------------------------------------------------------------------
    # E) CINTURÃO TÁTICO MULTICAMADA + TIRA DIAGONAL + TASSETS LARGOS EM ESCUDO (`Hips`/`UpLeg`)
    # --------------------------------------------------------------------------
    bm_bd, bm_bg = bmesh.new(), bmesh.new()
    b_rx = 0.168 if is_female else 0.175
    b_ry = 0.155 if is_female else 0.162
    belt_pts = [[], []]
    for s in range(25):
        a = (s / 24.0) * math.pi * 2.0
        px, py = math.sin(a) * b_rx, -0.020 - math.cos(a) * b_ry
        belt_pts[0].append((px, py, 1.005))
        belt_pts[1].append((px, py, 1.062))
    add_curved_plate(bm_bd, belt_pts, thickness=0.014, dir_vec=(0.0, -1.0, 0.0))
    add_ribbon_along_curve(bm_bg, belt_pts[1], width=0.010, depth=0.008, out_vec=(0.0, -1.0, 0.0))
    add_ribbon_along_curve(bm_bg, belt_pts[0], width=0.010, depth=0.008, out_vec=(0.0, -1.0, 0.0))
    # Fivela central chevron dourada + tira diagonal tática no quadril
    add_upright_diamond_gem(bm_bg, (0.0, -0.184, 1.034), rw=0.042, rh=0.036, depth=0.018, facing_y=-1.0)
    diag_pts = []
    for s in range(11):
        t = s / 10.0
        a = math.radians(-58.0 + t * 116.0)
        diag_pts.append((math.sin(a) * (b_rx + 0.012), -0.020 - math.cos(a) * (b_ry + 0.012), 1.028 - t * 0.075))
    add_ribbon_along_curve(bm_bd, diag_pts, width=0.028, depth=0.012, out_vec=(0.0, -1.0, 0.0))
    add_box(bm_bg, (0.112, -0.158, 0.962), (0.032, 0.026, 0.036), (0, -18, 0))
    finalize_bone_mesh("Hero_V5_BeltLeather", bm_bd, m_leather, arm_obj, "mixamorig:Hips", 50.0, 0, 3.8)
    finalize_bone_mesh("Hero_V5_BeltGold", bm_bg, m_gold, arm_obj, "mixamorig:Hips", 45.0, 0, 5.0)

    # Tassets Largos em Escudo envolvendo a FRENTE-LATERAL das coxas + Tiras de Coldre Táticas na calça!
    for sx, bone_leg in [(1.0, "mixamorig:LeftUpLeg"), (-1.0, "mixamorig:RightUpLeg")]:
        bm_tt, bm_tg, bm_strap = bmesh.new(), bmesh.new(), bmesh.new()
        # Escudo tasset curvo envolvendo ângulo de 30° (frente-lateral) até 135° (trás-lateral) — visível de frente e perfil!
        t_rows = []
        for r, (z_val, rad_mul, span_mul) in enumerate([(1.032, 1.00, 1.00), (0.910, 1.06, 1.05), (0.785, 1.04, 0.72), (0.695, 1.02, 0.24)]):
            cx_l = sx * (0.125 + r * 0.008)
            rad_t = (0.112 if is_female else 0.116) * rad_mul
            row = []
            for s in range(7):
                u = (s / 6.0) * 2.0 - 1.0
                ang = math.radians(82.0 + u * 54.0 * span_mul)
                px = cx_l + sx * math.sin(ang) * rad_t
                py = -0.015 - math.cos(ang) * rad_t
                row.append((px, py, z_val))
            t_rows.append(row)
        add_curved_plate(bm_tt, t_rows, thickness=0.012, dir_vec=(sx, -0.3, 0.0))
        add_ribbon_along_curve(bm_tg, t_rows[0], width=0.014, depth=0.010, out_vec=(sx, -0.3, 0.0))
        add_ribbon_along_curve(bm_tg, [row[0] for row in t_rows], width=0.013, depth=0.010, out_vec=(sx * 0.6, -0.8, 0.0))
        add_ribbon_along_curve(bm_tg, [row[-1] for row in t_rows], width=0.013, depth=0.010, out_vec=(sx * 0.6, 0.8, 0.0))

        # Tira tática de couro abraçando justa a coxa (sem folga!)
        th_pts = []
        for s in range(17):
            a = (s / 16.0) * math.pi * 2.0
            th_pts.append((sx * 0.132 + math.sin(a) * 0.086, -0.004 - math.cos(a) * 0.086, 0.680 + math.sin(a) * sx * 0.018))
        add_ribbon_along_curve(bm_strap, th_pts, width=0.024, depth=0.008, out_vec=(0.0, -1.0, 0.0))

        finalize_bone_mesh(f"Hero_V5_HipTassetTi_{sx}", bm_tt, m_ti, arm_obj, bone_leg, 58.0, 1, 2.5)
        finalize_bone_mesh(f"Hero_V5_HipTassetGold_{sx}", bm_tg, m_gold, arm_obj, bone_leg, 48.0, 0, 4.8)
        finalize_bone_mesh(f"Hero_V5_ThighStrapLeather_{sx}", bm_strap, m_leather, arm_obj, bone_leg, 48.0, 0, 3.8)

    # --------------------------------------------------------------------------
    # F) BOTAS VAN HELSING CYBERPUNK AAA (Joelheira Facetada + Caneleira Lisa Gunmetal + Tiras/Fivelas!)
    # --------------------------------------------------------------------------
    for sx, bone_shin, bone_foot in [(1.0, "mixamorig:LeftLeg", "mixamorig:LeftFoot"), (-1.0, "mixamorig:RightLeg", "mixamorig:RightFoot")]:
        bm_gt, bm_gg, bm_gc, bm_st, bm_fg = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
        greave_rows = []
        for r in range(9):
            tv = r / 8.0
            z = 0.135 + tv * 0.420
            cx_l = sx * (0.178 - tv * 0.036)
            cy_l = 0.060 - tv * 0.044
            rad_l = (0.062 + tv * 0.017) * (0.95 if is_female else 1.02)
            row = []
            for s in range(9):
                a = math.radians(-82.0 + (s / 8.0) * 164.0)
                px = cx_l + math.sin(a) * rad_l
                # Projeção central da joelheira facetada + caneleira aerodinâmica
                crest = max(0.0, math.cos(a)) * (0.018 if tv > 0.75 else 0.010)
                py = cy_l - math.cos(a) * rad_l - crest
                pz = z + (math.cos(a) * 0.022 if tv > 0.85 else 0.0)
                row.append((px, py, pz))
            greave_rows.append(row)
        add_curved_plate(bm_gt, greave_rows, thickness=0.012, dir_vec=(0.0, -1.0, 0.0))

        # Borda Ouro Solar no topo da joelheira + aro de separação abaixo do joelho
        add_ribbon_along_curve(bm_gg, greave_rows[-1], width=0.016, depth=0.011, out_vec=(0.0, -1.0, 0.0))
        add_ribbon_along_curve(bm_gg, greave_rows[6],  width=0.011, depth=0.009, out_vec=(0.0, -1.0, 0.0))

        # Fenda vertical luminosa Ciano nítida logo abaixo da joelheira
        lx = sx * 0.152
        add_box(bm_gc, (lx, -0.056, 0.435), (0.013, 0.014, 0.046), (6, 0, sx * -10))

        # 3–4 Tiras de couro completas envolvendo a panturrilha + Fivelas retangulares Ouro Solar na lateral externa!
        buckle_zs = (0.18, 0.26, 0.34, 0.42) if is_female else (0.20, 0.30, 0.40)
        for bz in buckle_zs:
            tv_b = (bz - 0.135) / 0.420
            cx_b = sx * (0.178 - tv_b * 0.036)
            cy_b = 0.060 - tv_b * 0.044
            rb = (0.067 + tv_b * 0.016) * (0.95 if is_female else 1.02)
            str_pts = [(cx_b + math.sin(math.radians(a)) * rb, cy_b - math.cos(math.radians(a)) * rb, bz) for a in range(60, 305, 20)]
            add_ribbon_along_curve(bm_st, str_pts, width=0.020, depth=0.009, out_vec=(0.0, 1.0, 0.0))
            # Fivela Ouro Solar bem definida na lateral externa da panturrilha
            add_box(bm_gg, (cx_b + sx * (rb + 0.006), cy_b + 0.005, bz), (0.018, 0.038, 0.024), (0, 0, sx * -10))

        # Tira + Fivela Ouro Solar no peito do pé da bota
        add_box(bm_fg, (sx * 0.205, -0.020, 0.082), (0.095, 0.024, 0.022), (22, 0, sx * -12))

        finalize_bone_mesh(f"Hero_V5_GreavesSteel_{sx}", bm_gt, m_boots, arm_obj, bone_shin, 55.0, 1, 1.8)
        finalize_bone_mesh(f"Hero_V5_BootGoldTrim_{sx}", bm_gg, m_gold, arm_obj, bone_shin, 45.0, 0, 4.8)
        finalize_bone_mesh(f"Hero_V5_BootCyanSlit_{sx}", bm_gc, m_glow, arm_obj, bone_shin, 35.0, 0, 4.5)
        finalize_bone_mesh(f"Hero_V5_BootCalfStraps_{sx}", bm_st, m_leather, arm_obj, bone_shin, 48.0, 0, 3.8)
        finalize_bone_mesh(f"Hero_V5_BootInstepStrap_{sx}", bm_fg, m_gold, arm_obj, bone_foot, 45.0, 0, 4.8)

    # --------------------------------------------------------------------------
    # G) CAPA ESFARRAPADA CASTLEVANIA FRANZIDA SOB AS OMBREIRAS + OUROS DOURADO (♦)
    # --------------------------------------------------------------------------
    bm_cape = bmesh.new()
    cols, rows = 24, 18
    z_bot = 0.300
    tatter_offsets = [0.24, 0.06, 0.30, 0.02, 0.18, 0.05, 0.14, 0.00, 0.16, 0.03, 0.08, 0.00, 0.00, 0.08, 0.03, 0.16, 0.00, 0.14, 0.05, 0.18, 0.02, 0.30, 0.06, 0.24, 0.26]
    gf, gb = [], []
    for r in range(rows + 1):
        vt = r / float(rows)
        rf, rb = [], []
        for c in range(cols + 1):
            u = (c / float(cols)) * 2.0 - 1.0
            # Linha superior ARQUEADA que se encaixa sob as ombreiras e colarinho (ZERO régua reta!)
            z_top = 1.525 - (u * u) * 0.045
            tatter = tatter_offsets[c % len(tatter_offsets)] * (vt ** 2.15)
            z = z_top - vt * (z_top - z_bot) + tatter
            half_w = 0.180 + vt * 0.265
            x = u * half_w
            # Pregas/dobras naturais profundas de tecido pesado
            pleat = (math.sin(u * math.pi * 6.0) * 0.024 + math.cos(u * math.pi * 3.0) * 0.014) * (0.20 + 0.80 * vt)
            arch = (1.0 - u * u) * 0.035
            y = 0.140 + vt * 0.115 + arch + pleat
            rf.append(bm_cape.verts.new((x, y, z)))
            rb.append(bm_cape.verts.new((x, y + 0.010, z)))
        gf.append(rf)
        gb.append(rb)
    for r in range(rows):
        for c in range(cols):
            bm_cape.faces.new((gb[r][c], gb[r][c + 1], gb[r + 1][c + 1], gb[r + 1][c]))
            bm_cape.faces.new((gf[r][c + 1], gf[r][c], gf[r + 1][c], gf[r + 1][c + 1]))
    finalize_bone_mesh("Hero_V5_CastlevaniaCape", bm_cape, m_cape, arm_obj, "mixamorig:Spine2", 65.0, 0, 2.0)

    bm_dg, bm_dd = bmesh.new(), bmesh.new()
    add_concave_diamond_plate(bm_dg, bm_dd, (0.0, 0.242, 1.215), rw=0.098, rh=0.152, depth=0.016, facing_y=1.0, pitch_deg=-5.0)
    finalize_bone_mesh("Hero_V5_CapeGoldenDiamond", bm_dg, m_gold, arm_obj, "mixamorig:Spine2", 45.0, 0, 4.8)
    finalize_bone_mesh("Hero_V5_CapeDiamondDark", bm_dd, m_obs, arm_obj, "mixamorig:Spine2", 45.0, 0, 4.8)


def render_v5_previews(out_front, out_back, out_mask):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 1.15
    scene.eevee.bloom_intensity = 0.06
    scene.eevee.use_gtao = True
    scene.eevee.taa_render_samples = 32
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("HeroV5World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*srgb_to_linear((0.08, 0.11, 0.15)), 1.0)
        bg.inputs["Strength"].default_value = 1.20

    bpy.ops.object.light_add(type='SUN', location=(2.2, -3.0, 3.6), rotation=(math.radians(52), math.radians(14), math.radians(24)))
    bpy.context.active_object.data.energy = 3.8
    bpy.ops.object.light_add(type='SUN', location=(-2.4, -2.0, 2.4), rotation=(math.radians(46), math.radians(-18), math.radians(-38)))
    bpy.context.active_object.data.energy = 2.4
    bpy.ops.object.light_add(type='SUN', location=(0.0, 3.2, 3.0), rotation=(math.radians(48), 0.0, math.radians(180)))
    bpy.context.active_object.data.energy = 3.8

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

    target.location = (0.0, -0.04, 1.72)
    cam.location = (0.28, -0.82, 1.76)
    cam.data.lens = 60
    scene.render.resolution_x = 768
    scene.render.resolution_y = 768
    scene.render.filepath = out_mask
    bpy.ops.render.render(write_still=True)

    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY'):
            bpy.data.objects.remove(o, do_unlink=True)


def build_hero_v5(is_female):
    tag = "Female" if is_female else "Male"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=BASE_FBX)

    for obj in list(bpy.data.objects):
        if obj.type in ('CAMERA', 'LIGHT') or obj.name.startswith("Cocar_") or obj.name.startswith("Hero_ThirdEye"):
            bpy.data.objects.remove(obj, do_unlink=True)

    arm = bpy.data.objects["Armature"]
    ch = bpy.data.objects["Ch05"]
    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()

    # 1. Limpa lixo tribal + cabeça E pescoço antigos de Ch05 (Z > 1.52 -> evita triângulos amassados na garganta!)
    bm = bmesh.new()
    bm.from_mesh(ch.data)
    mw = ch.matrix_world
    del_f = []
    for f in bm.faces:
        c = sum((mw @ v.co for v in f.verts), mathutils.Vector()) / len(f.verts)
        if f.material_index == 2 or (f.material_index == 1 and 0.465 <= c.z <= 0.975) or (c.z > 1.525 and abs(c.x) < 0.12):
            del_f.append(f)
    if del_f:
        bmesh.ops.delete(bm, geom=del_f, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')

    # Remodelagem suave radial + alisamento Laplaciano nas axilas/ombros (ZERO amassado, ZERO clipping no subaco!)
    w2l = mw.inverted()
    smooth_armpit_verts = []
    for v in bm.verts:
        wco = mw @ v.co
        if is_female:
            if 1.36 < wco.z < 1.58 and abs(wco.x) < 0.25:
                t_sh = math.sin(max(0.0, min(1.0, (wco.z - 1.36) / 0.22)) * math.pi)
                wco.x *= (1.0 - 0.11 * t_sh)
            if 1.04 < wco.z < 1.32 and abs(wco.x) < 0.22:
                t_w = math.sin(max(0.0, min(1.0, (wco.z - 1.04) / 0.28)) * math.pi)
                wco.x *= (1.0 - 0.19 * t_w)
                wco.y *= (1.0 - 0.09 * t_w)
            if 0.80 < wco.z < 1.06 and abs(wco.x) < 0.26:
                t_h = math.sin(max(0.0, min(1.0, (wco.z - 0.80) / 0.26)) * math.pi)
                wco.x *= (1.0 + 0.08 * t_h)

        # Recuo RADIAL SUAVE (com falloff contínuo, NUNCA degrau seco!) no tórax superior e axilas:
        # Mantém o sub-traje 100% liso e escondido por baixo da couraça e ombreiras!
        if 1.28 < wco.z < 1.58 and abs(wco.x) < 0.28:
            tz = math.sin(max(0.0, min(1.0, (wco.z - 1.28) / 0.30)) * math.pi)
            tx = max(0.0, 1.0 - max(0.0, (abs(wco.x) - 0.14) / 0.14))
            pull = 0.16 * tz * tx
            wco.x *= (1.0 - pull * 0.55)
            wco.y = -0.005 + (wco.y + 0.005) * (1.0 - pull)

        # Braços superiores e axilas: afina suavemente ao redor do eixo real do braço (Z=1.47, Y=0.024) com falloff contínuo!
        if 0.15 < abs(wco.x) < 0.72 and 1.28 < wco.z < 1.62:
            t_arm = math.sin(max(0.0, min(1.0, (abs(wco.x) - 0.15) / 0.57)) * math.pi)
            arm_slim = (0.24 if is_female else 0.18) * (0.45 + 0.55 * t_arm)
            wco.z = 1.472 + (wco.z - 1.472) * (1.0 - arm_slim)
            wco.y = 0.024 + (wco.y - 0.024) * (1.0 - arm_slim)
            if 0.14 < abs(wco.x) < 0.45:
                smooth_armpit_verts.append(v)

        # Canelas sob a greva: recuo suave radial
        if 0.12 < wco.z < 0.54 and wco.y < 0.03:
            tl = math.sin(max(0.0, min(1.0, (wco.z - 0.12) / 0.42)) * math.pi)
            wco.y += 0.010 * tl

        v.co = w2l @ wco

    # 6 passadas de suavização Laplaciana nas axilas e ombros -> ZERO vincos, ZERO dobras, sub-traje 100% sedoso!
    if smooth_armpit_verts:
        for _ in range(6):
            bmesh.ops.smooth_vert(bm, verts=smooth_armpit_verts, factor=0.50, use_axis_x=True, use_axis_y=True, use_axis_z=True)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ch.data)
    bm.free()
    ch.data.update()

    # 2. Materiais PBR AAA calibrados (usando as texturas reais do Flow + tecido nobre real na capa!)
    royal_cloth = (os.path.join(UNITY_PBR_DIR, "mat_fabric_royal.jpg"), os.path.join(UNITY_PBR_DIR, "mat_fabric_royal_normal.png"))
    m_mask    = make_mat(f"Mat_V5_{tag}_Mask",     pbr_pair("mask"),     (0.92, 0.91, 0.88), 0.24, 1.6, 0.22, 0.68, 0.75)
    m_cocar   = make_mat(f"Mat_V5_{tag}_Cocar",    pbr_pair("cocar"),    (0.92, 0.90, 0.86), 0.18, 2.2, 0.28, 0.55, 0.75)
    m_ti      = make_mat(f"Mat_V5_{tag}_Titanium", pbr_pair("titanium"), (0.91, 0.93, 0.96), 0.22, 1.5, 0.24, 0.80, 0.40)
    m_gold    = make_mat(f"Mat_V5_{tag}_Gold",     pbr_pair("gold"),     (0.96, 0.78, 0.28), 0.25, 2.2, 0.22, 0.94, 0.80)
    m_hexmesh = make_mat(f"Mat_V5_{tag}_HexMesh",  pbr_pair("hexmesh"),  (0.14, 0.16, 0.20), 0.25, 7.5, 0.36, 0.72, 0.95)
    m_obs     = make_mat(f"Mat_V5_{tag}_Obsidian", pbr_pair("titanium"), (0.11, 0.13, 0.17), 0.65, 2.0, 0.26, 0.84, 0.40)
    m_saph    = make_mat(f"Mat_V5_{tag}_Sapphire", pbr_pair("sapphire"), (0.10, 0.48, 0.95), 0.12, 2.0, 0.08, 0.28, 0.65, (0.10, 0.45, 0.98), 0.75)
    m_cyan    = make_mat(f"Mat_V5_{tag}_Crystal",  pbr_pair("crystal"),  (0.12, 0.90, 0.98), 0.15, 1.8, 0.10, 0.18, 0.65, (0.10, 0.90, 1.00), 1.45)
    m_glow    = make_mat(f"Mat_V5_{tag}_OpticCyan",pbr_pair("crystal"),  (0.16, 0.95, 1.00), 0.25, 2.0, 0.06, 0.10, 0.35, (0.12, 0.95, 1.00), 2.15)
    m_leather = make_mat(f"Mat_V5_{tag}_Leather",  pbr_pair("leather"),  (0.11, 0.12, 0.15), 0.32, 3.8, 0.56, 0.10, 0.72)
    # Caneleiras & Botas: Titânio Escovado Escuro elegante (ZERO textura escamosa de peixe!)
    m_boots   = make_mat(f"Mat_V5_{tag}_BootSteel",pbr_pair("titanium"), (0.28, 0.31, 0.36), 0.62, 1.8, 0.26, 0.86, 0.42)
    # Capa Castlevania: Tecido pesado carvão-obsidiana fosco (ZERO xadrez azul -> Ouros Dourado ♦ destaca 100%!)
    m_cape    = make_mat(f"Mat_V5_{tag}_CapeCloth",pbr_pair("leather"),  (0.09, 0.10, 0.12), 0.72, 5.5, 0.88, 0.03, 0.55)

    # Aplica UVs em espaço mundo no Ch05 (Cota Hexagonal + Couro Tático + Botas + Luvas)
    apply_world_box_uvs(ch.data, scale=3.2, world_mat=ch.matrix_world)
    ch.data.materials.clear()
    for m_slot in (m_hexmesh, m_leather, m_boots, m_obs):
        ch.data.materials.append(m_slot)
    for poly in ch.data.polygons:
        c = sum((mw @ ch.data.vertices[vi].co for vi in poly.vertices), mathutils.Vector()) / len(poly.vertices)
        if c.z < 0.48:
            poly.material_index = 2
        elif c.z < 0.99:
            poly.material_index = 1
        elif abs(c.x) > 0.69 and c.z > 1.34:
            poly.material_index = 3
        else:
            poly.material_index = 0
    ch.data.update()

    # 3. Máscara Aprovada + 3º Olho 100% Reto + Cocar 10 Penas
    build_approved_mask_and_cocar(arm, is_female, m_mask, m_cocar, m_gold, m_obs, m_cyan, m_glow)

    # 4. Armadura V5 AAA Corpo Inteiro + Capa Franzida + Ouros ♦
    build_v5_aaa_body_armor(arm, is_female, m_ti, m_gold, m_obs, m_saph, m_glow, m_boots, m_leather, m_cape)

    # Remove imagens órfãs antigas
    for img in list(bpy.data.images):
        if "mixamo-mini" in img.filepath or not os.path.exists(bpy.path.abspath(img.filepath)):
            bpy.data.images.remove(img)

    os.makedirs(BLEND_OUT_DIR, exist_ok=True)
    os.makedirs(CHAR_OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    pf = os.path.join(ARTIFACT_DIR, f"preview_hero_{tag.lower()}_v5_front.png")
    pb = os.path.join(ARTIFACT_DIR, f"preview_hero_{tag.lower()}_v5_back.png")
    pm = os.path.join(ARTIFACT_DIR, f"preview_hero_{tag.lower()}_v5_mask.png")
    render_v5_previews(pf, pb, pm)
    for src in (pf, pb, pm):
        shutil.copy2(src, os.path.join(PREVIEW_DIR, os.path.basename(src)))

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND_OUT_DIR, f"Hero_{tag}_Deity_AAA.blend"))
    fbx_path = os.path.join(CHAR_OUT_DIR, f"Hero_{tag}_Base.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path, use_selection=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False, object_types={'ARMATURE', 'MESH'}, use_mesh_modifiers=True,
        mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='COPY', embed_textures=True,
        axis_forward='-Z', axis_up='Y',
    )
    print(f"[BLENDER AAA V5] Hero_{tag}_Base concluido -> {fbx_path}")


if __name__ == "__main__":
    build_hero_v5(is_female=False)
    build_hero_v5(is_female=True)
    print("[BLENDER AAA V5] Protagonistas Masculino e Feminino V5 concluidos!")
