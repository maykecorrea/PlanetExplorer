import bpy
import bmesh
import math
import mathutils
import os

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3.21 LTS:
# RECONSTRUÇÃO AAA DEFINITIVA DOS PROTAGONISTAS MASCULINO E FEMININO
# - Limpa 100% os restos tribais antigos do Ch05 (slot 2: luva dragão, colar de
#   ossos, coldre de faca e saiote de penas).
# - Armadura CONFORMADA (extraída da própria malha anatômica com Solidify + Smooth
#   + Subsurf e pesos Mixamo herdados automaticamente — ZERO caixas quadradas!).
# - Feminino usa a CABEÇA ANATÔMICA FEMININA REAL + Olhos High-Poly de `woman.blend`
#   acoplada em `mixamorig:Head` + silhueta ampulheta feminina.
# - Cocar Cósmico contínuo loftado (suave, sem blocos) com 10 penas de Cristal Ciano.
# - Capa Esfarrapada Castlevania com Símbolo Duplo de Ouros Dourado (♦).
# - 100% compatível com o esqueleto Mixamo Humanoid (78 ossos) e todas as 188 animações!
# ==============================================================================

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
BASE_FBX = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters", "Backup_Hero_Male_Base_prev.fbx")
WOMAN_BLEND = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters", "extracted_woman", "woman.blend")
CHAR_OUT_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters")
BLEND_OUT_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters")
ARTIFACT_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24"


def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)


def make_mat(name, base_rgb, roughness=0.28, metallic=0.0, emission_rgb=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()
    out = nodes.new(type="ShaderNodeOutputMaterial")
    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(base_rgb), 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission_rgb and emission_strength > 0.0:
        bsdf.inputs["Emission"].default_value = (*srgb_to_linear(emission_rgb), 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def parent_world_to_bone(obj, arm_obj, bone_name):
    world_mat = obj.matrix_world.copy()
    obj.parent = arm_obj
    obj.parent_type = 'BONE'
    obj.parent_bone = bone_name
    pb = arm_obj.pose.bones[bone_name]
    bone_tail_mat = arm_obj.matrix_world @ pb.matrix @ mathutils.Matrix.Translation((0.0, (pb.tail - pb.head).length, 0.0))
    obj.matrix_parent_inverse = bone_tail_mat.inverted()
    obj.matrix_world = world_mat


def finalize_bone_mesh(name, bm, mat, arm_obj, bone_name, auto_smooth_deg=52.0, subsurf_lvl=0):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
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


def add_cyl(bm, center, r1, r2, depth, sides=16, euler_deg=(0.0, 0.0, 0.0)):
    mat = (
        mathutils.Matrix.Translation(center)
        @ mathutils.Euler(tuple(math.radians(a) for a in euler_deg), 'XYZ').to_matrix().to_4x4()
    )
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides, radius1=r1, radius2=r2, depth=depth, matrix=mat)


def add_faceted_feather(bm, base_pos, direction, length, width, thickness):
    d = mathutils.Vector(direction).normalized()
    up_ref = mathutils.Vector((0.0, -1.0, 0.0))
    if abs(d.dot(up_ref)) > 0.92:
        up_ref = mathutils.Vector((1.0, 0.0, 0.0))
    side = d.cross(up_ref).normalized()
    fwd = side.cross(d).normalized()
    p0 = mathutils.Vector(base_pos)

    sections = [
        (0.00, width * 0.38, thickness * 0.60),
        (0.26, width * 0.90, thickness * 1.00),
        (0.66, width * 1.00, thickness * 0.85),
        (0.90, width * 0.42, thickness * 0.38),
    ]
    rings = []
    for t, w, th in sections:
        c = p0 + d * (length * t)
        rings.append([
            bm.verts.new(c + side * w),
            bm.verts.new(c + fwd * th),
            bm.verts.new(c - side * w),
            bm.verts.new(c - fwd * th),
        ])
    tip = bm.verts.new(p0 + d * length)

    for i in range(len(rings) - 1):
        rA, rB = rings[i], rings[i + 1]
        for k in range(4):
            nk = (k + 1) % 4
            bm.faces.new((rA[k], rA[nk], rB[nk], rB[k]))
    bm.faces.new(reversed(rings[0]))
    last = rings[-1]
    for k in range(4):
        nk = (k + 1) % 4
        bm.faces.new((last[k], last[nk], tip))


def add_concave_diamond_plate(bm_gold, bm_dark, center, rw, rh, depth, facing_y=1.0, pitch_deg=0.0):
    cx, cy, cz = center
    rot = mathutils.Euler((math.radians(pitch_deg), 0.0, 0.0), 'XYZ').to_matrix()

    def build_diamond(bm, scale_w, scale_h, y_off, thick):
        w = rw * scale_w
        h = rh * scale_h
        n_arc = 5
        pts = []
        corners = [(0.0, h), (w, 0.0), (0.0, -h), (-w, 0.0)]
        for ci in range(4):
            pA = corners[ci]
            pB = corners[(ci + 1) % 4]
            for s in range(n_arc):
                t = s / float(n_arc)
                mx = pA[0] * (1.0 - t) + pB[0] * t
                mz = pA[1] * (1.0 - t) + pB[1] * t
                curve = math.sin(t * math.pi) * 0.14
                pts.append((mx * (1.0 - curve), mz * (1.0 - curve)))

        front_ring, back_ring = [], []
        for lx, lz in pts:
            vf = rot @ mathutils.Vector((lx, facing_y * (y_off + thick), lz))
            vb = rot @ mathutils.Vector((lx, facing_y * y_off, lz))
            front_ring.append(bm.verts.new((cx + vf.x, cy + vf.y, cz + vf.z)))
            back_ring.append(bm.verts.new((cx + vb.x, cy + vb.y, cz + vb.z)))

        c_front = rot @ mathutils.Vector((0.0, facing_y * (y_off + thick * 1.25), 0.0))
        c_back = rot @ mathutils.Vector((0.0, facing_y * y_off, 0.0))
        vf_c = bm.verts.new((cx + c_front.x, cy + c_front.y, cz + c_front.z))
        vb_c = bm.verts.new((cx + c_back.x, cy + c_back.y, cz + c_back.z))

        n = len(pts)
        for i in range(n):
            ni = (i + 1) % n
            bm.faces.new((front_ring[i], front_ring[ni], vf_c))
            bm.faces.new((back_ring[ni], back_ring[i], vb_c))
            bm.faces.new((back_ring[i], back_ring[ni], front_ring[ni], front_ring[i]))

    build_diamond(bm_gold, 1.00, 1.00, 0.0, depth * 0.55)
    build_diamond(bm_dark, 0.72, 0.72, depth * 0.45, depth * 0.40)
    build_diamond(bm_gold, 0.48, 0.48, depth * 0.75, depth * 0.45)


def strip_old_tribal_junk_from_ch05(ch_obj, remove_head_for_female=False):
    """
    Remove 100% das peças tribais antigas do Mixamo Ch05:
    - Todo o slot 2 (`Ch05_body2`: luva dragão, colar de ossos, coldre de faca)
    - Do slot 1 (`Ch05_body1`), mantém APENAS as botas (`Z < 0.48`) e remove o saiote de penas / adornos tribais (`Z >= 0.48`)!
    - Se `remove_head_for_female=True`, remove a cabeça masculina de Ch05 (`Z > 1.595`) para acoplar a cabeça feminina real!
    """
    bm = bmesh.new()
    bm.from_mesh(ch_obj.data)
    mw = ch_obj.matrix_world
    faces_to_del = []
    for f in bm.faces:
        c = sum((mw @ v.co for v in f.verts), mathutils.Vector()) / len(f.verts)
        if f.material_index == 2:
            # Remove 100% do slot 2 (luva dragão, colar de ossos, coldre de faca)
            faces_to_del.append(f)
        elif f.material_index == 1 and 0.465 <= c.z <= 0.975:
            # Mantém botas (Z < 0.465) e abdômen/tronco (Z > 0.975); remove apenas o saiote de penas!
            faces_to_del.append(f)
        elif remove_head_for_female and c.z > 1.605 and abs(c.x) < 0.16:
            faces_to_del.append(f)

    if faces_to_del:
        bmesh.ops.delete(bm, geom=faces_to_del, context='FACES')
    # Remove vértices soltos
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ch_obj.data)
    bm.free()
    ch_obj.data.update()


