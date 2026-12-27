#!/usr/bin/env python3
"""
Permanent mesh integrity audit script for all 117 monster/boss FBXs in
Game/Assets/Resources/Models/.

Usage:
  blender --background --factory-startup --python \
    Game/BlenderSource/Scripts/audit_all_monsters_mesh_integrity.py

Outputs:
  /tmp/all_monsters_mesh_audit_after.json
  Clean before-vs-after summary comparing /tmp/all_monsters_mesh_audit.json
  against /tmp/all_monsters_mesh_audit_after.json, plus:
    - monster_devorador_crosta world bbox vs KharDunCrabRigTests.cs:387-388
    - .001 material suffix mismatches (fbx_mats vs meta_mats) across all 117
    - sm_sakura_dragon.fbx size/contents summary
"""

from collections import deque
import json
import os
import re
import sys
import time

import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
MODELS_ROOT = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models")
BEFORE_JSON = "/tmp/all_monsters_mesh_audit.json"
AFTER_JSON = "/tmp/all_monsters_mesh_audit_after.json"

FULL_MONSTER_DIRS = [
    "Fase2",
    "FerrumIX/Bosses",
    "FerrumIX/Monsters",
    "MiragemDeVidro/Bosses",
    "Monsters",
    "NoZero/Bosses",
    "NoZero/Monsters",
    "PlanetaryMonsters",
    "SelvaVyr/Bosses",
    "SpaceMonsters",
    "StrategicMiniBosses",
    "VaelMora/Bosses",
    "VaelMora/Mobs",
]

RE_EXT_MAT = re.compile(
    r"-\s+first:\s*\r?\n\s+type:\s*UnityEngine:Material\s*\r?\n"
    r"\s+assembly:\s*UnityEngine\.CoreModule\s*\r?\n\s+name:\s*(.+?)\s*\r?\n"
    r"\s+second:\s*\{fileID:\s*2100000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*2\}",
    re.MULTILINE,
)


def discover_monster_fbxs():
    found = []
    for rel_dir in FULL_MONSTER_DIRS:
        abs_dir = os.path.join(MODELS_ROOT, rel_dir.replace("/", os.sep))
        if not os.path.isdir(abs_dir):
            continue
        for fn in sorted(os.listdir(abs_dir)):
            if fn.endswith(".fbx"):
                found.append((rel_dir, fn, f"{rel_dir}/{fn}"))

    kd_dir = os.path.join(MODELS_ROOT, "KharDun")
    if os.path.isdir(kd_dir):
        for fn in sorted(os.listdir(kd_dir)):
            if fn.endswith(".fbx") and (
                fn.startswith(("monster_", "boss_", "khardun_scout_"))
                or fn == "cavern_stone_monster.fbx"
            ):
                found.append(("KharDun", fn, f"KharDun/{fn}"))

    vm_dir = os.path.join(MODELS_ROOT, "VaelMora")
    if os.path.isdir(vm_dir):
        for fn in sorted(os.listdir(vm_dir)):
            if fn.endswith(".fbx") and fn.startswith(("boss_", "monster_", "mob_")):
                found.append(("VaelMora", fn, f"VaelMora/{fn}"))

    found.sort(key=lambda t: t[2])
    return found


def read_meta_mats(abs_fbx):
    meta_path = abs_fbx + ".meta"
    if not os.path.exists(meta_path):
        return []
    with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
        txt = f.read()
    return [m.group(1).strip() for m in RE_EXT_MAT.finditer(txt)]


def count_binary_fbx_embedded_media(abs_fbx):
    """Lightweight scan of FBX file for Video/Embedded image markers and AnimStacks."""
    size_bytes = os.path.getsize(abs_fbx)
    with open(abs_fbx, "rb") as f:
        data = f.read()
    is_binary = data.startswith(b"Kaydara FBX Binary")
    # Count PNG / JPEG magic occurrences inside binary FBX as rough embedded-media indicator
    png_count = data.count(b"\x89PNG\r\n\x1a\n")
    jpg_count = data.count(b"\xff\xd8\xff\xe0") + data.count(b"\xff\xd8\xff\xe1")
    return {
        "size_bytes": size_bytes,
        "size_mb": round(size_bytes / (1024.0 * 1024.0), 3),
        "is_binary": is_binary,
        "embedded_png_headers": png_count,
        "embedded_jpg_headers": jpg_count,
    }


