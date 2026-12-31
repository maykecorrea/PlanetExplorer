#!/usr/bin/env python3
"""
Procedural 48 kHz stereo Vorbis SFX generator for Planet Discover's Mounts pack.

Outputs:
  - Game/Assets/Resources/Audio/SFX/Mounts.meta
  - 16 stereo 48 kHz Vorbis .ogg + .ogg.meta files in
    Game/Assets/Resources/Audio/SFX/Mounts/

Audio pipeline:
  - Internal float64/float32 synthesis at 48,000 Hz
  - Lush stereo convolution reverbs (custom seeded velvet IRs)
  - True stereo quadrature chorus & time-varying SVF/bandpass sweeps
  - Gentle low-mid warmth, anti-harsh upper-mid dip, soft-knee tape saturation
  - Peak normalized to -1.5 dBFS (with loop-safe circular filtering/reverb on
    mount_hover_mystic.ogg for an exact 3.000 s zero-click seamless loop)
  - Encoded via ffmpeg: -c:a libvorbis -ar 48000 -ac 2 -q:a 6
  - Unity AudioImporter .meta files (LF, UTF-8 no BOM) matching
    mystic_general/gen_ui_equip_seal.ogg.meta with unique deterministic
    lowercase 32-hex GUIDs verified against ALL Game/Assets/**/*.meta files.
"""

from __future__ import annotations

import hashlib
import json
import math
import re
import subprocess
import sys
import tempfile
import uuid
import wave
from dataclasses import dataclass
from pathlib import Path
from typing import Callable

import numpy as np
from scipy import signal

SR = 48000
TWO_PI = 2.0 * math.pi
PEAK_TARGET_DB = -1.5
PEAK_TARGET_LIN = 10.0 ** (PEAK_TARGET_DB / 20.0)
UUID_NS = uuid.UUID("a71e5c42-90f8-4b3e-8d12-2026aa041007")

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
OUT_DIR = ASSETS_ROOT / "Resources" / "Audio" / "SFX" / "Mounts"


@dataclass(frozen=True)
class ClipSpec:
    filename: str
    duration_sec: float
    load_type: int  # 0 = DecompressOnLoad (<0.5s), 1 = CompressedInMemory
    is_loop: bool
    synth_fn: Callable[[np.random.Generator], np.ndarray]
    description: str


# ==============================================================================
# Core DSP Utilities
# ==============================================================================

def ensure_stereo(x: np.ndarray) -> np.ndarray:
    a = np.asarray(x, dtype=np.float32)
    if a.ndim == 1:
        return np.stack([a, a], axis=1)
    if a.shape[1] == 1:
        return np.repeat(a, 2, axis=1)
    return a[:, :2]


def to_mono(x: np.ndarray) -> np.ndarray:
    a = np.asarray(x, dtype=np.float32)
    if a.ndim == 1:
        return a
    return 0.5 * (a[:, 0] + a[:, 1])


def pan_mono(m: np.ndarray, pan: float | np.ndarray) -> np.ndarray:
    p = np.clip(pan, -1.0, 1.0)
    angle = (p + 1.0) * (math.pi * 0.25)
    return np.stack([m * np.cos(angle), m * np.sin(angle)], axis=1).astype(np.float32)


def mix_at(dst: np.ndarray, src: np.ndarray, offset_sec: float = 0.0, gain: float = 1.0) -> np.ndarray:
    s = ensure_stereo(src)
    off = int(round(offset_sec * SR))
    if off >= len(dst) or off + len(s) <= 0:
        return dst
    d0 = max(0, off)
    s0 = max(0, -off)
    count = min(len(dst) - d0, len(s) - s0)
    if count > 0:
        dst[d0:d0 + count] += s[s0:s0 + count] * float(gain)
    return dst


def fit_length(x: np.ndarray, n_target: int) -> np.ndarray:
    st = ensure_stereo(x)
    if len(st) == n_target:
        return st
    if len(st) > n_target:
        return st[:n_target].copy()
    out = np.zeros((n_target, 2), dtype=np.float32)
    out[:len(st)] = st
    return out


def butter_lp(x: np.ndarray, cutoff_hz: float, order: int = 2) -> np.ndarray:
    fc = max(40.0, min(SR * 0.46, float(cutoff_hz)))
    sos = signal.butter(order, fc / (SR * 0.5), btype="low", output="sos")
    st = ensure_stereo(x)
    return np.stack([signal.sosfilt(sos, st[:, 0]), signal.sosfilt(sos, st[:, 1])], axis=1).astype(np.float32)


def butter_hp(x: np.ndarray, cutoff_hz: float, order: int = 2) -> np.ndarray:
    fc = max(18.0, min(SR * 0.35, float(cutoff_hz)))
    sos = signal.butter(order, fc / (SR * 0.5), btype="high", output="sos")
    st = ensure_stereo(x)
    return np.stack([signal.sosfilt(sos, st[:, 0]), signal.sosfilt(sos, st[:, 1])], axis=1).astype(np.float32)


def butter_bp(x: np.ndarray, low_hz: float, high_hz: float, order: int = 2) -> np.ndarray:
    lo = max(22.0, min(SR * 0.42, float(low_hz)))
    hi = max(lo + 30.0, min(SR * 0.46, float(high_hz)))
    sos = signal.butter(order, [lo / (SR * 0.5), hi / (SR * 0.5)], btype="band", output="sos")
    st = ensure_stereo(x)
    return np.stack([signal.sosfilt(sos, st[:, 0]), signal.sosfilt(sos, st[:, 1])], axis=1).astype(np.float32)


def peaking_eq(x: np.ndarray, freq_hz: float, q: float, gain_db: float) -> np.ndarray:
    if abs(gain_db) < 0.05:
        return ensure_stereo(x)
    a = 10.0 ** (gain_db / 40.0)
    w0 = TWO_PI * max(40.0, min(SR * 0.45, float(freq_hz))) / SR
    alpha = math.sin(w0) / (2.0 * max(0.25, float(q)))
    b0 = 1.0 + alpha * a
    b1 = -2.0 * math.cos(w0)
    b2 = 1.0 - alpha * a
    a0 = 1.0 + alpha / a
    a1 = -2.0 * math.cos(w0)
    a2 = 1.0 - alpha / a
    b = np.array([b0 / a0, b1 / a0, b2 / a0], dtype=np.float64)
    aa = np.array([1.0, a1 / a0, a2 / a0], dtype=np.float64)
    st = ensure_stereo(x)
    return np.stack([signal.lfilter(b, aa, st[:, 0]), signal.lfilter(b, aa, st[:, 1])], axis=1).astype(np.float32)


def spectral_noise(n: int, rng: np.random.Generator, slope: float = 0.55,
                   lo_hz: float = 20.0, hi_hz: float = 16000.0) -> np.ndarray:
    """Colored noise via FFT magnitude shaping (periodic & alias-free)."""
    w = rng.standard_normal(n).astype(np.float64)
    spec = np.fft.rfft(w)
    f = np.fft.rfftfreq(n, 1.0 / SR)
    mag = 1.0 / np.maximum(f, 20.0) ** slope
    mag *= 1.0 / (1.0 + (lo_hz / np.maximum(f, 1.0)) ** 3)
    mag *= 1.0 / (1.0 + (f / max(lo_hz + 50.0, hi_hz)) ** 3)
    mag[0] = 0.0
    out = np.fft.irfft(spec * mag, n=n)
    out /= max(1e-9, float(np.max(np.abs(out))))
    return out.astype(np.float32)


def stereo_colored_noise(n: int, rng: np.random.Generator, slope: float = 0.55,
                         lo_hz: float = 20.0, hi_hz: float = 16000.0, width: float = 0.85) -> np.ndarray:
    mid = spectral_noise(n, rng, slope=slope, lo_hz=lo_hz, hi_hz=hi_hz)
    side = spectral_noise(n, rng, slope=slope, lo_hz=lo_hz, hi_hz=hi_hz) * float(width)
    return np.stack([mid + side * 0.5, mid - side * 0.5], axis=1).astype(np.float32)


def svf_sweep_mono(x: np.ndarray, cutoff_hz: np.ndarray, q: float = 1.6, mode: str = "bp") -> np.ndarray:
    """Block-smoothed Chamberlin/ZDF-inspired resonant sweep without zipper artifacts."""
    sig = np.asarray(x, dtype=np.float64)
    n = len(sig)
    out = np.zeros(n, dtype=np.float64)
    block = 64
    low = 0.0
    band = 0.0
    damp = 1.0 / max(0.55, float(q))
    for i0 in range(0, n, block):
        i1 = min(n, i0 + block)
        fc = float(np.clip(cutoff_hz[i0], 35.0, SR * 0.24))
        f = 2.0 * math.sin(math.pi * fc / SR)
        for i in range(i0, i1):
            # 2x oversampled step for stability up to high cutoff & Q
            inp = sig[i]
            low += f * 0.5 * band
            high = inp - low - damp * band
            band += f * 0.5 * high
            low += f * 0.5 * band
            high = inp - low - damp * band
            band += f * 0.5 * high
            if mode == "lp":
                out[i] = low
            elif mode == "hp":
                out[i] = high
            else:
                out[i] = band
    return out.astype(np.float32)


def svf_sweep_stereo(x: np.ndarray, cutoff_hz: np.ndarray, q: float = 1.6, mode: str = "bp") -> np.ndarray:
    st = ensure_stereo(x)
    l = svf_sweep_mono(st[:, 0], cutoff_hz, q=q, mode=mode)
    r = svf_sweep_mono(st[:, 1], cutoff_hz, q=q, mode=mode)
    return np.stack([l, r], axis=1).astype(np.float32)


