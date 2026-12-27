#!/usr/bin/env python3
"""
Bake cohesive seamless AAA PBR textures (Albedo, Tangent OpenGL Normal, Emissive)
for the 18 currently untextured Aurea-Nexo FBXs using Blender 4.0.2 Cycles CPU
(use_denoising=False), generate unique Unity .png.meta files, update
aurea_nexo_assets_materials.json (preserving all 44 existing healthy assets),
and optionally render 18 individual Cycles CPU AgX QA thumbnails for contact sheets.

Usage:
  blender --background --python BlenderSource/Scripts/bake_aurea_nexo_missing_18_pbr.py -- --mode all
  blender --background --python BlenderSource/Scripts/bake_aurea_nexo_missing_18_pbr.py -- --mode bake
  blender --background --python BlenderSource/Scripts/bake_aurea_nexo_missing_18_pbr.py -- --mode qa
  blender --background --python BlenderSource/Scripts/bake_aurea_nexo_missing_18_pbr.py -- --mode manifest
"""

import argparse
import glob
import hashlib
import json
import math
import os
import sys
import uuid

import bpy
import mathutils

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
RES_ROOT = os.path.join(REPO_ROOT, "Game/Assets/Resources")
TEX_DIR = os.path.join(RES_ROOT, "Textures/AureaNexo/Assets")
MODELS_DIR = os.path.join(RES_ROOT, "Models/AureaNexo")
MANIFEST_PATH = os.path.join(RES_ROOT, "Textures/AureaNexo/aurea_nexo_assets_materials.json")
QA_SCRATCH_DIR = "/home/antigravity/.gemini/jetski/brain/f04b3d21e62e0e807295aab071b6ad8b/scratch/aurea_pbr_18_qa"
QA_ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"

TARGET_18 = [
    "arch_floating_crystal_steps",
    "building_astral_lyceum_rotunda_dome",
    "building_chamber_of_contracts_hall",
    "building_imperial_market_stall",
    "building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome",
    "building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof",
    "prop_crystal_flora_planter",
    "prop_crystal_gold_balustrade",
    "prop_crystal_street_signpost",
    "prop_cyan_energy_barrier",
    "prop_energy_floor_grate",
    "ship_imperial_cargo_freighter",
    "tech_astral_fast_travel_beacon",
    "tech_crystal_energy_cargo_container",
    "tech_lyceum_celestial_armillary_sphere",
    "tech_lyceum_holographic_study_desk",
    "tech_prismatic_exchange_holo_pillar",
    "tech_sovereign_astrolabe_monument",
]

# 24 bespoke seamless tileable PBR texture archetypes (resolution, has_emissive, default_metallic, default_smoothness, default_em_strength)
TEXTURE_SPECS = {
    # Architectural stone, obsidian & carved wood (1024 for hero buildings/macros)
    "an18_basalt_ashlar": {"res": 1024, "emissive": False, "metallic": 0.05, "smoothness": 0.24, "em_str": 0.0, "bump_dist": 0.075},
    "an18_dressed_slate": {"res": 1024, "emissive": False, "metallic": 0.10, "smoothness": 0.32, "em_str": 0.0, "bump_dist": 0.060},
    "an18_obsidian_reveals": {"res": 1024, "emissive": False, "metallic": 0.22, "smoothness": 0.64, "em_str": 0.0, "bump_dist": 0.040},
    "an18_imperial_sandstone": {"res": 1024, "emissive": False, "metallic": 0.00, "smoothness": 0.26, "em_str": 0.0, "bump_dist": 0.065},
    "an18_carved_dark_oak": {"res": 1024, "emissive": False, "metallic": 0.00, "smoothness": 0.30, "em_str": 0.0, "bump_dist": 0.055},
    # Anunnaki metals (1024 shared across buildings, monuments & props)
    "an18_anunnaki_gold": {"res": 1024, "emissive": False, "metallic": 0.86, "smoothness": 0.74, "em_str": 0.0, "bump_dist": 0.042},
    "an18_bright_gold_trim": {"res": 1024, "emissive": False, "metallic": 0.90, "smoothness": 0.80, "em_str": 0.0, "bump_dist": 0.036},
    "an18_aged_bronze": {"res": 1024, "emissive": False, "metallic": 0.80, "smoothness": 0.60, "em_str": 0.0, "bump_dist": 0.048},
    "an18_arcana_iron": {"res": 1024, "emissive": False, "metallic": 0.76, "smoothness": 0.64, "em_str": 0.0, "bump_dist": 0.050},
    "an18_arcana_edge_steel": {"res": 1024, "emissive": False, "metallic": 0.82, "smoothness": 0.72, "em_str": 0.0, "bump_dist": 0.038},
    "an18_obsidian_lacquer": {"res": 1024, "emissive": False, "metallic": 0.45, "smoothness": 0.56, "em_str": 0.0, "bump_dist": 0.038},
    # Stained glass & glowing crystals
    "an18_cosmic_stained_glass": {"res": 1024, "emissive": True, "metallic": 0.25, "smoothness": 0.82, "em_str": 1.65, "bump_dist": 0.065},
    "an18_lilac_prism_crystal": {"res": 512, "emissive": True, "metallic": 0.22, "smoothness": 0.84, "em_str": 1.35, "bump_dist": 0.060},
    "an18_cyan_aether_crystal": {"res": 1024, "emissive": True, "metallic": 0.20, "smoothness": 0.85, "em_str": 1.60, "bump_dist": 0.062},
    "an18_ice_aether_core": {"res": 512, "emissive": True, "metallic": 0.14, "smoothness": 0.86, "em_str": 1.45, "bump_dist": 0.050},
    "an18_glacier_aurora_glass": {"res": 1024, "emissive": True, "metallic": 0.34, "smoothness": 0.86, "em_str": 0.78, "bump_dist": 0.048},
    "an18_rippled_force_glass": {"res": 512, "emissive": True, "metallic": 0.15, "smoothness": 0.88, "em_str": 1.60, "bump_dist": 0.045},
    # Imperial cargo freighter hull plating (1024) + ion phosphor (512)
    "an18_ship_gunmetal_hull": {"res": 1024, "emissive": False, "metallic": 0.72, "smoothness": 0.64, "em_str": 0.0, "bump_dist": 0.058},
    "an18_ship_carbon_titanium": {"res": 1024, "emissive": False, "metallic": 0.80, "smoothness": 0.68, "em_str": 0.0, "bump_dist": 0.052},
    "an18_ship_champagne_trim": {"res": 1024, "emissive": False, "metallic": 0.86, "smoothness": 0.73, "em_str": 0.0, "bump_dist": 0.042},
    "an18_ship_ion_phosphor": {"res": 512, "emissive": True, "metallic": 0.20, "smoothness": 0.84, "em_str": 1.85, "bump_dist": 0.055},
    # Flora & jade (512 prop-calibrated)
    "an18_planter_emerald_flora": {"res": 512, "emissive": True, "metallic": 0.04, "smoothness": 0.42, "em_str": 0.48, "bump_dist": 0.085},
    "an18_planter_garden_soil": {"res": 512, "emissive": False, "metallic": 0.00, "smoothness": 0.16, "em_str": 0.0, "bump_dist": 0.085},
    "an18_arcana_jade_alloy": {"res": 512, "emissive": False, "metallic": 0.56, "smoothness": 0.68, "em_str": 0.0, "bump_dist": 0.045},
}


def srgb_to_linear(hex_str: str):
    h = hex_str.lstrip("#")
    vals = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    out = []
    for c in vals:
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (out[0], out[1], out[2], 1.0)


