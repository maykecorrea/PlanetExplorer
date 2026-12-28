#!/usr/bin/env python3
"""
Gerador completo da Biblioteca Mistica & Suave de Efeitos Sonoros do Planet Discover.

Produz ~664 clipes unicos 48 kHz Ogg Vorbis (+ .ogg.meta BOM-free com GUID deterministico UUIDv5)
combinando FluidR3_GM (amostras orquestrais/etereas reais via FluidSynth) + sintese fisica
de trato vocal por formantes, ressonadores modais, nuvens granulares shimmer e 14 Impulse Responses
de convolucao dedicados a cada bioma/fase:

  - Resources/Audio/SFX/ambience/          (18 loops estereo 16s sem costura -> todas as 26 cenas)
  - Resources/Audio/VaelMora/              (9 drop-ins .ogg substituindo os sin/noise crus!)
  - Resources/Audio/SFX/mystic_general/    (36 SFX misticos gerais: UI, loot, magia, espaco, RTS, passos)
  - Resources/Audio/SFX/monsters_pm/       (60 x 6 = 360 clipes unicos de Monstros Planetarios)
  - Resources/Audio/SFX/monsters_sm/       (11 x 6 = 66 clipes estereo de Monstros Espaciais)
  - Resources/Audio/SFX/monsters_mb/       (5 x 7 = 35 clipes de Mini-Bosses Estrategicos + Hidra)
  - Resources/Audio/SFX/monsters_kd/       (14 x 6 = 84 clipes de Khar-Dun & monstros classicos)
  - Resources/Audio/SFX/monsters_vm/       (5 x 6 = 30 clipes de Bosses de Vael-Mora)
  - Resources/Audio/SFX/monsters_secret/   (5 x 6 = 30 clipes de Guardioes dos Planetas Secretos)
  + Remaster suave de Resources/Audio/SFX/sfx_magiccast.wav (GUID preservado; remove chiado >4.5kHz)
"""
from __future__ import annotations

import hashlib
import json
import math
import os
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from typing import Dict, List

import numpy as np

THIS_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(THIS_DIR))

from dsp_core import (
    SR,
    TWO_PI,
    apply_fade,
    apply_reverb,
    brown_noise,
    butter_bp,
    butter_hp,
    butter_lp,
    encode_ogg,
    ensure_stereo,
    fit_length,
    load_wav,
    make_seamless_loop,
    master_soft,
    measure_audio_qa,
    mix_at,
    pan_mono,
    pink_noise,
    pitch_shift_resample,
    save_wav_16,
    smooth_ar_env,
    synth_droplet,
    synth_fluid_puff,
    synth_formant_voice,
    synth_granular_shimmer,
    synth_modal_bell,
    to_mono,
    trim_leading_silence,
    write_folder_meta,
)
from render_sf2_palette import DEFAULT_OUT as SF2_DIR, render_palette

REPO_ROOT = THIS_DIR.parent.parent
AUDIO_ROOT = REPO_ROOT / "Game/Assets/Resources/Audio"
SFX_ROOT = AUDIO_ROOT / "SFX"
VAEL_DIR = AUDIO_ROOT / "VaelMora"
MONSTERS_JSON = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/mystic_audio/monsters_extracted.json"
)
REPORT_JSON = MONSTERS_JSON.parent / "manifest_mystic_audio.json"

PALETTE: Dict[str, np.ndarray] = {}


def load_palette() -> None:
    if not (SF2_DIR / "harp_cmaj9.wav").exists():
        render_palette(SF2_DIR)
    for p in sorted(SF2_DIR.glob("*.wav")):
        PALETTE[p.stem] = trim_leading_silence(load_wav(p), thresh=0.0008)
    print(f"[build] Paleta carregada: {len(PALETTE)} instrumentos reais FluidR3_GM")


def pal(name: str, semi: float = 0.0, dur: float | None = None, gain: float = 1.0) -> np.ndarray:
    x = PALETTE[name]
    if abs(semi) > 0.02:
        x = pitch_shift_resample(x, semi)
    if dur is not None:
        target_n = max(64, int(round(dur * SR)))
        if len(x) > target_n:
            x = apply_fade(x[:target_n], 0.008, min(0.28, dur * 0.35))
        else:
            x = fit_length(x, target_n)
    return (x * gain).astype(np.float32)


def seed_for(key: str) -> np.random.Generator:
    h = int(hashlib.blake2b(key.encode("utf-8"), digest_size=8).hexdigest(), 16)
    return np.random.default_rng(h)


def classify_family(text: str, biome: str = "") -> str:
    s = (text + " " + biome).lower()
    if any(k in s for k in ("sakura", "petal", "orquidea", "orchid", "lotus", "blossom")):
        return "floral_mystic"
    if any(k in s for k in ("whale", "baleia", "leviata", "thalasso", "ocean", "mar_de_nevoa", "nevoa", "mare", "agua", "medusa", "jelly", "cepha", "polipo", "boia")):
        return "abyss_whale"
    if any(k in s for k in ("serafim", "seraph", "celestial", "bird", "trono", "coroa", "crown", "aurora", "oraculo", "oracle", "calice", "balanca", "hierophant", "santuario", "aether", "eter", "star")):
        return "celestial_choir"
    if any(k in s for k in ("magma", "caldeira", "basalto", "volcan", "forja", "forge", "lava", "obsidiana", "obsidian", "slag", "cinder", "crimson", "carmesim", "ferrum", "iron", "tita", "juggernaut")):
        return "forge_magma"
    if any(k in s for k in ("quartzo", "quartz", "ametista", "amethyst", "cristal", "crystal", "prism", "silica", "vidro", "glass", "espelho", "geode", "miragem", "gelo", "frost", "estalagmite", "ice", "cryo")):
        return "crystal_glass"
    if any(k in s for k in ("esporo", "spore", "cogumelo", "mushroom", "raiz", "root", "planta", "plant", "selva", "vyr", "coral", "anemona", "favo", "hive", "colmeia", "lesma", "moss", "arvore", "tree", "semente")):
        return "spore_flora"
    if any(k in s for k in ("escorp", "scorp", "aracn", "spider", "vespa", "wasp", "louva", "mantis", "centop", "escarav", "trilob", "mariposa", "moth", "insect", "bee")):
        return "silk_insect"
    if any(k in s for k in ("osso", "bone", "ossario", "ossuary", "cerbero", "skull", "cavaleiro", "spectral", "espectr", "catedral", "cathedral", "eclipse", "fenda", "vacuum", "vacuo", "void", "shadow", "dark", "penumbra")):
        return "spectral_bone"
    if any(k in s for k in ("draco", "drag", "hidra", "hydra", "serpent", "cervo", "coruja", "owl", "garca", "heron", "cao", "hound", "sapo", "toad", "frog", "goblin")):
        return "mystic_beast"
    if any(k in s for k in ("mobius", "plasma", "acoustic", "baromet", "turbine", "radar", "automato", "mecan", "mech", "sentinela", "mente", "olho", "eye", "nozero")):
        return "quantum_mech"
    return "mystic_beast"


MAP_TO_REVERB = {
    "FerrumIX": "forge_ferrum",
    "NoZero": "quantum_nozero",
    "MiragemDeVidro": "desert_miragem",
    "SelvaVyr": "jungle_selva",
    "FendaDestrocos": "rift_fenda",
    "EclipsePerpetuo": "eclipse_sanctum",
    "MarDeNevoa": "mist_sea",
    "KharDun": "canyon_khardun",
    "Cavern": "cavern_crystal",
    "VaelMora": "underwater_vael",
    "Space": "cosmic_veil",
    "SecretAether": "golden_heart",
    "SecretObsidian": "forge_ferrum",
    "SecretDraconis": "eclipse_sanctum",
    "SecretForge": "forge_ferrum",
    "SecretThrone": "dream_cloud",
}

# Formantes vogais etereos (freq, bw, gain)
FORMANT_SETS = {
    "abyss_whale":     [(190, 90, 1.0), (420, 120, 0.72), (880, 180, 0.32)],
    "celestial_choir": [(440, 100, 0.9), (980, 130, 0.75), (2100, 220, 0.30)],
    "floral_mystic":   [(520, 110, 0.85), (1280, 160, 0.65), (2350, 260, 0.25)],
    "forge_magma":     [(220, 110, 1.0), (540, 150, 0.78), (1120, 210, 0.38)],
    "crystal_glass":   [(640, 70, 0.82), (1680, 120, 0.62), (2850, 190, 0.28)],
    "spore_flora":     [(280, 120, 0.92), (760, 170, 0.68), (1560, 240, 0.28)],
    "silk_insect":     [(580, 110, 0.72), (1460, 150, 0.68), (2650, 240, 0.26)],
    "spectral_bone":   [(310, 95, 0.95), (860, 135, 0.65), (1780, 210, 0.30)],
    "mystic_beast":    [(290, 105, 0.95), (710, 145, 0.72), (1480, 220, 0.32)],
    "quantum_mech":    [(410, 80, 0.85), (1180, 130, 0.70), (2260, 200, 0.34)],
}

# Banco instrumental real FluidR3_GM por familia
FAMILY_INSTRUMENTS = {
    "abyss_whale":     ("cello_c2", "pad_halo_d3", "fx_echoes_d3", "tubular_bell_d3"),
    "celestial_choir": ("choir_ooh_c3", "celesta_chime", "harp_cmaj9", "pad_halo_d3"),
    "floral_mystic":   ("koto_d4", "flute_d5", "harp_am9", "celesta_e5"),
    "forge_magma":     ("contrabass_c1", "horn_c3", "taiko_c2", "tubular_bell_d3"),
    "crystal_glass":   ("fx_crystal_chord", "pad_bowed_glass_d4", "musicbox_c5", "vibraphone_c4"),
    "spore_flora":     ("kalimba_c4", "panflute_a4", "marimba_c4", "pad_warm_c3"),
    "silk_insect":     ("dulcimer_d4", "ocarina_c5", "pizz_c3", "fx_bright_g4"),
    "spectral_bone":   ("choir_ooh_dm", "shakuhachi_d4", "pad_choir_a2", "tubular_bell_c4"),
    "mystic_beast":    ("bassoon_c2", "horn_c3", "cello_c2", "timpani_c2"),
    "quantum_mech":    ("fx_scifi_c3", "pad_sweep_c3", "fx_crystal_c5", "vibraphone_c4"),
}


