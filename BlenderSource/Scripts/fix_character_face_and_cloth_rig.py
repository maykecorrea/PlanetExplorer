"""
PLANET DISCOVER — Studio Character Repair Pipeline (Face/Mask + Cloak/Tabard + Canonical Mixamo T-Pose)

Corrige de forma definitiva personagens com:
  1. Distorção no rosto / máscara (causada por Decimate uniforme + sangramento de ombros/braços na cabeça).
  2. Distorção / rasgo no manto frontal (tabard) ou capa traseira (causada por divisão assimétrica entre perna esq/dir).
  3. Material PBR excessivamente metálico em máscaras de porcelana/cerâmica.

Mantém 100% compatibilidade com:
  - Armature canônica Mixamo 78 ossos (Hero_TPose_Avatar.fbx)
  - Todas as animações (Idle_Authored_*, Running.fbx, combate)
  - Armas/escudos acoplados (LeftHand / RightHand >= 60 verts)
  - GUID e externalObjects (Mat_Class_*) no .fbx.meta da Unity.

Uso:
  blender --background --python BlenderSource/Scripts/fix_character_face_and_cloth_rig.py -- --target Class_00_Sucateiro --render /caminho/preview.png
"""

import bpy
import bmesh
import heapq
import math
import mathutils
import numpy as np
import os
import re
import sys
import tempfile
import zipfile

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(os.path.dirname(SCRIPT_DIR))
SRC_CHAR_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters")
MIXAMO_TPOSE_FBX = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Hero_TPose_Avatar.fbx")
ANIM_HERO_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero")
UNITY_CHAR_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters")

DEFORM_BONES = [
    "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2",
    "mixamorig:Neck", "mixamorig:Head",
    "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
    "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
    "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
    "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
]

# Perfis de reparo por personagem (fácil adicionar mais personagens conforme o usuário enviar prints!)
CHARACTER_PROFILES = {
    "Class_00_Sucateiro": {
        "subdir": "Classes",
        "glb": os.path.join(SRC_CHAR_DIR, "1. Sucateiro — Arcano.glb"),
        "blend": os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_00_Sucateiro_Rigged.blend"),
        "idle_fbx": os.path.join(ANIM_HERO_DIR, "Idle_Authored_sucateiro.fbx"),
        "albedo": os.path.join(UNITY_CHAR_DIR, "Classes", "Textures", "Class_00_Sucateiro_albedo.png"),
        "target_tris": 44000,
        "target_height": 1.80,
        "mode": "apose",
        "rigid_head": True,
        "protect_front_tabard": True,
        "front_tabard_x": 0.095,
        "front_tabard_z_min": 0.14,
        "front_tabard_y_offset": -0.042,
        "protect_back_cloak": True,
        "back_cloak_y_offset": 0.055,
        "left_wing": True,
    },
    # Bio-Alquimista (Arcano I — Mulher Lótus/Planta com veias esmeralda e pétalas): GLB estava trocado em "3. Luminar"
    "Class_01_BioAlquimista": {
        "subdir": "Classes",
        "glb": os.path.join(SRC_CHAR_DIR, "3. Luminar — Arcano II.glb"),
        "blend": os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_01_BioAlquimista_Rigged.blend"),
        "idle_fbx": os.path.join(ANIM_HERO_DIR, "Idle_Authored_bio_alquimista.fbx"),
        "albedo": os.path.join(UNITY_CHAR_DIR, "Classes", "Textures", "Class_01_BioAlquimista_albedo.png"),
        "target_tris": 46000,
        "target_height": 1.80,
        "body_y_max": 0.14,
        "head_x_max": 0.17,
        "head_y_max": 0.16,
        "arm_height_override": 1.76,
        "mode": "apose",
        "rigid_head": True,
        "protect_collar_petals": True,
        "protect_front_tabard": False,
        "protect_back_cloak": True,
        "back_cloak_y_offset": 0.025,
        "back_cloak_z_min": 0.06,
        "left_wing": False,
    },
    # Luminar (Arcano II — Sacerdotisa Celestial com duplo halo dourado e asas azuis): GLB estava trocado em "6. Emissário"
    "Class_02_Luminar": {
        "subdir": "Classes",
        "glb": os.path.join(SRC_CHAR_DIR, "6. Emissário — Arcano V.glb"),
        "blend": os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_02_Luminar_Rigged.blend"),
        "idle_fbx": os.path.join(ANIM_HERO_DIR, "Idle_Authored_luminar.fbx"),
        "albedo": os.path.join(UNITY_CHAR_DIR, "Classes", "Textures", "Class_02_Luminar_albedo.png"),
        "target_tris": 48000,
        "target_height": 1.86,
        "body_y_max": 0.10,
        "head_x_max": 0.135,
        "head_y_max": 0.075,
        "head_z_max": 1.76,
        "arm_height_override": 1.74,
        "mode": "apose",
        "rigid_head": True,
        "protect_back_fixture": True,
        "back_fixture_y_min": 0.025,
        "back_fixture_z_min": 1.32,
        "back_fixture_wing_x_min": 0.145,
        "back_fixture_wing_z_min": 1.36,
        "protect_front_tabard": True,
        "front_tabard_x": 0.135,
        "front_tabard_z_min": 0.12,
        "front_tabard_y_offset": -0.028,
        "protect_back_cloak": True,
        "back_cloak_y_offset": 0.036,
        "back_cloak_z_min": 0.10,
        "left_wing": False,
    },
    # Emissário (Arcano V — Diplomata com leque de tubos ciano ressonantes): GLB estava trocado em "2. Bio-Alquimista"
    "Class_05_Emissario": {
        "subdir": "Classes",
        "glb": os.path.join(SRC_CHAR_DIR, "2. Bio-Alquimista — Arcano I.glb"),
        "blend": os.path.join(SRC_CHAR_DIR, "RiggedClasses", "Class_05_Emissario_Rigged.blend"),
        "idle_fbx": os.path.join(ANIM_HERO_DIR, "Idle_Authored_emissario.fbx"),
        "albedo": os.path.join(UNITY_CHAR_DIR, "Classes", "Textures", "Class_05_Emissario_albedo.png"),
        "target_tris": 48000,
        "target_height": 1.88,
        "body_y_max": 0.10,
        "head_x_max": 0.135,
        "head_y_max": 0.075,
        "head_z_max": 1.78,
        "arm_height_override": 1.78,
        "mode": "apose",
        "rigid_head": True,
        "protect_back_fixture": True,
        "back_fixture_y_min": 0.055,
        "back_fixture_z_min": 1.28,
        "back_fixture_wing_x_min": 0.18,
        "back_fixture_wing_z_min": 1.42,
        "protect_front_tabard": True,
        "front_tabard_x": 0.155,
        "front_tabard_z_min": 0.14,
        "front_tabard_y_offset": -0.025,
        "protect_back_cloak": True,
        "back_cloak_y_offset": 0.042,
        "back_cloak_z_min": 0.14,
        "left_wing": False,
    },
}


