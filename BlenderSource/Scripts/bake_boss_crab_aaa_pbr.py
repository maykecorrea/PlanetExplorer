"""
Bake AAA 2K PBR textures (Albedo, Normal, Selective Emissive) directly onto
boss_colosso_caranguejo_cosmico.fbx's existing UV map in Blender 3.3.21 LTS,
faithful to the official concept art (Cosmic_crab_monster_boss_standing_baae3b32.jpg):
  - Deep weathered volcanic obsidian basalt carapace & armored legs (real Cycles AO + rocky crevices + crisp edge wear)
  - Forged weathered steel/iron swords stuck in the back + dark crimson tattered pennant banner
  - Cosmic amethyst-violet to glowing magenta-crimson crystal spikes & starry nebula pincer blades
  - Piercing glowing magenta eyes on the face
  - ZERO FBX bone/animation changes!
"""
import os
import math
import bpy
from mathutils import Vector

FBX_PATH = r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun\boss_colosso_caranguejo_cosmico.fbx"
OUT_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\KharDun"
PREVIEW_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\56ad6d10-33a9-477c-9aca-4919d42f4f79\scratch\boss_aaa_preview"

OUT_ALBEDO = os.path.join(OUT_DIR, "boss_colosso_caranguejo_cosmico_albedo.png")
OUT_NORMAL = os.path.join(OUT_DIR, "boss_colosso_caranguejo_cosmico_normal.png")
OUT_EMISSIVE = os.path.join(OUT_DIR, "boss_colosso_caranguejo_cosmico_emissive.png")

TEX_SIZE = 1024

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)


def clamp01(v):
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 1.0 if x >= edge1 else 0.0
    t = clamp01((x - edge0) / (edge1 - edge0))
    return t * t * (3.0 - 2.0 * t)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX_PATH)

mesh_obj = next((o for o in bpy.data.objects if o.type == "MESH"), None)
arm_obj = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
if mesh_obj is None:
    raise RuntimeError("Boss mesh not found in FBX!")

# Ensure rest pose (frame 0 / pose cleared) so coordinates match bind pose cleanly
if arm_obj is not None:
    arm_obj.data.pose_position = "REST"
bpy.context.view_layer.update()

me = mesh_obj.data
vg_names = {g.index: g.name for g in mesh_obj.vertex_groups}

# Precompute approximate dome height profile of the shell to separate protruding swords vs carapace
# Shell dome center roughly (x=0, y=0.22, z=0.52), ellipsoid radii approx (0.48, 0.45, 0.40)
def shell_surface_z(x, y):
    dx = x / 0.48
    dy = (y - 0.22) / 0.45
    r2 = dx * dx + dy * dy
    if r2 >= 1.0:
        return 0.56
    return 0.52 + 0.39 * math.sqrt(max(0.0, 1.0 - r2))


# Compute vertex masks stored in Color Attribute "BossMask":
#   R = Forged Steel Swords (stuck in back)
#   G = Cosmic Amethyst/Magenta Crystals (pincer tips + shoulder/shell spikes)
#   B = Tattered Crimson Banner Cloth (top waving strips of tallest sword)
#   A = Piercing Magenta Eyes (front face eye sockets)
if "BossMask" in me.color_attributes:
    me.color_attributes.remove(me.color_attributes["BossMask"])
mask_attr = me.color_attributes.new(name="BossMask", type="BYTE_COLOR", domain="CORNER")

# Build per-vertex local prominence (distance from average neighbor position) to detect crystal spikes!
adj = [[] for _ in range(len(me.vertices))]
for e in me.edges:
    v0, v1 = e.vertices[0], e.vertices[1]
    adj[v0].append(v1)
    adj[v1].append(v0)

v_coords = [v.co.copy() for v in me.vertices]
v_normals = [v.normal.copy() for v in me.vertices]

# 2-pass smoothed position for sharp protrusion detection (spikes & blade ridges)
smooth1 = []
for i, co in enumerate(v_coords):
    nb = adj[i]
    if not nb:
        smooth1.append(co.copy())
    else:
        acc = Vector((0.0, 0.0, 0.0))
        for j in nb:
            acc += v_coords[j]
        smooth1.append(acc / len(nb))

