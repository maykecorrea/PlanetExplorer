"""Headless Blender 4.0.2 batch FBX inspector for PlanetExplorer E2E Suite.

Invoked as:
  /usr/bin/blender --background --factory-startup \
    --python tools/e2e_suite/engines/blender_inspector.py -- \
    --manifest <in.json> --out <out.json>
"""

import argparse
import json
import math
import os
import re
import sys

if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")

import bmesh
import bpy

MODE_RANK = {
    "light": 1,
    "weights": 2,
    "anim": 3,
    "full": 4,
}


def configure_safe_cycles_cpu(scene):
    """Enforce Cycles CPU safety (never enable OpenImageDenoise on this VM)."""
    try:
        if hasattr(scene, "cycles") and scene.cycles is not None:
            scene.cycles.device = "CPU"
            scene.cycles.use_denoising = False
    except Exception:
        pass


def _norm_rel(path):
    rel = str(path or "").replace("\\", "/")
    while rel.startswith("./"):
        rel = rel[2:]
    return rel.lstrip("/")


def _count_raw_fbx_nonfinite_verts(abs_path):
    """Count vertices with IEEE-754 NaN/Inf coordinates directly in raw binary FBX.

    Blender 4.0.2's io_scene_fbx.import_fbx.blen_read_geom() invokes
    mesh.validate(clean_customdata=False), silently coercing NaN vertices to 0.0
    before Python inspects me.vertices. Parsing the raw binary FBX Vertices
    nodes catches NaN/Inf geometry defects before validation masks them.
    """
    try:
        from io_scene_fbx import parse_fbx
    except Exception:
        return 0
    try:
        root_elem, _version = parse_fbx.parse(abs_path)
    except Exception:
        return 0
    if root_elem is None:
        return 0

    try:
        import numpy as _np
    except Exception:
        _np = None

    nonfinite = 0
    stack = [root_elem]
    while stack:
        elem = stack.pop()
        if getattr(elem, "id", None) == b"Vertices":
            props = getattr(elem, "props", None)
            if props:
                coords = props[0]
                n_coords = len(coords)
                if n_coords >= 3:
                    handled_np = False
                    if _np is not None:
                        try:
                            arr = _np.asarray(coords, dtype=_np.float64)
                            if not bool(_np.all(_np.isfinite(arr))):
                                n_triples = (n_coords // 3) * 3
                                triples = arr[:n_triples].reshape(-1, 3)
                                nonfinite += int(_np.sum(~_np.all(_np.isfinite(triples), axis=1)))
                                if n_coords > n_triples and not bool(_np.all(_np.isfinite(arr[n_triples:]))):
                                    nonfinite += 1
                            handled_np = True
                        except Exception:
                            handled_np = False
                    if not handled_np:
                        for idx in range(0, n_coords - 2, 3):
                            if not (
                                math.isfinite(coords[idx])
                                and math.isfinite(coords[idx + 1])
                                and math.isfinite(coords[idx + 2])
                            ):
                                nonfinite += 1
        children = getattr(elem, "elems", None)
        if children:
            stack.extend(children)
    return nonfinite


def strip_bone_prefix(name):
    """Normalize bone / vertex-group names across mixamorig:, Armature|, etc."""
    if not name:
        return ""
    s = name
    if "|" in s:
        s = s.split("|")[-1]
    if ":" in s:
        s = s.split(":")[-1]
    s = re.sub(r"^mixamorig\d*_", "", s, flags=re.IGNORECASE)
    return s


def count_loose_islands(bm):
    """Return (total_islands, tiny_shard_islands <= 4 verts) via iterative BFS."""
    bm.verts.ensure_lookup_table()
    visited = set()
    islands = 0
    tiny_shards = 0
    for v in bm.verts:
        idx = v.index
        if idx in visited:
            continue
        islands += 1
        stack = [v]
        visited.add(idx)
        comp_size = 0
        while stack:
            cur = stack.pop()
            comp_size += 1
            for e in cur.link_edges:
                other = e.other_vert(cur)
                oidx = other.index
                if oidx not in visited:
                    visited.add(oidx)
                    stack.append(other)
        if comp_size <= 4:
            tiny_shards += 1
    return islands, tiny_shards


def inspect_single_fbx(abs_path, rel_path, mode):
    if mode not in MODE_RANK:
        mode = "full"

    if not os.path.isfile(abs_path):
        return {
            "path": rel_path,
            "mode": mode,
            "exists": False,
            "import_ok": False,
            "error": f"File not found: {rel_path}",
            "file_bytes": 0,
        }

    file_bytes = os.path.getsize(abs_path)
    do_weights = mode in ("weights", "anim", "full")
    do_actions = mode in ("anim", "full")
    do_bmesh = mode == "full"

    bpy.ops.wm.read_factory_settings(use_empty=True)
    configure_safe_cycles_cpu(bpy.context.scene)

    try:
        bpy.ops.import_scene.fbx(filepath=abs_path, use_anim=do_actions)
    except Exception as exc:
        return {
            "path": rel_path,
            "mode": mode,
            "exists": True,
            "import_ok": False,
            "error": f"FBX import failed: {type(exc).__name__}: {exc}",
            "file_bytes": file_bytes,
        }

    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    arm_objs = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    cam_objs = [o for o in bpy.context.scene.objects if o.type == "CAMERA"]
    light_objs = [o for o in bpy.context.scene.objects if o.type == "LIGHT"]

    verts = 0
    faces = 0
    tris = 0
    uv_layers = 0
    raw_fbx_nan_verts = _count_raw_fbx_nonfinite_verts(abs_path) if (do_bmesh or mode == "light") else 0
    nan_verts = raw_fbx_nan_verts
    materials = []
    mat_seen = set()

    min_x = float("inf")
    min_y = float("inf")
    min_z = float("inf")
    max_x = float("-inf")
    max_y = float("-inf")
    max_z = float("-inf")
    finite_xs = [] if do_bmesh else None

    vgroup_names = []
    vgroup_seen = set()
    weighted_vgroups = set()

    open_edges = 0
    non_manifold = 0
    zero_area_faces = 0
    loose_islands = 0
    tiny_shard_islands = 0

    for obj in mesh_objs:
        me = obj.data
        if me is None:
            continue
        verts += len(me.vertices)
        faces += len(me.polygons)
        for p in me.polygons:
            n_v = len(p.vertices)
            if n_v >= 3:
                tris += n_v - 2
        if len(me.uv_layers) > uv_layers:
            uv_layers = len(me.uv_layers)

        for slot in obj.material_slots:
            if slot.material is not None:
                mname = slot.material.name
                if mname not in mat_seen:
                    mat_seen.add(mname)
                    materials.append(mname)

        mat_w = obj.matrix_world
        vg_index_to_name = {}
        if do_weights:
            for vg in obj.vertex_groups:
                vg_index_to_name[vg.index] = vg.name
                if vg.name not in vgroup_seen:
                    vgroup_seen.add(vg.name)
                    vgroup_names.append(vg.name)

        for v in me.vertices:
            co = mat_w @ v.co
            x, y, z = float(co.x), float(co.y), float(co.z)
            if not (math.isfinite(x) and math.isfinite(y) and math.isfinite(z)):
                nan_verts += 1
            else:
                if x < min_x:
                    min_x = x
                if y < min_y:
                    min_y = y
                if z < min_z:
                    min_z = z
                if x > max_x:
                    max_x = x
                if y > max_y:
                    max_y = y
                if z > max_z:
                    max_z = z
                if finite_xs is not None:
                    finite_xs.append(x)

            if do_weights and vg_index_to_name:
                for g in v.groups:
                    if g.weight > 1e-4:
                        gname = vg_index_to_name.get(g.group)
                        if gname:
                            weighted_vgroups.add(gname)

        if do_bmesh and len(me.vertices) > 0:
            bm = bmesh.new()
            try:
                bm.from_mesh(me)
                bm.transform(mat_w)
                for e in bm.edges:
                    nf = len(e.link_faces)
                    if nf == 1:
                        open_edges += 1
                    elif nf == 0 or nf > 2:
                        non_manifold += 1
                for f in bm.faces:
                    if f.calc_area() < 1e-8:
                        zero_area_faces += 1
                isl, shards = count_loose_islands(bm)
                loose_islands += isl
                tiny_shard_islands += shards
            finally:
                bm.free()

    if math.isfinite(min_x):
        bbox_min = [round(min_x, 6), round(min_y, 6), round(min_z, 6)]
        bbox_max = [round(max_x, 6), round(max_y, 6), round(max_z, 6)]
        bbox_size = [
            round(max_x - min_x, 6),
            round(max_y - min_y, 6),
            round(max_z - min_z, 6),
        ]
        bbox_center = [
            round(0.5 * (min_x + max_x), 6),
            round(0.5 * (min_y + max_y), 6),
            round(0.5 * (min_z + max_z), 6),
        ]
    else:
        bbox_min = [0.0, 0.0, 0.0]
        bbox_max = [0.0, 0.0, 0.0]
        bbox_size = [0.0, 0.0, 0.0]
        bbox_center = [0.0, 0.0, 0.0]

    entry = {
        "path": rel_path,
        "mode": mode,
        "exists": True,
        "import_ok": True,
        "error": None,
        "file_bytes": file_bytes,
        "mesh_count": len(mesh_objs),
        "armature_count": len(arm_objs),
        "camera_count": len(cam_objs),
        "light_count": len(light_objs),
        "verts": verts,
        "faces": faces,
        "tris": tris,
        "uv_layers": uv_layers,
        "has_uv": uv_layers >= 1,
        "materials": materials,
        "material_count": len(materials),
        "nan_verts": nan_verts,
        "raw_fbx_nan_verts": raw_fbx_nan_verts,
        "bbox_min": bbox_min,
        "bbox_max": bbox_max,
        "bbox_center": bbox_center,
        "bbox_size": bbox_size,
    }

    if do_weights:
        bone_names = []
        bone_seen = set()
        for arm in arm_objs:
            if arm.data is None:
                continue
            for b in arm.data.bones:
                if b.name not in bone_seen:
                    bone_seen.add(b.name)
                    bone_names.append(b.name)
        weighted_sorted = sorted(weighted_vgroups)
        canon_sorted = sorted({strip_bone_prefix(g) for g in weighted_sorted if strip_bone_prefix(g)})
        entry["bone_count"] = len(bone_names)
        entry["bone_names"] = bone_names
        entry["vertex_groups"] = sorted(vgroup_names)
        entry["weighted_vertex_groups"] = weighted_sorted
        entry["canonical_weighted_groups"] = canon_sorted

    if do_actions:
        action_names = []
        max_span = 0.0
        max_rot_delta = 0.0
        max_loc_delta = 0.0
        for act in bpy.data.actions:
            action_names.append(act.name)
            fmin, fmax = act.frame_range
            span = float(fmax - fmin)
            if span > max_span:
                max_span = span
            for fc in act.fcurves:
                pts = fc.keyframe_points
                if len(pts) < 2:
                    continue
                vals = [float(kp.co[1]) for kp in pts]
                delta = max(vals) - min(vals)
                dp = fc.data_path or ""
                if "rotation" in dp:
                    if delta > max_rot_delta:
                        max_rot_delta = delta
                elif "location" in dp:
                    if delta > max_loc_delta:
                        max_loc_delta = delta
        entry["action_count"] = len(action_names)
        entry["action_names"] = action_names
        entry["action_frame_span"] = round(max_span, 4)
        entry["action_max_rot_delta"] = round(max_rot_delta, 6)
        entry["action_max_loc_delta"] = round(max_loc_delta, 6)
        entry["action_has_motion"] = bool(
            len(action_names) > 0 and (max_rot_delta > 0.005 or max_loc_delta > 0.01)
        )

    if do_bmesh:
        span_x = float(bbox_size[0])
        xs = finite_xs or []
        finite_count = len(xs)
        x_neg = sum(1 for x in xs if x < -1e-4)
        x_pos = sum(1 for x in xs if x > 1e-4)
        denom = max(1, max(x_neg, x_pos))
        sym_ratio = float(min(x_neg, x_pos)) / float(denom) if (x_neg > 0 or x_pos > 0) else 0.0
        gap_half = max(0.015, 0.04 * span_x)
        near_zero = sum(1 for x in xs if abs(x) < gap_half)
        center_gap_ratio = float(near_zero) / float(max(1, finite_count))
        zero_area_ratio = float(zero_area_faces) / float(max(1, faces))
        is_paired = (
            (0.42 <= span_x < 1.20)
            and (sym_ratio >= 0.95)
            and (center_gap_ratio <= 0.03)
            and (loose_islands >= 2)
        )
        entry["open_edges"] = open_edges
        entry["non_manifold"] = non_manifold
        entry["zero_area_faces"] = zero_area_faces
        entry["zero_area_ratio"] = round(zero_area_ratio, 6)
        entry["loose_islands"] = loose_islands
        entry["tiny_shard_islands"] = tiny_shard_islands
        entry["span_x"] = round(span_x, 6)
        entry["x_neg_verts"] = x_neg
        entry["x_pos_verts"] = x_pos
        entry["sym_ratio"] = round(sym_ratio, 6)
        entry["center_gap_ratio"] = round(center_gap_ratio, 6)
        entry["is_paired_glove_or_boot"] = bool(is_paired)

    return entry


def parse_args(argv):
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser(description="PlanetExplorer Blender FBX Inspector")
    parser.add_argument("--manifest", required=True)
    parser.add_argument("--out", required=True)
    return parser.parse_args(argv)


def main():
    args = parse_args(sys.argv)
    with open(args.manifest, "r", encoding="utf-8") as f:
        manifest = json.load(f)

    repo_root = manifest["repo_root"]
    items = manifest.get("items", [])

    # Deduplicate and upgrade modes so every FBX is imported at most once.
    merged = {}
    for item in items:
        rel = _norm_rel(item.get("path", ""))
        if not rel:
            continue
        mode = str(item.get("mode", "full")).lower()
        if mode not in MODE_RANK:
            mode = "full"
        prev = merged.get(rel)
        if prev is None or MODE_RANK[mode] > MODE_RANK[prev]:
            merged[rel] = mode

    results = {}
    for rel in sorted(merged.keys()):
        mode = merged[rel]
        abs_path = os.path.join(repo_root, rel)
        results[rel] = inspect_single_fbx(abs_path, rel, mode)

    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump({"results": results}, f, indent=2)


if __name__ == "__main__":
    main()
