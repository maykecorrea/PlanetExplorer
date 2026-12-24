"""
Renderiza as 2 cutscenes 3D cinematográficas oficiais do Ato 1 Cósmico ("Proteger a Nave-Mãe")
no Blender 4.0.2 (EEVEE), usando EXCLUSIVAMENTE os modelos FBX e texturas PBR reais do jogo:
  - Nave do jogador (ANU-00): Models/Ships/ship_cosmic_base.fbx
  - Nave-Mãe Planetária:      Models/Ships/Armada/ship_anu_ark_planetary.fbx
  - Caças Inimigos Arconte:   Models/Ships/Armada/ship_archon_void_scythe.fbx
  - Cruzador Arconte:         Models/Ships/Armada/ship_archon_lightning_lance.fbx
  - Planeta Khar-Dûn:         Textures/Planets/planet_6_tex.png

Uso:
  xvfb-run -a blender --background --python BlenderSource/Scripts/render_cosmic_act1_cutscenes.py -- --mode preview
  xvfb-run -a blender --background --python BlenderSource/Scripts/render_cosmic_act1_cutscenes.py -- --mode intro --width 1280 --height 720 --fps 20
  xvfb-run -a blender --background --python BlenderSource/Scripts/render_cosmic_act1_cutscenes.py -- --mode outro --width 1280 --height 720 --fps 20
"""

import argparse
import math
import os
import random
import sys
import time

import bpy
import mathutils


REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RES_ROOT = os.path.join(REPO_ROOT, "Game", "Assets", "Resources")

MODEL_PLAYER = os.path.join(RES_ROOT, "Models", "Ships", "ship_cosmic_base.fbx")
MODEL_ARK = os.path.join(RES_ROOT, "Models", "Ships", "Armada", "ship_anu_ark_planetary.fbx")
MODEL_SCYTHE = os.path.join(RES_ROOT, "Models", "Ships", "Armada", "ship_archon_void_scythe.fbx")
MODEL_LANCE = os.path.join(RES_ROOT, "Models", "Ships", "Armada", "ship_archon_lightning_lance.fbx")

TEX_PLAYER = os.path.join(RES_ROOT, "Textures", "Ships", "ship_cosmic_base")
TEX_ARK = os.path.join(RES_ROOT, "Textures", "Ships", "Armada", "ship_anu_ark_planetary")
TEX_LANCE = os.path.join(RES_ROOT, "Textures", "Ships", "Armada", "ship_archon_lightning_lance")
TEX_KHARDUN = os.path.join(RES_ROOT, "Textures", "Planets", "planet_6_tex.png")

