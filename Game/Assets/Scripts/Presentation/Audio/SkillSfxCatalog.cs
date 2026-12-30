// GERADO a partir de /workspace/pd_sfx/SKILL_SFX_MAP.csv (184 skills, branch feat/skills-tipos d6df47c).
// Não editar à mão: rode o gerador de novo se o CSV mudar. Cada referência é "categoria/nome" de Resources/Audio/SFX.
using System.Collections.Generic;

namespace PlanetDiscover.Presentation.Audio
{
    public sealed class SkillSfxEntry
    {
        public string SkillId;
        public string Element;     // texto do CSV (Physical, Fire...)
        public string Cast;        // vazio = suporte (o som sai no impacto/gesto)
        public string FlightLoop;  // loop do projétil em voo
        public string Impact;
        public string[] Extras;    // dash_kinetic, ground_incoming, telegraph_loop, blink_*, channel_*...
        public string StatusSfx;

        public IEnumerable<string> AllRefs()
        {
            if (!string.IsNullOrEmpty(Cast)) yield return Cast;
            if (!string.IsNullOrEmpty(FlightLoop)) yield return FlightLoop;
            if (!string.IsNullOrEmpty(Impact)) yield return Impact;
            if (Extras != null) foreach (var x in Extras) yield return x;
            if (!string.IsNullOrEmpty(StatusSfx)) yield return StatusSfx;
        }

        public bool HasExtra(string reference)
        {
            if (Extras == null) return false;
            for (int i = 0; i < Extras.Length; i++) if (Extras[i] == reference) return true;
            return false;
        }
    }

    /// <summary>Tabela skill → SFX (cast, voo, impacto, extras, status) incluindo SKILL_SFX_MAP.csv e skills mais novas.</summary>
    public static class SkillSfxCatalog
    {
        public const int ExpectedCount = 268;

        private static Dictionary<string, SkillSfxEntry> _byId;

        public static IReadOnlyDictionary<string, SkillSfxEntry> All { get { Build(); return _byId; } }

        public static bool TryGet(string skillId, out SkillSfxEntry e)
        {
            Build();
            if (string.IsNullOrEmpty(skillId)) { e = null; return false; }
            return _byId.TryGetValue(skillId, out e);
        }

        private static void Add(string id, string el, string cast, string loop, string impact, string[] extras, string status) =>
            _byId[id] = new SkillSfxEntry { SkillId = id, Element = el, Cast = cast, FlightLoop = loop, Impact = impact, Extras = extras, StatusSfx = status };

