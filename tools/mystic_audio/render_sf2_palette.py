#!/usr/bin/env python3
"""
Renderiza a paleta seca (48 kHz, estereo, sem reverb interno) de instrumentos reais
do SoundFont FluidR3_GM.sf2 via FluidSynth offline, para uso pela pipeline mistica
de efeitos sonoros do Planet Discover.

O SoundFont fica no sistema (/usr/share/sounds/sf2/FluidR3_GM.sf2) e nunca e
versionado no repositorio git.
"""
from __future__ import annotations

import os
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

SF2_CANDIDATES = [
    "/usr/share/sounds/sf2/FluidR3_GM.sf2",
    "/usr/share/sounds/sf2/default-GM.sf2",
    "/usr/share/sounds/sf2/TimGM6mb.sf2",
]

DEFAULT_OUT = Path("/tmp/pd_sf2_palette")
SAMPLE_RATE = 48000


def find_sf2() -> str:
    for p in SF2_CANDIDATES:
        if os.path.exists(p):
            return p
    raise FileNotFoundError("Nenhum SoundFont GM encontrado em /usr/share/sounds/sf2/.")


def _vlq(val: int) -> bytes:
    buf = [val & 0x7F]
    val >>= 7
    while val:
        buf.append((val & 0x7F) | 0x80)
        val >>= 7
    return bytes(reversed(buf))


def write_midi(path: Path, program: int, notes: list[int], velocity: int,
               hold_sec: float, release_sec: float, channel: int = 0) -> None:
    """Cria um arquivo MIDI format-0 minimalista (120 BPM, 480 TPQ -> 960 ticks/s)."""
    tpq = 480
    tempo = 500000  # 120 BPM -> 960 ticks = 1.0 s
    ticks_per_sec = tpq * 1_000_000 / tempo
    hold_ticks = max(120, int(round(hold_sec * ticks_per_sec)))
    tail_ticks = max(240, int(round(release_sec * ticks_per_sec)))

    events = bytearray()
    # Set tempo
    events += _vlq(0) + b"\xFF\x51\x03" + struct.pack(">I", tempo)[1:]
    # Bank 0 + program change
    if channel != 9:
        events += _vlq(0) + bytes([0xB0 | channel, 0, 0])
        events += _vlq(0) + bytes([0xB0 | channel, 32, 0])
        events += _vlq(0) + bytes([0xC0 | channel, program & 0x7F])
    # Expression warm, no harsh brightness
    events += _vlq(0) + bytes([0xB0 | channel, 7, 118])
    events += _vlq(0) + bytes([0xB0 | channel, 11, 112])

    # Gentle arpeggiation for lushness when multiple notes given
    for idx, note in enumerate(notes):
        delta = 0 if idx == 0 else int(0.018 * ticks_per_sec)
        events += _vlq(delta) + bytes([0x90 | channel, note & 0x7F, max(1, min(127, velocity))])

    # Note offs
    for idx, note in enumerate(notes):
        delta = hold_ticks if idx == 0 else 0
        events += _vlq(delta) + bytes([0x80 | channel, note & 0x7F, 0])

    # Release tail + End of Track
    events += _vlq(tail_ticks) + b"\xFF\x2F\x00"

    header = b"MThd" + struct.pack(">IHHH", 6, 0, 1, tpq)
    track = b"MTrk" + struct.pack(">I", len(events)) + bytes(events)
    path.write_bytes(header + track)


