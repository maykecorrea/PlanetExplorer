import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix, Euler

SOURCE_BLEND = r"d:\Planet Discover\BlenderSource\Characters\Hero_Male_Deity_AAA.blend"
TEX_DIR = r"d:\Planet Discover\FlowAssets\HeroTextures\download2"
OUT_BLEND = r"d:\Planet Discover\BlenderSource\Characters\Void_Knight_AAA.blend"
OUT_CHAR_FBX = r"d:\Planet Discover\Game\Assets\Resources\Models\Characters\Void_Knight_AAA.fbx"
OUT_SWORD_FBX = r"d:\Planet Discover\Game\Assets\Resources\Models\Weapons\void_greatsword.fbx"
OUT_RENDER = r"d:\Planet Discover\BlenderSource\Renders\void_knight_aaa_v7_sheet.png"

for p in (OUT_BLEND, OUT_CHAR_FBX, OUT_SWORD_FBX, OUT_RENDER):
    os.makedirs(os.path.dirname(p), exist_ok=True)


def make_textured_pbr(name, tex_filename, tint=(1, 1, 1), metallic=0.88, roughness=0.26, bump_strength=0.16,
                      emission_tint=None, emission_strength=0.0, scale=4.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness

    tex_path = os.path.join(TEX_DIR, tex_filename)
    if os.path.exists(tex_path):
        tc = nodes.new("ShaderNodeTexCoord")
        mp = nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (scale, scale, scale)
        links.new(tc.outputs["Object"], mp.inputs["Vector"])

        img_node = nodes.new("ShaderNodeTexImage")
        img_node.image = bpy.data.images.load(tex_path, check_existing=True)
        img_node.projection = 'BOX'
        img_node.projection_blend = 0.25
        links.new(mp.outputs["Vector"], img_node.inputs["Vector"])

        mix = nodes.new("ShaderNodeMixRGB")
        mix.blend_type = 'MULTIPLY'
        mix.inputs["Fac"].default_value = 1.0
        mix.inputs["Color2"].default_value = (*tint, 1.0)
        links.new(img_node.outputs["Color"], mix.inputs["Color1"])
        links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])

        if bump_strength > 0:
            bump = nodes.new("ShaderNodeBump")
            bump.inputs["Strength"].default_value = bump_strength
            bump.inputs["Distance"].default_value = 0.006
            links.new(img_node.outputs["Color"], bump.inputs["Height"])
            links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

        if emission_strength > 0:
            em_mix = nodes.new("ShaderNodeMixRGB")
            em_mix.blend_type = 'MULTIPLY'
            em_mix.inputs["Fac"].default_value = 1.0
            em_mix.inputs["Color2"].default_value = (*(emission_tint or tint), 1.0)
            links.new(img_node.outputs["Color"], em_mix.inputs["Color1"])
            links.new(em_mix.outputs["Color"], bsdf.inputs["Emission"])
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    else:
        bsdf.inputs["Base Color"].default_value = (*tint, 1.0)
        if emission_strength > 0:
            bsdf.inputs["Emission"].default_value = (*(emission_tint or tint), 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def get_bone_world_pos(arm, bone_name):
    pb = arm.pose.bones.get(bone_name)
    if not pb:
        return Vector((0, 0, 0)), Vector((0, 0, 0.1))
    return arm.matrix_world @ pb.head, arm.matrix_world @ pb.tail


def set_smooth(obj, angle_deg=38):
    if obj.type != 'MESH':
        return
    for poly in obj.data.polygons:
        poly.use_smooth = True
    obj.data.use_auto_smooth = True
    obj.data.auto_smooth_angle = math.radians(angle_deg)


def bind_to_bone(obj, arm, bone_name):
    vg = obj.vertex_groups.new(name=bone_name)
    vg.add([v.index for v in obj.data.vertices], 1.0, 'REPLACE')
    mod = obj.modifiers.new("Armature", 'ARMATURE')
    mod.object = arm
    obj.parent = arm
    obj.matrix_parent_inverse = arm.matrix_world.inverted()


def make_obj_from_bmesh(name, bm, mat_list):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for m in mat_list:
        obj.data.materials.append(m)
    set_smooth(obj)
    return obj


def build_curved_shell_plate(name, eval_point_fn, u_steps, v_steps, mat_main, mat_trim,
                             thickness=0.010, rim_width=0.006, subdiv=1):
    """
    Cria uma placa de armadura 3D organicamente curvada (eval_point_fn(u,v) -> Vector, u in [-1,1], v in [0,1])
    com borda prata-titânio perfeitamente integrada no próprio contorno (mat index 1 nas faces de borda)!
    """
    bm = bmesh.new()
    grid = []
    for iv in range(v_steps + 1):
        v = iv / v_steps
        row = []
        for iu in range(u_steps + 1):
            u = -1.0 + 2.0 * (iu / u_steps)
            row.append(bm.verts.new(eval_point_fn(u, v)))
        grid.append(row)

    for iv in range(v_steps):
        for iu in range(u_steps):
            f = bm.faces.new((grid[iv][iu], grid[iv][iu + 1], grid[iv + 1][iu + 1], grid[iv + 1][iu]))
            # Border faces get silver trim material (slot 1), inner faces get obsidian armor (slot 0)
            is_border = (iv == 0 or iv == v_steps - 1 or iu == 0 or iu == u_steps - 1)
            f.material_index = 1 if is_border else 0

    obj = make_obj_from_bmesh(name, bm, [mat_main, mat_trim])

    if thickness > 0:
        sol = obj.modifiers.new("Solidify", 'SOLIDIFY')
        sol.thickness = thickness
        sol.offset = 1.0
        sol.material_offset_rim = 1

    if subdiv > 0:
        sub = obj.modifiers.new("Subsurf", 'SUBSURF')
        sub.levels = subdiv
        sub.render_levels = subdiv

    if rim_width > 0:
        bev = obj.modifiers.new("Bevel", 'BEVEL')
        bev.width = rim_width
        bev.segments = 2
        bev.limit_method = 'ANGLE'

    return obj


def build_curved_energy_strip(name, eval_point_fn, steps, width, mat_crimson):
    """Cria um filete fino de energia carmesim curvado acompanhando exatamente uma superfície da armadura."""
    bm = bmesh.new()
    rows = []
    for i in range(steps + 1):
        t = i / steps
        p, nrm, tang = eval_point_fn(t)
        side = nrm.cross(tang).normalized()
        # Taper ends nicely into sharp points
        w = width * math.sin(math.pi * t) ** 0.55
        w = max(w, width * 0.12)
        v_l = bm.verts.new(p - side * w + nrm * 0.002)
        v_c = bm.verts.new(p + nrm * 0.006)
        v_r = bm.verts.new(p + side * w + nrm * 0.002)
        rows.append((v_l, v_c, v_r))

    for i in range(steps):
        a0, a1, a2 = rows[i]
        b0, b1, b2 = rows[i + 1]
        bm.faces.new((a0, a1, b1, b0))
        bm.faces.new((a1, a2, b2, b1))

    obj = make_obj_from_bmesh(name, bm, [mat_crimson])
    return obj


# ==============================================================================
# 0. ESCULTURA ATLÉTICA DO CORPO BASE (CH05) — V-TAPER ESGUIO (SEM BARRIGA!)
# ==============================================================================
def sculpt_athletic_body(base_mesh):
    """
    Re-esculpe os vértices do undersuit Ch05 preservando 100% os Vertex Groups Mixamo:
    - Enxuga cintura e barriga (Z=0.98..1.35) em V atlético seco
    - Compacta quadril/glúteo (Z=0.85..1.05) e coxas (Z=0.50..0.90)
    - Evita qualquer vazamento da barriga através dos chevrons abdominais
    """
    mw = base_mesh.matrix_world
    mwi = mw.inverted()
    for v in base_mesh.data.vertices:
        w = mw @ v.co
        # Only sculpt torso/pelvis/legs (exclude arms where |x| > 0.25 and z > 1.25)
        if abs(w.x) > 0.26 and w.z > 1.25:
            continue

        # 1) Waist & Belly Slimming (peak at Z = 1.12, smooth Gaussian falloff)
        if 0.90 <= w.z <= 1.42:
            t_waist = math.exp(-((w.z - 1.12) / 0.17) ** 2)
            w.x *= (1.0 - 0.22 * t_waist)
            # Pull belly inward strongly on front (-Y) and slightly on back (+Y)
            if w.y < 0:
                w.y *= (1.0 - 0.30 * t_waist)
            else:
                w.y *= (1.0 - 0.14 * t_waist)

        # 2) Hips / Pelvis slimming (peak at Z = 0.94)
        if 0.78 <= w.z <= 1.08:
            t_hip = math.exp(-((w.z - 0.94) / 0.13) ** 2)
            w.x *= (1.0 - 0.14 * t_hip)
            w.y *= (1.0 - 0.18 * t_hip)

        # 3) Thigh slimming around each leg centerline (Z = 0.48..0.88)
        if 0.48 <= w.z <= 0.88 and abs(w.x) > 0.02:
            t_thigh = math.sin(max(0.0, min(1.0, (w.z - 0.48) / 0.40)) * math.pi)
            cx = 0.128 if w.x > 0 else -0.128
            w.x = cx + (w.x - cx) * (1.0 - 0.13 * t_thigh)
            w.y *= (1.0 - 0.13 * t_thigh)

        # 4) Slightly sleeker upper chest depth so armor sits tight & heroic
        if 1.32 <= w.z <= 1.56:
            t_ch = math.exp(-((w.z - 1.44) / 0.11) ** 2)
            w.y *= (1.0 - 0.10 * t_ch)

        v.co = mwi @ w
    base_mesh.data.update()


# ==============================================================================
# 1. ELMO GÓTICO ESCULPIDO EM BMESH (PROPORÇÃO 8 CABEÇAS — ENXUTO E AFIADO)
# ==============================================================================
def build_gothic_helmet(head_h, arm, mat_obsidian, mat_silver, mat_crimson):
    c = head_h + Vector((0, -0.012, 0.124))
    parts = []

    # Sleeker, sharper gothic knight helmet shell (scaled -10% for tall heroic 8-head proportion!)
    def helm_pt(u, v):
        ang = u * math.pi
        z_norm = -1.0 + 2.0 * v
        lat = math.asin(max(-0.99, min(0.99, z_norm)))
        r_lat = math.cos(lat)

        rx = 0.095 * r_lat
        ry = 0.112 * r_lat
        rz = 0.134 * z_norm

        frontness = max(0.0, math.cos(ang))
        if math.cos(ang) < 0:
            ry *= 0.93

        if z_norm < 0.18:
            jaw_t = max(0.0, (0.18 - z_norm) / 1.18)
            rx *= (1.0 - 0.36 * jaw_t * (0.45 + 0.55 * frontness))
            ry += 0.032 * frontness * jaw_t
            rz -= 0.035 * (frontness ** 2) * jaw_t

        keel = (frontness ** 5) * 0.022 * (1.0 - abs(z_norm) * 0.45)
        crest = (max(0.0, z_norm) ** 2) * (1.0 - min(1.0, abs(math.sin(ang)) * 3.8)) * 0.024

        x = math.sin(ang) * rx
        y = -(math.cos(ang) * ry + keel)
        z = rz + crest
        return c + Vector((x, y, z))

    helm = build_curved_shell_plate("VK_Helm_Shell", helm_pt, 28, 18, mat_obsidian, mat_silver,
                                    thickness=0.007, rim_width=0.002, subdiv=1)
    parts.append(helm)

    def brow_pt(u, v):
        ang = u * math.radians(48)
        z_v = 0.044 - 0.042 * (1.0 - abs(u)) + 0.030 * v * (1.0 - 0.35 * abs(u))
        r_x = 0.100
        r_y = 0.124 + 0.016 * (1.0 - abs(u))
        return c + Vector((math.sin(ang) * r_x, -math.cos(ang) * r_y, z_v))
    parts.append(build_curved_shell_plate("VK_Helm_SilverBrow", brow_pt, 10, 4, mat_silver, mat_silver,
                                          thickness=0.005, rim_width=0.0015, subdiv=1))

    def visor_eye(side_sign):
        def fn(t):
            u = side_sign * (0.045 + 0.23 * t)
            v = 0.48 + 0.070 * t
            p = helm_pt(u, v) + Vector((0, -0.010, 0))
            nrm = Vector((math.sin(u * math.pi), -math.cos(u * math.pi), 0.1)).normalized()
            tang = Vector((side_sign, 0.2, 0.22)).normalized()
            return p, nrm, tang
        return build_curved_energy_strip(f"VK_Helm_Eye_{'L' if side_sign > 0 else 'R'}", fn, 10, 0.0055, mat_crimson)

    parts.append(visor_eye(1.0))
    parts.append(visor_eye(-1.0))

    def center_slit(t):
        v = 0.18 + 0.28 * t
        p = helm_pt(0.0, v) + Vector((0, -0.011, 0))
        return p, Vector((0, -1, 0)), Vector((0, 0, 1))
    parts.append(build_curved_energy_strip("VK_Helm_CenterSlit", center_slit, 10, 0.0045, mat_crimson))

    def crest_pt(u, v):
        theta = math.radians(-18) + v * math.radians(170)
        r_base = 0.120
        h_fin = 0.024 * math.sin(v * math.pi) ** 0.7
        w = 0.010 * (1.0 - abs(u) * 0.2)
        radial = r_base + h_fin * (1.0 - abs(u))
        x = u * w
        y = -math.cos(theta) * radial
        z = math.sin(theta) * radial + 0.008
        return c + Vector((x, y, z))
    parts.append(build_curved_shell_plate("VK_Helm_CrestFin", crest_pt, 4, 16, mat_silver, mat_silver,
                                          thickness=0.003, rim_width=0.001, subdiv=1))

    for side, sign in [("L", 1.0), ("R", -1.0)]:
        def wing_pt(u, v):
            x = sign * (0.089 + 0.016 * (v ** 1.2) + 0.005 * u)
            y = -0.042 + 0.168 * v
            z = 0.008 + 0.106 * (v ** 1.15) + 0.032 * u * (1.0 - 0.78 * v)
            return c + Vector((x, y, z))
        parts.append(build_curved_shell_plate(f"VK_Helm_Wing_{side}", wing_pt, 6, 10, mat_obsidian, mat_silver,
                                              thickness=0.006, rim_width=0.002, subdiv=1))

    for p in parts:
        bind_to_bone(p, arm, "mixamorig:Head")


# ==============================================================================
# 2. PEITORAL V-TAPER ATLÉTICO + 5 CHEVRONS DE CINTURA FINA + ESPINHA DORSAL
# ==============================================================================
def build_torso_armor(arm, sp_h, sp1_h, sp2_h, sp2_t, neck_t, mat_obsidian, mat_silver, mat_crimson):
    chest_z0 = sp1_h.z + 0.055
    chest_z1 = sp2_t.z - 0.005
    chest_parts = []

    # Pronounced heroic V-taper: lean narrow waist (rx=0.132, ry=0.106) flaring to broad upper chest (rx=0.208)
    def chest_pt(u, v):
        ang = u * math.radians(116)
        front = max(0.0, math.cos(ang))
        z_bot = chest_z0 - 0.072 * (front ** 1.8)
        z_top = chest_z1 - 0.055 * (front ** 3.2) + 0.014 * (math.sin(abs(ang)) ** 2)
        z = z_bot + (z_top - z_bot) * v

        rx = 0.132 + 0.076 * (v ** 0.72)
        ry = 0.104 + 0.036 * math.sin(v * math.pi * 0.85)
        pec_swell = 0.018 * math.sin(min(1.0, abs(u) * 2.2) * math.pi) * math.sin(v * math.pi) * front
        keel = 0.015 * (front ** 6) * (0.4 + 0.6 * v)

        x = math.sin(ang) * rx
        y = -(math.cos(ang) * (ry + pec_swell + keel)) + 0.004
        return Vector((x, y, z))

    chest_parts.append(build_curved_shell_plate("VK_Chest_Cuirass", chest_pt, 22, 12, mat_obsidian, mat_silver,
                                                thickness=0.010, rim_width=0.003, subdiv=1))

    # Central gothic sternum V-emblem plate linking collar down to abs
    def sternum_pt(u, v):
        z = (chest_z0 - 0.085) + 0.255 * v
        w = 0.010 + 0.042 * (v ** 0.85)
        x = u * w
        y = -0.132 - 0.018 * math.sin(v * math.pi) + 0.007 * abs(u)
        return Vector((x, y, z))
    chest_parts.append(build_curved_shell_plate("VK_Chest_SternumV", sternum_pt, 6, 10, mat_obsidian, mat_silver,
                                                thickness=0.008, rim_width=0.002, subdiv=1))

    for side, sign in [("L", 1.0), ("R", -1.0)]:
        def pec_vein(t):
            u = sign * (0.14 + 0.36 * t)
            v = 0.38 + 0.30 * math.sin(t * math.pi * 0.85)
            p = chest_pt(u, v)
            ang = u * math.radians(116)
            nrm = Vector((math.sin(ang), -math.cos(ang), 0.1)).normalized()
            tang = Vector((sign, 0.25, 0.35)).normalized()
            return p + nrm * 0.010, nrm, tang
        chest_parts.append(build_curved_energy_strip(f"VK_Chest_Vein_{side}", pec_vein, 12, 0.0055, mat_crimson))

    def collar_pt(u, v):
        ang = u * math.pi
        r = 0.088 - 0.008 * v
        z = sp2_t.z - 0.015 + 0.050 * v - 0.020 * max(0.0, math.cos(ang))
        return Vector((math.sin(ang) * r, -math.cos(ang) * r + 0.012, z))
    chest_parts.append(build_curved_shell_plate("VK_Collar_Gorget", collar_pt, 20, 4, mat_obsidian, mat_silver,
                                                thickness=0.007, rim_width=0.002, subdiv=1))

    # Full Gothic Back Armor: Upper Scapula Plate + Lower Lumbar V-Plates + 8 Articulated Spine Chevrons
    def back_plate_pt(u, v):
        ang = u * math.radians(82)
        z_bot = (chest_z0 - 0.02) - 0.055 * (math.cos(ang) ** 2)
        z_top = chest_z1 - 0.015
        z = z_bot + (z_top - z_bot) * v
        rx = 0.145 + 0.068 * (v ** 0.8)
        ry = 0.132 + 0.024 * math.sin(v * math.pi * 0.9)
        return Vector((math.sin(ang) * rx, math.cos(ang) * ry + 0.008, z))
    chest_parts.append(build_curved_shell_plate("VK_Back_UpperPlate", back_plate_pt, 18, 12, mat_obsidian, mat_silver,
                                                thickness=0.010, rim_width=0.003, subdiv=1))

    # Scapula crimson accents (left & right shoulder blades)
    for side, sign in [("L", 1.0), ("R", -1.0)]:
        def scap_vein(t):
            u = sign * (0.20 + 0.42 * t)
            v = 0.35 + 0.42 * t
            p = back_plate_pt(u, v)
            ang = u * math.radians(82)
            nrm = Vector((math.sin(ang), math.cos(ang), 0.08)).normalized()
            tang = Vector((sign, -0.2, 0.5)).normalized()
            return p + nrm * 0.010, nrm, tang
        chest_parts.append(build_curved_energy_strip(f"VK_Back_ScapVein_{side}", scap_vein, 10, 0.005, mat_crimson))

    # 8 Articulated Spine Chevrons running all the way from neck down to tailbone/belt!
    for i in range(8):
        z_base = sp2_t.z - 0.045 - i * 0.062
        w_ang = math.radians(34 - i * 1.8)
        def spine_seg(u, v, zb=z_base, wa=w_ang):
            ang = u * wa
            z_dip = -0.032 * (1.0 - abs(u))
            z = zb + z_dip + v * 0.048
            # Follow curved back contour smoothly from upper back to lumbar waist
            r_y = 0.144 - 0.012 * abs(u) + 0.012 * (1.0 - v)
            return Vector((math.sin(ang) * 0.145, math.cos(ang) * r_y + 0.008, z))
        seg = build_curved_shell_plate(f"VK_Back_Spine_{i}", spine_seg, 8, 4,
                                       mat_obsidian, mat_silver, thickness=0.009, rim_width=0.002, subdiv=1)
        if i < 5:
            chest_parts.append(seg)
        else:
            bind_to_bone(seg, arm, "mixamorig:Spine1")

    def back_vein(t):
        z = sp_h.z + 0.01 + t * 0.36
        p = Vector((0, 0.152, z))
        return p, Vector((0, 1, 0)), Vector((0, 0, 1))
    chest_parts.append(build_curved_energy_strip("VK_Back_CrimsonLine", back_vein, 14, 0.0055, mat_crimson))

    for p in chest_parts:
        bind_to_bone(p, arm, "mixamorig:Spine2")

    # Lower Back / Lumbar Wrap-Around Gothic Plates (covering lower back & rear waist seamlessly!)
    lumbar_parts = []
    def lumbar_pt(u, v):
        ang = u * math.radians(86)
        z_bot = (sp_h.z - 0.08) - 0.045 * (math.cos(ang) ** 2)
        z_top = chest_z0 + 0.02
        z = z_bot + (z_top - z_bot) * v
        waist_pinch = 1.0 - 0.08 * math.sin(v * math.pi)
        rx = (0.150 + 0.012 * v) * waist_pinch
        ry = (0.132 + 0.008 * v) * waist_pinch
        return Vector((math.sin(ang) * rx, math.cos(ang) * ry + 0.008, z))
    lumbar_parts.append(build_curved_shell_plate("VK_Back_LumbarPlate", lumbar_pt, 18, 10, mat_obsidian, mat_silver,
                                                 thickness=0.009, rim_width=0.0025, subdiv=1))
    for p in lumbar_parts:
        bind_to_bone(p, arm, "mixamorig:Spine1")

    # 5 Lean Sculpted V-Chevron Abdominal Plates (narrow athletic waist, ZERO belly bulge!)
    ab_parts = []
    for i in range(5):
        z_row = (chest_z0 - 0.03) - i * 0.056
        # Taper cleanly to narrowest waist at row 3, then flare subtly at belt
        waist_curve = 1.0 - 0.10 * math.sin((i / 4.0) * math.pi)
        rx_row = 0.138 * waist_curve
        ry_row = 0.118 * waist_curve
        def ab_pt(u, v, zr=z_row, rxr=rx_row, ryr=ry_row):
            ang = u * math.radians(82)
            v_dip = -0.046 * (max(0.0, math.cos(ang * 1.1)) ** 2)
            z = zr + v_dip + v * 0.056
            x = math.sin(ang) * rxr
            y = -(math.cos(ang) * (ryr + 0.008 * (1.0 - v))) - 0.004
            return Vector((x, y, z))
        ab_parts.append(build_curved_shell_plate(f"VK_Abs_Chevron_{i}", ab_pt, 14, 4,
                                                 mat_obsidian, mat_silver, thickness=0.008, rim_width=0.002, subdiv=1))
    for side, sign in [("L", 1.0), ("R", -1.0)]:
        def ab_vein(t):
            z = sp_h.z - 0.02 + t * 0.24
            ang = sign * math.radians(46)
            p = Vector((math.sin(ang) * 0.138, -math.cos(ang) * 0.118, z))
            nrm = Vector((math.sin(ang), -math.cos(ang), 0)).normalized()
            return p + nrm * 0.006, nrm, Vector((0, 0, 1))
        ab_parts.append(build_curved_energy_strip(f"VK_Abs_Vein_{side}", ab_vein, 10, 0.0045, mat_crimson))

    for p in ab_parts:
        bind_to_bone(p, arm, "mixamorig:Spine1")


# ==============================================================================
# 3. OMBREIRAS CURVADAS EM DUPLA CAMADA COM PONTA GÓTICA ELEVADA NO COLARINHO
# ==============================================================================
def build_pauldrons(arm, l_sh_t, r_sh_t, l_arm_h, r_arm_h, l_arm_t, r_arm_t, mat_obsidian, mat_silver, mat_crimson):
    for side, sign, sh_t, arm_h, arm_t, bone_name in [
        ("L", 1.0, l_sh_t, l_arm_h, l_arm_t, "mixamorig:LeftArm"),
        ("R", -1.0, r_sh_t, r_arm_h, r_arm_t, "mixamorig:RightArm"),
    ]:
        arm_dir = (arm_t - arm_h).normalized()
        center = arm_h + Vector((0, 0, -0.015))
        parts = []

        # Layer 1: Upper domed gothic pauldron with raised inner gothic collar wing
        def p_upper(u, v):
            ang = u * math.radians(78)
            reach = -0.042 + 0.225 * v
            r_arch = 0.092 + 0.036 * math.sin(v * math.pi * 0.78)
            # Inner gothic peak near collar (v~0) + sleek outer flare (v~1)
            inner_peak = 0.042 * ((1.0 - v) ** 3) * (1.0 - abs(u))
            outer_flare = 0.016 * (v ** 2) * (1.0 - abs(u))
            p_axis = center + arm_dir * reach
            x_off = -sign * 0.016 * (1.0 - v)
            y_off = math.sin(ang) * r_arch * (1.0 - 0.16 * v)
            z_off = math.cos(ang) * r_arch + inner_peak + outer_flare + 0.010 * (1.0 - v)
            return p_axis + Vector((x_off, y_off, z_off))

        parts.append(build_curved_shell_plate(f"VK_Pauldron_Upper_{side}", p_upper, 14, 10,
                                              mat_obsidian, mat_silver, thickness=0.010, rim_width=0.0025, subdiv=1))

        # Layer 2: Lower tiered deltoid guard
        def p_lower(u, v):
            ang = u * math.radians(74)
            reach = 0.085 + 0.155 * v
            r_arch = 0.080 - 0.010 * v
            p_axis = center + arm_dir * reach
            return p_axis + Vector((0, math.sin(ang) * r_arch, math.cos(ang) * r_arch))

        parts.append(build_curved_shell_plate(f"VK_Pauldron_Lower_{side}", p_lower, 12, 8,
                                              mat_obsidian, mat_silver, thickness=0.008, rim_width=0.002, subdiv=1))

        def p_vein(t):
            u = -0.55 + 1.10 * t
            v = 0.45 + 0.15 * math.cos(u * math.pi)
            p = p_upper(u, v)
            ang = u * math.radians(78)
            nrm = Vector((0, math.sin(ang), math.cos(ang))).normalized()
            tang = Vector((0, math.cos(ang), -math.sin(ang))).normalized()
            return p + nrm * 0.011, nrm, tang
        parts.append(build_curved_energy_strip(f"VK_Pauldron_Vein_{side}", p_vein, 12, 0.0055, mat_crimson))

        for p in parts:
            bind_to_bone(p, arm, bone_name)


# ==============================================================================
# 4. BRAÇADEIRAS, MANOPLAS, TASSETS CURVADOS, PERNAS, JOELHEIRAS E BOTAS
# ==============================================================================
def build_limbs_and_tassets(arm, base_mesh, hips_h, l_fa_h, l_fa_t, r_fa_h, r_fa_t, l_hand_h, l_hand_t, r_hand_h, r_hand_t,
                            l_ul_h, l_ul_t, r_ul_h, r_ul_t, l_lg_h, l_lg_t, r_lg_h, r_lg_t, l_ft_h, r_ft_h,
                            mat_obsidian, mat_silver, mat_crimson):
    # Pre-sample world vertices of sculpted Ch05 for millimeter-accurate thigh & foot fitting
    mw = base_mesh.matrix_world
    ch_verts = [mw @ v.co for v in base_mesh.data.vertices]
    # A) Vambraces & Armored Gauntlets
    for side, sign, fa_h, fa_t, hand_h, hand_t, bone_fa, bone_hand in [
        ("L", 1.0, l_fa_h, l_fa_t, l_hand_h, l_hand_t, "mixamorig:LeftForeArm", "mixamorig:LeftHand"),
        ("R", -1.0, r_fa_h, r_fa_t, r_hand_h, r_hand_t, "mixamorig:RightForeArm", "mixamorig:RightHand"),
    ]:
        axis = (fa_t - fa_h).normalized()
        length = (fa_t - fa_h).length
        # Curved vambrace wrapping 280 degrees around forearm with elbow wing flare
        def vam_pt(u, v):
            ang = u * math.radians(150)
            p_ax = fa_h + axis * (length * (0.04 + 0.92 * v))
            r = (0.056 - 0.012 * v) + 0.010 * (1.0 - v) * max(0.0, math.cos(ang))
            return p_ax + Vector((0, math.sin(ang) * r, math.cos(ang) * r))
        vam = build_curved_shell_plate(f"VK_Vambrace_{side}", vam_pt, 16, 10, mat_obsidian, mat_silver,
                                       thickness=0.007, rim_width=0.002, subdiv=1)
        bind_to_bone(vam, arm, bone_fa)

        def vam_vein(t):
            p = vam_pt(0.0, 0.15 + 0.70 * t)
            return p + Vector((0, 0, 0.008)), Vector((0, 0, 1)), axis
        bind_to_bone(build_curved_energy_strip(f"VK_Vambrace_Vein_{side}", vam_vein, 10, 0.005, mat_crimson), arm, bone_fa)

        # Back-of-hand gauntlet armor plate
        h_axis = (hand_t - hand_h).normalized()
        h_len = max((hand_t - hand_h).length, 0.08)
        def gaunt_pt(u, v):
            ang = u * math.radians(82)
            p_ax = hand_h + h_axis * (h_len * (0.05 + 0.95 * v))
            r = 0.044 - 0.006 * v
            return p_ax + Vector((0, math.sin(ang) * r, math.cos(ang) * r))
        bind_to_bone(build_curved_shell_plate(f"VK_Gauntlet_{side}", gaunt_pt, 10, 6, mat_obsidian, mat_silver,
                                              thickness=0.006, rim_width=0.0015, subdiv=1), arm, bone_hand)

    # B) Full Pelvis Armor: Front V-Codpiece/Fauld + Rear V-Pelvis Guard + Armored Belt + Side Tassets
    # Front Pelvis V-Guard (closes the grey pelvis gap seamlessly between abs and thighs!)
    def pelvis_front_pt(u, v):
        # v=0 bottom tip between thighs -> v=1 top waist belt line
        z = (hips_h.z - 0.145) + 0.195 * v
        # Narrow armored point at bottom (u*0.045) widening to full hip width at top (u*0.165)
        ang_span = math.radians(22 + 52 * (v ** 0.85))
        ang = u * ang_span
        rx = 0.088 + 0.082 * (v ** 0.85)
        ry = 0.118 + 0.022 * math.sin(v * math.pi * 0.8)
        keel = 0.012 * (1.0 - abs(u)) * (0.4 + 0.6 * (1.0 - v))
        return Vector((math.sin(ang) * rx, -(math.cos(ang) * (ry + keel)) - 0.008, z))
    bind_to_bone(build_curved_shell_plate("VK_PelvisFrontGuard", pelvis_front_pt, 12, 10, mat_obsidian, mat_silver,
                                          thickness=0.009, rim_width=0.0025, subdiv=1), arm, "mixamorig:Hips")

    # Rear Pelvis V-Guard (covers upper glutes/sacrum cleanly below lumbar armor)
    def pelvis_rear_pt(u, v):
        z = (hips_h.z - 0.105) + 0.155 * v
        ang_span = math.radians(38 + 46 * (v ** 0.8))
        ang = u * ang_span
        rx = 0.135 + 0.032 * v
        ry = 0.132 + 0.014 * (1.0 - v)
        return Vector((math.sin(ang) * rx, math.cos(ang) * ry + 0.006, z))
    bind_to_bone(build_curved_shell_plate("VK_PelvisRearGuard", pelvis_rear_pt, 14, 8, mat_obsidian, mat_silver,
                                          thickness=0.009, rim_width=0.0025, subdiv=1), arm, "mixamorig:Hips")

    # Curved Hip Tassets hugging slim athletic outer thighs cleanly
    for side, sign in [("L", 1.0), ("R", -1.0)]:
        def tasset_pt(u, v):
            z = (hips_h.z + 0.048) - 0.275 * v
            ang_span = math.radians(54) * (1.0 - 0.58 * v)
            ang = u * ang_span
            r_hip = 0.164 + 0.024 * v
            x = sign * (math.cos(ang) * r_hip)
            y = math.sin(ang) * (0.128 - 0.025 * v) - 0.010
            return Vector((x, y, z))
        bind_to_bone(build_curved_shell_plate(f"VK_HipTasset_{side}", tasset_pt, 10, 10, mat_obsidian, mat_silver,
                                              thickness=0.008, rim_width=0.0025, subdiv=1), arm, "mixamorig:Hips")

    # C) Millimeter-Fitted Front+Outer Thigh Plates, Shield Knee Guards + Disc, Curved Greaves & Exact-Fit Boots
    for side, sign, ul_h, ul_t, lg_h, lg_t, ft_h, b_ul, b_lg, b_ft in [
        ("L", 1.0, l_ul_h, l_ul_t, l_lg_h, l_lg_t, l_ft_h, "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot"),
        ("R", -1.0, r_ul_h, r_ul_t, r_lg_h, r_lg_t, r_ft_h, "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot"),
    ]:
        # Sample real sculpted Ch05 thigh bounds at top & bottom of this leg
        def sample_leg_slice(z_val, pad=0.011):
            pts = [p for p in ch_verts if abs(p.z - z_val) < 0.035 and (p.x * sign) > 0.01]
            if not pts:
                return sign * 0.13, -0.02, 0.085, 0.085
            min_x, max_x = min(p.x for p in pts), max(p.x for p in pts)
            min_y, max_y = min(p.y for p in pts), max(p.y for p in pts)
            cx = (min_x + max_x) * 0.5
            cy = (min_y + max_y) * 0.5
            rx = (max_x - min_x) * 0.5 + pad
            ry = (max_y - min_y) * 0.5 + pad
            return cx, cy, rx, ry

        z_th_top = ul_h.z - 0.04
        z_th_bot = ul_t.z + 0.055
        th_samples = [sample_leg_slice(z_th_top + (z_th_bot - z_th_top) * (k / 6.0), pad=0.012) for k in range(7)]

        def eval_thigh_slice(v):
            fv = max(0.0, min(1.0, v)) * 6.0
            i0 = min(5, int(fv))
            frac = fv - i0
            a, b = th_samples[i0], th_samples[i0 + 1]
            return tuple(a[k] + (b[k] - a[k]) * frac for k in range(4))

        # Full Front + Outer + Inner Wrap Thigh Cuirass (220 deg centered directly on front -Y!)
        def thigh_pt(u, v):
            cx, cy, rx, ry = eval_thigh_slice(v)
            ang = u * math.radians(114)
            v_point = -0.036 * (max(0.0, math.cos(ang)) ** 2) * v
            z = z_th_top + (z_th_bot - z_th_top) * v + v_point
            keel = 0.008 * (max(0.0, math.cos(ang)) ** 4)
            x = cx + math.sin(ang) * rx
            y = cy - math.cos(ang) * (ry + keel)
            return Vector((x, y, z))
        bind_to_bone(build_curved_shell_plate(f"VK_ThighPlate_{side}", thigh_pt, 16, 12, mat_obsidian, mat_silver,
                                              thickness=0.008, rim_width=0.002, subdiv=1), arm, b_ul)

        # Articulated Rear Thigh Armor closing the back of each thigh cleanly (no open shell gap!)
        def thigh_rear_pt(u, v):
            cx, cy, rx, ry = eval_thigh_slice(v)
            ang = u * math.radians(82)
            # Stop slightly higher behind knee so knee flexes cleanly
            z = (z_th_top - 0.01) + (z_th_bot - z_th_top + 0.045) * v
            x = cx + math.sin(ang) * (rx * 0.98)
            y = cy + math.cos(ang) * (ry * 0.98)
            return Vector((x, y, z))
        bind_to_bone(build_curved_shell_plate(f"VK_ThighRearPlate_{side}", thigh_rear_pt, 12, 10, mat_obsidian, mat_silver,
                                              thickness=0.007, rim_width=0.002, subdiv=1), arm, b_ul)

        # Diagonal crimson energy veins on front of each thigh (clearly visible from front view!)
        def thigh_vein(t):
            u = sign * (-0.18 + 0.42 * t)
            v = 0.14 + 0.72 * t
            p = thigh_pt(u, v)
            ang = u * math.radians(114)
            nrm = Vector((math.sin(ang), -math.cos(ang), 0.0)).normalized()
            tang = Vector((sign * 0.25, 0.0, -1.0)).normalized()
            return p + nrm * 0.009, nrm, tang
        bind_to_bone(build_curved_energy_strip(f"VK_ThighVein_{side}", thigh_vein, 10, 0.0055, mat_crimson), arm, b_ul)

        # Sculpted Pointed Gothic Knee Guard fitted to real knee front
        kn_cx, kn_cy, kn_rx, kn_ry = sample_leg_slice(lg_h.z, pad=0.012)
        def knee_pt(u, v):
            ang = u * math.radians(72) * math.sin(max(0.08, v) * math.pi) ** 0.4
            z_off = 0.068 - 0.136 * v
            keel = 0.012 * (1.0 - abs(u)) * math.sin(v * math.pi)
            return Vector((kn_cx + math.sin(ang) * kn_rx, kn_cy - (math.cos(ang) * kn_ry + keel), lg_h.z + z_off))
        bind_to_bone(build_curved_shell_plate(f"VK_KneeShield_{side}", knee_pt, 10, 10, mat_obsidian, mat_silver,
                                              thickness=0.008, rim_width=0.0025, subdiv=1), arm, b_lg)

        bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=0.032, depth=0.016,
                                            location=Vector((kn_cx + sign * (kn_rx - 0.004), kn_cy, lg_h.z)),
                                            rotation=(0, math.radians(90), 0))
        disc = bpy.context.active_object
        disc.name = f"VK_KneeDisc_{side}"
        disc.data.materials.append(mat_silver)
        set_smooth(disc)
        bind_to_bone(disc, arm, b_lg)

        # Full 360-Degree Closed Gothic Greave + Calf Armor (NO open flaps from behind!)
        z_sh_top = lg_h.z - 0.055
        z_sh_bot = lg_t.z + 0.010
        sh_samples = [sample_leg_slice(z_sh_top + (z_sh_bot - z_sh_top) * (k / 6.0), pad=0.011) for k in range(7)]

        def eval_shin_slice(v):
            fv = max(0.0, min(1.0, v)) * 6.0
            i0 = min(5, int(fv))
            frac = fv - i0
            a, b = sh_samples[i0], sh_samples[i0 + 1]
            return tuple(a[k] + (b[k] - a[k]) * frac for k in range(4))

        def greave_pt(u, v):
            cx, cy, rx, ry = eval_shin_slice(v)
            z = z_sh_top + (z_sh_bot - z_sh_top) * v
            # Full 360° wrap around shin & calf (u in [-1,1] -> -180° to +180°)
            ang = u * math.pi
            keel = 0.010 * (max(0.0, math.cos(ang)) ** 4)
            return Vector((cx + math.sin(ang) * rx, cy - (math.cos(ang) * (ry + keel)), z))
        bind_to_bone(build_curved_shell_plate(f"VK_Greave_{side}", greave_pt, 24, 12, mat_obsidian, mat_silver,
                                              thickness=0.007, rim_width=0.002, subdiv=1), arm, b_lg)

        def greave_vein(t):
            p = greave_pt(0.0, 0.14 + 0.70 * t)
            return p + Vector((0, -0.009, 0)), Vector((0, -1, 0)), Vector((0, 0, -1))
        bind_to_bone(build_curved_energy_strip(f"VK_GreaveVein_{side}", greave_vein, 10, 0.005, mat_crimson), arm, b_lg)

        # Exact-Fit Armored Sabaton / Boot Shell measured directly from sculpted Ch05 foot vertices!
        foot_pts = [p for p in ch_verts if p.z < (lg_t.z + 0.01) and (p.x * sign) > 0.01]
        if foot_pts:
            y_toe = min(p.y for p in foot_pts)
            y_heel = max(p.y for p in foot_pts)
            z_sole = min(p.z for p in foot_pts)
            # Compute foot centerline X at heel vs toe so the boot follows the EXACT natural foot angle!
            heel_pts = [p for p in foot_pts if p.y > y_heel - 0.06]
            toe_pts = [p for p in foot_pts if p.y < y_toe + 0.06]
            x_heel = sum(p.x for p in heel_pts) / max(1, len(heel_pts))
            x_toe = sum(p.x for p in toe_pts) / max(1, len(toe_pts))
            # Sample half-width and top height along the foot from ankle (v=0) to toe tip (v=1)
            y_start = y_heel - 0.035
            y_end = y_toe - 0.008
            foot_slices = []
            for k in range(7):
                t = k / 6.0
                yk = y_start + (y_end - y_start) * t
                sl = [p for p in foot_pts if abs(p.y - yk) < 0.032]
                if sl:
                    cxk = (min(p.x for p in sl) + max(p.x for p in sl)) * 0.5
                    rxk = (max(p.x for p in sl) - min(p.x for p in sl)) * 0.5 + 0.008
                    ztk = max(p.z for p in sl) + 0.008
                else:
                    cxk = x_heel + (x_toe - x_heel) * t
                    rxk = 0.052 * (1.0 - 0.35 * t)
                    ztk = z_sole + 0.095 * (1.0 - 0.65 * t)
                foot_slices.append((cxk, yk, rxk, ztk))

            def eval_foot(v):
                fv = max(0.0, min(1.0, v)) * 6.0
                i0 = min(5, int(fv))
                frac = fv - i0
                a, b = foot_slices[i0], foot_slices[i0 + 1]
                return tuple(a[k] + (b[k] - a[k]) * frac for k in range(4))

            def boot_pt(u, v):
                cx, y, rx, z_top = eval_foot(v)
                ang = u * math.radians(88)
                # Taper width smoothly into armored toe tip at v -> 1
                rx_eff = rx * (1.0 - 0.35 * (v ** 3))
                z_base = z_sole + 0.014
                h = max(0.018, z_top - z_base)
                x = cx + math.sin(ang) * rx_eff
                z = z_base + math.cos(ang) * h * (1.0 - 0.45 * (v ** 2.5))
                return Vector((x, y, z))

            bind_to_bone(build_curved_shell_plate(f"VK_BootArmor_{side}", boot_pt, 12, 12, mat_obsidian, mat_silver,
                                                  thickness=0.007, rim_width=0.002, subdiv=1), arm, b_ft)

            # Rear Armored Heel Cup closing the back of each boot cleanly
            def heel_pt(u, v):
                ang = u * math.radians(88)
                rx_h = 0.044 + 0.006 * (1.0 - v)
                z = (z_sole + 0.012) + 0.095 * v
                y = (y_heel + 0.008) - (1.0 - math.cos(ang)) * 0.042
                x = x_heel + math.sin(ang) * rx_h
                return Vector((x, y, z))
            bind_to_bone(build_curved_shell_plate(f"VK_HeelArmor_{side}", heel_pt, 10, 6, mat_obsidian, mat_silver,
                                                  thickness=0.007, rim_width=0.002, subdiv=1), arm, b_ft)


