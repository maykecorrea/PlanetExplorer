using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Etapas oficiais da jornada limpa do jogador em Planet Discover:
    /// Título/Login → Criação do Herói → Prólogo → Fase 1 (Khar-Dûn) → Nave-Mãe → Base Planetária (ao conquistar o 1º planeta).
    /// </summary>
    public enum PlayerJourneyStage
    {
        TitleAndLogin = 0,
        HeroCreation = 1,
        Prologue = 2,
        Chapter01_KharDun = 3,
        MotherShipHub = 4,
        ConqueredPlanetBase = 5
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
    /// Estado persistente da jornada limpa do jogador e do desbloqueio da Base Planetária.
    /// A Tela da Base Planetária (colônia e produção em Terra Nova / planetas conquistados)
    /// fica RESERVADA até o jogador conquistar o 1º planeta!
    /// </summary>
    [Serializable]
    public class PlayerJourneyProgressState
    {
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

        public bool IsPlanetaryBaseUnlocked => FirstPlanetConquered || (ConqueredPlanetIds != null && ConqueredPlanetIds.Count > 0);
        public bool IsDwarfForgeMissionActive => Chapter02Completed && DwarfForgeMission != DwarfForgeMissionStage.Completed;
        /// <summary>
        /// Teletransporte quântico de retorno à Nave-Mãe (botão ao lado do minimapa):
        /// disponível SOMENTE após concluir a 1ª fase (Khar-Dûn) e embarcar na Nave-Mãe.
        /// </summary>
        public bool IsBeamToMotherShipUnlocked => Chapter01Completed && MotherShipUnlocked;

        public void EnsureDwarfForgeMissionStartedAfterChapter02()
        {
            if (Chapter02Completed && DwarfForgeMission == DwarfForgeMissionStage.NotStarted)
                DwarfForgeMission = DwarfForgeMissionStage.TalkToDwarfOnShip;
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
            return added;
        }
    }
}