smooth2 = []
for i, co in enumerate(smooth1):
    nb = adj[i]
    if not nb:
        smooth2.append(co.copy())
    else:
        acc = Vector((0.0, 0.0, 0.0))
        for j in nb:
            acc += smooth1[j]
        smooth2.append(acc / len(nb))

vert_masks = [None] * len(me.vertices)
for i, v in enumerate(me.vertices):
    co = v_coords[i]
    nrm = v_normals[i]
    protrusion = (co - smooth2[i]).dot(nrm)  # positive on convex spikes/edges, negative in crevices

    # Bone weights lookup
    w_pincer = 0.0
    w_head = 0.0
    w_shoulder = 0.0
    for g in v.groups:
        gn = vg_names.get(g.group, "")
        if "FrontToe" in gn or "FrontFoot" in gn:
            w_pincer += g.weight
        elif gn in ("Head", "Jaw"):
            w_head += g.weight
        elif "Shoulder" in gn or "Arm" in gn:
            w_shoulder += g.weight

    x, y, z = co.x, co.y, co.z
    dome_z = shell_surface_z(x, y)
    above_dome = z - dome_z

    # 1) SWORDS: protruding high above the volcanic shell dome (Z > 0.86 or clearly above ellipsoid dome)
    sword_mask = smoothstep(0.03, 0.11, above_dome) * smoothstep(0.82, 0.92, z)
    # Also catch lower sword blades angled out of upper flanks
    if z > 0.78 and abs(x) < 0.65 and y > -0.10 and y < 0.72 and above_dome > 0.06:
        sword_mask = max(sword_mask, smoothstep(0.06, 0.14, above_dome))

    # 2) TATTERED BANNER CLOTH: waving cloth ribbons high up on the tallest sword (Z > 1.18 and offset horizontally)
    banner_mask = 0.0
    if z > 1.14:
        # Banner streams extend off to one side of the tallest sword hilt at top
        dist_from_top_blade = abs(x - 0.14) + abs(y - 0.34)
        banner_mask = smoothstep(1.16, 1.26, z) * smoothstep(0.18, 0.36, dist_from_top_blade)
        if banner_mask > 0.3:
            sword_mask *= (1.0 - banner_mask)

    # 3) COSMIC PINCER TIPS & AMETHYST CRYSTAL SPIKES:
    # (a) Giant front claw pincer blades (forward -Y tips of LeftFrontToeBase / RightFrontToeBase)
    claw_tip = smoothstep(-0.48, -0.78, y) * smoothstep(0.22, 0.45, abs(x)) * smoothstep(0.05, 0.55, w_pincer + 0.35)
    # Claw ridge spikes along top of claws
    claw_ridge_spikes = smoothstep(-0.22, -0.58, y) * smoothstep(0.32, 0.55, abs(x)) * smoothstep(0.38, 0.58, z) * smoothstep(0.008, 0.024, protrusion)

    # (b) Sharp protruding crystal spikes on shoulders, carapace rim, and rear/flanks (NOT on swords!)
    in_shell_band = smoothstep(0.34, 0.52, z) * (1.0 - smoothstep(0.86, 0.96, z))
    spike_prom = smoothstep(0.011, 0.028, protrusion)
    # Concentrate spikes on upper shoulders / back carapace / rear ridge like the concept art
    flank_or_back = max(
        smoothstep(0.26, 0.46, abs(x)) * smoothstep(-0.12, 0.35, y),  # shoulder crystal clusters
        smoothstep(0.20, 0.55, y) * smoothstep(0.45, 0.72, z),        # rear dome crystal spines
        smoothstep(-0.30, -0.05, y) * (1.0 - smoothstep(0.08, 0.24, abs(x))) * smoothstep(0.58, 0.74, z), # brow horns
    )
    shell_spikes = in_shell_band * spike_prom * (0.28 + 0.72 * flank_or_back)

    crystal_mask = clamp01(max(claw_tip * 0.95, max(claw_ridge_spikes * 0.95, shell_spikes)))
    crystal_mask *= (1.0 - clamp01(sword_mask * 1.4)) * (1.0 - banner_mask)

    # 4) GLOWING MAGENTA EYES: two symmetric forward-facing points on Head above Jaw
    # Left & right eyes near x = +/-0.095, y = -0.34..-0.44, z = 0.48..0.58, facing -Y
    eye_mask = 0.0
    if y < -0.22 and abs(x) < 0.22 and 0.43 < z < 0.62 and nrm.y < -0.35:
        d_eye_l = math.sqrt((x - 0.085) ** 2 / (0.048 ** 2) + (z - 0.525) ** 2 / (0.036 ** 2) + (y + 0.36) ** 2 / (0.11 ** 2))
        d_eye_r = math.sqrt((x + 0.085) ** 2 / (0.048 ** 2) + (z - 0.525) ** 2 / (0.036 ** 2) + (y + 0.36) ** 2 / (0.11 ** 2))
        eye_mask = max(1.0 - smoothstep(0.45, 1.05, d_eye_l), 1.0 - smoothstep(0.45, 1.05, d_eye_r))
        eye_mask *= smoothstep(-0.30, -0.65, nrm.y)

    vert_masks[i] = (clamp01(sword_mask), clamp01(crystal_mask), clamp01(banner_mask), clamp01(eye_mask))

