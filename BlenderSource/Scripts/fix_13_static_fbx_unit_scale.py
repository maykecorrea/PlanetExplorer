#!/usr/bin/env python3
"""
Restore canonical FBX_SCALE_UNITS metadata on the 13 static FBX models that PR #38
(commit 5d644da98) re-exported with UnitScaleFactor=1.0 and Lcl Scaling=(100,100,100).

When Unity scene PrefabInstances override root m_LocalScale (for example,
cavern_crystal_bridge in Scene_KharDun_CenarioB.unity overriding m_LocalScale to
(1.22, 0.72, 1.08)), UnitScaleFactor=1.0 shrinks the mesh 100x because the scene
override replaces the imported (100,100,100) scale.

Re-exporting via Blender 4.0.2 with apply_unit_scale=True and
apply_scale_options='FBX_SCALE_UNITS' restores UnitScaleFactor=100.0 and default
Model Lcl Scaling=(1,1,1) while preserving all mesh geometry, UVs, normals,
smoothing groups, materials, hierarchy, and object transforms from HEAD.

Usage (strip pyenv from PATH so Blender uses its bundled Python):
  env -u PYENV_ROOT -u PYENV_VERSION -u PYENV_DIR -u PYENV_HOOK_PATH \\
    PATH="$(echo "$PATH" | tr ':' '\\n' | grep -v pyenv | paste -sd:)" \\
    blender --background --factory-startup \\
      --python BlenderSource/Scripts/fix_13_static_fbx_unit_scale.py
"""

import argparse
import os
import shutil
import sys
import tempfile

import bpy
import io_scene_fbx.parse_fbx as pf

TARGET_FBXS = [
    "Game/Assets/Resources/Models/KharDun/cave_entrance_arch_khardun.fbx",
    "Game/Assets/Resources/Models/KharDun/cavern_crystal_bridge.fbx",
    "Game/Assets/Resources/Models/KharDun/cavern_light_pillar_4sides.fbx",
    "Game/Assets/Resources/Models/KharDun/floor_inscription_tablet.fbx",
    "Game/Assets/Resources/Models/KharDun/treasure_chest_anu_open.fbx",
    "Game/Assets/Resources/Models/KharDun/wreckage_debris_03.fbx",
    "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_altar.fbx",
    "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_pillar.fbx",
    "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_arch.fbx",
    "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_broken.fbx",
    "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_corner.fbx",
    "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_straight.fbx",
    "Game/Assets/Resources/Models/ScenarioPhase1/ruin_vm_serpent_wall_tall.fbx",
]

GS_KEYS = (
    b"UnitScaleFactor",
    b"OriginalUnitScaleFactor",
    b"UpAxis",
    b"FrontAxis",
    b"CoordAxis",
    b"UpAxisSign",
    b"FrontAxisSign",
    b"CoordAxisSign",
)

TRANSFORM_KEYS = (
    b"Lcl Translation",
    b"Lcl Rotation",
    b"PreRotation",
    b"PostRotation",
    b"Lcl Scaling",
    b"GeometricTranslation",
    b"GeometricRotation",
    b"GeometricScaling",
    b"RotationOffset",
    b"ScalingOffset",
    b"RotationPivot",
    b"ScalingPivot",
)


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser(description="Fix UnitScaleFactor on 13 static FBX files.")
    parser.add_argument(
        "--repo-root",
        default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")),
        help="Path to PlanetExplorer repository root.",
    )
    parser.add_argument("--dry-run", action="store_true", help="Export to temp dir and verify without modifying repo files.")
    parser.add_argument("--verify-only", action="store_true", help="Verify current files are already USF=100, Lcl Scaling=(1,1,1).")
    parser.add_argument("--force", action="store_true", help="Re-export even if a file already has USF=100 and Lcl Scaling=(1,1,1).")
    return parser.parse_args(argv)


