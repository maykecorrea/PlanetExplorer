"""
Constrói o modelo 3D real AAA da Coroa de Fogo Solar ('Manto da Coroa Solar' — sol_manto_solar):
  - Game/Assets/Resources/Models/VFX/vfx_solar_fire_crown_3d.fbx
  - Game/Assets/Resources/Textures/VFX/Skills/vfx_solar_fire_crown_albedo.png
  - Game/Assets/Resources/Textures/VFX/Skills/vfx_solar_fire_crown_emissive.png

Geometria estanque (bndry=0, nonm=0):
  1) SolarCrownMetal: aro real dourado chanfrado com molduras duplas, 8 pontas solares
     esculpidas (ponta central frontal mais alta + 7 pontas orbitais) e 8 gemas losango.
  2) SolarCrownFlames: 16 línguas de fogo estilizadas delicadas emergindo suavemente das pontas
     (malha dupla sutil para renderizar fogo translúcido dourado-âmbar sem estourar bloom branco!).

Renderiza também um QA Cycles em 3/4 para validação visual.
"""
import math
import os
import uuid
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
OUT_MODEL_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/VFX")
OUT_TEX_DIR = os.path.join(REPO, "Game/Assets/Resources/Textures/VFX/Skills")
QA_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/batch17_qa"
os.makedirs(OUT_MODEL_DIR, exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)
os.makedirs(QA_DIR, exist_ok=True)

OUT_FBX = os.path.join(OUT_MODEL_DIR, "vfx_solar_fire_crown_3d.fbx")
OUT_ALB = os.path.join(OUT_TEX_DIR, "vfx_solar_fire_crown_albedo.png")
OUT_EMI = os.path.join(OUT_TEX_DIR, "vfx_solar_fire_crown_emissive.png")


def generate_crown_textures():
    """Gera texturas PBR 1K: metade inferior UVs = ouro antigo gravado; metade superior UVs = chama solar âmbar."""
    sz = 1024
    alb = Image.new("RGB", (sz, sz), (214, 162, 64))
    emi = Image.new("RGB", (sz, sz), (0, 0, 0))
    ap = alb.load()
    ep = emi.load()

    for y in range(sz):
        v = 1.0 - y / float(sz - 1)  # v=0 bottom (metal), v=1 top (flames)
        for x in range(sz):
            u = x / float(sz - 1)
            if v < 0.50:
                # Forged antique gold with fine engraved filigree wave & brushed grain
                vn = v / 0.50
                filigree = 0.5 + 0.5 * math.sin(u * math.pi * 16.0) * math.cos(vn * math.pi * 6.0)
                rim = 1.0 if (vn < 0.14 or vn > 0.86) else 0.0
                grain = 0.94 + 0.06 * math.sin(u * 180.0 + vn * 24.0)
                r = int(min(255, (186 + 52 * filigree + 24 * rim) * grain))
                g = int(min(255, (134 + 48 * filigree + 20 * rim) * grain))
                b = int(min(255, (42 + 26 * filigree + 12 * rim) * grain))
                ap[x, y] = (r, g, b)
                # Subtle warm ember glow inside filigree crevices (never blown-out white!)
                glow = max(0.0, (0.45 - filigree) * 1.4) + (0.28 if vn > 0.72 else 0.0)
                ep[x, y] = (int(min(255, glow * 210)), int(min(255, glow * 105)), int(min(255, glow * 18)))
            else:
                # Living solar fire gradient (molten gold root -> rich amber -> deep fiery orange tip)
                fn = (v - 0.50) / 0.50  # 0 at base of flame, 1 at tip
                flick = 0.5 + 0.5 * math.sin(u * math.pi * 12.0 + fn * 8.0)
                r = int(min(255, 255 - fn * 30))
                g = int(min(255, max(38, 212 * (1.0 - fn * 0.72) + 25 * flick)))
                b = int(min(255, max(8, 78 * (1.0 - fn * 0.90))))
                ap[x, y] = (r, g, b)
                # Warm restrained HDR emission (golden orange, zero pure white!)
                fall = max(0.10, (1.0 - fn * 0.78) * (0.82 + 0.18 * flick))
                ep[x, y] = (int(r * fall), int(g * fall * 0.92), int(b * fall * 0.75))

    alb.save(OUT_ALB)
    emi.save(OUT_EMI)
    print(f"Saved crown PBR textures: {OUT_ALB}, {OUT_EMI}")


