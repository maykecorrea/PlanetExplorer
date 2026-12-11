"""
Build 2 distinct AAA rigged multi-LOD Vael-Mora Serpent Cavern Arachnid monsters from the user's GLB sculpt:
  1) mob_aracnideo_osseo  (Aracnideo Osseo da Caverna / Cavern Bone Stalker, H=1.55m, ivory bone PBR + emerald eye glow)
  2) mob_aracnideo_veneno (Matriarca Abissal de Obsidiana / Obsidian Venom Matriarch, H=2.20m, sculpted dorsal crest/abdomen/fangs + obsidian-emerald-violet bioluminescent PBR)

Outputs:
  - Game/Assets/Resources/Models/VaelMora/Mobs/mob_aracnideo_{osseo,veneno}.fbx (+ .meta)
  - Game/Assets/Art/VaelMora/Mobs/Models/vm_mob_aracnideo_{osseo,veneno}.fbx (+ .meta)
  - Game/Assets/Resources/Textures/VaelMora/Mobs/vm_mob_aracnideo_{osseo,veneno}_{albedo,normal,mask,emis}.{jpg,png} (+ .meta)
  - Game/Assets/Resources/Textures/UI/Bestiary/vaelmora_aracnideo{osseo,venenocaverna}.jpg (+ .meta)
  - Verification renders in scratch/cavern_mobs/

Run:
  PYTHONPATH=/usr/lib/python3/dist-packages blender -b -P BlenderSource/Scripts/build_vaelmora_cavern_arachnids.py
"""
import os
import math
import hashlib
import pathlib
import numpy as np
from PIL import Image
import bpy
import mathutils

REPO = pathlib.Path("/home/antigravity/maykecorrea/PlanetExplorer")
SCRATCH = pathlib.Path("/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/cavern_mobs")
SRC_GLB = SCRATCH / "extracted" / "base_basic_pbr.glb"

RES_MODELS = REPO / "Game/Assets/Resources/Models/VaelMora/Mobs"
ART_MODELS = REPO / "Game/Assets/Art/VaelMora/Mobs/Models"
RES_TEX = REPO / "Game/Assets/Resources/Textures/VaelMora/Mobs"
ART_TEX = REPO / "Game/Assets/Art/VaelMora/Mobs/Textures"
BESTIARY_DIR = REPO / "Game/Assets/Resources/Textures/UI/Bestiary"

TMPL_FBX_META = (REPO / "Game/Assets/Art/VaelMora/Mobs/Models/vm_mob_slime_rapido.fbx.meta").read_text(encoding="utf-8")
TMPL_TEX_META = (REPO / "Game/Assets/Art/VaelMora/Mobs/Textures/vm_mob_guardiao_cristal_albedo.jpg.meta").read_text(encoding="utf-8")
TMPL_NORM_META = (REPO / "Game/Assets/Art/VaelMora/Mobs/Textures/vm_mob_guardiao_cristal_normal.jpg.meta").read_text(encoding="utf-8")
TMPL_MASK_META = (REPO / "Game/Assets/Art/VaelMora/Mobs/Textures/vm_mob_guardiao_cristal_mask.png.meta").read_text(encoding="utf-8")
TMPL_BEST_META = (REPO / "Game/Assets/Resources/Textures/UI/Bestiary/vaelmora_glass_hydra.jpg.meta").read_text(encoding="utf-8")


def guid_for(rel_path: str) -> str:
    return hashlib.md5(("planetdiscover:" + rel_path).encode("utf-8")).hexdigest()


def ensure_folder_metas(path: pathlib.Path):
    cur = REPO / "Game/Assets"
    for part in path.relative_to(cur).parts:
        cur = cur / part
        cur.mkdir(parents=True, exist_ok=True)
        meta = pathlib.Path(str(cur) + ".meta")
        if not meta.exists():
            g = guid_for(str(cur.relative_to(REPO)))
            meta.write_text(
                f"fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
                encoding="utf-8",
            )


def write_meta_from(dst: pathlib.Path, template: str):
    rel = str(dst.relative_to(REPO))
    g = guid_for(rel)
    lines = template.splitlines()
    for i, ln in enumerate(lines):
        if ln.startswith("guid: "):
            lines[i] = f"guid: {g}"
            break
    pathlib.Path(str(dst) + ".meta").write_text("\n".join(lines) + "\n", encoding="utf-8")


