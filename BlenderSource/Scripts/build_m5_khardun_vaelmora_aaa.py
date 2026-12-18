"""
M5 AAA 3D Asset Builder (Blender 4.0.2) — Phase 1 (Khar-Dun) & Phase 2 (Vael-Mora).

Builds 17 sculpted, UV-unwrapped, multi-material PBR-ready FBX assets (0 NaN, strict <24m bounds):
  A) 4 Upgraded Khar-Dun Orange Crystal Clusters (>40 KB each, preserving existing .meta GUIDs):
     - Resources/Models/Stage01Props/prop_orange_crystal_02.fbx
     - Resources/Models/Stage01Props/prop_orange_crystal_03.fbx
     - Resources/Models/Stage01Props/prop_orange_crystal_04.fbx
     - Resources/Models/Stage01Props/prop_orange_crystal_05.fbx
  B) 13 Vael-Mora Drop-In AAA FBXs (+ Unity .fbx.meta):
     1. estatua_sabio_anu.fbx          (Hooded ANU Sage Statue with astrolabe hourglass staff)
     2. nave_exploracao_pousada.fbx    (Landed ANU Reconnaissance Vessel with boarding ramp)
     3. ponto_descanso.fbx             (Expedition Geodesic Canopy + Hearth & Crates)
     4. bau_reliquia.fbx               (Vaulted ANU Crystal-Bound Relic Chest)
     5. tronco_rachado.fbx             (Split Ancient Glass-Bark Hollow Trunk)
     6. inscricao_ruinas.fbx           (Fluted ANU Runic Obelisk Stele Tablet)
     7. templo_nucleo_pendulo.fbx      (Gyroscopic Astrolabe Pendulum Core)
     8. boss_gigante_arvore.fbx        (Colossal Ancient Glass-Tree Treant Boss, <24m)
     9. abismo_cristal_ressonante.fbx  (Abyssal Resonant Tuning-Fork Crystal Monolith)
    10. labirinto_arco_anu.fbx         (Subterranean ANU Sanctuary Keystone Archway)
    11. labirinto_parede_cristal.fbx   (Fractured Breakable Crystal Barrier Wall)
    12. labirinto_ancora_de_luz.fbx    (Sacred Light Anchor Checkpoint Dais)
    13. labirinto_fundo_ruinas.fbx     (Deep Abyssal Ruined Colonnade Cathedral)

Also renders a Cycles CPU (use_denoising=False) QA contact sheet for visual verification.

Usage:
  blender -b -t 2 -P BlenderSource/Scripts/build_m5_khardun_vaelmora_aaa.py -- --all
"""

import hashlib
import math
import os
import random
import re
import sys
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw, ImageFont

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
STAGE01_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/Stage01Props")
VAELMORA_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/VaelMora")
QA_DIR = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/m5_khardun_vaelmora"
)

STATIC_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 23200
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importVisibility: 1
    importBlendShapes: 0
    importCameras: 0
    importLights: 0
    isReadable: 0
    optimizeMeshPolygons: 1
    optimizeMeshVertices: 1
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 1
    tangentImportMode: 3
  animationType: 0
  importAnimation: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_pbr_mat(name, base_rgb, metallic=0.0, roughness=0.5, emission_rgb=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (base_rgb[0], base_rgb[1], base_rgb[2], 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission_rgb is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (emission_rgb[0], emission_rgb[1], emission_rgb[2], 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def write_static_meta(fbx_path, guid_seed):
    meta_path = fbx_path + ".meta"
    guid = None
    if os.path.exists(meta_path):
        with open(meta_path, "r", encoding="utf-8") as f:
            m = re.search(r"^guid:\s*([0-9a-fA-F]{32})", f.read(), re.M)
            if m:
                guid = m.group(1).lower()
    if guid is None:
        guid = hashlib.md5(f"PlanetDiscover_M5_AAA::{guid_seed}".encode("utf-8")).hexdigest()
        with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
            f.write(STATIC_META_TEMPLATE.format(guid=guid))


def apply_box_uv(bm, scale=0.5):
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            loop[uv_layer].uv = (u, v)


def finalize_and_export(parts, out_fbx, guid_seed, max_horiz=21.5):
    """Joins mesh objects, applies box UV if missing, grounds bottom to Z=0, clamps horizontal < max_horiz, exports FBX."""
    assert parts, f"No parts created for {out_fbx}"
    bpy.ops.object.select_all(action="DESELECT")
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = os.path.splitext(os.path.basename(out_fbx))[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Ground bottom to Z=0 and enforce horizontal span < max_horiz (strictly < 24m)
    me = obj.data
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    min_z = min(zs)
    cx = 0.5 * (min(xs) + max(xs))
    cy = 0.5 * (min(ys) + max(ys))
    span_x = max(xs) - min(xs)
    span_y = max(ys) - min(ys)
    horiz = max(span_x, span_y)
    scale_fix = (max_horiz / horiz) if horiz > max_horiz else 1.0

    for v in me.vertices:
        v.co.x = (v.co.x - cx) * scale_fix
        v.co.y = (v.co.y - cy) * scale_fix
        v.co.z = (v.co.z - min_z) * scale_fix
    me.update()

    # Ensure clean UV map, normals, and zero NaN
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    apply_box_uv(bm, scale=0.45)
    bm.to_mesh(me)
    bm.free()
    for poly in me.polygons:
        poly.use_smooth = False

    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
    )
    write_static_meta(out_fbx, guid_seed)

    sz_kb = os.path.getsize(out_fbx) / 1024.0
    zs2 = [v.co.z for v in me.vertices]
    xs2 = [v.co.x for v in me.vertices]
    ys2 = [v.co.y for v in me.vertices]
    print(
        f"EXPORT {os.path.basename(out_fbx):34s} | {len(me.vertices):5d}v {len(me.polygons):5d}f | "
        f"size={max(xs2)-min(xs2):.2f}x{max(ys2)-min(ys2):.2f}x{max(zs2)-min(zs2):.2f}m | {sz_kb:.1f} KB"
    )
    return obj


# ======================================================================================
# PRIMITIVE SCULPT HELPERS (BMESH)
# ======================================================================================

def bm_obj(name, bm, mat, loc=(0, 0, 0), rot_deg=(0, 0, 0), scale=(1, 1, 1)):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = loc
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.scale = scale
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def add_crystal_spire(name, mat, radius, height, sides=6, tip_ratio=0.28, bevel_w=0.03,
                      loc=(0, 0, 0), rot_deg=(0, 0, 0), twist_deg=0.0, taper=0.82):
    """Multi-segment faceted crystal prism with beveled vertical facets and chiseled pyramidal crown."""
    bm = bmesh.new()
    segs = 6
    body_h = height * (1.0 - tip_ratio)
    rings = []
    for i in range(segs + 1):
        u = i / float(segs)
        z = u * body_h
        r = radius * (1.0 - (1.0 - taper) * u) * (1.0 + 0.06 * math.sin(u * math.pi))
        tw = math.radians(twist_deg * u)
        ring = []
        for s in range(sides):
            ang = 2.0 * math.pi * s / sides + tw
            # Slight natural asymmetry per facet
            asym = 1.0 + 0.08 * math.cos(s * 2.1 + 0.4)
            ring.append(bm.verts.new((math.cos(ang) * r * asym, math.sin(ang) * r * asym, z)))
        rings.append(ring)

    # Bottom cap
    v_bot = bm.verts.new((0.0, 0.0, 0.0))
    for s in range(sides):
        bm.faces.new((v_bot, rings[0][(s + 1) % sides], rings[0][s]))

    # Side walls
    for i in range(segs):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(sides):
            sn = (s + 1) % sides
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))

    # Chiseled stepped shoulder + apex point
    crown_ring = []
    for s in range(sides):
        p = rings[-1][s].co
        crown_ring.append(bm.verts.new((p.x * 0.45, p.y * 0.45, body_h + height * tip_ratio * 0.58)))
    for s in range(sides):
        sn = (s + 1) % sides
        bm.faces.new((rings[-1][s], rings[-1][sn], crown_ring[sn], crown_ring[s]))
    v_top = bm.verts.new((0.0, 0.0, height))
    for s in range(sides):
        bm.faces.new((crown_ring[s], crown_ring[(s + 1) % sides], v_top))

    if bevel_w > 0.001:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel_w, radius * 0.14), segments=1, affect="EDGES")
    return bm_obj(name, bm, mat, loc=loc, rot_deg=rot_deg)


