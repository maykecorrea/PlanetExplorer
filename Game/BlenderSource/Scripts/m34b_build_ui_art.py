"""
Wave-2 AAA UI Art Builder for Planetary Monsters (Ferrum-IX & No-Zero).

Generates 78 brand-new RGBA PNG assets + Unity Sprite .png.meta files (zero GUID
collisions, deterministic prefix `pm_m34b_ui:`):
  - 2 transparent 512x512 RGBA VFX Sigils:
      vfx_pm_sigil_biomech.png, vfx_pm_sigil_psychic.png
  - 19 ornate 256x256 RGBA Portraits (composited from real Cycles studio bust renders)
  - 57 bespoke 256x256 RGBA Skill Icons (dual-tone painted VFX compositing +
      mechanic-specific volumetric overlays + Wave-1 rounded bevel frames +
      grand golden/cosmic crown frames for Slot 3 ultimates)
  - 2 QA contact sheets: m34b_ui_art_ferrum_qa.png, m34b_ui_art_nozero_qa.png

Zero Unicode emoji glyphs. Zero C# or GUIA_DA_BIBLIOTECA.md edits.
"""

import collections
import glob
import hashlib
import math
import os
import random
import re
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
ARTIFACTS_DIR = (
    "/home/antigravity/.gemini/jetski/brain/"
    "v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
)
RAW_PORTRAITS_DIR = os.path.join(ARTIFACTS_DIR, "scratch/m34b_monsters/raw_portraits")
RAW_SIGILS_DIR = os.path.join(ARTIFACTS_DIR, "scratch/m34b_monsters/raw_sigils")

UI_ROOT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/PlanetaryMonsters")
PORTRAITS_DIR = os.path.join(UI_ROOT, "Portraits")
SKILLS_DIR = os.path.join(UI_ROOT, "Skills")
VFX_DIR = os.path.join(UI_ROOT, "Vfx")

VOID_VFX = os.path.join(REPO_ROOT, "Game/Assets/Resources/VFX/VoidPathSkills")
STAGES_VFX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/VFX/SkillStages")
TEMPLATE_META = os.path.join(UI_ROOT, "Vfx/vfx_pm_sigil_volcanic.png.meta")
CATALOG_CS = os.path.join(REPO_ROOT, "Game/Assets/Scripts/Core/Monsters/PlanetaryMonsterCatalog.cs")

QA_FERRUM = os.path.join(ARTIFACTS_DIR, "m34b_ui_art_ferrum_qa.png")
QA_NOZERO = os.path.join(ARTIFACTS_DIR, "m34b_ui_art_nozero_qa.png")

WORK = 512   # 2x supersampled canvas for crisp 256x256 output
ICON_OUT = 256
PORTRAIT_OUT = 256
SIGIL_OUT = 512

# Exact 19 Wave-2 species (10 Ferrum-IX + 9 No-Zero)
WAVE2_FERRUM_IDS = [
    "pm_domo_espinhoso",
    "pm_bruto_ciclope",
    "pm_tita_exoesqueleto",
    "pm_tartaruga_mosaico",
    "pm_colosso_tumoral",
    "pm_espreitador_dorsal",
    "pm_aracno_osseo",
    "pm_cao_fauce_areia",
    "pm_tardigrado_ferro",
    "pm_quimera_bipartida",
]
WAVE2_NOZERO_IDS = [
    "pm_trilobita_ciano",
    "pm_calice_ametista",
    "pm_orbe_mobius",
    "pm_arco_ciclope",
    "pm_polipo_acustico",
    "pm_farol_abissal",
    "pm_carapaca_prismatica",
    "pm_sentinela_plasma",
    "pm_mente_multiocular",
]
WAVE2_ALL_IDS = WAVE2_FERRUM_IDS + WAVE2_NOZERO_IDS

SIGIL_FILE_MAP = {
    "SigilVolcanic": "vfx_pm_sigil_volcanic.png",
    "SigilAmber": "vfx_pm_sigil_amber.png",
    "SigilOssuary": "vfx_pm_sigil_ossuary.png",
    "SigilCrystal": "vfx_pm_sigil_crystal.png",
    "SigilMist": "vfx_pm_sigil_mist.png",
    "SigilBiomech": "vfx_pm_sigil_biomech.png",
    "SigilPsychic": "vfx_pm_sigil_psychic.png",
}

