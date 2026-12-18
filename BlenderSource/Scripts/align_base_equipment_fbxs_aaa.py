"""
PLANET DISCOVER — AAA Base Equipment FBX Alignment & Verification Pipeline
(`align_base_equipment_fbxs_aaa.py`).

Blender 4.0.2 deterministic pipeline that rebuilds/aligns ALL 55 unrigged base
equipment FBXs (`Game/Assets/Resources/Models/Equipment/<key>.fbx`:
20 `eq_*`, 9 `cal_*`, 9 `luv_*`, 9 `bot_*`, 8 `elm_*`) directly from their
rebuilt AAA rigged `<key>_M.fbx` sources while keeping all 110 `*_M.fbx`/`*_F.fbx`
and all 165 `.fbx.meta` files 100% byte-for-byte untouched.

Key engineering guarantees:
  1. Pre-run & post-run SHA-256 integrity lock over ALL 110 `*_M.fbx`/`*_F.fbx`
     (combined digest `3fba428036e5de0bd91a46933b9a9ffd623d7129eeef674299a4ddf0f8ef5cbd`)
     and ALL 165 `.fbx.meta` files.
  2. Pure unrigged static mesh (`arms=0`, `modifiers=0`, `vertex_groups=0`,
     `shape_keys=0`) with canonical `bake_space_transform=True`,
     `apply_scale_options='FBX_SCALE_ALL'`, `axis_forward='-Z'`, `axis_up='Y'`,
     `object_types={'MESH'}`, `path_mode='RELATIVE'`, `embed_textures=False`
     so Unity imports identity root transform `(0,0,0)` / `(1,1,1)` under
     `bakeAxisConversion: 0` & `animationType: 0` with zero `.meta` edits.
  3. True 1:1 anatomical real-world metric scale (no legacy `0.72m` cube
     distortion), upright `+Z` up / `-Y` front (Unity `+Y` up / `+Z` front),
     XY centered at `(0, 0)`, grounded strictly flush at `min_z = 0.000m`.
  4. Gloves (`luv_*`) reposed via pure right-handed `det = +1` rigid rotations
     (`R_L` and `R_R`, preserving outward winding on outer armor and beveled
     inner rims), standing upright with armored dorsal backs facing `-Y` front,
     palms facing `+Y` rear, thumbs strictly INWARD on all 9 pairs (including
     X-side swap for the 4 `+Y`-thumb source gloves `luv_t1_lt_espectro`,
     `luv_t2_lt_falcao`, `luv_t2_md_vanguarda`, `luv_t4_manoplas_ouro_solar`),
     and guaranteed `0.045m` (`4.5 cm`) zero-overlap daylight gap.
  5. Post-transform custom split normal clearing, sharp-edge clearing, and
     smooth shading (critical for Unity `normalImportMode: 0`).
  6. Clean multi-slot forged PBR material reconstruction (`<key>_ArmorPlate`,
     `<key>_UnderSuit`, `<key>_ArmorTrim` with ZERO `.001` suffixes and clean
     `../../Textures/Equipment/...` relative paths) while preserving ALL 9
     native CAD PBR materials verbatim on `elm_t3_diadema_astral`.
  7. Safe `/tmp` staging mirror with full binary `parse_fbx` + Blender re-import
     verification BEFORE in-place byte overwrite (`shutil.copyfile`, zero temp
     files ever created inside `Game/Assets/`).
  8. Optional `--qa-out <tmp_dir>` headless Cycles CPU (`use_denoising=False`)
     contact-sheet, multi-angle closeup, and Gloves Front (`-Y`) / Rear (`+Y`
     palm) visual QA renderer (refuses paths resolving anywhere inside the
     repository root).
  9. Guaranteed non-zero process exit code (`1`) on ALL uncaught exceptions,
     safety violations, CLI validation errors, and SHA-256 mismatches even
     under default Blender CLI without `--python-exit-code 1`.

Usage (recommended with `--python-exit-code 1`; also exits 1 on errors without it):
  /usr/bin/blender --background --python-exit-code 1 --python BlenderSource/Scripts/align_base_equipment_fbxs_aaa.py -- \\
    [--slots eq,cal,luv,bot,elm] [--only key1,key2] [--out-dir <dir>] \\
    [--dry-run] [--verify-only] [--qa-out /tmp/m1a_qa] [--qa-samples 20] \\
    [--qa-tile 280] [--report /tmp/m1a_report.json]
"""

from __future__ import annotations

import argparse
import glob
import hashlib
import json
import math
import os
import re
import shutil
import sys
import tempfile
from collections import deque
from typing import Any, Dict, List, Optional, Sequence, Tuple

if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")
if "/usr/share/blender/scripts/addons" not in sys.path:
    sys.path.append("/usr/share/blender/scripts/addons")

import bmesh
import bpy
import numpy as np
from io_scene_fbx import parse_fbx
from mathutils import Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
GAME_ASSETS_DIR = os.path.join(REPO_ROOT, "Game", "Assets")
EQ_DIR = os.path.join(GAME_ASSETS_DIR, "Resources", "Models", "Equipment")
TEX_ROOT_DIR = os.path.join(GAME_ASSETS_DIR, "Resources", "Textures")
TEX_DIR = os.path.join(TEX_ROOT_DIR, "Equipment")

EXPECTED_SLOT_COUNTS: Dict[str, int] = {
    "eq": 20,
    "cal": 9,
    "luv": 9,
    "bot": 9,
    "elm": 8,
}
EXPECTED_TOTAL_KEYS = 55
EXPECTED_110_MF_DIGEST = "3fba428036e5de0bd91a46933b9a9ffd623d7129eeef674299a4ddf0f8ef5cbd"

NATIVE_CAD_DIADEMA_KEY = "elm_t3_diadema_astral"
EXPECTED_DIADEMA_MATS = [
    "Midnight enamel",
    "Antique platinum",
    "Iolite",
    "Indigo",
    "Aster blue",
    "Violet",
    "Starlight",
    "Smoky obsidian",
    "Graphite planes",
]

GLOVE_INNER_GAP_M = 0.045  # 4.5 cm guaranteed clean daylight gap between thumbs

# These 4 glove sources in *_M.fbx (the 3 original 7.9k-vert pairs plus
# luv_t4_manoplas_ouro_solar) have their +X island's thumb pointing +Y (whereas
# the other 5 38-pack gloves have their +X island's thumb pointing -Y). Keeping
# the exact same det=+1 rigid rotations R_L and R_R preserves upright +Z fingers,
# front -Y dorsal armor, rear +Y palms, and 100% outward face winding, while
# swapping X-side placement (VR_rot on viewer's left -X, VL_rot on viewer's right
# +X) points BOTH thumbs strictly INWARD toward the center gap.
SWAPPED_THUMB_GLOVES = frozenset({
    "luv_t1_lt_espectro",
    "luv_t2_lt_falcao",
    "luv_t2_md_vanguarda",
    "luv_t4_manoplas_ouro_solar",
})