# ==============================================================================
# 5. ESPADA LONGA DO VAZIO — FORJA ÚNICA EM BMESH (ZERO LÂMINAS SOBRANDO!)
# ==============================================================================
def build_void_greatsword_v3(mat_obsidian, mat_silver, mat_crimson):
    parts = []

    # A) Single Forged Diamond-Section Greatsword Blade (slot 0 = obsidian core, slot 1 = silver beveled edges!)
    bm = bmesh.new()
    # Profile stations along Z: (z, half_width, inner_ridge_x, thickness_edge, thickness_center)
    stations = [
        (0.20, 0.068, 0.036, 0.003, 0.020),  # ricasso above guard
        (0.28, 0.062, 0.032, 0.002, 0.019),  # slight gothic waist
        (0.42, 0.066, 0.034, 0.002, 0.018),
        (0.75, 0.060, 0.030, 0.002, 0.016),
        (1.06, 0.050, 0.024, 0.0015, 0.013),
        (1.24, 0.024, 0.010, 0.001, 0.008),
    ]
    rings = []
    for z, hw, ir, te, tc in stations:
        # 8-vertex symmetric diamond cross-section (sharp edges at +-hw, bevel ridges at +-ir, center spine at 0)
        pts = [
            Vector((-hw, 0.0, z)),      # 0 left sharp edge
            Vector((-ir, -tc, z)),      # 1 left-front bevel
            Vector((0.0, -tc * 0.72, z)),  # 2 center-front fuller recess
            Vector((ir, -tc, z)),       # 3 right-front bevel
            Vector((hw, 0.0, z)),       # 4 right sharp edge
            Vector((ir, tc, z)),        # 5 right-back bevel
            Vector((0.0, tc * 0.72, z)),   # 6 center-back fuller recess
            Vector((-ir, tc, z)),       # 7 left-back bevel
        ]
        rings.append([bm.verts.new(p) for p in pts])

    # Connect rings — outer bevel faces get Silver edge (slot 1), inner fuller faces get Obsidian (slot 0)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(8):
            jn = (j + 1) % 8
            f = bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
            f.material_index = 1 if j in (0, 3, 4, 7) else 0

    # Single clean forged tip vertex (ZERO extra blades sticking out!)
    tip_v = bm.verts.new(Vector((0.0, 0.0, 1.38)))
    last_r = rings[-1]
    for j in range(8):
        jn = (j + 1) % 8
        f = bm.faces.new((last_r[j], last_r[jn], tip_v))
        f.material_index = 1

    # Cap bottom ricasso
    bm.faces.new(list(reversed(rings[0])))

    blade_obj = make_obj_from_bmesh("VK_Sword_Blade", bm, [mat_obsidian, mat_silver])
    parts.append(blade_obj)

    # B) Tapered Crimson Energy Core nestled cleanly INSIDE the lower fuller (from Z=0.22 to Z=0.88)
    bm_c = bmesh.new()
    core_stations = [
        (0.21, 0.005, 0.012),
        (0.32, 0.016, 0.021),
        (0.55, 0.013, 0.019),
        (0.76, 0.007, 0.015),
        (0.90, 0.001, 0.008),
    ]
    c_rings = []
    for z, w, th in core_stations:
        c_rings.append([
            bm_c.verts.new(Vector((-w, 0, z))),
            bm_c.verts.new(Vector((0, -th, z))),
            bm_c.verts.new(Vector((w, 0, z))),
            bm_c.verts.new(Vector((0, th, z))),
        ])
    for i in range(len(c_rings) - 1):
        for j in range(4):
            jn = (j + 1) % 4
            bm_c.faces.new((c_rings[i][j], c_rings[i][jn], c_rings[i + 1][jn], c_rings[i + 1][j]))
    parts.append(make_obj_from_bmesh("VK_Sword_CrimsonCore", bm_c, [mat_crimson]))

    # C) Sculpted Gothic Crossguard with winged tips & center crimson gem
    def guard_pt(u, v):
        # u in [-1,1] from left wing tip to right wing tip
        # v in [0,1] from lower edge to upper ricasso wrap
        x = u * 0.175
        arch = -0.025 * (abs(u) ** 1.4) + 0.048 * (1.0 - abs(u)) * v
        z = 0.165 + arch + 0.048 * v * (1.0 - 0.65 * abs(u))
        y = 0.0
        return Vector((x, y, z))
    parts.append(build_curved_shell_plate("VK_Sword_Guard", guard_pt, 16, 4, mat_obsidian, mat_silver,
                                          thickness=0.024, rim_width=0.003, subdiv=1))
    # Center guard on Y=0
    parts[-1].location.y -= 0.012

    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.020, location=(0, 0, 0.178))
    gem = bpy.context.active_object
    gem.scale = (0.85, 1.35, 1.25)
    bpy.ops.object.transform_apply(scale=True)
    gem.data.materials.append(mat_crimson)
    set_smooth(gem)
    parts.append(gem)

    # D) Grip & Gothic Diamond Pommel
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=0.018, depth=0.26, location=(0, 0, 0.02))
    grip = bpy.context.active_object
    grip.data.materials.append(mat_obsidian)
    set_smooth(grip)
    parts.append(grip)

    bm_p = bmesh.new()
    bmesh.ops.create_icosphere(bm_p, subdivisions=1, radius=0.036)
    for v in bm_p.verts:
        v.co.z *= 1.65
        v.co.y *= 0.65
        v.co.z -= 0.145
    parts.append(make_obj_from_bmesh("VK_Sword_Pommel", bm_p, [mat_silver]))

    # Join into one clean sword object
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    sword = bpy.context.active_object
    sword.name = "VK_VoidGreatsword"
    set_smooth(sword)
    return sword