for poly in me.polygons:
    for loop_idx in poly.loop_indices:
        vi = me.loops[loop_idx].vertex_index
        mask_attr.data[loop_idx].color = vert_masks[vi]

print("[BAKE_BOSS] Anatomical vertex masks painted successfully!")

# Build Cycles AAA Procedural Material for Baking
mat = bpy.data.materials.new(name="BossCrab_AAA_BakeMat")
mat.use_nodes = True
nt = mat.node_tree
nt.nodes.clear()

out_node = nt.nodes.new("ShaderNodeOutputMaterial")
bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
nt.links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

# Geometry / Texture Coords / Masks
tex_coord = nt.nodes.new("ShaderNodeTexCoord")
geom = nt.nodes.new("ShaderNodeNewGeometry")
mask_node = nt.nodes.new("ShaderNodeAttribute")
mask_node.attribute_name = "BossMask"
sep_mask = nt.nodes.new("ShaderNodeSeparateColor")
nt.links.new(mask_node.outputs["Color"], sep_mask.inputs["Color"])

# Real Cycles Ambient Occlusion (crisp crevices in basalt shell, leg joints & sword hilts!)
ao_node = nt.nodes.new("ShaderNodeAmbientOcclusion")
ao_node.samples = 4
ao_node.inputs["Distance"].default_value = 0.28

ao_ramp = nt.nodes.new("ShaderNodeValToRGB")
ao_ramp.color_ramp.elements[0].position = 0.18
ao_ramp.color_ramp.elements[0].color = (0.12, 0.12, 0.14, 1.0)
ao_ramp.color_ramp.elements[1].position = 0.88
ao_ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
nt.links.new(ao_node.outputs["AO"], ao_ramp.inputs["Fac"])

# Pointiness edge highlight for sharp rock ridges & forged steel edges
point_ramp = nt.nodes.new("ShaderNodeValToRGB")
point_ramp.color_ramp.elements[0].position = 0.46
point_ramp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
point_ramp.color_ramp.elements[1].position = 0.58
point_ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
nt.links.new(geom.outputs["Pointiness"], point_ramp.inputs["Fac"])

# === 1. VOLCANIC OBSIDIAN BASALT ROCK CARAPACE & ARMORED LEGS ===
rock_noise = nt.nodes.new("ShaderNodeTexNoise")
rock_noise.inputs["Scale"].default_value = 14.0
rock_noise.inputs["Detail"].default_value = 10.0
rock_noise.inputs["Roughness"].default_value = 0.68
nt.links.new(tex_coord.outputs["Object"], rock_noise.inputs["Vector"])

rock_vor = nt.nodes.new("ShaderNodeTexVoronoi")
rock_vor.feature = "DISTANCE_TO_EDGE"
rock_vor.inputs["Scale"].default_value = 16.0
nt.links.new(tex_coord.outputs["Object"], rock_vor.inputs["Vector"])

# Rock base dark charcoal-obsidian to slate mineral tone
rock_col_ramp = nt.nodes.new("ShaderNodeValToRGB")
rock_col_ramp.color_ramp.elements[0].position = 0.25
rock_col_ramp.color_ramp.elements[0].color = (0.032, 0.030, 0.042, 1.0)  # deep volcanic obsidian
rock_col_ramp.color_ramp.elements[1].position = 0.78
rock_col_ramp.color_ramp.elements[1].color = (0.115, 0.112, 0.140, 1.0)  # weathered basalt highlight
nt.links.new(rock_noise.outputs["Fac"], rock_col_ramp.inputs["Fac"])

