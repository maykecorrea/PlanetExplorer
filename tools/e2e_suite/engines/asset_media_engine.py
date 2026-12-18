from __future__ import annotations

import hashlib
import json
import os
import re
import shutil
import struct
import subprocess
from pathlib import Path
from typing import Any, Callable, Dict, FrozenSet, List, Optional, Sequence, Set, Tuple, Union

# =============================================================================
# Standalone Pure-Stdlib C# 9.0 Lexer & 17-Rule C# 10+ Syntax Gate
# =============================================================================

CSHARP10_PLUS_RULES: List[Tuple[str, re.Pattern]] = [
    (
        "file_scoped_namespace",
        re.compile(r"(?m)^[ \t]*namespace\s+[A-Za-z_][\w.]*\s*;"),
    ),
    (
        "global_using",
        re.compile(r"(?m)^[ \t]*global\s+using\b"),
    ),
    (
        "record_struct",
        re.compile(r"\brecord\s+(?:struct|class)\b"),
    ),
    (
        "required_modifier",
        re.compile(
            r"(?<!\.)\b(?:"
            r"(?:public|internal|protected|private)\s+"
            r"(?:(?:public|internal|protected|private|static|virtual|override|new|readonly|sealed|extern|unsafe)\s+)*"
            r"required\b"
            r"|"
            r"required\s+"
            r"(?:(?:public|internal|protected|private|static|virtual|override|new|readonly|sealed|extern|unsafe)\s+)*"
            r"(?:public|internal|protected|private|virtual|override|new|readonly|sealed)\b"
            r")"
        ),
    ),
    (
        "file_type_modifier",
        re.compile(
            r"(?m)(?:^|[{;])[ \t]*file\s+(?:sealed\s+|static\s+|abstract\s+|readonly\s+|partial\s+)*"
            r"(?:class|struct|interface|enum|record)\b"
        ),
    ),
    (
        "utf8_literal",
        re.compile(r'""[uU]8\b'),
    ),
    (
        "primary_ctor_class_struct",
        re.compile(
            r"(?m)(?:^|[{;\]])[ \t]*(?:(?:public|internal|protected|private|sealed|abstract|partial|readonly|ref)\s+)*"
            r"(?:class|struct)\s+[A-Za-z_]\w*(?:<[^>]+>)?\s*\("
        ),
    ),
    (
        "empty_collection_expr",
        re.compile(r"(?:=>|=|\breturn\b|\?\?|\?\s+|:(?!:)\s*|,|\()\s*\[\s*\]\s*(?:;|,|\)|\})"),
    ),
    (
        "collection_expr_rhs",
        re.compile(r"(?:=>|=|\breturn\b|\?\?|\?\s+|:(?!:)\s*|,|\()\s*\[[^\[\]\n;{}]+\]\s*(?:;|,|\)|\})"),
    ),
    (
        "collection_spread",
        re.compile(r"(?:=>|=|\breturn\b|\?\?|\?\s+|:(?!:)\s*|,|\(|\[)\s*\[(?:[^\[\]\n;{}]*,\s*)?\.\."),
    ),
    (
        "const_interpolated_string",
        re.compile(r'\bconst\s+string\s+[A-Za-z_]\w*\s*=[^;]*\$""'),
    ),
    (
        "lambda_default_param",
        re.compile(
            r"(?:=>|=|\breturn\b|,|\(|\?|:|\?\?)\s*(?:static\s+)?(?:async\s+)?"
            r"\((?:[^();{}]*,)?\s*[A-Za-z_][\w.]*(?:<[^<>()=;{}]+>)?(?:\[\s*(?:,\s*)*\])*\??"
            r"\s+[A-Za-z_]\w*\s*=\s*[^,)=;{}\s][^();{}]*\)\s*=>"
        ),
    ),
    (
        "using_tuple_or_array_alias",
        re.compile(r"(?m)^[ \t]*using\s+[A-Za-z_]\w*\s*=\s*(?:\(|[A-Za-z_][\w.<>,\s]*\[\])"),
    ),
    (
        "list_pattern_is",
        re.compile(
            r"(?:\bis\s+\[|\bcase\s+\[|"
            r"(?:\bswitch\s*\{|,)\s*\[[^\[\];{}]*\]\s*(?:\bwhen\b[^=;{]*?)?=>)"
        ),
    ),
    (
        "extended_prop_pattern",
        re.compile(r"(?:\{|,)\s*[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)+\s*:(?!:)"),
    ),
    (
        "generic_attribute",
        re.compile(r"(?m)(?:^|[{;])[ \t]*\[[A-Za-z_][\w.]*<[^>\n]+>(?:\s*\([^)\n]*\))?\s*\]"),
    ),
]


def _norm_rel_prefix(path: str) -> str:
    rel = str(path or "").replace("\\", "/")
    while rel.startswith("./"):
        rel = rel[2:]
    return rel.lstrip("/")


def _strip_comments_preserve_strings(source: str) -> str:
    """Strip C# // and /* ... */ comments while preserving string/char literals."""
    n = len(source)
    i = 0
    out: List[str] = []
    while i < n:
        ch = source[i]
        if ch == "/" and i + 1 < n and source[i + 1] == "/":
            i += 2
            while i < n and source[i] != "\n":
                i += 1
            out.append(" ")
            continue
        if ch == "/" and i + 1 < n and source[i + 1] == "*":
            i += 2
            out.append(" ")
            while i < n:
                if source[i] == "*" and i + 1 < n and source[i + 1] == "/":
                    i += 2
                    break
                if source[i] == "\n":
                    out.append("\n")
                i += 1
            continue
        if ch == "@" and i + 1 < n and source[i + 1] == '"':
            out.append('@"')
            i += 2
            while i < n:
                c2 = source[i]
                out.append(c2)
                if c2 == '"':
                    if i + 1 < n and source[i + 1] == '"':
                        out.append('"')
                        i += 2
                    else:
                        i += 1
                        break
                else:
                    i += 1
            continue
        if ch == '"':
            out.append('"')
            i += 1
            while i < n:
                c2 = source[i]
                out.append(c2)
                if c2 == "\\" and i + 1 < n:
                    out.append(source[i + 1])
                    i += 2
                elif c2 == '"':
                    i += 1
                    break
                else:
                    i += 1
            continue
        if ch == "'":
            out.append("'")
            i += 1
            while i < n:
                c2 = source[i]
                out.append(c2)
                if c2 == "\\" and i + 1 < n:
                    out.append(source[i + 1])
                    i += 2
                elif c2 == "'":
                    i += 1
                    break
                else:
                    i += 1
            continue
        out.append(ch)
        i += 1
    return "".join(out)


def _line_snippet(source: str, line_no: int) -> str:
    lines = source.splitlines()
    if 1 <= line_no <= len(lines):
        return lines[line_no - 1].strip()[:180]
    return ""


def lex_csharp_strip(
    source: str,
    rel_path: str = "<memory>",
) -> Tuple[str, List[Dict[str, Any]]]:
    """Stateful character-by-character C# lexer.

    Strips comments and string/char bodies while preserving exact newline counts
    for 1-based line numbers, handles arbitrarily nested interpolated strings
    ($"...", $@"...", @$"...") with format specifiers, and directly records
    C# 11 raw string literals (\"\"\", $\"\"\", $$\"\"\", ...).
    """
    n = len(source)
    i = 0
    line = 1
    out: List[str] = []
    violations: List[Dict[str, Any]] = []

    # Stack of active interpolated-string expression frames.
    # Each frame is dict(verbatim, brace_depth, paren_depth, bracket_depth, ternary_depth, in_format)
    interp_stack: List[Dict[str, Any]] = []

    def consume_interp_text(verbatim: bool) -> None:
        nonlocal i, line
        while i < n:
            ch = source[i]
            if ch == "\n":
                out.append("\n")
                line += 1
                i += 1
                continue
            if verbatim:
                if ch == '"':
                    if i + 1 < n and source[i + 1] == '"':
                        i += 2
                        continue
                    i += 1
                    return
                if ch == "{":
                    if i + 1 < n and source[i + 1] == "{":
                        i += 2
                        continue
                    i += 1
                    out.append(" ")
                    interp_stack.append(
                        {
                            "verbatim": True,
                            "brace_depth": 0,
                            "paren_depth": 0,
                            "bracket_depth": 0,
                            "ternary_depth": 0,
                            "in_format": False,
                        }
                    )
                    return
                if ch == "}" and i + 1 < n and source[i + 1] == "}":
                    i += 2
                    continue
                i += 1
            else:
                if ch == "\\":
                    if i + 1 < n:
                        if source[i + 1] == "\n":
                            out.append("\n")
                            line += 1
                        i += 2
                    else:
                        i += 1
                    continue
                if ch == '"':
                    i += 1
                    return
                if ch == "{":
                    if i + 1 < n and source[i + 1] == "{":
                        i += 2
                        continue
                    i += 1
                    out.append(" ")
                    interp_stack.append(
                        {
                            "verbatim": False,
                            "brace_depth": 0,
                            "paren_depth": 0,
                            "bracket_depth": 0,
                            "ternary_depth": 0,
                            "in_format": False,
                        }
                    )
                    return
                if ch == "}" and i + 1 < n and source[i + 1] == "}":
                    i += 2
                    continue
                i += 1

    while i < n:
        ch = source[i]

        # If currently inside an interpolated expression's format specifier (:F2 etc.)
        if interp_stack and interp_stack[-1]["in_format"]:
            if ch == "\n":
                out.append("\n")
                line += 1
                i += 1
            elif ch == "}":
                frame = interp_stack.pop()
                out.append(" ")
                i += 1
                consume_interp_text(frame["verbatim"])
            else:
                out.append(" ")
                i += 1
            continue

        # Single-line comment //
        if ch == "/" and i + 1 < n and source[i + 1] == "/":
            i += 2
            while i < n and source[i] != "\n":
                i += 1
            out.append(" ")
            continue

        # Multi-line comment /* ... */
        if ch == "/" and i + 1 < n and source[i + 1] == "*":
            i += 2
            out.append(" ")
            while i < n:
                if source[i] == "*" and i + 1 < n and source[i + 1] == "/":
                    i += 2
                    break
                if source[i] == "\n":
                    out.append("\n")
                    line += 1
                i += 1
            continue

        # C# 11 raw string literal: optional $+ followed by 3+ '"'
        if ch == "$" or ch == '"':
            j = i
            while j < n and source[j] == "$":
                j += 1
            dollar_count = j - i
            q_start = j
            while j < n and source[j] == '"':
                j += 1
            quote_count = j - q_start
            if quote_count >= 3:
                start_line = line
                violations.append(
                    {
                        "file": rel_path,
                        "line": start_line,
                        "rule": "raw_string_literal",
                        "snippet": _line_snippet(source, start_line),
                    }
                )
                out.append('$""' if dollar_count > 0 else '""')
                i = j
                closing = '"' * quote_count
                while i < n:
                    if source.startswith(closing, i):
                        i += quote_count
                        while i < n and source[i] == '"':
                            i += 1
                        break
                    if source[i] == "\n":
                        out.append("\n")
                        line += 1
                    i += 1
                continue

        # Interpolated verbatim string: $@"..." or @$"..."
        if (
            (ch == "$" and i + 2 < n and source[i + 1] == "@" and source[i + 2] == '"')
            or (ch == "@" and i + 2 < n and source[i + 1] == "$" and source[i + 2] == '"')
        ):
            out.append('$""')
            i += 3
            consume_interp_text(verbatim=True)
            continue

        # Interpolated regular string: $"..."
        if ch == "$" and i + 1 < n and source[i + 1] == '"':
            out.append('$""')
            i += 2
            consume_interp_text(verbatim=False)
            continue

        # Verbatim string: @"..."
        if ch == "@" and i + 1 < n and source[i + 1] == '"':
            out.append('""')
            i += 2
            while i < n:
                c2 = source[i]
                if c2 == "\n":
                    out.append("\n")
                    line += 1
                    i += 1
                elif c2 == '"':
                    if i + 1 < n and source[i + 1] == '"':
                        i += 2
                    else:
                        i += 1
                        break
                else:
                    i += 1
            continue

        # Regular string literal: "..."
        if ch == '"':
            out.append('""')
            i += 1
            while i < n:
                c2 = source[i]
                if c2 == "\\":
                    if i + 1 < n:
                        if source[i + 1] == "\n":
                            out.append("\n")
                            line += 1
                        i += 2
                    else:
                        i += 1
                elif c2 == '"':
                    i += 1
                    break
                elif c2 == "\n":
                    out.append("\n")
                    line += 1
                    i += 1
                else:
                    i += 1
            continue

        # Character literal: '...'
        if ch == "'":
            out.append("''")
            i += 1
            while i < n:
                c2 = source[i]
                if c2 == "\\":
                    if i + 1 < n:
                        if source[i + 1] == "\n":
                            out.append("\n")
                            line += 1
                        i += 2
                    else:
                        i += 1
                elif c2 == "'":
                    i += 1
                    break
                elif c2 == "\n":
                    out.append("\n")
                    line += 1
                    i += 1
                else:
                    i += 1
            continue

        # Track interpolation expression nesting when inside $"...{...}..."
        if interp_stack:
            frame = interp_stack[-1]
            if ch == "(":
                frame["paren_depth"] += 1
            elif ch == ")":
                if frame["paren_depth"] > 0:
                    frame["paren_depth"] -= 1
            elif ch == "[":
                frame["bracket_depth"] += 1
            elif ch == "]":
                if frame["bracket_depth"] > 0:
                    frame["bracket_depth"] -= 1
            elif ch == "{":
                frame["brace_depth"] += 1
            elif ch == "}":
                if frame["brace_depth"] > 0:
                    frame["brace_depth"] -= 1
                else:
                    interp_stack.pop()
                    out.append(" ")
                    i += 1
                    consume_interp_text(frame["verbatim"])
                    continue
            elif (
                ch == "?"
                and frame["paren_depth"] == 0
                and frame["bracket_depth"] == 0
                and frame["brace_depth"] == 0
            ):
                nxt = source[i + 1] if i + 1 < n else ""
                prev = source[i - 1] if i > 0 else ""
                if nxt not in (".", "[", "?") and prev != "?":
                    frame["ternary_depth"] += 1
            elif (
                ch == ":"
                and frame["paren_depth"] == 0
                and frame["bracket_depth"] == 0
                and frame["brace_depth"] == 0
            ):
                if frame["ternary_depth"] > 0:
                    frame["ternary_depth"] -= 1
                else:
                    frame["in_format"] = True
                    out.append(" ")
                    i += 1
                    continue

        if ch == "\n":
            line += 1
        out.append(ch)
        i += 1

    return "".join(out), violations


def check_csharp9_source(source: str, rel_path: str = "<memory>") -> List[Dict[str, Any]]:
    """Scan a C# source string for all 17 banned C# 10/11/12 constructs."""
    stripped, violations = lex_csharp_strip(source, rel_path=rel_path)
    seen: Set[Tuple[int, str]] = {(v["line"], v["rule"]) for v in violations}

    for rule_name, pattern in CSHARP10_PLUS_RULES:
        for m in pattern.finditer(stripped):
            line_no = stripped.count("\n", 0, m.start()) + 1
            key = (line_no, rule_name)
            if key in seen:
                continue
            seen.add(key)
            violations.append(
                {
                    "file": rel_path,
                    "line": line_no,
                    "rule": rule_name,
                    "snippet": _line_snippet(source, line_no),
                }
            )

    violations.sort(key=lambda item: (item["line"], item["rule"]))
    return violations


