import bpy
import bmesh
import math
import os
import random
import shutil
from mathutils import Vector, Matrix

# ==============================================================================
# PLANET DISCOVER - COCAR COSMICO TUPA (CACIQUE INDIGENA FUTURISTA)
# V3: PENAS REALISTAS (LAMINARES COM BARBAS/ENTALHES + SHADER DE PLUMA + 3X DENSIDADE)
# 1 PENA CENTRAL DOURADA + 7 GRANDES NO CENTRO + 3 MENORES FRONTAIS + MANTO CASCATA
# BLENDER 3.3.21 LTS - BMESH PROCEDURAL + EEVEE 1280x720
# ==============================================================================

BLEND_PATH = r"z:\Planet Discover\BlenderSource\Assets\cosmic_cocar_headpiece.blend"
RENDER_DIR = r"z:\Planet Discover\BlenderSource\Renders"
ARTIFACT_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\30d3c5dd-e593-4a4b-b1e1-5891df11680d"
RENDER_PATH = os.path.join(RENDER_DIR, "cosmic_cocar_preview.png")
ARTIFACT_RENDER_PATH = os.path.join(ARTIFACT_DIR, "cosmic_cocar_preview.png")

os.makedirs(os.path.dirname(BLEND_PATH), exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)
os.makedirs(ARTIFACT_DIR, exist_ok=True)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def srgb_to_linear(rgb):
    return tuple(pow(max(0.0, c), 2.2) for c in rgb)


