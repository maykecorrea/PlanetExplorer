using PlanetDiscover.Backend;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Dream
{
    public enum DreamWakeReason { Timer = 0, Button = 1, NightmareDeath = 2, SaveLoaded = 3 }

    /// <summary>
    /// Entrada e saída do Mundo dos Sonhos. Entrar: estado global + loading em vídeo do sonho (dream_&lt;tier&gt;.mp4).
    /// Acordar: loading dream_wake.mp4 e volta para a cena e posição/rotação EXATAS de antes do Rest.
    /// </summary>
    public static class DreamWorldDirector
    {
        public static bool PartnerInParty { get; private set; }
        public static GameSession Session { get; private set; }
        public static DreamWakeReason LastWakeReason { get; private set; }
        /// <summary>Incrementado a cada vez que o jogador dorme: garante que todos os baús voltem fechados e reembaralhados.</summary>
        public static int DreamVisitCount { get; private set; }

        public static bool BeginDream(GameSession session, DreamReturnTicket ticket, int crystals, bool partnerInParty)
        {
            if (!ticket.IsValid || DreamWorldState.IsDreaming) return false;
            Session = session;
            PartnerInParty = partnerInParty;
            DreamVisitCount++;
            DreamWorldState.Begin(ticket, crystals);
            string mapId = DreamWorldRules.MapIdForTier(DreamWorldState.Tier);
            bool ok = MapTransitionLoadingController.TransitionToScene(DreamWorldRules.SceneName, mapId, session);
            if (!ok) { DreamWorldState.ForceAwake(); return false; }
            return true;
        }

        /// <summary>Acorda: volta exatamente para onde dormiu. Retorna false se não havia sonho.</summary>
        public static bool Wake(DreamWakeReason reason)
        {
            var ticket = DreamWorldState.Ticket;
            bool wasDreaming = DreamWorldState.IsDreaming;
            LastWakeReason = reason;
            if (!wasDreaming || !ticket.IsValid)
            {
                DreamWorldState.End();
                return false;
            }
            KharDunSceneRuntimeController.PendingDreamReturn = ticket;
            if (Session != null) KharDunSceneRuntimeController.SharedPhase1Session = Session;
            if (MapTransitionLoadingController.TransitionToScene(ticket.SceneName, DreamWorldRules.MapIdWake, Session))
            {
                DreamWorldState.End();
                return true;
            }
            if (Application.CanStreamedLevelBeLoaded(ticket.SceneName))
            {
                DreamWorldState.End();
                SceneManager.LoadScene(ticket.SceneName);
                return true;
            }
            KharDunSceneRuntimeController.PendingDreamReturn = default;
            Debug.LogWarning($"[Dream] Cena de retorno '{ticket.SceneName}' indisponível no BuildSettings — mantendo estado para retry.");
            return false;
        }
    }
}