        private static void Build()
        {
            if (_byId != null) return;
            _byId = new Dictionary<string, SkillSfxEntry>(ExpectedCount);
            Add("suc_rush", "Physical", "skills/cast_physical", null, "skills/impact_physical", new[] { "skills/dash_kinetic" }, null);
            Add("suc_focus", "Physical", null, null, "skills/support_buff", null, null);
            Add("suc_shrapnel", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/impact_physical", null, null);
            Add("suc_first_aid", "Light", null, null, "skills/support_heal", null, null);
            Add("suc_adapt_armor", "Physical", null, null, "skills/support_buff", null, "status/protect_apply");
            Add("suc_last_stand", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/reraise_apply");
            Add("alq_nanosoro", "Light", null, null, "skills/support_heal", null, null);
            Add("alq_acid_flask", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/poison_apply");
            Add("alq_antitoxin", "Light", "skills/cast_light", null, "skills/impact_light", null, null);
            Add("alq_eter_cell", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("alq_defib", "Lightning", null, null, "skills/support_revive", null, null);
            Add("alq_panacea_nova", "Light", "skills/cast_light", null, "skills/area_light", null, "status/regen_apply");
            Add("van_bastion_taunt", "Physical", "skills/cast_physical", null, "skills/area_physical", null, "status/protect_apply");
            Add("van_break_weapon", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("van_break_armor", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("van_kinetic_brake", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/slow_apply");
            Add("van_ether_drain", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/silence_apply");
            Add("van_titan_slam", "Earth", "skills/cast_earth", null, "skills/area_earth", null, "status/stun_apply");
            Add("ati_focused_shot", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/impact_physical", null, null);
            Add("ati_knee_shot", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/impact_physical", null, "status/immobilize_apply");
            Add("ati_recoil_vault", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/haste_apply");
            Add("ati_armor_pierce", "Light", "skills/cast_light", null, "skills/line_light", new[] { "skills/channel_beam_loop", "skills/channel_tick" }, null);
            Add("ati_headshot_aim", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/blind_apply");
            Add("ati_photon_rain", "Light", "skills/cast_light", null, "skills/area_light", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, null);
            Add("mon_spin", "Physical", "skills/cast_physical", null, "skills/area_physical", null, null);
            Add("mon_aura", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/impact_physical", null, null);
            Add("mon_chakra", "Light", null, null, "skills/support_heal", null, null);
            Add("mon_purif", "Light", "skills/cast_light", null, "skills/area_light", null, null);
            Add("mon_rep", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("mon_shock", "Earth", "skills/cast_earth", null, "skills/line_earth", null, null);
            Add("mon_rev", "Light", null, null, "skills/support_revive", null, null);
            Add("mon_doom", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/doom_apply");
            Add("saq_backstab", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("saq_steal_gold", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("saq_smoke_dash", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/invisible_apply");
            Add("saq_steal_gear", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("saq_charm", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/charm_apply");
            Add("saq_phantom_heist", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("lum_restore", "Light", null, null, "skills/support_heal", null, null);
            Add("lum_regen", "Light", "skills/cast_light", null, "skills/area_light", null, "status/regen_apply");
            Add("lum_protect", "Light", "skills/cast_light", null, "skills/area_light", null, "status/protect_apply");
            Add("lum_shell", "Light", "skills/cast_light", null, "skills/area_light", null, "status/shell_apply");
            Add("lum_purify", "Light", "skills/cast_light", null, "skills/area_light", null, null);
            Add("lum_resurrect", "Light", null, null, "skills/support_revive", null, "status/reraise_apply");
            Add("lum_holy", "Light", "skills/cast_light", null, "skills/area_light", null, null);
            Add("arc_fire", "Fire", "skills/cast_fire", null, "skills/area_fire", null, "status/burn_apply");
            Add("arc_bliz", "Ice", "skills/cast_ice", null, "skills/area_ice", null, "status/slow_apply");
            Add("arc_thun", "Lightning", "skills/cast_lightning", null, "skills/area_lightning", null, null);
            Add("arc_pois", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/poison_apply");
            Add("arc_toad", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/toad_apply");
            Add("arc_death", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/doom_apply");
            Add("arc_flare", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, null);
            Add("psi_blind", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/blind_apply");
            Add("psi_silence", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/silence_apply");
            Add("psi_drain", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, null);
            Add("psi_confuse", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/confuse_apply");
            Add("psi_atheist", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/atheist_apply");
            Add("psi_petrify", "Earth", "skills/cast_earth", null, "skills/impact_earth", null, "status/petrify_apply");
            Add("cro_haste", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/haste_apply");
            Add("cro_slow", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/slow_apply");
            Add("cro_float", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/float_apply");
            Add("cro_reflect", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/reflect_apply");
            Add("cro_gravity", "Dark", "skills/cast_dark", null, "skills/area_dark", null, null);
            Add("cro_meteor", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/stun_apply");
            Add("ter_tectonic", "Earth", "skills/cast_earth", null, "skills/area_earth", null, "status/immobilize_apply");
            Add("ter_tidal", "Water", "skills/cast_water", "skills/projectile_loop_water", "skills/area_water", null, "status/slow_apply");
            Add("ter_spore_mist", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/poison_apply");
            Add("ter_solar_wind", "Fire", "skills/cast_fire", null, "skills/line_fire", null, "status/burn_apply");
            Add("ter_cryo_bloom", "Ice", "skills/cast_ice", null, "skills/area_ice", null, "status/stop_apply");
            Add("ter_planet_pulse", "Earth", "skills/cast_earth", null, "skills/impact_earth", null, "status/stun_apply");
            Add("lan_thrust", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("lan_low_jump", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("lan_sky_pierce", "Lightning", "skills/cast_lightning", null, "skills/impact_lightning", null, null);
            Add("lan_mach_sweep", "Physical", "skills/cast_physical", null, "skills/area_physical", null, null);
            Add("lan_orbital_drop", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/stun_apply");
            Add("lan_meteor_lance", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/burn_apply");
            Add("emi_inspire", "Light", "skills/cast_light", null, "skills/area_light", null, null);
            Add("emi_intimidate", "Dark", "skills/cast_dark", null, "skills/area_dark", null, null);
            Add("emi_attune", "Cosmic", null, null, "skills/support_heal", null, "status/faith_apply");
            Add("emi_alpha_sleep", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/sleep_apply");
            Add("emi_provoke_fury", "Dark", null, null, "skills/support_heal", null, "status/berserk_apply");
            Add("emi_verdict_doom", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/doom_apply");
            Add("inv_valkyrie_cryo", "Ice", "skills/cast_ice", null, "skills/area_ice", null, "status/slow_apply");
            Add("inv_archon_volt", "Lightning", "skills/cast_lightning", null, "skills/area_lightning", null, null);
            Add("inv_titan_solar", "Fire", "skills/cast_fire", null, "skills/area_fire", null, "status/burn_apply");
            Add("inv_aegis_prism", "Light", "skills/cast_light", null, "skills/impact_light", null, "status/reflect_apply");
            Add("inv_colossus_earth", "Earth", "skills/cast_earth", null, "skills/impact_earth", null, "status/stun_apply");
            Add("inv_leviathan", "Water", "skills/cast_water", null, "skills/impact_water", null, "status/slow_apply");
            Add("inv_phoenix", "Fire", null, null, "skills/support_revive", null, "status/reraise_apply");
            Add("inv_bahamut", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("ron_ashura", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, null);
            Add("ron_murasame", "Light", null, null, "skills/support_heal", null, null);
            Add("ron_kiyomori", "Light", "skills/cast_light", null, "skills/area_light", null, "status/protect_apply");
            Add("ron_kiku", "Cosmic", "skills/cast_cosmic", null, "skills/line_cosmic", null, null);
            Add("ron_muramasa", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/confuse_apply");
            Add("ron_masamune", "Light", null, null, "skills/support_buff", null, "status/haste_apply");
            Add("esp_shuriken", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/impact_physical", null, null);
            Add("esp_venom_blade", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/poison_apply");
            Add("esp_grenade", "Light", "skills/cast_light", null, "skills/area_light", null, "status/blind_apply");
            Add("esp_utsusemi", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/invisible_apply");
            Add("esp_shadow_step", "Dark", "skills/cast_dark", null, "skills/impact_dark", new[] { "skills/blink_out", "skills/blink_in" }, null);
            Add("esp_phase_barrage", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, null);
            Add("ora_chrono_dart", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/slow_apply");
            Add("ora_echo_cast", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("ora_time_dilation", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/slow_apply");
            Add("ora_stasis_prison", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/stop_apply");
            Add("ora_accelerate_pulse", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/haste_apply");
            Add("ora_rollback", "Cosmic", null, null, "skills/support_buff", null, null);
            Add("ora_temporal_collapse", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, null);
            Add("sin_vital_pulse", "Light", "skills/cast_light", null, "skills/impact_light", null, "status/regen_apply");
            Add("sin_ether_wave", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("sin_tempo_rhythm", "Light", null, null, "skills/support_buff", null, "status/haste_apply");
            Add("sin_resonance_atk", "Light", "skills/cast_light", null, "skills/impact_light", null, null);
            Add("sin_barrier_chord", "Light", null, null, "skills/support_buff", null, "status/protect_apply");
            Add("sin_cosmic_symphony", "Light", null, null, "skills/support_heal", null, "status/faith_apply");
            Add("tec_siphon_dance", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, null);
            Add("tec_slow_waltz", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/slow_apply");
            Add("tec_weaken_step", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, null);
            Add("tec_chaos_ribbon", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/confuse_apply");
            Add("tec_cycle_reset", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/slow_apply");
            Add("tec_entropy_dance", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/doom_apply");
            Add("hol_mimic", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("hol_decoy", "Cosmic", "skills/cast_cosmic", "skills/projectile_loop_cosmic", "skills/impact_cosmic", null, null);
            Add("hol_prism_beam", "Light", "skills/cast_light", "skills/projectile_loop_light", "skills/impact_light", new[] { "skills/chain_jump" }, null);
            Add("hol_phase_swap", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("hol_mirror_shield", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/reflect_apply");
            Add("hol_singularity_clone", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/haste_apply");
            Add("cav_sang", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, null);
            Add("cav_abis", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, null);
            Add("cav_armor_pact", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/protect_apply");
            Add("cav_rupt", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/stop_apply");
            Add("cav_onda", "Dark", "skills/cast_dark", null, "skills/line_dark", null, null);
            Add("cav_colap", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/doom_apply");
            Add("nuc_omni_strike", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("nuc_stellar_pulse", "Light", null, null, "skills/support_heal", null, null);
            Add("nuc_zero_armor", "Cosmic", null, null, "skills/support_buff", null, "status/protect_apply");
            Add("nuc_equinox", "Cosmic", "skills/cast_cosmic", "skills/projectile_loop_cosmic", "skills/impact_cosmic", null, null);
            Add("nuc_star_forge", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/haste_apply");
            Add("nuc_big_bang", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/stun_apply");
            Add("leg_pal_stasis", "Light", "skills/cast_light", null, "skills/area_light", null, "status/stop_apply");
            Add("leg_pal_split", "Light", "skills/cast_light", null, "skills/impact_light", null, "status/doom_apply");
            Add("leg_pal_crush", "Light", "skills/cast_light", null, "skills/impact_light", null, null);
            Add("leg_pal_light", "Lightning", "skills/cast_lightning", null, "skills/area_lightning", null, "status/silence_apply");
            Add("leg_pal_nova", "Light", null, null, "skills/support_heal", null, "status/confuse_apply");
            Add("leg_orl_solar_cleave", "Lightning", "skills/cast_lightning", null, "skills/area_lightning", null, null);
            Add("leg_orl_void_siphon", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, null);
            Add("leg_orl_phantom_iaido", "Lightning", "skills/cast_lightning", null, "skills/impact_lightning", null, null);
            Add("leg_orl_armor_shatter", "Physical", "skills/cast_physical", null, "skills/line_physical", null, "status/disable_apply");
            Add("leg_orl_rift_dominion", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/silence_apply");
            Add("leg_orl_trinity_blade", "Lightning", "skills/cast_lightning", null, "skills/impact_lightning", null, "status/stun_apply");
            Add("leg_mus_leg", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/immobilize_apply");
            Add("leg_mus_arm", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/disable_apply");
            Add("leg_mus_seal", "Light", "skills/cast_light", null, "skills/impact_light", null, "status/petrify_apply");
            Add("leg_mus_head", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/impact_physical", null, "status/stun_apply");
            Add("leg_beo_blind_blade", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/blind_apply");
            Add("leg_beo_dispel", "Light", "skills/cast_light", null, "skills/impact_light", null, null);
            Add("leg_beo_shock", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("leg_beo_petrify_blade", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/petrify_apply");
            Add("leg_rei_cryo_breath", "Ice", "skills/cast_ice", null, "skills/cone_ice", null, "status/slow_apply");
            Add("leg_rei_solar_breath", "Fire", "skills/cast_fire", null, "skills/cone_fire", null, "status/burn_apply");
            Add("leg_rei_volt_breath", "Lightning", "skills/cast_lightning", null, "skills/impact_lightning", null, "status/stun_apply");
            Add("leg_rei_holy", "Light", "skills/cast_light", null, "skills/area_light", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, null);
            Add("leg_mel_break_helm", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/blind_apply");
            Add("leg_mel_break_armor", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("leg_mel_break_weapon", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/disable_apply");
            Add("leg_mel_system_crash", "Fire", "skills/cast_fire", "skills/projectile_loop_fire", "skills/area_fire", null, "status/stun_apply");
            Add("leg_cld_braver", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("leg_cld_cross", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/stop_apply");
            Add("leg_cld_meteorain", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, null);
            Add("leg_cld_omnislash", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("leg_gem_celeste", "Light", "skills/cast_light", null, "skills/area_light", null, null);
            Add("leg_gem_abissal", "Dark", "skills/cast_dark", null, "skills/area_dark", null, null);
            Add("leg_gem_asura", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("leg_gem_eclipse", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/stun_apply");
            Add("leg_bal_plunder", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("leg_bal_leg_snipe", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/impact_physical", null, "status/immobilize_apply");
            Add("leg_bal_barrage", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/impact_physical", null, null);
            Add("leg_bal_star_salvo", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/burn_apply");
            Add("anu_corte_soberano", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("anu_lamina_astral", "Cosmic", "skills/cast_cosmic", "skills/projectile_loop_cosmic", "skills/impact_cosmic", null, null);
            Add("anu_passo_dimensional", "Cosmic", null, null, "skills/support_buff", null, "status/haste_apply");
            Add("anu_terceiro_olho", "Light", null, null, "skills/support_buff", null, "status/protect_apply");
            Add("anu_quebra_casulo", "Light", "skills/cast_light", null, "skills/cone_light", null, "status/slow_apply");
            Add("anu_ressonancia_cristal", "Light", null, null, "skills/support_heal", null, "status/regen_apply");
            Add("anu_julgamento_anu", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, "status/stun_apply");
            Add("anu_espiral_borboleta", "Cosmic", null, null, "skills/support_buff", null, "status/haste_apply");
            // Special Cosmic Mage (Arconte do Eter)
            Add("eter_campo_gravidade", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/slow_apply");
            Add("eter_corrente_astral", "Lightning", "skills/cast_lightning", "skills/projectile_loop_cosmic", "skills/impact_lightning", new[] { "skills/chain_jump" }, null);
            Add("eter_cadeia_entropia", "Cosmic", "skills/cast_cosmic", "skills/projectile_loop_cosmic", "skills/impact_cosmic", new[] { "skills/chain_jump" }, null);
            Add("eter_meteoro_dual", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, null);
            // ANU missing ultimates
            Add("anu_convergencia_prismatica", "Cosmic", "skills/cast_cosmic", null, "skills/line_cosmic", new[] { "skills/channel_beam_loop", "skills/channel_tick" }, null);
            Add("anu_singularidade_soberana", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/stun_apply");
            // Relic skills
            Add("relic_raizes_genese", "Earth", "skills/cast_earth", null, "skills/area_earth", null, "status/immobilize_apply");
            Add("relic_genesis_roots", "Earth", "skills/cast_earth", null, "skills/area_earth", null, "status/immobilize_apply");
            // Clone Path (Sol, Vazio, Eterno)
            Add("ete_campo_estase", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/slow_apply");
            Add("ete_dobra_realidade", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", new[] { "skills/blink_out", "skills/blink_in" }, "status/slow_apply");
            Add("ete_fratura_espaco", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/slow_apply");
            Add("ete_juizo_eternidade", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/stop_apply");
            Add("ete_lamina_cronos", "Cosmic", "skills/cast_cosmic", null, "skills/line_cosmic", null, "status/slow_apply");
            Add("ete_pulso_aceleracao", "Cosmic", null, null, "skills/support_buff", null, "status/haste_apply");
            Add("ete_reversao_quantica", "Cosmic", null, null, "skills/support_heal", null, "status/haste_apply");
            Add("sol_bencao_alvorada", "Light", null, null, "skills/support_heal", null, "status/regen_apply");
            Add("sol_chama_aurora", "Fire", "skills/cast_fire", "skills/projectile_loop_fire", "skills/impact_fire", null, "status/burn_apply");
            Add("sol_julgamento_radiante", "Light", "skills/cast_light", null, "skills/area_light", null, "status/blind_apply");
            Add("sol_manto_solar", "Light", null, null, "skills/support_buff", null, "status/protect_apply");
            Add("sol_pilares_fogo", "Fire", "skills/cast_fire", null, "skills/area_fire", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/burn_apply");
            Add("sol_raio_helio", "Light", "skills/cast_light", null, "skills/line_light", null, "status/burn_apply");
            Add("sol_supernova_eterna", "Fire", "skills/cast_fire", null, "skills/area_fire", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/stun_apply");
            Add("vaz_buraco_negro", "Dark", "skills/cast_dark", null, "skills/area_dark", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/slow_apply");
            Add("vaz_chuva_meteoros", "Dark", "skills/cast_dark", null, "skills/area_dark", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, null);
            Add("vaz_colapso_apocalipse", "Dark", "skills/cast_dark", null, "skills/area_dark", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/stun_apply");
            Add("vaz_invocar_espectro", "Dark", null, null, "skills/support_summon", null, "status/poison_apply");
            Add("vaz_maldicao_abissal", "Dark", "skills/cast_dark", null, "skills/area_dark", null, null);
            Add("vaz_nevoa_venenosa", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/poison_apply");
            Add("vaz_toque_entropia", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/poison_apply");
            // Expanded hero, class, and legendary skills (AetherChroniclesCatalog)
            Add("alq_cryo_catalyst", "Ice", "skills/cast_ice", null, "skills/area_ice", null, "status/slow_apply");
            Add("alq_mutagen_geyser", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/poison_apply");
            Add("arc_antimatter_collapse", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/burn_apply");
            Add("ati_orbital_rail_prism", "Lightning", "skills/cast_lightning", null, "skills/impact_lightning", new[] { "skills/ground_incoming", "skills/telegraph_loop", "skills/channel_beam_loop", "skills/channel_tick", "skills/chain_jump" }, "status/stun_apply");
            Add("ati_ricochet_salvo", "Physical", "skills/cast_physical", "skills/projectile_loop_physical", "skills/area_physical", new[] { "skills/chain_jump" }, null);
            Add("cav_abyssal_crescent", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/slow_apply");
            Add("cav_singularity_fold", "Dark", "skills/cast_dark", null, "skills/area_dark", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/immobilize_apply");
            Add("cro_gravity_inversion", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/stun_apply");
            Add("cro_time_barrier", "Cosmic", null, null, "skills/support_buff", null, "status/shell_apply");
            Add("emi_harmonic_decree", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, null);
            Add("emi_sovereign_aegis", "Light", null, null, "skills/support_buff", null, "status/protect_apply");
            Add("esp_phase_decoy_slash", "Physical", "skills/cast_physical", null, "skills/impact_physical", new[] { "skills/dash_kinetic" }, null);
            Add("esp_wormhole_ambush", "Dark", "skills/cast_dark", null, "skills/impact_dark", new[] { "skills/blink_out", "skills/blink_in" }, "status/blind_apply");
            Add("hol_hardlight_bulwark", "Cosmic", null, null, "skills/support_buff", null, "status/protect_apply");
            Add("hol_prism_refraction", "Light", "skills/cast_light", null, "skills/line_light", null, "status/confuse_apply");
            Add("lan_hypervelocity_lance", "Physical", "skills/cast_physical", null, "skills/line_physical", null, "status/disable_apply");
            Add("lan_sonic_dive", "Physical", "skills/cast_physical", null, "skills/impact_physical", new[] { "skills/dash_kinetic" }, "status/slow_apply");
            Add("leg_bal_sky_broadside", "Fire", "skills/cast_fire", null, "skills/area_fire", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/burn_apply");
            Add("leg_bal_tidal_grapeshot", "Water", "skills/cast_water", "skills/projectile_loop_water", "skills/area_water", null, "status/slow_apply");
            Add("leg_beo_hex_nullifier", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/silence_apply");
            Add("leg_beo_void_verdict", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/doom_apply");
            Add("leg_cld_portal_finisher", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("leg_cld_sonic_climhazzard", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, null);
            Add("leg_gem_antimatter_twin", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/blind_apply");
            Add("leg_gem_prism_harmony", "Light", "skills/cast_light", null, "skills/impact_light", null, null);
            Add("leg_mel_cryo_fracture", "Ice", "skills/cast_ice", null, "skills/area_ice", null, "status/slow_apply");
            Add("leg_mel_gravity_crush", "Earth", "skills/cast_earth", null, "skills/area_earth", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/immobilize_apply");
            Add("leg_mus_rail_prism", "Light", "skills/cast_light", null, "skills/line_light", new[] { "skills/channel_beam_loop", "skills/channel_tick" }, "status/disable_apply");
            Add("leg_mus_sonic_snare", "Physical", "skills/cast_physical", null, "skills/impact_physical", null, "status/slow_apply");
            Add("leg_pal_seraph_ascension", "Light", "skills/cast_light", null, "skills/area_light", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/reraise_apply");
            Add("leg_pal_solar_bastion", "Light", "skills/cast_light", null, "skills/support_buff", null, "status/protect_apply");
            Add("leg_rei_magma_ascent", "Fire", "skills/cast_fire", null, "skills/area_fire", null, "status/burn_apply");
            Add("leg_rei_tidal_surge", "Water", "skills/cast_water", null, "skills/area_water", null, "status/slow_apply");
            Add("lum_sol_retrogrado", "Light", null, null, "skills/support_heal", null, "status/regen_apply");
            Add("nuc_antimatter_orbit", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, null);
            Add("nuc_celestial_ascension", "Light", null, null, "skills/support_heal", null, "status/faith_apply");
            Add("ora_chrono_rewind_strike", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", new[] { "skills/blink_out", "skills/blink_in" }, "status/slow_apply");
            Add("psi_astral_singularity", "Dark", "skills/cast_dark", null, "skills/area_dark", null, "status/slow_apply");
            Add("psi_resonance_shatter", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/silence_apply");
            Add("ron_cryo_iaido", "Ice", "skills/cast_ice", null, "skills/impact_ice", null, "status/slow_apply");
            Add("ron_phantom_zanshin", "Cosmic", "skills/cast_cosmic", null, "skills/impact_cosmic", null, null);
            Add("saq_mirage_feint", "Physical", "skills/cast_physical", null, "skills/impact_physical", new[] { "skills/dash_kinetic" }, "status/invisible_apply");
            Add("saq_vault_breaker", "Dark", "skills/cast_dark", null, "skills/impact_dark", null, "status/disable_apply");
            Add("sin_celestial_choir", "Light", null, null, "skills/support_heal", null, "status/regen_apply");
            Add("sin_sonic_crescendo", "Cosmic", "skills/cast_cosmic", null, "skills/area_cosmic", null, "status/blind_apply");
            Add("suc_magnet_barricade", "Physical", "skills/cast_physical", null, "skills/support_buff", null, "status/protect_apply");
            Add("suc_scrap_nova_burst", "Fire", "skills/cast_fire", null, "skills/area_fire", null, "status/burn_apply");
            Add("tec_prism_pirouette", "Light", "skills/cast_light", null, "skills/area_light", null, "status/blind_apply");
            Add("tec_tidal_veil", "Water", "skills/cast_water", null, "skills/area_water", null, "status/slow_apply");
            Add("ter_magma_vent", "Fire", "skills/cast_fire", null, "skills/area_fire", null, "status/burn_apply");
            Add("ter_zero_g_crystal_bloom", "Ice", "skills/cast_ice", null, "skills/area_ice", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/immobilize_apply");
            Add("van_aegis_fortress", "Light", "skills/cast_light", null, "skills/support_buff", null, "status/shell_apply");
            Add("van_seismic_cataclysm", "Earth", "skills/cast_earth", null, "skills/area_earth", new[] { "skills/ground_incoming", "skills/telegraph_loop" }, "status/immobilize_apply");
        }
    }
}