def summarize_fbx(path):
    with open(path, "rb") as fh:
        magic = fh.read(21)
    if magic != b"Kaydara FBX Binary  \x00":
        raise RuntimeError(f"Non-binary FBX header in {path}: {magic!r}")

    elem, version = pf.parse(path)
    gs = {}
    default_lcl_scaling = None
    models = {}
    geoms = {}
    mats = []
    tex_count = 0
    vid_count = 0
    objs_by_id = {}
    conns = []

    for ch in elem.elems:
        if ch.id == b"GlobalSettings":
            for s in ch.elems:
                if s.id == b"Properties70":
                    for p in s.elems:
                        if p.id == b"P" and len(p.props) >= 5 and p.props[0] in GS_KEYS:
                            gs[p.props[0].decode("ascii")] = p.props[4]
        elif ch.id == b"Definitions":
            for o in ch.elems:
                if o.id == b"ObjectType" and o.props and o.props[0] == b"Model":
                    for pt in o.elems:
                        if pt.id == b"PropertyTemplate":
                            for p70 in pt.elems:
                                if p70.id == b"Properties70":
                                    for p in p70.elems:
                                        if p.id == b"P" and p.props[0] == b"Lcl Scaling":
                                            default_lcl_scaling = tuple(float(x) for x in p.props[4:7])
        elif ch.id == b"Objects":
            for o in ch.elems:
                oid = o.props[0]
                name = o.props[1].split(b"\x00")[0].decode("utf-8", "replace") if len(o.props) > 1 else ""
                objs_by_id[oid] = (o.id.decode("ascii"), name)
                if o.id == b"Model":
                    mtype = o.props[2].decode("utf-8", "replace") if len(o.props) > 2 else ""
                    props = {
                        "type": mtype,
                        "Lcl Translation": (0.0, 0.0, 0.0),
                        "Lcl Rotation": (0.0, 0.0, 0.0),
                        "PreRotation": (0.0, 0.0, 0.0),
                        "Lcl Scaling": default_lcl_scaling if default_lcl_scaling else (1.0, 1.0, 1.0),
                        "Lcl Scaling explicit": False,
                        "extra": {},
                    }
                    for s in o.elems:
                        if s.id == b"Properties70":
                            for p in s.elems:
                                if p.id == b"P" and p.props[0] in TRANSFORM_KEYS:
                                    k = p.props[0].decode("ascii")
                                    val = tuple(float(x) for x in p.props[4:7])
                                    if k in ("Lcl Translation", "Lcl Rotation", "PreRotation", "Lcl Scaling"):
                                        props[k] = val
                                        if k == "Lcl Scaling":
                                            props["Lcl Scaling explicit"] = True
                                    else:
                                        props["extra"][k] = val
                    models[name] = props
                elif o.id == b"Geometry":
                    verts = []
                    pvi = []
                    norms = []
                    uvs = []
                    uv_sets = 0
                    mat_idx = []
                    layers = []
                    for s in o.elems:
                        if s.id.startswith(b"LayerElement"):
                            layers.append(s.id.decode("ascii"))
                        if s.id == b"Vertices":
                            verts = list(s.props[0])
                        elif s.id == b"PolygonVertexIndex":
                            pvi = list(s.props[0])
                        elif s.id == b"LayerElementNormal":
                            for ss in s.elems:
                                if ss.id == b"Normals":
                                    norms = list(ss.props[0])
                        elif s.id == b"LayerElementUV":
                            uv_sets += 1
                            for ss in s.elems:
                                if ss.id == b"UV":
                                    uvs = list(ss.props[0])
                        elif s.id == b"LayerElementMaterial":
                            for ss in s.elems:
                                if ss.id == b"Materials":
                                    mat_idx = list(ss.props[0])
                    xs, ys, zs = verts[0::3], verts[1::3], verts[2::3]
                    bb = ((min(xs), max(xs)), (min(ys), max(ys)), (min(zs), max(zs)))
                    geoms[name] = {
                        "layers": layers,
                        "verts": verts,
                        "pvi": pvi,
                        "norms": norms,
                        "uv_sets": uv_sets,
                        "uvs": uvs,
                        "mat_idx": mat_idx,
                        "bb": bb,
                        "size": tuple(b[1] - b[0] for b in bb),
                    }
                elif o.id == b"Material":
                    mats.append(name)
                elif o.id == b"Texture":
                    tex_count += 1
                elif o.id == b"Video":
                    vid_count += 1
        elif ch.id == b"Connections":
            for c in ch.elems:
                if c.id == b"C":
                    src = objs_by_id.get(c.props[1], ("ROOT", str(c.props[1])))
                    dst = objs_by_id.get(c.props[2], ("ROOT", str(c.props[2])))
                    conns.append((c.props[0].decode("ascii"), src, dst))

    return {
        "version": version,
        "gs": gs,
        "default_lcl_scaling": default_lcl_scaling,
        "models": models,
        "geoms": geoms,
        "mats": mats,
        "tex_count": tex_count,
        "vid_count": vid_count,
        "conns": sorted(conns),
        "bytes": os.path.getsize(path),
    }