def resolve_texture_key(asset_name: str, orig_name: str) -> str:
    o = (orig_name or "").strip().lower()
    # Remove _GLB / .001 suffixes for matching
    o_clean = o.replace("_glb.001", "").replace("_glb", "").replace(".001", "").strip()

    if asset_name == "prop_crystal_flora_planter":
        if "jade" in o_clean:
            return "an18_planter_emerald_flora"
        if "soil" in o_clean:
            return "an18_planter_garden_soil"

    if asset_name == "ship_imperial_cargo_freighter":
        if "gunmetal" in o_clean:
            return "an18_ship_gunmetal_hull"
        if "carbon" in o_clean:
            return "an18_ship_carbon_titanium"
        if "champagne" in o_clean:
            return "an18_ship_champagne_trim"
        if "ion phosphor" in o_clean:
            return "an18_ship_ion_phosphor"
        if "graphite" in o_clean:
            return "an18_obsidian_lacquer"
        if "aurora glazing" in o_clean or "indigo glazing" in o_clean:
            return "an18_glacier_aurora_glass"

    # Specific architectural / monument names
    mapping = {
        "basalt ashlar": "an18_basalt_ashlar",
        "dressed slate": "an18_dressed_slate",
        "slate": "an18_dressed_slate",
        "obsidian reveals": "an18_obsidian_reveals",
        "midnight basalt": "an18_obsidian_reveals",
        "sandstone": "an18_imperial_sandstone",
        "dark oak": "an18_carved_dark_oak",
        "deep oak": "an18_carved_dark_oak",
        "old bronze": "an18_aged_bronze",
        "aged bronze": "an18_aged_bronze",
        "antique electrum": "an18_aged_bronze",
        "polished champagne": "an18_bright_gold_trim",
        "blued steel": "an18_arcana_edge_steel",
        "graphite recess": "an18_obsidian_lacquer",
        "amethyst glass": "an18_cosmic_stained_glass",
        "amethyst": "an18_cosmic_stained_glass",
        "aurora crystal": "an18_cyan_aether_crystal",
        "glacial aether": "an18_cyan_aether_crystal",
        "aether flux": "an18_ice_aether_core",
        "glacier glass": "an18_glacier_aurora_glass",
        "deep prism": "an18_glacier_aurora_glass",
        "aurora | rippled force glass": "an18_rippled_force_glass",
        "arcana | iron": "an18_arcana_iron",
        "arcana | edge": "an18_arcana_edge_steel",
        "arcana | black": "an18_obsidian_lacquer",
        "arcana | gold": "an18_anunnaki_gold",
        "arcana | bright": "an18_bright_gold_trim",
        "arcana | bronze": "an18_aged_bronze",
        "arcana | amethyst": "an18_cosmic_stained_glass",
        "arcana | lilac": "an18_lilac_prism_crystal",
        "arcana | aqua": "an18_cyan_aether_crystal",
        "arcana | ice": "an18_ice_aether_core",
        "arcana | jade": "an18_arcana_jade_alloy",
        "arcana | soil": "an18_planter_garden_soil",
    }
    if o_clean in mapping:
        return mapping[o_clean]
    for k, v in mapping.items():
        if k in o_clean:
            return v
    return "an18_dressed_slate"


# -------------------- BLENDER NODE HELPERS --------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.threads_mode = "AUTO"
    return scene


def add_node(nodes, bl_idname, loc=(0, 0), **props):
    n = nodes.new(bl_idname)
    n.location = loc
    for k, v in props.items():
        if hasattr(n, k):
            setattr(n, k, v)
    return n


def math_op(nodes, links, op, a=None, b=None, clamp=False, loc=(0, 0)):
    n = add_node(nodes, "ShaderNodeMath", loc=loc, operation=op, use_clamp=clamp)
    if a is not None:
        if isinstance(a, (int, float)):
            n.inputs[0].default_value = float(a)
        else:
            links.new(a, n.inputs[0])
    if b is not None and len(n.inputs) > 1:
        if isinstance(b, (int, float)):
            n.inputs[1].default_value = float(b)
        else:
            links.new(b, n.inputs[1])
    return n.outputs[0]


def make_toroidal_coords(nodes, links, u, v, radius=1.0):
    """Strictly periodic 4D mapping on [0,1]x[0,1] so 4D Noise/Voronoi are 100% seamless."""
    tau = 2.0 * math.pi
    au = math_op(nodes, links, "MULTIPLY", u, tau)
    av = math_op(nodes, links, "MULTIPLY", v, tau)
    cu = math_op(nodes, links, "MULTIPLY", math_op(nodes, links, "COSINE", au), radius)
    su = math_op(nodes, links, "MULTIPLY", math_op(nodes, links, "SINE", au), radius)
    cv = math_op(nodes, links, "MULTIPLY", math_op(nodes, links, "COSINE", av), radius)
    sv = math_op(nodes, links, "MULTIPLY", math_op(nodes, links, "SINE", av), radius)
    comb = add_node(nodes, "ShaderNodeCombineXYZ")
    links.new(cu, comb.inputs["X"])
    links.new(su, comb.inputs["Y"])
    links.new(cv, comb.inputs["Z"])
    return comb.outputs["Vector"], sv


def torus_noise(nodes, links, u, v, scale=3.0, detail=6.0, roughness=0.58, radius=1.0, distortion=0.0):
    vec, w = make_toroidal_coords(nodes, links, u, v, radius=radius)
    n = add_node(nodes, "ShaderNodeTexNoise", noise_dimensions="4D")
    n.inputs["Scale"].default_value = float(scale)
    n.inputs["Detail"].default_value = float(detail)
    n.inputs["Roughness"].default_value = float(roughness)
    n.inputs["Distortion"].default_value = float(distortion)
    links.new(vec, n.inputs["Vector"])
    links.new(w, n.inputs["W"])
    return n.outputs["Fac"]


def torus_noise_stretched(nodes, links, u, v, freq_u=1.0, freq_v=4.0, scale=2.5, detail=6.0, roughness=0.6):
    """Seamless directional brushed streaks using periodic harmonics scaled differently in U and V."""
    tau = 2.0 * math.pi
    au = math_op(nodes, links, "MULTIPLY", u, tau * freq_u)
    av = math_op(nodes, links, "MULTIPLY", v, tau * freq_v)
    comb = add_node(nodes, "ShaderNodeCombineXYZ")
    links.new(math_op(nodes, links, "MULTIPLY", math_op(nodes, links, "COSINE", au), 0.35), comb.inputs["X"])
    links.new(math_op(nodes, links, "MULTIPLY", math_op(nodes, links, "SINE", au), 0.35), comb.inputs["Y"])
    links.new(math_op(nodes, links, "COSINE", av), comb.inputs["Z"])
    n = add_node(nodes, "ShaderNodeTexNoise", noise_dimensions="4D")
    n.inputs["Scale"].default_value = float(scale)
    n.inputs["Detail"].default_value = float(detail)
    n.inputs["Roughness"].default_value = float(roughness)
    links.new(comb.outputs["Vector"], n.inputs["Vector"])
    links.new(math_op(nodes, links, "SINE", av), n.inputs["W"])
    return n.outputs["Fac"]


def torus_voronoi(nodes, links, u, v, scale=4.0, feature="F1", randomness=0.85, radius=1.0):
    vec, w = make_toroidal_coords(nodes, links, u, v, radius=radius)
    vn = add_node(nodes, "ShaderNodeTexVoronoi", voronoi_dimensions="4D", feature=feature)
    vn.inputs["Scale"].default_value = float(scale)
    vn.inputs["Randomness"].default_value = float(randomness)
    links.new(vec, vn.inputs["Vector"])
    links.new(w, vn.inputs["W"])
    return vn.outputs["Distance"], (vn.outputs["Color"] if "Color" in vn.outputs else None)


def color_mix(nodes, links, fac, c1, c2, blend_type="MIX"):
    m = add_node(nodes, "ShaderNodeMix", data_type="RGBA", blend_type=blend_type, clamp_factor=True)
    if isinstance(fac, (int, float)):
        m.inputs["Factor"].default_value = float(fac)
    else:
        links.new(fac, m.inputs["Factor"])
    if isinstance(c1, str):
        m.inputs[6].default_value = srgb_to_linear(c1)
    elif isinstance(c1, tuple):
        m.inputs[6].default_value = c1
    else:
        links.new(c1, m.inputs[6])
    if isinstance(c2, str):
        m.inputs[7].default_value = srgb_to_linear(c2)
    elif isinstance(c2, tuple):
        m.inputs[7].default_value = c2
    else:
        links.new(c2, m.inputs[7])
    return m.outputs[2]


def remap(nodes, links, val, fmin=0.0, fmax=1.0, tmin=0.0, tmax=1.0, clamp=True):
    mr = add_node(nodes, "ShaderNodeMapRange", clamp=clamp)
    links.new(val, mr.inputs["Value"])
    mr.inputs["From Min"].default_value = float(fmin)
    mr.inputs["From Max"].default_value = float(fmax)
    mr.inputs["To Min"].default_value = float(tmin)
    mr.inputs["To Max"].default_value = float(tmax)
    return mr.outputs["Result"]


def periodic_grid_groove(nodes, links, u, v, count_u, count_v, width=0.045, softness=0.025):
    """Returns 1.0 on groove/seam, 0.0 inside tile, 100% seamless."""
    fu = math_op(nodes, links, "FRACT", math_op(nodes, links, "MULTIPLY", u, count_u))
    fv = math_op(nodes, links, "FRACT", math_op(nodes, links, "MULTIPLY", v, count_v))
    du = math_op(nodes, links, "MINIMUM", fu, math_op(nodes, links, "SUBTRACT", 1.0, fu))
    dv = math_op(nodes, links, "MINIMUM", fv, math_op(nodes, links, "SUBTRACT", 1.0, fv))
    d = math_op(nodes, links, "MINIMUM", du, dv)
    return remap(nodes, links, d, width + softness, max(0.0005, width - softness), 0.0, 1.0)