# ==============================================================================
# 1. AMBIENCIAS ESTEREO SEAMLESS (18 BIOMAS -> TODAS AS 26 CENAS)
# ==============================================================================

AMBIENCE_SPECS = [
    ("amb_khardun_crater_loop",   "canyon_khardun",   "pad_warm_c3",       "shakuhachi_d4",    "kalimba_c4",     -7.0, 2600, 160, 0.28, "desert"),
    ("amb_cavern_loop",           "cavern_crystal",   "pad_choir_a2",      "fx_crystal_chord", "tubular_bell_d3", -5.0, 3200, 210, 0.34, "cavern"),
    ("amb_vaelmora_surface_loop", "underwater_vael",  "pad_halo_d3",       "harp_am9",         "panflute_a4",    -3.0, 3100, 260, 0.30, "water"),
    ("amb_vaelmora_submerged_loop","underwater_vael", "choir_ooh_dm",      "cello_c2",         "fx_echoes_d3",   -9.0, 1300, 140, 0.36, "deep_water"),
    ("amb_ferrum_ix_loop",        "forge_ferrum",     "fx_atmos_d3",       "contrabass_g1",    "tubular_bell_d3", -6.0, 2400, 120, 0.32, "forge"),
    ("amb_no_zero_loop",          "quantum_nozero",   "pad_bowed_glass_c3","fx_crystal_chord", "musicbox_c5",    -2.0, 4000, 340, 0.35, "quantum"),
    ("amb_miragem_vidro_loop",    "desert_miragem",   "pad_newage_d3",     "celesta_chime",    "dulcimer_d4",     0.0, 3800, 310, 0.30, "glass_desert"),
    ("amb_selva_vyr_loop",        "jungle_selva",     "pad_warm_c3",       "panflute_a4",      "kalimba_c4",     -2.0, 3400, 280, 0.28, "jungle"),
    ("amb_fenda_destrocos_loop",  "rift_fenda",       "fx_echoes_d3",      "shakuhachi_d4",    "harp_am9",       -5.0, 2900, 190, 0.34, "rift"),
    ("amb_eclipse_perpetuo_loop", "eclipse_sanctum",  "choir_ooh_dm",      "pad_choir_a2",     "tubular_bell_d3", -4.0, 2500, 165, 0.36, "eclipse"),
    ("amb_mar_de_nevoa_loop",     "mist_sea",         "pad_halo_d3",       "cello_c2",         "horn_c3",        -6.0, 2200, 150, 0.32, "mist_sea"),
    ("amb_coracao_anu_loop",      "golden_heart",     "choir_ooh_c3",      "harp_cmaj9",       "celesta_chime",   0.0, 4200, 380, 0.38, "golden"),
    ("amb_porto_livre_anu_loop",  "none",             "none",              "none",             "none",            0.0, 3400, 260, 0.14, "harbor"),
    ("amb_aurea_nexo_loop",       "none",             "none",              "none",             "none",            0.0, 3600, 340, 0.16, "city"),
    ("amb_dream_world_loop",      "dream_cloud",      "pad_halo_d3",       "celesta_chime",    "choir_aah_d3",    2.0, 4200, 420, 0.40, "dream"),
    ("amb_space_deep_loop",       "cosmic_veil",      "fx_atmos_d3",       "pad_bowed_glass_c3","fx_echoes_d3",   -4.0, 2800, 160, 0.40, "space"),
    ("amb_secret_sanctuary_loop", "golden_heart",     "choir_aah_d3",      "fx_crystal_chord", "harp_cmaj9",      0.0, 4100, 350, 0.40, "sanctuary"),
    ("amb_archon_base_loop",      "archon_cathedral", "choir_low_c2",      "pad_choir_a2",     "tubular_bell_d3", -3.0, 2100, 130, 0.38, "archon"),
]


def _rms_norm(x: np.ndarray, target_rms: float = 1.0) -> np.ndarray:
    rms = float(np.sqrt(np.mean(x * x) + 1e-12))
    return (x * (target_rms / max(1e-9, rms))).astype(np.float32)


def _stereo_noise_bed(n: int, rng: np.random.Generator, kind: str = "pink", corr: float = 0.35) -> np.ndarray:
    """Independent stereo noise streams anchored with a shared center (zero comb filtering)."""
    gen = pink_noise if kind == "pink" else brown_noise
    c = _rms_norm(gen(n, rng))
    l = _rms_norm(gen(n, rng))
    r = _rms_norm(gen(n, rng))
    w_c = math.sqrt(max(0.0, min(1.0, corr)))
    w_s = math.sqrt(max(0.0, 1.0 - w_c * w_c))
    out = np.stack([w_c * c + w_s * l, w_c * c + w_s * r], axis=1)
    return _rms_norm(out, 1.0)


def _smooth_stochastic_env(n: int, cutoff_hz: float, rng: np.random.Generator, lo: float = 0.0, hi: float = 1.0) -> np.ndarray:
    """Circular Gaussian-smoothed random modulation curve in [lo, hi] (non-periodic, zero ringing)."""
    w = rng.standard_normal(n).astype(np.float64)
    spec = np.fft.rfft(w)
    f = np.fft.rfftfreq(n, 1.0 / SR)
    spec *= np.exp(-0.5 * (f / max(0.05, cutoff_hz)) ** 2)
    y = np.fft.irfft(spec, n=n)
    y = (y - float(np.mean(y))) / (float(np.std(y)) + 1e-9)
    # Softly map to [0, 1] without hard clipping
    u = 0.5 + 0.5 * np.tanh(y * 0.78)
    return (lo + (hi - lo) * u).astype(np.float32)


def _apply_diffuse_air_reverb(x: np.ndarray, rng: np.random.Generator, rt60_sec: float = 0.50, lp_hz: float = 2500.0, wet: float = 0.18) -> np.ndarray:
    """Pure non-tonal diffuse outdoor stereo reverb (no shimmer sine tones, no discrete comb spikes)."""
    from scipy.signal import fftconvolve

    st = ensure_stereo(x)
    n_ir = int(SR * min(1.2, rt60_sec * 1.15))
    t = np.arange(n_ir, dtype=np.float32) / SR
    decay = np.exp(-6.907755 * t / max(0.20, rt60_sec))
    atk_n = max(16, int(0.024 * SR))
    decay[:atk_n] *= 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, atk_n, dtype=np.float32))
    ir = np.stack([
        rng.standard_normal(n_ir).astype(np.float32) * decay,
        rng.standard_normal(n_ir).astype(np.float32) * decay,
    ], axis=1)
    ir = butter_lp(ir, lp_hz, order=2)
    # True L2 impulse-response normalization: unit energy gain per channel for broadband noise
    ir[:, 0] /= max(1e-6, float(np.sqrt(np.sum(ir[:, 0] ** 2))))
    ir[:, 1] /= max(1e-6, float(np.sqrt(np.sum(ir[:, 1] ** 2))))
    wl = fftconvolve(st[:, 0], ir[:, 0], mode="full")[:len(st)]
    wr = fftconvolve(st[:, 1], ir[:, 1], mode="full")[:len(st)]
    dry_mix = math.sqrt(max(0.0, 1.0 - wet * wet))
    out = st * dry_mix + np.stack([wl, wr], axis=1) * wet
    return out.astype(np.float32)