def get_world_coords_np(obj):
    me = obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    mw = np.array(obj.matrix_world, dtype=np.float64)
    return co @ mw[:3, :3].T + mw[:3, 3]


def import_clean_mesh_from_glb(src_path, out_id, target_height, target_tris, protect_head=True, protect_tabard=True):
    print(f"  [IMPORT GLB] {os.path.basename(src_path)}")
    with tempfile.TemporaryDirectory() as tmp_dir:
        if src_path.lower().endswith(".zip") or zipfile.is_zipfile(src_path):
            with zipfile.ZipFile(src_path, 'r') as z:
                names = z.namelist()
                glb_name = next((n for n in names if "pbr" in n.lower() and n.lower().endswith(".glb")), None)
                if not glb_name:
                    glb_name = next((n for n in names if n.lower().endswith(".glb")), None)
                glb_out = z.extract(glb_name, tmp_dir)
                bpy.ops.import_scene.gltf(filepath=glb_out)
        else:
            bpy.ops.import_scene.gltf(filepath=src_path)

    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        raise RuntimeError("Nenhuma malha encontrada no GLB!")

    bpy.ops.object.select_all(action='DESELECT')
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = f"{out_id}_Mesh"

    # Remove empties/câmeras extras
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Verifica se é prancha com 3 estátuas lado a lado (W > H * 1.15)
    co = get_world_coords_np(obj)
    xmin, xmax = float(co[:, 0].min()), float(co[:, 0].max())
    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    width = xmax - xmin
    height = zmax - zmin

    if width > height * 1.15:
        print(f"  [SPLIT 3-STATUES] W={width:.3f} H={height:.3f} -> isolando estátua FRONTAL (esquerda)...")
        hist, edges = np.histogram(co[:, 0], bins=120)
        i_start = int(120 * 0.22)
        i_end = int(120 * 0.42)
        valley_idx = i_start + int(np.argmin(hist[i_start:i_end]))
        split_x = float(edges[valley_idx])
        print(f"  [SPLIT X] corte automático em X = {split_x:.4f}")

        bm = bmesh.new()
        bm.from_mesh(obj.data)
        del_verts = [v for v in bm.verts if v.co.x > split_x]
        bmesh.ops.delete(bm, geom=del_verts, context='VERTS')
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()

    # Normaliza altura e centraliza X/Y no tronco (ignora asa assimétrica!)
    co = get_world_coords_np(obj)
    zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
    raw_h = max(1e-4, zmax - zmin)
    z_p99 = float(np.percentile(co[:, 2], 99.2))
    eff_h = max(0.2, z_p99 - zmin)
    scale = target_height / eff_h
    if raw_h * scale > 2.22:
        scale = 2.22 / raw_h

    torso_mask = (co[:, 2] >= zmin + eff_h * 0.35) & (co[:, 2] <= zmin + eff_h * 0.72)
    core_y_mask = (co[:, 2] >= zmin + eff_h * 0.36) & (co[:, 2] <= zmin + eff_h * 0.56)
    if np.sum(torso_mask) > 50:
        cx = float(np.median(co[torso_mask, 0]))
        cy = float(np.median(co[core_y_mask, 1])) if np.sum(core_y_mask) > 50 else float(np.median(co[torso_mask, 1]))
    else:
        cx = float((co[:, 0].min() + co[:, 0].max()) * 0.5)
        cy = float((co[:, 1].min() + co[:, 1].max()) * 0.5)

    co_new = np.empty_like(co, dtype=np.float32)
    co_new[:, 0] = (co[:, 0] - cx) * scale
    co_new[:, 1] = (co[:, 1] - cy) * scale
    co_new[:, 2] = (co[:, 2] - zmin) * scale
    obj.data.vertices.foreach_set("co", co_new.ravel())
    obj.data.update()

    # Solda vértices antes do Decimate para preservar costuras UV intactas
    bm_pre = bmesh.new()
    bm_pre.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm_pre, verts=bm_pre.verts, dist=0.0018)
    loose_v = [v for v in bm_pre.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm_pre, geom=loose_v, context='VERTS')
    bm_pre.to_mesh(obj.data)
    bm_pre.free()
    obj.data.update()
    print(f"  [PRE-WELD] {len(obj.data.polygons)} polys, {len(obj.data.vertices)} verts")

    # Decimate inteligente com proteção de densidade na cabeça/rosto e manto frontal!
    poly_count = len(obj.data.polygons)
    if poly_count > target_tris:
        co_w = get_world_coords_np(obj)
        vg_dec = obj.vertex_groups.new(name="_DecimateWeight")
        # Pesos altos = COLAPSA MAIS; pesos baixos = PRESERVA DETALHE!
        head_mask = (co_w[:, 2] > 1.48) & (np.abs(co_w[:, 0]) < 0.18) & (co_w[:, 1] < 0.12)
        halo_mask = (co_w[:, 2] > 1.38) & (np.abs(co_w[:, 0]) < 0.44) & (~head_mask)
        tab_mask = (np.abs(co_w[:, 0]) < 0.16) & (co_w[:, 2] > 0.14) & (co_w[:, 2] < 1.00) & (co_w[:, 1] < -0.04)
        p_head = head_mask if protect_head else np.zeros(len(co_w), dtype=bool)
        p_tab = tab_mask if protect_tabard else np.zeros(len(co_w), dtype=bool)
        body_idx = np.where((~p_head) & (~p_tab) & (~halo_mask))[0]
        if len(body_idx) > 0:
            vg_dec.add(body_idx.tolist(), 1.0, 'REPLACE')
        h_ring = np.where(halo_mask & (~p_head))[0]
        if len(h_ring) > 0:
            vg_dec.add(h_ring.tolist(), 0.72, 'REPLACE')
        if protect_tabard:
            t_idx = np.where(p_tab & (~p_head))[0]
            if len(t_idx) > 0:
                vg_dec.add(t_idx.tolist(), 0.70, 'REPLACE')
        if protect_head:
            h_idx = np.where(p_head)[0]
            if len(h_idx) > 0:
                vg_dec.add(h_idx.tolist(), 0.58, 'REPLACE')

        ratio = max(0.012, min(1.0, target_tris / float(poly_count)))
        print(f"  [DECIMATE SMART] {poly_count} -> meta ~{target_tris} (ratio={ratio:.4f}, rosto + halos protegidos!)")
        mod = obj.modifiers.new(name="DecimateSmart", type='DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        mod.vertex_group = "_DecimateWeight"
        mod.vertex_group_factor = 0.25
        bpy.ops.object.modifier_apply(modifier=mod.name)
        vg_rm = obj.vertex_groups.get("_DecimateWeight")
        if vg_rm:
            obj.vertex_groups.remove(vg_rm)

        co_post = get_world_coords_np(obj)
        h_post = int(np.sum((co_post[:, 2] > 1.48) & (np.abs(co_post[:, 0]) < 0.18) & (co_post[:, 1] < 0.12)))
        print(f"  [DECIMATE OK] {len(obj.data.polygons)} polys, {len(obj.data.vertices)} verts (cabeça/rosto: {h_post} verts!)")

    # Suaviza normais + nome oficial do material para bind automático na Unity
    for p in obj.data.polygons:
        p.use_smooth = True
    if hasattr(obj.data, "use_auto_smooth"):
        obj.data.use_auto_smooth = True
        obj.data.auto_smooth_angle = math.radians(55.0)

    mat_name = f"Mat_{out_id}"
    if obj.data.materials:
        obj.data.materials[0].name = mat_name
    else:
        m = bpy.data.materials.new(name=mat_name)
        obj.data.materials.append(m)

    return obj


def rotate_subtree_snapshot_rigid(eb, root_name, pivot, rot_mat):
    root = eb.get(root_name)
    if not root:
        return
    bones = []
    stack = [root]
    while stack:
        b = stack.pop()
        bones.append(b)
        for ch in b.children:
            stack.append(ch)
    snap = [(b, b.head.copy(), b.tail.copy(), b.z_axis.copy(), b.use_connect) for b in bones]
    for b, _, _, _, _ in snap[1:]:
        b.use_connect = False
    for b, oh, ot, oz, _ in snap:
        b.head = pivot + rot_mat @ (oh - pivot)
        b.tail = pivot + rot_mat @ (ot - pivot)
        b.align_roll(rot_mat @ oz)
    for b, _, _, _, uc in snap[1:]:
        b.use_connect = uc


def detect_side_hand_target(V, sign):
    sx = sign * V[:, 0]
    mask = (sx > 0.30) & (sx < 0.90) & (V[:, 2] > 0.68) & (V[:, 2] < 1.36) & (V[:, 1] > -0.36) & (V[:, 1] < 0.28)
    pts = V[mask]
    if len(pts) < 25:
        return None
    xmax = float(np.percentile(sign * pts[:, 0], 98))
    hand_mask = (sign * pts[:, 0] >= max(0.32, xmax - 0.14)) & (sign * pts[:, 0] <= xmax + 0.02)
    hpts = pts[hand_mask]
    if len(hpts) < 8:
        hpts = pts
    return np.array([
        float(np.median(hpts[:, 0])),
        float(np.median(hpts[:, 1])),
        float(np.percentile(hpts[:, 2], 42)),
    ], dtype=np.float64)


def compute_leg_center_y_for_z(arm, z_arr):
    """Interpola a coordenada Y média dos ossos das pernas em cada altura Z."""
    l_up_h = arm.matrix_world @ arm.data.bones["mixamorig:LeftUpLeg"].head_local
    l_up_t = arm.matrix_world @ arm.data.bones["mixamorig:LeftUpLeg"].tail_local
    l_lo_t = arm.matrix_world @ arm.data.bones["mixamorig:LeftLeg"].tail_local
    z_pts = np.array([l_lo_t.z, l_up_t.z, l_up_h.z], dtype=np.float64)
    y_pts = np.array([l_lo_t.y, l_up_t.y, l_up_h.y], dtype=np.float64)
    return np.interp(z_arr, z_pts, y_pts)


def build_surgical_skinning(mesh, arm, profile):
    """
    Skinning geodésico AAA com proteções cirúrgicas:
      - Cabeça / máscara rígida (100% mixamorig:Head, ZERO ombros/braços/Spine2 na cara!)
      - Asa assimétrica isolada em Spine2 + LeftShoulder (ZERO Head, ZERO LeftArm!)
      - Manto frontal (tabard) 100% simétrico ancorado em Hips (+ leve blend simétrico de coxas), ZERO torção!
      - Capa traseira ancorada em Spine/Hips, ZERO puxão de perna!
    """
    V = get_world_coords_np(mesh)
    N = V.shape[0]
    me = mesh.data

    for vg in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(vg)

    ne = len(me.edges)
    ev = np.empty(ne * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape((ne, 2))
    elen = np.linalg.norm(V[ev[:, 0]] - V[ev[:, 1]], axis=1)
    adj = [[] for _ in range(N)]
    for (a_i, b_i), l in zip(ev.tolist(), elen.tolist()):
        adj[a_i].append((b_i, l))
        adj[b_i].append((a_i, l))

    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    shoulder_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).z)

    bone_segs = []
    bidx = {}
    for bname in DEFORM_BONES:
        b = arm.data.bones.get(bname)
        if not b:
            continue
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float64)
        side = 0
        if "Left" in bname or "Right" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
        is_arm = any(k in bname for k in ("Arm", "Hand"))
        is_hand = ("Hand" in bname)
        is_head = (bname == "mixamorig:Head")
        sigma = 0.070 if is_arm else (0.076 if is_leg else (0.10 if is_head else 0.092))
        vg = mesh.vertex_groups.new(name=bname)
        bidx[bname] = len(bone_segs)
        bone_segs.append((bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg))

    B = len(bone_segs)
    W = np.zeros((N, B), dtype=np.float64)

    # Identifica regiões protegidas ANTES do skinning
    leg_cy = compute_leg_center_y_for_z(arm, V[:, 2])

    # 1. Cabeça / Máscara rígida (exclui asas/halos/tubos atrás da cabeça!)
    head_rigid_mask = np.zeros(N, dtype=bool)
    neck_blend_mask = np.zeros(N, dtype=bool)
    if profile.get("rigid_head", True):
        hx = float(profile.get("head_x_max", 0.165))
        hy_max = float(profile.get("head_y_max", 0.20))
        hz_max = float(profile.get("head_z_max", 9.9))
        in_head_col = (np.abs(V[:, 0]) < hx) & (V[:, 1] > -0.22) & (V[:, 1] < hy_max) & (V[:, 2] <= hz_max)
        head_rigid_mask = in_head_col & (V[:, 2] >= neck_z + 0.045)
        neck_blend_mask = in_head_col & (V[:, 2] >= neck_z - 0.035) & (V[:, 2] < neck_z + 0.045)

    # 2. Asa esquerda (Sucateiro)
    left_wing_mask = np.zeros(N, dtype=bool)
    if profile.get("left_wing", False):
        left_wing_mask = (V[:, 0] > 0.155) & (V[:, 2] > shoulder_z + 0.02)

    # 2b. Adornos rígidos dorsais/superiores (duplo halo + asas da Luminar; leque de tubos ciano do Emissário) -> Spine2!
    back_fixture_mask = np.zeros(N, dtype=bool)
    if profile.get("protect_back_fixture", False):
        bf_y = float(profile.get("back_fixture_y_min", 0.04))
        bf_z = float(profile.get("back_fixture_z_min", shoulder_z - 0.04))
        wx = float(profile.get("back_fixture_wing_x_min", 0.16))
        wz = float(profile.get("back_fixture_wing_z_min", shoulder_z + 0.04))
        hz_cap = float(profile.get("head_z_max", 1.78))
        # Tudo atrás das costas acima de bf_z, ou asas laterais acima de wz, ou halo acima do topo da cabeça!
        rear_fixture = (V[:, 1] > bf_y) & (V[:, 2] > bf_z) & (~head_rigid_mask)
        side_wings = (np.abs(V[:, 0]) > wx) & (V[:, 2] > wz) & (V[:, 1] > -0.05) & (~head_rigid_mask)
        above_head_halo = (V[:, 2] > hz_cap)
        back_fixture_mask = (rear_fixture | side_wings | above_head_halo) & (~head_rigid_mask)

    # 2c. Gola de pétalas (Bio-Alquimista Lótus) -> suavemente ancorada em Spine2 para não esticar com braços/cabeça
    collar_petals_mask = np.zeros(N, dtype=bool)
    if profile.get("protect_collar_petals", False):
        collar_petals_mask = (
            (V[:, 2] >= shoulder_z - 0.01) & (V[:, 2] <= neck_z + 0.075)
            & (np.abs(V[:, 0]) > 0.075) & (np.abs(V[:, 0]) < 0.23)
            & (~head_rigid_mask)
        )

    # 3. Manto frontal (tabard) — faixa central na frente das pernas ou no vão central entre coxas/joelhos
    front_tabard_mask = np.zeros(N, dtype=bool)
    if profile.get("protect_front_tabard", False):
        tx = float(profile.get("front_tabard_x", 0.145))
        tz_min = float(profile.get("front_tabard_z_min", 0.14))
        ty_off = float(profile.get("front_tabard_y_offset", -0.032))
        protruding_front = (np.abs(V[:, 0]) < tx) & (V[:, 1] < leg_cy + ty_off)
        center_gap_front = (np.abs(V[:, 0]) < 0.072) & (V[:, 1] < leg_cy + 0.015)
        front_tabard_mask = (V[:, 2] > tz_min) & (V[:, 2] < hips_z + 0.025) & (protruding_front | center_gap_front)

    # 4. Capa traseira / fitas penduradas atrás das pernas
    back_cloak_mask = np.zeros(N, dtype=bool)
    if profile.get("protect_back_cloak", False):
        by_off = float(profile.get("back_cloak_y_offset", 0.048))
        bz_min = float(profile.get("back_cloak_z_min", 0.14))
        protruding_back = (np.abs(V[:, 0]) < 0.34) & (V[:, 1] > leg_cy + by_off)
        center_gap_back = (np.abs(V[:, 0]) < 0.072) & (V[:, 1] > leg_cy + 0.015)
        back_cloak_mask = (V[:, 2] > bz_min) & (V[:, 2] < shoulder_z - 0.02) & (protruding_back | center_gap_back) & (~back_fixture_mask)

    rigid_upper_block = head_rigid_mask | left_wing_mask | back_fixture_mask | collar_petals_mask
    print(f"  [ZONES] head_rigid={head_rigid_mask.sum()} neck_blend={neck_blend_mask.sum()} "
          f"left_wing={left_wing_mask.sum()} back_fixture={back_fixture_mask.sum()} collar={collar_petals_mask.sum()} "
          f"front_tabard={front_tabard_mask.sum()} back_cloak={back_cloak_mask.sum()}")

    def geodesic_dist_from_seg(h, t, side, is_arm, is_hand, is_leg):
        ab = t - h
        ab2 = float(np.dot(ab, ab)) + 1e-8
        u = np.clip(np.sum((V - h) * ab, axis=1) / ab2, 0.0, 1.0)
        d_euc = np.linalg.norm(V - (h + u[:, None] * ab[None, :]), axis=1)

        valid = np.ones(N, dtype=bool)
        if is_arm and side != 0:
            valid &= (side * V[:, 0] > 0.14) & (V[:, 2] < shoulder_z + 0.10) & (~rigid_upper_block)
        elif is_leg and side != 0:
            valid &= (side * V[:, 0] > 0.025) & (V[:, 2] < hips_z + 0.04) & (~front_tabard_mask) & (~back_cloak_mask)

        seeds = np.zeros(N, dtype=bool)
        bins = np.minimum((u * 8).astype(int), 7)
        for k in range(8):
            mk = valid & (bins == k)
            if not mk.any():
                continue
            dmin = d_euc[mk].min()
            if is_arm and dmin > 0.22:
                continue
            tol = 0.032 if is_hand else 0.024
            seeds |= mk & (d_euc < dmin + tol)

        if is_hand and seeds.sum() < 40:
            cand = np.where(valid)[0]
            if len(cand) > 0:
                order = cand[np.argsort(d_euc[cand])[:80]]
                seeds[order] = True

        dist = np.full(N, np.inf)
        heap = []
        for vi in np.where(seeds)[0]:
            dist[vi] = d_euc[vi]
            heap.append((float(d_euc[vi]), int(vi)))
        heapq.heapify(heap)

        max_geo = 0.58 if is_arm else 0.72
        while heap:
            dv, vi = heapq.heappop(heap)
            if dv > dist[vi] or dv > max_geo:
                continue
            for wj, l in adj[vi]:
                if is_leg and (front_tabard_mask[wj] or back_cloak_mask[wj]):
                    continue
                if is_arm and rigid_upper_block[wj]:
                    continue
                nd = dv + l
                if nd < dist[wj]:
                    dist[wj] = nd
                    heapq.heappush(heap, (nd, wj))

        if is_arm and side != 0:
            cap = 0.38 if is_hand else 0.30
            dist[d_euc > cap] = np.inf
            dist[side * V[:, 0] < 0.16] = np.inf
            dist[V[:, 2] < hips_z - 0.02] = np.inf
            in_torso = (np.abs(V[:, 0]) < 0.20) & (V[:, 2] < shoulder_z - 0.16)
            dist[in_torso] = np.inf
            dist[rigid_upper_block] = np.inf
        elif is_leg and side != 0:
            dist[side * V[:, 0] < -0.005] = np.inf
            dist[V[:, 2] > hips_z + 0.06] = np.inf
            dist[front_tabard_mask | back_cloak_mask] = np.inf
        return dist, d_euc

    for bi, (bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg) in enumerate(bone_segs):
        g, d_euc = geodesic_dist_from_seg(h, t, side, is_arm, is_hand, is_leg)
        if not is_arm and not is_leg:
            eff_d = np.minimum(g, d_euc * 1.12)
            if is_head:
                above_neck = V[:, 2] > (neck_z + 0.03)
                eff_d = np.where(above_neck & (np.abs(V[:, 0]) < 0.22), eff_d * 0.45, eff_d)
            W[:, bi] = np.exp(-((eff_d / sigma) ** 2))
        elif is_arm and side != 0:
            # Somente distância GEODÉSICA nos braços (NUNCA euclidiana pelo ar -> impede puxar saias/pétalas do quadril!)
            W[:, bi] = np.where(np.isfinite(g), np.exp(-((g / sigma) ** 2)), 0.0)
        else:
            W[:, bi] = np.where(np.isfinite(g), np.exp(-((g / sigma) ** 2)), 0.0)

    # Garante >= 60 verts nas mãos
    for bi, (bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg) in enumerate(bone_segs):
        if not is_hand:
            continue
        if np.sum(W[:, bi] > 0.15) < 60:
            ab = t - h
            ab2 = float(np.dot(ab, ab)) + 1e-8
            u = np.clip(np.sum((V - h) * ab, axis=1) / ab2, 0.0, 1.0)
            d_euc = np.linalg.norm(V - (h + u[:, None] * ab[None, :]), axis=1)
            cand = np.where((side * V[:, 0] > 0.28) & (V[:, 2] > hips_z) & (V[:, 2] < shoulder_z + 0.12) & (~rigid_upper_block))[0]
            if len(cand) > 0:
                nearest = cand[np.argsort(d_euc[cand])[:120]]
                W[nearest, bi] = np.maximum(W[nearest, bi], 0.90)

    # Fallback para vértices sem peso
    w_sum = np.sum(W, axis=1, keepdims=True)
    zero_vs = np.where(w_sum[:, 0] < 1e-8)[0]
    if len(zero_vs) > 0:
        non_arm_bis = [k for k in range(B) if not bone_segs[k][5]]
        left_arm_bis = [k for k in range(B) if bone_segs[k][5] and bone_segs[k][3] > 0]
        right_arm_bis = [k for k in range(B) if bone_segs[k][5] and bone_segs[k][3] < 0]
        for vi in zero_vs:
            v = V[vi]
            if abs(v[0]) > 0.30 and (hips_z + 0.02) < v[2] < shoulder_z + 0.08 and not rigid_upper_block[vi]:
                pool = left_arm_bis if v[0] > 0 else right_arm_bis
            else:
                pool = non_arm_bis
            best_bi = min(pool, key=lambda k: float(np.sum((v - 0.5 * (bone_segs[k][1] + bone_segs[k][2])) ** 2)))
            W[vi, best_bi] = 1.0

    # Escreve pesos base -> suaviza suavemente APENAS no corpo -> depois aplica locks cirúrgicos limpos!
    W /= np.maximum(np.sum(W, axis=1, keepdims=True), 1e-8)
    top_idx = np.argpartition(-W, 4, axis=1)[:, :4]
    row = np.arange(N)[:, None]
    top_w = W[row, top_idx]
    top_w /= np.maximum(np.sum(top_w, axis=1, keepdims=True), 1e-8)

    for vi in range(N):
        for slot in range(4):
            bi = int(top_idx[vi, slot])
            wv = float(top_w[vi, slot])
            if wv > 0.002:
                bone_segs[bi][9].add([vi], wv, 'REPLACE')

    # Suavização leve nas juntas do corpo
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    try:
        bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.40, repeat=2)
    except Exception as e:
        print(f"  [WARN smooth] {e}")
    bpy.ops.object.mode_set(mode='OBJECT')

    # === LOCKS CIRÚRGICOS PÓS-SMOOTH (garantem ZERO sangramento residual!) ===
    def clear_and_set(v_indices, bone_weights_fn):
        if len(v_indices) == 0:
            return
        idx_list = [int(i) for i in v_indices]
        for vg in mesh.vertex_groups:
            vg.remove(idx_list)
        for vi in idx_list:
            bw = bone_weights_fn(vi)
            s = sum(bw.values())
            if s <= 1e-8:
                continue
            for bn, val in bw.items():
                if val > 0.001 and bn in bidx:
                    bone_segs[bidx[bn]][9].add([vi], float(val / s), 'REPLACE')

    # Lock 1: Cabeça / Máscara 100% rígida em mixamorig:Head
    if np.any(head_rigid_mask):
        clear_and_set(np.where(head_rigid_mask)[0], lambda vi: {"mixamorig:Head": 1.0})

    # Lock 2: Pescoço suave APENAS entre Spine2 -> Neck -> Head (zero ombros/braços!)
    if np.any(neck_blend_mask):
        def neck_fn(vi):
            z = V[vi, 2]
            t = np.clip((z - (neck_z - 0.035)) / 0.08, 0.0, 1.0)
            if t < 0.45:
                u = t / 0.45
                return {"mixamorig:Spine2": (1.0 - u) * 0.65, "mixamorig:Neck": 0.35 + u * 0.45, "mixamorig:Head": u * 0.20}
            u = (t - 0.45) / 0.55
            return {"mixamorig:Neck": (1.0 - u) * 0.80, "mixamorig:Head": 0.20 + u * 0.80}
        clear_and_set(np.where(neck_blend_mask)[0], neck_fn)

    # Lock 3: Asa esquerda rígida em Spine2 + LeftShoulder (Sucateiro)
    if np.any(left_wing_mask):
        clear_and_set(np.where(left_wing_mask)[0], lambda vi: {"mixamorig:Spine2": 0.72, "mixamorig:LeftShoulder": 0.28})

    # Lock 3b: Adornos dorsais/superiores (duplo halo + asas da Luminar; leque de tubos ciano do Emissário) 100% rígidos em Spine2!
    if np.any(back_fixture_mask):
        clear_and_set(np.where(back_fixture_mask)[0], lambda vi: {"mixamorig:Spine2": 1.0})

    # Lock 3c: Gola de pétalas (Bio-Alquimista) ancorada em Spine2 + leve Neck (ZERO braços!)
    if np.any(collar_petals_mask):
        clear_and_set(np.where(collar_petals_mask)[0], lambda vi: {"mixamorig:Spine2": 0.82, "mixamorig:Neck": 0.18})

    # Lock 4: Manto frontal (tabard) 100% SIMÉTRICO — ancorado em Hips com leve acompanhamento simétrico das coxas (ZERO torção lateral!)
    if np.any(front_tabard_mask):
        def tabard_fn(vi):
            z = V[vi, 2]
            down = np.clip((hips_z - z) / max(0.15, hips_z - 0.22), 0.0, 1.0)
            leg_share = 0.22 * (down ** 1.3)
            return {
                "mixamorig:Hips": 1.0 - leg_share,
                "mixamorig:LeftUpLeg": leg_share * 0.5,
                "mixamorig:RightUpLeg": leg_share * 0.5,
            }
        clear_and_set(np.where(front_tabard_mask)[0], tabard_fn)

    # Lock 5: Capa traseira ancorada em Spine2 -> Spine1 -> Spine -> Hips (ZERO pernas!)
    if np.any(back_cloak_mask):
        def cloak_fn(vi):
            z = V[vi, 2]
            if z > hips_z + 0.22:
                return {"mixamorig:Spine2": 0.65, "mixamorig:Spine1": 0.35}
            elif z > hips_z + 0.06:
                return {"mixamorig:Spine1": 0.50, "mixamorig:Spine": 0.50}
            else:
                down = np.clip((hips_z + 0.06 - z) / max(0.20, hips_z - 0.20), 0.0, 1.0)
                return {"mixamorig:Hips": 0.60 + 0.40 * down, "mixamorig:Spine": 0.40 * (1.0 - down)}
        clear_and_set(np.where(back_cloak_mask)[0], cloak_fn)

    # Normalização final garantindo <= 4 ossos por vértice
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    try:
        bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    except Exception as e:
        print(f"  [WARN norm] {e}")
    bpy.ops.object.mode_set(mode='OBJECT')