# Edge wear lift on sharp carapace ridges (crisp volcanic stone)
rock_edge_mix = nt.nodes.new("ShaderNodeMixRGB")
rock_edge_mix.blend_type = "MIX"
rock_edge_mix.inputs["Color2"].default_value = (0.24, 0.23, 0.28, 1.0)
edge_scale = nt.nodes.new("ShaderNodeMath")
edge_scale.operation = "MULTIPLY"
edge_scale.inputs[1].default_value = 0.58
nt.links.new(point_ramp.outputs["Color"], edge_scale.inputs[0])
nt.links.new(edge_scale.outputs["Value"], rock_edge_mix.inputs["Fac"])
nt.links.new(rock_col_ramp.outputs["Color"], rock_edge_mix.inputs["Color1"])

# Multiply rock by Cycles AO for rich depth in every crack/joint
rock_ao_mul = nt.nodes.new("ShaderNodeMixRGB")
rock_ao_mul.blend_type = "MULTIPLY"
rock_ao_mul.inputs["Fac"].default_value = 1.0
nt.links.new(rock_edge_mix.outputs["Color"], rock_ao_mul.inputs["Color1"])
nt.links.new(ao_ramp.outputs["Color"], rock_ao_mul.inputs["Color2"])

# Subtle deep crimson-amethyst fissure veins inside deepest rock cracks (voronoi distance to edge)
crack_ramp = nt.nodes.new("ShaderNodeValToRGB")
crack_ramp.color_ramp.elements[0].position = 0.00
crack_ramp.color_ramp.elements[0].color = (1.0, 1.0, 1.0, 1.0)
crack_ramp.color_ramp.elements[1].position = 0.055
crack_ramp.color_ramp.elements[1].color = (0.0, 0.0, 0.0, 1.0)
nt.links.new(rock_vor.outputs["Distance"], crack_ramp.inputs["Fac"])

# Only allow faint cracks in deep AO areas of carapace (not everywhere)
inv_ao = nt.nodes.new("ShaderNodeMath")
inv_ao.operation = "SUBTRACT"
inv_ao.inputs[0].default_value = 0.65
nt.links.new(ao_node.outputs["AO"], inv_ao.inputs[1])
crack_ao = nt.nodes.new("ShaderNodeMath")
crack_ao.operation = "MULTIPLY"
crack_ao.use_clamp = True
nt.links.new(crack_ramp.outputs["Color"], crack_ao.inputs[0])
nt.links.new(inv_ao.outputs["Value"], crack_ao.inputs[1])

# === 2. FORGED WEATHERED STEEL SWORDS & RUSTED IRON HILTS ===
steel_noise = nt.nodes.new("ShaderNodeTexNoise")
steel_noise.inputs["Scale"].default_value = 26.0
steel_noise.inputs["Detail"].default_value = 8.0
nt.links.new(tex_coord.outputs["Object"], steel_noise.inputs["Vector"])

steel_ramp = nt.nodes.new("ShaderNodeValToRGB")
steel_ramp.color_ramp.elements[0].position = 0.28
steel_ramp.color_ramp.elements[0].color = (0.20, 0.17, 0.16, 1.0)   # rusted forged iron shadow
e_mid = steel_ramp.color_ramp.elements.new(0.55)
e_mid.color = (0.38, 0.39, 0.43, 1.0)                                # weathered steel
steel_ramp.color_ramp.elements[2].position = 0.82
steel_ramp.color_ramp.elements[2].color = (0.62, 0.64, 0.69, 1.0)    # gleaming blade edge
nt.links.new(steel_noise.outputs["Fac"], steel_ramp.inputs["Fac"])

steel_ao = nt.nodes.new("ShaderNodeMixRGB")
steel_ao.blend_type = "MULTIPLY"
steel_ao.inputs["Fac"].default_value = 0.85
nt.links.new(steel_ramp.outputs["Color"], steel_ao.inputs["Color1"])
nt.links.new(ao_ramp.outputs["Color"], steel_ao.inputs["Color2"])