# ==============================================================================
# MAIN BUILDER + 3-VIEW TURNAROUND + FULL SWORD RENDER
# ==============================================================================
def build_void_knight_v3():
    bpy.ops.wm.open_mainfile(filepath=SOURCE_BLEND)

    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    base_mesh = bpy.data.objects.get("Ch05")
    if not arm or not base_mesh:
        raise RuntimeError("Armature ou Ch05 não encontrados")

    for obj in list(bpy.data.objects):
        if obj not in (arm, base_mesh):
            bpy.data.objects.remove(obj, do_unlink=True)

    # Calibrated AAA PBR Materials (Rich Obsidian + Cold Titanium Silver + Dark Carbon + Deep Crimson)
    mat_obsidian = make_textured_pbr(
        "VK_ObsidianArmor", "Titanium_metal_sheet_surface_7d4bafd2.jpg",
        tint=(0.18, 0.16, 0.24), metallic=0.90, roughness=0.24, bump_strength=0.14, scale=3.5
    )
    mat_silver = make_textured_pbr(
        "VK_SilverTrim", "Brushed_satin_silver_steel_plate_0f5154d2.jpg",
        tint=(0.72, 0.75, 0.82), metallic=0.95, roughness=0.18, bump_strength=0.12, scale=4.5
    )
    mat_undersuit = make_textured_pbr(
        "VK_Undersuit", "Carbon_fiber_fabric_weave_1c6e4888.jpg",
        tint=(0.10, 0.10, 0.13), metallic=0.22, roughness=0.52, bump_strength=0.24, scale=9.0
    )
    mat_crimson = make_textured_pbr(
        "VK_CrimsonEnergy", "Glowing_neon_filaments_on_stone_a7166adc.jpg",
        tint=(0.95, 0.05, 0.22), metallic=0.05, roughness=0.15, bump_strength=0.08,
        emission_tint=(1.0, 0.04, 0.20), emission_strength=2.4, scale=2.5
    )

    base_mesh.data.materials.clear()
    base_mesh.data.materials.append(mat_undersuit)
    sculpt_athletic_body(base_mesh)
    set_smooth(base_mesh, 45)

    hips_h, _ = get_bone_world_pos(arm, "mixamorig:Hips")
    sp_h, _ = get_bone_world_pos(arm, "mixamorig:Spine")
    sp1_h, _ = get_bone_world_pos(arm, "mixamorig:Spine1")
    sp2_h, sp2_t = get_bone_world_pos(arm, "mixamorig:Spine2")
    _, neck_t = get_bone_world_pos(arm, "mixamorig:Neck")
    head_h, _ = get_bone_world_pos(arm, "mixamorig:Head")

    _, l_sh_t = get_bone_world_pos(arm, "mixamorig:LeftShoulder")
    _, r_sh_t = get_bone_world_pos(arm, "mixamorig:RightShoulder")
    l_arm_h, l_arm_t = get_bone_world_pos(arm, "mixamorig:LeftArm")
    r_arm_h, r_arm_t = get_bone_world_pos(arm, "mixamorig:RightArm")
    l_fa_h, l_fa_t = get_bone_world_pos(arm, "mixamorig:LeftForeArm")
    r_fa_h, r_fa_t = get_bone_world_pos(arm, "mixamorig:RightForeArm")
    l_hand_h, l_hand_t = get_bone_world_pos(arm, "mixamorig:LeftHand")
    r_hand_h, r_hand_t = get_bone_world_pos(arm, "mixamorig:RightHand")

    l_ul_h, l_ul_t = get_bone_world_pos(arm, "mixamorig:LeftUpLeg")
    r_ul_h, r_ul_t = get_bone_world_pos(arm, "mixamorig:RightUpLeg")
    l_lg_h, l_lg_t = get_bone_world_pos(arm, "mixamorig:LeftLeg")
    r_lg_h, r_lg_t = get_bone_world_pos(arm, "mixamorig:RightLeg")
    l_ft_h, _ = get_bone_world_pos(arm, "mixamorig:LeftFoot")
    r_ft_h, _ = get_bone_world_pos(arm, "mixamorig:RightFoot")

    # Build all sculpted anatomical armor assemblies
    build_gothic_helmet(head_h, arm, mat_obsidian, mat_silver, mat_crimson)
    build_torso_armor(arm, sp_h, sp1_h, sp2_h, sp2_t, neck_t, mat_obsidian, mat_silver, mat_crimson)
    build_pauldrons(arm, l_sh_t, r_sh_t, l_arm_h, r_arm_h, l_arm_t, r_arm_t, mat_obsidian, mat_silver, mat_crimson)
    build_limbs_and_tassets(
        arm, base_mesh, hips_h, l_fa_h, l_fa_t, r_fa_h, r_fa_t, l_hand_h, l_hand_t, r_hand_h, r_hand_t,
        l_ul_h, l_ul_t, r_ul_h, r_ul_t, l_lg_h, l_lg_t, r_lg_h, r_lg_t, l_ft_h, r_ft_h,
        mat_obsidian, mat_silver, mat_crimson
    )

    # Save master blend & export character FBX (rigged Mixamo)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(
        filepath=OUT_CHAR_FBX,
        use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='COPY',
        embed_textures=True,
    )

    # Build & export clean single-blade Void Greatsword
    sword = build_void_greatsword_v3(mat_obsidian, mat_silver, mat_crimson)
    bpy.ops.object.select_all(action='DESELECT')
    sword.select_set(True)
    bpy.context.view_layer.objects.active = sword
    bpy.ops.export_scene.fbx(
        filepath=OUT_SWORD_FBX,
        use_selection=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_anim=False,
        path_mode='COPY',
        embed_textures=True,
    )

    # ==========================================================
    # RENDER 3-VIEW TURNAROUND SHEET (FRONT | SIDE | BACK | SWORD)
    # ==========================================================
    # Enable POSE mode, clear any leftover run-pose transforms, then apply clean heroic A-pose
    arm.animation_data_clear()
    arm.data.pose_position = 'POSE'
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    # Auto-detect the local Euler axis that lowers LeftArm downward (-Z)
    pb_l = arm.pose.bones["mixamorig:LeftArm"]
    pb_r = arm.pose.bones["mixamorig:RightArm"]
    pb_l.rotation_mode = 'XYZ'
    pb_r.rotation_mode = 'XYZ'
    best_e = Euler((0, 0, 0), 'XYZ')
    best_z = 999.0
    for cand in [
        Euler((math.radians(42), 0, 0), 'XYZ'),
        Euler((math.radians(-42), 0, 0), 'XYZ'),
        Euler((0, math.radians(42), 0), 'XYZ'),
        Euler((0, math.radians(-42), 0), 'XYZ'),
        Euler((0, 0, math.radians(42)), 'XYZ'),
        Euler((0, 0, math.radians(-42)), 'XYZ'),
    ]:
        pb_l.rotation_euler = cand
        bpy.context.view_layer.update()
        tz = (arm.matrix_world @ pb_l.tail).z
        if tz < best_z:
            best_z = tz
            best_e = cand.copy()
    pb_l.rotation_euler = best_e
    # Mirror for RightArm (try + and - to pick the one that lowers RightArm too)
    best_er = best_e.copy()
    best_zr = 999.0
    for sign in (1.0, -1.0):
        cand_r = Euler((best_e.x * sign, best_e.y * sign, best_e.z * sign), 'XYZ')
        pb_r.rotation_euler = cand_r
        bpy.context.view_layer.update()
        tzr = (arm.matrix_world @ pb_r.tail).z
        if tzr < best_zr:
            best_zr = tzr
            best_er = cand_r.copy()
    pb_r.rotation_euler = best_er
    bpy.context.view_layer.update()

    # Create evaluated static copies for side & back views in the turnaround sheet
    dg = bpy.context.evaluated_depsgraph_get()
    char_meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o != sword]

    def spawn_posed_clone(offset_x, rot_z_deg, prefix):
        holder = bpy.data.objects.new(prefix, None)
        bpy.context.collection.objects.link(holder)
        holder.location = Vector((offset_x, 0, 0))
        holder.rotation_euler = Euler((0, 0, math.radians(rot_z_deg)), 'XYZ')
        for src in char_meshes:
            ev = src.evaluated_get(dg)
            me = bpy.data.meshes.new_from_object(ev)
            co = bpy.data.objects.new(prefix + "_" + src.name, me)
            bpy.context.collection.objects.link(co)
            co.matrix_world = src.matrix_world.copy()
            co.parent = holder
            co.matrix_parent_inverse = Matrix.Identity(4)

    spawn_posed_clone(-0.20, -90.0, "SideView")
    spawn_posed_clone(1.15, 180.0, "BackView")

    # Move original hero to Front slot (-1.55)
    arm.location.x = -1.55
    base_mesh.location.x = -1.55
    # Position Full Sword at far right (+2.25, lifted so pommel + full blade fit 100% inside frame!)
    sword.location = Vector((2.25, 0.0, 0.36))

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.taa_render_samples = 32
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 1.35
    scene.eevee.bloom_intensity = 0.14
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("VK_StudioWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.045, 0.055, 0.072, 1.0)
    bg.inputs["Strength"].default_value = 0.72
    scene.world = world

    cam_data = bpy.data.cameras.new("TurnaroundCam")
    cam_data.lens = 45
    cam_obj = bpy.data.objects.new("TurnaroundCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    cam_obj.location = Vector((0.35, -7.2, 1.02))
    direction = Vector((0.35, 0.0, 0.94)) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    def add_area(name, energy, loc, target, color=(1, 1, 1), size=4.5):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (target - lo.location).to_track_quat('-Z', 'Y').to_euler()

    tgt = Vector((0.35, 0.0, 0.95))
    add_area("Key", 1050, Vector((2.5, -5.8, 3.8)), tgt, (0.96, 0.98, 1.0), 5.5)
    add_area("Fill", 520, Vector((-3.8, -4.4, 2.2)), tgt, (0.72, 0.82, 1.0), 5.5)
    add_area("Rim", 720, Vector((0.4, 5.2, 3.2)), tgt, (0.95, 0.45, 0.65), 6.5)

    scene.render.filepath = OUT_RENDER
    bpy.ops.render.render(write_still=True)
    print("VOID KNIGHT AAA V4 (A-POSE + FULL TURNAROUND + REFINED GOTHIC HELM/CHEST/SWORD) COMPLETE!")


if __name__ == "__main__":
    build_void_knight_v3()
