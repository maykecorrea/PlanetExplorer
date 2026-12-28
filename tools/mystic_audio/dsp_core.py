#!/usr/bin/env python3
"""
Nucleo DSP mistico e suave (48 kHz) do Planet Discover:
- 13 Impulse Responses estereo de convolucao por bioma/fase
- Sintese de trato vocal por formantes suaves para monstros organicos/alienigenas
- Ressonadores modais (cristal, osso, vidro, bronze, esporo, abismo)
- Nuvem granular harmonica ("shimmer") para efeitos etereos/cosmicos
- Cadeia de masterizacao "suave" (DC block, low-pass aveludado, soft-knee tape, loop sem costura, RMS)
- Codificacao Ogg Vorbis 48 kHz + gerador de .meta Unity com GUID deterministico UUIDv5
"""
from __future__ import annotations

import hashlib
import math
import subprocess
import tempfile
import uuid
import wave
from pathlib import Path
from typing import Optional

import numpy as np
from scipy import signal

SR = 48000
TWO_PI = 2.0 * math.pi
_UUID_NS = uuid.UUID("c4a8d91e-7731-4f82-9a51-2026d15c0001")


# ==============================================================================
# I/O WAV & PALETA SF2
# ==============================================================================

def load_wav(path: Path) -> np.ndarray:
    """Retorna float32 shape (N, 2) em [-1, 1] a 48 kHz."""
    with wave.open(str(path), "rb") as w:
        ch = w.getnchannels()
        sw = w.getsampwidth()
        sr = w.getframerate()
        raw = w.readframes(w.getnframes())
    if sw == 2:
        x = np.frombuffer(raw, dtype=np.int16).astype(np.float32) / 32768.0
    elif sw == 4:
        x = np.frombuffer(raw, dtype=np.int32).astype(np.float32) / 2147483648.0
    else:
        raise ValueError(f"Unsupported sample width {sw} in {path}")
    if ch == 1:
        x = np.stack([x, x], axis=1)
    else:
        x = x.reshape(-1, ch)[:, :2]
    if sr != SR:
        new_n = max(1, int(round(len(x) * SR / sr)))
        x = np.stack([
            signal.resample(x[:, 0], new_n),
            signal.resample(x[:, 1], new_n),
        ], axis=1).astype(np.float32)
    return x


def save_wav_16(path: Path, stereo_or_mono: np.ndarray, mono: bool = False) -> None:
    x = ensure_stereo(stereo_or_mono)
    if mono:
        m = 0.5 * (x[:, 0] + x[:, 1])
        pcm = np.clip(m * 32767.0, -32768, 32767).astype(np.int16)
        ch = 1
    else:
        pcm = np.clip(x * 32767.0, -32768, 32767).astype(np.int16)
        ch = 2
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(ch)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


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


def pan_mono(m: np.ndarray, pan: float) -> np.ndarray:
    """Equal-power pan in [-1, 1]."""
    p = max(-1.0, min(1.0, float(pan)))
    angle = (p + 1.0) * (math.pi * 0.25)
    return np.stack([m * math.cos(angle), m * math.sin(angle)], axis=1).astype(np.float32)


def pitch_shift_resample(x: np.ndarray, semitones: float) -> np.ndarray:
    """Shift pitch smoothly via cubic-ish linear/poly resample (varispeed, zero artifact)."""
    if abs(semitones) < 1e-3:
        return x.copy()
    ratio = 2.0 ** (semitones / 12.0)
    st = ensure_stereo(x)
    n_in = len(st)
    n_out = max(16, int(round(n_in / ratio)))
    idx = np.linspace(0.0, n_in - 1.0, n_out, dtype=np.float64)
    l = np.interp(idx, np.arange(n_in), st[:, 0])
    r = np.interp(idx, np.arange(n_in), st[:, 1])
    return np.stack([l, r], axis=1).astype(np.float32)