# =============================================================================
# Pure-Stdlib Media & PNG Helpers
# =============================================================================


def parse_mp4_top_atoms(filepath: Union[str, Path]) -> List[Tuple[str, int, int]]:
    """Walk top-level ISO BMFF MP4 boxes returning [(fourcc, offset, size), ...]."""
    p = Path(filepath)
    if not p.is_file():
        return []
    fsize = p.stat().st_size
    atoms: List[Tuple[str, int, int]] = []
    with p.open("rb") as f:
        off = 0
        while off + 8 <= fsize:
            f.seek(off)
            hdr = f.read(8)
            if len(hdr) < 8:
                break
            size32, btype = struct.unpack(">I4s", hdr)
            name = btype.decode("latin1", errors="replace")
            if size32 == 1:
                ext = f.read(8)
                if len(ext) < 8:
                    break
                size = struct.unpack(">Q", ext)[0]
            elif size32 == 0:
                size = fsize - off
            else:
                size = size32
            if size < 8:
                break
            atoms.append((name, off, size))
            off += size
    return atoms


def inspect_png_file(path: Path) -> Dict[str, Any]:
    """Pure-stdlib PNG header (IHDR) & MD5 inspector."""
    if not path.is_file():
        return {
            "exists": False,
            "size_bytes": 0,
            "valid_png": False,
            "width": 0,
            "height": 0,
            "bit_depth": 0,
            "color_type": -1,
            "is_rgba_or_rgb": False,
            "md5": None,
        }
    data = path.read_bytes()
    md5_hex = hashlib.md5(data).hexdigest()
    valid = (
        len(data) >= 26
        and data[:8] == b"\x89PNG\r\n\x1a\n"
        and data[12:16] == b"IHDR"
    )
    if not valid:
        return {
            "exists": True,
            "size_bytes": len(data),
            "valid_png": False,
            "width": 0,
            "height": 0,
            "bit_depth": 0,
            "color_type": -1,
            "is_rgba_or_rgb": False,
            "md5": md5_hex,
        }
    width, height, bit_depth, color_type = struct.unpack(">IIBB", data[16:26])
    return {
        "exists": True,
        "size_bytes": len(data),
        "valid_png": width > 0 and height > 0,
        "width": int(width),
        "height": int(height),
        "bit_depth": int(bit_depth),
        "color_type": int(color_type),
        "is_rgba_or_rgb": color_type in (2, 6),
        "md5": md5_hex,
    }


_WHERE_CLAUSE_RE = re.compile(r"where\b\s+[A-Za-z_]\w*\s*:")
_CTOR_INIT_RE = re.compile(r":\s*(?:base|this)\b\s*(?=\()")


def _mask_csharp_comments_and_strings(source: str) -> Tuple[str, str]:
    """Return index-aligned (code_no_comments, sig_mask) for C# source.

    Both outputs preserve exact length and newline positions:
      - code_no_comments: strips // and /*...*/ comments (including inside $"...{...}..."
        interpolation holes) to spaces while keeping string/char literals intact.
      - sig_mask: additionally masks out all string/char/interpolated/raw literal regions
        to spaces so signature regex matching and header scanning only see live C# code.
    """
    n = len(source)
    i = 0
    no_cmt: List[str] = []
    sig: List[str] = []
    interp_stack: List[Dict[str, Any]] = []

    def emit_comment(ch: str) -> None:
        c = "\n" if ch == "\n" else " "
        no_cmt.append(c)
        sig.append(c)

    def emit_string(ch: str) -> None:
        no_cmt.append(ch)
        sig.append("\n" if ch == "\n" else " ")

    def consume_interp_text(verbatim: bool) -> None:
        nonlocal i
        while i < n:
            ch = source[i]
            if verbatim:
                if ch == '"':
                    if i + 1 < n and source[i + 1] == '"':
                        emit_string('"')
                        emit_string('"')
                        i += 2
                        continue
                    emit_string('"')
                    i += 1
                    return
                if ch == "{":
                    if i + 1 < n and source[i + 1] == "{":
                        emit_string("{")
                        emit_string("{")
                        i += 2
                        continue
                    emit_string("{")
                    i += 1
                    interp_stack.append(
                        {
                            "verbatim": True,
                            "brace_depth": 0,
                            "paren_depth": 0,
                            "bracket_depth": 0,
                            "ternary_depth": 0,
                            "in_format": False,
                        }
                    )
                    return
                if ch == "}" and i + 1 < n and source[i + 1] == "}":
                    emit_string("}")
                    emit_string("}")
                    i += 2
                    continue
                emit_string(ch)
                i += 1
            else:
                if ch == "\\":
                    emit_string(ch)
                    i += 1
                    if i < n:
                        emit_string(source[i])
                        i += 1
                    continue
                if ch == '"':
                    emit_string('"')
                    i += 1
                    return
                if ch == "{":
                    if i + 1 < n and source[i + 1] == "{":
                        emit_string("{")
                        emit_string("{")
                        i += 2
                        continue
                    emit_string("{")
                    i += 1
                    interp_stack.append(
                        {
                            "verbatim": False,
                            "brace_depth": 0,
                            "paren_depth": 0,
                            "bracket_depth": 0,
                            "ternary_depth": 0,
                            "in_format": False,
                        }
                    )
                    return
                if ch == "}" and i + 1 < n and source[i + 1] == "}":
                    emit_string("}")
                    emit_string("}")
                    i += 2
                    continue
                if ch == "\n":
                    emit_string("\n")
                    i += 1
                    return
                emit_string(ch)
                i += 1

    while i < n:
        ch = source[i]

        # Inside an interpolated string format specifier (:F2 etc.)
        if interp_stack and interp_stack[-1]["in_format"]:
            if ch == "}":
                frame = interp_stack.pop()
                emit_string("}")
                i += 1
                consume_interp_text(frame["verbatim"])
            else:
                emit_string(ch)
                i += 1
            continue

        # Single-line comment //
        if ch == "/" and i + 1 < n and source[i + 1] == "/":
            emit_comment("/")
            emit_comment("/")
            i += 2
            while i < n and source[i] != "\n":
                emit_comment(source[i])
                i += 1
            continue

        # Multi-line comment /* ... */
        if ch == "/" and i + 1 < n and source[i + 1] == "*":
            emit_comment("/")
            emit_comment("*")
            i += 2
            while i < n:
                if source[i] == "*" and i + 1 < n and source[i + 1] == "/":
                    emit_comment("*")
                    emit_comment("/")
                    i += 2
                    break
                emit_comment(source[i])
                i += 1
            continue

        # C# 11 raw string literal: optional $+ followed by 3+ '"'
        if ch == "$" or ch == '"':
            j = i
            while j < n and source[j] == "$":
                j += 1
            q_start = j
            while j < n and source[j] == '"':
                j += 1
            quote_count = j - q_start
            if quote_count >= 3:
                for k in range(i, j):
                    emit_string(source[k])
                i = j
                closing = '"' * quote_count
                while i < n:
                    if source.startswith(closing, i):
                        for _ in range(quote_count):
                            emit_string('"')
                        i += quote_count
                        while i < n and source[i] == '"':
                            emit_string('"')
                            i += 1
                        break
                    emit_string(source[i])
                    i += 1
                continue

        # Interpolated verbatim string: $@"..." or @$"..."
        if (
            (ch == "$" and i + 2 < n and source[i + 1] == "@" and source[i + 2] == '"')
            or (ch == "@" and i + 2 < n and source[i + 1] == "$" and source[i + 2] == '"')
        ):
            emit_string(source[i])
            emit_string(source[i + 1])
            emit_string(source[i + 2])
            i += 3
            consume_interp_text(verbatim=True)
            continue

        # Interpolated regular string: $"..."
        if ch == "$" and i + 1 < n and source[i + 1] == '"':
            emit_string("$")
            emit_string('"')
            i += 2
            consume_interp_text(verbatim=False)
            continue

        # Verbatim string: @"..."
        if ch == "@" and i + 1 < n and source[i + 1] == '"':
            emit_string("@")
            emit_string('"')
            i += 2
            while i < n:
                c2 = source[i]
                if c2 == '"':
                    if i + 1 < n and source[i + 1] == '"':
                        emit_string('"')
                        emit_string('"')
                        i += 2
                        continue
                    emit_string('"')
                    i += 1
                    break
                emit_string(c2)
                i += 1
            continue

        # Regular string literal: "..."
        if ch == '"':
            emit_string('"')
            i += 1
            while i < n:
                c2 = source[i]
                if c2 == "\\":
                    emit_string(c2)
                    i += 1
                    if i < n:
                        emit_string(source[i])
                        i += 1
                elif c2 == '"' or c2 == "\n":
                    emit_string(c2)
                    i += 1
                    break
                else:
                    emit_string(c2)
                    i += 1
            continue

        # Character literal: '...'
        if ch == "'":
            emit_string("'")
            i += 1
            while i < n:
                c2 = source[i]
                if c2 == "\\":
                    emit_string(c2)
                    i += 1
                    if i < n:
                        emit_string(source[i])
                        i += 1
                elif c2 == "'" or c2 == "\n":
                    emit_string(c2)
                    i += 1
                    break
                else:
                    emit_string(c2)
                    i += 1
            continue

        # Inside an interpolation expression hole $"...{...}..."
        if interp_stack:
            frame = interp_stack[-1]
            if ch == "(":
                frame["paren_depth"] += 1
            elif ch == ")":
                if frame["paren_depth"] > 0:
                    frame["paren_depth"] -= 1
            elif ch == "[":
                frame["bracket_depth"] += 1
            elif ch == "]":
                if frame["bracket_depth"] > 0:
                    frame["bracket_depth"] -= 1
            elif ch == "{":
                frame["brace_depth"] += 1
            elif ch == "}":
                if frame["brace_depth"] > 0:
                    frame["brace_depth"] -= 1
                else:
                    interp_stack.pop()
                    emit_string("}")
                    i += 1
                    consume_interp_text(frame["verbatim"])
                    continue
            elif (
                ch == "?"
                and frame["paren_depth"] == 0
                and frame["bracket_depth"] == 0
                and frame["brace_depth"] == 0
            ):
                nxt = source[i + 1] if i + 1 < n else ""
                prev = source[i - 1] if i > 0 else ""
                if nxt not in (".", "[", "?") and prev != "?":
                    frame["ternary_depth"] += 1
            elif (
                ch == ":"
                and frame["paren_depth"] == 0
                and frame["bracket_depth"] == 0
                and frame["brace_depth"] == 0
            ):
                if i + 1 < n and source[i + 1] == ":":
                    emit_string(":")
                    emit_string(":")
                    i += 2
                    continue
                if frame["ternary_depth"] > 0:
                    frame["ternary_depth"] -= 1
                else:
                    frame["in_format"] = True
            emit_string(ch)
            i += 1
            continue

        no_cmt.append(ch)
        sig.append(ch)
        i += 1

    return "".join(no_cmt), "".join(sig)


def _extract_brace_block(text: str, open_brace_idx: int) -> Optional[str]:
    """Extract a balanced '{ ... }' C# block starting at open_brace_idx.

    Skips C# comments (//, /*...*/), regular/verbatim/interpolated/raw string literals
    ("...", @"...", $"...", $@"...", @$"...", \"\"\"...\"\"\"), and char literals ('...'),
    properly tracking nested interpolated '{...}' expression holes so literal braces
    inside strings/chars/comments never truncate the extracted block.
    """
    n = len(text)
    if open_brace_idx < 0 or open_brace_idx >= n or text[open_brace_idx] != "{":
        return None

    depth = 0
    i = open_brace_idx
    interp_stack: List[Dict[str, Any]] = []

    def consume_interp_text(verbatim: bool) -> None:
        nonlocal i
        while i < n:
            ch = text[i]
            if verbatim:
                if ch == '"':
                    if i + 1 < n and text[i + 1] == '"':
                        i += 2
                        continue
                    i += 1
                    return
                if ch == "{":
                    if i + 1 < n and text[i + 1] == "{":
                        i += 2
                        continue
                    i += 1
                    interp_stack.append(
                        {
                            "verbatim": True,
                            "brace_depth": 0,
                            "paren_depth": 0,
                            "bracket_depth": 0,
                            "ternary_depth": 0,
                            "in_format": False,
                        }
                    )
                    return
                if ch == "}" and i + 1 < n and text[i + 1] == "}":
                    i += 2
                    continue
                i += 1
            else:
                if ch == "\\":
                    i += 2 if i + 1 < n else 1
                    continue
                if ch == '"':
                    i += 1
                    return
                if ch == "{":
                    if i + 1 < n and text[i + 1] == "{":
                        i += 2
                        continue
                    i += 1
                    interp_stack.append(
                        {
                            "verbatim": False,
                            "brace_depth": 0,
                            "paren_depth": 0,
                            "bracket_depth": 0,
                            "ternary_depth": 0,
                            "in_format": False,
                        }
                    )
                    return
                if ch == "}" and i + 1 < n and text[i + 1] == "}":
                    i += 2
                    continue
                if ch == "\n":
                    i += 1
                    return
                i += 1

    while i < n:
        ch = text[i]

        # Inside an interpolated string format specifier (:F2 etc.)
        if interp_stack and interp_stack[-1]["in_format"]:
            if ch == "}":
                frame = interp_stack.pop()
                i += 1
                consume_interp_text(frame["verbatim"])
            else:
                i += 1
            continue

        # Single-line comment //
        if ch == "/" and i + 1 < n and text[i + 1] == "/":
            i += 2
            while i < n and text[i] != "\n":
                i += 1
            continue

        # Multi-line comment /* ... */
        if ch == "/" and i + 1 < n and text[i + 1] == "*":
            i += 2
            while i < n:
                if text[i] == "*" and i + 1 < n and text[i + 1] == "/":
                    i += 2
                    break
                i += 1
            continue

        # C# 11 raw string literal: optional $+ followed by 3+ '"'
        if ch == "$" or ch == '"':
            j = i
            while j < n and text[j] == "$":
                j += 1
            q_start = j
            while j < n and text[j] == '"':
                j += 1
            quote_count = j - q_start
            if quote_count >= 3:
                i = j
                closing = '"' * quote_count
                while i < n:
                    if text.startswith(closing, i):
                        i += quote_count
                        while i < n and text[i] == '"':
                            i += 1
                        break
                    i += 1
                continue

        # Interpolated verbatim string: $@"..." or @$"..."
        if (
            (ch == "$" and i + 2 < n and text[i + 1] == "@" and text[i + 2] == '"')
            or (ch == "@" and i + 2 < n and text[i + 1] == "$" and text[i + 2] == '"')
        ):
            i += 3
            consume_interp_text(verbatim=True)
            continue

        # Interpolated regular string: $"..."
        if ch == "$" and i + 1 < n and text[i + 1] == '"':
            i += 2
            consume_interp_text(verbatim=False)
            continue

        # Verbatim string: @"..."
        if ch == "@" and i + 1 < n and text[i + 1] == '"':
            i += 2
            while i < n:
                if text[i] == '"':
                    if i + 1 < n and text[i + 1] == '"':
                        i += 2
                        continue
                    i += 1
                    break
                i += 1
            continue

        # Regular string literal: "..."
        if ch == '"':
            i += 1
            while i < n:
                c2 = text[i]
                if c2 == "\\":
                    i += 2 if i + 1 < n else 1
                elif c2 == '"' or c2 == "\n":
                    i += 1
                    break
                else:
                    i += 1
            continue

        # Character literal: '...'
        if ch == "'":
            i += 1
            while i < n:
                c2 = text[i]
                if c2 == "\\":
                    i += 2 if i + 1 < n else 1
                elif c2 == "'" or c2 == "\n":
                    i += 1
                    break
                else:
                    i += 1
            continue

        # Track interpolation expression nesting when inside $"...{...}..."
        if interp_stack:
            frame = interp_stack[-1]
            if ch == "(":
                frame["paren_depth"] += 1
            elif ch == ")":
                if frame["paren_depth"] > 0:
                    frame["paren_depth"] -= 1
            elif ch == "[":
                frame["bracket_depth"] += 1
            elif ch == "]":
                if frame["bracket_depth"] > 0:
                    frame["bracket_depth"] -= 1
            elif ch == "{":
                frame["brace_depth"] += 1
            elif ch == "}":
                if frame["brace_depth"] > 0:
                    frame["brace_depth"] -= 1
                else:
                    interp_stack.pop()
                    i += 1
                    consume_interp_text(frame["verbatim"])
                    continue
            elif (
                ch == "?"
                and frame["paren_depth"] == 0
                and frame["bracket_depth"] == 0
                and frame["brace_depth"] == 0
            ):
                nxt = text[i + 1] if i + 1 < n else ""
                prev = text[i - 1] if i > 0 else ""
                if nxt not in (".", "[", "?") and prev != "?":
                    frame["ternary_depth"] += 1
            elif (
                ch == ":"
                and frame["paren_depth"] == 0
                and frame["bracket_depth"] == 0
                and frame["brace_depth"] == 0
            ):
                if i + 1 < n and text[i + 1] == ":":
                    i += 2
                    continue
                if frame["ternary_depth"] > 0:
                    frame["ternary_depth"] -= 1
                else:
                    frame["in_format"] = True
            i += 1
            continue

        # Top-level code braces
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
            if depth == 0:
                return text[open_brace_idx : i + 1]
        i += 1

    return None


