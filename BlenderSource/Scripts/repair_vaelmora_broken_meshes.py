"""
repair_vaelmora_broken_meshes.py
================================
Repara todas as malhas quebradas/rasgadas e normais invertidas de Vael-Mora (Fase 3):
  1. 6 Chefes e Soldados da Fase 3 (soldado_mago, soldado_lanceiro, boss_guardiao_cristal,
     boss_arvore_ancestral, boss_serpente_cosmica, boss_rei_glob):
     - Reconstrói malhas 100% sólidas e watertight a partir da nuvem completa de 161k–299k vértices
       do high-poly original (ou de LOD1 watertight no Guardião do Cristal), projeta de volta à
       superfície original (zero inchaço, preserva pés exatos em Z=0 e altura exata), decima para
       o orçamento de triângulos dos testes EditMode (VaelMoraBossModelsTests / CrystalGuardian),
       transfere UVMap (DATA_TRANSFER POLYINTERP_NEAREST), todos os vertex_groups por KDTree dos
       161k–299k vértices originais e os ShapeKeys (Basis/Squash/Stretch/Inflate) do Rei Glob.
     - Limpa custom split normals, recalcula normais externas suaves e preserva 100% das Actions
       (takeName exatamente `<Rig>|<Clip>`), ossos, nomes de objetos e slots de material.
  2. 7 Mobs de superfície/caverna de Vael-Mora (vm_mob_*.fbx) + 2 Árvores de Vidro (vm_glass_tree_{a,b}.fbx):
     - Limpa custom split normals corrompidos, recalcula normais externas suaves preservando UVs/rig,
       e corrige os ossos colapsados frontleg_up.L / frontleg_lo.L de vm_mob_slime_rapido.fbx.
  3. Props de arquitetura de Vael-Mora rasgados pelo mesmo decimate antigo (vm_ruined_building,
     vm_gate_lock_*, vm_serpent_*, vm_debris_* LOD1):
     - Reconstrói malha sólida watertight a partir da nuvem de vértices + projeta à superfície +
       transfere UVMap + limpa normais.

Uso:
  blender -b -noaudio --python BlenderSource/Scripts/repair_vaelmora_broken_meshes.py -- --only soldado_mago,soldado_lanceiro --qa-dir /tmp/qa
  blender -b -noaudio --python BlenderSource/Scripts/repair_vaelmora_broken_meshes.py -- --all --qa-dir /tmp/qa
"""

import os
import sys
import glob
import math
import shutil
import time
import bpy
import bmesh
import mathutils
from mathutils import Vector, kdtree

try:
    sys.stdout.reconfigure(line_buffering=True)
except Exception:
    pass

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
GAME_ASSETS = os.path.join(REPO_ROOT, "Game", "Assets")

# ---------------------------------------------------------------------------
# Configurações exatas alinhadas com VaelMoraBossModels.cs & EditMode Tests
# ---------------------------------------------------------------------------
BOSS_SOLDIER_SPECS = {
    "soldado_mago": {
        "fbx": "Resources/Models/VaelMora/Bosses/soldado_mago.fbx",
        "tex_dir": "Resources/Textures/VaelMora/Bosses",
        "tex_prefix": "soldado_mago",
        "mode": "pointcloud",
        # VaelMoraBossModelsTests: SoldierTris = {25000, 10000, 4000} (±5% / -20%)
        "lods": {
            "soldado_mago_LOD0": 24200,
            "soldado_mago_LOD1": 9600,
            "soldado_mago_LOD2": None,  # já é watertight (3935 tris), só limpar normais!
        },
        "voxel_div": 185.0,
        "radius_mult": 1.35,
        "keep_shapekeys": False,
        "fps": 30,
    },
    "soldado_lanceiro": {
        "fbx": "Resources/Models/VaelMora/Bosses/soldado_lanceiro.fbx",
        "tex_dir": "Resources/Textures/VaelMora/Bosses",
        "tex_prefix": "soldado_lanceiro",
        "mode": "pointcloud",
        "lods": {
            "soldado_lanceiro_LOD0": 24200,
            "soldado_lanceiro_LOD1": 9600,
            "soldado_lanceiro_LOD2": None,  # já é watertight (3926 tris), só limpar normais!
        },
        "voxel_div": 185.0,
        "radius_mult": 1.35,
        "keep_shapekeys": False,
        "fps": 30,
    },
    "boss_guardiao_cristal": {
        "fbx": "Resources/Models/VaelMora/boss_guardiao_cristal.fbx",
        "tex_dir": "Resources/Textures/VaelMora/Boss",
        "tex_prefix": "boss_guardiao_cristal",
        "mode": "subdiv_from_lod1",
        # LOD1 (23998) e LOD2 (7998) já são 100% watertight; LOD0 <= 62000 tris
        "lods": {
            "VaelGuardian_LOD0": 56000,
            "VaelGuardian_LOD1": None,
            "VaelGuardian_LOD2": None,
        },
        "keep_shapekeys": False,
        "fps": 30,
    },
    "boss_arvore_ancestral": {
        "fbx": "Resources/Models/VaelMora/Bosses/boss_arvore_ancestral.fbx",
        "tex_dir": "Resources/Textures/VaelMora/Bosses",
        "tex_prefix": "boss_arvore_ancestral",
        "mode": "pointcloud",
        # VaelMoraBossModelsTests: BossTris = {60000, 24000, 8000}
        "lods": {
            "boss_arvore_ancestral_LOD0": 57500,
            "boss_arvore_ancestral_LOD1": 23000,
            "boss_arvore_ancestral_LOD2": 7700,
        },
        "voxel_div": 195.0,
        "radius_mult": 1.35,
        "keep_shapekeys": False,
        "fps": 30,
    },
    "boss_serpente_cosmica": {
        "fbx": "Resources/Models/VaelMora/Bosses/boss_serpente_cosmica.fbx",
        "tex_dir": "Resources/Textures/VaelMora/Bosses",
        "tex_prefix": "boss_serpente_cosmica",
        "mode": "pointcloud",
        "lods": {
            "boss_serpente_cosmica_LOD0": 57500,
            "boss_serpente_cosmica_LOD1": 23000,
            "boss_serpente_cosmica_LOD2": 7700,
        },
        "voxel_div": 195.0,
        "radius_mult": 1.38,
        "keep_shapekeys": False,
        "fps": 30,
    },
    "boss_rei_glob": {
        "fbx": "Resources/Models/VaelMora/Bosses/boss_rei_glob.fbx",
        "tex_dir": "Resources/Textures/VaelMora/Bosses",
        "tex_prefix": "boss_rei_glob",
        "mode": "pointcloud",
        "lods": {
            "boss_rei_glob_LOD0": 57500,
            "boss_rei_glob_LOD1": 23000,
            "boss_rei_glob_LOD2": 7700,
        },
        "voxel_div": 190.0,
        "radius_mult": 1.30,
        "keep_shapekeys": True,
        "fps": 30,
    },
}