# Curated unique visual recipe per skill:
# (bg_source, fg_source, fg_rot_deg, overlay_style_seed, bg_scale)
# Prefix: "S:" = SkillStages, "V:" = VoidPathSkills, "G:" = PM VFX Sigil
SKILL_RECIPES = {
    # --- FERRUM-IX (10 species x 3 = 30 skills) ---
    "pm_domo_espinhoso_s1": ("S:stage_ground_magma_fissure.png", "V:eclipse_b8_void_shards.png", 18, "spines", 1.15),
    "pm_domo_espinhoso_s2": ("G:vfx_pm_sigil_amber.png", "S:stage_titan_orbital_bastion.png", 0, "dome_shell", 1.10),
    "pm_domo_espinhoso_s3": ("S:stage_solar_supernova_corona.png", "S:stage_ground_magma_fissure.png", 24, "eruption", 1.12),

    "pm_bruto_ciclope_s1": ("V:meteor_a5_crater_decal.png", "S:stage_kinetic_slash_crescent.png", -28, "slam", 1.18),
    "pm_bruto_ciclope_s2": ("S:stage_solar_phoenix_wings.png", "S:stage_draconic_breath_crest.png", 12, "furnace_cone", 1.22),
    "pm_bruto_ciclope_s3": ("S:stage_legendary_celestial_eclipse.png", "V:eclipse_a1_supreme_core.png", 0, "eye_hammer", 1.12),

    "pm_tita_exoesqueleto_s1": ("G:vfx_pm_sigil_biomech.png", "V:eclipse_a4_relativistic_jet.png", -35, "reactor_beams", 1.14),
    "pm_tita_exoesqueleto_s2": ("S:stage_orbital_reticle_hud.png", "S:stage_titan_orbital_bastion.png", 30, "cryo_bulkhead", 1.08),
    "pm_tita_exoesqueleto_s3": ("G:vfx_pm_sigil_biomech.png", "S:stage_legendary_cosmic_singularity.png", 16, "meltdown", 1.10),

    "pm_tartaruga_mosaico_s1": ("S:stage_chrono_astrolabe_ring.png", "S:stage_titan_orbital_bastion.png", 15, "mosaic_lock", 1.10),
    "pm_tartaruga_mosaico_s2": ("G:vfx_pm_sigil_amber.png", "V:meteor_a6_shockwave_ring.png", 30, "hex_drop", 1.15),
    "pm_tartaruga_mosaico_s3": ("S:stage_ground_sacred_cathedral.png", "V:meteor_a5_crater_decal.png", 0, "shell_quake", 1.12),

    "pm_colosso_tumoral_s1": ("S:stage_ground_bio_spore_pool.png", "V:entropy_4_decay_spores.png", 20, "spore_pool", 1.18),
    "pm_colosso_tumoral_s2": ("V:plague_2_miasma_vortex.png", "V:entropy_2_void_claws.png", -18, "sweep_cone", 1.14),
    "pm_colosso_tumoral_s3": ("V:plague_5_ground_mandala.png", "V:plague_1_vial_rupture.png", 10, "viral_burst", 1.12),

    "pm_espreitador_dorsal_s1": ("G:vfx_pm_sigil_ossuary.png", "S:stage_harmonic_neon_wave.png", -22, "sonic_howl", 1.16),
    "pm_espreitador_dorsal_s2": ("V:specter_a5_scythe_arc.png", "S:stage_kinetic_slash_crescent.png", 25, "ridge_pounce", 1.15),
    "pm_espreitador_dorsal_s3": ("S:stage_ground_void_abyss_rift.png", "S:stage_harmonic_astral_choir.png", 12, "echo_rings", 1.10),

    "pm_aracno_osseo_s1": ("G:vfx_pm_sigil_ossuary.png", "V:curse_a3_siphon_beam.png", -32, "fissure_rays", 1.14),
    "pm_aracno_osseo_s2": ("V:specter_a6_shadow_chains.png", "V:plague_6_omen_ring.png", 22, "silk_snare", 1.14),
    "pm_aracno_osseo_s3": ("S:stage_legendary_reality_fracture.png", "V:singularity_a1_event_horizon.png", 0, "sphere_implosion", 1.12),

    "pm_cao_fauce_areia_s1": ("V:eclipse_b5_abyss_fissure.png", "V:entropy_2_void_claws.png", 28, "petal_lunge", 1.16),
    "pm_cao_fauce_areia_s2": ("V:meteor_a7_debris_shards.png", "S:stage_draconic_breath_crest.png", -30, "sand_cone", 1.18),
    "pm_cao_fauce_areia_s3": ("S:stage_gravity_lensing_vortex.png", "V:curse_a1_abyss_iris.png", 14, "corolla_vortex", 1.10),

    "pm_tardigrado_ferro_s1": ("S:stage_orbital_reticle_hud.png", "V:meteor_a2_obsidian_comet.png", 22, "pressure_roll", 1.15),
    "pm_tardigrado_ferro_s2": ("G:vfx_pm_sigil_biomech.png", "S:stage_chrono_astrolabe_ring.png", 0, "crypto_ward", 1.08),
    "pm_tardigrado_ferro_s3": ("S:stage_ground_storm_circuit.png", "V:eclipse_a6_rift_lightning.png", 18, "antenna_pulse", 1.12),

    "pm_quimera_bipartida_s1": ("V:eclipse_b4_gravity_crush.png", "V:specter_b2_strike_cross.png", -16, "rift_maul", 1.15),
    "pm_quimera_bipartida_s2": ("S:stage_abyssal_prism_rift.png", "V:eclipse_a4_relativistic_jet.png", 38, "twin_rays", 1.14),
    "pm_quimera_bipartida_s3": ("S:stage_ground_magma_fissure.png", "S:stage_abyssal_prism_rift.png", 90, "dual_rift", 1.10),

    # --- NO-ZERO (9 species x 3 = 27 skills) ---
    "pm_trilobita_ciano_s1": ("S:stage_ground_cryo_bloom.png", "V:eclipse_b8_void_shards.png", -26, "cyan_darts", 1.16),
    "pm_trilobita_ciano_s2": ("V:singularity_a6_pulse_wave.png", "S:stage_kinetic_slash_crescent.png", 30, "chitin_rush", 1.16),
    "pm_trilobita_ciano_s3": ("S:stage_ground_cryo_bloom.png", "S:stage_harmonic_astral_choir.png", 15, "eye_tidal", 1.10),

    "pm_calice_ametista_s1": ("S:stage_genesis_crystal_roots.png", "V:plague_4_acid_droplets.png", 12, "geode_pool", 1.16),
    "pm_calice_ametista_s2": ("G:vfx_pm_sigil_crystal.png", "S:stage_titan_orbital_bastion.png", 30, "druse_ward", 1.10),
    "pm_calice_ametista_s3": ("S:stage_legendary_reality_fracture.png", "S:stage_abyssal_prism_rift.png", 25, "chalice_nova", 1.12),

    "pm_orbe_mobius_s1": ("G:vfx_pm_sigil_psychic.png", "S:stage_psionic_mind_iris.png", 0, "mobius_beams", 1.12),
    "pm_orbe_mobius_s2": ("S:stage_summon_constellation_gate.png", "V:curse_a1_abyss_iris.png", 28, "iris_orbs", 1.12),
    "pm_orbe_mobius_s3": ("G:vfx_pm_sigil_psychic.png", "S:stage_gravity_lensing_vortex.png", -12, "mobius_pull", 1.10),

    "pm_arco_ciclope_s1": ("S:stage_cyber_phase_glitch.png", "V:curse_a5_mind_fracture.png", -20, "vault_glare", 1.14),
    "pm_arco_ciclope_s2": ("V:specter_a5_scythe_arc.png", "S:stage_astral_blade_tempest.png", 18, "stilt_lance", 1.15),
    "pm_arco_ciclope_s3": ("G:vfx_pm_sigil_mist.png", "V:curse_a6_blind_veil.png", 0, "arch_mist", 1.14),

    "pm_polipo_acustico_s1": ("G:vfx_pm_sigil_psychic.png", "S:stage_harmonic_neon_wave.png", 35, "echo_cone", 1.14),
    "pm_polipo_acustico_s2": ("S:stage_harmonic_astral_choir.png", "V:singularity_a5_ground_well.png", 0, "res_ring", 1.12),
    "pm_polipo_acustico_s3": ("S:stage_weather_celestial_rays.png", "S:stage_harmonic_neon_wave.png", 15, "conch_nova", 1.12),

    "pm_farol_abissal_s1": ("S:stage_weather_celestial_rays.png", "V:eclipse_b1_apoc_meteor.png", -24, "wisp_flare", 1.15),
    "pm_farol_abissal_s2": ("S:stage_bio_alchemy_helix.png", "S:stage_anu_butterfly_seal.png", 0, "lantern_ward", 1.10),
    "pm_farol_abissal_s3": ("S:stage_solar_supernova_corona.png", "V:eclipse_a2_corona_rays.png", 20, "beacon_beams", 1.12),

    "pm_carapaca_prismatica_s1": ("G:vfx_pm_sigil_crystal.png", "S:stage_cyber_phase_glitch.png", 15, "gem_rampart", 1.10),
    "pm_carapaca_prismatica_s2": ("V:meteor_a7_debris_shards.png", "S:stage_kinetic_slash_crescent.png", -18, "crystal_rush", 1.16),
    "pm_carapaca_prismatica_s3": ("S:stage_ground_storm_circuit.png", "S:stage_legendary_reality_fracture.png", 22, "prism_quake", 1.10),

    "pm_sentinela_plasma_s1": ("S:stage_summon_constellation_gate.png", "V:eclipse_a4_relativistic_jet.png", 26, "orb_lances", 1.12),
    "pm_sentinela_plasma_s2": ("S:stage_legendary_chrono_shatter.png", "S:stage_titan_orbital_bastion.png", 0, "rune_aegis", 1.08),
    "pm_sentinela_plasma_s3": ("S:stage_legendary_cosmic_singularity.png", "V:eclipse_a1_supreme_core.png", 14, "plasma_crown", 1.10),

    "pm_mente_multiocular_s1": ("G:vfx_pm_sigil_psychic.png", "V:singularity_a4_infall_spirals.png", 20, "psi_wave", 1.14),
    "pm_mente_multiocular_s2": ("S:stage_psionic_mind_iris.png", "V:curse_a2_triad_seal.png", 30, "doom_field", 1.12),
    "pm_mente_multiocular_s3": ("S:stage_legendary_celestial_eclipse.png", "S:stage_psionic_mind_iris.png", 0, "six_eye_nova", 1.10),
}


def hex_to_rgb(h):
    h = h.strip().lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def parse_catalog_wave2():
    """Parse PlanetaryMonsterCatalog.cs so every species/skill matches source of truth."""
    with open(CATALOG_CS, "r", encoding="utf-8") as f:
        src = f.read()

    species_map = {}
    # Split on RegisterSpecies( blocks
    chunks = src.split("RegisterSpecies(")[1:]
    for ch in chunks:
        m_id = re.search(r'id:\s*"([^"]+)"', ch)
        if not m_id:
            continue
        sid = m_id.group(1)
        if sid not in WAVE2_ALL_IDS:
            continue
        m_map = re.search(r"mapId:\s*(?:PlanetaryMonsterMapId\.)?(\w+)", ch)
        m_tier = re.search(r"tier:\s*PlanetaryMonsterThreatTier\.(\w+)", ch)
        m_pri = re.search(r'priHex:\s*"(#[0-9A-Fa-f]{6})"', ch)
        m_sec = re.search(r'secHex:\s*"(#[0-9A-Fa-f]{6})"', ch)
        m_sig = re.search(r"sigil:\s*(\w+)", ch)
        m_name = re.search(r'nameEn:\s*"([^"]+)"', ch)
        skills = []
        for sm in re.finditer(
            r'BuildSkill\("([^"]+)",\s*(\d+),\s*"([^"]+)",\s*"([^"]+)",.*?'
            r"PlanetaryMonsterSkillDelivery\.(\w+),\s*"
            r"PlanetaryMonsterAnimState\.(\w+),\s*"
            r"StatusEffectType\.(\w+),\s*[\d.]+f,\s*"
            r"[\d.]+f,\s*[\d.]+f,\s*[\d.]+f,\s*[\d.]+f,\s*[\d.]+f,\s*(true|false),\s*"
            r'"(#[0-9A-Fa-f]{6})",\s*"(#[0-9A-Fa-f]{6})"\)',
            ch,
            re.S,
        ):
            skills.append({
                "skill_id": f"{sm.group(1)}_s{int(sm.group(2)) + 1}",
                "slot": int(sm.group(2)) + 1,
                "name_pt": sm.group(3),
                "name_en": sm.group(4),
                "delivery": sm.group(5),
                "anim": sm.group(6),
                "status": sm.group(7),
                "is_ult": sm.group(8) == "true",
                "pri_hex": sm.group(9),
                "sec_hex": sm.group(10),
            })
        assert len(skills) == 3, f"Expected 3 skills for {sid}, got {len(skills)}"
        species_map[sid] = {
            "species_id": sid,
            "map": "FerrumIX" if sid in WAVE2_FERRUM_IDS else "NoZero",
            "name_en": m_name.group(1),
            "tier": m_tier.group(1),
            "pri_hex": m_pri.group(1),
            "sec_hex": m_sec.group(1),
            "sigil_const": m_sig.group(1),
            "skills": sorted(skills, key=lambda s: s["slot"]),
        }

    missing = [s for s in WAVE2_ALL_IDS if s not in species_map]
    assert not missing, f"Missing species in catalog parse: {missing}"
    return species_map


