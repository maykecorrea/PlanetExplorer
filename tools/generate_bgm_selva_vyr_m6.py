#!/usr/bin/env python3
"""
Gera o tema oficial musical de Selva Venenosa de Vyr (Fase 6):
  Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg (+ .ogg.meta BOM-safe unico).

Composicao procedural em D Dorico (48 kHz, estereo, ~24s loop continuo):
  - Pad organico bioluminescente em camadas harmonicas (D2/A2/F3/C4/E4);
  - Arpejo cristalino de kalimba/harpa de esporos com stereo panning suave;
  - Melodia aerea de flauta de bambu da copa-mae;
  - Pulso percussivo sutil de gotas/tambores organicos e crossfade suave de loop.
"""
import math
import os
import struct
import subprocess
import tempfile
import uuid
import wave
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
OUT_OGG = REPO_ROOT / "Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg"
OUT_META = Path(str(OUT_OGG) + ".meta")

SAMPLE_RATE = 48000
DURATION_SEC = 24.0
NUM_SAMPLES = int(SAMPLE_RATE * DURATION_SEC)

# Escala D Dorico (Hz)
NOTES = {
    "D2": 73.42,
    "A2": 110.00,
    "C3": 130.81,
    "D3": 146.83,
    "E3": 164.81,
    "F3": 174.61,
    "G3": 196.00,
    "A3": 220.00,
    "B3": 246.94,
    "C4": 261.63,
    "D4": 293.66,
    "E4": 329.63,
    "F4": 349.23,
    "G4": 392.00,
    "A4": 440.00,
    "B4": 493.88,
    "C5": 523.25,
    "D5": 587.33,
    "E5": 659.25,
    "F5": 698.46,
}

# Progressao de 4 acordes x 6s = 24s: Dm9 -> G13 -> Cmaj7 -> Am9
CHORDS = [
    ("D2", "A2", "F3", "C4", "E4"),
    ("G3", "B3", "D4", "E4", "A4"),
    ("C3", "G3", "B3", "E4", "D4"),
    ("A2", "E3", "G3", "C4", "B3"),
]

# Arpejo de kalimba (16 passos por acorde, 0.375s cada)
ARP_STEPS = [
    "D4", "F4", "A4", "C5", "E5", "C5", "A4", "F4",
    "D4", "A4", "C5", "D5", "F5", "D5", "C5", "A4",
    "G4", "B4", "D5", "E5", "A4", "D5", "B4", "G4",
    "E4", "G4", "B4", "D5", "E5", "D5", "B4", "G4",
    "C4", "E4", "G4", "B4", "D5", "B4", "G4", "E4",
    "C4", "G4", "B4", "C5", "E5", "C5", "B4", "G4",
    "A3", "C4", "E4", "G4", "B4", "G4", "E4", "C4",
    "A3", "E4", "G4", "A4", "C5", "A4", "G4", "E4",
]

# Melodia lenta da flauta de bambu: (inicio_s, duracao_s, nota)
FLUTE_MELODY = [
    (1.5, 2.2, "A4"),
    (3.8, 1.8, "C5"),
    (5.8, 2.8, "D5"),
    (9.0, 1.6, "B4"),
    (10.8, 2.4, "A4"),
    (13.5, 2.2, "G4"),
    (15.8, 1.8, "E4"),
    (17.8, 2.6, "A4"),
    (20.6, 2.4, "F4"),
]