def fit_length(x: np.ndarray, target_len: int) -> np.ndarray:
    st = ensure_stereo(x)
    if len(st) == target_len:
        return st
    if len(st) > target_len:
        return st[:target_len].copy()
    out = np.zeros((target_len, 2), dtype=np.float32)
    out[:len(st)] = st
    return out


def mix_at(dst: np.ndarray, src: np.ndarray, offset_sec: float = 0.0, gain: float = 1.0) -> np.ndarray:
    s = ensure_stereo(src)
    off = int(round(offset_sec * SR))
    if off >= len(dst) or off + len(s) <= 0:
        return dst
    d0 = max(0, off)
    s0 = max(0, -off)
    count = min(len(dst) - d0, len(s) - s0)
    if count > 0:
        dst[d0:d0 + count] += s[s0:s0 + count] * gain
    return dst


def trim_leading_silence(x: np.ndarray, thresh: float = 0.002) -> np.ndarray:
    st = ensure_stereo(x)
    mag = np.max(np.abs(st), axis=1)
    idx = np.where(mag > thresh)[0]
    if len(idx) == 0:
        return st
    s = max(0, int(idx[0]) - int(0.004 * SR))
    return st[s:]


# ==============================================================================
# FILTROS SUAVES
# ==============================================================================

def butter_lp(x: np.ndarray, cutoff_hz: float, order: int = 2) -> np.ndarray:
    fc = max(40.0, min(SR * 0.46, float(cutoff_hz)))
    sos = signal.butter(order, fc / (SR * 0.5), btype="low", output="sos")
    st = ensure_stereo(x)
    return np.stack([
        signal.sosfilt(sos, st[:, 0]),
        signal.sosfilt(sos, st[:, 1]),
    ], axis=1).astype(np.float32)


def butter_hp(x: np.ndarray, cutoff_hz: float, order: int = 2) -> np.ndarray:
    fc = max(18.0, min(SR * 0.35, float(cutoff_hz)))
    sos = signal.butter(order, fc / (SR * 0.5), btype="high", output="sos")
    st = ensure_stereo(x)
    return np.stack([
        signal.sosfilt(sos, st[:, 0]),
        signal.sosfilt(sos, st[:, 1]),
    ], axis=1).astype(np.float32)


def butter_bp(x: np.ndarray, low_hz: float, high_hz: float, order: int = 2) -> np.ndarray:
    lo = max(25.0, min(SR * 0.40, float(low_hz)))
    hi = max(lo + 40.0, min(SR * 0.46, float(high_hz)))
    sos = signal.butter(order, [lo / (SR * 0.5), hi / (SR * 0.5)], btype="band", output="sos")
    st = ensure_stereo(x)
    return np.stack([
        signal.sosfilt(sos, st[:, 0]),
        signal.sosfilt(sos, st[:, 1]),
    ], axis=1).astype(np.float32)


def peaking_eq(x: np.ndarray, freq_hz: float, q: float, gain_db: float) -> np.ndarray:
    if abs(gain_db) < 0.05:
        return ensure_stereo(x)
    a = 10.0 ** (gain_db / 40.0)
    w0 = TWO_PI * max(40.0, min(SR * 0.45, freq_hz)) / SR
    alpha = math.sin(w0) / (2.0 * max(0.3, q))
    b0 = 1.0 + alpha * a
    b1 = -2.0 * math.cos(w0)
    b2 = 1.0 - alpha * a
    a0 = 1.0 + alpha / a
    a1 = -2.0 * math.cos(w0)
    a2 = 1.0 - alpha / a
    b = np.array([b0 / a0, b1 / a0, b2 / a0], dtype=np.float64)
    aa = np.array([1.0, a1 / a0, a2 / a0], dtype=np.float64)
    st = ensure_stereo(x)
    return np.stack([
        signal.lfilter(b, aa, st[:, 0]),
        signal.lfilter(b, aa, st[:, 1]),
    ], axis=1).astype(np.float32)


