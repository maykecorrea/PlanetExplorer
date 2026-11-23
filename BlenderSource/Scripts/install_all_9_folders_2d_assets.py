import glob
import os
import shutil
import zipfile

# ==============================================================================
# PLANET DISCOVER — INSTALADOR MESTRE 1 POR 1 DAS 9 PASTAS DE ASSETS 2D (GRUPOS A, B, C, D, E)
# Verifica 1 por 1 cada arquivo criado pelo usuário em D:\Planet Discover\BlenderSource\
# e instala nos diretórios oficiais da Unity (Assets/Resources/Textures/UI/...)
# ==============================================================================

PROJECT_ROOT = r"d:\Planet Discover"
BS_ROOT = os.path.join(PROJECT_ROOT, "BlenderSource")
UI_ROOT = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Textures", "UI")

DIR_ITEMS = os.path.join(UI_ROOT, "Items")
DIR_PORTRAITS = os.path.join(UI_ROOT, "Portraits")
DIR_DEITIES = os.path.join(UI_ROOT, "Deities")
DIR_STATUS = os.path.join(UI_ROOT, "StatusEffects")
DIR_PANELS = os.path.join(UI_ROOT, "Panels")
DIR_POTIONS = os.path.join(UI_ROOT, "Potions")

for d in (DIR_ITEMS, DIR_PORTRAITS, DIR_DEITIES, DIR_STATUS, DIR_PANELS, DIR_POTIONS):
    os.makedirs(d, exist_ok=True)


def find_one(folder, pattern):
    matches = glob.glob(os.path.join(folder, pattern))
    if not matches:
        raise FileNotFoundError(f"Arquivo nao encontrado em '{folder}' para padrao '{pattern}'")
    return matches[0]


def copy_to_targets(src_path, target_dirs, out_stems):
    ext = os.path.splitext(src_path)[1].lower() or ".jpg"
    count = 0
    for tdir in target_dirs:
        for stem in out_stems:
            dst = os.path.join(tdir, f"{stem}{ext}")
            shutil.copy2(src_path, dst)
            count += 1
    return count


def install_group_a():
    """1. crystais do destino (7) + ESPADA EANEL (1) + MOCHILA (3)"""
    cryst_dir = os.path.join(BS_ROOT, "crystais do destino")
    ring_dir = os.path.join(BS_ROOT, "ESPADA EANEL")
    bag_dir = os.path.join(BS_ROOT, "MOCHILA")

    # Mapeamento visual verificado 1 por 1:
    # 1.jpg = Matéria (Obsidiana + Ouro/Raios)
    # 4.jpg = Vida/Luz Solar (Losango Solar em Astrolábio)
    # 2.jpg = Energia/Cinético (Giroscópio Octogonal gravado III / VII com núcleo rubi-âmbar)
    # 3.jpg = Mente/Memória (Diapasão bifurcado com 4 cordas de harpa)
    # 5.jpg = Tempo/Futuro (Obelisco ametista com 3º Olho e mapa estelar)
    # 6.jpg = Espaço/Adaptação (Bio-cristal esmeralda com Árvore da Vida dourada)
    # 7.jpg = Convergência/Penumbra (Crescentes gêmeos Luz Solar & Vazio Violeta)
    cryst_map = [
        ("1.jpg", ["frag_01_materia", "crystal_fragment_01_matter"]),
        ("4.jpg", ["frag_02_vida", "crystal_fragment_02_life"]),
        ("2.jpg", ["frag_03_energia", "crystal_fragment_03_energy"]),
        ("3.jpg", ["frag_04_mente", "crystal_fragment_04_mind"]),
        ("5.jpg", ["frag_05_tempo", "crystal_fragment_05_time"]),
        ("6.jpg", ["frag_06_espaco", "crystal_fragment_06_space"]),
        ("7.jpg", ["frag_07_convergencia", "crystal_fragment_07_convergence"]),
    ]
    total = 0
    for fname, stems in cryst_map:
        src = os.path.join(cryst_dir, fname)
        total += copy_to_targets(src, [DIR_ITEMS, DIR_PANELS], stems)

    ring_src = os.path.join(ring_dir, "ANEL.jpg")
    total += copy_to_targets(ring_src, [DIR_ITEMS, DIR_PANELS], ["relic_dimensional_ring", "eq_ring_dimensional"])

    bag_map = [
        ("T1.jpg", ["backpack_tier1_explorer", "eq_backpack_t1"]),
        ("T2.jpg", ["backpack_tier2_expedition", "eq_backpack_t2"]),
        ("T3.jpg", ["backpack_tier3_dimensional", "eq_backpack_t3"]),
    ]
    for fname, stems in bag_map:
        src = os.path.join(bag_dir, fname)
        total += copy_to_targets(src, [DIR_ITEMS, DIR_PANELS], stems)

    print(f"[GRUPO A] 7 Cristais do Destino + Anel Dimensional + 3 Mochilas instalados ({total} arquivos)!")


