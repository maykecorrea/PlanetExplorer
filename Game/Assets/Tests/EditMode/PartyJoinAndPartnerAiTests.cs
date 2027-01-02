using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// feat/party-join: encontro com Valerius (vídeo → diálogo → modal → seguir), persistência da party,
    /// regras da IA do parceiro (modo/alvo/habilidade/poção), seguir (passo/teleporte/sem atravessar) e tutorial.
    /// </summary>
    public class PartyJoinAndPartnerAiTests
    {
        private static List<Chapter01DialogueLine> RealLines() => Chapter01KharDunState.BuildValeriusEncounterDialogue("Kael");

        [Test]
        public void Encounter_Dialogue_UsesTheSixOfficialLines_VideoCueOnFirstLine()
        {
            var lines = RealLines();
            Assert.AreEqual(6, lines.Count);
            Assert.AreEqual("Valerius Korr", lines[0].Speaker);
            Assert.AreEqual(Chapter01KharDunState.ValeriusEncounterVideoCueId, lines[0].VideoCueId);
            StringAssert.StartsWith("Você matou sete batedores", lines[0].Text);
            Assert.AreEqual("Kael", lines[1].Speaker);
            Assert.AreEqual("Eu não confio em você. Acabamos de nos conhecer.", lines[3].Text);
            Assert.AreEqual("Crônicas de ANU", lines[5].Speaker);

            // O Chapter01 antigo (Arena) usa a mesma fonte
            var st = new Chapter01KharDunState();
            st.TriggerValeriusKorrEncounter("Kael");
            Assert.AreEqual(lines.Count, st.ActiveDialogueQueue.Count);
            Assert.AreEqual(lines[2].Text, st.ActiveDialogueQueue[2].Text);
        }

        [Test]
        public void JoinFlow_VideoThenDialogueThenModalThenFollow_InThatOrder()
        {
            var prog = new Chapter01TrilogyProgressState();
            var flow = new PartyJoinFlow();
            var stages = new List<PartyJoinStage>();
            string joined = null;
            flow.StageChanged += s => { if (stages.Count == 0 || stages[stages.Count - 1] != s) stages.Add(s); };
            flow.MemberJoined += id => joined = id;

            Assert.IsTrue(flow.Begin(prog, RealLines(), playCutscene: true));
            Assert.AreEqual(PartyJoinStage.Cutscene, flow.Stage);
            Assert.IsFalse(prog.IsPartyMember(PartyCompanionIds.ValeriusKorr), "não entra no grupo antes do diálogo");

            Assert.IsTrue(flow.NotifyCutsceneFinished()); // fim/skip do vídeo: diálogo no mesmo frame
            Assert.AreEqual(PartyJoinStage.Dialogue, flow.Stage);
            Assert.AreEqual(0, flow.DialogueIndex);
            for (int i = 0; i < 5; i++) Assert.IsTrue(flow.AdvanceDialogue());
            Assert.AreEqual(PartyJoinStage.Dialogue, flow.Stage);
            Assert.AreEqual(5, flow.DialogueIndex);
            Assert.IsTrue(flow.AdvanceDialogue()); // última fala → modal
            Assert.AreEqual(PartyJoinStage.JoinModal, flow.Stage);
            Assert.AreEqual(PartyCompanionIds.ValeriusKorr, joined);
            Assert.IsTrue(prog.IsPartyMember(PartyCompanionIds.ValeriusKorr));
            Assert.IsTrue(prog.ValeriusKorrRecruited);
            Assert.IsTrue(prog.CenarioBCaveUnlocked);
            Assert.IsTrue(prog.ValeriusEncounterDialogueSeen);
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusLeapOfFaithObjectiveText, prog.ActiveObjectiveText);
            Assert.IsTrue(prog.NeedsValeriusLeapOfFaith);
            Assert.IsTrue(prog.CompleteValeriusLeapOfFaith());
            Assert.AreEqual(Chapter01TrilogyProgressState.ValeriusNextObjectiveText, prog.ActiveObjectiveText);
            Assert.IsFalse(prog.NeedsValeriusLeapOfFaith);

            Assert.IsTrue(flow.CloseJoinModal());
            Assert.AreEqual(PartyJoinStage.Following, flow.Stage);
            Assert.IsTrue(prog.ValeriusJoinModalSeen);
            CollectionAssert.AreEqual(new[] { PartyJoinStage.Cutscene, PartyJoinStage.Dialogue, PartyJoinStage.JoinModal, PartyJoinStage.Following }, stages);

            Assert.IsFalse(new PartyJoinFlow().Begin(prog, RealLines(), true), "já no grupo e modal visto: não repete");
        }

        [Test]
        public void JoinFlow_MissingVideo_GoesStraightToDialogue_AndSkipOpensModalImmediately()
        {
            var prog = new Chapter01TrilogyProgressState();
            var flow = new PartyJoinFlow();
            Assert.IsTrue(flow.Begin(prog, RealLines(), playCutscene: false));
            Assert.AreEqual(PartyJoinStage.Dialogue, flow.Stage);
            Assert.IsFalse(flow.NotifyCutsceneFinished(), "sem vídeo não espera callback");
            Assert.IsTrue(flow.SkipDialogue());
            Assert.AreEqual(PartyJoinStage.JoinModal, flow.Stage);
            Assert.IsTrue(prog.ValeriusEncounterDialogueSeen);
            Assert.IsTrue(prog.IsPartyMember(PartyCompanionIds.ValeriusKorr));
        }

        [Test]
        public void JoinFlow_DialogueAlreadySeen_OpensModalRightAfterVideo()
        {
            var prog = new Chapter01TrilogyProgressState { ValeriusEncounterDialogueSeen = true };
            var flow = new PartyJoinFlow();
            Assert.IsTrue(flow.Begin(prog, RealLines(), playCutscene: true));
            Assert.IsTrue(flow.NotifyCutsceneFinished());
            Assert.AreEqual(PartyJoinStage.JoinModal, flow.Stage, "sem lacuna: modal no mesmo passo do fim do vídeo");
        }

        [Test]
        public void JoinFlow_RecruitedInOldSaveWithoutModal_StillShowsModalOnce()
        {
            var prog = new Chapter01TrilogyProgressState();
            prog.RecruitValeriusKorrAtEastGate(); // save antigo: recrutado pelo toast
            Assert.IsTrue(prog.IsPartyMember(PartyCompanionIds.ValeriusKorr), "legado conta como membro");
            var flow = new PartyJoinFlow();
            Assert.IsTrue(flow.Begin(prog, RealLines(), false));
            Assert.IsTrue(flow.IsRunning);
            Assert.IsFalse(flow.Begin(prog, RealLines(), false), "não reinicia enquanto roda");
        }

        [Test]
        public void Persistence_PartyFlagsAndAiSettings_SurviveJsonRoundTrip_AndLegacySaveIsNormalized()
        {
            var prog = new Chapter01TrilogyProgressState();
            prog.AddPartyMember(PartyCompanionIds.ValeriusKorr);
            prog.ValeriusEncounterDialogueSeen = true;
            prog.ValeriusJoinModalSeen = true;
            prog.PartnerAiTutorialSeen = true;
            prog.PartnerAi.Mode = PartnerAiMode.Defensive;
            prog.PartnerAi.Target = PartnerTargetPolicy.Weakest;
            prog.PartnerAi.Skill = PartnerSkillPolicy.SaveForBoss;
            prog.PartnerAi.PotionThresholdPercent = 50;
            prog.PartnerAi.KeepDistance = PartnerKeepDistance.Far;

            string json = JsonUtility.ToJson(prog);
            var back = JsonUtility.FromJson<Chapter01TrilogyProgressState>(json);
            back.EnsurePartyData();
            Assert.IsTrue(back.IsPartyMember(PartyCompanionIds.ValeriusKorr));
            CollectionAssert.AreEqual(new[] { PartyCompanionIds.ValeriusKorr }, back.PartyMemberIds);
            Assert.IsTrue(back.ValeriusEncounterDialogueSeen && back.ValeriusJoinModalSeen && back.PartnerAiTutorialSeen);
            Assert.AreEqual(PartnerAiMode.Defensive, back.PartnerAi.Mode);
            Assert.AreEqual(PartnerTargetPolicy.Weakest, back.PartnerAi.Target);
            Assert.AreEqual(PartnerSkillPolicy.SaveForBoss, back.PartnerAi.Skill);
            Assert.AreEqual(50, back.PartnerAi.PotionThresholdPercent);
            Assert.AreEqual(PartnerKeepDistance.Far, back.PartnerAi.KeepDistance);

            // Save antigo: sem lista/IA, mas já recrutado
            var legacy = JsonUtility.FromJson<Chapter01TrilogyProgressState>("{\"ValeriusKorrRecruited\":true}");
            legacy.PartyMemberIds = null;
            legacy.PartnerAi = null;
            legacy.EnsurePartyData();
            CollectionAssert.Contains(legacy.PartyMemberIds, PartyCompanionIds.ValeriusKorr);
            Assert.IsNotNull(legacy.PartnerAi);
            Assert.AreEqual(PartnerAiMode.Aggressive, legacy.PartnerAi.Mode);

            // Valor inválido de poção é normalizado
            legacy.PartnerAi.PotionThresholdPercent = 77;
            legacy.PartnerAi.Sanitize();
            CollectionAssert.Contains(PartnerAiSettings.PotionThresholdOptions, legacy.PartnerAi.PotionThresholdPercent);
            Assert.IsFalse(prog.AddPartyMember(PartyCompanionIds.ValeriusKorr), "idempotente");
        }

        private static PartnerTargetCandidate C(int i, float dPartner, float dHero, int hp, bool heroTarget = false,
            bool threat = false, bool onPartner = false, bool boss = false) => new PartnerTargetCandidate
        {
            Index = i, Alive = true, IsBoss = boss, IsHeroTarget = heroTarget, ThreatensParty = threat || onPartner,
            AttackingPartner = onPartner, DistToPartner = dPartner, DistToHero = dHero, Hp = hp, MaxHp = 100
        };

        [Test]
        public void Ai_ModeSwitching_ChangesWhoThePartnerFights()
        {
            var idle = C(0, 2f, 3f, 80);                         // perto, ninguém ameaçando
            var heroTarget = C(1, 6f, 4f, 90, heroTarget: true, threat: true);
            var onPartner = C(2, 2.5f, 5f, 60, onPartner: true);
            var weak = C(3, 8f, 6f, 10);
            var all = new List<PartnerTargetCandidate> { idle, heroTarget, onPartner, weak };
            var s = new PartnerAiSettings();

            s.Mode = PartnerAiMode.Aggressive; s.Target = PartnerTargetPolicy.AssistHero;
            Assert.AreEqual(1, PartnerAiRules.SelectTarget(all, s), "assiste o alvo do herói");
            s.Target = PartnerTargetPolicy.Nearest;
            Assert.AreEqual(0, PartnerAiRules.SelectTarget(all, s));
            s.Target = PartnerTargetPolicy.Weakest;
            Assert.AreEqual(3, PartnerAiRules.SelectTarget(all, s));

            s.Mode = PartnerAiMode.Defensive; s.Target = PartnerTargetPolicy.Nearest;
            Assert.AreEqual(2, PartnerAiRules.SelectTarget(all, s), "defensivo ignora quem não ameaça");
            Assert.AreEqual(-1, PartnerAiRules.SelectTarget(new List<PartnerTargetCandidate> { idle, weak }, s));

            s.Mode = PartnerAiMode.Passive; s.Target = PartnerTargetPolicy.Weakest;
            Assert.AreEqual(2, PartnerAiRules.SelectTarget(all, s), "passivo só revida");
            Assert.AreEqual(-1, PartnerAiRules.SelectTarget(new List<PartnerTargetCandidate> { idle, heroTarget }, s));

            s.Mode = PartnerAiMode.Follow;
            Assert.AreEqual(-1, PartnerAiRules.SelectTarget(all, s), "seguir nunca ataca");

            // Longe demais do herói: não persegue (a não ser que esteja batendo nele)
            s.Mode = PartnerAiMode.Aggressive; s.Target = PartnerTargetPolicy.Nearest;
            Assert.AreEqual(-1, PartnerAiRules.SelectTarget(new List<PartnerTargetCandidate> { C(0, 3f, 20f, 50) }, s));
        }

        [Test]
        public void Ai_SkillAndPotionPolicies()
        {
            Assert.IsTrue(PartnerAiRules.ShouldUseSkill(PartnerSkillPolicy.Auto, false, 0f, 20, 8));
            Assert.IsFalse(PartnerAiRules.ShouldUseSkill(PartnerSkillPolicy.SaveForBoss, false, 0f, 20, 8));
            Assert.IsTrue(PartnerAiRules.ShouldUseSkill(PartnerSkillPolicy.SaveForBoss, true, 0f, 20, 8));
            Assert.IsFalse(PartnerAiRules.ShouldUseSkill(PartnerSkillPolicy.Auto, true, 3f, 20, 8), "recarga");
            Assert.IsFalse(PartnerAiRules.ShouldUseSkill(PartnerSkillPolicy.Auto, true, 0f, 5, 8), "sem MP");

            Assert.IsTrue(PartnerAiRules.ShouldDrinkPotion(30, 100, 35, true, 0f));
            Assert.IsFalse(PartnerAiRules.ShouldDrinkPotion(40, 100, 35, true, 0f));
            Assert.IsFalse(PartnerAiRules.ShouldDrinkPotion(10, 100, 0, true, 0f), "desligado");
            Assert.IsFalse(PartnerAiRules.ShouldDrinkPotion(10, 100, 50, true, 4f), "recarga");
            Assert.IsFalse(PartnerAiRules.ShouldDrinkPotion(0, 100, 50, true, 0f), "caído não bebe");

            Assert.Less(PartnerAiRules.KeepDistanceMeters(PartnerKeepDistance.Close), PartnerAiRules.KeepDistanceMeters(PartnerKeepDistance.Medium));
            Assert.Less(PartnerAiRules.KeepDistanceMeters(PartnerKeepDistance.Medium), PartnerAiRules.KeepDistanceMeters(PartnerKeepDistance.Far));
        }

        [Test]
        public void Follow_SlotGaitTeleportAndNoClippingIntoHero()
        {
            // herói em (0,0) olhando +Z: o lugar fica atrás (z<0) e ao lado
            PartnerFollowRules.ComputeSlot(0f, 0f, 0f, 1f, 2.8f, +1f, out float sx, out float sz);
            Assert.AreEqual(-2.8f, sz, 1e-3f);
            Assert.AreEqual(PartnerFollowRules.SideOffsetMeters, sx, 1e-3f);
            PartnerFollowRules.ComputeSlot(0f, 0f, 0f, 1f, 2.8f, -1f, out float lx, out _);
            Assert.AreEqual(-PartnerFollowRules.SideOffsetMeters, lx, 1e-3f);

            Assert.AreEqual(PartnerFollowGait.Idle, PartnerFollowRules.DecideGait(0.3f, 3f));
            Assert.AreEqual(PartnerFollowGait.Walk, PartnerFollowRules.DecideGait(2f, 4f));
            Assert.AreEqual(PartnerFollowGait.Run, PartnerFollowRules.DecideGait(9f, 10f));
            Assert.Greater(PartnerFollowRules.SpeedFor(PartnerFollowGait.Run, 9f), PartnerFollowRules.SpeedFor(PartnerFollowGait.Run, 3f), "mais longe = alcança mais rápido");
            Assert.LessOrEqual(PartnerFollowRules.SpeedFor(PartnerFollowGait.Run, 24f), PartnerFollowRules.MaxCatchUpSpeed);
            Assert.AreEqual(PartnerFollowGait.Teleport, PartnerFollowRules.DecideGait(26f, 26.5f));
            Assert.Greater(PartnerFollowRules.SpeedFor(PartnerFollowGait.Run, 9f), 7f, "corre mais que o herói (7 m/s) para alcançar");
            Assert.LessOrEqual(PartnerFollowRules.SpeedFor(PartnerFollowGait.Walk, 0.6f), PartnerFollowRules.WalkSpeed);
            Assert.AreEqual(0f, PartnerFollowRules.SpeedFor(PartnerFollowGait.Idle, 0.1f));

            float x = 0.3f, z = 0.2f;
            PartnerFollowRules.ResolveHeroSeparation(0f, 0f, ref x, ref z);
            Assert.GreaterOrEqual(Mathf.Sqrt(x * x + z * z), PartnerFollowRules.MinHeroSeparationMeters - 1e-3f);
            x = 0f; z = 0f;
            PartnerFollowRules.ResolveHeroSeparation(0f, 0f, ref x, ref z);
            Assert.GreaterOrEqual(Mathf.Sqrt(x * x + z * z), PartnerFollowRules.MinHeroSeparationMeters - 1e-3f);
        }

        [Test]
        public void Tutorial_FourSteps_SkipOrFinishSavesFlag_AndOnlyAutoStartsForMembers()
        {
            var prog = new Chapter01TrilogyProgressState();
            var t = new PartnerAiTutorialFlow();
            Assert.IsFalse(t.Start(prog), "sem parceiro não começa sozinho");
            prog.AddPartyMember(PartyCompanionIds.ValeriusKorr);
            Assert.IsTrue(PartnerAiTutorialFlow.ShouldAutoStart(prog));
            Assert.IsTrue(t.Start(prog));
            Assert.AreEqual(0, t.Step);
            for (int i = 0; i < PartnerAiTutorialFlow.StepCount - 1; i++)
                Assert.IsFalse(t.Next(prog), $"passo {i + 1} ainda não conclui");
            Assert.AreEqual(PartnerAiTutorialFlow.StepCount - 1, t.Step);
            Assert.IsTrue(t.Next(prog), "último passo conclui");
            Assert.IsTrue(prog.PartnerAiTutorialSeen);
            Assert.IsFalse(t.Start(prog), "não repete sozinho");
            Assert.IsTrue(t.Start(prog, force: true), "pelo botão Ver Controle da IA pode rever");

            var prog2 = new Chapter01TrilogyProgressState();
            prog2.AddPartyMember(PartyCompanionIds.ValeriusKorr);
            var t2 = new PartnerAiTutorialFlow();
            t2.Start(prog2);
            t2.Skip(prog2);
            Assert.IsFalse(t2.IsActive);
            Assert.IsTrue(prog2.PartnerAiTutorialSeen, "pular também grava");

            for (int i = 0; i < PartnerAiTutorialFlow.StepCount; i++)
                Assert.IsFalse(string.IsNullOrEmpty(PartnerAiTutorialOverlay.GetStep(i).Title));
        }

        [Test]
        public void JoinModal_LoreComesFromStoryData_AndHotkeyIsFree()
        {
            string lore = PartyCompanionLore.LoreLine(PartyCompanionIds.ValeriusLegendaryId, out bool fromData);
            Assert.IsTrue(fromData);
            StringAssert.Contains("Trovão Estelar", lore);
            Assert.AreEqual("Grão-Arquiteto da Lâmina", PartyCompanionLore.Title(PartyCompanionIds.ValeriusLegendaryId));
            var prog = new Chapter01TrilogyProgressState();
            prog.AddPartyMember(PartyCompanionIds.ValeriusKorr);
            StringAssert.StartsWith("1º", PartyCompanionLore.SlotLabel(prog, PartyCompanionIds.ValeriusKorr));
            Assert.AreEqual("Y", PartyCompanionDirector.AiPanelKeyLabel);
        }

        [Test]
        public void PartyAiHotkey_IsARebindableActionWithoutDefaultConflicts()
        {
            var info = InputBindingMap.InfoOf(GameInputAction.PartyAI);
            Assert.AreEqual(GameInputAction.PartyAI, info.Action, "PartyAI no catálogo (aparece no menu Atalhos)");
            Assert.AreEqual(Key.Y, info.DefaultKey);
            Assert.IsFalse(string.IsNullOrEmpty(info.Description));
            Assert.AreEqual(0, InputBindingMap.CountDefaultContextConflicts());
            // nenhuma das teclas do feat/tab-hotkeys é Y
            foreach (var a in new[] { GameInputAction.Inventory, GameInputAction.CharacterSheet, GameInputAction.Attributes,
                         GameInputAction.Equipment, GameInputAction.Consumables, GameInputAction.SkillTree, GameInputAction.Bestiary,
                         GameInputAction.Journal, GameInputAction.Map, GameInputAction.Minimap, GameInputAction.QuickSave, GameInputAction.Cancel })
                Assert.AreNotEqual(Key.Y, InputBindingMap.InfoOf(a).DefaultKey, a.ToString());
            var map = new InputBindingMap();
            Assert.IsFalse(map.TryFindConflict(GameInputAction.PartyAI, Key.Y, out _));
            Assert.AreEqual("Y", InputBindingMap.Keycap(map.GetKey(GameInputAction.PartyAI)));

            // menu Atalhos: clique dispara o painel só onde a cena tem party
            Assert.IsTrue(GameplayShortcutRouter.IsSafeToInvokeFromMenu(GameInputAction.PartyAI));
            int calls = 0;
            Assert.IsTrue(GameplayShortcutRouter.TryInvokeSafe(new GameplayShortcutHost { TogglePartyAi = () => calls++ }, GameInputAction.PartyAI));
            Assert.AreEqual(1, calls);
            Assert.IsFalse(GameplayShortcutRouter.TryInvokeSafe(new GameplayShortcutHost(), GameInputAction.PartyAI));
        }

        [Test]
        public void PartyUiInputGate_BlocksUntilEveryOwnerReleases()
        {
            PartyUiInputGate.ResetForTests();
            PartyUiInputGate.Set("t-a", true);
            PartyUiInputGate.Set("t-b", true);
            Assert.IsTrue(PartyUiInputGate.IsBlocking);
            PartyUiInputGate.Set("t-a", false);
            Assert.IsTrue(PartyUiInputGate.IsBlocking);
            PartyUiInputGate.Set("t-b", false);
            Assert.IsFalse(PartyUiInputGate.IsBlocking);
        }

        [Test]
        public void FlowMaykeArt_AllFourAiModeIconsAndPanelChrome_LoadFromResources()
        {
            PartyUiKit.ResetCacheForTests();
            OrnateUiFrames.ResetTextureCacheForTests();

            foreach (PartnerAiMode mode in System.Enum.GetValues(typeof(PartnerAiMode)))
            {
                string path = PartyUiKit.ModeIconPath(mode);
                var tex = OrnateUiFrames.Load(path);
                Assert.IsNotNull(tex, "Ícone da IA deve existir: " + path);
                Assert.Greater(tex.width, 64, path);
                Assert.Greater(tex.height, 64, path);
            }

            Assert.IsNotNull(OrnateUiFrames.Load(PartyUiKit.TexAiPanel), "Moldura do painel da IA");
            Assert.IsNotNull(OrnateUiFrames.Load(PartyUiKit.TexAiPanelHeader), "Placa do título do painel (em branco, título é texto)");
            Assert.IsNotNull(OrnateUiFrames.Load(PartyUiKit.TexAiModeBtnNormal), "Botão de modo (normal)");
            Assert.IsNotNull(OrnateUiFrames.Load(PartyUiKit.TexAiModeBtnSelected), "Botão de modo (selecionado, brilho ciano)");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/UI/Bestiary/khardun_lava_crab"),
                "Retrato khardun_lava_crab no bestiário");
        }

        [Test]
        public void FlowMaykeArt_AiPanel_UsesFlowFrameAndModeButtons_TitleIsTextOnBlankPlate()
        {
            PartyUiKit.ResetCacheForTests();
            OrnateUiFrames.ResetTextureCacheForTests();
            var host = new GameObject("AiPanelHost");
            try
            {
                var panel = host.AddComponent<PartnerAiControlPanel>();
                panel.Build(host.transform);
                var settings = new PartnerAiSettings { MemberId = "valerius", Mode = PartnerAiMode.Defensive };
                panel.Open(settings, new List<PartyMemberView>
                {
                    new PartyMemberView { MemberId = "hero", Name = "Kael", Role = "Líder", Hp = 100, MaxHp = 100, IsLeader = true }
                });
                panel.ApplyAnim(2f);

                Assert.IsTrue(panel.IsOpen);
                var frame = panel.CardRect.GetComponentInChildren<Image>(true);
                // O Frame é o primeiro filho e usa a moldura 9-slice do Flow.
                var flow = PartyUiKit.SlicedSprite(PartyUiKit.TexAiPanel, PartyUiKit.BorderAiPanel);
                Assert.IsNotNull(flow);
                bool found = false;
                foreach (var img in panel.CardRect.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite != null && img.sprite.texture == flow.texture && img.type == Image.Type.Sliced)
                        found = true;
                }
                Assert.IsTrue(found, "Painel deve usar frame_ai_control_panel em 9-slice");

                var title = panel.CardRect.GetComponentsInChildren<Text>(true);
                bool hasTitle = false;
                foreach (var tx in title)
                    if (tx.text != null && string.Equals(tx.text.Trim(), "IA DO GRUPO", System.StringComparison.OrdinalIgnoreCase))
                        hasTitle = true;
                Assert.IsTrue(hasTitle, "Título 'IA DO GRUPO' cabe em 1 linha, centrado na placa");

                // Modo selecionado usa o botão com brilho ciano.
                var selected = PartyUiKit.SlicedSprite(PartyUiKit.TexAiModeBtnSelected, PartyUiKit.BorderAiModeBtn);
                Assert.IsNotNull(selected);
                bool modeBtn = false;
                foreach (var img in panel.ModeGroupRect.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite != null && img.sprite.texture == selected.texture)
                        modeBtn = true;
                }
                Assert.IsTrue(modeBtn, "Modo selecionado deve usar btn_ai_mode_selected");

                // Ícones do Flow (~44 px) à esquerda de cada botão de modo, com brilho no selecionado.
                int iconCount = 0;
                bool selectedGlow = false;
                foreach (var img in panel.gameObject.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (img.name != "ModeIcon") continue;
                    iconCount++;
                    var rt = (RectTransform)img.transform;
                    Assert.AreEqual(44f, rt.sizeDelta.x, 0.1f, "Ícone do modo ~44 px");
                    Assert.AreEqual(44f, rt.sizeDelta.y, 0.1f, "Ícone do modo ~44 px");
                    Assert.IsNotNull(img.sprite, "Ícone do modo carrega a arte do Flow");
                    var glow = img.GetComponent<UnityEngine.UI.Outline>();
                    if (glow != null && glow.enabled) selectedGlow = true;
                }
                Assert.AreEqual(4, iconCount, "Cada botão de modo leva o ícone do Flow à esquerda");
                Assert.IsTrue(selectedGlow, "O botão selecionado ganha um brilho suave no ícone");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                PartyUiKit.ResetCacheForTests();
                OrnateUiFrames.ResetTextureCacheForTests();
            }
        }

        [Test]
        public void FlowMaykeArt_AiPanel_UsesCharacterPortraitCatalog_NotInitialLetters()
        {
            PartyUiKit.ResetCacheForTests();
            OrnateUiFrames.ResetTextureCacheForTests();
            var kael = Resources.Load<Texture2D>(CharacterPortraitCatalog.ResourcePathForPortraitId(CharacterPortraitCatalog.DefaultMalePortraitId));
            var val = Resources.Load<Texture2D>(CharacterPortraitCatalog.ResourcePathForPortraitId(CharacterPortraitCatalog.ValeriusPortraitId));
            Assert.IsNotNull(kael, "Retrato do Kael (bb900844) vem do CharacterPortraitCatalog / feat/char-portraits");
            Assert.IsNotNull(val, "Retrato do Valerius (18b24b36) vem do CharacterPortraitCatalog / feat/char-portraits");
            Assert.AreEqual("char_portrait_bb900844", CharacterPortraitCatalog.ResolveForPartyMember(true, "hero", null, "Kael", null));
            Assert.AreEqual("char_portrait_18b24b36", CharacterPortraitCatalog.ResolveForPartyMember(false, "valerius", null, "Valerius", null));

            var host = new GameObject("AiPanelPortraits");
            try
            {
                var panel = host.AddComponent<PartnerAiControlPanel>();
                panel.Build(host.transform);
                var settings = new PartnerAiSettings { MemberId = "valerius", Mode = PartnerAiMode.Aggressive };
                panel.Open(settings, new List<PartyMemberView>
                {
                    new PartyMemberView { MemberId = "hero", Name = "Kael", Role = "Líder", Hp = 100, MaxHp = 100, IsLeader = true },
                    new PartyMemberView { MemberId = "valerius", Name = "Valerius", Role = "Companheiro", Hp = 80, MaxHp = 80 }
                });
                panel.ApplyAnim(2f);

                bool sawKael = false, sawVal = false;
                foreach (var raw in panel.CardRect.GetComponentsInChildren<RawImage>(true))
                {
                    if (raw.texture == null) continue;
                    string n = raw.texture.name ?? "";
                    if (n.Contains(CharacterPortraitCatalog.DefaultMalePortraitId)) sawKael = true;
                    if (n.Contains(CharacterPortraitCatalog.ValeriusPortraitId)) sawVal = true;
                }
                Assert.IsTrue(sawKael, "A linha do Kael usa o retrato bb900844 (recorte ou jpg), não a letra K");
                Assert.IsTrue(sawVal, "A linha do Valerius usa o retrato 18b24b36 (recorte ou jpg), não a letra V");

                foreach (var tx in panel.CardRect.GetComponentsInChildren<Text>(true))
                {
                    if (tx.name != "I") continue;
                    Assert.AreEqual("", tx.text, "Iniciais K/V não aparecem quando o catálogo resolve o retrato");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                PartyUiKit.ResetCacheForTests();
                OrnateUiFrames.ResetTextureCacheForTests();
            }
        }

        [Test]
        public void FlowMaykeArt_HudTargetPortrait_ResolvesLavaCrabWithoutDuplicatingCodexEntry()
        {
            // Integrado com fix/crab-alive: a entrada do códice existe UMA vez só (este branch só entrega o retrato).
            Assert.IsNotNull(PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.GetMonster("khardun_lava_crab"));
            int crabEntries = 0;
            foreach (var m in PlanetDiscover.Core.Monsters.MonsterBestiaryCodex.AllMonsters)
                if (m != null && m.SpeciesId == "khardun_lava_crab") crabEntries++;
            Assert.AreEqual(1, crabEntries, "Entrada do caranguejo de lava duplicada no códice.");
            var tex = CombatTargetHeaderHud.ResolveTargetPortrait("khardun_lava_crab", "Caranguejo de Lava da Crosta");
            Assert.IsNotNull(tex, "Retrato resolve pelo id da espécie mesmo sem a entrada no códice deste branch");
            Assert.IsTrue(CombatTargetHeaderHud.LooksLikeLavaCrab("monster_devorador_crosta", "x"));
            Assert.IsFalse(CombatTargetHeaderHud.LooksLikeLavaCrab("khardun_scout_weak", "Batedor Fraco da Horda"));
            Assert.IsNull(CombatTargetHeaderHud.ResolveTargetPortrait("species_that_does_not_exist_xyz", "Criatura desconhecida xyz"));
        }

        [Test]
        public void JoinModal_MatchesAaaReferenceLayout_WithPopOutPortraitAndEmbeddedKeycapButtons()
        {
            PartyUiKit.ResetCacheForTests();
            var host = new GameObject("JoinModalTestHost");
            try
            {
                var modal = host.AddComponent<PartyJoinModalPanel>();
                modal.Build(host.transform);

                Assert.IsNotNull(modal.Canvas);
                Assert.IsFalse(modal.IsOpen);
                var joinRoot = modal.Canvas.transform.Find("JoinRoot");
                Assert.IsNotNull(joinRoot);
                Assert.IsNotNull(joinRoot.Find("SoftModalBacklight"), "Luz suave atrás do modal");

                var card = joinRoot.Find("JoinCard");
                Assert.IsNotNull(card);
                Assert.IsNotNull(card.Find("Banner"), "Placa superior 'NOVO PARCEIRO NO GRUPO'");
                Assert.AreEqual("NOVO PARCEIRO NO GRUPO", card.Find("Banner/BannerTxt").GetComponent<Text>().text);

                var slot = card.Find("PortraitSlot");
                var clip = slot.Find("PortraitClip") as RectTransform;
                Assert.IsNotNull(clip);
                Assert.IsNotNull(clip.GetComponent<RectMask2D>(), "Recorte lateral/base sem vazar ombros");
                Assert.Greater(clip.offsetMax.y, 0f, "Topo do retrato ultrapassa a borda superior (pop-out do elmo)");

                var content = new PartyJoinModalContent
                {
                    Name = "Valerius Korr",
                    Title = "Grão-Arquiteto da Lâmina",
                    SlotLabel = "1º Parceiro",
                    LoreLine = "Comandante lendário 'Trovão Estelar' que dominou Lâmina Solar, Entropia e Corte Desmontador.",
                    NextObjective = "Atravesse a Entrada da Caverna com Valerius Korr até o Cenário B (Nv. 3–5).",
                    LoreFromStoryData = true
                };
                modal.Show(content, null);
                Assert.IsTrue(modal.IsOpen);
                Assert.AreEqual("VALERIUS KORR", card.Find("TextColumn/Name").GetComponent<Text>().text);
                StringAssert.Contains("1º PARCEIRO", card.Find("TextColumn/Slot").GetComponent<Text>().text);

                int aiClicks = 0, continueClicks = 0;
                modal.OpenAiPanelClicked += () => aiClicks++;
                modal.ContinueClicked += () => continueClicks++;

                var btnAi = card.Find("TextColumn/Actions/BtnAi").GetComponent<Button>();
                var btnContinue = card.Find("TextColumn/Actions/BtnContinue").GetComponent<Button>();
                Assert.IsNotNull(btnAi.GetComponentInChildren<PartyAiKeycapLive>(true), "Keycap dinâmica [Y] embutida");
                Assert.AreEqual("Ver Controle da IA", btnAi.transform.Find("Content/Label").GetComponent<Text>().text);
                Assert.AreEqual("Continuar", btnContinue.transform.Find("Content/Label").GetComponent<Text>().text);

                btnAi.onClick.Invoke();
                btnContinue.onClick.Invoke();
                Assert.AreEqual(1, aiClicks);
                Assert.AreEqual(1, continueClicks);

                modal.Hide();
                Assert.IsFalse(modal.IsOpen);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                PartyUiInputGate.ResetForTests();
                PartyUiKit.ResetCacheForTests();
            }
        }

        [Test]
        public void PartnerAiTutorialOverlay_IsNonBlockingForPromptedKeys_AndHasValidStepIcons()
        {
            PartyUiInputGate.ResetForTests();
            PartyUiKit.ResetCacheForTests();
            var host = new GameObject("AiTutorialNonBlockingTest");
            try
            {
                var overlay = host.AddComponent<PartnerAiTutorialOverlay>();
                overlay.Build(host.transform);

                for (int i = 0; i < PartnerAiTutorialFlow.StepCount; i++)
                {
                    var step = PartnerAiTutorialOverlay.GetStep(i);
                    Assert.IsFalse(string.IsNullOrEmpty(step.IconResourcePath), $"Passo {i} precisa de ícone válido");
                    Assert.IsNotNull(Resources.Load<Texture2D>(step.IconResourcePath),
                        $"Ícone ausente no passo {i}: {step.IconResourcePath}");

                    overlay.ShowStep(i);
                    Assert.IsTrue(overlay.IsOpen);
                    Assert.IsFalse(PartyUiInputGate.IsBlocking,
                        $"Passo {i} do tutorial da party não pode travar PartyUiInputGate (teclas [TAB]/[Y]/[I]/WASD precisam funcionar).");
                }

                overlay.Hide();
                Assert.IsFalse(overlay.IsOpen);
                Assert.IsFalse(PartyUiInputGate.IsBlocking);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                PartyUiInputGate.ResetForTests();
                PartyUiKit.ResetCacheForTests();
            }
        }

        [Test]
        public void CharacterBodyConflict_ResolverSeparatesOverlappingHeroAndValerius_AndTransfersPushWhenPartnerPinnedAgainstPillar()
        {
            var heroGo = new GameObject("Hero_BodyTest");
            var valeriusGo = new GameObject("Valerius_BodyTest");
            try
            {
                // Reproduz o caso exato do print: Herói e Valerius sobrepostos em frente a um pilar/escada atrás de Valerius (z <= -0.10 bloqueado).
                heroGo.transform.position = new Vector3(0f, 0f, 0.12f);
                valeriusGo.transform.position = new Vector3(0f, 0f, -0.05f);

                float heroR = PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius;
                float valR = PlanetDiscover.Presentation.WorldCharacterBodyConflictResolver.ResolveCompanionRadius(valeriusGo.transform);
                Assert.AreEqual(PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ArmoredCompanionBodyRadius, valR, 1e-4f,
                    "Valerius com armadura pesada usa raio ArmoredCompanionBodyRadius");

                var handles = new List<PlanetDiscover.Presentation.WorldBodyHandle>
                {
                    new PlanetDiscover.Presentation.WorldBodyHandle(heroGo.transform, heroR, movable: true, weight: 1.0f),
                    new PlanetDiscover.Presentation.WorldBodyHandle(valeriusGo.transform, valR, movable: true, weight: 1.15f)
                };

                // Valerius está encostado num pilar atrás dele (z < -0.08 bloqueado para Valerius),
                // mas o Herói está livre em +Z. O resolvedor deve transferir a separação restante ao Herói ou desviar lateralmente!
                bool anyResolved = false;
                for (int frame = 0; frame < 2; frame++)
                {
                    if (PlanetDiscover.Presentation.WorldCharacterBodyConflictResolver.ResolveWorldOverlaps(
                            handles,
                            canStep: (idx, from, to) =>
                            {
                                if (idx == 1 && to.z < -0.08f) return false;
                                return true;
                            },
                            applyNewPos: (idx, pos) => handles[idx].Transform.position = new Vector3(pos.x, handles[idx].Transform.position.y, pos.z)))
                    {
                        anyResolved = true;
                    }
                }

                Assert.IsTrue(anyResolved, "Deve corrigir ativamente a sobreposição entre Herói e Valerius");
                Vector2 delta = new Vector2(
                    heroGo.transform.position.x - valeriusGo.transform.position.x,
                    heroGo.transform.position.z - valeriusGo.transform.position.z);
                float minDist = heroR + valR;
                Assert.GreaterOrEqual(delta.magnitude, minDist - 0.01f,
                    $"Herói e Valerius nunca podem permanecer fundidos (dist={delta.magnitude:F3} < min={minDist:F3})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(heroGo);
                UnityEngine.Object.DestroyImmediate(valeriusGo);
            }
        }
    }
}
