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
        public bool MotherShipUnlocked;
        public bool FirstPlanetConquered;
        public List<string> ConqueredPlanetIds = new List<string>();
        /// <summary>Tutorial introdutório concluído ou pulado. Anda com o save da conta e não reaparece.</summary>
        public bool GameplayTutorialFinished;
        /// <summary>True se o jogador pulou (em vez de concluir os passos). A lista de atalhos continua disponível em Configurações.</summary>
        public bool GameplayTutorialSkipped;
        /// <summary>Missão pós-2ª fase (Vael-Mora): falar com o Anão na Nave -> abrir Shopping de Itens -> ir à Forja e aprender como funciona.</summary>
        public DwarfForgeMissionStage DwarfForgeMission = DwarfForgeMissionStage.NotStarted;

        // ==================== PASSO 2: ATO 1 DO COSMOS (CAÇA ANU-00 -> NAVE-MÃE) ====================
        /// <summary>True após concluir o Ato 1 do Cosmos (chegar até a Nave-Mãe após vencer a batalha espacial inicial).</summary>
        public bool CosmicAct01Completed;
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
        /// <summary>Etapa 5/5: Ir à Ponte de Comando e Zarpar com a nave rumo ao 2º Planeta.</summary>
        public bool MotherShipQuestLaunchedFromBridge;

        // ==================== PASSOS 5 & 6: DESCOBERTA PROGRESSIVA NO RADAR & TERRA NOVA ====================
        /// <summary>True quando o 2º Planeta (Vael-Mora) é revelado no radar após zarpar da Ponte de Comando.</summary>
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

        public bool IsMotherShipExploreQuestCompleted => MotherShipQuestLaunchedFromBridge || Chapter02Completed;

        public bool IsMotherShipExploreQuestActive =>
            Chapter01Completed && (MotherShipDiscovered || MotherShipUnlocked) && !IsMotherShipExploreQuestCompleted;

        public string GetMotherShipExploreQuestObjectivePt()
        {
            if (!MotherShipQuestTalkedToDwarf)
                return "1/5 · Fale com o Anão (Shopping) na Sala de Máquinas da Nave-Mãe.";
            if (!MotherShipQuestClickedWarpDrive)
                return "2/5 · Clique no Motor de Dobra da Nave-Mãe (Sala de Máquinas).";
            if (!MotherShipQuestCookedFirstDish)
                return "3/5 · Vá aos Dormitórios e cozinhe o seu 1º prato na Cozinha.";
            if (!MotherShipQuestOpenedShipSelector)
                return "4/5 · Vá ao Hangar e clique no Seletor de Nave.";
            if (!MotherShipQuestEquippedShipItem)
                return "4/5 · No Hangar, abra a Forja e equipe o seu 1º item da nave.";
            if (!MotherShipQuestLaunchedFromBridge)
                return "5/5 · Vá à Ponte de Comando e clique para Zarpar com a nave rumo ao 2º Planeta!";
            return "Nave-Mãe pronta! Siga no espaço para o 2º Planeta (Vael-Mora).";
        }

        public string GetMotherShipExploreQuestObjectiveEn()
        {
            if (!MotherShipQuestTalkedToDwarf)
                return "1/5 · Talk to the Dwarf (Shop) in the MotherShip Engine Room.";
            if (!MotherShipQuestClickedWarpDrive)
                return "2/5 · Click the MotherShip Warp Drive (Engine Room).";
            if (!MotherShipQuestCookedFirstDish)
                return "3/5 · Go to the Dormitories and cook your 1st dish in the Kitchen.";
            if (!MotherShipQuestOpenedShipSelector)
                return "4/5 · Go to the Hangar and click the Ship Selector.";
            if (!MotherShipQuestEquippedShipItem)
                return "4/5 · In the Hangar, open the Forge and equip your 1st ship item.";
            if (!MotherShipQuestLaunchedFromBridge)
                return "5/5 · Go to the Command Bridge and launch the ship toward Planet 2!";
            return "MotherShip ready! Fly to Planet 2 (Vael-Mora).";
        }

        public void EnsureDwarfForgeMissionStartedAfterChapter02()
        {
            if (Chapter02Completed && DwarfForgeMission == DwarfForgeMissionStage.NotStarted)
                DwarfForgeMission = DwarfForgeMissionStage.TalkToDwarfOnShip;
        }

        /// <summary>Marca a conclusão do Ato 1 do Cosmos e revela a Nave-Mãe no radar.</summary>
        public void CompleteCosmicAct01AndRevealMotherShip()
        {
            CosmicAct01Completed = true;
            MotherShipDiscovered = true;
            MotherShipUnlocked = true;
            DiscoverRadarBody(MotherShipRadarId);
        }

        /// <summary>Marca a decolagem da Ponte de Comando da Nave-Mãe e revela o 2º Planeta (Vael-Mora).</summary>
        public void CompleteMotherShipBridgeLaunchAndRevealPlanet2()
        {
            MotherShipDiscovered = true;
            MotherShipUnlocked = true;
            MotherShipQuestLaunchedFromBridge = true;
            Planet2Discovered = true;
            DiscoverRadarBody(MotherShipRadarId);
            DiscoverRadarBody(Planet2VaelMoraId);
        }

        /// <summary>Passo 6 -> Passo 7: ao obter o 2º Cristal do Destino em Vael-Mora, revela Terra Nova e libera a missão.</summary>
        public void OnPlanet2DestinyCrystalObtained()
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
            EnsureDwarfForgeMissionStartedAfterChapter02();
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
        /// Regra progressiva oficial do Radar e Mapa Galáctico (Passo 5):
        /// - Início do jogo: SOMENTE o Planeta 1 (Khar-Dûn) aparece no radar.
        /// - Descobrir/alcançar a Nave-Mãe (ou vencer Ato 1 do Cosmos): revela a Nave-Mãe no radar.
        /// - Zarpar da Ponte de Comando da Nave-Mãe: revela o 2º Planeta (Vael-Mora).
        /// - Concluir o 2º Planeta (2º Cristal do Destino): revela Terra Nova.
        /// - Planetas futuros seguem a mesma regra orientada a dados via DiscoveredRadarBodyIds / capítulos.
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

            // Lista orientada a dados de corpos descobertos
            if (DiscoveredRadarBodyIds != null)
            {
                for (int i = 0; i < DiscoveredRadarBodyIds.Count; i++)
                {
                    if (string.Equals(DiscoveredRadarBodyIds[i], id, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            // Nave-Mãe: revelada ao concluir Ato 1 do Cosmos ou descobrir/desbloquear a Nave-Mãe
            if (string.Equals(id, MotherShipRadarId, StringComparison.OrdinalIgnoreCase))
                // DS-224: MotherShipUnlocked é marcado ao concluir a Fase 1 (sincronização cronológica), então NÃO revela a Nave-Mãe;
                // ela só aparece no radar após vencer o Ato 1 do Cosmos (ou embarcar nela / saves antigos pós-Cap. II).
                return MotherShipDiscovered || CosmicAct01Completed || Chapter02Completed;

            // Planeta 2 (Vael-Mora): revelado ao zarpar da Ponte de Comando da Nave-Mãe
            if (string.Equals(id, Planet2VaelMoraId, StringComparison.OrdinalIgnoreCase))
                return Planet2Discovered || MotherShipQuestLaunchedFromBridge || Chapter02Completed;

            // Terra Nova: revelada ao concluir o Planeta 2 (2º Cristal do Destino)
            if (string.Equals(id, TerraNovaRadarId, StringComparison.OrdinalIgnoreCase))
                return TerraNovaDiscovered || TerraNovaMissionUnlocked || Chapter02Completed || FirstPlanetConquered;

            // Planetas de capítulos futuros (descoberta progressiva em cadeia)
            if (string.Equals(id, Planet3FerrumId, StringComparison.OrdinalIgnoreCase))
                return Chapter02Completed && (FirstPlanetConquered || Chapter03Completed);
            if (string.Equals(id, Planet4NoZeroId, StringComparison.OrdinalIgnoreCase))
                return Chapter03Completed || Chapter04Completed;
            if (string.Equals(id, Planet5MiragemId, StringComparison.OrdinalIgnoreCase))
                return Chapter04Completed || Chapter05Completed;
            if (string.Equals(id, Planet6SelvaVyrId, StringComparison.OrdinalIgnoreCase))
                return Chapter05Completed || Chapter06Completed;

            // Demais planetas de exploração/hubs ficam ocultos até serem descobertos ou após concluir o arco inicial (Cap. II + Terra Nova)
            return Chapter02Completed && FirstPlanetConquered;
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
