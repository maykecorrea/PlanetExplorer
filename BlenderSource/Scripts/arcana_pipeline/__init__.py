"""
PlanetExplorer — Arcana Character Rigging, Animation & Diagnostics Pipeline Core.

IMPORTANT: This __init__.py MUST remain pure-Python safe (zero top-level `bpy` or
`mathutils` imports) so non-Blender scripts such as `sync_authored_idle_metas.py`
can import shared paths, class registries, and safety guards cleanly.
"""

from __future__ import annotations

import glob
import importlib
import importlib.util
import json
import os
from pathlib import Path
import sys
from typing import Any, Dict, List, Optional, Tuple

PACKAGE_DIR = os.path.dirname(os.path.abspath(__file__))
SCRIPTS_DIR = os.path.dirname(PACKAGE_DIR)
PROJECT_ROOT = os.path.dirname(os.path.dirname(SCRIPTS_DIR))

SRC_CHAR_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "Characters")
RIGGED_CLASSES_DIR = os.path.join(SRC_CHAR_DIR, "RiggedClasses")
RIGGED_ALL_DIR = os.path.join(SRC_CHAR_DIR, "RiggedAll")
ANIM_HERO_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero")
UNITY_CHAR_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters")
UNITY_CLASSES_DIR = os.path.join(UNITY_CHAR_DIR, "Classes")
UNITY_CLASSES_TEX_DIR = os.path.join(UNITY_CLASSES_DIR, "Textures")
MIXAMO_TPOSE_FBX = os.path.join(ANIM_HERO_DIR, "Hero_TPose_Avatar.fbx")

# Authoritative 22 Arcano class registry: (index_str, class_id, model_stem)
CLASS_REGISTRY: Tuple[Tuple[str, str, str], ...] = (
    ("00", "sucateiro", "Class_00_Sucateiro"),
    ("01", "bio_alquimista", "Class_01_BioAlquimista"),
    ("02", "luminar", "Class_02_Luminar"),
    ("03", "terraformador", "Class_03_Terraformador"),
    ("04", "vanguarda", "Class_04_Vanguarda"),
    ("05", "emissario", "Class_05_Emissario"),
    ("06", "sintetizador", "Class_06_Sintetizador"),
    ("07", "lancador_orbital", "Class_07_LancadorOrbital"),
    ("08", "cibermonge", "Class_08_Cibermonge"),  # EXCLUDED READ-ONLY REFERENCE BENCHMARK
    ("09", "psionico", "Class_09_Psionico"),
    ("10", "cronomante_estelar", "Class_10_CronomanteEstelar"),
    ("11", "ronin_cristal", "Class_11_RoninCristal"),
    ("12", "saqueador", "Class_12_Saqueador"),
    ("13", "cavaleiro_vazio", "Class_13_CavaleiroVazio"),
    ("14", "oraculo_quantico", "Class_14_OraculoQuantico"),
    ("15", "arcanista_plasma", "Class_15_ArcanistaPlasma"),
    ("16", "atirador_fotons", "Class_16_AtiradorFotons"),
    ("17", "tecela_neon", "Class_17_TecelaNeon"),
    ("18", "espectro_fase", "Class_18_EspectroFase"),
    ("19", "invocador_cosmico", "Class_19_InvocadorCosmico"),
    ("20", "holografico", "Class_20_Holografico"),
    ("21", "nucleo_primordial", "Class_21_NucleoPrimordial"),
)

CLASS_BY_INDEX: Dict[str, Tuple[str, str, str]] = {idx: (idx, cid, stem) for idx, cid, stem in CLASS_REGISTRY}
CLASS_BY_ID: Dict[str, Tuple[str, str, str]] = {cid: (idx, cid, stem) for idx, cid, stem in CLASS_REGISTRY}
CLASS_BY_STEM: Dict[str, Tuple[str, str, str]] = {stem: (idx, cid, stem) for idx, cid, stem in CLASS_REGISTRY}
_CLASS_LOOKUP_LOWER: Dict[str, Tuple[str, str, str]] = {}
for _idx, _cid, _stem in CLASS_REGISTRY:
    _row = (_idx, _cid, _stem)
    _CLASS_LOOKUP_LOWER[_idx] = _row
    _CLASS_LOOKUP_LOWER[str(int(_idx))] = _row
    _CLASS_LOOKUP_LOWER[_cid.lower()] = _row
    _CLASS_LOOKUP_LOWER[_stem.lower()] = _row