def periodic_diamond_lattice(nodes, links, u, v, freq=4, width=0.06):
    """Seamless diamond filigree/lead-came lines."""
    p1 = math_op(nodes, links, "FRACT", math_op(nodes, links, "MULTIPLY", math_op(nodes, links, "ADD", u, v), freq))
    p2 = math_op(nodes, links, "FRACT", math_op(nodes, links, "MULTIPLY", math_op(nodes, links, "SUBTRACT", u, v), freq))
    d1 = math_op(nodes, links, "MINIMUM", p1, math_op(nodes, links, "SUBTRACT", 1.0, p1))
    d2 = math_op(nodes, links, "MINIMUM", p2, math_op(nodes, links, "SUBTRACT", 1.0, p2))
    d = math_op(nodes, links, "MINIMUM", d1, d2)
    return remap(nodes, links, d, width, width * 0.35, 0.0, 1.0)


def periodic_hex_grid(nodes, links, u, v, freq_x=6, freq_y=6):
    """Seamless triangular-to-hexagonal plasma shield lattice using exact periodic cosines."""
    tau = 2.0 * math.pi
    x = math_op(nodes, links, "MULTIPLY", u, tau * freq_x)
    y = math_op(nodes, links, "MULTIPLY", v, tau * freq_y)
    # 3 waves at 0, 60, 120 deg -> periodic integer combinations!
    w1 = math_op(nodes, links, "COSINE", x)
    hx2 = math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", x, 0.5), y)
    hx3 = math_op(nodes, links, "SUBTRACT", math_op(nodes, links, "MULTIPLY", x, 0.5), y)
    w2 = math_op(nodes, links, "COSINE", hx2)
    w3 = math_op(nodes, links, "COSINE", hx3)
    # Multiply abs waves -> honeycomb cells + crisp glowing ridges
    s = math_op(nodes, links, "ADD", math_op(nodes, links, "ABSOLUTE", w1),
                math_op(nodes, links, "ADD", math_op(nodes, links, "ABSOLUTE", w2), math_op(nodes, links, "ABSOLUTE", w3)))
    return remap(nodes, links, s, 1.85, 2.45, 0.0, 1.0)


def make_seamless_brick(nodes, links, uv_out, rows=8, cols=4, mortar=0.028, smooth=0.14):
    """Note: with even rows & offset=0.5, Blender BrickTexture tiles 100% seamlessly on [0,1]^2!"""
    bt = add_node(nodes, "ShaderNodeTexBrick", offset=0.5, offset_frequency=2, squash=1.0, squash_frequency=2)
    links.new(uv_out, bt.inputs["Vector"])
    bt.inputs["Scale"].default_value = 1.0
    bt.inputs["Row Height"].default_value = 1.0 / float(rows)
    bt.inputs["Brick Width"].default_value = 1.0 / float(cols)
    bt.inputs["Mortar Size"].default_value = float(mortar)
    bt.inputs["Mortar Smooth"].default_value = float(smooth)
    bt.inputs["Bias"].default_value = 0.0
    bt.inputs["Color1"].default_value = (0.28, 0.28, 0.28, 1.0)
    bt.inputs["Color2"].default_value = (0.72, 0.72, 0.72, 1.0)
    bt.inputs["Mortar"].default_value = (0.0, 0.0, 0.0, 1.0)
    return bt.outputs["Fac"], bt.outputs["Color"]


