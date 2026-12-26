"""
Rebuild kd_crystal_violet.fbx and its 1024x1024 PBR textures in Blender 4.0.2 (v2 AAA).

Replaces the broken Tripo mesh (which had 5,278 isolated floating triangles,
33,566 non-manifold/boundary edges, and black holes in the albedo texture) with a
clean, watertight, manifold, AAA faceted deep-amethyst crystal cathedral cluster
erupting organically from a craggy dark volcanic basalt matrix base.

Outputs (preserving all existing Unity .meta GUIDs):
  - Game/Assets/Resources/Models/EnvironmentKit/Phase1/kd_crystal_violet.fbx
  - Game/Assets/Resources/Textures/EnvironmentKit/Phase1/kd_crystal_violet_albedo.png
  - Game/Assets/Resources/Textures/EnvironmentKit/Phase1/kd_crystal_violet_normal.png
  - Game/Assets/Resources/Textures/EnvironmentKit/Phase1/kd_crystal_violet_metallic.png
"""

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
FBX_OUT = os.path.join(
    REPO_ROOT,
    "Game/Assets/Resources/Models/EnvironmentKit/Phase1/kd_crystal_violet.fbx",
)
TEX_DIR = os.path.join(
    REPO_ROOT,
    "Game/Assets/Resources/Textures/EnvironmentKit/Phase1",
)
ALBEDO_OUT = os.path.join(TEX_DIR, "kd_crystal_violet_albedo.png")
NORMAL_OUT = os.path.join(TEX_DIR, "kd_crystal_violet_normal.png")
METALLIC_OUT = os.path.join(TEX_DIR, "kd_crystal_violet_metallic.png")


def parse_qa_dir():
    if "--" in sys.argv:
        args = sys.argv[sys.argv.index("--") + 1 :]
        for i, a in enumerate(args):
            if a == "--qa-dir" and i + 1 < len(args):
                return args[i + 1]
    return ""


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def create_crystal_prism_bm(
    bm,
    sides,
    radius_base,
    radius_shoulder,
    height_shaft,
    height_tip,
    transform,
    mat_index,
    rng,
    asymmetry=0.14,
    bend=(0.0, 0.0),
    bevel_width=0.008,
):
    """Build a watertight, beveled, naturally asymmetric hexagonal amethyst spire."""
    local = bmesh.new()

    ring_count = 4
    ring_heights = [
        -0.18,
        height_shaft * 0.28,
        height_shaft * 0.66,
        height_shaft,
    ]
    ring_radii_mul = [1.06, 1.02, 0.96, 1.0]

    ang_offsets = []
    rad_muls = []
    for i in range(sides):
        ang = (2.0 * math.pi * i / sides) + rng.uniform(-0.075, 0.075)
        alt = 1.0 + (asymmetry * 0.58 if i % 2 == 0 else -asymmetry * 0.44)
        rad_muls.append(alt * rng.uniform(0.90, 1.10))
        ang_offsets.append(ang)

    rings = []
    for r_idx in range(ring_count):
        z = ring_heights[r_idx]
        t = max(0.0, z / max(height_shaft, 0.001))
        r_base = radius_base * (1.0 - t) + radius_shoulder * t
        r_base *= ring_radii_mul[r_idx]
        if r_idx == 1:
            r_base *= rng.uniform(0.97, 1.03)
        elif r_idx == 2:
            r_base *= rng.uniform(0.95, 1.01)

        bx = bend[0] * (t * t)
        by = bend[1] * (t * t)
        ring = []
        for i in range(sides):
            ang = ang_offsets[i]
            rr = r_base * rad_muls[i]
            zw = z
            if r_idx == ring_count - 1:
                zw += (0.06 * radius_shoulder if i % 2 == 0 else -0.055 * radius_shoulder)
                zw += rng.uniform(-0.03, 0.03) * height_tip
            v = local.verts.new((bx + math.cos(ang) * rr, by + math.sin(ang) * rr, zw))
            ring.append(v)
        rings.append(ring)

    # Bottom cap buried deep inside basalt matrix
    bot_center = local.verts.new((0.0, 0.0, -0.22))
    for i in range(sides):
        j = (i + 1) % sides
        local.faces.new((bot_center, rings[0][j], rings[0][i]))

    for r_idx in range(ring_count - 1):
        r0 = rings[r_idx]
        r1 = rings[r_idx + 1]
        for i in range(sides):
            j = (i + 1) % sides
            local.faces.new((r0[i], r0[j], r1[j], r1[i]))

    # Natural asymmetric quartz termination apex
    apex_off_x = bend[0] + rng.uniform(-0.16, 0.16) * radius_shoulder
    apex_off_y = bend[1] + rng.uniform(-0.16, 0.16) * radius_shoulder
    apex = local.verts.new((apex_off_x, apex_off_y, height_shaft + height_tip))
    top_ring = rings[-1]
    for i in range(sides):
        j = (i + 1) % sides
        local.faces.new((top_ring[i], top_ring[j], apex))

    bmesh.ops.recalc_face_normals(local, faces=local.faces)

    # Crisp chamfered crystal edges catch rim specular highlights cleanly
    sharp_edges = [
        e for e in local.edges
        if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(20.0)
    ]
    if sharp_edges and bevel_width > 0.0:
        bmesh.ops.bevel(
            local,
            geom=sharp_edges,
            offset=bevel_width,
            segments=1,
            affect="EDGES",
            clamp_overlap=True,
            profile=0.5,
        )

    bmesh.ops.recalc_face_normals(local, faces=local.faces)
    bmesh.ops.triangulate(local, faces=local.faces, quad_method="BEAUTY", ngon_method="BEAUTY")

    # Encode height gradient + material mask in vertex color before joining
    # R = local height 0..1, G = per-spire hue shift 0..1, B = 1.0 (crystal)
    spire_var = rng.uniform(0.0, 1.0)
    col_layer = local.loops.layers.color.new("CrystalData")
    max_z = height_shaft + height_tip
    for f in local.faces:
        f.material_index = mat_index
        f.smooth = False
        for loop in f.loops:
            vz = loop.vert.co.z
            h01 = max(0.0, min(1.0, (vz + 0.06) / max(max_z + 0.06, 0.001)))
            loop[col_layer] = (h01, spire_var, 1.0, 1.0)

    bmesh.ops.transform(local, matrix=transform, verts=local.verts)
    dest_col = bm.loops.layers.color.get("CrystalData") or bm.loops.layers.color.new("CrystalData")
    vmap = {v.index: bm.verts.new(v.co) for v in local.verts}
    for f in local.faces:
        nf = bm.faces.new([vmap[v.index] for v in f.verts])
        nf.material_index = f.material_index
        nf.smooth = f.smooth
        for sl, dl in zip(f.loops, nf.loops):
            dl[dest_col] = sl[col_layer]
    local.free()


