"""
Wave-3 AAA UI Art Builder for Planetary Monsters (Phases 5-9:
Miragem de Vidro, Selva de Vyr, Fenda dos Destrocos, Eclipse Perpetuo, Mar de Nevoa Omega).

Generates 105 brand-new RGBA PNG assets + 105 Unity Sprite .png.meta files
(zero GUID collisions, deterministic prefix `pm_f59_ui:`):
  - 5 transparent 512x512 RGBA Biome VFX Sigils:
      vfx_pm_sigil_mirage.png, vfx_pm_sigil_jungle.png, vfx_pm_sigil_rift.png,
      vfx_pm_sigil_eclipse.png, vfx_pm_sigil_storm.png
  - 25 ornate 256x256 RGBA Portraits (composited from real Cycles studio bust renders)
  - 75 bespoke 256x256 RGBA Skill Icons (unique curated VFX compositing +
      mechanic-specific volumetric overlays + Wave-1/2 rounded bevel frames +
      grand golden/cosmic crown frames for Slot 3 ultimates)
  - 2 QA contact sheets: f59_ui_art_f56_qa.png, f59_ui_art_f789_qa.png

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
RAW_PORTRAITS_DIR = os.path.join(ARTIFACTS_DIR, "scratch/f59_monsters/raw_portraits")
RAW_SIGILS_DIR = os.path.join(ARTIFACTS_DIR, "scratch/f59_monsters/raw_sigils")

UI_ROOT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/PlanetaryMonsters")
PORTRAITS_DIR = os.path.join(UI_ROOT, "Portraits")
SKILLS_DIR = os.path.join(UI_ROOT, "Skills")
VFX_DIR = os.path.join(UI_ROOT, "Vfx")

VOID_VFX = os.path.join(REPO_ROOT, "Game/Assets/Resources/VFX/VoidPathSkills")
STAGES_VFX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/VFX/SkillStages")
TEMPLATE_META = os.path.join(UI_ROOT, "Vfx/vfx_pm_sigil_volcanic.png.meta")
CATALOG_CS = os.path.join(REPO_ROOT, "Game/Assets/Scripts/Core/Monsters/PlanetaryMonsterCatalog.cs")

QA_F56 = os.path.join(ARTIFACTS_DIR, "f59_ui_art_f56_qa.png")
QA_F789 = os.path.join(ARTIFACTS_DIR, "f59_ui_art_f789_qa.png")

WORK = 512   # 2x supersampled canvas for crisp 256x256 output
ICON_OUT = 256
PORTRAIT_OUT = 256
SIGIL_OUT = 512

# Exact 25 Wave-3 species across Phases 5-9
F5_MIRAGE_IDS = [
    "pm_tripode_espelho_silica",
    "pm_balanca_calice_oraculo",
    "pm_peao_litoide_orbita_ocular",
    "pm_fole_duna_vidro_sussurrante",
]
F6_JUNGLE_IDS = [
    "pm_bexiga_torre_esporos",
    "pm_favo_cesto_ambulante",
    "pm_sino_raiz_invertido",
    "pm_glandula_arco_purificadora",
    "pm_draga_sanguessuga_raiz",
    "pm_altar_corola_bicefalo",
]
F7_RIFT_IDS = [
    "pm_quilha_ossaria_vacuo",
    "pm_mola_abissal_ventosa",
    "pm_vertebra_catedral_ambulante",
    "pm_saco_barometro_vacuo",
    "pm_fenda_mandibula_tricefala",
    "pm_nodulo_ancora_obsidiana",
    "pm_estrela_pilar_seis_lobulos",
]
F8_ECLIPSE_IDS = [
    "pm_turibulo_vivo_aurora",
    "pm_coluna_cerebro_incandescente",
    "pm_helio_semente_carnivora",
    "pm_estalagmite_fossil_gelo",
]
F9_STORM_IDS = [
    "pm_boia_pulmao_sal_ionico",
    "pm_vela_ossea_tempestade",
    "pm_sifao_turbina_vivo",
    "pm_quilha_eletro_mare",
]

F56_IDS = F5_MIRAGE_IDS + F6_JUNGLE_IDS
F789_IDS = F7_RIFT_IDS + F8_ECLIPSE_IDS + F9_STORM_IDS
WAVE3_ALL_IDS = F56_IDS + F789_IDS

SPECIES_MAP_NAME = {}
for _s in F5_MIRAGE_IDS:
    SPECIES_MAP_NAME[_s] = "MiragemDeVidro"
for _s in F6_JUNGLE_IDS:
    SPECIES_MAP_NAME[_s] = "SelvaVyr"
for _s in F7_RIFT_IDS:
    SPECIES_MAP_NAME[_s] = "FendaDestrocos"
for _s in F8_ECLIPSE_IDS:
    SPECIES_MAP_NAME[_s] = "EclipsePerpetuo"
for _s in F9_STORM_IDS:
    SPECIES_MAP_NAME[_s] = "MarDeNevoa"

BIOME_DARK_BASE = {
    "MiragemDeVidro": (18, 13, 8),
    "SelvaVyr": (6, 16, 12),
    "FendaDestrocos": (8, 8, 22),
    "EclipsePerpetuo": (14, 8, 20),
    "MarDeNevoa": (6, 14, 24),
}

SIGIL_FILE_MAP = {
    "SigilVolcanic": "vfx_pm_sigil_volcanic.png",
    "SigilAmber": "vfx_pm_sigil_amber.png",
    "SigilOssuary": "vfx_pm_sigil_ossuary.png",
    "SigilCrystal": "vfx_pm_sigil_crystal.png",
    "SigilMist": "vfx_pm_sigil_mist.png",
    "SigilBiomech": "vfx_pm_sigil_biomech.png",
    "SigilPsychic": "vfx_pm_sigil_psychic.png",
    "SigilMirage": "vfx_pm_sigil_mirage.png",
    "SigilJungle": "vfx_pm_sigil_jungle.png",
    "SigilRift": "vfx_pm_sigil_rift.png",
    "SigilEclipse": "vfx_pm_sigil_eclipse.png",
    "SigilStorm": "vfx_pm_sigil_storm.png",
}

# 75 COMPLETELY UNIQUE curated visual recipes:
# (bg_source, fg_source, fg_rot_deg, overlay_style_seed, bg_scale)
# Prefix: "S:" = SkillStages, "V:" = VoidPathSkills, "G:" = PM VFX Sigil
SKILL_RECIPES = {
    # --- PHASE 5: MIRAGEM DE VIDRO (4 species x 3 = 12 skills) ---
    "pm_tripode_espelho_silica_s1": ("G:vfx_pm_sigil_mirage.png", "S:stage_abyssal_prism_rift.png", -18, "silica_glare", 1.12),
    "pm_tripode_espelho_silica_s2": ("S:stage_chrono_astrolabe_ring.png", "G:vfx_pm_sigil_mirage.png", 24, "tempered_ward", 1.10),
    "pm_tripode_espelho_silica_s3": ("S:stage_solar_supernova_corona.png", "S:stage_weather_celestial_rays.png", 12, "dune_solar", 1.14),

    "pm_balanca_calice_oraculo_s1": ("S:stage_summon_constellation_gate.png", "V:eclipse_ui4_meteor_orb.png", -22, "twin_fate_orbs", 1.15),
    "pm_balanca_calice_oraculo_s2": ("S:stage_orbital_reticle_hud.png", "V:curse_a2_triad_seal.png", 16, "scale_silence", 1.12),
    "pm_balanca_calice_oraculo_s3": ("S:stage_legendary_chrono_shatter.png", "S:stage_gravity_lensing_vortex.png", -14, "glass_pendulum", 1.10),

    "pm_peao_litoide_orbita_ocular_s1": ("S:stage_cyber_phase_glitch.png", "S:stage_kinetic_slash_crescent.png", -26, "white_sq_adv", 1.14),
    "pm_peao_litoide_orbita_ocular_s2": ("S:stage_psionic_mind_iris.png", "S:stage_titan_orbital_bastion.png", 0, "five_eye_guard", 1.10),
    "pm_peao_litoide_orbita_ocular_s3": ("G:vfx_pm_sigil_mirage.png", "V:curse_a1_abyss_iris.png", 18, "ocular_check", 1.12),

    "pm_fole_duna_vidro_sussurrante_s1": ("S:stage_harmonic_neon_wave.png", "S:stage_draconic_breath_crest.png", -16, "three_flutes", 1.18),
    "pm_fole_duna_vidro_sussurrante_s2": ("G:vfx_pm_sigil_crystal.png", "S:stage_anu_butterfly_seal.png", 12, "crystal_aegis", 1.10),
    "pm_fole_duna_vidro_sussurrante_s3": ("S:stage_harmonic_astral_choir.png", "V:singularity_a4_infall_spirals.png", 8, "glass_requiem", 1.12),

    # --- PHASE 6: SELVA DE VYR (6 species x 3 = 18 skills) ---
    "pm_bexiga_torre_esporos_s1": ("S:stage_ground_bio_spore_pool.png", "V:entropy_4_decay_spores.png", 24, "emerald_jet", 1.16),
    "pm_bexiga_torre_esporos_s2": ("V:plague_2_miasma_vortex.png", "V:plague_4_acid_droplets.png", -18, "acid_ferment", 1.14),
    "pm_bexiga_torre_esporos_s3": ("G:vfx_pm_sigil_jungle.png", "V:entropy_3_venom_burst.png", 10, "spore_rupture", 1.12),

    "pm_favo_cesto_ambulante_s1": ("G:vfx_pm_sigil_amber.png", "V:specter_a7_venom_sparks.png", -28, "amber_stingers", 1.14),
    "pm_favo_cesto_ambulante_s2": ("S:stage_bio_alchemy_helix.png", "S:stage_genesis_crystal_roots.png", 15, "canopy_wax", 1.10),
    "pm_favo_cesto_ambulante_s3": ("V:plague_5_ground_mandala.png", "S:stage_ground_bio_spore_pool.png", 22, "hive_overflow", 1.12),

    "pm_sino_raiz_invertido_s1": ("G:vfx_pm_sigil_jungle.png", "S:stage_harmonic_neon_wave.png", -20, "bell_toll", 1.12),
    "pm_sino_raiz_invertido_s2": ("V:curse_a6_blind_veil.png", "V:plague_3_skull_wisps.png", 14, "drowsy_mist", 1.14),
    "pm_sino_raiz_invertido_s3": ("S:stage_genesis_crystal_roots.png", "S:stage_harmonic_astral_choir.png", -12, "hollow_root", 1.10),

    "pm_glandula_arco_purificadora_s1": ("V:plague_1_vial_rupture.png", "S:stage_draconic_breath_crest.png", 18, "nectar_spray", 1.16),
    "pm_glandula_arco_purificadora_s2": ("G:vfx_pm_sigil_jungle.png", "S:stage_titan_orbital_bastion.png", 30, "pure_sap", 1.10),
    "pm_glandula_arco_purificadora_s3": ("S:stage_weather_celestial_rays.png", "S:stage_bio_alchemy_helix.png", -10, "bio_purge", 1.12),

    "pm_draga_sanguessuga_raiz_s1": ("V:entropy_5_ground_scar.png", "V:entropy_2_void_claws.png", 22, "dredger_lunge", 1.16),
    "pm_draga_sanguessuga_raiz_s2": ("S:stage_ground_bio_spore_pool.png", "V:plague_2_miasma_vortex.png", -24, "putrid_bile", 1.15),
    "pm_draga_sanguessuga_raiz_s3": ("V:entropy_6_entropy_ring.png", "V:curse_a4_siphon_heart.png", 14, "mire_siphon", 1.12),

    "pm_altar_corola_bicefalo_s1": ("G:vfx_pm_sigil_jungle.png", "V:curse_a3_siphon_beam.png", -30, "twin_corolla", 1.14),
    "pm_altar_corola_bicefalo_s2": ("S:stage_anu_butterfly_seal.png", "V:plague_6_omen_ring.png", 0, "sacred_petal", 1.10),
    "pm_altar_corola_bicefalo_s3": ("S:stage_ground_sacred_cathedral.png", "S:stage_genesis_crystal_roots.png", 18, "canopy_bloom", 1.12),

    # --- PHASE 7: FENDA DOS DESTROCOS (7 species x 3 = 21 skills) ---
    "pm_quilha_ossaria_vacuo_s1": ("V:meteor_a2_obsidian_comet.png", "S:stage_kinetic_slash_crescent.png", 28, "keel_ram", 1.16),
    "pm_quilha_ossaria_vacuo_s2": ("V:meteor_a7_debris_shards.png", "V:eclipse_b8_void_shards.png", -16, "star_girder", 1.14),
    "pm_quilha_ossaria_vacuo_s3": ("V:meteor_a5_crater_decal.png", "V:meteor_a6_shockwave_ring.png", 10, "decomp_slam", 1.12),

    "pm_mola_abissal_ventosa_s1": ("V:singularity_a4_infall_spirals.png", "V:singularity_a7_slow_tether.png", -18, "orbital_pull", 1.14),
    "pm_mola_abissal_ventosa_s2": ("V:singularity_a6_pulse_wave.png", "V:eclipse_a6_rift_lightning.png", 24, "cyan_dome", 1.14),
    "pm_mola_abissal_ventosa_s3": ("G:vfx_pm_sigil_rift.png", "V:singularity_a1_event_horizon.png", 0, "coil_collapse", 1.12),

    "pm_vertebra_catedral_ambulante_s1": ("S:stage_ground_sacred_cathedral.png", "V:curse_a1_abyss_iris.png", -14, "vault_gaze", 1.14),
    "pm_vertebra_catedral_ambulante_s2": ("G:vfx_pm_sigil_rift.png", "S:stage_titan_orbital_bastion.png", 0, "split_nave", 1.10),
    "pm_vertebra_catedral_ambulante_s3": ("S:stage_ground_void_abyss_rift.png", "S:stage_legendary_cosmic_singularity.png", 12, "sacred_arch", 1.12),

    "pm_saco_barometro_vacuo_s1": ("V:eclipse_a2_corona_rays.png", "V:eclipse_b1_apoc_meteor.png", -26, "porthole_flare", 1.14),
    "pm_saco_barometro_vacuo_s2": ("V:singularity_a5_ground_well.png", "V:eclipse_ui6_gravity_pulse.png", 18, "low_pressure", 1.12),
    "pm_saco_barometro_vacuo_s3": ("V:eclipse_a3_accretion_vortex.png", "V:eclipse_a4_relativistic_jet.png", -22, "crit_depress", 1.14),

    "pm_fenda_mandibula_tricefala_s1": ("V:eclipse_b5_abyss_fissure.png", "V:specter_a5_scythe_arc.png", 20, "tri_jaw_rend", 1.15),
    "pm_fenda_mandibula_tricefala_s2": ("V:eclipse_a5_apocalypse_seal.png", "V:specter_a6_shadow_chains.png", 0, "sealed_rift", 1.10),
    "pm_fenda_mandibula_tricefala_s3": ("S:stage_legendary_reality_fracture.png", "V:eclipse_a3_accretion_vortex.png", 16, "tri_maelstrom", 1.10),

    "pm_nodulo_ancora_obsidiana_s1": ("V:specter_a2_portal_rift.png", "V:eclipse_a4_relativistic_jet.png", -32, "cube_slit", 1.14),
    "pm_nodulo_ancora_obsidiana_s2": ("V:eclipse_b4_gravity_crush.png", "V:eclipse_b7_stun_sigil.png", 0, "four_pillar", 1.12),
    "pm_nodulo_ancora_obsidiana_s3": ("G:vfx_pm_sigil_rift.png", "V:eclipse_a7_implosion_flash.png", 22, "zero_anchor", 1.12),

    "pm_estrela_pilar_seis_lobulos_s1": ("V:singularity_a3_lensing_halo.png", "V:eclipse_b8_void_shards.png", 16, "hex_star", 1.14),
    "pm_estrela_pilar_seis_lobulos_s2": ("V:specter_b1_ground_halo.png", "S:stage_chrono_astrolabe_ring.png", 0, "six_rampart", 1.10),
    "pm_estrela_pilar_seis_lobulos_s3": ("V:singularity_a2_accretion_disk.png", "S:stage_legendary_reality_fracture.png", -14, "sym_rupture", 1.12),

    # --- PHASE 8: ECLIPSE PERPETUO (4 species x 3 = 12 skills) ---
    "pm_turibulo_vivo_aurora_s1": ("S:stage_solar_phoenix_wings.png", "V:curse_a6_blind_veil.png", -18, "dawn_incense", 1.16),
    "pm_turibulo_vivo_aurora_s2": ("G:vfx_pm_sigil_eclipse.png", "S:stage_anu_butterfly_seal.png", 12, "twilight_veil", 1.10),
    "pm_turibulo_vivo_aurora_s3": ("S:stage_legendary_celestial_eclipse.png", "S:stage_solar_supernova_corona.png", 0, "twin_sun_lit", 1.10),

    "pm_coluna_cerebro_incandescente_s1": ("S:stage_psionic_mind_iris.png", "V:curse_a5_mind_fracture.png", -20, "penumbra_syn", 1.14),
    "pm_coluna_cerebro_incandescente_s2": ("G:vfx_pm_sigil_eclipse.png", "S:stage_titan_orbital_bastion.png", -30, "obsidian_ctx", 1.10),
    "pm_coluna_cerebro_incandescente_s3": ("S:stage_legendary_cosmic_singularity.png", "V:eclipse_a1_supreme_core.png", 14, "syn_supernova", 1.10),

    "pm_helio_semente_carnivora_s1": ("S:stage_ground_magma_fissure.png", "V:specter_b2_strike_cross.png", -24, "solar_bite", 1.15),
    "pm_helio_semente_carnivora_s2": ("V:meteor_a3_sky_rift.png", "V:entropy_4_decay_spores.png", 18, "ember_pollen", 1.14),
    "pm_helio_semente_carnivora_s3": ("G:vfx_pm_sigil_eclipse.png", "V:eclipse_a2_corona_rays.png", 26, "lesser_sun", 1.12),

    "pm_estalagmite_fossil_gelo_s1": ("S:stage_ground_cryo_bloom.png", "S:stage_draconic_breath_crest.png", -14, "fossil_frost", 1.16),
    "pm_estalagmite_fossil_gelo_s2": ("G:vfx_pm_sigil_crystal.png", "V:eclipse_b7_stun_sigil.png", 0, "permafrost", 1.10),
    "pm_estalagmite_fossil_gelo_s3": ("S:stage_ground_cryo_bloom.png", "V:meteor_a4_impact_flash.png", 20, "obsidian_ice", 1.12),

    # --- PHASE 9: MAR DE NEVOA OMEGA (4 species x 3 = 12 skills) ---
    "pm_boia_pulmao_sal_ionico_s1": ("G:vfx_pm_sigil_storm.png", "V:eclipse_a6_rift_lightning.png", -22, "ionic_brine", 1.14),
    "pm_boia_pulmao_sal_ionico_s2": ("S:stage_ground_storm_circuit.png", "V:singularity_a5_ground_well.png", 14, "brine_pool", 1.14),
    "pm_boia_pulmao_sal_ionico_s3": ("V:singularity_a6_pulse_wave.png", "V:eclipse_a7_implosion_flash.png", 0, "elec_exhale", 1.12),

    "pm_vela_ossea_tempestade_s1": ("S:stage_ground_storm_circuit.png", "V:eclipse_a6_rift_lightning.png", 28, "omega_bolts", 1.14),
    "pm_vela_ossea_tempestade_s2": ("G:vfx_pm_sigil_storm.png", "S:stage_titan_orbital_bastion.png", 0, "sail_aegis", 1.10),
    "pm_vela_ossea_tempestade_s3": ("G:vfx_pm_sigil_storm.png", "S:stage_gravity_lensing_vortex.png", 16, "omega_eye", 1.12),

    "pm_sifao_turbina_vivo_s1": ("S:stage_astral_blade_tempest.png", "S:stage_draconic_breath_crest.png", -26, "turbine_jet", 1.16),
    "pm_sifao_turbina_vivo_s2": ("S:stage_chrono_astrolabe_ring.png", "V:eclipse_ui6_gravity_pulse.png", 24, "rotor_ward", 1.10),
    "pm_sifao_turbina_vivo_s3": ("S:stage_gravity_lensing_vortex.png", "S:stage_ground_storm_circuit.png", -12, "intake_mael", 1.12),

    "pm_quilha_eletro_mare_s1": ("S:stage_astral_blade_tempest.png", "S:stage_kinetic_slash_crescent.png", 20, "tide_slash", 1.15),
    "pm_quilha_eletro_mare_s2": ("S:stage_harmonic_neon_wave.png", "V:eclipse_a4_relativistic_jet.png", -30, "high_volt", 1.14),
    "pm_quilha_eletro_mare_s3": ("V:eclipse_b2_meteor_pillar.png", "S:stage_ground_storm_circuit.png", 10, "voltaic_nova", 1.12),
}


def hex_to_rgb(h):
    h = h.strip().lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def parse_catalog_wave3():
    """Parse PlanetaryMonsterCatalog.cs so every species/skill matches source of truth."""
    with open(CATALOG_CS, "r", encoding="utf-8") as f:
        src = f.read()

    species_map = {}
    chunks = src.split("RegisterSpecies(")[1:]
    for ch in chunks:
        m_id = re.search(r'id:\s*"([^"]+)"', ch)
        if not m_id:
            continue
        sid = m_id.group(1)
        if sid not in WAVE3_ALL_IDS:
            continue
        m_tier = re.search(r"tier:\s*PlanetaryMonsterThreatTier\.(\w+)", ch)
        m_pri = re.search(r'priHex:\s*"(#[0-9A-Fa-f]{6})"', ch)
        m_sec = re.search(r'secHex:\s*"(#[0-9A-Fa-f]{6})"', ch)
        m_sig = re.search(r"sigil:\s*(\w+)", ch)
        m_name_pt = re.search(r'namePt:\s*"([^"]+)"', ch)
        m_name_en = re.search(r'nameEn:\s*"([^"]+)"', ch)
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
            "map": SPECIES_MAP_NAME[sid],
            "name_pt": m_name_pt.group(1),
            "name_en": m_name_en.group(1),
            "tier": m_tier.group(1),
            "pri_hex": m_pri.group(1),
            "sec_hex": m_sec.group(1),
            "sigil_const": m_sig.group(1),
            "skills": sorted(skills, key=lambda s: s["slot"]),
        }

    missing = [s for s in WAVE3_ALL_IDS if s not in species_map]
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
        g = hashlib.sha256(f"pm_f59_ui:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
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

    l3 = lum[:, :, None]
    t1 = np.clip(l3 * 2.15, 0.0, 1.0)
    t2 = np.clip((l3 - 0.52) * 2.08, 0.0, 1.0)
    out = s_col * (1.0 - t1) + (p_col * glow) * t1
    out = out * (1.0 - t2) + (q_col * (glow * 1.02)) * t2

    spec = np.power(lum, 3.8)[:, :, None] * hot_core
    out = out * (1.0 - spec) + hi_col * spec

    orig_boost = np.clip(rgb * 1.05, 0.0, 1.0)
    out = out * 0.84 + orig_boost * 0.16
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
def extract_white_bg_sigil(raw_path, out_size=SIGIL_OUT, trim_r=0.495, punch_outer_white=False):
    """Remove exterior pure-white background while keeping interior glowing whites opaque."""
    im = Image.open(raw_path).convert("RGB")
    if im.size != (out_size, out_size):
        im = im.resize((out_size, out_size), Image.Resampling.LANCZOS)
    arr = np.asarray(im, dtype=np.float32)
    h, w, _ = arr.shape

    mx = arr.max(axis=2)
    mn = arr.min(axis=2)
    sat = mx - mn
    is_white_cand = (mn > 224) & (sat < 28)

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

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((xx - w * 0.5) / w) ** 2 + ((yy - h * 0.5) / h) ** 2)

    if punch_outer_white:
        # Clean enclosed pure-white gaps strictly in outer ornamental frame rings (keeps center core solid)
        outer_white = (d > 0.365) & (mn > 242) & (sat < 12)
        bg = bg | outer_white

    alpha = (~bg).astype(np.float32)

    near_bg = Image.fromarray((bg.astype(np.uint8) * 255)).filter(ImageFilter.MaxFilter(5))
    near_bg_mask = (np.asarray(near_bg, dtype=np.float32) / 255.0) > 0.5
    fringe = near_bg_mask & (~bg)
    whiteness = np.clip((mn - 190.0) / 65.0, 0.0, 1.0) * np.clip((52.0 - sat) / 52.0, 0.0, 1.0)
    alpha[fringe] = np.clip(1.0 - whiteness[fringe] * 0.85, 0.05, 1.0)

    rgb = arr.copy()
    semi = fringe & (alpha > 0.05) & (alpha < 0.99)
    a_safe = np.maximum(alpha[semi, None], 0.18)
    rgb[semi] = np.clip((rgb[semi] - 255.0 * (1.0 - a_safe)) / a_safe, 0.0, 255.0)

    rad_trim = np.clip((trim_r - d) / 0.025, 0.0, 1.0)
    alpha *= rad_trim

    a_img = Image.fromarray((alpha * 255.0).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))
    alpha_clean = np.asarray(a_img, dtype=np.float32) / 255.0
    alpha_clean[bg] = 0.0

    rgba = np.dstack([np.clip(rgb, 0, 255), np.clip(alpha_clean * 255.0, 0, 255)]).astype(np.uint8)
    out = Image.fromarray(rgba, mode="RGBA")
    r, g, b, a = out.split()
    rgb_im = Image.merge("RGB", (r, g, b))
    rgb_im = ImageEnhance.Contrast(rgb_im).enhance(1.10)
    rgb_im = ImageEnhance.Color(rgb_im).enhance(1.14)
    rgb_im = ImageEnhance.Sharpness(rgb_im).enhance(1.12)
    r2, g2, b2 = rgb_im.split()
    return Image.merge("RGBA", (r2, g2, b2, a))


def build_sigils(used_guids):
    specs = [
        ("mirage", "mirage_raw.jpg", "vfx_pm_sigil_mirage.png", True),
        ("jungle", "jungle_raw.jpg", "vfx_pm_sigil_jungle.png", True),
        ("rift", "rift_raw.jpg", "vfx_pm_sigil_rift.png", True),
        ("eclipse", "eclipse_raw.jpg", "vfx_pm_sigil_eclipse.png", False),
        ("storm", "storm_raw.jpg", "vfx_pm_sigil_storm.png", True),
    ]
    built = {}
    for key, raw_name, out_name, punch_outer in specs:
        raw_p = os.path.join(RAW_SIGILS_DIR, raw_name)
        assert os.path.exists(raw_p), f"Missing raw sigil image: {raw_p}"
        out_p = os.path.join(VFX_DIR, out_name)
        im = extract_white_bg_sigil(raw_p, SIGIL_OUT, punch_outer_white=punch_outer)
        im.save(out_p, optimize=True)
        write_sprite_meta(out_p + ".meta", deterministic_guid(f"sigil:{key}", used_guids), SIGIL_OUT)
        built[key] = out_p
        print(f"  [SIGIL:ai_raw] {out_name} {im.size} {im.mode}")
    return built


# ---------------------------------------------------------------------------
# 2. Ornate 256x256 RGBA Portraits (from real Cycles 3D studio busts)
# ---------------------------------------------------------------------------
def draw_portrait_bezel(pri_rgb, sec_rgb, tier):
    """Build ornate circular metallic portrait frame at 512x512 matching tier."""
    ov = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    c = WORK * 0.5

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

    glow = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    gdr = ImageDraw.Draw(glow)
    gdr.ellipse([22, 22, WORK - 22, WORK - 22], outline=pri_rgb + (190,), width=22 if tier == "Apex" else 14)
    if tier == "Apex":
        gdr.ellipse([16, 16, WORK - 16, WORK - 16], outline=sec_rgb + (135,), width=10)
    glow = glow.filter(ImageFilter.GaussianBlur(10))
    ov = alpha_blend(ov, glow, 0.90)
    dr = ImageDraw.Draw(ov)

    dr.ellipse([24, 24, WORK - 24, WORK - 24], outline=(18, 20, 28, 255), width=26)
    dr.ellipse([26, 26, WORK - 26, WORK - 26], outline=ring_mid + (255,), width=18)

    dr.ellipse([21, 21, WORK - 21, WORK - 21], outline=ring_outer + (255,), width=w_outer // 2 + 2)
    dr.ellipse([40, 40, WORK - 40, WORK - 40], outline=inner_glow + (245,), width=4 if tier != "Normal" else 3)
    dr.ellipse([44, 44, WORK - 44, WORK - 44], outline=(255, 248, 232, 165), width=2)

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
    bg_base_col = BIOME_DARK_BASE[spec["map"]]

    raw_p = os.path.join(RAW_PORTRAITS_DIR, f"{sid}.png")
    assert os.path.exists(raw_p), f"Missing raw portrait: {raw_p}"

    canvas = Image.new("RGBA", (WORK, WORK), bg_base_col + (255,))
    canvas = alpha_blend(canvas, radial_glow(pri, 0.5, 0.44, 0.05, 0.48, peak=0.72, power=1.55), 1.0)
    canvas = alpha_blend(canvas, radial_glow(sec, 0.5, 0.30, 0.0, 0.35, peak=0.40, power=2.1), 1.0)

    # Subtle rotated biome sigil watermark behind monster
    sig_p = os.path.join(VFX_DIR, SIGIL_FILE_MAP[spec["sigil_const"]])
    if os.path.exists(sig_p):
        rot = (hashlib.sha256(sid.encode()).digest()[0] % 36) - 18
        sig = load_rgba(sig_p, WORK).rotate(rot, resample=Image.Resampling.BICUBIC)
        sig_g = duotone_grade(sig, pri, sec, shadow_rgb=bg_base_col, contrast=1.18, glow=1.12, hot_core=0.22)
        canvas = screen_blend(canvas, sig_g, opacity=0.32 if tier == "Apex" else 0.24)

    # Floating atmosphere dust / spores / prism sparks
    rng = random.Random(hashlib.sha256(sid.encode()).digest())
    sparks = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    sdr = ImageDraw.Draw(sparks)
    for _ in range(30):
        px = rng.uniform(68, WORK - 68)
        py = rng.uniform(68, WORK - 68)
        sr = rng.uniform(1.5, 4.2)
        col = sec if rng.random() > 0.45 else pri
        sdr.ellipse([px - sr, py - sr, px + sr, py + sr], fill=col + (rng.randint(125, 238),))
    canvas = add_blend(canvas, sparks.filter(ImageFilter.GaussianBlur(1.2)), 0.78)

    # Composite real Cycles 3D studio bust render (all 25 verified true RGBA)
    raw = Image.open(raw_p).convert("RGBA")
    bust = raw.resize((int(WORK * 0.88), int(WORK * 0.88)), Image.Resampling.LANCZOS)
    tmp = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    off_x = (WORK - bust.width) // 2
    off_y = (WORK - bust.height) // 2 + 8
    tmp.paste(bust, (off_x, off_y), bust)

    # Rim backlight halo matching SecondaryHex for crisp figure-ground pop
    rim_mask = tmp.getchannel("A").filter(ImageFilter.GaussianBlur(14))
    rim_arr = np.zeros((WORK, WORK, 4), dtype=np.uint8)
    rim_arr[:, :, 0] = sec[0]
    rim_arr[:, :, 1] = sec[1]
    rim_arr[:, :, 2] = sec[2]
    rim_arr[:, :, 3] = np.clip(np.asarray(rim_mask, dtype=np.float32) * 0.88, 0, 255).astype(np.uint8)
    canvas = add_blend(canvas, Image.fromarray(rim_arr, mode="RGBA"), 0.68)

    br, bg_c, bb, ba = tmp.split()
    b_rgb = Image.merge("RGB", (br, bg_c, bb))
    b_rgb = ImageEnhance.Contrast(b_rgb).enhance(1.10)
    b_rgb = ImageEnhance.Color(b_rgb).enhance(1.06)
    b_rgb = ImageEnhance.Sharpness(b_rgb).enhance(1.18)
    br2, bg2, bb2 = b_rgb.split()
    bust_ready = Image.merge("RGBA", (br2, bg2, bb2, ba))
    canvas = alpha_blend(canvas, bust_ready, 1.0)

    # Inner vignette + circular clip inside bezel inner ring
    yy, xx = np.mgrid[0:WORK, 0:WORK].astype(np.float32)
    d = np.sqrt(((xx - WORK * 0.5) / WORK) ** 2 + ((yy - WORK * 0.5) / WORK) ** 2)
    inner_vig = np.clip((d - 0.31) / 0.14, 0.0, 1.0) * 0.58
    c_arr = np.asarray(canvas, dtype=np.float32)
    c_arr[:, :, :3] *= (1.0 - inner_vig[:, :, None])
    clip_mask = np.clip((0.435 - d) / 0.012, 0.0, 1.0)
    c_arr[:, :, 3] *= clip_mask
    clipped = Image.fromarray(c_arr.astype(np.uint8), mode="RGBA")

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
            dr.polygon([(ex + 18, ey - 18), (ex + 2, ey - 24), (ex - 8, ey - 6)], fill=hot + (235,))

    elif delivery == "GroundNova":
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
        rx, ry = 188, 94
        cy = 332
        for s, w, col in ((1.0, 10, pri_rgb), (0.76, 6, sec_rgb), (0.50, 4, hot)):
            pts = []
            for k in range(6):
                ang = k * math.pi / 3.0 + math.pi / 6.0
                pts.append((c + math.cos(ang) * rx * s, cy + math.sin(ang) * ry * s))
            dr.polygon(pts, outline=col + (215,), width=w)
        for px, ph, hw in ((162, 180, 13), (256, 245, 18), (350, 175, 13), (208, 135, 10), (306, 145, 10)):
            col = sec_rgb if abs(px - 256) < 40 else pri_rgb
            dr.polygon([(px, cy - ph), (px + hw, cy + 2), (px, cy + 12), (px - hw, cy + 2)], fill=col + (155,))
            dr.polygon([(px, cy - ph * 0.90), (px + hw * 0.35, cy), (px - hw * 0.35, cy)], fill=hot + (195,))

    elif delivery == "WardBastion":
        pts_o, pts_m, pts_i = [], [], []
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
        arms = 5 if is_ult else 4
        for arm in range(arms):
            base_a = arm * (2.0 * math.pi / arms)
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
    return alpha_blend(bloom, layer, 0.90)


def apply_skill_frame(im, pri_rgb, sec_rgb, is_ult=False):
    """Wave-1/2 rounded-square metallic bezel; grand golden/cosmic crown frame on Slot 3."""
    size = WORK
    corner_r = 46
    margin = 16 if is_ult else 12

    mask = Image.new("L", (size, size), 0)
    mdr = ImageDraw.Draw(mask)
    mdr.rounded_rectangle([margin, margin, size - margin, size - margin], radius=corner_r, fill=255)
    arr = np.asarray(im, dtype=np.float32)
    arr[:, :, 3] *= (np.asarray(mask, dtype=np.float32) / 255.0)
    clipped = Image.fromarray(arr.astype(np.uint8), mode="RGBA")

    ov = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    dr = ImageDraw.Draw(ov)

    if is_ult:
        aura = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        adr = ImageDraw.Draw(aura)
        adr.rounded_rectangle([10, 10, size - 10, size - 10], radius=corner_r + 6, outline=sec_rgb + (225,), width=18)
        ov = alpha_blend(ov, aura.filter(ImageFilter.GaussianBlur(8)), 0.90)
        dr = ImageDraw.Draw(ov)
        dr.rounded_rectangle([12, 12, size - 12, size - 12], radius=corner_r + 2, outline=(20, 14, 10, 255), width=22)
        dr.rounded_rectangle([14, 14, size - 14, size - 14], radius=corner_r, outline=(244, 198, 92, 255), width=11)
        dr.rounded_rectangle([24, 24, size - 24, size - 24], radius=corner_r - 8, outline=sec_rgb + (245,), width=5)
        dr.rounded_rectangle([29, 29, size - 29, size - 29], radius=corner_r - 12, outline=(255, 248, 224, 185), width=2)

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
        tc = size * 0.5
        dr.polygon(
            [(tc, 1), (tc + 20, 19), (tc, 38), (tc - 20, 19)],
            fill=(255, 226, 128, 255),
            outline=(42, 22, 8, 255),
        )
        dr.polygon([(tc, 8), (tc + 10, 19), (tc, 30), (tc - 10, 19)], fill=sec_rgb + (255,))
    else:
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
    dark_base = BIOME_DARK_BASE[spec["map"]]

    pri_lum = (0.299 * pri[0] + 0.587 * pri[1] + 0.114 * pri[2]) / 255.0
    sec_lum = (0.299 * sec[0] + 0.587 * sec[1] + 0.114 * sec[2]) / 255.0
    bright_t = max(0.0, min(1.0, ((pri_lum + sec_lum) * 0.5 - 0.54) / 0.28))

    canvas = Image.new("RGBA", (WORK, WORK), dark_base + (255,))
    canvas = alpha_blend(canvas, radial_glow(pri, 0.5, 0.5, 0.02, 0.52, peak=0.46 - 0.12 * bright_t, power=1.95), 1.0)

    bg_im = load_rgba(resolve_tex_path(bg_spec), WORK)
    if bg_scale != 1.0:
        ns = int(WORK * bg_scale)
        bg_im = bg_im.resize((ns, ns), Image.Resampling.LANCZOS)
        off = (ns - WORK) // 2
        bg_im = bg_im.crop((off, off, off + WORK, off + WORK))
    bg_g = duotone_grade(
        bg_im,
        pri,
        pri,
        shadow_rgb=dark_base,
        contrast=1.34 + 0.14 * bright_t,
        glow=0.86 - 0.14 * bright_t,
        hot_core=0.10,
        gamma=1.30 + 0.28 * bright_t,
    )
    canvas = screen_blend(canvas, bg_g, opacity=0.60 - 0.16 * bright_t)

    sig_p = os.path.join(VFX_DIR, SIGIL_FILE_MAP[spec["sigil_const"]])
    if os.path.exists(sig_p):
        sig = load_rgba(sig_p, WORK).rotate(fg_rot * -0.45, resample=Image.Resampling.BICUBIC)
        sig_g = duotone_grade(
            sig,
            pri,
            sec,
            shadow_rgb=dark_base,
            contrast=1.30 + 0.12 * bright_t,
            glow=0.84 - 0.12 * bright_t,
            hot_core=0.10,
            gamma=1.28 + 0.26 * bright_t,
        )
        canvas = screen_blend(canvas, sig_g, opacity=(0.28 if is_ult else 0.18) * (1.0 - 0.28 * bright_t))

    fg_im = load_rgba(resolve_tex_path(fg_spec), WORK)
    if fg_rot != 0:
        fg_im = fg_im.rotate(fg_rot, resample=Image.Resampling.BICUBIC)
    fg_g = duotone_grade(
        fg_im,
        sec,
        (255, 214, 120) if is_ult else pri,
        shadow_rgb=(10, 6, 16),
        contrast=1.42 + 0.14 * bright_t,
        glow=1.00 - 0.10 * bright_t,
        hot_core=0.22 - 0.06 * bright_t,
        gamma=1.22 + 0.26 * bright_t,
    )
    fg_g = ImageEnhance.Sharpness(fg_g).enhance(1.36)
    canvas = screen_blend(canvas, fg_g, opacity=0.76 - 0.10 * bright_t)

    mech_ov = draw_delivery_overlay(delivery, pri, sec, f"{sk_id}:{variant}", is_ult)
    canvas = alpha_blend(canvas, mech_ov, opacity=0.48 if not is_ult else 0.52)

    rng = random.Random(hashlib.sha256(sk_id.encode()).digest())
    motes = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))
    mdr = ImageDraw.Draw(motes)
    for _ in range(30 if is_ult else 18):
        px = rng.uniform(44, WORK - 44)
        py = rng.uniform(44, WORK - 44)
        r = rng.uniform(1.6, 4.6)
        col = (255, 232, 168) if (is_ult and rng.random() > 0.5) else (sec if rng.random() > 0.45 else pri)
        mdr.ellipse([px - r, py - r, px + r, py + r], fill=col + (rng.randint(150, 240),))
    canvas = add_blend(canvas, motes.filter(ImageFilter.GaussianBlur(0.8)), 0.60)

    c_arr = np.asarray(canvas, dtype=np.float32) / 255.0
    rgb = c_arr[:, :, :3]
    # Rich jewel-tone midtone depth curve for bright/pastel palettes
    if bright_t > 0.01:
        rgb = np.power(np.clip(rgb, 0.0, 1.0), 1.0 + 0.34 * bright_t)
    lum_f = (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2])[:, :, None]
    sat_gain = 1.22 + 0.30 * bright_t
    rgb = lum_f + (rgb - lum_f) * sat_gain
    rgb = rgb / (1.0 + np.maximum(rgb - 0.68, 0.0) * 0.78)
    yy, xx = np.mgrid[0:WORK, 0:WORK].astype(np.float32)
    d = np.sqrt(((xx - WORK * 0.5) / WORK) ** 2 + ((yy - WORK * 0.5) / WORK) ** 2)
    vig = np.clip((d - 0.27) / 0.26, 0.0, 1.0) * (0.56 + 0.10 * bright_t)
    rgb *= (1.0 - vig[:, :, None])
    c_arr[:, :, :3] = np.clip(rgb, 0.0, 1.0)
    canvas = Image.fromarray((c_arr * 255.0 + 0.5).astype(np.uint8), mode="RGBA")

    framed = apply_skill_frame(canvas, pri, sec, is_ult=is_ult)
    out = framed.resize((ICON_OUT, ICON_OUT), Image.Resampling.LANCZOS)

    out_p = os.path.join(SKILLS_DIR, f"icon_{sk_id}.png")
    out.save(out_p, optimize=True)
    write_sprite_meta(out_p + ".meta", deterministic_guid(f"icon:{sk_id}", used_guids), ICON_OUT)
    return out_p


# ---------------------------------------------------------------------------
# 4. Multi-Sigil QA Contact Sheets (F5+F6 and F7+F8+F9)
# ---------------------------------------------------------------------------
def build_qa_sheet(species_ids, catalog, sigil_items, title, out_path):
    tw, th = 190, 190
    pad_l, pad_t = 290, 88
    sigil_panel_w = 500
    rows = len(species_ids)
    sig_count = len(sigil_items)
    # Each sigil block shows dark-floor + checkerboard side by side!
    sig_box_s = 220
    sig_block_h = sig_box_s + 54
    min_h_sigils = pad_t + 30 + sig_count * (sig_block_h + 18) + 40
    W = pad_l + 4 * tw + sigil_panel_w
    H = max(pad_t + rows * th + 20, min_h_sigils)

    sheet = Image.new("RGB", (W, H), (14, 17, 26))
    dr = ImageDraw.Draw(sheet)
    try:
        ft = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        fh = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
        fl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 12)
        fs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    except OSError:
        ft = fh = fl = fs = ImageFont.load_default()

    dr.text((20, 14), title, fill=(170, 232, 255), font=ft)
    headers = ["Portrait (256)", "Skill 1", "Skill 2", "Skill 3 (ULT)"]
    for ci, htxt in enumerate(headers):
        dr.text((pad_l + ci * tw + tw // 2, 62), htxt, fill=(140, 220, 255), font=fh, anchor="mm")
    dr.text((pad_l + 4 * tw + sigil_panel_w // 2, 62), "Biome VFX Sigils (Dark | Alpha Check)", fill=(255, 212, 130), font=fh, anchor="mm")

    for ri, sid in enumerate(species_ids):
        sp = catalog[sid]
        y0 = pad_t + ri * th
        pri = hex_to_rgb(sp["pri_hex"])
        sec = hex_to_rgb(sp["sec_hex"])
        dr.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 24, 36))
        dr.text((10, y0 + 20), sid, fill=pri, font=fl)
        dr.text((10, y0 + 40), f"{sp['map']} | {sp['tier']}", fill=sec, font=fs)
        dr.text((10, y0 + 58), f"{sp['sigil_const']}  {sp['pri_hex']}/{sp['sec_hex']}", fill=(190, 200, 220), font=fs)
        for s_idx, sk in enumerate(sp["skills"]):
            dr.text((10, y0 + 88 + s_idx * 30), f"s{sk['slot']}: {sk['delivery']} ({sk['status']})", fill=(175, 195, 220), font=fs)
            short_nm = sk["name_en"][:32]
            dr.text((18, y0 + 102 + s_idx * 30), short_nm, fill=(130, 148, 174), font=fs)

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

    # Right showcase column: each sigil shown on BOTH dark floor and checkerboard
    sx0 = pad_l + 4 * tw + 20
    chk = Image.new("RGBA", (sig_box_s, sig_box_s), (68, 76, 94, 255))
    cdr = ImageDraw.Draw(chk)
    step = 16
    for yy in range(0, sig_box_s, step):
        for xx in range(0, sig_box_s, step):
            if ((xx // step) + (yy // step)) % 2 == 0:
                cdr.rectangle([xx, yy, xx + step, yy + step], fill=(122, 132, 152, 255))
    dark_bg = Image.new("RGBA", (sig_box_s, sig_box_s), (14, 16, 26, 255))

    sy = pad_t + 16
    for label, spath in sigil_items:
        sig_im = Image.open(spath).convert("RGBA").resize((sig_box_s, sig_box_s), Image.Resampling.LANCZOS)
        dr.text((sx0, sy), f"{label} (512x512 RGBA)", fill=(255, 224, 150), font=fl)
        by = sy + 22
        sheet.paste(Image.alpha_composite(dark_bg, sig_im).convert("RGB"), (sx0, by))
        dr.rectangle([sx0, by, sx0 + sig_box_s, by + sig_box_s], outline=(80, 102, 136))
        sheet.paste(Image.alpha_composite(chk, sig_im).convert("RGB"), (sx0 + sig_box_s + 18, by))
        dr.rectangle([sx0 + sig_box_s + 18, by, sx0 + 2 * sig_box_s + 18, by + sig_box_s], outline=(80, 102, 136))
        sy = by + sig_box_s + 26

    # Species palette swatch summary below sigils
    if sy + 40 < H:
        dr.text((sx0, sy), "Species Palette Check:", fill=(215, 228, 248), font=fl)
        for i, sid in enumerate(species_ids):
            sp = catalog[sid]
            py = sy + 24 + i * 23
            if py + 18 > H:
                break
            dr.rectangle([sx0, py, sx0 + 20, py + 15], fill=hex_to_rgb(sp["pri_hex"]), outline=(230, 230, 240))
            dr.rectangle([sx0 + 24, py, sx0 + 44, py + 15], fill=hex_to_rgb(sp["sec_hex"]), outline=(230, 230, 240))
            dr.text((sx0 + 54, py + 1), f"{sid} ({sp['tier']})", fill=(190, 204, 224), font=fs)

    sheet.save(out_path)
    print(f"[QA] Saved {out_path} ({W}x{H})")


def main():
    os.makedirs(PORTRAITS_DIR, exist_ok=True)
    os.makedirs(SKILLS_DIR, exist_ok=True)
    os.makedirs(VFX_DIR, exist_ok=True)

    # Pre-validate recipe coverage and uniqueness
    assert len(SKILL_RECIPES) == 75, f"Expected 75 recipes, got {len(SKILL_RECIPES)}"
    pairs = set()
    for sk_id, (bg_s, fg_s, *_) in SKILL_RECIPES.items():
        assert (bg_s, fg_s) not in pairs, f"Duplicate (bg, fg) pair in recipe {sk_id}: {(bg_s, fg_s)}"
        pairs.add((bg_s, fg_s))
        for spec in (bg_s, fg_s):
            p = resolve_tex_path(spec)
            if not spec.startswith("G:vfx_pm_sigil_mirage") and not spec.startswith("G:vfx_pm_sigil_jungle") and not spec.startswith("G:vfx_pm_sigil_rift") and not spec.startswith("G:vfx_pm_sigil_eclipse") and not spec.startswith("G:vfx_pm_sigil_storm"):
                assert os.path.exists(p), f"Missing VFX texture {p} referenced by {sk_id}"

    catalog = parse_catalog_wave3()
    print(f"[CATALOG] Parsed {len(catalog)} Wave-3 species ({sum(len(v['skills']) for v in catalog.values())} skills).")

    target_metas = [
        os.path.join(VFX_DIR, f"vfx_pm_sigil_{k}.png.meta")
        for k in ("mirage", "jungle", "rift", "eclipse", "storm")
    ]
    for sid in WAVE3_ALL_IDS:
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
    skill_hashes = set()
    for sid in WAVE3_ALL_IDS:
        sp = catalog[sid]
        pp = build_portrait(sp, used_guids)
        portrait_paths.append(pp)
        for sk in sp["skills"]:
            kp = build_skill_icon(sp, sk, used_guids)
            skill_paths.append(kp)
            h = hashlib.sha256(open(kp, "rb").read()).hexdigest()
            assert h not in skill_hashes, f"Duplicate skill icon bytes detected on {kp}"
            skill_hashes.add(h)
        print(f"  [DONE] {sid} ({sp['map']}, {sp['tier']}, {sp['sigil_const']}) -> 1 portrait + 3 icons")

    # 4. Two QA contact sheets
    build_qa_sheet(
        F56_IDS,
        catalog,
        [
            ("vfx_pm_sigil_mirage", sigils["mirage"]),
            ("vfx_pm_sigil_jungle", sigils["jungle"]),
        ],
        "Wave-3 F5+F6 UI Art QA (Miragem de Vidro + Selva de Vyr: 10 Species, 30 Skills, 2 Sigils)",
        QA_F56,
    )
    build_qa_sheet(
        F789_IDS,
        catalog,
        [
            ("vfx_pm_sigil_rift", sigils["rift"]),
            ("vfx_pm_sigil_eclipse", sigils["eclipse"]),
            ("vfx_pm_sigil_storm", sigils["storm"]),
        ],
        "Wave-3 F7+F8+F9 UI Art QA (Fenda, Eclipse, Nevoa: 15 Species, 45 Skills, 3 Sigils)",
        QA_F789,
    )

    # 5. Strict post-build audit
    all_pngs = list(sigils.values()) + portrait_paths + skill_paths
    assert len(all_pngs) == 105, f"Expected 105 PNGs, got {len(all_pngs)}"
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
    print(f"[AUDIT] PNGs=105 (5 sigils 512, 25 portraits 256, 75 icons 256) | ALL RGBA transparent corners OK")
    print(f"[AUDIT] Unique skill icon PNG hashes: {len(skill_hashes)}/75")
    print(f"[AUDIT] Global .meta GUIDs: total={len(seen)} unique={len(seen)} dups={len(dups)} invalid={invalid}")


if __name__ == "__main__":
    main()