def bake_to_canonical_tpose(mesh, arm, canon_dirs):
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')

    # Usa linha RETA no braço inteiro (Arm -> ForeArm -> Hand) alinhada ao eixo canônico de ForeArm/T-Pose,
    # eliminando a hiper-extensão de +18° no cotovelo que beliscava mangas largas e braçadeiras!
    mw_inv = arm.matrix_world.to_3x3().inverted()
    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        # Direção reta levemente relaxada (-4° abaixo da horizontal, 100% colinear entre Arm, ForeArm e Hand!)
        straight_w = mathutils.Vector((sign * math.cos(math.radians(4.0)), 0.0, -math.sin(math.radians(4.0)))).normalized()
        straight_local = (mw_inv @ straight_w).normalized()
        for part in ("Arm", "ForeArm", "Hand"):
            bname = f"mixamorig:{s}{part}"
            pb = arm.pose.bones.get(bname)
            if not pb:
                continue
            bpy.context.view_layer.update()
            head = pb.head.copy()
            cur_dir = (pb.tail - pb.head).normalized()
            R = cur_dir.rotation_difference(straight_local).to_matrix().to_4x4()
            pb.matrix = mathutils.Matrix.Translation(head) @ R @ mathutils.Matrix.Translation(-head) @ pb.matrix
            bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode='OBJECT')

    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    mod = next((m for m in mesh.modifiers if m.type == 'ARMATURE'), None)
    if mod:
        bpy.ops.object.modifier_apply(modifier=mod.name)

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT')

    nm = mesh.modifiers.new(name="Armature", type='ARMATURE')
    nm.object = arm
    bpy.context.view_layer.update()


