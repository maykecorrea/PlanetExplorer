import bpy
import os
import math
import mathutils

PETS_DIR = r"z:\Planet Discover\BlenderSource\pets"
OUT_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\bec9245a-fb99-493d-9efe-bcaea4afe29f\scratch"
os.makedirs(OUT_DIR, exist_ok=True)

for f in sorted(os.listdir(PETS_DIR)):
    if not f.lower().endswith(".glb"):
        continue
    stem = os.path.splitext(f)[0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(PETS_DIR, f))
    for o in bpy.data.objects:
        if o.type == 'MESH':
            print(f"[{stem}] {o.name} loc={tuple(round(x,3) for x in o.matrix_world.translation)}")

    mins = mathutils.Vector((1e9, 1e9, 1e9))
    maxs = mathutils.Vector((-1e9, -1e9, -1e9))
    for o in bpy.data.objects:
        if o.type == 'MESH':
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                for i in range(3):
                    mins[i] = min(mins[i], w[i]); maxs[i] = max(maxs[i], w[i])
    c = (mins + maxs) * 0.5
    size = max(maxs - mins)

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.render.resolution_x = 420
    scene.render.resolution_y = 320

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = size * 1.25
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam

    # Top view (looking down -Z): image up = +Y, image right = +X
    cam.location = (c.x, c.y, c.z + size * 3)
    cam.rotation_euler = (0, 0, 0)
    scene.render.filepath = os.path.join(OUT_DIR, f"pet_{stem}_top.png")
    bpy.ops.render.render(write_still=True)

    # Side view from +X looking toward -X: image right = +Y? (camera rotated)
    cam.location = (c.x + size * 3, c.y, c.z)
    cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    scene.render.filepath = os.path.join(OUT_DIR, f"pet_{stem}_side.png")
    bpy.ops.render.render(write_still=True)