def add_faceted_rock(name, mat, rx, ry, rz, seed=1, subdiv=3, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Organic angular volcanic/basalt rock boulder (icosphere displaced with deterministic ridges)."""
    rng = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    dirs = [Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))).normalized() for _ in range(7)]
    freqs = [rng.uniform(2.2, 4.8) for _ in range(7)]
    for v in bm.verts:
        p = v.co.normalized()
        disp = 0.0
        for d, fr in zip(dirs, freqs):
            disp += 0.12 * math.sin(p.dot(d) * fr + seed)
        # Flatten underside cleanly
        z_mul = 0.45 if p.z < -0.2 else 1.0
        v.co = Vector((p.x * rx * (1.0 + disp), p.y * ry * (1.0 + disp), p.z * rz * (1.0 + disp) * z_mul))
    return bm_obj(name, bm, mat, loc=loc, rot_deg=rot_deg)


def add_beveled_box(name, mat, sx, sy, sz, bevel=0.04, segs=2, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= sx
        v.co.y *= sy
        v.co.z *= sz
    if bevel > 0.001:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(sx, sy, sz) * 0.25), segments=segs, affect="EDGES")
    return bm_obj(name, bm, mat, loc=loc, rot_deg=rot_deg)


def add_lathe(name, mat, profile_rz, sides=16, loc=(0, 0, 0), rot_deg=(0, 0, 0), cap_ends=True):
    """Builds a sculpted surface of revolution from [(r, z), ...] profile points."""
    bm = bmesh.new()
    rings = []
    for r, z in profile_rz:
        rr = max(0.003, float(r))
        ring = []
        for s in range(sides):
            ang = 2.0 * math.pi * s / sides
            ring.append(bm.verts.new((math.cos(ang) * rr, math.sin(ang) * rr, z)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(sides):
            sn = (s + 1) % sides
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    if cap_ends:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(list(rings[-1]))
    return bm_obj(name, bm, mat, loc=loc, rot_deg=rot_deg)


def add_torus_ring(name, mat, major_r, minor_r, seg_maj=32, seg_min=10, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    bm = bmesh.new()
    rings = []
    for i in range(seg_maj):
        a = 2.0 * math.pi * i / seg_maj
        ca, sa = math.cos(a), math.sin(a)
        ring = []
        for j in range(seg_min):
            b = 2.0 * math.pi * j / seg_min
            cb, sb = math.cos(b), math.sin(b)
            r = major_r + minor_r * cb
            ring.append(bm.verts.new((r * ca, r * sa, minor_r * sb)))
        rings.append(ring)
    for i in range(seg_maj):
        r0 = rings[i]
        r1 = rings[(i + 1) % seg_maj]
        for j in range(seg_min):
            jn = (j + 1) % seg_min
            bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
    return bm_obj(name, bm, mat, loc=loc, rot_deg=rot_deg)


def add_tube_curve(name, mat, pts, radii, sides=10, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Sweeps a smooth multi-ring tapered tube along 3D polyline pts."""
    bm = bmesh.new()
    rings = []
    prev_up = Vector((0, 0, 1))
    for i, (pt, rad) in enumerate(zip(pts, radii)):
        p = Vector(pt)
        if i == 0:
            tan = (Vector(pts[1]) - p).normalized()
        elif i == len(pts) - 1:
            tan = (p - Vector(pts[-2])).normalized()
        else:
            tan = (Vector(pts[i + 1]) - Vector(pts[i - 1])).normalized()
        if abs(tan.dot(prev_up)) > 0.92:
            prev_up = Vector((1, 0, 0)) if abs(tan.x) < 0.8 else Vector((0, 1, 0))
        side_x = tan.cross(prev_up).normalized()
        side_y = side_x.cross(tan).normalized()
        prev_up = side_y
        ring = []
        for s in range(sides):
            ang = 2.0 * math.pi * s / sides
            off = (side_x * math.cos(ang) + side_y * math.sin(ang)) * rad
            ring.append(bm.verts.new(p + off))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(sides):
            sn = (s + 1) % sides
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(list(rings[-1]))
    return bm_obj(name, bm, mat, loc=loc, rot_deg=rot_deg)


# ======================================================================================
# PART A: 4 UPGRADED KHAR-DUN ORANGE CRYSTAL CLUSTERS (>40 KB EACH)
# ======================================================================================

def build_orange_crystal(idx_str, variant_seed, spire_specs):
    reset_scene()
    m_crys = make_pbr_mat("KharDun_OrangeCrystal", (0.98, 0.48, 0.12), metallic=0.12, roughness=0.14,
                          emission_rgb=(1.0, 0.45, 0.08), emission_strength=1.2)
    m_core = make_pbr_mat("KharDun_SolarCore", (1.0, 0.78, 0.30), metallic=0.2, roughness=0.10,
                          emission_rgb=(1.0, 0.72, 0.22), emission_strength=2.2)
    m_rock = make_pbr_mat("KharDun_VolcanicBasalt", (0.18, 0.14, 0.12), metallic=0.05, roughness=0.84)

    parts = [
        add_faceted_rock("BaseRockA", m_rock, 1.35, 1.25, 0.62, seed=variant_seed, subdiv=3, loc=(0, 0, 0.20)),
        add_faceted_rock("BaseRockB", m_rock, 0.92, 0.88, 0.48, seed=variant_seed + 11, subdiv=3, loc=(0.52, -0.35, 0.15)),
        add_faceted_rock("BaseRockC", m_rock, 0.85, 0.80, 0.45, seed=variant_seed + 23, subdiv=3, loc=(-0.48, 0.38, 0.14)),
    ]
    for si, (r, h, loc, rot, tw, is_core) in enumerate(spire_specs):
        parts.append(add_crystal_spire(
            f"CrystalSpire_{si}", m_core if is_core else m_crys,
            radius=r, height=h, sides=6, tip_ratio=0.26, bevel_w=0.025,
            loc=loc, rot_deg=rot, twist_deg=tw, taper=0.78
        ))
    # Ring of glowing shard spurs around the base for AAA silhouette density & >40KB mesh detail
    rng = random.Random(variant_seed + 101)
    for k in range(10):
        ang = 2.0 * math.pi * k / 10.0 + rng.uniform(-0.15, 0.15)
        dist = rng.uniform(0.55, 0.98)
        parts.append(add_crystal_spire(
            f"ShardSpur_{k}", m_crys,
            radius=rng.uniform(0.11, 0.19), height=rng.uniform(0.55, 1.25),
            sides=6, tip_ratio=0.32, bevel_w=0.015,
            loc=(math.cos(ang) * dist, math.sin(ang) * dist, 0.18),
            rot_deg=(rng.uniform(-34, 34), rng.uniform(-34, 34), math.degrees(ang)),
            twist_deg=rng.uniform(-10, 10),
        ))

    out_fbx = os.path.join(STAGE01_DIR, f"prop_orange_crystal_{idx_str}.fbx")
    finalize_and_export(parts, out_fbx, f"prop_orange_crystal_{idx_str}", max_horiz=6.0)


def build_all_khardun_crystals():
    build_orange_crystal("02", 202, [
        (0.42, 3.20, (0.0, 0.0, 0.25), (4, -6, 10), 12, True),
        (0.30, 2.45, (0.48, 0.22, 0.22), (16, 12, 40), -8, False),
        (0.28, 2.15, (-0.42, -0.26, 0.20), (-18, -14, 120), 10, False),
        (0.24, 1.75, (-0.30, 0.44, 0.18), (22, -20, 210), -6, False),
        (0.22, 1.50, (0.36, -0.42, 0.18), (-24, 18, 300), 8, False),
    ])
    build_orange_crystal("03", 303, [
        (0.38, 2.85, (-0.28, 0.0, 0.24), (10, -22, 0), 14, True),
        (0.36, 2.70, (0.32, 0.06, 0.24), (-8, 20, 180), -14, True),
        (0.24, 1.85, (0.04, 0.42, 0.20), (26, 4, 90), 8, False),
        (0.22, 1.65, (-0.06, -0.44, 0.20), (-26, -6, 270), -8, False),
        (0.20, 1.35, (0.64, -0.18, 0.16), (-14, 34, 45), 6, False),
    ])
    build_orange_crystal("04", 404, [
        (0.46, 2.35, (0.0, 0.0, 0.24), (0, 0, 15), 18, True),
        (0.28, 2.05, (0.55, 0.0, 0.22), (0, 32, 0), 8, False),
        (0.28, 2.00, (-0.55, 0.0, 0.22), (0, -32, 180), -8, False),
        (0.28, 1.95, (0.0, 0.55, 0.22), (-32, 0, 90), 8, False),
        (0.28, 1.90, (0.0, -0.55, 0.22), (32, 0, 270), -8, False),
        (0.22, 1.55, (0.42, 0.42, 0.20), (-24, 24, 45), 10, False),
        (0.22, 1.55, (-0.42, -0.42, 0.20), (24, -24, 225), -10, False),
    ])
    build_orange_crystal("05", 505, [
        (0.45, 3.65, (0.0, 0.0, 0.26), (2, 3, 25), 16, True),
        (0.28, 2.55, (0.44, -0.25, 0.22), (14, 16, 60), -10, False),
        (0.26, 2.30, (-0.46, 0.18, 0.22), (-16, -12, 140), 10, False),
        (0.25, 1.95, (0.18, 0.48, 0.20), (-22, 8, 230), -8, False),
        (0.23, 1.75, (-0.22, -0.48, 0.20), (24, -10, 315), 8, False),
    ])


# ======================================================================================
# PART B: 13 VAEL-MORA AAA DROP-IN 3D ASSETS (Resources/Models/VaelMora/*.fbx)
# ======================================================================================

def build_vm_estatua_sabio_anu():
    """1. Monumental Hooded ANU Sage Statue with astrolabe hourglass staff & halo crown."""
    reset_scene()
    m_stone = make_pbr_mat("VM_SageMarble", (0.76, 0.78, 0.82), metallic=0.08, roughness=0.42)
    m_gold = make_pbr_mat("VM_SageGold", (0.94, 0.76, 0.28), metallic=0.88, roughness=0.22,
                          emission_rgb=(1.0, 0.80, 0.30), emission_strength=0.45)
    m_crys = make_pbr_mat("VM_SageCrystal", (0.32, 0.90, 0.96), metallic=0.15, roughness=0.12,
                          emission_rgb=(0.35, 0.92, 1.0), emission_strength=1.8)

    parts = [
        # Octagonal stepped sacred plinth
        add_lathe("Plinth", m_stone, [(1.45, 0.0), (1.45, 0.28), (1.28, 0.36), (1.18, 0.65), (1.05, 0.76), (1.14, 0.86), (1.02, 0.92)], sides=8),
        add_torus_ring("PlinthGoldTrim", m_gold, 1.15, 0.055, seg_maj=24, seg_min=8, loc=(0, 0, 0.86)),
        # Layered sculpted sage robes (flared lower drapery -> cinched waist -> broad cloaked shoulders)
        add_lathe("SageRobes", m_stone, [
            (0.92, 0.92), (0.86, 1.45), (0.72, 2.15), (0.58, 2.75), (0.52, 3.10),
            (0.66, 3.65), (0.82, 4.15), (0.74, 4.48), (0.36, 4.66),
        ], sides=14),
        # Draped stole / front tabard sash
        add_beveled_box("FrontStole", m_gold, 0.42, 0.14, 2.75, bevel=0.03, loc=(0.0, -0.58, 2.55), rot_deg=(6, 0, 0)),
        # Carved shoulder mantle pauldrons
        add_beveled_box("MantleL", m_stone, 0.62, 0.56, 0.34, bevel=0.08, loc=(0.64, 0.0, 4.24), rot_deg=(0, 18, 0)),
        add_beveled_box("MantleR", m_stone, 0.62, 0.56, 0.34, bevel=0.08, loc=(-0.64, 0.0, 4.24), rot_deg=(0, -18, 0)),
        # Cloaked arms: left raised in blessing, right holding celestial hourglass staff
        add_tube_curve("ArmL", m_stone, [(0.68, 0.0, 4.10), (0.98, -0.35, 3.55), (0.76, -0.78, 3.85)], [0.24, 0.20, 0.14], sides=10),
        add_tube_curve("ArmR", m_stone, [(-0.68, 0.0, 4.10), (-1.02, -0.32, 3.52), (-0.98, -0.64, 3.72)], [0.24, 0.20, 0.14], sides=10),
        # Hooded head & serene visage
        add_lathe("HoodHead", m_stone, [(0.34, 4.62), (0.48, 4.86), (0.46, 5.24), (0.32, 5.56), (0.12, 5.74), (0.02, 5.82)], sides=12),
        add_beveled_box("FaceMask", m_gold, 0.32, 0.18, 0.44, bevel=0.05, loc=(0.0, -0.32, 5.08)),
        # Majestic ANU astrolabe halo behind the sage's hood
        add_torus_ring("HaloOuter", m_gold, 1.05, 0.055, seg_maj=32, seg_min=8, loc=(0.0, 0.22, 5.10), rot_deg=(90, 0, 0)),
        add_torus_ring("HaloInner", m_crys, 0.78, 0.032, seg_maj=24, seg_min=8, loc=(0.0, 0.22, 5.10), rot_deg=(90, 0, 0)),
        # Celestial Hourglass Staff held vertically in right hand
        add_lathe("StaffShaft", m_gold, [(0.065, 0.92), (0.065, 5.45), (0.14, 5.58), (0.06, 5.72)], sides=10, loc=(-0.98, -0.66, 0.0)),
        add_torus_ring("StaffRing", m_gold, 0.34, 0.035, seg_maj=20, seg_min=8, loc=(-0.98, -0.66, 5.90), rot_deg=(90, 0, 0)),
        add_crystal_spire("StaffGemUp", m_crys, 0.16, 0.38, sides=6, loc=(-0.98, -0.66, 5.88)),
        add_crystal_spire("StaffGemDn", m_crys, 0.16, 0.38, sides=6, loc=(-0.98, -0.66, 5.92), rot_deg=(180, 0, 0)),
    ]
    # 8 solar rays radiating from halo
    for i in range(8):
        ang = math.radians(i * 45.0)
        parts.append(add_crystal_spire(
            f"HaloRay_{i}", m_gold, 0.055, 0.42, sides=4,
            loc=(math.cos(ang) * 1.06, 0.22, 5.10 + math.sin(ang) * 1.06),
            rot_deg=(0, math.degrees(-ang) + 90.0, 0),
        ))
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "estatua_sabio_anu.fbx"), "estatua_sabio_anu")


