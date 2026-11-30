using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>Etapas do 1º encontro com Valerius Korr (o cavaleiro da espada de lava, Cap. I, Khar-Dûn).</summary>
    public enum KnightIntroStage
    {
        /// <summary>Esperando: ele está ajoelhado no topo do monte de pedras com a espada atravessada nas mãos.</summary>
        Kneeling = 0,
        /// <summary>Vídeo em tela cheia (StreamingAssets/Cutscenes/valerius_korr_intro.mp4).</summary>
        Video = 1,
        /// <summary>Fim do vídeo (tela preta → fade): ele já está EM PÉ ao lado do herói, espada na mão, virado para ele.</summary>
        StandingReveal = 2,
        /// <summary>Falas canônicas do Cap. I (caixa emoldurada da party ou balões).</summary>
        Dialogue = 3,
        /// <summary>Acabou: segue o comportamento que já existe (modal de entrada → parceiro).</summary>
        Done = 4
    }

    /// <summary>
    /// Máquina pura (sem Unity) do 1º encontro com Valerius: vídeo → em pé ao lado do herói → diálogo.
    /// Tudo que precisa sobreviver a salvar/carregar vem do progresso que já existe:
    /// <see cref="MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId"/> (vídeo visto/pulado),
    /// <see cref="ValeriusEncounterDialogue.DialogueSeenId"/> (falas) e <see cref="Chapter01TrilogyProgressState.ValeriusKorrRecruited"/>.
    /// O vídeo toca uma vez só por save; arquivo ausente/erro não grava a flag (toca quando existir), mas a cena segue.
    /// </summary>
    public sealed class KnightIntroSequence
    {
        private readonly List<KnightIntroStage> _history = new List<KnightIntroStage>();

        public KnightIntroStage Stage { get; private set; } = KnightIntroStage.Kneeling;

        /// <summary>Etapas pelas quais a sequência passou nesta sessão (para testes/relatório).</summary>
        public IReadOnlyList<KnightIntroStage> History => _history;

        public event Action<KnightIntroStage> StageChanged;

        /// <summary>Ajoelhado no morro? Só enquanto o vídeo não foi visto e ele não entrou no grupo.</summary>
        public static bool MentorShouldKneel(Chapter01TrilogyProgressState progress) =>
            progress == null ||
            (!progress.ValeriusKorrRecruited && !progress.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId));

        /// <summary>Etapa em que um save carregado deve começar (vídeo visto + falas pendentes = retoma em pé).</summary>
        public static KnightIntroStage StageFromProgress(Chapter01TrilogyProgressState progress)
        {
            if (progress == null) return KnightIntroStage.Kneeling;
            if (progress.ValeriusKorrRecruited) return KnightIntroStage.Done;
            if (!progress.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId)) return KnightIntroStage.Kneeling;
            return progress.HasWatchedCutscene(ValeriusEncounterDialogue.DialogueSeenId) ? KnightIntroStage.Done : KnightIntroStage.StandingReveal;
        }

        public void SyncFromProgress(Chapter01TrilogyProgressState progress)
        {
            _history.Clear();
            Stage = StageFromProgress(progress);
        }

        /// <summary>Herói chegou perto (ou apertou F): começa o vídeo? Uma vez só por save.</summary>
        public bool TryBeginVideo(Chapter01TrilogyProgressState progress, bool withinTrigger, bool interactPressed, bool somethingPlaying)
        {
            if (Stage != KnightIntroStage.Kneeling) return false;
            bool watched = progress != null && progress.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId);
            bool recruited = progress != null && progress.ValeriusKorrRecruited;
            if (!MeditatingMentorCutsceneRules.ShouldTriggerIntro(withinTrigger, interactPressed, watched, recruited, somethingPlaying))
                return false;
            SetStage(KnightIntroStage.Video);
            return true;
        }

        /// <summary>
        /// Vídeo acabou/pulado/falhou/ausente: grava a flag (só tocado ou pulado) e passa para "em pé ao lado do herói".
        /// Retorna true se a cena deve continuar (false = ele já está no grupo).
        /// </summary>
        public bool NotifyVideoFinished(Chapter01TrilogyProgressState progress, StoryCutsceneOutcome outcome)
        {
            bool go = MeditatingMentorCutsceneRules.ApplyOutcome(progress, outcome);
            if (!go) { SetStage(KnightIntroStage.Done); return false; }
            SetStage(KnightIntroStage.StandingReveal);
            return true;
        }

        /// <summary>Retomada de um save antigo (vídeo já visto, falas não): pula direto para em pé.</summary>
        public bool BeginRevealWithoutVideo(Chapter01TrilogyProgressState progress)
        {
            if (progress != null && progress.ValeriusKorrRecruited) return false;
            if (Stage == KnightIntroStage.StandingReveal || Stage == KnightIntroStage.Dialogue) return false;
            SetStage(KnightIntroStage.StandingReveal);
            return true;
        }

        /// <summary>Fade terminou com ele em pé ao lado do herói: entram as falas.</summary>
        public bool NotifyRevealFinished()
        {
            if (Stage != KnightIntroStage.StandingReveal) return false;
            SetStage(KnightIntroStage.Dialogue);
            return true;
        }

        /// <summary>Falas acabaram (ou foram puladas): grava e encerra; o resto (modal → seguir) é do fluxo que já existe.</summary>
        public bool NotifyDialogueFinished(Chapter01TrilogyProgressState progress)
        {
            if (Stage != KnightIntroStage.Dialogue) return false;
            progress?.MarkCutsceneWatched(ValeriusEncounterDialogue.DialogueSeenId);
            SetStage(KnightIntroStage.Done);
            return true;
        }

        private void SetStage(KnightIntroStage s)
        {
            if (Stage == s) return;
            Stage = s;
            _history.Add(s);
            StageChanged?.Invoke(s);
        }
    }
}
