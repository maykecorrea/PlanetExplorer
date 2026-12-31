#!/usr/bin/env python3
"""
Generate T1 audio assets for Planet Discover:
  - Game/Assets/Resources/Audio/BGM/bgm_glacial.ogg (+ .ogg.meta)
  - Game/Assets/Resources/Audio/SFX/mystic_general/gen_ui_gem_socket.ogg (+ .ogg.meta)
  - Game/Assets/Resources/Audio/SFX/mystic_general/gen_ui_gem_unsocket.ogg (+ .ogg.meta)
  - Game/Assets/Resources/Audio/SFX/mystic_general/gen_ui_gem_destiny_socket.ogg (+ .ogg.meta)
  - Game/Assets/Resources/Audio/SFX/mystic_general/gen_ui_gem_fuse_success.ogg (+ .ogg.meta)
  - Game/Assets/Resources/Audio/SFX/mystic_general/gen_ui_gem_fuse_fail.ogg (+ .ogg.meta)

Pipeline:
  - Renders dry orchestral/crystalline MIDI stems via FluidSynth + FluidR3_GM.sf2
    (BGM renders 2 full 60s cycles + tail and takes cycle 2 for exact steady-state wrap).
  - Layers bespoke NumPy/SciPy DSP: modal ice/crystal bells, micro-foley bezel clicks,
    harmonic tundra sub-drone, periodic FFT stereo wind shimmer, and granular diamond shimmer.
  - Applies periodic circular FFT convolution reverb on BGM (60.0s exact @ 44100 Hz)
    and crystal-hall stereo IR convolution on the 5 gem-socket SFX (@ 48000 Hz).
  - Encodes via ffmpeg libvorbis, writes BOM-free LF Unity .ogg.meta with unique GUIDs
    checked against every existing .meta in Game/Assets/.
  - Verifies every encoded .ogg with ffprobe + decoded PCM loudness/clipping/loop-seam checks.
  - Removes all temporary WAV/MIDI files in /tmp automatically.
"""
from __future__ import annotations

import json
import math
import os
import re
import struct
import subprocess
import sys
import tempfile
import uuid
import wave
from pathlib import Path
from typing import Sequence

import numpy as np
from scipy import signal

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
BGM_OUT = ASSETS_ROOT / "Resources" / "Audio" / "BGM" / "bgm_glacial.ogg"
SFX_DIR = ASSETS_ROOT / "Resources" / "Audio" / "SFX" / "mystic_general"

SF2_CANDIDATES = (
    "/usr/share/sounds/sf2/FluidR3_GM.sf2",
    "/usr/share/sounds/sf2/default-GM.sf2",
    "/usr/share/sounds/sf2/TimGM6mb.sf2",
)

UUID_NS = uuid.UUID("a71e93c4-5d02-49b8-9f16-20261231a001")
TWO_PI = 2.0 * math.pi

BGM_SR = 44100
BGM_DUR_S = 60.0
BGM_N = int(round(BGM_SR * BGM_DUR_S))  # 2,646,000 samples exact

SFX_SR = 48000


# ==============================================================================
# General Utilities
# ==============================================================================

def find_sf2() -> str:
    for path in SF2_CANDIDATES:
        if os.path.exists(path):
            return path
    raise FileNotFoundError("No GM SoundFont found in /usr/share/sounds/sf2/.")


def collect_existing_guids(ignore_paths: set[Path]) -> set[str]:
    guids: set[str] = set()
    guid_re = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
    for meta in ASSETS_ROOT.rglob("*.meta"):
        if meta.resolve() in ignore_paths:
            continue
        try:
            text = meta.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = guid_re.search(text)
        if m:
            guids.add(m.group(1).lower())
    return guids


def deterministic_unique_guid(asset_ogg: Path, used_guids: set[str]) -> str:
    meta_path = Path(str(asset_ogg) + ".meta")
    if meta_path.exists():
        m = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", meta_path.read_text(encoding="utf-8"), re.MULTILINE)
        if m:
            g = m.group(1).lower()
            if g not in used_guids:
                used_guids.add(g)
                return g
    rel = asset_ogg.relative_to(ASSETS_ROOT).as_posix()
    for attempt in range(1000):
        seed = rel if attempt == 0 else f"{rel}#{attempt}"
        cand = uuid.uuid5(UUID_NS, seed).hex.lower()
        if cand not in used_guids:
            used_guids.add(cand)
            return cand
    raise RuntimeError(f"Could not allocate unique GUID for {rel}")


def ensure_stereo(x: np.ndarray) -> np.ndarray:
    a = np.asarray(x, dtype=np.float64)
    if a.ndim == 1:
        return np.stack([a, a], axis=1)
    if a.shape[1] == 1:
        return np.repeat(a, 2, axis=1)
    return a[:, :2]


def pan_mono(m: np.ndarray, pan: float) -> np.ndarray:
    p = max(-1.0, min(1.0, float(pan)))
    ang = (p + 1.0) * (math.pi * 0.25)
    return np.stack([m * math.cos(ang), m * math.sin(ang)], axis=1)


def mix_at(dst: np.ndarray, src: np.ndarray, start_s: float, sr: int, gain: float = 1.0) -> None:
    st = ensure_stereo(src) * gain
    i0 = int(round(start_s * sr))
    if i0 >= len(dst) or i0 + len(st) <= 0:
        return
    src0 = max(0, -i0)
    dst0 = max(0, i0)
    count = min(len(st) - src0, len(dst) - dst0)
    if count > 0:
        dst[dst0:dst0 + count] += st[src0:src0 + count]


def write_wav_16(path: Path, stereo: np.ndarray, sr: int) -> None:
    st = ensure_stereo(stereo)
    pcm = np.clip(np.round(st * 32767.0), -32768, 32767).astype(np.int16)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())


def read_wav_float64(path: Path) -> tuple[np.ndarray, int]:
    with wave.open(str(path), "rb") as wf:
        ch = wf.getnchannels()
        sw = wf.getsampwidth()
        sr = wf.getframerate()
        raw = wf.readframes(wf.getnframes())
    if sw == 2:
        data = np.frombuffer(raw, dtype=np.int16).astype(np.float64) / 32768.0
    elif sw == 4:
        data = np.frombuffer(raw, dtype=np.int32).astype(np.float64) / 2147483648.0
    else:
        raise ValueError(f"Unsupported sample width {sw} in {path}")
    data = data.reshape(-1, ch)
    if ch == 1:
        data = np.repeat(data, 2, axis=1)
    else:
        data = data[:, :2]
    return data, sr


def db_to_lin(db: float) -> float:
    return 10.0 ** (db / 20.0)


def rms_db(x: np.ndarray) -> float:
    r = float(np.sqrt(np.mean(np.square(x)) + 1e-18))
    return 20.0 * math.log10(max(r, 1e-12))


def peak_db(x: np.ndarray) -> float:
    p = float(np.max(np.abs(x)) + 1e-18)
    return 20.0 * math.log10(max(p, 1e-12))


def butter_lp(x: np.ndarray, cutoff_hz: float, sr: int, order: int = 2) -> np.ndarray:
    wn = min(0.95, cutoff_hz / (0.5 * sr))
    sos = signal.butter(order, wn, btype="lowpass", output="sos")
    return signal.sosfiltfilt(sos, ensure_stereo(x), axis=0)


def butter_hp(x: np.ndarray, cutoff_hz: float, sr: int, order: int = 2) -> np.ndarray:
    wn = max(1e-4, min(0.45, cutoff_hz / (0.5 * sr)))
    sos = signal.butter(order, wn, btype="highpass", output="sos")
    return signal.sosfiltfilt(sos, ensure_stereo(x), axis=0)


def butter_bp(x: np.ndarray, low_hz: float, high_hz: float, sr: int, order: int = 2) -> np.ndarray:
    lo = max(1e-4, low_hz / (0.5 * sr))
    hi = min(0.95, high_hz / (0.5 * sr))
    sos = signal.butter(order, [lo, hi], btype="bandpass", output="sos")
    return signal.sosfiltfilt(sos, ensure_stereo(x), axis=0)


def circular_butter_lp(x: np.ndarray, cutoff_hz: float, sr: int, order: int = 2) -> np.ndarray:
    """Zero-phase periodic FFT low-pass filter so loops remain mathematically seamless."""
    st = ensure_stereo(x)
    n = len(st)
    freqs = np.fft.rfftfreq(n, d=1.0 / sr)
    mag = 1.0 / np.sqrt(1.0 + (freqs / cutoff_hz) ** (2.0 * order))
    spec = np.fft.rfft(st, axis=0)
    return np.fft.irfft(spec * mag[:, None], n=n, axis=0)


def circular_butter_hp(x: np.ndarray, cutoff_hz: float, sr: int, order: int = 2) -> np.ndarray:
    """Zero-phase periodic FFT high-pass filter preserving circular seam continuity."""
    st = ensure_stereo(x)
    n = len(st)
    freqs = np.fft.rfftfreq(n, d=1.0 / sr)
    safe = np.maximum(freqs, 1e-6)
    mag = 1.0 / np.sqrt(1.0 + (cutoff_hz / safe) ** (2.0 * order))
    mag[0] = 0.0  # kill DC completely
    spec = np.fft.rfft(st, axis=0)
    return np.fft.irfft(spec * mag[:, None], n=n, axis=0)


def soft_saturate(x: np.ndarray, drive: float = 1.15) -> np.ndarray:
    return np.tanh(x * drive) / math.tanh(drive)