def _build_city_ambience(rng: np.random.Generator, raw_dur: float = 18.0, loop_dur: float = 15.6) -> np.ndarray:
    """Aurea-Nexo: 100% non-musical sky-terrace breeze, fountain/canal water, plaza murmur, distant air-shuttle."""
    n = int(SR * raw_dur)
    t = np.arange(n, dtype=np.float32) / SR
    omega1 = TWO_PI / loop_dur
    omega2 = TWO_PI / (loop_dur * 0.5)
    buf = np.zeros((n, 2), dtype=np.float32)

    # 1. Gentle high-altitude breeze across stone terraces (180..1100 Hz)
    breeze_main = _rms_norm(butter_bp(_stereo_noise_bed(n, rng, "pink", corr=0.38), 180.0, 1100.0, order=2), 1.0)
    breeze_warm = _rms_norm(butter_bp(_stereo_noise_bed(n, rng, "brown", corr=0.45), 140.0, 460.0, order=2), 1.0)
    breeze_drift = _smooth_stochastic_env(n, 0.22, rng, 0.72, 1.0)
    breeze_lfo = 0.80 + 0.20 * np.sin(omega2 * t + float(rng.uniform(0.0, TWO_PI)))
    pan_b = 0.26 * np.sin(omega1 * t + float(rng.uniform(0.0, TWO_PI)))
    breeze_l = (0.52 - 0.36 * pan_b) * breeze_lfo * breeze_drift
    breeze_r = (0.52 + 0.36 * pan_b) * breeze_lfo * breeze_drift
    breeze_gain = np.stack([breeze_l, breeze_r], axis=1).astype(np.float32)
    buf += (breeze_main * 0.58 + breeze_warm * 0.34) * breeze_gain

    # 2. Subtle crystal canal water / fountain bed (broad filtered noise + sparse non-tonal splash bursts)
    water_bed = _rms_norm(butter_bp(_stereo_noise_bed(n, rng, "pink", corr=0.22), 420.0, 2200.0, order=1), 1.0)
    water_soft = _rms_norm(butter_bp(_stereo_noise_bed(n, rng, "pink", corr=0.30), 260.0, 1200.0, order=2), 1.0)
    babble_l = _smooth_stochastic_env(n, 5.5, rng, 0.68, 1.08) * _smooth_stochastic_env(n, 0.65, rng, 0.78, 1.0)
    babble_r = _smooth_stochastic_env(n, 5.8, rng, 0.68, 1.08) * _smooth_stochastic_env(n, 0.65, rng, 0.78, 1.0)
    buf += (water_bed * 0.19 + water_soft * 0.15) * np.stack([babble_l, babble_r], axis=1).astype(np.float32)

    for _ in range(16):
        dur = float(rng.uniform(0.055, 0.19))
        gn = max(64, int(round(dur * SR)))
        lo_hz = float(rng.uniform(560.0, 1250.0))
        hi_hz = float(rng.uniform(max(lo_hz + 450.0, 1300.0), 2900.0))
        burst = _rms_norm(butter_bp(pink_noise(gn, rng), lo_hz, hi_hz, order=1), 1.0)[:, 0]
        # Purely non-tonal organic splash/trickle envelope
        flut = _smooth_stochastic_env(gn, float(rng.uniform(14.0, 28.0)), rng, 0.35, 1.0)
        env = smooth_ar_env(gn, dur * float(rng.uniform(0.12, 0.28)), dur * float(rng.uniform(0.45, 0.72)))
        sp = pan_mono(burst * flut * env, float(rng.uniform(-0.72, 0.72)))
        mix_at(buf, sp, float(rng.uniform(0.8, loop_dur - 0.9)), gain=float(rng.uniform(0.06, 0.125)))

    # 3. Very soft, distant, warm open-plaza murmur (wide diffused noise, zero voice/formants/drone)
    murmur_l = _rms_norm(butter_bp(pink_noise(n, rng), 210.0, 1250.0, order=1), 1.0)[:, 0]
    murmur_r = _rms_norm(butter_bp(pink_noise(n, rng), 210.0, 1250.0, order=1), 1.0)[:, 0]
    murmur_c = _rms_norm(butter_bp(brown_noise(n, rng), 180.0, 880.0, order=2), 1.0)[:, 0]
    md_l = _smooth_stochastic_env(n, 0.42, rng, 0.62, 1.0)
    md_r = _smooth_stochastic_env(n, 0.42, rng, 0.62, 1.0)
    murmur_st = np.stack([
        (0.55 * murmur_c + 0.83 * murmur_l) * md_l,
        (0.55 * murmur_c + 0.83 * murmur_r) * md_r,
    ], axis=1).astype(np.float32)
    buf += _rms_norm(murmur_st, 0.20)

    # 4. Occasional distant cushioned air-shuttle glide-by (low gentle bandpass whoosh, zero whine)
    for start_sec, direction in ((1.9, 1.0), (9.7, -1.0)):
        dur = 3.5
        sn = int(round(dur * SR))
        u = np.linspace(0.0, 1.0, sn, dtype=np.float32)
        src = _rms_norm(0.65 * brown_noise(sn, rng) + 0.35 * pink_noise(sn, rng), 1.0)
        b_app = _rms_norm(butter_bp(src, 125.0, 380.0, order=2), 1.0)[:, 0]
        b_mid = _rms_norm(butter_bp(src, 210.0, 680.0, order=2), 1.0)[:, 0]
        b_dep = _rms_norm(butter_bp(src, 100.0, 290.0, order=2), 1.0)[:, 0]
        w_app = np.clip(1.0 - 2.0 * u, 0.0, 1.0)
        w_dep = np.clip(2.0 * u - 1.0, 0.0, 1.0)
        w_mid = 1.0 - np.abs(2.0 * u - 1.0)
        whoosh = (b_app * np.sqrt(w_app) + b_mid * np.sqrt(w_mid) + b_dep * np.sqrt(w_dep))
        bell = (0.5 - 0.5 * np.cos(TWO_PI * u)) ** 1.45
        pan = direction * (-0.68 + 1.36 * u)
        angle = (pan + 1.0) * (math.pi * 0.25)
        sh_st = np.stack([whoosh * bell * np.cos(angle), whoosh * bell * np.sin(angle)], axis=1).astype(np.float32)
        mix_at(buf, sh_st, start_sec, gain=0.34)

    return _apply_diffuse_air_reverb(buf, rng, rt60_sec=0.48, lp_hz=2600.0, wet=0.18)


def _build_harbor_ambience(rng: np.random.Generator, raw_dur: float = 18.0, loop_dur: float = 15.6) -> np.ndarray:
    """Porto Livre de ANU: 100% non-musical ocean surf/foam (7.8s swell), sea breeze, timber dock creaks/rigging."""
    n = int(SR * raw_dur)
    t = np.arange(n, dtype=np.float32) / SR
    wave_period = loop_dur * 0.5  # 7.8s -> exactly 2 seamless wave cycles per 15.6s loop
    omega1 = TWO_PI / loop_dur
    buf = np.zeros((n, 2), dtype=np.float32)

    # 1. Gentle slow ocean surf & shoreline foam wash (60..2400 Hz)
    phi_swell = np.mod(t / wave_period, 1.0)
    # Asymmetrical natural wave envelope: smooth approach peaking at 0.34, gentle receding wash
    swell_curve = np.where(
        phi_swell < 0.34,
        0.5 - 0.5 * np.cos(math.pi * phi_swell / 0.34),
        0.5 + 0.5 * np.cos(math.pi * (phi_swell - 0.34) / 0.66),
    ).astype(np.float32) ** 1.35

    phi_foam = np.mod((t - 0.42) / wave_period, 1.0)
    foam_curve = np.where(
        phi_foam < 0.24,
        0.5 - 0.5 * np.cos(math.pi * phi_foam / 0.24),
        0.5 + 0.5 * np.cos(math.pi * (phi_foam - 0.24) / 0.76),
    ).astype(np.float32) ** 1.65

    phi_retreat = np.mod((t - 1.35) / wave_period, 1.0)
    retreat_curve = np.where(
        phi_retreat < 0.30,
        0.5 - 0.5 * np.cos(math.pi * phi_retreat / 0.30),
        0.5 + 0.5 * np.cos(math.pi * (phi_retreat - 0.30) / 0.70),
    ).astype(np.float32) ** 1.5

    surf_drift = _smooth_stochastic_env(n, 0.25, rng, 0.84, 1.08)
    wave_pan = 0.26 * np.sin(TWO_PI * t / wave_period + 0.4)
    pan_l = np.sqrt(np.clip(0.5 - 0.5 * wave_pan, 0.05, 0.95)).astype(np.float32)
    pan_r = np.sqrt(np.clip(0.5 + 0.5 * wave_pan, 0.05, 0.95)).astype(np.float32)

    swell_noise = _rms_norm(butter_bp(_stereo_noise_bed(n, rng, "brown", corr=0.48), 60.0, 460.0, order=2), 1.0)
    foam_noise = _rms_norm(butter_bp(_stereo_noise_bed(n, rng, "pink", corr=0.28), 380.0, 2400.0, order=2), 1.0)
    retreat_noise = _rms_norm(butter_bp(_stereo_noise_bed(n, rng, "pink", corr=0.32), 220.0, 1250.0, order=1), 1.0)

    swell_env = (0.36 + 0.64 * swell_curve) * surf_drift
    foam_env = (0.14 + 0.86 * foam_curve) * surf_drift
    retreat_env = (0.18 + 0.62 * retreat_curve) * surf_drift

    buf += swell_noise * 0.56 * np.stack([swell_env * pan_l, swell_env * pan_r], axis=1)
    buf += foam_noise * 0.32 * np.stack([foam_env * pan_l, foam_env * pan_r], axis=1)
    buf += retreat_noise * 0.22 * np.stack([retreat_env * pan_r, retreat_env * pan_l], axis=1)

    # 2. Warm sea breeze bed (160..1150 Hz)
    breeze = _rms_norm(butter_bp(_stereo_noise_bed(n, rng, "pink", corr=0.38), 160.0, 1150.0, order=2), 1.0)
    breeze_lfo = 0.78 + 0.22 * np.sin(omega1 * t + float(rng.uniform(0.0, TWO_PI)))
    breeze_drift = _smooth_stochastic_env(n, 0.20, rng, 0.78, 1.0)
    bp_pan = 0.22 * np.sin(omega1 * t + 1.8)
    b_l = np.sqrt(np.clip(0.5 - 0.5 * bp_pan, 0.1, 0.9)).astype(np.float32) * breeze_lfo * breeze_drift
    b_r = np.sqrt(np.clip(0.5 + 0.5 * bp_pan, 0.1, 0.9)).astype(np.float32) * breeze_lfo * breeze_drift
    buf += breeze * 0.30 * np.stack([b_l, b_r], axis=1)

    # 3. Subtle non-tonal distant rigging rustles (broad filtered noise flutter)
    for _ in range(5):
        dur = float(rng.uniform(0.16, 0.40))
        gn = max(64, int(round(dur * SR)))
        lo_hz = float(rng.uniform(480.0, 820.0))
        hi_hz = float(rng.uniform(1450.0, 2250.0))
        n_src = _rms_norm(butter_bp(pink_noise(gn, rng), lo_hz, hi_hz, order=1), 1.0)[:, 0]
        flutter = _smooth_stochastic_env(gn, float(rng.uniform(9.0, 16.0)), rng, 0.25, 1.0)
        env = smooth_ar_env(gn, dur * 0.28, dur * 0.48)
        mix_at(buf, pan_mono(n_src * flutter * env, float(rng.uniform(-0.78, 0.78))),
               float(rng.uniform(1.1, loop_dur - 1.3)), gain=float(rng.uniform(0.075, 0.13)))

    # 4. Subtle non-tonal timber dock creaks / hull shifts (broadband wood-friction bursts, zero tones)
    for _ in range(4):
        dur = float(rng.uniform(0.13, 0.30))
        gn = max(64, int(round(dur * SR)))
        low_body = _rms_norm(butter_bp(brown_noise(gn, rng), 90.0, 340.0, order=2), 1.0)[:, 0]
        fric = _rms_norm(butter_bp(pink_noise(gn, rng), 260.0, 920.0, order=2), 1.0)[:, 0]
        # Irregular stick-slip stochastic bursts (purely aperiodic)
        slip = _smooth_stochastic_env(gn, float(rng.uniform(18.0, 34.0)), rng, 0.05, 1.0) ** 1.8
        env = smooth_ar_env(gn, dur * 0.16, dur * 0.42)
        creak = (0.58 * low_body + 0.42 * fric) * slip * env
        mix_at(buf, pan_mono(creak, float(rng.uniform(-0.68, 0.68))),
               float(rng.uniform(1.2, loop_dur - 1.2)), gain=float(rng.uniform(0.12, 0.20)))

    return _apply_diffuse_air_reverb(buf, rng, rt60_sec=0.42, lp_hz=2400.0, wet=0.16)