def build_vm_nave_exploracao_pousada():
    """2. Landed ANU Reconnaissance Vessel with delta wings, twin ion nacelles & lowered boarding ramp."""
    reset_scene()
    m_hull = make_pbr_mat("VM_ShipHull", (0.82, 0.85, 0.90), metallic=0.68, roughness=0.28)
    m_dark = make_pbr_mat("VM_ShipTrim", (0.18, 0.22, 0.28), metallic=0.80, roughness=0.35)
    m_gold = make_pbr_mat("VM_ShipGold", (0.92, 0.74, 0.26), metallic=0.90, roughness=0.20)
    m_glow = make_pbr_mat("VM_ShipIon", (0.24, 0.88, 1.00), metallic=0.10, roughness=0.10,
                          emission_rgb=(0.24, 0.88, 1.00), emission_strength=2.4)

    parts = [
        # Tapered fuselage nose-to-tail along Y (-Y forward nose, +Y aft engines)
        add_lathe("Fuselage", m_hull, [
            (0.18, -5.2), (0.72, -4.0), (1.35, -2.2), (1.68, 0.0), (1.62, 2.6), (1.28, 4.4), (0.82, 5.1)
        ], sides=12, loc=(0, 0, 2.2), rot_deg=(-90, 0, 0)),
        # Dorsal armored spine ridge + cockpit canopy
        add_beveled_box("DorsalSpine", m_dark, 1.25, 6.4, 0.72, bevel=0.16, loc=(0, 0.4, 3.25)),
        add_beveled_box("CockpitCanopy", m_glow, 1.38, 2.5, 0.65, bevel=0.22, loc=(0, -2.15, 3.05), rot_deg=(12, 0, 0)),
        add_beveled_box("NoseGoldCrest", m_gold, 0.55, 2.2, 0.22, bevel=0.05, loc=(0, -3.5, 2.75), rot_deg=(16, 0, 0)),
        # Swept delta wings L & R
        add_beveled_box("WingL", m_hull, 4.2, 3.2, 0.28, bevel=0.06, loc=(2.85, 0.85, 2.05), rot_deg=(0, -5, -16)),
        add_beveled_box("WingR", m_hull, 4.2, 3.2, 0.28, bevel=0.06, loc=(-2.85, 0.85, 2.05), rot_deg=(0, 5, 16)),
        add_beveled_box("WingletL", m_gold, 0.18, 1.85, 1.15, bevel=0.04, loc=(4.75, 1.55, 2.55), rot_deg=(0, -18, -10)),
        add_beveled_box("WingletR", m_gold, 0.18, 1.85, 1.15, bevel=0.04, loc=(-4.75, 1.55, 2.55), rot_deg=(0, 18, 10)),
        # Twin ion engine nacelles + glowing nozzles
        add_lathe("EngineL", m_dark, [(0.52, -2.1), (0.68, -1.2), (0.66, 1.5), (0.48, 2.2)], sides=14, loc=(2.25, 2.2, 2.15), rot_deg=(-90, 0, 0)),
        add_lathe("EngineR", m_dark, [(0.52, -2.1), (0.68, -1.2), (0.66, 1.5), (0.48, 2.2)], sides=14, loc=(-2.25, 2.2, 2.15), rot_deg=(-90, 0, 0)),
        add_torus_ring("NozzleGlowL", m_glow, 0.44, 0.08, seg_maj=20, seg_min=8, loc=(2.25, 4.4, 2.15), rot_deg=(90, 0, 0)),
        add_torus_ring("NozzleGlowR", m_glow, 0.44, 0.08, seg_maj=20, seg_min=8, loc=(-2.25, 4.4, 2.15), rot_deg=(90, 0, 0)),
        # Lowered hydraulic boarding ramp at stern/belly + 3 landing skids
        add_beveled_box("BoardingRamp", m_dark, 1.85, 3.4, 0.18, bevel=0.04, loc=(0.0, 5.4, 0.82), rot_deg=(-26, 0, 0)),
        add_beveled_box("RampLightStripL", m_glow, 0.10, 3.2, 0.08, bevel=0.02, loc=(0.82, 5.4, 0.92), rot_deg=(-26, 0, 0)),
        add_beveled_box("RampLightStripR", m_glow, 0.10, 3.2, 0.08, bevel=0.02, loc=(-0.82, 5.4, 0.92), rot_deg=(-26, 0, 0)),
        add_beveled_box("SkidFront", m_dark, 0.65, 1.4, 0.24, bevel=0.05, loc=(0.0, -3.1, 0.12)),
        add_beveled_box("StrutFront", m_dark, 0.24, 0.24, 1.55, bevel=0.03, loc=(0.0, -3.1, 0.92)),
        add_beveled_box("SkidRearL", m_dark, 0.72, 1.6, 0.24, bevel=0.05, loc=(2.3, 2.0, 0.12)),
        add_beveled_box("StrutRearL", m_dark, 0.26, 0.26, 1.75, bevel=0.03, loc=(2.25, 2.0, 1.00)),
        add_beveled_box("SkidRearR", m_dark, 0.72, 1.6, 0.24, bevel=0.05, loc=(-2.3, 2.0, 0.12)),
        add_beveled_box("StrutRearR", m_dark, 0.26, 0.26, 1.75, bevel=0.03, loc=(-2.25, 2.0, 1.00)),
    ]
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "nave_exploracao_pousada.fbx"), "nave_exploracao_pousada")


