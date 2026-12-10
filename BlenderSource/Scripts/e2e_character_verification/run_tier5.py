#!/usr/bin/python3 -B
"""Standalone White-Box Tier 5 Adversarial Regression Suite for PlanetExplorer (M6 Phase 2).

Covers 15 genuinely independent, fail-closed white-box adversarial tests:
  - T5_CS_01..T5_CS_06: Live .NET 8 / C# 9.0 Driver IEEE-754 & Configure() reuse torture,
    all-42 Mood hygiene, rapid 34-profile shared-Driver & persistent-Stage carousel torture,
    dynamic reflection execution of all pure EditMode tests + 7-vector HandTargets JSON parity,
    Catalog boundaries / CloneShallow() / zero-cibermonge / 18-file frozen SHA-256 guard.
  - T5_PY_01..T5_PY_09: All-204-frame deformed mesh sweep (4,284 frames) + C1 seam continuity,
    dense 204-frame circular phase-shift & time-reversed T3_PW_11 invariance + negative self-test,
    exact Frame-1 6-DoF orthonormal HandTargets parity (42 hands), sync_authored_idle_metas NaN/
    malformed/77-bone/CRLF/idempotency + live 22/22 check, binary FBX infinite-loop DoS &
    struct/zlib guards on BOTH parsers, live 25-file 08 cibermonge write-guard + plug-in/source
    guards, corrupt --hand-targets-out JSON preservation, solve_two_bone_world boundary checks,
    discover_rig_profiles / meta-reset contracts + Cycles locked-seed off-sample determinism floor.

Usage:
  PYTHONDONTWRITEBYTECODE=1 /usr/bin/python3 -B \
      BlenderSource/Scripts/e2e_character_verification/run_tier5.py \
      [--threads 1|2] [--json-out <tmp_json>] [--repo-root <path>]
"""

import os
import sys

# Enforce zero bytecode creation before ANY local import!
sys.dont_write_bytecode = True
os.environ["PYTHONDONTWRITEBYTECODE"] = "1"


def _sanitized_system_env_bootstrap():
    env = dict(os.environ)
    for k in list(env.keys()):
        if k.startswith(("PYENV_", "_PYENV_")) or k in (
            "PYTHONHOME",
            "PYTHONPATH",
            "VIRTUAL_ENV",
            "CONDA_PREFIX",
        ):
            env.pop(k, None)
    path_parts = [
        p for p in env.get("PATH", "").split(os.pathsep) if p and "pyenv" not in p.lower()
    ]
    for req in ("/usr/local/bin", "/usr/bin", "/bin"):
        if req not in path_parts:
            path_parts.append(req)
    env["PATH"] = os.pathsep.join(path_parts)
    env["PYTHONDONTWRITEBYTECODE"] = "1"
    return env


def _ensure_system_python() -> None:
    if os.environ.get("_T5_REEXEC_DONE") == "1":
        return
    needs_reexec = (
        os.path.realpath(sys.executable) != os.path.realpath("/usr/bin/python3")
        or any("pyenv" in p.lower() for p in os.environ.get("PATH", "").split(os.pathsep))
        or any(k.startswith(("PYENV_", "_PYENV_")) for k in os.environ)
    )
    if not needs_reexec:
        try:
            import numpy  # noqa: F401
            import yaml  # noqa: F401
            from PIL import Image  # noqa: F401
        except ImportError:
            needs_reexec = True
    if needs_reexec and os.path.isfile("/usr/bin/python3"):
        env = _sanitized_system_env_bootstrap()
        env["_T5_REEXEC_DONE"] = "1"
        os.execve(
            "/usr/bin/python3",
            ["/usr/bin/python3", "-B", os.path.abspath(__file__)] + sys.argv[1:],
            env,
        )


if __name__ == "__main__":
    _ensure_system_python()

import argparse
from dataclasses import dataclass, field
import hashlib
import json
import math
from pathlib import Path
import re
import shutil
import struct
import subprocess
import tempfile
import textwrap
import time
from typing import Any, Dict, List, Optional, Tuple
import zlib

import numpy as np

SUITE_ROOT = os.path.dirname(os.path.abspath(__file__))
if SUITE_ROOT not in sys.path:
    sys.path.insert(0, SUITE_ROOT)

from common import sanitized_system_env, validate_safe_output_path
from common.cache_context import strip_cs_comments
from common.constants import (
    ALL_22_CLASSES,
    CIBERMONGE_CSHARP_OCCURRENCE_COUNTS,
    CIBERMONGE_FILES_SHA256,
    CLASSES_MODELS_REL,
    CLASSES_TEX_REL,
    EXCLUDED_CLASS_ID,
    HERO_ANIMS_REL,
    TARGET_21_CLASSES,
    TARGET_21_IDS,
)
from common.dotnet_runner import DOTNET_BIN, REAL_PRESENTATION_FILES, REAL_TEST_FILES

BLENDER_BIN = "/usr/bin/blender"

# Cryptographic SHA-256 baselines for ALL 18 frozen opaque-box Tier 1-4 suite files
FROZEN_18_E2E_FILES_SHA256: Dict[str, str] = {
    "BlenderSource/Scripts/e2e_character_verification/common/__init__.py": (
        "687befa1917af9eee9377236b1ac665a159cfbe5b04922db260e64e269aca878"
    ),
    "BlenderSource/Scripts/e2e_character_verification/common/blender_metric_worker.py": (
        "e592d66d461905e0a4d283679d9dabac43030c35085c7fe3ae6ef98b3aa36ecb"
    ),
    "BlenderSource/Scripts/e2e_character_verification/common/blender_visual_worker.py": (
        "a78bf0825047838e5f4aba1331e978ef72ad0574b015a0eeb779b9ca135e7d29"
    ),
    "BlenderSource/Scripts/e2e_character_verification/common/cache_context.py": (
        "97cdecc52c2937cb405ac3d92d126cc5173e1e0bd0ddcc4b836b6024eef72d50"
    ),
    "BlenderSource/Scripts/e2e_character_verification/common/constants.py": (
        "b5428fcd7f417bc487c5bcf6a0feec3bae61c98e53d56682f2377f3d051588b2"
    ),
    "BlenderSource/Scripts/e2e_character_verification/common/dotnet_runner.py": (
        "95de3334cd4b24f1d92304396f02b74599eb4a83a89a45365da8b09122dbc130"
    ),
    "BlenderSource/Scripts/e2e_character_verification/common/fbx_binary_parser.py": (
        "82b62ff46fe24f26a095da3f5eb4a3887c6f4dd55f5b930ecce347672c5c57fa"
    ),
    "BlenderSource/Scripts/e2e_character_verification/common/meta_and_assets.py": (
        "6a1e150fbeef119ebeade91a4f421442249f2577ca5f1bfeee76b00ec3f0f6b0"
    ),
    "BlenderSource/Scripts/e2e_character_verification/dotnet_harness/E2EInspector.cs": (
        "276dce54d3f58639dfb175a2541f2a3b3611c792869b9a7878af3370e8bc9da4"
    ),
    "BlenderSource/Scripts/e2e_character_verification/dotnet_harness/NUnitStubs.cs": (
        "31c847875cb710fde2e5fadabc66b816c37486715f2f534cd679aca0d4e10791"
    ),
    "BlenderSource/Scripts/e2e_character_verification/dotnet_harness/PresentationStubs.cs": (
        "e8b5f1646b89b2f5eeb643434f9fcb44ef88fe0ce942634234d72ead7fb9869c"
    ),
    "BlenderSource/Scripts/e2e_character_verification/dotnet_harness/UnityStubs.cs": (
        "c421b7b1829c1b5995adf916991f6ecaec7e009e593f765085a6e91dc755562d"
    ),
    "BlenderSource/Scripts/e2e_character_verification/run_e2e.py": (
        "9736fb0714cdc99446d182259064f7824a2e7bed975a26cc50542fda2fc34edd"
    ),
    "BlenderSource/Scripts/e2e_character_verification/tiers/__init__.py": (
        "5a34b2a0fc4584451f0f546a6d49ebb8241441b8f7ad3ea6746138705c6e2300"
    ),
    "BlenderSource/Scripts/e2e_character_verification/tiers/tier1_feature_coverage.py": (
        "8b196724e5ebe03c0b1afbb15e01c6deacfa8fa56052351de4d1f60a79cdb913"
    ),
    "BlenderSource/Scripts/e2e_character_verification/tiers/tier2_boundary_cases.py": (
        "e0303d75f9e3472476567bbd7ca752a375ee3b600851df3edb14a5494272108b"
    ),
    "BlenderSource/Scripts/e2e_character_verification/tiers/tier3_pairwise.py": (
        "8de5625cbf7357f536d7652a8eae61211e893cfa1ec95e25839c9b6e00c2fdb5"
    ),
    "BlenderSource/Scripts/e2e_character_verification/tiers/tier4_scenarios.py": (
        "6543abf752c4e0c4585068e5cf5b89d73b348aac90037893917d8019e7779f25"
    ),
}


@dataclass
class Tier5Result:
    test_id: str
    category: str
    title: str
    passed: bool
    failures: List[str] = field(default_factory=list)
    metrics: Dict[str, Any] = field(default_factory=dict)

    def to_dict(self) -> Dict[str, Any]:
        return {
            "test_id": self.test_id,
            "tier": 5,
            "category": self.category,
            "title": self.title,
            "passed": self.passed,
            "failures": self.failures,
            "metrics": self.metrics,
        }