def pink_noise(n: int, rng: np.random.Generator) -> np.ndarray:
    """Ruido rosa suave via filtro 1/f aproximado em FFT (sem arestas)."""
    w = rng.standard_normal(n).astype(np.float64)
    spec = np.fft.rfft(w)
    f = np.fft.rfftfreq(n, 1.0 / SR)
    scale = 1.0 / np.maximum(f, 18.0) ** 0.55
    out = np.fft.irfft(spec * scale, n=n)
    out = out / (np.max(np.abs(out)) + 1e-9)
    return out.astype(np.float32)


def brown_noise(n: int, rng: np.random.Generator) -> np.ndarray:
    w = rng.standard_normal(n).astype(np.float64)
    spec = np.fft.rfft(w)
    f = np.fft.rfftfreq(n, 1.0 / SR)
    scale = 1.0 / np.maximum(f, 22.0) ** 0.92
    out = np.fft.irfft(spec * scale, n=n)
    out = out / (np.max(np.abs(out)) + 1e-9)
    return out.astype(np.float32)


def smooth_ar_env(n: int, attack_sec: float, release_sec: float, sustain_pow: float = 1.0) -> np.ndarray:
    t = np.arange(n, dtype=np.float32) / SR
    dur = max(1e-4, n / SR)
    a = max(0.002, min(dur * 0.6, attack_sec))
    r = max(0.005, min(dur * 0.8, release_sec))
    env = np.ones(n, dtype=np.float32)
    na = max(1, int(a * SR))
    nr = max(1, int(r * SR))
    env[:na] = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, na, dtype=np.float32))
    env[-nr:] *= 0.5 + 0.5 * np.cos(np.linspace(0.0, math.pi, nr, dtype=np.float32))
    if sustain_pow != 1.0:
        env = np.power(np.clip(env, 0.0, 1.0), sustain_pow)
    return env


def apply_fade(x: np.ndarray, fade_in_sec: float = 0.012, fade_out_sec: float = 0.045) -> np.ndarray:
    st = ensure_stereo(x).copy()
    n = len(st)
    ni = min(n // 2, max(1, int(fade_in_sec * SR)))
    no = min(n // 2, max(1, int(fade_out_sec * SR)))
    fi = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, ni, dtype=np.float32))
    fo = 0.5 + 0.5 * np.cos(np.linspace(0.0, math.pi, no, dtype=np.float32))
    st[:ni] *= fi[:, None]
    st[-no:] *= fo[:, None]
    return st


# ==============================================================================
# 13 IMPULSE RESPONSES ESTEREO DE CONVOLUCAO POR BIOMA / FASE
# ==============================================================================

# (rt60_sec, lp_hz, predelay_ms, early_ref_strength, mod_shimmer)
REVERB_PROFILES: dict[str, tuple[float, float, float, float, float]] = {
    "canyon_khardun":   (1.55, 3600.0, 28.0, 0.45, 0.08),
    "cavern_crystal":   (2.60, 4200.0, 24.0, 0.50, 0.25),
    "underwater_vael":  (2.25, 1150.0, 18.0, 0.30, 0.22),
    "forge_ferrum":     (1.85, 2900.0, 20.0, 0.52, 0.08),
    "quantum_nozero":   (2.90, 4600.0, 22.0, 0.40, 0.36),
    "desert_miragem":   (1.70, 4100.0, 32.0, 0.38, 0.28),
    "jungle_selva":     (1.80, 3200.0, 16.0, 0.44, 0.16),
    "rift_fenda":       (3.15, 3500.0, 38.0, 0.46, 0.24),
    "eclipse_sanctum":  (3.40, 2800.0, 30.0, 0.42, 0.28),
    "mist_sea":         (2.85, 2500.0, 26.0, 0.32, 0.22),
    "golden_heart":     (3.30, 4400.0, 28.0, 0.40, 0.40),
    "cosmic_veil":      (3.80, 3700.0, 34.0, 0.28, 0.42),
    "archon_cathedral": (3.10, 2400.0, 26.0, 0.48, 0.18),
    "dream_cloud":      (3.60, 4200.0, 30.0, 0.24, 0.45),
}

