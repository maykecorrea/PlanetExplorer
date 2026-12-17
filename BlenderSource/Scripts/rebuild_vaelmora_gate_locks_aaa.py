#!/usr/bin/env python3
"""
AAA Sculptural Rebuild for the 3 Vael-Mora Temple Key Lock Pedestals:
  - vm_gate_lock_tree.fbx    (Pedestal da Árvore Ancestral: mármore esculpido + ouro + raízes musgosas + runas esmeralda)
  - vm_gate_lock_serpent.fbx (Pedestal da Serpente Cósmica: coluna estriada + serpente enrolada + cabeça presa no topo + gemas ciano)
  - vm_gate_lock_glob.fbx    (Pedestal do Rei Glob: altar cilíndrico ornamentado + coroa de cristais abissais esmeralda/âmbar)

Produces 100% solid watertight LOD0 + LOD1 meshes (0 holes, 0 floating shards), clean UVs,
and 1024x1024 Cycles-baked PBR maps (*_albedo.jpg, *_normal.jpg, *_mask.png [R=Met, A=Smooth], *_emit.jpg),
preserving exact FBX object names and existing Unity .meta GUIDs.
"""

import os
import math
import uuid
import re
import random
import bpy
import bmesh
import mathutils
import numpy as np

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
MAP_MODEL_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/VaelMora/Map")
MAP_TEX_DIR = os.path.join(REPO, "Game/Assets/Resources/Textures/VaelMora/Map")
QA_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/batch16_qa"
os.makedirs(QA_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False


def make_procedural_mat(name, base_col, dark_col, metallic=0.0, roughness=0.55, noise_scale=14.0, bump_strength=0.18, emit_col=None, emit_strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    texcoord = nt.nodes.new("ShaderNodeTexCoord")
    noise1 = nt.nodes.new("ShaderNodeTexNoise")
    noise1.inputs["Scale"].default_value = noise_scale
    noise1.inputs["Detail"].default_value = 8.0
    noise1.inputs["Roughness"].default_value = 0.65
    nt.links.new(texcoord.outputs["Object"], noise1.inputs["Vector"])

    noise2 = nt.nodes.new("ShaderNodeTexVoronoi")
    noise2.inputs["Scale"].default_value = noise_scale * 0.7
    nt.links.new(texcoord.outputs["Object"], noise2.inputs["Vector"])

    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = 8
    ao.inputs["Distance"].default_value = 0.35

    mix_col = nt.nodes.new("ShaderNodeMix")
    mix_col.data_type = "RGBA"
    mix_col.inputs["A"].default_value = (*dark_col, 1.0)
    mix_col.inputs["B"].default_value = (*base_col, 1.0)
    nt.links.new(noise1.outputs["Fac"], mix_col.inputs["Factor"])

    # Multiply subtle crevice AO into Base Color for carved depth
    ao_mul = nt.nodes.new("ShaderNodeMix")
    ao_mul.data_type = "RGBA"
    ao_mul.blend_type = "MULTIPLY"
    ao_mul.inputs["Factor"].default_value = 0.55
    nt.links.new(mix_col.outputs["Result"], ao_mul.inputs["A"])
    nt.links.new(ao.outputs["Color"], ao_mul.inputs["B"])
    nt.links.new(ao_mul.outputs["Result"], bsdf.inputs["Base Color"])

    bsdf.inputs["Metallic"].default_value = metallic

    # Roughness variation
    rmap = nt.nodes.new("ShaderNodeMapRange")
    rmap.inputs["From Min"].default_value = 0.2
    rmap.inputs["From Max"].default_value = 0.8
    rmap.inputs["To Min"].default_value = max(0.05, roughness - 0.14)
    rmap.inputs["To Max"].default_value = min(0.95, roughness + 0.14)
    nt.links.new(noise1.outputs["Fac"], rmap.inputs["Value"])
    nt.links.new(rmap.outputs["Result"], bsdf.inputs["Roughness"])

    if bump_strength > 0.001:
        bm_mix = nt.nodes.new("ShaderNodeMath")
        bm_mix.operation = "MULTIPLY_ADD"
        bm_mix.inputs[1].default_value = 0.65
        nt.links.new(noise1.outputs["Fac"], bm_mix.inputs[0])
        nt.links.new(noise2.outputs["Distance"], bm_mix.inputs[2])

        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = bump_strength
        bump.inputs["Distance"].default_value = 0.03
        nt.links.new(bm_mix.outputs["Value"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    if emit_col is not None and emit_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = (*emit_col, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emit_strength

    return mat


def create_material_library():
    return {
        "marble": make_procedural_mat(
            "Marble", base_col=(0.76, 0.78, 0.75), dark_col=(0.42, 0.45, 0.43),
            metallic=0.0, roughness=0.58, noise_scale=7.5, bump_strength=0.22
        ),
        "marble_dark": make_procedural_mat(
            "MarbleDark", base_col=(0.48, 0.52, 0.50), dark_col=(0.24, 0.27, 0.27),
            metallic=0.04, roughness=0.64, noise_scale=10.0, bump_strength=0.26
        ),
        "gold": make_procedural_mat(
            "AntiqueGold", base_col=(0.86, 0.68, 0.28), dark_col=(0.50, 0.36, 0.12),
            metallic=0.88, roughness=0.30, noise_scale=14.0, bump_strength=0.14
        ),
        "bark": make_procedural_mat(
            "AncientBark", base_col=(0.24, 0.19, 0.13), dark_col=(0.10, 0.12, 0.07),
            metallic=0.0, roughness=0.82, noise_scale=18.0, bump_strength=0.38
        ),
        "moss": make_procedural_mat(
            "LivingMoss", base_col=(0.18, 0.36, 0.16), dark_col=(0.07, 0.17, 0.07),
            metallic=0.0, roughness=0.85, noise_scale=22.0, bump_strength=0.30
        ),
        "serpent_scale": make_procedural_mat(
            "SerpentScale", base_col=(0.74, 0.77, 0.76), dark_col=(0.38, 0.44, 0.45),
            metallic=0.12, roughness=0.42, noise_scale=26.0, bump_strength=0.34
        ),
        "emit_emerald": make_procedural_mat(
            "EmitEmerald", base_col=(0.22, 0.92, 0.58), dark_col=(0.08, 0.55, 0.36),
            metallic=0.10, roughness=0.18, noise_scale=12.0, bump_strength=0.08,
            emit_col=(0.20, 0.95, 0.58), emit_strength=1.5
        ),
        "emit_cyan": make_procedural_mat(
            "EmitCyan", base_col=(0.16, 0.88, 0.95), dark_col=(0.06, 0.46, 0.58),
            metallic=0.15, roughness=0.15, noise_scale=14.0, bump_strength=0.06,
            emit_col=(0.15, 0.92, 1.00), emit_strength=1.7
        ),
        "crystal_jade": make_procedural_mat(
            "CrystalJade", base_col=(0.38, 0.62, 0.22), dark_col=(0.16, 0.34, 0.10),
            metallic=0.15, roughness=0.22, noise_scale=12.0, bump_strength=0.14,
            emit_col=(0.42, 0.72, 0.18), emit_strength=0.65
        ),
        "crystal_amber": make_procedural_mat(
            "CrystalAmber", base_col=(0.68, 0.62, 0.18), dark_col=(0.34, 0.32, 0.08),
            metallic=0.12, roughness=0.20, noise_scale=14.0, bump_strength=0.10,
            emit_col=(0.75, 0.68, 0.18), emit_strength=0.95
        ),
    }


def add_obj(name, mesh, mat):
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def make_lathe(name, profile_rz, segs, mat, twist_rad=0.0, flute_amp=0.0, flute_count=0, flute_zmin=0.0, flute_zmax=10.0):
    """Create a watertight closed solid of revolution from [(r, z), ...] ordered bottom to top."""
    bm = bmesh.new()
    rings = []
    for r, z in profile_rz:
        ring = []
        t_z = max(0.0, min(1.0, (z - flute_zmin) / max(1e-4, flute_zmax - flute_zmin)))
        in_flute = (flute_zmin < z < flute_zmax) and flute_count > 0
        for i in range(segs):
            ang = (2.0 * math.pi * i / segs) + twist_rad * t_z
            rr = r
            if in_flute:
                # Smooth concave classical fluting
                rr -= flute_amp * max(0.0, math.cos(flute_count * ang))
            v = bm.verts.new((rr * math.cos(ang), rr * math.sin(ang), z))
            ring.append(v)
        rings.append(ring)

    for j in range(len(rings) - 1):
        r0, r1 = rings[j], rings[j + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))

    # Cap bottom and top cleanly (watertight!)
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return add_obj(name, me, mat)


def make_beveled_box(name, size_xyz, loc_xyz, mat, bevel_w=0.03, bevel_segs=2, rot_z=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= size_xyz[0]
        v.co.y *= size_xyz[1]
        v.co.z *= size_xyz[2]
    if bevel_w > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel_w, segments=bevel_segs, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = add_obj(name, me, mat)
    obj.location = loc_xyz
    obj.rotation_euler = (0.0, 0.0, rot_z)
    return obj


def make_tube_along_curve(name, pts_and_radii, mat, ring_segs=14, ridge_amp=0.0):
    """Build a watertight capped organic tube along [(Vector, radius), ...]."""
    bm = bmesh.new()
    rings = []
    n = len(pts_and_radii)
    prev_up = mathutils.Vector((0, 0, 1))
    for k, (pt, rad) in enumerate(pts_and_radii):
        if k == 0:
            tan = (pts_and_radii[1][0] - pt).normalized()
        elif k == n - 1:
            tan = (pt - pts_and_radii[k - 1][0]).normalized()
        else:
            tan = (pts_and_radii[k + 1][0] - pts_and_radii[k - 1][0]).normalized()
        if tan.length < 1e-6:
            tan = mathutils.Vector((0, 0, 1))
        side = tan.cross(prev_up)
        if side.length < 1e-4:
            side = tan.cross(mathutils.Vector((1, 0, 0)))
        side.normalize()
        up = side.cross(tan).normalized()
        prev_up = up

        ring = []
        for i in range(ring_segs):
            ang = 2.0 * math.pi * i / ring_segs
            rr = rad
            if ridge_amp > 0.0:
                rr *= (1.0 + ridge_amp * math.pow(max(0.0, math.cos(ang)), 4.0))
            p = pt + (side * math.cos(ang) + up * math.sin(ang)) * rr
            ring.append(bm.verts.new(p))
        rings.append(ring)

    for j in range(n - 1):
        r0, r1 = rings[j], rings[j + 1]
        for i in range(ring_segs):
            ni = (i + 1) % ring_segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))

    # Smooth tapered end caps
    p_start = pts_and_radii[0][0] - (pts_and_radii[1][0] - pts_and_radii[0][0]).normalized() * (pts_and_radii[0][1] * 0.45)
    v_start = bm.verts.new(p_start)
    for i in range(ring_segs):
        ni = (i + 1) % ring_segs
        bm.faces.new((rings[0][ni], rings[0][i], v_start))

    p_end = pts_and_radii[-1][0] + (pts_and_radii[-1][0] - pts_and_radii[-2][0]).normalized() * (pts_and_radii[-1][1] * 0.45)
    v_end = bm.verts.new(p_end)
    for i in range(ring_segs):
        ni = (i + 1) % ring_segs
        bm.faces.new((rings[-1][i], rings[-1][ni], v_end))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return add_obj(name, me, mat)


def make_crystal_prism(name, height, radius, loc, rot_euler, mat, sides=6):
    """Watertight faceted crystal shard with pyramidal tip."""
    bm = bmesh.new()
    base_ring = []
    mid_ring = []
    top_ring = []
    for i in range(sides):
        ang = 2.0 * math.pi * i / sides
        c, s = math.cos(ang), math.sin(ang)
        base_ring.append(bm.verts.new((radius * 1.12 * c, radius * 1.12 * s, 0.0)))
        mid_ring.append(bm.verts.new((radius * 0.96 * c, radius * 0.96 * s, height * 0.62)))
        top_ring.append(bm.verts.new((radius * 0.72 * c, radius * 0.72 * s, height * 0.80)))
    tip = bm.verts.new((0.0, 0.0, height))
    bm.faces.new(list(reversed(base_ring)))
    for i in range(sides):
        ni = (i + 1) % sides
        bm.faces.new((base_ring[i], base_ring[ni], mid_ring[ni], mid_ring[i]))
        bm.faces.new((mid_ring[i], mid_ring[ni], top_ring[ni], top_ring[i]))
        bm.faces.new((top_ring[i], top_ring[ni], tip))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = add_obj(name, me, mat)
    obj.location = loc
    obj.rotation_euler = rot_euler
    for p in obj.data.polygons:
        p.use_smooth = False  # Crisp crystal facets!
    return obj


def add_keyhole_top_emblem(parts, top_z, mats, emit_mat):
    """Adds a recessed carved gold bezel + glowing crystal keyhole inlay on the top face of any pedestal."""
    # Raised octagonal gold collar framing the keyhole basin
    parts.append(make_lathe(
        "KeyholeCollar",
        [(0.44, top_z - 0.02), (0.44, top_z + 0.045), (0.37, top_z + 0.065), (0.32, top_z + 0.025)],
        segs=24, mat=mats["gold"]
    ))
    # Dark stone inner recess plate
    parts.append(make_lathe(
        "KeyholeBasin",
        [(0.34, top_z - 0.01), (0.34, top_z + 0.032), (0.30, top_z + 0.032)],
        segs=24, mat=mats["marble_dark"]
    ))
    # Glowing keyhole symbol: circular upper core + tapered slot stem (clean silhouette readable from player camera!)
    parts.append(make_lathe(
        "KeyholeCoreGlow",
        [(0.12, top_z + 0.02), (0.12, top_z + 0.058), (0.09, top_z + 0.068), (0.01, top_z + 0.070)],
        segs=20, mat=emit_mat
    ))
    parts[-1].location = (0.0, 0.08, 0.0)
    parts.append(make_beveled_box(
        "KeyholeSlotGlow", (0.11, 0.24, 0.05), (0.0, -0.09, top_z + 0.042), emit_mat, bevel_w=0.015, bevel_segs=2
    ))


def build_tree_pedestal(mats):
    """Pedestal 1: vm_gate_lock_tree (Square/Octagonal Baroque Temple Altar wrapped in gnarled mossy roots & emerald glow)."""
    parts = []
    # Stepped carved marble base plinth (z = 0.00 .. 0.34)
    parts.append(make_beveled_box("Base1", (1.64, 1.64, 0.16), (0, 0, 0.08), mats["marble_dark"], bevel_w=0.03))
    parts.append(make_beveled_box("Base2", (1.42, 1.42, 0.14), (0, 0, 0.22), mats["marble"], bevel_w=0.025))
    parts.append(make_beveled_box("BaseGold", (1.30, 1.30, 0.06), (0, 0, 0.31), mats["gold"], bevel_w=0.015))

    # Main carved square shaft with chamfered corner pilasters & recessed glowing rune panels (z = 0.32 .. 1.72)
    parts.append(make_beveled_box("ShaftCore", (1.06, 1.06, 1.42), (0, 0, 1.02), mats["marble"], bevel_w=0.04))
    # 4 corner pilasters with gold capitals
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(make_beveled_box(
                f"Pilaster_{sx}_{sy}", (0.28, 0.28, 1.40), (sx * 0.48, sy * 0.48, 1.02), mats["marble_dark"], bevel_w=0.025
            ))
            parts.append(make_beveled_box(
                f"PilCap_{sx}_{sy}", (0.33, 0.33, 0.09), (sx * 0.48, sy * 0.48, 1.66), mats["gold"], bevel_w=0.015
            ))
    # 4 recessed gold frames + glowing emerald center runes on each side face
    for ang_deg in (0, 90, 180, 270):
        rad = math.radians(ang_deg)
        nx, ny = math.cos(rad), math.sin(rad)
        parts.append(make_beveled_box(
            f"PanelGold_{ang_deg}", (0.64, 0.07, 0.94), (nx * 0.53, ny * 0.53, 1.02), mats["gold"], bevel_w=0.015, rot_z=rad + math.pi * 0.5
        ))
        parts.append(make_beveled_box(
            f"PanelGlow_{ang_deg}", (0.44, 0.06, 0.72), (nx * 0.55, ny * 0.55, 1.02), mats["emit_emerald"], bevel_w=0.012, rot_z=rad + math.pi * 0.5
        ))

    # Tiered overhanging altar cornice & cap (z = 1.70 .. 2.18)
    parts.append(make_beveled_box("CrownGold", (1.36, 1.36, 0.09), (0, 0, 1.76), mats["gold"], bevel_w=0.018))
    parts.append(make_beveled_box("CrownSlab", (1.52, 1.52, 0.22), (0, 0, 1.92), mats["marble"], bevel_w=0.035))
    parts.append(make_beveled_box("CrownTopRim", (1.34, 1.34, 0.11), (0, 0, 2.08), mats["marble_dark"], bevel_w=0.022))

    add_keyhole_top_emblem(parts, 2.13, mats, mats["emit_emerald"])

    # Sculpted gnarled ancient roots & twisting mossy vines climbing from the floor up all 4 corners!
    rng = random.Random(101)
    for k in range(8):
        base_ang = k * (math.pi * 0.25) + 0.22
        pts = []
        steps = 22
        max_h = 1.45 if k % 2 == 0 else 1.88
        for s in range(steps):
            t = s / float(steps - 1)
            ang = base_ang + t * (1.25 if k % 2 == 0 else -1.15) + 0.18 * math.sin(t * 7.0 + k)
            # Spread wide along the plinth at t=0, hug the shaft tightly as t rises
            r = (0.98 * (1.0 - t) ** 2.2) + (0.64 if t < 0.85 else 0.76) * (1.0 - (1.0 - t) ** 2.2)
            r += 0.04 * math.sin(t * 11.0 + k * 2.0)
            z = max(0.03, t * max_h)
            rad = 0.115 * (1.0 - 0.68 * t) + 0.015 * math.sin(t * 9.0)
            pts.append((mathutils.Vector((r * math.cos(ang), r * math.sin(ang), z)), rad))
        parts.append(make_tube_along_curve(f"Root_{k}", pts, mats["bark"] if k % 3 != 0 else mats["moss"], ring_segs=10, ridge_amp=0.14))

        # Add emerald crystal sap buds nestled in the roots
        mid_pt = pts[len(pts) // 2][0]
        parts.append(make_crystal_prism(
            f"RootBud_{k}", 0.22 + 0.06 * (k % 2), 0.055,
            mid_pt + mathutils.Vector((0, 0, 0.02)),
            (rng.uniform(-0.35, 0.35), rng.uniform(-0.35, 0.35), base_ang),
            mats["emit_emerald"], sides=5
        ))

    return parts


def build_serpent_pedestal(mats):
    """Pedestal 2: vm_gate_lock_serpent (Fluted Ivory-Marble Temple Column coiled by a Sculpted Crystal-Eyed Cosmic Serpent)."""
    parts = []
    # Classical fluted temple column with tiered circular plinth and flared altar bowl (z = 0.00 .. 2.15)
    profile = [
        (0.84, 0.00), (0.84, 0.11), (0.76, 0.16), (0.74, 0.25),
        (0.62, 0.31), (0.58, 0.37),
        (0.49, 0.44), (0.48, 0.75), (0.47, 1.10), (0.48, 1.48), (0.51, 1.68),
        (0.62, 1.76), (0.76, 1.85), (0.82, 1.94), (0.82, 2.08), (0.72, 2.14)
    ]
    parts.append(make_lathe(
        "SerpentColumn", profile, segs=36, mat=mats["marble"],
        flute_amp=0.032, flute_count=12, flute_zmin=0.45, flute_zmax=1.65
    ))

    # Antique gold carved frieze rings at base, waist, and crown lip
    for idx, (r_in, r_out, z0, z1) in enumerate([
        (0.63, 0.77, 0.23, 0.31),
        (0.51, 0.56, 1.66, 1.74),
        (0.76, 0.85, 1.94, 2.04),
    ]):
        parts.append(make_lathe(
            f"GoldBand_{idx}",
            [(r_in, z0), (r_out, z0 + 0.015), (r_out, z1 - 0.015), (r_in, z1)],
            segs=36, mat=mats["gold"]
        ))

    add_keyhole_top_emblem(parts, 2.14, mats, mats["emit_cyan"])

    # Sculpted Cosmic Serpent coiling 2.35 turns tightly around the column from base to crown rim!
    coil_pts = []
    n_steps = 64
    for i in range(n_steps):
        t = i / float(n_steps - 1)
        ang = t * (2.35 * 2.0 * math.pi) - 0.6
        if t < 0.88:
            tn = t / 0.88
            z = 0.14 + tn * 1.68
            # Hug column radius smoothly
            r = 0.74 * (1.0 - tn) ** 2.0 + 0.58 * (1.0 - (1.0 - tn) ** 2.0) + 0.04 * math.sin(tn * math.pi)
            rad = 0.06 + 0.105 * math.sin(min(1.0, tn * 1.4) * math.pi * 0.5)
        else:
            # Smoothly arch over the altar crown rim so the serpent head rests FIRMLY ATTACHED on the rim (ZERO floating!)
            te = (t - 0.88) / 0.12
            z = 1.82 + 0.36 * math.sin(te * math.pi * 0.65)
            r = 0.60 + 0.20 * math.sin(te * math.pi * 0.5) - 0.18 * te * te
            rad = 0.145 * (1.0 - 0.12 * te)
        coil_pts.append((mathutils.Vector((r * math.cos(ang), r * math.sin(ang), z)), rad))

    parts.append(make_tube_along_curve("SerpentBody", coil_pts, mats["serpent_scale"], ring_segs=14, ridge_amp=0.18))

    # Sculpted Serpent Head firmly welded onto the last coil point (resting over the rim, facing outward-forward!)
    head_base = coil_pts[-1][0]
    head_dir = (coil_pts[-1][0] - coil_pts[-3][0]).normalized()
    head_dir.z *= 0.25
    head_dir.normalize()
    side_v = head_dir.cross(mathutils.Vector((0, 0, 1))).normalized()
    up_v = side_v.cross(head_dir).normalized()

    head_pts = [
        (head_base - head_dir * 0.06, 0.135),
        (head_base + head_dir * 0.08 + up_v * 0.03, 0.155),
        (head_base + head_dir * 0.24 + up_v * 0.01, 0.115),
        (head_base + head_dir * 0.38 - up_v * 0.02, 0.058),
    ]
    parts.append(make_tube_along_curve("SerpentHead", head_pts, mats["serpent_scale"], ring_segs=12, ridge_amp=0.12))

    # Golden brow horns + glowing turquoise crystal eyes on the serpent head
    for sgn in (-1.0, 1.0):
        eye_pos = head_base + head_dir * 0.16 + side_v * (sgn * 0.105) + up_v * 0.055
        parts.append(make_crystal_prism(
            f"SerpentEye_{int(sgn)}", 0.08, 0.042, eye_pos,
            (0.4, sgn * 1.1, math.atan2(head_dir.y, head_dir.x)), mats["emit_cyan"], sides=6
        ))
        horn_pts = [
            (head_base + head_dir * 0.04 + side_v * (sgn * 0.09) + up_v * 0.09, 0.045),
            (head_base - head_dir * 0.08 + side_v * (sgn * 0.14) + up_v * 0.18, 0.028),
            (head_base - head_dir * 0.19 + side_v * (sgn * 0.16) + up_v * 0.23, 0.012),
        ]
        parts.append(make_tube_along_curve(f"SerpentHorn_{int(sgn)}", horn_pts, mats["gold"], ring_segs=8))

    # Glowing turquoise crystal dorsal gems inlaid smoothly along the serpent's coiled spine!
    for idx in range(8, n_steps - 6, 6):
        pt, rad = coil_pts[idx]
        out_dir = mathutils.Vector((pt.x, pt.y, 0.0)).normalized()
        gem_pos = pt + out_dir * (rad * 0.82)
        parts.append(make_crystal_prism(
            f"SerpentGem_{idx}", 0.13, 0.055, gem_pos,
            (math.pi * 0.45, 0.0, math.atan2(out_dir.y, out_dir.x) - math.pi * 0.5),
            mats["emit_cyan"], sides=6
        ))

    return parts


def build_glob_pedestal(mats):
    """Pedestal 3: vm_gate_lock_glob (Carved Ancient Drum Altar ringed by Abyssal Jade/Amber Crystal Clusters & Gold Collar)."""
    parts = []
    # Heavy carved temple drum altar with broad stepped circular foundation & ornate upper collar (z = 0.00 .. 2.14)
    profile = [
        (0.92, 0.00), (0.92, 0.14), (0.84, 0.22), (0.76, 0.30),
        (0.64, 0.38), (0.56, 0.56), (0.53, 0.95), (0.55, 1.32),
        (0.66, 1.46), (0.76, 1.56), (0.78, 1.88), (0.82, 1.98), (0.80, 2.08), (0.70, 2.14)
    ]
    parts.append(make_lathe(
        "GlobAltarDrum", profile, segs=36, mat=mats["marble"],
        flute_amp=0.018, flute_count=16, flute_zmin=0.45, flute_zmax=1.35
    ))

    # Ornate antique-gold dual collar bands + 12 sculpted gold medallions around the upper drum (z = 1.54 .. 1.94)
    parts.append(make_lathe(
        "GlobGoldLower", [(0.74, 1.54), (0.82, 1.57), (0.82, 1.63), (0.74, 1.66)], segs=36, mat=mats["gold"]
    ))
    parts.append(make_lathe(
        "GlobGoldUpper", [(0.76, 1.85), (0.84, 1.88), (0.84, 1.95), (0.76, 1.98)], segs=36, mat=mats["gold"]
    ))
    for i in range(12):
        ang = 2.0 * math.pi * i / 12.0
        parts.append(make_beveled_box(
            f"GlobMedallion_{i}", (0.14, 0.08, 0.22),
            (0.79 * math.cos(ang), 0.79 * math.sin(ang), 1.75),
            mats["gold"], bevel_w=0.018, rot_z=ang + math.pi * 0.5
        ))

    add_keyhole_top_emblem(parts, 2.14, mats, mats["crystal_amber"])

    # Ring of sculpted abyssal emerald-jade & glowing amber-gold crystal spires around the base + clinging viscous veins!
    rng = random.Random(303)
    for i in range(16):
        ang = 2.0 * math.pi * i / 16.0 + rng.uniform(-0.08, 0.08)
        r = 0.66 + (0.16 if i % 2 == 0 else 0.04)
        h_c = 0.62 + 0.36 * (i % 3 == 0) + rng.uniform(0.0, 0.22)
        rad_c = 0.105 + 0.045 * (i % 3 == 0)
        tilt_out = 0.14 + 0.16 * (i % 2)
        cmat = mats["crystal_amber"] if (i % 3 == 0) else mats["crystal_jade"]
        # Rotate outward radially
        rx = -math.sin(ang) * tilt_out
        ry = math.cos(ang) * tilt_out
        parts.append(make_crystal_prism(
            f"GlobCrystalMain_{i}", h_c, rad_c,
            (r * math.cos(ang), r * math.sin(ang), 0.06),
            (rx, ry, ang), cmat, sides=6
        ))
        # Secondary side-spire for natural mineral cluster silhouette
        ang2 = ang + 0.16
        parts.append(make_crystal_prism(
            f"GlobCrystalSub_{i}", h_c * 0.58, rad_c * 0.72,
            ((r + 0.10) * math.cos(ang2), (r + 0.10) * math.sin(ang2), 0.02),
            (-math.sin(ang2) * (tilt_out + 0.18), math.cos(ang2) * (tilt_out + 0.18), ang2),
            mats["crystal_jade"], sides=5
        ))

    # Viscous bio-amber tendrils dripping organically down from the upper gold frieze onto the crystals
    for k in range(6):
        ang = 2.0 * math.pi * k / 6.0 + 0.28
        pts = []
        for s in range(12):
            t = s / 11.0
            z = 1.88 - t * 0.95
            r = 0.80 * (1.0 - t) + 0.57 * t + 0.03 * math.sin(t * 6.0)
            a_off = ang + 0.12 * math.sin(t * 5.0 + k)
            rad = 0.055 * (1.0 - 0.45 * t) + 0.025 * (t ** 3)  # bulbous droplet tip!
            pts.append((mathutils.Vector((r * math.cos(a_off), r * math.sin(a_off), z)), rad))
        parts.append(make_tube_along_curve(f"GlobDrip_{k}", pts, mats["crystal_amber"], ring_segs=10))

    return parts


def join_and_unwrap(parts, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name

    # Normalize exact floor at z=0.00 and height to 2.25m
    zs = [v.co.z for v in obj.data.vertices]
    zmin, zmax = min(zs), max(zs)
    h = max(1e-4, zmax - zmin)
    sc = 2.25 / h
    for v in obj.data.vertices:
        v.co.x *= sc
        v.co.y *= sc
        v.co.z = (v.co.z - zmin) * sc
    obj.data.update()

    # Smart UV Project (clean non-overlapping islands for crisp 1K bake!)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60.0), island_margin=0.012, area_weight=1.0, correct_aspect=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def bake_pbr_maps(obj, piece_id):
    """Bake 1024x1024 Albedo, Normal, Roughness, Metallic, and Emission maps using Cycles."""
    res = 1024
    scene = bpy.context.scene
    scene.cycles.samples = 12
    scene.render.bake.use_clear = True
    scene.render.bake.margin = 8
    scene.render.bake.margin_type = "EXTEND"

    def run_bake(bake_type, img_name, is_data=False, pass_filter=None):
        img = bpy.data.images.new(img_name, width=res, height=res, alpha=False)
        img.colorspace_settings.name = "Non-Color" if is_data else "sRGB"
        # Attach active Image Texture node to every material on obj
        tmp_nodes = []
        for mat in obj.data.materials:
            nt = mat.node_tree
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = img
            for n in nt.nodes:
                n.select = False
            tn.select = True
            nt.nodes.active = tn
            tmp_nodes.append((nt, tn))

        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj

        if pass_filter is not None:
            scene.render.bake.use_pass_direct = False
            scene.render.bake.use_pass_indirect = False
            scene.render.bake.use_pass_color = True
            bpy.ops.object.bake(type=bake_type)
        else:
            bpy.ops.object.bake(type=bake_type)

        arr = np.empty(res * res * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        arr = arr.reshape((res, res, 4))

        for nt, tn in tmp_nodes:
            nt.nodes.remove(tn)
        bpy.data.images.remove(img)
        return arr

    # 1. Albedo (Diffuse Color)
    albedo = run_bake("DIFFUSE", f"{piece_id}_alb", is_data=False, pass_filter="COLOR")
    # 2. Normal (Tangent Space)
    normal = run_bake("NORMAL", f"{piece_id}_nrm", is_data=True)
    # 3. Roughness (convert to Smoothness = 1 - Roughness for Unity URP _MetallicGlossMap.A!)
    rough = run_bake("ROUGHNESS", f"{piece_id}_rgh", is_data=True)
    # 4. Emission
    emit = run_bake("EMIT", f"{piece_id}_emt", is_data=False)
    # 5. Metallic (bake via temporary swap of Emission = Metallic on each BSDF!)
    saved_links = []
    for mat in obj.data.materials:
        nt = mat.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        met_val = bsdf.inputs["Metallic"].default_value
        old_ec = tuple(bsdf.inputs["Emission Color"].default_value)
        old_es = bsdf.inputs["Emission Strength"].default_value
        saved_links.append((bsdf, old_ec, old_es))
        bsdf.inputs["Emission Color"].default_value = (met_val, met_val, met_val, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 1.0
    metallic = run_bake("EMIT", f"{piece_id}_met", is_data=True)
    for bsdf, old_ec, old_es in saved_links:
        bsdf.inputs["Emission Color"].default_value = old_ec
        bsdf.inputs["Emission Strength"].default_value = old_es

    # Write images using Blender image saver (preserving existing .meta GUIDs!)
    def save_img(arr_rgba, out_path, fmt, colorspace="sRGB", has_alpha=False):
        img = bpy.data.images.new("_save_tmp", width=res, height=res, alpha=has_alpha)
        img.colorspace_settings.name = colorspace
        img.pixels.foreach_set(np.clip(arr_rgba, 0.0, 1.0).ravel())
        img.filepath_raw = out_path
        img.file_format = fmt
        img.save()
        bpy.data.images.remove(img)

    albedo_path = os.path.join(MAP_TEX_DIR, f"{piece_id}_albedo.jpg")
    normal_path = os.path.join(MAP_TEX_DIR, f"{piece_id}_normal.jpg")
    mask_path = os.path.join(MAP_TEX_DIR, f"{piece_id}_mask.png")
    emit_path = os.path.join(MAP_TEX_DIR, f"{piece_id}_emit.jpg")

    save_img(albedo, albedo_path, "JPEG", "sRGB", False)
    save_img(normal, normal_path, "JPEG", "Non-Color", False)

    # Unity URP _MetallicGlossMap: R=Metallic, G=AO(1), B=0, A=Smoothness(1-Roughness)
    mask = np.zeros((res, res, 4), dtype=np.float32)
    mask[:, :, 0] = metallic[:, :, 0]
    mask[:, :, 1] = 1.0
    mask[:, :, 2] = 0.0
    mask[:, :, 3] = np.clip(1.0 - rough[:, :, 0], 0.05, 0.92)
    save_img(mask, mask_path, "PNG", "Non-Color", True)

    save_img(emit, emit_path, "JPEG", "sRGB", False)
    # Create .meta ONLY if emit file didn't have one (e.g. vm_gate_lock_glob_emit.jpg)
    if not os.path.exists(emit_path + ".meta"):
        tpl = open(os.path.join(MAP_TEX_DIR, "vm_gate_lock_tree_emit.jpg.meta")).read()
        new_guid = uuid.uuid4().hex
        open(emit_path + ".meta", "w").write(re.sub(r"guid: [0-9a-f]{32}", f"guid: {new_guid}", tpl, count=1))
        print(f"  Created new emit meta for {piece_id} guid={new_guid}", flush=True)

    return albedo_path, normal_path, mask_path, emit_path


def make_single_baked_mat(piece_id, albedo_p, normal_p, mask_p, emit_p):
    mat = bpy.data.materials.new(f"Mat_{piece_id}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")

    tex_a = nt.nodes.new("ShaderNodeTexImage")
    tex_a.image = bpy.data.images.load(albedo_p)
    nt.links.new(tex_a.outputs["Color"], bsdf.inputs["Base Color"])

    tex_n = nt.nodes.new("ShaderNodeTexImage")
    tex_n.image = bpy.data.images.load(normal_p)
    tex_n.image.colorspace_settings.name = "Non-Color"
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex_n.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    tex_m = nt.nodes.new("ShaderNodeTexImage")
    tex_m.image = bpy.data.images.load(mask_p)
    tex_m.image.colorspace_settings.name = "Non-Color"
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(tex_m.outputs["Color"], sep.inputs["Color"])
    nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(tex_m.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])

    tex_e = nt.nodes.new("ShaderNodeTexImage")
    tex_e.image = bpy.data.images.load(emit_p)
    nt.links.new(tex_e.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.4
    return mat


def build_and_export_one(piece_id, builder_fn):
    print(f"=== Building {piece_id} ===", flush=True)
    clear_scene()
    mats = create_material_library()
    parts = builder_fn(mats)
    lod0 = join_and_unwrap(parts, f"{piece_id}_LOD0")

    # Verify watertightness
    bm = bmesh.new(); bm.from_mesh(lod0.data)
    bndry = sum(1 for e in bm.edges if e.is_boundary)
    nonm = sum(1 for e in bm.edges if not e.is_manifold)
    tris0 = len(bm.faces)
    bm.free()

    # Bake 1024x1024 PBR maps from multi-material procedural shader
    albedo_p, normal_p, mask_p, emit_p = bake_pbr_maps(lod0, piece_id)

    # Replace multi-materials with single clean baked material (matching Unity ApplyMapPiecePbr)
    baked_mat = make_single_baked_mat(piece_id, albedo_p, normal_p, mask_p, emit_p)
    lod0.data.materials.clear()
    lod0.data.materials.append(baked_mat)

    # Create clean LOD1 (~55% tris)
    lod1 = lod0.copy()
    lod1.data = lod0.data.copy()
    lod1.name = f"{piece_id}_LOD1"
    lod1.data.name = f"{piece_id}_LOD1"
    bpy.context.collection.objects.link(lod1)
    bpy.ops.object.select_all(action="DESELECT")
    lod1.select_set(True)
    bpy.context.view_layer.objects.active = lod1
    dec = lod1.modifiers.new("DecimateLOD1", "DECIMATE")
    dec.ratio = 0.55
    bpy.ops.object.modifier_apply(modifier=dec.name)
    tris1 = len(lod1.data.polygons)

    # Export FBX (LOD0 + LOD1, preserving exact object names & Unity settings)
    fbx_path = os.path.join(MAP_MODEL_DIR, f"{piece_id}.fbx")
    bpy.ops.object.select_all(action="DESELECT")
    lod0.select_set(True)
    lod1.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        bake_anim=False,
    )
    print(f"EXPORTED {piece_id}.fbx | LOD0={tris0} tris, LOD1={tris1} tris, bndry={bndry}, nonm={nonm}", flush=True)


def render_triptych_qa():
    print("=== Rendering Cycles QA Triptych of all 3 Key Pedestals ===", flush=True)
    clear_scene()
    scene = bpy.context.scene
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 640
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("QA")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.05, 0.08, 0.10, 1.0)
    bg.inputs["Strength"].default_value = 0.9

    for name, rot, en, col in [
        ("Key", (48, 0, -32), 3.4, (1.0, 0.96, 0.88)),
        ("Fill", (58, 0, 135), 1.5, (0.60, 0.88, 1.0)),
    ]:
        ld = bpy.data.lights.new(name, "SUN")
        ld.energy = en; ld.color = col
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = tuple(math.radians(a) for a in rot)
        scene.collection.objects.link(lo)

    # Stone temple floor plane
    bpy.ops.mesh.primitive_plane_add(size=20.0, location=(0, 0, 0))
    fl = bpy.context.active_object
    fmat = bpy.data.materials.new("TempleFloor")
    fmat.use_nodes = True
    fmat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.18, 0.22, 0.20, 1.0)
    fmat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.72
    fl.data.materials.append(fmat)

    xs = {"vm_gate_lock_tree": -2.4, "vm_gate_lock_serpent": 0.0, "vm_gate_lock_glob": 2.4}
    for pid, xp in xs.items():
        fbx_p = os.path.join(MAP_MODEL_DIR, f"{pid}.fbx")
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=fbx_p)
        new_objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
        mat = make_single_baked_mat(
            pid,
            os.path.join(MAP_TEX_DIR, f"{pid}_albedo.jpg"),
            os.path.join(MAP_TEX_DIR, f"{pid}_normal.jpg"),
            os.path.join(MAP_TEX_DIR, f"{pid}_mask.png"),
            os.path.join(MAP_TEX_DIR, f"{pid}_emit.jpg"),
        )
        for o in new_objs:
            if "LOD1" in o.name:
                o.hide_render = True
            else:
                o.location.x = xp
                o.data.materials.clear()
                o.data.materials.append(mat)

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 42
    cam_o = bpy.data.objects.new("Cam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o
    cam_o.location = (0.0, -6.2, 3.1)
    cam_o.rotation_euler = (mathutils.Vector((0.0, 0.0, 1.15)) - cam_o.location).to_track_quat("-Z", "Y").to_euler()

    out_p = os.path.join(QA_DIR, "gate_locks_3_aaa_triptych.png")
    scene.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    print(f"RENDERED QA TRIPTYCH: {out_p}", flush=True)


def main():
    build_and_export_one("vm_gate_lock_tree", build_tree_pedestal)
    build_and_export_one("vm_gate_lock_serpent", build_serpent_pedestal)
    build_and_export_one("vm_gate_lock_glob", build_glob_pedestal)
    render_triptych_qa()


if __name__ == "__main__":
    main()