def add_craggy_basalt_base(bm, rng):
    """Build a sharp, stepped, angular dark volcanic basalt matrix grounded at z = 0."""
    # Main sculpted rock chunk + 3 overlapping angular buttress rocks for craggy silhouette
    chunks = [
        ((0.00, 0.00, 0.00), (0.50, 0.45, 0.25), 0.0),
        ((-0.24, 0.14, 0.00), (0.28, 0.24, 0.18), 0.8),
        ((0.25, -0.10, 0.00), (0.30, 0.22, 0.20), -0.6),
        ((0.02, -0.24, 0.00), (0.25, 0.21, 0.16), 1.4),
    ]
    dest_col = bm.loops.layers.color.get("CrystalData") or bm.loops.layers.color.new("CrystalData")

    for center, scale, yaw in chunks:
        local = bmesh.new()
        bmesh.ops.create_icosphere(local, subdivisions=2, radius=1.0)

        planes = []
        for _ in range(12):
            n = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(0.05, 1.0))).normalized()
            d = rng.uniform(0.55, 0.86)
            planes.append((n, d))

        rot = Matrix.Rotation(yaw, 3, "Z")
        for v in local.verts:
            p = v.co.copy()
            for n, d in planes:
                proj = p.dot(n)
                if proj > d:
                    p -= n * (proj - d) * 0.72
            p.x *= scale[0] * rng.uniform(0.92, 1.08)
            p.y *= scale[1] * rng.uniform(0.92, 1.08)
            p.z *= scale[2] * rng.uniform(0.90, 1.12)
            p = rot @ p
            p += Vector(center)
            # Ground flat cleanly at z = 0
            if p.z < 0.0:
                p.z = 0.0
            v.co = p

        bmesh.ops.recalc_face_normals(local, faces=local.faces)
        bmesh.ops.triangulate(local, faces=local.faces, quad_method="BEAUTY", ngon_method="BEAUTY")

        col_layer = local.loops.layers.color.new("CrystalData")
        max_z = max(v.co.z for v in local.verts)
        for f in local.faces:
            f.material_index = 0
            f.smooth = False
            for loop in f.loops:
                h01 = max(0.0, min(1.0, loop.vert.co.z / max(max_z, 0.001)))
                # B = 0.0 (basalt rock matrix)
                loop[col_layer] = (h01, 0.0, 0.0, 1.0)

        vmap = {v.index: bm.verts.new(v.co) for v in local.verts}
        for f in local.faces:
            nf = bm.faces.new([vmap[v.index] for v in f.verts])
            nf.material_index = 0
            nf.smooth = False
            for sl, dl in zip(f.loops, nf.loops):
                dl[dest_col] = sl[col_layer]
        local.free()


