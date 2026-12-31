"""
Conquest All-47 Automated Rigging, Skinning & 8-Clip Animation Pipeline (Blender 4.0.2)

CLI Contract:
  blender --background --threads 1 --python BlenderSource/Scripts/rig_animate_conquest_all47.py -- \
      /tmp/conquista_rig_work/manifest_47.json <start_idx> <end_idx> <report_json> [--ids id1,id2,...]

Notes:
  - Always reads unmodified originals from entry["src_fbx"] (/tmp/conquista_rig_backup/<id>.fbx)
    so every run is 100% idempotent.
  - Preserves 100% of original mesh topology, UV layers, material slots, and packed PBR textures.
  - Supports all 11 anatomical families and all 47 individualized choreography styles.
  - Performs strict round-trip FBX verification before writing Unity .fbx.meta (preserving orig_guid).
"""

import argparse
import gc
import hashlib
import json
import math
import os
import re
import sys
import time
import traceback

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
TEMPLATE_FBX_META = os.path.join(
    REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters/pm_trilobita_ciano.fbx.meta"
)
TEX_CACHE_ROOT = "/tmp/conquista_rig_work/tex_cache"
FPS = 30

# Exact 8 Generic clips @ 30 FPS: (name, first_frame, last_frame, is_loop)
CLIPS = [
    ("Spawn",  0, 45, False),
    ("Idle",   0, 90, True),
    ("Walk",   0, 36, True),
    ("Attack", 0, 30, False),
    ("Skill",  0, 42, False),
    ("Skill2", 0, 48, False),
    ("Hit",    0, 18, False),
    ("Death",  0, 45, False),
]

BODY_MASK = (
    "01000000010000000100000001000000010000000100000001000000"
    "010000000100000001000000010000000100000001000000"
)

# ---------------------------------------------------------------------------
# Easing & Math Utilities
# ---------------------------------------------------------------------------
def clamp(x, lo=0.0, hi=1.0):
    return max(lo, min(hi, x))


def smoothstep(t):
    t = clamp(t)
    return t * t * (3.0 - 2.0 * t)


def ease_in_out(t):
    t = clamp(t)
    return 0.5 - 0.5 * math.cos(math.pi * t)


def pulse(u, center, width):
    if width <= 1e-6:
        return 0.0
    d = abs(u - center) / width
    if d >= 1.0:
        return 0.0
    c = math.cos(d * math.pi * 0.5)
    return c * c


def env_attack(u, wind_peak=0.28, hit_peak=0.50, recover_end=0.95):
    """Negative windup (-0.65) -> positive snap (+1.0) -> smooth recover (0.0)."""
    if u < wind_peak:
        return -0.65 * math.sin((u / max(1e-5, wind_peak)) * math.pi * 0.5)
    if u < hit_peak:
        t = (u - wind_peak) / max(1e-5, hit_peak - wind_peak)
        return -0.65 + 1.65 * smoothstep(t)
    if u < recover_end:
        t = (u - hit_peak) / max(1e-5, recover_end - hit_peak)
        return 1.0 - smoothstep(t)
    return 0.0


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"cq_rig_all47_clip:{seed}:{i}".encode("utf-8")).digest()
        val = int.from_bytes(h[:8], "little", signed=True)
        if val != 0 and val not in used_ids:
            used_ids.add(val)
            return val
        i += 1


# ---------------------------------------------------------------------------
# Unity .fbx.meta Writer (preserving exact orig_guid)
# ---------------------------------------------------------------------------
def write_fbx_meta(meta_path, orig_guid, model_id, take_map, frame_ranges):
    with open(TEMPLATE_FBX_META, "r", encoding="utf-8") as f:
        tpl = f.read()

    used_ids = set()
    clip_lines = ["    clipAnimations:"]
    for clip_name, first_f, last_f, is_loop in CLIPS:
        take_name = take_map[clip_name]
        iid = deterministic_internal_id(f"{model_id}:{clip_name}", used_ids)
        wrap = 2 if is_loop else 1
        lt = 1 if is_loop else 0
        clip_lines.append(
            f"    - serializedVersion: 16\n"
            f"      name: {clip_name}\n"
            f"      takeName: {take_name}\n"
            f"      internalID: {iid}\n"
            f"      firstFrame: {first_f}\n"
            f"      lastFrame: {last_f}\n"
            f"      wrapMode: {wrap}\n"
            f"      orientationOffsetY: 0\n"
            f"      level: 0\n"
            f"      cycleOffset: 0\n"
            f"      loop: 0\n"
            f"      hasAdditiveReferencePose: 0\n"
            f"      loopTime: {lt}\n"
            f"      loopBlend: 0\n"
            f"      loopBlendOrientation: 0\n"
            f"      loopBlendPositionY: 0\n"
            f"      loopBlendPositionXZ: 0\n"
            f"      keepOriginalOrientation: 0\n"
            f"      keepOriginalPositionY: 1\n"
            f"      keepOriginalPositionXZ: 0\n"
            f"      heightFromFeet: 0\n"
            f"      mirror: 0\n"
            f"      bodyMask: {BODY_MASK}\n"
            f"      curves: []\n"
            f"      events: []\n"
            f"      transformMask: []\n"
            f"      maskType: 3\n"
            f"      maskSource: {{instanceID: 0}}\n"
            f"      additiveReferencePoseFrame: 0"
        )
    clips_block = "\n".join(clip_lines) + "\n    isReadable: 0"

    out = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {orig_guid}", tpl, count=1, flags=re.M)
    out = re.sub(r"    clipAnimations:.*?\n    isReadable:\s*\d+", clips_block, out, count=1, flags=re.S)
    out = re.sub(r"animationType:\s*\d+", "animationType: 2", out, count=1)
    out = re.sub(r"importAnimation:\s*\d+", "importAnimation: 1", out, count=1)
    out = re.sub(r"legacyGenerateAnimations:\s*\d+", "legacyGenerateAnimations: 4", out, count=1)
    out = re.sub(r"meshCompression:\s*\d+", "meshCompression: 0", out, count=1)
    out = re.sub(r"bakeAxisConversion:\s*\d+", "bakeAxisConversion: 0", out, count=1)
    out = re.sub(r"materialLocation:\s*\d+", "materialLocation: 1", out, count=1)
    out = re.sub(r"externalObjects:.*", "externalObjects: {}", out, count=1)

    os.makedirs(os.path.dirname(meta_path), exist_ok=True)
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(out)

    # Verify GUID preserved verbatim
    with open(meta_path, "r", encoding="utf-8") as f:
        chk = f.read(200)
    m = re.search(r"^guid:\s*([0-9a-f]{32})", chk, re.M)
    assert m and m.group(1) == orig_guid, f"{model_id}: GUID mismatch in meta!"


# ---------------------------------------------------------------------------
# Import, Texture Preservation & Mesh Cleanup
# ---------------------------------------------------------------------------
def _safe_filename(name):
    return re.sub(r"[^A-Za-z0-9_.\-]", "_", name)


def _guess_ext(im):
    fmt = (im.file_format or "").upper()
    nm = im.name.lower()
    if fmt == "JPEG" or nm.endswith((".jpg", ".jpeg")):
        return ".jpg", "JPEG"
    if fmt == "TARGA" or nm.endswith(".tga"):
        return ".tga", "TARGA"
    return ".png", "PNG"


def extract_and_track_textures(model_id):
    """Extract all valid images to disk (lossless bytes when packed) & track material bindings."""
    cache_dir = os.path.join(TEX_CACHE_ROOT, model_id)
    os.makedirs(cache_dir, exist_ok=True)

    saved_images = {}  # orig_name -> {"path": str, "colorspace": str, "fmt": str}
    used_files = set()

    for im in list(bpy.data.images):
        if im.size[0] <= 0 or im.size[1] <= 0:
            continue
        ext, fmt = _guess_ext(im)
        base = _safe_filename(os.path.splitext(im.name)[0]) or "tex"
        out_name = f"{base}{ext}"
        k = 1
        while out_name.lower() in used_files:
            out_name = f"{base}_{k}{ext}"
            k += 1
        used_files.add(out_name.lower())
        out_path = os.path.join(cache_dir, out_name)
        cs = im.colorspace_settings.name

        wrote = False
        if im.packed_file is not None and len(im.packed_file.data) > 64:
            blob = bytes(im.packed_file.data)
            # Check magic bytes to guarantee file extension matches real byte format
            if blob[:3] == b"\xff\xd8\xff":
                out_path = os.path.join(cache_dir, f"{base}.jpg")
                fmt = "JPEG"
            elif blob[:8] == b"\x89PNG\r\n\x1a\n":
                out_path = os.path.join(cache_dir, f"{base}.png")
                fmt = "PNG"
            if fmt in ("JPEG", "PNG") and (blob[:3] == b"\xff\xd8\xff" or blob[:8] == b"\x89PNG\r\n\x1a\n"):
                with open(out_path, "wb") as f:
                    f.write(blob)
                wrote = True

        if not wrote:
            # Fallback: save via Blender API (handles raw/unpacked/unusual headers)
            im.filepath_raw = out_path
            im.file_format = fmt
            try:
                im.save()
                wrote = os.path.exists(out_path) and os.path.getsize(out_path) > 64
            except Exception:
                wrote = False

        if not wrote:
            # Last resort: copy pixels to fresh PNG image
            out_path = os.path.join(cache_dir, f"{base}.png")
            tmp_im = bpy.data.images.new(f"_tmp_{base}", width=im.size[0], height=im.size[1], alpha=True)
            tmp_im.pixels.foreach_set(list(im.pixels))
            tmp_im.filepath_raw = out_path
            tmp_im.file_format = "PNG"
            tmp_im.save()
            bpy.data.images.remove(tmp_im)
            fmt = "PNG"

        saved_images[im.name] = {"path": out_path, "colorspace": cs, "fmt": fmt}

    # Record material -> shader node image bindings
    mat_bindings = []
    for mat in bpy.data.materials:
        if not mat.use_nodes or not mat.node_tree:
            continue
        for node in mat.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image is not None:
                im_name = node.image.name
                if im_name in saved_images:
                    mat_bindings.append((mat.name, node.name, im_name))

    return saved_images, mat_bindings


def rebind_and_pack_textures(saved_images, mat_bindings):
    """Reload extracted files from disk, rebind to exact shader nodes, and pack for FBX embed."""
    reloaded = {}
    for orig_name, info in saved_images.items():
        path = info["path"]
        im = bpy.data.images.load(path, check_existing=False)
        im.name = orig_name
        im.colorspace_settings.name = info["colorspace"]
        im.filepath = path
        try:
            im.pack()
        except Exception:
            pass
        reloaded[orig_name] = im

    for mat_name, node_name, im_name in mat_bindings:
        mat = bpy.data.materials.get(mat_name)
        if mat and mat.use_nodes and mat.node_tree:
            node = mat.node_tree.nodes.get(node_name)
            if node and node.type == "TEX_IMAGE" and im_name in reloaded:
                node.image = reloaded[im_name]

    # Ensure no stray empty images remain
    for im in list(bpy.data.images):
        if im.name not in reloaded and im.users == 0:
            bpy.data.images.remove(im)

    return len(reloaded)


def import_and_clean_mesh(src_fbx, model_id):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.ops.import_scene.fbx(filepath=src_fbx, use_anim=False)

    saved_images, mat_bindings = extract_and_track_textures(model_id)
    assert len(saved_images) > 0, f"{model_id}: source FBX has 0 valid images!"

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(meshes) >= 1, f"{model_id}: source FBX has no mesh objects!"

    # Clear parent transforms keeping world transforms
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")

    # Remove non-mesh helper objects (old armatures, cameras, lights, empties)
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)

    # Join multiple meshes while keeping all material slots & UV layers
    if len(meshes) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for m in meshes:
            m.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.join()

    mesh_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    mesh_obj.name = f"{model_id}_Mesh"
    mesh_obj.data.name = f"{model_id}_MeshData"

    # Apply location/rotation/scale cleanly
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Remove ONLY loose vertices (0 faces) — preserve original topology & UVs!
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    loose = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
        bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    # Measure bounds, ground at minZ=0 if slightly off, preserve height & XY center
    co = get_verts_np(mesh_obj)
    mn = co.min(axis=0)
    mx = co.max(axis=0)
    orig_h = float(mx[2] - mn[2])
    assert orig_h > 0.05, f"{model_id}: degenerate height {orig_h}"

    # Ground precisely at minZ = 0 without distorting XY placement
    shift_z = -float(mn[2])
    if abs(shift_z) > 1e-4:
        mesh_obj.location.z += shift_z
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
        co = get_verts_np(mesh_obj)
        mn = co.min(axis=0)
        mx = co.max(axis=0)

    # Re-center X/Y only if significantly offset (> 10% of span)
    cx = 0.5 * float(mn[0] + mx[0])
    cy = 0.5 * float(mn[1] + mx[1])
    span_x = float(mx[0] - mn[0])
    span_y = float(mx[1] - mn[1])
    dx = -cx if abs(cx) > 0.12 * max(0.2, span_x) else 0.0
    dy = -cy if abs(cy) > 0.12 * max(0.2, span_y) else 0.0
    if abs(dx) > 1e-4 or abs(dy) > 1e-4:
        mesh_obj.location.x += dx
        mesh_obj.location.y += dy
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Rebind and pack every extracted PBR texture
    img_count = rebind_and_pack_textures(saved_images, mat_bindings)
    assert img_count == len(saved_images), f"{model_id}: lost images during rebind!"

    # Clear any stale vertex groups
    mesh_obj.vertex_groups.clear()

    return mesh_obj, orig_h, img_count


# ---------------------------------------------------------------------------
# Geometry Helpers (numpy vectorized)
# ---------------------------------------------------------------------------
def get_verts_np(mesh_obj):
    me = mesh_obj.data
    co = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def band_mask(co, z0, z1):
    return (co[:, 2] >= z0) & (co[:, 2] <= z1)


def safe_centroid(pts, fallback):
    if len(pts) >= 5:
        return pts.mean(axis=0)
    return np.array(fallback, dtype=np.float32)


def safe_median(pts, fallback):
    if len(pts) >= 5:
        return np.median(pts, axis=0)
    return np.array(fallback, dtype=np.float32)


def point_to_segment_dist_sq(pts, a, b):
    """pts: (N,3), a/b: (3,) -> returns (N,) squared distances."""
    ab = b - a
    l2 = float(np.dot(ab, ab))
    if l2 < 1e-8:
        d = pts - a
        return np.sum(d * d, axis=1)
    t = np.clip(np.dot(pts - a, ab) / l2, 0.0, 1.0)
    proj = a[None, :] + t[:, None] * ab[None, :]
    d = pts - proj
    return np.sum(d * d, axis=1)