def build_one_ambience(spec) -> tuple[str, dict, str]:
    name, ir, pad_a, pad_b, accent, semi, lp_hz, wind_hz, wet, kind = spec
    rng = seed_for("amb:" + name)
    raw_dur = 18.0
    n = int(SR * raw_dur)

    # Pure non-musical environmental soundscapes for hub cities (zero clash with Radio BGM)
    if kind in ("city", "harbor"):
        loop_dur = 15.6
        if kind == "city":
            buf = _build_city_ambience(rng, raw_dur=raw_dur, loop_dur=loop_dur)
            hp_hz = 55.0
            warmth_db = 0.6
        else:
            buf = _build_harbor_ambience(rng, raw_dur=raw_dur, loop_dur=loop_dur)
            hp_hz = 45.0
            warmth_db = 0.5
        buf = master_soft(
            buf,
            target_rms_db=-23.5,
            peak_ceiling_db=-3.0,
            hp_hz=hp_hz,
            lp_hz=lp_hz,
            warmth_db=warmth_db,
            is_loop=True,
            loop_crossfade_sec=raw_dur - loop_dur,
        )
        out = SFX_ROOT / "ambience" / f"{name}.ogg"
        qa, guid = encode_ogg(out, buf, mono=False, quality=5.0, is_loop=True, is_stereo_amb=True)
        return name, qa, guid

    buf = np.zeros((n, 2), dtype=np.float32)

    # Layer 1: Warm evolving FluidR3_GM harmonic pad swells
    for idx, off in enumerate([0.0, 4.5, 9.0, 13.5]):
        shift = semi + (0.0 if idx % 2 == 0 else 7.0 if kind in ("dream", "golden", "harbor") else -5.0 if idx == 2 else 0.0)
        p = pal(pad_a, shift, dur=7.5, gain=0.40)
        env = smooth_ar_env(len(p), 2.1, 2.5)
        mix_at(buf, p * env[:, None], off, gain=0.82)

    # Layer 2: Secondary mystical shimmer pad / voice
    for off in [1.8, 7.2, 12.6]:
        p = pal(pad_b, semi + rng.choice([0.0, 2.0, 7.0]), dur=5.6, gain=0.30)
        env = smooth_ar_env(len(p), 1.6, 2.0)
        mix_at(buf, p * env[:, None], off, gain=0.58)

    # Layer 3: Gentle organic wind / water / bellows bed
    t = np.arange(n, dtype=np.float32) / SR
    breathe = 0.55 + 0.45 * np.sin(TWO_PI * t / 9.0 + rng.uniform(0, 6.28))
    if kind in ("water", "deep_water", "mist_sea"):
        sea = pal("seashore_bed", semi * 0.25 - 4.0, dur=raw_dur, gain=0.35)
        sea = butter_lp(sea, 1100.0 if kind == "deep_water" else 2100.0)
        mix_at(buf, sea * breathe[:, None], 0.0, gain=0.75)
    elif kind == "forge":
        br = brown_noise(n, rng)
        br = butter_bp(br, 60.0, 320.0)
        mix_at(buf, br * (0.6 + 0.4 * np.sin(TWO_PI * t / 6.0))[:, None], 0.0, gain=0.42)
    else:
        wn = pink_noise(n, rng)
        wn = butter_bp(wn, max(70.0, wind_hz * 0.55), min(1900.0, wind_hz * 2.8))
        pan_lfo = 0.35 * np.sin(TWO_PI * t / 11.0)
        wn_st = np.stack([
            to_mono(wn) * (0.5 - 0.5 * pan_lfo) * breathe,
            to_mono(wn) * (0.5 + 0.5 * pan_lfo) * breathe,
        ], axis=1).astype(np.float32)
        mix_at(buf, wn_st, 0.0, gain=0.28)

    # Layer 4: Delicate environmental story accents (droplets, glass chimes, bells, distant song)
    n_accents = 10 if kind in ("cavern", "jungle", "city", "dream", "glass_desert") else 6
    for i in range(n_accents):
        off = float(rng.uniform(0.6, raw_dur - 3.2))
        pan = float(rng.uniform(-0.7, 0.7))
        if kind in ("cavern", "water", "jungle", "city") and i % 2 == 0:
            d = synth_droplet(float(rng.uniform(420.0, 980.0)), dur_sec=0.35, pan=pan)
            mix_at(buf, d, off, gain=0.18)
        else:
            note_st = float(rng.choice([0.0, 2.0, 5.0, 7.0, 9.0, 12.0])) + semi
            ch = pal(accent, note_st, dur=3.2, gain=0.24)
            ch_m = pan_mono(to_mono(ch), pan)
            mix_at(buf, ch_m, off, gain=0.48)

    buf = apply_reverb(buf, ir, wet=wet, tail_sec=0.0)
    buf = master_soft(
        buf,
        target_rms_db=-20.5,
        peak_ceiling_db=-2.2,
        hp_hz=30.0,
        lp_hz=min(7600.0, lp_hz * 1.45),
        is_loop=True,
        loop_crossfade_sec=2.4,
    )
    out = SFX_ROOT / "ambience" / f"{name}.ogg"
    qa, guid = encode_ogg(out, buf, mono=False, quality=5.0, is_loop=True, is_stereo_amb=True)
    return name, qa, guid


# ==============================================================================
# 2. DROP-INS DE VAEL-MORA (9 ARQUIVOS EM Resources/Audio/VaelMora/*.ogg)
# ==============================================================================

def build_vaelmora_dropins() -> dict:
    res = {}
    VAEL_DIR.mkdir(parents=True, exist_ok=True)
    rng = seed_for("vaelmora_dropins")

    def save(stem: str, audio: np.ndarray, stereo: bool = False, is_loop: bool = False, rms_db: float = -18.0, lp_hz: float = 4200.0):
        x = master_soft(audio, target_rms_db=rms_db, peak_ceiling_db=-1.8, lp_hz=lp_hz, is_loop=is_loop)
        qa, guid = encode_ogg(VAEL_DIR / f"{stem}.ogg", x, mono=not stereo, quality=5.5, is_loop=is_loop, is_stereo_amb=stereo)
        res[f"VaelMora/{stem}"] = qa

    # sfx_estalo_vacuo: velvety underwater suction + warm sub-thump
    b = np.zeros((int(SR * 0.9), 2), dtype=np.float32)
    mix_at(b, synth_fluid_puff(0.32, 950.0, 220.0, 2.2, rng, 0.14, 0.08), 0.0, 0.55)
    mix_at(b, pal("timpani_g1", -3.0, 0.55, 0.85), 0.20, 0.80)
    mix_at(b, synth_droplet(190.0, 0.35), 0.21, 0.50)
    save("sfx_estalo_vacuo", apply_reverb(b, "underwater_vael", 0.36, 0.3), lp_hz=2600.0)

    # sfx_bracada: silky water stroke
    b = np.zeros((int(SR * 0.65), 2), dtype=np.float32)
    mix_at(b, synth_fluid_puff(0.42, 420.0, 260.0, 1.4, rng, 0.12, 0.22), 0.0, 0.85)
    mix_at(b, synth_droplet(360.0, 0.22, -0.3), 0.14, 0.25)
    mix_at(b, synth_droplet(480.0, 0.20, 0.3), 0.26, 0.18)
    save("sfx_bracada", apply_reverb(b, "underwater_vael", 0.28, 0.2), rms_db=-20.0, lp_hz=2200.0)

    # sfx_impact_deep
    b = np.zeros((int(SR * 1.1), 2), dtype=np.float32)
    mix_at(b, pal("timpani_g1", -5.0, 0.9, 1.0), 0.0, 0.9)
    mix_at(b, pal("contrabass_c1", -2.0, 0.8, 0.65), 0.0, 0.6)
    mix_at(b, synth_fluid_puff(0.45, 380.0, 110.0, 1.2, rng, 0.02, 0.30), 0.0, 0.55)
    save("sfx_impact_deep", apply_reverb(b, "underwater_vael", 0.40, 0.35), lp_hz=1800.0)

    # sfx_impact
    b = np.zeros((int(SR * 0.65), 2), dtype=np.float32)
    mix_at(b, pal("taiko_c2", 2.0, 0.45, 0.8), 0.0, 0.8)
    mix_at(b, synth_modal_bell(0.38, 220.0, [(1.0, 0.7, 0.12), (2.4, 0.3, 0.08)], strike_softness=0.008), 0.0, 0.55)
    save("sfx_impact", apply_reverb(b, "underwater_vael", 0.30, 0.22), lp_hz=2800.0)

    # sfx_ring_deny: soft mystical low wood/bell double-tap (replaces harsh square wave!)
    b = np.zeros((int(SR * 0.8), 2), dtype=np.float32)
    mix_at(b, synth_modal_bell(0.32, 233.0, [(1.0, 0.85, 0.16), (1.5, 0.28, 0.12)]), 0.0, 0.8)
    mix_at(b, synth_modal_bell(0.42, 196.0, [(1.0, 0.90, 0.24), (1.5, 0.25, 0.15)]), 0.16, 0.85)
    save("sfx_ring_deny", apply_reverb(b, "cavern_crystal", 0.30, 0.22), lp_hz=2400.0)

    # sfx_chime: celestial Vael-Mora bell-harp chord
    b = np.zeros((int(SR * 2.4), 2), dtype=np.float32)
    mix_at(b, pal("celesta_chime", 0.0, 2.0, 0.7), 0.0, 0.85)
    mix_at(b, pal("harp_cmaj9", 2.0, 2.1, 0.6), 0.03, 0.70)
    mix_at(b, synth_granular_shimmer(pal("fx_crystal_c5", 0.0, 1.5), 1.8, rng, density=14), 0.08, 0.38)
    save("sfx_chime", apply_reverb(b, "golden_heart", 0.44, 0.45), stereo=True, lp_hz=5200.0)

    # sfx_acid_hiss: gentle bioluminescent bubble/mist sizzle
    b = np.zeros((int(SR * 1.4), 2), dtype=np.float32)
    mix_at(b, synth_fluid_puff(1.1, 2100.0, 720.0, 1.6, rng, 0.08, 0.45), 0.0, 0.62)
    for k in range(7):
        mix_at(b, synth_droplet(float(rng.uniform(460.0, 1280.0)), 0.18, float(rng.uniform(-0.4, 0.4))), float(rng.uniform(0.05, 0.95)), 0.28)
    save("sfx_acid_hiss", apply_reverb(b, "underwater_vael", 0.34, 0.28), lp_hz=3400.0)

    # amb_subaquatico (seamless stereo loop)
    amb_spec = ("amb_subaquatico", "underwater_vael", "choir_ooh_dm", "cello_c2", "fx_echoes_d3", -8.0, 1450, 150, 0.38, "deep_water")
    _, _, _ = build_one_ambience(amb_spec)
    amb_src = SFX_ROOT / "ambience/amb_subaquatico.ogg"
    # Move/copy to VaelMora/amb_subaquatico.ogg cleanly
    if amb_src.exists():
        import shutil
        dst = VAEL_DIR / "amb_subaquatico.ogg"
        shutil.move(str(amb_src), str(dst))
        Path(str(amb_src) + ".meta").unlink(missing_ok=True)
        from dsp_core import write_audio_ogg_meta
        write_audio_ogg_meta(dst, is_loop=True, is_stereo_amb=True)
        res["VaelMora/amb_subaquatico"] = {"kb": round(dst.stat().st_size / 1024.0, 1), "moved_from": "ambience"}

    # vo_slime_graves: deep velvety resonant aquatic call
    v = synth_formant_voice(
        1.55, 76.0, 42.0, [(165, 85, 1.0), (360, 110, 0.72), (740, 170, 0.28)],
        rng, breath=0.20, sub_gain=0.45, vibrato_hz=2.8, vibrato_depth=0.025, attack_sec=0.14, release_sec=0.35, wobble_hz=3.5
    )
    mix_at(v, pal("cello_c2", -5.0, 1.4, 0.42), 0.05, 0.55)
    save("vo_slime_graves", apply_reverb(v, "underwater_vael", 0.42, 0.40), lp_hz=1900.0)
    return res


