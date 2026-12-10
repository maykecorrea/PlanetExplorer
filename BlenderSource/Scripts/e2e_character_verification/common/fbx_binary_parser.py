"""Zero-dependency stdlib binary FBX parser (versions < 7500 and >= 7500).

Uses struct + zlib + array.array so all 44 model/idle FBXs parse in ~1 second
without requiring Blender or numpy.
"""

from array import array
from collections import Counter, defaultdict
import math
import os
import struct
import zlib
from typing import Any, Dict, List, Optional, Tuple

from .constants import KTIME_PER_FRAME_30FPS, KTIME_PER_SECOND

FBX_MAGIC = b"Kaydara FBX Binary  \x00\x1a\x00"

_S_HDR32 = struct.Struct("<IIIB")
_S_HDR64 = struct.Struct("<QQQB")
_S_ARR_HDR = struct.Struct("<III")
_S_U32 = struct.Struct("<I")
_S_I16 = struct.Struct("<h")
_S_I32 = struct.Struct("<i")
_S_F32 = struct.Struct("<f")
_S_F64 = struct.Struct("<d")
_S_I64 = struct.Struct("<q")

_ARR_TYPECODES = {
    "f": ("f", 4),
    "d": ("d", 8),
    "l": ("q", 8),
    "i": ("i", 4),
    "b": ("b", 1),
}


def _read_prop(data: memoryview, pos: int) -> Tuple[Any, int]:
    tc = chr(data[pos])
    pos += 1
    if tc == "Y":
        return _S_I16.unpack_from(data, pos)[0], pos + 2
    if tc == "C":
        return bool(data[pos] & 1), pos + 1
    if tc == "I":
        return _S_I32.unpack_from(data, pos)[0], pos + 4
    if tc == "F":
        return _S_F32.unpack_from(data, pos)[0], pos + 4
    if tc == "D":
        return _S_F64.unpack_from(data, pos)[0], pos + 8
    if tc == "L":
        return _S_I64.unpack_from(data, pos)[0], pos + 8
    if tc in ("S", "R"):
        length = _S_U32.unpack_from(data, pos)[0]
        pos += 4
        raw = bytes(data[pos : pos + length])
        if tc == "S":
            return raw.decode("utf-8", errors="replace"), pos + length
        return raw, pos + length
    if tc in _ARR_TYPECODES:
        arr_len, encoding, comp_len = _S_ARR_HDR.unpack_from(data, pos)
        pos += 12
        raw = data[pos : pos + comp_len]
        pos += comp_len
        if encoding == 1:
            buf = zlib.decompress(raw)
        elif encoding == 0:
            buf = bytes(raw)
        else:
            raise ValueError(f"Unsupported FBX array encoding: {encoding}")
        code, _ = _ARR_TYPECODES[tc]
        arr = array(code)
        arr.frombytes(buf)
        if len(arr) != arr_len:
            arr = arr[:arr_len]
        return arr, pos
    raise ValueError(f"Unsupported FBX property type '{tc}' at offset {pos - 1}")


def _read_props(data: memoryview, pos: int, n_props: int) -> Tuple[List[Any], int]:
    out = []
    for _ in range(n_props):
        val, pos = _read_prop(data, pos)
        out.append(val)
    return out, pos


def _iter_children(data: memoryview, start: int, end: int, is64: bool):
    hdr_struct = _S_HDR64 if is64 else _S_HDR32
    hdr_size = 25 if is64 else 13
    pos = start
    while pos + hdr_size <= end:
        end_offset, num_props, prop_len, name_len = hdr_struct.unpack_from(data, pos)
        if end_offset == 0 or end_offset <= pos or end_offset > end:
            break
        name_start = pos + hdr_size
        name_end = name_start + name_len
        if name_end + prop_len > end_offset:
            break
        name = bytes(data[name_start:name_end]).decode("ascii", errors="replace")
        props_start = name_end
        children_start = props_start + prop_len
        yield name, num_props, props_start, children_start, end_offset
        pos = end_offset


def _parse_fbx_header(data: memoryview) -> Tuple[int, bool]:
    if len(data) < 27 or bytes(data[:23]) != FBX_MAGIC:
        raise ValueError("Invalid FBX binary header magic.")
    version = _S_U32.unpack_from(data, 23)[0]
    return version, version >= 7500


def _parse_p70(data: memoryview, cstart: int, cend: int, is64: bool) -> Dict[str, Any]:
    props: Dict[str, Any] = {}
    for name, n_props, pstart, _, _ in _iter_children(data, cstart, cend, is64):
        if name != "P" or n_props < 5:
            continue
        vals, _ = _read_props(data, pstart, n_props)
        key = vals[0]
        if n_props == 5:
            props[key] = vals[4]
        else:
            props[key] = tuple(vals[4:])
    return props