# Excluded benchmark class — NEVER modify live assets or write outputs for 08 cibermonge
EXCLUDED_CLASS_IDS = frozenset({"cibermonge", "08", "8", "Class_08_Cibermonge", "class_08_cibermonge"})

# Known corrupted/misnamed source files that MUST NEVER be loaded
FORBIDDEN_SOURCE_PATHS = frozenset({
    "BlenderSource/Characters/RiggedClasses/Class_17_TecelaNeon_Rigged.blend",
})

# Exact 22 structural Mixamo deform bones used for skinning
DEFORM_BONES: Tuple[str, ...] = (
    "mixamorig:Hips",
    "mixamorig:Spine",
    "mixamorig:Spine1",
    "mixamorig:Spine2",
    "mixamorig:Neck",
    "mixamorig:Head",
    "mixamorig:LeftShoulder",
    "mixamorig:LeftArm",
    "mixamorig:LeftForeArm",
    "mixamorig:LeftHand",
    "mixamorig:RightShoulder",
    "mixamorig:RightArm",
    "mixamorig:RightForeArm",
    "mixamorig:RightHand",
    "mixamorig:LeftUpLeg",
    "mixamorig:LeftLeg",
    "mixamorig:LeftFoot",
    "mixamorig:LeftToeBase",
    "mixamorig:RightUpLeg",
    "mixamorig:RightLeg",
    "mixamorig:RightFoot",
    "mixamorig:RightToeBase",
)


def resolve_class_entry(key: str) -> Optional[Tuple[str, str, str]]:
    """Resolve index ('01'/'1'), class_id ('bio_alquimista'), or model_stem ('Class_01_BioAlquimista')."""
    if not key:
        return None
    return _CLASS_LOOKUP_LOWER.get(key.strip().lower())


def resolve_repo_path(path_str: str) -> str:
    """Resolve repo-relative paths against PROJECT_ROOT; leave absolute paths untouched."""
    if not path_str:
        return path_str
    if os.path.isabs(path_str):
        return os.path.normpath(path_str)
    return os.path.normpath(os.path.join(PROJECT_ROOT, path_str))


def is_excluded_class(key: Optional[str]) -> bool:
    if not key:
        return False
    low = key.strip().lower()
    if low in {x.lower() for x in EXCLUDED_CLASS_IDS}:
        return True
    if "cibermonge" in low or "class_08_" in low:
        return True
    return False


def _safe_resolve_path(path_str: str) -> Path:
    try:
        return Path(path_str).expanduser().resolve(strict=False)
    except (RuntimeError, OSError) as exc:
        raise ValueError(f"Symlink loop or unresolvable path: '{path_str}' ({exc})") from exc


def _path_targets_excluded(path_str: Optional[str]) -> bool:
    if not path_str:
        return False
    raw_s = str(path_str).replace("\\", "/")
    repo_cand = resolve_repo_path(raw_s)
    raw_candidates = [
        os.path.normpath(raw_s).replace("\\", "/").lower(),
        os.path.normpath(repo_cand).replace("\\", "/").lower(),
    ]
    for cand in raw_candidates:
        base = os.path.basename(cand)
        if ("cibermonge" in base) or ("class_08_" in base):
            return True
    resolved_candidates = [
        str(_safe_resolve_path(raw_s)).replace("\\", "/").lower(),
        str(_safe_resolve_path(repo_cand)).replace("\\", "/").lower(),
    ]
    for cand in resolved_candidates:
        base = os.path.basename(cand)
        if ("cibermonge" in base) or ("class_08_" in base):
            return True
    return False


def assert_not_excluded(
    target_id: Optional[str] = None,
    out_fbx: Optional[str] = None,
    out_blend: Optional[str] = None,
    out_meta: Optional[str] = None,
    *extra_paths: Optional[str],
    **named_paths: Optional[str],
) -> None:
    """Hard guardrail: raise PermissionError if target_id or any write path references 08 cibermonge."""
    if is_excluded_class(target_id):
        raise PermissionError(
            f"FORBIDDEN: '{target_id}' is excluded benchmark class 08 cibermonge (Lutador Cinético) "
            "and MUST NEVER be modified!"
        )
    checks: List[Tuple[str, Optional[str]]] = [
        ("out_fbx", out_fbx),
        ("out_blend", out_blend),
        ("out_meta", out_meta),
    ]
    for i, ep in enumerate(extra_paths):
        checks.append((f"out_path[{i}]", ep))
    for k, v in named_paths.items():
        checks.append((k, v))
    for label, p in checks:
        if _path_targets_excluded(p):
            raise PermissionError(
                f"FORBIDDEN: {label}='{p}' targets excluded benchmark class 08 cibermonge "
                "and MUST NEVER be overwritten!"
            )


