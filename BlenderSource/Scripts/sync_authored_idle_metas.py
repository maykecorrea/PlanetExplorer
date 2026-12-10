#!/usr/bin/env python3
"""
PlanetExplorer — Feature F6 Deterministic Offline Unity `.fbx.meta` Sync & Checker.

Pure Python 3.12 (ZERO Blender or Unity Editor dependency). Replicates
`Game/Assets/Scripts/Editor/HeroAuthoredAvatarSync.cs` deterministically offline
to `< 0.2 µm` accuracy (< 5 µm contract):
  - Parses binary FBX (7400 and 7500+) directly to read `GlobalSettings.UnitScaleFactor`,
    `Armature` transforms, all 78 `mixamorig:*` bone translations, and `Take 'Scene'` bounds.
  - Cross-checks every bone against canonical `Hero_TPose_Avatar.fbx` scaled by
    `Armature.Scale / 0.01` to detect corrupted bone geometry (e.g. legacy Class_12).
  - Performs surgical, text-preserving line-scanner/regex edits on Unity YAML `.meta` files
    (NEVER `yaml.safe_dump`), preserving GUIDs, `externalObjects` (`Mat_Class_*`),
    `Hero_TPose_Avatar(Clone)`, rotations, scales, field ordering, and exact line endings.
  - Supports `--sync-model-meta` to reset stale `human:` / `skeleton:` blocks in
    `Class_XX_*.fbx.meta` while strictly safeguarding `guid` & `externalObjects`
    (`docs/INTERACTABLE_VISUAL_GUARD.md`).
  - Hard-blocks any write to live excluded `08 cibermonge` files (exit code 2) while
    allowing read-only `--check --class cibermonge`.

Exit Codes:
  0 = All checks / syncs succeeded cleanly
  1 = One or more verification checks failed (drift > tol_um, wrong GUID/clip, stale meta, anomaly)
  2 = Invalid CLI usage, missing file, or attempted write to excluded live `08 cibermonge`
"""

from __future__ import annotations

import argparse
import json
import math
import os
from pathlib import Path
import re
import struct
import sys
import tempfile
import zlib
from typing import Any, Dict, List, Optional, Sequence, Tuple

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline import (
    ANIM_HERO_DIR,
    CLASS_REGISTRY,
    MIXAMO_TPOSE_FBX,
    PROJECT_ROOT,
    UNITY_CLASSES_DIR,
    is_excluded_class,
    resolve_class_entry,
    resolve_repo_path,
)

FBX_TICKS_PER_SEC = 46186158000
TICKS_PER_FRAME_30FPS = 1539538600  # Exact integer: 46186158000 // 30

EXCLUDED_LIVE_PATHS = frozenset(
    {
        os.path.realpath(os.path.join(UNITY_CLASSES_DIR, "Class_08_Cibermonge.fbx.meta")),
        os.path.realpath(os.path.join(ANIM_HERO_DIR, "Idle_Authored_cibermonge.fbx.meta")),
    }
)


def _safe_resolve_path(path_str: str) -> Path:
    try:
        return Path(path_str).expanduser().resolve(strict=False)
    except (RuntimeError, OSError) as exc:
        raise ValueError(f"Symlink loop or unresolvable path: '{path_str}' ({exc})") from exc


def is_excluded_live_write_path(dst_path: Optional[str]) -> bool:
    """Return True if dst_path resolves (including symlinks/dangling symlinks/'..') inside PROJECT_ROOT
    and references excluded benchmark class 08 cibermonge (covers all 25 live files + any class_08_/cibermonge path)."""
    if not dst_path:
        return False
    root = _safe_resolve_path(PROJECT_ROOT)
    raw_s = str(dst_path).replace("\\", "/")
    candidates = [_safe_resolve_path(raw_s)]
    if not os.path.isabs(raw_s):
        candidates.append(_safe_resolve_path(resolve_repo_path(raw_s)))
    for cand in candidates:
        if str(cand) in EXCLUDED_LIVE_PATHS:
            return True
        try:
            rel = cand.relative_to(root)
        except ValueError:
            continue
        rel_l = rel.as_posix().lower()
        if "cibermonge" in rel_l or "class_08_" in rel_l:
            return True
    return False


def assert_not_excluded_live_write(dst_path: Optional[str], context: str = "write") -> None:
    if is_excluded_live_write_path(dst_path):
        raise PermissionError(
            f"FORBIDDEN {context.upper()}: '{dst_path}' resolves inside repository root to excluded "
            "live 08 cibermonge benchmark asset!"
        )

# Expected clip settings for every Idle_Authored_<id>.fbx.meta
REQUIRED_CLIP_FIELDS: Tuple[Tuple[str, str], ...] = (
    ("name", "Scene"),
    ("takeName", "Scene"),
    ("firstFrame", "1"),
    ("lastFrame", "204"),
    ("loopTime", "1"),
    ("loopBlend", "1"),
    ("loopBlendOrientation", "1"),
    ("loopBlendPositionY", "1"),
    ("loopBlendPositionXZ", "0"),
    ("keepOriginalOrientation", "1"),
    ("keepOriginalPositionY", "1"),
    ("keepOriginalPositionXZ", "1"),
    ("heightFromFeet", "0"),
)

# Expected ModelImporter fields on canonical 116-line Class_XX_*.fbx.meta
REQUIRED_MODEL_META_FIELDS: Tuple[Tuple[str, str], ...] = (
    ("animationType", "3"),
    ("avatarSetup", "1"),
    ("autoGenerateAvatarMappingIfUnspecified", "1"),
    ("bakeAxisConversion", "0"),
    ("useFileScale", "1"),
    ("materialImportMode", "2"),
)


# ---------------------------------------------------------------------------
# Pure-Python Quaternion / Vector Math (Unity Left-Handed Convention)
# ---------------------------------------------------------------------------


def _quat_mul(a: Tuple[float, float, float, float], b: Tuple[float, float, float, float]) -> Tuple[float, float, float, float]:
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    )


def _quat_axis_angle(ax: float, ay: float, az: float, rad: float) -> Tuple[float, float, float, float]:
    h = 0.5 * rad
    s = math.sin(h)
    return (ax * s, ay * s, az * s, math.cos(h))


def euler_fbx_xyz_to_unity_quat(rx_deg: float, ry_deg: float, rz_deg: float) -> Tuple[float, float, float, float]:
    """
    Convert FBX right-handed XYZ Euler degrees to Unity left-handed quaternion.
    Reflecting X -> -X maps (rx, ry, rz) -> (+rx, -ry, -rz), composed Rz * Ry * Rx.
    """
    qx = _quat_axis_angle(1.0, 0.0, 0.0, math.radians(rx_deg))
    qy = _quat_axis_angle(0.0, 1.0, 0.0, math.radians(-ry_deg))
    qz = _quat_axis_angle(0.0, 0.0, 1.0, math.radians(-rz_deg))
    return _quat_mul(qz, _quat_mul(qy, qx))


def quat_rot_vec(q: Tuple[float, float, float, float], v: Tuple[float, float, float]) -> Tuple[float, float, float]:
    qx, qy, qz, qw = q
    vx, vy, vz = v
    tx = 2.0 * (qy * vz - qz * vy)
    ty = 2.0 * (qz * vx - qx * vz)
    tz = 2.0 * (qx * vy - qy * vx)
    return (
        vx + qw * tx + (qy * tz - qz * ty),
        vy + qw * ty + (qz * tx - qx * tz),
        vz + qw * tz + (qx * ty - qy * tx),
    )