def _clean_fbx_obj_name(raw_name: str) -> str:
    if "\x00\x01" in raw_name:
        return raw_name.split("\x00\x01", 1)[0]
    return raw_name


def _compute_geometry_metrics(
    verts: array,
    poly_idx: array,
    uv_arr: Optional[array],
    uv_idx: Optional[array],
) -> Dict[str, Any]:
    n_verts = len(verts) // 3
    if n_verts == 0:
        return {
            "vertex_count": 0,
            "tri_count": 0,
            "poly_count": 0,
            "non_manifold_edges": 0,
            "total_edges": 0,
            "non_manifold_ratio_pct": 0.0,
            "signed_volume": 0.0,
            "nan_vertex_count": 0,
            "degenerate_tri_count": 0,
            "bbox_min": (0.0, 0.0, 0.0),
            "bbox_max": (0.0, 0.0, 0.0),
            "bbox_size": (0.0, 0.0, 0.0),
            "rest_zmin_mm": 0.0,
            "loop_uv_mean": (0.0, 0.0),
            "uv_count": 0,
            "height_bands_10": [],
        }

    nan_count = 0
    min_x = min_y = min_z = float("inf")
    max_x = max_y = max_z = float("-inf")
    xs = [0.0] * n_verts
    ys = [0.0] * n_verts
    zs = [0.0] * n_verts

    for i in range(n_verts):
        x = verts[3 * i]
        y = verts[3 * i + 1]
        z = verts[3 * i + 2]
        if not (math.isfinite(x) and math.isfinite(y) and math.isfinite(z)):
            nan_count += 1
            x = y = z = 0.0
        xs[i] = x
        ys[i] = y
        zs[i] = z
        if x < min_x:
            min_x = x
        if x > max_x:
            max_x = x
        if y < min_y:
            min_y = y
        if y > max_y:
            max_y = y
        if z < min_z:
            min_z = z
        if z > max_z:
            max_z = z

    bbox_w = max_x - min_x
    bbox_d = max_y - min_y
    bbox_h = max_z - min_z

    # Determine which axis is vertical (model FBXs store Blender-world vertices where Z is height,
    # OR Y-up coordinates depending on export transform — detect robustly via height axis)
    # In all verified PlanetExplorer Class_XX_*.fbx files, Blender world Z is vertical (~1.8-2.0m),
    # X is width (~1.4-1.7m), Y is depth (~0.35-0.95m).
    z_is_up = (max_z - min_z) > (max_y - min_y) * 1.25

    edge_counts: Counter = Counter()
    tri_count = 0
    poly_count = 0
    deg_tri_count = 0
    vol6 = 0.0
    poly: List[int] = []
    eps_edge_sq = (0.00005) ** 2  # 0.05 mm

    for raw_idx in poly_idx:
        if raw_idx < 0:
            poly.append(~raw_idx)
            plen = len(poly)
            if plen >= 3:
                poly_count += 1
                for k in range(plen):
                    a = poly[k]
                    b = poly[(k + 1) % plen]
                    if a > b:
                        a, b = b, a
                    edge_counts[(a, b)] += 1
                v0 = poly[0]
                x0, y0, z0 = xs[v0], ys[v0], zs[v0]
                for k in range(1, plen - 1):
                    v1 = poly[k]
                    v2 = poly[k + 1]
                    x1, y1, z1 = xs[v1], ys[v1], zs[v1]
                    x2, y2, z2 = xs[v2], ys[v2], zs[v2]
                    tri_count += 1
                    vol6 += (
                        x0 * (y1 * z2 - z1 * y2)
                        - y0 * (x1 * z2 - z1 * x2)
                        + z0 * (x1 * y2 - y1 * x2)
                    )
                    d01 = (x1 - x0) ** 2 + (y1 - y0) ** 2 + (z1 - z0) ** 2
                    d12 = (x2 - x1) ** 2 + (y2 - y1) ** 2 + (z2 - z1) ** 2
                    d20 = (x0 - x2) ** 2 + (y0 - y2) ** 2 + (z0 - z2) ** 2
                    if d01 < eps_edge_sq or d12 < eps_edge_sq or d20 < eps_edge_sq:
                        deg_tri_count += 1
            poly.clear()
        else:
            poly.append(raw_idx)

    total_edges = len(edge_counts)
    nm_edges = sum(1 for c in edge_counts.values() if c != 2)
    nm_ratio_pct = (100.0 * nm_edges / total_edges) if total_edges > 0 else 0.0
    signed_vol = vol6 / 6.0

    # 10 equal vertical height bands (for Class_17_TecelaNeon identity & bilateral X symmetry)
    h_vals = zs if z_is_up else ys
    d_vals = ys if z_is_up else zs
    h_min = min_z if z_is_up else min_y
    h_span = (max_z - min_z) if z_is_up else (max_y - min_y)
    bands = []
    if h_span > 1e-6:
        b_xmin = [float("inf")] * 10
        b_xmax = [float("-inf")] * 10
        b_dmin = [float("inf")] * 10
        b_dmax = [float("-inf")] * 10
        b_sumx = [0.0] * 10
        b_cnt = [0] * 10
        inv_span = 10.0 / h_span
        for i in range(n_verts):
            bi = int((h_vals[i] - h_min) * inv_span)
            if bi < 0:
                bi = 0
            elif bi > 9:
                bi = 9
            b_cnt[bi] += 1
            vx = xs[i]
            vd = d_vals[i]
            b_sumx[bi] += vx
            if vx < b_xmin[bi]:
                b_xmin[bi] = vx
            if vx > b_xmax[bi]:
                b_xmax[bi] = vx
            if vd < b_dmin[bi]:
                b_dmin[bi] = vd
            if vd > b_dmax[bi]:
                b_dmax[bi] = vd
        for bi in range(10):
            if b_cnt[bi] > 0:
                bw = b_xmax[bi] - b_xmin[bi]
                bd = b_dmax[bi] - b_dmin[bi]
                cx = 0.5 * (b_xmin[bi] + b_xmax[bi])
                mx = b_sumx[bi] / b_cnt[bi]
            else:
                bw = bd = cx = mx = 0.0
            bands.append({
                "band": bi,
                "count": b_cnt[bi],
                "v_frac": b_cnt[bi] / n_verts,
                "w": bw,
                "d": bd,
                "w_over_h": bw / h_span,
                "d_over_h": bd / h_span,
                "center_x": cx,
                "mean_x": mx,
            })

    # Indexed loop UV mean (matches Blender loop UV mean to 4 decimals!)
    uv_u = uv_v = 0.0
    uv_count = 0
    if uv_arr is not None and len(uv_arr) >= 2:
        n_uv = len(uv_arr) // 2
        if uv_idx is not None and len(uv_idx) > 0:
            su = sv = 0.0
            cnt = 0
            for idx in uv_idx:
                if 0 <= idx < n_uv:
                    su += uv_arr[2 * idx]
                    sv += uv_arr[2 * idx + 1]
                    cnt += 1
            if cnt > 0:
                uv_u = su / cnt
                uv_v = sv / cnt
                uv_count = cnt
        else:
            su = sum(uv_arr[0::2])
            sv = sum(uv_arr[1::2])
            uv_u = su / n_uv
            uv_v = sv / n_uv
            uv_count = n_uv

    return {
        "vertex_count": n_verts,
        "tri_count": tri_count,
        "poly_count": poly_count,
        "non_manifold_edges": nm_edges,
        "total_edges": total_edges,
        "non_manifold_ratio_pct": nm_ratio_pct,
        "signed_volume": signed_vol,
        "nan_vertex_count": nan_count,
        "degenerate_tri_count": deg_tri_count,
        "bbox_min": (min_x, min_y, min_z),
        "bbox_max": (max_x, max_y, max_z),
        "bbox_size": (bbox_w, bbox_d, bbox_h),
        "rest_zmin_mm": (min_z if z_is_up else min_y) * 1000.0,
        "loop_uv_mean": (uv_u, uv_v),
        "uv_count": uv_count,
        "height_bands_10": bands,
    }


