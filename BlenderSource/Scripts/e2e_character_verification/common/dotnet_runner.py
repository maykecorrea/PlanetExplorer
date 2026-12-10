"""Stages a /tmp .NET 8 / C# 9.0 workspace, compiles PlanetDiscover.Core + real Presentation/Tests, runs E2EInspector, and cleans up."""

import json
import os
import shutil
import subprocess
import tempfile
from typing import Any, Dict, List

DOTNET_BIN = "/usr/lib/dotnet/dotnet"

REAL_PRESENTATION_FILES: List[str] = [
    "Game/Assets/Scripts/Presentation/CharacterIdlePersonalityCatalog.cs",
    "Game/Assets/Scripts/Presentation/CharacterIdlePersonalityDriver.cs",
    "Game/Assets/Scripts/Presentation/UI/Hero3DInspectionStage.cs",
    "Game/Assets/Scripts/Presentation/CharacterWeaponAttachmentController.cs",
    "Game/Assets/Scripts/Presentation/CharacterActionProfileCatalog.cs",
    "Game/Assets/Scripts/Presentation/SplitSkillChoreographyCatalog.cs",
    "Game/Assets/Scripts/Presentation/WeaponMotionStyleCatalog.cs",
    "Game/Assets/Scripts/Presentation/Interaction/InteractableVisualGuard.cs",
    "Game/Assets/Scripts/Presentation/Loading/FrameTag.cs",
]

REAL_TEST_FILES: List[str] = [
    "Game/Assets/Tests/EditMode/CharacterIdlePersonalityTests.cs",
    "Game/Assets/Tests/EditMode/HeroAuthoredBatchTests.cs",
    "Game/Assets/Tests/EditMode/HeroAuthoredPoseTests.cs",
    "Game/Assets/Tests/EditMode/Weapons3DAndSixTierEquipmentTests.cs",
    "Game/Assets/Tests/EditMode/InteractableVisualGuardTests.cs",
]


def _xml_escape(s: str) -> str:
    return (
        s.replace("&", "&amp;")
        .replace("<", "&lt;")
        .replace(">", "&gt;")
        .replace('"', "&quot;")
    )


def run_dotnet_inspection(repo_root: str) -> Dict[str, Any]:
    """Compile Core + Harness in a /tmp sandbox, run E2EInspector, and delete /tmp sandbox in finally."""
    repo_root = os.path.abspath(repo_root)
    harness_src_dir = os.path.abspath(
        os.path.join(os.path.dirname(__file__), "..", "dotnet_harness")
    )
    dotnet_bin = DOTNET_BIN if os.path.isfile(DOTNET_BIN) else (shutil.which("dotnet") or "dotnet")

    tmp_dir = tempfile.mkdtemp(prefix="e2e_dotnet_")
    os.chmod(tmp_dir, 0o700)

    try:
        core_dir = os.path.join(tmp_dir, "core")
        harness_dir = os.path.join(tmp_dir, "harness")
        os.makedirs(core_dir, exist_ok=True)
        os.makedirs(harness_dir, exist_ok=True)

        core_glob = _xml_escape(os.path.join(repo_root, "Game", "Assets", "Scripts", "Core", "**", "*.cs"))
        core_csproj = os.path.join(core_dir, "PlanetDiscover.Core.csproj")
        with open(core_csproj, "w", encoding="utf-8") as f:
            f.write(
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
            full = os.path.join(repo_root, rel)
            include_lines.append(f'    <Compile Include="{_xml_escape(full)}" />')
        for stub in ("UnityStubs.cs", "NUnitStubs.cs", "PresentationStubs.cs", "E2EInspector.cs"):
            full = os.path.join(harness_src_dir, stub)
            include_lines.append(f'    <Compile Include="{_xml_escape(full)}" />')

        harness_csproj = os.path.join(harness_dir, "Harness.csproj")
        with open(harness_csproj, "w", encoding="utf-8") as f:
            f.write(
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

        from . import sanitized_system_env
        env = sanitized_system_env()
        env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
        env["DOTNET_NOLOGO"] = "1"
        env["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1"

        # 1. Build Core independently so we record Core compile health distinctly
        try:
            core_build = subprocess.run(
                [dotnet_bin, "build", core_csproj, "-c", "Release", "--nologo", "-v", "minimal"],
                capture_output=True,
                text=True,
                env=env,
                timeout=180,
            )
            core_ok = core_build.returncode == 0
            core_out = (core_build.stdout + "\n" + core_build.stderr).strip()[-3000:]
        except subprocess.TimeoutExpired as exc:
            core_ok = False
            core_out = f"dotnet Core build timed out: {exc}"

        # 2. Build Harness (Presentation + Tests + Stubs + E2EInspector)
        try:
            harness_build = subprocess.run(
                [dotnet_bin, "build", harness_csproj, "-c", "Release", "--nologo", "-v", "minimal"],
                capture_output=True,
                text=True,
                env=env,
                timeout=180,
            )
            harness_ok = harness_build.returncode == 0
            harness_out = (harness_build.stdout + "\n" + harness_build.stderr).strip()[-3000:]
        except subprocess.TimeoutExpired as exc:
            harness_ok = False
            harness_out = f"dotnet Harness build timed out: {exc}"

        report: Dict[str, Any] = {
            "core_compile_ok": core_ok,
            "core_build_output": core_out,
            "harness_compile_ok": harness_ok,
            "harness_build_output": harness_out,
            "exec_ok": False,
            "exec_error": "",
            "data": {},
        }

        if not (core_ok and harness_ok):
            return report

        dll_path = os.path.join(harness_dir, "bin", "Release", "net8.0", "Harness.dll")
        json_out = os.path.join(tmp_dir, "csharp_report.json")
        try:
            run_proc = subprocess.run(
                [dotnet_bin, dll_path, "--repo", repo_root, "--json-out", json_out],
                capture_output=True,
                text=True,
                env=env,
                timeout=120,
            )
        except subprocess.TimeoutExpired as exc:
            report["exec_error"] = f"Harness.dll execution timed out: {exc}"
            return report

        if run_proc.returncode != 0 or not os.path.isfile(json_out):
            report["exec_error"] = (run_proc.stdout + "\n" + run_proc.stderr).strip()[-3000:]
            return report

        with open(json_out, "r", encoding="utf-8") as f:
            report["data"] = json.load(f)
        report["exec_ok"] = True
        return report
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)
