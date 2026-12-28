#!/usr/bin/env python3
"""
Reusable Blender 4.0+ weld-first mesh cleanup, safe decimation, and clean FBX export helpers.

Why weld-first matters:
AI-generated and photogrammetry GLB sculpts frequently split vertices along UV seams.
Running DECIMATE(COLLAPSE) before welding tears seam borders into perforations and loose vertices.
Calling `weld_and_clean_mesh` (or `weld_first_decimate_clean`) merges coincident vertices while
preserving per-loop UVs, strips degenerate faces and stray geometry, recalculates outward normals,
and only then applies an optional single COLLAPSE decimation with UV/MATERIAL/SHARP delimiters.

No machine-specific absolute paths are embedded in this module or in exported FBXs.
"""
from __future__ import annotations

import math
import os
import re
from typing import Dict, Iterable, List, Optional, Sequence, Set, Tuple

_WIN_ABS_RE = re.compile(r"^[A-Za-z]:[\\/]")
_DEFAULT_DELIMIT: Set[str] = {"UV", "MATERIAL", "SHARP"}


def _is_os_absolute_path(path: str) -> bool:
    if not path:
        return False
    if path.startswith("//"):
        # Blender relative-to-blend-file prefix
        return False
    return path.startswith("/") or path.startswith("\\") or bool(_WIN_ABS_RE.match(path))


def sanitize_image_paths_relative(images: Optional[Iterable] = None) -> List[str]:
    """
    Rewrites embedded image filepaths that point to absolute OS locations into plain basenames
    so FBX exports never leak workstation paths. Returns the list of rewritten image names.
    """
    import bpy

    target_images = list(images) if images is not None else list(bpy.data.images)
    rewritten: List[str] = []
    for img in target_images:
        changed = False
        for attr in ("filepath", "filepath_raw"):
            val = getattr(img, attr, "") or ""
            if _is_os_absolute_path(val):
                norm = val.replace("\\", "/")
                base = os.path.basename(norm)
                if base:
                    setattr(img, attr, base)
                    changed = True
        if changed:
            rewritten.append(img.name)
    return rewritten


def compute_mesh_diagnostics(obj) -> Dict[str, object]:
    """Computes lightweight topology and bounds diagnostics for QA logging."""
    import bmesh
    from mathutils import Vector

    if obj is None or obj.type != "MESH":
        raise ValueError(f"Expected MESH object, got {obj!r}")

    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    verts = len(bm.verts)
    edges = len(bm.edges)
    faces = len(bm.faces)
    tris = sum(max(1, len(f.verts) - 2) for f in bm.faces)
    boundary_edges = sum(1 for e in bm.edges if e.is_boundary)
    non_manifold_edges = sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary)
    loose_verts = sum(1 for v in bm.verts if not v.link_faces)
    loose_edges = sum(1 for e in bm.edges if not e.link_faces)
    deg_faces = sum(1 for f in bm.faces if f.calc_area() <= 1e-10)
    signed_vol = bm.calc_volume(signed=True) if faces > 0 else 0.0

    if verts > 0:
        coords = [v.co for v in bm.verts]
        bbox_min = [round(min(c.x for c in coords), 5), round(min(c.y for c in coords), 5), round(min(c.z for c in coords), 5)]
        bbox_max = [round(max(c.x for c in coords), 5), round(max(c.y for c in coords), 5), round(max(c.z for c in coords), 5)]
    else:
        bbox_min = [0.0, 0.0, 0.0]
        bbox_max = [0.0, 0.0, 0.0]

    bm.free()
    return {
        "name": obj.name,
        "verts": verts,
        "edges": edges,
        "faces": faces,
        "tris": tris,
        "boundary_edges": boundary_edges,
        "non_manifold_edges": non_manifold_edges,
        "loose_verts": loose_verts,
        "loose_edges": loose_edges,
        "degenerate_faces": deg_faces,
        "signed_volume": round(float(signed_vol), 6),
        "bbox_min": bbox_min,
        "bbox_max": bbox_max,
    }


def _strip_degenerate_and_loose_bm(bm, deg_edge_dist: float = 1e-6, deg_area_eps: float = 1e-10) -> Tuple[int, int, int]:
    import bmesh

    if len(bm.edges) > 0:
        bmesh.ops.dissolve_degenerate(bm, dist=deg_edge_dist, edges=list(bm.edges))

    deg_faces = [f for f in bm.faces if f.calc_area() <= deg_area_eps or len(f.verts) < 3]
    removed_faces = len(deg_faces)
    if deg_faces:
        bmesh.ops.delete(bm, geom=deg_faces, context="FACES")

    loose_edges = [e for e in bm.edges if not e.link_faces]
    removed_edges = len(loose_edges)
    if loose_edges:
        bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")

    loose_verts = [v for v in bm.verts if not v.link_faces and not v.link_edges]
    removed_verts = len(loose_verts)
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")

    return removed_faces, removed_edges, removed_verts