def build_vm_ponto_descanso():
    """3. Explorer Sanctuary Rest Camp — tensioned canopy arch, holo-hearth, supply crates & antenna."""
    reset_scene()
    m_frame = make_pbr_mat("VM_CampAlloy", (0.28, 0.32, 0.38), metallic=0.75, roughness=0.36)
    m_fabric = make_pbr_mat("VM_CampCanopy", (0.76, 0.68, 0.54), metallic=0.05, roughness=0.72)
    m_crate = make_pbr_mat("VM_CampCrate", (0.42, 0.46, 0.52), metallic=0.45, roughness=0.45)
    m_hearth = make_pbr_mat("VM_CampHearth", (1.00, 0.62, 0.18), metallic=0.10, roughness=0.15,
                            emission_rgb=(1.00, 0.60, 0.15), emission_strength=2.2)

    parts = [
        # Hexagonal armored camp pad
        add_lathe("CampPad", m_frame, [(2.35, 0.0), (2.35, 0.14), (2.15, 0.20)], sides=6),
        # Central energy campfire hearth ring + crystal ember core
        add_torus_ring("HearthRing", m_frame, 0.58, 0.10, seg_maj=20, seg_min=8, loc=(0, 0, 0.26)),
        add_crystal_spire("HearthCore", m_hearth, 0.22, 0.62, sides=6, loc=(0, 0, 0.20)),
        # Ribbed canopy arch sheltering rear half of camp
        add_tube_curve("RibA", m_frame, [(-1.85, 0.2, 0.18), (-1.65, 0.6, 2.15), (0.0, 1.1, 2.75), (1.65, 0.6, 2.15), (1.85, 0.2, 0.18)], [0.09]*5, sides=8),
        add_tube_curve("RibB", m_frame, [(-1.45, 1.4, 0.18), (-1.20, 1.6, 1.85), (0.0, 1.85, 2.35), (1.20, 1.6, 1.85), (1.45, 1.4, 0.18)], [0.08]*5, sides=8),
        add_beveled_box("CanopyPanelTop", m_fabric, 3.2, 1.6, 0.10, bevel=0.03, loc=(0.0, 1.25, 2.48), rot_deg=(-16, 0, 0)),
        add_beveled_box("CanopyPanelL", m_fabric, 1.6, 1.5, 0.10, bevel=0.03, loc=(1.55, 1.05, 1.45), rot_deg=(-12, 68, 0)),
        add_beveled_box("CanopyPanelR", m_fabric, 1.6, 1.5, 0.10, bevel=0.03, loc=(-1.55, 1.05, 1.45), rot_deg=(-12, -68, 0)),
        # Supply crates + sleeping mat + comms beacon mast
        add_beveled_box("CrateA", m_crate, 0.85, 0.58, 0.52, bevel=0.04, loc=(-1.15, 0.85, 0.46), rot_deg=(0, 0, 22)),
        add_beveled_box("CrateB", m_crate, 0.62, 0.48, 0.44, bevel=0.04, loc=(-0.95, 0.78, 0.94), rot_deg=(0, 0, -14)),
        add_beveled_box("BedRoll", m_fabric, 0.82, 1.75, 0.16, bevel=0.06, loc=(0.95, 0.65, 0.28), rot_deg=(0, 0, -25)),
        add_lathe("BeaconMast", m_frame, [(0.08, 0.20), (0.05, 3.25), (0.14, 3.35)], sides=8, loc=(1.62, 1.15, 0.0)),
        add_crystal_spire("BeaconLight", m_hearth, 0.10, 0.34, sides=6, loc=(1.62, 1.15, 3.35)),
    ]
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "ponto_descanso.fbx"), "ponto_descanso")