def install_group_b_and_potions():
    """2. ALIMENTOS (21 itens do Grupo B) + POÇÕES/download (15 Poções de Buff + 7 Artes de Vitória/Loot)"""
    alim_dir = os.path.join(BS_ROOT, "ALIMENTOS")
    alim_map = [
        ("*Cosmic_healing_vial_game_item*", ["potion_heal_minor", "pot_heal"]),
        ("*Cosmic_healing_vessel_icon*", ["potion_heal_major", "pot_heal_high"]),
        ("*Stellar_mana_singularity_elixir*", ["potion_mana_tonic", "pot_mana_rare"]),
        ("*Chrono-charge_potion_item_icon*", ["potion_stamina_boost", "pot_ct"]),
        ("*Cosmic_banquet_astrolabe_platter*", ["meal_cosmic_feast", "food_special_tupa_feast"]),
        ("*Royal_Aether_Ambrosia_crystal*", ["meal_royal_ambrosia", "food_special_aether_ambrosia"]),
        ("*Lunar-wheat_vitality_tart_icon*", ["meal_wheat_bread", "food_hp_pie"]),
        ("*Galactic_cheese_fondue_item_icon*", ["meal_cheese_fondue", "food_def_fondue"]),
        ("*Crystal_egg_omelet_on_dish*", ["meal_egg_omelet", "food_crit_omelet"]),
        ("*Skewers_with_peppers_and_onions*", ["meal_pepper_skewer", "food_spd_pepper"]),
        ("*Glowing_crystalberry_consomme*", ["meal_berry_soup", "food_int_elixir_soup"]),
        ("*Seared_stellar-turnip_prime_cut*", ["meal_turnip_steak", "food_atk_steak"]),
        ("*Sci-fi_military_ration_container*", ["meal_ration_pack", "food_special_titan_ration"]),
        ("*Levitating_crystal_teacup*", ["meal_herb_tea", "food_mp_tea"]),
        ("*Cosmic_wheat_sheaf_item_icon*", ["crop_lunar_wheat", "crop_moonwheat", "seed_moonwheat"]),
        ("*Crystalberry_cluster_icon*", ["crop_crystal_berry", "crop_crystalberry", "seed_crystalberry"]),
        ("*Stellar_Prism_Turnip_game_asset*", ["crop_star_turnip", "crop_turnip", "seed_turnip"]),
        ("*Volcanic_solar-flare_pepper_icon*", ["crop_solar_pepper", "crop_solarpepper", "seed_solarpepper"]),
        ("*Futuristic_milk_amphora_item_icon*", ["prod_bio_milk", "prod_milk"]),
        ("*Crystal_relic_egg_in_cradle*", ["prod_crystal_egg", "prod_egg"]),
        ("*Nebula_star-silk_bio-fleece_spool*", ["prod_star_wool", "prod_wool"]),
    ]
    total = 0
    for pat, stems in alim_map:
        src = find_one(alim_dir, pat)
        total += copy_to_targets(src, [DIR_ITEMS, DIR_PANELS], stems)

    poc_dir = os.path.join(BS_ROOT, "POÇÕES", "download")
    poc_map = [
        ("*Combat_potion_icon*", ["pot_fury_t1"]),
        ("*Cosmic_elixir_bottle_icon*", ["pot_fury_t2"]),
        ("*Cosmic_futuristic_mana_tonic_icon*", ["pot_arcane_t1"]),
        ("*Cosmic_spellcaster_elixir_item_icon*", ["pot_arcane_t2"]),
        ("*Titanium-Skin_Aegis_Serum_icon*", ["pot_iron_t1"]),
        ("*Defensive_elixir_item_icon*", ["pot_aegis_t2"]),
        ("*Phase_mirror_prism_flask_icon*", ["pot_reflect_veil"]),
        ("*Time_acceleration_potion_item_icon*", ["pot_haste_t1"]),
        ("*Hawkeye_Telemetry_Elixir_icon*", ["pot_crit_t1"]),
        ("*Cosmic_vitality_potion_item_icon*", ["pot_vital_regen"]),
        ("*Stellar_Prism_Panacea_elixir_icon*", ["pot_panacea"]),
        ("*Phoenix_reraise_serum_icon*", ["pot_phoenix_serum"]),
        ("*Cosmic_enlightenment_elixir*", ["pot_xp_boost"]),
        ("*Crystal-Dust_and_Sovereign_Gold*", ["pot_crystal_luck", "icon_crystal_dust"]),
        ("*Cosmic_butterfly_elixir_chalice*", ["pot_supreme_anu"]),
        ("*Sci-fi_RPG_battle_victory_screen*", ["loot_screen_01_bg_crystallization_vault", "bg_battle_victory"]),
        ("*Cosmic_battle_loot_reliquary_chest*", ["loot_screen_02_chrysalis_spoils_chest"]),
        ("*Cosmic_heraldic_crest_victory*", ["loot_screen_03_victory_header_crest"]),
        ("*Futuristic_galactic_currency*", ["loot_screen_04_icon_sovereign_coins"]),
        ("*Combat_crystal_loot_icon*", ["loot_screen_05_icon_battle_crystal_drop"]),
        ("*Legendary_hero_crystal_inheritan*", ["loot_screen_06_icon_legendary_inheritance"]),
        ("*Sci-Fi_RPG_Item_Slot_UI*", ["loot_slot_tier1_common", "loot_slot_tier2_rare", "frame_card_slot"]),
    ]
    for pat, stems in poc_map:
        src = find_one(poc_dir, pat)
        total += copy_to_targets(src, [DIR_ITEMS, DIR_PANELS, DIR_POTIONS], stems)

    print(f"[GRUPO B & POÇÕES] 21 Alimentos/Colheitas/Poções Básicas + 22 Poções de Buff/Loot instalados ({total} arquivos)!")


