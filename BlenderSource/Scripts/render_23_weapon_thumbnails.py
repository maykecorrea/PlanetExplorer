"""
Planet Discover — Studio Pure-Black Weapon Thumbnail Renderer (NO Alpha Cutout, Exact 1x1 & 1x2 Ratios!).

Rules from Director:
  1. Pure BLACK studio background (#000000) — NO ugly alpha cutout / jagged edges!
  2. 1-Handed Weapons & Shields (1x1 grid slot) -> 384x384 (1:1 aspect ratio)
  3. 2-Handed Weapons (1x2 grid slots — 2 tall!) -> 256x512 (1:2 vertical aspect ratio, framed upright!)
  4. Base 2D weapons (T1-T3) -> composited cleanly onto pure BLACK #000000 in 1:1 (1H) or 1:2 (2H) without re-cutting!
  5. Generates a clean visual contact sheet + Champions of Norrath 10x8 grid preview!
"""

import os
import math
import bpy
import numpy as np
from mathutils import Vector, Euler

WEAPONS_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\Weapons"
WEAPONS_TEX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\Weapons"
ORIG_2D_DIR = r"D:\Planet Discover\BlenderSource\weapons"
OUT_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\UI\Items"
ARTIFACT_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\4b18585c-b635-413a-8481-4ce0a3115569"

# Exact list of 2-handed weapons (1x2 vertical slots -> 256x512!)
TWO_HANDED_WEAPONS = {
    "void_greatsword",
    "wpn_t4_espada_2m",
    "wpn_t4_lanca_lendaria",
    "wpn_t4_cajado_lendario",
    "wpn_t4_rifle_lendario",
    "wpn_ultra_foice_abissal",
    "wpn_ultra_foice_ampulheta",
    "wpn_leg_grao_arquiteto",
    "wpn_leg_quebradora",
    "wpn_leg_mercenario",
    "wpn_leg_engenheiro",
    "wpn_leg_corsario",
    # Base 2D 2-handed weapons:
    "eq_axe_plasma",
    "eq_aetherstaff",
    "eq_bow_cosmic",
    "eq_rifle_pulse",
}