def compute_ray_inward_pct(bm, diag, max_samples=300):
    """Sample up to max_samples faces and check odd crossing count along face normal."""
    faces = [f for f in bm.faces if f.calc_area() > 1e-12 and f.normal.length > 1e-6]
    if not faces:
        return 0.0
    n = len(faces)
    if n > max_samples:
        step = n / float(max_samples)
        sampled = [faces[int(i * step)] for i in range(max_samples)]
    else:
        sampled = faces

    bvh = BVHTree.FromBMesh(bm, epsilon=0.0)
    eps = max(diag * 1e-4, 1e-5)
    inward = 0
    valid = 0
    for f in sampled:
        direction = f.normal.normalized()
        origin = f.calc_center_median() + direction * eps
        crossings = 0
        for _ in range(24):
            loc, norm, idx, dist = bvh.ray_cast(origin, direction, diag * 4.0)
            if loc is None:
                break
            crossings += 1
            origin = loc + direction * eps
        if crossings % 2 == 1:
            inward += 1
        valid += 1
    return round(100.0 * inward / max(valid, 1), 2)


def analyze_mesh_object(obj, bone_names, is_skinned_context):
    me = obj.data
    mw = obj.matrix_world
    neg_scale = (mw.determinant() < 0.0)

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.transform(mw)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    bm.normal_update()

    v_count = len(bm.verts)
    f_count = len(bm.faces)
    e_count = len(bm.edges)

    bnd = 0
    nm = 0
    flip_e = 0
    man_e = 0
    for e in bm.edges:
        lf = len(e.link_faces)
        if lf == 1:
            bnd += 1
        elif lf == 2:
            man_e += 1
            l0, l1 = e.link_loops[0], e.link_loops[1]
            if l0.vert == l1.vert:
                flip_e += 1
        elif lf > 2:
            nm += 1

    deg = sum(1 for f in bm.faces if f.calc_area() < 1e-12)

    # Connected face islands
    visited = set()
    islands = 0
    single = 0
    small4 = 0
    for f in bm.faces:
        if f.index in visited:
            continue
        islands += 1
        q = deque([f])
        visited.add(f.index)
        cnt = 0
        while q:
            cur = q.popleft()
            cnt += 1
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in visited:
                        visited.add(nf.index)
                        q.append(nf)
        if cnt == 1:
            single += 1
        if cnt < 4:
            small4 += 1

    # Duplicate vertices via KDTree (world space, 1e-5)
    dup_v = 0
    if v_count > 0:
        kd = KDTree(v_count)
        for i, v in enumerate(bm.verts):
            kd.insert(v.co, i)
        kd.balance()
        for i, v in enumerate(bm.verts):
            hits = kd.find_range(v.co, 1e-5)
            if len(hits) > 1:
                dup_v += 1

    # Signed volume & bbox
    vol = 0.0
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    for v in bm.verts:
        co = v.co
        if co.x < mn.x: mn.x = co.x
        if co.y < mn.y: mn.y = co.y
        if co.z < mn.z: mn.z = co.z
        if co.x > mx.x: mx.x = co.x
        if co.y > mx.y: mx.y = co.y
        if co.z > mx.z: mx.z = co.z
    for f in bm.faces:
        vs = f.verts
        if len(vs) >= 3:
            v0 = vs[0].co
            for k in range(1, len(vs) - 1):
                vol += v0.dot(vs[k].co.cross(vs[k + 1].co)) / 6.0

    diag = (mx - mn).length if v_count > 0 else 1.0
    bnd_pct = (100.0 * bnd / e_count) if e_count > 0 else 0.0
    ray_inward_pct = None
    if f_count > 0 and bnd_pct < 2.0:
        ray_inward_pct = compute_ray_inward_pct(bm, diag, max_samples=300)

    bm.free()

    # Unweighted vertices
    unw = 0
    if is_skinned_context and len(me.vertices) > 0:
        valid_vg_indices = set()
        for vg in obj.vertex_groups:
            if not bone_names or vg.name in bone_names:
                valid_vg_indices.add(vg.index)
        if not valid_vg_indices:
            unw = len(me.vertices)
        else:
            for vert in me.vertices:
                wsum = 0.0
                for g in vert.groups:
                    if g.group in valid_vg_indices and g.weight > 1e-6:
                        wsum += g.weight
                        break
                if wsum <= 1e-6:
                    unw += 1

    uvs = len(me.uv_layers)
    mats = [m.name for m in me.materials if m is not None]

    return {
        "name": obj.name,
        "v": v_count,
        "f": f_count,
        "e": e_count,
        "bnd": bnd,
        "nm": nm,
        "deg": deg,
        "islands": islands,
        "single": single,
        "small4": small4,
        "flip_e": flip_e,
        "man_e": man_e,
        "vol": round(abs(vol), 4),
        "signed_vol": round(vol, 4),
        "dup_v": dup_v,
        "unw": unw,
        "uvs": uvs,
        "mats": mats,
        "neg_scale": neg_scale,
        "ray_inward_pct": ray_inward_pct,
        "bbox_min": [round(mn.x, 5), round(mn.y, 5), round(mn.z, 5)] if v_count > 0 else [0, 0, 0],
        "bbox_max": [round(mx.x, 5), round(mx.y, 5), round(mx.z, 5)] if v_count > 0 else [0, 0, 0],
    }