def vec_add(a: Tuple[float, float, float], b: Tuple[float, float, float]) -> Tuple[float, float, float]:
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


# ---------------------------------------------------------------------------
# Pure-Python Binary FBX Parser (Versions 7400 & 7500+)
# ---------------------------------------------------------------------------


MAX_FBX_ARRAY_BYTES = 16 * 1024 * 1024  # 16 MiB anti-decompression-bomb cap


def _as_fbx_int(val: Any, ctx: str) -> int:
    if isinstance(val, bool) or not isinstance(val, int):
        raise ValueError(f"Corrupt binary FBX: expected integer for {ctx}, got {type(val).__name__}")
    return int(val)


def _as_fbx_float(val: Any, ctx: str) -> float:
    if isinstance(val, bool) or not isinstance(val, (int, float)):
        raise ValueError(f"Corrupt binary FBX: expected numeric value for {ctx}, got {type(val).__name__}")
    return float(val)


def _read_fbx_nodes(
    data: bytes,
    start: int,
    end: int,
    is64: bool,
    decode_arrays: bool = False,
    read_anim_curves: bool = False,
    _depth: int = 0,
) -> List[Tuple[str, List[Any], List[Any]]]:
    if _depth > 64:
        raise ValueError("Corrupt binary FBX: node nesting depth exceeds 64")
    if start < 0 or end > len(data) or start > end:
        raise ValueError(f"Corrupt binary FBX: invalid slice bounds [{start}, {end}] for len={len(data)}")

    nodes: List[Tuple[str, List[Any], List[Any]]] = []
    pos = start
    hdr_fmt = "<QQQ" if is64 else "<III"
    hdr_sz = 24 if is64 else 12
    null_sz = 25 if is64 else 13
    elem_sizes = {"f": 4, "d": 8, "l": 8, "i": 4, "b": 1}
    fmt_map = {"f": "f", "d": "d", "l": "q", "i": "i", "b": "B"}

    try:
        while pos + null_sz <= end:
            end_off, num_props, prop_list_len = struct.unpack_from(hdr_fmt, data, pos)
            name_len = data[pos + hdr_sz]
            if end_off == 0 and num_props == 0 and prop_list_len == 0 and name_len == 0:
                break
            if end_off <= pos or end_off > end:
                raise ValueError(
                    f"Corrupt binary FBX node at byte {pos}: end_off={end_off} outside valid range ({pos}, {end}]"
                )
            p = pos + hdr_sz + 1
            if p + name_len > end_off:
                raise ValueError(
                    f"Corrupt binary FBX node at byte {pos}: name_len={name_len} exceeds end_off={end_off}"
                )
            name = data[p : p + name_len].decode("utf-8", errors="replace")
            p += name_len
            props_end = p + prop_list_len
            if props_end > end_off:
                raise ValueError(
                    f"Corrupt binary FBX node {name!r} at byte {pos}: prop_list_len={prop_list_len} exceeds end_off={end_off}"
                )

            props: List[Any] = []
            parse_arr = decode_arrays or (read_anim_curves and name in ("KeyTime", "KeyValueFloat"))
            for _ in range(num_props):
                if p >= props_end:
                    raise ValueError(
                        f"Corrupt binary FBX node {name!r} at byte {pos}: truncated property list at byte {p}"
                    )
                tc = chr(data[p])
                p += 1
                if tc == "Y":
                    if p + 2 > props_end:
                        raise ValueError(f"Truncated FBX 'Y' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<h", data, p)[0])
                    p += 2
                elif tc == "C":
                    if p + 1 > props_end:
                        raise ValueError(f"Truncated FBX 'C' property in node {name!r} at byte {p}")
                    props.append(bool(data[p]))
                    p += 1
                elif tc == "I":
                    if p + 4 > props_end:
                        raise ValueError(f"Truncated FBX 'I' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<i", data, p)[0])
                    p += 4
                elif tc == "F":
                    if p + 4 > props_end:
                        raise ValueError(f"Truncated FBX 'F' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<f", data, p)[0])
                    p += 4
                elif tc == "D":
                    if p + 8 > props_end:
                        raise ValueError(f"Truncated FBX 'D' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<d", data, p)[0])
                    p += 8
                elif tc == "L":
                    if p + 8 > props_end:
                        raise ValueError(f"Truncated FBX 'L' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<q", data, p)[0])
                    p += 8
                elif tc in ("S", "R"):
                    if p + 4 > props_end:
                        raise ValueError(f"Truncated FBX '{tc}' length in node {name!r} at byte {p}")
                    ln = struct.unpack_from("<I", data, p)[0]
                    p += 4
                    if p + ln > props_end:
                        raise ValueError(f"Truncated FBX '{tc}' payload (len={ln}) in node {name!r} at byte {p}")
                    raw = data[p : p + ln]
                    props.append(raw.decode("utf-8", errors="replace") if tc == "S" else raw)
                    p += ln
                elif tc in elem_sizes:
                    if p + 12 > props_end:
                        raise ValueError(f"Truncated FBX array header '{tc}' in node {name!r} at byte {p}")
                    arr_len, enc, comp_len = struct.unpack_from("<III", data, p)
                    p += 12
                    if p + comp_len > props_end:
                        raise ValueError(
                            f"Truncated FBX array payload '{tc}' (comp_len={comp_len}) in node {name!r} at byte {p}"
                        )
                    chunk = data[p : p + comp_len]
                    p += comp_len
                    if parse_arr:
                        expected_bytes = arr_len * elem_sizes[tc]
                        if arr_len < 0 or expected_bytes > MAX_FBX_ARRAY_BYTES:
                            raise ValueError(
                                f"FBX array '{tc}' in node {name!r} exceeds cap "
                                f"({expected_bytes} bytes > {MAX_FBX_ARRAY_BYTES})"
                            )
                        if enc == 1:
                            decomp = zlib.decompressobj()
                            raw = decomp.decompress(chunk, expected_bytes + 1)
                            if decomp.unconsumed_tail or not decomp.eof or len(raw) != expected_bytes:
                                raise ValueError(
                                    f"FBX array '{tc}' in node {name!r} decompression size mismatch or trailing data "
                                    f"(expected {expected_bytes} bytes, got {len(raw)})"
                                )
                        elif enc == 0:
                            raw = chunk
                            if len(raw) != expected_bytes:
                                raise ValueError(
                                    f"Corrupt FBX array '{tc}' in node {name!r}: expected {expected_bytes} bytes, got {len(raw)}"
                                )
                        else:
                            raise ValueError(f"Unsupported FBX array encoding {enc} in node {name!r}")
                        props.append(struct.unpack(f"<{arr_len}{fmt_map[tc]}", raw))
                    else:
                        props.append(None)
                else:
                    raise ValueError(f"Unsupported FBX property type {tc!r} at byte {p}")

            children: List[Any] = []
            if p < end_off:
                if end_off - p < null_sz:
                    raise ValueError(
                        f"Corrupt binary FBX node {name!r} at byte {pos}: trailing bytes ({end_off - p}) < null sentinel ({null_sz})"
                    )
                # Skip heavy mesh/skin/video subtrees completely by jumping directly to end_off
                if name in ("Geometry", "Deformer", "Video", "Material", "Texture"):
                    pass
                elif not read_anim_curves and name in ("AnimationCurve", "AnimationCurveNode", "AnimationLayer", "AnimationStack"):
                    pass
                else:
                    children = _read_fbx_nodes(
                        data,
                        p,
                        end_off - null_sz,
                        is64,
                        decode_arrays=(read_anim_curves and name == "AnimationCurve"),
                        read_anim_curves=read_anim_curves,
                        _depth=_depth + 1,
                    )
            nodes.append((name, props, children))
            pos = end_off
    except (struct.error, zlib.error, MemoryError) as exc:
        raise ValueError(f"Corrupt binary FBX stream: {exc}") from exc
    return nodes


