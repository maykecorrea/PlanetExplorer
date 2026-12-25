"""
PLANET DISCOVER — Reparo Canônico de Escala BindPose/TransformLink (100×) em Equipamentos Modulares 3D.

Causa raiz encontrada na auditoria binária FBX:
  53 dos 110 FBXs modulares (`18/18 bot_*`, `18/18 luv_*`, `17/18 cal_*`) foram re-exportados no
  commit `0aad9977` com `apply_scale_options="FBX_SCALE_NONE"`, gravando:
    - Armature Lcl Scaling = 0.8687 / 0.9366 (100× maior que 0.00869 / 0.00937)
    - Mesh     Lcl Scaling = 100.0           (100× maior que 1.0)
    - Cluster  TransformLink = 0.8687 / 0.9366 (100× maior!)
  Ao remapear `smr.bones` para o `MasterSkeleton` de `Avatar_M01..M07` / `Avatar_F01..F07` em Unity,
  `inv(TransformLink) * Transform` encolhia TODAS as botas, luvas e 17/18 calças para 0.01× (~2.6 mm),
  deixando-as 100% invisíveis enquanto o `_DiscardMask.z` ocultava os pés descalços!

Este script:
  1. Inspeciona todos os `*_M.fbx` e `*_F.fbx` em `Game/Assets/Resources/Models/Equipment/`.
  2. Para cada arquivo com escala anômala (`armS > 0.05` ou `meshS > 2.0` ou `tlS > 0.05`),
     importa o `Armature` canônico (`Avatar_F01.fbx` / `Avatar_M01.fbx`), re-parenta a malha preservando
     transformação mundial, UVs, pesos, materiais e normais, e re-exporta com `FBX_SCALE_UNITS`
     (`apply_unit_scale=True`) no mesmo caminho (preservando 100% dos GUIDs `.fbx.meta`).
  3. Valida cada FBX re-exportado lendo os registros binários `Model`, `Pose` e `Deformer/Cluster`.
     Em caso de qualquer desvio, falha com código != 0.

Uso:
  /usr/bin/blender --background --python-exit-code 1 --python BlenderSource/Scripts/fix_equipment_bindpose_scale_aaa.py
"""

from __future__ import annotations

import glob
import math
import os
import sys

import bpy
import io_scene_fbx.parse_fbx as pf
import numpy as np

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AVATAR_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars")
EQ_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Equipment")

FBX_EXPORT_OPTS = dict(
    use_selection=True,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=False,
    object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    bake_anim=False,
    path_mode="AUTO",
    embed_textures=False,
    axis_forward="-Z",
    axis_up="Y",
)


def inspect_fbx_scales(path: str) -> dict:
    root, ver = pf.parse(path)
    arm_s = None
    mesh_s = None
    max_tl_s = 0.0
    min_tl_s = 999.0
    cluster_count = 0
    for ch in root.elems:
        if ch.id != b"Objects":
            continue
        for o in ch.elems:
            if o.id == b"Model" and len(o.props) >= 3:
                nm = o.props[1].decode("ascii", "replace").split("\x00")[0]
                p70 = [e for e in o.elems if e.id == b"Properties70"]
                if p70 and (nm == "Armature" or o.props[2] == b"Mesh"):
                    for pr in p70[0].elems:
                        if pr.props[0] == b"Lcl Scaling":
                            val = float(pr.props[-1])
                            if nm == "Armature":
                                arm_s = val
                            else:
                                mesh_s = val
            elif o.id == b"Deformer" and len(o.props) >= 3 and o.props[2] == b"Cluster":
                if not any(e.id == b"Indexes" for e in o.elems):
                    continue
                tl = [float(x) for x in [e.props[0] for e in o.elems if e.id == b"TransformLink"][0]]
                sl = math.sqrt(tl[0] * tl[0] + tl[1] * tl[1] + tl[2] * tl[2])
                max_tl_s = max(max_tl_s, sl)
                min_tl_s = min(min_tl_s, sl)
                cluster_count += 1
    return {
        "ver": ver,
        "arm_s": arm_s if arm_s is not None else 0.0,
        "mesh_s": mesh_s if mesh_s is not None else 1.0,
        "max_tl_s": max_tl_s,
        "min_tl_s": min_tl_s if cluster_count > 0 else 0.0,
        "clusters": cluster_count,
    }


def is_scale_bad(info: dict) -> bool:
    return (
        info["arm_s"] > 0.05
        or info["arm_s"] < 0.002
        or info["mesh_s"] > 2.0
        or info["mesh_s"] < 0.5
        or info["max_tl_s"] > 0.05
        or (info["clusters"] > 0 and info["min_tl_s"] < 0.002)
    )