def build_pbr_shader(key: str):
    """Returns (material, albedo_socket, height_socket, emissive_socket_or_None)."""
    mat = bpy.data.materials.new(name=f"GEN_{key}")
    mat.use_nodes = True
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    tc = add_node(nodes, "ShaderNodeTexCoord")
    uv_out = tc.outputs["UV"]
    sep = add_node(nodes, "ShaderNodeSeparateXYZ")
    links.new(uv_out, sep.inputs["Vector"])
    u, v = sep.outputs["X"], sep.outputs["Y"]

    em = None

    if key == "an18_basalt_ashlar":
        # Rich dark blue-charcoal dressed ashlar masonry (never pure black)
        mortar, brick_var = make_seamless_brick(nodes, links, uv_out, rows=8, cols=4, mortar=0.0055, smooth=0.22)
        brick_sep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(brick_var, brick_sep.inputs["Color"])
        bv = brick_sep.outputs["Red"]
        n_macro = torus_noise(nodes, links, u, v, scale=2.4, detail=6, roughness=0.62, radius=1.2)
        n_fine = torus_noise(nodes, links, u, v, scale=8.5, detail=8, roughness=0.68, radius=1.6)
        stone = color_mix(nodes, links, bv, "#23293D", "#3B4460")
        stone = color_mix(nodes, links, remap(nodes, links, n_macro, 0.28, 0.72, 0.0, 0.45), stone, "#4B5575")
        stone = color_mix(nodes, links, remap(nodes, links, n_fine, 0.3, 0.7, 0.0, 0.22), stone, "#1B2030")
        # Faint mineral gold-dust flecks along stone seams
        vein = remap(nodes, links, torus_noise(nodes, links, u, v, scale=5.0, detail=5, distortion=1.2), 0.74, 0.80, 0.0, 0.28)
        stone = color_mix(nodes, links, vein, stone, "#8C7446")
        albedo = color_mix(nodes, links, mortar, stone, "#161A27")
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", n_fine, 0.28), math_op(nodes, links, "MULTIPLY", bv, 0.14)),
                         math_op(nodes, links, "MULTIPLY", mortar, 0.85))

    elif key == "an18_dressed_slate":
        # Refined architectural slate panels with bevel borders & subtle striations
        stri = torus_noise_stretched(nodes, links, u, v, freq_u=1, freq_v=3, scale=3.2, detail=6, roughness=0.58)
        n_fine = torus_noise(nodes, links, u, v, scale=9.0, detail=7, roughness=0.62, radius=1.4)
        n_var = torus_noise(nodes, links, u, v, scale=2.2, detail=4, roughness=0.55, radius=1.1)
        base = color_mix(nodes, links, remap(nodes, links, n_var, 0.25, 0.75, 0.0, 1.0), "#2E354B", "#46506B")
        base = color_mix(nodes, links, remap(nodes, links, stri, 0.25, 0.75, 0.0, 0.42), base, "#586382")
        base = color_mix(nodes, links, remap(nodes, links, n_fine, 0.25, 0.75, 0.0, 0.18), base, "#22283A")
        # Thin gold pinstripe accent inside top/bottom border
        seam4 = periodic_grid_groove(nodes, links, u, v, 4, 4, width=0.012, softness=0.006)
        pin = periodic_grid_groove(nodes, links, u, v, 4, 4, width=0.034, softness=0.008)
        inner_gold = math_op(nodes, links, "SUBTRACT", pin, periodic_grid_groove(nodes, links, u, v, 4, 4, width=0.022, softness=0.006), clamp=True)
        base = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", inner_gold, 0.48), base, "#B59247")
        albedo = color_mix(nodes, links, seam4, base, "#181C2A")
        mortar = seam4
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", stri, 0.22), math_op(nodes, links, "MULTIPLY", inner_gold, 0.24)),
                         math_op(nodes, links, "MULTIPLY", mortar, 0.75))

    elif key == "an18_obsidian_reveals":
        # Sleek dark polished obsidian with fine gold flecks and diagonal prism veining
        grid = periodic_grid_groove(nodes, links, u, v, 2, 2, width=0.012, softness=0.010)
        n_m = torus_noise(nodes, links, u, v, scale=3.2, detail=6, roughness=0.55, distortion=0.9)
        n_v = torus_noise(nodes, links, u, v, scale=6.2, detail=6, roughness=0.60, distortion=1.6)
        vein = remap(nodes, links, n_v, 0.69, 0.74, 0.0, 1.0)
        base = color_mix(nodes, links, remap(nodes, links, n_m, 0.25, 0.75, 0.0, 1.0), "#1B2133", "#2E3752")
        base = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", vein, 0.45), base, "#9F803C")
        base = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", vein, 0.16), base, "#3C90B8")
        albedo = color_mix(nodes, links, grid, base, "#131724")
        height = math_op(nodes, links, "SUBTRACT", math_op(nodes, links, "MULTIPLY", n_m, 0.18), math_op(nodes, links, "MULTIPLY", grid, 0.65))

    elif key == "an18_imperial_sandstone":
        # Warm gilded travertine limestone contrasting cleanly with obsidian & gold
        mortar, brick_var = make_seamless_brick(nodes, links, uv_out, rows=8, cols=4, mortar=0.005, smooth=0.22)
        bsep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(brick_var, bsep.inputs["Color"])
        bv = bsep.outputs["Red"]
        n_s = torus_noise_stretched(nodes, links, u, v, freq_u=1, freq_v=4, scale=2.2, detail=7, roughness=0.65)
        n_f = torus_noise(nodes, links, u, v, scale=9.5, detail=8, roughness=0.70, radius=1.5)
        stone = color_mix(nodes, links, bv, "#8B7654", "#C2AA80")
        stone = color_mix(nodes, links, remap(nodes, links, n_s, 0.25, 0.75, 0.0, 0.38), stone, "#D7C39A")
        stone = color_mix(nodes, links, remap(nodes, links, n_f, 0.3, 0.7, 0.0, 0.22), stone, "#6E5D42")
        albedo = color_mix(nodes, links, mortar, stone, "#564935")
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", n_f, 0.34), math_op(nodes, links, "MULTIPLY", n_s, 0.16)),
                         math_op(nodes, links, "MULTIPLY", mortar, 0.80))

    elif key == "an18_carved_dark_oak":
        # Warm carved walnut/oak planks with deep grain and subtle brass studs
        seam = periodic_grid_groove(nodes, links, u, v, 4, 1, width=0.022, softness=0.012)
        end_seam = periodic_grid_groove(nodes, links, u, v, 4, 2, width=0.012, softness=0.010)
        tot_seam = math_op(nodes, links, "MAXIMUM", seam, end_seam)
        grain = torus_noise_stretched(nodes, links, u, v, freq_u=6, freq_v=1, scale=3.2, detail=8, roughness=0.68)
        fine = torus_noise_stretched(nodes, links, u, v, freq_u=14, freq_v=1, scale=5.0, detail=6, roughness=0.72)
        wood = color_mix(nodes, links, remap(nodes, links, grain, 0.24, 0.76, 0.0, 1.0), "#3A2518", "#65442C")
        wood = color_mix(nodes, links, remap(nodes, links, fine, 0.3, 0.7, 0.0, 0.32), wood, "#28180F")
        albedo = color_mix(nodes, links, tot_seam, wood, "#1D120B")
        height = math_op(nodes, links, "SUBTRACT", math_op(nodes, links, "MULTIPLY", grain, 0.36), math_op(nodes, links, "MULTIPLY", tot_seam, 0.78))

    elif key == "an18_anunnaki_gold":
        # Brushed imperial gold with recessed geometric filigree diamond lattice
        brush = torus_noise_stretched(nodes, links, u, v, freq_u=1, freq_v=8, scale=3.5, detail=7, roughness=0.60)
        pat = torus_noise(nodes, links, u, v, scale=3.8, detail=6, roughness=0.62, radius=1.3)
        fil = periodic_diamond_lattice(nodes, links, u, v, freq=4, width=0.055)
        border = periodic_grid_groove(nodes, links, u, v, 2, 2, width=0.025, softness=0.012)
        orn = math_op(nodes, links, "MAXIMUM", fil, border)
        gold = color_mix(nodes, links, remap(nodes, links, brush, 0.25, 0.75, 0.0, 1.0), "#A67F34", "#E2BE62")
        gold = color_mix(nodes, links, remap(nodes, links, pat, 0.25, 0.75, 0.0, 0.28), gold, "#8B6628")
        # Slight warm dark patina inside filigree grooves for depth
        albedo = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", orn, 0.72), gold, "#5B4118")
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", brush, 0.14), 0.55),
                         math_op(nodes, links, "MULTIPLY", orn, 0.52))

    elif key == "an18_bright_gold_trim":
        # Luminous champagne gold trim with crisp raised bevel ribs
        brush = torus_noise_stretched(nodes, links, u, v, freq_u=1, freq_v=10, scale=4.0, detail=6, roughness=0.55)
        rib = periodic_grid_groove(nodes, links, u, v, 4, 2, width=0.032, softness=0.014)
        fil = periodic_diamond_lattice(nodes, links, u, v, freq=6, width=0.038)
        gold = color_mix(nodes, links, remap(nodes, links, brush, 0.25, 0.75, 0.0, 1.0), "#C79E47", "#F2D57F")
        gold = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", fil, 0.35), gold, "#9A742B")
        albedo = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", rib, 0.45), gold, "#7B5B22")
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", brush, 0.10), math_op(nodes, links, "MULTIPLY", fil, 0.35)),
                         math_op(nodes, links, "MULTIPLY", rib, 0.40))

    elif key == "an18_aged_bronze":
        # Hammered antique bronze/electrum with subtle warm patina & subtle teal oxidation specks
        vdist, _ = torus_voronoi(nodes, links, u, v, scale=7.5, feature="F1", randomness=0.90, radius=1.2)
        brush = torus_noise(nodes, links, u, v, scale=5.5, detail=7, roughness=0.65)
        grid = periodic_grid_groove(nodes, links, u, v, 2, 2, width=0.022, softness=0.014)
        br = color_mix(nodes, links, remap(nodes, links, brush, 0.25, 0.75, 0.0, 1.0), "#735027", "#B88645")
        br = color_mix(nodes, links, remap(nodes, links, vdist, 0.1, 0.65, 0.0, 0.28), br, "#593D1E")
        verdi = remap(nodes, links, brush, 0.74, 0.86, 0.0, 0.26)
        br = color_mix(nodes, links, verdi, br, "#3C6E63")
        albedo = color_mix(nodes, links, grid, br, "#3D2A15")
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", vdist, 0.25), math_op(nodes, links, "MULTIPLY", brush, 0.18)),
                         math_op(nodes, links, "MULTIPLY", grid, 0.62))

    elif key == "an18_arcana_iron":
        # Forged dark gunmetal-iron panels with crisp brushed steel & rivets
        mortar, bvar = make_seamless_brick(nodes, links, uv_out, rows=4, cols=2, mortar=0.005, smooth=0.20)
        bsep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(bvar, bsep.inputs["Color"])
        brush = torus_noise_stretched(nodes, links, u, v, freq_u=1, freq_v=6, scale=3.6, detail=7, roughness=0.60)
        n_m = torus_noise(nodes, links, u, v, scale=7.0, detail=6, roughness=0.62)
        base = color_mix(nodes, links, bsep.outputs["Red"], "#262E42", "#414C69")
        base = color_mix(nodes, links, remap(nodes, links, brush, 0.28, 0.72, 0.0, 0.42), base, "#546282")
        base = color_mix(nodes, links, remap(nodes, links, n_m, 0.3, 0.7, 0.0, 0.20), base, "#1D2332")
        # Edge highlight line beside mortar
        edge = math_op(nodes, links, "SUBTRACT",
                       periodic_grid_groove(nodes, links, u, v, 2, 4, width=0.045, softness=0.015),
                       mortar, clamp=True)
        base = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", edge, 0.28), base, "#6D7C9E")
        albedo = color_mix(nodes, links, mortar, base, "#141926")
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", brush, 0.16), math_op(nodes, links, "MULTIPLY", edge, 0.18)),
                         math_op(nodes, links, "MULTIPLY", mortar, 0.78))

    elif key == "an18_arcana_edge_steel":
        # Burnished steel-slate bevel trim with fine machined lines
        brush = torus_noise_stretched(nodes, links, u, v, freq_u=1, freq_v=8, scale=4.2, detail=6, roughness=0.56)
        mach = periodic_grid_groove(nodes, links, u, v, 4, 4, width=0.020, softness=0.012)
        base = color_mix(nodes, links, remap(nodes, links, brush, 0.22, 0.78, 0.0, 1.0), "#485470", "#7D8DAD")
        base = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", mach, 0.40), base, "#30384D")
        albedo = base
        height = math_op(nodes, links, "SUBTRACT", math_op(nodes, links, "MULTIPLY", brush, 0.16), math_op(nodes, links, "MULTIPLY", mach, 0.48))

    elif key == "an18_obsidian_lacquer":
        # Dark enameled obsidian-gunmetal with subtle etched chevron tech trim
        chev = periodic_diamond_lattice(nodes, links, u, v, freq=4, width=0.032)
        n_m = torus_noise(nodes, links, u, v, scale=4.2, detail=6, roughness=0.55)
        grid = periodic_grid_groove(nodes, links, u, v, 2, 2, width=0.016, softness=0.012)
        base = color_mix(nodes, links, remap(nodes, links, n_m, 0.28, 0.72, 0.0, 1.0), "#1E2436", "#353F5A")
        base = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", chev, 0.30), base, "#546387")
        albedo = color_mix(nodes, links, grid, base, "#141825")
        height = math_op(nodes, links, "SUBTRACT", math_op(nodes, links, "MULTIPLY", chev, 0.18), math_op(nodes, links, "MULTIPLY", grid, 0.62))

    elif key == "an18_cosmic_stained_glass":
        # Gothic leaded cosmic violet/indigo stained glass with glowing nebulae panes
        dia = periodic_diamond_lattice(nodes, links, u, v, freq=4, width=0.068)
        frame = periodic_grid_groove(nodes, links, u, v, 2, 4, width=0.040, softness=0.012)
        lead = math_op(nodes, links, "MAXIMUM", dia, frame, clamp=True)
        n_neb = torus_noise(nodes, links, u, v, scale=2.6, detail=6, roughness=0.60, distortion=1.2)
        n_star = torus_noise(nodes, links, u, v, scale=14.0, detail=4, roughness=0.55)
        stars = remap(nodes, links, n_star, 0.72, 0.78, 0.0, 1.0)
        glass = color_mix(nodes, links, remap(nodes, links, n_neb, 0.25, 0.75, 0.0, 1.0), "#2F1E72", "#8B4FE8")
        glass = color_mix(nodes, links, remap(nodes, links, n_neb, 0.55, 0.85, 0.0, 0.65), glass, "#35A4E8")
        glass = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", stars, 0.85), glass, "#D6B8FF")
        # Dark bronze-gold lead cames
        albedo = color_mix(nodes, links, lead, glass, "#4E3A20")
        # Emissive glows richly ONLY inside glass panes (zero lead glow, zero whiteout)
        pane_mask = math_op(nodes, links, "SUBTRACT", 1.0, lead, clamp=True)
        em_col = color_mix(nodes, links, remap(nodes, links, n_neb, 0.25, 0.78, 0.0, 1.0), "#26155E", "#9954F2")
        em_col = color_mix(nodes, links, remap(nodes, links, n_neb, 0.58, 0.86, 0.0, 0.65), em_col, "#36B8F5")
        em_col = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", stars, 0.65), em_col, "#C8A6FF")
        em = color_mix(nodes, links, pane_mask, "#000000", em_col)
        height = math_op(nodes, links, "SUBTRACT", math_op(nodes, links, "MULTIPLY", lead, 0.85), math_op(nodes, links, "MULTIPLY", n_neb, 0.18))

    elif key == "an18_lilac_prism_crystal":
        # Faceted glowing lilac-amethyst crystal
        v_edge, _ = torus_voronoi(nodes, links, u, v, scale=4.2, feature="DISTANCE_TO_EDGE", randomness=0.78, radius=1.2)
        v_f1, v_col = torus_voronoi(nodes, links, u, v, scale=4.2, feature="F1", randomness=0.78, radius=1.2)
        vsep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(v_col, vsep.inputs["Color"])
        edge = remap(nodes, links, v_edge, 0.0, 0.10, 1.0, 0.0)
        n_m = torus_noise(nodes, links, u, v, scale=5.0, detail=5, roughness=0.55)
        col = color_mix(nodes, links, vsep.outputs["Red"], "#5C30B8", "#B374FF")
        col = color_mix(nodes, links, remap(nodes, links, n_m, 0.3, 0.7, 0.0, 0.35), col, "#8850E0")
        albedo = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", edge, 0.75), col, "#DFBFFF")
        em_base = color_mix(nodes, links, vsep.outputs["Red"], "#381B78", "#9D5BF0")
        em = color_mix(nodes, links, edge, em_base, "#C892FF")
        height = math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", v_f1, 0.45), math_op(nodes, links, "MULTIPLY", edge, 0.45))

    elif key == "an18_cyan_aether_crystal":
        # Faceted glowing cyan aether crystal with vivid internal fracture veins
        v_edge, _ = torus_voronoi(nodes, links, u, v, scale=3.6, feature="DISTANCE_TO_EDGE", randomness=0.80, radius=1.25)
        v_f1, v_col = torus_voronoi(nodes, links, u, v, scale=3.6, feature="F1", randomness=0.80, radius=1.25)
        vsep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(v_col, vsep.inputs["Color"])
        vein = remap(nodes, links, v_edge, 0.0, 0.085, 1.0, 0.0)
        n_m = torus_noise(nodes, links, u, v, scale=4.5, detail=6, roughness=0.58, distortion=0.8)
        col = color_mix(nodes, links, vsep.outputs["Green"], "#0D6A96", "#2DC7F0")
        col = color_mix(nodes, links, remap(nodes, links, n_m, 0.3, 0.7, 0.0, 0.35), col, "#1B98C4")
        albedo = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", vein, 0.85), col, "#7BF0FF")
        em_base = color_mix(nodes, links, vsep.outputs["Green"], "#0A3F63", "#1CAAD6")
        em = color_mix(nodes, links, vein, em_base, "#5BE9FF")
        height = math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", v_f1, 0.50), math_op(nodes, links, "MULTIPLY", vein, 0.40))

    elif key == "an18_ice_aether_core":
        # Luminous aqua-ice core (high clarity, controlled luminance -> zero white blowout)
        v_edge, _ = torus_voronoi(nodes, links, u, v, scale=5.0, feature="DISTANCE_TO_EDGE", randomness=0.72, radius=1.15)
        v_f1, v_col = torus_voronoi(nodes, links, u, v, scale=5.0, feature="F1", randomness=0.72, radius=1.15)
        vsep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(v_col, vsep.inputs["Color"])
        edge = remap(nodes, links, v_edge, 0.0, 0.09, 1.0, 0.0)
        col = color_mix(nodes, links, vsep.outputs["Blue"], "#29A8D6", "#78E8FA")
        albedo = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", edge, 0.65), col, "#A6F6FF")
        em = color_mix(nodes, links, edge, "#1B8EC4", "#70E9FF")
        height = math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", v_f1, 0.42), math_op(nodes, links, "MULTIPLY", edge, 0.38))

    elif key == "an18_glacier_aurora_glass":
        # Observatory skylight glazing with slim antique gold mullions & subtle indigo-cyan glow
        mul_grid = periodic_grid_groove(nodes, links, u, v, 4, 4, width=0.032, softness=0.010)
        mul_dia = periodic_diamond_lattice(nodes, links, u, v, freq=2, width=0.025)
        mul = math_op(nodes, links, "MAXIMUM", mul_grid, mul_dia, clamp=True)
        n_m = torus_noise(nodes, links, u, v, scale=2.8, detail=5, roughness=0.52, distortion=0.7)
        glass = color_mix(nodes, links, remap(nodes, links, n_m, 0.25, 0.75, 0.0, 1.0), "#163B63", "#3688BD")
        glass = color_mix(nodes, links, remap(nodes, links, n_m, 0.58, 0.85, 0.0, 0.45), glass, "#4E68BA")
        albedo = color_mix(nodes, links, mul, glass, "#A07F3E")
        pane_mask = math_op(nodes, links, "SUBTRACT", 1.0, mul, clamp=True)
        em_col = color_mix(nodes, links, remap(nodes, links, n_m, 0.25, 0.80, 0.0, 1.0), "#0F3860", "#2A9AD4")
        em = color_mix(nodes, links, pane_mask, "#000000", em_col)
        height = math_op(nodes, links, "SUBTRACT", math_op(nodes, links, "MULTIPLY", mul, 0.80), math_op(nodes, links, "MULTIPLY", n_m, 0.14))

    elif key == "an18_rippled_force_glass":
        # Crisp glowing diamond/hex wireframe plasma shield barrier with horizontal scan ripples
        wire = periodic_diamond_lattice(nodes, links, u, v, freq=6, width=0.055)
        fine = periodic_grid_groove(nodes, links, u, v, 6, 12, width=0.025, softness=0.012)
        grid = math_op(nodes, links, "MAXIMUM", wire, math_op(nodes, links, "MULTIPLY", fine, 0.55), clamp=True)
        tau = 2.0 * math.pi
        scan = remap(nodes, links, math_op(nodes, links, "COSINE", math_op(nodes, links, "MULTIPLY", v, tau * 18.0)), -1.0, 1.0, 0.0, 1.0)
        n_m = torus_noise(nodes, links, u, v, scale=3.6, detail=5, roughness=0.55, distortion=0.7)
        cell = color_mix(nodes, links, remap(nodes, links, n_m, 0.25, 0.75, 0.0, 1.0), "#082942", "#12618A")
        cell = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", scan, 0.28), cell, "#1E9BC9")
        albedo = color_mix(nodes, links, grid, cell, "#5BEBFF")
        em_cell = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", scan, 0.35), "#072840", "#1788B8")
        em = color_mix(nodes, links, grid, em_cell, "#4AE8FF")
        height = math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", grid, 0.70), math_op(nodes, links, "MULTIPLY", scan, 0.14))

    elif key == "an18_ship_gunmetal_hull":
        # Sci-fi cargo freighter hull plates with panel seams, weathering & subtle gold stripe
        mortar, bvar = make_seamless_brick(nodes, links, uv_out, rows=4, cols=2, mortar=0.0045, smooth=0.18)
        bsep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(bvar, bsep.inputs["Color"])
        brush = torus_noise_stretched(nodes, links, u, v, freq_u=1, freq_v=6, scale=3.8, detail=7, roughness=0.60)
        n_w = torus_noise(nodes, links, u, v, scale=6.0, detail=6, roughness=0.64)
        hull = color_mix(nodes, links, bsep.outputs["Red"], "#2F394D", "#4D5B78")
        hull = color_mix(nodes, links, remap(nodes, links, brush, 0.25, 0.75, 0.0, 0.36), hull, "#617194")
        hull = color_mix(nodes, links, remap(nodes, links, n_w, 0.32, 0.72, 0.0, 0.22), hull, "#222938")
        # Fine imperial champagne trim band along one seam row
        band = remap(nodes, links, math_op(nodes, links, "ABSOLUTE", math_op(nodes, links, "SUBTRACT", v, 0.50)), 0.045, 0.032, 0.0, 1.0)
        hull = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", band, 0.55), hull, "#C49B46")
        sub_seam = periodic_grid_groove(nodes, links, u, v, 4, 8, width=0.014, softness=0.009)
        tot_seam = math_op(nodes, links, "MAXIMUM", mortar, sub_seam)
        albedo = color_mix(nodes, links, tot_seam, hull, "#181E2B")
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", brush, 0.14), math_op(nodes, links, "MULTIPLY", bsep.outputs["Red"], 0.18)),
                         math_op(nodes, links, "MULTIPLY", tot_seam, 0.78))

    elif key == "an18_ship_carbon_titanium":
        # Darker structural carbon-titanium plating with ribbed trusses
        mortar, bvar = make_seamless_brick(nodes, links, uv_out, rows=6, cols=4, mortar=0.005, smooth=0.18)
        bsep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(bvar, bsep.inputs["Color"])
        rib = periodic_diamond_lattice(nodes, links, u, v, freq=8, width=0.055)
        n_m = torus_noise(nodes, links, u, v, scale=5.0, detail=6, roughness=0.60)
        hull = color_mix(nodes, links, bsep.outputs["Red"], "#1F2636", "#374259")
        hull = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", rib, 0.28), hull, "#495673")
        hull = color_mix(nodes, links, remap(nodes, links, n_m, 0.3, 0.7, 0.0, 0.18), hull, "#161B26")
        albedo = color_mix(nodes, links, mortar, hull, "#11151E")
        height = math_op(nodes, links, "SUBTRACT",
                         math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", rib, 0.24), math_op(nodes, links, "MULTIPLY", bsep.outputs["Red"], 0.14)),
                         math_op(nodes, links, "MULTIPLY", mortar, 0.76))

    elif key == "an18_ship_champagne_trim":
        # Brushed champagne-gold armor trim with panel breaks
        brush = torus_noise_stretched(nodes, links, u, v, freq_u=1, freq_v=8, scale=4.0, detail=6, roughness=0.58)
        seam = periodic_grid_groove(nodes, links, u, v, 2, 4, width=0.024, softness=0.012)
        gold = color_mix(nodes, links, remap(nodes, links, brush, 0.25, 0.75, 0.0, 1.0), "#9E7834", "#DCB45A")
        albedo = color_mix(nodes, links, seam, gold, "#5B421A")
        height = math_op(nodes, links, "SUBTRACT", math_op(nodes, links, "MULTIPLY", brush, 0.14), math_op(nodes, links, "MULTIPLY", seam, 0.65))

    elif key == "an18_ship_ion_phosphor":
        # Glowing cyan thruster manifold grille
        tau = 2.0 * math.pi
        slats = remap(nodes, links, math_op(nodes, links, "COSINE", math_op(nodes, links, "MULTIPLY", u, tau * 12.0)), -0.35, 0.45, 0.0, 1.0)
        cross = periodic_grid_groove(nodes, links, u, v, 1, 4, width=0.08, softness=0.02)
        frame = math_op(nodes, links, "MAXIMUM", slats, cross, clamp=True)
        n_m = torus_noise(nodes, links, u, v, scale=4.0, detail=4, roughness=0.55)
        glow_col = color_mix(nodes, links, remap(nodes, links, n_m, 0.25, 0.75, 0.0, 1.0), "#1498C8", "#5AEBFF")
        albedo = color_mix(nodes, links, frame, glow_col, "#273042")
        open_mask = math_op(nodes, links, "SUBTRACT", 1.0, frame, clamp=True)
        em = color_mix(nodes, links, open_mask, "#000000", glow_col)
        height = math_op(nodes, links, "MULTIPLY", frame, 0.78)

    elif key == "an18_planter_emerald_flora":
        # Lush emerald-jade botanical foliage with leaf veins & subtle violet-cyan spore glow
        v_edge, _ = torus_voronoi(nodes, links, u, v, scale=5.5, feature="DISTANCE_TO_EDGE", randomness=0.88, radius=1.3)
        v_f1, v_col = torus_voronoi(nodes, links, u, v, scale=5.5, feature="F1", randomness=0.88, radius=1.3)
        vsep = add_node(nodes, "ShaderNodeSeparateColor")
        links.new(v_col, vsep.inputs["Color"])
        n_leaf = torus_noise(nodes, links, u, v, scale=6.5, detail=7, roughness=0.66, distortion=0.9)
        vein = remap(nodes, links, v_edge, 0.0, 0.09, 1.0, 0.0)
        spores = remap(nodes, links, torus_noise(nodes, links, u, v, scale=12.0, detail=4), 0.75, 0.82, 0.0, 1.0)
        flora = color_mix(nodes, links, vsep.outputs["Green"], "#1A5938", "#3CA662")
        flora = color_mix(nodes, links, remap(nodes, links, n_leaf, 0.3, 0.7, 0.0, 0.45), flora, "#52C77A")
        flora = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", vein, 0.45), flora, "#103D27")
        # Subtle violet/cyan bioluminescent blossom tips
        flora = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", spores, 0.75), flora, "#8E6CF0")
        albedo = flora
        em = color_mix(nodes, links, spores, "#061F14", "#46D6C8")
        height = math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", v_f1, 0.55), math_op(nodes, links, "MULTIPLY", n_leaf, 0.35))

    elif key == "an18_planter_garden_soil":
        # Rich dark humus garden soil with pebbles & tiny crystal flecks
        v_f1, v_col = torus_voronoi(nodes, links, u, v, scale=10.0, feature="F1", randomness=0.92, radius=1.4)
        n_s = torus_noise(nodes, links, u, v, scale=8.0, detail=8, roughness=0.74)
        fleck = remap(nodes, links, torus_noise(nodes, links, u, v, scale=16.0, detail=3), 0.78, 0.84, 0.0, 1.0)
        soil = color_mix(nodes, links, remap(nodes, links, n_s, 0.25, 0.75, 0.0, 1.0), "#251C16", "#423326")
        soil = color_mix(nodes, links, remap(nodes, links, v_f1, 0.0, 0.4, 0.35, 0.0), soil, "#57483B")
        albedo = color_mix(nodes, links, math_op(nodes, links, "MULTIPLY", fleck, 0.65), soil, "#4490B0")
        height = math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", n_s, 0.48), math_op(nodes, links, "MULTIPLY", v_f1, 0.45))

    elif key == "an18_arcana_jade_alloy":
        # Polished verdigris-jade inlay enamel framed in antique gold lattice
        dia = periodic_diamond_lattice(nodes, links, u, v, freq=4, width=0.048)
        n_m = torus_noise(nodes, links, u, v, scale=4.5, detail=6, roughness=0.58, distortion=0.8)
        jade = color_mix(nodes, links, remap(nodes, links, n_m, 0.25, 0.75, 0.0, 1.0), "#165252", "#2F968F")
        albedo = color_mix(nodes, links, dia, jade, "#B38E43")
        height = math_op(nodes, links, "ADD", math_op(nodes, links, "MULTIPLY", n_m, 0.22), math_op(nodes, links, "MULTIPLY", dia, 0.50))

    else:
        raise ValueError(f"Unknown texture key: {key}")

    return mat, albedo, height, em


