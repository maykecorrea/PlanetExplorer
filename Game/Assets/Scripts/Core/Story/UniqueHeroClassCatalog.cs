using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Catálogo das classes dos HERÓIS ÚNICOS (Herdeiro de ANU + os lendários canônicos da party), exibido abaixo dos 22 Arcanos
    /// na Seleção de Classe. Puro C# (sem Unity). Estas classes NÃO são escolhíveis como classe do jogador: aparecem como
    /// classes de party/companheiro, com informação ao clicar. O retrato é sempre o oficial do <see cref="CharacterPortraitCatalog"/>.
    /// </summary>
    public sealed class UniqueHeroClassEntry
    {
        public string HeroKey;          // chave estável ("kael", "valerius_korr", ...)
        public string DisplayName;      // nome do herói
        public string ClassId;          // id da classe/arquétipo ("herdeiro_anu", "grao_arquiteto_lamina", ...)
        public string ClassName;        // nome da classe (exibição)
        public string RoleTitle;        // função curta ("Tanque · Mestre da Lâmina")
        public string LegendaryId;      // id usado em MainStory.RecruitedLegendaryIds (null = linhagem do protagonista)
        public string PortraitKey;      // chave para CharacterPortraitCatalog.ResolveAssetName
        public bool IsProtagonistLine;  // Kael / Aelira
        public bool IsFemaleProtagonist;

        /// <summary>Nome do asset de retrato oficial (ex.: "char_portrait_18b24b36"), ou null se o herói não tiver arte própria.</summary>
        public string PortraitAssetName
        {
            get
            {
                string asset = CharacterPortraitCatalog.ResolveAssetName(PortraitKey);
                if (string.IsNullOrEmpty(asset) || string.Equals(asset, PortraitKey, StringComparison.OrdinalIgnoreCase)) return null;
                return asset;
            }
        }

        public string PortraitResourcePath
        {
            get
            {
                string asset = PortraitAssetName;
                return asset == null ? null : CharacterPortraitCatalog.ResourceFolder + asset;
            }
        }
    }

    public static class UniqueHeroClassCatalog
    {
        public const string ProtagonistClassName = "Herdeiro de ANU";

        private static readonly List<UniqueHeroClassEntry> _all = new List<UniqueHeroClassEntry>
        {
            new UniqueHeroClassEntry { HeroKey = "kael", DisplayName = "Kael", ClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId, ClassName = ProtagonistClassName,
                RoleTitle = "Príncipe de ANU · Lâmina Soberana", LegendaryId = null, PortraitKey = "player_male_default", IsProtagonistLine = true },
            new UniqueHeroClassEntry { HeroKey = "aelira", DisplayName = "Aelira", ClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId, ClassName = ProtagonistClassName,
                RoleTitle = "Princesa de ANU · Lâmina Soberana", LegendaryId = null, PortraitKey = "player_female_default", IsProtagonistLine = true, IsFemaleProtagonist = true },
            new UniqueHeroClassEntry { HeroKey = "valerius_korr", DisplayName = "Valerius Korr", ClassId = "grao_arquiteto_lamina", ClassName = "Grão-Arquiteto da Lâmina",
                RoleTitle = "Tanque · Mestre da Lâmina", LegendaryId = "grao_arquiteto_lamina", PortraitKey = "valerius_korr" },
            new UniqueHeroClassEntry { HeroKey = "angelica_solis", DisplayName = "Angelica Solis", ClassId = "paladina_solar", ClassName = "Paladina Solar",
                RoleTitle = "Curandeira · Cavaleira Sagrada", LegendaryId = "paladina_solar", PortraitKey = "angelica_solis" },
            new UniqueHeroClassEntry { HeroKey = "dante_ferros", DisplayName = "Dante Ferros", ClassId = "engenheiro_balistico", ClassName = "Engenheiro Balístico",
                RoleTitle = "Atirador de Precisão · Engenharia", LegendaryId = "engenheiro_balistico", PortraitKey = "dante_ferros" },
            new UniqueHeroClassEntry { HeroKey = "rhea_voss", DisplayName = "Rhea Voss", ClassId = "quebradora_sistemas", ClassName = "Quebradora de Sistemas",
                RoleTitle = "Explosão · Quebra de Defesas", LegendaryId = "quebradora_sistemas", PortraitKey = "rhea_voss" },
            new UniqueHeroClassEntry { HeroKey = "lucien_vey", DisplayName = "Lucien Vey", ClassId = "inquisidor_psionico", ClassName = "Inquisidor Psiônico",
                RoleTitle = "Espadachim Psiônico · Controle", LegendaryId = "inquisidor_psionico", PortraitKey = "lucien_vey" },
            new UniqueHeroClassEntry { HeroKey = "nyra_astria", DisplayName = "Nyra Astria", ClassId = "hibrida_draconica", ClassName = "Híbrida Dracônica",
                RoleTitle = "Sangue de Dragão · Dano em Área", LegendaryId = "hibrida_draconica", PortraitKey = "nyra_astria" },
            new UniqueHeroClassEntry { HeroKey = "kieran_ashvale", DisplayName = "Kieran Ashvale", ClassId = "mercenario_dimensional", ClassName = "Mercenário Dimensional",
                RoleTitle = "Guerreiro Overdrive · Dano Explosivo", LegendaryId = "mercenario_dimensional", PortraitKey = "kieran_ashvale" },
            new UniqueHeroClassEntry { HeroKey = "selene_vaelor", DisplayName = "Selene Vaelor", ClassId = "gemea_celeste", ClassName = "Gêmea Celeste",
                RoleTitle = "Maga Celeste · Suporte de Luz", LegendaryId = "gemeos_anomalia", PortraitKey = "selene_vaelor" },
            new UniqueHeroClassEntry { HeroKey = "noxian_vaelor", DisplayName = "Noxian Vaelor", ClassId = "gemeo_abissal", ClassName = "Gêmeo Abissal",
                RoleTitle = "Mago Abissal · Dano de Sombra", LegendaryId = "gemeos_anomalia", PortraitKey = "noxian_vaelor" },
            new UniqueHeroClassEntry { HeroKey = "darian_locke", DisplayName = "Darian Locke", ClassId = "corsario_estelar", ClassName = "Corsário Estelar",
                RoleTitle = "Capitão Pirata · Saque e Tiro", LegendaryId = "corsario_estelar", PortraitKey = "darian_locke" },
        };

        public static IReadOnlyList<UniqueHeroClassEntry> All => _all;

        public static UniqueHeroClassEntry Get(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            for (int i = 0; i < _all.Count; i++)
                if (string.Equals(_all[i].HeroKey, heroKey, StringComparison.OrdinalIgnoreCase)) return _all[i];
            return null;
        }

        /// <summary>Heróis sem retrato oficial próprio (precisam de arte nova; a UI mostra silhueta elegante).</summary>
        public static List<UniqueHeroClassEntry> EntriesWithoutOwnArt()
        {
            var list = new List<UniqueHeroClassEntry>();
            for (int i = 0; i < _all.Count; i++)
                if (_all[i].PortraitAssetName == null) list.Add(_all[i]);
            return list;
        }

        public static bool IsRecruited(UniqueHeroClassEntry e, ICollection<string> recruitedLegendaryIds)
        {
            if (e == null) return false;
            if (e.IsProtagonistLine) return true;
            if (recruitedLegendaryIds == null || string.IsNullOrEmpty(e.LegendaryId)) return false;
            foreach (var id in recruitedLegendaryIds)
                if (string.Equals(id, e.LegendaryId, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Linha de origem: CosmicOrigin do arquétipo lendário; Herdeiro de ANU tem texto próprio.</summary>
        public static string LoreLine(UniqueHeroClassEntry e)
        {
            if (e == null) return string.Empty;
            if (e.IsProtagonistLine)
                return "Herdeiros do trono de ANU: portadores da Lâmina Astral e do Corte Soberano, guardiões da linhagem que sustenta a Ordem das estrelas.";
            var leg = AetherChroniclesCatalog.GetLegendary(e.LegendaryId);
            if (leg != null && !string.IsNullOrWhiteSpace(leg.CosmicOrigin)) return leg.CosmicOrigin.Trim();
            return "Herói único da party.";
        }

        /// <summary>Nome do comando exclusivo (ex.: "Arte Suprema da Lâmina"); vazio para o Herdeiro de ANU.</summary>
        public static string CommandSetName(UniqueHeroClassEntry e)
        {
            var leg = e != null ? AetherChroniclesCatalog.GetLegendary(e.LegendaryId) : null;
            return leg != null && !string.IsNullOrWhiteSpace(leg.UniqueCommandSetName) ? leg.UniqueCommandSetName : string.Empty;
        }

        /// <summary>Até <paramref name="max"/> nomes de habilidades únicas do arquétipo lendário.</summary>
        public static List<string> SkillNames(UniqueHeroClassEntry e, int max)
        {
            var names = new List<string>();
            var leg = e != null ? AetherChroniclesCatalog.GetLegendary(e.LegendaryId) : null;
            if (leg == null || leg.UniqueSkills == null) return names;
            for (int i = 0; i < leg.UniqueSkills.Count && names.Count < max; i++)
                if (leg.UniqueSkills[i] != null && !string.IsNullOrWhiteSpace(leg.UniqueSkills[i].Name)) names.Add(leg.UniqueSkills[i].Name);
            return names;
        }

        /// <summary>Capítulo em que o herói entra na party ("Capítulo I — ..."), ou vazio.</summary>
        public static string RecruitChapterLabel(UniqueHeroClassEntry e)
        {
            if (e == null || string.IsNullOrEmpty(e.LegendaryId)) return string.Empty;
            var chapters = MainStoryChroniclesCatalog.Chapters;
            if (chapters == null) return string.Empty;
            for (int i = 0; i < chapters.Count; i++)
            {
                var ch = chapters[i];
                if (ch != null && string.Equals(ch.FeaturedLegendaryId, e.LegendaryId, StringComparison.OrdinalIgnoreCase))
                    return (string.IsNullOrEmpty(ch.ActLabel) ? "Capítulo " + ch.ChapterIndex : ch.ActLabel) + " — " + ch.Title;
            }
            return string.Empty;
        }
    }
}
