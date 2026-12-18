# ==============================================================================
# Planet Discover — Gerador Modular de Meshes VFX 3D AAA (Blender 4.0.2)
# - Default: gera APENAS os 12 novos meshes esculpidos AAA em Unity Y-up nativo
#   (bake_space_transform=True, Lcl Rotation=(0,0,0), +Y Up, +Z Forward)
# - --include-legacy: tambem regenera os 10 meshes legados (Z-up, bake_space_transform=False)
# - --render-qa <dir>: reimporta os FBXs exportados e renderiza contact sheets Cycles CPU
#   em <dir> (NUNCA dentro de Game/Assets/)
# ==============================================================================
import argparse
import math
import os
import sys
from pathlib import Path

if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

REPO_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_OUT_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Models" / "VFX"
OUT_DIR = str(DEFAULT_OUT_DIR)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


# ==============================================================================
# LEGACY EXPORTER (bake_space_transform=False) — SOMENTE para --include-legacy
# ==============================================================================
def finalize_and_export(name, bm, smooth=True, out_dir=None):
    target_dir = out_dir or OUT_DIR
    os.makedirs(target_dir, exist_ok=True)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    tri_count = sum(max(1, len(p.vertices) - 2) for p in mesh.polygons)
    has_uv = len(mesh.uv_layers) > 0

    out_path = os.path.join(target_dir, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
    )
    print(f"EXPORTED_LEGACY {name}.fbx | verts={len(mesh.vertices)} tris={tri_count} uv={has_uv}")
    return tri_count


def add_ribbon_strip(bm, uv_layer, rings, u_list):
    """Conecta uma lista de aneis (cada anel = lista de Vector) criando quads com UV linear (U=u_list[i], V=0..1)."""
    vert_rings = []
    for ring in rings:
        vert_rings.append([bm.verts.new(p) for p in ring])
    n_rings = len(vert_rings)
    n_pts = len(vert_rings[0])
    for i in range(n_rings - 1):
        u0 = u_list[i]
        u1 = u_list[i + 1]
        for j in range(n_pts - 1):
            v0 = j / float(n_pts - 1)
            v1 = (j + 1) / float(n_pts - 1)
            try:
                f = bm.faces.new(
                    (
                        vert_rings[i][j],
                        vert_rings[i + 1][j],
                        vert_rings[i + 1][j + 1],
                        vert_rings[i][j + 1],
                    )
                )
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
            except ValueError:
                pass


# ==============================================================================
# AAA EXPORTER (bake_space_transform=True -> Unity Native +Y Up / +Z Forward)
# ==============================================================================
def _validate_bm_before_export(name, bm):
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    nan_verts = 0
    for v in bm.verts:
        if any(math.isnan(c) or math.isinf(c) for c in v.co):
            nan_verts += 1
    zero_area = 0
    for f in bm.faces:
        if f.calc_area() < 1e-7:
            zero_area += 1
    if nan_verts > 0:
        raise RuntimeError(f"{name}: found {nan_verts} NaN/Inf vertices!")
    if zero_area > 0:
        raise RuntimeError(f"{name}: found {zero_area} zero-area faces!")
    if len(bm.verts) <= 20:
        raise RuntimeError(f"{name}: too few vertices ({len(bm.verts)})")


def finalize_and_export_aaa(name, bm, out_dir=None, default_smooth=None):
    """Exports a single-object sculpted AAA VFX mesh with Unity native Y-up / +Z-forward baked into Geometry.Vertices."""
    target_dir = out_dir or OUT_DIR
    os.makedirs(target_dir, exist_ok=True)
    bm.normal_update()
    _validate_bm_before_export(name, bm)

    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    if default_smooth is not None:
        for p in mesh.polygons:
            p.use_smooth = bool(default_smooth)

    # Guarantee zero embedded materials & single UVMap layer
    mesh.materials.clear()
    if len(mesh.uv_layers) != 1:
        raise RuntimeError(f"{name}: expected exactly 1 UV layer, got {len(mesh.uv_layers)}")
    mesh.uv_layers[0].name = "UVMap"
    mesh.update()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    tri_count = sum(max(1, len(p.vertices) - 2) for p in mesh.polygons)
    if tri_count < 150 or tri_count > 1500:
        raise RuntimeError(f"{name}: tri count {tri_count} outside [150, 1500]")

    out_path = os.path.join(target_dir, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        use_space_transform=True,
        bake_space_transform=True,
        object_types={"MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=False,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="RELATIVE",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )

    # Compute expected Unity bounds directly from Blender coords: X_u=-X_b, Y_u=+Z_b, Z_u=-Y_b
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    uw = max(xs) - min(xs)
    uh = max(zs) - min(zs)
    ud = max(ys) - min(ys)
    print(
        f"EXPORTED_AAA {name}.fbx | verts={len(mesh.vertices)} tris={tri_count} "
        f"uv={len(mesh.uv_layers)} unity_dim=({uw:.3f}x{uh:.3f}x{ud:.3f})"
    )
    return {
        "name": name,
        "path": out_path,
        "verts": len(mesh.vertices),
        "polys": len(mesh.polygons),
        "tris": tri_count,
        "unity_min": (-max(xs), min(zs), -max(ys)),
        "unity_max": (-min(xs), max(zs), -min(ys)),
        "unity_dim": (uw, uh, ud),
    }


# ==============================================================================
# SCULPTING GEOMETRY HELPERS (Watertight Closed Sub-Shells, Bevels, UVs)
# ==============================================================================
def _recalc_shell_outward(bm, faces):
    """Recalculates face normals on a closed sub-shell and guarantees positive signed volume (100% outward)."""
    if not faces:
        return
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    bm.normal_update()
    vol6 = 0.0
    for f in faces:
        vs = [v.co for v in f.verts]
        v0 = vs[0]
        for k in range(1, len(vs) - 1):
            vol6 += v0.dot(vs[k].cross(vs[k + 1]))
    if vol6 < 0.0:
        bmesh.ops.reverse_faces(bm, faces=faces)
        bm.normal_update()


def _set_faces_smooth(faces, smooth):
    for f in faces:
        f.smooth = smooth


def _apply_planar_circle_uv(faces, uv_layer, radius_norm, plane="XY"):
    """Maps every loop to a centered circular UV strictly within radius <= 0.49 around (0.5, 0.5)."""
    inv_d = 1.0 / (2.0 * radius_norm)
    for f in faces:
        for lp in f.loops:
            p = lp.vert.co
            if plane == "XY":
                u = 0.5 + p.x * inv_d
                v = 0.5 - p.y * inv_d
            else:  # XZ portal plane
                u = 0.5 + p.x * inv_d
                v = 0.5 + p.z * inv_d
            lp[uv_layer].uv = (u, v)


def _apply_seam_safe_spherical_uv(faces, uv_layer):
    for f in faces:
        raw = []
        for lp in f.loops:
            p = lp.vert.co
            r = max(1e-6, p.length)
            u = math.atan2(p.y, p.x) / (2.0 * math.pi) + 0.5
            v = math.asin(max(-1.0, min(1.0, p.z / r))) / math.pi + 0.5
            raw.append([u, v])
        us = [c[0] for c in raw]
        if max(us) - min(us) > 0.5:
            for c in raw:
                if c[0] < 0.25:
                    c[0] += 1.0
        for lp, (u, v) in zip(f.loops, raw):
            lp[uv_layer].uv = (u, v)


def add_closed_torus_profile(
    bm,
    uv_layer,
    segs,
    profile_rz,
    transform=None,
    smooth=False,
    uv_mode="strip",
    uv_radius_norm=1.24,
    uv_plane="XY",
    u_repeat=1.0,
    z_wave_amp=0.0,
    z_wave_freq=2.0,
):
    """Builds a watertight closed revolved ring from a closed 2D (r, z) polygon profile."""
    n_p = len(profile_rz)
    rings = []
    for s in range(segs):
        a = (s / float(segs)) * 2.0 * math.pi
        ca, sa = math.cos(a), math.sin(a)
        zw = z_wave_amp * math.sin(z_wave_freq * a) if z_wave_amp != 0.0 else 0.0
        ring = []
        for pr, pz in profile_rz:
            p = Vector((ca * pr, sa * pr, pz + zw))
            if transform is not None:
                p = transform @ p
            ring.append(bm.verts.new(p))
        rings.append(ring)

    faces = []
    for s in range(segs):
        ns = (s + 1) % segs
        u0 = (s / float(segs)) * u_repeat
        u1 = ((s + 1) / float(segs)) * u_repeat
        for j in range(n_p):
            nj = (j + 1) % n_p
            v0 = j / float(n_p)
            v1 = (j + 1) / float(n_p)
            f = bm.faces.new((rings[s][j], rings[ns][j], rings[ns][nj], rings[s][nj]))
            f.loops[0][uv_layer].uv = (u0, v0)
            f.loops[1][uv_layer].uv = (u1, v0)
            f.loops[2][uv_layer].uv = (u1, v1)
            f.loops[3][uv_layer].uv = (u0, v1)
            faces.append(f)

    _recalc_shell_outward(bm, faces)
    _set_faces_smooth(faces, smooth)
    if uv_mode == "planar_circle":
        _apply_planar_circle_uv(faces, uv_layer, uv_radius_norm, plane=uv_plane)
    return faces


def add_closed_loft_with_caps(
    bm,
    uv_layer,
    ring_pts_list,
    smooth=False,
    cap_start_apex=None,
    cap_end_apex=None,
    cap_start_flat=False,
    cap_end_flat=False,
    u_list=None,
    v_mode="ring_frac",
):
    """Lofts a sequence of closed polygon loops into a watertight 3D shell with optional apex/flat caps."""
    n_rings = len(ring_pts_list)
    n_pts = len(ring_pts_list[0])
    if u_list is None:
        u_min = 0.08 if cap_start_apex is not None else 0.0
        u_max = 0.92 if cap_end_apex is not None else 1.0
        u_list = [u_min + (u_max - u_min) * (i / float(max(1, n_rings - 1))) for i in range(n_rings)]

    v_rings = [[bm.verts.new(p) for p in ring] for ring in ring_pts_list]
    faces = []
    for i in range(n_rings - 1):
        u0, u1 = u_list[i], u_list[i + 1]
        for j in range(n_pts):
            nj = (j + 1) % n_pts
            v0 = j / float(n_pts)
            v1 = (j + 1) / float(n_pts)
            f = bm.faces.new((v_rings[i][j], v_rings[i][nj], v_rings[i + 1][nj], v_rings[i + 1][j]))
            if v_mode == "ring_u":
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u0, v1)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u1, v0)
            else:
                f.loops[0][uv_layer].uv = (v0, u0)
                f.loops[1][uv_layer].uv = (v1, u0)
                f.loops[2][uv_layer].uv = (v1, u1)
                f.loops[3][uv_layer].uv = (v0, u1)
            faces.append(f)

    if cap_start_apex is not None:
        va = bm.verts.new(cap_start_apex)
        u_cap = max(0.0, u_list[0] - 0.08)
        if abs(u_cap - u_list[0]) < 0.01:
            u_cap = min(1.0, u_list[0] + 0.06)
        for j in range(n_pts):
            nj = (j + 1) % n_pts
            v0 = j / float(n_pts)
            v1 = (j + 1) / float(n_pts)
            f = bm.faces.new((va, v_rings[0][nj], v_rings[0][j]))
            if v_mode == "ring_u":
                f.loops[0][uv_layer].uv = (u_cap, 0.5)
                f.loops[1][uv_layer].uv = (u_list[0], v1)
                f.loops[2][uv_layer].uv = (u_list[0], v0)
            else:
                f.loops[0][uv_layer].uv = (0.5, u_cap)
                f.loops[1][uv_layer].uv = (v1, u_list[0])
                f.loops[2][uv_layer].uv = (v0, u_list[0])
            faces.append(f)
    elif cap_start_flat:
        center = sum(ring_pts_list[0], Vector()) / float(n_pts)
        vc = bm.verts.new(center)
        r_uv = 0.045
        v_center = max(0.05, min(0.95, u_list[0]))
        for j in range(n_pts):
            nj = (j + 1) % n_pts
            ang_j = 2.0 * math.pi * j / float(n_pts)
            ang_nj = 2.0 * math.pi * nj / float(n_pts)
            f = bm.faces.new((vc, v_rings[0][nj], v_rings[0][j]))
            if v_mode == "ring_u":
                f.loops[0][uv_layer].uv = (v_center, 0.5)
                f.loops[1][uv_layer].uv = (v_center + r_uv * math.cos(ang_nj), 0.5 + r_uv * math.sin(ang_nj))
                f.loops[2][uv_layer].uv = (v_center + r_uv * math.cos(ang_j), 0.5 + r_uv * math.sin(ang_j))
            else:
                f.loops[0][uv_layer].uv = (0.5, v_center)
                f.loops[1][uv_layer].uv = (0.5 + r_uv * math.cos(ang_nj), v_center + r_uv * math.sin(ang_nj))
                f.loops[2][uv_layer].uv = (0.5 + r_uv * math.cos(ang_j), v_center + r_uv * math.sin(ang_j))
            faces.append(f)

    if cap_end_apex is not None:
        va = bm.verts.new(cap_end_apex)
        u_cap = min(1.0, u_list[-1] + 0.08)
        if abs(u_cap - u_list[-1]) < 0.01:
            u_cap = max(0.0, u_list[-1] - 0.06)
        for j in range(n_pts):
            nj = (j + 1) % n_pts
            v0 = j / float(n_pts)
            v1 = (j + 1) / float(n_pts)
            f = bm.faces.new((v_rings[-1][j], v_rings[-1][nj], va))
            if v_mode == "ring_u":
                f.loops[0][uv_layer].uv = (u_list[-1], v0)
                f.loops[1][uv_layer].uv = (u_list[-1], v1)
                f.loops[2][uv_layer].uv = (u_cap, 0.5)
            else:
                f.loops[0][uv_layer].uv = (v0, u_list[-1])
                f.loops[1][uv_layer].uv = (v1, u_list[-1])
                f.loops[2][uv_layer].uv = (0.5, u_cap)
            faces.append(f)
    elif cap_end_flat:
        center = sum(ring_pts_list[-1], Vector()) / float(n_pts)
        vc = bm.verts.new(center)
        r_uv = 0.045
        v_center = max(0.05, min(0.95, u_list[-1]))
        for j in range(n_pts):
            nj = (j + 1) % n_pts
            ang_j = 2.0 * math.pi * j / float(n_pts)
            ang_nj = 2.0 * math.pi * nj / float(n_pts)
            f = bm.faces.new((v_rings[-1][j], v_rings[-1][nj], vc))
            if v_mode == "ring_u":
                f.loops[0][uv_layer].uv = (v_center + r_uv * math.cos(ang_j), 0.5 + r_uv * math.sin(ang_j))
                f.loops[1][uv_layer].uv = (v_center + r_uv * math.cos(ang_nj), 0.5 + r_uv * math.sin(ang_nj))
                f.loops[2][uv_layer].uv = (v_center, 0.5)
            else:
                f.loops[0][uv_layer].uv = (0.5 + r_uv * math.cos(ang_j), v_center + r_uv * math.sin(ang_j))
                f.loops[1][uv_layer].uv = (0.5 + r_uv * math.cos(ang_nj), v_center + r_uv * math.sin(ang_nj))
                f.loops[2][uv_layer].uv = (0.5, v_center)
            faces.append(f)

    _recalc_shell_outward(bm, faces)
    _set_faces_smooth(faces, smooth)
    return faces