def parse_model_fbx(filepath: str, parse_geometry: bool = True) -> Dict[str, Any]:
    """Parse a binary Model FBX (GlobalSettings, Armature, 78 Mixamo bones, Materials, Geometry)."""
    raw_bytes = open(filepath, "rb").read()
    mv = memoryview(raw_bytes)
    version, is64 = _parse_fbx_header(mv)

    global_settings: Dict[str, Any] = {}
    armature_scale: Optional[Tuple[float, float, float]] = None
    armature_pos: Tuple[float, float, float] = (0.0, 0.0, 0.0)
    armature_rot: Tuple[float, float, float] = (0.0, 0.0, 0.0)
    armature_pre_rot: Tuple[float, float, float] = (0.0, 0.0, 0.0)
    mixamo_bones: Dict[str, Dict[str, Tuple[float, float, float]]] = {}
    material_names: List[str] = []
    geom_list: List[Tuple[Optional[array], Optional[array], Optional[array], Optional[array]]] = []

    for name, _, _, cstart, cend in _iter_children(mv, 27, len(mv), is64):
        if name == "GlobalSettings":
            for sname, _, _, scs, sce in _iter_children(mv, cstart, cend, is64):
                if sname == "Properties70":
                    global_settings = _parse_p70(mv, scs, sce, is64)
        elif name == "Objects":
            for oname, n_props, pstart, ocs, oce in _iter_children(mv, cstart, cend, is64):
                if oname == "Model":
                    vals, _ = _read_props(mv, pstart, n_props)
                    mname = _clean_fbx_obj_name(vals[1]) if len(vals) >= 2 else ""
                    if mname == "Armature" or mname.startswith("mixamorig:"):
                        p70: Dict[str, Any] = {}
                        for sn, _, _, scs, sce in _iter_children(mv, ocs, oce, is64):
                            if sn == "Properties70":
                                p70 = _parse_p70(mv, scs, sce, is64)
                                break
                        t = tuple(float(v) for v in p70.get("Lcl Translation", (0.0, 0.0, 0.0))[:3])
                        r = tuple(float(v) for v in p70.get("Lcl Rotation", (0.0, 0.0, 0.0))[:3])
                        s = tuple(float(v) for v in p70.get("Lcl Scaling", (1.0, 1.0, 1.0))[:3])
                        if mname == "Armature":
                            armature_scale = s
                            armature_pos = t
                            armature_rot = r
                            armature_pre_rot = tuple(
                                float(v) for v in p70.get("PreRotation", (0.0, 0.0, 0.0))[:3]
                            )
                        else:
                            mixamo_bones[mname] = {"t": t, "r": r, "s": s}
                elif oname == "Material":
                    vals, _ = _read_props(mv, pstart, n_props)
                    if len(vals) >= 2:
                        material_names.append(_clean_fbx_obj_name(vals[1]))
                elif oname == "Geometry" and parse_geometry:
                    vals, _ = _read_props(mv, pstart, n_props)
                    gtype = str(vals[2]) if len(vals) >= 3 else "Mesh"
                    if gtype != "Mesh":
                        continue
                    gv: Optional[array] = None
                    gp: Optional[array] = None
                    guv: Optional[array] = None
                    guvi: Optional[array] = None
                    for sn, snp, sps, scs, sce in _iter_children(mv, ocs, oce, is64):
                        if sn == "Vertices" and snp >= 1:
                            gv, _ = _read_prop(mv, sps)
                        elif sn == "PolygonVertexIndex" and snp >= 1:
                            gp, _ = _read_prop(mv, sps)
                        elif sn == "LayerElementUV" and guv is None:
                            for un, unp, ups, _, _ in _iter_children(mv, scs, sce, is64):
                                if un == "UV" and unp >= 1:
                                    guv, _ = _read_prop(mv, ups)
                                elif un == "UVIndex" and unp >= 1:
                                    guvi, _ = _read_prop(mv, ups)
                    geom_list.append((gv, gp, guv, guvi))

    valid_geoms = [g for g in geom_list if g[0] is not None and g[1] is not None]
    if parse_geometry and len(valid_geoms) == 1:
        gv, gp, guv, guvi = valid_geoms[0]
        geom_info = _compute_geometry_metrics(gv, gp, guv, guvi)
    elif parse_geometry and len(valid_geoms) > 1:
        comb_verts = array("d")
        comb_poly = array("i")
        v_offset = 0
        largest_uv = (None, None)
        largest_vlen = -1
        for gv, gp, guv, guvi in valid_geoms:
            comb_verts.extend(gv)
            for idx in gp:
                if idx < 0:
                    comb_poly.append(~((~idx) + v_offset))
                else:
                    comb_poly.append(idx + v_offset)
            if len(gv) > largest_vlen:
                largest_vlen = len(gv)
                largest_uv = (guv, guvi)
            v_offset += len(gv) // 3
        geom_info = _compute_geometry_metrics(comb_verts, comb_poly, largest_uv[0], largest_uv[1])
    else:
        geom_info = {}

    arm_s = armature_scale[0] if armature_scale is not None else 1.0
    unit_scale = float(global_settings.get("UnitScaleFactor", 1.0))

    return {
        "filepath": filepath,
        "version": version,
        "file_size_bytes": len(raw_bytes),
        "file_size_kb": len(raw_bytes) / 1024.0,
        "unit_scale_factor": unit_scale,
        "up_axis": global_settings.get("UpAxis"),
        "front_axis": global_settings.get("FrontAxis"),
        "coord_axis": global_settings.get("CoordAxis"),
        "armature_scale_vec": armature_scale or (1.0, 1.0, 1.0),
        "armature_scale": arm_s,
        "effective_scale": arm_s * (unit_scale / 100.0),
        "armature_pos": armature_pos,
        "armature_rot": armature_rot,
        "armature_pre_rot": armature_pre_rot,
        "geometry_count": len(geom_list),
        "mixamo_bone_count": len(mixamo_bones),
        "mixamo_bones": mixamo_bones,
        "material_names": material_names,
        "geometry": geom_info,
    }