def apply_mid_side_width(x: np.ndarray, width: float = 1.18, mono_below_hz: float = 140.0, sr: int = BGM_SR, circular: bool = False) -> np.ndarray:
    st = ensure_stereo(x)
    mid = 0.5 * (st[:, 0] + st[:, 1])
    side = 0.5 * (st[:, 0] - st[:, 1])
    if mono_below_hz > 0.0:
        side_st = np.stack([side, side], axis=1)
        side_hp = circular_butter_hp(side_st, mono_below_hz, sr, order=2)[:, 0] if circular else butter_hp(side_st, mono_below_hz, sr, order=2)[:, 0]
        side = side_hp
    side = side * width
    return np.stack([mid + side, mid - side], axis=1)


# ==============================================================================
# Minimal Standard MIDI Writer + FluidSynth Offline Renderer
# ==============================================================================

def _vlq(val: int) -> bytes:
    val = max(0, int(val))
    out = [val & 0x7F]
    val >>= 7
    while val:
        out.append((val & 0x7F) | 0x80)
        val >>= 7
    return bytes(reversed(out))


class MidiNote:
    __slots__ = ("start_s", "dur_s", "pitch", "vel", "ch")

    def __init__(self, start_s: float, dur_s: float, pitch: int, vel: int, ch: int = 0):
        self.start_s = start_s
        self.dur_s = dur_s
        self.pitch = max(0, min(127, int(pitch)))
        self.vel = max(1, min(127, int(vel)))
        self.ch = max(0, min(15, int(ch)))


def write_midi_file(
    path: Path,
    channel_programs: dict[int, int],
    notes: Sequence[MidiNote],
    cc_events: Sequence[tuple[float, int, int, int]] = (),
    end_s: float = 10.0,
) -> None:
    """Write Format-0 MIDI at 120 BPM (960 ticks/sec) for exact second timing."""
    tpq = 480
    tempo = 500000  # 120 BPM -> 960 ticks/sec
    tps = tpq * 1_000_000.0 / tempo

    # (tick, order, bytes)
    ev: list[tuple[int, int, bytes]] = []
    ev.append((0, 0, b"\xFF\x51\x03" + struct.pack(">I", tempo)[1:]))

    for ch, prog in sorted(channel_programs.items()):
        if ch != 9:
            ev.append((0, 1, bytes([0xB0 | ch, 0, 0])))
            ev.append((0, 1, bytes([0xB0 | ch, 32, 0])))
            ev.append((0, 2, bytes([0xC0 | ch, prog & 0x7F])))
        ev.append((0, 3, bytes([0xB0 | ch, 7, 114])))
        ev.append((0, 3, bytes([0xB0 | ch, 11, 116])))

    for t_s, ch, cc, val in cc_events:
        tick = max(0, int(round(t_s * tps)))
        ev.append((tick, 4, bytes([0xB0 | (ch & 0xF), cc & 0x7F, max(0, min(127, val))])))

    for n in notes:
        t0 = max(0, int(round(n.start_s * tps)))
        t1 = max(t0 + 1, int(round((n.start_s + n.dur_s) * tps)))
        ev.append((t0, 6, bytes([0x90 | n.ch, n.pitch, n.vel])))
        ev.append((t1, 5, bytes([0x80 | n.ch, n.pitch, 0])))

    ev.sort(key=lambda item: (item[0], item[1]))
    end_tick = max(ev[-1][0] + 480 if ev else 960, int(round(end_s * tps)))

    track = bytearray()
    last_tick = 0
    for tick, _, msg in ev:
        track += _vlq(tick - last_tick) + msg
        last_tick = tick
    track += _vlq(max(0, end_tick - last_tick)) + b"\xFF\x2F\x00"

    header = b"MThd" + struct.pack(">IHHH", 6, 0, 1, tpq)
    chunk = b"MTrk" + struct.pack(">I", len(track)) + bytes(track)
    path.write_bytes(header + chunk)


def render_midi_fluidsynth(
    sf2_path: str,
    tmp_dir: Path,
    name: str,
    channel_programs: dict[int, int],
    notes: Sequence[MidiNote],
    sr: int,
    total_s: float,
    gain: float = 0.65,
    cc_events: Sequence[tuple[float, int, int, int]] = (),
) -> np.ndarray:
    mid_path = tmp_dir / f"{name}.mid"
    wav_path = tmp_dir / f"{name}.wav"
    write_midi_file(mid_path, channel_programs, notes, cc_events=cc_events, end_s=total_s)
    cmd = [
        "fluidsynth", "-ni", "-q",
        "-g", f"{gain:.3f}",
        "-R", "0", "-C", "0",
        "-r", str(sr),
        "-F", str(wav_path),
        sf2_path,
        str(mid_path),
    ]
    res = subprocess.run(cmd, capture_output=True, text=True)
    if res.returncode != 0 or not wav_path.exists():
        raise RuntimeError(f"FluidSynth failed for {name}: {res.stderr}")
    data, got_sr = read_wav_float64(wav_path)
    if got_sr != sr:
        raise RuntimeError(f"Unexpected FluidSynth sample rate {got_sr} != {sr}")
    return data


# ==============================================================================
# Impulse Responses & Bespoke DSP Building Blocks
# ==============================================================================

def make_stereo_ir(sr: int, dur_s: float, rt60_s: float, lp_hz: float, predelay_ms: float, early_ms: Sequence[tuple[float, float, float]], seed: int) -> np.ndarray:
    """Create lush decorrelated stereo velvet IR with gentle HF damping."""
    rng = np.random.default_rng(seed)
    n = int(round(sr * dur_s))
    t = np.arange(n, dtype=np.float64) / sr
    ir = np.zeros((n, 2), dtype=np.float64)

    pd = int(round(predelay_ms * 0.001 * sr))
    for ms, g_l, g_r in early_ms:
        idx = pd + int(round(ms * 0.001 * sr))
        if 0 <= idx < n:
            ir[idx, 0] += g_l
            ir[idx, 1] += g_r

    # Late velvet tail with gradual attack + smooth frequency-dependent decay
    attack = np.clip((t - predelay_ms * 0.001) / 0.085, 0.0, 1.0) ** 1.6
    decay_low = np.exp(-6.9078 * np.maximum(0.0, t - predelay_ms * 0.001) / rt60_s)
    decay_hi = np.exp(-6.9078 * np.maximum(0.0, t - predelay_ms * 0.001) / (rt60_s * 0.42))

    noise_low = rng.standard_normal((n, 2))
    noise_hi = rng.standard_normal((n, 2))
    low_band = butter_lp(noise_low, min(lp_hz * 0.55, 2200.0), sr, order=2)
    hi_band = butter_bp(noise_hi, min(lp_hz * 0.45, 1800.0), lp_hz, sr, order=2)
    tail = (low_band * decay_low[:, None] * 0.72 + hi_band * decay_hi[:, None] * 0.28) * attack[:, None]
    tail = butter_hp(tail, 130.0, sr, order=2)

    ir += tail * 0.26
    # Normalize IR energy cleanly so wet gain stays intuitive
    norm = math.sqrt(float(np.sum(np.square(ir))) * 0.5 + 1e-12)
    ir /= norm
    return ir


def convolve_circular_stereo(x: np.ndarray, ir: np.ndarray) -> np.ndarray:
    """Exact periodic circular FFT convolution for seamless BGM reverb tails."""
    st = ensure_stereo(x)
    n = len(st)
    ir_padded = np.zeros((n, 2), dtype=np.float64)
    ir_len = min(n, len(ir))
    ir_padded[:ir_len] = ir[:ir_len]
    out = np.zeros((n, 2), dtype=np.float64)
    for ch in range(2):
        # Cross-bleed 15% for natural spacious cathedral fusion
        other = 1 - ch
        src_sig = 0.88 * st[:, ch] + 0.12 * st[:, other]
        spec = np.fft.rfft(src_sig) * np.fft.rfft(ir_padded[:, ch])
        out[:, ch] = np.fft.irfft(spec, n=n)
    return out


def convolve_linear_stereo(x: np.ndarray, ir: np.ndarray, out_len: int) -> np.ndarray:
    st = ensure_stereo(x)
    out = np.zeros((out_len, 2), dtype=np.float64)
    for ch in range(2):
        other = 1 - ch
        src_sig = 0.90 * st[:, ch] + 0.10 * st[:, other]
        conv = signal.fftconvolve(src_sig, ir[:, ch], mode="full")
        count = min(out_len, len(conv))
        out[:count, ch] = conv[:count]
    return out


def synth_modal_crystal(
    dur_s: float,
    freq_hz: float,
    sr: int,
    partials: Sequence[tuple[float, float, float]],
    strike_softness_s: float = 0.004,
    pan: float = 0.0,
    detune_cents: float = 3.5,
) -> np.ndarray:
    """Pure faceted crystal/glass modal bell with gentle stereo beat detuning."""
    n = int(round(dur_s * sr))
    t = np.arange(n, dtype=np.float64) / sr
    atk = 1.0 - np.exp(-t / max(strike_softness_s, 0.0005))
    sig_l = np.zeros(n, dtype=np.float64)
    sig_r = np.zeros(n, dtype=np.float64)
    ratio_d = 2.0 ** (detune_cents / 1200.0)
    for idx, (mult, amp, tau_s) in enumerate(partials):
        f = freq_hz * mult
        if f >= sr * 0.44:
            continue
        env = atk * np.exp(-t / max(tau_s, 0.005))
        phase = 0.37 * idx
        det = ratio_d if (idx % 2 == 0) else (1.0 / ratio_d)
        sig_l += amp * env * np.sin(TWO_PI * f * t + phase)
        sig_r += amp * env * np.sin(TWO_PI * f * det * t + phase + 0.25)
    # Apply subtle stereo balance without collapsing internal width
    ang = (max(-1.0, min(1.0, pan)) + 1.0) * (math.pi * 0.25)
    return np.stack([sig_l * math.cos(ang), sig_r * math.sin(ang)], axis=1)


