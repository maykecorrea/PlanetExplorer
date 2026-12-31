#!/usr/bin/env python3
"""
Procedural AAA sci-fi RTS audio generator for Planet Discover Conquest mode.

Generates:
  - Game/Assets/Resources/Audio/SFX/conquest.meta
  - 53 dedicated Conquest SFX clips (.ogg + .ogg.meta) under Game/Assets/Resources/Audio/SFX/conquest/
      * 14 stereo short UI/Order clips   (48 kHz, 2ch, forceToMono: 0, loadType: 0)
      * 20 stereo macro/alert/outcome    (48 kHz, 2ch, forceToMono: 0, loadType: 1)
      * 12 mono rapid-fire combat clips  (48 kHz, 1ch, forceToMono: 1, loadType: 0)
      *  7 mono heavy impact/death clips (48 kHz, 1ch, forceToMono: 1, loadType: 1)
  - Game/Assets/Resources/Audio/SFX/ambience/amb_glacial_loop.ogg (+ .ogg.meta)
      *  1 seamless 12.0s stereo loop    (48 kHz, 2ch, forceToMono: 0, loadType: 2, preload: 0, bg: 1)

Requires: python3 with numpy, scipy; ffmpeg + ffprobe with libvorbis.
Never modifies mystic_general/ or any existing audio file.
"""

from __future__ import annotations

import hashlib
import json
import math
import os
import re
import subprocess
import sys
import tempfile
import wave
from dataclasses import dataclass
from pathlib import Path
from typing import Callable, Dict, List, Set, Tuple

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt, sosfiltfilt

SR = 48000
REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
SFX_ROOT = ASSETS_ROOT / "Resources" / "Audio" / "SFX"
CONQUEST_DIR = SFX_ROOT / "conquest"
CONQUEST_META = SFX_ROOT / "conquest.meta"
AMBIENCE_DIR = SFX_ROOT / "ambience"


@dataclass(frozen=True)
class ClipSpec:
    name: str
    rel_dir: str  # "conquest" or "ambience"
    channels: int  # 1 or 2
    load_type: int  # 0 DecompressOnLoad, 1 CompressedInMemory, 2 Streaming
    preload: int  # 0 or 1
    load_bg: int  # 0 or 1
    target_peak_dbfs: float
    vorbis_q: float
    synth_fn: Callable[[np.random.Generator], np.ndarray]
    is_loop: bool = False


# ---------------------------------------------------------------------------
# Deterministic seeds & GUID uniqueness
# ---------------------------------------------------------------------------

def seed_from_name(name: str) -> int:
    digest = hashlib.sha256(f"planetdiscover:cq-sfx-seed:v1:{name}".encode("utf-8")).digest()
    return int.from_bytes(digest[:8], "little")


def collect_existing_guids(exclude_paths: Set[Path]) -> Dict[str, Path]:
    guid_re = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
    found: Dict[str, Path] = {}
    resolved_excl = {p.resolve() for p in exclude_paths}
    for meta_path in ASSETS_ROOT.rglob("*.meta"):
        if meta_path.resolve() in resolved_excl:
            continue
        try:
            text = meta_path.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = guid_re.search(text)
        if m:
            found[m.group(1).lower()] = meta_path
    return found


def make_unique_guid(asset_rel_key: str, used_guids: Set[str]) -> str:
    salt = 0
    while True:
        raw = f"planetdiscover:conquest-sfx:v1:{asset_rel_key}"
        if salt > 0:
            raw = f"{raw}:salt{salt}"
        g = hashlib.md5(raw.encode("utf-8")).hexdigest().lower()
        if g not in used_guids:
            used_guids.add(g)
            return g
        salt += 1


