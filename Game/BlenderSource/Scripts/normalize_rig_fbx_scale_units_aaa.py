"""
PLANET DISCOVER — Normalização Canônica FBX_SCALE_UNITS (100× Fix) para TODOS os 158 Rigs e Equipamentos Modulares.

Causa raiz encontrada na auditoria binária FBX (bug da "capa/capuz preto gigante" + botas/calças/elmos invisíveis):
  - Commit `b94d21fc` (`fix_equipment_bindpose_scale_aaa.py`) padronizou os FBXs modulares e personagens em:
      UnitScaleFactor=100.0, Armature Lcl Scaling ≈ 0.00869..0.01, Mesh Lcl Scaling = 1.0, TransformLink ≈ 0.00869..0.01
  - Commit `35e45351` (`fix_character_elbow_bones_and_weights_aaa.py`) re-exportou 105 FBXs (14 Avatars, 22 Classes,
    10 Legendaries, Hero_Male_Base, 40 eq_* e 18 luv_*) com `apply_scale_options="FBX_SCALE_NONE"`:
      UnitScaleFactor=1.0, Armature Lcl Scaling ≈ 0.8687..1.0, Mesh Lcl Scaling = 100.0, TransformLink ≈ 0.8687..1.0
  - Enquanto `18 bot_*`, `18 cal_*` e `16 elm_*` (52 FBXs) permaneceram no padrão `FBX_SCALE_UNITS` (0.00937 / 0.00869).
  - Ao remapear `smr.bones` em Unity (`ModularAvatarEquipmentAssembler`), `bone.lossyScale / bindpose` virava 100×,
    fazendo botas/calças/elmos explodirem como um arco preto gigante de ~4,5 m acima/à esquerda do personagem
    enquanto o `_DiscardMask.z` ocultava os pés descalços!

Este script:
  1. Preserva 100% do trabalho anatômico de `35e45351` (cotovelos, pesos, shape keys, vertex colors, materiais e ossos).
  2. Re-exporta somente os FBXs não-canônicos usando `apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS"`
     no mesmo caminho (preservando 100% dos GUIDs `.fbx.meta`).
  3. Valida todos os 158 FBXs (`48` personagens + `110` equipamentos `_M`/`_F`) em nível binário (`UnitScaleFactor=100.0`,
     `Armature <= 0.05`, `Mesh <= 2.0`, `TransformLink <= 0.05`, `drift <= 2mm`, shape keys/color attrs/materiais/ossos intactos).

Uso:
  /usr/bin/blender --background --python-exit-code 1 --python Game/BlenderSource/Scripts/normalize_rig_fbx_scale_units_aaa.py
"""

from __future__ import annotations

import glob
import math
import os
import bpy
import io_scene_fbx.parse_fbx as pf
import numpy as np

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
MODELS_ROOT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models")

FBX_EXPORT_OPTS = dict(
    use_selection=False,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=False,
    object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    use_armature_deform_only=False,
    bake_anim=False,
    path_mode="AUTO",
)


def inspect_fbx(path: str) -> dict:
    root, ver = pf.parse(path)
    unit = 0.0
    arm_s = None
    max_mesh_s = 0.0
    min_mesh_s = 999.0
    mesh_count = 0
    max_tl = 0.0
    min_tl = 999.0
    tl_count = 0

    for ch in root.elems:
        if ch.id == b"GlobalSettings":
            for e in ch.elems:
                if e.id == b"Properties70":
                    for pr in e.elems:
                        if pr.props[0] == b"UnitScaleFactor":
                            unit = float(pr.props[-1])
        elif ch.id == b"Objects":
            for o in ch.elems:
                if o.id == b"Model" and len(o.props) >= 3:
                    nm = o.props[1].decode("ascii", "replace").split("\x00")[0]
                    is_arm = nm == "Armature" or o.props[2] == b"Null" and "armature" in nm.lower()
                    is_mesh = o.props[2] == b"Mesh"
                    if is_arm or is_mesh:
                        for e in o.elems:
                            if e.id == b"Properties70":
                                for pr in e.elems:
                                    if pr.props[0] == b"Lcl Scaling":
                                        val = float(max(abs(x) for x in pr.props[-3:]))
                                        if is_arm and arm_s is None:
                                            arm_s = val
                                        elif is_mesh:
                                            max_mesh_s = max(max_mesh_s, val)
                                            min_mesh_s = min(min_mesh_s, val)
                                            mesh_count += 1
                elif o.id == b"Deformer" and len(o.props) >= 3 and o.props[2] == b"Cluster":
                    if not any(e.id == b"Indexes" for e in o.elems):
                        continue
                    tl = [float(x) for x in [e.props[0] for e in o.elems if e.id == b"TransformLink"][0]]
                    sl = math.sqrt(tl[0] * tl[0] + tl[1] * tl[1] + tl[2] * tl[2])
                    max_tl = max(max_tl, sl)
                    min_tl = min(min_tl, sl)
                    tl_count += 1

    return {
        "ver": ver,
        "unit": unit,
        "arm_s": arm_s if arm_s is not None else -1.0,
        "max_mesh_s": max_mesh_s if mesh_count > 0 else 1.0,
        "min_mesh_s": min_mesh_s if mesh_count > 0 else 1.0,
        "max_tl": max_tl,
        "min_tl": min_tl if tl_count > 0 else 0.0,
        "clusters": tl_count,
    }