# =============================================================================
# Engine A: MetaCache (python_meta)
# =============================================================================


class MetaCache:
    """Cached Unity .meta / GUID / BuildSettings / Scene / Hero Anim inspector."""

    MIXAMO_TPOSE_AVATAR_GUID = "1364ced1e826453b8a663e4dabbfa05e"
    PLANET_1_ALBEDO_GUID = "8b8d80145111dd545bd20f99ed4e2aa3"
    PLANET_1_NORMAL_GUID = "571333302e846014e85ab48c054a158f"
    PLANET_1_FBX_GUID = "7a74dd9f3a0b8a543a2106be5dd5f68a"

    KNOWN_UNITY_PACKAGE_SCRIPT_GUIDS: FrozenSet[str] = frozenset(
        {
            "01614664b831546d2ae94a42149d80ac",
            "0b2db86121404754db890f4c8dfe81b2",
            "172515602e62fb746b5d573b38a5fe58",
            "474bcb49853aa07438625e644c072ee6",
            "5485954d14dfb9a4c8ead8edb0ded5b1",
            "66f335fb1ffd8684294ad653bf1c7564",
            "70afe9e12c7a7ed47911bb608a23a8ff",
            "76c392e42b5098c458856cdf6ecaaaa1",
            "899c54efeace73346a0a16faa3afe726",
            "97c23e3b12dc18c42a140437e53d3951",
            "a79441f348de89743a2939f4d699eac1",
            "d7fd9488000d3734a9e00ee676215985",
        }
    )

    _GUID_LINE_RE = re.compile(r"(?m)^guid:\s*(.*)$")
    _FORMAT_VER_RE = re.compile(r"(?m)^fileFormatVersion:\s*2\s*$")
    _FOLDER_ASSET_RE = re.compile(r"(?m)^folderAsset:\s*yes\s*$")
    _IMPORTER_RE = re.compile(r"(?m)^([A-Za-z0-9_]+Importer):\s*$")
    _SCRATCH_RE = re.compile(
        r"(?:contact_sheet|qa_render|preview_grid|\.tmp$|\.bak$|\.blend1$|\.pyc$)",
        re.IGNORECASE,
    )

    def __init__(self, repo_root: Path) -> None:
        self.repo_root = repo_root
        self._assets_scan: Optional[Dict[str, Any]] = None
        self._md5_cache: Dict[str, Optional[str]] = {}
        self._build_settings: Optional[List[Dict[str, Any]]] = None
        self._scene_scripts: Optional[Dict[str, Any]] = None
        self._hero_anim_metas: Optional[Dict[str, Dict[str, Any]]] = None

    @staticmethod
    def _norm(rel: str) -> str:
        s = str(rel).replace("\\", "/")
        while s.startswith("./"):
            s = s[2:]
        return s.lstrip("/")

    @staticmethod
    def _is_unity_ignored(name: str) -> bool:
        return name.startswith(".") or name.endswith("~") or name.lower() == "cvs"

    def scan_assets_meta(self) -> Dict[str, Any]:
        if self._assets_scan is not None:
            return self._assets_scan

        assets_dir = self.repo_root / "Game" / "Assets"
        guid_to_metas: Dict[str, List[str]] = {}
        meta_by_rel: Dict[str, Dict[str, Any]] = {}
        missing_file_metas: List[str] = []
        missing_dir_metas: List[str] = []
        orphan_metas: List[str] = []
        malformed_metas: List[Dict[str, str]] = []
        dir_metas_missing_folder_asset: List[str] = []
        file_metas_with_folder_asset: List[str] = []
        scratch_leaks: List[str] = []

        if assets_dir.is_dir():
            for root_str, dirs, files in os.walk(assets_dir):
                root_path = Path(root_str)
                # Filter Unity-ignored dirs in-place so os.walk skips them.
                kept_dirs = []
                for d in sorted(dirs):
                    if self._is_unity_ignored(d):
                        continue
                    kept_dirs.append(d)
                    dir_abs = root_path / d
                    dir_rel = dir_abs.relative_to(self.repo_root).as_posix()
                    meta_abs = Path(str(dir_abs) + ".meta")
                    if not meta_abs.is_file():
                        missing_dir_metas.append(dir_rel)
                dirs[:] = kept_dirs

                for fname in sorted(files):
                    fpath = root_path / fname
                    frel = fpath.relative_to(self.repo_root).as_posix()

                    if self._SCRATCH_RE.search(fname):
                        scratch_leaks.append(frel)

                    if self._is_unity_ignored(fname):
                        continue

                    if fname.endswith(".meta"):
                        target_abs = Path(str(fpath)[:-5])
                        target_rel = frel[:-5]
                        is_dir = target_abs.is_dir()
                        target_exists = target_abs.exists()
                        if not target_exists:
                            orphan_metas.append(frel)

                        try:
                            text = fpath.read_text(encoding="utf-8", errors="replace")
                        except OSError as exc:
                            malformed_metas.append(
                                {"path": frel, "reason": f"read_error:{exc}"}
                            )
                            continue

                        has_fmt = bool(self._FORMAT_VER_RE.search(text))
                        if not has_fmt:
                            malformed_metas.append(
                                {"path": frel, "reason": "missing_format_version"}
                            )

                        guid_matches = [
                            m.group(1).strip() for m in self._GUID_LINE_RE.finditer(text)
                        ]
                        guid_val: Optional[str] = None
                        has_duplicate_guid = len(guid_matches) > 1
                        if len(guid_matches) == 0:
                            malformed_metas.append(
                                {"path": frel, "reason": "missing_guid"}
                            )
                        elif has_duplicate_guid:
                            malformed_metas.append(
                                {"path": frel, "reason": "duplicate_guid_header"}
                            )
                            guid_val = guid_matches[0].lower()
                        else:
                            raw_guid = guid_matches[0]
                            if not re.fullmatch(r"[0-9a-fA-F]{32}", raw_guid):
                                malformed_metas.append(
                                    {
                                        "path": frel,
                                        "reason": f"invalid_guid_format:{raw_guid}",
                                    }
                                )
                            elif raw_guid == "0" * 32:
                                malformed_metas.append(
                                    {"path": frel, "reason": "all_zero_guid"}
                                )
                            else:
                                guid_val = raw_guid.lower()

                        has_folder_asset = bool(self._FOLDER_ASSET_RE.search(text))
                        if target_exists:
                            if is_dir and not has_folder_asset:
                                dir_metas_missing_folder_asset.append(frel)
                            elif (not is_dir) and has_folder_asset:
                                file_metas_with_folder_asset.append(frel)

                        imp_match = self._IMPORTER_RE.search(text)
                        importer = imp_match.group(1) if imp_match else None

                        if guid_val:
                            guid_to_metas.setdefault(guid_val, []).append(frel)

                        meta_by_rel[frel] = {
                            "target_rel": target_rel,
                            "is_dir": is_dir,
                            "guid": guid_val,
                            "has_duplicate_guid": has_duplicate_guid,
                            "has_folder_asset": has_folder_asset,
                            "has_format_version": has_fmt,
                            "importer": importer,
                        }
                    else:
                        meta_abs = Path(str(fpath) + ".meta")
                        if not meta_abs.is_file():
                            missing_file_metas.append(frel)

        for g in guid_to_metas:
            guid_to_metas[g].sort()
        collisions = {g: ps for g, ps in sorted(guid_to_metas.items()) if len(ps) > 1}

        self._assets_scan = {
            "total_meta_files": len(meta_by_rel),
            "unique_guid_count": len(guid_to_metas),
            "guid_to_metas": guid_to_metas,
            "collisions": collisions,
            "missing_file_metas": sorted(missing_file_metas),
            "missing_dir_metas": sorted(missing_dir_metas),
            "orphan_metas": sorted(orphan_metas),
            "malformed_metas": malformed_metas,
            "dir_metas_missing_folder_asset": sorted(dir_metas_missing_folder_asset),
            "file_metas_with_folder_asset": sorted(file_metas_with_folder_asset),
            "scratch_leaks": sorted(scratch_leaks),
            "meta_by_rel": meta_by_rel,
        }
        return self._assets_scan

    def get_meta_info(self, rel_asset_path: str) -> Optional[Dict[str, Any]]:
        norm = self._norm(rel_asset_path)
        meta_rel = norm if norm.endswith(".meta") else norm + ".meta"
        return self.scan_assets_meta()["meta_by_rel"].get(meta_rel)

    def get_meta_guid(self, rel_asset_path: str) -> Optional[str]:
        info = self.get_meta_info(rel_asset_path)
        return info["guid"] if info else None

    def has_valid_unique_meta(self, rel_asset_path: str) -> Tuple[bool, str]:
        norm = self._norm(rel_asset_path)
        if norm.endswith(".meta"):
            norm = norm[:-5]
        abs_p = self.repo_root / norm
        if not abs_p.exists():
            return False, f"asset missing: {norm}"
        scan = self.scan_assets_meta()
        info = scan["meta_by_rel"].get(norm + ".meta")
        if info is None:
            return False, f"missing .meta: {norm}.meta"
        if not info["has_format_version"]:
            return False, f"missing fileFormatVersion: 2 in {norm}.meta"
        if info.get("has_duplicate_guid"):
            return False, f"duplicate guid header in {norm}.meta"
        if (not info["is_dir"]) and info["has_folder_asset"]:
            return False, f"regular file .meta illegally sets folderAsset: yes in {norm}.meta"
        if info["is_dir"] and (not info["has_folder_asset"]):
            return False, f"directory .meta missing folderAsset: yes in {norm}.meta"
        guid = info["guid"]
        if not guid:
            return False, f"invalid or missing guid in {norm}.meta"
        owners = scan["guid_to_metas"].get(guid, [])
        if len(owners) != 1:
            return False, f"GUID collision ({guid}) shared by {owners}"
        return True, guid

    def file_md5(self, rel_path: str) -> Optional[str]:
        norm = self._norm(rel_path)
        if norm in self._md5_cache:
            return self._md5_cache[norm]
        p = self.repo_root / norm
        if not p.is_file():
            self._md5_cache[norm] = None
            return None
        digest = hashlib.md5(p.read_bytes()).hexdigest()
        self._md5_cache[norm] = digest
        return digest

    def parse_editor_build_settings(self) -> List[Dict[str, Any]]:
        if self._build_settings is not None:
            return self._build_settings
        bs_path = self.repo_root / "Game" / "ProjectSettings" / "EditorBuildSettings.asset"
        scenes: List[Dict[str, Any]] = []
        if not bs_path.is_file():
            self._build_settings = scenes
            return scenes
        text = bs_path.read_text(encoding="utf-8", errors="replace")
        pattern = re.compile(
            r"-\s*enabled:\s*(\d+)\s*\n\s*path:\s*([^\n]+)\s*\n\s*guid:\s*([0-9a-fA-F]{32})"
        )
        for m in pattern.finditer(text):
            enabled = m.group(1) == "1"
            unity_path = m.group(2).strip()
            guid = m.group(3).lower()
            repo_rel = f"Game/{unity_path}" if not unity_path.startswith("Game/") else unity_path
            abs_p = self.repo_root / repo_rel
            exists = abs_p.is_file()
            size_bytes = abs_p.stat().st_size if exists else 0
            meta_guid = self.get_meta_guid(repo_rel)
            scenes.append(
                {
                    "enabled": enabled,
                    "path": unity_path,
                    "repo_rel": repo_rel,
                    "guid": guid,
                    "exists": exists,
                    "size_bytes": size_bytes,
                    "has_meta": meta_guid is not None,
                    "meta_guid": meta_guid,
                }
            )
        self._build_settings = scenes
        return scenes

    def scan_unity_scene_scripts(self) -> Dict[str, Any]:
        if self._scene_scripts is not None:
            return self._scene_scripts
        scan = self.scan_assets_meta()
        guid_to_metas = scan["guid_to_metas"]
        scenes_dir = self.repo_root / "Game" / "Assets" / "Scenes"
        script_re = re.compile(
            r"m_Script:\s*\{fileID:\s*(-?\d+)(?:,\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*(\d+))?\}"
        )
        missing_script_refs: List[Dict[str, Any]] = []
        dangling_local_guids: List[Dict[str, Any]] = []
        resolved_local_refs = 0
        scenes_scanned = 0

        if scenes_dir.is_dir():
            for scene_path in sorted(scenes_dir.glob("*.unity")):
                scenes_scanned += 1
                scene_rel = scene_path.relative_to(self.repo_root).as_posix()
                text = scene_path.read_text(encoding="utf-8", errors="replace")
                for m in script_re.finditer(text):
                    file_id = m.group(1)
                    guid = m.group(2).lower() if m.group(2) else None
                    if file_id == "0":
                        missing_script_refs.append({"scene": scene_rel, "guid": guid})
                        continue
                    if not guid:
                        continue
                    if guid in guid_to_metas:
                        targets = [p[:-5] for p in guid_to_metas[guid]]
                        if any(t.endswith((".cs", ".dll")) for t in targets):
                            resolved_local_refs += 1
                        else:
                            dangling_local_guids.append(
                                {
                                    "scene": scene_rel,
                                    "guid": guid,
                                    "reason": f"non_script_target:{targets}",
                                }
                            )
                    elif guid in self.KNOWN_UNITY_PACKAGE_SCRIPT_GUIDS:
                        continue
                    else:
                        dangling_local_guids.append(
                            {
                                "scene": scene_rel,
                                "guid": guid,
                                "reason": "unknown_guid",
                            }
                        )

        self._scene_scripts = {
            "scenes_scanned": scenes_scanned,
            "missing_script_refs": missing_script_refs,
            "dangling_local_guids": dangling_local_guids,
            "resolved_local_refs": resolved_local_refs,
        }
        return self._scene_scripts

    @staticmethod
    def _classify_anim_role(clip_name: str) -> str:
        low = clip_name.lower()
        if "channel" in low or "castloop" in low or "cast_loop" in low:
            return "channel"
        if "release" in low or "castrelease" in low or "cast_release" in low:
            return "release"
        if "_stance_" in low or low.startswith("idle_") or "_idle_" in low or low.endswith("_idle"):
            return "stance"
        if (
            "_combo_" in low
            or "basicattack" in low
            or "_attack_" in low
            or "_fire" in low
            or "_shoot" in low
            or "weaponanim_" in low
            or "wepanim_" in low
        ):
            return "combo"
        if "_spell_" in low or "_skill_" in low or "skillanim_" in low:
            return "spell"
        return "other"

    def scan_hero_anim_metas(self) -> Dict[str, Dict[str, Any]]:
        if self._hero_anim_metas is not None:
            return self._hero_anim_metas

        hero_dir = self.repo_root / "Game" / "Assets" / "Resources" / "Animations" / "Hero"
        out: Dict[str, Dict[str, Any]] = {}
        if not hero_dir.is_dir():
            self._hero_anim_metas = out
            return out

        ser_re = re.compile(r"(?m)^\s*serializedVersion:\s*(\d+)")
        anim_type_re = re.compile(r"(?m)^\s*animationType:\s*(\d+)")
        avatar_setup_re = re.compile(r"(?m)^\s*avatarSetup:\s*(\d+)")
        copy_avatar_re = re.compile(r"(?m)^\s*copyAvatar:\s*(\d+)")
        avatar_src_re = re.compile(
            r"lastHumanDescriptionAvatarSource:\s*\{[^}]*guid:\s*([0-9a-fA-F]{32})"
        )
        loop_re = re.compile(r"(?m)^\s*loopTime:\s*(\d+)")
        guid_re = re.compile(r"(?m)^guid:\s*([0-9a-fA-F]{32})\s*$")

        for meta_path in sorted(hero_dir.glob("*.fbx.meta")):
            clip_name = meta_path.name[: -len(".fbx.meta")]
            text = meta_path.read_text(encoding="utf-8", errors="replace")
            m_guid = guid_re.search(text)
            m_ser = ser_re.search(text)
            m_atype = anim_type_re.search(text)
            m_asetup = avatar_setup_re.search(text)
            m_cavatar = copy_avatar_re.search(text)
            m_asrc = avatar_src_re.search(text)
            loops = [int(m.group(1)) for m in loop_re.finditer(text)]

            avatar_setup = int(m_asetup.group(1)) if m_asetup else None
            copy_avatar = int(m_cavatar.group(1)) if m_cavatar else None
            avatar_source_guid = m_asrc.group(1).lower() if m_asrc else None
            uses_copy = (avatar_setup == 2) or (copy_avatar == 1)

            is_class_anim = clip_name.startswith("ClassAnim_")
            is_m2_authored = (
                is_class_anim
                or clip_name.startswith(("WepAnim_", "WeaponAnim_", "CastAnim_", "SkillAnim_"))
                or (
                    uses_copy
                    and avatar_source_guid == self.MIXAMO_TPOSE_AVATAR_GUID
                )
            )
            meta_rel = meta_path.relative_to(self.repo_root).as_posix()
            fbx_rel = meta_rel[:-5]

            out[clip_name] = {
                "clip_name": clip_name,
                "fbx_rel": fbx_rel,
                "meta_rel": meta_rel,
                "guid": m_guid.group(1).lower() if m_guid else None,
                "serialized_version": int(m_ser.group(1)) if m_ser else None,
                "animation_type": int(m_atype.group(1)) if m_atype else None,
                "avatar_setup": avatar_setup,
                "copy_avatar": copy_avatar,
                "uses_copy_from_other": uses_copy,
                "avatar_source_guid": avatar_source_guid,
                "loop_times": loops,
                "is_class_anim": is_class_anim,
                "is_m2_authored": is_m2_authored,
                "role": self._classify_anim_role(clip_name),
            }

        self._hero_anim_metas = out
        return out


