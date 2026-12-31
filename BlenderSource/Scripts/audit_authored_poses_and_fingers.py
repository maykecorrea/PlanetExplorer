#!/usr/bin/env python3
"""
audit_authored_poses_and_fingers.py
Strictly READ-ONLY headless Blender 4.0.2 auditor for:
  1. All 35 authored hero idle clips in:
     Game/Assets/Resources/Animations/Hero/Idle_Authored_*.fbx
     Checks file size, Binary FBX v7400 header, armature/bone counts,
     root transform/scale consistency, action frame range, non-zero animation
     delta across keyframes and sampled frames, loop seam delta, and matching
     .fbx.meta fields (read-only).
  2. All 34 base character FBXs (2 protagonists + 10 legendaries + 22 classes)
     in Game/Assets/Resources/Models/Characters/
     Checks Binary FBX v7400 header, armature/mesh counts, exact finger vertex
     weights, rigid Hand vertex weights, and finger bone-joint containment
     (Thumb/Index/Middle/Ring/Pinky joints 2/3/4) inside the rest-pose mesh
     using both closest-surface-normal signed test (matching fw_align.py) and
     multi-ray parity majority test.

Run directly via python3 (auto-strips PYENV_* and pyenv from PATH and spawns
/usr/bin/blender --background --python ...):
  python3 BlenderSource/Scripts/audit_authored_poses_and_fingers.py
  python3 BlenderSource/Scripts/audit_authored_poses_and_fingers.py --json-out /path/to/report.json
  python3 BlenderSource/Scripts/audit_authored_poses_and_fingers.py --only-poses
  python3 BlenderSource/Scripts/audit_authored_poses_and_fingers.py --only-fingers

Guarantees:
  - Zero writes to any .fbx or .meta file (strictly read-only).
  - Zero video output.
  - Cleans up any temporary /tmp scratch files created during execution.
"""

from __future__ import annotations

import os
import shutil
import subprocess
import sys


def _strip_pyenv_env() -> dict[str, str]:
    env = {
        k: v
        for k, v in os.environ.items()
        if not k.startswith("PYENV")
        and k not in ("PYTHONHOME", "PYTHONPATH", "VIRTUAL_ENV")
    }
    path_parts = [
        p
        for p in env.get("PATH", "").split(os.pathsep)
        if p and "pyenv" not in p.lower()
    ]
    env["PATH"] = os.pathsep.join(path_parts) if path_parts else "/usr/bin:/bin"
    return env


def _maybe_relaunch_in_blender() -> None:
    try:
        import bpy  # noqa: F401
        return
    except ImportError:
        pass
    clean_env = _strip_pyenv_env()
    blender_bin = "/usr/bin/blender"
    if not os.path.isfile(blender_bin):
        blender_bin = shutil.which("blender", path=clean_env["PATH"]) or "blender"
    args = sys.argv[1:]
    cmd = [
        blender_bin,
        "--background",
        "--python-exit-code",
        "1",
        "--python",
        os.path.abspath(__file__),
        "--",
        *args,
    ]
    raise SystemExit(subprocess.call(cmd, env=clean_env))


_maybe_relaunch_in_blender()

import argparse
import contextlib
import io
import json
import math
import pathlib
import re
import struct
import tempfile
from typing import Any

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree


FBX_BINARY_MAGIC = b"Kaydara FBX Binary  \x00"
EXPECTED_FBX_VERSION = 7400
FINGERS = ("Thumb", "Index", "Middle", "Ring", "Pinky")
FINGER_JOINTS = (2, 3, 4)
SIDES = ("Right", "Left")
PARITY_RAY_DIRS = (
    Vector((0.8321, 0.4160, 0.3666)).normalized(),
    Vector((-0.4851, 0.7761, 0.4025)).normalized(),
    Vector((0.2917, -0.5835, 0.7585)).normalized(),
    Vector((-0.7311, -0.2193, -0.6461)).normalized(),
    Vector((0.1826, 0.9129, -0.3651)).normalized(),
)

# Canonical mapping from character FBX stem to status/pose ID.
PROTAGONIST_FILES = [
    ("hero_prince_anu", "Hero_Male_Base.fbx"),
    ("hero_princess_anu", "Hero_Female_Base.fbx"),
]

