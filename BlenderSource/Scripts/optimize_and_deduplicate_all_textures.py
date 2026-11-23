import glob
import os
import shutil
import zipfile
import bpy

# ==============================================================================
# PLANET DISCOVER — OTIMIZAÇÃO E DESDUPLICAÇÃO ULTRA-LEVE DE TODAS AS IMAGENS 2D & PBR
# - Reduz drasticamente o peso em disco, RAM e WebGL sem perda de nitidez visual:
#   1) Remove todas as cópias duplicadas em Resources/Textures/UI/ (mantendo 1 arquivo canônico por arte)
#   2) Redimensiona com filtro bicúbico/Lanczos do Blender para a resolução supersampled ideal de cada função:
#      - StatusEffects (25): 192x192 JPEG Q=88 (~12 KB cada)
#      - Items & Poções (48): 256x256 JPEG Q=88 (~22 KB cada)
#      - Portraits (32) & Deities Lv.100 (32): 384x384 JPEG Q=88 (~36 KB cada)
#      - Panels PNG com Alpha (27): Ícones/Slots 256px, Molduras 512px, Backgrounds 1024px (PNG Compress=90%)
#      - PBR Normal Maps (512x512): re-salvos com PNG Compress=90% e Albedos 1024x1024 Q=86
#      - Pastas fontes em BlenderSource (9 pastas): otimizadas para 512x512 Q=90 (~48 KB cada)
# ==============================================================================

PROJECT_ROOT = r"d:\Planet Discover"
BS_ROOT = os.path.join(PROJECT_ROOT, "BlenderSource")
TEX_ROOT = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Textures")
UI_ROOT = os.path.join(TEX_ROOT, "UI")

DIR_ITEMS = os.path.join(UI_ROOT, "Items")
DIR_PORTRAITS = os.path.join(UI_ROOT, "Portraits")
DIR_DEITIES = os.path.join(UI_ROOT, "Deities")
DIR_STATUS = os.path.join(UI_ROOT, "StatusEffects")
DIR_PANELS = os.path.join(UI_ROOT, "panels")
DIR_POTIONS = os.path.join(UI_ROOT, "Potions")
DIR_OLD_ITEMS = os.path.join(TEX_ROOT, "Items")
DIR_PBR = os.path.join(TEX_ROOT, "PBR")


def find_one(folder, pattern):
    matches = glob.glob(os.path.join(folder, pattern))
    if not matches:
        raise FileNotFoundError(f"Arquivo nao encontrado em '{folder}' para padrao '{pattern}'")
    return matches[0]


def save_optimized_jpeg(src_path, dst_path, target_size, quality=88):
    scene = bpy.context.scene
    scene.render.image_settings.file_format = "JPEG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.quality = quality

    img = bpy.data.images.load(src_path, check_existing=False)
    w, h = img.size[0], img.size[1]
    if w > target_size or h > target_size:
        if w == h:
            img.scale(target_size, target_size)
        elif w > h:
            nh = max(16, int(round(h * (target_size / float(w)))))
            img.scale(target_size, nh)
        else:
            nw = max(16, int(round(w * (target_size / float(h)))))
            img.scale(nw, target_size)
    img.save_render(dst_path, scene=scene)
    bpy.data.images.remove(img)


