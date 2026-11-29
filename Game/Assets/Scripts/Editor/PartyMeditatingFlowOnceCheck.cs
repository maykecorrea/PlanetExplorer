using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Party;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Integração party-join × meditating-npc: gatilho do morro + vídeo (ausente → MissingFile) → UM diálogo (caixa
    /// emoldurada, balões desligados) → modal → seguir. Repete o gatilho/socket e confere que nada roda 2×.
    /// Batch: -executeMethod PlanetDiscover.Editor.PartyMeditatingFlowOnceCheck.RunBatch (log: [FlowOnce]).
    /// </summary>
    public static class PartyMeditatingFlowOnceCheck
    {
        public static void RunBatch()
        {
            int code = 0;
            try { Run(); Debug.Log("[FlowOnce] OK"); }
            catch (Exception ex) { Debug.LogError("[FlowOnce] FALHA: " + ex); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static void Expect(bool ok, string what)
        {
            Debug.Log($"[FlowOnce] {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) throw new Exception(what);
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioA.unity", OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            Expect(ctrl != null, "controller na cena A");
            var session = new GameSession();
            session.Journey.HeroCreated = true;
            session.Journey.HeroName = "Kael";
            ctrl.InitializeRuntime(session, createHudAndModals: true);
            var party = ctrl.Party;
            var prog = session.Chapter01Trilogy;
            Expect(party != null, "diretor da party criado");
            Expect(party.IsHookedToMeditatingIntro, "diretor inscrito em ValeriusPartyJoinRequested (reflexão → evento real)");
            Expect(ctrl.MeditationHill != null, "morro da meditação existe");
            Expect(ctrl.PartyOwnsEncounterDialogue, "party é dona do diálogo do encontro");

            int joinRequests = 0, sceneCompleted = 0, dialogueStarts = 0, modalOpens = 0;
            Action<KharDunSceneRuntimeController> onJoin = c => joinRequests++;
            Action<KharDunSceneRuntimeController, StoryCutsceneOutcome, bool> onScene = (c, o, s) => sceneCompleted++;
            KharDunSceneRuntimeController.ValeriusPartyJoinRequested += onJoin;
            KharDunSceneRuntimeController.ValeriusEncounterSceneCompleted += onScene;
            party.Flow.StageChanged += st =>
            {
                if (st == PartyJoinStage.Dialogue && party.Flow.DialogueIndex == 0) dialogueStarts++;
                if (st == PartyJoinStage.JoinModal) modalOpens++;
            };
            try
            {
                // 1ª vez: gatilho do morro → vídeo (sem arquivo no projeto → MissingFile no mesmo frame)
                ctrl.PlayValeriusIntroCutscene();
                Expect(ctrl.BalloonDialogue == null || !ctrl.BalloonDialogue.IsActive, "balões do meditating-npc desligados");
                Expect(!SpeechBalloonDialogueOverlay.AnyActive, "nenhum balão ativo");
                Expect(sceneCompleted == 1 && joinRequests == 1, $"cena completa 1× e pedido de entrada 1× ({sceneCompleted}/{joinRequests})");
                Expect(party.Flow.Stage == PartyJoinStage.Dialogue, "caixa de diálogo emoldurada abriu");
                Expect(party.Dialogue != null && party.Dialogue.IsOpen, "PartyDialogueBoxPanel visível");
                int lines = party.Flow.Lines.Count;
                Expect(lines > 0, $"falas canônicas ({lines})");
                Expect(prog.HasWatchedCutscene(ValeriusEncounterDialogue.DialogueSeenId), "id do diálogo dos balões marcado (não retoma por eles)");

                // repetir enquanto o diálogo está aberto: nada novo
                ctrl.StartValeriusEncounterDialogue();
                ctrl.BeginValeriusPartyJoin();
                Expect(dialogueStarts == 1, "diálogo não reinicia com o fluxo rodando");

                for (int i = 0; i < lines + 2 && party.Flow.Stage == PartyJoinStage.Dialogue; i++) party.Flow.AdvanceDialogue();
                Expect(party.Flow.Stage == PartyJoinStage.JoinModal, "fim do diálogo → modal");
                Expect(prog.IsPartyMember(PartyCompanionIds.ValeriusKorr) && prog.ValeriusKorrRecruited, "Valerius no grupo");
                party.CloseJoinModal(openAiPanel: false);
                Expect(party.Flow.Stage == PartyJoinStage.Following, "segue o herói");

                // 2ª vez: gatilho, socket (F) e retomada — nada roda de novo
                ctrl.PlayValeriusIntroCutscene();
                ctrl.StartValeriusEncounterDialogue();
                ctrl.BeginValeriusPartyJoin();
                Expect(party.ContinueAfterExternalCutscene() == false, "gancho recusa (membro + modal visto)");
                Expect(!MeditatingMentorCutsceneRules.ShouldTriggerIntro(true, false,
                    prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId), prog.ValeriusKorrRecruited, false),
                    "gatilho do morro não dispara mais");
                Expect(!MeditatingMentorCutsceneRules.ShouldPlayEncounterDialogue(prog), "retomada pelos balões desligada");
                Expect(dialogueStarts == 1 && modalOpens == 1, $"diálogo 1× e modal 1× ({dialogueStarts}/{modalOpens})");
                Expect(party.Flow.Stage == PartyJoinStage.Following, "continua seguindo");
                Expect(!SpeechBalloonDialogueOverlay.AnyActive, "balões nunca abriram");
                Debug.Log($"[FlowOnce] resumo: joinRequests={joinRequests} sceneCompleted={sceneCompleted} dialogue={dialogueStarts} modal={modalOpens} lines={lines}");
            }
            finally
            {
                KharDunSceneRuntimeController.ValeriusPartyJoinRequested -= onJoin;
                KharDunSceneRuntimeController.ValeriusEncounterSceneCompleted -= onScene;
            }
        }
    }
}
