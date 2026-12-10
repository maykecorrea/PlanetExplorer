"""Pure-Python Unity .fbx.meta, 78-bone skeleton sync, URP .mat, and PBR texture verifier."""

import math
import os
import re
from typing import Any, Dict, List, Optional, Tuple

import numpy as np
from PIL import Image

from .constants import (
    CLASSES_MATS_REL,
    CLASSES_MODELS_REL,
    CLASSES_TEX_REL,
    CORE_PBR_SLOTS,
    EMISSIVE_PBR_SLOT,
    URP_LIT_SHADER_GUID,
    ClassSpec,
)


def _read_text(path: str) -> str:
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def _extract_guid_from_meta(path: str) -> Optional[str]:
    if not os.path.isfile(path):
        return None
    txt = _read_text(path)
    m = re.search(r"(?m)^guid:\s*([0-9a-fA-F]{32})\s*$", txt)
    return m.group(1).lower() if m else None


def _extract_int(txt: str, key: str) -> Optional[int]:
    m = re.search(rf"(?m)^\s*{re.escape(key)}:\s*(-?\d+)\s*$", txt)
    return int(m.group(1)) if m else None


def _extract_float(txt: str, key: str) -> Optional[float]:
    m = re.search(rf"(?m)^\s*{re.escape(key)}:\s*(-?\d+(?:\.\d+)?)\s*$", txt)
    return float(m.group(1)) if m else None


def _extract_str(txt: str, key: str) -> Optional[str]:
    m = re.search(rf"(?m)^\s*{re.escape(key)}:\s*(.*?)\s*$", txt)
    return m.group(1).strip().strip('"').strip("'") if m else None


def parse_model_meta(meta_path: str) -> Dict[str, Any]:
    """Parse Unity ModelImporter .fbx.meta file."""
    txt = _read_text(meta_path)
    size_bytes = os.path.getsize(meta_path)
    guid = _extract_guid_from_meta(meta_path)

    # Parse externalObjects entries (material remaps)
    ext_objs: List[Dict[str, Any]] = []
    ext_block = re.search(
        r"(?ms)^  externalObjects:\s*\n(.*?)(?=^  [a-zA-Z]|\Z)", txt
    )
    if ext_block:
        body = ext_block.group(1)
        for m in re.finditer(
            r"(?ms)- first:\s*\n\s*type:\s*([^\n]+)\n\s*assembly:\s*([^\n]+)\n\s*name:\s*([^\n]+)\n\s*second:\s*\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*(\d+)\}",
            body,
        ):
            ext_objs.append({
                "type": m.group(1).strip(),
                "assembly": m.group(2).strip(),
                "name": m.group(3).strip(),
                "fileID": int(m.group(4)),
                "guid": m.group(5).lower(),
                "ref_type": int(m.group(6)),
            })

    # Count humanDescription human: and skeleton: entries
    human_count = 0
    skeleton_count = 0
    hd_m = re.search(r"(?ms)^  humanDescription:\s*\n(.*?)(?=^  [a-zA-Z]|\Z)", txt)
    if hd_m:
        hd = hd_m.group(1)
        if not re.search(r"(?m)^\s*human:\s*\[\s*\]\s*$", hd):
            human_count = len(re.findall(r"(?m)^\s*-\s*boneName:", hd))
        if not re.search(r"(?m)^\s*skeleton:\s*\[\s*\]\s*$", hd):
            skeleton_count = len(re.findall(r"(?m)^\s*-\s*name:", hd))

    return {
        "path": meta_path,
        "file_size_bytes": size_bytes,
        "guid": guid,
        "animationType": _extract_int(txt, "animationType"),
        "avatarSetup": _extract_int(txt, "avatarSetup"),
        "globalScale": _extract_float(txt, "globalScale"),
        "useFileScale": _extract_int(txt, "useFileScale"),
        "bakeAxisConversion": _extract_int(txt, "bakeAxisConversion"),
        "materialImportMode": _extract_int(txt, "materialImportMode"),
        "materialLocation": _extract_int(txt, "materialLocation"),
        "externalObjects": ext_objs,
        "human_count": human_count,
        "skeleton_count": skeleton_count,
    }


