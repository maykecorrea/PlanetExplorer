import math
import os
import sys
import tempfile
import bpy
import bmesh
import mathutils
import numpy as np

PROJECT_ROOT = r"d:\Planet Discover"
SRC_ZIP = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters", "HOMEM PRINCIPAL.zip")
MIXAMO_TPOSE_FBX = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Hero_TPose_Avatar.fbx")
CHAR_RES_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters")
OUT_BLEND = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters", "RiggedAll", "Hero_Male_Base_Rigged.blend")
OUT_FBX = os.path.join(CHAR_RES_DIR, "Hero_Male_Base.fbx")
DIAG_RENDER = os.path.join(PROJECT_ROOT, "BlenderSource", "Renders", "diag_hero_male_fixed_3poses.png")

sys.path.append(os.path.join(PROJECT_ROOT, "BlenderSource", "Scripts"))
from batch_rig_all_heroes_and_legendaries import (
    import_source_glb,
    join_and_clean_hero_mesh,
    export_clean_pbr_textures,
    get_world_coords_np,
    sample_vertex_albedo_rgb,
    rotate_bone_subtree,
)


def clean_floor_tentacles_and_floating_islands(mesh_obj):
    """
    1) Remove exclusivamente os tentáculos pretos gerados pela IA no chão atrás das botas
       (preservando 100% a barra branca e dourada do manto traseiro!).
    2) Remove ilhas flutuantes desconectadas (< 850 vértices) atrás dos cotovelos e no chão.
    """
    co = get_world_coords_np(mesh_obj)
    rgb = sample_vertex_albedo_rgb(mesh_obj)
    luma = 0.299 * rgb[:, 0] + 0.587 * rgb[:, 1] + 0.114 * rgb[:, 2]

    # Somente vértices escuros (luma < 0.31) na parte baixa (Z < 0.40) ou espalhados no piso (Z < 0.08 e fora das botas)
    floor_tentacles = (
        ((co[:, 2] < 0.40) & (luma < 0.31) & (co[:, 1] > 0.05))
        | ((co[:, 2] < 0.075) & (co[:, 1] > 0.14))
        | ((co[:, 2] < 0.095) & (np.abs(co[:, 0]) > 0.21))
    )
    del_indices = set(np.where(floor_tentacles)[0].tolist())

    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bm.verts.ensure_lookup_table()
    if del_indices:
        to_del = [bm.verts[i] for i in del_indices if i < len(bm.verts)]
        bmesh.ops.delete(bm, geom=to_del, context='VERTS')

    # Qualquer pedaço desconectado menor que 950 vértices (ex: pontas dos tentáculos do chão ou ilhas atrás dos cotovelos) é removido
    bm.verts.ensure_lookup_table()
    visited = set()
    islands = []
    for v in bm.verts:
        if v.index in visited:
            continue
        comp = []
        q = [v]
        visited.add(v.index)
        while q:
            curr = q.pop()
            comp.append(curr)
            for e in curr.link_edges:
                ov = e.other_vert(curr)
                if ov.index not in visited:
                    visited.add(ov.index)
                    q.append(ov)
        islands.append(comp)

    islands.sort(key=lambda c: -len(c))
    small_verts = []
    for isl in islands[1:]:
        if len(isl) < 950:
            small_verts.extend(isl)
    if small_verts:
        bmesh.ops.delete(bm, geom=small_verts, context='VERTS')

    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()
    print(f"  [CLEAN MESH] Removidos {len(del_indices)} verts escuros no chao + {len(small_verts)} verts de ilhas soltas! Restam {len(mesh_obj.data.vertices)} verts.")