def assert_source_allowed(source_path: str) -> None:
    """Hard guardrail: reject known corrupted/misnamed source paths (Class_17) and excluded 08 cibermonge sources."""
    if not source_path or not str(source_path).strip():
        raise ValueError("source_path cannot be empty")

    if _path_targets_excluded(source_path):
        raise ValueError(
            f"FORBIDDEN SOURCE PATH: '{source_path}'. "
            "Excluded benchmark class 08 cibermonge (Lutador Cinético) MUST NEVER be processed!"
        )

    raw_s = str(source_path).replace("\\", "/")
    candidates = [
        os.path.normpath(raw_s).replace("\\", "/").lower(),
        str(_safe_resolve_path(raw_s)).replace("\\", "/").lower(),
    ]

    if os.path.exists(source_path):
        candidates.append(os.path.realpath(source_path).replace("\\", "/").lower())

    repo_cand = resolve_repo_path(raw_s)
    candidates.append(os.path.normpath(repo_cand).replace("\\", "/").lower())
    candidates.append(str(_safe_resolve_path(repo_cand)).replace("\\", "/").lower())
    if os.path.exists(repo_cand):
        candidates.append(os.path.realpath(repo_cand).replace("\\", "/").lower())

    for forbidden in FORBIDDEN_SOURCE_PATHS:
        f_norm = os.path.normpath(forbidden.replace("\\", "/")).replace("\\", "/").lower()
        parts = [p for p in f_norm.split("/") if p]
        short_suffix = "/".join(parts[-2:]) if len(parts) >= 2 else f_norm
        for cand in candidates:
            if (
                cand == f_norm
                or cand.endswith("/" + f_norm)
                or cand == short_suffix
                or cand.endswith("/" + short_suffix)
            ):
                raise ValueError(
                    f"FORBIDDEN SOURCE PATH: '{source_path}'. "
                    "RiggedClasses/Class_17_TecelaNeon_Rigged.blend is a misnamed copy of "
                    "Class_16_AtiradorFotons! Use BlenderSource/Characters/RiggedAll/Class_17_TecelaNeon_Rigged.blend."
                )


def _normalize_profile_dict(stem_key: str, raw: Dict[str, Any]) -> Dict[str, Any]:
    """Normalize legacy and schema-v2 profile fields into a consistent dictionary."""
    prof = dict(raw)
    model_stem = prof.get("model_stem") or stem_key
    prof["model_stem"] = model_stem

    if not prof.get("class_id"):
        entry = resolve_class_entry(model_stem)
        if entry:
            prof["class_id"] = entry[1]
        else:
            prof["class_id"] = model_stem.lower()

    if not prof.get("source_path"):
        if prof.get("glb"):
            prof["source_path"] = prof["glb"]
        elif prof.get("source_blend"):
            prof["source_path"] = prof["source_blend"]

    if not prof.get("out_blend") and prof.get("blend"):
        prof["out_blend"] = prof["blend"]

    if not prof.get("out_fbx"):
        subdir = prof.get("subdir", "Classes")
        prof["out_fbx"] = os.path.join("Game", "Assets", "Resources", "Models", "Characters", subdir, f"{model_stem}.fbx")

    # Normalize cloth_masks while keeping compatibility with top-level keys
    cm = dict(prof.get("cloth_masks") or {})
    legacy_cm_keys = (
        "feather_m",
        "rigid_head",
        "head_x_max",
        "head_y_max",
        "head_z_max",
        "left_wing",
        "protect_back_fixture",
        "back_fixture_y_min",
        "back_fixture_z_min",
        "back_fixture_wing_x_min",
        "back_fixture_wing_z_min",
        "protect_collar_petals",
        "protect_front_tabard",
        "front_tabard_x",
        "front_tabard_z_min",
        "front_tabard_y_offset",
        "front_tabard_exclude_knees",
        "protect_back_cloak",
        "back_cloak_x_max",
        "back_cloak_y_min",
        "back_cloak_y_offset",
        "back_cloak_z_min",
        "back_cloak_z_top_offset",
        "wrist_veil_gradient",
        "lock_back_scabbard",
        "back_scabbard_lock",
    )
    for k in legacy_cm_keys:
        if k not in cm and k in prof:
            cm[k] = prof[k]
    if "back_scabbard_lock" in cm and "lock_back_scabbard" not in cm:
        cm["lock_back_scabbard"] = cm["back_scabbard_lock"]
    prof["cloth_masks"] = cm
    return prof