def write_folder_meta(path: Path, guid: str) -> None:
    content = (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    path.write_bytes(content.encode("utf-8"))


def write_audio_meta(path: Path, guid: str, spec: ClipSpec) -> None:
    force_mono = 1 if spec.channels == 1 else 0
    content = (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "AudioImporter:\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 7\n"
        "  defaultSettings:\n"
        f"    loadType: {spec.load_type}\n"
        "    sampleRateSetting: 0\n"
        "    sampleRateOverride: 48000\n"
        "    compressionFormat: 1\n"
        "    quality: 0.75\n"
        "    conversionMode: 0\n"
        "  platformSettingOverrides: {}\n"
        f"  forceToMono: {force_mono}\n"
        "  normalize: 0\n"
        f"  preloadAudioData: {spec.preload}\n"
        f"  loadInBackground: {spec.load_bg}\n"
        "  ambisonic: 0\n"
        "  3D: 0\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    path.write_bytes(content.encode("utf-8"))


# ---------------------------------------------------------------------------
# Core DSP building blocks
# ---------------------------------------------------------------------------

def time_axis(dur: float) -> np.ndarray:
    n = max(1, int(round(dur * SR)))
    return np.arange(n, dtype=np.float64) / SR


def ensure_stereo(x: np.ndarray) -> np.ndarray:
    if x.ndim == 1:
        return np.stack([x, x], axis=1)
    return x


def to_mono(x: np.ndarray) -> np.ndarray:
    if x.ndim == 2:
        return np.mean(x, axis=1)
    return x


def lp(x: np.ndarray, cutoff: float, order: int = 4) -> np.ndarray:
    c = np.clip(cutoff, 20.0, SR * 0.48)
    sos = butter(order, c / (SR * 0.5), btype="lowpass", output="sos")
    return sosfilt(sos, x, axis=0)


def hp(x: np.ndarray, cutoff: float, order: int = 2) -> np.ndarray:
    c = np.clip(cutoff, 15.0, SR * 0.45)
    sos = butter(order, c / (SR * 0.5), btype="highpass", output="sos")
    return sosfilt(sos, x, axis=0)


def bp(x: np.ndarray, lo: float, hi: float, order: int = 3) -> np.ndarray:
    lo_c = np.clip(lo, 20.0, SR * 0.42)
    hi_c = np.clip(max(hi, lo_c * 1.15), lo_c + 20.0, SR * 0.48)
    sos = butter(order, [lo_c / (SR * 0.5), hi_c / (SR * 0.5)], btype="bandpass", output="sos")
    return sosfilt(sos, x, axis=0)


def bp_zero_phase(x: np.ndarray, lo: float, hi: float, order: int = 3) -> np.ndarray:
    lo_c = np.clip(lo, 20.0, SR * 0.42)
    hi_c = np.clip(max(hi, lo_c * 1.15), lo_c + 20.0, SR * 0.48)
    sos = butter(order, [lo_c / (SR * 0.5), hi_c / (SR * 0.5)], btype="bandpass", output="sos")
    return sosfiltfilt(sos, x, axis=0)


def white(n: int, rng: np.random.Generator) -> np.ndarray:
    return rng.standard_normal(n)


def pink_noise(n: int, rng: np.random.Generator) -> np.ndarray:
    spec = np.fft.rfft(rng.standard_normal(n))
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    scale = 1.0 / np.maximum(np.sqrt(freqs), 1.0)
    scale[0] = 0.0
    out = np.fft.irfft(spec * scale, n=n)
    m = np.max(np.abs(out))
    return out / m if m > 1e-12 else out


def brown_noise(n: int, rng: np.random.Generator) -> np.ndarray:
    spec = np.fft.rfft(rng.standard_normal(n))
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    scale = 1.0 / np.maximum(freqs, 18.0)
    scale[0] = 0.0
    out = np.fft.irfft(spec * scale, n=n)
    m = np.max(np.abs(out))
    return out / m if m > 1e-12 else out


def soft_sat(x: np.ndarray, drive: float = 1.8) -> np.ndarray:
    return np.tanh(x * drive) / np.tanh(drive)


def ad_env(t: np.ndarray, atk: float, dec: float, curve: float = 1.0) -> np.ndarray:
    a = np.clip(t / max(atk, 1e-5), 0.0, 1.0)
    d = np.exp(-np.maximum(t - atk, 0.0) / max(dec, 1e-5))
    return (a ** 0.7) * (d ** curve)


def asr_env(t: np.ndarray, atk: float, hold: float, rel: float) -> np.ndarray:
    env = np.zeros_like(t)
    a_mask = t < atk
    h_mask = (t >= atk) & (t < atk + hold)
    r_mask = t >= atk + hold
    env[a_mask] = 0.5 - 0.5 * np.cos(np.pi * t[a_mask] / max(atk, 1e-5))
    env[h_mask] = 1.0
    r_t = (t[r_mask] - (atk + hold)) / max(rel, 1e-5)
    env[r_mask] = np.clip(0.5 + 0.5 * np.cos(np.pi * np.clip(r_t, 0.0, 1.0)), 0.0, 1.0)
    return env


def apply_fades(x: np.ndarray, fade_in_s: float = 0.002, fade_out_s: float = 0.012) -> np.ndarray:
    y = x.copy()
    n = y.shape[0]
    fi = min(n // 3, max(1, int(round(fade_in_s * SR))))
    fo = min(n // 2, max(1, int(round(fade_out_s * SR))))
    win_in = 0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, fi))
    win_out = 0.5 + 0.5 * np.cos(np.linspace(0.0, np.pi, fo))
    if y.ndim == 2:
        y[:fi] *= win_in[:, None]
        y[-fo:] *= win_out[:, None]
    else:
        y[:fi] *= win_in
        y[-fo:] *= win_out
    return y


def pan_stereo(mono: np.ndarray, pan: float) -> np.ndarray:
    p = float(np.clip(pan, -1.0, 1.0))
    angle = (p + 1.0) * (math.pi * 0.25)
    return np.stack([mono * math.cos(angle), mono * math.sin(angle)], axis=1)


def haas_widen(mono: np.ndarray, delay_ms: float = 6.5, mix: float = 0.45) -> np.ndarray:
    d = max(1, int(round(delay_ms * 0.001 * SR)))
    delayed = np.zeros_like(mono)
    if d < len(mono):
        delayed[d:] = mono[:-d]
    left = mono + mix * 0.35 * delayed
    right = mono * (1.0 - mix * 0.25) + mix * 0.65 * delayed
    return np.stack([left, right], axis=1)


def add_at(dst: np.ndarray, src: np.ndarray, start_s: float, gain: float = 1.0) -> None:
    i0 = int(round(start_s * SR))
    if i0 >= dst.shape[0]:
        return
    if i0 < 0:
        src = src[-i0:]
        i0 = 0
    take = min(src.shape[0], dst.shape[0] - i0)
    if take <= 0:
        return
    if dst.ndim == 2 and src.ndim == 1:
        dst[i0:i0 + take] += (src[:take] * gain)[:, None]
    elif dst.ndim == 1 and src.ndim == 2:
        dst[i0:i0 + take] += np.mean(src[:take], axis=1) * gain
    else:
        dst[i0:i0 + take] += src[:take] * gain


def sweep_sine(f0: float, f1: float, t: np.ndarray, mode: str = "exp", phase0: float = 0.0) -> np.ndarray:
    dur = max(float(t[-1] + 1.0 / SR), 1e-6)
    u = t / dur
    if mode == "exp" and f0 > 0 and f1 > 0:
        freq = f0 * ((f1 / f0) ** u)
    elif mode == "log_fast":
        freq = f1 + (f0 - f1) * np.exp(-u * 6.5)
    else:
        freq = f0 + (f1 - f0) * u
    phase = 2.0 * np.pi * np.cumsum(freq) / SR + phase0
    return np.sin(phase)


def swept_bandpass_noise(noise: np.ndarray, f_curve: np.ndarray, q_ratio: float = 0.38, chunks: int = 16) -> np.ndarray:
    n = len(noise)
    out = np.zeros(n, dtype=np.float64)
    # Crossfaded overlapping filter bands for smooth time-varying sweep
    centers = np.linspace(0, n - 1, chunks)
    half_win = max(1, int(n / (chunks - 1)))
    idx = np.arange(n)
    for ci, c in enumerate(centers):
        w = np.maximum(0.0, 1.0 - np.abs(idx - c) / half_win)
        if not np.any(w > 0):
            continue
        fc = float(np.clip(f_curve[int(round(c))], 80.0, SR * 0.40))
        lo = max(40.0, fc * (1.0 - q_ratio))
        hi = min(SR * 0.46, fc * (1.0 + q_ratio))
        filtered = bp(noise, lo, hi, order=2)
        out += filtered * w
    return out


def bandlimited_saw(freq: float | np.ndarray, t: np.ndarray, max_harmonics: int = 18, phase0: float = 0.0) -> np.ndarray:
    out = np.zeros_like(t)
    if np.ndim(freq) == 0:
        f_val = float(freq)
        nyq = SR * 0.46
        nh = min(max_harmonics, max(1, int(nyq / max(f_val, 10.0))))
        for k in range(1, nh + 1):
            out += ((-1.0) ** (k + 1)) * (1.0 / k) * np.sin(2.0 * np.pi * f_val * k * t + phase0 * k)
    else:
        f_arr = np.asarray(freq, dtype=np.float64)
        phase = 2.0 * np.pi * np.cumsum(f_arr) / SR + phase0
        f_max = float(np.max(f_arr))
        nh = min(max_harmonics, max(1, int(SR * 0.45 / max(f_max, 10.0))))
        for k in range(1, nh + 1):
            out += ((-1.0) ** (k + 1)) * (1.0 / k) * np.sin(k * phase)
    return out * 0.63


def crystal_bell(freq: float, dur: float, rng: np.random.Generator, decay_s: float = 0.45,
                 brightness: float = 1.0, shimmer: float = 0.0025) -> np.ndarray:
    t = time_axis(dur)
    partials = [
        (1.000, 1.00, 1.00),
        (2.003, 0.36 * brightness, 0.62),
        (2.756, 0.24 * brightness, 0.44),
        (4.072, 0.14 * brightness, 0.30),
        (5.410, 0.07 * brightness, 0.20),
    ]
    out = np.zeros_like(t)
    for ratio, amp, d_mul in partials:
        if freq * ratio > SR * 0.46:
            continue
        p0 = rng.uniform(0.0, 2.0 * np.pi)
        det = 1.0 + rng.uniform(-shimmer, shimmer)
        vib = 1.0 + 0.0018 * np.sin(2.0 * np.pi * rng.uniform(4.2, 6.4) * t)
        ph = 2.0 * np.pi * np.cumsum(freq * ratio * det * vib) / SR + p0
        env = ad_env(t, 0.0018, decay_s * d_mul)
        out += amp * np.sin(ph) * env
    return out * 0.55


def fm_tone(f_car: float, f_mod: float, idx_start: float, idx_end: float, dur: float,
            atk: float = 0.002, dec: float = 0.18, f_car_end: float | None = None) -> np.ndarray:
    t = time_axis(dur)
    u = t / max(dur, 1e-6)
    fc = f_car if f_car_end is None else (f_car * ((f_car_end / f_car) ** u))
    idx = idx_end + (idx_start - idx_end) * np.exp(-u * 6.0)
    mod = np.sin(2.0 * np.pi * f_mod * t)
    ph_c = 2.0 * np.pi * np.cumsum(fc) / SR + idx * mod
    return np.sin(ph_c) * ad_env(t, atk, dec)


def brass_voice(freq: float, dur: float, rng: np.random.Generator, atk: float = 0.08,
                rel: float = 0.35, brighten: float = 1.0, grit: float = 0.12,
                vibrato_hz: float = 4.6) -> np.ndarray:
    t = time_axis(dur)
    hold = max(0.02, dur - atk - rel)
    env = asr_env(t, atk, hold, rel)
    vib_env = np.clip((t - atk) / 0.35, 0.0, 1.0)
    f_arr = freq * (1.0 + 0.0038 * vib_env * np.sin(2.0 * np.pi * vibrato_hz * t + rng.uniform(0, 6.28)))
    v1 = bandlimited_saw(f_arr * 0.996, t, 20, rng.uniform(0, 6.28))
    v2 = bandlimited_saw(f_arr * 1.004, t, 20, rng.uniform(0, 6.28))
    v3 = 0.45 * np.sin(2.0 * np.pi * np.cumsum(f_arr * 0.5) / SR)
    raw = (0.5 * v1 + 0.5 * v2 + v3)
    # Time-varying brass filter feel by blending dark and bright passes
    dark = lp(raw, max(220.0, freq * 2.2), order=3)
    bright = lp(raw, min(SR * 0.35, freq * 7.5 * brighten), order=3)
    bloom = np.clip(env * 1.25, 0.0, 1.0) ** 1.4
    tone = dark * (1.0 - bloom * 0.68) + bright * (bloom * 0.68)
    breath = bp(pink_noise(len(t), rng), max(200.0, freq * 1.6), min(6000.0, freq * 6.0), order=2)
    breath *= ad_env(t, atk * 0.6, atk * 1.8) * 0.14
    out = (tone + breath) * env
    if grit > 0.0:
        out = soft_sat(out, 1.0 + grit * 4.0)
    return out


def plasma_crackle(dur: float, rng: np.random.Generator, density_hz: float = 48.0,
                   lo: float = 900.0, hi: float = 6500.0) -> np.ndarray:
    n = max(1, int(round(dur * SR)))
    imp = np.zeros(n, dtype=np.float64)
    count = max(1, int(dur * density_hz))
    positions = rng.integers(0, n, size=count)
    amps = rng.uniform(0.35, 1.0, size=count) * rng.choice([-1.0, 1.0], size=count)
    imp[positions] += amps
    crackle = bp(imp, lo, hi, order=2)
    return crackle / max(np.max(np.abs(crackle)), 1e-6)


def reverb_stereo(x: np.ndarray, rng: np.random.Generator, rt60: float = 0.65,
                  wet: float = 0.24, predelay_ms: float = 9.0, bright_hz: float = 5200.0) -> np.ndarray:
    xs = ensure_stereo(x)
    ir_len = max(256, int(round(min(rt60 * 1.15, 2.2) * SR)))
    t_ir = np.arange(ir_len, dtype=np.float64) / SR
    decay = np.exp(-6.907755 * t_ir / max(rt60, 0.05))
    pd = int(round(predelay_ms * 0.001 * SR))
    out_wet = np.zeros((xs.shape[0] + ir_len - 1, 2), dtype=np.float64)
    for ch in range(2):
        tail = white(ir_len, rng) * decay
        tail = lp(hp(tail, 130.0, order=2), bright_hz, order=2)
        ir = np.zeros(ir_len, dtype=np.float64)
        # Early reflections
        for tap_ms, tap_g in [(5.3 + ch * 2.1, 0.42), (11.7 + ch * 1.9, 0.30), (19.4 - ch * 2.3, 0.22), (28.9 + ch * 3.1, 0.16)]:
            ti = min(ir_len - 1, pd + int(round(tap_ms * 0.001 * SR)))
            ir[ti] += tap_g * (1.0 if ch == 0 else -0.9)
        if pd < ir_len:
            ir[pd:] += tail[:ir_len - pd] * 0.22
        ir /= max(np.sqrt(np.sum(ir * ir)), 1e-6)
        out_wet[:, ch] = fftconvolve(xs[:, ch], ir, mode="full")[:out_wet.shape[0]]
    # Fit back to input length to preserve strict duration envelope
    wet_cut = out_wet[:xs.shape[0]]
    return xs * (1.0 - wet * 0.45) + wet_cut * wet


def normalize_peak(x: np.ndarray, target_dbfs: float = -1.5, remove_dc: bool = True) -> np.ndarray:
    y = x.astype(np.float64, copy=True)
    if remove_dc:
        y = y - np.mean(y, axis=0, keepdims=True)
    peak = float(np.max(np.abs(y)))
    if peak < 1e-9:
        return y
    target_lin = 10.0 ** (target_dbfs / 20.0)
    y *= target_lin / peak
    return np.clip(y, -0.999, 0.999)


def make_periodic_noise(n: int, rng: np.random.Generator, kind: str = "pink") -> np.ndarray:
    spec = np.fft.rfft(rng.standard_normal(n))
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    if kind == "brown":
        scale = 1.0 / np.maximum(freqs, 14.0)
    else:
        scale = 1.0 / np.maximum(np.sqrt(freqs), 1.0)
    scale[0] = 0.0
    out = np.fft.irfft(spec * scale, n=n)
    return out / max(np.max(np.abs(out)), 1e-9)


def circular_bandpass(x: np.ndarray, lo: float, hi: float) -> np.ndarray:
    n = len(x)
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    # Smooth brickwall-like cosine edges in frequency domain => mathematically 100% circular!
    h = np.ones_like(freqs)
    lo_t = lo * 0.65
    hi_t = min(hi * 1.45, SR * 0.49)
    mask_lo = freqs < lo
    h[mask_lo] = 0.5 - 0.5 * np.cos(np.pi * np.clip((freqs[mask_lo] - lo_t) / max(lo - lo_t, 1.0), 0.0, 1.0))
    mask_hi = freqs > hi
    h[mask_hi] = 0.5 + 0.5 * np.cos(np.pi * np.clip((freqs[mask_hi] - hi) / max(hi_t - hi, 1.0), 0.0, 1.0))
    h[0] = 0.0
    return np.fft.irfft(spec * h, n=n)


# ---------------------------------------------------------------------------
# A1. Stereo Short UI & Orders (loadType: 0, 0.14s - 0.40s)
# ---------------------------------------------------------------------------

def synth_ui_select_unit(rng: np.random.Generator) -> np.ndarray:
    dur = 0.18
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Crisp ceramic tactile tick
    click = bp(white(len(t), rng), 2600, 7200, 2) * ad_env(t, 0.0006, 0.009)
    body = sweep_sine(520, 240, t, "log_fast") * ad_env(t, 0.0008, 0.018)
    add_at(out, pan_stereo(click * 0.42 + body * 0.30, -0.06), 0.0)
    # Snappy crystalline fifth ping
    c1 = crystal_bell(987.77, dur, rng, decay_s=0.075, brightness=0.85, shimmer=0.001)
    c2 = crystal_bell(1479.98, dur - 0.025, rng, decay_s=0.095, brightness=1.0, shimmer=0.0015)
    add_at(out, pan_stereo(c1, -0.18), 0.0, 0.55)
    add_at(out, pan_stereo(c2, 0.22), 0.025, 0.48)
    out = reverb_stereo(out, rng, rt60=0.22, wet=0.14, predelay_ms=4.0, bright_hz=7200)
    return apply_fades(out, 0.0015, 0.015)


def synth_ui_select_building(rng: np.random.Generator) -> np.ndarray:
    dur = 0.28
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Weighted servo-chassis engagement thud
    sub = sweep_sine(145, 56, t, "log_fast") * ad_env(t, 0.002, 0.085)
    latch = bp(white(len(t), rng), 900, 3400, 3) * ad_env(t, 0.001, 0.022)
    latch2 = bp(white(len(t), rng), 1800, 5600, 2) * ad_env(t, 0.0008, 0.014)
    add_at(out, sub * 0.65 + latch * 0.35, 0.0)
    add_at(out, pan_stereo(latch2, 0.25), 0.032, 0.28)
    # Warm steel-holo resonant fifth
    h1 = fm_tone(293.66, 440.0, 1.4, 0.15, dur, atk=0.004, dec=0.15)
    h2 = crystal_bell(587.33, dur, rng, decay_s=0.13, brightness=0.55)
    add_at(out, pan_stereo(h1, -0.22), 0.008, 0.38)
    add_at(out, pan_stereo(h2, 0.26), 0.018, 0.34)
    out = reverb_stereo(out, rng, rt60=0.30, wet=0.18, predelay_ms=6.0, bright_hz=5000)
    return apply_fades(out, 0.002, 0.020)


def synth_ui_build_cancel(rng: np.random.Generator) -> np.ndarray:
    dur = 0.24
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Soft descending glass-wood double abort
    n1 = fm_tone(622.25, 311.13, 0.9, 0.1, 0.12, atk=0.002, dec=0.065, f_car_end=554.37)
    n2 = fm_tone(440.00, 220.00, 0.7, 0.1, 0.18, atk=0.003, dec=0.095, f_car_end=369.99)
    puff = bp(pink_noise(len(t), rng), 450, 2200, 2) * ad_env(t, 0.004, 0.065)
    add_at(out, pan_stereo(n1, 0.18), 0.0, 0.45)
    add_at(out, pan_stereo(n2, -0.20), 0.058, 0.48)
    add_at(out, haas_widen(puff * 0.28, 7.0, 0.5), 0.0)
    out = reverb_stereo(out, rng, rt60=0.28, wet=0.16, predelay_ms=5.0, bright_hz=4200)
    return apply_fades(out, 0.002, 0.018)


def synth_ui_ping(rng: np.random.Generator) -> np.ndarray:
    dur = 0.38
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # High-clarity tactical sonar beacon with ping-pong stereo echo
    b1 = crystal_bell(1567.98, 0.28, rng, decay_s=0.16, brightness=1.15, shimmer=0.0012)
    b2 = crystal_bell(2349.32, 0.28, rng, decay_s=0.13, brightness=0.90, shimmer=0.0015)
    ping_core = b1 * 0.62 + b2 * 0.32
    tick = bp(white(int(0.03 * SR), rng), 3200, 8000, 2) * ad_env(time_axis(0.03), 0.0005, 0.008)
    add_at(out, pan_stereo(ping_core, -0.12), 0.0, 0.72)
    add_at(out, pan_stereo(tick, 0.0), 0.0, 0.35)
    add_at(out, pan_stereo(ping_core, 0.45), 0.105, 0.30)
    add_at(out, pan_stereo(ping_core, -0.50), 0.205, 0.14)
    out = reverb_stereo(out, rng, rt60=0.38, wet=0.22, predelay_ms=8.0, bright_hz=8200)
    return apply_fades(out, 0.0015, 0.025)


def synth_order_move(rng: np.random.Generator) -> np.ndarray:
    dur = 0.20
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    tick = bp(white(len(t), rng), 2000, 5800, 2) * ad_env(t, 0.0006, 0.008)
    c1 = fm_tone(659.25, 1318.5, 1.1, 0.1, 0.09, atk=0.002, dec=0.048, f_car_end=739.99)
    c2 = crystal_bell(880.0, 0.15, rng, decay_s=0.085, brightness=0.9)
    add_at(out, tick * 0.24, 0.0)
    add_at(out, pan_stereo(c1, -0.20), 0.0, 0.50)
    add_at(out, pan_stereo(c2, 0.24), 0.042, 0.58)
    out = reverb_stereo(out, rng, rt60=0.20, wet=0.14, predelay_ms=4.0, bright_hz=6800)
    return apply_fades(out, 0.0015, 0.015)


def synth_order_attack(rng: np.random.Generator) -> np.ndarray:
    dur = 0.28
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Sharp aggressive target-lock bolt snap + sawtooth reticle chirp
    sub = sweep_sine(210, 62, t, "log_fast") * ad_env(t, 0.001, 0.075)
    snap = bp(white(len(t), rng), 1500, 6800, 2) * ad_env(t, 0.0005, 0.016)
    t_r = time_axis(0.11)
    f_r = np.where(t_r < 0.045, 1420.0 - 620.0 * (t_r / 0.045), 800.0 + 300.0 * ((t_r - 0.045) / 0.065))
    reticle = lp(bandlimited_saw(f_r, t_r, 12), 4200, 3) * ad_env(t_r, 0.0015, 0.055)
    lock = fm_tone(1046.5, 1567.98, 2.2, 0.25, 0.16, atk=0.0015, dec=0.085)
    add_at(out, sub * 0.60 + snap * 0.48, 0.0)
    add_at(out, pan_stereo(reticle, -0.24), 0.005, 0.42)
    add_at(out, pan_stereo(lock, 0.28), 0.058, 0.46)
    out = soft_sat(out, 1.35)
    out = reverb_stereo(out, rng, rt60=0.26, wet=0.16, predelay_ms=5.0, bright_hz=6000)
    return apply_fades(out, 0.0015, 0.018)


def synth_order_gather(rng: np.random.Generator) -> np.ndarray:
    dur = 0.26
    out = np.zeros((int(round(dur * SR)), 2))
    # Delicate crystal harvest triad
    notes = [(0.000, 587.33, -0.30, 0.46), (0.048, 783.99, 0.04, 0.50), (0.095, 1174.66, 0.34, 0.48)]
    for st, freq, pn, gn in notes:
        b = crystal_bell(freq, dur - st, rng, decay_s=0.10, brightness=1.1, shimmer=0.002)
        add_at(out, pan_stereo(b, pn), st, gn)
    clink = bp(white(int(0.05 * SR), rng), 3200, 9200, 3) * ad_env(time_axis(0.05), 0.0005, 0.011)
    add_at(out, pan_stereo(clink, -0.15), 0.0, 0.28)
    out = reverb_stereo(out, rng, rt60=0.28, wet=0.18, predelay_ms=5.0, bright_hz=7800)
    return apply_fades(out, 0.0015, 0.018)


def synth_order_build(rng: np.random.Generator) -> np.ndarray:
    dur = 0.30
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Blueprint holo-lock hydraulic snap + crisp fifth
    thud = sweep_sine(175, 68, t, "log_fast") * ad_env(t, 0.0015, 0.065)
    brush = swept_bandpass_noise(pink_noise(len(t), rng), np.linspace(900, 3600, len(t)), 0.36, 10)
    brush *= ad_env(t, 0.004, 0.065)
    c1 = fm_tone(392.0, 784.0, 1.3, 0.15, 0.22, atk=0.004, dec=0.12)
    c2 = crystal_bell(587.33, 0.24, rng, decay_s=0.13, brightness=0.85)
    add_at(out, thud * 0.45, 0.0)
    add_at(out, haas_widen(brush * 0.30, 5.5, 0.55), 0.0)
    add_at(out, pan_stereo(c1, -0.25), 0.035, 0.48)
    add_at(out, pan_stereo(c2, 0.25), 0.055, 0.44)
    out = reverb_stereo(out, rng, rt60=0.30, wet=0.18, predelay_ms=6.0, bright_hz=5600)
    return apply_fades(out, 0.002, 0.020)


def synth_order_repair(rng: np.random.Generator) -> np.ndarray:
    dur = 0.30
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Tiny arc weld + metallic ratchet + warm resolve ping
    arc = plasma_crackle(0.11, rng, 110.0, 1800, 7600) * ad_env(time_axis(0.11), 0.002, 0.045)
    r1 = bp(white(int(0.03 * SR), rng), 2100, 5200, 3) * ad_env(time_axis(0.03), 0.0005, 0.009)
    add_at(out, pan_stereo(arc, -0.18), 0.0, 0.34)
    add_at(out, pan_stereo(r1, 0.22), 0.045, 0.32)
    c1 = crystal_bell(739.99, 0.20, rng, decay_s=0.10, brightness=0.9)
    c2 = crystal_bell(987.77, 0.22, rng, decay_s=0.12, brightness=1.0)
    add_at(out, pan_stereo(c1, -0.12), 0.06, 0.38)
    add_at(out, pan_stereo(c2, 0.24), 0.10, 0.46)
    out = reverb_stereo(out, rng, rt60=0.28, wet=0.16, predelay_ms=5.0, bright_hz=6800)
    return apply_fades(out, 0.0015, 0.020)


def synth_order_hold(rng: np.random.Generator) -> np.ndarray:
    dur = 0.24
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Grounded anchor lock — dull ceramic thunk + muted seal
    th = sweep_sine(168, 66, t, "log_fast") * ad_env(t, 0.0012, 0.070)
    clunk = bp(pink_noise(len(t), rng), 320, 1250, 3) * ad_env(t, 0.001, 0.030)
    seal = lp(fm_tone(329.63, 493.88, 1.0, 0.05, 0.18, atk=0.003, dec=0.095), 1400, 2)
    add_at(out, th * 0.65 + clunk * 0.42, 0.0)
    add_at(out, haas_widen(seal * 0.44, 6.0, 0.45), 0.012)
    out = reverb_stereo(out, rng, rt60=0.22, wet=0.13, predelay_ms=4.0, bright_hz=3200)
    return apply_fades(out, 0.0015, 0.018)


def synth_order_stop(rng: np.random.Generator) -> np.ndarray:
    dur = 0.18
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Subtle damped brake halt
    hiss = swept_bandpass_noise(pink_noise(len(t), rng), np.linspace(2400, 520, len(t)), 0.40, 8)
    hiss *= ad_env(t, 0.002, 0.055)
    tick = sweep_sine(440, 220, t, "exp") * ad_env(t, 0.001, 0.042)
    add_at(out, haas_widen(hiss * 0.42, 4.5, 0.45) + pan_stereo(tick * 0.50, 0.0), 0.0)
    out = reverb_stereo(out, rng, rt60=0.16, wet=0.10, predelay_ms=3.0, bright_hz=4000)
    return apply_fades(out, 0.0015, 0.015)


def synth_order_patrol(rng: np.random.Generator) -> np.ndarray:
    dur = 0.32
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Gentle oscillating stereo radar two-step
    n1 = crystal_bell(523.25, 0.18, rng, decay_s=0.09, brightness=0.8)
    n2 = crystal_bell(659.25, 0.20, rng, decay_s=0.10, brightness=0.9)
    n3 = crystal_bell(523.25, 0.16, rng, decay_s=0.11, brightness=0.75)
    add_at(out, pan_stereo(n1, -0.48), 0.00, 0.42)
    add_at(out, pan_stereo(n2, 0.48), 0.085, 0.45)
    add_at(out, pan_stereo(n3, -0.15), 0.175, 0.32)
    sweep = swept_bandpass_noise(pink_noise(len(t), rng), 900 + 800 * np.sin(2 * np.pi * 3.1 * t), 0.35, 12)
    sweep *= asr_env(t, 0.02, 0.12, 0.18)
    add_at(out, haas_widen(sweep * 0.20, 8.0, 0.65), 0.0)
    out = reverb_stereo(out, rng, rt60=0.32, wet=0.20, predelay_ms=6.0, bright_hz=6400)
    return apply_fades(out, 0.002, 0.022)


def synth_order_rally(rng: np.random.Generator) -> np.ndarray:
    dur = 0.34
    out = np.zeros((int(round(dur * SR)), 2))
    # Confident crisp brass-synth double-stab
    b1 = brass_voice(440.0, 0.14, rng, atk=0.012, rel=0.08, brighten=1.15, grit=0.08)
    b2 = brass_voice(659.25, 0.25, rng, atk=0.010, rel=0.15, brighten=1.25, grit=0.08)
    c_top = crystal_bell(1318.5, 0.24, rng, decay_s=0.13, brightness=0.9)
    add_at(out, pan_stereo(b1, -0.22), 0.00, 0.45)
    add_at(out, pan_stereo(b2, 0.18), 0.085, 0.56)
    add_at(out, pan_stereo(c_top, 0.30), 0.092, 0.28)
    out = reverb_stereo(out, rng, rt60=0.34, wet=0.20, predelay_ms=7.0, bright_hz=5800)
    return apply_fades(out, 0.002, 0.024)


def synth_order_ability(rng: np.random.Generator) -> np.ndarray:
    dur = 0.36
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Arcane-tech shimmering charge release
    fm = fm_tone(329.63, 493.88, 4.2, 0.4, dur, atk=0.006, dec=0.16, f_car_end=1318.5)
    spark = plasma_crackle(dur, rng, 55.0, 1800, 7500) * ad_env(t, 0.004, 0.11)
    bell = crystal_bell(1318.5, 0.28, rng, decay_s=0.16, brightness=1.2, shimmer=0.004)
    add_at(out, pan_stereo(fm, -0.18), 0.0, 0.50)
    add_at(out, pan_stereo(bell, 0.26), 0.055, 0.42)
    add_at(out, haas_widen(spark * 0.25, 7.0, 0.6), 0.0)
    out = reverb_stereo(out, rng, rt60=0.38, wet=0.24, predelay_ms=7.0, bright_hz=7600)
    return apply_fades(out, 0.002, 0.024)


# ---------------------------------------------------------------------------
# A2. Stereo Macro / Alerts / Outcomes (loadType: 1, 0.60s - 3.00s)
# ---------------------------------------------------------------------------

def synth_build_placed(rng: np.random.Generator) -> np.ndarray:
    dur = 0.78
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Heavy anchor drop + hydraulic hiss + metal clank + holo confirm chord
    sub = sweep_sine(128, 36, t, "log_fast") * ad_env(t, 0.003, 0.22)
    clank = bp(white(len(t), rng), 420, 2600, 3) * ad_env(t, 0.001, 0.065)
    clang_tone = fm_tone(220.0, 311.13, 3.2, 0.2, 0.45, atk=0.001, dec=0.16)
    steam = swept_bandpass_noise(pink_noise(len(t), rng), np.linspace(3800, 1100, len(t)), 0.45, 12)
    steam *= ad_env(t, 0.015, 0.22)
    add_at(out, sub * 0.85, 0.0)
    add_at(out, clang_tone * 0.28, 0.0)
    add_at(out, haas_widen(clank * 0.36, 8.0, 0.5), 0.0)
    add_at(out, haas_widen(steam * 0.26, 10.0, 0.65), 0.08)
    for st, freq, pn in [(0.16, 392.0, -0.35), (0.20, 587.33, 0.35), (0.24, 783.99, 0.0)]:
        add_at(out, pan_stereo(crystal_bell(freq, dur - st, rng, decay_s=0.30, brightness=0.85), pn), st, 0.26)
    out = soft_sat(out, 1.3)
    out = reverb_stereo(out, rng, rt60=0.65, wet=0.26, predelay_ms=11.0, bright_hz=5200)
    return apply_fades(out, 0.002, 0.055)


def synth_research_complete(rng: np.random.Generator) -> np.ndarray:
    dur = 1.65
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Enlightened ANU breakthrough: ascending crystalline arpeggio + warm pad
    arp = [
        (0.00, 587.33, -0.45),
        (0.09, 739.99, -0.22),
        (0.18, 880.00, 0.05),
        (0.28, 1174.66, 0.28),
        (0.39, 1318.51, 0.46),
        (0.52, 1760.00, 0.12),
    ]
    for st, freq, pn in arp:
        b = crystal_bell(freq, dur - st, rng, decay_s=0.58, brightness=1.1, shimmer=0.0025)
        add_at(out, pan_stereo(b, pn), st, 0.32)
    pad_notes = [(293.66, -0.40), (440.00, 0.0), (554.37, 0.40), (739.99, -0.18)]
    for freq, pn in pad_notes:
        p = brass_voice(freq, 1.38, rng, atk=0.22, rel=0.72, brighten=0.80, grit=0.0)
        add_at(out, pan_stereo(p, pn), 0.18, 0.15)
    shimmer = swept_bandpass_noise(pink_noise(len(t), rng), np.linspace(1200, 6200, len(t)), 0.32, 14)
    shimmer *= asr_env(t, 0.20, 0.45, 0.90)
    add_at(out, haas_widen(shimmer * 0.10, 12.0, 0.75), 0.0)
    out = reverb_stereo(out, rng, rt60=1.15, wet=0.34, predelay_ms=15.0, bright_hz=7600)
    return apply_fades(out, 0.004, 0.10)


def synth_structure_upgraded(rng: np.random.Generator) -> np.ndarray:
    dur = 1.50
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Double heavy metallic lock + rising turbine spool + radiant brass-crystal chord
    for st, f0 in [(0.0, 140), (0.14, 175)]:
        tt = time_axis(0.32)
        lock = sweep_sine(f0, 48, tt, "log_fast") * ad_env(tt, 0.002, 0.09)
        cl = bp(white(len(tt), rng), 700, 3200, 3) * ad_env(tt, 0.001, 0.03)
        add_at(out, pan_stereo(lock * 0.65 + cl * 0.36, -0.15 if st == 0 else 0.15), st)
    spool = fm_tone(196.0, 392.0, 2.5, 0.3, 0.75, atk=0.05, dec=0.35, f_car_end=783.99)
    add_at(out, haas_widen(spool * 0.22, 9.0, 0.6), 0.06)
    chord = [(196.0, -0.35, 0.22), (293.66, 0.32, 0.20), (392.0, -0.18, 0.22), (493.88, 0.22, 0.20), (587.33, 0.0, 0.18)]
    for freq, pn, gn in chord:
        v = brass_voice(freq, 1.15, rng, atk=0.07, rel=0.58, brighten=1.2, grit=0.06)
        add_at(out, pan_stereo(v, pn), 0.28, gn)
    for st, freq, pn in [(0.30, 783.99, -0.4), (0.40, 1174.66, 0.4), (0.50, 1567.98, 0.0)]:
        add_at(out, pan_stereo(crystal_bell(freq, dur - st, rng, decay_s=0.45, brightness=1.0), pn), st, 0.26)
    out = reverb_stereo(out, rng, rt60=0.95, wet=0.30, predelay_ms=12.0, bright_hz=6400)
    return apply_fades(out, 0.003, 0.09)


def synth_hero_revived(rng: np.random.Generator) -> np.ndarray:
    dur = 1.85
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Reverse-like celestial swell -> radiant chord bloom
    sw = swept_bandpass_noise(pink_noise(len(t), rng), np.linspace(380, 4800, len(t)), 0.40, 16)
    sw_env = np.where(t < 0.48, (t / 0.48) ** 2.6, np.exp(-(t - 0.48) / 0.48))
    add_at(out, haas_widen(sw * sw_env * 0.28, 13.0, 0.75), 0.0)
    sub_rise = sweep_sine(55, 130.81, t[:int(0.55 * SR)], "exp") * (t[:int(0.55 * SR)] / 0.55) ** 1.8
    add_at(out, sub_rise * 0.42, 0.0)
    bloom_sub = sweep_sine(130.81, 65.41, time_axis(1.30), "exp") * ad_env(time_axis(1.30), 0.015, 0.55)
    add_at(out, bloom_sub * 0.45, 0.48)
    chord = [(261.63, -0.42), (392.00, 0.40), (587.33, -0.22), (659.25, 0.25), (783.99, 0.0)]
    for freq, pn in chord:
        v = brass_voice(freq, 1.35, rng, atk=0.14, rel=0.78, brighten=1.1, grit=0.0)
        add_at(out, pan_stereo(v, pn), 0.45, 0.17)
    for idx, freq in enumerate([1046.5, 1318.5, 1567.98, 2093.0]):
        st = 0.48 + idx * 0.08
        add_at(out, pan_stereo(crystal_bell(freq, dur - st, rng, decay_s=0.65, brightness=1.15), -0.45 + idx * 0.30), st, 0.24)
    out = reverb_stereo(out, rng, rt60=1.40, wet=0.38, predelay_ms=16.0, bright_hz=7800)
    return apply_fades(out, 0.008, 0.12)


def synth_hero_level_up(rng: np.random.Generator) -> np.ndarray:
    dur = 1.70
    out = np.zeros((int(round(dur * SR)), 2))
    # Heroic fifth stab + sparkling quartz cascade
    for freq, pn in [(329.63, -0.32), (493.88, 0.32), (659.25, 0.0)]:
        b1 = brass_voice(freq, 0.26, rng, atk=0.018, rel=0.12, brighten=1.25, grit=0.06)
        b2 = brass_voice(freq * 1.2599 if freq > 400 else freq, 1.25, rng, atk=0.035, rel=0.65, brighten=1.35, grit=0.05)
        add_at(out, pan_stereo(b1, pn), 0.0, 0.24)
        add_at(out, pan_stereo(b2, pn), 0.19, 0.24)
    # Cascading quartz bells E5-G#5-B5-E6-B6
    cascade = [(0.16, 659.25, -0.45), (0.25, 830.61, -0.20), (0.34, 987.77, 0.08), (0.43, 1318.51, 0.32), (0.54, 1975.53, 0.48)]
    for st, freq, pn in cascade:
        add_at(out, pan_stereo(crystal_bell(freq, dur - st, rng, decay_s=0.62, brightness=1.15), pn), st, 0.26)
    sub = sweep_sine(110, 55, time_axis(0.65), "log_fast") * ad_env(time_axis(0.65), 0.008, 0.28)
    add_at(out, sub * 0.42, 0.18)
    out = reverb_stereo(out, rng, rt60=1.10, wet=0.32, predelay_ms=13.0, bright_hz=7600)
    return apply_fades(out, 0.003, 0.10)


def synth_resource_deposit(rng: np.random.Generator) -> np.ndarray:
    dur = 0.68
    out = np.zeros((int(round(dur * SR)), 2))
    # Tumbling mineral/crystal grains panning L->R + warm chime resolve
    grains = [
        (0.00, 1174.66, -0.52, 0.28),
        (0.045, 1396.91, -0.28, 0.32),
        (0.092, 1567.98, 0.00, 0.30),
        (0.145, 1760.00, 0.28, 0.32),
        (0.195, 2093.00, 0.50, 0.26),
    ]
    for st, freq, pn, gn in grains:
        clink = crystal_bell(freq, 0.22, rng, decay_s=0.08, brightness=1.25, shimmer=0.003)
        tk = bp(white(int(0.025 * SR), rng), 3500, 9500, 2) * ad_env(time_axis(0.025), 0.0005, 0.006)
        add_at(out, pan_stereo(clink, pn), st, gn)
        add_at(out, pan_stereo(tk, pn), st, 0.20)
    resolve = crystal_bell(1046.5, 0.44, rng, decay_s=0.26, brightness=0.95)
    resolve2 = crystal_bell(1567.98, 0.40, rng, decay_s=0.24, brightness=0.85)
    add_at(out, pan_stereo(resolve, -0.18), 0.23, 0.36)
    add_at(out, pan_stereo(resolve2, 0.22), 0.25, 0.30)
    out = reverb_stereo(out, rng, rt60=0.45, wet=0.24, predelay_ms=7.0, bright_hz=7400)
    return apply_fades(out, 0.0015, 0.045)


def synth_alert_wave_horn(rng: np.random.Generator) -> np.ndarray:
    dur = 2.35
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Ominous deep Archon warhorn fifth + distant sub-drum boom
    drum = sweep_sine(96, 31, t, "log_fast") * ad_env(t, 0.006, 0.45)
    drum_noise = lp(brown_noise(len(t), rng), 260, 3) * ad_env(t, 0.004, 0.26)
    add_at(out, drum * 0.65 + drum_noise * 0.38, 0.0)
    horn_notes = [
        (73.42, -0.35, 0.42),   # D2
        (110.00, 0.35, 0.38),   # A2
        (87.31, -0.12, 0.20),   # F2 subtle dark grit
        (146.83, 0.14, 0.22),   # D3
    ]
    for freq, pn, gn in horn_notes:
        h = brass_voice(freq, 2.08, rng, atk=0.22, rel=0.95, brighten=1.05, grit=0.24, vibrato_hz=3.1)
        add_at(out, pan_stereo(h, pn), 0.08, gn)
    # Cavernous wind hiss
    wind = swept_bandpass_noise(brown_noise(len(t), rng), np.linspace(450, 920, len(t)), 0.48, 12)
    wind *= asr_env(t, 0.35, 0.55, 1.35)
    add_at(out, haas_widen(wind * 0.22, 14.0, 0.7), 0.0)
    out = soft_sat(out, 1.35)
    out = reverb_stereo(out, rng, rt60=1.55, wet=0.38, predelay_ms=18.0, bright_hz=3800)
    return apply_fades(out, 0.005, 0.14)


def synth_alert_under_attack(rng: np.random.Generator) -> np.ndarray:
    dur = 1.15
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Crisp rhythmic dual tactical klaxon (NOT raw sine!) + metallic sting + sub pulse
    for i, st in enumerate([0.0, 0.27, 0.54]):
        tt = time_axis(0.22)
        f_hi = 880.0 if i % 2 == 0 else 830.61
        f_lo = 659.25 if i % 2 == 0 else 587.33
        s1 = lp(bandlimited_saw(np.linspace(f_hi, f_lo, len(tt)), tt, 10), 2800, 3)
        s2 = fm_tone(f_hi * 0.5, f_hi * 1.5, 1.8, 0.3, 0.22, atk=0.005, dec=0.14)
        env = asr_env(tt, 0.008, 0.075, 0.12)
        pulse = (s1 * 0.48 + s2 * 0.34) * env
        add_at(out, pan_stereo(pulse, -0.35 if i % 2 == 0 else 0.35), st, 0.58 - i * 0.08)
        sub = sweep_sine(140, 52, tt, "log_fast") * ad_env(tt, 0.002, 0.12)
        add_at(out, sub * 0.48, st)
    sting = bp(white(int(0.10 * SR), rng), 2200, 6200, 2) * ad_env(time_axis(0.10), 0.001, 0.032)
    add_at(out, haas_widen(sting * 0.28, 6.0, 0.6), 0.0)
    out = soft_sat(out, 1.25)
    out = reverb_stereo(out, rng, rt60=0.58, wet=0.22, predelay_ms=9.0, bright_hz=5000)
    return apply_fades(out, 0.002, 0.065)


def synth_alert_low_hp(rng: np.random.Generator) -> np.ndarray:
    dur = 1.35
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Heavy muffled heartbeat double-thump + tense wavering sonar + static
    for st, f0, gn in [(0.00, 82, 0.85), (0.20, 68, 0.62), (0.68, 80, 0.80), (0.88, 65, 0.55)]:
        tt = time_axis(0.28)
        hb = sweep_sine(f0, 32, tt, "log_fast") * ad_env(tt, 0.006, 0.10)
        muf = lp(brown_noise(len(tt), rng), 180, 3) * ad_env(tt, 0.004, 0.08)
        add_at(out, hb * gn + muf * 0.35 * gn, st)
    sonar_f = 940.0 + 38.0 * np.sin(2.0 * np.pi * 6.5 * t)
    sonar = lp(bandlimited_saw(sonar_f, t, 8), 2600, 3) * ad_env(t, 0.015, 0.62)
    crackle = plasma_crackle(dur, rng, 30.0, 1400, 5200) * asr_env(t, 0.05, 0.4, 0.85)
    add_at(out, haas_widen(sonar * 0.24, 9.0, 0.65), 0.04)
    add_at(out, pan_stereo(crackle * 0.14, 0.32), 0.0)
    out = reverb_stereo(out, rng, rt60=0.75, wet=0.28, predelay_ms=10.0, bright_hz=4200)
    return apply_fades(out, 0.003, 0.09)


def synth_alert_hero_fell(rng: np.random.Generator) -> np.ndarray:
    dur = 2.20
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Solemn descending horn-cello dyad + echoing metallic toll
    notes = [
        (0.00, 164.81, 0.85, -0.28),  # E3
        (0.32, 130.81, 0.90, 0.25),   # C3
        (0.68, 123.47, 1.48, -0.10),  # B2
    ]
    for st, freq, d, pn in notes:
        v = brass_voice(freq, d, rng, atk=0.06, rel=d * 0.62, brighten=0.72, grit=0.14, vibrato_hz=3.8)
        add_at(out, pan_stereo(v, pn), st, 0.38)
    # Dark drone bed
    bed = brass_voice(61.74, 2.05, rng, atk=0.12, rel=1.10, brighten=0.50, grit=0.20, vibrato_hz=2.0)
    add_at(out, bed * 0.26, 0.05)
    # Distant metallic funeral toll
    toll = fm_tone(246.94, 349.23, 2.8, 0.18, 1.9, atk=0.003, dec=0.72)
    add_at(out, pan_stereo(toll, 0.42), 0.02, 0.26)
    wind = swept_bandpass_noise(pink_noise(len(t), rng), np.linspace(1100, 320, len(t)), 0.42, 12)
    wind *= asr_env(t, 0.12, 0.55, 1.45)
    add_at(out, haas_widen(wind * 0.18, 14.0, 0.7), 0.0)
    out = reverb_stereo(out, rng, rt60=1.55, wet=0.40, predelay_ms=16.0, bright_hz=3600)
    return apply_fades(out, 0.004, 0.14)


def synth_alert_hazard(rng: np.random.Generator) -> np.ndarray:
    dur = 1.45
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Rising siren-formant sweep + seismic/ion crackle + pulsing warning chime
    f_sw = 260.0 + 380.0 * (0.5 - 0.5 * np.cos(2.0 * np.pi * 1.45 * t))
    siren = lp(bandlimited_saw(f_sw, t, 12), 2400, 3) * asr_env(t, 0.04, 0.72, 0.65)
    ion = plasma_crackle(dur, rng, 65.0, 1200, 6800) * asr_env(t, 0.04, 0.65, 0.72)
    rumble = lp(brown_noise(len(t), rng), 190, 3) * asr_env(t, 0.06, 0.60, 0.76)
    add_at(out, haas_widen(siren * 0.26 + rumble * 0.48, 9.0, 0.65), 0.0)
    add_at(out, pan_stereo(ion * 0.24, -0.35), 0.0)
    for st, pn in [(0.05, -0.4), (0.48, 0.4), (0.90, 0.0)]:
        add_at(out, pan_stereo(fm_tone(932.33, 1318.5, 2.0, 0.2, 0.30, atk=0.003, dec=0.14), pn), st, 0.30)
    out = soft_sat(out, 1.25)
    out = reverb_stereo(out, rng, rt60=0.80, wet=0.28, predelay_ms=11.0, bright_hz=5400)
    return apply_fades(out, 0.003, 0.09)


def synth_relay_captured_ally(rng: np.random.Generator) -> np.ndarray:
    dur = 1.75
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Ascending power-up hum + proud ANU brass-crystal triad (F major)
    hum = sweep_sine(110, 349.23, t[:int(0.50 * SR)], "exp") * (t[:int(0.50 * SR)] / 0.50) ** 1.4
    add_at(out, hum * 0.28, 0.0)
    triad = [(174.61, -0.35, 0.22), (261.63, 0.32, 0.22), (349.23, -0.15, 0.20), (440.00, 0.20, 0.20), (523.25, 0.0, 0.16)]
    for freq, pn, gn in triad:
        add_at(out, pan_stereo(brass_voice(freq, 1.38, rng, atk=0.08, rel=0.72, brighten=1.18, grit=0.04), pn), 0.26, gn)
    bells = [(0.26, 698.46, -0.45), (0.37, 880.0, -0.10), (0.48, 1046.5, 0.25), (0.60, 1396.91, 0.45)]
    for st, freq, pn in bells:
        add_at(out, pan_stereo(crystal_bell(freq, dur - st, rng, decay_s=0.58, brightness=1.1), pn), st, 0.25)
    out = reverb_stereo(out, rng, rt60=1.20, wet=0.34, predelay_ms=14.0, bright_hz=7200)
    return apply_fades(out, 0.004, 0.11)


def synth_relay_captured_enemy(rng: np.random.Generator) -> np.ndarray:
    dur = 1.80
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Descending power-drain + distorted Archon brass tritone
    drain = sweep_sine(520, 62, t[:int(0.65 * SR)], "exp") * ad_env(t[:int(0.65 * SR)], 0.005, 0.34)
    add_at(out, haas_widen(drain * 0.36, 8.0, 0.6), 0.0)
    # Dark tritone: F2 - B2 - Eb3 - Ab3
    chord = [(87.31, -0.35, 0.30), (123.47, 0.35, 0.28), (155.56, -0.16, 0.20), (207.65, 0.18, 0.16)]
    for freq, pn, gn in chord:
        add_at(out, pan_stereo(brass_voice(freq, 1.55, rng, atk=0.10, rel=0.82, brighten=1.15, grit=0.32, vibrato_hz=2.8), pn), 0.16, gn)
    rift = plasma_crackle(dur, rng, 55.0, 750, 4800) * ad_env(t, 0.02, 0.45)
    add_at(out, pan_stereo(rift * 0.28, 0.22), 0.08)
    out = soft_sat(out, 1.45)
    out = reverb_stereo(out, rng, rt60=1.25, wet=0.36, predelay_ms=15.0, bright_hz=4200)
    return apply_fades(out, 0.003, 0.12)


def synth_relay_neutralized(rng: np.random.Generator) -> np.ndarray:
    dur = 1.10
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Decelerating turbine whirr + hollow open-fifth dissipation
    whirr = fm_tone(587.33, 293.66, 1.6, 0.2, 0.85, atk=0.015, dec=0.38, f_car_end=196.0)
    air = swept_bandpass_noise(pink_noise(len(t), rng), np.linspace(2600, 420, len(t)), 0.38, 12)
    air *= ad_env(t, 0.015, 0.38)
    c1 = crystal_bell(523.25, 0.90, rng, decay_s=0.42, brightness=0.65)
    c2 = crystal_bell(783.99, 0.82, rng, decay_s=0.35, brightness=0.55)
    add_at(out, haas_widen(whirr * 0.30, 8.0, 0.6), 0.0)
    add_at(out, haas_widen(air * 0.26, 8.0, 0.6), 0.0)
    add_at(out, pan_stereo(c1, -0.32), 0.12, 0.34)
    add_at(out, pan_stereo(c2, 0.32), 0.18, 0.26)
    out = reverb_stereo(out, rng, rt60=0.85, wet=0.30, predelay_ms=12.0, bright_hz=5000)
    return apply_fades(out, 0.003, 0.08)


def synth_orbital_telegraph(rng: np.random.Generator) -> np.ndarray:
    dur = 1.90
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Rising high-energy orbital capacitor whine + accelerating lock pings + sub pressure drop
    whine = lp(bandlimited_saw(sweep_sine(180, 2100, t, "exp") * 0 + (180.0 * (2100.0 / 180.0) ** (t / dur)), t, 8), 4600, 3)
    whine_env = (t / dur) ** 1.65 * np.where(t > dur - 0.12, np.clip((dur - t) / 0.12, 0.0, 1.0), 1.0)
    add_at(out, haas_widen(whine * whine_env * 0.24, 10.0, 0.6), 0.0)
    # Accelerating targeting pings
    ping_times = [0.05, 0.45, 0.78, 1.05, 1.27, 1.44, 1.58, 1.69]
    for i, st in enumerate(ping_times):
        p = crystal_bell(1320.0 + i * 95.0, 0.18, rng, decay_s=0.06, brightness=1.1)
        add_at(out, pan_stereo(p, -0.45 if i % 2 == 0 else 0.45), st, 0.24 + i * 0.03)
    # Deep ominous air-pressure swell
    sub = sweep_sine(95, 38, t, "exp") * ((t / dur) ** 1.3)
    add_at(out, sub * 0.50, 0.0)
    out = soft_sat(out, 1.2)
    out = reverb_stereo(out, rng, rt60=0.80, wet=0.26, predelay_ms=10.0, bright_hz=6800)
    return apply_fades(out, 0.006, 0.06)


def synth_general_spawn(rng: np.random.Generator) -> np.ndarray:
    dur = 2.40
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Tectonic arrival impact + dimensional rift tear + towering dark brass minor/dim chord
    sub_imp = sweep_sine(118, 28, t, "log_fast") * ad_env(t, 0.004, 0.68)
    blast = lp(pink_noise(len(t), rng), 900, 3) * ad_env(t, 0.003, 0.42)
    rift = plasma_crackle(0.95, rng, 95.0, 800, 6200) * ad_env(time_axis(0.95), 0.004, 0.36)
    tear = swept_bandpass_noise(white(len(t), rng), np.linspace(3800, 420, len(t)), 0.32, 16)
    tear *= ad_env(t, 0.008, 0.38)
    add_at(out, sub_imp * 0.85 + blast * 0.42, 0.0)
    add_at(out, haas_widen(rift * 0.34, 12.0, 0.72), 0.02)
    add_at(out, haas_widen(tear * 0.28, 12.0, 0.72), 0.02)
    # Dark towering brass C2-G2-Eb3-F#3
    chord = [(65.41, -0.35, 0.34), (98.00, 0.35, 0.30), (155.56, -0.22, 0.22), (185.00, 0.22, 0.16)]
    for freq, pn, gn in chord:
        add_at(out, pan_stereo(brass_voice(freq, 2.05, rng, atk=0.14, rel=1.05, brighten=1.20, grit=0.34, vibrato_hz=2.5), pn), 0.12, gn)
    out = soft_sat(out, 1.55)
    out = reverb_stereo(out, rng, rt60=1.70, wet=0.40, predelay_ms=18.0, bright_hz=4800)
    return apply_fades(out, 0.003, 0.15)


def synth_general_ability(rng: np.random.Generator) -> np.ndarray:
    dur = 1.60
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Swirling stereo FM vortex + crackling arc bursts + resonant formant swell + sharp snap
    lfo = np.sin(2.0 * np.pi * 5.2 * t)
    vortex = fm_tone(185.0, 277.18, 6.5, 0.8, dur, atk=0.06, dec=0.65, f_car_end=554.37)
    vortex_l = vortex * (0.65 + 0.35 * lfo)
    vortex_r = vortex * (0.65 - 0.35 * lfo)
    add_at(out, np.stack([vortex_l, vortex_r], axis=1) * 0.42, 0.0)
    arcs = plasma_crackle(dur, rng, 78.0, 1200, 7400) * asr_env(t, 0.08, 0.55, 0.90)
    add_at(out, haas_widen(arcs * 0.28, 10.0, 0.72), 0.0)
    # Sharp commander release snap at 0.32s
    snap_t = time_axis(0.60)
    snap_sub = sweep_sine(190, 42, snap_t, "log_fast") * ad_env(snap_t, 0.002, 0.18)
    snap_hi = bp(white(len(snap_t), rng), 1400, 6200, 2) * ad_env(snap_t, 0.001, 0.045)
    add_at(out, snap_sub * 0.65, 0.32)
    add_at(out, haas_widen(snap_hi * 0.36, 7.0, 0.6), 0.32)
    out = soft_sat(out, 1.35)
    out = reverb_stereo(out, rng, rt60=1.15, wet=0.34, predelay_ms=13.0, bright_hz=6400)
    return apply_fades(out, 0.004, 0.11)


def synth_outcome_victory(rng: np.random.Generator) -> np.ndarray:
    dur = 2.95
    out = np.zeros((int(round(dur * SR)), 2))
    # Grand sci-fi brass fanfare: C -> G/B -> F -> G -> Cmaj9
    # Timpani pickup
    for st, f0, gn in [(0.00, 98.0, 0.36), (0.14, 130.81, 0.52), (1.12, 130.81, 0.62)]:
        tt = time_axis(0.55)
        tp = sweep_sine(f0 * 1.15, f0 * 0.72, tt, "log_fast") * ad_env(tt, 0.004, 0.22)
        add_at(out, tp * gn, st)
    prog = [
        (0.14, 0.32, [130.81, 196.00, 261.63, 329.63, 523.25], 0.17),  # C
        (0.42, 0.30, [123.47, 196.00, 293.66, 392.00, 493.88], 0.16),  # G/B
        (0.68, 0.32, [174.61, 261.63, 349.23, 440.00, 523.25], 0.17),  # F
        (0.92, 0.26, [196.00, 246.94, 293.66, 392.00, 587.33], 0.17),  # G
        (1.12, 1.80, [130.81, 196.00, 261.63, 329.63, 392.00, 587.33, 659.25], 0.15),  # Cmaj9
    ]
    for st, chord_dur, freqs, gn in prog:
        for idx, freq in enumerate(freqs):
            pn = np.linspace(-0.55, 0.55, len(freqs))[idx]
            v = brass_voice(freq, chord_dur, rng, atk=0.045, rel=chord_dur * 0.62,
                            brighten=1.25 if st >= 1.1 else 1.12, grit=0.05)
            add_at(out, pan_stereo(v, float(pn)), st, gn)
    # ANU crystalline crown shimmer on final chord
    crown = [(1.14, 1046.5, -0.48), (1.26, 1318.51, -0.18), (1.38, 1567.98, 0.18), (1.50, 2093.0, 0.48), (1.66, 2349.32, 0.0)]
    for st, freq, pn in crown:
        add_at(out, pan_stereo(crystal_bell(freq, dur - st, rng, decay_s=0.95, brightness=1.15), pn), st, 0.20)
    out = soft_sat(out, 1.15)
    out = reverb_stereo(out, rng, rt60=1.80, wet=0.38, predelay_ms=18.0, bright_hz=7200)
    return apply_fades(out, 0.005, 0.22)


def synth_outcome_defeat(rng: np.random.Generator) -> np.ndarray:
    dur = 2.85
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Crushing dark dirge: Dm -> Bb -> A7sus -> Dm (deep)
    for st, f0, gn in [(0.00, 73.42, 0.72), (0.72, 58.27, 0.56), (1.32, 55.00, 0.58)]:
        tt = time_axis(0.85)
        tm = sweep_sine(f0 * 1.18, f0 * 0.68, tt, "log_fast") * ad_env(tt, 0.008, 0.36)
        add_at(out, tm * gn, st)
    prog = [
        (0.06, 0.78, [73.42, 110.00, 174.61, 220.00], 0.22),   # Dm
        (0.72, 0.72, [58.27, 116.54, 146.83, 233.08], 0.21),   # Bb
        (1.26, 0.70, [55.00, 110.00, 146.83, 196.00], 0.20),   # A7sus
        (1.76, 1.06, [73.42, 110.00, 146.83, 174.61], 0.21),   # Dm
    ]
    for st, d, freqs, gn in prog:
        for idx, freq in enumerate(freqs):
            pn = np.linspace(-0.48, 0.48, len(freqs))[idx]
            v = brass_voice(freq, d, rng, atk=0.09, rel=d * 0.64, brighten=0.68, grit=0.22, vibrato_hz=3.1)
            add_at(out, pan_stereo(v, float(pn)), st, gn)
    ash = swept_bandpass_noise(brown_noise(len(t), rng), np.linspace(950, 220, len(t)), 0.45, 14)
    ash *= asr_env(t, 0.15, 0.90, 1.70)
    add_at(out, haas_widen(ash * 0.22, 15.0, 0.7), 0.0)
    out = soft_sat(out, 1.25)
    out = reverb_stereo(out, rng, rt60=1.85, wet=0.40, predelay_ms=20.0, bright_hz=3400)
    return apply_fades(out, 0.005, 0.24)


def synth_outcome_draw(rng: np.random.Generator) -> np.ndarray:
    dur = 2.55
    t = time_axis(dur)
    out = np.zeros((len(t), 2))
    # Tense unresolved suspended chord (D2-A2-E3-G3-C4) + distant echoing chime
    chord = [(73.42, -0.35, 0.22), (110.00, 0.35, 0.20), (164.81, -0.20, 0.18), (196.00, 0.22, 0.18), (261.63, 0.0, 0.16)]
    for freq, pn, gn in chord:
        v = brass_voice(freq, 2.35, rng, atk=0.18, rel=1.25, brighten=0.82, grit=0.10, vibrato_hz=3.5)
        add_at(out, pan_stereo(v, pn), 0.08, gn)
    for st, freq, pn in [(0.12, 587.33, -0.42), (0.58, 523.25, 0.42), (1.08, 493.88, -0.10)]:
        add_at(out, pan_stereo(crystal_bell(freq, dur - st, rng, decay_s=0.85, brightness=0.72), pn), st, 0.22)
    wind = swept_bandpass_noise(pink_noise(len(t), rng), np.linspace(1400, 480, len(t)), 0.42, 12)
    wind *= asr_env(t, 0.18, 0.65, 1.60)
    add_at(out, haas_widen(wind * 0.14, 14.0, 0.72), 0.0)
    out = reverb_stereo(out, rng, rt60=1.70, wet=0.38, predelay_ms=18.0, bright_hz=5000)
    return apply_fades(out, 0.006, 0.22)


# ---------------------------------------------------------------------------
# B1. Mono Rapid-Fire Combat (loadType: 0, forceToMono: 1, 0.12s - 0.38s)
# ---------------------------------------------------------------------------

def synth_wpn_rifle_01(rng: np.random.Generator) -> np.ndarray:
    dur = 0.14
    t = time_axis(dur)
    click = bp(white(len(t), rng), 2600, 8200, 2) * ad_env(t, 0.0004, 0.006)
    crack = bp(white(len(t), rng), 1300, 4800, 3) * ad_env(t, 0.0008, 0.022)
    punch = sweep_sine(270, 82, t, "log_fast") * ad_env(t, 0.0008, 0.030)
    bolt = bp(white(len(t), rng), 2000, 4200, 3) * ad_env(np.maximum(t - 0.036, 0.0), 0.0005, 0.010)
    bolt[t < 0.036] = 0.0
    out = click * 0.65 + crack * 0.85 + punch * 0.78 + bolt * 0.22
    out = soft_sat(out, 2.2)
    return apply_fades(out, 0.0005, 0.012)


def synth_wpn_rifle_02(rng: np.random.Generator) -> np.ndarray:
    dur = 0.15
    t = time_axis(dur)
    click = bp(white(len(t), rng), 3200, 9200, 2) * ad_env(t, 0.0004, 0.0055)
    crack = bp(white(len(t), rng), 1650, 5600, 3) * ad_env(t, 0.0009, 0.024)
    punch = sweep_sine(305, 92, t, "log_fast") * ad_env(t, 0.0007, 0.028)
    ring = fm_tone(920, 1840, 1.5, 0.1, dur, atk=0.0005, dec=0.018) * 0.22
    out = click * 0.70 + crack * 0.82 + punch * 0.74 + ring
    out = soft_sat(out, 2.3)
    return apply_fades(out, 0.0005, 0.014)


def synth_wpn_laser_01(rng: np.random.Generator) -> np.ndarray:
    dur = 0.20
    t = time_axis(dur)
    zap = sweep_sine(3400, 390, t, "exp") * ad_env(t, 0.001, 0.068)
    zap2 = lp(bandlimited_saw(3400.0 * ((390.0 / 3400.0) ** (t / dur)), t, 8), 6400, 2) * ad_env(t, 0.001, 0.048)
    sizzle = bp(white(len(t), rng), 2800, 9000, 2) * ad_env(t, 0.001, 0.032)
    punch = sweep_sine(320, 110, t, "log_fast") * ad_env(t, 0.001, 0.024)
    out = zap * 0.62 + zap2 * 0.42 + sizzle * 0.30 + punch * 0.30
    out = soft_sat(out, 1.8)
    return apply_fades(out, 0.0008, 0.018)


def synth_wpn_laser_02(rng: np.random.Generator) -> np.ndarray:
    dur = 0.21
    t = time_axis(dur)
    f_arr = 2850.0 * ((330.0 / 2850.0) ** (t / dur))
    z1 = np.sin(2.0 * np.pi * np.cumsum(f_arr) / SR)
    z2 = np.sin(2.0 * np.pi * np.cumsum(f_arr * 1.032) / SR)
    fm = fm_tone(1950, 650, 3.0, 0.2, dur, atk=0.001, dec=0.055, f_car_end=290)
    env = ad_env(t, 0.001, 0.072)
    sizzle = bp(white(len(t), rng), 2200, 7600, 2) * ad_env(t, 0.001, 0.035)
    out = (z1 + z2) * 0.34 * env + fm * 0.42 + sizzle * 0.28
    out = soft_sat(out, 1.9)
    return apply_fades(out, 0.0008, 0.018)


def synth_wpn_cannon_01(rng: np.random.Generator) -> np.ndarray:
    dur = 0.36
    t = time_axis(dur)
    sub = sweep_sine(148, 36, t, "log_fast") * ad_env(t, 0.0018, 0.125)
    blast = bp(pink_noise(len(t), rng), 220, 2800, 3) * ad_env(t, 0.0012, 0.075)
    snap = bp(white(len(t), rng), 1800, 6400, 2) * ad_env(t, 0.0005, 0.016)
    breech = fm_tone(240, 372, 2.8, 0.15, dur, atk=0.001, dec=0.085) * 0.26
    out = sub * 0.92 + blast * 0.72 + snap * 0.42 + breech
    out = soft_sat(out, 2.1)
    return apply_fades(out, 0.001, 0.032)


def synth_wpn_cannon_02(rng: np.random.Generator) -> np.ndarray:
    dur = 0.38
    t = time_axis(dur)
    sub = sweep_sine(130, 32, t, "log_fast") * ad_env(t, 0.0020, 0.138)
    blast = bp(brown_noise(len(t), rng), 150, 2100, 3) * ad_env(t, 0.0015, 0.088)
    snap = bp(white(len(t), rng), 1500, 5800, 2) * ad_env(t, 0.0006, 0.019)
    breech = fm_tone(205, 315, 3.2, 0.2, dur, atk=0.001, dec=0.095) * 0.28
    out = sub * 0.96 + blast * 0.76 + snap * 0.38 + breech
    out = soft_sat(out, 2.2)
    return apply_fades(out, 0.001, 0.035)


def synth_wpn_turret_aa(rng: np.random.Generator) -> np.ndarray:
    dur = 0.18
    out = np.zeros(int(round(dur * SR)))
    # Crisp twin-flak double-tap burst
    for st, pitch_mul, gn in [(0.000, 1.00, 0.92), (0.056, 1.08, 0.80)]:
        tt = time_axis(0.11)
        pop = sweep_sine(360 * pitch_mul, 98, tt, "log_fast") * ad_env(tt, 0.0006, 0.025)
        bark = bp(white(len(tt), rng), 1100, 5400, 3) * ad_env(tt, 0.0006, 0.022)
        ping = fm_tone(1280 * pitch_mul, 2560, 1.4, 0.1, 0.11, atk=0.0005, dec=0.016) * 0.22
        add_at(out, pop * 0.75 + bark * 0.75 + ping, st, gn)
    out = soft_sat(out, 2.1)
    return apply_fades(out, 0.0005, 0.015)


def synth_wpn_air_plasma(rng: np.random.Generator) -> np.ndarray:
    dur = 0.28
    t = time_axis(dur)
    # Throaty gunship plasma bolt
    core = sweep_sine(960, 145, t, "exp") * ad_env(t, 0.0018, 0.095)
    fm = fm_tone(720, 240, 4.5, 0.4, dur, atk=0.0015, dec=0.088, f_car_end=135)
    flutter = (0.75 + 0.25 * np.sin(2.0 * np.pi * 46.0 * t))
    fizz = bp(white(len(t), rng), 1800, 7200, 2) * ad_env(t, 0.002, 0.060)
    punch = sweep_sine(220, 68, t, "log_fast") * ad_env(t, 0.001, 0.045)
    out = (core * 0.55 + fm * 0.48) * flutter + fizz * 0.32 + punch * 0.45
    out = soft_sat(out, 1.9)
    return apply_fades(out, 0.001, 0.024)


def synth_wpn_melee_swing(rng: np.random.Generator) -> np.ndarray:
    dur = 0.24
    t = time_axis(dur)
    # Fast swept energy-blade whoosh + crystalline hum
    f_curve = 320.0 + 1850.0 * np.sin(np.pi * np.clip(t / dur, 0.0, 1.0)) ** 1.3
    whoosh = swept_bandpass_noise(pink_noise(len(t), rng), f_curve, 0.36, 12)
    env = np.sin(np.pi * np.clip(t / dur, 0.0, 1.0)) ** 1.15
    hum = np.sin(2.0 * np.pi * np.cumsum(260.0 + 240.0 * env) / SR) * env * 0.26
    edge = np.sin(2.0 * np.pi * np.cumsum(780.0 + 620.0 * env) / SR) * env * 0.14
    out = whoosh * env * 0.90 + hum + edge
    return apply_fades(out, 0.004, 0.020)


def synth_hit_light_01(rng: np.random.Generator) -> np.ndarray:
    dur = 0.12
    t = time_axis(dur)
    tick = bp(white(len(t), rng), 1800, 6800, 3) * ad_env(t, 0.0005, 0.015)
    th = sweep_sine(310, 95, t, "log_fast") * ad_env(t, 0.0007, 0.022)
    ping = fm_tone(1140, 1790, 1.8, 0.1, dur, atk=0.0005, dec=0.018) * 0.28
    out = tick * 0.72 + th * 0.58 + ping
    out = soft_sat(out, 1.9)
    return apply_fades(out, 0.0005, 0.012)


def synth_hit_heavy_01(rng: np.random.Generator) -> np.ndarray:
    dur = 0.22
    t = time_axis(dur)
    th = sweep_sine(205, 48, t, "log_fast") * ad_env(t, 0.001, 0.068)
    crunch = bp(pink_noise(len(t), rng), 450, 3400, 3) * ad_env(t, 0.0008, 0.048)
    spark = bp(white(len(t), rng), 2600, 8200, 2) * ad_env(t, 0.0005, 0.018)
    clang = fm_tone(340, 517, 3.6, 0.2, dur, atk=0.0008, dec=0.055) * 0.34
    out = th * 0.88 + crunch * 0.65 + spark * 0.34 + clang
    out = soft_sat(out, 2.2)
    return apply_fades(out, 0.0006, 0.020)


def synth_hit_shield(rng: np.random.Generator) -> np.ndarray:
    dur = 0.24
    t = time_axis(dur)
    ring = (
        np.sin(2.0 * np.pi * 1120 * t) * 0.42
        + np.sin(2.0 * np.pi * 1695 * t + 0.4 * np.sin(2 * np.pi * 24 * t)) * 0.32
        + np.sin(2.0 * np.pi * 2440 * t) * 0.22
    ) * ad_env(t, 0.001, 0.072)
    zap = plasma_crackle(dur, rng, 100.0, 2200, 8200) * ad_env(t, 0.001, 0.042)
    th = sweep_sine(420, 140, t, "exp") * ad_env(t, 0.001, 0.032)
    out = ring * 0.72 + zap * 0.44 + th * 0.34
    out = soft_sat(out, 1.5)
    return apply_fades(out, 0.0008, 0.022)


# ---------------------------------------------------------------------------
# B2. Mono Heavy Impacts & Deaths (loadType: 1, forceToMono: 1, 0.55s - 1.80s)
# ---------------------------------------------------------------------------

def synth_shield_break(rng: np.random.Generator) -> np.ndarray:
    dur = 0.78
    t = time_axis(dur)
    out = np.zeros(len(t))
    # Collapse whine + glass-shard scatter + electric dump
    collapse = fm_tone(1760, 880, 3.8, 0.4, 0.56, atk=0.002, dec=0.22, f_car_end=92)
    sub = sweep_sine(190, 38, t, "log_fast") * ad_env(t, 0.002, 0.22)
    arc = plasma_crackle(dur, rng, 85.0, 1400, 8200) * ad_env(t, 0.001, 0.20)
    add_at(out, collapse * 0.52, 0.0)
    add_at(out, sub * 0.65 + arc * 0.42, 0.0)
    # Crystalline shard scatter
    for i in range(14):
        st = rng.uniform(0.0, 0.42)
        f = rng.uniform(1600, 4800)
        sh = crystal_bell(f, max(0.06, dur - st), rng, decay_s=rng.uniform(0.04, 0.14), brightness=1.2)
        add_at(out, sh, st, rng.uniform(0.09, 0.22))
    out = soft_sat(out, 1.65)
    return apply_fades(out, 0.0015, 0.055)


def synth_orbital_impact(rng: np.random.Generator) -> np.ndarray:
    dur = 1.75
    t = time_axis(dur)
    out = np.zeros(len(t))
    # Cataclysmic white-hot crack -> sub shockwave -> rolling thunder -> debris rain
    crack = bp(white(len(t), rng), 900, 8200, 2) * ad_env(t, 0.0008, 0.065)
    sub = sweep_sine(118, 24, t, "log_fast") * ad_env(t, 0.004, 0.55)
    boom = lp(brown_noise(len(t), rng), 520, 3) * ad_env(t, 0.006, 0.48)
    roar = bp(pink_noise(len(t), rng), 180, 1800, 2) * ad_env(t, 0.015, 0.36)
    out += crack * 0.62 + sub * 0.95 + boom * 0.72 + roar * 0.40
    # Debris pops
    for _ in range(12):
        st = rng.uniform(0.18, 1.15)
        tt = time_axis(0.16)
        pop = bp(white(len(tt), rng), rng.uniform(450, 1800), rng.uniform(2200, 6200), 2) * ad_env(tt, 0.001, rng.uniform(0.02, 0.06))
        add_at(out, pop, st, rng.uniform(0.08, 0.22))
    out = soft_sat(out, 2.0)
    return apply_fades(out, 0.0015, 0.14)


def synth_explosion_building(rng: np.random.Generator) -> np.ndarray:
    dur = 1.55
    t = time_axis(dur)
    out = np.zeros(len(t))
    sub = sweep_sine(105, 28, t, "log_fast") * ad_env(t, 0.003, 0.44)
    det = lp(pink_noise(len(t), rng), 1200, 3) * ad_env(t, 0.002, 0.32)
    add_at(out, sub * 0.88 + det * 0.68, 0.0)
    # Delayed secondary collapse blast
    tt2 = time_axis(1.05)
    sub2 = sweep_sine(92, 26, tt2, "log_fast") * ad_env(tt2, 0.004, 0.34)
    det2 = lp(brown_noise(len(tt2), rng), 800, 3) * ad_env(tt2, 0.003, 0.28)
    add_at(out, sub2 * 0.62 + det2 * 0.48, 0.28)
    # Groaning steel girder
    groan = fm_tone(145, 206, 4.2, 0.8, 0.85, atk=0.05, dec=0.35, f_car_end=72)
    add_at(out, groan * 0.26, 0.16)
    # Rubble scatter
    for _ in range(16):
        st = rng.uniform(0.14, 1.12)
        tt = time_axis(0.12)
        r = bp(white(len(tt), rng), rng.uniform(300, 1200), rng.uniform(1600, 4600), 3) * ad_env(tt, 0.001, rng.uniform(0.015, 0.045))
        add_at(out, r, st, rng.uniform(0.08, 0.22))
    out = soft_sat(out, 2.0)
    return apply_fades(out, 0.0015, 0.12)


def synth_explosion_air(rng: np.random.Generator) -> np.ndarray:
    dur = 1.10
    t = time_axis(dur)
    out = np.zeros(len(t))
    # High-altitude pop + shrapnel tear + fuselage spin-down whistle (less sub mud!)
    pop = sweep_sine(185, 48, t, "log_fast") * ad_env(t, 0.0015, 0.22)
    burst = bp(white(len(t), rng), 480, 5600, 2) * ad_env(t, 0.001, 0.18)
    rumble = lp(pink_noise(len(t), rng), 480, 2) * ad_env(t, 0.004, 0.24)
    whistle = sweep_sine(1480, 310, t, "exp") * ad_env(t, 0.02, 0.34) * 0.22
    add_at(out, pop * 0.72 + burst * 0.65 + rumble * 0.38 + whistle, 0.0)
    for _ in range(7):
        st = rng.uniform(0.08, 0.62)
        tt = time_axis(0.09)
        sh = bp(white(len(tt), rng), rng.uniform(1400, 3200), rng.uniform(4200, 8200), 2) * ad_env(tt, 0.0008, 0.024)
        add_at(out, sh, st, rng.uniform(0.10, 0.24))
    out = soft_sat(out, 1.9)
    return apply_fades(out, 0.001, 0.09)


def synth_death_infantry_01(rng: np.random.Generator) -> np.ndarray:
    dur = 0.62
    t = time_axis(dur)
    # Armor impact thud + electronic suit power-down chirp + comm static hiss
    thud = sweep_sine(165, 48, t, "log_fast") * ad_env(t, 0.002, 0.12)
    armor = bp(pink_noise(len(t), rng), 380, 2400, 3) * ad_env(t, 0.001, 0.055)
    chirp = sweep_sine(940, 175, t, "exp") * ad_env(t, 0.01, 0.18)
    static = bp(white(len(t), rng), 1600, 5600, 3) * ad_env(t, 0.008, 0.14)
    drop = sweep_sine(118, 42, np.maximum(t - 0.18, 0.0), "log_fast") * ad_env(np.maximum(t - 0.18, 0.0), 0.002, 0.09)
    drop[t < 0.18] = 0.0
    out = thud * 0.68 + armor * 0.42 + chirp * 0.28 + static * 0.22 + drop * 0.50
    out = soft_sat(out, 1.65)
    return apply_fades(out, 0.0015, 0.05)


def synth_death_mech_01(rng: np.random.Generator) -> np.ndarray:
    dur = 1.28
    t = time_axis(dur)
    out = np.zeros(len(t))
    # Servo seizure screech + double internal blast + power spool-down + heavy steel crash
    screech = fm_tone(820, 1180, 4.5, 0.8, 0.45, atk=0.008, dec=0.18, f_car_end=310)
    spool = sweep_sine(480, 52, t, "exp") * ad_env(t, 0.015, 0.44)
    add_at(out, screech * 0.30, 0.0)
    add_at(out, spool * 0.34, 0.0)
    for st, gn in [(0.06, 0.68), (0.34, 0.56)]:
        tt = time_axis(0.50)
        ex = sweep_sine(140, 34, tt, "log_fast") * ad_env(tt, 0.002, 0.18)
        exn = bp(pink_noise(len(tt), rng), 260, 2600, 3) * ad_env(tt, 0.001, 0.11)
        add_at(out, ex * 0.78 + exn * 0.54, st, gn)
    # Heavy chassis crash at 0.62s
    tt_c = time_axis(0.66)
    cr_sub = sweep_sine(105, 29, tt_c, "log_fast") * ad_env(tt_c, 0.003, 0.24)
    cr_met = fm_tone(210, 326, 3.8, 0.2, 0.52, atk=0.002, dec=0.18)
    cr_n = bp(white(len(tt_c), rng), 500, 4200, 2) * ad_env(tt_c, 0.001, 0.10)
    add_at(out, cr_sub * 0.88 + cr_n * 0.42, 0.62)
    add_at(out, cr_met * 0.34, 0.62)
    out = soft_sat(out, 1.95)
    return apply_fades(out, 0.0015, 0.10)


def synth_death_general(rng: np.random.Generator) -> np.ndarray:
    dur = 1.78
    t = time_axis(dur)
    out = np.zeros(len(t))
    # Void implosion -> collapsing dark horn overtone -> rift burst -> shockwave
    imp_sw = sweep_sine(360, 42, t[:int(0.28 * SR)], "exp") * (t[:int(0.28 * SR)] / 0.28) ** 1.4
    add_at(out, imp_sw * 0.36, 0.0)
    # Big burst at 0.24s
    tt = time_axis(1.54)
    sub = sweep_sine(112, 24, tt, "log_fast") * ad_env(tt, 0.004, 0.58)
    boom = lp(brown_noise(len(tt), rng), 620, 3) * ad_env(tt, 0.005, 0.46)
    rift = plasma_crackle(1.25, rng, 88.0, 900, 6800) * ad_env(time_axis(1.25), 0.002, 0.38)
    add_at(out, sub * 0.92 + boom * 0.64, 0.24)
    add_at(out, rift * 0.38, 0.22)
    # Collapsing dark horn-scream overtone
    h_f = 220.0 * (65.41 / 220.0) ** (tt / 1.54)
    horn = lp(bandlimited_saw(h_f, tt, 16) + 0.5 * bandlimited_saw(h_f * 1.414, tt, 12), 1800, 3)
    horn *= ad_env(tt, 0.025, 0.56)
    add_at(out, horn * 0.36, 0.16)
    out = soft_sat(out, 2.0)
    return apply_fades(out, 0.003, 0.14)


# ---------------------------------------------------------------------------
# C. Seamless 12.0s Stereo Glacial Ambience Loop (loadType: 2 Streaming)
# ---------------------------------------------------------------------------

def synth_amb_glacial_loop(rng: np.random.Generator) -> np.ndarray:
    dur = 12.0
    n = int(round(dur * SR))  # 576000 samples exact
    t = np.arange(n, dtype=np.float64) / SR
    out = np.zeros((n, 2), dtype=np.float64)

    # 1. Deep sub-glacial resonant cavity drone (strictly periodic frequencies k / 12.0 Hz!)
    drone_freqs = [
        (48.0, 0.24, 1, 0.0),
        (72.0, 0.14, 2, 0.35),
        (96.0, 0.09, 3, -0.35),
        (144.0, 0.045, 2, 0.15),
    ]
    for f, amp, lfo_cycles, pn in drone_freqs:
        f_per = round(f * dur) / dur
        mod = 0.72 + 0.28 * np.sin(2.0 * np.pi * (lfo_cycles / dur) * t + rng.uniform(0, 6.28))
        wave_d = np.sin(2.0 * np.pi * f_per * t + rng.uniform(0, 6.28)) * mod * amp
        out += pan_stereo(wave_d, pn)

    # 2. Wide katabatic Arctic wind (circular FFT bandpass + periodic slow LFO panning!)
    w_low_l = circular_bandpass(make_periodic_noise(n, rng, "brown"), 65.0, 260.0)
    w_low_r = circular_bandpass(make_periodic_noise(n, rng, "brown"), 65.0, 260.0)
    gust_l = 0.58 + 0.42 * np.sin(2.0 * np.pi * (2.0 / dur) * t + 0.4)
    gust_r = 0.58 + 0.42 * np.sin(2.0 * np.pi * (2.0 / dur) * t + 2.0)
    out[:, 0] += w_low_l * gust_l * 0.42
    out[:, 1] += w_low_r * gust_r * 0.42

    w_hi_l = circular_bandpass(make_periodic_noise(n, rng, "pink"), 420.0, 1650.0)
    w_hi_r = circular_bandpass(make_periodic_noise(n, rng, "pink"), 460.0, 1850.0)
    howl_l = 0.45 + 0.55 * (0.5 + 0.5 * np.sin(2.0 * np.pi * (1.0 / dur) * t + 0.2)) ** 1.4
    howl_r = 0.45 + 0.55 * (0.5 + 0.5 * np.sin(2.0 * np.pi * (1.0 / dur) * t + 1.9)) ** 1.4
    out[:, 0] += w_hi_l * howl_l * 0.26
    out[:, 1] += w_hi_r * howl_r * 0.26

    # Whistling ridge tone (strictly periodic modulation & carrier)
    ridge_l = circular_bandpass(make_periodic_noise(n, rng, "pink"), 900.0, 1450.0)
    ridge_r = circular_bandpass(make_periodic_noise(n, rng, "pink"), 1020.0, 1600.0)
    ridge_env = 0.25 + 0.75 * (0.5 + 0.5 * np.sin(2.0 * np.pi * (3.0 / dur) * t + 1.1)) ** 2.2
    out[:, 0] += ridge_l * ridge_env * 0.14
    out[:, 1] += ridge_r * (1.0 - 0.55 * ridge_env) * 0.14

    # Helper to add events circularly wrapped so t=12 wraps cleanly to t=0!
    def add_circular(src: np.ndarray, start_s: float, gain: float) -> None:
        i0 = int(round(start_s * SR)) % n
        m = src.shape[0]
        first = min(m, n - i0)
        out[i0:i0 + first] += src[:first] * gain
        if first < m:
            rem = m - first
            out[:rem] += src[first:first + rem] * gain

    # 3. High crystalline frost shimmer glints (F#5 / C#6 / G#6 / B5 pentatonic ice crystals)
    ice_freqs = [739.99, 880.0, 987.77, 1108.73, 1479.98, 1661.22, 1975.53]
    for st in [0.9, 2.3, 3.8, 5.1, 6.9, 8.4, 9.7, 11.2]:
        freq = ice_freqs[int(rng.integers(0, len(ice_freqs)))]
        pn = float(rng.uniform(-0.75, 0.75))
        glint = crystal_bell(freq, 1.85, rng, decay_s=0.68, brightness=0.85, shimmer=0.002)
        glint = apply_fades(glint, 0.04, 0.18)
        add_circular(pan_stereo(glint, pn), st, float(rng.uniform(0.055, 0.095)))

    # 4. Subtle deep glacier ice-stress creaks (away from peak, wrapped circularly)
    for st, pn, f_base in [(1.6, -0.45, 195.0), (5.8, 0.52, 168.0), (9.9, -0.22, 215.0)]:
        d_c = 1.35
        tt = time_axis(d_c)
        cr = bp(brown_noise(len(tt), rng), f_base * 0.7, f_base * 2.8, 3)
        cr_tone = fm_tone(f_base, f_base * 0.52, 3.2, 0.4, d_c, atk=0.14, dec=0.45, f_car_end=f_base * 0.62)
        env = np.sin(np.pi * np.clip(tt / d_c, 0.0, 1.0)) ** 1.6
        creak = apply_fades((cr * 0.55 + cr_tone * 0.30) * env, 0.08, 0.16)
        add_circular(pan_stereo(creak, pn), st, 0.20)

    # Zero-mean safety for seamless circular playback (no abrupt fade-to-zero!)
    out -= np.mean(out, axis=0, keepdims=True)
    # Verify micro circular continuity by gentle 16-sample wrap smoothing if needed
    return out


# ---------------------------------------------------------------------------
# Full clip manifest (54 clips)
# ---------------------------------------------------------------------------

def build_manifest() -> List[ClipSpec]:
    clips: List[ClipSpec] = []

    def add_st_short(name: str, fn: Callable[[np.random.Generator], np.ndarray]) -> None:
        clips.append(ClipSpec(name, "conquest", 2, 0, 1, 0, -1.5, 6.5, fn))

    def add_st_macro(name: str, fn: Callable[[np.random.Generator], np.ndarray]) -> None:
        clips.append(ClipSpec(name, "conquest", 2, 1, 1, 0, -1.5, 6.5, fn))

    def add_mo_fast(name: str, fn: Callable[[np.random.Generator], np.ndarray]) -> None:
        clips.append(ClipSpec(name, "conquest", 1, 0, 1, 0, -1.5, 6.5, fn))

    def add_mo_heavy(name: str, fn: Callable[[np.random.Generator], np.ndarray]) -> None:
        clips.append(ClipSpec(name, "conquest", 1, 1, 1, 0, -1.5, 6.5, fn))

    # A1. Stereo short UI / Orders (14)
    add_st_short("cq_ui_select_unit", synth_ui_select_unit)
    add_st_short("cq_ui_select_building", synth_ui_select_building)
    add_st_short("cq_ui_build_cancel", synth_ui_build_cancel)
    add_st_short("cq_ui_ping", synth_ui_ping)
    add_st_short("cq_order_move", synth_order_move)
    add_st_short("cq_order_attack", synth_order_attack)
    add_st_short("cq_order_gather", synth_order_gather)
    add_st_short("cq_order_build", synth_order_build)
    add_st_short("cq_order_repair", synth_order_repair)
    add_st_short("cq_order_hold", synth_order_hold)
    add_st_short("cq_order_stop", synth_order_stop)
    add_st_short("cq_order_patrol", synth_order_patrol)
    add_st_short("cq_order_rally", synth_order_rally)
    add_st_short("cq_order_ability", synth_order_ability)

    # A2. Stereo Macro / Alerts / Outcomes (20)
    add_st_macro("cq_build_placed", synth_build_placed)
    add_st_macro("cq_research_complete", synth_research_complete)
    add_st_macro("cq_structure_upgraded", synth_structure_upgraded)
    add_st_macro("cq_hero_revived", synth_hero_revived)
    add_st_macro("cq_hero_level_up", synth_hero_level_up)
    add_st_macro("cq_resource_deposit", synth_resource_deposit)
    add_st_macro("cq_alert_wave_horn", synth_alert_wave_horn)
    add_st_macro("cq_alert_under_attack", synth_alert_under_attack)
    add_st_macro("cq_alert_low_hp", synth_alert_low_hp)
    add_st_macro("cq_alert_hero_fell", synth_alert_hero_fell)
    add_st_macro("cq_alert_hazard", synth_alert_hazard)
    add_st_macro("cq_relay_captured_ally", synth_relay_captured_ally)
    add_st_macro("cq_relay_captured_enemy", synth_relay_captured_enemy)
    add_st_macro("cq_relay_neutralized", synth_relay_neutralized)
    add_st_macro("cq_orbital_telegraph", synth_orbital_telegraph)
    add_st_macro("cq_general_spawn", synth_general_spawn)
    add_st_macro("cq_general_ability", synth_general_ability)
    add_st_macro("cq_outcome_victory", synth_outcome_victory)
    add_st_macro("cq_outcome_defeat", synth_outcome_defeat)
    add_st_macro("cq_outcome_draw", synth_outcome_draw)

    # B1. Mono rapid-fire combat (12)
    add_mo_fast("cq_wpn_rifle_01", synth_wpn_rifle_01)
    add_mo_fast("cq_wpn_rifle_02", synth_wpn_rifle_02)
    add_mo_fast("cq_wpn_laser_01", synth_wpn_laser_01)
    add_mo_fast("cq_wpn_laser_02", synth_wpn_laser_02)
    add_mo_fast("cq_wpn_cannon_01", synth_wpn_cannon_01)
    add_mo_fast("cq_wpn_cannon_02", synth_wpn_cannon_02)
    add_mo_fast("cq_wpn_turret_aa", synth_wpn_turret_aa)
    add_mo_fast("cq_wpn_air_plasma", synth_wpn_air_plasma)
    add_mo_fast("cq_wpn_melee_swing", synth_wpn_melee_swing)
    add_mo_fast("cq_hit_light_01", synth_hit_light_01)
    add_mo_fast("cq_hit_heavy_01", synth_hit_heavy_01)
    add_mo_fast("cq_hit_shield", synth_hit_shield)

    # B2. Mono heavy impacts & deaths (7)
    add_mo_heavy("cq_shield_break", synth_shield_break)
    add_mo_heavy("cq_orbital_impact", synth_orbital_impact)
    add_mo_heavy("cq_explosion_building", synth_explosion_building)
    add_mo_heavy("cq_explosion_air", synth_explosion_air)
    add_mo_heavy("cq_death_infantry_01", synth_death_infantry_01)
    add_mo_heavy("cq_death_mech_01", synth_death_mech_01)
    add_mo_heavy("cq_death_general", synth_death_general)

    # C. Missing Glacial Ambience Loop (1)
    clips.append(
        ClipSpec(
            name="amb_glacial_loop",
            rel_dir="ambience",
            channels=2,
            load_type=2,
            preload=0,
            load_bg=1,
            target_peak_dbfs=-4.5,  # Matches existing ambience loops (~-5 dBFS peak / -17 dBFS RMS)
            vorbis_q=6.0,
            synth_fn=synth_amb_glacial_loop,
            is_loop=True,
        )
    )

    return clips


# ---------------------------------------------------------------------------
# Encoding & verification
# ---------------------------------------------------------------------------

def write_pcm24_wav(path: Path, samples: np.ndarray, sr: int) -> None:
    arr = samples if samples.ndim == 2 else samples[:, None]
    clipped = np.clip(arr, -0.999999, 0.999999)
    int_vals = np.round(clipped * 8388607.0).astype(np.int32)
    interleaved = int_vals.reshape(-1)
    raw = np.empty((interleaved.size, 3), dtype=np.uint8)
    raw[:, 0] = interleaved & 0xFF
    raw[:, 1] = (interleaved >> 8) & 0xFF
    raw[:, 2] = (interleaved >> 16) & 0xFF
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(arr.shape[1])
        wf.setsampwidth(3)
        wf.setframerate(sr)
        wf.writeframes(raw.tobytes())


def decode_ogg_stats(ogg_path: Path, channels: int) -> Tuple[float, float, float]:
    raw = subprocess.check_output(["ffmpeg", "-v", "error", "-i", str(ogg_path), "-f", "f32le", "-"])
    x = np.frombuffer(raw, dtype=np.float32)
    if channels == 2 and x.size % 2 == 0:
        x2 = x.reshape(-1, 2)
        seam = float(np.max(np.abs(x2[0] - x2[-1])))
    else:
        seam = float(abs(x[0] - x[-1])) if x.size > 0 else 0.0
    peak = float(np.max(np.abs(x))) if x.size > 0 else 0.0
    rms = float(np.sqrt(np.mean(x * x))) if x.size > 0 else 0.0
    peak_db = 20.0 * math.log10(max(peak, 1e-9))
    rms_db = 20.0 * math.log10(max(rms, 1e-9))
    return peak_db, rms_db, seam


def ffprobe_stream(ogg_path: Path) -> Dict[str, str]:
    out = subprocess.check_output(
        [
            "ffprobe",
            "-v",
            "error",
            "-show_entries",
            "stream=codec_name,sample_rate,channels,duration",
            "-of",
            "json",
            str(ogg_path),
        ],
        text=True,
    )
    data = json.loads(out)
    return data["streams"][0]


def encode_and_verify_clip(spec: ClipSpec, out_ogg: Path, tmp_dir: Path) -> Tuple[float, float, float, float, int]:
    rng = np.random.default_rng(seed_from_name(spec.name))
    pcm = spec.synth_fn(rng)
    pcm = ensure_stereo(pcm) if spec.channels == 2 else to_mono(pcm)
    if spec.is_loop:
        pcm = normalize_peak(pcm, spec.target_peak_dbfs, remove_dc=True)
        # Close any sub-1e-3 rounding gap smoothly without shifting loop phase
        diff = pcm[-1] - pcm[0]
        ramp = np.linspace(0.0, 1.0, pcm.shape[0])[:, None]
        pcm = pcm - ramp * diff
    else:
        pcm = normalize_peak(pcm, spec.target_peak_dbfs, remove_dc=True)

    wav_path = tmp_dir / f"{spec.name}.wav"
    gain_trim_db = 0.0
    for attempt in range(4):
        scaled = pcm * (10.0 ** (gain_trim_db / 20.0))
        write_pcm24_wav(wav_path, scaled, SR)
        subprocess.check_call(
            [
                "ffmpeg",
                "-y",
                "-v",
                "error",
                "-i",
                str(wav_path),
                "-c:a",
                "libvorbis",
                "-ar",
                str(SR),
                "-ac",
                str(spec.channels),
                "-q:a",
                str(spec.vorbis_q),
                str(out_ogg),
            ]
        )
        peak_db, rms_db, seam = decode_ogg_stats(out_ogg, spec.channels)
        # Prevent any lossy Vorbis inter-sample overshoot clipping
        if peak_db <= -0.35:
            break
        gain_trim_db -= (peak_db + 1.0)

    info = ffprobe_stream(out_ogg)
    codec = info.get("codec_name")
    sr_actual = int(info.get("sample_rate", 0))
    ch_actual = int(info.get("channels", 0))
    dur_actual = float(info.get("duration", 0.0))
    if codec != "vorbis" or sr_actual != SR or ch_actual != spec.channels:
        raise RuntimeError(
            f"Stream mismatch for {spec.name}: codec={codec}, sr={sr_actual}, ch={ch_actual}"
        )
    if peak_db >= 0.0:
        raise RuntimeError(f"Clipping detected in {spec.name}: peak={peak_db:.2f} dBFS")
    size_bytes = out_ogg.stat().st_size
    return dur_actual, peak_db, rms_db, seam, size_bytes


def main() -> int:
    CONQUEST_DIR.mkdir(parents=True, exist_ok=True)
    AMBIENCE_DIR.mkdir(parents=True, exist_ok=True)

    manifest = build_manifest()
    owned_metas: Set[Path] = {CONQUEST_META}
    for spec in manifest:
        out_dir = CONQUEST_DIR if spec.rel_dir == "conquest" else AMBIENCE_DIR
        owned_metas.add(out_dir / f"{spec.name}.ogg.meta")

    existing_guids = collect_existing_guids(owned_metas)
    used_guids: Set[str] = set(existing_guids.keys())

    # Write conquest folder meta
    folder_guid = make_unique_guid("Audio/SFX/conquest", used_guids)
    write_folder_meta(CONQUEST_META, folder_guid)

    total_bytes = 0
    errors = 0
    print(f"Generating {len(manifest)} Conquest audio clips (SR={SR}, libvorbis)...")
    with tempfile.TemporaryDirectory(prefix="cq_sfx_") as tmp:
        tmp_dir = Path(tmp)
        for spec in manifest:
            out_dir = CONQUEST_DIR if spec.rel_dir == "conquest" else AMBIENCE_DIR
            out_ogg = out_dir / f"{spec.name}.ogg"
            out_meta = out_dir / f"{spec.name}.ogg.meta"
            try:
                dur, peak_db, rms_db, seam, sz = encode_and_verify_clip(spec, out_ogg, tmp_dir)
                guid = make_unique_guid(f"Audio/SFX/{spec.rel_dir}/{spec.name}.ogg", used_guids)
                write_audio_meta(out_meta, guid, spec)
                total_bytes += sz
                extra = f" seam={seam:.5f}" if spec.is_loop else ""
                print(
                    f"  OK {spec.rel_dir}/{spec.name}.ogg  {spec.channels}ch  lt={spec.load_type}  "
                    f"dur={dur:5.2f}s  peak={peak_db:6.2f}dB  rms={rms_db:6.2f}dB  {sz/1024:6.1f}KB{extra}"
                )
            except Exception as exc:
                errors += 1
                print(f"  ERROR {spec.name}: {exc}", file=sys.stderr)

    print(f"Done: {len(manifest)} clips, total={total_bytes/1024/1024:.2f} MB ({total_bytes} bytes), errors={errors}")
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
