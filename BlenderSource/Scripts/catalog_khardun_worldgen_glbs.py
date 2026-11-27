import os
import math
import bpy
from mathutils import Vector, Euler

SRC_DIR = r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\Planet_Discover_KharDun_3D"
OUT_DIR = r"D:\Planet Discover\BlenderSource\Renders\khardun_worldgen_catalog"
SIZE = 256


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def setup_scene(scene):
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 10
    scene.cycles.max_bounces = 2
    scene.render.resolution_x = SIZE
    scene.render.resolution_y = SIZE
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'

    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.14, 0.16, 0.20, 1.0)
        bg.inputs[1].default_value = 1.4

    ld = bpy.data.lights.new("Sun", type='SUN')
    ld.energy = 3.0
    lo = bpy.data.objects.new("Sun", ld)
    scene.collection.objects.link(lo)
    lo.rotation_euler = Euler((math.radians(52), 0, math.radians(38)), 'XYZ')

    cd = bpy.data.cameras.new("Cam")
    cd.type = 'ORTHO'
    co = bpy.data.objects.new("Cam", cd)
    scene.collection.objects.link(co)
    co.rotation_euler = Euler((math.radians(62), 0, math.radians(35)), 'XYZ')
    scene.camera = co
    return co


def bounds(meshes):
    xs, ys, zs = [], [], []
    dg = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        eo = o.evaluated_get(dg)
        me = eo.to_mesh()
        m = eo.matrix_world
        for v in me.vertices:
            p = m @ v.co
            xs.append(p.x); ys.append(p.y); zs.append(p.z)
        eo.to_mesh_clear()
    if not xs:
        return Vector((0, 0, 0)), Vector((1, 1, 1)), 0
    tris = sum(len(o.data.polygons) for o in meshes)
    return Vector(((min(xs)+max(xs))*0.5, (min(ys)+max(ys))*0.5, (min(zs)+max(zs))*0.5)), Vector((max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs))), tris


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    glbs = sorted([f for f in os.listdir(SRC_DIR) if f.lower().endswith(".glb")])
    for idx, fname in enumerate(glbs):
        clear_scene()
        sc = bpy.context.scene
        cam = setup_scene(sc)
        fp = os.path.join(SRC_DIR, fname)
        bpy.ops.import_scene.gltf(filepath=fp)
        meshes = [o for o in sc.objects if o.type == 'MESH']
        c, s, polys = bounds(meshes)
        span = max(s.x, s.y, s.z, 0.1)
        cam.data.ortho_scale = span * 1.45
        fwd = cam.matrix_world.to_quaternion() @ Vector((0, 0, -1))
        cam.location = c - fwd * (span * 3.0 + 2.0)
        short = f"{idx:02d}_{fname.split('_')[1][:8]}_{fname.split('_')[-2]}"
        out_png = os.path.join(OUT_DIR, short + ".png")
        sc.render.filepath = out_png
        bpy.ops.render.render(write_still=True)
        print(f"CATALOG: {short} | file={fname} | polys={polys} | size=({s.x:.2f},{s.y:.2f},{s.z:.2f})")
    print(f"DONE_CATALOG: {len(glbs)}")


if __name__ == "__main__":
    main()