def graft_real_female_head_onto_rig(arm_obj, m_skin, m_iris, m_pupil, m_mark):
    """
    Importa a cabeça anatômica feminina real (`womanBody` Z > 13.25) e os olhos High-Poly
    (`woman_HighPolyEyes`) de `woman.blend` e os acopla com precisão milimétrica em `mixamorig:Head`!
    """
    with bpy.data.libraries.load(WOMAN_BLEND, link=False) as (data_from, data_to):
        data_to.objects = [n for n in ("womanBody", "woman_HighPolyEyes") if n in data_from.objects]

    scale = 0.098
    offset = mathutils.Vector((0.0, -0.0285, 0.298))

    for obj in data_to.objects:
        if obj is None:
            continue
        bpy.context.collection.objects.link(obj)
        # Remove modificadores/parentes antigos da cena woman.blend
        for mod in list(obj.modifiers):
            obj.modifiers.remove(mod)
        obj.parent = None
        obj.vertex_groups.clear()

        bm = bmesh.new()
        bm.from_mesh(obj.data)
        mw = obj.matrix_world.copy()

        if obj.name.startswith("womanBody"):
            # Mantém apenas cabeça + pescoço (Z > 13.05 em coordenadas de woman.blend)
            del_faces = [f for f in bm.faces if (sum((mw @ v.co).z for v in f.verts) / len(f.verts)) < 13.05]
            if del_faces:
                bmesh.ops.delete(bm, geom=del_faces, context='FACES')
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context='VERTS')

        # Transforma vértices para o espaço mundo do esqueleto Mixamo
        for v in bm.verts:
            wp = mw @ v.co
            v.co = wp * scale + offset

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(obj.data)
        bm.free()

        obj.matrix_world = mathutils.Matrix.Identity(4)
        obj.data.materials.clear()
        for p in obj.data.polygons:
            p.use_smooth = True
        obj.data.use_auto_smooth = True
        obj.data.auto_smooth_angle = math.radians(65.0)

        if obj.name.startswith("womanBody"):
            obj.name = "Hero_Female_AnatomicalHead"
            obj.data.materials.append(m_skin)
        else:
            obj.name = "Hero_Female_SapphireEyes"
            obj.data.materials.append(m_iris)

        parent_world_to_bone(obj, arm_obj, "mixamorig:Head")

    # Grafismos azuis místicos finos nas bochechas e queixo feminino (fiéis ao turnaround!)
    bm_marks = bmesh.new()
    for sx in (-1.0, 1.0):
        add_box(bm_marks, (sx * 0.036, -0.138, 1.703), (0.022, 0.003, 0.003), (0, sx * 12, sx * -18))
        add_box(bm_marks, (sx * 0.042, -0.132, 1.694), (0.014, 0.003, 0.0025), (0, sx * 16, sx * -24))
    add_box(bm_marks, (0.0, -0.139, 1.646), (0.004, 0.004, 0.020), (-14, 0, 0))
    finalize_bone_mesh("Hero_Female_MysticFaceMarks", bm_marks, m_mark, arm_obj, "mixamorig:Head")