def make_beveled_circlet(bm, radius=0.22, height=0.056, thick=0.015, segs=48):
    """Cria aro principal fechado (estanque) com perfil chanfrado imperial."""
    # Profile in (r_offset, z) CCW
    prof = [
        (-thick * 0.5, 0.0),
        (thick * 0.5, 0.0),
        (thick * 0.72, height * 0.16),
        (thick * 0.48, height * 0.30),
        (thick * 0.48, height * 0.70),
        (thick * 0.74, height * 0.84),
        (thick * 0.42, height),
        (-thick * 0.42, height),
        (-thick * 0.58, height * 0.80),
        (-thick * 0.58, height * 0.20),
    ]
    rings = []
    for i in range(segs):
        ang = (i / float(segs)) * math.pi * 2.0
        ca, sa = math.cos(ang), math.sin(ang)
        ring = []
        for dr, z in prof:
            rr = radius + dr
            ring.append(bm.verts.new((rr * ca, rr * sa, z)))
        rings.append(ring)

    np_len = len(prof)
    for i in range(segs):
        r0 = rings[i]
        r1 = rings[(i + 1) % segs]
        for j in range(np_len):
            jn = (j + 1) % np_len
            bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))


def add_sculpted_spire(bm, angle, radius, base_z, height, width, thick, lean_out=0.025):
    """Cria uma ponta solar esculpida estanque com chanfro em diamante (sem furos)."""
    ca, sa = math.cos(angle), math.sin(angle)
    rad_dir = Vector((ca, sa, 0.0))
    tan_dir = Vector((-sa, ca, 0.0))
    up_dir = Vector((0.0, 0.0, 1.0))
    base_center = rad_dir * radius + Vector((0.0, 0.0, base_z))

    # 4 cross-section levels from base to tip + sharp apex vertex
    levels = [
        (0.00, width * 0.55, thick * 0.58, 0.0),
        (0.32, width * 0.42, thick * 0.50, lean_out * 0.25),
        (0.68, width * 0.22, thick * 0.34, lean_out * 0.65),
        (0.90, width * 0.08, thick * 0.16, lean_out * 0.90),
    ]
    rings = []
    for t, w, th, out in levels:
        c = base_center + up_dir * (height * t) + rad_dir * out
        # 6-point hexagonal diamond cross-section (sharp front/back ridge!)
        pts = [
            c + tan_dir * w,
            c + tan_dir * (w * 0.42) + rad_dir * th,
            c - tan_dir * (w * 0.42) + rad_dir * th,
            c - tan_dir * w,
            c - tan_dir * (w * 0.42) - rad_dir * th,
            c + tan_dir * (w * 0.42) - rad_dir * th,
        ]
        rings.append([bm.verts.new(p) for p in pts])

    # Cap bottom
    bm.faces.new(list(reversed(rings[0])))
    # Side quads
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for j in range(6):
            jn = (j + 1) % 6
            bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
    # Apex
    apex = bm.verts.new(base_center + up_dir * height + rad_dir * lean_out)
    top_r = rings[-1]
    for j in range(6):
        jn = (j + 1) % 6
        bm.faces.new((top_r[j], top_r[jn], apex))


def add_diamond_gem(bm, angle, radius, z, size=0.014):
    """Pequeno diamante solar encrustado no aro da coroa (octaedro estanque)."""
    ca, sa = math.cos(angle), math.sin(angle)
    rad_dir = Vector((ca, sa, 0.0))
    tan_dir = Vector((-sa, ca, 0.0))
    up_dir = Vector((0.0, 0.0, 1.0))
    c = rad_dir * (radius + 0.011) + Vector((0.0, 0.0, z))
    v_top = bm.verts.new(c + up_dir * (size * 1.35))
    v_bot = bm.verts.new(c - up_dir * (size * 1.35))
    ring = [
        bm.verts.new(c + tan_dir * (size * 0.90)),
        bm.verts.new(c + rad_dir * (size * 0.65)),
        bm.verts.new(c - tan_dir * (size * 0.90)),
        bm.verts.new(c - rad_dir * (size * 0.50)),
    ]
    for j in range(4):
        jn = (j + 1) % 4
        bm.faces.new((ring[j], ring[jn], v_top))
        bm.faces.new((ring[jn], ring[j], v_bot))