# === 3. TATTERED DARK CRIMSON BANNER ===
banner_col = nt.nodes.new("ShaderNodeMixRGB")
banner_col.blend_type = "MIX"
banner_col.inputs["Color1"].default_value = (0.14, 0.032, 0.048, 1.0)
banner_col.inputs["Color2"].default_value = (0.26, 0.068, 0.085, 1.0)
nt.links.new(steel_noise.outputs["Fac"], banner_col.inputs["Fac"])

# === 4. COSMIC AMETHYST-TO-MAGENTA CRYSTAL SPIKES & STARRY CLAW PINCERS ===
star_vor = nt.nodes.new("ShaderNodeTexVoronoi")
star_vor.inputs["Scale"].default_value = 55.0
nt.links.new(tex_coord.outputs["Object"], star_vor.inputs["Vector"])

star_ramp = nt.nodes.new("ShaderNodeValToRGB")
star_ramp.color_ramp.elements[0].position = 0.00
star_ramp.color_ramp.elements[0].color = (1.0, 1.0, 1.0, 1.0)
star_ramp.color_ramp.elements[1].position = 0.11
star_ramp.color_ramp.elements[1].color = (0.0, 0.0, 0.0, 1.0)
nt.links.new(star_vor.outputs["Distance"], star_ramp.inputs["Fac"])

crys_ramp = nt.nodes.new("ShaderNodeValToRGB")
crys_ramp.color_ramp.elements[0].position = 0.30
crys_ramp.color_ramp.elements[0].color = (0.18, 0.035, 0.42, 1.0)    # deep cosmic amethyst
e_c = crys_ramp.color_ramp.elements.new(0.62)
e_c.color = (0.58, 0.075, 0.56, 1.0)                                 # luminous violet-magenta
crys_ramp.color_ramp.elements[2].position = 0.88
crys_ramp.color_ramp.elements[2].color = (0.95, 0.16, 0.44, 1.0)     # hot magenta-crimson tip
nt.links.new(point_ramp.outputs["Color"], crys_ramp.inputs["Fac"])

# Add subtle starry cosmos sparkles on crystal/claw surface
crys_stars = nt.nodes.new("ShaderNodeMixRGB")
crys_stars.blend_type = "ADD"
crys_stars.inputs["Fac"].default_value = 0.65
nt.links.new(crys_ramp.outputs["Color"], crys_stars.inputs["Color1"])
nt.links.new(star_ramp.outputs["Color"], crys_stars.inputs["Color2"])

# === BLEND ALL ALBEDO REGIONS ===
mix_crys = nt.nodes.new("ShaderNodeMixRGB")
nt.links.new(sep_mask.outputs["Green"], mix_crys.inputs["Fac"])
nt.links.new(rock_ao_mul.outputs["Color"], mix_crys.inputs["Color1"])
nt.links.new(crys_stars.outputs["Color"], mix_crys.inputs["Color2"])

mix_sword = nt.nodes.new("ShaderNodeMixRGB")
nt.links.new(sep_mask.outputs["Red"], mix_sword.inputs["Fac"])
nt.links.new(mix_crys.outputs["Color"], mix_sword.inputs["Color1"])
nt.links.new(steel_ao.outputs["Color"], mix_sword.inputs["Color2"])

mix_banner = nt.nodes.new("ShaderNodeMixRGB")
nt.links.new(sep_mask.outputs["Blue"], mix_banner.inputs["Fac"])
nt.links.new(mix_sword.outputs["Color"], mix_banner.inputs["Color1"])
nt.links.new(banner_col.outputs["Color"], mix_banner.inputs["Color2"])

# Eyes albedo
mix_eye = nt.nodes.new("ShaderNodeMixRGB")
mix_eye.inputs["Color2"].default_value = (1.0, 0.25, 0.72, 1.0)
nt.links.new(mask_node.outputs["Alpha"], mix_eye.inputs["Fac"])
nt.links.new(mix_banner.outputs["Color"], mix_eye.inputs["Color1"])

nt.links.new(mix_eye.outputs["Color"], bsdf.inputs["Base Color"])