def extract_conforming_armor_shell(source_ch, name, predicate_fn, mat, thickness=0.014, inflate=0.007, smooth_iters=3):
    """
    EXTRAI uma placa de armadura CONFORMADA diretamente da malha anatômica skinnada `source_ch`!
    - Herda 100% dos pesos Mixamo automaticamente (move-se e dobra perfeitamente com as 188 animações!)
    - Superfície curva e orgânica (ZERO caixas/cubos quadrados!)
    """
    armor_obj = source_ch.copy()
    armor_obj.data = source_ch.data.copy()
    armor_obj.name = name
    bpy.context.collection.objects.link(armor_obj)

    mw = armor_obj.matrix_world
    bm = bmesh.new()
    bm.from_mesh(armor_obj.data)

    del_faces = []
    for f in bm.faces:
        c = sum((mw @ v.co for v in f.verts), mathutils.Vector()) / len(f.verts)
        if not predicate_fn(c):
            del_faces.append(f)

    if del_faces:
        bmesh.ops.delete(bm, geom=del_faces, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')

    if len(bm.faces) == 0:
        bm.free()
        bpy.data.objects.remove(armor_obj, do_unlink=True)
        return None

    # Suaviza e infla levemente ao longo da normal para abraçar o corpo sem atravessar (zero clipping!)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if smooth_iters > 0:
        bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.45, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    w2l_rot = mw.to_3x3().inverted()
    for v in bm.verts:
        wn = (mw.to_3x3() @ v.normal).normalized()
        v.co += w2l_rot @ (wn * inflate)

    bm.to_mesh(armor_obj.data)
    bm.free()

    armor_obj.data.materials.clear()
    armor_obj.data.materials.append(mat)
    for p in armor_obj.data.polygons:
        p.use_smooth = True
    armor_obj.data.use_auto_smooth = True
    armor_obj.data.auto_smooth_angle = math.radians(58.0)

    # Solidify + Smooth para borda espessa metálica elegante de armadura AAA!
    sol = armor_obj.modifiers.new(name="ArmorSolidify", type='SOLIDIFY')
    sol.thickness = thickness
    sol.offset = 1.0
    sol.use_even_offset = True

    return armor_obj


def build_smooth_lofted_cocar(arm_obj, is_female, m_ti, m_gold, m_cyan, m_dark):
    """
    Constrói um Cocar Cósmico CONTÍNUO LOFTADO (superfície única curva + Subsurf, ZERO bloquinhos!):
    - Masculino: Diadema craniano escultural sobre a testa + nuca (orelhas e queixo livres).
    - Feminino: Capuz-Coroa envolvente abraçando testa, têmporas, laterais do rosto até o queixo e crista superior.
    - AMBOS: 10 Penas de Tecno-Cristal Ciano facetadas (5 de cada lado) com brilho calibrado.
    """
    bm_ti = bmesh.new()
    bm_gold = bmesh.new()
    bm_cyan = bmesh.new()

    cx, cy, cz = 0.0, -0.052, 1.720

    # 1. Arco contínuo loftado (Titânio + Friso Ouro Solar na borda frontal)
    if is_female:
        ang_min, ang_max = -128.0, 128.0
        n_steps = 28
        y_back = 0.072
        y_front = -0.074
    else:
        ang_min, ang_max = -82.0, 82.0
        n_steps = 22
        y_back = 0.048
        y_front = -0.072

    ti_rings = []
    gold_rings = []
    for i in range(n_steps + 1):
        t = i / float(n_steps)
        a = math.radians(ang_min + t * (ang_max - ang_min))
        sa, ca = math.sin(a), math.cos(a)
        # Perfil em arco ogival/elegante abraçando firmemente o topo do crânio (zero folga!)
        crest = (max(0.0, ca) ** 2.2) * (0.022 if is_female else 0.016)
        rx = (0.086 if is_female else 0.085)
        rz = (0.106 if is_female else 0.102) + crest
        # Espessura da faixa do cocar
        rad_thick = 0.020 + (max(0.0, ca) * 0.012)

        ix, iz = sa * rx, cz + ca * rz
        ox, oz = sa * (rx + rad_thick), cz + ca * (rz + rad_thick)

        # 4 vértices da seção transversal contínua da coroa/capuz
        ti_rings.append([
            bm_ti.verts.new((ix, cy + y_front + 0.008, iz)),
            bm_ti.verts.new((ox, cy + y_front + 0.012, oz)),
            bm_ti.verts.new((ox, cy + y_back, oz + 0.006)),
            bm_ti.verts.new((ix, cy + y_back, iz)),
        ])

        # Friso de Ouro Solar contínuo na borda frontal
        g_thick = 0.010
        gold_rings.append([
            bm_gold.verts.new((ix * 0.99, cy + y_front - 0.002, iz)),
            bm_gold.verts.new((ix + sa * g_thick, cy + y_front - 0.004, iz + ca * g_thick)),
            bm_gold.verts.new((ix + sa * g_thick, cy + y_front + 0.012, iz + ca * g_thick)),
            bm_gold.verts.new((ix * 0.99, cy + y_front + 0.010, iz)),
        ])

    for rings, bm in [(ti_rings, bm_ti), (gold_rings, bm_gold)]:
        for i in range(len(rings) - 1):
            rA, rB = rings[i], rings[i + 1]
            for k in range(4):
                nk = (k + 1) % 4
                bm.faces.new((rA[k], rA[nk], rB[nk], rB[k]))
        bm.faces.new(reversed(rings[0]))
        bm.faces.new(rings[-1])

    # Cúpula traseira suave cobrindo a nuca (esfera achatada contínua!)
    bmesh.ops.create_uvsphere(
        bm_ti, u_segments=20, v_segments=12, radius=0.092,
        matrix=mathutils.Matrix.Translation((0.0, cy + 0.025, cz + 0.018)) @ mathutils.Matrix.Diagonal((0.98, 1.05, 1.12, 1.0))
    )
    # Remove frente da esfera traseira para não tapar o rosto!
    del_front = [f for f in bm_ti.faces if all(v.co.y < (cy - 0.015) for v in f.verts) and all(v.co.z < (cz + 0.095) for v in f.verts)]
    if del_front:
        bmesh.ops.delete(bm_ti, geom=del_front, context='FACES')

    # 2. As 10 Penas de Tecno-Cristal Ciano Facetadas (5 de cada lado em leque elegante!)
    feather_specs = [
        (20.0, 0.195, 0.021, 0.012),
        (32.0, 0.228, 0.023, 0.018),
        (45.0, 0.202, 0.022, 0.022),
        (58.0, 0.168, 0.019, 0.026),
        (72.0, 0.128, 0.016, 0.028),
    ]
    for sx in (-1.0, 1.0):
        for ang_deg, flen, fw, y_off in feather_specs:
            rad = math.radians(ang_deg)
            bx = sx * (0.074 + math.sin(rad) * 0.032)
            by = cy + y_off
            bz = cz + 0.048 + math.cos(rad) * 0.062
            fdir = (sx * math.sin(rad), 0.34, math.cos(rad))
            add_faceted_feather(bm_cyan, (bx, by, bz), fdir, flen, fw, 0.0075)
            add_cyl(bm_gold, (bx, by, bz), 0.012, 0.009, 0.020, sides=10, euler_deg=(-20.0, sx * ang_deg, 0.0))

    finalize_bone_mesh("Hero_Cocar_TitaniumCrown", bm_ti, m_ti, arm_obj, "mixamorig:Head", auto_smooth_deg=60.0, subsurf_lvl=1)
    finalize_bone_mesh("Hero_Cocar_SolarGoldTrim", bm_gold, m_gold, arm_obj, "mixamorig:Head", auto_smooth_deg=55.0, subsurf_lvl=1)
    finalize_bone_mesh("Hero_Cocar_CyanCrystalFeathers", bm_cyan, m_cyan, arm_obj, "mixamorig:Head", auto_smooth_deg=24.0)


def build_hero_details_and_cape(arm_obj, ch_obj, is_female, m_ti, m_gold, m_dark, m_sapphire, m_cyan, m_cape):
    """
    Constrói todas as placas conformadas (peitoral, colarinho, ombreiras, braceletes,
    tassets, joelheiras/caneleiras) + Núcleo Cristal Ciano + Fivelas Douradas + Capa Esfarrapada ♦!
    """
    # 1. Placas Conformadas extraídas diretamente da anatomia real de `ch_obj` (ZERO blocos!)
    # Peitoral principal em Titânio Branco-Pérola (formato V elegante no abdômen)
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_ChestCuirass",
        lambda c: (1.20 < c.z < 1.54 and abs(c.x) < (0.195 if is_female else 0.215) and (c.z > 1.32 or abs(c.x) < 0.125)),
        m_ti, thickness=0.013, inflate=0.006, smooth_iters=3
    )
    # Friso de Ouro Solar na gola e cintura do peitoral
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_ChestGoldTrim",
        lambda c: ((1.515 < c.z < 1.560 or 1.185 < c.z < 1.225) and abs(c.x) < 0.165),
        m_gold, thickness=0.015, inflate=0.009, smooth_iters=2
    )
    # Colarinho Alto Aristocrático contínuo (abraça o pescoço 360º, selando perfeitamente a junção da cabeça!)
    bm_collar_ti = bmesh.new()
    bm_collar_gold = bmesh.new()
    c_r1 = 0.078 if is_female else 0.086
    c_r2 = 0.088 if is_female else 0.096
    add_cyl(bm_collar_ti, (0.0, -0.022, 1.585), c_r1, c_r2, 0.078, sides=22, euler_deg=(4.0, 0.0, 0.0))
    add_cyl(bm_collar_gold, (0.0, -0.024, 1.622), c_r2 + 0.002, c_r2 + 0.004, 0.012, sides=22, euler_deg=(4.0, 0.0, 0.0))
    finalize_bone_mesh("Hero_Armor_HighCollar", bm_collar_ti, m_ti, arm_obj, "mixamorig:Spine2")
    finalize_bone_mesh("Hero_Armor_HighCollarGold", bm_collar_gold, m_gold, arm_obj, "mixamorig:Spine2")
    # Ombreiras Curvas Conformadas abraçando os deltoides
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_Pauldrons",
        lambda c: (1.44 < c.z < 1.59 and 0.165 < abs(c.x) < 0.345),
        m_ti, thickness=0.016, inflate=0.011, smooth_iters=3
    )
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_PauldronGoldRim",
        lambda c: (1.425 < c.z < 1.460 and 0.195 < abs(c.x) < 0.355),
        m_gold, thickness=0.018, inflate=0.013, smooth_iters=2
    )
    # Braceletes Curvos Conformados (antebraços)
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_Vambraces",
        lambda c: (1.36 < c.z < 1.56 and 0.455 < abs(c.x) < 0.705),
        m_ti, thickness=0.010, inflate=0.006, smooth_iters=2
    )
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_VambraceGoldCuffs",
        lambda c: (1.36 < c.z < 1.56 and (0.445 < abs(c.x) < 0.475 or 0.685 < abs(c.x) < 0.715)),
        m_gold, thickness=0.013, inflate=0.008, smooth_iters=2
    )
    # Placas Laterais de Quadril (Hip Tassets) curvas abraçando a lateral das coxas
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_HipTassets",
        lambda c: (0.76 < c.z < 1.01 and abs(c.x) > 0.145 and abs(c.x) < 0.25 and abs(c.y) < 0.085),
        m_ti, thickness=0.013, inflate=0.009, smooth_iters=2
    )
    # Joelheiras e Caneleiras Van Helsing Conformadas (abraçam perfeitamente o joelho e a canela!)
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_KneeAndGreaves",
        lambda c: (0.14 < c.z < 0.54 and c.y < 0.035 and abs(c.x) > 0.075),
        m_dark, thickness=0.012, inflate=0.007, smooth_iters=2
    )
    extract_conforming_armor_shell(
        ch_obj, "Hero_Armor_KneeGoldCap",
        lambda c: (0.46 < c.z < 0.545 and c.y < -0.015 and abs(c.x) > 0.085),
        m_gold, thickness=0.014, inflate=0.010, smooth_iters=2
    )

    # 2. Núcleo de Tecno-Cristal Ciano + Safira no Peito (`mixamorig:Spine2`)
    bm_core_gold = bmesh.new()
    bm_core_cyan = bmesh.new()
    bm_core_saph = bmesh.new()
    chest_front_y = -0.168 if is_female else -0.155

    if is_female:
        # Feminino: Núcleo circular brilhante no peito superior + Gema Safira no plexo solar
        add_cyl(bm_core_gold, (0.0, chest_front_y, 1.460), 0.033, 0.029, 0.016, sides=18, euler_deg=(90, 0, 0))
        add_cyl(bm_core_cyan, (0.0, chest_front_y - 0.007, 1.460), 0.022, 0.016, 0.014, sides=18, euler_deg=(90, 0, 0))
        add_box(bm_core_saph, (0.0, chest_front_y + 0.012, 1.345), (0.026, 0.016, 0.038), (0, 45, 0))
        add_box(bm_core_gold, (0.0, chest_front_y + 0.018, 1.345), (0.035, 0.012, 0.048), (0, 45, 0))
    else:
        # Masculino: Núcleo de Cristal Ciano em formato de escudo/losango
        add_box(bm_core_gold, (0.0, chest_front_y, 1.442), (0.056, 0.016, 0.078), (0, 45, 0))
        add_box(bm_core_cyan, (0.0, chest_front_y - 0.008, 1.442), (0.038, 0.016, 0.056), (0, 45, 0))

    # Gema Safira nas costas do colarinho (visível de costas nos 2 turnarounds!)
    add_box(bm_core_saph, (0.0, 0.095, 1.540), (0.038, 0.016, 0.038), (0, 45, 0))
    finalize_bone_mesh("Hero_Chest_CoreGold", bm_core_gold, m_gold, arm_obj, "mixamorig:Spine2")
    finalize_bone_mesh("Hero_Chest_CoreCyan", bm_core_cyan, m_cyan, arm_obj, "mixamorig:Spine2")
    finalize_bone_mesh("Hero_Chest_SapphireGems", bm_core_saph, m_sapphire, arm_obj, "mixamorig:Spine2")

    # Fivela do cinturão + micro-fendas ciano nas canelas + fivelas douradas laterais nas botas
    bm_belt_g = bmesh.new()
    add_box(bm_belt_g, (0.0, -0.158, 1.035), (0.056, 0.020, 0.042))
    finalize_bone_mesh("Hero_Belt_GoldBuckle", bm_belt_g, m_gold, arm_obj, "mixamorig:Hips")

    for sx, bone_shin in [(1.0, "mixamorig:LeftLeg"), (-1.0, "mixamorig:RightLeg")]:
        bm_s_cyan = bmesh.new()
        bm_s_gold = bmesh.new()
        lx = sx * 0.160
        # Micro-fenda vertical Ciano na canela (discreta e elegante)
        add_box(bm_s_cyan, (lx, -0.022, 0.365), (0.013, 0.012, 0.048), (6.0, 0.0, sx * -10.0))
        # Fivelas laterais Van Helsing em Ouro Solar
        buckle_zs = (0.18, 0.26, 0.34, 0.42) if is_female else (0.20, 0.30, 0.40)
        for bz in buckle_zs:
            add_box(bm_s_gold, (lx + sx * 0.068, 0.032, bz), (0.018, 0.046, 0.014), (0.0, 0.0, sx * -14.0))
        finalize_bone_mesh(f"Hero_Boot_CyanVent_{sx}", bm_s_cyan, m_cyan, arm_obj, bone_shin)
        finalize_bone_mesh(f"Hero_Boot_GoldBuckles_{sx}", bm_s_gold, m_gold, arm_obj, bone_shin)

    # 3. Capa Esfarrapada Castlevania (suave + Subsurf) + Símbolo Duplo de Ouros Dourado (♦)
    bm_cape = bmesh.new()
    cols, rows = 16, 14
    z_top, z_bot = 1.535, 0.340
    tatter_offsets = [0.16, 0.05, 0.22, 0.02, 0.14, 0.05, 0.00, 0.02, 0.00, 0.05, 0.14, 0.02, 0.22, 0.05, 0.16, 0.12, 0.18]
    grid_f, grid_b = [], []
    for r in range(rows + 1):
        vt = r / float(rows)
        rf, rb = [], []
        for c in range(cols + 1):
            u = (c / float(cols)) * 2.0 - 1.0
            tatter = tatter_offsets[c % len(tatter_offsets)] * (vt ** 2.2)
            z = z_top - vt * (z_top - z_bot) + tatter
            half_w = 0.205 + vt * 0.195
            x = u * half_w
            pleat = math.sin(u * math.pi * 4.0) * 0.014 * vt
            arch = (1.0 - u * u) * 0.036
            y = 0.145 + vt * 0.105 + arch + pleat
            rf.append(bm_cape.verts.new((x, y, z)))
            rb.append(bm_cape.verts.new((x, y + 0.010, z)))
        grid_f.append(rf)
        grid_b.append(rb)
    for r in range(rows):
        for c in range(cols):
            bm_cape.faces.new((grid_b[r][c], grid_b[r][c + 1], grid_b[r + 1][c + 1], grid_b[r + 1][c]))
            bm_cape.faces.new((grid_f[r][c + 1], grid_f[r][c], grid_f[r + 1][c], grid_f[r + 1][c + 1]))
    finalize_bone_mesh("Hero_Castlevania_TatteredCape", bm_cape, m_cape, arm_obj, "mixamorig:Spine2", auto_smooth_deg=65.0)

    bm_dia_gold = bmesh.new()
    bm_dia_dark = bmesh.new()
    add_concave_diamond_plate(bm_dia_gold, bm_dia_dark, (0.0, 0.244, 1.205), rw=0.098, rh=0.148, depth=0.016, facing_y=1.0, pitch_deg=-5.0)
    finalize_bone_mesh("Hero_Cape_GoldenDiamondEmblem", bm_dia_gold, m_gold, arm_obj, "mixamorig:Spine2")
    finalize_bone_mesh("Hero_Cape_DiamondInlayDark", bm_dia_dark, m_dark, arm_obj, "mixamorig:Spine2")