def collect_existing_guids(exclude_paths):
    guids = set()
    excl = {os.path.abspath(p) for p in exclude_paths}
    for p in glob.glob(os.path.join(REPO_ROOT, "Game/Assets/**/*.meta"), recursive=True):
        if os.path.abspath(p) in excl:
            continue
        try:
            with open(p, "r", encoding="utf-8", errors="ignore") as f:
                m = re.search(r"^guid:\s*([0-9a-f]{32})", f.read(320), re.M)
            if m:
                guids.add(m.group(1))
        except OSError:
            pass
    return guids


def deterministic_guid(seed, used):
    i = 0
    while True:
        g = hashlib.sha256(f"pm_m34b_ui:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used:
            used.add(g)
            return g
        i += 1


def write_sprite_meta(path, guid, max_size):
    with open(TEMPLATE_META, "r", encoding="utf-8") as f:
        txt = f.read()
    txt = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", txt, count=1, flags=re.M)
    txt = re.sub(r"textureType:\s*\d+", "textureType: 8", txt, count=1)
    txt = re.sub(r"spriteMode:\s*\d+", "spriteMode: 1", txt, count=1)
    txt = re.sub(r"alphaIsTransparency:\s*\d+", "alphaIsTransparency: 1", txt, count=1)
    txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {max_size}", txt)
    with open(path, "w", encoding="utf-8") as f:
        f.write(txt)


def resolve_tex_path(spec):
    kind, name = spec.split(":", 1)
    if kind == "S":
        return os.path.join(STAGES_VFX, name)
    if kind == "V":
        return os.path.join(VOID_VFX, name)
    if kind == "G":
        return os.path.join(VFX_DIR, name)
    raise ValueError(f"Unknown texture spec: {spec}")


def load_rgba(path, size=WORK):
    im = Image.open(path).convert("RGBA")
    if im.size != (size, size):
        im = im.resize((size, size), Image.Resampling.LANCZOS)
    return im


def duotone_grade(im, pri_rgb, sec_rgb, shadow_rgb=(10, 8, 18), contrast=1.22, glow=0.95, hot_core=0.22, gamma=1.18):
    """Rich multi-stop gradient map with deep shadows and filmic roll-off (zero white blowout)."""
    arr = np.asarray(im, dtype=np.float32) / 255.0
    rgb = arr[:, :, :3]
    alpha = arr[:, :, 3]
    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    lum = np.clip((lum - 0.5) * contrast + 0.5, 0.0, 1.0)
    lum = np.power(lum, gamma)

    s_col = np.array(shadow_rgb, dtype=np.float32) / 255.0
    p_col = np.array(pri_rgb, dtype=np.float32) / 255.0
    q_col = np.array(sec_rgb, dtype=np.float32) / 255.0
    hi_col = np.array([255, 246, 224], dtype=np.float32) / 255.0

    # Deep saturated 3-stop blend: shadow -> PrimaryHex -> SecondaryHex
    l3 = lum[:, :, None]
    t1 = np.clip(l3 * 2.15, 0.0, 1.0)
    t2 = np.clip((l3 - 0.52) * 2.08, 0.0, 1.0)
    out = s_col * (1.0 - t1) + (p_col * glow) * t1
    out = out * (1.0 - t2) + (q_col * (glow * 1.02)) * t2

    # Subtle specular sparkle only at extreme peaks
    spec = np.power(lum, 3.8)[:, :, None] * hot_core
    out = out * (1.0 - spec) + hi_col * spec

    # Preserve hint of original painted hue richness
    orig_boost = np.clip(rgb * 1.05, 0.0, 1.0)
    out = out * 0.84 + orig_boost * 0.16
    # Filmic shoulder compression prevents clipping to flat white
    out = out / (1.0 + np.maximum(out - 0.72, 0.0) * 0.85)
    out = np.clip(out, 0.0, 1.0)
    return Image.fromarray((np.dstack([out, alpha]) * 255.0 + 0.5).astype(np.uint8), mode="RGBA")


def screen_blend(base, overlay, opacity=1.0):
    b = np.asarray(base, dtype=np.float32) / 255.0
    o = np.asarray(overlay, dtype=np.float32) / 255.0
    oa = o[:, :, 3:4] * opacity
    scr = 1.0 - (1.0 - b[:, :, :3]) * (1.0 - o[:, :, :3])
    rgb = b[:, :, :3] * (1.0 - oa) + scr * oa
    a = np.clip(np.maximum(b[:, :, 3:4], b[:, :, 3:4] + oa * (1.0 - b[:, :, 3:4])), 0.0, 1.0)
    return Image.fromarray((np.concatenate([rgb, a], axis=2) * 255.0 + 0.5).astype(np.uint8), mode="RGBA")


def add_blend(base, overlay, opacity=1.0):
    b = np.asarray(base, dtype=np.float32) / 255.0
    o = np.asarray(overlay, dtype=np.float32) / 255.0
    oa = o[:, :, 3:4] * opacity
    rgb = np.clip(b[:, :, :3] + o[:, :, :3] * oa, 0.0, 1.0)
    a = np.clip(np.maximum(b[:, :, 3:4], oa), 0.0, 1.0)
    return Image.fromarray((np.concatenate([rgb, a], axis=2) * 255.0 + 0.5).astype(np.uint8), mode="RGBA")


def alpha_blend(base, overlay, opacity=1.0):
    b = np.asarray(base, dtype=np.float32) / 255.0
    o = np.asarray(overlay, dtype=np.float32) / 255.0
    oa = o[:, :, 3:4] * opacity
    out_a = oa + b[:, :, 3:4] * (1.0 - oa)
    safe_a = np.maximum(out_a, 1e-6)
    out_rgb = (o[:, :, :3] * oa + b[:, :, :3] * b[:, :, 3:4] * (1.0 - oa)) / safe_a
    return Image.fromarray((np.concatenate([out_rgb, out_a], axis=2) * 255.0 + 0.5).astype(np.uint8), mode="RGBA")


def radial_glow(color_rgb, cx=0.5, cy=0.5, inner_r=0.0, outer_r=0.5, peak=0.85, power=1.7, size=WORK):
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    nx = (xx / size) - cx
    ny = (yy / size) - cy
    d = np.sqrt(nx * nx + ny * ny)
    t = np.clip((outer_r - d) / max(1e-5, outer_r - inner_r), 0.0, 1.0)
    a = np.power(t, power) * peak
    arr = np.zeros((size, size, 4), dtype=np.uint8)
    arr[:, :, 0] = color_rgb[0]
    arr[:, :, 1] = color_rgb[1]
    arr[:, :, 2] = color_rgb[2]
    arr[:, :, 3] = np.clip(a * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(arr, mode="RGBA")


# ---------------------------------------------------------------------------
# 1. VFX Sigil Extraction (White-BG Flood-Fill -> Clean Transparent 512x512)
# ---------------------------------------------------------------------------
def extract_white_bg_sigil(raw_path, out_size=SIGIL_OUT, trim_r=0.495):
    """Remove exterior pure-white background while keeping interior glowing whites opaque."""
    im = Image.open(raw_path).convert("RGB")
    if im.size != (out_size, out_size):
        im = im.resize((out_size, out_size), Image.Resampling.LANCZOS)
    arr = np.asarray(im, dtype=np.float32)
    h, w, _ = arr.shape

    # Identify near-white pixels (low saturation & high luminance)
    mx = arr.max(axis=2)
    mn = arr.min(axis=2)
    sat = mx - mn
    is_white_cand = (mn > 226) & (sat < 26)

    # Flood-fill strictly from image borders so interior cyan/white glows stay 100% solid
    bg = np.zeros((h, w), dtype=bool)
    q = collections.deque()
    for x in range(w):
        for y in (0, h - 1):
            if is_white_cand[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if is_white_cand[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not bg[ny, nx] and is_white_cand[ny, nx]:
                bg[ny, nx] = True
                q.append((ny, nx))

    alpha = (~bg).astype(np.float32)

    # Soft anti-aliased edge feather strictly within 2px of background boundary
    near_bg = Image.fromarray((bg.astype(np.uint8) * 255)).filter(ImageFilter.MaxFilter(5))
    near_bg_mask = (np.asarray(near_bg, dtype=np.float32) / 255.0) > 0.5
    fringe = near_bg_mask & (~bg)
    whiteness = np.clip((mn - 190.0) / 65.0, 0.0, 1.0) * np.clip((52.0 - sat) / 52.0, 0.0, 1.0)
    alpha[fringe] = np.clip(1.0 - whiteness[fringe] * 0.85, 0.05, 1.0)

    # Slight un-matte of white halo on semi-transparent fringe pixels
    rgb = arr.copy()
    semi = fringe & (alpha > 0.05) & (alpha < 0.99)
    a_safe = np.maximum(alpha[semi, None], 0.18)
    rgb[semi] = np.clip((rgb[semi] - 255.0 * (1.0 - a_safe)) / a_safe, 0.0, 255.0)

    # Soft circular alpha trim near image edge so rotation never clips
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((xx - w * 0.5) / w) ** 2 + ((yy - h * 0.5) / h) ** 2)
    rad_trim = np.clip((trim_r - d) / 0.025, 0.0, 1.0)
    alpha *= rad_trim

    # Tiny Gaussian edge polish on alpha only
    a_img = Image.fromarray((alpha * 255.0).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))
    alpha_clean = np.asarray(a_img, dtype=np.float32) / 255.0
    alpha_clean[bg] = 0.0

    rgba = np.dstack([np.clip(rgb, 0, 255), np.clip(alpha_clean * 255.0, 0, 255)]).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA")
    # Crisp vitality punch matching Wave-1 sigils
    r, g, b, a = out.split()
    rgb_im = Image.merge("RGB", (r, g, b))
    rgb_im = ImageEnhance.Contrast(rgb_im).enhance(1.10)
    rgb_im = ImageEnhance.Color(rgb_im).enhance(1.14)
    rgb_im = ImageEnhance.Sharpness(rgb_im).enhance(1.12)
    r2, g2, b2 = rgb_im.split()
    return Image.merge("RGBA", (r2, g2, b2, a))


def build_procedural_sigil_fallback(kind, size=SIGIL_OUT):
    """Fallback only if raw generated sigil JPGs are absent."""
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    dr = ImageDraw.Draw(canvas)
    c = size * 0.5
    pri = (255, 84, 0) if kind == "biomech" else (108, 229, 255)
    sec = (92, 225, 230) if kind == "biomech" else (196, 181, 253)
    for r, w, col in ((225, 10, pri), (190, 5, sec), (145, 7, pri), (90, 4, sec)):
        dr.ellipse([c - r, c - r, c + r, c + r], outline=col + (240,), width=w)
    count = 12 if kind == "biomech" else 8
    for i in range(count):
        ang = i * (2.0 * math.pi / count)
        x1, y1 = c + math.cos(ang) * 90, c + math.sin(ang) * 90
        x2, y2 = c + math.cos(ang) * 225, c + math.sin(ang) * 225
        dr.line([x1, y1, x2, y2], fill=sec + (220,), width=4)
    return canvas


def build_sigils(used_guids):
    specs = [
        ("biomech", "biomech_raw.jpg", "vfx_pm_sigil_biomech.png"),
        ("psychic", "psychic_raw.jpg", "vfx_pm_sigil_psychic.png"),
    ]
    built = {}
    for key, raw_name, out_name in specs:
        raw_p = os.path.join(RAW_SIGILS_DIR, raw_name)
        out_p = os.path.join(VFX_DIR, out_name)
        if os.path.exists(raw_p):
            im = extract_white_bg_sigil(raw_p, SIGIL_OUT)
            src_tag = "ai_raw"
        else:
            im = build_procedural_sigil_fallback(key, SIGIL_OUT)
            src_tag = "fallback"
        im.save(out_p, optimize=True)
        write_sprite_meta(out_p + ".meta", deterministic_guid(f"sigil:{key}", used_guids), SIGIL_OUT)
        built[key] = out_p
        print(f"  [SIGIL:{src_tag}] {out_name} {im.size} {im.mode}")
    return built


# ---------------------------------------------------------------------------
# 2. Ornate 256x256 RGBA Portraits (from real Cycles 3D studio busts)
# ---------------------------------------------------------------------------
def soften_opaque_studio_bg(im, radius_inner=0.33, radius_outer=0.455):
    """For RGB/opaque portraits, blend flat outer studio backdrop smoothly into alpha."""
    arr = np.asarray(im, dtype=np.float32)
    h, w, _ = arr.shape
    # Sample average edge color across corners
    corners = np.concatenate([
        arr[:18, :18, :3].reshape(-1, 3),
        arr[:18, -18:, :3].reshape(-1, 3),
        arr[-18:, :18, :3].reshape(-1, 3),
        arr[-18:, -18:, :3].reshape(-1, 3),
    ], axis=0)
    bg_col = np.median(corners, axis=0)
    dist_col = np.linalg.norm(arr[:, :, :3] - bg_col[None, None, :], axis=2)

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - w * 0.5) / w
    ny = (yy - h * 0.5) / h
    rad = np.sqrt(nx * nx + ny * ny)

    # Purely radial circular mask keeps monster centered and clean
    rad_mask = np.clip((radius_outer - rad) / (radius_outer - radius_inner), 0.0, 1.0)
    rad_mask = rad_mask * rad_mask * (3.0 - 2.0 * rad_mask)

    # Suppress flat outer studio color outside the monster silhouette
    bg_like = np.clip((48.0 - dist_col) / 30.0, 0.0, 1.0)
    outer_zone = np.clip((rad - 0.19) / 0.18, 0.0, 1.0)
    key_alpha = 1.0 - (bg_like * outer_zone * 0.88)

    final_alpha = np.clip(rad_mask * key_alpha, 0.0, 1.0)
    out = arr.copy()
    out[:, :, 3] = final_alpha * 255.0
    return Image.fromarray(out.astype(np.uint8), mode="RGBA")


def draw_portrait_bezel(pri_rgb, sec_rgb, tier):
    """Build ornate circular metallic portrait frame at 512x512 matching tier."""
    ov = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    dr = ImageDraw.Draw(ov)
    c = WORK * 0.5

    # Tier styling
    if tier == "Apex":
        ring_outer = (242, 198, 96)
        ring_mid = (62, 48, 32)
        inner_glow = sec_rgb
        w_outer = 14
        gem_r = 22
    elif tier == "Elite":
        ring_outer = (210, 174, 108)
        ring_mid = (42, 44, 56)
        inner_glow = sec_rgb
        w_outer = 11
        gem_r = 16
    else:
        ring_outer = (138, 122, 98)
        ring_mid = (34, 38, 48)
        inner_glow = pri_rgb
        w_outer = 9
        gem_r = 11

    # Soft outer ambient glow
    glow = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    gdr = ImageDraw.Draw(glow)
    gdr.ellipse([22, 22, WORK - 22, WORK - 22], outline=pri_rgb + (190,), width=22 if tier == "Apex" else 14)
    if tier == "Apex":
        gdr.ellipse([16, 16, WORK - 16, WORK - 16], outline=sec_rgb + (135,), width=10)
    glow = glow.filter(ImageFilter.GaussianBlur(10))
    ov = alpha_blend(ov, glow, 0.90)
    dr = ImageDraw.Draw(ov)

    # Dark forged metal chassis ring
    dr.ellipse([24, 24, WORK - 24, WORK - 24], outline=(18, 20, 28, 255), width=26)
    dr.ellipse([26, 26, WORK - 26, WORK - 26], outline=ring_mid + (255,), width=18)

    # Outer metallic bevel & inner luminous trim
    dr.ellipse([21, 21, WORK - 21, WORK - 21], outline=ring_outer + (255,), width=w_outer // 2 + 2)
    dr.ellipse([40, 40, WORK - 40, WORK - 40], outline=inner_glow + (245,), width=4 if tier != "Normal" else 3)
    dr.ellipse([44, 44, WORK - 44, WORK - 44], outline=(255, 248, 232, 165), width=2)

    # Decorative tick ridges for Elite & Apex
    tick_count = 16 if tier == "Apex" else (12 if tier == "Elite" else 8)
    for k in range(tick_count):
        ang = k * (2.0 * math.pi / tick_count)
        r0 = 216
        r1 = 236 if (tier == "Apex" and k % 2 == 0) else 229
        dr.line(
            [c + math.cos(ang) * r0, c + math.sin(ang) * r0, c + math.cos(ang) * r1, c + math.sin(ang) * r1],
            fill=ring_outer + (235,),
            width=4 if tier == "Apex" else 3,
        )

    # Cardinal diamond gems / rivets
    for deg in (0, 90, 180, 270):
        ang = math.radians(deg)
        gx = c + math.cos(ang) * 224
        gy = c + math.sin(ang) * 224
        if tier == "Normal":
            dr.ellipse([gx - 8, gy - 8, gx + 8, gy + 8], fill=ring_outer + (255,), outline=(22, 18, 16, 255), width=2)
            dr.ellipse([gx - 3, gy - 3, gx + 3, gy + 3], fill=pri_rgb + (255,))
        else:
            r = gem_r
            pts = [
                (gx + math.cos(ang) * r, gy + math.sin(ang) * r),
                (gx + math.cos(ang + math.pi * 0.5) * r * 0.72, gy + math.sin(ang + math.pi * 0.5) * r * 0.72),
                (gx - math.cos(ang) * r * 0.85, gy - math.sin(ang) * r * 0.85),
                (gx - math.cos(ang + math.pi * 0.5) * r * 0.72, gy - math.sin(ang + math.pi * 0.5) * r * 0.72),
            ]
            dr.polygon(pts, fill=sec_rgb + (255,), outline=(28, 18, 12, 255))
            dr.ellipse([gx - 4, gy - 4, gx + 4, gy + 4], fill=(255, 252, 240, 245))

    # Apex sovereign ordinal crown spikes & top crest
    if tier == "Apex":
        for deg in (45, 135, 225, 315):
            ang = math.radians(deg)
            tx = c + math.cos(ang) * 246
            ty = c + math.sin(ang) * 246
            bx1 = c + math.cos(ang + 0.08) * 222
            by1 = c + math.sin(ang + 0.08) * 222
            bx2 = c + math.cos(ang - 0.08) * 222
            by2 = c + math.sin(ang - 0.08) * 222
            dr.polygon([(tx, ty), (bx1, by1), (bx2, by2)], fill=(252, 212, 118, 255), outline=(42, 22, 10, 255))
        # Radiant top crown arch
        dr.polygon(
            [(c, 2), (c + 18, 24), (c, 42), (c - 18, 24)],
            fill=(255, 228, 134, 255),
            outline=(42, 22, 8, 255),
        )
        dr.polygon(
            [(c, 10), (c + 9, 24), (c, 34), (c - 9, 24)],
            fill=sec_rgb + (255,),
        )

    return ov


def build_portrait(spec, used_guids):
    sid = spec["species_id"]
    pri = hex_to_rgb(spec["pri_hex"])
    sec = hex_to_rgb(spec["sec_hex"])
    tier = spec["tier"]
    is_ferrum = spec["map"] == "FerrumIX"

    raw_p = os.path.join(RAW_PORTRAITS_DIR, f"{sid}.png")
    assert os.path.exists(raw_p), f"Missing raw portrait: {raw_p}"

    # 1. Cosmic biome circular backdrop
    bg_base_col = (14, 10, 10) if is_ferrum else (9, 12, 24)
    canvas = Image.new("RGBA", (WORK, WORK), bg_base_col + (255,))
    canvas = alpha_blend(canvas, radial_glow(pri, 0.5, 0.44, 0.05, 0.48, peak=0.68, power=1.6), 1.0)
    canvas = alpha_blend(canvas, radial_glow(sec, 0.5, 0.32, 0.0, 0.34, peak=0.35, power=2.2), 1.0)

    # Subtle rotated sigil watermark behind monster
    sig_p = os.path.join(VFX_DIR, SIGIL_FILE_MAP[spec["sigil_const"]])
    if os.path.exists(sig_p):
        sig = load_rgba(sig_p, WORK).rotate(14 if is_ferrum else -12, resample=Image.Resampling.BICUBIC)
        sig_g = duotone_grade(sig, pri, sec, shadow_rgb=bg_base_col, contrast=1.18, glow=1.10, hot_core=0.22)
        canvas = screen_blend(canvas, sig_g, opacity=0.30 if tier == "Apex" else 0.22)

    # Floating atmosphere dust / embers / spores
    rng = random.Random(hashlib.sha256(sid.encode()).digest())
    sparks = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    sdr = ImageDraw.Draw(sparks)
    for _ in range(28):
        px = rng.uniform(70, WORK - 70)
        py = rng.uniform(70, WORK - 70)
        sr = rng.uniform(1.5, 4.2)
        col = sec if rng.random() > 0.45 else pri
        sdr.ellipse([px - sr, py - sr, px + sr, py + sr], fill=col + (rng.randint(120, 235),))
    canvas = add_blend(canvas, sparks.filter(ImageFilter.GaussianBlur(1.2)), 0.75)

    # 2. Composite real Cycles 3D studio bust render
    raw = Image.open(raw_p).convert("RGBA").resize((WORK, WORK), Image.Resampling.LANCZOS)
    a_ext = raw.getchannel("A").getextrema()
    has_true_alpha = a_ext[0] < 32

    if has_true_alpha:
        bust = raw.resize((int(WORK * 0.90), int(WORK * 0.90)), Image.Resampling.LANCZOS)
        tmp = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
        off_x = (WORK - bust.width) // 2
        off_y = (WORK - bust.height) // 2 + 8
        tmp.paste(bust, (off_x, off_y), bust)
        # Rim backlight halo matching SecondaryHex
        rim_mask = tmp.getchannel("A").filter(ImageFilter.GaussianBlur(14))
        rim_arr = np.zeros((WORK, WORK, 4), dtype=np.uint8)
        rim_arr[:, :, 0] = sec[0]
        rim_arr[:, :, 1] = sec[1]
        rim_arr[:, :, 2] = sec[2]
        rim_arr[:, :, 3] = np.clip(np.asarray(rim_mask, dtype=np.float32) * 0.85, 0, 255).astype(np.uint8)
        canvas = add_blend(canvas, Image.fromarray(rim_arr, mode="RGBA"), 0.65)
        bust_ready = tmp
    else:
        bust_s = raw.resize((int(WORK * 0.96), int(WORK * 0.96)), Image.Resampling.LANCZOS)
        tmp = Image.new("RGBA", (WORK, WORK), bg_base_col + (0,))
        off = (WORK - bust_s.width) // 2
        tmp.paste(bust_s, (off, off + 4))
        bust_ready = soften_opaque_studio_bg(tmp, radius_inner=0.30, radius_outer=0.455)

    # Crisp subtle contrast/sharpness boost on monster face only
    br, bg_c, bb, ba = bust_ready.split()
    b_rgb = Image.merge("RGB", (br, bg_c, bb))
    b_rgb = ImageEnhance.Contrast(b_rgb).enhance(1.09)
    b_rgb = ImageEnhance.Sharpness(b_rgb).enhance(1.16)
    br2, bg2, bb2 = b_rgb.split()
    bust_ready = Image.merge("RGBA", (br2, bg2, bb2, ba))
    canvas = alpha_blend(canvas, bust_ready, 1.0)

    # 3. Inner vignette for depth + circular clip strictly inside bezel inner ring
    yy, xx = np.mgrid[0:WORK, 0:WORK].astype(np.float32)
    d = np.sqrt(((xx - WORK * 0.5) / WORK) ** 2 + ((yy - WORK * 0.5) / WORK) ** 2)
    inner_vig = np.clip((d - 0.30) / 0.145, 0.0, 1.0) * 0.62
    c_arr = np.asarray(canvas, dtype=np.float32)
    c_arr[:, :, :3] *= (1.0 - inner_vig[:, :, None])
    clip_mask = np.clip((0.435 - d) / 0.012, 0.0, 1.0)
    c_arr[:, :, 3] *= clip_mask
    clipped = Image.fromarray(c_arr.astype(np.uint8), mode="RGBA")

    # 4. Ornate bezel overlay + downsample to crisp 256x256
    bezel = draw_portrait_bezel(pri, sec, tier)
    full = alpha_blend(clipped, bezel, 1.0)
    out = full.resize((PORTRAIT_OUT, PORTRAIT_OUT), Image.Resampling.LANCZOS)

    out_p = os.path.join(PORTRAITS_DIR, f"portrait_{sid}.png")
    out.save(out_p, optimize=True)
    write_sprite_meta(out_p + ".meta", deterministic_guid(f"portrait:{sid}", used_guids), PORTRAIT_OUT)
    return out_p


# ---------------------------------------------------------------------------
# 3. Bespoke 256x256 RGBA Skill Icons (Mechanic-Specific Volumetric Overlays)
# ---------------------------------------------------------------------------
def draw_delivery_overlay(delivery, pri_rgb, sec_rgb, seed_str, is_ult):
    """Volumetric painted-style overlay uniquely reflecting skill delivery mechanic."""
    layer = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    dr = ImageDraw.Draw(layer)
    rng = random.Random(hashlib.sha256(seed_str.encode()).digest())
    c = WORK * 0.5

    hot = (255, 250, 232)

    if delivery == "ProjectileVolley":
        # 4 streaking glowing projectiles flying diagonally bottom-left -> top-right
        lanes = [(-0.22, 0.18), (-0.06, 0.02), (0.08, -0.10), (0.20, 0.10)]
        if is_ult:
            lanes.append((-0.14, -0.18))
        for dx, dy in lanes:
            sx, sy = c + dx * 280 - 115, c + dy * 280 + 115
            ex, ey = c + dx * 240 + 108, c + dy * 240 - 108
            for w, col, a in ((28, pri_rgb, 65), (14, sec_rgb, 145), (5, hot, 240)):
                dr.line([sx, sy, ex, ey], fill=col + (a,), width=w)
            hr = 18 if not is_ult else 22
            dr.ellipse([ex - hr, ey - hr, ex + hr, ey + hr], fill=sec_rgb + (210,))
            dr.ellipse([ex - hr * 0.52, ey - hr * 0.52, ex + hr * 0.52, ey + hr * 0.52], fill=hot + (255,))
            # Sharp arrowhead streak
            dr.polygon([(ex + 18, ey - 18), (ex + 2, ey - 24), (ex - 8, ey - 6)], fill=hot + (235,))

    elif delivery == "GroundNova":
        # Concentric shockwave ripples + radial burst spikes
        radii = [78, 128, 178, 212] if is_ult else [72, 122, 170]
        for i, r in enumerate(radii):
            col = sec_rgb if i % 2 == 0 else pri_rgb
            w = 14 - i * 2
            dr.ellipse([c - r, c - r, c + r, c + r], outline=col + (185 - i * 24,), width=max(4, w))
            dr.ellipse([c - r, c - r, c + r, c + r], outline=hot + (140 - i * 20,), width=2)
        n_rays = 16 if is_ult else 12
        for k in range(n_rays):
            ang = k * (2.0 * math.pi / n_rays) + rng.uniform(-0.08, 0.08)
            r0 = rng.uniform(52, 82)
            r1 = rng.uniform(170, 224)
            dr.line(
                [c + math.cos(ang) * r0, c + math.sin(ang) * r0, c + math.cos(ang) * r1, c + math.sin(ang) * r1],
                fill=(sec_rgb if k % 2 == 0 else pri_rgb) + (195,),
                width=5 if k % 2 == 0 else 3,
            )

    elif delivery == "ConeBreath":
        # Wispy tapered energy ribbons expanding from lower-left to upper-right
        ox, oy = 92, 418
        base_ang = -math.pi * 0.25
        for spread in (-0.34, -0.20, -0.07, 0.06, 0.19, 0.33):
            ang = base_ang + spread
            length = rng.uniform(300, 410)
            col = sec_rgb if abs(spread) < 0.16 else pri_rgb
            pts = []
            for s in range(20):
                t = s / 19.0
                wiggle = math.sin(t * math.pi * 2.5 + spread * 8.0) * (10.0 * t)
                nx = -math.sin(ang) * wiggle
                ny = math.cos(ang) * wiggle
                pts.append((ox + math.cos(ang) * length * t + nx, oy + math.sin(ang) * length * t + ny))
            dr.line(pts, fill=col + (125,), width=int(18 - abs(spread) * 20))
            dr.line(pts, fill=hot + (145 if abs(spread) < 0.12 else 95,), width=3)
        for r in (150, 240, 325):
            bbox = [ox - r, oy - r, ox + r, oy + r]
            dr.arc(bbox, start=292, end=354, fill=sec_rgb + (135,), width=5)
        dr.ellipse([ox - 24, oy - 24, ox + 24, oy + 24], fill=sec_rgb + (210,))
        dr.ellipse([ox - 11, oy - 11, ox + 11, oy + 11], fill=hot + (235,))

    elif delivery == "LungeRush":
        # High-velocity diagonal slash / spear rush streaks
        for offset, w, col, a in (
            (-54, 15, pri_rgb, 145),
            (-26, 20, sec_rgb, 185),
            (0, 8, hot, 225),
            (32, 13, pri_rgb, 130),
        ):
            dr.arc(
                [50 + offset, 60 - offset * 0.5, 455 + offset, 465 - offset * 0.5],
                start=205,
                end=352,
                fill=col + (a,),
                width=w,
            )
        dr.polygon([(392, 118), (294, 146), (344, 174), (326, 226)], fill=hot + (205,))
        dr.polygon([(404, 108), (272, 148), (340, 178), (314, 246)], outline=sec_rgb + (225,), width=5)

    elif delivery == "HazardZone":
        # Perspective-foreshortened hex/runic floor ring + tapered crystalline spires
        rx, ry = 188, 94
        cy = 332
        for s, w, col in ((1.0, 10, pri_rgb), (0.76, 6, sec_rgb), (0.50, 4, hot)):
            pts = []
            for k in range(6):
                ang = k * math.pi / 3.0 + math.pi / 6.0
                pts.append((c + math.cos(ang) * rx * s, cy + math.sin(ang) * ry * s))
            dr.polygon(pts, outline=col + (215,), width=w)
        # Tapered sharp energy spikes (no blocky rectangles)
        for px, ph, hw in ((162, 180, 13), (256, 245, 18), (350, 175, 13), (208, 135, 10), (306, 145, 10)):
            col = sec_rgb if abs(px - 256) < 40 else pri_rgb
            dr.polygon([(px, cy - ph), (px + hw, cy + 2), (px, cy + 12), (px - hw, cy + 2)], fill=col + (155,))
            dr.polygon([(px, cy - ph * 0.90), (px + hw * 0.35, cy), (px - hw * 0.35, cy)], fill=hot + (195,))

    elif delivery == "WardBastion":
        # Ornate layered hexagonal dome shield crest with crisp glossy rim
        pts_o = []
        pts_m = []
        pts_i = []
        for k in range(6):
            ang = k * math.pi / 3.0 - math.pi / 2.0
            pts_o.append((c + math.cos(ang) * 184, c + math.sin(ang) * 196))
            pts_m.append((c + math.cos(ang) * 148, c + math.sin(ang) * 158))
            pts_i.append((c + math.cos(ang) * 98, c + math.sin(ang) * 106))
        dr.polygon(pts_o, fill=pri_rgb + (36,), outline=sec_rgb + (235,), width=11)
        dr.polygon(pts_m, outline=hot + (185,), width=4)
        dr.polygon(pts_i, outline=pri_rgb + (205,), width=4)
        for k in range(6):
            dr.line([pts_m[k], pts_i[k]], fill=sec_rgb + (185,), width=3)
        dr.polygon([pts_o[0], pts_o[1], (c + 30, c - 40), (c, c - 54), (c - 30, c - 40), pts_o[5]], fill=hot + (44,))

    elif delivery == "MultiBeam":
        angles = [-58, -31, 0, 31, 58] if is_ult else [-42, 0, 42]
        ox, oy = c, 418
        for deg in angles:
            rad = math.radians(deg - 90)
            ex, ey = ox + math.cos(rad) * 410, oy + math.sin(rad) * 410
            dr.line([ox, oy, ex, ey], fill=pri_rgb + (110,), width=22)
            dr.line([ox, oy, ex, ey], fill=sec_rgb + (195,), width=9)
            dr.line([ox, oy, ex, ey], fill=hot + (230,), width=3)
        dr.ellipse([ox - 34, oy - 34, ox + 34, oy + 34], fill=sec_rgb + (195,))
        dr.ellipse([ox - 16, oy - 16, ox + 16, oy + 16], fill=hot + (235,))

    elif delivery == "VortexPull":
        for arm in range(4 if not is_ult else 5):
            base_a = arm * (2.0 * math.pi / (4 if not is_ult else 5))
            pts = []
            for s in range(36):
                t = s / 35.0
                r = 212.0 * (1.0 - t * 0.78)
                ang = base_a + t * math.pi * 2.15
                pts.append((c + math.cos(ang) * r, c + math.sin(ang) * r))
            dr.line(pts, fill=pri_rgb + (135,), width=14)
            dr.line(pts, fill=sec_rgb + (195,), width=6)
            dr.line(pts, fill=hot + (205,), width=2)
        dr.ellipse([c - 54, c - 54, c + 54, c + 54], fill=(6, 4, 14, 245), outline=sec_rgb + (235,), width=5)
        dr.ellipse([c - 34, c - 34, c + 34, c + 34], fill=(2, 2, 8, 255), outline=pri_rgb + (190,), width=3)

    bloom = layer.filter(ImageFilter.GaussianBlur(7))
    combined = alpha_blend(bloom, layer, 0.90)
    return combined


def apply_wave1_skill_frame(im, pri_rgb, sec_rgb, is_ult=False):
    """Wave-1-inspired rounded-square metallic bezel; grand golden crown corners on Slot 3."""
    size = WORK
    corner_r = 46
    margin = 16 if is_ult else 12

    # Rounded mask clips interior cleanly
    mask = Image.new("L", (size, size), 0)
    mdr = ImageDraw.Draw(mask)
    mdr.rounded_rectangle([margin, margin, size - margin, size - margin], radius=corner_r, fill=255)
    arr = np.asarray(im, dtype=np.float32)
    arr[:, :, 3] *= (np.asarray(mask, dtype=np.float32) / 255.0)
    clipped = Image.fromarray(arr.astype(np.uint8), mode="RGBA")

    ov = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    dr = ImageDraw.Draw(ov)

    if is_ult:
        # Radiant outer aura for Ultimate slot 3
        aura = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        adr = ImageDraw.Draw(aura)
        adr.rounded_rectangle([10, 10, size - 10, size - 10], radius=corner_r + 6, outline=sec_rgb + (225,), width=18)
        ov = alpha_blend(ov, aura.filter(ImageFilter.GaussianBlur(8)), 0.90)
        dr = ImageDraw.Draw(ov)
        # Heavy dark + brushed gold double bevel
        dr.rounded_rectangle([12, 12, size - 12, size - 12], radius=corner_r + 2, outline=(20, 14, 10, 255), width=22)
        dr.rounded_rectangle([14, 14, size - 14, size - 14], radius=corner_r, outline=(244, 198, 92, 255), width=11)
        dr.rounded_rectangle([24, 24, size - 24, size - 24], radius=corner_r - 8, outline=sec_rgb + (245,), width=5)
        dr.rounded_rectangle([29, 29, size - 29, size - 29], radius=corner_r - 12, outline=(255, 248, 224, 185), width=2)

        # Four ornate golden crown corner brackets + glowing diamond studs
        corners = [(30, 30, 1, 1), (size - 30, 30, -1, 1), (30, size - 30, 1, -1), (size - 30, size - 30, -1, -1)]
        for cx, cy, sx, sy in corners:
            dr.polygon(
                [
                    (cx - sx * 18, cy - sy * 18),
                    (cx + sx * 48, cy - sy * 16),
                    (cx + sx * 24, cy + sy * 2),
                    (cx + sx * 2, cy + sy * 24),
                    (cx - sx * 16, cy + sy * 48),
                ],
                fill=(252, 208, 106, 255),
                outline=(42, 22, 8, 255),
            )
            dr.ellipse([cx - 8, cy - 8, cx + 8, cy + 8], fill=sec_rgb + (255,), outline=(255, 250, 232, 255), width=2)
        # Top center sovereign crown jewel
        tc = size * 0.5
        dr.polygon(
            [(tc, 1), (tc + 20, 19), (tc, 38), (tc - 20, 19)],
            fill=(255, 226, 128, 255),
            outline=(42, 22, 8, 255),
        )
        dr.polygon([(tc, 8), (tc + 10, 19), (tc, 30), (tc - 10, 19)], fill=sec_rgb + (255,))
    else:
        # Clean Wave-1 rounded dark-bronze/gunmetal metallic frame with corner rivets
        dr.rounded_rectangle([8, 8, size - 8, size - 8], radius=corner_r + 2, outline=(16, 18, 24, 255), width=16)
        dr.rounded_rectangle([10, 10, size - 10, size - 10], radius=corner_r, outline=pri_rgb + (235,), width=7)
        dr.rounded_rectangle([19, 19, size - 19, size - 19], radius=corner_r - 7, outline=sec_rgb + (180,), width=3)
        for cx, cy in ((26, 26), (size - 26, 26), (26, size - 26), (size - 26, size - 26)):
            dr.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], fill=(32, 26, 24, 255), outline=pri_rgb + (255,), width=2)
            dr.ellipse([cx - 4, cy - 4, cx + 4, cy + 4], fill=sec_rgb + (255,))

    return alpha_blend(clipped, ov, 1.0)