def add_beveled_hex_plate(bm, uv_layer, cx, cz, r_outer, r_inset, half_thick, r_cyl, uv_scale=1.42):
    """Creates a single watertight beveled hexagonal shield cell projected onto convex cylinder facing -Y."""
    def proj(x, z, y_off):
        # Cylinder centered at (0, +r_cyl, 0) so center (x=0) sits at y=0 and outer edges curve toward +Y (convex toward -Y!)
        ang = x / r_cyl
        px = math.sin(ang) * (r_cyl - y_off)
        py = r_cyl - math.cos(ang) * (r_cyl - y_off)
        return Vector((px, py, z))

    angles = [math.radians(60.0 * k + 30.0) for k in range(6)]
    front_in = [proj(cx + math.cos(a) * r_inset, cz + math.sin(a) * r_inset, half_thick) for a in angles]
    front_out = [proj(cx + math.cos(a) * r_outer, cz + math.sin(a) * r_outer, half_thick * 0.42) for a in angles]
    back_out = [proj(cx + math.cos(a) * r_outer, cz + math.sin(a) * r_outer, -half_thick * 0.42) for a in angles]
    back_in = [proj(cx + math.cos(a) * r_inset, cz + math.sin(a) * r_inset, -half_thick) for a in angles]

    faces = add_closed_loft_with_caps(
        bm,
        uv_layer,
        [front_in, front_out, back_out, back_in],
        smooth=False,
        cap_start_flat=True,
        cap_end_flat=True,
    )
    for f in faces:
        for lp in f.loops:
            p = lp.vert.co
            lp[uv_layer].uv = (0.5 + p.x / uv_scale, 0.5 + p.z / uv_scale)
    return faces


def add_crystal_spire(
    bm,
    uv_layer,
    base_xy,
    height,
    r_base,
    tilt_rad=0.0,
    azimuth_rad=0.0,
    sides=6,
    asymmetry=0.08,
    step_ledge=False,
    max_h_uv=1.75,
    clamp_ground_z0=True,
):
    """Creates a watertight flat-faceted hexagonal crystal spire with optional carved side ledge."""
    rot_z = Matrix.Rotation(azimuth_rad, 4, "Z")
    rot_tilt = Matrix.Rotation(tilt_rad, 4, "X")
    xform = Matrix.Translation((base_xy[0], base_xy[1], 0.0)) @ rot_z @ rot_tilt

    if step_ledge:
        levels = [
            (0.0, r_base * 1.00, 1.00),
            (height * 0.44, r_base * 0.94, 1.00),
            (height * 0.48, r_base * 0.80, 0.94),
            (height * 0.74, r_base * 0.74, 0.96),
            (height * 0.87, r_base * 0.44, 0.92),
        ]
    else:
        levels = [
            (0.0, r_base * 1.00, 1.00),
            (height * 0.70, r_base * 0.84, 1.00),
            (height * 0.86, r_base * 0.48, 0.96),
        ]

    rings = []
    u_list = []
    for idx_l, (lz, rad, ecc) in enumerate(levels):
        ring = []
        for s in range(sides):
            a = (s / float(sides)) * 2.0 * math.pi + 0.18
            # Asymmetric crystal facet bevels
            r_mod = rad * (1.0 + asymmetry * math.cos(2.0 * a + 0.4))
            # Carved notch on one facet for hero spire
            if step_ledge and idx_l >= 2 and s in (1, 2):
                r_mod *= 0.82
            px = math.cos(a) * r_mod
            py = math.sin(a) * r_mod * ecc
            p = xform @ Vector((px, py, lz))
            if clamp_ground_z0 and idx_l == 0:
                p.z = 0.0
            elif clamp_ground_z0 and p.z < 0.0:
                p.z = 0.0
            ring.append(p)
        rings.append(ring)
        u_list.append(min(0.94, lz / max(0.01, max_h_uv)))

    apex_local = Vector((r_base * 0.12, -r_base * 0.18, height))
    apex = xform @ apex_local
    faces = add_closed_loft_with_caps(
        bm,
        uv_layer,
        rings,
        smooth=False,
        cap_start_flat=True,
        cap_end_apex=apex,
        u_list=u_list,
    )
    # Reassign clean world-height cylindrical V = z / max_h_uv (preserve radial fan UV on horizontal flat base caps!)
    for f in faces:
        if len(f.verts) == 3 and (max(v.co.z for v in f.verts) - min(v.co.z for v in f.verts)) < 1e-4:
            continue
        for lp in f.loops:
            u_old, _ = lp[uv_layer].uv
            v_new = max(0.0, min(1.0, lp.vert.co.z / max(0.01, max_h_uv)))
            lp[uv_layer].uv = (u_old, v_new)
    return faces


# ==============================================================================
# 12 NEW SCULPTED AAA VFX MESH BUILDERS (Unity Y-up Native via bake_space_transform=True)
# ==============================================================================

