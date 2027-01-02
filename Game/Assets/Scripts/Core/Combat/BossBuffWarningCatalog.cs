using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Ficha canônica de apresentação de um Chefe ou Mini-Boss para o aviso pré-combate de preparação com buffs.
    /// C# puro (zero UnityEngine, zero emojis/glifos Unicode proibidos).
    /// </summary>
    public sealed class BossBuffWarningEntry
    {
        public string BossId { get; set; }
        public int PhaseNumber { get; set; }
        public int Level { get; set; }
        public bool IsFinalBoss { get; set; }
        public string PortraitResourcePath { get; set; }

        public string NameBr { get; set; }
        public string NamePt { get; set; }
        public string NameEn { get; set; }
        public string NameFr { get; set; }
        public string NameAl { get; set; }
        public string NameCh { get; set; }
        public string NameAr { get; set; }

        public string GetDisplayName(GameLanguage lang)
        {
            string picked;
            switch (lang)
            {
                case GameLanguage.BR: picked = NameBr; break;
                case GameLanguage.PT: picked = NamePt; break;
                case GameLanguage.EN: picked = NameEn; break;
                case GameLanguage.FR: picked = NameFr; break;
                case GameLanguage.AL: picked = NameAl; break;
                case GameLanguage.CH: picked = NameCh; break;
                case GameLanguage.AR: picked = NameAr; break;
                default: picked = NameBr; break;
            }

            if (!string.IsNullOrWhiteSpace(picked)) return picked;
            if (!string.IsNullOrWhiteSpace(NameBr)) return NameBr;
            if (!string.IsNullOrWhiteSpace(NameEn)) return NameEn;
            return BossId ?? string.Empty;
        }
    }

    /// <summary>
    /// Catálogo oficial de Chefes Finais e Mini-Bosses nomeados (Fases 1 a 10) exibidos no
    /// modal de aviso de buffs pré-chefe, com nomes completos nos 7 idiomas e caminhos verificados de retrato.
    /// </summary>
    public static class BossBuffWarningCatalog
    {
        public const string ColossoSubterraneoId = "boss_colosso";
        public const string CrystalBeetleAlphaId = "monster_besouro_cristal_alfa";
        public const string ScarabGeneralId = "monster_escaravelho_general";
        public const string StoneColossusGeneralId = "monster_colosso_pedra_general";
        public const string CenarioCDeepGolemId = "Socket_MiniBoss_C_DeepGolem";
        public const string CenarioCAbyssScarabId = "Socket_MiniBoss_C_AbyssScarab";
        public const string DefaultFallbackPortraitPath = "Textures/UI/BossWarning/icon_boss_warn_skull_sigil";

        private static readonly List<BossBuffWarningEntry> Entries = new List<BossBuffWarningEntry>(53);
        private static readonly Dictionary<string, BossBuffWarningEntry> ById =
            new Dictionary<string, BossBuffWarningEntry>(StringComparer.OrdinalIgnoreCase);

        static BossBuffWarningCatalog()
        {
            RegisterAll();
        }

        public static IReadOnlyList<BossBuffWarningEntry> AllEntries => Entries;

        public static BossBuffWarningEntry Get(string bossId)
        {
            if (string.IsNullOrWhiteSpace(bossId)) return null;
            return ById.TryGetValue(bossId.Trim(), out var entry) ? entry : null;
        }

        public static BossBuffWarningEntry ResolveOrFallback(
            string bossId,
            string fallbackDisplayName = null,
            int fallbackLevel = 0,
            bool isFinalBoss = true)
        {
            var existing = Get(bossId);
            if (existing != null)
                return existing;

            string cleanId = string.IsNullOrWhiteSpace(bossId) ? "boss_unknown" : bossId.Trim();
            int safeLevel = fallbackLevel > 0 ? fallbackLevel : 0;

            if (!string.IsNullOrWhiteSpace(fallbackDisplayName))
            {
                string cleanName = fallbackDisplayName.Trim();
                return new BossBuffWarningEntry
                {
                    BossId = cleanId,
                    PhaseNumber = 0,
                    Level = safeLevel,
                    IsFinalBoss = isFinalBoss,
                    PortraitResourcePath = DefaultFallbackPortraitPath,
                    NameBr = cleanName,
                    NamePt = cleanName,
                    NameEn = cleanName,
                    NameFr = cleanName,
                    NameAl = cleanName,
                    NameCh = cleanName,
                    NameAr = cleanName
                };
            }

            if (isFinalBoss)
            {
                return new BossBuffWarningEntry
                {
                    BossId = cleanId,
                    PhaseNumber = 0,
                    Level = safeLevel,
                    IsFinalBoss = true,
                    PortraitResourcePath = DefaultFallbackPortraitPath,
                    NameBr = "Chefe da Arena",
                    NamePt = "Chefe da Arena",
                    NameEn = "Arena Boss",
                    NameFr = "Boss de l'Arène",
                    NameAl = "Arenaboss",
                    NameCh = "竞技场首领",
                    NameAr = "زعيم الساحة"
                };
            }

            return new BossBuffWarningEntry
            {
                BossId = cleanId,
                PhaseNumber = 0,
                Level = safeLevel,
                IsFinalBoss = false,
                PortraitResourcePath = DefaultFallbackPortraitPath,
                NameBr = "Subchefe da Arena",
                NamePt = "Subchefe da Arena",
                NameEn = "Arena Mini-Boss",
                NameFr = "Mini-Boss de l'Arène",
                NameAl = "Arena-Miniboss",
                NameCh = "竞技场副首领",
                NameAr = "الزعيم الفرعي للساحة"
            };
        }

        public static string ResolvePortraitPath(string bossId)
        {
            var entry = Get(bossId);
            if (entry != null && !string.IsNullOrWhiteSpace(entry.PortraitResourcePath))
                return entry.PortraitResourcePath;
            return DefaultFallbackPortraitPath;
        }

        private static void Add(
            string bossId,
            int phase,
            int level,
            bool isFinalBoss,
            string portraitPath,
            string nameBr,
            string namePt,
            string nameEn,
            string nameFr,
            string nameAl,
            string nameCh,
            string nameAr)
        {
            var entry = new BossBuffWarningEntry
            {
                BossId = bossId,
                PhaseNumber = phase,
                Level = level,
                IsFinalBoss = isFinalBoss,
                PortraitResourcePath = string.IsNullOrWhiteSpace(portraitPath)
                    ? DefaultFallbackPortraitPath
                    : portraitPath,
                NameBr = nameBr,
                NamePt = namePt,
                NameEn = nameEn,
                NameFr = nameFr,
                NameAl = nameAl,
                NameCh = nameCh,
                NameAr = nameAr
            };
            Entries.Add(entry);
            ById[bossId] = entry;
        }

        private static void RegisterAll()
        {
            // Fase 1 — Khar-Dûn (Cenário C: Chefe Final)
            Add(
                ColossoSubterraneoId, 1, MapDepthLevelRules.CenarioCBossLevel, true,
                "Textures/UI/Portraits/portrait_boss_colosso_subterraneo",
                "Colosso Subterrâneo",
                "Colosso Subterrâneo",
                "Subterranean Colossus",
                "Colosse Souterrain",
                "Unterirdischer Koloss",
                "地下巨像",
                "العملاق الجوفي");

            // Fase 1 — Khar-Dûn (Cenário C: Mini-Bosses e Generais da Caverna)
            Add(
                StoneColossusGeneralId, 1, MapDepthLevelRules.ComputeKharDunCenarioCLevel(KharDunCenarioCGridData.LegacyOffsetX + 20, KharDunCenarioCGridData.LegacyOffsetY + 17, isGeneral: true), false,
                "Textures/UI/Bestiary/monster_colosso_pedra_general",
                "General Colosso de Pedra da Crosta",
                "General Colosso de Pedra da Crosta",
                "General Crust Stone Colossus",
                "Général Colosse de Pierre de la Croûte",
                "General Krusten-Steinkoloss",
                "地壳石像巨兽将军",
                "الجنرال العملاق الحجري للقشرة");
            Add(
                ScarabGeneralId, 1, MapDepthLevelRules.ComputeKharDunCenarioCLevel(KharDunCenarioCGridData.LegacyOffsetX + 26, KharDunCenarioCGridData.LegacyOffsetY + 9, isGeneral: true), false,
                "Textures/UI/Bestiary/monster_escaravelho_general",
                "General Escaravelho Ósseo da Crosta",
                "General Escaravelho Ósseo da Crosta",
                "General Crust Bone Scarab",
                "Général Scarabée Osseux de la Croûte",
                "General Krusten-Knochenskarabäus",
                "地壳骸骨圣甲虫将军",
                "الجنرال الجعران العظمي للقشرة");
            Add(
                CenarioCDeepGolemId, 1, MapDepthLevelRules.ComputeKharDunCenarioCLevel(82, 57, isGeneral: true), false,
                "Textures/UI/Bestiary/monster_colosso_pedra_general",
                "General das Profundezas · Colosso de Pedra",
                "General das Profundezas · Colosso de Pedra",
                "General of the Depths · Stone Colossus",
                "Général des Profondeurs · Colosse de Pierre",
                "General der Tiefen · Steinkoloss",
                "深渊将军·石像巨兽",
                "جنرال الأعماق · العملاق الحجري");
            Add(
                CenarioCAbyssScarabId, 1, MapDepthLevelRules.ComputeKharDunCenarioCLevel(63, 36, isGeneral: true), false,
                "Textures/UI/Bestiary/monster_escaravelho_general",
                "General do Abismo · Escaravelho Ósseo",
                "General do Abismo · Escaravelho Ósseo",
                "Abyssal General · Bone Scarab",
                "Général des Abysses · Scarabée Osseux",
                "Abgrund-General · Knochenskarabäus",
                "深渊将军·骸骨圣甲虫",
                "جنرال الهاوية · الجعران العظمي");
            Add(
                CrystalBeetleAlphaId, 1, MapDepthLevelRules.CenarioCMaxNormalLevel + KharDunCrabRules.CrystalBeetleMiniBossLevelBonus, false,
                "Textures/UI/Bestiary/monster_besouro_cristal",
                "Besouro de Cristal Alfa",
                "Besouro de Cristal Alfa",
                "Alpha Crystal Beetle",
                "Scarabée de Cristal Alpha",
                "Alpha-Kristallkäfer",
                "阿尔法水晶甲虫",
                "خنفساء الكريستال ألفا");

            // Fase 1 — Khar-Dûn (Cenário A: 5 Mini-Bosses Estratégicos)
            Add(
                "mb_escorpiao_carmesim", 1, MapDepthLevelRules.ComputeKharDunCenarioALevel(31, 6, isMiniBoss: true), false,
                "Textures/UI/StrategicMiniBosses/Portraits/portrait_mb_escorpiao_carmesim",
                "Arconte-Escorpião Carmesim",
                "Arconte-Escorpião Carmesim",
                "Crimson Scorpion Archon",
                "Archonte-Scorpion Cramoisi",
                "Karminroter Skorpion-Archon",
                "绯红蝎执政官",
                "أركون العقرب القرمزي");
            Add(
                "mb_cerbero_ossario", 1, MapDepthLevelRules.ComputeKharDunCenarioALevel(21, 35, isMiniBoss: true), false,
                "Textures/UI/StrategicMiniBosses/Portraits/portrait_mb_cerbero_ossario",
                "Bicéfalo do Ossário",
                "Bicéfalo do Ossário",
                "Twin-Skull Ossuary Hound",
                "Molosse Bicéphale de l'Ossuaire",
                "Zweiköpfiger Beinhaus-Jagdhund",
                "骸骨双首猎犬",
                "كلب المقبرة ذو الرأسين");
            Add(
                "mb_devorador_fauces", 1, MapDepthLevelRules.ComputeKharDunCenarioALevel(43, 8, isMiniBoss: true), false,
                "Textures/UI/StrategicMiniBosses/Portraits/portrait_mb_devorador_fauces",
                "Devorador das Mil Fauces",
                "Devorador das Mil Fauces",
                "Maw-Crowned Devourer",
                "Dévoreur aux Mille Gueules",
                "Schlundgekrönter Verschlinger",
                "千颚吞噬者",
                "مفترس الألف فك");
            Add(
                "mb_cao_basalto_magma", 1, MapDepthLevelRules.ComputeKharDunCenarioALevel(39, 37, isMiniBoss: true), false,
                "Textures/UI/StrategicMiniBosses/Portraits/portrait_mb_cao_basalto_magma",
                "Mastim de Basalto Vulcânico",
                "Mastim de Basalto Vulcânico",
                "Volcanic Basalt Hellhound",
                "Molosse de Basalte Volcanique",
                "Vulkanischer Basalt-Höllenhund",
                "火山玄武冥犬",
                "كلب البازلت البركاني");
            Add(
                "khardun_general_dragao_tres_cabecas", 1, MapDepthLevelRules.CenarioAGeneralDragonLevel, false,
                "Textures/UI/StrategicMiniBosses/Portraits/portrait_khardun_general_dragao_tres_cabecas",
                "General Hidra-Dragão de 3 Cabeças",
                "General Hidra-Dragão de 3 Cabeças",
                "General Three-Headed Hydra Dragon",
                "Général Hydre-Dragon à 3 Têtes",
                "General Dreiköpfiger Hydradrache",
                "三头九头蛇龙将军",
                "الجنرال التنين الهيدرا ذو الثلاثة رؤوس");

            // Fase 2 — Vael-Mora (4 Chefes)
            Add(
                "vm_boss_tree", 2, BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraTree, BossEncounterTier.Encounter1x).Level, false,
                "Textures/UI/Portraits/portrait_boss_gigante_arvore",
                "Árvore Ancestral",
                "Árvore Ancestral",
                "Ancestral Tree",
                "Arbre Ancestral",
                "Ahnenbaum",
                "远古巨树",
                "الشجرة العريقة");
            Add(
                "vm_boss_serpent", 2, BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraSerpent, BossEncounterTier.Encounter1x).Level, false,
                "Textures/UI/Portraits/portrait_boss_serpente_cosmica",
                "Serpente Cósmica",
                "Serpente Cósmica",
                "Cosmic Serpent",
                "Serpent Cosmique",
                "Kosmische Schlange",
                "宇宙巨蛇",
                "الأفعى الكونية");
            Add(
                "vm_boss_glob", 2, BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraGlob, BossEncounterTier.Encounter1x).Level, false,
                "Textures/UI/Portraits/portrait_boss_glob_king",
                "Glob — O Grande Comedor",
                "Glob — O Grande Comedor",
                "Glob — The Great Devourer",
                "Glob — Le Grand Dévoreur",
                "Glob — Der Große Verschlinger",
                "格洛布——大吞噬者",
                "غلوب — الملتهم العظيم");
            Add(
                "vm_boss_vael", 2, BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraVael, BossEncounterTier.Encounter1x).Level, true,
                "Textures/UI/Portraits/portrait_boss_guardiao_cristal",
                "Vael — O Mestre do Tempo",
                "Vael — O Mestre do Tempo",
                "Vael — Master of Time",
                "Vael — Maître du Temps",
                "Vael — Meister der Zeit",
                "瓦埃尔——时间之主",
                "فايل — سيد الزمن");

            // Fase 3 — Ferrum-IX
            Add(
                "ferrum_miniboss_siege_walker", 3, 32, false,
                DefaultFallbackPortraitPath,
                "Andarilho de Cerco de Ferrum-IX",
                "Andarilho de Cerco de Ferrum-IX",
                "Ferrum-IX Siege Walker",
                "Marcheur de Siège de Ferrum-IX",
                "Belagerungsläufer von Ferrum-IX",
                "铁星九号攻城步行机",
                "سائر حصار فيروم-9");
            Add(
                "ferrum_boss_kargos", 3, 34, true,
                DefaultFallbackPortraitPath,
                "General Blindado Kargos",
                "General Blindado Kargos",
                "Armored General Kargos",
                "Général Blindé Kargos",
                "Gepanzerter General Kargos",
                "重装将军卡尔戈斯",
                "الجنرال المدرع كارغوس");

            // Fase 4 — Nó-Zero
            Add(
                "nozero_miniboss_abyssal_paladin", 4, 42, false,
                DefaultFallbackPortraitPath,
                "Paladino Abissal Alado",
                "Paladino Abissal Alado",
                "Winged Abyssal Paladin",
                "Paladin Abyssal Ailé",
                "Geflügelter Abgrundpaladin",
                "羽翼深渊圣骑士",
                "فارس الهاوية المجنح");
            Add(
                "nozero_boss_sentinel", 4, 44, true,
                DefaultFallbackPortraitPath,
                "Sentinela do Ontem · Prismática de Nó-Zero",
                "Sentinela do Ontem · Prismática de Nó-Zero",
                "Sentinel of Yesterday · Node-Zero Prism",
                "Sentinelle d'Hier · Prisme de Nœud-Zéro",
                "Wächterin des Gestern · Knoten-Null-Prisma",
                "昨日哨卫·零节点棱镜",
                "حارس الأمس · منشور العقدة صفر");

            // Fase 5 — Miragem de Vidro
            Add(
                "miragem_miniboss_oracle_sphinx", 5, 65, false,
                DefaultFallbackPortraitPath,
                "Esfinge de Vidro da Miragem",
                "Esfinge de Vidro da Miragem",
                "Mirage Glass Sphinx",
                "Sphinx de Verre du Mirage",
                "Gläserne Trugbild-Sphinx",
                "海市琉璃狮身兽",
                "أبو الهول الزجاجي للسراب");
            Add(
                "miragem_boss_psychic_parasite", 5, 68, true,
                DefaultFallbackPortraitPath,
                "Parasita Psíquico da Noite Eterna",
                "Parasita Psíquico da Noite Eterna",
                "Psychic Parasite of Eternal Night",
                "Parasite Psychique de la Nuit Éternelle",
                "Psychischer Parasit der Ewigen Nacht",
                "永夜心灵寄生体",
                "طفيلي الليل الأبدي النفسي");

            // Fase 6 — Selva Venenosa de Vyr
            Add(
                "vyr_miniboss_bio_sovereign", 6, 75, false,
                DefaultFallbackPortraitPath,
                "Soberana Bioluminescente de Vyr",
                "Soberana Bioluminescente de Vyr",
                "Bioluminescent Sovereign of Vyr",
                "Souveraine Bioluminescente de Vyr",
                "Biolumineszente Herrscherin von Vyr",
                "维尔荧光女皇",
                "سيدة فير المتوهجة");
            Add(
                "vyr_boss_corrupted_alchemist", 6, 78, true,
                DefaultFallbackPortraitPath,
                "Alquimista Corrompido da Ordem",
                "Alquimista Corrompido da Ordem",
                "Corrupted Order Alchemist",
                "Alchimiste Corrompu de l'Ordre",
                "Korrumpierter Alchemist des Ordens",
                "堕落圣序炼金师",
                "خيميائي النظام الفاسد");

            // Fase 7 — Fenda dos Destroços
            Add(
                "fenda_miniboss_rift_warden", 7, 81, false,
                DefaultFallbackPortraitPath,
                "Carcereiro da Fenda Partida",
                "Carcereiro da Fenda Partida",
                "Warden of the Split Rift",
                "Geôlier de la Faille Fendue",
                "Kerkermeister des Gespaltenen Risses",
                "裂隙狱卒",
                "حارس الصدع المنشطر");
            Add(
                "fenda_boss_dark_cruiser_commander", 7, 82, true,
                DefaultFallbackPortraitPath,
                "Comandante do Cruzador Sombrio",
                "Comandante do Cruzador Sombrio",
                "Dark Cruiser Commander",
                "Commandant du Croiseur Sombre",
                "Kommandant des Dunklen Kreuzers",
                "暗影巡洋舰指挥官",
                "قائد الطراد المظلم");

            // Fase 8 — Santuário do Eclipse Perpétuo
            Add(
                "eclipse_mob_09", 8, 87, false,
                DefaultFallbackPortraitPath,
                "Soberano Menor das Sombras",
                "Soberano Menor das Sombras",
                "Lesser Shadow Sovereign",
                "Souverain Mineur des Ombres",
                "Niederer Schattenherrscher",
                "暗影次席君主",
                "سيد الظلال الأصغر");
            Add(
                "eclipse_boss_bicephalous_vanguard", 8, 88, true,
                DefaultFallbackPortraitPath,
                "Vanguarda Bicéfala do Eclipse",
                "Vanguarda Bicéfala do Eclipse",
                "Bicephalous Vanguard of the Eclipse",
                "Avant-Garde Bicéphale de l'Éclipse",
                "Zweiköpfige Vorhut der Finsternis",
                "日蚀双首先锋",
                "طليعة الكسوف ذات الرأسين");

            // Fase 9 — Mar de Névoa Ômega
            Add(
                "nevoa_mob_19", 9, 91, false,
                DefaultFallbackPortraitPath,
                "Sub-Chefe · Rotor Ômega",
                "Subchefe · Rotor Ómega",
                "Mini-Boss · Omega Rotor",
                "Mini-Boss · Rotor Oméga",
                "Miniboss · Omega-Rotor",
                "副首领·欧米茄转子",
                "الزعيم الفرعي · دوار أوميغا");
            Add(
                "nevoa_mob_23", 9, 90, false,
                DefaultFallbackPortraitPath,
                "Sub-Chefe · Almirante da Névoa",
                "Subchefe · Almirante da Névoa",
                "Mini-Boss · Mist Admiral",
                "Mini-Boss · Amiral de la Brume",
                "Miniboss · Nebeladmiral",
                "副首领·迷雾上将",
                "الزعيم الفرعي · أميرال الضباب");
            Add(
                "nevoa_boss_dreadnought_captain", 9, 92, true,
                DefaultFallbackPortraitPath,
                "Capitão do Encouraçado Imperial",
                "Capitão do Encouraçado Imperial",
                "Imperial Dreadnought Captain",
                "Capitaine du Cuirassé Impérial",
                "Kapitän des Imperialen Schlachtschiffs",
                "帝国无畏舰长",
                "قبطان المدرعة الإمبراطورية");

            // Fase 10 — Coração de ANU
            Add(
                "anu_garrison_03", 10, 97, false,
                DefaultFallbackPortraitPath,
                "Sub-Chefe · Bastião Solar",
                "Subchefe · Bastião Solar",
                "Mini-Boss · Solar Bastion",
                "Mini-Boss · Bastion Solaire",
                "Miniboss · Sonnenbastion",
                "副首领·耀阳壁垒",
                "الزعيم الفرعي · الحصن الشمسي");
            Add(
                "anu_canyon_03", 10, 97, false,
                DefaultFallbackPortraitPath,
                "Sub-Chefe · Arauto da Noite",
                "Subchefe · Arauto da Noite",
                "Mini-Boss · Night Herald",
                "Mini-Boss · Héraut de la Nuit",
                "Miniboss · Herold der Nacht",
                "副首领·暗夜先驱",
                "الزعيم الفرعي · بشير الليل");
            Add(
                "anu_threshold_01", 10, 98, false,
                DefaultFallbackPortraitPath,
                "Titã Fraturado de ANU",
                "Titã Fraturado de ANU",
                "Fractured Titan of ANU",
                "Titan Fracturé d'ANU",
                "Zersplitterter Titan von ANU",
                "阿努裂骸泰坦",
                "عملاق أنو المنشطر");
            Add(
                "anu_boss_malakor", 10, 100, true,
                DefaultFallbackPortraitPath,
                "Arquiteto Malakor — Soberano do Éter Partido",
                "Arquiteto Malakor — Soberano do Éter Partido",
                "Architect Malakor — Sovereign of Shattered Aether",
                "Architecte Malakor — Souverain de l'Éther Brisé",
                "Architekt Malakor — Herrscher des Zersplitterten Äthers",
                "建筑师马拉科尔——碎裂以太之主",
                "المعماري مالاكور — سيد الأثير المحطم");

            // Drive Bosses (db_110..db_128 — Fases 3 a 10)
            Add(
                "db_110_capitao_nevoa", 9, 91, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_110_capitao_nevoa",
                "Capitão Abissal da Névoa",
                "Capitão Abissal da Névoa",
                "Abyssal Mist Captain",
                "Capitaine Abyssal de la Brume",
                "Abgrund-Nebelkapitän",
                "深渊迷雾舰长",
                "قبطان الضباب السحيق");
            Add(
                "db_111_tita_carmesim", 3, 32, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_111_tita_carmesim",
                "Titã Carmesim da Forja",
                "Titã Carmesim da Forja",
                "Crimson Forge Titan",
                "Titan Cramoisi de la Forge",
                "Karminroter Schmiedetitan",
                "绯红熔炉泰坦",
                "عملاق المسبك القرمزي");
            Add(
                "db_112_comandante_fenda", 7, 81, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_112_comandante_fenda",
                "Comandante da Fenda Sombria",
                "Comandante da Fenda Sombria",
                "Shadow Rift Commander",
                "Commandant de la Faille Sombre",
                "Kommandant des Dunklen Risses",
                "暗影裂隙指挥官",
                "قائد الصدع المظلم");
            Add(
                "db_113_vanguarda_bicefala", 8, 86, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_113_vanguarda_bicefala",
                "Vanguarda Bicéfala do Eclipse",
                "Vanguarda Bicéfala do Eclipse",
                "Bicephalous Eclipse Vanguard",
                "Avant-Garde Bicéphale de l'Éclipse",
                "Zweiköpfige Vorhut der Finsternis",
                "日蚀双首先锋",
                "طليعة الكسوف ذات الرأسين");
            Add(
                "db_114_arauto_runico", 10, 98, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_114_arauto_runico",
                "Arauto Rúnico de ANU",
                "Arauto Rúnico de ANU",
                "Runic Herald of ANU",
                "Héraut Runique d'ANU",
                "Runenherold von ANU",
                "阿努符文先驱",
                "بشير أنو الروني");
            Add(
                "db_115_senhor_draconico", 10, 97, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_115_senhor_draconico",
                "Senhor Dracônico Áureo",
                "Senhor Dracónico Áureo",
                "Gilded Draconic Lord",
                "Seigneur Draconique Doré",
                "Goldener Drachenfürst",
                "曜金龙王",
                "سيد التنانين الذهبي");
            Add(
                "db_116_lobo_astral", 8, 86, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_116_lobo_astral",
                "Lobo Astral do Eclipse",
                "Lobo Astral do Eclipse",
                "Astral Eclipse Wolf",
                "Loup Astral de l'Éclipse",
                "Astralwolf der Finsternis",
                "日蚀星界巨狼",
                "ذئب الكسوف النجمي");
            Add(
                "db_117_colosso_ametista", 5, 65, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_117_colosso_ametista",
                "Colosso de Ametista do Vazio",
                "Colosso de Ametista do Vazio",
                "Void Amethyst Colossus",
                "Colosse d'Améthyste du Néant",
                "Amethyst-Koloss der Leere",
                "虚空紫晶巨像",
                "عملاق الجمشت الفراغي");
            Add(
                "db_118_arquiteto_soberano", 10, 98, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_118_arquiteto_soberano",
                "Soberano Fraturado Malakor",
                "Soberano Fraturado Malakor",
                "Fractured Sovereign Malakor",
                "Souverain Fracturé Malakor",
                "Zersplitterter Herrscher Malakor",
                "裂骸君主马拉科尔",
                "الحاكم المنشطر مالاكور");
            Add(
                "db_119_tita_fraturado", 10, 97, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_119_tita_fraturado",
                "Titã Fraturado de ANU",
                "Titã Fraturado de ANU",
                "Fractured Titan of ANU",
                "Titan Fracturé d'ANU",
                "Zersplitterter Titan von ANU",
                "阿努裂骸泰坦",
                "عملاق أنو المنشطر");
            Add(
                "db_120_oraculo_opala", 5, 66, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_120_oraculo_opala",
                "Oráculo Psíquico de Opala",
                "Oráculo Psíquico de Opala",
                "Opal Psychic Oracle",
                "Oracle Psychique d'Opale",
                "Psychisches Opal-Orakel",
                "蛋白石心灵先知",
                "عراف الأوبال النفسي");
            Add(
                "db_121_guardiao_aureo", 4, 42, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_121_guardiao_aureo",
                "Guardião Real do Tempo",
                "Guardião Real do Tempo",
                "Royal Time Guardian",
                "Gardien Royal du Temps",
                "Königlicher Wächter der Zeit",
                "皇家时间守卫",
                "الحارس الملكي للزمن");
            Add(
                "db_122_pangolim_forja", 3, 33, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_122_pangolim_forja",
                "Pangolim Blindado da Forja",
                "Pangolim Blindado da Forja",
                "Armored Forge Pangolin",
                "Pangolin Blindé de la Forge",
                "Gepanzertes Schmiede-Schuppentier",
                "熔炉重甲穿山甲",
                "آكل النمل المدرع للمسبك");
            Add(
                "db_123_sacerdote_abissal", 9, 91, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_123_sacerdote_abissal",
                "Sacerdote Abissal da Névoa",
                "Sacerdote Abissal da Névoa",
                "Abyssal Mist Priest",
                "Prêtre Abyssal de la Brume",
                "Abgrund-Nebelpriester",
                "深渊迷雾祭司",
                "كاهن الضباب السحيق");
            Add(
                "db_124_rainha_aracnidea", 7, 81, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_124_rainha_aracnidea",
                "Rainha Aracnídea da Fenda",
                "Rainha Aracnídea da Fenda",
                "Rift Arachnid Queen",
                "Reine Arachnide de la Faille",
                "Riss-Spinnenkönigin",
                "裂隙蛛后",
                "ملكة العناكب للصدع");
            Add(
                "db_125_colosso_fornalha", 3, 33, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_125_colosso_fornalha",
                "Colosso Chifrudo da Fornalha",
                "Colosso Chifrudo da Fornalha",
                "Horned Furnace Colossus",
                "Colosse Cornu de la Fournaise",
                "Gehörnter Hochofen-Koloss",
                "巨角熔炉巨像",
                "عملاق الأتون ذو القرون");
            Add(
                "db_126_beemote_glacial", 4, 43, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_126_beemote_glacial",
                "Beemote Glacial de Nó-Zero",
                "Beemote Glacial de Nó-Zero",
                "Node-Zero Glacial Behemoth",
                "Béhémoth Glacial de Nœud-Zéro",
                "Knoten-Null-Gletscherbehemoth",
                "零节点冰川巨兽",
                "بهيموث الجليد للعقدة صفر");
            Add(
                "db_127_hidra_tri_elemental", 9, 90, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_127_hidra_tri_elemental",
                "Hidra Tri-Elemental da Névoa",
                "Hidra Tri-Elemental da Névoa",
                "Tri-Elemental Mist Hydra",
                "Hydre Tri-Élémentaire de la Brume",
                "Dreielementar-Nebelhydra",
                "迷雾三元素九头蛇",
                "هيدرا الضباب ثلاثية العناصر");
            Add(
                "db_128_senhor_draconato", 5, 67, false,
                "Textures/UI/DriveBosses/Portraits/portrait_db_128_senhor_draconato",
                "Senhor Draconato de Bronze",
                "Senhor Draconato de Bronze",
                "Bronze Dragonkin Warlord",
                "Seigneur Draconien de Bronze",
                "Bronzener Drachenblut-Kriegsherr",
                "青铜龙裔战王",
                "سيد حرب التنانين البرونزي");
        }
    }
}