def world_bbox(mesh_obj: bpy.types.Object) -> tuple[np.ndarray, np.ndarray]:
    mw = mesh_obj.matrix_world
    vs = np.array([(mw @ v.co)[:] for v in mesh_obj.data.vertices], dtype=np.float64)
    return vs.min(axis=0), vs.max(axis=0)


def fix_one(path: str) -> None:
    fname = os.path.basename(path)
    is_f = fname.endswith("_F.fbx")
    ref_avatar = os.path.join(AVATAR_DIR, "Avatar_F01.fbx" if is_f else "Avatar_M01.fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=ref_avatar)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in list(bpy.data.objects):
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.data.name = "Armature"

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    added = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in added if o.type == "MESH"]
    old_arms = [o for o in added if o.type == "ARMATURE"]
    if len(meshes) != 1:
        raise RuntimeError(f"{fname}: expected 1 mesh, got {len(meshes)}")
    eq_mesh = meshes[0]

    # Measure original world bounds, materials, and vertex weights
    bmin_before, bmax_before = world_bbox(eq_mesh)
    n_verts_before = len(eq_mesh.data.vertices)
    mats_before = [m.name if m else "" for m in eq_mesh.data.materials]

    # Clean orphan micro-shards only if present? NO — keep topology 100% identical to preserve UVs/materials!
    mw = eq_mesh.matrix_world.copy()
    eq_mesh.parent = arm
    eq_mesh.matrix_world = mw
    arm_mod = next((m for m in eq_mesh.modifiers if m.type == "ARMATURE"), None)
    if arm_mod is None:
        arm_mod = eq_mesh.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm
    for oa in old_arms:
        bpy.data.objects.remove(oa, do_unlink=True)

    # Clear extra stale objects if any
    for o in added:
        if o != eq_mesh and o not in old_arms and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    eq_mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm

    # Ensure unique name matches filename stem
    stem = os.path.splitext(fname)[0]
    eq_mesh.name = stem

    bpy.ops.export_scene.fbx(filepath=path, **FBX_EXPORT_OPTS)

    # Verify raw FBX binary scales & re-imported world bounds
    info = inspect_fbx_scales(path)
    if is_scale_bad(info):
        raise RuntimeError(f"{fname}: post-export scale still BAD: {info}")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    rm = next(o for o in bpy.data.objects if o.type == "MESH")
    bmin_after, bmax_after = world_bbox(rm)
    drift = float(max(np.abs(bmin_after - bmin_before).max(), np.abs(bmax_after - bmax_before).max()))
    if drift > 0.002:
        raise RuntimeError(f"{fname}: bbox drift {drift:.4f}m! before=({bmin_before},{bmax_before}) after=({bmin_after},{bmax_after})")
    if len(rm.data.vertices) != n_verts_before:
        raise RuntimeError(f"{fname}: vert count changed {n_verts_before} -> {len(rm.data.vertices)}")
    zero_w = sum(1 for v in rm.data.vertices if sum(g.weight for g in v.groups) < 0.01)
    if zero_w > 0:
        raise RuntimeError(f"{fname}: {zero_w} unweighted vertices!")

    print(
        f"FIXED {fname:36s} v={n_verts_before:5d} armS={info['arm_s']:.5f} meshS={info['mesh_s']:.3f} "
        f"tlS=[{info['min_tl_s']:.5f},{info['max_tl_s']:.5f}] drift={drift*1000:.2f}mm mats={mats_before}",
        flush=True,
    )


def main() -> None:
    files = sorted(glob.glob(os.path.join(EQ_DIR, "*_[MF].fbx")))
    print(f"Scanning {len(files)} equipment _M/_F FBX files...", flush=True)
    fixed = 0
    for p in files:
        info = inspect_fbx_scales(p)
        if is_scale_bad(info):
            fix_one(p)
            fixed += 1
    print(f"DONE: fixed {fixed} files. Re-verifying all {len(files)}...", flush=True)
    bad = []
    for p in files:
        info = inspect_fbx_scales(p)
        if is_scale_bad(info):
            bad.append((os.path.basename(p), info))
    if bad:
        raise RuntimeError(f"Still bad after fix: {bad}")
    print(f"VERIFIED: 100% ({len(files)}/{len(files)}) equipment FBXs have canonical Armature/Mesh/TransformLink scale!", flush=True)


if __name__ == "__main__":
    main()