def is_non_canonical(info: dict) -> bool:
    if abs(info["unit"] - 100.0) > 1.0:
        return True
    if info["arm_s"] > 0.05:
        return True
    if info["max_mesh_s"] > 2.0 or info["min_mesh_s"] < 0.5:
        return True
    if info["clusters"] > 0 and (info["max_tl"] > 0.05 or info["min_tl"] < 0.002):
        return True
    return False


def world_bbox(meshes: list[bpy.types.Object]) -> tuple[np.ndarray, np.ndarray]:
    pts = []
    for m in meshes:
        mw = m.matrix_world
        for v in m.data.vertices:
            pts.append((mw @ v.co)[:])
    arr = np.array(pts, dtype=np.float64)
    return arr.min(axis=0), arr.max(axis=0)


def snapshot_scene() -> tuple[dict, np.ndarray, np.ndarray]:
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    meshes = sorted([o for o in bpy.data.objects if o.type == "MESH"], key=lambda o: o.name)
    bmin, bmax = world_bbox(meshes)
    meta = {
        "bones": len(arm.data.bones),
        "bone_names": sorted(b.name for b in arm.data.bones),
        "meshes": {},
    }
    for m in meshes:
        sk = [kb.name for kb in m.data.shape_keys.key_blocks] if m.data.shape_keys else []
        ca = [a.name for a in m.data.color_attributes] if hasattr(m.data, "color_attributes") else []
        mats = [mt.name if mt else "" for mt in m.data.materials]
        meta["meshes"][m.name] = {
            "verts": len(m.data.vertices),
            "polys": len(m.data.polygons),
            "shape_keys": sk,
            "color_attrs": ca,
            "materials": mats,
        }
    return meta, bmin, bmax


def normalize_one(path: str) -> None:
    rel = os.path.relpath(path, REPO_ROOT)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    pre_meta, bmin0, bmax0 = snapshot_scene()

    bpy.ops.export_scene.fbx(filepath=path, **FBX_EXPORT_OPTS)

    info = inspect_fbx(path)
    if is_non_canonical(info):
        raise RuntimeError(f"{rel}: post-export still non-canonical! {info}")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    post_meta, bmin1, bmax1 = snapshot_scene()

    drift = float(max(np.abs(bmin1 - bmin0).max(), np.abs(bmax1 - bmax0).max()))
    if drift > 0.002:
        raise RuntimeError(f"{rel}: bbox drift {drift*1000:.2f}mm!")
    if post_meta["bones"] != pre_meta["bones"]:
        raise RuntimeError(f"{rel}: bones {pre_meta['bones']} -> {post_meta['bones']}")
    if post_meta["bone_names"] != pre_meta["bone_names"]:
        raise RuntimeError(f"{rel}: bone names changed!")
    for mn, pm in pre_meta["meshes"].items():
        qm = post_meta["meshes"].get(mn)
        if qm is None:
            raise RuntimeError(f"{rel}: missing mesh {mn}")
        if qm["verts"] != pm["verts"]:
            raise RuntimeError(f"{rel}:{mn} verts {pm['verts']} -> {qm['verts']}")
        if qm["shape_keys"] != pm["shape_keys"]:
            raise RuntimeError(f"{rel}:{mn} shape_keys changed!")
        if qm["color_attrs"] != pm["color_attrs"]:
            raise RuntimeError(f"{rel}:{mn} color_attrs changed!")
        if qm["materials"] != pm["materials"]:
            raise RuntimeError(f"{rel}:{mn} materials changed!")

    print(
        f"OK {rel:72s} unit={info['unit']:.0f} arm={info['arm_s']:.5f} mesh={info['max_mesh_s']:.2f} "
        f"tl=[{info['min_tl']:.5f},{info['max_tl']:.5f}] drift={drift*1000:.2f}mm",
        flush=True,
    )


def collect_targets() -> list[str]:
    pats = [
        "Characters/Avatars/*.fbx",
        "Characters/Classes/*.fbx",
        "Characters/Legendaries/*.fbx",
        "Characters/Hero_*.fbx",
        "Equipment/*_M.fbx",
        "Equipment/*_F.fbx",
    ]
    out = []
    for pat in pats:
        out.extend(sorted(glob.glob(os.path.join(MODELS_ROOT, pat))))
    return out


def main() -> None:
    targets = collect_targets()
    print(f"Scanning {len(targets)} character & modular equipment FBXs...", flush=True)
    fixed = 0
    for p in targets:
        info = inspect_fbx(p)
        if is_non_canonical(info):
            normalize_one(p)
            fixed += 1
    print(f"Re-verifying all {len(targets)} FBXs (fixed={fixed})...", flush=True)
    bad = []
    for p in targets:
        info = inspect_fbx(p)
        if is_non_canonical(info):
            bad.append((os.path.relpath(p, REPO_ROOT), info))
    if bad:
        raise RuntimeError(f"Non-canonical FBXs remain: {bad}")
    print(f"VERIFIED_ALL_CANONICAL: {len(targets)}/{len(targets)} (fixed={fixed})", flush=True)


if __name__ == "__main__":
    main()