DEFAULT_OUT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/act1_cutscenes"


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--mode", choices=["preview", "intro", "outro"], default="preview")
    p.add_argument("--width", type=int, default=1280)
    p.add_argument("--height", type=int, default=720)
    p.add_argument("--fps", type=int, default=20)
    p.add_argument("--samples", type=int, default=6)
    p.add_argument("--out", default=DEFAULT_OUT_DIR)
    p.add_argument("--duration", type=float, default=9.0)
    return p.parse_args(argv)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_emission_mat(name, color, strength=12.0, alpha=1.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if alpha >= 0.999:
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs["Color"].default_value = (color[0], color[1], color[2], 1.0)
        em.inputs["Strength"].default_value = strength
        nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    else:
        mix = nt.nodes.new("ShaderNodeMixShader")
        tr = nt.nodes.new("ShaderNodeBsdfTransparent")
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs["Color"].default_value = (color[0], color[1], color[2], 1.0)
        em.inputs["Strength"].default_value = strength
        mix.inputs["Fac"].default_value = alpha
        nt.links.new(tr.outputs["BSDF"], mix.inputs[1])
        nt.links.new(em.outputs["Emission"], mix.inputs[2])
        nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
        mat.blend_method = "BLEND"
        mat.shadow_method = "NONE"
    return mat


def make_shield_dome_mat(name, base_col=(0.18, 0.88, 1.0), edge_col=(1.0, 0.84, 0.34)):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    mat.blend_method = "BLEND"
    mat.shadow_method = "NONE"
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    em = nt.nodes.new("ShaderNodeEmission")
    mix = nt.nodes.new("ShaderNodeMixShader")

    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.28

    noise = nt.nodes.new("ShaderNodeTexVoronoi")
    noise.feature = "DISTANCE_TO_EDGE"
    noise.inputs["Scale"].default_value = 18.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (1.0, 1.0, 1.0, 1.0)
    ramp.color_ramp.elements[1].position = 0.08
    ramp.color_ramp.elements[1].color = (0.12, 0.12, 0.12, 1.0)
    nt.links.new(noise.outputs["Distance"], ramp.inputs["Fac"])

    col_mix = nt.nodes.new("ShaderNodeMix")
    col_mix.data_type = "RGBA"
    col_mix.inputs["A"].default_value = (base_col[0], base_col[1], base_col[2], 1.0)
    col_mix.inputs["B"].default_value = (edge_col[0], edge_col[1], edge_col[2], 1.0)
    nt.links.new(lw.outputs["Fresnel"], col_mix.inputs["Factor"])
    nt.links.new(col_mix.outputs["Result"], em.inputs["Color"])

    # Strength animated via value node
    val_strength = nt.nodes.new("ShaderNodeValue")
    val_strength.name = "ShieldIntensity"
    val_strength.outputs[0].default_value = 0.0

    # Combine fresnel * hex pattern — sleek translucent rim, NEVER white-out!
    math_pow = nt.nodes.new("ShaderNodeMath")
    math_pow.operation = "POWER"
    math_pow.inputs[1].default_value = 4.6
    nt.links.new(lw.outputs["Facing"], math_pow.inputs[0])

    math_hex = nt.nodes.new("ShaderNodeMath")
    math_hex.operation = "MULTIPLY_ADD"
    math_hex.inputs[1].default_value = 0.65
    math_hex.inputs[2].default_value = 0.25
    nt.links.new(ramp.outputs["Color"], math_hex.inputs[0])

    math_fac = nt.nodes.new("ShaderNodeMath")
    math_fac.operation = "MULTIPLY"
    nt.links.new(math_pow.outputs["Value"], math_fac.inputs[0])
    nt.links.new(math_hex.outputs["Value"], math_fac.inputs[1])

    math_alpha = nt.nodes.new("ShaderNodeMath")
    math_alpha.operation = "MULTIPLY"
    nt.links.new(math_fac.outputs["Value"], math_alpha.inputs[0])
    nt.links.new(val_strength.outputs[0], math_alpha.inputs[1])

    math_scale_a = nt.nodes.new("ShaderNodeMath")
    math_scale_a.operation = "MULTIPLY"
    math_scale_a.inputs[1].default_value = 0.34
    nt.links.new(math_alpha.outputs["Value"], math_scale_a.inputs[0])

    math_clamp = nt.nodes.new("ShaderNodeClamp")
    nt.links.new(math_scale_a.outputs["Value"], math_clamp.inputs["Value"])

    em_mul = nt.nodes.new("ShaderNodeMath")
    em_mul.operation = "MULTIPLY"
    em_mul.inputs[1].default_value = 2.6
    nt.links.new(val_strength.outputs[0], em_mul.inputs[0])
    nt.links.new(em_mul.outputs["Value"], em.inputs["Strength"])

    nt.links.new(math_clamp.outputs["Result"], mix.inputs["Fac"])
    nt.links.new(tr.outputs["BSDF"], mix.inputs[1])
    nt.links.new(em.outputs["Emission"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    return mat, val_strength


def make_fireball_mat(name):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    mat.blend_method = "BLEND"
    mat.shadow_method = "NONE"
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    em = nt.nodes.new("ShaderNodeEmission")
    mix = nt.nodes.new("ShaderNodeMixShader")

    tc = nt.nodes.new("ShaderNodeTexCoord")
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 4.6
    noise.inputs["Detail"].default_value = 6.0
    nt.links.new(tc.outputs["Object"], noise.inputs["Vector"])

    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.52

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    el0 = ramp.color_ramp.elements[0]
    el0.position = 0.12
    el0.color = (0.35, 0.04, 0.01, 1.0)
    el1 = ramp.color_ramp.elements[1]
    el1.position = 0.72
    el1.color = (1.0, 0.94, 0.74, 1.0)
    e_mid = ramp.color_ramp.elements.new(0.45)
    e_mid.color = (1.0, 0.42, 0.06, 1.0)

    nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], em.inputs["Color"])

    val_fade = nt.nodes.new("ShaderNodeValue")
    val_fade.name = "FireAlpha"
    val_fade.outputs[0].default_value = 1.0

    em_str = nt.nodes.new("ShaderNodeMath")
    em_str.operation = "MULTIPLY"
    em_str.inputs[1].default_value = 5.8
    nt.links.new(val_fade.outputs[0], em_str.inputs[0])
    nt.links.new(em_str.outputs["Value"], em.inputs["Strength"])

    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(lw.outputs["Facing"], inv.inputs[1])

    fac_mul = nt.nodes.new("ShaderNodeMath")
    fac_mul.operation = "MULTIPLY"
    nt.links.new(noise.outputs["Fac"], fac_mul.inputs[0])
    nt.links.new(inv.outputs["Value"], fac_mul.inputs[1])

    fac_alpha = nt.nodes.new("ShaderNodeMath")
    fac_alpha.operation = "MULTIPLY"
    nt.links.new(fac_mul.outputs["Value"], fac_alpha.inputs[0])
    nt.links.new(val_fade.outputs[0], fac_alpha.inputs[1])

    fac_boost = nt.nodes.new("ShaderNodeMath")
    fac_boost.operation = "MULTIPLY"
    fac_boost.inputs[1].default_value = 1.55
    nt.links.new(fac_alpha.outputs["Value"], fac_boost.inputs[0])

    cl = nt.nodes.new("ShaderNodeClamp")
    nt.links.new(fac_boost.outputs["Value"], cl.inputs["Value"])

    nt.links.new(cl.outputs["Result"], mix.inputs["Fac"])
    nt.links.new(tr.outputs["BSDF"], mix.inputs[1])
    nt.links.new(em.outputs["Emission"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    return mat, val_fade


def build_pbr_mat(name, prefix, em_strength=3.6, roughness=0.34):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = roughness
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    alb = prefix + "_albedo.png"
    met = prefix + "_metallic.png"
    nrm = prefix + "_normal.png"
    emi = prefix + "_emissive.png"
    if os.path.exists(alb):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(alb, check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if os.path.exists(met):
        t = nt.nodes.new("ShaderNodeTexImage")
        im = bpy.data.images.load(met, check_existing=True)
        im.colorspace_settings.name = "Non-Color"
        t.image = im
        nt.links.new(t.outputs["Color"], bsdf.inputs["Metallic"])
    if os.path.exists(nrm):
        t = nt.nodes.new("ShaderNodeTexImage")
        im = bpy.data.images.load(nrm, check_existing=True)
        im.colorspace_settings.name = "Non-Color"
        t.image = im
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 0.85
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if os.path.exists(emi):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(emi, check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = em_strength
    return mat


def boost_archon_scythe_mats(obj):
    for slot in obj.material_slots:
        m = slot.material
        if not m or not m.use_nodes:
            continue
        lname = m.name.lower()
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                if "ion" in lname or "corona" in lname:
                    n.inputs["Emission Color"].default_value = (0.95, 0.24, 0.85, 1.0)
                    n.inputs["Emission Strength"].default_value = 8.5
                elif "titanium" in lname:
                    n.inputs["Base Color"].default_value = (0.14, 0.11, 0.22, 1.0)
                    n.inputs["Metallic"].default_value = 0.86
                    n.inputs["Roughness"].default_value = 0.28


def import_ship_template(fbx_path, mat_prefix, em_strength=3.6, name_prefix="Ship"):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    added = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    obj = added[0]
    obj.name = name_prefix
    if mat_prefix:
        mat = build_pbr_mat("Mat_" + name_prefix, mat_prefix, em_strength=em_strength)
        obj.data.materials.clear()
        obj.data.materials.append(mat)
    else:
        boost_archon_scythe_mats(obj)
    return obj


def spawn_ship_instance(template_obj, name, scale=1.0, parent=None):
    rig = bpy.data.objects.new(name + "_Rig", None)
    bpy.context.scene.collection.objects.link(rig)
    rig.scale = (scale, scale, scale)
    if parent:
        rig.parent = parent

    inst = template_obj.copy()
    inst.name = name
    inst.hide_render = False
    inst.hide_viewport = False
    inst.parent = rig
    bpy.context.scene.collection.objects.link(inst)
    return rig, inst


def add_thruster_plume(parent_rig, local_pos, radius=0.055, length=0.45, color=(0.24, 0.90, 1.0), strength=6.5, name="Thruster"):
    bpy.ops.mesh.primitive_cone_add(vertices=14, radius1=radius, radius2=0.006, depth=length, location=(0, 0, 0))
    cone = bpy.context.active_object
    cone.name = name
    # Cone tip points +Z by default -> rotate -90 deg around X so tip points toward +Y (rear exhaust behind ship whose nose is -Y)
    cone.rotation_euler = (math.radians(-90.0), 0.0, 0.0)
    cone.location = (local_pos[0], local_pos[1] + length * 0.45, local_pos[2])
    mat = make_emission_mat(name + "_Mat", color, strength=strength, alpha=0.72)
    cone.data.materials.append(mat)
    cone.parent = parent_rig
    return cone


def setup_space_world(scene):
    world = bpy.data.worlds.new("CosmicSpaceWorld")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Strength"].default_value = 1.0

    tc = nt.nodes.new("ShaderNodeTexCoord")

    # Deep rich cosmic nebula (dark enough so white-gold hulls & lasers pop!)
    noise1 = nt.nodes.new("ShaderNodeTexNoise")
    noise1.inputs["Scale"].default_value = 2.8
    noise1.inputs["Detail"].default_value = 6.0
    noise1.inputs["Roughness"].default_value = 0.62
    nt.links.new(tc.outputs["Generated"], noise1.inputs["Vector"])

    neb_ramp = nt.nodes.new("ShaderNodeValToRGB")
    e0 = neb_ramp.color_ramp.elements[0]
    e0.position = 0.34
    e0.color = (0.001, 0.002, 0.008, 1.0)
    e1 = neb_ramp.color_ramp.elements[1]
    e1.position = 0.80
    e1.color = (0.036, 0.012, 0.068, 1.0)
    emid = neb_ramp.color_ramp.elements.new(0.58)
    emid.color = (0.004, 0.018, 0.048, 1.0)
    nt.links.new(noise1.outputs["Fac"], neb_ramp.inputs["Fac"])

    # Subtle warm cosmic dust band
    noise2 = nt.nodes.new("ShaderNodeTexNoise")
    noise2.inputs["Scale"].default_value = 5.0
    noise2.inputs["Detail"].default_value = 5.0
    nt.links.new(tc.outputs["Generated"], noise2.inputs["Vector"])
    warm_ramp = nt.nodes.new("ShaderNodeValToRGB")
    warm_ramp.color_ramp.elements[0].position = 0.64
    warm_ramp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
    warm_ramp.color_ramp.elements[1].position = 0.88
    warm_ramp.color_ramp.elements[1].color = (0.055, 0.025, 0.012, 1.0)
    nt.links.new(noise2.outputs["Fac"], warm_ramp.inputs["Fac"])

    # Crisp pinpoint stars
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 340.0
    nt.links.new(tc.outputs["Generated"], vor.inputs["Vector"])
    star_ramp = nt.nodes.new("ShaderNodeValToRGB")
    star_ramp.color_ramp.elements[0].position = 0.0
    star_ramp.color_ramp.elements[0].color = (2.0, 2.1, 2.4, 1.0)
    star_ramp.color_ramp.elements[1].position = 0.046
    star_ramp.color_ramp.elements[1].color = (0.0, 0.0, 0.0, 1.0)
    nt.links.new(vor.outputs["Distance"], star_ramp.inputs["Fac"])

    add1 = nt.nodes.new("ShaderNodeMix")
    add1.data_type = "RGBA"
    add1.blend_type = "ADD"
    add1.inputs["Factor"].default_value = 0.72
    nt.links.new(neb_ramp.outputs["Color"], add1.inputs["A"])
    nt.links.new(warm_ramp.outputs["Color"], add1.inputs["B"])

    add2 = nt.nodes.new("ShaderNodeMix")
    add2.data_type = "RGBA"
    add2.blend_type = "ADD"
    add2.inputs["Factor"].default_value = 1.0
    nt.links.new(add1.outputs["Result"], add2.inputs["A"])
    nt.links.new(star_ramp.outputs["Color"], add2.inputs["B"])

    nt.links.new(add2.outputs["Result"], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])


def add_khardun_planet(location=(0, -320, -145), radius=195.0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=32, radius=radius, location=location)
    planet = bpy.context.active_object
    planet.name = "Planet_KharDun"
    planet.rotation_euler = (math.radians(16), math.radians(-12), math.radians(28))
    bpy.ops.object.shade_smooth()

    mat = bpy.data.materials.new("Mat_KharDun")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.88
    if os.path.exists(TEX_KHARDUN):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(TEX_KHARDUN, check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (0.64, 0.28, 0.14, 1.0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    planet.data.materials.append(mat)

    # Subtle glowing atmospheric limb
    bpy.ops.mesh.primitive_uv_sphere_add(segments=40, ring_count=26, radius=radius * 1.032, location=location)
    atmo = bpy.context.active_object
    atmo.name = "Planet_KharDun_Atmo"
    bpy.ops.object.shade_smooth()
    amat = bpy.data.materials.new("Mat_KharDun_Atmo")
    amat.use_nodes = True
    amat.blend_method = "BLEND"
    amat.shadow_method = "NONE"
    nt = amat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (0.98, 0.56, 0.26, 1.0)
    em.inputs["Strength"].default_value = 2.8
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.34
    pw = nt.nodes.new("ShaderNodeMath")
    pw.operation = "POWER"
    pw.inputs[1].default_value = 4.2
    nt.links.new(lw.outputs["Facing"], pw.inputs[0])
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = 0.72
    nt.links.new(pw.outputs["Value"], mul.inputs[0])
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(mul.outputs["Value"], mix.inputs["Fac"])
    nt.links.new(tr.outputs["BSDF"], mix.inputs[1])
    nt.links.new(em.outputs["Emission"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    atmo.data.materials.append(amat)
    return planet


def add_lighting(scene):
    # Warm golden sun key
    sun_d = bpy.data.lights.new("SunKey", type="SUN")
    sun_d.energy = 4.8
    sun_d.color = (1.0, 0.92, 0.78)
    sun = bpy.data.objects.new("SunKey", sun_d)
    sun.rotation_euler = (math.radians(58), math.radians(10), math.radians(42))
    scene.collection.objects.link(sun)

    # Cool cyan rim
    rim_d = bpy.data.lights.new("CyanRim", type="SUN")
    rim_d.energy = 2.0
    rim_d.color = (0.38, 0.76, 1.0)
    rim = bpy.data.objects.new("CyanRim", rim_d)
    rim.rotation_euler = (math.radians(-42), math.radians(-18), math.radians(-140))
    scene.collection.objects.link(rim)

    # Soft bounce from Khar-Dûn
    fill_d = bpy.data.lights.new("PlanetBounce", type="SUN")
    fill_d.energy = 1.05
    fill_d.color = (0.95, 0.48, 0.25)
    fill = bpy.data.objects.new("PlanetBounce", fill_d)
    fill.rotation_euler = (math.radians(118), math.radians(0), math.radians(-20))
    scene.collection.objects.link(fill)


def add_ark_thrusters(ark_rig):
    # 6 stern engine bells on ship_anu_ark_planetary (+Y rear)
    offsets = [
        (-0.24, 0.92, -0.02), (0.0, 0.94, 0.08), (0.24, 0.92, -0.02),
        (-0.24, 0.92, -0.18), (0.0, 0.94, -0.14), (0.24, 0.92, -0.18),
    ]
    for i, pos in enumerate(offsets):
        add_thruster_plume(ark_rig, pos, radius=0.052, length=0.38, color=(0.24, 0.90, 1.0), strength=5.5, name=f"ArkEng_{i}")


def set_rig_visible(rig, visible):
    rig.hide_render = not visible
    rig.hide_viewport = not visible
    for ch in rig.children_recursive:
        ch.hide_render = not visible
        ch.hide_viewport = not visible


def add_player_thrusters(player_rig):
    # 4 cyan ion thrusters hugging the real nozzles on ship_cosmic_base (+Y rear)
    offsets = [
        (-0.15, 0.85, -0.02), (0.15, 0.85, -0.02),
        (-0.27, 0.78, -0.10), (0.27, 0.78, -0.10),
    ]
    for i, pos in enumerate(offsets):
        add_thruster_plume(player_rig, pos, radius=0.048, length=0.48, color=(0.20, 0.88, 1.0), strength=6.5, name=f"PlayerEng_{i}")


def add_scythe_thrusters(rig):
    for i, x in enumerate((-0.24, 0.24)):
        add_thruster_plume(rig, (x, 0.72, 0.02), radius=0.048, length=0.38, color=(0.90, 0.24, 1.0), strength=6.5, name=f"ScytheEng_{i}")


def add_lance_thrusters(rig):
    for i, pos in enumerate(((-0.16, 0.92, 0.04), (0.16, 0.92, 0.04), (-0.16, 0.92, -0.14), (0.16, 0.92, -0.14))):
        add_thruster_plume(rig, pos, radius=0.045, length=0.40, color=(1.0, 0.20, 0.42), strength=6.5, name=f"LanceEng_{i}")


def orient_obj_along(obj, forward_vec, bank_deg=0.0):
    # Local -Y is ship nose, +Z is ship up
    f = forward_vec.normalized()
    quat = f.to_track_quat("-Y", "Z")
    if abs(bank_deg) > 1e-4:
        roll = mathutils.Quaternion(f, math.radians(bank_deg))
        quat = roll @ quat
    obj.rotation_euler = quat.to_euler()


def point_camera_at(cam, loc, target, roll_deg=0.0):
    cam.location = loc
    d = mathutils.Vector(target) - mathutils.Vector(loc)
    q = d.to_track_quat("-Z", "Y")
    if abs(roll_deg) > 1e-4:
        q = mathutils.Quaternion(d.normalized(), math.radians(roll_deg)) @ q
    cam.rotation_euler = q.to_euler()


def create_laser_bolt(name, mat, radius=0.11, length=7.5):
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=radius, depth=length, location=(0, 0, 0))
    b = bpy.context.active_object
    b.name = name
    b.data.materials.append(mat)
    return b


def place_beam(bolt_obj, p0, p1, active=True, radius_scale=1.0):
    if not active:
        bolt_obj.hide_render = True
        bolt_obj.location = (0, 0, -5000)
        return
    bolt_obj.hide_render = False
    v = p1 - p0
    L = max(0.05, v.length)
    bolt_obj.location = (p0 + p1) * 0.5
    bolt_obj.rotation_euler = v.to_track_quat("Z", "Y").to_euler()
    bolt_obj.scale = (radius_scale, radius_scale, L / 7.5)


def create_ring(name, major_r, minor_r, mat):
    bpy.ops.mesh.primitive_torus_add(major_segments=48, minor_segments=12, major_radius=major_r, minor_radius=minor_r, location=(0, 0, 0))
    r = bpy.context.active_object
    r.name = name
    r.data.materials.append(mat)
    return r


def create_fireball(name):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=1.0, location=(0, 0, -5000))
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.shade_smooth()
    mat, val = make_fireball_mat(name + "_Mat")
    o.data.materials.append(mat)
    return o, val


def update_fireball(obj, val_node, pos, progress01, max_radius):
    if progress01 <= 0.0 or progress01 >= 1.0:
        obj.hide_render = True
        obj.location = (0, 0, -5000)
        return
    obj.hide_render = False
    obj.location = pos
    ease = 1.0 - (1.0 - progress01) ** 3
    rad = max(0.2, max_radius * (0.20 + 0.95 * ease))
    obj.scale = (rad, rad, rad)
    fade = (1.0 - progress01) ** 1.35 if progress01 > 0.2 else (progress01 / 0.2)
    val_node.outputs[0].default_value = max(0.0, fade * 1.15)


def configure_eevee(scene, width, height, samples):
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = samples
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 1.85
    scene.eevee.bloom_intensity = 0.055
    scene.eevee.bloom_radius = 4.6
    scene.eevee.use_gtao = False
    scene.eevee.use_ssr = False
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.22
    scene.render.image_settings.file_format = "PNG"


def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / max(1e-6, b - a)))
    return t * t * (3.0 - 2.0 * t)


def build_common_scene(args):
    clear_scene()
    scene = bpy.context.scene
    configure_eevee(scene, args.width, args.height, args.samples)
    setup_space_world(scene)
    add_lighting(scene)
    add_khardun_planet(location=(145, 390, -148), radius=165.0)

    # Import base templates (then hide template originals)
    t_ark = import_ship_template(MODEL_ARK, TEX_ARK, em_strength=2.2, name_prefix="T_Ark")
    t_player = import_ship_template(MODEL_PLAYER, TEX_PLAYER, em_strength=2.0, name_prefix="T_Player")
    t_scythe = import_ship_template(MODEL_SCYTHE, None, em_strength=3.0, name_prefix="T_Scythe")
    t_lance = import_ship_template(MODEL_LANCE, TEX_LANCE, em_strength=2.6, name_prefix="T_Lance")
    for t in (t_ark, t_player, t_scythe, t_lance):
        t.hide_render = True
        t.hide_viewport = True

    ark_rig, _ = spawn_ship_instance(t_ark, "Ark_Mothership", scale=26.0)
    ark_rig.location = (0.0, 0.0, 0.0)
    add_ark_thrusters(ark_rig)

    player_rig, _ = spawn_ship_instance(t_player, "Player_ANU00", scale=2.95)
    add_player_thrusters(player_rig)

    # Mothership shield dome
    bpy.ops.mesh.primitive_uv_sphere_add(segments=44, ring_count=28, radius=1.0, location=(0, 0, 0))
    shield_obj = bpy.context.active_object
    shield_obj.name = "Ark_Shield_Dome"
    shield_obj.scale = (27.5, 31.0, 15.2)
    bpy.ops.object.shade_smooth()
    shield_mat, shield_strength_node = make_shield_dome_mat("Mat_Ark_Shield")
    shield_obj.data.materials.append(shield_mat)

    # Enemy squadron: 6 Void Scythes + 2 Lightning Lances
    scythes = []
    for i in range(6):
        r, _ = spawn_ship_instance(t_scythe, f"Enemy_Scythe_{i}", scale=2.95)
        add_scythe_thrusters(r)
        scythes.append(r)

    lances = []
    for i in range(2):
        r, _ = spawn_ship_instance(t_lance, f"Enemy_Lance_{i}", scale=5.6)
        add_lance_thrusters(r)
        lances.append(r)

    # Beams & FX pools — vibrant saturated neon without blowing out to white!
    mat_enemy_beam = make_emission_mat("Mat_Beam_Enemy", (1.0, 0.14, 0.38), strength=9.5)
    mat_ark_beam = make_emission_mat("Mat_Beam_Ark", (0.20, 0.90, 1.0), strength=8.5)
    mat_player_beam = make_emission_mat("Mat_Beam_Player", (1.0, 0.82, 0.28), strength=9.5)
    mat_warp_ring = make_emission_mat("Mat_Warp_Ring", (0.24, 0.92, 1.0), strength=8.0, alpha=0.72)
    mat_shock_ring = make_emission_mat("Mat_Shock_Ring", (1.0, 0.65, 0.20), strength=7.5, alpha=0.68)
    mat_dock_ring = make_emission_mat("Mat_Dock_Ring", (0.22, 0.94, 0.90), strength=3.6, alpha=0.55)
    mat_dock_ring_gold = make_emission_mat("Mat_Dock_Ring_Gold", (1.0, 0.80, 0.26), strength=3.2, alpha=0.48)

    enemy_bolts = [create_laser_bolt(f"EBolt_{i}", mat_enemy_beam) for i in range(10)]
    ark_bolts = [create_laser_bolt(f"ABolt_{i}", mat_ark_beam) for i in range(4)]
    player_bolts = [create_laser_bolt(f"PBolt_{i}", mat_player_beam) for i in range(4)]

    warp_ring = create_ring("Warp_Arrival_Ring", 5.2, 0.30, mat_warp_ring)
    shock_ring = create_ring("Explosion_Shock_Ring", 4.0, 0.28, mat_shock_ring)
    fb_main, fb_main_val = create_fireball("Fireball_Main")
    fb_hit1, fb_hit1_val = create_fireball("Fireball_Hit1")
    fb_hit2, fb_hit2_val = create_fireball("Fireball_Hit2")

    # Subtle glowing approach guide rings aligned to the Ark's forward glowing bay corridor
    # (for Outro docking shots; hidden during Intro!)
    dock_rings = []
    for k in range(5):
        m = mat_dock_ring if k % 2 == 0 else mat_dock_ring_gold
        rg = create_ring(f"DockGuide_{k}", 3.7 + k * 0.22, 0.08, m)
        rg.rotation_euler = (math.radians(90.0), 0.0, 0.0)
        rg.location = (0.0, -25.0 - k * 9.0, -2.1)
        dock_rings.append(rg)

    # Light attached to player ship for crisp rim illumination in dark shots
    p_light_d = bpy.data.lights.new("PlayerAccent", type="POINT")
    p_light_d.energy = 260.0
    p_light_d.color = (0.35, 0.90, 1.0)
    p_light = bpy.data.objects.new("PlayerAccent", p_light_d)
    p_light.parent = player_rig
    p_light.location = (0.0, 0.9, 0.25)
    scene.collection.objects.link(p_light)

    # Explosion flash point light
    ex_light_d = bpy.data.lights.new("ExploFlash", type="POINT")
    ex_light_d.energy = 0.0
    ex_light_d.color = (1.0, 0.56, 0.20)
    ex_light = bpy.data.objects.new("ExploFlash", ex_light_d)
    scene.collection.objects.link(ex_light)

    cam_d = bpy.data.cameras.new("CinematicCam")
    cam_d.lens = 34.0
    cam_d.clip_end = 4000.0
    cam = bpy.data.objects.new("CinematicCam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam

    return {
        "scene": scene,
        "cam": cam,
        "cam_d": cam_d,
        "ark": ark_rig,
        "player": player_rig,
        "shield": shield_obj,
        "shield_val": shield_strength_node,
        "scythes": scythes,
        "lances": lances,
        "enemy_bolts": enemy_bolts,
        "ark_bolts": ark_bolts,
        "player_bolts": player_bolts,
        "warp_ring": warp_ring,
        "shock_ring": shock_ring,
        "fb_main": (fb_main, fb_main_val),
        "fb_hit1": (fb_hit1, fb_hit1_val),
        "fb_hit2": (fb_hit2, fb_hit2_val),
        "dock_rings": dock_rings,
        "ex_light": ex_light,
        "ex_light_d": ex_light_d,
    }


def apply_intro_state(ctx, t_norm):
    """
    Vídeo 1 (Entrada — 9s):
      Shot 1 [0.00..0.38]: Nave-Mãe Planetária sob ataque feroz dos Arcontes; escudos brilhando; ela contra-ataca!
      Shot 2 [0.38..0.70]: Chegada épica do nosso caça ANU-00 (ship_cosmic_base) saindo de um flash de dobra!
      Shot 3 [0.70..1.00]: Mergulho para o combate disparando lasers dourados rumo à Nave-Mãe em chamas!
    """
    for rg in ctx["dock_rings"]:
        rg.hide_render = True

    ark = ctx["ark"]
    player = ctx["player"]
    cam = ctx["cam"]
    cam_d = ctx["cam_d"]

    # Gentle majesty drift on the Ark
    ark.location = mathutils.Vector((0.0, 2.0 * t_norm, 0.0))
    ark.rotation_euler = (math.radians(1.2), math.radians(math.sin(t_norm * math.pi) * 2.5), math.radians(16.0))

    # Shield pulsing aggressively under enemy fire
    pulse = 0.52 + 0.36 * abs(math.sin(t_norm * 26.0)) + 0.25 * math.sin(t_norm * 13.0)
    ctx["shield_val"].outputs[0].default_value = pulse if t_norm < 0.96 else pulse * 0.8

    # Enemy scythes orbiting & diving onto the Ark
    scythe_positions = []
    for i, sc in enumerate(ctx["scythes"]):
        base_ang = i * (2.0 * math.pi / 6.0) + 0.35
        ang = base_ang + t_norm * 2.05 * (1.0 if i % 2 == 0 else -0.85)
        rad = 36.0 + 11.0 * math.sin(t_norm * 4.5 + i * 1.4)
        z = 8.0 * math.sin(t_norm * 5.0 + i * 2.1) + ((i % 3) - 1) * 5.5
        pos = mathutils.Vector((math.cos(ang) * rad, math.sin(ang) * rad, z))
        ang_next = ang + 0.08 * (1.0 if i % 2 == 0 else -0.85)
        pos_next = mathutils.Vector((math.cos(ang_next) * rad, math.sin(ang_next) * rad, z))
        sc.location = pos
        orient_obj_along(sc, (pos_next - pos), bank_deg=26.0 * (1.0 if i % 2 == 0 else -1.0))
        scythe_positions.append(pos)

    lance_positions = []
    for i, ln in enumerate(ctx["lances"]):
        side = -1.0 if i == 0 else 1.0
        pos = mathutils.Vector((side * (44.0 - 8.0 * t_norm), -36.0 + 18.0 * t_norm, 10.0 + side * 6.0))
        ln.location = pos
        orient_obj_along(ln, (ark.location - pos).normalized(), bank_deg=side * 9.0)
        lance_positions.append(pos)

    # Enemy beams hammering the Ark shield dome
    hit_points = [
        mathutils.Vector((-14.0, -18.0, 4.5)),
        mathutils.Vector((15.0, -14.0, 7.0)),
        mathutils.Vector((4.0, -24.0, -2.5)),
        mathutils.Vector((-18.0, 6.0, 6.0)),
    ]
    for i, bolt in enumerate(ctx["enemy_bolts"]):
        cycle = (t_norm * 14.0 + i * 0.63) % 1.0
        if i < len(scythe_positions):
            src = scythe_positions[i]
            tgt = hit_points[i % len(hit_points)]
        else:
            src = lance_positions[i % len(lance_positions)]
            tgt = hit_points[(i + 1) % len(hit_points)]
        on = cycle < 0.42
        seg0 = src.lerp(tgt, max(0.0, cycle * 2.0 - 0.15))
        seg1 = src.lerp(tgt, min(1.0, cycle * 2.0 + 0.25))
        place_beam(bolt, seg0, seg1, active=on, radius_scale=1.35 if i >= 6 else 0.95)

    # Ark counter-attack cyan-gold turret beams
    for i, bolt in enumerate(ctx["ark_bolts"]):
        cycle = (t_norm * 9.5 + i * 0.37) % 1.0
        src = ark.location + mathutils.Vector((-10.0 + i * 6.8, -6.0 + i * 3.0, 6.5))
        tgt = scythe_positions[i % len(scythe_positions)]
        place_beam(bolt, src, tgt, active=(cycle < 0.36), radius_scale=1.65)

    # Shield impact fireballs
    h1_p = (t_norm * 4.5) % 1.0
    h2_p = (t_norm * 4.5 + 0.48) % 1.0
    update_fireball(*ctx["fb_hit1"], hit_points[0], h1_p * 0.9, 4.8)
    update_fireball(*ctx["fb_hit2"], hit_points[1], h2_p * 0.9, 4.2)

    # Player arrival choreography
    warp_ring = ctx["warp_ring"]
    shock_ring = ctx["shock_ring"]
    fb_main, fb_main_val = ctx["fb_main"]
    for b in ctx["player_bolts"]:
        place_beam(b, mathutils.Vector((0, 0, 0)), mathutils.Vector((0, 0, 1)), active=False)
    update_fireball(fb_main, fb_main_val, mathutils.Vector((0, 0, -5000)), 0.0, 1.0)
    shock_ring.hide_render = True
    ctx["ex_light_d"].energy = 0.0

    if t_norm < 0.38:
        # Shot 1: Wide epic battle establishing the Ark under siege
        s = t_norm / 0.38
        set_rig_visible(player, False)
        warp_ring.hide_render = True
        cam_d.lens = 32.0
        cam_loc = mathutils.Vector((-62.0 + 26.0 * s, -88.0 + 18.0 * s, 26.0 - 8.0 * s))
        point_camera_at(cam, cam_loc, mathutils.Vector((0.0, -4.0, 3.0)), roll_deg=-4.0 + 4.0 * s)

    elif t_norm < 0.70:
        # Shot 2: Player ANU-00 snaps out of warp in foreground facing the burning Ark!
        s = (t_norm - 0.38) / 0.32
        set_rig_visible(player, True)
        p_start = mathutils.Vector((-34.0, -148.0, 16.0))
        p_end = mathutils.Vector((-14.0, -86.0, 9.0))
        p_pos = p_start.lerp(p_end, smoothstep(0.0, 1.0, s))
        player.location = p_pos
        orient_obj_along(player, (ark.location - p_pos).normalized(), bank_deg=-18.0 * (1.0 - s))

        # Expanding warp arrival ring behind the hero fighter
        if s < 0.55:
            wt = s / 0.55
            warp_ring.hide_render = False
            warp_ring.location = p_start + mathutils.Vector((0.0, 2.0, 0.0))
            warp_ring.rotation_euler = (math.radians(90.0), 0.0, math.radians(-14.0))
            rs = 0.35 + wt * 2.8
            warp_ring.scale = (rs, rs, rs * 0.4)
            ctx["ex_light"].location = p_start
            ctx["ex_light_d"].color = (0.35, 0.96, 1.0)
            ctx["ex_light_d"].energy = (1.0 - wt) * 2800.0
        else:
            warp_ring.hide_render = True

        cam_d.lens = 35.0
        cam_loc = p_pos + mathutils.Vector((-11.5 + 8.5 * s, -12.5 + 2.0 * s, 3.6 + 0.8 * s))
        point_camera_at(cam, cam_loc, p_pos + mathutils.Vector((2.5, 18.0, -0.5)), roll_deg=6.0 * (1.0 - s))

    else:
        # Shot 3: Over-the-shoulder dive right into combat firing golden lasers at a Void Scythe!
        s = (t_norm - 0.70) / 0.30
        set_rig_visible(player, True)
        warp_ring.hide_render = True
        p_pos = mathutils.Vector((-14.0, -86.0, 9.0)).lerp(mathutils.Vector((4.0, -44.0, 5.5)), s)
        target_foe = ctx["scythes"][0]
        set_rig_visible(target_foe, True)
        target_foe.location = mathutils.Vector((10.0, -24.0, 6.0))
        orient_obj_along(target_foe, mathutils.Vector((-1.0, -0.3, 0.0)), bank_deg=32.0)

        player.location = p_pos
        orient_obj_along(player, (target_foe.location - p_pos).normalized(), bank_deg=22.0 * math.sin(s * math.pi))

        # Twin golden-cyan hero cannons firing!
        for k in range(2):
            side = -1.0 if k == 0 else 1.0
            muzzle = p_pos + mathutils.Vector((side * 1.15, 2.2, -0.1))
            place_beam(ctx["player_bolts"][k], muzzle, target_foe.location, active=(s > 0.14 and s < 0.72), radius_scale=1.15)

        if s > 0.36:
            ep = (s - 0.36) / 0.56
            update_fireball(fb_main, fb_main_val, target_foe.location, ep, 7.2)
            shock_ring.hide_render = ep >= 0.85
            shock_ring.location = target_foe.location
            rs = 0.4 + ep * 3.0
            shock_ring.scale = (rs, rs, rs * 0.4)
            ctx["ex_light"].location = target_foe.location
            ctx["ex_light_d"].color = (1.0, 0.62, 0.22)
            ctx["ex_light_d"].energy = max(0.0, (1.0 - ep) * 4200.0)

        cam_d.lens = 32.0
        cam_loc = p_pos + mathutils.Vector((-6.5, -14.5, 4.4))
        point_camera_at(cam, cam_loc, ark.location + mathutils.Vector((4.0, -10.0, 2.0)), roll_deg=-5.0 * math.sin(s * math.pi))


def apply_outro_state(ctx, t_norm):
    """
    Vídeo 2 (Vitória e Atracagem — 9s):
      Shot 1 [0.00..0.34]: Último caça Arconte explode pelos lasers do nosso ANU-00 diante da Nave-Mãe!
      Shot 2 [0.34..0.68]: Aproximação majestosa; anéis ciano-ouro da pista de atracagem se acendem!
      Shot 3 [0.68..1.00]: Nosso caça ANU-00 desliza suavemente para dentro da baía frontal luminosa da Nave-Mãe!
    """
    ark = ctx["ark"]
    player = ctx["player"]
    cam = ctx["cam"]
    cam_d = ctx["cam_d"]

    ark.location = mathutils.Vector((0.0, 0.0, 0.0))
    ark.rotation_euler = (0.0, 0.0, 0.0)

    # Shield calming down smoothly after victory
    ctx["shield_val"].outputs[0].default_value = max(0.0, 0.30 * (1.0 - smoothstep(0.18, 0.55, t_norm)))
    ctx["warp_ring"].hide_render = True

    for b in ctx["enemy_bolts"]:
        place_beam(b, mathutils.Vector((0, 0, 0)), mathutils.Vector((0, 0, 1)), active=False)
    for b in ctx["ark_bolts"]:
        place_beam(b, mathutils.Vector((0, 0, 0)), mathutils.Vector((0, 0, 1)), active=False)
    for ln in ctx["lances"]:
        set_rig_visible(ln, False)
    for i, sc in enumerate(ctx["scythes"]):
        set_rig_visible(sc, (i == 0 and t_norm <= 0.14))
    update_fireball(*ctx["fb_hit1"], mathutils.Vector((0, 0, -5000)), 0.0, 1.0)
    update_fireball(*ctx["fb_hit2"], mathutils.Vector((0, 0, -5000)), 0.0, 1.0)

    fb_main, fb_main_val = ctx["fb_main"]
    shock_ring = ctx["shock_ring"]
    ctx["ex_light_d"].energy = 0.0

    # Guide rings illuminate during shots 2 & 3
    dock_alpha = smoothstep(0.28, 0.45, t_norm)
    for k, rg in enumerate(ctx["dock_rings"]):
        rg.hide_render = dock_alpha <= 0.02
        pulse_r = 1.0 + 0.05 * math.sin(t_norm * 18.0 - k * 0.9)
        rg.scale = (pulse_r, pulse_r, 1.0)
        rg.location = (0.0, -25.0 - k * 9.0, -2.1)

    if t_norm < 0.34:
        # Shot 1: Hero destroys final Archon Void Scythe in front of the golden Mothership!
        s = t_norm / 0.34
        last_foe = ctx["scythes"][0]
        foe_pos = mathutils.Vector((16.0 - 4.0 * s, -48.0, 9.0))
        last_foe.location = foe_pos
        orient_obj_along(last_foe, mathutils.Vector((-1.0, 0.2, -0.15)), bank_deg=42.0 * s)

        p_pos = mathutils.Vector((-14.0, -82.0, 12.0)).lerp(mathutils.Vector((2.0, -64.0, 6.5)), smoothstep(0.0, 1.0, s))
        set_rig_visible(player, True)
        player.location = p_pos
        orient_obj_along(player, mathutils.Vector((0.35, 1.0, -0.15)).normalized(), bank_deg=-24.0 * (1.0 - s))

        # Twin victory beams hitting the last enemy
        for k in range(2):
            side = -1.0 if k == 0 else 1.0
            muzzle = p_pos + mathutils.Vector((side * 1.15, 2.2, 0.0))
            place_beam(ctx["player_bolts"][k], muzzle, foe_pos, active=(s < 0.36), radius_scale=1.2)

        if s > 0.26:
            ep = (s - 0.26) / 0.74
            update_fireball(fb_main, fb_main_val, foe_pos, ep, 9.5)
            shock_ring.hide_render = False
            shock_ring.location = foe_pos
            shock_ring.rotation_euler = (math.radians(65), math.radians(22), 0.0)
            rs = 0.5 + ep * 3.4
            shock_ring.scale = (rs, rs, rs * 0.45)
            ctx["ex_light"].location = foe_pos
            ctx["ex_light_d"].color = (1.0, 0.65, 0.22)
            ctx["ex_light_d"].energy = max(0.0, (1.0 - ep) * 5000.0)
        else:
            update_fireball(fb_main, fb_main_val, foe_pos, 0.0, 1.0)
            shock_ring.hide_render = True

        cam_d.lens = 33.0
        cam_loc = mathutils.Vector((-26.0 + 10.0 * s, -96.0 + 10.0 * s, 16.5 - 3.5 * s))
        point_camera_at(cam, cam_loc, mathutils.Vector((4.0, -32.0, 4.5)), roll_deg=4.0 * (1.0 - s))

    elif t_norm < 0.68:
        # Shot 2: Graceful sweeping approach along the illuminated docking corridor
        s = (t_norm - 0.34) / 0.34
        for b in ctx["player_bolts"]:
            place_beam(b, mathutils.Vector((0, 0, 0)), mathutils.Vector((0, 0, 1)), active=False)
        update_fireball(fb_main, fb_main_val, mathutils.Vector((0, 0, -5000)), 0.0, 1.0)
        shock_ring.hide_render = True

        p_pos = mathutils.Vector((0.0, -68.0, 4.5)).lerp(mathutils.Vector((0.0, -48.0, -2.1)), smoothstep(0.0, 1.0, s))
        set_rig_visible(player, True)
        player.location = p_pos
        orient_obj_along(player, mathutils.Vector((0.0, 1.0, -0.04)).normalized(), bank_deg=12.0 * math.sin(s * math.pi))

        cam_d.lens = 36.0
        cam_loc = mathutils.Vector((28.0 - 9.0 * s, -78.0 + 14.0 * s, 13.5 - 4.5 * s))
        point_camera_at(cam, cam_loc, mathutils.Vector((0.0, -32.0, 0.5)), roll_deg=0.0)

    else:
        # Shot 3: Final smooth docking glide straight inside the glowing Ark bay!
        s = (t_norm - 0.68) / 0.32
        for b in ctx["player_bolts"]:
            place_beam(b, mathutils.Vector((0, 0, 0)), mathutils.Vector((0, 0, 1)), active=False)
        update_fireball(fb_main, fb_main_val, mathutils.Vector((0, 0, -5000)), 0.0, 1.0)
        shock_ring.hide_render = True

        p_pos = mathutils.Vector((0.0, -48.0, -2.1)).lerp(mathutils.Vector((0.0, -14.0, -2.0)), smoothstep(0.0, 1.0, s))
        set_rig_visible(player, True)
        player.location = p_pos
        orient_obj_along(player, mathutils.Vector((0.0, 1.0, 0.0)), bank_deg=0.0)

        # Gentle cyan docking lock-in light inside the bay
        ctx["ex_light"].location = mathutils.Vector((0.0, -16.0, -1.0))
        ctx["ex_light_d"].color = (0.28, 0.96, 0.94)
        ctx["ex_light_d"].energy = 1200.0 + 2400.0 * smoothstep(0.55, 1.0, s)

        cam_d.lens = 34.0
        cam_loc = mathutils.Vector((-18.0 + 4.5 * s, -68.0 + 11.0 * s, 6.2 - 1.8 * s))
        point_camera_at(cam, cam_loc, mathutils.Vector((0.0, -22.0, -0.5)), roll_deg=0.0)


def main():
    args = parse_args()
    os.makedirs(args.out, exist_ok=True)
    ctx = build_common_scene(args)
    scene = ctx["scene"]

    if args.mode == "preview":
        shots = [
            ("intro_s1", apply_intro_state, 0.16),
            ("intro_s2", apply_intro_state, 0.50),
            ("intro_s3", apply_intro_state, 0.84),
            ("outro_s1", apply_outro_state, 0.14),
            ("outro_s2", apply_outro_state, 0.52),
            ("outro_s3", apply_outro_state, 0.84),
        ]
        for label, fn, tn in shots:
            t0 = time.time()
            fn(ctx, tn)
            path = os.path.join(args.out, f"preview_{label}.png")
            scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            print(f"PREVIEW {label} -> {path} ({time.time() - t0:.2f}s)", flush=True)
        return

    frames_dir = os.path.join(args.out, f"frames_{args.mode}")
    os.makedirs(frames_dir, exist_ok=True)
    total_frames = max(12, int(round(args.duration * args.fps)))
    fn = apply_intro_state if args.mode == "intro" else apply_outro_state
    t_start = time.time()
    for f in range(total_frames):
        tn = f / float(max(1, total_frames - 1))
        fn(ctx, tn)
        scene.render.filepath = os.path.join(frames_dir, f"frame_{f:04d}.png")
        bpy.ops.render.render(write_still=True)
        if f % 10 == 0 or f == total_frames - 1:
            print(f"FRAME {args.mode} {f + 1}/{total_frames} elapsed={time.time() - t_start:.1f}s", flush=True)
    print(f"DONE {args.mode} frames={total_frames} total={time.time() - t_start:.1f}s", flush=True)


if __name__ == "__main__":
    main()
