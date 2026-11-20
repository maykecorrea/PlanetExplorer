import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

# ==============================================================================
# PLANET DISCOVER - HERO MALE (PROTOTIPO 2: ENGENHEIRO DE CAMPO)
# ETAPA 1: CORPO BASE ANATOMICO (CLAY STUDIO) - BLENDER 3.3.21 LTS
# ==============================================================================

BLEND_PATH = r"z:\Planet Discover\BlenderSource\Assets\hero_male.blend"
RENDER_DIR = r"z:\Planet Discover\BlenderSource\Renders"
ARTIFACT_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\30d3c5dd-e593-4a4b-b1e1-5891df11680d"
RENDER_PATH = os.path.join(RENDER_DIR, "hero_male_step1_base_body.png")
ARTIFACT_RENDER_PATH = os.path.join(ARTIFACT_DIR, "hero_male_step1_base_body.png")

os.makedirs(os.path.dirname(BLEND_PATH), exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)
os.makedirs(ARTIFACT_DIR, exist_ok=True)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)


def create_clay_material(name, tone=(0.74, 0.72, 0.70), roughness=0.45):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (550, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (220, 0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Specular"].default_value = 0.35
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    lin = srgb_to_linear(tone)
    ao = nodes.new(type="ShaderNodeAmbientOcclusion")
    ao.location = (-260, 120)
    ao.inputs["Distance"].default_value = 0.25
    ao.inputs["Color"].default_value = (*lin, 1.0)

    gamma = nodes.new(type="ShaderNodeGamma")
    gamma.location = (0, 120)
    gamma.inputs["Gamma"].default_value = 1.45
    links.new(ao.outputs["Color"], gamma.inputs["Color"])
    links.new(gamma.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def finalize_bmesh_to_object(bm, name, mat, subsurf_levels=1, auto_smooth_deg=42.0):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(auto_smooth_deg)
    for poly in mesh.polygons:
        poly.use_smooth = True

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)

    if subsurf_levels > 0:
        sub = obj.modifiers.new(name="Subsurf", type="SUBSURF")
        sub.levels = subsurf_levels
        sub.render_levels = subsurf_levels
    return obj


def add_loft_chain(bm, sections, segments=16, cap_start=True, cap_end=True):
    """
    sections: lista de tuplas (center_vec, rx, ry, rot_matrix_or_None)
    onde o eixo local da secao e definido por rot_matrix (default Z-up: X=rx, Y=ry).
    """
    rings = []
    for center, rx, ry, rot in sections:
        ring = []
        for i in range(segments):
            ang = 2.0 * math.pi * i / segments
            local = Vector((math.cos(ang) * rx, math.sin(ang) * ry, 0.0))
            if rot is not None:
                local = rot @ local
            v = bm.verts.new(center + local)
            ring.append(v)
        rings.append(ring)

    for r_idx in range(len(rings) - 1):
        r0 = rings[r_idx]
        r1 = rings[r_idx + 1]
        for i in range(segments):
            ni = (i + 1) % segments
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))

    if cap_start and rings:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end and rings:
        bm.faces.new(rings[-1])
    return rings


def add_limb_chain(bm, points_radii, segments=12, cap_start=True, cap_end=True):
    """
    points_radii: lista de (Vector pos, rx, ry, forward_hint_vec)
    Constroi frames ortonormais suaves ao longo do membro para evitar torcao.
    """
    rings = []
    n = len(points_radii)
    for idx, (pos, rx, ry, fwd_hint) in enumerate(points_radii):
        if idx == 0:
            tangent = (points_radii[1][0] - pos).normalized()
        elif idx == n - 1:
            tangent = (pos - points_radii[idx - 1][0]).normalized()
        else:
            tangent = (points_radii[idx + 1][0] - points_radii[idx - 1][0]).normalized()

        # Alinha eixo X local com side e eixo Y local com forward
        fwd = (fwd_hint - tangent * fwd_hint.dot(tangent))
        if fwd.length < 1e-4:
            fwd = Vector((0.0, -1.0, 0.0))
        fwd.normalize()
        side = fwd.cross(tangent).normalized()

        ring = []
        for i in range(segments):
            ang = 2.0 * math.pi * i / segments
            offset = side * (math.cos(ang) * rx) + fwd * (math.sin(ang) * ry)
            ring.append(bm.verts.new(pos + offset))
        rings.append(ring)

    for r_idx in range(len(rings) - 1):
        r0 = rings[r_idx]
        r1 = rings[r_idx + 1]
        for i in range(segments):
            ni = (i + 1) % segments
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))

    if cap_start and rings:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end and rings:
        bm.faces.new(rings[-1])
    return rings


