using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    public sealed class CanonicalPlanetAliasEntry
    {
        public string SpacePlanetId;
        public string FourLayerPlanetId;
        public string PhasePlanetId;
        public string CheckpointDiscId;
        public string DisplayNamePt;
        public int ChapterIndex; // -1 se não for capítulo principal linear
        public bool IsSecretWorld;
    }

    /// <summary>
    /// Fonte única de verdade (Core puro, zero UnityEngine) reconciliando os IDs de planetas entre:
    /// <c>StarGalaxySystem</c> (11 planetas fixos), <c>CosmicWorldFourLayerBackend</c> (<c>planet_01..11</c>),
    /// <c>MainStoryChroniclesCatalog</c> (Prólogo + Capítulos I..X + Epílogo) e os discos de checkpoint da VPS.
    /// </summary>
    public static class CanonicalPlanetRegistry
    {
        public const string TerraNovaSpaceId = "planet_terra_verde";
        public const string KharDunSpaceId = "planet_khardun";
        public const string VaelMoraSpaceId = "planet_oceania";
        public const string FerrumIXSpaceId = "planet_ferrum";
        public const string NoZeroSpaceId = "planet_cristal";
        public const string MiragemSpaceId = "planet_duna";
        public const string SelvaVyrSpaceId = "planet_vyr";
        public const string FendaSpaceId = "planet_fenda";
        public const string EclipseSpaceId = "planet_eclipse";
        public const string PyrosSpaceId = "planet_vulcan";
        public const string CoracaoAnuSpaceId = "planet_anu_core";

        // Corredor orbital do Cap. IX (não adiciona planeta extra a StarGalaxySystem.Planets para preservar o invariante de 11 planetas).
        public const string MarDeNevoaSectorId = "planet_mar_nevoa";
        public const string PortoLivreSectorId = "planet_porto_livre";
        public const string MotherShipHubId = "hub_planetary_mothership";
        public const string AureaNexoHubId = "planet_aurea_nexo";

        private static readonly List<CanonicalPlanetAliasEntry> Entries = new List<CanonicalPlanetAliasEntry>
        {
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = TerraNovaSpaceId,
                FourLayerPlanetId = "planet_01_terra_nova",
                PhasePlanetId = "planet_terra_nova",
                CheckpointDiscId = "disc_01_terra_nova_citadel",
                DisplayNamePt = "Terra Nova",
                ChapterIndex = 0
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = KharDunSpaceId,
                FourLayerPlanetId = "",
                PhasePlanetId = "planet_khar_dun",
                CheckpointDiscId = "disc_05_khardun_cenario_a",
                DisplayNamePt = "Khar-Dûn",
                ChapterIndex = 1
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = VaelMoraSpaceId,
                FourLayerPlanetId = "planet_04_oceania",
                PhasePlanetId = "planet_vael_mora",
                CheckpointDiscId = "disc_09_vael_mora_observatory",
                DisplayNamePt = "Vael-Mora (Oceania Prime)",
                ChapterIndex = 2
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = FerrumIXSpaceId,
                FourLayerPlanetId = "",
                PhasePlanetId = "planet_ferrum_ix",
                CheckpointDiscId = "disc_11_ferrum_ix_refinery",
                DisplayNamePt = "Ferrum-IX",
                ChapterIndex = 3
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = NoZeroSpaceId,
                FourLayerPlanetId = "planet_02_aetherion",
                PhasePlanetId = "planet_no_zero",
                CheckpointDiscId = "disc_12_no_zero_metronome",
                DisplayNamePt = "Nó-Zero (Aetherion)",
                ChapterIndex = 4
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = MiragemSpaceId,
                FourLayerPlanetId = "planet_05_kharak_duna",
                PhasePlanetId = "planet_miragem_vidro",
                CheckpointDiscId = "disc_13_miragem_cloister",
                DisplayNamePt = "Miragem de Vidro (Kharak Duna)",
                ChapterIndex = 5
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = SelvaVyrSpaceId,
                FourLayerPlanetId = "planet_06_veridia_flora",
                PhasePlanetId = "planet_selva_vyr",
                CheckpointDiscId = "disc_14_selva_vyr_spores",
                DisplayNamePt = "Selva Venenosa de Vyr",
                ChapterIndex = 6
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = FendaSpaceId,
                FourLayerPlanetId = "",
                PhasePlanetId = "planet_fenda_destrocos",
                CheckpointDiscId = "disc_15_fenda_destrocos_hub",
                DisplayNamePt = "Fenda dos Destroços",
                ChapterIndex = 7
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = EclipseSpaceId,
                FourLayerPlanetId = "planet_08_nyx_noxian",
                PhasePlanetId = "planet_eclipse_perpetuo",
                CheckpointDiscId = "disc_16_eclipse_sanctuary",
                DisplayNamePt = "Santuário do Eclipse Perpétuo",
                ChapterIndex = 8
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = PyrosSpaceId,
                FourLayerPlanetId = "planet_03_pyros_iv",
                PhasePlanetId = "planet_pyros_iv",
                CheckpointDiscId = "disc_04_pyros_caldera",
                DisplayNamePt = "Pyros IV",
                ChapterIndex = -1
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = CoracaoAnuSpaceId,
                FourLayerPlanetId = "planet_11_omega_singularity",
                PhasePlanetId = "planet_coracao_anu",
                CheckpointDiscId = "disc_18_coracao_anu_throne",
                DisplayNamePt = "Coração Estilhaçado de ANU",
                ChapterIndex = 10
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = EclipseSpaceId,
                FourLayerPlanetId = "planet_09_krypton_locke",
                PhasePlanetId = MarDeNevoaSectorId,
                CheckpointDiscId = "disc_17_mar_nevoa_convoy",
                DisplayNamePt = "Mar de Névoa Ômega",
                ChapterIndex = 9
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = CoracaoAnuSpaceId,
                FourLayerPlanetId = "",
                PhasePlanetId = PortoLivreSectorId,
                CheckpointDiscId = "disc_19_porto_livre_anu",
                DisplayNamePt = "Porto Livre de ANU",
                ChapterIndex = 11
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = MotherShipHubId,
                FourLayerPlanetId = "",
                PhasePlanetId = "mothership_base",
                CheckpointDiscId = "disc_08_mothership_bridge",
                DisplayNamePt = "Nave-Mãe Planetária",
                ChapterIndex = -1
            },
            new CanonicalPlanetAliasEntry
            {
                SpacePlanetId = AureaNexoHubId,
                FourLayerPlanetId = "planet_10_aurelia_relic",
                PhasePlanetId = AureaNexoHubId,
                CheckpointDiscId = "disc_10_aurea_nexo_atrium",
                DisplayNamePt = "Áurea-Nexo (Mundo Secreto I)",
                ChapterIndex = -1,
                IsSecretWorld = true
            }
        };

        private static readonly Dictionary<string, string> ExtraAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["planet_01_terra_nova"] = TerraNovaSpaceId,
                ["planet_02_aetherion"] = NoZeroSpaceId,
                ["planet_03_pyros_iv"] = PyrosSpaceId,
                ["planet_04_oceania"] = VaelMoraSpaceId,
                ["planet_05_kharak_duna"] = MiragemSpaceId,
                ["planet_06_veridia_flora"] = SelvaVyrSpaceId,
                ["planet_07_glacius_selene"] = EclipseSpaceId,
                ["planet_08_nyx_noxian"] = EclipseSpaceId,
                ["planet_09_krypton_locke"] = EclipseSpaceId,
                ["planet_10_aurelia_relic"] = AureaNexoHubId,
                ["planet_11_omega_singularity"] = CoracaoAnuSpaceId,
                ["planet_khar_dun"] = KharDunSpaceId,
                ["planet_vael_mora"] = VaelMoraSpaceId,
                ["planet_ferrum_ix"] = FerrumIXSpaceId,
                ["planet_no_zero"] = NoZeroSpaceId,
                ["planet_miragem_vidro"] = MiragemSpaceId,
                ["planet_selva_vyr"] = SelvaVyrSpaceId,
                ["planet_fenda_destrocos"] = FendaSpaceId,
                ["planet_eclipse_perpetuo"] = EclipseSpaceId,
                ["planet_coracao_anu"] = CoracaoAnuSpaceId,
                ["planet_mar_nevoa"] = EclipseSpaceId,
                ["planet_porto_livre"] = CoracaoAnuSpaceId,
                ["mothership_base"] = MotherShipHubId
            };

        public static IReadOnlyList<CanonicalPlanetAliasEntry> All => Entries;

        public static string ResolveCanonicalSpacePlanetId(string anyPlanetId)
        {
            if (string.IsNullOrWhiteSpace(anyPlanetId)) return TerraNovaSpaceId;
            string clean = anyPlanetId.Trim();
            if (ExtraAliases.TryGetValue(clean, out string mapped)) return mapped;
            for (int i = 0; i < Entries.Count; i++)
            {
                var e = Entries[i];
                if (string.Equals(e.SpacePlanetId, clean, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.PhasePlanetId, clean, StringComparison.OrdinalIgnoreCase))
                    return e.SpacePlanetId;
            }
            return clean;
        }

        public static string ResolveFourLayerPlanetId(string anyPlanetId)
        {
            if (string.IsNullOrWhiteSpace(anyPlanetId)) return "planet_01_terra_nova";
            string clean = anyPlanetId.Trim();
            for (int i = 0; i < Entries.Count; i++)
            {
                var e = Entries[i];
                if (string.IsNullOrEmpty(e.FourLayerPlanetId)) continue;
                if (string.Equals(e.FourLayerPlanetId, clean, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.PhasePlanetId, clean, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.SpacePlanetId, clean, StringComparison.OrdinalIgnoreCase))
                    return e.FourLayerPlanetId;
            }
            if (string.Equals(clean, "planet_07_glacius_selene", StringComparison.OrdinalIgnoreCase))
                return "planet_07_glacius_selene";
            return "planet_01_terra_nova";
        }

        public static string GetTargetPlanetIdForChapter(int chapterIndex)
        {
            switch (chapterIndex)
            {
                case 0: return TerraNovaSpaceId;
                case 1: return KharDunSpaceId;
                case 2: return VaelMoraSpaceId;
                case 3: return FerrumIXSpaceId;
                case 4: return NoZeroSpaceId;
                case 5: return MiragemSpaceId;
                case 6: return SelvaVyrSpaceId;
                case 7: return FendaSpaceId;
                case 8: return EclipseSpaceId;
                case 9: return MarDeNevoaSectorId;
                case 10: return CoracaoAnuSpaceId;
                case 11: return PortoLivreSectorId;
                default: return TerraNovaSpaceId;
            }
        }

        public static int GetChapterIndexForPlanetId(string anyPlanetId)
        {
            if (string.IsNullOrWhiteSpace(anyPlanetId)) return -1;
            string clean = anyPlanetId.Trim();
            for (int i = 0; i < Entries.Count; i++)
            {
                var e = Entries[i];
                if (e.ChapterIndex >= 0 &&
                    (string.Equals(e.PhasePlanetId, clean, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(e.SpacePlanetId, clean, StringComparison.OrdinalIgnoreCase)))
                    return e.ChapterIndex;
            }
            return -1;
        }

        public static string GetCheckpointDiscIdForPhase(string anyPlanetId)
        {
            if (string.IsNullOrWhiteSpace(anyPlanetId)) return "disc_01_terra_nova_citadel";
            string clean = anyPlanetId.Trim();
            for (int i = 0; i < Entries.Count; i++)
            {
                var e = Entries[i];
                if (string.Equals(e.PhasePlanetId, clean, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.SpacePlanetId, clean, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(e.FourLayerPlanetId) && string.Equals(e.FourLayerPlanetId, clean, StringComparison.OrdinalIgnoreCase)))
                    return e.CheckpointDiscId;
            }
            return "disc_01_terra_nova_citadel";
        }
    }
}
