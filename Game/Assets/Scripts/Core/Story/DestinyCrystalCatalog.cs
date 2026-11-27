using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Definição canônica de cada um dos 7 Cristais do Destino (Fragmentos da Espada do Destino).
    /// Mapeia 1:1 lore, capítulo, modelo 3D (.fbx), texturas PBR, ícone UI 256×256 e cor emissiva HDR.
    /// </summary>
    public sealed class DestinyCrystalDefinition
    {
        public int FragmentNumber;
        public string CrystalId;
        public string CanonicalFragmentName;
        public string ShortTitlePt;
        public string ChapterId;
        public string WorldName;
        public string ModelResourcePath;
        public string FallbackKharDunModelPath;
        public string AlbedoTextureResourcePath;
        public string NormalTextureResourcePath;
        public bool UsesMultiMaterialPbr;
        public string IconResourcePath;
        public string GlowHex;
        public float GlowR;
        public float GlowG;
        public float GlowB;
        public float EmissionStrength;
        public int SwordSocketSlotIndex;
        public string SwordAuraBonusSummaryPt;
    }

    /// <summary>
    /// Catálogo oficial dos 7 Cristais do Destino de Planet Discover.
    /// Sincronizado com MainStoryChroniclesCatalog (Fragmentos 1/7 → 7/7) e com os 7 FBX PBR em Resources/Models/Crystals/.
    /// </summary>
    public static class DestinyCrystalCatalog
    {
        public const int TotalCrystals = 7;

        private static readonly DestinyCrystalDefinition[] _all =
        {
            new DestinyCrystalDefinition
            {
                FragmentNumber = 1,
                CrystalId = "crystal_01_materia",
                CanonicalFragmentName = "Fragmento 1/7 — Cristal da Matéria",
                ShortTitlePt = "Cristal da Matéria",
                ChapterId = "anu_01_khar_dun",
                WorldName = "Khar-Dûn",
                ModelResourcePath = "Models/Crystals/cristal_destino_01",
                FallbackKharDunModelPath = "Models/KharDun/cristal_destino_01",
                AlbedoTextureResourcePath = "Textures/Crystals/cristal_destino_01_albedo",
                NormalTextureResourcePath = "Textures/Crystals/cristal_destino_01_normal",
                UsesMultiMaterialPbr = false,
                IconResourcePath = "Textures/UI/Items/crystal_01_materia",
                GlowHex = "#FFB83D",
                GlowR = 1.00f,
                GlowG = 0.72f,
                GlowB = 0.24f,
                EmissionStrength = 0.78f,
                SwordSocketSlotIndex = 0,
                SwordAuraBonusSummaryPt = "Consolida a lâmina física (+8% Dano Físico e quebra de armadura)."
            },
            new DestinyCrystalDefinition
            {
                FragmentNumber = 2,
                CrystalId = "crystal_02_chama_solar",
                CanonicalFragmentName = "Fragmento 2/7 — Cristal da Chama Solar",
                ShortTitlePt = "Cristal da Chama Solar",
                ChapterId = "anu_02_vael_mora",
                WorldName = "Vael-Mora",
                ModelResourcePath = "Models/Crystals/cristal_destino_02",
                FallbackKharDunModelPath = "Models/KharDun/cristal_destino_02",
                AlbedoTextureResourcePath = "",
                NormalTextureResourcePath = "",
                UsesMultiMaterialPbr = true,
                IconResourcePath = "Textures/UI/Items/crystal_02_chama_solar",
                GlowHex = "#FF5722",
                GlowR = 1.00f,
                GlowG = 0.34f,
                GlowB = 0.12f,
                EmissionStrength = 0.65f,
                SwordSocketSlotIndex = 1,
                SwordAuraBonusSummaryPt = "Imbui a lâmina em núcleo solar (+10% Dano Ígneo e Queimadura)."
            },
            new DestinyCrystalDefinition
            {
                FragmentNumber = 3,
                CrystalId = "crystal_03_cinetico",
                CanonicalFragmentName = "Fragmento 3/7 — Cristal Cinético",
                ShortTitlePt = "Cristal Cinético",
                ChapterId = "anu_03_ferrum_ix",
                WorldName = "Ferrum-IX",
                ModelResourcePath = "Models/Crystals/cristal_destino_03",
                FallbackKharDunModelPath = "",
                AlbedoTextureResourcePath = "Textures/Crystals/cristal_destino_03_albedo",
                NormalTextureResourcePath = "Textures/Crystals/cristal_destino_03_normal",
                UsesMultiMaterialPbr = false,
                IconResourcePath = "Textures/UI/Items/crystal_03_cinetico",
                GlowHex = "#2EE6F5",
                GlowR = 0.18f,
                GlowG = 0.90f,
                GlowB = 0.96f,
                EmissionStrength = 0.85f,
                SwordSocketSlotIndex = 2,
                SwordAuraBonusSummaryPt = "Acelera o pulso cinético (+12% Velocidade de Ataque e Recuo)."
            },
            new DestinyCrystalDefinition
            {
                FragmentNumber = 4,
                CrystalId = "crystal_04_passado",
                CanonicalFragmentName = "Fragmento 4/7 — Cristal do Passado",
                ShortTitlePt = "Cristal do Passado",
                ChapterId = "anu_04_no_zero",
                WorldName = "Nó-Zero",
                ModelResourcePath = "Models/Crystals/cristal_destino_04",
                FallbackKharDunModelPath = "",
                AlbedoTextureResourcePath = "Textures/Crystals/cristal_destino_04_albedo",
                NormalTextureResourcePath = "Textures/Crystals/cristal_destino_04_normal",
                UsesMultiMaterialPbr = false,
                IconResourcePath = "Textures/UI/Items/crystal_04_passado",
                GlowHex = "#C4F0FF",
                GlowR = 0.76f,
                GlowG = 0.94f,
                GlowB = 1.00f,
                EmissionStrength = 0.82f,
                SwordSocketSlotIndex = 3,
                SwordAuraBonusSummaryPt = "Ancora a memória temporal (+15% Resistência a Debuffs e Recarga)."
            },
            new DestinyCrystalDefinition
            {
                FragmentNumber = 5,
                CrystalId = "crystal_05_futuro",
                CanonicalFragmentName = "Fragmento 5/7 — Cristal do Futuro",
                ShortTitlePt = "Cristal do Futuro",
                ChapterId = "anu_05_miragem_vidro",
                WorldName = "Miragem de Vidro",
                ModelResourcePath = "Models/Crystals/cristal_destino_05",
                FallbackKharDunModelPath = "",
                AlbedoTextureResourcePath = "Textures/Crystals/cristal_destino_05_albedo",
                NormalTextureResourcePath = "Textures/Crystals/cristal_destino_05_normal",
                UsesMultiMaterialPbr = false,
                IconResourcePath = "Textures/UI/Items/crystal_05_futuro",
                GlowHex = "#AE4DFF",
                GlowR = 0.68f,
                GlowG = 0.30f,
                GlowB = 1.00f,
                EmissionStrength = 0.90f,
                SwordSocketSlotIndex = 4,
                SwordAuraBonusSummaryPt = "Prevê falhas inimigas (+10% Crítico e Penetração Mágica)."
            },
            new DestinyCrystalDefinition
            {
                FragmentNumber = 6,
                CrystalId = "crystal_06_vida",
                CanonicalFragmentName = "Fragmento 6/7 — Cristal da Vida",
                ShortTitlePt = "Cristal da Vida",
                ChapterId = "anu_06_selva_vyr",
                WorldName = "Selva de Vyr",
                ModelResourcePath = "Models/Crystals/cristal_destino_06",
                FallbackKharDunModelPath = "",
                AlbedoTextureResourcePath = "Textures/Crystals/cristal_destino_06_albedo",
                NormalTextureResourcePath = "Textures/Crystals/cristal_destino_06_normal",
                UsesMultiMaterialPbr = false,
                IconResourcePath = "Textures/UI/Items/crystal_06_vida",
                GlowHex = "#33F27A",
                GlowR = 0.20f,
                GlowG = 0.95f,
                GlowB = 0.48f,
                EmissionStrength = 0.85f,
                SwordSocketSlotIndex = 5,
                SwordAuraBonusSummaryPt = "Pulso vital da Copa-Mãe (+10% Cura e Regeneração em Combate)."
            },
            new DestinyCrystalDefinition
            {
                FragmentNumber = 7,
                CrystalId = "crystal_07_polaridade",
                CanonicalFragmentName = "Fragmentos 7A & 7B (7/7) — Cristais da Polaridade",
                ShortTitlePt = "Cristais da Polaridade",
                ChapterId = "anu_08_eclipse_perpetuo",
                WorldName = "Santuário do Eclipse",
                ModelResourcePath = "Models/Crystals/cristal_destino_07",
                FallbackKharDunModelPath = "",
                AlbedoTextureResourcePath = "",
                NormalTextureResourcePath = "",
                UsesMultiMaterialPbr = true,
                IconResourcePath = "Textures/UI/Items/crystal_07_polaridade",
                GlowHex = "#F5B847",
                GlowR = 0.96f,
                GlowG = 0.72f,
                GlowB = 0.28f,
                EmissionStrength = 0.75f,
                SwordSocketSlotIndex = 6,
                SwordAuraBonusSummaryPt = "Unifica Luz e Sombra — Despertar Completo da Espada do Destino."
            }
        };

        public static IReadOnlyList<DestinyCrystalDefinition> All => _all;

        public static DestinyCrystalDefinition GetByNumber(int fragmentNumber)
        {
            if (fragmentNumber < 1 || fragmentNumber > _all.Length)
                return null;
            return _all[fragmentNumber - 1];
        }

        public static DestinyCrystalDefinition GetById(string crystalId)
        {
            if (string.IsNullOrWhiteSpace(crystalId))
                return null;
            for (int i = 0; i < _all.Length; i++)
            {
                if (string.Equals(_all[i].CrystalId, crystalId, StringComparison.OrdinalIgnoreCase))
                    return _all[i];
            }
            return null;
        }

        public static DestinyCrystalDefinition GetByChapterId(string chapterId)
        {
            if (string.IsNullOrWhiteSpace(chapterId))
                return null;
            for (int i = 0; i < _all.Length; i++)
            {
                if (string.Equals(_all[i].ChapterId, chapterId, StringComparison.OrdinalIgnoreCase))
                    return _all[i];
            }
            return null;
        }

        public static int GetCollectedCount(MainStoryChroniclesState state)
        {
            if (state == null) return 0;
            int byCounter = Math.Max(0, Math.Min(TotalCrystals, state.SwordFragmentsCollected));
            int byNames = state.CollectedSwordFragmentNames != null
                ? Math.Min(TotalCrystals, state.CollectedSwordFragmentNames.Count)
                : 0;
            return Math.Max(byCounter, byNames);
        }

        public static bool IsCrystalCollected(MainStoryChroniclesState state, int fragmentNumber)
        {
            if (state == null || fragmentNumber < 1 || fragmentNumber > TotalCrystals)
                return false;
            if (state.SwordFragmentsCollected >= fragmentNumber)
                return true;
            var def = GetByNumber(fragmentNumber);
            if (def != null && state.CollectedSwordFragmentNames != null)
            {
                for (int i = 0; i < state.CollectedSwordFragmentNames.Count; i++)
                {
                    if (string.Equals(state.CollectedSwordFragmentNames[i], def.CanonicalFragmentName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }
    }
}