def parse_fbx_rig(path: str, read_anim_curves: bool = False) -> Dict[str, Any]:
    """Parse binary FBX (7400/7500+) extracting UnitScaleFactor, Armature, mixamorig:* models, and Takes."""
    with open(path, "rb") as rf:
        data = rf.read()
    if len(data) < 27 or data[:21] != b"Kaydara FBX Binary  \x00":
        raise ValueError(f"Not a valid Kaydara Binary FBX file: {path}")
    version = struct.unpack_from("<I", data, 23)[0]
    is64 = version >= 7500
    top = _read_fbx_nodes(data, 27, len(data), is64, decode_arrays=False, read_anim_curves=read_anim_curves)

    unit_scale_factor = 1.0
    models: Dict[str, Dict[str, Tuple[float, float, float]]] = {}
    model_by_id: Dict[int, str] = {}
    takes: Dict[str, Tuple[float, float]] = {}
    curve_nodes: Dict[int, str] = {}
    curves: Dict[int, Tuple[Tuple[int, ...], Tuple[float, ...]]] = {}
    conns: List[Tuple[int, int, str]] = []

    for name, props, children in top:
        if name == "GlobalSettings":
            for sn, _, sch in children:
                if sn == "Properties70":
                    for pn, pprops, _ in sch:
                        if pn == "P" and len(pprops) >= 5 and pprops[0] == "UnitScaleFactor":
                            unit_scale_factor = _as_fbx_float(pprops[4], "GlobalSettings.UnitScaleFactor")
        elif name == "Takes":
            for tn, tprops, tch in children:
                if tn == "Take" and tprops:
                    tname = str(tprops[0])
                    for sn, sprops, _ in tch:
                        if sn == "LocalTime" and len(sprops) >= 2:
                            t0 = _as_fbx_float(sprops[0], f"Take.{tname}.LocalTime[0]")
                            t1 = _as_fbx_float(sprops[1], f"Take.{tname}.LocalTime[1]")
                            if not (math.isfinite(t0) and math.isfinite(t1)):
                                raise ValueError(f"Corrupt binary FBX: non-finite LocalTime in Take '{tname}'")
                            takes[tname] = (
                                t0 / float(TICKS_PER_FRAME_30FPS),
                                t1 / float(TICKS_PER_FRAME_30FPS),
                            )
        elif name == "Objects":
            for on, oprops, och in children:
                if on == "Model" and len(oprops) >= 2:
                    oid = _as_fbx_int(oprops[0], "Model.id")
                    mname = str(oprops[1]).split("\x00")[0]
                    if mname == "Armature" or mname.startswith("mixamorig:"):
                        p70: Dict[str, Tuple[float, float, float]] = {}
                        for sn, _, sch in och:
                            if sn == "Properties70":
                                for pn, pprops, _ in sch:
                                    if pn == "P" and len(pprops) >= 7 and pprops[0] in (
                                        "Lcl Translation",
                                        "Lcl Rotation",
                                        "PreRotation",
                                        "Lcl Scaling",
                                    ):
                                        pname = str(pprops[0])
                                        p70[pname] = (
                                            _as_fbx_float(pprops[4], f"{mname}.{pname}.x"),
                                            _as_fbx_float(pprops[5], f"{mname}.{pname}.y"),
                                            _as_fbx_float(pprops[6], f"{mname}.{pname}.z"),
                                        )
                        models[mname] = p70
                        model_by_id[oid] = mname
                elif read_anim_curves and on == "AnimationCurveNode" and len(oprops) >= 2:
                    curve_nodes[_as_fbx_int(oprops[0], "AnimationCurveNode.id")] = str(oprops[1]).split("\x00")[0]
                elif read_anim_curves and on == "AnimationCurve" and len(oprops) >= 1:
                    cid = _as_fbx_int(oprops[0], "AnimationCurve.id")
                    kt: Tuple[int, ...] = ()
                    kv: Tuple[float, ...] = ()
                    for sn, sprops, _ in och:
                        if sn == "KeyTime" and sprops and sprops[0] is not None:
                            if not isinstance(sprops[0], tuple):
                                raise ValueError(
                                    f"Corrupt binary FBX: AnimationCurve {cid} KeyTime is {type(sprops[0]).__name__}, expected tuple"
                                )
                            kt = sprops[0]
                        elif sn == "KeyValueFloat" and sprops and sprops[0] is not None:
                            if not isinstance(sprops[0], tuple):
                                raise ValueError(
                                    f"Corrupt binary FBX: AnimationCurve {cid} KeyValueFloat is {type(sprops[0]).__name__}, expected tuple"
                                )
                            kv = sprops[0]
                    curves[cid] = (kt, kv)
        elif read_anim_curves and name == "Connections":
            for cn, cprops, _ in children:
                if cn == "C" and len(cprops) >= 3:
                    conns.append(
                        (
                            _as_fbx_int(cprops[1], "Connection.src"),
                            _as_fbx_int(cprops[2], "Connection.dst"),
                            str(cprops[3]) if len(cprops) >= 4 else "",
                        )
                    )

    out: Dict[str, Any] = {
        "path": path,
        "version": version,
        "unit_scale_factor": unit_scale_factor,
        "models": models,
        "takes": takes,
    }

    if read_anim_curves:
        # Inspect RightArm/LeftArm Lcl Rotation curves for Frame-1 T-Pose pop
        model_rot_cn: Dict[str, int] = {}
        for src_id, dst_id, label in conns:
            if src_id in curve_nodes and dst_id in model_by_id and label == "Lcl Rotation":
                model_rot_cn[model_by_id[dst_id]] = src_id
        anim_check: Dict[str, Any] = {"tpose_pop": False, "bones": {}}
        for bname in ("mixamorig:RightArm", "mixamorig:LeftArm"):
            cn_id = model_rot_cn.get(bname)
            if cn_id is None:
                continue
            axes: Dict[str, Tuple[Tuple[int, ...], Tuple[float, ...]]] = {}
            for src_id, dst_id, label in conns:
                if dst_id == cn_id and src_id in curves and label in ("d|X", "d|Y", "d|Z"):
                    axes[label] = curves[src_id]
            if len(axes) == 3:
                for ax_k in ("d|X", "d|Y", "d|Z"):
                    kt_ax, kv_ax = axes[ax_k]
                    if len(kt_ax) < 2 or len(kv_ax) < 2:
                        raise ValueError(
                            f"Corrupt binary FBX animation curve for {bname} {ax_k}: "
                            f"expected >= 2 keys, got times={len(kt_ax)}, values={len(kv_ax)}"
                        )
                    if len(kt_ax) != len(kv_ax):
                        raise ValueError(
                            f"Corrupt binary FBX animation curve for {bname} {ax_k}: "
                            f"times={len(kt_ax)} != values={len(kv_ax)}"
                        )
                rest_r = models.get(bname, {}).get("Lcl Rotation", (0.0, 0.0, 0.0))
                f1 = [_as_fbx_float(axes[k][1][0], f"{bname}.{k}[0]") for k in ("d|X", "d|Y", "d|Z")]
                f2 = [_as_fbx_float(axes[k][1][1], f"{bname}.{k}[1]") for k in ("d|X", "d|Y", "d|Z")]
                fend = [_as_fbx_float(axes[k][1][-1], f"{bname}.{k}[-1]") for k in ("d|X", "d|Y", "d|Z")]
                t_first = _as_fbx_float(axes["d|X"][0][0], f"{bname}.d|X.time[0]")
                t_last = _as_fbx_float(axes["d|X"][0][-1], f"{bname}.d|X.time[-1]")
                if not all(math.isfinite(c) for c in (list(rest_r) + f1 + f2 + fend + [t_first, t_last])):
                    raise ValueError(f"Corrupt binary FBX animation curve for {bname}: non-finite curve key values")
                d_rest = math.sqrt(sum((a - b) ** 2 for a, b in zip(f1, rest_r)))
                d_step = math.sqrt(sum((a - b) ** 2 for a, b in zip(f2, f1)))
                d_loop = math.sqrt(sum((a - b) ** 2 for a, b in zip(f1, fend)))
                pop = (d_rest < 2.0 and d_step > 15.0) or (d_step > 25.0)
                if pop:
                    anim_check["tpose_pop"] = True
                anim_check["bones"][bname] = {
                    "n_keys": len(axes["d|X"][0]),
                    "first_frame": round(t_first / float(TICKS_PER_FRAME_30FPS), 3),
                    "last_frame": round(t_last / float(TICKS_PER_FRAME_30FPS), 3),
                    "rest_diff_f1_deg": round(d_rest, 2),
                    "step_f1_to_f2_deg": round(d_step, 2),
                    "loop_err_deg": round(d_loop, 4),
                    "tpose_pop": pop,
                }
        out["anim_check"] = anim_check

    return out