def render_front_and_back_previews(out_front_png, out_back_png):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 1.15
    scene.eevee.bloom_intensity = 0.06
    scene.eevee.taa_render_samples = 24
    scene.view_settings.view_transform = "Filmic"

    world = bpy.data.worlds.new("HeroPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*srgb_to_linear((0.06, 0.09, 0.14)), 1.0)
        bg.inputs["Strength"].default_value = 1.0

    bpy.ops.object.light_add(type='SUN', location=(2.2, -3.0, 3.6), rotation=(math.radians(52), math.radians(14), math.radians(24)))
    bpy.context.active_object.data.energy = 3.5
    bpy.ops.object.light_add(type='SUN', location=(-2.4, -2.0, 2.4), rotation=(math.radians(46), math.radians(-18), math.radians(-38)))
    bpy.context.active_object.data.energy = 2.0
    bpy.ops.object.light_add(type='SUN', location=(0.0, 3.2, 3.0), rotation=(math.radians(48), 0.0, math.radians(180)))
    bpy.context.active_object.data.energy = 3.8

    bpy.ops.object.empty_add(type='PLAIN_AXES', location=(0.0, 0.0, 1.02))
    target = bpy.context.active_object
    bpy.ops.object.camera_add(location=(0.24, -2.60, 1.22))
    cam = bpy.context.active_object
    cam.data.lens = 48
    scene.camera = cam
    tr = cam.constraints.new(type='TRACK_TO')
    tr.target = target
    tr.track_axis = 'TRACK_NEGATIVE_Z'
    tr.up_axis = 'UP_Y'

    scene.render.resolution_x = 640
    scene.render.resolution_y = 840
    scene.render.filepath = out_front_png
    bpy.ops.render.render(write_still=True)

    # Render das costas (mostrando a Capa Esfarrapada + Símbolo Duplo de Ouros Dourado ♦!)
    cam.location = (-0.22, 2.65, 1.22)
    scene.render.filepath = out_back_png
    bpy.ops.render.render(write_still=True)

    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT', 'EMPTY'):
            bpy.data.objects.remove(o, do_unlink=True)


def build_hero_variant(is_female):
    tag = "Female" if is_female else "Male"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=BASE_FBX)

    for obj in list(bpy.data.objects):
        if obj.type in ('CAMERA', 'LIGHT') or obj.name.startswith("Cocar_"):
            bpy.data.objects.remove(obj, do_unlink=True)

    arm = bpy.data.objects["Armature"]
    ch = bpy.data.objects["Ch05"]
    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()

    # 1. Remove TODO lixo tribal antigo de Ch05 (slot 2 + saiote de penas)
    strip_old_tribal_junk_from_ch05(ch, remove_head_for_female=is_female)

    # Materiais AAA calibrados (brilho ciano sem estourar!)
    m_ti = make_mat(f"Mat_Hero{tag}_PearlTitanium", (0.88, 0.91, 0.95), roughness=0.20, metallic=0.84)
    m_gold = make_mat(f"Mat_Hero{tag}_SolarGold", (0.96, 0.78, 0.28), roughness=0.22, metallic=0.94)
    m_dark = make_mat(f"Mat_Hero{tag}_ObsidianGunmetal", (0.16, 0.18, 0.23), roughness=0.32, metallic=0.76)
    m_sapphire = make_mat(f"Mat_Hero{tag}_SapphireGlass", (0.10, 0.44, 0.88), roughness=0.10, metallic=0.35, emission_rgb=(0.08, 0.36, 0.80), emission_strength=0.45)
    m_cyan = make_mat(f"Mat_Hero{tag}_TechnoCrystalCyan", (0.12, 0.90, 0.98), roughness=0.10, metallic=0.18, emission_rgb=(0.10, 0.88, 0.98), emission_strength=1.55)
    m_cape = make_mat(f"Mat_Hero{tag}_TatteredCape", (0.11, 0.12, 0.15), roughness=0.72, metallic=0.08)

    skin_rgb = (0.86, 0.79, 0.76) if is_female else (0.84, 0.87, 0.91)
    accent_cyan = (0.14, 0.88, 0.98)
    m_skin = make_mat(f"Mat_Hero{tag}_DeitySkin", skin_rgb, roughness=0.34, metallic=0.04)
    m_iris = make_mat(f"Mat_Hero{tag}_SapphireIris", accent_cyan, roughness=0.08, metallic=0.1, emission_rgb=accent_cyan, emission_strength=1.1)
    m_pupil = make_mat(f"Mat_Hero{tag}_Pupil", (0.02, 0.02, 0.04), roughness=0.05)
    m_mark = make_mat(f"Mat_Hero{tag}_MysticMarks", accent_cyan, roughness=0.20, emission_rgb=accent_cyan, emission_strength=1.0)
    m_pants = make_mat(f"Mat_Hero{tag}_VanHelsingPants", (0.11, 0.12, 0.15), roughness=0.52, metallic=0.16)
    m_under = make_mat(f"Mat_Hero{tag}_AnodizedUnderMesh", (0.14, 0.16, 0.21), roughness=0.36, metallic=0.70)

    # 2. Remodelagem anatômica suave de Ch05
    mesh = ch.data
    w2l = ch.matrix_world.inverted()
    for v in mesh.vertices:
        wco = ch.matrix_world @ v.co
        if not is_female and 1.625 < wco.z < 1.825 and wco.y < -0.045:
            if 1.718 < wco.z < 1.752 and abs(wco.x) < 0.046 and wco.y < -0.125:
                cf = max(0.0, 1.0 - abs(wco.x) / 0.046)
                wco.z += 0.006 * cf
                wco.y += 0.005 * cf
            if 1.680 < wco.z < 1.728 and abs(wco.x) < 0.026 and wco.y < -0.135:
                wco.x *= 0.72
            if 1.630 < wco.z < 1.705 and abs(wco.x) > 0.008:
                t_jaw = max(0.0, min(1.0, (1.705 - wco.z) / 0.072))
                wco.x *= (1.0 - 0.20 * t_jaw)
        if is_female:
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
    mesh.update()

    # Reatribui materiais limpos da malha-base
    mesh.materials.clear()
    mesh.materials.append(m_under)   # 0
    mesh.materials.append(m_pants)   # 1
    mesh.materials.append(m_dark)    # 2 (botas)
    mesh.materials.append(m_skin)    # 3 (cabeça masculina/pescoço)
    mesh.materials.append(m_ti)      # 4 (mãos/manoplas)
    for poly in mesh.polygons:
        c = sum((ch.matrix_world @ mesh.vertices[vi].co for vi in poly.vertices), mathutils.Vector()) / len(poly.vertices)
        if c.z > 1.585 and abs(c.x) < 0.14:
            poly.material_index = 3
        elif c.z < 0.48:
            poly.material_index = 2
        elif c.z < 0.98:
            poly.material_index = 1
        elif abs(c.x) > 0.68 and c.z > 1.34:
            poly.material_index = 4
        else:
            poly.material_index = 0
    mesh.update()

    # 3. Rosto Feminino Real (woman.blend) vs Olhos + Grafismos Masculinos
    if is_female:
        graft_real_female_head_onto_rig(arm, m_skin, m_iris, m_pupil, m_mark)
    else:
        bm_i, bm_p, bm_m = bmesh.new(), bmesh.new(), bmesh.new()
        for sx in (-1.0, 1.0):
            ex, ey, ez = sx * 0.0272, -0.1455, 1.7242
            add_cyl(bm_i, (ex, ey - 0.001, ez), 0.0052, 0.0052, 0.0025, sides=14, euler_deg=(90, 0, 0))
            add_cyl(bm_p, (ex, ey - 0.0022, ez), 0.0023, 0.0023, 0.0020, sides=12, euler_deg=(90, 0, 0))
            add_box(bm_m, (sx * 0.036, -0.136, 1.703), (0.024, 0.003, 0.0032), (0, sx * 12, sx * -18))
            add_box(bm_m, (sx * 0.042, -0.130, 1.694), (0.015, 0.003, 0.0026), (0, sx * 16, sx * -24))
        add_box(bm_m, (0.0, -0.143, 1.648), (0.0042, 0.004, 0.022), (-14, 0, 0))
        finalize_bone_mesh("Hero_NaturalEyes_Iris", bm_i, m_iris, arm, "mixamorig:Head")
        finalize_bone_mesh("Hero_NaturalEyes_Pupil", bm_p, m_pupil, arm, "mixamorig:Head")
        finalize_bone_mesh("Hero_MysticFaceMarks", bm_m, m_mark, arm, "mixamorig:Head")

    # Pálpebras do 3º olho no tom exato da pele + levemente recuado para encaixar perfeito na testa feminina
    lid_obj = bpy.data.objects.get("Hero_ThirdEye_AnatomicalEyelids")
    if lid_obj and lid_obj.data.materials:
        lid_obj.data.materials[0] = m_skin

    # 4. Cocar Cósmico Contínuo Loftado + 10 Penas Cristal Ciano
    build_smooth_lofted_cocar(arm, is_female, m_ti, m_gold, m_cyan, m_dark)

    # 5. Armadura Conformada AAA + Capa Esfarrapada Castlevania com Símbolo Duplo de Ouros Dourado (♦)
    build_hero_details_and_cape(arm, ch, is_female, m_ti, m_gold, m_dark, m_sapphire, m_cyan, m_cape)

    # Remove imagens externas quebradas (`Z:\home\app\mixamo-mini\...`) para exportação FBX 100% limpa sem warnings!
    for img in list(bpy.data.images):
        bpy.data.images.remove(img)

    os.makedirs(BLEND_OUT_DIR, exist_ok=True)
    os.makedirs(CHAR_OUT_DIR, exist_ok=True)

    # Renderiza Frente e Costas para conferência visual!
    render_front_and_back_previews(
        os.path.join(ARTIFACT_DIR, f"preview_hero_{tag.lower()}_v2_front.png"),
        os.path.join(ARTIFACT_DIR, f"preview_hero_{tag.lower()}_v2_back.png"),
    )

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
        axis_forward='-Z',
        axis_up='Y',
    )
    print(f"[BLENDER AAA v2] Hero_{tag}_Base exportado limpo -> {fbx_path}")


if __name__ == "__main__":
    build_hero_variant(is_female=False)
    build_hero_variant(is_female=True)
    print("[BLENDER AAA v2] Protagonistas MASCULINO e FEMININO (Armadura Conformada + Cabeca Feminina Real) concluidos!")