BASE_2D_WEAPONS = [
    "eq_sword_iron",
    "eq_plasmablade",
    "eq_axe_plasma",
    "eq_bow_cosmic",
    "eq_aetherstaff",
    "eq_rifle_pulse",
    "eq_dual_pistols",
    "eq_hidden_blade",
    "eq_antimatter_orb",
    "eq_spellbook_void",
    "eq_shield_aegis",
]


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def setup_studio(scene, res_x, res_y):
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transparent_max_bounces = 4

    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    # SOLID PURE BLACK BACKGROUND (#000000) — NO alpha cutout!
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.render.image_settings.color_depth = '8'
    scene.render.image_settings.compression = 15

    scene.view_settings.view_transform = 'Filmic'
    scene.view_settings.look = 'Medium High Contrast'
    scene.view_settings.exposure = 0.30

    # World shader: Camera sees PURE BLACK (#000000), while metallic objects still get soft studio reflection!
    world = bpy.data.worlds.new("StudioBlackWorld")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    lp = nt.nodes.new("ShaderNodeLightPath")
    mix = nt.nodes.new("ShaderNodeMixShader")
    bg_cam = nt.nodes.new("ShaderNodeBackground")
    bg_cam.inputs[0].default_value = (0.0, 0.0, 0.0, 1.0)
    bg_cam.inputs[1].default_value = 0.0
    bg_env = nt.nodes.new("ShaderNodeBackground")
    bg_env.inputs[0].default_value = (0.16, 0.20, 0.28, 1.0)
    bg_env.inputs[1].default_value = 0.85
    nt.links.new(lp.outputs["Is Camera Ray"], mix.inputs["Fac"])
    nt.links.new(bg_env.outputs["Background"], mix.inputs[1])
    nt.links.new(bg_cam.outputs["Background"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])

    def add_area_light(name, loc, rot_deg, energy, size, color):
        ld = bpy.data.lights.new(name=name, type='AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name=name, object_data=ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
        return lo

    # Crisp 3-Point Studio Lighting against Pure Black
    add_area_light("KeyLight", (2.6, -2.8, 2.2), (55, 0, 42), 195.0, 2.2, (1.0, 0.96, 0.90))
    add_area_light("RimLight", (-2.6, 2.2, 1.6), (62, 0, -135), 160.0, 2.0, (0.64, 0.88, 1.0))
    add_area_light("FillLight", (-1.8, -2.6, -0.6), (100, 0, -32), 85.0, 3.0, (0.92, 0.95, 1.0))

    cam_data = bpy.data.cameras.new("ThumbCam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = 2.0
    cam_data.clip_start = 0.01
    cam_data.clip_end = 100.0
    cam_obj = bpy.data.objects.new("ThumbCam", cam_data)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = (0.0, -4.5, 0.0)
    cam_obj.rotation_euler = Euler((math.radians(90.0), 0.0, 0.0), 'XYZ')
    scene.camera = cam_obj
    return cam_obj


def attach_shield_nacar_textures(mesh_objs):
    diff_path = os.path.join(WEAPONS_TEX_DIR, "eq_ultra_escudo_nacar_texture_diffuse.png")
    met_path = os.path.join(WEAPONS_TEX_DIR, "eq_ultra_escudo_nacar_texture_metallic.png")
    rough_path = os.path.join(WEAPONS_TEX_DIR, "eq_ultra_escudo_nacar_texture_roughness.png")
    norm_path = os.path.join(WEAPONS_TEX_DIR, "eq_ultra_escudo_nacar_texture_normal.png")
    if not os.path.exists(diff_path):
        return
    mat = bpy.data.materials.new("Mat_EscudoNacar_Studio")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf:
        n_d = nt.nodes.new("ShaderNodeTexImage")
        n_d.image = bpy.data.images.load(diff_path)
        nt.links.new(n_d.outputs["Color"], bsdf.inputs["Base Color"])
        if os.path.exists(met_path):
            n_m = nt.nodes.new("ShaderNodeTexImage")
            n_m.image = bpy.data.images.load(met_path)
            n_m.image.colorspace_settings.name = 'Non-Color'
            nt.links.new(n_m.outputs["Color"], bsdf.inputs["Metallic"])
        if os.path.exists(rough_path):
            n_r = nt.nodes.new("ShaderNodeTexImage")
            n_r.image = bpy.data.images.load(rough_path)
            n_r.image.colorspace_settings.name = 'Non-Color'
            nt.links.new(n_r.outputs["Color"], bsdf.inputs["Roughness"])
        if os.path.exists(norm_path):
            n_n = nt.nodes.new("ShaderNodeTexImage")
            n_n.image = bpy.data.images.load(norm_path)
            n_n.image.colorspace_settings.name = 'Non-Color'
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(n_n.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    for o in mesh_objs:
        o.data.materials.clear()
        o.data.materials.append(mat)


def boost_materials_for_icon(mesh_objs):
    for o in mesh_objs:
        for slot in o.material_slots:
            mat = slot.material
            if not mat or not mat.use_nodes:
                continue
            for n in mat.node_tree.nodes:
                if n.type == 'BSDF_PRINCIPLED':
                    if n.inputs["Metallic"].default_value > 0.85 and not n.inputs["Metallic"].is_linked:
                        n.inputs["Metallic"].default_value = 0.72
                    if n.inputs["Roughness"].default_value < 0.22 and not n.inputs["Roughness"].is_linked:
                        n.inputs["Roughness"].default_value = 0.28
                    break


def compute_world_bounds(mesh_objs):
    xs, ys, zs = [], [], []
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for o in mesh_objs:
        eo = o.evaluated_get(depsgraph)
        me = eo.to_mesh()
        mat = eo.matrix_world
        for v in me.vertices:
            p = mat @ v.co
            xs.append(p.x); ys.append(p.y); zs.append(p.z)
        eo.to_mesh_clear()
    if not xs:
        return Vector((0, 0, 0)), Vector((1, 1, 1))
    mn = Vector((min(xs), min(ys), min(zs)))
    mx = Vector((max(xs), max(ys), max(zs)))
    return (mn + mx) * 0.5, (mx - mn)


def render_weapon(fbx_path, out_png_path):
    base_name = os.path.splitext(os.path.basename(fbx_path))[0].lower()
    is_two_handed = base_name in TWO_HANDED_WEAPONS
    res_x, res_y = (256, 512) if is_two_handed else (384, 384)

    clear_scene()
    scene = bpy.context.scene
    cam = setup_studio(scene, res_x, res_y)

    bpy.ops.import_scene.fbx(filepath=fbx_path, use_image_search=True)
    meshes = [o for o in scene.objects if o.type == 'MESH']
    if not meshes:
        return False

    if "escudo_nacar" in base_name:
        attach_shield_nacar_textures(meshes)
    boost_materials_for_icon(meshes)

    center, size = compute_world_bounds(meshes)
    pivot = bpy.data.objects.new("WeaponPivot", None)
    scene.collection.objects.link(pivot)
    pivot.location = (0, 0, 0)

    roots = [o for o in scene.objects if o.parent is None and o not in (cam, pivot) and o.type != 'LIGHT']
    for r in roots:
        r.location = r.location - center
        r.parent = pivot

    bpy.context.view_layer.update()

    is_shield = "escudo" in base_name
    is_glove = "luva" in base_name
    is_fan = "leques" in base_name

    if is_two_handed:
        # 2-Handed (1x2 vertical): heroic upright framing with subtle 12° tilt to fill 2 slots tall!
        pivot.rotation_euler = Euler((math.radians(8.0), math.radians(-12.0), math.radians(20.0)), 'XYZ')
    elif is_shield:
        pivot.rotation_euler = Euler((math.radians(8.0), math.radians(-10.0), math.radians(18.0)), 'XYZ')
    elif is_glove:
        pivot.rotation_euler = Euler((math.radians(14.0), math.radians(-20.0), math.radians(22.0)), 'XYZ')
    elif is_fan:
        pivot.rotation_euler = Euler((math.radians(8.0), math.radians(-16.0), math.radians(16.0)), 'XYZ')
    else:
        # 1-Handed (1x1 square): bold 36° RPG diagonal fill
        pivot.rotation_euler = Euler((math.radians(10.0), math.radians(-36.0), math.radians(22.0)), 'XYZ')

    bpy.context.view_layer.update()

    c2, s2 = compute_world_bounds(meshes)
    pivot.location = pivot.location - c2
    bpy.context.view_layer.update()

    span_x = max(s2.x, 0.05)
    span_z = max(s2.z, 0.05)

    # Orthographic camera fits longest sensor axis (height for 256x512, width=height for 384x384)
    if is_two_handed:
        aspect = res_x / float(res_y)  # 0.5
        cam.data.ortho_scale = max(span_z * 1.12, (span_x / aspect) * 1.14)
    else:
        cam.data.ortho_scale = max(span_x, span_z) * 1.14

    cam.location = (0.0, -(max(s2.y, 1.0) * 3.0 + 2.5), 0.0)
    scene.render.filepath = out_png_path
    bpy.ops.render.render(write_still=True)
    print(f"RENDERED_BLACK: {base_name}.png ({res_x}x{res_y})")
    return True


def composite_base_2d_weapons_on_black():
    """Places the 11 base 2D weapons cleanly onto pure BLACK #000000 (1:1 for 1H, 1:2 for 2H), no re-cutting!"""
    for name in BASE_2D_WEAPONS:
        src = os.path.join(ORIG_2D_DIR, f"{name}.png")
        if not os.path.exists(src):
            src = os.path.join(OUT_DIR, f"{name}.png")
        if not os.path.exists(src):
            continue

        img = bpy.data.images.load(src)
        sw, sh = img.size
        px = np.array(img.pixels[:], dtype=np.float32).reshape(sh, sw, 4)
        bpy.data.images.remove(img)

        # Composite onto pure BLACK (#000000) preserving every original pixel without harsh cutout!
        alpha = px[..., 3:4]
        rgb_on_black = px[..., :3] * alpha  # black background = 0

        is_2h = name in TWO_HANDED_WEAPONS
        tw, th = (256, 512) if is_2h else (384, 384)

        # Fit original uncut image centered inside target aspect with pure black padding
        scale = min((tw * 0.90) / sw, (th * 0.90) / sh)
        nw = max(1, int(round(sw * scale)))
        nh = max(1, int(round(sh * scale)))

        tmp = bpy.data.images.new("__tmp_2d", width=sw, height=sh, alpha=False)
        rgba_tmp = np.ones((sh, sw, 4), dtype=np.float32)
        rgba_tmp[..., :3] = np.clip(rgb_on_black, 0.0, 1.0)
        tmp.pixels.foreach_set(rgba_tmp.ravel())
        tmp.scale(nw, nh)
        scaled = np.array(tmp.pixels[:], dtype=np.float32).reshape(nh, nw, 4)
        bpy.data.images.remove(tmp)

        canvas = np.zeros((th, tw, 4), dtype=np.float32)
        canvas[..., 3] = 1.0
        x0 = (tw - nw) // 2
        y0 = (th - nh) // 2
        canvas[y0:y0 + nh, x0:x0 + nw, :3] = scaled[..., :3]

        dst = os.path.join(OUT_DIR, f"{name}.png")
        out_img = bpy.data.images.new("__out_2d", width=tw, height=th, alpha=False)
        out_img.pixels.foreach_set(canvas.ravel())
        out_img.filepath_raw = dst
        out_img.file_format = 'PNG'
        out_img.save()
        bpy.data.images.remove(out_img)
        print(f"BASE_2D_BLACK: {name}.png ({tw}x{th})")


def build_norrath_grid_and_weapons_preview():
    """Builds a visual proof showing a real 10x8 grid (Champions of Norrath style) with 1H=1x1 and 2H=1x2 weapons on pure black!"""
    cols, rows = 10, 6
    cell = 92
    pad = 16
    W = cols * cell + pad * 2
    H = rows * cell + pad * 2

    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 0.035; canvas[..., 1] = 0.042; canvas[..., 2] = 0.065; canvas[..., 3] = 1.0

    # Draw empty 10x6 grid cells in the background
    for r in range(rows):
        for c in range(cols):
            x0 = pad + c * cell + 2
            y0 = H - pad - (r + 1) * cell + 2
            cw = cell - 4
            canvas[y0:y0+cw, x0:x0+cw, :3] = [0.06, 0.075, 0.11]
            # Subtle empty slot border
            b = [0.18, 0.22, 0.30]
            canvas[y0:y0+1, x0:x0+cw, :3] = b
            canvas[y0+cw-1:y0+cw, x0:x0+cw, :3] = b
            canvas[y0:y0+cw, x0:x0+1, :3] = b
            canvas[y0:y0+cw, x0+cw-1:x0+cw, :3] = b

    # Place real weapons using exact rules: 1H = 1x1, 2H = 1x2, Shield = 2x2 — ZERO internal grid lines!
    placements = [
        # Row 0-1: Ten 2-Handed Weapons (each 1x2 tall, seamless pure-black slot!)
        ("wpn_leg_grao_arquiteto",    0, 0, 1, 2, [0.95, 0.78, 0.30]),
        ("wpn_leg_quebradora",        1, 0, 1, 2, [0.95, 0.78, 0.30]),
        ("wpn_leg_mercenario",        2, 0, 1, 2, [0.95, 0.78, 0.30]),
        ("wpn_leg_engenheiro",        3, 0, 1, 2, [0.95, 0.78, 0.30]),
        ("wpn_leg_corsario",          4, 0, 1, 2, [0.95, 0.78, 0.30]),
        ("wpn_ultra_foice_ampulheta", 5, 0, 1, 2, [0.88, 0.44, 1.00]),
        ("wpn_ultra_foice_abissal",   6, 0, 1, 2, [0.88, 0.44, 1.00]),
        ("wpn_t4_espada_2m",          7, 0, 1, 2, [0.32, 0.82, 1.00]),
        ("wpn_t4_lanca_lendaria",     8, 0, 1, 2, [0.32, 0.82, 1.00]),
        ("wpn_t4_cajado_lendario",    9, 0, 1, 2, [0.32, 0.82, 1.00]),
        # Row 2: Ten 1-Handed Weapons (each 1x1 square, pure-black slot!)
        ("wpn_leg_paladina_solar",    0, 2, 1, 1, [0.95, 0.78, 0.30]),
        ("wpn_leg_inquisidor",        1, 2, 1, 1, [0.95, 0.78, 0.30]),
        ("wpn_leg_hibrida",           2, 2, 1, 1, [0.95, 0.78, 0.30]),
        ("wpn_leg_gemeos",            3, 2, 1, 1, [0.95, 0.78, 0.30]),
        ("wpn_ultra_espada_lira",     4, 2, 1, 1, [0.88, 0.44, 1.00]),
        ("wpn_ultra_leques_eclipse",  5, 2, 1, 1, [0.88, 0.44, 1.00]),
        ("wpn_ultra_meialua_runica",  6, 2, 1, 1, [0.88, 0.44, 1.00]),
        ("wpn_t4_espada_1m",          7, 2, 1, 1, [0.32, 0.82, 1.00]),
        ("eq_sword_iron",             8, 2, 1, 1, [0.55, 0.62, 0.75]),
        ("eq_plasmablade",            9, 2, 1, 1, [0.35, 0.78, 0.55]),
        # Row 3-4: Remaining 2H weapons (1x2) + Shields (2x2) + 1H items (1x1)
        ("void_greatsword",           0, 3, 1, 2, [0.88, 0.44, 1.00]),
        ("wpn_t4_rifle_lendario",     1, 3, 1, 2, [0.32, 0.82, 1.00]),
        ("eq_axe_plasma",             2, 3, 1, 2, [0.35, 0.78, 0.55]),
        ("eq_bow_cosmic",             3, 3, 1, 2, [0.35, 0.78, 0.55]),
        ("eq_aetherstaff",            4, 3, 1, 2, [0.35, 0.78, 0.55]),
        ("eq_rifle_pulse",            5, 3, 1, 2, [0.35, 0.78, 0.55]),
        ("eq_ultra_escudo_nacar",     6, 3, 2, 2, [0.88, 0.44, 1.00]),
        ("eq_t4_escudo_lendario",     8, 3, 2, 2, [0.32, 0.82, 1.00]),
        # Row 5: Base 1H items (1x1)
        ("eq_dual_pistols",           0, 5, 1, 1, [0.55, 0.62, 0.75]),
        ("eq_hidden_blade",           1, 5, 1, 1, [0.55, 0.62, 0.75]),
        ("eq_antimatter_orb",         2, 5, 1, 1, [0.55, 0.62, 0.75]),
        ("eq_spellbook_void",         3, 5, 1, 1, [0.55, 0.62, 0.75]),
        ("wpn_t4_luva_lendaria",      4, 5, 1, 1, [0.32, 0.82, 1.00]),
        ("eq_shield_aegis",           5, 5, 1, 1, [0.55, 0.62, 0.75]),
    ]

    for name, gx, gy, gw, gh, bcol in placements:
        p = os.path.join(OUT_DIR, f"{name}.png")
        if not os.path.exists(p):
            continue
        bx = pad + gx * cell + 2
        by = H - pad - (gy + gh) * cell + 2
        bw = gw * cell - 4
        bh = gh * cell - 4

        img = bpy.data.images.load(p)
        img.scale(bw, bh)
        px = np.array(img.pixels[:], dtype=np.float32).reshape(bh, bw, 4)
        bpy.data.images.remove(img)

        # Solid pure black unified block (NO inner grid lines!)
        canvas[by:by+bh, bx:bx+bw, :3] = px[..., :3]
        # Crisp outer rarity border only
        canvas[by:by+2, bx:bx+bw, :3] = bcol
        canvas[by+bh-2:by+bh, bx:bx+bw, :3] = bcol
        canvas[by:by+bh, bx:bx+2, :3] = bcol
        canvas[by:by+bh, bx+bw-2:bx+bw, :3] = bcol

    out_png = os.path.join(ARTIFACT_DIR, "weapons_thumbnails_sheet.png")
    out_img = bpy.data.images.new("__preview_grid", width=W, height=H, alpha=False)
    out_img.pixels.foreach_set(canvas.ravel())
    out_img.filepath_raw = out_png
    out_img.file_format = 'PNG'
    out_img.save()
    bpy.data.images.remove(out_img)
    print(f"NORRATH_GRID_PREVIEW_OK -> {out_png} ({W}x{H})")


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    fbxs = sorted([f for f in os.listdir(WEAPONS_DIR) if f.lower().endswith(".fbx")])
    ok = 0
    for f in fbxs:
        src = os.path.join(WEAPONS_DIR, f)
        dst = os.path.join(OUT_DIR, os.path.splitext(f)[0] + ".png")
        if render_weapon(src, dst):
            ok += 1
    composite_base_2d_weapons_on_black()
    build_norrath_grid_and_weapons_preview()
    print(f"DONE_ALL_WEAPONS_PURE_BLACK: {ok}/{len(fbxs)}")


if __name__ == "__main__":
    main()