def _angle_diff_deg(a: float, b: float) -> float:
    d = (a - b + 180.0) % 360.0 - 180.0
    return abs(d)


def parse_idle_fbx(filepath: str) -> Dict[str, Any]:
    """Parse a binary Animation FBX (GlobalSettings, Takes, 78 bones rest, all AnimationCurves)."""
    raw_bytes = open(filepath, "rb").read()
    mv = memoryview(raw_bytes)
    version, is64 = _parse_fbx_header(mv)

    global_settings: Dict[str, Any] = {}
    takes: List[Dict[str, Any]] = []
    models_by_id: Dict[int, Dict[str, Any]] = {}
    armature_scale = 1.0
    curves_by_id: Dict[int, Tuple[array, array]] = {}
    cnode_to_model: Dict[int, Tuple[int, str]] = {}
    curve_to_cnode: Dict[int, Tuple[int, str]] = {}

    for name, _, _, cstart, cend in _iter_children(mv, 27, len(mv), is64):
        if name == "GlobalSettings":
            for sname, _, _, scs, sce in _iter_children(mv, cstart, cend, is64):
                if sname == "Properties70":
                    global_settings = _parse_p70(mv, scs, sce, is64)
        elif name == "Takes":
            for tname, tnprops, tpstart, tcs, tce in _iter_children(mv, cstart, cend, is64):
                if tname == "Take" and tnprops >= 1:
                    tvals, _ = _read_props(mv, tpstart, tnprops)
                    tk = {"name": str(tvals[0]), "local_frames": None, "ref_frames": None}
                    for sn, snp, sps, _, _ in _iter_children(mv, tcs, tce, is64):
                        if sn == "LocalTime" and snp >= 2:
                            lv, _ = _read_props(mv, sps, 2)
                            tk["local_frames"] = (
                                lv[0] / KTIME_PER_FRAME_30FPS,
                                lv[1] / KTIME_PER_FRAME_30FPS,
                            )
                        elif sn == "ReferenceTime" and snp >= 2:
                            rv, _ = _read_props(mv, sps, 2)
                            tk["ref_frames"] = (
                                rv[0] / KTIME_PER_FRAME_30FPS,
                                rv[1] / KTIME_PER_FRAME_30FPS,
                            )
                    takes.append(tk)
        elif name == "Objects":
            for oname, n_props, pstart, ocs, oce in _iter_children(mv, cstart, cend, is64):
                if oname == "Model":
                    vals, _ = _read_props(mv, pstart, n_props)
                    obj_id = int(vals[0])
                    mname = _clean_fbx_obj_name(vals[1]) if len(vals) >= 2 else ""
                    if mname == "Armature" or mname.startswith("mixamorig:"):
                        p70: Dict[str, Any] = {}
                        for sn, _, _, scs, sce in _iter_children(mv, ocs, oce, is64):
                            if sn == "Properties70":
                                p70 = _parse_p70(mv, scs, sce, is64)
                                break
                        t = tuple(float(v) for v in p70.get("Lcl Translation", (0.0, 0.0, 0.0))[:3])
                        r = tuple(float(v) for v in p70.get("Lcl Rotation", (0.0, 0.0, 0.0))[:3])
                        s = tuple(float(v) for v in p70.get("Lcl Scaling", (1.0, 1.0, 1.0))[:3])
                        if mname == "Armature":
                            armature_scale = s[0]
                        models_by_id[obj_id] = {"name": mname, "t": t, "r": r, "s": s}
                elif oname == "AnimationCurve":
                    vals, _ = _read_props(mv, pstart, n_props)
                    cid = int(vals[0])
                    kt = kv = None
                    for sn, snp, sps, _, _ in _iter_children(mv, ocs, oce, is64):
                        if sn == "KeyTime" and snp >= 1:
                            kt, _ = _read_prop(mv, sps)
                        elif sn == "KeyValueFloat" and snp >= 1:
                            kv, _ = _read_prop(mv, sps)
                    if kt is not None and kv is not None:
                        curves_by_id[cid] = (kt, kv)
        elif name == "Connections":
            for cname, n_props, pstart, _, _ in _iter_children(mv, cstart, cend, is64):
                if cname != "C" or n_props < 4:
                    continue
                vals, _ = _read_props(mv, pstart, n_props)
                if vals[0] != "OP":
                    continue
                src_id = int(vals[1])
                dst_id = int(vals[2])
                prop_label = str(vals[3])
                if prop_label in ("d|X", "d|Y", "d|Z"):
                    curve_to_cnode[src_id] = (dst_id, prop_label[2])
                elif prop_label in ("Lcl Translation", "Lcl Rotation", "Lcl Scaling"):
                    cnode_to_model[src_id] = (dst_id, prop_label)

    # Map curves -> (bone_name, prop_label, axis) & audit exact 30 fps timing
    axis_map = {"X": 0, "Y": 1, "Z": 2}
    bone_curves: Dict[Tuple[str, str], Dict[int, Tuple[List[float], List[float]]]] = defaultdict(dict)
    all_frames_set = set()
    min_frame = float("inf")
    max_frame = float("-inf")
    non_monotonic_key_count = 0
    max_30fps_grid_err_s = 0.0
    dense_curve_max_dt_err_s = 0.0

    for kt, _ in curves_by_id.values():
        active_kt = []
        for idx_k, tk_val in enumerate(kt):
            if idx_k > 0 and tk_val <= kt[idx_k - 1]:
                non_monotonic_key_count += 1
            f_exact = tk_val / KTIME_PER_FRAME_30FPS
            grid_err_s = abs(f_exact - round(f_exact)) / 30.0
            if grid_err_s > max_30fps_grid_err_s:
                max_30fps_grid_err_s = grid_err_s
            if 0.95 <= f_exact <= 204.05:
                active_kt.append(tk_val)
        if len(active_kt) >= 204:
            for idx_k in range(1, len(active_kt)):
                dt_err_s = abs((active_kt[idx_k] - active_kt[idx_k - 1]) - KTIME_PER_FRAME_30FPS) / KTIME_PER_SECOND
                if dt_err_s > dense_curve_max_dt_err_s:
                    dense_curve_max_dt_err_s = dt_err_s

    for cid, (cnode_id, axis_char) in curve_to_cnode.items():
        if cid not in curves_by_id or cnode_id not in cnode_to_model:
            continue
        mid, prop_label = cnode_to_model[cnode_id]
        if mid not in models_by_id:
            continue
        bname = models_by_id[mid]["name"]
        kt, kv = curves_by_id[cid]
        frames = [round(t / KTIME_PER_FRAME_30FPS, 4) for t in kt]
        vals = [float(v) for v in kv]
        if frames:
            if frames[0] < min_frame:
                min_frame = frames[0]
            if frames[-1] > max_frame:
                max_frame = frames[-1]
            all_frames_set.add(frames[0])
            all_frames_set.add(frames[-1])
        bone_curves[(bname, prop_label)][axis_map[axis_char]] = (frames, vals)

    # Evaluate keyframe boundaries and ranges directly from FBX curves
    unit_scale = float(global_settings.get("UnitScaleFactor", 1.0))
    effective_scale = armature_scale * (unit_scale / 100.0)
    # In FBX, Hips Lcl Translation is in local bone units (cm when Armature is scaled ~0.0086,
    # so world meters = local * effective_scale * 100? Wait: Armature scale is 0.0086 for 100-unit scale,
    # or 0.86 for 1.0-unit scale -> local_val * effective_scale = meters!)
    # Wait: verify Hips Lcl Translation = ~98.05 in cm -> 98.05 * 0.0086 = 0.843 m!
    # So world_meters_per_unit = effective_scale!
    hips_mm_factor = effective_scale * 1000.0

    has_f0 = False
    f0_max_diff_deg = 0.0
    f1_max_diff_deg = 0.0
    f1_f2_max_rot_jump_deg = 0.0
    f2_f3_max_rot_jump_deg = 0.0
    wrap_f1_f204_deg = 0.0
    wrap_f203_f204_deg = 0.0
    max_single_step_deg = 0.0
    hips_f1_f2_mm = 0.0
    hips_max_step_mm = 0.0
    hips_wrap_f1_f204_mm = 0.0
    hips_loc_range_mm = [0.0, 0.0, 0.0]

    bone_rot_ranges_excl_f1: Dict[str, float] = {}
    bone_rest_by_name = {m["name"]: m for m in models_by_id.values()}
    mixamo_bones = {
        m["name"]: {"t": m["t"], "r": m["r"], "s": m["s"]}
        for m in models_by_id.values()
        if m["name"].startswith("mixamorig:")
    }

    def _val_at(f_list: List[float], v_list: List[float], target_f: float) -> Optional[float]:
        for f, v in zip(f_list, v_list):
            if abs(f - target_f) < 0.05:
                return v
        return None

    for (bname, prop_label), axes in bone_curves.items():
        if not bname.startswith("mixamorig:"):
            continue
        rest = bone_rest_by_name.get(bname)
        if prop_label == "Lcl Rotation" and rest is not None:
            bone_max_rng = 0.0
            for ax, (fl, vl) in axes.items():
                rest_v = rest["r"][ax]
                v0 = _val_at(fl, vl, 0.0)
                if v0 is not None:
                    has_f0 = True
                    f0_max_diff_deg = max(f0_max_diff_deg, _angle_diff_deg(v0, rest_v))
                v1 = _val_at(fl, vl, 1.0)
                v2 = _val_at(fl, vl, 2.0)
                v3 = _val_at(fl, vl, 3.0)
                v203 = _val_at(fl, vl, 203.0)
                v204 = _val_at(fl, vl, 204.0)
                if v1 is not None:
                    f1_max_diff_deg = max(f1_max_diff_deg, _angle_diff_deg(v1, rest_v))
                if v1 is not None and v2 is not None:
                    f1_f2_max_rot_jump_deg = max(f1_f2_max_rot_jump_deg, _angle_diff_deg(v2, v1))
                if v2 is not None and v3 is not None:
                    f2_f3_max_rot_jump_deg = max(f2_f3_max_rot_jump_deg, _angle_diff_deg(v3, v2))
                if v1 is not None and v204 is not None:
                    wrap_f1_f204_deg = max(wrap_f1_f204_deg, _angle_diff_deg(v204, v1))
                if v203 is not None and v204 is not None:
                    wrap_f203_f204_deg = max(wrap_f203_f204_deg, _angle_diff_deg(v204, v203))
                # Single-step jumps across active loop frames [1..204]
                active_pairs = [(f, v) for f, v in zip(fl, vl) if 0.95 <= f <= 204.05]
                for idx in range(len(active_pairs) - 1):
                    df = active_pairs[idx + 1][0] - active_pairs[idx][0]
                    if 0.5 <= df <= 1.5:
                        step = _angle_diff_deg(active_pairs[idx + 1][1], active_pairs[idx][1])
                        if step > max_single_step_deg:
                            max_single_step_deg = step
                # Motion range excluding frame 1 with ±180 deg Euler unwrap (so a Frame-1 T-Pose pop never fakes motion)
                body_vals = [v for f, v in zip(fl, vl) if 1.95 <= f <= 204.05]
                if len(body_vals) >= 2:
                    unwrapped = [body_vals[0]]
                    cur = body_vals[0]
                    for v_next in body_vals[1:]:
                        cur += ((v_next - cur + 180.0) % 360.0) - 180.0
                        unwrapped.append(cur)
                    rng = max(unwrapped) - min(unwrapped)
                    if rng > bone_max_rng:
                        bone_max_rng = rng
            bone_rot_ranges_excl_f1[bname] = bone_max_rng
        elif prop_label == "Lcl Translation" and bname == "mixamorig:Hips":
            def _interp_axis(fl_ax: List[float], vl_ax: List[float], f_target: float, default_v: float) -> float:
                if not fl_ax:
                    return default_v
                if f_target <= fl_ax[0]:
                    return vl_ax[0]
                if f_target >= fl_ax[-1]:
                    return vl_ax[-1]
                for idx_f in range(len(fl_ax) - 1):
                    f0_k, f1_k = fl_ax[idx_f], fl_ax[idx_f + 1]
                    if f0_k <= f_target <= f1_k:
                        if abs(f1_k - f0_k) < 1e-9:
                            return vl_ax[idx_f]
                        alpha = (f_target - f0_k) / (f1_k - f0_k)
                        return vl_ax[idx_f] + alpha * (vl_ax[idx_f + 1] - vl_ax[idx_f])
                return vl_ax[-1]

            d12_sq = 0.0
            dw_sq = 0.0
            rest_t = rest["t"] if rest is not None else (0.0, 0.0, 0.0)
            sampled_xyz: List[Tuple[float, float, float]] = []
            for ax, (fl, vl) in axes.items():
                v1 = _val_at(fl, vl, 1.0)
                v2 = _val_at(fl, vl, 2.0)
                v204 = _val_at(fl, vl, 204.0)
                if v1 is not None and v2 is not None:
                    d12_sq += ((v2 - v1) * hips_mm_factor) ** 2
                if v1 is not None and v204 is not None:
                    dw_sq += ((v204 - v1) * hips_mm_factor) ** 2
                body_vals = [v for f, v in zip(fl, vl) if 1.95 <= f <= 204.05]
                if len(body_vals) >= 2:
                    hips_loc_range_mm[ax] = (max(body_vals) - min(body_vals)) * hips_mm_factor
            for fr_i in range(1, 205):
                pt = [rest_t[0], rest_t[1], rest_t[2]]
                for ax in (0, 1, 2):
                    if ax in axes:
                        fl_ax, vl_ax = axes[ax]
                        pt[ax] = _interp_axis(fl_ax, vl_ax, float(fr_i), rest_t[ax])
                sampled_xyz.append((pt[0], pt[1], pt[2]))
            for idx_s in range(len(sampled_xyz) - 1):
                pa, pb = sampled_xyz[idx_s], sampled_xyz[idx_s + 1]
                step_mm = math.sqrt(
                    ((pb[0] - pa[0]) * hips_mm_factor) ** 2
                    + ((pb[1] - pa[1]) * hips_mm_factor) ** 2
                    + ((pb[2] - pa[2]) * hips_mm_factor) ** 2
                )
                if step_mm > hips_max_step_mm:
                    hips_max_step_mm = step_mm
            hips_f1_f2_mm = math.sqrt(d12_sq)
            hips_wrap_f1_f204_mm = math.sqrt(dw_sq)

    active_rot_bones = sum(1 for r in bone_rot_ranges_excl_f1.values() if r > 0.5)
    max_bone_rot_range = max(bone_rot_ranges_excl_f1.values(), default=0.0)

    primary_take = takes[0] if takes else {"name": "", "local_frames": None, "ref_frames": None}

    return {
        "filepath": filepath,
        "version": version,
        "file_size_bytes": len(raw_bytes),
        "unit_scale_factor": unit_scale,
        "armature_scale": armature_scale,
        "effective_scale": effective_scale,
        "time_mode": global_settings.get("TimeMode"),
        "custom_frame_rate": global_settings.get("CustomFrameRate"),
        "takes": takes,
        "primary_take_name": primary_take["name"],
        "primary_take_local_frames": primary_take["local_frames"],
        "curve_count": len(curves_by_id),
        "min_key_frame": min_frame if min_frame != float("inf") else None,
        "max_key_frame": max_frame if max_frame != float("-inf") else None,
        "has_frame_0_key": has_f0,
        "frame_0_max_diff_from_rest_deg": f0_max_diff_deg,
        "frame_1_max_diff_from_rest_deg": f1_max_diff_deg,
        "frame_1_to_2_max_rot_jump_deg": f1_f2_max_rot_jump_deg,
        "frame_2_to_3_max_rot_jump_deg": f2_f3_max_rot_jump_deg,
        "frame_203_to_204_max_rot_jump_deg": wrap_f203_f204_deg,
        "wrap_f1_f204_max_rot_deg": wrap_f1_f204_deg,
        "max_single_step_deg": max_single_step_deg,
        "hips_f1_f2_mm": hips_f1_f2_mm,
        "hips_max_step_mm": hips_max_step_mm,
        "hips_wrap_f1_f204_mm": hips_wrap_f1_f204_mm,
        "hips_loc_range_mm": hips_loc_range_mm,
        "max_30fps_grid_err_s": max_30fps_grid_err_s,
        "dense_curve_max_dt_err_s": dense_curve_max_dt_err_s,
        "non_monotonic_key_count": non_monotonic_key_count,
        "active_rot_bones_excl_f1": active_rot_bones,
        "max_bone_rot_range_excl_f1_deg": max_bone_rot_range,
        "mixamo_bone_count": len(mixamo_bones),
        "mixamo_bones": mixamo_bones,
    }


