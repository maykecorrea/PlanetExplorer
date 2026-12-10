"""Common opaque-box verification modules for the PlanetExplorer 21-Arcano E2E suite."""

import os
from pathlib import Path
import sys
from typing import Dict, Mapping, Optional

sys.dont_write_bytecode = True
os.environ.setdefault("PYTHONDONTWRITEBYTECODE", "1")


def sanitized_system_env(base_env: Optional[Mapping[str, str]] = None) -> Dict[str, str]:
    """Return an environment stripped of pyenv/virtualenv overrides so /usr/bin/python3 & /usr/bin/blender stay clean."""
    env = dict(os.environ if base_env is None else base_env)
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


def is_within(child: Path, parent: Path) -> bool:
    """Return True if resolved child path is equal to or inside resolved parent path."""
    try:
        child.resolve(strict=False).relative_to(parent.resolve(strict=False))
        return True
    except ValueError:
        return False


def validate_safe_output_path(path_str: str, flag_name: str, repo_root: Path) -> Path:
    """Resolve output path (including dangling symlinks) and block repo root or .agents/teamwork/."""
    p = Path(path_str).expanduser()
    # Python 3.12 resolve(strict=False) resolves ALL symlinks including dangling symlinks.
    resolved = p.resolve(strict=False)
    parts_lower = [part.lower() for part in resolved.parts]
    for i in range(len(parts_lower) - 1):
        if parts_lower[i] == ".agents" and parts_lower[i + 1] == "teamwork":
            raise ValueError(
                f"Unsafe {flag_name} '{path_str}': paths inside .agents/teamwork/ are strictly forbidden!"
            )
    if is_within(resolved, repo_root):
        raise ValueError(
            f"Unsafe {flag_name} '{path_str}': output paths inside repository root '{repo_root}' are forbidden (use /tmp)!"
        )
    return resolved
