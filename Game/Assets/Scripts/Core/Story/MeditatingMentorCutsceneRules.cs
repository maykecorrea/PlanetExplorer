using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>Como um vídeo de história terminou. Só Played/Skipped contam como "assistido" (flag no save).</summary>
    public enum StoryCutsceneOutcome
    {
        Played = 0,       // tocou até o fim
        Skipped = 1,      // Esc / botão PULAR
        MissingFile = 2,  // .mp4 ainda não entregue em StreamingAssets: segue o jogo, flag NÃO gravada
        PlaybackError = 3 // arquivo existe mas o VideoPlayer falhou: segue o jogo, flag NÃO gravada
    }

    /// <summary>
    /// Regras puras (sem Unity) do encontro com Valerius Korr meditando no topo do morro do Cenário A de Khar-Dûn:
    /// gatilho por proximidade (~5 m, mesmo patamar), vídeo único por save e entrada na party logo após o vídeo.
    /// </summary>
    public static class MeditatingMentorCutsceneRules
    {
        public const string ValeriusNpcId = "valerius_korr";
        public const string CutscenesFolder = "Cutscenes";

        /// <summary>Raio (3D) do gatilho em torno do mentor.</summary>
        public const float TriggerRadiusMeters = 5.0f;

        /// <summary>
        /// Diferença máxima de altura entre o pé do herói e o platô: quem passa ao pé do morro (4 m abaixo)
        /// não dispara o vídeo; só quem sobe a escadaria (último degrau ou platô).
        /// </summary>
        public const float TriggerMaxHeightDeltaMeters = 1.4f;

        /// <summary>Caminho relativo a StreamingAssets: "Cutscenes/&lt;npc_id&gt;_intro.mp4".</summary>
        public static string IntroVideoRelativePath(string npcId) =>
            $"{CutscenesFolder}/{(string.IsNullOrWhiteSpace(npcId) ? ValeriusNpcId : npcId.Trim().ToLowerInvariant())}_intro.mp4";

        /// <summary>Id gravado no save quando o vídeo já foi visto (ou pulado).</summary>
        public static string IntroCutsceneId(string npcId) =>
            $"{(string.IsNullOrWhiteSpace(npcId) ? ValeriusNpcId : npcId.Trim().ToLowerInvariant())}_intro";

        public static string ValeriusIntroVideoRelativePath => IntroVideoRelativePath(ValeriusNpcId);
        public static string ValeriusIntroCutsceneId => IntroCutsceneId(ValeriusNpcId);

        public static bool IsWithinTrigger(
            float heroX, float heroY, float heroZ,
            float mentorX, float mentorGroundY, float mentorZ,
            float radius = TriggerRadiusMeters,
            float maxHeightDelta = TriggerMaxHeightDeltaMeters)
        {
            float dy = heroY - mentorGroundY;
            if (Math.Abs(dy) > maxHeightDelta) return false;
            float dx = heroX - mentorX, dz = heroZ - mentorZ;
            return dx * dx + dy * dy + dz * dz <= radius * radius;
        }

        /// <summary>Dispara o vídeo? Uma vez por save; nunca com o vídeo já tocando, nem depois de Valerius entrar na party.</summary>
        public static bool ShouldTriggerIntro(bool withinTrigger, bool interactPressedOnMentor, bool alreadyWatched,
            bool alreadyRecruited, bool cutsceneAlreadyPlaying)
        {
            if (cutsceneAlreadyPlaying || alreadyWatched || alreadyRecruited) return false;
            return withinTrigger || interactPressedOnMentor;
        }

        /// <summary>Grava a flag "assistido"? Arquivo ausente ou erro de vídeo não gravam (o vídeo toca quando o Mayke entregar).</summary>
        public static bool ShouldMarkWatched(StoryCutsceneOutcome outcome) =>
            outcome == StoryCutsceneOutcome.Played || outcome == StoryCutsceneOutcome.Skipped;

        /// <summary>
        /// Valerius entra na party logo que o vídeo acaba, é pulado, falha ou não existe: o Completed sempre abre a entrada
        /// na party (pedido do Mayke — o modal de entrada abre na hora). Só não abre se ele já estiver no grupo.
        /// </summary>
        public static bool ShouldBeginPartyJoin(StoryCutsceneOutcome outcome, bool alreadyRecruited) => !alreadyRecruited;

        /// <summary>O diálogo Herói × Valerius (balões) ainda não terminou neste save?</summary>
        public static bool ShouldPlayEncounterDialogue(Chapter01TrilogyProgressState progress) =>
            progress != null && !progress.ValeriusKorrRecruited && !progress.HasWatchedCutscene(ValeriusEncounterDialogue.DialogueSeenId);

        /// <summary>
        /// Aplica o resultado no progresso salvo (flag do vídeo). Retorna true se a entrada na party deve abrir agora.
        /// A entrada em si (modal/recrutamento) fica com quem chamou.
        /// </summary>
        public static bool ApplyOutcome(Chapter01TrilogyProgressState progress, StoryCutsceneOutcome outcome)
        {
            if (progress == null) return false;
            if (ShouldMarkWatched(outcome)) progress.MarkCutsceneWatched(ValeriusIntroCutsceneId);
            return ShouldBeginPartyJoin(outcome, progress.ValeriusKorrRecruited);
        }
    }
}