# === SELECTIVE EMISSIVE (PURE BLACK on rock/legs/swords/banner; GLOWING ONLY on crystals, claw tips, eyes & deep veins!) ===
em_crys = nt.nodes.new("ShaderNodeMixRGB")
em_crys.inputs["Color1"].default_value = (0.0, 0.0, 0.0, 1.0)
nt.links.new(sep_mask.outputs["Green"], em_crys.inputs["Fac"])
nt.links.new(crys_stars.outputs["Color"], em_crys.inputs["Color2"])

# Deep crimson-violet micro-fissure glow in deepest basalt cracks (very restrained!)
em_crack_col = nt.nodes.new("ShaderNodeMixRGB")
em_crack_col.inputs["Color1"].default_value = (0.0, 0.0, 0.0, 1.0)
em_crack_col.inputs["Color2"].default_value = (0.45, 0.06, 0.16, 1.0)
crack_not_sword = nt.nodes.new("ShaderNodeMath")
crack_not_sword.operation = "MULTIPLY"
inv_sword = nt.nodes.new("ShaderNodeMath")
inv_sword.operation = "SUBTRACT"
inv_sword.inputs[0].default_value = 1.0
nt.links.new(sep_mask.outputs["Red"], inv_sword.inputs[1])
nt.links.new(crack_ao.outputs["Value"], crack_not_sword.inputs[0])
nt.links.new(inv_sword.outputs["Value"], crack_not_sword.inputs[1])
nt.links.new(crack_not_sword.outputs["Value"], em_crack_col.inputs["Fac"])

em_sum1 = nt.nodes.new("ShaderNodeMixRGB")
em_sum1.blend_type = "ADD"
em_sum1.inputs["Fac"].default_value = 0.55
nt.links.new(em_crys.outputs["Color"], em_sum1.inputs["Color1"])
nt.links.new(em_crack_col.outputs["Color"], em_sum1.inputs["Color2"])

em_final = nt.nodes.new("ShaderNodeMixRGB")
em_final.inputs["Color2"].default_value = (1.0, 0.18, 0.68, 1.0)
nt.links.new(mask_node.outputs["Alpha"], em_final.inputs["Fac"])
nt.links.new(em_sum1.outputs["Color"], em_final.inputs["Color1"])

nt.links.new(em_final.outputs["Color"], bsdf.inputs["Emission"])
bsdf.inputs["Emission Strength"].default_value = 1.0

# === SURFACE RELIEF NORMAL (Volcanic rock grain + voronoi cracks) ===
bump_mix = nt.nodes.new("ShaderNodeMath")
bump_mix.operation = "MULTIPLY_ADD"
bump_mix.inputs[1].default_value = 0.65
nt.links.new(rock_noise.outputs["Fac"], bump_mix.inputs[0])
nt.links.new(rock_vor.outputs["Distance"], bump_mix.inputs[2])

bump_node = nt.nodes.new("ShaderNodeBump")
bump_node.inputs["Strength"].default_value = 0.55
bump_node.inputs["Distance"].default_value = 0.018
nt.links.new(bump_mix.outputs["Value"], bump_node.inputs["Height"])
nt.links.new(bump_node.outputs["Normal"], bsdf.inputs["Normal"])

# Assign material cleanly
mesh_obj.data.materials.clear()
mesh_obj.data.materials.append(mat)

# Configure Cycles CPU Baking
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 16
scene.cycles.use_denoising = False
scene.render.bake.margin = 16
scene.render.bake.margin_type = "EXTEND"

bpy.ops.object.select_all(action="DESELECT")
mesh_obj.select_set(True)
bpy.context.view_layer.objects.active = mesh_obj


def bake_pass(bake_type, img_name, out_path, colorspace="sRGB", pass_filter=None, samples=4):
    scene.cycles.samples = samples
    img = bpy.data.images.new(name=img_name, width=TEX_SIZE, height=TEX_SIZE, alpha=False)
    img.colorspace_settings.name = colorspace
    tex_node = nt.nodes.new("ShaderNodeTexImage")
    tex_node.image = img
    for n in nt.nodes:
        n.select = False
    tex_node.select = True
    nt.nodes.active = tex_node

    if pass_filter is not None:
        bpy.ops.object.bake(type=bake_type, pass_filter=pass_filter)
    else:
        bpy.ops.object.bake(type=bake_type)

    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    nt.nodes.remove(tex_node)
    print(f"[BAKE_OK] {bake_type} -> {out_path} ({os.path.getsize(out_path)/1024:.1f} KB)")
    return img


