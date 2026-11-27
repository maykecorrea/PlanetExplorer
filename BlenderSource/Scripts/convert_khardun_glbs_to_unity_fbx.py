import os
import sys
import math
import shutil
import bpy
from mathutils import Vector

SRC_BASE = r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE"
FASE1_DIR = os.path.join(SRC_BASE, "planet_discover_3d", "khardun_fase1")
CRIST_DIR = os.path.join(SRC_BASE, "planet_discover_3d", "cristais_destino")
WG_DIR = os.path.join(SRC_BASE, "Planet_Discover_KharDun_3D")

OUT_FBX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun"
OUT_TEX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\KharDun"

os.makedirs(OUT_FBX_DIR, exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)

# (source_path, out_name, target_tris_or_0_for_keep, target_height_meters_or_0)
ASSETS = [
    # Hero landmarks & enemies from khardun_fase1 (non-_shaded ONLY!)
    (os.path.join(FASE1_DIR, "crashed_ship_anu.glb"),           "crashed_ship_anu",           0,    0.0),
    (os.path.join(FASE1_DIR, "cave_entrance_arch_khardun.glb"), "cave_entrance_arch_khardun", 0,    0.0),
    (os.path.join(FASE1_DIR, "cavern_crystal_bridge.glb"),      "cavern_crystal_bridge",      0,    0.0),
    (os.path.join(FASE1_DIR, "cavern_light_pillar_4sides.glb"), "cavern_light_pillar_4sides", 0,    0.0),
    (os.path.join(FASE1_DIR, "floor_inscription_tablet.glb"),   "floor_inscription_tablet",   0,    0.0),
    (os.path.join(FASE1_DIR, "cave_wall_straight_01.glb"),      "cave_wall_straight_01",      2600, 0.0),
    (os.path.join(FASE1_DIR, "cave_wall_corner_01.glb"),        "cave_wall_corner_01",        2600, 0.0),
    (os.path.join(FASE1_DIR, "cave_wall_passage_01.glb"),       "cave_wall_passage_01",       2800, 0.0),
    (os.path.join(FASE1_DIR, "khardun_scout_weak.glb"),         "khardun_scout_weak",         6000, 0.0),
    (os.path.join(FASE1_DIR, "khardun_scout_strong.glb"),       "khardun_scout_strong",       6000, 0.0),
    # Destiny crystals (non-_shaded ONLY!)
    (os.path.join(CRIST_DIR, "cristal_destino_01.glb"),         "cristal_destino_01",         0,    0.0),
    (os.path.join(CRIST_DIR, "cristal_destino_02.glb"),         "cristal_destino_02",         0,    0.0),
    # WorldGen 23 props & creatures (decimated to 1,600..2,800 tris per Seção 7!)
    (os.path.join(WG_DIR, "agentic_04a30241-0bdc-4f0b-b1df-e626063a8f29_0000_0.glb"), "prop_stalagmite_a",        2200, 0.0),
    (os.path.join(WG_DIR, "agentic_04a30241-0bdc-4f0b-b1df-e626063a8f29_0001_1.glb"), "prop_rock_cluster",        2000, 0.0),
    (os.path.join(WG_DIR, "agentic_04a30241-0bdc-4f0b-b1df-e626063a8f29_0002_2.glb"), "prop_basalt_columns",      2400, 0.0),
    (os.path.join(WG_DIR, "agentic_04a30241-0bdc-4f0b-b1df-e626063a8f29_0003_3.glb"), "prop_crystal_cluster",     2200, 0.0),
    (os.path.join(WG_DIR, "agentic_04a30241-0bdc-4f0b-b1df-e626063a8f29_0004_4.glb"), "prop_crystal_lantern",     2000, 0.0),
    (os.path.join(WG_DIR, "agentic_04a30241-0bdc-4f0b-b1df-e626063a8f29_0005_5.glb"), "prop_mine_support_arch",   2000, 0.0),
    (os.path.join(WG_DIR, "agentic_0c09f4e0-5b6b-459b-b0a7-284f5e77c716_0000_0.glb"), "prop_stalagmite_b",        2200, 0.0),
    (os.path.join(WG_DIR, "agentic_0c09f4e0-5b6b-459b-b0a7-284f5e77c716_0003_3.glb"), "prop_cliff_ledge_block",   2000, 0.0),
    (os.path.join(WG_DIR, "agentic_0c09f4e0-5b6b-459b-b0a7-284f5e77c716_0004_4.glb"), "prop_stone_stairs",        1800, 0.0),
    (os.path.join(WG_DIR, "agentic_0c09f4e0-5b6b-459b-b0a7-284f5e77c716_0005_5.glb"), "prop_fissured_cliff_block",2000, 0.0),
    (os.path.join(WG_DIR, "agentic_5816674e-f340-4bb7-afbe-45a3719aba13_0000_0.glb"), "monster_devorador_crosta", 3500, 0.0),
    (os.path.join(WG_DIR, "agentic_5816674e-f340-4bb7-afbe-45a3719aba13_0001_1.glb"), "monster_besta_crosta",     3500, 0.0),
    (os.path.join(WG_DIR, "agentic_5816674e-f340-4bb7-afbe-45a3719aba13_0002_2.glb"), "npc_koor_dwarf_merchant",  5500, 0.0),
    (os.path.join(WG_DIR, "agentic_5816674e-f340-4bb7-afbe-45a3719aba13_0003_3.glb"), "npc_koor_miner_a",         4500, 0.0),
    (os.path.join(WG_DIR, "agentic_5816674e-f340-4bb7-afbe-45a3719aba13_0004_4.glb"), "npc_koor_scavenger_b",     4500, 0.0),
    (os.path.join(WG_DIR, "agentic_c5fdbfac-7546-4028-813b-3f75ceb3ac92_0000_0.glb"), "prop_sword_rock_a",        2200, 0.0),
    (os.path.join(WG_DIR, "agentic_c5fdbfac-7546-4028-813b-3f75ceb3ac92_0001_1.glb"), "prop_sword_rock_b",        2200, 0.0),
    (os.path.join(WG_DIR, "agentic_c5fdbfac-7546-4028-813b-3f75ceb3ac92_0002_2.glb"), "prop_crystal_pedestal",    2400, 0.0),
    (os.path.join(WG_DIR, "agentic_c5fdbfac-7546-4028-813b-3f75ceb3ac92_0003_3.glb"), "prop_water_basin",         1800, 0.0),
    (os.path.join(WG_DIR, "agentic_c5fdbfac-7546-4028-813b-3f75ceb3ac92_0004_4.glb"), "prop_cave_flora",          2000, 0.0),
    (os.path.join(WG_DIR, "agentic_c5fdbfac-7546-4028-813b-3f75ceb3ac92_0005_5.glb"), "prop_cave_mushrooms",      2000, 0.0),
]


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def extract_floor_textures():
    """Extract real stone Albedo + Normal from cave_floor_tile_flat_01.glb per Seção 5!"""
    floor_glb = os.path.join(FASE1_DIR, "cave_floor_tile_flat_01.glb")
    if not os.path.exists(floor_glb):
        print("WARN: cave_floor_tile_flat_01.glb missing")
        return
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=floor_glb)
    albedo_saved = False
    normal_saved = False
    for mat in bpy.data.materials:
        if not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image is not None:
                img = node.image
                # Check which socket this image feeds
                is_normal = False
                is_base = False
                for out in node.outputs:
                    for link in out.links:
                        to_node = link.to_node
                        to_sock = link.to_socket.name.lower()
                        if to_node.type == 'NORMAL_MAP' or 'normal' in to_sock:
                            is_normal = True
                        elif 'base color' in to_sock or 'color' in to_sock:
                            is_base = True
                if is_base and not albedo_saved:
                    dst = os.path.join(OUT_TEX_DIR, "khardun_stone_floor_albedo.png")
                    img.filepath_raw = dst
                    img.file_format = 'PNG'
                    img.save()
                    albedo_saved = True
                    print(f"[FLOOR_TEX] Saved Albedo -> {dst} ({img.size[0]}x{img.size[1]})")
                elif is_normal and not normal_saved:
                    dst = os.path.join(OUT_TEX_DIR, "khardun_stone_floor_normal.png")
                    img.filepath_raw = dst
                    img.file_format = 'PNG'
                    img.save()
                    normal_saved = True
                    print(f"[FLOOR_TEX] Saved Normal -> {dst} ({img.size[0]}x{img.size[1]})")
    # Fallback: if image wasn't linked cleanly, save first 2 packed images
    if not albedo_saved and len(bpy.data.images) > 0:
        img = bpy.data.images[0]
        dst = os.path.join(OUT_TEX_DIR, "khardun_stone_floor_albedo.png")
        img.filepath_raw = dst
        img.file_format = 'PNG'
        img.save()
        print(f"[FLOOR_TEX] Fallback Albedo -> {dst}")