def add_flame_tongue(bm, angle, radius, base_z, height, width, twist_rad=0.18, lean_out=0.02):
    """Língua de fogo tridimensional estanque com curvatura orgânica e afilamento suave."""
    ca, sa = math.cos(angle), math.sin(angle)
    rad_dir = Vector((ca, sa, 0.0))
    tan_dir = Vector((-sa, ca, 0.0))
    up_dir = Vector((0.0, 0.0, 1.0))
    base_center = rad_dir * radius + Vector((0.0, 0.0, base_z))

    segs = 6
    rings = []
    for k in range(segs):
        t = k / float(segs)
        w = width * math.sin(t * math.pi * 0.78 + 0.25) * (1.0 - t * 0.65)
        th = max(0.0025, w * 0.28)
        sway = math.sin(t * math.pi * 1.4) * width * 0.45 * (1.0 if twist_rad >= 0 else -1.0)
        out = lean_out * (t ** 1.2)
        c = base_center + up_dir * (height * t) + tan_dir * sway + rad_dir * out
        pts = [
            c + tan_dir * w,
            c + rad_dir * th,
            c - tan_dir * w,
            c - rad_dir * th,
        ]
        rings.append([bm.verts.new(p) for p in pts])

    bm.faces.new(list(reversed(rings[0])))
    for k in range(len(rings) - 1):
        r0, r1 = rings[k], rings[k + 1]
        for j in range(4):
            jn = (j + 1) % 4
            bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
    tip = bm.verts.new(base_center + up_dir * height + tan_dir * (width * 0.18 * (1.0 if twist_rad >= 0 else -1.0)) + rad_dir * (lean_out * 1.1))
    for j in range(4):
        jn = (j + 1) % 4
        bm.faces.new((rings[-1][j], rings[-1][jn], tip))


def assign_cylindrical_uvs(bm, v_min, v_max, z_low, z_high):
    uv_layer = bm.loops.layers.uv.verify()
    span = max(1e-4, z_high - z_low)
    for f in bm.faces:
        for lp in f.loops:
            co = lp.vert.co
            u = (math.atan2(co.y, co.x) / (math.pi * 2.0)) % 1.0
            t = max(0.0, min(1.0, (co.z - z_low) / span))
            v = v_min + (v_max - v_min) * t
            lp[uv_layer].uv = (u, v)