LEGENDARY_ID_BY_FILE = {
    "Legendary_01_AngelicaSolis.fbx": "paladina_solar",
    "Legendary_02_ValeriusKorr.fbx": "grao_arquiteto_lamina",
    "Legendary_03_DanteFerros.fbx": "engenheiro_balistico",
    "Legendary_04_LucienVey.fbx": "inquisidor_psionico",
    "Legendary_05_NyraAstria.fbx": "hibrida_draconica",
    "Legendary_06_RheaVoss.fbx": "quebradora_sistemas",
    "Legendary_07_KieranAshvale.fbx": "mercenario_dimensional",
    "Legendary_08A_SeleneVaelor.fbx": "gemea_celeste",
    "Legendary_08B_NoxianVaelor.fbx": "gemeo_abissal",
    "Legendary_09_DarianLocke.fbx": "corsario_estelar",
}

CLASS_ID_BY_FILE = {
    "Class_00_Sucateiro.fbx": "sucateiro",
    "Class_01_BioAlquimista.fbx": "bio_alquimista",
    "Class_02_Luminar.fbx": "luminar",
    "Class_03_Terraformador.fbx": "terraformador",
    "Class_04_Vanguarda.fbx": "vanguarda",
    "Class_05_Emissario.fbx": "emissario",
    "Class_06_Sintetizador.fbx": "sintetizador",
    "Class_07_LancadorOrbital.fbx": "lancador_orbital",
    "Class_08_Cibermonge.fbx": "cibermonge",
    "Class_09_Psionico.fbx": "psionico",
    "Class_10_CronomanteEstelar.fbx": "cronomante_estelar",
    "Class_11_RoninCristal.fbx": "ronin_cristal",
    "Class_12_Saqueador.fbx": "saqueador",
    "Class_13_CavaleiroVazio.fbx": "cavaleiro_vazio",
    "Class_14_OraculoQuantico.fbx": "oraculo_quantico",
    "Class_15_ArcanistaPlasma.fbx": "arcanista_plasma",
    "Class_16_AtiradorFotons.fbx": "atirador_fotons",
    "Class_17_TecelaNeon.fbx": "tecela_neon",
    "Class_18_EspectroFase.fbx": "espectro_fase",
    "Class_19_InvocadorCosmico.fbx": "invocador_cosmico",
    "Class_20_Holografico.fbx": "holografico",
    "Class_21_NucleoPrimordial.fbx": "nucleo_primordial",
}

FINGER_GROUP_RE = re.compile(
    r"(?:thumb|index|middle|ring|pinky)", re.IGNORECASE
)
HAND_GROUP_RE = re.compile(
    r"^(?:mixamorig:)?(Left|Right)Hand$", re.IGNORECASE
)
META_GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
META_FIELD_RE = {
    "first_frame": re.compile(r"^\s*firstFrame:\s*([-0-9.]+)\s*$", re.MULTILINE),
    "last_frame": re.compile(r"^\s*lastFrame:\s*([-0-9.]+)\s*$", re.MULTILINE),
    "loop_time": re.compile(r"^\s*loopTime:\s*(\d+)\s*$", re.MULTILINE),
    "take_name": re.compile(r"^\s*takeName:\s*(\S+)\s*$", re.MULTILINE),
}


def _repo_root() -> pathlib.Path:
    return pathlib.Path(__file__).resolve().parents[2]


def _check_fbx_header(path: pathlib.Path) -> dict[str, Any]:
    size = path.stat().st_size
    with path.open("rb") as f:
        header = f.read(27)
    is_binary = len(header) == 27 and header[:21] == FBX_BINARY_MAGIC
    version = struct.unpack("<I", header[23:27])[0] if len(header) == 27 else None
    return {
        "file_size_bytes": size,
        "is_binary_fbx": is_binary,
        "fbx_version": version,
        "is_v7400": bool(is_binary and version == EXPECTED_FBX_VERSION),
    }


def _reset_and_import_fbx(path: pathlib.Path, use_anim: bool) -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Silence verbose FBX importer logs while keeping errors raised.
    buf = io.StringIO()
    with contextlib.redirect_stdout(buf), contextlib.redirect_stderr(buf):
        bpy.ops.import_scene.fbx(
            filepath=str(path),
            use_anim=use_anim,
            automatic_bone_orientation=False,
        )


def _quat_angle_deg(q0, q1) -> float:
    dot = abs(q0.normalized().dot(q1.normalized()))
    dot = max(-1.0, min(1.0, dot))
    return math.degrees(2.0 * math.acos(dot))