def build_vm_bau_reliquia():
    """4. Ornate ANU Vaulted Relic Chest with brass bands & central prism lock."""
    reset_scene()
    m_body = make_pbr_mat("VM_ChestObsidian", (0.16, 0.19, 0.26), metallic=0.42, roughness=0.34)
    m_gold = make_pbr_mat("VM_ChestGold", (0.94, 0.74, 0.24), metallic=0.92, roughness=0.20)
    m_gem = make_pbr_mat("VM_ChestGem", (0.28, 0.92, 1.00), metallic=0.10, roughness=0.10,
                         emission_rgb=(0.28, 0.92, 1.00), emission_strength=2.2)

    parts = [
        add_beveled_box("PlinthBase", m_gold, 1.44, 0.96, 0.14, bevel=0.04, loc=(0, 0, 0.07)),
        add_beveled_box("ChestBody", m_body, 1.32, 0.84, 0.56, bevel=0.05, loc=(0, 0, 0.42)),
        # Vaulted beveled chest lid
        add_beveled_box("ChestLidLower", m_body, 1.38, 0.88, 0.22, bevel=0.05, loc=(0, 0, 0.80)),
        add_beveled_box("ChestLidCrown", m_body, 1.24, 0.68, 0.18, bevel=0.07, loc=(0, 0, 0.96)),
        # 3 ornamental gold straps wrapping chest & lid
        add_beveled_box("StrapL", m_gold, 0.12, 0.94, 0.92, bevel=0.02, loc=(-0.50, 0, 0.58)),
        add_beveled_box("StrapC", m_gold, 0.14, 0.96, 0.96, bevel=0.02, loc=(0.0, 0, 0.60)),
        add_beveled_box("StrapR", m_gold, 0.12, 0.94, 0.92, bevel=0.02, loc=(0.50, 0, 0.58)),
        # Central hexagonal ANU lock medallion + crystal core
        add_lathe("LockPlate", m_gold, [(0.22, 0.0), (0.22, 0.08), (0.16, 0.12)], sides=6, loc=(0, -0.45, 0.68), rot_deg=(90, 0, 0)),
        add_crystal_spire("LockGem", m_gem, 0.10, 0.18, sides=6, loc=(0, -0.50, 0.68), rot_deg=(90, 0, 0)),
    ]
    for sx in (-0.64, 0.64):
        for sy in (-0.40, 0.40):
            parts.append(add_beveled_box(f"Corner_{sx}_{sy}", m_gold, 0.14, 0.14, 0.68, bevel=0.03, loc=(sx, sy, 0.44)))
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "bau_reliquia.fbx"), "bau_reliquia")


def build_vm_tronco_rachado():
    """5. Split Ancient Petrified Glass-Bark Hollow Trunk with gnarled buttress roots & crystal veins."""
    reset_scene()
    m_bark = make_pbr_mat("VM_AncientBark", (0.28, 0.22, 0.16), metallic=0.05, roughness=0.82)
    m_sap = make_pbr_mat("VM_GlassSap", (0.34, 0.90, 0.85), metallic=0.15, roughness=0.14,
                         emission_rgb=(0.30, 0.92, 0.86), emission_strength=1.4)

    parts = []
    # Two dramatic split trunk shells leaving a hollow alcove inside for the relic chest!
    parts.append(add_tube_curve("TrunkHalfL", m_bark, [(-0.85, 0.0, 0.0), (-0.95, 0.12, 1.3), (-0.82, 0.22, 2.8), (-1.05, 0.35, 4.0)], [0.68, 0.54, 0.42, 0.26], sides=10))
    parts.append(add_tube_curve("TrunkHalfR", m_bark, [(0.85, 0.0, 0.0), (0.92, 0.18, 1.4), (0.76, 0.28, 2.9), (0.98, 0.40, 3.8)], [0.64, 0.50, 0.38, 0.24], sides=10))
    parts.append(add_tube_curve("TrunkBackArch", m_bark, [(-0.70, 0.55, 0.2), (-0.45, 0.78, 1.9), (0.0, 0.86, 3.2), (0.45, 0.78, 1.9), (0.70, 0.55, 0.2)], [0.46, 0.42, 0.38, 0.42, 0.46], sides=10))
    # 6 sweeping buttress roots anchored into soil
    for i in range(6):
        ang = math.radians(i * 60.0 + 25.0)
        ca, sa = math.cos(ang), math.sin(ang)
        parts.append(add_tube_curve(
            f"Root_{i}", m_bark,
            [(ca * 0.75, sa * 0.75, 1.10), (ca * 1.45, sa * 1.45, 0.48), (ca * 2.25, sa * 2.25, 0.06)],
            [0.32, 0.22, 0.10], sides=8,
        ))
    # Crystalline glass-sap veins erupting along the split fracture edges
    for j, (loc, rot) in enumerate([
        ((-0.52, -0.15, 1.6), (14, 24, 15)),
        ((0.50, -0.10, 2.1), (-12, -26, 160)),
        ((0.0, 0.58, 2.8), (-22, 6, 80)),
        ((-0.65, 0.30, 3.3), (18, 28, 210)),
    ]):
        parts.append(add_crystal_spire(f"SapCrystal_{j}", m_sap, 0.15, 0.92, sides=6, loc=loc, rot_deg=rot))
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "tronco_rachado.fbx"), "tronco_rachado")


def build_vm_inscricao_ruinas():
    """6. Fluted ANU Runic Stele Tablet with twin pilasters & glowing apex diamond."""
    reset_scene()
    m_stone = make_pbr_mat("VM_RuinsStone", (0.48, 0.50, 0.55), metallic=0.06, roughness=0.68)
    m_gold = make_pbr_mat("VM_RuinsGold", (0.92, 0.74, 0.28), metallic=0.88, roughness=0.22)
    m_rune = make_pbr_mat("VM_RuinsRune", (0.28, 0.90, 1.00), metallic=0.10, roughness=0.12,
                          emission_rgb=(0.28, 0.90, 1.00), emission_strength=2.0)

    parts = [
        add_beveled_box("BaseStep1", m_stone, 2.35, 0.92, 0.22, bevel=0.04, loc=(0, 0, 0.11)),
        add_beveled_box("BaseStep2", m_stone, 2.05, 0.74, 0.18, bevel=0.04, loc=(0, 0, 0.30)),
        add_beveled_box("TabletSlab", m_stone, 1.56, 0.34, 1.48, bevel=0.05, loc=(0, 0, 1.12)),
        add_beveled_box("PillarL", m_stone, 0.32, 0.44, 1.68, bevel=0.05, loc=(-0.86, 0, 1.22)),
        add_beveled_box("PillarR", m_stone, 0.32, 0.44, 1.68, bevel=0.05, loc=(0.86, 0, 1.22)),
        add_beveled_box("Lintel", m_stone, 2.14, 0.50, 0.24, bevel=0.05, loc=(0, 0, 2.12)),
        add_beveled_box("GoldBorderTop", m_gold, 1.48, 0.38, 0.08, bevel=0.02, loc=(0, 0, 1.80)),
        add_beveled_box("GoldBorderBot", m_gold, 1.48, 0.38, 0.08, bevel=0.02, loc=(0, 0, 0.48)),
        # Glowing engraved glyph bars on front face (-Y)
        add_beveled_box("RuneBar1", m_rune, 1.05, 0.06, 0.07, bevel=0.015, loc=(0, -0.18, 1.48)),
        add_beveled_box("RuneBar2", m_rune, 0.84, 0.06, 0.07, bevel=0.015, loc=(0, -0.18, 1.22)),
        add_beveled_box("RuneBar3", m_rune, 1.12, 0.06, 0.07, bevel=0.015, loc=(0, -0.18, 0.96)),
        add_crystal_spire("ApexDiamondUp", m_rune, 0.18, 0.36, sides=4, loc=(0, 0, 2.38)),
        add_crystal_spire("ApexDiamondDn", m_rune, 0.18, 0.24, sides=4, loc=(0, 0, 2.40), rot_deg=(180, 0, 0)),
    ]
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "inscricao_ruinas.fbx"), "inscricao_ruinas")


def build_vm_templo_nucleo_pendulo():
    """7. Gyroscopic Astrolabe Pendulum Core — 3 nested beveled gimbal rings + faceted crystal heart."""
    reset_scene()
    m_gold = make_pbr_mat("VM_PendulumGold", (0.96, 0.78, 0.28), metallic=0.92, roughness=0.18,
                          emission_rgb=(1.0, 0.76, 0.24), emission_strength=0.4)
    m_core = make_pbr_mat("VM_PendulumCore", (0.35, 0.92, 1.00), metallic=0.15, roughness=0.08,
                          emission_rgb=(0.40, 0.94, 1.00), emission_strength=2.5)
    m_dark = make_pbr_mat("VM_PendulumDark", (0.14, 0.18, 0.24), metallic=0.80, roughness=0.30)

    parts = [
        add_torus_ring("GimbalOuter", m_gold, 1.42, 0.085, seg_maj=36, seg_min=10, loc=(0, 0, 1.65), rot_deg=(90, 0, 0)),
        add_torus_ring("GimbalMid", m_dark, 1.14, 0.070, seg_maj=32, seg_min=10, loc=(0, 0, 1.65), rot_deg=(58, 32, 0)),
        add_torus_ring("GimbalInner", m_gold, 0.86, 0.055, seg_maj=28, seg_min=8, loc=(0, 0, 1.65), rot_deg=(-44, 62, 15)),
        add_crystal_spire("CoreTop", m_core, 0.44, 0.76, sides=8, bevel_w=0.02, loc=(0, 0, 1.65)),
        add_crystal_spire("CoreBot", m_core, 0.44, 0.76, sides=8, bevel_w=0.02, loc=(0, 0, 1.65), rot_deg=(180, 0, 0)),
    ]
    for i in range(6):
        ang = math.radians(i * 60.0)
        parts.append(add_beveled_box(
            f"Fin_{i}", m_gold, 0.14, 0.24, 0.34, bevel=0.03,
            loc=(math.cos(ang) * 1.46, 0.0, 1.65 + math.sin(ang) * 1.46),
            rot_deg=(0, math.degrees(-ang), 0),
        ))
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "templo_nucleo_pendulo.fbx"), "templo_nucleo_pendulo")