def smooth_ar_env(n: int, attack_sec: float, release_sec: float) -> np.ndarray:
    dur = max(1e-4, n / SR)
    na = max(1, min(n // 2, int(round(min(dur * 0.7, attack_sec) * SR))))
    nr = max(1, min(n // 2, int(round(min(dur * 0.8, release_sec) * SR))))
    env = np.ones(n, dtype=np.float32)
    env[:na] = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, na, dtype=np.float32))
    env[-nr:] *= 0.5 + 0.5 * np.cos(np.linspace(0.0, math.pi, nr, dtype=np.float32))
    return env


def apply_fade(x: np.ndarray, fade_in_sec: float = 0.008, fade_out_sec: float = 0.035) -> np.ndarray:
    st = ensure_stereo(x).copy()
    n = len(st)
    ni = min(n // 2, max(1, int(round(fade_in_sec * SR))))
    no = min(n // 2, max(1, int(round(fade_out_sec * SR))))
    st[:ni] *= (0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, ni, dtype=np.float32)))[:, None]
    st[-no:] *= (0.5 + 0.5 * np.cos(np.linspace(0.0, math.pi, no, dtype=np.float32)))[:, None]
    return st


def exp_curve(start: float, end: float, n: int, power: float = 1.0) -> np.ndarray:
    u = np.linspace(0.0, 1.0, n, dtype=np.float64) ** power
    return start * ((end / max(1e-6, start)) ** u)


def piecewise_curve(n: int, points: list[tuple[float, float]]) -> np.ndarray:
    """Smooth cosine-interpolated curve over normalized time [0, 1]."""
    u = np.linspace(0.0, 1.0, n, dtype=np.float64)
    out = np.full(n, points[-1][1], dtype=np.float64)
    for (t0, v0), (t1, v1) in zip(points[:-1], points[1:]):
        mask = (u >= t0) & (u <= t1)
        if not np.any(mask):
            continue
        loc = (u[mask] - t0) / max(1e-9, t1 - t0)
        s = 0.5 - 0.5 * np.cos(math.pi * loc)
        out[mask] = v0 + (v1 - v0) * s
    return out


def soft_harmonic_osc(freq_hz: np.ndarray, harmonics: list[tuple[float, float]],
                      phase_offset: float = 0.0) -> np.ndarray:
    phase = np.cumsum(TWO_PI * np.asarray(freq_hz, dtype=np.float64) / SR) + phase_offset
    out = np.zeros(len(phase), dtype=np.float64)
    for ratio, amp in harmonics:
        f_inst = np.max(freq_hz) * ratio
        if f_inst < SR * 0.43:
            out += amp * np.sin(phase * ratio + ratio * 0.21)
    return out.astype(np.float32)


def stereo_chorus(x: np.ndarray, rate_hz: float = 0.65, depth_ms: float = 4.8,
                  base_ms: float = 11.0, wet: float = 0.36) -> np.ndarray:
    """Lush quadrature-LFO stereo chorus with fractional linear interpolation."""
    st = ensure_stereo(x)
    n = len(st)
    idx = np.arange(n, dtype=np.float64)
    t = idx / SR
    d_l = (base_ms + depth_ms * np.sin(TWO_PI * rate_hz * t)) * 0.001 * SR
    d_r = (base_ms + depth_ms * np.sin(TWO_PI * rate_hz * t + math.pi * 0.5)) * 0.001 * SR
    pos_l = np.clip(idx - d_l, 0.0, n - 1.0)
    pos_r = np.clip(idx - d_r, 0.0, n - 1.0)
    wl = np.interp(pos_l, idx, st[:, 0])
    wr = np.interp(pos_r, idx, st[:, 1])
    out = st * (1.0 - wet * 0.35) + np.stack([wl, wr], axis=1).astype(np.float32) * wet
    return out.astype(np.float32)


def stereo_chorus_periodic(x: np.ndarray, cycles: int = 2, depth_ms: float = 4.5,
                           base_ms: float = 12.0, wet: float = 0.38) -> np.ndarray:
    """Circular wrap-safe stereo chorus for seamless loops."""
    st = ensure_stereo(x)
    n = len(st)
    idx = np.arange(n, dtype=np.float64)
    phase = TWO_PI * cycles * idx / n
    d_l = (base_ms + depth_ms * np.sin(phase)) * 0.001 * SR
    d_r = (base_ms + depth_ms * np.cos(phase)) * 0.001 * SR
    p_l = (idx - d_l) % n
    p_r = (idx - d_r) % n
    i0l = np.floor(p_l).astype(np.int64)
    fl = p_l - i0l
    i1l = (i0l + 1) % n
    i0r = np.floor(p_r).astype(np.int64)
    fr = p_r - i0r
    i1r = (i0r + 1) % n
    wl = st[i0l, 0] * (1.0 - fl) + st[i1l, 0] * fl
    wr = st[i0r, 1] * (1.0 - fr) + st[i1r, 1] * fr
    return (st * (1.0 - wet * 0.35) + np.stack([wl, wr], axis=1) * wet).astype(np.float32)


def pitch_shift_resample(x: np.ndarray, semitones: float) -> np.ndarray:
    if abs(semitones) < 1e-3:
        return ensure_stereo(x).copy()
    ratio = 2.0 ** (semitones / 12.0)
    st = ensure_stereo(x)
    n_out = max(16, int(round(len(st) / ratio)))
    idx = np.linspace(0.0, len(st) - 1.0, n_out, dtype=np.float64)
    x_grid = np.arange(len(st))
    return np.stack([np.interp(idx, x_grid, st[:, 0]), np.interp(idx, x_grid, st[:, 1])], axis=1).astype(np.float32)


# ==============================================================================
# Custom Stereo Convolution Reverbs
# ==============================================================================

REVERB_PROFILES: dict[str, tuple[float, float, float, float, float]] = {
    # (rt60_sec, lp_hz, predelay_ms, early_ref_strength, shimmer)
    "sapphire_hall":    (1.65, 5800.0, 18.0, 0.42, 0.28),
    "open_sky":         (1.35, 6200.0, 22.0, 0.30, 0.14),
    "warm_chamber":     (0.90, 4600.0, 12.0, 0.48, 0.10),
    "dragon_cathedral": (2.20, 4200.0, 26.0, 0.50, 0.22),
    "astral_astrolabe": (2.45, 6800.0, 20.0, 0.38, 0.42),
    "hangar_sleek":     (0.75, 5000.0, 11.0, 0.55, 0.04),
    "solar_canyon":     (1.55, 5200.0, 24.0, 0.40, 0.20),
    "astral_step":      (0.55, 4800.0, 9.0, 0.36, 0.20),
}
_IR_CACHE: dict[str, np.ndarray] = {}


def get_ir(profile: str) -> np.ndarray:
    if profile in _IR_CACHE:
        return _IR_CACHE[profile]
    rt60, lp_hz, pre_ms, er_gain, shimmer = REVERB_PROFILES[profile]
    seed = int(hashlib.sha256(f"mount-ir:{profile}".encode()).hexdigest()[:8], 16)
    rng = np.random.default_rng(seed)
    n = int(SR * min(2.6, rt60 * 0.95))
    t = np.arange(n, dtype=np.float32) / SR
    decay = np.exp(-6.907755 * t / max(0.25, rt60))
    # Shared subtle center core + stereo diffuse tail for natural mono compatibility
    mid = rng.standard_normal(n).astype(np.float32) * decay * 0.65
    ir_l = mid + rng.standard_normal(n).astype(np.float32) * decay * 0.76
    ir_r = mid + rng.standard_normal(n).astype(np.float32) * decay * 0.76
    atk_n = max(8, int(0.016 * SR))
    atk = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, atk_n, dtype=np.float32))
    ir_l[:atk_n] *= atk
    ir_r[:atk_n] *= atk
    for i in range(8):
        d = int((i * (13.0 + rng.uniform(0.0, 8.0))) * 0.001 * SR)
        if d < n:
            g = er_gain * (0.72 ** i) * 2.1
            sign = float(rng.choice([-1.0, 1.0]))
            ir_l[d] += g * sign
            d2 = min(n - 1, d + int(rng.uniform(2.5, 11.0) * 0.001 * SR))
            ir_r[d2] += g * sign
    if shimmer > 0.05:
        sh_f = 587.33 if "sapphire" in profile or "astral" in profile else 440.0
        sh = (np.sin(TWO_PI * sh_f * t) * 0.032 + np.sin(TWO_PI * sh_f * 1.5 * t + 0.5) * 0.018)
        sh *= np.exp(-4.8 * t / max(0.35, rt60)) * shimmer
        ir_l += sh
        ir_r += sh * np.cos(0.35 + t * 0.7)
    ir = np.stack([ir_l, ir_r], axis=1)
    ir = butter_lp(ir, lp_hz, order=2)
    pre_n = max(1, int(pre_ms * 0.001 * SR))
    ir = np.vstack([np.zeros((pre_n, 2), dtype=np.float32), ir])
    l2 = float(np.sqrt(0.5 * (np.sum(ir[:, 0] ** 2) + np.sum(ir[:, 1] ** 2)) + 1e-12))
    ir = ir / max(1e-6, l2)
    _IR_CACHE[profile] = ir.astype(np.float32)
    return _IR_CACHE[profile]


def apply_reverb(x: np.ndarray, profile: str, wet: float = 0.30, keep_len: int | None = None) -> np.ndarray:
    st = ensure_stereo(x)
    target_n = keep_len if keep_len is not None else len(st)
    ir = get_ir(profile)
    padded = fit_length(st, target_n)
    wl = signal.fftconvolve(padded[:, 0], ir[:, 0], mode="full")[:target_n]
    wr = signal.fftconvolve(padded[:, 1], ir[:, 1], mode="full")[:target_n]
    wet_st = np.stack([wl, wr], axis=1).astype(np.float32)
    dry_rms = float(np.sqrt(np.mean(padded ** 2) + 1e-12))
    wet_rms = float(np.sqrt(np.mean(wet_st ** 2) + 1e-12))
    if wet_rms > 1e-6 and dry_rms > 1e-6:
        wet_st *= min(4.0, (dry_rms * float(wet)) / wet_rms)
    out = padded * (1.0 - float(wet) * 0.25) + wet_st
    return out.astype(np.float32)


def apply_circular_reverb(x: np.ndarray, profile: str, wet: float = 0.28) -> np.ndarray:
    """Periodic FFT convolution for mathematically seamless looping tails."""
    st = ensure_stereo(x)
    n = len(st)
    ir = fit_length(get_ir(profile), n)
    wl = np.fft.irfft(np.fft.rfft(st[:, 0]) * np.fft.rfft(ir[:, 0]), n=n)
    wr = np.fft.irfft(np.fft.rfft(st[:, 1]) * np.fft.rfft(ir[:, 1]), n=n)
    wet_st = np.stack([wl, wr], axis=1).astype(np.float32)
    dry_rms = float(np.sqrt(np.mean(st ** 2) + 1e-12))
    wet_rms = float(np.sqrt(np.mean(wet_st ** 2) + 1e-12))
    if wet_rms > 1e-6 and dry_rms > 1e-6:
        wet_st *= min(4.0, (dry_rms * float(wet)) / wet_rms)
    return (st * (1.0 - float(wet) * 0.22) + wet_st).astype(np.float32)


# ==============================================================================
# Reusable Instrument Primitives
# ==============================================================================

def synth_modal_bell(dur_sec: float, base_hz: float, ratios: list[tuple[float, float, float]],
                     pan: float = 0.0, attack_sec: float = 0.004) -> np.ndarray:
    n = max(64, int(round(dur_sec * SR)))
    t = np.arange(n, dtype=np.float64) / SR
    m = np.zeros(n, dtype=np.float64)
    for ratio, amp, dec in ratios:
        freq = base_hz * ratio
        if freq < SR * 0.42:
            m += amp * np.sin(TWO_PI * freq * t + ratio * 0.63) * np.exp(-t / max(0.015, dec))
    m *= smooth_ar_env(n, attack_sec, min(dur_sec * 0.35, 0.12))
    m = m.astype(np.float32)
    m /= max(1e-6, float(np.max(np.abs(m))))
    return pan_mono(m, pan)


