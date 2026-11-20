import bpy
import os
import mathutils

PETS_DIR = r"z:\Planet Discover\BlenderSource\pets"

for f in sorted(os.listdir(PETS_DIR)):
    if not f.lower().endswith(".glb"):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(PETS_DIR, f))
    print(f"\n===== {f} =====")
    print(f"  actions: {[a.name for a in bpy.data.actions]}")
    mins = mathutils.Vector((1e9, 1e9, 1e9))
    maxs = mathutils.Vector((-1e9, -1e9, -1e9))
    for o in bpy.data.objects:
        info = f"  OBJ {o.name} type={o.type} parent={o.parent.name if o.parent else None}"
        if o.type == 'MESH':
            me = o.data
            info += f" verts={len(me.vertices)} faces={len(me.polygons)} mats={[m.name for m in me.materials if m]} vgroups={len(o.vertex_groups)}"
            for v in me.vertices:
                w = o.matrix_world @ v.co
                for i in range(3):
                    mins[i] = min(mins[i], w[i]); maxs[i] = max(maxs[i], w[i])
        if o.type == 'ARMATURE':
            info += f" bones={len(o.data.bones)} names={[b.name for b in o.data.bones][:12]}"
        print(info)
    for img in bpy.data.images:
        print(f"  IMG {img.name} size={tuple(img.size)}")
    print(f"  BBOX min={tuple(round(x,3) for x in mins)} max={tuple(round(x,3) for x in maxs)} size={tuple(round(maxs[i]-mins[i],3) for i in range(3))}")
