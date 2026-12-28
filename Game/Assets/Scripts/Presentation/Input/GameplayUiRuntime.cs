using System.Collections;
using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Instancia a ficha, o bestiário, as configurações e o diário de missões numa cena que não herda
    /// o GameBootstrap (Khar-Dûn, Nave-Mãe). Reusa o UIThemeAndPanelManager da cena se já existir.
    /// Não cria login nem o dock de painéis — isso quebraria o fluxo da Fase 1.
    /// </summary>
    public sealed class GameplayUiRuntime : MonoBehaviour
    {
        public static GameplayUiRuntime Instance { get; private set; }

        public UI.UIThemeAndPanelManager Theme { get; private set; }
        public UI.SplitCharacterModalPanel CharacterModal { get; private set; }
        public UI.BestiaryCodexPanel Bestiary { get; private set; }
        public UI.SettingsModalPanel Settings { get; private set; }
        public UI.Hero3DInspectionStage HeroStage { get; private set; }
        public UI.CombatFloatingFeedbackController Feedback { get; private set; }
        public Label JournalBody { get; private set; }
        public bool IsReady { get; private set; }
        public int CharacterRefreshCount { get; private set; }

        private int _journalTabIndex;
        private GameSession _journalSession;
        private string _journalFallbackObjective = "";
        private VisualElement _journalTabBar;
        private VisualElement _journalScrollHost;
        private Label _journalStatusBanner;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void TryToggleActiveJournal(GameSession session, string fallbackObjective = "")
        {
            var rt = Instance != null ? Instance : FindFirstObjectByType<GameplayUiRuntime>();
            rt?.ToggleJournal(session, fallbackObjective);
        }

        public static GameplayUiRuntime Ensure(GameObject host, GameSession session)
        {
            if (host == null) return null;
            var runtime = host.GetComponent<GameplayUiRuntime>() ?? host.AddComponent<GameplayUiRuntime>();
            Instance = runtime;
            runtime.EnsureInitialized(session);
            return runtime;
        }

        public void EnsureInitialized(GameSession session)
        {
            var e = EnsureInitializedCore(session, false);
            while (e.MoveNext()) { }
        }

        /// <summary>Mesma inicialização, uma parte por frame (sob o loading, t563u).</summary>
        public static IEnumerator EnsureSliced(GameObject host, GameSession session, Action<GameplayUiRuntime> onDone)
        {
            if (host == null) { onDone?.Invoke(null); yield break; }
            var runtime = host.GetComponent<GameplayUiRuntime>() ?? host.AddComponent<GameplayUiRuntime>();
            yield return null;
            var e = runtime.EnsureInitializedCore(session, true);
            while (e.MoveNext()) yield return e.Current;
            onDone?.Invoke(runtime);
        }

        /// <summary>Tempos (ms) das partes da última inicialização.</summary>
        public static string LastInitTimings { get; private set; } = "";

        private IEnumerator EnsureInitializedCore(GameSession session, bool sliced)
        {
            // BuildHost() é chamado em Update() a cada frame para ler atalhos: quando já inicializado,
            // NÃO pode recriar o DOM da ficha nem o loadout 3D do palco 120x/s (travava o menu e a idle!).
            if (IsReady)
            {
                if (session != null) SyncHeroStageModel(session);
                yield break;
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var tl = new System.Text.StringBuilder();
            void M(string k) { tl.Append(k).Append('=').Append(sw.Elapsed.TotalMilliseconds.ToString("0")).Append(' '); sw.Restart(); PlanetDiscover.Presentation.Loading.FrameTag.Init = "após gu." + k; }

            Theme = GetComponent<UI.UIThemeAndPanelManager>() ?? FindFirstObjectByType<UI.UIThemeAndPanelManager>();
            if (Theme == null) Theme = gameObject.AddComponent<UI.UIThemeAndPanelManager>();
            Theme.EnsureInitialized();
            M("theme"); if (sliced) { yield return null; sw.Restart(); }

            HeroStage = GetComponent<UI.Hero3DInspectionStage>() ?? gameObject.AddComponent<UI.Hero3DInspectionStage>();
            if (sliced) { PlanetDiscover.Presentation.Loading.FrameTag.Init = "gu.stage.add"; yield return null; sw.Restart(); }
            if (sliced) { var hs = HeroStage.EnsureBuiltSliced(); while (hs.MoveNext()) { yield return hs.Current; } }
            else HeroStage.EnsureBuilt();
            M("stage"); if (sliced) { yield return null; sw.Restart(); }

            Feedback = GetComponent<UI.CombatFloatingFeedbackController>() ?? gameObject.AddComponent<UI.CombatFloatingFeedbackController>();
            Feedback.Initialize(Theme);
            M("feedback"); if (sliced) { yield return null; sw.Restart(); }

            var hero = session != null && session.PlayerSquad != null && session.PlayerSquad.Count > 0
                ? session.PlayerSquad[0]
                : null;
            CharacterModal = GetComponent<UI.SplitCharacterModalPanel>() ?? gameObject.AddComponent<UI.SplitCharacterModalPanel>();
            CharacterModal.Initialize(
                Theme, HeroStage, Feedback, null, hero,
                session != null ? session.Inventory : null,
                session != null ? session.MedicalBackpack : null);
            if (session != null)
                CharacterModal.SetSession(session);
            M("character"); if (sliced) { yield return null; sw.Restart(); }

            Bestiary = GetComponent<UI.BestiaryCodexPanel>() ?? gameObject.AddComponent<UI.BestiaryCodexPanel>();
            Bestiary.Initialize(Theme, session != null ? session.Bestiary : null);
            M("bestiary"); if (sliced) { yield return null; sw.Restart(); }

            Settings = GetComponent<UI.SettingsModalPanel>() ?? gameObject.AddComponent<UI.SettingsModalPanel>();
            Settings.Initialize(Theme);
            M("settings"); if (sliced) { yield return null; sw.Restart(); }

            BuildJournal();
            M("journal"); if (sliced) { yield return null; sw.Restart(); }
            IsReady = true;
            RefreshCharacter(session);
            UI.LowHpBloodOverlay.Ensure().BindSession(session);
            M("refresh");
            LastInitTimings = tl.ToString().Trim();
        }

        public void RefreshCharacter(GameSession session)
        {
            if (CharacterModal == null || session == null) return;
            CharacterRefreshCount++;
            CharacterModal.SetSession(session);
            SyncHeroStageModel(session);
            var roster = session.GetAllRosterUnits();
            bool currentInRoster = CharacterModal.CurrentUnit != null && roster.Contains(CharacterModal.CurrentUnit);
            if (!currentInRoster && session.PlayerSquad != null && session.PlayerSquad.Count > 0)
                CharacterModal.SetUnit(session.PlayerSquad[0]);
            CharacterModal.SetInventory(session.Inventory);
            CharacterModal.SetMedicalBackpack(session.MedicalBackpack);
        }

        /// <summary>
        /// Sincroniza o palco 3D da ficha com o herói líder ativo (Avatar Customizado M01..F07 no PT 1,
        /// Aliado Canônico Kael/Aelira ou Herói Lendário). Só respawna quando o modelo ou perfil muda.
        /// </summary>
        private void SyncHeroStageModel(GameSession session)
        {
            if (HeroStage == null || session == null || session.Journey == null) return;
            if (CharacterModal != null && (CharacterModal.IsOpen || CharacterModal.IsPreviewingProfessionClass)) return;
            var hero = session.PlayerSquad != null && session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : null;
            bool isMainHero = hero == null
                || PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(hero)
                || !CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(hero);
            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                hero,
                session.Avatar,
                isMainHero: isMainHero,
                isFemaleHero: session.Journey.HeroIsFemale,
                out string modelPath,
                out string profileId);
            if (string.IsNullOrEmpty(modelPath)) return;

            string expectedIdleId = profileId;
            string bodyPreset = hero != null && !string.IsNullOrWhiteSpace(hero.BodyPresetId)
                ? hero.BodyPresetId
                : (session.Avatar != null && session.Avatar.IsConfigured ? session.Avatar.BodyPresetId : null);
            if (!UI.Hero3DInspectionStage.ShowWeaponsOnStage
                && !string.IsNullOrWhiteSpace(bodyPreset)
                && modelPath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string avIdle = CharacterIdlePersonalityCatalog.ResolveId(bodyPreset);
                if (!string.IsNullOrEmpty(avIdle))
                    expectedIdleId = avIdle;
            }

            if (HeroStage.MatchesUnitModel(modelPath, expectedIdleId)) return;
            HeroStage.SpawnOrRefreshHeroModelForProfile(modelPath, profileId, hero);
        }

        public void ToggleCharacterTab(GameSession session, UI.CharacterModalTab tab)
        {
            EnsureInitialized(session);
            RefreshCharacter(session);
            CharacterModal?.Toggle(tab);
        }

        public void ToggleBestiary(GameSession session)
        {
            EnsureInitialized(session);
            if (Theme == null || Bestiary == null) return;
            if (Theme.IsPanelOpen(UI.ExclusivePanelId.BestiaryCodex))
            {
                Theme.CloseAll();
                return;
            }
            Bestiary.BindDiscoveryState(session != null ? session.Bestiary : null);
            Theme.OpenExclusive(UI.ExclusivePanelId.BestiaryCodex);
        }

        public void ToggleJournal(GameSession session, string fallbackObjective)
        {
            EnsureInitialized(session);
            if (Theme == null) return;
            _journalSession = session;
            _journalFallbackObjective = fallbackObjective ?? "";
            if (JournalBody != null)
                JournalBody.text = BuildJournalText(session, fallbackObjective);

            // Diário de Missões integrado ao Menu Principal do Personagem (aba MISSÕES AAA)
            if (CharacterModal != null)
            {
                if (Theme.IsPanelOpen(UI.ExclusivePanelId.Journal))
                    Theme.CloseAll();
                if (session != null)
                    RefreshCharacter(session);
                CharacterModal.SetMissionsFallbackObjective(_journalFallbackObjective);
                CharacterModal.Toggle(UI.CharacterModalTab.Missions);
                return;
            }

            if (Theme.IsPanelOpen(UI.ExclusivePanelId.Journal))
            {
                Theme.CloseAll();
                return;
            }
            RefreshJournalUi();
            Theme.OpenExclusive(UI.ExclusivePanelId.Journal);
        }

        public void OpenSettings()
        {
            EnsureInitialized(null);
            Settings?.Open(returnToMainMenu: false);
        }

        public bool IsBlockingWorld()
        {
            if (UI.MenuOpenState.BigMapOpen) return true;
            if (Theme == null) return false;
            return Theme.IsPanelVisibleOrClosing(UI.ExclusivePanelId.SplitCharacterModal)
                || Theme.IsPanelVisibleOrClosing(UI.ExclusivePanelId.BestiaryCodex)
                || Theme.IsPanelVisibleOrClosing(UI.ExclusivePanelId.Settings)
                || Theme.IsPanelVisibleOrClosing(UI.ExclusivePanelId.Journal);
        }

        /// <summary>Ficha/inventário, bestiário ou diário abertos (menus de gameplay: o mundo continua rodando).</summary>
        public bool IsGameplayMenuOpen()
        {
            if (Theme == null) return false;
            return Theme.IsPanelVisibleOrClosing(UI.ExclusivePanelId.SplitCharacterModal)
                || Theme.IsPanelVisibleOrClosing(UI.ExclusivePanelId.BestiaryCodex)
                || Theme.IsPanelVisibleOrClosing(UI.ExclusivePanelId.Journal);
        }

        /// <summary>Configurações abertas (rebind de teclas: o mundo corre, mas o input de jogo fica travado).</summary>
        public bool IsSettingsOpen()
        {
            return Theme != null && Theme.IsPanelVisibleOrClosing(UI.ExclusivePanelId.Settings);
        }

        /// <summary>Fecha qualquer painel exclusivo (ficha, bestiário, diário, configurações). Ex.: o herói morreu.</summary>
        public void CloseAllExclusivePanels()
        {
            if (Theme != null) Theme.CloseAll();
        }

        public GameplayShortcutHost BuildHost(GameSession session, string fallbackObjective, Action toggleMap, Action quickSave, Action cycleMinimap = null, Func<bool> tryCloseLegacy = null)
        {
            EnsureInitialized(session);
            return new GameplayShortcutHost
            {
                Theme = Theme,
                Settings = Settings,
                ToggleCharacterTab = tab => ToggleCharacterTab(session, tab),
                ToggleBestiary = () => ToggleBestiary(session),
                ToggleJournal = () => ToggleJournal(session, fallbackObjective),
                ToggleMap = toggleMap,
                CycleMinimap = cycleMinimap,
                QuickSave = quickSave,
                TryCloseSubModal = () => CharacterModal != null && CharacterModal.IsOpen && CharacterModal.TryConsumeCancelForSubModal(),
                TryCloseLegacyMenus = tryCloseLegacy,
                OpenSettings = OpenSettings
            };
        }

        public static string BuildJournalText(GameSession session, string fallbackObjective)
        {
            var sb = new System.Text.StringBuilder();
            string objective = fallbackObjective;
            if (session?.Chapter01Trilogy != null && !string.IsNullOrWhiteSpace(session.Chapter01Trilogy.ActiveObjectiveText))
                objective = session.Chapter01Trilogy.ActiveObjectiveText;
            if (!string.IsNullOrWhiteSpace(objective))
            {
                sb.AppendLine("Objetivo atual");
                sb.AppendLine(objective.Trim());
                sb.AppendLine();
            }

            if (session?.MainStory != null)
            {
                var ch = MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory);
                if (ch != null)
                {
                    sb.Append("Crônicas de ANU — ");
                    string title = !string.IsNullOrWhiteSpace(ch.Title) ? ch.Title : ch.ChapterId;
                    sb.AppendLine(title ?? "");
                    if (!string.IsNullOrWhiteSpace(ch.BoardSequenceSummary))
                        sb.AppendLine(ch.BoardSequenceSummary);
                }
                else
                    sb.AppendLine("Crônicas de ANU — todas as etapas desta fase foram concluídas.");
            }

            if (sb.Length == 0) return "Nenhuma missão ativa no momento.";
            return sb.ToString().Trim();
        }

        private void BuildJournal()
        {
            var (backdrop, _, body) = UI.PDDesignSystem.CreateModalShell(
                "✦ CRÔNICAS DE ANU ✦",
                "DIÁRIO DE MISSÕES",
                "História Principal, Missões Diárias (Pó de Estrela) e Secundárias de Classe.",
                maxWidthPx: 860f,
                onClose: () => Theme.CloseAll());
            backdrop.name = "journal_overlay";

            // Preserva JournalBody (Label) para compatibilidade com testes EditMode
            var summaryLbl = new Label("Nenhuma missão ativa no momento.") { name = "journal_summary_body" };
            summaryLbl.style.whiteSpace = WhiteSpace.Normal;
            summaryLbl.style.fontSize = 12;
            summaryLbl.style.color = new Color(0.76f, 0.86f, 0.96f, 0.90f);
            summaryLbl.style.marginBottom = 8;
            summaryLbl.style.display = DisplayStyle.None;
            body.Add(summaryLbl);
            JournalBody = summaryLbl;

            _journalTabBar = new VisualElement { name = "journal_tab_bar" };
            _journalTabBar.style.flexDirection = FlexDirection.Row;
            _journalTabBar.style.marginBottom = 10;
            body.Add(_journalTabBar);

            _journalStatusBanner = new Label("") { name = "journal_status_banner" };
            _journalStatusBanner.style.display = DisplayStyle.None;
            _journalStatusBanner.style.whiteSpace = WhiteSpace.Normal;
            _journalStatusBanner.style.fontSize = 12.5f;
            _journalStatusBanner.style.unityFontStyleAndWeight = FontStyle.Bold;
            _journalStatusBanner.style.color = new Color(0.68f, 1.00f, 0.86f, 1f);
            _journalStatusBanner.style.backgroundColor = new Color(0.05f, 0.22f, 0.16f, 0.94f);
            _journalStatusBanner.style.borderTopWidth = _journalStatusBanner.style.borderBottomWidth =
                _journalStatusBanner.style.borderLeftWidth = _journalStatusBanner.style.borderRightWidth = 1f;
            _journalStatusBanner.style.borderTopColor = _journalStatusBanner.style.borderBottomColor =
                _journalStatusBanner.style.borderLeftColor = _journalStatusBanner.style.borderRightColor = new Color(0.32f, 0.95f, 0.72f, 0.70f);
            _journalStatusBanner.style.borderTopLeftRadius = _journalStatusBanner.style.borderTopRightRadius =
                _journalStatusBanner.style.borderBottomLeftRadius = _journalStatusBanner.style.borderBottomRightRadius = 6f;
            _journalStatusBanner.style.paddingTop = _journalStatusBanner.style.paddingBottom = 7;
            _journalStatusBanner.style.paddingLeft = _journalStatusBanner.style.paddingRight = 12;
            _journalStatusBanner.style.marginBottom = 10;
            body.Add(_journalStatusBanner);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "journal_content_scroll" };
            scroll.style.maxHeight = 540f;
            scroll.style.minHeight = 320f;
            _journalScrollHost = scroll.contentContainer;
            _journalScrollHost.style.flexDirection = FlexDirection.Column;
            _journalScrollHost.style.paddingRight = 6;
            body.Add(scroll);

            Theme.RegisterPanel(UI.ExclusivePanelId.Journal, backdrop);
        }

        private void ShowJournalBanner(string message, bool isError = false)
        {
            if (_journalStatusBanner == null) return;
            if (string.IsNullOrWhiteSpace(message))
            {
                _journalStatusBanner.style.display = DisplayStyle.None;
                return;
            }
            _journalStatusBanner.text = message;
            _journalStatusBanner.style.color = isError ? new Color(1.00f, 0.82f, 0.76f, 1f) : new Color(0.76f, 1.00f, 0.88f, 1f);
            _journalStatusBanner.style.backgroundColor = isError ? new Color(0.28f, 0.08f, 0.09f, 0.94f) : new Color(0.05f, 0.22f, 0.16f, 0.94f);
            var bCol = isError ? new Color(1.00f, 0.44f, 0.36f, 0.76f) : new Color(0.32f, 0.95f, 0.72f, 0.70f);
            _journalStatusBanner.style.borderTopColor = _journalStatusBanner.style.borderBottomColor =
                _journalStatusBanner.style.borderLeftColor = _journalStatusBanner.style.borderRightColor = bCol;
            _journalStatusBanner.style.display = DisplayStyle.Flex;
        }

        private void RefreshJournalUi()
        {
            if (_journalTabBar == null || _journalScrollHost == null) return;
            var s = _journalSession;
            if (s != null && s.DailyMissions != null && s.Clock != null && s.Galaxy != null)
                DailyMissionSystem.EnsureBoardForDay(s.DailyMissions, s.Clock.Day, s.Galaxy.GalaxySeed);

            int readyDailies = 0;
            if (s?.DailyMissions?.TodayMissions != null)
            {
                foreach (var d in s.DailyMissions.TodayMissions)
                    if (d != null && d.IsReadyToClaim) readyDailies++;
                if (s.DailyMissions.IsFullChestReady) readyDailies++;
            }

            int readySides = 0;
            if (s?.SideQuests?.AcceptedQuests != null)
            {
                foreach (var a in s.SideQuests.AcceptedQuests)
                {
                    if (a == null || a.Completed) continue;
                    var def = SideQuestCatalog.Get(a.QuestId);
                    if (def != null && a.Progress >= def.RequiredCount) readySides++;
                }
            }

            _journalTabBar.Clear();
            string[] tabLabels =
            {
                "✦ HISTÓRIA PRINCIPAL",
                readyDailies > 0 ? $"DIÁRIAS ({readyDailies} PRONTAS!)" : "MISSÕES DIÁRIAS",
                readySides > 0 ? $"◇ SECUNDÁRIAS ({readySides} PRONTAS!)" : "◇ SECUNDÁRIAS & CLASSES"
            };
            for (int i = 0; i < tabLabels.Length; i++)
            {
                int idx = i;
                bool active = _journalTabIndex == idx;
                var btn = new Button(() =>
                {
                    _journalTabIndex = idx;
                    ShowJournalBanner("");
                    RefreshJournalUi();
                }) { text = tabLabels[idx] };
                btn.style.flexGrow = 1;
                btn.style.height = 36;
                btn.style.marginRight = i < tabLabels.Length - 1 ? 8 : 0;
                btn.style.fontSize = 12;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.color = active ? new Color(1.00f, 0.94f, 0.74f, 1f) : new Color(0.68f, 0.78f, 0.90f, 0.92f);
                btn.style.backgroundColor = active ? new Color(0.14f, 0.24f, 0.42f, 0.98f) : new Color(0.05f, 0.09f, 0.18f, 0.90f);
                btn.style.borderTopWidth = btn.style.borderBottomWidth = btn.style.borderLeftWidth = btn.style.borderRightWidth = 1.5f;
                var bc = active ? new Color(0.95f, 0.78f, 0.34f, 0.88f) : new Color(0.28f, 0.46f, 0.68f, 0.38f);
                btn.style.borderTopColor = btn.style.borderBottomColor = btn.style.borderLeftColor = btn.style.borderRightColor = bc;
                btn.style.borderTopLeftRadius = btn.style.borderTopRightRadius =
                    btn.style.borderBottomLeftRadius = btn.style.borderBottomRightRadius = 7f;
                _journalTabBar.Add(btn);
            }

            _journalScrollHost.Clear();
            if (s == null)
            {
                if (JournalBody != null)
                {
                    JournalBody.style.display = DisplayStyle.Flex;
                    _journalScrollHost.Add(new Label(JournalBody.text) { style = { whiteSpace = WhiteSpace.Normal, color = Color.white, fontSize = 14 } });
                }
                return;
            }

            if (_journalTabIndex == 0) RenderJournalMainStoryTab(s);
            else if (_journalTabIndex == 1) RenderJournalDailiesTab(s);
            else RenderJournalSideQuestsTab(s);
        }

        private void RenderJournalMainStoryTab(GameSession s)
        {
            var ch = s.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(s.MainStory) : null;
            if (s.Chapter01Trilogy != null && !s.Chapter01Trilogy.Phase1Completed && !string.IsNullOrWhiteSpace(s.Chapter01Trilogy.ActiveObjectiveText))
            {
                var card = CreateJournalCard(new Color(0.12f, 0.10f, 0.05f, 0.92f), new Color(0.94f, 0.76f, 0.32f, 0.56f));
                card.Add(CreateJournalLabel("◆ OBJETIVO ATUAL EM KHAR-DÛN (CAPÍTULO I)", 11, FontStyle.Bold, new Color(1.00f, 0.88f, 0.52f, 1f)));
                card.Add(CreateJournalLabel(s.Chapter01Trilogy.ActiveObjectiveText, 14, FontStyle.Bold, Color.white, marginTop: 4));
                _journalScrollHost.Add(card);
            }

            if (ch == null)
            {
                var doneCard = CreateJournalCard(new Color(0.06f, 0.18f, 0.14f, 0.92f), new Color(0.36f, 0.95f, 0.72f, 0.65f));
                doneCard.Add(CreateJournalLabel("★ CRÔNICAS DE ANU CONCLUÍDAS — A ESPIRAL DA BORBOLETA!", 15, FontStyle.Bold, new Color(1.00f, 0.90f, 0.52f, 1f)));
                doneCard.Add(CreateJournalLabel($"Fragmentos da Espada do Destino: {s.MainStory?.SwordFragmentsCollected ?? 7}/{MainStoryChroniclesCatalog.TotalSwordFragments}", 12.5f, FontStyle.Normal, new Color(0.84f, 0.94f, 1f, 0.95f), marginTop: 4));
                _journalScrollHost.Add(doneCard);
                return;
            }

            var (curr, req, ready) = MainStoryChroniclesCatalog.GetChapterProgress(
                s.MainStory, s.GetHighestBaseUpgradeLevel(), s.Story?.VisitedPlanetIds);

            var mainCard = CreateJournalCard(new Color(0.06f, 0.10f, 0.20f, 0.94f), new Color(0.94f, 0.76f, 0.34f, 0.60f));
            mainCard.Add(CreateJournalLabel($"◆ {ch.ActLabel}  ·  {ch.WorldName}  ·  Espada do Destino {s.MainStory.SwordFragmentsCollected}/{MainStoryChroniclesCatalog.TotalSwordFragments}", 10.5f, FontStyle.Bold, new Color(0.96f, 0.84f, 0.48f, 1f)));
            mainCard.Add(CreateJournalLabel(ch.Title, 18, FontStyle.Bold, new Color(1.00f, 0.96f, 0.84f, 1f), marginTop: 4));
            if (!string.IsNullOrWhiteSpace(ch.OpeningDialogue))
                mainCard.Add(CreateJournalLabel($"\"{ch.OpeningDialogue}\" — {ch.SpeakerName}", 12, FontStyle.Italic, new Color(0.76f, 0.87f, 0.97f, 0.92f), marginTop: 6));

            mainCard.Add(CreateJournalLabel($"Objetivo ({curr}/{req}): {ch.ObjectiveSummary}", 13, FontStyle.Bold, ready ? new Color(0.46f, 1.00f, 0.78f, 1f) : new Color(0.92f, 0.96f, 1f, 1f), marginTop: 10));
            mainCard.Add(CreateJournalProgressBar(req > 0 ? Mathf.Clamp01(curr / (float)req) : 0f, ready ? new Color(0.28f, 0.96f, 0.70f, 1f) : new Color(0.94f, 0.76f, 0.32f, 1f)));
            mainCard.Add(CreateJournalLabel($"✦ Recompensas: +{ch.RewardCrystalDust} Pó de Estrela · +{ch.RewardGold:N0} SOB · +{ch.RewardXp} XP · +{ch.RewardJp} JP", 11.5f, FontStyle.Bold, new Color(0.98f, 0.86f, 0.50f, 1f), marginTop: 6));

            // Enigma integrado do capítulo
            if (!string.IsNullOrWhiteSpace(ch.PuzzleTitle))
            {
                var puzRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 10 } };
                string puzStatus = s.MainStory.ChapterPuzzleSolved ? "✓ RESOLVIDO" : "PENDENTE";
                puzRow.Add(CreateJournalLabel($"Enigma: {ch.PuzzleTitle} ({puzStatus})", 12, FontStyle.Bold, s.MainStory.ChapterPuzzleSolved ? new Color(0.46f, 0.98f, 0.76f, 1f) : new Color(0.64f, 0.88f, 1.00f, 1f)));
                if (!s.MainStory.ChapterPuzzleSolved)
                {
                    puzRow.Add(CreateJournalActionBtn("Resolver Enigma", new Color(0.12f, 0.34f, 0.58f, 0.96f), () =>
                    {
                        var r = s.SolveCurrentMainStoryPuzzle();
                        ShowJournalBanner(r.Message, !r.Ok);
                        RefreshJournalUi();
                    }));
                }
                mainCard.Add(puzRow);
            }

            // Dilema de Peso Real (Personagem-Âncora)
            if (ch.AnchorSpec != null)
            {
                mainCard.Add(CreateJournalLabel($"Dilema de Peso Real — {ch.AnchorSpec.AnchorNpcName}: {ch.AnchorSpec.DilemmaSummary}", 11.5f, FontStyle.Normal, new Color(0.95f, 0.84f, 0.72f, 0.96f), marginTop: 10));
                var stanceRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
                AddStanceButton(stanceRow, s, ChapterConsequenceStance.ShortcutAtCost, "Atalho (1.0×)", new Color(0.48f, 0.22f, 0.16f, 0.95f));
                AddStanceButton(stanceRow, s, ChapterConsequenceStance.CompassionBrutalHorde, "Compaixão (Horda)", new Color(0.14f, 0.42f, 0.32f, 0.95f));
                AddStanceButton(stanceRow, s, ChapterConsequenceStance.AwakenedThirdWay, "Terceira Via (Enigma)", new Color(0.24f, 0.24f, 0.54f, 0.95f));
                mainCard.Add(stanceRow);
            }

            var claimRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 12 } };
            var claimBtn = CreateJournalActionBtn(
                ready ? $"✦ CONCLUIR {ch.ActLabel}" : "OBJETIVO EM ANDAMENTO",
                ready ? new Color(0.08f, 0.50f, 0.36f, 0.98f) : new Color(0.16f, 0.20f, 0.28f, 0.85f),
                () =>
                {
                    var r = s.ClaimCurrentMainStoryChapter();
                    ShowJournalBanner(r.Message, !r.Ok);
                    RefreshJournalUi();
                });
            claimBtn.SetEnabled(ready);
            claimRow.Add(claimBtn);
            mainCard.Add(claimRow);

            _journalScrollHost.Add(mainCard);
        }

        private void AddStanceButton(VisualElement parent, GameSession s, ChapterConsequenceStance stance, string label, Color bg)
        {
            bool selected = s.MainStory != null && s.MainStory.SelectedChapterStance == stance;
            var b = CreateJournalActionBtn(selected ? $"✓ {label}" : label, selected ? new Color(0.56f, 0.42f, 0.12f, 0.98f) : bg, () =>
            {
                var r = s.SelectMainStoryStance(stance);
                ShowJournalBanner(r.Message, !r.Ok);
                RefreshJournalUi();
            });
            b.style.marginRight = 6;
            b.style.marginBottom = 4;
            parent.Add(b);
        }

        private void RenderJournalDailiesTab(GameSession s)
        {
            var board = s.DailyMissions;
            if (board == null || board.TodayMissions == null) return;

            int streakPct = Mathf.RoundToInt((board.StreakCrystalDustMultiplier - 1f) * 100f);
            var chestCard = CreateJournalCard(
                board.IsFullChestReady ? new Color(0.14f, 0.12f, 0.04f, 0.96f) : new Color(0.05f, 0.09f, 0.18f, 0.92f),
                board.IsFullChestReady ? new Color(1.00f, 0.84f, 0.36f, 0.85f) : new Color(0.32f, 0.56f, 0.80f, 0.42f));

            var chestTop = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
            chestTop.Add(CreateJournalLabel(
                $"★ BAÚ CÓSMICO DIÁRIO ({board.ClaimedCountToday}/{board.TodayMissions.Count})  ·  Sequência: {board.DailyStreakDays}d (+{streakPct}% Pó)",
                13, FontStyle.Bold, new Color(1.00f, 0.89f, 0.52f, 1f)));
            if (board.IsFullChestReady)
            {
                chestTop.Add(CreateJournalActionBtn("✦ ABRIR BAÚ 5/5", new Color(0.56f, 0.40f, 0.10f, 0.98f), () =>
                {
                    var r = s.ClaimDailyCompletionChest();
                    ShowJournalBanner(r.Message, !r.Ok);
                    RefreshJournalUi();
                }));
            }
            else if (board.FullCompletionChestClaimed)
            {
                chestTop.Add(CreateJournalLabel("✓ BAÚ RESGATADO HOJE", 11, FontStyle.Bold, new Color(0.46f, 0.98f, 0.76f, 1f)));
            }
            chestCard.Add(chestTop);
            chestCard.Add(CreateJournalProgressBar(
                board.TodayMissions.Count > 0 ? board.ClaimedCountToday / (float)board.TodayMissions.Count : 0f,
                new Color(0.96f, 0.80f, 0.34f, 1f)));
            _journalScrollHost.Add(chestCard);

            for (int i = 0; i < board.TodayMissions.Count; i++)
            {
                var d = board.TodayMissions[i];
                if (d == null) continue;
                bool ready = d.IsReadyToClaim;
                var card = CreateJournalCard(
                    ready ? new Color(0.05f, 0.18f, 0.14f, 0.95f) : (d.Claimed ? new Color(0.04f, 0.06f, 0.11f, 0.65f) : new Color(0.05f, 0.09f, 0.17f, 0.92f)),
                    ready ? new Color(0.32f, 0.96f, 0.72f, 0.74f) : new Color(0.28f, 0.46f, 0.68f, 0.34f));

                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
                row.Add(CreateJournalLabel(d.Title, 13.5f, FontStyle.Bold, d.Claimed ? new Color(0.58f, 0.66f, 0.76f, 0.85f) : (ready ? new Color(0.66f, 1.00f, 0.84f, 1f) : new Color(0.74f, 0.90f, 1.00f, 1f))));
                if (d.Claimed)
                {
                    row.Add(CreateJournalLabel("✓ CONCLUÍDA", 11, FontStyle.Bold, new Color(0.48f, 0.86f, 0.68f, 0.90f)));
                }
                else if (ready)
                {
                    string tid = d.TemplateId;
                    row.Add(CreateJournalActionBtn("✦ RESGATAR", new Color(0.08f, 0.50f, 0.36f, 0.98f), () =>
                    {
                        var r = s.ClaimDailyMission(tid);
                        ShowJournalBanner(r.Message, !r.Ok);
                        RefreshJournalUi();
                    }));
                }
                else
                {
                    row.Add(CreateJournalLabel($"{d.CurrentCount}/{d.TargetCount}", 12, FontStyle.Bold, new Color(0.95f, 0.86f, 0.54f, 1f)));
                }
                card.Add(row);
                card.Add(CreateJournalLabel(d.Description, 11.5f, FontStyle.Normal, new Color(0.80f, 0.88f, 0.95f, 0.94f), marginTop: 3));
                card.Add(CreateJournalProgressBar(d.TargetCount > 0 ? Mathf.Clamp01(d.CurrentCount / (float)d.TargetCount) : 1f, ready ? new Color(0.30f, 0.96f, 0.72f, 1f) : new Color(0.28f, 0.70f, 0.98f, 1f)));
                int dust = Mathf.Max(1, Mathf.RoundToInt(d.RewardCrystalDust * board.StreakCrystalDustMultiplier));
                card.Add(CreateJournalLabel($"✦ +{dust} Pó de Estrela  ·  +{d.RewardGold:N0} SOB  ·  +{d.RewardJp} JP", 10.5f, FontStyle.Bold, new Color(0.96f, 0.84f, 0.50f, 0.95f), marginTop: 4));
                _journalScrollHost.Add(card);
            }
        }

        private void RenderJournalSideQuestsTab(GameSession s)
        {
            if (s.SideQuests == null) return;
            int chap = s.MainStory != null ? s.MainStory.CurrentChapterIndex : 0;
            var all = SideQuestCatalog.AllQuests;
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                if (q == null) continue;
                var status = SideQuestCatalog.GetStatus(s.SideQuests, q.QuestId, chap);
                if (status == SideQuestStatus.Locked) continue;

                var acc = s.SideQuests.AcceptedQuests?.Find(a => a.QuestId == q.QuestId);
                int prog = acc != null ? acc.Progress : 0;
                bool ready = status == SideQuestStatus.ReadyToClaim;
                bool completed = status == SideQuestStatus.Completed;

                var card = CreateJournalCard(
                    ready ? new Color(0.05f, 0.18f, 0.14f, 0.95f) : new Color(0.05f, 0.09f, 0.17f, 0.90f),
                    ready ? new Color(0.32f, 0.96f, 0.72f, 0.74f) : new Color(0.28f, 0.46f, 0.68f, 0.34f));

                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
                string titleText = !string.IsNullOrEmpty(q.UnlocksClassDisplayName) ? $"{q.Title}  [Classe: {q.UnlocksClassDisplayName}]" : q.Title;
                row.Add(CreateJournalLabel(titleText, 13, FontStyle.Bold, completed ? new Color(0.58f, 0.66f, 0.76f, 0.85f) : (ready ? new Color(0.66f, 1.00f, 0.84f, 1f) : new Color(0.98f, 0.88f, 0.56f, 1f))));

                string qid = q.QuestId;
                if (completed)
                {
                    row.Add(CreateJournalLabel("✓ CONCLUÍDA", 11, FontStyle.Bold, new Color(0.48f, 0.86f, 0.68f, 0.90f)));
                }
                else if (ready)
                {
                    row.Add(CreateJournalActionBtn("✦ RESGATAR", new Color(0.08f, 0.50f, 0.36f, 0.98f), () =>
                    {
                        var r = s.ClaimSideQuest(qid);
                        ShowJournalBanner(r.Message, !r.Ok);
                        RefreshJournalUi();
                    }));
                }
                else if (status == SideQuestStatus.Available)
                {
                    row.Add(CreateJournalActionBtn("ACEITAR", new Color(0.14f, 0.36f, 0.62f, 0.96f), () =>
                    {
                        var r = s.AcceptSideQuest(qid);
                        ShowJournalBanner(r.Message, !r.Ok);
                        RefreshJournalUi();
                    }));
                }
                else
                {
                    row.Add(CreateJournalLabel($"{prog}/{q.RequiredCount}", 12, FontStyle.Bold, new Color(0.68f, 0.88f, 1.00f, 1f)));
                }
                card.Add(row);
                card.Add(CreateJournalLabel(q.ObjectiveSummary, 11.5f, FontStyle.Normal, new Color(0.80f, 0.88f, 0.95f, 0.94f), marginTop: 3));
                if (status == SideQuestStatus.Active || ready)
                    card.Add(CreateJournalProgressBar(q.RequiredCount > 0 ? Mathf.Clamp01(prog / (float)q.RequiredCount) : 1f, ready ? new Color(0.30f, 0.96f, 0.72f, 1f) : new Color(0.30f, 0.72f, 0.98f, 1f)));
                card.Add(CreateJournalLabel($"✦ +{q.RewardCrystalDust} Pó  ·  +{q.RewardGold:N0} SOB  ·  +{q.RewardXp} XP  ·  +{q.RewardJp} JP", 10.5f, FontStyle.Bold, new Color(0.96f, 0.84f, 0.50f, 0.95f), marginTop: 4));
                _journalScrollHost.Add(card);
            }
        }

        private static VisualElement CreateJournalCard(Color bg, Color border)
        {
            var card = new VisualElement();
            card.style.flexDirection = FlexDirection.Column;
            card.style.backgroundColor = bg;
            card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = 1f;
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = border;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius =
                card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 8f;
            card.style.paddingTop = card.style.paddingBottom = 10;
            card.style.paddingLeft = card.style.paddingRight = 14;
            card.style.marginBottom = 8;
            return card;
        }

        private static Label CreateJournalLabel(string text, float size, FontStyle style, Color color, float marginTop = 0f)
        {
            var lbl = new Label(text ?? "");
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.fontSize = size;
            lbl.style.unityFontStyleAndWeight = style;
            lbl.style.color = color;
            lbl.style.marginTop = marginTop;
            return lbl;
        }

        private static VisualElement CreateJournalProgressBar(float ratio01, Color fillColor)
        {
            var rail = new VisualElement();
            rail.style.height = 5;
            rail.style.marginTop = 6;
            rail.style.backgroundColor = new Color(0.02f, 0.05f, 0.11f, 0.92f);
            rail.style.borderTopLeftRadius = rail.style.borderTopRightRadius =
                rail.style.borderBottomLeftRadius = rail.style.borderBottomRightRadius = 3f;
            var fill = new VisualElement();
            fill.style.height = Length.Percent(100);
            fill.style.width = Length.Percent(Mathf.Clamp01(ratio01) * 100f);
            fill.style.backgroundColor = fillColor;
            fill.style.borderTopLeftRadius = fill.style.borderTopRightRadius =
                fill.style.borderBottomLeftRadius = fill.style.borderBottomRightRadius = 3f;
            rail.Add(fill);
            return rail;
        }

        private static Button CreateJournalActionBtn(string text, Color bg, Action onClick)
        {
            var b = new Button(() => onClick?.Invoke()) { text = text };
            b.style.height = 28;
            b.style.paddingLeft = b.style.paddingRight = 12;
            b.style.fontSize = 11;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.color = Color.white;
            b.style.backgroundColor = bg;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 1f;
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = new Color(0.95f, 0.84f, 0.46f, 0.72f);
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius =
                b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 6f;
            return b;
        }
    }
}