def build_base_body(mat_body):
    bm = bmesh.new()

    # 1. TORSO + PESCOCO (Z=0.86 pelve ate Z=1.52 topo pescoco)
    # Frente do personagem aponta para -Y (convencao padrao Blender Front View)
    torso_sections = [
        (Vector((0.0, 0.00, 0.84)), 0.140, 0.095, None),  # Base pelve
        (Vector((0.0, 0.00, 0.92)), 0.160, 0.110, None),  # Quadril
        (Vector((0.0, -0.01, 1.04)), 0.136, 0.095, None), # Cintura marcada
        (Vector((0.0, -0.015, 1.18)), 0.175, 0.118, None),# Costelas
        (Vector((0.0, -0.020, 1.30)), 0.218, 0.132, None),# Peitoral largo
        (Vector((0.0, 0.00, 1.39)), 0.192, 0.106, None),  # Ombros / Trapezio
        (Vector((0.0, 0.008, 1.44)), 0.068, 0.066, None), # Base pescoco
        (Vector((0.0, 0.008, 1.57)), 0.058, 0.058, None), # Topo pescoco (entra na cabeca sem gap)
    ]
    add_loft_chain(bm, torso_sections, segments=16, cap_start=True, cap_end=True)

    # 2. PERNAS (Esquerda +X e Direita -X) - encaixadas dentro da pelve (Z=0.95) para nao haver gap
    for side_sign in (-1.0, 1.0):
        hip_x = 0.092 * side_sign
        fwd = Vector((0.0, -1.0, 0.0))
        leg_pts = [
            (Vector((hip_x * 0.85, 0.00, 0.96)), 0.088, 0.092, fwd),  # Encaixe interno na pelve
            (Vector((hip_x * 1.00, -0.004, 0.84)), 0.086, 0.090, fwd),# Topo da coxa
            (Vector((hip_x * 1.02, -0.008, 0.68)), 0.076, 0.080, fwd),# Quadriceps
            (Vector((hip_x * 1.00, -0.012, 0.50)), 0.055, 0.058, fwd),# Joelho
            (Vector((hip_x * 1.00, 0.014, 0.35)), 0.060, 0.066, fwd), # Panturrilha
            (Vector((hip_x * 1.00, 0.010, 0.14)), 0.042, 0.044, fwd), # Tornozelo
            (Vector((hip_x * 1.00, 0.005, 0.05)), 0.044, 0.050, fwd), # Base pe
        ]
        add_limb_chain(bm, leg_pts, segments=14, cap_start=True, cap_end=True)

        # Pe anatomico apoiado em Z=0.0
        foot_fwd = Vector((0.0, 0.0, 1.0))
        foot_pts = [
            (Vector((hip_x, 0.050, 0.042)), 0.044, 0.040, foot_fwd),   # Calcanhar
            (Vector((hip_x, -0.010, 0.038)), 0.046, 0.038, foot_fwd),  # Arco
            (Vector((hip_x, -0.085, 0.030)), 0.050, 0.030, foot_fwd),  # Peito do pe
            (Vector((hip_x, -0.145, 0.022)), 0.042, 0.020, foot_fwd),  # Ponta dos dedos
        ]
        add_limb_chain(bm, foot_pts, segments=10, cap_start=True, cap_end=True)

    # 3. BRACOS EM A-POSE + MAO CONTINUA (sem quebra no pulso!)
    for side_sign in (-1.0, 1.0):
        fwd = Vector((0.0, -1.0, 0.0))
        wrist = Vector((0.465 * side_sign, -0.035, 0.87))
        elbow = Vector((0.335 * side_sign, 0.005, 1.12))
        hand_dir = (wrist - Vector((0.405 * side_sign, -0.015, 0.99))).normalized()
        palm_center = wrist + hand_dir * 0.045
        fingers_mid = palm_center + hand_dir * 0.052
        fingers_tip = fingers_mid + hand_dir * 0.040

        arm_pts = [
            (Vector((0.155 * side_sign, 0.005, 1.32)), 0.070, 0.068, fwd), # Encaixe interno ombro
            (Vector((0.205 * side_sign, 0.005, 1.32)), 0.068, 0.066, fwd), # Deltoide
            (Vector((0.268 * side_sign, 0.000, 1.23)), 0.054, 0.055, fwd), # Biceps
            (elbow, 0.045, 0.045, fwd),                                    # Cotovelo
            (Vector((0.405 * side_sign, -0.015, 0.99)), 0.047, 0.045, fwd),# Antebraco
            (wrist, 0.032, 0.028, fwd),                                    # Pulso continuo
            (palm_center, 0.042, 0.020, fwd),                              # Palma
            (fingers_mid, 0.038, 0.015, fwd),                              # Dedos
            (fingers_tip, 0.022, 0.010, fwd),                              # Ponta dedos
        ]
        add_limb_chain(bm, arm_pts, segments=12, cap_start=True, cap_end=True)

        # Polegar encaixado na palma
        thumb_base = palm_center + Vector((-0.010 * side_sign, -0.018, 0.010))
        thumb_tip = thumb_base + hand_dir * 0.038 + Vector((-0.014 * side_sign, -0.022, -0.008))
        add_limb_chain(
            bm,
            [
                (thumb_base, 0.015, 0.014, fwd),
                ((thumb_base + thumb_tip) * 0.5, 0.013, 0.012, fwd),
                (thumb_tip, 0.009, 0.009, fwd),
            ],
            segments=8,
            cap_start=True,
            cap_end=True,
        )

    return finalize_bmesh_to_object(bm, "HeroM_00_BaseBody", mat_body, subsurf_levels=1, auto_smooth_deg=45.0)