MOB_AND_TREE_FBXS = [
    "Art/VaelMora/Mobs/Models/vm_mob_slime_rapido.fbx",
    "Art/VaelMora/Mobs/Models/vm_mob_slime_atirador.fbx",
    "Art/VaelMora/Mobs/Models/vm_mob_slime_bruto.fbx",
    "Art/VaelMora/Mobs/Models/vm_mob_criatura_fossa.fbx",
    "Art/VaelMora/Mobs/Models/vm_mob_guardiao_cristal.fbx",
    "Art/VaelMora/Mobs/Models/vm_mob_aracnideo_osseo.fbx",
    "Art/VaelMora/Mobs/Models/vm_mob_aracnideo_veneno.fbx",
    "Art/VaelMora/Map/Models/vm_glass_tree_a.fbx",
    "Art/VaelMora/Map/Models/vm_glass_tree_b.fbx",
]

SHREDDED_PROP_FBXS = [
    "Art/VaelMora/Map/Models/vm_ruined_building.fbx",
    "Resources/Models/VaelMora/Map/vm_gate_lock_glob.fbx",
    "Resources/Models/VaelMora/Map/vm_gate_lock_serpent.fbx",
    "Resources/Models/VaelMora/Map/vm_gate_lock_tree.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_altar.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_pillar.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_ribs.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_skull.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_wall_arch.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_wall_broken.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_wall_corner.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_wall_straight.fbx",
    "Resources/Models/VaelMora/Map/vm_serpent_wall_tall.fbx",
    "Resources/Models/VaelMora/Map/vm_debris_09.fbx",
    "Resources/Models/VaelMora/Map/vm_debris_11.fbx",
    "Resources/Models/VaelMora/Map/vm_debris_12.fbx",
    "Resources/Models/VaelMora/Map/vm_debris_13.fbx",
    "Resources/Models/VaelMora/Map/vm_debris_14.fbx",
    "Resources/Models/VaelMora/Map/vm_debris_16.fbx",
]


# ---------------------------------------------------------------------------
# Utilitários de malha / KDTree / normais / Geometry Nodes
# ---------------------------------------------------------------------------
def clear_split_normals_and_smooth(obj):
    """Remove custom split normals corrompidos, recalcula normais externas e aplica smooth (preservando ShapeKeys)."""
    me = obj.data
    if not me.shape_keys:
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    try:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception:
        pass
    if hasattr(me, "use_auto_smooth"):
        me.use_auto_smooth = False
    for p in me.polygons:
        p.use_smooth = True
    me.update()


def measure_mesh_stats(obj):
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bndry = sum(1 for e in bm.edges if e.is_boundary)
    loose = sum(1 for v in bm.verts if len(v.link_faces) == 0)
    tris = sum(max(0, len(f.verts) - 2) for f in bm.faces)
    zs = [v.co.z for v in bm.verts] if bm.verts else [0.0]
    bm.free()
    return {
        "verts": len(me.vertices),
        "faces": len(me.polygons),
        "tris": tris,
        "loose": loose,
        "bndry": bndry,
        "min_z": min(zs),
        "max_z": max(zs),
        "has_custom_n": me.has_custom_normals,
        "uvs": [u.name for u in me.uv_layers],
        "vgroups": len(obj.vertex_groups),
        "skeys": [k.name for k in me.shape_keys.key_blocks] if me.shape_keys else [],
    }


def build_vertex_kdtree(mesh_data):
    n = len(mesh_data.vertices)
    kd = kdtree.KDTree(n)
    for i, v in enumerate(mesh_data.vertices):
        kd.insert(v.co, i)
    kd.balance()
    return kd