# Paleta curada: (nome, gm_program, midi_notes, velocity, hold_sec, release_sec, channel)
PALETTE_SPECS: list[tuple[str, int, list[int], int, float, float, int]] = [
    # Cordas etereas & cristais (melodicos / UI / magia / monstros misticos)
    ("harp_c4", 46, [60], 84, 2.4, 1.6, 0),
    ("harp_g4", 46, [67], 82, 2.4, 1.6, 0),
    ("harp_am9", 46, [57, 64, 67, 71, 72, 76], 74, 2.8, 2.2, 0),
    ("harp_cmaj9", 46, [60, 64, 67, 71, 74, 79], 72, 2.8, 2.2, 0),
    ("celesta_c5", 8, [72], 80, 2.2, 1.4, 0),
    ("celesta_e5", 8, [76], 78, 2.2, 1.4, 0),
    ("celesta_chime", 8, [72, 79, 84, 86], 68, 2.4, 1.8, 0),
    ("musicbox_c5", 10, [72], 78, 2.2, 1.5, 0),
    ("vibraphone_c4", 11, [60], 78, 2.8, 1.8, 0),
    ("marimba_c4", 12, [60], 86, 1.2, 0.8, 0),
    ("kalimba_c4", 108, [60], 86, 1.4, 0.9, 0),
    ("koto_d4", 107, [62], 84, 1.8, 1.2, 0),
    ("tubular_bell_c4", 14, [60], 84, 3.6, 2.6, 0),
    ("tubular_bell_d3", 14, [50], 88, 4.0, 2.8, 0),
    ("dulcimer_d4", 15, [62], 78, 2.0, 1.2, 0),
    ("pizz_c3", 45, [48], 84, 0.8, 0.5, 0),

    # Vozes, coros & pads celestial/abissais (alma mistica e suave!)
    ("choir_aah_d3", 52, [50, 57, 62], 70, 5.5, 2.5, 0),
    ("choir_ooh_c3", 53, [48, 55, 60, 64], 68, 5.5, 2.5, 0),
    ("choir_ooh_dm", 53, [50, 53, 57, 64], 66, 6.0, 2.5, 0),
    ("choir_low_c2", 52, [36, 43], 74, 4.5, 2.0, 0),
    ("synth_voice_g3", 54, [55], 76, 3.5, 1.8, 0),
    ("pad_newage_d3", 88, [50, 57, 62, 69], 64, 6.5, 2.5, 0),
    ("pad_warm_c3", 89, [48, 55, 60, 62], 66, 6.5, 2.5, 0),
    ("pad_choir_a2", 91, [45, 52, 57, 60, 64], 64, 6.5, 2.5, 0),
    ("pad_bowed_glass_d4", 92, [62], 74, 4.5, 2.0, 0),
    ("pad_bowed_glass_c3", 92, [48, 55, 60], 68, 6.0, 2.5, 0),
    ("pad_halo_d3", 94, [50, 57, 64, 67], 68, 6.0, 2.5, 0),
    ("pad_sweep_c3", 95, [48, 55, 62], 68, 5.5, 2.2, 0),

    # FX etereos e alienigenas do GM
    ("fx_crystal_c5", 98, [72], 82, 2.8, 1.6, 0),
    ("fx_crystal_chord", 98, [60, 67, 74, 79], 72, 3.6, 2.2, 0),
    ("fx_atmos_d3", 99, [50, 57, 62], 70, 6.0, 2.4, 0),
    ("fx_bright_g4", 100, [67], 74, 3.2, 1.8, 0),
    ("fx_goblins_c3", 101, [48], 76, 4.0, 2.0, 0),
    ("fx_echoes_d3", 102, [50, 57], 70, 5.0, 2.2, 0),
    ("fx_scifi_c3", 103, [48], 74, 3.8, 1.8, 0),

    # Sopros organicos suaves & graves majestosos
    ("flute_d5", 73, [74], 76, 2.6, 1.2, 0),
    ("panflute_a4", 75, [69], 78, 3.0, 1.4, 0),
    ("shakuhachi_d4", 77, [62], 80, 3.2, 1.5, 0),
    ("ocarina_c5", 79, [72], 78, 2.4, 1.1, 0),
    ("horn_c3", 60, [48, 55], 76, 3.4, 1.6, 0),
    ("bassoon_c2", 70, [36], 82, 2.4, 1.0, 0),
    ("cello_c2", 42, [36], 80, 3.5, 1.5, 0),
    ("contrabass_c1", 43, [24], 88, 3.5, 1.4, 0),
    ("contrabass_g1", 43, [31], 86, 3.2, 1.4, 0),
    ("strings_warm_c3", 49, [48, 55, 60, 64], 68, 5.5, 2.5, 0),

    # Percussao orquestral macia & texturas naturais
    ("timpani_c2", 47, [36], 88, 2.2, 1.2, 0),
    ("timpani_g1", 47, [31], 92, 2.4, 1.3, 0),
    ("taiko_c2", 116, [36], 90, 1.8, 1.0, 0),
    ("woodblock_a4", 115, [69], 82, 0.5, 0.4, 0),
    ("rev_cymbal_c3", 119, [48], 66, 3.2, 1.5, 0),
    ("seashore_bed", 122, [48], 68, 9.0, 2.0, 0),
    ("breath_bed", 121, [60], 64, 4.0, 1.5, 0),
    ("bird_soft", 123, [64], 54, 1.8, 0.8, 0),
]


def render_palette(out_dir: Path = DEFAULT_OUT, force: bool = False) -> list[Path]:
    sf2 = find_sf2()
    out_dir.mkdir(parents=True, exist_ok=True)
    rendered: list[Path] = []
    with tempfile.TemporaryDirectory() as tmp:
        tmp_path = Path(tmp)
        for name, prog, notes, vel, hold, rel, ch in PALETTE_SPECS:
            wav_path = out_dir / f"{name}.wav"
            if wav_path.exists() and wav_path.stat().st_size > 4096 and not force:
                rendered.append(wav_path)
                continue
            mid_path = tmp_path / f"{name}.mid"
            write_midi(mid_path, prog, notes, vel, hold, rel, ch)
            cmd = [
                "fluidsynth", "-ni", "-q",
                "-g", "0.85",
                "-R", "0", "-C", "0",
                "-r", str(SAMPLE_RATE),
                "-F", str(wav_path),
                sf2, str(mid_path),
            ]
            r = subprocess.run(cmd, capture_output=True, text=True)
            if r.returncode != 0 or not wav_path.exists():
                raise RuntimeError(f"FluidSynth falhou em {name}: {r.stderr or r.stdout}")
            rendered.append(wav_path)
    print(f"[sf2_palette] {len(rendered)} samples prontos em {out_dir} (fonte: {sf2})")
    return rendered


if __name__ == "__main__":
    force_flag = "--force" in sys.argv
    render_palette(DEFAULT_OUT, force=force_flag)