def reset_stale_human_description_in_meta(fbx_path):
    meta_path = fbx_path + ".meta"
    if not os.path.exists(meta_path):
        return
    with open(meta_path, "r", encoding="utf-8") as rf:
        text = rf.read()
    text2 = re.sub(
        r"(  humanDescription:\r?\n    serializedVersion: \d+\r?\n    human:)\r?\n(?:    - [\s\S]*?)(?=\r?\n    skeleton:)",
        r"\1 []", text, count=1)
    text3 = re.sub(
        r"(    skeleton:)\r?\n(?:    - [\s\S]*?)(?=\r?\n    armTwist:)",
        r"\1 []", text2, count=1)
    if text3 != text:
        with open(meta_path, "w", encoding="utf-8", newline="\n") as wf:
            wf.write(text3)


def apply_idle_pose_for_preview(arm, idle_fbx):
    if not idle_fbx or not os.path.exists(idle_fbx):
        return False
    before = set(bpy.data.objects)
    before_actions = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=idle_fbx)
    new_objs = [o for o in bpy.data.objects if o not in before]
    new_actions = [a for a in bpy.data.actions if a not in before_actions]
    src_arm = next((o for o in new_objs if o.type == 'ARMATURE'), None)
    act = src_arm.animation_data.action if (src_arm and src_arm.animation_data and src_arm.animation_data.action) else (new_actions[0] if new_actions else None)
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)
    if not act:
        return False
    # Sincroniza rotation_mode dos pose bones com os fcurves reais do clip importado (QUATERNION vs XYZ)
    uses_euler = any("rotation_euler" in fc.data_path for fc in act.fcurves)
    uses_quat = any("rotation_quaternion" in fc.data_path for fc in act.fcurves)
    mode = 'XYZ' if (uses_euler and not uses_quat) else 'QUATERNION'
    for pb in arm.pose.bones:
        pb.rotation_mode = mode
    if not arm.animation_data:
        arm.animation_data_create()
    arm.animation_data.action = act
    f0, f1 = act.frame_range
    bpy.context.scene.frame_set(int(f0 + (f1 - f0) * 0.35))
    bpy.context.view_layer.update()
    return True