def discover_rig_profiles(
    builtin_profiles: Dict[str, Dict[str, Any]],
    profile_json_path: Optional[str] = None,
) -> Tuple[Dict[str, Dict[str, Any]], Dict[str, str]]:
    """
    Discover and merge rigging profiles in precedence order:
      1. Built-in profiles (lowest precedence)
      2. Plug-in `arcana_pipeline/profiles_batch_*.py` modules (sorted filename order)
      3. Explicit `--profile-json` file (highest precedence)

    Returns `(profiles_by_stem, alias_to_stem)`.
    """
    merged: Dict[str, Dict[str, Any]] = {}
    for k, v in builtin_profiles.items():
        norm = _normalize_profile_dict(k, v)
        merged[norm["model_stem"]] = norm

    # Ensure SCRIPTS_DIR is on sys.path for package imports
    if SCRIPTS_DIR not in sys.path:
        sys.path.insert(0, SCRIPTS_DIR)

    batch_files = sorted(glob.glob(os.path.join(PACKAGE_DIR, "profiles_batch_*.py")))
    for bf in batch_files:
        mod_stem = os.path.splitext(os.path.basename(bf))[0]
        mod_name = f"arcana_pipeline.{mod_stem}"
        try:
            mod = importlib.import_module(mod_name)
        except Exception:
            spec = importlib.util.spec_from_file_location(mod_name, bf)
            if spec is None or spec.loader is None:
                continue
            mod = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(mod)
        batch_dict = getattr(mod, "PROFILES", None) or getattr(mod, "CHARACTER_PROFILES", None)
        if isinstance(batch_dict, dict):
            for k, v in batch_dict.items():
                if isinstance(v, dict):
                    norm = _normalize_profile_dict(k, v)
                    merged[norm["model_stem"]] = norm

    if profile_json_path:
        with open(profile_json_path, "r", encoding="utf-8") as rf:
            data = json.load(rf)
        if isinstance(data, dict):
            # Support either single profile dict (has source_path/model_stem) or {key: profile_dict}
            if "source_path" in data or "glb" in data or "model_stem" in data:
                stem = data.get("model_stem") or data.get("class_id") or "CustomProfile"
                norm = _normalize_profile_dict(stem, data)
                merged[norm["model_stem"]] = norm
            else:
                for k, v in data.items():
                    if isinstance(v, dict):
                        norm = _normalize_profile_dict(k, v)
                        merged[norm["model_stem"]] = norm

    alias_to_stem: Dict[str, str] = {}
    for stem, prof in merged.items():
        alias_to_stem[stem] = stem
        alias_to_stem[stem.lower()] = stem
        cid = prof.get("class_id")
        if cid:
            alias_to_stem[cid] = stem
            alias_to_stem[cid.lower()] = stem
        entry = resolve_class_entry(stem) or (resolve_class_entry(cid) if cid else None)
        if entry:
            idx, c_id, m_stem = entry
            if m_stem == stem:
                alias_to_stem[idx] = stem
                alias_to_stem[str(int(idx))] = stem
                alias_to_stem[c_id] = stem
                alias_to_stem[c_id.lower()] = stem

    return merged, alias_to_stem


def discover_idle_batch_modules() -> List[str]:
    """Return sorted dotted module names for any present `arcana_pipeline/idles_batch_*.py` plug-ins."""
    files = sorted(glob.glob(os.path.join(PACKAGE_DIR, "idles_batch_*.py")))
    return [f"arcana_pipeline.{os.path.splitext(os.path.basename(f))[0]}" for f in files]


__all__ = [
    "PACKAGE_DIR",
    "SCRIPTS_DIR",
    "PROJECT_ROOT",
    "SRC_CHAR_DIR",
    "RIGGED_CLASSES_DIR",
    "RIGGED_ALL_DIR",
    "ANIM_HERO_DIR",
    "UNITY_CHAR_DIR",
    "UNITY_CLASSES_DIR",
    "UNITY_CLASSES_TEX_DIR",
    "MIXAMO_TPOSE_FBX",
    "CLASS_REGISTRY",
    "CLASS_BY_INDEX",
    "CLASS_BY_ID",
    "CLASS_BY_STEM",
    "EXCLUDED_CLASS_IDS",
    "FORBIDDEN_SOURCE_PATHS",
    "DEFORM_BONES",
    "resolve_class_entry",
    "resolve_repo_path",
    "is_excluded_class",
    "assert_not_excluded",
    "assert_source_allowed",
    "discover_rig_profiles",
    "discover_idle_batch_modules",
]