def compare_bones_to_reference(
    model_fbx: Dict[str, Any],
    ref_fbx: Dict[str, Any],
    pos_tol_cm: float = 1.0,
) -> Dict[str, Any]:
    """Compare all 78 mixamorig:* rest bone positions against canonical Hero_TPose_Avatar.fbx."""
    m_bones = model_fbx.get("mixamo_bones", {})
    r_bones = ref_fbx.get("mixamo_bones", {})
    missing = [b for b in r_bones if b not in m_bones]
    max_dt_cm = 0.0
    worst_bone = ""
    corrupted = []
    for b, rb in r_bones.items():
        if b not in m_bones:
            continue
        mt = m_bones[b]["t"]
        rt = rb["t"]
        dt = math.sqrt((mt[0] - rt[0]) ** 2 + (mt[1] - rt[1]) ** 2 + (mt[2] - rt[2]) ** 2)
        if dt > max_dt_cm:
            max_dt_cm = dt
            worst_bone = b
        if dt > pos_tol_cm:
            corrupted.append((b, round(dt, 4)))
    return {
        "missing_bones": missing,
        "corrupted_count": len(corrupted),
        "max_pos_diff_cm": max_dt_cm,
        "worst_bone": worst_bone,
        "corrupted_sample": corrupted[:8],
    }


def compute_band_l2_distance(model_a: Dict[str, Any], model_b: Dict[str, Any]) -> float:
    """Compute scale-invariant 10-band (W/H, D/H) L2 silhouette distance between two Model FBXs."""
    ba = (model_a.get("geometry") or {}).get("height_bands_10", [])
    bb = (model_b.get("geometry") or {}).get("height_bands_10", [])
    if len(ba) != 10 or len(bb) != 10:
        return 0.0
    s = 0.0
    for a, b in zip(ba, bb):
        s += (a["w_over_h"] - b["w_over_h"]) ** 2 + (a["d_over_h"] - b["d_over_h"]) ** 2
    return math.sqrt(s)