# ==============================================================================
# 3. BIBLIOTECA DE EFEITOS GERAIS MISTICOS (36 CLIPES)
# ==============================================================================

def build_general_mystic() -> dict:
    res = {}
    out_dir = SFX_ROOT / "mystic_general"
    out_dir.mkdir(parents=True, exist_ok=True)

    def make(name: str, dur: float, ir: str, stereo: bool, rms_db: float, lp_hz: float, build_fn):
        rng = seed_for("gen:" + name)
        buf = np.zeros((int(SR * dur), 2), dtype=np.float32)
        build_fn(buf, rng)
        buf = apply_reverb(buf, ir, wet=0.34 if stereo else 0.24, tail_sec=0.28)
        buf = master_soft(buf, target_rms_db=rms_db + 2.0, peak_ceiling_db=-1.6, lp_hz=min(7800.0, lp_hz * 1.45))
        qa, _ = encode_ogg(out_dir / f"gen_{name}.ogg", buf, mono=not stereo, quality=5.5, is_stereo_amb=stereo)
        res[f"mystic_general/gen_{name}"] = qa

    # UI veludo & cristal
    make("ui_hover_soft", 0.14, "golden_heart", True, -26.0, 4400, lambda b, r: mix_at(b, synth_modal_bell(0.11, 880, [(1.0, 0.7, 0.04), (2.0, 0.22, 0.025)], strike_softness=0.008), 0, 0.8))
    make("ui_click_crystal", 0.22, "cavern_crystal", True, -21.0, 4600, lambda b, r: (mix_at(b, pal("celesta_c5", 5, 0.18, 0.65), 0, 0.8), mix_at(b, synth_modal_bell(0.16, 660, [(1.0, 0.8, 0.06), (1.5, 0.35, 0.05)], strike_softness=0.005), 0, 0.55)))
    make("ui_tab_silk", 0.24, "golden_heart", True, -22.5, 4200, lambda b, r: (mix_at(b, pal("kalimba_c4", 7, 0.2, 0.6), 0, 0.75), mix_at(b, synth_fluid_puff(0.14, 1400, 2200, 2.0, r, 0.02, 0.08), 0, 0.22)))
    make("ui_modal_open", 0.62, "dream_cloud", True, -21.0, 4500, lambda b, r: (mix_at(b, pal("harp_cmaj9", 0, 0.58, 0.55), 0, 0.8), mix_at(b, synth_fluid_puff(0.28, 600, 1800, 1.5, r, 0.08, 0.14), 0, 0.32)))
    make("ui_modal_close", 0.45, "dream_cloud", True, -22.0, 3600, lambda b, r: (mix_at(b, pal("harp_am9", -2, 0.42, 0.48), 0, 0.75), mix_at(b, synth_fluid_puff(0.24, 1500, 480, 1.5, r, 0.03, 0.16), 0, 0.30)))
    make("ui_confirm_chime", 0.72, "golden_heart", True, -19.5, 4800, lambda b, r: (mix_at(b, pal("celesta_c5", 0, 0.5, 0.65), 0, 0.8), mix_at(b, pal("celesta_e5", 3, 0.58, 0.65), 0.08, 0.85)))
    make("ui_error_soft", 0.50, "canyon_khardun", True, -20.5, 2200, lambda b, r: (mix_at(b, synth_modal_bell(0.25, 246, [(1.0, 0.9, 0.14), (1.41, 0.22, 0.09)]), 0, 0.8), mix_at(b, synth_modal_bell(0.32, 207, [(1.0, 0.9, 0.18), (1.41, 0.20, 0.11)]), 0.14, 0.85)))
    make("ui_coin_shimmer", 0.68, "golden_heart", True, -20.0, 5200, lambda b, r: (mix_at(b, pal("musicbox_c5", 7, 0.5, 0.6), 0, 0.8), mix_at(b, pal("musicbox_c5", 12, 0.55, 0.55), 0.07, 0.85), mix_at(b, pal("musicbox_c5", 16, 0.55, 0.42), 0.14, 0.7)))
    make("ui_equip_seal", 0.58, "cavern_crystal", True, -19.5, 4300, lambda b, r: (mix_at(b, pal("vibraphone_c4", 5, 0.48, 0.65), 0, 0.8), mix_at(b, synth_modal_bell(0.3, 523, [(1.0, 0.7, 0.16), (2.0, 0.28, 0.10)]), 0.04, 0.6)))
    make("ui_skill_ready", 0.65, "golden_heart", True, -20.5, 4800, lambda b, r: (mix_at(b, pal("celesta_chime", 0, 0.58, 0.55), 0, 0.75), mix_at(b, pal("harp_g4", 7, 0.55, 0.48), 0.05, 0.7)))
    make("ui_quest_complete", 2.40, "golden_heart", True, -18.0, 5000, lambda b, r: (mix_at(b, pal("harp_cmaj9", 0, 2.0, 0.65), 0, 0.8), mix_at(b, pal("choir_ooh_c3", 0, 2.1, 0.52), 0.08, 0.72), mix_at(b, pal("celesta_chime", 5, 1.9, 0.6), 0.22, 0.78), mix_at(b, synth_granular_shimmer(pal("fx_crystal_chord", 0, 1.5), 1.8, r, 14), 0.25, 0.4)))
    make("ui_save_seal", 1.15, "dream_cloud", True, -20.5, 4400, lambda b, r: (mix_at(b, pal("pad_halo_d3", 0, 1.0, 0.52), 0, 0.7), mix_at(b, pal("celesta_c5", 0, 0.8, 0.55), 0.02, 0.75), mix_at(b, pal("celesta_e5", 7, 0.85, 0.55), 0.18, 0.75)))

    # Mundo, recompensa & exploracao
    make("world_loot_drop", 0.62, "cavern_crystal", False, -19.5, 4800, lambda b, r: (mix_at(b, pal("musicbox_c5", 4, 0.45, 0.62), 0, 0.85), mix_at(b, synth_droplet(780, 0.24), 0.04, 0.45)))
    make("world_item_pickup", 0.52, "golden_heart", True, -19.5, 4900, lambda b, r: (mix_at(b, pal("harp_g4", 0, 0.4, 0.6), 0, 0.8), mix_at(b, pal("celesta_e5", 4, 0.44, 0.55), 0.08, 0.85)))
    make("world_chest_open", 1.55, "cavern_crystal", True, -18.5, 4700, lambda b, r: (mix_at(b, synth_fluid_puff(0.45, 320, 1400, 1.5, r, 0.08, 0.25), 0, 0.45), mix_at(b, pal("harp_am9", 0, 1.3, 0.68), 0.08, 0.85), mix_at(b, pal("celesta_chime", 0, 1.2, 0.55), 0.22, 0.75)))
    make("world_chest_super", 2.65, "golden_heart", True, -17.5, 5100, lambda b, r: (mix_at(b, pal("harp_cmaj9", 0, 2.2, 0.72), 0, 0.88), mix_at(b, pal("choir_aah_d3", 5, 2.3, 0.56), 0.12, 0.78), mix_at(b, pal("fx_crystal_chord", 0, 2.2, 0.60), 0.24, 0.80), mix_at(b, synth_granular_shimmer(pal("celesta_chime", 0, 1.5), 2.1, r, 18), 0.2, 0.45)))
    make("world_checkpoint_bloom", 2.10, "dream_cloud", True, -18.5, 4600, lambda b, r: (mix_at(b, pal("pad_halo_d3", 0, 1.85, 0.62), 0, 0.8), mix_at(b, pal("tubular_bell_c4", 0, 1.8, 0.45), 0.04, 0.6), mix_at(b, pal("celesta_chime", 0, 1.6, 0.52), 0.18, 0.72)))
    make("world_portal_enter", 2.20, "cosmic_veil", True, -18.0, 4400, lambda b, r: (mix_at(b, pal("rev_cymbal_c3", 0, 1.4, 0.42), 0, 0.55), mix_at(b, synth_fluid_puff(1.6, 260, 1900, 1.6, r, 0.55, 0.65), 0, 0.55), mix_at(b, pal("pad_sweep_c3", 0, 1.8, 0.62), 0.12, 0.8), mix_at(b, synth_granular_shimmer(pal("fx_crystal_c5", 0, 1.5), 1.8, r, 18), 0.25, 0.42)))
    make("world_rest_lullaby", 2.40, "dream_cloud", True, -19.5, 4200, lambda b, r: (mix_at(b, pal("pad_warm_c3", 0, 2.2, 0.55), 0, 0.75), mix_at(b, pal("harp_cmaj9", -5, 2.0, 0.52), 0.05, 0.72), mix_at(b, pal("flute_d5", -5, 1.7, 0.36), 0.4, 0.6)))
    make("world_forge_chime", 1.25, "forge_ferrum", False, -18.0, 4200, lambda b, r: (mix_at(b, pal("tubular_bell_c4", -2, 1.1, 0.62), 0, 0.72), mix_at(b, synth_modal_bell(0.75, 440, [(1.0, 0.85, 0.22), (2.75, 0.45, 0.14), (4.1, 0.20, 0.08)], strike_softness=0.006), 0, 0.82), mix_at(b, synth_fluid_puff(0.55, 900, 320, 1.4, r, 0.03, 0.35), 0.03, 0.38)))

    # Magia / heroi / progressao suaves
    make("level_up_celestial", 2.85, "golden_heart", True, -17.5, 5100, lambda b, r: (mix_at(b, pal("harp_cmaj9", 0, 2.4, 0.72), 0, 0.85), mix_at(b, pal("choir_aah_d3", 2, 2.5, 0.58), 0.15, 0.78), mix_at(b, pal("celesta_chime", 7, 2.2, 0.62), 0.28, 0.80), mix_at(b, pal("tubular_bell_c4", 7, 2.2, 0.42), 0.32, 0.55), mix_at(b, synth_granular_shimmer(pal("fx_crystal_chord", 5, 1.8), 2.3, r, 22), 0.2, 0.46)))
    make("heal_dew_choir", 1.65, "dream_cloud", True, -19.0, 4600, lambda b, r: (mix_at(b, pal("choir_ooh_c3", 2, 1.45, 0.56), 0, 0.78), mix_at(b, pal("harp_cmaj9", 0, 1.4, 0.55), 0.04, 0.72), mix_at(b, synth_droplet(660, 0.32, -0.3), 0.16, 0.3), mix_at(b, synth_droplet(880, 0.32, 0.3), 0.34, 0.3)))
    make("shield_aether_bloom", 1.35, "quantum_nozero", True, -18.5, 4500, lambda b, r: (mix_at(b, pal("pad_bowed_glass_d4", -2, 1.2, 0.60), 0, 0.78), mix_at(b, pal("fx_crystal_chord", 0, 1.15, 0.48), 0.06, 0.65), mix_at(b, synth_fluid_puff(0.8, 420, 1600, 1.8, r, 0.12, 0.4), 0, 0.35)))
    make("buff_astral_shimmer", 1.30, "golden_heart", True, -19.0, 4800, lambda b, r: (mix_at(b, pal("vibraphone_c4", 7, 1.1, 0.6), 0, 0.78), mix_at(b, synth_granular_shimmer(pal("celesta_chime", 0, 1.2), 1.15, r, 16), 0.05, 0.5)))
    make("crit_harmonic_ring", 0.78, "golden_heart", True, -18.0, 4900, lambda b, r: (mix_at(b, pal("tubular_bell_c4", 5, 0.65, 0.55), 0, 0.72), mix_at(b, synth_modal_bell(0.55, 587, [(1.0, 0.85, 0.25), (1.5, 0.5, 0.18), (2.0, 0.3, 0.12)], strike_softness=0.005), 0, 0.8), mix_at(b, pal("taiko_c2", 4, 0.35, 0.52), 0, 0.55)))
    make("magic_cast_velvet", 1.35, "dream_cloud", True, -18.5, 4400, lambda b, r: (mix_at(b, pal("pad_halo_d3", 2, 1.1, 0.55), 0, 0.72), mix_at(b, synth_fluid_puff(0.95, 380, 1650, 1.8, r, 0.22, 0.42), 0, 0.45), mix_at(b, pal("fx_crystal_chord", 2, 1.05, 0.42), 0.16, 0.62), mix_at(b, synth_granular_shimmer(pal("celesta_e5", 0, 1.0), 1.1, r, 12), 0.1, 0.38)))

    # Espaco & Naves (suaves, sci-fi mistico)
    make("space_warp_jump", 2.40, "cosmic_veil", True, -18.0, 4200, lambda b, r: (mix_at(b, synth_fluid_puff(1.9, 180, 2100, 1.7, r, 0.65, 0.75), 0, 0.62), mix_at(b, pal("pad_sweep_c3", -2, 2.0, 0.65), 0.08, 0.82), mix_at(b, pal("fx_scifi_c3", 0, 1.8, 0.42), 0.15, 0.55), mix_at(b, pal("timpani_g1", -4, 1.1, 0.52), 0.65, 0.65)))
    make("space_target_lock", 0.38, "quantum_nozero", True, -21.0, 4400, lambda b, r: (mix_at(b, synth_modal_bell(0.22, 520, [(1.0, 0.8, 0.08), (1.5, 0.35, 0.05)]), 0, 0.75), mix_at(b, synth_modal_bell(0.24, 780, [(1.0, 0.8, 0.09)]), 0.09, 0.78)))
    make("space_dock_latch", 1.55, "cosmic_veil", True, -19.0, 3600, lambda b, r: (mix_at(b, pal("horn_c3", 0, 1.2, 0.45), 0.04, 0.62), mix_at(b, synth_fluid_puff(0.7, 680, 180, 1.6, r, 0.12, 0.32), 0, 0.45), mix_at(b, pal("celesta_c5", 0, 0.8, 0.42), 0.42, 0.65)))
    make("space_skill_cast", 1.25, "cosmic_veil", True, -18.5, 4500, lambda b, r: (mix_at(b, pal("fx_scifi_c3", 4, 1.0, 0.55), 0, 0.72), mix_at(b, pal("fx_crystal_chord", 5, 1.0, 0.46), 0.06, 0.65), mix_at(b, synth_fluid_puff(0.75, 420, 1850, 1.8, r, 0.12, 0.38), 0, 0.45)))

    # RTS / Base Conquista
    make("rts_build_mystic", 0.95, "golden_heart", True, -19.0, 4300, lambda b, r: (mix_at(b, pal("marimba_c4", 0, 0.35, 0.7), 0, 0.75), mix_at(b, pal("vibraphone_c4", 7, 0.72, 0.55), 0.06, 0.78), mix_at(b, pal("harp_cmaj9", 0, 0.8, 0.42), 0.1, 0.62)))
    make("rts_unit_ready", 0.85, "golden_heart", True, -19.5, 4300, lambda b, r: (mix_at(b, pal("horn_c3", 7, 0.7, 0.48), 0, 0.7), mix_at(b, pal("celesta_e5", 0, 0.62, 0.50), 0.05, 0.72)))
    make("rts_warning_horn", 1.40, "archon_cathedral", True, -19.0, 2700, lambda b, r: (mix_at(b, pal("horn_c3", -5, 1.25, 0.68), 0, 0.85), mix_at(b, pal("tubular_bell_d3", -2, 1.2, 0.45), 0.05, 0.6)))

    # Passos por bioma (super suaves & naturais!)
    make("step_crystal", 0.24, "cavern_crystal", False, -23.0, 4500, lambda b, r: (mix_at(b, synth_modal_bell(0.18, 920 + r.uniform(-90, 90), [(1.0, 0.65, 0.045), (2.2, 0.25, 0.03)], strike_softness=0.008), 0, 0.65), mix_at(b, synth_fluid_puff(0.12, 1200, 700, 1.8, r, 0.008, 0.08), 0, 0.45)))
    make("step_sand_glass", 0.26, "desert_miragem", False, -23.0, 3600, lambda b, r: (mix_at(b, synth_fluid_puff(0.18, 1600, 650, 1.2, r, 0.015, 0.11), 0, 0.85), mix_at(b, synth_modal_bell(0.12, 1400, [(1.0, 0.35, 0.03)], strike_softness=0.006), 0.02, 0.25)))
    make("step_spore_moss", 0.26, "jungle_selva", False, -23.0, 2600, lambda b, r: (mix_at(b, synth_fluid_puff(0.18, 380, 180, 1.4, r, 0.018, 0.12), 0, 0.85), mix_at(b, synth_droplet(320 + r.uniform(-40, 40), 0.12), 0.02, 0.28)))
    make("step_void_glass", 0.28, "rift_fenda", False, -22.5, 3800, lambda b, r: (mix_at(b, synth_modal_bell(0.22, 480 + r.uniform(-50, 50), [(1.0, 0.72, 0.08), (1.5, 0.3, 0.05)], strike_softness=0.009), 0, 0.62), mix_at(b, pal("pizz_c3", -5, 0.18, 0.38), 0, 0.42)))
    return res