# ---------------------------------------------------------------------------
# Canonical 78-Bone Reference Table (Loaded Lazily from Hero_TPose_Avatar.fbx)
# ---------------------------------------------------------------------------


_CACHED_CANONICAL_REF: Optional[Tuple[Tuple[str, ...], Dict[str, Tuple[float, float, float]]]] = None


def get_canonical_ref_at_001() -> Tuple[Tuple[str, ...], Dict[str, Tuple[float, float, float]]]:
    """
    Load canonical 78 `mixamorig:*` bone local positions at `Armature.Scale = 0.01`
    directly from `Hero_TPose_Avatar.fbx`. Cached in-process.
    """
    global _CACHED_CANONICAL_REF
    if _CACHED_CANONICAL_REF is not None:
        return _CACHED_CANONICAL_REF

    if not os.path.exists(MIXAMO_TPOSE_FBX):
        raise FileNotFoundError(f"Canonical reference FBX missing: {MIXAMO_TPOSE_FBX}")

    rig = parse_fbx_rig(MIXAMO_TPOSE_FBX, read_anim_curves=False)
    fbx_file_scale = rig["unit_scale_factor"] / 100.0
    arm = rig["models"].get("Armature", {})
    arm_scl = arm.get("Lcl Scaling", (1.0, 1.0, 1.0))
    eff_s = (arm_scl[0] * fbx_file_scale, arm_scl[1] * fbx_file_scale, arm_scl[2] * fbx_file_scale)

    bones = tuple(sorted(k for k in rig["models"].keys() if k.startswith("mixamorig:")))
    ref_pos: Dict[str, Tuple[float, float, float]] = {}
    for bn in bones:
        bt = rig["models"][bn].get("Lcl Translation", (0.0, 0.0, 0.0))
        mb_u = (-bt[0] * fbx_file_scale, bt[1] * fbx_file_scale, bt[2] * fbx_file_scale)
        p = (mb_u[0] * arm_scl[0], mb_u[1] * arm_scl[1], mb_u[2] * arm_scl[2])
        # Normalize to canonical effective scale == 0.01
        ref_pos[bn] = (
            p[0] * (0.01 / eff_s[0]),
            p[1] * (0.01 / eff_s[1]),
            p[2] * (0.01 / eff_s[2]),
        )

    _CACHED_CANONICAL_REF = (bones, ref_pos)
    return _CACHED_CANONICAL_REF


def compute_expected_bone_positions(
    fbx_rig: Dict[str, Any],
) -> Tuple[Dict[str, Tuple[float, float, float]], List[Dict[str, Any]], Tuple[float, float, float]]:
    """
    Exact Python replication of `HeroAuthoredAvatarSync.cs:29-43` (0.03 um parity on 08 cibermonge).
    Returns `(expected_positions_by_bone, anomalies_vs_canonical_ref, effective_arm_scale)`.
    """
    canon_bones, ref_pos_at_001 = get_canonical_ref_at_001()
    usf = _as_fbx_float(fbx_rig.get("unit_scale_factor"), "unit_scale_factor")
    if not math.isfinite(usf) or usf <= 0.0:
        raise ValueError(f"Invalid unit_scale_factor={usf!r} in FBX '{fbx_rig.get('path')}'")
    fbx_file_scale = usf / 100.0

    arm = fbx_rig["models"].get("Armature")
    if arm is None:
        raise ValueError(f"FBX '{fbx_rig['path']}' is missing 'Armature' model node!")

    arm_tr = arm.get("Lcl Translation", (0.0, 0.0, 0.0))
    arm_rot = arm.get("Lcl Rotation", (0.0, 0.0, 0.0))
    arm_pre = arm.get("PreRotation", (0.0, 0.0, 0.0))
    arm_scl = arm.get("Lcl Scaling", (1.0, 1.0, 1.0))

    for label, vec in (
        ("Armature.Lcl Translation", arm_tr),
        ("Armature.Lcl Rotation", arm_rot),
        ("Armature.PreRotation", arm_pre),
        ("Armature.Lcl Scaling", arm_scl),
    ):
        if not isinstance(vec, (tuple, list)) or len(vec) != 3 or not all(
            isinstance(c, (int, float)) and not isinstance(c, bool) and math.isfinite(float(c)) for c in vec
        ):
            raise ValueError(f"Non-finite or invalid {label}={vec!r} in FBX '{fbx_rig.get('path')}'")

    arm_pos_u = (-arm_tr[0] * fbx_file_scale, arm_tr[1] * fbx_file_scale, arm_tr[2] * fbx_file_scale)
    arm_rot_u = _quat_mul(
        euler_fbx_xyz_to_unity_quat(*arm_pre),
        euler_fbx_xyz_to_unity_quat(*arm_rot),
    )
    eff_scale = (arm_scl[0] * fbx_file_scale, arm_scl[1] * fbx_file_scale, arm_scl[2] * fbx_file_scale)
    if not all(math.isfinite(c) for c in arm_pos_u) or not all(math.isfinite(c) for c in arm_rot_u):
        raise ValueError(f"Non-finite Armature transform in FBX '{fbx_rig.get('path')}'")
    if not all(math.isfinite(s) and s > 0.0 for s in eff_scale):
        raise ValueError(f"Invalid effective Armature scale {eff_scale!r} in FBX '{fbx_rig.get('path')}'")

    expected: Dict[str, Tuple[float, float, float]] = {}
    anomalies: List[Dict[str, Any]] = []

    for bname in canon_bones:
        if bname in fbx_rig["models"]:
            bt = fbx_rig["models"][bname].get("Lcl Translation", (0.0, 0.0, 0.0))
            if not isinstance(bt, (tuple, list)) or len(bt) != 3 or not all(
                isinstance(c, (int, float)) and not isinstance(c, bool) and math.isfinite(float(c)) for c in bt
            ):
                raise ValueError(
                    f"Non-finite bone Lcl Translation for {bname}={bt!r} in FBX '{fbx_rig.get('path')}'"
                )
            mb_u = (-bt[0] * fbx_file_scale, bt[1] * fbx_file_scale, bt[2] * fbx_file_scale)
            p = (mb_u[0] * arm_scl[0], mb_u[1] * arm_scl[1], mb_u[2] * arm_scl[2])
        else:
            rp = ref_pos_at_001[bname]
            p = (rp[0] * eff_scale[0] / 0.01, rp[1] * eff_scale[1] / 0.01, rp[2] * eff_scale[2] / 0.01)

        if bname == "mixamorig:Hips":
            p = vec_add(arm_pos_u, quat_rot_vec(arm_rot_u, p))
        if not all(math.isfinite(c) for c in p):
            raise ValueError(f"Non-finite expected position for {bname}={p!r} in FBX '{fbx_rig.get('path')}'")
        expected[bname] = p

        # Cross-check against canonical Hero_TPose_Avatar scaled by arm_scale / 0.01
        rp = ref_pos_at_001[bname]
        p_ref = (rp[0] * eff_scale[0] / 0.01, rp[1] * eff_scale[1] / 0.01, rp[2] * eff_scale[2] / 0.01)
        if bname == "mixamorig:Hips":
            p_ref = vec_add(arm_pos_u, quat_rot_vec(arm_rot_u, p_ref))
        if not all(math.isfinite(c) for c in p_ref):
            raise ValueError(f"Non-finite reference position for {bname}={p_ref!r} in FBX '{fbx_rig.get('path')}'")
        diffs = [abs(p[i] - p_ref[i]) for i in range(3)]
        if not all(math.isfinite(d) for d in diffs):
            raise ValueError(f"Non-finite bone deviation for {bname} in FBX '{fbx_rig.get('path')}'")
        dev_mm = max(diffs) * 1000.0
        if not math.isfinite(dev_mm):
            raise ValueError(f"Non-finite dev_mm for {bname} in FBX '{fbx_rig.get('path')}'")
        if dev_mm > 1.0:
            anomalies.append(
                {
                    "bone": bname,
                    "dev_mm": round(dev_mm, 3),
                    "fbx_pos": [round(c, 6) for c in p],
                    "ref_pos": [round(c, 6) for c in p_ref],
                }
            )

    return expected, anomalies, eff_scale


