import bpy
import bmesh
import math
import mathutils
import os
import sys

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS:
# COLETOR ARACNIDEO ARTICULADO AAA (`collector_concept_01_spider_rover`)
# - Hierarquia real com pivos exatos nas juntas para caminhada aracnidea em Unity:
#   * Collector_ChassisRoot (chassi, abdomen reator, visor safira, 3 olhos, pinças)
#     - Collector_DynamicMagneticSphere (esfera magnetica frontal)
#     - Collector_Leg_FL_Hip -> Collector_Leg_FL_Knee (pata dianteira esquerda)
#     - Collector_Leg_FR_Hip -> Collector_Leg_FR_Knee (pata dianteira direita)
#     - Collector_Leg_RL_Hip -> Collector_Leg_RL_Knee (pata traseira esquerda)
#     - Collector_Leg_RR_Hip -> Collector_Leg_RR_Knee (pata traseira direita)
# - Pés ancorados exatamente em Z = 0.0 (sem flutuar!).
# - Direcao de arte: "Reciclagem Futurista com Elegancia AAA".
# ==============================================================================

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
BLEND_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Assets")
FBX_OUT = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Props", "collector_concept_01_spider_rover.fbx")
BLEND_OUT = os.path.join(BLEND_DIR, "collector_concept_01_spider_rover.blend")


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)