def build_skill_icon(spec, sk, used_guids):
    sk_id = sk["skill_id"]
    pri = hex_to_rgb(sk["pri_hex"])
    sec = hex_to_rgb(sk["sec_hex"])
    is_ult = sk["is_ult"]
    delivery = sk["delivery"]
    bg_spec, fg_spec, fg_rot, variant, bg_scale = SKILL_RECIPES[sk_id]

    is_ferrum = spec["map"] == "FerrumIX"
    dark_base = (14, 8, 10) if is_ferrum else (8, 10, 22)

    # Layer 1: Deep cosmic vignette base
    canvas = Image.new("RGBA", (WORK, WORK), dark_base + (255,))
    canvas = alpha_blend(canvas, radial_glow(pri, 0.5, 0.5, 0.02, 0.52, peak=0.48, power=1.9), 1.0)

    # Layer 2: Hand-painted background texture anchored in PrimaryHex
    bg_im = load_rgba(resolve_tex_path(bg_spec), WORK)
    if bg_scale != 1.0:
        ns = int(WORK * bg_scale)
        bg_im = bg_im.resize((ns, ns), Image.Resampling.LANCZOS)
        off = (ns - WORK) // 2
        bg_im = bg_im.crop((off, off, off + WORK, off + WORK))
    bg_g = duotone_grade(bg_im, pri, pri, shadow_rgb=dark_base, contrast=1.30, glow=0.88, hot_core=0.14, gamma=1.28)
    canvas = screen_blend(canvas, bg_g, opacity=0.62)

    # Layer 3: Subtle species sigil resonance ring (contrasting SecondaryHex)
    sig_p = os.path.join(VFX_DIR, SIGIL_FILE_MAP[spec["sigil_const"]])
    if os.path.exists(sig_p):
        sig = load_rgba(sig_p, WORK).rotate(fg_rot * -0.45, resample=Image.Resampling.BICUBIC)
        sig_g = duotone_grade(sig, pri, sec, shadow_rgb=dark_base, contrast=1.26, glow=0.85, hot_core=0.12, gamma=1.25)
        canvas = screen_blend(canvas, sig_g, opacity=0.30 if is_ult else 0.19)

    # Layer 4: Painted foreground focal motif keyed sharply in SecondaryHex/PrimaryHex
    fg_im = load_rgba(resolve_tex_path(fg_spec), WORK)
    if fg_rot != 0:
        fg_im = fg_im.rotate(fg_rot, resample=Image.Resampling.BICUBIC)
    fg_g = duotone_grade(
        fg_im,
        sec,
        (255, 212, 118) if is_ult else pri,
        shadow_rgb=(12, 8, 18),
        contrast=1.38,
        glow=1.02,
        hot_core=0.26,
        gamma=1.18,
    )
    fg_g = ImageEnhance.Sharpness(fg_g).enhance(1.32)
    canvas = screen_blend(canvas, fg_g, opacity=0.78)

    # Layer 5: Mechanic-specific volumetric overlay (balanced alpha preserves painted art!)
    mech_ov = draw_delivery_overlay(delivery, pri, sec, f"{sk_id}:{variant}", is_ult)
    canvas = alpha_blend(canvas, mech_ov, opacity=0.46 if not is_ult else 0.50)

    # Layer 6: Specular floating embers / arcane motes + subtle vignette depth
    rng = random.Random(hashlib.sha256(sk_id.encode()).digest())
    motes = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    mdr = ImageDraw.Draw(motes)
    for _ in range(30 if is_ult else 18):
        px = rng.uniform(44, WORK - 44)
        py = rng.uniform(44, WORK - 44)
        r = rng.uniform(1.6, 4.6)
        col = (255, 232, 168) if (is_ult and rng.random() > 0.5) else (sec if rng.random() > 0.45 else pri)
        mdr.ellipse([px - r, py - r, px + r, py + r], fill=col + (rng.randint(150, 240),))
    canvas = add_blend(canvas, motes.filter(ImageFilter.GaussianBlur(0.8)), 0.62)

    # Filmic saturation + soft highlight roll-off + rich edge vignette
    c_arr = np.asarray(canvas, dtype=np.float32) / 255.0
    rgb = c_arr[:, :, :3]
    lum_f = (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2])[:, :, None]
    rgb = lum_f + (rgb - lum_f) * 1.18
    rgb = rgb / (1.0 + np.maximum(rgb - 0.70, 0.0) * 0.72)
    yy, xx = np.mgrid[0:WORK, 0:WORK].astype(np.float32)
    d = np.sqrt(((xx - WORK * 0.5) / WORK) ** 2 + ((yy - WORK * 0.5) / WORK) ** 2)
    vig = np.clip((d - 0.28) / 0.26, 0.0, 1.0) * 0.56
    rgb *= (1.0 - vig[:, :, None])
    c_arr[:, :, :3] = np.clip(rgb, 0.0, 1.0)
    canvas = Image.fromarray((c_arr * 255.0 + 0.5).astype(np.uint8), mode="RGBA")

    # Layer 7: Metallic rounded bezel + Ult golden crown corners, downsample to 256x256
    framed = apply_wave1_skill_frame(canvas, pri, sec, is_ult=is_ult)
    out = framed.resize((ICON_OUT, ICON_OUT), Image.Resampling.LANCZOS)

    out_p = os.path.join(SKILLS_DIR, f"icon_{sk_id}.png")
    out.save(out_p, optimize=True)
    write_sprite_meta(out_p + ".meta", deterministic_guid(f"icon:{sk_id}", used_guids), ICON_OUT)
    return out_p