# ---------------------------------------------------------------------------
# Surgical Text-Preserving Unity YAML Helpers (NEVER PyYAML safe_dump!)
# ---------------------------------------------------------------------------


def format_unity_float(val: float) -> str:
    """Format float32 cleanly with exact round-trip precision (< 0.01 um error)."""
    if isinstance(val, bool) or not isinstance(val, (int, float)) or not math.isfinite(float(val)):
        raise ValueError(f"format_unity_float: non-finite float {val!r}")
    fval = float(val)
    if abs(fval) < 1e-12:
        return "0"
    try:
        f32 = struct.unpack("<f", struct.pack("<f", fval))[0]
    except OverflowError as exc:
        raise ValueError(f"format_unity_float: float32 overflow for {val!r}") from exc
    if not math.isfinite(f32):
        raise ValueError(f"format_unity_float: non-finite float32 conversion for {val!r}")
    if f32 == 0.0:
        return "0"
    return f"{f32:.8g}"


def _atomic_write_text(dst_path: str, content: str) -> None:
    assert_not_excluded_live_write(dst_path, context="write")
    os.makedirs(os.path.dirname(os.path.abspath(dst_path)), exist_ok=True)
    fd, tmp_path = tempfile.mkstemp(dir=os.path.dirname(os.path.abspath(dst_path)), suffix=".meta.tmp")
    try:
        with os.fdopen(fd, "w", encoding="utf-8", newline="") as wf:
            wf.write(content)
        os.replace(tmp_path, dst_path)
    finally:
        if os.path.exists(tmp_path):
            os.remove(tmp_path)


def extract_meta_guid(meta_path: str) -> str:
    with open(meta_path, "r", encoding="utf-8", newline="") as rf:
        text = rf.read()
    m = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", text, re.MULTILINE)
    if not m:
        raise ValueError(f"Could not find 32-char guid in {meta_path}")
    return m.group(1)


def _parse_pos_line(line: str) -> Optional[Tuple[float, float, float]]:
    m = re.match(
        r"^\s*position:\s*\{x:\s*([^,\s]+),\s*y:\s*([^,\s]+),\s*z:\s*([^}\s]+)\}\s*$",
        line,
    )
    if not m:
        return None
    try:
        vals = (float(m.group(1)), float(m.group(2)), float(m.group(3)))
    except ValueError:
        return None
    if not all(math.isfinite(c) for c in vals):
        return None
    return vals