def create_aaa_material(name, base_rgb, roughness=0.22, metallic=0.82, emission_rgb=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (400, 0)
    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    lin = srgb_to_linear(base_rgb)
    bsdf.inputs["Base Color"].default_value = (lin[0], lin[1], lin[2], 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission_rgb is not None and emission_strength > 0.0:
        elin = srgb_to_linear(emission_rgb)
        bsdf.inputs["Emission"].default_value = (elin[0], elin[1], elin[2], 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def add_box(bm, center, size, rot_euler=(0.0, 0.0, 0.0)):
    mat = (
        mathutils.Matrix.Translation(center)
        @ mathutils.Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
        @ mathutils.Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    )
    bmesh.ops.create_cube(bm, size=1.0, matrix=mat)


def add_cylinder(bm, center, r1, r2, height, sides=14, rot_euler=(0.0, 0.0, 0.0)):
    mat = (
        mathutils.Matrix.Translation(center)
        @ mathutils.Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    )
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=sides,
        radius1=r1,
        radius2=r2,
        depth=height,
        matrix=mat,
    )


def add_strut_between(bm, p0, p1, width, height):
    v0 = mathutils.Vector(p0)
    v1 = mathutils.Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-5:
        return
    mid = (v0 + v1) * 0.5
    quat = mathutils.Vector((0.0, 0.0, 1.0)).rotation_difference(diff.normalized())
    mat = (
        mathutils.Matrix.Translation(mid)
        @ quat.to_matrix().to_4x4()
        @ mathutils.Matrix.Diagonal((width, height, length, 1.0))
    )
    bmesh.ops.create_cube(bm, size=1.0, matrix=mat)


def add_cyl_between(bm, p0, p1, r1, r2, sides=12):
    v0 = mathutils.Vector(p0)
    v1 = mathutils.Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-5:
        return
    mid = (v0 + v1) * 0.5
    quat = mathutils.Vector((0.0, 0.0, 1.0)).rotation_difference(diff.normalized())
    mat = mathutils.Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=sides,
        radius1=r1,
        radius2=r2,
        depth=length,
        matrix=mat,
    )


def add_lofted_fuselage(bm, origin, sections):
    ox, oy, oz = origin
    rings = []
    n_seg = 16
    for y_off, z_off, rx, rz in sections:
        ring = []
        for i in range(n_seg):
            ang = (i / float(n_seg)) * math.pi * 2.0
            vx = ox + math.cos(ang) * rx
            vy = oy + y_off
            vz = oz + z_off + math.sin(ang) * rz
            ring.append(bm.verts.new((vx, vy, vz)))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        rA, rB = rings[r_i], rings[r_i + 1]
        for s_i in range(n_seg):
            ns = (s_i + 1) % n_seg
            bm.faces.new((rA[s_i], rA[ns], rB[ns], rB[s_i]))
    bm.faces.new(reversed(rings[0]))
    bm.faces.new(rings[-1])


def create_mesh_object(name, bm, material, parent=None, location=(0.0, 0.0, 0.0), bevel_width=0.006):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    for poly in mesh.polygons:
        poly.use_smooth = True
    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(48.0)

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(material)
    obj.location = location
    if parent is not None:
        obj.parent = parent

    if bevel_width > 0.0:
        mod = obj.modifiers.new(name="Bevel", type='BEVEL')
        mod.width = bevel_width
        mod.segments = 2
        mod.limit_method = 'ANGLE'

    return obj


def build_articulated_spider_collector():
    reset_scene()

    # Materiais AAA ("Reciclagem Futurista com Elegancia AAA")
    m_ti = create_aaa_material("MC_SleekTi", (0.90, 0.94, 0.98), roughness=0.18, metallic=0.82)
    m_gold = create_aaa_material("MC_SolarGold", (0.96, 0.78, 0.28), roughness=0.22, metallic=0.92)
    m_dark = create_aaa_material("MC_AnodizedFrame", (0.16, 0.20, 0.28), roughness=0.30, metallic=0.85)
    m_glass = create_aaa_material("MC_SensorGlass", (0.08, 0.46, 0.80), roughness=0.08, metallic=0.30)
    m_cyan = create_aaa_material("MC_GravCyan", (0.10, 0.94, 1.00), roughness=0.08, metallic=0.15, emission_rgb=(0.08, 0.92, 1.0), emission_strength=3.2)

    # --------------------------------------------------------------------------
    # 1. CHASSI ROOT (Pivô no centro do corpo em Z = 0.50)
    # --------------------------------------------------------------------------
    chassis_root = bpy.data.objects.new("Collector_ChassisRoot", None)
    chassis_root.empty_display_type = 'PLAIN_AXES'
    chassis_root.location = (0.0, 0.0, 0.50)
    bpy.context.collection.objects.link(chassis_root)

    bm_hull = bmesh.new()
    bm_gold = bmesh.new()
    bm_dark = bmesh.new()
    bm_glass = bmesh.new()
    bm_cyan = bmesh.new()

    # Tórax aerodinâmico em gota (local ao chassis_root, Z=0 -> mundo Z=0.50)
    thorax_secs = [
        (-0.52, -0.02, 0.14, 0.09),
        (-0.32,  0.02, 0.30, 0.20),
        (-0.04,  0.05, 0.38, 0.25),
        ( 0.26,  0.04, 0.34, 0.22),
        ( 0.44,  0.02, 0.22, 0.16),
    ]
    add_lofted_fuselage(bm_hull, (0.0, 0.0, 0.02), thorax_secs)

    # Abdômen reator gravitacional traseiro
    abdomen_secs = [
        (0.38, 0.04, 0.20, 0.15),
        (0.58, 0.10, 0.34, 0.26),
        (0.80, 0.08, 0.26, 0.20),
        (0.94, 0.04, 0.10, 0.08),
    ]
    add_lofted_fuselage(bm_hull, (0.0, 0.0, 0.04), abdomen_secs)

    # Chassi inferior escuro (encaixe dos 4 ombros)
    add_box(bm_dark, (0.0, 0.02, -0.08), (0.58, 0.72, 0.14))

    # Bobinas dorsais de gravidade
    for y_c, r_c in [(0.0, 0.24), (0.62, 0.26)]:
        add_cylinder(bm_gold, (0.0, y_c, 0.24), r_c, r_c * 0.82, 0.06, sides=16)
        add_cylinder(bm_cyan, (0.0, y_c, 0.30), r_c * 0.72, r_c * 0.45, 0.05, sides=16)

    # Visor óptico de safira + 3 olhos sensores frontais (em -Y = frente)
    add_box(bm_glass, (0.0, -0.44, 0.06), (0.28, 0.12, 0.12), rot_euler=(math.radians(-22.0), 0.0, 0.0))
    for ex, ez in [(0.0, 0.10), (-0.09, 0.05), (0.09, 0.05)]:
        add_cylinder(bm_cyan, (ex, -0.50, ez), 0.032, 0.015, 0.04, sides=12, rot_euler=(math.radians(90.0), 0.0, 0.0))
        add_cylinder(bm_gold, (ex, -0.48, ez), 0.042, 0.035, 0.03, sides=12, rot_euler=(math.radians(90.0), 0.0, 0.0))

    # 2 Braços emissores gravitacionais frontais
    for sx in (-1.0, 1.0):
        add_box(bm_gold, (sx * 0.24, -0.58, -0.04), (0.07, 0.36, 0.07), rot_euler=(0.0, 0.0, math.radians(-sx * 16.0)))
        add_cylinder(bm_cyan, (sx * 0.18, -0.76, -0.04), 0.065, 0.03, 0.08, sides=12, rot_euler=(math.radians(90.0), 0.0, 0.0))

    create_mesh_object("Collector_TeardropShell", bm_hull, m_ti, parent=chassis_root)
    create_mesh_object("Collector_AnodizedUnderframe", bm_dark, m_dark, parent=chassis_root)
    create_mesh_object("Collector_GoldChassisDetails", bm_gold, m_gold, parent=chassis_root)
    create_mesh_object("Collector_SapphireVisor", bm_glass, m_glass, parent=chassis_root)
    create_mesh_object("Collector_GravityCoilsAndEyes", bm_cyan, m_cyan, parent=chassis_root)

    # --------------------------------------------------------------------------
    # 2. ESFERA MAGNÉTICA ANTIGRAVIDADE (Filha do Chassi, à frente dos emissores)
    # --------------------------------------------------------------------------
    bm_sphere = bmesh.new()
    n_orb = 20
    r_orb = 0.24
    for i in range(n_orb):
        a = (i / float(n_orb)) * math.pi * 2.0
        add_box(bm_sphere, (math.cos(a) * r_orb, math.sin(a) * r_orb, 0.0), (0.025, 0.065, 0.025), rot_euler=(0.0, 0.0, a))
        add_box(bm_sphere, (math.cos(a) * r_orb, 0.0, math.sin(a) * r_orb), (0.025, 0.025, 0.065), rot_euler=(0.0, a, 0.0))
    # Cristal central levitando dentro da esfera
    add_cylinder(bm_sphere, (0.0, 0.0, 0.0), 0.11, 0.01, 0.26, sides=6)
    add_cylinder(bm_sphere, (0.0, 0.0, -0.08), 0.01, 0.11, 0.14, sides=6)
    create_mesh_object("Collector_DynamicMagneticSphere", bm_sphere, m_cyan, parent=chassis_root, location=(0.0, -1.02, 0.02), bevel_width=0.003)

    # --------------------------------------------------------------------------
    # 3. 4 PATAS ARTICULADAS REAIS (OMBRO -> FÊMUR -> JOELHO -> TÍBIA -> SAPATA)
    #    Pivô do Hip exatamente no ombro; pivô do Knee exatamente no joelho!
    #    Sapatas tocando exatamente Z = 0.0 no mundo!
    # --------------------------------------------------------------------------
    leg_specs = [
        # (id, hip_local_x, hip_local_y, knee_off_x, knee_off_y, knee_off_z, foot_off_x, foot_off_y)
        ("FL", -0.34, -0.22, -0.38, -0.18, 0.22, -0.18, -0.10),
        ("FR",  0.34, -0.22,  0.38, -0.18, 0.22,  0.18, -0.10),
        ("RL", -0.34,  0.28, -0.38,  0.18, 0.22, -0.18,  0.10),
        ("RR",  0.34,  0.28,  0.38,  0.18, 0.22,  0.18,  0.10),
    ]

    for leg_id, hx, hy, kx, ky, kz, fx, fy in leg_specs:
        # Hip pivot (no ombro, world Z = 0.50 - 0.02 = 0.48)
        hip_empty = bpy.data.objects.new(f"Collector_Leg_{leg_id}_Hip", None)
        hip_empty.empty_display_type = 'SPHERE'
        hip_empty.empty_display_size = 0.08
        hip_empty.location = (hx, hy, -0.02)
        hip_empty.parent = chassis_root
        bpy.context.collection.objects.link(hip_empty)

        bm_femur_ti = bmesh.new()
        bm_femur_gold = bmesh.new()
        bm_femur_cyan = bmesh.new()

        # Rótula do Ombro (Coxa) em Ouro Solar
        add_cylinder(bm_femur_gold, (0.0, 0.0, 0.0), 0.095, 0.095, 0.11, sides=14)
        # Fêmur blindado em Titânio ligando Ombro (0,0,0) até Joelho (kx,ky,kz)
        add_strut_between(bm_femur_ti, (0.0, 0.0, 0.02), (kx, ky, kz), 0.11, 0.12)
        # Pistão Hidráulico Dourado paralelo abaixo do fêmur
        add_cyl_between(bm_femur_gold, (0.0, 0.0, -0.05), (kx * 0.92, ky * 0.92, kz - 0.06), 0.032, 0.028, sides=10)
        # Rótula do Joelho Dourada + Anel Ciano
        add_cylinder(bm_femur_gold, (kx, ky, kz), 0.088, 0.088, 0.11, sides=14)
        add_cylinder(bm_femur_cyan, (kx, ky, kz + 0.065), 0.055, 0.035, 0.03, sides=12)

        create_mesh_object(f"Leg_{leg_id}_FemurShell", bm_femur_ti, m_ti, parent=hip_empty)
        create_mesh_object(f"Leg_{leg_id}_HipAndPistonGold", bm_femur_gold, m_gold, parent=hip_empty)
        create_mesh_object(f"Leg_{leg_id}_KneeSensorCyan", bm_femur_cyan, m_cyan, parent=hip_empty)

        # Knee pivot (filho do Hip, exatamente em (kx, ky, kz), world Z = 0.48 + 0.22 = 0.70)
        knee_empty = bpy.data.objects.new(f"Collector_Leg_{leg_id}_Knee", None)
        knee_empty.empty_display_type = 'SPHERE'
        knee_empty.empty_display_size = 0.07
        knee_empty.location = (kx, ky, kz)
        knee_empty.parent = hip_empty
        bpy.context.collection.objects.link(knee_empty)

        bm_tibia_dark = bmesh.new()
        bm_tibia_ti = bmesh.new()
        bm_tibia_gold = bmesh.new()

        # Tíbia descendo do joelho (0,0,0) até o tornozelo (fx, fy, -0.64) -> world Z = 0.06
        ankle = (fx, fy, -0.64)
        add_strut_between(bm_tibia_dark, (0.0, 0.0, 0.0), ankle, 0.095, 0.095)
        # Caneleira aerodinâmica de Titânio na face externa da tíbia
        sx_sign = -1.0 if hx < 0 else 1.0
        add_strut_between(
            bm_tibia_ti,
            (sx_sign * 0.045, 0.0, -0.06),
            (fx + sx_sign * 0.04, fy, -0.52),
            0.055,
            0.125,
        )
        # Sapata Articulada + Garra de Ancoragem tocando EXATAMENTE Z = -0.70 (mundo Z = 0.00!)
        add_cylinder(bm_tibia_gold, (fx, fy, -0.67), 0.135, 0.095, 0.06, sides=12)
        add_cylinder(bm_tibia_dark, (fx, fy, -0.62), 0.085, 0.065, 0.05, sides=12)

        create_mesh_object(f"Leg_{leg_id}_TibiaFrame", bm_tibia_dark, m_dark, parent=knee_empty)
        create_mesh_object(f"Leg_{leg_id}_ShinArmor", bm_tibia_ti, m_ti, parent=knee_empty)
        create_mesh_object(f"Leg_{leg_id}_FootPadGold", bm_tibia_gold, m_gold, parent=knee_empty)

    # Salva .blend e exporta .fbx preservando hierarquia de objetos!
    os.makedirs(BLEND_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(FBX_OUT), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)

    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=False,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,
        object_types={'EMPTY', 'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        axis_forward='-Z',
        axis_up='Y',
    )
    print(f"[BLENDER AAA] Coletor Aracnideo Articulado salvo em: {BLEND_OUT}")
    print(f"[BLENDER AAA] FBX exportado com sucesso em: {FBX_OUT}")


if __name__ == "__main__":
    build_articulated_spider_collector()