# =============================================================================
# Engine B: StaticEngine (python_static)
# =============================================================================


class GuiaAudit:
    """Wrapper over GUIA_DA_BIBLIOTECA.md providing semantic sync & path helpers."""

    def __init__(self, path: Path, text: str) -> None:
        self.path = path
        self.exists = path.is_file()
        self.text = text
        self.lower = text.lower()

    def contains_any(self, tokens: Sequence[str]) -> bool:
        return any(tok.lower() in self.lower for tok in tokens)

    def extract_backtick_paths(self) -> List[str]:
        found: List[str] = []
        seen: Set[str] = set()
        for m in re.finditer(r"`([^`\n]+)`", self.text):
            val = m.group(1).strip()
            if "/" in val and not val.startswith(("http://", "https://", "git ", "python", "dotnet", "node ")):
                if any(
                    val.startswith(prefix)
                    for prefix in ("Game/", "BlenderSource/", "Server/", "Portal/", "tools/", "docs/")
                ):
                    clean = val.split()[0].rstrip(".,:;)")
                    if clean not in seen and "*" not in clean and "<" not in clean and "{" not in clean:
                        seen.add(clean)
                        found.append(clean)
        return found

    def check_deliverables(
        self,
        required_groups: Sequence[Tuple[str, Sequence[str]]],
    ) -> Dict[str, Any]:
        present: List[str] = []
        missing: List[str] = []
        for label, tokens in required_groups:
            if self.contains_any(tokens):
                present.append(label)
            else:
                missing.append(label)
        return {
            "exists": self.exists,
            "present": present,
            "missing": missing,
            "all_present": self.exists and len(missing) == 0,
        }


