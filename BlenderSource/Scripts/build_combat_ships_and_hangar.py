import bpy
import bmesh
import math
import mathutils
from mathutils import Vector, Matrix
import glob
import os
import sys

# ==============================================================================
# PLANET DISCOVER - BLENDER 3.3 LTS:
# 1. NAVES DE COMBATE COM IDENTIDADE VISUAL PRÓPRIA (CORES DISTINTAS POR CLASSE)
#    - Caça (Infantaria): Ciano Elétrico (#00E5FF)
#    - Bombardeiro (Tanque): Laranja/Âmbar Ígneo (#FF7A00)
#    - Artilharia (Longo Alcance): Magenta/Roxo Plasma (#C026D3)
# 2. HANGAR FÁBRICA-ROBÔ CYBERPUNK (1º, 2º E 3º ANDAR)
#    - Braços robóticos articulados, monte de peças, cano alimentador e pátio
# ==============================================================================

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.append(SCRIPT_DIR)

from generate_individual_base_assets import (
    reset_scene,
    new_mesh_obj,
    finalize_bmesh,
    add_box_to_bmesh,
    add_cone_to_bmesh,
    add_lofted_fuselage,
    add_swept_aerofoil_wing,
    add_cylindrical_nacelle,
)
from apply_textures_and_survivor_shader import (
    create_survivor_textured_mat,
    srgb_to_linear,
)

BLEND_DIR = r"z:\Planet Discover\BlenderSource\Assets"
FBX_SHIPS_DIR = r"z:\Planet Discover\Game\Assets\Resources\Models\Ships"
FBX_BUILDINGS_DIR = r"z:\Planet Discover\Game\Assets\Resources\Models\Buildings"

os.makedirs(BLEND_DIR, exist_ok=True)
os.makedirs(FBX_SHIPS_DIR, exist_ok=True)
os.makedirs(FBX_BUILDINGS_DIR, exist_ok=True)


def auto_uv_project(obj):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.select_set(False)


def save_and_export_fbx(asset_name, target_dir):
    for obj in bpy.context.scene.objects:
        if obj.type == "MESH":
            auto_uv_project(obj)

    blend_path = os.path.join(BLEND_DIR, f"{asset_name}.blend")
    fbx_path = os.path.join(target_dir, f"{asset_name}.fbx")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        object_types={"MESH"},
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        path_mode="COPY",
        embed_textures=True,
    )
    print(f"[BLENDER] Exported {asset_name}.fbx -> {fbx_path}")