def _mat_rot_angle_deg(m0: Matrix, m1: Matrix) -> float:
    return _quat_angle_deg(m0.to_quaternion(), m1.to_quaternion())


def _parse_pose_meta(fbx_path: pathlib.Path) -> dict[str, Any]:
    meta_path = fbx_path.with_suffix(fbx_path.suffix + ".meta")
    if not meta_path.is_file():
        return {"exists": False}
    text = meta_path.read_text(encoding="utf-8", errors="replace")
    m_guid = META_GUID_RE.search(text)
    info: dict[str, Any] = {
        "exists": True,
        "guid_valid": bool(m_guid),
        "guid": m_guid.group(1) if m_guid else None,
    }
    for key, rx in META_FIELD_RE.items():
        m = rx.search(text)
        info[key] = m.group(1) if m else None
    return info


def _audit_single_pose(fbx_path: pathlib.Path) -> dict[str, Any]:
    pose_id = fbx_path.stem.replace("Idle_Authored_", "", 1)
    hdr = _check_fbx_header(fbx_path)
    meta = _parse_pose_meta(fbx_path)
    _reset_and_import_fbx(fbx_path, use_anim=True)

    scene = bpy.context.scene
    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    actions = list(bpy.data.actions)

    entry: dict[str, Any] = {
        "id": pose_id,
        "file": fbx_path.name,
        **hdr,
        "meta": meta,
        "armature_count": len(armatures),
        "mesh_count": len(meshes),
        "action_count": len(actions),
        "fps": scene.render.fps,
    }

    if not armatures:
        entry["status"] = "FAIL_NO_ARMATURE"
        return entry

    arm = armatures[0]
    bones = list(arm.data.bones)
    mixamo_bones = [b for b in bones if b.name.startswith("mixamorig:")]
    extra_bones = [b.name for b in bones if not b.name.startswith("mixamorig:")]

    scale = tuple(round(float(c), 6) for c in arm.scale)
    loc = tuple(round(float(c), 6) for c in arm.location)
    rot_deg = tuple(round(math.degrees(float(c)), 3) for c in arm.rotation_euler)
    uniform_scale = (
        abs(arm.scale.x - arm.scale.y) < 1e-4
        and abs(arm.scale.y - arm.scale.z) < 1e-4
        and arm.scale.x > 0.0
    )
    det_pos = arm.matrix_world.determinant() > 0.0

    entry.update(
        {
            "armature_name": arm.name,
            "bone_count": len(bones),
            "mixamo_bone_count": len(mixamo_bones),
            "extra_bone_count": len(extra_bones),
            "root_location": list(loc),
            "root_rotation_deg": list(rot_deg),
            "root_scale": list(scale),
            "uniform_positive_scale": uniform_scale,
            "matrix_det_positive": det_pos,
        }
    )

    action = (
        arm.animation_data.action
        if arm.animation_data and arm.animation_data.action
        else (actions[0] if actions else None)
    )
    if action is None:
        entry["status"] = "FAIL_NO_ACTION"
        return entry

    frame_start, frame_end = float(action.frame_range[0]), float(action.frame_range[1])
    kf_min = math.inf
    kf_max = -math.inf
    max_raw_loc_delta = 0.0
    max_raw_rot_delta = 0.0
    max_raw_scale_delta = 0.0
    animated_bone_names: set[str] = set()
    fcurve_count = len(action.fcurves)

    for fc in action.fcurves:
        pts = fc.keyframe_points
        if not pts:
            continue
        vals = [kp.co[1] for kp in pts]
        frames = [kp.co[0] for kp in pts]
        kf_min = min(kf_min, min(frames))
        kf_max = max(kf_max, max(frames))
        delta = max(vals) - min(vals)
        dp = fc.data_path
        if "pose.bones[" in dp:
            m = re.search(r'pose\.bones\["([^"]+)"\]', dp)
            bname = m.group(1) if m else dp
            if delta > 1e-6:
                animated_bone_names.add(bname)
        if dp.endswith(".location"):
            max_raw_loc_delta = max(max_raw_loc_delta, delta)
        elif dp.endswith(".rotation_quaternion") or dp.endswith(".rotation_euler"):
            max_raw_rot_delta = max(max_raw_rot_delta, delta)
        elif dp.endswith(".scale"):
            max_raw_scale_delta = max(max_raw_scale_delta, delta)

    if math.isinf(kf_min):
        kf_min, kf_max = frame_start, frame_end

    # Ensure action is bound before evaluating sampled frames.
    if arm.animation_data is None:
        arm.animation_data_create()
    arm.animation_data.action = action

    span = max(0.0, frame_end - frame_start)
    num_samples = 21 if span >= 20 else max(2, int(round(span)) + 1)
    sample_frames = [
        frame_start + span * (i / (num_samples - 1)) for i in range(num_samples)
    ]

    pose_bones = list(arm.pose.bones)
    first_mats: dict[str, Matrix] = {}
    first_locs: dict[str, Vector] = {}
    max_bone_rot_deg = 0.0
    max_bone_rot_name = ""
    max_bone_loc_m = 0.0
    max_bone_loc_name = ""
    hips_z_vals: list[float] = []
    foot_locs: dict[str, list[Vector]] = {"RightFoot": [], "LeftFoot": []}
    last_mats: dict[str, Matrix] = {}
    last_locs: dict[str, Vector] = {}

    for idx, fr in enumerate(sample_frames):
        scene.frame_set(int(round(fr)), subframe=fr - round(fr))
        bpy.context.view_layer.update()
        cur_mats: dict[str, Matrix] = {}
        cur_locs: dict[str, Vector] = {}
        for pb in pose_bones:
            # Evaluate pose-space matrix relative to armature root.
            m = pb.matrix_basis.copy()
            cur_mats[pb.name] = m
            wpos = arm.matrix_world @ pb.head
            cur_locs[pb.name] = wpos
            if idx == 0:
                first_mats[pb.name] = m
                first_locs[pb.name] = wpos
            else:
                ang = _mat_rot_angle_deg(first_mats[pb.name], m)
                if ang > max_bone_rot_deg:
                    max_bone_rot_deg = ang
                    max_bone_rot_name = pb.name
                disp = (wpos - first_locs[pb.name]).length
                if disp > max_bone_loc_m:
                    max_bone_loc_m = disp
                    max_bone_loc_name = pb.name
            if pb.name == "mixamorig:Hips":
                hips_z_vals.append(float(wpos.z))
            elif pb.name == "mixamorig:RightFoot":
                foot_locs["RightFoot"].append(wpos.copy())
            elif pb.name == "mixamorig:LeftFoot":
                foot_locs["LeftFoot"].append(wpos.copy())
        if idx == len(sample_frames) - 1:
            last_mats = cur_mats
            last_locs = cur_locs

    seam_rot_deg = 0.0
    seam_loc_m = 0.0
    for bname, m0 in first_mats.items():
        if bname in last_mats:
            seam_rot_deg = max(seam_rot_deg, _mat_rot_angle_deg(m0, last_mats[bname]))
        if bname in last_locs:
            seam_loc_m = max(seam_loc_m, (last_locs[bname] - first_locs[bname]).length)

    def _max_drift(pts: list[Vector]) -> float:
        if not pts:
            return 0.0
        p0 = pts[0]
        return max((p - p0).length for p in pts)

    foot_drift_mm = max(
        _max_drift(foot_locs["RightFoot"]),
        _max_drift(foot_locs["LeftFoot"]),
    ) * 1000.0

    is_animated = (
        fcurve_count > 0
        and len(animated_bone_names) > 0
        and (max_bone_rot_deg > 1e-3 or max_bone_loc_m > 1e-4)
    )

    ok = (
        hdr["is_v7400"]
        and len(armatures) == 1
        and uniform_scale
        and det_pos
        and is_animated
        and span > 0.0
    )

    entry.update(
        {
            "action_name": action.name,
            "frame_start": round(frame_start, 2),
            "frame_end": round(frame_end, 2),
            "frame_span": round(span, 2),
            "duration_s": round(span / max(1.0, float(scene.render.fps)), 3),
            "kf_min": round(kf_min, 2),
            "kf_max": round(kf_max, 2),
            "fcurve_count": fcurve_count,
            "animated_bone_count": len(animated_bone_names),
            "max_raw_loc_delta": round(max_raw_loc_delta, 6),
            "max_raw_rot_delta": round(max_raw_rot_delta, 6),
            "max_raw_scale_delta": round(max_raw_scale_delta, 6),
            "max_pose_rot_delta_deg": round(max_bone_rot_deg, 3),
            "max_pose_rot_bone": max_bone_rot_name,
            "max_pose_loc_delta_mm": round(max_bone_loc_m * 1000.0, 2),
            "max_pose_loc_bone": max_bone_loc_name,
            "seam_rot_deg": round(seam_rot_deg, 4),
            "seam_loc_mm": round(seam_loc_m * 1000.0, 3),
            "hips_z_min_m": round(min(hips_z_vals), 4) if hips_z_vals else None,
            "hips_z_max_m": round(max(hips_z_vals), 4) if hips_z_vals else None,
            "foot_drift_mm": round(foot_drift_mm, 3),
            "is_animated": is_animated,
            "status": "PASS" if ok else "WARN",
        }
    )
    return entry


