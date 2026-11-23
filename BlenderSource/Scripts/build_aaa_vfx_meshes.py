# ==============================================================================
# Planet Discover — Gerador dos 10 Meshes VFX Modulares AAA (Blender 3.3.21 LTS)
# UVs lineares 0..1 perfeitos para Shader Erosion / UV Panning / Fresnel / Decals
# Exporta para: D:\Planet Discover\Game\Assets\Resources\Models\VFX\*.fbx
# ==============================================================================
import os
import math
import bpy
import bmesh
from mathutils import Vector

OUT_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\VFX"
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def finalize_and_export(name, bm, smooth=True):
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    tri_count = sum(max(1, len(p.vertices) - 2) for p in mesh.polygons)
    has_uv = len(mesh.uv_layers) > 0

    out_path = os.path.join(OUT_DIR, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        object_types={'MESH'},
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
    )
    print(f"EXPORTED {name}.fbx | verts={len(mesh.vertices)} tris={tri_count} uv={has_uv}")
    return tri_count


def add_ribbon_strip(bm, uv_layer, rings, u_list):
    """Conecta uma lista de aneis (cada anel = lista de Vector) criando quads com UV linear (U=u_list[i], V=0..1)."""
    vert_rings = []
    for ring in rings:
        vert_rings.append([bm.verts.new(p) for p in ring])
    n_rings = len(vert_rings)
    n_pts = len(vert_rings[0])
    for i in range(n_rings - 1):
        u0 = u_list[i]
        u1 = u_list[i + 1]
        for j in range(n_pts - 1):
            v0 = j / float(n_pts - 1)
            v1 = (j + 1) / float(n_pts - 1)
            try:
                f = bm.faces.new((
                    vert_rings[i][j],
                    vert_rings[i + 1][j],
                    vert_rings[i + 1][j + 1],
                    vert_rings[i][j + 1],
                ))
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
            except ValueError:
                pass


# 1. vfx_slash_arc: Meia-lua 3D curva (210 graus) com UV U=arco(0..1), V=largura(0..1)
def build_slash_arc(arc_deg=210.0, r_inner=0.55, r_outer=1.35, segs=28, tilt_y=0.14):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rings = []
    us = []
    start_rad = math.radians(-arc_deg * 0.5)
    end_rad = math.radians(arc_deg * 0.5)
    for i in range(segs + 1):
        t = i / float(segs)
        ang = start_rad + (end_rad - start_rad) * t
        # Afila suavemente nas pontas da meia-lua
        taper = math.sin(t * math.pi) ** 0.45
        ri = r_outer - (r_outer - r_inner) * max(0.18, taper)
        y_off = math.sin((t - 0.5) * math.pi) * tilt_y
        p_in = Vector((math.sin(ang) * ri, math.cos(ang) * ri, y_off * 0.4))
        p_mid = Vector((math.sin(ang) * ((ri + r_outer) * 0.5), math.cos(ang) * ((ri + r_outer) * 0.5), y_off + 0.04 * taper))
        p_out = Vector((math.sin(ang) * r_outer, math.cos(ang) * r_outer, y_off))
        # No Blender Z-up -> Unity Y-up, colocamos no plano XY (Horizontal no Unity = XZ!)
        rings.append([p_in, p_mid, p_out])
        us.append(t)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_slash_arc", bm)


# 2. vfx_slash_double_cross: Corte duplo em X (para Críticos / Weapon Skills multi-hit)
def build_slash_double_cross():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    for tilt in (32.0, -32.0):
        tr = math.radians(tilt)
        ct, st = math.cos(tr), math.sin(tr)
        rings = []
        us = []
        segs = 22
        for i in range(segs + 1):
            t = i / float(segs)
            ang = math.radians(-95.0 + 190.0 * t)
            taper = math.sin(t * math.pi) ** 0.5
            r_out = 1.30
            r_in = 1.30 - 0.62 * max(0.15, taper)
            ring = []
            for rad in (r_in, (r_in + r_out) * 0.5, r_out):
                x = math.sin(ang) * rad
                y = math.cos(ang) * rad
                z = 0.0
                # Rotacao ao redor de Y para inclinar em X
                rx = x * ct - z * st
                rz = x * st + z * ct
                ring.append(Vector((rx, y, rz)))
            rings.append(ring)
            us.append(t)
        add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_slash_double_cross", bm)