def finalize_bmesh_with_uv(bm, mesh, uv_scale=0.5, smooth_faces=False, auto_smooth_deg=42):
    """Calcula normais e cria UVMap triplanar real nos loops antes de exportar FBX/Unity."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for face in bm.faces:
        n = face.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in face.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * uv_scale, co.y * uv_scale
            elif ax >= ay and ax >= az:
                u, v = co.y * uv_scale, co.z * uv_scale
            else:
                u, v = co.x * uv_scale, co.z * uv_scale
            loop[uv_layer].uv = (u, v)
    finalize_bmesh(bm, mesh, smooth_faces=smooth_faces, auto_smooth_deg=auto_smooth_deg)


def create_neon_accent_mat(name, rgb_srgb, emission_strength=3.2):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()
    out = nodes.new(type="ShaderNodeOutputMaterial")
    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    lin = srgb_to_linear(rgb_srgb)
    bsdf.inputs["Base Color"].default_value = (*lin, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.25
    bsdf.inputs["Roughness"].default_value = 0.18
    bsdf.inputs["Emission"].default_value = (*lin, 1.0)
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def create_ship_materials(accent_rgb, is_upgraded=False, accent_emission=3.2):
    mat_hull = create_survivor_textured_mat(
        "Mat_ShipHull",
        "hull" if not is_upgraded else "gunmetal",
        tex_scale=1.2,
        roughness=0.28 if is_upgraded else 0.38,
        metallic=0.72,
        bump_strength=0.28,
        weathering=0.22,
    )
    mat_armor = create_survivor_textured_mat(
        "Mat_ShipArmor",
        "gunmetal" if not is_upgraded else "hull",
        tex_scale=1.4,
        roughness=0.35,
        metallic=0.80,
        bump_strength=0.30,
        weathering=0.28,
    )
    mat_canopy = create_survivor_textured_mat(
        "Mat_ShipCanopy",
        "canopy_glass",
        tex_scale=1.5,
        roughness=0.08,
        metallic=0.25,
        bump_strength=0.10,
        weathering=0.05,
        emission_strength=0.35,
    )
    mat_accent = create_neon_accent_mat("Mat_ShipIdentityAccent", accent_rgb, accent_emission)
    mat_nozzle = create_survivor_textured_mat(
        "Mat_ShipNozzle",
        "turbine_soot",
        tex_scale=1.6,
        roughness=0.45,
        metallic=0.85,
        bump_strength=0.32,
        weathering=0.45,
    )
    return mat_hull, mat_armor, mat_canopy, mat_accent, mat_nozzle


# ==============================================================================
# 1. INFANTARIA (ESTILO CAÇA) - IDENTIDADE: CIANO ELÉTRICO (0.0, 0.90, 1.0)
# ==============================================================================
def build_interceptor(upgraded=False):
    reset_scene()
    mat_hull, mat_armor, mat_canopy, mat_accent, mat_nozzle = create_ship_materials(
        (0.05, 0.88, 1.0), upgraded, accent_emission=3.6 if upgraded else 2.6
    )

    bm_hull, bm_armor, bm_canopy, bm_accent, bm_nozzle = (bmesh.new() for _ in range(5))

    sections = [
        (-1.45, 0.02, 0.24, 0.18, 0.3),
        (-0.85, 0.04, 0.34, 0.24, 0.3),
        ( 0.00, 0.05, 0.30, 0.22, 0.2),
        ( 0.95, 0.02, 0.18, 0.14, 0.2),
        ( 1.65, -0.02, 0.05, 0.05, 0.0),
    ]
    add_lofted_fuselage(bm_hull, (0, 0, 0), sections)

    add_lofted_fuselage(bm_canopy, (0, 0.35, 0.20), [
        (-0.42, 0.0, 0.14, 0.10, 0.6),
        ( 0.00, 0.04, 0.17, 0.13, 0.5),
        ( 0.45, -0.02, 0.11, 0.08, 0.6),
    ])

    # Faixa de identidade Ciano no dorso
    add_box_to_bmesh(bm_accent, (0.0, -0.35, 0.23), (0.12, 0.85, 0.04))

    span = 1.85 if upgraded else 1.45
    for side in (-1.0, 1.0):
        add_swept_aerofoil_wing(
            bm_hull,
            (side * 0.24, -0.25, 0.02),
            (side * span, -0.90, 0.08),
            root_chord=1.05,
            tip_chord=0.45,
            root_thick=0.10,
            tip_thick=0.05,
            winglet_h=0.36 if upgraded else 0.22,
        )
        # Detalhe de cor Ciano na ponta da asa + canhão
        add_box_to_bmesh(bm_accent, (side * (span - 0.12), -0.82, 0.16), (0.08, 0.42, 0.10))
        add_cylindrical_nacelle(bm_armor, (side * 0.78, 0.10, -0.02), 1.05, 0.05, 0.06, 0.04, 0.06)
        add_cone_to_bmesh(bm_accent, (side * 0.78, 0.65, -0.02), 0.04, 0.01, 0.16, sides=8, tilt_x_deg=-90.0)

    if upgraded:
        for side in (-1.0, 1.0):
            add_swept_aerofoil_wing(
                bm_armor,
                (side * 0.24, -0.35, -0.06),
                (side * 1.42, -0.82, -0.38),
                root_chord=0.75,
                tip_chord=0.35,
                root_thick=0.08,
                tip_thick=0.04,
                winglet_h=-0.15,
            )
            add_cylindrical_nacelle(bm_nozzle, (side * 0.48, -1.25, 0.06), 0.85, 0.13, 0.15, 0.12, 0.12)
            add_cone_to_bmesh(bm_accent, (side * 0.48, -1.68, 0.06), 0.10, 0.02, 0.28, sides=10, tilt_x_deg=90.0)
            add_box_to_bmesh(bm_armor, (side * 0.14, 0.85, 0.06), (0.10, 0.72, 0.10), yaw_deg=side * 8.0)
    else:
        add_cylindrical_nacelle(bm_nozzle, (0.0, -1.42, 0.03), 0.65, 0.16, 0.18, 0.14, 0.10)
        add_cone_to_bmesh(bm_accent, (0.0, -1.76, 0.03), 0.11, 0.02, 0.22, sides=10, tilt_x_deg=90.0)

    for obj_name, bm, mat in [
        ("Fighter_Hull", bm_hull, mat_hull),
        ("Fighter_ArmorWeapons", bm_armor, mat_armor),
        ("Fighter_Canopy", bm_canopy, mat_canopy),
        ("Fighter_IdentityCyan", bm_accent, mat_accent),
        ("Fighter_Nozzle", bm_nozzle, mat_nozzle),
    ]:
        _, m = new_mesh_obj(obj_name, mat, bevel_width=0.01, bevel_segments=2)
        finalize_bmesh_with_uv(bm, m, uv_scale=0.55, smooth_faces=True)

    name = "ship_interceptor_upg" if upgraded else "ship_interceptor_t1"
    save_and_export_fbx(name, FBX_SHIPS_DIR)


# ==============================================================================
# 2. TANQUE (ESTILO BOMBARDEIRO) - IDENTIDADE: LARANJA/ÂMBAR ÍGNEO (1.0, 0.45, 0.05)
# ==============================================================================
def build_bomber(upgraded=False):
    reset_scene()
    mat_hull, mat_armor, mat_canopy, mat_accent, mat_nozzle = create_ship_materials(
        (1.0, 0.45, 0.05), upgraded, accent_emission=3.4 if upgraded else 2.4
    )

    bm_hull, bm_armor, bm_canopy, bm_accent, bm_nozzle = (bmesh.new() for _ in range(5))

    sections = [
        (-1.60, 0.00, 0.56, 0.36, 0.7),
        (-0.60, 0.05, 0.72, 0.44, 0.7),
        ( 0.45, 0.04, 0.65, 0.40, 0.6),
        ( 1.30, 0.00, 0.44, 0.28, 0.6),
        ( 1.75, -0.04, 0.22, 0.16, 0.4),
    ]
    add_lofted_fuselage(bm_hull, (0, 0, 0), sections)

    add_box_to_bmesh(bm_canopy, (0.0, 0.85, 0.34), (0.56, 0.42, 0.18))
    add_box_to_bmesh(bm_armor, (0.0, 0.75, 0.44), (0.64, 0.56, 0.08))

    # Faixas de identidade Âmbar/Laranja no casco frontal e bombas
    add_box_to_bmesh(bm_accent, (0.0, 0.15, 0.42), (0.36, 0.65, 0.05))
    add_box_to_bmesh(bm_armor, (0.0, 0.0, -0.34), (0.72, 1.45, 0.22))
    for bx in (-0.22, 0.0, 0.22):
        add_cone_to_bmesh(bm_accent, (bx, 0.25, -0.46), 0.08, 0.02, 0.24, sides=8, tilt_x_deg=-90.0)

    for side in (-1.0, 1.0):
        add_swept_aerofoil_wing(
            bm_hull,
            (side * 0.58, -0.20, 0.02),
            (side * (1.75 if upgraded else 1.45), -0.65, -0.04),
            root_chord=1.35,
            tip_chord=0.80,
            root_thick=0.22,
            tip_thick=0.14,
            winglet_h=0.28,
        )
        add_box_to_bmesh(bm_accent, (side * (1.68 if upgraded else 1.38), -0.65, 0.08), (0.10, 0.72, 0.14))
        add_cylindrical_nacelle(bm_nozzle, (side * 1.15, -0.75, 0.04), 1.35, 0.22, 0.26, 0.20, 0.16)
        add_cone_to_bmesh(bm_accent, (side * 1.15, -1.45, 0.04), 0.16, 0.03, 0.28, sides=10, tilt_x_deg=90.0)

    if upgraded:
        add_box_to_bmesh(bm_armor, (0.0, -0.25, 0.48), (0.52, 0.58, 0.20))
        add_cylindrical_nacelle(bm_armor, (-0.12, 0.22, 0.54), 0.75, 0.05, 0.06, 0.05, 0.04)
        add_cylindrical_nacelle(bm_armor, ( 0.12, 0.22, 0.54), 0.75, 0.05, 0.06, 0.05, 0.04)
        for side in (-1.0, 1.0):
            add_box_to_bmesh(bm_armor, (side * 0.76, 0.35, 0.12), (0.18, 1.45, 0.36))
            add_box_to_bmesh(bm_accent, (side * 0.86, 0.35, 0.12), (0.05, 1.15, 0.12))
            add_cylindrical_nacelle(bm_armor, (side * 1.52, -0.10, -0.06), 0.95, 0.11, 0.12, 0.10, 0.08)
            add_cone_to_bmesh(bm_accent, (side * 1.52, 0.42, -0.06), 0.09, 0.02, 0.18, sides=8, tilt_x_deg=-90.0)

    for obj_name, bm, mat in [
        ("Bomber_Hull", bm_hull, mat_hull),
        ("Bomber_HeavyArmor", bm_armor, mat_armor),
        ("Bomber_Bridge", bm_canopy, mat_canopy),
        ("Bomber_IdentityAmber", bm_accent, mat_accent),
        ("Bomber_Thrusters", bm_nozzle, mat_nozzle),
    ]:
        _, m = new_mesh_obj(obj_name, mat, bevel_width=0.012, bevel_segments=2)
        finalize_bmesh_with_uv(bm, m, uv_scale=0.50, smooth_faces=True)

    name = "ship_bomber_upg" if upgraded else "ship_bomber_t1"
    save_and_export_fbx(name, FBX_SHIPS_DIR)


# ==============================================================================
# 3. LONGO ALCANCE (ARTILHARIA) - IDENTIDADE: MAGENTA/ROXO PLASMA (0.80, 0.15, 0.95)
# ==============================================================================
def build_artillery(upgraded=False):
    reset_scene()
    mat_hull, mat_armor, mat_canopy, mat_accent, mat_nozzle = create_ship_materials(
        (0.82, 0.15, 0.95), upgraded, accent_emission=3.8 if upgraded else 2.8
    )

    bm_hull, bm_armor, bm_canopy, bm_accent, bm_nozzle = (bmesh.new() for _ in range(5))

    sections = [
        (-1.45, 0.00, 0.36, 0.24, 0.5),
        (-0.55, 0.02, 0.44, 0.28, 0.5),
        ( 0.45, 0.02, 0.32, 0.22, 0.4),
        ( 1.15, 0.00, 0.22, 0.16, 0.3),
    ]
    add_lofted_fuselage(bm_hull, (0, 0, 0), sections)
    add_box_to_bmesh(bm_canopy, (0.0, -0.10, 0.28), (0.30, 0.55, 0.14))

    if upgraded:
        for side in (-1.0, 1.0):
            add_box_to_bmesh(bm_armor, (side * 0.24, 1.25, 0.04), (0.14, 2.35, 0.18))
            for coil_y in (0.65, 1.15, 1.65, 2.10):
                add_box_to_bmesh(bm_accent, (side * 0.24, coil_y, 0.04), (0.18, 0.10, 0.22))
            add_swept_aerofoil_wing(
                bm_hull,
                (side * 0.36, -0.45, 0.0),
                (side * 1.95, -0.75, 0.32),
                root_chord=0.85,
                tip_chord=0.35,
                root_thick=0.10,
                tip_thick=0.05,
                winglet_h=0.45,
            )
            add_box_to_bmesh(bm_accent, (side * 1.88, -0.68, 0.42), (0.08, 0.38, 0.12))
            add_cylindrical_nacelle(bm_nozzle, (side * 0.55, -1.35, 0.02), 0.90, 0.15, 0.18, 0.14, 0.12)
            add_cone_to_bmesh(bm_accent, (side * 0.55, -1.82, 0.02), 0.11, 0.02, 0.25, sides=10, tilt_x_deg=90.0)
        add_cone_to_bmesh(bm_armor, (0.0, -0.65, 0.26), 0.08, 0.02, 0.55, sides=8)
        add_box_to_bmesh(bm_accent, (0.0, -0.65, 0.78), (0.52, 0.08, 0.10))
    else:
        add_box_to_bmesh(bm_armor, (0.0, 1.15, 0.02), (0.18, 1.95, 0.16))
        for coil_y in (0.85, 1.45):
            add_box_to_bmesh(bm_accent, (0.0, coil_y, 0.02), (0.22, 0.10, 0.20))
        for side in (-1.0, 1.0):
            add_swept_aerofoil_wing(
                bm_hull,
                (side * 0.34, -0.45, 0.0),
                (side * 1.48, -0.70, 0.12),
                root_chord=0.75,
                tip_chord=0.30,
                root_thick=0.09,
                tip_thick=0.04,
                winglet_h=0.22,
            )
            add_box_to_bmesh(bm_accent, (side * 1.42, -0.66, 0.20), (0.07, 0.30, 0.09))
        add_cylindrical_nacelle(bm_nozzle, (0.0, -1.38, 0.0), 0.75, 0.18, 0.20, 0.16, 0.12)
        add_cone_to_bmesh(bm_accent, (0.0, -1.78, 0.0), 0.12, 0.02, 0.22, sides=10, tilt_x_deg=90.0)

    for obj_name, bm, mat in [
        ("Artillery_Hull", bm_hull, mat_hull),
        ("Artillery_Railgun", bm_armor, mat_armor),
        ("Artillery_SensorBridge", bm_canopy, mat_canopy),
        ("Artillery_IdentityMagenta", bm_accent, mat_accent),
        ("Artillery_Nozzle", bm_nozzle, mat_nozzle),
    ]:
        _, m = new_mesh_obj(obj_name, mat, bevel_width=0.01, bevel_segments=2)
        finalize_bmesh_with_uv(bm, m, uv_scale=0.55, smooth_faces=True)

    name = "ship_artillery_upg" if upgraded else "ship_artillery_t1"
    save_and_export_fbx(name, FBX_SHIPS_DIR)


# ==============================================================================
# 4. HANGAR FÁBRICA-ROBÔ CYBERPUNK (1º, 2º E 3º ANDAR - ESTILO CONCEITO 1)
#    - Arquitetura escalonada com costelas blindadas chanfradas e baia rebaixada
#    - Caçambas trapezoidais de sucata + braços robóticos articulados com garras
#    - Tambores de fundição brilhantes (laranja/ciano) + condutos duplos de néon
#    - Torre central com painel de circuito ciano, núcleo magenta e chaminés
#    - Pátio de pouso frontal estilo SpaceX
# ==============================================================================
def add_pipe_segment(bm, p0, p1, radius=0.045, sides=8):
    """Cria um segmento cilíndrico contínuo entre dois pontos 3D p0 e p1."""
    v0 = Vector(p0)
    v1 = Vector(p1)
    diff = v1 - v0
    length = diff.length
    if length < 1e-4:
        return
    mid = (v0 + v1) * 0.5
    quat = Vector((0, 0, 1)).rotation_difference(diff.normalized())
    mat = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=sides,
        radius1=radius,
        radius2=radius,
        depth=length,
        matrix=mat,
    )


def add_pipe_path(bm, pts, radius=0.045, sides=8):
    for i in range(len(pts) - 1):
        add_pipe_segment(bm, pts[i], pts[i + 1], radius=radius, sides=sides)
        bmesh.ops.create_icosphere(
            bm,
            subdivisions=1,
            radius=radius * 1.15,
            matrix=Matrix.Translation(pts[i + 1]),
        )


def add_robotic_crane_arm(bm_hull, bm_dark, bm_neon, base_pos, elbow_pos, wrist_pos, target_pos, neon_mat_bm):
    """Braço robótico industrial articulado (base giratória, lança dupla, pistão e garra de 3 dedos)."""
    bx, by, bz = base_pos
    # Pedestal + torre giratória
    add_cone_to_bmesh(bm_dark, (bx, by, bz), 0.22, 0.17, 0.20, sides=10)
    add_box_to_bmesh(bm_hull, (bx, by, bz + 0.24), (0.28, 0.28, 0.22))
    # Braço principal (base -> cotovelo)
    add_pipe_segment(bm_hull, (bx, by, bz + 0.30), elbow_pos, radius=0.075, sides=8)
    add_pipe_segment(bm_dark, (bx + 0.05, by, bz + 0.22), (elbow_pos[0] + 0.04, elbow_pos[1], elbow_pos[2] - 0.08), radius=0.035, sides=6)
    # Junta iluminada no cotovelo
    bmesh.ops.create_icosphere(bm_neon, subdivisions=1, radius=0.09, matrix=Matrix.Translation(elbow_pos))
    # Antebraço (cotovelo -> pulso)
    add_pipe_segment(bm_hull, elbow_pos, wrist_pos, radius=0.06, sides=8)
    bmesh.ops.create_icosphere(neon_mat_bm, subdivisions=1, radius=0.065, matrix=Matrix.Translation(wrist_pos))
    # Garra de 3 dedos voltada para target_pos
    w = Vector(wrist_pos)
    t = Vector(target_pos)
    d = (t - w).normalized()
    right = d.cross(Vector((0, 0, 1)))
    if right.length < 1e-4:
        right = Vector((1, 0, 0))
    right.normalize()
    up = right.cross(d).normalized()
    for offset in (right * 0.13, -right * 0.13, up * 0.13):
        knuckle = w + d * 0.14 + offset
        tip = w + d * 0.30 + offset * 0.45
        add_pipe_segment(bm_dark, w, knuckle, radius=0.025, sides=6)
        add_pipe_segment(bm_dark, knuckle, tip, radius=0.02, sides=6)


def add_scrap_bin(bm_hull, bm_dark, bm_amber, center_xy, base_z, size_xy=(0.82, 0.72), height=0.42):
    """Caçamba industrial cheia de sucata metálica irregular."""
    cx, cy = center_xy
    sx, sy = size_xy
    # Paredes da caçamba
    add_box_to_bmesh(bm_dark, (cx, cy, base_z + 0.04), (sx, sy, 0.08))
    add_box_to_bmesh(bm_hull, (cx, cy - sy * 0.46, base_z + height * 0.5), (sx, 0.07, height))
    add_box_to_bmesh(bm_hull, (cx, cy + sy * 0.46, base_z + height * 0.5), (sx, 0.07, height))
    add_box_to_bmesh(bm_hull, (cx - sx * 0.46, cy, base_z + height * 0.5), (0.07, sy, height))
    add_box_to_bmesh(bm_hull, (cx + sx * 0.46, cy, base_z + height * 0.5), (0.07, sy, height))
    # Monte de peças/sucata dentro
    pieces = [
        (-0.18, -0.10, 0.22, (0.28, 0.18, 0.14), 24.0, 12.0),
        ( 0.12,  0.08, 0.24, (0.24, 0.28, 0.16), -32.0, -15.0),
        (-0.04,  0.16, 0.28, (0.32, 0.14, 0.12), 48.0, 18.0),
        ( 0.18, -0.14, 0.26, (0.20, 0.22, 0.15), -18.0, 22.0),
        ( 0.00,  0.00, 0.34, (0.26, 0.20, 0.14), 15.0, -25.0),
    ]
    for dx, dy, dz, psz, yaw, pitch in pieces:
        add_box_to_bmesh(bm_dark, (cx + dx, cy + dy, base_z + dz), psz, yaw_deg=yaw, pitch_deg=pitch)
    add_box_to_bmesh(bm_amber, (cx - 0.05, cy + 0.03, base_z + 0.36), (0.12, 0.10, 0.06), yaw_deg=30.0)


def add_smelting_drum(bm_hull, bm_dark, bm_amber, bm_cyan, pos, length=0.72, radius=0.26):
    """Tambor de fundição horizontal brilhante (laranja interno + saída ciano)."""
    px, py, pz = pos
    # Berço de sustentação
    add_box_to_bmesh(bm_dark, (px, py, pz - radius * 0.7), (length * 0.9, radius * 1.8, 0.18))
    # Casco cilíndrico horizontal ao longo de X
    add_pipe_segment(bm_hull, (px - length * 0.5, py, pz), (px + length * 0.5, py, pz), radius=radius, sides=14)
    # Anéis de reforço
    for ox in (-length * 0.38, 0.0, length * 0.38):
        add_pipe_segment(bm_dark, (px + ox - 0.04, py, pz), (px + ox + 0.04, py, pz), radius=radius * 1.12, sides=14)
    # Núcleo incandescente laranja na abertura esquerda e plasma ciano na direita
    add_pipe_segment(bm_amber, (px - length * 0.52, py, pz), (px - length * 0.28, py, pz), radius=radius * 0.72, sides=12)
    add_pipe_segment(bm_cyan, (px + length * 0.35, py, pz), (px + length * 0.55, py, pz), radius=radius * 0.68, sides=12)


def _find_hangar_tex(pattern):
    for folder in (r"z:\Planet Discover\BlenderSource\Textures", r"z:\Planet Discover\BlenderSource\Textures\news"):
        hits = glob.glob(os.path.join(folder, pattern))
        if hits:
            return hits[0]
    return ""


def create_hangar_pbr_mat(name, pattern, fallback_rgb=(0.18, 0.20, 0.24), tex_scale=1.0, roughness=0.45, metallic=0.55, bump_strength=0.20, tint_rgb=(1.0, 1.0, 1.0), emission_strength=0.0):
    """Material PBR com UV real exportável para FBX/Unity e texturas harmoniosas do projeto."""
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_path = _find_hangar_tex(pattern)
    if tex_path and os.path.exists(tex_path):
        coord = nodes.new(type="ShaderNodeTexCoord")
        mapping = nodes.new(type="ShaderNodeMapping")
        mapping.inputs["Scale"].default_value = (tex_scale, tex_scale, tex_scale)
        links.new(coord.outputs["UV"], mapping.inputs["Vector"])

        img_node = nodes.new(type="ShaderNodeTexImage")
        img_node.image = bpy.data.images.load(tex_path, check_existing=True)
        links.new(mapping.outputs["Vector"], img_node.inputs["Vector"])

        mix = nodes.new(type="ShaderNodeMixRGB")
        mix.blend_type = "MULTIPLY"
        mix.inputs["Fac"].default_value = 0.88
        mix.inputs["Color2"].default_value = (*srgb_to_linear(tint_rgb), 1.0)
        links.new(img_node.outputs["Color"], mix.inputs["Color1"])
        links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])

        if emission_strength > 0.01:
            links.new(img_node.outputs["Color"], bsdf.inputs["Emission"])
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = emission_strength

        bump = nodes.new(type="ShaderNodeBump")
        bump.inputs["Strength"].default_value = bump_strength
        bump.inputs["Distance"].default_value = 0.015
        links.new(img_node.outputs["Color"], bump.inputs["Height"])
        links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    else:
        bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(fallback_rgb), 1.0)

    return mat


def build_cyberpunk_robot_hangar(level=1):
    reset_scene()
    # Paleta AAA harmoniosa: cada elemento tem sua própria textura dedicada e escala UV real:
    mat_floor   = create_hangar_pbr_mat("Mat_HangarFloorAsphalt", "*Dark_charcoal_sci-fi_city_asphalt*", (0.08, 0.09, 0.11), tex_scale=0.35, roughness=0.72, metallic=0.18, bump_strength=0.16, tint_rgb=(0.56, 0.60, 0.68))
    mat_walls   = create_hangar_pbr_mat("Mat_HangarArmorWalls", "*Spacecraft_hull_armor_plating*", (0.16, 0.19, 0.24), tex_scale=0.45, roughness=0.34, metallic=0.76, bump_strength=0.22, tint_rgb=(0.40, 0.48, 0.58))
    mat_roof    = create_hangar_pbr_mat("Mat_HangarMetalRoof", "*Jet_turbine_exhaust*", (0.14, 0.17, 0.22), tex_scale=0.58, roughness=0.28, metallic=0.88, bump_strength=0.18, tint_rgb=(0.74, 0.80, 0.88))
    mat_hatch   = create_hangar_pbr_mat("Mat_HangarHatch", "*Jet_turbine_exhaust*", (0.11, 0.13, 0.17), tex_scale=0.75, roughness=0.26, metallic=0.90, bump_strength=0.22, tint_rgb=(0.50, 0.56, 0.66))
    mat_mech    = create_hangar_pbr_mat("Mat_HangarMech", "*Corroded_steel_deck*", (0.18, 0.20, 0.24), tex_scale=0.68, roughness=0.38, metallic=0.80, bump_strength=0.22, tint_rgb=(0.56, 0.60, 0.66))
    mat_scrap   = create_hangar_pbr_mat("Mat_HangarScrap", "*Corroded_steel_deck*", (0.22, 0.18, 0.14), tex_scale=0.90, roughness=0.62, metallic=0.65, bump_strength=0.26, tint_rgb=(0.82, 0.72, 0.62))
    mat_pads    = create_hangar_pbr_mat("Mat_HangarLandingPads", "*Corroded_steel_deck*", (0.16, 0.18, 0.22), tex_scale=0.72, roughness=0.44, metallic=0.68, bump_strength=0.14, tint_rgb=(0.48, 0.54, 0.62))
    mat_plasma  = create_hangar_pbr_mat("Mat_HangarPlasmaCore", "*Plasma_reactor_containment*", (0.15, 0.75, 1.0), tex_scale=0.95, roughness=0.18, metallic=0.20, bump_strength=0.10, tint_rgb=(1.0, 1.0, 1.0), emission_strength=2.2)

    mat_cyan    = create_neon_accent_mat("Mat_CyNeonCyan", (0.05, 0.92, 1.0), 3.4)
    mat_amber   = create_neon_accent_mat("Mat_CyNeonAmber", (1.0, 0.48, 0.05), 3.6)
    mat_magenta = create_neon_accent_mat("Mat_CyNeonMagenta", (0.78, 0.14, 0.98), 3.2)

    bm_floor, bm_walls, bm_roof, bm_mech, bm_scrap, bm_pads, bm_plasma = (bmesh.new() for _ in range(7))
    bm_hatch_l, bm_hatch_r = bmesh.new(), bmesh.new()
    bm_cyan, bm_amber, bm_magenta = (bmesh.new() for _ in range(3))

    # ==========================================================================
    # 1. BASE ASFÁLTICA E PÁTIO DE POUSO SPACEX PARA 10 NAVES (2x5 PADS)
    # ==========================================================================
    add_box_to_bmesh(bm_floor, (0.0, -0.45, 0.10), (5.0, 4.8, 0.20))
    add_box_to_bmesh(bm_mech,  (0.0, -2.82, 0.14), (5.0, 0.18, 0.12), pitch_deg=18.0)

    # 10 Pads SpaceX organizados em 2 fileiras de 5 no pátio frontal (comporta 10 naves!)
    for r in range(2):
        for c in range(5):
            px = -1.20 + c * 0.76
            py = -1.35 - r * 0.68
            # Plataforma xadrez do pad + borda elevada chanfrada + cruz ciano + faróis de canto
            add_box_to_bmesh(bm_pads, (px, py, 0.215), (0.66, 0.54, 0.04))
            add_box_to_bmesh(bm_mech, (px, py - 0.25, 0.235), (0.64, 0.04, 0.03))
            add_box_to_bmesh(bm_mech, (px, py + 0.25, 0.235), (0.64, 0.04, 0.03))
            add_box_to_bmesh(bm_cyan, (px, py, 0.24), (0.42, 0.032, 0.015))
            add_box_to_bmesh(bm_cyan, (px, py, 0.24), (0.032, 0.28, 0.015))
            for cx_o, cy_o in ((-0.26, -0.20), (0.26, -0.20), (-0.26, 0.20), (0.26, 0.20)):
                add_box_to_bmesh(bm_amber, (px + cx_o, py + cy_o, 0.242), (0.04, 0.04, 0.02))

    # Torres micro-refletoras fixadas nos cantos do pátio
    for lx, ly in ((-2.28, -2.52), (2.28, -2.52)):
        add_box_to_bmesh(bm_mech, (lx, ly, 0.215), (0.18, 0.18, 0.04))
        add_cone_to_bmesh(bm_mech, (lx, ly, 0.22), 0.06, 0.03, 0.44, sides=8)
        add_box_to_bmesh(bm_cyan, (lx, ly, 0.67), (0.14, 0.08, 0.06))

    # ==========================================================================
    # 2. 1º ANDAR: GRANDE BAIA DE LANÇAMENTO + TELHADO COM ESCOTILHA RETRÁTIL
    # ==========================================================================
    add_box_to_bmesh(bm_walls, (-0.82, 0.18, 0.68), (0.42, 1.48, 0.96))
    add_box_to_bmesh(bm_walls, ( 1.78, 0.18, 0.68), (0.42, 1.48, 0.96))
    add_box_to_bmesh(bm_walls, ( 0.48, 0.80, 0.68), (2.40, 0.34, 0.96))
    add_box_to_bmesh(bm_walls, ( 0.48,-0.42, 0.68), (2.40, 0.26, 0.96))
    for rx in (-0.85, -0.35, 0.15, 0.82, 1.32, 1.82):
        add_box_to_bmesh(bm_mech, (rx, -0.46, 0.70), (0.16, 0.48, 1.02))
        add_box_to_bmesh(bm_walls, (rx, -0.68, 0.46), (0.14, 0.22, 0.56), pitch_deg=-18.0)

    # Portão frontal inferior de serviço
    add_box_to_bmesh(bm_floor, (0.48, -0.58, 0.48), (1.12, 0.16, 0.56))
    add_box_to_bmesh(bm_cyan, (0.48, -0.52, 0.78), (1.16, 0.05, 0.05))

    # Telhado Metálico Escovado Limpo (Jet_turbine_exhaust) em volta da abertura da Escotilha
    add_box_to_bmesh(bm_roof, (-0.42, 0.18, 1.20), (1.22, 1.56, 0.14))
    add_box_to_bmesh(bm_roof, ( 1.38, 0.18, 1.20), (1.22, 1.56, 0.14))
    add_box_to_bmesh(bm_roof, ( 0.48, 0.76, 1.20), (0.96, 0.40, 0.14))
    add_box_to_bmesh(bm_roof, ( 0.48,-0.40, 1.20), (0.96, 0.40, 0.14))
    # Trilhos hidráulicos elevados na frente/atrás da escotilha + anel ciano + núcleo de plasma no fundo do poço
    add_box_to_bmesh(bm_mech, (0.48,  0.60, 1.28), (1.42, 0.08, 0.08))
    add_box_to_bmesh(bm_mech, (0.48, -0.24, 1.28), (1.42, 0.08, 0.08))
    add_box_to_bmesh(bm_cyan, (0.48, 0.18, 1.15), (0.94, 0.84, 0.05))
    add_box_to_bmesh(bm_plasma, (0.48, 0.18, 0.30), (0.80, 0.70, 0.10))

    # Duas portas móveis detalhadas da Escotilha no telhado (animadas em Update() no Unity!)
    add_box_to_bmesh(bm_hatch_l, (0.24, 0.18, 1.27), (0.45, 0.76, 0.07))
    add_box_to_bmesh(bm_hatch_l, (0.14, 0.18, 1.31), (0.08, 0.70, 0.04))
    add_box_to_bmesh(bm_hatch_l, (0.34, 0.18, 1.31), (0.08, 0.70, 0.04))
    add_box_to_bmesh(bm_hatch_r, (0.72, 0.18, 1.27), (0.45, 0.76, 0.07))
    add_box_to_bmesh(bm_hatch_r, (0.62, 0.18, 1.31), (0.08, 0.70, 0.04))
    add_box_to_bmesh(bm_hatch_r, (0.82, 0.18, 1.31), (0.08, 0.70, 0.04))

    # Ala Esquerda Térrea: Caçamba de Sucata 1 + Tambor de Fundição 1 + Braço Robótico 1
    add_box_to_bmesh(bm_walls, (-1.55, 0.35, 0.52), (1.25, 1.45, 0.64))
    add_box_to_bmesh(bm_roof,  (-1.55, 0.35, 0.86), (1.28, 1.48, 0.06))
    add_scrap_bin(bm_mech, bm_scrap, bm_amber, (-1.78, -0.92), 0.20, size_xy=(0.86, 0.76), height=0.44)
    add_smelting_drum(bm_mech, bm_walls, bm_amber, bm_cyan, (-1.45, -0.05, 0.88), length=0.82, radius=0.24)
    add_cone_to_bmesh(bm_mech, (-0.92, -0.40, 1.12), 0.11, 0.08, 0.78, sides=10)
    add_robotic_crane_arm(
        bm_mech, bm_walls, bm_amber,
        base_pos=(-2.12, -0.18, 0.20),
        elbow_pos=(-2.26, -0.45, 1.28),
        wrist_pos=(-1.84, -0.78, 0.98),
        target_pos=(-1.78, -0.90, 0.62),
        neon_mat_bm=bm_cyan,
    )

    add_pipe_path(bm_cyan, [(-1.92, -0.58, 0.28), (-1.55, -0.58, 0.88), (-1.15, 0.22, 0.96), (-1.15, 0.65, 1.38)], radius=0.042)
    add_pipe_path(bm_amber, [(-1.84, -0.64, 0.28), (-1.47, -0.64, 0.82), (-1.07, 0.22, 0.90), (-1.07, 0.65, 1.32)], radius=0.036)

    # ==========================================================================
    # 3. 2º ANDAR: TERRAÇO ESCALONADO (RECUADO ATRÁS DA ESCOTILHA!) + 2ª FORNALHA
    # ==========================================================================
    if level >= 2:
        add_box_to_bmesh(bm_walls, (0.15, 1.22, 1.56), (2.45, 0.92, 0.92))
        add_box_to_bmesh(bm_roof,  (0.15, 1.22, 2.05), (2.52, 0.98, 0.10))
        for rx in (-0.82, -0.25, 0.35, 0.95):
            add_box_to_bmesh(bm_mech, (rx, 0.76, 1.56), (0.14, 0.26, 0.88))
        add_box_to_bmesh(bm_plasma, (0.28, 0.73, 1.54), (0.72, 0.06, 0.42))
        add_box_to_bmesh(bm_magenta, (0.28, 0.72, 1.76), (0.76, 0.05, 0.04))
        add_box_to_bmesh(bm_magenta, (0.28, 0.72, 1.32), (0.76, 0.05, 0.04))
        add_box_to_bmesh(bm_cyan, (-0.52, 0.73, 1.60), (0.52, 0.05, 0.05))
        add_box_to_bmesh(bm_cyan, (-0.38, 0.73, 1.44), (0.38, 0.05, 0.05))

        add_scrap_bin(bm_mech, bm_scrap, bm_amber, (-2.05, -0.18), 0.20, size_xy=(0.76, 0.68), height=0.40)
        add_smelting_drum(bm_mech, bm_walls, bm_amber, bm_cyan, (-0.95, 0.98, 1.72), length=0.68, radius=0.20)
        add_robotic_crane_arm(
            bm_mech, bm_walls, bm_cyan,
            base_pos=(-1.42, 0.82, 1.18),
            elbow_pos=(-1.92, 0.48, 2.08),
            wrist_pos=(-2.00, 0.02, 1.55),
            target_pos=(-2.05, -0.18, 0.88),
            neon_mat_bm=bm_amber,
        )
        add_cone_to_bmesh(bm_mech, (1.18, 1.28, 2.08), 0.14, 0.10, 0.95, sides=10)
        add_cone_to_bmesh(bm_mech, (0.92, 1.42, 2.08), 0.11, 0.08, 0.78, sides=10)

    # ==========================================================================
    # 4. 3º ANDAR: TORRE DE COMANDO MONUMENTAL + CIRCUITO CIANO + BRAÇOS TOPO
    # ==========================================================================
    if level >= 3:
        add_box_to_bmesh(bm_walls, (0.12, 1.32, 2.58), (1.58, 0.86, 1.15))
        add_box_to_bmesh(bm_roof,  (0.12, 1.32, 3.22), (1.28, 0.78, 0.28))
        for sx in (-0.72, 0.96):
            add_box_to_bmesh(bm_mech, (sx, 0.96, 2.52), (0.22, 0.36, 1.22))

        add_box_to_bmesh(bm_cyan, (0.36, 0.86, 2.48), (0.64, 0.05, 0.40))
        add_box_to_bmesh(bm_walls, (0.36, 0.85, 2.48), (0.46, 0.06, 0.24))
        add_pipe_path(bm_cyan, [(-1.15, 0.65, 1.38), (-0.42, 0.85, 2.05), (-0.42, 0.85, 2.95), (-0.18, 0.85, 3.35)], radius=0.045)
        add_pipe_path(bm_amber, [(0.82, 0.85, 1.45), (0.82, 0.85, 2.35), (0.58, 0.85, 2.35), (0.58, 0.85, 2.85)], radius=0.040)

        add_robotic_crane_arm(
            bm_mech, bm_walls, bm_cyan,
            base_pos=(-0.78, 1.18, 2.10),
            elbow_pos=(-1.42, 0.85, 2.88),
            wrist_pos=(-1.68, 0.42, 2.42),
            target_pos=(-1.62, 0.22, 1.98),
            neon_mat_bm=bm_cyan,
        )
        add_robotic_crane_arm(
            bm_mech, bm_walls, bm_amber,
            base_pos=(1.32, 1.18, 2.08),
            elbow_pos=(1.95, 0.78, 2.82),
            wrist_pos=(2.05, 0.32, 2.32),
            target_pos=(2.02, 0.12, 1.82),
            neon_mat_bm=bm_amber,
        )
        add_cone_to_bmesh(bm_mech, (-0.15, 1.32, 3.45), 0.09, 0.03, 0.85, sides=8)
        add_box_to_bmesh(bm_cyan, (-0.15, 1.32, 4.25), (0.42, 0.06, 0.06))

    for obj_name, bm, mat in [
        ("Hangar_FloorAsphalt", bm_floor, mat_floor),
        ("Hangar_ArmorWalls",   bm_walls, mat_walls),
        ("Hangar_MetalRoof",    bm_roof, mat_roof),
        ("Hangar_HatchLeft",    bm_hatch_l, mat_hatch),
        ("Hangar_HatchRight",   bm_hatch_r, mat_hatch),
        ("Hangar_MechArms",     bm_mech, mat_mech),
        ("Hangar_ScrapMetal",   bm_scrap, mat_scrap),
        ("Hangar_LandingPads",  bm_pads, mat_pads),
        ("Hangar_PlasmaCore",   bm_plasma, mat_plasma),
        ("Hangar_NeonCyan",     bm_cyan, mat_cyan),
        ("Hangar_NeonAmber",    bm_amber, mat_amber),
        ("Hangar_NeonMagenta",  bm_magenta, mat_magenta),
    ]:
        if len(bm.verts) == 0:
            bm.free()
            continue
        _, m = new_mesh_obj(obj_name, mat, bevel_width=0.012, bevel_segments=2)
        finalize_bmesh_with_uv(bm, m, uv_scale=1.0, smooth_faces=False)

    asset_name = "hangar_building" if level == 1 else f"hangar_building_lv{level}"
    save_and_export_fbx(asset_name, FBX_BUILDINGS_DIR)


if __name__ == "__main__":
    build_interceptor(upgraded=False)
    build_interceptor(upgraded=True)
    build_bomber(upgraded=False)
    build_bomber(upgraded=True)
    build_artillery(upgraded=False)
    build_artillery(upgraded=True)
    build_cyberpunk_robot_hangar(level=1)
    build_cyberpunk_robot_hangar(level=2)
    build_cyberpunk_robot_hangar(level=3)
    print("[BLENDER] Naves com identidade de cor + 3 Andares do Hangar Cyberpunk exportados!")