# ---------------------------------------------------------------------------
# Armature Creation & Helper
# ---------------------------------------------------------------------------
def create_armature(model_id, mesh_obj, bone_defs):
    """
    bone_defs: list of (name, parent_name_or_None, head_xyz, tail_xyz, use_deform)
    Ensures every bone has non-zero length and valid parenting.
    """
    arm_data = bpy.data.armatures.new(f"{model_id}_ArmatureData")
    arm_obj = bpy.data.objects.new(f"{model_id}_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb_map = {}
    for name, parent, head, tail, use_def in bone_defs:
        eb = arm_data.edit_bones.new(name)
        hv = Vector(tuple(float(v) for v in head))
        tv = Vector(tuple(float(v) for v in tail))
        if (tv - hv).length < 0.015:
            tv = hv + Vector((0.0, 0.0, 0.05))
        if name == "Root":
            ln = max(0.10, (tv - hv).length)
            tv = hv + Vector((0.0, -ln, 0.0))
        eb.head = hv
        eb.tail = tv
        eb.use_connect = False
        eb.use_deform = bool(use_def)
        eb_map[name] = eb

    # Second pass: resolve parents regardless of declaration order & forbid silent orphans
    for name, parent, _, _, _ in bone_defs:
        if parent is not None:
            assert parent in eb_map, f"{model_id}: missing parent bone '{parent}' for '{name}'!"
            eb_map[name].parent = eb_map[parent]

    bpy.ops.object.mode_set(mode="OBJECT")

    # Parent mesh to armature with Armature modifier
    mesh_obj.parent = arm_obj
    mesh_obj.matrix_parent_inverse = arm_obj.matrix_world.inverted()
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True

    return arm_obj


def assign_weights_from_masks(mesh_obj, bone_defs, co, mask_fn, falloff_sigma_map, default_sigma, max_k=4):
    """
    Fast numpy-vectorized skinning:
      - mask_fn(co, bone_names) returns (N, B) bool or float eligibility weight (0 = strictly forbidden)
      - Computes Gaussian capsule affinity exp(-d^2 / (2*sigma^2)) * mask
      - Keeps top-4 weights per vertex, prunes < 0.005, normalizes to sum 1.0
      - Guarantees unweighted == 0 (fallback to nearest eligible deform bone if masked empty)
    """
    deform_bones = [(n, np.array(h, dtype=np.float32), np.array(t, dtype=np.float32)) for n, _, h, t, u in bone_defs if u]
    b_names = [b[0] for b in deform_bones]
    n_v = len(co)
    n_b = len(deform_bones)

    d2 = np.empty((n_v, n_b), dtype=np.float32)
    sig2 = np.empty(n_b, dtype=np.float32)
    for j, (bn, h, t) in enumerate(deform_bones):
        d2[:, j] = point_to_segment_dist_sq(co, h, t)
        s = float(falloff_sigma_map.get(bn, default_sigma))
        sig2[j] = max(1e-5, 2.0 * s * s)

    elig = mask_fn(co, b_names).astype(np.float32)  # (N, B)
    # Raw affinity using smooth Gaussian falloff
    raw = np.exp(-d2 / sig2[None, :]) * elig

    # Guarantee every vertex has at least 1 positive weight
    row_sum = raw.sum(axis=1)
    zero_rows = np.where(row_sum < 1e-8)[0]
    if len(zero_rows) > 0:
        for i in zero_rows:
            e_row = elig[i]
            if e_row.max() > 0:
                d_row = np.where(e_row > 0, d2[i], 1e12)
            else:
                d_row = d2[i]
            best_j = int(np.argmin(d_row))
            raw[i, best_j] = 1.0

    # Keep top max_k weights per vertex
    if n_b > max_k:
        idx_top = np.argpartition(-raw, max_k, axis=1)[:, :max_k]
        top_vals = np.take_along_axis(raw, idx_top, axis=1)
    else:
        idx_top = np.tile(np.arange(n_b, dtype=np.int32), (n_v, 1))
        top_vals = raw.copy()

    # Prune tiny weights while always keeping the strongest weight
    best_pos = np.argmax(top_vals, axis=1)
    top_vals = np.where(top_vals >= 0.015, top_vals, 0.0)
    top_vals[np.arange(n_v), best_pos] = np.maximum(top_vals[np.arange(n_v), best_pos], 1e-4)

    sums = np.maximum(1e-8, top_vals.sum(axis=1, keepdims=True))
    top_vals /= sums

    # Write vertex groups cleanly
    vgs = [mesh_obj.vertex_groups.new(name=bn) for bn in b_names]
    for j in range(n_b):
        # Collect vertex indices where bone j is in idx_top with weight > 0
        mask = (idx_top == j) & (top_vals > 0.0)
        v_idx, k_idx = np.where(mask)
        if len(v_idx) == 0:
            continue
        w_vals = top_vals[v_idx, k_idx]
        # Group by rounded weight? Per-vertex add is very fast in C for ~8k-22k verts
        vg = vgs[j]
        for vi, wv in zip(v_idx.tolist(), w_vals.tolist()):
            vg.add((vi,), wv, "REPLACE")


# ---------------------------------------------------------------------------
# 11 Anatomical Family Builders: (bone_defs, mask_fn, sigma_map, default_sigma, meta_info)
# ---------------------------------------------------------------------------
def compute_vertex_islands(mesh_obj):
    """Return list of vertex-index numpy arrays for each connected edge component."""
    if mesh_obj is None:
        return []
    me = mesh_obj.data
    n = len(me.vertices)
    if n == 0 or len(me.edges) == 0:
        return []
    parent = list(range(n))
    for ed in me.edges:
        a, b = ed.vertices[0], ed.vertices[1]
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        while parent[b] != b:
            parent[b] = parent[parent[b]]
            b = parent[b]
        if a != b:
            parent[b] = a
    groups = {}
    for i in range(n):
        r = i
        while parent[r] != r:
            parent[r] = parent[parent[r]]
            r = parent[r]
        lst = groups.get(r)
        if lst is None:
            groups[r] = [i]
        else:
            lst.append(i)
    return [np.array(v, dtype=np.int32) for v in groups.values()]


def expand_arm_downward_edges(mesh_obj, co, is_arm, allow_mask, max_edge_len=0.18, z_up_tol=0.025, max_xy_drift=None):
    """Flood-fill is_arm strictly downward/flat along short mesh edges inside allow_mask.
    Follows hanging weapons, canes, staves, hammers, drills, claws and fists to their
    true tips without ever climbing up into legs, skirts, or torsos."""
    if mesh_obj is None or not np.any(is_arm):
        return is_arm
    me = mesh_obj.data
    n = len(co)
    adj = [[] for _ in range(n)]
    mel2 = max_edge_len * max_edge_len
    for ed in me.edges:
        a, b = ed.vertices[0], ed.vertices[1]
        dx = float(co[a, 0] - co[b, 0])
        dy = float(co[a, 1] - co[b, 1])
        dz = float(co[a, 2] - co[b, 2])
        if dx * dx + dy * dy + dz * dz <= mel2:
            adj[a].append(b)
            adj[b].append(a)

    out = is_arm.copy()
    seed_xy = {}
    queue = []
    for vi in np.where(is_arm)[0].tolist():
        queue.append(vi)
        if max_xy_drift is not None:
            seed_xy[vi] = (float(co[vi, 0]), float(co[vi, 1]))

    md2 = (max_xy_drift * max_xy_drift) if max_xy_drift is not None else None
    head = 0
    while head < len(queue):
        u = queue[head]
        head += 1
        zu = float(co[u, 2])
        s_u = 1 if co[u, 0] >= 0.0 else -1
        for v in adj[u]:
            if out[v] or not allow_mask[v]:
                continue
            # Stay strictly on same left/right side
            s_v = 1 if co[v, 0] >= 0.0 else -1
            if s_v != s_u:
                continue
            # Walk downward or nearly horizontal (never climb back UP into thigh/leg/skirt!)
            if float(co[v, 2]) > zu + z_up_tol:
                continue
            if md2 is not None:
                sx0, sy0 = seed_xy[u]
                if (float(co[v, 0]) - sx0) ** 2 + (float(co[v, 1]) - sy0) ** 2 > md2:
                    continue
                seed_xy[v] = (sx0, sy0)
            out[v] = True
            queue.append(v)
    return out


# Robed / full-skirt humanoids: lower dress binds smoothly to Pelvis (0% Thigh/Shin/Foot/Arm)
ROBED_HUMANOIDS = {
    "gen_archon_nyxara",
    "gen_archon_morthael",
    "arc_inf_warlock",
    "void_arcanista",
    "void_espectro",
    "void_tecela",
}

# Caped humanoids: rear cape verts below neck bind strictly to Spine/Pelvis/Chest (0% Legs/Arms)
CAPED_HUMANOIDS = {
    "gen_archon_malakor_avatar",
    "gen_archon_morthael",
    "arc_inf_marksman",
    "arc_inf_templar",
    "arc_inf_warlock",
    "void_arcanista",
    "void_espectro",
    "void_holografico",
    "void_tecela",
}

# Per-model verified geometric separation overrides (all values in fraction of orig_h unless *_abs)
# Keys:
#   arm_x_frac: |dx| >= arm_x_frac * h for arms in [hand_z_floor .. sh_z]
#   arm_y_max_frac: optional forward-only gate (y - cy <= arm_y_max_frac * h) for low arms in front of rear legs
#   hand_z_floor: lowest Z (fraction of h) allowed for arm/hand/weapon verts
#   cape_y_frac: rear cape gate (y - cy >= cape_y_frac * h) below neck
#   leg_x_max_frac: max |dx| (fraction of h) allowed for legs below hip
#   skirt_z_frac: top of full-skirt zone (fraction of h)
#   low_arm_rule: special separation mode ("cq06_blades", "cq07_stilts", "cq11_gorilla", "cq15_drills")
HUMANOID_SEP_PROFILES = {
    "gen_archon_kralox":         dict(arm_x_frac=0.235, leg_x_max_frac=0.230, hand_z_floor=0.22),
    "gen_archon_malakor_avatar": dict(arm_x_frac=0.165, leg_x_max_frac=0.165, hand_z_floor=0.28, cape_y_frac=0.055),
    "gen_archon_morthael":       dict(arm_x_frac=0.145, leg_x_max_frac=0.140, hand_z_floor=0.42, cape_y_frac=0.045, skirt_z_frac=0.52),
    "gen_archon_nyxara":         dict(arm_x_frac=0.145, leg_x_max_frac=0.140, hand_z_floor=0.42, cape_y_frac=0.055, skirt_z_frac=0.52),
    "gen_archon_vorath":         dict(arm_x_frac=0.195, leg_x_max_frac=0.190, hand_z_floor=0.17),
    "gen_archon_zephyra":        dict(arm_x_frac=0.135, leg_x_max_frac=0.128, hand_z_floor=0.24),
    "arc_inf_acolyte":           dict(arm_x_frac=0.165, leg_x_max_frac=0.155, hand_z_floor=0.34),
    "arc_inf_bombardier":        dict(arm_x_frac=0.215, leg_x_max_frac=0.205, hand_z_floor=0.36),
    "arc_inf_marksman":          dict(arm_x_frac=0.145, leg_x_max_frac=0.138, hand_z_floor=0.38, cape_y_frac=0.040),
    "arc_inf_stalker":           dict(arm_x_frac=0.145, leg_x_max_frac=0.135, hand_z_floor=0.34),
    "arc_inf_templar":           dict(arm_x_frac=0.175, leg_x_max_frac=0.165, hand_z_floor=0.30, cape_y_frac=0.045),
    "arc_inf_warlock":           dict(arm_x_frac=0.180, leg_x_max_frac=0.165, hand_z_floor=0.26, cape_y_frac=0.045, skirt_z_frac=0.52),
    "archon_harvester_golem":    dict(arm_x_frac=0.305, leg_x_max_frac=0.300, hand_z_floor=0.21),
    "anu_inf_stealth":           dict(arm_x_frac=0.148, leg_x_max_frac=0.142, hand_z_floor=0.21),
    "exp_coletor_golem":         dict(arm_x_frac=0.255, leg_x_max_frac=0.235, hand_z_floor=0.12),
    "void_arcanista":            dict(arm_x_frac=0.185, leg_x_max_frac=0.170, hand_z_floor=0.20, cape_y_frac=0.050, skirt_z_frac=0.52),
    "void_espectro":             dict(arm_x_frac=0.130, leg_x_max_frac=0.120, hand_z_floor=0.38, cape_y_frac=0.035, skirt_z_frac=0.50),
    "void_holografico":          dict(arm_x_frac=0.155, leg_x_max_frac=0.145, hand_z_floor=0.30, cape_y_frac=0.045),
    "void_saqueador":            dict(arm_x_frac=0.130, leg_x_max_frac=0.122, hand_z_floor=0.36),
    "void_tecela":               dict(arm_x_frac=0.175, leg_x_max_frac=0.160, hand_z_floor=0.24, cape_y_frac=0.040, skirt_z_frac=0.52),
    "cq04_andarilho_fungico":    dict(arm_x_frac=0.150, leg_x_max_frac=0.140, hand_z_floor=0.20),
    "cq06_camaleao_lamina":      dict(arm_x_frac=0.150, leg_x_max_frac=0.360, hand_z_floor=0.08, low_arm_rule="cq06_blades"),
    "cq07_vigia_mil_olhos":      dict(arm_x_frac=0.085, leg_x_max_frac=0.200, hand_z_floor=0.28, low_arm_rule="cq07_stilts"),
    "cq09_rato_garimpeiro":      dict(arm_x_frac=0.120, leg_x_max_frac=0.150, hand_z_floor=0.40),
    "cq11_colosso_luloide_pantano": dict(arm_x_frac=0.160, leg_x_max_frac=0.360, hand_z_floor=0.00, low_arm_rule="cq11_gorilla"),
    "cq13_ogro_ferro_fundido":   dict(arm_x_frac=0.205, leg_x_max_frac=0.202, hand_z_floor=0.21),
    "cq15_tita_escavador_ancestral": dict(arm_x_frac=0.195, leg_x_max_frac=0.215, hand_z_floor=0.00, low_arm_rule="cq15_drills"),
}


def build_humanoid_rig(co, h, heavy=False, model_id="", mesh_obj=None):
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sy = float(mx[1] - mn[1])
    prof = HUMANOID_SEP_PROFILES.get(model_id, {})
    is_robed = model_id in ROBED_HUMANOIDS
    is_caped = model_id in CAPED_HUMANOIDS
    low_rule = prof.get("low_arm_rule", "")

    # Core XY center from mid-torso vertices (ignore protruding weapon/cape extremes)
    mid = co[band_mask(co, zmin + 0.45 * h, zmin + 0.72 * h)]
    cx = float(np.median(mid[:, 0])) if len(mid) > 10 else 0.0
    cy = float(np.median(mid[:, 1])) if len(mid) > 10 else 0.0
    cx = clamp(cx, -0.06 * h, 0.06 * h)
    cy = clamp(cy, -0.10 * h, 0.10 * h)

    z_pelvis = zmin + (0.48 if heavy else 0.50) * h
    z_spine  = zmin + (0.60 if heavy else 0.62) * h
    z_chest  = zmin + (0.74 if heavy else 0.76) * h
    z_neck   = zmin + (0.85 if heavy else 0.85) * h
    z_head   = zmin + (0.97 if heavy else 0.98) * h

    # Measure shoulder width from chest slice (excluding long side weapons by percentile)
    ch_band = co[band_mask(co, z_chest - 0.08 * h, z_chest + 0.06 * h)]
    w_q = float(np.percentile(np.abs(ch_band[:, 0] - cx), 82)) if len(ch_band) > 20 else 0.20 * h
    sh_x = clamp(w_q * (0.68 if heavy else 0.62), 0.11 * h, (0.30 if heavy else 0.25) * h)
    arm_x = sh_x + (0.09 if heavy else 0.08) * h
    hand_x = arm_x + (0.12 if heavy else 0.11) * h

    sh_z = z_chest + 0.01 * h
    el_z = zmin + (0.57 if heavy else 0.60) * h
    hd_z = zmin + (0.41 if heavy else 0.45) * h

    # Measure legs from lower slice
    hip_band = co[band_mask(co, zmin + 0.10 * h, z_pelvis - 0.04 * h)]
    leg_q = float(np.percentile(np.abs(hip_band[:, 0] - cx), 75)) if len(hip_band) > 20 else 0.10 * h
    hip_x = clamp(leg_q * 0.62, 0.06 * h, (0.17 if heavy else 0.13) * h)
    knee_z = zmin + 0.27 * h
    ank_z = zmin + 0.05 * h
    foot_fwd = -clamp(sy * 0.22, 0.05 * h, 0.14 * h)

    # Separation thresholds (auto fallback from real lower-body profile when no override)
    if "arm_x_frac" in prof:
        arm_x_cut = prof["arm_x_frac"] * h
    else:
        low_b = co[band_mask(co, zmin + 0.14 * h, zmin + 0.34 * h)]
        low_x = float(np.percentile(np.abs(low_b[:, 0] - cx), 92)) if len(low_b) > 20 else 0.14 * h
        arm_x_cut = max(sh_x * 0.88, low_x + 0.015 * h)
    leg_x_max = prof.get("leg_x_max_frac", arm_x_cut / h) * h
    hand_z_floor = zmin + prof.get("hand_z_floor", 0.34) * h
    cape_y_cut = prof.get("cape_y_frac", 0.055) * h
    skirt_z_top = zmin + prof.get("skirt_z_frac", 0.50) * h

    # Compute L/R side Y offsets from real vertices
    def side_cy(side, z0, z1, x_min_abs=0.03 * h, y_hi=1e6):
        b = co[band_mask(co, z0, z1) & ((co[:, 0] - cx) * side > x_min_abs) & (co[:, 1] <= y_hi)]
        return float(np.median(b[:, 1])) if len(b) > 8 else cy

    arm_l_y = side_cy(1, el_z, sh_z, x_min_abs=arm_x_cut * 0.75)
    arm_r_y = side_cy(-1, el_z, sh_z, x_min_abs=arm_x_cut * 0.75)
    hand_l_y = side_cy(1, max(hand_z_floor, hd_z - 0.06 * h), hd_z + 0.10 * h, x_min_abs=arm_x_cut * 0.75)
    hand_r_y = side_cy(-1, max(hand_z_floor, hd_z - 0.06 * h), hd_z + 0.10 * h, x_min_abs=arm_x_cut * 0.75)
    leg_l_y = side_cy(1, ank_z, z_pelvis, x_min_abs=0.02 * h)
    leg_r_y = side_cy(-1, ank_z, z_pelvis, x_min_abs=0.02 * h)

    if low_rule == "cq06_blades":
        arm_l_y = min(arm_l_y, -0.18 * h)
        arm_r_y = min(arm_r_y, -0.18 * h)
        hand_l_y = min(hand_l_y, -0.25 * h)
        hand_r_y = min(hand_r_y, -0.25 * h)
        leg_l_y = max(leg_l_y, 0.08 * h)
        leg_r_y = max(leg_r_y, 0.08 * h)
    elif low_rule == "cq11_gorilla":
        hand_l_y = min(hand_l_y, -0.20 * h)
        hand_r_y = min(hand_r_y, -0.20 * h)
        leg_l_y = max(leg_l_y, 0.22 * h)
        leg_r_y = max(leg_r_y, 0.22 * h)
    elif low_rule == "cq15_drills":
        arm_l_y = min(arm_l_y, -0.08 * h)
        arm_r_y = min(arm_r_y, -0.08 * h)
        hand_l_y = min(hand_l_y, -0.18 * h)
        hand_r_y = min(hand_r_y, -0.18 * h)
        leg_l_y = max(leg_l_y, 0.18 * h)
        leg_r_y = max(leg_r_y, 0.18 * h)

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.12 * h), False),
        ("Pelvis", "Root", (cx, cy, z_pelvis), (cx, cy, z_spine), True),
        ("Spine", "Pelvis", (cx, cy, z_spine), (cx, cy, z_chest), True),
        ("Chest", "Spine", (cx, cy, z_chest), (cx, cy, z_neck), True),
        ("Neck", "Chest", (cx, cy, z_neck), (cx, cy, z_neck + (0.04 if heavy else 0.05) * h), True),
        ("Head", "Neck", (cx, cy, z_neck + (0.04 if heavy else 0.05) * h), (cx, cy, z_head), True),
    ]

    for side, s in [("L", 1.0), ("R", -1.0)]:
        ay = arm_l_y if s > 0 else arm_r_y
        hy = hand_l_y if s > 0 else hand_r_y
        ly = leg_l_y if s > 0 else leg_r_y
        bones.append((f"Shoulder_{side}", "Chest", (cx + s * 0.04 * h, cy, sh_z), (cx + s * sh_x, ay, sh_z), True))
        bones.append((f"UpperArm_{side}", f"Shoulder_{side}", (cx + s * sh_x, ay, sh_z), (cx + s * arm_x, ay, el_z), True))
        bones.append((f"ForeArm_{side}", f"UpperArm_{side}", (cx + s * arm_x, ay, el_z), (cx + s * hand_x, hy, hd_z), True))
        bones.append((f"Hand_{side}", f"ForeArm_{side}", (cx + s * hand_x, hy, hd_z), (cx + s * (hand_x + 0.04 * h), hy - 0.04 * h, hd_z - 0.07 * h), True))

        bones.append((f"Thigh_{side}", "Pelvis", (cx + s * hip_x, ly, z_pelvis - 0.02 * h), (cx + s * hip_x, ly, knee_z), True))
        bones.append((f"Shin_{side}", f"Thigh_{side}", (cx + s * hip_x, ly, knee_z), (cx + s * hip_x, ly, ank_z), True))
        bones.append((f"Foot_{side}", f"Shin_{side}", (cx + s * hip_x, ly, ank_z), (cx + s * hip_x, ly + foot_fwd, zmin + 0.01 * h), True))

    if not heavy:
        bones.insert(3, ("SpineUpper", "Spine", (cx, cy, z_spine + 0.06 * h), (cx, cy, z_chest), True))
        bones = [
            ("Chest", "SpineUpper", b[2], b[3], b[4]) if b[0] == "Chest" else b
            for b in bones
        ]

    # Pre-classify discrete connected components on multi-part models
    islands = compute_vertex_islands(mesh_obj)
    sig_islands = [idx for idx in islands if len(idx) >= 2]
    use_islands = sum(1 for idx in sig_islands if len(idx) >= 8) >= 8

    island_zone = {}      # vert_idx -> zone string
    rigid_island_bone = {}  # vert_idx -> exact single bone name (100% rigid for weapons/staves/rifles/shields)
    if use_islands:
        n_v = len(co)
        # Skip the largest component only if it looks like a merged whole-body (>50% of verts)
        for comp in sig_islands:
            if len(comp) > max(2000, int(0.45 * n_v)):
                continue
            pts = co[comp]
            cdx = float(np.median(pts[:, 0]) - cx)
            cy_m = float(np.median(pts[:, 1]) - cy)
            cz_m = float(np.median(pts[:, 2]))
            pz_min = float(pts[:, 2].min())
            pz_max = float(pts[:, 2].max())
            px_span = float(pts[:, 0].max() - pts[:, 0].min())
            py_span = float(pts[:, 1].max() - pts[:, 1].min())
            pz_span = pz_max - pz_min
            max_span = max(px_span, py_span, pz_span)

            # 1) Rear cape / cloak panel behind torso
            if is_caped and cy_m > cape_y_cut and pz_max < (z_neck + 0.05 * h) and pz_min < (z_spine + 0.04 * h):
                if pz_span > 0.16 * h or pz_min < z_pelvis:
                    for vi in comp.tolist():
                        island_zone[vi] = "CAPE"
                    continue

            # 2) Robe / skirt lower panels
            if is_robed and pz_max < (skirt_z_top + 0.06 * h) and abs(cdx) < arm_x_cut * 1.05:
                for vi in comp.tolist():
                    island_zone[vi] = "SKIRT"
                continue

            # 3) Rigid weapon / rifle / staff / sword / shield / drill island
            if (
                max_span > 0.22 * h
                and pz_max > hand_z_floor
                and pz_min > zmin + 0.03 * h
                and pz_min < z_chest + 0.08 * h
                and abs(cdx) > arm_x_cut * 0.72
                and not (is_caped and cy_m > cape_y_cut)
            ):
                side_s = "L" if cdx >= 0.0 else "R"
                if model_id in ("arc_inf_marksman", "void_espectro") and abs(cdx) < 0.06 * h:
                    side_s = "R"
                for vi in comp.tolist():
                    rigid_island_bone[vi] = f"Hand_{side_s}"
                continue

            # Also catch forward-held rifles/halberds crossing near midline (y < -0.14*h)
            if (
                model_id in ("arc_inf_marksman", "void_espectro", "void_holografico", "arc_inf_templar")
                and py_span > 0.24 * h
                and float(np.percentile(pts[:, 1] - cy, 20)) < -0.16 * h
                and cz_m > z_pelvis - 0.05 * h
                and cz_m < z_neck + 0.04 * h
            ):
                side_s = "R" if cdx <= 0.02 * h else "L"
                for vi in comp.tolist():
                    rigid_island_bone[vi] = f"Hand_{side_s}"
                continue

            # 4) Prevent any small armor plate / limb segment from splitting across opposing zones
            if cz_m >= z_neck - 0.02 * h and abs(cdx) <= max(sh_x * 1.05, 0.22 * h):
                ztag = "HEAD"
            elif pz_max < z_pelvis + 0.06 * h and abs(cdx) <= leg_x_max * 1.08:
                ztag = "SKIRT" if is_robed else ("LEG_L" if cdx >= 0.0 else "LEG_R")
            elif abs(cdx) >= arm_x_cut * 0.90 and cz_m >= hand_z_floor and cz_m <= z_neck + 0.04 * h:
                ztag = "ARM_L" if cdx >= 0.0 else "ARM_R"
            else:
                ztag = "TORSO"
            for vi in comp.tolist():
                island_zone[vi] = ztag

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        dx = pts[:, 0] - cx
        dy = pts[:, 1] - cy
        z = pts[:, 2]
        adx = np.abs(dx)

        # ---- Exact Arm vs Leg vs Torso vs Cape vs Skirt boolean regions ----
        # Rear cape exclusion (0% arms, 0% legs)
        if is_caped:
            is_cape = (dy > cape_y_cut) & (z < z_neck + 0.05 * h) & (z < z_chest + 0.06 * h)
            # Also exclude wide side cape wings behind torso in marksman/templar/espectro/tecela
            if model_id in ("arc_inf_marksman", "arc_inf_templar", "void_espectro", "void_tecela", "gen_archon_malakor_avatar"):
                is_cape = is_cape | ((dy > cape_y_cut * 0.72) & (z < z_pelvis + 0.06 * h))
        else:
            is_cape = np.zeros(n, dtype=bool)

        # Special low-arm / forward-arm creatures
        if low_rule == "cq06_blades":
            # Front mantis blade-arms hang forward (-Y); rear hind legs sit behind (+Y)
            is_arm = (
                ((z >= z_pelvis + 0.02 * h) & (adx >= arm_x_cut * 0.85) & (z <= sh_z + 0.10 * h))
                | ((z >= hand_z_floor) & (z < z_pelvis + 0.05 * h) & (dy < -0.05 * h) & (adx >= arm_x_cut * 0.75))
                | ((dy < -0.22 * h) & (z >= zmin + 0.08 * h) & (z < z_chest))
            )
        elif low_rule == "cq07_stilts":
            # Ultra-thin stilts sit below z=0.45*h (y >= -0.04); skinny arms hang in front/upper
            is_arm = (
                ((z >= zmin + 0.45 * h) & (adx >= arm_x_cut) & (z <= sh_z + 0.10 * h))
                | ((z >= hand_z_floor) & (z < zmin + 0.46 * h) & (dy < -0.06 * h) & (adx >= arm_x_cut * 0.90))
            )
        elif low_rule == "cq11_gorilla":
            # Massive hunched fists reach near ground in front (-Y); heavy legs sit behind (+Y)
            is_arm = (
                ((z >= z_pelvis) & (adx >= arm_x_cut * 0.95) & (dy < 0.12 * h) & (z <= sh_z + 0.10 * h))
                | ((z >= hand_z_floor) & (z < z_pelvis + 0.04 * h) & (dy < 0.02 * h) & (adx >= arm_x_cut * 0.92))
            )
        elif low_rule == "cq15_drills":
            # Giant wide drill arms sit at |x| >= 0.195*h in front (y < 0.05*h below pelvis); legs inside/back
            is_arm = (
                ((z >= zmin + 0.46 * h) & (adx >= arm_x_cut) & (dy < 0.12 * h) & (z <= sh_z + 0.12 * h))
                | ((z >= hand_z_floor) & (z < zmin + 0.46 * h) & (adx >= arm_x_cut) & (dy < 0.05 * h))
            )
        else:
            # Standard bipeds & heavy mechs: hard arm X cut + hard Z floor (ZERO leg stealing!)
            is_arm = (
                (adx >= arm_x_cut)
                & (z >= hand_z_floor)
                & (z <= sh_z + 0.12 * h)
                & (~is_cape)
            )
            # For narrow-torso robed staff-holders, allow staff/hand vertically along outer edge only
            if model_id in ("gen_archon_morthael", "gen_archon_nyxara"):
                is_arm = is_arm & (dy < 0.06 * h)

        # Propagate is_arm strictly downward along short mesh edges so weapons/canes/staves/
        # hammers/drills/fists/claws NEVER get sliced by a hard flat Z or Y cutoff!
        # Guard strictly against leaking down into boots/shins/toes/rear legs!
        if mesh_obj is not None and (not use_islands or model_id in ("exp_coletor_golem", "gen_archon_malakor_avatar")):
            if model_id in ("cq09_rato_garimpeiro",):
                arm_allow = None
            elif low_rule == "cq06_blades":
                arm_allow = (~is_cape) & (adx >= arm_x_cut * 0.90) & (dy < -0.10 * h) & (z >= zmin + 0.08 * h) & (z <= sh_z + 0.12 * h)
                xy_drift = 0.28 * h
            elif low_rule == "cq07_stilts":
                arm_allow = (~is_cape) & (adx >= arm_x_cut * 0.95) & (dy < -0.06 * h) & (z >= zmin + 0.28 * h) & (z <= sh_z + 0.12 * h)
                xy_drift = 0.14 * h
            elif low_rule == "cq11_gorilla":
                arm_allow = (~is_cape) & (adx >= arm_x_cut * 0.95) & (dy < 0.02 * h) & (z >= zmin + 0.04 * h) & (z <= sh_z + 0.12 * h)
                xy_drift = 0.20 * h
            elif low_rule == "cq15_drills":
                arm_allow = (~is_cape) & (adx >= arm_x_cut * 0.88) & (dy < 0.18 * h) & (z >= zmin + 0.04 * h) & (z <= sh_z + 0.12 * h)
                xy_drift = 0.22 * h
            elif model_id in ("gen_archon_morthael", "gen_archon_nyxara"):
                # Keep watertight robed AI staff/cane holders strictly above 0.42*h so skirt hem stays grounded on Pelvis
                arm_allow = (~is_cape) & (adx >= arm_x_cut * 0.92) & (dy < 0.06 * h) & (z >= hand_z_floor) & (z <= sh_z + 0.12 * h)
                xy_drift = 0.10 * h
            elif is_robed:
                arm_allow = (~is_cape) & (adx >= arm_x_cut * 0.88) & (dy < 0.06 * h) & (z <= sh_z + 0.12 * h)
                xy_drift = 0.14 * h
            elif model_id in ("exp_coletor_golem", "gen_archon_malakor_avatar", "gen_archon_zephyra", "cq04_andarilho_fungico", "gen_archon_kralox"):
                arm_allow = (~is_cape) & (adx >= arm_x_cut * 0.78) & (z <= sh_z + 0.12 * h)
                xy_drift = 0.18 * h
            else:
                # vorath, harvester_golem, anu_inf_stealth, cq13: stay strictly outside legs & above floor!
                arm_allow = (~is_cape) & (adx >= arm_x_cut * 0.96) & (z >= hand_z_floor) & (z <= sh_z + 0.12 * h)
                xy_drift = 0.12 * h

            if arm_allow is not None:
                is_arm = expand_arm_downward_edges(
                    mesh_obj,
                    pts,
                    is_arm,
                    arm_allow,
                    max_edge_len=0.14 * h,
                    z_up_tol=0.020 * h,
                    max_xy_drift=xy_drift,
                )

        # Skirt zone for full-length robed humanoids (bound to Pelvis, never Thigh/Shin/Foot/Arm!)
        if is_robed:
            is_skirt = (z < skirt_z_top) & (~is_arm) & (~is_cape)
        else:
            is_skirt = np.zeros(n, dtype=bool)

        # Core torso zone (strictly inside arm_x_cut * 0.95 — never UpperArm/ForeArm/Hand!)
        is_torso = (
            (z >= z_pelvis - 0.06 * h)
            & (z <= z_neck + 0.05 * h)
            & (adx < max(arm_x_cut * 0.98, sh_x * 1.02))
            & (~is_arm)
        )

        # Head zone
        is_head = (z >= z_neck - 0.04 * h) & (adx <= max(sh_x * 1.05, 0.22 * h))

        # Legs: own 100% of lower body not claimed by arm/cape/skirt! NO arbitrary hole above 0.25*h!
        if is_robed:
            is_leg = np.zeros(n, dtype=bool)
        else:
            is_leg = (z < z_pelvis + 0.04 * h) & (~is_arm) & (~is_cape)

        # Fill mask matrix
        for j, bn in enumerate(b_names):
            if bn == "Pelvis":
                pel = (
                    ((z >= z_pelvis - 0.09 * h) & (z <= z_spine + 0.08 * h) & (~is_arm))
                    | is_cape
                    | is_skirt
                )
                if is_robed:
                    pel = pel & (z <= z_spine + 0.08 * h)
                m[:, j] = pel
            elif bn in ("Spine", "SpineUpper"):
                sp_m = (is_torso & (z >= z_pelvis - 0.02 * h) & (z <= z_chest + 0.06 * h)) | (
                    is_cape & (z >= z_pelvis + 0.04 * h) & (z <= z_chest + 0.08 * h)
                )
                m[:, j] = sp_m
            elif bn == "Chest":
                ch_m = (is_torso & (z >= z_spine - 0.02 * h) & (z <= z_neck + 0.05 * h)) | (
                    is_cape & (z >= z_spine + 0.04 * h)
                )
                m[:, j] = ch_m
            elif bn == "Neck":
                m[:, j] = (z >= z_chest - 0.02 * h) & (z <= z_neck + 0.08 * h) & (adx <= sh_x * 0.85)
            elif bn == "Head":
                m[:, j] = is_head
            elif bn == "Shoulder_L":
                m[:, j] = (dx > 0.02 * h) & (z >= z_chest - 0.07 * h) & (z <= z_neck + 0.07 * h) & (adx <= arm_x_cut * 1.18) & (~is_cape)
            elif bn == "Shoulder_R":
                m[:, j] = (dx < -0.02 * h) & (z >= z_chest - 0.07 * h) & (z <= z_neck + 0.07 * h) & (adx <= arm_x_cut * 1.18) & (~is_cape)
            elif bn.startswith(("UpperArm_", "ForeArm_", "Hand_")):
                s_ok = (dx > 0.01 * h) if bn.endswith("_L") else (dx < -0.01 * h)
                if bn.startswith("UpperArm_"):
                    m[:, j] = s_ok & is_arm & (z >= el_z - 0.08 * h)
                elif bn.startswith("ForeArm_"):
                    m[:, j] = s_ok & is_arm & (z <= sh_z - 0.02 * h)
                else:
                    # Hand only gets vertices in the arm region at/below elbow height (NO leg/skirt theft!)
                    m[:, j] = s_ok & is_arm & (z <= el_z + 0.08 * h)
            elif bn.startswith(("Thigh_", "Shin_", "Foot_")):
                s_ok = (dx >= 0.0) if bn.endswith("_L") else (dx < 0.0)
                m[:, j] = s_ok & is_leg

        # Apply multi-part island zone locks & rigid weapon binding overrides!
        if use_islands:
            b_idx = {bn: j for j, bn in enumerate(b_names)}
            cape_cols = [b_idx[k] for k in ("Pelvis", "Spine", "SpineUpper", "Chest") if k in b_idx]
            skirt_cols = [b_idx[k] for k in ("Pelvis",) if k in b_idx]
            torso_cols = [b_idx[k] for k in ("Pelvis", "Spine", "SpineUpper", "Chest", "Neck") if k in b_idx]
            head_cols = [b_idx[k] for k in ("Neck", "Head") if k in b_idx]
            arm_l_cols = [b_idx[k] for k in ("Shoulder_L", "UpperArm_L", "ForeArm_L", "Hand_L") if k in b_idx]
            arm_r_cols = [b_idx[k] for k in ("Shoulder_R", "UpperArm_R", "ForeArm_R", "Hand_R") if k in b_idx]
            leg_l_cols = [b_idx[k] for k in ("Thigh_L", "Shin_L", "Foot_L") if k in b_idx]
            leg_r_cols = [b_idx[k] for k in ("Thigh_R", "Shin_R", "Foot_R") if k in b_idx]
            zone_cols = {
                "CAPE": cape_cols,
                "SKIRT": skirt_cols,
                "TORSO": torso_cols,
                "HEAD": head_cols,
                "ARM_L": arm_l_cols,
                "ARM_R": arm_r_cols,
                "LEG_L": leg_l_cols,
                "LEG_R": leg_r_cols,
            }
            for vi, ztag in island_zone.items():
                cols = zone_cols.get(ztag)
                if cols:
                    m[vi, :] = 0.0
                    m[vi, cols] = 1.0
            for vi, rb_name in rigid_island_bone.items():
                col = b_idx.get(rb_name)
                if col is not None:
                    m[vi, :] = 0.0
                    m[vi, col] = 1.0

        # Strictly lock lower skirt/hem/cane-base below 0.42*h to Pelvis (0% arm/hand/leg/foot)
        if model_id in ("gen_archon_morthael", "gen_archon_nyxara"):
            pel_col = b_names.index("Pelvis") if "Pelvis" in b_names else None
            if pel_col is not None:
                low_pelvis = z < (zmin + 0.42 * h)
                if np.any(low_pelvis):
                    m[low_pelvis, :] = 0.0
                    m[low_pelvis, pel_col] = 1.0

        return m

    s_base = 0.090 * h if heavy else 0.080 * h
    sig_map = {
        "Pelvis": s_base * 1.25,
        "Spine": s_base * 1.15,
        "Chest": s_base * 1.20,
        "Head": s_base * 1.10,
        "Hand_L": s_base * 1.05,
        "Hand_R": s_base * 1.05,
        "Foot_L": s_base * 0.90,
        "Foot_R": s_base * 0.90,
    }
    return bones, mask_fn, sig_map, s_base, {"pelvis_z": z_pelvis, "cx": cx, "cy": cy}