def inspect_or_sync_idle_meta(
    model_fbx: str,
    model_meta: str,
    idle_meta: str,
    out_meta: Optional[str] = None,
    idle_fbx: Optional[str] = None,
    do_sync: bool = False,
    tol_um: float = 5.0,
) -> Dict[str, Any]:
    """
    Check or sync `Idle_Authored_<id>.fbx.meta` against `Class_XX_*.fbx` and `Class_XX_*.fbx.meta`.
    """
    if not math.isfinite(tol_um) or tol_um < 0.0:
        raise ValueError(f"Invalid tol_um={tol_um!r}: must be finite and >= 0")
    dst_meta = out_meta or idle_meta
    if do_sync:
        assert_not_excluded_live_write(dst_meta, context="sync")

    fbx_rig = parse_fbx_rig(model_fbx, read_anim_curves=False)
    expected_pos, bone_anomalies, eff_scale = compute_expected_bone_positions(fbx_rig)
    model_guid = extract_meta_guid(model_meta)

    with open(idle_meta, "r", encoding="utf-8", newline="") as rf:
        raw_text = rf.read()
    eol = "\r\n" if "\r\n" in raw_text else "\n"
    text_lf = raw_text.replace("\r\n", "\n")

    # 1. Inspect / update skeleton block (`    skeleton:` .. `    armTwist:`)
    m_sk = re.search(r"(    skeleton:\n)([\s\S]*?)(\n    armTwist:)", text_lf)
    if not m_sk:
        raise ValueError(f"Missing `humanDescription.skeleton:` block in {idle_meta}")

    sk_lines = m_sk.group(2).split("\n")
    new_sk_lines: List[str] = []
    cur_bone: Optional[str] = None
    cur_bone_pos_seen = False
    seen_bone_headers: set[str] = set()
    seen_bones: set[str] = set()
    duplicate_bones: List[str] = []
    unexpected_bones: List[str] = []
    bones_checked = 0
    bones_updated = 0
    max_err_um = 0.0
    max_err_bone = ""
    hips_before_y: Optional[float] = None
    hips_after_y: Optional[float] = None
    position_parse_errors: List[str] = []

    for line in sk_lines:
        m_name = re.match(r"^    - name:\s*(.+?)\s*$", line)
        if m_name:
            cur_bone = m_name.group(1)
            cur_bone_pos_seen = False
            if cur_bone.startswith("mixamorig:"):
                if cur_bone not in expected_pos:
                    unexpected_bones.append(cur_bone)
                elif cur_bone in seen_bone_headers:
                    duplicate_bones.append(cur_bone)
                else:
                    seen_bone_headers.add(cur_bone)
            new_sk_lines.append(line)
            continue

        if cur_bone and cur_bone.startswith("mixamorig:") and cur_bone in expected_pos and re.match(
            r"^      position:\s*.*$", line
        ):
            if cur_bone_pos_seen or cur_bone in seen_bones:
                duplicate_bones.append(f"{cur_bone} (duplicate position)")
            cur_bone_pos_seen = True
            seen_bones.add(cur_bone)
            cur_p = _parse_pos_line(line)
            exp_p = expected_pos[cur_bone]
            if not all(math.isfinite(c) for c in exp_p):
                raise ValueError(f"{cur_bone}: non-finite expected bone position {exp_p!r}")
            bones_checked += 1
            if cur_p is None or not all(math.isfinite(c) for c in cur_p):
                position_parse_errors.append(f"{cur_bone}: malformed or non-finite position line: {line.strip()!r}")
                if cur_bone == "mixamorig:Hips":
                    hips_after_y = exp_p[1]
            else:
                diffs = [abs(cur_p[i] - exp_p[i]) for i in range(3)]
                if not all(math.isfinite(d) for d in diffs):
                    position_parse_errors.append(f"{cur_bone}: non-finite position error for {line.strip()!r}")
                else:
                    err_um = max(diffs) * 1e6
                    if not math.isfinite(err_um):
                        position_parse_errors.append(f"{cur_bone}: non-finite position error for {line.strip()!r}")
                    elif err_um > max_err_um:
                        max_err_um = err_um
                        max_err_bone = cur_bone
                if cur_bone == "mixamorig:Hips":
                    hips_before_y = cur_p[1]
                    hips_after_y = exp_p[1]
            if do_sync:
                fx = format_unity_float(exp_p[0])
                fy = format_unity_float(exp_p[1])
                fz = format_unity_float(exp_p[2])
                new_line = f"      position: {{x: {fx}, y: {fy}, z: {fz}}}"
                if new_line != line:
                    bones_updated += 1
                new_sk_lines.append(new_line)
            else:
                new_sk_lines.append(line)
            continue

        new_sk_lines.append(line)

    expected_set = set(expected_pos.keys())
    if duplicate_bones:
        raise ValueError(
            f"Duplicate canonical mixamorig:* bone entries in {idle_meta}: {duplicate_bones[:8]}"
        )
    if unexpected_bones:
        raise ValueError(
            f"Unexpected non-canonical mixamorig:* bone entries in {idle_meta}: {unexpected_bones[:8]}"
        )
    if seen_bones != expected_set or bones_checked != len(expected_set):
        missing = sorted(expected_set - seen_bones)
        raise ValueError(
            f"Expected exact 78 unique canonical mixamorig:* bones in {idle_meta}, "
            f"checked={bones_checked}, unique={len(seen_bones)}, missing={missing[:8]}"
        )

    updated_lf = text_lf[: m_sk.start(2)] + "\n".join(new_sk_lines) + text_lf[m_sk.end(2) :]

    # 2. Inspect / update clipAnimations fields
    clip_mismatches: List[str] = []
    m_clip = re.search(r"(    clipAnimations:\n)([\s\S]*?)(\n    isReadable:)", updated_lf)
    if not m_clip:
        clip_mismatches.append("missing clipAnimations block")
    else:
        clip_block = m_clip.group(2)
        new_clip_block = clip_block
        for key, want_val in REQUIRED_CLIP_FIELDS:
            pat = re.compile(rf"^(      {re.escape(key)}:\s*)(.*)$", re.MULTILINE)
            mc = pat.search(new_clip_block)
            if not mc:
                clip_mismatches.append(f"clip missing '{key}'")
            else:
                got_val = mc.group(2).strip()
                if got_val != want_val:
                    clip_mismatches.append(f"clip {key}={got_val!r} != {want_val!r}")
                    if do_sync:
                        new_clip_block = pat.sub(rf"\g<1>{want_val}", new_clip_block, count=1)
        if do_sync and new_clip_block != clip_block:
            updated_lf = updated_lf[: m_clip.start(2)] + new_clip_block + updated_lf[m_clip.end(2) :]

    # 3. Inspect / update avatar fields & lastHumanDescriptionAvatarSource GUID
    avatar_mismatches: List[str] = []
    for key, want_val in (("animationType", "3"), ("avatarSetup", "2")):
        pat = re.compile(rf"^(  {key}:\s*)(.*)$", re.MULTILINE)
        ma = pat.search(updated_lf)
        if not ma or ma.group(2).strip() != want_val:
            avatar_mismatches.append(f"{key}={ma.group(2).strip() if ma else None!r} != {want_val!r}")
            if do_sync and ma:
                updated_lf = pat.sub(rf"\g<1>{want_val}", updated_lf, count=1)

    want_src_val = f"{{fileID: 9000000, guid: {model_guid}, type: 3}}"
    pat_src = re.compile(r"^(  lastHumanDescriptionAvatarSource:\s*)(.*)$", re.MULTILINE)
    msrc = pat_src.search(updated_lf)
    if not msrc or msrc.group(2).strip() != want_src_val:
        avatar_mismatches.append(f"avatarSource={msrc.group(2).strip() if msrc else None!r} != {want_src_val!r}")
        if do_sync and msrc:
            updated_lf = pat_src.sub(rf"\g<1>{want_src_val}", updated_lf, count=1)

    # 4. Optional offline check on Idle_Authored_<id>.fbx Take & Frame-1 T-Pose pop
    idle_fbx_info: Optional[Dict[str, Any]] = None
    idle_fbx_errors: List[str] = []
    if idle_fbx and os.path.exists(idle_fbx):
        irig = parse_fbx_rig(idle_fbx, read_anim_curves=True)
        take_scene = irig["takes"].get("Scene")
        idle_fbx_info = {
            "take_scene": [round(take_scene[0], 3), round(take_scene[1], 3)] if take_scene else None,
            "anim_check": irig.get("anim_check"),
        }
        if not take_scene or abs(take_scene[0] - 1.0) > 0.01 or abs(take_scene[1] - 204.0) > 0.01:
            idle_fbx_errors.append(f"Take 'Scene'={take_scene} != [1.0, 204.0]")
        if irig.get("anim_check", {}).get("tpose_pop"):
            idle_fbx_errors.append("Frame-1 T-Pose pop detected in Idle FBX")

    changed = False
    if do_sync:
        out_text = updated_lf.replace("\n", eol)
        if os.path.abspath(dst_meta) != os.path.abspath(idle_meta) or out_text != raw_text:
            changed = (out_text != raw_text)
            _atomic_write_text(dst_meta, out_text)
        # Re-verify written file to report exact post-sync max_err_um
        post_chk = inspect_or_sync_idle_meta(
            model_fbx=model_fbx,
            model_meta=model_meta,
            idle_meta=dst_meta,
            idle_fbx=idle_fbx,
            do_sync=False,
            tol_um=tol_um,
        )
        post_chk["mode"] = "sync"
        post_chk["changed"] = changed
        post_chk["bones_updated"] = bones_updated
        post_chk["pre_sync_max_err_um"] = round(max_err_um, 4)
        post_chk["hips_y_before_m"] = round(hips_before_y, 6) if hips_before_y is not None else None
        post_chk["hips_y_after_m"] = round(hips_after_y, 6) if hips_after_y is not None else None
        return post_chk

    ok = (
        math.isfinite(max_err_um)
        and (max_err_um <= tol_um)
        and (len(position_parse_errors) == 0)
        and (len(clip_mismatches) == 0)
        and (len(avatar_mismatches) == 0)
        and (len(bone_anomalies) == 0)
        and (len(idle_fbx_errors) == 0)
    )
    return {
        "mode": "check",
        "ok": ok,
        "model_fbx": model_fbx,
        "model_meta": model_meta,
        "idle_meta": idle_meta,
        "eff_arm_scale": [round(s, 7) for s in eff_scale],
        "bones_checked": bones_checked,
        "max_err_um": round(max_err_um, 4),
        "max_err_bone": max_err_bone,
        "tol_um": tol_um,
        "hips_y_meta_m": round(hips_before_y, 6) if hips_before_y is not None else None,
        "hips_y_expected_m": round(hips_after_y, 6) if hips_after_y is not None else None,
        "position_parse_errors": position_parse_errors,
        "clip_mismatches": clip_mismatches,
        "avatar_mismatches": avatar_mismatches,
        "fbx_bone_anomalies": bone_anomalies,
        "idle_fbx_check": idle_fbx_info,
        "idle_fbx_errors": idle_fbx_errors,
    }