# 1) Bake DIFFUSE Color (Albedo with AO & edge wear)
alb_img = bake_pass("DIFFUSE", "BossAlbedoBake", OUT_ALBEDO, colorspace="sRGB", pass_filter={"COLOR"}, samples=4)

# 2) Bake EMIT (Selective emissive map — deterministic at 2 samples)
em_img = bake_pass("EMIT", "BossEmissiveBake", OUT_EMISSIVE, colorspace="sRGB", samples=2)

# 3) Bake NORMAL (Tangent-space rock + chitin + steel relief — deterministic at 1 sample)
nrm_img = bake_pass("NORMAL", "BossNormalBake", OUT_NORMAL, colorspace="Non-Color", samples=1)

# === STUDIO RENDER VERIFICATION USING THE EXACT BAKED PNGs ===
preview_mat = bpy.data.materials.new(name="BossCrab_BakedPreview")
preview_mat.use_nodes = True
pnt = preview_mat.node_tree
pnt.nodes.clear()
p_out = pnt.nodes.new("ShaderNodeOutputMaterial")
p_bsdf = pnt.nodes.new("ShaderNodeBsdfPrincipled")
p_bsdf.inputs["Metallic"].default_value = 0.25
p_bsdf.inputs["Roughness"].default_value = 0.45
p_bsdf.inputs["Emission Strength"].default_value = 1.65
pnt.links.new(p_bsdf.outputs["BSDF"], p_out.inputs["Surface"])

p_alb = pnt.nodes.new("ShaderNodeTexImage")
p_alb.image = alb_img
pnt.links.new(p_alb.outputs["Color"], p_bsdf.inputs["Base Color"])

p_em = pnt.nodes.new("ShaderNodeTexImage")
p_em.image = em_img
pnt.links.new(p_em.outputs["Color"], p_bsdf.inputs["Emission"])

p_nrm = pnt.nodes.new("ShaderNodeTexImage")
p_nrm.image = nrm_img
p_nrm_map = pnt.nodes.new("ShaderNodeNormalMap")
p_nrm_map.inputs["Strength"].default_value = 1.15
pnt.links.new(p_nrm.outputs["Color"], p_nrm_map.inputs["Color"])
pnt.links.new(p_nrm_map.outputs["Normal"], p_bsdf.inputs["Normal"])

mesh_obj.data.materials.clear()
mesh_obj.data.materials.append(preview_mat)

# Render 2 studio angles (Front 3/4 + Top-Down Game Camera) in Eevee for fast visual verification!
scene.render.engine = "BLENDER_EEVEE"
scene.eevee.use_bloom = True
scene.eevee.bloom_threshold = 0.85
scene.eevee.bloom_intensity = 0.25
scene.render.resolution_x = 960
scene.render.resolution_y = 720

world = bpy.data.worlds.new("StudioWorld")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.04, 0.05, 0.09, 1.0)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
scene.world = world

# Key + Rim + Cool fill lights
for lname, loc, energy, col in [
    ("Key", (2.2, -2.6, 2.8), 180, (1.0, 0.94, 0.88)),
    ("Rim", (-2.0, 2.4, 2.2), 140, (0.55, 0.72, 1.0)),
    ("Fill", (-2.4, -1.8, 1.2), 75, (0.75, 0.55, 0.95)),
]:
    ld = bpy.data.lights.new(lname, type="POINT")
    ld.energy = energy
    ld.color = col
    lo = bpy.data.objects.new(lname, ld)
    lo.location = loc
    scene.collection.objects.link(lo)

cam_d = bpy.data.cameras.new("Cam")
cam_o = bpy.data.objects.new("Cam", cam_d)
scene.collection.objects.link(cam_o)
scene.camera = cam_o


def render_view(name, cam_pos, target):
    cam_o.location = Vector(cam_pos)
    direction = Vector(target) - cam_o.location
    cam_o.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    out_p = os.path.join(PREVIEW_DIR, name)
    scene.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    print(f"[PREVIEW_OK] {out_p}")


render_view("boss_front_34.png", (1.65, -2.35, 1.25), (0.0, 0.05, 0.55))
render_view("boss_topdown_game.png", (1.45, -1.85, 2.65), (0.0, 0.05, 0.50))
print("[BAKE_BOSS_COMPLETE]")