def install_group_d_status_effects():
    """3. ICONES BUFF/download.zip (9) + icones DEBUFF/download (1).zip (16) -> 25 Status Effects"""
    buff_zip = os.path.join(BS_ROOT, "ICONES BUFF", "download.zip")
    debuff_zip = os.path.join(BS_ROOT, "icones DEBUFF", "download (1).zip")
    buff_extract = os.path.join(BS_ROOT, "ICONES BUFF", "extracted")
    debuff_extract = os.path.join(BS_ROOT, "icones DEBUFF", "extracted")
    os.makedirs(buff_extract, exist_ok=True)
    os.makedirs(debuff_extract, exist_ok=True)

    with zipfile.ZipFile(buff_zip, "r") as z:
        z.extractall(buff_extract)
    with zipfile.ZipFile(debuff_zip, "r") as z:
        z.extractall(debuff_extract)

    buff_map = [
        ("*Shield_icon_protecting_physical*", ["status_01_protect", "protect"]),
        ("*Crystal_arcane_ward_shield_icon*", ["status_02_shell", "shell"]),
        ("*Haste_temporal_acceleration_buff*", ["status_03_haste", "haste"]),
        ("*Regeneration_icon_with_DNA_spiral*", ["status_04_regen", "regen"]),
        ("*Celestial_phoenix_resurrection_icon*", ["status_05_reraise", "reraise"]),
        ("*Crystal_mirrors_refracting_spell*", ["status_06_reflect", "reflect"]),
        ("*Floating_anti-gravity_boot_emblem*", ["status_07_float", "float"]),
        ("*Invisible_hooded_silhouette_icon*", ["status_08_invisible", "invisible"]),
        ("*Astral_resonance_buff_emblem*", ["status_09_faith_up", "faith_up", "faithup"]),
    ]
    debuff_map = [
        ("*Poison_biohazard_chalice*", ["status_10_poison", "poison"]),
        ("*Cyber_visor_status_effect_icon*", ["status_11_blind", "blind"]),
        ("*Silence_status_effect_icon*", ["status_12_silence", "silence"]),
        ("*Hourglass_slowed_in_temporal_mire*", ["status_13_slow", "slow"]),
        ("*Frozen_clockwork_gear_status_icon*", ["status_14_stop", "stop"]),
        ("*Immobilized_boot_gravity_debuff*", ["status_15_immobilize", "immobilize"]),
        ("*Cyber_gauntlet_paralyzed_by_elec*", ["status_16_disable", "disable"]),
        ("*Crescent_mask_in_blue_spores*", ["status_17_sleep", "sleep"]),
        ("*Petrify_status_effect_icon*", ["status_18_petrify", "petrify"]),
        ("*Cyber-cranial_core_sparking*", ["status_19_confuse", "confuse"]),
        ("*Berserk_neural_blood-rage_debuff*", ["status_20_berserk", "berserk"]),
        ("*Neural_charm_debuff_icon*", ["status_21_charm", "charm"]),
        ("*Mechanical_skull_doom_countdown*", ["status_22_doom", "doom"]),
        ("*Toad_crystal_mutation_debuff_icon*", ["status_23_toad", "toad"]),
        ("*Necro-virus_skull_debuff_icon*", ["status_24_undead", "undead"]),
        ("*Arcane_crystal_eye_nullification*", ["status_25_atheist", "atheist"]),
    ]

    total = 0
    for pat, stems in buff_map:
        src = find_one(buff_extract, pat)
        total += copy_to_targets(src, [DIR_STATUS, DIR_PANELS], stems)
    for pat, stems in debuff_map:
        src = find_one(debuff_extract, pat)
        total += copy_to_targets(src, [DIR_STATUS, DIR_PANELS], stems)

    print(f"[GRUPO D] 9 Buffs + 16 Debuffs (25/25 Status Effects) extraídos e instalados ({total} arquivos)!")