def count_tris(meshes):
    total = 0
    for obj in meshes:
        mesh = obj.data
        mesh.calc_loop_triangles()
        total += len(mesh.loop_triangles)
    return total


def convert_one(src_glb, out_name, target_tris):
    if not os.path.exists(src_glb):
        print(f"[SKIP] Missing {src_glb}")
        return False

    clear_scene()
    bpy.ops.import_scene.gltf(filepath=src_glb)

    mesh_objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not mesh_objs:
        print(f"[SKIP] No mesh in {src_glb}")
        return False

    # Unparent & apply transforms so bounds are accurate
    bpy.ops.object.select_all(action='DESELECT')
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Remove empties/lights/cameras
    for o in list(bpy.context.scene.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)

    # Join multiple mesh parts into one clean mesh per prop for Static Batching / GPU Instancing
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if len(mesh_objs) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for o in mesh_objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = mesh_objs[0]
        bpy.ops.object.join()

    obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
    obj.name = out_name

    # Center X/Y and ground Z=0 in Blender (so Y=0 in Unity!)
    verts_world = [obj.matrix_world @ v.co for v in obj.data.vertices]
    min_x = min(v.x for v in verts_world)
    max_x = max(v.x for v in verts_world)
    min_y = min(v.y for v in verts_world)
    max_y = max(v.y for v in verts_world)
    min_z = min(v.z for v in verts_world)
    max_z = max(v.z for v in verts_world)
    cx = (min_x + max_x) * 0.5
    cy = (min_y + max_y) * 0.5
    obj.location = Vector((-cx, -cy, -min_z))
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    tris_before = count_tris([obj])
    if target_tris > 0 and tris_before > target_tris:
        ratio = max(0.04, min(1.0, float(target_tris) / float(tris_before)))
        mod = obj.modifiers.new(name="OptDecimate", type='DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    tris_after = count_tris([obj])

    # Extract BaseColor texture next to FBX too (so Unity Materials can always bind cleanly even if FBX embed varies)
    for mat in obj.data.materials:
        if mat is None or not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image is not None:
                img = node.image
                is_base = False
                is_norm = False
                for out in node.outputs:
                    for link in out.links:
                        tn = link.to_node.type
                        sn = link.to_socket.name.lower()
                        if tn == 'NORMAL_MAP' or 'normal' in sn:
                            is_norm = True
                        elif 'base color' in sn or 'color' in sn:
                            is_base = True
                if is_base:
                    tex_path = os.path.join(OUT_TEX_DIR, f"{out_name}_albedo.png")
                    if not os.path.exists(tex_path):
                        img.filepath_raw = tex_path
                        img.file_format = 'PNG'
                        img.save()
                elif is_norm:
                    tex_path = os.path.join(OUT_TEX_DIR, f"{out_name}_normal.png")
                    if not os.path.exists(tex_path):
                        img.filepath_raw = tex_path
                        img.file_format = 'PNG'
                        img.save()

    # Pack images so FBX embed_textures carries them too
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
    dims = (max_x - min_x, max_y - min_y, max_z - min_z)
    print(f"[FBX_OK] {out_name}.fbx | tris: {tris_before} -> {tris_after} | dims: {dims[0]:.2f}x{dims[1]:.2f}x{dims[2]:.2f}")
    return True


def main():
    extract_floor_textures()
    ok = 0
    for src, name, target_tris, _ in ASSETS:
        if convert_one(src, name, target_tris):
            ok += 1
    print(f"=== KHAR-DUN CONVERSION DONE: {ok}/{len(ASSETS)} FBX exported ===")


if __name__ == "__main__":
    main()