_IR_CACHE: dict[str, np.ndarray] = {}


def get_reverb_ir(profile: str) -> np.ndarray:
    if profile in _IR_CACHE:
        return _IR_CACHE[profile]
    rt60, lp_hz, pre_ms, er_gain, shimmer = REVERB_PROFILES.get(profile, REVERB_PROFILES["cavern_crystal"])
    seed = int(hashlib.md5(profile.encode()).hexdigest()[:8], 16)
    rng = np.random.default_rng(seed)
    n = int(SR * min(4.2, rt60 * 1.15))
    t = np.arange(n, dtype=np.float32) / SR
    decay = np.exp(-6.907755 * t / max(0.3, rt60))
    # Velvet sparse diffuse tail + air
    ir_l = rng.standard_normal(n).astype(np.float32) * decay
    ir_r = rng.standard_normal(n).astype(np.float32) * decay
    # Smooth onset
    pre_n = max(1, int(pre_ms * 0.001 * SR))
    atk_n = max(8, int(0.022 * SR))
    atk = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, atk_n, dtype=np.float32))
    ir_l[:atk_n] *= atk
    ir_r[:atk_n] *= atk
    # Early reflections
    for idx in range(7):
        d = int((pre_ms + idx * (17.0 + rng.uniform(0, 9.0))) * 0.001 * SR)
        if d < n:
            g = er_gain * (0.72 ** idx) * 2.4
            ir_l[d] += g * rng.choice([-1.0, 1.0])
            d2 = min(n - 1, d + int(rng.uniform(3, 19) * 0.001 * SR))
            ir_r[d2] += g * rng.choice([-1.0, 1.0])
    # Subtle crystalline shimmer harmonic tail
    if shimmer > 0.05:
        freq_s = 528.0 if "golden" in profile or "dream" in profile else 396.0
        sh = (
            np.sin(TWO_PI * freq_s * t) * 0.04
            + np.sin(TWO_PI * freq_s * 1.5 * t + 0.7) * 0.025
        ) * np.exp(-5.0 * t / max(0.5, rt60)) * shimmer
        ir_l += sh
        ir_r += sh * np.cos(0.4 + t * 0.7)
    ir = np.stack([ir_l, ir_r], axis=1)
    # Apply gentle lowpass twice for lush dark velvet tail
    ir = butter_lp(ir, lp_hz, order=2)
    ir = np.vstack([np.zeros((pre_n, 2), dtype=np.float32), ir])
    # Normalize IR energy so wet=0.35 sounds consistent across biomes
    energy = float(np.sqrt(np.mean(ir[:, 0] ** 2) + np.mean(ir[:, 1] ** 2) + 1e-12)) * math.sqrt(len(ir) / 24000.0)
    ir = (ir / max(1e-6, energy)) * 0.055
    _IR_CACHE[profile] = ir.astype(np.float32)
    return _IR_CACHE[profile]


def apply_reverb(x: np.ndarray, profile: str, wet: float = 0.34, tail_sec: float = 0.55) -> np.ndarray:
    st = ensure_stereo(x)
    ir = get_reverb_ir(profile)
    pad = int(max(0.0, tail_sec) * SR)
    padded = np.vstack([st, np.zeros((pad, 2), dtype=np.float32)]) if pad > 0 else st
    wl = signal.fftconvolve(padded[:, 0], ir[:, 0], mode="full")[:len(padded)]
    wr = signal.fftconvolve(padded[:, 1], ir[:, 1], mode="full")[:len(padded)]
    out = padded * (1.0 - wet * 0.45) + np.stack([wl, wr], axis=1) * wet
    return out.astype(np.float32)


# ==============================================================================
# SINTESE FISICA / FORMANTE / MODAL / GRANULAR (VIVA, SUAVE & MISTICA)
# ==============================================================================