def install_group_c_and_e_portraits_and_deities():
    """4. ICONES PERSONAGENS (32 retratos base) & NIVEL LENDARIO (32 retratos Lv.100 Dourados / Supremas Divindades)"""
    port_dir = os.path.join(BS_ROOT, "ICONES PERSONAGENS")
    lend_dir = os.path.join(BS_ROOT, "NIVEL LENDARIO")

    # (hash_pattern, base_portrait_stems, lv100_deity_stems)
    roster_map = [
        # --- PROTAGONISTAS & REI ---
        ("*57d3329a*", ["portrait_01_prince_of_anu", "portrait_03_first_elder_king_anu", "hero_male", "kael", "rei_anu"], ["portrait_01_prince_of_anu_lv100", "hero_male_lv100", "kael_lv100"]),
        ("*49147482*", ["portrait_02_princess_of_anu", "hero_female", "aelira"], ["portrait_02_princess_of_anu_lv100", "hero_female_lv100", "aelira_lv100"]),

        # --- 10 HERÓIS LENDÁRIOS & ARQUITETO MALAKOR ---
        ("*1e104ff0*", ["portrait_04_angelica_solis", "paladina_solar", "angelica_solis", "leg_paladina_solar"], ["paladina_solar_lv100", "angelica_solis_lv100"]),
        ("*18b24b36*", ["portrait_05_valerius_korr", "grao_arquiteto_lamina", "valerius_korr", "leg_valerius_korr"], ["grao_arquiteto_lamina_lv100", "valerius_korr_lv100"]),
        ("*d2a2143b*", ["portrait_06_dante_ferros", "engenheiro_balistico", "dante_ferros", "leg_dante_ferros", "cronomante_estelar", "class_10_cronomante_estelar"], ["deity_10_cronomante_estelar", "cronomante_estelar_lv100", "engenheiro_balistico_lv100"]),
        ("*4758318f*", ["portrait_07_rhea_voss", "quebradora_sistemas", "rhea_voss", "leg_rhea_voss"], ["quebradora_sistemas_lv100", "rhea_voss_lv100"]),
        ("*a6c27b70*", ["portrait_08_lucien_vey", "inquisidor_psionico", "lucien_vey", "leg_lucien_vey", "cavaleiro_vazio", "class_13_cavaleiro_vazio"], ["deity_13_cavaleiro_vazio", "cavaleiro_vazio_lv100", "inquisidor_psionico_lv100"]),
        ("*8622c235*", ["portrait_09_nyra_astria", "hibrida_draconica", "nyra_astria", "leg_nyra_astria"], ["hibrida_draconica_lv100", "nyra_astria_lv100"]),
        ("*b706f29c*", ["portrait_10_kieran_ashvale", "mercenario_dimensional", "kieran_ashvale", "leg_kieran_ashvale"], ["mercenario_dimensional_lv100", "kieran_ashvale_lv100"]),
        ("*fd78da61*", ["portrait_11_selene_vaelor", "selene_vaelor", "gemeos_anomalia", "leg_selene_vaelor"], ["selene_vaelor_lv100", "gemeos_anomalia_lv100"]),
        ("*9523c0b2*", ["portrait_12_noxian_vaelor", "noxian_vaelor", "leg_noxian_vaelor", "portrait_14_arquiteto_malakor", "arquiteto_malakor", "malakor"], ["noxian_vaelor_lv100", "arquiteto_malakor_lv100"]),
        ("*5b9c9047*", ["portrait_13_darian_locke", "corsario_estelar", "darian_locke", "leg_darian_locke"], ["corsario_estelar_lv100", "darian_locke_lv100"]),

        # --- 22 CLASSES ARCANAS (ARCANOS 0 A XXI) ---
        ("*196cdaef*", ["sucateiro", "class_00_sucateiro"], ["deity_00_sucateiro", "sucateiro_lv100"]),
        ("*329c3cdc*", ["bio_alquimista", "class_01_bio_alquimista"], ["deity_01_bio_alquimista", "bio_alquimista_lv100"]),
        ("*96560f61*", ["luminar", "class_02_luminar"], ["deity_02_luminar", "luminar_lv100"]),
        ("*f37b024a*", ["terraformador", "class_03_terraformador"], ["deity_03_terraformador", "terraformador_lv100"]),
        ("*b0e8765d*", ["vanguarda", "class_04_vanguarda"], ["deity_04_vanguarda", "vanguarda_lv100"]),
        ("*bb900844*", ["emissario", "class_05_emissario"], ["deity_05_emissario", "emissario_lv100"]),
        ("*a905beb8*", ["sintetizador", "class_06_sintetizador"], ["deity_06_sintetizador", "sintetizador_lv100"]),
        ("*a26a8dc9*", ["lancador_orbital", "class_07_lancador_orbital"], ["deity_07_lancador_orbital", "lancador_orbital_lv100"]),
        ("*ae48e026*", ["cibermonge", "class_08_cibermonge"], ["deity_08_cibermonge", "cibermonge_lv100"]),
        ("*a141f97e*", ["psionico", "class_09_psionico"], ["deity_09_psionico", "psionico_lv100"]),
        ("*953ddc38*", ["ronin_cristal", "class_11_ronin_cristal"], ["deity_11_ronin_cristal", "ronin_cristal_lv100"]),
        ("*0ee45017*", ["saqueador", "class_12_saqueador"], ["deity_12_saqueador", "saqueador_lv100"]),
        ("*eab84204*", ["oraculo_quantico", "class_14_oraculo_quantico"], ["deity_14_oraculo_quantico", "oraculo_quantico_lv100"]),
        ("*7127419f*", ["arcanista_plasma", "class_15_arcanista_plasma"], ["deity_15_arcanista_plasma", "arcanista_plasma_lv100"]),
        ("*23196c21*", ["atirador_fotons", "class_16_atirador_fotons"], ["deity_16_atirador_fotons", "atirador_fotons_lv100"]),
        ("*7a454c5f*", ["tecela_neon", "class_17_tecela_neon"], ["deity_17_tecela_neon", "tecela_neon_lv100"]),
        ("*a28c0157*", ["espectro_fase", "class_18_espectro_fase"], ["deity_18_espectro_fase", "espectro_fase_lv100"]),
        ("*8f9d1436*", ["invocador_cosmico", "class_19_invocador_cosmico"], ["deity_19_invocador_cosmico", "invocador_cosmico_lv100"]),
        ("*a9961265*", ["holografico", "class_20_holografico"], ["deity_20_holografico", "holografico_lv100"]),
        ("*e2557c69*", ["nucleo_primordial", "class_21_nucleo_primordial"], ["deity_21_nucleo_primordial", "nucleo_primordial_lv100"]),
    ]

    total_base = 0
    total_lend = 0
    for pat, base_stems, lend_stems in roster_map:
        src_base = find_one(port_dir, pat)
        src_lend = find_one(lend_dir, pat)
        total_base += copy_to_targets(src_base, [DIR_PORTRAITS, DIR_PANELS], base_stems)
        total_lend += copy_to_targets(src_lend, [DIR_DEITIES, DIR_PORTRAITS, DIR_PANELS], lend_stems)

    print(f"[GRUPOS C & E] 32 Retratos Base ({total_base} destinos) + 32 Retratos Lv.100 Dourados/Divindades ({total_lend} destinos) instalados!")


def main():
    install_group_a()
    install_group_b_and_potions()
    install_group_d_status_effects()
    install_group_c_and_e_portraits_and_deities()
    print("[ALL_9_FOLDERS_INSTALLED] 100% dos assets 2D verificados 1 por 1 e instalados na Unity!")


if __name__ == "__main__":
    main()
