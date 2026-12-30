using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Etapas oficiais da jornada cronológica unificada em Planet Discover:
    /// Título/Login → Criação do Herói → Prólogo → Fase 1 (Khar-Dûn) → Ato 1 do Cosmos (Caça ANU-00)
    /// → Interior da Nave-Mãe (Explorar os 4 Módulos) → Planeta 2 (Vael-Mora · 2º Cristal) → Terra Nova (RTS).
    /// </summary>
    public enum PlayerJourneyStage
    {
        TitleAndLogin = 0,
        HeroCreation = 1,
        Prologue = 2,
        Chapter01_KharDun = 3,
        MotherShipHub = 4,
        ConqueredPlanetBase = 5,
        CosmicAct01 = 6
    }

    /// <summary>
    /// Etapas da missão guiada pós-Capítulo II (Vael-Mora):
    /// Falar com o Anão na Nave-Mãe -> Abrir Shopping de Itens -> Ir para a Forja e aprender como ela funciona.
    /// </summary>
    public enum DwarfForgeMissionStage
    {
        NotStarted = 0,
        TalkToDwarfOnShip = 1,
        OpenDwarfItemShop = 2,
        GoToForgeAndLearn = 3,
        Completed = 4
    }

    /// <summary>
    /// Estado persistente da jornada cronológica unificada, missão principal da Nave-Mãe ("Explorar os 4 Módulos"),
    /// descoberta progressiva do Radar/Mapa Galáctico e desbloqueio da Base Planetária / Terra Nova.
    /// </summary>
    [Serializable]
    public class PlayerJourneyProgressState
    {
        public const string Planet1KharDunId = "planet_khardun";
        public const string MotherShipRadarId = "hub_planetary_mothership";
        public const string Planet2VaelMoraId = "planet_oceania";
        public const string TerraNovaRadarId = "planet_terra_verde";
        public const string Planet3FerrumId = "planet_ferrum";
        public const string Planet4NoZeroId = "planet_cristal";
        public const string Planet5MiragemId = "planet_duna";
        public const string Planet6SelvaVyrId = "planet_vyr";
        public const string Planet7FendaId = "planet_fenda";
        public const string Planet8EclipseId = "planet_eclipse";
        public const string Planet9MarDeNevoaId = "planet_mar_nevoa";
        public const string Planet10CoracaoAnuId = "planet_anu_core";
        public const string PortoLivreRadarId = "planet_porto_livre";

        public PlayerJourneyStage CurrentStage = PlayerJourneyStage.TitleAndLogin;
        public bool HeroCreated;
        public string HeroName = "Kael";
        public bool HeroIsFemale;
        /// <summary>Id do retrato escolhido (8 hex de ICONES PERSONAGENS). Vazio = padrão da linhagem.</summary>
        public string HeroPortraitId;
        public bool PrologueCompleted;
        public bool Chapter01Completed;
        public bool Chapter02Completed;
        public bool Chapter03Completed;
        public bool Chapter04Completed;
        public bool Chapter05Completed;
        public bool Chapter06Completed;
        public bool Chapter07Completed;
        public bool Chapter08Completed;
        public bool Chapter09Completed;
        public bool Chapter10Completed;
        public bool EpilogueCompleted;
        public bool MotherShipUnlocked;
        public bool FirstPlanetConquered;
        public List<string> ConqueredPlanetIds = new List<string>();
        /// <summary>Tutorial introdutório concluído ou pulado. Anda com o save da conta e não reaparece.</summary>
        public bool GameplayTutorialFinished;
        /// <summary>True se o jogador pulou (em vez de concluir os passos). A lista de atalhos continua disponível em Configurações.</summary>
        public bool GameplayTutorialSkipped;
        /// <summary>Missão pós-2ª fase (Vael-Mora): falar com o Anão na Nave -> abrir Shopping de Itens -> ir à Forja e aprender como funciona.</summary>
        public DwarfForgeMissionStage DwarfForgeMission = DwarfForgeMissionStage.NotStarted;
        /// <summary>Tutorial da Oficina do Anão (Loja e Forja) a bordo da Nave-Mãe concluído ou pulado. Padrão false em saves legados.</summary>
        public bool ShipDwarfWorkshopTutorialCompleted;

        // ==================== PASSO 2 & ATOS INTERCALADOS: ATOS CÓSMICOS I..X ====================
        /// <summary>True após concluir o Ato 1 do Cosmos (Proteger a Nave-Mãe).</summary>
        public bool CosmicAct01Completed;
        /// <summary>True após concluir o Ato 2 do Cosmos (libera o Planeta 2: Vael-Mora).</summary>
        public bool CosmicAct02Completed;
        /// <summary>True após concluir o Ato 3 do Cosmos (libera o Planeta 3: Ferrum-IX).</summary>
        public bool CosmicAct03Completed;
        /// <summary>True após concluir o Ato 4 do Cosmos (libera o Planeta 4: Nó-Zero).</summary>
        public bool CosmicAct04Completed;
        /// <summary>True após concluir o Ato 5 do Cosmos (libera o Planeta 5: Miragem de Vidro).</summary>
        public bool CosmicAct05Completed;
        /// <summary>True após concluir o Ato 6 do Cosmos (libera o Planeta 6: Selva de Vyr).</summary>
        public bool CosmicAct06Completed;
        /// <summary>True após concluir o Ato 7 do Cosmos (libera a Fenda dos Destroços — Cap. VII).</summary>
        public bool CosmicAct07Completed;
        /// <summary>True após concluir o Ato 8 do Cosmos (libera o Santuário do Eclipse — Cap. VIII).</summary>
        public bool CosmicAct08Completed;
        /// <summary>True após concluir o Ato 9 do Cosmos (libera o Mar de Névoa Ômega — Cap. IX).</summary>
        public bool CosmicAct09Completed;
        /// <summary>True após concluir o Ato 10 do Cosmos (libera o Coração de ANU — Cap. X).</summary>
        public bool CosmicAct10Completed;
        /// <summary>True quando a Nave-Mãe foi descoberta/revelada no radar galáctico.</summary>
        public bool MotherShipDiscovered;

        // ==================== PASSO 4: MISSÃO PRINCIPAL DA NAVE-MÃE ("EXPLORAR OS 4 MÓDULOS") ====================
        /// <summary>Etapa 1/5: Falar com o Anão (Shopping) no Interior da Nave-Mãe.</summary>
        public bool MotherShipQuestTalkedToDwarf;
        /// <summary>Etapa 2/5: Clicar no Motor de Dobra da Nave-Mãe.</summary>
        public bool MotherShipQuestClickedWarpDrive;
        /// <summary>Etapa 3/5: Ir aos Dormitórios e cozinhar o 1º prato.</summary>
        public bool MotherShipQuestCookedFirstDish;
        /// <summary>Etapa 4a/5: Ir ao Hangar e clicar no Seletor de Nave.</summary>
        public bool MotherShipQuestOpenedShipSelector;
        /// <summary>Etapa 4b/5: Ir ao Hangar, clicar na Forja e equipar o 1º item da nave.</summary>
        public bool MotherShipQuestEquippedShipItem;
        /// <summary>Etapa 5/5: Ir à Ponte de Comando e sair da Nave-Mãe para iniciar o Ato II do Cosmos.</summary>
        public bool MotherShipQuestLaunchedFromBridge;

        // ==================== PASSOS 5 & 6: DESCOBERTA PROGRESSIVA NO RADAR & TERRA NOVA ====================
        /// <summary>True quando o 2º Planeta (Vael-Mora) é revelado no radar após vencer o Ato II do Cosmos.</summary>
        public bool Planet2Discovered;
        /// <summary>True quando Terra Nova é revelada no radar após concluir o Planeta 2 (2º Cristal do Destino).</summary>
        public bool TerraNovaDiscovered;
        /// <summary>True quando a missão da Batalha de Esquadrão em Terra Nova (Passo 7) foi liberada.</summary>
        public bool TerraNovaMissionUnlocked;
        /// <summary>Lista orientada a dados de corpos descobertos/revelados no radar e mapa galáctico.</summary>
        public List<string> DiscoveredRadarBodyIds = new List<string>();

        public bool IsPlanetaryBaseUnlocked => FirstPlanetConquered || (ConqueredPlanetIds != null && ConqueredPlanetIds.Count > 0);
        public bool IsDwarfForgeMissionActive => Chapter02Completed && DwarfForgeMission != DwarfForgeMissionStage.Completed;
        /// <summary>
        /// Teletransporte quântico de retorno à Nave-Mãe (botão ao lado do minimapa):
        /// disponível SOMENTE após concluir a 1ª fase (Khar-Dûn) e alcançar/desbloquear a Nave-Mãe.
        /// </summary>
        public bool IsBeamToMotherShipUnlocked => Chapter01Completed && (MotherShipUnlocked || MotherShipDiscovered);

        public bool IsCosmicAct01Pending => Chapter01Completed && !CosmicAct01Completed && !MotherShipDiscovered;
        public bool IsCosmicAct02Pending => MotherShipQuestLaunchedFromBridge && !CosmicAct02Completed && !Chapter02Completed;
        public bool IsCosmicAct03Pending => Chapter02Completed && !CosmicAct03Completed && !Chapter03Completed;
        public bool IsCosmicAct04Pending => Chapter03Completed && !CosmicAct04Completed && !Chapter04Completed;
        public bool IsCosmicAct05Pending => Chapter04Completed && !CosmicAct05Completed && !Chapter05Completed;
        public bool IsCosmicAct06Pending => Chapter05Completed && !CosmicAct06Completed && !Chapter06Completed;
        public bool IsCosmicAct07Pending => Chapter06Completed && !CosmicAct07Completed && !Chapter07Completed;
        public bool IsCosmicAct08Pending => Chapter07Completed && !CosmicAct08Completed && !Chapter08Completed;
        public bool IsCosmicAct09Pending => Chapter08Completed && !CosmicAct09Completed && !Chapter09Completed;
        public bool IsCosmicAct10Pending => Chapter09Completed && !CosmicAct10Completed && !Chapter10Completed;

        /// <summary>
        /// Retorna o Ato Cósmico pendente atual na intercalação oficial:
        /// Cap. I -> Ato I -> Nave-Mãe -> Ato II -> Cap. II -> ... -> Ato VI -> Cap. VI -> Ato VII -> Cap. VII -> ... -> Ato X -> Cap. X.
        /// </summary>
        public string GetPendingInterleavedCosmicActId()
        {
            if (IsCosmicAct01Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act1Id;
            if (IsCosmicAct02Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act2Id;
            if (IsCosmicAct03Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act3Id;
            if (IsCosmicAct04Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act4Id;
            if (IsCosmicAct05Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act5Id;
            if (IsCosmicAct06Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act6Id;
            if (IsCosmicAct07Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act7Id;
            if (IsCosmicAct08Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act8Id;
            if (IsCosmicAct09Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act9Id;
            if (IsCosmicAct10Pending) return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act10Id;
            return string.Empty;
        }

        public static string GetNextCosmicActAfterChapter(int chapterNumber)
        {
            switch (chapterNumber)
            {
                case 1: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act1Id;
                case 2: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act3Id;
                case 3: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act4Id;
                case 4: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act5Id;
                case 5: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act6Id;
                case 6: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act7Id;
                case 7: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act8Id;
                case 8: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act9Id;
                case 9: return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act10Id;
                default: return string.Empty;
            }
        }

        public static string GetRevealedPlanetIdForCosmicAct(string actId)
        {
            if (string.IsNullOrWhiteSpace(actId)) return string.Empty;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase))
                return MotherShipRadarId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act2Id, StringComparison.OrdinalIgnoreCase))
                return Planet2VaelMoraId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act3Id, StringComparison.OrdinalIgnoreCase))
                return Planet3FerrumId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act4Id, StringComparison.OrdinalIgnoreCase))
                return Planet4NoZeroId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act5Id, StringComparison.OrdinalIgnoreCase))
                return Planet5MiragemId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act6Id, StringComparison.OrdinalIgnoreCase))
                return Planet6SelvaVyrId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act7Id, StringComparison.OrdinalIgnoreCase))
                return Planet7FendaId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act8Id, StringComparison.OrdinalIgnoreCase))
                return Planet8EclipseId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act9Id, StringComparison.OrdinalIgnoreCase))
                return Planet9MarDeNevoaId;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act10Id, StringComparison.OrdinalIgnoreCase))
                return Planet10CoracaoAnuId;
            return string.Empty;
        }

        public static string GetBodyDisplayNamePt(string bodyId)
        {
            if (string.Equals(bodyId, MotherShipRadarId, StringComparison.OrdinalIgnoreCase)) return "Nave-Mãe Planetária";
            if (string.Equals(bodyId, Planet2VaelMoraId, StringComparison.OrdinalIgnoreCase)) return "Vael-Mora (Cap. II)";
            if (string.Equals(bodyId, Planet3FerrumId, StringComparison.OrdinalIgnoreCase)) return "Ferrum-IX (Cap. III)";
            if (string.Equals(bodyId, Planet4NoZeroId, StringComparison.OrdinalIgnoreCase)) return "Nó-Zero (Cap. IV)";
            if (string.Equals(bodyId, Planet5MiragemId, StringComparison.OrdinalIgnoreCase)) return "Miragem de Vidro (Cap. V)";
            if (string.Equals(bodyId, Planet6SelvaVyrId, StringComparison.OrdinalIgnoreCase)) return "Selva de Vyr (Cap. VI)";
            if (string.Equals(bodyId, Planet7FendaId, StringComparison.OrdinalIgnoreCase)) return "Fenda dos Destroços (Cap. VII)";
            if (string.Equals(bodyId, Planet8EclipseId, StringComparison.OrdinalIgnoreCase)) return "Santuário do Eclipse (Cap. VIII)";
            if (string.Equals(bodyId, Planet9MarDeNevoaId, StringComparison.OrdinalIgnoreCase)) return "Mar de Névoa Ômega (Cap. IX)";
            if (string.Equals(bodyId, Planet10CoracaoAnuId, StringComparison.OrdinalIgnoreCase)) return "Coração de ANU (Cap. X)";
            if (string.Equals(bodyId, PortoLivreRadarId, StringComparison.OrdinalIgnoreCase)) return "Porto Livre de ANU (Epílogo)";
            return bodyId ?? "";
        }

        public static string GetBodyDisplayNameEn(string bodyId)
        {
            if (string.Equals(bodyId, MotherShipRadarId, StringComparison.OrdinalIgnoreCase)) return "Planetary Mothership";
            if (string.Equals(bodyId, Planet2VaelMoraId, StringComparison.OrdinalIgnoreCase)) return "Vael-Mora (Ch. II)";
            if (string.Equals(bodyId, Planet3FerrumId, StringComparison.OrdinalIgnoreCase)) return "Ferrum-IX (Ch. III)";
            if (string.Equals(bodyId, Planet4NoZeroId, StringComparison.OrdinalIgnoreCase)) return "Node-Zero (Ch. IV)";
            if (string.Equals(bodyId, Planet5MiragemId, StringComparison.OrdinalIgnoreCase)) return "Glass Mirage (Ch. V)";
            if (string.Equals(bodyId, Planet6SelvaVyrId, StringComparison.OrdinalIgnoreCase)) return "Jungle of Vyr (Ch. VI)";
            if (string.Equals(bodyId, Planet7FendaId, StringComparison.OrdinalIgnoreCase)) return "Debris Rift (Ch. VII)";
            if (string.Equals(bodyId, Planet8EclipseId, StringComparison.OrdinalIgnoreCase)) return "Eclipse Sanctuary (Ch. VIII)";
            if (string.Equals(bodyId, Planet9MarDeNevoaId, StringComparison.OrdinalIgnoreCase)) return "Omega Mist Sea (Ch. IX)";
            if (string.Equals(bodyId, Planet10CoracaoAnuId, StringComparison.OrdinalIgnoreCase)) return "Heart of ANU (Ch. X)";
            if (string.Equals(bodyId, PortoLivreRadarId, StringComparison.OrdinalIgnoreCase)) return "Free Port of ANU (Epilogue)";
            return bodyId ?? "";
        }

        public bool MotherShipHangarStepCompleted => MotherShipQuestOpenedShipSelector && MotherShipQuestEquippedShipItem;

        public int MotherShipExploreCompletedCount
        {
            get
            {
                int count = 0;
                if (MotherShipQuestTalkedToDwarf) count++;
                if (MotherShipQuestClickedWarpDrive) count++;
                if (MotherShipQuestCookedFirstDish) count++;
                if (MotherShipHangarStepCompleted) count++;
                if (MotherShipQuestLaunchedFromBridge) count++;
                return count;
            }
        }

        public bool IsMotherShipExploreQuestCompleted => MotherShipQuestLaunchedFromBridge || CosmicAct02Completed || Chapter02Completed;

        public bool IsMotherShipExploreQuestActive =>
            Chapter01Completed && (MotherShipDiscovered || MotherShipUnlocked) && !IsMotherShipExploreQuestCompleted;

        public string GetMotherShipExploreQuestObjectivePt()
        {
            if (!MotherShipQuestTalkedToDwarf)
                return "1/5 · Sala de Máquinas (Deck 2): fale com o Anão — Loja, Forja +0->+17, Gemas e Reparo.";
            if (!MotherShipQuestClickedWarpDrive)
                return "2/5 · Sala de Máquinas (Deck 2): inspecione o Motor de Dobra / Núcleo Quântico (Combustível, Modos e Upgrades).";
            if (!MotherShipQuestCookedFirstDish)
                return "3/5 · Dormitórios (Deck 3): use a Cozinha para preparar seu 1o prato (buffs) — aqui ficam as Cabines (100% HP/MP).";
            if (!MotherShipQuestOpenedShipSelector)
                return "4/5 · Hangar (Deck 4): clique no Seletor de Naves para trocar sua nave e organizar a Frota de Batalha.";
            if (!MotherShipQuestEquippedShipItem)
                return "4/5 · Hangar (Deck 4): abra o Console Tático/Forja e equipe seu 1o módulo de nave.";
            if (!MotherShipQuestLaunchedFromBridge)
                return "5/5 · Ponte de Comando (Deck 1): saia da Nave-Mãe pelo Mapa Estelar para iniciar o Ato II Cósmico!";
            if (!CosmicAct02Completed && !Chapter02Completed)
                return "Ato II Cósmico pronto! Vença o Bloqueio da Catedral Relâmpago para revelar o Planeta 2 (Vael-Mora).";
            return "Nave-Mãe pronta! Siga pelo Atlas Estelar para o 2o Planeta (Vael-Mora).";
        }

        public string GetMotherShipExploreQuestObjectiveEn()
        {
            if (!MotherShipQuestTalkedToDwarf)
                return "1/5 · Engine Room (Deck 2): talk to the Dwarf — Shop, Forge +0->+17, Gems & Repair.";
            if (!MotherShipQuestClickedWarpDrive)
                return "2/5 · Engine Room (Deck 2): inspect the Warp Drive / Quantum Core (Fuel, Modes & Upgrades).";
            if (!MotherShipQuestCookedFirstDish)
                return "3/5 · Dormitories (Deck 3): cook your 1st dish in the Kitchen (buffs) — Cabins restore 100% HP/MP.";
            if (!MotherShipQuestOpenedShipSelector)
                return "4/5 · Hangar (Deck 4): open the Ship Selector to switch ships and organize your Battle Fleet.";
            if (!MotherShipQuestEquippedShipItem)
                return "4/5 · Hangar (Deck 4): open the Tactical Console/Forge and equip your 1st ship module.";
            if (!MotherShipQuestLaunchedFromBridge)
                return "5/5 · Command Bridge (Deck 1): leave the Mothership via the Star Map to start Cosmic Act II!";
            if (!CosmicAct02Completed && !Chapter02Completed)
                return "Cosmic Act II ready! Clear the Lightning Cathedral Blockade to reveal Planet 2 (Vael-Mora).";
            return "MotherShip ready! Fly via the Star Atlas to Planet 2 (Vael-Mora).";
        }

        public static string GetMotherShipDeckTutorialText(int deckNumber, bool en)
        {
            switch (deckNumber)
            {
                case 1:
                    return en
                        ? "Deck 1 - Command Bridge: Star Map & Launch console to leave the Mothership and enter space / Cosmic Acts."
                        : "Deck 1 - Ponte de Comando: Mapa Estelar e Console para sair da Nave-Mãe e iniciar os Atos Cósmicos.";
                case 2:
                    return en
                        ? "Deck 2 - Engine Room: Dwarf (Shop, Forge, Gems, Repair), Quantum Core/Warp Drive (Fuel & Upgrades) and Checkpoint (4 Slots)."
                        : "Deck 2 - Sala de Máquinas: Anão (Loja, Forja, Gemas, Reparo), Núcleo Quântico/Motor de Dobra (Combustível e Upgrades) e Checkpoint (4 Slots).";
                case 3:
                    return en
                        ? "Deck 3 - Dormitories: Kitchen (buff meals), Crew Cabins (100% HP/MP) and Captain Cabin (Dream World)."
                        : "Deck 3 - Dormitórios: Cozinha (refeições com buff), Cabines (100% HP/MP) e Quarto do Capitão (Mundo dos Sonhos).";
                case 4:
                    return en
                        ? "Deck 4 - Hangar 360: Ship Pad (Selector/Fleet), Space Forge, Tactical Console (Items/Skills) and Launch Blast Door."
                        : "Deck 4 - Hangar 360: Plataforma de Naves (Seletor/Frota), Forja Espacial, Console Tático (Itens/Skills) e Comporta de Lançamento.";
                default:
                    return string.Empty;
            }
        }

        public void EnsureDwarfForgeMissionStartedAfterChapter02(bool korrCityAbandoned = false)
        {
            if (!Chapter02Completed) return;
            if (korrCityAbandoned)
            {
                DwarfForgeMission = DwarfForgeMissionStage.Completed;
                return;
            }
            if (DwarfForgeMission == DwarfForgeMissionStage.NotStarted)
                DwarfForgeMission = DwarfForgeMissionStage.TalkToDwarfOnShip;
        }

        /// <summary>Marca o tutorial da Oficina do Anão (Loja e Forja) a bordo da Nave-Mãe como concluído.</summary>
        public void CompleteShipDwarfWorkshopTutorial()
        {
            ShipDwarfWorkshopTutorialCompleted = true;
        }

        /// <summary>Marca a conclusão do Ato 1 do Cosmos e revela a Nave-Mãe no radar.</summary>
        public void CompleteCosmicAct01AndRevealMotherShip()
        {
            CosmicAct01Completed = true;
            MotherShipDiscovered = true;
            MotherShipUnlocked = true;
            DiscoverRadarBody(MotherShipRadarId);
        }

        /// <summary>
        /// Conclui o tutorial interno da Nave-Mãe ao sair pela Ponte de Comando (Deck 1).
        /// NÃO revela o Planeta 2 ainda — o jogador precisa vencer o Ato II do Cosmos primeiro!
        /// </summary>
        public void CompleteMotherShipBridgeLaunch()
        {
            MotherShipDiscovered = true;
            MotherShipUnlocked = true;
            MotherShipQuestLaunchedFromBridge = true;
            DiscoverRadarBody(MotherShipRadarId);
        }

        /// <summary>Compatibilidade legada: marca a decolagem da Ponte e revela o 2º Planeta (use CompleteMotherShipBridgeLaunch no fluxo novo).</summary>
        public void CompleteMotherShipBridgeLaunchAndRevealPlanet2()
        {
            CompleteMotherShipBridgeLaunch();
            Planet2Discovered = true;
            DiscoverRadarBody(Planet2VaelMoraId);
        }

        /// <summary>
        /// Sincroniza a progressão intercalada quando qualquer Ato Cósmico (I..VI) é concluído,
        /// revelando automaticamente a Nave-Mãe (Ato I) ou o próximo Planeta da História (Atos II..VI).
        /// Retorna o BodyId recém-revelado (ou vazio).
        /// </summary>
        public string CompleteCosmicActAndRevealNextPlanet(string actId)
        {
            if (string.IsNullOrWhiteSpace(actId)) return string.Empty;
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase))
            {
                CompleteCosmicAct01AndRevealMotherShip();
                return MotherShipRadarId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act2Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct01Completed = true;
                CosmicAct02Completed = true;
                MotherShipDiscovered = true;
                MotherShipUnlocked = true;
                MotherShipQuestLaunchedFromBridge = true;
                Planet2Discovered = true;
                DiscoverRadarBody(MotherShipRadarId);
                DiscoverRadarBody(Planet2VaelMoraId);
                return Planet2VaelMoraId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act3Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct03Completed = true;
                DiscoverRadarBody(Planet3FerrumId);
                return Planet3FerrumId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act4Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct04Completed = true;
                DiscoverRadarBody(Planet4NoZeroId);
                return Planet4NoZeroId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act5Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct05Completed = true;
                DiscoverRadarBody(Planet5MiragemId);
                return Planet5MiragemId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act6Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct06Completed = true;
                DiscoverRadarBody(Planet6SelvaVyrId);
                return Planet6SelvaVyrId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act7Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct07Completed = true;
                DiscoverRadarBody(Planet7FendaId);
                return Planet7FendaId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act8Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct08Completed = true;
                DiscoverRadarBody(Planet8EclipseId);
                return Planet8EclipseId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act9Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct09Completed = true;
                DiscoverRadarBody(Planet9MarDeNevoaId);
                return Planet9MarDeNevoaId;
            }
            if (string.Equals(actId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act10Id, StringComparison.OrdinalIgnoreCase))
            {
                CosmicAct10Completed = true;
                DiscoverRadarBody(Planet10CoracaoAnuId);
                return Planet10CoracaoAnuId;
            }
            return string.Empty;
        }

        public void SyncFromCompletedCosmicActs(IEnumerable<string> completedActIds)
        {
            if (completedActIds == null) return;
            foreach (var id in completedActIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                    CompleteCosmicActAndRevealNextPlanet(id);
            }
        }

        public bool IsStoryPlanetUnlockedByCosmicAct(string bodyId)
        {
            if (string.IsNullOrWhiteSpace(bodyId)) return false;
            string id = bodyId.Trim();
            if (string.Equals(id, Planet1KharDunId, StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(id, MotherShipRadarId, StringComparison.OrdinalIgnoreCase))
                return MotherShipDiscovered || CosmicAct01Completed || Chapter02Completed;
            if (string.Equals(id, Planet2VaelMoraId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct02Completed || Planet2Discovered || Chapter02Completed;
            if (string.Equals(id, Planet3FerrumId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct03Completed || Chapter03Completed;
            if (string.Equals(id, Planet4NoZeroId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct04Completed || Chapter04Completed;
            if (string.Equals(id, Planet5MiragemId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct05Completed || Chapter05Completed;
            if (string.Equals(id, Planet6SelvaVyrId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct06Completed || Chapter06Completed;
            if (string.Equals(id, Planet7FendaId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct07Completed || Chapter07Completed;
            if (string.Equals(id, Planet8EclipseId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct08Completed || Chapter08Completed;
            if (string.Equals(id, Planet9MarDeNevoaId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct09Completed || Chapter09Completed;
            if (string.Equals(id, Planet10CoracaoAnuId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct10Completed || Chapter10Completed;
            if (string.Equals(id, PortoLivreRadarId, StringComparison.OrdinalIgnoreCase))
                return Chapter10Completed || EpilogueCompleted;
            return true;
        }

        /// <summary>Passo 6 -> Passo 7: ao obter o 2º Cristal do Destino em Vael-Mora, revela Terra Nova e libera a missão.</summary>
        public void OnPlanet2DestinyCrystalObtained() => OnPlanet2DestinyCrystalObtained(false);

        /// <summary>Passo 6 -> Passo 7: ao obter o 2º Cristal do Destino em Vael-Mora, revela Terra Nova e libera a missão (respeitando o dilema de Korr).</summary>
        public void OnPlanet2DestinyCrystalObtained(bool korrCityAbandoned)
        {
            Chapter02Completed = true;
            MotherShipDiscovered = true;
            MotherShipUnlocked = true;
            Planet2Discovered = true;
            TerraNovaDiscovered = true;
            TerraNovaMissionUnlocked = true;
            DiscoverRadarBody(MotherShipRadarId);
            DiscoverRadarBody(Planet2VaelMoraId);
            DiscoverRadarBody(TerraNovaRadarId);
            EnsureDwarfForgeMissionStartedAfterChapter02(korrCityAbandoned);
        }

        public bool DiscoverRadarBody(string bodyId)
        {
            if (string.IsNullOrWhiteSpace(bodyId)) return false;
            if (DiscoveredRadarBodyIds == null) DiscoveredRadarBodyIds = new List<string>();
            string trimmed = bodyId.Trim();
            for (int i = 0; i < DiscoveredRadarBodyIds.Count; i++)
            {
                if (string.Equals(DiscoveredRadarBodyIds[i], trimmed, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            DiscoveredRadarBodyIds.Add(trimmed);
            return true;
        }

        /// <summary>
        /// Regra progressiva intercalada oficial do Radar e Mapa Galáctico:
        /// - Início do jogo: SOMENTE o Planeta 1 (Khar-Dûn) aparece no radar.
        /// - Vencer Ato 1 do Cosmos (ou embarcar na Nave-Mãe): revela a Nave-Mãe no radar e mapa.
        /// - Sair da Nave-Mãe após concluir o tutorial dos módulos: inicia o Ato II do Cosmos (Planeta 2 continua oculto).
        /// - Vencer Ato 2 do Cosmos: revela o Planeta 2 (Vael-Mora).
        /// - Concluir Planeta 2: revela Terra Nova e habilita o Ato III (que revela Ferrum-IX).
        /// - Sempre intercalado: Ato III -> Ferrum-IX -> ... -> Ato VI -> Selva de Vyr -> Ato VII -> Fenda -> ... -> Ato X -> Coração de ANU -> Porto Livre.
        /// Saves legados com capítulos já concluídos e DevMode preservam visibilidade total.
        /// </summary>
        public bool IsBodyDiscoveredOnRadar(string bodyId, bool isConquered = false, bool devOverride = false)
        {
            if (devOverride) return true;
            if (string.IsNullOrWhiteSpace(bodyId)) return false;
            string id = bodyId.Trim();

            if (isConquered) return true;

            // Planeta 1 (Khar-Dûn / Planeta do Korr) é sempre visível desde o início
            if (string.Equals(id, Planet1KharDunId, StringComparison.OrdinalIgnoreCase))
                return true;

            // Nave-Mãe: revelada ao concluir Ato 1 do Cosmos ou embarcar/descobrir a Nave-Mãe (ou saves antigos pós-Cap. II).
            if (string.Equals(id, MotherShipRadarId, StringComparison.OrdinalIgnoreCase))
                return MotherShipDiscovered || CosmicAct01Completed || Chapter02Completed;

            // Planeta 2 (Vael-Mora): revelado SOMENTE após vencer o Ato II do Cosmos (ou save legado pós-Cap. II).
            if (string.Equals(id, Planet2VaelMoraId, StringComparison.OrdinalIgnoreCase))
                return Planet2Discovered || CosmicAct02Completed || Chapter02Completed;

            // Terra Nova: revelada ao concluir o Planeta 2 (2º Cristal do Destino)
            if (string.Equals(id, TerraNovaRadarId, StringComparison.OrdinalIgnoreCase))
                return TerraNovaDiscovered || TerraNovaMissionUnlocked || Chapter02Completed || FirstPlanetConquered;

            // Planetas de capítulos futuros (sempre liberados pelo Ato Cósmico correspondente ou save legado já concluído)
            if (string.Equals(id, Planet3FerrumId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct03Completed || Chapter03Completed;
            if (string.Equals(id, Planet4NoZeroId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct04Completed || Chapter04Completed;
            if (string.Equals(id, Planet5MiragemId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct05Completed || Chapter05Completed;
            if (string.Equals(id, Planet6SelvaVyrId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct06Completed || Chapter06Completed;
            if (string.Equals(id, Planet7FendaId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct07Completed || Chapter07Completed;
            if (string.Equals(id, Planet8EclipseId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct08Completed || Chapter08Completed;
            if (string.Equals(id, Planet9MarDeNevoaId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct09Completed || Chapter09Completed;
            if (string.Equals(id, Planet10CoracaoAnuId, StringComparison.OrdinalIgnoreCase))
                return CosmicAct10Completed || Chapter10Completed;
            if (string.Equals(id, PortoLivreRadarId, StringComparison.OrdinalIgnoreCase))
                return Chapter10Completed || EpilogueCompleted;

            // Lista orientada a dados de corpos descobertos (planetas de exploração, secretos revelados, etc.)
            if (DiscoveredRadarBodyIds != null)
            {
                for (int i = 0; i < DiscoveredRadarBodyIds.Count; i++)
                {
                    if (string.Equals(DiscoveredRadarBodyIds[i], id, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            // Demais planetas de exploração/hubs ficam ocultos até serem explicitamente descobertos
            return false;
        }

        public bool RegisterConqueredPlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId))
                return false;
            if (ConqueredPlanetIds == null)
                ConqueredPlanetIds = new List<string>();

            bool added = false;
            bool exists = false;
            for (int i = 0; i < ConqueredPlanetIds.Count; i++)
            {
                if (string.Equals(ConqueredPlanetIds[i], planetId, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
            if (!exists)
            {
                ConqueredPlanetIds.Add(planetId);
                added = true;
            }
            FirstPlanetConquered = true;
            DiscoverRadarBody(planetId);
            return added;
        }
    }
}