def smoothstep_np(edge0, edge1, x):
    t = np.clip((x - edge0) / max(1e-6, (edge1 - edge0)), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def topological_diffuse(mesh_obj, field, iterations=6, alpha=0.50):
    me = mesh_obj.data
    N = len(me.vertices)
    n_edges = len(me.edges)
    ev = np.empty(n_edges * 2, dtype=np.int32)
    me.edges.foreach_get("vertices", ev)
    e0, e1 = ev[0::2], ev[1::2]
    deg = np.zeros(N, dtype=np.float32)
    np.add.at(deg, e0, 1.0)
    np.add.at(deg, e1, 1.0)
    deg = np.maximum(deg, 1.0)
    out = field.astype(np.float32).copy()
    for _ in range(iterations):
        acc = np.zeros(N, dtype=np.float32)
        np.add.at(acc, e0, out[e1])
        np.add.at(acc, e1, out[e0])
        out = (1.0 - alpha) * out + alpha * (acc / deg)
    return out


def rig_hero_male_surgical(mesh_obj):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_TPOSE_FBX)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new_objs if o.type == 'ARMATURE'), None)
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    bpy.context.view_layer.update()

    co = get_world_coords_np(mesh_obj)
    rgb = sample_vertex_albedo_rgb(mesh_obj)
    luma = 0.299 * rgb[:, 0] + 0.587 * rgb[:, 1] + 0.114 * rgb[:, 2]

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones
    mw = arm.matrix_world
    mw_inv = mw.inverted()
    mw3_inv = mw.to_3x3().inverted()

    def rotate_bone_towards_world_point(bone_name, target_dir_point_w):
        """Rotaciona puramente a sub-árvore do osso ao redor de b.head (preservando 100% os comprimentos Mixamo!)."""
        b = eb.get(bone_name)
        if not b:
            return
        head_w = mw @ b.head
        tail_w = mw @ b.tail
        cur_dir = (tail_w - head_w)
        tgt_dir = (target_dir_point_w - head_w)
        if cur_dir.length < 1e-5 or tgt_dir.length < 1e-5:
            return
        rot_w = cur_dir.normalized().rotation_difference(tgt_dir.normalized()).to_matrix()
        rot_local = mw3_inv @ rot_w @ mw.to_3x3()
        rotate_bone_subtree(eb, bone_name, b.head.copy(), rot_local)

    # Alinha Braço, Antebraço e Mão Esquerda (+X) e Direita (-X) por ROTAÇÃO PURA dentro da anatomia 3D da malha!
    rotate_bone_towards_world_point("mixamorig:LeftArm", mathutils.Vector((0.340, -0.010, 1.326)))
    rotate_bone_towards_world_point("mixamorig:LeftForeArm", mathutils.Vector((0.460, -0.220, 1.442)))
    rotate_bone_towards_world_point("mixamorig:LeftHand", mathutils.Vector((0.520, -0.280, 1.510)))

    rotate_bone_towards_world_point("mixamorig:RightArm", mathutils.Vector((-0.340, -0.010, 1.326)))
    rotate_bone_towards_world_point("mixamorig:RightForeArm", mathutils.Vector((-0.460, -0.220, 1.442)))
    rotate_bone_towards_world_point("mixamorig:RightHand", mathutils.Vector((-0.520, -0.280, 1.510)))

    # 7 cadeias sincronizadas de 3 ossos para o Manto de Dreads (Dread_01..07, filhos de mixamorig:Head)
    # -> Peso calculado puramente pela altura Z (coeso em 100% da largura X), garantindo 0 enrosco entre mechas!
    dread_bone_names = []
    head_eb = eb.get("mixamorig:Head")
    if head_eb:
        x_spread = np.linspace(-0.24, 0.24, 7)
        pts_z = [1.56, 1.30, 1.04, 0.78]
        pts_y = [0.22, 0.30, 0.36, 0.38]
        for ci, x_val in enumerate(x_spread):
            parent_b = head_eb
            for s in range(3):
                bname = f"Dread_{ci+1:02d}_{s+1:02d}"
                nb = eb.new(bname)
                nb.head = mw_inv @ mathutils.Vector((float(x_val), pts_y[s], pts_z[s]))
                nb.tail = mw_inv @ mathutils.Vector((float(x_val), pts_y[s + 1], pts_z[s + 1]))
                nb.parent = parent_b
                nb.use_connect = (s > 0)
                parent_b = nb
                dread_bone_names.append(bname)

    bpy.ops.object.mode_set(mode='OBJECT')

    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_NAME')

    N = len(co)
    abs_x = np.abs(co[:, 0])
    vx, vy, vz = co[:, 0], co[:, 1], co[:, 2]

    # Máscaras contínuas suavizadas topologicamente (ZERO degrau seco no cotovelo ou na saia!)
    raw_forearm_hand = (abs_x > 0.315) & (vy < -0.035) & (vz > 1.21) & (vz < 1.58)
    forearm_hand_mask = topological_diffuse(mesh_obj, raw_forearm_hand, iterations=5, alpha=0.45)
    # Garante que o tronco central e costas nunca recebam peso de antebraço/mão
    forearm_hand_mask = np.where((abs_x < 0.26) | (vy > 0.04) | (vz < 1.16), 0.0, forearm_hand_mask)

    raw_strict_hand = raw_forearm_hand & ((abs_x > 0.43) | ((vy < -0.17) & (vz > 1.36)))
    strict_hand_mask = topological_diffuse(mesh_obj, raw_strict_hand, iterations=3, alpha=0.40)
    strict_hand_mask = np.where((abs_x < 0.37) | (vy > -0.09), 0.0, strict_hand_mask)

    raw_dread = (
        ((vz > 0.72) & (vy > 0.10) & (luma < 0.34) & (~raw_forearm_hand))
        | ((vz > 0.72) & (vy > 0.24) & (~raw_forearm_hand))
        | ((vz > 1.54) & (vy > -0.05) & (luma < 0.35))
    )
    dread_mask = topological_diffuse(mesh_obj, raw_dread, iterations=6, alpha=0.45)
    # Corta qualquer vazamento de dread no peito, rosto frontal, mãos ou saia baixa
    dread_mask = np.where((vy < 0.08) | (vz < 0.68) | (raw_forearm_hand), 0.0, dread_mask)

    is_hanging_sleeve = (abs_x > 0.235) & (vz >= 0.74) & (vz <= 1.26) & (dread_mask < 0.15) & (forearm_hand_mask < 0.25)

    BODY_BONES = [
        "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2",
        "mixamorig:Neck", "mixamorig:Head",
        "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
        "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
        "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
        "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
    ]
    all_bones = BODY_BONES + dread_bone_names

    bone_segs = []
    for bname in all_bones:
        b = arm.data.bones.get(bname)
        if not b:
            continue
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float32)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float32)
        vg = mesh_obj.vertex_groups.get(bname) or mesh_obj.vertex_groups.new(name=bname)
        bone_segs.append((bname, h, t, vg))

    B = len(bone_segs)
    b_index = {bname: i for i, (bname, _, _, _) in enumerate(bone_segs)}
    weights = np.zeros((N, B), dtype=np.float32)

    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)

    dists = np.zeros((N, B), dtype=np.float32)
    for bi, (bname, h, t, _) in enumerate(bone_segs):
        ab = t - h
        ab_len2 = float(np.dot(ab, ab)) + 1e-8
        ap = co - h
        u = np.clip(np.sum(ap * ab, axis=1) / ab_len2, 0.0, 1.0)
        closest = h + u[:, None] * ab[None, :]
        dists[:, bi] = np.sqrt(np.sum((co - closest) ** 2, axis=1))

    for bi, (bname, h, t, _) in enumerate(bone_segs):
        d = dists[:, bi].copy()
        is_left = "Left" in bname
        is_right = "Right" in bname
        is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
        is_upper_arm = bname in ("mixamorig:LeftArm", "mixamorig:RightArm")
        is_forearm_or_hand = any(k in bname for k in ("ForeArm", "Hand"))
        is_shoulder = "Shoulder" in bname
        is_dread = bname.startswith("Dread_")

        if is_dread:
            below_head = smoothstep_np(1.56, 1.36, vz)
            # Usa distância horizontal suave + altura Z para que mechas vizinhas compartilhem movimento 100% coeso
            mid_z = 0.5 * (h[2] + t[2])
            mid_x = 0.5 * (h[0] + t[0])
            d_cohesive = np.sqrt(((vz - mid_z) / 0.16) ** 2 + ((vx - mid_x) / 0.22) ** 2)
            weights[:, bi] = dread_mask * below_head * np.exp(-(d_cohesive ** 2))
            continue

        # Penalidade suave de lado oposto (muito suave na saia Z=0.25..0.95 para zero estiramento entre as pernas na corrida!)
        in_skirt_band = (vz > 0.25) & (vz < 0.96)
        leg_opp_mult = np.where(in_skirt_band, 1.15, 3.8)
        if is_left:
            opp = np.maximum(0.0, -vx)
            d = d + opp * (leg_opp_mult if is_leg else 14.0)
        elif is_right:
            opp = np.maximum(0.0, vx)
            d = d + opp * (leg_opp_mult if is_leg else 14.0)

        if is_shoulder:
            valid_sh = (abs_x >= 0.06) & (abs_x <= 0.25) & (vz >= 1.34) & (vz <= 1.56) & (~is_hanging_sleeve)
            w = np.where(valid_sh, np.exp(-((d / 0.065) ** 2)), 0.0) * (1.0 - forearm_hand_mask) * (1.0 - dread_mask)
            weights[:, bi] = w
            continue

        if is_forearm_or_hand:
            same_side = (vx > 0.0) if is_left else (vx < 0.0)
            w_base = np.exp(-((d / 0.075) ** 2)) * forearm_hand_mask * (1.0 - dread_mask)
            if "Hand" in bname:
                w = np.where(same_side, w_base * (1.0 - strict_hand_mask) + 2.2 * strict_hand_mask, 0.0)
            else:
                w = np.where(same_side, w_base * (1.0 - 0.75 * strict_hand_mask), 0.0)
            weights[:, bi] = w
            continue

        if is_upper_arm:
            same_side = (vx > 0.0) if is_left else (vx < 0.0)
            in_torso_core = (abs_x < 0.21) & (vz < 1.32)
            valid_ua = same_side & (~in_torso_core) & (vz > 0.72)
            d_sleeve = np.where(is_hanging_sleeve, np.maximum(0.04, np.abs(abs_x - 0.33)), d)
            w = np.where(valid_ua, np.exp(-((d_sleeve / 0.095) ** 2)), 0.0) * (1.0 - dread_mask) * (1.0 - strict_hand_mask)
            weights[:, bi] = w
            continue

        if is_leg:
            valid_leg = (vz < hips_z + 0.06) & (~is_hanging_sleeve)
            d = d + np.maximum(0.0, vz - hips_z) * 5.0
            # Na saia (Z = 0.25..0.92), usa sigma amplo (0.145) para transição sedosa entre perna esquerda e direita!
            sigma_leg = np.where((vz > 0.25) & (vz < 0.92), 0.145, 0.080)
            w = np.where(valid_leg, np.exp(-((d / sigma_leg) ** 2)), 0.0) * (1.0 - dread_mask) * (1.0 - forearm_hand_mask)
            weights[:, bi] = w
            continue

        if bname == "mixamorig:Head":
            d_hd = np.where(vz > (neck_z + 0.03), d * 0.45, d)
            w = np.where(vz > 1.32, np.exp(-((d_hd / 0.12) ** 2)), 0.0) * (1.0 - forearm_hand_mask) * (1.0 - is_hanging_sleeve.astype(np.float32))
            weights[:, bi] = w
            continue

        # Coluna (Hips, Spine, Spine1, Spine2, Neck):
        d_sp = np.where(is_hanging_sleeve & (abs_x > 0.28), d + 0.16, d)
        # Hips ajuda a estabilizar o centro da saia (|X| < 0.14, Z = 0.35..0.95) para não rasgar entre as coxas
        if bname == "mixamorig:Hips":
            d_sp = np.where((abs_x < 0.13) & (vz > 0.35) & (vz < 0.95), d_sp * 0.72, d_sp)
        free_dread_factor = dread_mask * smoothstep_np(0.18, 0.26, vy) * smoothstep_np(1.50, 1.32, vz)
        w = np.exp(-((d_sp / 0.105) ** 2)) * (1.0 - forearm_hand_mask) * (1.0 - free_dread_factor)
        weights[:, bi] = w

    w_sum = np.sum(weights, axis=1, keepdims=True)
    zero_mask = w_sum[:, 0] < 1e-7
    if np.any(zero_mask):
        idx_spine2 = b_index["mixamorig:Spine2"]
        idx_head = b_index["mixamorig:Head"]
        for vi in np.where(zero_mask)[0]:
            if dread_mask[vi] > 0.4:
                weights[vi, b_index["Dread_01_02"]] = 1.0
            elif vz[vi] > 1.50:
                weights[vi, idx_head] = 1.0
            else:
                weights[vi, idx_spine2] = 1.0
        w_sum = np.sum(weights, axis=1, keepdims=True)

    weights /= np.maximum(w_sum, 1e-8)

    # Difusão topológica leve de 2 passes, seguida de blindagem estrita para que Mãos NUNCA recebam Shoulder/Spine e Dreads NUNCA recebam Arm/Leg!
    for bi in range(B):
        weights[:, bi] = topological_diffuse(mesh_obj, weights[:, bi], iterations=2, alpha=0.32)
        bname = bone_segs[bi][0]
        if "Shoulder" in bname or "Spine" in bname or "Hips" in bname or "Neck" in bname or "Head" in bname or bname.startswith("Dread_"):
            weights[:, bi] = np.where(raw_forearm_hand, 0.0, weights[:, bi])
        if bname in ("mixamorig:LeftArm", "mixamorig:RightArm"):
            weights[:, bi] = np.where(raw_strict_hand | raw_dread | ((vy < -0.10) & (vz > 1.24)), 0.0, weights[:, bi])
        if any(k in bname for k in ("ForeArm", "Hand", "UpLeg", "Leg", "Foot", "ToeBase", "Shoulder")):
            weights[:, bi] = np.where(raw_dread, 0.0, weights[:, bi])
        if bname.startswith("Dread_"):
            weights[:, bi] = np.where((vy < 0.08) | (vz < 0.68), 0.0, weights[:, bi])

    weights /= np.maximum(np.sum(weights, axis=1, keepdims=True), 1e-8)

    top_idx = np.argpartition(-weights, 4, axis=1)[:, :4]
    row_idx = np.arange(N)[:, None]
    top_w = weights[row_idx, top_idx]
    top_w /= np.maximum(np.sum(top_w, axis=1, keepdims=True), 1e-8)

    for vi in range(N):
        for slot in range(4):
            bi = int(top_idx[vi, slot])
            wval = float(top_w[vi, slot])
            if wval > 0.002:
                bone_segs[bi][3].add([vi], wval, 'REPLACE')

    return arm


