import os
import math
import bpy
import bmesh
from mathutils import Vector

OUT_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun\Arenas"
os.makedirs(OUT_DIR, exist_ok=True)


def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def plateau_height(x, z, cx, cz, rx, rz, h, ramp_width=2.8):
    """Smoothly beveled rectangular/elliptical tactical plateau with walkable sloped ramps."""
    dx = max(0.0, abs(x - cx) - rx)
    dz = max(0.0, abs(z - cz) - rz)
    dist = math.sqrt(dx * dx + dz * dz)
    if dist >= ramp_width:
        return 0.0
    return h * (1.0 - smoothstep(0.0, ramp_width, dist))


def build_arena(name, size_m, segs, height_fn, border_wall_height=3.6):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)

    bm = bmesh.new()
    half = size_m * 0.5
    step = size_m / float(segs)

    # Create grid vertices
    grid = []
    for iz in range(segs + 1):
        row = []
        z = -half + iz * step
        for ix in range(segs + 1):
            x = -half + ix * step
            # Outer boundary rim rises smoothly into a clean low rock wall keeping fighters inside
            edge_dist = min(half - abs(x), half - abs(z))
            rim = border_wall_height * (1.0 - smoothstep(0.0, 3.2, edge_dist)) if edge_dist < 3.2 else 0.0
            y = height_fn(x, z) + rim
            # Blender Z-up -> Unity Y-up (bake_space_transform converts Z->Y!)
            v = bm.verts.new((x, z, y))
            row.append(v)
        grid.append(row)

    bm.verts.ensure_lookup_table()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    uv_scale = 1.0 / 3.2

    for iz in range(segs):
        for ix in range(segs):
            v00 = grid[iz][ix]
            v10 = grid[iz][ix + 1]
            v11 = grid[iz + 1][ix + 1]
            v01 = grid[iz + 1][ix]
            f = bm.faces.new((v00, v10, v11, v01))
            f.smooth = False
            for loop in f.loops:
                co = loop.vert.co
                loop[uv_layer].uv = (co.x * uv_scale, co.y * uv_scale)

    bm.to_mesh(mesh)
    bm.free()

    # Smooth normals on ramps/terraces while preserving crisp stone facets
    for p in mesh.polygons:
        p.use_smooth = True
    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(38.0)

    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    out_fbx = os.path.join(OUT_DIR, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
    )
    mesh.calc_loop_triangles()
    print(f"[ARENA_FBX_OK] {name}.fbx | size={size_m}x{size_m}m | tris={len(mesh.loop_triangles)}")


def height_cenario_a(x, z):
    # Cratera da Nave: 3 plataformas táticas limpas (+0.9m e +1.8m) com rampas largas
    h = 0.0
    h = max(h, plateau_height(x, z, -8.5,  6.5, 4.2, 3.6, 1.35, 3.0))
    h = max(h, plateau_height(x, z,  9.0, -6.0, 4.5, 3.4, 1.80, 3.2))
    h = max(h, plateau_height(x, z,  0.0,  0.0, 3.0, 2.6, 0.75, 2.6))
    return h


def height_cenario_b(x, z):
    # Caverna dos 4 Pilares: 4 cantos elevados (+1.2m) + ilha central (+0.85m)
    h = 0.0
    h = max(h, plateau_height(x, z, -9.5,  9.5, 3.2, 3.2, 1.25, 2.8))
    h = max(h, plateau_height(x, z,  9.5,  9.5, 3.2, 3.2, 1.25, 2.8))
    h = max(h, plateau_height(x, z, -9.5, -9.5, 3.2, 3.2, 1.25, 2.8))
    h = max(h, plateau_height(x, z,  9.5, -9.5, 3.2, 3.2, 1.25, 2.8))
    h = max(h, plateau_height(x, z,  0.0,  0.0, 4.2, 3.8, 0.90, 3.0))
    return h


def height_cenario_c(x, z):
    # Caverna Profunda / Cidade do Koor: 2 degraus longos laterais (+1.1m e +1.9m) e centro amplo
    h = 0.0
    h = max(h, plateau_height(x, z, -11.0,  0.0, 3.8, 8.5, 1.25, 3.2))
    h = max(h, plateau_height(x, z,  11.0,  2.5, 3.8, 7.0, 1.85, 3.4))
    h = max(h, plateau_height(x, z,   0.0, 10.5, 6.0, 3.0, 0.95, 2.8))
    return h


def height_boss_arena(x, z):
    # ARENA DO BOSS (60m x 60m): centro plano GIGANTE (36m livres pra correr do Bolao de Luz de 2s!)
    # + 4 terracos perifericos altos (+1.35m e +2.10m) com rampas ultra-largas para dano de altura!
    h = 0.0
    h = max(h, plateau_height(x, z, -18.5,  14.0, 5.5, 5.0, 1.45, 4.0))
    h = max(h, plateau_height(x, z,  18.5,  14.0, 5.5, 5.0, 2.05, 4.2))
    h = max(h, plateau_height(x, z, -18.5, -14.0, 5.5, 5.0, 1.85, 4.0))
    h = max(h, plateau_height(x, z,  18.5, -14.0, 5.5, 5.0, 1.35, 4.0))
    # Pequeno degrau tatico norte/sul sem travar corrida lateral
    h = max(h, plateau_height(x, z,   0.0,  19.5, 7.5, 3.2, 1.15, 3.5))
    return h


def main():
    # Exatamente 3 Arenas Paralelas de Combate (Cenario B / Mapa das Torres NAO tem bixos!):
    # 1) Mapa Inicial (Cenario A) | 2) Mapa do Boss (Cenario C) | 3) Arena GRANDE do BOSS (60x60m)
    build_arena("arena_khardun_cenarioA", 38.0, 36, height_cenario_a, border_wall_height=3.4)
    build_arena("arena_khardun_cenarioC", 42.0, 38, height_cenario_c, border_wall_height=3.8)
    build_arena("arena_khardun_boss",     60.0, 48, height_boss_arena, border_wall_height=4.5)
    print("=== ALL 3 CLEAN PARALLEL COMBAT ARENAS EXPORTED ===")


if __name__ == "__main__":
    main()