def bake_pass_image(scene, plane, mat, socket_out, out_path, res, pass_mode, bump_dist=0.05):
    """Bakes one seamless pass ('ALBEDO', 'EMISSIVE', or 'NORMAL') using Cycles CPU."""
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links

    # Ensure single output node + temporary shader for the pass
    for n in list(nodes):
        if n.bl_idname in ("ShaderNodeOutputMaterial", "ShaderNodeEmission", "ShaderNodeBsdfPrincipled", "ShaderNodeBump", "ShaderNodeTexImage"):
            if n.name.startswith("__BAKE_"):
                nodes.remove(n)

    out_node = add_node(nodes, "ShaderNodeOutputMaterial", loc=(600, 0))
    out_node.name = "__BAKE_OUT"

    img_name = f"__IMG_{os.path.basename(out_path)}"
    if img_name in bpy.data.images:
        bpy.data.images.remove(bpy.data.images[img_name])

    is_data = (pass_mode == "NORMAL")
    img = bpy.data.images.new(img_name, width=res, height=res, alpha=False, float_buffer=False)
    img.colorspace_settings.name = "Non-Color" if is_data else "sRGB"

    tex_node = add_node(nodes, "ShaderNodeTexImage", loc=(400, -250))
    tex_node.name = "__BAKE_TEX"
    tex_node.image = img
    for n in nodes:
        n.select = False
    tex_node.select = True
    nodes.active = tex_node

    if pass_mode in ("ALBEDO", "EMISSIVE"):
        em_node = add_node(nodes, "ShaderNodeEmission", loc=(350, 0))
        em_node.name = "__BAKE_EM"
        em_node.inputs["Strength"].default_value = 1.0
        links.new(socket_out, em_node.inputs["Color"])
        links.new(em_node.outputs["Emission"], out_node.inputs["Surface"])
        scene.cycles.samples = 1
        scene.render.bake.use_clear = True
        scene.render.bake.margin = 0
        scene.view_settings.view_transform = "Standard"
        scene.view_settings.look = "None"
        scene.view_settings.exposure = 0.0
        bpy.ops.object.bake(type="EMIT", margin=0)
    elif pass_mode == "NORMAL":
        bsdf = add_node(nodes, "ShaderNodeBsdfPrincipled", loc=(350, 0))
        bsdf.name = "__BAKE_BSDF"
        bump = add_node(nodes, "ShaderNodeBump", loc=(120, -40))
        bump.name = "__BAKE_BUMP"
        bump.inputs["Strength"].default_value = 1.0
        bump.inputs["Distance"].default_value = float(bump_dist)
        links.new(socket_out, bump.inputs["Height"])
        links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
        links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])
        scene.cycles.samples = 1
        scene.render.bake.use_clear = True
        scene.render.bake.margin = 0
        scene.render.bake.normal_space = "TANGENT"
        scene.render.bake.normal_r = "POS_X"
        scene.render.bake.normal_g = "POS_Y"
        scene.render.bake.normal_b = "POS_Z"
        scene.view_settings.view_transform = "Raw"
        scene.view_settings.look = "None"
        bpy.ops.object.bake(type="NORMAL", margin=0)

    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def load_all_existing_guids():
    guids = {}
    for root, _, files in os.walk(os.path.join(REPO_ROOT, "Game/Assets")):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            p = os.path.join(root, fn)
            try:
                with open(p, "r", encoding="utf-8", errors="ignore") as f:
                    for line in f:
                        if line.startswith("guid:"):
                            g = line.split(":", 1)[1].strip()
                            guids[p] = g
                            break
            except Exception:
                pass
    return guids