def build_quadruped_rig(co, h):
    """19 bones: Root, Pelvis, Spine1, Spine2, Neck, Head, Ear_L/R, Tail1..3, FrontL/R_Up/Low, BackL/R_Up/Low."""
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sy = float(mx[1] - mn[1])
    sx = float(mx[0] - mn[0])
    cx = float(np.median(co[:, 0]))

    # Torso height & length (-Y is front head, +Y is back tail)
    y_front = float(mn[1])
    y_back = float(mx[1])
    body_pts = co[band_mask(co, zmin + 0.35 * h, zmin + 0.72 * h)]
    z_spine = float(np.median(body_pts[:, 2])) if len(body_pts) > 10 else zmin + 0.50 * h

    y_pelvis = y_front + 0.66 * sy
    y_sp1 = y_front + 0.50 * sy
    y_sp2 = y_front + 0.34 * sy
    y_neck_base = y_front + 0.24 * sy

    head_pts = co[(co[:, 1] < y_front + 0.28 * sy) & (co[:, 2] > z_spine - 0.05 * h)]
    head_c = safe_centroid(head_pts, (cx, y_front + 0.14 * sy, z_spine + 0.18 * h))
    head_tip = (float(head_c[0]), y_front + 0.03 * sy, float(head_c[2]))

    ear_pts = co[(co[:, 2] > float(head_c[2]) + 0.08 * h) & (co[:, 1] < y_front + 0.38 * sy)]
    ear_z = float(ear_pts[:, 2].max()) if len(ear_pts) > 5 else min(zmin + 0.96 * h, float(head_c[2]) + 0.22 * h)
    ear_x = clamp(sx * 0.28, 0.04 * h, 0.18 * h)

    # Tail extending to +Y
    t1 = (cx, y_pelvis + 0.10 * sy, z_spine)
    t2 = (cx, min(y_back - 0.08 * sy, y_pelvis + 0.22 * sy), z_spine - 0.02 * h)
    t3 = (cx, y_back - 0.02 * sy, z_spine - 0.04 * h)

    # Leg X offsets from lower vertices
    leg_pts = co[co[:, 2] < zmin + 0.42 * h]
    lx_abs = float(np.percentile(np.abs(leg_pts[:, 0] - cx), 75)) if len(leg_pts) > 20 else 0.18 * sx
    lx = clamp(lx_abs * 0.85, 0.06 * h, 0.35 * sx)
    y_fl = y_front + 0.30 * sy
    y_bk = y_front + 0.68 * sy
    z_knee = zmin + 0.22 * h
    z_hip = z_spine - 0.04 * h

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.12 * h), False),
        ("Pelvis", "Root", (cx, y_pelvis, z_spine), (cx, y_sp1, z_spine), True),
        ("Spine1", "Pelvis", (cx, y_sp1, z_spine), (cx, y_sp2, z_spine + 0.02 * h), True),
        ("Spine2", "Spine1", (cx, y_sp2, z_spine + 0.02 * h), (cx, y_neck_base, z_spine + 0.05 * h), True),
        ("Neck", "Spine2", (cx, y_neck_base, z_spine + 0.05 * h), tuple(head_c), True),
        ("Head", "Neck", tuple(head_c), head_tip, True),
        ("Ear_L", "Head", (float(head_c[0]) + ear_x * 0.6, float(head_c[1]), float(head_c[2]) + 0.05 * h),
         (float(head_c[0]) + ear_x, float(head_c[1]) + 0.05 * sy, ear_z), True),
        ("Ear_R", "Head", (float(head_c[0]) - ear_x * 0.6, float(head_c[1]), float(head_c[2]) + 0.05 * h),
         (float(head_c[0]) - ear_x, float(head_c[1]) + 0.05 * sy, ear_z), True),
        ("Tail1", "Pelvis", t1, t2, True),
        ("Tail2", "Tail1", t2, t3, True),
        ("Tail3", "Tail2", t3, (cx, y_back, t3[2] - 0.02 * h), True),
    ]
    for side, s in [("L", 1.0), ("R", -1.0)]:
        bones.append((f"Front{side}_Up", "Spine2", (cx + s * lx, y_fl, z_hip), (cx + s * lx, y_fl, z_knee), True))
        bones.append((f"Front{side}_Low", f"Front{side}_Up", (cx + s * lx, y_fl, z_knee), (cx + s * lx, y_fl, zmin + 0.02 * h), True))
        bones.append((f"Back{side}_Up", "Pelvis", (cx + s * lx, y_bk, z_hip), (cx + s * lx, y_bk, z_knee), True))
        bones.append((f"Back{side}_Low", f"Back{side}_Up", (cx + s * lx, y_bk, z_knee), (cx + s * lx, y_bk, zmin + 0.02 * h), True))

    y_mid = 0.5 * (y_fl + y_bk)
    z_belly = zmin + 0.42 * h

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        x, y, z = pts[:, 0] - cx, pts[:, 1], pts[:, 2]
        leg_z = z < z_belly
        for j, bn in enumerate(b_names):
            if bn in ("Pelvis",):
                m[:, j] = (y >= y_sp1 - 0.08 * sy) & (y <= y_pelvis + 0.16 * sy) & (z >= z_belly - 0.08 * h)
            elif bn in ("Spine1", "Spine2"):
                m[:, j] = (y >= y_neck_base - 0.08 * sy) & (y <= y_pelvis + 0.06 * sy) & (z >= z_belly - 0.08 * h)
            elif bn == "Neck":
                m[:, j] = (y <= y_sp2 + 0.04 * sy) & (z >= z_belly - 0.04 * h)
            elif bn == "Head":
                m[:, j] = (y <= y_neck_base + 0.08 * sy) & (z >= z_spine - 0.14 * h)
            elif bn == "Ear_L":
                m[:, j] = (x >= 0.0) & (y <= y_neck_base + 0.12 * sy) & (z >= float(head_c[2]) + 0.02 * h)
            elif bn == "Ear_R":
                m[:, j] = (x < 0.0) & (y <= y_neck_base + 0.12 * sy) & (z >= float(head_c[2]) + 0.02 * h)
            elif bn.startswith("Tail"):
                m[:, j] = (y >= y_pelvis - 0.04 * sy) & (z >= z_belly - 0.10 * h)
            elif bn.startswith("FrontL"):
                m[:, j] = (x >= 0.0) & (y <= y_mid + 0.04 * sy) & leg_z
            elif bn.startswith("FrontR"):
                m[:, j] = (x < 0.0) & (y <= y_mid + 0.04 * sy) & leg_z
            elif bn.startswith("BackL"):
                m[:, j] = (x >= 0.0) & (y >= y_mid - 0.04 * sy) & leg_z
            elif bn.startswith("BackR"):
                m[:, j] = (x < 0.0) & (y >= y_mid - 0.04 * sy) & leg_z
        return m

    s_base = max(0.06 * h, 0.08 * sy)
    return bones, mask_fn, {"Head": s_base * 1.15, "Pelvis": s_base * 1.25}, s_base, {"pelvis_z": z_spine, "cx": cx, "cy": y_pelvis}


