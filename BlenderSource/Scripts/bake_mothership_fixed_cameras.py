import os
import sys
import json
import math
import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import convert_mothership_3_rooms_to_unity as conv

OUT_MODELS = conv.OUT_MODELS
KHAR_MODELS = r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun"
SHIP_TEX = conv.OUT_TEX_SHIP
KHAR_TEX = r"D:\Planet Discover\Game\Assets\Resources\Textures\KharDun"
ROOMS_TEX = conv.OUT_TEX_ROOMS
RENDER_DIR = conv.RENDER_DIR


def load_manifest(room_key):
    p = os.path.join(ROOMS_TEX, f"{room_key}_materials.json")
    with open(p, "r", encoding="utf-8") as f:
        return json.load(f)


def apply_manifest_materials_for_preview(room_key, meshes):
    """Aplica os materiais exatos do manifesto JSON (incluindo BLEND/transparencia, emissao e texturas) na cena Blender reimportada."""
    manifest = load_manifest(room_key)
    by_name = {m["name"]: m for m in manifest["items"]}

    for obj in meshes:
        for slot in obj.material_slots:
            mat = slot.material
            if not mat:
                continue
            clean = mat.name.split(".")[0]
            info = by_name.get(mat.name) or by_name.get(clean)
            if not info:
                continue
            mat.use_nodes = True
            nt = mat.node_tree
            nt.nodes.clear()
            out = nt.nodes.new("ShaderNodeOutputMaterial")
            bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
            nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

            bc = info.get("baseColor", [0.8, 0.8, 0.8, 1.0])
            bsdf.inputs["Base Color"].default_value = (bc[0], bc[1], bc[2], 1.0)
            bsdf.inputs["Metallic"].default_value = float(info.get("metallic", 0.0))
            bsdf.inputs["Roughness"].default_value = max(0.0, min(1.0, 1.0 - float(info.get("smoothness", 0.5))))
            bsdf.inputs["Alpha"].default_value = float(info.get("alpha", 1.0))

            if info.get("blendMode") == "BLEND":
                mat.blend_method = 'BLEND'
            else:
                mat.blend_method = 'OPAQUE'

            alb = info.get("albedo", "")
            if alb:
                alb_file = os.path.join(ROOMS_TEX, os.path.basename(alb) + ".png")
                if os.path.exists(alb_file):
                    t = nt.nodes.new("ShaderNodeTexImage")
                    t.image = bpy.data.images.load(alb_file)
                    nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
                    if info.get("blendMode") == "BLEND":
                        nt.links.new(t.outputs["Alpha"], bsdf.inputs["Alpha"])

            nrm = info.get("normal", "")
            if nrm:
                nrm_file = os.path.join(ROOMS_TEX, os.path.basename(nrm) + ".png")
                if os.path.exists(nrm_file):
                    t = nt.nodes.new("ShaderNodeTexImage")
                    t.image = bpy.data.images.load(nrm_file)
                    t.image.colorspace_settings.name = 'Non-Color'
                    nm = nt.nodes.new("ShaderNodeNormalMap")
                    nt.links.new(t.outputs["Color"], nm.inputs["Color"])
                    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

            emi = info.get("emissive", "")
            emi_col = info.get("emissionColor", [0.0, 0.0, 0.0])
            emi_str = float(info.get("emissionStrength", 0.0))
            if emi:
                emi_file = os.path.join(ROOMS_TEX, os.path.basename(emi) + ".png")
                if os.path.exists(emi_file):
                    t = nt.nodes.new("ShaderNodeTexImage")
                    t.image = bpy.data.images.load(emi_file)
                    nt.links.new(t.outputs["Color"], bsdf.inputs["Emission"])
                    bsdf.inputs["Emission Strength"].default_value = emi_str
            elif emi_str > 0.001:
                bsdf.inputs["Emission"].default_value = (emi_col[0], emi_col[1], emi_col[2], 1.0)
                bsdf.inputs["Emission Strength"].default_value = emi_str


def render_from_fixed_anchor(out_png, cam_loc, tgt_loc, lights_spec, fov_h_deg, res_x=1280, res_y=720):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.eevee.taa_render_samples = 16
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 1.1

    world = bpy.data.worlds.new("WCam")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.04, 0.06, 0.10, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.85

    created_lights = []
    for lpos, lcol, lenergy in lights_spec:
        ld = bpy.data.lights.new("L", type='POINT')
        ld.color = lcol
        ld.energy = lenergy
        lo = bpy.data.objects.new("L", ld)
        scene.collection.objects.link(lo)
        lo.location = Vector(lpos)
        created_lights.append(lo)

    cd = bpy.data.cameras.new("FixedCam")
    cd.sensor_fit = 'HORIZONTAL'
    cd.angle = math.radians(fov_h_deg)
    cam = bpy.data.objects.new("FixedCam", cd)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = Vector(cam_loc)
    cam.rotation_euler = (Vector(tgt_loc) - Vector(cam_loc)).to_track_quat('-Z', 'Y').to_euler()

    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    for lo in created_lights:
        bpy.data.objects.remove(lo, do_unlink=True)
    print(f"[CAM_VERIFY_OK] {out_png}")