def build_base_head(mat_body):
    bm = bmesh.new()
    # Cria icosphere subdividida e esculpe proporcoes masculinas estilizadas (queixo, maxilar, nariz, sobrancelhas)
    ret = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=0.115)
    verts = ret["verts"]

    for v in verts:
        p = v.co.copy()
        # Alinha proporcao cranio + mandibula
        p.x *= 0.84
        p.y *= 0.96
        p.z *= 1.15

        # Afinar mandibula e projetar levemente o queixo para frente (-Y)
        if p.z < 0.0:
            t = min(1.0, abs(p.z) / 0.13)
            p.x *= (1.0 - 0.36 * t)
            if p.y < 0.0:
                p.y -= 0.018 * t

        # Achatamento leve das temporas
        if abs(p.x) > 0.065 and p.z > -0.02 and p.z < 0.06:
            p.x *= 0.94

        # Arco da sobrancelha mais marcado (z ~ 0.018..0.048, y < -0.05)
        if p.y < -0.055 and 0.015 < p.z < 0.048 and abs(p.x) < 0.068:
            p.y -= 0.020 * (1.0 - abs(p.x) / 0.072)

        # Ponte e ponta do nariz bem definidas (centro X, -0.032 < z < 0.022, y < -0.065)
        if abs(p.x) < 0.024 and -0.032 < p.z < 0.024 and p.y < -0.065:
            nose_profile = max(0.0, 1.0 - abs(p.x) / 0.024)
            nose_vert = 1.0 - abs(p.z + 0.010) / 0.038
            p.y -= 0.034 * nose_profile * max(0.0, nose_vert)

        # Orbitas oculares
        if 0.020 < abs(p.x) < 0.058 and -0.004 < p.z < 0.020 and p.y < -0.065:
            p.y += 0.014

        v.co = p + Vector((0.0, -0.012, 1.635))

    # Globos oculares estilizados encaixados nas orbitas
    for side_sign in (-1.0, 1.0):
        eye_bm = bmesh.new()
        r_eye = bmesh.ops.create_icosphere(eye_bm, subdivisions=2, radius=0.015)
        for ev in r_eye["verts"]:
            ep = ev.co
            ep.y *= 0.80
            ev.co = ep + Vector((0.036 * side_sign, -0.102, 1.644))
        vmap = {ev: bm.verts.new(ev.co) for ev in eye_bm.verts}
        for ef in eye_bm.faces:
            bm.faces.new([vmap[v] for v in ef.verts])
        eye_bm.free()

    # Orelhas estilizadas em cada lado
    for side_sign in (-1.0, 1.0):
        ear_bm = bmesh.new()
        r_ear = bmesh.ops.create_icosphere(ear_bm, subdivisions=2, radius=0.024)
        for ev in r_ear["verts"]:
            ep = ev.co
            ep.x *= 0.38
            ep.y *= 0.65
            ep.z *= 1.15
            ev.co = ep + Vector((0.094 * side_sign, 0.006, 1.625))
        # Copia para bm principal
        vmap = {}
        for ev in ear_bm.verts:
            vmap[ev] = bm.verts.new(ev.co)
        for ef in ear_bm.faces:
            bm.faces.new([vmap[v] for v in ef.verts])
        ear_bm.free()

    return finalize_bmesh_to_object(bm, "HeroM_00_BaseHead", mat_body, subsurf_levels=1, auto_smooth_deg=45.0)


