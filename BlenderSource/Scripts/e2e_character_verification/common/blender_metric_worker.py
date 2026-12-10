"""Headless Blender 4.0.2 3D metric extractor (anim_offset=0.0, all 204 frames, mesh/weights/stretch/IK).

Dual-mode file:
- Imported by Python E2E host: calls `run_blender_metrics(repo_root, class_specs)` which runs
  `/usr/bin/blender --background --factory-startup --python <this_file> -- ...` in memory-safe batches.
- Executed inside Blender: performs full 3D metric extraction and writes JSON to `--out`.
"""

import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
from typing import Any, Dict, List

BLENDER_BIN = "/usr/bin/blender"
BATCH_SIZE = 4  # Caps RSS ~320 MB while amortizing Blender startup across 4 classes


def _run_inside_blender() -> int:
    import bpy
    import bmesh
    import numpy as np
    from mathutils import Vector

    argv = sys.argv
    if "--" not in argv:
        raise RuntimeError("Missing '--' arguments for blender_metric_worker.")
    args = argv[argv.index("--") + 1 :]
    cfg_path = ""
    out_path = ""
    for i in range(0, len(args), 2):
        if args[i] == "--config":
            cfg_path = args[i + 1]
        elif args[i] == "--out":
            out_path = args[i + 1]

    with open(cfg_path, "r", encoding="utf-8") as f:
        jobs = json.load(f)

    def bl_to_unity(v: Vector):
        return [-float(v.x), float(v.z), -float(v.y)]

    def rot_angle_deg(q1, q2) -> float:
        d = min(1.0, abs(float(q1.dot(q2))))
        return math.degrees(2.0 * math.acos(d))

    def bone_angle_3pt(a: Vector, b: Vector, c: Vector) -> float:
        v1 = (a - b)
        v2 = (c - b)
        if v1.length < 1e-6 or v2.length < 1e-6:
            return 180.0
        return math.degrees(v1.angle(v2))

    def extract_one(job: Dict[str, Any]) -> Dict[str, Any]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        model_fbx = job["model_fbx"]
        idle_fbx = job["idle_fbx"]

        bpy.ops.import_scene.fbx(filepath=model_fbx, anim_offset=0.0)
        m_arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        m_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        if not m_arms or not m_meshes:
            return {"error": f"Failed to import model armature/mesh from {model_fbx}"}
        m_arm = m_arms[0]
        # Primary character mesh = largest vertex count
        m_mesh = max(m_meshes, key=lambda o: len(o.data.vertices))

        bpy.ops.import_scene.fbx(filepath=idle_fbx, anim_offset=0.0)
        a_arms = [o for o in bpy.data.objects if o.type == "ARMATURE" and o != m_arm]
        if not a_arms or not a_arms[0].animation_data or not a_arms[0].animation_data.action:
            return {"error": f"Failed to import idle action from {idle_fbx}"}
        a_arm = a_arms[0]
        idle_arm_scale = float(a_arm.scale[0])
        act = a_arm.animation_data.action

        # Cleanly remove temporary animation armature and bind action to model armature
        for o in list(bpy.data.objects):
            if o not in (m_arm, m_mesh) and o not in m_meshes:
                bpy.data.objects.remove(o, do_unlink=True)

        # Extract rest geometry & bone weights BEFORE binding action
        bpy.context.view_layer.update()
        mw_arm = m_arm.matrix_world.copy()
        mw_mesh = m_mesh.matrix_world.copy()

        mesh_data = m_mesh.data
        n_verts = len(mesh_data.vertices)
        rest_co = np.empty((n_verts, 3), dtype=np.float64)
        nan_verts = 0
        for i, v in enumerate(mesh_data.vertices):
            wc = mw_mesh @ v.co
            if not (math.isfinite(wc.x) and math.isfinite(wc.y) and math.isfinite(wc.z)):
                nan_verts += 1
                rest_co[i] = (0.0, 0.0, 0.0)
            else:
                rest_co[i] = (wc.x, wc.y, wc.z)

        # Topology via bmesh
        bm = bmesh.new()
        bm.from_mesh(mesh_data)
        bm.edges.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        total_edges = len(bm.edges)
        nm_edges = sum(1 for e in bm.edges if not e.is_manifold)
        nm_ratio_pct = (100.0 * nm_edges / total_edges) if total_edges > 0 else 0.0
        tri_count = sum(max(0, len(f.verts) - 2) for f in bm.faces)
        # Signed volume in world coordinates
        bmesh.ops.transform(bm, matrix=mw_mesh, verts=bm.verts)
        signed_vol = float(bm.calc_volume(signed=True))
        edge_pairs = np.array([(e.verts[0].index, e.verts[1].index) for e in bm.edges], dtype=np.int32)
        bm.free()

        rest_edge_vecs = rest_co[edge_pairs[:, 1]] - rest_co[edge_pairs[:, 0]]
        rest_edge_lens = np.linalg.norm(rest_edge_vecs, axis=1)
        valid_edge_mask = rest_edge_lens > 1e-4

        # Combine world-space vertices across ALL mesh objects for multi-mesh bounding envelope & rear spike checks
        mesh_object_count = len(m_meshes)
        if mesh_object_count == 1:
            all_rest_co = rest_co
        else:
            extra_pts = [rest_co]
            for mo in m_meshes:
                if mo == m_mesh:
                    continue
                mw_o = mo.matrix_world.copy()
                nv_o = len(mo.data.vertices)
                if nv_o == 0:
                    continue
                co_o = np.empty((nv_o, 3), dtype=np.float64)
                for idx_o, v_o in enumerate(mo.data.vertices):
                    wc_o = mw_o @ v_o.co
                    if math.isfinite(wc_o.x) and math.isfinite(wc_o.y) and math.isfinite(wc_o.z):
                        co_o[idx_o] = (wc_o.x, wc_o.y, wc_o.z)
                    else:
                        co_o[idx_o] = (0.0, 0.0, 0.0)
                extra_pts.append(co_o)
            all_rest_co = np.vstack(extra_pts)

        rest_min = all_rest_co.min(axis=0)
        rest_max = all_rest_co.max(axis=0)
        rest_size = rest_max - rest_min
        back_y_max_minus_p99 = float(rest_max[1] - np.percentile(all_rest_co[:, 1], 99)) if all_rest_co.shape[0] > 0 else 0.0

        # Rest bone helper
        def bw_head_tail(bname: str):
            b = m_arm.data.bones.get(bname)
            if b is None:
                return Vector((0, 0, 0)), Vector((0, 0, 0))
            return mw_arm @ b.head_local, mw_arm @ b.tail_local

        hips_r, _ = bw_head_tail("mixamorig:Hips")
        neck_r, _ = bw_head_tail("mixamorig:Neck")
        lu_r, _ = bw_head_tail("mixamorig:LeftUpLeg")
        ru_r, _ = bw_head_tail("mixamorig:RightUpLeg")
        lk_r, _ = bw_head_tail("mixamorig:LeftLeg")
        rk_r, _ = bw_head_tail("mixamorig:RightLeg")
        ls_r, ls_rt = bw_head_tail("mixamorig:LeftArm")
        rs_r, rs_rt = bw_head_tail("mixamorig:RightArm")
        lfa_r, lfa_rt = bw_head_tail("mixamorig:LeftForeArm")
        rfa_r, rfa_rt = bw_head_tail("mixamorig:RightForeArm")
        lh_r, _ = bw_head_tail("mixamorig:LeftHand")
        rh_r, _ = bw_head_tail("mixamorig:RightHand")

        knee_z_r = 0.5 * (lk_r.z + rk_r.z)
        shoulder_z_r = 0.5 * (ls_r.z + rs_r.z)

        # Rest baselines (canonical Mixamo rest offsets)
        rest_lean = math.degrees(math.atan2(-(neck_r.y - hips_r.y), neck_r.z - hips_r.z))
        rest_hyaw = math.degrees(math.atan2((lu_r - ru_r).y, (lu_r - ru_r).x))
        rest_s2yaw = math.degrees(math.atan2((ls_r - rs_r).y, (ls_r - rs_r).x))
        s2_b = m_arm.data.bones.get("mixamorig:Spine2")
        s2_rest_m = (mw_arm.to_3x3() @ s2_b.matrix_local.to_3x3()) if s2_b else None
        s2_fwd_r = (s2_rest_m @ Vector((0, 0, 1))).normalized() if s2_rest_m else Vector((0, -1, 0))
        rest_s2_pitch = math.degrees(math.asin(max(-1.0, min(1.0, s2_fwd_r.z))))

        # T-Pose arm symmetry
        la_dir = (ls_rt - ls_r).normalized()
        ra_dir = (rs_rt - rs_r).normalized()
        lfa_dir = (lfa_rt - lfa_r).normalized()
        rfa_dir = (rfa_rt - rfa_r).normalized()
        la_elev = math.degrees(math.asin(max(-1.0, min(1.0, la_dir.z))))
        ra_elev = math.degrees(math.asin(max(-1.0, min(1.0, ra_dir.z))))
        lfa_elev = math.degrees(math.asin(max(-1.0, min(1.0, lfa_dir.z))))
        rfa_elev = math.degrees(math.asin(max(-1.0, min(1.0, rfa_dir.z))))
        tpose_arm_sym_deg = abs(la_elev - ra_elev)
        tpose_forearm_sym_deg = abs(lfa_elev - rfa_elev)

        # Vertex group weights analysis
        vg_names = {vg.index: vg.name for vg in m_mesh.vertex_groups}
        left_leg_groups = {i for i, n in vg_names.items() if any(k in n for k in ("LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToe"))}
        right_leg_groups = {i for i, n in vg_names.items() if any(k in n for k in ("RightUpLeg", "RightLeg", "RightFoot", "RightToe"))}
        arm_groups = {
            i for i, n in vg_names.items()
            if any(k in n for k in ("Shoulder", "Arm", "ForeArm", "Hand"))
        }
        arm_only_groups = {
            i for i, n in vg_names.items()
            if any(k in n for k in ("LeftArm", "RightArm", "ForeArm", "Hand"))
        }
        lhand_groups = {i for i, n in vg_names.items() if "LeftHand" in n}
        rhand_groups = {i for i, n in vg_names.items() if "RightHand" in n}
        forearm_groups = {i for i, n in vg_names.items() if "ForeArm" in n}
        lfoot_groups = {i for i, n in vg_names.items() if any(k in n for k in ("LeftFoot", "LeftToe"))}
        rfoot_groups = {i for i, n in vg_names.items() if any(k in n for k in ("RightFoot", "RightToe"))}

        head_zone_total = 0
        head_arm_bleed_verts = 0
        dual_leg_severe_verts = 0
        dual_leg_hard_verts = 0
        back_cloak_leg_pull_verts = 0
        upper_back_leg_pull_verts = 0
        back_arm_bleed_verts = 0
        back_arm_hard_bleed_verts = 0
        lhand_verts = 0
        rhand_verts = 0
        rhand_max_dist = 0.0
        rhand_gt_25 = 0
        lhand_max_dist = 0.0
        lhand_gt_25 = 0
        orphan_verts = 0
        max_wsum_err = 0.0

        arm_vert_mask = np.zeros(n_verts, dtype=bool)
        hand_vert_mask = np.zeros(n_verts, dtype=bool)
        lower_body_mask = np.zeros(n_verts, dtype=bool)
        lfoot_vert_mask = np.zeros(n_verts, dtype=bool)
        rfoot_vert_mask = np.zeros(n_verts, dtype=bool)

        for i, v in enumerate(mesh_data.vertices):
            w_ll = w_rl = w_arm = w_arm_only = w_lh = w_rh = w_fa = w_lf = w_rf = w_tot = 0.0
            for g in v.groups:
                w = g.weight
                gid = g.group
                w_tot += w
                if gid in left_leg_groups:
                    w_ll += w
                if gid in right_leg_groups:
                    w_rl += w
                if gid in arm_groups:
                    w_arm += w
                if gid in arm_only_groups:
                    w_arm_only += w
                if gid in lhand_groups:
                    w_lh += w
                if gid in rhand_groups:
                    w_rh += w
                if gid in forearm_groups:
                    w_fa += w
                if gid in lfoot_groups:
                    w_lf += w
                if gid in rfoot_groups:
                    w_rf += w

            if w_tot < 1e-4:
                orphan_verts += 1
            else:
                err = abs(w_tot - 1.0)
                if err > max_wsum_err:
                    max_wsum_err = err

            vx, vy, vz = float(rest_co[i, 0]), float(rest_co[i, 1]), float(rest_co[i, 2])
            if w_arm_only >= 0.50:
                arm_vert_mask[i] = True
            if (w_lh + w_rh + w_fa) >= 0.35:
                hand_vert_mask[i] = True
            if (w_ll + w_rl) >= 0.25 or vz < hips_r.z:
                lower_body_mask[i] = True
            if w_lf >= 0.40:
                lfoot_vert_mask[i] = True
            if w_rf >= 0.40:
                rfoot_vert_mask[i] = True

            # Anatomical head-column box (0.150 x 0.180 m) excludes tall pauldrons/backpacks while catching all head bleed
            if (
                vz > neck_r.z + 0.04
                and abs(vx - neck_r.x) < 0.150
                and abs(vy - neck_r.y) < 0.180
            ):
                head_zone_total += 1
                if w_arm >= 0.05:
                    head_arm_bleed_verts += 1
            if min(w_ll, w_rl) >= 0.25:
                dual_leg_severe_verts += 1
            if min(w_ll, w_rl) >= 0.35:
                dual_leg_hard_verts += 1
            # Back-cloak leg pull (hybrid_A): excludes anatomical buttocks/hamstrings via interpolated thigh centerlines
            if vz > knee_z_r and (w_ll + w_rl) >= 0.20:
                dy_hips = vy - hips_r.y
                tl = max(0.0, min(1.0, (vz - lk_r.z) / max(1e-5, lu_r.z - lk_r.z)))
                tr = max(0.0, min(1.0, (vz - rk_r.z) / max(1e-5, ru_r.z - rk_r.z)))
                lx = lk_r.x + tl * (lu_r.x - lk_r.x)
                ly = lk_r.y + tl * (lu_r.y - lk_r.y)
                rx = rk_r.x + tr * (ru_r.x - rk_r.x)
                ry = rk_r.y + tr * (ru_r.y - rk_r.y)
                dl_xy = math.hypot(vx - lx, vy - ly)
                dr_xy = math.hypot(vx - rx, vy - ry)
                d_leg_xy = min(dl_xy, dr_xy)
                nearest_leg_y = ly if dl_xy <= dr_xy else ry
                behind_leg_y = vy - nearest_leg_y
                is_back_cloak = (
                    (behind_leg_y > 0.13 and d_leg_xy > 0.15 and dy_hips > 0.16)
                    or (vz > hips_r.z + 0.06 and dy_hips > 0.13)
                    or (abs(vx) < 0.038 and dy_hips > 0.12 and vz < hips_r.z - 0.10)
                )
                if is_back_cloak:
                    back_cloak_leg_pull_verts += 1
            if vy > hips_r.y + 0.12 and vz > shoulder_z_r - 0.10 and (w_ll + w_rl) >= 0.10:
                upper_back_leg_pull_verts += 1
            if vy > hips_r.y + 0.06 and abs(vx) < 0.26 and vz < shoulder_z_r:
                if w_arm_only >= 0.10:
                    back_arm_bleed_verts += 1
                if w_arm_only >= 0.35:
                    back_arm_hard_bleed_verts += 1
            if w_lh >= 0.25:
                lhand_verts += 1
                dl = math.sqrt((vx - lh_r.x) ** 2 + (vy - lh_r.y) ** 2 + (vz - lh_r.z) ** 2)
                if dl > lhand_max_dist:
                    lhand_max_dist = dl
                if dl > 0.25:
                    lhand_gt_25 += 1
            if w_rh >= 0.25:
                rhand_verts += 1
                dr = math.sqrt((vx - rh_r.x) ** 2 + (vy - rh_r.y) ** 2 + (vz - rh_r.z) ** 2)
                if dr > rhand_max_dist:
                    rhand_max_dist = dr
                if dr > 0.25:
                    rhand_gt_25 += 1

        head_arm_bleed_pct = (100.0 * head_arm_bleed_verts / head_zone_total) if head_zone_total > 0 else 0.0

        # Bilateral rest symmetry on back torso/cloth/fixture verts (exclude T-pose arms so +2.28 deg Mixamo arm yaw doesn't skew X)
        back_mask = (~arm_vert_mask) & (rest_co[:, 1] > hips_r.y + 0.02) & (rest_co[:, 2] > knee_z_r) & (rest_co[:, 2] < neck_r.z)
        if back_mask.any():
            bx = rest_co[back_mask, 0]
            bilateral_back_cx = float(bx.mean())
            bilateral_back_asym = float(abs(bx.max() + bx.min()))
        else:
            bilateral_back_cx = 0.0
            bilateral_back_asym = 0.0

        # Edge subset masks for hand and lower-body stretch checks
        hand_edge_mask = valid_edge_mask & (hand_vert_mask[edge_pairs[:, 0]] | hand_vert_mask[edge_pairs[:, 1]])
        lower_edge_mask = valid_edge_mask & (lower_body_mask[edge_pairs[:, 0]] | lower_body_mask[edge_pairs[:, 1]])

        # Bind action to model armature
        m_arm.animation_data_create()
        m_arm.animation_data.action = act
        act_start = float(act.frame_range[0])
        act_end = float(act.frame_range[1])

        # Record rest pose bone local quaternions (identity in pose space!)
        all_pbone_names = [pb.name for pb in m_arm.pose.bones]

        def snapshot_bone_quats():
            return {n: m_arm.pose.bones[n].rotation_quaternion.copy() for n in all_pbone_names}

        def pw_head_tail_mat(bname: str):
            pb = m_arm.pose.bones.get(bname)
            if pb is None:
                return Vector((0, 0, 0)), Vector((0, 0, 0)), None
            return mw_arm @ pb.head, mw_arm @ pb.tail, (mw_arm.to_3x3() @ pb.matrix.to_3x3())

        # Check Frame 0 if action has keys <= 0.1
        f0_max_diff_deg = None
        if act_start <= 0.1:
            bpy.context.scene.frame_set(0)
            bpy.context.view_layer.update()
            f0_q = snapshot_bone_quats()
            f0_max_diff_deg = max(
                rot_angle_deg(q, q.Identity() if hasattr(q, "Identity") else m_arm.pose.bones[n].rotation_quaternion.__class__((1, 0, 0, 0)))
                for n, q in f0_q.items()
            )

        # Evaluate ALL 204 frames [1..204]
        frames_eval = list(range(1, 205))
        n_f = len(frames_eval)
        hips_x_cm = []
        head_x_cm = []
        hips_yaw_d = []
        s2_yaw_d = []
        spine_twist = []
        hips_roll = []
        sh_roll = []
        torso_lean_d = []
        torso_lean_abs = []
        s2_pitch_d = []
        s2_pitch_abs = []
        head_pitch = []
        knee_l = []
        knee_r = []
        stance_w = []
        ankle_z_l = []
        ankle_z_r = []

        lf_xyz = np.zeros((n_f, 3), dtype=np.float64)
        rf_xyz = np.zeros((n_f, 3), dtype=np.float64)
        hips_xyz = np.zeros((n_f, 3), dtype=np.float64)
        rh_xyz = np.zeros((n_f, 3), dtype=np.float64)
        lh_xyz = np.zeros((n_f, 3), dtype=np.float64)

        hand_dists = []
        hand_up_dots = []
        r_curls = []
        l_curls = []
        r_all4_curls = []
        l_all4_curls = []
        belly_clump_frames = 0

        quats_by_frame = []
        unity_hand_samples = {}
        sample_hand_frames = set(range(1, 205, 4)) | {1, 68, 102, 103, 136, 204}
        traj_frames = list(range(1, 205, 6))  # 34 frames
        traj_joints = [
            "mixamorig:Hips", "mixamorig:Spine2", "mixamorig:Head",
            "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
            "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
        ]
        traj_data = []

        # Also track per-bone quaternions over 2..204 for multi-bone motion check
        id_quat = m_arm.pose.bones[all_pbone_names[0]].rotation_quaternion.__class__((1, 0, 0, 0))

        for fi, fr in enumerate(frames_eval):
            bpy.context.scene.frame_set(fr)
            bpy.context.view_layer.update()

            qsnap = snapshot_bone_quats()
            quats_by_frame.append(qsnap)

            hp, _, _ = pw_head_tail_mat("mixamorig:Hips")
            nk, _, _ = pw_head_tail_mat("mixamorig:Neck")
            hd, _, hd_m = pw_head_tail_mat("mixamorig:Head")
            _, _, s2_m = pw_head_tail_mat("mixamorig:Spine2")
            lu, _, _ = pw_head_tail_mat("mixamorig:LeftUpLeg")
            ru, _, _ = pw_head_tail_mat("mixamorig:RightUpLeg")
            lk, _, _ = pw_head_tail_mat("mixamorig:LeftLeg")
            rk, _, _ = pw_head_tail_mat("mixamorig:RightLeg")
            lf, _, _ = pw_head_tail_mat("mixamorig:LeftFoot")
            rf, _, _ = pw_head_tail_mat("mixamorig:RightFoot")
            la, _, _ = pw_head_tail_mat("mixamorig:LeftArm")
            ra, _, _ = pw_head_tail_mat("mixamorig:RightArm")
            lh, lht, _ = pw_head_tail_mat("mixamorig:LeftHand")
            rh, rht, _ = pw_head_tail_mat("mixamorig:RightHand")

            hips_xyz[fi] = (hp.x, hp.y, hp.z)
            lf_xyz[fi] = (lf.x, lf.y, lf.z)
            rf_xyz[fi] = (rf.x, rf.y, rf.z)
            rh_xyz[fi] = (rh.x, rh.y, rh.z)
            lh_xyz[fi] = (lh.x, lh.y, lh.z)

            hips_x_cm.append(hp.x * 100.0)
            head_x_cm.append(hd.x * 100.0)
            hy = math.degrees(math.atan2((lu - ru).y, (lu - ru).x)) - rest_hyaw
            sy = math.degrees(math.atan2((la - ra).y, (la - ra).x)) - rest_s2yaw
            hips_yaw_d.append(hy)
            s2_yaw_d.append(sy)
            spine_twist.append(sy - hy)

            # Yaw-invariant roll (using full horizontal Euclidean baseline via math.hypot)
            hips_roll.append(math.degrees(math.atan2(lu.z - ru.z, math.hypot(lu.x - ru.x, lu.y - ru.y) + 1e-6)))
            sh_roll.append(math.degrees(math.atan2(la.z - ra.z, math.hypot(la.x - ra.x, la.y - ra.y) + 1e-6)))

            pl = math.degrees(math.atan2(-(nk.y - hp.y), nk.z - hp.z))
            torso_lean_abs.append(pl)
            torso_lean_d.append(pl - rest_lean)

            s2_fwd = (s2_m @ Vector((0, 0, 1))).normalized()
            s2_p_abs = math.degrees(math.asin(max(-1.0, min(1.0, s2_fwd.z))))
            s2_pitch_abs.append(s2_p_abs)
            s2_pitch_d.append(s2_p_abs - rest_s2_pitch)

            hd_fwd = (hd_m @ Vector((0, 0, 1))).normalized()
            head_pitch.append(math.degrees(math.asin(max(-1.0, min(1.0, hd_fwd.z)))))

            knee_l.append(bone_angle_3pt(lu, lk, lf))
            knee_r.append(bone_angle_3pt(ru, rk, rf))
            stance_w.append(math.sqrt((lf.x - rf.x) ** 2 + (lf.y - rf.y) ** 2))
            ankle_z_l.append(lf.z)
            ankle_z_r.append(rf.z)

            # Phantom grip metrics (on frames >= 2 so Frame-1 T-Pose pop doesn't distort grip metrics)
            if fr >= 2:
                hd_dist = (rh - lh).length
                hand_dists.append(hd_dist)
                rh_up_b = (rht - rh).normalized()
                lh_up_b = (lht - lh).normalized()
                hand_up_dots.append(float(rh_up_b.dot(lh_up_b)))

                def _finger_curl(side_prefix: str, finger: str) -> float:
                    h1, t1, _ = pw_head_tail_mat(f"mixamorig:{side_prefix}Hand{finger}1")
                    h3, t3, _ = pw_head_tail_mat(f"mixamorig:{side_prefix}Hand{finger}3")
                    v1, v3 = (t1 - h1), (t3 - h3)
                    return math.degrees(v1.angle(v3)) if (v1.length > 1e-6 and v3.length > 1e-6) else 0.0

                r_f4 = [_finger_curl("Right", fn) for fn in ("Index", "Middle", "Ring", "Pinky")]
                l_f4 = [_finger_curl("Left", fn) for fn in ("Index", "Middle", "Ring", "Pinky")]
                rc = r_f4[0]
                lc = l_f4[0]
                r_curls.append(rc)
                l_curls.append(lc)
                r_all4_curls.append(sum(r_f4) / 4.0)
                l_all4_curls.append(sum(l_f4) / 4.0)

                # Tight 2H clumped handle pose directly in front of belly/chest
                if hd_dist < 0.24 and max(rc, lc) >= 28.0 and (rh.y < hp.y - 0.06 and lh.y < hp.y - 0.06):
                    belly_clump_frames += 1

            if fr in sample_hand_frames:
                rh_up_b = (rht - rh).normalized()
                lh_up_b = (lht - lh).normalized()
                unity_hand_samples[str(fr)] = {
                    "r_pos": bl_to_unity(rh),
                    "r_up": bl_to_unity(rh_up_b),
                    "l_pos": bl_to_unity(lh),
                    "l_up": bl_to_unity(lh_up_b),
                }

            if fr in traj_frames:
                row = []
                for jn in traj_joints:
                    jh, _, _ = pw_head_tail_mat(jn)
                    row.extend([round(jh.x, 4), round(jh.y, 4), round(jh.z, 4)])
                traj_data.append(row)

        # Rotation jumps & wrap across 1..204
        f1_max_diff_deg = max(rot_angle_deg(q, id_quat) for q in quats_by_frame[0].values())
        f1_f2_max_rot_jump = max(
            rot_angle_deg(quats_by_frame[0][n], quats_by_frame[1][n]) for n in all_pbone_names
        )
        wrap_f1_f204_rot = max(
            rot_angle_deg(quats_by_frame[0][n], quats_by_frame[-1][n]) for n in all_pbone_names
        )
        max_single_step_rot = 0.0
        for fi in range(n_f - 1):
            qa = quats_by_frame[fi]
            qb = quats_by_frame[fi + 1]
            for n in all_pbone_names:
                ang = rot_angle_deg(qa[n], qb[n])
                if ang > max_single_step_rot:
                    max_single_step_rot = ang

        f1_f2_hips_mm = float(np.linalg.norm(hips_xyz[1] - hips_xyz[0]) * 1000.0)
        wrap_f1_f204_hips_mm = float(np.linalg.norm(hips_xyz[-1] - hips_xyz[0]) * 1000.0)

        # Living motion strictly excluding Frame 1 (frames 2..204 -> indices 1..203)
        bone_ranges_excl_f1: Dict[str, float] = {}
        ref_q2 = quats_by_frame[1]
        for n in all_pbone_names:
            # Compute max angular spread from frame 2 AND pairwise against key phase frames
            # Using max angle between any frame in [1..203] and the frame furthest from frame 2 (2-pass diameter!)
            q_list = [quats_by_frame[fi][n] for fi in range(1, n_f)]
            d_from_0 = [rot_angle_deg(q_list[0], q) for q in q_list]
            far_idx = int(np.argmax(d_from_0))
            q_far = q_list[far_idx]
            max_span = max(rot_angle_deg(q_far, q) for q in q_list)
            bone_ranges_excl_f1[n] = max_span

        active_bones_excl_f1 = sum(1 for v in bone_ranges_excl_f1.values() if v > 0.5)
        spine_mot_excl_f1 = max(
            (bone_ranges_excl_f1.get(b, 0.0) for b in ("mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2")),
            default=0.0,
        )
        head_mot_excl_f1 = max(
            (bone_ranges_excl_f1.get(b, 0.0) for b in ("mixamorig:Neck", "mixamorig:Head")),
            default=0.0,
        )
        arm_mot_excl_f1 = max(
            (
                bone_ranges_excl_f1.get(b, 0.0)
                for b in (
                    "mixamorig:LeftShoulder", "mixamorig:RightShoulder",
                    "mixamorig:LeftArm", "mixamorig:RightArm",
                    "mixamorig:LeftForeArm", "mixamorig:RightForeArm",
                    "mixamorig:LeftHand", "mixamorig:RightHand",
                )
            ),
            default=0.0,
        )

        def max_pairwise_dist_mm(pts: np.ndarray) -> float:
            diff = pts[:, None, :] - pts[None, :, :]
            d2 = np.sum(diff * diff, axis=-1)
            return float(math.sqrt(float(d2.max())) * 1000.0)

        hips_exc_excl_f1_mm = max_pairwise_dist_mm(hips_xyz[1:])
        rh_exc_excl_f1_mm = max_pairwise_dist_mm(rh_xyz[1:])
        lh_exc_excl_f1_mm = max_pairwise_dist_mm(lh_xyz[1:])
        hand_rel_motion_mm = max_pairwise_dist_mm((rh_xyz - lh_xyz)[1:])

        # Foot-IK slide over ALL 204 frames [1..204] (and also [2..204] separately)
        foot_slide_l_mm = max_pairwise_dist_mm(lf_xyz[:, :2])
        foot_slide_r_mm = max_pairwise_dist_mm(rf_xyz[:, :2])
        foot_slide_l_excl_f1_mm = max_pairwise_dist_mm(lf_xyz[1:, :2])
        foot_slide_r_excl_f1_mm = max_pairwise_dist_mm(rf_xyz[1:, :2])
        foot_step_l_mm = float(np.linalg.norm(np.diff(lf_xyz[:, :2], axis=0), axis=1).max() * 1000.0)
        foot_step_r_mm = float(np.linalg.norm(np.diff(rf_xyz[:, :2], axis=0), axis=1).max() * 1000.0)
        foot_z_ptp_l_mm = float((lf_xyz[:, 2].max() - lf_xyz[:, 2].min()) * 1000.0)
        foot_z_ptp_r_mm = float((rf_xyz[:, 2].max() - rf_xyz[:, 2].min()) * 1000.0)

        # Peak-motion frame in [2..204] relative to frame 2
        hand_disp = np.linalg.norm(rh_xyz[1:] - rh_xyz[1], axis=1) + np.linalg.norm(lh_xyz[1:] - lh_xyz[1], axis=1)
        peak_offset = int(np.argmax(hand_disp))
        f_peak = int(2 + peak_offset) if float(hand_disp[peak_offset]) > 1e-4 else 102

        # Posed mesh evaluation at key frames: [1, 68, 136, 204, f_peak]
        mesh_eval_frames = sorted(set([1, 68, 136, 204, f_peak]))
        depsgraph = bpy.context.evaluated_depsgraph_get()
        per_frame_mesh: Dict[str, Any] = {}

        foot_zmins_l = []
        foot_zmins_r = []
        sole_slp_l = []
        sole_slp_r = []
        posed_zmins = []
        worst_max_stretch = 0.0
        worst_p999_stretch = 0.0
        frame_max_stretches = []
        worst_gt_2_5 = 0
        worst_gt_4_0 = 0
        worst_lt_0_4 = 0
        worst_hand_stretch = 0.0
        worst_lower_stretch = 0.0
        worst_clip_verts = 0

        for fr in mesh_eval_frames:
            bpy.context.scene.frame_set(fr)
            bpy.context.view_layer.update()
            eval_obj = m_mesh.evaluated_get(depsgraph)
            eval_mesh = eval_obj.to_mesh()
            emw = eval_obj.matrix_world
            p_co = np.empty((len(eval_mesh.vertices), 3), dtype=np.float64)
            for i, v in enumerate(eval_mesh.vertices):
                wc = emw @ v.co
                p_co[i] = (wc.x, wc.y, wc.z)
            eval_obj.to_mesh_clear()

            # Compute global posed zmin across ALL mesh objects (handles multi-mesh FBXs cleanly)
            pzmin_val = float(p_co[:, 2].min()) if p_co.shape[0] > 0 else 0.0
            if mesh_object_count > 1:
                for mo in m_meshes:
                    if mo == m_mesh:
                        continue
                    eo = mo.evaluated_get(depsgraph)
                    em = eo.to_mesh()
                    mw_o = eo.matrix_world
                    for v_o in em.vertices:
                        z_o = (mw_o @ v_o.co).z
                        if z_o < pzmin_val:
                            pzmin_val = z_o
                    eo.to_mesh_clear()
            pzmin = float(pzmin_val * 1000.0)

            # Edge stretch ratios vs rest
            pe_lens = np.linalg.norm(p_co[edge_pairs[:, 1]] - p_co[edge_pairs[:, 0]], axis=1)
            ratios = pe_lens[valid_edge_mask] / rest_edge_lens[valid_edge_mask]
            f_max_str = float(ratios.max()) if ratios.size else 1.0
            f_p999_str = float(np.percentile(ratios, 99.9)) if ratios.size else 1.0
            f_gt_2_5 = int(np.sum(ratios > 2.5))
            f_gt_4_0 = int(np.sum(ratios > 4.0))
            f_lt_0_4 = int(np.sum(ratios < 0.4))
            frame_max_stretches.append(f_max_str)

            h_ratios = pe_lens[hand_edge_mask] / rest_edge_lens[hand_edge_mask] if hand_edge_mask.any() else np.array([1.0])
            l_ratios = pe_lens[lower_edge_mask] / rest_edge_lens[lower_edge_mask] if lower_edge_mask.any() else np.array([1.0])
            f_h_str = float(h_ratios.max())
            f_l_str = float(l_ratios.max())

            # Foot mesh Zmin & sole flatness using Foot/Toe vertex groups (isolates from low veils/robes)
            lf_p, _, _ = pw_head_tail_mat("mixamorig:LeftFoot")
            rf_p, _, _ = pw_head_tail_mat("mixamorig:RightFoot")
            hp_p, _, _ = pw_head_tail_mat("mixamorig:Hips")
            mid_x = 0.5 * (lf_p.x + rf_p.x)
            low_mask = p_co[:, 2] < 0.12
            l_foot_pts = p_co[lfoot_vert_mask] if int(lfoot_vert_mask.sum()) >= 10 else p_co[low_mask & (p_co[:, 0] > mid_x)]
            r_foot_pts = p_co[rfoot_vert_mask] if int(rfoot_vert_mask.sum()) >= 10 else p_co[low_mask & (p_co[:, 0] <= mid_x)]
            if l_foot_pts.shape[0] < 10:
                l_foot_pts = p_co[p_co[:, 0] > mid_x]
            if r_foot_pts.shape[0] < 10:
                r_foot_pts = p_co[p_co[:, 0] <= mid_x]

            fz_l = float(l_foot_pts[:, 2].min() * 1000.0) if l_foot_pts.shape[0] else 0.0
            fz_r = float(r_foot_pts[:, 2].min() * 1000.0) if r_foot_pts.shape[0] else 0.0

            def sole_toe_minus_heel_mm(fpts: np.ndarray) -> float:
                if fpts.shape[0] < 6:
                    return 0.0
                # Sole vertices within bottom 35 mm of foot
                z0 = float(fpts[:, 2].min())
                spts = fpts[fpts[:, 2] <= z0 + 0.035]
                if spts.shape[0] < 6:
                    spts = fpts
                # In Blender world, character faces -Y, so toe is smaller Y, heel is larger Y!
                y_mid = 0.5 * (float(spts[:, 1].min()) + float(spts[:, 1].max()))
                toe_pts = spts[spts[:, 1] <= y_mid]
                heel_pts = spts[spts[:, 1] > y_mid]
                if toe_pts.shape[0] == 0 or heel_pts.shape[0] == 0:
                    return 0.0
                return float((float(toe_pts[:, 2].min()) - float(heel_pts[:, 2].min())) * 1000.0)

            slp_l = sole_toe_minus_heel_mm(l_foot_pts)
            slp_r = sole_toe_minus_heel_mm(r_foot_pts)

            # Arm-through-torso clipping: arm-weighted verts penetrating anatomical spine-axis core ellipse
            clip_v = 0
            if arm_vert_mask.any():
                sp_p, _, _ = pw_head_tail_mat("mixamorig:Spine")
                sp1_p, _, _ = pw_head_tail_mat("mixamorig:Spine1")
                sp2_p, sp2_t, _ = pw_head_tail_mat("mixamorig:Spine2")
                la_p, _, _ = pw_head_tail_mat("mixamorig:LeftArm")
                ra_p, _, _ = pw_head_tail_mat("mixamorig:RightArm")

                a_pts = p_co[arm_vert_mask]
                z_lo = hp_p.z + 0.06
                z_hi = sp2_t.z - 0.02
                in_z = (a_pts[:, 2] >= z_lo) & (a_pts[:, 2] <= z_hi)
                if in_z.any():
                    az = a_pts[in_z]
                    spine_pts = sorted(
                        [
                            (hp_p.x, hp_p.y, hp_p.z),
                            (sp_p.x, sp_p.y, sp_p.z),
                            (sp1_p.x, sp1_p.y, sp1_p.z),
                            (sp2_p.x, sp2_p.y, sp2_p.z),
                            (sp2_t.x, sp2_t.y, sp2_t.z),
                        ],
                        key=lambda pt: pt[2],
                    )
                    s_zs = np.array([pt[2] for pt in spine_pts], dtype=np.float64)
                    cx = np.interp(az[:, 2], s_zs, np.array([pt[0] for pt in spine_pts], dtype=np.float64))
                    cy = np.interp(az[:, 2], s_zs, np.array([pt[1] for pt in spine_pts], dtype=np.float64))

                    # Align ellipse axes to horizontal torso frame (handles yawed torsos cleanly)
                    r_vec = Vector((la_p.x - ra_p.x, la_p.y - ra_p.y, 0.0))
                    r_vec = r_vec.normalized() if r_vec.length > 1e-4 else Vector((1.0, 0.0, 0.0))
                    f_vec = Vector((r_vec.y, -r_vec.x, 0.0))
                    dx = az[:, 0] - cx
                    dy = az[:, 1] - cy
                    u_r = dx * r_vec.x + dy * r_vec.y
                    u_f = dx * f_vec.x + dy * f_vec.y
                    inside = ((u_r / 0.110) ** 2 + (u_f / 0.075) ** 2) < 1.0
                    clip_v = int(np.sum(inside))

            per_frame_mesh[str(fr)] = {
                "max_stretch": round(f_max_str, 4),
                "p999_stretch": round(f_p999_str, 4),
                "edges_gt_2_5x": f_gt_2_5,
                "edges_gt_4_0x": f_gt_4_0,
                "edges_lt_0_4x": f_lt_0_4,
                "hand_max_stretch": round(f_h_str, 4),
                "lower_body_max_stretch": round(f_l_str, 4),
                "foot_zmin_l_mm": round(fz_l, 3),
                "foot_zmin_r_mm": round(fz_r, 3),
                "sole_slp_l_mm": round(slp_l, 3),
                "sole_slp_r_mm": round(slp_r, 3),
                "posed_zmin_mm": round(pzmin, 3),
                "arm_torso_clip_verts": clip_v,
            }

            foot_zmins_l.append(fz_l)
            foot_zmins_r.append(fz_r)
            sole_slp_l.append(slp_l)
            sole_slp_r.append(slp_r)
            posed_zmins.append(pzmin)
            if f_max_str > worst_max_stretch:
                worst_max_stretch = f_max_str
            if f_p999_str > worst_p999_stretch:
                worst_p999_stretch = f_p999_str
            if f_gt_2_5 > worst_gt_2_5:
                worst_gt_2_5 = f_gt_2_5
            if f_gt_4_0 > worst_gt_4_0:
                worst_gt_4_0 = f_gt_4_0
            if f_lt_0_4 > worst_lt_0_4:
                worst_lt_0_4 = f_lt_0_4
            if f_h_str > worst_hand_stretch:
                worst_hand_stretch = f_h_str
            if f_l_str > worst_lower_stretch:
                worst_lower_stretch = f_l_str
            if clip_v > worst_clip_verts:
                worst_clip_verts = clip_v

        cross_frame_stretch_range = (max(frame_max_stretches) - min(frame_max_stretches)) if frame_max_stretches else 0.0

        def stats(arr):
            a = np.array(arr, dtype=np.float64)
            return {
                "mean": round(float(a.mean()), 4),
                "min": round(float(a.min()), 4),
                "max": round(float(a.max()), 4),
                "max_abs": round(float(np.abs(a).max()), 4),
                "f1": round(float(a[0]), 4),
            }

        return {
            "class_id": job["class_id"],
            "mesh_object_count": mesh_object_count,
            "model_arm_scale": round(float(m_arm.scale[0]), 6),
            "idle_arm_scale": round(idle_arm_scale, 6),
            "action_frame_range": [round(act_start, 3), round(act_end, 3)],
            "bone_count": len(m_arm.data.bones),
            "rest": {
                "mesh_object_count": mesh_object_count,
                "verts": n_verts,
                "tris": tri_count,
                "nm_edges": nm_edges,
                "nm_ratio_pct": round(nm_ratio_pct, 3),
                "signed_vol": round(signed_vol, 5),
                "nan_verts": nan_verts,
                "orphan_unweighted_verts": orphan_verts,
                "max_weight_sum_err": round(max_wsum_err, 5),
                "bbox_w": round(float(rest_size[0]), 4),
                "bbox_d": round(float(rest_size[1]), 4),
                "bbox_h": round(float(rest_size[2]), 4),
                "ymin": round(float(rest_min[1]), 4),
                "ymax": round(float(rest_max[1]), 4),
                "back_y_max_minus_p99": round(back_y_max_minus_p99, 4),
                "zmin_mm": round(float(rest_min[2] * 1000.0), 3),
                "tpose_arm_sym_deg": round(tpose_arm_sym_deg, 3),
                "tpose_forearm_sym_deg": round(tpose_forearm_sym_deg, 3),
                "lhand_verts": lhand_verts,
                "rhand_verts": rhand_verts,
                "rhand_max_dist_m": round(rhand_max_dist, 4),
                "rhand_verts_gt_25cm": rhand_gt_25,
                "lhand_max_dist_m": round(lhand_max_dist, 4),
                "lhand_verts_gt_25cm": lhand_gt_25,
                "head_arm_bleed_verts": head_arm_bleed_verts,
                "head_arm_bleed_pct": round(head_arm_bleed_pct, 3),
                "dual_leg_severe_verts": dual_leg_severe_verts,
                "dual_leg_hard_verts": dual_leg_hard_verts,
                "back_cloak_leg_pull_verts": back_cloak_leg_pull_verts,
                "upper_back_leg_pull_verts": upper_back_leg_pull_verts,
                "back_arm_bleed_verts": back_arm_bleed_verts,
                "back_arm_hard_bleed_verts": back_arm_hard_bleed_verts,
                "bilateral_back_cx_m": round(bilateral_back_cx, 4),
                "bilateral_back_asym_m": round(bilateral_back_asym, 4),
                "rest_lean_deg": round(rest_lean, 3),
                "rest_hips_yaw_deg": round(rest_hyaw, 3),
                "rest_spine2_pitch_deg": round(rest_s2_pitch, 3),
            },
            "posture": {
                "hips_x_cm": stats(hips_x_cm),
                "head_x_cm": stats(head_x_cm),
                "hips_yaw_delta_deg": stats(hips_yaw_d),
                "spine2_yaw_delta_deg": stats(s2_yaw_d),
                "spine_twist_deg": stats(spine_twist),
                "hips_roll_deg": stats(hips_roll),
                "shoulder_roll_deg": stats(sh_roll),
                "torso_lean_delta_deg": stats(torso_lean_d),
                "torso_lean_abs_deg": stats(torso_lean_abs),
                "spine2_pitch_delta_deg": stats(s2_pitch_d),
                "spine2_pitch_abs_deg": stats(s2_pitch_abs),
                "head_pitch_deg": stats(head_pitch),
                "knee_l_deg": stats(knee_l),
                "knee_r_deg": stats(knee_r),
                "stance_width_m": stats(stance_w),
                "ankle_z_l_m": stats(ankle_z_l),
                "ankle_z_r_m": stats(ankle_z_r),
            },
            "animation": {
                "f0_max_diff_from_rest_deg": round(f0_max_diff_deg, 4) if f0_max_diff_deg is not None else None,
                "f1_max_diff_from_rest_deg": round(f1_max_diff_deg, 4),
                "f1_f2_max_rot_jump_deg": round(f1_f2_max_rot_jump, 4),
                "f1_f2_hips_jump_mm": round(f1_f2_hips_mm, 4),
                "wrap_f1_f204_max_rot_deg": round(wrap_f1_f204_rot, 4),
                "wrap_f1_f204_hips_mm": round(wrap_f1_f204_hips_mm, 4),
                "max_single_step_rot_deg": round(max_single_step_rot, 4),
                "active_bones_excl_f1": active_bones_excl_f1,
                "spine_mot_excl_f1_deg": round(spine_mot_excl_f1, 4),
                "head_mot_excl_f1_deg": round(head_mot_excl_f1, 4),
                "arm_mot_excl_f1_deg": round(arm_mot_excl_f1, 4),
                "hips_exc_excl_f1_mm": round(hips_exc_excl_f1_mm, 3),
                "rh_exc_excl_f1_mm": round(rh_exc_excl_f1_mm, 3),
                "lh_exc_excl_f1_mm": round(lh_exc_excl_f1_mm, 3),
                "foot_slide_l_mm": round(foot_slide_l_mm, 3),
                "foot_slide_r_mm": round(foot_slide_r_mm, 3),
                "foot_slide_l_excl_f1_mm": round(foot_slide_l_excl_f1_mm, 3),
                "foot_slide_r_excl_f1_mm": round(foot_slide_r_excl_f1_mm, 3),
                "foot_step_max_l_mm": round(foot_step_l_mm, 3),
                "foot_step_max_r_mm": round(foot_step_r_mm, 3),
                "foot_z_ptp_l_mm": round(foot_z_ptp_l_mm, 3),
                "foot_z_ptp_r_mm": round(foot_z_ptp_r_mm, 3),
                "peak_motion_frame": f_peak,
            },
            "grip": {
                "hand_dist_min_m": round(float(min(hand_dists)), 4) if hand_dists else 0.0,
                "hand_dist_mean_m": round(float(np.mean(hand_dists)), 4) if hand_dists else 0.0,
                "hand_rel_motion_mm": round(hand_rel_motion_mm, 3),
                "hand_up_dot_mean": round(float(np.mean(hand_up_dots)), 4) if hand_up_dots else 0.0,
                "r_finger_curl_mean_deg": round(float(np.mean(r_curls)), 3) if r_curls else 0.0,
                "l_finger_curl_mean_deg": round(float(np.mean(l_curls)), 3) if l_curls else 0.0,
                "r_finger_curl_range_deg": round(float(max(r_curls) - min(r_curls)), 3) if r_curls else 0.0,
                "l_finger_curl_range_deg": round(float(max(l_curls) - min(l_curls)), 3) if l_curls else 0.0,
                "r_all4_curl_mean_deg": round(float(np.mean(r_all4_curls)), 3) if r_all4_curls else 0.0,
                "l_all4_curl_mean_deg": round(float(np.mean(l_all4_curls)), 3) if l_all4_curls else 0.0,
                "belly_clump_ratio": round(belly_clump_frames / max(1, len(hand_dists)), 4),
            },
            "posed_mesh": {
                "sampled_frames": mesh_eval_frames,
                "per_frame": per_frame_mesh,
                "foot_zmin_l_mm": stats(foot_zmins_l),
                "foot_zmin_r_mm": stats(foot_zmins_r),
                "sole_slp_l_mm": stats(sole_slp_l),
                "sole_slp_r_mm": stats(sole_slp_r),
                "posed_zmin_min_mm": round(float(min(posed_zmins)), 3),
                "max_stretch": round(worst_max_stretch, 4),
                "p999_stretch": round(worst_p999_stretch, 4),
                "cross_frame_stretch_range": round(cross_frame_stretch_range, 4),
                "edges_gt_2_5x": worst_gt_2_5,
                "edges_gt_4_0x": worst_gt_4_0,
                "edges_lt_0_4x": worst_lt_0_4,
                "hand_max_stretch": round(worst_hand_stretch, 4),
                "lower_body_max_stretch": round(worst_lower_stretch, 4),
                "arm_torso_clip_verts": worst_clip_verts,
            },
            "unity_hand_samples": unity_hand_samples,
            "trajectory_34x27": traj_data,
        }

    results = {}
    for job in jobs:
        try:
            results[job["class_id"]] = extract_one(job)
        except Exception as exc:
            results[job["class_id"]] = {"error": f"{type(exc).__name__}: {exc}"}

    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(results, f)
    return 0