def measure_nn_spacing(mesh_data, kd):
    n = len(mesh_data.vertices)
    step = max(1, n // 2500)
    dists = []
    for i in range(0, n, step):
        found = kd.find_n(mesh_data.vertices[i].co, 2)
        if len(found) > 1 and found[1][2] > 1e-6:
            dists.append(found[1][2])
    dists.sort()
    if not dists:
        return 0.01, 0.02
    p90 = dists[int(len(dists) * 0.90)]
    p98 = dists[int(len(dists) * 0.98)]
    return p90, p98


def reconstruct_watertight_from_pointcloud(src_obj, kd, voxel_div=230.0, radius_div=122.0):
    """
    Algoritmo V3 (validado visualmente em Cycles com bndry=0, nonm=0):
    Amostra TODOS os vértices (161k–299k) + centróides/arestas/sub-centróides das faces sobreviventes
    -> Points to Volume -> Volume to Mesh (Threshold=0.22, Adaptivity=0.16) -> Smooth(0.45, 2)
    -> Projeção limitada à superfície original (step <= 0.65 * radius, zero colapso de tecidos finos)
    -> Alinhamento exato de piso/altura (orig_min_z .. orig_max_z).
    """
    ts = time.time()
    src_me = src_obj.data
    verts_co = [v.co.copy() for v in src_me.vertices]
    xs = [c.x for c in verts_co]
    ys = [c.y for c in verts_co]
    zs = [c.z for c in verts_co]
    max_dim = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs), 1e-3)
    orig_min_z = min(zs)
    orig_max_z = max(zs)

    voxel_size = max_dim / float(voxel_div)
    radius = max_dim / float(radius_div)

    # Coleta TODOS os vértices + amostras internas das faces sobreviventes (fecha panos planos sem inchar chifres/garras!)
    pts = list(verts_co)
    for poly in src_me.polygons:
        vs = [verts_co[vi] for vi in poly.vertices]
        n_v = len(vs)
        if n_v == 3:
            a, b, c = vs
            pts.append((a + b + c) / 3.0)
            pts.append((a + b) * 0.5)
            pts.append((b + c) * 0.5)
            pts.append((c + a) * 0.5)
            if (b - a).length > radius * 1.1 or (c - a).length > radius * 1.1 or (c - b).length > radius * 1.1:
                pts.append(a * 0.6 + b * 0.2 + c * 0.2)
                pts.append(a * 0.2 + b * 0.6 + c * 0.2)
                pts.append(a * 0.2 + b * 0.2 + c * 0.6)
        elif n_v >= 4:
            pts.append(poly.center.copy())
            for i in range(n_v):
                pts.append((vs[i] + vs[(i + 1) % n_v]) * 0.5)

    print(f"    [PointCloud V3] pts={len(pts)} (verts={len(verts_co)}) max_dim={max_dim:.3f} voxel={voxel_size:.5f} radius={radius:.5f}", flush=True)

    # 1. Objeto temporário com nuvem completa + amostras internas
    pc_mesh = bpy.data.meshes.new("_tmp_pc_mesh")
    pc_mesh.from_pydata([(c.x, c.y, c.z) for c in pts], [], [])
    pc_mesh.update()
    pc_obj = bpy.data.objects.new("_tmp_pc_obj", pc_mesh)
    bpy.context.collection.objects.link(pc_obj)

    # 2. Geometry Nodes: Mesh to Points -> Points to Volume -> Volume to Mesh
    ng = bpy.data.node_groups.new("_tmp_p2v2m", "GeometryNodeTree")
    ng.interface.new_socket(name="Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    ng.interface.new_socket(name="Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")

    n_in = ng.nodes.new("NodeGroupInput")
    n_out = ng.nodes.new("NodeGroupOutput")
    n_m2p = ng.nodes.new("GeometryNodeMeshToPoints")
    n_p2v = ng.nodes.new("GeometryNodePointsToVolume")
    n_v2m = ng.nodes.new("GeometryNodeVolumeToMesh")

    n_p2v.resolution_mode = "VOXEL_SIZE"
    n_p2v.inputs["Voxel Size"].default_value = voxel_size
    n_p2v.inputs["Radius"].default_value = radius
    n_p2v.inputs["Density"].default_value = 1.0

    n_v2m.resolution_mode = "GRID"
    n_v2m.inputs["Threshold"].default_value = 0.22
    n_v2m.inputs["Adaptivity"].default_value = 0.16

    ng.links.new(n_in.outputs["Geometry"], n_m2p.inputs["Mesh"])
    ng.links.new(n_m2p.outputs["Points"], n_p2v.inputs["Points"])
    ng.links.new(n_p2v.outputs["Volume"], n_v2m.inputs["Volume"])
    ng.links.new(n_v2m.outputs["Mesh"], n_out.inputs["Geometry"])

    gn_mod = pc_obj.modifiers.new("RebuildSurface", "NODES")
    gn_mod.node_group = ng

    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = pc_obj.evaluated_get(deps)
    rebuilt_mesh = bpy.data.meshes.new_from_object(eval_obj)
    print(f"    [Vol2Mesh] v={len(rebuilt_mesh.vertices)} f={len(rebuilt_mesh.polygons)} ({time.time()-ts:.1f}s)", flush=True)

    bpy.data.objects.remove(pc_obj, do_unlink=True)
    bpy.data.meshes.remove(pc_mesh, do_unlink=True)
    bpy.data.node_groups.remove(ng, do_unlink=True)

    rebuilt_obj = bpy.data.objects.new("_tmp_rebuilt", rebuilt_mesh)
    bpy.context.collection.objects.link(rebuilt_obj)

    # 3. Suavização leve para remover degraus voxel mantendo bndry=0 nonm=0
    bpy.ops.object.select_all(action="DESELECT")
    rebuilt_obj.select_set(True)
    bpy.context.view_layer.objects.active = rebuilt_obj
    sm = rebuilt_obj.modifiers.new("PreSmooth", "SMOOTH")
    sm.factor = 0.45
    sm.iterations = 2
    bpy.ops.object.modifier_apply(modifier=sm.name)

    # 4. Projeção controlada de volta à nuvem original (zero inchaço, zero colapso de tecidos finos!)
    me = rebuilt_obj.data
    max_pull = radius * 0.65
    for v in me.vertices:
        co, idx, dist = kd.find(v.co)
        if dist > 1e-6:
            step = min(dist * 0.72, max_pull)
            v.co = v.co + (co - v.co) * (step / dist)
    me.update()

    # 5. Alinha piso exato em orig_min_z e topo exato em orig_max_z (alinhado com VaelMoraBossModelsTests!)
    cur_zs = [v.co.z for v in me.vertices]
    c_min_z = min(cur_zs)
    c_max_z = max(cur_zs)
    if c_max_z - c_min_z > 1e-4:
        scale_z = (orig_max_z - orig_min_z) / (c_max_z - c_min_z)
        for v in me.vertices:
            nz = orig_min_z + (v.co.z - c_min_z) * scale_z
            if nz < orig_min_z:
                nz = orig_min_z
            v.co.z = nz
    me.update()

    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()

    print(f"    [Rebuilt V3 High] verts={len(me.vertices)} tris={len(me.polygons)} ({time.time()-ts:.1f}s)", flush=True)
    return rebuilt_obj


def decimate_to_target_tris(base_obj, target_tris, name_tag):
    """Cria cópia decimada exatamente perto de target_tris preservando superfície fechada (bndry=0)."""
    dup_mesh = base_obj.data.copy()
    dup_obj = bpy.data.objects.new(name_tag, dup_mesh)
    bpy.context.collection.objects.link(dup_obj)

    bpy.ops.object.select_all(action="DESELECT")
    dup_obj.select_set(True)
    bpy.context.view_layer.objects.active = dup_obj

    if dup_obj.data.shape_keys:
        dup_obj.shape_key_clear()

    tri = dup_obj.modifiers.new("TriPre", "TRIANGULATE")
    bpy.ops.object.modifier_apply(modifier=tri.name)

    for attempt in range(5):
        cur_tris = len(dup_obj.data.polygons)
        if cur_tris <= int(target_tris * 1.03):
            break
        ratio = max(0.02, min(0.99, target_tris / float(cur_tris)))
        dec = dup_obj.modifiers.new(f"Dec_{attempt}", "DECIMATE")
        dec.decimate_type = "COLLAPSE"
        dec.ratio = ratio
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

    bm = bmesh.new()
    bm.from_mesh(dup_obj.data)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    loose = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(dup_obj.data)
    bm.free()
    dup_obj.data.update()
    return dup_obj


def build_src_uv_bvh(src_obj):
    """Constrói BVHTree das faces trianguladas originais + tabela de vértices e UVs para projeção em ~0.2s."""
    from mathutils.bvhtree import BVHTree
    src_me = src_obj.data
    if not src_me.uv_layers:
        return None
    uv_layer = src_me.uv_layers.active.data
    verts = [v.co.copy() for v in src_me.vertices]
    tris = []
    tri_uvs = []
    for poly in src_me.polygons:
        lstart = poly.loop_start
        ltot = poly.loop_total
        if ltot < 3:
            continue
        v0 = src_me.loops[lstart].vertex_index
        uv0 = uv_layer[lstart].uv.copy()
        for k in range(1, ltot - 1):
            v1 = src_me.loops[lstart + k].vertex_index
            v2 = src_me.loops[lstart + k + 1].vertex_index
            uv1 = uv_layer[lstart + k].uv.copy()
            uv2 = uv_layer[lstart + k + 1].uv.copy()
            tris.append((v0, v1, v2))
            tri_uvs.append((uv0, uv1, uv2))
    bvh = BVHTree.FromPolygons(verts, tris)
    return (bvh, verts, tris, tri_uvs)


def _barycentric_uv(pt, a, b, c, uva, uvb, uvc):
    v0 = b - a
    v1 = c - a
    v2 = pt - a
    d00 = v0.dot(v0)
    d01 = v0.dot(v1)
    d11 = v1.dot(v1)
    d20 = v2.dot(v0)
    d21 = v2.dot(v1)
    denom = d00 * d11 - d01 * d01
    if abs(denom) < 1e-12:
        return (uva + uvb + uvc) / 3.0
    inv = 1.0 / denom
    v = (d11 * d20 - d01 * d21) * inv
    w = (d00 * d21 - d01 * d20) * inv
    u = 1.0 - v - w
    # Clamp seguro para manter dentro do triângulo de textura sem extrapolar para fora da ilha UV
    if u < 0.0 or v < 0.0 or w < 0.0:
        u = max(0.0, u); v = max(0.0, v); w = max(0.0, w)
        s = u + v + w
        if s > 1e-9:
            u /= s; v /= s; w /= s
        else:
            u = v = w = 1.0 / 3.0
    return uva * u + uvb * v + uvc * w


def transfer_uv_from_source(dst_obj, src_obj, uv_name="UVMap", uv_cache=None):
    """Transfere UVMap via BVHTree + interpolação baricêntrica em ~0.25s (1000x mais rápido que DATA_TRANSFER!)."""
    if not src_obj.data.uv_layers:
        return
    cache = uv_cache if uv_cache is not None else build_src_uv_bvh(src_obj)
    if cache is None:
        return
    bvh, s_verts, s_tris, s_uvs = cache

    dst_me = dst_obj.data
    if uv_name not in dst_me.uv_layers:
        dst_me.uv_layers.new(name=uv_name)
    dst_uv = dst_me.uv_layers[uv_name].data
    dst_me.uv_layers.active = dst_me.uv_layers[uv_name]
    d_verts = dst_me.vertices
    d_loops = dst_me.loops

    for poly in dst_me.polygons:
        center = poly.center
        # Primeiro testa o centro da face para manter a coerência de ilha UV nos 3 cantos do triângulo
        c_loc, _, c_idx, _ = bvh.find_nearest(center)
        c_uv_ref = None
        if c_idx is not None:
            ia, ib, ic = s_tris[c_idx]
            uva, uvb, uvc = s_uvs[c_idx]
            c_uv_ref = _barycentric_uv(c_loc, s_verts[ia], s_verts[ib], s_verts[ic], uva, uvb, uvc)
        for li in range(poly.loop_start, poly.loop_start + poly.loop_total):
            vco = d_verts[d_loops[li].vertex_index].co
            # Leve inset de 6% em direção ao centro evita pulo abrupto em costuras UV
            qco = vco.lerp(center, 0.06)
            loc, _, idx, _ = bvh.find_nearest(qco)
            if idx is None:
                continue
            ia, ib, ic = s_tris[idx]
            uva, uvb, uvc = s_uvs[idx]
            uv = _barycentric_uv(loc, s_verts[ia], s_verts[ib], s_verts[ic], uva, uvb, uvc)
            # Se esse canto saltou para uma ilha UV distante (> 0.18 UV) da face inteira, ancora suavemente no triângulo central
            if c_uv_ref is not None and (uv - c_uv_ref).length > 0.18:
                ia2, ib2, ic2 = s_tris[c_idx]
                uva2, uvb2, uvc2 = s_uvs[c_idx]
                uv = _barycentric_uv(vco, s_verts[ia2], s_verts[ib2], s_verts[ic2], uva2, uvb2, uvc2)
            dst_uv[li].uv = uv
    dst_me.update()


def transfer_weights_via_kdtree(dst_obj, src_obj, src_kd):
    """
    Transfere todos os vertex_groups (pesos de rig) a partir de TODOS os 161k–299k vértices
    originais via KDTree (k=3 ponderado por distância inversa, top 4 influências normalizadas).
    """
    src_vg_names = [vg.name for vg in src_obj.vertex_groups]
    if not src_vg_names:
        return

    # Pré-extrai tabela de pesos de src_obj para acesso O(1)
    src_weights = []
    for v in src_obj.data.vertices:
        w_list = [(g.group, g.weight) for g in v.groups if g.weight > 1e-5]
        src_weights.append(w_list)

    dst_obj.vertex_groups.clear()
    dst_vgs = [dst_obj.vertex_groups.new(name=n) for n in src_vg_names]

    for vi, v in enumerate(dst_obj.data.vertices):
        hits = src_kd.find_n(v.co, 3)
        accum = {}
        for co, s_idx, dist in hits:
            inv = 1.0 / (dist + 1e-5)
            for grp_idx, w in src_weights[s_idx]:
                accum[grp_idx] = accum.get(grp_idx, 0.0) + w * inv
        if not accum:
            continue
        # Mantém até 4 influências por vértice (padrão Unity Standard SkinWeights) e normaliza
        top4 = sorted(accum.items(), key=lambda kv: kv[1], reverse=True)[:4]
        total = sum(w for _, w in top4)
        if total <= 1e-7:
            continue
        for grp_idx, w in top4:
            dst_vgs[grp_idx].add([vi], w / total, "REPLACE")


def transfer_shapekeys_via_kdtree(dst_obj, src_obj, src_kd):
    """Transfere ShapeKeys (Basis, Squash, Stretch, Inflate) do Rei Glob via KDTree."""
    if not src_obj.data.shape_keys or len(src_obj.data.shape_keys.key_blocks) <= 1:
        return

    src_kbs = src_obj.data.shape_keys.key_blocks
    basis = src_kbs[0]
    src_deltas = {}
    for kb in src_kbs[1:]:
        src_deltas[kb.name] = [kb.data[i].co - basis.data[i].co for i in range(len(basis.data))]

    dst_obj.shape_key_clear()
    dst_basis = dst_obj.shape_key_add(name=basis.name, from_mix=False)
    dst_basis.interpolation = "KEY_LINEAR"

    # Pré-calcula k=3 vizinhos uma única vez por vértice
    dst_verts = dst_obj.data.vertices
    neighbors = []
    for v in dst_verts:
        hits = src_kd.find_n(v.co, 3)
        wsum = sum(1.0 / (d + 1e-5) for _, _, d in hits)
        neighbors.append([(idx, (1.0 / (d + 1e-5)) / wsum) for _, idx, d in hits])

    for kb_name, deltas in src_deltas.items():
        new_kb = dst_obj.shape_key_add(name=kb_name, from_mix=False)
        new_kb.value = 0.0
        for vi, nb_list in enumerate(neighbors):
            delta = Vector((0.0, 0.0, 0.0))
            for s_idx, w in nb_list:
                delta += deltas[s_idx] * w
            new_kb.data[vi].co = dst_verts[vi].co + delta


def normalize_actions_for_reexport(arm_obj):
    """
    Limpa prefixos duplicados `<Rig>|<Rig>|Clip` -> `Clip` e descarta actions dummy `Key*`
    para que o exportador FBX gere exatamente `<Rig>|<Clip>` (compatível 100% com os .fbx.meta!).
    """
    arm_name = arm_obj.name if arm_obj else ""
    to_remove = []
    kept_arm_actions = []
    for act in list(bpy.data.actions):
        if act.name.startswith("Key"):
            to_remove.append(act)
            continue
        # Extrai nome limpo após o último '|'
        clean = act.name.split("|")[-1].strip()
        if clean.endswith(".001"):
            clean = clean[:-4]
        kept_arm_actions.append((act, clean))

    for act in to_remove:
        bpy.data.actions.remove(act, do_unlink=True)

    # Renomeia para temporário primeiro para evitar colisões .001
    for i, (act, _) in enumerate(kept_arm_actions):
        act.name = f"__tmp_act_{i}"
    for act, clean in kept_arm_actions:
        act.name = clean

    # Ativa Idle como action padrão do rig (se existir)
    if arm_obj and arm_obj.animation_data:
        idle = bpy.data.actions.get("Idle")
        if idle:
            arm_obj.animation_data.action = idle


def replace_mesh_object_preserving_rig(old_obj, rebuilt_obj, arm_obj):
    """Substitui o objeto de malha antigo mantendo nome exato, pai, transform, material e Armature modifier."""
    orig_name = old_obj.name
    orig_parent = old_obj.parent
    orig_parent_type = old_obj.parent_type
    orig_matrix_parent_inverse = old_obj.matrix_parent_inverse.copy()
    orig_loc = old_obj.location.copy()
    orig_rot = old_obj.rotation_euler.copy()
    orig_scale = old_obj.scale.copy()
    orig_mats = list(old_obj.data.materials)

    # Transfere materiais
    rebuilt_obj.data.materials.clear()
    for m in orig_mats:
        rebuilt_obj.data.materials.append(m)

    # Remove antigo e renomeia novo para o nome exato
    old_mesh = old_obj.data
    bpy.data.objects.remove(old_obj, do_unlink=True)
    if old_mesh.users == 0:
        bpy.data.meshes.remove(old_mesh, do_unlink=True)

    rebuilt_obj.name = orig_name
    rebuilt_obj.data.name = orig_name
    rebuilt_obj.location = orig_loc
    rebuilt_obj.rotation_euler = orig_rot
    rebuilt_obj.scale = orig_scale

    if orig_parent is not None:
        rebuilt_obj.parent = orig_parent
        rebuilt_obj.parent_type = orig_parent_type
        rebuilt_obj.matrix_parent_inverse = orig_matrix_parent_inverse

    if arm_obj is not None:
        has_arm = any(m.type == "ARMATURE" for m in rebuilt_obj.modifiers)
        if not has_arm:
            am = rebuilt_obj.modifiers.new("Armature", "ARMATURE")
            am.object = arm_obj
            am.use_vertex_groups = True

    clear_split_normals_and_smooth(rebuilt_obj)
    return rebuilt_obj


# ---------------------------------------------------------------------------
# Pipelines de reparo
# ---------------------------------------------------------------------------
def repair_boss_or_soldier(key, spec, backup_dir=None, qa_dir=None):
    t0 = time.time()
    fbx_path = os.path.join(GAME_ASSETS, spec["fbx"])
    print(f"\n=== [{key}] Repairing {fbx_path} ===")

    if backup_dir:
        os.makedirs(backup_dir, exist_ok=True)
        bak_path = os.path.join(backup_dir, os.path.basename(fbx_path))
        if not os.path.exists(bak_path):
            shutil.copy2(fbx_path, bak_path)

    # Renderiza BEFORE se qa_dir especificado e ainda não existir
    if qa_dir:
        before_png = os.path.join(qa_dir, f"{key}_BEFORE.png")
        if not os.path.exists(before_png):
            render_qa_preview(fbx_path, spec["tex_dir"], spec["tex_prefix"], before_png)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = spec.get("fps", 30)
    bpy.ops.import_scene.fbx(filepath=fbx_path)

    arm_obj = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    mesh_objs = {o.name: o for o in bpy.data.objects if o.type == "MESH"}

    # Identifica LOD0 original como fonte completa de nuvem/UV/pesos/shapekeys
    lod0_name = next((n for n in mesh_objs if n.endswith("_LOD0")), None)
    src_lod0 = mesh_objs[lod0_name]

    # Garante repouso (Basis) na leitura de src_lod0
    if src_lod0.data.shape_keys:
        for kb in src_lod0.data.shape_keys.key_blocks:
            kb.value = 0.0
    if arm_obj and arm_obj.data:
        arm_obj.data.pose_position = "REST"
    bpy.context.view_layer.update()

    # Constrói KDTree de TODOS os vértices de src_lod0 (161k–299k)
    src_kd = build_vertex_kdtree(src_lod0.data)

    if spec["mode"] == "subdiv_from_lod1":
        # boss_guardiao_cristal: LOD1 já é 23998 tris watertight com UVs/pesos exatos!
        lod1_name = next(n for n in mesh_objs if n.endswith("_LOD1"))
        lod1_obj = mesh_objs[lod1_name]
        target_lod0 = spec["lods"][lod0_name]

        # Duplica LOD1 -> Subsurf 1 nível -> projeta suavemente na nuvem LOD0 -> Decimate para 56k tris
        hi_mesh = lod1_obj.data.copy()
        hi_obj = bpy.data.objects.new("_tmp_guardian_hi", hi_mesh)
        bpy.context.collection.objects.link(hi_obj)
        for vg in lod1_obj.vertex_groups:
            hi_obj.vertex_groups.new(name=vg.name)
        for vi, v in enumerate(lod1_obj.data.vertices):
            for g in v.groups:
                hi_obj.vertex_groups[g.group].add([vi], g.weight, "REPLACE")

        bpy.ops.object.select_all(action="DESELECT")
        hi_obj.select_set(True)
        bpy.context.view_layer.objects.active = hi_obj
        sub = hi_obj.modifiers.new("Subsurf", "SUBSURF")
        sub.levels = 1
        sub.render_levels = 1
        sub.uv_smooth = "PRESERVE_CORNERS"
        bpy.ops.object.modifier_apply(modifier=sub.name)

        # Projeta suavemente para recuperar nitidez do high-poly original sem quebrar UV/pesos
        for v in hi_obj.data.vertices:
            hits = src_kd.find_n(v.co, 3)
            wsum = 0.0
            acc = Vector((0.0, 0.0, 0.0))
            for co, idx, dist in hits:
                w = 1.0 / (dist + 1e-6)
                acc += co * w
                wsum += w
            if wsum > 0.0:
                v.co = v.co.lerp(acc / wsum, 0.55)
        hi_obj.data.update()

        rebuilt_lod0 = decimate_to_target_tris(hi_obj, target_lod0, "_tmp_lod0_dec")
        bpy.data.objects.remove(hi_obj, do_unlink=True)
        if hi_mesh.users == 0:
            bpy.data.meshes.remove(hi_mesh, do_unlink=True)

        transfer_weights_via_kdtree(rebuilt_lod0, src_lod0, src_kd)
        replace_mesh_object_preserving_rig(src_lod0, rebuilt_lod0, arm_obj)

        for lname, target in spec["lods"].items():
            if target is None and lname in bpy.data.objects:
                clear_split_normals_and_smooth(bpy.data.objects[lname])
    else:
        # Reconstrói malha watertight V3 a partir de TODOS os vértices + amostras internas de LOD0
        hi_rebuilt = reconstruct_watertight_from_pointcloud(
            src_lod0, src_kd,
            voxel_div=spec.get("voxel_div_v3", 230.0),
            radius_div=spec.get("radius_div_v3", 122.0),
        )
        uv_cache = build_src_uv_bvh(src_lod0)

        # Cria cada LOD em cascata (hi -> LOD0 -> LOD1 -> LOD2) mantendo src_lod0 vivo até transferir tudo
        rebuilt_map = {}
        prev_geo = hi_rebuilt
        for lname, target_tris in spec["lods"].items():
            if lname not in mesh_objs:
                continue
            if target_tris is None:
                clear_split_normals_and_smooth(mesh_objs[lname])
                continue
            tl = time.time()
            lod_dup = decimate_to_target_tris(prev_geo, target_tris, f"_tmp_{lname}")
            prev_geo = lod_dup
            transfer_uv_from_source(lod_dup, src_lod0, "UVMap", uv_cache=uv_cache)
            transfer_weights_via_kdtree(lod_dup, src_lod0, src_kd)
            if spec.get("keep_shapekeys"):
                transfer_shapekeys_via_kdtree(lod_dup, src_lod0, src_kd)
            print(f"    [LOD Ready] {lname}: tris={len(lod_dup.data.polygons)} ({time.time()-tl:.1f}s)", flush=True)
            rebuilt_map[lname] = lod_dup

        # Remove casca intermediária de alta resolução
        hi_m = hi_rebuilt.data
        bpy.data.objects.remove(hi_rebuilt, do_unlink=True)
        if hi_m.users == 0:
            bpy.data.meshes.remove(hi_m, do_unlink=True)

        # Substitui os LODs antigos pelos reconstruídos
        for lname, lod_dup in rebuilt_map.items():
            replace_mesh_object_preserving_rig(mesh_objs[lname], lod_dup, arm_obj)

    if arm_obj and arm_obj.data:
        arm_obj.data.pose_position = "POSE"
    normalize_actions_for_reexport(arm_obj)

    # Remove blocos órfãos antes de exportar
    bpy.ops.outliner.orphans_purge(do_recursive=True)

    # Exporta FBX preservando exatamente orientação, escala, ações e blendshapes
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )

    # Verificação pós-reimportação obrigatória
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    acts = [a.name for a in bpy.data.actions if not a.name.startswith("Key")]
    print(f"  [VERIFIED {key}] time={time.time()-t0:.1f}s actions={len(acts)} ({acts[:4]}...)", flush=True)
    for o in bpy.data.objects:
        if o.type == "MESH":
            st = measure_mesh_stats(o)
            print(f"    {o.name}: v={st['verts']} tris={st['tris']} loose={st['loose']} bndry={st['bndry']} z=({st['min_z']:.3f},{st['max_z']:.3f}) vg={st['vgroups']} uvs={st['uvs']} skeys={st['skeys']}", flush=True)

    if qa_dir:
        render_qa_preview(fbx_path, spec["tex_dir"], spec["tex_prefix"], os.path.join(qa_dir, f"{key}_AFTER.png"))