class StaticEngine:
    """Cached static analyzer for C# 9.0, shaders, PNGs, asmdefs, contracts & docs."""

    def __init__(self, repo_root: Path) -> None:
        self.repo_root = repo_root
        self._text_cache: Dict[str, Optional[str]] = {}
        self._stripped_cache: Dict[str, Optional[str]] = {}
        self._masked_cache: Dict[str, Optional[Tuple[str, str]]] = {}
        self._png_cache: Dict[str, Dict[str, Any]] = {}
        self._csharp9_cache: Dict[bool, Dict[str, Any]] = {}
        self._core_leaks_cache: Optional[Dict[str, Any]] = None
        self._asmdefs_cache: Optional[Dict[str, Any]] = None
        self._guia_cache: Optional[GuiaAudit] = None

    @staticmethod
    def _norm(rel: str) -> str:
        s = str(rel).replace("\\", "/")
        while s.startswith("./"):
            s = s[2:]
        return s.lstrip("/")

    def read_text(self, rel_path: str) -> Optional[str]:
        norm = self._norm(rel_path)
        if norm in self._text_cache:
            return self._text_cache[norm]
        p = self.repo_root / norm
        if not p.is_file():
            self._text_cache[norm] = None
            return None
        txt = p.read_text(encoding="utf-8", errors="replace")
        self._text_cache[norm] = txt
        return txt

    def read_code_stripped(self, rel_path: str) -> Optional[str]:
        norm = self._norm(rel_path)
        if norm in self._stripped_cache:
            return self._stripped_cache[norm]
        raw = self.read_text(norm)
        if raw is None:
            self._stripped_cache[norm] = None
            return None
        stripped, _ = lex_csharp_strip(raw, rel_path=norm)
        self._stripped_cache[norm] = stripped
        return stripped

    def glob_rel(self, pattern: str) -> List[str]:
        out: List[str] = []
        for p in sorted(self.repo_root.glob(pattern)):
            if p.is_file():
                out.append(p.relative_to(self.repo_root).as_posix())
        return out

    def scan_all_csharp9(self, include_harness: bool = True) -> Dict[str, Any]:
        if include_harness in self._csharp9_cache:
            return self._csharp9_cache[include_harness]

        files: List[str] = []
        files.extend(self.glob_rel("Game/Assets/Scripts/**/*.cs"))
        files.extend(self.glob_rel("Game/Assets/Tests/**/*.cs"))
        if include_harness:
            files.extend(self.glob_rel("tools/e2e_suite/csharp_harness/*.cs"))

        files = sorted(set(files))
        violations: List[Dict[str, Any]] = []
        for rel in files:
            src = self.read_text(rel)
            if src is None:
                continue
            v_list = check_csharp9_source(src, rel_path=rel)
            violations.extend(v_list)

        result = {
            "files_scanned": len(files),
            "violations": violations,
        }
        self._csharp9_cache[include_harness] = result
        return result

    def scan_core_unity_leaks(self) -> Dict[str, Any]:
        if self._core_leaks_cache is not None:
            return self._core_leaks_cache
        leak_re = re.compile(
            r"\b(?:UnityEngine|UnityEditor|MonoBehaviour|ScriptableObject)\b"
        )
        core_files = self.glob_rel("Game/Assets/Scripts/Core/**/*.cs")
        leaks: List[Dict[str, Any]] = []
        for rel in core_files:
            stripped = self.read_code_stripped(rel) or ""
            for m in leak_re.finditer(stripped):
                line_no = stripped.count("\n", 0, m.start()) + 1
                leaks.append({"file": rel, "line": line_no, "token": m.group(0)})
        self._core_leaks_cache = {
            "files_scanned": len(core_files),
            "leaks": leaks,
        }
        return self._core_leaks_cache

    def validate_asmdefs(self) -> Dict[str, Any]:
        if self._asmdefs_cache is not None:
            return self._asmdefs_cache
        asmdef_files = self.glob_rel("Game/Assets/**/*.asmdef")
        invalid_json: List[Dict[str, str]] = []
        name_to_files: Dict[str, List[str]] = {}
        graph: Dict[str, List[str]] = {}
        core_asmdef: Optional[Dict[str, Any]] = None

        for rel in asmdef_files:
            raw = self.read_text(rel) or ""
            try:
                data = json.loads(raw)
            except Exception as exc:
                invalid_json.append({"file": rel, "error": str(exc)})
                continue
            name = str(data.get("name", "")).strip()
            refs = [str(r) for r in (data.get("references") or [])]
            if not name:
                invalid_json.append({"file": rel, "error": "missing 'name' field"})
                continue
            name_to_files.setdefault(name, []).append(rel)
            graph[name] = refs
            if name == "PlanetDiscover.Core" or rel.endswith("PlanetDiscover.Core.asmdef"):
                core_asmdef = {
                    "file": rel,
                    "name": name,
                    "references": refs,
                    "noEngineReferences": bool(data.get("noEngineReferences", False)),
                }

        duplicate_names = {k: v for k, v in name_to_files.items() if len(v) > 1}

        # Cycle detection in asmdef reference DAG
        cycles: List[List[str]] = []
        state: Dict[str, int] = {}  # 0=unvisited, 1=visiting, 2=done
        stack: List[str] = []

        def dfs(node: str) -> None:
            state[node] = 1
            stack.append(node)
            for nb in graph.get(node, []):
                if nb not in graph:
                    continue
                st = state.get(nb, 0)
                if st == 1:
                    idx = stack.index(nb)
                    cycles.append(stack[idx:] + [nb])
                elif st == 0:
                    dfs(nb)
            stack.pop()
            state[node] = 2

        for node in sorted(graph.keys()):
            if state.get(node, 0) == 0:
                dfs(node)

        self._asmdefs_cache = {
            "count": len(asmdef_files),
            "invalid_json": invalid_json,
            "duplicate_names": duplicate_names,
            "cycles": cycles,
            "core_asmdef": core_asmdef,
            "assemblies": sorted(graph.keys()),
        }
        return self._asmdefs_cache

    def inspect_png(self, rel_path: str) -> Dict[str, Any]:
        norm = self._norm(rel_path)
        if norm in self._png_cache:
            return self._png_cache[norm]
        info = inspect_png_file(self.repo_root / norm)
        info["path"] = norm
        self._png_cache[norm] = info
        return info

    def scan_png_dir(self, rel_dir: str) -> List[Dict[str, Any]]:
        norm_dir = self._norm(rel_dir).rstrip("/")
        d = self.repo_root / norm_dir
        if not d.is_dir():
            return []
        results: List[Dict[str, Any]] = []
        for p in sorted(d.rglob("*.png")):
            rel = p.relative_to(self.repo_root).as_posix()
            results.append(self.inspect_png(rel))
        return results

    def count_create_primitives(
        self,
        rel_path: str,
        primitive_type: Optional[str] = None,
    ) -> int:
        stripped = self.read_code_stripped(rel_path)
        if not stripped:
            return 0
        if primitive_type:
            pat = re.compile(
                rf"\b(?:CreatePrimitive|Prim)\s*\(\s*PrimitiveType\.{re.escape(primitive_type)}\b"
            )
        else:
            pat = re.compile(r"\bCreatePrimitive\s*\(")
        return len(pat.findall(stripped))

    def count_token_in_code(
        self,
        rel_path: str,
        pattern: str,
        flags: int = 0,
    ) -> int:
        stripped = self.read_code_stripped(rel_path)
        if not stripped:
            return 0
        return len(re.findall(pattern, stripped, flags))

    def extract_c_sharp_string_literals(
        self,
        rel_path: str,
        pattern: Optional[str] = None,
    ) -> List[str]:
        raw = self.read_text(rel_path)
        if not raw:
            return []
        # Strip comments first while retaining string literals.
        no_line = re.sub(r"//[^\n]*", "", raw)
        no_blk = re.sub(r"/\*.*?\*/", "", no_line, flags=re.DOTALL)
        lits = re.findall(r'"((?:\\.|[^"\\])*)"', no_blk)
        if pattern:
            rx = re.compile(pattern)
            return [s for s in lits if rx.search(s)]
        return lits

    def _read_masked_csharp(self, rel_path: str) -> Optional[Tuple[str, str]]:
        norm = self._norm(rel_path)
        if norm in self._masked_cache:
            return self._masked_cache[norm]
        raw = self.read_text(norm)
        if raw is None:
            self._masked_cache[norm] = None
            return None
        masked = _mask_csharp_comments_and_strings(raw)
        self._masked_cache[norm] = masked
        return masked

    @staticmethod
    def _skip_ws(text: str, pos: int) -> int:
        n = len(text)
        while pos < n and text[pos].isspace():
            pos += 1
        return pos

    @staticmethod
    def _skip_balanced(
        text: str,
        pos: int,
        open_ch: str,
        close_ch: str,
        stop_chars: str = "",
    ) -> int:
        n = len(text)
        if pos >= n or text[pos] != open_ch:
            return -1
        depth = 0
        while pos < n:
            ch = text[pos]
            if ch == open_ch:
                depth += 1
            elif ch == close_ch:
                depth -= 1
                if depth == 0:
                    return pos + 1
            elif stop_chars and ch in stop_chars:
                return -1
            pos += 1
        return -1

    def extract_method_body(self, rel_path: str, signature_regex: str) -> Optional[str]:
        masked = self._read_masked_csharp(rel_path)
        if not masked:
            return None
        code_no_comments, sig_mask = masked
        n = len(sig_mask)

        for m in re.finditer(signature_regex, sig_mask):
            matched_text = sig_mask[m.start() : m.end()]
            rstripped = matched_text.rstrip()
            if rstripped.endswith("{"):
                brace_idx = m.start() + len(rstripped) - 1
                return _extract_brace_block(code_no_comments, brace_idx)

            pos = m.end()
            open_parens = matched_text.count("(") - matched_text.count(")")
            if open_parens < 0:
                continue
            if open_parens > 0:
                bad = False
                while pos < n and open_parens > 0:
                    ch = sig_mask[pos]
                    if ch == "(":
                        open_parens += 1
                    elif ch == ")":
                        open_parens -= 1
                    elif ch in ";{}":
                        bad = True
                        break
                    pos += 1
                if bad or open_parens != 0:
                    continue
            elif "(" not in matched_text:
                pos = self._skip_ws(sig_mask, pos)
                if pos < n and sig_mask[pos] == "<":
                    next_pos = self._skip_balanced(sig_mask, pos, "<", ">", stop_chars=";{}")
                    if next_pos < 0:
                        continue
                    pos = self._skip_ws(sig_mask, next_pos)
                if pos < n and sig_mask[pos] == "(":
                    next_pos = self._skip_balanced(sig_mask, pos, "(", ")", stop_chars=";{}")
                    if next_pos < 0:
                        continue
                    pos = next_pos

            pos = self._skip_ws(sig_mask, pos)
            header_valid = True
            while pos < n:
                ch = sig_mask[pos]
                if ch == "{":
                    break
                if ch == ";":
                    header_valid = False
                    break
                m_where = _WHERE_CLAUSE_RE.match(sig_mask, pos)
                if m_where:
                    pos = m_where.end()
                    angle_depth = 0
                    paren_depth = 0
                    while pos < n:
                        c2 = sig_mask[pos]
                        if c2 == "<":
                            angle_depth += 1
                            pos += 1
                        elif c2 == ">":
                            if angle_depth == 0:
                                header_valid = False
                                break
                            angle_depth -= 1
                            pos += 1
                        elif c2 == "(":
                            paren_depth += 1
                            pos += 1
                        elif c2 == ")":
                            if paren_depth == 0:
                                header_valid = False
                                break
                            paren_depth -= 1
                            pos += 1
                        elif angle_depth == 0 and paren_depth == 0:
                            if c2 == "{":
                                break
                            if c2 == ";":
                                header_valid = False
                                break
                            if (
                                c2 == "w"
                                and (pos == 0 or not (sig_mask[pos - 1].isalnum() or sig_mask[pos - 1] == "_"))
                                and _WHERE_CLAUSE_RE.match(sig_mask, pos)
                            ):
                                break
                            if c2.isspace() or c2.isalnum() or c2 in "_.,?":
                                pos += 1
                            else:
                                header_valid = False
                                break
                        else:
                            if c2 in ";{}":
                                header_valid = False
                                break
                            pos += 1
                    if not header_valid:
                        break
                    pos = self._skip_ws(sig_mask, pos)
                    continue
                m_ctor = _CTOR_INIT_RE.match(sig_mask, pos)
                if m_ctor:
                    pos = m_ctor.end()
                    next_pos = self._skip_balanced(sig_mask, pos, "(", ")", stop_chars=";")
                    if next_pos < 0:
                        header_valid = False
                        break
                    pos = self._skip_ws(sig_mask, next_pos)
                    continue
                header_valid = False
                break

            if header_valid and pos < n and sig_mask[pos] == "{":
                return _extract_brace_block(code_no_comments, pos)

        return None

    def scan_blender_scripts_safety(self) -> Dict[str, Any]:
        denoise_true: List[Dict[str, Any]] = []
        e2e_cycles_missing_false: List[str] = []
        windows_paths: List[Dict[str, Any]] = []
        win_re = re.compile(r'(?<![A-Za-z])[A-Za-z]:\\')

        targets = self.glob_rel("BlenderSource/Scripts/*.py") + self.glob_rel(
            "tools/e2e_suite/**/*.py"
        )
        for rel in sorted(set(targets)):
            txt = self.read_text(rel) or ""
            for idx, line in enumerate(txt.splitlines(), 1):
                code_part = line.split("#", 1)[0]
                if re.search(r"use_denoising\s*=\s*True\b", code_part):
                    denoise_true.append({"file": rel, "line": idx, "snippet": line.strip()})
                if rel.endswith("build_aaa_vfx_meshes.py") or rel.endswith("_aaa.py"):
                    if win_re.search(code_part):
                        windows_paths.append(
                            {"file": rel, "line": idx, "snippet": line.strip()[:140]}
                        )
            if rel.startswith("tools/e2e_suite/") and ".cycles" in txt:
                if "use_denoising = False" not in txt:
                    e2e_cycles_missing_false.append(rel)

        return {
            "files_scanned": len(set(targets)),
            "denoise_true": denoise_true,
            "e2e_cycles_missing_false": e2e_cycles_missing_false,
            "windows_paths": windows_paths,
        }

    def load_guia_biblioteca(self) -> GuiaAudit:
        if self._guia_cache is not None:
            return self._guia_cache
        p = self.repo_root / "GUIA_DA_BIBLIOTECA.md"
        txt = p.read_text(encoding="utf-8", errors="replace") if p.is_file() else ""
        self._guia_cache = GuiaAudit(p, txt)
        return self._guia_cache

    # -------------------------------------------------------------------------
    # Shared Contract Auditors (Reused by E2E-1 Tier 1 and E2E-2 Tiers 2-4)
    # -------------------------------------------------------------------------

    def audit_tutorial_blur_and_overlays(self) -> Dict[str, Any]:
        shader_rel = "Game/Assets/Resources/Shaders/UI/UI_TutorialSpotlightBlur.shader"
        coach_rel = "Game/Assets/Scripts/Presentation/UI/TutorialSpotlightCoach.cs"
        partner_rel = "Game/Assets/Scripts/Presentation/Party/PartnerAiTutorialOverlay.cs"

        shader_code = self.read_code_stripped(shader_rel) or ""
        coach_code = self.read_code_stripped(coach_rel) or ""
        partner_code = self.read_code_stripped(partner_rel) or ""

        # TUT-1: outsideAlpha/fullAlpha must NOT lerp to opaque (>= 0.95) when _HasSourceTex=1
        tut1_opaque_outside = bool(
            re.search(
                r"\boutsideAlpha\s*=\s*lerp\s*\([^;\n]*,\s*(?:1\.0*f?|0\.9[5-9]\d*f?)\s*,\s*_HasSourceTex\s*\)",
                shader_code,
            )
        )
        tut1_opaque_full = bool(
            re.search(
                r"\bfullAlpha\s*=\s*lerp\s*\([^;\n]*,\s*(?:1\.0*f?|0\.9[5-9]\d*f?)\s*,\s*_HasSourceTex\s*\)",
                shader_code,
            )
        )
        tut1_uses_dim_alpha = (
            "_DimColor.a" in shader_code and "outsideAlpha" in shader_code
        )
        tut1_ok = (not tut1_opaque_outside) and (not tut1_opaque_full) and tut1_uses_dim_alpha

        # TUT-2: graphics-API UV Y-flip handling
        tut2_shader_flip = (
            "UNITY_UV_STARTS_AT_TOP" in shader_code
            and (
                "_MainTex_TexelSize.y" in shader_code
                or "_ProjectionParams.x" in shader_code
                or "_FlipFocusY" in shader_code
            )
        )
        tut2_coach_flip = (
            "graphicsUVStartsAtTop" in coach_code
            or "ShouldFlipFocusUvY" in coach_code
            or "PropFlipFocusY" in coach_code
        )
        tut2_ok = tut2_shader_flip or tut2_coach_flip

        # TUT-3 & TUT-4: no synchronous _captureCam.Render() and no hardcoded 480x270/240x135/960x540 RTs
        sync_render_hits = len(re.findall(r"\b_?captureCam\s*\.\s*Render\s*\(\s*\)", coach_code))
        hardcoded_16_9_rt = bool(
            re.search(
                r"CreateBackdropRt\s*\([^;\n]*(?:480\s*,\s*270|240\s*,\s*135|960\s*,\s*540)",
                coach_code,
            )
        )
        dynamic_rt = bool(
            re.search(
                r"(?:ComputeBackdropRtSizes|NeedsRtResize|capW\s*,\s*capH|Screen\.width|aspect)",
                coach_code,
            )
        )
        tut3_tut4_ok = (sync_render_hits == 0) and (not hardcoded_16_9_rt) and dynamic_rt

        # TUT-5: PartnerAiTutorialOverlay migrated to UI Toolkit
        partner_has_uitk = (
            "UnityEngine.UIElements" in partner_code
            or "TutorialSpotlightCoach" in partner_code
            or "UIDocument" in partner_code
        )
        partner_legacy_ugui = bool(
            re.search(
                r"\b(?:using\s+UnityEngine\.UI\s*;|PartyUiKit\.CreateCanvas|typeof\s*\(\s*RawImage\s*\)|HorizontalLayoutGroup)\b",
                partner_code,
            )
        )
        tut5_ok = partner_has_uitk and (not partner_legacy_ugui)

        blend_ok = "Blend SrcAlpha OneMinusSrcAlpha" in (self.read_text(shader_rel) or "")
        zwrite_off = "ZWrite Off" in (self.read_text(shader_rel) or "")

        return {
            "shader_exists": bool(shader_code),
            "coach_exists": bool(coach_code),
            "partner_exists": bool(partner_code),
            "tut1_ok": tut1_ok,
            "tut1_opaque_outside": tut1_opaque_outside,
            "tut1_opaque_full": tut1_opaque_full,
            "tut2_ok": tut2_ok,
            "tut2_shader_flip": tut2_shader_flip,
            "tut2_coach_flip": tut2_coach_flip,
            "tut3_tut4_ok": tut3_tut4_ok,
            "sync_render_hits": sync_render_hits,
            "hardcoded_16_9_rt": hardcoded_16_9_rt,
            "dynamic_rt": dynamic_rt,
            "tut5_ok": tut5_ok,
            "partner_has_uitk": partner_has_uitk,
            "partner_legacy_ugui": partner_legacy_ugui,
            "blend_ok": blend_ok,
            "zwrite_off": zwrite_off,
        }

    def audit_bootstrap_routes(self) -> Dict[str, Any]:
        rel = "Game/Assets/Scripts/Presentation/GameBootstrapController.cs"
        body = self.extract_method_body(rel, r"\bbool\s+ResolveTargetSceneForSession\s*\(")
        if not body:
            return {
                "found_method": False,
                "routes_aurea_nexo": False,
                "routes_hangar": False,
            }
        stripped, _ = lex_csharp_strip(body, rel_path=rel)
        # Keep raw body for string checks (stripped replaces strings with "")
        raw_no_comments = re.sub(r"//[^\n]*", "", body)
        raw_no_comments = re.sub(r"/\*.*?\*/", "", raw_no_comments, flags=re.DOTALL)

        routes_aurea = bool(
            re.search(r"Scene_AureaNexo|AureaNexoWorldData\.SceneName|AureaNexoIds\.SceneName", raw_no_comments)
        )
        routes_hangar = bool(
            re.search(r"Scene_Hangar_360|HangarInteriorGridData\.SceneName|HangarSceneName|hangar_360", raw_no_comments)
        )
        return {
            "found_method": True,
            "routes_aurea_nexo": routes_aurea,
            "routes_hangar": routes_hangar,
            "body_length": len(stripped),
        }

    def audit_visual_guard_coverage(self) -> Dict[str, Any]:
        controller_groups: List[Tuple[str, List[str]]] = [
            ("KharDun", ["Game/Assets/Scripts/Presentation/KharDunSceneRuntimeController*.cs"]),
            ("MotherShip", ["Game/Assets/Scripts/Presentation/MotherShipInteriorRuntimeController*.cs"]),
            ("Hangar", ["Game/Assets/Scripts/Presentation/HangarInteriorRuntimeController*.cs"]),
            ("AureaNexo", ["Game/Assets/Scripts/Presentation/AureaNexo/AureaNexoRuntimeController*.cs"]),
            ("DreamWorld", ["Game/Assets/Scripts/Presentation/Dream/DreamWorldSceneRuntimeController*.cs"]),
            (
                "TerraNova",
                [
                    "Game/Assets/Scripts/Presentation/PlanetSurfaceRenderer*.cs",
                    "Game/Assets/Scripts/Presentation/BaseBuildModeController*.cs",
                    "Game/Assets/Scripts/Presentation/GameHUDController*.cs",
                ],
            ),
            ("VaelMora", ["Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController*.cs"]),
            ("FerrumIX", ["Game/Assets/Scripts/Presentation/FerrumIX/FerrumIXRuntimeController*.cs"]),
            ("NoZero", ["Game/Assets/Scripts/Presentation/NoZero/NoZeroRuntimeController*.cs"]),
            ("MiragemDeVidro", ["Game/Assets/Scripts/Presentation/MiragemDeVidro/MiragemRuntimeController*.cs"]),
            ("SelvaVyr", ["Game/Assets/Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController*.cs"]),
        ]

        guard_re = re.compile(r"\bInteractableVisualGuard\s*\.\s*VerifyRuntime(?:Scene|Point)\s*\(")
        covered: List[str] = []
        missing_controllers: List[str] = []
        for label, patterns in controller_groups:
            matched_files: List[str] = []
            for pat in patterns:
                matched_files.extend(self.glob_rel(pat))
            has_guard = False
            for frel in sorted(set(matched_files)):
                code = self.read_code_stripped(frel) or ""
                if guard_re.search(code):
                    has_guard = True
                    break
            if has_guard:
                covered.append(label)
            else:
                missing_controllers.append(label)

        # Check Phase 3-6 AssetSlotLoader interactable horizontal clamps <= 23.5f
        loader_files = [
            ("FerrumIX", "Game/Assets/Scripts/Presentation/FerrumIX/FerrumIXAssetSlotLoader.cs"),
            ("NoZero", "Game/Assets/Scripts/Presentation/NoZero/NoZeroAssetSlotLoader.cs"),
            ("MiragemDeVidro", "Game/Assets/Scripts/Presentation/MiragemDeVidro/MiragemAssetSlotLoader.cs"),
            ("SelvaVyr", "Game/Assets/Scripts/Presentation/SelvaVyr/SelvaVyrAssetSlotLoader.cs"),
        ]
        clamp_re = re.compile(
            r"spec\.IsInteractable\s*&&\s*currentMaxHoriz\s*\*\s*scale\s*>\s*(\d+(?:\.\d+)?)f"
        )
        clamps: Dict[str, Optional[float]] = {}
        clamp_violations: List[str] = []
        for label, rel in loader_files:
            code = self.read_code_stripped(rel) or ""
            m = clamp_re.search(code)
            val = float(m.group(1)) if m else None
            clamps[label] = val
            if val is None or val > 23.5:
                clamp_violations.append(f"{label}:{val}")

        return {
            "covered": covered,
            "missing_controllers": missing_controllers,
            "clamps": clamps,
            "clamp_violations": clamp_violations,
        }

    def audit_save_repository_persistence(self) -> Dict[str, Any]:
        session_rel = "Game/Assets/Scripts/Backend/GameSession.cs"
        save_rel = "Game/Assets/Scripts/Backend/SaveRepository.cs"
        aurea_rel = "Game/Assets/Scripts/Presentation/AureaNexo/AureaNexoRuntimeController.cs"
        space_rel = "Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"

        session_code = self.read_code_stripped(session_rel) or ""
        save_code = self.read_code_stripped(save_rel) or ""
        aurea_code = self.read_code_stripped(aurea_rel) or ""
        space_code = self.read_code_stripped(space_rel) or ""

        required_fields = [
            "ColonizedExplorationPlanetIds",
            "CompletedAureaNexoContractIds",
            "CosmicMapMinigamePiecesCollected",
            "SecretPlanetAetherUnlocked",
        ]
        missing_in_session = [f for f in required_fields if f not in session_code]
        missing_in_save = [f for f in required_fields if f not in save_code]

        aurea_static_contracts = bool(
            re.search(r"\bstatic\b[^;\n]*\bCompletedContractIds\b", aurea_code)
        )
        space_uses_session_colonized = "ColonizedExplorationPlanetIds" in space_code

        return {
            "missing_in_session": missing_in_session,
            "missing_in_save": missing_in_save,
            "aurea_static_contracts": aurea_static_contracts,
            "space_uses_session_colonized": space_uses_session_colonized,
        }

    def audit_phase3_to_6_combat_and_world(self) -> Dict[str, Any]:
        host_rel = "Game/Assets/Scripts/Presentation/Combat/IWorldCombatHost.cs"
        svc_rel = "Game/Assets/Scripts/Presentation/Combat/UnifiedWorldCombatService.cs"
        host_exists = (self.repo_root / host_rel).is_file()
        svc_exists = (self.repo_root / svc_rel).is_file()
        svc_code = self.read_code_stripped(svc_rel) or ""

        chapters = [
            ("FerrumIX", "Game/Assets/Scripts/Presentation/FerrumIX", "FerrumIX"),
            ("NoZero", "Game/Assets/Scripts/Presentation/NoZero", "NoZero"),
            ("MiragemDeVidro", "Game/Assets/Scripts/Presentation/MiragemDeVidro", "Miragem"),
            ("SelvaVyr", "Game/Assets/Scripts/Presentation/SelvaVyr", "SelvaVyr"),
        ]
        parity_symbols = [
            "SkillDeliveryRules",
            "SkillCastRules",
            "HeroAnimationController",
            "SkillWorldVfx",
            "AetherMagicArtEffect3DController",
            "MapStatusRules",
            "CombatFluidityEngine",
            "SkillHotbarInput",
            "EnemyRespawnRules",
            "LevelGapRewardPolicy",
            "WorldLootDropManager",
        ]

        combined_code = svc_code
        missing_host_chapters: List[str] = []
        missing_service_chapters: List[str] = []
        cylinder_telegraphs: Dict[str, int] = {}
        spillover_bugs: List[str] = []
        cry_spam_bugs: List[str] = []
        missing_death_boss_reset: List[str] = []
        worldbuilder_primitives: Dict[str, int] = {}
        missing_pbr_loaders: List[str] = []
        loader_clamp_violations: List[str] = []
        missing_curve_chapters: List[str] = []

        for label, base_dir, prefix in chapters:
            ch_files = self.glob_rel(f"{base_dir}/*.cs")
            ch_code = "\n".join(self.read_code_stripped(f) or "" for f in ch_files)
            combined_code += "\n" + ch_code

            if "IWorldCombatHost" not in ch_code:
                missing_host_chapters.append(label)
            if "UnifiedWorldCombatService" not in ch_code:
                missing_service_chapters.append(label)

            combat_rel = f"{base_dir}/{prefix}RuntimeController.Combat.cs"
            combat_code = self.read_code_stripped(combat_rel) or ""

            if "ProgressionBalanceCurve" not in combat_code and "ProgressionBalanceCurve" not in svc_code:
                missing_curve_chapters.append(label)

            cyl_count = len(re.findall(r"PrimitiveType\.Cylinder\b", combat_code))
            cylinder_telegraphs[label] = cyl_count

            # Check spillover triple-dip: AwardExperience(..., _session.PlayerSquad) inside loop over PlayerSquad
            if re.search(
                r"(?:foreach|for)\s*\([^)]*PlayerSquad[^)]*\)\s*\{[^}]{0,600}AwardExperience\s*\([^;\n]*PlayerSquad",
                combat_code,
                flags=re.DOTALL,
            ):
                spillover_bugs.append(label)

            # BattleCry Phase 1 spam check on FerrumIX & NoZero
            if label in ("FerrumIX", "NoZero"):
                if re.search(r"hpFrac\s*<\s*0\.99f\s*&&\s*e\.AttackCooldown\s*>", combat_code):
                    cry_spam_bugs.append(label)
                elif not re.search(r"BattleCry(?:Phase1)?Played", combat_code):
                    cry_spam_bugs.append(f"{label}(no_oneshot_flag)")

            # Death rewind boss reset check
            rewind_body = self.extract_method_body(
                combat_rel, r"\bvoid\s+Trigger[A-Za-z0-9_]*DeathRewind\s*\("
            ) or ""
            if not (
                ("BossPhase" in rewind_body and "MaxHp" in rewind_body)
                or ("ResetAliveBosses" in combat_code or "ResetAliveBosses" in svc_code)
            ):
                missing_death_boss_reset.append(label)

            wb_rel = f"{base_dir}/{prefix}WorldBuilder.cs"
            wb_code = self.read_code_stripped(wb_rel) or ""
            wb_prims = len(
                re.findall(
                    r"\bCreatePrimitive\s*\(\s*PrimitiveType\.(?:Cube|Cylinder|Sphere)\b",
                    wb_code,
                )
            )
            worldbuilder_primitives[label] = wb_prims

            loader_rel = f"{base_dir}/{prefix}AssetSlotLoader.cs"
            loader_code = self.read_code_stripped(loader_rel) or ""
            if "AAAVisualMaterialUpgrader" not in loader_code:
                missing_pbr_loaders.append(label)
            m_clamp = re.search(
                r"spec\.IsInteractable\s*&&\s*currentMaxHoriz\s*\*\s*scale\s*>\s*(\d+(?:\.\d+)?)f",
                loader_code,
            )
            if not m_clamp or float(m_clamp.group(1)) > 23.5:
                loader_clamp_violations.append(
                    f"{label}:{m_clamp.group(1) if m_clamp else None}"
                )

        missing_parity_symbols = [s for s in parity_symbols if s not in combined_code]

        # Miragem entry mob level check
        miragem_data = self.read_text("Game/Assets/Scripts/Core/MiragemDeVidro/MiragemWorldData.cs") or ""
        miragem_levels = [int(m.group(1)) for m in re.finditer(r"\bLevel\s*=\s*(\d+)", miragem_data)]
        miragem_min_level = min(miragem_levels) if miragem_levels else 999

        # BossUniqueItemRules Phase 5/6 species IDs check
        boss_rules = self.read_text("Game/Assets/Scripts/Core/Items/BossUniqueItemRules.cs") or ""
        boss_p5_fixed = "mirage_psychic_parasite" in boss_rules
        boss_p6_fixed = "vyr_corrupted_alchemist" in boss_rules

        return {
            "host_exists": host_exists,
            "svc_exists": svc_exists,
            "missing_host_chapters": missing_host_chapters,
            "missing_service_chapters": missing_service_chapters,
            "missing_parity_symbols": missing_parity_symbols,
            "missing_curve_chapters": missing_curve_chapters,
            "cylinder_telegraphs": cylinder_telegraphs,
            "spillover_bugs": spillover_bugs,
            "cry_spam_bugs": cry_spam_bugs,
            "missing_death_boss_reset": missing_death_boss_reset,
            "worldbuilder_primitives": worldbuilder_primitives,
            "missing_pbr_loaders": missing_pbr_loaders,
            "loader_clamp_violations": loader_clamp_violations,
            "miragem_min_level": miragem_min_level,
            "boss_p5_fixed": boss_p5_fixed,
            "boss_p6_fixed": boss_p6_fixed,
        }

    def audit_vaelmora_world_and_combat(self) -> Dict[str, Any]:
        required_keys = [
            "abismo_cristal_ressonante",
            "bau_reliquia",
            "boss_gigante_arvore",
            "inscricao_ruinas",
            "labirinto_ancora_de_luz",
            "labirinto_arco_anu",
            "labirinto_fundo_ruinas",
            "labirinto_parede_cristal",
            "nave_exploracao_pousada",
            "ponto_descanso",
            "templo_nucleo_pendulo",
            "tronco_rachado",
            "estatua_sabio_anu",
        ]
        vm_assets = set()
        for pat in (
            "Game/Assets/Resources/Models/VaelMora/**/*.fbx",
            "Game/Assets/Resources/Prefabs/VaelMora/**/*.prefab",
            "Game/Assets/Resources/Models/VaelMora/**/*.prefab",
        ):
            for rel in self.glob_rel(pat):
                vm_assets.add(Path(rel).stem.lower())
        missing_assets = [k for k in required_keys if k not in vm_assets]

        wb_rel = "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraWorldBuilder.cs"
        wb_raw = self.read_text(wb_rel) or ""
        wb_code = self.read_code_stripped(wb_rel) or ""
        prim_calls = len(re.findall(r"\bPrim\s*\(", wb_code))
        sage_capsule = bool(
            re.search(
                r"Statue_ANU_Sage_(?:Standing|Fallen_Ramp)[\s\S]{0,400}Prim\s*\(\s*PrimitiveType\.Capsule",
                wb_raw,
            )
        )

        vm_cs_files = self.glob_rel("Game/Assets/Scripts/Presentation/VaelMora/*.cs")
        vm_all_code = "\n".join(self.read_code_stripped(f) or "" for f in vm_cs_files)
        has_iworld_interactable = "IWorldInteractable" in vm_all_code
        has_visual_guard = bool(
            re.search(r"InteractableVisualGuard\s*\.\s*VerifyRuntime(?:Scene|Point)\s*\(", vm_all_code)
        )

        arena_rel = "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.Arena.cs"
        arena_code = self.read_code_stripped(arena_rel) or ""
        arena_lits = self.extract_c_sharp_string_literals(arena_rel)
        has_wrong_hydra = any(s == "vaelmora_glass_hydra" for s in arena_lits)
        has_vael_species = (
            any(s == "vaelmora_boss_vael" for s in arena_lits)
            or "VaelBossSpeciesId" in arena_code
        )
        has_double_grant = bool(
            re.search(r"foreach\s*\([^)]*CombatDropItemIds", arena_code)
        )
        has_vael_xp = "AwardExperience" in arena_code
        has_vael_dust = "CrystalDust" in arena_code

        guards_rel = "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.Guardians.cs"
        guards_code = self.read_code_stripped(guards_rel) or ""
        combat_rel = "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.Combat.cs"
        combat_code = self.read_code_stripped(combat_rel) or ""
        mobs_rel = "Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.Mobs.cs"
        mobs_code = self.read_code_stripped(mobs_rel) or ""
        mob_and_guard_code = guards_code + "\n" + mobs_code

        has_level_gap = "LevelGapRewardPolicy" in mob_and_guard_code
        has_prog_curve = "ProgressionBalanceCurve" in mob_and_guard_code
        has_flat_15_jp = bool(
            re.search(r"AwardExperience\s*\([^;\n]*,\s*15\s*\)", guards_code)
        )
        has_cast_rules = "SkillCastRules" in combat_code
        has_vfx_24 = (
            "SpawnArchetypeImpact" in combat_code
            or "SkillVfxArchetype" in combat_code
        )

        return {
            "missing_assets": missing_assets,
            "prim_calls": prim_calls,
            "sage_capsule": sage_capsule,
            "has_iworld_interactable": has_iworld_interactable,
            "has_visual_guard": has_visual_guard,
            "has_wrong_hydra": has_wrong_hydra,
            "has_vael_species": has_vael_species,
            "has_double_grant": has_double_grant,
            "has_vael_xp": has_vael_xp,
            "has_vael_dust": has_vael_dust,
            "has_level_gap": has_level_gap,
            "has_prog_curve": has_prog_curve,
            "has_flat_15_jp": has_flat_15_jp,
            "has_cast_rules": has_cast_rules,
            "has_vfx_24": has_vfx_24,
        }

    def audit_space_and_hubs(self) -> Dict[str, Any]:
        space_files = self.glob_rel("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController*.cs")
        space_raw = "\n".join(self.read_text(f) or "" for f in space_files)
        space_code = "\n".join(self.read_code_stripped(f) or "" for f in space_files)

        entry_rel = "Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"
        is_open_body = self.extract_method_body(entry_rel, r"\bbool\s+IsMappedPlanetOpenNow\s*\(")
        is_mapped_planet_open_found = bool(is_open_body)

        phase3_6_gate_tokens = [
            ("FerrumIX", ("planet_ferrum", "Scene_FerrumIX", "FerrumIX")),
            ("NoZero", ("planet_cristal", "Scene_NoZero", "NoZero")),
            ("Miragem", ("planet_duna", "Scene_MiragemDeVidro", "Miragem")),
            ("SelvaVyr", ("planet_vyr", "Scene_SelvaVyr", "SelvaVyr")),
        ]
        if not is_mapped_planet_open_found:
            missing_space_gates = ["IsMappedPlanetOpenNow method not found"]
        else:
            is_open_nocomment = _strip_comments_preserve_strings(is_open_body or "")
            missing_space_gates = [
                lbl
                for lbl, toks in phase3_6_gate_tokens
                if not any(t in is_open_nocomment for t in toks)
            ]
        space_uses_prog_curve = "ProgressionBalanceCurve" in space_code
        space_wires_secret_planet = (
            "planet_secret_aether" in space_raw
            or "SecretPlanetBiomeRegistry" in space_code
        )
        space_wires_arconte = "arconte_eter" in space_raw or "UnlocksSpecialClassId" in space_code

        secret_shader_rel = "Game/Assets/Resources/Shaders/Environment/PD_SecretPlanetAether.shader"
        secret_shader = self.read_text(secret_shader_rel) or ""
        secret_shader_triplanar = "_UseWorldSpaceTriplanar" in secret_shader

        ms_rel = "Game/Assets/Scripts/Presentation/MotherShipInteriorRuntimeController.cs"
        ms_raw = self.read_text(ms_rel) or ""
        stale_forge_11 = bool(re.search(r"Forja\s*\+0\s*(?:→|->)\s*\+11", ms_raw))
        stale_decks_123 = bool(re.search(r"Convés:\s*1\s*·\s*2\s*·\s*3\)", ms_raw))
        has_forge_17 = bool(re.search(r"\+0\s*(?:→|->)\s*\+17|\+17", ms_raw))

        tn_fbxs = self.glob_rel("Game/Assets/Resources/Models/TerraNova/**/*.fbx")
        psr_rel = "Game/Assets/Scripts/Presentation/PlanetSurfaceRenderer.cs"
        psr_raw = self.read_text(psr_rel) or ""
        psr_cubes = self.count_create_primitives(psr_rel, "Cube")
        psr_loads_terranova = "Models/TerraNova" in psr_raw
        squad_rel = "Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleController.cs"
        squad_cubes = self.count_token_in_code(squad_rel, r"\bPrimitiveType\.Cube\b")

        aurea_files = self.glob_rel("Game/Assets/Scripts/Presentation/AureaNexo/AureaNexoRuntimeController*.cs")
        aurea_code = "\n".join(self.read_code_stripped(f) or "" for f in aurea_files)
        aurea_uses_dialogue = "PartyDialogueBoxPanel" in aurea_code

        dream_hud_rel = "Game/Assets/Scripts/Presentation/Dream/DreamWorldSceneRuntimeController.UnifiedHud.cs"
        tp_body = self.extract_method_body(dream_hud_rel, r"\b(?:void|bool)\s+TeleportToMotherShipFromDream\s*\(") or ""
        dream_clears_ticket = bool(
            re.search(
                r"DreamWorldState\.(?:ForceAwake|ClearTicket|ResetTicket|Ticket\s*=\s*null)|PendingDreamReturn\s*=\s*false",
                tp_body,
            )
        )

        dream_ctrl_rel = "Game/Assets/Scripts/Presentation/Dream/DreamWorldSceneRuntimeController.cs"
        dream_ctrl_code = self.read_code_stripped(dream_ctrl_rel) or ""
        dream_hardcoded_combo_0 = bool(
            re.search(r"ResolveWeaponAwareComboClip\s*\(\s*_heroAnim\s*,\s*0\s*,", dream_ctrl_code)
        )

        return {
            "is_mapped_planet_open_found": is_mapped_planet_open_found,
            "missing_space_gates": missing_space_gates,
            "space_uses_prog_curve": space_uses_prog_curve,
            "space_wires_secret_planet": space_wires_secret_planet,
            "space_wires_arconte": space_wires_arconte,
            "secret_shader_exists": bool(secret_shader),
            "secret_shader_triplanar": secret_shader_triplanar,
            "stale_forge_11": stale_forge_11,
            "stale_decks_123": stale_decks_123,
            "has_forge_17": has_forge_17,
            "terranova_fbx_count": len(tn_fbxs),
            "terranova_fbx_files": tn_fbxs,
            "psr_cubes": psr_cubes,
            "psr_loads_terranova": psr_loads_terranova,
            "squad_cubes": squad_cubes,
            "aurea_uses_dialogue": aurea_uses_dialogue,
            "dream_clears_ticket": dream_clears_ticket,
            "dream_hardcoded_combo_0": dream_hardcoded_combo_0,
        }

    def audit_weapon_and_cast_presentation(self) -> Dict[str, Any]:
        wmsc_candidates = [
            "Game/Assets/Scripts/Core/Combat/WeaponMotionStyleCatalog.cs",
            "Game/Assets/Scripts/Presentation/WeaponMotionStyleCatalog.cs",
        ]
        wmsc_files = [p for p in wmsc_candidates if (self.repo_root / p).is_file()]
        wmsc_raw = "\n".join(self.read_text(p) or "" for p in wmsc_files)
        wmsc_code = "\n".join(self.read_code_stripped(p) or "" for p in wmsc_files)
        wmsc_nocomment = _strip_comments_preserve_strings(wmsc_raw)

        gun_candidates = [
            "Game/Assets/Scripts/Core/Combat/GunAnimationRules.cs",
            "Game/Assets/Scripts/Presentation/GunAnimationRules.cs",
        ]
        gun_files = [p for p in gun_candidates if (self.repo_root / p).is_file()]
        gun_raw = "\n".join(self.read_text(p) or "" for p in gun_files)
        gun_code = "\n".join(self.read_code_stripped(p) or "" for p in gun_files)
        gun_nocomment = _strip_comments_preserve_strings(gun_raw)

        # Count "blessing" string literals in WeaponMotionStyleCatalog
        blessing_hits = 0
        for p in wmsc_files:
            lits = self.extract_c_sharp_string_literals(p)
            blessing_hits += sum(1 for s in lits if s.strip().lower() == "blessing")

        # Parse ComboHit1Clip / ComboHit2Clip / ComboHit3Clip blocks on comment-stripped source
        combo_triples = re.findall(
            r'ComboHit1Clip\s*=\s*"([^"]*)"[\s\S]{0,260}?ComboHit2Clip\s*=\s*"([^"]*)"[\s\S]{0,260}?ComboHit3Clip\s*=\s*"([^"]*)"',
            wmsc_nocomment,
        )
        # Also parse array/list-based combo or fire clip sets (e.g. FireComboClips = { "a", "b", "c" })
        combo_array_sets: List[Tuple[str, ...]] = []
        for arr_m in re.finditer(
            r'(?:Combo|Attack|Fire|Shoot)\w*Clips?\b[^;={]*=\s*(?:new(?:\s+string\s*\[\s*\])?)?\s*\{([^}]+)\}',
            wmsc_nocomment + "\n" + gun_nocomment,
        ):
            clips = tuple(re.findall(r'"([^"]+)"', arr_m.group(1)))
            if clips:
                combo_array_sets.append(clips)

        all_combo_sets: List[Tuple[str, ...]] = list(combo_triples) + combo_array_sets
        repeated_combo_presets = [
            grp
            for grp in all_combo_sets
            if len({x.strip().lower() for x in grp if x.strip()}) < 3
        ]
        valid_combo_sets_count = len(all_combo_sets) - len(repeated_combo_presets)

        # Check all 19+ weapon categories strictly on comment-stripped code (never comments!):
        # 17 WeaponKinds + explicit 1H vs 2H Sword, 1H vs 2H Shield, 1H Pistol vs Dual Pistols.
        required_weapon_categories: List[Tuple[str, str]] = [
            ("Sword1H", r"\b(?:WeaponKind\.Sword|OneHandSword|Sword1H|OneHandBlade)\b"),
            ("Sword2H", r"\b(?:TwoHandSword|Sword2H|Greatsword|GreatSword)\b"),
            ("Axe", r"\b(?:WeaponKind\.Axe|Axe)\b"),
            ("Shield1H", r"\b(?:WeaponKind\.Shield|OneHandShield|Shield1H|SwordAndShield)\b"),
            ("Shield2H", r"\b(?:TwoHandShield|Shield2H|TowerShield)\b"),
            ("Staff", r"\b(?:WeaponKind\.Staff|Staff)\b"),
            ("Bow", r"\b(?:WeaponKind\.Bow|GunFamily\.Bow|Bow)\b"),
            ("Rifle", r"\b(?:WeaponKind\.Rifle|GunFamily\.Rifle|Rifle)\b"),
            ("Pistol1H", r"\b(?:GunFamily\.Pistol|OneHandPistol|Pistol1H|Pistol)\b"),
            ("DualPistols", r"\b(?:WeaponKind\.DualPistols|GunFamily\.DualPistol|DualPistols?)\b"),
            ("Spellbook", r"\bSpellbook\b"),
            ("AntimatterOrb", r"\bAntimatterOrb\b"),
            ("HiddenBlade", r"\bHiddenBlade\b"),
            ("Scythe", r"\bScythe\b"),
            ("Whip", r"\bWhip\b"),
            ("Trident", r"\bTrident\b"),
            ("WarFans", r"\bWarFans\b"),
            ("Chakram", r"\bChakram\b"),
            ("Rapier", r"\bRapier\b"),
            ("AnchorBlade", r"\bAnchorBlade\b"),
        ]
        combined_weapon_code = wmsc_code + "\n" + gun_code
        missing_weapon_kinds = [
            label
            for label, pat in required_weapon_categories
            if not re.search(pat, combined_weapon_code)
        ]

        # Check GunAnimationRules defines >= 3 fire combo clips/resolver on comment-stripped code
        gun_has_combo_api = bool(
            re.search(
                r"\b(?:FireClips|FireComboClips|ResolveFireComboClip|ResolveFireClip|ComboHit2Clip|PistolFireClips|DualPistolFireClips|RifleFireClips|BowShootClips)\b",
                gun_code,
            )
        )
        gun_combo_array_count = sum(
            1
            for arr_m in re.finditer(
                r'(?:Fire|Shoot|Combo)\w*Clips?\b[^;={]*=\s*(?:new(?:\s+string\s*\[\s*\])?)?\s*\{([^}]+)\}',
                gun_nocomment,
            )
            if len({c.strip().lower() for c in re.findall(r'"([^"]+)"', arr_m.group(1)) if c.strip()}) >= 3
        )

        # HeroAnimationController cast lifecycle hooks & weapon-over-Arcana priority
        hero_anim_files = self.glob_rel("Game/Assets/Scripts/Presentation/HeroAnimationController*.cs")
        hero_anim_code = "\n".join(self.read_code_stripped(f) or "" for f in hero_anim_files)
        cast_hooks = ["PlayCastChannelLoop", "PlayCastRelease", "CancelCastAnimation"]
        missing_cast_hooks = [
            h
            for h in cast_hooks
            if not re.search(rf"\bpublic\b[^;\n]*\b{h}\s*\(", hero_anim_code)
        ]

        arcana_pers_rel = "Game/Assets/Scripts/Presentation/HeroAnimationController.ArcanaClassPersonality.cs"
        arcana_pers_code = self.read_code_stripped(arcana_pers_rel) or ""
        unconditional_arcana_combo_override = (
            "profile.ComboSteps" in arcana_pers_code
            and "WeaponMotionStyleCatalog" not in arcana_pers_code
            and "HasEquippedWeapon" not in arcana_pers_code
            and "PreferWeaponCombo" not in arcana_pers_code
            and "WeaponKind" not in arcana_pers_code
        )
        # Check M/F gender differentiation strictly in weapon catalogs & weapon-combo resolver methods
        # (NOT globally across hero_anim_code, which already has Arcana idle isFemale checks!)
        kd_main_rel = "Game/Assets/Scripts/Presentation/KharDunWorldCombatController.cs"
        weapon_combo_resolver_parts: List[str] = []
        rw_body = self.extract_method_body(kd_main_rel, r"\bstring\s+ResolveWeaponAwareComboClip\s*\(")
        if rw_body:
            weapon_combo_resolver_parts.append(lex_csharp_strip(rw_body, "<ResolveWeaponAwareComboClip>")[0])
        for haf in hero_anim_files:
            hb = self.extract_method_body(haf, r"\bResolveWeaponCombo\w*\s*\(")
            if hb:
                weapon_combo_resolver_parts.append(lex_csharp_strip(hb, haf)[0])
        weapon_gender_scope = "\n".join([wmsc_code, gun_code] + weapon_combo_resolver_parts)
        weapon_supports_gender = bool(
            re.search(
                r"\bisFemale\b|\bGender\b|FemaleCombo|FemaleFire|FemaleClip",
                weapon_gender_scope,
            )
        )

        # Cast HUD, SfxBus & KharDun wiring
        cast_hud_rel = "Game/Assets/Scripts/Presentation/UI/PlayerCastBarHud.cs"
        cast_hud_exists = (self.repo_root / cast_hud_rel).is_file()
        sfx_rel = "Game/Assets/Scripts/Presentation/Audio/SfxBus.cs"
        sfx_code = self.read_code_stripped(sfx_rel) or ""
        missing_sfx_cast = [
            tok for tok in ("CastStart", "CastRelease", "CastInterrupt") if tok not in sfx_code
        ]
        kd_skills_files = self.glob_rel("Game/Assets/Scripts/Presentation/KharDunWorldCombatController*.cs")
        kd_skills_code = "\n".join(self.read_code_stripped(f) or "" for f in kd_skills_files)
        kd_wires_cast_rules = "SkillCastRules" in kd_skills_code
        kd_wires_cast_hud = "PlayerCastBarHud" in kd_skills_code

        # ApplyCurveTo check
        apply_curve_body = self.extract_method_body(kd_main_rel, r"\bvoid\s+ApplyCurveTo\s*\(\s*CombatUnitState") or ""
        apply_curve_subtracts_max = bool(
            re.search(r"-\s*\w+\.Max(?:Hp|Mp)\b", apply_curve_body)
        )
        apply_curve_syncs_basemag = bool(
            re.search(r"\b\w+\.BaseMag\s*=\s*[^;]*BaseMag", apply_curve_body)
        )

        # VFX primitive check & SkillWorldVfx genuine 3D sculpted mesh binding (beyond 2D GroundDisc)
        aether_files = [
            "Game/Assets/Scripts/Presentation/AetherMagicArtEffect3DController.cs",
            "Game/Assets/Scripts/Presentation/AetherMagicArtEffect3DController.ExpandedSkills.cs",
        ]
        aether_primitive_refs = sum(
            self.count_token_in_code(f, r"\bPrimitiveType\.") for f in aether_files
        )
        swv_rel = "Game/Assets/Scripts/Presentation/SkillWorldVfx.cs"
        swv_raw = self.read_text(swv_rel) or ""
        swv_code = self.read_code_stripped(swv_rel) or ""
        swv_lits = self.extract_c_sharp_string_literals(swv_rel)
        swv_loads_models_vfx = any("Models/VFX" in s for s in swv_lits)
        swv_acquires_sculpted_mesh = bool(
            re.search(r"\bVfxMeshKind\.(?!GroundDisc\b)[A-Za-z_]\w*", swv_code)
        )
        swv_uses_3d_meshes = (
            swv_loads_models_vfx
            or ("VfxMeshPool" in swv_code)
            or swv_acquires_sculpted_mesh
        )
        swv_uses_spacetime_shaders = any(
            tok in swv_raw
            for tok in (
                "VFX_TemporalGravityDistortion",
                "VFX_BlackHoleEventHorizon",
                "VFX_WormholeSpacetime",
                "VFX_RealityDistortionWave",
            )
        )

        # Loot vacuum check (for E2E-2)
        loot_rel = "Game/Assets/Scripts/Presentation/World/WorldLootDropManager.cs"
        loot_code = self.read_code_stripped(loot_rel) or ""
        m_vac = re.search(r"AutoPickupRadius\w*\s*=\s*(\d+(?:\.\d+)?)f", loot_code)
        loot_vacuum_radius = float(m_vac.group(1)) if m_vac else None

        return {
            "wmsc_files": wmsc_files,
            "gun_files": gun_files,
            "blessing_hits": blessing_hits,
            "combo_triples_count": len(combo_triples),
            "valid_combo_sets_count": valid_combo_sets_count,
            "gun_combo_array_count": gun_combo_array_count,
            "repeated_combo_presets": repeated_combo_presets,
            "missing_weapon_kinds": missing_weapon_kinds,
            "gun_has_combo_api": gun_has_combo_api,
            "missing_cast_hooks": missing_cast_hooks,
            "unconditional_arcana_combo_override": unconditional_arcana_combo_override,
            "weapon_supports_gender": weapon_supports_gender,
            "cast_hud_exists": cast_hud_exists,
            "missing_sfx_cast": missing_sfx_cast,
            "kd_wires_cast_rules": kd_wires_cast_rules,
            "kd_wires_cast_hud": kd_wires_cast_hud,
            "apply_curve_found": bool(apply_curve_body),
            "apply_curve_subtracts_max": apply_curve_subtracts_max,
            "apply_curve_syncs_basemag": apply_curve_syncs_basemag,
            "aether_primitive_refs": aether_primitive_refs,
            "swv_uses_3d_meshes": swv_uses_3d_meshes,
            "swv_uses_spacetime_shaders": swv_uses_spacetime_shaders,
            "loot_vacuum_radius": loot_vacuum_radius,
        }