def weld_and_clean_mesh(
    obj,
    merge_dist: float = 0.0001,
    deg_edge_dist: float = 1e-6,
    deg_area_eps: float = 1e-10,
    remove_degenerate: bool = True,
    remove_loose: bool = True,
    recalc_normals: bool = True,
) -> Dict[str, object]:
    """
    Runs remove_doubles(dist=0.0001) preserving per-loop UVs, removes degenerate faces
    and stray loose edges/vertices, and recalculates outward face normals.
    """
    import bmesh

    if obj is None or obj.type != "MESH":
        raise ValueError(f"Expected MESH object, got {obj!r}")

    before = compute_mesh_diagnostics(obj)

    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    if len(bm.verts) > 0:
        bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=merge_dist)

    removed_faces = 0
    removed_edges = 0
    removed_verts = 0
    if remove_degenerate:
        if len(bm.edges) > 0:
            bmesh.ops.dissolve_degenerate(bm, dist=deg_edge_dist, edges=list(bm.edges))
        deg_faces = [f for f in bm.faces if f.calc_area() <= deg_area_eps or len(f.verts) < 3]
        removed_faces = len(deg_faces)
        if deg_faces:
            bmesh.ops.delete(bm, geom=deg_faces, context="FACES")

    if remove_loose:
        loose_edges = [e for e in bm.edges if not e.link_faces]
        removed_edges = len(loose_edges)
        if loose_edges:
            bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")
        loose_verts = [v for v in bm.verts if not v.link_faces and not v.link_edges]
        removed_verts = len(loose_verts)
        if loose_verts:
            bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")

    if recalc_normals and len(bm.faces) > 0:
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))

    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    after = compute_mesh_diagnostics(obj)
    return {
        "before": before,
        "after": after,
        "removed_deg_faces": removed_faces,
        "removed_loose_edges": removed_edges,
        "removed_loose_verts": removed_verts,
    }


def apply_smooth_angle(obj, smooth_angle_deg: float = 38.0) -> int:
    """Marks faces smooth and flags edges exceeding smooth_angle_deg as sharp."""
    import bmesh

    if obj is None or obj.type != "MESH":
        raise ValueError(f"Expected MESH object, got {obj!r}")

    sharp_rad = math.radians(smooth_angle_deg)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for f in bm.faces:
        f.smooth = True
    sharp_count = 0
    for e in bm.edges:
        if len(e.link_faces) == 2:
            if e.calc_face_angle(0.0) > sharp_rad:
                e.smooth = False
                sharp_count += 1
            else:
                e.smooth = True
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return sharp_count