def is_already_canonical(info):
    if info["version"] != 7400:
        return False
    if abs(float(info["gs"].get("UnitScaleFactor", 0.0)) - 100.0) > 1e-6:
        return False
    if abs(float(info["gs"].get("OriginalUnitScaleFactor", 0.0)) - 100.0) > 1e-6:
        return False
    if info["default_lcl_scaling"] != (1.0, 1.0, 1.0):
        return False
    for m in info["models"].values():
        if max(abs(x - 1.0) for x in m["Lcl Scaling"]) > 1e-6:
            return False
    return True


def verify_pair(rel_path, before, after):
    errors = []
    stats = {"max_vert_err": 0.0, "max_bb_err": 0.0, "max_norm_err": 0.0, "max_uv_err": 0.0}

    if after["version"] != 7400:
        errors.append(f"version={after['version']} (expected 7400)")
    if after["default_lcl_scaling"] != (1.0, 1.0, 1.0):
        errors.append(f"default Lcl Scaling template={after['default_lcl_scaling']} (expected (1,1,1))")

    expected_gs = dict(before["gs"])
    expected_gs["UnitScaleFactor"] = 100.0
    expected_gs["OriginalUnitScaleFactor"] = 100.0
    if after["gs"] != expected_gs:
        errors.append(f"GlobalSettings mismatch: {before['gs']} -> {after['gs']}")

    if set(after["models"].keys()) != set(before["models"].keys()):
        errors.append(f"Model keys mismatch: {sorted(before['models'])} -> {sorted(after['models'])}")
    else:
        for name, bm in before["models"].items():
            am = after["models"][name]
            if am["type"] != bm["type"]:
                errors.append(f"Model {name} type {bm['type']} -> {am['type']}")
            if max(abs(x - 1.0) for x in am["Lcl Scaling"]) > 1e-6:
                errors.append(f"Model {name} Lcl Scaling={am['Lcl Scaling']} (expected (1,1,1))")
            if max(abs(a - b) for a, b in zip(am["Lcl Translation"], bm["Lcl Translation"])) > 1e-4:
                errors.append(f"Model {name} Lcl Translation {bm['Lcl Translation']} -> {am['Lcl Translation']}")
            if max(abs(a - b) for a, b in zip(am["Lcl Rotation"], bm["Lcl Rotation"])) > 1e-3:
                errors.append(f"Model {name} Lcl Rotation {bm['Lcl Rotation']} -> {am['Lcl Rotation']}")
            if max(abs(a - b) for a, b in zip(am["PreRotation"], bm["PreRotation"])) > 1e-3:
                errors.append(f"Model {name} PreRotation {bm['PreRotation']} -> {am['PreRotation']}")
            if am["extra"] != bm["extra"]:
                errors.append(f"Model {name} extra transforms {bm['extra']} -> {am['extra']}")

    if after["mats"] != before["mats"]:
        errors.append(f"Materials mismatch: {before['mats']} -> {after['mats']}")
    if after["tex_count"] != before["tex_count"] or after["vid_count"] != before["vid_count"]:
        errors.append(
            f"Textures/Videos mismatch: {before['tex_count']}/{before['vid_count']} -> "
            f"{after['tex_count']}/{after['vid_count']}"
        )
    if after["conns"] != before["conns"]:
        errors.append("Connections graph mismatch")

    if set(after["geoms"].keys()) != set(before["geoms"].keys()):
        errors.append(f"Geometry keys mismatch: {sorted(before['geoms'])} -> {sorted(after['geoms'])}")
    else:
        for name, bg in before["geoms"].items():
            ag = after["geoms"][name]
            if ag["layers"] != bg["layers"]:
                errors.append(f"Geom {name} layers {bg['layers']} -> {ag['layers']}")
            if ag["pvi"] != bg["pvi"]:
                errors.append(f"Geom {name} PolygonVertexIndex mismatch")
            if ag["mat_idx"] != bg["mat_idx"]:
                errors.append(f"Geom {name} LayerElementMaterial indices mismatch")
            if ag["uv_sets"] != bg["uv_sets"] or len(ag["uvs"]) != len(bg["uvs"]):
                errors.append(f"Geom {name} UV count mismatch")
            if len(ag["verts"]) != len(bg["verts"]):
                errors.append(f"Geom {name} vertex count {len(bg['verts'])//3} -> {len(ag['verts'])//3}")
            else:
                mv = max((abs(a - b) for a, b in zip(ag["verts"], bg["verts"])), default=0.0)
                stats["max_vert_err"] = max(stats["max_vert_err"], mv)
                if mv > 1e-4:
                    errors.append(f"Geom {name} max_vert_err={mv:.6f} > 1e-4")
            mbb = max(abs(ag["bb"][i][j] - bg["bb"][i][j]) for i in range(3) for j in range(2))
            stats["max_bb_err"] = max(stats["max_bb_err"], mbb)
            if mbb > 1e-4:
                errors.append(f"Geom {name} max_bb_err={mbb:.6f} > 1e-4")
            if len(ag["norms"]) != len(bg["norms"]):
                errors.append(f"Geom {name} normals count mismatch")
            else:
                mn = max((abs(a - b) for a, b in zip(ag["norms"], bg["norms"])), default=0.0)
                stats["max_norm_err"] = max(stats["max_norm_err"], mn)
                if mn > 5e-3:
                    errors.append(f"Geom {name} max_norm_err={mn:.6f} > 5e-3")
            if len(ag["uvs"]) == len(bg["uvs"]):
                mu = max((abs(a - b) for a, b in zip(ag["uvs"], bg["uvs"])), default=0.0)
                stats["max_uv_err"] = max(stats["max_uv_err"], mu)
                if mu > 1e-4:
                    errors.append(f"Geom {name} max_uv_err={mu:.6f} > 1e-4")

    if errors:
        raise RuntimeError(f"Verification failed for {rel_path}: " + "; ".join(errors))
    return stats