def build_cluster():
    rng = random.Random(20261227)
    bm = bmesh.new()
    bm.loops.layers.color.new("CrystalData")

    add_craggy_basalt_base(bm, rng)

    # 1) Dominant heroic central cathedral spire
    hero_specs = [
        ((0.00, 0.02, 0.14), (3.0, -4.0, 16.0), 6, 0.168, 0.146, 0.72, 0.31, 0.010),
    ]

    # 2) Tightly hugging companion spires (create dramatic tiered silhouette!)
    companion_specs = [
        ((-0.12, 0.08, 0.14), (-7.0, -13.0, 48.0), 6, 0.118, 0.100, 0.56, 0.24, 0.008),
        ((0.14, -0.05, 0.13), (8.0, 15.0, -32.0), 6, 0.112, 0.095, 0.50, 0.23, 0.008),
        ((-0.04, -0.13, 0.13), (16.0, -5.0, 82.0), 6, 0.104, 0.088, 0.44, 0.21, 0.007),
        ((0.07, 0.16, 0.12), (-17.0, 11.0, 138.0), 6, 0.100, 0.084, 0.47, 0.21, 0.007),
    ]

    # 3) Major outward-fanning flanking spires (natural 18..34 deg angles)
    major_specs = [
        ((-0.24, 0.02, 0.11), (-6.0, -29.0, 65.0), 6, 0.105, 0.088, 0.40, 0.20, 0.007),
        ((0.26, 0.04, 0.10), (-12.0, 31.0, 18.0), 6, 0.098, 0.082, 0.37, 0.19, 0.007),
        ((0.17, -0.17, 0.10), (26.0, 22.0, -54.0), 6, 0.090, 0.074, 0.32, 0.17, 0.006),
        ((-0.18, -0.16, 0.10), (25.0, -24.0, 110.0), 6, 0.086, 0.070, 0.30, 0.16, 0.006),
        ((-0.19, 0.21, 0.09), (-26.0, -22.0, 24.0), 6, 0.084, 0.068, 0.32, 0.17, 0.006),
        ((0.19, 0.21, 0.09), (-24.0, 24.0, 152.0), 6, 0.080, 0.064, 0.29, 0.16, 0.006),
    ]

    # 4) Four asymmetric upward-bursting geode sub-clusters (100% pointing UP/OUT, grounded inside rock!)
    sub_clusters = [
        # (center_xy, count, radius_spread, min_tilt, max_tilt, scale_mul)
        ((-0.26, 0.14), 5, 0.08, 18.0, 34.0, 1.00),
        ((0.27, -0.12), 5, 0.08, 20.0, 36.0, 0.95),
        ((-0.02, -0.25), 4, 0.07, 16.0, 32.0, 0.92),
        ((0.12, 0.25), 3, 0.06, 18.0, 30.0, 0.88),
    ]
    pocket_specs = []
    for (cx, cy), cnt, spread, tmin, tmax, sm in sub_clusters:
        out_ang = math.atan2(cy, cx)
        for _ in range(cnt):
            a = out_ang + rng.uniform(-0.80, 0.80)
            d = rng.uniform(0.0, spread)
            px = cx + math.cos(a) * d
            py = cy + math.sin(a) * d
            pz = rng.uniform(0.11, 0.16)
            tilt_rad = math.radians(rng.uniform(tmin, tmax))
            up_dir = Vector((
                math.cos(a) * math.sin(tilt_rad),
                math.sin(a) * math.sin(tilt_rad),
                math.cos(tilt_rad),
            )).normalized()
            rot_align = up_dir.to_track_quat("Z", "Y").to_matrix().to_4x4()
            rot_spin = Matrix.Rotation(rng.uniform(0.0, math.tau), 4, "Z")
            xf = Matrix.Translation((px, py, pz)) @ rot_align @ rot_spin
            pocket_specs.append((xf, sm))

    for pos, euler_deg, sides, rb, rs, hs, ht, bev in hero_specs + companion_specs + major_specs:
        rot = Euler(tuple(math.radians(a) for a in euler_deg), "XYZ").to_matrix().to_4x4()
        xf = Matrix.Translation(Vector(pos)) @ rot
        create_crystal_prism_bm(
            bm, sides, rb, rs, hs, ht, xf, 0, rng,
            asymmetry=rng.uniform(0.11, 0.18),
            bend=(rng.uniform(-0.012, 0.012), rng.uniform(-0.012, 0.012)),
            bevel_width=bev,
        )

    for xf, sm in pocket_specs:
        create_crystal_prism_bm(
            bm, 6,
            rng.uniform(0.036, 0.056) * sm,
            rng.uniform(0.028, 0.045) * sm,
            rng.uniform(0.12, 0.22) * sm,
            rng.uniform(0.07, 0.13) * sm,
            xf, 0, rng,
            asymmetry=rng.uniform(0.10, 0.17),
            bend=(0.0, 0.0),
            bevel_width=0.004,
        )

    # Guarantee zero crystal vertices ever poke beneath the basalt rock underside (z = 0.0)
    col_layer = bm.loops.layers.color.get("CrystalData")
    crystal_verts = set()
    for f in bm.faces:
        if any(loop[col_layer][2] > 0.5 for loop in f.loops):
            for v in f.verts:
                crystal_verts.add(v)
    for v in crystal_verts:
        if v.co.z < 0.015:
            v.co.z = 0.015

    min_z = min(v.co.z for v in bm.verts)
    bmesh.ops.translate(bm, vec=(0.0, 0.0, -min_z), verts=bm.verts)

    mesh = bpy.data.meshes.new("kd_crystal_violet")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("kd_crystal_violet", mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(
        angle_limit=math.radians(52.0),
        island_margin=0.010,
        area_weight=0.2,
        correct_aspect=True,
        scale_to_bounds=False,
    )
    bpy.ops.uv.pack_islands(margin=0.007)
    bpy.ops.object.mode_set(mode="OBJECT")

    bm_chk = bmesh.new()
    bm_chk.from_mesh(mesh)
    isolated = sum(1 for f in bm_chk.faces if all(len(e.link_faces) == 1 for e in f.edges))
    boundary = sum(1 for e in bm_chk.edges if e.is_boundary)
    non_man = sum(1 for e in bm_chk.edges if not e.is_manifold)
    deg = sum(1 for f in bm_chk.faces if f.calc_area() < 1e-8)
    print(f"SCULPTED: verts={len(bm_chk.verts)} faces={len(bm_chk.faces)} boundary={boundary} non_man={non_man} isolated={isolated} deg={deg}")
    bm_chk.free()
    assert boundary == 0 and non_man == 0 and isolated == 0 and deg == 0, "Mesh not watertight!"
    return obj


def build_procedural_shader():
    """
    Deep jewel-like royal amethyst crystal + dark volcanic obsidian-basalt matrix.
    Uses CrystalData vertex color: R=height01, G=per-spire variance, B=1(crystal)|0(rock).
    """
    mat = bpy.data.materials.new("Mat_kd_crystal_violet_bake")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "CrystalData"
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(vcol.outputs["Color"], sep.inputs["Color"])

    tc = nt.nodes.new("ShaderNodeTexCoord")
    geom = nt.nodes.new("ShaderNodeNewGeometry")

    # Deep rich imperial amethyst color ramp (calibrated in linear sRGB so it NEVER washes out!)
    ramp_c = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp_c.color_ramp
    cr.elements[0].position = 0.0
    cr.elements[0].color = (0.018, 0.004, 0.055, 1.0)  # deep obsidian-plum root
    e1 = cr.elements.new(0.28)
    e1.color = (0.068, 0.010, 0.210, 1.0)  # deep imperial indigo-violet
    e2 = cr.elements.new(0.58)
    e2.color = (0.185, 0.025, 0.480, 1.0)  # rich royal amethyst
    e3 = cr.elements.new(0.84)
    e3.color = (0.380, 0.075, 0.720, 1.0)  # vivid electric violet
    cr.elements[1].position = 1.0
    cr.elements[1].color = (0.640, 0.240, 0.900, 1.0)  # luminous orchid apex
    nt.links.new(sep.outputs["Red"], ramp_c.inputs["Fac"])

    # Secondary spire hue shift (some spires slightly warmer magenta-amethyst, others cooler blue-violet)
    alt_ramp = nt.nodes.new("ShaderNodeValToRGB")
    ar = alt_ramp.color_ramp
    ar.elements[0].position = 0.0
    ar.elements[0].color = (0.065, 0.020, 0.280, 1.0)  # sapphire-violet
    ar.elements[1].position = 1.0
    ar.elements[1].color = (0.300, 0.025, 0.420, 1.0)  # royal magenta-amethyst
    nt.links.new(sep.outputs["Green"], alt_ramp.inputs["Fac"])

    mix_var = nt.nodes.new("ShaderNodeMix")
    mix_var.data_type = "RGBA"
    mix_var.blend_type = "OVERLAY"
    mix_var.inputs["Factor"].default_value = 0.34
    nt.links.new(ramp_c.outputs["Color"], mix_var.inputs[6])
    nt.links.new(alt_ramp.outputs["Color"], mix_var.inputs[7])

    # Internal smoky quartz phantom depth (stretched anisotropic 3D noise — NO cell/giraffe pattern!)
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (1.6, 1.6, 5.2)
    nt.links.new(tc.outputs["Object"], mapping.inputs["Vector"])

    noise_c = nt.nodes.new("ShaderNodeTexNoise")
    noise_c.inputs["Scale"].default_value = 4.8
    noise_c.inputs["Detail"].default_value = 5.0
    noise_c.inputs["Roughness"].default_value = 0.58
    noise_c.inputs["Distortion"].default_value = 0.65
    nt.links.new(mapping.outputs["Vector"], noise_c.inputs["Vector"])

    phantom_ramp = nt.nodes.new("ShaderNodeValToRGB")
    phantom_ramp.color_ramp.elements[0].position = 0.32
    phantom_ramp.color_ramp.elements[0].color = (0.04, 0.008, 0.14, 1.0)
    phantom_ramp.color_ramp.elements[1].position = 0.72
    phantom_ramp.color_ramp.elements[1].color = (0.62, 0.22, 0.96, 1.0)
    nt.links.new(noise_c.outputs["Fac"], phantom_ramp.inputs["Fac"])

    mix_phantom = nt.nodes.new("ShaderNodeMix")
    mix_phantom.data_type = "RGBA"
    mix_phantom.blend_type = "SOFT_LIGHT"
    mix_phantom.inputs["Factor"].default_value = 0.52
    nt.links.new(mix_var.outputs[2], mix_phantom.inputs[6])
    nt.links.new(phantom_ramp.outputs["Color"], mix_phantom.inputs[7])

    # Fine horizontal quartz growth striations (subtle & realistic!)
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.wave_type = "BANDS"
    wave.bands_direction = "Z"
    wave.inputs["Scale"].default_value = 28.0
    wave.inputs["Distortion"].default_value = 1.8
    wave.inputs["Detail"].default_value = 2.5
    nt.links.new(tc.outputs["Object"], wave.inputs["Vector"])

    mix_band = nt.nodes.new("ShaderNodeMix")
    mix_band.data_type = "RGBA"
    mix_band.blend_type = "MULTIPLY"
    mix_band.inputs["Factor"].default_value = 0.16
    nt.links.new(mix_phantom.outputs[2], mix_band.inputs[6])
    nt.links.new(wave.outputs["Color"], mix_band.inputs[7])

    # Crisp luminous amethyst bevel edge sheen (from Pointiness)
    pt_ramp = nt.nodes.new("ShaderNodeValToRGB")
    pt_ramp.color_ramp.elements[0].position = 0.515
    pt_ramp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
    pt_ramp.color_ramp.elements[1].position = 0.60
    pt_ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
    nt.links.new(geom.outputs["Pointiness"], pt_ramp.inputs["Fac"])

    edge_mul = nt.nodes.new("ShaderNodeMath")
    edge_mul.operation = "MULTIPLY"
    edge_mul.inputs[1].default_value = 0.58
    nt.links.new(pt_ramp.outputs["Color"], edge_mul.inputs[0])

    mix_edge = nt.nodes.new("ShaderNodeMix")
    mix_edge.data_type = "RGBA"
    mix_edge.blend_type = "MIX"
    mix_edge.inputs[7].default_value = (0.76, 0.42, 1.00, 1.0)
    nt.links.new(edge_mul.outputs["Value"], mix_edge.inputs["Factor"])
    nt.links.new(mix_band.outputs[2], mix_edge.inputs[6])

    # Ambient occlusion grounds crevices between spires cleanly
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = 4
    ao.inputs["Distance"].default_value = 0.22
    ao_map = nt.nodes.new("ShaderNodeMapRange")
    ao_map.inputs["From Min"].default_value = 0.0
    ao_map.inputs["From Max"].default_value = 1.0
    ao_map.inputs["To Min"].default_value = 0.34
    ao_map.inputs["To Max"].default_value = 1.0
    nt.links.new(ao.outputs["AO"], ao_map.inputs["Value"])

    # Dark volcanic obsidian-basalt rock matrix (strong matte contrast against shiny amethyst!)
    noise_r = nt.nodes.new("ShaderNodeTexNoise")
    noise_r.inputs["Scale"].default_value = 15.0
    noise_r.inputs["Detail"].default_value = 7.0
    noise_r.inputs["Roughness"].default_value = 0.72
    nt.links.new(tc.outputs["Object"], noise_r.inputs["Vector"])

    ramp_r = nt.nodes.new("ShaderNodeValToRGB")
    rr = ramp_r.color_ramp
    rr.elements[0].position = 0.26
    rr.elements[0].color = (0.014, 0.013, 0.020, 1.0)  # deep volcanic charcoal
    rm = rr.elements.new(0.62)
    rm.color = (0.036, 0.032, 0.048, 1.0)  # dark basalt slate
    rr.elements[1].position = 0.90
    rr.elements[1].color = (0.072, 0.062, 0.092, 1.0)  # dusted stone ridge
    nt.links.new(noise_r.outputs["Fac"], ramp_r.inputs["Fac"])

    # Faint purple mineral bloom where crystals pierce the rock crown
    stain_fac = nt.nodes.new("ShaderNodeMath")
    stain_fac.operation = "MULTIPLY"
    stain_fac.inputs[1].default_value = 0.45
    nt.links.new(sep.outputs["Red"], stain_fac.inputs[0])

    stain_mix = nt.nodes.new("ShaderNodeMix")
    stain_mix.data_type = "RGBA"
    stain_mix.blend_type = "MIX"
    stain_mix.inputs[7].default_value = (0.095, 0.024, 0.165, 1.0)
    nt.links.new(stain_fac.outputs["Value"], stain_mix.inputs["Factor"])
    nt.links.new(ramp_r.outputs["Color"], stain_mix.inputs[6])

    mix_final_col = nt.nodes.new("ShaderNodeMix")
    mix_final_col.data_type = "RGBA"
    nt.links.new(sep.outputs["Blue"], mix_final_col.inputs["Factor"])
    nt.links.new(stain_mix.outputs[2], mix_final_col.inputs[6])
    nt.links.new(mix_edge.outputs[2], mix_final_col.inputs[7])

    mul_ao = nt.nodes.new("ShaderNodeMix")
    mul_ao.data_type = "RGBA"
    mul_ao.blend_type = "MULTIPLY"
    mul_ao.inputs["Factor"].default_value = 0.88
    nt.links.new(mix_final_col.outputs[2], mul_ao.inputs[6])
    nt.links.new(ao_map.outputs["Result"], mul_ao.inputs[7])
    nt.links.new(mul_ao.outputs[2], bsdf.inputs["Base Color"])

    # Metallic: polished quartz sheen (0.20) vs matte basalt (0.02)
    mix_met = nt.nodes.new("ShaderNodeMapRange")
    mix_met.inputs["From Min"].default_value = 0.0
    mix_met.inputs["From Max"].default_value = 1.0
    mix_met.inputs["To Min"].default_value = 0.02
    mix_met.inputs["To Max"].default_value = 0.20
    nt.links.new(sep.outputs["Blue"], mix_met.inputs["Value"])
    nt.links.new(mix_met.outputs["Result"], bsdf.inputs["Metallic"])

    # Roughness: glassy crystal (0.14) vs rough stone (0.86)
    mix_rough = nt.nodes.new("ShaderNodeMapRange")
    mix_rough.inputs["From Min"].default_value = 0.0
    mix_rough.inputs["From Max"].default_value = 1.0
    mix_rough.inputs["To Min"].default_value = 0.86
    mix_rough.inputs["To Max"].default_value = 0.14
    nt.links.new(sep.outputs["Blue"], mix_rough.inputs["Value"])
    nt.links.new(mix_rough.outputs["Result"], bsdf.inputs["Roughness"])

    # Subtle bump for normal bake (smooth glassy mineral striations + crisp rock grit)
    bump_c = nt.nodes.new("ShaderNodeBump")
    bump_c.inputs["Strength"].default_value = 0.035
    bump_c.inputs["Distance"].default_value = 0.008
    nt.links.new(wave.outputs["Fac"], bump_c.inputs["Height"])

    bump_r = nt.nodes.new("ShaderNodeBump")
    bump_r.inputs["Strength"].default_value = 0.62
    bump_r.inputs["Distance"].default_value = 0.032
    nt.links.new(noise_r.outputs["Fac"], bump_r.inputs["Height"])

    mix_norm = nt.nodes.new("ShaderNodeMix")
    mix_norm.data_type = "VECTOR"
    nt.links.new(sep.outputs["Blue"], mix_norm.inputs["Factor"])
    nt.links.new(bump_r.outputs["Normal"], mix_norm.inputs[4])
    nt.links.new(bump_c.outputs["Normal"], mix_norm.inputs[5])
    nt.links.new(mix_norm.outputs[1], bsdf.inputs["Normal"])

    return mat, mul_ao.outputs[2], mix_met.outputs["Result"], mix_rough.outputs["Result"]


def bake_channel(mat, img_name, size, colorspace, emit_socket, filepath, bake_type="EMIT"):
    img = bpy.data.images.new(img_name, width=size, height=size, alpha=False, float_buffer=False)
    img.colorspace_settings.name = colorspace

    nt = mat.node_tree
    tex_node = nt.nodes.new("ShaderNodeTexImage")
    tex_node.image = img
    for n in nt.nodes:
        n.select = False
    tex_node.select = True
    nt.nodes.active = tex_node

    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    prev_link = out.inputs["Surface"].links[0].from_socket if out.inputs["Surface"].links else None

    if bake_type == "EMIT" and emit_socket is not None:
        emit_node = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(emit_socket, emit_node.inputs["Color"])
        nt.links.new(emit_node.outputs["Emission"], out.inputs["Surface"])
        bpy.ops.object.bake(type="EMIT", margin=8, use_clear=True)
        nt.nodes.remove(emit_node)
        if prev_link is not None:
            nt.links.new(prev_link, out.inputs["Surface"])
    else:
        bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT", margin=8, use_clear=True)

    img.filepath_raw = filepath
    img.file_format = "PNG"
    img.save()
    nt.nodes.remove(tex_node)
    return img


def pack_metallic_smoothness(met_path, rough_path, out_path):
    met_img = bpy.data.images.load(met_path)
    rough_img = bpy.data.images.load(rough_path)
    w, h = met_img.size
    m_px = list(met_img.pixels[:])
    r_px = list(rough_img.pixels[:])
    out_img = bpy.data.images.new("kd_met_smooth", width=w, height=h, alpha=True, float_buffer=False)
    out_img.colorspace_settings.name = "Non-Color"
    buf = [0.0] * (w * h * 4)
    for i in range(0, len(m_px), 4):
        met = max(0.0, min(1.0, m_px[i]))
        rough = max(0.0, min(1.0, r_px[i]))
        buf[i] = met
        buf[i + 1] = met
        buf[i + 2] = met
        buf[i + 3] = 1.0 - rough
    out_img.pixels.foreach_set(buf)
    out_img.filepath_raw = out_path
    out_img.file_format = "PNG"
    out_img.save()
    bpy.data.images.remove(met_img)
    bpy.data.images.remove(rough_img)
    bpy.data.images.remove(out_img)


def make_final_export_material(albedo_path, normal_path, metallic_path):
    mat = bpy.data.materials.new("Mat_kd_crystal_violet")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.image = bpy.data.images.load(albedo_path)
    t_alb.image.colorspace_settings.name = "sRGB"
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    t_met = nt.nodes.new("ShaderNodeTexImage")
    t_met.image = bpy.data.images.load(metallic_path)
    t_met.image.colorspace_settings.name = "Non-Color"
    nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])

    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(t_met.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])

    t_nor = nt.nodes.new("ShaderNodeTexImage")
    t_nor.image = bpy.data.images.load(normal_path)
    t_nor.image.colorspace_settings.name = "Non-Color"
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.inputs["Strength"].default_value = 1.0
    nt.links.new(t_nor.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    # Gentle internal glow ONLY via crystal color (no global Clearcoat on matte basalt!)
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 0.06
    bsdf.inputs["Coat Weight"].default_value = 0.0
    return mat


def render_qa_views(obj, qa_dir):
    if not qa_dir:
        return
    os.makedirs(qa_dir, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = 24
    scene.render.resolution_x = 560
    scene.render.resolution_y = 560
    scene.view_settings.view_transform = "AgX"

    world = bpy.data.worlds.new("QA_World")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.025, 0.032, 0.055, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.45

    bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=0.82, depth=0.04, location=(0, 0, -0.02))
    disc = bpy.context.active_object
    dm = bpy.data.materials.new("QA_Disc")
    dm.use_nodes = True
    db = dm.node_tree.nodes["Principled BSDF"]
    db.inputs["Base Color"].default_value = (0.07, 0.08, 0.11, 1.0)
    db.inputs["Roughness"].default_value = 0.72
    disc.data.materials.append(dm)

    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    ctr = Vector((
        sum(p.x for p in pts) / 8.0,
        sum(p.y for p in pts) / 8.0,
        sum(p.z for p in pts) / 8.0,
    ))

    # Balanced moody lighting so deep amethyst facets sparkle cleanly!
    lights = [
        ("Key", (2.4, -2.5, 2.8), 165.0, (1.0, 0.95, 0.92), 0.55),
        ("Fill", (-2.6, -1.2, 1.6), 70.0, (0.55, 0.65, 1.0), 1.0),
        ("RimViolet", (-0.8, 2.7, 2.3), 220.0, (0.85, 0.35, 1.0), 0.7),
        ("RimCyan", (2.2, 1.9, 1.4), 95.0, (0.55, 0.85, 1.0), 0.65),
    ]
    for name, loc, energy, col, rad in lights:
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.color = col
        ld.size = rad
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (ctr - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lo)

    cam_d = bpy.data.cameras.new("QA_Cam")
    cam_d.lens = 52
    cam = bpy.data.objects.new("QA_Cam", cam_d)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam

    for tag, loc in [
        ("hero", (1.60, -2.02, 1.18)),
        ("back", (-1.75, 1.85, 1.12)),
        ("top", (0.20, -1.00, 2.55)),
    ]:
        cam.location = loc
        cam.rotation_euler = (ctr - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(qa_dir, f"kd_crystal_violet_v2_{tag}.png")
        bpy.ops.render.render(write_still=True)


def main():
    qa_dir = parse_qa_dir()
    reset_scene()
    obj = build_cluster()

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = 8
    scene.render.bake.use_pass_direct = False
    scene.render.bake.use_pass_indirect = False
    scene.render.bake.use_pass_color = True
    scene.render.bake.margin = 8

    bake_mat, albedo_sock, met_sock, rough_sock = build_procedural_shader()
    obj.data.materials.append(bake_mat)

    os.makedirs(TEX_DIR, exist_ok=True)
    tmp_met = "/tmp/kd_crystal_violet_met_raw.png"
    tmp_rough = "/tmp/kd_crystal_violet_rough_raw.png"

    print("Baking albedo...")
    bake_channel(bake_mat, "alb", 1024, "sRGB", albedo_sock, ALBEDO_OUT, "EMIT")
    print("Baking metallic...")
    bake_channel(bake_mat, "met", 1024, "Non-Color", met_sock, tmp_met, "EMIT")
    print("Baking roughness...")
    bake_channel(bake_mat, "rgh", 1024, "Non-Color", rough_sock, tmp_rough, "EMIT")
    print("Baking normal...")
    bake_channel(bake_mat, "nor", 1024, "Non-Color", None, NORMAL_OUT, "NORMAL")

    pack_metallic_smoothness(tmp_met, tmp_rough, METALLIC_OUT)
    for tp in (tmp_met, tmp_rough):
        if os.path.exists(tp):
            os.remove(tp)

    obj.data.materials.clear()
    final_mat = make_final_export_material(ALBEDO_OUT, NORMAL_OUT, METALLIC_OUT)
    obj.data.materials.append(final_mat)

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=True,
        object_types={"MESH"},
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        add_leaf_bones=False,
        path_mode="AUTO",
        embed_textures=False,
    )
    print(f"EXPORTED FBX: {FBX_OUT} ({os.path.getsize(FBX_OUT)} bytes)")

    render_qa_views(obj, qa_dir)


if __name__ == "__main__":
    main()