def decimate_collapse_clean(
    obj,
    target_tris: Optional[int] = None,
    ratio: Optional[float] = None,
    delimit: Optional[Set[str]] = None,
    triangulate: bool = True,
    min_ratio: float = 0.01,
    already_welded: bool = False,
    merge_dist: float = 0.0001,
    recalc_normals: bool = True,
) -> Dict[str, object]:
    """
    Applies a single DECIMATE(COLLAPSE) pass delimited by UV/MATERIAL/SHARP strictly AFTER weld.
    If `already_welded` is False, `weld_and_clean_mesh` is automatically executed first.
    Always runs post-decimate degenerate/loose cleanup and optional normal recalculation.
    """
    import bpy
    import bmesh

    if obj is None or obj.type != "MESH":
        raise ValueError(f"Expected MESH object, got {obj!r}")

    if not already_welded:
        weld_and_clean_mesh(obj, merge_dist=merge_dist, recalc_normals=recalc_normals)

    current_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    if ratio is None:
        if target_tris is None or target_tris <= 0 or current_tris <= target_tris:
            return {"applied": False, "ratio": 1.0, "after": compute_mesh_diagnostics(obj)}
        eff_ratio = float(target_tris) / float(current_tris)
    else:
        eff_ratio = float(ratio)

    eff_ratio = max(float(min_ratio), min(1.0, eff_ratio))
    if eff_ratio >= 0.9999:
        return {"applied": False, "ratio": 1.0, "after": compute_mesh_diagnostics(obj)}

    eff_delimit = set(delimit) if delimit is not None else set(_DEFAULT_DELIMIT)

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    mod = obj.modifiers.new(name="WeldFirstDecimate", type="DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = eff_ratio
    mod.delimit = eff_delimit
    mod.use_collapse_triangulate = bool(triangulate)
    bpy.ops.object.modifier_apply(modifier=mod.name)

    bm = bmesh.new()
    bm.from_mesh(obj.data)
    rem_f, rem_e, rem_v = _strip_degenerate_and_loose_bm(bm)
    if recalc_normals and len(bm.faces) > 0:
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    return {
        "applied": True,
        "ratio": round(eff_ratio, 5),
        "delimit": sorted(eff_delimit),
        "post_removed_deg_faces": rem_f,
        "post_removed_loose_edges": rem_e,
        "post_removed_loose_verts": rem_v,
        "after": compute_mesh_diagnostics(obj),
    }


def weld_first_decimate_clean(
    obj,
    merge_dist: float = 0.0001,
    target_tris: Optional[int] = None,
    ratio: Optional[float] = None,
    delimit: Optional[Set[str]] = None,
    recalc_normals: bool = True,
    smooth_angle_deg: Optional[float] = None,
) -> Dict[str, object]:
    """
    Full single-pass weld-first pipeline:
      1. Weld coincident seam vertices (`remove_doubles(dist=0.0001)`).
      2. Strip degenerate faces and stray loose edges/verts.
      3. Recalculate outward normals.
      4. Optionally run a single `DECIMATE(COLLAPSE, delimit={'UV','MATERIAL','SHARP'})`.
      5. Post-decimate cleanup + optional smooth/sharp angle marking.
    """
    weld_res = weld_and_clean_mesh(
        obj,
        merge_dist=merge_dist,
        remove_degenerate=True,
        remove_loose=True,
        recalc_normals=recalc_normals,
    )
    dec_res = {"applied": False, "ratio": 1.0}
    if target_tris is not None or ratio is not None:
        dec_res = decimate_collapse_clean(
            obj,
            target_tris=target_tris,
            ratio=ratio,
            delimit=delimit if delimit is not None else _DEFAULT_DELIMIT,
            already_welded=True,
            recalc_normals=recalc_normals,
        )

    sharp_edges = None
    if smooth_angle_deg is not None:
        sharp_edges = apply_smooth_angle(obj, smooth_angle_deg=smooth_angle_deg)

    return {
        "before": weld_res["before"],
        "after_weld": weld_res["after"],
        "decimate": dec_res,
        "sharp_edges": sharp_edges,
        "after": compute_mesh_diagnostics(obj),
    }


def export_fbx_clean(
    filepath: str,
    objects: Optional[Sequence] = None,
    sanitize_paths: bool = True,
    bake_space_transform: bool = False,
    apply_scale_options: str = "FBX_SCALE_ALL",
    axis_forward: str = "-Z",
    axis_up: str = "Y",
    mesh_smooth_type: str = "FACE",
    use_mesh_modifiers: bool = True,
    add_leaf_bones: bool = False,
    object_types: Optional[Set[str]] = None,
    use_selection: bool = True,
    path_mode: str = "STRIP",
    embed_textures: bool = False,
    **extra_kwargs,
) -> str:
    """
    Exports FBX with relative/stripped texture paths only (never ABSOLUTE) so machine-local
    paths are never baked into repository assets.
    """
    import bpy

    norm_mode = (path_mode or "STRIP").upper()
    if norm_mode == "ABSOLUTE":
        raise ValueError("Refusing FBX export with path_mode='ABSOLUTE'; use 'STRIP' or 'RELATIVE'.")

    if sanitize_paths:
        sanitize_image_paths_relative()

    if objects is not None:
        bpy.ops.object.select_all(action="DESELECT")
        obj_list = list(objects)
        for o in obj_list:
            o.select_set(True)
        if obj_list:
            bpy.context.view_layer.objects.active = obj_list[0]
        use_selection = True

    out_dir = os.path.dirname(os.path.abspath(filepath))
    if out_dir:
        os.makedirs(out_dir, exist_ok=True)

    eff_types = set(object_types) if object_types is not None else {"MESH"}
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=use_selection,
        object_types=eff_types,
        bake_space_transform=bake_space_transform,
        apply_scale_options=apply_scale_options,
        axis_forward=axis_forward,
        axis_up=axis_up,
        mesh_smooth_type=mesh_smooth_type,
        use_mesh_modifiers=use_mesh_modifiers,
        add_leaf_bones=add_leaf_bones,
        path_mode=norm_mode,
        embed_textures=embed_textures,
        **extra_kwargs,
    )
    return filepath