def build_pbr_textures():
    """Craft crisp 1024x1024 PBR texture suites for BOTH distinct cavern arachnid species."""
    ensure_folder_metas(RES_TEX)
    ensure_folder_metas(ART_TEX)

    diff = Image.open(SCRATCH / "base_basic_pbr_texture_diffuse.png").convert("RGB").resize((1024, 1024), Image.LANCZOS)
    norm = Image.open(SCRATCH / "base_basic_pbr_texture_normal.png").convert("RGB").resize((1024, 1024), Image.LANCZOS)
    mr = Image.open(SCRATCH / "base_basic_pbr_texture_metallic-texture_roughness.png").convert("RGB").resize((1024, 1024), Image.LANCZOS)

    d_arr = np.asarray(diff, dtype=np.float32) / 255.0
    n_arr = np.asarray(norm, dtype=np.float32) / 255.0
    mr_arr = np.asarray(mr, dtype=np.float32) / 255.0
    # glTF metallicRoughnessTexture: G=roughness, B=metallic
    rough = mr_arr[:, :, 1]
    metal = mr_arr[:, :, 2]
    lum = 0.299 * d_arr[:, :, 0] + 0.587 * d_arr[:, :, 1] + 0.114 * d_arr[:, :, 2]

    # ---- Species 1: Aracnideo Osseo da Caverna (Ancient Fossil Bone + subtle moss/emerald cavity shadow)
    osseo_alb = np.clip(d_arr * np.array([1.03, 1.01, 0.96]), 0.0, 1.0)
    # Darken crevices subtly with cool subterranean teal-brown AO
    crevice = np.clip((0.36 - lum) / 0.36, 0.0, 1.0)
    osseo_alb = osseo_alb * (1.0 - crevice[:, :, None] * 0.25) + np.array([0.05, 0.14, 0.10]) * (crevice[:, :, None] * 0.32)
    osseo_alb = np.clip(osseo_alb, 0.0, 1.0)

    # Unity URP MetallicGlossMap: R=metallic, G=0, B=0, A=smoothness (1 - roughness)
    osseo_smooth = np.clip((1.0 - rough) * 0.85, 0.08, 0.65)
    osseo_mask = np.zeros((1024, 1024, 4), dtype=np.uint8)
    osseo_mask[:, :, 0] = (np.clip(metal * 0.45, 0.0, 1.0) * 255).astype(np.uint8)
    osseo_mask[:, :, 3] = (osseo_smooth * 255).astype(np.uint8)

    # Emissive: faint toxic emerald glow deep inside the darkest eye sockets & marrow cracks
    deep_crack = np.clip((0.18 - lum) / 0.18, 0.0, 1.0) ** 1.6
    osseo_emis = np.zeros((1024, 1024, 3), dtype=np.float32)
    osseo_emis[:, :, 0] = deep_crack * 0.14
    osseo_emis[:, :, 1] = deep_crack * 0.95
    osseo_emis[:, :, 2] = deep_crack * 0.48

    # ---- Species 2: Matriarca Abissal de Obsidiana (Dark Volcanic Obsidian + Bioluminescent Emerald-Violet Venom Veins)
    # Transform bright ivory bone into dark glossy obsidian-indigo chitin, and deep bone cracks into blazing toxic emerald/violet veins!
    obs_base = (lum ** 1.65)[:, :, None] * np.array([0.24, 0.22, 0.34]) + np.array([0.045, 0.040, 0.068])
    # Edge highlight / bone ridge specular sheen
    ridge = np.clip((lum - 0.62) / 0.38, 0.0, 1.0) ** 1.4
    obs_base += ridge[:, :, None] * np.array([0.14, 0.18, 0.26])
    # Bioluminescent venom veins inside cracks & seams
    vein = np.clip((0.38 - lum) / 0.34, 0.0, 1.0) ** 1.35
    deep_vein = np.clip((0.22 - lum) / 0.22, 0.0, 1.0) ** 1.15
    # Bioluminescent venom veins inside cracks & seams (vivid neon emerald core + violet glow fringe)
    vein = np.clip((0.50 - lum) / 0.36, 0.0, 1.0) ** 1.45
    deep_vein = np.clip((0.30 - lum) / 0.28, 0.0, 1.0) ** 1.25
    ven_alb = obs_base * (1.0 - vein[:, :, None] * 0.72)
    ven_alb[:, :, 0] += vein * 0.32 + deep_vein * 0.08
    ven_alb[:, :, 1] += deep_vein * 1.00 + vein * 0.42
    ven_alb[:, :, 2] += vein * 0.68 + deep_vein * 0.46
    ven_alb = np.clip(ven_alb, 0.0, 1.0)

    # Amplified normal map for jagged obsidian chitin
    nx = (n_arr[:, :, 0] * 2.0 - 1.0) * 1.25
    ny = (n_arr[:, :, 1] * 2.0 - 1.0) * 1.25
    nz = np.sqrt(np.clip(1.0 - np.minimum(0.98, nx * nx + ny * ny), 0.01, 1.0))
    ven_norm = np.dstack([(nx * 0.5 + 0.5), (ny * 0.5 + 0.5), (nz * 0.5 + 0.5)])

    ven_mask = np.zeros((1024, 1024, 4), dtype=np.uint8)
    ven_mask[:, :, 0] = (np.clip(0.32 + ridge * 0.38, 0.0, 0.82) * 255).astype(np.uint8)
    ven_mask[:, :, 3] = (np.clip(0.58 + ridge * 0.25 - vein * 0.25, 0.20, 0.88) * 255).astype(np.uint8)

    ven_emis = np.zeros((1024, 1024, 3), dtype=np.float32)
    ven_emis[:, :, 0] = np.clip(vein * 0.46 + deep_vein * 0.10, 0.0, 1.0)
    ven_emis[:, :, 1] = np.clip(deep_vein * 1.00 + vein * 0.52, 0.0, 1.0)
    ven_emis[:, :, 2] = np.clip(vein * 0.86 + deep_vein * 0.50, 0.0, 1.0)

    outputs = {}
    for mob_id, alb, nrm, msk, em in [
        ("vm_mob_aracnideo_osseo", osseo_alb, n_arr, osseo_mask, osseo_emis),
        ("vm_mob_aracnideo_veneno", ven_alb, ven_norm, ven_mask, ven_emis),
    ]:
        for target_dir in (RES_TEX, ART_TEX):
            p_alb = target_dir / f"{mob_id}_albedo.jpg"
            p_nrm = target_dir / f"{mob_id}_normal.jpg"
            p_msk = target_dir / f"{mob_id}_mask.png"
            p_em = target_dir / f"{mob_id}_emis.png"
            Image.fromarray((np.clip(alb, 0, 1) * 255).astype(np.uint8), "RGB").save(p_alb, quality=92)
            Image.fromarray((np.clip(nrm, 0, 1) * 255).astype(np.uint8), "RGB").save(p_nrm, quality=92)
            Image.fromarray(msk, "RGBA").save(p_msk)
            Image.fromarray((np.clip(em, 0, 1) * 255).astype(np.uint8), "RGB").save(p_em)
            write_meta_from(p_alb, TMPL_TEX_META)
            write_meta_from(p_nrm, TMPL_NORM_META)
            write_meta_from(p_msk, TMPL_MASK_META)
            write_meta_from(p_em, TMPL_TEX_META)
        outputs[mob_id] = {
            "albedo": str(RES_TEX / f"{mob_id}_albedo.jpg"),
            "normal": str(RES_TEX / f"{mob_id}_normal.jpg"),
            "mask": str(RES_TEX / f"{mob_id}_mask.png"),
            "emis": str(RES_TEX / f"{mob_id}_emis.png"),
        }
        print(f"Crafted PBR texture suite for {mob_id}")
    return outputs