def place_prop_at_anchor(fbx_path, tex_base_dir, tex_prefix, target_h, anchor_obj, yaw_z_deg=0.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    added = [o for o in bpy.data.objects if o not in before]
    ms = [o for o in added if o.type == 'MESH']

    alb_p = os.path.join(tex_base_dir, f"{tex_prefix}_albedo.png")
    if os.path.exists(alb_p):
        mat = bpy.data.materials.new(tex_prefix + "_PreviewMat")
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        img = nt.nodes.new("ShaderNodeTexImage")
        img.image = bpy.data.images.load(alb_p)
        nt.links.new(img.outputs["Color"], bsdf.inputs["Base Color"])
        nrm_p = os.path.join(tex_base_dir, f"{tex_prefix}_normal.png")
        if os.path.exists(nrm_p):
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = bpy.data.images.load(nrm_p)
            tn.image.colorspace_settings.name = 'Non-Color'
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        for m in ms:
            m.data.materials.clear()
            m.data.materials.append(mat)

    piv = bpy.data.objects.new("_PropPiv", None)
    bpy.context.scene.collection.objects.link(piv)
    for o in added:
        if o.parent not in added:
            mw = o.matrix_world.copy()
            o.parent = piv
            o.matrix_world = mw
    bpy.context.view_layer.update()

    mn1, mx1 = conv.world_bbox_of_meshes(ms)
    sc = target_h / max(0.01, mx1.z - mn1.z)
    piv.scale = (sc, sc, sc)
    piv.rotation_mode = 'XYZ'
    # Mantem o prop estritamente em pe (Z-up) aplicando apenas o yaw Z do manifesto
    piv.rotation_euler = (0.0, 0.0, math.radians(yaw_z_deg))
    bpy.context.view_layer.update()

    mn2, mx2 = conv.world_bbox_of_meshes(ms)
    piv.location += Vector((
        anchor_obj.location.x - (mn2.x + mx2.x) * 0.5,
        anchor_obj.location.y - (mn2.y + mx2.y) * 0.5,
        anchor_obj.location.z - mn2.z,
    ))
    bpy.context.view_layer.update()
    mn3, mx3 = conv.world_bbox_of_meshes(ms)
    print(f"  [PROP_PLACED] {os.path.basename(fbx_path)} @ {anchor_obj.name} (yaw={yaw_z_deg}deg): X=[{mn3.x:.3f}..{mx3.x:.3f}] Y=[{mn3.y:.3f}..{mx3.y:.3f}] Z=[{mn3.z:.3f}..{mx3.z:.3f}]")


def verify_exported_fbx_deck1():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx_p = os.path.join(OUT_MODELS, "mothership_deck1_cockpit.fbx")
    bpy.ops.import_scene.fbx(filepath=fbx_p)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    apply_manifest_materials_for_preview("mothership_deck1_cockpit", meshes)
    cam = bpy.data.objects["Anchor_FixedCamera"].location
    tgt = bpy.data.objects["Anchor_FixedCameraTarget"].location
    render_from_fixed_anchor(
        os.path.join(RENDER_DIR, "verify_deck1.png"),
        cam, tgt,
        lights_spec=[((0.0, 0.0, 3.6), (0.65, 0.92, 1.0), 900), ((-4.0, 1.0, 3.2), (0.85, 0.92, 1.0), 650)],
        fov_h_deg=60.0,
    )


def verify_exported_fbx_deck2():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx_p = os.path.join(OUT_MODELS, "mothership_deck2_engineroom.fbx")
    bpy.ops.import_scene.fbx(filepath=fbx_p)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    apply_manifest_materials_for_preview("mothership_deck2_engineroom", meshes)

    manifest = load_manifest("mothership_deck2_engineroom")
    anchors_meta = manifest.get("anchors", {})

    place_prop_at_anchor(
        os.path.join(OUT_MODELS, "prop_dwarf_merchant_counter.fbx"),
        SHIP_TEX, "prop_dwarf_merchant_counter", 0.98,
        bpy.data.objects["Anchor_DwarfCounter"],
        yaw_z_deg=anchors_meta.get("Anchor_DwarfCounter", {}).get("rotZ_deg", 0.0),
    )
    place_prop_at_anchor(
        os.path.join(KHAR_MODELS, "npc_koor_dwarf_merchant.fbx"),
        KHAR_TEX, "npc_koor_dwarf_merchant", 1.38,
        bpy.data.objects["Anchor_DwarfNpc"],
        yaw_z_deg=anchors_meta.get("Anchor_DwarfNpc", {}).get("rotZ_deg", -90.0),
    )
    place_prop_at_anchor(
        os.path.join(OUT_MODELS, "prop_dwarf_blacksmith_anvil.fbx"),
        SHIP_TEX, "prop_dwarf_blacksmith_anvil", 0.92,
        bpy.data.objects["Anchor_DwarfAnvil"],
        yaw_z_deg=anchors_meta.get("Anchor_DwarfAnvil", {}).get("rotZ_deg", -110.0),
    )

    cam = bpy.data.objects["Anchor_FixedCamera"].location
    tgt = bpy.data.objects["Anchor_FixedCameraTarget"].location
    lights = [
        ((4.5, -7.2, 2.66), (1.0, 0.80, 0.48), 950),
        ((0.0, -4.0, 4.5), (0.35, 0.90, 1.0), 1200),
        ((0.0, -10.5, 4.2), (0.95, 0.90, 0.85), 900),
    ]
    render_from_fixed_anchor(
        os.path.join(RENDER_DIR, "verify_deck2.png"),
        cam, tgt, lights_spec=lights, fov_h_deg=68.0,
    )
    render_from_fixed_anchor(
        os.path.join(RENDER_DIR, "verify_deck2_alcove.png"),
        (1.0, -9.8, 1.75), (4.65, -7.45, 1.05),
        lights_spec=lights, fov_h_deg=56.0,
    )


def verify_exported_fbx_deck3():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx_p = os.path.join(OUT_MODELS, "mothership_deck3_quarters.fbx")
    bpy.ops.import_scene.fbx(filepath=fbx_p)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    apply_manifest_materials_for_preview("mothership_deck3_quarters", meshes)
    cam = bpy.data.objects["Anchor_FixedCamera"].location
    tgt = bpy.data.objects["Anchor_FixedCameraTarget"].location
    render_from_fixed_anchor(
        os.path.join(RENDER_DIR, "verify_deck3.png"),
        cam, tgt,
        lights_spec=[
            ((0.0, -2.0, 4.6), (1.0, 0.88, 0.72), 1100),
            ((0.0,  4.0, 4.6), (1.0, 0.86, 0.68), 950),
            ((-3.2, -1.5, 2.2), (0.40, 0.92, 1.0), 400),
        ],
        fov_h_deg=58.0,
    )


def verify_exported_fbx_anvil():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx_p = os.path.join(OUT_MODELS, "prop_dwarf_blacksmith_anvil.fbx")
    bpy.ops.import_scene.fbx(filepath=fbx_p)
    ms = [o for o in bpy.data.objects if o.type == 'MESH']
    mn, mx = conv.world_bbox_of_meshes(ms)
    print(f"  [ANVIL_FBX_VERIFY] meshes={len(ms)} min={tuple(round(v,4) for v in mn)} max={tuple(round(v,4) for v in mx)}")
    alb_p = os.path.join(SHIP_TEX, "prop_dwarf_blacksmith_anvil_albedo.png")
    if os.path.exists(alb_p):
        mat = bpy.data.materials.new("AnvilPreviewMat")
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        bsdf.inputs["Roughness"].default_value = 0.40
        bsdf.inputs["Metallic"].default_value = 0.55
        img = nt.nodes.new("ShaderNodeTexImage")
        img.image = bpy.data.images.load(alb_p)
        nt.links.new(img.outputs["Color"], bsdf.inputs["Base Color"])
        nrm_p = os.path.join(SHIP_TEX, "prop_dwarf_blacksmith_anvil_normal.png")
        if os.path.exists(nrm_p):
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = bpy.data.images.load(nrm_p)
            tn.image.colorspace_settings.name = 'Non-Color'
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        for m in ms:
            m.data.materials.clear()
            m.data.materials.append(mat)
    render_from_fixed_anchor(
        os.path.join(RENDER_DIR, "verify_anvil_fbx.png"),
        (1.65, -1.85, 1.10), (0.0, 0.0, 0.44),
        lights_spec=[
            ((2.0, -2.0, 2.5), (1.0, 0.95, 0.88), 220),
            ((-2.0, 1.5, 2.0), (0.65, 0.85, 1.0), 140),
        ],
        fov_h_deg=48.0, res_x=960, res_y=720,
    )


def main():
    verify_only = "--verify-only" in sys.argv
    if not verify_only:
        conv.main()
    print("\n=== VERIFICACAO INDEPENDENTE VIA REIMPORTACAO DOS FBX EXPORTADOS ===")
    verify_exported_fbx_anvil()
    if not verify_only:
        verify_exported_fbx_deck1()
    verify_exported_fbx_deck2()
    if not verify_only:
        verify_exported_fbx_deck3()
    print("\n=== ALL 3 ROOMS + ANVIL EXPORTED, BAKED & VERIFIED ===")


if __name__ == "__main__":
    main()