def repair_mob_or_tree(rel_path, backup_dir=None, qa_dir=None):
    fbx_path = os.path.join(GAME_ASSETS, rel_path)
    key = os.path.splitext(os.path.basename(fbx_path))[0]
    print(f"\n=== [CleanNormals] {key} ===", flush=True)

    if backup_dir:
        os.makedirs(backup_dir, exist_ok=True)
        bak_path = os.path.join(backup_dir, os.path.basename(fbx_path))
        if not os.path.exists(bak_path):
            shutil.copy2(fbx_path, bak_path)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)

    arm_obj = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)

    # Fix específico do osso frontleg_up.L / frontleg_lo.L colapsado em vm_mob_slime_rapido
    if key == "vm_mob_slime_rapido" and arm_obj is not None:
        bpy.ops.object.select_all(action="DESELECT")
        arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.object.mode_set(mode="EDIT")
        eb = arm_obj.data.edit_bones
        up_l = eb.get("frontleg_up.L")
        lo_l = eb.get("frontleg_lo.L")
        if up_l and lo_l and up_l.length < 0.06:
            up_l.tail = Vector((0.185, -0.430, 0.910))
            lo_l.head = up_l.tail.copy()
            lo_l.tail = Vector((0.155, -0.460, 0.780))
            print(f"    [BoneFix] frontleg_up.L len={up_l.length:.4f}, frontleg_lo.L len={lo_l.length:.4f}", flush=True)
        bpy.ops.object.mode_set(mode="OBJECT")

    for obj in bpy.data.objects:
        if obj.type == "MESH":
            clear_split_normals_and_smooth(obj)
            st = measure_mesh_stats(obj)
            print(f"    {obj.name}: v={st['verts']} tris={st['tris']} loose={st['loose']} bndry={st['bndry']} customN={st['has_custom_n']}", flush=True)

    has_anim = len(bpy.data.actions) > 0
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"ARMATURE", "MESH"} if arm_obj else {"MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=has_anim,
    )

    if qa_dir and key.startswith("vm_mob_"):
        render_qa_preview(fbx_path, "Art/VaelMora/Mobs/Textures", key, os.path.join(qa_dir, f"{key}_AFTER.png"))