def synthesize_wav(wav_path: Path) -> None:
    two_pi = 2.0 * math.pi
    buf_l = [0.0] * NUM_SAMPLES
    buf_r = [0.0] * NUM_SAMPLES

    # 1. Pad harmonico bioluminescente em camadas + respiracao de filtro LFO
    chord_len = 6.0
    for i in range(NUM_SAMPLES):
        t = i / SAMPLE_RATE
        c_idx = int(t // chord_len) % len(CHORDS)
        local_t = t - c_idx * chord_len
        # Envelope suave entre acordes para evitar cliques
        env = min(1.0, local_t / 0.85) * min(1.0, (chord_len - local_t) / 0.85)
        lfo = 0.5 + 0.5 * math.sin(two_pi * (t / 8.0))
        lfo_pan = 0.18 * math.sin(two_pi * (t / 12.0))

        chord = CHORDS[c_idx]
        s_l = 0.0
        s_r = 0.0
        for n_i, n_name in enumerate(chord):
            f = NOTES[n_name]
            detune = 1.0 + (n_i - 2) * 0.0011
            w1 = math.sin(two_pi * f * t)
            w2 = math.sin(two_pi * f * detune * t + 0.7 * n_i)
            harm = (0.20 + 0.14 * lfo) * math.sin(two_pi * f * 2.0 * t + 0.3)
            val = (0.55 * w1 + 0.45 * w2 + harm) * (0.11 if n_i == 0 else 0.062)
            pan = ((n_i - 2) * 0.22) + lfo_pan
            s_l += val * (0.5 - 0.5 * pan)
            s_r += val * (0.5 + 0.5 * pan)

        # Sub-drone continuo em D2/A2 ligando o loop
        drone = 0.085 * math.sin(two_pi * 73.42 * t) + 0.045 * math.sin(two_pi * 110.0 * t + 0.4)
        buf_l[i] += s_l * (0.45 + 0.55 * env) + drone
        buf_r[i] += s_r * (0.45 + 0.55 * env) + drone

    # 2. Arpejo de kalimba cristalina de esporos
    step_dur = DURATION_SEC / len(ARP_STEPS)
    for idx, n_name in enumerate(ARP_STEPS):
        t0 = idx * step_dur
        f = NOTES[n_name]
        pan = 0.48 * math.sin(idx * 0.72)
        gl = 0.5 - 0.5 * pan
        gr = 0.5 + 0.5 * pan
        i0 = int(t0 * SAMPLE_RATE)
        dur_s = min(1.15, DURATION_SEC - t0)
        n_samp = int(dur_s * SAMPLE_RATE)
        for k in range(n_samp):
            dt = k / SAMPLE_RATE
            atk = min(1.0, dt / 0.012)
            dec = math.exp(-dt * 4.2)
            tone = (
                math.sin(two_pi * f * dt)
                + 0.32 * math.sin(two_pi * f * 2.0 * dt) * math.exp(-dt * 8.0)
                + 0.14 * math.sin(two_pi * f * 3.0 * dt) * math.exp(-dt * 12.0)
            )
            v = tone * atk * dec * 0.115
            pos = i0 + k
            if pos < NUM_SAMPLES:
                buf_l[pos] += v * gl
                buf_r[pos] += v * gr

    # 3. Flauta aerea da Copa-Mae com vibrato suave
    for t0, dur, n_name in FLUTE_MELODY:
        f = NOTES[n_name]
        i0 = int(t0 * SAMPLE_RATE)
        n_samp = int(dur * SAMPLE_RATE)
        for k in range(n_samp):
            dt = k / SAMPLE_RATE
            atk = min(1.0, dt / 0.28)
            rel = min(1.0, (dur - dt) / 0.45)
            vib = 1.0 + 0.0045 * math.sin(two_pi * 5.2 * dt) * min(1.0, dt / 0.6)
            phase = two_pi * f * vib * dt
            flute = (
                0.78 * math.sin(phase)
                + 0.18 * math.sin(2.0 * phase + 0.2)
                + 0.05 * math.sin(3.0 * phase)
            )
            v = flute * atk * rel * 0.135
            pos = i0 + k
            if pos < NUM_SAMPLES:
                buf_l[pos] += v * 0.54
                buf_r[pos] += v * 0.46

    # 4. Pulso percussivo organico (tambor de tronco suave a cada 1.5s)
    beat_interval = 1.5
    num_beats = int(DURATION_SEC / beat_interval)
    for b in range(num_beats):
        t0 = b * beat_interval
        i0 = int(t0 * SAMPLE_RATE)
        accent = 1.0 if (b % 4 == 0) else 0.58
        n_samp = int(0.32 * SAMPLE_RATE)
        for k in range(n_samp):
            dt = k / SAMPLE_RATE
            f_drop = 98.0 * math.exp(-dt * 11.0) + 48.0
            v = math.sin(two_pi * f_drop * dt) * math.exp(-dt * 12.5) * 0.16 * accent
            pos = i0 + k
            if pos < NUM_SAMPLES:
                buf_l[pos] += v * 0.5
                buf_r[pos] += v * 0.5

    # 5. Crossfade suave nas bordas (0.25s) + limitador suave (tanh)
    fade_n = int(0.25 * SAMPLE_RATE)
    for k in range(fade_n):
        w = k / float(fade_n)
        buf_l[k] *= w
        buf_r[k] *= w
        buf_l[NUM_SAMPLES - 1 - k] *= w
        buf_r[NUM_SAMPLES - 1 - k] *= w

    # Normalizacao para -1.5 dBFS com saturacao musical suave
    peak = max(max(abs(x) for x in buf_l), max(abs(x) for x in buf_r), 1e-6)
    gain = 0.84 / peak

    pcm = bytearray(NUM_SAMPLES * 4)
    for i in range(NUM_SAMPLES):
        sl = math.tanh(buf_l[i] * gain * 1.15) * 0.92
        sr = math.tanh(buf_r[i] * gain * 1.15) * 0.92
        il = max(-32767, min(32767, int(sl * 32767.0)))
        ir = max(-32767, min(32767, int(sr * 32767.0)))
        struct.pack_into("<hh", pcm, i * 4, il, ir)

    with wave.open(str(wav_path), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(bytes(pcm))


def write_meta_if_needed() -> None:
    guid = uuid.uuid4().hex
    if OUT_META.is_file():
        # Preserva GUID existente se ja houver .meta valido
        txt = OUT_META.read_text(encoding="utf-8", errors="ignore")
        for ln in txt.splitlines():
            if ln.startswith("guid:"):
                existing = ln.split(":", 1)[1].strip()
                if len(existing) == 32:
                    guid = existing
                    break

    meta_text = f"""fileFormatVersion: 2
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
    OUT_META.write_text(meta_text, encoding="utf-8", newline="\n")


def main() -> None:
    OUT_OGG.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as td:
        wav_path = Path(td) / "bgm_selva_vyr.wav"
        print("[BGM] Synthesizing 24s 48kHz stereo bioluminescent jungle loop...")
        synthesize_wav(wav_path)
        cmd = [
            "ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
            "-i", str(wav_path),
            "-c:a", "libvorbis",
            "-ar", str(SAMPLE_RATE),
            "-ac", "2",
            "-q:a", "6",
            str(OUT_OGG),
        ]
        subprocess.run(cmd, check=True)
    write_meta_if_needed()
    print(f"[BGM] Written {OUT_OGG} ({OUT_OGG.stat().st_size:,} bytes) + {OUT_META.name}")


if __name__ == "__main__":
    main()