def synth_formant_voice(
    dur_sec: float,
    f0_start: float,
    f0_end: float,
    formants: list[tuple[float, float, float]],  # (freq_hz, bandwidth_hz, gain)
    rng: np.random.Generator,
    breath: float = 0.22,
    sub_gain: float = 0.25,
    vibrato_hz: float = 4.2,
    vibrato_depth: float = 0.018,
    glide_pow: float = 1.0,
    attack_sec: float = 0.06,
    release_sec: float = 0.16,
    wobble_hz: float = 0.0,
) -> np.ndarray:
    """
    Trato vocal sintetico suave para criaturas misticas/alienigenas:
    - Excitacao glotal macia (harmonicos atenuados por 1/k^1.35, sem aliasing nem aspereza)
    - Respiracao organica filtrada
    - 3-4 formantes ressonantes em paralelo + sub-harmonico aveludado
    """
    n = max(64, int(round(dur_sec * SR)))
    t = np.arange(n, dtype=np.float64) / SR
    u = np.linspace(0.0, 1.0, n, dtype=np.float64)
    f0_curve = f0_start + (f0_end - f0_start) * (u ** glide_pow)
    vib = 1.0 + vibrato_depth * np.sin(TWO_PI * vibrato_hz * t)
    if wobble_hz > 0.1:
        vib *= 1.0 + 0.055 * np.sin(TWO_PI * wobble_hz * t)
    f0 = np.clip(f0_curve * vib, 24.0, 1800.0)
    phase = np.cumsum(TWO_PI * f0 / SR)

    # Soft glottal pulse train (rich low/mid, silky rolloff -> never harsh buzz)
    exc = np.zeros(n, dtype=np.float64)
    max_harm = min(14, max(3, int(3400.0 / max(40.0, float(np.min(f0))))))
    for k in range(1, max_harm + 1):
        amp = 1.0 / (k ** 1.32)
        exc += amp * np.sin(phase * k + 0.17 * k)
    exc = exc / (np.max(np.abs(exc)) + 1e-9)

    # Mix organic breath aspiration
    br = pink_noise(n, rng).astype(np.float64) * breath
    src = exc * (1.0 - breath * 0.35) + br

    # Parallel second-order formant resonators
    out = np.zeros(n, dtype=np.float64)
    for freq_hz, bw_hz, g in formants:
        fc = max(60.0, min(SR * 0.38, float(freq_hz)))
        r = math.exp(-math.pi * max(25.0, float(bw_hz)) / SR)
        a1 = -2.0 * r * math.cos(TWO_PI * fc / SR)
        a2 = r * r
        b0 = (1.0 - r) * g
        out += signal.lfilter([b0], [1.0, a1, a2], src)

    # Sub-harmonic warmth (octave below)
    if sub_gain > 0.01:
        out += np.sin(phase * 0.5) * sub_gain * 0.55

    # Soft vocal envelope
    env = smooth_ar_env(n, attack_sec, release_sec)
    out = out * env
    # Subtle stereo width via tiny decorrelation
    d_n = int(0.008 * SR)
    r_ch = np.roll(out, d_n)
    r_ch[:d_n] = 0.0
    st = np.stack([out, out * 0.65 + r_ch * 0.35], axis=1).astype(np.float32)
    return st / (float(np.max(np.abs(st))) + 1e-9)


def synth_modal_bell(
    dur_sec: float,
    base_hz: float,
    ratios: list[tuple[float, float, float]],  # (ratio, amp, decay_sec)
    pan: float = 0.0,
    strike_softness: float = 0.015,
) -> np.ndarray:
    """Ressonador modal (cristal, osso, vidro, sino de bronze, placa coral, tigela tibetana)."""
    n = max(64, int(round(dur_sec * SR)))
    t = np.arange(n, dtype=np.float64) / SR
    m = np.zeros(n, dtype=np.float64)
    for ratio, amp, dec in ratios:
        freq = base_hz * ratio
        if freq >= SR * 0.40:
            continue
        m += amp * np.sin(TWO_PI * freq * t + (ratio * 0.7)) * np.exp(-t / max(0.02, dec))
    env = smooth_ar_env(n, max(0.004, strike_softness), min(dur_sec * 0.35, 0.14))
    m = (m * env).astype(np.float32)
    m /= max(1e-6, float(np.max(np.abs(m))))
    return pan_mono(m, pan)