def audit_one_fbx(rel_dir, fn, rel_path):
    abs_fbx = os.path.join(MODELS_ROOT, rel_path.replace("/", os.sep))
    size_kb = round(os.path.getsize(abs_fbx) / 1024.0, 1)
    meta_mats = read_meta_mats(abs_fbx)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    issues = []
    try:
        bpy.ops.import_scene.fbx(filepath=abs_fbx)
        import_ok = True
    except Exception as exc:
        import_ok = False
        issues.append(f"import_error: {exc}")
        return {
            "dir": rel_dir,
            "file": fn,
            "path": rel_path,
            "size_kb": size_kb,
            "import_ok": False,
            "meshes": [],
            "bones": 0,
            "actions": 0,
            "issues": issues,
            "meta_mats": meta_mats,
            "v": 0, "f": 0, "e": 0, "bnd": 0, "bnd_pct": 0.0,
            "nm": 0, "deg": 0, "islands": 0, "single": 0, "small4": 0,
            "flip_e": 0, "flip_pct": 0.0, "dup_v": 0, "dup_pct": 0.0,
            "unw": 0, "unw_pct": 0.0, "neg_scale": False, "uvs": 0,
            "fbx_mats": [], "ray_inward_pct": None,
        }

    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bone_names = set()
    for arm in armatures:
        for b in arm.data.bones:
            bone_names.add(b.name)
    bones = len(bone_names)
    actions = len(bpy.data.actions)

    mesh_reports = []
    total_v = total_f = total_e = total_bnd = total_nm = total_deg = 0
    total_isl = total_s1 = total_s4 = total_flip = total_man = total_dup = total_unw = 0
    neg_scale_any = False
    uvs_min = 999
    fbx_mats = []
    seen_mats = set()
    ray_vals = []
    ray_weights = []

    for mobj in meshes:
        has_arm_mod = any(mod.type == "ARMATURE" for mod in mobj.modifiers)
        is_skinned = has_arm_mod or (mobj.parent is not None and mobj.parent.type == "ARMATURE")
        mr = analyze_mesh_object(mobj, bone_names, is_skinned)
        mesh_reports.append(mr)

        total_v += mr["v"]
        total_f += mr["f"]
        total_e += mr["e"]
        total_bnd += mr["bnd"]
        total_nm += mr["nm"]
        total_deg += mr["deg"]
        total_isl += mr["islands"]
        total_s1 += mr["single"]
        total_s4 += mr["small4"]
        total_flip += mr["flip_e"]
        total_man += mr["man_e"]
        total_dup += mr["dup_v"]
        total_unw += mr["unw"]
        neg_scale_any = neg_scale_any or mr["neg_scale"]
        if mr["uvs"] < uvs_min:
            uvs_min = mr["uvs"]
        for mn in mr["mats"]:
            if mn not in seen_mats:
                seen_mats.add(mn)
                fbx_mats.append(mn)
        if mr["ray_inward_pct"] is not None and mr["f"] > 0:
            ray_vals.append(mr["ray_inward_pct"] * mr["f"])
            ray_weights.append(mr["f"])

    if uvs_min == 999:
        uvs_min = 0

    bnd_pct = round(100.0 * total_bnd / total_e, 2) if total_e > 0 else 0.0
    flip_pct = round(100.0 * total_flip / total_man, 2) if total_man > 0 else 0.0
    dup_pct = round(100.0 * total_dup / total_v, 2) if total_v > 0 else 0.0
    unw_pct = round(100.0 * total_unw / total_v, 2) if total_v > 0 else 0.0
    ray_inward_pct = round(sum(ray_vals) / sum(ray_weights), 2) if ray_weights else None

    if any(".001" in m for m in fbx_mats):
        issues.append("fbx_mat_001_suffix")
    if any(".001" in m for m in meta_mats):
        issues.append("meta_mat_001_suffix")
    if bnd_pct >= 5.0:
        issues.append(f"open_bnd_{bnd_pct}")
    if total_s1 > 0:
        issues.append(f"single_tri_{total_s1}")
    if total_unw > 0:
        issues.append(f"unweighted_{total_unw}")

    return {
        "dir": rel_dir,
        "file": fn,
        "path": rel_path,
        "size_kb": size_kb,
        "import_ok": import_ok,
        "meshes": mesh_reports,
        "bones": bones,
        "actions": actions,
        "issues": issues,
        "meta_mats": meta_mats,
        "v": total_v,
        "f": total_f,
        "e": total_e,
        "bnd": total_bnd,
        "bnd_pct": bnd_pct,
        "nm": total_nm,
        "deg": total_deg,
        "islands": total_isl,
        "single": total_s1,
        "small4": total_s4,
        "flip_e": total_flip,
        "flip_pct": flip_pct,
        "dup_v": total_dup,
        "dup_pct": dup_pct,
        "unw": total_unw,
        "unw_pct": unw_pct,
        "neg_scale": neg_scale_any,
        "uvs": uvs_min,
        "fbx_mats": fbx_mats,
        "ray_inward_pct": ray_inward_pct,
    }