# ==============================================================================
# 4. SINTETIZADOR DE VOZ / ACOES UNICO POR MONSTRO (100 ESPECIES!)
# ==============================================================================

def _scale_pitch_offset(scale_m: float, is_space: bool = False) -> float:
    """Monstros maiores -> registro mais grave/majestoso; menores -> cristalino/agil."""
    if is_space:
        t = (math.log(max(12.0, min(180.0, scale_m))) - math.log(24.0)) / (math.log(140.0) - math.log(24.0))
        return float(np.clip(3.5 - t * 14.0, -11.5, 4.5))
    t = (math.log(max(0.8, min(10.0, scale_m))) - math.log(1.6)) / (math.log(6.8) - math.log(1.6))
    return float(np.clip(5.0 - t * 13.0, -9.5, 5.5))


def _species_signature(species_id: str, archetype_text: str, biome: str, scale_m: float, tier: str, is_space: bool):
    rng = seed_for("sig:" + species_id)
    family = classify_family(species_id + " " + archetype_text, biome)
    ir = MAP_TO_REVERB.get(biome, "cosmic_veil" if is_space else "cavern_crystal")
    pitch_st = _scale_pitch_offset(scale_m, is_space=is_space) + float(rng.uniform(-2.2, 2.2))
    f0_base = 185.0 * (2.0 ** (pitch_st / 12.0))
    f0_base = max(46.0, min(460.0, f0_base))
    tier_mult = 1.0 if tier == "Normal" else 1.15 if tier == "Elite" else 1.32
    formants = [(f * float(rng.uniform(0.88, 1.14)), bw, g) for (f, bw, g) in FORMANT_SETS[family]]
    insts = FAMILY_INSTRUMENTS[family]
    return family, ir, pitch_st, f0_base, tier_mult, formants, insts