def build_base_hair(mat_hair):
    bm = bmesh.new()

    # Cabelo curto desalinhado estilo Prototipo 2 (Engenheiro de Campo)
    # Base craniana do cabelo + mechas frontais
    ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.116)
    to_delete = []
    for v in bm.verts:
        p = v.co.copy()
        p.x *= 0.88
        p.y *= 1.00
        p.z *= 1.16

        # Mantem apenas topo, laterais superiores e nuca
        if p.z < 0.028 and p.y < -0.01:
            to_delete.append(v)
            continue
        if p.z < -0.055:
            to_delete.append(v)
            continue

        # Leve textura de volume desalinhado
        ripple = 0.006 * math.sin(p.x * 45.0) * math.cos(p.y * 38.0)
        p += p.normalized() * (0.012 + ripple)
        v.co = p + Vector((0.0, -0.005, 1.645))

    if to_delete:
        bmesh.ops.delete(bm, geom=to_delete, context="VERTS")

    # Volume principal + franja lateral estilizada continua (sem pontas soltas)
    strands = [
        (Vector((-0.055, -0.075, 1.725)), Vector((-0.085, -0.095, 1.668)), 0.034),
        (Vector((0.010, -0.085, 1.735)), Vector((-0.032, -0.118, 1.682)), 0.036),
        (Vector((0.055, -0.075, 1.720)), Vector((0.085, -0.095, 1.668)), 0.032),
    ]
    fwd = Vector((0.0, 0.0, 1.0))
    for p0, p1, r in strands:
        mid = (p0 + p1) * 0.5 + Vector((0.0, -0.012, 0.012))
        add_limb_chain(
            bm,
            [
                (p0, r, r * 0.72, fwd),
                (mid, r * 0.88, r * 0.60, fwd),
                (p1, r * 0.42, r * 0.28, fwd),
            ],
            segments=10,
            cap_start=True,
            cap_end=True,
        )

    return finalize_bmesh_to_object(bm, "HeroM_00_BaseHair", mat_hair, subsurf_levels=1, auto_smooth_deg=45.0)


def setup_studio_and_render():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.6
    scene.eevee.use_bloom = True
    scene.eevee.bloom_intensity = 0.05
    scene.eevee.taa_render_samples = 48

    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    # Fundo escuro de estudio
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*srgb_to_linear((0.045, 0.052, 0.068)), 1.0)
        bg.inputs["Strength"].default_value = 0.7

    # Pedestal sutil de estudio
    ped_bm = bmesh.new()
    bmesh.ops.create_cone(ped_bm, cap_ends=True, cap_tris=False, segments=48, radius1=0.72, radius2=0.68, depth=0.04)
    for v in ped_bm.verts:
        v.co.z -= 0.02
    ped_mat = create_clay_material("Mat_StudioPedestal", tone=(0.16, 0.18, 0.22), roughness=0.6)
    finalize_bmesh_to_object(ped_bm, "Studio_Pedestal", ped_mat, subsurf_levels=0, auto_smooth_deg=35.0)

    # Iluminacao 3 pontos
    def add_area_light(name, loc, target, energy, size, color=(1.0, 1.0, 1.0)):
        ldata = bpy.data.lights.new(name=name, type="AREA")
        ldata.energy = energy
        ldata.size = size
        ldata.color = color
        lobj = bpy.data.objects.new(name, ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = loc
        direction = Vector(target) - Vector(loc)
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    add_area_light("KeyLight", (-2.2, -2.6, 2.5), (0.0, 0.0, 0.95), 180.0, 1.8, (1.0, 0.96, 0.92))
    add_area_light("FillLight", (2.4, -1.8, 1.6), (0.0, 0.0, 0.95), 65.0, 2.5, (0.78, 0.88, 1.0))
    add_area_light("RimLight", (0.5, 2.6, 2.3), (0.0, 0.0, 1.05), 140.0, 1.4, (0.55, 0.85, 1.0))

    # Camera 3/4 frontal (enquadrando o corpo inteiro de Z=0 a Z=1.82 com folga)
    cam_data = bpy.data.cameras.new("StudioCam")
    cam_data.lens = 42.0
    cam_obj = bpy.data.objects.new("StudioCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_obj.location = Vector((-1.95, -3.55, 1.15))
    cam_dir = Vector((0.0, 0.0, 0.90)) - cam_obj.location
    cam_obj.rotation_euler = cam_dir.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    scene.render.filepath = RENDER_PATH
    bpy.ops.render.render(write_still=True)

    # Copia para pasta de artefatos para visualizacao direta
    if os.path.exists(RENDER_PATH):
        import shutil
        shutil.copy2(RENDER_PATH, ARTIFACT_RENDER_PATH)


def main():
    reset_scene()
    mat_clay_skin = create_clay_material("Mat_Clay_Body", tone=(0.74, 0.71, 0.68), roughness=0.44)
    mat_clay_hair = create_clay_material("Mat_Clay_Hair", tone=(0.38, 0.36, 0.35), roughness=0.60)

    build_base_body(mat_clay_skin)
    build_base_head(mat_clay_skin)
    build_base_hair(mat_clay_hair)
    setup_studio_and_render()
    print("ETAPA 1 CONCLUIDA:", BLEND_PATH, RENDER_PATH)


if __name__ == "__main__":
    main()
