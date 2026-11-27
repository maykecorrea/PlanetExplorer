import os
import bpy

SRC = r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\BOSS.glb"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)

print("=== OBJECTS ===")
for o in bpy.data.objects:
    extra = ""
    if o.type == 'MESH':
        o.data.calc_loop_triangles()
        extra = f" | tris={len(o.data.loop_triangles)}"
    elif o.type == 'ARMATURE':
        extra = f" | bones={len(o.data.bones)}"
    print(f"  {o.type}: {o.name}{extra}")

print("=== ACTIONS (ANIMATION CLIPS) ===")
for a in bpy.data.actions:
    f0, f1 = a.frame_range
    print(f"  ACTION: '{a.name}' | frames={f0:.1f}..{f1:.1f} | fcurves={len(a.fcurves)}")

print("=== IMAGES ===")
for img in bpy.data.images:
    print(f"  IMG: '{img.name}' | {img.size[0]}x{img.size[1]}")