def synth_fluid_puff(
    dur_sec: float,
    f_start: float,
    f_end: float,
    q: float,
    rng: np.random.Generator,
    attack_sec: float = 0.04,
    release_sec: float = 0.18,
    pan: float = 0.0,
) -> np.ndarray:
    """Vento aveludado, jato de esporos, vapor suave, asa de seda ou sussurro de areia."""
    n = max(64, int(round(dur_sec * SR)))
    noi = pink_noise(n, rng)
    # Two-band crossfade sweep for smooth non-zipper resonance
    band1 = to_mono(butter_bp(noi, max(45.0, f_start * 0.65), min(6500.0, f_start * (1.0 + 1.0 / max(0.6, q)))))
    band2 = to_mono(butter_bp(noi, max(45.0, f_end * 0.65), min(6500.0, f_end * (1.0 + 1.0 / max(0.6, q)))))
    u = np.linspace(0.0, 1.0, n, dtype=np.float32)
    mix = band1 * np.cos(u * math.pi * 0.5) + band2 * np.sin(u * math.pi * 0.5)
    mix *= smooth_ar_env(n, attack_sec, release_sec)
    mix /= max(1e-6, float(np.max(np.abs(mix))))
    return pan_mono(mix, pan)


def synth_droplet(base_hz: float, dur_sec: float = 0.24, pan: float = 0.0) -> np.ndarray:
    """Gota cristalina suave (cavernas, Vael-Mora, Selva de Vyr, fontes de Aurea-Nexo)."""
    n = max(64, int(round(dur_sec * SR)))
    t = np.arange(n, dtype=np.float64) / SR
    f = base_hz * (1.0 + 1.45 * (1.0 - np.exp(-t * 26.0)))
    phase = np.cumsum(TWO_PI * f / SR)
    m = (np.sin(phase) * 0.8 + np.sin(phase * 2.0) * 0.14) * np.exp(-t / 0.055)
    m *= smooth_ar_env(n, 0.004, 0.06)
    m = m.astype(np.float32)
    m /= max(1e-6, float(np.max(np.abs(m))))
    return pan_mono(m, pan)


def synth_granular_shimmer(
    src: np.ndarray,
    dur_sec: float,
    rng: np.random.Generator,
    density: int = 18,
    intervals_st: tuple[float, ...] = (0.0, 7.0, 12.0),
) -> np.ndarray:
    """Nuvem granular harmonica ("shimmer" etereo de cristal/eter)."""
    st = ensure_stereo(src)
    n_out = max(128, int(round(dur_sec * SR)))
    out = np.zeros((n_out, 2), dtype=np.float32)
    if len(st) < 400:
        return out
    for _ in range(density):
        g_dur = float(rng.uniform(0.18, 0.42))
        semi = float(rng.choice(intervals_st))
        shifted = pitch_shift_resample(st, semi)
        gn = min(len(shifted), int(g_dur * SR))
        if gn < 64:
            continue
        start_src = int(rng.integers(0, max(1, len(shifted) - gn)))
        grain = shifted[start_src:start_src + gn].copy()
        win = np.hanning(gn).astype(np.float32)
        grain *= win[:, None]
        pan = float(rng.uniform(-0.75, 0.75))
        mono = to_mono(grain)
        g_st = pan_mono(mono, pan)
        off = float(rng.uniform(0.0, max(0.01, dur_sec - g_dur * 0.6)))
        mix_at(out, g_st, off, gain=float(rng.uniform(0.22, 0.48)))
    peak = float(np.max(np.abs(out)))
    if peak > 1e-6:
        out /= peak
    return butter_lp(out, 5200.0, order=2)