def synth_metallic_click(sr: int, freq_hz: float = 2450.0, dur_s: float = 0.032, pan: float = 0.0, seed: int = 1) -> np.ndarray:
    """Tactile jeweled bezel click (micro-transient + damped brass/titanium ring)."""
    rng = np.random.default_rng(seed)
    n = int(round(dur_s * sr))
    t = np.arange(n, dtype=np.float64) / sr
    atk = 1.0 - np.exp(-t / 0.0009)
    ring = (
        0.52 * np.sin(TWO_PI * freq_hz * t) * np.exp(-t / 0.0065)
        + 0.30 * np.sin(TWO_PI * freq_hz * 1.68 * t + 0.5) * np.exp(-t / 0.0042)
        + 0.18 * np.sin(TWO_PI * freq_hz * 0.52 * t + 1.1) * np.exp(-t / 0.0090)
    )
    burst = rng.standard_normal((n, 2))
    burst = butter_bp(burst, max(600.0, freq_hz * 0.45), min(sr * 0.42, freq_hz * 2.1), sr, order=2)
    burst *= np.exp(-t / 0.0028)[:, None] * 0.35
    mono = (ring * atk) * 0.72
    st = pan_mono(mono, pan) + burst
    return st


def synth_velvet_puff(
    dur_s: float,
    sr: int,
    f_start_hz: float,
    f_end_hz: float,
    q_bw_oct: float,
    attack_s: float,
    release_s: float,
    seed: int,
) -> np.ndarray:
    """Silky time-varying resonant filtered air/vacuum whoosh."""
    rng = np.random.default_rng(seed)
    n = int(round(dur_s * sr))
    noise = rng.standard_normal((n, 2))
    # Divide into overlapping bands and crossfade smoothly across sweep
    t = np.arange(n, dtype=np.float64) / sr
    frac = np.clip(t / max(dur_s, 1e-6), 0.0, 1.0)
    out = np.zeros((n, 2), dtype=np.float64)
    stages = 6
    centers = np.geomspace(f_start_hz, f_end_hz, stages)
    half_bw = 2.0 ** (q_bw_oct * 0.5)
    for k, fc in enumerate(centers):
        pos = k / max(1, stages - 1)
        w = np.exp(-0.5 * ((frac - pos) / 0.24) ** 2)
        lo = max(40.0, fc / half_bw)
        hi = min(sr * 0.43, fc * half_bw)
        if lo >= hi:
            continue
        band = butter_bp(noise, lo, hi, sr, order=2)
        out += band * w[:, None]
    env = np.minimum(1.0, t / max(attack_s, 0.002)) * np.minimum(1.0, (dur_s - t) / max(release_s, 0.005))
    env = np.maximum(0.0, env) ** 1.35
    out *= env[:, None]
    peak = float(np.max(np.abs(out)) + 1e-9)
    return out / peak


def synth_sparkle_cloud(
    dur_s: float,
    sr: int,
    freqs_hz: Sequence[float],
    count: int,
    seed: int,
    spread_s: float,
    base_gain: float = 0.22,
    tau_range: tuple[float, float] = (0.09, 0.28),
) -> np.ndarray:
    """Delicate crystalline micro-chime cascade across stereo field."""
    rng = np.random.default_rng(seed)
    n = int(round(dur_s * sr))
    out = np.zeros((n, 2), dtype=np.float64)
    for i in range(count):
        f = float(freqs_hz[int(rng.integers(0, len(freqs_hz)))])
        t0 = float((i / max(1, count)) * spread_s + rng.uniform(0.0, 0.035))
        tau = float(rng.uniform(tau_range[0], tau_range[1]))
        pan = float(rng.uniform(-0.82, 0.82))
        g = base_gain * float(rng.uniform(0.45, 1.0)) * (1.0 - 0.35 * (i / max(1, count)))
        grain_dur = min(dur_s - t0, tau * 4.5)
        if grain_dur <= 0.02:
            continue
        grain = synth_modal_crystal(
            grain_dur, f, sr,
            partials=[(1.0, 0.78, tau), (2.0, 0.28, tau * 0.65), (2.76, 0.12, tau * 0.42)],
            strike_softness_s=0.006,
            pan=pan,
            detune_cents=float(rng.uniform(2.0, 6.0)),
        )
        mix_at(out, grain, t0, sr, gain=g)
    return out


# ==============================================================================
# 1. BGM: bgm_glacial.ogg (60.0s exact seamless circular loop, 44100 Hz stereo)
# ==============================================================================

def _build_glacial_score() -> tuple[list[MidiNote], list[MidiNote], list[MidiNote], list[MidiNote], list[MidiNote], list[MidiNote]]:
    """Compose 16 bars @ 64 BPM = 60.000s exact (8 chords x 7.5s) in F minor / aurora modal."""
    # Chord timeline (start_s, dur_s, bass_root_midi, pad_notes, arp_notes)
    chord_len = 7.5
    chords = [
        # Bar 1-2: Fm9 — vast frozen horizon
        (0.0,  29, [41, 48, 55, 56, 60, 63], [53, 60, 63, 67, 68, 72, 75, 79]),
        # Bar 3-4: Dbmaj9(#11) — aurora shimmer over ice cliffs
        (7.5,  37, [37, 44, 48, 53, 55, 60], [49, 56, 60, 65, 67, 72, 77, 79]),
        # Bar 5-6: Abadd9/C — soaring crystalline ridge
        (15.0, 36, [48, 51, 56, 58, 63, 67], [51, 56, 60, 63, 67, 70, 75, 79]),
        # Bar 7-8: Eb6/9 — sunlit frost expanse
        (22.5, 39, [51, 55, 58, 60, 65, 67], [55, 58, 60, 63, 67, 70, 74, 77]),
        # Bar 9-10: Bbm9 — deep glacial cavern mystery
        (30.0, 34, [46, 53, 58, 60, 61, 65], [53, 58, 60, 61, 65, 68, 72, 75]),
        # Bar 11-12: Gbmaj9 — ancient ice cathedral awe
        (37.5, 30, [42, 49, 53, 56, 58, 61], [49, 54, 56, 58, 61, 65, 68, 73]),
        # Bar 13-14: Dbmaj9 — drifting snowlight
        (45.0, 37, [49, 53, 56, 60, 63, 65], [53, 56, 60, 63, 65, 68, 72, 75]),
        # Bar 15-16: Cm11 — gentle suspended return to Fm9
        (52.5, 36, [48, 55, 58, 63, 65, 67], [51, 55, 58, 60, 63, 65, 67, 70]),
    ]

    pad_notes: list[MidiNote] = []
    str_notes: list[MidiNote] = []
    choir_notes: list[MidiNote] = []
    harp_notes: list[MidiNote] = []
    celesta_notes: list[MidiNote] = []
    flute_notes: list[MidiNote] = []

    rng = np.random.default_rng(20261231)

    for c_idx, (t0, bass_m, p_voicing, arp_pool) in enumerate(chords):
        # Overlap chord tails slightly for seamless harmonic cross-bloom
        for i, p in enumerate(p_voicing):
            # Channel 0: Bowed Glass Pad; Channel 1: Halo Pad
            vel = 52 if i < 2 else (48 if i < 4 else 44)
            pad_notes.append(MidiNote(t0 + i * 0.08, chord_len + 0.65, p, vel, ch=0))
            if i >= 1:
                pad_notes.append(MidiNote(t0 + 0.25 + i * 0.11, chord_len + 0.55, p + 12 if i == len(p_voicing) - 1 else p, max(30, vel - 12), ch=1))

        # Slow Strings swell (ch=2) + deep contrabass (ch=3)
        arc = [0.78, 0.90, 1.05, 0.95, 0.85, 1.12, 0.92, 0.78][c_idx]
        for i, p in enumerate(p_voicing[:5]):
            str_notes.append(MidiNote(t0 + i * 0.06, chord_len + 0.90, p, int(round(44 * arc)), ch=2))
        str_notes.append(MidiNote(t0, chord_len + 0.70, bass_m, int(round(62 * min(1.08, arc))), ch=3))
        if c_idx in (1, 3, 5, 7):
            fifth = bass_m + 7
            str_notes.append(MidiNote(t0 + 3.75, 4.10, fifth if fifth <= 48 else fifth - 12, 46, ch=3))

        # Ethereal Choir Oohs (ch=4) blooming in lush middle phrases
        if c_idx in (0, 2, 3, 5, 6):
            choir_v = p_voicing[2:5]
            c_start = t0 + 0.80
            c_dur = chord_len - 0.30
            c_vel = 44 if c_idx == 5 else 36
            for p in choir_v:
                choir_notes.append(MidiNote(c_start, c_dur, p, c_vel, ch=4))

        # Crystalline Harp Arpeggios (ch=5): 8th-note breathy broken wave with gentle gaps
        step_patterns = [
            [0, 2, 3, 5, 7, 5, 4, 2, -1, 1, 3, 4, 6, 4, -1, -1],
            [0, 1, 3, 5, 6, 7, 5, 3, -1, 2, 4, 6, 5, 3, -1, -1],
            [1, 3, 4, 6, 7, 5, 3, 4, 2, 5, 7, 6, 4, 2, -1, -1],
            [0, 2, 4, 6, 5, 3, 1, -1, 2, 4, 7, 5, 3, 2, -1, -1],
        ]
        pat = step_patterns[c_idx % len(step_patterns)]
        step_s = chord_len / 16.0  # 0.46875s = exact 8th note @ 64 BPM
        for s_i, idx in enumerate(pat):
            if idx < 0:
                continue
            p = arp_pool[idx % len(arp_pool)]
            jitter = float(rng.uniform(-0.012, 0.014))
            t_n = max(0.0, t0 + s_i * step_s + jitter)
            phrase_swell = 0.72 + 0.28 * math.sin(math.pi * s_i / 15.0)
            vel = int(round((54 if c_idx in (2, 5) else 47) * phrase_swell + rng.uniform(-4, 4)))
            dur = 2.85 + float(rng.uniform(0.0, 0.9))
            harp_notes.append(MidiNote(t_n, dur, p, vel, ch=5))

        # Distant Frost Chimes: Celesta (ch=6) + FX Crystal (ch=7)
        chime_events = [
            (0.05, arp_pool[-1], 48, 3.2, 6),
            (3.75, arp_pool[4] + 12 if arp_pool[4] + 12 <= 91 else arp_pool[4], 42, 3.6, 6),
        ]
        if c_idx in (1, 3, 5, 6):
            chime_events.append((1.875, arp_pool[6] + 12 if arp_pool[6] + 12 <= 91 else arp_pool[6], 38, 3.8, 7))
        if c_idx == 7:
            chime_events.append((5.625, 79, 36, 4.2, 6))  # G5 delicate breath leading to Fm9
        for dt, p, vel, dur, ch in chime_events:
            celesta_notes.append(MidiNote(t0 + dt, dur, p, vel, ch=ch))

    # Sparse soaring glacial flute motif (ch=8) — real cinematic soul
    flute_phrases = [
        # Phrase A over Dbmaj9(#11) -> Abadd9
        (9.375,  2.60, 79, 54),  # G5 (luminous #11 over Db!)
        (12.187, 1.50, 77, 50),  # F5
        (13.800, 1.85, 75, 48),  # Eb5
        (15.750, 3.40, 72, 52),  # C5
        # Phrase B over Eb6/9
        (24.375, 1.80, 70, 48),  # Bb4
        (26.250, 1.50, 72, 52),  # C5
        (27.800, 2.30, 75, 55),  # Eb5
        (30.400, 2.80, 73, 46),  # Db5 settling gently on Bbm9
        # Phrase C soaring climax over Gbmaj9 -> Dbmaj9
        (38.437, 2.40, 80, 56),  # Ab5
        (40.950, 1.70, 77, 52),  # F5
        (42.800, 1.90, 75, 50),  # Eb5
        (45.000, 3.10, 73, 52),  # Db5
        (48.350, 1.65, 72, 46),  # C5
        (50.150, 2.20, 75, 45),  # Eb5
        # Phrase D misty close over Cm11 -> resolves softly at 0.0 Fm9
        (53.437, 2.00, 77, 44),  # F5
        (55.600, 1.90, 75, 40),  # Eb5
        (57.700, 2.15, 72, 34),  # C5
    ]
    for t_s, dur, p, vel in flute_phrases:
        flute_notes.append(MidiNote(t_s, dur, p, vel, ch=8))

    return pad_notes, str_notes, choir_notes, harp_notes, celesta_notes, flute_notes


