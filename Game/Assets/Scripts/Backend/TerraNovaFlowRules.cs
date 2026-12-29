using System;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Regras puras do fluxo de Terra Nova (entrar pela órbita / voltar à nave) e da aposentadoria
    /// do Mapa Cósmico 2D legado (GameModeState.StarMap: sóis, órbitas, botões de planeta, painel inferior).
    /// Todo pedido de "mapa"/"espaço" agora vai para o Voo Espacial 3D com o Mapa do Universo holográfico
    /// (piloto automático) aberto. Nenhum caminho do jogo pode mais deixar o jogador no StarMap legado.
    /// </summary>
    public static class TerraNovaFlowRules
    {
        /// <summary>ID de loading registrado no MapTransitionLoadingController para a Colônia Terra Nova.</summary>
        public const string TerraNovaLoadingMapId = "planet_terra_nova";

        /// <summary>O StarMap legado nunca é um destino válido: vira o Voo Espacial 3D (Mapa do Universo novo).</summary>
        public static GameModeState NormalizeRequestedMode(GameModeState requested)
        {
            return requested == GameModeState.StarMap ? GameModeState.SpaceFlight3D : requested;
        }

        /// <summary>Pedido de mapa/espaço vindo do planeta abre o Mapa do Universo expandido ao chegar no espaço.</summary>
        public static bool ShouldOpenUniverseMapOnArrival(GameModeState requested)
        {
            return requested == GameModeState.StarMap;
        }

        /// <summary>Estado salvo/antigo preso no StarMap legado volta para a superfície do planeta.</summary>
        public static GameModeState SanitizeRestoredMode(GameModeState mode)
        {
            return mode == GameModeState.StarMap ? GameModeState.FarmAndExplore : mode;
        }

        /// <summary>
        /// Terra Nova já tem o bloqueio orbital real no Voo 3D (naves inimigas na órbita). Se o jogador chegou ao
        /// pouso, a órbita está limpa: nunca reabrir o Marechal Orbital legado (OrbitalCombat 2D) para ela.
        /// Nota: após limpar a órbita, o 1º pouso exige vencer a Batalha de Conquista RTS
        /// (<see cref="MustLaunchConquestBattleFirst"/>) antes de fundar a colônia (<see cref="CanFoundColonyBase"/>).
        /// </summary>
        public static bool ShouldClearOrbitBeforeLanding(string planetId, bool flightGatePassed)
        {
            return flightGatePassed && TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planetId);
        }

        /// <summary>
        /// Cronologia oficial de Terra Nova (144.txt):
        /// 1º pouso após limpar a órbita -> Batalha de Conquista RTS (+ tutorial) -> Vitória -> Colonização / Modo Base.
        /// </summary>
        public static bool MustLaunchConquestBattleFirst(string planetId, bool groundBattleWon, bool isConquered)
        {
            return TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planetId) && !groundBattleWon && !isConquered;
        }

        /// <summary>
        /// A fundação da colônia/QG (pouso da Nave-Mãe) só é permitida após vencer a Batalha de Conquista RTS
        /// e enquanto o planeta ainda não estiver conquistado.
        /// </summary>
        public static bool CanFoundColonyBase(bool groundBattleWon, bool isConquered)
        {
            return groundBattleWon && !isConquered;
        }

        /// <summary>Loading correto de cada destino (Terra Nova usa a arte "Colônia Soberana").</summary>
        public static string ResolveLoadingMapId(string planetId)
        {
            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planetId)) return TerraNovaLoadingMapId;
            return string.IsNullOrWhiteSpace(planetId) ? TerraNovaLoadingMapId : planetId.Trim();
        }
    }
}