def run_blender_metrics(repo_root: str, class_specs: List[Any]) -> Dict[str, Any]:
    """Run headless Blender metric extraction in memory-safe batches of <= BATCH_SIZE classes."""
    from . import sanitized_system_env

    blender_bin = BLENDER_BIN if os.path.isfile(BLENDER_BIN) else (shutil.which("blender") or "blender")
    worker_script = os.path.abspath(__file__)
    all_results: Dict[str, Any] = {}

    tmp_dir = tempfile.mkdtemp(prefix="e2e_bl_metrics_")
    os.chmod(tmp_dir, 0o700)
    env = sanitized_system_env()

    try:
        for start in range(0, len(class_specs), BATCH_SIZE):
            batch = class_specs[start : start + BATCH_SIZE]
            jobs = []
            for cls in batch:
                jobs.append({
                    "class_id": cls.class_id,
                    "model_fbx": os.path.join(
                        repo_root, "Game/Assets/Resources/Models/Characters/Classes", f"{cls.model_stem}.fbx"
                    ),
                    "idle_fbx": os.path.join(
                        repo_root, "Game/Assets/Resources/Animations/Hero", f"{cls.idle_stem}.fbx"
                    ),
                })
            cfg_path = os.path.join(tmp_dir, f"batch_{start}.json")
            out_path = os.path.join(tmp_dir, f"out_{start}.json")
            with open(cfg_path, "w", encoding="utf-8") as f:
                json.dump(jobs, f)

            try:
                proc = subprocess.run(
                    [
                        blender_bin,
                        "--background",
                        "--factory-startup",
                        "--python-exit-code",
                        "1",
                        "--python",
                        worker_script,
                        "--",
                        "--config",
                        cfg_path,
                        "--out",
                        out_path,
                    ],
                    capture_output=True,
                    text=True,
                    env=env,
                    timeout=300,
                )
            except subprocess.TimeoutExpired as exc:
                for cls in batch:
                    all_results[cls.class_id] = {"error": f"Blender metric worker timed out: {exc}"}
                continue

            if proc.returncode != 0 or not os.path.isfile(out_path):
                err_tail = (proc.stdout + "\n" + proc.stderr).strip()[-2000:]
                for cls in batch:
                    all_results[cls.class_id] = {"error": f"Blender metric worker failed: {err_tail}"}
                continue

            with open(out_path, "r", encoding="utf-8") as f:
                batch_data = json.load(f)
            all_results.update(batch_data)
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)

    return all_results


if __name__ == "__main__":
    # When invoked directly by Blender (--python blender_metric_worker.py)
    if "bpy" in sys.modules:
        sys.exit(_run_inside_blender())
    try:
        import bpy  # noqa: F401
        sys.exit(_run_inside_blender())
    except ImportError:
        print("This worker must be run via Blender or imported by run_e2e.py.", file=sys.stderr)
        sys.exit(2)
