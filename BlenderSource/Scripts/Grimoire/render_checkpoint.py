import bpy
import math
import os
import sys
from mathutils import Vector

OUT_DIR = r"C:\Users\Mayke\.gemini\antigravity\brain\e0a4d4b3-12a7-495a-b0d4-6c67282e3064"
os.makedirs(OUT_DIR, exist_ok=True)


def count_scene_triangles():
    depsgraph = bpy.context.evaluated_depsgraph_get()
    total = 0
    for obj in bpy.data.objects:
        if obj.type != "MESH" or obj.hide_render:
            continue
        eval_obj = obj.evaluated_get(depsgraph)
        me = eval_obj.to_mesh()
        me.calc_loop_triangles()
        total += len(me.loop_triangles)
        eval_obj.to_mesh_clear()
    return total


def ensure_preview_lights():
    if "06_Studio_Lights" in bpy.data.collections and len(bpy.data.collections["06_Studio_Lights"].objects) > 0:
        return
    col = bpy.data.collections.get("_TempPreview")
    if col is None:
        col = bpy.data.collections.new("_TempPreview")
        bpy.context.scene.collection.children.link(col)

    def add_area(name, loc, rot_deg, energy, size, color):
        if name in bpy.data.objects:
            return
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        col.objects.link(lo)

    add_area("_TmpKey",  ( 0.45, -0.45, 0.55), (48, 0,  45), 14.0, 0.55, (0.95, 0.97, 1.0))
    add_area("_TmpCyan", (-0.50,  0.25, 0.30), (68, 0, -115), 9.0, 0.45, (0.20, 0.88, 1.0))
    add_area("_TmpMag",  ( 0.45,  0.40, 0.25), (72, 0,  135), 8.0, 0.45, (1.0, 0.22, 0.80))


def render_views(blend_path, views, frame=1, res=(960, 640), studio_mode=False):
    bpy.ops.wm.open_mainfile(filepath=blend_path)
    scene = bpy.context.scene
    scene.frame_set(frame)
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_gtao = True
    scene.eevee.gtao_distance = 0.08
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.90
    scene.eevee.bloom_intensity = 0.14 if studio_mode else 0.08
    scene.eevee.bloom_radius = 5.5
    scene.eevee.taa_render_samples = 48 if studio_mode else 24
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    if not studio_mode:
        if scene.world is None:
            scene.world = bpy.data.worlds.new("CheckpointWorld")
        scene.world.use_nodes = True
        bg = scene.world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs["Color"].default_value = (0.04, 0.055, 0.085, 1.0)
            bg.inputs["Strength"].default_value = 0.75
        ensure_preview_lights()

    # Create or reuse checkpoint camera
    cam_obj = bpy.data.objects.get("_CheckpointCam")
    if cam_obj is None:
        cam_data = bpy.data.cameras.new("_CheckpointCam")
        cam_obj = bpy.data.objects.new("_CheckpointCam", cam_data)
        scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    target_obj = bpy.data.objects.get("_CheckpointTarget")
    if target_obj is None:
        target_obj = bpy.data.objects.new("_CheckpointTarget", None)
        scene.collection.objects.link(target_obj)

    cam_obj.constraints.clear()
    track = cam_obj.constraints.new(type="TRACK_TO")
    track.target = target_obj
    track.track_axis = "TRACK_NEGATIVE_Z"
    track.up_axis = "UP_Y"

    scene.render.resolution_x = res[0]
    scene.render.resolution_y = res[1]
    scene.render.image_settings.file_format = "PNG"

    tris = count_scene_triangles()
    print(f"[CHECKPOINT] Scene triangles (frame {frame}): {tris}")

    for filename, cam_loc, target_loc, lens, ortho_scale in views:
        cam_obj.location = Vector(cam_loc)
        target_obj.location = Vector(target_loc)
        if ortho_scale is not None:
            cam_obj.data.type = "ORTHO"
            cam_obj.data.ortho_scale = ortho_scale
        else:
            cam_obj.data.type = "PERSP"
            cam_obj.data.lens = lens
        cam_obj.data.clip_start = 0.005
        cam_obj.data.clip_end = 20.0
        out_path = os.path.join(OUT_DIR, filename)
        scene.render.filepath = out_path
        bpy.ops.render.render(write_still=True)
        print(f"[RENDERED] {out_path}")