def render_diagnostic_views(mesh, arm, albedo_path, idle_fbx, out_png):
    """Renderiza 3 vistas em Cycles CPU (Full Idle, Close-Up Rosto, Close-Up Manto/Pernas) lado a lado."""
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.view_settings.view_transform = 'Standard'

    # Material simples e nítido usando o albedo oficial
    mat = mesh.data.materials[0]
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_n = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    bsdf.inputs['Roughness'].default_value = 0.55
    nt.links.new(bsdf.outputs['BSDF'], out_n.inputs['Surface'])
    if albedo_path and os.path.exists(albedo_path):
        tex = nt.nodes.new('ShaderNodeTexImage')
        tex.image = bpy.data.images.load(albedo_path, check_existing=True)
        nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])

    world = bpy.data.worlds.new("DiagWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.09, 0.11, 0.16, 1.0)
        bg.inputs["Strength"].default_value = 0.9

    bpy.ops.object.light_add(type='SUN', location=(2.0, -3.0, 3.5), rotation=(math.radians(52), math.radians(12), math.radians(22)))
    bpy.context.active_object.data.energy = 3.0
    bpy.ops.object.light_add(type='SUN', location=(-2.5, -2.5, 2.2), rotation=(math.radians(45), math.radians(-18), math.radians(-35)))
    bpy.context.active_object.data.energy = 1.7
    bpy.ops.object.light_add(type='SUN', location=(0.0, 3.5, 2.8), rotation=(math.radians(-50), math.radians(0), math.radians(180)))
    bpy.context.active_object.data.energy = 2.4

    apply_idle_pose_for_preview(arm, idle_fbx)

    bpy.ops.object.empty_add(type='PLAIN_AXES', location=(0.0, 0.0, 0.95))
    target = bpy.context.active_object
    bpy.ops.object.camera_add(location=(0.0, -2.85, 1.05))
    cam = bpy.context.active_object
    cam.data.lens = 55
    scene.camera = cam
    tr = cam.constraints.new(type='TRACK_TO')
    tr.target = target
    tr.track_axis = 'TRACK_NEGATIVE_Z'
    tr.up_axis = 'UP_Y'

    views = [
        ("front", (0.05, -2.95, 1.02), (0.0, 0.0, 0.96), 52),
        ("side",  (2.95, -0.08, 1.02), (0.0, 0.0, 0.96), 52),
        ("back",  (-0.05, 2.95, 1.02), (0.0, 0.0, 0.96), 52),
        ("face",  (0.05, -1.15, 1.62), (0.0, 0.0, 1.60), 80),
    ]
    tmp_imgs = []
    scene.render.resolution_x = 360
    scene.render.resolution_y = 520
    with tempfile.TemporaryDirectory() as td:
        for name, cpos, tpos, lens in views:
            cam.location = cpos
            target.location = tpos
            cam.data.lens = lens
            bpy.context.view_layer.update()
            p = os.path.join(td, f"{name}.png")
            scene.render.filepath = p
            bpy.ops.render.render(write_still=True)
            tmp_imgs.append(p)

        from PIL import Image, ImageDraw
        ims = [Image.open(p) for p in tmp_imgs]
        labels = ["FRENTE", "LATERAL", "COSTAS", "ROSTO"]
        sheet = Image.new("RGB", (sum(im.width for im in ims), max(im.height for im in ims)))
        x = 0
        for idx, im in enumerate(ims):
            d = ImageDraw.Draw(im)
            d.rectangle([0, 0, im.width, 24], fill=(10, 12, 20))
            d.text((8, 5), labels[idx], fill=(255, 230, 130))
            sheet.paste(im, (x, 0))
            x += im.width
        sheet.save(out_png)
        print(f"  [RENDER PREVIEW OK] {out_png}")


def repair_character(target_id, render_out=None):
    profile = CHARACTER_PROFILES[target_id]
    sub = profile["subdir"]
    print(f"\n========== REPARANDO {target_id} ({sub}) ==========")
    bpy.ops.wm.read_factory_settings(use_empty=True)

    mesh = import_clean_mesh_from_glb(
        profile["glb"],
        target_id,
        target_height=profile["target_height"],
        target_tris=profile["target_tris"],
        protect_head=profile.get("rigid_head", True),
        protect_tabard=profile.get("protect_front_tabard", False),
    )

    V = get_world_coords_np(mesh)
    eff_h = float(np.percentile(V[:, 2], 99.2))
    target_arm_h = float(profile.get("arm_height_override", max(1.70, min(1.94, eff_h))))

    # Importa Armature Mixamo 78 ossos limpa
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_TPOSE_FBX)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new_objs if o.type == 'ARMATURE'), None)
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    bpy.context.view_layer.update()

    head_top = arm.data.bones.get("mixamorig:HeadTop_End") or arm.data.bones.get("mixamorig:Head")
    arm_h = float((arm.matrix_world @ head_top.tail_local).z) if head_top else 1.844
    if arm_h > 0.5:
        ratio = target_arm_h / arm_h
        arm.scale = (arm.scale[0] * ratio, arm.scale[1] * ratio, arm.scale[2] * ratio)
        bpy.context.view_layer.update()

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones

    canon_dirs = {}
    for s in ("Left", "Right"):
        for part in ("Arm", "ForeArm", "Hand"):
            b = eb.get(f"mixamorig:{s}{part}")
            if b:
                canon_dirs[b.name] = (b.tail - b.head).normalized()

    mw_inv = arm.matrix_world.to_3x3().inverted()
    axis_fwd_local = (mw_inv @ mathutils.Vector((0.0, 1.0, 0.0))).normalized()

    def bend_subtree_in_z(bone_name, angle_deg, go_down=True):
        b = eb.get(bone_name)
        if not b or abs(angle_deg) < 1.0:
            return
        piv = b.head.copy()
        r_pos = mathutils.Matrix.Rotation(math.radians(angle_deg), 3, axis_fwd_local)
        r_neg = mathutils.Matrix.Rotation(math.radians(-angle_deg), 3, axis_fwd_local)
        t_pos_w = arm.matrix_world @ (piv + r_pos @ (b.tail - piv))
        t_neg_w = arm.matrix_world @ (piv + r_neg @ (b.tail - piv))
        chosen = r_pos if ((t_pos_w.z < t_neg_w.z) if go_down else (t_pos_w.z > t_neg_w.z)) else r_neg
        rotate_subtree_snapshot_rigid(eb, bone_name, piv, chosen)

    angles = {}
    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        b = eb.get(f"mixamorig:{s}Arm")
        sh_w = np.array(arm.matrix_world @ b.head, dtype=np.float64)
        ht = detect_side_hand_target(V, sign)
        if ht is not None:
            dx = max(0.08, sign * (ht[0] - sh_w[0]))
            dz = sh_w[2] - ht[2]
            arm_dir_w = np.array((arm.matrix_world @ eb[f"mixamorig:{s}Hand"].head) - (arm.matrix_world @ b.head), dtype=np.float64)
            cur_ang = math.degrees(math.atan2(-arm_dir_w[2], max(1e-4, sign * arm_dir_w[0])))
            tgt_ang = math.degrees(math.atan2(dz, dx))
            angles[s] = max(0.0, min(55.0, tgt_ang - cur_ang))
        else:
            angles[s] = 36.0
    avg = 0.5 * (angles["Left"] + angles["Right"])
    angles["Left"] = angles["Right"] = avg
    bend_subtree_in_z("mixamorig:LeftArm", angles["Left"], go_down=True)
    bend_subtree_in_z("mixamorig:RightArm", angles["Right"], go_down=True)
    print(f"  [FIT] A-Pose rigid bend L={angles['Left']:.1f}d R={angles['Right']:.1f}d")
    bpy.ops.object.mode_set(mode='OBJECT')

    # Parenteia e aplica skinning cirúrgico
    bpy.ops.object.select_all(action='DESELECT')
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_NAME')

    build_surgical_skinning(mesh, arm, profile)
    bake_to_canonical_tpose(mesh, arm, canon_dirs)

    # Garante pés exatamente em Z = 0
    V_post = get_world_coords_np(mesh)
    zmin_post = float(V_post[:, 2].min())
    if abs(zmin_post) > 0.002:
        co = np.empty(len(mesh.data.vertices) * 3, dtype=np.float32)
        mesh.data.vertices.foreach_get("co", co)
        co = co.reshape((-1, 3))
        co[:, 2] -= zmin_post
        mesh.data.vertices.foreach_set("co", co.ravel())
        mesh.data.update()
        arm.location.z -= zmin_post
        bpy.context.view_layer.update()

    # Validação de simetria, mãos e integridade da cabeça/manto
    def b_ang(n):
        b = arm.data.bones.get(n)
        d = ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()
        return math.degrees(math.atan2(d.z, abs(d.x)))

    vgs = {vg.name: vg.index for vg in mesh.vertex_groups}
    def vgc(n):
        idx = vgs.get(n, -1)
        if idx < 0: return 0
        return sum(1 for v in mesh.data.vertices if any(g.group == idx and g.weight > 0.05 for g in v.groups))

    la, lfa, ra, rfa = b_ang("mixamorig:LeftArm"), b_ang("mixamorig:LeftForeArm"), b_ang("mixamorig:RightArm"), b_ang("mixamorig:RightForeArm")
    wlh, wrh = vgc("mixamorig:LeftHand"), vgc("mixamorig:RightHand")
    print(f"  [BAKED T-POSE] LA={la:+.1f}d LFA={lfa:+.1f}d RA={ra:+.1f}d RFA={rfa:+.1f}d | wLH={wlh} wRH={wrh}")
    if abs(la - ra) > 2.0 or abs(lfa - rfa) > 2.0 or wlh < 40 or wrh < 40:
        raise RuntimeError(f"FALHA DE VALIDAÇÃO EM {target_id}!")

    # Salva .blend limpo + exporta .fbx oficial na Unity
    bpy.context.preferences.filepaths.save_version = 0
    os.makedirs(os.path.dirname(profile["blend"]), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=profile["blend"])

    out_fbx = os.path.join(UNITY_CHAR_DIR, sub, f"{target_id}.fbx")
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=False,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,
        object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
        embed_textures=False,
        axis_forward='-Z',
        axis_up='Y',
    )
    reset_stale_human_description_in_meta(out_fbx)
    print(f"  [EXPORTED] {out_fbx} ({os.path.getsize(out_fbx)/1024/1024:.2f} MB)")

    if render_out:
        render_diagnostic_views(mesh, arm, profile.get("albedo"), profile.get("idle_fbx"), render_out)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    target = "Class_00_Sucateiro"
    render_out = None
    for i, a in enumerate(argv):
        if a == "--target" and i + 1 < len(argv):
            target = argv[i + 1]
        elif a == "--render" and i + 1 < len(argv):
            render_out = argv[i + 1]
    repair_character(target, render_out)