def parse_idle_meta(meta_path: str) -> Dict[str, Any]:
    """Parse Unity Animation .fbx.meta file (Avatar GUID, 79 skeleton bones, clipAnimations)."""
    txt = _read_text(meta_path)
    guid = _extract_guid_from_meta(meta_path)

    avatar_src_m = re.search(
        r"lastHumanDescriptionAvatarSource:\s*\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*(\d+)\}",
        txt,
    )
    avatar_src_guid = avatar_src_m.group(2).lower() if avatar_src_m else None

    # Parse skeleton bone positions from humanDescription.skeleton
    skeleton_bones: Dict[str, Tuple[float, float, float]] = {}
    human_count = 0
    hd_m = re.search(r"(?ms)^  humanDescription:\s*\n(.*?)(?=^  [a-zA-Z]|\Z)", txt)
    if hd_m:
        hd = hd_m.group(1)
        human_count = len(re.findall(r"(?m)^\s*-\s*boneName:", hd))
        for m in re.finditer(
            r"(?m)^\s*-\s*name:\s*([^\n]+)\n(?:\s*parentName:[^\n]*\n)?\s*position:\s*\{x:\s*([^,\s]+),\s*y:\s*([^,\s]+),\s*z:\s*([^\}\s]+)\}",
            hd,
        ):
            bname = m.group(1).strip().strip('"').strip("'")
            skeleton_bones[bname] = (float(m.group(2)), float(m.group(3)), float(m.group(4)))

    # Parse clipAnimations (first clip entry)
    clip: Dict[str, Any] = {}
    clip_m = re.search(r"(?ms)^    clipAnimations:\s*\n(.*?)(?=^    [a-zA-Z]|^  [a-zA-Z]|\Z)", txt)
    if clip_m:
        cb = clip_m.group(1)
        clip = {
            "name": _extract_str(cb, "name"),
            "takeName": _extract_str(cb, "takeName"),
            "firstFrame": _extract_float(cb, "firstFrame"),
            "lastFrame": _extract_float(cb, "lastFrame"),
            "loopTime": _extract_int(cb, "loopTime"),
            "loopBlend": _extract_int(cb, "loopBlend"),
            "loopBlendOrientation": _extract_int(cb, "loopBlendOrientation"),
            "loopBlendPositionY": _extract_int(cb, "loopBlendPositionY"),
            "loopBlendPositionXZ": _extract_int(cb, "loopBlendPositionXZ"),
            "keepOriginalOrientation": _extract_int(cb, "keepOriginalOrientation"),
            "keepOriginalPositionY": _extract_int(cb, "keepOriginalPositionY"),
            "keepOriginalPositionXZ": _extract_int(cb, "keepOriginalPositionXZ"),
            "heightFromFeet": _extract_int(cb, "heightFromFeet"),
        }

    return {
        "path": meta_path,
        "guid": guid,
        "animationType": _extract_int(txt, "animationType"),
        "avatarSetup": _extract_int(txt, "avatarSetup"),
        "avatar_source_guid": avatar_src_guid,
        "human_count": human_count,
        "skeleton_count": len(skeleton_bones),
        "skeleton_bones": skeleton_bones,
        "clip": clip,
    }


def _rot_mat_xyz_deg(rx: float, ry: float, rz: float):
    cx, sx = math.cos(math.radians(rx)), math.sin(math.radians(rx))
    cy, sy = math.cos(math.radians(ry)), math.sin(math.radians(ry))
    cz, sz = math.cos(math.radians(rz)), math.sin(math.radians(rz))
    return (
        (cy * cz, cz * sx * sy - cx * sz, cx * cz * sy + sx * sz),
        (cy * sz, cx * cz + sx * sy * sz, cx * sy * sz - cz * sx),
        (-sy, cy * sx, cx * cy),
    )


def _mat_mul3(a, b):
    return tuple(tuple(sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)) for i in range(3))


def _mat_vec3(a, v):
    return (
        a[0][0] * v[0] + a[0][1] * v[1] + a[0][2] * v[2],
        a[1][0] * v[0] + a[1][1] * v[1] + a[1][2] * v[2],
        a[2][0] * v[0] + a[2][1] * v[1] + a[2][2] * v[2],
    )


def _fbx_rot_to_unity_mat(pre_deg, lcl_deg):
    r_fbx = _mat_mul3(_rot_mat_xyz_deg(*pre_deg), _rot_mat_xyz_deg(*lcl_deg))
    m = ((-1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0))
    return _mat_mul3(_mat_mul3(m, r_fbx), m)