# ---------------------------------------------------------------------------
# 4. QA Contact Sheets (Ferrum-IX: 10 rows + Biomech Sigil; No-Zero: 9 rows + Psychic)
# ---------------------------------------------------------------------------
def build_qa_sheet(species_ids, catalog, sigil_path, sigil_label, title, out_path):
    tw, th = 192, 192
    pad_l, pad_t, sigil_panel_w = 270, 88, 420
    rows = len(species_ids)
    W = pad_l + 4 * tw + sigil_panel_w
    H = max(pad_t + rows * th, pad_t + 640)

    sheet = Image.new("RGB", (W, H), (14, 17, 26))
    dr = ImageDraw.Draw(sheet)
    try:
        ft = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        fh = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 16)
        fl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        fs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    except OSError:
        ft = fh = fl = fs = ImageFont.load_default()

    dr.text((20, 14), title, fill=(170, 232, 255), font=ft)
    headers = ["Portrait (256)", "Skill 1", "Skill 2", "Skill 3 (ULT)"]
    for ci, htxt in enumerate(headers):
        dr.text((pad_l + ci * tw + tw // 2, 62), htxt, fill=(140, 220, 255), font=fh, anchor="mm")
    dr.text((pad_l + 4 * tw + sigil_panel_w // 2, 62), sigil_label, fill=(255, 212, 130), font=fh, anchor="mm")

    for ri, sid in enumerate(species_ids):
        sp = catalog[sid]
        y0 = pad_t + ri * th
        pri = hex_to_rgb(sp["pri_hex"])
        sec = hex_to_rgb(sp["sec_hex"])
        dr.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 24, 36))
        dr.text((12, y0 + 26), sid, fill=pri, font=fl)
        dr.text((12, y0 + 48), f"{sp['tier']} | {sp['sigil_const']}", fill=sec, font=fs)
        dr.text((12, y0 + 68), f"{sp['pri_hex']} / {sp['sec_hex']}", fill=(190, 200, 220), font=fs)
        for s_idx, sk in enumerate(sp["skills"]):
            dr.text((12, y0 + 96 + s_idx * 24), f"s{sk['slot']}: {sk['delivery']}", fill=(165, 182, 206), font=fs)

        cells = [
            os.path.join(PORTRAITS_DIR, f"portrait_{sid}.png"),
            os.path.join(SKILLS_DIR, f"icon_{sid}_s1.png"),
            os.path.join(SKILLS_DIR, f"icon_{sid}_s2.png"),
            os.path.join(SKILLS_DIR, f"icon_{sid}_s3.png"),
        ]
        for ci, cp in enumerate(cells):
            tile = Image.open(cp).convert("RGBA").resize((tw - 6, th - 6), Image.Resampling.LANCZOS)
            bg = Image.new("RGBA", tile.size, (26, 30, 44, 255))
            sheet.paste(Image.alpha_composite(bg, tile).convert("RGB"), (pad_l + ci * tw + 3, y0 + 3))
            dr.rectangle([pad_l + ci * tw, y0, pad_l + (ci + 1) * tw - 1, y0 + th - 1], outline=(42, 54, 74))

    # Right showcase column: large VFX sigil on BOTH dark & checkerboard transparency proof
    sx0 = pad_l + 4 * tw + 20
    sig_im = Image.open(sigil_path).convert("RGBA")
    sig_dark = sig_im.resize((380, 380), Image.Resampling.LANCZOS)
    dark_bg = Image.new("RGBA", (380, 380), (14, 16, 26, 255))
    sheet.paste(Image.alpha_composite(dark_bg, sig_dark).convert("RGB"), (sx0, pad_t + 30))
    dr.rectangle([sx0, pad_t + 30, sx0 + 380, pad_t + 410], outline=(80, 102, 136))
    dr.text((sx0 + 190, pad_t + 428), "On dark gameplay floor (512x512 RGBA)", fill=(190, 210, 235), font=fs, anchor="mm")

    # Transparency checkerboard preview directly underneath
    chk_s = 380
    chk = Image.new("RGBA", (chk_s, chk_s), (68, 76, 94, 255))
    cdr = ImageDraw.Draw(chk)
    step = 20
    for yy in range(0, chk_s, step):
        for xx in range(0, chk_s, step):
            if ((xx // step) + (yy // step)) % 2 == 0:
                cdr.rectangle([xx, yy, xx + step, yy + step], fill=(120, 130, 150, 255))
    chk_y = pad_t + 460
    sheet.paste(Image.alpha_composite(chk, sig_dark).convert("RGB"), (sx0, chk_y))
    dr.rectangle([sx0, chk_y, sx0 + chk_s, chk_y + chk_s], outline=(80, 102, 136))
    dr.text((sx0 + 190, chk_y + chk_s + 18), "Alpha cutout checkerboard verification", fill=(190, 210, 235), font=fs, anchor="mm")

    # Mini palette swatch legend under checkerboard
    sy = chk_y + chk_s + 48
    dr.text((sx0, sy), "Species Palette Check:", fill=(215, 228, 248), font=fl)
    for i, sid in enumerate(species_ids):
        sp = catalog[sid]
        py = sy + 24 + i * 24
        if py + 18 > H:
            break
        dr.rectangle([sx0, py, sx0 + 22, py + 16], fill=hex_to_rgb(sp["pri_hex"]), outline=(230, 230, 240))
        dr.rectangle([sx0 + 26, py, sx0 + 48, py + 16], fill=hex_to_rgb(sp["sec_hex"]), outline=(230, 230, 240))
        dr.text((sx0 + 58, py + 2), f"{sid} ({sp['tier']})", fill=(190, 204, 224), font=fs)

    sheet.save(out_path)
    print(f"[QA] Saved {out_path} ({W}x{H})")


def main():
    os.makedirs(PORTRAITS_DIR, exist_ok=True)
    os.makedirs(SKILLS_DIR, exist_ok=True)
    os.makedirs(VFX_DIR, exist_ok=True)

    catalog = parse_catalog_wave2()
    print(f"[CATALOG] Parsed {len(catalog)} Wave-2 species ({sum(len(v['skills']) for v in catalog.values())} skills).")

    target_metas = [
        os.path.join(VFX_DIR, "vfx_pm_sigil_biomech.png.meta"),
        os.path.join(VFX_DIR, "vfx_pm_sigil_psychic.png.meta"),
    ]
    for sid in WAVE2_ALL_IDS:
        target_metas.append(os.path.join(PORTRAITS_DIR, f"portrait_{sid}.png.meta"))
        for slot in (1, 2, 3):
            target_metas.append(os.path.join(SKILLS_DIR, f"icon_{sid}_s{slot}.png.meta"))
    used_guids = collect_existing_guids(target_metas)
    print(f"[GUIDS] Loaded {len(used_guids)} existing GUIDs from Game/Assets/**/*.meta (excluding {len(target_metas)} targets).")

    # 1. VFX Sigils (512x512 RGBA)
    sigils = build_sigils(used_guids)

    # 2. Portraits (256x256 RGBA) + 3. Skill Icons (256x256 RGBA)
    portrait_paths = []
    skill_paths = []
    for sid in WAVE2_ALL_IDS:
        sp = catalog[sid]
        pp = build_portrait(sp, used_guids)
        portrait_paths.append(pp)
        for sk in sp["skills"]:
            kp = build_skill_icon(sp, sk, used_guids)
            skill_paths.append(kp)
        print(f"  [DONE] {sid} ({sp['tier']}, {sp['sigil_const']}) -> 1 portrait + 3 icons")

    # 4. Two QA contact sheets
    build_qa_sheet(
        WAVE2_FERRUM_IDS,
        catalog,
        sigils["biomech"],
        "vfx_pm_sigil_biomech",
        "Wave-2 Ferrum-IX UI Art QA (10 Species + 30 Skills + Biomech Sigil)",
        QA_FERRUM,
    )
    build_qa_sheet(
        WAVE2_NOZERO_IDS,
        catalog,
        sigils["psychic"],
        "vfx_pm_sigil_psychic",
        "Wave-2 No-Zero UI Art QA (9 Species + 27 Skills + Psychic Sigil)",
        QA_NOZERO,
    )

    # 5. Strict post-build audit
    all_pngs = list(sigils.values()) + portrait_paths + skill_paths
    assert len(all_pngs) == 78, f"Expected 78 PNGs, got {len(all_pngs)}"
    for p in all_pngs:
        im = Image.open(p)
        exp = (SIGIL_OUT, SIGIL_OUT) if p in sigils.values() else (256, 256)
        assert im.size == exp and im.mode == "RGBA", f"Bad image {p}: {im.size} {im.mode}"
        a_min, a_max = im.getchannel("A").getextrema()
        assert a_min == 0 and a_max == 255, f"Missing transparency range on {p}: ({a_min}, {a_max})"
        mp = p + ".meta"
        assert os.path.exists(mp), f"Missing meta: {mp}"

    # Full repo GUID uniqueness check
    seen = {}
    dups = []
    invalid = 0
    for mp in glob.glob(os.path.join(REPO_ROOT, "Game/Assets/**/*.meta"), recursive=True):
        with open(mp, "r", encoding="utf-8", errors="ignore") as f:
            m = re.search(r"^guid:\s*([0-9a-f]{32})", f.read(320), re.M)
        if not m:
            invalid += 1
            continue
        g = m.group(1)
        if g in seen:
            dups.append((g, seen[g], mp))
        else:
            seen[g] = mp
    assert not dups, f"GUID collisions detected: {dups[:5]}"
    print(f"[AUDIT] PNGs=78 (2 sigils 512, 19 portraits 256, 57 icons 256) | ALL RGBA transparent corners OK")
    print(f"[AUDIT] Global .meta GUIDs: total={len(seen)} unique={len(seen)} dups={len(dups)} invalid={invalid}")


if __name__ == "__main__":
    main()
