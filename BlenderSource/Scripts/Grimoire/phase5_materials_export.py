import bpy
import math
import os
import sys
import random
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.append(SCRIPT_DIR)

from phase1_blockout import BLEND_OUT, get_or_create_collection

GLB_OUT = r"z:\Planet Discover\BlenderSource\Assets\cyberpunk_grimoire_lowpoly.glb"
RENDER_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\e0a4d4b3-12a7-495a-b0d4-6c67282e3064"
os.makedirs(RENDER_DIR, exist_ok=True)


def hex_to_linear(hex_str):
    hex_str = hex_str.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0
    return (pow(r, 2.2), pow(g, 2.2), pow(b, 2.2), 1.0)


def create_led_code_texture(name="TEX_Pages_LED_Code", size=512):
    """Gera textura RGBA 512x512 com borda LED, grade sutil e linhas de código cyberpunk."""
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)

    img = bpy.data.images.new(name, width=size, height=size, alpha=True)
    # Fundo translúcido ciano escuro (r, g, b, a)
    buf = [0.02, 0.42, 0.58, 0.28] * (size * size)

    def set_px(x, y, r, g, b, a):
        if 0 <= x < size and 0 <= y < size:
            idx = (y * size + x) * 4
            buf[idx]     = r
            buf[idx + 1] = g
            buf[idx + 2] = b
            buf[idx + 3] = a

    def fill_rect(x0, y0, x1, y1, r, g, b, a):
        for yy in range(max(0, y0), min(size, y1)):
            row = yy * size
            for xx in range(max(0, x0), min(size, x1)):
                idx = (row + xx) * 4
                buf[idx]     = r
                buf[idx + 1] = g
                buf[idx + 2] = b
                buf[idx + 3] = a

    # Grade holográfica sutil
    for g_pos in range(0, size, 32):
        fill_rect(g_pos, 0, g_pos + 1, size, 0.05, 0.65, 0.82, 0.36)
        fill_rect(0, g_pos, size, g_pos + 1, 0.05, 0.65, 0.82, 0.36)

    # Moldura neon brilhante na borda da tela LED
    bw = 7
    fill_rect(0, 0, size, bw, 0.15, 0.95, 1.0, 0.95)
    fill_rect(0, size - bw, size, size, 0.15, 0.95, 1.0, 0.95)
    fill_rect(0, 0, bw, size, 0.15, 0.95, 1.0, 0.95)
    fill_rect(size - bw, 0, size, size, 0.15, 0.95, 1.0, 0.95)

    # Cabeçalho de terminal
    fill_rect(26, size - 44, size - 26, size - 36, 0.35, 0.98, 1.0, 0.92)
    fill_rect(26, size - 56, 170, size - 50, 0.85, 0.98, 1.0, 0.95)

    # Blocos de linhas de código cyberpunk indentadas (simulando texto técnico)
    rng = random.Random(2077)
    y = size - 82
    while y > 36:
        if rng.random() < 0.14:
            y -= 14
            continue
        indent = rng.choice([28, 28, 48, 48, 68, 88])
        x = indent
        tokens = rng.randint(2, 6)
        for t in range(tokens):
            t_len = rng.randint(18, 68)
            if x + t_len > size - 34:
                break
            bright = 0.95 if t == 0 else rng.uniform(0.65, 0.92)
            # Pequenas quebras internas simulando caracteres
            cx = x
            while cx < x + t_len:
                cw = rng.randint(4, 9)
                fill_rect(cx, y, min(cx + cw, x + t_len), y + 7, 0.35 * bright, 0.96 * bright, 1.0 * bright, 0.95)
                cx += cw + 3
            x += t_len + rng.randint(10, 18)
        y -= 16

    img.pixels.foreach_set(buf)
    img.pack()
    return img