def apply_matriarch_morph(mesh_obj):
    """Sculpt distinct Elite Matriarch silhouette: broader venomous abdomen, regal spiky dorsal crest, elongated fangs."""
    mesh = mesh_obj.data
    coords = np.empty(len(mesh.vertices) * 3, dtype=np.float32)
    mesh.vertices.foreach_get("co", coords)
    pts = coords.reshape((-1, 3))
    x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]

    # 1) Broaden & elevate venomous rear abdomen (y > 0.05)
    abd = np.clip((y - 0.02) / 0.65, 0.0, 1.0) * np.clip((z - 0.25) / 0.55, 0.0, 1.0)
    x = x * (1.0 + 0.18 * abd)
    z = z + 0.13 * abd * np.clip(1.0 - np.abs(x) / 0.80, 0.0, 1.0)

    # 2) Sculpt sharper armored dorsal ridge spines along spine (smooth, organic proportion)
    crest = np.clip((0.34 - np.abs(x)) / 0.34, 0.0, 1.0) * np.clip((z - 0.66) / 0.42, 0.0, 1.0)
    z = z + 0.16 * (crest ** 1.45)

    # 3) Elongate front venom mandibles/fangs
    fang = np.clip((-0.52 - y) / 0.34, 0.0, 1.0) * np.clip((0.48 - z) / 0.45, 0.0, 1.0) * np.clip((0.38 - np.abs(x)) / 0.38, 0.0, 1.0)
    y = y - 0.11 * fang
    z = np.maximum(0.01, z - 0.04 * fang)

    # 4) Flare outer carapace shoulder horns
    horn = np.clip((np.abs(x) - 0.30) / 0.45, 0.0, 1.0) * np.clip((z - 0.55) / 0.45, 0.0, 1.0) * np.clip(1.0 - np.abs(y - 0.05) / 0.45, 0.0, 1.0)
    z = z + 0.10 * horn

    pts[:, 0], pts[:, 1], pts[:, 2] = x, y, z
    pts[:, 2] -= float(pts[:, 2].min())
    mesh.vertices.foreach_set("co", pts.ravel())
    mesh.update()