# ==============================================================================
# MASTERIZACAO "SUAVE" + LOOP SEAMLESS + QA + OGG + META
# ==============================================================================

def make_seamless_loop(x: np.ndarray, crossfade_sec: float = 2.0) -> np.ndarray:
    """Crossfade circular equal-power para loop continuo sem clique (0.0 seam)."""
    st = ensure_stereo(x)
    cf = min(len(st) // 3, max(128, int(round(crossfade_sec * SR))))
    body_len = len(st) - cf
    out = st[:body_len].copy()
    theta = np.linspace(0.0, math.pi * 0.5, cf, dtype=np.float32)
    fade_in = np.sin(theta)[:, None]
    fade_out = np.cos(theta)[:, None]
    tail = st[body_len:body_len + cf]
    out[:cf] = tail * fade_out + out[:cf] * fade_in
    return out


def master_soft(
    x: np.ndarray,
    target_rms_db: float = -16.5,
    peak_ceiling_db: float = -1.5,
    hp_hz: float = 34.0,
    lp_hz: float = 6800.0,
    warmth_db: float = 1.4,
    is_loop: bool = False,
    fade_in_sec: float = 0.012,
    fade_out_sec: float = 0.055,
    loop_crossfade_sec: float = 2.4,
) -> np.ndarray:
    """Cadeia de masterizacao veludo/mistica anti-aspereza (loop crossfade APOS filtros causais)."""
    st = ensure_stereo(x).astype(np.float32)
    st = np.nan_to_num(st, nan=0.0, posinf=0.0, neginf=0.0)
    # DC block + sub rumble clean
    st = butter_hp(st, hp_hz, order=2)
    # Gentle low-mid warmth + subtle upper-mid de-harshness while keeping crystalline air
    st = peaking_eq(st, 250.0, 0.9, warmth_db)
    st = peaking_eq(st, 3600.0, 1.1, -2.0)
    st = butter_lp(st, lp_hz, order=2)

    # Gentle analog soft-knee tape saturation
    drive = 1.16
    st = np.tanh(st * drive) / math.tanh(drive)

    if is_loop:
        # Crossfade circular APOS todos os filtros causais -> zero transiente na costura!
        st = make_seamless_loop(st, crossfade_sec=loop_crossfade_sec)
        # Re-alinha costura em escala de micro-bloco (12ms) se houver energia residual
        mb = min(len(st) // 16, int(0.012 * SR))
        if mb > 8:
            t_b = np.linspace(0.0, 1.0, mb, dtype=np.float32)[:, None]
            diff = st[-1] - st[0]
            st[:mb] += diff * (1.0 - t_b) * 0.5
            st[-mb:] -= diff * t_b * 0.5
    else:
        st = apply_fade(st, fade_in_sec, fade_out_sec)

    # Loudness matching by mono-equivalent RMS (alinha com sfx_*.wav existentes)
    m = to_mono(st)
    cur_rms = float(np.sqrt(np.mean(m ** 2) + 1e-12))
    target_rms = 10.0 ** (target_rms_db / 20.0)
    gain = min(12.0, target_rms / max(1e-6, cur_rms))
    st *= gain

    ceiling = 10.0 ** (peak_ceiling_db / 20.0)
    peak = float(np.max(np.abs(st)))
    if peak > ceiling:
        st = (st / peak) * ceiling
    return st.astype(np.float32)


def measure_audio_qa(x: np.ndarray, is_loop: bool = False) -> dict:
    st = ensure_stereo(x)
    m = to_mono(st)
    rms = float(np.sqrt(np.mean(m ** 2) + 1e-12))
    peak = float(np.max(np.abs(st)))
    spec = np.abs(np.fft.rfft(m * np.hanning(len(m))))
    freqs = np.fft.rfftfreq(len(m), 1.0 / SR)
    centroid = float(np.sum(freqs * spec) / (np.sum(spec) + 1e-12))
    hf_ratio = float(np.sum(spec[freqs > 4500.0] ** 2) / (np.sum(spec ** 2) + 1e-12))
    seam = 0.0
    if is_loop and len(st) > 16:
        seam = float(np.max(np.abs(st[0] - st[-1])))
    return {
        "dur_s": round(len(st) / SR, 3),
        "peak_db": round(20.0 * math.log10(peak + 1e-9), 2),
        "rms_db": round(20.0 * math.log10(rms + 1e-9), 2),
        "cent_hz": round(centroid, 1),
        "hf_gt4500_pct": round(hf_ratio * 100.0, 2),
        "seam": round(seam, 5),
        "clip": bool(peak >= 0.999),
        "silent": bool(rms < 1e-4),
    }


def write_audio_ogg_meta(ogg_path: Path, is_loop: bool = False, is_stereo_amb: bool = False) -> str:
    """Cria .ogg.meta Unity BOM-free com GUID deterministico UUIDv5 (estavel entre execucoes)."""
    meta_path = Path(str(ogg_path) + ".meta")
    if meta_path.exists():
        text = meta_path.read_text(encoding="utf-8")
        for line in text.splitlines():
            if line.startswith("guid: "):
                return line.split(":", 1)[1].strip()
    rel = str(ogg_path.as_posix()).split("Game/Assets/")[-1]
    guid = uuid.uuid5(_UUID_NS, rel).hex
    load_type = 2 if is_loop else 1  # 2=Streaming (ambientes), 1=CompressedInMemory (SFX)
    preload = 0 if is_loop else 1
    force_mono = 0 if is_stereo_amb else 1
    quality = "0.75"
    meta_text = f"""fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 7
  defaultSettings:
    loadType: {load_type}
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 1
    quality: {quality}
    conversionMode: 0
  platformSettingOverrides: {{}}
  forceToMono: {force_mono}
  normalize: 0
  preloadAudioData: {preload}
  loadInBackground: {1 if is_loop else 0}
  ambisonic: 0
  3D: {0 if is_stereo_amb else 1}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    meta_path.write_text(meta_text, encoding="utf-8", newline="\n")
    return guid


def write_folder_meta(folder_path: Path) -> str:
    meta_path = Path(str(folder_path) + ".meta")
    if meta_path.exists():
        text = meta_path.read_text(encoding="utf-8")
        for line in text.splitlines():
            if line.startswith("guid: "):
                return line.split(":", 1)[1].strip()
    rel = str(folder_path.as_posix()).split("Game/Assets/")[-1]
    guid = uuid.uuid5(_UUID_NS, "folder:" + rel).hex
    meta_text = f"""fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    meta_path.write_text(meta_text, encoding="utf-8", newline="\n")
    return guid


def encode_ogg(out_ogg: Path, x: np.ndarray, mono: bool = True, quality: float = 5.0,
               is_loop: bool = False, is_stereo_amb: bool = False) -> tuple[dict, str]:
    qa = measure_audio_qa(x, is_loop=is_loop)
    out_ogg.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tf:
        tmp_wav = Path(tf.name)
    try:
        save_wav_16(tmp_wav, x, mono=mono)
        cmd = [
            "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
            "-i", str(tmp_wav),
            "-ar", str(SR),
            "-c:a", "libvorbis",
            "-q:a", str(quality),
            str(out_ogg),
        ]
        r = subprocess.run(cmd, capture_output=True, text=True)
        if r.returncode != 0 or not out_ogg.exists():
            raise RuntimeError(f"FFmpeg falhou em {out_ogg}: {r.stderr}")
    finally:
        tmp_wav.unlink(missing_ok=True)
    guid = write_audio_ogg_meta(out_ogg, is_loop=is_loop, is_stereo_amb=is_stereo_amb)
    qa["kb"] = round(out_ogg.stat().st_size / 1024.0, 1)
    return qa, guid
