using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Diretor da party em Khar-Dûn (um por cena, no mesmo GameObject do KharDunSceneRuntimeController):
    /// encontro com Valerius (vídeo → diálogo → modal "entrou no grupo" → seguir), seguir o herói com A*,
    /// painel/HUD/tutorial do Controle da IA. Gancho para o feat/meditating-npc:
    /// <see cref="ContinueAfterExternalCutscene"/> (o vídeo já tocou lá) e os eventos estáticos.
    /// </summary>
    public sealed class PartyCompanionDirector : MonoBehaviour
    {
        // ---------- Atalho do painel ----------
        /// <summary>Tecla padrão do Controle da IA. Livre no DesktopInputRouter e no InputBindingMap (rebind).</summary>
        /// <summary>Tecla padrão do Controle da IA; a de verdade vem de GameInputBindings (PartyAI).</summary>
        public const Key DefaultAiPanelKey = Key.Y;
        /// <summary>Tecla atual do Controle da IA (GameInputAction.PartyAI, rebindável no menu Atalhos).</summary>
        public static string AiPanelKeyLabel => GameInputBindings.KeycapOf(GameInputAction.PartyAI);

        /// <summary>Tecla do Controle da IA (rebindável) ou D-pad ↑. Usado para FECHAR o painel (o roteador fica quieto com ele aberto).</summary>
        public static bool WasAiPanelKeyPressed() =>
            GameInputBindings.WasPressed(GameInputAction.PartyAI) || WasAiPanelGamepadPressed();

        /// <summary>D-pad ↑ (livre no mapa). Abrir pelo teclado é do GameplayShortcutRouter (um listener só).</summary>
        public static bool WasAiPanelGamepadPressed()
        {
            var gp = Gamepad.current;
            return gp != null && gp.dpad.up.wasPressedThisFrame;
        }

        // ---------- Vídeo do encontro ----------
        /// <summary>
        /// Arquivos aceitos para o vídeo do encontro, em ordem: o do feat/meditating-npc e o cue da 1ª fala
        /// (Chapter01KharDunState.ValeriusEncounterVideoCueId). Nenhum existe ainda: segue direto para o diálogo.
        /// </summary>
        public static readonly string[] ValeriusVideoCandidates =
        {
            "Cutscenes/valerius_korr_intro.mp4",
            "Videos/" + Chapter01KharDunState.ValeriusEncounterVideoCueId + ".mp4"
        };

        public const string ValeriusSceneNpcName = "NPC_ValeriusKorr_Leste";
        public const string ValeriusSocketName = "Socket_Personagem_Leste";

        // ---------- Eventos para outras features ----------
        /// <summary>Qualquer etapa do encontro mudou (vídeo/diálogo/modal/seguir).</summary>
        public static event Action<PartyJoinStage> JoinStageChanged;
        /// <summary>Um parceiro entrou no grupo (id de PartyCompanionIds).</summary>
        public static event Action<string> PartnerJoined;

        public static PartyCompanionDirector Active { get; private set; }

        public KharDunSceneRuntimeController Scene { get; private set; }
        public PartyJoinFlow Flow { get; } = new PartyJoinFlow();
        public PartnerAiTutorialFlow Tutorial { get; } = new PartnerAiTutorialFlow();
        public PartyDialogueBoxPanel Dialogue { get; private set; }
        public PartyJoinModalPanel JoinModal { get; private set; }
        public PartnerAiControlPanel AiPanel { get; private set; }
        public PartnerAiTutorialOverlay TutorialOverlay { get; private set; }
        public HudPartyFrame HudFrame { get; private set; }
        public PartnerPortraitRig ValeriusPortrait { get; private set; }
        public PartnerPortraitRig HeroPortrait { get; private set; }
        /// <summary>Retrato do Valerius na caixa de diálogo: render da malha dele, fundo transparente (sem moldura).</summary>
        public PartnerPortraitRig ValeriusDialoguePortrait { get; private set; }

        /// <summary>True quando há ao menos um companheiro ATIVO em PlayerSquad (ou antes de o squad ser sincronizado em testes).</summary>
        public bool HasActiveCompanionInSquad
        {
            get
            {
                if (Session?.PlayerSquad == null) return IsValeriusInParty;
                if (Session.PlayerSquad.Count > 1) return true;
                // Se Valerius foi movido para Reserva (OFF), não deve aparecer nem agir no mundo 3D
                if (Session.ReserveSquad != null && Session.ReserveSquad.Count > 0) return false;
                return IsValeriusInParty;
            }
        }

        /// <summary>O diretor move o parceiro (o seguir antigo do controlador de cena fica desligado).</summary>
        public bool OwnsPartnerMovement =>
            Scene != null && Scene.PartnerTransform != null && Scene.PartnerTransform.gameObject.activeInHierarchy
            // Antes exigia o Valerius no grupo: com só o Kael/Aelira de companheiro (parceiro de mundo antes do Valerius entrar),
            // ou depois do [TAB] quando o corpo de parceiro passa a ser o do avatar/antigo líder, ninguém levava o parceiro
            // até o alvo de combate e ele só seguia o herói sem lutar. Basta o corpo de parceiro ser um membro ativo da party.
            && HasActiveCompanionInSquad && Scene.IsActorActiveInParty(Scene.PartnerTransform);
        public bool IsValeriusInParty => Progress != null && Progress.IsPartyMember(PartyCompanionIds.ValeriusKorr);

        private GameSession Session => Scene != null ? Scene.Session : null;
        private Chapter01TrilogyProgressState Progress => Session?.Chapter01Trilogy;
        private string ActiveAccountId => Scene?.Session?.ActiveAccountId;
        private PartnerAiSettings Settings
        {
            get
            {
                var p = Progress;
                if (p == null) return null;
                if (p.PartnerAi == null) p.EnsurePartyData();
                return p.PartnerAi;
            }
        }

        private bool _uiBuilt;
        private bool _tutorialPendingAfterModal;

        public static PartyCompanionDirector Ensure(KharDunSceneRuntimeController scene, Transform hudCanvasRoot)
        {
            if (scene == null) return null;
            var d = scene.GetComponent<PartyCompanionDirector>() ?? scene.gameObject.AddComponent<PartyCompanionDirector>();
            d.Bind(scene, hudCanvasRoot);
            return d;
        }

        public void Bind(KharDunSceneRuntimeController scene, Transform hudCanvasRoot)
        {
            var e = BindCore(scene, hudCanvasRoot, false);
            while (e.MoveNext()) { }
        }

        /// <summary>Mesmo Bind, um frame entre a UI do grupo e a restauração do save (sob o loading, t563u).</summary>
        public static System.Collections.IEnumerator EnsureSliced(KharDunSceneRuntimeController scene, Transform hudCanvasRoot, Action<PartyCompanionDirector> onDone)
        {
            if (scene == null) { onDone?.Invoke(null); yield break; }
            var d = scene.GetComponent<PartyCompanionDirector>() ?? scene.gameObject.AddComponent<PartyCompanionDirector>();
            yield return null;
            var e = d.BindCore(scene, hudCanvasRoot, true);
            while (e.MoveNext()) yield return e.Current;
            onDone?.Invoke(d);
        }

        private System.Collections.IEnumerator BindCore(KharDunSceneRuntimeController scene, Transform hudCanvasRoot, bool sliced)
        {
            Scene = scene;
            Active = this;
            Progress?.EnsurePartyData();
            Flow.StageChanged -= OnStageChanged;
            Flow.StageChanged += OnStageChanged;
            Flow.MemberJoined -= OnMemberJoined;
            Flow.MemberJoined += OnMemberJoined;
            PartnerPortraitRig.ExcludeFromCamera(scene.TacticalCamera);
            if (sliced) { var ui = EnsureUiCore(hudCanvasRoot, true); while (ui.MoveNext()) yield return ui.Current; }
            else EnsureUi(hudCanvasRoot);
            if (sliced) yield return null;
            RestorePartyFromSave();
            if (sliced) yield return null;
            Session?.SyncStoryPartySquadForChapter01();
            HookMeditatingIntroCompleted(true);
        }

        // ---------- Gancho DS-27 (feat/meditating-npc) ----------
        // Aquele branch expõe `public static event Action<KharDunSceneRuntimeController> ValeriusPartyJoinRequested`,
        // disparado no Completed do vídeo de meditação (tocado, pulado, com erro ou ausente). Ainda não está mesclado
        // aqui, então a inscrição é por reflexão: sem o evento é um no-op; com o merge passa a valer sem mudar código.
        public const string MeditatingJoinEventName = "ValeriusPartyJoinRequested";
        private Delegate _meditatingHandler;
        public bool IsHookedToMeditatingIntro => _meditatingHandler != null;

        private void HookMeditatingIntroCompleted(bool on)
        {
            var ev = typeof(KharDunSceneRuntimeController).GetEvent(MeditatingJoinEventName,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (ev == null || ev.EventHandlerType != typeof(Action<KharDunSceneRuntimeController>)) return;
            if (on && _meditatingHandler == null)
            {
                _meditatingHandler = new Action<KharDunSceneRuntimeController>(OnMeditatingJoinRequested);
                ev.AddEventHandler(null, _meditatingHandler);
            }
            else if (!on && _meditatingHandler != null)
            {
                ev.RemoveEventHandler(null, _meditatingHandler);
                _meditatingHandler = null;
            }
        }

        /// <summary>Vídeo de meditação acabou/foi pulado: diálogo → modal no mesmo frame, sem clique extra.</summary>
        private void OnMeditatingJoinRequested(KharDunSceneRuntimeController scene)
        {
            if (scene != null && Scene != null && scene != Scene) return;
            ContinueAfterExternalCutscene();
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            HookMeditatingIntroCompleted(false);
            PartyUiInputGate.Set("dialogue", false);
            PartyUiInputGate.Set("join-modal", false);
            PartyUiInputGate.Set("ai-panel", false);
            PartyUiInputGate.Set("ai-tutorial", false);
        }

        // ======================================================================================
        // UI
        // ======================================================================================
        public void EnsureUi(Transform hudCanvasRoot)
        {
            var e = EnsureUiCore(hudCanvasRoot, false);
            while (e.MoveNext()) { }
        }

        /// <summary>Mesma UI; fatiada (t564u) cede um frame entre retrato, diálogo, modal de entrada, painel de IA e tutorial.</summary>
        private System.Collections.IEnumerator EnsureUiCore(Transform hudCanvasRoot, bool sliced)
        {
            AttachHud(hudCanvasRoot);
            if (_uiBuilt) yield break;
            _uiBuilt = true;
            UguiEventSystemBootstrap.Ensure();

            // Retratos 2D oficiais (ICONES PERSONAGENS - MONSTROS BOSS) substituem o rig 3D bugado.
            if (sliced) { PlanetDiscover.Presentation.Loading.FrameTag.Init = "party.portrait"; yield return null; }

            Dialogue = gameObject.AddComponent<PartyDialogueBoxPanel>();
            Dialogue.Build(transform);
            Dialogue.AdvanceRequested += OnDialogueAdvance;
            Dialogue.SkipRequested += OnDialogueSkip;
            if (sliced) { PlanetDiscover.Presentation.Loading.FrameTag.Init = "party.dialogue"; yield return null; }

            JoinModal = gameObject.AddComponent<PartyJoinModalPanel>();
            JoinModal.Build(transform);
            JoinModal.ContinueClicked += () => CloseJoinModal(openAiPanel: false);
            JoinModal.OpenAiPanelClicked += () => CloseJoinModal(openAiPanel: true);
            if (sliced) { PlanetDiscover.Presentation.Loading.FrameTag.Init = "party.join"; yield return null; }

            AiPanel = gameObject.AddComponent<PartnerAiControlPanel>();
            AiPanel.Build(transform);
            AiPanel.Closed += OnAiPanelClosed;
            AiPanel.MemberCardClicked += OnAiPanelMemberCardClicked;
            if (sliced) { PlanetDiscover.Presentation.Loading.FrameTag.Init = "party.ai"; yield return null; }

            TutorialOverlay = gameObject.AddComponent<PartnerAiTutorialOverlay>();
            TutorialOverlay.Build(transform);
            TutorialOverlay.NextClicked += OnTutorialNext;
            TutorialOverlay.SkipClicked += OnTutorialSkip;
            TutorialOverlay.LiveTargetResolver = ResolveLiveTutorialTarget;
            TutorialOverlay.CanHandleConfirmKey = () => !IsOtherMenuOrModalOpenForTutorial();
            TutorialOverlay.CanHandleCancelKey = () =>
                (AiPanel == null || (!AiPanel.IsOpen && AiPanel.ClosedOnFrame != Time.frameCount))
                && !IsOtherMenuOrModalOpenForTutorial();

            AttachHud(hudCanvasRoot);
        }

        /// <summary>Quadro do parceiro no HUD (pode chegar depois do resto da UI).</summary>
        public void AttachHud(Transform hudCanvasRoot)
        {
            if (hudCanvasRoot == null || (HudFrame != null && HudFrame.Root != null)) return;
            HudFrame = HudPartyFrame.Build(hudCanvasRoot);
            HudFrame.Clicked += ToggleAiPanel;
            HudFrame.SetVisible(IsValeriusInParty);
        }

        private Texture2D LoadValeriusPortrait2D()
        {
            return CharacterPortraitView.LoadPreferred("valerius_korr")
                ?? Resources.Load<Texture2D>(CharacterPortraitCatalog.ResourcePathForPortraitId(CharacterPortraitCatalog.ValeriusPortraitId));
        }

        private Texture2D LoadHeroPortrait2D()
        {
            bool isFemale = Session?.Avatar != null && Session.Avatar.IsConfigured
                ? Session.Avatar.IsFemale
                : (Session?.Journey != null
                    ? Session.Journey.HeroIsFemale
                    : GameSettingsManager.HeroGender == HeroProtagonistGender.Female);
            string pid = Session != null ? Session.HeroPortraitId : CharacterPortraitCatalog.ActivePlayerPortraitId;
            CharacterPortraitCatalog.BindActiveHero(pid, isFemale);
            return CharacterPortraitView.LoadPreferred(pid)
                ?? CharacterPortraitView.LoadPreferredPlayer(pid, isFemale);
        }

        /// <summary>Compatibilidade com capturas/testes em batch (retratos agora são 2D instantâneos).</summary>
        public void RenderDialoguePortraitsNow(float advanceSeconds = 0.35f)
        {
            // Retratos 2D não precisam de renderização de câmera 3D.
        }

        // ======================================================================================
        // Encontro → party
        // ======================================================================================
        /// <summary>F em Valerius (Socket_Personagem_Leste): vídeo (se existir) → diálogo → modal → seguir.</summary>
        public bool BeginValeriusEncounter()
        {
            string video = ResolveValeriusVideo();
            if (!Flow.Begin(Progress, BuildDialogue(), playCutscene: video != null)) return false;
            if (video != null) PlayCutscene(video);
            return true;
        }

        /// <summary>
        /// Gancho para o encontro de meditação (feat/meditating-npc): chame no Completed do vídeo (tocado, pulado,
        /// com erro ou ausente). Abre o diálogo e, ao fim dele, o modal — sem esperar nenhum clique extra.
        /// </summary>
        public bool ContinueAfterExternalCutscene()
        {
            bool ok;
            if (Flow.Stage == PartyJoinStage.Cutscene) ok = Flow.NotifyCutsceneFinished();
            else ok = Flow.Begin(Progress, BuildDialogue(), playCutscene: false);
            if (IsValeriusInParty && Progress != null && Progress.ValeriusJoinModalSeen)
                Scene?.NotifyCompanionsHeroRelocated(CompanionRelocateReason.CutsceneEnd);
            return ok;
        }

        /// <summary>Versão estática do gancho (para quem não tem referência ao diretor).</summary>
        public static bool NotifyExternalCutsceneFinished() => Active != null && Active.ContinueAfterExternalCutscene();

        public static string ResolveValeriusVideo()
        {
            foreach (var rel in ValeriusVideoCandidates)
            {
                string full = CutsceneVideoOverlayController.ResolveVideoAbsolutePath(rel);
                if (File.Exists(full)) return rel;
            }
            return null;
        }

        private List<Chapter01DialogueLine> BuildDialogue()
        {
            string hero = Session?.Journey != null && !string.IsNullOrWhiteSpace(Session.Journey.HeroName) ? Session.Journey.HeroName
                : Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0].Name : null;
            return Chapter01KharDunState.BuildValeriusEncounterDialogue(hero);
        }

        private void PlayCutscene(string relPath)
        {
            var overlay = Scene.CutsceneVideoOverlay != null ? Scene.CutsceneVideoOverlay
                : (Scene.GetComponent<CutsceneVideoOverlayController>() ?? Scene.gameObject.AddComponent<CutsceneVideoOverlayController>());
            Scene.CutsceneVideoOverlay = overlay;
            // fim, pulo (Esc) ou falha: o callback segue no mesmo frame para o diálogo (sem intervalo)
            overlay.TryPlayCutscene(relPath, () => Flow.NotifyCutsceneFinished());
        }

        private void OnStageChanged(PartyJoinStage stage)
        {
            switch (stage)
            {
                case PartyJoinStage.Dialogue:
                    ShowCurrentDialogueLine();
                    break;
                case PartyJoinStage.JoinModal:
                    Dialogue?.Close();
                    OpenJoinModal();
                    break;
                case PartyJoinStage.Following:
                    Dialogue?.Close();
                    JoinModal?.Hide();
                    break;
            }
            try { JoinStageChanged?.Invoke(stage); } catch (Exception ex) { Debug.LogException(ex); }
        }

        private void ShowCurrentDialogueLine()
        {
            var line = Flow.CurrentLine;
            if (line == null || Dialogue == null) return;
            string heroName = Session?.Journey != null && !string.IsNullOrWhiteSpace(Session.Journey.HeroName) ? Session.Journey.HeroName
                : Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0].Name : "Kael";
            Texture valTex = LoadValeriusPortrait2D();
            Texture heroTex = LoadHeroPortrait2D();
            Dialogue.SetPortraits(valTex, heroTex, heroName);
            bool firstLine = !Dialogue.IsOpen;
            Dialogue.ShowLine(line, Flow.DialogueIndex, Flow.Lines.Count);
            if (firstLine) FaceSpeakers();
            UpdatePortraitRates();
        }

        private void FaceSpeakers()
        {
            var hero = Scene?.HeroTransform;
            var npc = FindValeriusActor();
            if (hero == null || npc == null) return;
            Scene.FaceHeroTowards(npc.position);
            Vector3 d = hero.position - npc.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) npc.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        /// <summary>Clique/F/Enter: completa a fala ou passa para a próxima.</summary>
        public void OnDialogueAdvance()
        {
            if (Dialogue == null || Flow.Stage != PartyJoinStage.Dialogue) return;
            if (Dialogue.CompleteTyping()) return; // 1º clique completa a fala
            Flow.AdvanceDialogue();
            if (Flow.Stage == PartyJoinStage.Dialogue) ShowCurrentDialogueLine();
        }

        public void OnDialogueSkip()
        {
            if (Flow.Stage == PartyJoinStage.Dialogue) Flow.SkipDialogue();
        }

        private void OnMemberJoined(string memberId)
        {
            // Mantém o roster/legendários do backend coerentes com a party do mapa
            var s = Session;
            if (s != null)
            {
                if (s.Party != null && !s.Party.Contains("party_valerius")) s.Party.TryAddMember("party_valerius", out _);
                if (s.MainStory != null && !s.MainStory.RecruitedLegendaryIds.Contains(PartyCompanionIds.ValeriusLegendaryId))
                    s.MainStory.RecruitedLegendaryIds.Add(PartyCompanionIds.ValeriusLegendaryId);
                s.EnsureValeriusKorrInPlayerSquad();
            }
            AdoptValeriusAsPartner(snapNearHero: false);
            Scene?.RefreshProgressVisuals(); // objetivo novo no rastreador (sem toast: a notícia é o modal)
            try { PartnerJoined?.Invoke(memberId); } catch (Exception ex) { Debug.LogException(ex); }
        }

        public PartyJoinModalContent BuildJoinContent()
        {
            var p = Progress;
            bool fromData;
            string lore = PartyCompanionLore.LoreLine(PartyCompanionIds.ValeriusLegendaryId, out fromData);
            return new PartyJoinModalContent
            {
                Name = PartyCompanionIds.ValeriusDisplayName,
                Title = PartyCompanionLore.Title(PartyCompanionIds.ValeriusLegendaryId),
                SlotLabel = PartyCompanionLore.SlotLabel(p, PartyCompanionIds.ValeriusKorr),
                LoreLine = lore,
                LoreFromStoryData = fromData,
                NextObjective = p != null && !string.IsNullOrEmpty(p.ActiveObjectiveText) ? p.ActiveObjectiveText : Chapter01TrilogyProgressState.ValeriusLeapOfFaithObjectiveText
            };
        }

        private void OpenJoinModal()
        {
            if (JoinModal == null) return;
            JoinModal.Show(BuildJoinContent(), LoadValeriusPortrait2D());
        }

        /// <summary>Continuar (false) ou Ver Controle da IA (true).</summary>
        public void CloseJoinModal(bool openAiPanel)
        {
            if (Flow.Stage != PartyJoinStage.JoinModal) return;
            bool firstTime = Progress != null && !Progress.ValeriusJoinModalSeen;
            Flow.CloseJoinModal();
            Scene?.SnapPartnerNearHeroIfFar(8f);
            if (openAiPanel)
            {
                OpenAiPanel();
                if (UserTutorialPersistence.HasSeen(UserTutorialId.PartnerAi, ActiveAccountId))
                {
                    if (Progress != null && !Progress.PartnerAiTutorialSeen)
                    {
                        Progress.PartnerAiTutorialSeen = true;
                        Scene?.NotifyPartyTutorialClosedForMissionGuide();
                    }
                }
                else if (Tutorial.Start(Progress))
                {
                    UserTutorialPersistence.MarkSeen(UserTutorialId.PartnerAi, ActiveAccountId);
                    ShowTutorialStep(2); // já está no painel: começa pelos modos
                }
            }
            else if (firstTime)
            {
                _tutorialPendingAfterModal = true;
            }
        }

        /// <summary>Retratos renderizam todo quadro só com diálogo/modal/painel abertos; com só o HUD, 1 a cada 3.</summary>
        public void UpdatePortraitRates()
        {
            bool bigUi = (Dialogue != null && Dialogue.IsOpen) || (JoinModal != null && JoinModal.IsOpen) || (AiPanel != null && AiPanel.IsOpen);
            bool hud = HudFrame != null && HudFrame.Root != null && HudFrame.Root.gameObject.activeInHierarchy;
            ValeriusPortrait?.SetRenderRate(bigUi ? 1 : hud ? 3 : 0);
            HeroPortrait?.SetRenderRate((Dialogue != null && Dialogue.IsOpen) || (AiPanel != null && AiPanel.IsOpen) ? 1 : 0);
            ValeriusDialoguePortrait?.SetRenderRate(Dialogue != null && Dialogue.IsOpen ? 1 : 0);
        }

        // ======================================================================================
        // Controle da IA + tutorial
        // ======================================================================================
        /// <summary>
        /// Constrói o card de visualização de qualquer membro da party (líder controlado no topo ou aliado na barra lateral).
        /// Respeita a troca dinâmica de líder via [TAB] (Protagonista ↔ Valerius Korr ↔ demais membros).
        /// </summary>
        public static PartyMemberView BuildLeaderMemberView(GameSession s, CombatUnitState hero = null)
        {
            var h = hero;
            if (h == null && s?.PlayerSquad != null && s.PlayerSquad.Count > 0)
                h = s.PlayerSquad[0];
            return BuildUnitMemberView(s, h, isLeader: true, valeriusPortraitTex: null);
        }

        private static PartyMemberView BuildUnitMemberView(
            GameSession s,
            CombatUnitState u,
            bool isLeader,
            Texture valeriusPortraitTex)
        {
            bool female = PartyLeaderSwitchRules.ResolveUnitIsFemale(u, s?.Journey != null && s.Journey.HeroIsFemale);
            bool isProtag = u == null || PartyLeaderSwitchRules.IsProtagonistUnit(u);

            string name;
            string role;
            string memberId;
            if (isProtag)
            {
                name = s?.Journey != null && !string.IsNullOrWhiteSpace(s.Journey.HeroName)
                    ? s.Journey.HeroName.Trim()
                    : (u != null && !string.IsNullOrWhiteSpace(u.Name) ? u.Name.Trim() : (female ? "Aelira" : "Kael"));
                string cls = ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(female);
                role = isLeader ? "Líder · " + cls : cls;
                memberId = "hero";
            }
            else
            {
                name = !string.IsNullOrWhiteSpace(u.Name) ? u.Name.Trim() : PartyCompanionIds.ValeriusDisplayName;
                string title = !string.IsNullOrWhiteSpace(u.ArcanaClassId)
                    ? PartyCompanionLore.Title(u.ArcanaClassId)
                    : u.ActiveJob.ToString();
                role = isLeader ? "Líder · " + title : title;
                memberId = !string.IsNullOrWhiteSpace(u.UnitId) ? u.UnitId : PartyCompanionIds.ValeriusKorr;
            }

            string portraitKey = PlanetDiscover.Presentation.UI.PartyPortraitResolver.ResolveKey(
                u,
                s != null ? s.HeroPortraitId : CharacterPortraitCatalog.SanitizePortraitId(null, female),
                female,
                s?.Avatar,
                isLeader ? 0 : -1);
            bool isValerius = !isProtag && (
                string.Equals(memberId, "party_valerius", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(memberId, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(u?.ArcanaClassId, PartyCompanionIds.ValeriusLegendaryId, StringComparison.OrdinalIgnoreCase));

            return new PartyMemberView
            {
                MemberId = memberId,
                Name = name,
                Role = role,
                Hp = u != null ? u.CurrentHp : 0,
                MaxHp = u != null ? u.MaxHp : 0,
                IsLeader = isLeader,
                IsDowned = u != null && (u.IsDowned || u.CurrentHp <= 0),
                Portrait = isValerius ? valeriusPortraitTex : null,
                PortraitKey = isValerius ? "valerius_korr" : portraitKey,
                RoleIcon = PartyLeaderSwitchRules.ResolveRoleIconForUnit(u),
                Mp = u != null ? u.CurrentMp : 0,
                MaxMp = u != null ? u.MaxMp : 0,
                Hunger01 = isLeader && u != null ? u.Hunger01 : 1f,
                Thirst01 = isLeader && u != null ? u.Thirst01 : 1f,
                HasSurvivalData = isLeader && u != null,
                DiedFromSurvival = isLeader && u != null && u.DiedFromStarvationOrDehydration,
                Level = u != null ? u.Level : 0,
                Buffs = PlanetDiscover.Presentation.Party.HudPartyFrame.CollectBuffs(u)
            };
        }

        public List<PartyMemberView> BuildMemberViews()
        {
            var list = new List<PartyMemberView>();
            var s = Session;
            if (s?.PlayerSquad != null && s.PlayerSquad.Count > 0)
            {
                for (int i = 0; i < s.PlayerSquad.Count; i++)
                {
                    var u = s.PlayerSquad[i];
                    if (u == null) continue;
                    list.Add(BuildUnitMemberView(s, u, isLeader: i == 0, valeriusPortraitTex: LoadValeriusPortrait2D()));
                }
            }
            if (list.Count <= 1 && IsValeriusInParty && HasActiveCompanionInSquad && s?.PlayerSquad != null && s.PlayerSquad.Count > 1)
                list.Add(BuildValeriusView());
            return list;
        }

        /// <summary>Chamado imediatamente quando o jogador troca de personagem controlado com [TAB].</summary>
        public void OnPartyLeaderSwapped()
        {
            _path.Clear();
            _pathIdx = 0;
            _repathTimer = 0f;
            _stuckTimer = 0f;
            RefreshHud();
            if (AiPanel != null && AiPanel.IsOpen)
                AiPanel.RefreshMembers(BuildMemberViews());
            if (Tutorial.IsActive && Tutorial.Step == 0)
            {
                Tutorial.Next(Progress);
                ShowTutorialStep(Tutorial.Step);
            }
        }

        private bool IsOtherMenuOrModalOpenForTutorial()
        {
            if (Dialogue != null && Dialogue.IsOpen) return true;
            if (JoinModal != null && JoinModal.IsOpen) return true;
            return Scene != null && Scene.IsAnyNonPartyModalOpen;
        }

        public PartyMemberView BuildValeriusView()
        {
            var s = Session;
            var u = s?.PlayerSquad != null && s.PlayerSquad.Count > 1 ? s.PlayerSquad[1] : null;
            return new PartyMemberView
            {
                MemberId = PartyCompanionIds.ValeriusKorr,
                Name = PartyCompanionIds.ValeriusDisplayName,
                Role = PartyCompanionLore.Title(PartyCompanionIds.ValeriusLegendaryId),
                Hp = u != null ? u.CurrentHp : 0,
                MaxHp = u != null ? u.MaxHp : 0,
                IsDowned = u != null && (u.IsDowned || u.CurrentHp <= 0),
                Portrait = LoadValeriusPortrait2D(),
                Mp = u != null ? u.CurrentMp : 0,
                MaxMp = u != null ? u.MaxMp : 0,
                PortraitKey = "valerius_korr",
                RoleIcon = "tank",
                Hunger01 = 1f,
                Thirst01 = 1f,
                HasSurvivalData = false,
                DiedFromSurvival = false,
                Level = u != null ? u.Level : 0,
                Buffs = PlanetDiscover.Presentation.Party.HudPartyFrame.CollectBuffs(u)
            };
        }

        public void ToggleAiPanel()
        {
            if (AiPanel == null) return;
            if (AiPanel.IsOpen) AiPanel.Close();
            else OpenAiPanel();
        }

        public void OpenAiPanel()
        {
            bool hasActiveCompanions = HasActiveCompanionInSquad
                && (IsValeriusInParty || (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 1));
            if (AiPanel == null || !hasActiveCompanions) return;
            Scene?.CloseGameplayMenus();
            AiPanel.Open(Settings, BuildMemberViews());
            if (Tutorial.IsActive && Tutorial.Step == 1) { Tutorial.Next(Progress); ShowTutorialStep(Tutorial.Step); }
        }

        private void OnAiPanelClosed() => UpdatePortraitRates();

        /// <summary>Clique no card da coluna GRUPO: assume o controle desse herói (igual ao [TAB]); o painel continua aberto e atualiza Líder/parceiros.</summary>
        private void OnAiPanelMemberCardClicked(string memberId)
        {
            if (Scene == null || AiPanel == null || !AiPanel.IsOpen) return;
            if (!Scene.TrySwitchControlledPartyMember(memberId)) return;
            AiPanel.RefreshMembers(BuildMemberViews());
        }

        public void StartAiTutorial(bool force = false)
        {
            if (!force && UserTutorialPersistence.HasSeen(UserTutorialId.PartnerAi, ActiveAccountId))
            {
                if (Progress != null && !Progress.PartnerAiTutorialSeen)
                {
                    Progress.PartnerAiTutorialSeen = true;
                    Scene?.NotifyPartyTutorialClosedForMissionGuide();
                }
                return;
            }

            if (Tutorial.Start(Progress, force))
            {
                if (!force)
                    UserTutorialPersistence.MarkSeen(UserTutorialId.PartnerAi, ActiveAccountId);
                ShowTutorialStep(0);
            }
        }

        private void ShowTutorialStep(int step)
        {
            if (TutorialOverlay == null) return;
            // o fluxo pode ter começado em outro passo (atalho "Ver Controle da IA")
            while (Tutorial.IsActive && Tutorial.Step < step) Tutorial.Next(Progress);
            if (!Tutorial.IsActive) { TutorialOverlay.Hide(); return; }
            // Passo 2 destaca o Controle da IA: garante que o painel esteja aberto mesmo se o passo foi acionado diretamente.
            if (Tutorial.Step == 2 && (AiPanel == null || !AiPanel.IsOpen) && IsValeriusInParty)
                OpenAiPanel();
            TutorialOverlay.ShowStep(Tutorial.Step);
        }

        private VisualElement ResolveLiveTutorialTarget(int step)
        {
            var gui = GameplayUiRuntime.Instance;
            if (gui == null && Scene != null)
                gui = Scene.GetComponent<GameplayUiRuntime>();
            var modal = gui != null ? gui.CharacterModal : null;
            if (modal == null || !modal.IsOpen) return null;
            var root = gui.Theme != null ? gui.Theme.Root : null;
            if (root == null) return null;

            switch (step)
            {
                case 3:
                {
                    var bar = root.Q<VisualElement>("party_roster_switcher_bar");
                    if (IsLiveTutorialElementVisible(bar) && !OverlapsTutorialCard(bar)) return bar;
                    var equipTab = root.Q<VisualElement>("char_tab_equipment");
                    return IsLiveTutorialElementVisible(equipTab) ? equipTab : null;
                }
                case 4:
                {
                    var autoBtn = root.Q<VisualElement>("btn_open_auto_levelup_modal");
                    return IsLiveTutorialElementVisible(autoBtn) ? autoBtn : null;
                }
                case 5:
                {
                    if (modal.ActiveTab != CharacterModalTab.SkillTree) return null;
                    var treeScroll = root.Q<VisualElement>("skill_tree_scroll");
                    return IsLiveTutorialElementVisible(treeScroll) ? treeScroll : null;
                }
                default:
                    return null;
            }
        }

        private bool OverlapsTutorialCard(VisualElement el)
        {
            var card = TutorialOverlay != null ? TutorialOverlay.CardElement : null;
            if (el == null || card == null || card.panel == null) return false;
            Rect cardBounds = card.worldBound;
            if (float.IsNaN(cardBounds.width) || cardBounds.width < 4f || cardBounds.height < 4f) return false;
            return el.worldBound.Overlaps(cardBounds);
        }

        private static bool IsLiveTutorialElementVisible(VisualElement el)
        {
            if (el == null || el.panel == null) return false;
            if (el.resolvedStyle.display == DisplayStyle.None) return false;
            Rect wb = el.worldBound;
            return !float.IsNaN(wb.width) && !float.IsNaN(wb.height) && wb.width >= 4f && wb.height >= 4f;
        }

        private void OnTutorialNext()
        {
            if (!Tutorial.IsActive) { TutorialOverlay.Hide(); return; }
            int before = Tutorial.Step;
            bool finished = Tutorial.Next(Progress);
            if (finished)
            {
                UserTutorialPersistence.MarkSeen(UserTutorialId.PartnerAi, ActiveAccountId);
                TutorialOverlay.Hide();
                Scene?.NotifyPartyTutorialClosedForMissionGuide();
                return;
            }
            // passo 2 é o do painel: abre sozinho se o jogador só clicou em Próximo
            if (before == 1 && (AiPanel == null || !AiPanel.IsOpen)) OpenAiPanel();
            // saindo do passo 3 (Modos da IA) para o passo 4 (Ficha [I]): fecha o painel da IA para liberar a tela e [I]
            else if (before == 2 && AiPanel != null && AiPanel.IsOpen) AiPanel.Close();
            TutorialOverlay.ShowStep(Tutorial.Step);
        }

        private void OnTutorialSkip()
        {
            Tutorial.Skip(Progress);
            UserTutorialPersistence.MarkSeen(UserTutorialId.PartnerAi, ActiveAccountId);
            TutorialOverlay?.Hide();
            Scene?.NotifyPartyTutorialClosedForMissionGuide();
        }

        // ======================================================================================
        // Save / parceiro na cena
        // ======================================================================================
        private void RestorePartyFromSave()
        {
            if (!IsValeriusInParty) return;
            Flow.RestoreFollowing();
            // Sempre pelo serviço único: se o placeholder já foi adotado (B/C) ainda assim
            // puxa o parceiro para o herói (antes o Adopt saía cedo e só a morte o movia).
            Scene?.NotifyCompanionsHeroRelocated(CompanionRelocateReason.SaveLoad);
        }

        private Transform FindValeriusActor()
        {
            if (Scene == null) return null;
            return CompanionEscortService.FindExistingPartnerActor(Scene.PartnerTransform);
        }

        /// <summary>
        /// Adota o NPC/placeholder da cena ou instancia um Runtime_Partner se a cena não tiver
        /// (Cenário A na saída da caverna, mapas sem Preview_Korr). Solta poses de morro/joelho.
        /// </summary>
        public void AdoptValeriusAsPartner(bool snapNearHero)
        {
            if (Scene == null) return;
            // O protagonista (Kael/Aelira) ocupa o slot de parceiro até o Valerius entrar: aí ele passa a seguidor extra.
            if (Scene.PartnerTransform == null || Scene.IsPartnerProtagonistActor)
            {
                var existing = CompanionEscortService.FindExistingPartnerActor(null);
                if (existing != null)
                {
                    CompanionEscortService.ReleaseStationaryPoses(existing);
                    Scene.AdoptPartnerActor(existing, PartyCompanionIds.ValeriusLegendaryId);
                }
                else
                {
                    Scene.SpawnRuntimePartnerBesideHero();
                }
            }
            else
            {
                CompanionEscortService.ReleaseStationaryPoses(Scene.PartnerTransform);
            }
            if (snapNearHero) Scene.SnapPartnerNearHero();
        }

        // ======================================================================================
        // Loop
        // ======================================================================================
        private void Update()
        {
            // Diálogo: avanço por clique é do botão invisível; teclado no próprio painel.
            if (_tutorialPendingAfterModal && !PartyUiInputGate.IsBlocking)
            {
                _tutorialPendingAfterModal = false;
                StartAiTutorial();
            }

            SyncWorldPartnerReserveVisibility();

            bool otherModal = Scene != null && Scene.IsAnyNonPartyModalOpen;
            bool canToggle = IsValeriusInParty && HasActiveCompanionInSquad && !otherModal
                             && (Dialogue == null || !Dialogue.IsOpen) && (JoinModal == null || !JoinModal.IsOpen);
            if (canToggle && AiPanel != null && !AiPanel.IsOpen && WasAiPanelGamepadPressed())
                OpenAiPanel();

            RefreshHud();
            if (AiPanel != null && AiPanel.IsOpen && Time.frameCount % 10 == 0) AiPanel.RefreshMembers(BuildMemberViews());
            UpdatePortraitRates();
        }

        /// <summary>Oculta imediatamente o modelo 3D de qualquer companheiro movido para Reserva (por UnitId) e reativa ao lado do herói quando volta à formação.</summary>
        private void SyncWorldPartnerReserveVisibility()
        {
            if (Scene == null) return;
            bool partnerWasActive = Scene.PartnerTransform != null && Scene.PartnerTransform.gameObject.activeSelf;
            Scene.SyncCompanionActorsWithActiveSquad();
            bool partnerNowActive = Scene.PartnerTransform != null && Scene.PartnerTransform.gameObject.activeSelf;
            if (!partnerWasActive && partnerNowActive)
                _path.Clear();
        }

        public void RefreshHud()
        {
            if (HudFrame == null) return;
            bool hasActiveCompanions = HasActiveCompanionInSquad
                && (IsValeriusInParty || (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 1));
            HudFrame.SetVisible(hasActiveCompanions);
            if (hasActiveCompanions && Settings != null)
            {
                // Barra lateral: só os parceiros (o herói já está no cartão de identidade, com o retrato dele).
                var views = BuildMemberViews();
                views.RemoveAll(v => v.IsLeader);
                HudFrame.Refresh(views, Settings.Mode);
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            // Menus NÃO pausam o mundo (t536u): o parceiro só congela nas exceções (cutscene/loading/evento roteirizado).
            TickFollow(dt, Scene != null && (Scene.IsWorldFrozenByUi
                || (Scene.WorldCombat != null && Scene.WorldCombat.IsPartnerHeldInPlace))); // raízes / Pausa Tática
            // Passe duro pós-movimento: garante 0% de invasão de corpo entre Herói, Valerius, 3º membro, NPCs e monstros
            Scene?.EnforceCharacterBodySeparation();
        }

        // ---------- Seguir ----------
        private readonly List<NavPoint> _path = new List<NavPoint>();
        private int _pathIdx;
        private float _repathTimer;
        private Vector3 _pathGoal;
        private float _sideSign = 1f;
        private float _stuckTimer;
        private float _partnerVy;
        private const float PartnerGravity = 24f;
        public PartnerFollowGait LastGait { get; private set; }
        public Vector3 LastVelocity { get; private set; }

        /// <summary>Um passo do seguir (público para testes/capturas). <paramref name="frozen"/> = algum modal aberto.</summary>
        public void TickFollow(float dt, bool frozen)
        {
            if (!OwnsPartnerMovement || dt <= 0f) return;
            var hero = Scene.HeroTransform;
            var partner = Scene.PartnerTransform;
            var anim = Scene.PartnerAnimator;
            if (hero == null || partner == null) return;
            if (anim != null && anim.IsDead) return; // caído fica onde caiu
            var unit = Scene.GetActiveUnitForActor(partner)
                ?? (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 1 ? Session.PlayerSquad[1] : null);
            if (unit != null && (unit.IsDowned || unit.CurrentHp <= 0)) return;

            if (frozen)
            {
                LastGait = PartnerFollowGait.Idle;
                LastVelocity = Vector3.zero;
                _partnerVy = 0f;
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(anim, Vector3.zero, partner.position.y - Scene.PartnerFootOffsetY, Time.unscaledDeltaTime, false, Scene.HeroMoveSpeed);
                return;
            }
            bool urgentEvadeOrRetreat = Scene.WorldCombat != null && Scene.WorldCombat.IsPartnerUrgentMoving;
            // Em evasão de AoE do Boss ou recuo com o herói, cancela imediatamente o golpe para correr!
            if (urgentEvadeOrRetreat && anim != null && anim.IsTimedActionActive)
                anim.CancelTimedAction(blendToIdle: false);
            // golpe comprometido: planta os pés até a recuperação (exceto quando precisa escapar de AoE / recuar)
            if (!urgentEvadeOrRetreat && anim != null && anim.IsTimedActionActive && anim.IsActionCommitted) return;

            var s = Settings ?? new PartnerAiSettings();
            Vector3 hp = hero.position, pp = partner.position;
            float distHero = Flat(hp, pp);

            Vector3 goal = pp;
            float stop = 0f;
            bool combat = Scene.WorldCombat != null && Scene.WorldCombat.TryGetPartnerCombatGoal(pp, out goal, out stop);
            if (!combat)
            {
                Vector3 right = new Vector3(hero.forward.z, 0f, -hero.forward.x);
                float side = Vector3.Dot(pp - hp, right);
                if (Mathf.Abs(side) > 0.6f) _sideSign = Mathf.Sign(side); // histerese: não troca de lado à toa
                var activeForm = Session != null ? Session.ActivePartyFormation : PartyFormationKind.VanguardWedge;
                PartnerFollowRules.ComputeFormationSlot(hp.x, hp.z, hero.forward.x, hero.forward.z,
                    PartnerAiRules.KeepDistanceMeters(s.KeepDistance), _sideSign, activeForm, out float sx, out float sz);
                goal = new Vector3(sx, hp.y, sz);
                stop = PartnerFollowRules.ArriveMeters;
            }

            float distGoal = Flat(goal, pp);
            bool hasPath = true;
            if (distHero > CompanionEscortRules.NoPathTeleportMeters && Scene.NavGraph != null)
                hasPath = CompanionEscortService.HasNavigablePath(Scene.NavGraph, pp.x, pp.z, goal.x, goal.z);
            var gait = PartnerFollowRules.DecideGait(distGoal, distHero);
            if (CompanionEscortRules.ShouldSoftTeleport(distHero, hasPath))
                gait = PartnerFollowGait.Teleport;
            if (combat && gait != PartnerFollowGait.Teleport)
                gait = distGoal <= stop ? PartnerFollowGait.Idle : (urgentEvadeOrRetreat || distGoal > 2.5f ? PartnerFollowGait.Run : PartnerFollowGait.Walk);
            else if (urgentEvadeOrRetreat && gait != PartnerFollowGait.Teleport && distGoal > stop)
                gait = PartnerFollowGait.Run;
            LastGait = gait;

            if (gait == PartnerFollowGait.Teleport)
            {
                Scene.NotifyCompanionsHeroRelocated(CompanionRelocateReason.StuckOrNoPath);
                _path.Clear();
                _partnerVy = 0f;
                LastVelocity = Vector3.zero;
                return;
            }

            Vector3 vel = Vector3.zero;
            float curFeetY = partner.position.y - Scene.PartnerFootOffsetY;
            float targetGroundY = curFeetY;
            bool movedHorizontal = false;
            Vector3 nextPos = pp;

            if (gait != PartnerFollowGait.Idle && distGoal > stop)
            {
                float speed = PartnerFollowRules.SpeedFor(gait, distGoal);
                if (urgentEvadeOrRetreat) speed = Mathf.Max(speed, PartnerAiRules.EvadeRunSpeed);
                else if (combat && gait == PartnerFollowGait.Walk) speed = Mathf.Max(speed, 3.2f);
                // O grupo acompanha o Speed do líder (senão o parceiro fica para trás e a formação estica)
                if (Scene.Session != null) speed *= Scene.Session.HeroMovementSpeedMultiplier;
                if (urgentEvadeOrRetreat) _repathTimer = Mathf.Min(_repathTimer, 0.12f);
                Vector3 wp = NextWaypoint(pp, goal, dt);
                Vector3 dir = wp - pp; dir.y = 0f;
                float len = dir.magnitude;
                if (len > 0.001f)
                {
                    float stepLen = Mathf.Min(len, speed * dt);
                    Vector3 step = dir / len * stepLen;
                    if (TryStep(pp, step, hp, out Vector3 next, out float gy))
                    {
                        vel = (next - pp) / dt; vel.y = 0f;
                        nextPos = next;
                        targetGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(next, gy, partner, hero, 0.6f, curFeetY);
                        movedHorizontal = true;
                        _stuckTimer = 0f;
                    }
                    else
                    {
                        _stuckTimer += dt;
                        if (_stuckTimer > 0.35f) { _path.Clear(); _repathTimer = 0f; } // tenta outro caminho
                        if (_stuckTimer > 3f && distHero > 10f) { Scene.SnapPartnerNearHero(); _stuckTimer = 0f; _partnerVy = 0f; return; }
                    }
                }
            }
            else if (distHero < PartnerFollowRules.MinHeroSeparationMeters)
            {
                // Mesmo parado (ou com um pilar/escada logo atrás!), desvia em leque angular para abrir espaço físico real
                float sx = pp.x, sz = pp.z;
                PartnerFollowRules.ResolveHeroSeparation(hp.x, hp.z, ref sx, ref sz);
                float pushX = sx - pp.x;
                float pushZ = sz - pp.z;
                float sepGy = curFeetY;
                if (CharacterBodyConflictRules.TryPickClearDisplacement(
                        pp.x, pp.z, pushX, pushZ,
                        (cx, cz) =>
                        {
                            var cand = new Vector3(cx, pp.y, cz);
                            if (Flat(cand, hp) < distHero - 0.02f) return false;
                            if (!Scene.CanPartnerStep(pp, cand, out float g)) return false;
                            if (!CombatLineOfSightAndDetour.HasClearBodyStep(pp, cand, partner)) return false;
                            sepGy = g;
                            return true;
                        },
                        out float rx, out float rz))
                {
                    Vector3 sepCand = new Vector3(rx, pp.y, rz);
                    vel = (sepCand - pp) / dt; vel.y = 0f;
                    nextPos = sepCand;
                    targetGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(sepCand, sepGy, partner, hero, 0.6f, curFeetY);
                    movedHorizontal = true;
                }
            }

            if (!movedHorizontal)
                targetGroundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(nextPos, curFeetY, partner, hero, 0.6f, curFeetY);

            // Gravidade física real (24 m/s²) em desníveis de descida e subida suave de degraus
            float resolvedFeetY;
            if (targetGroundY < curFeetY - 0.12f && curFeetY - targetGroundY < 6.0f)
            {
                _partnerVy = Mathf.Max(_partnerVy - PartnerGravity * dt, -36f);
                resolvedFeetY = curFeetY + _partnerVy * dt;
                if (resolvedFeetY <= targetGroundY)
                {
                    resolvedFeetY = targetGroundY;
                    _partnerVy = 0f;
                }
            }
            else
            {
                resolvedFeetY = Mathf.Abs(targetGroundY - curFeetY) > 6.0f
                    ? targetGroundY
                    : Mathf.MoveTowards(curFeetY, targetGroundY, 10f * dt);
                _partnerVy = 0f;
            }
            partner.position = new Vector3(nextPos.x, resolvedFeetY + Scene.PartnerFootOffsetY, nextPos.z);

            // Encara a direção do passo; parado, encara o mesmo lado do herói (ou o alvo em combate)
            Vector3 face = vel.sqrMagnitude > 0.05f ? vel : (combat ? goal - partner.position : hero.forward);
            // Parado em combate: encara o INIMIGO escolhido (o ponto de flanqueio fica ao lado do corpo e não diz para onde olhar).
            if (combat && vel.sqrMagnitude <= 0.05f && Scene.WorldCombat != null
                && Scene.WorldCombat.TryGetPartnerCombatTargetPos(out Vector3 combatTargetPos))
            {
                Vector3 toTarget = combatTargetPos - partner.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.0001f) face = toTarget;
            }
            face.y = 0f;
            if (face.sqrMagnitude > 0.0001f)
                partner.rotation = Quaternion.Slerp(partner.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), Mathf.Clamp01(dt * 10f));

            LastVelocity = vel;
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(anim, vel, resolvedFeetY, dt, false, Scene.EffectiveHeroMoveSpeed);
        }

        private Vector3 NextWaypoint(Vector3 from, Vector3 goal, float dt)
        {
            var nav = Scene.NavGraph;
            if (nav == null) return goal;
            // reta livre (grid + props): vai direto, sem A*
            if (_path.Count == 0 && SegmentClear(from, goal)) return goal;

            _repathTimer -= dt;
            if (_path.Count == 0 || _repathTimer <= 0f || Flat(_pathGoal, goal) > 1.5f)
            {
                _repathTimer = 0.5f;
                _pathGoal = goal;
                _path.Clear();
                _pathIdx = 0;
                if (nav.FindPathWorld(from.x, from.z, goal.x, goal.z, _path) && _path.Count > 1) _pathIdx = 1;
                if (_path.Count == 0) return goal;
            }
            while (_pathIdx < _path.Count - 1 && Flat(new Vector3(_path[_pathIdx].X, 0f, _path[_pathIdx].Z), from) < 0.4f) _pathIdx++;
            if (_pathIdx >= _path.Count - 1 && SegmentClear(from, goal)) { _path.Clear(); return goal; }
            var p = _path[Mathf.Min(_pathIdx, _path.Count - 1)];
            return new Vector3(p.X, from.y, p.Z);
        }

        private bool SegmentClear(Vector3 a, Vector3 b)
        {
            var nav = Scene.NavGraph;
            if (nav == null) return true;
            if (!nav.WorldToCell(a.x, a.z, out int ax, out int ay) || !nav.WorldToCell(b.x, b.z, out int bx, out int by)) return false;
            if (!nav.HasClearSegment(ax, ay, bx, by)) return false;
            // amostra props físicos (WorldObstacle) a cada ~0,8 m
            float len = Flat(a, b);
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 0.8f), 1, 40);
            Vector3 prev = a;
            for (int i = 1; i <= n; i++)
            {
                Vector3 q = Vector3.Lerp(a, b, i / (float)n);
                if (!Scene.CanPartnerStep(prev, q, out _)) return false;
                prev = q;
            }
            return true;
        }

        private bool TryStep(Vector3 from, Vector3 step, Vector3 heroPos, out Vector3 next, out float groundY)
        {
            next = from; groundY = from.y;
            float mag = new Vector2(step.x, step.z).magnitude;
            if (mag < 1e-5f) return false;
            var partner = Scene.PartnerTransform;
            Vector3[] tries = { step, new Vector3(step.x, 0f, 0f), new Vector3(0f, 0f, step.z) };
            for (int i = 0; i < tries.Length; i++)
            {
                if (tries[i].sqrMagnitude < 1e-8f) continue;
                Vector3 cand = from + tries[i];
                float cx = cand.x, cz = cand.z;
                PartnerFollowRules.ResolveHeroSeparation(heroPos.x, heroPos.z, ref cx, ref cz);
                cand = Scene.SlideActorAroundSolidBodies(partner, from, new Vector3(cx, from.y, cz));
                if (Scene.CanActorStep(partner, from, cand, out groundY) && CombatLineOfSightAndDetour.HasClearBodyStep(from, cand, partner))
                { next = cand; return true; }
            }
            // Leque angular de contorno para desviar suavemente de pilares, rochas, herói, aliados e inimigos
            Vector3 dir = new Vector3(step.x, 0f, step.z) / mag;
            float[] angles = { 35f, -35f, 70f, -70f, 105f, -105f, 135f, -135f };
            for (int a = 0; a < angles.Length; a++)
            {
                Vector3 rotStep = Quaternion.Euler(0f, angles[a], 0f) * dir * mag;
                Vector3 cand = from + rotStep;
                float cx = cand.x, cz = cand.z;
                PartnerFollowRules.ResolveHeroSeparation(heroPos.x, heroPos.z, ref cx, ref cz);
                cand = Scene.SlideActorAroundSolidBodies(partner, from, new Vector3(cx, from.y, cz));
                if (Scene.CanActorStep(partner, from, cand, out groundY) && CombatLineOfSightAndDetour.HasClearBodyStep(from, cand, partner))
                { next = cand; return true; }
            }
            return false;
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