BASE_FBX_EXPORT_OPTS: Dict[str, Any] = dict(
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

# Spec Miner 3 + Explorer 2 verified real-world metric bounds per category (meters)
CATEGORY_BOUNDS_SPEC: Dict[str, Tuple[Tuple[float, float], Tuple[float, float], Tuple[float, float]]] = {
    "eq":  ((0.45, 0.68), (0.28, 0.45), (0.60, 1.05)),
    "cal": ((0.38, 0.48), (0.25, 0.34), (0.80, 0.92)),
    "elm": ((0.22, 0.36), (0.22, 0.42), (0.18, 0.40)),
    "bot": ((0.40, 0.52), (0.26, 0.36), (0.24, 0.32)),
    "luv": ((0.40, 0.58), (0.10, 0.22), (0.28, 0.38)),
}


# =============================================================================
# CLI & SAFETY GUARDS
# =============================================================================

def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(
        description="Align/rebuild all 55 unrigged base equipment FBXs from rebuilt AAA *_M.fbx sources."
    )
    p.add_argument("--slots", default="eq,cal,luv,bot,elm", help="CSV of slot prefixes to process.")
    p.add_argument("--only", default="", help="Optional CSV of specific equipment base keys.")
    p.add_argument("--out-dir", default=EQ_DIR, help="Output directory for aligned base FBXs.")
    p.add_argument("--dry-run", action="store_true", help="Stage & verify in /tmp only; write 0 files to out-dir.")
    p.add_argument("--verify-only", action="store_true", help="Read-only audit of existing base FBXs on disk.")
    p.add_argument("--qa-out", default="", help="Output directory (strictly outside repository root) for Cycles CPU QA sheets.")
    p.add_argument("--qa-samples", type=int, default=20, help="Cycles CPU sample count per QA tile.")
    p.add_argument("--qa-tile", type=int, default=280, help="QA contact-sheet tile resolution in pixels.")
    p.add_argument("--report", default="", help="Optional JSON report path (strictly outside repository root).")
    return p.parse_args(argv)


def assert_outside_repo(path_str: str, flag_name: str) -> str:
    if not path_str:
        return ""
    resolved = os.path.realpath(os.path.abspath(path_str))
    repo_real = os.path.realpath(os.path.abspath(REPO_ROOT))
    try:
        common = os.path.commonpath([resolved, repo_real])
    except ValueError:
        common = ""
    if common == repo_real:
        raise ValueError(
            f"SAFETY VIOLATION: {flag_name} ('{path_str}' -> '{resolved}') resolves inside repository root "
            f"('{repo_real}', including Game/Assets/). Temporary reports and QA renders MUST be written "
            f"strictly outside the repository (e.g., /tmp)."
        )
    return os.path.abspath(path_str)


assert_outside_game_assets = assert_outside_repo


def sha256_file(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        while True:
            chunk = f.read(65536)
            if not chunk:
                break
            h.update(chunk)
    return h.hexdigest()


def discover_canonical_keys(eq_dir: str = EQ_DIR) -> List[str]:
    m_files = sorted(glob.glob(os.path.join(eq_dir, "*_M.fbx")))
    keys = [os.path.basename(p)[:-6] for p in m_files]
    if len(keys) != EXPECTED_TOTAL_KEYS:
        raise RuntimeError(f"Expected {EXPECTED_TOTAL_KEYS} *_M.fbx keys in {eq_dir}, found {len(keys)}")
    counts: Dict[str, int] = {}
    for k in keys:
        slot = k.split("_")[0]
        counts[slot] = counts.get(slot, 0) + 1
    if counts != EXPECTED_SLOT_COUNTS:
        raise RuntimeError(f"Slot count mismatch: expected {EXPECTED_SLOT_COUNTS}, found {counts}")
    for k in keys:
        f_path = os.path.join(eq_dir, f"{k}_F.fbx")
        if not os.path.isfile(f_path):
            raise RuntimeError(f"Missing companion female FBX: {f_path}")
    return keys


def snapshot_protected_hashes(eq_dir: str = EQ_DIR) -> Dict[str, Any]:
    mf_files = sorted(
        [
            os.path.basename(p)
            for p in glob.glob(os.path.join(eq_dir, "*_M.fbx")) + glob.glob(os.path.join(eq_dir, "*_F.fbx"))
        ]
    )
    meta_files = sorted(os.path.basename(p) for p in glob.glob(os.path.join(eq_dir, "*.fbx.meta")))
    if len(mf_files) != 110:
        raise RuntimeError(f"Expected 110 *_M/*_F FBX files in {eq_dir}, found {len(mf_files)}")
    if len(meta_files) != 165:
        raise RuntimeError(f"Expected 165 *.fbx.meta files in {eq_dir}, found {len(meta_files)}")

    mf_hashes = {fn: sha256_file(os.path.join(eq_dir, fn)) for fn in mf_files}
    meta_hashes = {fn: sha256_file(os.path.join(eq_dir, fn)) for fn in meta_files}

    # Exact canonical format matching: LC_ALL=C sha256sum *_M.fbx *_F.fbx | LC_ALL=C sort -k2 | sha256sum
    manifest_lines = "".join(f"{mf_hashes[fn]}  {fn}\n" for fn in sorted(mf_files))
    combined_mf = hashlib.sha256(manifest_lines.encode("utf-8")).hexdigest()

    meta_lines = "".join(f"{meta_hashes[fn]}  {fn}\n" for fn in sorted(meta_files))
    combined_meta = hashlib.sha256(meta_lines.encode("utf-8")).hexdigest()

    if combined_mf != EXPECTED_110_MF_DIGEST:
        raise RuntimeError(
            f"110-file _M/_F combined SHA-256 mismatch!\n"
            f"  Expected: {EXPECTED_110_MF_DIGEST}\n"
            f"  Observed: {combined_mf}"
        )
    return {
        "mf_hashes": mf_hashes,
        "meta_hashes": meta_hashes,
        "combined_mf": combined_mf,
        "combined_meta": combined_meta,
    }


def verify_protected_hashes_unchanged(before: Dict[str, Any], eq_dir: str = EQ_DIR) -> Dict[str, Any]:
    after = snapshot_protected_hashes(eq_dir)
    changed_mf = [fn for fn, h in before["mf_hashes"].items() if after["mf_hashes"].get(fn) != h]
    changed_meta = [fn for fn, h in before["meta_hashes"].items() if after["meta_hashes"].get(fn) != h]
    if changed_mf or changed_meta:
        raise RuntimeError(
            f"PROTECTED FILES MODIFIED! changed_mf={changed_mf[:10]} changed_meta={changed_meta[:10]}"
        )
    if after["combined_mf"] != EXPECTED_110_MF_DIGEST:
        raise RuntimeError(f"Post-run 110-file _M/_F digest mismatch: {after['combined_mf']}")
    if after["combined_meta"] != before["combined_meta"]:
        raise RuntimeError(f"Post-run 165-file .meta digest mismatch: {after['combined_meta']}")
    return after


# =============================================================================
# GEOMETRY, TOPOLOGY & NORMALS UTILITIES
# =============================================================================

def classify_weight_tier(file_key: str) -> str:
    low = file_key.lower()
    if any(t in low for t in ("_hv_", "colosso", "bastiao", "aegis", "basalto", "tita", "titaneo", "guardiao", "titanio")):
        return "hv"
    if any(t in low for t in ("_lt_", "espectro", "falcao", "arcano", "plasma", "lamina", "eclipse", "supernova", "taquion", "taticas")):
        return "lt"
    return "md"


def resolve_slot_role(mat_name: str) -> str:
    clean = re.sub(r"\.\d{3}$", "", mat_name or "").strip().lower()
    if any(tok in clean for tok in ("undersuit", "liner", "cloth", "fabric")):
        return "UnderSuit"
    if any(tok in clean for tok in ("armortrim", "beveltrim", "_trim")):
        return "ArmorTrim"
    return "ArmorPlate"


def get_world_verts(obj: bpy.types.Object) -> np.ndarray:
    n = len(obj.data.vertices)
    arr = np.empty(n * 3, dtype=np.float64)
    obj.data.vertices.foreach_get("co", arr)
    local = arr.reshape((n, 3))
    M = np.array(obj.matrix_world, dtype=np.float64)
    return (np.c_[local, np.ones(n)] @ M.T)[:, :3]


def set_local_verts(obj: bpy.types.Object, V: np.ndarray) -> None:
    obj.data.vertices.foreach_set("co", V.astype(np.float32).ravel())
    obj.data.update()


def compute_connected_islands_bm(bm: bmesh.types.BMesh) -> List[List[int]]:
    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    n = len(bm.verts)
    visited = [False] * n
    islands: List[List[int]] = []
    for start_v in bm.verts:
        si = start_v.index
        if visited[si]:
            continue
        comp: List[int] = []
        q = deque([start_v])
        visited[si] = True
        while q:
            v = q.popleft()
            comp.append(v.index)
            for e in v.link_edges:
                ov = e.other_vert(v)
                oi = ov.index
                if not visited[oi]:
                    visited[oi] = True
                    q.append(ov)
        islands.append(comp)
    islands.sort(key=len, reverse=True)
    return islands


def defensive_topology_hygiene(obj: bpy.types.Object) -> Dict[str, int]:
    """
    Non-destructive safety hygiene ONLY (DOES NOT re-extrude open rims!).
    Removes any loose verts / wire edges / micro floating shards (<10 verts when
    main shell >= 200 verts), preserving intentional multi-part components
    (e.g., elm_t1_md_explorador 16 islands >=32v, eq_t3_hv_basalto 4 islands >=13v,
    elm_t3_diadema_astral 76 islands >=10v).
    """
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    loose_verts = [v for v in bm.verts if not v.link_faces]
    removed_loose = len(loose_verts)
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")

    wire_edges = [e for e in bm.edges if not e.link_faces]
    removed_wire = len(wire_edges)
    if wire_edges:
        bmesh.ops.delete(bm, geom=wire_edges, context="EDGES_FACES")

    islands = compute_connected_islands_bm(bm)
    max_island = len(islands[0]) if islands else 0
    removed_shards = 0
    if max_island >= 200:
        bm.verts.ensure_lookup_table()
        shard_verts = []
        for comp in islands:
            if len(comp) < 10:
                removed_shards += 1
                shard_verts.extend(bm.verts[idx] for idx in comp)
        if shard_verts:
            bmesh.ops.delete(bm, geom=shard_verts, context="VERTS")

    bm.to_mesh(me)
    bm.free()
    me.update()
    return {
        "removed_loose_verts": removed_loose,
        "removed_wire_edges": removed_wire,
        "removed_micro_shards": removed_shards,
    }


def clear_normals_and_smooth_shade(obj: bpy.types.Object) -> None:
    """
    MANDATORY post-transform normal cleanup for Unity `normalImportMode: 0`.
    Clears stale custom split normals, clears bogus sharp edges, smooth-shades
    100% of polygons, and forces Blender to recompute fresh outward normals
    from the preserved `det = +1` winding.
    """
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    me = obj.data
    try:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception:
        pass
    if len(me.edges) > 0:
        me.edges.foreach_set("use_edge_sharp", [False] * len(me.edges))
    if len(me.polygons) > 0:
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    if hasattr(me, "use_auto_smooth"):
        me.use_auto_smooth = False
    me.update()


def compute_outward_normal_score(obj: bpy.types.Object) -> float:
    """
    Computes area-weighted mean dot(face_normal, normalize(face_center - island_center))
    in world space across all islands. Positive score proves outward-facing winding.
    """
    me = obj.data
    me.update()
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    islands = compute_connected_islands_bm(bm)
    vert_to_island = {}
    for iid, comp in enumerate(islands):
        for vi in comp:
            vert_to_island[vi] = iid

    M = obj.matrix_world
    R3 = M.to_3x3().normalized()

    # Compute world-space bbox center per island
    island_centers: Dict[int, Vector] = {}
    for iid, comp in enumerate(islands):
        pts = [M @ bm.verts[vi].co for vi in comp]
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        island_centers[iid] = 0.5 * (mn + mx)

    dot_sum = 0.0
    area_sum = 0.0
    for f in bm.faces:
        area = f.calc_area()
        if area <= 1e-12:
            continue
        iid = vert_to_island[f.verts[0].index]
        fc = M @ f.calc_center_median()
        fn = (R3 @ f.normal).normalized()
        radial = fc - island_centers[iid]
        if radial.length <= 1e-9:
            continue
        dot_sum += area * fn.dot(radial.normalized())
        area_sum += area

    bm.free()
    return float(dot_sum / max(1e-12, area_sum))


# =============================================================================
# SHOWCASE POSING & GROUNDING (1:1 METERS, +Z UP, -Y FRONT)
# =============================================================================

def pose_and_ground_piece(obj: bpy.types.Object, slot: str, file_key: str = "") -> Dict[str, Any]:
    """
    Canonical real-world 1:1 showcase pose in Blender (+Z up, -Y front):
      - eq / cal / elm: upright front -Y, translate (-cx, -cy, -min_z).
      - bot: verify L/R symmetric pair & flat soles (|L_min_z - R_min_z| < 2mm),
             translate (-cx, -cy, -min_z).
      - luv: partition by connected island centroid (cx >= 0 Left, cx < 0 Right),
             apply pure det=+1 rigid rotations R_L and R_R (fingers +Z, dorsal -Y,
             palms +Y), place physical Left hand on viewer's left (-X) and physical
             Right hand on viewer's right (+X) (swapping X-side placement for
             SWAPPED_THUMB_GLOVES whose *_M.fbx +X thumb points +Y) so ALL 9 pairs
             have thumbs pointing strictly INWARD toward the guaranteed
             GLOVE_INNER_GAP_M = 0.045m gap, ground cuffs flush at min_z = 0.000m,
             and center Y = 0.
    """
    eff_key = file_key or obj.name
    V = get_world_verts(obj)
    pose_info: Dict[str, Any] = {}

    if slot in ("eq", "cal", "elm"):
        mn = V.min(axis=0)
        mx = V.max(axis=0)
        cx = 0.5 * (mn[0] + mx[0])
        cy = 0.5 * (mn[1] + mx[1])
        V[:, 0] -= cx
        V[:, 1] -= cy
        V[:, 2] -= mn[2]
        set_local_verts(obj, V)
        pose_info["mode"] = "upright_grounded_centered"

    elif slot == "bot":
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        islands = compute_connected_islands_bm(bm)
        bm.free()
        left_idx: List[int] = []
        right_idx: List[int] = []
        for comp in islands:
            cx_i = float(V[comp, 0].mean())
            if cx_i >= 0.0:
                left_idx.extend(comp)
            else:
                right_idx.extend(comp)
        if not left_idx or not right_idx:
            raise RuntimeError(f"Boot mesh '{obj.name}' missing L or R boot island! L={len(left_idx)} R={len(right_idx)}")
        l_min_z = float(V[left_idx, 2].min())
        r_min_z = float(V[right_idx, 2].min())
        sole_diff = abs(l_min_z - r_min_z)
        if sole_diff >= 0.002:
            raise RuntimeError(f"Boot mesh '{obj.name}' L/R sole height mismatch: {sole_diff:.5f}m >= 0.002m")

        mn = V.min(axis=0)
        mx = V.max(axis=0)
        cx = 0.5 * (mn[0] + mx[0])
        cy = 0.5 * (mn[1] + mx[1])
        V[:, 0] -= cx
        V[:, 1] -= cy
        V[:, 2] -= mn[2]
        set_local_verts(obj, V)

        l_x = V[left_idx, 0]
        r_x = V[right_idx, 0]
        pose_info["mode"] = "boot_pair_grounded"
        pose_info["lr_sole_diff_mm"] = round(sole_diff * 1000.0, 3)
        pose_info["inner_gap_m"] = round(float(l_x.min() - r_x.max()), 5)
        pose_info["center_sep_m"] = round(float(0.5 * (l_x.min() + l_x.max()) - 0.5 * (r_x.min() + r_x.max())), 5)

    elif slot == "luv":
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        islands = compute_connected_islands_bm(bm)
        bm.free()
        left_idx = []
        right_idx = []
        for comp in islands:
            cx_i = float(V[comp, 0].mean())
            if cx_i >= 0.0:
                left_idx.extend(comp)
            else:
                right_idx.extend(comp)
        if not left_idx or not right_idx:
            raise RuntimeError(f"Glove mesh '{obj.name}' missing L or R glove island! L={len(left_idx)} R={len(right_idx)}")

        # Pure right-handed rigid rotations (det = +1.000000, ZERO reflection / winding inversion!):
        # Standard -Y-thumb sources (5 gloves, +X thumb points -Y):
        #   R_L: (x, y, z) -> (-y, -z, +x)  => fingers +Z (UP), dorsal -Y (FRONT), palm +Y (REAR), thumb +X (INWARD on -X side)
        #   R_R: (x, y, z) -> (+y, -z, -x)  => fingers +Z (UP), dorsal -Y (FRONT), palm +Y (REAR), thumb -X (INWARD on +X side)
        # SWAPPED_THUMB_GLOVES (4 gloves, +X thumb points +Y):
        #   R_L maps thumb +Y -> -X (physical Right hand -> place on viewer's RIGHT +X so thumb points INWARD!)
        #   R_R maps thumb +Y -> +X (physical Left hand  -> place on viewer's LEFT  -X so thumb points INWARD!)
        R_L = np.array([[0.0, -1.0, 0.0], [0.0, 0.0, -1.0], [1.0, 0.0, 0.0]], dtype=np.float64)
        R_R = np.array([[0.0,  1.0, 0.0], [0.0, 0.0, -1.0], [-1.0, 0.0, 0.0]], dtype=np.float64)
        assert abs(np.linalg.det(R_L) - 1.0) < 1e-9
        assert abs(np.linalg.det(R_R) - 1.0) < 1e-9

        VL = V[left_idx]
        VR = V[right_idx]

        # Center each glove locally at its own bbox center
        cL = 0.5 * (VL.min(axis=0) + VL.max(axis=0))
        cR = 0.5 * (VR.min(axis=0) + VR.max(axis=0))
        VL_rot = (VL - cL) @ R_L.T
        VR_rot = (VR - cR) @ R_R.T

        is_swapped_thumb = eff_key in SWAPPED_THUMB_GLOVES
        if is_swapped_thumb:
            viewer_left_verts, viewer_left_idx = VR_rot, right_idx
            viewer_right_verts, viewer_right_idx = VL_rot, left_idx
        else:
            viewer_left_verts, viewer_left_idx = VL_rot, left_idx
            viewer_right_verts, viewer_right_idx = VR_rot, right_idx

        # Place physical Left hand on viewer's left (-X in Blender, +X in Unity) with x_max = -0.5 * GLOVE_INNER_GAP_M
        # Place physical Right hand on viewer's right (+X in Blender, -X in Unity) with x_min = +0.5 * GLOVE_INNER_GAP_M
        half_gap = 0.5 * GLOVE_INNER_GAP_M

        viewer_left_verts[:, 0] -= (viewer_left_verts[:, 0].max() + half_gap)
        viewer_left_verts[:, 1] -= 0.5 * (viewer_left_verts[:, 1].min() + viewer_left_verts[:, 1].max())
        viewer_left_verts[:, 2] -= viewer_left_verts[:, 2].min()

        viewer_right_verts[:, 0] -= (viewer_right_verts[:, 0].min() - half_gap)
        viewer_right_verts[:, 1] -= 0.5 * (viewer_right_verts[:, 1].min() + viewer_right_verts[:, 1].max())
        viewer_right_verts[:, 2] -= viewer_right_verts[:, 2].min()

        V_new = V.copy()
        V_new[viewer_left_idx] = viewer_left_verts
        V_new[viewer_right_idx] = viewer_right_verts

        # Final precision centering in XY (preserves symmetric gap and Z=0 grounding)
        mn = V_new.min(axis=0)
        mx = V_new.max(axis=0)
        V_new[:, 0] -= 0.5 * (mn[0] + mx[0])
        V_new[:, 1] -= 0.5 * (mn[1] + mx[1])
        V_new[:, 2] -= mn[2]
        set_local_verts(obj, V_new)

        neg_x = V_new[viewer_left_idx, 0]
        pos_x = V_new[viewer_right_idx, 0]
        inner_gap = float(pos_x.min() - neg_x.max())
        center_sep = float(0.5 * (pos_x.min() + pos_x.max()) - 0.5 * (neg_x.min() + neg_x.max()))
        pose_info["mode"] = "glove_upright_det_plus_1_pair"
        pose_info["swapped_thumb_source"] = is_swapped_thumb
        pose_info["left_verts"] = len(viewer_left_idx)
        pose_info["right_verts"] = len(viewer_right_idx)
        pose_info["inner_gap_m"] = round(inner_gap, 5)
        pose_info["center_sep_m"] = round(center_sep, 5)
    else:
        raise ValueError(f"Unsupported equipment slot: {slot}")

    return pose_info


# =============================================================================
# MATERIAL HYGIENE & TEXTURE RE-BINDING
# =============================================================================

def purge_unused_materials_and_images() -> None:
    for mat in list(bpy.data.materials):
        if mat.users == 0:
            bpy.data.materials.remove(mat)
    for img in list(bpy.data.images):
        if img.users == 0:
            bpy.data.images.remove(img)


def rebuild_clean_materials(obj: bpy.types.Object, file_key: str, stage_tex_eq_dir: str) -> List[str]:
    """
    Preserves exact per-polygon material_index splits from `_M.fbx`:
      - `elm_t3_diadema_astral` (no external albedo): preserves ALL 9 native CAD
        PBR materials verbatim (names, Principled BSDF parameters, polygon splits).
      - All 54 external-PBR assets: purges orphan materials/images (eliminating
        `.001` suffixes!) and rebuilds exact ordered `<key>_ArmorPlate`,
        `<key>_UnderSuit`, `<key>_ArmorTrim` slots linked through `stage_tex_eq_dir`
        so FBX `path_mode='RELATIVE'` writes `../../Textures/Equipment/<key>_*.png`.
    """
    me = obj.data
    albedo_real = os.path.join(TEX_DIR, f"{file_key}_albedo.png")

    if not os.path.exists(albedo_real):
        # Native multi-slot CAD asset (`elm_t3_diadema_astral`)
        cleaned_names: List[str] = []
        for mat in me.materials:
            if mat is None:
                raise RuntimeError(f"{file_key}: encountered None material slot in native CAD asset")
            clean = re.sub(r"\.\d{3}$", "", mat.name)
            if mat.name != clean:
                mat.name = clean
            cleaned_names.append(mat.name)
        if file_key == NATIVE_CAD_DIADEMA_KEY and cleaned_names != EXPECTED_DIADEMA_MATS:
            raise RuntimeError(
                f"{file_key}: native CAD material mismatch!\n  Expected: {EXPECTED_DIADEMA_MATS}\n  Got: {cleaned_names}"
            )
        return cleaned_names

    # Record exact slot roles AND per-polygon material_index BEFORE clearing me.materials
    # (Blender resets polygon.material_index to 0 when me.materials.clear() is called!)
    if len(me.materials) == 0:
        raise RuntimeError(f"{file_key}: source _M.fbx has 0 materials")
    slot_roles = [resolve_slot_role(m.name if m else "") for m in me.materials]

    n_polys = len(me.polygons)
    orig_mat_idx = np.empty(n_polys, dtype=np.int32)
    me.polygons.foreach_get("material_index", orig_mat_idx)
    used_indices = {int(i) for i in np.unique(orig_mat_idx)}
    for idx in used_indices:
        if idx < 0 or idx >= len(slot_roles):
            raise RuntimeError(f"{file_key}: polygon references out-of-range material_index {idx}")

    # Compact away any unused slot if one ever existed (none expected on _M.fbx)
    final_mat_idx = orig_mat_idx.copy()
    if len(used_indices) < len(slot_roles):
        keep_old = sorted(used_indices)
        remap = {old_i: new_i for new_i, old_i in enumerate(keep_old)}
        final_mat_idx = np.array([remap[int(i)] for i in orig_mat_idx], dtype=np.int32)
        slot_roles = [slot_roles[i] for i in keep_old]

    # Clear slots & purge orphans BEFORE creating canonical names so ZERO `.001` suffixes can occur!
    me.materials.clear()
    purge_unused_materials_and_images()

    tier = classify_weight_tier(file_key)
    plate_met, plate_rough = {
        "hv": (0.80, 0.33),
        "md": (0.70, 0.35),
        "lt": (0.50, 0.40),
    }[tier]

    albedo_p = os.path.join(stage_tex_eq_dir, f"{file_key}_albedo.png")
    normal_p = os.path.join(stage_tex_eq_dir, f"{file_key}_normal.png")
    emis_p = os.path.join(stage_tex_eq_dir, f"{file_key}_emissive.png")
    has_normal = os.path.exists(os.path.join(TEX_DIR, f"{file_key}_normal.png"))
    has_emis = os.path.exists(os.path.join(TEX_DIR, f"{file_key}_emissive.png"))

    def make_pbr_mat(role: str) -> bpy.types.Material:
        mat_name = f"{file_key}_{role}"
        if mat_name in bpy.data.materials:
            bpy.data.materials.remove(bpy.data.materials[mat_name])
        mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out_n = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

        if role == "ArmorTrim":
            bsdf.inputs["Base Color"].default_value = (0.14, 0.16, 0.21, 1.0)
            bsdf.inputs["Metallic"].default_value = 0.76
            bsdf.inputs["Roughness"].default_value = 0.38
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = 0.0
            return mat

        if role == "UnderSuit":
            metallic, roughness, bump_strength = 0.14, 0.64, 0.85
        else:
            metallic, roughness, bump_strength = plate_met, plate_rough, 1.15

        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness

        tex_albedo = nt.nodes.new("ShaderNodeTexImage")
        tex_albedo.image = bpy.data.images.load(albedo_p, check_existing=True)
        nt.links.new(tex_albedo.outputs["Color"], bsdf.inputs["Base Color"])

        if has_normal:
            tex_norm = nt.nodes.new("ShaderNodeTexImage")
            tex_norm.image = bpy.data.images.load(normal_p, check_existing=True)
            tex_norm.image.colorspace_settings.name = "Non-Color"
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nm.inputs["Strength"].default_value = bump_strength
            nt.links.new(tex_norm.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

        if has_emis:
            tex_emis = nt.nodes.new("ShaderNodeTexImage")
            tex_emis.image = bpy.data.images.load(emis_p, check_existing=True)
            if "Emission Color" in bsdf.inputs:
                nt.links.new(tex_emis.outputs["Color"], bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = 1.45

        return mat

    rebuilt_names: List[str] = []
    for role in slot_roles:
        mat = make_pbr_mat(role)
        me.materials.append(mat)
        rebuilt_names.append(mat.name)

    me.polygons.foreach_set("material_index", final_mat_idx)
    me.update()
    return rebuilt_names


# =============================================================================
# BINARY `parse_fbx` + CLEAN RE-IMPORT VERIFICATION GATE
# =============================================================================

def verify_fbx_binary_and_reimport(fbx_path: str, file_key: str) -> Dict[str, Any]:
    """
    Runs BOTH:
      (A) Raw binary FBX structural audit via `io_scene_fbx.parse_fbx.parse()`
      (B) Clean factory-scene Blender 4.0.2 re-import geometric/material/texture audit
    Returns detailed metrics dict and raises AssertionError/RuntimeError on ANY violation.
    """
    if not os.path.isfile(fbx_path):
        raise RuntimeError(f"Missing FBX file: {fbx_path}")
    file_bytes = os.path.getsize(fbx_path)
    if file_bytes < 10_000:
        raise RuntimeError(f"{file_key}: FBX suspiciously small ({file_bytes} bytes)")

    slot = file_key.split("_")[0]
    errors: List[str] = []

    # ---- (A) Binary parse_fbx verification ----
    root, fbx_ver = parse_fbx.parse(fbx_path)
    gs: Dict[str, Any] = {}
    models: List[Dict[str, Any]] = []
    tex_rel_paths: List[str] = []

    for elem in root.elems:
        if elem.id == b"GlobalSettings":
            for p70 in elem.elems:
                if p70.id == b"Properties70":
                    for p in p70.elems:
                        if p.props:
                            k = p.props[0].decode("utf-8", "ignore")
                            if k in ("UpAxis", "UpAxisSign", "FrontAxis", "FrontAxisSign", "UnitScaleFactor"):
                                gs[k] = p.props[4] if len(p.props) > 4 else None
        elif elem.id == b"Objects":
            for o in elem.elems:
                if o.id == b"Model":
                    m_name = o.props[1].decode("utf-8", "ignore").split("\x00")[0] if len(o.props) > 1 else ""
                    m_type = o.props[2].decode("utf-8", "ignore") if len(o.props) > 2 else ""
                    lcl: Dict[str, List[float]] = {}
                    for sub in o.elems:
                        if sub.id == b"Properties70":
                            for p in sub.elems:
                                if p.props and p.props[0].startswith(b"Lcl "):
                                    lcl[p.props[0].decode("utf-8", "ignore")] = [float(v) for v in p.props[4:]]
                    models.append({"name": m_name, "type": m_type, "lcl": lcl})
                elif o.id == b"Texture":
                    for sub in o.elems:
                        if sub.id == b"RelativeFilename" and sub.props:
                            tex_rel_paths.append(sub.props[0].decode("utf-8", "ignore"))

    if gs.get("UpAxis") != 1 or gs.get("FrontAxis") != 2 or abs(float(gs.get("UnitScaleFactor", 0.0)) - 100.0) > 1e-3:
        errors.append(f"Unexpected GlobalSettings: {gs}")

    if len(models) != 1:
        errors.append(f"Expected exactly 1 FBX Model node, got {len(models)}: {[m['name'] + ':' + m['type'] for m in models]}")
    else:
        m0 = models[0]
        if m0["type"] != "Mesh":
            errors.append(f"Model node type is '{m0['type']}', expected 'Mesh'")
        for prop_k, vals in m0["lcl"].items():
            if prop_k == "Lcl Rotation" and any(abs(v) > 1e-3 for v in vals):
                errors.append(f"Non-zero FBX Lcl Rotation (bake_space_transform failed!): {vals}")
            elif prop_k == "Lcl Translation" and any(abs(v) > 1e-3 for v in vals):
                errors.append(f"Non-zero FBX Lcl Translation: {vals}")
            elif prop_k == "Lcl Scaling" and any(abs(v - 1.0) > 1e-3 for v in vals):
                errors.append(f"Non-unit FBX Lcl Scaling: {vals}")

    is_native_cad = not os.path.exists(os.path.join(TEX_DIR, f"{file_key}_albedo.png"))
    if not is_native_cad:
        if not tex_rel_paths:
            errors.append("No Texture RelativeFilename entries found in external-PBR FBX!")
        fbx_dir = os.path.dirname(os.path.abspath(fbx_path))
        for rp in tex_rel_paths:
            rp_norm = rp.replace("\\", "/")
            if not rp_norm.startswith("../../Textures/Equipment/"):
                errors.append(f"Non-canonical RelativeFilename '{rp}' (expected '../../Textures/Equipment/...')")
            if "/home/" in rp_norm or "/tmp/" in rp_norm:
                errors.append(f"Leaked absolute/temp prefix in RelativeFilename '{rp}'")
            resolved_tex = os.path.normpath(os.path.join(fbx_dir, rp_norm))
            if not os.path.isfile(resolved_tex):
                errors.append(f"RelativeFilename '{rp}' does not resolve to file on disk ('{resolved_tex}')")

    # ---- (B) Clean Blender 4.0.2 re-import verification ----
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    bpy.context.view_layer.update()

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if len(arms) != 0:
        errors.append(f"Re-import has {len(arms)} Armatures (expected 0)")
    if len(meshes) != 1:
        errors.append(f"Re-import has {len(meshes)} Meshes (expected 1)")
    if not meshes:
        raise RuntimeError(f"{file_key}: verification failed: {errors}")

    obj = meshes[0]
    me = obj.data

    if len(obj.modifiers) != 0:
        errors.append(f"Non-zero modifiers: {len(obj.modifiers)}")
    if len(obj.vertex_groups) != 0:
        errors.append(f"Non-zero vertex_groups: {len(obj.vertex_groups)}")
    if me.shape_keys is not None and len(me.shape_keys.key_blocks) > 0:
        errors.append(f"Non-zero shape_keys: {len(me.shape_keys.key_blocks)}")

    # Check re-imported object transform: bake_space_transform=True produces rot ≈ (+90, 0, 0), loc=(0,0,0), scale=(1,1,1)
    loc = tuple(float(v) for v in obj.location)
    scale = tuple(float(v) for v in obj.scale)
    rot_deg = tuple(math.degrees(float(v)) for v in obj.rotation_euler)
    if any(abs(v) > 1e-3 for v in loc):
        errors.append(f"Re-import non-zero location: {loc}")
    if any(abs(v - 1.0) > 1e-3 for v in scale):
        errors.append(f"Re-import non-unit scale: {scale}")
    if abs(rot_deg[0] - 90.0) > 0.5 or abs(rot_deg[1]) > 0.5 or abs(rot_deg[2]) > 0.5:
        errors.append(f"Re-import rotation_euler={rot_deg} (expected ~(+90, 0, 0) proving baked Y-up FBX)")

    # Topology & shading checks
    n_verts = len(me.vertices)
    n_faces = len(me.polygons)
    if n_verts <= 100 or n_faces <= 100:
        errors.append(f"Insufficient geometry: verts={n_verts}, faces={n_faces}")
    if len(me.uv_layers) < 1:
        errors.append("Missing UV layer (required for Unity tangentImportMode: 3)")

    sharp_edges = sum(1 for e in me.edges if e.use_edge_sharp)
    if sharp_edges != 0:
        errors.append(f"Sharp edges present on re-import: {sharp_edges}")
    smooth_faces = sum(1 for p in me.polygons if p.use_smooth)
    if smooth_faces != n_faces:
        errors.append(f"Not all polygons smooth-shaded: {smooth_faces}/{n_faces}")

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    loose_v = sum(1 for v in bm.verts if not v.link_faces)
    open_edges = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    islands = compute_connected_islands_bm(bm)
    bm.free()

    n_islands = len(islands)
    max_island = len(islands[0]) if islands else 0
    small_shards = sum(1 for comp in islands if len(comp) < 10) if max_island >= 200 else 0
    if loose_v != 0:
        errors.append(f"Loose verts present: {loose_v}")
    if small_shards != 0:
        errors.append(f"Tiny detached shards (<10v) present: {small_shards}")

    outward_dot = compute_outward_normal_score(obj)
    if outward_dot <= 0.0:
        errors.append(f"Inverted normals suspected: outward_dot={outward_dot:.4f} <= 0.0")

    # World bounds, grounding, centering & category proportion checks
    V = get_world_verts(obj)
    mn = V.min(axis=0)
    mx = V.max(axis=0)
    sz = mx - mn
    ctr = 0.5 * (mn + mx)

    if abs(ctr[0]) >= 0.005 or abs(ctr[1]) >= 0.005:
        errors.append(f"XY off-center: cx={ctr[0]:.5f}m cy={ctr[1]:.5f}m")
    if abs(mn[2]) >= 0.002:
        errors.append(f"Not flush-grounded at Z=0: min_z={mn[2]:.5f}m")
    if max(sz) >= 24.0:
        errors.append(f"Exceeds 24m VisualGuard cap: size={sz.tolist()}")

    (rx, ry, rz) = CATEGORY_BOUNDS_SPEC[slot]
    if not (rx[0] <= sz[0] <= rx[1] and ry[0] <= sz[1] <= ry[1] and rz[0] <= sz[2] <= rz[1]):
        errors.append(
            f"Size {tuple(round(float(x), 4) for x in sz)} outside {slot} spec X={rx}, Y={ry}, Z={rz}"
        )

    inner_gap_m: Optional[float] = None
    center_sep_m: Optional[float] = None
    lr_min_z_diff_mm: Optional[float] = None

    if slot in ("bot", "luv"):
        if n_islands < 2:
            errors.append(f"Paired slot '{slot}' has only {n_islands} island(s), expected >= 2")
        else:
            neg_idx = [vi for comp in islands if float(V[comp, 0].mean()) < 0.0 for vi in comp]
            pos_idx = [vi for comp in islands if float(V[comp, 0].mean()) >= 0.0 for vi in comp]
            if not neg_idx or not pos_idx:
                errors.append(f"Paired slot '{slot}' missing left/right separation: neg={len(neg_idx)} pos={len(pos_idx)}")
            else:
                neg_x = V[neg_idx, 0]
                pos_x = V[pos_idx, 0]
                inner_gap_m = float(pos_x.min() - neg_x.max())
                center_sep_m = float(0.5 * (pos_x.min() + pos_x.max()) - 0.5 * (neg_x.min() + neg_x.max()))
                lr_min_z_diff_mm = float(abs(V[pos_idx, 2].min() - V[neg_idx, 2].min()) * 1000.0)
                min_gap_req = 0.040 if slot == "luv" else 0.050
                if inner_gap_m < min_gap_req:
                    errors.append(f"Paired slot '{slot}' inner_gap={inner_gap_m:.4f}m < {min_gap_req:.3f}m (overlap risk!)")
                if lr_min_z_diff_mm >= 2.0:
                    errors.append(f"Paired slot '{slot}' L/R min_z diff={lr_min_z_diff_mm:.3f}mm >= 2.0mm")

    # Headline explicit regression assertions
    if file_key == "cal_t1_lt_espectro":
        if n_verts != 2832 or open_edges != 0 or n_islands != 1:
            errors.append(f"cal_t1_lt_espectro regression: verts={n_verts} (exp 2832), openE={open_edges} (exp 0), isls={n_islands} (exp 1)")
    elif file_key == "luv_t2_md_vanguarda":
        if n_verts != 7984 or n_islands != 2:
            errors.append(f"luv_t2_md_vanguarda regression: verts={n_verts} (exp 7984), isls={n_islands} (exp 2)")

    # Material & texture loading verification
    mat_names: List[str] = []
    used_mat_idx = {p.material_index for p in me.polygons}
    if len(me.materials) == 0:
        errors.append("Mesh has 0 material slots on re-import")
    for mi, mat in enumerate(me.materials):
        if mat is None:
            errors.append(f"Material slot {mi} is None")
            continue
        mat_names.append(mat.name)
        if re.search(r"\.\d{3}$", mat.name):
            errors.append(f"Material slot '{mat.name}' has forbidden Blender .001 suffix!")
        if mat.name in ("No Name", "Default-Material", ""):
            errors.append(f"Invalid placeholder material name: '{mat.name}'")
        if mi not in used_mat_idx:
            errors.append(f"Unused material slot {mi}: '{mat.name}' (0 faces assigned)")

        if not is_native_cad:
            if not re.match(rf"^{re.escape(file_key)}_(ArmorPlate|UnderSuit|ArmorTrim)$", mat.name):
                errors.append(f"Non-canonical PBR material name: '{mat.name}'")
            # Check linked texture images exist on disk (zero pink textures!)
            if mat.use_nodes and mat.node_tree and not mat.name.endswith("_ArmorTrim"):
                tex_nodes = [n for n in mat.node_tree.nodes if n.type == "TEX_IMAGE"]
                if not tex_nodes:
                    errors.append(f"Material '{mat.name}' lost its image texture nodes on FBX re-import!")
                for tn in tex_nodes:
                    if tn.image is None:
                        errors.append(f"Material '{mat.name}' has TEX_IMAGE with image=None")
                    else:
                        img_abs = os.path.normpath(bpy.path.abspath(tn.image.filepath))
                        if not os.path.isfile(img_abs):
                            errors.append(f"Material '{mat.name}' image missing on disk: '{tn.image.filepath}' -> '{img_abs}'")

    if file_key == NATIVE_CAD_DIADEMA_KEY:
        if mat_names != EXPECTED_DIADEMA_MATS:
            errors.append(f"elm_t3_diadema_astral native materials altered: {mat_names}")

    rec = {
        "key": file_key,
        "slot": slot,
        "bytes": file_bytes,
        "fbx_version": fbx_ver,
        "verts": n_verts,
        "faces": n_faces,
        "open_edges": open_edges,
        "islands": n_islands,
        "small_shards": small_shards,
        "sharp_edges": sharp_edges,
        "outward_dot": round(outward_dot, 4),
        "reimport_rot_deg": [round(r, 2) for r in rot_deg],
        "size_m": [round(float(x), 4) for x in sz],
        "center_m": [round(float(x), 5) for x in ctr],
        "min_z_m": round(float(mn[2]), 5),
        "inner_gap_m": round(inner_gap_m, 4) if inner_gap_m is not None else None,
        "center_sep_m": round(center_sep_m, 4) if center_sep_m is not None else None,
        "lr_min_z_diff_mm": round(lr_min_z_diff_mm, 3) if lr_min_z_diff_mm is not None else None,
        "materials": mat_names,
        "tex_relative_paths": sorted(set(tex_rel_paths)),
        "errors": errors,
        "ok": len(errors) == 0,
    }
    if errors:
        raise RuntimeError(f"VERIFICATION FAILED for {file_key}:\n  - " + "\n  - ".join(errors))
    return rec


# =============================================================================
# PER-ITEM DETERMINISTIC PIPELINE
# =============================================================================

def build_and_stage_one(
    file_key: str,
    stage_eq_dir: str,
    stage_tex_eq_dir: str,
    out_dir: str,
    dry_run: bool,
) -> Dict[str, Any]:
    slot = file_key.split("_")[0]
    src_m_fbx = os.path.join(EQ_DIR, f"{file_key}_M.fbx")
    if not os.path.isfile(src_m_fbx):
        raise FileNotFoundError(f"Missing source rigged mesh: {src_m_fbx}")

    # 1. Clean empty scene & read-only import of <key>_M.fbx
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_m_fbx)
    bpy.context.view_layer.update()

    meshes = [o for o in bpy.data.objects if o.type == "MESH" and len(o.data.vertices) > 0]
    if not meshes:
        raise RuntimeError(f"{file_key}: no non-empty MESH object found in {src_m_fbx}")

    # 2. Unrig & bake Armature*Mesh world matrix into 1:1 meters
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        wm = m.matrix_world.copy()
        m.modifiers.clear()
        m.vertex_groups.clear()
        if m.data.shape_keys is not None:
            m.shape_key_clear()
        m.parent = None
        m.matrix_world = wm

    for o in list(bpy.data.objects):
        if o not in meshes:
            bpy.data.objects.remove(o, do_unlink=True)
    for arm_data in list(bpy.data.armatures):
        bpy.data.armatures.remove(arm_data)

    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()

    piece = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    piece.name = file_key
    piece.data.name = f"{file_key}_Mesh"

    # 3. Non-destructive topology safety check (NO rim double-extrusion!)
    topo_hygiene = defensive_topology_hygiene(piece)

    # 4. Canonical real-world 1:1 showcase pose & grounding
    pose_info = pose_and_ground_piece(piece, slot, file_key)

    # 5. Post-transform normals & smooth shading cleanup (critical for normalImportMode: 0)
    clear_normals_and_smooth_shade(piece)
    if piece.data.has_custom_normals:
        raise RuntimeError(f"{file_key}: failed to clear custom split normals!")
    pre_export_outward_dot = compute_outward_normal_score(piece)
    if pre_export_outward_dot <= 0.0:
        raise RuntimeError(f"{file_key}: pre-export outward normal score <= 0 ({pre_export_outward_dot:.4f})")

    # 6. Clean material reconstruction & relative texture re-binding
    mat_names = rebuild_clean_materials(piece, file_key, stage_tex_eq_dir)

    # 7. Export to /tmp staged mirror first
    staged_fbx = os.path.join(stage_eq_dir, f"{file_key}.fbx")
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    piece.select_set(True)
    bpy.context.view_layer.objects.active = piece
    bpy.ops.export_scene.fbx(filepath=staged_fbx, **BASE_FBX_EXPORT_OPTS)

    # 8. Full binary parse_fbx + clean Blender re-import verification on staged FBX
    verify_rec = verify_fbx_binary_and_reimport(staged_fbx, file_key)
    verify_rec["hygiene"] = topo_hygiene
    verify_rec["pose"] = pose_info
    verify_rec["pre_export_outward_dot"] = round(pre_export_outward_dot, 4)
    verify_rec["built_materials"] = mat_names

    # 9. Clean in-place byte overwrite (ONLY if not --dry-run; NEVER unlink target or create temp files in Game/Assets/)
    if not dry_run:
        os.makedirs(out_dir, exist_ok=True)
        target_fbx = os.path.join(out_dir, f"{file_key}.fbx")
        if target_fbx.endswith("_M.fbx") or target_fbx.endswith("_F.fbx") or target_fbx.endswith(".meta"):
            raise RuntimeError(f"REFUSING to write protected path: {target_fbx}")
        shutil.copyfile(staged_fbx, target_fbx)
        verify_rec["written_path"] = target_fbx
    else:
        verify_rec["written_path"] = None

    gap_str = f" gap={verify_rec['inner_gap_m']:.3f}m" if verify_rec["inner_gap_m"] is not None else ""
    print(
        f"ALIGNED_OK {file_key:32s} V={verify_rec['verts']:5d} F={verify_rec['faces']:5d} "
        f"openE={verify_rec['open_edges']:3d} isl={verify_rec['islands']:2d} "
        f"mats={len(verify_rec['materials'])} sz={verify_rec['size_m']} "
        f"minZ={verify_rec['min_z_m']:+.4f} outDot={verify_rec['outward_dot']:.2f}{gap_str}",
        flush=True,
    )
    return verify_rec


# =============================================================================
# HEADLESS CYCLES CPU VISUAL QA RENDERER (--qa-out <tmp_dir>)
# =============================================================================

def _setup_cycles_studio(res_x: int, res_y: int, samples: int) -> None:
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False  # Mandatory on VM CPU (OIDN disabled)
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.06
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transmission_bounces = 1
    scene.cycles.transparent_max_bounces = 2
    scene.cycles.sample_clamp_direct = 6.0
    scene.cycles.sample_clamp_indirect = 3.5
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    vt_items = [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items]
    scene.view_settings.view_transform = "AgX" if "AgX" in vt_items else "Filmic"
    scene.view_settings.exposure = 0.25

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.025, 0.036, 0.052, 1.0)
        bg.inputs[1].default_value = 0.90


def _add_studio_lights_and_plinth(center: Vector, radius: float, min_z: float, rear_key: bool = False) -> None:
    def make_sun(name: str, dir_vec: Tuple[float, float, float], energy: float, color: Tuple[float, float, float], angle_deg: float) -> None:
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = color
        ld.angle = math.radians(angle_deg)
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.rotation_euler = Vector(dir_vec).normalized().to_track_quat("-Z", "Y").to_euler()
        lo.visible_camera = False

    if rear_key:
        # 3-Point studio lighting aimed cleanly at rear (+Y palms) + front rim (-Y)
        make_sun("KeySun",  ( 0.50, -0.70, -0.64), 3.6, (1.00, 0.97, 0.92), angle_deg=7.0)
        make_sun("FillSun", (-0.72, -0.52, -0.45), 1.8, (0.76, 0.90, 1.00), angle_deg=15.0)
        make_sun("RimSun",  (-0.25,  0.82, -0.52), 2.4, (0.74, 0.94, 1.00), angle_deg=10.0)
    else:
        # 3-Point studio lighting aimed cleanly at front (-Y) + back rim (+Y)
        make_sun("KeySun",  (-0.50,  0.70, -0.68), 3.4, (1.00, 0.97, 0.92), angle_deg=7.0)
        make_sun("FillSun", ( 0.72,  0.52, -0.45), 1.5, (0.72, 0.88, 1.00), angle_deg=15.0)
        make_sun("RimSun",  ( 0.25, -0.82, -0.52), 2.4, (0.74, 0.94, 1.00), angle_deg=10.0)

    # Grounded studio turntable disc directly under Z = min_z (~0.000m) to prove zero floating/sinking
    plinth_h = max(0.012, radius * 0.05)
    plinth_r = max(0.22, radius * 1.35)
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=48,
        radius=plinth_r,
        depth=plinth_h,
        location=(center.x, center.y, min_z - 0.5 * plinth_h - 0.0008),
    )
    plinth = bpy.context.active_object
    plinth.name = "StudioPlinth"
    pmat = bpy.data.materials.new("StudioPlinthMat")
    pmat.use_nodes = True
    bsdf = pmat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.045, 0.058, 0.078, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.78
    bsdf.inputs["Metallic"].default_value = 0.12
    plinth.data.materials.append(pmat)


def _render_fbx_angle(
    fbx_path: str,
    out_png: str,
    res: int,
    samples: int,
    az_deg: float,
    elev_deg: float,
    dist_mult: float = 2.55,
    rear_key: bool = False,
) -> Dict[str, Any]:
    """
    Re-imports the exported base `.fbx` FRESH with ZERO texture overrides
    (so any broken relative texture link would render magenta!) and renders
    using Cycles CPU (`use_denoising=False`).
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    bpy.context.view_layer.update()

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError(f"QA render failed: no mesh in {fbx_path}")
    obj = meshes[0]
    V = get_world_verts(obj)
    mn = Vector(V.min(axis=0).tolist())
    mx = Vector(V.max(axis=0).tolist())
    sz = mx - mn
    ctr = 0.5 * (mn + mx)
    rad = max(0.08, 0.5 * sz.length)

    _setup_cycles_studio(res, res, samples=samples)
    _add_studio_lights_and_plinth(ctr, rad, float(mn.z), rear_key=rear_key)

    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 50.0
    cam_d.clip_start = 0.01
    cam_d.clip_end = 100.0
    cam_o = bpy.data.objects.new("QACam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    bpy.context.scene.camera = cam_o

    az = math.radians(az_deg)
    el = math.radians(elev_deg)
    dist = rad * dist_mult
    # Blender front is -Y, so az=0 puts camera directly on -Y facing front!
    cam_pos = ctr + Vector((
        math.sin(az) * math.cos(el) * dist,
        -math.cos(az) * math.cos(el) * dist,
        math.sin(el) * dist,
    ))
    cam_o.location = cam_pos
    cam_o.rotation_euler = (ctr - cam_pos).normalized().to_track_quat("-Z", "Y").to_euler()

    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)

    return {
        "verts": len(obj.data.vertices),
        "faces": len(obj.data.polygons),
        "mats": len(obj.data.materials),
        "dims": (float(sz.x), float(sz.y), float(sz.z)),
    }


def _compose_contact_sheet(
    title: str,
    tiles: Sequence[Dict[str, Any]],
    cols: int,
    out_path: str,
    tile_w: int,
    tile_h: int,
) -> None:
    from PIL import Image, ImageDraw, ImageFont

    pad = 12
    hdr_h = 54
    lbl_h = 46
    rows = max(1, math.ceil(len(tiles) / float(cols)))
    W = pad + cols * (tile_w + pad)
    H = hdr_h + pad + rows * (tile_h + lbl_h + pad)
    canvas = Image.new("RGB", (W, H), (12, 17, 23))
    draw = ImageDraw.Draw(canvas)

    name_pt = 12 if tile_w >= 240 else max(8, int(round(tile_w * 12.0 / 240.0)))
    sub_pt = 11 if tile_w >= 240 else max(8, int(round(tile_w * 11.0 / 240.0)))
    try:
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 19)
        font_name = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", name_pt)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", sub_pt)
    except Exception:
        font_title = font_name = font_sub = ImageFont.load_default()

    def fit_text(text: str, font: Any, max_w: int) -> str:
        if max_w <= 20:
            return text
        if draw.textbbox((0, 0), text, font=font)[2] <= max_w:
            return text
        ell = "..."
        lo, hi = 1, len(text)
        while lo < hi:
            mid = (lo + hi + 1) // 2
            if draw.textbbox((0, 0), text[:mid] + ell, font=font)[2] <= max_w:
                lo = mid
            else:
                hi = mid - 1
        return text[:lo] + ell

    draw.rectangle([(0, 0), (W, hdr_h)], fill=(18, 28, 38))
    draw.line([(0, hdr_h - 1), (W, hdr_h - 1)], fill=(64, 196, 175), width=2)
    draw.text((16, 16), fit_text(title, font_title, W - 32), fill=(195, 245, 232), font=font_title)

    max_lbl_w = tile_w - 14
    for idx, t in enumerate(tiles):
        r = idx // cols
        c = idx % cols
        x = pad + c * (tile_w + pad)
        y = hdr_h + pad + r * (tile_h + lbl_h + pad)
        draw.rectangle(
            [(x - 1, y - 1), (x + tile_w, y + tile_h + lbl_h)],
            fill=(20, 27, 36),
            outline=(52, 82, 96),
            width=1,
        )
        im = Image.open(t["png"]).convert("RGB").resize((tile_w, tile_h), Image.LANCZOS)
        canvas.paste(im, (x, y))
        draw.text((x + 7, y + tile_h + 6), fit_text(t["label"], font_name, max_lbl_w), fill=(238, 248, 245), font=font_name)
        draw.text((x + 7, y + tile_h + 24), fit_text(t["sub"], font_sub, max_lbl_w), fill=(150, 192, 206), font=font_sub)

    canvas.save(out_path)
    print(f"QA_SHEET {out_path} ({W}x{H}, {len(tiles)} tiles)", flush=True)


def render_qa_suite(
    target_keys: Sequence[str],
    fbx_dir: str,
    qa_out: str,
    samples: int,
    tile_res: int,
) -> List[str]:
    os.makedirs(qa_out, exist_ok=True)
    tile_dir = os.path.join(qa_out, "_tiles")
    os.makedirs(tile_dir, exist_ok=True)

    rendered_sheets: List[str] = []

    def render_group_sheet(
        sheet_name: str,
        title: str,
        keys: Sequence[str],
        cols: int,
        az_deg: float,
        elev_deg: float,
        dist_mult: float = 2.55,
    ) -> None:
        if not keys:
            return
        tiles = []
        for k in keys:
            fbx_p = os.path.join(fbx_dir, f"{k}.fbx")
            png_p = os.path.join(tile_dir, f"{k}_main.png")
            info = _render_fbx_angle(fbx_p, png_p, tile_res, samples, az_deg, elev_deg, dist_mult)
            sx, sy, sz = info["dims"]
            tiles.append({
                "png": png_p,
                "label": k,
                "sub": f"V={info['verts']} M={info['mats']} | {sx:.2f}x{sy:.2f}x{sz:.2f}m",
            })
        out_sheet = os.path.join(qa_out, sheet_name)
        _compose_contact_sheet(title, tiles, cols, out_sheet, tile_res, tile_res)
        rendered_sheets.append(out_sheet)

    eq_keys = [k for k in target_keys if k.startswith("eq_")]
    cal_keys = [k for k in target_keys if k.startswith("cal_")]
    elm_keys = [k for k in target_keys if k.startswith("elm_")]
    luv_keys = [k for k in target_keys if k.startswith("luv_")]
    bot_keys = [k for k in target_keys if k.startswith("bot_")]

    render_group_sheet(
        "qa_sheet_1_chestplates_eq.png",
        f"M1a Base Equipment QA (1/5) — Chestplates eq_* ({len(eq_keys)} items, Cycles CPU)",
        eq_keys,
        cols=5,
        az_deg=22.0,
        elev_deg=14.0,
        dist_mult=2.55,
    )
    render_group_sheet(
        "qa_sheet_2_pants_helmets_cal_elm.png",
        f"M1a Base Equipment QA (2/5) — Pants cal_* ({len(cal_keys)}) + Helmets elm_* ({len(elm_keys)})",
        cal_keys + elm_keys,
        cols=6,
        az_deg=22.0,
        elev_deg=14.0,
        dist_mult=2.55,
    )
    render_group_sheet(
        "qa_sheet_3_gloves_boots_luv_bot.png",
        f"M1a Base Equipment QA (3/5) — Gloves luv_* ({len(luv_keys)}) + Boots bot_* ({len(bot_keys)}) [Hero 3/4]",
        luv_keys + bot_keys,
        cols=6 if len(luv_keys) + len(bot_keys) >= 6 else max(1, len(luv_keys) + len(bot_keys)),
        az_deg=28.0,
        elev_deg=12.0,
        dist_mult=2.45,
    )

    # Sheet 4: High-res multi-angle closeups (Front 0°, Hero 3/4 28°, Side 78°) for headline items
    headline_candidates = [
        "cal_t1_lt_espectro",
        "luv_t2_md_vanguarda",
        "luv_t3_luvas_conduite",
        "elm_t1_md_explorador",
        "elm_t3_diadema_astral",
        "bot_t1_lt_espectro",
    ]
    headline_keys = [k for k in headline_candidates if k in target_keys]
    if headline_keys:
        close_res = max(tile_res, 300) if tile_res >= 280 else tile_res
        close_samples = samples
        angles = [
            ("FRONT 0deg", 0.0, 10.0),
            ("HERO 3/4 28deg", 28.0, 14.0),
            ("SIDE 78deg", 78.0, 12.0),
        ]
        close_tiles = []
        for k in headline_keys:
            fbx_p = os.path.join(fbx_dir, f"{k}.fbx")
            for ang_tag, az, el in angles:
                png_p = os.path.join(tile_dir, f"{k}_close_{int(az)}.png")
                info = _render_fbx_angle(fbx_p, png_p, close_res, close_samples, az, el, dist_mult=2.30)
                sx, sy, sz = info["dims"]
                close_tiles.append({
                    "png": png_p,
                    "label": f"{k}  [{ang_tag}]",
                    "sub": f"V={info['verts']} F={info['faces']} M={info['mats']} | {sx:.2f}x{sy:.2f}x{sz:.2f}m",
                })
        out_close = os.path.join(qa_out, "qa_sheet_4_headline_closeups.png")
        _compose_contact_sheet(
            "M1a Base Equipment QA (4/5) — Headline Fixes Multi-Angle Closeups (Front / 3/4 / Side)",
            close_tiles,
            cols=3,
            out_path=out_close,
            tile_w=close_res,
            tile_h=close_res,
        )
        rendered_sheets.append(out_close)

    # Sheet 5: Dedicated Gloves Front (-Y Dorsal) & Rear (+Y Palm) Verification Sheet (all luv_* pairs)
    if luv_keys:
        glove_res = tile_res
        glove_samples = samples
        glove_tiles = []
        for k in luv_keys:
            fbx_p = os.path.join(fbx_dir, f"{k}.fbx")
            for view_tag, az, el, is_rear in (
                ("FRONT -Y", 0.0, 8.0, False),
                ("REAR +Y PALM", 180.0, 8.0, True),
            ):
                png_p = os.path.join(tile_dir, f"{k}_glove_{int(az)}.png")
                info = _render_fbx_angle(
                    fbx_p,
                    png_p,
                    glove_res,
                    glove_samples,
                    az,
                    el,
                    dist_mult=2.30,
                    rear_key=is_rear,
                )
                sx, sy, sz = info["dims"]
                glove_tiles.append({
                    "png": png_p,
                    "label": f"{k} [{view_tag}]",
                    "sub": f"V={info['verts']} M={info['mats']} | {sx:.2f}x{sy:.2f}x{sz:.2f}m",
                })
        out_gloves = os.path.join(qa_out, "qa_sheet_5_gloves_front_rear_palms.png")
        glove_cols = 6 if len(luv_keys) >= 3 else 2 * len(luv_keys)
        _compose_contact_sheet(
            f"M1a Base Equipment QA (5/5) — Gloves Front (-Y Dorsal) & Rear (+Y Palm) Thumb Verification ({len(luv_keys)} pairs)",
            glove_tiles,
            cols=glove_cols,
            out_path=out_gloves,
            tile_w=glove_res,
            tile_h=glove_res,
        )
        rendered_sheets.append(out_gloves)

    return rendered_sheets


# =============================================================================
# MAIN ENTRYPOINT
# =============================================================================

def main() -> None:
    args = parse_args()

    # Enforce strict repository-root safety boundary for --qa-out and --report
    qa_out = assert_outside_repo(args.qa_out, "--qa-out") if args.qa_out else ""
    report_path = assert_outside_repo(args.report, "--report") if args.report else ""
    out_dir = os.path.abspath(args.out_dir)

    all_keys = discover_canonical_keys(EQ_DIR)
    slots = {s.strip() for s in args.slots.split(",") if s.strip()}
    only = {k.strip() for k in args.only.split(",") if k.strip()}
    unknown_only = sorted(only - set(all_keys))
    if unknown_only:
        raise ValueError(f"Unknown keys in --only: {unknown_only}")

    targets = [k for k in all_keys if k.split("_")[0] in slots and (not only or k in only)]
    if not targets:
        raise ValueError("No target keys matched --slots / --only filters.")

    print(
        f"=== ALIGN BASE EQUIPMENT FBXs AAA ===\n"
        f"  targets={len(targets)}/{len(all_keys)} slots={sorted(slots)} "
        f"mode={'VERIFY_ONLY' if args.verify_only else ('DRY_RUN' if args.dry_run else 'BUILD_IN_PLACE')} "
        f"out_dir={out_dir}",
        flush=True,
    )

    # Pre-run SHA-256 lock on all 110 _M/_F and 165 .meta files
    before_hashes = snapshot_protected_hashes(EQ_DIR)
    print(f"  LOCKED 110 _M/_F SHA-256 = {before_hashes['combined_mf']}", flush=True)
    print(f"  LOCKED 165 .meta SHA-256 = {before_hashes['combined_meta']}", flush=True)

    results: Dict[str, Any] = {}
    failures: List[str] = []
    qa_sheets: List[str] = []

    if args.verify_only:
        # Check directory cleanliness when auditing canonical EQ_DIR
        if os.path.realpath(out_dir) == os.path.realpath(EQ_DIR):
            entries = os.listdir(EQ_DIR)
            if len(entries) != 330:
                failures.append(f"EQ_DIR entry count is {len(entries)}, expected 330 (165 fbx + 165 meta)")
        for k in targets:
            fbx_p = os.path.join(out_dir, f"{k}.fbx")
            try:
                rec = verify_fbx_binary_and_reimport(fbx_p, k)
                results[k] = rec
                gap_str = f" gap={rec['inner_gap_m']:.3f}m" if rec["inner_gap_m"] is not None else ""
                print(
                    f"VERIFY_OK  {k:32s} V={rec['verts']:5d} openE={rec['open_edges']:3d} isl={rec['islands']:2d} "
                    f"mats={len(rec['materials'])} sz={rec['size_m']} minZ={rec['min_z_m']:+.4f}{gap_str}",
                    flush=True,
                )
            except Exception as exc:
                failures.append(str(exc))
                print(f"VERIFY_FAIL {k}: {exc}", flush=True)
    else:
        # Stage all exports inside an auto-cleaned /tmp mirror matching Resources/Models/Equipment <-> ../../Textures/Equipment
        with tempfile.TemporaryDirectory(prefix="m1a_base_align_stage_") as stage_root:
            os.chmod(stage_root, 0o700)
            stage_eq_dir = os.path.join(stage_root, "Resources", "Models", "Equipment")
            stage_tex_link = os.path.join(stage_root, "Resources", "Textures")
            os.makedirs(stage_eq_dir, exist_ok=True)
            os.symlink(TEX_ROOT_DIR, stage_tex_link)
            stage_tex_eq_dir = os.path.join(stage_tex_link, "Equipment")

            for k in targets:
                try:
                    rec = build_and_stage_one(
                        file_key=k,
                        stage_eq_dir=stage_eq_dir,
                        stage_tex_eq_dir=stage_tex_eq_dir,
                        out_dir=out_dir,
                        dry_run=args.dry_run,
                    )
                    results[k] = rec
                except Exception as exc:
                    failures.append(str(exc))
                    print(f"BUILD_FAIL {k}: {exc}", flush=True)

            # If --dry-run AND --qa-out, render from stage_eq_dir before temp cleanup
            if qa_out and args.dry_run and not failures:
                qa_sheets = render_qa_suite(targets, stage_eq_dir, qa_out, args.qa_samples, args.qa_tile)

    # Post-run SHA-256 verification on all 110 _M/_F and 165 .meta files
    after_hashes = verify_protected_hashes_unchanged(before_hashes, EQ_DIR)
    print(f"  POST-RUN 110 _M/_F SHA-256 VERIFIED = {after_hashes['combined_mf']}", flush=True)
    print(f"  POST-RUN 165 .meta SHA-256 VERIFIED = {after_hashes['combined_meta']}", flush=True)

    # Render QA contact sheets from on-disk out_dir AFTER stage cleanup (proves relative paths work independently!)
    if qa_out and not args.dry_run and not failures:
        qa_sheets = render_qa_suite(targets, out_dir, qa_out, args.qa_samples, args.qa_tile)

    summary = {
        "mode": "verify_only" if args.verify_only else ("dry_run" if args.dry_run else "build_in_place"),
        "target_count": len(targets),
        "passed_count": len(results),
        "failed_count": len(failures),
        "combined_110_mf_sha256": after_hashes["combined_mf"],
        "combined_165_meta_sha256": after_hashes["combined_meta"],
        "qa_sheets": qa_sheets,
        "failures": failures,
        "items": results,
    }

    if report_path:
        os.makedirs(os.path.dirname(report_path) or ".", exist_ok=True)
        with open(report_path, "w", encoding="utf-8") as f:
            json.dump(summary, f, indent=2)
        print(f"WROTE_REPORT {report_path} (items={len(results)}, failures={len(failures)})", flush=True)

    if failures:
        print(f"\nFAILED ({len(failures)} errors):", flush=True)
        for err in failures:
            print("  *", err, flush=True)
        sys.exit(1)

    print(f"\nALL {len(results)}/{len(targets)} BASE EQUIPMENT FBXs PASSED 100%!", flush=True)


if __name__ == "__main__":
    try:
        main()
    except SystemExit:
        raise
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
