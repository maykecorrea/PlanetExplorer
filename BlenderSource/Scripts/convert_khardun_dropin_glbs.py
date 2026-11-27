import os
import sys
import bpy
from mathutils import Vector

DROPIN_DIR = r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\ENTREGAS_NOVAS"
OUT_FBX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun"
OUT_TEX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\KharDun"

os.makedirs(OUT_FBX_DIR, exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)

# Hero / Boss / Chest assets keep full fidelity; repeated wreckage/shelter props optimize cleanly to 2,600 tris
KEEP_HIGH_DETAIL = {
    "boss_colosso_subterraneo",
    "treasure_chest_anu",
    "cavern_stone_monster",
}

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def count_tris(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)

def convert_glb(src_glb, out_name):
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=src_glb)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not meshes:
        print(f"[DROPIN_SKIP] No mesh in {src_glb}")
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
    cx = (min(v.x for v in verts) + max(v.x for v in verts)) * 0.5
    cy = (min(v.y for v in verts) + max(v.y for v in verts)) * 0.5
    min_z = min(v.z for v in verts)
    obj.location = Vector((-cx, -cy, -min_z))
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    tris_before = count_tris(obj)
    target_tris = 0 if out_name in KEEP_HIGH_DETAIL else 2600
    if target_tris > 0 and tris_before > target_tris:
        mod = obj.modifiers.new(name="OptDecimate", type='DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = max(0.05, min(1.0, float(target_tris) / float(tris_before)))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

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
                        if tn == 'NORMAL_MAP' or 'normal' in sn:
                            is_norm = True
                        elif 'base color' in sn or 'color' in sn:
                            is_base = True
                if is_base:
                    p = os.path.join(OUT_TEX_DIR, f"{out_name}_albedo.png")
                    img.filepath_raw = p
                    img.file_format = 'PNG'
                    img.save()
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
    print(f"[DROPIN_FBX_OK] {out_name}.fbx | tris: {tris_before} -> {count_tris(obj)}")
    return True

def main():
    if not os.path.exists(DROPIN_DIR):
        print(f"[DROPIN] Folder not found: {DROPIN_DIR}")
        return
    converted = 0
    for root, _, files in os.walk(DROPIN_DIR):
        for fn in sorted(files):
            low = fn.lower()
            if not low.endswith(".glb") or "_shaded" in low:
                continue
            stem = os.path.splitext(fn)[0]
            if convert_glb(os.path.join(root, fn), stem):
                converted += 1
    print(f"=== DROPIN CONVERSION DONE: {converted} GLB(s) converted ===")

if __name__ == "__main__":
    main()
