import bpy
import os
import mathutils

PLANETS_DIR = r"z:\Planet Discover\BlenderSource\planetas"
UNITY_PLANETS_DIR = r"z:\Planet Discover\Game\Assets\Resources\Models\Planets"
UNITY_PLANET_TEX_DIR = r"z:\Planet Discover\Game\Assets\Resources\Textures\Planets"

os.makedirs(UNITY_PLANETS_DIR, exist_ok=True)
os.makedirs(UNITY_PLANET_TEX_DIR, exist_ok=True)

for idx in range(1, 12):
    src = os.path.join(PLANETS_DIR, f"{idx}.glb")
    if not os.path.exists(src):
        print(f"[PLANET SKIP] {src}")
        continue

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)

    # Unparent from RootNode preserving world transform
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and o.parent is not None:
            mw = o.matrix_world.copy()
            o.parent = None
            o.matrix_world = mw
    for o in list(bpy.data.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)

    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        print(f"[PLANET EMPTY] {idx}.glb")
        continue

    # Compute world bbox across all sub-meshes (including rings/moons if any!)
    mins = mathutils.Vector((1e9, 1e9, 1e9))
    maxs = mathutils.Vector((-1e9, -1e9, -1e9))
    total_faces = 0
    for o in meshes:
        total_faces += len(o.data.polygons)
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            for k in range(3):
                mins[k] = min(mins[k], w[k])
                maxs[k] = max(maxs[k], w[k])

    center = (mins + maxs) * 0.5
    size = maxs - mins
    # Normalize diameter based on the Y/Z body height (so ringed planets aren't shrunk tiny!)
    ref_diam = max(0.001, min(max(size.x, size.y), size.z) if size.z > 0.001 else max(size))
    scale_f = 2.0 / ref_diam

    for o in meshes:
        o.location -= center
        o.location *= scale_f
        o.scale *= scale_f
        for p in o.data.polygons:
            p.use_smooth = True

    # Extract embedded texture if present
    has_tex = False
    for img in bpy.data.images:
        if img.size[0] > 0 and img.has_data:
            out_png = os.path.join(UNITY_PLANET_TEX_DIR, f"planet_{idx}_tex.png")
            img.filepath_raw = out_png
            img.file_format = 'PNG'
            img.save()
            has_tex = True
            print(f"[PLANET {idx}] tex={img.name} ({img.size[0]}x{img.size[1]}) -> planet_{idx}_tex.png")
            break

    mats_info = [m.name for o in meshes for m in o.data.materials if m]
    out_fbx = os.path.join(UNITY_PLANETS_DIR, f"planet_{idx}.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        bake_anim=False,
        object_types={'MESH'},
        mesh_smooth_type='FACE',
        path_mode='COPY',
        embed_textures=True,
    )
    print(f"[PLANET EXPORTED] planet_{idx}.fbx faces={total_faces} has_tex={has_tex} mats={mats_info[:4]} size={os.path.getsize(out_fbx)//1024}KB")