# =============================================================================
# Engine C: MediaEngine (ffprobe / ffmpeg)
# =============================================================================


class MediaEngine:
    """Pure-stdlib ffprobe, ffmpeg & MP4 atom inspection engine."""

    def __init__(self, repo_root: Path, tmp_dir: Path) -> None:
        self.repo_root = repo_root
        self.tmp_dir = tmp_dir
        self._ffprobe = (
            "/usr/bin/ffprobe"
            if Path("/usr/bin/ffprobe").is_file()
            else (shutil.which("ffprobe") or "ffprobe")
        )
        self._ffmpeg = (
            "/usr/bin/ffmpeg"
            if Path("/usr/bin/ffmpeg").is_file()
            else (shutil.which("ffmpeg") or "ffmpeg")
        )
        self._probe_cache: Dict[str, Dict[str, Any]] = {}
        self._decode_cache: Dict[Tuple[str, float], Dict[str, Any]] = {}
        self._faststart_cache: Dict[str, Dict[str, Any]] = {}
        self._luma_cache: Dict[str, Dict[str, Any]] = {}

    @staticmethod
    def _norm(rel: str) -> str:
        s = str(rel).replace("\\", "/")
        while s.startswith("./"):
            s = s[2:]
        return s.lstrip("/")

    @staticmethod
    def _parse_fps(raw: Optional[str]) -> float:
        if not raw:
            return 0.0
        if "/" in raw:
            parts = raw.split("/", 1)
            try:
                num = float(parts[0])
                den = float(parts[1])
                return num / den if den != 0 else 0.0
            except ValueError:
                return 0.0
        try:
            return float(raw)
        except ValueError:
            return 0.0

    def ffprobe_file(self, rel_path: str) -> Dict[str, Any]:
        norm = self._norm(rel_path)
        if norm in self._probe_cache:
            return self._probe_cache[norm]

        abs_p = self.repo_root / norm
        if not abs_p.is_file():
            res = {
                "exists": False,
                "ok": False,
                "error": f"File not found: {norm}",
                "file_size": 0,
                "format_name": None,
                "duration": 0.0,
                "bit_rate": 0,
                "video": None,
                "audio": None,
            }
            self._probe_cache[norm] = res
            return res

        file_size = abs_p.stat().st_size
        cmd = [
            self._ffprobe,
            "-v",
            "error",
            "-print_format",
            "json",
            "-show_format",
            "-show_streams",
            str(abs_p),
        ]
        try:
            proc = subprocess.run(cmd, capture_output=True, text=True, timeout=20)
        except Exception as exc:
            res = {
                "exists": True,
                "ok": False,
                "error": f"ffprobe failed: {exc}",
                "file_size": file_size,
                "format_name": None,
                "duration": 0.0,
                "bit_rate": 0,
                "video": None,
                "audio": None,
            }
            self._probe_cache[norm] = res
            return res

        if proc.returncode != 0:
            res = {
                "exists": True,
                "ok": False,
                "error": (proc.stderr or f"ffprobe exit {proc.returncode}").strip(),
                "file_size": file_size,
                "format_name": None,
                "duration": 0.0,
                "bit_rate": 0,
                "video": None,
                "audio": None,
            }
            self._probe_cache[norm] = res
            return res

        try:
            data = json.loads(proc.stdout)
        except Exception as exc:
            res = {
                "exists": True,
                "ok": False,
                "error": f"ffprobe JSON parse error: {exc}",
                "file_size": file_size,
                "format_name": None,
                "duration": 0.0,
                "bit_rate": 0,
                "video": None,
                "audio": None,
            }
            self._probe_cache[norm] = res
            return res

        fmt = data.get("format") or {}
        streams = data.get("streams") or []
        v_info = None
        a_info = None
        for st in streams:
            ctype = st.get("codec_type")
            if ctype == "video" and v_info is None:
                w = int(st.get("width") or 0)
                h = int(st.get("height") or 0)
                fps = self._parse_fps(st.get("avg_frame_rate") or st.get("r_frame_rate"))
                dur = float(st.get("duration") or fmt.get("duration") or 0.0)
                nb_raw = st.get("nb_frames")
                nb_frames = int(nb_raw) if (nb_raw and str(nb_raw).isdigit()) else int(round(dur * fps))
                v_info = {
                    "codec_name": st.get("codec_name"),
                    "pix_fmt": st.get("pix_fmt"),
                    "width": w,
                    "height": h,
                    "fps": round(fps, 4),
                    "nb_frames": nb_frames,
                    "duration": dur,
                    "aspect_ratio": round(w / h, 4) if h > 0 else 0.0,
                }
            elif ctype == "audio" and a_info is None:
                a_info = {
                    "codec_name": st.get("codec_name"),
                    "sample_rate": int(st.get("sample_rate") or 0),
                    "channels": int(st.get("channels") or 0),
                    "duration": float(st.get("duration") or fmt.get("duration") or 0.0),
                }

        res = {
            "exists": True,
            "ok": True,
            "error": None,
            "file_size": file_size,
            "format_name": fmt.get("format_name"),
            "duration": float(fmt.get("duration") or 0.0),
            "bit_rate": int(fmt.get("bit_rate") or 0),
            "video": v_info,
            "audio": a_info,
        }
        self._probe_cache[norm] = res
        return res

    def ffmpeg_decode_check(self, rel_path: str, seconds: float = 1.0) -> Dict[str, Any]:
        norm = self._norm(rel_path)
        key = (norm, float(seconds))
        if key in self._decode_cache:
            return self._decode_cache[key]

        abs_p = self.repo_root / norm
        if not abs_p.is_file():
            res = {"ok": False, "exit_code": -1, "stderr": f"File not found: {norm}"}
            self._decode_cache[key] = res
            return res

        cmd = [
            self._ffmpeg,
            "-v",
            "error",
            "-t",
            f"{seconds:.3f}",
            "-i",
            str(abs_p),
            "-f",
            "null",
            "-",
        ]
        try:
            proc = subprocess.run(cmd, capture_output=True, text=True, timeout=30)
            stderr = (proc.stderr or "").strip()
            res = {
                "ok": proc.returncode == 0 and stderr == "",
                "exit_code": proc.returncode,
                "stderr": stderr,
            }
        except Exception as exc:
            res = {"ok": False, "exit_code": -1, "stderr": str(exc)}

        self._decode_cache[key] = res
        return res

    def check_mp4_faststart(self, rel_path: str) -> Dict[str, Any]:
        norm = self._norm(rel_path)
        if norm in self._faststart_cache:
            return self._faststart_cache[norm]
        abs_p = self.repo_root / norm
        if not abs_p.is_file():
            res = {
                "ok": False,
                "moov_offset": None,
                "mdat_offset": None,
                "is_faststart": False,
                "boxes": [],
            }
            self._faststart_cache[norm] = res
            return res

        atoms = parse_mp4_top_atoms(abs_p)
        names = [a[0] for a in atoms]
        moov_off = next((off for name, off, _ in atoms if name == "moov"), None)
        mdat_off = next((off for name, off, _ in atoms if name == "mdat"), None)
        is_fast = (moov_off is not None) and (mdat_off is not None) and (moov_off < mdat_off)
        res = {
            "ok": moov_off is not None and mdat_off is not None,
            "moov_offset": moov_off,
            "mdat_offset": mdat_off,
            "is_faststart": is_fast,
            "boxes": names,
        }
        self._faststart_cache[norm] = res
        return res

    def probe_mp4_frames_luminance(self, rel_path: str) -> Dict[str, Any]:
        """Pure-stdlib 3-frame luminance & inter-frame motion check via ffmpeg raw gray pipe."""
        norm = self._norm(rel_path)
        if norm in self._luma_cache:
            return self._luma_cache[norm]

        probe = self.ffprobe_file(norm)
        if not probe["ok"] or not probe["video"]:
            res = {
                "ok": False,
                "frame_means": [],
                "min_mean": 0.0,
                "max_motion_delta": 0.0,
                "error": probe.get("error") or "No video stream",
            }
            self._luma_cache[norm] = res
            return res

        abs_p = self.repo_root / norm
        dur = max(0.3, float(probe["duration"] or probe["video"].get("duration") or 1.0))
        timestamps = [
            max(0.05, dur * 0.10),
            max(0.10, dur * 0.50),
            max(0.15, dur * 0.88),
        ]
        frame_bytes_len = 160 * 90
        frames: List[bytes] = []
        means: List[float] = []

        for ts in timestamps:
            cmd = [
                self._ffmpeg,
                "-v",
                "error",
                "-ss",
                f"{ts:.3f}",
                "-i",
                str(abs_p),
                "-frames:v",
                "1",
                "-vf",
                "scale=160:90",
                "-f",
                "rawvideo",
                "-pix_fmt",
                "gray",
                "pipe:1",
            ]
            try:
                proc = subprocess.run(cmd, capture_output=True, timeout=20)
            except Exception as exc:
                res = {
                    "ok": False,
                    "frame_means": means,
                    "min_mean": 0.0,
                    "max_motion_delta": 0.0,
                    "error": f"ffmpeg frame extract failed: {exc}",
                }
                self._luma_cache[norm] = res
                return res
            if proc.returncode != 0 or len(proc.stdout) < frame_bytes_len:
                err_txt = proc.stderr.decode("utf-8", errors="replace").strip()
                res = {
                    "ok": False,
                    "frame_means": means,
                    "min_mean": 0.0,
                    "max_motion_delta": 0.0,
                    "error": f"ffmpeg frame at {ts:.2f}s failed (bytes={len(proc.stdout)}): {err_txt}",
                }
                self._luma_cache[norm] = res
                return res
            buf = proc.stdout[:frame_bytes_len]
            frames.append(buf)
            means.append(round(sum(buf) / float(frame_bytes_len), 3))

        deltas: List[float] = []
        for idx_a, idx_b in ((0, 1), (1, 2), (0, 2)):
            fa, fb = frames[idx_a], frames[idx_b]
            diff = sum(abs(a - b) for a, b in zip(fa, fb)) / float(frame_bytes_len)
            deltas.append(round(diff, 3))

        res = {
            "ok": True,
            "frame_means": means,
            "min_mean": min(means) if means else 0.0,
            "max_motion_delta": max(deltas) if deltas else 0.0,
            "motion_deltas": deltas,
            "error": None,
        }
        self._luma_cache[norm] = res
        return res

    def validate_ogg_vorbis(
        self,
        rel_path: str,
        min_duration: float = 15.0,
        min_sample_rate: int = 44100,
    ) -> Dict[str, Any]:
        probe = self.ffprobe_file(rel_path)
        if not probe["ok"] or not probe["audio"]:
            return {
                "ok": False,
                "exists": probe["exists"],
                "error": probe.get("error") or "Missing audio stream",
                "probe": probe,
            }
        audio = probe["audio"]
        dec = self.ffmpeg_decode_check(rel_path, seconds=2.0)
        dur = float(probe["duration"] or audio.get("duration") or 0.0)
        sr = int(audio.get("sample_rate") or 0)
        codec = str(audio.get("codec_name") or "").lower()
        ok = (
            codec == "vorbis"
            and sr >= min_sample_rate
            and dur >= min_duration
            and dec["ok"]
        )
        return {
            "ok": ok,
            "exists": True,
            "codec_name": codec,
            "sample_rate": sr,
            "duration": round(dur, 3),
            "decode_ok": dec["ok"],
            "decode_stderr": dec["stderr"],
        }