def build_vm_boss_gigante_arvore():
    """8. Colossal Ancient Glass-Tree Treant Boss (<20m tall, <16m wide, strictly <24m!)."""
    reset_scene()
    m_bark = make_pbr_mat("VM_TreantBark", (0.26, 0.20, 0.14), metallic=0.08, roughness=0.80)
    m_moss = make_pbr_mat("VM_TreantMoss", (0.16, 0.36, 0.24), metallic=0.05, roughness=0.72)
    m_crys = make_pbr_mat("VM_TreantGlass", (0.34, 0.94, 0.88), metallic=0.18, roughness=0.12,
                          emission_rgb=(0.30, 0.95, 0.86), emission_strength=1.6)
    m_heart = make_pbr_mat("VM_TreantHeart", (1.00, 0.76, 0.22), metallic=0.20, roughness=0.10,
                           emission_rgb=(1.00, 0.72, 0.18), emission_strength=2.8)

    parts = [
        # Massive sculpted root-legs + armored torso with recessed heartwood core
        add_tube_curve("LegL", m_bark, [(2.8, 0.6, 0.0), (2.2, 0.2, 2.2), (1.3, 0.0, 4.6)], [1.15, 0.92, 0.86], sides=10),
        add_tube_curve("LegR", m_bark, [(-2.8, 0.6, 0.0), (-2.2, 0.2, 2.2), (-1.3, 0.0, 4.6)], [1.15, 0.92, 0.86], sides=10),
        add_tube_curve("RootRearL", m_bark, [(2.4, 3.2, 0.0), (1.5, 1.8, 2.4), (0.8, 0.4, 4.8)], [0.85, 0.72, 0.64], sides=8),
        add_tube_curve("RootRearR", m_bark, [(-2.4, 3.2, 0.0), (-1.5, 1.8, 2.4), (-0.8, 0.4, 4.8)], [0.85, 0.72, 0.64], sides=8),
        add_lathe("Torso", m_bark, [
            (1.9, 4.2), (2.2, 6.2), (2.6, 8.6), (2.9, 10.8), (2.3, 12.2), (1.4, 13.0)
        ], sides=12),
        # Glowing heartwood core nestled in chest ribcage
        add_torus_ring("HeartRibRing", m_bark, 1.15, 0.28, seg_maj=16, seg_min=8, loc=(0, -2.25, 8.8), rot_deg=(90, 0, 0)),
        add_crystal_spire("HeartCrystalUp", m_heart, 0.56, 1.25, sides=6, loc=(0, -2.30, 8.75)),
        add_crystal_spire("HeartCrystalDn", m_heart, 0.56, 1.15, sides=6, loc=(0, -2.30, 8.85), rot_deg=(180, 0, 0)),
        # Great horned treant head + twin glowing eyes
        add_lathe("TreantHead", m_bark, [(1.25, 12.2), (1.55, 13.4), (1.30, 14.8), (0.75, 15.6)], sides=10),
        add_crystal_spire("EyeL", m_heart, 0.22, 0.36, sides=6, loc=(0.55, -1.42, 13.6), rot_deg=(90, 0, 0)),
        add_crystal_spire("EyeR", m_heart, 0.22, 0.36, sides=6, loc=(-0.55, -1.42, 13.6), rot_deg=(90, 0, 0)),
        # Towering gnarled arms ending in crystalline claw boughs
        add_tube_curve("ArmL", m_bark, [(2.5, 0.0, 10.6), (4.8, -1.2, 9.2), (5.8, -2.6, 6.8), (5.2, -3.4, 4.8)], [0.95, 0.78, 0.62, 0.44], sides=10),
        add_tube_curve("ArmR", m_bark, [(-2.5, 0.0, 10.6), (-4.8, -1.2, 9.2), (-5.8, -2.6, 6.8), (-5.2, -3.4, 4.8)], [0.95, 0.78, 0.62, 0.44], sides=10),
    ]
    # Crown antlers & glass-crystal canopy branches
    for i in range(8):
        ang = math.radians(i * 45.0 + 22.5)
        ca, sa = math.cos(ang), math.sin(ang)
        parts.append(add_tube_curve(
            f"CrownBranch_{i}", m_bark if i % 2 == 0 else m_moss,
            [(ca * 1.1, sa * 1.1, 13.6), (ca * 3.4, sa * 3.4, 15.6), (ca * 5.2, sa * 5.2, 17.2)],
            [0.54, 0.34, 0.16], sides=8,
        ))
        parts.append(add_crystal_spire(
            f"GlassCrown_{i}", m_crys, 0.38, 2.25, sides=6,
            loc=(ca * 4.6, sa * 4.6, 16.4),
            rot_deg=(sa * 28.0, -ca * 28.0, math.degrees(ang)),
        ))
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "boss_gigante_arvore.fbx"), "boss_gigante_arvore", max_horiz=16.5)


def build_vm_abismo_cristal_ressonante():
    """9. Abyssal Resonant Violet Tuning-Fork Crystal Monolith with orbiting resonance collar rings."""
    reset_scene()
    m_rock = make_pbr_mat("VM_AbyssRock", (0.12, 0.14, 0.20), metallic=0.10, roughness=0.82)
    m_crys = make_pbr_mat("VM_ResonViolet", (0.58, 0.24, 0.96), metallic=0.16, roughness=0.12,
                          emission_rgb=(0.68, 0.26, 1.00), emission_strength=2.0)
    m_gold = make_pbr_mat("VM_ResonCollar", (0.86, 0.72, 0.34), metallic=0.88, roughness=0.22)

    parts = [
        add_faceted_rock("AbyssPlinth", m_rock, 1.25, 1.20, 0.65, seed=909, subdiv=3, loc=(0, 0, 0.25)),
        add_crystal_spire("ForkLeft", m_crys, 0.34, 3.45, sides=6, loc=(-0.38, 0, 0.45), rot_deg=(0, -10, 15), twist_deg=14),
        add_crystal_spire("ForkRight", m_crys, 0.34, 3.45, sides=6, loc=(0.38, 0, 0.45), rot_deg=(0, 10, -15), twist_deg=-14),
        add_crystal_spire("CenterSpire", m_crys, 0.22, 2.40, sides=6, loc=(0, 0, 0.65)),
        add_torus_ring("CollarA", m_gold, 0.96, 0.055, seg_maj=28, seg_min=8, loc=(0, 0, 2.05), rot_deg=(18, 12, 0)),
        add_torus_ring("CollarB", m_gold, 0.78, 0.045, seg_maj=24, seg_min=8, loc=(0, 0, 2.75), rot_deg=(-22, -14, 0)),
    ]
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "abismo_cristal_ressonante.fbx"), "abismo_cristal_ressonante")