def verify_78_bone_sync(
    model_fbx: Dict[str, Any],
    idle_meta: Dict[str, Any],
) -> Dict[str, Any]:
    """Verify exact 78-bone Unity skeleton sync matching HeroAuthoredAvatarSync.cs (USF + 3-axis Armature scale + Hips Armature pos/rot)."""
    file_scale = float(model_fbx.get("unit_scale_factor", 100.0)) / 100.0
    sx, sy, sz = model_fbx.get("armature_scale_vec", (float(model_fbx.get("armature_scale", 1.0)),) * 3)
    atx, aty, atz = model_fbx.get("armature_pos", (0.0, 0.0, 0.0))
    arm_pos_u = (-atx * file_scale, +aty * file_scale, +atz * file_scale)
    arm_rot_u = _fbx_rot_to_unity_mat(
        model_fbx.get("armature_pre_rot", (0.0, 0.0, 0.0)),
        model_fbx.get("armature_rot", (0.0, 0.0, 0.0)),
    )
    fbx_bones = model_fbx.get("mixamo_bones", {})
    meta_bones = idle_meta.get("skeleton_bones", {})

    missing = []
    max_drift_mm = 0.0
    worst_bone = ""
    hips_dy_mm = 0.0
    checked = 0

    for bname, bdata in fbx_bones.items():
        if bname not in meta_bones:
            missing.append(bname)
            continue
        tx, ty, tz = bdata["t"]
        exp_x = -tx * file_scale * sx
        exp_y = +ty * file_scale * sy
        exp_z = +tz * file_scale * sz
        if bname == "mixamorig:Hips":
            rx, ry, rz = _mat_vec3(arm_rot_u, (exp_x, exp_y, exp_z))
            exp_x = arm_pos_u[0] + rx
            exp_y = arm_pos_u[1] + ry
            exp_z = arm_pos_u[2] + rz
        mx, my, mz = meta_bones[bname]
        err_mm = math.sqrt((mx - exp_x) ** 2 + (my - exp_y) ** 2 + (mz - exp_z) ** 2) * 1000.0
        checked += 1
        if err_mm > max_drift_mm:
            max_drift_mm = err_mm
            worst_bone = bname
        if bname == "mixamorig:Hips":
            hips_dy_mm = (my - exp_y) * 1000.0

    return {
        "checked_bones": checked,
        "missing_bones": missing,
        "max_drift_mm": max_drift_mm,
        "worst_bone": worst_bone,
        "hips_dy_mm": hips_dy_mm,
        "model_arm_scale": float(sx) * file_scale,
    }


