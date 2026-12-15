using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Retrato de uma morte do jogador: o laço temporal devolve o save do último checkpoint
    /// (<c>GameSession.TryRewindToLastCheckpoint</c>), então XP, nível, itens e progresso conquistados depois dele se perdem.
    /// </summary>
    public sealed class DeathRewindReport
    {
        /// <summary>true = um snapshot/checkpoint foi restaurado (XP e itens voltaram ao instante gravado).</summary>
        public bool RestoredFromCheckpoint;
        public int LevelBefore;
        public int LevelAfter;
        /// <summary>XP acumulado total (todos os níveis + barra atual) do líder antes e depois do rewind.</summary>
        public long TotalXpBefore;
        public long TotalXpAfter;

        /// <summary>XP realmente perdido nesta morte (0 quando nada foi restaurado).</summary>
        public long XpLost => RestoredFromCheckpoint ? Math.Max(0L, TotalXpBefore - TotalXpAfter) : 0L;
        public int LevelsLost => RestoredFromCheckpoint ? Math.Max(0, LevelBefore - LevelAfter) : 0;
    }

    /// <summary>Textos prontos do modal de morte (já no idioma pedido).</summary>
    public sealed class DeathNoticeContent
    {
        public string Kicker;
        public string Title;
        public string Body;
        public string XpLine;
        public string Tip;
        public string ButtonLabel;
        public string KeyHint;
        /// <summary>true quando a morte realmente custou XP/progresso (destaca a linha de XP em vermelho).</summary>
        public bool HighlightLoss;
    }

    /// <summary>
    /// Regras puras (sem UnityEngine) do modal de morte. O modal aparece TODA vez que o jogador morre e explica a regra real
    /// do jogo: morrer devolve o último checkpoint salvo, perdendo todo o XP (e o progresso) ganho depois dele —
    /// por isso é preciso ativar os cristais de checkpoint (Disco de Checkpoint) antes de se arriscar.
    /// </summary>
    public static class DeathRewindNoticeRules
    {
        /// <summary>XP acumulado total: soma dos níveis já cumpridos + XP da barra atual.</summary>
        public static long TotalXp(int level, int experience)
        {
            int lv = Math.Max(1, level);
            long total = Math.Max(0, experience);
            for (int l = 1; l < lv; l++) total += Math.Max(0, ExperienceSystem.XpForNextLevel(l));
            return total;
        }

        public static DeathRewindReport BuildReport(bool restoredFromCheckpoint, int levelBefore, int expBefore, int levelAfter, int expAfter)
        {
            return new DeathRewindReport
            {
                RestoredFromCheckpoint = restoredFromCheckpoint,
                LevelBefore = Math.Max(1, levelBefore),
                LevelAfter = Math.Max(1, levelAfter),
                TotalXpBefore = TotalXp(levelBefore, expBefore),
                TotalXpAfter = TotalXp(levelAfter, expAfter)
            };
        }

        /// <summary>Toda morte mostra o modal (sem "só na primeira vez"). Só ignora relatório nulo.</summary>
        public static bool ShouldShow(DeathRewindReport report) => report != null;

        public static DeathNoticeContent BuildContent(DeathRewindReport report, GameLanguage lang)
        {
            bool restored = report != null && report.RestoredFromCheckpoint;
            long lost = report != null ? report.XpLost : 0L;
            var c = new DeathNoticeContent
            {
                Kicker = LocalizationCatalog.T("LAÇO TEMPORAL", "TIME LOOP", lang),
                Title = LocalizationCatalog.T("Você caiu em combate", "You fell in battle", lang),
                ButtonLabel = LocalizationCatalog.T("ENTENDI", "GOT IT", lang),
                KeyHint = "[ENTER] " + LocalizationCatalog.T("Continuar", "Continue", lang),
                Tip = LocalizationCatalog.T(
                    "Ative os cristais de checkpoint espalhados pelo mapa para salvar seu progresso antes de se arriscar.",
                    "Activate the checkpoint crystals scattered across the map to save your progress before taking risks.", lang)
            };

            if (restored)
            {
                c.Body = LocalizationCatalog.T(
                    "Ao morrer, você perde todo o XP conquistado desde o último checkpoint salvo. O Éter devolveu o instante gravado no Disco.",
                    "When you die, you lose all the XP earned since your last saved checkpoint. The Aether returned the instant etched in the Disc.", lang);
                c.HighlightLoss = lost > 0;
                c.XpLine = lost > 0
                    ? LocalizationCatalog.T("XP perdido nesta queda: " + lost.ToString("N0"), "XP lost in this fall: " + lost.ToString("N0"), lang)
                    : LocalizationCatalog.T("Você não tinha XP novo desde o último checkpoint — nada se perdeu desta vez.",
                        "You had no new XP since your last checkpoint — nothing was lost this time.", lang);
            }
            else
            {
                c.Body = LocalizationCatalog.T(
                    "Ao morrer, você perde todo o XP conquistado desde o último checkpoint salvo. Você ainda não salvou nenhum, então o Éter só te devolveu ao último ponto seguro e o XP foi mantido — desta vez.",
                    "When you die, you lose all the XP earned since your last saved checkpoint. You haven't saved one yet, so the Aether only returned you to the last safe point and kept your XP — this time.", lang);
                c.XpLine = LocalizationCatalog.T("Nenhum checkpoint salvo ainda.", "No checkpoint saved yet.", lang);
            }
            return c;
        }
    }
}