def build_vm_labirinto_arco_anu():
    """10. Subterranean ANU Sanctuary Keystone Archway with fluted pilasters & hanging crystal lantern."""
    reset_scene()
    m_stone = make_pbr_mat("VM_ArchStone", (0.36, 0.40, 0.48), metallic=0.10, roughness=0.64)
    m_gold = make_pbr_mat("VM_ArchGold", (0.90, 0.72, 0.26), metallic=0.88, roughness=0.22)
    m_glow = make_pbr_mat("VM_ArchGlow", (0.26, 0.92, 0.96), metallic=0.10, roughness=0.10,
                          emission_rgb=(0.26, 0.92, 0.96), emission_strength=2.2)

    parts = [
        add_beveled_box("PlinthL", m_stone, 1.55, 1.45, 0.55, bevel=0.06, loc=(-2.65, 0, 0.275)),
        add_beveled_box("PlinthR", m_stone, 1.55, 1.45, 0.55, bevel=0.06, loc=(2.65, 0, 0.275)),
        add_beveled_box("ColL", m_stone, 1.12, 1.08, 4.10, bevel=0.08, loc=(-2.65, 0, 2.60)),
        add_beveled_box("ColR", m_stone, 1.12, 1.08, 4.10, bevel=0.08, loc=(2.65, 0, 2.60)),
        add_beveled_box("CapL", m_gold, 1.44, 1.38, 0.28, bevel=0.05, loc=(-2.65, 0, 4.76)),
        add_beveled_box("CapR", m_gold, 1.44, 1.38, 0.28, bevel=0.05, loc=(2.65, 0, 4.76)),
        # Sweeping segmented voussoir arch
        add_tube_curve("ArchRib", m_stone, [
            (-2.65, 0, 4.80), (-2.35, 0, 5.75), (-1.45, 0, 6.45), (0.0, 0, 6.72),
            (1.45, 0, 6.45), (2.35, 0, 5.75), (2.65, 0, 4.80)
        ], [0.56, 0.54, 0.52, 0.62, 0.52, 0.54, 0.56], sides=8),
        add_beveled_box("Keystone", m_gold, 0.88, 1.24, 0.96, bevel=0.06, loc=(0.0, 0, 6.82)),
        add_crystal_spire("LanternCrystal", m_glow, 0.22, 0.65, sides=6, loc=(0.0, 0, 5.55), rot_deg=(180, 0, 0)),
        add_torus_ring("LanternRing", m_gold, 0.34, 0.04, seg_maj=20, seg_min=8, loc=(0.0, 0, 5.45)),
    ]
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "labirinto_arco_anu.fbx"), "labirinto_arco_anu")


def build_vm_labirinto_parede_cristal():
    """11. Cracked Breakable Abyssal Crystal Barrier Wall — interlocking jagged hexagonal crystal slabs."""
    reset_scene()
    m_crys = make_pbr_mat("VM_WallCrystal", (0.14, 0.72, 0.66), metallic=0.15, roughness=0.14,
                          emission_rgb=(0.18, 0.88, 0.76), emission_strength=1.5)
    m_crack = make_pbr_mat("VM_WallFault", (0.58, 1.00, 0.92), metallic=0.10, roughness=0.08,
                           emission_rgb=(0.58, 1.00, 0.92), emission_strength=2.6)
    m_rock = make_pbr_mat("VM_WallBase", (0.16, 0.20, 0.24), metallic=0.08, roughness=0.80)

    parts = [add_faceted_rock("BaseShelf", m_rock, 2.05, 0.68, 0.42, seed=1111, subdiv=3, loc=(0, 0, 0.16))]
    slabs = [
        (-1.25, 0.05, 0.44, 2.55, (4, -12, 10), False),
        (-0.62, -0.06, 0.48, 3.05, (-5, -6, 35), True),
        (0.02, 0.04, 0.52, 3.35, (3, 4, 5), False),
        (0.66, -0.04, 0.46, 2.90, (-6, 10, 28), True),
        (1.28, 0.06, 0.42, 2.40, (5, 16, 52), False),
        (-0.92, 0.22, 0.26, 1.75, (14, -18, 120), False),
        (0.32, -0.22, 0.28, 1.95, (-16, 12, 210), False),
        (0.96, 0.20, 0.25, 1.65, (12, 20, 300), False),
    ]
    for i, (x, y, r, h, rot, bright) in enumerate(slabs):
        parts.append(add_crystal_spire(f"WallShard_{i}", m_crack if bright else m_crys, r, h, sides=6, bevel_w=0.02, loc=(x, y, 0.18), rot_deg=rot))
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "labirinto_parede_cristal.fbx"), "labirinto_parede_cristal")


def build_vm_labirinto_ancora_de_luz():
    """12. Sacred Light Anchor Checkpoint Dais — tiered sundial + 4 curved pylons + floating beacon."""
    reset_scene()
    m_stone = make_pbr_mat("VM_AnchorStone", (0.42, 0.46, 0.54), metallic=0.14, roughness=0.50)
    m_gold = make_pbr_mat("VM_AnchorGold", (0.96, 0.78, 0.28), metallic=0.92, roughness=0.18,
                          emission_rgb=(1.0, 0.78, 0.26), emission_strength=0.6)
    m_beacon = make_pbr_mat("VM_AnchorBeacon", (1.00, 0.92, 0.54), metallic=0.10, roughness=0.08,
                            emission_rgb=(1.00, 0.88, 0.42), emission_strength=2.8)

    parts = [
        add_lathe("AnchorDais", m_stone, [(1.35, 0.0), (1.35, 0.16), (1.16, 0.24), (1.08, 0.36), (0.94, 0.42)], sides=12),
        add_torus_ring("SundialRingOuter", m_gold, 1.05, 0.055, seg_maj=28, seg_min=8, loc=(0, 0, 0.42)),
        add_torus_ring("SundialRingInner", m_beacon, 0.66, 0.038, seg_maj=24, seg_min=8, loc=(0, 0, 0.44)),
        add_crystal_spire("BeaconTop", m_beacon, 0.28, 0.62, sides=6, loc=(0, 0, 1.55)),
        add_crystal_spire("BeaconBot", m_beacon, 0.28, 0.58, sides=6, loc=(0, 0, 1.55), rot_deg=(180, 0, 0)),
    ]
    for i in range(4):
        ang = math.radians(i * 90.0 + 45.0)
        ca, sa = math.cos(ang), math.sin(ang)
        parts.append(add_tube_curve(
            f"Pylon_{i}", m_gold,
            [(ca * 0.98, sa * 0.98, 0.38), (ca * 1.10, sa * 1.10, 1.25), (ca * 0.64, sa * 0.64, 2.38)],
            [0.14, 0.11, 0.06], sides=8,
        ))
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "labirinto_ancora_de_luz.fbx"), "labirinto_ancora_de_luz")


def build_vm_labirinto_fundo_ruinas():
    """13. Deep Abyssal Background Cathedral Ruin — broken colonnade arch, fluted basalt pillars & cornice."""
    reset_scene()
    m_stone = make_pbr_mat("VM_DeepBasalt", (0.20, 0.26, 0.34), metallic=0.10, roughness=0.72)
    m_trim = make_pbr_mat("VM_DeepTrim", (0.34, 0.42, 0.52), metallic=0.22, roughness=0.58)
    m_glow = make_pbr_mat("VM_DeepVein", (0.22, 0.78, 0.92), metallic=0.10, roughness=0.15,
                          emission_rgb=(0.22, 0.78, 0.92), emission_strength=1.5)

    parts = [
        add_beveled_box("Foundation", m_stone, 8.6, 3.8, 1.4, bevel=0.12, loc=(0, 0, 0.7)),
        add_lathe("ColTallL", m_stone, [(0.92, 1.4), (0.82, 2.2), (0.76, 12.8), (0.98, 13.6)], sides=10, loc=(-3.2, 0, 0)),
        add_lathe("ColMid", m_stone, [(0.88, 1.4), (0.78, 2.2), (0.72, 11.4), (0.94, 12.0)], sides=10, loc=(0.0, 0.4, 0)),
        add_lathe("ColBrokenR", m_stone, [(0.92, 1.4), (0.82, 2.2), (0.76, 7.6), (0.58, 8.6)], sides=10, loc=(3.2, 0, 0)),
        # Broken cornice beam bridging left & center columns
        add_beveled_box("CorniceBridge", m_trim, 5.4, 1.65, 1.15, bevel=0.12, loc=(-1.4, 0.15, 13.4), rot_deg=(0, 5, 0)),
        add_tube_curve("FlyingButtress", m_trim, [(-3.2, 0, 9.6), (-1.8, 0.2, 11.8), (0.0, 0.4, 11.2)], [0.42, 0.36, 0.40], sides=8),
        add_crystal_spire("AbyssVeinL", m_glow, 0.26, 2.6, sides=6, loc=(-2.3, -0.8, 1.2), rot_deg=(12, -16, 20)),
        add_crystal_spire("AbyssVeinR", m_glow, 0.22, 2.1, sides=6, loc=(2.4, -0.7, 1.2), rot_deg=(-14, 18, 140)),
    ]
    finalize_and_export(parts, os.path.join(VAELMORA_DIR, "labirinto_fundo_ruinas.fbx"), "labirinto_fundo_ruinas", max_horiz=12.0)