def create_hologram_glyphs_texture(name="TEX_Hologram_Glyphs", size=512):
    """
    Textura RGBA 512x512 com FUNDO 100% TRANSPARENTE (Alpha=0):
    - Metade superior (Y: 256..512): 2 blocos de linhas de código/dados holográficos
    - Metade inferior (Y: 0..230): 4 quadrantes de glifos/runas geométricas sci-fi
    """
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)

    img = bpy.data.images.new(name, width=size, height=size, alpha=True)
    buf = [0.0, 0.0, 0.0, 0.0] * (size * size)

    def fill_rect(x0, y0, x1, y1, r=0.25, g=0.96, b=1.0, a=0.96):
        for yy in range(max(0, y0), min(size, y1)):
            row = yy * size
            for xx in range(max(0, x0), min(size, x1)):
                idx = (row + xx) * 4
                buf[idx]     = r
                buf[idx + 1] = g
                buf[idx + 2] = b
                buf[idx + 3] = a

    def draw_line(x0, y0, x1, y1, thickness=4, r=0.25, g=0.96, b=1.0, a=0.98):
        steps = max(abs(x1 - x0), abs(y1 - y0), 1)
        ht = thickness // 2
        for s in range(steps + 1):
            px = int(x0 + (x1 - x0) * s / steps)
            py = int(y0 + (y1 - y0) * s / steps)
            fill_rect(px - ht, py - ht, px + ht + 1, py + ht + 1, r, g, b, a)

    # 1. Metade superior: 2 blocos de código/dados holográficos (esq: 0..256, dir: 256..512)
    rng = random.Random(4242)
    for block_x in (14, 270):
        # Barra de título fina
        fill_rect(block_x, size - 28, block_x + 190, size - 20, 0.45, 0.98, 1.0, 0.95)
        y = size - 50
        while y > 272:
            x = block_x + rng.choice([0, 0, 14, 28])
            for _ in range(rng.randint(2, 5)):
                seg_w = rng.randint(18, 52)
                if x + seg_w > block_x + 224:
                    break
                cx = x
                while cx < x + seg_w:
                    cw = rng.randint(4, 8)
                    fill_rect(cx, y, min(cx + cw, x + seg_w), y + 8, 0.28, 0.95, 1.0, 0.94)
                    cx += cw + 3
                x += seg_w + 10
            y -= 18

    # 2. Metade inferior (4 quadrantes X: 0..128, 128..256, 256..384, 384..512; Y: 10..220)
    # Glifo 0: Triângulo arcano + núcleo
    cx, cy = 64, 115
    draw_line(cx, cy + 62, cx - 48, cy - 42, 6)
    draw_line(cx - 48, cy - 42, cx + 48, cy - 42, 6)
    draw_line(cx + 48, cy - 42, cx, cy + 62, 6)
    draw_line(cx, cy + 20, cx, cy - 22, 5)
    fill_rect(cx - 10, cy - 10, cx + 10, cy + 10)

    # Glifo 1: Hexágono sci-fi com circuito interno
    cx, cy = 192, 115
    pts = [(int(cx + math.cos(math.radians(60 * k + 30)) * 52), int(cy + math.sin(math.radians(60 * k + 30)) * 52)) for k in range(6)]
    for k in range(6):
        draw_line(*pts[k], *pts[(k + 1) % 6], 6)
    draw_line(cx - 24, cy, cx + 24, cy, 5)
    draw_line(cx, cy - 24, cx, cy + 24, 5)

    # Glifo 2: Losango duplo rúnico
    cx, cy = 320, 115
    for rad in (54, 28):
        dpts = [(cx, cy + rad), (cx + rad, cy), (cx, cy - rad), (cx - rad, cy)]
        for k in range(4):
            draw_line(*dpts[k], *dpts[(k + 1) % 4], 5)
    draw_line(cx - 44, cy - 52, cx + 44, cy - 52, 5)

    # Glifo 3: Octógono + barras de dados
    cx, cy = 448, 115
    opts = [(int(cx + math.cos(math.radians(45 * k + 22.5)) * 48), int(cy + math.sin(math.radians(45 * k + 22.5)) * 48)) for k in range(8)]
    for k in range(8):
        draw_line(*opts[k], *opts[(k + 1) % 8], 5)
    fill_rect(cx - 22, cy + 12, cx + 22, cy + 20)
    fill_rect(cx - 14, cy - 4,  cx + 14, cy + 4)
    fill_rect(cx - 20, cy - 20, cx + 20, cy - 12)

    img.pixels.foreach_set(buf)
    img.pack()
    return img