def build_winged_beast_rig(co, h):
    """22 bones: Root, Pelvis, Spine, Chest, Neck, Head, Jaw, Tail1..3, Wing_L/R_Inner/Mid/Tip, Leg_L/R_Up/Low/Foot."""
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sx, sy = float(mx[0] - mn[0]), float(mx[1] - mn[1])
    cx = 0.0

    # Body core (|x| < 0.22 * sx)
    core = co[np.abs(co[:, 0]) < 0.22 * sx]
    z_pelvis = zmin + 0.42 * h
    z_spine = zmin + 0.56 * h
    z_chest = zmin + 0.68 * h
    y_core = float(np.median(core[:, 1])) if len(core) > 10 else 0.0
    y_front = float(core[:, 1].min()) if len(core) > 10 else mn[1]
    y_back = float(mx[1])

    z_wing = zmin + 0.72 * h
    wing_span = float(mx[0]) * 0.96
    wing_l = co[(co[:, 0] > 0.25 * sx) & (co[:, 2] > zmin + 0.45 * h)]
    wy_mid = float(np.median(wing_l[:, 1])) if len(wing_l) > 10 else y_core
    wz_tip = float(np.percentile(wing_l[:, 2], 82)) if len(wing_l) > 10 else zmin + 0.85 * h

    head_pts = co[(np.abs(co[:, 0]) < 0.24 * sx) & (co[:, 1] < y_core - 0.10 * sy) & (co[:, 2] > zmin + 0.58 * h)]
    head_c = safe_centroid(head_pts, (0.0, y_front + 0.16 * sy, zmin + 0.80 * h))

    lx = clamp(sx * 0.11, 0.08 * h, 0.18 * h)
    leg_z_cut = zmin + 0.44 * h

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.12 * h), False),
        ("Pelvis", "Root", (cx, y_core + 0.05 * sy, z_pelvis), (cx, y_core, z_spine), True),
        ("Spine", "Pelvis", (cx, y_core, z_spine), (cx, y_core - 0.05 * sy, z_chest), True),
        ("Chest", "Spine", (cx, y_core - 0.05 * sy, z_chest), (cx, y_core - 0.10 * sy, z_chest + 0.09 * h), True),
        ("Neck", "Chest", (cx, y_core - 0.10 * sy, z_chest + 0.09 * h), tuple(head_c), True),
        ("Head", "Neck", tuple(head_c), (float(head_c[0]), float(head_c[1]) - 0.12 * h, float(head_c[2]) + 0.05 * h), True),
        ("Jaw", "Head", (float(head_c[0]), float(head_c[1]) - 0.02 * h, float(head_c[2]) - 0.04 * h),
         (float(head_c[0]), float(head_c[1]) - 0.12 * h, float(head_c[2]) - 0.08 * h), True),
        ("Tail1", "Pelvis", (cx, y_core + 0.08 * sy, z_pelvis - 0.02 * h), (cx, y_core + 0.25 * sy, z_pelvis - 0.12 * h), True),
        ("Tail2", "Tail1", (cx, y_core + 0.25 * sy, z_pelvis - 0.12 * h), (cx, y_back - 0.12 * sy, zmin + 0.14 * h), True),
        ("Tail3", "Tail2", (cx, y_back - 0.12 * sy, zmin + 0.14 * h), (cx, y_back, zmin + 0.08 * h), True),
    ]
    for side, s in [("L", 1.0), ("R", -1.0)]:
        bones.append((f"Wing_{side}_Inner", "Chest", (s * 0.10 * sx, y_core - 0.04 * sy, z_wing),
                      (s * 0.28 * sx, wy_mid, z_wing + 0.04 * h), True))
        bones.append((f"Wing_{side}_Mid", f"Wing_{side}_Inner", (s * 0.28 * sx, wy_mid, z_wing + 0.04 * h),
                      (s * 0.41 * sx, wy_mid, wz_tip - 0.04 * h), True))
        bones.append((f"Wing_{side}_Tip", f"Wing_{side}_Mid", (s * 0.41 * sx, wy_mid, wz_tip - 0.04 * h),
                      (s * wing_span, wy_mid, wz_tip), True))
        bones.append((f"Leg_{side}_Up", "Pelvis", (s * lx, y_core + 0.02 * sy, z_pelvis - 0.02 * h),
                      (s * lx, y_core + 0.02 * sy, zmin + 0.22 * h), True))
        bones.append((f"Leg_{side}_Low", f"Leg_{side}_Up", (s * lx, y_core + 0.02 * sy, zmin + 0.22 * h),
                      (s * lx, y_core, zmin + 0.06 * h), True))
        bones.append((f"Leg_{side}_Foot", f"Leg_{side}_Low", (s * lx, y_core, zmin + 0.06 * h),
                      (s * lx, y_core - 0.08 * h, zmin + 0.01 * h), True))

    wing_x_cut = 0.16 * sx

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]
        is_wing_l = (x > wing_x_cut) & (z > zmin + 0.34 * h)
        is_wing_r = (x < -wing_x_cut) & (z > zmin + 0.34 * h)
        is_core = (~is_wing_l) & (~is_wing_r)
        is_leg = is_core & (z < leg_z_cut) & (y < y_core + 0.22 * sy)
        is_tail = is_core & (y >= y_core + 0.12 * sy) & (z < z_chest)
        for j, bn in enumerate(b_names):
            if bn.startswith("Wing_L"):
                m[:, j] = is_wing_l
            elif bn.startswith("Wing_R"):
                m[:, j] = is_wing_r
            elif bn.startswith("Leg_L"):
                m[:, j] = is_leg & (x >= 0.0)
            elif bn.startswith("Leg_R"):
                m[:, j] = is_leg & (x < 0.0)
            elif bn.startswith("Tail"):
                m[:, j] = is_tail
            elif bn in ("Neck", "Head", "Jaw"):
                m[:, j] = is_core & (z >= z_spine + 0.02 * h) & (y <= y_core + 0.08 * sy)
            else:
                m[:, j] = is_core & (~is_tail) & (z >= zmin + 0.32 * h)
        return m

    s_base = 0.11 * h
    return bones, mask_fn, {"Wing_L_Tip": s_base * 1.4, "Wing_R_Tip": s_base * 1.4, "Head": s_base * 1.15}, s_base, {"pelvis_z": z_pelvis, "cx": 0.0, "cy": y_core}


def build_arachnid_rig(co, h):
    """20 bones: Root, Abdomen, Thorax, Head + 8 radial legs (4L + 4R) x 2 segments."""
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sx, sy = float(mx[0] - mn[0]), float(mx[1] - mn[1])
    z_body = zmin + 0.44 * h
    r_core = 0.28 * max(sx, sy)

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.10 * h), False),
        ("Abdomen", "Root", (0, 0.08 * sy, z_body + 0.05 * h), (0, 0.30 * sy, z_body + 0.10 * h), True),
        ("Thorax", "Root", (0, 0.08 * sy, z_body + 0.02 * h), (0, -0.10 * sy, z_body), True),
        ("Head", "Thorax", (0, -0.10 * sy, z_body), (0, -0.28 * sy, z_body - 0.04 * h), True),
    ]

    # 4 leg angles per side in XY (-Y is front)
    leg_angles_deg = [-52.0, -18.0, 18.0, 52.0]  # Right side x>0? We compute from cos/sin where L = x>0
    leg_specs = []
    for side, s in [("L", 1.0), ("R", -1.0)]:
        for idx, ang_d in enumerate(leg_angles_deg, start=1):
            ang = math.radians(ang_d)
            dx = s * math.cos(ang)
            dy = math.sin(ang)  # -Y front, +Y back
            rx_in = 0.20 * sx * dx
            ry_in = 0.20 * sy * dy
            rx_mid = 0.42 * sx * dx
            ry_mid = 0.42 * sy * dy
            rx_out = 0.50 * sx * dx
            ry_out = 0.50 * sy * dy
            bones.append((f"Leg_{side}{idx}_Up", "Thorax", (rx_in, ry_in, z_body - 0.04 * h), (rx_mid, ry_mid, zmin + 0.36 * h), True))
            bones.append((f"Leg_{side}{idx}_Low", f"Leg_{side}{idx}_Up", (rx_mid, ry_mid, zmin + 0.36 * h), (rx_out, ry_out, zmin + 0.02 * h), True))
            leg_specs.append((side, idx, ang_d))

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]
        r = np.hypot(x / max(0.1, sx), y / max(0.1, sy))
        is_core = (r < 0.28) | (z > zmin + 0.62 * h)
        # Angle in [-90, 90] matching leg_angles_deg
        ang = np.degrees(np.arctan2(y, np.abs(x) + 1e-6))
        edges = [-90.0, -35.0, 0.0, 35.0, 90.0]

        for j, bn in enumerate(b_names):
            if bn == "Abdomen":
                m[:, j] = is_core & (y >= -0.02 * sy)
            elif bn == "Thorax":
                m[:, j] = is_core & (y >= -0.22 * sy) & (y <= 0.14 * sy)
            elif bn == "Head":
                m[:, j] = is_core & (y < -0.06 * sy)
            elif bn.startswith("Leg_"):
                side = bn[4]
                idx = int(bn[5])
                lo, hi = edges[idx - 1], edges[idx]
                s_ok = (x >= 0.0) if side == "L" else (x < 0.0)
                m[:, j] = (~is_core) & s_ok & (ang >= lo - 6.0) & (ang <= hi + 6.0)
        return m

    s_base = 0.095 * max(sx, sy)
    return bones, mask_fn, {"Abdomen": s_base * 1.4, "Thorax": s_base * 1.2}, s_base, {"pelvis_z": z_body, "cx": 0.0, "cy": 0.0}


def build_arachnid_centaur_rig(co, h, mesh_obj=None):
    """25 bones: Root, Abdomen, Thorax, Spine, Chest, Neck, Head, UpperArm/ForeArm/Hand L/R + 6 radial spider legs x2."""
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sx, sy = float(mx[0] - mn[0]), float(mx[1] - mn[1])
    z_waist = zmin + 0.50 * h
    z_ab = zmin + 0.34 * h

    # Upper humanoid torso centroid
    up = co[co[:, 2] >= z_waist]
    ucx = float(np.median(up[:, 0])) if len(up) > 10 else 0.0
    ucy = float(np.median(up[:, 1])) if len(up) > 10 else -0.15 * sy

    z_spine = zmin + 0.58 * h
    z_chest = zmin + 0.72 * h
    z_neck = zmin + 0.82 * h
    z_head = zmin + 0.96 * h
    sh_x = clamp(0.16 * h, 0.10 * h, 0.24 * h)
    el_x = sh_x + 0.08 * h
    hd_x = el_x + 0.07 * h

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.10 * h), False),
        ("Abdomen", "Root", (0, 0.08 * sy, z_ab), (0, 0.36 * sy, z_ab + 0.04 * h), True),
        ("Thorax", "Root", (0, 0.05 * sy, z_ab), (ucx, ucy, z_waist), True),
        ("Spine", "Thorax", (ucx, ucy, z_waist), (ucx, ucy, z_chest), True),
        ("Chest", "Spine", (ucx, ucy, z_chest), (ucx, ucy, z_neck), True),
        ("Neck", "Chest", (ucx, ucy, z_neck), (ucx, ucy, z_neck + 0.04 * h), True),
        ("Head", "Neck", (ucx, ucy, z_neck + 0.04 * h), (ucx, ucy - 0.04 * h, z_head), True),
    ]
    for side, s in [("L", 1.0), ("R", -1.0)]:
        bones.append((f"UpperArm_{side}", "Chest", (ucx + s * sh_x * 0.7, ucy, z_chest + 0.02 * h), (ucx + s * el_x, ucy, z_spine + 0.06 * h), True))
        bones.append((f"ForeArm_{side}", f"UpperArm_{side}", (ucx + s * el_x, ucy, z_spine + 0.06 * h), (ucx + s * hd_x, ucy - 0.06 * h, z_waist + 0.04 * h), True))
        bones.append((f"Hand_{side}", f"ForeArm_{side}", (ucx + s * hd_x, ucy - 0.06 * h, z_waist + 0.04 * h), (ucx + s * (hd_x + 0.04 * h), ucy - 0.10 * h, z_waist - 0.02 * h), True))

    # 3 spider legs per side matching measured peaks (-50°, -10°, +50°!)
    leg_angles_deg = [-48.0, -4.0, 46.0]
    for side, s in [("L", 1.0), ("R", -1.0)]:
        for idx, ang_d in enumerate(leg_angles_deg, start=1):
            ang = math.radians(ang_d)
            dx = s * math.cos(ang)
            dy = math.sin(ang)
            bones.append((f"Leg_{side}{idx}_Up", "Thorax", (0.16 * sx * dx, 0.16 * sy * dy, z_ab),
                          (0.36 * sx * dx, 0.36 * sy * dy, zmin + 0.30 * h), True))
            bones.append((f"Leg_{side}{idx}_Low", f"Leg_{side}{idx}_Up", (0.36 * sx * dx, 0.36 * sy * dy, zmin + 0.30 * h),
                          (0.48 * sx * dx, 0.48 * sy * dy, zmin + 0.02 * h), True))

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]
        ux = x - ucx
        r = np.hypot(x / max(0.1, sx), y / max(0.1, sy))
        # Keep spider-leg knees strictly on Leg_* even when arching near z_waist!
        is_upper = (z >= (z_waist + 0.03 * h)) & (y < 0.08 * sy) & (np.abs(ux) <= 0.36 * sx)
        is_upper_arm_ext = (z >= (z_waist + 0.02 * h)) & (y < 0.02 * sy)
        is_humanoid_arm = is_upper_arm_ext & (np.abs(ux) > sh_x * 0.62)
        is_humanoid_core = is_upper & (np.abs(ux) <= sh_x * 1.15)
        is_core_low = (r < 0.25) | (y > 0.22 * sy)
        ang = np.degrees(np.arctan2(y, np.abs(x) + 1e-6))
        edges = [-90.0, -26.0, 21.0, 90.0]

        for j, bn in enumerate(b_names):
            if bn == "Abdomen":
                m[:, j] = (~is_humanoid_core) & (~is_humanoid_arm) & is_core_low & (y >= 0.0)
            elif bn == "Thorax":
                m[:, j] = (~is_humanoid_core) & (~is_humanoid_arm) & is_core_low & (y < 0.18 * sy)
            elif bn in ("Spine", "Chest"):
                m[:, j] = is_humanoid_core & (z <= z_neck + 0.04 * h)
            elif bn in ("Neck", "Head"):
                m[:, j] = is_humanoid_core & (z >= z_chest + 0.02 * h) & (np.abs(ux) <= sh_x * 1.05)
            elif bn.startswith(("UpperArm_", "ForeArm_", "Hand_")):
                s_ok = (ux > 0.01 * h) if bn.endswith("_L") else (ux < -0.01 * h)
                m[:, j] = is_humanoid_arm & s_ok
            elif bn.startswith("Leg_"):
                side = bn[4]
                idx = int(bn[5])
                lo, hi = edges[idx - 1], edges[idx]
                s_ok = (x >= 0.0) if side == "L" else (x < 0.0)
                m[:, j] = (~is_humanoid_core) & (~is_humanoid_arm) & (~is_core_low) & s_ok & (ang >= lo - 6.0) & (ang <= hi + 6.0)
        return m

    s_base = 0.08 * h
    return bones, mask_fn, {"Abdomen": s_base * 1.4, "Hand_L": s_base * 1.1, "Hand_R": s_base * 1.1}, s_base, {"pelvis_z": z_ab, "cx": 0.0, "cy": 0.0}


def build_serpent_manta_rig(co, h):
    """16 bones: Root, Body, Head, Core, Crest, Tail1..3, Fin_L/R_1..3, WingBack_L/R."""
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sx, sy = float(mx[0] - mn[0]), float(mx[1] - mn[1])
    y_front = float(mn[1])
    y_back = float(mx[1])
    # Main wide body sits in front half (-Y side)
    core = co[np.abs(co[:, 0]) < 0.16 * sx]
    zc = float(np.median(core[:, 2])) if len(core) > 10 else zmin + 0.50 * h
    yb = y_front + 0.34 * sy

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.12 * h), False),
        ("Body", "Root", (0, yb, zc), (0, yb - 0.10 * sy, zc), True),
        ("Head", "Body", (0, yb - 0.10 * sy, zc), (0, y_front + 0.04 * sy, zc - 0.05 * h), True),
        ("Core", "Body", (0, yb, zc), (0, yb + 0.08 * sy, zc + 0.06 * h), True),
        ("Crest", "Body", (0, yb - 0.04 * sy, zc + 0.06 * h), (0, yb, zmin + 0.88 * h), True),
        ("Tail1", "Body", (0, yb + 0.08 * sy, zc), (0, yb + 0.28 * sy, zc - 0.05 * h), True),
        ("Tail2", "Tail1", (0, yb + 0.28 * sy, zc - 0.05 * h), (0, y_back - 0.18 * sy, zc - 0.08 * h), True),
        ("Tail3", "Tail2", (0, y_back - 0.18 * sy, zc - 0.08 * h), (0, y_back - 0.02 * sy, zc - 0.08 * h), True),
    ]
    for side, s in [("L", 1.0), ("R", -1.0)]:
        # Measure wing heights at 3 lateral stations
        def wz_at(x_lo, x_hi):
            b = co[(np.abs(co[:, 0]) >= x_lo) & (np.abs(co[:, 0]) <= x_hi) & (co[:, 0] * s > 0)]
            return float(np.median(b[:, 2])) if len(b) > 5 else zc
        w1 = wz_at(0.12 * sx, 0.25 * sx)
        w2 = wz_at(0.25 * sx, 0.38 * sx)
        w3 = wz_at(0.38 * sx, 0.50 * sx)
        bones.append((f"Fin_{side}_1", "Body", (s * 0.10 * sx, yb - 0.06 * sy, zc), (s * 0.24 * sx, yb - 0.02 * sy, w1), True))
        bones.append((f"Fin_{side}_2", f"Fin_{side}_1", (s * 0.24 * sx, yb - 0.02 * sy, w1), (s * 0.37 * sx, yb + 0.02 * sy, w2), True))
        bones.append((f"Fin_{side}_3", f"Fin_{side}_2", (s * 0.37 * sx, yb + 0.02 * sy, w2), (s * 0.48 * sx, yb + 0.06 * sy, w3), True))
        bones.append((f"WingBack_{side}", f"Fin_{side}_1", (s * 0.14 * sx, yb + 0.06 * sy, zc), (s * 0.28 * sx, yb + 0.20 * sy, zc - 0.06 * h), True))

    core_x = 0.14 * sx

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]
        is_l = x > core_x
        is_r = x < -core_x
        is_core = (~is_l) & (~is_r)
        for j, bn in enumerate(b_names):
            if bn.startswith("Fin_L") or bn == "WingBack_L":
                m[:, j] = is_l
            elif bn.startswith("Fin_R") or bn == "WingBack_R":
                m[:, j] = is_r
            elif bn.startswith("Tail"):
                m[:, j] = is_core & (y >= yb + 0.04 * sy)
            elif bn == "Head":
                m[:, j] = is_core & (y <= yb - 0.04 * sy)
            else:
                m[:, j] = is_core & (y <= yb + 0.16 * sy)
        return m

    s_base = 0.10 * sx
    return bones, mask_fn, {"Tail2": s_base * 1.2, "Tail3": s_base * 1.3, "Body": s_base * 1.3}, s_base, {"pelvis_z": zc, "cx": 0.0, "cy": yb}


def build_cephalopod_rig(co, h):
    """18 bones: Root, Mantle, MantleTop, Head, Crown, EyeCore + 6 radial tentacle chains x 2."""
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sx, sy = float(mx[0] - mn[0]), float(mx[1] - mn[1])
    z_split = zmin + 0.48 * h
    up = co[co[:, 2] >= z_split]
    cx = float(np.median(up[:, 0])) if len(up) > 10 else 0.0
    cy = float(np.median(up[:, 1])) if len(up) > 10 else 0.0
    r_max = 0.45 * max(sx, sy)

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.10 * h), False),
        ("Mantle", "Root", (cx, cy, z_split), (cx, cy, zmin + 0.72 * h), True),
        ("MantleTop", "Mantle", (cx, cy, zmin + 0.72 * h), (cx, cy, zmin + 0.90 * h), True),
        ("Crown", "MantleTop", (cx, cy, zmin + 0.90 * h), (cx, cy, zmin + 0.98 * h), True),
        ("Head", "Mantle", (cx, cy, z_split), (cx, cy - 0.10 * sy, zmin + 0.56 * h), True),
        ("EyeCore", "Head", (cx, cy - 0.08 * sy, zmin + 0.55 * h), (cx, cy - 0.24 * sy, zmin + 0.55 * h), True),
    ]
    low = co[co[:, 2] < z_split]
    lcx = float(np.median(low[:, 0])) if len(low) > 10 else cx
    lcy = float(np.median(low[:, 1])) if len(low) > 10 else cy

    for i in range(6):
        ang = math.radians(i * 60.0 + 30.0)
        dx, dy = math.cos(ang), math.sin(ang)
        bones.append((f"Tent_{i}_Up", "Head", (lcx + 0.12 * r_max * dx, lcy + 0.12 * r_max * dy, z_split),
                      (lcx + 0.55 * r_max * dx, lcy + 0.55 * r_max * dy, zmin + 0.24 * h), True))
        bones.append((f"Tent_{i}_Low", f"Tent_{i}_Up", (lcx + 0.55 * r_max * dx, lcy + 0.55 * r_max * dy, zmin + 0.24 * h),
                      (lcx + 0.88 * r_max * dx, lcy + 0.88 * r_max * dy, zmin + 0.03 * h), True))

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]
        is_up = z >= z_split
        ang = (np.degrees(np.arctan2(y - lcy, x - lcx)) + 360.0) % 360.0
        for j, bn in enumerate(b_names):
            if bn in ("Mantle", "MantleTop", "Crown"):
                m[:, j] = is_up
            elif bn in ("Head", "EyeCore"):
                m[:, j] = (z >= z_split - 0.10 * h) & (z <= zmin + 0.72 * h)
            elif bn.startswith("Tent_"):
                idx = int(bn.split("_")[1])
                c_ang = (idx * 60.0 + 30.0) % 360.0
                diff = np.abs(((ang - c_ang + 180.0) % 360.0) - 180.0)
                m[:, j] = (~is_up) & (diff <= 38.0)
        return m

    s_base = 0.095 * h
    return bones, mask_fn, {"Mantle": s_base * 1.4, "MantleTop": s_base * 1.3}, s_base, {"pelvis_z": z_split, "cx": cx, "cy": cy}


