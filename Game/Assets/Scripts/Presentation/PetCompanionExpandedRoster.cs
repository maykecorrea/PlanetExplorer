using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Perfis de movimento, escala física e aparência PBR dos 61 novos Pets (T1..T6).
    /// Mantém <see cref="PetCompanionController.Roster"/> com os 4 pets iniciais intactos.
    /// </summary>
    public static class PetCompanionExpandedRoster
    {
        private static readonly Dictionary<string, PetDefinition> ById =
            new Dictionary<string, PetDefinition>(StringComparer.OrdinalIgnoreCase);

        public static readonly PetDefinition[] All;

        static PetCompanionExpandedRoster()
        {
            var list = new List<PetDefinition>(61);

            void Add(string id, string name, PetMotionKind kind, float h, float hoverAlt = 0f, float metallic = 0.25f, float smoothness = 0.50f)
            {
                string shortId = id.StartsWith("pet_", StringComparison.OrdinalIgnoreCase) && id.Length > 4
                    ? id.Substring(4)
                    : id;
                bool isAir = kind == PetMotionKind.PbrHover || kind == PetMotionKind.PbrWinged || kind == PetMotionKind.PbrShip;
                var def = new PetDefinition
                {
                    Id = shortId,
                    DisplayName = name,
                    ModelResourcePath = "Models/Pets/" + id,
                    AtlasResourcePath = null, // usa PBR completo em Textures/Pets/PBR/{id}_*
                    Kind = kind,
                    TargetHeight = h,
                    TrailDistance = isAir ? 2.25f : 1.85f,
                    LateralOffset = isAir ? -0.55f : 0.72f,
                    MaxSpeed = isAir ? 10.5f : 9.4f,
                    WalkAnimRefSpeed = 1.4f,
                    RunAnimRefSpeed = 5.0f,
                    RunThreshold = 99f,
                    HoverAltitude = hoverAlt,
                    Smoothness = smoothness,
                    Metallic = metallic
                };
                list.Add(def);
                ById[id] = def;
                ById[shortId] = def;
            }

            // ===== T1 NORMAL (10) =====
            Add("pet_t1_besouro_bit", "Besouro Bit", PetMotionKind.PbrGround, 0.50f, 0f, 0.55f, 0.65f);
            Add("pet_t1_boia_neblina", "Boia de Neblina", PetMotionKind.PbrHover, 0.72f, 1.85f, 0.10f, 0.60f);
            Add("pet_t1_casulo_brasa", "Casulo de Brasa", PetMotionKind.PbrHover, 0.64f, 1.55f, 0.25f, 0.50f);
            Add("pet_t1_coruja_polen", "Coruja de Pólen", PetMotionKind.PbrWinged, 0.62f, 1.90f, 0.05f, 0.35f);
            Add("pet_t1_gecko_lanterna", "Gecko Lanterna", PetMotionKind.PbrGround, 0.52f, 0f, 0.08f, 0.42f);
            Add("pet_t1_lebre_sucata", "Lebre de Sucata", PetMotionKind.PbrGround, 0.66f, 0f, 0.55f, 0.58f);
            Add("pet_t1_mola_orvalho", "Mola de Orvalho", PetMotionKind.PbrGround, 0.56f, 0f, 0.05f, 0.68f);
            Add("pet_t1_siri_salino", "Siri Salino", PetMotionKind.PbrGround, 0.50f, 0f, 0.18f, 0.55f);
            Add("pet_t1_sonda_bussola", "Sonda Bússola", PetMotionKind.PbrShip, 0.62f, 1.95f, 0.60f, 0.62f);
            Add("pet_t1_tatu_ferrugem", "Tatu de Ferrugem", PetMotionKind.PbrGround, 0.58f, 0f, 0.55f, 0.48f);

            // ===== T2 RARO (10) =====
            Add("pet_t2_drone_gaivota", "Drone Gaivota", PetMotionKind.PbrShip, 0.62f, 2.05f, 0.58f, 0.62f);
            Add("pet_t2_mariposa_fosforo", "Mariposa Fósforo", PetMotionKind.PbrWinged, 0.60f, 1.95f, 0.10f, 0.45f);
            Add("pet_t2_mula_cofre", "Mula-Cofre", PetMotionKind.PbrGround, 0.86f, 0f, 0.42f, 0.50f);
            Add("pet_t2_pangolim_cobre", "Pangolim de Cobre", PetMotionKind.PbrGround, 0.60f, 0f, 0.60f, 0.56f);
            Add("pet_t2_polvo_ampola", "Polvo Ampola", PetMotionKind.PbrHover, 0.72f, 1.75f, 0.25f, 0.68f);
            Add("pet_t2_quelonio_coral", "Quelônio de Coral", PetMotionKind.PbrGround, 0.68f, 0f, 0.18f, 0.48f);
            Add("pet_t2_raposa_espelho", "Raposa Espelho", PetMotionKind.PbrGround, 0.74f, 0f, 0.15f, 0.46f);
            Add("pet_t2_rato_volt", "Rato Volt", PetMotionKind.PbrGround, 0.48f, 0f, 0.52f, 0.60f);
            Add("pet_t2_rover_balista", "Rover Balista", PetMotionKind.PbrGround, 0.76f, 0f, 0.62f, 0.58f);
            Add("pet_t2_vespa_prisma", "Vespa Prisma", PetMotionKind.PbrWinged, 0.58f, 1.95f, 0.35f, 0.68f);

            // ===== T3 ÉPICO (10) =====
            Add("pet_t3_caca_valquiria", "Caça Valquíria", PetMotionKind.PbrShip, 0.66f, 2.10f, 0.65f, 0.68f);
            Add("pet_t3_escorpiao_ambar", "Escorpião de Âmbar", PetMotionKind.PbrGround, 0.68f, 0f, 0.40f, 0.62f);
            Add("pet_t3_golem_basalto", "Golem de Basalto", PetMotionKind.PbrGround, 0.96f, 0f, 0.28f, 0.44f);
            Add("pet_t3_grifo_latao", "Grifo de Latão", PetMotionKind.PbrWinged, 0.88f, 1.65f, 0.58f, 0.62f);
            Add("pet_t3_lontra_turbina", "Lontra Turbina", PetMotionKind.PbrGround, 0.62f, 0f, 0.42f, 0.60f);
            Add("pet_t3_louva_vidro", "Louva-a-Deus de Vidro", PetMotionKind.PbrGround, 0.84f, 0f, 0.42f, 0.70f);
            Add("pet_t3_operaria_astrolabio", "Operária Astrolábio", PetMotionKind.PbrGround, 0.64f, 0f, 0.60f, 0.64f);
            Add("pet_t3_sino_oraculo", "Sino Oráculo", PetMotionKind.PbrHover, 0.78f, 1.85f, 0.40f, 0.65f);
            Add("pet_t3_tatu_geodo", "Tatu Geodo", PetMotionKind.PbrGround, 0.66f, 0f, 0.30f, 0.66f);
            Add("pet_t3_turibulo_vivo", "Turíbulo Vivo", PetMotionKind.PbrHover, 0.72f, 1.80f, 0.58f, 0.60f);

            // ===== T4 LENDÁRIO (10) =====
            Add("pet_t4_broto_genese", "Broto da Gênese", PetMotionKind.PbrGround, 0.96f, 0f, 0.12f, 0.42f);
            Add("pet_t4_cao_cidadela", "Cão da Cidadela", PetMotionKind.PbrGround, 0.92f, 0f, 0.55f, 0.58f);
            Add("pet_t4_enguia_aurora", "Enguia de Aurora", PetMotionKind.PbrHover, 0.78f, 1.85f, 0.25f, 0.70f);
            Add("pet_t4_falcao_taquion", "Falcão Táquion", PetMotionKind.PbrWinged, 0.74f, 2.15f, 0.45f, 0.64f);
            Add("pet_t4_fenix_postal", "Fênix Postal", PetMotionKind.PbrWinged, 0.72f, 2.05f, 0.20f, 0.52f);
            Add("pet_t4_fragata_aegis", "Fragata Aegis", PetMotionKind.PbrShip, 0.68f, 2.15f, 0.65f, 0.68f);
            Add("pet_t4_lince_penumbra", "Lince da Penumbra", PetMotionKind.PbrGround, 0.80f, 0f, 0.35f, 0.64f);
            Add("pet_t4_nautilus_catedral", "Nautilus Catedral", PetMotionKind.PbrHover, 0.82f, 1.75f, 0.42f, 0.62f);
            Add("pet_t4_salamandra_fenda", "Salamandra da Fenda", PetMotionKind.PbrGround, 0.68f, 0f, 0.32f, 0.52f);
            Add("pet_t4_sextante_miragem", "Sextante Miragem", PetMotionKind.PbrHover, 0.76f, 1.95f, 0.65f, 0.70f);

            // ===== T5 ULTRA LENDÁRIO (10) =====
            Add("pet_t5_baleote_onix", "Baleote de Ônix", PetMotionKind.PbrGround, 1.02f, 0f, 0.58f, 0.62f);
            Add("pet_t5_calice_alvorada", "Cálice da Alvorada", PetMotionKind.PbrHover, 0.84f, 1.85f, 0.18f, 0.64f);
            Add("pet_t5_cometa_cacador", "Cometa Caçador", PetMotionKind.PbrGround, 0.86f, 0f, 0.55f, 0.66f);
            Add("pet_t5_cria_leviata", "Cria do Leviatã", PetMotionKind.PbrHover, 0.82f, 1.80f, 0.32f, 0.66f);
            Add("pet_t5_dread_omega", "Dreadnought Ômega", PetMotionKind.PbrShip, 0.76f, 2.20f, 0.68f, 0.64f);
            Add("pet_t5_escolopendra_crono", "Escolopendra Crono", PetMotionKind.PbrGround, 0.90f, 0f, 0.62f, 0.64f);
            Add("pet_t5_esfinge_silica", "Esfinge de Sílica", PetMotionKind.PbrGround, 0.86f, 0f, 0.48f, 0.60f);
            Add("pet_t5_hidra_lotus", "Hidra Lótus", PetMotionKind.PbrGround, 0.98f, 0f, 0.16f, 0.48f);
            Add("pet_t5_mantis_eclipse", "Mantis do Eclipse", PetMotionKind.PbrGround, 0.92f, 0f, 0.48f, 0.68f);
            Add("pet_t5_serafim_plasma", "Serafim de Plasma", PetMotionKind.PbrWinged, 0.98f, 2.00f, 0.52f, 0.66f);

            // ===== T6 ÚNICO (11) =====
            Add("pet_t6_borboleta_anu", "Borboleta Soberana de ANU", PetMotionKind.PbrWinged, 0.84f, 2.10f, 0.42f, 0.72f);
            Add("pet_t6_egide_arquiteto", "Égide do Arquiteto", PetMotionKind.PbrGround, 1.00f, 0f, 0.46f, 0.56f);
            Add("pet_t6_fenix_relogio", "Fênix Relógio Astral", PetMotionKind.PbrWinged, 0.92f, 2.10f, 0.52f, 0.68f);
            Add("pet_t6_gemeos_polaridade", "Gêmeos da Polaridade", PetMotionKind.PbrHover, 0.94f, 1.65f, 0.38f, 0.68f);
            Add("pet_t6_herdeiro_draconis", "Herdeiro de Draconis", PetMotionKind.PbrWinged, 0.96f, 2.05f, 0.42f, 0.66f);
            Add("pet_t6_kirin_aureo", "Kirin Áureo", PetMotionKind.PbrWinged, 0.96f, 2.08f, 0.48f, 0.70f);
            Add("pet_t6_lotus_eterno", "Lótus Eterno", PetMotionKind.PbrHover, 0.82f, 1.85f, 0.25f, 0.68f);
            Add("pet_t6_olho_astrolabio", "Olho do Astrolábio", PetMotionKind.PbrHover, 0.84f, 2.05f, 0.64f, 0.72f);
            Add("pet_t6_pantera_singular", "Pantera Singular", PetMotionKind.PbrGround, 0.88f, 0f, 0.45f, 0.70f);
            Add("pet_t6_quelonio_cidadela", "Quelônio Cidadela", PetMotionKind.PbrGround, 0.98f, 0f, 0.32f, 0.54f);
            Add("pet_t6_valquiria_armada", "Valquíria da Armada", PetMotionKind.PbrShip, 0.82f, 2.20f, 0.68f, 0.72f);

            All = list.ToArray();
        }

        public static bool TryGet(string keyOrItemId, out PetDefinition def)
        {
            def = null;
            if (string.IsNullOrWhiteSpace(keyOrItemId)) return false;
            return ById.TryGetValue(keyOrItemId.Trim(), out def);
        }

        public static bool IsAirborne(PetMotionKind kind)
        {
            return kind == PetMotionKind.HoverShip
                || kind == PetMotionKind.PbrHover
                || kind == PetMotionKind.PbrWinged
                || kind == PetMotionKind.PbrShip;
        }
    }
}
