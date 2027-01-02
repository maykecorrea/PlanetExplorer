using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Story
{
    public enum ChronicleStageObjectiveType
    {
        ExploreOrReachTile = 0,
        HarvestOrGather = 1,
        WinTacticalBattles = 2,
        SolveChapterPuzzle = 3,
        DefeatChapterBoss = 4,
        VisitWorldPlanet = 5,
        UpgradeColonyOrShip = 6,
        WinOrbitalBattle = 7
    }

    /// <summary>
    /// Peso real das escolhas sem quebrar a espinha narrativa linear:
    /// - ShortcutAtCost: caminho mais rápido (1.0x inimigos), mas MATA o Personagem-Âncora (Memorial de ANU).
    /// - CompassionBrutalHorde: dispara Missão de Horda Brutal (2.5x–3.0x monstros + Chefe em Fúria) para SALVAR o Personagem-Âncora!
    /// - AwakenedThirdWay: exige resolver o Enigma Integrado do capítulo + combate tático 1.6x, salvando o Personagem-Âncora com maestria!
    /// </summary>
    public enum ChapterConsequenceStance
    {
        None = 0,
        ShortcutAtCost = 1,
        CompassionBrutalHorde = 2,
        AwakenedThirdWay = 3
    }

    public sealed class AnchorNpcSpec
    {
        public string AnchorNpcId;
        public string AnchorNpcName;
        public string RoleTitle;
        public string DilemmaSummary;

        // Opção 1 — Atalho (1.0x inimigos, mata o Personagem-Âncora)
        public string ShortcutOptionLabel;
        public int ShortcutBonusGold;
        public int ShortcutBonusXp;
        public int ShortcutBonusJp;
        public string FallenMemorialEpitaph;

        // Opção 2 — Provação da Compaixão (2.5x–3.0x Horda Brutal, salva o Personagem-Âncora)
        public string CompassionOptionLabel;
        public float HordeEnemyMultiplier = 2.8f;
        public int BrutalHordeExtraEnemies = 6; // Soma sobre os 3 base (Chefe + 2 guardas) => 8 a 10 inimigos na grade!
        public float EnragedBossHpMultiplier = 1.65f;
        public int EnragedBossAtkBonus = 8;
        public int CompassionBonusCrystalDust = 90;
        public string CompassionCosmeticSignature;

        // Opção 3 — Terceira Via (Requer Enigma Resolvido + 1.6x Tático, salva o Personagem-Âncora)
        public string ThirdWayOptionLabel;
        public int ThirdWayExtraEnemies = 2; // 5 inimigos táticos no total
        public int ThirdWayBonusCrystalDust = 75;
        public string ThirdWayCosmeticSignature;

        // Presença no Epílogo se salvo
        public string SavedEpilogueNote;

        // Configuração real do Chefe & Horda do capítulo
        public string ChapterBossName;
        public string ChapterBossSpeciesId = "void_beetle";
        public string HordeMinionSpeciesId = "magma_stalker";
        public int BossBaseHp = 260;
        public int EncounterBaseLevel = 3;
    }

    public sealed class ChronicleCosmeticOption
    {
        public string OptionId;
        public string Label;
        public string Category; // SwordAura, CrewRune, ShipEmblem, EpilogueMonument
        public string Description;
    }

    public sealed class ChronicleChapterDefinition
    {
        public string ChapterId;
        public int ChapterIndex; // 0 = Prólogo, 1..10 = Capítulos I..X, 11 = Epílogo
        public string ActLabel;
        public string Title;
        public string WorldName;
        public string TargetPlanetId;
        public string BoardSequenceSummary;
        public string CausalHookToNextWorld;

        // Elenco Lendário (espinha 100% linear: todos os 9 entram na ordem exata)
        public string FeaturedLegendaryId;
        public string FeaturedLegendaryName;
        public string IntroVideoSummary;

        // Os 7 Fragmentos da Espada do Destino (1..7)
        public int GrantsSwordFragmentNumber;
        public string SwordFragmentName;

        // Diálogo & Enigma Integrado
        public string SpeakerName;
        public string OpeningDialogue;
        public string PuzzleTitle;
        public string PuzzleDescription;

        // Espelho da Consciência (Profundidade Filosófica Real — Códice da Borboleta)
        public string LifeLessonTitle;
        public string LifeLessonTeaching;

        // Objetivo Linear Principal
        public string ObjectiveSummary;
        public ChronicleStageObjectiveType ObjectiveType;
        public int RequiredCount = 1;
        public int ObjectiveTileX = 4;
        public int ObjectiveTileZ = 4;

        // Evento Cosmético do Cap. II: Troca de Identidade do [Portador] ([Nome] <-> Angelica Solis)
        public bool TriggersSovereignSacrifice;

        // Dilema de Peso Real (Personagem-Âncora + Escala de Horda Brutal)
        public AnchorNpcSpec AnchorSpec;

        // Assinaturas cosméticas expressivas (não ramificam o roteiro)
        public List<ChronicleCosmeticOption> CosmeticChoices = new List<ChronicleCosmeticOption>();

        // Recompensas oficiais do Capítulo
        public int RewardGold;
        public int RewardCrystalDust;
        public int RewardXp;
        public int RewardJp;
        public string RewardItemId;
        public int RewardItemQty = 1;
        public string UnlocksArcanaClassId;
    }

    [Serializable]
    public class AnchorFateRecord
    {
        public string ChapterId;
        public string AnchorNpcId;
        public string AnchorNpcName;
        public string RoleTitle;
        public bool Survived;
        public ChapterConsequenceStance StanceUsed;
        public string NoteOrEpitaph;
    }

    [Serializable]
    public class LifeLessonRecord
    {
        public string ChapterId;
        public string LessonTitle;
        public string LessonTeaching;
        public bool AwakenedViaThirdWay;
    }

    [Serializable]
    public class MainStoryChroniclesState
    {
        public int CurrentChapterIndex;
        public int CurrentChapterProgress;
        public bool ChapterPuzzleSolved;
        public bool ChapterBossDefeated;
        public bool ChapterHordeCleared;
        public ChapterConsequenceStance SelectedChapterStance = ChapterConsequenceStance.None;

        // Progresso da Espada do Destino (0..7 Fragmentos)
        public int SwordFragmentsCollected;
        public List<string> CollectedSwordFragmentNames = new List<string>();

        // Troca Cosmética do [Portador] no Capítulo II (100% mesma história linear e inventário)
        public bool SovereignSacrificeOccurred;
        public bool PlayAsAngelicaSolisBearer;
        public string ProtagonistCustomName = "Kael";
        public bool ProtagonistIsFemale;
        public string ActiveBearerName = "Kael (Portador de ANU)";

        // Conclusão Linear Única + Monumento Cosmético no Epílogo
        public bool ChroniclesCompleted;
        public string EpilogueMonumentId = "";

        // Estatísticas de Peso Real
        public int TotalHordeEnemiesSlainInStory;
        public int CompassionTrialsCompleted;
        public int ShortcutsTaken;
        public int ThirdWayAwakenings;

        // Listas persistentes compatíveis com Unity JsonUtility
        public List<string> CompletedChapterIds = new List<string>();
        public List<string> RecruitedLegendaryIds = new List<string>();
        public List<AnchorFateRecord> SavedAnchorNpcs = new List<AnchorFateRecord>();
        public List<AnchorFateRecord> FallenAnchorMemorial = new List<AnchorFateRecord>();
        public List<LifeLessonRecord> UnlockedLifeLessons = new List<LifeLessonRecord>();
        public List<string> UnlockedCosmeticSignatures = new List<string>();
        public List<string> WatchedCrewSceneIds = new List<string>();

        public string GetBearerShortName()
        {
            if (SovereignSacrificeOccurred && PlayAsAngelicaSolisBearer)
                return "Angelica Solis";
            return string.IsNullOrWhiteSpace(ProtagonistCustomName) ? "Kael" : ProtagonistCustomName;
        }

        public string GetEffectiveBearerDisplayName()
        {
            if (SovereignSacrificeOccurred && PlayAsAngelicaSolisBearer)
                return "Angelica Solis (Portadora de ANU)";
            string name = string.IsNullOrWhiteSpace(ProtagonistCustomName) ? (ProtagonistIsFemale ? "Aelira" : "Kael") : ProtagonistCustomName;
            string honorific = ProtagonistIsFemale ? "Portadora de ANU" : "Portador de ANU";
            return $"{name} ({honorific})";
        }
    }

    /// <summary>
    /// Lógica Oficial da 1ª Missão Principal História — "Crônicas de ANU: A Espiral da Borboleta".
    /// Espinha narrativa 100% linear (Prólogo + Capítulos I–X + Epílogo único), 7 Fragmentos da Espada do Destino,
    /// recrutamento causal dos 9 Heróis Lendários, Troca Cosmética de [Portador] no Cap. II (Angelica Solis),
    /// Dilemas de Peso Real (Atalho 1.0x que mata Personagens-Âncora no Memorial vs Provação da Compaixão em Hordas Brutais
    /// de 2.5x–3.0x monstros para salvá-los vs Terceira Via via Enigma) e Espelho da Consciência (11 Lições Filosóficas).
    /// </summary>
    public static class MainStoryChroniclesCatalog
    {
        public const int TotalSwordFragments = 7;
        public const int TotalLegendaryCrew = 9;

        public static readonly List<ChronicleChapterDefinition> Chapters = new List<ChronicleChapterDefinition>
        {
            // 0 — PRÓLOGO
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_00_prologo",
                ChapterIndex = 0,
                ActLabel = "PRÓLOGO",
                Title = "A Primeira Rachadura do Casulo",
                WorldName = "Palácio Central de ANU (Colapso)",
                TargetPlanetId = "planet_terra_verde",
                BoardSequenceSummary = "00a Corredor Real → 00b Ponte de Energia → 00c Hangar da Cápsula",
                CausalHookToNextWorld = "O Rei entrega a Espada do Destino (0/7) e o Anel Dimensional; a cápsula abatida cai em Khar-Dûn.",
                SpeakerName = "Primeiro Ancião — Grande Rei de ANU",
                OpeningDialogue = "Você cresceu dentro de um casulo de ouro. O casulo acabou de quebrar. Se quiser honrar ANU, não tente colar os cacos — aprenda a voar primeiro.",
                PuzzleTitle = "A Comporta de Descompressão",
                PuzzleDescription = "Sincronize o Anel Dimensional com o capacitor do hangar para travar a viga antes da despressurização.",
                LifeLessonTitle = "O Casulo Não Quebra Para Te Destruir",
                LifeLessonTeaching = "Conforto demais te impede de descobrir que você tem asas. O casulo só racha quando você ficou grande demais para viver dentro da casca.",
                ObjectiveSummary = "Coletar 1 recurso ou colheita de emergência para abastecer a cápsula de fuga",
                ObjectiveType = ChronicleStageObjectiveType.HarvestOrGather,
                RequiredCount = 1,
                ObjectiveTileX = -2,
                ObjectiveTileZ = 0,
                RewardGold = 200,
                RewardCrystalDust = 45,
                RewardXp = 85,
                RewardJp = 85,
                RewardItemId = "pot_fury_t1",
                RewardItemQty = 2,
                UnlocksArcanaClassId = "vanguarda",
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_toren",
                    AnchorNpcName = "Aprendiz Toren",
                    RoleTitle = "Mecânico de Hangar de ANU",
                    DilemmaSummary = "Toren ficou preso sob uma viga de titânio enquanto interceptadores de Malakor invadem o hangar.",
                    ShortcutOptionLabel = "Atalho da Fuga (1.0× inimigos · +180 SOB · SACRIFICA Aprendiz Toren)",
                    ShortcutBonusGold = 180,
                    FallenMemorialEpitaph = "Aprendiz Toren — segurou o cabo de energia até o último segundo para que sua cápsula levantasse voo.",
                    CompassionOptionLabel = "Provação da Compaixão (2.5× Horda Brutal no Hangar · +45 Pó de Estrela · SALVA Toren)",
                    HordeEnemyMultiplier = 2.5f,
                    BrutalHordeExtraEnemies = 5,
                    EnragedBossHpMultiplier = 1.50f,
                    EnragedBossAtkBonus = 6,
                    CompassionBonusCrystalDust = 45,
                    CompassionCosmeticSignature = "aura_espada_runa_prateada_toren",
                    ThirdWayOptionLabel = "Terceira Via — Trava Dimensional (Requer Enigma · 1.6× Tático · SALVA Toren)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 35,
                    ThirdWayCosmeticSignature = "aura_espada_compasso_anu",
                    SavedEpilogueNote = "Aprendiz Toren lidera a construção das docas abertas do Porto Livre de ANU.",
                    ChapterBossName = "Interceptador Chefe de Malakor",
                    ChapterBossSpeciesId = "void_beetle",
                    HordeMinionSpeciesId = "crystal_crab",
                    BossBaseHp = 220,
                    EncounterBaseLevel = 2
                },
                CosmeticChoices = new List<ChronicleCosmeticOption>
                {
                    new ChronicleCosmeticOption { OptionId = "cos_prologo_aura_ouro", Label = "Brilho Solar da Linhagem na Bainha", Category = "SwordAura", Description = "Fio dourado discreto ao longo da empunhadura da Espada do Destino." },
                    new ChronicleCosmeticOption { OptionId = "cos_prologo_aura_ciano", Label = "Selo Ciano do Anel Dimensional", Category = "SwordAura", Description = "Micro-runas ciano pulsam conforme a proximidade de fragmentos." }
                }
            },

            // 1 — CAPÍTULO I
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_01_khar_dun",
                ChapterIndex = 1,
                ActLabel = "CAPÍTULO I",
                Title = "O Ferro que Aprendeu a Escutar",
                WorldName = "Khar-Dûn (Mundo de Energia Densa)",
                TargetPlanetId = "planet_khardun",
                BoardSequenceSummary = "01a Cratera da Nave → 01b Caverna dos 4 Pilares → 01c Cidade do Koor & Cidadela do Colosso",
                CausalHookToNextWorld = "Fragmento 1 (Matéria) ativa o receptor da nave e capta um Sinal Real de ANU vindo de Vael-Mora.",
                FeaturedLegendaryId = "grao_arquiteto_lamina",
                FeaturedLegendaryName = "Valerius Korr",
                IntroVideoSummary = "Valerius Korr medita no Pico da Meditação próximo à entrada da caverna e parte uma besta sombria sem abrir os olhos.",
                GrantsSwordFragmentNumber = 1,
                SwordFragmentName = "Fragmento 1/7 — Cristal da Matéria",
                SpeakerName = "Valerius Korr",
                OpeningDialogue = "Responda antes que eu abra seu peito: o que um luminoso está fazendo no meu quintal? Se quer o Cristal da Matéria, atravesse a Caverna dos 4 Pilares e prove na Cidade do Koor que sabe liderar sem gritar.",
                PuzzleTitle = "Símbolos dos Pilares",
                PuzzleDescription = "Ative os 4 pilares do anel no Cenário B (1º NE → 2º SE → 3º NW → 4º SW: C · ◇ · ^^ · C*) para materializar a Ponte de Cristal sobre o Precipício.",
                LifeLessonTitle = "Força É Dominar o Próprio Ego",
                LifeLessonTeaching = "Todo guerreiro jovem acha que força é quebrar a pedra. Só depois de quebrar os ossos ele descobre que força verdadeira é saber onde não bater.",
                ObjectiveSummary = "Vencer 1 combate em Khar-Dûn (Cratera da Nave ou Cidadela do Colosso)",
                ObjectiveType = ChronicleStageObjectiveType.WinTacticalBattles,
                RequiredCount = 1,
                ObjectiveTileX = 6,
                ObjectiveTileZ = 5,
                RewardGold = 320,
                RewardCrystalDust = 70,
                RewardXp = 130,
                RewardJp = 130,
                RewardItemId = "pot_iron_t1",
                RewardItemQty = 2,
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_mako",
                    AnchorNpcName = "Ferreiro Mako e os 12 Sucateiros",
                    RoleTitle = "Mestre Forjador da Cidade do Koor",
                    DilemmaSummary = "O Colosso Subterrâneo abre uma segunda fissura sobre o túnel onde Mako e 12 sucateiros seguram o teto da Cidade do Koor.",
                    ShortcutOptionLabel = "Atalho do Ferro Frio (1.0× inimigos · +260 SOB · SACRIFICA Ferreiro Mako)",
                    ShortcutBonusGold = 260,
                    ShortcutBonusXp = 70,
                    FallenMemorialEpitaph = "Ferreiro Mako — você venceu mais rápido, mas o silêncio da forja vazia ecoou mais alto que o monstro.",
                    CompassionOptionLabel = "Provação da Muralha (2.8× Horda Brutal · +75 Pó de Estrela · SALVA Mako e 12 civis)",
                    HordeEnemyMultiplier = 2.8f,
                    BrutalHordeExtraEnemies = 6,
                    EnragedBossHpMultiplier = 1.60f,
                    EnragedBossAtkBonus = 7,
                    CompassionBonusCrystalDust = 75,
                    CompassionCosmeticSignature = "runa_korr_muralha_prata",
                    ThirdWayOptionLabel = "Terceira Via — Silêncio do Aço (Requer Enigma · 1.6× Tático · SALVA Mako)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 60,
                    ThirdWayCosmeticSignature = "runa_korr_acustica_basalto",
                    SavedEpilogueNote = "Ferreiro Mako ensina metalurgia cooperativa de Khar-Dûn nas forjas abertas do Porto Livre.",
                    ChapterBossName = "Colosso Subterrâneo",
                    ChapterBossSpeciesId = "crystal_crab",
                    HordeMinionSpeciesId = "magma_stalker",
                    BossBaseHp = 280,
                    EncounterBaseLevel = 3
                }
            },

            // 2 — CAPÍTULO II
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_02_vael_mora",
                ChapterIndex = 2,
                ActLabel = "CAPÍTULO II",
                Title = "O Pêndulo e a Ponte",
                WorldName = "Vael-Mora (Pântano Vítreo & Submerso)",
                TargetPlanetId = "planet_oceania",
                BoardSequenceSummary = "02a Margem Espelhada → 02b Bosque de Vidro → 02c Templo Submerso do Pêndulo Quebrado",
                CausalHookToNextWorld = "Rastros químicos de enxofre nas armas inimigas abatidas em Vael-Mora revelam a fábrica em Ferrum-IX.",
                FeaturedLegendaryId = "paladina_solar",
                FeaturedLegendaryName = "Angelica Solis",
                IntroVideoSummary = "Angelica Solis pousa sobre a água ácida sem afundar, desdobra seu escudo-prisma em asas de luz e devolve sete raios solares.",
                GrantsSwordFragmentNumber = 2,
                SwordFragmentName = "Fragmento 2/7 — Cristal da Chama Solar",
                SpeakerName = "Angelica Solis",
                OpeningDialogue = "Quando você tenta congelar uma flor para ela nunca murchar, não salva a flor — só fabrica uma estátua triste. Vamos impedir Malakor de envenenar a nascente.",
                PuzzleTitle = "Os Espelhos do Tempo Refletido",
                PuzzleDescription = "Atrase o feixe solar de Angelica por 3 segundos com o Anel para fazer a luz do passado e do presente colidirem juntas na fechadura.",
                LifeLessonTitle = "Amar É Aceitar a Impermanência",
                LifeLessonTeaching = "Quem exige congelar o tempo para não sofrer transforma a vida inteira numa estátua de gelo. Honrar quem partiu é transformar a perda em ponte.",
                ObjectiveSummary = "Viajar até Oceania Prime / Vael-Mora ou resolver o Enigma dos Espelhos",
                ObjectiveType = ChronicleStageObjectiveType.VisitWorldPlanet,
                RequiredCount = 1,
                ObjectiveTileX = -6,
                ObjectiveTileZ = 7,
                TriggersSovereignSacrifice = true,
                RewardGold = 450,
                RewardCrystalDust = 95,
                RewardXp = 185,
                RewardJp = 170,
                RewardItemId = "pot_phoenix_serum",
                RewardItemQty = 1,
                UnlocksArcanaClassId = "luminar",
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_lir",
                    AnchorNpcName = "Escudeiro Lir",
                    RoleTitle = "Guia Jovem dos Pântanos de Vael-Mora",
                    DilemmaSummary = "Durante o colapso do Templo Submerso, o jovem escudeiro Lir fica preso sob a ala inundada cercado pela Guarda Crepuscular.",
                    ShortcutOptionLabel = "Atalho da Sobrevivência (1.0× inimigos · +220 SOB · SACRIFICA Escudeiro Lir)",
                    ShortcutBonusGold = 220,
                    FallenMemorialEpitaph = "Escudeiro Lir — guiou Angelica pelos pântanos de vidro e desapareceu sob a maré prateada.",
                    CompassionOptionLabel = "Provação da Ponte Solar (3.0× Horda Brutal · +95 Pó de Estrela · SALVA Escudeiro Lir)",
                    HordeEnemyMultiplier = 3.0f,
                    BrutalHordeExtraEnemies = 7,
                    EnragedBossHpMultiplier = 1.75f,
                    EnragedBossAtkBonus = 9,
                    CompassionBonusCrystalDust = 95,
                    CompassionCosmeticSignature = "aura_espada_chama_angelica",
                    ThirdWayOptionLabel = "Terceira Via — Refração do Pêndulo (Requer Enigma · 1.6× Tático · SALVA Lir)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 80,
                    ThirdWayCosmeticSignature = "aura_espada_prisma_duplo",
                    SavedEpilogueNote = "Escudeiro Lir tornou-se o guardião oficial do Farol Solar do Porto Livre de ANU.",
                    ChapterBossName = "Comandante da Guarda Crepuscular",
                    ChapterBossSpeciesId = "tide_weaver",
                    HordeMinionSpeciesId = "void_beetle",
                    BossBaseHp = 310,
                    EncounterBaseLevel = 4
                }
            },

            // 3 — CAPÍTULO III
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_03_ferrum_ix",
                ChapterIndex = 3,
                ActLabel = "CAPÍTULO III",
                Title = "Karma é Só Recuo de Cano",
                WorldName = "Ferrum-IX (Mundo Tóxico Industrial)",
                TargetPlanetId = "planet_ferrum",
                BoardSequenceSummary = "03a Plataforma Oxidada → 03b Cúpulas Civis → 03c Malha de Pressão → 03d Núcleo da Refinaria",
                CausalHookToNextWorld = "Dante reforma a nave e extrai do Andarilho de Cerco o sinal de telemetria apontando para Nó-Zero.",
                FeaturedLegendaryId = "engenheiro_balistico",
                FeaturedLegendaryName = "Dante Ferros",
                IntroVideoSummary = "Dante salta de um guindaste em chamas, embaralha três cartuchos elementais no ar e desarma três drones num único tiro ricocheteado.",
                GrantsSwordFragmentNumber = 3,
                SwordFragmentName = "Fragmento 3/7 — Cristal Cinético",
                SpeakerName = "Dante Ferros",
                OpeningDialogue = "Sabe o que é karma, realeza? Karma é só recuo de cano. Alguém lá em cima atirou torto, e quem desloca o ombro é quem mora embaixo.",
                PuzzleTitle = "A Malha de Pressão",
                PuzzleDescription = "Equalize os 3 manômetros da refinaria com pinos condutores de Dante, força de Korr e congelamento do Anel sem ferir os bairros civis.",
                LifeLessonTitle = "Karma É Física Moral",
                LifeLessonTeaching = "Toda pressa, lixo e indiferença que empurramos para baixo nunca desaparece — ela sempre desloca o ombro de alguém lá embaixo.",
                ObjectiveSummary = "Evoluir 1 módulo da Base para Nv.2+ ou resolver a Malha de Pressão",
                ObjectiveType = ChronicleStageObjectiveType.UpgradeColonyOrShip,
                RequiredCount = 2,
                ObjectiveTileX = -10,
                ObjectiveTileZ = 9,
                RewardGold = 520,
                RewardCrystalDust = 105,
                RewardXp = 220,
                RewardJp = 190,
                RewardItemId = "pot_crit_t1",
                RewardItemQty = 2,
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_neda",
                    AnchorNpcName = "Doutora Neda & 400 Operários",
                    RoleTitle = "Médica Chefe da Cúpula Sul",
                    DilemmaSummary = "Os dutos de ácido se rompem sobre a Cúpula Sul enquanto o Andarilho de Cerco tenta arrancar o Cristal Cinético.",
                    ShortcutOptionLabel = "Atalho da Extração Rápida (1.0× inimigos · +350 SOB · SACRIFICA Dra. Neda)",
                    ShortcutBonusGold = 350,
                    FallenMemorialEpitaph = "Doutora Neda & Cúpula Sul — a física não perdoa quem economiza no filtro dos outros.",
                    CompassionOptionLabel = "Provação Termodinâmica (2.8× Horda Brutal · +110 Pó de Estrela · SALVA Cúpula Sul)",
                    HordeEnemyMultiplier = 2.8f,
                    BrutalHordeExtraEnemies = 6,
                    EnragedBossHpMultiplier = 1.65f,
                    EnragedBossAtkBonus = 9,
                    CompassionBonusCrystalDust = 110,
                    CompassionCosmeticSignature = "nave_emblema_cupula_dourada",
                    ThirdWayOptionLabel = "Terceira Via — Bypass Cinético (Requer Enigma · 1.6× Tático · SALVA Dra. Neda)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 90,
                    ThirdWayCosmeticSignature = "nave_tubulacao_prata_ferrum",
                    SavedEpilogueNote = "Doutora Neda fundou o hospital comunitário e o laboratório de antídotos no Porto Livre de ANU.",
                    ChapterBossName = "Andarilho de Cerco de Ferrum-IX",
                    ChapterBossSpeciesId = "magma_stalker",
                    HordeMinionSpeciesId = "crystal_crab",
                    BossBaseHp = 340,
                    EncounterBaseLevel = 5
                }
            },

            // 4 — CAPÍTULO IV
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_04_no_zero",
                ChapterIndex = 4,
                ActLabel = "CAPÍTULO IV",
                Title = "Jailbreak na Nostalgia",
                WorldName = "Nó-Zero (Megaestrutura dos Loops)",
                TargetPlanetId = "planet_cristal",
                BoardSequenceSummary = "04a Praça dos 11 Minutos → 04b Avenida dos Reflexos → 04c Torre do Metrônomo Central",
                CausalHookToNextWorld = "Rhea extrai dos servidores de Nó-Zero as coordenadas do mosteiro oposto em Miragem de Vidro.",
                FeaturedLegendaryId = "quebradora_sistemas",
                FeaturedLegendaryName = "Rhea Voss",
                IntroVideoSummary = "Rhea desliza por cabos de fibra óptica como cordas de violino, dissolve quatro sentinelas com anéis harmônicos e desliga a gravidade de um quarteirão.",
                GrantsSwordFragmentNumber = 4,
                SwordFragmentName = "Fragmento 4/7 — Cristal do Passado",
                SpeakerName = "Rhea Voss",
                OpeningDialogue = "Nada é mais violento do que gente defendendo uma mentira confortável. O ontem não é casa — é só chão que ficou atrás do passo.",
                PuzzleTitle = "A Sinfonia dos Três Tempos",
                PuzzleDescription = "Alterne as frequências grave, média e aguda das três torres para atravessar a barreira de fase no milissegundo entre loops.",
                LifeLessonTitle = "Nostalgia É Gaiola Trancada Por Dentro",
                LifeLessonTeaching = "Viver preso ao ontem — seja à saudade do que passou ou à culpa do que errou — é morrer antes do coração parar. Toda prisão perfeita só funciona porque o prisioneiro tranca a porta por dentro.",
                ObjectiveSummary = "Resolver o Enigma da Sinfonia dos Três Tempos em Nó-Zero",
                ObjectiveType = ChronicleStageObjectiveType.SolveChapterPuzzle,
                RequiredCount = 1,
                ObjectiveTileX = 8,
                ObjectiveTileZ = -4,
                RewardGold = 600,
                RewardCrystalDust = 120,
                RewardXp = 260,
                RewardJp = 210,
                RewardItemId = "pot_haste_t1",
                RewardItemQty = 2,
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_solenne",
                    AnchorNpcName = "Violinista Solenne",
                    RoleTitle = "Última Mente Desperta na Praça dos Loops",
                    DilemmaSummary = "Solenne manteve as memórias reais vivas tocando fora do compasso, mas ficou presa na malha neural do Metrônomo.",
                    ShortcutOptionLabel = "Atalho do Corte Bruto (1.0× inimigos · +240 JP · SACRIFICA Solenne)",
                    ShortcutBonusJp = 240,
                    FallenMemorialEpitaph = "Violinista Solenne — seu violino calado lembra que desligar uma ilusão sem cuidado também mata quem sonha.",
                    CompassionOptionLabel = "Provação da Sinfonia Quebrada (2.8× Horda Brutal · +125 Pó de Estrela · SALVA Solenne)",
                    HordeEnemyMultiplier = 2.8f,
                    BrutalHordeExtraEnemies = 6,
                    EnragedBossHpMultiplier = 1.70f,
                    EnragedBossAtkBonus = 10,
                    CompassionBonusCrystalDust = 125,
                    CompassionCosmeticSignature = "visor_rhea_ouro_harmonico",
                    ThirdWayOptionLabel = "Terceira Via — Dissonância Cirúrgica (Requer Enigma · 1.6× Tático · SALVA Solenne)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 105,
                    ThirdWayCosmeticSignature = "visor_rhea_nota_quebrada",
                    SavedEpilogueNote = "Violinista Solenne toca a melodia de abertura de cada manhã no Porto Livre de ANU.",
                    ChapterBossName = "Sentinela do Ontem",
                    ChapterBossSpeciesId = "void_beetle",
                    HordeMinionSpeciesId = "tide_weaver",
                    BossBaseHp = 370,
                    EncounterBaseLevel = 6
                }
            },

            // 5 — CAPÍTULO V
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_05_miragem_vidro",
                ChapterIndex = 5,
                ActLabel = "CAPÍTULO V",
                Title = "O Cirurgião das Certezas",
                WorldName = "Miragem de Vidro (Oráculo Silencioso)",
                TargetPlanetId = "planet_duna",
                BoardSequenceSummary = "05a Ponte de Correntes → 05b Pátio do Tabuleiro → 05c Cripta Branca → 05d Labirinto Psíquico",
                CausalHookToNextWorld = "Lucien escuta o último vestígio do parasita psíquico e rastreia sua raiz biológica até a Selva Venenosa de Vyr.",
                FeaturedLegendaryId = "inquisidor_psionico",
                FeaturedLegendaryName = "Lucien Vey",
                IntroVideoSummary = "Lucien desliza uma única peça preta pelo tabuleiro de vidro e derruba três assassinos invisíveis antes mesmo que saltem dos telhados.",
                GrantsSwordFragmentNumber = 5,
                SwordFragmentName = "Fragmento 5/7 — Cristal do Futuro",
                SpeakerName = "Lucien Vey",
                OpeningDialogue = "Toda profecia absoluta é apenas um algoritmo escrito com vaidade. Venha comigo à cripta e vamos abrir um ponto cego no destino.",
                PuzzleTitle = "O Xadrez da Causalidade Invertida",
                PuzzleDescription = "Inverta as casas previstas pelo oráculo usando ruído de Rhea, tiros de recuo de Dante e o Anel para criar um ponto cego no determinismo.",
                LifeLessonTitle = "Ansiedade É Escravidão Ao Controle",
                LifeLessonTeaching = "Ansiedade é tentar pagar hoje o imposto de um amanhã que talvez nunca chegue. Quem exige garantias absolutas para andar vira escravo de qualquer profeta de medo.",
                ObjectiveSummary = "Derrotar o Parasita Psíquico no Labirinto ou vencer o desafio do Capítulo V",
                ObjectiveType = ChronicleStageObjectiveType.DefeatChapterBoss,
                RequiredCount = 1,
                ObjectiveTileX = -8,
                ObjectiveTileZ = -6,
                RewardGold = 700,
                RewardCrystalDust = 135,
                RewardXp = 310,
                RewardJp = 250,
                RewardItemId = "pot_arcane_t2",
                RewardItemQty = 1,
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_elien",
                    AnchorNpcName = "Noviço Cego Elien",
                    RoleTitle = "Aprendiz do Mosteiro de Vidro",
                    DilemmaSummary = "O Parasita Psíquico usa o jovem noviço Elien como hospedeiro-escudo para amplificar visões de terror.",
                    ShortcutOptionLabel = "Atalho da Cauterização (1.0× inimigos · +300 XP · SACRIFICA Noviço Elien)",
                    ShortcutBonusXp = 300,
                    FallenMemorialEpitaph = "Noviço Cego Elien — sua faixa branca no altar lembra o custo de destruir a doença junto com o doente.",
                    CompassionOptionLabel = "Provação do Ponto Cego (3.0× Horda Brutal · +140 Pó de Estrela · SALVA Elien)",
                    HordeEnemyMultiplier = 3.0f,
                    BrutalHordeExtraEnemies = 7,
                    EnragedBossHpMultiplier = 1.80f,
                    EnragedBossAtkBonus = 11,
                    CompassionBonusCrystalDust = 140,
                    CompassionCosmeticSignature = "coroa_lucien_ponto_cego",
                    ThirdWayOptionLabel = "Terceira Via — Corte Sináptico (Requer Enigma · 1.6× Tático · SALVA Elien)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 115,
                    ThirdWayCosmeticSignature = "coroa_lucien_astrolabio_livre",
                    SavedEpilogueNote = "Elien recusou o determinismo e tornou-se o historiador das escolhas livres no Porto Livre de ANU.",
                    ChapterBossName = "Parasita Psíquico da Noite Eterna",
                    ChapterBossSpeciesId = "void_beetle",
                    HordeMinionSpeciesId = "void_beetle",
                    BossBaseHp = 410,
                    EncounterBaseLevel = 7
                }
            },

            // 6 — CAPÍTULO VI
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_06_selva_vyr",
                ChapterIndex = 6,
                ActLabel = "CAPÍTULO VI",
                Title = "A Flor Dentro do Veneno",
                WorldName = "Selva Venenosa de Vyr",
                TargetPlanetId = "planet_vyr",
                BoardSequenceSummary = "06a Pântano de Esporos → 06b Raízes da Copa-Mãe → 06c Berçário Dracônico",
                CausalHookToNextWorld = "A Copa-Mãe entrega o Fragmento 6 (Vida) e Nyra sente o pulso duplo do último fragmento na Fenda dos Destroços.",
                FeaturedLegendaryId = "hibrida_draconica",
                FeaturedLegendaryName = "Nyra Astria",
                IntroVideoSummary = "Nyra rasga uma cortina de fogo químico com asas de vitral vivo, sufoca as chamas com esporos dourados e desperta raízes colossais.",
                GrantsSwordFragmentNumber = 6,
                SwordFragmentName = "Fragmento 6/7 — Cristal da Vida",
                SpeakerName = "Nyra Astria",
                OpeningDialogue = "O povo do céu acha que evoluir é ficar invencível. Mentira de quem tem medo de morrer. Aqui o cristal não é bateria de espada — é pulmão.",
                PuzzleTitle = "A Respiração da Copa-Mãe",
                PuzzleDescription = "Sincronize ventos biológicos, dutos naturais e congelamento de nuvens tóxicas para polinizar as três flores-mãe.",
                LifeLessonTitle = "A Maior Força Mora No Que É Frágil",
                LifeLessonTeaching = "A árvore rígida parte ao meio no primeiro furacão; o capim macio deita no chão e acorda inteiro de manhã. A beleza mais alta do cosmos floresce mesmo sabendo que é breve.",
                ObjectiveSummary = "Coletar 3 colheitas/esporos orgânicos na Selva de Vyr",
                ObjectiveType = ChronicleStageObjectiveType.HarvestOrGather,
                RequiredCount = 3,
                ObjectiveTileX = 5,
                ObjectiveTileZ = -8,
                RewardGold = 780,
                RewardCrystalDust = 150,
                RewardXp = 350,
                RewardJp = 270,
                RewardItemId = "pot_panacea",
                RewardItemQty = 2,
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_cria_albina",
                    AnchorNpcName = "Cria Albina da Copa-Mãe",
                    RoleTitle = "Filhote Dracônico Guardião da Selva",
                    DilemmaSummary = "A draga do Alquimista Corrompido despeja cilindros incendiários diretamente sobre o berçário das crias.",
                    ShortcutOptionLabel = "Atalho da Caçada Direta (1.0× inimigos · +450 SOB · SACRIFICA a Cria Albina)",
                    ShortcutBonusGold = 450,
                    FallenMemorialEpitaph = "Cria Albina de Vyr — asas que nunca chegaram a tocar o céu porque o cálculo veio antes do cuidado.",
                    CompassionOptionLabel = "Provação da Vida Frágil (3.0× Horda Brutal · +155 Pó de Estrela · SALVA a Cria Albina)",
                    HordeEnemyMultiplier = 3.0f,
                    BrutalHordeExtraEnemies = 7,
                    EnragedBossHpMultiplier = 1.80f,
                    EnragedBossAtkBonus = 11,
                    CompassionBonusCrystalDust = 155,
                    CompassionCosmeticSignature = "asas_nyra_veios_dourados",
                    ThirdWayOptionLabel = "Terceira Via — Esporos de Contenção (Requer Enigma · 1.6× Tático · SALVA a Cria)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 130,
                    ThirdWayCosmeticSignature = "asas_nyra_orquidea_esmeralda",
                    SavedEpilogueNote = "A Cria Albina já cresceu e sobrevoa o jardim vivo construído ao redor do Porto Livre de ANU.",
                    ChapterBossName = "Alquimista Corrompido da Ordem",
                    ChapterBossSpeciesId = "slime_sprout",
                    HordeMinionSpeciesId = "magma_stalker",
                    BossBaseHp = 440,
                    EncounterBaseLevel = 8
                }
            },

            // 7 — CAPÍTULO VII
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_07_fenda_destrocos",
                ChapterIndex = 7,
                ActLabel = "CAPÍTULO VII",
                Title = "O Mercenário que Esqueceu de Cobrar",
                WorldName = "Fenda dos Destroços (Cemitério Dimensional)",
                TargetPlanetId = "planet_fenda",
                BoardSequenceSummary = "07a Convés Invadido → 07b Cemitério de Naves → 07c Passarela sobre o Abismo",
                CausalHookToNextWorld = "Kieran escapa da emboscada com a equipe e entrega o mapa roubado do Santuário do Eclipse.",
                FeaturedLegendaryId = "mercenario_dimensional",
                FeaturedLegendaryName = "Kieran Ashvale",
                IntroVideoSummary = "Kieran rasga o ar como tecido escuro, deixa apenas o casaco vazio sob o corte de Korr e surge agachado no canhão do teto girando o mapa estelar.",
                GrantsSwordFragmentNumber = 0, // Entrega o Mapa do Santuário do Eclipse (Fragmentos 7A/7B no Cap. VIII)
                SwordFragmentName = "Chave Estelar — Mapa do Santuário do Eclipse",
                SpeakerName = "Kieran Ashvale",
                OpeningDialogue = "Malakor me pagou metade adiantado para roubar seu Anel — e acabou de decidir economizar a segunda metade esmagando nós dois juntos. Pelos próximos vinte minutos, sou seu funcionário mais leal.",
                PuzzleTitle = "Âncoras na Realidade Partida",
                PuzzleDescription = "Rasgue janelas entre Plano A e Plano B com Kieran e trave as plataformas com o Anel para religar os três faróis de salto.",
                LifeLessonTitle = "Cinismo É Medo Fantasiado de Esperteza",
                LifeLessonTeaching = "Desconfiar de tudo parece inteligência, mas só isola o coração. Estender a mão sem garantia de retorno é o único gesto capaz de desarmar quem sempre foi traído.",
                ObjectiveSummary = "Vencer 2 combates táticos na Fenda dos Destroços",
                ObjectiveType = ChronicleStageObjectiveType.WinTacticalBattles,
                RequiredCount = 2,
                ObjectiveTileX = 10,
                ObjectiveTileZ = 2,
                RewardGold = 900,
                RewardCrystalDust = 170,
                RewardXp = 410,
                RewardJp = 310,
                RewardItemId = "pot_fury_t2",
                RewardItemQty = 2,
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_vex",
                    AnchorNpcName = "Piloto-Batedora Vex",
                    RoleTitle = "Comandante de Rebocador Civil",
                    DilemmaSummary = "O Cruzador Sombrio fecha a bolha dimensional sobre a passarela externa onde o rebocador civil de Vex perdeu empuxo.",
                    ShortcutOptionLabel = "Atalho Pragmático (1.0× inimigos · +550 SOB · SACRIFICA Piloto Vex)",
                    ShortcutBonusGold = 550,
                    FallenMemorialEpitaph = "Piloto-Batedora Vex — seu sinalizador de socorro partido lembra que pragmatismo sem alma deixa gente no vácuo.",
                    CompassionOptionLabel = "Provação da Mão Estendida (2.8× Horda Brutal · +175 Pó de Estrela · SALVA Piloto Vex)",
                    HordeEnemyMultiplier = 2.8f,
                    BrutalHordeExtraEnemies = 6,
                    EnragedBossHpMultiplier = 1.75f,
                    EnragedBossAtkBonus = 12,
                    CompassionBonusCrystalDust = 175,
                    CompassionCosmeticSignature = "manto_kieran_debruns_estelares",
                    ThirdWayOptionLabel = "Terceira Via — Fenda Dupla (Requer Enigma · 1.6× Tático · SALVA Piloto Vex)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 145,
                    ThirdWayCosmeticSignature = "manto_kieran_fio_turquesa",
                    SavedEpilogueNote = "Piloto-Batedora Vex comanda o estaleiro civil de naves abertas no Porto Livre de ANU.",
                    ChapterBossName = "Comandante do Cruzador Sombrio",
                    ChapterBossSpeciesId = "void_beetle",
                    HordeMinionSpeciesId = "crystal_crab",
                    BossBaseHp = 480,
                    EncounterBaseLevel = 9
                }
            },

            // 8 — CAPÍTULO VIII
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_08_eclipse_perpetuo",
                ChapterIndex = 8,
                ActLabel = "CAPÍTULO VIII",
                Title = "A Dança do Crepúsculo",
                WorldName = "Santuário do Eclipse Perpétuo",
                TargetPlanetId = "planet_eclipse",
                BoardSequenceSummary = "08a Escadaria do Crepúsculo → 08b Ala Solar & Ala Abissal → 08c Motor da Penumbra",
                CausalHookToNextWorld = "Fragmentos 7A & 7B completam os 7 encaixes da Espada; o Anel acende a rota para ANU através do Mar de Névoa Ômega.",
                FeaturedLegendaryId = "gemeos_anomalia",
                FeaturedLegendaryName = "Selene & Noxian Vaelor",
                IntroVideoSummary = "Selene em luz líquida e Noxian em gravidade abissal tocam as palmas no degrau central sem se olhar, fundindo o céu num eclipse sereno.",
                GrantsSwordFragmentNumber = 7,
                SwordFragmentName = "Fragmentos 7A & 7B (7/7) — Cristais da Polaridade",
                SpeakerName = "Selene & Noxian Vaelor",
                OpeningDialogue = "Os heróis da Grande Expedição enlouqueceram porque tentaram vencer a escuridão fingindo que não tinham sombra dentro de si. Crie a Penumbra Estável conosco.",
                PuzzleTitle = "A Balança do Terceiro Equilíbrio",
                PuzzleDescription = "Alinhe refletores solares e âncoras abissais simultaneamente para sustentar a Penumbra Estável no altar central.",
                LifeLessonTitle = "Maturidade É Integrar Luz e Sombra",
                LifeLessonTeaching = "Luz que finge não ter sombra vira tirania; sombra sem propósito vira fome. Maturidade não é matar a própria escuridão — é integrá-la sob consciência.",
                ObjectiveSummary = "Resolver o Enigma do Terceiro Equilíbrio no Santuário do Eclipse",
                ObjectiveType = ChronicleStageObjectiveType.SolveChapterPuzzle,
                RequiredCount = 1,
                ObjectiveTileX = -10,
                ObjectiveTileZ = -9,
                RewardGold = 1050,
                RewardCrystalDust = 195,
                RewardXp = 490,
                RewardJp = 350,
                RewardItemId = "pot_aegis_t2",
                RewardItemQty = 2,
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_irma_orla",
                    AnchorNpcName = "Guardiã Cega Irmã Orla",
                    RoleTitle = "Zeladora dos Arquivos do Eclipse",
                    DilemmaSummary = "A vanguarda de elite de Malakor bombardeia o pátio externo onde a idosa Irmã Orla protege os arquivos do Santuário.",
                    ShortcutOptionLabel = "Atalho da Polaridade Pura (1.0× inimigos · +380 XP · SACRIFICA Irmã Orla)",
                    ShortcutBonusXp = 380,
                    FallenMemorialEpitaph = "Irmã Orla — caiu sob as colunas de basalto guardando a memória do equilíbrio enquanto o altar era salvo.",
                    CompassionOptionLabel = "Provação do Eclipse Inteiro (3.0× Horda Brutal · +200 Pó de Estrela · SALVA Irmã Orla)",
                    HordeEnemyMultiplier = 3.0f,
                    BrutalHordeExtraEnemies = 7,
                    EnragedBossHpMultiplier = 1.85f,
                    EnragedBossAtkBonus = 13,
                    CompassionBonusCrystalDust = 200,
                    CompassionCosmeticSignature = "espada_assinatura_prismatica_completa",
                    ThirdWayOptionLabel = "Terceira Via — Escudo de Penumbra (Requer Enigma · 1.6× Tático · SALVA Orla)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 170,
                    ThirdWayCosmeticSignature = "espada_fio_eclipse_duplo",
                    SavedEpilogueNote = "Irmã Orla abençoou a inauguração do Porto Livre e guarda a biblioteca aberta de ANU.",
                    ChapterBossName = "Vanguarda Bicéfala do Eclipse",
                    ChapterBossSpeciesId = "void_beetle",
                    HordeMinionSpeciesId = "tide_weaver",
                    BossBaseHp = 520,
                    EncounterBaseLevel = 10
                }
            },

            // 9 — CAPÍTULO IX
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_09_mar_nevoa",
                ChapterIndex = 9,
                ActLabel = "CAPÍTULO IX",
                Title = "O Vento que Ninguém Comprou",
                WorldName = "Mar de Névoa Ômega",
                TargetPlanetId = "planet_mar_nevoa",
                BoardSequenceSummary = "09a Proa da Maré-Sem-Mapa → 09b Tempestade Iônica & Encouraçado Imperial",
                CausalHookToNextWorld = "Darian Locke usa o Sextante Vivo para rasgar a tempestade iônica e conduzir todos os 10 heróis ao Coração de ANU.",
                FeaturedLegendaryId = "corsario_estelar",
                FeaturedLegendaryName = "Darian Locke",
                IntroVideoSummary = "Na proa aberta sob relâmpagos do tamanho de luas, Darian brinda ao Encouraçado inimigo e faz sua fragata derrapar num poço de gravidade.",
                GrantsSwordFragmentNumber = 0,
                SwordFragmentName = "Relíquia de Navegação — Sextante Vivo",
                SpeakerName = "Darian Locke",
                OpeningDialogue = "A fenda calma para ANU abriu à esquerda; à direita, um Encouraçado cerca três cargueiros civis. Um conquistador passaria limpo. Um navegador de verdade não deixa ninguém afogar no próprio mar.",
                PuzzleTitle = "O Sextante da Maré Gravitacional",
                PuzzleDescription = "Combine o eclipse dos gêmeos, minas de Dante e fendas de Kieran para devolver o fogo pesado do Encouraçado contra seus reatores.",
                LifeLessonTitle = "Liberdade Sem Compaixão É Egoísmo Veloz",
                LifeLessonTeaching = "De que adianta chegar primeiro ao céu se você deixou gente se afogando no caminho? Quem corre sozinho sobre o sofrimento dos outros não é livre — só está com pressa.",
                ObjectiveSummary = "Vencer 1 Batalha Orbital ou derrotar a guarnição do Encouraçado Imperial",
                ObjectiveType = ChronicleStageObjectiveType.WinOrbitalBattle,
                RequiredCount = 1,
                ObjectiveTileX = 12,
                ObjectiveTileZ = -6,
                RewardGold = 1250,
                RewardCrystalDust = 230,
                RewardXp = 580,
                RewardJp = 420,
                RewardItemId = "pot_crystal_luck",
                RewardItemQty = 2,
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_comboio_180",
                    AnchorNpcName = "Comboio de 180 Refugiados do Setor Sul",
                    RoleTitle = "Três Cargueiros Civis Desarmados",
                    DilemmaSummary = "Um Encouraçado de Malakor abre fogo contra três cargueiros civis enquanto a fenda calma para ANU ameaça fechar.",
                    ShortcutOptionLabel = "Atalho da Fenda Calma (1.0× inimigos · +900 SOB · ABANDONA os 180 Refugiados)",
                    ShortcutBonusGold = 900,
                    FallenMemorialEpitaph = "Os 180 Refugiados do Setor Sul — o silêncio do canal de rádio aberto é a cicatriz mais pesada do Memorial.",
                    CompassionOptionLabel = "Provação da Maré Inteira (3.0× Horda Brutal · +240 Pó de Estrela · SALVA os 180 Civis)",
                    HordeEnemyMultiplier = 3.0f,
                    BrutalHordeExtraEnemies = 7,
                    EnragedBossHpMultiplier = 1.85f,
                    EnragedBossAtkBonus = 14,
                    CompassionBonusCrystalDust = 240,
                    CompassionCosmeticSignature = "nave_bandeira_mare_livre",
                    ThirdWayOptionLabel = "Terceira Via — Manobra do Sextante (Requer Enigma · 1.6× Tático · SALVA o Comboio)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 200,
                    ThirdWayCosmeticSignature = "nave_velas_solares_azuis",
                    SavedEpilogueNote = "Os 180 refugiados tornaram-se os primeiros moradores e construtores das casas do Porto Livre de ANU.",
                    ChapterBossName = "Capitão do Encouraçado Imperial",
                    ChapterBossSpeciesId = "magma_stalker",
                    HordeMinionSpeciesId = "void_beetle",
                    BossBaseHp = 560,
                    EncounterBaseLevel = 11
                }
            },

            // 10 — CAPÍTULO X (CLÍMAX LINEAR ÚNICO)
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_10_coracao_anu",
                ChapterIndex = 10,
                ActLabel = "CAPÍTULO X (CLÍMAX)",
                Title = "A Borboleta no Centro do Tempo",
                WorldName = "O Coração Estilhaçado de ANU",
                TargetPlanetId = "planet_anu_core",
                BoardSequenceSummary = "10a Ruínas Flutuantes de ANU → 10b Trono da Convergência (Passado, Presente & Futuro)",
                CausalHookToNextWorld = "Todos os 10 heróis derrotam Malakor; [Portador] abre a mão renunciando ao controle absoluto e desperta a Borboleta Cósmica.",
                FeaturedLegendaryId = "hero_prince_anu",
                FeaturedLegendaryName = "Os 10 Heróis Unidos",
                IntroVideoSummary = "Atrás de [Portador] forma-se uma linha jamais vista em ANU: Valerius, Dante, Rhea, Lucien, Nyra, Kieran, Selene, Noxian e Darian erguem suas armas juntos.",
                GrantsSwordFragmentNumber = 0,
                SwordFragmentName = "Síntese Completa — O Despertar da Borboleta Cósmica",
                SpeakerName = "Arquiteto Malakor",
                OpeningDialogue = "Com os sete fragmentos, apagarei a dor, a guerra e a morte. Farei o universo perfeito e imóvel para sempre! — Responda com sua lâmina: a paz perfeita dele é só um túmulo bem iluminado.",
                PuzzleTitle = "A Síntese das Três Visões",
                PuzzleDescription = "Una Passado (Rhea/Dante/Darian), Presente (Korr/Nyra/Gêmeos) e Futuro (Lucien/Kieran) ao redor da Espada Completa.",
                LifeLessonTitle = "O Auge do Poder É Abrir a Mão",
                LifeLessonTeaching = "O teste máximo do poder não é derrotar o inimigo — é segurar nas mãos a capacidade de controlar tudo e escolher abrir os dedos para que o outro seja livre.",
                ObjectiveSummary = "Derrotar o Chefe Final: Arquiteto Malakor (3 Planos Temporais)",
                ObjectiveType = ChronicleStageObjectiveType.DefeatChapterBoss,
                RequiredCount = 1,
                ObjectiveTileX = 0,
                ObjectiveTileZ = 12,
                RewardGold = 2500,
                RewardCrystalDust = 480,
                RewardXp = 1000,
                RewardJp = 850,
                RewardItemId = "pot_supreme_anu",
                RewardItemQty = 3,
                UnlocksArcanaClassId = "nucleo_primordial",
                AnchorSpec = new AnchorNpcSpec
                {
                    AnchorNpcId = "npc_livre_arbitrio",
                    AnchorNpcName = "O Livre-Arbítrio da Galáxia",
                    RoleTitle = "Despertar do Gene Divino em Todas as Dimensões",
                    DilemmaSummary = "Malakor invoca a Maré da Estase para congelar todas as colônias vizinhas durante a batalha final.",
                    ShortcutOptionLabel = "Duelo Direto no Trono (1.0× guarda · +1200 SOB · Deixa cicatriz orbital nos setores externos)",
                    ShortcutBonusGold = 1200,
                    FallenMemorialEpitaph = "Guarnição Orbital de Contenção — segurou a maré da estase para que você chegasse mais rápido ao Trono.",
                    CompassionOptionLabel = "Síntese Total — Proteger Todos os Setores (3.0× Batalha Épica 3 Planos · +320 Pó de Estrela)",
                    HordeEnemyMultiplier = 3.0f,
                    BrutalHordeExtraEnemies = 7,
                    EnragedBossHpMultiplier = 1.85f,
                    EnragedBossAtkBonus = 15,
                    CompassionBonusCrystalDust = 320,
                    CompassionCosmeticSignature = "asas_borboleta_cosmica_plena",
                    ThirdWayOptionLabel = "Terceira Via — Convergência Serena (Requer Enigma · 1.6× Tático · Purifica Malakor sem ódio)",
                    ThirdWayExtraEnemies = 2,
                    ThirdWayBonusCrystalDust = 260,
                    ThirdWayCosmeticSignature = "espada_borboleta_transcendental",
                    SavedEpilogueNote = "O pólen luminoso da Borboleta Cósmica reacendeu o céu livre sem destruir um único setor civil.",
                    ChapterBossName = "Arquiteto Malakor — Híbrido da Noite Eterna",
                    ChapterBossSpeciesId = "void_beetle",
                    HordeMinionSpeciesId = "void_beetle",
                    BossBaseHp = 680,
                    EncounterBaseLevel = 13
                },
                CosmeticChoices = new List<ChronicleCosmeticOption>
                {
                    new ChronicleCosmeticOption { OptionId = "mon_brasao_ponte", Label = "Monumento: O Brasão da Ponte (Honra ao Sacrifício do Cap. II)", Category = "EpilogueMonument", Description = "Chama solar cruzada com a espada erguida no mirante do Porto Livre." },
                    new ChronicleCosmeticOption { OptionId = "mon_circulo_dez", Label = "Monumento: O Círculo dos Dez (Os Símbolos das 9 Raças e Ofícios)", Category = "EpilogueMonument", Description = "Anel aberto de pedra e luz celebrando a tripulação inteira." },
                    new ChronicleCosmeticOption { OptionId = "mon_flor_vyr", Label = "Monumento: A Flor de Vyr na Pedra (Beleza Frágil que Floresce)", Category = "EpilogueMonument", Description = "Uma orquídea bioluminescente de Vyr brotando no mármore antigo de ANU." }
                }
            },

            // 11 — EPÍLOGO LINEAR ÚNICO
            new ChronicleChapterDefinition
            {
                ChapterId = "anu_11_epilogo",
                ChapterIndex = 11,
                ActLabel = "EPÍLOGO",
                Title = "Sem Mapa e Sem Medo",
                WorldName = "Porto Livre de ANU",
                TargetPlanetId = "planet_porto_livre",
                BoardSequenceSummary = "Praça do Porto Livre (Vidas Salvas) · Mirante do Memorial de Pedra · Pós-Jogo das 22 Divindades",
                CausalHookToNextWorld = "O casulo ficou para trás. A viagem, finalmente, é livre.",
                SpeakerName = "Memória da Borboleta Cósmica",
                OpeningDialogue = "O antigo palácio de muros altos deu lugar a um porto aberto sem portões. Cada pessoa que você sangrou para salvar está viva lá embaixo — e o Memorial de Pedra guarda o nome de quem ficou pelo caminho.",
                LifeLessonTitle = "A Viagem Finalmente É Livre",
                LifeLessonTeaching = "Nenhuma vitória é de graça e nenhuma vida é descartável. Quando o casulo fica para trás, você não precisa mais de muros para pertencer ao universo.",
                ObjectiveSummary = "Celebrar o Porto Livre (1 ação de colheita, exploração ou combate amistoso)",
                ObjectiveType = ChronicleStageObjectiveType.WinTacticalBattles,
                RequiredCount = 1,
                ObjectiveTileX = 0,
                ObjectiveTileZ = 0,
                RewardGold = 1500,
                RewardCrystalDust = 360,
                RewardXp = 600,
                RewardJp = 600,
                RewardItemId = "pot_supreme_anu",
                RewardItemQty = 2
            }
        };

        public static ChronicleChapterDefinition GetCurrentChapter(MainStoryChroniclesState state)
        {
            if (state == null || state.ChroniclesCompleted || state.CurrentChapterIndex < 0 || state.CurrentChapterIndex >= Chapters.Count)
                return null;

            int idx = state.CurrentChapterIndex;
            if (state.CompletedChapterIds != null)
            {
                while (idx < Chapters.Count && state.CompletedChapterIds.Contains(Chapters[idx].ChapterId))
                    idx++;
            }
            if (idx >= Chapters.Count)
                return null;
            return Chapters[idx];
        }

        public static ChronicleChapterDefinition GetChapterById(string chapterId)
        {
            if (string.IsNullOrWhiteSpace(chapterId)) return null;
            for (int i = 0; i < Chapters.Count; i++)
            {
                if (string.Equals(Chapters[i].ChapterId, chapterId, StringComparison.OrdinalIgnoreCase))
                    return Chapters[i];
            }
            return null;
        }

        public static void EnsureStateLists(MainStoryChroniclesState state)
        {
            if (state == null) return;
            if (state.CollectedSwordFragmentNames == null) state.CollectedSwordFragmentNames = new List<string>();
            if (state.CompletedChapterIds == null) state.CompletedChapterIds = new List<string>();
            if (state.RecruitedLegendaryIds == null) state.RecruitedLegendaryIds = new List<string>();
            if (state.SavedAnchorNpcs == null) state.SavedAnchorNpcs = new List<AnchorFateRecord>();
            if (state.FallenAnchorMemorial == null) state.FallenAnchorMemorial = new List<AnchorFateRecord>();
            if (state.UnlockedLifeLessons == null) state.UnlockedLifeLessons = new List<LifeLessonRecord>();
            if (state.UnlockedCosmeticSignatures == null) state.UnlockedCosmeticSignatures = new List<string>();
            if (state.WatchedCrewSceneIds == null) state.WatchedCrewSceneIds = new List<string>();
            if (state.CurrentChapterIndex < 0) state.CurrentChapterIndex = 0;
        }

        /// <summary>
        /// Garante que <see cref="MainStoryChroniclesState.CurrentChapterIndex"/> avance sempre além de
        /// capítulos já presentes em <see cref="MainStoryChroniclesState.CompletedChapterIds"/> e zere os
        /// contadores transitórios ao transicionar de ato.
        /// </summary>
        public static bool AdvancePastCompletedChapters(MainStoryChroniclesState state)
        {
            if (state == null) return false;
            EnsureStateLists(state);
            bool advanced = false;

            while (state.CurrentChapterIndex < Chapters.Count &&
                   state.CompletedChapterIds.Contains(Chapters[state.CurrentChapterIndex].ChapterId))
            {
                state.CurrentChapterIndex++;
                state.CurrentChapterProgress = 0;
                state.ChapterPuzzleSolved = false;
                state.ChapterBossDefeated = false;
                state.ChapterHordeCleared = false;
                state.SelectedChapterStance = ChapterConsequenceStance.None;
                advanced = true;
            }

            if (state.CurrentChapterIndex >= Chapters.Count)
            {
                state.CurrentChapterIndex = Chapters.Count;
                if (!state.ChroniclesCompleted)
                {
                    state.ChroniclesCompleted = true;
                    advanced = true;
                }
            }
            return advanced;
        }

        private static bool RecordChapterCompletedSilently(
            MainStoryChroniclesState state,
            int chapterIndex,
            PlanetDiscover.Core.Quests.SideQuestProgressState sideQuests)
        {
            if (state == null || chapterIndex < 0 || chapterIndex >= Chapters.Count) return false;
            EnsureStateLists(state);
            var ch = Chapters[chapterIndex];
            bool changed = false;

            if (!state.CompletedChapterIds.Contains(ch.ChapterId))
            {
                state.CompletedChapterIds.Add(ch.ChapterId);
                changed = true;
            }

            if (ch.GrantsSwordFragmentNumber > 0)
            {
                if (state.SwordFragmentsCollected < ch.GrantsSwordFragmentNumber)
                {
                    state.SwordFragmentsCollected = ch.GrantsSwordFragmentNumber;
                    changed = true;
                }
                if (!string.IsNullOrEmpty(ch.SwordFragmentName) &&
                    !state.CollectedSwordFragmentNames.Contains(ch.SwordFragmentName))
                {
                    state.CollectedSwordFragmentNames.Add(ch.SwordFragmentName);
                    changed = true;
                }
            }

            if (!string.IsNullOrEmpty(ch.FeaturedLegendaryId) &&
                ch.FeaturedLegendaryId != "hero_prince_anu" &&
                !state.RecruitedLegendaryIds.Contains(ch.FeaturedLegendaryId))
            {
                state.RecruitedLegendaryIds.Add(ch.FeaturedLegendaryId);
                changed = true;
            }

            if (!string.IsNullOrEmpty(ch.LifeLessonTitle) &&
                !state.UnlockedLifeLessons.Exists(l => l != null && l.ChapterId == ch.ChapterId))
            {
                state.UnlockedLifeLessons.Add(new LifeLessonRecord
                {
                    ChapterId = ch.ChapterId,
                    LessonTitle = ch.LifeLessonTitle,
                    LessonTeaching = ch.LifeLessonTeaching,
                    AwakenedViaThirdWay = false
                });
                changed = true;
            }

            if (sideQuests != null && !string.IsNullOrEmpty(ch.UnlocksArcanaClassId))
                sideQuests.UnlockClass(ch.UnlocksArcanaClassId);

            if (AdvancePastCompletedChapters(state))
                changed = true;

            return changed;
        }

        public static string NormalizeEpilogueMonumentId(string monumentId)
        {
            if (string.IsNullOrWhiteSpace(monumentId)) return "";
            switch (monumentId.Trim().ToLowerInvariant())
            {
                case "monument_bridge_crest":
                case "mon_brasao_ponte":
                    return "mon_brasao_ponte";
                case "monument_circle_of_ten":
                case "mon_circulo_dez":
                    return "mon_circulo_dez";
                case "monument_vyr_flower":
                case "mon_flor_vyr":
                    return "mon_flor_vyr";
                default:
                    return monumentId.Trim();
            }
        }

        /// <summary>
        /// Grava de forma idempotente o destino do Personagem-Âncora (Salvo vs Memorial de ANU),
        /// a Lição do Espelho da Consciência e a assinatura cosmética do capítulo.
        /// </summary>
        public static bool RecordAnchorFateAndLesson(
            MainStoryChroniclesState state,
            int chapterIndex,
            ChapterConsequenceStance stance,
            string cosmeticSignatureOverride = null)
        {
            if (state == null || chapterIndex < 0 || chapterIndex >= Chapters.Count) return false;
            EnsureStateLists(state);
            var ch = Chapters[chapterIndex];
            bool changed = false;

            if (ch.AnchorSpec != null && stance != ChapterConsequenceStance.None)
            {
                var spec = ch.AnchorSpec;
                bool alreadySaved = state.SavedAnchorNpcs.Exists(r => r != null &&
                    (string.Equals(r.ChapterId, ch.ChapterId, StringComparison.OrdinalIgnoreCase) ||
                     (!string.IsNullOrEmpty(spec.AnchorNpcId) && string.Equals(r.AnchorNpcId, spec.AnchorNpcId, StringComparison.OrdinalIgnoreCase))));
                bool alreadyFallen = state.FallenAnchorMemorial.Exists(r => r != null &&
                    (string.Equals(r.ChapterId, ch.ChapterId, StringComparison.OrdinalIgnoreCase) ||
                     (!string.IsNullOrEmpty(spec.AnchorNpcId) && string.Equals(r.AnchorNpcId, spec.AnchorNpcId, StringComparison.OrdinalIgnoreCase))));

                if (!alreadySaved && !alreadyFallen)
                {
                    if (stance == ChapterConsequenceStance.CompassionBrutalHorde)
                    {
                        state.CompassionTrialsCompleted++;
                        string sig = !string.IsNullOrEmpty(cosmeticSignatureOverride) ? cosmeticSignatureOverride : spec.CompassionCosmeticSignature;
                        if (!string.IsNullOrEmpty(sig) && !state.UnlockedCosmeticSignatures.Contains(sig))
                            state.UnlockedCosmeticSignatures.Add(sig);
                        state.SavedAnchorNpcs.Add(new AnchorFateRecord
                        {
                            ChapterId = ch.ChapterId,
                            AnchorNpcId = spec.AnchorNpcId,
                            AnchorNpcName = spec.AnchorNpcName,
                            RoleTitle = spec.RoleTitle,
                            Survived = true,
                            StanceUsed = stance,
                            NoteOrEpitaph = spec.SavedEpilogueNote
                        });
                        changed = true;
                    }
                    else if (stance == ChapterConsequenceStance.AwakenedThirdWay)
                    {
                        state.ThirdWayAwakenings++;
                        string sig = !string.IsNullOrEmpty(cosmeticSignatureOverride) ? cosmeticSignatureOverride : spec.ThirdWayCosmeticSignature;
                        if (!string.IsNullOrEmpty(sig) && !state.UnlockedCosmeticSignatures.Contains(sig))
                            state.UnlockedCosmeticSignatures.Add(sig);
                        state.SavedAnchorNpcs.Add(new AnchorFateRecord
                        {
                            ChapterId = ch.ChapterId,
                            AnchorNpcId = spec.AnchorNpcId,
                            AnchorNpcName = spec.AnchorNpcName,
                            RoleTitle = spec.RoleTitle,
                            Survived = true,
                            StanceUsed = stance,
                            NoteOrEpitaph = spec.SavedEpilogueNote
                        });
                        changed = true;
                    }
                    else
                    {
                        state.ShortcutsTaken++;
                        state.FallenAnchorMemorial.Add(new AnchorFateRecord
                        {
                            ChapterId = ch.ChapterId,
                            AnchorNpcId = spec.AnchorNpcId,
                            AnchorNpcName = spec.AnchorNpcName,
                            RoleTitle = spec.RoleTitle,
                            Survived = false,
                            StanceUsed = ChapterConsequenceStance.ShortcutAtCost,
                            NoteOrEpitaph = spec.FallenMemorialEpitaph
                        });
                        changed = true;
                    }
                }
            }

            if (!string.IsNullOrEmpty(ch.LifeLessonTitle))
            {
                var existingLesson = state.UnlockedLifeLessons.Find(l => l != null && l.ChapterId == ch.ChapterId);
                if (existingLesson == null)
                {
                    state.UnlockedLifeLessons.Add(new LifeLessonRecord
                    {
                        ChapterId = ch.ChapterId,
                        LessonTitle = ch.LifeLessonTitle,
                        LessonTeaching = ch.LifeLessonTeaching,
                        AwakenedViaThirdWay = stance == ChapterConsequenceStance.AwakenedThirdWay
                    });
                    changed = true;
                }
                else if (stance == ChapterConsequenceStance.AwakenedThirdWay && !existingLesson.AwakenedViaThirdWay)
                {
                    existingLesson.AwakenedViaThirdWay = true;
                    changed = true;
                }
            }

            return changed;
        }

        private static ChapterConsequenceStance MapPhaseDilemmaIntToStance(int rawChoice)
        {
            switch (rawChoice)
            {
                case 1: return ChapterConsequenceStance.ShortcutAtCost;
                case 2: return ChapterConsequenceStance.CompassionBrutalHorde;
                case 3: return ChapterConsequenceStance.AwakenedThirdWay;
                default: return ChapterConsequenceStance.None;
            }
        }

        /// <summary>
        /// Motor único de sincronização cronológica da campanha no backend:
        /// conecta Prólogo → Capítulos I–X → Epílogo em sequência estrita e auto-repara saves
        /// legados cujo <see cref="MainStoryChroniclesState.CurrentChapterIndex"/> havia travado.
        /// </summary>
        public static bool SynchronizeChronologicalProgress(
            MainStoryChroniclesState mainStory,
            PlayerJourneyProgressState journey,
            Chapter01TrilogyProgressState trilogy,
            KharDunCenarioCBossDilemmaState cenarioCDilemma = null,
            PlanetDiscover.Core.VaelMora.VaelMoraProgress vaelMora = null,
            PlanetDiscover.Core.Quests.SideQuestProgressState sideQuests = null,
            PlanetDiscover.Core.FerrumIX.FerrumIXProgress ferrumIX = null,
            PlanetDiscover.Core.NoZero.NoZeroProgress noZero = null,
            PlanetDiscover.Core.MiragemDeVidro.MiragemProgress miragem = null,
            PlanetDiscover.Core.SelvaVyr.SelvaVyrProgress selvaVyr = null,
            PlanetDiscover.Core.FendaDestrocos.FendaDestrocosProgress fenda = null,
            PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoProgress eclipse = null,
            PlanetDiscover.Core.MarDeNevoa.MarDeNevoaProgress marDeNevoa = null,
            PlanetDiscover.Core.CoracaoAnu.CoracaoAnuProgress coracaoAnu = null)
        {
            if (mainStory == null) return false;
            EnsureStateLists(mainStory);
            bool changed = false;

            // 1. Reconcilia o estado interno da Trilogia de Khar-Dûn (Fase 1)
            if (trilogy != null)
            {
                trilogy.ReconcileChronologicalState(
                    cenarioCDilemma,
                    journeyChapter01Completed: journey != null && journey.Chapter01Completed);
            }

            bool epilogueDone = (journey != null && journey.EpilogueCompleted)
                || (coracaoAnu != null && coracaoAnu.EpilogueCompleted)
                || mainStory.CompletedChapterIds.Contains("anu_11_epilogo");

            bool chapter10Done = epilogueDone
                || (journey != null && journey.Chapter10Completed)
                || (coracaoAnu != null && (coracaoAnu.Chapter10Completed || coracaoAnu.ButterflyAwakened))
                || mainStory.CompletedChapterIds.Contains("anu_10_coracao_anu");

            bool chapter09Done = chapter10Done
                || (journey != null && journey.Chapter09Completed)
                || (marDeNevoa != null && (marDeNevoa.Chapter09Completed || marDeNevoa.LivingSextantClaimed))
                || mainStory.CompletedChapterIds.Contains("anu_09_mar_nevoa");

            bool chapter08Done = chapter09Done
                || (journey != null && journey.Chapter08Completed)
                || (eclipse != null && (eclipse.Chapter08Completed || eclipse.PolarityCrystalClaimed))
                || mainStory.CompletedChapterIds.Contains("anu_08_eclipse_perpetuo");

            bool chapter07Done = chapter08Done
                || (journey != null && journey.Chapter07Completed)
                || (fenda != null && (fenda.Chapter07Completed || fenda.EclipseMapClaimed))
                || mainStory.CompletedChapterIds.Contains("anu_07_fenda_destrocos");

            bool chapter06Done = chapter07Done
                || (journey != null && journey.Chapter06Completed)
                || (selvaVyr != null && (selvaVyr.Chapter06Completed || selvaVyr.CrystalClaimed))
                || mainStory.CompletedChapterIds.Contains("anu_06_selva_vyr");

            bool chapter05Done = chapter06Done
                || (journey != null && journey.Chapter05Completed)
                || (miragem != null && (miragem.Chapter05Completed || miragem.CrystalClaimed))
                || mainStory.CompletedChapterIds.Contains("anu_05_miragem_vidro");

            bool chapter04Done = chapter05Done
                || (journey != null && journey.Chapter04Completed)
                || (noZero != null && (noZero.Chapter04Completed || noZero.CrystalClaimed))
                || mainStory.CompletedChapterIds.Contains("anu_04_no_zero");

            bool chapter03Done = chapter04Done
                || (journey != null && journey.Chapter03Completed)
                || (ferrumIX != null && (ferrumIX.Chapter03Completed || ferrumIX.KineticCrystalClaimed))
                || mainStory.CompletedChapterIds.Contains("anu_03_ferrum_ix");

            bool vaelMoraDone = chapter03Done
                || (journey != null && journey.Chapter02Completed)
                || (vaelMora != null && (vaelMora.Chapter02Completed || vaelMora.VaelDefeated))
                || mainStory.CompletedChapterIds.Contains("anu_02_vael_mora");

            bool chapter01Done = vaelMoraDone
                || (journey != null && (journey.Chapter01Completed || journey.CurrentStage >= PlayerJourneyStage.MotherShipHub))
                || (trilogy != null && trilogy.Phase1Completed)
                || mainStory.CompletedChapterIds.Contains("anu_01_khar_dun");

            bool prologueDone = chapter01Done
                || (journey != null && (journey.PrologueCompleted || journey.CurrentStage >= PlayerJourneyStage.Chapter01_KharDun))
                || (trilogy != null && (trilogy.ValeriusKorrRecruited
                    || trilogy.CenarioBCaveUnlocked
                    || trilogy.ActiveMap != Chapter01MapId.Map1_KharDunSurface
                    || (trilogy.ClearedEncounterIds != null && trilogy.ClearedEncounterIds.Count > 0)))
                || mainStory.CompletedChapterIds.Contains("anu_00_prologo");

            // 2. Avança Prólogo (0) → Capítulo I (1)
            if (prologueDone)
            {
                if (journey != null)
                {
                    journey.PrologueCompleted = true;
                    if (journey.CurrentStage < PlayerJourneyStage.Chapter01_KharDun)
                        journey.CurrentStage = PlayerJourneyStage.Chapter01_KharDun;
                }
                changed |= RecordChapterCompletedSilently(mainStory, 0, sideQuests);
            }

            // 3. Espelha progresso vivo do Capítulo I (Khar-Dûn) em MainStory
            if (trilogy != null)
            {
                if (trilogy.ValeriusKorrRecruited && !mainStory.RecruitedLegendaryIds.Contains("grao_arquiteto_lamina"))
                {
                    mainStory.RecruitedLegendaryIds.Add("grao_arquiteto_lamina");
                    changed = true;
                }
                if ((trilogy.CenarioBCrystalBridgeMaterialized || trilogy.CenarioBPillarPuzzleSolved) &&
                    mainStory.CurrentChapterIndex == 1 && !mainStory.ChapterPuzzleSolved)
                {
                    mainStory.ChapterPuzzleSolved = true;
                    changed = true;
                }
                if (trilogy.CenarioBFloatingCrystalCollected)
                {
                    var ch1 = Chapters[1];
                    if (mainStory.SwordFragmentsCollected < 1)
                    {
                        mainStory.SwordFragmentsCollected = 1;
                        changed = true;
                    }
                    if (!mainStory.CollectedSwordFragmentNames.Contains(ch1.SwordFragmentName))
                    {
                        mainStory.CollectedSwordFragmentNames.Add(ch1.SwordFragmentName);
                        changed = true;
                    }
                }
            }

            // 4. Avança Capítulo I (1) → Nave-Mãe & Capítulo II (2: Vael-Mora)
            if (chapter01Done)
            {
                if (journey != null)
                {
                    journey.PrologueCompleted = true;
                    journey.Chapter01Completed = true;
                    if (journey.CosmicAct01Completed || journey.MotherShipDiscovered || journey.Chapter02Completed)
                    {
                        journey.MotherShipUnlocked = true;
                        if (journey.CurrentStage < PlayerJourneyStage.MotherShipHub)
                            journey.CurrentStage = PlayerJourneyStage.MotherShipHub;
                    }
                }
                if (trilogy != null && !trilogy.Phase1Completed)
                {
                    trilogy.Phase1Completed = true;
                    trilogy.ReconcileChronologicalState(cenarioCDilemma, journeyChapter01Completed: true);
                    changed = true;
                }
                changed |= RecordChapterCompletedSilently(mainStory, 1, sideQuests);
            }

            // 5. Espelha progresso vivo do Capítulo II (Vael-Mora) em MainStory
            if (vaelMora != null)
            {
                if (vaelMora.AureliaRecruited && !mainStory.RecruitedLegendaryIds.Contains("paladina_solar"))
                {
                    mainStory.RecruitedLegendaryIds.Add("paladina_solar");
                    changed = true;
                }
                if (vaelMora.TempleSolved && mainStory.CurrentChapterIndex == 2 && !mainStory.ChapterPuzzleSolved)
                {
                    mainStory.ChapterPuzzleSolved = true;
                    changed = true;
                }
            }

            // 6. Avança Capítulo II (2: Vael-Mora) → Oficina do Anão & Capítulo III (3: Ferrum-IX)
            if (vaelMoraDone)
            {
                if (journey != null)
                {
                    journey.PrologueCompleted = true;
                    journey.Chapter01Completed = true;
                    journey.Chapter02Completed = true;
                    journey.MotherShipUnlocked = true;
                    journey.EnsureDwarfForgeMissionStartedAfterChapter02(
                        korrCityAbandoned: cenarioCDilemma != null && cenarioCDilemma.KorrCityAbandoned);
                    if (journey.CurrentStage < PlayerJourneyStage.MotherShipHub)
                        journey.CurrentStage = PlayerJourneyStage.MotherShipHub;
                }
                changed |= RecordChapterCompletedSilently(mainStory, 2, sideQuests);
            }

            // 6b. Espelha progresso vivo & dilemas das Fases 3–10 (Ferrum-IX .. Coração de ANU)
            if (ferrumIX != null)
            {
                if (ferrumIX.DanteRecruited && !mainStory.RecruitedLegendaryIds.Contains("engenheiro_balistico")) { mainStory.RecruitedLegendaryIds.Add("engenheiro_balistico"); changed = true; }
                if (ferrumIX.PressureGridSolved && mainStory.CurrentChapterIndex == 3 && !mainStory.ChapterPuzzleSolved) { mainStory.ChapterPuzzleSolved = true; changed = true; }
                if (ferrumIX.KargosDefeated && mainStory.CurrentChapterIndex == 3 && !mainStory.ChapterBossDefeated) { mainStory.ChapterBossDefeated = true; changed = true; }
                if (ferrumIX.DilemmaChoice != PlanetDiscover.Core.FerrumIX.FerrumIXDilemmaChoice.None)
                    changed |= RecordAnchorFateAndLesson(mainStory, 3, MapPhaseDilemmaIntToStance((int)ferrumIX.DilemmaChoice));
            }
            if (noZero != null)
            {
                if (noZero.RheaRecruited && !mainStory.RecruitedLegendaryIds.Contains("quebradora_sistemas")) { mainStory.RecruitedLegendaryIds.Add("quebradora_sistemas"); changed = true; }
                if (noZero.SymphonySolved && mainStory.CurrentChapterIndex == 4 && !mainStory.ChapterPuzzleSolved) { mainStory.ChapterPuzzleSolved = true; changed = true; }
                if (noZero.SentinelBossDefeated && mainStory.CurrentChapterIndex == 4 && !mainStory.ChapterBossDefeated) { mainStory.ChapterBossDefeated = true; changed = true; }
                if (noZero.DilemmaChoice != PlanetDiscover.Core.NoZero.NoZeroDilemmaChoice.None)
                    changed |= RecordAnchorFateAndLesson(mainStory, 4, MapPhaseDilemmaIntToStance((int)noZero.DilemmaChoice));
            }
            if (miragem != null)
            {
                if (miragem.LucienRecruited && !mainStory.RecruitedLegendaryIds.Contains("inquisidor_psionico")) { mainStory.RecruitedLegendaryIds.Add("inquisidor_psionico"); changed = true; }
                if (miragem.ChessPuzzleSolved && mainStory.CurrentChapterIndex == 5 && !mainStory.ChapterPuzzleSolved) { mainStory.ChapterPuzzleSolved = true; changed = true; }
                if (miragem.ParasiteBossDefeated && mainStory.CurrentChapterIndex == 5 && !mainStory.ChapterBossDefeated) { mainStory.ChapterBossDefeated = true; changed = true; }
                if (miragem.DilemmaChoice != PlanetDiscover.Core.MiragemDeVidro.MiragemDilemmaChoice.None)
                    changed |= RecordAnchorFateAndLesson(mainStory, 5, MapPhaseDilemmaIntToStance((int)miragem.DilemmaChoice));
            }
            if (selvaVyr != null)
            {
                if (selvaVyr.NyraRecruited && !mainStory.RecruitedLegendaryIds.Contains("hibrida_draconica")) { mainStory.RecruitedLegendaryIds.Add("hibrida_draconica"); changed = true; }
                if (selvaVyr.CanopyBreathSolved && mainStory.CurrentChapterIndex == 6 && !mainStory.ChapterPuzzleSolved) { mainStory.ChapterPuzzleSolved = true; changed = true; }
                if (selvaVyr.AlchemistBossDefeated && mainStory.CurrentChapterIndex == 6 && !mainStory.ChapterBossDefeated) { mainStory.ChapterBossDefeated = true; changed = true; }
                if (selvaVyr.DilemmaChoice != PlanetDiscover.Core.SelvaVyr.SelvaVyrDilemmaChoice.None)
                    changed |= RecordAnchorFateAndLesson(mainStory, 6, MapPhaseDilemmaIntToStance((int)selvaVyr.DilemmaChoice));
            }
            if (fenda != null)
            {
                if (fenda.KieranRecruited && !mainStory.RecruitedLegendaryIds.Contains("mercenario_dimensional")) { mainStory.RecruitedLegendaryIds.Add("mercenario_dimensional"); changed = true; }
                if (fenda.RealityAnchorsSolved && mainStory.CurrentChapterIndex == 7 && !mainStory.ChapterPuzzleSolved) { mainStory.ChapterPuzzleSolved = true; changed = true; }
                if (fenda.CommanderBossDefeated && mainStory.CurrentChapterIndex == 7 && !mainStory.ChapterBossDefeated) { mainStory.ChapterBossDefeated = true; changed = true; }
                if (fenda.DilemmaChoice != PlanetDiscover.Core.FendaDestrocos.FendaDestrocosDilemmaChoice.None)
                    changed |= RecordAnchorFateAndLesson(mainStory, 7, MapPhaseDilemmaIntToStance((int)fenda.DilemmaChoice));
            }
            if (eclipse != null)
            {
                if (eclipse.TwinsRecruited && !mainStory.RecruitedLegendaryIds.Contains("gemeos_anomalia")) { mainStory.RecruitedLegendaryIds.Add("gemeos_anomalia"); changed = true; }
                if (eclipse.BalanceEnigmaSolved && mainStory.CurrentChapterIndex == 8 && !mainStory.ChapterPuzzleSolved) { mainStory.ChapterPuzzleSolved = true; changed = true; }
                if (eclipse.VanguardBossDefeated && mainStory.CurrentChapterIndex == 8 && !mainStory.ChapterBossDefeated) { mainStory.ChapterBossDefeated = true; changed = true; }
                if (eclipse.DilemmaChoice != PlanetDiscover.Core.EclipsePerpetuo.EclipsePerpetuoDilemmaChoice.None)
                    changed |= RecordAnchorFateAndLesson(mainStory, 8, MapPhaseDilemmaIntToStance((int)eclipse.DilemmaChoice));
            }
            if (marDeNevoa != null)
            {
                if (marDeNevoa.DarianRecruited && !mainStory.RecruitedLegendaryIds.Contains("corsario_estelar")) { mainStory.RecruitedLegendaryIds.Add("corsario_estelar"); changed = true; }
                if (marDeNevoa.GravitySextantSolved && mainStory.CurrentChapterIndex == 9 && !mainStory.ChapterPuzzleSolved) { mainStory.ChapterPuzzleSolved = true; changed = true; }
                if (marDeNevoa.DreadnoughtBossDefeated && mainStory.CurrentChapterIndex == 9 && !mainStory.ChapterBossDefeated) { mainStory.ChapterBossDefeated = true; changed = true; }
                if (marDeNevoa.DilemmaChoice != PlanetDiscover.Core.MarDeNevoa.MarDeNevoaDilemmaChoice.None)
                    changed |= RecordAnchorFateAndLesson(mainStory, 9, MapPhaseDilemmaIntToStance((int)marDeNevoa.DilemmaChoice));
            }
            if (coracaoAnu != null)
            {
                if (coracaoAnu.ThreeVisionsSolved && mainStory.CurrentChapterIndex == 10 && !mainStory.ChapterPuzzleSolved) { mainStory.ChapterPuzzleSolved = true; changed = true; }
                if (coracaoAnu.MalakorDefeated && mainStory.CurrentChapterIndex == 10 && !mainStory.ChapterBossDefeated) { mainStory.ChapterBossDefeated = true; changed = true; }
                if (!string.IsNullOrEmpty(coracaoAnu.EpilogueMonumentId) && string.IsNullOrEmpty(mainStory.EpilogueMonumentId))
                {
                    mainStory.EpilogueMonumentId = NormalizeEpilogueMonumentId(coracaoAnu.EpilogueMonumentId);
                    changed = true;
                }
                if (coracaoAnu.DilemmaChoice != PlanetDiscover.Core.CoracaoAnu.CoracaoAnuDilemmaChoice.None)
                    changed |= RecordAnchorFateAndLesson(mainStory, 10, MapPhaseDilemmaIntToStance((int)coracaoAnu.DilemmaChoice));
            }

            // 6c. Avança Capítulos III–XI (Ferrum-IX .. Epílogo Porto Livre)
            if (chapter03Done)
            {
                if (journey != null) { journey.Chapter03Completed = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 3, sideQuests);
            }
            if (chapter04Done)
            {
                if (journey != null) { journey.Chapter04Completed = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 4, sideQuests);
            }
            if (chapter05Done)
            {
                if (journey != null) { journey.Chapter05Completed = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 5, sideQuests);
            }
            if (chapter06Done)
            {
                if (journey != null) { journey.Chapter06Completed = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 6, sideQuests);
            }
            if (chapter07Done)
            {
                if (journey != null) { journey.Chapter07Completed = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 7, sideQuests);
            }
            if (chapter08Done)
            {
                if (journey != null) { journey.Chapter08Completed = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 8, sideQuests);
            }
            if (chapter09Done)
            {
                if (journey != null) { journey.Chapter09Completed = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 9, sideQuests);
            }
            if (chapter10Done)
            {
                if (journey != null) { journey.Chapter10Completed = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 10, sideQuests);
            }
            if (epilogueDone)
            {
                if (journey != null) { journey.EpilogueCompleted = true; journey.MotherShipUnlocked = true; }
                changed |= RecordChapterCompletedSilently(mainStory, 11, sideQuests);
                if (!mainStory.ChroniclesCompleted) { mainStory.ChroniclesCompleted = true; changed = true; }
            }

            // 7. Garante que CurrentChapterIndex nunca aponte para capítulo já concluído (Cap. III..Epílogo)
            changed |= AdvancePastCompletedChapters(mainStory);
            return changed;
        }

        public static bool RequiresBrutalHordeOrTacticalClear(MainStoryChroniclesState state, ChronicleChapterDefinition ch)
        {
            if (state == null || ch == null || ch.AnchorSpec == null) return false;
            return state.SelectedChapterStance == ChapterConsequenceStance.CompassionBrutalHorde ||
                   state.SelectedChapterStance == ChapterConsequenceStance.AwakenedThirdWay;
        }

        public static int GetExpectedEncounterEnemyCount(ChronicleChapterDefinition ch, ChapterConsequenceStance stance)
        {
            if (ch == null || ch.AnchorSpec == null) return 3;
            int baseCount = 3; // Chefe + 2 guardas
            switch (stance)
            {
                case ChapterConsequenceStance.CompassionBrutalHorde:
                    return baseCount + Math.Max(4, ch.AnchorSpec.BrutalHordeExtraEnemies);
                case ChapterConsequenceStance.AwakenedThirdWay:
                    return baseCount + Math.Max(2, ch.AnchorSpec.ThirdWayExtraEnemies);
                default:
                    return baseCount;
            }
        }

        public static (int current, int required, bool ready) GetChapterProgress(
            MainStoryChroniclesState state,
            int highestUpgradeLevel,
            IList<string> visitedPlanets)
        {
            var ch = GetCurrentChapter(state);
            if (ch == null) return (0, 0, false);

            int cur = state.CurrentChapterProgress;
            switch (ch.ObjectiveType)
            {
                case ChronicleStageObjectiveType.VisitWorldPlanet:
                    if (visitedPlanets != null && visitedPlanets.Contains(ch.TargetPlanetId))
                        cur = Math.Max(cur, 1);
                    if (state.ChapterPuzzleSolved)
                        cur = Math.Max(cur, 1);
                    break;
                case ChronicleStageObjectiveType.UpgradeColonyOrShip:
                    cur = Math.Max(cur, highestUpgradeLevel);
                    if (state.ChapterPuzzleSolved)
                        cur = Math.Max(cur, ch.RequiredCount);
                    break;
                case ChronicleStageObjectiveType.SolveChapterPuzzle:
                    if (state.ChapterPuzzleSolved) cur = Math.Max(cur, ch.RequiredCount);
                    break;
                case ChronicleStageObjectiveType.DefeatChapterBoss:
                    if (state.ChapterBossDefeated) cur = Math.Max(cur, ch.RequiredCount);
                    break;
                case ChronicleStageObjectiveType.WinOrbitalBattle:
                    if (state.ChapterBossDefeated) cur = Math.Max(cur, ch.RequiredCount);
                    break;
            }

            bool baseReady = cur >= ch.RequiredCount;

            // Regra de Peso Real: se escolheu Provação da Compaixão (Horda Brutal) ou Terceira Via,
            // precisa REALMENTE vencer o confronto escalado (ChapterHordeCleared) para salvar o Personagem-Âncora!
            if (RequiresBrutalHordeOrTacticalClear(state, ch))
            {
                bool readyWithHorde = baseReady && state.ChapterHordeCleared;
                if (state.SelectedChapterStance == ChapterConsequenceStance.AwakenedThirdWay)
                    readyWithHorde = readyWithHorde && state.ChapterPuzzleSolved;
                return (Math.Min(cur, ch.RequiredCount), ch.RequiredCount, readyWithHorde);
            }

            return (Math.Min(cur, ch.RequiredCount), ch.RequiredCount, baseReady);
        }

        public static void NotifyProgress(MainStoryChroniclesState state, ChronicleStageObjectiveType type, int amount = 1) =>
            NotifyProgress(state, type, amount, sourceChapterId: null, bossOrActId: null);

        public static void NotifyProgress(
            MainStoryChroniclesState state,
            ChronicleStageObjectiveType type,
            int amount,
            string sourceChapterId,
            string bossOrActId = null)
        {
            var ch = GetCurrentChapter(state);
            if (ch == null || amount <= 0) return;

            if (ch.ObjectiveType == type)
            {
                if (!string.IsNullOrEmpty(sourceChapterId) &&
                    !string.Equals(sourceChapterId, ch.ChapterId, StringComparison.OrdinalIgnoreCase))
                    return;
                state.CurrentChapterProgress += amount;
            }
            else if (ch.ObjectiveType == ChronicleStageObjectiveType.DefeatChapterBoss && type == ChronicleStageObjectiveType.WinTacticalBattles)
            {
                if (state.ChapterBossDefeated) state.CurrentChapterProgress = ch.RequiredCount;
            }
            else if (ch.ObjectiveType == ChronicleStageObjectiveType.WinOrbitalBattle && type == ChronicleStageObjectiveType.DefeatChapterBoss)
            {
                bool chapterMatches = string.IsNullOrEmpty(sourceChapterId)
                    ? state.ChapterBossDefeated
                    : string.Equals(sourceChapterId, ch.ChapterId, StringComparison.OrdinalIgnoreCase);
                bool bossMatches = string.IsNullOrEmpty(bossOrActId)
                    || (ch.AnchorSpec != null && string.Equals(bossOrActId, ch.AnchorSpec.ChapterBossName, StringComparison.OrdinalIgnoreCase))
                    || (ch.ChapterIndex == 9 && string.Equals(bossOrActId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act9Id, StringComparison.OrdinalIgnoreCase));
                if (chapterMatches && bossMatches)
                    state.CurrentChapterProgress += amount;
            }
            else if (ch.ChapterIndex == 11 && type == ChronicleStageObjectiveType.HarvestOrGather)
            {
                // Epílogo aceita tanto colheita/exploração quanto combate amistoso
                state.CurrentChapterProgress += amount;
            }
        }
    }
}