def build_serpent_dragon_rig(co, h):
    """16 bones: Root, Head, Jaw, Crest, Neck, Seg1..Seg8, Tail1..3 fitted to real Z-band centroids."""
    zmin = float(co[:, 2].min())
    # Sample 13 vertical spine nodes from bottom coil (Tail3) -> top (Head)
    z_levels = np.linspace(zmin + 0.04 * h, zmin + 0.94 * h, 14)
    nodes = []
    for i in range(14):
        zlo = z_levels[max(0, i - 1)]
        zhi = z_levels[min(13, i + 1)]
        b = co[band_mask(co, zlo, zhi)]
        nodes.append(safe_centroid(b, (0.0, 0.0, float(z_levels[i]))))

    # Build chain from Tail3 (0) -> ... -> Head (13) rooted cleanly at mid-lower body?
    # Better: Root -> Seg5 -> up to Neck/Head, down to Tail! That gives super natural rearing & S-wave!
    # Keep hierarchy clean linear: Root -> Tail3 -> Tail2 -> Tail1 -> Seg8..Seg1 -> Neck -> Head -> Jaw/Crest
    chain_names = ["Tail3", "Tail2", "Tail1", "Seg8", "Seg7", "Seg6", "Seg5", "Seg4", "Seg3", "Seg2", "Seg1", "Neck", "Head"]
    bones = [("Root", None, (0, 0, zmin), (0, 0, zmin + 0.14 * h), False)]
    parent = "Root"
    for i, nm in enumerate(chain_names):
        p0 = nodes[i]
        p1 = nodes[min(13, i + 1)]
        if i == len(chain_names) - 1:
            p1 = p0 + np.array([0.0, -0.14 * h, 0.04 * h], dtype=np.float32)
        bones.append((nm, parent, tuple(p0), tuple(p1), True))
        parent = nm

    hc = nodes[12]
    bones.append(("Jaw", "Head", (hc[0], hc[1] - 0.02 * h, hc[2] - 0.04 * h), (hc[0], hc[1] - 0.16 * h, hc[2] - 0.07 * h), True))
    bones.append(("Crest", "Head", (hc[0], hc[1] + 0.04 * h, hc[2] + 0.04 * h), (hc[0], hc[1] + 0.12 * h, min(zmin + h, hc[2] + 0.14 * h)), True))

    name_to_idx = {nm: i for i, nm in enumerate(chain_names)}

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        z = pts[:, 2]
        # Each vertex blends strictly along adjacent Z bands!
        z_norm = np.clip((z - zmin) / max(1e-4, h), 0.0, 1.0) * 12.0
        for j, bn in enumerate(b_names):
            if bn in name_to_idx:
                idx = float(name_to_idx[bn])
                m[:, j] = (np.abs(z_norm - idx) <= 1.65)
            elif bn in ("Jaw", "Crest"):
                m[:, j] = z_norm >= 10.2
        return m

    s_base = 0.11 * h
    return bones, mask_fn, {"Head": s_base * 1.25, "Jaw": s_base * 0.9, "Crest": s_base * 0.9}, s_base, {"pelvis_z": float(nodes[5][2]), "cx": 0.0, "cy": 0.0}


def build_mech_walker_rig(co, h):
    """12 bones: Root, Chassis, TurretYaw, BarrelPitch + 4 articulated walker legs (FL, FR, BL, BR) x 2."""
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sx, sy = float(mx[0] - mn[0]), float(mx[1] - mn[1])

    z_chassis = zmin + 0.48 * h
    z_turret = zmin + 0.68 * h
    y_front = float(mn[1])

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.12 * h), False),
        ("Chassis", "Root", (0, 0, z_chassis), (0, 0, z_turret), True),
        ("TurretYaw", "Chassis", (0, 0, z_turret), (0, 0, zmin + 0.88 * h), True),
        ("BarrelPitch", "TurretYaw", (0, -0.08 * sy, zmin + 0.80 * h), (0, y_front * 0.92, zmin + 0.82 * h), True),
    ]
    # 4 legs in exact quadrants (FL: +X/-Y, FR: -X/-Y, BL: +X/+Y, BR: -X/+Y)
    quads = [("FL", 1.0, -1.0), ("FR", -1.0, -1.0), ("BL", 1.0, 1.0), ("BR", -1.0, 1.0)]
    for tag, sx_s, sy_s in quads:
        bones.append((f"Leg_{tag}_Up", "Chassis", (sx_s * 0.16 * sx, sy_s * 0.16 * sy, z_chassis),
                      (sx_s * 0.34 * sx, sy_s * 0.34 * sy, zmin + 0.28 * h), True))
        bones.append((f"Leg_{tag}_Low", f"Leg_{tag}_Up", (sx_s * 0.34 * sx, sy_s * 0.34 * sy, zmin + 0.28 * h),
                      (sx_s * 0.44 * sx, sy_s * 0.44 * sy, zmin + 0.02 * h), True))

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]
        r = np.hypot(x / max(0.1, sx), y / max(0.1, sy))
        is_barrel = (z >= zmin + 0.64 * h) & (y < -0.18 * sy) & (np.abs(x) < 0.26 * sx)
        is_turret = (z >= z_turret - 0.06 * h) & (~is_barrel)
        is_chassis = (z >= zmin + 0.36 * h) & (z < z_turret + 0.04 * h) & (r < 0.32)
        is_leg = (~is_barrel) & (~is_turret) & (~is_chassis)

        for j, bn in enumerate(b_names):
            if bn == "BarrelPitch":
                m[:, j] = is_barrel
            elif bn == "TurretYaw":
                m[:, j] = is_turret
            elif bn == "Chassis":
                m[:, j] = is_chassis
            elif bn.startswith("Leg_FL"):
                m[:, j] = is_leg & (x >= 0.0) & (y < 0.0)
            elif bn.startswith("Leg_FR"):
                m[:, j] = is_leg & (x < 0.0) & (y < 0.0)
            elif bn.startswith("Leg_BL"):
                m[:, j] = is_leg & (x >= 0.0) & (y >= 0.0)
            elif bn.startswith("Leg_BR"):
                m[:, j] = is_leg & (x < 0.0) & (y >= 0.0)
        return m

    s_base = 0.12 * h
    return bones, mask_fn, {"BarrelPitch": s_base * 1.4, "TurretYaw": s_base * 1.35, "Chassis": s_base * 1.35}, s_base, {"pelvis_z": z_chassis, "cx": 0.0, "cy": 0.0}


def build_mech_drone_rig(co, h):
    """10 bones: Root, Hull, Fin_L/R, Thruster_L/R, Weapon_L/R, Sensor, CorePulse."""
    zmin = float(co[:, 2].min())
    mn, mx = co.min(axis=0), co.max(axis=0)
    sx, sy = float(mx[0] - mn[0]), float(mx[1] - mn[1])
    zc = zmin + 0.50 * h

    bones = [
        ("Root", None, (0, 0, zmin), (0, 0, zmin + 0.10 * h), False),
        ("Hull", "Root", (0, 0, zc), (0, -0.14 * sy, zc), True),
        ("CorePulse", "Hull", (0, 0, zc), (0, 0, zc + 0.18 * h), True),
        ("Sensor", "Hull", (0, -0.18 * sy, zc), (0, -0.44 * sy, zc), True),
        ("Fin_L", "Hull", (0.18 * sx, 0, zc), (0.46 * sx, 0.04 * sy, zc + 0.06 * h), True),
        ("Fin_R", "Hull", (-0.18 * sx, 0, zc), (-0.46 * sx, 0.04 * sy, zc + 0.06 * h), True),
        ("Thruster_L", "Hull", (0.14 * sx, 0.18 * sy, zc), (0.24 * sx, 0.44 * sy, zc), True),
        ("Thruster_R", "Hull", (-0.14 * sx, 0.18 * sy, zc), (-0.24 * sx, 0.44 * sy, zc), True),
        ("Weapon_L", "Hull", (0.14 * sx, -0.16 * sy, zc - 0.10 * h), (0.22 * sx, -0.40 * sy, zc - 0.12 * h), True),
        ("Weapon_R", "Hull", (-0.14 * sx, -0.16 * sy, zc - 0.10 * h), (-0.22 * sx, -0.40 * sy, zc - 0.12 * h), True),
    ]

    def mask_fn(pts, b_names):
        n, b = len(pts), len(b_names)
        m = np.zeros((n, b), dtype=np.float32)
        x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]
        for j, bn in enumerate(b_names):
            if bn == "Hull":
                m[:, j] = (np.abs(x) <= 0.28 * sx) & (np.abs(y) <= 0.28 * sy)
            elif bn == "CorePulse":
                m[:, j] = (np.abs(x) <= 0.18 * sx) & (np.abs(y) <= 0.18 * sy) & (z >= zc - 0.12 * h)
            elif bn == "Sensor":
                m[:, j] = (np.abs(x) <= 0.22 * sx) & (y < -0.10 * sy)
            elif bn == "Fin_L":
                m[:, j] = (x > 0.10 * sx)
            elif bn == "Fin_R":
                m[:, j] = (x < -0.10 * sx)
            elif bn == "Thruster_L":
                m[:, j] = (x >= 0.0) & (y > 0.08 * sy)
            elif bn == "Thruster_R":
                m[:, j] = (x < 0.0) & (y > 0.08 * sy)
            elif bn == "Weapon_L":
                m[:, j] = (x >= 0.0) & (y < -0.06 * sy) & (z < zc + 0.06 * h)
            elif bn == "Weapon_R":
                m[:, j] = (x < 0.0) & (y < -0.06 * sy) & (z < zc + 0.06 * h)
        return m

    s_base = 0.13 * max(sx, sy, h)
    return bones, mask_fn, {"Hull": s_base * 1.4, "Fin_L": s_base * 1.3, "Fin_R": s_base * 1.3}, s_base, {"pelvis_z": zc, "cx": 0.0, "cy": 0.0}


def build_rig_for_family(family, mesh_obj, orig_h, model_id=""):
    co = get_verts_np(mesh_obj)
    if family == "HUMANOID":
        return build_humanoid_rig(co, orig_h, heavy=False, model_id=model_id, mesh_obj=mesh_obj)
    if family == "HEAVY_MECH":
        return build_humanoid_rig(co, orig_h, heavy=True, model_id=model_id, mesh_obj=mesh_obj)
    if family == "QUADRUPED":
        return build_quadruped_rig(co, orig_h)
    if family == "WINGED_BEAST":
        return build_winged_beast_rig(co, orig_h)
    if family == "ARACHNID":
        return build_arachnid_rig(co, orig_h)
    if family == "ARACHNID_CENTAUR":
        return build_arachnid_centaur_rig(co, orig_h, mesh_obj=mesh_obj)
    if family == "SERPENT_MANTA":
        return build_serpent_manta_rig(co, orig_h)
    if family == "CEPHALOPOD":
        return build_cephalopod_rig(co, orig_h)
    if family == "SERPENT_DRAGON":
        return build_serpent_dragon_rig(co, orig_h)
    if family == "MECH_WALKER":
        return build_mech_walker_rig(co, orig_h)
    if family == "MECH_DRONE":
        return build_mech_drone_rig(co, orig_h)
    raise ValueError(f"Unknown family: {family}")


# ---------------------------------------------------------------------------
# All 47 Individualized Choreography Style Profiles
# ---------------------------------------------------------------------------
# Every style specifies distinct silhouette rhythm, weapon hand, attack arc,
# skill burst, speed/cadence, lean, bob, and death collapse!
STYLE_PROFILES = {
    # Generals (6)
    "kralox_furnace_titan":    dict(archetype="slam_heavy",   hand="R", bob=0.04, lean=10, atk_arc=68, stride=24, idle_sway=4,  death_roll=18, death_pitch=82),
    "malakor_sovereign":       dict(archetype="command_cast", hand="R", bob=0.03, lean=6,  atk_arc=58, stride=26, idle_sway=3,  death_roll=-12, death_pitch=78),
    "morthael_staff_priest":   dict(archetype="staff_cast",   hand="R", bob=0.03, lean=4,  atk_arc=52, stride=22, idle_sway=5,  death_roll=22, death_pitch=76),
    "nyxara_eclipse_mage":     dict(archetype="staff_cast",   hand="L", bob=0.04, lean=5,  atk_arc=50, stride=24, idle_sway=6,  death_roll=-20, death_pitch=75),
    "vorath_greatsword":       dict(archetype="greatsword",   hand="R", bob=0.035,lean=10, atk_arc=74, stride=28, idle_sway=4,  death_roll=14, death_pitch=82),
    "zephyra_phase_assassin":  dict(archetype="dual_dagger",  hand="B", bob=0.05, lean=14, atk_arc=64, stride=38, idle_sway=7,  death_roll=28, death_pitch=80),
    # Archon infantry & void (12 humanoid/heavy)
    "acolyte_frenzy_melee":    dict(archetype="frenzy_slash", hand="B", bob=0.045,lean=14, atk_arc=66, stride=34, idle_sway=6,  death_roll=-16, death_pitch=80),
    "bombardier_mortar":       dict(archetype="mortar_heavy", hand="R", bob=0.03, lean=8,  atk_arc=46, stride=22, idle_sway=3,  death_roll=12, death_pitch=80),
    "marksman_rifle":          dict(archetype="rifle_aim",    hand="R", bob=0.025,lean=6,  atk_arc=26, stride=28, idle_sway=2.5,death_roll=-18, death_pitch=78),
    "stalker_dual_dagger":     dict(archetype="dual_dagger",  hand="B", bob=0.05, lean=16, atk_arc=62, stride=36, idle_sway=6,  death_roll=24, death_pitch=82),
    "templar_sword_shield":    dict(archetype="sword_shield", hand="R", bob=0.03, lean=7,  atk_arc=62, stride=26, idle_sway=3,  death_roll=10, death_pitch=80),
    "warlock_healer":          dict(archetype="staff_cast",   hand="R", bob=0.035,lean=4,  atk_arc=46, stride=24, idle_sway=5,  death_roll=-14, death_pitch=76),
    "archon_harvester_drill":  dict(archetype="drill_heavy",  hand="R", bob=0.035,lean=12, atk_arc=56, stride=22, idle_sway=4,  death_roll=16, death_pitch=82),
    "void_arcanist_plasma":    dict(archetype="staff_cast",   hand="B", bob=0.04, lean=5,  atk_arc=52, stride=24, idle_sway=5.5,death_roll=-22, death_pitch=76),
    "void_specter_ranged":     dict(archetype="rifle_aim",    hand="R", bob=0.035,lean=8,  atk_arc=30, stride=28, idle_sway=4,  death_roll=20, death_pitch=76),
    "void_holo_duelist":       dict(archetype="dual_dagger",  hand="R", bob=0.045,lean=12, atk_arc=68, stride=34, idle_sway=6,  death_roll=-24, death_pitch=80),
    "void_raider_melee":       dict(archetype="greatsword",   hand="R", bob=0.04, lean=12, atk_arc=70, stride=32, idle_sway=5,  death_roll=18, death_pitch=82),
    "void_weaver_healer":      dict(archetype="staff_cast",   hand="L", bob=0.04, lean=3,  atk_arc=44, stride=22, idle_sway=6,  death_roll=-15, death_pitch=76),
    # ANU / Exp humanoid & heavy
    "anu_stealth_blade":       dict(archetype="dual_dagger",  hand="B", bob=0.045,lean=16, atk_arc=65, stride=36, idle_sway=5,  death_roll=26, death_pitch=80),
    "exp_harvester_golem":     dict(archetype="drill_heavy",  hand="B", bob=0.03, lean=10, atk_arc=58, stride=20, idle_sway=3.5,death_roll=14, death_pitch=82),
    # Conquest humanoid & heavy
    "cq04_fungal_walker":      dict(archetype="slam_heavy",   hand="B", bob=0.035,lean=8,  atk_arc=50, stride=22, idle_sway=5,  death_roll=84, death_pitch=14),
    "cq06_blade_chameleon":    dict(archetype="frenzy_slash", hand="R", bob=0.04, lean=10, atk_arc=56, stride=24, idle_sway=5,  death_roll=18, death_pitch=78),
    "cq07_thousand_eye_watcher":dict(archetype="staff_cast",  hand="B", bob=0.03, lean=4,  atk_arc=42, stride=20, idle_sway=4,  death_roll=-18, death_pitch=78),
    "cq09_miner_rat":          dict(archetype="frenzy_slash", hand="R", bob=0.045,lean=12, atk_arc=54, stride=26, idle_sway=6,  death_roll=22, death_pitch=80),
    "cq11_swamp_squid_colossus":dict(archetype="slam_heavy",  hand="B", bob=0.03, lean=8,  atk_arc=50, stride=18, idle_sway=4,  death_roll=-16, death_pitch=80),
    "cq13_iron_ogre":          dict(archetype="slam_heavy",   hand="R", bob=0.035,lean=9,  atk_arc=58, stride=20, idle_sway=4,  death_roll=16, death_pitch=80),
    "cq15_drill_titan_boss":   dict(archetype="drill_heavy",  hand="B", bob=0.03, lean=9,  atk_arc=50, stride=18, idle_sway=3.5,death_roll=12, death_pitch=82),
    # Quadrupeds (4)
    "volatile_spore_beast":    dict(archetype="quad_spore",   bob=0.06, stride=28, leap=0.14, gore=38, death_roll=76),
    "cq01_crystal_hare":       dict(archetype="quad_hop",     bob=0.09, stride=36, leap=0.22, gore=32, death_roll=78),
    "cq05_slag_hyena":         dict(archetype="quad_prowl",   bob=0.05, stride=34, leap=0.16, gore=42, death_roll=-78),
    "cq08_basalt_bison":       dict(archetype="quad_charge",  bob=0.04, stride=26, leap=0.10, gore=54, death_roll=74),
    # Winged beasts (3)
    "cq03_sludge_bat":         dict(archetype="wing_bat",     flap=34, hover=0.09, dive=24, death_pitch=80),
    "cq10_ionic_wyvern":       dict(archetype="wing_wyvern",  flap=28, hover=0.07, dive=28, death_pitch=78),
    "cq14_elemental_manticore":dict(archetype="wing_manticore",flap=24,hover=0.05, dive=26, death_pitch=78),
    # Arachnid & Centaur (2)
    "cq02_smith_mite":         dict(archetype="spider_tripod", scurry=24, lunge=0.10, death_roll=80),
    "cq12_spider_centaur":     dict(archetype="centaur_slash", scurry=22, atk_arc=54, death_roll=75),
    # Serpent manta (1) — settle FLAT on belly (never stand vertically on wingtip!)
    "cq16_void_manta":         dict(archetype="manta_glide",   wave=22, bob=0.08, death_roll=0, death_pitch=4),
    # Cephalopod (1)
    "cq17_eclipse_cephalopod": dict(archetype="ceph_crown",    pulse_amp=0.08, flare=28, death_pitch=78),
    # Serpent dragon (1)
    "cq18_stellar_dragon_serpent":dict(archetype="serpent_wave", wave=18, rear=26, death_roll=72),
    # Walkers (2)
    "archon_flak_walker":      dict(archetype="walker_flak",   recoil=0.07, turret_sw=24, stride=22, death_pitch=48),
    "exp_spider_walker":       dict(archetype="walker_spider", recoil=0.05, turret_sw=18, stride=26, death_pitch=52),
    # Drones / Ships (6)
    "siphon_frigate_ship":     dict(archetype="drone_heavy",   bank=12, hover=0.08, scan=14, death_roll=55),
    "harpoon_corvette_ship":   dict(archetype="drone_agile",   bank=18, hover=0.09, scan=18, death_roll=-62),
    "wraith_fighter_ship":     dict(archetype="drone_fighter", bank=26, hover=0.10, scan=22, death_roll=68),
    "void_harvester_drone":    dict(archetype="drone_heavy",   bank=14, hover=0.07, scan=16, death_roll=-12, death_pitch=8),
    "anu_detector_probe":      dict(archetype="drone_probe",   bank=16, hover=0.10, scan=28, death_roll=52),
    "exp_harvester_drone":     dict(archetype="drone_probe",   bank=15, hover=0.08, scan=22, death_roll=-54),
}