def make_feather_shader(name, base_color, tip_color=None, metallic=0.0, roughness=0.62, subsurface=0.18):
    """
    Shader procedural de pena real: usa UV (u=-1..1 transversal, v=0..1 comprimento)
    para desenhar as estrias/barbas em V (//|\\) e suavizar a transicao da pluma.
    """
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (760, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (420, 0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Subsurface"].default_value = subsurface
    bsdf.inputs["Subsurface Color"].default_value = (*srgb_to_linear(base_color), 1.0)
    bsdf.inputs["Sheen"].default_value = 0.55
    bsdf.inputs["Sheen Tint"].default_value = 0.35
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_coord = nodes.new(type="ShaderNodeTexCoord")
    tex_coord.location = (-780, 0)

    sep_xyz = nodes.new(type="ShaderNodeSeparateXYZ")
    sep_xyz.location = (-580, 80)
    links.new(tex_coord.outputs["UV"], sep_xyz.inputs["Vector"])

    # Distancia absoluta do centro (raquis) -> cria o padrao chevron (//|\\) das barbas!
    math_sub = nodes.new(type="ShaderNodeMath")
    math_sub.operation = "SUBTRACT"
    math_sub.inputs[1].default_value = 0.5
    math_sub.location = (-400, 140)
    links.new(sep_xyz.outputs["X"], math_sub.inputs[0])

    math_abs = nodes.new(type="ShaderNodeMath")
    math_abs.operation = "ABSOLUTE"
    math_abs.location = (-230, 140)
    links.new(math_sub.outputs["Value"], math_abs.inputs[0])

    # Combina |u - 0.5| * 0.45 + v para inclinar as fibras da pena em 45 graus
    math_mul = nodes.new(type="ShaderNodeMath")
    math_mul.operation = "MULTIPLY"
    math_mul.inputs[1].default_value = 0.48
    math_mul.location = (-80, 140)
    links.new(math_abs.outputs["Value"], math_mul.inputs[0])

    math_add = nodes.new(type="ShaderNodeMath")
    math_add.operation = "ADD"
    math_add.location = (70, 60)
    links.new(math_mul.outputs["Value"], math_add.inputs[0])
    links.new(sep_xyz.outputs["Y"], math_add.inputs[1])

    # Ondas finas simulando centenas de barbas da pena
    wave = nodes.new(type="ShaderNodeTexWave")
    wave.wave_type = "BANDS"
    wave.bands_direction = "X"
    wave.wave_profile = "SAW"
    wave.inputs["Scale"].default_value = 52.0
    wave.inputs["Distortion"].default_value = 2.6
    wave.inputs["Detail"].default_value = 3.0
    wave.location = (220, 140)

    comb_xyz = nodes.new(type="ShaderNodeCombineXYZ")
    comb_xyz.location = (190, -20)
    links.new(math_add.outputs["Value"], comb_xyz.inputs["X"])
    links.new(sep_xyz.outputs["Y"], comb_xyz.inputs["Y"])
    links.new(comb_xyz.outputs["Vector"], wave.inputs["Vector"])

    # Noise organico para quebrar repeticao
    noise = nodes.new(type="ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 22.0
    noise.inputs["Detail"].default_value = 6.0
    noise.location = (-80, -240)
    links.new(tex_coord.outputs["UV"], noise.inputs["Vector"])

    mix_col = nodes.new(type="ShaderNodeMixRGB")
    mix_col.blend_type = "MIX"
    mix_col.location = (220, -140)
    mix_col.inputs["Color1"].default_value = (*srgb_to_linear(base_color), 1.0)
    hi_col = tip_color if tip_color else (
        min(1.0, base_color[0] * 0.85),
        min(1.0, base_color[1] * 0.85),
        min(1.0, base_color[2] * 0.86),
    )
    mix_col.inputs["Color2"].default_value = (*srgb_to_linear(hi_col), 1.0)
    links.new(wave.outputs["Fac"], mix_col.inputs["Fac"])
    links.new(mix_col.outputs["Color"], bsdf.inputs["Base Color"])

    bump = nodes.new(type="ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.28
    bump.inputs["Distance"].default_value = 0.004
    bump.location = (240, -340)
    links.new(wave.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def make_pbr_mat(name, color, metallic=0.0, roughness=0.45, emission=None, emission_strength=0.0, coat=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (500, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (200, 0)
    bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(color), 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Clearcoat"].default_value = coat
    if emission is not None and emission_strength > 0.0:
        bsdf.inputs["Emission"].default_value = (*srgb_to_linear(emission), 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def finalize_bm(bm, name, mat, subsurf=1, auto_smooth=42.0):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(auto_smooth)
    for p in mesh.polygons:
        p.use_smooth = True

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)

    if subsurf > 0:
        sub = obj.modifiers.new(name="Subsurf", type="SUBSURF")
        sub.levels = subsurf
        sub.render_levels = subsurf
    return obj


def add_loft_tube(bm, points_radii, segments=8, cap_start=True, cap_end=True):
    rings = []
    n = len(points_radii)
    for idx, (pos, rx, ry) in enumerate(points_radii):
        if idx == 0:
            tan = (points_radii[1][0] - pos).normalized()
        elif idx == n - 1:
            tan = (pos - points_radii[idx - 1][0]).normalized()
        else:
            tan = (points_radii[idx + 1][0] - points_radii[idx - 1][0]).normalized()

        up_hint = Vector((0.0, 0.0, 1.0))
        if abs(tan.dot(up_hint)) > 0.92:
            up_hint = Vector((0.0, -1.0, 0.0))
        side = up_hint.cross(tan).normalized()
        up = tan.cross(side).normalized()

        ring = []
        for i in range(segments):
            ang = 2.0 * math.pi * i / segments
            offset = side * (math.cos(ang) * rx) + up * (math.sin(ang) * ry)
            ring.append(bm.verts.new(pos + offset))
        rings.append(ring)

    for r_i in range(len(rings) - 1):
        r0, r1 = rings[r_i], rings[r_i + 1]
        for i in range(segments):
            ni = (i + 1) % segments
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))

    if cap_start and rings:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end and rings:
        bm.faces.new(rings[-1])


def add_realistic_feather(
    bm_white,
    bm_gold,
    bm_dark_tip,
    bm_cyber,
    uv_white,
    uv_gold,
    uv_dark,
    origin,
    dir_vec,
    normal_vec,
    length,
    width,
    arch=0.065,
    twist_deg=8.0,
    socket_len=0.042,
    is_central_gold=False,
    add_cyber_circuit=True,
    rng=None,
):
    """
    Modela uma PENA REAL (laminar fina, larga, com entalhes/barbas recortadas,
    haste central fina, leve curvatura dupla organica e UVs para o shader chevron):
    - Nao parece mais 'sabugo reto'!
    """
    if rng is None:
        rng = random.Random(42)

    dir_n = dir_vec.normalized()
    norm_n = (normal_vec - dir_n * normal_vec.dot(dir_n))
    if norm_n.length < 1e-4:
        norm_n = Vector((0.0, -1.0, 0.0))
    norm_n.normalize()
    side_n = dir_n.cross(norm_n).normalized()

    # 1. Soquete fino na base + tufo de penugem + anel dourado
    sock_p0 = origin
    sock_p1 = origin + dir_n * socket_len
    add_loft_tube(
        bm_white,
        [
            (sock_p0, width * 0.20, width * 0.16),
            ((sock_p0 + sock_p1) * 0.5, width * 0.24, width * 0.18),
            (sock_p1, width * 0.16, width * 0.12),
        ],
        segments=8,
        cap_start=True,
        cap_end=True,
    )
    # Pequeno colar de penugem fofa saindo do soquete
    for fluff_side in (-1.0, 0.0, 1.0):
        f_off = side_n * (fluff_side * width * 0.16) + norm_n * (0.002 if fluff_side == 0 else -0.002)
        add_loft_tube(
            bm_white,
            [
                (sock_p1 * 0.3 + sock_p0 * 0.7 + f_off, width * 0.14, 0.005),
                (sock_p1 + f_off * 1.4 + dir_n * 0.015, width * 0.22, 0.004),
                (sock_p1 + f_off * 1.6 + dir_n * 0.032, width * 0.06, 0.002),
            ],
            segments=6,
            cap_start=True,
            cap_end=True,
        )

    # Anel dourado elegante na base da pluma
    add_loft_tube(
        bm_gold,
        [
            (sock_p1 - dir_n * 0.004, width * 0.22, width * 0.17),
            (sock_p1 + dir_n * 0.006, width * 0.22, width * 0.17),
        ],
        segments=8,
        cap_start=True,
        cap_end=True,
    )

    # 2. Lâmina laminar de pena (14 secoes com largura variando e 2–3 entalhes naturais!)
    steps = 14
    split_tip = 10  # ultimos 4 passos = ponta contrastante escura ou branca/dourada

    # Escolhe 2 posicoes de entalhe (split de barbas) diferentes em cada lado
    notch_l = rng.choice([5, 6, 7])
    notch_r = rng.choice([7, 8, 9])

    # Pre-calcula eixo central e frames torcidos suavemente ao longo da pena
    section_frames = []
    for s in range(steps + 1):
        t = s / steps
        dist = socket_len * 0.75 + (length - socket_len * 0.75) * t

        # Curvatura em S sutil: ergue levemente perto da base e cai elegante na ponta
        bend = math.sin(t * math.pi * 0.92) * arch - (t * t * t) * (arch * 0.35)
        sway = math.sin(t * math.pi) * (rng.uniform(-0.008, 0.008) if s in (0, steps) else 0.0)
        c = origin + dir_n * dist + norm_n * bend + side_n * sway

        # Leve torcao organica ao longo do eixo da pena
        tw = math.radians(twist_deg) * t
        s_loc = (side_n * math.cos(tw) + norm_n * math.sin(tw)).normalized()
        n_loc = (-side_n * math.sin(tw) + norm_n * math.cos(tw)).normalized()

        # Envoltoria larga de pena real (nao cilindro!)
        if t < 0.15:
            base_w = width * (0.25 + 0.75 * (t / 0.15))
        elif t < 0.70:
            base_w = width * (1.0 + 0.12 * math.sin((t - 0.15) / 0.55 * math.pi))
        else:
            # Afilamento macio com ponta arredondada de pluma
            u_tip = (t - 0.70) / 0.30
            base_w = width * max(0.10, math.cos(u_tip * math.pi * 0.46))

        # Entalhes tipicos de penas (separa grupos de barbas!)
        w_left = base_w * (0.70 if s == notch_l else (0.92 if abs(s - notch_l) == 1 else 1.0))
        w_right = base_w * (0.68 if s == notch_r else (0.92 if abs(s - notch_r) == 1 else 1.0))

        # Espessura FINA (laminar!) e perfil levemente abaulado em V suave
        thick = 0.0014 * (1.0 - 0.5 * t)
        section_frames.append((t, c, s_loc, n_loc, w_left, w_right, thick))

    def emit_laminar_segment(bm_target, uv_layer, idx_a, idx_b):
        # Lâmina fina de 5 pontos superiores + 5 inferiores ou fita dupla com bordas finas!
        # Usar 6 pontos (borda L, meio-L topo, crista raquis topo, meio-R topo, borda R, crista baixo)
        # cria bordas super finas e elegantes sem virar salsicha no Subsurf!
        rings = []
        ts = []
        u_coords = [0.0, 0.25, 0.50, 0.75, 1.0, 0.50]
        for s in range(idx_a, idx_b + 1):
            t, c, s_loc, n_loc, wl, wr, th = section_frames[s]
            camber = min(wl, wr) * 0.06  # leve curvatura concava da pena
            pts = [
                c + s_loc * wl - n_loc * camber,                    # 0: Borda esquerda fina
                c + s_loc * (wl * 0.48) + n_loc * (th * 0.75),      # 1: Aba esquerda
                c + n_loc * (th * 1.45),                            # 2: Crista central topo
                c - s_loc * (wr * 0.48) + n_loc * (th * 0.75),      # 3: Aba direita
                c - s_loc * wr - n_loc * camber,                    # 4: Borda direita fina
                c - n_loc * (th * 0.75),                            # 5: Lombo inferior
            ]
            rings.append([bm_target.verts.new(p) for p in pts])
            ts.append(t)

        for i in range(len(rings) - 1):
            r0, r1 = rings[i], rings[i + 1]
            v0, v1 = ts[i], ts[i + 1]
            for j in range(6):
                nj = (j + 1) % 6
                f = bm_target.faces.new((r0[j], r0[nj], r1[nj], r1[j]))
                for loop, (u_val, v_val) in zip(
                    f.loops,
                    [(u_coords[j], v0), (u_coords[nj], v0), (u_coords[nj], v1), (u_coords[j], v1)],
                ):
                    loop[uv_layer].uv = (u_val, v_val)
        f_start = bm_target.faces.new(list(reversed(rings[0])))
        for loop in f_start.loops:
            loop[uv_layer].uv = (0.5, ts[0])
        f_end = bm_target.faces.new(rings[-1])
        for loop in f_end.loops:
            loop[uv_layer].uv = (0.5, ts[-1])

    if is_central_gold:
        emit_laminar_segment(bm_gold, uv_gold, 0, split_tip)
        emit_laminar_segment(bm_white, uv_white, split_tip - 1, steps)
    else:
        emit_laminar_segment(bm_white, uv_white, 0, split_tip)
        emit_laminar_segment(bm_dark_tip, uv_dark, split_tip - 1, steps)

    # 3. Raquis (haste central bem fina dourada) + Filamento Cyberpunk Ciano sutil
    raquis_pts = [
        (section_frames[s][1] + section_frames[s][3] * 0.0014, 0.0016 * (1.0 - 0.6 * (s / steps)), 0.0014)
        for s in range(0, split_tip + 1, 2)
    ]
    if len(raquis_pts) >= 2:
        add_loft_tube(bm_gold, raquis_pts, segments=6, cap_start=True, cap_end=True)

    if add_cyber_circuit:
        cyber_pts = [
            (section_frames[s][1] + section_frames[s][3] * 0.0020, 0.0012, 0.0010)
            for s in range(split_tip - 1, steps)
        ]
        if len(cyber_pts) >= 2:
            add_loft_tube(bm_cyber, cyber_pts, segments=6, cap_start=True, cap_end=True)


def build_cocar():
    rng = random.Random(777)

    # Materiais com shader procedural de barbas de pena!
    mat_white = make_feather_shader(
        "Mat_Cocar_WhiteFeather",
        base_color=(0.95, 0.94, 0.91),
        tip_color=(0.76, 0.78, 0.80),
        metallic=0.02,
        roughness=0.58,
        subsurface=0.22,
    )
    mat_gold = make_feather_shader(
        "Mat_Cocar_CosmicGold",
        base_color=(0.88, 0.66, 0.22),
        tip_color=(0.98, 0.82, 0.36),
        metallic=0.88,
        roughness=0.26,
        subsurface=0.0,
    )
    mat_dark = make_feather_shader(
        "Mat_Cocar_ObsidianTip",
        base_color=(0.07, 0.08, 0.10),
        tip_color=(0.02, 0.03, 0.04),
        metallic=0.10,
        roughness=0.55,
        subsurface=0.05,
    )
    mat_titanium = make_pbr_mat("Mat_Cocar_WhiteTitanium", (0.86, 0.88, 0.91), metallic=0.60, roughness=0.28)
    mat_gunmetal = make_pbr_mat("Mat_Cocar_Gunmetal", (0.14, 0.16, 0.20), metallic=0.88, roughness=0.26)
    mat_cyan = make_pbr_mat(
        "Mat_Cocar_CyberCyan",
        (0.12, 0.88, 1.0),
        metallic=0.10,
        roughness=0.12,
        emission=(0.15, 0.94, 1.0),
        emission_strength=4.0,
    )

    bm_white = bmesh.new()
    bm_gold = bmesh.new()
    bm_dark = bmesh.new()
    bm_titanium = bmesh.new()
    bm_gunmetal = bmesh.new()
    bm_cyan = bmesh.new()

    uv_white = bm_white.loops.layers.uv.new("UVMap")
    uv_gold = bm_gold.loops.layers.uv.new("UVMap")
    uv_dark = bm_dark.loops.layers.uv.new("UVMap")

    # --------------------------------------------------------------------------
    # 1. TIARA / COROA FRONTAL BRANCA + BORDAS DOURADAS + CRAVEJADO + ROSETAS
    # --------------------------------------------------------------------------
    n_arc = 30
    band_pts, trim_top_pts, trim_bot_pts = [], [], []
    for i in range(n_arc + 1):
        u = (i / n_arc) * 2.0 - 1.0
        ang = u * math.radians(138.0)
        rx, ry = 0.108, 0.122
        x = math.sin(ang) * rx
        y = -math.cos(ang) * ry
        z = 0.015 * (1.0 - min(1.0, abs(u) * 2.2))
        band_pts.append((Vector((x, y, z)), 0.011, 0.025))
        trim_top_pts.append((Vector((x * 1.03, y * 1.03, z + 0.022)), 0.0042, 0.0042))
        trim_bot_pts.append((Vector((x * 1.03, y * 1.03, z - 0.020)), 0.0042, 0.0042))

    add_loft_tube(bm_titanium, band_pts, segments=10, cap_start=True, cap_end=True)
    add_loft_tube(bm_gold, trim_top_pts, segments=6, cap_start=True, cap_end=True)
    add_loft_tube(bm_gold, trim_bot_pts, segments=6, cap_start=True, cap_end=True)

    # Cravejado em toda a faixa frontal (gemas escuras e nos ciano cyberpunk)
    for i in range(2, n_arc - 1, 2):
        u = (i / n_arc) * 2.0 - 1.0
        ang = u * math.radians(138.0)
        x = math.sin(ang) * 0.118
        y = -math.cos(ang) * 0.132
        z = 0.015 * (1.0 - min(1.0, abs(u) * 2.2))
        target_bm = bm_cyan if (i % 4 == 0) else bm_dark
        bmesh.ops.create_icosphere(target_bm, subdivisions=1, radius=0.0052, matrix=Matrix.Translation(Vector((x, y, z))))

    # Moldura dourada em losango acima do 3o Olho + Cristal Ciano
    frame_pts = [
        (Vector((0.0, -0.134, 0.044)), 0.005, 0.005),
        (Vector((0.024, -0.130, 0.016)), 0.0045, 0.0045),
        (Vector((0.0, -0.136, -0.012)), 0.005, 0.005),
        (Vector((-0.024, -0.130, 0.016)), 0.0045, 0.0045),
        (Vector((0.0, -0.134, 0.044)), 0.005, 0.005),
    ]
    add_loft_tube(bm_gold, frame_pts, segments=6, cap_start=False, cap_end=False)
    bmesh.ops.create_icosphere(
        bm_cyan, subdivisions=2, radius=0.011,
        matrix=Matrix.Translation(Vector((0.0, -0.134, 0.016))) @ Matrix.Scale(1.35, 4, (0, 0, 1))
    )

    # Rosetas laterais + cabos + faixas frontais com plumas/franjas fofas (como na foto)
    for side in (-1.0, 1.0):
        rx_pos = Vector((0.118 * side, -0.005, -0.004))
        bmesh.ops.create_icosphere(
            bm_gunmetal, subdivisions=2, radius=0.026,
            matrix=Matrix.Translation(rx_pos) @ Matrix.Scale(0.45, 4, (1, 0, 0))
        )
        bmesh.ops.create_icosphere(
            bm_gold, subdivisions=2, radius=0.020,
            matrix=Matrix.Translation(rx_pos + Vector((0.005 * side, 0.0, 0.0))) @ Matrix.Scale(0.42, 4, (1, 0, 0))
        )
        bmesh.ops.create_icosphere(
            bm_cyan, subdivisions=2, radius=0.011,
            matrix=Matrix.Translation(rx_pos + Vector((0.009 * side, 0.0, 0.0))) @ Matrix.Scale(0.38, 4, (1, 0, 0))
        )

        # Cabos cyberpunk ligando a roseta ate a nuca
        add_loft_tube(
            bm_gunmetal,
            [
                (rx_pos + Vector((0.0, 0.01, -0.01)), 0.004, 0.004),
                (Vector((0.110 * side, 0.065, -0.020)), 0.004, 0.004),
                (Vector((0.065 * side, 0.112, -0.025)), 0.004, 0.004),
            ],
            segments=6,
        )

        # Faixas verticais frontais cobertas de peninhas escuras (igual as duas tiras frontais da foto!)
        for f_i in range(12):
            tz = -0.03 - f_i * 0.025
            px = (0.104 + 0.008 * math.sin(f_i * 0.4)) * side
            py = -0.032 - f_i * 0.0032
            add_realistic_feather(
                bm_white=bm_dark,
                bm_gold=bm_gold,
                bm_dark_tip=bm_dark,
                bm_cyber=bm_cyan,
                uv_white=uv_dark,
                uv_gold=uv_gold,
                uv_dark=uv_dark,
                origin=Vector((px, py, tz)),
                dir_vec=Vector((0.08 * side, -0.35, -0.92)),
                normal_vec=Vector((side * 0.5, -0.85, 0.1)),
                length=0.075,
                width=0.022,
                arch=0.012,
                twist_deg=12.0 * side,
                socket_len=0.010,
                is_central_gold=False,
                add_cyber_circuit=False,
                rng=rng,
            )

    # --------------------------------------------------------------------------
    # 2. HIERARQUIA EXATA DO TOPO (MANTIDA!):
    #    - 1 PENA GRANDE CENTRAL (Dourada & Branca)
    #    - 7 PENAS GRANDES NO CENTRO (3 esq + 1 central + 3 dir)
    #    - 3 PENAS MENORES DE DESTAQUE FRONTAL
    # --------------------------------------------------------------------------
    add_realistic_feather(
        bm_white=bm_white,
        bm_gold=bm_gold,
        bm_dark_tip=bm_dark,
        bm_cyber=bm_cyan,
        uv_white=uv_white,
        uv_gold=uv_gold,
        uv_dark=uv_dark,
        origin=Vector((0.0, -0.035, 0.032)),
        dir_vec=Vector((0.0, 0.22, 0.98)),
        normal_vec=Vector((0.0, -1.0, 0.15)),
        length=0.45,
        width=0.044,
        arch=0.062,
        twist_deg=0.0,
        socket_len=0.055,
        is_central_gold=True,
        add_cyber_circuit=True,
        rng=rng,
    )

    for k in (-3, -2, -1, 1, 2, 3):
        ang = k * math.radians(17.0)
        ox = math.sin(ang) * 0.095
        oy = -0.025 + abs(k) * 0.018
        oz = 0.026 - abs(k) * 0.004
        dir_v = Vector((math.sin(ang) * 0.86, 0.26 + 0.03 * abs(k), math.cos(ang) * 0.94))
        add_realistic_feather(
            bm_white=bm_white,
            bm_gold=bm_gold,
            bm_dark_tip=bm_dark,
            bm_cyber=bm_cyan,
            uv_white=uv_white,
            uv_gold=uv_gold,
            uv_dark=uv_dark,
            origin=Vector((ox, oy, oz)),
            dir_vec=dir_v,
            normal_vec=Vector((-math.sin(ang) * 0.2, -0.95, 0.18)),
            length=0.37 - abs(k) * 0.015,
            width=0.035,
            arch=0.060,
            twist_deg=k * 4.5,
            socket_len=0.048,
            is_central_gold=False,
            add_cyber_circuit=(abs(k) != 2),
            rng=rng,
        )

    for k in (-1, 0, 1):
        ang = k * math.radians(14.5)
        ox = math.sin(ang) * 0.068
        oy = -0.075 + abs(k) * 0.012
        oz = 0.034 - abs(k) * 0.005
        dir_v = Vector((math.sin(ang) * 0.46, 0.08, 0.98))
        add_realistic_feather(
            bm_white=bm_white,
            bm_gold=bm_gold,
            bm_dark_tip=bm_dark,
            bm_cyber=bm_cyan,
            uv_white=uv_white,
            uv_gold=uv_gold,
            uv_dark=uv_dark,
            origin=Vector((ox, oy, oz)),
            dir_vec=dir_v,
            normal_vec=Vector((0.0, -1.0, 0.12)),
            length=0.21 if k == 0 else 0.18,
            width=0.025,
            arch=0.030,
            twist_deg=k * 6.0,
            socket_len=0.032,
            is_central_gold=(k == 0),
            add_cyber_circuit=True,
            rng=rng,
        )

    # --------------------------------------------------------------------------
    # 3. ARCO LATERAL/SUPERIOR DE PREENCHIMENTO (3X COROA CHEIA!)
    # --------------------------------------------------------------------------
    for layer_idx, (r_ang_max, z_off, y_off, flen) in enumerate([
        (115.0, 0.022, 0.015, 0.34),
        (125.0, 0.012, 0.042, 0.32),
    ]):
        n_arc_f = 21
        for i in range(n_arc_f):
            u = (i / (n_arc_f - 1)) * 2.0 - 1.0
            ang = u * math.radians(r_ang_max) + rng.uniform(-0.04, 0.04)
            ox = math.sin(ang) * (0.105 + layer_idx * 0.010)
            oy = y_off + abs(u) * 0.032
            oz = z_off - abs(u) * 0.018
            dir_v = Vector((
                math.sin(ang) * (0.90 + 0.06 * layer_idx),
                0.35 + layer_idx * 0.14 + rng.uniform(-0.04, 0.04),
                math.cos(ang) * 0.85,
            ))
            add_realistic_feather(
                bm_white=bm_white,
                bm_gold=bm_gold,
                bm_dark_tip=bm_dark,
                bm_cyber=bm_cyan,
                uv_white=uv_white,
                uv_gold=uv_gold,
                uv_dark=uv_dark,
                origin=Vector((ox, oy, oz)),
                dir_vec=dir_v,
                normal_vec=Vector((-math.sin(ang) * 0.25, -0.92, 0.25)),
                length=flen - abs(u) * 0.04 + rng.uniform(-0.015, 0.015),
                width=0.032,
                arch=0.068,
                twist_deg=u * 14.0 + rng.uniform(-5.0, 5.0),
                socket_len=0.042,
                is_central_gold=False,
                add_cyber_circuit=(i % 4 == 0),
                rng=rng,
            )

    # --------------------------------------------------------------------------
    # 4. CASCATA TRASEIRA DENSA (3X MAIS PENAS — ~110 PENAS EM MANTO CHEIO!)
    # --------------------------------------------------------------------------
    cascade_rows = [
        # (z_base, y_base, count, spread_x, length, width, tilt_down)
        (0.025, 0.078, 21, 0.145, 0.31, 0.030, -0.15),
        (-0.025, 0.102, 21, 0.165, 0.30, 0.031, -0.38),
        (-0.088, 0.128, 19, 0.175, 0.29, 0.031, -0.58),
        (-0.155, 0.146, 17, 0.168, 0.28, 0.030, -0.74),
        (-0.228, 0.158, 15, 0.152, 0.27, 0.030, -0.86),
        (-0.302, 0.164, 13, 0.128, 0.25, 0.028, -0.95),
    ]
    for row_idx, (zb, yb, cnt, sx, flen, fw, tilt_z) in enumerate(cascade_rows):
        for i in range(cnt):
            u = (i / max(1, cnt - 1)) * 2.0 - 1.0
            ox = u * sx + rng.uniform(-0.006, 0.006)
            oy = yb - (u * u) * 0.035 + rng.uniform(-0.005, 0.005)
            oz = zb - abs(u) * 0.018 + rng.uniform(-0.008, 0.008)
            dir_v = Vector((
                u * 0.45 + rng.uniform(-0.05, 0.05),
                0.52 - row_idx * 0.06,
                tilt_z + rng.uniform(-0.05, 0.05),
            ))
            norm_v = Vector((-u * 0.30, -0.85, 0.30))
            add_realistic_feather(
                bm_white=bm_white,
                bm_gold=bm_gold,
                bm_dark_tip=bm_dark,
                bm_cyber=bm_cyan,
                uv_white=uv_white,
                uv_gold=uv_gold,
                uv_dark=uv_dark,
                origin=Vector((ox, oy, oz)),
                dir_vec=dir_v,
                normal_vec=norm_v,
                length=flen + rng.uniform(-0.018, 0.018),
                width=fw,
                arch=0.055,
                twist_deg=u * 12.0 + rng.uniform(-6.0, 6.0),
                socket_len=0.036,
                is_central_gold=(row_idx == 0 and i == cnt // 2),
                add_cyber_circuit=(i % 4 == 0 and row_idx < 3),
                rng=rng,
            )

    # Subsurf=1 deixa as bordas da lamina suaves sem inchar (porque os pontos ja definem largura e crista fina!)
    finalize_bm(bm_white, "Cocar_01_WhiteFeathersAndSockets", mat_white, subsurf=1, auto_smooth=42.0)
    finalize_bm(bm_gold, "Cocar_02_CosmicGoldDetails", mat_gold, subsurf=1, auto_smooth=35.0)
    finalize_bm(bm_dark, "Cocar_03_ObsidianTipsAndStraps", mat_dark, subsurf=1, auto_smooth=42.0)
    finalize_bm(bm_titanium, "Cocar_04_WhiteTitaniumCrown", mat_titanium, subsurf=1, auto_smooth=35.0)
    finalize_bm(bm_gunmetal, "Cocar_05_CyberCouplersAndCables", mat_gunmetal, subsurf=1, auto_smooth=35.0)
    finalize_bm(bm_cyan, "Cocar_06_CyberCyanEnergy", mat_cyan, subsurf=0, auto_smooth=30.0)


def setup_studio_and_render():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.35
    scene.eevee.use_bloom = True
    scene.eevee.bloom_intensity = 0.06
    scene.eevee.taa_render_samples = 48

    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*srgb_to_linear((0.04, 0.05, 0.07)), 1.0)
        bg.inputs["Strength"].default_value = 0.80

    def add_light(name, loc, target, energy, size, color):
        ld = bpy.data.lights.new(name=name, type="AREA")
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()

    add_light("KeyLight", (-1.1, -1.4, 0.8), (0.0, 0.0, 0.0), 75.0, 1.3, (1.0, 0.96, 0.90))
    add_light("FillLight", (1.2, -1.0, 0.3), (0.0, 0.0, 0.0), 32.0, 1.4, (0.78, 0.88, 1.0))
    add_light("RimLight", (0.3, 1.5, 0.9), (0.0, 0.0, 0.0), 75.0, 1.1, (0.55, 0.88, 1.0))

    cam_d = bpy.data.cameras.new("StudioCam")
    cam_d.lens = 40.0
    cam_o = bpy.data.objects.new("StudioCam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    cam_o.location = Vector((-1.22, -1.32, 0.28))
    cam_o.rotation_euler = (Vector((0.0, 0.06, 0.04)) - cam_o.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_o

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    scene.render.filepath = RENDER_PATH
    bpy.ops.render.render(write_still=True)
    if os.path.exists(RENDER_PATH):
        shutil.copy2(RENDER_PATH, ARTIFACT_RENDER_PATH)


def main():
    reset_scene()
    build_cocar()
    setup_studio_and_render()
    print("COCAR V3 REALISTA CONCLUIDO:", BLEND_PATH, RENDER_PATH)


if __name__ == "__main__":
    main()