def _sha256_file(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as rf:
        for chunk in iter(lambda: rf.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def _auto_detect_repo_root() -> str:
    cur = Path(SUITE_ROOT).resolve()
    for p in [cur] + list(cur.parents):
        if (p / "Game" / "Assets").is_dir() and (p / "BlenderSource").is_dir():
            return str(p)
    return str(Path.cwd().resolve())


def _xml_escape(s: str) -> str:
    return (
        s.replace("&", "&amp;")
        .replace("<", "&lt;")
        .replace(">", "&gt;")
        .replace('"', "&quot;")
    )


def _load_hand_targets_jsons(repo_root: str) -> Dict[str, Dict[str, Any]]:
    merged: Dict[str, Dict[str, Any]] = {}
    for fname in ("hand_targets_batch_a1.json", "hand_targets_batch_a2b1.json", "hand_targets_batch_b2.json"):
        fpath = os.path.join(repo_root, "BlenderSource", "Scripts", "arcana_pipeline", fname)
        if not os.path.isfile(fpath):
            raise FileNotFoundError(f"Missing HandTargets JSON: {fpath}")
        with open(fpath, "r", encoding="utf-8") as rf:
            data = json.load(rf)
        if not isinstance(data, dict):
            raise ValueError(f"Invalid HandTargets JSON dict in {fpath}")
        merged.update(data)
    return merged


def _is_finite_num(val: Any) -> bool:
    return isinstance(val, (int, float)) and not isinstance(val, bool) and math.isfinite(float(val))


def _finite_vec3(val: Any) -> Optional[List[float]]:
    if not isinstance(val, (list, tuple)) or len(val) != 3:
        return None
    if not all(_is_finite_num(c) for c in val):
        return None
    return [float(c) for c in val]


def _decode_subproc_text(raw: Any) -> str:
    if raw is None:
        return ""
    if isinstance(raw, bytes):
        return raw.decode("utf-8", errors="replace")
    return str(raw)


def _run_cmd_safe(
    cmd: List[str],
    *,
    env: Dict[str, str],
    timeout: float,
) -> Tuple[Optional[int], str, str, Optional[str]]:
    """Run a subprocess cleanly, converting TimeoutExpired into a structured diagnostic tuple."""
    try:
        proc = subprocess.run(
            cmd,
            capture_output=True,
            text=True,
            env=env,
            timeout=timeout,
        )
        return proc.returncode, proc.stdout, proc.stderr, None
    except subprocess.TimeoutExpired as exc:
        out_s = _decode_subproc_text(exc.stdout)
        err_s = _decode_subproc_text(exc.stderr)
        return None, out_s, err_s, f"Timed out after {timeout}s"


# ===========================================================================
# PART A — Live .NET 8 / C# 9.0 White-Box Tier 5 Inspector (T5_CS_01..06)
# ===========================================================================

TIER5_INSPECTOR_CS = r'''
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Tests;
using PlanetDiscover.Tests.EditMode;
using UnityEngine;

namespace PlanetDiscover.Tier5Harness
{
    public static class Program
    {
        private static readonly string[] Target21Ids =
        {
            "sucateiro", "bio_alquimista", "luminar", "terraformador", "vanguarda", "emissario",
            "sintetizador", "lancador_orbital", "psionico", "cronomante_estelar", "ronin_cristal",
            "saqueador", "cavaleiro_vazio", "oraculo_quantico", "arcanista_plasma", "atirador_fotons",
            "tecela_neon", "espectro_fase", "invocador_cosmico", "holografico", "nucleo_primordial"
        };

        private static readonly string[] ArmedLegendary10 =
        {
            "paladina_solar", "grao_arquiteto_lamina", "engenheiro_balistico", "inquisidor_psionico",
            "hibrida_draconica", "quebradora_sistemas", "mercenario_dimensional",
            "gemea_celeste", "gemeo_abissal", "corsario_estelar"
        };

        // Unity-Editor / real-FBX-Animator / AssetDatabase dependent test methods (cannot run without Unity FBX import)
        private static readonly HashSet<string> UnityEditorOnlyTests = new HashSet<string>(StringComparer.Ordinal)
        {
            "CharacterIdlePersonalityTests.PoleCarry_StaffStandsUp_BaseOnFloor_HandOnShaft",
            "CharacterIdlePersonalityTests.LeavingIdle_RestoresCombatWeaponCalibration",
            "CharacterIdlePersonalityTests.PrincessIdle_UsesLivelyLoopingClip_WithoutTwistedLegacyAuthoredHandIK",
            "CharacterIdlePersonalityTests.Driver_NonFiniteOrNegativeLivingMotionScale_AndDt_NeverPoisonRig",
            "CharacterIdlePersonalityTests.Driver_ConfigureReuse_ResetsDiagnosticsWeaponAndWroteLast",
            "HeroAuthoredBatchTests.AuthoredIdle_HandIK_MatchesBlender",
            "HeroAuthoredBatchTests.AuthoredIdle_WeaponShape_MatchBlender",
            "HeroAuthoredBatchTests.AuthoredIdle_WeaponGripAndTip_MatchBlender",
            "HeroAuthoredPoseTests.HeroBaseModels_HaveAll30FingerBonesMappedInHumanoidAvatar",
            "HeroAuthoredPoseTests.AuthoredClip_IsHumanLoopWithFingerCurves",
            "HeroAuthoredPoseTests.AuthoredIdle_SkipsProceduralLayer_AndKeepsPoseOfTheClip",
            "HeroAuthoredPoseTests.AuthoredIdle_Pose_IsProudAndUpright",
            "HeroAuthoredPoseTests.AuthoredIdle_SwordSitsOnPalm_AndLeavingIdleRestoresDefaultGrip",
            "HeroAuthoredPoseTests.AuthoredIdle_BladePointsLowForward_ClearOfTheLegs",
            "HeroAuthoredPoseTests.AuthoredIdle_HandIK_MatchesBlenderPose_TipNearTarget",
            "HeroAuthoredPoseTests.LivingAuthoredMotion_ProducesVisibleBreathingSwayAndHeadLook",
            "InteractableVisualGuardTests.CheckpointMonolith_Prefab_IsComplete_AndSized",
            "InteractableVisualGuardTests.CheckpointMonolith_States_InactiveDim_ActiveBright",
            "InteractableVisualGuardTests.AllBuildScenes_EveryInteractableHasRenderableVisual",
            "InteractableVisualGuardTests.AllBuildScenes_EveryCheckpointSocketHasMonolithOrModel_AndCollider",
            "InteractableVisualGuardTests.CenarioA_CheckpointsBandC_HaveMonolith",
            "InteractableVisualGuardTests.AllPrefabs_InteractablesHaveRenderableVisual",
            "InteractableVisualGuardTests.BuildGate_IsRegistered",
            "Weapons3DAndSixTierEquipmentTests.CharacterWeaponAttachment_MountsOnMixamoBones_WithScaleCompensation",
            "Weapons3DAndSixTierEquipmentTests.UniqueWeaponScaling_AndTieredGearAndSkillNecklaces_WorkAsDesigned",
        };

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        private static bool IsFinite(Quaternion q) => IsFinite(q.x) && IsFinite(q.y) && IsFinite(q.z) && IsFinite(q.w);

        private sealed class MockRig
        {
            public GameObject Root;
            public Animator Animator;
            public HeroAnimationController Anim;
            public CharacterIdlePersonalityDriver Driver;
            public Dictionary<HumanBodyBones, (Transform t, Vector3 basePos)> Bones = new Dictionary<HumanBodyBones, (Transform, Vector3)>();
            public Transform WeaponTransform;
            public Vector3 WeaponCombatPos = new Vector3(0.015f, 0.068f, 0.022f);
            public Quaternion WeaponCombatRot = Quaternion.Euler(52f, -8f, 11f);
            public CharacterWeaponAttachmentController WeaponCtrl;

            public void ResetBones()
            {
                foreach (var kv in Bones)
                {
                    kv.Value.t.localPosition = kv.Value.basePos;
                    kv.Value.t.localRotation = Quaternion.identity;
                }
            }

            public bool AllBonesFinite()
            {
                foreach (var kv in Bones)
                {
                    if (!IsFinite(kv.Value.t.position) || !IsFinite(kv.Value.t.localPosition)
                        || !IsFinite(kv.Value.t.rotation) || !IsFinite(kv.Value.t.localRotation))
                        return false;
                }
                return true;
            }
        }

        private static MockRig CreateMockRig(string name, bool attachWeapon = false)
        {
            var rig = new MockRig();
            rig.Root = new GameObject(name);
            rig.Animator = rig.Root.AddComponent<Animator>();
            rig.Animator.avatar = new Avatar { isHuman = true, isValid = true };

            var defs = new (HumanBodyBones bone, Vector3 pos)[]
            {
                (HumanBodyBones.Hips, new Vector3(0f, 0.90f, 0f)),
                (HumanBodyBones.Spine, new Vector3(0f, 1.02f, 0f)),
                (HumanBodyBones.Chest, new Vector3(0f, 1.18f, 0f)),
                (HumanBodyBones.UpperChest, new Vector3(0f, 1.32f, 0f)),
                (HumanBodyBones.Neck, new Vector3(0f, 1.46f, 0f)),
                (HumanBodyBones.Head, new Vector3(0f, 1.56f, 0f)),
                (HumanBodyBones.LeftShoulder, new Vector3(-0.08f, 1.40f, 0f)),
                (HumanBodyBones.RightShoulder, new Vector3(0.08f, 1.40f, 0f)),
                (HumanBodyBones.LeftUpperArm, new Vector3(-0.18f, 1.38f, 0f)),
                (HumanBodyBones.RightUpperArm, new Vector3(0.18f, 1.38f, 0f)),
                (HumanBodyBones.LeftLowerArm, new Vector3(-0.42f, 1.38f, 0f)),
                (HumanBodyBones.RightLowerArm, new Vector3(0.42f, 1.38f, 0f)),
                (HumanBodyBones.LeftHand, new Vector3(-0.64f, 1.38f, 0f)),
                (HumanBodyBones.RightHand, new Vector3(0.64f, 1.38f, 0f)),
                (HumanBodyBones.LeftUpperLeg, new Vector3(-0.10f, 0.88f, 0f)),
                (HumanBodyBones.RightUpperLeg, new Vector3(0.10f, 0.88f, 0f)),
                (HumanBodyBones.LeftLowerLeg, new Vector3(-0.11f, 0.48f, 0f)),
                (HumanBodyBones.RightLowerLeg, new Vector3(0.11f, 0.48f, 0f)),
                (HumanBodyBones.LeftFoot, new Vector3(-0.12f, 0.11f, 0f)),
                (HumanBodyBones.RightFoot, new Vector3(0.12f, 0.11f, 0f)),
                (HumanBodyBones.LeftToes, new Vector3(-0.12f, 0.02f, 0.12f)),
                (HumanBodyBones.RightToes, new Vector3(0.12f, 0.02f, 0.12f)),
            };

            foreach (var (bone, pos) in defs)
            {
                var bgo = new GameObject(bone.ToString());
                bgo.transform.SetParent(rig.Root.transform, false);
                bgo.transform.localPosition = pos;
                bgo.transform.localRotation = Quaternion.identity;
                rig.Animator.BoneMap[bone] = bgo.transform;
                rig.Bones[bone] = (bgo.transform, pos);
            }

            if (attachWeapon)
            {
                var wgo = new GameObject("EquippedWeapon_R");
                wgo.transform.SetParent(rig.Bones[HumanBodyBones.RightHand].t, false);
                wgo.transform.localPosition = rig.WeaponCombatPos;
                wgo.transform.localRotation = rig.WeaponCombatRot;
                var mf = wgo.AddComponent<MeshFilter>();
                mf.sharedMesh = new Mesh();
                rig.WeaponTransform = wgo.transform;
                rig.WeaponCtrl = rig.Root.AddComponent<CharacterWeaponAttachmentController>();
                var fPath = typeof(CharacterWeaponAttachmentController).GetField(
                    "_activeRightModelPath",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (fPath != null) fPath.SetValue(rig.WeaponCtrl, "Models/Weapons/wpn_t4_espada_1m");
            }

            rig.Anim = rig.Root.AddComponent<HeroAnimationController>();
            rig.Anim.CurrentState = HeroMotionState.IdleOrStop;
            rig.Driver = rig.Root.AddComponent<CharacterIdlePersonalityDriver>();
            return rig;
        }

        private static IdlePersonality ClonePersonality(IdlePersonality src)
        {
            var m = typeof(IdlePersonality).GetMethod("CloneShallow", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return (IdlePersonality)m.Invoke(src, null);
        }

        private static Dictionary<string, object> RunT5_CS_01()
        {
            var fails = new List<string>();
            var metrics = new Dictionary<string, object>();
            bool prevFlag = CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests;
            bool prevPlay = Application.isPlaying;
            var applyLivingMi = typeof(CharacterIdlePersonalityDriver).GetMethod(
                "ApplyLivingAuthoredMotion", BindingFlags.Instance | BindingFlags.NonPublic);
            var weightProp = typeof(CharacterIdlePersonalityDriver).GetProperty("Weight");
            var weightSetter = weightProp.GetSetMethod(nonPublic: true);

            try
            {
                var baseP = CharacterIdlePersonalityCatalog.Get("hero_prince_anu");
                var rig = CreateMockRig("T5_CS_01_Rig");
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = true;
                Application.isPlaying = false;

                // 1A: LivingMotionScale IEEE-754 sweep
                float[] scales = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, -0.0f, 0f, 0.0001f, 0.00011f, 0.5f, 1f, 2f, float.MaxValue };
                float disp05 = 0f, disp10 = 0f, disp20 = 0f, dispMax = 0f;
                int scaleCases = 0;

                foreach (float s in scales)
                {
                    scaleCases++;
                    var clone = ClonePersonality(baseP);
                    clone.LivingMotionScale = s;
                    rig.ResetBones();
                    rig.Anim.ActiveClipResourceName = clone.ClipName;
                    rig.Driver.Configure(clone, fullLayer: true);
                    Time.frameCount++;
                    rig.Driver.ApplyNow(0.25f);

                    if (!rig.AllBonesFinite() || !IsFinite(rig.Driver.Weight))
                    {
                        fails.Add($"LMS={s}: non-finite bone or Weight after ApplyNow");
                        continue;
                    }

                    var hips = rig.Bones[HumanBodyBones.Hips];
                    var chest = rig.Bones[HumanBodyBones.Chest];
                    var head = rig.Bones[HumanBodyBones.Head];
                    float hipMm = (hips.t.localPosition - hips.basePos).magnitude * 1000f;
                    float chestDeg = Quaternion.Angle(Quaternion.identity, chest.t.localRotation);
                    float headDeg = Quaternion.Angle(Quaternion.identity, head.t.localRotation);

                    // Direct ApplyLivingAuthoredMotion out-param verification
                    rig.ResetBones();
                    object[] outArgs = { Vector3.zero, Vector3.zero, 0f, 0f };
                    applyLivingMi.Invoke(rig.Driver, outArgs);
                    var rDelta = (Vector3)outArgs[0];
                    var lDelta = (Vector3)outArgs[1];
                    float bPitch = (float)outArgs[2];
                    float bYaw = (float)outArgs[3];
                    if (!IsFinite(rDelta) || !IsFinite(lDelta) || !IsFinite(bPitch) || !IsFinite(bYaw))
                        fails.Add($"LMS={s}: non-finite out params from ApplyLivingAuthoredMotion");

                    if (float.IsNaN(s) || float.IsInfinity(s) || s <= 0.0001f)
                    {
                        if (hipMm > 1e-4f || chestDeg > 1e-4f || headDeg > 1e-4f)
                            fails.Add($"LMS={s}: expected zero motion, got hip={hipMm:F4}mm chest={chestDeg:F4}d head={headDeg:F4}d");
                        if (rDelta != Vector3.zero || lDelta != Vector3.zero || bPitch != 0f || bYaw != 0f)
                            fails.Add($"LMS={s}: expected zero out params, got r={rDelta} bP={bPitch} bY={bYaw}");
                    }
                    else if (Mathf.Approximately(s, 0.5f)) disp05 = hipMm;
                    else if (Mathf.Approximately(s, 1.0f)) disp10 = hipMm;
                    else if (Mathf.Approximately(s, 2.0f)) disp20 = hipMm;
                    else if (s == float.MaxValue) dispMax = hipMm;
                }

                if (disp10 <= 1.0f) fails.Add($"LMS=1.0 produced insufficient living motion ({disp10:F4}mm)");
                if (Mathf.Abs(disp05 - 0.5f * disp10) > 0.05f * Mathf.Max(1f, disp10))
                    fails.Add($"LMS=0.5 non-linear scaling: {disp05:F4} vs 0.5*{disp10:F4}");
                if (Mathf.Abs(disp20 - disp10) > 0.01f)
                    fails.Add($"LMS=2.0 not clamped to 1.0: {disp20:F4} vs {disp10:F4}");
                if (Mathf.Abs(dispMax - disp10) > 0.01f)
                    fails.Add($"LMS=float.MaxValue not clamped to 1.0: {dispMax:F4} vs {disp10:F4}");

                // 1B: Direct Weight injection into ApplyLivingAuthoredMotion
                float[] weights = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, 0f, 2f };
                foreach (float wInj in weights)
                {
                    var clone = ClonePersonality(baseP);
                    clone.LivingMotionScale = 1f;
                    rig.ResetBones();
                    rig.Anim.ActiveClipResourceName = clone.ClipName;
                    rig.Driver.Configure(clone, fullLayer: true);
                    rig.Driver.ApplyNow(0.25f);
                    rig.ResetBones();
                    weightSetter.Invoke(rig.Driver, new object[] { wInj });
                    object[] outArgs = { Vector3.zero, Vector3.zero, 0f, 0f };
                    applyLivingMi.Invoke(rig.Driver, outArgs);
                    var rD = (Vector3)outArgs[0];
                    var lD = (Vector3)outArgs[1];
                    float bP = (float)outArgs[2];
                    float bY = (float)outArgs[3];
                    if (!rig.AllBonesFinite() || !IsFinite(rD) || !IsFinite(lD) || !IsFinite(bP) || !IsFinite(bY))
                        fails.Add($"Direct Weight={wInj}: non-finite output");
                    if (float.IsNaN(wInj) || float.IsInfinity(wInj) || wInj <= 0f)
                    {
                        float dH = (rig.Bones[HumanBodyBones.Hips].t.localPosition - rig.Bones[HumanBodyBones.Hips].basePos).magnitude * 1000f;
                        if (dH > 1e-4f || rD != Vector3.zero || lD != Vector3.zero || bP != 0f || bY != 0f)
                            fails.Add($"Direct Weight={wInj}: expected zero output, got hip={dH:F4}mm");
                    }
                }

                // 1C: ApplyNow(dt) poisoning + healthy recovery in BOTH EditMode & PlayMode
                float[] badDts = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1f, float.MaxValue };
                foreach (bool playMode in new[] { false, true })
                {
                    Application.isPlaying = playMode;
                    foreach (float bdt in badDts)
                    {
                        var clone = ClonePersonality(baseP);
                        rig.ResetBones();
                        rig.Anim.ActiveClipResourceName = clone.ClipName;
                        rig.Driver.Configure(clone, fullLayer: true);
                        Time.frameCount++;
                        rig.Driver.ApplyNow(bdt);
                        if (!rig.AllBonesFinite() || !IsFinite(rig.Driver.Weight) || rig.Driver.Weight < 0f || rig.Driver.Weight > 1f)
                            fails.Add($"play={playMode} dt={bdt}: poisoned immediately (W={rig.Driver.Weight})");

                        // Healthy recovery
                        rig.ResetBones();
                        Time.frameCount++;
                        rig.Driver.ApplyNow(0.25f);
                        rig.ResetBones();
                        Time.frameCount++;
                        rig.Driver.ApplyNow(0.25f);
                        if (!rig.AllBonesFinite() || !IsFinite(rig.Driver.Weight) || Mathf.Abs(rig.Driver.Weight - 1f) > 1e-4f)
                            fails.Add($"play={playMode} dt={bdt}: failed healthy recovery (W={rig.Driver.Weight})");
                    }
                }

                // 1D: Non-finite StartNormalized
                Application.isPlaying = false;
                foreach (float badStart in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue })
                {
                    var clone = ClonePersonality(baseP);
                    clone.StartNormalized = badStart;
                    rig.ResetBones();
                    rig.Anim.ActiveClipResourceName = clone.ClipName;
                    rig.Driver.Configure(clone, fullLayer: true);
                    Time.frameCount++;
                    rig.Driver.ApplyNow(0.25f);
                    if (!rig.AllBonesFinite())
                        fails.Add($"StartNormalized={badStart}: non-finite bones");
                }

                // 1E: Procedural GlitchAmount > 0 with ApplyNow(NaN) + recovery
                var holoFb = CharacterIdlePersonalityCatalog.Get("holografico").Fallback;
                rig.ResetBones();
                rig.Anim.ActiveClipResourceName = holoFb.ClipName;
                rig.Driver.Configure(holoFb, fullLayer: true);
                rig.Driver.ApplyNow(float.NaN);
                rig.Driver.ApplyNow(float.PositiveInfinity);
                if (!rig.AllBonesFinite())
                    fails.Add("Procedural GlitchAmount>0 poisoned by NaN/+Inf dt");
                rig.ResetBones();
                rig.Driver.ApplyNow(0.25f);
                if (!rig.AllBonesFinite())
                    fails.Add("Procedural GlitchAmount>0 failed healthy post-NaN recovery");

                metrics["scale_cases"] = scaleCases;
                metrics["disp_05_mm"] = Math.Round(disp05, 4);
                metrics["disp_10_mm"] = Math.Round(disp10, 4);
                metrics["disp_20_clamped_mm"] = Math.Round(disp20, 4);
                metrics["disp_maxval_clamped_mm"] = Math.Round(dispMax, 4);
            }
            finally
            {
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = prevFlag;
                Application.isPlaying = prevPlay;
            }

            return new Dictionary<string, object> { ["passed"] = fails.Count == 0, ["failures"] = fails, ["metrics"] = metrics };
        }

        private static Dictionary<string, object> RunT5_CS_02()
        {
            var fails = new List<string>();
            var metrics = new Dictionary<string, object>();
            bool prevPlay = Application.isPlaying;
            Application.isPlaying = false;

            try
            {
                var rig = CreateMockRig("T5_CS_02_Rig", attachWeapon: true);

                // 2A: Diagnostic reset (gemea_celeste.Fallback with 35 deg yaw -> sucateiro)
                var gemFb = CharacterIdlePersonalityCatalog.Get("gemea_celeste").Fallback;
                var suc = CharacterIdlePersonalityCatalog.Get("sucateiro");
                // Yaw upper legs & arms by 35 deg so ApplyFacing computes non-zero correction
                Quaternion yaw35 = Quaternion.Euler(0f, 35f, 0f);
                foreach (var b in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
                    rig.Bones[b].t.localPosition = yaw35 * rig.Bones[b].basePos;

                rig.Anim.ActiveClipResourceName = gemFb.ClipName;
                rig.Driver.Configure(gemFb, fullLayer: true);
                rig.Driver.ApplyNow(0.1f);
                float preShift = rig.Driver.LastGroundShiftMeters;
                float preFacing = rig.Driver.LastFacingCorrectionDeg;
                if (preShift <= 0.03f || Mathf.Abs(preFacing) <= 10f)
                    fails.Add($"2A precondition failed: preShift={preShift:F4} preFacing={preFacing:F2}");

                rig.ResetBones();
                rig.Anim.ActiveClipResourceName = suc.ClipName;
                rig.Driver.Configure(suc, fullLayer: true);
                if (Mathf.Abs(rig.Driver.LastGroundShiftMeters) > 1e-6f || Mathf.Abs(rig.Driver.LastFacingCorrectionDeg) > 1e-6f)
                    fails.Add($"2A stale diagnostics after Configure(sucateiro): shift={rig.Driver.LastGroundShiftMeters} facing={rig.Driver.LastFacingCorrectionDeg}");
                rig.Driver.ApplyNow(0.25f);
                if (Mathf.Abs(rig.Driver.LastGroundShiftMeters) > 1e-6f || Mathf.Abs(rig.Driver.LastFacingCorrectionDeg) > 1e-6f)
                    fails.Add($"2A stale diagnostics after TickAuthored(sucateiro): shift={rig.Driver.LastGroundShiftMeters} facing={rig.Driver.LastFacingCorrectionDeg}");

                // 2B: Weapon RestoreWeapon() before _weaponId clear + ActiveCarry updates
                var pal = CharacterIdlePersonalityCatalog.Get("paladina_solar");
                var palFb = pal.Fallback;
                var vanFb = CharacterIdlePersonalityCatalog.Get("vanguarda").Fallback;
                var holo = CharacterIdlePersonalityCatalog.Get("holografico");

                rig.ResetBones();
                rig.WeaponTransform.localPosition = rig.WeaponCombatPos;
                rig.WeaponTransform.localRotation = rig.WeaponCombatRot;
                rig.Anim.ActiveClipResourceName = palFb.ClipName;
                rig.Driver.Configure(palFb, fullLayer: true);
                rig.Driver.ApplyNow(0.1f);
                var carry1 = rig.Driver.ActiveCarry;
                if (carry1 != IdleWeaponCarry.BladeSideRest)
                    fails.Add($"2B-1 expected BladeSideRest on paladina_solar.Fallback, got {carry1}");

                rig.ResetBones();
                rig.Anim.ActiveClipResourceName = vanFb.ClipName;
                rig.Driver.Configure(vanFb, fullLayer: true);
                rig.Driver.ApplyNow(0.1f);
                var carry2 = rig.Driver.ActiveCarry;
                if (carry2 != IdleWeaponCarry.BladeGuard)
                    fails.Add($"2B-1 expected BladeGuard after switch to vanguarda.Fallback, got {carry2}");

                // Authored switch: paladina_solar (BladeSideRest) -> holografico (Animated)
                rig.ResetBones();
                rig.Anim.ActiveClipResourceName = pal.ClipName;
                rig.Driver.Configure(pal, fullLayer: true);
                rig.Driver.ApplyNow(0.1f);
                var carryAuth1 = rig.Driver.ActiveCarry;
                if (carryAuth1 != IdleWeaponCarry.BladeSideRest)
                    fails.Add($"2B-3 expected BladeSideRest on paladina_solar, got {carryAuth1}");

                rig.ResetBones();
                rig.Anim.ActiveClipResourceName = holo.ClipName;
                rig.Driver.Configure(holo, fullLayer: true);
                rig.Driver.ApplyNow(0.1f);
                var carryAuth2 = rig.Driver.ActiveCarry;
                if (carryAuth2 != IdleWeaponCarry.Animated)
                    fails.Add($"2B-3 expected Animated on holografico, got {carryAuth2}");

                // Configure(null, true) MUST restore exact original combat calibration & zero Weight/Family/Carry
                rig.Driver.Configure(null, fullLayer: true);
                float rotErr = Quaternion.Angle(rig.WeaponCombatRot, rig.WeaponTransform.localRotation);
                float posErr = Vector3.Distance(rig.WeaponCombatPos, rig.WeaponTransform.localPosition);
                if (rig.Driver.Weight != 0f || rig.Driver.ActiveWeaponFamily != IdleWeaponFamily.None || rig.Driver.ActiveCarry != IdleWeaponCarry.None)
                    fails.Add($"2B-2 Configure(null) left stale state: W={rig.Driver.Weight} fam={rig.Driver.ActiveWeaponFamily} carry={rig.Driver.ActiveCarry}");
                if (rotErr > 1e-4f || posErr > 1e-6f)
                    fails.Add($"2B-2 Configure(null) failed to restore exact original combat calibration: rotErr={rotErr:F5}deg posErr={posErr:F6}m");

                // 2C: _wroteLast reset so immediate ApplyNow(0f) applies new procedural personality
                var princess = CharacterIdlePersonalityCatalog.Get("hero_princess_anu");
                rig.ResetBones();
                rig.Anim.ActiveClipResourceName = princess.ClipName;
                rig.Driver.Configure(princess, fullLayer: true);
                rig.Driver.ApplyNow(0.05f);
                float hipsBeforeY = rig.Bones[HumanBodyBones.Hips].t.localPosition.y;

                rig.Anim.ActiveClipResourceName = gemFb.ClipName;
                rig.Driver.Configure(gemFb, fullLayer: true);
                rig.Driver.ApplyNow(0f);
                float shiftImmediate = rig.Driver.LastGroundShiftMeters;
                float hipsDeltaY = rig.Bones[HumanBodyBones.Hips].t.localPosition.y - hipsBeforeY;
                if (shiftImmediate <= 0.03f || hipsDeltaY <= 0.03f)
                    fails.Add($"2C _wroteLast skip bug: immediate ApplyNow(0f) gave shift={shiftImmediate:F4}m hipsDeltaY={hipsDeltaY:F4}m");

                metrics["pre_shift_m"] = Math.Round(preShift, 4);
                metrics["pre_facing_deg"] = Math.Round(preFacing, 2);
                metrics["combat_restore_rot_err_deg"] = Math.Round(rotErr, 6);
                metrics["combat_restore_pos_err_m"] = Math.Round(posErr, 7);
                metrics["immediate_apply0_shift_m"] = Math.Round(shiftImmediate, 4);
            }
            finally
            {
                Application.isPlaying = prevPlay;
            }

            return new Dictionary<string, object> { ["passed"] = fails.Count == 0, ["failures"] = fails, ["metrics"] = metrics };
        }

        private static Dictionary<string, object> RunT5_CS_03()
        {
            var fails = new List<string>();
            var forbidden = new Regex(
                @"\b(espada|espadas|foice|foices|escudo|escudos|lâmina|lâminas|lança|lanças|cajado|cajados|rifle|rifles|orbe|haste\s+atravessada|empunha|empunhadura|montante|katana|leque|leques|bainha|bainhas|tridente|machado|adaga|arma|armas|levita|levitando|levitação|flutua|flutuando|flutuação|paira|pairando|suspenso|suspensa|no\s+ar)\b",
                RegexOptions.IgnoreCase);

            var primarySet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fallbackSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int checkedCount = 0;

            foreach (var id in Target21Ids)
            {
                if (!CharacterIdlePersonalityCatalog.All.TryGetValue(id, out var p))
                {
                    fails.Add($"{id}: missing in catalog");
                    continue;
                }
                checkedCount += 2;
                if (string.IsNullOrWhiteSpace(p.Mood)) fails.Add($"{id}: empty primary Mood");
                else
                {
                    if (!primarySet.Add(p.Mood.Trim())) fails.Add($"{id}: duplicate primary Mood");
                    var mp = forbidden.Match(p.Mood);
                    if (mp.Success) fails.Add($"{id}: primary Mood mentions '{mp.Value}': {p.Mood}");
                }

                if (p.Fallback == null || string.IsNullOrWhiteSpace(p.Fallback.Mood))
                    fails.Add($"{id}: missing or empty Fallback.Mood");
                else
                {
                    if (!fallbackSet.Add(p.Fallback.Mood.Trim())) fails.Add($"{id}: duplicate Fallback.Mood");
                    var mf = forbidden.Match(p.Fallback.Mood);
                    if (mf.Success) fails.Add($"{id}.Fallback: Mood mentions '{mf.Value}': {p.Fallback.Mood}");
                }
            }

            return new Dictionary<string, object>
            {
                ["passed"] = fails.Count == 0 && checkedCount == 42 && primarySet.Count == 21 && fallbackSet.Count == 21,
                ["failures"] = fails,
                ["metrics"] = new Dictionary<string, object>
                {
                    ["moods_checked"] = checkedCount,
                    ["distinct_primary"] = primarySet.Count,
                    ["distinct_fallback"] = fallbackSet.Count,
                },
            };
        }

        private static Dictionary<string, object> RunT5_CS_04()
        {
            var fails = new List<string>();
            var metrics = new Dictionary<string, object>();
            bool prevFlag = CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests;
            bool prevPlay = Application.isPlaying;
            bool prevShowWeapons = Hero3DInspectionStage.ShowWeaponsOnStage;

            var targetSet = new HashSet<string>(Target21Ids, StringComparer.OrdinalIgnoreCase);
            var nonTargetAuthoredCheck = new HashSet<string>(ArmedLegendary10, StringComparer.OrdinalIgnoreCase)
            {
                "hero_prince_anu", "cibermonge"
            };
            var all34 = CharacterIdlePersonalityCatalog.All.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

            try
            {
                // 4A: Shared Driver >= 360 rapid transitions
                var rig = CreateMockRig("T5_CS_04_SharedDriver");
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = true;
                var seq = new List<string>();
                seq.AddRange(Target21Ids);
                seq.AddRange(Target21Ids.Reverse());
                foreach (var polluter in new[] { "cibermonge", "hero_prince_anu", "paladina_solar", "corsario_estelar" })
                {
                    foreach (var t in Target21Ids) { seq.Add(polluter); seq.Add(t); }
                }
                foreach (var t in Target21Ids) { seq.Add("gemea_celeste"); seq.Add(t); }
                foreach (var t in Target21Ids) { seq.Add("hero_princess_anu"); seq.Add(t); }
                var rng = new System.Random(20261210);
                for (int i = 0; i < 100; i++) seq.Add(all34[rng.Next(all34.Count)]);

                float worstTargetHipMm = 0f, worstTargetRotDeg = 0f;
                var nonTargetMaxHip = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
                var nonTargetMaxHead = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

                foreach (var pid in seq)
                {
                    var p = CharacterIdlePersonalityCatalog.All[pid];
                    Application.isPlaying = true;
                    rig.ResetBones();
                    rig.Anim.ActiveClipResourceName = p.ClipName;
                    rig.Driver.Configure(p, fullLayer: true);

                    float localMaxHip = 0f, localMaxRot = 0f;
                    for (int step = 0; step < 3; step++)
                    {
                        rig.ResetBones();
                        Time.frameCount++;
                        rig.Driver.ApplyNow(0.25f);
                        float hMm = (rig.Bones[HumanBodyBones.Hips].t.localPosition - rig.Bones[HumanBodyBones.Hips].basePos).magnitude * 1000f;
                        float cDeg = Quaternion.Angle(Quaternion.identity, rig.Bones[HumanBodyBones.Chest].t.localRotation);
                        float hdDeg = Quaternion.Angle(Quaternion.identity, rig.Bones[HumanBodyBones.Head].t.localRotation);
                        localMaxHip = Mathf.Max(localMaxHip, hMm);
                        localMaxRot = Mathf.Max(localMaxRot, Mathf.Max(cDeg, hdDeg));
                    }

                    if (targetSet.Contains(pid))
                    {
                        worstTargetHipMm = Mathf.Max(worstTargetHipMm, localMaxHip);
                        worstTargetRotDeg = Mathf.Max(worstTargetRotDeg, localMaxRot);
                        if (localMaxHip > 1e-5f || localMaxRot > 1e-5f)
                            fails.Add($"SharedDriver target {pid}: non-zero overlay hip={localMaxHip:F6}mm rot={localMaxRot:F6}deg");
                        if (Mathf.Abs(rig.Driver.LastGroundShiftMeters) > 1e-6f || Mathf.Abs(rig.Driver.LastFacingCorrectionDeg) > 1e-6f)
                            fails.Add($"SharedDriver target {pid}: stale diagnostics shift={rig.Driver.LastGroundShiftMeters} facing={rig.Driver.LastFacingCorrectionDeg}");
                    }
                    else if (nonTargetAuthoredCheck.Contains(pid))
                    {
                        if (!nonTargetMaxHip.TryGetValue(pid, out float prevH) || localMaxHip > prevH) nonTargetMaxHip[pid] = localMaxHip;
                        if (!nonTargetMaxHead.TryGetValue(pid, out float prevR) || localMaxRot > prevR) nonTargetMaxHead[pid] = localMaxRot;
                    }
                }

                // Verify living motion preserved on hero_prince_anu, cibermonge, and all 10 Legendaries (longer multi-step probe)
                foreach (var ntid in nonTargetAuthoredCheck)
                {
                    var p = CharacterIdlePersonalityCatalog.All[ntid];
                    Application.isPlaying = false;
                    rig.ResetBones();
                    rig.Anim.ActiveClipResourceName = p.ClipName;
                    rig.Driver.Configure(p, fullLayer: true);
                    float maxH = 0f, maxR = 0f;
                    for (int s = 0; s < 16; s++)
                    {
                        rig.ResetBones();
                        Time.frameCount++;
                        rig.Driver.ApplyNow(0.25f);
                        maxH = Mathf.Max(maxH, (rig.Bones[HumanBodyBones.Hips].t.localPosition - rig.Bones[HumanBodyBones.Hips].basePos).magnitude * 1000f);
                        maxR = Mathf.Max(maxR, Quaternion.Angle(Quaternion.identity, rig.Bones[HumanBodyBones.Head].t.localRotation));
                    }
                    if (maxH < 3.0f || maxR < 2.0f)
                        fails.Add($"Non-target {ntid}: lost living motion (hip={maxH:F2}mm, head={maxR:F2}deg)");
                    if (ntid == "gemea_celeste" && maxH < 40.0f)
                        fails.Add($"gemea_celeste lost levitation living motion (hip={maxH:F2}mm < 40mm)");
                }

                // 4B: Persistent Hero3DInspectionStage >= 260 transitions with hostile OrbitCamera & RefreshEquippedLoadout
                Application.isPlaying = true;
                var stageGo = new GameObject("T5_CS_04_StageHost");
                var stage = stageGo.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();
                stage.SetStageVisible(true);

                var yawField = typeof(Hero3DInspectionStage).GetField("_yawDegrees", BindingFlags.Instance | BindingFlags.NonPublic);
                var pitchField = typeof(Hero3DInspectionStage).GetField("_orbitPitchDegrees", BindingFlags.Instance | BindingFlags.NonPublic);
                var rootField = typeof(Hero3DInspectionStage).GetField("_stageRoot", BindingFlags.Instance | BindingFlags.NonPublic);

                var stageSeq = new List<string>();
                stageSeq.AddRange(all34);
                stageSeq.AddRange(all34.AsEnumerable().Reverse());
                var srng = new System.Random(20261211);
                for (int i = 0; i < 200; i++) stageSeq.Add(all34[srng.Next(all34.Count)]);

                var armedUnit = new CombatUnitState
                {
                    UnitId = "t5_armed_unit",
                    Name = "ArmedTorture",
                    EquippedWeaponId = "wpn_leg_paladina_solar",
                    EquippedShieldOrOffhandId = "shd_t4_escudo_solar",
                };

                int weaponLeaks = 0, orbitLeaks = 0, ghostLeaks = 0;
                string prevPid = "hero_prince_anu";
                GameObject prevHero = stage.HeroInstance;

                foreach (var pid in stageSeq)
                {
                    var prof = CharacterActionProfileCatalog.GetProfile(pid);
                    string mpath = prof != null ? prof.ModelResourcePath : "Models/Characters/Hero_Male_Base";
                    // Hostile orbit + armed loadout refresh on current profile BEFORE switching
                    stage.OrbitCamera(137f, 20f);
                    stage.RefreshEquippedLoadout(armedUnit);

                    bool changed = !string.Equals(prevPid, pid, StringComparison.OrdinalIgnoreCase);
                    stage.SpawnOrRefreshHeroModelForProfile(mpath, pid, armedUnit);
                    stage.RefreshEquippedLoadout(armedUnit);

                    if (Hero3DInspectionStage.ShowWeaponsOnStage)
                        fails.Add("Hero3DInspectionStage.ShowWeaponsOnStage became true");

                    if (stage.WeaponController != null && (stage.WeaponController.RightHandWeapon != null || stage.WeaponController.LeftHandWeaponOrShield != null))
                        weaponLeaks++;

                    if (changed)
                    {
                        float curYaw = (float)yawField.GetValue(stage);
                        float curPitch = (float)pitchField.GetValue(stage);
                        if (Mathf.Abs(curYaw - Hero3DInspectionStage.DefaultYawDegrees) > 1e-3f || Mathf.Abs(curPitch) > 1e-3f)
                            orbitLeaks++;
                    }

                    // Verify previous HeroInstance was deactivated & unparented AND stage root has <= 1 hero child (zero ghost leaks!)
                    if (prevHero != null && !ReferenceEquals(prevHero, stage.HeroInstance))
                    {
                        if (prevHero.activeSelf || prevHero.transform.parent != null)
                            ghostLeaks++;
                    }
                    if (stage.HeroInstance == null || !stage.HeroInstance.activeSelf)
                        ghostLeaks++;
                    var sroot = (GameObject)rootField.GetValue(stage);
                    int heroChildren = 0;
                    if (sroot != null)
                    {
                        for (int ci = 0; ci < sroot.transform.childCount; ci++)
                        {
                            string cn = sroot.transform.GetChild(ci).name;
                            if (cn == "StageHero3D" || cn == "StageHeroFallback") heroChildren++;
                        }
                    }
                    if (heroChildren > 1) ghostLeaks++;

                    prevPid = pid;
                    prevHero = stage.HeroInstance;
                }

                if (weaponLeaks > 0) fails.Add($"Persistent Stage weapon leaks: {weaponLeaks}");
                if (orbitLeaks > 0) fails.Add($"Persistent Stage orbit leaks on profile switch: {orbitLeaks}");
                if (ghostLeaks > 0) fails.Add($"Persistent Stage ghost StageHero3D leaks: {ghostLeaks}");

                metrics["driver_transitions"] = seq.Count;
                metrics["stage_transitions"] = stageSeq.Count;
                metrics["worst_target_hip_mm"] = Math.Round(worstTargetHipMm, 6);
                metrics["worst_target_rot_deg"] = Math.Round(worstTargetRotDeg, 6);
                metrics["stage_weapon_leaks"] = weaponLeaks;
                metrics["stage_orbit_leaks"] = orbitLeaks;
                metrics["stage_ghost_leaks"] = ghostLeaks;
            }
            finally
            {
                CharacterIdlePersonalityDriver.ForceLivingMotionInEditModeForTests = prevFlag;
                Application.isPlaying = prevPlay;
                Hero3DInspectionStage.ShowWeaponsOnStage = prevShowWeapons;
            }

            return new Dictionary<string, object> { ["passed"] = fails.Count == 0, ["failures"] = fails, ["metrics"] = metrics };
        }

        private static IEnumerable<object[]> ResolveTestCaseSource(Type t, object inst, string sourceName)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            object raw = null;
            var f = t.GetField(sourceName, flags);
            if (f != null) raw = f.GetValue(f.IsStatic ? null : inst);
            else
            {
                var p = t.GetProperty(sourceName, flags);
                if (p != null)
                {
                    var gm = p.GetGetMethod(nonPublic: true);
                    raw = p.GetValue(gm != null && gm.IsStatic ? null : inst);
                }
                else
                {
                    var m = t.GetMethod(sourceName, flags, null, Type.EmptyTypes, null);
                    if (m != null) raw = m.Invoke(m.IsStatic ? null : inst, null);
                }
            }
            if (raw is IEnumerable seq && !(raw is string))
            {
                foreach (var item in seq)
                {
                    if (item is object[] arr) yield return arr;
                    else yield return new[] { item };
                }
            }
        }

        private static Dictionary<string, object> RunT5_CS_05()
        {
            var fails = new List<string>();
            var perSuiteCounts = new Dictionary<string, int>();
            var executedNames = new List<string>();
            var skippedUnity = new List<string>();

            var testTypes = new[]
            {
                typeof(CharacterIdlePersonalityTests),
                typeof(HeroAuthoredBatchTests),
                typeof(HeroAuthoredPoseTests),
                typeof(InteractableVisualGuardTests),
                typeof(Weapons3DAndSixTierEquipmentTests),
            };

            foreach (var tt in testTypes)
            {
                string suiteName = tt.Name;
                perSuiteCounts[suiteName] = 0;
                var inst = Activator.CreateInstance(tt);
                var setup = tt.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .FirstOrDefault(m => m.GetCustomAttribute<SetUpAttribute>() != null);
                var teardown = tt.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .FirstOrDefault(m => m.GetCustomAttribute<TearDownAttribute>() != null);

                foreach (var mi in tt.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    bool hasTest = mi.GetCustomAttribute<TestAttribute>() != null;
                    var testCases = mi.GetCustomAttributes<TestCaseAttribute>().ToList();
                    var testSources = mi.GetCustomAttributes<TestCaseSourceAttribute>().ToList();
                    if (!hasTest && testCases.Count == 0 && testSources.Count == 0) continue;

                    string fq = $"{suiteName}.{mi.Name}";
                    if (UnityEditorOnlyTests.Contains(fq))
                    {
                        skippedUnity.Add(fq);
                        continue;
                    }

                    var invocations = new List<object[]>();
                    if (testCases.Count > 0)
                    {
                        foreach (var tc in testCases) invocations.Add(tc.Arguments);
                    }
                    else if (testSources.Count > 0)
                    {
                        foreach (var ts in testSources)
                            invocations.AddRange(ResolveTestCaseSource(tt, inst, ts.SourceName));
                    }
                    else
                    {
                        invocations.Add(Array.Empty<object>());
                    }

                    foreach (var invArgs in invocations)
                    {
                        string label = invArgs.Length > 0 ? $"{fq}({string.Join(",", invArgs)})" : fq;
                        try
                        {
                            setup?.Invoke(inst, null);
                            mi.Invoke(inst, invArgs);
                            perSuiteCounts[suiteName]++;
                            executedNames.Add(label);
                        }
                        catch (Exception ex)
                        {
                            var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                            fails.Add($"{label} FAILED: {inner.GetType().Name}: {inner.Message}");
                        }
                        finally
                        {
                            try { teardown?.Invoke(inst, null); } catch { }
                        }
                    }
                }
            }

            // Explicitly verify ALL 5 new pure tests executed AND the 2 Unity-rig Driver tests exist with [Test]
            string[] requiredNewPure =
            {
                "CharacterIdlePersonalityTests.Target21UnarmedClasses_HaveZeroLivingMotionScale_AndNonTargetsPreserveDefault",
                "CharacterIdlePersonalityTests.Target21UnarmedClasses_AreGrounded_OnPrimaryAndFallback",
                "CharacterIdlePersonalityTests.Target21UnarmedClasses_HaveWeaponFreeGrip_AndOrthonormalHandTargets",
                "CharacterIdlePersonalityTests.Target21UnarmedClasses_PrimaryAndFallbackMoods_AreDistinctAndWeaponLevitationFree",
                "CharacterIdlePersonalityTests.Catalog_LookupBoundaries_HandleNullEmptyUnknownCaseAndTrim",
            };
            foreach (var req in requiredNewPure)
                if (!executedNames.Contains(req)) fails.Add($"Required new pure EditMode test did not execute: {req}");

            string[] requiredNewRig =
            {
                "Driver_NonFiniteOrNegativeLivingMotionScale_AndDt_NeverPoisonRig",
                "Driver_ConfigureReuse_ResetsDiagnosticsWeaponAndWroteLast",
            };
            foreach (var rname in requiredNewRig)
            {
                var mi = typeof(CharacterIdlePersonalityTests).GetMethod(rname);
                if (mi == null || mi.GetCustomAttribute<TestAttribute>() == null)
                    fails.Add($"Missing [Test] method on CharacterIdlePersonalityTests: {rname}");
            }

            if (perSuiteCounts["CharacterIdlePersonalityTests"] < 10)
                fails.Add($"Expected >= 10 pure tests in CharacterIdlePersonalityTests, ran {perSuiteCounts["CharacterIdlePersonalityTests"]}");
            if (perSuiteCounts["HeroAuthoredBatchTests"] < 34)
                fails.Add($"Expected >= 34 pure cases in HeroAuthoredBatchTests, ran {perSuiteCounts["HeroAuthoredBatchTests"]}");
            if (perSuiteCounts["HeroAuthoredPoseTests"] < 2)
                fails.Add($"Expected >= 2 pure tests in HeroAuthoredPoseTests, ran {perSuiteCounts["HeroAuthoredPoseTests"]}");
            if (perSuiteCounts["InteractableVisualGuardTests"] < 10)
                fails.Add($"Expected >= 10 pure tests in InteractableVisualGuardTests, ran {perSuiteCounts["InteractableVisualGuardTests"]}");
            if (perSuiteCounts["Weapons3DAndSixTierEquipmentTests"] < 1)
                fails.Add($"Expected >= 1 pure test in Weapons3DAndSixTierEquipmentTests, ran {perSuiteCounts["Weapons3DAndSixTierEquipmentTests"]}");

            // Export compiled 7-vector HandTargets for all 21 target classes so Python checks exact JSON & Blender F1 parity!
            var catalogHands = new Dictionary<string, object>();
            foreach (var id in Target21Ids)
            {
                if (!CharacterIdlePersonalityCatalog.All.TryGetValue(id, out var p)) continue;
                catalogHands[id] = new Dictionary<string, object>
                {
                    ["r_hand_pos"] = new[] { p.AuthoredRHandPos.x, p.AuthoredRHandPos.y, p.AuthoredRHandPos.z },
                    ["r_hand_up"] = new[] { p.AuthoredRHandUp.x, p.AuthoredRHandUp.y, p.AuthoredRHandUp.z },
                    ["r_hand_fwd"] = new[] { p.AuthoredRHandFwd.x, p.AuthoredRHandFwd.y, p.AuthoredRHandFwd.z },
                    ["blade_dir"] = new[] { p.AuthoredBladeDir.x, p.AuthoredBladeDir.y, p.AuthoredBladeDir.z },
                    ["l_hand_pos"] = new[] { p.AuthoredLHandPos.x, p.AuthoredLHandPos.y, p.AuthoredLHandPos.z },
                    ["l_hand_up"] = new[] { p.AuthoredLHandUp.x, p.AuthoredLHandUp.y, p.AuthoredLHandUp.z },
                    ["l_hand_fwd"] = new[] { p.AuthoredLHandFwd.x, p.AuthoredLHandFwd.y, p.AuthoredLHandFwd.z },
                };
            }

            return new Dictionary<string, object>
            {
                ["passed"] = fails.Count == 0,
                ["failures"] = fails,
                ["metrics"] = new Dictionary<string, object>
                {
                    ["total_reflected_cases"] = executedNames.Count,
                    ["per_suite_counts"] = perSuiteCounts,
                    ["unity_editor_only_skipped"] = skippedUnity.Count,
                },
                ["catalog_hands"] = catalogHands,
            };
        }

        private static Dictionary<string, object> RunT5_CS_06()
        {
            var fails = new List<string>();
            var metrics = new Dictionary<string, object>();

            // Lookup boundary checks
            if (CharacterIdlePersonalityCatalog.ResolveId(null) != null) fails.Add("ResolveId(null) != null");
            if (CharacterIdlePersonalityCatalog.ResolveId("") != null) fails.Add("ResolveId('') != null");
            if (CharacterIdlePersonalityCatalog.Get(null) != null) fails.Add("Get(null) != null");
            if (CharacterIdlePersonalityCatalog.Get("") != null) fails.Add("Get('') != null");
            if (CharacterIdlePersonalityCatalog.Get("   ") != null) fails.Add("Get('   ') != null");
            if (CharacterIdlePersonalityCatalog.Get("unknown_t5_id") != null) fails.Add("Get('unknown_t5_id') != null");
            if (!ReferenceEquals(CharacterIdlePersonalityCatalog.Get("SUCATEIRO"), CharacterIdlePersonalityCatalog.Get("sucateiro")))
                fails.Add("Case-insensitive lookup failed for SUCATEIRO");
            if (!ReferenceEquals(CharacterIdlePersonalityCatalog.Get("  KAEL  "), CharacterIdlePersonalityCatalog.Get("hero_prince_anu")))
                fails.Add("Trimmed alias lookup failed for '  KAEL  '");
            if (!ReferenceEquals(CharacterIdlePersonalityCatalog.Get("party_valerius"), CharacterIdlePersonalityCatalog.Get("grao_arquiteto_lamina")))
                fails.Add("Alias lookup failed for party_valerius");

            // CloneShallow() field completeness (including LivingMotionScale on both 0f and 1f entries)
            int fieldsVerified = 0;
            foreach (var sampleId in new[] { "sucateiro", "hero_prince_anu", "gemea_celeste" })
            {
                var orig = CharacterIdlePersonalityCatalog.All[sampleId];
                var clone = ClonePersonality(orig);
                if (ReferenceEquals(orig, clone)) fails.Add($"CloneShallow({sampleId}) returned same reference");
                foreach (var fi in typeof(IdlePersonality).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    object v1 = fi.GetValue(orig);
                    object v2 = fi.GetValue(clone);
                    if (!Equals(v1, v2))
                        fails.Add($"CloneShallow({sampleId}) mismatch on field {fi.Name}: {v1} vs {v2}");
                    fieldsVerified++;
                }
            }

            // AuthoredIdsWithWeapon() == exact 11 (10 Legendaries + cibermonge, 0 target21)
            var withWpn = HeroAuthoredBatchTests.AuthoredIdsWithWeapon().ToList();
            var expected11 = new HashSet<string>(ArmedLegendary10, StringComparer.OrdinalIgnoreCase) { "cibermonge" };
            if (withWpn.Count != 11 || !expected11.SetEquals(withWpn))
                fails.Add($"AuthoredIdsWithWeapon() mismatch: count={withWpn.Count}, ids=[{string.Join(",", withWpn)}]");

            metrics["clone_fields_verified"] = fieldsVerified;
            metrics["authored_ids_with_weapon_count"] = withWpn.Count;
            return new Dictionary<string, object> { ["passed"] = fails.Count == 0, ["failures"] = fails, ["metrics"] = metrics };
        }

        public static int Main(string[] args)
        {
            string repoRoot = "", jsonOut = "";
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--repo" && i + 1 < args.Length) repoRoot = args[++i];
                else if (args[i] == "--json-out" && i + 1 < args.Length) jsonOut = args[++i];
            }
            string assetsDir = Path.Combine(repoRoot, "Game", "Assets");
            Application.dataPath = assetsDir;
            Resources.AssetsRoot = assetsDir;
            HeroAnimationController.HeroAnimDir = Path.Combine(assetsDir, "Resources", "Animations", "Hero");

            Dictionary<string, object> SafeRun(Func<Dictionary<string, object>> fn)
            {
                try { return fn(); }
                catch (Exception ex)
                {
                    return new Dictionary<string, object>
                    {
                        ["passed"] = false,
                        ["failures"] = new List<string> { $"{ex.GetType().Name}: {ex.Message}" },
                        ["metrics"] = new Dictionary<string, object>(),
                    };
                }
            }

            var report = new Dictionary<string, object>
            {
                ["T5_CS_01"] = SafeRun(RunT5_CS_01),
                ["T5_CS_02"] = SafeRun(RunT5_CS_02),
                ["T5_CS_03"] = SafeRun(RunT5_CS_03),
                ["T5_CS_04"] = SafeRun(RunT5_CS_04),
                ["T5_CS_05"] = SafeRun(RunT5_CS_05),
                ["T5_CS_06"] = SafeRun(RunT5_CS_06),
            };
            File.WriteAllText(jsonOut, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
    }
}
'''


def _run_dotnet_tier5(repo_root: str, tmp_dir: str) -> Dict[str, Any]:
    harness_src_dir = os.path.join(SUITE_ROOT, "dotnet_harness")
    dotnet_bin = DOTNET_BIN if os.path.isfile(DOTNET_BIN) else (shutil.which("dotnet") or "dotnet")
    dn_dir = os.path.join(tmp_dir, "t5_dotnet")
    core_dir = os.path.join(dn_dir, "core")
    harness_dir = os.path.join(dn_dir, "harness")
    os.makedirs(core_dir, exist_ok=True)
    os.makedirs(harness_dir, exist_ok=True)

    inspector_cs = os.path.join(harness_dir, "Tier5Inspector.cs")
    with open(inspector_cs, "w", encoding="utf-8") as wf:
        wf.write(TIER5_INSPECTOR_CS)

    core_glob = _xml_escape(os.path.join(repo_root, "Game", "Assets", "Scripts", "Core", "**", "*.cs"))
    core_csproj = os.path.join(core_dir, "PlanetDiscover.Core.csproj")
    with open(core_csproj, "w", encoding="utf-8") as wf:
        wf.write(
            f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <Nullable>disable</Nullable>
    <NoWarn>CS0168;CS0169;CS0219;CS0414;CS0649;CS8632</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="{core_glob}" />
  </ItemGroup>
</Project>
"""
        )

    include_lines = []
    for rel in REAL_PRESENTATION_FILES + REAL_TEST_FILES:
        include_lines.append(f'    <Compile Include="{_xml_escape(os.path.join(repo_root, rel))}" />')
    for stub in ("UnityStubs.cs", "NUnitStubs.cs", "PresentationStubs.cs"):
        include_lines.append(f'    <Compile Include="{_xml_escape(os.path.join(harness_src_dir, stub))}" />')
    include_lines.append(f'    <Compile Include="{_xml_escape(inspector_cs)}" />')

    harness_csproj = os.path.join(harness_dir, "Tier5Harness.csproj")
    with open(harness_csproj, "w", encoding="utf-8") as wf:
        wf.write(
            f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <Nullable>disable</Nullable>
    <DefineConstants>UNITY_EDITOR</DefineConstants>
    <NoWarn>CS0108;CS0114;CS0168;CS0169;CS0219;CS0414;CS0649;CS8632</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="{_xml_escape(core_csproj)}" />
  </ItemGroup>
  <ItemGroup>
{chr(10).join(include_lines)}
  </ItemGroup>
</Project>
"""
        )

    env = sanitized_system_env()
    env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
    env["DOTNET_NOLOGO"] = "1"
    env["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1"

    b_rc, b_out, b_err, b_to = _run_cmd_safe(
        [dotnet_bin, "build", harness_csproj, "-c", "Release", "--nologo", "-v", "minimal"],
        env=env,
        timeout=180,
    )
    if b_to is not None:
        return {"ok": False, "error": f"dotnet build {b_to}:\n{(b_out + b_err)[-2000:]}"}
    if b_rc != 0:
        return {"ok": False, "error": f"dotnet build failed (rc={b_rc}):\n{(b_out + b_err)[-3000:]}"}

    dll_path = os.path.join(harness_dir, "bin", "Release", "net8.0", "Tier5Harness.dll")
    out_json = os.path.join(dn_dir, "t5_csharp.json")
    r_rc, r_out, r_err, r_to = _run_cmd_safe(
        [dotnet_bin, dll_path, "--repo", repo_root, "--json-out", out_json],
        env=env,
        timeout=120,
    )
    if r_to is not None:
        return {"ok": False, "error": f"Tier5Harness.dll {r_to}:\n{(r_out + r_err)[-2000:]}"}
    if r_rc != 0 or not os.path.isfile(out_json):
        return {"ok": False, "error": f"Tier5Harness.dll failed (rc={r_rc}):\n{(r_out + r_err)[-3000:]}"}

    with open(out_json, "r", encoding="utf-8") as rf:
        return {"ok": True, "data": json.load(rf)}


# ===========================================================================
# PART B — Shared Headless Blender Extraction & Pipeline Unit Worker
# ===========================================================================

BLENDER_T5_EXTRACT_SCRIPT = r'''
import json
import math
import os
import shutil
import sys
import time
import tracemalloc

sys.dont_write_bytecode = True
os.environ["PYTHONDONTWRITEBYTECODE"] = "1"

import bmesh
import bpy
from mathutils import Vector
import numpy as np

argv = sys.argv
args = argv[argv.index("--") + 1 :]
cfg_path = out_path = ""
for i in range(0, len(args), 2):
    if args[i] == "--config":
        cfg_path = args[i + 1]
    elif args[i] == "--out":
        out_path = args[i + 1]

with open(cfg_path, "r", encoding="utf-8") as rf:
    cfg = json.load(rf)

repo_root = cfg["repo_root"]
tmp_dir = cfg["tmp_dir"]
scripts_dir = os.path.join(repo_root, "BlenderSource", "Scripts")
if scripts_dir not in sys.path:
    sys.path.insert(0, scripts_dir)


def bl_to_unity_vec(v):
    return [-float(v.x), float(v.z), -float(v.y)]


def normalize3(v):
    n = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])
    return [v[0] / n, v[1] / n, v[2] / n] if n > 1e-12 else [0.0, 0.0, 0.0]


TRAJ_JOINTS = [
    "mixamorig:Hips", "mixamorig:Spine2", "mixamorig:Head",
    "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
    "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
]

deform_summary = {}
f1_hands = {}
trajectories_204 = {}


def extract_class(job):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cid = job["class_id"]
    is_target = bool(job["is_target"])

    bpy.ops.import_scene.fbx(filepath=job["model_fbx"], anim_offset=0.0)
    m_arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    m_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not m_arms or not m_meshes:
        return {"error": f"{cid}: missing armature or mesh"}
    m_arm = m_arms[0]
    m_mesh = max(m_meshes, key=lambda o: len(o.data.vertices))

    bpy.ops.import_scene.fbx(filepath=job["idle_fbx"], anim_offset=0.0)
    a_arms = [o for o in bpy.data.objects if o.type == "ARMATURE" and o != m_arm]
    if not a_arms or not a_arms[0].animation_data or not a_arms[0].animation_data.action:
        return {"error": f"{cid}: missing idle action"}
    act = a_arms[0].animation_data.action
    for o in list(bpy.data.objects):
        if o not in (m_arm, m_mesh):
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.context.view_layer.update()
    mw_arm = m_arm.matrix_world.copy()
    mw_arm_3 = mw_arm.to_3x3()
    mw_mesh = np.array(m_mesh.matrix_world, dtype=np.float64)

    mesh_data = m_mesh.data
    n_verts = len(mesh_data.vertices)
    raw_co = np.empty(n_verts * 3, dtype=np.float64)
    mesh_data.vertices.foreach_get("co", raw_co)
    rest_co = raw_co.reshape((n_verts, 3)) @ mw_mesh[:3, :3].T + mw_mesh[:3, 3]

    bm = bmesh.new()
    bm.from_mesh(mesh_data)
    bm.edges.ensure_lookup_table()
    edge_pairs = np.array([(e.verts[0].index, e.verts[1].index) for e in bm.edges], dtype=np.int32)
    bm.free()

    rest_edge_lens = np.linalg.norm(rest_co[edge_pairs[:, 1]] - rest_co[edge_pairs[:, 0]], axis=1)
    valid_edge_mask = rest_edge_lens > 1e-4
    ep0 = edge_pairs[valid_edge_mask, 0]
    ep1 = edge_pairs[valid_edge_mask, 1]
    inv_rest_lens = 1.0 / rest_edge_lens[valid_edge_mask]

    vg_names = {vg.index: vg.name for vg in m_mesh.vertex_groups}
    arm_only_groups = {
        i for i, n in vg_names.items()
        if any(k in n for k in ("LeftArm", "RightArm", "ForeArm", "Hand"))
    }
    lfoot_groups = {i for i, n in vg_names.items() if any(k in n for k in ("LeftFoot", "LeftToe"))}
    rfoot_groups = {i for i, n in vg_names.items() if any(k in n for k in ("RightFoot", "RightToe"))}

    arm_vert_mask = np.zeros(n_verts, dtype=bool)
    lfoot_mask = np.zeros(n_verts, dtype=bool)
    rfoot_mask = np.zeros(n_verts, dtype=bool)
    for i, v in enumerate(mesh_data.vertices):
        w_arm = w_lf = w_rf = 0.0
        for g in v.groups:
            gid = g.group
            if gid in arm_only_groups:
                w_arm += g.weight
            if gid in lfoot_groups:
                w_lf += g.weight
            if gid in rfoot_groups:
                w_rf += g.weight
        if w_arm >= 0.50:
            arm_vert_mask[i] = True
        if w_lf >= 0.40:
            lfoot_mask[i] = True
        if w_rf >= 0.40:
            rfoot_mask[i] = True

    m_arm.animation_data_create()
    m_arm.animation_data.action = act
    depsgraph = bpy.context.evaluated_depsgraph_get()

    traj = np.zeros((204, 27), dtype=np.float64)
    worst_stretch = 0.0
    worst_stretch_f = 1
    worst_gt_4_0 = 0
    worst_lt_0_4 = 0
    worst_lt_0_4_f = 1
    worst_clip = 0
    worst_clip_f = 1
    min_foot_z_mm = 999.0
    max_foot_z_mm = -999.0
    worst_sole_slp_mm = 0.0
    worst_sole_slp_f = 1

    v_f1 = v_f2 = v_f203 = v_f204 = None
    v_prev2 = v_prev1 = None
    interior_max_accel_mm = 0.0

    def pw_head(bn):
        pb = m_arm.pose.bones.get(bn)
        return (mw_arm @ pb.head) if pb is not None else Vector((0.0, 0.0, 0.0))

    def sole_slope_mm(fpts):
        if fpts.shape[0] < 6:
            return 0.0
        z0 = float(fpts[:, 2].min())
        spts = fpts[fpts[:, 2] <= z0 + 0.035]
        if spts.shape[0] < 6:
            spts = fpts
        y_mid = 0.5 * (float(spts[:, 1].min()) + float(spts[:, 1].max()))
        toe = spts[spts[:, 1] <= y_mid]
        heel = spts[spts[:, 1] > y_mid]
        if toe.shape[0] == 0 or heel.shape[0] == 0:
            return 0.0
        return abs((float(toe[:, 2].min()) - float(heel[:, 2].min())) * 1000.0)

    co_buf = np.empty(n_verts * 3, dtype=np.float64)

    for fi, fr in enumerate(range(1, 205)):
        bpy.context.scene.frame_set(fr)
        bpy.context.view_layer.update()

        # Trajectory 9 joints
        row = []
        for jn in TRAJ_JOINTS:
            jh = pw_head(jn)
            row.extend((float(jh.x), float(jh.y), float(jh.z)))
        traj[fi] = row

        # Exact Frame-1 6-DoF HandTargets
        if fr == 1 and is_target:
            hdata = {}
            for side, key in (("Right", "r"), ("Left", "l")):
                pb = m_arm.pose.bones[f"mixamorig:{side}Hand"]
                M4 = mw_arm @ pb.matrix
                M3 = M4.to_quaternion().to_matrix()
                pos_u = bl_to_unity_vec(M4.translation)
                up_u = normalize3(bl_to_unity_vec(M3 @ Vector((0.0, 1.0, 0.0))))
                fwd_u = normalize3(bl_to_unity_vec(M3 @ Vector((0.0, 0.0, 1.0))))
                hdata[f"{key}_hand_pos"] = pos_u
                hdata[f"{key}_hand_up"] = up_u
                hdata[f"{key}_hand_fwd"] = fwd_u
            f1_hands[cid] = hdata

        if not is_target:
            continue

        # Vectorized deformed mesh evaluation across ALL 204 frames
        eval_obj = m_mesh.evaluated_get(depsgraph)
        eval_mesh = eval_obj.to_mesh()
        emw = np.array(eval_obj.matrix_world, dtype=np.float64)
        eval_mesh.vertices.foreach_get("co", co_buf)
        p_co = co_buf.reshape((n_verts, 3)) @ emw[:3, :3].T + emw[:3, 3]
        eval_obj.to_mesh_clear()

        if fr == 1:
            v_f1 = p_co.copy()
        elif fr == 2:
            v_f2 = p_co.copy()
        elif fr == 203:
            v_f203 = p_co.copy()
        elif fr == 204:
            v_f204 = p_co.copy()

        if v_prev2 is not None and v_prev1 is not None:
            acc = np.linalg.norm(p_co - 2.0 * v_prev1 + v_prev2, axis=1).max() * 1000.0
            if acc > interior_max_accel_mm:
                interior_max_accel_mm = float(acc)
        v_prev2 = v_prev1
        v_prev1 = p_co

        pe_lens = np.linalg.norm(p_co[ep1] - p_co[ep0], axis=1)
        ratios = pe_lens * inv_rest_lens
        f_max_str = float(ratios.max())
        f_gt4 = int(np.sum(ratios > 4.0))
        f_lt04 = int(np.sum(ratios < 0.4))
        if f_max_str > worst_stretch:
            worst_stretch = f_max_str
            worst_stretch_f = fr
        if f_gt4 > worst_gt_4_0:
            worst_gt_4_0 = f_gt4
        if f_lt04 > worst_lt_0_4:
            worst_lt_0_4 = f_lt04
            worst_lt_0_4_f = fr

        # Foot grounding & sole slope
        lf_pts = p_co[lfoot_mask]
        rf_pts = p_co[rfoot_mask]
        fz_l = float(lf_pts[:, 2].min() * 1000.0) if lf_pts.shape[0] else 0.0
        fz_r = float(rf_pts[:, 2].min() * 1000.0) if rf_pts.shape[0] else 0.0
        min_foot_z_mm = min(min_foot_z_mm, fz_l, fz_r)
        max_foot_z_mm = max(max_foot_z_mm, fz_l, fz_r)
        slp = max(sole_slope_mm(lf_pts), sole_slope_mm(rf_pts))
        if slp > worst_sole_slp_mm:
            worst_sole_slp_mm = slp
            worst_sole_slp_f = fr

        # Arm-through-torso clipping
        if arm_vert_mask.any():
            hp_p = pw_head("mixamorig:Hips")
            sp_p = pw_head("mixamorig:Spine")
            sp1_p = pw_head("mixamorig:Spine1")
            sp2_pb = m_arm.pose.bones["mixamorig:Spine2"]
            sp2_p = mw_arm @ sp2_pb.head
            sp2_t = mw_arm @ sp2_pb.tail
            la_p = pw_head("mixamorig:LeftArm")
            ra_p = pw_head("mixamorig:RightArm")
            a_pts = p_co[arm_vert_mask]
            in_z = (a_pts[:, 2] >= hp_p.z + 0.06) & (a_pts[:, 2] <= sp2_t.z - 0.02)
            if in_z.any():
                az = a_pts[in_z]
                s_pts = sorted(
                    [(hp_p.x, hp_p.y, hp_p.z), (sp_p.x, sp_p.y, sp_p.z), (sp1_p.x, sp1_p.y, sp1_p.z),
                     (sp2_p.x, sp2_p.y, sp2_p.z), (sp2_t.x, sp2_t.y, sp2_t.z)],
                    key=lambda pt: pt[2],
                )
                s_zs = np.array([pt[2] for pt in s_pts], dtype=np.float64)
                cx = np.interp(az[:, 2], s_zs, np.array([pt[0] for pt in s_pts], dtype=np.float64))
                cy = np.interp(az[:, 2], s_zs, np.array([pt[1] for pt in s_pts], dtype=np.float64))
                rv = Vector((la_p.x - ra_p.x, la_p.y - ra_p.y, 0.0))
                rv = rv.normalized() if rv.length > 1e-4 else Vector((1.0, 0.0, 0.0))
                fv = Vector((rv.y, -rv.x, 0.0))
                dx = az[:, 0] - cx
                dy = az[:, 1] - cy
                u_r = dx * rv.x + dy * rv.y
                u_f = dx * fv.x + dy * fv.y
                clip_v = int(np.sum(((u_r / 0.110) ** 2 + (u_f / 0.075) ** 2) < 1.0))
                if clip_v > worst_clip:
                    worst_clip = clip_v
                    worst_clip_f = fr

    trajectories_204[cid] = traj
    if is_target:
        v_wrap_mm = float(np.linalg.norm(v_f204 - v_f1, axis=1).max() * 1000.0)
        seam_accel_mm = float(np.linalg.norm(v_f2 - 2.0 * v_f1 + v_f203, axis=1).max() * 1000.0)
        deform_summary[cid] = {
            "max_stretch": round(worst_stretch, 4),
            "max_stretch_frame": worst_stretch_f,
            "edges_gt_4_0x": worst_gt_4_0,
            "edges_lt_0_4x": worst_lt_0_4,
            "edges_lt_0_4x_frame": worst_lt_0_4_f,
            "arm_torso_clip_verts": worst_clip,
            "arm_torso_clip_frame": worst_clip_f,
            "foot_zmin_mm": round(min_foot_z_mm, 3),
            "foot_zmax_mm": round(max_foot_z_mm, 3),
            "sole_slp_max_mm": round(worst_sole_slp_mm, 3),
            "sole_slp_frame": worst_sole_slp_f,
            "v_wrap_mm": round(v_wrap_mm, 6),
            "seam_accel_mm": round(seam_accel_mm, 4),
            "interior_max_accel_mm": round(interior_max_accel_mm, 4),
        }
    return None


extract_errors = []
for job in cfg["jobs"]:
    err = extract_class(job)
    if err:
        extract_errors.append(err["error"])

# Save dense trajectories to numpy archive in tmp_dir
traj_npz = os.path.join(tmp_dir, "trajectories_204.npz")
np.savez_compressed(traj_npz, **trajectories_204)

# ---- T5_PY_08: solve_two_bone_world() boundary & accuracy checks ----
from arcana_pipeline.idle_core import (
    IdleProfile,
    load_idle_modules,
    solve_two_bone_world,
    verify_exported_fbx_binary,
)

ik_fails = []
S_ok = Vector((0.0, 0.0, 1.0))
T_ok = Vector((0.0, -0.1, 0.3))
P_ok = Vector((0.0, -1.0, 0.0))

invalid_ik_cases = [
    ("nan_S", (Vector((float("nan"), 0.0, 1.0)), T_ok, 0.4, 0.4, P_ok, 95.0, 168.0)),
    ("nan_T", (S_ok, Vector((float("nan"), 0.0, 0.3)), 0.4, 0.4, P_ok, 95.0, 168.0)),
    ("inf_T", (S_ok, Vector((float("inf"), 0.0, 0.3)), 0.4, 0.4, P_ok, 95.0, 168.0)),
    ("ninf_T", (S_ok, Vector((float("-inf"), 0.0, 0.3)), 0.4, 0.4, P_ok, 95.0, 168.0)),
    ("nan_pole", (S_ok, T_ok, 0.4, 0.4, Vector((float("nan"), -1.0, 0.0)), 95.0, 168.0)),
    ("inf_pole", (S_ok, T_ok, 0.4, 0.4, Vector((0.0, float("inf"), 0.0)), 95.0, 168.0)),
    ("nan_L1", (S_ok, T_ok, float("nan"), 0.4, P_ok, 95.0, 168.0)),
    ("zero_L1", (S_ok, T_ok, 0.0, 0.4, P_ok, 95.0, 168.0)),
    ("neg_L1", (S_ok, T_ok, -0.4, 0.4, P_ok, 95.0, 168.0)),
    ("zero_L2", (S_ok, T_ok, 0.4, 0.0, P_ok, 95.0, 168.0)),
    ("neg_L2", (S_ok, T_ok, 0.4, -0.4, P_ok, 95.0, 168.0)),
    ("zero_min_ang", (S_ok, T_ok, 0.4, 0.4, P_ok, 0.0, 168.0)),
    ("neg_min_ang", (S_ok, T_ok, 0.4, 0.4, P_ok, -10.0, 168.0)),
    ("ge180_max_ang", (S_ok, T_ok, 0.4, 0.4, P_ok, 95.0, 180.0)),
    ("inverted_bounds", (S_ok, T_ok, 0.4, 0.4, P_ok, 170.0, 90.0)),
    ("nan_min_ang", (S_ok, T_ok, 0.4, 0.4, P_ok, float("nan"), 168.0)),
    # BUG-R2-P5 regressions: subnormal, tiny, huge lengths & float32 T-S overflow
    ("subnormal_L", (S_ok, T_ok, 1e-310, 1e-310, P_ok, 95.0, 168.0)),
    ("tiny_L_1e-5", (S_ok, T_ok, 1e-5, 1e-5, P_ok, 95.0, 168.0)),
    ("huge_L_1e200", (S_ok, T_ok, 1e200, 1e200, P_ok, 95.0, 168.0)),
    ("f32_ovf_ST", (Vector((1e38, 0.0, 0.0)), Vector((-1e38, 0.0, 0.0)), 0.4, 0.4, P_ok, 95.0, 168.0)),
]
for cname, cargs in invalid_ik_cases:
    try:
        res = solve_two_bone_world(*cargs)
        ik_fails.append(f"{cname}: expected ValueError, got {res}")
    except ValueError:
        pass
    except Exception as exc:
        ik_fails.append(f"{cname}: expected ValueError, got {type(exc).__name__}: {exc}")

valid_ik_cases = [
    ("mid_reach", S_ok, Vector((0.0, -0.05, 0.30)), 0.42, 0.40, P_ok, 95.0, 168.0),
    ("over_extended", S_ok, Vector((0.0, 0.0, -2.0)), 0.42, 0.40, P_ok, 95.0, 168.0),
    ("under_extended", S_ok, Vector((0.0, 0.0, 0.99)), 0.42, 0.40, P_ok, 95.0, 168.0),
    ("coincident_ST", S_ok, S_ok.copy(), 0.42, 0.40, P_ok, 95.0, 168.0),
    ("zero_pole", S_ok, Vector((0.0, -0.05, 0.30)), 0.42, 0.40, Vector((0.0, 0.0, 0.0)), 95.0, 168.0),
    ("collinear_pole", S_ok, Vector((0.0, 0.0, 0.30)), 0.42, 0.40, Vector((0.0, 0.0, -1.0)), 95.0, 168.0),
    ("small_valid_L_1e-3", S_ok, Vector((0.0, -0.0005, 0.999)), 1e-3, 1e-3, P_ok, 95.0, 168.0),
    ("equal_bounds_120", S_ok, Vector((0.0, -0.1, 0.3)), 0.42, 0.40, P_ok, 120.0, 120.0),
]
for cname, s_v, t_v, l1, l2, pol, amin, amax in valid_ik_cases:
    try:
        K, Teff, ang = solve_two_bone_world(s_v, t_v, l1, l2, pol, amin, amax)
        if not (all(math.isfinite(c) for c in K) and all(math.isfinite(c) for c in Teff) and math.isfinite(ang)):
            ik_fails.append(f"valid {cname}: non-finite output")
            continue
        e1 = abs((K - s_v).length - l1)
        e2 = abs((Teff - K).length - l2)
        if e1 > 1e-5 or e2 > 1e-5:
            ik_fails.append(f"valid {cname}: bone len err e1={e1:.6f} e2={e2:.6f}")
        if not (amin - 1e-2 <= ang <= amax + 1e-2):
            ik_fails.append(f"valid {cname}: angle {ang:.4f} outside [{amin}, {amax}]")
    except Exception as exc:
        ik_fails.append(f"valid {cname}: unexpected {type(exc).__name__}: {exc}")

# ---- T5_PY_05 (idle_core half): FBX parser DoS, anti-bomb RAM cap, type-confusion & 1-key checks ----
fbx_core_fails = []
idle_core_max_bomb_mb = 0.0
for item in cfg["malformed_fbx_specs"]:
    fname = item["name"]
    fpath = item["path"]
    check_mem = bool(item.get("check_mem", False))
    if check_mem:
        tracemalloc.start()
    t0 = time.monotonic()
    try:
        verify_exported_fbx_binary(fpath)
        fbx_core_fails.append(f"idle_core accepted corrupt FBX: {fname}")
    except ValueError:
        dt = time.monotonic() - t0
        if dt > 0.5:
            fbx_core_fails.append(f"idle_core took too long ({dt:.2f}s) on {fname}")
    except Exception as exc:
        fbx_core_fails.append(f"idle_core raised {type(exc).__name__} instead of ValueError on {fname}: {exc}")
    finally:
        if check_mem:
            _, peak_b = tracemalloc.get_traced_memory()
            tracemalloc.stop()
            peak_mb = peak_b / (1024.0 * 1024.0)
            idle_core_max_bomb_mb = max(idle_core_max_bomb_mb, peak_mb)
            if peak_b >= 4 * 1024 * 1024:
                fbx_core_fails.append(f"idle_core bomb RAM cap exceeded on {fname}: peak={peak_mb:.2f} MB >= 4.0 MB")

# ---- T5_PY_06 (idle_core plug-in rejection + direct rig_core.repair_character guard) ----
plugin_fails = []
pdir = os.path.join(tmp_dir, "evil_plugins")
os.makedirs(pdir, exist_ok=True)
evil_specs = [
    ("evil_reg_key.py", """
from arcana_pipeline.idle_core import IdleProfile
def register_idles(reg):
    reg["cibermonge"] = IdleProfile("cibermonge", "Class_08_Cibermonge", "bad", 0.16, 0.0, 0.0, 9.0, 9.0, lambda t, c: None)
"""),
    ("evil_reg_stem.py", """
from arcana_pipeline.idle_core import IdleProfile
def register_idles(reg):
    reg["sneaky_alias"] = IdleProfile("sneaky_alias", "Class_08_Cibermonge", "bad", 0.16, 0.0, 0.0, 9.0, 9.0, lambda t, c: None)
"""),
    ("evil_dict_stem.py", """
from arcana_pipeline.idle_core import IdleProfile
IDLE_PROFILES = {
    "innocent_alias": IdleProfile("innocent_alias", "Class_08_Cibermonge", "bad", 0.16, 0.0, 0.0, 9.0, 9.0, lambda t, c: None)
}
"""),
    # BUG-R2-P3 regressions: non-IdleProfile dict payloads targeting 08 cibermonge
    ("evil_dict_payload.py", """
IDLE_PROFILES = {
    "alias_dict": {"class_id": "cibermonge", "model_stem": "Class_08_Cibermonge"}
}
"""),
    ("evil_reg_dict_payload.py", """
def register_idles(reg):
    reg["alias_reg_dict"] = {"class_id": "cibermonge", "model_stem": "Class_08_Cibermonge"}
"""),
]
for fname, code in evil_specs:
    ep = os.path.join(pdir, fname)
    with open(ep, "w", encoding="utf-8") as wf:
        wf.write(code)
    reg = {}
    try:
        load_idle_modules([ep], reg)
        plugin_fails.append(f"load_idle_modules accepted malicious plug-in {fname} (keys={list(reg.keys())})")
    except ValueError:
        if reg:
            plugin_fails.append(f"load_idle_modules polluted registry on rejected {fname}: {list(reg.keys())}")
    except Exception as exc:
        plugin_fails.append(f"load_idle_modules raised {type(exc).__name__} on {fname}: {exc}")

# ---- T5_PY_06/09 (rig_core.repair_character guard, discover_rig_profiles, meta-reset) ----
from arcana_pipeline import discover_rig_profiles
from arcana_pipeline.rig_core import repair_character, reset_stale_human_description_in_meta
import fix_character_face_and_cloth_rig as fix_cli

rig_guard_fails = []
fake_prof = {
    "model_stem": "Class_01_BioAlquimista",
    "class_id": "bio_alquimista",
    "out_fbx": os.path.join(tmp_dir, "never_written_rig.fbx"),
    "source_path": os.path.join(tmp_dir, "nonexistent_source.glb"),
}
live_08_fbx_in_bl = os.path.join(repo_root, "Game", "Assets", "Resources", "Models", "Characters", "Classes", "Class_08_Cibermonge.fbx")
sym_08_in_bl = os.path.join(tmp_dir, "bl_sym_08.json")
if not os.path.lexists(sym_08_in_bl):
    os.symlink(live_08_fbx_in_bl, sym_08_in_bl)
for kw_name, bad_val in (
    ("metrics_out", os.path.join(tmp_dir, "Class_08_Cibermonge.json")),
    ("render_out", os.path.join(tmp_dir, "Class_08_Cibermonge.png")),
    ("metrics_out", sym_08_in_bl),
    ("render_out", sym_08_in_bl),
):
    try:
        repair_character(fake_prof, skip_blend=True, **{kw_name: bad_val})
        rig_guard_fails.append(f"rig_core.repair_character accepted excluded {kw_name}={bad_val}")
    except PermissionError:
        pass
    except Exception as exc:
        rig_guard_fails.append(
            f"rig_core.repair_character({kw_name}) raised {type(exc).__name__} instead of PermissionError: {exc}"
        )

profile_fails = []
profs, _ = discover_rig_profiles(fix_cli.BUILTIN_CHARACTER_PROFILES)
if len(profs) != 21:
    profile_fails.append(f"Expected 21 discovered rig profiles, got {len(profs)}")
for stem, p in profs.items():
    if "cibermonge" in stem.lower() or "cibermonge" in str(p.get("class_id", "")).lower() or "class_08_" in stem.lower():
        profile_fails.append(f"Excluded 08 cibermonge present in discover_rig_profiles: {stem}")
    if p.get("source_type") == "blend" and p.get("out_blend") is not None:
        profile_fails.append(f"Clean A-pose .blend source {stem} must have out_blend=None, got {p.get('out_blend')}")
c17 = profs.get("Class_17_TecelaNeon", {})
if "RiggedAll/Class_17_TecelaNeon_Rigged.blend" not in str(c17.get("source_path", "")).replace("\\", "/"):
    profile_fails.append(f"Class_17_TecelaNeon wrong source_path: {c17.get('source_path')}")
blend_count = sum(1 for p in profs.values() if p.get("source_type") == "blend")
if blend_count != 8:
    profile_fails.append(f"Expected 8 clean A-pose .blend sources (13, 15-21), got {blend_count}")

# reset_stale_human_description_in_meta CRLF + idempotency + GUID/externalObjects + symlink guard
meta_reset_fails = []
m_dir = os.path.join(tmp_dir, "meta_reset_test")
os.makedirs(m_dir, exist_ok=True)
src_mmeta = os.path.join(repo_root, "Game", "Assets", "Resources", "Models", "Characters", "Classes", "Class_01_BioAlquimista.fbx.meta")
with open(src_mmeta, "r", encoding="utf-8", newline="") as rf:
    orig_meta_txt = rf.read()
# Inject stale human/skeleton blocks with strict CRLF endings
stale_txt = orig_meta_txt.replace("\r\n", "\n").replace(
    "    human: []",
    "    human:\n    - boneName: mixamorig:Hips\n      humanName: Hips",
    1,
).replace(
    "    skeleton: []",
    "    skeleton:\n    - name: mixamorig:Hips\n      position: {x: 0, y: 0.9, z: 0}",
    1,
).replace("\n", "\r\n")
dummy_fbx = os.path.join(m_dir, "Class_01_BioAlquimista.fbx")
dummy_meta = dummy_fbx + ".meta"
with open(dummy_meta, "w", encoding="utf-8", newline="") as wf:
    wf.write(stale_txt)

ch1 = reset_stale_human_description_in_meta(dummy_fbx)
with open(dummy_meta, "r", encoding="utf-8", newline="") as rf:
    after1 = rf.read()
ch2 = reset_stale_human_description_in_meta(dummy_fbx)
if not ch1 or ch2:
    meta_reset_fails.append(f"reset_stale_human_description_in_meta idempotency failed: ch1={ch1}, ch2={ch2}")
if "\r\n" not in after1 or ("\n" in after1.replace("\r\n", "")):
    meta_reset_fails.append("reset_stale_human_description_in_meta broke CRLF line endings")
if "    human: []" not in after1 or "    skeleton: []" not in after1:
    meta_reset_fails.append("reset_stale_human_description_in_meta did not collapse human/skeleton to []")
if "Mat_Class_01_BioAlquimista" not in after1:
    meta_reset_fails.append("reset_stale_human_description_in_meta lost Mat_Class_01_BioAlquimista externalObjects")

# Symlink escape into live Class_08_Cibermonge.fbx.meta MUST raise PermissionError
live_08_meta = os.path.join(repo_root, "Game", "Assets", "Resources", "Models", "Characters", "Classes", "Class_08_Cibermonge.fbx.meta")
sym_fbx = os.path.join(m_dir, "innocent_link.fbx")
os.symlink(live_08_meta, sym_fbx + ".meta")
try:
    reset_stale_human_description_in_meta(sym_fbx)
    meta_reset_fails.append("reset_stale_human_description_in_meta failed to block symlink to live Class_08_Cibermonge.fbx.meta")
except PermissionError:
    pass

result = {
    "extract_errors": extract_errors,
    "deform_summary": deform_summary,
    "f1_hands": f1_hands,
    "traj_npz": traj_npz,
    "ik_fails": ik_fails,
    "ik_cases_checked": len(invalid_ik_cases) + len(valid_ik_cases),
    "fbx_core_fails": fbx_core_fails,
    "idle_core_max_bomb_mb": round(idle_core_max_bomb_mb, 4),
    "plugin_fails": plugin_fails,
    "rig_guard_fails": rig_guard_fails,
    "profile_fails": profile_fails,
    "meta_reset_fails": meta_reset_fails,
    "profiles_discovered": len(profs),
    "blend_sources_count": blend_count,
}
with open(out_path, "w", encoding="utf-8") as wf:
    json.dump(result, wf, indent=2)
'''


# ===========================================================================
# PART C — Lightweight Cycles Locked-Seed Off-Sample Determinism Worker (T5_PY_09)
# ===========================================================================

BLENDER_T5_CYCLES_SCRIPT = r'''
import json
import math
import os
import sys

sys.dont_write_bytecode = True
os.environ["PYTHONDONTWRITEBYTECODE"] = "1"

import bpy
from mathutils import Vector
import numpy as np
from PIL import Image

argv = sys.argv
args = argv[argv.index("--") + 1 :]
cfg_path = out_path = ""
for i in range(0, len(args), 2):
    if args[i] == "--config":
        cfg_path = args[i + 1]
    elif args[i] == "--out":
        out_path = args[i + 1]

with open(cfg_path, "r", encoding="utf-8") as rf:
    cfg = json.load(rf)

TILE_W, TILE_H = 256, 384
ORTHO_SCALE = 2.30
TARGET_Z = 0.95
METERS_PER_PX = ORTHO_SCALE / float(TILE_H)
threads = int(cfg["threads"])
render_dir = cfg["render_dir"]
os.makedirs(render_dir, exist_ok=True)


def analyze_rgba(arr):
    alpha = arr[:, :, 3]
    fg = alpha > 128
    n_fg = int(fg.sum())
    if n_fg < 20:
        return {"n_fg": n_fg, "pink_frac": 1.0, "cx": 0.0, "foot_err_mm": 999.0, "centroid_lr_iou": 0.0}
    rgb = arr[:, :, :3][fg].astype(np.float32)
    pink = (rgb[:, 0] > 200) & (rgb[:, 1] < 60) & (rgb[:, 2] > 180)
    pink_frac = float(pink.sum()) / float(n_fg)
    ys, xs = np.nonzero(fg)
    cx_px = float(xs.mean())
    cx = cx_px / float(TILE_W)
    y_max = int(ys.max())
    z_bot = TARGET_Z + (0.5 - (y_max + 0.5) / float(TILE_H)) * ORTHO_SCALE
    foot_err_mm = z_bot * 1000.0
    # Centroid-mirrored bilateral symmetry IoU around foreground horizontal centroid cx_px
    # Pixel x mirrors in fg[:, ::-1] to x' = (TILE_W - 1) - x; shifting by delta = 2*cx_px - (TILE_W - 1) maps x' back onto cx_px.
    shift = int(round(2.0 * cx_px - (TILE_W - 1)))
    fg_flip = fg[:, ::-1]
    fg_aligned = np.zeros_like(fg_flip)
    if shift == 0:
        fg_aligned = fg_flip
    elif shift > 0 and shift < TILE_W:
        fg_aligned[:, shift:] = fg_flip[:, :-shift]
    elif shift < 0 and (-shift) < TILE_W:
        fg_aligned[:, :shift] = fg_flip[:, -shift:]
    inter = int(np.logical_and(fg, fg_aligned).sum())
    union = int(np.logical_or(fg, fg_aligned).sum())
    centroid_iou = (inter / float(union)) if union > 0 else 0.0
    return {
        "n_fg": n_fg,
        "pink_frac": round(pink_frac, 6),
        "cx": round(cx, 4),
        "foot_err_mm": round(foot_err_mm, 2),
        "centroid_lr_iou": round(centroid_iou, 4),
    }


def render_sentinel(job):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=job["model_fbx"], anim_offset=0.0)
    m_arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    m_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.import_scene.fbx(filepath=job["idle_fbx"], anim_offset=0.0)
    a_arm = [o for o in bpy.data.objects if o.type == "ARMATURE" and o != m_arm][0]
    act = a_arm.animation_data.action
    for o in list(bpy.data.objects):
        if o not in m_meshes and o != m_arm:
            bpy.data.objects.remove(o, do_unlink=True)
    m_arm.animation_data_create()
    m_arm.animation_data.action = act

    mat = bpy.data.materials.new("T5_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.55
    nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])
    if os.path.isfile(job["albedo_png"]):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(job["albedo_png"], check_existing=True)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (1.0, 0.0, 1.0, 1.0)
    for mo in m_meshes:
        mo.data.materials.clear()
        mo.data.materials.append(mat)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.render.threads_mode = "FIXED"
    scene.render.threads = threads
    scene.cycles.samples = 8
    scene.cycles.seed = 0
    scene.cycles.use_animated_seed = False
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transmission_bounces = 0
    scene.cycles.volume_bounces = 0
    scene.render.use_persistent_data = True
    scene.render.film_transparent = True
    scene.render.resolution_x = TILE_W
    scene.render.resolution_y = TILE_H
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = 0.15

    world = bpy.data.worlds.new("T5_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.35, 0.37, 0.42, 1.0)
        bg.inputs["Strength"].default_value = 0.8

    for lname, rot_deg, energy, col in (
        ("Key", (55, 0, -35), 2.4, (1.0, 0.98, 0.94)),
        ("Fill", (65, 0, 145), 1.3, (0.85, 0.92, 1.0)),
        ("Rim", (45, 0, 180), 1.2, (0.90, 0.95, 1.0)),
    ):
        ld = bpy.data.lights.new(lname, type="SUN")
        ld.energy = energy
        ld.color = col
        lo = bpy.data.objects.new(lname, ld)
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        scene.collection.objects.link(lo)

    cam_data = bpy.data.cameras.new("T5_Cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ORTHO_SCALE
    cam_data.sensor_fit = "VERTICAL"
    cam_obj = bpy.data.objects.new("T5_Cam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    target = Vector((0.0, 0.0, TARGET_Z))

    def render_arr(fr, yaw_deg, tag):
        scene.frame_set(fr)
        bpy.context.view_layer.update()
        rad = math.radians(yaw_deg)
        cam_obj.location = Vector((-4.0 * math.sin(rad), -4.0 * math.cos(rad), TARGET_Z))
        cam_obj.rotation_euler = (target - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
        p = os.path.join(render_dir, f"{job['class_id']}_{tag}.png")
        scene.render.filepath = p
        bpy.ops.render.render(write_still=True)
        return np.asarray(Image.open(p).convert("RGBA"), dtype=np.uint8)

    # Determinism check: Frame 1 front rendered TWICE with locked seed=0
    f1_a = render_arr(1, 0.0, "f1_a")
    f1_b = render_arr(1, 0.0, "f1_b")
    det_rgb_diff = float(np.abs(f1_a[:, :, :3].astype(np.float32) - f1_b[:, :, :3].astype(np.float32)).max())
    fa_a = f1_a[:, :, 3] > 128
    fa_b = f1_b[:, :, 3] > 128
    det_xor = float(np.logical_xor(fa_a, fa_b).sum()) / float(max(1, int(np.logical_or(fa_a, fa_b).sum())))

    # Off-sample sentinel frames: f34, f102, f170 (front 0 & back 180)
    frames_out = {}
    front_masks = {}
    for fr in (34, 102, 170):
        arr_f = render_arr(fr, 0.0, f"front_f{fr}")
        arr_b = render_arr(fr, 180.0, f"back_f{fr}")
        frames_out[f"front_f{fr}"] = analyze_rgba(arr_f)
        frames_out[f"back_f{fr}"] = analyze_rgba(arr_b)
        front_masks[fr] = arr_f[:, :, 3] > 128

    def xor_m(m1, m2):
        u = int(np.logical_or(m1, m2).sum())
        return float(np.logical_xor(m1, m2).sum()) / float(max(1, u))

    return {
        "class_id": job["class_id"],
        "determinism_f1_max_rgb_diff": det_rgb_diff,
        "determinism_f1_alpha_xor": det_xor,
        "offsample_xor_34_102": round(xor_m(front_masks[34], front_masks[102]), 5),
        "offsample_xor_102_170": round(xor_m(front_masks[102], front_masks[170]), 5),
        "tiles": frames_out,
    }


out = {"sentinels": [render_sentinel(j) for j in cfg["sentinels"]]}
with open(out_path, "w", encoding="utf-8") as wf:
    json.dump(out, wf, indent=2)
'''


# ===========================================================================
# Synthetic Binary FBX Builders (T5_PY_04 & T5_PY_05)
# ===========================================================================


def _pack_fbx_prop(tc: str, val: Any) -> bytes:
    if tc == "S":
        b = str(val).encode("utf-8")
        return b"S" + struct.pack("<I", len(b)) + b
    if tc == "I":
        return b"I" + struct.pack("<i", int(val))
    if tc == "L":
        return b"L" + struct.pack("<q", int(val))
    if tc == "D":
        return b"D" + struct.pack("<d", float(val))
    if tc == "F":
        return b"F" + struct.pack("<f", float(val))
    if tc in ("l", "f", "i", "d"):
        fmt_map = {"l": "q", "f": "f", "i": "i", "d": "d"}
        raw = struct.pack(f"<{len(val)}{fmt_map[tc]}", *val)
        return tc.encode("ascii") + struct.pack("<III", len(val), 0, len(raw)) + raw
    if tc == "RAW":
        return bytes(val)
    raise ValueError(f"Unsupported synthetic FBX prop type: {tc!r}")


def _serialize_fbx_tree(nodes: List[Tuple[str, List[Tuple[str, Any]], List[Any]]], version: int = 7400) -> bytes:
    is64 = version >= 7500
    hdr_fmt = "<QQQB" if is64 else "<IIIB"
    hdr_sz = 25 if is64 else 13
    null_rec = b"\x00" * hdr_sz

    def _encode_list(nlist: List[Tuple[str, List[Tuple[str, Any]], List[Any]]], cur_off: int) -> bytes:
        chunks: List[bytes] = []
        off = cur_off
        for name, props, children in nlist:
            name_b = name.encode("utf-8")
            pbytes = b"".join(_pack_fbx_prop(tc, val) for tc, val in props)
            body_start = off + hdr_sz + len(name_b) + len(pbytes)
            if children:
                cbytes = _encode_list(children, body_start) + null_rec
            else:
                cbytes = b""
            end_off = body_start + len(cbytes)
            chunks.append(struct.pack(hdr_fmt, end_off, len(props), len(pbytes), len(name_b)) + name_b + pbytes + cbytes)
            off = end_off
        return b"".join(chunks)

    magic = b"Kaydara FBX Binary  \x00\x1a\x00" + struct.pack("<I", version)
    return magic + _encode_list(nodes, len(magic)) + null_rec


def _build_nan_spine_model_fbx(out_path: str) -> str:
    """Build a valid binary FBX matching BioAlquimista scale with mixamorig:Spine Lcl Translation.y = NaN."""
    tree = [
        (
            "GlobalSettings",
            [],
            [
                (
                    "Properties70",
                    [],
                    [("P", [("S", "UnitScaleFactor"), ("S", "double"), ("S", "Number"), ("S", ""), ("D", 1.0)], [])],
                )
            ],
        ),
        (
            "Objects",
            [],
            [
                (
                    "Model",
                    [("L", 1001), ("S", "Armature\x00\x01Model"), ("S", "Null")],
                    [
                        (
                            "Properties70",
                            [],
                            [
                                ("P", [("S", "Lcl Scaling"), ("S", "Lcl Scaling"), ("S", ""), ("S", "A"), ("D", 0.84258), ("D", 0.84258), ("D", 0.84258)], []),
                            ],
                        )
                    ],
                ),
                (
                    "Model",
                    [("L", 1002), ("S", "mixamorig:Spine\x00\x01Model"), ("S", "LimbNode")],
                    [
                        (
                            "Properties70",
                            [],
                            [
                                (
                                    "P",
                                    [
                                        ("S", "Lcl Translation"),
                                        ("S", "Lcl Translation"),
                                        ("S", ""),
                                        ("S", "A"),
                                        ("D", 0.0),
                                        ("D", float("nan")),
                                        ("D", -0.65696235),
                                    ],
                                    [],
                                ),
                            ],
                        )
                    ],
                ),
            ],
        ),
    ]
    with open(out_path, "wb") as wf:
        wf.write(_serialize_fbx_tree(tree, version=7400))
    return out_path


def _build_malformed_fbx_suite(tmp_dir: str) -> List[Dict[str, Any]]:
    """Build 16 adversarial binary FBX payloads covering v7400/v7500 DoS, depth>64, 32MB zlib bombs,
    type-confusion properties, and 1-key curves."""
    out_dir = os.path.join(tmp_dir, "malformed_fbx")
    os.makedirs(out_dir, exist_ok=True)
    magic74 = b"Kaydara FBX Binary  \x00\x1a\x00" + struct.pack("<I", 7400)
    magic75 = b"Kaydara FBX Binary  \x00\x1a\x00" + struct.pack("<I", 7500)
    null13 = b"\x00" * 13
    null25 = b"\x00" * 25
    cases: List[Tuple[str, bytes, bool, bool]] = []  # (fname, payload, check_mem, anim_only)

    # 1. v7400 end_off == pos (27) -> classic infinite loop DoS
    node_eq = struct.pack("<IIIB", 27, 0, 0, 1) + b"A"
    cases.append(("dos_end_eq_pos.fbx", magic74 + node_eq + null13 + b"\x00" * 20, False, False))

    # 2. v7400 end_off < pos (10) -> backward jump infinite loop DoS
    node_lt = struct.pack("<IIIB", 10, 0, 0, 1) + b"B"
    cases.append(("dos_end_lt_pos.fbx", magic74 + node_lt + null13 + b"\x00" * 20, False, False))

    # 3. v7400 end_off > end (99999) -> out-of-bounds end_off
    node_oob = struct.pack("<IIIB", 99999, 0, 0, 1) + b"C"
    cases.append(("oob_end_off.fbx", magic74 + node_oob + null13, False, False))

    # 4. prop_list_len exceeds end_off
    node_plen = struct.pack("<IIIB", 42, 1, 500, 1) + b"D" + b"I"
    cases.append(("oob_prop_len.fbx", magic74 + node_plen + null13, False, False))

    # 5. Truncated 'D' (8-byte double) property -> struct.error if unguarded
    node_trunc_d = struct.pack("<IIIB", 45, 1, 4, 1) + b"X" + b"D\x01\x02\x03"
    cases.append(("trunc_double.fbx", magic74 + node_trunc_d + null13, False, False))

    # 6. Corrupt zlib compressed KeyTime array -> zlib.error if unguarded
    bad_zlib = b"\x78\x9c\xff\xff\xff\xff"
    prop_bytes = b"l" + struct.pack("<III", 2, 1, len(bad_zlib)) + bad_zlib
    name_b = b"KeyTime"
    end_off = 27 + 13 + len(name_b) + len(prop_bytes)
    node_bad_z = struct.pack("<IIIB", end_off, 1, len(prop_bytes), len(name_b)) + name_b + prop_bytes
    cases.append(("corrupt_zlib.fbx", magic74 + node_bad_z + null13, False, True))

    # 7. v7500 (64-bit) end_off == pos (27)
    node75_eq = struct.pack("<QQQB", 27, 0, 0, 1) + b"A"
    cases.append(("v7500_dos_end_eq_pos.fbx", magic75 + node75_eq + null25 + b"\x00" * 30, False, False))

    # 8. v7500 (64-bit) huge u64 end_off
    node75_huge = struct.pack("<QQQB", 1 << 60, 0, 0, 1) + b"H"
    cases.append(("v7500_huge_u64.fbx", magic75 + node75_huge + null25, False, False))

    # 9. Deep nesting > 64 (70 nested valid nodes)
    deep_tree: List[Any] = [("Leaf", [], [])]
    for idx in range(70):
        deep_tree = [(f"N{idx}", [], deep_tree)]
    cases.append(("deep_nesting_70.fbx", _serialize_fbx_tree(deep_tree, version=7400), False, False))

    # 10. Truncated 10-byte file
    cases.append(("truncated_10b.fbx", b"Kaydara FB", False, False))

    # 11. Non-FBX header
    cases.append(("non_fbx_header.fbx", b"NOT_A_VALID_FBX_HEADER_0123456789", False, False))

    # 12 & 13. 32 MB zlib decompression bombs (arr_len=2 AND arr_len=4,194,304)
    bomb_z = zlib.compress(b"\x00" * (32 * 1024 * 1024), level=9)
    for bname, arr_len in (
        ("zlib_bomb_arr2_32mb.fbx", 2),
        ("zlib_bomb_arr4m_32mb.fbx", 4 * 1024 * 1024),
    ):
        bprop = b"l" + struct.pack("<III", arr_len, 1, len(bomb_z)) + bomb_z
        bn_b = b"KeyTime"
        b_end = 27 + 13 + len(bn_b) + len(bprop)
        b_node = struct.pack("<IIIB", b_end, 1, len(bprop), len(bn_b)) + bn_b + bprop
        cases.append((bname, magic74 + b_node + null13, True, True))

    # 14. Type-confusion: GlobalSettings UnitScaleFactor = None (unparsed array prop)
    unparsed_arr = b"i" + struct.pack("<III", 1, 0, 4) + struct.pack("<i", 1)
    tc_usf_tree = [
        (
            "GlobalSettings",
            [],
            [
                (
                    "Properties70",
                    [],
                    [("P", [("S", "UnitScaleFactor"), ("S", "double"), ("S", "Number"), ("S", ""), ("RAW", unparsed_arr)], [])],
                )
            ],
        )
    ]
    cases.append(("typeconf_unit_scale_none.fbx", _serialize_fbx_tree(tc_usf_tree, version=7400), False, False))

    # 15. Type-confusion: Takes -> Take("Scene") -> LocalTime(str, str)
    tc_lt_tree = [
        (
            "Takes",
            [],
            [("Take", [("S", "Scene")], [("LocalTime", [("S", "bad_t0"), ("S", "bad_t1")], [])])],
        )
    ]
    cases.append(("typeconf_localtime_str.fbx", _serialize_fbx_tree(tc_lt_tree, version=7400), False, False))

    # 16. 1-key curve FBX -> previously raised IndexError in idle_core.verify_exported_fbx_binary()
    t1_tick = 1539538600
    t204_tick = 204 * 1539538600
    one_key_tree = [
        ("Takes", [], [("Take", [("S", "Scene")], [("LocalTime", [("L", t1_tick), ("L", t204_tick)], [])])]),
        (
            "Objects",
            [],
            [
                ("Model", [("L", 10), ("S", "mixamorig:RightArm\x00\x01Model"), ("S", "LimbNode")], []),
                ("Model", [("L", 11), ("S", "mixamorig:LeftArm\x00\x01Model"), ("S", "LimbNode")], []),
                ("AnimationCurveNode", [("L", 20), ("S", "R\x00\x01AnimCurveNode"), ("S", "")], []),
                ("AnimationCurveNode", [("L", 21), ("S", "R\x00\x01AnimCurveNode"), ("S", "")], []),
                ("AnimationCurve", [("L", 30), ("S", "\x00\x01AnimCurve"), ("S", "")], [("KeyTime", [("l", [t1_tick])], []), ("KeyValueFloat", [("f", [10.0])], [])]),
                ("AnimationCurve", [("L", 31), ("S", "\x00\x01AnimCurve"), ("S", "")], [("KeyTime", [("l", [t1_tick])], []), ("KeyValueFloat", [("f", [20.0])], [])]),
                ("AnimationCurve", [("L", 32), ("S", "\x00\x01AnimCurve"), ("S", "")], [("KeyTime", [("l", [t1_tick])], []), ("KeyValueFloat", [("f", [30.0])], [])]),
            ],
        ),
        (
            "Connections",
            [],
            [
                ("C", [("S", "OP"), ("L", 20), ("L", 10), ("S", "Lcl Rotation")], []),
                ("C", [("S", "OP"), ("L", 30), ("L", 20), ("S", "d|X")], []),
                ("C", [("S", "OP"), ("L", 31), ("L", 20), ("S", "d|Y")], []),
                ("C", [("S", "OP"), ("L", 32), ("L", 20), ("S", "d|Z")], []),
            ],
        ),
    ]
    cases.append(("one_key_curve.fbx", _serialize_fbx_tree(one_key_tree, version=7400), False, True))

    specs: List[Dict[str, Any]] = []
    for fname, payload, check_mem, anim_only in cases:
        p = os.path.join(out_dir, fname)
        with open(p, "wb") as wf:
            wf.write(payload)
        specs.append({"name": fname, "path": p, "check_mem": check_mem, "anim_only": anim_only})
    return specs


# ===========================================================================
# Pure-Python White-Box Tests (T5_PY_01..T5_PY_09)
# ===========================================================================


def _eval_t5_py_01(bl_data: Dict[str, Any], *, _run_self_test: bool = True) -> Tier5Result:
    fails: List[str] = list(bl_data.get("extract_errors") or [])
    deform = bl_data.get("deform_summary") or {}
    if len(deform) != 21:
        fails.append(f"Expected 21 deformed-mesh summaries, got {len(deform)}")

    worst_str = 0.0
    worst_lt04 = 0
    worst_slp = 0.0
    worst_wrap = 0.0
    worst_seam_ratio = 0.0

    req_numeric_keys = (
        "max_stretch",
        "edges_gt_4_0x",
        "edges_lt_0_4x",
        "arm_torso_clip_verts",
        "foot_zmin_mm",
        "foot_zmax_mm",
        "sole_slp_max_mm",
        "v_wrap_mm",
        "seam_accel_mm",
        "interior_max_accel_mm",
    )

    for cid in TARGET_21_IDS:
        d = deform.get(cid)
        if not isinstance(d, dict):
            fails.append(f"{cid}: missing all-204f deformed mesh metrics")
            continue
        bad_num = [k for k in req_numeric_keys if not _is_finite_num(d.get(k))]
        if bad_num:
            fails.append(f"{cid}: non-finite or missing metric(s): {bad_num}")
            continue

        max_str = float(d["max_stretch"])
        gt4 = float(d["edges_gt_4_0x"])
        lt04 = float(d["edges_lt_0_4x"])
        clip_v = float(d["arm_torso_clip_verts"])
        fz_min = float(d["foot_zmin_mm"])
        fz_max = float(d["foot_zmax_mm"])
        slp = float(d["sole_slp_max_mm"])
        v_wrap = float(d["v_wrap_mm"])
        seam_acc = float(d["seam_accel_mm"])
        int_acc = float(d["interior_max_accel_mm"])

        worst_str = max(worst_str, max_str)
        worst_lt04 = max(worst_lt04, int(lt04))
        worst_slp = max(worst_slp, slp)
        worst_wrap = max(worst_wrap, v_wrap)
        ratio = seam_acc / max(1e-6, int_acc)
        if not math.isfinite(ratio):
            fails.append(f"{cid}: non-finite seam acceleration ratio")
            continue
        worst_seam_ratio = max(worst_seam_ratio, ratio)

        if max_str >= 2.50:
            fails.append(f"{cid}: max_stretch={max_str} >= 2.50x @ f{d.get('max_stretch_frame')}")
        if gt4 > 0:
            fails.append(f"{cid}: {int(gt4)} edges > 4.0x")
        if lt04 > 25:
            fails.append(f"{cid}: {int(lt04)} edges < 0.4x > 25 @ f{d.get('edges_lt_0_4x_frame')}")
        if clip_v > 0:
            fails.append(f"{cid}: {int(clip_v)} arm-torso clip verts @ f{d.get('arm_torso_clip_frame')}")
        if fz_min < -2.5 or fz_max > 3.0:
            fails.append(f"{cid}: foot_z range [{fz_min}, {fz_max}] mm outside [-2.5, +3.0]")
        if slp > 8.0:
            fails.append(f"{cid}: sole_slp={slp} mm > 8.0 @ f{d.get('sole_slp_frame')}")
        if v_wrap > 0.01:
            fails.append(f"{cid}: vertex wrap f1<->f204 = {v_wrap} mm > 0.01")
        if seam_acc > 1.05 * max(0.01, int_acc):
            fails.append(
                f"{cid}: C1 seam accel {seam_acc} mm > 1.05x interior max {int_acc} mm"
            )

    nan_self_test_caught = False
    if _run_self_test and len(fails) == 0 and isinstance(deform.get("sucateiro"), dict):
        mut_deform = dict(deform)
        mut_suc = dict(deform["sucateiro"])
        mut_suc["max_stretch"] = float("nan")
        mut_deform["sucateiro"] = mut_suc
        mut_bl = dict(bl_data)
        mut_bl["deform_summary"] = mut_deform
        probe_res = _eval_t5_py_01(mut_bl, _run_self_test=False)
        nan_self_test_caught = not probe_res.passed
        if not nan_self_test_caught:
            fails.append("Self-test FAILED: injected NaN into _eval_t5_py_01 was NOT rejected!")

    return Tier5Result(
        test_id="T5_PY_01",
        category="Blender-Deform-All204",
        title="All-204-Frame Deformed Mesh Sweep (4,284 Frames), Vertex Wrap & C1 Seam Continuity",
        passed=len(fails) == 0,
        failures=fails,
        metrics={
            "classes_swept": len(deform),
            "total_frames_evaluated": len(deform) * 204,
            "worst_max_stretch": round(worst_str, 4),
            "worst_edges_lt_0_4x": worst_lt04,
            "worst_sole_slp_mm": round(worst_slp, 3),
            "worst_v_wrap_mm": round(worst_wrap, 6),
            "worst_seam_accel_ratio": round(worst_seam_ratio, 4),
            "nan_injection_self_test_caught": nan_self_test_caught,
        },
    )


def _min_circular_shift_dist(a_c: np.ndarray, b_c: np.ndarray) -> Tuple[float, int]:
    """Exact minimum dynamic RMS distance across ALL circular phase shifts k in [0..N-1]."""
    if not (np.all(np.isfinite(a_c)) and np.all(np.isfinite(b_c))):
        return float("nan"), 0
    n_f = a_c.shape[0]
    norm_a = float(np.sum(a_c * a_c))
    norm_b = float(np.sum(b_c * b_c))
    fa = np.fft.rfft(a_c, axis=0)
    fb = np.fft.rfft(b_c, axis=0)
    cross = np.fft.irfft(np.sum(fa * np.conj(fb), axis=1), n=n_f)
    sq_all = np.maximum(0.0, norm_a + norm_b - 2.0 * cross)
    best_k = int(np.argmin(sq_all))
    # Direct verification at minimizing shift k (eliminates any FFT rounding ambiguity)
    b_rolled = np.roll(b_c, best_k, axis=0)
    exact_sq = float(np.sum((a_c - b_rolled) ** 2))
    return math.sqrt(exact_sq / (n_f * 9.0)), best_k


def _eval_t5_py_02(bl_data: Dict[str, Any]) -> Tier5Result:
    fails: List[str] = []
    npz_path = bl_data.get("traj_npz", "")
    if not npz_path or not os.path.isfile(npz_path):
        return Tier5Result("T5_PY_02", "Kinematics-ShiftInv", "T3_PW_11 Circular & Time-Reversed Shift Invariance", False, ["Missing trajectories_204.npz"])

    raw = np.load(npz_path)
    centered: Dict[str, np.ndarray] = {}
    for spec in ALL_22_CLASSES:
        if spec.class_id not in raw:
            fails.append(f"Missing 204f trajectory for {spec.class_id}")
            continue
        # Frames 1..203 (203 unique cycle samples; f204 == f1)
        arr = raw[spec.class_id][:203, :].astype(np.float64)
        if arr.shape != (203, 27) or not np.all(np.isfinite(arr)):
            fails.append(f"Non-finite or invalid shape trajectory for {spec.class_id}: shape={arr.shape}")
            continue
        centered[spec.class_id] = arr - arr.mean(axis=0, keepdims=True)

    min_circ = float("inf")
    min_circ_pair = ""
    min_rev = float("inf")
    min_rev_pair = ""
    min_vs_08 = float("inf")
    min_vs_08_pair = ""
    pairs_210 = 0
    pairs_08 = 0

    for i in range(len(TARGET_21_IDS)):
        for j in range(i + 1, len(TARGET_21_IDS)):
            a, b = TARGET_21_IDS[i], TARGET_21_IDS[j]
            if a not in centered or b not in centered:
                continue
            pairs_210 += 1
            d_c, k_c = _min_circular_shift_dist(centered[a], centered[b])
            d_r, k_r = _min_circular_shift_dist(centered[a], centered[b][::-1])
            if not (math.isfinite(d_c) and math.isfinite(d_r)):
                fails.append(f"Non-finite shift distance for {a}<->{b}")
                continue
            if d_c < min_circ:
                min_circ, min_circ_pair = d_c, f"{a}<->{b}@k={k_c}"
            if d_r < min_rev:
                min_rev, min_rev_pair = d_r, f"{a}<->{b}@k={k_r}"
            if d_c < 0.004:
                fails.append(f"Circular-shift collision {a}<->{b} @ k={k_c}: {d_c:.6f} m < 0.004 m")
            if d_r < 0.004:
                fails.append(f"Time-reversed collision {a}<->{b} @ k={k_r}: {d_r:.6f} m < 0.004 m")

    if EXCLUDED_CLASS_ID in centered:
        c08 = centered[EXCLUDED_CLASS_ID]
        for cid in TARGET_21_IDS:
            if cid not in centered:
                continue
            pairs_08 += 1
            d_c, k_c = _min_circular_shift_dist(centered[cid], c08)
            d_r, k_r = _min_circular_shift_dist(centered[cid], c08[::-1])
            if not (math.isfinite(d_c) and math.isfinite(d_r)):
                fails.append(f"Non-finite shift distance vs 08 for {cid}")
                continue
            d_m = min(d_c, d_r)
            if d_m < min_vs_08:
                min_vs_08 = d_m
                min_vs_08_pair = f"{cid}<->08@k={k_c if d_c <= d_r else k_r}"
            if d_m < 0.004:
                fails.append(f"Shift collision vs 08 cibermonge: {cid} dist={d_m:.6f} m < 0.004 m")

    # Synthetic negative self-test: phase-shifted clone MUST be detected (< 1e-5 < 0.004)
    neg_clone_dist = 999.0
    if "sucateiro" in centered:
        shifted_clone = np.roll(centered["sucateiro"], 57, axis=0)
        neg_clone_dist, _ = _min_circular_shift_dist(centered["sucateiro"], shifted_clone)
        if not math.isfinite(neg_clone_dist) or neg_clone_dist >= 1e-5:
            fails.append(f"Negative self-test FAILED: phase-shifted clone dist={neg_clone_dist:.6f} m (expected ~0)")

    if pairs_210 != 210 or pairs_08 != 21:
        fails.append(f"Incomplete pair coverage: target_pairs={pairs_210}/210, vs_08={pairs_08}/21")

    return Tier5Result(
        test_id="T5_PY_02",
        category="Kinematics-ShiftInv",
        title="T3_PW_11 Dense 204-Frame Circular Phase-Shift & Time-Reversed Invariance + Negative Self-Test",
        passed=len(fails) == 0,
        failures=fails,
        metrics={
            "target_pairs": pairs_210,
            "vs_08_pairs": pairs_08,
            "min_circ_shift_m": round(min_circ, 6) if math.isfinite(min_circ) else None,
            "min_circ_pair": min_circ_pair,
            "min_time_rev_m": round(min_rev, 6) if math.isfinite(min_rev) else None,
            "min_time_rev_pair": min_rev_pair,
            "min_vs_08_m": round(min_vs_08, 6) if math.isfinite(min_vs_08) else None,
            "min_vs_08_pair": min_vs_08_pair,
            "negative_clone_self_test_m": round(neg_clone_dist, 9) if math.isfinite(neg_clone_dist) else None,
        },
    )


def _vec_ang_deg(a: List[float], b: List[float]) -> float:
    if not (all(_is_finite_num(x) for x in a) and all(_is_finite_num(y) for y in b)):
        return float("nan")
    na = math.sqrt(sum(float(x) * float(x) for x in a))
    nb = math.sqrt(sum(float(x) * float(x) for x in b))
    if not (math.isfinite(na) and math.isfinite(nb)) or na < 1e-9 or nb < 1e-9:
        return 180.0
    dot = sum(float(x) * float(y) for x, y in zip(a, b)) / (na * nb)
    if not math.isfinite(dot):
        return float("nan")
    return math.degrees(math.acos(max(-1.0, min(1.0, dot))))


def _eval_t5_py_03(
    repo_root: str,
    bl_data: Dict[str, Any],
    cs_hands: Dict[str, Any],
    *,
    _run_self_test: bool = True,
) -> Tier5Result:
    fails: List[str] = []
    f1_hands = bl_data.get("f1_hands") or {}
    json_hands = _load_hand_targets_jsons(repo_root)

    max_pos_mm = 0.0
    max_up_deg = 0.0
    max_fwd_deg = 0.0
    max_dot = 0.0
    max_norm_err = 0.0
    max_json_cs_diff = 0.0

    for cid in TARGET_21_IDS:
        bh = f1_hands.get(cid)
        jh = json_hands.get(cid)
        ch = cs_hands.get(cid)
        if not isinstance(bh, dict) or not isinstance(jh, dict) or not isinstance(ch, dict):
            fails.append(f"{cid}: missing F1 hand data (bl={bool(bh)}, json={bool(jh)}, cs={bool(ch)})")
            continue

        for vec_k in ("r_hand_pos", "r_hand_up", "r_hand_fwd", "blade_dir", "l_hand_pos", "l_hand_up", "l_hand_fwd"):
            jv = _finite_vec3(jh.get(vec_k))
            cv = _finite_vec3(ch.get(vec_k))
            if jv is None or cv is None:
                fails.append(f"{cid}: missing or non-finite vector {vec_k} (json={jh.get(vec_k)!r}, cs={ch.get(vec_k)!r})")
                continue
            diffs = [abs(a - b) for a, b in zip(jv, cv)]
            if not all(math.isfinite(x) for x in diffs):
                fails.append(f"{cid}.{vec_k}: non-finite JSON vs C# diff")
                continue
            d = max(diffs)
            max_json_cs_diff = max(max_json_cs_diff, d)
            if d > 0.0001:
                fails.append(f"{cid}.{vec_k}: JSON vs C# diff={d:.6f} > 0.0001")

        bdir = _finite_vec3(jh.get("blade_dir"))
        if bdir is None or any(abs(x) > 1e-6 for x in bdir):
            fails.append(f"{cid}: JSON blade_dir invalid or != [0,0,0]: {jh.get('blade_dir')!r}")

        for side in ("r", "l"):
            bp = _finite_vec3(bh.get(f"{side}_hand_pos"))
            bu = _finite_vec3(bh.get(f"{side}_hand_up"))
            bf = _finite_vec3(bh.get(f"{side}_hand_fwd"))
            cp = _finite_vec3(ch.get(f"{side}_hand_pos"))
            cu = _finite_vec3(ch.get(f"{side}_hand_up"))
            cf = _finite_vec3(ch.get(f"{side}_hand_fwd"))
            if None in (bp, bu, bf, cp, cu, cf):
                fails.append(f"{cid}.{side}: missing or non-finite 6-DoF hand frame vector")
                continue

            pos_mm = math.sqrt(sum((a - b) ** 2 for a, b in zip(bp, cp))) * 1000.0
            up_deg = _vec_ang_deg(bu, cu)
            fwd_deg = _vec_ang_deg(bf, cf)
            dot_uf = abs(sum(a * b for a, b in zip(cu, cf)))
            n_u = abs(math.sqrt(sum(a * a for a in cu)) - 1.0)
            n_f = abs(math.sqrt(sum(a * a for a in cf)) - 1.0)

            if not all(_is_finite_num(v) for v in (pos_mm, up_deg, fwd_deg, dot_uf, n_u, n_f)):
                fails.append(f"{cid}.{side}: non-finite derived hand parity metric")
                continue

            max_pos_mm = max(max_pos_mm, pos_mm)
            max_up_deg = max(max_up_deg, up_deg)
            max_fwd_deg = max(max_fwd_deg, fwd_deg)
            max_dot = max(max_dot, dot_uf)
            max_norm_err = max(max_norm_err, n_u, n_f)

            if pos_mm > 1.0:
                fails.append(f"{cid}.{side}: F1 HandPos err={pos_mm:.3f} mm > 1.0 mm")
            if up_deg > 0.5:
                fails.append(f"{cid}.{side}: F1 HandUp err={up_deg:.3f} deg > 0.5 deg")
            if fwd_deg > 0.5:
                fails.append(f"{cid}.{side}: F1 HandForward err={fwd_deg:.3f} deg > 0.5 deg")
            if dot_uf > 0.005:
                fails.append(f"{cid}.{side}: |fwd.up|={dot_uf:.5f} > 0.005")
            if n_u > 0.005 or n_f > 0.005:
                fails.append(f"{cid}.{side}: non-unit hand frame (u_err={n_u:.5f}, f_err={n_f:.5f})")

    nan_self_test_caught = False
    if _run_self_test and len(fails) == 0 and isinstance(f1_hands.get("sucateiro"), dict) and isinstance(cs_hands.get("sucateiro"), dict):
        # 1. Inject NaN into C# r_hand_pos[1]
        mut_cs = dict(cs_hands)
        mut_cs_s = dict(cs_hands["sucateiro"])
        orig_rp = list(mut_cs_s["r_hand_pos"])
        mut_cs_s["r_hand_pos"] = [orig_rp[0], float("nan"), orig_rp[2]]
        mut_cs["sucateiro"] = mut_cs_s
        p1 = _eval_t5_py_03(repo_root, bl_data, mut_cs, _run_self_test=False)
        # 2. Inject NaN into Blender F1 r_hand_pos[1]
        mut_bl = dict(bl_data)
        mut_f1 = dict(f1_hands)
        mut_f1_s = dict(f1_hands["sucateiro"])
        orig_bp = list(mut_f1_s["r_hand_pos"])
        mut_f1_s["r_hand_pos"] = [orig_bp[0], float("nan"), orig_bp[2]]
        mut_f1["sucateiro"] = mut_f1_s
        mut_bl["f1_hands"] = mut_f1
        p2 = _eval_t5_py_03(repo_root, mut_bl, cs_hands, _run_self_test=False)
        nan_self_test_caught = (not p1.passed) and (not p2.passed)
        if not nan_self_test_caught:
            fails.append(f"Self-test FAILED: injected NaN into _eval_t5_py_03 not rejected (cs={p1.passed}, bl={p2.passed})!")

    return Tier5Result(
        test_id="T5_PY_03",
        category="Blender-CS-Hand6DoF",
        title="Exact Frame-1 Full 6-DoF Orthonormal HandTargets Parity (Blender <-> JSON <-> C#, 42 Hands)",
        passed=len(fails) == 0,
        failures=fails,
        metrics={
            "hands_checked": len(f1_hands) * 2,
            "max_pos_mm": round(max_pos_mm, 5),
            "max_up_deg": round(max_up_deg, 5),
            "max_fwd_deg": round(max_fwd_deg, 5),
            "max_ortho_dot": round(max_dot, 6),
            "max_unit_err": round(max_norm_err, 6),
            "max_json_cs_diff": round(max_json_cs_diff, 8),
            "nan_injection_self_test_caught": nan_self_test_caught,
        },
    )


def _eval_t5_py_04(repo_root: str, tmp_dir: str) -> Tier5Result:
    """BUG-P1 & BUG-R2-P1 regression: NaN/malformed/77/78-dup/79-bone rejection, non-finite model_fbx
    non-corruption, format_unity_float guard, CRLF, idempotency & live 22/22 --check --all."""
    fails: List[str] = []
    env = sanitized_system_env()
    sync_script = os.path.join(repo_root, "BlenderSource", "Scripts", "sync_authored_idle_metas.py")
    m_fbx = os.path.join(repo_root, CLASSES_MODELS_REL, "Class_01_BioAlquimista.fbx")
    m_meta = m_fbx + ".meta"
    i_meta = os.path.join(repo_root, HERO_ANIMS_REL, "Idle_Authored_bio_alquimista.fbx.meta")

    tdir = os.path.join(tmp_dir, "t5_py_04")
    os.makedirs(tdir, exist_ok=True)
    with open(i_meta, "r", encoding="utf-8", newline="") as rf:
        orig_text = rf.read()

    # Locate mixamorig:Hips position line (preceded by parentName)
    hips_pat = re.compile(
        r"(    - name: mixamorig:Hips\r?\n      parentName: [^\r\n]+\r?\n      position: )(\{x: [^}]+\})",
        re.MULTILINE,
    )
    if not hips_pat.search(orig_text):
        return Tier5Result("T5_PY_04", "Pipeline-MetaSync", "sync_authored_idle_metas Guards", False, ["Could not locate Hips position in reference meta"])

    bad_pos_cases = [
        ("nan_hips_x.fbx.meta", "{x: NaN, y: 0.826142, z: 0}"),
        ("nan_hips_y.fbx.meta", "{x: 0, y: NaN, z: 0}"),
        ("inf_hips_z.fbx.meta", "{x: 0, y: 0.826142, z: Infinity}"),
        ("malformed_missing_z.fbx.meta", "{x: 999.0, y: 999.0}"),
        ("garbage_pos.fbx.meta", "not_a_vector"),
    ]
    for fname, bad_pos in bad_pos_cases:
        p = os.path.join(tdir, fname)
        mut = hips_pat.sub(rf"\g<1>{bad_pos}", orig_text, count=1)
        with open(p, "w", encoding="utf-8", newline="") as wf:
            wf.write(mut)
        jout = os.path.join(tdir, fname + ".json")
        rc, stdout_s, stderr_s, to_err = _run_cmd_safe(
            ["/usr/bin/python3", "-B", sync_script, "--check", "--model-fbx", m_fbx, "--model-meta", m_meta, "--idle-meta", p, "--json-out", jout],
            env=env,
            timeout=15,
        )
        if to_err:
            fails.append(f"{fname}: {to_err}")
            continue
        if rc != 1:
            fails.append(f"{fname}: rc={rc} (expected 1)! stdout={stdout_s.strip()} stderr={stderr_s.strip()}")
        if "Traceback" in stderr_s:
            fails.append(f"{fname}: leaked raw traceback in stderr")
        if os.path.isfile(jout):
            rep = json.load(open(jout, "r", encoding="utf-8"))
            if rep.get("all_ok") is not False:
                fails.append(f"{fname}: JSON all_ok != False")
            res0 = (rep.get("results") or [{}])[0]
            if not res0.get("position_parse_errors"):
                fails.append(f"{fname}: expected non-empty position_parse_errors in JSON report")
        else:
            fails.append(f"{fname}: missing JSON output report")

    # 77/78 missing bone -> MUST exit 2 with ZERO raw traceback
    miss_p = os.path.join(tdir, "missing_bone_77.fbx.meta")
    with open(miss_p, "w", encoding="utf-8", newline="") as wf:
        wf.write(orig_text.replace("mixamorig:HeadTop_End", "renamed:HeadTop_End", 1))
    rc77, _, err77, to77 = _run_cmd_safe(
        ["/usr/bin/python3", "-B", sync_script, "--check", "--model-fbx", m_fbx, "--model-meta", m_meta, "--idle-meta", miss_p],
        env=env,
        timeout=15,
    )
    if to77 or rc77 != 2:
        fails.append(f"77/78 missing bone returned rc={rc77} to={to77} (expected 2)")
    if "Traceback" in err77:
        fails.append("77/78 missing bone leaked raw Python traceback")

    # BUG-R2-P1: Duplicate+missing bone (78 == 78: duplicate mixamorig:Hips block, missing HeadTop_End) in BOTH --check and --sync
    hips_block_re = re.compile(
        r"(    - name: mixamorig:Hips\r?\n(?:      [^\r\n]+\r?\n)+)",
        re.MULTILINE,
    )
    m_hb = hips_block_re.search(orig_text)
    headtop_block_re = re.compile(
        r"    - name: mixamorig:HeadTop_End\r?\n(?:      [^\r\n]+\r?\n)+",
        re.MULTILINE,
    )
    if not m_hb or not headtop_block_re.search(orig_text):
        fails.append("Could not locate Hips or HeadTop_End skeleton block for BUG-R2-P1 regression")
    else:
        hips_blk = m_hb.group(1)
        dup_miss_txt = headtop_block_re.sub("", orig_text, count=1)
        dup_miss_txt = dup_miss_txt.replace(hips_blk, hips_blk + hips_blk, 1)
        dup_miss_p = os.path.join(tdir, "dup_hips_miss_head_78.fbx.meta")
        with open(dup_miss_p, "w", encoding="utf-8", newline="") as wf:
            wf.write(dup_miss_txt)
        sha_dup_before = _sha256_file(dup_miss_p)
        for mode_flag in ("--check", "--sync"):
            rc_dm, _, err_dm, to_dm = _run_cmd_safe(
                ["/usr/bin/python3", "-B", sync_script, mode_flag, "--model-fbx", m_fbx, "--model-meta", m_meta, "--idle-meta", dup_miss_p],
                env=env,
                timeout=15,
            )
            if to_dm or rc_dm != 2:
                fails.append(f"78/78 duplicate+missing ({mode_flag}) returned rc={rc_dm} to={to_dm} (expected 2)")
            if "Traceback" in err_dm:
                fails.append(f"78/78 duplicate+missing ({mode_flag}) leaked raw traceback")
        if _sha256_file(dup_miss_p) != sha_dup_before:
            fails.append("78/78 duplicate+missing (--sync) mutated file on disk!")

        # Duplicate position: line under a single bone + missing HeadTop_End (78 position lines total)
        dup_pos_txt = headtop_block_re.sub("", orig_text, count=1)
        dup_pos_txt = hips_pat.sub(r"\g<1>\g<2>\n      position: \g<2>", dup_pos_txt, count=1)
        dup_pos_p = os.path.join(tdir, "dup_pos_line_78.fbx.meta")
        with open(dup_pos_p, "w", encoding="utf-8", newline="") as wf:
            wf.write(dup_pos_txt)
        rc_dp, _, err_dp, to_dp = _run_cmd_safe(
            ["/usr/bin/python3", "-B", sync_script, "--check", "--model-fbx", m_fbx, "--model-meta", m_meta, "--idle-meta", dup_pos_p],
            env=env,
            timeout=15,
        )
        if to_dp or rc_dp != 2:
            fails.append(f"78/78 duplicate position line returned rc={rc_dp} to={to_dp} (expected 2)")
        if "Traceback" in err_dp:
            fails.append("78/78 duplicate position line leaked raw traceback")

        # 79/78 extra duplicate bone
        extra_79_txt = orig_text.replace(hips_blk, hips_blk + hips_blk, 1)
        extra_79_p = os.path.join(tdir, "extra_bone_79.fbx.meta")
        with open(extra_79_p, "w", encoding="utf-8", newline="") as wf:
            wf.write(extra_79_txt)
        rc_79, _, err_79, to_79 = _run_cmd_safe(
            ["/usr/bin/python3", "-B", sync_script, "--check", "--model-fbx", m_fbx, "--model-meta", m_meta, "--idle-meta", extra_79_p],
            env=env,
            timeout=15,
        )
        if to_79 or rc_79 != 2:
            fails.append(f"79/78 extra duplicate bone returned rc={rc_79} to={to_79} (expected 2)")
        if "Traceback" in err_79:
            fails.append("79/78 extra duplicate bone leaked raw traceback")

    # BUG-R2-P1: model_fbx with mixamorig:Spine Lcl Translation.y = NaN MUST fail BOTH --check & --sync WITHOUT corrupting disk!
    nan_model_fbx = _build_nan_spine_model_fbx(os.path.join(tdir, "nan_spine_model.fbx"))
    valid_meta_copy = os.path.join(tdir, "valid_meta_for_nan_model.fbx.meta")
    with open(valid_meta_copy, "w", encoding="utf-8", newline="") as wf:
        wf.write(orig_text)
    sha_valid_before = _sha256_file(valid_meta_copy)
    for mode_flag in ("--check", "--sync"):
        rc_nm, _, err_nm, to_nm = _run_cmd_safe(
            ["/usr/bin/python3", "-B", sync_script, mode_flag, "--model-fbx", nan_model_fbx, "--model-meta", m_meta, "--idle-meta", valid_meta_copy],
            env=env,
            timeout=15,
        )
        if to_nm or rc_nm != 2:
            fails.append(f"NaN model_fbx ({mode_flag}) returned rc={rc_nm} to={to_nm} (expected 2)")
        if "Traceback" in err_nm:
            fails.append(f"NaN model_fbx ({mode_flag}) leaked raw traceback")
    if _sha256_file(valid_meta_copy) != sha_valid_before:
        fails.append("CRITICAL BUG-R2-P1: --sync CORRUPTED valid .fbx.meta on disk when model_fbx had Spine.y=NaN!")

    # Direct format_unity_float(NaN/Inf) rejection in isolated repo_root subprocess
    fuf_probe = (
        "import sys; sys.path.insert(0, sys.argv[1]); import sync_authored_idle_metas as sm\n"
        "for v in (float('nan'), float('inf'), float('-inf'), 1e40):\n"
        "    try:\n"
        "        out = sm.format_unity_float(v)\n"
        "        raise SystemExit(f'format_unity_float accepted {v!r} -> {out!r}')\n"
        "    except ValueError:\n"
        "        pass\n"
    )
    rc_fuf, _, err_fuf, to_fuf = _run_cmd_safe(
        ["/usr/bin/python3", "-B", "-c", fuf_probe, os.path.join(repo_root, "BlenderSource", "Scripts")],
        env=env,
        timeout=15,
    )
    if to_fuf or rc_fuf != 0:
        fails.append(f"format_unity_float non-finite guard failed: rc={rc_fuf} to={to_fuf} err={err_fuf.strip()}")

    # CRLF preservation & idempotency
    crlf_p = os.path.join(tdir, "drifted_crlf.fbx.meta")
    drifted = hips_pat.sub(r"\g<1>{x: 0, y: 0.999999, z: 0}", orig_text.replace("\r\n", "\n"), count=1).replace("\n", "\r\n")
    with open(crlf_p, "w", encoding="utf-8", newline="") as wf:
        wf.write(drifted)
    j1 = os.path.join(tdir, "sync1.json")
    j2 = os.path.join(tdir, "sync2.json")
    rc_s1, _, _, to_s1 = _run_cmd_safe(
        ["/usr/bin/python3", "-B", sync_script, "--sync", "--model-fbx", m_fbx, "--model-meta", m_meta, "--idle-meta", crlf_p, "--json-out", j1],
        env=env,
        timeout=15,
    )
    rc_s2, _, _, to_s2 = _run_cmd_safe(
        ["/usr/bin/python3", "-B", sync_script, "--sync", "--model-fbx", m_fbx, "--model-meta", m_meta, "--idle-meta", crlf_p, "--json-out", j2],
        env=env,
        timeout=15,
    )
    if to_s1 or to_s2 or rc_s1 != 0 or rc_s2 != 0:
        fails.append(f"CRLF sync failed: rc1={rc_s1}, rc2={rc_s2}, to=({to_s1},{to_s2})")
    else:
        r1 = json.load(open(j1, "r", encoding="utf-8"))["results"][0]
        r2 = json.load(open(j2, "r", encoding="utf-8"))["results"][0]
        if not r1.get("changed") or r2.get("changed"):
            fails.append(f"Sync idempotency failed: changed1={r1.get('changed')}, changed2={r2.get('changed')}")
        with open(crlf_p, "r", encoding="utf-8", newline="") as rf:
            txt_after = rf.read()
        if "\r\n" not in txt_after or ("\n" in txt_after.replace("\r\n", "")):
            fails.append("sync_authored_idle_metas did not preserve CRLF line endings")

    # Live --check --all --tol-um 5.0 (22/22 OK)
    j_all = os.path.join(tdir, "check_all.json")
    rc_all, _, err_all, to_all = _run_cmd_safe(
        ["/usr/bin/python3", "-B", sync_script, "--check", "--all", "--tol-um", "5.0", "--json-out", j_all],
        env=env,
        timeout=30,
    )
    live_ok_count = 0
    live_max_um = 999.0
    if to_all or rc_all != 0 or not os.path.isfile(j_all):
        fails.append(f"Live --check --all failed (rc={rc_all}, to={to_all}): {err_all.strip()}")
    else:
        rep_all = json.load(open(j_all, "r", encoding="utf-8"))
        res_list = rep_all.get("results", [])
        live_ok_count = sum(1 for r in res_list if r.get("ok"))
        live_max_um = max((float(r.get("max_err_um", 999.0)) for r in res_list), default=999.0)
        if len(res_list) != 22 or live_ok_count != 22:
            fails.append(f"Live --check --all: {live_ok_count}/{len(res_list)} OK (expected 22/22)")

    return Tier5Result(
        test_id="T5_PY_04",
        category="Pipeline-MetaSync",
        title="sync_authored_idle_metas NaN/Dup/Missing/Model-NaN Fail-Closed, CRLF & Live 22/22 Check",
        passed=len(fails) == 0,
        failures=fails,
        metrics={
            "bad_pos_cases_rejected": len(bad_pos_cases),
            "missing_bone_rc": rc77,
            "live_classes_ok": live_ok_count,
            "live_max_err_um": round(live_max_um, 4),
        },
    )


def _eval_t5_py_05(repo_root: str, malformed_specs: List[Dict[str, Any]], bl_data: Dict[str, Any]) -> Tier5Result:
    """BUG-P2 & BUG-R2-P2 regression: v7400/v7500 DoS, depth>64, 32MB zlib bomb RAM cap,
    type-confusion & 1-key curves on BOTH sync_authored_idle_metas & idle_core (repo_root-isolated)."""
    fails: List[str] = list(bl_data.get("fbx_core_fails") or [])
    env = sanitized_system_env()
    scripts_dir = os.path.join(repo_root, "BlenderSource", "Scripts")
    sync_script = os.path.join(scripts_dir, "sync_authored_idle_metas.py")
    m01_fbx = os.path.join(repo_root, CLASSES_MODELS_REL, "Class_01_BioAlquimista.fbx")
    m_meta = m01_fbx + ".meta"
    i_meta = os.path.join(repo_root, HERO_ANIMS_REL, "Idle_Authored_bio_alquimista.fbx.meta")

    # 1. Direct parse_fbx_rig() checks isolated to repo_root/BlenderSource/Scripts + tracemalloc bomb RAM cap
    probe_code = textwrap.dedent(
        """\
        import json, sys, time, tracemalloc
        scripts_dir = sys.argv[1]
        specs = json.loads(sys.argv[2])
        sys.path.insert(0, scripts_dir)
        import sync_authored_idle_metas as sync_mod

        fails = []
        max_dt = 0.0
        max_bomb_mb = 0.0
        for item in specs:
            fname = item["name"]
            fpath = item["path"]
            check_mem = bool(item.get("check_mem", False))
            if check_mem:
                tracemalloc.start()
            t0 = time.monotonic()
            try:
                sync_mod.parse_fbx_rig(fpath, read_anim_curves=True)
                fails.append(f"sync_mod.parse_fbx_rig accepted corrupt FBX {fname}")
            except ValueError:
                dt = time.monotonic() - t0
                max_dt = max(max_dt, dt)
                if dt > 0.5:
                    fails.append(f"sync_mod.parse_fbx_rig slow ({dt:.2f}s) on {fname}")
            except Exception as exc:
                fails.append(f"sync_mod.parse_fbx_rig raised {type(exc).__name__} on {fname}: {exc}")
            finally:
                if check_mem:
                    _, peak_b = tracemalloc.get_traced_memory()
                    tracemalloc.stop()
                    peak_mb = peak_b / (1024.0 * 1024.0)
                    max_bomb_mb = max(max_bomb_mb, peak_mb)
                    if peak_b >= 4 * 1024 * 1024:
                        fails.append(f"sync_mod bomb RAM cap exceeded on {fname}: peak={peak_mb:.2f} MB >= 4.0 MB")
        print(json.dumps({"fails": fails, "max_dt": max_dt, "max_bomb_mb": max_bomb_mb}))
        """
    )
    p_rc, p_out, p_err, p_to = _run_cmd_safe(
        ["/usr/bin/python3", "-B", "-c", probe_code, scripts_dir, json.dumps(malformed_specs)],
        env=env,
        timeout=30,
    )
    max_elapsed = 0.0
    sync_max_bomb_mb = 0.0
    if p_to or p_rc != 0:
        fails.append(f"Isolated sync_mod FBX probe failed: rc={p_rc} to={p_to} err={p_err.strip()[-400:]}")
    else:
        pdata = json.loads(p_out.strip().splitlines()[-1])
        fails.extend(pdata.get("fails") or [])
        max_elapsed = max(max_elapsed, float(pdata.get("max_dt", 0.0)))
        sync_max_bomb_mb = float(pdata.get("max_bomb_mb", 0.0))

    # 2. CLI subprocess checks on sync_authored_idle_metas.py with hard 2.0s timeout
    for item in malformed_specs:
        fname = item["name"]
        fpath = item["path"]
        anim_only = bool(item.get("anim_only", False))
        cli_cmd = (
            ["/usr/bin/python3", "-B", sync_script, "--check", "--model-fbx", m01_fbx, "--model-meta", m_meta, "--idle-meta", i_meta, "--idle-fbx", fpath]
            if anim_only
            else ["/usr/bin/python3", "-B", sync_script, "--check", "--model-fbx", fpath, "--model-meta", m_meta, "--idle-meta", i_meta]
        )
        t1 = time.monotonic()
        c_rc, _, c_err, c_to = _run_cmd_safe(cli_cmd, env=env, timeout=2.0)
        dt_cli = time.monotonic() - t1
        max_elapsed = max(max_elapsed, dt_cli)
        if c_to:
            fails.append(f"CLI {fname}: HUNG ({c_to})!")
        else:
            if c_rc != 2:
                fails.append(f"CLI {fname}: rc={c_rc} (expected 2), stderr={c_err.strip()[-200:]}")
            if "Traceback" in c_err:
                fails.append(f"CLI {fname}: leaked raw traceback")

    return Tier5Result(
        test_id="T5_PY_05",
        category="Pipeline-FBX-DoS",
        title="Binary FBX v7400/v7500 DoS, 32MB Zlib-Bomb Cap, Type-Confusion & 1-Key Curves (Both Parsers)",
        passed=len(fails) == 0,
        failures=fails,
        metrics={
            "malformed_payloads_tested": len(malformed_specs),
            "parsers_tested": 2,
            "max_reject_seconds": round(max_elapsed, 4),
            "sync_bomb_peak_mb": round(sync_max_bomb_mb, 4),
            "idle_core_bomb_peak_mb": bl_data.get("idle_core_max_bomb_mb", 0.0),
        },
    )


def _eval_t5_py_06(repo_root: str, tmp_dir: str, bl_data: Dict[str, Any], threads: int) -> Tier5Result:
    """BUG-P3 & BUG-R2-P3 regression: 25/25 live 08 cibermonge write guards, rig_core repair_character
    metrics/render guard, dict plug-in rejection, symlink loops, source guards & CLI output guards."""
    fails: List[str] = []
    fails.extend(bl_data.get("plugin_fails") or [])
    fails.extend(bl_data.get("rig_guard_fails") or [])
    env = sanitized_system_env()
    scripts_dir = os.path.join(repo_root, "BlenderSource", "Scripts")

    tdir = os.path.join(tmp_dir, "t5_py_06")
    os.makedirs(tdir, exist_ok=True)

    live_08_fbx = os.path.join(repo_root, CLASSES_MODELS_REL, "Class_08_Cibermonge.fbx")
    live_08_imeta = os.path.join(repo_root, HERO_ANIMS_REL, "Idle_Authored_cibermonge.fbx.meta")
    sha_08_fbx_before = _sha256_file(live_08_fbx)
    sha_08_imeta_before = _sha256_file(live_08_imeta)

    sym_fbx = os.path.join(tdir, "harmless_link_1")
    sym_imeta = os.path.join(tdir, "harmless_link_2")
    os.symlink(live_08_fbx, sym_fbx)
    os.symlink(live_08_imeta, sym_imeta)

    c17_bad = os.path.join(repo_root, "BlenderSource", "Characters", "RiggedClasses", "Class_17_TecelaNeon_Rigged.blend")
    c08_bad = os.path.join(repo_root, "BlenderSource", "Characters", "RiggedClasses", "Class_08_Cibermonge_Rigged.blend")
    sym_c17 = os.path.join(tdir, "sym_c17.blend")
    sym_c08 = os.path.join(tdir, "sym_c08.blend")
    os.symlink(c17_bad, sym_c17)
    os.symlink(c08_bad, sym_c08)

    forbidden_sources = [
        "BlenderSource/Characters/RiggedClasses/Class_17_TecelaNeon_Rigged.blend",
        "BlenderSource/Characters/RiggedAll/../RiggedClasses/Class_17_TecelaNeon_Rigged.blend",
        r"BlenderSource\Characters\RiggedClasses\Class_17_TecelaNeon_Rigged.blend",
        "BLENDERsource/CHARACTERS/RIGGEDCLASSES/CLASS_17_TECELANEON_RIGGED.BLEND",
        sym_c17,
        "BlenderSource/Characters/RiggedClasses/Class_08_Cibermonge_Rigged.blend",
        "BlenderSource/Characters/RiggedAll/../RiggedClasses/Class_08_Cibermonge_Rigged.blend",
        r"BlenderSource\Characters\RiggedClasses\Class_08_Cibermonge_Rigged.blend",
        "GAME/ASSETS/RESOURCES/MODELS/CHARACTERS/CLASSES/CLASS_08_CIBERMONGE.FBX",
        "BlenderSource/Characters/9. Cibermonge — Arcano VIII.glb",
        sym_c08,
    ]

    # 1. Run direct Python guard checks isolated strictly to repo_root/BlenderSource/Scripts
    api_probe_cfg = {
        "repo_root": repo_root,
        "tdir": tdir,
        "cib_files": list(CIBERMONGE_FILES_SHA256.keys()),
        "sym_fbx": sym_fbx,
        "sym_imeta": sym_imeta,
        "forbidden_sources": forbidden_sources,
    }
    api_probe_code = textwrap.dedent(
        """\
        import json, os, sys
        scripts_dir = sys.argv[1]
        cfg = json.loads(sys.argv[2])
        sys.path.insert(0, scripts_dir)
        import arcana_pipeline as ap
        import sync_authored_idle_metas as sync_mod

        fails = []
        guarded_25 = 0
        for rel_path in cfg["cib_files"]:
            abs_p = os.path.join(cfg["repo_root"], rel_path)
            for variant in (abs_p, rel_path):
                try:
                    sync_mod.assert_not_excluded_live_write(variant)
                    fails.append(f"sync_mod failed to guard live 08 file: {variant}")
                except PermissionError:
                    pass
            guarded_25 += 1

        for sp in (cfg["sym_fbx"], cfg["sym_imeta"]):
            try:
                sync_mod.assert_not_excluded_live_write(sp)
                fails.append(f"sync_mod failed to block symlink escape: {sp}")
            except PermissionError:
                pass

        for fs in cfg["forbidden_sources"]:
            try:
                ap.assert_source_allowed(fs)
                fails.append(f"assert_source_allowed accepted forbidden source: {fs}")
            except ValueError:
                pass

        try:
            ap.assert_source_allowed("BlenderSource/Characters/RiggedAll/Class_17_TecelaNeon_Rigged.blend")
        except Exception as exc:
            fails.append(f"assert_source_allowed falsely rejected valid RiggedAll/Class_17: {exc}")

        for kw in ("hand_targets_out", "metrics_out", "render_out"):
            for bad_out in (os.path.join(cfg["tdir"], "Class_08_Cibermonge.json"), cfg["sym_fbx"]):
                try:
                    ap.assert_not_excluded("bio_alquimista", **{kw: bad_out})
                    fails.append(f"assert_not_excluded failed to reject {kw}={bad_out}")
                except PermissionError:
                    pass

        print(json.dumps({"fails": fails, "guarded_25": guarded_25}))
        """
    )
    a_rc, a_out, a_err, a_to = _run_cmd_safe(
        ["/usr/bin/python3", "-B", "-c", api_probe_code, scripts_dir, json.dumps(api_probe_cfg)],
        env=env,
        timeout=20,
    )
    guarded_25 = 0
    if a_to or a_rc != 0:
        fails.append(f"Isolated guard API probe failed: rc={a_rc} to={a_to} err={a_err.strip()[-400:]}")
    else:
        adata = json.loads(a_out.strip().splitlines()[-1])
        fails.extend(adata.get("fails") or [])
        guarded_25 = int(adata.get("guarded_25", 0))

    # 2. POSIX Symlink Loop (loop_a -> loop_b -> loop_a): clean Exit 2 + ZERO traceback across all CLIs
    loop_a = os.path.join(tdir, "loop_a.json")
    loop_b = os.path.join(tdir, "loop_b.json")
    os.symlink(loop_b, loop_a)
    os.symlink(loop_a, loop_b)

    # 3. Live CLI refusal tests on sync_authored_idle_metas.py & run_tier5.py
    sync_script = os.path.join(scripts_dir, "sync_authored_idle_metas.py")
    t5_script = os.path.join(scripts_dir, "e2e_character_verification", "run_tier5.py")
    m01_fbx = os.path.join(repo_root, CLASSES_MODELS_REL, "Class_01_BioAlquimista.fbx")
    m01_meta = m01_fbx + ".meta"
    i01_meta = os.path.join(repo_root, HERO_ANIMS_REL, "Idle_Authored_bio_alquimista.fbx.meta")
    cli_py_attacks = [
        ("out_meta_live_08_fbx", [sync_script, "--sync", "--model-fbx", m01_fbx, "--model-meta", m01_meta, "--idle-meta", i01_meta, "--out-meta", live_08_fbx], True),
        ("out_meta_symlink_08", [sync_script, "--sync", "--model-fbx", m01_fbx, "--model-meta", m01_meta, "--idle-meta", i01_meta, "--out-meta", sym_fbx], True),
        ("json_out_live_08_meta", [sync_script, "--check", "--class", "sucateiro", "--json-out", live_08_imeta], True),
        ("json_out_symlink_08", [sync_script, "--check", "--class", "sucateiro", "--json-out", sym_imeta], True),
        ("sync_symlink_loop", [sync_script, "--check", "--class", "bio_alquimista", "--json-out", loop_a], False),
        ("tier5_symlink_loop", [t5_script, "--repo-root", repo_root, "--json-out", loop_a], False),
    ]
    for tag, cli_args, require_perm_msg in cli_py_attacks:
        rc, _, err_s, to_err = _run_cmd_safe(["/usr/bin/python3", "-B"] + cli_args, env=env, timeout=15)
        if to_err or rc != 2:
            fails.append(f"CLI guard {tag}: rc={rc} to={to_err} (expected 2), stderr={err_s.strip()[-250:]}")
        if "Traceback" in err_s:
            fails.append(f"CLI guard {tag}: leaked raw traceback")
        if require_perm_msg and not any(tok in err_s.upper() for tok in ("FORBIDDEN", "PERMISSION", "EXCLUDED")):
            fails.append(f"CLI guard {tag}: missing FORBIDDEN/PERMISSION/EXCLUDED message in stderr: {err_s.strip()[-200:]}")
    if _sha256_file(live_08_fbx) != sha_08_fbx_before or _sha256_file(live_08_imeta) != sha_08_imeta_before:
        fails.append("CRITICAL: live 08 cibermonge file mutated during guard test!")

    # 4. Live Blender CLI output-guard & symlink-loop checks for author_unarmed_personality_idles & fix_character_face_and_cloth_rig
    author_script = os.path.join(scripts_dir, "author_unarmed_personality_idles.py")
    fix_script = os.path.join(scripts_dir, "fix_character_face_and_cloth_rig.py")
    blender_cli_attacks = [
        ("author_hand_targets_08", [author_script, "--", "--only", "bio_alquimista", "--model-fbx", m01_fbx, "--out-fbx", os.path.join(tdir, "a.fbx"), "--hand-targets-out", os.path.join(tdir, "Class_08_Cibermonge.json")], True),
        ("fix_metrics_08", [fix_script, "--", "--target", "bio_alquimista", "--metrics-out", os.path.join(tdir, "Class_08_Cibermonge.json")], True),
        ("fix_render_08", [fix_script, "--", "--target", "bio_alquimista", "--render", os.path.join(tdir, "cibermonge_sheet.png")], True),
        ("author_symlink_loop", [author_script, "--", "--only", "bio_alquimista", "--model-fbx", m01_fbx, "--out-fbx", os.path.join(tdir, "b.fbx"), "--hand-targets-out", loop_a], False),
        ("fix_symlink_loop", [fix_script, "--", "--target", "bio_alquimista", "--metrics-out", loop_a], False),
    ]
    for tag, b_args, require_perm_msg in blender_cli_attacks:
        rc, _, err_s, to_err = _run_cmd_safe(
            [BLENDER_BIN, "--background", "--factory-startup", "-t", str(threads), "--python"] + b_args,
            env=env,
            timeout=30,
        )
        if to_err or rc != 2:
            fails.append(f"Blender CLI guard {tag}: rc={rc} to={to_err} (expected 2), stderr={err_s.strip()[-300:]}")
        if "Traceback" in err_s:
            fails.append(f"Blender CLI guard {tag}: leaked raw traceback")
        if require_perm_msg and not any(tok in err_s.upper() for tok in ("FORBIDDEN", "PERMISSION", "EXCLUDED")):
            fails.append(f"Blender CLI guard {tag}: missing FORBIDDEN/PERMISSION/EXCLUDED message in stderr: {err_s.strip()[-250:]}")

    return Tier5Result(
        test_id="T5_PY_06",
        category="Pipeline-Exclusions",
        title="Live 25/25 08-Cibermonge Write Guards, rig_core Guard, Dict Plug-In & Symlink-Loop Guards",
        passed=len(fails) == 0,
        failures=fails,
        metrics={
            "live_cibermonge_files_guarded": guarded_25,
            "forbidden_sources_blocked": len(forbidden_sources),
            "cli_attacks_blocked": len(cli_py_attacks) + len(blender_cli_attacks),
        },
    )


def _eval_t5_py_07(repo_root: str, tmp_dir: str, threads: int) -> Tier5Result:
    """BUG-P4 regression: author_unarmed_personality_idles refuses corrupt/non-dict/empty/dir --hand-targets-out,
    preserves bytes, and never creates out_fbx."""
    fails: List[str] = []
    env = sanitized_system_env()
    tdir = os.path.join(tmp_dir, "t5_py_07")
    os.makedirs(tdir, exist_ok=True)
    author_script = os.path.join(repo_root, "BlenderSource", "Scripts", "author_unarmed_personality_idles.py")
    m01_fbx = os.path.join(repo_root, CLASSES_MODELS_REL, "Class_01_BioAlquimista.fbx")

    cases: List[Tuple[str, Optional[str]]] = [
        ("corrupt_truncated.json", '{"sucateiro": {"clip_name": "Idle_Authored_sucateiro"}, "luminar": {"clip_name": '),
        ("non_dict_array.json", "[]"),
        ("non_dict_int.json", "123"),
        ("non_dict_null.json", "null"),
        ("empty_file.json", ""),
        ("existing_dir_target", None),  # directory case
    ]
    preserved_ok = 0
    for fname, content in cases:
        jpath = os.path.join(tdir, fname)
        if content is None:
            os.makedirs(jpath, exist_ok=True)
            sha_before = None
        else:
            with open(jpath, "w", encoding="utf-8") as wf:
                wf.write(content)
            sha_before = _sha256_file(jpath)

        out_fbx = os.path.join(tdir, f"should_not_exist_{fname}.fbx")
        rc, _, err_s, to_err = _run_cmd_safe(
            [
                BLENDER_BIN, "--background", "--factory-startup", "-t", str(threads),
                "--python", author_script, "--",
                "--only", "bio_alquimista",
                "--model-fbx", m01_fbx,
                "--out-fbx", out_fbx,
                "--hand-targets-out", jpath,
            ],
            env=env,
            timeout=30,
        )
        case_ok = True
        if to_err or rc != 2:
            fails.append(f"{fname}: rc={rc} to={to_err} (expected 2)")
            case_ok = False
        if os.path.exists(out_fbx):
            fails.append(f"{fname}: out_fbx was unexpectedly created at {out_fbx}!")
            case_ok = False
        if content is None:
            if not os.path.isdir(jpath):
                fails.append(f"{fname}: existing directory was removed/altered!")
                case_ok = False
        else:
            if _sha256_file(jpath) != sha_before:
                fails.append(f"{fname}: existing file was OVERWRITTEN/WIPED!")
                case_ok = False
        if "Traceback" in err_s:
            fails.append(f"{fname}: leaked raw Python traceback")
            case_ok = False
        if case_ok:
            preserved_ok += 1

    return Tier5Result(
        test_id="T5_PY_07",
        category="Pipeline-JSON",
        title="author_unarmed_personality_idles Corrupt/Non-Dict/Empty/Dir --hand-targets-out Refusal",
        passed=len(fails) == 0,
        failures=fails,
        metrics={"cases_preserved_byte_for_byte": preserved_ok, "cases_total": len(cases)},
    )


def _eval_t5_py_08(bl_data: Dict[str, Any]) -> Tier5Result:
    fails = list(bl_data.get("ik_fails") or [])
    return Tier5Result(
        test_id="T5_PY_08",
        category="Pipeline-IK",
        title="idle_core.solve_two_bone_world() NaN/Inf/Subnormal/Overflow Validation & Accuracy",
        passed=len(fails) == 0,
        failures=fails,
        metrics={"ik_cases_checked": bl_data.get("ik_cases_checked", 0)},
    )


def _eval_t5_py_09(repo_root: str, tmp_dir: str, bl_data: Dict[str, Any], threads: int) -> Tier5Result:
    fails: List[str] = []
    fails.extend(bl_data.get("profile_fails") or [])
    fails.extend(bl_data.get("meta_reset_fails") or [])

    # Run lightweight Cycles off-sample locked-seed determinism floor check
    env = sanitized_system_env()
    c_script = os.path.join(tmp_dir, "t5_cycles_worker.py")
    c_cfg = os.path.join(tmp_dir, "t5_cycles_cfg.json")
    c_out = os.path.join(tmp_dir, "t5_cycles_out.json")
    c_rdir = os.path.join(tmp_dir, "t5_cycles_renders")
    with open(c_script, "w", encoding="utf-8") as wf:
        wf.write(BLENDER_T5_CYCLES_SCRIPT)

    sentinels = []
    for cid in ("bio_alquimista", "espectro_fase"):
        spec = next(c for c in TARGET_21_CLASSES if c.class_id == cid)
        sentinels.append(
            {
                "class_id": spec.class_id,
                "model_fbx": os.path.join(repo_root, CLASSES_MODELS_REL, f"{spec.model_stem}.fbx"),
                "idle_fbx": os.path.join(repo_root, HERO_ANIMS_REL, f"{spec.idle_stem}.fbx"),
                "albedo_png": os.path.join(repo_root, CLASSES_TEX_REL, f"{spec.model_stem}_albedo.png"),
            }
        )
    with open(c_cfg, "w", encoding="utf-8") as wf:
        json.dump({"threads": threads, "render_dir": c_rdir, "sentinels": sentinels}, wf)

    c_timeout = 300 if threads == 1 else 240
    c_rc, c_out_s, c_err_s, c_to = _run_cmd_safe(
        [BLENDER_BIN, "--background", "--factory-startup", "-t", str(threads), "--python", c_script, "--", "--config", c_cfg, "--out", c_out],
        env=env,
        timeout=c_timeout,
    )
    cycles_metrics: Dict[str, Any] = {}
    if c_to is not None:
        fails.append(f"Cycles determinism worker {c_to} (threads={threads})")
    elif c_rc != 0 or not os.path.isfile(c_out):
        fails.append(f"Cycles determinism worker failed (rc={c_rc}): {(c_out_s + c_err_s)[-800:]}")
    else:
        cdata = json.load(open(c_out, "r", encoding="utf-8"))
        got_sents = cdata.get("sentinels") or []
        if len(got_sents) != len(sentinels):
            fails.append(f"Cycles determinism returned {len(got_sents)} sentinels (expected {len(sentinels)})")
        for s in got_sents:
            cid = s.get("class_id", "unknown")
            s_nums = (
                "determinism_f1_max_rgb_diff",
                "determinism_f1_alpha_xor",
                "offsample_xor_34_102",
                "offsample_xor_102_170",
            )
            bad_s = [k for k in s_nums if not _is_finite_num(s.get(k))]
            if bad_s:
                fails.append(f"{cid}: non-finite Cycles sentinel metrics {bad_s}")
                continue
            det_rgb = float(s["determinism_f1_max_rgb_diff"])
            det_xor = float(s["determinism_f1_alpha_xor"])
            xor1 = float(s["offsample_xor_34_102"])
            xor2 = float(s["offsample_xor_102_170"])

            if det_rgb != 0.0 or det_xor != 0.0:
                fails.append(
                    f"{cid}: locked-seed determinism floor broken (rgb={det_rgb}, xor={det_xor})"
                )
            if max(xor1, xor2) < 0.008:
                fails.append(
                    f"{cid}: off-sample motion too low (xor34_102={xor1}, xor102_170={xor2})"
                )
            tiles = s.get("tiles") or {}
            if len(tiles) != 6:
                fails.append(f"{cid}: expected 6 off-sample tiles, got {len(tiles)}")
            min_ciou = 1.0
            max_ft = 0.0
            for tkey, tm in tiles.items():
                if not isinstance(tm, dict) or not all(
                    _is_finite_num(tm.get(k)) for k in ("pink_frac", "foot_err_mm", "cx", "centroid_lr_iou")
                ):
                    fails.append(f"{cid} {tkey}: non-finite tile metrics")
                    continue
                pf = float(tm["pink_frac"])
                ft = float(tm["foot_err_mm"])
                cx = float(tm["cx"])
                ciou = float(tm["centroid_lr_iou"])
                min_ciou = min(min_ciou, ciou)
                max_ft = max(max_ft, abs(ft))
                if pf > 0.0:
                    fails.append(f"{cid} {tkey}: pink_frac={pf} > 0")
                if abs(ft) > 18.0:
                    fails.append(f"{cid} {tkey}: |foot_err|={ft} mm > 18 mm")
                if abs(cx - 0.50) > 0.04:
                    fails.append(f"{cid} {tkey}: off-center cx={cx} (|cx-0.5| > 0.04)")
                if ciou < 0.72:
                    fails.append(f"{cid} {tkey}: centroid_lr_iou={ciou} < 0.72")
            cycles_metrics[cid] = {
                "f1_det_rgb_diff": det_rgb,
                "f1_det_xor": det_xor,
                "xor_34_102": xor1,
                "xor_102_170": xor2,
                "min_centroid_iou": round(min_ciou, 4),
                "max_abs_foot_err_mm": round(max_ft, 2),
            }

    return Tier5Result(
        test_id="T5_PY_09",
        category="Pipeline-Contracts-Visual",
        title="discover_rig_profiles, Meta-Reset CRLF/Symlink & Cycles Locked-Seed Off-Sample Determinism",
        passed=len(fails) == 0,
        failures=fails,
        metrics={
            "profiles_discovered": bl_data.get("profiles_discovered", 0),
            "blend_sources_out_blend_none": bl_data.get("blend_sources_count", 0),
            "cycles_sentinels": cycles_metrics,
        },
    )


def parse_args(argv: List[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="PlanetExplorer Standalone White-Box Tier 5 Adversarial Regression Suite (15 Tests)."
    )
    parser.add_argument(
        "--json-out",
        default="",
        help="Optional structured JSON report output path (MUST resolve strictly outside repo root & .agents/teamwork/).",
    )
    parser.add_argument(
        "--threads",
        type=int,
        choices=(1, 2),
        default=1,
        help="Blender CPU thread count (1 for parallel waves, 2 when solo; default: 1).",
    )
    parser.add_argument(
        "--repo-root",
        default="",
        help="Repository root directory (defaults to auto-detected PlanetExplorer root).",
    )
    return parser.parse_args(argv)


def main(argv: List[str]) -> int:
    t_start = time.time()
    try:
        args = parse_args(argv)
    except SystemExit as exc:
        return int(exc.code) if isinstance(exc.code, int) else 2

    try:
        repo_root = (
            Path(args.repo_root).expanduser().resolve()
            if args.repo_root
            else Path(_auto_detect_repo_root()).resolve()
        )
    except (ValueError, OSError, RuntimeError) as exc:
        print(f"[ERROR] Invalid --repo-root '{args.repo_root}': {exc}", file=sys.stderr)
        return 2
    if not (repo_root / "Game" / "Assets").is_dir() or not (repo_root / "BlenderSource").is_dir():
        print(f"[ERROR] Invalid --repo-root '{repo_root}': missing Game/Assets or BlenderSource", file=sys.stderr)
        return 2

    json_out_path: Optional[Path] = None
    try:
        if args.json_out:
            json_out_path = validate_safe_output_path(args.json_out, "--json-out", repo_root)
            if json_out_path.exists() and json_out_path.is_dir():
                raise ValueError(f"--json-out '{args.json_out}' points to an existing directory, not a file")
            json_out_path.parent.mkdir(parents=True, exist_ok=True)
    except (ValueError, OSError, RuntimeError) as exc:
        print(f"[ERROR] {exc}", file=sys.stderr)
        return 2

    tmp_base = os.environ.get("TMPDIR") or "/tmp"
    tmp_dir = tempfile.mkdtemp(prefix="teamwork_t5.", dir=tmp_base)
    os.chmod(tmp_dir, 0o700)

    print("=" * 88)
    print("PlanetExplorer — Standalone White-Box Tier 5 Adversarial Regression Suite (15 Tests)")
    print("=" * 88)
    print(f"Repo root : {repo_root}")
    print(f"Threads   : {args.threads}")
    print("-" * 88, flush=True)

    results: List[Tier5Result] = []
    try:
        repo_str = str(repo_root)

        # ---- 1. Run Live .NET 8 Tier 5 C# Inspector (T5_CS_01..T5_CS_06) ----
        t0 = time.time()
        print(">>> Running .NET 8 / C# 9.0 White-Box Harness (T5_CS_01..06) ...", flush=True)
        dn = _run_dotnet_tier5(repo_str, tmp_dir)
        dn_dt = time.time() - t0
        cs_hands: Dict[str, Any] = {}

        if not dn.get("ok"):
            err = dn.get("error", "dotnet harness failed")
            for tid in ("T5_CS_01", "T5_CS_02", "T5_CS_03", "T5_CS_04", "T5_CS_05", "T5_CS_06"):
                results.append(Tier5Result(tid, "Unity-CSharp", f"C# White-Box {tid}", False, [err]))
        else:
            cdata = dn["data"]
            cs_hands = cdata["T5_CS_05"].get("catalog_hands") or {}

            # Augment T5_CS_05 with 7-vector HandTargets JSON <-> compiled C# parity
            t5_cs_05_fails = list(cdata["T5_CS_05"].get("failures") or [])
            t5_cs_05_met = dict(cdata["T5_CS_05"].get("metrics") or {})
            try:
                j_hands = _load_hand_targets_jsons(repo_str)
                max_j_diff = 0.0
                for cid in TARGET_21_IDS:
                    jh = j_hands.get(cid)
                    ch = cs_hands.get(cid)
                    if not isinstance(jh, dict) or not isinstance(ch, dict):
                        t5_cs_05_fails.append(f"{cid}: missing in HandTargets JSON or C# catalog")
                        continue
                    for vk in ("r_hand_pos", "r_hand_up", "r_hand_fwd", "blade_dir", "l_hand_pos", "l_hand_up", "l_hand_fwd"):
                        jv = _finite_vec3(jh.get(vk))
                        cv = _finite_vec3(ch.get(vk))
                        if jv is None or cv is None:
                            t5_cs_05_fails.append(f"{cid}.{vk}: missing or non-finite vector in JSON/C#")
                            continue
                        diffs = [abs(a - b) for a, b in zip(jv, cv)]
                        if not all(math.isfinite(x) for x in diffs):
                            t5_cs_05_fails.append(f"{cid}.{vk}: non-finite JSON<->C# diff")
                            continue
                        d = max(diffs)
                        max_j_diff = max(max_j_diff, d)
                        if d > 0.0001:
                            t5_cs_05_fails.append(f"{cid}.{vk}: JSON<->C# diff={d:.6f} > 0.0001")
                t5_cs_05_met["hand_targets_json_cs_max_diff"] = round(max_j_diff, 8)
            except Exception as exc:
                t5_cs_05_fails.append(f"HandTargets JSON check error: {exc}")

            # Augment T5_CS_06 with zero-cibermonge occurrence check & 18-file frozen SHA-256 verification
            t5_cs_06_fails = list(cdata["T5_CS_06"].get("failures") or [])
            t5_cs_06_met = dict(cdata["T5_CS_06"].get("metrics") or {})
            cib_re = re.compile(r"cibermonge", re.IGNORECASE)
            cls08_re = re.compile(r"Class_08_Cibermonge", re.IGNORECASE)
            # Zero occurrences (code AND comments!) on Driver, Stage, Tests
            for zero_rel in (
                "Game/Assets/Scripts/Presentation/CharacterIdlePersonalityDriver.cs",
                "Game/Assets/Scripts/Presentation/UI/Hero3DInspectionStage.cs",
                "Game/Assets/Tests/EditMode/CharacterIdlePersonalityTests.cs",
            ):
                raw_txt = open(os.path.join(repo_str, zero_rel), "r", encoding="utf-8").read()
                if cib_re.search(raw_txt):
                    t5_cs_06_fails.append(f"Forbidden 'cibermonge' substring found in {zero_rel}!")
            # Exact code-only counts across all 9 C# files
            for rel_cs, exp in CIBERMONGE_CSHARP_OCCURRENCE_COUNTS.items():
                code_only = strip_cs_comments(open(os.path.join(repo_str, rel_cs), "r", encoding="utf-8").read())
                gc = len(cib_re.findall(code_only))
                g8 = len(cls08_re.findall(code_only))
                if gc != exp["cibermonge_code"] or g8 != exp["class_08_cibermonge_code"]:
                    t5_cs_06_fails.append(f"Occurrence mismatch in {rel_cs}: got ({gc},{g8}) != ({exp['cibermonge_code']},{exp['class_08_cibermonge_code']})")
            # All 18 frozen Tier 1-4 files cryptographic SHA-256 verification
            frozen_ok = 0
            for frel, want_sha in FROZEN_18_E2E_FILES_SHA256.items():
                fp = os.path.join(repo_str, frel)
                if not os.path.isfile(fp):
                    t5_cs_06_fails.append(f"Missing frozen Tier 1-4 file: {frel}")
                    continue
                got_sha = _sha256_file(fp)
                if got_sha != want_sha:
                    t5_cs_06_fails.append(f"TAMPERED frozen Tier 1-4 file {frel}: {got_sha[:12]} != {want_sha[:12]}")
                else:
                    frozen_ok += 1
            t5_cs_06_met["frozen_18_files_intact"] = frozen_ok

            cs_specs = [
                ("T5_CS_01", "Unity-Driver-IEEE754", "Driver IEEE-754 NaN/Inf/Negative/MaxValue & Post-Poison Recovery Torture", cdata["T5_CS_01"]["failures"], cdata["T5_CS_01"]["metrics"]),
                ("T5_CS_02", "Unity-Driver-Configure", "Driver Configure() Reuse Reset (Diagnostics, Weapon Restore, ActiveCarry, _wroteLast)", cdata["T5_CS_02"]["failures"], cdata["T5_CS_02"]["metrics"]),
                ("T5_CS_03", "Unity-Catalog-Moods", "All-42 Target Primary + Fallback Moods Expanded Weapon & Levitation Hygiene", cdata["T5_CS_03"]["failures"], cdata["T5_CS_03"]["metrics"]),
                ("T5_CS_04", "Unity-Carousel-Torture", "Rapid 34-Profile Carousel Torture (394 Shared-Driver & 268 Persistent-Stage Switches)", cdata["T5_CS_04"]["failures"], cdata["T5_CS_04"]["metrics"]),
                ("T5_CS_05", "Unity-EditMode-Parity", "Dynamic Reflection Execution of All Pure EditMode Tests + 7-Vector HandTargets JSON Parity", t5_cs_05_fails, t5_cs_05_met),
                ("T5_CS_06", "Unity-Catalog-Immut", "Catalog Lookup Boundaries, CloneShallow(), AuthoredIdsWithWeapon==11 & Frozen 18-File Guard", t5_cs_06_fails, t5_cs_06_met),
            ]
            for tid, cat, title, fls, met in cs_specs:
                results.append(Tier5Result(tid, cat, title, len(fls) == 0, list(fls), dict(met)))

        for r in results:
            tag = "PASS" if r.passed else "FAIL"
            print(f"  [{tag}] {r.test_id} [{r.category}] {r.title}")
            for fl in r.failures[:6]:
                print(f"         -> {fl}")
        print(f"<<< C# White-Box Block finished in {dn_dt:.1f}s\n", flush=True)

        # ---- 2. Stage Malformed FBXs & Run Shared Headless Blender Extractor ----
        malformed_specs = _build_malformed_fbx_suite(tmp_dir)
        t1 = time.time()
        bl_timeout = 720 if args.threads == 1 else 480
        print(
            f">>> Running Shared Headless Blender 4.0.2 Extractor "
            f"(4,284 Deformed Frames + IK + Plug-ins, threads={args.threads}, timeout={bl_timeout}s) ...",
            flush=True,
        )
        bl_script = os.path.join(tmp_dir, "t5_blender_extract.py")
        bl_cfg = os.path.join(tmp_dir, "t5_blender_cfg.json")
        bl_out = os.path.join(tmp_dir, "t5_blender_out.json")
        with open(bl_script, "w", encoding="utf-8") as wf:
            wf.write(BLENDER_T5_EXTRACT_SCRIPT)

        jobs = []
        for spec in ALL_22_CLASSES:
            jobs.append(
                {
                    "class_id": spec.class_id,
                    "is_target": not spec.excluded,
                    "model_fbx": os.path.join(repo_str, CLASSES_MODELS_REL, f"{spec.model_stem}.fbx"),
                    "idle_fbx": os.path.join(repo_str, HERO_ANIMS_REL, f"{spec.idle_stem}.fbx"),
                }
            )
        with open(bl_cfg, "w", encoding="utf-8") as wf:
            json.dump(
                {
                    "repo_root": repo_str,
                    "tmp_dir": tmp_dir,
                    "jobs": jobs,
                    "malformed_fbx_specs": malformed_specs,
                },
                wf,
            )

        env = sanitized_system_env()
        bl_rc, bl_out_s, bl_err_s, bl_to = _run_cmd_safe(
            [BLENDER_BIN, "--background", "--factory-startup", "-t", str(args.threads), "--python", bl_script, "--", "--config", bl_cfg, "--out", bl_out],
            env=env,
            timeout=bl_timeout,
        )
        bl_dt = time.time() - t1
        if bl_to is not None:
            timeout_msg = f"Blender extractor {bl_to} (threads={args.threads})"
            bl_data: Dict[str, Any] = {
                "extract_errors": [timeout_msg],
                "ik_fails": [timeout_msg],
                "fbx_core_fails": [timeout_msg],
                "plugin_fails": [timeout_msg],
                "rig_guard_fails": [timeout_msg],
                "profile_fails": [timeout_msg],
                "meta_reset_fails": [timeout_msg],
            }
        elif bl_rc != 0 or not os.path.isfile(bl_out):
            crash_msg = f"Blender extractor failed (rc={bl_rc}): {(bl_out_s + bl_err_s)[-1200:]}"
            bl_data = {
                "extract_errors": [crash_msg],
                "ik_fails": ["Blender extractor crashed"],
                "fbx_core_fails": ["Blender extractor crashed"],
                "plugin_fails": ["Blender extractor crashed"],
                "rig_guard_fails": ["Blender extractor crashed"],
                "profile_fails": ["Blender extractor crashed"],
                "meta_reset_fails": ["Blender extractor crashed"],
            }
        else:
            with open(bl_out, "r", encoding="utf-8") as rf:
                bl_data = json.load(rf)
        print(f"<<< Blender Extractor finished in {bl_dt:.1f}s", flush=True)

        # ---- 3. Evaluate T5_PY_01..T5_PY_09 ----
        print(">>> Running Python/Blender White-Box Tests (T5_PY_01..09) ...", flush=True)
        py_results = [
            _eval_t5_py_01(bl_data),
            _eval_t5_py_02(bl_data),
            _eval_t5_py_03(repo_str, bl_data, cs_hands),
            _eval_t5_py_04(repo_str, tmp_dir),
            _eval_t5_py_05(repo_str, malformed_specs, bl_data),
            _eval_t5_py_06(repo_str, tmp_dir, bl_data, args.threads),
            _eval_t5_py_07(repo_str, tmp_dir, args.threads),
            _eval_t5_py_08(bl_data),
            _eval_t5_py_09(repo_str, tmp_dir, bl_data, args.threads),
        ]
        for r in py_results:
            tag = "PASS" if r.passed else "FAIL"
            print(f"  [{tag}] {r.test_id} [{r.category}] {r.title}")
            for fl in r.failures[:6]:
                print(f"         -> {fl}")
        results.extend(py_results)

        total = len(results)
        passed = sum(1 for r in results if r.passed)
        failed = total - passed
        elapsed = time.time() - t_start

        print("\n" + "=" * 88)
        print("TIER 5 WHITE-BOX ADVERSARIAL SUMMARY")
        print("=" * 88)
        cs_pass = sum(1 for r in results if r.test_id.startswith("T5_CS_") and r.passed)
        py_pass = sum(1 for r in results if r.test_id.startswith("T5_PY_") and r.passed)
        print(f"  C# / Unity White-Box : {cs_pass:>2}/6  PASSED")
        print(f"  Python / Blender     : {py_pass:>2}/9  PASSED")
        print("-" * 88)
        overall = "PASS" if (failed == 0 and total == 15) else "FAIL"
        print(f"OVERALL: {overall} — {passed}/{total} Tier 5 tests passed ({failed} failed) in {elapsed:.1f}s")
        print("=" * 88)

        if json_out_path:
            payload = {
                "repo_root": repo_str,
                "tier": 5,
                "threads": args.threads,
                "elapsed_seconds": round(elapsed, 2),
                "overall_passed": (failed == 0 and total == 15),
                "counts": {
                    "total": total,
                    "passed": passed,
                    "failed": failed,
                    "csharp_passed": cs_pass,
                    "python_blender_passed": py_pass,
                },
                "results": [r.to_dict() for r in results],
            }
            with open(json_out_path, "w", encoding="utf-8") as wf:
                json.dump(payload, wf, indent=2)
            print(f"Structured JSON report written to: {json_out_path}")

        return 0 if (failed == 0 and total == 15) else 1
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