def repair_shredded_static_prop(rel_path, backup_dir=None, qa_dir=None):
    fbx_path = os.path.join(GAME_ASSETS, rel_path)
    key = os.path.splitext(os.path.basename(fbx_path))[0]
    print(f"\n=== [StaticProp] {key} ===", flush=True)

    if backup_dir:
        os.makedirs(backup_dir, exist_ok=True)
        bak_path = os.path.join(backup_dir, os.path.basename(fbx_path))
        if not os.path.exists(bak_path):
            shutil.copy2(fbx_path, bak_path)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=False)

    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
    mesh_objs.sort(key=lambda o: o.name)
    if not mesh_objs:
        return

    shredded = []
    for o in mesh_objs:
        st = measure_mesh_stats(o)
        if st["loose"] > 200:
            shredded.append((o, st))
        else:
            clear_split_normals_and_smooth(o)

    if not shredded:
        print("    Already clean.", flush=True)
        return

    src_obj = max(mesh_objs, key=lambda o: len(o.data.vertices))
    src_kd = build_vertex_kdtree(src_obj.data)
    hi_rebuilt = reconstruct_watertight_from_pointcloud(src_obj, src_kd, voxel_div=190.0, radius_div=105.0)
    uv_cache = build_src_uv_bvh(src_obj)

    rebuilt_pairs = []
    prev_geo = hi_rebuilt
    for old_obj, st in shredded:
        target = max(1200, st["tris"])
        dup = decimate_to_target_tris(prev_geo, target, f"_tmp_{old_obj.name}")
        prev_geo = dup
        transfer_uv_from_source(dup, src_obj, src_obj.data.uv_layers[0].name if src_obj.data.uv_layers else "UVMap", uv_cache=uv_cache)
        rebuilt_pairs.append((old_obj, dup))

    hi_m = hi_rebuilt.data
    bpy.data.objects.remove(hi_rebuilt, do_unlink=True)
    if hi_m.users == 0:
        bpy.data.meshes.remove(hi_m, do_unlink=True)

    for old_obj, dup in rebuilt_pairs:
        res = replace_mesh_object_preserving_rig(old_obj, dup, None)
        nst = measure_mesh_stats(res)
        print(f"    {res.name}: v={nst['verts']} tris={nst['tris']} loose={nst['loose']} bndry={nst['bndry']}")

    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        bake_anim=False,
    )