def synth_formant_vocal(
    dur_sec: float,
    f0_curve: np.ndarray,
    formants: list[tuple[np.ndarray | float, float, float]],  # (freq_hz_or_arr, bw_hz, gain)
    rng: np.random.Generator,
    breath: float = 0.20,
    sub_gain: float = 0.18,
    harmonic_rolloff: float = 1.32,
    max_harmonics: int = 16,
    rough_hz: float = 0.0,
    rough_depth: float = 0.0,
    attack_sec: float = 0.045,
    release_sec: float = 0.16,
) -> np.ndarray:
    n = len(f0_curve)
    t = np.arange(n, dtype=np.float64) / SR
    f0 = np.clip(f0_curve.astype(np.float64), 32.0, 3200.0)
    phase = np.cumsum(TWO_PI * f0 / SR)
    exc = np.zeros(n, dtype=np.float64)
    f_min = max(32.0, float(np.min(f0)))
    n_harm = min(max_harmonics, max(3, int(6200.0 / f_min)))
    for k in range(1, n_harm + 1):
        amp = 1.0 / (k ** harmonic_rolloff)
        exc += amp * np.sin(phase * k + 0.19 * k)
    exc /= max(1e-9, float(np.max(np.abs(exc))))
    if rough_hz > 0.1 and rough_depth > 0.01:
        am = 1.0 - rough_depth * (0.5 + 0.5 * np.sin(TWO_PI * rough_hz * t + 0.4 * np.sin(TWO_PI * 7.3 * t)))
        exc *= am
    br = spectral_noise(n, rng, slope=0.58, lo_hz=180.0, hi_hz=6800.0).astype(np.float64) * breath
    src = exc * (1.0 - breath * 0.30) + br

    out = np.zeros(n, dtype=np.float64)
    for fc_spec, bw_hz, gain in formants:
        if np.ndim(fc_spec) == 0:
            fc = max(65.0, min(SR * 0.38, float(fc_spec)))
            r = math.exp(-math.pi * max(25.0, float(bw_hz)) / SR)
            a1 = -2.0 * r * math.cos(TWO_PI * fc / SR)
            a2 = r * r
            b0 = (1.0 - r) * gain
            out += signal.lfilter([b0], [1.0, a1, a2], src)
        else:
            q_val = float(np.clip(float(np.mean(fc_spec)) / max(40.0, bw_hz), 1.4, 8.5))
            out += svf_sweep_mono(src, np.asarray(fc_spec, dtype=np.float64), q=q_val, mode="bp") * gain * 0.55

    if sub_gain > 0.01:
        out += np.sin(phase * 0.5) * sub_gain * 0.52

    env = smooth_ar_env(n, attack_sec, release_sec)
    out *= env
    out /= max(1e-9, float(np.max(np.abs(out))))
    # Subtle natural stereo Haas spread
    d = int(0.0055 * SR)
    r_ch = np.roll(out, d)
    r_ch[:d] = 0.0
    st = np.stack([out * 0.96 + r_ch * 0.08, out * 0.68 + r_ch * 0.36], axis=1).astype(np.float32)
    return st


def synth_shimmer_cloud(src: np.ndarray, dur_sec: float, rng: np.random.Generator,
                        density: int = 16, intervals: tuple[float, ...] = (0.0, 7.0, 12.0)) -> np.ndarray:
    st = ensure_stereo(src)
    n_out = int(round(dur_sec * SR))
    out = np.zeros((n_out, 2), dtype=np.float32)
    if len(st) < 256:
        return out
    for _ in range(density):
        g_dur = float(rng.uniform(0.11, 0.28))
        semi = float(rng.choice(intervals))
        shifted = pitch_shift_resample(st, semi)
        gn = min(len(shifted), int(g_dur * SR))
        if gn < 64:
            continue
        start = int(rng.integers(0, max(1, len(shifted) - gn)))
        grain = to_mono(shifted[start:start + gn]) * np.hanning(gn).astype(np.float32)
        pan = float(rng.uniform(-0.82, 0.82))
        off = float(rng.uniform(0.0, max(0.01, dur_sec - g_dur * 0.55)))
        mix_at(out, pan_mono(grain, pan), off, gain=float(rng.uniform(0.20, 0.44)))
    peak = float(np.max(np.abs(out)))
    if peak > 1e-6:
        out /= peak
    return butter_lp(out, 7600.0, order=2)


# ==============================================================================
# Mastering & Seamless Loop Polishing
# ==============================================================================

def master_clip(
    x: np.ndarray,
    *,
    target_peak_db: float = PEAK_TARGET_DB,
    hp_hz: float = 32.0,
    lp_hz: float = 10200.0,
    warmth_db: float = 1.1,
    presence_dip_hz: float = 3500.0,
    presence_dip_db: float = -1.6,
    tape_drive: float = 1.18,
    fade_in_sec: float = 0.008,
    fade_out_sec: float = 0.040,
    is_loop: bool = False,
) -> np.ndarray:
    st = np.nan_to_num(ensure_stereo(x).astype(np.float32), nan=0.0, posinf=0.0, neginf=0.0)
    if is_loop:
        # Periodic FFT EQ for loops so zero causal filter transient crosses the seam!
        n = len(st)
        f = np.fft.rfftfreq(n, 1.0 / SR)
        resp = np.ones_like(f, dtype=np.float64)
        # Smooth HPF + LPF + subtle low-mid warmth + anti-harsh dip
        resp *= 1.0 / np.sqrt(1.0 + (hp_hz / np.maximum(f, 1.0)) ** 4)
        resp *= 1.0 / np.sqrt(1.0 + (f / lp_hz) ** 4)
        resp *= 10.0 ** ((warmth_db * np.exp(-((np.log2(np.maximum(f, 20.0) / 220.0)) ** 2) / 1.4)) / 20.0)
        resp *= 10.0 ** ((presence_dip_db * np.exp(-((np.log2(np.maximum(f, 20.0) / presence_dip_hz)) ** 2) / 0.5)) / 20.0)
        resp[0] = 0.0
        l = np.fft.irfft(np.fft.rfft(st[:, 0]) * resp, n=n)
        r = np.fft.irfft(np.fft.rfft(st[:, 1]) * resp, n=n)
        st = np.stack([l, r], axis=1).astype(np.float32)
        st = (np.tanh(st * tape_drive) / math.tanh(tape_drive)).astype(np.float32)
    else:
        st = butter_hp(st, hp_hz, order=2)
        st = peaking_eq(st, 220.0, 0.85, warmth_db)
        st = peaking_eq(st, presence_dip_hz, 1.15, presence_dip_db)
        st = butter_lp(st, lp_hz, order=2)
        st = (np.tanh(st * tape_drive) / math.tanh(tape_drive)).astype(np.float32)
        st = apply_fade(st, fade_in_sec=fade_in_sec, fade_out_sec=fade_out_sec)

    # Remove residual DC offset (preserves periodicity on loops without introducing a ramp kink)
    st -= np.mean(st, axis=0, keepdims=True)

    # Normalize exact peak to -1.5 dBFS (leaving headroom for libvorbis inter-sample peaks)
    peak = float(np.max(np.abs(st)))
    if peak < 1e-6:
        raise RuntimeError("Synthesized clip is silent!")
    target_lin = 10.0 ** (target_peak_db / 20.0)
    st *= target_lin / peak
    return st.astype(np.float32)