# =============================================================================
# Engine D: NodeServerEngine (node_server)
# =============================================================================


class NodeServerEngine:
    """Executes Server/tests/*.test.mjs via `node --test --test-reporter=tap`."""

    def __init__(self, repo_root: Path) -> None:
        self.repo_root = repo_root
        self._node_bin = shutil.which("node") or "node"
        self._cache: Dict[Tuple[str, ...], Dict[str, Any]] = {}

    def run_node_tests(
        self,
        test_files: Optional[Sequence[str]] = None,
        timeout_seconds: int = 360,
    ) -> Dict[str, Any]:
        if test_files is None:
            resolved = [
                p.relative_to(self.repo_root).as_posix()
                for p in sorted((self.repo_root / "Server" / "tests").glob("*.test.mjs"))
                if p.is_file()
            ]
        else:
            resolved = [_norm_rel_prefix(str(f)) for f in test_files]

        cache_key = tuple(sorted(resolved))
        if cache_key in self._cache:
            return self._cache[cache_key]

        if not resolved:
            res = {
                "ok": False,
                "exit_code": -1,
                "files_count": 0,
                "tests": 0,
                "passed": 0,
                "failed": 0,
                "cancelled": 0,
                "skipped": 0,
                "duration_ms": 0.0,
                "failed_lines": [],
                "stderr": "No Server/tests/*.test.mjs files found",
            }
            self._cache[cache_key] = res
            return res

        cmd = [self._node_bin, "--test", "--test-reporter=tap", *resolved]
        try:
            proc = subprocess.run(
                cmd,
                cwd=str(self.repo_root),
                capture_output=True,
                text=True,
                timeout=timeout_seconds,
            )
        except subprocess.TimeoutExpired:
            res = {
                "ok": False,
                "exit_code": -1,
                "files_count": len(resolved),
                "tests": 0,
                "passed": 0,
                "failed": 0,
                "cancelled": 0,
                "skipped": 0,
                "duration_ms": float(timeout_seconds * 1000),
                "failed_lines": [],
                "stderr": f"node --test timed out after {timeout_seconds}s",
            }
            # Do not cache transient TimeoutExpired errors so temporary VM load spikes never cascade.
            return res
        except OSError as exc:
            res = {
                "ok": False,
                "exit_code": -1,
                "files_count": len(resolved),
                "tests": 0,
                "passed": 0,
                "failed": 0,
                "cancelled": 0,
                "skipped": 0,
                "duration_ms": 0.0,
                "failed_lines": [],
                "stderr": f"Failed to execute node: {exc}",
            }
            self._cache[cache_key] = res
            return res

        stdout = proc.stdout or ""
        stderr = proc.stderr or ""

        def _tap_int(key: str) -> int:
            matches = re.findall(rf"(?m)^# {key} (\d+)\s*$", stdout)
            return int(matches[-1]) if matches else 0

        def _tap_float(key: str) -> float:
            matches = re.findall(rf"(?m)^# {key} ([\d.]+)\s*$", stdout)
            return float(matches[-1]) if matches else 0.0

        tests = _tap_int("tests")
        passed = _tap_int("pass")
        failed = _tap_int("fail")
        cancelled = _tap_int("cancelled")
        skipped = _tap_int("skipped")
        duration_ms = _tap_float("duration_ms")
        failed_lines = [
            ln.strip()
            for ln in stdout.splitlines()
            if ln.lstrip().startswith("not ok ")
        ][:20]

        ok = proc.returncode == 0 and failed == 0 and cancelled == 0 and tests > 0
        res = {
            "ok": ok,
            "exit_code": proc.returncode,
            "files_count": len(resolved),
            "tests": tests,
            "passed": passed,
            "failed": failed,
            "cancelled": cancelled,
            "skipped": skipped,
            "duration_ms": duration_ms,
            "failed_lines": failed_lines,
            "stderr": stderr.strip()[:800],
        }
        self._cache[cache_key] = res
        return res