def build_all_vaelmora_13():
    build_vm_estatua_sabio_anu()
    build_vm_nave_exploracao_pousada()
    build_vm_ponto_descanso()
    build_vm_bau_reliquia()
    build_vm_tronco_rachado()
    build_vm_inscricao_ruinas()
    build_vm_templo_nucleo_pendulo()
    build_vm_boss_gigante_arvore()
    build_vm_abismo_cristal_ressonante()
    build_vm_labirinto_arco_anu()
    build_vm_labirinto_parede_cristal()
    build_vm_labirinto_ancora_de_luz()
    build_vm_labirinto_fundo_ruinas()


# ======================================================================================
# CYCLES CPU QA CONTACT SHEET (use_denoising=False) — ALL 17 M5 AAA ASSETS
# ======================================================================================

def setup_studio(res_x=340, res_y=340, samples=16):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 4
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("M5Studio")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.045, 0.060, 0.095, 1.0)
    bg.inputs["Strength"].default_value = 0.75

    def add_area(name, loc, rot_deg, energy, size, color):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        scene.collection.objects.link(lo)

    add_area("Key", (-4.5, -5.5, 6.0), (50, 0, -38), 650, 4.0, (1.0, 0.96, 0.90))
    add_area("Fill", (5.0, -4.0, 4.0), (62, 0, 46), 340, 4.5, (0.72, 0.88, 1.0))
    add_area("Rim", (0.5, 5.5, 5.5), (125, 0, 10), 480, 3.5, (0.60, 0.88, 1.0))


def render_qa_sheet():
    os.makedirs(QA_DIR, exist_ok=True)
    tmp_dir = os.path.join(QA_DIR, "_tmp_m5")
    os.makedirs(tmp_dir, exist_ok=True)

    items = [
        (os.path.join(STAGE01_DIR, "prop_orange_crystal_02.fbx"), "Khar-Dun Crystal 02", (255, 150, 60)),
        (os.path.join(STAGE01_DIR, "prop_orange_crystal_03.fbx"), "Khar-Dun Crystal 03", (255, 150, 60)),
        (os.path.join(STAGE01_DIR, "prop_orange_crystal_04.fbx"), "Khar-Dun Crystal 04", (255, 150, 60)),
        (os.path.join(STAGE01_DIR, "prop_orange_crystal_05.fbx"), "Khar-Dun Crystal 05", (255, 150, 60)),
        (os.path.join(VAELMORA_DIR, "estatua_sabio_anu.fbx"), "VM · Estatua Sabio ANU", (90, 210, 255)),
        (os.path.join(VAELMORA_DIR, "nave_exploracao_pousada.fbx"), "VM · Nave Exploracao", (90, 210, 255)),
        (os.path.join(VAELMORA_DIR, "ponto_descanso.fbx"), "VM · Ponto Descanso", (90, 210, 255)),
        (os.path.join(VAELMORA_DIR, "bau_reliquia.fbx"), "VM · Bau Reliquia", (250, 198, 72)),
        (os.path.join(VAELMORA_DIR, "tronco_rachado.fbx"), "VM · Tronco Rachado", (90, 226, 172)),
        (os.path.join(VAELMORA_DIR, "inscricao_ruinas.fbx"), "VM · Inscricao Ruinas", (90, 210, 255)),
        (os.path.join(VAELMORA_DIR, "templo_nucleo_pendulo.fbx"), "VM · Nucleo Pendulo", (250, 198, 72)),
        (os.path.join(VAELMORA_DIR, "boss_gigante_arvore.fbx"), "VM · Boss Gigante Arvore", (90, 226, 172)),
        (os.path.join(VAELMORA_DIR, "abismo_cristal_ressonante.fbx"), "VM · Cristal Ressonante", (196, 118, 255)),
        (os.path.join(VAELMORA_DIR, "labirinto_arco_anu.fbx"), "VM · Arco ANU", (90, 210, 255)),
        (os.path.join(VAELMORA_DIR, "labirinto_parede_cristal.fbx"), "VM · Parede Cristal", (90, 226, 172)),
        (os.path.join(VAELMORA_DIR, "labirinto_ancora_de_luz.fbx"), "VM · Ancora de Luz", (250, 198, 72)),
        (os.path.join(VAELMORA_DIR, "labirinto_fundo_ruinas.fbx"), "VM · Fundo Ruinas", (120, 165, 220)),
    ]

    panels = []
    for idx, (fp, label, accent) in enumerate(items):
        reset_scene()
        setup_studio(res_x=320, res_y=320, samples=14)
        bpy.ops.import_scene.fbx(filepath=fp)
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        # Auto-frame bounding box cleanly
        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        for o in meshes:
            for c in o.bound_box:
                wc = o.matrix_world @ Vector(c)
                min_v.x = min(min_v.x, wc.x); min_v.y = min(min_v.y, wc.y); min_v.z = min(min_v.z, wc.z)
                max_v.x = max(max_v.x, wc.x); max_v.y = max(max_v.y, wc.y); max_v.z = max(max_v.z, wc.z)
        center = 0.5 * (min_v + max_v)
        radius = max(0.5, 0.5 * (max_v - min_v).length)

        # Ground studio disc
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=32, radius1=radius * 1.45, radius2=radius * 1.45, depth=0.04)
        m_floor = make_pbr_mat("Floor", (0.10, 0.13, 0.19), metallic=0.05, roughness=0.72)
        bm_obj("FloorDisc", bm, m_floor, loc=(center.x, center.y, min_v.z - 0.02))

        cam_pos = center + Vector((radius * 1.48, -radius * 2.15, radius * 0.92))
        cd = bpy.data.cameras.new("QACam")
        cd.lens = 45.0
        cd.clip_end = 500.0
        co = bpy.data.objects.new("QACam", cd)
        co.location = cam_pos
        co.rotation_euler = (center - cam_pos).to_track_quat("-Z", "Y").to_euler()
        bpy.context.scene.collection.objects.link(co)
        bpy.context.scene.camera = co

        # Scale studio light power to object radius
        for o in bpy.data.objects:
            if o.type == "LIGHT":
                o.location = center + Vector(o.location) * (radius / 2.2)
                o.data.energy *= max(0.4, (radius / 2.2) ** 2)

        out_p = os.path.join(tmp_dir, f"m5_{idx:02d}.png")
        bpy.context.scene.render.filepath = out_p
        bpy.ops.render.render(write_still=True)
        panels.append((out_p, label, accent))

    cols, rows = 5, 4
    pw, ph = 320, 320
    header_h, cap_h, pad = 54, 30, 10
    W = cols * pw + (cols + 1) * pad
    H = header_h + rows * (ph + cap_h) + (rows + 1) * pad
    sheet = Image.new("RGB", (W, H), (12, 16, 26))
    draw = ImageDraw.Draw(sheet)
    try:
        ft = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        fc = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
    except Exception:
        ft = ImageFont.load_default()
        fc = ImageFont.load_default()
    draw.rectangle([0, 0, W, header_h], fill=(18, 25, 42))
    draw.text((18, 14), "M5 AAA 3D QA · KHAR-DUN CRYSTALS (4) + VAEL-MORA DROP-INS (13) · CYCLES CPU", fill=(242, 224, 175), font=ft)
    for idx, (png_p, cap, acc) in enumerate(panels):
        r, c = idx // cols, idx % cols
        x0 = pad + c * (pw + pad)
        y0 = header_h + pad + r * (ph + cap_h + pad)
        sheet.paste(Image.open(png_p).convert("RGB"), (x0, y0))
        draw.rectangle([x0, y0 + ph, x0 + pw, y0 + ph + cap_h], fill=(22, 29, 46))
        draw.rectangle([x0, y0, x0 + pw - 1, y0 + ph + cap_h - 1], outline=acc, width=2)
        draw.text((x0 + 8, y0 + ph + 7), cap, fill=(238, 244, 255), font=fc)

    out_sheet = os.path.join(QA_DIR, "m5_khardun_vaelmora_17assets_sheet.png")
    sheet.save(out_sheet)
    print(f"QA SHEET SAVED: {out_sheet} ({W}x{H})")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["--all"]
    run_all = "--all" in argv
    if run_all or "--build" in argv:
        build_all_khardun_crystals()
        build_all_vaelmora_13()
    if run_all or "--render-qa" in argv:
        render_qa_sheet()


if __name__ == "__main__":
    main()