def setup_materials():
    # 1. MAT_Armor_Dark (#1B2030, Metallic 0.80, Roughness 0.42)
    mat_dark = bpy.data.materials.get("MAT_Armor_Dark") or bpy.data.materials.new("MAT_Armor_Dark")
    mat_dark.use_nodes = True
    nodes, links = mat_dark.node_tree.nodes, mat_dark.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = hex_to_linear("#1B2030")
    bsdf.inputs["Metallic"].default_value = 0.80
    bsdf.inputs["Roughness"].default_value = 0.42
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # 2. MAT_Armor_Trim (#323A4F, Metallic 0.88, Roughness 0.30)
    mat_trim = bpy.data.materials.get("MAT_Armor_Trim") or bpy.data.materials.new("MAT_Armor_Trim")
    mat_trim.use_nodes = True
    nodes, links = mat_trim.node_tree.nodes, mat_trim.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = hex_to_linear("#323A4F")
    bsdf.inputs["Metallic"].default_value = 0.88
    bsdf.inputs["Roughness"].default_value = 0.30
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # 3. MAT_Cable_Braided (Roxo/azul escuro + bump procedural de trançado, Roughness 0.65)
    mat_cable = bpy.data.materials.get("MAT_Cable_Braided") or bpy.data.materials.new("MAT_Cable_Braided")
    mat_cable.use_nodes = True
    nodes, links = mat_cable.node_tree.nodes, mat_cable.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = hex_to_linear("#261C48")
    bsdf.inputs["Metallic"].default_value = 0.15
    bsdf.inputs["Roughness"].default_value = 0.65

    coord = nodes.new("ShaderNodeTexCoord")
    w1 = nodes.new("ShaderNodeTexWave")
    w1.wave_type = "BANDS"
    w1.bands_direction = "DIAGONAL"
    w1.inputs["Scale"].default_value = 55.0
    w1.inputs["Distortion"].default_value = 1.5
    links.new(coord.outputs["Object"], w1.inputs["Vector"])

    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.35
    bump.inputs["Distance"].default_value = 0.0012
    links.new(w1.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # 4. MAT_Neon_Cyan (#00F0FF, Emission Strength 10.0)
    mat_cyan = bpy.data.materials.get("MAT_Neon_Cyan") or bpy.data.materials.new("MAT_Neon_Cyan")
    mat_cyan.use_nodes = True
    nodes, links = mat_cyan.node_tree.nodes, mat_cyan.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    c_lin = hex_to_linear("#00F0FF")
    bsdf.inputs["Base Color"].default_value = c_lin
    bsdf.inputs["Roughness"].default_value = 0.15
    bsdf.inputs["Emission"].default_value = c_lin
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 10.0
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # 5. MAT_Neon_Magenta (#FF14BD, Emission Strength 10.0)
    mat_mag = bpy.data.materials.get("MAT_Neon_Magenta") or bpy.data.materials.new("MAT_Neon_Magenta")
    mat_mag.use_nodes = True
    nodes, links = mat_mag.node_tree.nodes, mat_mag.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    m_lin = hex_to_linear("#FF14BD")
    bsdf.inputs["Base Color"].default_value = m_lin
    bsdf.inputs["Roughness"].default_value = 0.15
    bsdf.inputs["Emission"].default_value = m_lin
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 10.0
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # 6. MAT_Pages_Paper (papel cinza-azulado claro com leve brilho ciano interno)
    mat_pages = bpy.data.materials.get("MAT_Pages_Paper") or bpy.data.materials.new("MAT_Pages_Paper")
    mat_pages.use_nodes = True
    nodes, links = mat_pages.node_tree.nodes, mat_pages.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = hex_to_linear("#9EB9D4")
    bsdf.inputs["Metallic"].default_value = 0.05
    bsdf.inputs["Roughness"].default_value = 0.65
    bsdf.inputs["Emission"].default_value = hex_to_linear("#00D8FF")
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 0.12
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # 7. MAT_PCB_Dark (placa PCB interna e chips)
    mat_pcb = bpy.data.materials.get("MAT_PCB_Dark") or bpy.data.materials.new("MAT_PCB_Dark")
    mat_pcb.use_nodes = True
    nodes, links = mat_pcb.node_tree.nodes, mat_pcb.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = hex_to_linear("#101724")
    bsdf.inputs["Metallic"].default_value = 0.45
    bsdf.inputs["Roughness"].default_value = 0.38
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # 8. MAT_Pages_LED (Translúcido + Emission ciano com linhas de código embutidas)
    tex_led = create_led_code_texture()
    mat_led = bpy.data.materials.get("MAT_Pages_LED") or bpy.data.materials.new("MAT_Pages_LED")
    mat_led.use_nodes = True
    mat_led.blend_method = "BLEND"
    mat_led.shadow_method = "NONE"
    mat_led.use_backface_culling = False
    nodes, links = mat_led.node_tree.nodes, mat_led.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.12
    bsdf.inputs["Metallic"].default_value = 0.0
    tex_node = nodes.new("ShaderNodeTexImage")
    tex_node.image = tex_led
    links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(tex_node.outputs["Color"], bsdf.inputs["Emission"])
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 3.8
    links.new(tex_node.outputs["Alpha"], bsdf.inputs["Alpha"])
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # 9. MAT_Hologram_Glyphs (Alpha Blend sem fundo opaco com glifos/código ciano)
    tex_holo = create_hologram_glyphs_texture()
    mat_holo = bpy.data.materials.get("MAT_Hologram_Glyphs") or bpy.data.materials.new("MAT_Hologram_Glyphs")
    mat_holo.use_nodes = True
    mat_holo.blend_method = "BLEND"
    mat_holo.shadow_method = "NONE"
    mat_holo.use_backface_culling = False
    nodes, links = mat_holo.node_tree.nodes, mat_holo.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.10
    tex_node = nodes.new("ShaderNodeTexImage")
    tex_node.image = tex_holo
    links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(tex_node.outputs["Color"], bsdf.inputs["Emission"])
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 6.5
    links.new(tex_node.outputs["Alpha"], bsdf.inputs["Alpha"])
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])


