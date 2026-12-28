using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>Etapas da entrada de um parceiro na party, na ordem da história.</summary>
    public enum PartyJoinStage
    {
        Idle = 0,
        Cutscene = 1,   // vídeo de meditação (StreamingAssets); pula direto se o arquivo não existir
        Dialogue = 2,   // falas oficiais Herói × Valerius (Chapter01KharDunState.BuildValeriusEncounterDialogue)
        JoinModal = 3,  // modal "entrou no grupo" com o retrato 3D
        Following = 4   // parceiro segue o herói e luta conforme a IA
    }

    /// <summary>
    /// Máquina de estados pura do encontro → entrada na party:
    /// vídeo → diálogo → modal → seguir. Cada etapa avança só pelo método da etapa atual
    /// (chamadas fora de hora são ignoradas), então um vídeo pulado e um vídeo terminado no
    /// mesmo frame não abrem o modal duas vezes. O recrutamento é gravado ao abrir o modal.
    /// </summary>
    public sealed class PartyJoinFlow
    {
        private readonly List<Chapter01DialogueLine> _lines = new List<Chapter01DialogueLine>();

        public PartyJoinStage Stage { get; private set; } = PartyJoinStage.Idle;
        public string MemberId { get; private set; } = PartyCompanionIds.ValeriusKorr;
        public int DialogueIndex { get; private set; }
        public IReadOnlyList<Chapter01DialogueLine> Lines => _lines;
        public Chapter01DialogueLine CurrentLine =>
            Stage == PartyJoinStage.Dialogue && DialogueIndex >= 0 && DialogueIndex < _lines.Count ? _lines[DialogueIndex] : null;

        /// <summary>Sempre que a etapa muda (para a UI abrir/fechar sem atraso).</summary>
        public event Action<PartyJoinStage> StageChanged;
        /// <summary>O parceiro acabou de entrar na party (ao abrir o modal).</summary>
        public event Action<string> MemberJoined;

        public bool IsRunning => Stage != PartyJoinStage.Idle && Stage != PartyJoinStage.Following;

        /// <summary>
        /// Começa o encontro. <paramref name="playCutscene"/> = false quando o vídeo já tocou fora daqui
        /// (ex.: o encontro de meditação do feat/meditating-npc) ou quando não existe arquivo.
        /// Devolve false se o parceiro já está no grupo (modal já visto) ou o fluxo já está rodando.
        /// </summary>
        public bool Begin(Chapter01TrilogyProgressState progress, IList<Chapter01DialogueLine> dialogue, bool playCutscene,
            string memberId = PartyCompanionIds.ValeriusKorr)
        {
            if (IsRunning) return false;
            string resolvedId = string.IsNullOrEmpty(memberId) ? PartyCompanionIds.ValeriusKorr : memberId;
            // Já no grupo e o modal deste membro já foi visto: nada a mostrar. (Recrutado por outro caminho sem ver o modal ainda mostra.)
            if (progress != null && progress.IsPartyMember(resolvedId) && progress.HasSeenPartyJoinModal(resolvedId)) return false;
            MemberId = resolvedId;
            _lines.Clear();
            bool dialogueAlreadySeen = progress != null && progress.HasSeenPartyDialogue(MemberId);
            if (dialogue != null && !dialogueAlreadySeen)
                for (int i = 0; i < dialogue.Count; i++)
                    if (dialogue[i] != null && !string.IsNullOrWhiteSpace(dialogue[i].Text)) _lines.Add(dialogue[i]);
            DialogueIndex = 0;
            _progress = progress;

            if (playCutscene) SetStage(PartyJoinStage.Cutscene);
            else EnterAfterCutscene();
            return true;
        }

        private Chapter01TrilogyProgressState _progress;

        /// <summary>Vídeo terminou, foi pulado, falhou ou não existe: segue no mesmo frame.</summary>
        public bool NotifyCutsceneFinished()
        {
            if (Stage != PartyJoinStage.Cutscene) return false;
            EnterAfterCutscene();
            return true;
        }

        private void EnterAfterCutscene()
        {
            if (_lines.Count > 0) SetStage(PartyJoinStage.Dialogue);
            else EnterJoinModal();
        }

        /// <summary>Avança uma fala. No fim do diálogo abre o modal na hora.</summary>
        public bool AdvanceDialogue()
        {
            if (Stage != PartyJoinStage.Dialogue) return false;
            DialogueIndex++;
            if (DialogueIndex < _lines.Count)
            {
                StageChanged?.Invoke(Stage); // mesma etapa, nova fala
                return true;
            }
            FinishDialogue();
            return true;
        }

        /// <summary>Pula o resto do diálogo (Esc / botão Pular).</summary>
        public bool SkipDialogue()
        {
            if (Stage != PartyJoinStage.Dialogue) return false;
            FinishDialogue();
            return true;
        }

        private void FinishDialogue()
        {
            if (_progress != null) _progress.MarkPartyDialogueSeen(MemberId);
            EnterJoinModal();
        }

        private void EnterJoinModal()
        {
            if (_progress != null) _progress.AddPartyMember(MemberId);
            SetStage(PartyJoinStage.JoinModal);
            MemberJoined?.Invoke(MemberId);
        }

        /// <summary>Fechou o modal (Continuar ou Ver Controle da IA): o parceiro passa a seguir.</summary>
        public bool CloseJoinModal()
        {
            if (Stage != PartyJoinStage.JoinModal) return false;
            if (_progress != null) _progress.MarkPartyJoinModalSeen(MemberId);
            SetStage(PartyJoinStage.Following);
            return true;
        }

        /// <summary>Carregou um save com o parceiro já no grupo: vai direto para "seguir".</summary>
        public void RestoreFollowing(string memberId = PartyCompanionIds.ValeriusKorr)
        {
            MemberId = memberId;
            _lines.Clear();
            DialogueIndex = 0;
            SetStage(PartyJoinStage.Following);
        }

        private void SetStage(PartyJoinStage s)
        {
            Stage = s;
            StageChanged?.Invoke(s);
        }
    }

    /// <summary>Passos do tutorial completo do Novo Herói na Party (IA, Equipar, Auto Lvl Up, Skills e Afinidade; flag em Chapter01TrilogyProgressState.PartnerAiTutorialSeen).</summary>
    public sealed class PartnerAiTutorialFlow
    {
        public const int StepCount = 7;
        public int Step { get; private set; } = -1;
        public bool IsActive => Step >= 0 && Step < StepCount;

        public static bool ShouldAutoStart(Chapter01TrilogyProgressState progress) =>
            progress != null && !progress.PartnerAiTutorialSeen && progress.IsPartyMember(PartyCompanionIds.ValeriusKorr);

        public bool Start(Chapter01TrilogyProgressState progress, bool force = false)
        {
            if (IsActive) return false;
            if (!force && !ShouldAutoStart(progress)) return false;
            Step = 0;
            return true;
        }

        /// <summary>Avança; devolve true se terminou agora (e grava a flag).</summary>
        public bool Next(Chapter01TrilogyProgressState progress)
        {
            if (!IsActive) return false;
            Step++;
            if (Step < StepCount) return false;
            Finish(progress);
            return true;
        }

        public void Skip(Chapter01TrilogyProgressState progress)
        {
            if (!IsActive) return;
            Finish(progress);
        }

        private void Finish(Chapter01TrilogyProgressState progress)
        {
            Step = -1;
            if (progress != null) progress.PartnerAiTutorialSeen = true;
        }
    }
}