def build_arachnid_armature(name: str, scale: float):
    """Create 22-bone arachnid armature matching VaelMoraMobRig bone naming (+Z Unity = -Y Blender, +X = .L)."""
    arm_data = bpy.data.armatures.new(name)
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    # Normalized bone positions in source scale (height ~1.10m, x in [-0.95..0.95], y in [-0.85..0.85], z in [0..1.10])
    def add_bone(bname, head, tail, parent=None):
        b = eb.new(bname)
        b.head = mathutils.Vector(head) * scale
        b.tail = mathutils.Vector(tail) * scale
        if parent is not None:
            b.parent = eb[parent]
        return b

    add_bone("root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.50))
    add_bone("hips", (0.0, 0.30, 0.54), (0.0, 0.12, 0.60), "root")
    add_bone("spine", (0.0, 0.12, 0.60), (0.0, -0.14, 0.62), "hips")
    add_bone("chest", (0.0, -0.14, 0.62), (0.0, -0.40, 0.54), "spine")
    add_bone("neck", (0.0, -0.40, 0.54), (0.0, -0.54, 0.45), "chest")
    add_bone("head", (0.0, -0.54, 0.45), (0.0, -0.78, 0.34), "neck")
    add_bone("tail1", (0.0, 0.34, 0.58), (0.0, 0.62, 0.54), "hips")
    add_bone("tail2", (0.0, 0.62, 0.54), (0.0, 0.86, 0.40), "tail1")

    # Snapping front mandibles/fangs
    add_bone("mandible.L", (0.14, -0.60, 0.32), (0.16, -0.84, 0.14), "head")
    add_bone("mandible.R", (-0.14, -0.60, 0.32), (-0.16, -0.84, 0.14), "head")

    # 3 pairs of articulated arachnid legs (L = +X, R = -X)
    for side, sgn in [(".L", 1.0), (".R", -1.0)]:
        add_bone("frontleg_up" + side, (sgn * 0.30, -0.26, 0.50), (sgn * 0.72, -0.46, 0.64), "chest")
        add_bone("frontleg_lo" + side, (sgn * 0.72, -0.46, 0.64), (sgn * 0.86, -0.58, 0.04), "frontleg_up" + side)

        add_bone("midleg_up" + side, (sgn * 0.36, 0.06, 0.52), (sgn * 0.78, 0.08, 0.66), "spine")
        add_bone("midleg_lo" + side, (sgn * 0.78, 0.08, 0.66), (sgn * 0.90, 0.12, 0.04), "midleg_up" + side)

        add_bone("backleg_up" + side, (sgn * 0.30, 0.34, 0.50), (sgn * 0.68, 0.58, 0.60), "hips")
        add_bone("backleg_lo" + side, (sgn * 0.68, 0.58, 0.60), (sgn * 0.78, 0.76, 0.04), "backleg_up" + side)

    bpy.ops.object.mode_set(mode='OBJECT')
    return arm_obj


def assign_smooth_arachnid_weights(mesh_obj, arm_obj):
    """Volumetric segment-distance skinning (max 4 bones/vert, normalized) with crisp leg/body separation."""
    mesh = mesh_obj.data
    n_verts = len(mesh.vertices)
    coords = np.empty(n_verts * 3, dtype=np.float32)
    mesh.vertices.foreach_get("co", coords)
    pts = coords.reshape((-1, 3))

    bones = [b for b in arm_obj.data.bones if b.name != "root"]
    mesh_obj.vertex_groups.clear()
    vgs = {b.name: mesh_obj.vertex_groups.new(name=b.name) for b in bones}
    mesh_obj.vertex_groups.new(name="root")

    # Precompute bone segments & falloff radii
    n_bones = len(bones)
    weights = np.zeros((n_verts, n_bones), dtype=np.float32)
    scale = arm_obj.dimensions.z if arm_obj.dimensions.z > 0.1 else 1.0

    for bi, b in enumerate(bones):
        a = np.array(b.head_local, dtype=np.float32)
        c = np.array(b.tail_local, dtype=np.float32)
        ab = c - a
        ab_len2 = float(np.dot(ab, ab)) + 1e-8
        t = np.clip(np.sum((pts - a) * ab, axis=1) / ab_len2, 0.0, 1.0)
        closest = a + t[:, None] * ab
        dist = np.linalg.norm(pts - closest, axis=1)

        # Tighten leg & mandible radii so limbs don't pull the central carapace
        is_leg = "leg_" in b.name
        is_mand = "mandible" in b.name
        radius = (0.14 if is_mand else (0.18 if is_leg else 0.28)) * scale
        w = np.exp(-((dist / radius) ** 2.2))

        # Side isolation: .L bones only influence x > -0.05*scale, .R only x < +0.05*scale
        if b.name.endswith(".L"):
            w *= np.clip((pts[:, 0] + 0.04 * scale) / (0.12 * scale), 0.0, 1.0)
        elif b.name.endswith(".R"):
            w *= np.clip((-pts[:, 0] + 0.04 * scale) / (0.12 * scale), 0.0, 1.0)

        weights[:, bi] = w

    # Keep top 4 weights per vertex and normalize
    top4_idx = np.argpartition(-weights, 4, axis=1)[:, :4]
    row_idx = np.arange(n_verts)[:, None]
    top4_w = weights[row_idx, top4_idx]
    sums = np.sum(top4_w, axis=1, keepdims=True)
    # Fallback to spine if near-zero
    spine_idx = [i for i, b in enumerate(bones) if b.name == "spine"][0]
    zero_mask = (sums[:, 0] < 1e-6)
    if np.any(zero_mask):
        top4_idx[zero_mask, 0] = spine_idx
        top4_w[zero_mask, 0] = 1.0
        sums[zero_mask, 0] = 1.0
    top4_w = top4_w / sums

    # Write weights to vertex groups
    for slot in range(4):
        bi_arr = top4_idx[:, slot]
        w_arr = top4_w[:, slot]
        for bi in range(n_bones):
            mask = (bi_arr == bi) & (w_arr > 0.002)
            verts_for_bone = np.nonzero(mask)[0]
            if len(verts_for_bone) == 0:
                continue
            vg = vgs[bones[bi].name]
            ws = w_arr[verts_for_bone]
            for vi, wv in zip(verts_for_bone.tolist(), ws.tolist()):
                vg.add([vi], float(wv), 'ADD')

    mod = mesh_obj.modifiers.new("Armature", 'ARMATURE')
    mod.object = arm_obj
    mesh_obj.parent = arm_obj


def make_render_material(name: str, tex_paths: dict, emis_strength: float):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_alb = nt.nodes.new("ShaderNodeTexImage")
    tex_alb.image = bpy.data.images.load(tex_paths["albedo"])
    nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    tex_nrm = nt.nodes.new("ShaderNodeTexImage")
    tex_nrm.image = bpy.data.images.load(tex_paths["normal"])
    tex_nrm.image.colorspace_settings.name = 'Non-Color'
    nrm_map = nt.nodes.new("ShaderNodeNormalMap")
    nrm_map.inputs["Strength"].default_value = 1.0
    nt.links.new(tex_nrm.outputs["Color"], nrm_map.inputs["Color"])
    nt.links.new(nrm_map.outputs["Normal"], bsdf.inputs["Normal"])

    tex_em = nt.nodes.new("ShaderNodeTexImage")
    tex_em.image = bpy.data.images.load(tex_paths["emis"])
    nt.links.new(tex_em.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = emis_strength
    bsdf.inputs["Roughness"].default_value = 0.42 if emis_strength > 1.0 else 0.58
    bsdf.inputs["Metallic"].default_value = 0.25 if emis_strength > 1.0 else 0.05
    return mat


def render_portrait(arm_obj, lod0_obj, out_jpg: pathlib.Path, bg_col, rim_col, height: float):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.render.image_settings.file_format = 'JPEG'
    scene.render.image_settings.quality = 92

    world = bpy.data.worlds.new("PortraitWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (*bg_col, 1.0)
        bg.inputs[1].default_value = 0.65

    # Hide LOD1/LOD2 during portrait render
    for o in bpy.context.scene.objects:
        if o.type == 'MESH' and o != lod0_obj:
            o.hide_render = True

    key = bpy.data.lights.new("Key", type='AREA')
    key.energy = 160.0 * (height ** 2)
    key.color = (1.0, 0.96, 0.90)
    key_o = bpy.data.objects.new("Key", key)
    scene.collection.objects.link(key_o)
    key_o.location = (1.6 * height, -2.2 * height, 1.9 * height)
    key_o.rotation_euler = (mathutils.Vector((0, -0.1 * height, 0.48 * height)) - key_o.location).to_track_quat('-Z', 'Y').to_euler()

    rim = bpy.data.lights.new("Rim", type='AREA')
    rim.energy = 240.0 * (height ** 2)
    rim.color = rim_col
    rim_o = bpy.data.objects.new("Rim", rim)
    scene.collection.objects.link(rim_o)
    rim_o.location = (-1.8 * height, 1.5 * height, 1.6 * height)
    rim_o.rotation_euler = (mathutils.Vector((0, 0, 0.50 * height)) - rim_o.location).to_track_quat('-Z', 'Y').to_euler()

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 52
    cam_o = bpy.data.objects.new("Cam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o
    cam_o.location = (1.15 * height, -2.15 * height, 0.92 * height)
    target = mathutils.Vector((0.0, -0.12 * height, 0.46 * height))
    cam_o.rotation_euler = (target - cam_o.location).to_track_quat('-Z', 'Y').to_euler()

    scene.render.filepath = str(out_jpg)
    bpy.ops.render.render(write_still=True)

    # Cleanup lights/cam so FBX export stays 100% pure
    for o in [key_o, rim_o, cam_o]:
        bpy.data.objects.remove(o, do_unlink=True)
    for o in bpy.context.scene.objects:
        if o.type == 'MESH':
            o.hide_render = False


def build_one_monster(spec: dict, tex_paths: dict):
    mob_id = spec["id"]
    res_name = spec["res_name"]
    target_h = spec["height"]
    morph = spec["morph"]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(SRC_GLB))
    src_obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]

    # Apply transforms cleanly AND weld split GLB vertices (preserves per-loop UVs!) so Decimate never tears gaps!
    bpy.context.view_layer.objects.active = src_obj
    src_obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0008, use_sharp_edge_from_normals=False)
    bpy.ops.mesh.delete_loose(use_verts=True, use_edges=True, use_faces=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    print(f"  Welded source mesh: verts={len(src_obj.data.vertices)}, polys={len(src_obj.data.polygons)}")

    if morph:
        apply_matriarch_morph(src_obj)

    # Normalize scale so Z height = target_h and min Z = 0, centered on X/Y
    bb = [mathutils.Vector(c) for c in src_obj.bound_box]
    min_z = min(v.z for v in bb)
    max_z = max(v.z for v in bb)
    cx = 0.5 * (min(v.x for v in bb) + max(v.x for v in bb))
    cy = 0.5 * (min(v.y for v in bb) + max(v.y for v in bb))
    cur_h = max(0.01, max_z - min_z)
    scale = target_h / cur_h

    coords = np.empty(len(src_obj.data.vertices) * 3, dtype=np.float32)
    src_obj.data.vertices.foreach_get("co", coords)
    pts = coords.reshape((-1, 3))
    pts[:, 0] = (pts[:, 0] - cx) * scale
    pts[:, 1] = (pts[:, 1] - cy) * scale
    pts[:, 2] = (pts[:, 2] - min_z) * scale
    src_obj.data.vertices.foreach_set("co", pts.ravel())
    src_obj.data.update()

    # Build 22-bone Arachnid Armature
    arm_obj = build_arachnid_armature(f"{mob_id}_rig", scale)

    # Build 3 clean watertight LODs preserving UVs
    mat = make_render_material(f"Mat_{mob_id}", tex_paths, emis_strength=2.6 if morph else 1.0)
    lod_targets = [(0, 12500), (1, 4200), (2, 1300)]
    lod_objs = []
    base_tris = len(src_obj.data.polygons)

    for lod_i, target_tris in lod_targets:
        dup = src_obj.copy()
        dup.data = src_obj.data.copy()
        dup.name = f"{mob_id}_LOD{lod_i}"
        bpy.context.scene.collection.objects.link(dup)
        bpy.ops.object.select_all(action='DESELECT')
        dup.select_set(True)
        bpy.context.view_layer.objects.active = dup

        ratio = min(1.0, target_tris / max(1, base_tris))
        dec = dup.modifiers.new("Decimate", 'DECIMATE')
        dec.ratio = ratio
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.delete_loose(use_verts=True, use_edges=True, use_faces=False)
        bpy.ops.object.mode_set(mode='OBJECT')

        # Smooth shading
        dup.data.polygons.foreach_set("use_smooth", [True] * len(dup.data.polygons))
        dup.data.materials.clear()
        dup.data.materials.append(mat)

        assign_smooth_arachnid_weights(dup, arm_obj)
        lod_objs.append(dup)
        print(f"  {dup.name}: polys={len(dup.data.polygons)}, verts={len(dup.data.vertices)}, vgroups={len(dup.vertex_groups)}")

    # Remove high-poly source mesh
    bpy.data.objects.remove(src_obj, do_unlink=True)

    # Render Bestiary portrait directly from LOD0 with custom lighting!
    portrait_dst = BESTIARY_DIR / spec["portrait_file"]
    render_portrait(arm_obj, lod_objs[0], portrait_dst, spec["bg_col"], spec["rim_col"], target_h)
    write_meta_from(portrait_dst, TMPL_BEST_META)
    # Also save copy to scratch for instant inspection
    (SCRATCH / f"final_{res_name}_portrait.jpg").write_bytes(portrait_dst.read_bytes())

    # Export FBX to BOTH Resources/Models/VaelMora/Mobs and Art/VaelMora/Mobs/Models
    ensure_folder_metas(RES_MODELS)
    ensure_folder_metas(ART_MODELS)
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    for lo in lod_objs:
        lo.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    for dst in [RES_MODELS / f"{res_name}.fbx", ART_MODELS / f"{mob_id}.fbx"]:
        bpy.ops.export_scene.fbx(
            filepath=str(dst),
            use_selection=True,
            object_types={'ARMATURE', 'MESH'},
            mesh_smooth_type='FACE',
            add_leaf_bones=False,
            bake_anim=False,
            axis_forward='-Z',
            axis_up='Y',
            apply_scale_options='FBX_SCALE_ALL',
            path_mode='AUTO',
        )
        write_meta_from(dst, TMPL_FBX_META)
        print(f"Exported rigged FBX: {dst} ({dst.stat().st_size / 1e6:.2f} MB)")


def main():
    tex_map = build_pbr_textures()
    specs = [
        {
            "id": "vm_mob_aracnideo_osseo",
            "res_name": "mob_aracnideo_osseo",
            "height": 1.55,
            "morph": False,
            "portrait_file": "vaelmora_aracnideoosseo.jpg",
            "bg_col": (0.04, 0.06, 0.05),
            "rim_col": (0.28, 1.0, 0.58),
        },
        {
            "id": "vm_mob_aracnideo_veneno",
            "res_name": "mob_aracnideo_veneno",
            "height": 2.20,
            "morph": True,
            "portrait_file": "vaelmora_aracnideovenenocaverna.jpg",
            "bg_col": (0.05, 0.02, 0.08),
            "rim_col": (0.55, 1.0, 0.45),
        },
    ]
    for sp in specs:
        print(f"\n=== Building {sp['id']} ===")
        build_one_monster(sp, tex_map[sp["id"]])
    print("\nALL 2 CAVERN ARACHNID MODELS, PBR TEXTURES, AND BESTIARY PORTRAITS COMPLETE!")


if __name__ == "__main__":
    main()
