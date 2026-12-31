#!/usr/bin/env python3
"""Fix existing loading MP4s and build 10 missing 1080p30 atmospheric loading videos.

Targets Game/Assets/StreamingAssets/Videos/Loading/:
  1. Re-encodes all 12 existing MP4s in place (atomic same-dir temp + replace) while
     preserving their existing .mp4.meta files and GUIDs verbatim:
       1920x1080, 30 fps, H.264 High L4.1, yuv420p, BT.709, NO audio, +faststart,
       -crf 23 -maxrate 5500k -bufsize 11000k.
  2. Builds the 10 missing 8.0s seamless-loop MP4s from the matching 1920x1080 art in
     Game/Assets/Resources/Textures/, with bespoke Ken-Burns motion, drifting cosmic
     dust/embers/spores, periodic mist, aurora/light shafts, breathing warm-cool glow,
     and subtle vignette:
       1920x1080, 30 fps, H.264 High L4.1, yuv420p, BT.709, NO audio, +faststart,
       -crf 23 -maxrate 4500k -bufsize 9000k.
     Creates unique .mp4.meta files (verified against all Game/Assets/**/*.meta GUIDs)
     only if a .meta file does not already exist.
  3. Streams raw RGB24 directly to ffmpeg stdin so zero scratch frame files hit disk.
  4. Validates all 22 MP4s with ffprobe + binary MP4 atom check (moov before mdat) and
     optionally renders a 10-tile QA thumbnail sheet sampled from the encoded MP4s.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import struct
import subprocess
import sys
import time
import uuid
from dataclasses import dataclass, field
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFont

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_DIR = REPO_ROOT / "Game" / "Assets"
LOADING_DIR = ASSETS_DIR / "StreamingAssets" / "Videos" / "Loading"
TEX_DIR = ASSETS_DIR / "Resources" / "Textures"

WIDTH = 1920
HEIGHT = 1080
FX_W = 480
FX_H = 270
FPS = 30
DURATION_SEC = 8.0
NUM_FRAMES = int(round(FPS * DURATION_SEC))  # 240 frames

EXISTING_VIDEOS: Tuple[str, ...] = (
    "dream_errante.mp4",
    "dream_lucido.mp4",
    "dream_pesadelo.mp4",
    "dream_wake.mp4",
    "loading_cosmic_map.mp4",
    "loading_default.mp4",
    "loading_fenda_destrocos.mp4",
    "loading_khardun_cavern.mp4",
    "loading_no_zero.mp4",
    "loading_prologue_anu.mp4",
    "loading_santuario_eclipse.mp4",
    "loading_vael_mora.mp4",
)


@dataclass(frozen=True)
class GlowSpec:
    cx: float
    cy: float
    rx: float
    ry: float
    color: Tuple[int, int, int]
    base: float
    amp: float
    cycles: int = 1
    phase: float = 0.0


@dataclass(frozen=True)
class ParticleGroupSpec:
    count: int
    colors: Tuple[Tuple[int, int, int], ...]
    x_range: Tuple[float, float]
    y_range: Tuple[float, float]
    vy_cycles: Tuple[int, int]  # negative = upward drift
    vx_cycles: Tuple[int, int]
    sway_amp_px: float
    sway_cycles: Tuple[int, int]
    size_range: Tuple[int, int]
    alpha_range: Tuple[float, float]
    twinkle_cycles: Tuple[int, int]


@dataclass(frozen=True)
class MistSpec:
    color: Tuple[int, int, int]
    alpha: float
    y_top: float
    y_bottom: float
    x_cycles: int = 1
    x_left: float = 0.0
    x_right: float = 1.0


@dataclass(frozen=True)
class RaySpec:
    origin_x: float
    origin_y: float
    angle_deg: float
    spread_deg: float
    color: Tuple[int, int, int]
    alpha: float
    cycles: int = 1


@dataclass(frozen=True)
class AuroraSpec:
    y_top: float
    y_bottom: float
    color_a: Tuple[int, int, int]
    color_b: Tuple[int, int, int]
    alpha: float


@dataclass(frozen=True)
class VideoPreset:
    filename: str
    source_rel: str
    seed: int
    zoom_min: float
    zoom_max: float
    pan_x_px: float
    pan_y_px: float
    vignette: float
    warm_cool_amp: float
    glows: Tuple[GlowSpec, ...]
    particles: Tuple[ParticleGroupSpec, ...]
    mist: Optional[MistSpec] = None
    rays: Optional[RaySpec] = None
    aurora: Optional[AuroraSpec] = None
    rainbow_aura: bool = False
    label_tint: Tuple[int, int, int] = (240, 207, 134)


NEW_PRESETS: Tuple[VideoPreset, ...] = (
    VideoPreset(
        filename="loading_khardun_surface.mp4",
        source_rel="UI/Loading/loading_khardun_surface.jpg",
        seed=101,
        zoom_min=1.032,
        zoom_max=1.072,
        pan_x_px=18.0,
        pan_y_px=8.0,
        vignette=0.28,
        warm_cool_amp=0.045,
        glows=(
            GlowSpec(0.14, 0.22, 0.28, 0.30, (255, 196, 108), 0.14, 0.12, 1, 0.0),
            GlowSpec(0.64, 0.56, 0.30, 0.24, (255, 142, 54), 0.10, 0.10, 2, 0.9),
        ),
        mist=MistSpec((195, 145, 82), 0.15, 0.36, 0.95, x_cycles=1),
        particles=(
            ParticleGroupSpec(
                count=70,
                colors=((255, 165, 65), (255, 110, 42), (255, 215, 128)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 1.0),
                vy_cycles=(-2, -1),
                vx_cycles=(1, 1),
                sway_amp_px=16.0,
                sway_cycles=(1, 2),
                size_range=(5, 15),
                alpha_range=(0.25, 0.78),
                twinkle_cycles=(1, 3),
            ),
            ParticleGroupSpec(
                count=45,
                colors=((235, 200, 130), (195, 162, 112)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 1.0),
                vy_cycles=(-1, 0),
                vx_cycles=(1, 1),
                sway_amp_px=10.0,
                sway_cycles=(1, 1),
                size_range=(7, 19),
                alpha_range=(0.12, 0.35),
                twinkle_cycles=(1, 2),
            ),
        ),
        label_tint=(242, 168, 76),
    ),
    VideoPreset(
        filename="loading_terra_nova.mp4",
        source_rel="UI/Loading/loading_terra_nova.jpg",
        seed=202,
        zoom_min=1.030,
        zoom_max=1.068,
        pan_x_px=-16.0,
        pan_y_px=7.0,
        vignette=0.22,
        warm_cool_amp=0.040,
        glows=(
            GlowSpec(0.17, 0.44, 0.25, 0.28, (255, 212, 140), 0.14, 0.11, 1, 0.2),
            GlowSpec(0.05, 0.34, 0.10, 0.24, (70, 235, 255), 0.12, 0.10, 2, 1.5),
            GlowSpec(0.95, 0.36, 0.10, 0.24, (70, 235, 255), 0.12, 0.10, 2, 2.7),
        ),
        mist=MistSpec((110, 195, 228), 0.10, 0.44, 0.90, x_cycles=1),
        rays=RaySpec(0.15, 0.06, 118.0, 32.0, (255, 226, 175), 0.11, 1),
        particles=(
            ParticleGroupSpec(
                count=65,
                colors=((110, 238, 255), (180, 248, 255), (255, 230, 168)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 1.0),
                vy_cycles=(-1, -1),
                vx_cycles=(0, 1),
                sway_amp_px=14.0,
                sway_cycles=(1, 2),
                size_range=(5, 13),
                alpha_range=(0.22, 0.68),
                twinkle_cycles=(1, 3),
            ),
        ),
        label_tint=(86, 222, 255),
    ),
    VideoPreset(
        filename="loading_ferrum_ix.mp4",
        source_rel="UI/Loading/loading_ferrum_ix.jpg",
        seed=303,
        zoom_min=1.035,
        zoom_max=1.076,
        pan_x_px=16.0,
        pan_y_px=-9.0,
        vignette=0.30,
        warm_cool_amp=0.055,
        glows=(
            GlowSpec(0.58, 0.68, 0.28, 0.24, (255, 128, 36), 0.16, 0.14, 2, 0.0),
            GlowSpec(0.19, 0.46, 0.14, 0.22, (255, 152, 52), 0.14, 0.11, 2, 1.3),
            GlowSpec(0.58, 0.42, 0.12, 0.16, (255, 185, 80), 0.12, 0.12, 3, 2.1),
        ),
        mist=MistSpec((218, 124, 62), 0.14, 0.30, 0.90, x_cycles=1),
        particles=(
            ParticleGroupSpec(
                count=95,
                colors=((255, 158, 52), (255, 102, 28), (255, 226, 136)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 1.0),
                vy_cycles=(-3, -1),
                vx_cycles=(0, 1),
                sway_amp_px=18.0,
                sway_cycles=(2, 3),
                size_range=(5, 13),
                alpha_range=(0.30, 0.88),
                twinkle_cycles=(2, 4),
            ),
        ),
        label_tint=(255, 128, 54),
    ),
    VideoPreset(
        filename="loading_miragem_vidro.mp4",
        source_rel="UI/Loading/loading_miragem_vidro.jpg",
        seed=404,
        zoom_min=1.028,
        zoom_max=1.064,
        pan_x_px=-14.0,
        pan_y_px=6.0,
        vignette=0.22,
        warm_cool_amp=0.040,
        glows=(
            GlowSpec(0.60, 0.35, 0.20, 0.26, (128, 255, 244), 0.11, 0.11, 1, 0.5),
            GlowSpec(0.24, 0.22, 0.16, 0.18, (150, 220, 255), 0.08, 0.08, 2, 1.7),
        ),
        aurora=AuroraSpec(0.0, 0.42, (62, 255, 212), (168, 124, 255), 0.18),
        mist=MistSpec((130, 212, 232), 0.11, 0.58, 0.84, x_cycles=1),
        particles=(
            ParticleGroupSpec(
                count=70,
                colors=((165, 255, 246), (220, 248, 255), (186, 152, 255)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 1.0),
                vy_cycles=(-1, 0),
                vx_cycles=(-1, 1),
                sway_amp_px=12.0,
                sway_cycles=(1, 2),
                size_range=(5, 13),
                alpha_range=(0.24, 0.72),
                twinkle_cycles=(2, 4),
            ),
        ),
        label_tint=(118, 244, 222),
    ),
    VideoPreset(
        filename="loading_selva_vyr.mp4",
        source_rel="UI/Loading/loading_selva_vyr.jpg",
        seed=505,
        zoom_min=1.030,
        zoom_max=1.070,
        pan_x_px=16.0,
        pan_y_px=8.0,
        vignette=0.25,
        warm_cool_amp=0.042,
        glows=(
            GlowSpec(0.76, 0.28, 0.24, 0.26, (78, 255, 188), 0.12, 0.11, 1, 0.0),
            GlowSpec(0.18, 0.52, 0.18, 0.22, (82, 228, 188), 0.10, 0.09, 2, 1.2),
            GlowSpec(0.45, 0.24, 0.16, 0.16, (168, 200, 255), 0.07, 0.06, 1, 2.4),
        ),
        rays=RaySpec(0.82, 0.02, 128.0, 38.0, (125, 255, 205), 0.11, 1),
        mist=MistSpec((76, 188, 165), 0.12, 0.42, 0.94, x_cycles=1),
        particles=(
            ParticleGroupSpec(
                count=85,
                colors=((112, 255, 186), (112, 242, 255), (235, 255, 168)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 1.0),
                vy_cycles=(-1, -1),
                vx_cycles=(-1, 1),
                sway_amp_px=20.0,
                sway_cycles=(1, 2),
                size_range=(5, 17),
                alpha_range=(0.24, 0.78),
                twinkle_cycles=(1, 3),
            ),
        ),
        label_tint=(86, 238, 152),
    ),
    VideoPreset(
        filename="loading_mar_nevoa_omega.mp4",
        source_rel="UI/Loading/loading_mar_nevoa_omega.jpg",
        seed=606,
        zoom_min=1.032,
        zoom_max=1.072,
        pan_x_px=-20.0,
        pan_y_px=8.0,
        vignette=0.26,
        warm_cool_amp=0.050,
        glows=(
            GlowSpec(0.22, 0.14, 0.16, 0.16, (255, 224, 138), 0.16, 0.14, 2, 0.0),
            GlowSpec(0.44, 0.16, 0.12, 0.12, (255, 220, 128), 0.12, 0.10, 2, 1.0),
            GlowSpec(0.78, 0.62, 0.18, 0.18, (255, 198, 86), 0.14, 0.12, 2, 0.6),
            GlowSpec(0.90, 0.34, 0.22, 0.26, (75, 156, 255), 0.10, 0.09, 1, 2.0),
        ),
        mist=MistSpec((62, 138, 218), 0.16, 0.34, 0.96, x_cycles=1),
        particles=(
            ParticleGroupSpec(
                count=55,
                colors=((255, 218, 120), (255, 192, 82), (255, 240, 190)),
                x_range=(0.0, 0.85),
                y_range=(0.35, 0.98),
                vy_cycles=(1, 1),
                vx_cycles=(-1, -1),
                sway_amp_px=12.0,
                sway_cycles=(1, 2),
                size_range=(5, 13),
                alpha_range=(0.28, 0.82),
                twinkle_cycles=(2, 3),
            ),
            ParticleGroupSpec(
                count=40,
                colors=((130, 205, 255), (205, 232, 255)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 0.8),
                vy_cycles=(0, 1),
                vx_cycles=(-1, -1),
                sway_amp_px=10.0,
                sway_cycles=(1, 2),
                size_range=(5, 11),
                alpha_range=(0.18, 0.50),
                twinkle_cycles=(1, 3),
            ),
        ),
        label_tint=(92, 174, 255),
    ),
    VideoPreset(
        filename="loading_coracao_anu.mp4",
        source_rel="UI/Loading/loading_coracao_anu.jpg",
        seed=707,
        zoom_min=1.032,
        zoom_max=1.074,
        pan_x_px=12.0,
        pan_y_px=-8.0,
        vignette=0.24,
        warm_cool_amp=0.050,
        glows=(
            GlowSpec(0.50, 0.44, 0.24, 0.28, (255, 232, 158), 0.14, 0.14, 1, 0.0),
            GlowSpec(0.50, 0.72, 0.18, 0.16, (175, 205, 255), 0.12, 0.10, 2, 1.4),
        ),
        rainbow_aura=True,
        particles=(
            ParticleGroupSpec(
                count=85,
                colors=(
                    (255, 232, 148),
                    (255, 182, 92),
                    (145, 238, 255),
                    (218, 152, 255),
                    (255, 255, 228),
                ),
                x_range=(0.05, 0.95),
                y_range=(0.0, 1.0),
                vy_cycles=(-2, -1),
                vx_cycles=(0, 0),
                sway_amp_px=22.0,
                sway_cycles=(1, 2),
                size_range=(5, 15),
                alpha_range=(0.25, 0.80),
                twinkle_cycles=(2, 4),
            ),
        ),
        label_tint=(255, 228, 138),
    ),
    VideoPreset(
        filename="loading_aurea_nexo.mp4",
        source_rel="UI/Loading/loading_aurea_nexo.png",
        seed=808,
        zoom_min=1.028,
        zoom_max=1.066,
        pan_x_px=15.0,
        pan_y_px=7.0,
        vignette=0.22,
        warm_cool_amp=0.038,
        glows=(
            GlowSpec(0.50, 0.36, 0.14, 0.16, (132, 242, 255), 0.13, 0.12, 2, 0.0),
            GlowSpec(0.84, 0.25, 0.22, 0.22, (255, 218, 140), 0.11, 0.10, 1, 1.2),
        ),
        mist=MistSpec((175, 212, 242), 0.08, 0.62, 0.98, x_cycles=1),
        particles=(
            ParticleGroupSpec(
                count=60,
                colors=((255, 218, 136), (130, 238, 255), (255, 246, 206)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 1.0),
                vy_cycles=(-1, 0),
                vx_cycles=(1, 1),
                sway_amp_px=10.0,
                sway_cycles=(1, 2),
                size_range=(5, 11),
                alpha_range=(0.22, 0.68),
                twinkle_cycles=(1, 3),
            ),
        ),
        label_tint=(244, 202, 92),
    ),
    VideoPreset(
        filename="loading_arena_combat.mp4",
        source_rel="UI/Loading/loading_arena_combat.jpg",
        seed=909,
        zoom_min=1.032,
        zoom_max=1.072,
        pan_x_px=-14.0,
        pan_y_px=-8.0,
        vignette=0.26,
        warm_cool_amp=0.048,
        glows=(
            GlowSpec(0.49, 0.56, 0.26, 0.18, (92, 224, 255), 0.13, 0.12, 2, 0.0),
            GlowSpec(0.20, 0.42, 0.18, 0.18, (90, 200, 255), 0.09, 0.09, 2, 1.6),
            GlowSpec(0.80, 0.42, 0.18, 0.18, (90, 200, 255), 0.09, 0.09, 2, 2.8),
        ),
        mist=MistSpec((88, 186, 242), 0.10, 0.22, 0.72, x_cycles=1),
        particles=(
            ParticleGroupSpec(
                count=75,
                colors=((118, 232, 255), (218, 248, 255), (255, 224, 148)),
                x_range=(0.0, 1.0),
                y_range=(0.0, 1.0),
                vy_cycles=(-2, -1),
                vx_cycles=(-1, 1),
                sway_amp_px=14.0,
                sway_cycles=(1, 2),
                size_range=(5, 13),
                alpha_range=(0.24, 0.76),
                twinkle_cycles=(2, 4),
            ),
        ),
        label_tint=(118, 218, 255),
    ),
    VideoPreset(
        filename="hangar_360_banner_art.mp4",
        source_rel="UI/Hangar/hangar_360_banner_art.png",
        seed=1010,
        zoom_min=1.028,
        zoom_max=1.064,
        pan_x_px=14.0,
        pan_y_px=6.0,
        vignette=0.26,
        warm_cool_amp=0.042,
        glows=(
            GlowSpec(0.23, 0.43, 0.14, 0.20, (255, 148, 52), 0.16, 0.14, 2, 0.0),
            GlowSpec(0.52, 0.12, 0.26, 0.20, (180, 226, 255), 0.10, 0.07, 1, 1.6),
            GlowSpec(0.53, 0.62, 0.20, 0.16, (105, 222, 255), 0.08, 0.07, 2, 2.5),
        ),
        rays=RaySpec(0.52, 0.02, 92.0, 34.0, (195, 232, 255), 0.09, 1),
        mist=MistSpec((205, 178, 152), 0.10, 0.14, 0.64, x_cycles=1, x_left=0.08, x_right=0.46),
        particles=(
            ParticleGroupSpec(
                count=55,
                colors=((255, 158, 58), (255, 112, 34), (255, 228, 145)),
                x_range=(0.12, 0.44),
                y_range=(0.05, 0.85),
                vy_cycles=(-3, -1),
                vx_cycles=(0, 1),
                sway_amp_px=12.0,
                sway_cycles=(1, 2),
                size_range=(5, 11),
                alpha_range=(0.28, 0.85),
                twinkle_cycles=(2, 4),
            ),
            ParticleGroupSpec(
                count=40,
                colors=((185, 232, 255), (255, 240, 200)),
                x_range=(0.20, 0.92),
                y_range=(0.0, 1.0),
                vy_cycles=(-1, 0),
                vx_cycles=(0, 1),
                sway_amp_px=9.0,
                sway_cycles=(1, 1),
                size_range=(5, 11),
                alpha_range=(0.16, 0.48),
                twinkle_cycles=(1, 2),
            ),
        ),
        label_tint=(88, 220, 255),
    ),
)


def parse_mp4_atoms(path: Path) -> List[str]:
    atoms: List[str] = []
    size_total = path.stat().st_size
    with path.open("rb") as f:
        pos = 0
        while pos < size_total:
            f.seek(pos)
            hdr = f.read(8)
            if len(hdr) < 8:
                break
            box_size, box_type = struct.unpack(">I4s", hdr)
            name = box_type.decode("latin1", errors="replace")
            if box_size == 1:
                ext = f.read(8)
                if len(ext) < 8:
                    break
                box_size = struct.unpack(">Q", ext)[0]
            elif box_size == 0:
                box_size = size_total - pos
            atoms.append(name)
            if box_size < 8:
                break
            pos += box_size
    return atoms


def probe_video(path: Path) -> Dict[str, object]:
    raw = subprocess.check_output(
        [
            "ffprobe",
            "-v",
            "error",
            "-print_format",
            "json",
            "-show_format",
            "-show_streams",
            str(path),
        ],
        text=True,
    )
    info = json.loads(raw)
    streams = info.get("streams", [])
    vstreams = [s for s in streams if s.get("codec_type") == "video"]
    astreams = [s for s in streams if s.get("codec_type") == "audio"]
    fmt = info.get("format", {})
    vs = vstreams[0] if vstreams else {}
    atoms = parse_mp4_atoms(path)
    moov_before_mdat = (
        "moov" in atoms and "mdat" in atoms and atoms.index("moov") < atoms.index("mdat")
    )
    size_bytes = path.stat().st_size
    duration = float(fmt.get("duration") or vs.get("duration") or 0.0)
    bitrate_bps = int(fmt.get("bit_rate") or 0)
    return {
        "file": path.name,
        "bytes": size_bytes,
        "mb": size_bytes / 1_000_000.0,
        "width": int(vs.get("width") or 0),
        "height": int(vs.get("height") or 0),
        "r_frame_rate": str(vs.get("r_frame_rate") or ""),
        "avg_frame_rate": str(vs.get("avg_frame_rate") or ""),
        "codec": str(vs.get("codec_name") or ""),
        "profile": str(vs.get("profile") or ""),
        "pix_fmt": str(vs.get("pix_fmt") or ""),
        "audio_streams": len(astreams),
        "duration": duration,
        "bitrate_mbps": bitrate_bps / 1_000_000.0,
        "atoms": atoms,
        "moov_before_mdat": moov_before_mdat,
        "nb_frames": int(vs.get("nb_frames") or 0),
    }


def is_spec_compliant(p: Dict[str, object], max_mbps: float = 10.0) -> bool:
    return (
        p["width"] == WIDTH
        and p["height"] == HEIGHT
        and p["r_frame_rate"] == f"{FPS}/1"
        and p["codec"] == "h264"
        and str(p["profile"]).startswith("High")
        and p["pix_fmt"] == "yuv420p"
        and p["audio_streams"] == 0
        and bool(p["moov_before_mdat"])
        and float(p["bitrate_mbps"]) < max_mbps
    )


def collect_existing_guids() -> set[str]:
    guids: set[str] = set()
    rx = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
    for meta_path in ASSETS_DIR.rglob("*.meta"):
        try:
            text = meta_path.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = rx.search(text)
        if m:
            guids.add(m.group(1).lower())
    return guids


def read_meta_guid(meta_path: Path) -> str:
    text = meta_path.read_text(encoding="utf-8-sig", errors="ignore")
    m = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", text, re.MULTILINE)
    return m.group(1).lower() if m else ""


def ensure_meta_file(mp4_path: Path, known_guids: set[str]) -> Tuple[str, bool]:
    meta_path = Path(str(mp4_path) + ".meta")
    if meta_path.exists():
        g = read_meta_guid(meta_path)
        if not g:
            raise RuntimeError(f"Existing meta missing valid guid: {meta_path}")
        return g, False
    while True:
        candidate = uuid.uuid4().hex
        if candidate not in known_guids:
            break
    known_guids.add(candidate)
    content = (
        "fileFormatVersion: 2\n"
        f"guid: {candidate}\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    meta_path.write_bytes(content.encode("ascii"))
    return candidate, True


def reencode_existing(filename: str, force: bool = False) -> bool:
    src = LOADING_DIR / filename
    if not src.exists():
        raise FileNotFoundError(f"Missing existing video: {src}")
    meta_path = Path(str(src) + ".meta")
    before_guid = read_meta_guid(meta_path) if meta_path.exists() else ""
    before_probe = probe_video(src)
    if not force and is_spec_compliant(before_probe, max_mbps=6.2):
        print(f"[skip] {filename} already compliant ({before_probe['mb']:.2f} MB, {before_probe['bitrate_mbps']:.2f} Mbps)")
        return False

    tmp = LOADING_DIR / f".tmp_{filename}"
    try:
        t0 = time.time()
        cmd = [
            "ffmpeg",
            "-hide_banner",
            "-loglevel",
            "error",
            "-y",
            "-i",
            str(src),
            "-vf",
            (
                f"scale={WIDTH}:{HEIGHT}:force_original_aspect_ratio=increase,"
                f"crop={WIDTH}:{HEIGHT},setsar=1,fps={FPS},"
                "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p"
            ),
            "-r",
            str(FPS),
            "-c:v",
            "libx264",
            "-preset",
            "medium",
            "-profile:v",
            "high",
            "-level",
            "4.1",
            "-pix_fmt",
            "yuv420p",
            "-colorspace",
            "bt709",
            "-color_primaries",
            "bt709",
            "-color_trc",
            "bt709",
            "-color_range",
            "tv",
            "-crf",
            "23",
            "-maxrate",
            "5500k",
            "-bufsize",
            "11000k",
            "-g",
            str(FPS * 2),
            "-keyint_min",
            str(FPS),
            "-sc_threshold",
            "0",
            "-an",
            "-sn",
            "-dn",
            "-movflags",
            "+faststart",
            str(tmp),
        ]
        subprocess.run(cmd, check=True)
        after_probe = probe_video(tmp)
        if not is_spec_compliant(after_probe, max_mbps=10.0):
            raise RuntimeError(f"Re-encoded file failed compliance check: {after_probe}")
        os.replace(tmp, src)
        after_guid = read_meta_guid(meta_path) if meta_path.exists() else ""
        if before_guid != after_guid:
            raise RuntimeError(f"GUID changed unexpectedly for {filename}: {before_guid} != {after_guid}")
        dt = time.time() - t0
        print(
            f"[fix]  {filename:32s} {before_probe['mb']:5.2f} -> {after_probe['mb']:5.2f} MB "
            f"({after_probe['bitrate_mbps']:.2f} Mbps, {dt:.1f}s)"
        )
        return True
    finally:
        if tmp.exists():
            tmp.unlink()


def _make_seamless_noise_tile(h: int, w: int, rng: np.random.Generator) -> np.ndarray:
    """Tileable smooth FBM cloud field in [0, 1] using periodic FFT harmonics."""
    field = np.zeros((h, w), dtype=np.float32)
    yy = np.linspace(0.0, 2.0 * math.pi, h, endpoint=False, dtype=np.float32)[:, None]
    xx = np.linspace(0.0, 2.0 * math.pi, w, endpoint=False, dtype=np.float32)[None, :]
    for fx, fy, amp in ((1, 1, 0.36), (2, 1, 0.24), (3, 2, 0.16), (4, 3, 0.12), (5, 2, 0.08), (6, 4, 0.05)):
        px = float(rng.uniform(0.0, 2.0 * math.pi))
        py = float(rng.uniform(0.0, 2.0 * math.pi))
        field += amp * np.cos(fx * xx + px) * np.cos(fy * yy + py)
        px2 = float(rng.uniform(0.0, 2.0 * math.pi))
        py2 = float(rng.uniform(0.0, 2.0 * math.pi))
        field += (amp * 0.55) * np.sin(fx * xx - fy * yy + px2 + py2)
    mn = float(field.min())
    mx = float(field.max())
    return (field - mn) / max(1e-5, mx - mn)


def _make_bokeh_sprite(diameter: int) -> np.ndarray:
    """Soft luminous circular bokeh kernel float32 in [0, 1], shape (d, d)."""
    d = max(3, diameter | 1)
    r = (d - 1) * 0.5
    yy, xx = np.mgrid[0:d, 0:d].astype(np.float32)
    dist2 = ((xx - r) ** 2 + (yy - r) ** 2) / max(1.0, r * r)
    core = np.exp(-dist2 * 5.2)
    halo = np.exp(-dist2 * 1.9) * 0.42
    edge = np.clip(1.0 - dist2, 0.0, 1.0)
    sprite = np.clip((core + halo) * edge, 0.0, 1.0)
    return sprite.astype(np.float32)


def _build_vignette_u16(strength: float) -> np.ndarray:
    """Fixed-point [0..256] subtle radial vignette map at (HEIGHT, WIDTH, 1)."""
    yy = np.linspace(-1.0, 1.0, HEIGHT, dtype=np.float32)[:, None]
    xx = np.linspace(-1.0, 1.0, WIDTH, dtype=np.float32)[None, :]
    r2 = xx * xx * 0.88 + yy * yy * 1.08
    vig = 1.0 - strength * np.clip((r2 - 0.32) / 1.35, 0.0, 1.0) ** 1.65
    return np.clip(np.round(vig * 256.0), 0, 256).astype(np.uint16)[:, :, None]


def _prepare_particles(preset: VideoPreset, rng: np.random.Generator) -> List[Dict[str, object]]:
    items: List[Dict[str, object]] = []
    sprite_cache: Dict[int, np.ndarray] = {}
    for grp in preset.particles:
        for _ in range(grp.count):
            sz = int(rng.integers(grp.size_range[0], grp.size_range[1] + 1)) | 1
            if sz not in sprite_cache:
                sprite_cache[sz] = _make_bokeh_sprite(sz)
            color = grp.colors[int(rng.integers(0, len(grp.colors)))]
            vy_c = int(rng.integers(grp.vy_cycles[0], grp.vy_cycles[1] + 1))
            vx_c = int(rng.integers(grp.vx_cycles[0], grp.vx_cycles[1] + 1))
            sw_c = int(rng.integers(grp.sway_cycles[0], grp.sway_cycles[1] + 1))
            tw_c = int(rng.integers(grp.twinkle_cycles[0], grp.twinkle_cycles[1] + 1))
            items.append(
                {
                    "x0": float(rng.uniform(grp.x_range[0], grp.x_range[1])),
                    "y0": float(rng.uniform(grp.y_range[0], grp.y_range[1])),
                    "x_min": grp.x_range[0],
                    "x_span": grp.x_range[1] - grp.x_range[0],
                    "y_min": grp.y_range[0],
                    "y_span": grp.y_range[1] - grp.y_range[0],
                    "vx_c": vx_c,
                    "vy_c": vy_c,
                    "sway_amp": grp.sway_amp_px * float(rng.uniform(0.5, 1.25)),
                    "sway_c": sw_c,
                    "sway_ph": float(rng.uniform(0.0, 2.0 * math.pi)),
                    "tw_c": tw_c,
                    "tw_ph": float(rng.uniform(0.0, 2.0 * math.pi)),
                    "alpha": float(rng.uniform(grp.alpha_range[0], grp.alpha_range[1])),
                    "color": np.array(color, dtype=np.float32),
                    "sprite": sprite_cache[sz],
                    "half": sz // 2,
                }
            )
    return items


def _stamp_particles(frame: np.ndarray, particles: Sequence[Dict[str, object]], u: float) -> None:
    two_pi_u = 2.0 * math.pi * u
    for p in particles:
        x_norm = float(p["x_min"]) + ((float(p["x0"]) - float(p["x_min"]) + int(p["vx_c"]) * u * float(p["x_span"])) % float(p["x_span"]))
        y_norm = float(p["y_min"]) + ((float(p["y0"]) - float(p["y_min"]) + int(p["vy_c"]) * u * float(p["y_span"])) % float(p["y_span"]))
        cx = int(round(x_norm * WIDTH + float(p["sway_amp"]) * math.sin(int(p["sway_c"]) * two_pi_u + float(p["sway_ph"]))))
        cy = int(round(y_norm * HEIGHT))
        # Fade gently near wrap edges so wrap-around never pops inside visible band
        local_y = (y_norm - float(p["y_min"])) / max(1e-5, float(p["y_span"]))
        edge_fade = max(0.0, math.sin(math.pi * max(0.0, min(1.0, local_y)))) ** 0.45 if int(p["vy_c"]) != 0 else 1.0
        twinkle = 0.58 + 0.42 * math.sin(int(p["tw_c"]) * two_pi_u + float(p["tw_ph"]))
        amp = float(p["alpha"]) * twinkle * edge_fade
        if amp < 0.03:
            continue
        half = int(p["half"])
        x0 = cx - half
        y0 = cy - half
        x1 = x0 + half * 2 + 1
        y1 = y0 + half * 2 + 1
        sx0 = max(0, -x0)
        sy0 = max(0, -y0)
        dx0 = max(0, x0)
        dy0 = max(0, y0)
        dx1 = min(WIDTH, x1)
        dy1 = min(HEIGHT, y1)
        if dx0 >= dx1 or dy0 >= dy1:
            continue
        sprite = p["sprite"]
        sx1 = sx0 + (dx1 - dx0)
        sy1 = sy0 + (dy1 - dy0)
        mask = sprite[sy0:sy1, sx0:sx1, None]
        color = p["color"]
        add = (mask * (color * amp)).astype(np.uint16)
        roi = frame[dy0:dy1, dx0:dx1]
        np.clip(roi.astype(np.uint16) + add, 0, 255, out=roi)


def render_new_video(preset: VideoPreset, known_guids: set[str], force: bool = False) -> Tuple[bool, str]:
    dst = LOADING_DIR / preset.filename
    src = TEX_DIR / preset.source_rel
    if not src.exists():
        raise FileNotFoundError(f"Source art missing for {preset.filename}: {src}")

    if not force and dst.exists():
        pr = probe_video(dst)
        if is_spec_compliant(pr, max_mbps=6.0):
            guid, _ = ensure_meta_file(dst, known_guids)
            print(f"[skip] {preset.filename} already compliant ({pr['mb']:.2f} MB)")
            return False, guid

    t0 = time.time()
    rng = np.random.default_rng(preset.seed)

    # Fit exact 1920x1080 source image cleanly (cover)
    src_img = Image.open(src).convert("RGB")
    if src_img.size != (WIDTH, HEIGHT):
        sw, sh = src_img.size
        scale = max(WIDTH / sw, HEIGHT / sh)
        nw, nh = int(round(sw * scale)), int(round(sh * scale))
        src_img = src_img.resize((nw, nh), Image.Resampling.LANCZOS)
        left = (nw - WIDTH) // 2
        top = (nh - HEIGHT) // 2
        src_img = src_img.crop((left, top, left + WIDTH, top + HEIGHT))

    # Precompute low-res spatial coordinate grids for atmospheric passes
    fx_y, fx_x = np.mgrid[0:FX_H, 0:FX_W].astype(np.float32)
    fx_un = fx_x / float(FX_W)
    fx_vn = fx_y / float(FX_H)

    glow_fields: List[Tuple[np.ndarray, GlowSpec]] = []
    for g in preset.glows:
        d2 = ((fx_un - g.cx) / g.rx) ** 2 + ((fx_vn - g.cy) / g.ry) ** 2
        f = np.exp(-d2 * 1.45).astype(np.float32)[:, :, None] * np.array(g.color, dtype=np.float32)
        glow_fields.append((f, g))

    mist_tile: Optional[np.ndarray] = None
    mist_env: Optional[np.ndarray] = None
    mist_col: Optional[np.ndarray] = None
    if preset.mist is not None:
        m = preset.mist
        mist_tile = _make_seamless_noise_tile(FX_H, FX_W, rng)
        v_band = np.clip((fx_vn - m.y_top) / max(1e-4, m.y_bottom - m.y_top), 0.0, 1.0)
        h_band = np.ones_like(fx_un)
        if m.x_left > 0.0 or m.x_right < 1.0:
            hx = np.clip((fx_un - m.x_left) / max(1e-4, m.x_right - m.x_left), 0.0, 1.0)
            h_band = np.maximum(0.0, np.sin(math.pi * hx)) ** 1.15
        mist_env = (np.maximum(0.0, np.sin(math.pi * v_band)) ** 1.25) * h_band * m.alpha
        mist_col = np.array(m.color, dtype=np.float32)

    ray_field: Optional[np.ndarray] = None
    if preset.rays is not None:
        rs = preset.rays
        dx = fx_un - rs.origin_x
        dy = (fx_vn - rs.origin_y) * (HEIGHT / WIDTH)
        dist = np.sqrt(dx * dx + dy * dy) + 1e-4
        ang = np.degrees(np.arctan2(dy, dx))
        diff = ((ang - rs.angle_deg + 180.0) % 360.0) - 180.0
        cone = np.exp(-0.5 * (diff / max(4.0, rs.spread_deg)) ** 2)
        streaks = 0.55 + 0.45 * np.sin(diff * 0.62) * np.cos(diff * 0.27)
        falloff = np.exp(-dist * 1.55)
        ray_field = (cone * streaks * falloff * rs.alpha).astype(np.float32)[:, :, None] * np.array(
            rs.color, dtype=np.float32
        )

    aurora_env: Optional[np.ndarray] = None
    if preset.aurora is not None:
        au = preset.aurora
        ab = np.clip((fx_vn - au.y_top) / max(1e-4, au.y_bottom - au.y_top), 0.0, 1.0)
        aurora_env = (np.maximum(0.0, np.sin(math.pi * ab)) ** 1.35 * (1.0 - 0.35 * ab)).astype(np.float32) * au.alpha

    rainbow_env: Optional[np.ndarray] = None
    rainbow_rgb: Optional[np.ndarray] = None
    if preset.rainbow_aura:
        rx_env = np.exp(-0.5 * ((fx_un - 0.50) / 0.16) ** 2)
        ry_env = np.clip(1.0 - (fx_vn / 0.78) ** 2, 0.0, 1.0)
        rainbow_env = (rx_env * ry_env * 0.11).astype(np.float32)
        hue = np.clip((fx_un - 0.30) / 0.40, 0.0, 1.0)
        rr = np.clip(1.5 - np.abs(hue * 4.0 - 1.0), 0.0, 1.0)
        gg = np.clip(1.5 - np.abs(hue * 4.0 - 2.0), 0.0, 1.0)
        bb = np.clip(1.5 - np.abs(hue * 4.0 - 3.0), 0.0, 1.0)
        rainbow_rgb = np.stack([rr, gg, bb], axis=-1).astype(np.float32) * 255.0

    vig_u16 = _build_vignette_u16(preset.vignette)
    particles = _prepare_particles(preset, rng)

    tmp = LOADING_DIR / f".tmp_{preset.filename}"
    cmd = [
        "ffmpeg",
        "-hide_banner",
        "-loglevel",
        "error",
        "-y",
        "-f",
        "rawvideo",
        "-vcodec",
        "rawvideo",
        "-s",
        f"{WIDTH}x{HEIGHT}",
        "-pix_fmt",
        "rgb24",
        "-r",
        str(FPS),
        "-i",
        "-",
        "-vf",
        f"fps={FPS},setsar=1,scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
        "-r",
        str(FPS),
        "-c:v",
        "libx264",
        "-preset",
        "fast",
        "-profile:v",
        "high",
        "-level",
        "4.1",
        "-pix_fmt",
        "yuv420p",
        "-colorspace",
        "bt709",
        "-color_primaries",
        "bt709",
        "-color_trc",
        "bt709",
        "-color_range",
        "tv",
        "-crf",
        "23",
        "-maxrate",
        "4500k",
        "-bufsize",
        "9000k",
        "-g",
        str(FPS * 2),
        "-keyint_min",
        str(FPS),
        "-sc_threshold",
        "0",
        "-an",
        "-sn",
        "-dn",
        "-movflags",
        "+faststart",
        str(tmp),
    ]

    # Prebuild PIL RGB vignette image (0..255) once for C-accelerated multiply
    vig_l = np.clip(np.round((vig_u16[:, :, 0].astype(np.float32) / 256.0) * 255.0), 0, 255).astype(np.uint8)
    vig_rgb = Image.fromarray(np.dstack([vig_l, vig_l, vig_l]), mode="RGB")
    base_lut_g = list(range(256))

    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    try:
        assert proc.stdin is not None
        for i in range(NUM_FRAMES):
            u = i / float(NUM_FRAMES)
            ang = 2.0 * math.pi * u

            # Seamless periodic Ken-Burns orbit (exact match at u=0 and u=1)
            zoom = preset.zoom_min + (preset.zoom_max - preset.zoom_min) * (0.5 - 0.5 * math.cos(ang))
            inv_z = 1.0 / zoom
            crop_w = WIDTH * inv_z
            crop_h = HEIGHT * inv_z
            max_px = (WIDTH - crop_w) * 0.48
            max_py = (HEIGHT - crop_h) * 0.48
            dx = max(-max_px, min(max_px, preset.pan_x_px * math.sin(ang)))
            dy = max(-max_py, min(max_py, preset.pan_y_px * math.sin(ang + 0.85) - preset.pan_y_px * math.sin(0.85) * 0.35))
            tx = (WIDTH - crop_w) * 0.5 + dx
            ty = (HEIGHT - crop_h) * 0.5 + dy

            warped = src_img.resize(
                (WIDTH, HEIGHT),
                resample=Image.Resampling.BICUBIC,
                box=(tx, ty, tx + crop_w, ty + crop_h),
            )

            # Subtle breathing warm-cool global tint + vignette via PIL C SIMD path
            wc = math.sin(ang) * preset.warm_cool_amp
            r_gain = 1.0 + wc
            b_gain = 1.0 - wc * 0.9
            lut = (
                [min(255, int(v * r_gain + 0.5)) for v in range(256)]
                + base_lut_g
                + [min(255, int(v * b_gain + 0.5)) for v in range(256)]
            )
            graded = ImageChops.multiply(warped.point(lut), vig_rgb)

            # Low-res additive atmospheric overlay (glow + mist + rays + aurora + prism)
            add_fx = np.zeros((FX_H, FX_W, 3), dtype=np.float32)
            for gf, gs in glow_fields:
                pulse = gs.base + gs.amp * (0.5 + 0.5 * math.sin(gs.cycles * ang + gs.phase))
                add_fx += gf * pulse

            if mist_tile is not None and mist_env is not None and mist_col is not None and preset.mist is not None:
                shift_x = int(round(preset.mist.x_cycles * u * FX_W))
                shift_y = int(round(3.0 * math.sin(ang)))
                rolled = np.roll(np.roll(mist_tile, shift_x, axis=1), shift_y, axis=0)
                m_alpha = (rolled * mist_env)[:, :, None]
                add_fx += m_alpha * mist_col

            if ray_field is not None and preset.rays is not None:
                r_pulse = 0.65 + 0.35 * math.sin(preset.rays.cycles * ang)
                add_fx += ray_field * r_pulse

            if aurora_env is not None and preset.aurora is not None:
                wave = 0.5 + 0.5 * np.sin(6.5 * fx_un + ang + 1.15 * np.sin(3.0 * fx_un - ang))
                curtain = 0.45 + 0.55 * np.sin(11.0 * fx_un - ang * 2.0 + 0.8 * np.cos(4.0 * fx_vn))
                col_a = np.array(preset.aurora.color_a, dtype=np.float32)
                col_b = np.array(preset.aurora.color_b, dtype=np.float32)
                a_col = wave[:, :, None] * col_a + (1.0 - wave[:, :, None]) * col_b
                add_fx += a_col * (aurora_env * np.clip(curtain, 0.0, 1.0))[:, :, None]

            if rainbow_env is not None and rainbow_rgb is not None:
                rb_wave = 0.55 + 0.45 * np.sin(8.0 * fx_un + ang * 2.0)
                add_fx += rainbow_rgb * (rainbow_env * rb_wave)[:, :, None]

            add_u8 = np.clip(add_fx, 0.0, 255.0).astype(np.uint8)
            add_full_img = Image.fromarray(add_u8, mode="RGB").resize((WIDTH, HEIGHT), Image.Resampling.BILINEAR)
            frame = np.asarray(ImageChops.add(graded, add_full_img), dtype=np.uint8).copy()

            # Razor-sharp 1080p bokeh particles (dust / embers / bio-spores)
            _stamp_particles(frame, particles, u)

            proc.stdin.write(frame.tobytes())

        proc.stdin.close()
        rc = proc.wait()
        if rc != 0:
            raise RuntimeError(f"ffmpeg exited with code {rc} for {preset.filename}")

        after_probe = probe_video(tmp)
        if not is_spec_compliant(after_probe, max_mbps=10.0):
            raise RuntimeError(f"Generated video failed compliance check: {after_probe}")
        os.replace(tmp, dst)
        guid, created = ensure_meta_file(dst, known_guids)
        dt = time.time() - t0
        meta_tag = "new meta" if created else "kept meta"
        print(
            f"[new]  {preset.filename:32s} {after_probe['mb']:5.2f} MB "
            f"({after_probe['bitrate_mbps']:.2f} Mbps, {after_probe['duration']:.2f}s, {dt:.1f}s, {meta_tag}={guid})"
        )
        return True, guid
    finally:
        if proc.stdin and not proc.stdin.closed:
            proc.stdin.close()
        if proc.poll() is None:
            proc.wait()
        if tmp.exists():
            tmp.unlink()


def compute_loop_seam_mae(mp4_path: Path) -> float:
    """Compare first and last decoded frame RGB MAE to verify seamless loop."""
    def _grab(idx_expr: str) -> np.ndarray:
        cmd = [
            "ffmpeg",
            "-hide_banner",
            "-loglevel",
            "error",
            "-i",
            str(mp4_path),
            "-vf",
            f"select='{idx_expr}'",
            "-frames:v",
            "1",
            "-f",
            "rawvideo",
            "-pix_fmt",
            "rgb24",
            "-",
        ]
        buf = subprocess.check_output(cmd)
        return np.frombuffer(buf, dtype=np.uint8).reshape((HEIGHT, WIDTH, 3)).astype(np.float32)

    f0 = _grab("eq(n\\,0)")
    f_last = _grab(f"eq(n\\,{NUM_FRAMES - 1})")
    return float(np.mean(np.abs(f0 - f_last)))


def build_qa_sheet(out_path: Path) -> None:
    tw, th = 640, 360
    cols, rows = 2, 5
    pad = 10
    header_h = 44
    sheet = Image.new("RGB", (cols * tw + (cols + 1) * pad, rows * th + (rows + 1) * pad + header_h), (8, 10, 16))
    draw = ImageDraw.Draw(sheet)
    try:
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        font_label = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
        font_small = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 13)
    except OSError:
        font_title = ImageFont.load_default()
        font_label = ImageFont.load_default()
        font_small = ImageFont.load_default()

    draw.text(
        (pad, 12),
        "Planet Discover — 10 New Loading Videos QA Sheet (decoded at t = 3.5s, 1920x1080 @ 30fps, silent, faststart)",
        fill=(240, 207, 134),
        font=font_title,
    )

    for idx, preset in enumerate(NEW_PRESETS):
        mp4 = LOADING_DIR / preset.filename
        raw = subprocess.check_output(
            [
                "ffmpeg",
                "-hide_banner",
                "-loglevel",
                "error",
                "-ss",
                "3.5",
                "-i",
                str(mp4),
                "-frames:v",
                "1",
                "-vf",
                f"scale={tw}:{th}",
                "-f",
                "rawvideo",
                "-pix_fmt",
                "rgb24",
                "-",
            ]
        )
        tile = Image.frombytes("RGB", (tw, th), raw)
        pr = probe_video(mp4)
        seam = compute_loop_seam_mae(mp4)
        x = pad + (idx % cols) * (tw + pad)
        y = header_h + pad + (idx // cols) * (th + pad)
        sheet.paste(tile, (x, y))
        draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=preset.label_tint, width=2)
        draw.rectangle([x, y + th - 34, x + tw, y + th], fill=(6, 8, 14))
        draw.text((x + 10, y + th - 26), preset.filename, fill=preset.label_tint, font=font_label)
        info = f"{pr['mb']:.2f} MB | {pr['bitrate_mbps']:.2f} Mbps | {pr['duration']:.1f}s | seam {seam:.2f}"
        info_w = draw.textlength(info, font=font_small)
        draw.text((x + tw - 10 - info_w, y + th - 24), info, fill=(215, 224, 238), font=font_small)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path)
    print(f"[qa] Saved 10-tile sheet: {out_path}")


def print_probe_table() -> Tuple[int, float, int]:
    all_names = sorted(EXISTING_VIDEOS + tuple(p.filename for p in NEW_PRESETS))
    print("\n=== FFPROBE VERIFICATION (22 MP4s) ===")
    header = (
        f"{'FILE':32s} {'MB':>6s} {'RES':>10s} {'FPS':>6s} {'CODEC':>10s} "
        f"{'PIX':>8s} {'AUD':>3s} {'DUR':>6s} {'MBPS':>6s} {'MOOV<MDAT':>9s} {'OK':>3s}"
    )
    print(header)
    print("-" * len(header))
    total_bytes = 0
    failures = 0
    for name in all_names:
        path = LOADING_DIR / name
        if not path.exists():
            print(f"{name:32s} MISSING")
            failures += 1
            continue
        p = probe_video(path)
        ok = is_spec_compliant(p, max_mbps=10.0)
        if not ok:
            failures += 1
        total_bytes += int(p["bytes"])
        codec_str = f"{p['codec']}/{p['profile']}"
        print(
            f"{name:32s} {p['mb']:6.2f} {p['width']}x{p['height']:<4d} {p['r_frame_rate']:>6s} "
            f"{codec_str:>10s} {p['pix_fmt']:>8s} {p['audio_streams']:3d} "
            f"{p['duration']:5.2f}s {p['bitrate_mbps']:6.2f} {str(p['moov_before_mdat']):>9s} "
            f"{'YES' if ok else 'NO':>3s}"
        )
    total_mb = total_bytes / 1_000_000.0
    print("-" * len(header))
    print(f"TOTAL: {total_mb:.2f} MB ({total_bytes} bytes) across {len(all_names)} files | failures={failures}")
    return total_bytes, total_mb, failures


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--force-existing", action="store_true", help="Re-encode existing 12 MP4s even if compliant")
    parser.add_argument("--force-new", action="store_true", help="Rebuild 10 new MP4s even if compliant")
    parser.add_argument("--skip-existing", action="store_true", help="Do not touch the 12 existing MP4s")
    parser.add_argument("--skip-new", action="store_true", help="Do not build the 10 new MP4s")
    parser.add_argument("--only", type=str, default="", help="Comma-separated video filenames to process")
    parser.add_argument("--verify-only", action="store_true", help="Only run ffprobe table verification")
    parser.add_argument("--qa-sheet", type=Path, default=None, help="Output path for 10-tile QA thumbnail sheet PNG")
    args = parser.parse_args()

    only_set = {x.strip() for x in args.only.split(",") if x.strip()}

    if not LOADING_DIR.is_dir():
        print(f"ERROR: Missing directory {LOADING_DIR}", file=sys.stderr)
        return 1

    before_bytes = sum((LOADING_DIR / f).stat().st_size for f in EXISTING_VIDEOS if (LOADING_DIR / f).exists())
    before_bytes += sum((LOADING_DIR / p.filename).stat().st_size for p in NEW_PRESETS if (LOADING_DIR / p.filename).exists())
    print(f"Before total MP4 size: {before_bytes / 1_000_000.0:.2f} MB ({before_bytes} bytes)")

    new_guids: Dict[str, str] = {}
    if not args.verify_only:
        existing_guids_before = {
            f: read_meta_guid(Path(str(LOADING_DIR / f) + ".meta"))
            for f in EXISTING_VIDEOS
            if Path(str(LOADING_DIR / f) + ".meta").exists()
        }
        known_guids = collect_existing_guids()
        print(f"Indexed {len(known_guids)} existing .meta GUIDs under Game/Assets/")

        if not args.skip_existing:
            for fname in EXISTING_VIDEOS:
                if only_set and fname not in only_set:
                    continue
                reencode_existing(fname, force=args.force_existing)

        if not args.skip_new:
            for preset in NEW_PRESETS:
                if only_set and preset.filename not in only_set:
                    continue
                _, guid = render_new_video(preset, known_guids, force=args.force_new)
                new_guids[preset.filename] = guid

        for fname, orig_guid in existing_guids_before.items():
            cur_guid = read_meta_guid(Path(str(LOADING_DIR / fname) + ".meta"))
            if cur_guid != orig_guid:
                raise RuntimeError(f"CRITICAL: Existing GUID mutated for {fname}: {orig_guid} -> {cur_guid}")
        print(f"Verified all {len(existing_guids_before)} existing .mp4.meta GUIDs preserved.")

    if only_set and args.qa_sheet is None:
        if new_guids:
            print("\n=== BATCH .MP4.META GUIDS ===")
            for fname, guid in new_guids.items():
                print(f"  {fname:32s} -> {guid}")
        return 0

    after_bytes, after_mb, failures = print_probe_table()
    delta_mb = (after_bytes - before_bytes) / 1_000_000.0
    print(f"Net disk delta: {delta_mb:+.2f} MB ({after_bytes - before_bytes:+d} bytes)")

    if new_guids:
        print("\n=== NEW .MP4.META GUIDS ===")
        for fname, guid in new_guids.items():
            print(f"  {fname:32s} -> {guid}")

    if args.qa_sheet is not None:
        build_qa_sheet(args.qa_sheet)

    return 0 if failures == 0 else 2


if __name__ == "__main__":
    raise SystemExit(main())