def setup_studio_lighting_and_compositor():
    # Remove coleções/objetos temporários de checkpoint
    tmp_col = bpy.data.collections.get("_TempPreview")
    if tmp_col:
        for obj in list(tmp_col.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.collections.remove(tmp_col)
    for tmp_name in ("_CheckpointCam", "_CheckpointTarget"):
        o = bpy.data.objects.get(tmp_name)
        if o:
            bpy.data.objects.remove(o, do_unlink=True)

    studio_col = get_or_create_collection("06_Studio_Lights")
    for obj in list(studio_col.objects):
        bpy.data.objects.remove(obj, do_unlink=True)

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.08
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.95
    scene.eevee.bloom_intensity = 0.12
    scene.eevee.bloom_radius = 6.0
    scene.eevee.taa_render_samples = 64
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.15

    # Fundo escuro cyberpunk de estúdio
    if scene.world is None:
        scene.world = bpy.data.worlds.new("CyberpunkStudioWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = hex_to_linear("#070B14")
        bg.inputs["Strength"].default_value = 0.65

    # Compositor Glare (FOG_GLOW sutil para brilho neon cinematográfico)
    scene.use_nodes = True
    c_nodes = scene.node_tree.nodes
    c_links = scene.node_tree.links
    c_nodes.clear()
    rl = c_nodes.new("CompositorNodeRLayers")
    glare = c_nodes.new("CompositorNodeGlare")
    glare.glare_type = "FOG_GLOW"
    glare.quality = "HIGH"
    glare.threshold = 1.25
    glare.mix = -0.35
    glare.size = 7
    comp = c_nodes.new("CompositorNodeComposite")
    c_links.new(rl.outputs["Image"], glare.inputs["Image"])
    c_links.new(glare.outputs["Image"], comp.inputs["Image"])

    def add_area(name, loc, rot_deg, energy, size, hex_col):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.size = size
        ld.color = hex_to_linear(hex_col)[:3]
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        studio_col.objects.link(lo)

    # Key light suave + rim lights ciano e magenta + fill frontal
    add_area("Studio_KeyLight",    ( 0.35, -0.45, 0.58), (42, 0,  38), 16.0, 0.50, "#DDE8FF")
    add_area("Studio_RimCyan",     (-0.55,  0.15, 0.32), (66, 0, -105), 14.0, 0.45, "#00E8FF")
    add_area("Studio_RimMagenta",  ( 0.50,  0.35, 0.28), (70, 0,  132), 13.0, 0.45, "#FF22C0")
    add_area("Studio_FillFront",   ( 0.00, -0.58, 0.16), (78, 0,   0),  5.5, 0.60, "#88A4CC")

    # Câmera principal de estúdio
    cam_data = bpy.data.cameras.new("Studio_Camera")
    cam_data.lens = 55
    cam_data.clip_start = 0.005
    cam_data.clip_end = 25.0
    cam_obj = bpy.data.objects.new("Studio_Camera", cam_data)
    cam_obj.location = Vector((-0.26, -0.34, 0.24))
    studio_col.objects.link(cam_obj)

    tgt = bpy.data.objects.new("Studio_CamTarget", None)
    tgt.location = Vector((0.0, 0.0, 0.032))
    studio_col.objects.link(tgt)

    trk = cam_obj.constraints.new(type="TRACK_TO")
    trk.target = tgt
    trk.track_axis = "TRACK_NEGATIVE_Z"
    trk.up_axis = "UP_Y"
    scene.camera = cam_obj
    return cam_obj, tgt


def run_phase5():
    bpy.ops.wm.open_mainfile(filepath=BLEND_OUT)
    setup_materials()
    cam_obj, tgt = setup_studio_lighting_and_compositor()

    scene = bpy.context.scene
    scene.frame_set(1)

    # Salva arquivo final .blend com texturas empacotadas
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[FASE 5] Arquivo final .blend salvo: {BLEND_OUT}")

    # Exporta .glb pronto para jogos/web com materiais, texturas e animação (Frames 1..30)
    # Seleciona todas as coleções do livro + rig (exclui luzes/câmera de estúdio do GLB de jogo)
    bpy.ops.object.select_all(action="DESELECT")
    for col_name in ("01_Covers", "02_Spine_Cables", "03_Pages_LED", "04_Holograms", "05_Rig"):
        col = bpy.data.collections.get(col_name)
        if col:
            for obj in col.objects:
                obj.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=GLB_OUT,
        export_format="GLB",
        use_selection=True,
        export_apply=False,
        export_animations=True,
        export_materials="EXPORT",
        export_image_format="AUTO",
    )
    print(f"[FASE 5] Arquivo final .glb exportado: {GLB_OUT}")

    # Renderiza as 3 imagens finais de apresentação (1280x720, 64 samples EEVEE)
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = "PNG"

    final_shots = [
        ("grimoire_final_closed_34.png",  1, (-0.27, -0.34, 0.23), (0.01, -0.01, 0.032), 54, None),
        ("grimoire_final_spine_side.png", 1, (-0.52,  0.00, 0.032), (-0.11, 0.00, 0.032), 55, 0.34),
        ("grimoire_final_open_34.png",   30, ( 0.00, -0.50, 0.31), (0.00,  0.00, 0.055), 50, None),
    ]

    for fname, frame, cam_loc, tgt_loc, lens, ortho in final_shots:
        scene.frame_set(frame)
        cam_obj.location = Vector(cam_loc)
        tgt.location = Vector(tgt_loc)
        if ortho is not None:
            cam_obj.data.type = "ORTHO"
            cam_obj.data.ortho_scale = ortho
        else:
            cam_obj.data.type = "PERSP"
            cam_obj.data.lens = lens
        out_path = os.path.join(RENDER_DIR, fname)
        scene.render.filepath = out_path
        bpy.ops.render.render(write_still=True)
        print(f"[FINAL RENDER] {out_path}")

    # Deixa câmera no enquadramento 3/4 fechado (Frame 1) ao salvar por último
    scene.frame_set(1)
    cam_obj.data.type = "PERSP"
    cam_obj.data.lens = 54
    cam_obj.location = Vector((-0.27, -0.34, 0.23))
    tgt.location = Vector((0.01, -0.01, 0.032))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)


if __name__ == "__main__":
    run_phase5()