def verify_material_and_pbr_chain(
    repo_root: str,
    cls: ClassSpec,
    model_fbx: Dict[str, Any],
    model_meta: Dict[str, Any],
) -> Dict[str, Any]:
    """Verify 5-hop Material/Visual-Guard chain: FBX mat -> .fbx.meta -> .mat URP Lit -> PBR PNGs."""
    issues: List[str] = []

    fbx_mats = model_fbx.get("material_names", [])
    fbx_has_expected_mat = cls.mat_name in fbx_mats
    if not fbx_has_expected_mat:
        issues.append(f"FBX material slot missing '{cls.mat_name}' (found: {fbx_mats})")

    mat_path = os.path.join(repo_root, CLASSES_MATS_REL, f"{cls.mat_name}.mat")
    mat_meta_path = mat_path + ".meta"
    mat_exists = os.path.isfile(mat_path) and os.path.isfile(mat_meta_path)
    mat_guid = _extract_guid_from_meta(mat_meta_path) if mat_exists else None
    if not mat_exists or not mat_guid:
        issues.append(f"Missing material or meta: {cls.mat_name}.mat(.meta)")

    # Check externalObjects binding in Model .fbx.meta
    ext_match = None
    for ext in model_meta.get("externalObjects", []):
        if ext.get("name") == cls.mat_name and ext.get("type") == "UnityEngine:Material":
            ext_match = ext
            break
    ext_guid_ok = bool(ext_match and mat_guid and ext_match["guid"] == mat_guid)
    if not ext_guid_ok:
        issues.append(
            f"externalObjects mismatch for {cls.mat_name}: meta={ext_match.get('guid') if ext_match else None} vs mat={mat_guid}"
        )

    # Check URP Lit shader & texture slots in .mat
    shader_guid = None
    shader_ok = False
    slot_results: Dict[str, Dict[str, Any]] = {}
    if mat_exists:
        mtxt = _read_text(mat_path)
        sm = re.search(r"m_Shader:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*\d+\}", mtxt)
        shader_guid = sm.group(1).lower() if sm else None
        shader_ok = shader_guid == URP_LIT_SHADER_GUID
        if not shader_ok:
            issues.append(f"Shader GUID {shader_guid} != URP Lit {URP_LIT_SHADER_GUID}")

        required_slots = list(CORE_PBR_SLOTS)
        if cls.has_emissive:
            required_slots.append(EMISSIVE_PBR_SLOT)

        for prop_name, tex_suffix, min_dim in required_slots:
            tex_path = os.path.join(repo_root, CLASSES_TEX_REL, f"{cls.model_stem}_{tex_suffix}.png")
            tex_meta_path = tex_path + ".meta"
            tex_guid = _extract_guid_from_meta(tex_meta_path)
            # Find prop_name m_Texture guid in .mat
            pm = re.search(
                rf"(?ms)-\s*{re.escape(prop_name)}:\s*\n\s*m_Texture:\s*\{{fileID:\s*\d+,\s*guid:\s*([0-9a-fA-F]{{32}}),",
                mtxt,
            )
            linked_guid = pm.group(1).lower() if pm else None
            dims = (0, 0)
            valid_png = False
            mode = ""
            is_square_pot = False
            pixel_std = 0.0
            if os.path.isfile(tex_path):
                try:
                    with Image.open(tex_path) as im:
                        dims = im.size
                        w_im, h_im = dims
                        mode = im.mode
                        is_square_pot = w_im == h_im and w_im > 0 and (w_im & (w_im - 1)) == 0
                        if prop_name == "_MetallicGlossMap":
                            # Split bands before resizing so A=0 (matte smoothness) never premultiplies R (metallic)
                            im_stat = im.convert("RGBA") if mode in ("P", "PA", "LA") else im
                            pixel_std = round(
                                max(
                                    float(np.asarray(b.resize((128, 128)), dtype=np.float32).std())
                                    for b in im_stat.split()
                                ),
                                2,
                            )
                        else:
                            # Drop Alpha before resizing so varying Alpha never fakes RGB detail or premultiplies RGB
                            if mode in ("RGBA", "P", "PA"):
                                im_stat = im.convert("RGB")
                            elif mode == "LA":
                                im_stat = im.convert("L")
                            else:
                                im_stat = im
                            arr = np.asarray(im_stat.resize((128, 128)), dtype=np.float32)
                            pixel_std = round(
                                float(arr.std(axis=(0, 1)).max() if arr.ndim == 3 else arr.std()),
                                2,
                            )
                        valid_png = w_im >= min_dim and h_im >= min_dim
                except Exception:
                    valid_png = False
            slot_ok = bool(tex_guid and linked_guid and tex_guid == linked_guid and valid_png)
            if not slot_ok:
                issues.append(
                    f"Slot {prop_name} ({tex_suffix}): linked={linked_guid} file_guid={tex_guid} dims={dims} min={min_dim}"
                )
            slot_results[prop_name] = {
                "suffix": tex_suffix,
                "linked_guid": linked_guid,
                "file_guid": tex_guid,
                "dims": dims,
                "min_dim": min_dim,
                "mode": mode,
                "is_square_pot": is_square_pot,
                "pixel_std": pixel_std,
                "ok": slot_ok,
            }

    return {
        "class_id": cls.class_id,
        "mat_name": cls.mat_name,
        "fbx_material_names": fbx_mats,
        "fbx_has_expected_mat": fbx_has_expected_mat,
        "mat_exists": mat_exists,
        "mat_guid": mat_guid,
        "ext_guid_ok": ext_guid_ok,
        "shader_guid": shader_guid,
        "shader_ok": shader_ok,
        "slots": slot_results,
        "issues": issues,
        "ok": len(issues) == 0,
    }


def compute_albedo_mean_rgb(repo_root: str, model_stem: str) -> Tuple[float, float, float]:
    """Compute downsampled mean RGB of a class albedo PNG (used for Class_17 vs Class_16 check)."""
    tex_path = os.path.join(repo_root, CLASSES_TEX_REL, f"{model_stem}_albedo.png")
    with Image.open(tex_path) as im:
        small = im.convert("RGB").resize((128, 128))
        px = list(small.getdata())
    n = len(px)
    return (
        sum(p[0] for p in px) / n,
        sum(p[1] for p in px) / n,
        sum(p[2] for p in px) / n,
    )