def _list_character_fbxs(models_dir: pathlib.Path) -> list[tuple[str, str, pathlib.Path]]:
    items: list[tuple[str, str, pathlib.Path]] = []
    for char_id, fname in PROTAGONIST_FILES:
        items.append(("protagonist", char_id, models_dir / fname))
    leg_dir = models_dir / "Legendaries"
    for fname, char_id in sorted(LEGENDARY_ID_BY_FILE.items()):
        items.append(("legendary", char_id, leg_dir / fname))
    cls_dir = models_dir / "Classes"
    for fname, char_id in sorted(CLASS_ID_BY_FILE.items()):
        items.append(("class", char_id, cls_dir / fname))
    return items


def _ray_parity_inside(bvh: BVHTree, point: Vector) -> bool:
    votes_inside = 0
    for direction in PARITY_RAY_DIRS:
        origin = point.copy()
        hits = 0
        # Step past each surface hit to count total crossings along the ray.
        for _ in range(32):
            loc, _nrm, _idx, _dist = bvh.ray_cast(origin, direction, 5.0)
            if loc is None:
                break
            hits += 1
            origin = loc + direction * 1e-4
        if (hits % 2) == 1:
            votes_inside += 1
    return votes_inside > (len(PARITY_RAY_DIRS) // 2)


def _audit_single_character(
    group: str, char_id: str, fbx_path: pathlib.Path
) -> dict[str, Any]:
    hdr = _check_fbx_header(fbx_path)
    _reset_and_import_fbx(fbx_path, use_anim=False)

    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    skinned_meshes = [
        o
        for o in bpy.data.objects
        if o.type == "MESH" and any(md.type == "ARMATURE" for md in o.modifiers)
    ]

    entry: dict[str, Any] = {
        "group": group,
        "id": char_id,
        "file": fbx_path.name,
        **hdr,
        "armature_count": len(armatures),
        "skinned_mesh_count": len(skinned_meshes),
    }

    if not armatures or not skinned_meshes:
        entry["status"] = "FAIL_MISSING_RIG_OR_MESH"
        return entry

    arm = armatures[0]
    scale = tuple(round(float(c), 6) for c in arm.scale)
    finger_bones = [
        b.name
        for b in arm.data.bones
        if "hand" in b.name.lower() and FINGER_GROUP_RE.search(b.name)
    ]

    total_verts = 0
    total_polys = 0
    finger_vg_names: set[str] = set()
    finger_weighted_verts = 0
    hand_weighted_verts = {"Right": 0, "Left": 0}
    bvh_verts: list[Vector] = []
    bvh_polys: list[list[int]] = []

    for m in skinned_meshes:
        mw = m.matrix_world
        v_offset = len(bvh_verts)
        bvh_verts.extend(mw @ v.co for v in m.data.vertices)
        bvh_polys.extend([v_offset + vi for vi in p.vertices] for p in m.data.polygons)
        total_verts += len(m.data.vertices)
        total_polys += len(m.data.polygons)

        vg_index_to_name = {vg.index: vg.name for vg in m.vertex_groups}
        finger_vg_idxs = {
            idx for idx, name in vg_index_to_name.items() if FINGER_GROUP_RE.search(name)
        }
        for idx in finger_vg_idxs:
            finger_vg_names.add(vg_index_to_name[idx])

        hand_vg_side: dict[int, str] = {}
        for idx, name in vg_index_to_name.items():
            mh = HAND_GROUP_RE.match(name)
            if mh:
                hand_vg_side[idx] = mh.group(1).capitalize()

        for v in m.data.vertices:
            has_finger_w = False
            sides_hit: set[str] = set()
            for g in v.groups:
                if g.weight <= 1e-6:
                    continue
                if g.group in finger_vg_idxs:
                    has_finger_w = True
                elif g.group in hand_vg_side:
                    sides_hit.add(hand_vg_side[g.group])
            if has_finger_w:
                finger_weighted_verts += 1
            for s in sides_hit:
                hand_weighted_verts[s] += 1

    bvh = BVHTree.FromPolygons(bvh_verts, bvh_polys)

    containment: dict[str, Any] = {}
    for side in SIDES:
        dists_cm: list[float] = []
        in_normal = 0
        in_ray = 0
        missing_bones: list[str] = []
        checked = 0
        for finger in FINGERS:
            for joint in FINGER_JOINTS:
                bname = f"mixamorig:{side}Hand{finger}{joint}"
                bone = arm.data.bones.get(bname)
                if bone is None:
                    missing_bones.append(bname)
                    continue
                p = arm.matrix_world @ bone.head_local
                loc, nrm, _idx, d = bvh.find_nearest(p)
                checked += 1
                if loc is not None:
                    dists_cm.append(float(d) * 100.0)
                    if (p - loc).dot(nrm) < 0.0:
                        in_normal += 1
                    if _ray_parity_inside(bvh, p):
                        in_ray += 1
        containment[side] = {
            "checked": checked,
            "inside_normal": in_normal,
            "inside_ray": in_ray,
            "missing_bones": missing_bones,
            "min_cm": round(min(dists_cm), 2) if dists_cm else None,
            "mean_cm": round(sum(dists_cm) / len(dists_cm), 2) if dists_cm else None,
            "max_cm": round(max(dists_cm), 2) if dists_cm else None,
        }

    entry.update(
        {
            "armature_name": arm.name,
            "armature_scale": list(scale),
            "bone_count": len(arm.data.bones),
            "finger_bone_count": len(finger_bones),
            "total_vertices": total_verts,
            "total_polygons": total_polys,
            "finger_vertex_group_count": len(finger_vg_names),
            "finger_weighted_vertices": finger_weighted_verts,
            "right_hand_weighted_vertices": hand_weighted_verts["Right"],
            "left_hand_weighted_vertices": hand_weighted_verts["Left"],
            "hands": containment,
            "status": "OK",
        }
    )
    return entry


def _print_summary(report: dict[str, Any]) -> None:
    poses = report.get("poses", [])
    chars = report.get("characters", [])
    print(f"=== BLENDER {report['blender_version']} READ-ONLY AUDIT ===")
    if poses:
        ok_count = sum(1 for p in poses if p.get("status") == "PASS")
        anim_count = sum(1 for p in poses if p.get("is_animated"))
        v7400_count = sum(1 for p in poses if p.get("is_v7400"))
        scales = sorted({tuple(p.get("root_scale", [])) for p in poses})
        print(
            f"Poses: {len(poses)} audited | v7400={v7400_count}/{len(poses)} | "
            f"animated={anim_count}/{len(poses)} | pass={ok_count}/{len(poses)} | "
            f"root_scales={scales}"
        )
        print(
            f"{'ID':24s} {'Bytes':>9s} {'Ver':>4s} {'Bones':>5s} {'Frames':>11s} "
            f"{'RotD':>7s} {'LocDmm':>7s} {'SeamDeg':>7s} {'Scale':>8s} {'St':>4s}"
        )
        for p in poses:
            fr = f"{p.get('frame_start', 0):g}..{p.get('frame_end', 0):g}"
            sc = p.get("root_scale", [0])[0]
            print(
                f"{p['id']:24s} {p['file_size_bytes']:9d} {str(p.get('fbx_version')):4s} "
                f"{p.get('bone_count', 0):5d} {fr:>11s} "
                f"{p.get('max_pose_rot_delta_deg', 0):7.2f} "
                f"{p.get('max_pose_loc_delta_mm', 0):7.2f} "
                f"{p.get('seam_rot_deg', 0):7.4f} {sc:8.4f} {p.get('status', '?'):>4s}"
            )

    if chars:
        zero_fw = sum(1 for c in chars if c.get("finger_weighted_vertices", -1) == 0)
        tot_r_n = sum(c["hands"]["Right"]["inside_normal"] for c in chars if "hands" in c)
        tot_l_n = sum(c["hands"]["Left"]["inside_normal"] for c in chars if "hands" in c)
        tot_r_r = sum(c["hands"]["Right"]["inside_ray"] for c in chars if "hands" in c)
        tot_l_r = sum(c["hands"]["Left"]["inside_ray"] for c in chars if "hands" in c)
        tot_r_c = sum(c["hands"]["Right"]["checked"] for c in chars if "hands" in c)
        tot_l_c = sum(c["hands"]["Left"]["checked"] for c in chars if "hands" in c)
        print(
            f"\nCharacters: {len(chars)} audited | zero_finger_weights={zero_fw}/{len(chars)} | "
            f"R_in_norm={tot_r_n}/{tot_r_c} R_in_ray={tot_r_r}/{tot_r_c} | "
            f"L_in_norm={tot_l_n}/{tot_l_c} L_in_ray={tot_l_r}/{tot_l_c}"
        )
        print(
            f"{'ID':24s} {'Grp':>4s} {'Scale':>7s} {'FW':>4s} {'HW_R':>5s} {'HW_L':>5s} "
            f"{'R_n':>5s} {'R_r':>5s} {'R_cm':>6s} {'L_n':>5s} {'L_r':>5s} {'L_cm':>6s}"
        )
        for c in chars:
            rh = c["hands"]["Right"]
            lh = c["hands"]["Left"]
            sc = c.get("armature_scale", [0])[0]
            print(
                f"{c['id']:24s} {c['group'][:4]:>4s} {sc:7.4f} "
                f"{c.get('finger_weighted_vertices', 0):4d} "
                f"{c.get('right_hand_weighted_vertices', 0):5d} "
                f"{c.get('left_hand_weighted_vertices', 0):5d} "
                f"{rh['inside_normal']:2d}/{rh['checked']:<2d} "
                f"{rh['inside_ray']:2d}/{rh['checked']:<2d} "
                f"{(rh['mean_cm'] or 0):6.2f} "
                f"{lh['inside_normal']:2d}/{lh['checked']:<2d} "
                f"{lh['inside_ray']:2d}/{lh['checked']:<2d} "
                f"{(lh['mean_cm'] or 0):6.2f}"
            )


def _parse_args() -> argparse.Namespace:
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser(
        description="Read-only Blender audit for authored hero poses and finger containment."
    )
    parser.add_argument("--json-out", type=str, default="", help="Optional path to write JSON report.")
    parser.add_argument("--only-poses", action="store_true", help="Audit only Idle_Authored_*.fbx clips.")
    parser.add_argument("--only-fingers", action="store_true", help="Audit only the 34 base character FBXs.")
    return parser.parse_args(argv)


def main() -> int:
    args = _parse_args()
    root = _repo_root()
    poses_dir = root / "Game/Assets/Resources/Animations/Hero"
    models_dir = root / "Game/Assets/Resources/Models/Characters"

    run_poses = not args.only_fingers
    run_fingers = not args.only_poses

    tmp_dir = tempfile.mkdtemp(prefix="pe_pose_audit_")
    try:
        report: dict[str, Any] = {
            "blender_version": bpy.app.version_string,
            "mode": "read_only",
            "poses": [],
            "characters": [],
        }

        if run_poses:
            pose_files = sorted(poses_dir.glob("Idle_Authored_*.fbx"))
            for fbx_path in pose_files:
                report["poses"].append(_audit_single_pose(fbx_path))

        if run_fingers:
            char_entries = _list_character_fbxs(models_dir)
            for group, char_id, fbx_path in char_entries:
                if not fbx_path.is_file():
                    report["characters"].append(
                        {"group": group, "id": char_id, "file": fbx_path.name, "status": "FAIL_MISSING_FILE"}
                    )
                    continue
                report["characters"].append(_audit_single_character(group, char_id, fbx_path))

        _print_summary(report)

        if args.json_out:
            out_path = pathlib.Path(args.json_out).resolve()
            out_path.parent.mkdir(parents=True, exist_ok=True)
            out_path.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
            print(f"\nJSON report written to: {out_path}")

        pose_fails = [p for p in report["poses"] if p.get("status") != "PASS"]
        char_fails = [c for c in report["characters"] if c.get("status") != "OK"]
        if pose_fails or char_fails:
            print(
                f"\nAudit warnings/failures: poses={len(pose_fails)} characters={len(char_fails)}",
                file=sys.stderr,
            )
            return 1
        return 0
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)


if __name__ == "__main__":
    raise SystemExit(main())