def synthesize_monster_action(
    species_id: str,
    action: str,
    archetype_text: str,
    biome: str,
    scale_m: float,
    tier: str,
    loco: str,
    out_ogg: Path,
    stereo: bool = False,
) -> tuple[dict, str]:
    rng = seed_for(f"{species_id}:{action}")
    family, ir, pitch_st, f0, tier_m, formants, insts = _species_signature(
        species_id, archetype_text, biome, scale_m, tier, is_space=(biome == "Space")
    )
    i_body, i_pad, i_accent, i_perc = insts
    is_loop = action == "idle_loop"
    is_flying = loco in ("Hovering", "Floating3D") or biome == "Space"

    # Durations crafted for natural, breathable pacing
    durs = {
        "spawn": 2.35 if tier != "Normal" else 1.85,
        "idle": 1.75,
        "idle_loop": 8.0,
        "aggro": 1.45,
        "attack": 0.95,
        "skill": 2.10 if tier != "Normal" else 1.70,
        "hurt": 0.72,
        "death": 2.55 if tier != "Normal" else 1.95,
    }
    dur = durs.get(action, 1.4)
    buf = np.zeros((int(SR * dur), 2), dtype=np.float32)

    if action == "spawn":
        # Materializacao eterea + chamada da especie + sub-onda mistica
        mix_at(buf, pal("rev_cymbal_c3", pitch_st * 0.25, dur * 0.75, 0.34), 0.0, 0.55)
        mix_at(buf, pal(i_pad, pitch_st, dur * 0.95, 0.52), 0.0, 0.75)
        mix_at(buf, synth_fluid_puff(dur * 0.65, 220, 1280 if is_flying else 720, 1.7, rng, 0.25, 0.4), 0.0, 0.48)
        v = synth_formant_voice(dur * 0.72, f0 * 0.72, f0 * 1.12, formants, rng, breath=0.25, sub_gain=0.35, attack_sec=0.22, release_sec=0.32)
        mix_at(buf, v, dur * 0.16, 0.65)
        mix_at(buf, pal(i_accent, pitch_st + 7.0, dur * 0.75, 0.42), 0.22, 0.6)
        if tier != "Normal":
            mix_at(buf, synth_granular_shimmer(pal(i_accent, pitch_st, 1.2), dur * 0.85, rng, density=14), 0.12, 0.40)

    elif action == "idle_loop":
        # Loop organico continuo para Bosses / Mini-Bosses
        for off in [0.0, 3.8]:
            p = pal(i_pad, pitch_st + (0.0 if off == 0.0 else 5.0), dur=5.2, gain=0.44)
            mix_at(buf, p * smooth_ar_env(len(p), 1.4, 1.6)[:, None], off, 0.75)
        v1 = synth_formant_voice(2.8, f0 * 0.85, f0 * 0.74, formants, rng, breath=0.34, sub_gain=0.38, vibrato_hz=2.5, attack_sec=0.7, release_sec=0.9)
        mix_at(buf, v1, 1.2, 0.48)
        mix_at(buf, synth_fluid_puff(3.4, 300, 620, 1.5, rng, 1.0, 1.2), 4.1, 0.34)
        mix_at(buf, pal(i_accent, pitch_st + 7.0, 3.0, 0.28), 5.0, 0.50)

    elif action == "idle":
        # Suspiro/canto suave e caracteristico (nunca irritante!)
        v = synth_formant_voice(dur * 0.76, f0 * 0.92, f0 * (1.06 if family in ("celestial_choir", "floral_mystic") else 0.82),
                                formants, rng, breath=0.30, sub_gain=0.28, vibrato_hz=3.6, attack_sec=0.18, release_sec=0.32,
                                wobble_hz=5.5 if family == "silk_insect" else 0.0)
        mix_at(buf, v, 0.05, 0.68)
        mix_at(buf, pal(i_accent, pitch_st, dur * 0.85, 0.36), 0.10, 0.58)
        if is_flying:
            mix_at(buf, synth_fluid_puff(0.55, 620, 340, 1.5, rng, 0.12, 0.22), 0.0, 0.35)
        elif family in ("crystal_glass", "celestial_choir", "floral_mystic"):
            mix_at(buf, synth_modal_bell(0.95, f0 * 2.5, [(1.0, 0.7, 0.35), (1.5, 0.3, 0.22)], strike_softness=0.02), 0.18, 0.36)

    elif action == "aggro":
        # Despertar/alerta mistico (crescente suave + harmonia de quinta)
        v = synth_formant_voice(dur * 0.78, f0 * 0.78, f0 * 1.24, formants, rng, breath=0.22, sub_gain=0.38, vibrato_hz=4.8, attack_sec=0.10, release_sec=0.26)
        mix_at(buf, v, 0.02, 0.78)
        mix_at(buf, pal(i_body, pitch_st, dur * 0.85, 0.52), 0.0, 0.72)
        mix_at(buf, pal(i_perc, pitch_st - 2.0, min(1.0, dur * 0.65), 0.42), 0.02, 0.55)
        if tier != "Normal":
            mix_at(buf, pal(i_pad, pitch_st + 7.0, dur * 0.9, 0.45), 0.05, 0.62)

    elif action == "attack":
        # Golpe suave-porem-expressivo: whoosh/flutuar + textura da familia + impacto aveludado
        mix_at(buf, synth_fluid_puff(0.38, 1300 if is_flying else 780, 260, 1.4, rng, 0.03, 0.16), 0.0, 0.68)
        v = synth_formant_voice(0.46, f0 * 1.18, f0 * 0.70, formants, rng, breath=0.20, sub_gain=0.32, attack_sec=0.025, release_sec=0.14)
        mix_at(buf, v, 0.02, 0.68)
        if family in ("crystal_glass", "celestial_choir", "floral_mystic"):
            mix_at(buf, synth_modal_bell(0.55, f0 * 2.0, [(1.0, 0.85, 0.16), (1.49, 0.42, 0.11), (2.7, 0.2, 0.06)], strike_softness=0.008), 0.06, 0.65)
        elif family in ("forge_magma", "mystic_beast"):
            mix_at(buf, pal(i_perc, pitch_st, 0.6, 0.62), 0.06, 0.75)
        else:
            mix_at(buf, pal(i_body, pitch_st, 0.62, 0.54), 0.05, 0.72)

    elif action == "skill":
        # Habilidade assinatura: camada coral/instrumento + shimmer granular + clímax organico suave
        mix_at(buf, pal(i_pad, pitch_st, dur * 0.92, 0.58), 0.0, 0.78)
        mix_at(buf, pal(i_accent, pitch_st + 5.0, dur * 0.86, 0.55), 0.12, 0.74)
        v = synth_formant_voice(dur * 0.66, f0 * 0.88, f0 * 1.38, formants, rng, breath=0.24, sub_gain=0.38, vibrato_hz=4.5, attack_sec=0.18, release_sec=0.35)
        mix_at(buf, v, 0.08, 0.72)
        mix_at(buf, synth_fluid_puff(dur * 0.55, 340, 1750, 1.7, rng, 0.16, 0.28), 0.04, 0.48)
        mix_at(buf, synth_granular_shimmer(pal(i_accent, pitch_st + 7.0, 1.3), dur * 0.85, rng, density=16), 0.15, 0.44)
        # Soft resonant bloom at 0.35s
        mix_at(buf, pal(i_perc, pitch_st - 3.0, min(1.3, dur * 0.6), 0.48 * tier_m * 0.85), 0.32, 0.62)
        if family == "abyss_whale":
            mix_at(buf, synth_droplet(f0 * 1.5, 0.45), 0.28, 0.35)
            mix_at(buf, synth_droplet(f0 * 2.1, 0.38), 0.56, 0.28)

    elif action == "hurt":
        # Reacao suave-organica de dor/ressonancia (sem grito estridente!)
        v = synth_formant_voice(0.46, f0 * 1.28, f0 * 0.64, formants, rng, breath=0.26, sub_gain=0.22, attack_sec=0.018, release_sec=0.18, vibrato_depth=0.032)
        mix_at(buf, v, 0.0, 0.80)
        if family in ("crystal_glass", "quantum_mech"):
            mix_at(buf, synth_modal_bell(0.42, f0 * 1.8, [(1.0, 0.65, 0.12), (2.15, 0.28, 0.07)], strike_softness=0.008), 0.02, 0.52)
        else:
            mix_at(buf, synth_fluid_puff(0.28, 920, 280, 1.4, rng, 0.015, 0.16), 0.0, 0.40)

    elif action == "death":
        # Dissolucao poetica e mistica (descida lenta + eco celestial / sino final)
        v = synth_formant_voice(dur * 0.68, f0 * 1.05, f0 * 0.46, formants, rng, breath=0.35, sub_gain=0.40, attack_sec=0.08, release_sec=0.55)
        mix_at(buf, v, 0.0, 0.72)
        mix_at(buf, pal(i_pad, pitch_st - 5.0, dur * 0.92, 0.48), 0.06, 0.70)
        mix_at(buf, pal(i_accent, pitch_st - 2.0, dur * 0.88, 0.44), 0.18, 0.62)
        mix_at(buf, synth_fluid_puff(dur * 0.65, 1100, 190, 1.6, rng, 0.08, 0.48), 0.10, 0.46)
        if tier != "Normal" or biome == "Space":
            mix_at(buf, synth_granular_shimmer(pal(i_pad, pitch_st, 1.3), dur * 0.88, rng, density=16, intervals_st=(0.0, -5.0, 7.0)), 0.22, 0.42)
        else:
            mix_at(buf, synth_modal_bell(dur * 0.6, f0 * 0.9, [(1.0, 0.6, 0.55), (1.5, 0.24, 0.35)], strike_softness=0.02), 0.25, 0.45)

    wet = 0.42 if (stereo or tier != "Normal") else 0.30
    buf = apply_reverb(buf, ir, wet=wet, tail_sec=0.0 if is_loop else 0.38)

    # Veludo mastering — ar cristalino suave sem aspereza (crossfade de loop dentro do master_soft)
    lp_hz = 2900.0 if biome == "VaelMora" else (6800.0 if family in ("crystal_glass", "celestial_choir", "floral_mystic") else 5400.0)
    rms_db = -19.5 if action in ("idle", "idle_loop") else (-15.5 if tier == "Apex" else -16.8)
    buf = master_soft(
        buf,
        target_rms_db=rms_db,
        peak_ceiling_db=-1.5,
        hp_hz=32.0 if scale_m >= 4.0 else 44.0,
        lp_hz=lp_hz,
        is_loop=is_loop,
        loop_crossfade_sec=1.6,
    )
    return encode_ogg(out_ogg, buf, mono=not stereo, quality=4.8 if not stereo else 5.2, is_loop=is_loop, is_stereo_amb=stereo)