# 3. vfx_ribbon_spiral: Dupla helice ascendente (Skillchains Lv.1-4, Magic Burst, Rollback)
def build_ribbon_spiral():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 40
    height = 2.6
    turns = 1.75
    for strand in range(2):
        phase = strand * math.pi
        rings = []
        us = []
        for i in range(segs + 1):
            t = i / float(segs)
            ang = phase + t * turns * 2.0 * math.pi
            rad = 0.95 * (1.0 - 0.25 * t)
            z = t * height
            w = 0.24 * math.sin(t * math.pi) ** 0.35
            cx = math.cos(ang) * rad
            cy = math.sin(ang) * rad
            rings.append([
                Vector((cx, cy, z - w)),
                Vector((cx * 1.06, cy * 1.06, z)),
                Vector((cx, cy, z + w)),
            ])
            us.append(t * 2.0)
        add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_ribbon_spiral", bm)


# 4. vfx_beam_tube: Cilindro aberto + 2 planos cruzados internos ao longo do eixo +Y (forward no Unity = +Z)
def build_beam_tube():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 12
    length = 1.0
    r = 0.22
    # Tubo externo aberto (eixo -Y para virar +Z na exportacao FBX -Z forward / Y up!)
    # Espera: axis_forward='-Z', axis_up='Y' mapeia Blender (X, Y, Z) -> Unity (X, Z, Y)!
    # Vamos construir ao longo de Blender +Y (0..1) -> Unity +Z (0..1)!
    rings = []
    us = []
    for k in range(5):
        t = k / 4.0
        y = t * length
        ring = []
        for s in range(segs + 1):
            a = (s / float(segs)) * 2.0 * math.pi
            ring.append(Vector((math.cos(a) * r, y, math.sin(a) * r)))
        rings.append(ring)
        us.append(t)
    add_ribbon_strip(bm, uv, rings, us)

    # 2 planos cruzados internos para leitura nitida de qualquer angulo (inclusive top-down!)
    for ang_deg in (0.0, 90.0):
        a = math.radians(ang_deg)
        dx, dz = math.cos(a) * (r * 1.45), math.sin(a) * (r * 1.45)
        r_cross = [
            [Vector((-dx, 0.0, -dz)), Vector((dx, 0.0, dz))],
            [Vector((-dx, length, -dz)), Vector((dx, length, dz))],
        ]
        add_ribbon_strip(bm, uv, r_cross, [0.0, 1.0])

    finalize_and_export("vfx_beam_tube", bm)


# 5. vfx_vortex_funnel: Funil/tornado aberto (base estreita -> topo amplo) com UV continuo
def build_vortex_funnel():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    radial_segs = 24
    height_segs = 10
    rings = []
    us = []
    for h in range(height_segs + 1):
        t = h / float(height_segs)
        z = t * 2.5
        rad = 0.35 + (t ** 1.25) * 1.25
        twist = t * 1.4
        ring = []
        for s in range(radial_segs + 1):
            a = (s / float(radial_segs)) * 2.0 * math.pi + twist
            ring.append(Vector((math.cos(a) * rad, math.sin(a) * rad, z)))
        rings.append(ring)
        us.append(t)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_vortex_funnel", bm)


# 6. vfx_dome_hemi: Cupula hemisferica limpa para Fresnel (Protect, Shell, Estase, Magic Burst)
def build_dome_hemi():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    lon_segs = 24
    lat_segs = 10
    rings = []
    us = []
    for lat in range(lat_segs + 1):
        t = lat / float(lat_segs)
        phi = t * (math.pi * 0.5)  # 0 (equador) -> pi/2 (topo)
        r = max(0.02, math.cos(phi) * 1.0)
        z = math.sin(phi) * 1.0
        ring = []
        for lon in range(lon_segs + 1):
            a = (lon / float(lon_segs)) * 2.0 * math.pi
            ring.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
        rings.append(ring)
        us.append(t)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_dome_hemi", bm)