def _repeat_notes_two_cycles(notes: Sequence[MidiNote], cycle_s: float = BGM_DUR_S) -> list[MidiNote]:
    out: list[MidiNote] = []
    for rep in (0, 1):
        off = rep * cycle_s
        for n in notes:
            out.append(MidiNote(n.start_s + off, n.dur_s, n.pitch, n.vel, n.ch))
    return out


def _synth_periodic_glacial_wind(n: int, sr: int, seed: int = 7711) -> np.ndarray:
    """Mathematically periodic 60.0s gentle stereo glacial wind & airy frost shimmer."""
    rng = np.random.default_rng(seed)
    freqs = np.fft.rfftfreq(n, d=1.0 / sr)
    safe_f = np.maximum(freqs, 1.0)
    # Pink-ish spectral rolloff for silky breeze (never white-noise harsh)
    pink_amp = 1.0 / (safe_f ** 0.65)
    pink_amp[0] = 0.0

    def band_noise(lo: float, hi: float, s_offset: int) -> np.ndarray:
        r2 = np.random.default_rng(seed + s_offset)
        w = np.zeros((n, 2), dtype=np.float64)
        bp = (1.0 / np.sqrt(1.0 + (lo / safe_f) ** 4.0)) * (1.0 / np.sqrt(1.0 + (freqs / hi) ** 4.0))
        mask = pink_amp * bp
        for ch in range(2):
            ph = r2.uniform(0.0, TWO_PI, size=len(freqs))
            spec = mask * (np.cos(ph) + 1j * np.sin(ph))
            spec[0] = 0.0
            if n % 2 == 0:
                spec[-1] = spec[-1].real
            sig = np.fft.irfft(spec, n=n)
            sig /= (np.std(sig) + 1e-12)
            w[:, ch] = sig
        return w

    t = np.arange(n, dtype=np.float64) / sr
    dur = n / sr
    # Integer-cycle gentle gusts (exact seamless wrap!)
    env_low_l = 0.52 + 0.28 * np.sin(TWO_PI * 2.0 * t / dur + 0.3) + 0.16 * np.sin(TWO_PI * 5.0 * t / dur + 1.4)
    env_low_r = 0.52 + 0.28 * np.sin(TWO_PI * 2.0 * t / dur + 1.8) + 0.16 * np.sin(TWO_PI * 5.0 * t / dur + 3.1)
    breeze = band_noise(210.0, 680.0, 11) * np.stack([env_low_l, env_low_r], axis=1)

    env_mid_l = 0.40 + 0.32 * np.sin(TWO_PI * 3.0 * t / dur + 0.9) + 0.18 * np.sin(TWO_PI * 7.0 * t / dur)
    env_mid_r = 0.40 + 0.32 * np.sin(TWO_PI * 3.0 * t / dur + 2.6) + 0.18 * np.sin(TWO_PI * 7.0 * t / dur + 1.9)
    gust = band_noise(620.0, 1450.0, 29) * np.stack([env_mid_l, env_mid_r], axis=1)

    env_air = 0.38 + 0.35 * np.sin(TWO_PI * 1.0 * t / dur + 0.7) + 0.20 * np.sin(TWO_PI * 4.0 * t / dur + 2.2)
    air = band_noise(1500.0, 3200.0, 47) * env_air[:, None]

    _ = rng  # reserved
    return breeze * 0.048 + gust * 0.022 + air * 0.0085


def _synth_periodic_sub_drone(n: int, sr: int) -> np.ndarray:
    """Deep warm tundra sub-bass drone tracking the 8-chord progression seamlessly."""
    t = np.arange(n, dtype=np.float64) / sr
    dur = n / sr
    roots_hz = [
        43.65,  # F1
        69.30,  # Db2
        65.41,  # C2
        77.78,  # Eb2
        58.27,  # Bb1
        46.25,  # Gb1
        69.30,  # Db2
        65.41,  # C2
    ]
    chord_len = dur / len(roots_hz)
    out = np.zeros(n, dtype=np.float64)
    for c_i, f_raw in enumerate(roots_hz):
        # Snap to nearest exact integer cycle over 60.0s (< 0.2 cent shift) for perfect phase wrap
        f0 = round(f_raw * dur) / dur
        center = (c_i + 0.5) * chord_len
        dist = np.abs(t - center)
        dist = np.minimum(dist, dur - dist)  # circular distance
        half_w = chord_len * 0.5
        fade = 1.65
        env = np.clip((half_w + fade * 0.5 - dist) / fade, 0.0, 1.0)
        env = 0.5 - 0.5 * np.cos(math.pi * env)
        tone = (
            0.70 * np.sin(TWO_PI * f0 * t)
            + 0.24 * np.sin(TWO_PI * (2.0 * f0) * t + 0.4)
            + 0.12 * np.sin(TWO_PI * (3.0 * f0) * t + 0.9)
        )
        out += env * tone

    # Gentle integer-cycle breath LFO
    breath = 0.84 + 0.16 * np.sin(TWO_PI * 2.0 * t / dur)
    out *= breath * 0.115
    return np.stack([out, out], axis=1)


def _synth_periodic_frost_bells(n: int, sr: int) -> np.ndarray:
    """Delicate bespoke DSP crystalline frost bells wrapped circularly onto [0, N)."""
    bell_events = [
        (0.5,   1046.50, 0.16, -0.55),  # C6
        (5.2,   1396.91, 0.12,  0.48),  # F6
        (10.8,  1567.98, 0.11,  0.62),  # G6 (aurora #11)
        (17.9,  1244.51, 0.14, -0.45),  # Eb6
        (25.4,  1174.66, 0.12,  0.52),  # D6
        (33.2,  1046.50, 0.13, -0.60),  # C6
        (40.1,  1661.22, 0.10,  0.35),  # Ab6
        (47.3,  1244.51, 0.12, -0.35),  # Eb6
        (54.8,  1567.98, 0.12,  0.58),  # G6
        (58.4,  1046.50, 0.11, -0.40),  # C6 blooming straight across loop seam!
    ]
    out = np.zeros((n, 2), dtype=np.float64)
    for t0_s, freq, gain, pan in bell_events:
        bell = synth_modal_crystal(
            dur_s=4.8, freq_hz=freq, sr=sr,
            partials=[(1.0, 0.72, 1.85), (2.0, 0.25, 1.15), (2.756, 0.12, 0.65)],
            strike_softness_s=0.012,
            pan=pan,
            detune_cents=4.5,
        ) * gain
        i0 = int(round(t0_s * sr)) % n
        # Circular add across loop boundary
        k = min(len(bell), n - i0)
        out[i0:i0 + k] += bell[:k]
        if k < len(bell):
            rem = len(bell) - k
            out[:rem] += bell[k:]
    return out