def main():
    t0 = time.time()
    entries = discover_monster_fbxs()
    print(f"[AUDIT] Discovered {len(entries)} monster/boss FBXs under {MODELS_ROOT}")

    results = []
    for i, (rel_dir, fn, rel_path) in enumerate(entries, 1):
        rec = audit_one_fbx(rel_dir, fn, rel_path)
        results.append(rec)
        if i % 20 == 0 or i == len(entries):
            print(f"[AUDIT] Progress {i}/{len(entries)} ({time.time() - t0:.1f}s) last={rel_path}")

    with open(AFTER_JSON, "w", encoding="utf-8") as f:
        json.dump(results, f, indent=2)
    print(f"[AUDIT] Wrote {AFTER_JSON} ({len(results)} entries) in {time.time() - t0:.1f}s")

    # Compare before vs after
    if os.path.exists(BEFORE_JSON):
        with open(BEFORE_JSON, "r", encoding="utf-8") as f:
            before_list = json.load(f)
        before_map = {x["path"]: x for x in before_list}
        after_map = {x["path"]: x for x in results}

        def summarize(lst):
            total_v = sum(x["v"] for x in lst)
            total_f = sum(x["f"] for x in lst)
            total_mb = sum(x["size_kb"] for x in lst) / 1024.0
            bnd_0 = sum(1 for x in lst if x["bnd_pct"] == 0.0)
            bnd_lt1 = sum(1 for x in lst if x["bnd_pct"] < 1.0)
            bnd_gt5 = sum(1 for x in lst if x["bnd_pct"] >= 5.0)
            bnd_gt15 = sum(1 for x in lst if x["bnd_pct"] >= 15.0)
            s1_sum = sum(x["single"] for x in lst)
            s1_nonzero = sum(1 for x in lst if x["single"] > 0)
            dup_nonzero = sum(1 for x in lst if x["dup_v"] > 0)
            unw_nonzero = sum(1 for x in lst if x["unw"] > 0)
            mat_001_fbx = sum(1 for x in lst if any(".001" in m for m in x.get("fbx_mats", [])))
            mat_001_meta = sum(1 for x in lst if any(".001" in m for m in x.get("meta_mats", [])))
            nm_nonzero = sum(1 for x in lst if x["nm"] > 0)
            return {
                "count": len(lst),
                "total_v": total_v,
                "total_f": total_f,
                "total_mb": round(total_mb, 2),
                "bnd_eq_0": bnd_0,
                "bnd_lt_1pct": bnd_lt1,
                "bnd_ge_5pct": bnd_gt5,
                "bnd_ge_15pct": bnd_gt15,
                "single_tri_sum": s1_sum,
                "single_tri_models": s1_nonzero,
                "dup_models": dup_nonzero,
                "unw_models": unw_nonzero,
                "nm_models": nm_nonzero,
                "fbx_mat_001_models": mat_001_fbx,
                "meta_mat_001_models": mat_001_meta,
            }

        sb = summarize(before_list)
        sa = summarize(results)
        print("\n=== BEFORE vs AFTER SUMMARY (ALL 117 MONSTERS/BOSSES) ===")
        for k in sb:
            print(f"  {k:22s}: {sb[k]} -> {sa[k]}")

        # Closed-mesh ray_inward_pct stats
        ray_checked = [x for x in results if x["ray_inward_pct"] is not None]
        ray_gt5 = [x for x in ray_checked if x["ray_inward_pct"] >= 5.0]
        print(f"\n=== CLOSED-MESH RAY INWARD CHECK (bnd_pct < 2.0%) ===")
        print(f"  Checked: {len(ray_checked)}/{len(results)}, ray_inward_pct >= 5%: {len(ray_gt5)}")
        if ray_checked:
            worst = sorted(ray_checked, key=lambda x: x["ray_inward_pct"], reverse=True)[:10]
            for w in worst:
                print(f"    {w['path']}: ray_inward={w['ray_inward_pct']}% bnd={w['bnd_pct']}% isl={w['islands']}")

        # Remaining open meshes (>= 2%)
        open_rem = sorted([x for x in results if x["bnd_pct"] >= 2.0], key=lambda x: x["bnd_pct"], reverse=True)
        print(f"\n=== REMAINING OPEN MESHES (bnd_pct >= 2.0%): {len(open_rem)} ===")
        for r in open_rem:
            print(f"  {r['path']}: bnd={r['bnd_pct']}% isl={r['islands']} s1={r['single']} unw={r['unw']} size={r['size_kb']}KB")

        # Remaining unweighted vertices
        unw_rem = [x for x in results if x["unw"] > 0]
        print(f"\n=== REMAINING UNWEIGHTED MODELS: {len(unw_rem)} ===")
        for r in unw_rem:
            print(f"  {r['path']}: unw={r['unw']} ({r['unw_pct']}%) meshes={[(m['name'], m['unw']) for m in r['meshes'] if m['unw'] > 0]}")

        # Remaining .001 suffixes
        print("\n=== .001 MATERIAL SUFFIX CHECK (fbx_mats vs meta_mats) ===")
        fbx_001 = [(x["path"], x["fbx_mats"], x["meta_mats"]) for x in results if any(".001" in m for m in x["fbx_mats"])]
        meta_001 = [(x["path"], x["fbx_mats"], x["meta_mats"]) for x in results if any(".001" in m for m in x["meta_mats"])]
        print(f"  fbx_mats with .001: {len(fbx_001)}")
        for p, fm, mm in fbx_001:
            print(f"    FBX_001 {p}: fbx={fm} meta={mm}")
        print(f"  meta_mats with .001: {len(meta_001)}")
        for p, fm, mm in meta_001:
            print(f"    META_001 {p}: fbx={fm} meta={mm}")

        # Changed models count
        changed = []
        for p in sorted(after_map):
            b = before_map.get(p)
            a = after_map[p]
            if b and (b["v"] != a["v"] or b["f"] != a["f"] or b["bnd"] != a["bnd"] or b["fbx_mats"] != a["fbx_mats"] or b["meta_mats"] != a["meta_mats"]):
                changed.append(p)
        print(f"\n  Models changed vs baseline: {len(changed)}")
    else:
        print(f"[WARN] Baseline {BEFORE_JSON} not found; skipping diff summary.")

    # Check monster_devorador_crosta bbox vs KharDunCrabRigTests.cs:387-388
    print("\n=== monster_devorador_crosta BBOX CHECK vs KharDunCrabRigTests.cs:387-388 ===")
    dev = next((x for x in results if x["path"] == "KharDun/monster_devorador_crosta.fbx"), None)
    exp_min = (-1.0044, 0.0, -0.7707)
    exp_max = (1.0045, 1.0643, 0.7840)
    if dev and dev["meshes"]:
        bmin = dev["meshes"][0]["bbox_min"]
        bmax = dev["meshes"][0]["bbox_max"]
        # Unity FBX import maps Blender (x, y, z) -> Unity (-x, z, -y) (or check (x, z, y))
        umin_neg = (-bmax[0], bmin[2], -bmax[1])
        umax_neg = (-bmin[0], bmax[2], -bmin[1])
        umin_pos = (bmin[0], bmin[2], bmin[1])
        umax_pos = (bmax[0], bmax[2], bmax[1])
        print(f"  Blender Z-up world bbox: min={bmin}, max={bmax}")
        print(f"  Expected Unity Y-up (KharDunCrabRigTests.cs): min={exp_min}, max={exp_max}")
        print(f"  Unity (-x, z, -y) candidate: min={[round(c,4) for c in umin_neg]}, max={[round(c,4) for c in umax_neg]}")
        print(f"    delta min={[round(umin_neg[i]-exp_min[i],4) for i in range(3)]}, delta max={[round(umax_neg[i]-exp_max[i],4) for i in range(3)]}")
        print(f"  Unity ( x, z,  y) candidate: min={[round(c,4) for c in umin_pos]}, max={[round(c,4) for c in umax_pos]}")
        print(f"    delta min={[round(umin_pos[i]-exp_min[i],4) for i in range(3)]}, delta max={[round(umax_pos[i]-exp_max[i],4) for i in range(3)]}")
        print(f"  fbx_mats={dev['fbx_mats']} meta_mats={dev['meta_mats']}")

    # Check backup if present
    bak_dev = "/tmp/khardun_group3b_backup/monster_devorador_crosta.fbx"
    if os.path.exists(bak_dev):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=bak_dev)
        bmn = Vector((1e9, 1e9, 1e9))
        bmx = Vector((-1e9, -1e9, -1e9))
        for o in bpy.data.objects:
            if o.type == "MESH":
                mw = o.matrix_world
                for v in o.data.vertices:
                    co = mw @ v.co
                    bmn.x = min(bmn.x, co.x); bmn.y = min(bmn.y, co.y); bmn.z = min(bmn.z, co.z)
                    bmx.x = max(bmx.x, co.x); bmx.y = max(bmx.y, co.y); bmx.z = max(bmx.z, co.z)
        print(f"  Original backup Blender Z-up bbox: min={[round(c,5) for c in bmn]}, max={[round(c,5) for c in bmx]}")
        if dev and dev["meshes"]:
            d_min = [round(dev["meshes"][0]["bbox_min"][i] - bmn[i], 5) for i in range(3)]
            d_max = [round(dev["meshes"][0]["bbox_max"][i] - bmx[i], 5) for i in range(3)]
            print(f"  AFTER - BACKUP delta (Blender Z-up): min={d_min}, max={d_max}")

    # Check sm_sakura_dragon.fbx size/contents
    print("\n=== sm_sakura_dragon.fbx SIZE & CONTENTS ===")
    sakura_path = os.path.join(MODELS_ROOT, "SpaceMonsters", "sm_sakura_dragon.fbx")
    sakura = next((x for x in results if x["path"] == "SpaceMonsters/sm_sakura_dragon.fbx"), None)
    media_info = count_binary_fbx_embedded_media(sakura_path)
    print(f"  file_info={media_info}")
    if sakura:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=sakura_path)
        img_info = [(im.name, tuple(im.size), im.packed_file is not None, im.filepath) for im in bpy.data.images]
        print(f"  v={sakura['v']} f={sakura['f']} bnd={sakura['bnd_pct']}% isl={sakura['islands']} bones={sakura['bones']} actions={sakura['actions']}")
        print(f"  fbx_mats={sakura['fbx_mats']}")
        print(f"  loaded_images={len(img_info)}: {img_info}")


if __name__ == "__main__":
    main()