def reexport_fbx(src_path, dst_path, mesh_smooth_type):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_path, use_custom_normals=True, ignore_leaf_bones=False)
    bpy.ops.export_scene.fbx(
        filepath=dst_path,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        use_space_transform=True,
        bake_space_transform=False,
        object_types={"MESH", "EMPTY"},
        use_mesh_modifiers=False,
        mesh_smooth_type=mesh_smooth_type,
        use_tspace=False,
        use_custom_props=False,
        add_leaf_bones=False,
        path_mode="AUTO",
        embed_textures=False,
    )


def main():
    args = parse_args()
    repo_root = os.path.abspath(args.repo_root)
    failures = []

    with tempfile.TemporaryDirectory(prefix="fix_13_fbx_usf_") as tmpdir:
        for rel in TARGET_FBXS:
            full = os.path.join(repo_root, rel)
            if not os.path.isfile(full):
                failures.append(f"Missing file: {rel}")
                continue
            try:
                before = summarize_fbx(full)
                if args.verify_only:
                    if not is_already_canonical(before):
                        raise RuntimeError(
                            f"Not canonical: USF={before['gs'].get('UnitScaleFactor')} "
                            f"models={ {k: v['Lcl Scaling'] for k, v in before['models'].items()} }"
                        )
                    print(f"[OK] {rel}: v={before['version']} USF={before['gs']['UnitScaleFactor']} bytes={before['bytes']}")
                    continue

                if is_already_canonical(before) and not args.force:
                    print(f"[SKIP] {rel}: already canonical (USF=100.0, Lcl Scaling=(1,1,1))")
                    continue

                has_smoothing = any("LayerElementSmoothing" in g["layers"] for g in before["geoms"].values())
                mesh_smooth_type = "FACE" if has_smoothing else "OFF"
                out_tmp = os.path.join(tmpdir, os.path.basename(rel))
                reexport_fbx(full, out_tmp, mesh_smooth_type)
                after = summarize_fbx(out_tmp)
                stats = verify_pair(rel, before, after)

                if not args.dry_run:
                    shutil.copyfile(out_tmp, full)
                    recheck = summarize_fbx(full)
                    if not is_already_canonical(recheck):
                        raise RuntimeError(f"Post-write canonical check failed for {rel}")

                tag = "DRY-RUN OK" if args.dry_run else "FIXED"
                print(
                    f"[{tag}] {rel}: USF {before['gs'].get('UnitScaleFactor')}->{after['gs'].get('UnitScaleFactor')} "
                    f"bytes {before['bytes']}->{after['bytes']} "
                    f"max_v={stats['max_vert_err']:.2e} max_bb={stats['max_bb_err']:.2e} "
                    f"max_n={stats['max_norm_err']:.5f} max_uv={stats['max_uv_err']:.2e}"
                )
            except Exception as exc:
                failures.append(f"{rel}: {exc}")
                print(f"[FAIL] {rel}: {exc}", file=sys.stderr)

    if failures:
        print(f"\nCompleted with {len(failures)} failure(s).", file=sys.stderr)
        sys.exit(1)
    print(f"\nAll {len(TARGET_FBXS)} static FBX files verified cleanly.")


if __name__ == "__main__":
    main()