def render_3pose_diagnostic(mesh_obj, arm_obj):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 640
    scene.render.resolution_y = 760
    world = bpy.data.worlds.new("Diag3World")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.12, 0.16, 0.22, 1.0)

    bpy.ops.object.light_add(type='SUN', location=(2, -3, 4), rotation=(math.radians(50), 0, math.radians(20)))
    l1 = bpy.context.active_object; l1.data.energy = 3.5
    bpy.ops.object.light_add(type='SUN', location=(-2, 3, 3), rotation=(math.radians(50), 0, math.radians(-150)))
    l2 = bpy.context.active_object; l2.data.energy = 2.2

    bpy.ops.object.camera_add(location=(0.0, -3.2, 0.96), rotation=(math.radians(90), 0, 0))
    cam = bpy.context.active_object
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 2.05
    scene.camera = cam

    def reset_pose():
        for pb in arm_obj.pose.bones:
            pb.matrix_basis = mathutils.Matrix.Identity(4)

    # 1. Frente com antebraços abaixados (Idle)
    reset_pose()
    for bname, rx_deg in [("mixamorig:LeftForeArm", 42.0), ("mixamorig:RightForeArm", 42.0)]:
        pb = arm_obj.pose.bones.get(bname)
        if pb:
            pb.rotation_mode = 'XYZ'
            pb.rotation_euler.x = math.radians(rx_deg)
    cam.location = (0.0, -3.2, 0.96)
    cam.rotation_euler = (math.radians(90), 0, 0)
    p1 = DIAG_RENDER.replace(".png", "_1_front_idle.png")
    scene.render.filepath = p1
    bpy.ops.render.render(write_still=True)

    # 2. Perfil em Corrida
    reset_pose()
    pose_rots = [
        ("mixamorig:LeftUpLeg", 28.0, 0, 0),
        ("mixamorig:LeftLeg", -24.0, 0, 0),
        ("mixamorig:RightUpLeg", -24.0, 0, 0),
        ("mixamorig:RightLeg", -28.0, 0, 0),
        ("mixamorig:LeftArm", 18.0, 0, 0),
        ("mixamorig:RightArm", -18.0, 0, 0),
        ("mixamorig:LeftForeArm", 32.0, 0, 0),
        ("mixamorig:RightForeArm", 32.0, 0, 0),
        ("Dread_01_01", 8.0, 0, 0),
        ("Dread_01_02", 7.0, 0, 0),
        ("Dread_01_03", 6.0, 0, 0),
    ]
    for bname, rx, ry, rz in pose_rots:
        pb = arm_obj.pose.bones.get(bname)
        if pb:
            pb.rotation_mode = 'XYZ'
            pb.rotation_euler = (math.radians(rx), math.radians(ry), math.radians(rz))
    cam.location = (3.2, 0.0, 0.96)
    cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    p2 = DIAG_RENDER.replace(".png", "_2_side_run.png")
    scene.render.filepath = p2
    bpy.ops.render.render(write_still=True)

    # 3. Costas
    reset_pose()
    cam.location = (0.0, 3.2, 0.96)
    cam.rotation_euler = (math.radians(90), 0, math.radians(180))
    p3 = DIAG_RENDER.replace(".png", "_3_back_clean.png")
    scene.render.filepath = p3
    bpy.ops.render.render(write_still=True)

    reset_pose()
    for o in (l1, l2, cam):
        bpy.data.objects.remove(o, do_unlink=True)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    out_tex_dir = os.path.join(CHAR_RES_DIR, "Textures", "RosterPBR")
    with tempfile.TemporaryDirectory() as tmp_dir:
        em_path = import_source_glb(SRC_ZIP, tmp_dir)
        mesh_obj = join_and_clean_hero_mesh("Hero_Male_Base", 32000)
        clean_floor_tentacles_and_floating_islands(mesh_obj)
        export_clean_pbr_textures(mesh_obj, out_tex_dir, "Hero_Male_Base", extra_emissive_path=em_path)
        arm_obj = rig_hero_male_surgical(mesh_obj)
        render_3pose_diagnostic(mesh_obj, arm_obj)

        bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
        bpy.ops.export_scene.fbx(
            filepath=OUT_FBX,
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
        print(f"[HERO_MALE_FIXED_V2] FBX={OUT_FBX} ({os.path.getsize(OUT_FBX)/1024/1024:.2f} MB)")


if __name__ == "__main__":
    main()
