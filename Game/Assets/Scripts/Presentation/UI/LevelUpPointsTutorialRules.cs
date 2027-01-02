using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Contexto lido pelo gatilho para decidir se o guia pode abrir AGORA (tudo já resolvido pelo driver).</summary>
    public struct LevelUpTutorialOpenContext
    {
        public bool HasGameplayHero;
        public bool HasSheetAndRoot;
        public bool CombatBusy;
        /// <summary>Segundos desde que o combate/ameaça terminou (ou desde o pedido, o que for mais tarde).</summary>
        public float CalmSeconds;
        public bool OtherPanelOpen;
        public bool OtherTutorialOpen;
        public bool FrontendBlocking;
    }

    /// <summary>Regras puras (testáveis em EditMode) do gatilho do guia de pontos do nível 2.</summary>
    public static class LevelUpPointsTutorialRules
    {
        public const int MinLevel = 2;
        public const string SeenPref = "pd_levelup_points_tutorial_seen_v1";
        public const float CalmSecondsRequired = 1.5f;

        /// <summary>Evento de level up: 1ª vez que um herói do jogador chega ao nível 2 (ou passa dele de uma vez).</summary>
        public static bool ShouldQueueOnLevelUp(bool seen, bool isPlayerTeam, int newLevel, int levelsGained)
            => !seen && isPlayerTeam && levelsGained > 0 && newLevel >= MinLevel;

        /// <summary>Save antigo que já passou do nível 2 e nunca viu o guia: dispara quando existirem pontos de atributo sem gastar.</summary>
        public static bool ShouldQueueFromSave(bool seen, int level, int unspentAttributePoints)
            => !seen && level >= MinLevel && unspentAttributePoints > 0;

        /// <summary>Só abre quando é seguro: sem combate, sem outro painel/tutorial, depois de um respiro.</summary>
        public static bool CanOpenNow(LevelUpTutorialOpenContext c)
        {
            if (!c.HasGameplayHero || !c.HasSheetAndRoot) return false;
            if (c.FrontendBlocking || c.OtherPanelOpen || c.OtherTutorialOpen) return false;
            if (c.CombatBusy) return false;
            return c.CalmSeconds >= CalmSecondsRequired;
        }

        public static bool Seen => UserTutorialPersistence.HasSeen(UserTutorialId.LevelUpPoints);

        public static void MarkSeen() => UserTutorialPersistence.MarkSeen(UserTutorialId.LevelUpPoints);

        public static void ClearSeenForTests() => UserTutorialPersistence.ClearOneForTests(UserTutorialId.LevelUpPoints);
    }
}