def make_crossfade_loop(x: np.ndarray, target_len: int, crossfade_sec: float = 0.75) -> np.ndarray:
    """Wrap-crossfade an oversampled buffer into exactly target_len samples (equal-power)."""
    st = ensure_stereo(x)
    cf = min(target_len // 3, max(256, int(round(crossfade_sec * SR))))
    assert len(st) >= target_len + cf, "Oversampled loop buffer too short for crossfade"
    out = st[:target_len].copy()
    tail = st[target_len:target_len + cf]
    theta = np.linspace(0.0, math.pi * 0.5, cf, dtype=np.float32)
    fade_in = np.sin(theta)[:, None]
    fade_out = np.cos(theta)[:, None]
    out[:cf] = tail * fade_out + out[:cf] * fade_in
    return out


# ==============================================================================
# 16 Mount SFX Synthesizers
# ==============================================================================

# --- Core Lifecycle (6) ---

def synth_mount_summon(rng: np.random.Generator) -> np.ndarray:
    dur = 0.90
    n = int(round(dur * SR))
    t = np.arange(n, dtype=np.float64) / SR
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Materialization rift whoosh (reverse-like swell focusing into arrival)
    n_w = int(0.46 * SR)
    w_noi = stereo_colored_noise(n_w, rng, slope=0.52, lo_hz=120.0, hi_hz=9000.0, width=0.95)
    fc_w = piecewise_curve(n_w, [(0.0, 260.0), (0.36, 2600.0), (0.72, 1300.0), (1.0, 620.0)])
    w_swept = svf_sweep_stereo(w_noi, fc_w, q=1.55, mode="bp")
    w_env = piecewise_curve(n_w, [(0.0, 0.0), (0.30, 1.0), (0.48, 0.62), (1.0, 0.0)])
    mix_at(out, w_swept * w_env[:, None], 0.0, gain=0.62)

    # 2. Arrival cinematic sub + body thump
    n_th = int(0.36 * SR)
    t_th = np.arange(n_th, dtype=np.float64) / SR
    f_th = exp_curve(165.0, 44.0, n_th, power=0.62)
    ph_th = np.cumsum(TWO_PI * f_th / SR)
    thump = (np.sin(ph_th) * np.exp(-t_th / 0.13) + 0.34 * np.sin(ph_th * 2.0) * np.exp(-t_th / 0.055))
    thump *= smooth_ar_env(n_th, 0.004, 0.08)
    mix_at(out, pan_mono(thump.astype(np.float32), 0.0), 0.125, gain=0.88)

    # 3. Sapphire harmonic seal chord (D4-A4-E5-F#5 lush add9)
    seal_notes = [(293.66, -0.35, 0.32), (440.00, 0.25, 0.26), (659.25, -0.18, 0.22), (739.99, 0.42, 0.18)]
    chord_buf = np.zeros((n, 2), dtype=np.float32)
    for idx, (freq, pan, g) in enumerate(seal_notes):
        bell = synth_modal_bell(
            0.72, freq,
            [(1.0, 1.0, 0.42), (2.0, 0.28, 0.24), (3.005, 0.11, 0.14), (4.02, 0.04, 0.08)],
            pan=pan, attack_sec=0.014,
        )
        mix_at(chord_buf, bell, 0.13 + idx * 0.022, gain=g)
    # Soft warm pad bloom underneath chord
    n_p = int(0.68 * SR)
    pad = np.zeros(n_p, dtype=np.float64)
    t_p = np.arange(n_p, dtype=np.float64) / SR
    for f0 in (146.83, 220.0, 293.66):
        pad += np.sin(TWO_PI * f0 * t_p) * 0.33 + np.sin(TWO_PI * (f0 * 1.003) * t_p + 0.6) * 0.18
    pad *= smooth_ar_env(n_p, 0.09, 0.34)
    mix_at(chord_buf, pan_mono(pad.astype(np.float32), 0.0), 0.11, gain=0.22)
    chord_buf = stereo_chorus(chord_buf, rate_hz=0.75, depth_ms=4.2, wet=0.40)
    mix_at(out, chord_buf, 0.0, gain=0.82)

    # 4. Granular sapphire sparkle
    spark_src = synth_modal_bell(0.24, 1174.66, [(1.0, 1.0, 0.12), (1.5, 0.4, 0.09)], attack_sec=0.005)
    shimmer = synth_shimmer_cloud(spark_src, 0.66, rng, density=16, intervals=(0.0, 4.0, 7.0, 12.0))
    mix_at(out, shimmer, 0.15, gain=0.26)

    out = apply_reverb(out, "sapphire_hall", wet=0.34, keep_len=n)
    return master_clip(out, hp_hz=30.0, lp_hz=10400.0, warmth_db=1.4, fade_in_sec=0.006, fade_out_sec=0.055)


def synth_mount_dismiss(rng: np.random.Generator) -> np.ndarray:
    dur = 0.70
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Descending phase-collapse air sweep
    n_w = int(0.56 * SR)
    w_noi = stereo_colored_noise(n_w, rng, slope=0.56, lo_hz=90.0, hi_hz=8000.0, width=0.90)
    fc_w = exp_curve(2300.0, 190.0, n_w, power=0.92)
    w_sw = svf_sweep_stereo(w_noi, fc_w, q=1.6, mode="bp")
    w_env = piecewise_curve(n_w, [(0.0, 0.0), (0.14, 0.95), (0.65, 0.45), (1.0, 0.0)])
    mix_at(out, w_sw * w_env[:, None], 0.0, gain=0.60)

    # 2. Detuned descending harmonic dissolve
    n_d = int(0.46 * SR)
    f_l = exp_curve(587.33, 146.83, n_d, power=1.18)
    f_r = exp_curve(591.00, 147.90, n_d, power=1.18)
    osc_l = soft_harmonic_osc(f_l, [(1.0, 0.65), (1.5, 0.30), (2.0, 0.16), (3.0, 0.06)])
    osc_r = soft_harmonic_osc(f_r, [(1.0, 0.65), (1.5, 0.30), (2.0, 0.16), (3.0, 0.06)], phase_offset=0.9)
    diss = svf_sweep_stereo(np.stack([osc_l, osc_r], axis=1), exp_curve(3100.0, 260.0, n_d, power=1.0), q=0.9, mode="lp")
    diss *= smooth_ar_env(n_d, 0.015, 0.24)[:, None]
    mix_at(out, diss, 0.0, gain=0.52)

    # 3. Staggered closing chimes (F#5 -> D5 -> A4 -> D4)
    for idx, (freq, pan) in enumerate([(739.99, 0.35), (587.33, -0.28), (440.0, 0.18), (293.66, -0.10)]):
        b = synth_modal_bell(0.36, freq, [(1.0, 1.0, 0.16), (2.0, 0.22, 0.09)], pan=pan, attack_sec=0.006)
        mix_at(out, b, idx * 0.055, gain=0.22 * (0.9 ** idx))

    # 4. Soft sub exhale drop
    n_s = int(0.45 * SR)
    ph = np.cumsum(TWO_PI * exp_curve(105.0, 38.0, n_s, power=0.8) / SR)
    sub = np.sin(ph) * smooth_ar_env(n_s, 0.03, 0.28)
    mix_at(out, pan_mono(sub.astype(np.float32), 0.0), 0.05, gain=0.48)

    out = stereo_chorus(out, rate_hz=0.85, depth_ms=3.6, wet=0.30)
    out = apply_reverb(out, "sapphire_hall", wet=0.30, keep_len=n)
    return master_clip(out, hp_hz=32.0, lp_hz=8600.0, warmth_db=1.2, fade_in_sec=0.007, fade_out_sec=0.060)


def synth_mount_mode_to_air(rng: np.random.Generator) -> np.ndarray:
    dur = 1.20
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Ascending antigrav turbine riser (paired detuned harmonic oscillators)
    n_r = int(1.06 * SR)
    f_l = piecewise_curve(n_r, [(0.0, 72.0), (0.28, 138.0), (0.68, 232.0), (1.0, 212.0)])
    f_r = f_l * 1.006
    harms = [(1.0, 0.60), (1.5, 0.34), (2.0, 0.24), (3.0, 0.12), (4.0, 0.05)]
    tur_l = soft_harmonic_osc(f_l, harms)
    tur_r = soft_harmonic_osc(f_r, harms, phase_offset=0.7)
    tur = svf_sweep_stereo(np.stack([tur_l, tur_r], axis=1), exp_curve(360.0, 2800.0, n_r, power=0.78), q=1.0, mode="lp")
    tur *= piecewise_curve(n_r, [(0.0, 0.0), (0.16, 0.85), (0.52, 1.0), (1.0, 0.0)])[:, None]
    mix_at(out, stereo_chorus(tur, rate_hz=0.9, depth_ms=5.0, wet=0.42), 0.0, gain=0.58)

    # 2. Lift-off pressure punch at t=0.14s
    n_p = int(0.32 * SR)
    ph = np.cumsum(TWO_PI * exp_curve(155.0, 46.0, n_p, power=0.65) / SR)
    punch = np.sin(ph) * smooth_ar_env(n_p, 0.008, 0.20)
    mix_at(out, pan_mono(punch.astype(np.float32), 0.0), 0.14, gain=0.56)

    # 3. Wind bloom expanding stereo
    n_w = int(1.16 * SR)
    wn = stereo_colored_noise(n_w, rng, slope=0.60, lo_hz=80.0, hi_hz=9500.0, width=1.0)
    fc_w = piecewise_curve(n_w, [(0.0, 180.0), (0.34, 1850.0), (0.62, 3100.0), (1.0, 1150.0)])
    wind = svf_sweep_stereo(wn, fc_w, q=1.35, mode="bp")
    w_env = piecewise_curve(n_w, [(0.0, 0.0), (0.28, 0.90), (0.54, 1.0), (1.0, 0.0)])
    mix_at(out, wind * w_env[:, None], 0.02, gain=0.68)

    # 4. Luminous ascending sky chord bloom (A3-E4-B4-C#5-E5)
    pad_n = int(0.92 * SR)
    t_pad = np.arange(pad_n, dtype=np.float64) / SR
    pad_l = np.zeros(pad_n, dtype=np.float64)
    pad_r = np.zeros(pad_n, dtype=np.float64)
    for freq, pan in [(220.0, -0.3), (329.63, 0.25), (493.88, -0.4), (554.37, 0.38), (659.25, 0.0)]:
        ang = (pan + 1.0) * math.pi * 0.25
        sig = np.sin(TWO_PI * freq * t_pad) * 0.72 + np.sin(TWO_PI * (freq * 1.004) * t_pad + 0.5) * 0.28
        pad_l += sig * math.cos(ang) * 0.22
        pad_r += sig * math.sin(ang) * 0.22
    p_env = smooth_ar_env(pad_n, 0.24, 0.44)
    mix_at(out, np.stack([pad_l * p_env, pad_r * p_env], axis=1).astype(np.float32), 0.16, gain=0.45)

    # 5. Subtle soaring crystal accents
    for idx, (f_bell, pan) in enumerate([(880.0, -0.35), (1318.51, 0.35)]):
        mix_at(out, synth_modal_bell(0.55, f_bell, [(1.0, 1.0, 0.26), (2.0, 0.25, 0.14)], pan=pan, attack_sec=0.012),
               0.26 + idx * 0.11, gain=0.14)

    out = apply_reverb(out, "open_sky", wet=0.34, keep_len=n)
    return master_clip(out, hp_hz=28.0, lp_hz=10400.0, warmth_db=1.3, fade_in_sec=0.010, fade_out_sec=0.065)


def synth_mount_mode_to_ground(rng: np.random.Generator) -> np.ndarray:
    dur = 0.85
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Controlled descending antigrav purr
    n_d = int(0.58 * SR)
    f_l = exp_curve(240.0, 66.0, n_d, power=0.85)
    f_r = f_l * 1.005
    purr = np.stack([
        soft_harmonic_osc(f_l, [(1.0, 0.65), (1.5, 0.30), (2.0, 0.22), (3.0, 0.08)]),
        soft_harmonic_osc(f_r, [(1.0, 0.65), (1.5, 0.30), (2.0, 0.22), (3.0, 0.08)], phase_offset=0.8),
    ], axis=1)
    purr = svf_sweep_stereo(purr, exp_curve(2500.0, 340.0, n_d, power=0.9), q=0.95, mode="lp")
    purr *= piecewise_curve(n_d, [(0.0, 0.0), (0.14, 0.85), (0.68, 0.72), (1.0, 0.0)])[:, None]
    mix_at(out, purr, 0.0, gain=0.58)

    # 2. Air brake whoosh
    n_w = int(0.48 * SR)
    wn = stereo_colored_noise(n_w, rng, slope=0.62, lo_hz=90.0, hi_hz=6800.0, width=0.85)
    wind = svf_sweep_stereo(wn, exp_curve(2100.0, 260.0, n_w, power=0.85), q=1.35, mode="bp")
    wind *= piecewise_curve(n_w, [(0.0, 0.0), (0.16, 0.88), (0.72, 0.50), (1.0, 0.0)])[:, None]
    mix_at(out, wind, 0.0, gain=0.54)

    # 3. Soft touchdown hoof/magnetic settle (primary at 0.36s + micro settle tap at 0.47s)
    for t0, f_hi, g, grit_g in [(0.36, 122.0, 0.85, 0.28), (0.47, 102.0, 0.34, 0.14)]:
        nt = int(0.24 * SR)
        tt = np.arange(nt, dtype=np.float64) / SR
        ph = np.cumsum(TWO_PI * exp_curve(f_hi, 46.0, nt, power=0.65) / SR)
        th = (np.sin(ph) * np.exp(-tt / 0.075) + 0.25 * np.sin(ph * 2.1) * np.exp(-tt / 0.032))
        th *= smooth_ar_env(nt, 0.003, 0.06)
        mix_at(out, pan_mono(th.astype(np.float32), 0.0), t0, gain=g)
        ng = int(0.08 * SR)
        grit = butter_bp(spectral_noise(ng, rng, slope=0.45), 550.0, 2400.0, order=2)
        grit *= smooth_ar_env(ng, 0.002, 0.05)[:, None]
        mix_at(out, grit, t0, gain=grit_g)

    # 4. Grounded warm magnetic lock resonance (D3 + A3)
    n_lk = int(0.42 * SR)
    tl = np.arange(n_lk, dtype=np.float64) / SR
    lk = (np.sin(TWO_PI * 146.83 * tl) * 0.6 + np.sin(TWO_PI * 220.0 * tl + 0.3) * 0.3) * np.exp(-tl / 0.18)
    lk *= smooth_ar_env(n_lk, 0.015, 0.16)
    mix_at(out, pan_mono(lk.astype(np.float32), 0.0), 0.37, gain=0.28)

    out = apply_reverb(out, "warm_chamber", wet=0.26, keep_len=n)
    return master_clip(out, hp_hz=30.0, lp_hz=8800.0, warmth_db=1.5, fade_in_sec=0.008, fade_out_sec=0.055)


def synth_mount_equip(rng: np.random.Generator) -> np.ndarray:
    dur = 0.65
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Leather strap slide + brushed brass latch
    n_str = int(0.16 * SR)
    strap = svf_sweep_stereo(
        stereo_colored_noise(n_str, rng, slope=0.58, lo_hz=250.0, hi_hz=5400.0, width=0.65),
        piecewise_curve(n_str, [(0.0, 620.0), (0.6, 1750.0), (1.0, 980.0)]),
        q=1.8, mode="bp",
    ) * smooth_ar_env(n_str, 0.015, 0.07)[:, None]
    mix_at(out, strap, 0.0, gain=0.40)

    # 2. Golden clasp mechanical lock (crisp click + warm brass body)
    latch = synth_modal_bell(0.14, 1320.0, [(1.0, 0.65, 0.045), (1.84, 0.40, 0.032), (2.92, 0.16, 0.018)],
                             pan=-0.12, attack_sec=0.002)
    mix_at(out, latch, 0.075, gain=0.46)
    clunk_n = int(0.16 * SR)
    tc = np.arange(clunk_n, dtype=np.float64) / SR
    clunk_ph = np.cumsum(TWO_PI * exp_curve(285.0, 118.0, clunk_n, 0.5) / SR)
    clunk = np.sin(clunk_ph) * np.exp(-tc / 0.042)
    clunk *= smooth_ar_env(clunk_n, 0.002, 0.04)
    mix_at(out, pan_mono(clunk.astype(np.float32), 0.08), 0.085, gain=0.52)

    # 3. Warm golden confirmation chime (ascending fifth D5 -> A5 + subtle E6 halo)
    ch1 = synth_modal_bell(0.46, 587.33, [(1.0, 1.0, 0.24), (2.0, 0.30, 0.14), (3.01, 0.10, 0.08)], pan=-0.24, attack_sec=0.006)
    ch2 = synth_modal_bell(0.50, 880.00, [(1.0, 1.0, 0.30), (2.0, 0.24, 0.17), (1.5, 0.18, 0.18)], pan=0.28, attack_sec=0.006)
    ch3 = synth_modal_bell(0.44, 1318.51, [(1.0, 0.7, 0.20), (2.0, 0.14, 0.10)], pan=0.08, attack_sec=0.010)
    mix_at(out, ch1, 0.11, gain=0.38)
    mix_at(out, ch2, 0.17, gain=0.38)
    mix_at(out, ch3, 0.20, gain=0.18)

    out = stereo_chorus(out, rate_hz=0.72, depth_ms=3.1, wet=0.28)
    out = apply_reverb(out, "warm_chamber", wet=0.28, keep_len=n)
    return master_clip(out, hp_hz=38.0, lp_hz=9600.0, warmth_db=1.3, fade_in_sec=0.004, fade_out_sec=0.050)


def synth_mount_blocked(rng: np.random.Generator) -> np.ndarray:
    dur = 0.45
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # Double soft muted denial thud (descending minor-third feel)
    for idx, (t0, f_start, f_end, pan, g) in enumerate([
        (0.00, 154.0, 92.0, -0.10, 0.86),
        (0.145, 126.0, 74.0, 0.10, 0.74),
    ]):
        nt = int(0.22 * SR)
        tt = np.arange(nt, dtype=np.float64) / SR
        ph = np.cumsum(TWO_PI * exp_curve(f_start, f_end, nt, power=0.62) / SR)
        body = (np.sin(ph) * 0.85 + 0.30 * np.sin(ph * 1.98) * np.exp(-tt / 0.032)) * np.exp(-tt / 0.085)
        body *= smooth_ar_env(nt, 0.005, 0.07)
        mix_at(out, pan_mono(body.astype(np.float32), pan), t0, gain=g)

        # Soft damped wood/shield knock
        nk = int(0.06 * SR)
        kn = butter_bp(spectral_noise(nk, rng, slope=0.7), 180.0, 680.0, order=2)
        kn *= smooth_ar_env(nk, 0.003, 0.038)[:, None]
        mix_at(out, kn, t0, gain=0.30 if idx == 0 else 0.24)

    out = butter_lp(out, 980.0, order=3)
    out = apply_reverb(out, "warm_chamber", wet=0.14, keep_len=n)
    return master_clip(out, hp_hz=38.0, lp_hz=1200.0, warmth_db=1.6, presence_dip_db=-0.5,
                       tape_drive=1.22, fade_in_sec=0.004, fade_out_sec=0.045)


# --- Locomotion / Loop / Boost (5) ---

def synth_mount_ground_step(rng: np.random.Generator) -> np.ndarray:
    dur = 0.28
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # Heel + toe organic hoof/paw impact
    for t0, f_hi, f_lo, g, grit_g, pan in [
        (0.000, 156.0, 50.0, 0.90, 0.42, -0.06),
        (0.024, 198.0, 68.0, 0.46, 0.28, 0.08),
    ]:
        nt = int(0.16 * SR)
        tt = np.arange(nt, dtype=np.float64) / SR
        ph = np.cumsum(TWO_PI * exp_curve(f_hi, f_lo, nt, power=0.60) / SR)
        th = np.sin(ph) * np.exp(-tt / 0.052) + 0.26 * np.sin(ph * 2.2) * np.exp(-tt / 0.022)
        th *= smooth_ar_env(nt, 0.002, 0.045)
        mix_at(out, pan_mono(th.astype(np.float32), pan), t0, gain=g)

        ng = int(0.075 * SR)
        grit = butter_bp(stereo_colored_noise(ng, rng, slope=0.35, width=0.7), 620.0, 2900.0, order=2)
        grit *= smooth_ar_env(ng, 0.002, 0.048)[:, None]
        mix_at(out, grit, t0, gain=grit_g)

    # Subtle hollow hoof modal clack
    clack = synth_modal_bell(0.09, 430.0, [(1.0, 0.7, 0.024), (1.82, 0.45, 0.016), (2.94, 0.2, 0.010)],
                             pan=0.04, attack_sec=0.002)
    mix_at(out, clack, 0.006, gain=0.22)

    # Delicate astral step sparkle tail (kept quiet so looping footsteps never fatigue)
    ast = synth_modal_bell(0.20, 880.0, [(1.0, 0.65, 0.08), (1.5, 0.4, 0.06)], pan=0.14, attack_sec=0.008)
    mix_at(out, ast, 0.025, gain=0.075)
    out = apply_reverb(out, "astral_step", wet=0.18, keep_len=n)
    return master_clip(out, hp_hz=36.0, lp_hz=6800.0, warmth_db=1.5, fade_in_sec=0.003, fade_out_sec=0.032)


def synth_mount_step_mechanical(rng: np.random.Generator) -> np.ndarray:
    dur = 0.26
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Servo micro-whirr actuator sweep
    ns = int(0.11 * SR)
    f_sv = piecewise_curve(ns, [(0.0, 580.0), (0.45, 1420.0), (1.0, 880.0)])
    sv = soft_harmonic_osc(f_sv, [(1.0, 0.70), (2.0, 0.28), (3.0, 0.12)])
    sv = butter_bp(sv, 480.0, 3200.0, order=2) * smooth_ar_env(ns, 0.006, 0.045)[:, None]
    mix_at(out, sv, 0.0, gain=0.24)

    # 2. Hydraulic/metallic magnetic contact thud
    nt = int(0.14 * SR)
    tt = np.arange(nt, dtype=np.float64) / SR
    ph = np.cumsum(TWO_PI * exp_curve(175.0, 58.0, nt, power=0.58) / SR)
    th = np.sin(ph) * np.exp(-tt / 0.045) + 0.30 * np.sin(ph * 2.5) * np.exp(-tt / 0.018)
    th *= smooth_ar_env(nt, 0.002, 0.035)
    mix_at(out, pan_mono(th.astype(np.float32), 0.0), 0.032, gain=0.86)

    # 3. Brushed steel footplate modes
    plate = synth_modal_bell(0.14, 540.0, [(1.0, 0.75, 0.032), (2.18, 0.45, 0.024), (3.46, 0.22, 0.015)],
                             pan=0.06, attack_sec=0.0018)
    mix_at(out, plate, 0.032, gain=0.32)

    # 4. Crisp contact transient
    nc = int(0.035 * SR)
    ck = butter_bp(stereo_colored_noise(nc, rng, slope=0.25, width=0.6), 1400.0, 5200.0, order=2)
    ck *= smooth_ar_env(nc, 0.001, 0.025)[:, None]
    mix_at(out, ck, 0.032, gain=0.30)

    # 5. Subtle mag-lock pulse tail
    nm = int(0.14 * SR)
    pm = np.cumsum(TWO_PI * exp_curve(360.0, 220.0, nm, power=0.9) / SR)
    ml = np.sin(pm) * smooth_ar_env(nm, 0.008, 0.09)
    mix_at(out, pan_mono(ml.astype(np.float32), -0.06), 0.06, gain=0.14)

    out = apply_reverb(out, "hangar_sleek", wet=0.15, keep_len=n)
    return master_clip(out, hp_hz=40.0, lp_hz=8200.0, warmth_db=0.9, fade_in_sec=0.003, fade_out_sec=0.028)


def synth_mount_air_wingbeat(rng: np.random.Generator) -> np.ndarray:
    dur = 0.55
    n = int(round(dur * SR))
    t = np.arange(n, dtype=np.float64) / SR
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Silky feathered upstroke intake (0.00-0.16s)
    nu = int(0.17 * SR)
    up_n = stereo_colored_noise(nu, rng, slope=0.48, lo_hz=300.0, hi_hz=6800.0, width=0.90)
    up = svf_sweep_stereo(up_n, exp_curve(900.0, 2600.0, nu, power=0.9), q=1.5, mode="bp")
    up *= smooth_ar_env(nu, 0.045, 0.075)[:, None]
    mix_at(out, up, 0.0, gain=0.30)

    # 2. Main heavy downstroke air displacement (0.10-0.48s)
    nd = int(0.41 * SR)
    td = np.arange(nd, dtype=np.float64) / SR
    flap_n = stereo_colored_noise(nd, rng, slope=0.68, lo_hz=55.0, hi_hz=6200.0, width=1.0)
    fc_d = piecewise_curve(nd, [(0.0, 1180.0), (0.28, 640.0), (0.68, 280.0), (1.0, 170.0)])
    down = svf_sweep_stereo(flap_n, fc_d, q=1.15, mode="bp")
    # Organic feather/membrane flutter ripple
    flutter = 1.0 + 0.16 * np.sin(TWO_PI * 21.0 * td) * np.exp(-td / 0.24)
    d_env = piecewise_curve(nd, [(0.0, 0.0), (0.18, 1.0), (0.46, 0.70), (1.0, 0.0)]) * flutter
    mix_at(out, down * d_env[:, None], 0.10, gain=0.88)

    # 3. Sub air pressure displacement pulse
    nsb = int(0.32 * SR)
    ph = np.cumsum(TWO_PI * exp_curve(128.0, 48.0, nsb, power=0.72) / SR)
    sub = np.sin(ph) * piecewise_curve(nsb, [(0.0, 0.0), (0.18, 1.0), (0.55, 0.50), (1.0, 0.0)])
    mix_at(out, pan_mono(sub.astype(np.float32), 0.0), 0.11, gain=0.62)

    # 4. Subtle parchment/membrane snap mid-downstroke
    nm = int(0.18 * SR)
    mem = butter_bp(stereo_colored_noise(nm, rng, slope=0.52, width=0.85), 320.0, 1050.0, order=2)
    mem *= smooth_ar_env(nm, 0.015, 0.10)[:, None]
    mix_at(out, mem, 0.13, gain=0.32)

    # Slight L/R stereo wind sweep
    pan_env = 0.22 * np.sin(TWO_PI * 1.1 * t)
    out[:, 0] *= (1.0 - pan_env).astype(np.float32)
    out[:, 1] *= (1.0 + pan_env).astype(np.float32)

    out = apply_reverb(out, "open_sky", wet=0.22, keep_len=n)
    return master_clip(out, hp_hz=30.0, lp_hz=7600.0, warmth_db=1.8, fade_in_sec=0.008, fade_out_sec=0.048)


def synth_mount_dash_boost(rng: np.random.Generator) -> np.ndarray:
    dur = 0.95
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Ignition kinetic sub slam
    n_p = int(0.32 * SR)
    tt = np.arange(n_p, dtype=np.float64) / SR
    ph = np.cumsum(TWO_PI * exp_curve(195.0, 46.0, n_p, power=0.58) / SR)
    slam = (np.sin(ph) * np.exp(-tt / 0.12) + 0.35 * np.sin(ph * 2.0) * np.exp(-tt / 0.045))
    slam *= smooth_ar_env(n_p, 0.003, 0.08)
    mix_at(out, pan_mono(slam.astype(np.float32), 0.0), 0.0, gain=0.88)

    # 2. Turbine Doppler core (ramping up hard then settling past)
    n_t = int(0.86 * SR)
    f_l = piecewise_curve(n_t, [(0.0, 145.0), (0.18, 420.0), (0.48, 470.0), (1.0, 225.0)])
    f_r = f_l * 1.009
    harms = [(1.0, 0.58), (1.5, 0.30), (2.0, 0.24), (3.0, 0.12), (4.0, 0.06)]
    turb = np.stack([soft_harmonic_osc(f_l, harms), soft_harmonic_osc(f_r, harms, 0.6)], axis=1)
    turb = svf_sweep_stereo(turb, piecewise_curve(n_t, [(0.0, 520.0), (0.22, 3400.0), (0.55, 2900.0), (1.0, 620.0)]),
                            q=1.1, mode="lp")
    turb *= piecewise_curve(n_t, [(0.0, 0.0), (0.08, 1.0), (0.42, 0.85), (1.0, 0.0)])[:, None]
    mix_at(out, stereo_chorus(turb, rate_hz=1.4, depth_ms=4.8, wet=0.40), 0.0, gain=0.58)

    # 3. Wide slipstream vortex wind
    n_w = int(0.92 * SR)
    wn = stereo_colored_noise(n_w, rng, slope=0.56, lo_hz=90.0, hi_hz=8600.0, width=0.82)
    fc_w = piecewise_curve(n_w, [(0.0, 480.0), (0.16, 4000.0), (0.44, 2900.0), (1.0, 860.0)])
    vortex = svf_sweep_stereo(wn, fc_w, q=1.25, mode="bp")
    vortex *= piecewise_curve(n_w, [(0.0, 0.0), (0.06, 1.0), (0.36, 0.88), (1.0, 0.0)])[:, None]
    mix_at(out, vortex, 0.0, gain=0.72)

    # 4. Crisp overdrive harmonic sheen
    ov = synth_modal_bell(0.66, 659.25, [(1.0, 0.7, 0.30), (1.5, 0.45, 0.22), (2.0, 0.22, 0.14)],
                          pan=0.0, attack_sec=0.025)
    mix_at(out, ov, 0.04, gain=0.16)

    out = apply_reverb(out, "open_sky", wet=0.26, keep_len=n)
    return master_clip(out, hp_hz=30.0, lp_hz=7200.0, warmth_db=1.2, tape_drive=1.22,
                       fade_in_sec=0.004, fade_out_sec=0.055)


def synth_mount_hover_mystic(rng: np.random.Generator) -> np.ndarray:
    """
    Exact 3.000 s (144000 samples) seamless mystic hover loop.
    All oscillators use integer cycle counts over 3.0 s, noise is synthesized in
    the periodic FFT domain, and chorus + reverb are circularly wrapped so the
    waveform & spectrum stitch with zero click and exact length even after Vorbis.
    """
    dur = 3.0
    n = int(round(dur * SR))  # 144000 samples
    phase_u = TWO_PI * np.arange(n, dtype=np.float64) / n  # 0 .. 2*pi exact

    # 1. Periodic harmonic turbine/antigrav core (fundamental 66 Hz = 198 cycles)
    freqs_cyc = [
        (198, 0.44, 0.0, 1, 0.14),   # 66.0 Hz sub-velvet body
        (297, 0.28, 0.4, 2, 0.18),   # 99.0 Hz fifth
        (396, 0.24, 1.1, 1, 0.22),   # 132.0 Hz octave
        (594, 0.13, 2.0, 3, 0.26),   # 198.0 Hz warm third harmonic
        (792, 0.08, 0.7, 2, 0.30),   # 264.0 Hz soft upper body
        (1188, 0.045, 1.6, 1, 0.36), # 396.0 Hz mystic halo
        (1584, 0.025, 2.4, 2, 0.42), # 528.0 Hz crystalline sheen
    ]
    core_l = np.zeros(n, dtype=np.float64)
    core_r = np.zeros(n, dtype=np.float64)
    for cyc, amp, ph0, lfo_cyc, lfo_depth in freqs_cyc:
        # Subtle periodic FM shimmer (integer cycles => exact wrap)
        fm = 0.015 * np.sin(phase_u * max(1, lfo_cyc))
        am_l = 1.0 - lfo_depth * (0.5 + 0.5 * np.sin(phase_u * lfo_cyc + ph0))
        am_r = 1.0 - lfo_depth * (0.5 + 0.5 * np.cos(phase_u * lfo_cyc + ph0))
        core_l += amp * am_l * np.sin(phase_u * cyc + ph0 + fm)
        core_r += amp * am_r * np.sin(phase_u * cyc + ph0 + 0.32 - fm)

    # 2. Subtle slow stereo beating drift (+1 cycle L vs -1 cycle R across 3s -> 0.33 Hz movement)
    core_l += 0.09 * np.sin(phase_u * 397 + 0.2) + 0.05 * np.sin(phase_u * 791)
    core_r += 0.09 * np.sin(phase_u * 395 + 0.9) + 0.05 * np.sin(phase_u * 793)

    core = np.stack([core_l, core_r], axis=1).astype(np.float32)
    core /= max(1e-6, float(np.max(np.abs(core))))

    # 3. Periodic filtered air bed (mathematically seamless FFT-shaped noise)
    air_mid = spectral_noise(n, rng, slope=0.72, lo_hz=110.0, hi_hz=2100.0)
    air_side = spectral_noise(n, rng, slope=0.68, lo_hz=260.0, hi_hz=3200.0)
    air_lfo_l = (0.72 + 0.28 * np.sin(phase_u * 2)).astype(np.float32)
    air_lfo_r = (0.72 + 0.28 * np.cos(phase_u * 2)).astype(np.float32)
    air = np.stack([
        (air_mid + 0.35 * air_side) * air_lfo_l,
        (air_mid - 0.35 * air_side) * air_lfo_r,
    ], axis=1)

    # 4. Gentle breathing mystic resonance bell shimmer (1 cycle swell over 3s)
    sh = np.zeros((n, 2), dtype=np.float32)
    breath = (0.5 - 0.5 * np.cos(phase_u * 1)) ** 1.4
    breath_r = (0.5 - 0.5 * np.cos(phase_u * 1 + 1.1)) ** 1.4
    sh[:, 0] = (0.65 * np.sin(phase_u * 1188) + 0.35 * np.sin(phase_u * 1782 + 0.4)) * breath
    sh[:, 1] = (0.65 * np.sin(phase_u * 1188 + 0.5) + 0.35 * np.sin(phase_u * 1584 + 0.9)) * breath_r

    # Living antigrav breathing curve (periodic across exact 3.0s)
    swell = (0.86 + 0.14 * np.sin(phase_u * 1 - 0.4)).astype(np.float32)[:, None]
    mix = (core * 0.72 + air * 0.26 + sh * 0.08) * swell
    mix = stereo_chorus_periodic(mix, cycles=2, depth_ms=3.8, base_ms=12.5, wet=0.34)
    mix = apply_circular_reverb(mix, "astral_astrolabe", wet=0.26)
    return master_clip(mix, hp_hz=32.0, lp_hz=4400.0, warmth_db=1.6,
                       presence_dip_hz=2800.0, presence_dip_db=-1.2,
                       tape_drive=1.14, is_loop=True)


# --- Family Signature Calls (5) ---

def synth_mount_roar_avian(rng: np.random.Generator) -> np.ndarray:
    dur = 0.90
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Soft feathered wing puff intro
    nw = int(0.32 * SR)
    puff = svf_sweep_stereo(
        stereo_colored_noise(nw, rng, slope=0.52, lo_hz=220.0, hi_hz=6400.0, width=0.80),
        piecewise_curve(nw, [(0.0, 900.0), (0.5, 1900.0), (1.0, 600.0)]),
        q=1.5, mode="bp",
    ) * smooth_ar_env(nw, 0.03, 0.14)[:, None]
    mix_at(out, puff, 0.0, gain=0.34)

    # 2. Primary soaring avian syrinx voice (melodic raptor/macaw cry)
    nv = int(0.68 * SR)
    tv = np.arange(nv, dtype=np.float64) / SR
    f0 = piecewise_curve(nv, [(0.0, 620.0), (0.14, 1520.0), (0.42, 1340.0), (0.72, 1080.0), (1.0, 760.0)])
    vibrato = 1.0 + 0.032 * np.sin(TWO_PI * 16.5 * tv) * piecewise_curve(nv, [(0.0, 0.0), (0.25, 1.0), (0.85, 0.6), (1.0, 0.2)])
    f0 *= vibrato
    f1 = piecewise_curve(nv, [(0.0, 1280.0), (0.3, 2100.0), (1.0, 1400.0)])
    f2 = piecewise_curve(nv, [(0.0, 2400.0), (0.35, 3100.0), (1.0, 2150.0)])
    vox1 = synth_formant_vocal(
        0.68, f0,
        [(f1, 340.0, 0.90), (f2, 540.0, 0.42)],
        rng, breath=0.22, sub_gain=0.04, harmonic_rolloff=1.38, max_harmonics=10,
        attack_sec=0.032, release_sec=0.20,
    )
    mix_at(out, vox1, 0.06, gain=0.80)

    # 3. Secondary macaw/noble syrinx harmonic harmony (gentle third/fifth shimmer)
    f0_hi = f0 * 1.498 * (1.0 + 0.008 * np.sin(TWO_PI * 9.0 * tv + 0.9))
    vox2 = synth_formant_vocal(
        0.68, f0_hi,
        [(2350.0, 600.0, 0.62), (1650.0, 420.0, 0.38)],
        rng, breath=0.14, sub_gain=0.0, harmonic_rolloff=1.55, max_harmonics=6,
        attack_sec=0.055, release_sec=0.22,
    )
    vox2 = np.stack([vox2[:, 1], vox2[:, 0]], axis=1)
    mix_at(out, vox2, 0.09, gain=0.28)

    # Subtle gentle soaring chime echo
    mix_at(out, synth_modal_bell(0.45, 1174.66, [(1.0, 0.7, 0.22), (1.5, 0.3, 0.14)], pan=0.30, attack_sec=0.015),
           0.18, gain=0.10)

    out = stereo_chorus(out, rate_hz=1.0, depth_ms=3.2, wet=0.24)
    out = apply_reverb(out, "open_sky", wet=0.32, keep_len=n)
    return master_clip(out, hp_hz=90.0, lp_hz=7200.0, warmth_db=1.0,
                       presence_dip_hz=3600.0, presence_dip_db=-2.8, fade_in_sec=0.008, fade_out_sec=0.060)


def synth_mount_roar_drake(rng: np.random.Generator) -> np.ndarray:
    dur = 1.10
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Deep drake chest roar + guttural sub-growl
    nv = int(0.88 * SR)
    f0 = piecewise_curve(nv, [(0.0, 96.0), (0.16, 148.0), (0.48, 108.0), (0.82, 74.0), (1.0, 56.0)])
    f1 = piecewise_curve(nv, [(0.0, 290.0), (0.20, 620.0), (0.62, 460.0), (1.0, 280.0)])
    f2 = piecewise_curve(nv, [(0.0, 740.0), (0.25, 1480.0), (0.70, 980.0), (1.0, 620.0)])
    vox = synth_formant_vocal(
        0.88, f0,
        [(f1, 140.0, 1.0), (f2, 260.0, 0.72), (2100.0, 480.0, 0.28)],
        rng, breath=0.28, sub_gain=0.45, harmonic_rolloff=1.18, max_harmonics=18,
        rough_hz=31.0, rough_depth=0.38, attack_sec=0.055, release_sec=0.24,
    )
    mix_at(out, vox, 0.03, gain=0.86)

    # 2. Sub-bass chest rumble
    ns = int(0.76 * SR)
    ph = np.cumsum(TWO_PI * exp_curve(78.0, 38.0, ns, power=0.85) / SR)
    sub = np.sin(ph) * piecewise_curve(ns, [(0.0, 0.0), (0.18, 1.0), (0.65, 0.65), (1.0, 0.0)])
    mix_at(out, pan_mono(sub.astype(np.float32), 0.0), 0.05, gain=0.48)

    # 3. Frost-breath hiss/exhale cloud
    nb = int(0.84 * SR)
    bn = stereo_colored_noise(nb, rng, slope=0.50, lo_hz=260.0, hi_hz=7200.0, width=0.95)
    breath = svf_sweep_stereo(bn, piecewise_curve(nb, [(0.0, 900.0), (0.22, 2800.0), (0.65, 1650.0), (1.0, 580.0)]),
                              q=1.25, mode="bp")
    breath *= piecewise_curve(nb, [(0.0, 0.0), (0.16, 0.85), (0.52, 0.62), (1.0, 0.0)])[:, None]
    mix_at(out, breath, 0.05, gain=0.36)

    # 4. Crystalline frost-chime tail drifting from roar breath
    for idx, (freq, pan, delay) in enumerate([
        (587.33, -0.40, 0.18), (880.00, 0.36, 0.25), (1046.50, -0.22, 0.33), (1479.98, 0.44, 0.40)
    ]):
        ch = synth_modal_bell(0.62, freq, [(1.0, 0.9, 0.34), (2.756, 0.22, 0.16), (2.0, 0.18, 0.20)],
                              pan=pan, attack_sec=0.014)
        mix_at(out, ch, delay, gain=0.14)

    out = stereo_chorus(out, rate_hz=0.62, depth_ms=4.5, wet=0.28)
    out = apply_reverb(out, "dragon_cathedral", wet=0.36, keep_len=n)
    return master_clip(out, hp_hz=28.0, lp_hz=8200.0, warmth_db=2.0,
                       presence_dip_hz=3300.0, presence_dip_db=-2.0, tape_drive=1.26,
                       fade_in_sec=0.008, fade_out_sec=0.070)


def synth_mount_chime_arcane(rng: np.random.Generator) -> np.ndarray:
    dur = 1.00
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Arpeggiated quartz/astrolabe crystal bell cascade (E5, B5, G#5, F#6, E6)
    notes = [
        (659.25, -0.48, 0.000, 0.40),
        (987.77, 0.36, 0.055, 0.34),
        (830.61, -0.18, 0.115, 0.30),
        (1479.98, 0.52, 0.175, 0.22),
        (1318.51, -0.05, 0.235, 0.28),
    ]
    ratios = [(1.0, 1.0, 0.46), (2.0, 0.26, 0.26), (2.756, 0.16, 0.16), (3.004, 0.09, 0.12), (4.18, 0.04, 0.07)]
    for freq, pan, off, g in notes:
        b = synth_modal_bell(dur - off, freq, ratios, pan=pan, attack_sec=0.006)
        mix_at(out, b, off, gain=g)

    # 2. Sustained bowed-glass/tibetan-bowl pad halo (E4 + B4)
    npad = int(0.96 * SR)
    tp = np.arange(npad, dtype=np.float64) / SR
    pad_l = (np.sin(TWO_PI * 329.63 * tp) * 0.55 + np.sin(TWO_PI * 493.88 * tp + 0.4) * 0.30
             + np.sin(TWO_PI * 659.25 * tp + 1.1) * 0.15)
    pad_r = (np.sin(TWO_PI * 330.6 * tp + 0.3) * 0.55 + np.sin(TWO_PI * 495.0 * tp + 0.9) * 0.30
             + np.sin(TWO_PI * 660.5 * tp + 0.2) * 0.15)
    p_env = smooth_ar_env(npad, 0.08, 0.46)
    mix_at(out, np.stack([pad_l * p_env, pad_r * p_env], axis=1).astype(np.float32), 0.02, gain=0.22)

    # 3. Granular crystalline shimmer cloud
    seed_bell = synth_modal_bell(0.28, 1318.51, [(1.0, 1.0, 0.18), (2.0, 0.25, 0.10)], attack_sec=0.008)
    cloud = synth_shimmer_cloud(seed_bell, 0.88, rng, density=20, intervals=(0.0, 7.0, 12.0, 19.0))
    mix_at(out, cloud, 0.06, gain=0.30)

    out = stereo_chorus(out, rate_hz=0.58, depth_ms=4.4, wet=0.38)
    out = apply_reverb(out, "astral_astrolabe", wet=0.40, keep_len=n)
    return master_clip(out, hp_hz=60.0, lp_hz=11000.0, warmth_db=0.9,
                       presence_dip_hz=3800.0, presence_dip_db=-2.2, tape_drive=1.10,
                       fade_in_sec=0.006, fade_out_sec=0.070)


def synth_mount_hum_hovertech(rng: np.random.Generator) -> np.ndarray:
    dur = 0.85
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Precision startup chirp + relay click
    nc = int(0.18 * SR)
    f_ch = exp_curve(520.0, 1080.0, nc, power=0.72)
    ch = soft_harmonic_osc(f_ch, [(1.0, 0.72), (2.0, 0.20)]) * smooth_ar_env(nc, 0.008, 0.07)
    mix_at(out, pan_mono(ch.astype(np.float32), -0.18), 0.0, gain=0.22)
    mix_at(out, synth_modal_bell(0.08, 1760.0, [(1.0, 0.6, 0.025), (1.5, 0.3, 0.015)], pan=0.2, attack_sec=0.002),
           0.015, gain=0.18)

    # 2. Twin-spool sleek sci-fi turbine ignition & stabilization
    nt = int(0.83 * SR)
    t_s = np.arange(nt, dtype=np.float64) / SR
    f1 = piecewise_curve(nt, [(0.0, 62.0), (0.34, 212.0), (0.64, 228.0), (1.0, 198.0)])
    f2 = f1 * 1.498  # clean fifth spool
    # Subtle FM phase sheen for futuristic precision
    fm_mod = 0.14 * np.sin(TWO_PI * (f1 * 2.0) * t_s) * piecewise_curve(nt, [(0.0, 0.2), (0.4, 1.0), (1.0, 0.25)])
    ph1 = np.cumsum(TWO_PI * f1 / SR) + fm_mod
    ph2 = np.cumsum(TWO_PI * f2 / SR) - fm_mod * 0.5
    s_l = 0.52 * np.sin(ph1) + 0.26 * np.sin(ph2) + 0.16 * np.sin(ph1 * 2.0 + 0.3) + 0.08 * np.sin(ph1 * 3.0)
    s_r = 0.52 * np.sin(ph1 + 0.22) + 0.26 * np.sin(ph2 + 0.7) + 0.16 * np.sin(ph1 * 2.0 + 0.8) + 0.08 * np.sin(ph1 * 3.0 + 0.4)
    turb = svf_sweep_stereo(np.stack([s_l, s_r], axis=1).astype(np.float32),
                            piecewise_curve(nt, [(0.0, 340.0), (0.35, 2500.0), (0.68, 1650.0), (1.0, 680.0)]),
                            q=1.25, mode="lp")
    turb *= piecewise_curve(nt, [(0.0, 0.0), (0.14, 0.85), (0.48, 1.0), (1.0, 0.0)])[:, None]
    mix_at(out, stereo_chorus(turb, rate_hz=0.85, depth_ms=3.8, wet=0.38), 0.015, gain=0.72)

    # 3. Clean pressurized magnetic vent air
    nw = int(0.74 * SR)
    air = svf_sweep_stereo(
        stereo_colored_noise(nw, rng, slope=0.56, lo_hz=120.0, hi_hz=8600.0, width=0.92),
        piecewise_curve(nw, [(0.0, 360.0), (0.32, 3200.0), (0.72, 1600.0), (1.0, 640.0)]),
        q=1.6, mode="bp",
    ) * piecewise_curve(nw, [(0.0, 0.0), (0.20, 0.80), (0.55, 0.65), (1.0, 0.0)])[:, None]
    mix_at(out, air, 0.04, gain=0.40)

    out = apply_reverb(out, "hangar_sleek", wet=0.22, keep_len=n)
    return master_clip(out, hp_hz=32.0, lp_hz=9200.0, warmth_db=1.3, fade_in_sec=0.006, fade_out_sec=0.055)


def synth_mount_howl_solar_lupine(rng: np.random.Generator) -> np.ndarray:
    dur = 0.95
    n = int(round(dur * SR))
    out = np.zeros((n, 2), dtype=np.float32)

    # 1. Solar flare ignition pulse at onset
    nf = int(0.30 * SR)
    fl = svf_sweep_stereo(
        stereo_colored_noise(nf, rng, slope=0.50, lo_hz=140.0, hi_hz=8000.0, width=0.9),
        exp_curve(420.0, 2600.0, nf, power=0.65), q=1.5, mode="bp",
    ) * smooth_ar_env(nf, 0.015, 0.16)[:, None]
    mix_at(out, fl, 0.0, gain=0.42)

    # 2. Noble lupine vocal howl contour (bio-warmth + expressive vibrato)
    nv = int(0.84 * SR)
    tv = np.arange(nv, dtype=np.float64) / SR
    f0 = piecewise_curve(nv, [(0.0, 248.0), (0.22, 488.0), (0.48, 582.0), (0.76, 505.0), (1.0, 326.0)])
    vib_env = piecewise_curve(nv, [(0.0, 0.0), (0.28, 1.0), (0.85, 0.8), (1.0, 0.2)])
    f0 *= 1.0 + 0.024 * np.sin(TWO_PI * 5.8 * tv) * vib_env
    f1 = piecewise_curve(nv, [(0.0, 420.0), (0.38, 690.0), (1.0, 450.0)])
    f2 = piecewise_curve(nv, [(0.0, 1060.0), (0.42, 1780.0), (1.0, 1120.0)])
    howl = synth_formant_vocal(
        0.84, f0,
        [(f1, 165.0, 0.95), (f2, 310.0, 0.56), (2350.0, 520.0, 0.20)],
        rng, breath=0.21, sub_gain=0.22, harmonic_rolloff=1.28, max_harmonics=14,
        attack_sec=0.060, release_sec=0.24,
    )
    mix_at(out, howl, 0.04, gain=0.84)

    # 3. Bio-cyber / solar harmonic fifth halo (warm radiant energy edge)
    f_halo = f0 * 1.498
    halo = np.stack([
        soft_harmonic_osc(f_halo, [(1.0, 0.65), (2.0, 0.22)]),
        soft_harmonic_osc(f_halo * 1.004, [(1.0, 0.65), (2.0, 0.22)], phase_offset=0.7),
    ], axis=1)
    halo = svf_sweep_stereo(halo, piecewise_curve(nv, [(0.0, 720.0), (0.45, 2900.0), (1.0, 920.0)]), q=1.5, mode="bp")
    halo *= piecewise_curve(nv, [(0.0, 0.0), (0.24, 0.85), (0.62, 0.72), (1.0, 0.0)])[:, None]
    mix_at(out, stereo_chorus(halo, rate_hz=1.05, depth_ms=3.8, wet=0.38), 0.05, gain=0.30)

    # 4. Radiant chime peak accent
    mix_at(out, synth_modal_bell(0.55, 880.0, [(1.0, 0.8, 0.28), (1.5, 0.35, 0.18)], pan=0.25, attack_sec=0.015),
           0.22, gain=0.14)

    out = apply_reverb(out, "solar_canyon", wet=0.32, keep_len=n)
    return master_clip(out, hp_hz=38.0, lp_hz=9000.0, warmth_db=1.5,
                       presence_dip_hz=3400.0, presence_dip_db=-2.0, fade_in_sec=0.008, fade_out_sec=0.065)


CLIPS: list[ClipSpec] = [
    # Core lifecycle (6)
    ClipSpec("mount_summon.ogg", 0.90, 1, False, synth_mount_summon, "Materialization whoosh + low thump + sapphire seal"),
    ClipSpec("mount_dismiss.ogg", 0.70, 1, False, synth_mount_dismiss, "Downward phase collapse + airy release"),
    ClipSpec("mount_mode_to_air.ogg", 1.20, 1, False, synth_mount_mode_to_air, "Ascending antigrav lift + wind bloom"),
    ClipSpec("mount_mode_to_ground.ogg", 0.85, 1, False, synth_mount_mode_to_ground, "Controlled descent + soft magnetic/hoof settle"),
    ClipSpec("mount_equip.ogg", 0.65, 1, False, synth_mount_equip, "Warm golden buckle/chime lock"),
    ClipSpec("mount_blocked.ogg", 0.45, 0, False, synth_mount_blocked, "Muted low-pass double-thud denial"),
    # Locomotion / loop / boost (5)
    ClipSpec("mount_ground_step.ogg", 0.28, 0, False, synth_mount_ground_step, "Organic hoof/paw impact with subtle astral tail"),
    ClipSpec("mount_step_mechanical.ogg", 0.26, 0, False, synth_mount_step_mechanical, "Servo-tick + metallic magnetic pulse"),
    ClipSpec("mount_air_wingbeat.ogg", 0.55, 1, False, synth_mount_air_wingbeat, "Layered feathered/leathery air displacement flap"),
    ClipSpec("mount_dash_boost.ogg", 0.95, 1, False, synth_mount_dash_boost, "Turbine/slipstream punch for high-speed burst"),
    ClipSpec("mount_hover_mystic.ogg", 3.00, 1, True, synth_mount_hover_mystic, "Exact 3.0s seamless stereo harmonic antigrav loop"),
    # Family signature calls (5)
    ClipSpec("mount_roar_avian.ogg", 0.90, 1, False, synth_mount_roar_avian, "Bright melodic raptor/macaw call"),
    ClipSpec("mount_roar_drake.ogg", 1.10, 1, False, synth_mount_roar_drake, "Resonant frost-dragon growl/chime"),
    ClipSpec("mount_chime_arcane.ogg", 1.00, 1, False, synth_mount_chime_arcane, "Crystalline astrolabe/bell resonance"),
    ClipSpec("mount_hum_hovertech.ogg", 0.85, 1, False, synth_mount_hum_hovertech, "Sleek sci-fi turbine ignition"),
    ClipSpec("mount_howl_solar_lupine.ogg", 0.95, 1, False, synth_mount_howl_solar_lupine, "Bio-cyber/solar burst howl"),
]


# ==============================================================================
# GUID Uniqueness, Unity .meta Generation, Encoding & QA
# ==============================================================================

_GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)


def collect_existing_guids(exclude_paths: set[Path]) -> dict[str, Path]:
    found: dict[str, Path] = {}
    for meta in ASSETS_ROOT.rglob("*.meta"):
        if meta.resolve() in exclude_paths:
            continue
        try:
            text = meta.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = _GUID_RE.search(text)
        if m:
            found[m.group(1).lower()] = meta
    return found


def alloc_unique_guid(meta_path: Path, seed_key: str, used: dict[str, Path]) -> str:
    if meta_path.exists():
        m = _GUID_RE.search(meta_path.read_text(encoding="utf-8"))
        if m:
            existing = m.group(1).lower()
            if existing not in used:
                used[existing] = meta_path
                return existing
    attempt = 0
    while True:
        key = seed_key if attempt == 0 else f"{seed_key}#{attempt}"
        cand = uuid.uuid5(UUID_NS, key).hex.lower()
        if cand not in used:
            used[cand] = meta_path
            return cand
        attempt += 1


def write_folder_meta(folder_path: Path, used: dict[str, Path]) -> str:
    meta_path = Path(str(folder_path) + ".meta")
    rel = folder_path.relative_to(ASSETS_ROOT).as_posix()
    guid = alloc_unique_guid(meta_path, f"folder:{rel}", used)
    content = (
        f"fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        f"folderAsset: yes\n"
        f"DefaultImporter:\n"
        f"  externalObjects: {{}}\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n"
    )
    meta_path.write_bytes(content.encode("utf-8"))
    return guid


def write_audio_meta(ogg_path: Path, load_type: int, used: dict[str, Path]) -> str:
    meta_path = Path(str(ogg_path) + ".meta")
    rel = ogg_path.relative_to(ASSETS_ROOT).as_posix()
    guid = alloc_unique_guid(meta_path, rel, used)
    content = (
        f"fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        f"AudioImporter:\n"
        f"  externalObjects: {{}}\n"
        f"  serializedVersion: 7\n"
        f"  defaultSettings:\n"
        f"    loadType: {load_type}\n"
        f"    sampleRateSetting: 0\n"
        f"    sampleRateOverride: 48000\n"
        f"    compressionFormat: 1\n"
        f"    quality: 0.75\n"
        f"    conversionMode: 0\n"
        f"  platformSettingOverrides: {{}}\n"
        f"  forceToMono: 0\n"
        f"  normalize: 0\n"
        f"  preloadAudioData: 1\n"
        f"  loadInBackground: 0\n"
        f"  ambisonic: 0\n"
        f"  3D: 0\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n"
    )
    meta_path.write_bytes(content.encode("utf-8"))
    return guid


def write_wav_float_pcm24(path: Path, st: np.ndarray) -> None:
    """Write 32-bit float WAV via wave? No, write crisp 24-bit or 16-bit PCM; 24-bit keeps full headroom for libvorbis."""
    clipped = np.clip(st, -0.999999, 0.999999)
    # Use 32-bit integer PCM for minimal quantization noise before libvorbis encoding
    pcm32 = (clipped * 2147483647.0).astype(np.int32)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(4)
        w.setframerate(SR)
        w.writeframes(pcm32.tobytes())


def encode_ogg_vorbis(wav_path: Path, ogg_path: Path) -> None:
    cmd = [
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", str(wav_path),
        "-c:a", "libvorbis",
        "-ar", str(SR),
        "-ac", "2",
        "-q:a", "6",
        str(ogg_path),
    ]
    proc = subprocess.run(cmd, capture_output=True, text=True)
    if proc.returncode != 0 or not ogg_path.exists():
        raise RuntimeError(f"ffmpeg failed for {ogg_path.name}: {proc.stderr}")


def decode_ogg_float32(ogg_path: Path) -> np.ndarray:
    cmd = [
        "ffmpeg", "-v", "error",
        "-i", str(ogg_path),
        "-f", "f32le", "-ac", "2", "-ar", str(SR),
        "pipe:1",
    ]
    proc = subprocess.run(cmd, capture_output=True)
    if proc.returncode != 0:
        raise RuntimeError(f"ffmpeg decode failed for {ogg_path.name}: {proc.stderr.decode(errors='ignore')}")
    return np.frombuffer(proc.stdout, dtype=np.float32).reshape(-1, 2)


def probe_ogg(ogg_path: Path) -> dict:
    cmd = [
        "ffprobe", "-v", "quiet", "-print_format", "json",
        "-show_streams", "-show_format", str(ogg_path),
    ]
    proc = subprocess.run(cmd, capture_output=True, text=True)
    if proc.returncode != 0:
        raise RuntimeError(f"ffprobe failed for {ogg_path.name}: {proc.stderr}")
    return json.loads(proc.stdout)


def analyze_pcm(st: np.ndarray, is_loop: bool) -> dict:
    m = to_mono(st)
    rms = float(np.sqrt(np.mean(m ** 2) + 1e-12))
    peak = float(np.max(np.abs(st)))
    spec = np.abs(np.fft.rfft(m * np.hanning(len(m))))
    freqs = np.fft.rfftfreq(len(m), 1.0 / SR)
    centroid = float(np.sum(freqs * spec) / (np.sum(spec) + 1e-12))
    seam = float(np.max(np.abs(st[0] - st[-1]))) if is_loop else 0.0
    # Average slope jump across wrap boundary vs internal step rms
    step_rms = float(np.sqrt(np.mean((st[1:] - st[:-1]) ** 2) + 1e-12)) if is_loop else 0.0
    seam_ratio = (seam / max(1e-6, step_rms)) if is_loop else 0.0
    return {
        "samples": len(st),
        "dur_s": round(len(st) / SR, 4),
        "peak_db": round(20.0 * math.log10(peak + 1e-9), 2),
        "rms_db": round(20.0 * math.log10(rms + 1e-9), 2),
        "cent_hz": round(centroid, 1),
        "clip": bool(peak >= 0.999),
        "silent": bool(rms < 1e-3),
        "seam_abs": round(seam, 5),
        "seam_vs_step_rms": round(seam_ratio, 2),
    }


def main() -> int:
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    exclude = {Path(str(OUT_DIR) + ".meta").resolve()}
    for spec in CLIPS:
        exclude.add((OUT_DIR / f"{spec.filename}.meta").resolve())
    used_guids = collect_existing_guids(exclude)

    folder_guid = write_folder_meta(OUT_DIR, used_guids)
    print(f"Folder meta: {OUT_DIR.relative_to(REPO_ROOT)}.meta -> {folder_guid}")

    total_bytes = 0
    errors = 0
    results = []

    for spec in CLIPS:
        seed = int(hashlib.sha256(f"mount-sfx-v1:{spec.filename}".encode()).hexdigest()[:16], 16)
        rng = np.random.default_rng(seed)
        audio = spec.synth_fn(rng)
        expected_n = int(round(spec.duration_sec * SR))
        if len(audio) != expected_n:
            raise RuntimeError(f"{spec.filename}: expected {expected_n} samples, got {len(audio)}")

        ogg_path = OUT_DIR / spec.filename
        with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tf:
            tmp_wav = Path(tf.name)
        try:
            write_wav_float_pcm24(tmp_wav, audio)
            encode_ogg_vorbis(tmp_wav, ogg_path)
        finally:
            tmp_wav.unlink(missing_ok=True)

        # Verify decoded Vorbis audio (catch inter-sample clipping, silence, bad length, seam jumps)
        decoded = decode_ogg_float32(ogg_path)
        qa_pre = analyze_pcm(audio, spec.is_loop)
        qa_post = analyze_pcm(decoded, spec.is_loop)
        info = probe_ogg(ogg_path)
        stream = info["streams"][0]
        codec = stream.get("codec_name")
        sr = int(stream.get("sample_rate", 0))
        ch = int(stream.get("channels", 0))
        kb = ogg_path.stat().st_size / 1024.0
        total_bytes += ogg_path.stat().st_size

        # Guard if libvorbis introduced any inter-sample peak >= -0.1 dBFS
        clip_flag = qa_post["clip"] or qa_post["peak_db"] >= -0.1
        bad = (
            codec != "vorbis"
            or sr != SR
            or ch != 2
            or qa_post["silent"]
            or clip_flag
            or (spec.is_loop and qa_post["seam_abs"] > 0.02)
        )
        if bad:
            errors += 1

        guid = write_audio_meta(ogg_path, spec.load_type, used_guids)
        row = {
            "file": spec.filename,
            "loadType": spec.load_type,
            "kb": round(kb, 1),
            "codec": codec,
            "sr": sr,
            "ch": ch,
            "pre_peak_db": qa_pre["peak_db"],
            "post_peak_db": qa_post["peak_db"],
            "post_rms_db": qa_post["rms_db"],
            "cent_hz": qa_post["cent_hz"],
            "dur_s": qa_post["dur_s"],
            "samples": qa_post["samples"],
            "seam_abs": qa_post["seam_abs"],
            "seam_ratio": qa_post["seam_vs_step_rms"],
            "guid": guid,
            "ok": not bad,
        }
        results.append(row)
        seam_str = f" seam={row['seam_abs']:.5f}({row['seam_ratio']:.2f}x)" if spec.is_loop else ""
        status = "OK" if not bad else "FAIL"
        print(
            f"[{status}] {row['file']:28s} lt={row['loadType']} {row['dur_s']:.3f}s "
            f"{row['kb']:5.1f}KB pk={row['pre_peak_db']:+.2f}/{row['post_peak_db']:+.2f}dB "
            f"rms={row['post_rms_db']:+.2f}dB cent={row['cent_hz']:6.1f}Hz{seam_str} guid={guid[:8]}"
        )

    print(f"\nGenerated {len(results)} clips, total {total_bytes / 1024.0:.1f} KB, errors={errors}")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