def make_unique_guid(seed_key: str, used_set: set):
    attempt = 0
    while True:
        h = hashlib.md5(f"an18_pbr:{seed_key}:{attempt}".encode("utf-8")).hexdigest()
        if h not in used_set:
            used_set.add(h)
            return h
        attempt += 1


def write_texture_meta(png_path: str, is_normal: bool, max_size: int, used_guids: set, existing_map: dict):
    meta_path = png_path + ".meta"
    if meta_path in existing_map:
        guid = existing_map[meta_path]
    else:
        guid = make_unique_guid(os.path.relpath(png_path, REPO_ROOT), used_guids)
    srgb = 0 if is_normal else 1
    linear = 1 if is_normal else 0
    tex_type = 1 if is_normal else 0
    content = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {srgb}
    linearTexture: {linear}
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: {tex_type}
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return guid


def run_bake(only_keys=None):
    os.makedirs(TEX_DIR, exist_ok=True)
    scene = clear_scene()

    # Build a clean 1x1 flat baking plane on Z=0 with exact [0,1] UV
    bpy.ops.mesh.primitive_plane_add(size=2.0, location=(0, 0, 0))
    plane = bpy.context.active_object
    plane.name = "BakePlane"
    bpy.ops.object.select_all(action="DESELECT")
    plane.select_set(True)
    bpy.context.view_layer.objects.active = plane

    existing_map = load_all_existing_guids()
    used_guids = set(existing_map.values())

    count = 0
    for key, spec in TEXTURE_SPECS.items():
        if only_keys and key not in only_keys:
            continue
        res = spec["res"]
        mat, albedo_sock, height_sock, em_sock = build_pbr_shader(key)
        plane.data.materials.clear()
        plane.data.materials.append(mat)

        alb_path = os.path.join(TEX_DIR, f"{key}_albedo.png")
        nrm_path = os.path.join(TEX_DIR, f"{key}_normal.png")
        bake_pass_image(scene, plane, mat, albedo_sock, alb_path, res, "ALBEDO")
        write_texture_meta(alb_path, False, res, used_guids, existing_map)
        count += 1

        bake_pass_image(scene, plane, mat, height_sock, nrm_path, res, "NORMAL", bump_dist=spec["bump_dist"])
        write_texture_meta(nrm_path, True, res, used_guids, existing_map)
        count += 1

        if spec["emissive"] and em_sock is not None:
            em_path = os.path.join(TEX_DIR, f"{key}_emissive.png")
            bake_pass_image(scene, plane, mat, em_sock, em_path, res, "EMISSIVE")
            write_texture_meta(em_path, False, res, used_guids, existing_map)
            count += 1

        bpy.data.materials.remove(mat)
        print(f"BAKED|{key}|res={res}|emissive={spec['emissive']}")

    print(f"BAKE_DONE|total_pngs={count}|texture_sets={len(TEXTURE_SPECS)}")