# 7. vfx_shockwave_torus: Anel chanfrado de onda de choque no plano horizontal
def build_shockwave_torus():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 32
    rings = []
    us = []
    # 3 aneis concentricos em perfil de onda (interno baixo -> crista elevada -> borda externa no solo)
    profile = [(0.62, 0.02), (0.86, 0.22), (1.08, 0.08), (1.28, 0.01)]
    for s in range(segs + 1):
        t = s / float(segs)
        a = t * 2.0 * math.pi
        ca, sa = math.cos(a), math.sin(a)
        rings.append([Vector((ca * pr, sa * pr, pz)) for (pr, pz) in profile])
        us.append(t * 2.0)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_shockwave_torus", bm)


# 8. vfx_shard_spike: Estilhaco / Lanca Cristalina Facetada (Ronin de Cristal, Gelo, Terra, Float!)
def build_shard_spike():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    sides = 6
    levels = [(0.0, 0.02), (0.28, 0.24), (0.72, 0.16), (1.35, 0.005)]
    rings = []
    us = []
    for z, rad in levels:
        ring = []
        for s in range(sides + 1):
            a = (s / float(sides)) * 2.0 * math.pi
            ring.append(Vector((math.cos(a) * rad, math.sin(a) * rad, z)))
        rings.append(ring)
        us.append(z / 1.35)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_shard_spike", bm, smooth=False)


# 9. vfx_chrono_rings: 3 aneis astrolabicos concentricos (assinatura 3D do Oraculo Quantico!)
def build_chrono_rings():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    specs = [
        (1.20, 0.09, 0.0),
        (0.88, 0.07, 28.0),
        (0.56, 0.06, -34.0),
    ]
    segs = 32
    for radius, half_w, tilt_deg in specs:
        tr = math.radians(tilt_deg)
        ct, st = math.cos(tr), math.sin(tr)
        rings = []
        us = []
        for s in range(segs + 1):
            t = s / float(segs)
            a = t * 2.0 * math.pi
            ca, sa = math.cos(a), math.sin(a)
            pts = []
            for dr in (-half_w, half_w):
                r = radius + dr
                x = ca * r
                y = sa * r
                z = 0.0
                ry = y * ct - z * st
                rz = y * st + z * ct
                pts.append(Vector((x, ry, rz)))
            rings.append(pts)
            us.append(t * 2.0)
        add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_chrono_rings", bm)


# 10. vfx_ground_disc: Disco circular plano (UV planar perfeito 0..1) para Circulo ANU, Relogio e Cratera
def build_ground_disc():
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 32
    r = 1.0
    center = bm.verts.new(Vector((0.0, 0.0, 0.02)))
    rim = []
    for s in range(segs):
        a = (s / float(segs)) * 2.0 * math.pi
        rim.append(bm.verts.new(Vector((math.cos(a) * r, math.sin(a) * r, 0.02))))
    for s in range(segs):
        v1 = rim[s]
        v2 = rim[(s + 1) % segs]
        f = bm.faces.new((center, v1, v2))
        f.loops[0][uv].uv = (0.5, 0.5)
        f.loops[1][uv].uv = (0.5 + v1.co.x * 0.5, 0.5 + v1.co.y * 0.5)
        f.loops[2][uv].uv = (0.5 + v2.co.x * 0.5, 0.5 + v2.co.y * 0.5)
    finalize_and_export("vfx_ground_disc", bm)


def main():
    build_slash_arc()
    build_slash_double_cross()
    build_ribbon_spiral()
    build_beam_tube()
    build_vortex_funnel()
    build_dome_hemi()
    build_shockwave_torus()
    build_shard_spike()
    build_chrono_rings()
    build_ground_disc()
    print("ALL_10_VFX_MESHES_BUILT_SUCCESSFULLY")


if __name__ == "__main__":
    main()