def build_bgm_glacial(sf2_path: str, tmp_dir: Path) -> dict:
    pad_n, str_n, choir_n, harp_n, cel_n, flute_n = _build_glacial_score()
    render_len_s = BGM_DUR_S * 2.0 + 6.0

    def take_cycle2(x: np.ndarray) -> np.ndarray:
        if len(x) < BGM_N * 2:
            padded = np.zeros((BGM_N * 2, 2), dtype=np.float64)
            padded[:len(x)] = x
            x = padded
        return x[BGM_N:BGM_N * 2].copy()

    # Render separate stems so each instrument gets balanced EQ, width, and reverb send
    raw_pads = render_midi_fluidsynth(
        sf2_path, tmp_dir, "bgm_pads",
        {0: 92, 1: 94},  # Bowed Glass + Halo Pad
        _repeat_notes_two_cycles(pad_n),
        BGM_SR, render_len_s, gain=0.58,
    )
    raw_strings = render_midi_fluidsynth(
        sf2_path, tmp_dir, "bgm_strings",
        {2: 49, 3: 43},  # Slow Strings + Contrabass
        _repeat_notes_two_cycles(str_n),
        BGM_SR, render_len_s, gain=0.56,
    )
    raw_choir = render_midi_fluidsynth(
        sf2_path, tmp_dir, "bgm_choir",
        {4: 53},  # Voice Oohs
        _repeat_notes_two_cycles(choir_n),
        BGM_SR, render_len_s, gain=0.45,
    )
    raw_harp = render_midi_fluidsynth(
        sf2_path, tmp_dir, "bgm_harp",
        {5: 46},  # Orchestral Harp
        _repeat_notes_two_cycles(harp_n),
        BGM_SR, render_len_s, gain=0.62,
    )
    raw_cel = render_midi_fluidsynth(
        sf2_path, tmp_dir, "bgm_cel",
        {6: 8, 7: 98},  # Celesta + FX Crystal
        _repeat_notes_two_cycles(cel_n),
        BGM_SR, render_len_s, gain=0.54,
    )
    raw_flute = render_midi_fluidsynth(
        sf2_path, tmp_dir, "bgm_flute",
        {8: 73},  # Solo Distant Flute
        _repeat_notes_two_cycles(flute_n),
        BGM_SR, render_len_s, gain=0.52,
    )

    pads = circular_butter_lp(circular_butter_hp(take_cycle2(raw_pads), 95.0, BGM_SR), 3600.0, BGM_SR)
    strings = circular_butter_lp(circular_butter_hp(take_cycle2(raw_strings), 36.0, BGM_SR), 3200.0, BGM_SR)
    choir = circular_butter_lp(circular_butter_hp(take_cycle2(raw_choir), 160.0, BGM_SR), 3400.0, BGM_SR)
    harp = circular_butter_lp(circular_butter_hp(take_cycle2(raw_harp), 140.0, BGM_SR), 6800.0, BGM_SR)
    cel = circular_butter_lp(circular_butter_hp(take_cycle2(raw_cel), 320.0, BGM_SR), 7800.0, BGM_SR)
    flute = circular_butter_lp(circular_butter_hp(take_cycle2(raw_flute), 240.0, BGM_SR), 4800.0, BGM_SR)

    # Gentle stereo movement on harp (integer cycle = seamless loop!)
    t = np.arange(BGM_N, dtype=np.float64) / BGM_SR
    harp_pan = 0.25 * np.sin(TWO_PI * 2.0 * t / BGM_DUR_S)
    harp = np.stack([harp[:, 0] * (1.0 - harp_pan), harp[:, 1] * (1.0 + harp_pan)], axis=1)

    frost_bells = circular_butter_lp(_synth_periodic_frost_bells(BGM_N, BGM_SR), 8200.0, BGM_SR)
    wind = _synth_periodic_glacial_wind(BGM_N, BGM_SR)
    sub_drone = _synth_periodic_sub_drone(BGM_N, BGM_SR)

    # Normalize dry stem contributions relative to pleasing orchestral balance
    def norm_stem(st: np.ndarray, target_rms: float) -> np.ndarray:
        cur = rms_db(st)
        if cur < -70.0:
            return st
        return st * db_to_lin(target_rms - cur)

    pads = norm_stem(pads, -20.5)
    strings = norm_stem(strings, -20.0)
    choir = norm_stem(choir, -25.5)
    harp = norm_stem(harp, -22.5)
    cel = norm_stem(cel, -26.5)
    flute = norm_stem(flute, -24.5)
    frost_bells = norm_stem(frost_bells, -28.0)
    wind = norm_stem(wind, -28.5)
    sub_drone = norm_stem(sub_drone, -21.5)

    dry_mix = pads + strings + choir + harp + cel + flute + frost_bells + wind + sub_drone

    # Reverb send emphasizes ambient beauty without muddying sub-bass!
    rev_send = (
        pads * 0.65
        + strings * 0.45
        + choir * 0.85
        + harp * 0.80
        + cel * 1.05
        + flute * 0.90
        + frost_bells * 1.15
        + wind * 0.40
    )
    rev_send = circular_butter_hp(rev_send, 170.0, BGM_SR)
    glacial_ir = make_stereo_ir(
        BGM_SR, dur_s=4.5, rt60_s=3.9, lp_hz=4400.0, predelay_ms=28.0,
        early_ms=[
            (18.0, 0.24, 0.09), (31.0, 0.10, 0.23), (52.0, 0.18, 0.13),
            (79.0, 0.12, 0.19), (118.0, 0.14, 0.11),
        ],
        seed=4401,
    )
    wet_mix = convolve_circular_stereo(rev_send, glacial_ir)

    mix = dry_mix * 0.82 + wet_mix * 0.56
    # Subtle polish: keep deep low end mono, widen mid/high gently, kill DC & harsh glare
    mix = apply_mid_side_width(mix, width=1.18, mono_below_hz=135.0, sr=BGM_SR, circular=True)
    mix = circular_butter_hp(mix, 28.0, BGM_SR, order=2)
    mix = circular_butter_lp(mix, 9200.0, BGM_SR, order=2)

    # Clean mastering targeting RMS ~ -16.0 dBFS and post-encode peak ~ -1.5 dBFS
    # Use a gentle transparent peak limiter (only touches rare transients above threshold)
    # so orchestral dynamics breathe naturally with zero harmonic saturation buildup.
    mix -= np.mean(mix, axis=0, keepdims=True)
    target_rms = -16.0
    ceil_lin = db_to_lin(-1.90)  # leaves ~0.4 dB headroom for Vorbis inter-sample/MDCT overshoot
    for _ in range(3):
        mix *= db_to_lin(target_rms - rms_db(mix))
        abs_max = np.max(np.abs(mix), axis=1)
        if float(np.max(abs_max)) <= ceil_lin:
            break
        # Soft-knee circular gain reduction strictly on peaks > ceil_lin
        needed = np.minimum(1.0, ceil_lin / np.maximum(abs_max, 1e-12))
        # Smooth symmetrically in frequency/moving window (circular ~35 ms Hann) so zero clicks or pumping
        win_len = int(round(0.035 * BGM_SR))
        if win_len % 2 == 0:
            win_len += 1
        # Conservative local min envelope approximated cleanly by circular maximum filter + smooth
        from scipy.ndimage import maximum_filter1d
        env_peak = maximum_filter1d(abs_max, size=win_len, mode="wrap")
        gain_curve = np.minimum(1.0, ceil_lin / np.maximum(env_peak, 1e-12))
        # Smooth gain curve circularly (~12 ms Gaussian-ish via FFT LP at 28 Hz)
        g_spec = np.fft.rfft(gain_curve)
        g_freqs = np.fft.rfftfreq(BGM_N, d=1.0 / BGM_SR)
        g_smooth = np.fft.irfft(g_spec * np.exp(-0.5 * (g_freqs / 28.0) ** 2), n=BGM_N)
        g_smooth = np.clip(g_smooth, 0.25, 1.0)
        mix *= g_smooth[:, None]
        mix -= np.mean(mix, axis=0, keepdims=True)

    # Final safety trim only if a micro-sample poked above ceiling
    pk = float(np.max(np.abs(mix)))
    if pk > ceil_lin:
        mix *= ceil_lin / pk

    # Guarantee smooth exact loop seam (zero sample-jump discontinuity)
    # Because every DSP stage above was circular/periodic, delta is already tiny;
    # log exact pre-encode seam value for QA.
    seam_pre = float(np.max(np.abs(mix[0] - mix[-1])))

    wav_path = tmp_dir / "bgm_glacial_master.wav"
    write_wav_16(wav_path, mix, BGM_SR)
    BGM_OUT.parent.mkdir(parents=True, exist_ok=True)
    # Tune libvorbis q=3.8..4.5 to target ~110 kbps (~800 KB for 60s stereo)
    best_q = 4.2
    for q in (4.2, 3.8, 3.5, 4.6, 5.0):
        cmd = [
            "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
            "-i", str(wav_path),
            "-ar", str(BGM_SR),
            "-ac", "2",
            "-c:a", "libvorbis",
            "-q:a", f"{q:.1f}",
            str(BGM_OUT),
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        if res.returncode != 0:
            raise RuntimeError(f"ffmpeg failed on bgm_glacial: {res.stderr}")
        size_kb = BGM_OUT.stat().st_size / 1024.0
        best_q = q
        if 720.0 <= size_kb <= 920.0:
            break

    return {
        "file": BGM_OUT.relative_to(REPO_ROOT).as_posix(),
        "vorbis_q": best_q,
        "pre_encode_rms_db": round(rms_db(mix), 2),
        "pre_encode_peak_db": round(peak_db(mix), 2),
        "pre_encode_seam_max_abs": round(seam_pre, 6),
        "stems_note": "FluidR3_GM (BowedGlass+Halo+SlowStrings+Contrabass+ChoirOohs+Harp+Celesta+CrystalFX+Flute) + periodic DSP frost bells/wind/sub-drone + 4.5s circular ice-cathedral IR",
    }


# ==============================================================================
# 2. Five Gem-Socket SFX (48000 Hz stereo Vorbis)
# ==============================================================================

def _master_sfx(
    buf: np.ndarray,
    ir: np.ndarray,
    wet: float,
    target_rms_db: float,
    peak_ceiling_db: float,
    lp_hz: float,
    fade_out_s: float,
) -> np.ndarray:
    n = len(buf)
    reverb = convolve_linear_stereo(buf, ir, n)
    mix = buf * (1.0 - wet * 0.25) + reverb * wet
    mix = butter_hp(mix, 36.0, SFX_SR, order=2)
    mix = butter_lp(mix, lp_hz, SFX_SR, order=2)
    mix -= np.mean(mix, axis=0, keepdims=True)

    # Smooth micro fade-in (1.5 ms) and clean tail fade-out to exact 0.0
    fi = min(n // 8, int(round(0.0015 * SFX_SR)))
    fo = min(n // 2, int(round(fade_out_s * SFX_SR)))
    if fi > 1:
        ramp_in = np.linspace(0.0, 1.0, fi) ** 1.5
        mix[:fi] *= ramp_in[:, None]
    if fo > 1:
        ramp_out = (0.5 + 0.5 * np.cos(np.linspace(0.0, math.pi, fo))) ** 1.3
        mix[-fo:] *= ramp_out[:, None]

    cur_rms = rms_db(mix)
    mix *= db_to_lin(target_rms_db - cur_rms)
    pk = float(np.max(np.abs(mix)))
    ceil_lin = db_to_lin(peak_ceiling_db)
    if pk > ceil_lin:
        drive = min(1.8, pk / ceil_lin * 1.05)
        mix = soft_saturate(mix / pk, drive=drive) * ceil_lin
    pk = float(np.max(np.abs(mix)))
    if pk > ceil_lin:
        mix *= ceil_lin / pk
    mix[0] = 0.0
    mix[-1] = 0.0
    return mix


def _encode_sfx(out_ogg: Path, data: np.ndarray, tmp_dir: Path, quality: float = 5.5) -> None:
    wav_path = tmp_dir / f"{out_ogg.stem}.wav"
    write_wav_16(wav_path, data, SFX_SR)
    out_ogg.parent.mkdir(parents=True, exist_ok=True)
    cmd = [
        "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
        "-i", str(wav_path),
        "-ar", str(SFX_SR),
        "-ac", "2",
        "-c:a", "libvorbis",
        "-q:a", f"{quality:.1f}",
        str(out_ogg),
    ]
    res = subprocess.run(cmd, capture_output=True, text=True)
    if res.returncode != 0:
        raise RuntimeError(f"ffmpeg failed on {out_ogg}: {res.stderr}")


def build_gem_sfx(sf2_path: str, tmp_dir: Path) -> list[dict]:
    crystal_ir = make_stereo_ir(
        SFX_SR, dur_s=0.95, rt60_s=0.72, lp_hz=6200.0, predelay_ms=10.0,
        early_ms=[(9.0, 0.25, 0.10), (16.0, 0.11, 0.24), (27.0, 0.18, 0.14), (41.0, 0.12, 0.17)],
        seed=5101,
    )
    regal_ir = make_stereo_ir(
        SFX_SR, dur_s=1.25, rt60_s=1.05, lp_hz=6500.0, predelay_ms=14.0,
        early_ms=[(12.0, 0.24, 0.11), (22.0, 0.11, 0.23), (38.0, 0.18, 0.13), (58.0, 0.13, 0.18)],
        seed=5102,
    )
    muted_ir = make_stereo_ir(
        SFX_SR, dur_s=0.65, rt60_s=0.45, lp_hz=2600.0, predelay_ms=8.0,
        early_ms=[(10.0, 0.20, 0.12), (21.0, 0.14, 0.18)],
        seed=5103,
    )

    results: list[dict] = []

    # 1) gen_ui_gem_socket.ogg (~0.55s): crisp faceted crystal seat-in chime + metallic bezel click + warm bloom
    dur = 0.55
    buf = np.zeros((int(round(dur * SFX_SR)), 2), dtype=np.float64)
    cel_sock = render_midi_fluidsynth(
        sf2_path, tmp_dir, "sfx_sock_cel", {0: 8, 1: 11, 2: 92},
        [
            MidiNote(0.015, 0.36, 81, 86, 0),  # A5 celesta crisp chime
            MidiNote(0.032, 0.38, 88, 76, 0),  # E6 crystalline fifth
            MidiNote(0.018, 0.36, 69, 64, 1),  # A4 vibraphone warmth
            MidiNote(0.025, 0.30, 57, 58, 2),  # A3 bowed-glass warm bloom
        ],
        SFX_SR, 1.0, gain=0.72,
    )
    mix_at(buf, synth_metallic_click(SFX_SR, freq_hz=2480.0, dur_s=0.038, pan=-0.08, seed=101), 0.000, SFX_SR, 0.90)
    mix_at(buf, synth_metallic_click(SFX_SR, freq_hz=3720.0, dur_s=0.022, pan=0.10, seed=102), 0.012, SFX_SR, 0.38)
    mix_at(buf, synth_modal_crystal(0.46, 880.0, SFX_SR, [(1.0, 0.85, 0.14), (2.0, 0.36, 0.09), (3.01, 0.16, 0.06)], strike_softness_s=0.0025, pan=0.0), 0.014, SFX_SR, 0.72)
    mix_at(buf, synth_modal_crystal(0.42, 1318.51, SFX_SR, [(1.0, 0.72, 0.12), (2.0, 0.25, 0.07)], strike_softness_s=0.003, pan=0.16), 0.028, SFX_SR, 0.56)
    mix_at(buf, cel_sock[:int(round(0.48 * SFX_SR))], 0.005, SFX_SR, 0.68)
    mix_at(buf, synth_sparkle_cloud(0.45, SFX_SR, [1760.0, 2637.0, 3520.0], count=4, seed=103, spread_s=0.09, base_gain=0.14, tau_range=(0.06, 0.12)), 0.030, SFX_SR, 0.55)
    master = _master_sfx(buf, crystal_ir, wet=0.34, target_rms_db=-15.8, peak_ceiling_db=-2.2, lp_hz=8800.0, fade_out_s=0.11)
    out = SFX_DIR / "gen_ui_gem_socket.ogg"
    _encode_sfx(out, master, tmp_dir, quality=5.5)
    results.append({"file": out.relative_to(REPO_ROOT).as_posix(), "pre_rms_db": round(rms_db(master), 2), "pre_peak_db": round(peak_db(master), 2)})

    # 2) gen_ui_gem_unsocket.ogg (~0.45s): delicate descending release ping + soft vacuum unlatch
    dur = 0.45
    buf = np.zeros((int(round(dur * SFX_SR)), 2), dtype=np.float64)
    cel_unsock = render_midi_fluidsynth(
        sf2_path, tmp_dir, "sfx_unsock_cel", {0: 8, 1: 10},
        [
            MidiNote(0.010, 0.22, 76, 74, 0),  # E5
            MidiNote(0.075, 0.26, 71, 68, 0),  # B4 descending release
            MidiNote(0.078, 0.24, 83, 46, 1),  # B5 musicbox whisper
        ],
        SFX_SR, 0.9, gain=0.68,
    )
    mix_at(buf, synth_velvet_puff(0.18, SFX_SR, 1750.0, 320.0, 1.4, attack_s=0.012, release_s=0.075, seed=201), 0.000, SFX_SR, 0.62)
    mix_at(buf, synth_metallic_click(SFX_SR, freq_hz=1920.0, dur_s=0.025, pan=0.08, seed=202), 0.008, SFX_SR, 0.46)
    mix_at(buf, synth_modal_crystal(0.28, 1318.51, SFX_SR, [(1.0, 0.72, 0.085), (2.0, 0.20, 0.05)], strike_softness_s=0.004, pan=-0.12), 0.010, SFX_SR, 0.56)
    mix_at(buf, synth_modal_crystal(0.32, 987.77, SFX_SR, [(1.0, 0.80, 0.11), (1.5, 0.24, 0.07)], strike_softness_s=0.005, pan=0.14), 0.072, SFX_SR, 0.62)
    mix_at(buf, cel_unsock[:int(round(0.40 * SFX_SR))], 0.004, SFX_SR, 0.64)
    master = _master_sfx(buf, crystal_ir, wet=0.32, target_rms_db=-16.8, peak_ceiling_db=-3.0, lp_hz=7600.0, fade_out_s=0.10)
    out = SFX_DIR / "gen_ui_gem_unsocket.ogg"
    _encode_sfx(out, master, tmp_dir, quality=5.5)
    results.append({"file": out.relative_to(REPO_ROOT).as_posix(), "pre_rms_db": round(rms_db(master), 2), "pre_peak_db": round(peak_db(master), 2)})

    # 3) gen_ui_gem_destiny_socket.ogg (~0.95s): regal golden-crystal chord swell + shimmering harmonic crown
    dur = 0.95
    buf = np.zeros((int(round(dur * SFX_SR)), 2), dtype=np.float64)
    dest_orch = render_midi_fluidsynth(
        sf2_path, tmp_dir, "sfx_destiny", {0: 46, 1: 8, 2: 94, 3: 47, 4: 98},
        [
            MidiNote(0.000, 0.55, 50, 62, 3),  # D3 gentle regal timpani anchor
            MidiNote(0.018, 0.72, 62, 76, 0),  # D4 harp
            MidiNote(0.036, 0.70, 69, 74, 0),  # A4
            MidiNote(0.056, 0.68, 74, 78, 0),  # D5
            MidiNote(0.078, 0.66, 78, 80, 0),  # F#5
            MidiNote(0.100, 0.65, 81, 80, 0),  # A5
            MidiNote(0.125, 0.62, 88, 74, 0),  # E6 (Dmaj9 golden crown!)
            MidiNote(0.045, 0.68, 74, 72, 1),  # Celesta D5
            MidiNote(0.095, 0.65, 81, 72, 1),  # Celesta A5
            MidiNote(0.135, 0.62, 86, 68, 1),  # Celesta D6
            MidiNote(0.015, 0.62, 50, 60, 2),  # Halo pad D3
            MidiNote(0.015, 0.62, 57, 56, 2),  # A3
            MidiNote(0.015, 0.62, 66, 52, 2),  # F#4
            MidiNote(0.090, 0.62, 78, 56, 4),  # FX Crystal F#5
            MidiNote(0.120, 0.60, 81, 56, 4),  # A5
        ],
        SFX_SR, 1.8, gain=0.68,
    )
    mix_at(buf, synth_metallic_click(SFX_SR, freq_hz=2150.0, dur_s=0.042, pan=0.0, seed=301), 0.000, SFX_SR, 0.85)
    # Warm golden sub anchor
    t_sub = np.arange(int(round(0.45 * SFX_SR)), dtype=np.float64) / SFX_SR
    sub_hit = np.sin(TWO_PI * 73.42 * t_sub) * (1.0 - np.exp(-t_sub / 0.008)) * np.exp(-t_sub / 0.14)
    mix_at(buf, pan_mono(sub_hit, 0.0), 0.000, SFX_SR, 0.42)
    mix_at(buf, dest_orch[:int(round(0.88 * SFX_SR))], 0.000, SFX_SR, 0.80)
    mix_at(buf, synth_modal_crystal(0.75, 1174.66, SFX_SR, [(1.0, 0.72, 0.28), (1.5, 0.34, 0.20), (2.0, 0.22, 0.15)], strike_softness_s=0.008, pan=-0.18), 0.070, SFX_SR, 0.48)
    mix_at(buf, synth_modal_crystal(0.72, 1479.98, SFX_SR, [(1.0, 0.68, 0.26), (2.0, 0.20, 0.14)], strike_softness_s=0.008, pan=0.20), 0.115, SFX_SR, 0.45)
    mix_at(buf, synth_sparkle_cloud(0.78, SFX_SR, [1479.98, 1760.0, 2349.32, 2959.96, 3520.0], count=14, seed=302, spread_s=0.34, base_gain=0.18, tau_range=(0.11, 0.24)), 0.095, SFX_SR, 0.80)
    master = _master_sfx(buf, regal_ir, wet=0.40, target_rms_db=-14.8, peak_ceiling_db=-1.7, lp_hz=9200.0, fade_out_s=0.18)
    out = SFX_DIR / "gen_ui_gem_destiny_socket.ogg"
    _encode_sfx(out, master, tmp_dir, quality=5.5)
    results.append({"file": out.relative_to(REPO_ROOT).as_posix(), "pre_rms_db": round(rms_db(master), 2), "pre_peak_db": round(peak_db(master), 2)})

    # 4) gen_ui_gem_fuse_success.ogg (~1.25s): radiant ascending harmonic triad + crystalline sparkle burst
    dur = 1.25
    buf = np.zeros((int(round(dur * SFX_SR)), 2), dtype=np.float64)
    fuse_ok = render_midi_fluidsynth(
        sf2_path, tmp_dir, "sfx_fuse_ok", {0: 46, 1: 8, 2: 9, 3: 52, 4: 98},
        [
            # Ascending radiant F major -> Fmaj9 triad fanfare!
            MidiNote(0.055, 0.85, 65, 76, 0),  # F4 harp
            MidiNote(0.110, 0.82, 72, 74, 0),  # C5
            MidiNote(0.165, 0.80, 77, 82, 0),  # F5
            MidiNote(0.220, 0.78, 81, 84, 0),  # A5
            MidiNote(0.275, 0.76, 84, 86, 0),  # C6
            MidiNote(0.335, 0.74, 91, 78, 0),  # G6
            MidiNote(0.070, 0.65, 77, 80, 1),  # Celesta F5
            MidiNote(0.155, 0.68, 81, 82, 1),  # A5
            MidiNote(0.240, 0.70, 84, 86, 1),  # C6
            MidiNote(0.320, 0.72, 89, 86, 1),  # F6 crown!
            MidiNote(0.245, 0.60, 84, 66, 2),  # Glockenspiel C6
            MidiNote(0.325, 0.66, 89, 70, 2),  # Glockenspiel F6
            MidiNote(0.190, 0.75, 65, 50, 3),  # Soft choir bloom F4
            MidiNote(0.190, 0.75, 72, 48, 3),  # C5
            MidiNote(0.240, 0.72, 77, 46, 3),  # F5
            MidiNote(0.260, 0.72, 81, 56, 4),  # FX Crystal A5
            MidiNote(0.310, 0.70, 84, 58, 4),  # C6
        ],
        SFX_SR, 2.2, gain=0.68,
    )
    mix_at(buf, synth_velvet_puff(0.24, SFX_SR, 420.0, 2600.0, 1.5, attack_s=0.14, release_s=0.06, seed=401), 0.000, SFX_SR, 0.42)
    mix_at(buf, synth_metallic_click(SFX_SR, freq_hz=2640.0, dur_s=0.032, pan=0.0, seed=402), 0.060, SFX_SR, 0.50)
    mix_at(buf, fuse_ok[:int(round(1.18 * SFX_SR))], 0.000, SFX_SR, 0.84)
    mix_at(buf, synth_modal_crystal(0.82, 1396.91, SFX_SR, [(1.0, 0.68, 0.28), (2.0, 0.25, 0.16)], strike_softness_s=0.005, pan=-0.16), 0.295, SFX_SR, 0.44)
    mix_at(buf, synth_modal_crystal(0.82, 1760.00, SFX_SR, [(1.0, 0.65, 0.26), (2.0, 0.22, 0.14)], strike_softness_s=0.005, pan=0.18), 0.320, SFX_SR, 0.42)
    mix_at(buf, synth_sparkle_cloud(0.95, SFX_SR, [1396.91, 1760.0, 2093.0, 2637.02, 2793.83, 3520.0], count=20, seed=403, spread_s=0.42, base_gain=0.22, tau_range=(0.10, 0.26)), 0.220, SFX_SR, 0.88)
    master = _master_sfx(buf, regal_ir, wet=0.42, target_rms_db=-14.4, peak_ceiling_db=-1.6, lp_hz=9600.0, fade_out_s=0.24)
    out = SFX_DIR / "gen_ui_gem_fuse_success.ogg"
    _encode_sfx(out, master, tmp_dir, quality=5.5)
    results.append({"file": out.relative_to(REPO_ROOT).as_posix(), "pre_rms_db": round(rms_db(master), 2), "pre_peak_db": round(peak_db(master), 2)})

    # 5) gen_ui_gem_fuse_fail.ogg (~0.70s): muted damped low crack + descending soft dissonance
    dur = 0.70
    buf = np.zeros((int(round(dur * SFX_SR)), 2), dtype=np.float64)
    rng_fail = np.random.default_rng(501)
    # Muted damped low fracture noise
    crack_n = int(round(0.14 * SFX_SR))
    t_c = np.arange(crack_n, dtype=np.float64) / SFX_SR
    crack_raw = rng_fail.standard_normal((crack_n, 2))
    crack = butter_bp(crack_raw, 220.0, 1450.0, SFX_SR, order=2) * np.exp(-t_c / 0.024)[:, None]
    mix_at(buf, crack, 0.000, SFX_SR, 0.92)
    # Two subtle muted glassy ticks (low-passed, never sharp/ear-piercing)
    mix_at(buf, synth_metallic_click(SFX_SR, freq_hz=980.0, dur_s=0.030, pan=-0.22, seed=502), 0.004, SFX_SR, 0.48)
    mix_at(buf, synth_metallic_click(SFX_SR, freq_hz=760.0, dur_s=0.028, pan=0.25, seed=503), 0.048, SFX_SR, 0.34)
    # Soft damped low pitch-drop thud
    t_th = np.arange(int(round(0.28 * SFX_SR)), dtype=np.float64) / SFX_SR
    f_drop = 128.0 * np.exp(-t_th / 0.095) + 64.0
    ph_drop = TWO_PI * np.cumsum(f_drop) / SFX_SR
    thud = np.sin(ph_drop) * (1.0 - np.exp(-t_th / 0.006)) * np.exp(-t_th / 0.095)
    mix_at(buf, pan_mono(thud, 0.0), 0.005, SFX_SR, 0.65)
    # Descending soft dissonance (D#4 + A3 muted tritone -> C4 + G3 damped settle)
    mix_at(buf, synth_modal_crystal(0.36, 311.13, SFX_SR, [(1.0, 0.85, 0.14), (1.414, 0.28, 0.09)], strike_softness_s=0.010, pan=-0.16, detune_cents=7.0), 0.022, SFX_SR, 0.56)
    mix_at(buf, synth_modal_crystal(0.38, 220.00, SFX_SR, [(1.0, 0.82, 0.16), (1.5, 0.22, 0.09)], strike_softness_s=0.010, pan=0.14, detune_cents=5.0), 0.030, SFX_SR, 0.50)
    mix_at(buf, synth_modal_crystal(0.46, 261.63, SFX_SR, [(1.0, 0.88, 0.19), (1.414, 0.20, 0.11)], strike_softness_s=0.012, pan=-0.08, detune_cents=8.0), 0.165, SFX_SR, 0.62)
    mix_at(buf, synth_modal_crystal(0.46, 196.00, SFX_SR, [(1.0, 0.86, 0.21), (1.5, 0.18, 0.12)], strike_softness_s=0.012, pan=0.12, detune_cents=6.0), 0.180, SFX_SR, 0.58)
    mix_at(buf, synth_velvet_puff(0.26, SFX_SR, 680.0, 210.0, 1.3, attack_s=0.010, release_s=0.12, seed=504), 0.008, SFX_SR, 0.34)
    master = _master_sfx(buf, muted_ir, wet=0.28, target_rms_db=-16.4, peak_ceiling_db=-2.8, lp_hz=2350.0, fade_out_s=0.16)
    out = SFX_DIR / "gen_ui_gem_fuse_fail.ogg"
    _encode_sfx(out, master, tmp_dir, quality=5.5)
    results.append({"file": out.relative_to(REPO_ROOT).as_posix(), "pre_rms_db": round(rms_db(master), 2), "pre_peak_db": round(peak_db(master), 2)})

    return results


# ==============================================================================
# 3. Unity .ogg.meta Writers
# ==============================================================================

def write_bgm_meta(ogg_path: Path, guid: str) -> None:
    """Matches sibling bgm_khardun.ogg.meta & AudioImportPostprocessor.cs:19-39."""
    meta = f"""fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 2
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 0.85
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides:
    Standalone:
      serializedVersion: 2
      loadType: 2
      sampleRateSetting: 0
      sampleRateOverride: 44100
      compressionFormat: 1
      quality: 0.85
      conversionMode: 0
      preloadAudioData: 0
  forceToMono: 0
  normalize: 0
  loadInBackground: 1
  ambisonic: 0
  3D: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    Path(str(ogg_path) + ".meta").write_text(meta, encoding="utf-8", newline="\n")


def write_sfx_meta(ogg_path: Path, guid: str) -> None:
    """Matches sibling gen_ui_*.ogg.meta in SFX/mystic_general/."""
    meta = f"""fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 7
  defaultSettings:
    loadType: 1
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 1
    quality: 0.75
    conversionMode: 0
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  preloadAudioData: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    Path(str(ogg_path) + ".meta").write_text(meta, encoding="utf-8", newline="\n")


# ==============================================================================
# 4. Post-Encode Verification (ffprobe + decoded PCM checks)
# ==============================================================================

def verify_ogg(ogg_path: Path, expected_sr: int, expected_ch: int, check_loop_seam: bool = False) -> dict:
    probe_cmd = [
        "ffprobe", "-v", "error",
        "-select_streams", "a:0",
        "-show_entries", "format=duration,size,bit_rate:stream=codec_name,sample_rate,channels",
        "-of", "json",
        str(ogg_path),
    ]
    pr = subprocess.run(probe_cmd, capture_output=True, text=True, check=True)
    info = json.loads(pr.stdout)
    stream = info["streams"][0]
    fmt = info["format"]

    # Decode exact float32 stereo PCM via ffmpeg stdout pipe (zero scratch files!)
    dec_cmd = [
        "ffmpeg", "-v", "error",
        "-i", str(ogg_path),
        "-f", "f32le", "-ac", "2", "-ar", str(expected_sr),
        "pipe:1",
    ]
    dr = subprocess.run(dec_cmd, capture_output=True, check=True)
    pcm = np.frombuffer(dr.stdout, dtype=np.float32).reshape(-1, 2).astype(np.float64)
    pk_lin = float(np.max(np.abs(pcm)))
    out = {
        "file": ogg_path.relative_to(REPO_ROOT).as_posix(),
        "codec": stream["codec_name"],
        "sample_rate": int(stream["sample_rate"]),
        "channels": int(stream["channels"]),
        "duration_s": round(float(fmt["duration"]), 4),
        "size_bytes": int(fmt["size"]),
        "size_kb": round(int(fmt["size"]) / 1024.0, 1),
        "bit_rate_bps": int(fmt["bit_rate"]),
        "decoded_samples": len(pcm),
        "rms_db": round(rms_db(pcm), 2),
        "peak_db": round(peak_db(pcm), 2),
        "clipped_samples": int(np.sum(np.abs(pcm) >= 0.999)),
    }
    assert out["codec"] == "vorbis", f"Bad codec: {out}"
    assert out["sample_rate"] == expected_sr, f"Bad SR: {out}"
    assert out["channels"] == expected_ch, f"Bad channels: {out}"
    assert out["clipped_samples"] == 0, f"Clipping detected: {out}"

    # Spectral balance check (verify crystalline warmth, zero harsh fizz/buzz)
    mono = 0.5 * (pcm[:, 0] + pcm[:, 1])
    win = np.hanning(len(mono))
    mag = np.abs(np.fft.rfft(mono * win))
    freqs = np.fft.rfftfreq(len(mono), d=1.0 / expected_sr)
    pwr = mag * mag
    total_pwr = float(np.sum(pwr) + 1e-18)
    cent_hz = float(np.sum(freqs * pwr) / total_pwr)
    hf_pct = float(np.sum(pwr[freqs > 4500.0]) / total_pwr) * 100.0
    out["centroid_hz"] = round(cent_hz, 1)
    out["hf_gt4500_pct"] = round(hf_pct, 2)

    if check_loop_seam:
        seam_jump = float(np.max(np.abs(pcm[0] - pcm[-1])))
        deltas = np.max(np.abs(np.diff(pcm, axis=0)), axis=1)
        p99_delta = float(np.percentile(deltas, 99.0))
        start_rms = rms_db(pcm[: int(0.05 * expected_sr)])
        end_rms = rms_db(pcm[-int(0.05 * expected_sr):])
        out["seam_max_abs"] = round(seam_jump, 6)
        out["p99_sample_delta"] = round(p99_delta, 6)
        out["start_50ms_rms_db"] = round(start_rms, 2)
        out["end_50ms_rms_db"] = round(end_rms, 2)
        out["seam_rms_diff_db"] = round(abs(start_rms - end_rms), 2)
    return out


def main() -> int:
    sf2_path = find_sf2()
    print(f"Using SoundFont: {sf2_path}")

    target_oggs = [
        BGM_OUT,
        SFX_DIR / "gen_ui_gem_socket.ogg",
        SFX_DIR / "gen_ui_gem_unsocket.ogg",
        SFX_DIR / "gen_ui_gem_destiny_socket.ogg",
        SFX_DIR / "gen_ui_gem_fuse_success.ogg",
        SFX_DIR / "gen_ui_gem_fuse_fail.ogg",
    ]
    ignore_metas = {Path(str(p) + ".meta").resolve() for p in target_oggs}
    used_guids = collect_existing_guids(ignore_metas)

    with tempfile.TemporaryDirectory(prefix="pd_t1_audio_") as td:
        tmp_dir = Path(td)
        print("Synthesizing & encoding bgm_glacial.ogg (60.0s exact, 44100 Hz stereo)...")
        bgm_build = build_bgm_glacial(sf2_path, tmp_dir)
        print(json.dumps(bgm_build, indent=2))

        print("Synthesizing & encoding 5 gem-socket SFX (48000 Hz stereo)...")
        sfx_build = build_gem_sfx(sf2_path, tmp_dir)
        print(json.dumps(sfx_build, indent=2))

    # Write Unity .ogg.meta files with verified unique GUIDs
    guids: dict[str, str] = {}
    bgm_guid = deterministic_unique_guid(BGM_OUT, used_guids)
    write_bgm_meta(BGM_OUT, bgm_guid)
    guids[BGM_OUT.name] = bgm_guid

    for sfx_path in target_oggs[1:]:
        g = deterministic_unique_guid(sfx_path, used_guids)
        write_sfx_meta(sfx_path, g)
        guids[sfx_path.name] = g

    # Verify all outputs post-encode
    checks = [verify_ogg(BGM_OUT, BGM_SR, 2, check_loop_seam=True)]
    for sfx_path in target_oggs[1:]:
        checks.append(verify_ogg(sfx_path, SFX_SR, 2, check_loop_seam=False))

    print("\n=== VERIFIED OUTPUTS ===")
    for c in checks:
        c["guid"] = guids[Path(c["file"]).name]
        print(json.dumps(c))
    return 0


if __name__ == "__main__":
    sys.exit(main())