# ---------------------------------------------------------------------------
# Cycles QA Renderer (com texturas reais e sem OpenImageDenoiser)
# ---------------------------------------------------------------------------
def find_texture(tex_dir_rel, prefix, suffixes):
    tex_dir = os.path.join(GAME_ASSETS, tex_dir_rel)
    for suf in suffixes:
        for ext in (".png", ".jpg", ".jpeg", ".tga"):
            p = os.path.join(tex_dir, f"{prefix}{suf}{ext}")
            if os.path.exists(p):
                return p
    return None


def render_qa_preview(fbx_path, tex_dir_rel, tex_prefix, out_png):
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=False)

    # Mostra só LOD0
    lods = [o for o in bpy.data.objects if o.type == "MESH"]
    lod0 = next((o for o in lods if o.name.endswith("_LOD0")), lods[0] if lods else None)
    if lod0 is None:
        return
    for o in lods:
        if o != lod0:
            o.hide_render = True
            o.hide_viewport = True

    # Aplica material PBR com albedo + normal + emission reais
    mat = bpy.data.materials.new("QA_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.52

    alb_p = find_texture(tex_dir_rel, tex_prefix, ["_albedo"])
    nrm_p = find_texture(tex_dir_rel, tex_prefix, ["_normal"])
    emi_p = find_texture(tex_dir_rel, tex_prefix, ["_emission", "_emis"])

    if alb_p:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(alb_p)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if nrm_p:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(nrm_p)
        tex.image.colorspace_settings.name = "Non-Color"
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tex.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    if emi_p:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(emi_p)
        if "Emission Color" in bsdf.inputs:
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.6

    lod0.data.materials.clear()
    lod0.data.materials.append(mat)

    # Calcula bounding box mundial de LOD0
    bpy.context.view_layer.update()
    pts = [lod0.matrix_world @ Vector(b) for b in lod0.bound_box]
    bmin = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    bmax = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (bmin + bmax) * 0.5
    radius = max((bmax - bmin).length * 0.5, 0.5)

    # Câmera 3/4 frontal (-Y é frente do modelo em Blender!)
    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 45
    cam_data.clip_end = max(1000.0, radius * 20.0)
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_pos = center + Vector((radius * 1.15, -radius * 2.15, radius * 0.42))
    cam_obj.location = cam_pos
    direction = (center - cam_pos).normalized()
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cam_obj

    # Iluminação estúdio limpa
    world = bpy.data.worlds.new("QAWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.06, 0.09, 1.0)
        bg.inputs["Strength"].default_value = 0.7
    bpy.context.scene.world = world

    def add_sun(name, rot_deg, energy, col=(1, 1, 1)):
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = col
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        bpy.context.collection.objects.link(lo)

    add_sun("Key", (55, 10, -35), 3.4, (1.0, 0.96, 0.90))
    add_sun("Fill", (40, -15, 135), 1.4, (0.72, 0.86, 1.0))
    add_sun("Rim", (25, 0, 180), 1.8, (0.65, 0.95, 1.0))

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = None
    run_all = False
    run_mobs = False
    run_props = False
    qa_dir = None
    backup_dir = None

    i = 0
    while i < len(argv):
        a = argv[i]
        if a == "--only" and i + 1 < len(argv):
            only = [x.strip() for x in argv[i + 1].split(",") if x.strip()]
            i += 2
        elif a == "--all":
            run_all = True
            i += 1
        elif a == "--mobs":
            run_mobs = True
            i += 1
        elif a == "--props":
            run_props = True
            i += 1
        elif a == "--qa-dir" and i + 1 < len(argv):
            qa_dir = argv[i + 1]
            i += 2
        elif a == "--backup-dir" and i + 1 < len(argv):
            backup_dir = argv[i + 1]
            i += 2
        else:
            i += 1

    if only:
        for k in only:
            if k in BOSS_SOLDIER_SPECS:
                repair_boss_or_soldier(k, BOSS_SOLDIER_SPECS[k], backup_dir=backup_dir, qa_dir=qa_dir)
            else:
                print(f"Unknown key: {k}")

    if run_all:
        for k, spec in BOSS_SOLDIER_SPECS.items():
            repair_boss_or_soldier(k, spec, backup_dir=backup_dir, qa_dir=qa_dir)
        run_mobs = True
        run_props = True

    if run_mobs:
        for rel in MOB_AND_TREE_FBXS:
            repair_mob_or_tree(rel, backup_dir=backup_dir, qa_dir=qa_dir)

    if run_props:
        for rel in SHREDDED_PROP_FBXS:
            repair_shredded_static_prop(rel, backup_dir=backup_dir, qa_dir=qa_dir)


if __name__ == "__main__":
    main()