def run_manifest_update():
    with open(MANIFEST_PATH, "r", encoding="utf-8") as f:
        doc = json.load(f)

    target_set = set(TARGET_18)
    updated = 0
    for it in doc["items"]:
        an = it.get("assetName", "")
        if an not in target_set:
            continue
        tkey = resolve_texture_key(an, it.get("originalName", ""))
        spec = TEXTURE_SPECS[tkey]
        it["albedo"] = f"Textures/AureaNexo/Assets/{tkey}_albedo"
        it["normal"] = f"Textures/AureaNexo/Assets/{tkey}_normal"
        it["emissive"] = f"Textures/AureaNexo/Assets/{tkey}_emissive" if spec["emissive"] else ""
        it["baseColor"] = [0.8, 0.8, 0.8, 1.0]
        it["metallic"] = round(float(spec["metallic"]), 3)
        it["smoothness"] = round(float(spec["smoothness"]), 3)
        it["emissionColor"] = [1.0, 1.0, 1.0]
        it["emissionStrength"] = round(float(spec["em_str"]), 3) if spec["emissive"] else 0.0
        updated += 1

    # Recompute counts accurately
    unique_assets = set(it.get("assetName", "") for it in doc["items"] if it.get("assetName"))
    doc["assetCount"] = len(unique_assets)
    doc["materialCount"] = len(doc["items"])

    tmp_path = MANIFEST_PATH + ".tmp"
    with open(tmp_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(doc, f, indent=2, ensure_ascii=False)
        f.write("\n")
    os.replace(tmp_path, MANIFEST_PATH)
    print(f"MANIFEST_UPDATED|slots={updated}|assetCount={doc['assetCount']}|materialCount={doc['materialCount']}")


def build_textured_qa_material(entry):
    mat = bpy.data.materials.new(name=f"QA_{entry['materialName']}")
    mat.use_nodes = True
    nt = mat.node_tree
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    out = add_node(nodes, "ShaderNodeOutputMaterial", loc=(500, 0))
    bsdf = add_node(nodes, "ShaderNodeBsdfPrincipled", loc=(200, 0))
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    bsdf.inputs["Metallic"].default_value = float(entry.get("metallic", 0.0))
    bsdf.inputs["Roughness"].default_value = max(0.08, min(0.95, 1.0 - float(entry.get("smoothness", 0.5))))

    alb = entry.get("albedo", "")
    if alb:
        ap = os.path.join(RES_ROOT, alb + ".png")
        if os.path.isfile(ap):
            tn = add_node(nodes, "ShaderNodeTexImage", loc=(-300, 200))
            tn.image = bpy.data.images.load(ap, check_existing=True)
            tn.image.colorspace_settings.name = "sRGB"
            links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])

    nrm = entry.get("normal", "")
    if nrm:
        np_path = os.path.join(RES_ROOT, nrm + ".png")
        if os.path.isfile(np_path):
            tn = add_node(nodes, "ShaderNodeTexImage", loc=(-450, -150))
            tn.image = bpy.data.images.load(np_path, check_existing=True)
            tn.image.colorspace_settings.name = "Non-Color"
            nm = add_node(nodes, "ShaderNodeNormalMap", loc=(-120, -150))
            nm.inputs["Strength"].default_value = 0.85
            links.new(tn.outputs["Color"], nm.inputs["Color"])
            links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    em = entry.get("emissive", "")
    em_str = float(entry.get("emissionStrength", 0.0))
    if em and em_str > 0.01:
        ep = os.path.join(RES_ROOT, em + ".png")
        if os.path.isfile(ep):
            tn = add_node(nodes, "ShaderNodeTexImage", loc=(-300, -450))
            tn.image = bpy.data.images.load(ep, check_existing=True)
            tn.image.colorspace_settings.name = "sRGB"
            links.new(tn.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = em_str
    return mat


def run_qa_renders():
    os.makedirs(QA_SCRATCH_DIR, exist_ok=True)
    with open(MANIFEST_PATH, "r", encoding="utf-8") as f:
        doc = json.load(f)
    by_asset = {}
    for it in doc["items"]:
        by_asset.setdefault(it["assetName"], []).append(it)

    fbx_map = {
        os.path.splitext(os.path.basename(p))[0]: p
        for p in glob.glob(os.path.join(MODELS_DIR, "**/*.fbx"), recursive=True)
    }

    for asset_name in TARGET_18:
        out_png = os.path.join(QA_SCRATCH_DIR, f"{asset_name}.png")
        if os.path.isfile(out_png) and os.path.getsize(out_png) > 10000:
            print(f"QA_SKIP|{asset_name}")
            continue
        scene = clear_scene()
        scene.render.resolution_x = 384
        scene.render.resolution_y = 384
        scene.render.resolution_percentage = 100
        scene.cycles.samples = 8
        scene.cycles.max_bounces = 2
        scene.cycles.diffuse_bounces = 1
        scene.cycles.glossy_bounces = 1
        scene.cycles.transmission_bounces = 1
        scene.cycles.use_denoising = False
        scene.view_settings.view_transform = "AgX"
        try:
            scene.view_settings.look = "AgX - Medium High Contrast"
        except Exception:
            scene.view_settings.look = "None"
        scene.view_settings.exposure = 0.25

        # Subtle twilight studio world so metals reflect cleanly (zero black metals!)
        world = bpy.data.worlds.new("QAWorld")
        scene.world = world
        world.use_nodes = True
        wnt = world.node_tree
        wnt.nodes.clear()
        wout = wnt.nodes.new("ShaderNodeOutputWorld")
        wbg = wnt.nodes.new("ShaderNodeBackground")
        wbg.inputs["Strength"].default_value = 0.95
        wgrad = wnt.nodes.new("ShaderNodeTexGradient")
        wgrad.gradient_type = "LINEAR"
        wtc = wnt.nodes.new("ShaderNodeTexCoord")
        wmp = wnt.nodes.new("ShaderNodeMapping")
        wmp.inputs["Rotation"].default_value = (0.0, math.radians(90.0), 0.0)
        wramp = wnt.nodes.new("ShaderNodeValToRGB")
        wramp.color_ramp.elements[0].position = 0.0
        wramp.color_ramp.elements[0].color = (0.04, 0.05, 0.09, 1.0)
        wramp.color_ramp.elements[1].position = 1.0
        wramp.color_ramp.elements[1].color = (0.28, 0.34, 0.50, 1.0)
        wnt.links.new(wtc.outputs["Generated"], wmp.inputs["Vector"])
        wnt.links.new(wmp.outputs["Vector"], wgrad.inputs["Vector"])
        wnt.links.new(wgrad.outputs["Fac"], wramp.inputs["Fac"])
        wnt.links.new(wramp.outputs["Color"], wbg.inputs["Color"])
        wnt.links.new(wbg.outputs["Background"], wout.inputs["Surface"])

        fp = fbx_map[asset_name]
        bpy.ops.import_scene.fbx(filepath=fp)
        meshes = [o for o in scene.objects if o.type == "MESH"]
        entries = by_asset.get(asset_name, [])
        qa_mats = [build_textured_qa_material(e) for e in entries]
        by_mat_name = {e["materialName"]: m for e, m in zip(entries, qa_mats)}

        for obj in meshes:
            for idx in range(len(obj.material_slots)):
                slot = obj.material_slots[idx]
                orig_mname = slot.material.name if slot.material else ""
                m = by_mat_name.get(orig_mname)
                if m is None and idx < len(qa_mats):
                    m = qa_mats[idx]
                if m is None and qa_mats:
                    m = qa_mats[0]
                if m is not None:
                    slot.material = m

        # Compute world bbox
        mins = mathutils.Vector((1e9, 1e9, 1e9))
        maxs = mathutils.Vector((-1e9, -1e9, -1e9))
        for obj in meshes:
            for corner in obj.bound_box:
                wc = obj.matrix_world @ mathutils.Vector(corner)
                mins.x = min(mins.x, wc.x)
                mins.y = min(mins.y, wc.y)
                mins.z = min(mins.z, wc.z)
                maxs.x = max(maxs.x, wc.x)
                maxs.y = max(maxs.y, wc.y)
                maxs.z = max(maxs.z, wc.z)
        center = (mins + maxs) * 0.5
        size = maxs - mins
        radius = max(size.length * 0.5, 0.5)

        # Studio pedestal floor slightly below min Z
        bpy.ops.mesh.primitive_circle_add(vertices=48, radius=radius * 2.2, fill_type="NGON", location=(center.x, center.y, mins.z - radius * 0.005))
        floor = bpy.context.active_object
        fmat = bpy.data.materials.new("Floor")
        fmat.use_nodes = True
        fb = fmat.node_tree.nodes.get("Principled BSDF")
        fb.inputs["Base Color"].default_value = (0.045, 0.052, 0.080, 1.0)
        fb.inputs["Roughness"].default_value = 0.42
        fb.inputs["Metallic"].default_value = 0.25
        floor.data.materials.append(fmat)

        # 3-point studio area lights scaled cleanly to object radius
        def add_area(name, offset_dir, energy_scale, size_scale, color):
            ldata = bpy.data.lights.new(name, type="AREA")
            ldata.energy = energy_scale * (radius ** 2) * 18.0
            ldata.size = radius * size_scale
            ldata.color = color
            lobj = bpy.data.objects.new(name, ldata)
            scene.collection.objects.link(lobj)
            pos = center + mathutils.Vector(offset_dir).normalized() * (radius * 2.8)
            lobj.location = pos
            d = center - pos
            lobj.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()

        add_area("Key", (1.2, -1.5, 1.15), 2.8, 1.6, (1.0, 0.94, 0.84))
        add_area("Fill", (-1.5, -0.7, 0.65), 1.4, 2.2, (0.68, 0.82, 1.0))
        add_area("Rim", (-0.6, 1.6, 1.25), 2.4, 1.4, (0.48, 0.85, 1.0))

        # Camera at flattering 3/4 view
        cdata = bpy.data.cameras.new("Cam")
        cdata.lens = 45.0
        cdata.clip_start = max(0.01, radius * 0.02)
        cdata.clip_end = radius * 30.0
        cobj = bpy.data.objects.new("Cam", cdata)
        scene.collection.objects.link(cobj)
        elev = 0.62 if "grate" in asset_name else (0.50 if "steps" in asset_name else 0.42)
        cdir = mathutils.Vector((1.05, -1.25, elev)).normalized()
        # Extra slight pullback for wide freighter / tall monuments
        cpos = center + cdir * (radius * 2.55)
        cobj.location = cpos
        cobj.rotation_euler = (center - cpos).to_track_quat("-Z", "Y").to_euler()
        scene.camera = cobj

        out_png = os.path.join(QA_SCRATCH_DIR, f"{asset_name}.png")
        scene.render.filepath = out_png
        bpy.ops.render.render(write_still=True)
        print(f"QA_RENDERED|{asset_name}|{out_png}")


def main():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    parser = argparse.ArgumentParser()
    parser.add_argument("--mode", choices=["all", "bake", "manifest", "qa"], default="all")
    parser.add_argument("--only", default="", help="Comma-separated texture keys to bake")
    args = parser.parse_args(argv)

    if args.mode in ("all", "bake"):
        only_set = set(x.strip() for x in args.only.split(",") if x.strip()) or None
        run_bake(only_keys=only_set)
    if args.mode in ("all", "manifest"):
        run_manifest_update()
    if args.mode in ("all", "qa"):
        run_qa_renders()


if __name__ == "__main__":
    main()