def inspect_or_sync_model_meta(
    model_meta: str,
    out_model_meta: Optional[str] = None,
    do_sync: bool = False,
) -> Dict[str, Any]:
    """
    Check or reset stale `human:` / `skeleton:` blocks in `Class_XX_*.fbx.meta` to `[]`
    while strictly verifying `guid`, `externalObjects` (`Mat_Class_*`), and Humanoid import fields.
    """
    dst_meta = out_model_meta or model_meta
    if do_sync:
        assert_not_excluded_live_write(dst_meta, context="sync-model-meta")

    with open(model_meta, "r", encoding="utf-8", newline="") as rf:
        raw_text = rf.read()
    eol = "\r\n" if "\r\n" in raw_text else "\n"
    text_lf = raw_text.replace("\r\n", "\n")

    m_guid = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", text_lf, re.MULTILINE)
    if not m_guid:
        raise ValueError(f"Missing guid in {model_meta}")
    orig_guid = m_guid.group(1)

    m_ext = re.search(r"(  externalObjects:[\s\S]*?)(?=\n  materials:)", text_lf)
    if not m_ext:
        raise ValueError(f"Missing externalObjects block in {model_meta}")
    orig_ext_block = m_ext.group(1)

    # Verify Mat_Class_* externalObjects mapping exists (`INTERACTABLE_VISUAL_GUARD.md`)
    mat_matches = re.findall(r"name:\s*(Mat_Class_[^\s]+)", orig_ext_block)
    mat_guid_matches = re.findall(r"second:\s*\{fileID:\s*2100000,\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*2\}", orig_ext_block)

    has_stale_human = bool(
        re.search(r"  humanDescription:\n    serializedVersion: \d+\n    human:\n    - ", text_lf)
    )
    has_stale_skeleton = bool(re.search(r"    skeleton:\n    - ", text_lf))

    field_mismatches: List[str] = []
    for key, want_val in REQUIRED_MODEL_META_FIELDS:
        m_f = re.search(rf"^\s+{re.escape(key)}:\s*(.*)$", text_lf, re.MULTILINE)
        if not m_f or m_f.group(1).strip() != want_val:
            field_mismatches.append(f"{key}={m_f.group(1).strip() if m_f else None!r} != {want_val!r}")

    if do_sync:
        text2 = re.sub(
            r"(  humanDescription:\n    serializedVersion: \d+\n    human:)\n(?:    - [\s\S]*?)(?=\n    skeleton:)",
            r"\1 []",
            text_lf,
            count=1,
        )
        text3 = re.sub(
            r"(    skeleton:)\n(?:    - [\s\S]*?)(?=\n    armTwist:)",
            r"\1 []",
            text2,
            count=1,
        )
        # Verify GUID & externalObjects preserved byte-for-byte
        m_guid_after = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", text3, re.MULTILINE)
        m_ext_after = re.search(r"(  externalObjects:[\s\S]*?)(?=\n  materials:)", text3)
        if not m_guid_after or m_guid_after.group(1) != orig_guid:
            raise RuntimeError(f"GUID verification failed while resetting {model_meta}")
        if not m_ext_after or m_ext_after.group(1) != orig_ext_block:
            raise RuntimeError(f"externalObjects verification failed while resetting {model_meta}")
        if "    human: []" not in text3 or "    skeleton: []" not in text3:
            raise RuntimeError(f"Failed to collapse human:/skeleton: to [] in {model_meta}")

        out_text = text3.replace("\n", eol)
        changed = out_text != raw_text
        if os.path.abspath(dst_meta) != os.path.abspath(model_meta) or changed:
            _atomic_write_text(dst_meta, out_text)

        return {
            "mode": "sync-model-meta",
            "ok": len(field_mismatches) == 0 and len(mat_matches) >= 1 and len(mat_guid_matches) >= 1,
            "model_meta": dst_meta,
            "changed": changed,
            "guid": orig_guid,
            "external_materials": mat_matches,
            "had_stale_human": has_stale_human,
            "had_stale_skeleton": has_stale_skeleton,
            "lines_before": len(text_lf.splitlines()),
            "lines_after": len(text3.splitlines()),
            "field_mismatches": field_mismatches,
        }

    ok = (
        (not has_stale_human)
        and (not has_stale_skeleton)
        and ("    human: []" in text_lf)
        and ("    skeleton: []" in text_lf)
        and (len(field_mismatches) == 0)
        and (len(mat_matches) >= 1)
        and (len(mat_guid_matches) >= 1)
    )
    return {
        "mode": "check-model-meta",
        "ok": ok,
        "model_meta": model_meta,
        "guid": orig_guid,
        "external_materials": mat_matches,
        "has_stale_human": has_stale_human,
        "has_stale_skeleton": has_stale_skeleton,
        "lines": len(text_lf.splitlines()),
        "field_mismatches": field_mismatches,
    }


# ---------------------------------------------------------------------------
# CLI Entry Point
# ---------------------------------------------------------------------------