# ---------------------------------------------------------------------------
# Pose Helpers
# ---------------------------------------------------------------------------
def reset_all_pose(pb_map):
    for pb in pb_map.values():
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def world_rot_bone(pb, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    if pb is None:
        return
    # Clamp single-axis safety for extreme twist prevention on non-death caller
    r_world = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), "XYZ").to_matrix()
    rest3 = pb.bone.matrix_local.to_3x3()
    r_local = rest3.inverted() @ r_world @ rest3
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = r_local.to_euler("XYZ")


def world_loc_bone(pb, dx=0.0, dy=0.0, dz=0.0):
    if pb is None:
        return
    rest3 = pb.bone.matrix_local.to_3x3()
    pb.location = rest3.inverted() @ Vector((dx, dy, dz))


def apply_pose(family, style, clip_name, u, pb_map, orig_h, death_dz_override=None):
    """Apply individualized pose at normalized clip time u in [0,1]. Never moves Root XY during Walk/Idle."""
    reset_all_pose(pb_map)
    two_pi = 2.0 * math.pi
    wr = lambda n, x=0.0, y=0.0, z=0.0: world_rot_bone(pb_map.get(n), x, y, z)
    wl = lambda n, x=0.0, y=0.0, z=0.0: world_loc_bone(pb_map.get(n), x, y, z)
    ws = lambda n, sx=1.0, sy=1.0, sz=1.0: setattr(pb_map[n], "scale", Vector((sx, sy, sz))) if n in pb_map else None
    sp = STYLE_PROFILES.get(style, {})
    s1 = math.sin(two_pi * u)
    c1 = math.cos(two_pi * u)
    s2 = math.sin(two_pi * 2.0 * u)

    # ===== HUMANOID & HEAVY_MECH =====
    if family in ("HUMANOID", "HEAVY_MECH"):
        arch = sp.get("archetype", "greatsword")
        bob = sp.get("bob", 0.035) * orig_h
        lean = sp.get("lean", 8.0)
        atk_arc = min(64.0, sp.get("atk_arc", 56.0))
        stride = min(26.0, sp.get("stride", 24.0))
        sway = sp.get("idle_sway", 4.0)
        hand = sp.get("hand", "R")
        d_roll = sp.get("death_roll", 14.0)
        d_pitch = sp.get("death_pitch", 80.0)
        is_robed_style = style in (
            "nyxara_eclipse_mage", "morthael_staff_priest", "warlock_healer",
            "void_arcanist_plasma", "void_specter_ranged", "void_weaver_healer",
        )
        is_heavy_skill = style in (
            "kralox_furnace_titan", "cq15_drill_titan_boss", "exp_harvester_golem",
            "cq11_swamp_squid_colossus", "cq06_blade_chameleon", "cq07_thousand_eye_watcher",
            "archon_harvester_drill", "bombardier_mortar", "cq09_miner_rat",
        )
        leg_scale = 0.35 if is_robed_style else 1.0
        skill_arm = 42.0 if is_heavy_skill else 50.0
        skill2_arm = 54.0 if is_heavy_skill else 62.0

        # Pick active arms
        use_r = hand in ("R", "B")
        use_l = hand in ("L", "B")

        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0, 0, -0.16 * orig_h * (1 - e) + 0.025 * orig_h * pop)
            wr("Spine", 16 * (1 - e), 0, 0)
            wr("Chest", 10 * (1 - e) - 8 * pop, 0, 0)
            wr("Head", -14 * (1 - e), 0, 0)
            wr("UpperArm_L", -24 * (1 - e) - 18 * pop, -12 * pop, 0)
            wr("UpperArm_R", -24 * (1 - e) - 18 * pop, 12 * pop, 0)
            wr("Thigh_L", -22 * leg_scale * (1 - e), 0, 0)
            wr("Thigh_R", -22 * leg_scale * (1 - e), 0, 0)
            wr("Shin_L", 26 * leg_scale * (1 - e), 0, 0)
            wr("Shin_R", 26 * leg_scale * (1 - e), 0, 0)
        elif clip_name == "Idle":
            wl("Pelvis", 0, 0, bob * 0.40 * s1)
            wr("Spine", sway * 0.5 * s1, sway * 0.30 * c1, sway * 0.35 * s1)
            wr("Chest", sway * 0.60 * s1, -sway * 0.25 * c1, sway * 0.30 * s1)
            wr("Head", -sway * 0.45 * s1, 0, sway * 0.75 * s1)
            if arch == "rifle_aim":
                wr("UpperArm_R", -22 + 2.0 * s1, 8, 0)
                wr("ForeArm_R", -18 + 2.0 * s1, 0, 0)
                wr("UpperArm_L", -26 + 2.0 * s1, -8, 0)
                wr("ForeArm_L", -22, 0, 0)
            elif arch == "sword_shield":
                wr("UpperArm_L", -18 + 2.0 * s1, -10, 0)
                wr("ForeArm_L", -24, 0, 0)
                wr("UpperArm_R", -10 + 2.5 * s1, 10, 0)
                wr("ForeArm_R", -16 + 2.5 * s1, 0, 0)
            elif arch == "staff_cast":
                wr("UpperArm_R" if use_r else "UpperArm_L", -18 + 3.0 * s1, 8 if use_r else -8, 0)
                wr("ForeArm_R" if use_r else "ForeArm_L", -20 + 2.5 * s1, 0, 0)
                wr("UpperArm_L" if use_r else "UpperArm_R", -6 - 2.5 * s1, -8 if use_r else 8, 0)
            else:
                wr("UpperArm_L", 3 + 3.0 * s1, -6 - 1.5 * s1, 0)
                wr("UpperArm_R", 3 - 3.0 * s1, 6 + 1.5 * s1, 0)
                wr("ForeArm_L", -12 + 2.5 * s1, 0, 0)
                wr("ForeArm_R", -12 - 2.5 * s1, 0, 0)
        elif clip_name == "Walk":
            wl("Pelvis", 0, 0, bob * abs(s1))
            wr("Pelvis", lean * 0.35 + 2.5 * s2, 3.0 * s1, 4.5 * s1)
            wr("Spine", lean * 0.45, -2.0 * s1, -5.0 * s1)
            wr("Chest", lean * 0.25, 0, -3.5 * s1)
            wr("Head", -lean * 0.65, 0, 3.5 * s1)
            # Opposite leg/arm swing (strictly in-place; gentle for robed humanoids!)
            wr("Thigh_L", stride * leg_scale * s1, 0, 0)
            wr("Shin_L", max(0.0, -c1) * stride * 0.78 * leg_scale, 0, 0)
            wr("Foot_L", -max(0.0, -c1) * 12 * leg_scale, 0, 0)
            wr("Thigh_R", -stride * leg_scale * s1, 0, 0)
            wr("Shin_R", max(0.0, c1) * stride * 0.78 * leg_scale, 0, 0)
            wr("Foot_R", -max(0.0, c1) * 12 * leg_scale, 0, 0)
            arm_sw = stride * (0.42 if arch in ("rifle_aim", "mortar_heavy", "staff_cast") else 0.65)
            wr("UpperArm_L", -arm_sw * s1 + (-16 if arch == "sword_shield" else 0), -6, 0)
            wr("ForeArm_L", -14 - max(0.0, s1) * 12, 0, 0)
            wr("UpperArm_R", arm_sw * s1 + (-18 if arch == "rifle_aim" else 0), 6, 0)
            wr("ForeArm_R", -14 - max(0.0, -s1) * 12, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0, -0.045 * orig_h * max(0.0, a), -0.02 * orig_h * abs(a))
            wr("Spine", 14 * a, 0, (14 if use_r else -14) * a)
            wr("Chest", 12 * a, 0, (12 if use_r else -12) * a)
            wr("Head", -10 * a, 0, -8 * a)
            if arch == "rifle_aim":
                wr("UpperArm_R", -30 + 12 * snap, 8, 0)
                wr("ForeArm_R", -20 + 14 * snap, 0, 0)
                wr("UpperArm_L", -34 + 10 * snap, -10, 0)
                wr("Spine", -10 * snap, 0, 0)
            elif arch == "staff_cast":
                s_nm = "R" if use_r else "L"
                sg = 1.0 if s_nm == "R" else -1.0
                wr(f"UpperArm_{s_nm}", -48 * max(0.0, a) - 14 * abs(min(0.0, a)), sg * 12, 0)
                wr(f"ForeArm_{s_nm}", -24 * snap, 0, 0)
                wr("Chest", 10 * a - 10 * max(0.0, -a), 0, 0)
            elif arch == "drill_heavy":
                wr("UpperArm_R", -50 * max(0.0, a) + 16 * min(0.0, a), 10, 0)
                wr("ForeArm_R", -18 * snap, 14 * math.sin(u * 8 * math.pi) * snap, 0)
                if use_l:
                    wr("UpperArm_L", -44 * max(0.0, a), -10, 0)
            else:
                if use_r:
                    wr("UpperArm_R", -atk_arc * a, 14 * abs(a), 0)
                    wr("ForeArm_R", -26 * max(0.0, a), 0, 0)
                if use_l:
                    alt = -atk_arc * a * (0.7 if arch == "sword_shield" else 1.0)
                    wr("UpperArm_L", alt, -14 * abs(a), 0)
                    wr("ForeArm_L", -24 * max(0.0, a), 0, 0)
            wr("Thigh_L", -14 * leg_scale * max(0.0, a), 0, 0)
            wr("Thigh_R", 12 * leg_scale * max(0.0, a), 0, 0)
        elif clip_name == "Skill":
            wind = pulse(u, 0.24, 0.22)
            burst = pulse(u, 0.56, 0.24)
            wl("Pelvis", 0, -0.035 * orig_h * burst, -0.04 * orig_h * wind + 0.05 * orig_h * burst)
            wr("Spine", 12 * wind - 16 * burst, 0, 12 * s1)
            wr("Chest", 14 * wind - 18 * burst, 0, -10 * s1)
            wr("Head", -12 * burst, 0, 0)
            # Outward flare: L uses negative ry (+X), R uses positive ry (-X)!
            wr("UpperArm_L", -skill_arm * burst + 14 * wind, -14 * burst, 0)
            wr("UpperArm_R", -skill_arm * burst + 14 * wind, 14 * burst, 0)
            wr("ForeArm_L", -22 * burst, 0, 0)
            wr("ForeArm_R", -22 * burst, 0, 0)
            wr("Thigh_L", -12 * leg_scale * burst, 0, 0)
            wr("Thigh_R", 10 * leg_scale * burst, 0, 0)
        elif clip_name == "Skill2":
            wind = pulse(u, 0.22, 0.20)
            apex = pulse(u, 0.48, 0.20)
            slam = pulse(u, 0.72, 0.18)
            if arch in ("staff_cast", "command_cast"):
                wl("Pelvis", 0, 0, 0.08 * orig_h * apex - 0.025 * orig_h * slam)
                wr("Spine", -14 * apex + 14 * slam, 0, 14 * s1)
                wr("UpperArm_L", -skill2_arm * apex - 18 * slam, -16 * apex, 0)
                wr("UpperArm_R", -skill2_arm * apex - 18 * slam, 16 * apex, 0)
            else:
                wl("Pelvis", 0, -0.06 * orig_h * slam, -0.05 * orig_h * wind + 0.10 * orig_h * apex - 0.06 * orig_h * slam)
                wr("Spine", -14 * apex + 22 * slam, 0, 16 * s1)
                wr("Chest", -12 * apex + 18 * slam, 0, -14 * s1)
                wr("UpperArm_L", -skill2_arm * apex + 36 * slam, -14 * apex, 0)
                wr("UpperArm_R", -skill2_arm * apex + 36 * slam, 14 * apex, 0)
                wr("Thigh_L", -18 * leg_scale * apex + 14 * leg_scale * slam, 0, 0)
                wr("Thigh_R", 16 * leg_scale * apex - 12 * leg_scale * slam, 0, 0)
        elif clip_name == "Hit":
            h_p = pulse(u, 0.32, 0.32)
            wl("Pelvis", 0, 0.05 * orig_h * h_p, -0.03 * orig_h * h_p)
            wr("Spine", -18 * h_p, 6 * h_p, -8 * h_p)
            wr("Chest", -14 * h_p, -5 * h_p, 0)
            wr("Head", -20 * h_p, 0, 12 * h_p)
            wr("UpperArm_L", 14 * h_p, -14 * h_p, 0)
            wr("UpperArm_R", 14 * h_p, 14 * h_p, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            stagger = pulse(u, 0.18, 0.18)
            dz = death_dz_override if death_dz_override is not None else -0.38 * orig_h
            wl("Pelvis", 0, 0.05 * orig_h * d, 0.02 * orig_h * stagger + dz * d)
            wr("Pelvis", d_pitch * d, d_roll * d, 6 * d)
            wr("Spine", 8 * d, 0, 0)
            wr("Head", -14 * d, 0, 12 * d)
            wr("UpperArm_L", -24 * d, -22 * d, 0)
            wr("UpperArm_R", -18 * d, 24 * d, 0)
            wr("Thigh_L", -12 * leg_scale * d, -8 * leg_scale * d, 0)
            wr("Thigh_R", -8 * leg_scale * d, 8 * leg_scale * d, 0)

        # Watertight single-mesh robed AI staff/cane holders:
        # Keep lower skirt (<0.42*h) grounded on Pelvis (weight lock above) and clamp staff/cane arm <=12 deg
        # so the fused shaft/hem never tears.
        # Note: nyxara's cane is on R (-X), free casting hand is L (+X).
        # morthael's tall red-orb staff is actually on L (+X), wide sleeve/cloak hem on R (-X),
        # so clamp BOTH R (per spec) and L (actual staff) <=12 deg while driving Chest/Neck/Head expressively.
        if style in ("morthael_staff_priest", "nyxara_eclipse_mage") and clip_name in ("Idle", "Walk", "Attack", "Skill", "Skill2"):
            is_morthael = (style == "morthael_staff_priest")
            if clip_name == "Idle":
                wr("Chest", sway * 0.85 * s1, -sway * 0.35 * c1, sway * 0.55 * s1)
                wr("Neck", -sway * 0.30 * s1, 0, sway * 0.45 * s1)
                wr("Head", -sway * 0.65 * s1, sway * 0.25 * c1, sway * 1.10 * s1)
                wr("UpperArm_R", -3.0 + 2.0 * s1, 3.0, 0)
                wr("ForeArm_R", -4.0 + 1.5 * s1, 0, 0)
                wr("Hand_R", -2.0 + 1.5 * s1, 0, 0)
                if is_morthael:
                    wr("UpperArm_L", -4.0 + 2.0 * s1, -3.0, 0)
                    wr("ForeArm_L", -4.0 + 1.5 * s1, 0, 0)
                    wr("Hand_L", -2.0 + 1.5 * s1, 0, 0)
                else:
                    wr("UpperArm_L", -14.0 - 4.0 * s1, -8.0 - 2.0 * c1, 0)
                    wr("ForeArm_L", -16.0 - 4.0 * s1, 0, 0)
                    wr("Hand_L", -8.0 + 4.0 * c1, 0, 4.0 * s1)
            elif clip_name == "Walk":
                wr("Chest", lean * 0.45, 0, -5.0 * s1)
                wr("Neck", -lean * 0.25, 0, 2.5 * s1)
                wr("Head", -lean * 0.70, 0, 5.0 * s1)
                wr("UpperArm_R", -2.0 + 4.0 * s1, 2.5, 0)
                wr("ForeArm_R", -4.0 - 3.0 * max(0.0, -s1), 0, 0)
                wr("Hand_R", -2.0 + 2.0 * s1, 0, 0)
                if is_morthael:
                    wr("UpperArm_L", -3.0 - 4.0 * s1, -2.5, 0)
                    wr("ForeArm_L", -4.0 - 3.0 * max(0.0, s1), 0, 0)
                    wr("Hand_L", -2.0 - 2.0 * s1, 0, 0)
                else:
                    wr("UpperArm_L", -14.0 - 10.0 * s1, -8.0, 0)
                    wr("ForeArm_L", -18.0 - 6.0 * max(0.0, s1), 0, 0)
                    wr("Hand_L", -6.0 - 5.0 * s1, 0, 0)
            elif clip_name == "Attack":
                a = env_attack(u, 0.28, 0.50, 0.94)
                snap = pulse(u, 0.50, 0.16)
                wr("Spine", 10.0 * a, 0, -10.0 * a)
                wr("Chest", 14.0 * a - 6.0 * snap, 0, -12.0 * a)
                wr("Neck", -6.0 * a, 0, 6.0 * a)
                wr("Head", -12.0 * a + 5.0 * snap, 0, 10.0 * a)
                wr("UpperArm_R", -6.0 * max(0.0, a) + 3.0 * min(0.0, a), 3.0 * abs(a), 0)
                wr("ForeArm_R", -6.0 * snap, 0, 0)
                wr("Hand_R", -4.0 * snap, 0, 0)
                if is_morthael:
                    wr("UpperArm_L", -10.0 * max(0.0, a) + 3.0 * min(0.0, a), -3.0 * abs(a), 0)
                    wr("ForeArm_L", -8.0 * snap, 0, 0)
                    wr("Hand_L", -6.0 * snap, 0, 0)
                else:
                    wr("UpperArm_L", -38.0 * max(0.0, a) - 10.0 * abs(min(0.0, a)), -12.0 * abs(a), 0)
                    wr("ForeArm_L", -24.0 * snap, 0, 0)
                    wr("Hand_L", -14.0 * snap, 0, 8.0 * a)
            elif clip_name == "Skill":
                wind = pulse(u, 0.24, 0.22)
                burst = pulse(u, 0.56, 0.24)
                wr("Spine", 10.0 * wind - 14.0 * burst, 0, -10.0 * s1)
                wr("Chest", 14.0 * wind - 18.0 * burst, 0, 14.0 * s1)
                wr("Neck", 6.0 * wind - 8.0 * burst, 0, -5.0 * s1)
                wr("Head", 8.0 * wind - 16.0 * burst, 0, -10.0 * s1)
                wr("UpperArm_R", -9.0 * burst + 3.0 * wind, 3.0 * burst, 0)
                wr("ForeArm_R", -8.0 * burst, 0, 0)
                wr("Hand_R", -5.0 * burst, 0, 0)
                if is_morthael:
                    wr("UpperArm_L", -10.0 * burst + 3.0 * wind, -3.0 * burst, 0)
                    wr("ForeArm_L", -8.0 * burst, 0, 0)
                    wr("Hand_L", -6.0 * burst, 0, 0)
                else:
                    wr("UpperArm_L", -42.0 * burst + 12.0 * wind, -14.0 * burst, 0)
                    wr("ForeArm_L", -24.0 * burst, 0, 0)
                    wr("Hand_L", -16.0 * burst, 0, 10.0 * burst)
            elif clip_name == "Skill2":
                wind = pulse(u, 0.22, 0.20)
                apex = pulse(u, 0.48, 0.20)
                slam = pulse(u, 0.72, 0.18)
                wr("Spine", -14.0 * apex + 14.0 * slam, 0, 12.0 * s1)
                wr("Chest", -16.0 * apex + 16.0 * slam, 0, -14.0 * s1)
                wr("Neck", -6.0 * apex + 6.0 * slam, 0, 5.0 * s1)
                wr("Head", -14.0 * apex + 12.0 * slam, 0, 10.0 * s1)
                wr("UpperArm_R", -10.0 * apex - 2.0 * slam, 3.0 * apex, 0)
                wr("ForeArm_R", -8.0 * apex, 0, 0)
                wr("Hand_R", -6.0 * apex, 0, 0)
                if is_morthael:
                    wr("UpperArm_L", -10.0 * apex - 2.0 * slam, -3.0 * apex, 0)
                    wr("ForeArm_L", -8.0 * apex, 0, 0)
                    wr("Hand_L", -6.0 * apex, 0, 0)
                else:
                    wr("UpperArm_L", -48.0 * apex - 14.0 * slam, -16.0 * apex, 0)
                    wr("ForeArm_L", -26.0 * apex, 0, 0)
                    wr("Hand_L", -16.0 * apex, 0, 12.0 * apex)
        elif style in ("morthael_staff_priest", "nyxara_eclipse_mage") and clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            wr("UpperArm_R", -8.0 * d, 4.0 * d, 0)
            wr("ForeArm_R", -6.0 * d, 0, 0)
            if style == "morthael_staff_priest":
                wr("UpperArm_L", -8.0 * d, -4.0 * d, 0)
                wr("ForeArm_L", -6.0 * d, 0, 0)

    # ===== QUADRUPED =====
    elif family == "QUADRUPED":
        bob = sp.get("bob", 0.06) * orig_h
        stride = sp.get("stride", 32.0)
        leap = sp.get("leap", 0.16) * orig_h
        gore = sp.get("gore", 40.0)
        d_roll = sp.get("death_roll", 76.0)
        is_hop = sp.get("archetype") == "quad_hop"
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0, 0, -0.22 * orig_h * (1 - e))
            wr("Neck", -20 * (1 - e), 0, 0)
            wr("Tail1", -24 * (1 - e), 0, 0)
        elif clip_name == "Idle":
            wl("Pelvis", 0, 0, bob * 0.25 * s1)
            wr("Spine1", 2.5 * s1, 0, 0)
            wr("Neck", 4 * s1, 0, 6 * s1)
            wr("Ear_L", 6 * s2, 0, 8 * s1)
            wr("Ear_R", -6 * s2, 0, -8 * s1)
            wr("Tail1", 10 * s1, 0, 14 * c1)
            wr("Tail2", 8 * s2, 0, 18 * s1)
        elif clip_name == "Walk":
            if is_hop:
                hop = max(0.0, s1)
                wl("Pelvis", 0, 0, bob * hop)
                wr("Pelvis", -14 * c1, 0, 0)
                wr("FrontL_Up", 34 * hop - 18 * (1 - hop), 0, 0)
                wr("FrontR_Up", 34 * hop - 18 * (1 - hop), 0, 0)
                wr("BackL_Up", -36 * hop + 20 * (1 - hop), 0, 0)
                wr("BackR_Up", -36 * hop + 20 * (1 - hop), 0, 0)
                wr("Tail1", 18 * s1, 0, 0)
            else:
                wl("Pelvis", 0, 0, bob * 0.5 * abs(s1))
                wr("Pelvis", 3 * s2, 4 * s1, 4 * s1)
                wr("FrontL_Up", stride * s1, 0, 0)
                wr("BackR_Up", stride * s1, 0, 0)
                wr("FrontR_Up", -stride * s1, 0, 0)
                wr("BackL_Up", -stride * s1, 0, 0)
                wr("FrontL_Low", -max(0.0, c1) * 24, 0, 0)
                wr("FrontR_Low", -max(0.0, -c1) * 24, 0, 0)
                wr("Tail1", 6 * s2, 0, 16 * s1)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            wl("Pelvis", 0, -0.08 * orig_h * max(0.0, a), leap * 0.45 * pulse(u, 0.46, 0.22))
            wr("Spine2", gore * 0.35 * a, 0, 0)
            wr("Neck", gore * a, 0, 0)
            wr("Head", gore * 0.5 * a, 0, 0)
            wr("FrontL_Up", -28 * a, 0, 0)
            wr("FrontR_Up", -28 * a, 0, 0)
        elif clip_name == "Skill":
            b = pulse(u, 0.50, 0.28)
            wl("Pelvis", 0, 0, leap * b)
            wr("Pelvis", -18 * b, 0, 0)
            wr("Neck", -22 * b, 0, 0)
            wr("Tail1", 28 * b, 0, 0)
        elif clip_name == "Skill2":
            wind = pulse(u, 0.25, 0.22)
            slam = pulse(u, 0.62, 0.22)
            wl("Pelvis", 0, -0.10 * orig_h * slam, -0.06 * orig_h * wind + leap * slam)
            wr("Neck", -28 * wind + gore * slam, 0, 14 * s1)
            wr("FrontL_Up", -38 * slam, 0, 0)
            wr("FrontR_Up", -38 * slam, 0, 0)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wl("Pelvis", 0, 0.06 * orig_h * hp, -0.04 * orig_h * hp)
            wr("Neck", -24 * hp, 10 * hp, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.24 * orig_h
            wl("Pelvis", 0, 0, dz * d)
            wr("Pelvis", 12 * d, d_roll * d, 0)
            wr("Neck", 16 * d, 0, 0)
            wr("Tail1", -16 * d, 0, 0)

    # ===== WINGED_BEAST =====
    elif family == "WINGED_BEAST":
        flap = sp.get("flap", 28.0)
        hover = sp.get("hover", 0.07) * orig_h
        dive = sp.get("dive", 24.0)
        d_pitch = sp.get("death_pitch", 78.0)
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0, 0, -0.20 * orig_h * (1 - e))
            wr("Wing_L_Inner", 0, -45 * (1 - e), 0)
            wr("Wing_R_Inner", 0, 45 * (1 - e), 0)
        elif clip_name == "Idle":
            wl("Pelvis", 0, 0, hover * s1)
            wr("Wing_L_Inner", 0, -flap * 0.55 * s1, 0)
            wr("Wing_L_Mid", 0, -flap * 0.45 * math.sin(two_pi * u - 0.5), 0)
            wr("Wing_R_Inner", 0, flap * 0.55 * s1, 0)
            wr("Wing_R_Mid", 0, flap * 0.45 * math.sin(two_pi * u - 0.5), 0)
            wr("Tail1", 8 * s1, 0, 10 * c1)
            wr("Neck", 5 * s1, 0, 0)
        elif clip_name == "Walk":
            wl("Pelvis", 0, 0, hover * 1.15 * s1)
            wr("Pelvis", 8 + 4 * c1, 0, 0)
            wr("Wing_L_Inner", 0, -flap * s1, 0)
            wr("Wing_L_Mid", 0, -flap * 0.7 * math.sin(two_pi * u - 0.6), 0)
            wr("Wing_R_Inner", 0, flap * s1, 0)
            wr("Wing_R_Mid", 0, flap * 0.7 * math.sin(two_pi * u - 0.6), 0)
            wr("Leg_L_Up", 16 * s1, 0, 0)
            wr("Leg_R_Up", -16 * s1, 0, 0)
            wr("Tail1", 12 * s2, 0, 14 * s1)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            wl("Pelvis", 0, -0.08 * orig_h * max(0.0, a), 0.08 * orig_h * pulse(u, 0.30, 0.22))
            wr("Pelvis", dive * a, 0, 0)
            wr("Jaw", 28 * pulse(u, 0.48, 0.20), 0, 0)
            wr("Wing_L_Inner", 0, -34 * a, 0)
            wr("Wing_R_Inner", 0, 34 * a, 0)
        elif clip_name == "Skill":
            b = pulse(u, 0.50, 0.28)
            wl("Pelvis", 0, 0, 0.14 * orig_h * b)
            wr("Wing_L_Inner", 0, -48 * b, 0)
            wr("Wing_R_Inner", 0, 48 * b, 0)
            wr("Jaw", 34 * b, 0, 0)
            wr("Tail1", 24 * s1, 0, 0)
        elif clip_name == "Skill2":
            b = pulse(u, 0.52, 0.30)
            wl("Pelvis", 0, -0.08 * orig_h * b, 0.18 * orig_h * pulse(u, 0.36, 0.20))
            wr("Wing_L_Inner", 0, -56 * math.sin(u * 4 * math.pi), 0)
            wr("Wing_R_Inner", 0, 56 * math.sin(u * 4 * math.pi), 0)
            wr("Neck", 26 * b, 0, 12 * s1)
            wr("Jaw", 36 * b, 0, 0)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wl("Pelvis", 0, 0.08 * orig_h * hp, -0.04 * orig_h * hp)
            wr("Neck", -22 * hp, 0, 10 * hp)
            wr("Wing_L_Inner", 0, 26 * hp, 0)
            wr("Wing_R_Inner", 0, -26 * hp, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.30 * orig_h
            wl("Pelvis", 0, 0, dz * d)
            wr("Pelvis", d_pitch * d, 20 * d, 0)
            wr("Wing_L_Inner", 0, 42 * d, 0)
            wr("Wing_R_Inner", 0, -42 * d, 0)

    # ===== ARACHNID =====
    elif family == "ARACHNID":
        scurry = sp.get("scurry", 24.0)
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Thorax", 0, 0, -0.22 * orig_h * (1 - e))
            wl("Abdomen", 0, 0, -0.22 * orig_h * (1 - e))
        elif clip_name == "Idle":
            wl("Abdomen", 0, 0, 0.03 * orig_h * s1)
            wr("Abdomen", 4 * s1, 0, 0)
            wr("Head", -4 * s1, 0, 6 * s1)
            for idx in range(1, 5):
                wr(f"Leg_L{idx}_Up", 0, -3.5 * s1, 0)
                wr(f"Leg_R{idx}_Up", 0, 3.5 * s1, 0)
        elif clip_name == "Walk":
            # Alternating tetrapod / tripod spider gait
            wl("Thorax", 0, 0, 0.03 * orig_h * abs(s1))
            wl("Abdomen", 0, 0, 0.03 * orig_h * abs(s2))
            for idx in range(1, 5):
                ph = 1.0 if idx % 2 == 1 else -1.0
                wr(f"Leg_L{idx}_Up", scurry * ph * s1, -max(0.0, ph * c1) * 18, 0)
                wr(f"Leg_R{idx}_Up", -scurry * ph * s1, max(0.0, -ph * c1) * 18, 0)
                wr(f"Leg_L{idx}_Low", 0, max(0.0, ph * c1) * 16, 0)
                wr(f"Leg_R{idx}_Low", 0, -max(0.0, -ph * c1) * 16, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            wl("Thorax", 0, -0.10 * orig_h * max(0.0, a), 0.05 * orig_h * pulse(u, 0.45, 0.22))
            wr("Leg_L1_Up", -32 * a, -20 * a, 0)
            wr("Leg_R1_Up", -32 * a, 20 * a, 0)
            wr("Head", 20 * a, 0, 0)
        elif clip_name == "Skill":
            b = pulse(u, 0.50, 0.28)
            wl("Thorax", 0, 0, 0.14 * orig_h * b)
            wl("Abdomen", 0, 0, 0.12 * orig_h * b)
            wr("Abdomen", -24 * b, 0, 0)
        elif clip_name == "Skill2":
            b = pulse(u, 0.54, 0.26)
            wl("Thorax", 0, -0.06 * orig_h * b, 0.16 * orig_h * pulse(u, 0.36, 0.20) - 0.08 * orig_h * b)
            for idx in range(1, 5):
                wr(f"Leg_L{idx}_Up", 0, -28 * b, 0)
                wr(f"Leg_R{idx}_Up", 0, 28 * b, 0)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wl("Thorax", 0, 0.08 * orig_h * hp, -0.04 * orig_h * hp)
            wr("Abdomen", 18 * hp, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.22 * orig_h
            wl("Thorax", 0, 0, dz * d)
            wl("Abdomen", 0, 0, dz * d)
            wr("Thorax", 0, 18 * d, 0)
            for idx in range(1, 5):
                wr(f"Leg_L{idx}_Up", 0, -48 * d, 0)
                wr(f"Leg_R{idx}_Up", 0, 48 * d, 0)

    # ===== ARACHNID_CENTAUR =====
    elif family == "ARACHNID_CENTAUR":
        scurry = sp.get("scurry", 22.0)
        atk_arc = min(76.0, sp.get("atk_arc", 70.0))
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Thorax", 0, 0, -0.18 * orig_h * (1 - e))
            wl("Abdomen", 0, 0, -0.18 * orig_h * (1 - e))
            wr("Spine", 16 * (1 - e), 0, 0)
        elif clip_name == "Idle":
            wl("Thorax", 0, 0, 0.025 * orig_h * s1)
            wr("Spine", 3 * s1, 0, 4 * s1)
            wr("Head", -3 * s1, 0, 6 * s1)
            wr("UpperArm_L", 6 * s1, 8, 0)
            wr("UpperArm_R", -6 * s1, -8, 0)
            wr("Abdomen", 3.5 * s2, 0, 0)
        elif clip_name == "Walk":
            wl("Thorax", 0, 0, 0.03 * orig_h * abs(s1))
            wr("Spine", 6, 0, -5 * s1)
            wr("UpperArm_L", -16 * s1, 8, 0)
            wr("UpperArm_R", 16 * s1, -8, 0)
            for idx in range(1, 4):
                ph = 1.0 if idx % 2 == 1 else -1.0
                wr(f"Leg_L{idx}_Up", scurry * ph * s1, -max(0.0, ph * c1) * 16, 0)
                wr(f"Leg_R{idx}_Up", -scurry * ph * s1, max(0.0, -ph * c1) * 16, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            wr("Spine", 14 * a, 0, 12 * a)
            wr("UpperArm_R", -atk_arc * a, 14 * abs(a), 0)
            wr("ForeArm_R", -26 * max(0.0, a), 0, 0)
            wr("Leg_L1_Up", -20 * a, -14 * a, 0)
            wr("Leg_R1_Up", -20 * a, 14 * a, 0)
        elif clip_name == "Skill":
            b = pulse(u, 0.50, 0.28)
            wr("Spine", -14 * b, 0, 0)
            wr("UpperArm_L", -46 * b, -14 * b, 0)
            wr("UpperArm_R", -46 * b, 14 * b, 0)
            wr("Abdomen", -16 * b, 0, 0)
        elif clip_name == "Skill2":
            b = pulse(u, 0.54, 0.26)
            wl("Thorax", 0, -0.05 * orig_h * b, 0.10 * orig_h * pulse(u, 0.34, 0.20))
            wr("Spine", 18 * b, 0, 14 * s1)
            wr("UpperArm_L", -56 * b, -16 * b, 0)
            wr("UpperArm_R", -56 * b, 16 * b, 0)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wr("Spine", -20 * hp, 8 * hp, 0)
            wl("Thorax", 0, 0.06 * orig_h * hp, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.22 * orig_h
            wl("Thorax", 0, 0, dz * d)
            wl("Abdomen", 0, 0, dz * d)
            wr("Spine", 68 * d, 14 * d, 0)
            for idx in range(1, 4):
                wr(f"Leg_L{idx}_Up", 0, -42 * d, 0)
                wr(f"Leg_R{idx}_Up", 0, 42 * d, 0)

    # ===== SERPENT_MANTA =====
    elif family == "SERPENT_MANTA":
        wave = sp.get("wave", 22.0)
        bob = sp.get("bob", 0.08) * orig_h
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Body", 0, 0, -0.22 * orig_h * (1 - e))
            wr("Fin_L_1", 0, -35 * (1 - e), 0)
            wr("Fin_R_1", 0, 35 * (1 - e), 0)
        elif clip_name in ("Idle", "Walk"):
            amp = 1.0 if clip_name == "Walk" else 0.55
            wl("Body", 0, 0, bob * amp * s1)
            wr("Body", 5 * amp * c1, 4 * amp * s1, 0)
            for k in (1, 2, 3):
                ph = math.sin(two_pi * u - (k - 1) * 0.7)
                wr(f"Fin_L_{k}", 0, -wave * amp * ph, 0)
                wr(f"Fin_R_{k}", 0, wave * amp * ph, 0)
            wr("Tail1", 10 * amp * s1, 0, 12 * amp * c1)
            wr("Tail2", 12 * amp * math.sin(two_pi * u - 0.6), 0, 14 * amp * math.cos(two_pi * u - 0.6))
            wr("Tail3", 14 * amp * math.sin(two_pi * u - 1.2), 0, 16 * amp * math.cos(two_pi * u - 1.2))
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            wl("Body", 0, -0.08 * orig_h * max(0.0, a), 0)
            wr("Head", 18 * a, 0, 0)
            wr("Fin_L_1", 0, -28 * a, 0)
            wr("Fin_R_1", 0, 28 * a, 0)
            wr("Tail1", -24 * a, 0, 0)
        elif clip_name in ("Skill", "Skill2"):
            b = pulse(u, 0.50, 0.28)
            wl("Body", 0, 0, 0.14 * orig_h * b)
            wr("Fin_L_1", 0, -38 * math.sin(u * 4 * math.pi), 0)
            wr("Fin_R_1", 0, 38 * math.sin(u * 4 * math.pi), 0)
            wr("Tail1", 0, 0, 28 * s1)
            wr("Tail2", 0, 0, 32 * c1)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wl("Body", 0, 0.08 * orig_h * hp, 0)
            wr("Body", -16 * hp, 12 * hp, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.20 * orig_h
            d_pitch = sp.get("death_pitch", 6.0)
            d_roll = sp.get("death_roll", 6.0)
            wl("Body", 0, 0, dz * d)
            wr("Body", d_pitch * d, d_roll * d, 0)
            # Droop wide wings & fold tall dorsal Crest sideways so the manta lies flat
            wr("Fin_L_1", 0, 14 * d, 0)
            wr("Fin_R_1", 0, -14 * d, 0)
            wr("Fin_L_2", 0, 6 * d, 0)
            wr("Fin_R_2", 0, -6 * d, 0)
            wr("Crest", 0, 68 * d, 0)
            wr("Tail1", -8 * d, 0, 14 * d)

    # ===== CEPHALOPOD =====
    elif family == "CEPHALOPOD":
        p_amp = sp.get("pulse_amp", 0.08) * orig_h
        flare = sp.get("flare", 28.0)
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Mantle", 0, 0, -0.22 * orig_h * (1 - e))
            es = 0.6 + 0.4 * e
            ws("MantleTop", es, es, es)
        elif clip_name in ("Idle", "Walk"):
            amp = 1.0 if clip_name == "Walk" else 0.55
            wl("Mantle", 0, 0, p_amp * amp * s1)
            es = 1.0 + 0.07 * amp * c1
            ws("MantleTop", es, es, 1.0 - 0.04 * amp * c1)
            wr("Mantle", 4 * amp * s1, 3 * amp * c1, 0)
            for i in range(6):
                ph = i * (two_pi / 6.0)
                wr(f"Tent_{i}_Up", flare * 0.55 * amp * math.sin(two_pi * u + ph), flare * 0.4 * amp * math.cos(two_pi * u + ph), 0)
                wr(f"Tent_{i}_Low", flare * 0.6 * amp * math.sin(two_pi * u + ph + 0.8), 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            wl("Mantle", 0, -0.07 * orig_h * max(0.0, a), 0)
            wr("Head", 18 * a, 0, 0)
            for i in range(6):
                wr(f"Tent_{i}_Up", -flare * a, 0, 0)
        elif clip_name in ("Skill", "Skill2"):
            b = pulse(u, 0.50, 0.30)
            wl("Mantle", 0, 0, 0.14 * orig_h * b)
            es = 1.0 + 0.22 * b
            ws("MantleTop", es, es, es)
            for i in range(6):
                ang = i * (two_pi / 6.0)
                wr(f"Tent_{i}_Up", -flare * 1.15 * b * math.sin(ang), flare * 1.15 * b * math.cos(ang), 0)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wr("Mantle", -18 * hp, 8 * hp, 0)
            wl("Mantle", 0, 0.06 * orig_h * hp, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.26 * orig_h
            wl("Mantle", 0, 0, dz * d)
            wr("Mantle", 72 * d, 18 * d, 0)
            for i in range(6):
                wr(f"Tent_{i}_Up", 26 * d, 0, 0)

    # ===== SERPENT_DRAGON =====
    elif family == "SERPENT_DRAGON":
        wave = sp.get("wave", 18.0)
        rear = sp.get("rear", 26.0)
        segs = [f"Seg{i}" for i in range(8, 0, -1)]
        if clip_name == "Spawn":
            e = smoothstep(u)
            for k, nm in enumerate(segs):
                wr(nm, 12 * (1 - e), 0, 14 * (1 - e) * math.sin(k * 0.7))
        elif clip_name in ("Idle", "Walk"):
            amp = 1.0 if clip_name == "Walk" else 0.50
            for k, nm in enumerate(segs):
                ph = two_pi * u - k * 0.55
                wr(nm, wave * 0.35 * amp * math.cos(ph), 0, wave * amp * math.sin(ph))
            wr("Neck", 8 * amp * s1, 0, 10 * amp * c1)
            wr("Head", -6 * amp * s1, 0, 10 * amp * s1)
            wr("Jaw", 6 * amp * abs(s1), 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            wr("Seg3", rear * 0.6 * a, 0, 0)
            wr("Seg2", rear * 0.8 * a, 0, 0)
            wr("Neck", rear * a, 0, 0)
            wr("Jaw", 34 * pulse(u, 0.48, 0.20), 0, 0)
        elif clip_name in ("Skill", "Skill2"):
            b = pulse(u, 0.50, 0.30)
            wr("Seg4", -16 * b, 0, 18 * s1)
            wr("Seg2", 18 * b, 0, -22 * s1)
            wr("Neck", 26 * b, 0, 16 * s1)
            wr("Jaw", 38 * b, 0, 0)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wr("Seg2", -20 * hp, 0, 14 * hp)
            wr("Neck", -24 * hp, 0, -14 * hp)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.22 * orig_h
            wl("Tail3", 0, 0, dz * d)
            for k, nm in enumerate(segs):
                wr(nm, 8.5 * d, (6.0 if k % 2 == 0 else -4.0) * d, 0)
            wr("Jaw", 22 * d, 0, 0)

    # ===== MECH_WALKER =====
    elif family == "MECH_WALKER":
        recoil = sp.get("recoil", 0.06) * orig_h
        turret_sw = sp.get("turret_sw", 22.0)
        stride = sp.get("stride", 22.0)
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Chassis", 0, 0, -0.18 * orig_h * (1 - e))
            wr("TurretYaw", 0, 0, 35 * (1 - e))
        elif clip_name == "Idle":
            wl("Chassis", 0, 0, 0.02 * orig_h * s1)
            wr("TurretYaw", 0, 0, turret_sw * s1)
            wr("BarrelPitch", 5 * s2, 0, 0)
        elif clip_name == "Walk":
            wl("Chassis", 0, 0, 0.035 * orig_h * abs(s1))
            wr("TurretYaw", 0, 0, 8 * s1)
            wr("Leg_FL_Up", stride * s1, -max(0.0, c1) * 14, 0)
            wr("Leg_BR_Up", stride * s1, max(0.0, c1) * 14, 0)
            wr("Leg_FR_Up", -stride * s1, max(0.0, -c1) * 14, 0)
            wr("Leg_BL_Up", -stride * s1, -max(0.0, -c1) * 14, 0)
        elif clip_name == "Attack":
            snap = pulse(u, 0.42, 0.16)
            wl("BarrelPitch", 0, recoil * snap, 0)
            wr("BarrelPitch", -10 * snap, 0, 0)
            wr("Chassis", -6 * snap, 0, 0)
        elif clip_name in ("Skill", "Skill2"):
            sw = s1 * 38.0
            burst = pulse(u, 0.50, 0.25)
            wr("TurretYaw", 0, 0, sw)
            wr("BarrelPitch", -14 * burst, 0, 0)
            wl("BarrelPitch", 0, recoil * 1.3 * abs(math.sin(u * 6 * math.pi)) * burst, 0)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wl("Chassis", 0, 0.06 * orig_h * hp, -0.03 * orig_h * hp)
            wr("TurretYaw", -14 * hp, 0, 12 * hp)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.22 * orig_h
            wl("Chassis", 0, 0, dz * d)
            wr("TurretYaw", 18 * d, 14 * d, 28 * d)
            wr("BarrelPitch", 32 * d, 0, 0)

    # ===== MECH_DRONE =====
    elif family == "MECH_DRONE":
        bank = sp.get("bank", 18.0)
        hover = sp.get("hover", 0.08) * orig_h
        scan = sp.get("scan", 18.0)
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Hull", 0, 0, -0.22 * orig_h * (1 - e))
            es = 0.65 + 0.35 * e
            ws("CorePulse", es, es, es)
        elif clip_name == "Idle":
            wl("Hull", 0, 0, hover * s1)
            wr("Hull", 3.5 * c1, bank * 0.28 * s1, scan * 0.35 * s1)
            es = 1.0 + 0.10 * s2
            ws("CorePulse", es, es, es)
            wr("Sensor", 0, 0, scan * s1)
        elif clip_name == "Walk":
            wl("Hull", 0, 0, hover * 0.85 * s1)
            wr("Hull", 12 + 3 * s2, bank * 0.55 * s1, 6 * s1)
            wr("Fin_L", 0, -10 * s1, 0)
            wr("Fin_R", 0, 10 * s1, 0)
            ws("Thruster_L", 1.0, 1.0 + 0.18 * abs(c1), 1.0)
            ws("Thruster_R", 1.0, 1.0 + 0.18 * abs(c1), 1.0)
        elif clip_name == "Attack":
            snap = pulse(u, 0.44, 0.18)
            wl("Hull", 0, 0.06 * orig_h * snap, 0)
            wr("Hull", -8 * snap, 0, 0)
            wl("Weapon_L", 0, 0.06 * orig_h * snap, 0)
            wl("Weapon_R", 0, 0.06 * orig_h * snap, 0)
        elif clip_name in ("Skill", "Skill2"):
            b = pulse(u, 0.50, 0.30)
            wl("Hull", 0, 0, hover * 1.4 * b)
            wr("Hull", 0, bank * s1, 24 * s1)
            wr("Fin_L", 0, -24 * b, 0)
            wr("Fin_R", 0, 24 * b, 0)
            ws("CorePulse", 1.0 + 0.35 * b, 1.0 + 0.35 * b, 1.0 + 0.35 * b)
        elif clip_name == "Hit":
            hp = pulse(u, 0.32, 0.32)
            wl("Hull", 0, 0.08 * orig_h * hp, 0)
            wr("Hull", -16 * hp, bank * hp, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.78))
            dz = death_dz_override if death_dz_override is not None else -0.30 * orig_h
            d_pitch = sp.get("death_pitch", 22.0)
            d_roll = sp.get("death_roll", 55.0)
            wl("Hull", 0, 0, dz * d)
            wr("Hull", d_pitch * d, d_roll * d, (8.0 if abs(d_roll) < 20 else 18.0) * d)


def calibrate_death_dz(arm_obj, mesh_obj, family, style, pb_map, orig_h):
    """Find exact vertical drop dz (2-pass) so fallen mesh bottom rests cleanly at Z ~ 0.005*h."""
    target_z = 0.005 * orig_h
    dz = 0.0
    for _ in range(2):
        apply_pose(family, style, "Death", 1.0, pb_map, orig_h, death_dz_override=dz)
        bpy.context.view_layer.update()
        deps = bpy.context.evaluated_depsgraph_get()
        eval_obj = mesh_obj.evaluated_get(deps)
        eval_me = eval_obj.to_mesh()
        co = np.empty(len(eval_me.vertices) * 3, dtype=np.float32)
        eval_me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        mw = np.array(eval_obj.matrix_world, dtype=np.float32)
        z_world = co[:, 0] * mw[2, 0] + co[:, 1] * mw[2, 1] + co[:, 2] * mw[2, 2] + mw[2, 3]
        min_z = float(z_world.min())
        eval_obj.to_mesh_clear()
        dz += (target_z - min_z)
        dz = clamp(dz, -1.6 * orig_h, 2.4 * orig_h)
    return dz


def keyframe_all_bones(pb_map, frame):
    for pb in pb_map.values():
        pb.keyframe_insert(data_path="location", frame=frame)
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        pb.keyframe_insert(data_path="scale", frame=frame)


def make_linear_action(act):
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"


def author_all_clips(arm_obj, mesh_obj, family, style, model_id, orig_h):
    bpy.context.scene.render.fps = FPS
    arm_obj.animation_data_create()
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}

    death_dz = calibrate_death_dz(arm_obj, mesh_obj, family, style, pb_map, orig_h)

    arm_obj.animation_data.use_nla = False
    for tr in list(arm_obj.animation_data.nla_tracks):
        arm_obj.animation_data.nla_tracks.remove(tr)

    seam_report = {}
    created_actions = []

    for clip_name, first_f, last_f, is_loop in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        arm_obj.animation_data.action = act
        span = max(1, last_f - first_f)
        f0_snap = None
        for f in range(first_f, last_f + 1):
            u = float(f - first_f) / float(span)
            if is_loop and f == last_f:
                u = 0.0
            apply_pose(family, style, clip_name, u, pb_map, orig_h, death_dz_override=death_dz)
            keyframe_all_bones(pb_map, f)
            if is_loop and f == first_f:
                f0_snap = {n: (tuple(pb.location), tuple(pb.rotation_euler), tuple(pb.scale)) for n, pb in pb_map.items()}
            elif is_loop and f == last_f:
                max_delta = 0.0
                for n, pb in pb_map.items():
                    l0, r0, s0 = f0_snap[n]
                    d = max(
                        max(abs(a - b) for a, b in zip(pb.location, l0)),
                        max(abs(a - b) for a, b in zip(pb.rotation_euler, r0)),
                        max(abs(a - b) for a, b in zip(pb.scale, s0)),
                    )
                    max_delta = max(max_delta, float(d))
                assert max_delta <= 1e-5, f"{model_id}/{clip_name}: source seam {max_delta} > 1e-5"

        make_linear_action(act)
        created_actions.append((clip_name, first_f, last_f, is_loop, act))

    # Evaluated loop seam check
    for clip_name, first_f, last_f, is_loop, act in created_actions:
        if not is_loop:
            continue
        arm_obj.animation_data.action = act
        bpy.context.scene.frame_set(first_f)
        bpy.context.view_layer.update()
        m0 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
        bpy.context.scene.frame_set(last_f)
        bpy.context.view_layer.update()
        md = max(float(np.abs(np.array(pb.matrix) - m0[n]).max()) for n, pb in pb_map.items())
        seam_report[clip_name] = md
        assert md <= 1e-4, f"{model_id}/{clip_name}: evaluated seam {md} > 1e-4"

    # Place all 8 Actions onto NLA tracks
    arm_obj.animation_data.action = None
    for clip_name, first_f, last_f, is_loop, act in created_actions:
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = clip_name
        strip = track.strips.new(clip_name, first_f, act)
        strip.action_frame_start = first_f
        strip.action_frame_end = last_f
        strip.frame_start = first_f
        strip.frame_end = last_f
        strip.extrapolation = "NOTHING"
    arm_obj.animation_data.use_nla = True

    reset_all_pose(pb_map)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    return seam_report, death_dz


# ---------------------------------------------------------------------------
# Export & Round-Trip Hard Gates
# ---------------------------------------------------------------------------
def export_fbx(arm_obj, mesh_obj, fbx_path):
    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        path_mode="COPY",
        embed_textures=True,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=False,
        use_armature_deform_only=True,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )


def verify_fbx_roundtrip(fbx_path, model_id, expected_bones, expected_images, orig_h):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"{model_id}: expected 1 armature, got {len(arms)}"
    assert len(meshes) >= 1, f"{model_id}: expected >=1 mesh, got {len(meshes)}"
    arm, me_obj = arms[0], meshes[0]

    bone_count = len(arm.data.bones)
    assert bone_count == expected_bones, f"{model_id}: expected {expected_bones} FBX bones, got {bone_count}"
    roots = [b.name for b in arm.data.bones if b.parent is None]
    assert len(roots) == 1, f"{model_id}: expected single root bone, got orphaned roots {roots}!"

    # Mesh checks
    co = get_verts_np(me_obj)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{model_id}: FBX contains {nans} NaNs/Infs!"

    bm = bmesh.new()
    bm.from_mesh(me_obj.data)
    loose_v = sum(1 for v in bm.verts if len(v.link_faces) == 0)
    bm.free()
    assert loose_v == 0, f"{model_id}: {loose_v} loose vertices in FBX!"

    has_uv = len(me_obj.data.uv_layers) > 0
    assert has_uv, f"{model_id}: FBX lost UV layers!"

    n_unweighted = sum(1 for v in me_obj.data.vertices if len(v.groups) == 0)
    max_weights = max((len(v.groups) for v in me_obj.data.vertices), default=0)
    assert n_unweighted == 0, f"{model_id}: {n_unweighted} unweighted vertices in FBX!"
    assert max_weights <= 4, f"{model_id}: max weights/vert {max_weights} > 4!"

    valid_imgs = [im for im in bpy.data.images if im.size[0] > 0]
    assert len(valid_imgs) > 0, f"{model_id}: 0 valid images after round-trip!"
    assert len(valid_imgs) >= expected_images, f"{model_id}: images dropped {expected_images} -> {len(valid_imgs)}"

    # World height check (within 5% of orig_h)
    rm = np.array(me_obj.matrix_world.to_3x3(), dtype=np.float32)
    tr = np.array(me_obj.matrix_world.translation, dtype=np.float32)
    co_w = co @ rm.T + tr
    rt_h = float(co_w[:, 2].max() - co_w[:, 2].min())
    h_err = abs(rt_h - orig_h) / max(1e-4, orig_h)
    assert h_err <= 0.05, f"{model_id}: height drift {orig_h:.3f} -> {rt_h:.3f} ({h_err*100:.1f}%)"

    # Action map check
    take_map = {}
    for act in bpy.data.actions:
        tail = act.name.split("|")[-1]
        for cn, ff, lf, _ in CLIPS:
            if tail == cn or tail.startswith(cn + "."):
                take_map[cn] = act.name
                break
    missing = [cn for cn, _, _, _ in CLIPS if cn not in take_map]
    assert not missing, f"{model_id}: missing FBX actions {missing}; got {[a.name for a in bpy.data.actions]}"

    # Loop seams & Root drift
    arm.animation_data_create()
    arm.animation_data.use_nla = False
    pb_map = {pb.name: pb for pb in arm.pose.bones}
    rt_seams = {}
    frame_ranges = {}
    for cn, ff, lf, is_loop in CLIPS:
        act = bpy.data.actions[take_map[cn]]
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        frame_ranges[cn] = [f0, f1]
        if not is_loop:
            continue
        arm.animation_data.action = act
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        m0 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
        bpy.context.scene.frame_set(f1)
        bpy.context.view_layer.update()
        md = max(float(np.abs(np.array(pb.matrix) - m0[n]).max()) for n, pb in pb_map.items())
        rt_seams[cn] = md
        assert md <= 0.002, f"{model_id}/{cn}: round-trip seam {md:.6f} > 0.002!"

    walk_act = bpy.data.actions[take_map["Walk"]]
    arm.animation_data.action = walk_act
    f0, f1 = int(round(walk_act.frame_range[0])), int(round(walk_act.frame_range[1]))
    root_pb = pb_map.get("Root")
    max_root_xy = 0.0
    if root_pb:
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            hd = root_pb.head
            max_root_xy = max(max_root_xy, math.hypot(hd.x, hd.y))
    assert max_root_xy <= 1e-3, f"{model_id}/Walk: Root XY drift {max_root_xy:.6f} > 1e-3!"

    # Check Death end-frame minZ ground resting
    death_act = bpy.data.actions[take_map["Death"]]
    arm.animation_data.action = death_act
    df1 = int(round(death_act.frame_range[1]))
    bpy.context.scene.frame_set(df1)
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = me_obj.evaluated_get(deps)
    eval_me = eval_obj.to_mesh()
    eco = np.empty(len(eval_me.vertices) * 3, dtype=np.float32)
    eval_me.vertices.foreach_get("co", eco)
    eco = eco.reshape(-1, 3)
    emw = np.array(eval_obj.matrix_world, dtype=np.float32)
    z_w_eval = eco[:, 0] * emw[2, 0] + eco[:, 1] * emw[2, 1] + eco[:, 2] * emw[2, 2] + emw[2, 3]
    death_min_z = float(z_w_eval.min())
    death_z_max = float(z_w_eval.max())
    eval_obj.to_mesh_clear()
    assert -0.05 * orig_h <= death_min_z <= 0.12 * orig_h, (
        f"{model_id}: Death fallen minZ {death_min_z:.3f} out of bounds for orig_h={orig_h:.3f}"
    )

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes >= 512000, f"{model_id}: FBX too small ({size_bytes} bytes < 512000)"

    return {
        "bones": bone_count,
        "tris": len(me_obj.data.polygons),
        "verts": len(me_obj.data.vertices),
        "loose_verts": loose_v,
        "unweighted": n_unweighted,
        "max_weights": max_weights,
        "nans": nans,
        "has_uv": has_uv,
        "images": len(valid_imgs),
        "orig_h": round(orig_h, 3),
        "rt_h": round(rt_h, 3),
        "seam_idle": round(rt_seams["Idle"], 6),
        "seam_walk": round(rt_seams["Walk"], 6),
        "root_drift": round(max_root_xy, 6),
        "death_min_z": round(death_min_z, 3),
        "death_z_max": round(death_z_max, 3),
        "size_bytes": size_bytes,
        "take_map": take_map,
        "frame_ranges": frame_ranges,
    }


# ---------------------------------------------------------------------------
# Main Batch Driver
# ---------------------------------------------------------------------------
def process_entry(entry):
    t0 = time.time()
    mid = entry["id"]
    family = entry["family"]
    style = entry["style"]
    src_fbx = entry["src_fbx"]
    out_fbx = entry["out_fbx"]
    meta_path = entry["meta_path"]
    orig_guid = entry["orig_guid"]
    orig_bytes = entry.get("orig_bytes", os.path.getsize(src_fbx))

    print(f"[RIG] {mid} ({family} / {style}) ...", flush=True)
    mesh_obj, orig_h, img_count = import_and_clean_mesh(src_fbx, mid)
    bone_defs, mask_fn, sig_map, default_sigma, _ = build_rig_for_family(family, mesh_obj, orig_h, model_id=mid)
    arm_obj = create_armature(mid, mesh_obj, bone_defs)

    co = get_verts_np(mesh_obj)
    assign_weights_from_masks(mesh_obj, bone_defs, co, mask_fn, sig_map, default_sigma, max_k=4)

    _, death_dz = author_all_clips(arm_obj, mesh_obj, family, style, mid, orig_h)
    export_fbx(arm_obj, mesh_obj, out_fbx)

    rt = verify_fbx_roundtrip(out_fbx, mid, len(bone_defs), img_count, orig_h)
    write_fbx_meta(meta_path, orig_guid, mid, rt["take_map"], rt["frame_ranges"])

    dt = time.time() - t0
    rec = {
        "id": mid,
        "family": family,
        "style": style,
        "status": "PASS",
        "elapsed_s": round(dt, 2),
        "orig_kb": round(orig_bytes / 1024.0, 1),
        "new_kb": round(rt["size_bytes"] / 1024.0, 1),
        "orig_imgs": img_count,
        "imgs": rt["images"],
        "bones": rt["bones"],
        "tris": rt["tris"],
        "verts": rt["verts"],
        "max_weights": rt["max_weights"],
        "unweighted": rt["unweighted"],
        "loose_verts": rt["loose_verts"],
        "orig_h": rt["orig_h"],
        "rt_h": rt["rt_h"],
        "seam_idle": rt["seam_idle"],
        "seam_walk": rt["seam_walk"],
        "root_drift": rt["root_drift"],
        "death_dz": round(death_dz, 3),
        "death_min_z": rt["death_min_z"],
        "death_z_max": rt["death_z_max"],
        "guid_preserved": True,
        "out_fbx": out_fbx,
        "meta_path": meta_path,
    }
    print(
        f"  [PASS] {mid}: bones={rt['bones']} tris={rt['tris']} "
        f"{rec['orig_kb']}KB->{rec['new_kb']}KB imgs={rt['images']}/{img_count} "
        f"seam_idle={rt['seam_idle']} seam_walk={rt['seam_walk']} "
        f"drift={rt['root_drift']} death_z={rt['death_min_z']}..{rt['death_z_max']} ({dt:.1f}s)",
        flush=True,
    )
    return rec


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("manifest_json")
    parser.add_argument("start_idx", type=int)
    parser.add_argument("end_idx", type=int)
    parser.add_argument("report_json")
    parser.add_argument("--ids", default="", help="Optional comma-separated model IDs")
    args = parser.parse_args(argv)

    with open(args.manifest_json, "r", encoding="utf-8") as f:
        manifest = json.load(f)

    if args.ids.strip():
        want = [x.strip() for x in args.ids.split(",") if x.strip()]
        by_id = {e["id"]: e for e in manifest}
        selected = [by_id[i] for i in want]
    else:
        selected = manifest[args.start_idx:args.end_idx]

    results = []
    passed = 0
    failed = 0
    for entry in selected:
        try:
            rec = process_entry(entry)
            results.append(rec)
            passed += 1
        except Exception as exc:
            tb = traceback.format_exc()
            print(f"  [FAIL] {entry['id']}: {exc}\n{tb}", flush=True)
            results.append({
                "id": entry["id"],
                "family": entry["family"],
                "style": entry["style"],
                "status": "FAIL",
                "error": str(exc),
                "traceback": tb,
            })
            failed += 1

    os.makedirs(os.path.dirname(args.report_json), exist_ok=True)
    report = {
        "total": len(selected),
        "passed": passed,
        "failed": failed,
        "results": results,
    }
    with open(args.report_json, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2)
    print(f"[DONE] passed={passed}/{len(selected)} failed={failed} -> {args.report_json}", flush=True)
    if failed > 0:
        sys.exit(1)


if __name__ == "__main__":
    main()
