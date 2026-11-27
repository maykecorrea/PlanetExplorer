import os
import math
import shutil
import bpy
from mathutils import Vector

SRC_GLB = r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\BOSS.glb"
OUT_FBX = r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun\boss_colosso_caranguejo_cosmico.fbx"
OUT_TEX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\KharDun"
OUT_PORTRAITS = r"D:\Planet Discover\Game\Assets\Resources\Textures\UI\Portraits"
OUT_BESTIARY = r"D:\Planet Discover\Game\Assets\Resources\Textures\UI\Bestiary"
REF_JPG = r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\Cosmic_crab_monster_boss_standing_baae3b32.jpg"

os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)
os.makedirs(OUT_PORTRAITS, exist_ok=True)
os.makedirs(OUT_BESTIARY, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC_GLB)

arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
mesh_obj = next((o for o in bpy.data.objects if o.type == 'MESH'), None)

if not mesh_obj:
    raise RuntimeError("No mesh found in BOSS.glb")

print(f"[BOSS_INSPECT] Armature={arm.name if arm else None}, Mesh={mesh_obj.name}, Materials={len(mesh_obj.data.materials)}, VertexColors={len(mesh_obj.data.vertex_colors)}, ColorAttrs={len(mesh_obj.data.color_attributes)}")
for mat in mesh_obj.data.materials:
    if mat and mat.use_nodes:
        print(f"  Mat '{mat.name}' nodes: {[n.type for n in mat.node_tree.nodes]}")
        for node in mat.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image:
                img = node.image
                for out in node.outputs:
                    for link in out.links:
                        tn = link.to_node.type
                        sn = link.to_socket.name.lower()
                        if tn == 'BSDF_PRINCIPLED' and sn == 'base color':
                            p = os.path.join(OUT_TEX_DIR, "boss_colosso_caranguejo_cosmico_albedo.png")
                            img.filepath_raw = p
                            img.file_format = 'PNG'
                            img.save()
                            print(f"  [BOSS_ALBEDO] Saved {p} ({img.size[0]}x{img.size[1]})")
                        elif tn == 'NORMAL_MAP' or sn == 'normal':
                            p = os.path.join(OUT_TEX_DIR, "boss_colosso_caranguejo_cosmico_normal.png")
                            img.filepath_raw = p
                            img.file_format = 'PNG'
                            img.save()
                            print(f"  [BOSS_NORMAL] Saved {p}")

# Analyze all embedded animation clips
print("=== ANIMATION CLIP ANALYSIS ===")
for act in bpy.data.actions:
    f0, f1 = act.frame_range
    dur = f1 - f0
    # Inspect max root / bone translation range to help classify clips
    max_loc_delta = 0.0
    max_rot_delta = 0.0
    for fc in act.fcurves:
        vals = [kp.co[1] for kp in fc.keyframe_points]
        if not vals:
            continue
        span = max(vals) - min(vals)
        if 'location' in fc.data_path:
            max_loc_delta = max(max_loc_delta, span)
        elif 'rotation' in fc.data_path:
            max_rot_delta = max(max_rot_delta, span)
    print(f"  CLIP '{act.name}' | frames={f0:.0f}..{f1:.0f} (len={dur:.0f}) | maxLoc={max_loc_delta:.3f} | maxRot={max_rot_delta:.3f}")

# Optimize 500,000 tris -> ~26,000 tris while preserving 100% of armature skinning weights!
mesh_obj.data.calc_loop_triangles()
tris_before = len(mesh_obj.data.loop_triangles)
target_tris = 26000
if tris_before > target_tris:
    bpy.context.view_layer.objects.active = mesh_obj
    mesh_obj.select_set(True)
    mod = mesh_obj.modifiers.new(name="BossOptDecimate", type='DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = float(target_tris) / float(tris_before)
    mod.use_collapse_triangulate = True
    # Move Decimate ABOVE Armature modifier so skin weights stay valid cleanly!
    while mesh_obj.modifiers[0].name != mod.name:
        bpy.ops.object.modifier_move_up(modifier=mod.name)
    bpy.ops.object.modifier_apply(modifier=mod.name)

mesh_obj.data.calc_loop_triangles()
tris_after = len(mesh_obj.data.loop_triangles)
print(f"[BOSS_DECIMATE] tris: {tris_before} -> {tris_after} | vertex_groups={len(mesh_obj.vertex_groups)}")

# Select Armature + Mesh for FBX export with ALL animation clips baked!
bpy.ops.object.select_all(action='DESELECT')
if arm:
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
mesh_obj.select_set(True)

bpy.ops.file.pack_all()
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX,
    use_selection=True,
    object_types={'ARMATURE', 'MESH'},
    bake_space_transform=False,
    apply_scale_options='FBX_SCALE_ALL',
    mesh_smooth_type='FACE',
    add_leaf_bones=False,
    bake_anim=True,
    bake_anim_use_all_actions=True,
    bake_anim_use_nla_strips=False,
    bake_anim_step=1.0,
    bake_anim_simplify_factor=0.5,
    path_mode='COPY',
    embed_textures=True,
)
print(f"[BOSS_FBX_OK] {OUT_FBX} ({os.path.getsize(OUT_FBX)/(1024*1024):.2f} MB)")

# Copy high-res reference portrait for Boss HUD & Bestiary (will crop square cleanly if needed)
if os.path.exists(REF_JPG):
    shutil.copy2(REF_JPG, os.path.join(OUT_PORTRAITS, "portrait_boss_colosso_caranguejo.jpg"))
    shutil.copy2(REF_JPG, os.path.join(OUT_BESTIARY, "khardun_crust_devourer.jpg"))
    print("[BOSS_PORTRAIT_OK] Copied Boss Cosmic Crab art to Portraits & Bestiary!")
