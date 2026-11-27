import os
import shutil
import bpy
from mathutils import Vector

SRC_DIR = r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\ultmos3d"
OUT_FBX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun"
OUT_PROPS_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\Props"
OUT_TEX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\KharDun"

os.makedirs(OUT_FBX_DIR, exist_ok=True)
os.makedirs(OUT_PROPS_DIR, exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)

# Exact verified mapping from ultmos3d_contact_sheet.png:
MAPPING = [
    ("agentic_92fdbddd-cad1-4397-8841-65eb143f5199_0000_0.glb", "wreckage_debris_03",       2400),
    ("agentic_92fdbddd-cad1-4397-8841-65eb143f5199_0001_1.glb", "camp_shelter_khardun",     2800),
    ("agentic_92fdbddd-cad1-4397-8841-65eb143f5199_0002_2.glb", "camp_supplies_khardun",    2400),
    ("agentic_92fdbddd-cad1-4397-8841-65eb143f5199_0003_3.glb", "wreckage_debris_04",       2400),
    ("agentic_92fdbddd-cad1-4397-8841-65eb143f5199_0004_4.glb", "cavern_stone_monster",     5500),
    ("agentic_92fdbddd-cad1-4397-8841-65eb143f5199_0005_5.glb", "boss_colosso_subterraneo",    0), # Full BOSS detail!
    ("agentic_92fdbddd-cad1-4397-8841-65eb143f5199_0006_6.glb", "treasure_chest_anu",       3200),
]

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def count_tris(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)

def convert_one(src_file, out_name, target_tris):
    src_path = os.path.join(SRC_DIR, src_file)
    if not os.path.exists(src_path):
        print(f"[SKIP] Missing {src_path}")
        return False

    clear_scene()
    bpy.ops.import_scene.gltf(filepath=src_path)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not meshes:
        print(f"[SKIP] No mesh in {src_file}")
        return False

    bpy.ops.object.select_all(action='DESELECT')
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    for o in list(bpy.context.scene.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)

    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if len(meshes) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for m in meshes:
            m.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.join()

    obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
    obj.name = out_name

    verts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    min_x = min(v.x for v in verts); max_x = max(v.x for v in verts)
    min_y = min(v.y for v in verts); max_y = max(v.y for v in verts)
    min_z = min(v.z for v in verts); max_z = max(v.z for v in verts)
    obj.location = Vector((-(min_x + max_x) * 0.5, -(min_y + max_y) * 0.5, -min_z))
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    tris_before = count_tris(obj)
    if target_tris > 0 and tris_before > target_tris:
        mod = obj.modifiers.new(name="OptDecimate", type='DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = max(0.05, min(1.0, float(target_tris) / float(tris_before)))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    tris_after = count_tris(obj)

    for mat in obj.data.materials:
        if mat is None or not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image is not None:
                img = node.image
                is_base, is_norm = False, False
                for out in node.outputs:
                    for link in out.links:
                        tn = link.to_node.type
                        sn = link.to_socket.name.lower()
                        if tn == 'NORMAL_MAP' or sn == 'normal':
                            is_norm = True
                        elif tn == 'BSDF_PRINCIPLED' and sn == 'base color':
                            is_base = True
                        elif tn == 'MIX_RGB' or tn == 'MIX':
                            # Check if this mix node feeds Base Color of Principled BSDF
                            for mout in link.to_node.outputs:
                                for mlink in mout.links:
                                    if mlink.to_node.type == 'BSDF_PRINCIPLED' and mlink.to_socket.name.lower() == 'base color':
                                        is_base = True
                if is_base:
                    p = os.path.join(OUT_TEX_DIR, f"{out_name}_albedo.png")
                    img.filepath_raw = p
                    img.file_format = 'PNG'
                    img.save()
                    print(f"  [REAL_ALBEDO] {out_name}_albedo.png ({img.name})")
                elif is_norm:
                    p = os.path.join(OUT_TEX_DIR, f"{out_name}_normal.png")
                    img.filepath_raw = p
                    img.file_format = 'PNG'
                    img.save()

    bpy.ops.file.pack_all()
    out_fbx = os.path.join(OUT_FBX_DIR, f"{out_name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='COPY',
        embed_textures=True,
    )

    # Also copy treasure_chest_anu.fbx into Resources/Models/Props/ for ALL 11 planets!
    if out_name == "treasure_chest_anu":
        shutil.copy2(out_fbx, os.path.join(OUT_PROPS_DIR, "treasure_chest_anu.fbx"))
        print("[GLOBAL_CHEST] Copied treasure_chest_anu.fbx -> Resources/Models/Props/treasure_chest_anu.fbx")

    print(f"[ULTMOS3D_OK] {out_name}.fbx | tris: {tris_before} -> {tris_after} | dims: {max_x-min_x:.2f}x{max_y-min_y:.2f}x{max_z-min_z:.2f}")
    return True

def main():
    ok = 0
    for fn, name, tris in MAPPING:
        if convert_one(fn, name, tris):
            ok += 1
    print(f"=== ULTMOS3D CONVERSION DONE: {ok}/{len(MAPPING)} FBX exported ===")

if __name__ == "__main__":
    main()