# 1. vfx_rune_cast_circle_3d.fbx
def build_aaa_rune_cast_circle_3d(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    uv_r = 1.24

    # Outer chamfered arcane ring (32 segs)
    outer_prof = [(0.92, 0.01), (0.95, 0.088), (1.06, 0.088), (1.10, 0.01)]
    add_closed_torus_profile(
        bm, uv, 32, outer_prof, smooth=False, uv_mode="planar_circle", uv_radius_norm=uv_r, uv_plane="XY"
    )

    # Inner raised sanctuary ring (24 segs)
    inner_prof = [(0.55, 0.01), (0.57, 0.064), (0.63, 0.064), (0.65, 0.01)]
    add_closed_torus_profile(
        bm, uv, 24, inner_prof, smooth=False, uv_mode="planar_circle", uv_radius_norm=uv_r, uv_plane="XY"
    )

    # 8 radial rune-pylon chevrons bridging inner -> outer ring (every 45 deg)
    for i in range(8):
        ang = math.radians(i * 45.0)
        rot = Matrix.Rotation(ang, 4, "Z")
        r_steps = [
            (0.64, 0.044, 0.015, 0.058),
            (0.78, 0.056, 0.015, 0.076),
            (0.93, 0.040, 0.015, 0.060),
        ]
        rings = []
        for rr, hw, z0, z1 in r_steps:
            pts = [
                rot @ Vector((-hw, -rr, z0)),
                rot @ Vector((-hw * 0.45, -rr, z1)),
                rot @ Vector((hw * 0.45, -rr, z1)),
                rot @ Vector((hw, -rr, z0)),
            ]
            rings.append(pts)
        f_chev = add_closed_loft_with_caps(bm, uv, rings, smooth=False, cap_start_flat=True, cap_end_flat=True)
        _apply_planar_circle_uv(f_chev, uv, uv_r, plane="XY")

    # 4 cardinal astrolabe pointers (aligned to -Y forward = 0 deg, 90, 180, 270)
    for i in range(4):
        ang = math.radians(i * 90.0)
        rot = Matrix.Rotation(ang, 4, "Z")
        rings = [
            [
                rot @ Vector((-0.072, -1.04, 0.015)),
                rot @ Vector((0.0, -1.04, 0.110)),
                rot @ Vector((0.072, -1.04, 0.015)),
                rot @ Vector((0.0, -1.04, 0.010)),
            ],
            [
                rot @ Vector((-0.048, -1.12, 0.015)),
                rot @ Vector((0.0, -1.12, 0.092)),
                rot @ Vector((0.048, -1.12, 0.015)),
                rot @ Vector((0.0, -1.12, 0.010)),
            ],
        ]
        apex = rot @ Vector((0.0, -1.20, 0.035))
        f_ptr = add_closed_loft_with_caps(bm, uv, rings, smooth=False, cap_start_flat=True, cap_end_apex=apex)
        _apply_planar_circle_uv(f_ptr, uv, uv_r, plane="XY")

    # Recessed central mandala disc (24-tri fan at z=0.015, normal +Z)
    segs_c = 24
    vc = bm.verts.new(Vector((0.0, 0.0, 0.015)))
    rim = [
        bm.verts.new(Vector((math.cos(2.0 * math.pi * s / segs_c) * 0.56, math.sin(2.0 * math.pi * s / segs_c) * 0.56, 0.015)))
        for s in range(segs_c)
    ]
    disc_faces = []
    for s in range(segs_c):
        f = bm.faces.new((vc, rim[s], rim[(s + 1) % segs_c]))
        f.smooth = True
        disc_faces.append(f)
    bm.normal_update()
    for f in disc_faces:
        if f.normal.z < 0.0:
            bmesh.ops.reverse_faces(bm, faces=[f])
    _apply_planar_circle_uv(disc_faces, uv, uv_r, plane="XY")

    return finalize_and_export_aaa("vfx_rune_cast_circle_3d", bm, out_dir=out_dir)


# 2. vfx_alchemical_vial.fbx
def build_aaa_alchemical_vial(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # Sculpted fluted glass flask body (watertight lathe, centered z in [-0.43, +0.28])
    segs = 16
    lathe_profile = [
        (-0.43, 0.115, 0.00),
        (-0.39, 0.165, 0.02),
        (-0.31, 0.222, 0.045),
        (-0.19, 0.242, 0.050),
        (-0.06, 0.228, 0.045),
        (0.05, 0.185, 0.032),
        (0.12, 0.115, 0.012),
        (0.17, 0.080, 0.00),
        (0.22, 0.088, 0.00),
        (0.26, 0.122, 0.00),
        (0.285, 0.112, 0.00),
        (0.285, 0.072, 0.00),
    ]
    arc_dists = [0.0]
    for idx_p in range(1, len(lathe_profile)):
        dz = lathe_profile[idx_p][0] - lathe_profile[idx_p - 1][0]
        dr = lathe_profile[idx_p][1] - lathe_profile[idx_p - 1][1]
        arc_dists.append(arc_dists[-1] + math.hypot(dz, dr))
    total_arc = max(1e-6, arc_dists[-1])
    rings = []
    u_list = []
    for idx_p, (z, r, flute) in enumerate(lathe_profile):
        ring = []
        for s in range(segs):
            a = (s / float(segs)) * 2.0 * math.pi
            rm = r * (1.0 + flute * math.cos(8.0 * a))
            ring.append(Vector((math.cos(a) * rm, math.sin(a) * rm, z)))
        rings.append(ring)
        u_list.append(0.02 + 0.88 * (arc_dists[idx_p] / total_arc))
    f_body = add_closed_loft_with_caps(
        bm, uv, rings, smooth=True, cap_start_flat=True, cap_end_flat=True, u_list=u_list
    )
    # Keep flat bottom & rim bevel crisp
    for f in f_body:
        avg_z = sum(v.co.z for v in f.verts) / len(f.verts)
        if avg_z < -0.41 or avg_z > 0.255:
            f.smooth = False

    # Hexagonal beveled cork / alchemical crystal stopper (z=+0.275..+0.43)
    stopper_levels = [
        (0.275, 0.068),
        (0.320, 0.078),
        (0.365, 0.098),
        (0.402, 0.068),
    ]
    st_rings = []
    st_u = []
    for z, r in stopper_levels:
        st_rings.append(
            [Vector((math.cos(k * math.pi / 3.0) * r, math.sin(k * math.pi / 3.0) * r, z)) for k in range(6)]
        )
        st_u.append((z + 0.43) / 0.86)
    add_closed_loft_with_caps(
        bm,
        uv,
        st_rings,
        smooth=False,
        cap_start_flat=True,
        cap_end_apex=Vector((0.0, 0.0, 0.43)),
        u_list=st_u,
    )

    # 2 sculpted equatorial containment bands (16 segs)
    for bz, br, bh in ((-0.21, 0.254, 0.018), (0.03, 0.205, 0.016)):
        band_prof = [
            (br - 0.014, bz - bh),
            (br + 0.012, bz - bh * 0.65),
            (br + 0.012, bz + bh * 0.65),
            (br - 0.014, bz + bh),
        ]
        f_band = add_closed_torus_profile(bm, uv, 16, band_prof, smooth=False)
        for f in f_band:
            for lp in f.loops:
                u_old, _ = lp[uv].uv
                lp[uv].uv = (u_old, max(0.0, min(1.0, (lp.vert.co.z + 0.43) / 0.86)))

    # 3 vertical curved structural cage straps (120 deg apart)
    strap_contour = [
        (-0.34, 0.215),
        (-0.21, 0.258),
        (-0.07, 0.242),
        (0.04, 0.206),
        (0.14, 0.118),
        (0.19, 0.095),
    ]
    for k in range(3):
        ang = math.radians(k * 120.0 + 30.0)
        rot = Matrix.Rotation(ang, 4, "Z")
        s_rings = []
        s_u = []
        hw = 0.015
        ht = 0.014
        for z, r in strap_contour:
            pts = [
                rot @ Vector((r - ht, -hw, z)),
                rot @ Vector((r + ht, -hw * 0.8, z)),
                rot @ Vector((r + ht, hw * 0.8, z)),
                rot @ Vector((r - ht, hw, z)),
            ]
            s_rings.append(pts)
            s_u.append((z + 0.43) / 0.86)
        add_closed_loft_with_caps(bm, uv, s_rings, smooth=False, cap_start_flat=True, cap_end_flat=True, u_list=s_u)

    return finalize_and_export_aaa("vfx_alchemical_vial", bm, out_dir=out_dir)


# 3. vfx_meteor_rock_faceted.fbx
def build_aaa_meteor_rock_faceted(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # Sculpted faceted asteroid core (icosphere subdiv=3 -> 162 verts, 320 tris in Blender 4.0)
    ret = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=0.52)
    core_verts = ret["verts"]
    crater_a = Vector((0.68, -0.52, 0.51)).normalized()
    crater_b = Vector((-0.62, 0.35, -0.70)).normalized()

    for v in core_verts:
        d = v.co.normalized()
        dx, dy, dz = d.x, d.y, d.z
        # Deterministic volcanic ridge/cleavage displacement
        disp = (
            0.50
            + 0.088 * math.sin(3.1 * dx + 2.4 * dy) * math.cos(2.7 * dz)
            - 0.068 * abs(math.sin(4.7 * dy - 3.3 * dz))
            + 0.048 * math.cos(5.9 * dx + 4.1 * dz)
            + 0.032 * math.sin(7.3 * dz - 2.9 * dx)
        )
        # Concave impact craters with raised lip rims
        for c_dir in (crater_a, crater_b):
            dot = d.dot(c_dir)
            if dot > 0.82:
                u_c = (dot - 0.82) / 0.18
                disp -= 0.085 * (u_c ** 1.6)
            elif dot > 0.68:
                u_r = 1.0 - abs((dot - 0.75) / 0.07)
                disp += 0.034 * max(0.0, u_r)

        # Aerodynamic leading prow toward -Y (Unity +Z), craggier wake toward +Y
        y_scale = 1.16 if dy < 0.0 else 1.12
        v.co = Vector((dx * disp * 1.04, dy * disp * y_scale, dz * disp * 0.98))

    core_faces = list(bm.faces)
    _recalc_shell_outward(bm, core_faces)
    _set_faces_smooth(core_faces, False)
    _apply_seam_safe_spherical_uv(core_faces, uv)

    # 3 embedded angular ore/magma crystal shard protrusions breaking up any sphere silhouette
    shard_specs = [
        (Vector((0.36, 0.24, 0.24)), Vector((0.78, 0.45, 0.42)).normalized(), 0.28, 0.13),
        (Vector((-0.34, 0.28, 0.14)), Vector((-0.76, 0.56, 0.32)).normalized(), 0.30, 0.12),
        (Vector((0.06, 0.34, -0.30)), Vector((0.18, 0.68, -0.71)).normalized(), 0.27, 0.12),
    ]
    for origin, direction, length, rad in shard_specs:
        q = Vector((0.0, 0.0, 1.0)).rotation_difference(direction)
        m = Matrix.Translation(origin) @ q.to_matrix().to_4x4()
        rings = []
        for frac, rf in ((0.0, rad), (0.58, rad * 0.72)):
            ring = []
            for k in range(5):
                a = (k / 5.0) * 2.0 * math.pi
                rm = rf * (1.0 + 0.16 * math.cos(2.0 * a))
                ring.append(m @ Vector((math.cos(a) * rm, math.sin(a) * rm, length * frac)))
            rings.append(ring)
        apex = m @ Vector((0.0, 0.0, length))
        f_sh = add_closed_loft_with_caps(bm, uv, rings, smooth=False, cap_start_flat=True, cap_end_apex=apex)
        _apply_seam_safe_spherical_uv(f_sh, uv)

    return finalize_and_export_aaa("vfx_meteor_rock_faceted", bm, out_dir=out_dir)


# 4. vfx_crescent_wave_3d.fbx
def build_aaa_crescent_wave_3d(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # Volumetric 190-deg swept hydrodynamic crescent airfoil, belly & sharp edge at -Y (-> Unity +Z)
    segs = 28
    r_out_base = 1.25
    rings = []
    u_list = []
    for i in range(1, segs):
        t = i / float(segs)
        ang = math.radians(-95.0 + 190.0 * t)
        sa, ca = math.sin(ang), math.cos(ang)
        taper = math.sin(t * math.pi) ** 0.55
        r_out = r_out_base
        r_in = r_out - 0.66 * max(0.08, taper)
        r_m1 = r_in + (r_out - r_in) * 0.42
        r_m2 = r_in + (r_out - r_in) * 0.76
        z_wave = 0.075 * taper + 0.03 * math.sin((t - 0.5) * math.pi * 2.0)

        # 6-point watertight hydrodynamic airfoil cross-section
        prof = [
            (r_in, z_wave * 0.15),                     # 0: inner trailing edge
            (r_m1, z_wave + 0.145 * taper),            # 1: dorsal wave crest
            (r_m2, z_wave + 0.105 * taper),            # 2: upper bevel shoulder
            (r_out, z_wave + 0.015 * taper),           # 3: sharp outer cutting edge
            (r_m2, z_wave * 0.25 - 0.042 * taper),     # 4: lower leading bevel
            (r_m1, z_wave * 0.20 - 0.052 * taper),     # 5: lower belly keel
        ]
        rings.append([Vector((sa * pr, -ca * pr, pz)) for (pr, pz) in prof])
        u_list.append(t)

    ang0 = math.radians(-95.0)
    ang1 = math.radians(95.0)
    apex0 = Vector((math.sin(ang0) * (r_out_base - 0.04), -math.cos(ang0) * (r_out_base - 0.04), 0.0))
    apex1 = Vector((math.sin(ang1) * (r_out_base - 0.04), -math.cos(ang1) * (r_out_base - 0.04), 0.0))
    add_closed_loft_with_caps(
        bm,
        uv,
        rings,
        smooth=True,
        cap_start_apex=apex0,
        cap_end_apex=apex1,
        u_list=u_list,
        v_mode="ring_u",
    )

    # Nested secondary trailing wake ridge (134-deg thin sculpted crest fin)
    w_segs = 18
    w_rings = []
    w_u = []
    for i in range(1, w_segs):
        t = i / float(w_segs)
        ang = math.radians(-67.0 + 134.0 * t)
        sa, ca = math.sin(ang), math.cos(ang)
        taper = math.sin(t * math.pi) ** 0.65
        ro = 0.74
        ri = ro - 0.24 * max(0.10, taper)
        rm = 0.5 * (ri + ro)
        prof = [
            (ri, 0.03),
            (rm, 0.05 + 0.095 * taper),
            (ro, 0.04 + 0.03 * taper),
            (rm, 0.015),
        ]
        w_rings.append([Vector((sa * pr, -ca * pr, pz)) for (pr, pz) in prof])
        w_u.append(t)

    wa0 = math.radians(-67.0)
    wa1 = math.radians(67.0)
    add_closed_loft_with_caps(
        bm,
        uv,
        w_rings,
        smooth=True,
        cap_start_apex=Vector((math.sin(wa0) * 0.72, -math.cos(wa0) * 0.72, 0.03)),
        cap_end_apex=Vector((math.sin(wa1) * 0.72, -math.cos(wa1) * 0.72, 0.03)),
        u_list=w_u,
        v_mode="ring_u",
    )

    return finalize_and_export_aaa("vfx_crescent_wave_3d", bm, out_dir=out_dir)


# 5. vfx_hex_barrier_panel.fbx
def build_aaa_hex_barrier_panel(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # Upright curved shield in Blender XZ (-> Unity XY), convex outer face pointing -Y (-> Unity +Z)
    r_cyl = 1.28
    r_hex = 0.222
    r_inset = 0.174
    half_thick = 0.030
    uv_scale = 1.62
    pitch = r_hex * 1.84  # clean energy channel gap between adjacent hexes

    centers = [(0.0, 0.0)]
    for k in range(6):
        a = math.radians(k * 60.0)
        centers.append((math.cos(a) * pitch, math.sin(a) * pitch))

    for cx, cz in centers:
        add_beveled_hex_plate(bm, uv, cx, cz, r_hex, r_inset, half_thick, r_cyl, uv_scale=uv_scale)

    # Sculpted curved hexagonal outer perimeter frame uniting the 7 hex plates
    def proj(x, z, y_off):
        ang = x / r_cyl
        return Vector((math.sin(ang) * (r_cyl - y_off), r_cyl - math.cos(ang) * (r_cyl - y_off), z))

    frame_r_in = 0.605
    frame_r_out = 0.668
    frame_rings = []
    for k in range(12):
        a = math.radians(k * 30.0)
        # Slightly hexagonal contour modulation aligned to 6 pointy-top outer cells
        hex_mod = 1.0 + 0.045 * math.cos(6.0 * a)
        ri = frame_r_in * hex_mod
        ro = frame_r_out * hex_mod
        cx_i, cz_i = math.cos(a) * ri, math.sin(a) * ri * 0.94
        cx_o, cz_o = math.cos(a) * ro, math.sin(a) * ro * 0.94
        frame_rings.append(
            [
                proj(cx_i, cz_i, 0.034),
                proj(cx_o, cz_o, 0.024),
                proj(cx_o, cz_o, -0.030),
                proj(cx_i, cz_i, -0.036),
            ]
        )

    f_frame = []
    for k in range(12):
        nk = (k + 1) % 12
        for j in range(4):
            nj = (j + 1) % 4
            v0 = bm.verts.new(frame_rings[k][j])
            v1 = bm.verts.new(frame_rings[nk][j])
            v2 = bm.verts.new(frame_rings[nk][nj])
            v3 = bm.verts.new(frame_rings[k][nj])
            f = bm.faces.new((v0, v1, v2, v3))
            f_frame.append(f)
    bmesh.ops.remove_doubles(bm, verts=list(dict.fromkeys(v for f in f_frame for v in f.verts)), dist=1e-5)
    f_frame = [f for f in f_frame if f.is_valid]
    _recalc_shell_outward(bm, f_frame)
    _set_faces_smooth(f_frame, False)
    for f in f_frame:
        for lp in f.loops:
            p = lp.vert.co
            lp[uv].uv = (0.5 + p.x / uv_scale, 0.5 + p.z / uv_scale)

    # 4 angular beveled diagonal corner emitter prongs
    for deg in (42.0, 138.0, 222.0, 318.0):
        a = math.radians(deg)
        ca, sa = math.cos(a), math.sin(a)
        tx, tz = -sa, ca
        p_rings = []
        for r_pos, hw, ht in ((0.625, 0.054, 0.040), (0.705, 0.035, 0.030)):
            bx, bz = ca * r_pos, sa * r_pos * 0.94
            p_rings.append(
                [
                    proj(bx - tx * hw, bz - tz * hw, ht),
                    proj(bx + tx * hw, bz + tz * hw, ht),
                    proj(bx + tx * hw, bz + tz * hw, -ht),
                    proj(bx - tx * hw, bz - tz * hw, -ht),
                ]
            )
        apex = proj(ca * 0.76, sa * 0.76 * 0.94, 0.008)
        f_pr = add_closed_loft_with_caps(bm, uv, p_rings, smooth=False, cap_start_flat=True, cap_end_apex=apex)
        for f in f_pr:
            for lp in f.loops:
                p = lp.vert.co
                lp[uv].uv = (0.5 + p.x / uv_scale, 0.5 + p.z / uv_scale)

    # Recenter Y slightly around 0 so panel pivots cleanly at geometric center
    bm.verts.ensure_lookup_table()
    ys = [v.co.y for v in bm.verts]
    y_mid = 0.5 * (min(ys) + max(ys))
    for v in bm.verts:
        v.co.y -= y_mid

    return finalize_and_export_aaa("vfx_hex_barrier_panel", bm, out_dir=out_dir)


# 6. vfx_crystal_pillar_cluster.fbx
def build_aaa_crystal_pillar_cluster(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # Central hero asymmetric hexagonal spire with carved side-ledge (H=1.75m, base Z=0)
    add_crystal_spire(
        bm,
        uv,
        base_xy=(0.0, 0.0),
        height=1.75,
        r_base=0.225,
        tilt_rad=math.radians(5.0),
        azimuth_rad=math.radians(0.0),
        sides=6,
        asymmetry=0.11,
        step_ledge=True,
        max_h_uv=1.75,
    )

    # 4 canted outward satellite spires
    sat_specs = [
        (25.0, 0.25, 1.24, 0.145, 17.0),
        (115.0, 0.28, 1.04, 0.132, 22.0),
        (210.0, 0.26, 0.90, 0.125, 20.0),
        (305.0, 0.24, 0.78, 0.118, 25.0),
    ]
    for az_deg, r_off, h, rb, tilt_deg in sat_specs:
        az = math.radians(az_deg)
        bx, by = math.cos(az) * r_off, math.sin(az) * r_off
        # Tilt outward away from center: X-rotation tilts +Z toward -Y, so align azimuth +90 deg
        add_crystal_spire(
            bm,
            uv,
            base_xy=(bx, by),
            height=h,
            r_base=rb,
            tilt_rad=math.radians(tilt_deg),
            azimuth_rad=az + math.pi * 0.5,
            sides=6,
            asymmetry=0.09,
            step_ledge=False,
            max_h_uv=1.75,
        )

    # 3 basal spiky crystal shards anchoring silhouette cleanly at Z=0
    basal_specs = [
        (70.0, 0.31, 0.52, 0.092, 34.0),
        (168.0, 0.33, 0.44, 0.088, 38.0),
        (262.0, 0.30, 0.39, 0.084, 36.0),
    ]
    for az_deg, r_off, h, rb, tilt_deg in basal_specs:
        az = math.radians(az_deg)
        bx, by = math.cos(az) * r_off, math.sin(az) * r_off
        add_crystal_spire(
            bm,
            uv,
            base_xy=(bx, by),
            height=h,
            r_base=rb,
            tilt_rad=math.radians(tilt_deg),
            azimuth_rad=az + math.pi * 0.5,
            sides=5,
            asymmetry=0.08,
            step_ledge=False,
            max_h_uv=1.75,
        )

    return finalize_and_export_aaa("vfx_crystal_pillar_cluster", bm, out_dir=out_dir)


# 7. vfx_void_singularity_orb.fbx
def build_aaa_void_singularity_orb(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # 1) Watertight Event Horizon core sphere (r=0.44, 20 lon x 11 lat, clean apex poles, 100% outward)
    lon_segs = 20
    lat_segs = 10
    r_core = 0.44
    sp_rings = []
    sp_u = []
    for lat in range(1, lat_segs):
        frac = lat / float(lat_segs)
        phi = -math.pi * 0.5 + frac * math.pi
        rr = math.cos(phi) * r_core
        zz = math.sin(phi) * r_core
        sp_rings.append(
            [Vector((math.cos(2.0 * math.pi * s / lon_segs) * rr, math.sin(2.0 * math.pi * s / lon_segs) * rr, zz)) for s in range(lon_segs)]
        )
        sp_u.append(frac)
    add_closed_loft_with_caps(
        bm,
        uv,
        sp_rings,
        smooth=True,
        cap_start_apex=Vector((0.0, 0.0, -r_core)),
        cap_end_apex=Vector((0.0, 0.0, r_core)),
        u_list=sp_u,
    )

    # 2) Tilted gravitational-lensing warped beveled accretion disk (r=0.58..1.00, planar circular UV dist <= 0.985)
    acc_prof = [
        (0.58, 0.000),
        (0.66, 0.022),
        (0.84, 0.014),
        (1.00, 0.000),
        (0.84, -0.014),
        (0.66, -0.022),
    ]
    acc_xform = Matrix.Rotation(math.radians(12.0), 4, "X")
    f_acc = add_closed_torus_profile(
        bm,
        uv,
        32,
        acc_prof,
        transform=acc_xform,
        smooth=True,
        uv_mode="strip",
        z_wave_amp=0.072,
        z_wave_freq=2.0,
    )
    # Planar circular UV in disk's own un-tilted plane so dist <= 0.98
    inv_acc = acc_xform.inverted()
    for f in f_acc:
        for lp in f.loops:
            p_loc = inv_acc @ lp.vert.co
            lp[uv].uv = (0.5 + p_loc.x / (2.0 * 1.04), 0.5 - p_loc.y / (2.0 * 1.04))

    # 3) 2 inclined relativistic photon-stream gyro-arcs (+/-56 deg)
    gyro_prof = [(0.555, 0.0), (0.582, 0.026), (0.608, 0.0), (0.582, -0.026)]
    for tilt_deg, yaw_deg in ((56.0, 18.0), (-56.0, -24.0)):
        xf = Matrix.Rotation(math.radians(yaw_deg), 4, "Z") @ Matrix.Rotation(math.radians(tilt_deg), 4, "X")
        add_closed_torus_profile(bm, uv, 24, gyro_prof, transform=xf, smooth=True, uv_mode="strip", u_repeat=1.0)

    return finalize_and_export_aaa("vfx_void_singularity_orb", bm, out_dir=out_dir)


# 8. vfx_spectral_wing_pair.fbx
def build_aaa_spectral_wing_pair(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    def spar_point(side, t):
        # Smooth angelic pinion arch anchored right at dorsal clasp: span ~2.92m x height ~1.40m
        x = (0.06 + 0.90 * t) * side
        y = 0.02 + 0.42 * (t ** 1.35)
        z = 0.08 + 1.04 * math.sin(t * math.pi * 0.78) - 0.12 * (t ** 2)
        return Vector((x, y, z))

    for side in (-1.0, 1.0):
        # Swept beveled pinion spar (9 segs)
        s_segs = 9
        s_rings = []
        s_u = []
        for i in range(s_segs):
            t = i / float(s_segs)
            c = spar_point(side, t)
            c_next = spar_point(side, min(1.0, t + 0.05))
            tang = (c_next - c).normalized()
            up_ref = Vector((0.0, 0.0, 1.0))
            n1 = tang.cross(up_ref)
            if n1.length < 1e-4:
                n1 = Vector((0.0, 1.0, 0.0))
            else:
                n1.normalize()
            n2 = n1.cross(tang).normalized()
            r1 = 0.046 * (1.0 - 0.58 * t)
            r2 = 0.060 * (1.0 - 0.58 * t)
            s_rings.append([c + n1 * r1, c + n2 * r2, c - n1 * r1, c - n2 * r2])
            s_u.append(t)
        tip = spar_point(side, 1.0) + Vector((0.06 * side, 0.05, -0.02))
        add_closed_loft_with_caps(
            bm, uv, s_rings, smooth=True, cap_start_flat=True, cap_end_apex=tip, u_list=s_u, v_mode="ring_u"
        )

        # 8 primary sculpted 3D diamond-section curved feather-blades per wing (lush overlapping plumage)
        primary_specs = [
            # (t_on_spar, length, width, fan_out_x, fan_down_z, sweep_back_y)
            (0.14, 0.46, 0.088, 0.08, -0.68, 0.10),
            (0.25, 0.60, 0.098, 0.18, -0.78, 0.13),
            (0.37, 0.74, 0.108, 0.28, -0.84, 0.16),
            (0.49, 0.86, 0.114, 0.40, -0.84, 0.20),
            (0.61, 0.94, 0.118, 0.52, -0.78, 0.23),
            (0.73, 0.92, 0.112, 0.65, -0.64, 0.26),
            (0.85, 0.82, 0.102, 0.78, -0.46, 0.29),
            (0.96, 0.68, 0.088, 0.88, -0.24, 0.31),
        ]
        # 4 secondary upper covert plumes layering over the pinion shoulder for AAA volume
        covert_specs = [
            (0.22, 0.34, 0.072, 0.22, -0.52, 0.04),
            (0.40, 0.44, 0.078, 0.38, -0.58, 0.07),
            (0.58, 0.50, 0.080, 0.54, -0.52, 0.10),
            (0.76, 0.46, 0.072, 0.72, -0.36, 0.14),
        ]
        for layer_idx, spec_list in enumerate((primary_specs, covert_specs)):
            y_layer_off = -0.028 if layer_idx == 1 else 0.0
            for t_s, flen, fw, dx, dz, dy in spec_list:
                base = spar_point(side, t_s) + Vector((0.0, y_layer_off, 0.0))
                dir_v = Vector((dx * side, dy, dz)).normalized()
                fwd_n = Vector((0.0, 1.0, 0.0))
                lat = dir_v.cross(fwd_n)
                if lat.length < 1e-4:
                    lat = Vector((1.0, 0.0, 0.0))
                else:
                    lat.normalize()
                thick_n = lat.cross(dir_v).normalized()

                f_rings = []
                f_u = []
                for seg_f in (0.0, 0.32, 0.68):
                    curl = (seg_f ** 2) * 0.10
                    pos = base + dir_v * (flen * seg_f) + Vector((0.03 * side * seg_f, curl, -0.04 * curl))
                    w_cur = fw * (0.48 + 0.52 * math.sin(seg_f * math.pi * 0.88 + 0.20))
                    th_cur = 0.017 * (1.0 - 0.52 * seg_f)
                    f_rings.append(
                        [
                            pos - lat * w_cur,
                            pos + thick_n * th_cur,
                            pos + lat * w_cur,
                            pos - thick_n * th_cur,
                        ]
                    )
                    f_u.append(seg_f)
                f_tip = base + dir_v * flen + Vector((0.035 * side, 0.13, -0.015))
                add_closed_loft_with_caps(
                    bm, uv, f_rings, smooth=False, cap_start_flat=True, cap_end_apex=f_tip, u_list=f_u, v_mode="ring_u"
                )

    # Central faceted dorsal crest clasp jewel uniting both pinion roots seamlessly at (0, 0.02, 0.08)
    clasp_rings = [
        [Vector((-0.11, 0.02, 0.04)), Vector((0.0, -0.042, 0.04)), Vector((0.11, 0.02, 0.04)), Vector((0.0, 0.095, 0.04))],
        [Vector((-0.14, 0.02, 0.12)), Vector((0.0, -0.052, 0.12)), Vector((0.14, 0.02, 0.12)), Vector((0.0, 0.105, 0.12))],
    ]
    add_closed_loft_with_caps(
        bm,
        uv,
        clasp_rings,
        smooth=False,
        cap_start_apex=Vector((0.0, 0.02, -0.10)),
        cap_end_apex=Vector((0.0, 0.02, 0.30)),
    )

    return finalize_and_export_aaa("vfx_spectral_wing_pair", bm, out_dir=out_dir)


# 9. vfx_chain_lightning_ribbon.fbx
def build_aaa_chain_lightning_ribbon(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    def add_crossed_lightning_path(knots, widths):
        """Builds 2 orthogonal crossed 3-vert-wide ribbons along knots with exact FractalLightningArc UVs:
        U = clamp(-y, 0..1), V = 0.0 / 0.5 (incandescent center spine) / 1.0."""
        for plane in ("H", "V"):
            rings = []
            us = []
            n = len(knots)
            for idx, (pt, w) in enumerate(zip(knots, widths)):
                if idx < n - 1:
                    tang = (knots[idx + 1] - pt).normalized()
                else:
                    tang = (pt - knots[idx - 1]).normalized()
                ref = Vector((0.0, 0.0, 1.0)) if plane == "H" else Vector((1.0, 0.0, 0.0))
                side = tang.cross(ref)
                if side.length < 1e-4:
                    side = Vector((1.0, 0.0, 0.0)) if plane == "H" else Vector((0.0, 0.0, 1.0))
                else:
                    side.normalize()
                rings.append([pt - side * w, pt.copy(), pt + side * w])
                us.append(max(0.0, min(1.0, -pt.y)))
            # Clamp end UVs strictly to [0, 1] and keep all points inside y in [-1.0, 0.0]
            for r in rings:
                for p in r:
                    p.y = max(-1.0, min(0.0, p.y))
            add_ribbon_strip(bm, uv, rings, us)

    # Primary 15-knot razor-sharp jagged lightning trunk from (0,0,0) -> (0,-1.0,0) (EXACT 1.000m along Unity +Z!)
    trunk_knots = [
        Vector((0.000, 0.000, 0.000)),
        Vector((0.056, -0.072, 0.024)),
        Vector((-0.072, -0.145, -0.030)),
        Vector((0.066, -0.220, 0.038)),
        Vector((-0.044, -0.292, 0.014)),
        Vector((0.092, -0.365, -0.042)),
        Vector((-0.084, -0.438, 0.032)),
        Vector((0.098, -0.512, -0.048)),
        Vector((-0.082, -0.585, 0.040)),
        Vector((0.062, -0.660, -0.026)),
        Vector((-0.076, -0.732, 0.034)),
        Vector((0.068, -0.805, -0.030)),
        Vector((-0.052, -0.878, 0.024)),
        Vector((0.036, -0.945, -0.014)),
        Vector((0.000, -1.000, 0.000)),
    ]
    trunk_widths = []
    for i in range(len(trunk_knots)):
        t = i / float(len(trunk_knots) - 1)
        env = 0.45 + 0.55 * (math.sin(t * math.pi) ** 0.35)
        trunk_widths.append(0.038 * env)
    add_crossed_lightning_path(trunk_knots, trunk_widths)

    # Forked secondary branch A splitting from knot 3 (t~0.22)
    branch_a = [
        trunk_knots[3].copy(),
        Vector((0.148, -0.312, 0.068)),
        Vector((0.118, -0.418, 0.038)),
        Vector((0.198, -0.530, 0.084)),
        Vector((0.172, -0.635, 0.062)),
    ]
    add_crossed_lightning_path(branch_a, [0.028, 0.023, 0.018, 0.012, 0.006])

    # Forked secondary branch B splitting from knot 8 (t~0.58)
    branch_b = [
        trunk_knots[8].copy(),
        Vector((-0.158, -0.678, -0.006)),
        Vector((-0.124, -0.772, -0.046)),
        Vector((-0.194, -0.868, -0.022)),
        Vector((-0.168, -0.955, -0.058)),
    ]
    add_crossed_lightning_path(branch_b, [0.026, 0.021, 0.016, 0.011, 0.006])

    # Forked tertiary arclet C splitting from knot 5 (t~0.36)
    branch_c = [
        trunk_knots[5].copy(),
        Vector((0.156, -0.442, -0.074)),
        Vector((0.124, -0.525, -0.048)),
        Vector((0.180, -0.618, -0.086)),
    ]
    add_crossed_lightning_path(branch_c, [0.024, 0.018, 0.013, 0.006])

    for f in bm.faces:
        f.smooth = True

    return finalize_and_export_aaa("vfx_chain_lightning_ribbon", bm, out_dir=out_dir)


# 10. vfx_petal_lotus_bloom.fbx
def build_aaa_petal_lotus_bloom(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    def add_lotus_petal(az_rad, r_start, z_start, r_end, z_end, max_w, cup_depth, arch_lift, thick):
        rot = Matrix.Rotation(az_rad, 4, "Z")
        # 4 longitudinal stations along radial +X before Z-rotation, capped to pointed tip
        stations = [
            (0.00, 0.36, 0.00),
            (0.32, 0.92, 0.65),
            (0.66, 1.00, 1.00),
            (0.86, 0.56, 0.72),
        ]
        rings = []
        u_list = []
        for s, w_f, cup_f in stations:
            rr = r_start + (r_end - r_start) * s
            # Curved cup trajectory with subtle upturned lotus tip curl
            zz = z_start + (z_end - z_start) * (s ** 1.15) - arch_lift * math.sin(s * math.pi)
            hw = max_w * w_f
            cd = cup_depth * cup_f
            th = thick * (1.0 - 0.55 * s)
            # 4-pt cupped almond cross-section (left edge cupped up, dorsal spine bottom, right edge cupped up, inner upper belly)
            pts = [
                rot @ Vector((rr, -hw, zz + cd)),
                rot @ Vector((rr, 0.0, zz + th * 0.65)),
                rot @ Vector((rr, hw, zz + cd)),
                rot @ Vector((rr, 0.0, zz - th)),
            ]
            rings.append(pts)
            u_list.append(s)
        tip = rot @ Vector((r_end, 0.0, z_end + 0.045))
        f_p = add_closed_loft_with_caps(
            bm, uv, rings, smooth=True, cap_start_flat=True, cap_end_apex=tip, u_list=u_list
        )
        # Ensure U = 0..1 across width, V = 0..1 calyx->tip
        return f_p

    # Outer tier: 8 wide cupped petals (r=0.22..1.04, z=0.04..0.32)
    for k in range(8):
        add_lotus_petal(
            math.radians(k * 45.0),
            r_start=0.22,
            z_start=0.04,
            r_end=1.04,
            z_end=0.31,
            max_w=0.25,
            cup_depth=0.068,
            arch_lift=0.055,
            thick=0.022,
        )

    # Middle tier: 8 ascending petals offset 22.5 deg (r=0.18..0.76, z=0.08..0.55)
    for k in range(8):
        add_lotus_petal(
            math.radians(k * 45.0 + 22.5),
            r_start=0.18,
            z_start=0.08,
            r_end=0.76,
            z_end=0.55,
            max_w=0.20,
            cup_depth=0.058,
            arch_lift=0.040,
            thick=0.020,
        )

    # Inner chalice tier: 6 steep upright petals (r=0.13..0.42, z=0.11..0.72)
    for k in range(6):
        add_lotus_petal(
            math.radians(k * 60.0 + 10.0),
            r_start=0.13,
            z_start=0.11,
            r_end=0.42,
            z_end=0.72,
            max_w=0.145,
            cup_depth=0.044,
            arch_lift=0.020,
            thick=0.018,
        )

    # Faceted octagonal seed-core jewel at center (z=0.06..0.25)
    core_rings = [
        [Vector((math.cos(k * math.pi / 4.0) * 0.21, math.sin(k * math.pi / 4.0) * 0.21, 0.06)) for k in range(8)],
        [Vector((math.cos(k * math.pi / 4.0) * 0.19, math.sin(k * math.pi / 4.0) * 0.19, 0.17)) for k in range(8)],
        [Vector((math.cos(k * math.pi / 4.0) * 0.11, math.sin(k * math.pi / 4.0) * 0.11, 0.23)) for k in range(8)],
    ]
    add_closed_loft_with_caps(
        bm, uv, core_rings, smooth=False, cap_start_flat=True, cap_end_apex=Vector((0.0, 0.0, 0.26))
    )

    # Chamfered 16-seg calyx foot ring sitting flush at Z=0.0
    calyx_prof = [(0.16, 0.00), (0.28, 0.00), (0.29, 0.035), (0.24, 0.065), (0.16, 0.065)]
    add_closed_torus_profile(bm, uv, 16, calyx_prof, smooth=False)

    return finalize_and_export_aaa("vfx_petal_lotus_bloom", bm, out_dir=out_dir)


# 11. vfx_wormhole_portal_ring.fbx
def build_aaa_wormhole_portal_ring(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # UPRIGHT VERTICAL PORTAL in Blender XZ (-> Unity XY), centered at (0,0,0), aperture normal -Y (-> Unity +Z)
    # Rotate XY torus by +90 deg around X -> ring lies in XZ, original +Z thickness lies along -Y/+Y!
    upright_xf = Matrix.Rotation(math.radians(90.0), 4, "X")
    uv_r = 1.18

    # 1) Outer chamfered octagonal stargate torus (24 segs, R ~ 1.00m)
    gate_prof = [
        (0.91, -0.055),
        (0.95, -0.115),
        (1.04, -0.115),
        (1.09, -0.055),
        (1.09, 0.055),
        (1.04, 0.115),
        (0.95, 0.115),
        (0.91, 0.055),
    ]
    add_closed_torus_profile(
        bm,
        uv,
        24,
        gate_prof,
        transform=upright_xf,
        smooth=False,
        uv_mode="planar_circle",
        uv_radius_norm=uv_r,
        uv_plane="XZ",
    )

    # 2) 6 sculpted stargate chevron clamp-nodes (every 60 deg around XZ portal ring)
    for k in range(6):
        ang = math.radians(k * 60.0 + 30.0)
        rot_y = Matrix.Rotation(ang, 4, "Y")
        # Local chevron extends radially along +X in XZ plane, depth along Y
        c_rings = [
            [
                rot_y @ Vector((0.92, -0.15, -0.095)),
                rot_y @ Vector((0.92, 0.15, -0.095)),
                rot_y @ Vector((0.92, 0.15, 0.095)),
                rot_y @ Vector((0.92, -0.15, 0.095)),
            ],
            [
                rot_y @ Vector((1.07, -0.18, -0.072)),
                rot_y @ Vector((1.07, 0.18, -0.072)),
                rot_y @ Vector((1.07, 0.18, 0.072)),
                rot_y @ Vector((1.07, -0.18, 0.072)),
            ],
            [
                rot_y @ Vector((1.14, -0.09, -0.038)),
                rot_y @ Vector((1.14, 0.09, -0.038)),
                rot_y @ Vector((1.14, 0.09, 0.038)),
                rot_y @ Vector((1.14, -0.09, 0.038)),
            ],
        ]
        f_ch = add_closed_loft_with_caps(bm, uv, c_rings, smooth=False, cap_start_flat=True, cap_end_flat=True)
        _apply_planar_circle_uv(f_ch, uv, uv_r, plane="XZ")

    # 3) Inner hyperbolic throat collar (smooth flared relativistic lip inside gate)
    throat_prof = [
        (0.89, -0.155),
        (0.83, -0.065),
        (0.80, 0.000),
        (0.83, 0.065),
        (0.89, 0.155),
        (0.92, 0.130),
        (0.86, 0.000),
        (0.92, -0.130),
    ]
    add_closed_torus_profile(
        bm,
        uv,
        24,
        throat_prof,
        transform=upright_xf,
        smooth=True,
        uv_mode="planar_circle",
        uv_radius_norm=uv_r,
        uv_plane="XZ",
    )

    # 4) Recessed central gravitational-lensing aperture disc (24-tri fan at y=0, r=0.83, normal -Y -> Unity +Z)
    segs_a = 24
    vc = bm.verts.new(Vector((0.0, 0.0, 0.0)))
    rim = [
        bm.verts.new(Vector((math.cos(2.0 * math.pi * s / segs_a) * 0.83, 0.0, math.sin(2.0 * math.pi * s / segs_a) * 0.83)))
        for s in range(segs_a)
    ]
    ap_faces = []
    for s in range(segs_a):
        f = bm.faces.new((vc, rim[s], rim[(s + 1) % segs_a]))
        f.smooth = True
        ap_faces.append(f)
    bm.normal_update()
    for f in ap_faces:
        if f.normal.y > 0.0:  # ensure front faces -Y_bl -> +Z_unity!
            bmesh.ops.reverse_faces(bm, faces=[f])
    _apply_planar_circle_uv(ap_faces, uv, uv_r, plane="XZ")

    return finalize_and_export_aaa("vfx_wormhole_portal_ring", bm, out_dir=out_dir)


# 12. vfx_refractive_prism_monolith.fbx
def build_aaa_refractive_prism_monolith(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")

    # 1) Double-terminated 12-facet chamfered hexagonal optical crystal obelisk (z in [-0.78, +0.78])
    # 12 angles: alternating wide hex facets (44 deg) and crisp optical bevel chamfers (16 deg)
    chamfer_angles = []
    for k in range(6):
        base = k * 60.0
        chamfer_angles.append(math.radians(base - 8.0))
        chamfer_angles.append(math.radians(base + 8.0))

    prism_levels = [
        (-0.50, 0.205),
        (-0.34, 0.340),
        (0.00, 0.295),  # subtle hourglass optical waist
        (0.34, 0.340),
        (0.50, 0.205),
    ]
    p_rings = []
    p_u = []
    for z, rad in prism_levels:
        p_rings.append([Vector((math.cos(a) * rad, math.sin(a) * rad, z)) for a in chamfer_angles])
        p_u.append((z + 0.78) / 1.56)

    f_monolith = add_closed_loft_with_caps(
        bm,
        uv,
        p_rings,
        smooth=False,
        cap_start_apex=Vector((0.0, 0.0, -0.78)),
        cap_end_apex=Vector((0.0, 0.0, 0.78)),
        u_list=p_u,
    )
    for f in f_monolith:
        for lp in f.loops:
            u_old, _ = lp[uv].uv
            lp[uv].uv = (u_old, max(0.0, min(1.0, (lp.vert.co.z + 0.78) / 1.56)))

    # 2) 2 floating tilted hexagonal optical gyro-collar frames (+/-14 deg)
    collar_prof = [
        (0.415, -0.020),
        (0.450, -0.028),
        (0.485, 0.000),
        (0.450, 0.028),
        (0.415, 0.020),
    ]
    for z_off, tilt_deg, yaw_deg in ((0.25, 14.0, 0.0), (-0.25, -14.0, 30.0)):
        xf = (
            Matrix.Translation((0.0, 0.0, z_off))
            @ Matrix.Rotation(math.radians(yaw_deg), 4, "Z")
            @ Matrix.Rotation(math.radians(tilt_deg), 4, "X")
        )
        add_closed_torus_profile(bm, uv, 6, collar_prof, transform=xf, smooth=False, uv_mode="strip", u_repeat=1.0)

    return finalize_and_export_aaa("vfx_refractive_prism_monolith", bm, out_dir=out_dir)


# ==============================================================================
# LEGACY 10 VFX MESH BUILDERS (Preserved behind --include-legacy ONLY!)
# ==============================================================================
def build_slash_arc(arc_deg=210.0, r_inner=0.55, r_outer=1.35, segs=28, tilt_y=0.14, out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rings = []
    us = []
    start_rad = math.radians(-arc_deg * 0.5)
    end_rad = math.radians(arc_deg * 0.5)
    for i in range(segs + 1):
        t = i / float(segs)
        ang = start_rad + (end_rad - start_rad) * t
        taper = math.sin(t * math.pi) ** 0.45
        ri = r_outer - (r_outer - r_inner) * max(0.18, taper)
        y_off = math.sin((t - 0.5) * math.pi) * tilt_y
        p_in = Vector((math.sin(ang) * ri, math.cos(ang) * ri, y_off * 0.4))
        p_mid = Vector((math.sin(ang) * ((ri + r_outer) * 0.5), math.cos(ang) * ((ri + r_outer) * 0.5), y_off + 0.04 * taper))
        p_out = Vector((math.sin(ang) * r_outer, math.cos(ang) * r_outer, y_off))
        rings.append([p_in, p_mid, p_out])
        us.append(t)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_slash_arc", bm, out_dir=out_dir)


def build_slash_double_cross(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    for tilt in (32.0, -32.0):
        tr = math.radians(tilt)
        ct, st = math.cos(tr), math.sin(tr)
        rings = []
        us = []
        segs = 22
        for i in range(segs + 1):
            t = i / float(segs)
            ang = math.radians(-95.0 + 190.0 * t)
            taper = math.sin(t * math.pi) ** 0.5
            r_out = 1.30
            r_in = 1.30 - 0.62 * max(0.15, taper)
            ring = []
            for rad in (r_in, (r_in + r_out) * 0.5, r_out):
                x = math.sin(ang) * rad
                y = math.cos(ang) * rad
                z = 0.0
                rx = x * ct - z * st
                rz = x * st + z * ct
                ring.append(Vector((rx, y, rz)))
            rings.append(ring)
            us.append(t)
        add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_slash_double_cross", bm, out_dir=out_dir)


def build_ribbon_spiral(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 40
    height = 2.6
    turns = 1.75
    for strand in range(2):
        phase = strand * math.pi
        rings = []
        us = []
        for i in range(segs + 1):
            t = i / float(segs)
            ang = phase + t * turns * 2.0 * math.pi
            rad = 0.95 * (1.0 - 0.25 * t)
            z = t * height
            w = 0.24 * math.sin(t * math.pi) ** 0.35
            cx = math.cos(ang) * rad
            cy = math.sin(ang) * rad
            rings.append(
                [
                    Vector((cx, cy, z - w)),
                    Vector((cx * 1.06, cy * 1.06, z)),
                    Vector((cx, cy, z + w)),
                ]
            )
            us.append(t * 2.0)
        add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_ribbon_spiral", bm, out_dir=out_dir)


def build_beam_tube(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 12
    length = 1.0
    r = 0.22
    rings = []
    us = []
    for k in range(5):
        t = k / 4.0
        y = t * length
        ring = []
        for s in range(segs + 1):
            a = (s / float(segs)) * 2.0 * math.pi
            ring.append(Vector((math.cos(a) * r, y, math.sin(a) * r)))
        rings.append(ring)
        us.append(t)
    add_ribbon_strip(bm, uv, rings, us)
    for ang_deg in (0.0, 90.0):
        a = math.radians(ang_deg)
        dx, dz = math.cos(a) * (r * 1.45), math.sin(a) * (r * 1.45)
        r_cross = [
            [Vector((-dx, 0.0, -dz)), Vector((dx, 0.0, dz))],
            [Vector((-dx, length, -dz)), Vector((dx, length, dz))],
        ]
        add_ribbon_strip(bm, uv, r_cross, [0.0, 1.0])
    finalize_and_export("vfx_beam_tube", bm, out_dir=out_dir)


def build_vortex_funnel(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    radial_segs = 24
    height_segs = 10
    rings = []
    us = []
    for h in range(height_segs + 1):
        t = h / float(height_segs)
        z = t * 2.5
        rad = 0.35 + (t ** 1.25) * 1.25
        twist = t * 1.4
        ring = []
        for s in range(radial_segs + 1):
            a = (s / float(radial_segs)) * 2.0 * math.pi + twist
            ring.append(Vector((math.cos(a) * rad, math.sin(a) * rad, z)))
        rings.append(ring)
        us.append(t)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_vortex_funnel", bm, out_dir=out_dir)


def build_dome_hemi(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    lon_segs = 24
    lat_segs = 10
    rings = []
    us = []
    for lat in range(lat_segs + 1):
        t = lat / float(lat_segs)
        phi = t * (math.pi * 0.5)
        r = max(0.02, math.cos(phi) * 1.0)
        z = math.sin(phi) * 1.0
        ring = []
        for lon in range(lon_segs + 1):
            a = (lon / float(lon_segs)) * 2.0 * math.pi
            ring.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
        rings.append(ring)
        us.append(t)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_dome_hemi", bm, out_dir=out_dir)


def build_shockwave_torus(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 32
    rings = []
    us = []
    profile = [(0.62, 0.02), (0.86, 0.22), (1.08, 0.08), (1.28, 0.01)]
    for s in range(segs + 1):
        t = s / float(segs)
        a = t * 2.0 * math.pi
        ca, sa = math.cos(a), math.sin(a)
        rings.append([Vector((ca * pr, sa * pr, pz)) for (pr, pz) in profile])
        us.append(t * 2.0)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_shockwave_torus", bm, out_dir=out_dir)


def build_shard_spike(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    sides = 6
    levels = [(0.0, 0.02), (0.28, 0.24), (0.72, 0.16), (1.35, 0.005)]
    rings = []
    us = []
    for z, rad in levels:
        ring = []
        for s in range(sides + 1):
            a = (s / float(sides)) * 2.0 * math.pi
            ring.append(Vector((math.cos(a) * rad, math.sin(a) * rad, z)))
        rings.append(ring)
        us.append(z / 1.35)
    add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_shard_spike", bm, smooth=False, out_dir=out_dir)


def build_chrono_rings(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    specs = [
        (1.20, 0.09, 0.0),
        (0.88, 0.07, 28.0),
        (0.56, 0.06, -34.0),
    ]
    segs = 32
    for radius, half_w, tilt_deg in specs:
        tr = math.radians(tilt_deg)
        ct, st = math.cos(tr), math.sin(tr)
        rings = []
        us = []
        for s in range(segs + 1):
            t = s / float(segs)
            a = t * 2.0 * math.pi
            ca, sa = math.cos(a), math.sin(a)
            pts = []
            for dr in (-half_w, half_w):
                r = radius + dr
                x = ca * r
                y = sa * r
                z = 0.0
                ry = y * ct - z * st
                rz = y * st + z * ct
                pts.append(Vector((x, ry, rz)))
            rings.append(pts)
            us.append(t * 2.0)
        add_ribbon_strip(bm, uv, rings, us)
    finalize_and_export("vfx_chrono_rings", bm, out_dir=out_dir)


def build_ground_disc(out_dir=None):
    clear_scene()
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    segs = 32
    r = 1.0
    center = bm.verts.new(Vector((0.0, 0.0, 0.02)))
    rim = []
    for s in range(segs):
        a = (s / float(segs)) * 2.0 * math.pi
        rim.append(bm.verts.new(Vector((math.cos(a) * r, math.sin(a) * r, 0.02))))
    for s in range(segs):
        v1 = rim[s]
        v2 = rim[(s + 1) % segs]
        f = bm.faces.new((center, v1, v2))
        f.loops[0][uv].uv = (0.5, 0.5)
        f.loops[1][uv].uv = (0.5 + v1.co.x * 0.5, 0.5 + v1.co.y * 0.5)
        f.loops[2][uv].uv = (0.5 + v2.co.x * 0.5, 0.5 + v2.co.y * 0.5)
    finalize_and_export("vfx_ground_disc", bm, out_dir=out_dir)


AAA_BUILDERS = [
    ("vfx_rune_cast_circle_3d", build_aaa_rune_cast_circle_3d),
    ("vfx_alchemical_vial", build_aaa_alchemical_vial),
    ("vfx_meteor_rock_faceted", build_aaa_meteor_rock_faceted),
    ("vfx_crescent_wave_3d", build_aaa_crescent_wave_3d),
    ("vfx_hex_barrier_panel", build_aaa_hex_barrier_panel),
    ("vfx_crystal_pillar_cluster", build_aaa_crystal_pillar_cluster),
    ("vfx_void_singularity_orb", build_aaa_void_singularity_orb),
    ("vfx_spectral_wing_pair", build_aaa_spectral_wing_pair),
    ("vfx_chain_lightning_ribbon", build_aaa_chain_lightning_ribbon),
    ("vfx_petal_lotus_bloom", build_aaa_petal_lotus_bloom),
    ("vfx_wormhole_portal_ring", build_aaa_wormhole_portal_ring),
    ("vfx_refractive_prism_monolith", build_aaa_refractive_prism_monolith),
]

LEGACY_BUILDERS = [
    ("vfx_slash_arc", build_slash_arc),
    ("vfx_slash_double_cross", build_slash_double_cross),
    ("vfx_ribbon_spiral", build_ribbon_spiral),
    ("vfx_beam_tube", build_beam_tube),
    ("vfx_vortex_funnel", build_vortex_funnel),
    ("vfx_dome_hemi", build_dome_hemi),
    ("vfx_shockwave_torus", build_shockwave_torus),
    ("vfx_shard_spike", build_shard_spike),
    ("vfx_chrono_rings", build_chrono_rings),
    ("vfx_ground_disc", build_ground_disc),
]

QA_PREVIEW_PALETTE = {
    "vfx_rune_cast_circle_3d": ((0.22, 0.78, 1.00), (0.98, 0.78, 0.24), 46.0, -34.0, 26.0, 145.0),
    "vfx_alchemical_vial": ((0.18, 0.92, 0.52), (0.68, 1.00, 0.80), 22.0, -35.0, 16.0, 145.0),
    "vfx_meteor_rock_faceted": ((0.88, 0.34, 0.14), (1.00, 0.74, 0.26), 24.0, -38.0, 16.0, 142.0),
    "vfx_crescent_wave_3d": ((0.16, 0.74, 1.00), (0.72, 0.96, 1.00), 34.0, -32.0, 14.0, 148.0),
    "vfx_hex_barrier_panel": ((0.24, 0.86, 0.98), (0.90, 0.98, 1.00), 16.0, -28.0, 18.0, 146.0),
    "vfx_crystal_pillar_cluster": ((0.44, 0.86, 1.00), (0.86, 0.96, 1.00), 20.0, -36.0, 18.0, 144.0),
    "vfx_void_singularity_orb": ((0.62, 0.24, 1.00), (1.00, 0.56, 0.22), 26.0, -36.0, 14.0, 146.0),
    "vfx_spectral_wing_pair": ((1.00, 0.86, 0.42), (1.00, 0.98, 0.84), 16.0, -22.0, 20.0, 158.0),
    "vfx_chain_lightning_ribbon": ((0.45, 0.80, 1.00), (1.00, 0.96, 0.52), 24.0, -48.0, 48.0, 108.0),
    "vfx_petal_lotus_bloom": ((0.96, 0.48, 0.78), (1.00, 0.86, 0.56), 34.0, -34.0, 16.0, 144.0),
    "vfx_wormhole_portal_ring": ((0.54, 0.34, 1.00), (0.28, 0.94, 1.00), 15.0, -28.0, 18.0, 152.0),
    "vfx_refractive_prism_monolith": ((0.38, 0.92, 0.96), (0.98, 0.76, 1.00), 20.0, -34.0, 18.0, 146.0),
}


def _create_qa_preview_material(name, base_rgb, rim_rgb):
    mat = bpy.data.materials.new(name=f"QA_{name}")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (base_rgb[0] * 0.75, base_rgb[1] * 0.75, base_rgb[2] * 0.75, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.28
    bsdf.inputs["Roughness"].default_value = 0.28

    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.38
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.25
    ramp.color_ramp.elements[0].color = (base_rgb[0] * 0.14, base_rgb[1] * 0.14, base_rgb[2] * 0.14, 1.0)
    ramp.color_ramp.elements[1].position = 0.92
    ramp.color_ramp.elements[1].color = (rim_rgb[0], rim_rgb[1], rim_rgb[2], 1.0)

    nt.links.new(lw.outputs["Facing"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 0.85
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def _setup_qa_cycles_scene(res=480, samples=16):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transmission_bounces = 2
    scene.cycles.transparent_max_bounces = 2
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"

    world = bpy.data.worlds.new("QA_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.022, 0.028, 0.052, 1.0)
        bg.inputs[1].default_value = 1.0

    # 3-point studio lighting
    lights = [
        ("Key", "AREA", (3.6, -4.2, 4.4), (1.0, 0.94, 0.86), 240.0, 2.2),
        ("Rim", "AREA", (-3.8, 3.6, 2.8), (0.42, 0.82, 1.0), 210.0, 2.5),
        ("Fill", "AREA", (-3.2, -2.4, -1.2), (0.58, 0.64, 0.88), 85.0, 3.0),
    ]
    for lname, ltype, loc, col, energy, size in lights:
        ldata = bpy.data.lights.new(lname, type=ltype)
        ldata.energy = energy
        ldata.color = col
        ldata.size = size
        lobj = bpy.data.objects.new(lname, ldata)
        lobj.location = Vector(loc)
        direction = Vector((0.0, 0.0, 0.0)) - lobj.location
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lobj)


def _frame_and_render_fbx(fbx_path, stem, out_png, elev_deg, azim_deg, res=480, samples=16):
    clear_scene()
    _setup_qa_cycles_scene(res=res, samples=samples)

    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    objs = list(bpy.context.scene.objects)
    mesh_objs = [o for o in objs if o.type == "MESH"]
    if len(mesh_objs) != 1:
        raise RuntimeError(f"QA re-import {stem}: expected 1 MESH object, got {len(mesh_objs)}")
    obj = mesh_objs[0]

    # Compute world-space AABB
    bpy.context.view_layer.update()
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    min_v = Vector((min(p.x for p in corners), min(p.y for p in corners), min(p.z for p in corners)))
    max_v = Vector((max(p.x for p in corners), max(p.y for p in corners), max(p.z for p in corners)))
    center = 0.5 * (min_v + max_v)
    ext = max_v - min_v
    radius = max(0.25, 0.5 * ext.length)

    # Apply temporary studio QA shader (never written back to FBX!)
    pal = QA_PREVIEW_PALETTE.get(stem, ((0.35, 0.80, 1.0), (1.0, 0.9, 0.6), 24.0, -35.0, 18.0, 145.0))
    mat = _create_qa_preview_material(stem, pal[0], pal[1])
    obj.data.materials.clear()
    obj.data.materials.append(mat)

    # Add subtle ground reference disc beneath mesh (dark charcoal)
    bpy.ops.mesh.primitive_circle_add(vertices=32, radius=radius * 1.15, fill_type="NGON", location=(center.x, center.y, min_v.z - 0.02))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QA_Floor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes.get("Principled BSDF")
    if fbsdf:
        fbsdf.inputs["Base Color"].default_value = (0.04, 0.048, 0.075, 1.0)
        fbsdf.inputs["Roughness"].default_value = 0.72
    floor.data.materials.append(fmat)

    # Camera framed strictly to bounding sphere
    cam_data = bpy.data.cameras.new("QA_Cam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("QA_Cam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj

    elev = math.radians(elev_deg)
    azim = math.radians(azim_deg)
    dist = radius * 2.88
    # azim=0 looks from -Y toward +Y (front view in Blender -> Unity +Z face!)
    cam_off = Vector(
        (
            math.sin(azim) * math.cos(elev) * dist,
            -math.cos(azim) * math.cos(elev) * dist,
            math.sin(elev) * dist,
        )
    )
    cam_obj.location = center + cam_off
    cam_obj.rotation_euler = (center - cam_obj.location).to_track_quat("-Z", "Y").to_euler()

    bpy.context.scene.render.filepath = str(out_png)
    bpy.ops.render.render(write_still=True)

    tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    return {
        "verts": len(obj.data.vertices),
        "tris": tris,
        "dim": (ext.x, ext.z, ext.y),  # Unity W_x, H_y, D_z
    }


def validate_qa_scratch_dir(qa_dir_str: str) -> Path:
    scratch = Path(qa_dir_str).resolve()
    assets_root = (REPO_ROOT / "Game" / "Assets").resolve()
    norm_str = str(scratch).replace("\\", "/").lower()
    if scratch == assets_root or assets_root in scratch.parents or "game/assets" in norm_str:
        print(
            f"REFUSED: QA scratch dir must NEVER be inside Game/Assets/: {qa_dir_str} (resolved: {scratch})",
            file=sys.stderr,
        )
        sys.exit(1)
    return scratch


def render_qa_contact_sheets(out_dir, scratch_dir, mesh_names=None, samples=12, cell=384, qa_pass="both"):
    from PIL import Image, ImageDraw

    scratch = validate_qa_scratch_dir(str(scratch_dir))
    scratch.mkdir(parents=True, exist_ok=True)
    tmp_tiles = scratch / "_m3c1_qa_tiles"
    tmp_tiles.mkdir(parents=True, exist_ok=True)

    names = mesh_names or [name for name, _ in AAA_BUILDERS]
    header_h = 44
    cols = 4
    rows = max(1, (len(names) + cols - 1) // cols)

    passes = []
    if qa_pass in ("both", "hero"):
        passes.append(("m3c1_vfx_qa_sheet.png", False))
    if qa_pass in ("both", "alt"):
        passes.append(("m3c1_vfx_qa_sheet_alt.png", True))

    for sheet_name, is_alt in passes:
        sheet = Image.new("RGB", (cols * cell, rows * (cell + header_h)), (10, 13, 22))
        draw = ImageDraw.Draw(sheet)

        for idx, stem in enumerate(names):
            fbx_path = Path(out_dir) / f"{stem}.fbx"
            pal = QA_PREVIEW_PALETTE.get(stem, ((0.35, 0.80, 1.0), (1.0, 0.9, 0.6), 24.0, -35.0, 18.0, 145.0))
            elev = pal[4] if is_alt else pal[2]
            azim = pal[5] if is_alt else pal[3]
            tile_png = tmp_tiles / f"{stem}_{'alt' if is_alt else 'hero'}.png"
            info = _frame_and_render_fbx(fbx_path, stem, tile_png, elev, azim, res=cell, samples=samples)

            r = idx // cols
            c = idx % cols
            x0 = c * cell
            y0 = r * (cell + header_h)

            tile_img = Image.open(tile_png).convert("RGB")
            sheet.paste(tile_img, (x0, y0 + header_h))

            draw.rectangle([x0, y0, x0 + cell - 1, y0 + header_h - 1], fill=(16, 22, 36))
            draw.rectangle([x0, y0, x0 + cell - 1, y0 + cell + header_h - 1], outline=(56, 78, 118), width=1)
            short = stem.replace("vfx_", "")
            wx, hy, dz = info["dim"]
            tag = "ALT" if is_alt else "HERO"
            draw.text((x0 + 10, y0 + 6), f"{idx + 1:02d}. {short} [{tag}]", fill=(235, 244, 255))
            draw.text(
                (x0 + 10, y0 + 24),
                f"V:{info['verts']}  T:{info['tris']}  Unity:{wx:.2f}x{hy:.2f}x{dz:.2f}m",
                fill=(136, 206, 255),
            )

        sheet_path = scratch / sheet_name
        sheet.save(sheet_path)
        print(f"SAVED_QA_SHEET {sheet_path} ({sheet.size[0]}x{sheet.size[1]})")


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser(description="Build Planet Discover AAA 3D VFX FBX meshes.")
    parser.add_argument("--out-dir", default=str(DEFAULT_OUT_DIR), help="Output directory for exported FBX files.")
    parser.add_argument("--include-legacy", action="store_true", help="Also rebuild the 10 legacy Z-up VFX FBXs.")
    parser.add_argument("--only", default="", help="Comma-separated subset of mesh stems to build.")
    parser.add_argument("--render-qa", default="", help="Scratch directory to render Cycles CPU QA contact sheets.")
    parser.add_argument("--qa-samples", type=int, default=12, help="Cycles CPU sample count for QA sheets.")
    parser.add_argument("--qa-res", type=int, default=384, help="Per-tile resolution for QA contact sheets.")
    parser.add_argument("--qa-pass", choices=["both", "hero", "alt"], default="both", help="Which QA contact sheet pass to render.")
    parser.add_argument("--qa-only", action="store_true", help="Skip FBX export and render QA sheets from existing FBXs.")
    return parser.parse_args(argv)


def main():
    args = parse_args()
    if args.render_qa:
        validate_qa_scratch_dir(args.render_qa)

    out_dir = os.path.abspath(args.out_dir)
    os.makedirs(out_dir, exist_ok=True)

    only_set = {s.strip() for s in args.only.split(",") if s.strip()} if args.only else set()

    built_aaa = []
    if not args.qa_only:
        for name, fn in AAA_BUILDERS:
            if only_set and name not in only_set:
                continue
            res = fn(out_dir=out_dir)
            built_aaa.append(res)

        if args.include_legacy:
            for name, fn in LEGACY_BUILDERS:
                if only_set and name not in only_set:
                    continue
                fn(out_dir=out_dir)

        print(f"AAA_VFX_MESHES_BUILT={len(built_aaa)} OUT_DIR={out_dir}")

    if args.render_qa:
        target_names = [r["name"] for r in built_aaa] if built_aaa else [n for n, _ in AAA_BUILDERS if not only_set or n in only_set]
        render_qa_contact_sheets(
            out_dir,
            args.render_qa,
            mesh_names=target_names,
            samples=args.qa_samples,
            cell=args.qa_res,
            qa_pass=args.qa_pass,
        )


if __name__ == "__main__":
    main()