def build_crown_scene():
    generate_crown_textures()
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # Load textures
    img_alb = bpy.data.images.load(OUT_ALB)
    img_emi = bpy.data.images.load(OUT_EMI)

    def make_mat(name, metallic, rough, emi_strength):
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        tex_a = nt.nodes.new("ShaderNodeTexImage")
        tex_a.image = img_alb
        tex_e = nt.nodes.new("ShaderNodeTexImage")
        tex_e.image = img_emi
        nt.links.new(tex_a.outputs["Color"], bsdf.inputs["Base Color"])
        nt.links.new(tex_e.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Emission Strength"].default_value = emi_strength
        return mat

    mat_metal = make_mat("Mat_SolarCrownGold", metallic=0.88, rough=0.24, emi_strength=0.65)
    mat_flame = make_mat("Mat_SolarCrownFlames", metallic=0.0, rough=0.35, emi_strength=2.2)

    # 1) Sculpted Royal Gold Circlet + 8 Spires + 8 Solar Gems
    bm_metal = bmesh.new()
    radius = 0.215
    make_beveled_circlet(bm_metal, radius=radius, height=0.056, thick=0.015, segs=48)
    for i in range(8):
        ang = (i / 8.0) * math.pi * 2.0 - math.pi * 0.5  # i=0 at front (-Y)
        is_front = (i == 0)
        is_major = (i % 2 == 0)
        h = 0.145 if is_front else (0.115 if is_major else 0.082)
        w = 0.044 if is_front else (0.036 if is_major else 0.028)
        lean = 0.026 if is_major else 0.018
        add_sculpted_spire(bm_metal, ang, radius, 0.046, h, w, 0.012, lean_out=lean)
        add_diamond_gem(bm_metal, ang, radius, 0.028, size=0.013 if is_major else 0.010)
    bmesh.ops.recalc_face_normals(bm_metal, faces=bm_metal.faces)
    assign_cylindrical_uvs(bm_metal, 0.02, 0.48, 0.0, 0.195)
    bndry_m = sum(1 for e in bm_metal.edges if e.is_boundary)
    nonm_m = sum(1 for e in bm_metal.edges if not e.is_manifold)

    me_metal = bpy.data.meshes.new("SolarCrownMetal")
    bm_metal.to_mesh(me_metal)
    bm_metal.free()
    obj_metal = bpy.data.objects.new("SolarCrownMetal", me_metal)
    obj_metal.data.materials.append(mat_metal)
    bpy.context.collection.objects.link(obj_metal)

    # 2) Living 3D Solar Flame Tongues rising gently from spires & rim
    bm_flame = bmesh.new()
    for i in range(16):
        ang = (i / 16.0) * math.pi * 2.0 - math.pi * 0.5
        is_spire = (i % 2 == 0)
        is_front = (i == 0)
        base_z = 0.072 if is_spire else 0.052
        fh = 0.155 if is_front else (0.125 if is_spire else 0.088)
        fw = 0.026 if is_spire else 0.020
        twist = 0.22 if (i % 4 < 2) else -0.22
        add_flame_tongue(bm_flame, ang, radius * 0.96, base_z, fh, fw, twist_rad=twist, lean_out=0.022)
    bmesh.ops.recalc_face_normals(bm_flame, faces=bm_flame.faces)
    assign_cylindrical_uvs(bm_flame, 0.52, 0.98, 0.05, 0.23)
    bndry_f = sum(1 for e in bm_flame.edges if e.is_boundary)
    nonm_f = sum(1 for e in bm_flame.edges if not e.is_manifold)

    me_flame = bpy.data.meshes.new("SolarCrownFlames")
    bm_flame.to_mesh(me_flame)
    bm_flame.free()
    obj_flame = bpy.data.objects.new("SolarCrownFlames", me_flame)
    obj_flame.data.materials.append(mat_flame)
    bpy.context.collection.objects.link(obj_flame)

    for ob in (obj_metal, obj_flame):
        for poly in ob.data.polygons:
            poly.use_smooth = (ob == obj_flame)

    print(f"Crown Metal: verts={len(me_metal.vertices)} tris={len(me_metal.polygons)} bndry={bndry_m} nonm={nonm_m}")
    print(f"Crown Flames: verts={len(me_flame.vertices)} tris={len(me_flame.polygons)} bndry={bndry_f} nonm={nonm_f}")
    assert bndry_m == 0 and nonm_m == 0 and bndry_f == 0 and nonm_f == 0, "Crown mesh must be 100% watertight!"

    # Export clean FBX
    bpy.ops.object.select_all(action="DESELECT")
    obj_metal.select_set(True)
    obj_flame.select_set(True)
    bpy.context.view_layer.objects.active = obj_metal
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        path_mode="COPY",
        embed_textures=False,
    )
    print(f"Exported watertight 3D Solar Fire Crown: {OUT_FBX}")

    # Render Cycles QA preview
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.use_denoising = False
    scene.cycles.samples = 32
    scene.render.resolution_x = 640
    scene.render.resolution_y = 640
    scene.world = bpy.data.worlds.new("QAWorld")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.015, 0.018, 0.032, 1.0)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.6

    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 50.0
    cam = bpy.data.objects.new("QACam", cam_d)
    bpy.context.collection.objects.link(cam)
    cam.location = Vector((0.32, -0.78, 0.28))
    direction = Vector((0.0, 0.0, 0.11)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    key_d = bpy.data.lights.new("Key", type="AREA")
    key_d.energy = 18.0
    key_d.color = (1.0, 0.88, 0.68)
    key = bpy.data.objects.new("Key", key_d)
    key.location = Vector((0.6, -0.9, 0.9))
    bpy.context.collection.objects.link(key)

    qa_out = os.path.join(QA_DIR, "solar_fire_crown_3d_qa.png")
    scene.render.filepath = qa_out
    bpy.ops.render.render(write_still=True)
    print(f"Rendered Cycles QA: {qa_out}")


build_crown_scene()