def parse_args(argv: Sequence[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="PlanetExplorer Offline Unity .fbx.meta Sync & Checker (Feature F6)"
    )
    mode_grp = parser.add_mutually_exclusive_group()
    mode_grp.add_argument("--check", action="store_true", help="Read-only verification mode (exit 0 iff all checks pass)")
    mode_grp.add_argument("--sync", action="store_true", help="Sync Idle_Authored_<id>.fbx.meta skeleton & clip/GUID fields")
    parser.add_argument(
        "--sync-model-meta",
        action="store_true",
        help="Reset (or in --check mode verify) stale human:/skeleton: in Class_XX_*.fbx.meta preserving guid & externalObjects",
    )

    parser.add_argument(
        "--class",
        dest="classes",
        action="append",
        default=[],
        help="Target class ('bio_alquimista', '01', or 'Class_01_BioAlquimista'); repeatable",
    )
    parser.add_argument(
        "--all",
        action="store_true",
        help="Target all 21 non-excluded classes (or all 22 incl. cibermonge in --check mode)",
    )

    parser.add_argument("--model-fbx", type=str, default=None, help="Explicit Class_XX_*.fbx path override")
    parser.add_argument("--model-meta", type=str, default=None, help="Explicit Class_XX_*.fbx.meta path override")
    parser.add_argument("--idle-meta", type=str, default=None, help="Explicit Idle_Authored_<id>.fbx.meta path override")
    parser.add_argument("--idle-fbx", type=str, default=None, help="Optional Idle_Authored_<id>.fbx for Take/T-Pose pop check")
    parser.add_argument("--out-meta", type=str, default=None, help="Write synced idle meta here instead of modifying --idle-meta")
    parser.add_argument("--out-model-meta", type=str, default=None, help="Write synced model meta here instead of modifying --model-meta")

    parser.add_argument("--tol-um", type=float, default=5.0, help="Max allowed bone position error in micrometers (default: 5.0)")
    parser.add_argument("--json-out", type=str, default=None, help="Write machine-readable JSON report")
    return parser.parse_args(argv)


def main(argv: Optional[Sequence[str]] = None) -> int:
    args = parse_args(sys.argv[1:] if argv is None else argv)

    if not args.check and not args.sync and not args.sync_model_meta:
        print("ERROR: Specify at least one mode: --check, --sync, or --sync-model-meta.", file=sys.stderr)
        return 2

    is_check = bool(args.check)
    do_idle = bool(args.sync) or (is_check and not (args.sync_model_meta and not args.idle_meta and not args.classes and not args.all))
    do_model_meta = bool(args.sync_model_meta)

    explicit_mode = any([args.model_fbx, args.model_meta, args.idle_meta, args.out_meta, args.out_model_meta])
    if explicit_mode and (args.all or len(args.classes) > 1):
        print("ERROR: Explicit file overrides cannot be combined with --all or multiple --class targets.", file=sys.stderr)
        return 2

    results: List[Dict[str, Any]] = []
    all_ok = True

    try:
        if args.json_out:
            assert_not_excluded_live_write(args.json_out, context="json-out")
        if explicit_mode and not args.classes:
            # Explicit single-file path mode (ideal for /tmp Canary C & batch staging)
            if do_idle:
                if not args.model_fbx or not args.idle_meta:
                    print("ERROR: Idle check/sync in explicit file mode requires --model-fbx and --idle-meta.", file=sys.stderr)
                    return 2
                m_meta = args.model_meta or (args.model_fbx + ".meta")
                res = inspect_or_sync_idle_meta(
                    model_fbx=args.model_fbx,
                    model_meta=m_meta,
                    idle_meta=args.idle_meta,
                    out_meta=args.out_meta,
                    idle_fbx=args.idle_fbx,
                    do_sync=not is_check,
                    tol_um=args.tol_um,
                )
                results.append(res)
                if not res["ok"]:
                    all_ok = False
                print(
                    f"[IDLE {res['mode'].upper()}] {os.path.basename(res['idle_meta'])} "
                    f"max_err={res['max_err_um']:.4f}um ({res['max_err_bone'] or '-'}) "
                    f"ok={res['ok']}"
                )

            if do_model_meta:
                m_meta = args.model_meta or (args.model_fbx + ".meta" if args.model_fbx else None)
                if not m_meta:
                    print("ERROR: --sync-model-meta in explicit mode requires --model-meta (or --model-fbx).", file=sys.stderr)
                    return 2
                res_m = inspect_or_sync_model_meta(
                    model_meta=m_meta,
                    out_model_meta=args.out_model_meta,
                    do_sync=not is_check,
                )
                results.append(res_m)
                if not res_m["ok"]:
                    all_ok = False
                print(
                    f"[MODEL-META {res_m['mode'].upper()}] {os.path.basename(res_m['model_meta'])} "
                    f"guid={res_m['guid']} mats={res_m['external_materials']} ok={res_m['ok']}"
                )
        else:
            # Registry target mode (--class / --all)
            target_entries: List[Tuple[str, str, str]] = []
            if args.all:
                for row in CLASS_REGISTRY:
                    if not is_check and is_excluded_class(row[1]):
                        continue  # Auto-skip 08 cibermonge during write operations
                    target_entries.append(row)
            elif args.classes:
                for tok in args.classes:
                    row = resolve_class_entry(tok)
                    if row is None:
                        print(f"ERROR: Unknown class identifier '{tok}'.", file=sys.stderr)
                        return 2
                    if not is_check and is_excluded_class(row[1]):
                        raise PermissionError(
                            f"FORBIDDEN WRITE: class '{tok}' (08 cibermonge) is excluded from all write/sync operations! "
                            "Use read-only --check --class cibermonge instead."
                        )
                    target_entries.append(row)
            else:
                print("ERROR: Specify --class <id>, --all, or explicit --model-fbx/--idle-meta/--model-meta.", file=sys.stderr)
                return 2

            for idx, cid, stem in target_entries:
                m_fbx = args.model_fbx or os.path.join(UNITY_CLASSES_DIR, f"{stem}.fbx")
                m_meta = args.model_meta or (m_fbx + ".meta")
                i_meta = args.idle_meta or os.path.join(ANIM_HERO_DIR, f"Idle_Authored_{cid}.fbx.meta")
                i_fbx = args.idle_fbx or os.path.join(ANIM_HERO_DIR, f"Idle_Authored_{cid}.fbx")

                if do_idle:
                    res = inspect_or_sync_idle_meta(
                        model_fbx=m_fbx,
                        model_meta=m_meta,
                        idle_meta=i_meta,
                        out_meta=args.out_meta,
                        idle_fbx=i_fbx if args.idle_fbx else None,
                        do_sync=not is_check,
                        tol_um=args.tol_um,
                    )
                    res["class_id"] = cid
                    res["model_stem"] = stem
                    results.append(res)
                    if not res["ok"]:
                        all_ok = False
                    status = "OK" if res["ok"] else "FAIL"
                    extra = f" anomalies={len(res['fbx_bone_anomalies'])}" if res["fbx_bone_anomalies"] else ""
                    print(
                        f"  [{status:4s}] {idx} {cid:20s} scale={res['eff_arm_scale'][1]:.7f} "
                        f"max_err={res['max_err_um']:10.4f}um ({res['max_err_bone'] or '-'}) "
                        f"hipsY={res['hips_y_meta_m']}->{res['hips_y_expected_m']}{extra}"
                    )

                if do_model_meta:
                    res_m = inspect_or_sync_model_meta(
                        model_meta=m_meta,
                        out_model_meta=args.out_model_meta,
                        do_sync=not is_check,
                    )
                    res_m["class_id"] = cid
                    res_m["model_stem"] = stem
                    results.append(res_m)
                    if not res_m["ok"]:
                        all_ok = False
                    status = "OK" if res_m["ok"] else "FAIL"
                    print(
                        f"  [{status:4s}] {idx} {stem:26s} model_meta guid={res_m['guid']} "
                        f"mats={res_m['external_materials']}"
                    )

        if args.json_out:
            assert_not_excluded_live_write(args.json_out, context="json-out")
            _atomic_write_text(
                args.json_out,
                json.dumps({"all_ok": all_ok, "results": results}, indent=2, ensure_ascii=False),
            )

    except PermissionError as exc:
        print(f"ERROR (PERMISSION): {exc}", file=sys.stderr)
        return 2
    except (FileNotFoundError, ValueError, OSError) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2

    return 0 if all_ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