def remaster_magiccast_wav() -> dict:
    """Remasteriza sfx_magiccast.wav (tinha 27.7% > 4.5 kHz!) mantendo exatamente o mesmo .meta GUID."""
    dst = SFX_ROOT / "sfx_magiccast.wav"
    if not dst.exists():
        return {"skipped": True}
    rng = seed_for("remaster:sfx_magiccast")
    dur = 1.38
    b = np.zeros((int(SR * dur), 2), dtype=np.float32)
    mix_at(b, pal("pad_halo_d3", 2, 1.2, 0.56), 0.0, 0.72)
    mix_at(b, pal("fx_crystal_chord", 2, 1.15, 0.44), 0.12, 0.65)
    mix_at(b, synth_fluid_puff(1.05, 360, 1750, 1.7, rng, 0.24, 0.42), 0.0, 0.48)
    mix_at(b, synth_granular_shimmer(pal("celesta_e5", 0, 1.0), 1.15, rng, density=14), 0.08, 0.42)
    b = apply_reverb(b, "dream_cloud", wet=0.36, tail_sec=0.22)
    b = master_soft(b, target_rms_db=-16.5, peak_ceiling_db=-1.5, hp_hz=42.0, lp_hz=6400.0)
    save_wav_16(dst, b, mono=True)
    return measure_audio_qa(b)


def main() -> None:
    t0 = time.time()
    load_palette()
    spec = json.loads(MONSTERS_JSON.read_text(encoding="utf-8"))

    # Pre-cria pastas + .meta Unity deterministicos
    folders = [
        SFX_ROOT / "ambience",
        SFX_ROOT / "mystic_general",
        SFX_ROOT / "monsters_pm",
        SFX_ROOT / "monsters_sm",
        SFX_ROOT / "monsters_mb",
        SFX_ROOT / "monsters_kd",
        SFX_ROOT / "monsters_vm",
        SFX_ROOT / "monsters_secret",
        VAEL_DIR,
    ]
    for f in folders:
        f.mkdir(parents=True, exist_ok=True)
        write_folder_meta(f)

    qa_all: dict[str, dict] = {}
    clips_clipped = 0
    clips_silent = 0
    high_hf_clips: list[str] = []
    bad_seams: list[str] = []

    def record(key: str, qa: dict):
        nonlocal clips_clipped, clips_silent
        qa_all[key] = qa
        if qa.get("clip"):
            clips_clipped += 1
        if qa.get("silent"):
            clips_silent += 1
        if qa.get("hf_gt4500_pct", 0.0) > 12.0:
            high_hf_clips.append(f"{key}:{qa['hf_gt4500_pct']}%")
        if qa.get("seam", 0.0) > 0.03:
            bad_seams.append(f"{key}:{qa['seam']}")

    # 1. Ambientes (18)
    print("[1/8] Gerando 18 loops estereo de ambiente por bioma/fase...", flush=True)
    for amb in AMBIENCE_SPECS:
        name, qa, _ = build_one_ambience(amb)
        record(f"ambience/{name}", qa)

    # 2. Drop-ins Vael-Mora (9)
    print("[2/8] Gerando 9 drop-ins de alta qualidade para Vael-Mora...", flush=True)
    for k, q in build_vaelmora_dropins().items():
        if "dur_s" in q:
            record(k, q)

    # 3. Biblioteca geral mistica (36)
    print("[3/8] Gerando biblioteca mistica geral (UI, mundo, magia, espaco, RTS, passos)...", flush=True)
    for k, q in build_general_mystic().items():
        record(k, q)

    # 4. Jobs paralelos de todos os 100 monstros!
    jobs: list[tuple] = []
    for m in spec["pm"]:
        for act in ("idle", "aggro", "attack", "skill", "hurt", "death"):
            out = SFX_ROOT / "monsters_pm" / f"{m['id']}_{act}.ogg"
            jobs.append((f"monsters_pm/{m['id']}_{act}", m["id"], act, m["ux"] + " " + m["name_en"], m["map"], m["scale"], m["tier"], m["loco"], out, False))

    for m in spec["sm"]:
        for act in ("spawn", "idle", "attack", "skill", "hurt", "death"):
            out = SFX_ROOT / "monsters_sm" / f"{m['id']}_{act}.ogg"
            jobs.append((f"monsters_sm/{m['id']}_{act}", m["id"], act, m["name_en"], "Space", m["scale"], m["tier"], "Floating3D", out, True))

    for m in spec["mb"]:
        for act in ("spawn", "idle_loop", "aggro", "attack", "skill", "hurt", "death"):
            out = SFX_ROOT / "monsters_mb" / f"{m['id']}_{act}.ogg"
            jobs.append((f"monsters_mb/{m['id']}_{act}", m["id"], act, m["archetype"], "Cavern", m["scale"], m["tier"], "Grounded", out, False))

    for m in spec["kd"]:
        for act in ("idle", "aggro", "attack", "skill", "hurt", "death"):
            out = SFX_ROOT / "monsters_kd" / f"{m['id']}_{act}.ogg"
            loco = "Hovering" if any(x in m["archetype"] for x in ("wasp", "eye", "drake", "dragon")) else "Grounded"
            jobs.append((f"monsters_kd/{m['id']}_{act}", m["id"], act, m["archetype"], "KharDun", m["scale"], "Elite" if "dragon" in m["archetype"] or "paladin" in m["archetype"] else "Normal", loco, out, False))

    for m in spec["vm"]:
        for act in ("spawn", "idle_loop", "attack", "skill", "hurt", "death"):
            out = SFX_ROOT / "monsters_vm" / f"{m['id']}_{act}.ogg"
            jobs.append((f"monsters_vm/{m['id']}_{act}", m["id"], act, m["archetype"], "VaelMora", m["scale"], "Apex", "Hovering" if "serpent" in m["archetype"] else "Grounded", out, False))

    secret_biomes = {
        "secret_santuario_eter": "SecretAether",
        "secret_orbe_obsidiana": "SecretObsidian",
        "secret_nebula_draconis": "SecretDraconis",
        "secret_forja_eter": "SecretForge",
        "secret_trono_estrelas": "SecretThrone",
    }
    for m in spec["secret"]:
        for act in ("spawn", "idle_loop", "attack", "skill", "hurt", "death"):
            out = SFX_ROOT / "monsters_secret" / f"{m['id']}_{act}.ogg"
            jobs.append((f"monsters_secret/{m['id']}_{act}", m["id"], act, m["archetype"], secret_biomes[m["id"]], 5.5, "Apex", "Hovering", out, True))

    print(f"[4-7/8] Gerando {len(jobs)} clipes unicos de 100 especies de monstros (2 workers)...", flush=True)
    done = 0

    def run_job(j):
        key, sid, act, arch, biome, sc, tier, loco, out, stereo = j
        qa, _ = synthesize_monster_action(sid, act, arch, biome, sc, tier, loco, out, stereo=stereo)
        return key, qa

    with ThreadPoolExecutor(max_workers=2) as ex:
        for key, qa in ex.map(run_job, jobs):
            record(key, qa)
            done += 1
            if done % 100 == 0 or done == len(jobs):
                print(f"  progresso monstros: {done}/{len(jobs)} ({time.time() - t0:.1f}s)", flush=True)

    # 8. Remaster suave de sfx_magiccast.wav
    print("[8/8] Remasterizando sfx_magiccast.wav (suavizando >4.5kHz)...", flush=True)
    mc_qa = remaster_magiccast_wav()
    record("remaster/sfx_magiccast.wav", mc_qa)

    # Resumo
    total_kb = sum(v.get("kb", 0.0) for v in qa_all.values())
    mean_hf = round(float(np.mean([v.get("hf_gt4500_pct", 0.0) for v in qa_all.values() if "hf_gt4500_pct" in v])), 2)
    mean_cent = round(float(np.mean([v.get("cent_hz", 0.0) for v in qa_all.values() if "cent_hz" in v])), 1)
    summary = {
        "total_clips_generated": len(qa_all),
        "total_size_mb": round(total_kb / 1024.0, 2),
        "elapsed_sec": round(time.time() - t0, 1),
        "clipped_count": clips_clipped,
        "silent_count": clips_silent,
        "mean_centroid_hz": mean_cent,
        "mean_hf_gt4500_pct": mean_hf,
        "high_hf_gt12pct": high_hf_clips[:20],
        "bad_loop_seams": bad_seams[:20],
    }
    REPORT_JSON.write_text(json.dumps({"summary": summary, "clips": qa_all}, indent=2), encoding="utf-8")
    print("\n=== RESUMO QA ACUSTICO ===")
    print(json.dumps(summary, indent=2))
    if clips_clipped > 0 or clips_silent > 0:
        sys.exit(2)


if __name__ == "__main__":
    main()
