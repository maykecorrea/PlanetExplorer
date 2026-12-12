using System.Collections;
using System;
using PlanetDiscover.Backend;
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
        public UI.UIThemeAndPanelManager Theme { get; private set; }
        public UI.SplitCharacterModalPanel CharacterModal { get; private set; }
        public UI.BestiaryCodexPanel Bestiary { get; private set; }
        public UI.SettingsModalPanel Settings { get; private set; }
        public UI.Hero3DInspectionStage HeroStage { get; private set; }
        public UI.CombatFloatingFeedbackController Feedback { get; private set; }
        public Label JournalBody { get; private set; }
        public bool IsReady { get; private set; }
        public int CharacterRefreshCount { get; private set; }

        public static GameplayUiRuntime Ensure(GameObject host, GameSession session)
        {
            if (host == null) return null;
            var runtime = host.GetComponent<GameplayUiRuntime>() ?? host.AddComponent<GameplayUiRuntime>();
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
            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                hero,
                session.Avatar,
                isMainHero: true,
                isFemaleHero: session.Journey.HeroIsFemale,
                out string modelPath,
                out string profileId);
            if (string.IsNullOrEmpty(modelPath)) return;

            string expectedIdleId = profileId;
            if (!UI.Hero3DInspectionStage.ShowWeaponsOnStage
                && hero != null
                && !string.IsNullOrWhiteSpace(hero.BodyPresetId)
                && modelPath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string avIdle = CharacterIdlePersonalityCatalog.ResolveId(hero.BodyPresetId);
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
            if (Theme.IsPanelOpen(UI.ExclusivePanelId.Journal))
            {
                Theme.CloseAll();
                return;
            }
            if (JournalBody != null)
                JournalBody.text = BuildJournalText(session, fallbackObjective);
            Theme.OpenExclusive(UI.ExclusivePanelId.Journal);
        }

        public void OpenSettings()
        {
            EnsureInitialized(null);
            Settings?.Open(returnToMainMenu: false);
        }

        public bool IsBlockingWorld()
        {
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
                "MISSÕES",
                "Acompanhe o objetivo atual e a história principal.",
                maxWidthPx: 680f,
                onClose: () => Theme.CloseAll());
            backdrop.name = "journal_overlay";
            var bodyLbl = new Label("Nenhuma missão ativa no momento.");
            bodyLbl.style.whiteSpace = WhiteSpace.Normal;
            bodyLbl.style.fontSize = 16;
            bodyLbl.style.color = new Color(0.90f, 0.93f, 0.97f);
            body.Add(bodyLbl);
            Theme.RegisterPanel(UI.ExclusivePanelId.Journal, backdrop);
            JournalBody = bodyLbl;
        }
    }
}