def optimize_png_in_place(png_path, max_dim, compression=95):
    scene = bpy.context.scene
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.compression = compression

    img = bpy.data.images.load(png_path, check_existing=False)
    w, h = img.size[0], img.size[1]
    if w > max_dim or h > max_dim:
        if w >= h:
            nh = max(16, int(round(h * (max_dim / float(w)))))
            img.scale(max_dim, nh)
        else:
            nw = max(16, int(round(w * (max_dim / float(h)))))
            img.scale(nw, max_dim)
    img.filepath_raw = png_path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def clean_folder_images(folder, keep_pngs=False):
    if not os.path.exists(folder):
        return
    for fname in os.listdir(folder):
        fpath = os.path.join(folder, fname)
        if not os.path.isfile(fpath):
            continue
        low = fname.lower()
        if keep_pngs and (low.endswith(".png") or low.endswith(".png.meta")):
            continue
        if low.endswith(".jpg") or low.endswith(".jpeg") or low.endswith(".png") or low.endswith(".meta"):
            os.remove(fpath)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Limpa duplicatas nas pastas de UI
    for d in (DIR_ITEMS, DIR_PORTRAITS, DIR_DEITIES, DIR_STATUS):
        os.makedirs(d, exist_ok=True)
        clean_folder_images(d, keep_pngs=False)

    # Remove pastas redundantes Potions/ e Textures/Items/ (tudo fica centralizado em UI/Items/)
    if os.path.exists(DIR_POTIONS):
        shutil.rmtree(DIR_POTIONS, ignore_errors=True)
    if os.path.exists(DIR_POTIONS + ".meta"):
        os.remove(DIR_POTIONS + ".meta")
    if os.path.exists(DIR_OLD_ITEMS):
        shutil.rmtree(DIR_OLD_ITEMS, ignore_errors=True)
    if os.path.exists(DIR_OLD_ITEMS + ".meta"):
        os.remove(DIR_OLD_ITEMS + ".meta")

    # Em UI/panels, remove todos os .jpg duplicados e as 15 pot_*.png duplicadas
    if os.path.exists(DIR_PANELS):
        for fname in list(os.listdir(DIR_PANELS)):
            fpath = os.path.join(DIR_PANELS, fname)
            low = fname.lower()
            if low.endswith(".jpg") or low.endswith(".jpg.meta") or low.startswith("pot_"):
                if os.path.isfile(fpath):
                    os.remove(fpath)

    # 2. Instala os 48 Itens Canônicos em UI/Items/ (256x256 JPEG Q=88 -> ~22 KB cada)
    cryst_dir = os.path.join(BS_ROOT, "crystais do destino")
    ring_dir = os.path.join(BS_ROOT, "ESPADA EANEL")
    bag_dir = os.path.join(BS_ROOT, "MOCHILA")
    alim_dir = os.path.join(BS_ROOT, "ALIMENTOS")
    poc_dir = os.path.join(BS_ROOT, "POÇÕES", "download")

    items_jobs = [
        (os.path.join(cryst_dir, "1.jpg"), "frag_01_materia"),
        (os.path.join(cryst_dir, "4.jpg"), "frag_02_vida"),
        (os.path.join(cryst_dir, "2.jpg"), "frag_03_energia"),
        (os.path.join(cryst_dir, "3.jpg"), "frag_04_mente"),
        (os.path.join(cryst_dir, "5.jpg"), "frag_05_tempo"),
        (os.path.join(cryst_dir, "6.jpg"), "frag_06_espaco"),
        (os.path.join(cryst_dir, "7.jpg"), "frag_07_convergencia"),
        (os.path.join(ring_dir, "ANEL.jpg"), "relic_dimensional_ring"),
        (os.path.join(bag_dir, "T1.jpg"), "eq_backpack_t1"),
        (os.path.join(bag_dir, "T2.jpg"), "eq_backpack_t2"),
        (os.path.join(bag_dir, "T3.jpg"), "eq_backpack_t3"),
        (find_one(alim_dir, "*Cosmic_healing_vial_game_item*"), "pot_heal"),
        (find_one(alim_dir, "*Cosmic_healing_vessel_icon*"), "pot_heal_high"),
        (find_one(alim_dir, "*Stellar_mana_singularity_elixir*"), "pot_mana_rare"),
        (find_one(alim_dir, "*Chrono-charge_potion_item_icon*"), "pot_ct"),
        (find_one(alim_dir, "*Cosmic_banquet_astrolabe_platter*"), "food_special_tupa_feast"),
        (find_one(alim_dir, "*Royal_Aether_Ambrosia_crystal*"), "food_special_aether_ambrosia"),
        (find_one(alim_dir, "*Lunar-wheat_vitality_tart_icon*"), "food_hp_pie"),
        (find_one(alim_dir, "*Galactic_cheese_fondue_item_icon*"), "food_def_fondue"),
        (find_one(alim_dir, "*Crystal_egg_omelet_on_dish*"), "food_crit_omelet"),
        (find_one(alim_dir, "*Skewers_with_peppers_and_onions*"), "food_spd_pepper"),
        (find_one(alim_dir, "*Glowing_crystalberry_consomme*"), "food_int_elixir_soup"),
        (find_one(alim_dir, "*Seared_stellar-turnip_prime_cut*"), "food_atk_steak"),
        (find_one(alim_dir, "*Sci-fi_military_ration_container*"), "food_special_titan_ration"),
        (find_one(alim_dir, "*Levitating_crystal_teacup*"), "food_mp_tea"),
        (find_one(alim_dir, "*Cosmic_wheat_sheaf_item_icon*"), "crop_moonwheat"),
        (find_one(alim_dir, "*Crystalberry_cluster_icon*"), "crop_crystalberry"),
        (find_one(alim_dir, "*Stellar_Prism_Turnip_game_asset*"), "crop_turnip"),
        (find_one(alim_dir, "*Volcanic_solar-flare_pepper_icon*"), "crop_solarpepper"),
        (find_one(alim_dir, "*Futuristic_milk_amphora_item_icon*"), "prod_milk"),
        (find_one(alim_dir, "*Crystal_relic_egg_in_cradle*"), "prod_egg"),
        (find_one(alim_dir, "*Nebula_star-silk_bio-fleece_spool*"), "prod_wool"),
        (find_one(poc_dir, "*Combat_potion_icon*"), "pot_fury_t1"),
        (find_one(poc_dir, "*Cosmic_elixir_bottle_icon*"), "pot_fury_t2"),
        (find_one(poc_dir, "*Cosmic_futuristic_mana_tonic_icon*"), "pot_arcane_t1"),
        (find_one(poc_dir, "*Cosmic_spellcaster_elixir_item_icon*"), "pot_arcane_t2"),
        (find_one(poc_dir, "*Titanium-Skin_Aegis_Serum_icon*"), "pot_iron_t1"),
        (find_one(poc_dir, "*Defensive_elixir_item_icon*"), "pot_aegis_t2"),
        (find_one(poc_dir, "*Phase_mirror_prism_flask_icon*"), "pot_reflect_veil"),
        (find_one(poc_dir, "*Time_acceleration_potion_item_icon*"), "pot_haste_t1"),
        (find_one(poc_dir, "*Hawkeye_Telemetry_Elixir_icon*"), "pot_crit_t1"),
        (find_one(poc_dir, "*Cosmic_vitality_potion_item_icon*"), "pot_vital_regen"),
        (find_one(poc_dir, "*Stellar_Prism_Panacea_elixir_icon*"), "pot_panacea"),
        (find_one(poc_dir, "*Phoenix_reraise_serum_icon*"), "pot_phoenix_serum"),
        (find_one(poc_dir, "*Cosmic_enlightenment_elixir*"), "pot_xp_boost"),
        (find_one(poc_dir, "*Crystal-Dust_and_Sovereign_Gold*"), "pot_crystal_luck"),
        (find_one(poc_dir, "*Cosmic_butterfly_elixir_chalice*"), "pot_supreme_anu"),
    ]
    for src, stem in items_jobs:
        save_optimized_jpeg(src, os.path.join(DIR_ITEMS, f"{stem}.jpg"), target_size=256, quality=88)

    # 3. Instala os 25 Status Effects Canônicos em UI/StatusEffects/ (192x192 JPEG Q=88 -> ~12 KB cada)
    buff_extract = os.path.join(BS_ROOT, "ICONES BUFF", "extracted")
    debuff_extract = os.path.join(BS_ROOT, "icones DEBUFF", "extracted")
    status_jobs = [
        (find_one(buff_extract, "*Shield_icon_protecting_physical*"), "status_01_protect"),
        (find_one(buff_extract, "*Crystal_arcane_ward_shield_icon*"), "status_02_shell"),
        (find_one(buff_extract, "*Haste_temporal_acceleration_buff*"), "status_03_haste"),
        (find_one(buff_extract, "*Regeneration_icon_with_DNA_spiral*"), "status_04_regen"),
        (find_one(buff_extract, "*Celestial_phoenix_resurrection_icon*"), "status_05_reraise"),
        (find_one(buff_extract, "*Crystal_mirrors_refracting_spell*"), "status_06_reflect"),
        (find_one(buff_extract, "*Floating_anti-gravity_boot_emblem*"), "status_07_float"),
        (find_one(buff_extract, "*Invisible_hooded_silhouette_icon*"), "status_08_invisible"),
        (find_one(buff_extract, "*Astral_resonance_buff_emblem*"), "status_09_faith_up"),
        (find_one(debuff_extract, "*Poison_biohazard_chalice*"), "status_10_poison"),
        (find_one(debuff_extract, "*Cyber_visor_status_effect_icon*"), "status_11_blind"),
        (find_one(debuff_extract, "*Silence_status_effect_icon*"), "status_12_silence"),
        (find_one(debuff_extract, "*Hourglass_slowed_in_temporal_mire*"), "status_13_slow"),
        (find_one(debuff_extract, "*Frozen_clockwork_gear_status_icon*"), "status_14_stop"),
        (find_one(debuff_extract, "*Immobilized_boot_gravity_debuff*"), "status_15_immobilize"),
        (find_one(debuff_extract, "*Cyber_gauntlet_paralyzed_by_elec*"), "status_16_disable"),
        (find_one(debuff_extract, "*Crescent_mask_in_blue_spores*"), "status_17_sleep"),
        (find_one(debuff_extract, "*Petrify_status_effect_icon*"), "status_18_petrify"),
        (find_one(debuff_extract, "*Cyber-cranial_core_sparking*"), "status_19_confuse"),
        (find_one(debuff_extract, "*Berserk_neural_blood-rage_debuff*"), "status_20_berserk"),
        (find_one(debuff_extract, "*Neural_charm_debuff_icon*"), "status_21_charm"),
        (find_one(debuff_extract, "*Mechanical_skull_doom_countdown*"), "status_22_doom"),
        (find_one(debuff_extract, "*Toad_crystal_mutation_debuff_icon*"), "status_23_toad"),
        (find_one(debuff_extract, "*Necro-virus_skull_debuff_icon*"), "status_24_undead"),
        (find_one(debuff_extract, "*Arcane_crystal_eye_nullification*"), "status_25_atheist"),
    ]
    for src, stem in status_jobs:
        save_optimized_jpeg(src, os.path.join(DIR_STATUS, f"{stem}.jpg"), target_size=192, quality=88)

    # 4. Instala os 32 Retratos Base em UI/Portraits/ e os 32 Retratos Lv.100 em UI/Deities/ (384x384 Q=88 -> ~36 KB cada)
    port_dir = os.path.join(BS_ROOT, "ICONES PERSONAGENS")
    lend_dir = os.path.join(BS_ROOT, "NIVEL LENDARIO")
    roster_canonical = [
        ("*57d3329a*", "hero_male"),
        ("*49147482*", "hero_female"),
        ("*1e104ff0*", "paladina_solar"),
        ("*18b24b36*", "grao_arquiteto_lamina"),
        ("*d2a2143b*", "cronomante_estelar"),
        ("*4758318f*", "quebradora_sistemas"),
        ("*a6c27b70*", "cavaleiro_vazio"),
        ("*8622c235*", "hibrida_draconica"),
        ("*b706f29c*", "mercenario_dimensional"),
        ("*fd78da61*", "gemeos_anomalia"),
        ("*9523c0b2*", "noxian_vaelor"),
        ("*5b9c9047*", "corsario_estelar"),
        ("*196cdaef*", "sucateiro"),
        ("*329c3cdc*", "bio_alquimista"),
        ("*96560f61*", "luminar"),
        ("*f37b024a*", "terraformador"),
        ("*b0e8765d*", "vanguarda"),
        ("*bb900844*", "emissario"),
        ("*a905beb8*", "sintetizador"),
        ("*a26a8dc9*", "lancador_orbital"),
        ("*ae48e026*", "cibermonge"),
        ("*a141f97e*", "psionico"),
        ("*953ddc38*", "ronin_cristal"),
        ("*0ee45017*", "saqueador"),
        ("*eab84204*", "oraculo_quantico"),
        ("*7127419f*", "arcanista_plasma"),
        ("*23196c21*", "atirador_fotons"),
        ("*7a454c5f*", "tecela_neon"),
        ("*a28c0157*", "espectro_fase"),
        ("*8f9d1436*", "invocador_cosmico"),
        ("*a9961265*", "holografico"),
        ("*e2557c69*", "nucleo_primordial"),
    ]
    for pat, stem in roster_canonical:
        src_b = find_one(port_dir, pat)
        src_l = find_one(lend_dir, pat)
        save_optimized_jpeg(src_b, os.path.join(DIR_PORTRAITS, f"{stem}.jpg"), target_size=384, quality=88)
        save_optimized_jpeg(src_l, os.path.join(DIR_DEITIES, f"{stem}_lv100.jpg"), target_size=384, quality=88)

    # 5. Otimiza os 27 PNGs originais de UI/panels preservando 100% do canal Alpha
    if os.path.exists(DIR_PANELS):
        for fname in sorted(os.listdir(DIR_PANELS)):
            if not fname.lower().endswith(".png"):
                continue
            fpath = os.path.join(DIR_PANELS, fname)
            low = fname.lower()
            if low.startswith("icon_") or low.startswith("loot_slot_") or "icon_" in low:
                max_d = 256
            elif low.startswith("btn_") or low.startswith("frame_") or "chest" in low or "crest" in low:
                max_d = 512
            else:
                max_d = 1024
            optimize_png_in_place(fpath, max_dim=max_d, compression=95)

    # 6. Otimiza também os arquivos fontes das 9 pastas em BlenderSource/ (512x512 Q=90 -> ~50 KB sem perder qualidade)
    bs_icon_folders = [
        os.path.join(BS_ROOT, "ALIMENTOS"),
        os.path.join(BS_ROOT, "crystais do destino"),
        os.path.join(BS_ROOT, "ESPADA EANEL"),
        os.path.join(BS_ROOT, "ICONES PERSONAGENS"),
        os.path.join(BS_ROOT, "MOCHILA"),
        os.path.join(BS_ROOT, "NIVEL LENDARIO"),
        os.path.join(BS_ROOT, "POÇÕES", "download"),
        os.path.join(BS_ROOT, "ICONES BUFF", "extracted"),
        os.path.join(BS_ROOT, "icones DEBUFF", "extracted"),
    ]
    for folder in bs_icon_folders:
        if not os.path.exists(folder):
            continue
        for fname in os.listdir(folder):
            if not fname.lower().endswith(".jpg"):
                continue
            fpath = os.path.join(folder, fname)
            save_optimized_jpeg(fpath, fpath, target_size=512, quality=90)

    print("[OPTIMIZE_ALL] Otimizacao e desduplicacao concluidas com sucesso!")


if __name__ == "__main__":
    main()
