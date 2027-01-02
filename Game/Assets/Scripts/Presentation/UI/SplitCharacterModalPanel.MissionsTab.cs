using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aba MISSÕES (DIÁRIO DE MISSÕES · CRÔNICAS DE ANU AAA) integrada diretamente ao Menu Principal
    /// do Personagem (<see cref="SplitCharacterModalPanel"/>) — também aberta pela tecla [J] e pelo
    /// rastreador de missões no HUD.
    ///
    /// Substitui a antiga janela reta estilo DOS por um códice cósmico gamificado com:
    /// - Fundo estelar <c>bg_missions_chronicle.png</c> + molduras 9-slice metálicas <c>frame_missions_hero_banner.png</c>
    ///   e <c>frame_missions_card.png</c> + baú cósmico <c>icon_missions_vault_chest.png</c>;
    /// - Banner monumental com os 7 Fragmentos da Espada do Destino, Pó de Estrela e objetivo vivo do planeta
    ///   (Khar-Dûn, Vael-Mora com rastreador das 3 Chaves e Forja do Anão);
    /// - 3 sub-abas com contadores vivos: História Principal, Missões Diárias e Secundárias &amp; Classes;
    /// - Layout em 2 colunas gamificado com Códice da Borboleta, Enigma Integrado, Conselho do Dilema (3 pilares)
    ///   e Linha do Tempo dos Capítulos.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string MissionsTabIconResource = "Textures/UI/Tabs/tab_missions_icon";
        public const int MissionsHistoricalSubTabIndex = 5;
        public const string MissionsHistoricalTabIconResource = "Textures/UI/Tabs/tab_historical_icon";
        public const string MissionsStylesheetResource = "UI/MissionsJournalTab";
        public const string MissionsBackdropResource = "Textures/UI/Missions/bg_missions_chronicle";
        public const string MissionsHeroBannerFrameResource = "Textures/UI/Missions/frame_missions_hero_banner";
        public const string MissionsCardFrameResource = "Textures/UI/Missions/frame_missions_card";
        public const string MissionsVaultChestIconResource = "Textures/UI/Missions/icon_missions_vault_chest";
        public const string MissionsCompassCrestIconResource = "Textures/UI/Missions/icon_missions_compass_crest";

        private const string MissionsIconsFolder = "Textures/UI/Missions/Icons/";
        private const string MissionsClassCardsFolder = "Textures/UI/Professions/Cards/card_";

        private static string ResolveDailyMissionIconResource(DailyMissionInstance d)
        {
            if (d == null) return MissionsIconsFolder + "icon_daily_explore";
            switch (d.TemplateId)
            {
                case "daily_harvest": return MissionsIconsFolder + "icon_daily_harvest";
                case "daily_mine": return MissionsIconsFolder + "icon_daily_mine";
                case "daily_combat": return MissionsIconsFolder + "icon_daily_combat";
                case "daily_potion": return MissionsIconsFolder + "icon_daily_potion";
                case "daily_farm_care": return MissionsIconsFolder + "icon_daily_farm_care";
                case "daily_trade": return MissionsIconsFolder + "icon_daily_trade";
                case "daily_magic": return MissionsIconsFolder + "icon_daily_magic";
                case "daily_monsters": return MissionsIconsFolder + "icon_daily_monsters";
                case "daily_craft": return MissionsIconsFolder + "icon_daily_craft";
                case "daily_pvp": return MissionsIconsFolder + "icon_daily_pvp";
                case "daily_explore": return MissionsIconsFolder + "icon_daily_explore";
                case "daily_base": return MissionsIconsFolder + "icon_daily_base";
            }

            switch (d.TaskType)
            {
                case DailyTaskType.HarvestCrops: return MissionsIconsFolder + "icon_daily_harvest";
                case DailyTaskType.MineResources: return MissionsIconsFolder + "icon_daily_mine";
                case DailyTaskType.WinTacticalBattles: return MissionsIconsFolder + "icon_daily_combat";
                case DailyTaskType.DrinkOrUsePotions: return MissionsIconsFolder + "icon_daily_potion";
                case DailyTaskType.CareForFarmOrAnimals: return MissionsIconsFolder + "icon_daily_farm_care";
                case DailyTaskType.CompleteTrade: return MissionsIconsFolder + "icon_daily_trade";
                case DailyTaskType.CastMagicOrSkills: return MissionsIconsFolder + "icon_daily_magic";
                case DailyTaskType.DefeatMonsters: return MissionsIconsFolder + "icon_daily_monsters";
                case DailyTaskType.CraftItemOrPotion: return MissionsIconsFolder + "icon_daily_craft";
                case DailyTaskType.PlayPvPOrTraining: return MissionsIconsFolder + "icon_daily_pvp";
                case DailyTaskType.CollectBaseProduction: return MissionsIconsFolder + "icon_daily_base";
                default: return MissionsIconsFolder + "icon_daily_explore";
            }
        }

        private static string ResolveSideQuestIconResource(SideQuestDefinition q, out bool isClassPortrait)
        {
            isClassPortrait = false;
            if (q != null && !string.IsNullOrWhiteSpace(q.UnlocksArcanaClassId))
            {
                string classCardPath = MissionsClassCardsFolder + q.UnlocksArcanaClassId.Trim().ToLowerInvariant();
                if (LoadMissionsArt(classCardPath) != null)
                {
                    isClassPortrait = true;
                    return classCardPath;
                }
            }

            if (q == null) return MissionsIconsFolder + "icon_daily_explore";
            switch (q.ObjectiveType)
            {
                case SideQuestObjectiveType.WinCombats: return MissionsIconsFolder + "icon_daily_combat";
                case SideQuestObjectiveType.CastSkillsOrMagic: return MissionsIconsFolder + "icon_daily_magic";
                case SideQuestObjectiveType.HarvestCrops: return MissionsIconsFolder + "icon_daily_harvest";
                case SideQuestObjectiveType.MineResources: return MissionsIconsFolder + "icon_daily_mine";
                case SideQuestObjectiveType.UseOrDrinkPotions: return MissionsIconsFolder + "icon_daily_potion";
                case SideQuestObjectiveType.CraftItemsOrPotions: return MissionsIconsFolder + "icon_daily_craft";
                case SideQuestObjectiveType.CompleteTrades: return MissionsIconsFolder + "icon_daily_trade";
                case SideQuestObjectiveType.WinOrbitalBattles: return MissionsIconsFolder + "icon_daily_explore";
                case SideQuestObjectiveType.DefeatMonsters: return MissionsIconsFolder + "icon_daily_monsters";
                case SideQuestObjectiveType.UpgradeBase: return MissionsIconsFolder + "icon_daily_base";
                case SideQuestObjectiveType.CompletePvPMatches: return MissionsIconsFolder + "icon_daily_pvp";
                default: return MissionsIconsFolder + "icon_daily_explore";
            }
        }

        private static string ResolveMainStoryChapterIconResource(ChronicleChapterDefinition ch)
        {
            if (ch == null || string.IsNullOrEmpty(ch.ChapterId))
                return MissionsIconsFolder + "icon_daily_explore";
            string id = ch.ChapterId.ToLowerInvariant();
            if (id.Contains("khar_dun")) return MissionsIconsFolder + "icon_story_khardun";
            if (id.Contains("vael_mora")) return MissionsIconsFolder + "icon_story_vaelmora";
            if (id.Contains("ferrum")) return MissionsIconsFolder + "icon_daily_mine";
            if (id.Contains("no_zero") || id.Contains("miragem")) return MissionsIconsFolder + "icon_story_enigma";
            if (id.Contains("selva_vyr")) return MissionsIconsFolder + "icon_daily_monsters";
            if (id.Contains("coracao_anu") || id.Contains("eclipse")) return MissionsIconsFolder + "icon_story_dilemma";
            return MissionsIconsFolder + "icon_daily_explore";
        }

        private static VisualElement CreateMissionsThumb(string resourcePath, bool gold = false, bool ready = false, bool portrait = false, bool storyLarge = false, bool storySmall = false)
        {
            var frame = new VisualElement();
            if (storyLarge || storySmall)
            {
                frame.AddToClassList("pd-missions-story-thumb-frame");
                if (storySmall) frame.AddToClassList("pd-missions-story-thumb-sm");
            }
            else
            {
                frame.AddToClassList("pd-missions-row-thumb-frame");
                if (ready) frame.AddToClassList("pd-missions-row-thumb-ready");
                else if (gold) frame.AddToClassList("pd-missions-row-thumb-gold");
            }

            var img = new VisualElement { pickingMode = PickingMode.Ignore };
            img.AddToClassList(storyLarge || storySmall ? "pd-missions-story-thumb-img" : "pd-missions-row-thumb-img");
            if (portrait) img.AddToClassList("pd-missions-row-thumb-portrait");
            ApplyMissionsFrame(img, resourcePath);
            frame.Add(img);
            return frame;
        }

        private static StyleSheet _missionsStylesheet;
        private static readonly Dictionary<string, Texture2D> MissionsTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private int _missionsSubTabIndex;
        private string _selectedCrewSceneId = "";
        private string _missionsFallbackObjective = "";
        private string _missionsToastText = "";
        private bool _missionsToastIsError;
        private bool _suppressMissionsToastClearOnNextDetach;
        private Label _missionsToastLabel;

        /// <summary>Define objetivo de fallback vindo da cena atual (ex.: fase ou estação orbital).</summary>
        public void SetMissionsFallbackObjective(string objective)
        {
            _missionsFallbackObjective = objective ?? "";
        }

        private static void EnsureMissionsStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_missionsStylesheet == null)
                _missionsStylesheet = Resources.Load<StyleSheet>(MissionsStylesheetResource);
            if (_missionsStylesheet != null && !target.styleSheets.Contains(_missionsStylesheet))
                target.styleSheets.Add(_missionsStylesheet);
        }

        private static Texture2D LoadMissionsArt(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (MissionsTexCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) MissionsTexCache[resourcePath] = tex;
            return tex;
        }

        private static void ApplyMissionsFrame(VisualElement el, string resourcePath)
        {
            var tex = LoadMissionsArt(resourcePath);
            if (el != null && tex != null)
                el.style.backgroundImage = new StyleBackground(tex);
        }

        private void SetMissionsToast(string message, bool isError = false)
        {
            _missionsToastText = message ?? "";
            _missionsToastIsError = isError;
            if (_missionsToastLabel == null) return;
            if (string.IsNullOrWhiteSpace(_missionsToastText))
            {
                _missionsToastLabel.style.display = DisplayStyle.None;
                return;
            }
            _missionsToastLabel.text = _missionsToastText;
            _missionsToastLabel.RemoveFromClassList("pd-missions-toast-ok");
            _missionsToastLabel.RemoveFromClassList("pd-missions-toast-err");
            _missionsToastLabel.AddToClassList(isError ? "pd-missions-toast-err" : "pd-missions-toast-ok");
            _missionsToastLabel.style.display = DisplayStyle.Flex;
        }

        private void BuildMissionsView(VisualElement parent)
        {
            _suppressMissionsToastClearOnNextDetach = false;

            var s = ResolveSession();
            if (s != null && s.DailyMissions != null && s.Clock != null && s.Galaxy != null)
                DailyMissionSystem.EnsureBoardForDay(s.DailyMissions, s.Clock.Day, s.Galaxy.GalaxySeed);
            if (s != null)
                s.SynchronizeChronologicalStoryProgress();

            var root = new VisualElement { name = "missions_journal_root" };
            root.AddToClassList("pd-missions-root");
            root.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (_suppressMissionsToastClearOnNextDetach)
                {
                    _suppressMissionsToastClearOnNextDetach = false;
                    return;
                }
                _missionsToastText = "";
                _missionsToastIsError = false;
            });
            EnsureMissionsStylesheet(root);

            var backdrop = new VisualElement { name = "missions_journal_backdrop", pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("pd-missions-backdrop");
            ApplyMissionsFrame(backdrop, MissionsBackdropResource);
            root.Add(backdrop);

            var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.AddToClassList("pd-missions-scrim");
            root.Add(scrim);

            var shell = new VisualElement { name = "missions_journal_shell" };
            shell.AddToClassList("pd-missions-shell");
            root.Add(shell);

            // 1. BANNER MONUMENTAL DAS CRÔNICAS DE ANU (9-SLICE LIMPO + BÚSSOLA SEM ESTICAR)
            shell.Add(BuildMissionsHeroBanner(s));

            // 2. SUB-ABAS GAMIFICADAS (HISTÓRIA · DIÁRIAS · SECUNDÁRIAS)
            shell.Add(BuildMissionsSubTabs(s));

            // 3. TOAST COMPACTO CENTRALIZADO
            _missionsToastLabel = new Label(_missionsToastText) { name = "missions_journal_toast" };
            _missionsToastLabel.AddToClassList("pd-missions-toast");
            if (!string.IsNullOrWhiteSpace(_missionsToastText))
            {
                _missionsToastLabel.AddToClassList(_missionsToastIsError ? "pd-missions-toast-err" : "pd-missions-toast-ok");
                _missionsToastLabel.style.display = DisplayStyle.Flex;
            }
            shell.Add(_missionsToastLabel);

            if (_missionsSubTabIndex == MissionsHistoricalSubTabIndex)
            {
                var histHost = new VisualElement { name = "missions_historical_host" };
                histHost.AddToClassList("pd-missions-historical-host");
                histHost.style.flexDirection = FlexDirection.Column;
                histHost.style.flexGrow = 1;
                histHost.style.flexShrink = 1;
                histHost.style.minWidth = 0;
                histHost.style.minHeight = 0;
                BuildHistoricalInventoryView(histHost);
                shell.Add(histHost);
                parent.Add(root);
                return;
            }

            // 4. CORPO ROLÁVEL (com respiro lateral contra a barra de rolagem)
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "missions_journal_scroll" };
            scroll.AddToClassList("pd-missions-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            var content = scroll.contentContainer;
            content.style.flexDirection = FlexDirection.Column;
            content.style.paddingRight = 12;
            content.style.paddingBottom = 10;
            shell.Add(scroll);

            if (s == null)
            {
                BuildMissionsOfflinePreview(content);
            }
            else if (_missionsSubTabIndex == 0)
            {
                BuildMissionsMainStorySection(content, s);
            }
            else if (_missionsSubTabIndex == 1)
            {
                BuildMissionsDailiesSection(content, s);
            }
            else if (_missionsSubTabIndex == 2)
            {
                BuildMissionsSideQuestsSection(content, s);
            }
            else if (_missionsSubTabIndex == 3)
            {
                BuildMissionsCrewScenesSection(content, s);
            }
            else
            {
                BuildMissionsCosmosAndWorldsSection(content, s);
            }

            parent.Add(root);
        }

        private VisualElement BuildMissionsHeroBanner(GameSession s)
        {
            var banner = new VisualElement { name = "missions_hero_banner" };
            banner.AddToClassList("pd-missions-hero-banner");
            // Moldura 9-slice reta sem emblema central — evita achatar a estrela em Full HD / Ultrawide
            ApplyMissionsFrame(banner, MissionsCardFrameResource);

            var crestCrown = new VisualElement { name = "missions_hero_compass_crown", pickingMode = PickingMode.Ignore };
            crestCrown.AddToClassList("pd-missions-hero-crest-crown");
            ApplyMissionsFrame(crestCrown, MissionsCompassCrestIconResource);
            banner.Add(crestCrown);

            var left = new VisualElement();
            left.AddToClassList("pd-missions-hero-left");

            var crestOrb = new VisualElement();
            crestOrb.AddToClassList("pd-missions-crest-orb");
            var crestIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            crestIcon.AddToClassList("pd-missions-crest-icon");
            ApplyMissionsFrame(crestIcon, MissionsTabIconResource);
            crestOrb.Add(crestIcon);
            left.Add(crestOrb);

            var meta = new VisualElement();
            meta.AddToClassList("pd-missions-hero-meta");

            var eyebrowRow = new VisualElement();
            eyebrowRow.AddToClassList("pd-missions-eyebrow-row");
            var gem = new VisualElement();
            gem.AddToClassList("pd-missions-eyebrow-gem");
            eyebrowRow.Add(gem);
            var eyebrow = new Label("CRÔNICAS DE ANU · CÓDICE DA EXPEDIÇÃO");
            eyebrow.AddToClassList("pd-missions-eyebrow");
            eyebrowRow.Add(eyebrow);
            meta.Add(eyebrowRow);

            var title = new Label("DIÁRIO DE MISSÕES") { name = "missions_hero_title" };
            title.AddToClassList("pd-missions-hero-title");
            meta.Add(title);

            string liveObj = ResolveLiveWorldObjectiveSummary(s);
            var objLbl = new Label(liveObj) { name = "missions_hero_objective" };
            objLbl.AddToClassList("pd-missions-hero-objective");
            meta.Add(objLbl);

            left.Add(meta);
            banner.Add(left);

            // Direita: 7 Fragmentos da Espada do Destino + Pó de Estrela + Sequência Diária
            var right = new VisualElement();
            right.AddToClassList("pd-missions-hero-right");

            int fragments = s?.MainStory?.SwordFragmentsCollected ?? 0;
            int totalFragments = MainStoryChroniclesCatalog.TotalSwordFragments;
            var fragLbl = new Label($"ESPADA DO DESTINO · {fragments}/{totalFragments} FRAGMENTOS");
            fragLbl.AddToClassList("pd-missions-fragments-label");
            right.Add(fragLbl);

            var shardsRow = new VisualElement { name = "missions_sword_fragments_row" };
            shardsRow.AddToClassList("pd-missions-fragments-row");
            for (int i = 0; i < totalFragments; i++)
            {
                var shard = new VisualElement();
                shard.AddToClassList("pd-missions-shard");
                shard.AddToClassList(i < fragments ? "pd-missions-shard-on" : "pd-missions-shard-off");
                shardsRow.Add(shard);
            }
            right.Add(shardsRow);

            var countersRow = new VisualElement();
            countersRow.AddToClassList("pd-missions-counters-row");

            int dust = s != null ? s.CrystalDust : 0;
            countersRow.Add(CreateMissionsCounterPill($"✦ {dust:N0} Pó de Estrela", gold: false));

            int streak = s?.DailyMissions?.DailyStreakDays ?? 0;
            countersRow.Add(CreateMissionsCounterPill($"★ Sequência: {streak}d", gold: true));

            right.Add(countersRow);
            banner.Add(right);

            return banner;
        }

        private static VisualElement CreateMissionsCounterPill(string text, bool gold)
        {
            var pill = new VisualElement();
            pill.AddToClassList("pd-missions-counter-pill");
            if (gold) pill.AddToClassList("pd-missions-counter-pill-gold");
            var lbl = new Label(text);
            lbl.AddToClassList("pd-missions-counter-text");
            pill.Add(lbl);
            return pill;
        }

        private string ResolveLiveWorldObjectiveSummary(GameSession s)
        {
            if (s != null)
            {
                var main = HudQuestTrackerModel.BuildMain(s, _missionsFallbackObjective);
                if (!string.IsNullOrWhiteSpace(main.Objective))
                {
                    if (string.Equals(main.SourceId, "scene_live_objective", StringComparison.Ordinal))
                        return "◆ " + LocalizationCatalog.T("Objetivo Atual: ", "Current Objective: ") + main.Objective.Trim();
                    if (!string.IsNullOrWhiteSpace(main.Title))
                        return $"◆ {main.Title}: {main.Objective.Trim()}";
                    return "◆ " + main.Objective.Trim();
                }
            }

            if (!string.IsNullOrWhiteSpace(_missionsFallbackObjective))
                return "◆ Objetivo Atual: " + _missionsFallbackObjective.Trim();

            return "◆ Acompanhe a História Principal, Missões Diárias de Pó de Estrela e Provas de Classe.";
        }

        private VisualElement BuildMissionsSubTabs(GameSession s)
        {
            int readyDailies = 0;
            if (s?.DailyMissions?.TodayMissions != null)
            {
                for (int i = 0; i < s.DailyMissions.TodayMissions.Count; i++)
                {
                    var d = s.DailyMissions.TodayMissions[i];
                    if (d != null && d.IsReadyToClaim) readyDailies++;
                }
                if (s.DailyMissions.IsFullChestReady) readyDailies++;
            }

            int readySides = 0;
            if (s?.SideQuests?.AcceptedQuests != null)
            {
                for (int i = 0; i < s.SideQuests.AcceptedQuests.Count; i++)
                {
                    var a = s.SideQuests.AcceptedQuests[i];
                    if (a == null || a.Completed) continue;
                    var def = SideQuestCatalog.Get(a.QuestId);
                    if (def != null && a.Progress >= def.RequiredCount) readySides++;
                }
            }

            int readyMain = 0;
            if (s?.MainStory != null)
            {
                var (_, _, mainReady) = MainStoryChroniclesCatalog.GetChapterProgress(
                    s.MainStory, s.GetHighestBaseUpgradeLevel(), s.Story?.VisitedPlanetIds);
                if (mainReady) readyMain = 1;
            }

            int unwatchedScenes = 0;
            if (s?.MainStory != null)
            {
                var scenes = CrewDialogueAndBanterCatalog.Scenes;
                for (int i = 0; i < scenes.Count; i++)
                {
                    var sc = scenes[i];
                    if (CrewDialogueAndBanterCatalog.IsSceneUnlocked(sc, s.MainStory)
                        && !CrewDialogueAndBanterCatalog.HasWatchedScene(s.MainStory, sc.SceneId))
                        unwatchedScenes++;
                }
            }

            int cosmosReady = 0;
            if (s != null)
            {
                if (s.Story != null)
                {
                    var (_, _, pioneerReady) = StoryCampaignCatalog.GetObjectiveProgress(
                        s.Story, s.GetHighestBaseUpgradeLevel());
                    if (pioneerReady) cosmosReady++;
                }
                if (s.Journey != null && !string.IsNullOrEmpty(s.Journey.GetPendingInterleavedCosmicActId()))
                    cosmosReady++;
            }

            var bar = new VisualElement { name = "missions_subtabs_bar" };
            bar.AddToClassList("pd-missions-subtabs");

            AddMissionsSubTab(bar, 0, "✦ HISTÓRIA", readyMain, isLast: false);
            AddMissionsSubTab(bar, 1, "DIÁRIAS", readyDailies, isLast: false);
            AddMissionsSubTab(bar, 2, "◇ SECUNDÁRIAS", readySides, isLast: false);
            AddMissionsSubTab(bar, 3, "TRIPULAÇÃO", unwatchedScenes, isLast: false,
                badgeOverride: unwatchedScenes == 1 ? "1 NOVA" : $"{unwatchedScenes} NOVAS");
            AddMissionsSubTab(bar, 4, "★ COSMOS & MUNDOS", cosmosReady, isLast: false,
                badgeOverride: cosmosReady == 1 ? "1 ATIVO" : $"{cosmosReady} ATIVOS");

            var histInv = _inventory ?? s?.Inventory;
            int histTotalUnits = histInv != null ? histInv.TotalHistoricalItemQuantity : 0;
            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;
            AddMissionsSubTab(
                bar,
                MissionsHistoricalSubTabIndex,
                HistoricalInventoryLocalization.GetHistoricalCompartmentLabel(lang),
                histTotalUnits,
                isLast: true,
                badgeOverride: histTotalUnits.ToString(),
                iconResource: MissionsHistoricalTabIconResource,
                preLocalized: markPreLocalized,
                isHistorical: true,
                alwaysShowBadge: true);

            return bar;
        }

        private void AddMissionsSubTab(
            VisualElement bar,
            int idx,
            string label,
            int readyCount,
            bool isLast,
            string badgeOverride = null,
            string iconResource = null,
            bool preLocalized = false,
            bool isHistorical = false,
            bool alwaysShowBadge = false)
        {
            bool active = _missionsSubTabIndex == idx;
            var btn = new Button(() =>
            {
                _missionsSubTabIndex = idx;
                SetMissionsToast("");
                RefreshActiveTabContent();
            })
            {
                name = $"missions_subtab_{idx}",
                text = ""
            };
            if (isHistorical)
            {
                btn.tooltip = HistoricalInventoryLocalization.GetHistoricalCompartmentTooltip(UiLang);
            }
            if (preLocalized) btn.userData = PreLocalizedText.Marker;
            btn.AddToClassList("pd-missions-subtab-btn");
            if (active) btn.AddToClassList("pd-missions-subtab-btn-active");
            if (isHistorical)
            {
                btn.AddToClassList("pd-missions-subtab-btn-historical");
                if (active) btn.AddToClassList("pd-missions-subtab-btn-historical-active");
            }
            if (isLast) btn.style.marginRight = 0;

            if (!string.IsNullOrEmpty(iconResource))
            {
                var iconTex = LoadMissionsArt(iconResource);
                if (iconTex != null)
                {
                    var iconEl = new VisualElement
                    {
                        name = isHistorical ? "inv_comp_historical_icon" : $"missions_subtab_icon_{idx}",
                        pickingMode = PickingMode.Ignore
                    };
                    iconEl.AddToClassList("pd-missions-subtab-icon");
                    iconEl.style.backgroundImage = new StyleBackground(iconTex);
                    btn.Add(iconEl);
                }
            }

            var lbl = new Label(label) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("pd-missions-subtab-label");
            if (preLocalized) lbl.userData = PreLocalizedText.Marker;
            btn.Add(lbl);

            if (readyCount > 0 || alwaysShowBadge)
            {
                string badgeText = !string.IsNullOrEmpty(badgeOverride)
                    ? badgeOverride
                    : (readyCount == 1 ? "PRONTA!" : $"{readyCount} PRONTAS!");
                var badge = new Label(badgeText) { pickingMode = PickingMode.Ignore };
                if (isHistorical)
                {
                    badge.name = "inv_comp_historical_badge";
                    badge.AddToClassList("pd-missions-hist-badge");
                    if (active) badge.AddToClassList("pd-missions-hist-badge-active");
                }
                else
                {
                    badge.AddToClassList("pd-missions-ready-badge");
                }
                if (preLocalized) badge.userData = PreLocalizedText.Marker;
                btn.Add(badge);
            }

            bar.Add(btn);
        }

        private void BuildMissionsOfflinePreview(VisualElement content)
        {
            var card = CreateMissionsCard(gold: true);
            card.name = "missions_offline_card";
            card.Add(CreateMissionsTagRow("✦ CRÔNICAS DE ANU", "PRÉVIA DO CÓDICE", cyan: true));
            var title = new Label("Nenhuma campanha carregada no momento.");
            title.AddToClassList("pd-missions-card-title");
            card.Add(title);
            var sub = new Label("Inicie ou continue sua jornada para acompanhar capítulos, enigmas, dilemas morais, missões diárias de Pó de Estrela e provas de desbloqueio de classes.");
            sub.AddToClassList("pd-missions-card-subtitle");
            card.Add(sub);
            content.Add(card);
        }

        private void BuildMissionsMainStorySection(VisualElement content, GameSession s)
        {
            // Card vivo da expedição planetária atual (Fases I..X e Epílogo)
            BuildActivePlanetExpeditionCard(content, s);

            var ch = s.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(s.MainStory) : null;
            if (ch == null)
            {
                var doneCard = CreateMissionsCard(ready: true);
                doneCard.name = "missions_story_completed_card";
                doneCard.Add(CreateMissionsTagRow("★ EPÍLOGO CONCLUÍDO", "A ESPIRAL DA BORBOLETA", emerald: true));
                var doneTitle = new Label("CRÔNICAS DE ANU CONCLUÍDAS!");
                doneTitle.AddToClassList("pd-missions-card-title");
                doneCard.Add(doneTitle);
                var doneSub = new Label($"Todos os {s.MainStory?.SwordFragmentsCollected ?? MainStoryChroniclesCatalog.TotalSwordFragments}/{MainStoryChroniclesCatalog.TotalSwordFragments} Fragmentos da Espada do Destino foram reunidos. O universo está livre para sua exploração.");
                doneSub.AddToClassList("pd-missions-card-subtitle");
                doneCard.Add(doneSub);
                if (!string.IsNullOrWhiteSpace(s.MainStory?.EpilogueMonumentId))
                {
                    var monLbl = new Label($"Monumento do Porto Livre: {FormatMonumentLabel(s.MainStory.EpilogueMonumentId)}");
                    monLbl.AddToClassList("pd-missions-card-subtitle");
                    monLbl.style.color = new Color(1.00f, 0.88f, 0.56f, 1f);
                    doneCard.Add(monLbl);
                }
                content.Add(doneCard);
                BuildChapterTimelineStrip(content, s);
                BuildChroniclesLegacySummary(content, s);
                return;
            }

            var (curr, req, ready) = MainStoryChroniclesCatalog.GetChapterProgress(
                s.MainStory, s.GetHighestBaseUpgradeLevel(), s.Story?.VisitedPlanetIds);

            // Layout 2 colunas: Dossiê Principal do Capítulo à esquerda + Enigma & Dilema à direita
            var split = new VisualElement { name = "missions_story_split" };
            split.AddToClassList("pd-missions-split-row");

            var mainCol = new VisualElement();
            mainCol.AddToClassList("pd-missions-col-main");

            var mainCard = CreateMissionsCard(gold: !ready, ready: ready);
            mainCard.name = "missions_main_chapter_card";
            mainCard.Add(CreateMissionsTagRow(ch.ActLabel, ch.WorldName, emerald: ready));

            var mainHeaderRow = new VisualElement();
            mainHeaderRow.AddToClassList("pd-missions-story-header-row");
            mainHeaderRow.Add(CreateMissionsThumb(ResolveMainStoryChapterIconResource(ch), gold: true, storyLarge: true));
            var mainHeaderMeta = new VisualElement { style = { flexDirection = FlexDirection.Column, flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            var chTitle = new Label(ch.Title);
            chTitle.AddToClassList("pd-missions-card-title");
            mainHeaderMeta.Add(chTitle);
            if (!string.IsNullOrWhiteSpace(ch.BoardSequenceSummary))
            {
                var routeLbl = new Label("Rota: " + ch.BoardSequenceSummary);
                routeLbl.AddToClassList("pd-missions-card-subtitle");
                mainHeaderMeta.Add(routeLbl);
            }
            mainHeaderRow.Add(mainHeaderMeta);
            mainCard.Add(mainHeaderRow);

            if (!string.IsNullOrWhiteSpace(ch.OpeningDialogue))
            {
                var quoteBox = new VisualElement();
                quoteBox.AddToClassList("pd-missions-quote-box");
                string bearerShort = s.MainStory != null ? s.MainStory.GetBearerShortName() : "Kael";
                var qTxt = new Label($"\"{CrewDialogueAndBanterCatalog.FormatLineForBearer(ch.OpeningDialogue, bearerShort)}\"");
                qTxt.AddToClassList("pd-missions-quote-text");
                quoteBox.Add(qTxt);
                if (!string.IsNullOrWhiteSpace(ch.SpeakerName))
                {
                    var qSpk = new Label("— " + CrewDialogueAndBanterCatalog.FormatLineForBearer(ch.SpeakerName, bearerShort));
                    qSpk.AddToClassList("pd-missions-quote-speaker");
                    quoteBox.Add(qSpk);
                }
                mainCard.Add(quoteBox);
            }

            var objHeader = new VisualElement();
            objHeader.AddToClassList("pd-missions-card-header");
            var objLbl = new Label($"Objetivo: {ch.ObjectiveSummary}");
            objLbl.AddToClassList("pd-missions-card-subtitle");
            objLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            objLbl.style.color = ready ? new Color(0.56f, 1.00f, 0.80f, 1f) : new Color(0.95f, 0.97f, 1.00f, 1f);
            objLbl.style.flexShrink = 1;
            objHeader.Add(objLbl);

            var countTag = new Label($"{curr} / {req}");
            countTag.AddToClassList("pd-missions-tag-pill");
            if (ready) countTag.AddToClassList("pd-missions-tag-emerald");
            objHeader.Add(countTag);
            mainCard.Add(objHeader);

            float ratio = req > 0 ? Mathf.Clamp01(curr / (float)req) : 0f;
            mainCard.Add(CreateMissionsProgressBar(ratio, ready ? "pd-missions-progress-fill-emerald" : null));

            // Medalhões de Recompensa compactos
            var rewRow = new VisualElement();
            rewRow.AddToClassList("pd-missions-rewards-row");
            if (ch.RewardCrystalDust > 0) rewRow.Add(CreateMissionsRewardChip($"+{ch.RewardCrystalDust} Pó", "pd-missions-chip-dust"));
            if (ch.RewardGold > 0) rewRow.Add(CreateMissionsRewardChip($"+{ch.RewardGold:N0} SOB", "pd-missions-chip-gold"));
            if (ch.RewardXp > 0) rewRow.Add(CreateMissionsRewardChip($"+{ch.RewardXp} XP", "pd-missions-chip-xp"));
            if (ch.RewardJp > 0) rewRow.Add(CreateMissionsRewardChip($"+{ch.RewardJp} Classe", "pd-missions-chip-jp"));
            mainCard.Add(rewRow);

            // Códice da Borboleta (Ensinamento compacto do Capítulo)
            if (!string.IsNullOrWhiteSpace(ch.LifeLessonTitle) && !string.IsNullOrWhiteSpace(ch.LifeLessonTeaching))
            {
                var codexBox = new VisualElement();
                codexBox.AddToClassList("pd-missions-quote-box");
                codexBox.style.borderLeftColor = new Color(0.46f, 0.86f, 1.00f, 0.85f);
                var ct = new Label($"Códice da Borboleta · {ch.LifeLessonTitle}");
                ct.AddToClassList("pd-missions-quote-speaker");
                ct.style.color = new Color(0.62f, 0.92f, 1.00f, 1f);
                ct.style.marginTop = 0;
                codexBox.Add(ct);
                var cb = new Label(ch.LifeLessonTeaching);
                cb.AddToClassList("pd-missions-quote-text");
                cb.style.marginTop = 2;
                codexBox.Add(cb);
                mainCard.Add(codexBox);
            }

            // Troca Soberana de Portador (Capítulo II — Vael-Mora)
            if (ch.TriggersSovereignSacrifice && s.MainStory != null && !s.MainStory.SovereignSacrificeOccurred)
            {
                var bearerBox = new VisualElement();
                bearerBox.name = "missions_bearer_choice_box";
                bearerBox.AddToClassList("pd-missions-quote-box");
                bearerBox.style.borderLeftColor = new Color(1.00f, 0.80f, 0.36f, 0.90f);
                var bt = new Label("Sacrifício Soberano · Escolha o Portador Definitivo");
                bt.AddToClassList("pd-missions-quote-speaker");
                bt.style.marginTop = 0;
                bearerBox.Add(bt);
                var bd = new Label("Mantenha o protagonista atual ou assuma Angelica Solis como [Portador] definitivo (100% do progresso e equipamentos preservados).");
                bd.AddToClassList("pd-missions-quote-text");
                bearerBox.Add(bd);

                var bRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
                var keepBtn = CreateMissionsCtaButton($"Manter {s.MainStory.GetBearerShortName()}", "pd-missions-cta-cyan", () =>
                {
                    var r = s.ChooseChapter2BearerIdentity(false);
                    SetMissionsToast(r.Message, !r.Ok);
                    _suppressMissionsToastClearOnNextDetach = true;
                    RefreshActiveTabContent();
                });
                keepBtn.name = "missions_bearer_keep_btn";
                keepBtn.style.marginRight = 8;
                keepBtn.style.marginBottom = 4;
                var angBtn = CreateMissionsCtaButton("Assumir Angelica Solis", "pd-missions-cta-gold", () =>
                {
                    var r = s.ChooseChapter2BearerIdentity(true);
                    SetMissionsToast(r.Message, !r.Ok);
                    _suppressMissionsToastClearOnNextDetach = true;
                    RefreshActiveTabContent();
                });
                angBtn.name = "missions_bearer_angelica_btn";
                angBtn.style.marginBottom = 4;
                bRow.Add(keepBtn);
                bRow.Add(angBtn);
                bearerBox.Add(bRow);
                mainCard.Add(bearerBox);
            }

            var claimRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    justifyContent = Justify.FlexEnd,
                    alignItems = Align.Center,
                    marginTop = 8,
                    marginBottom = 2,
                    marginRight = 4,
                    overflow = Overflow.Visible
                }
            };

            if (s.MainStory != null
                && s.MainStory.SelectedChapterStance != ChapterConsequenceStance.None
                && !s.MainStory.ChapterBossDefeated)
            {
                var bossBtn = CreateMissionsCtaButton("INICIAR CONFRONTO DO CAPÍTULO", "pd-missions-cta-gold", () =>
                {
                    var r = s.StartCurrentMainStoryBossEncounter();
                    SetMissionsToast(r.Message, !r.Ok);
                    _suppressMissionsToastClearOnNextDetach = true;
                    RefreshActiveTabContent();
                });
                bossBtn.name = "missions_start_chapter_boss_btn";
                bossBtn.style.marginRight = 8;
                bossBtn.style.marginBottom = 4;
                claimRow.Add(bossBtn);
            }

            var claimNode = CreateCosmicNeonClaimButton(
                ready ? $"CONCLUIR {ch.ActLabel} E RESGATAR" : "OBJETIVO EM ANDAMENTO",
                ready ? "pd-missions-cta-emerald" : "pd-missions-cta-locked",
                () =>
                {
                    var r = s.ClaimCurrentMainStoryChapter();
                    SetMissionsToast(r.Message, !r.Ok);
                    _suppressMissionsToastClearOnNextDetach = true;
                    RefreshActiveTabContent();
                },
                glowActive: ready,
                neonPrimary: new Color(0.24f, 1.00f, 0.84f, 1f),
                neonSecondary: new Color(0.62f, 0.34f, 1.00f, 1f),
                neonAccent: new Color(0.32f, 0.90f, 1.00f, 1f),
                buttonName: "missions_claim_chapter_btn",
                enabled: ready);
            claimRow.Add(claimNode);
            mainCard.Add(claimRow);

            mainCol.Add(mainCard);
            split.Add(mainCol);

            // Coluna Direita: Enigma Integrado + Dilema de Peso Real com artes próprias
            var sideCol = new VisualElement();
            sideCol.AddToClassList("pd-missions-col-side");

            bool hasChapterPuzzle = !string.IsNullOrWhiteSpace(ch.PuzzleTitle);
            bool chapterPuzzleSolved = hasChapterPuzzle
                && s.MainStory != null
                && (s.MainStory.ChapterPuzzleSolved || s.HasSolvedWorldEnigmaForChapter(ch.ChapterIndex));

            if (hasChapterPuzzle)
            {
                bool solved = chapterPuzzleSolved;
                var puzCard = CreateMissionsCard(ready: solved);
                puzCard.name = "missions_enigma_card";
                puzCard.Add(CreateMissionsTagRow("ENIGMA INTEGRADO", solved ? "✓ DECIFRADO" : "PENDENTE", cyan: !solved, emerald: solved));

                var puzRow = new VisualElement();
                puzRow.AddToClassList("pd-missions-story-header-row");
                puzRow.style.marginBottom = solved ? 0 : 6;
                puzRow.Add(CreateMissionsThumb(MissionsIconsFolder + "icon_story_enigma", storySmall: true));
                var puzMeta = new VisualElement { style = { flexDirection = FlexDirection.Column, flexGrow = 1, flexShrink = 1, minWidth = 0 } };
                var pt = new Label(ch.PuzzleTitle);
                pt.AddToClassList("pd-missions-card-title");
                pt.style.fontSize = 15;
                puzMeta.Add(pt);
                if (!string.IsNullOrWhiteSpace(ch.PuzzleDescription))
                {
                    var pd = new Label(ch.PuzzleDescription);
                    pd.AddToClassList("pd-missions-card-subtitle");
                    puzMeta.Add(pd);
                }
                puzRow.Add(puzMeta);
                puzCard.Add(puzRow);

                if (!solved)
                {
                    bool requires3DPhase = UnityEngine.Application.isPlaying && ch.ChapterIndex >= 1 && ch.ChapterIndex <= 10;
                    if (requires3DPhase)
                    {
                        string reqText = ch.ChapterIndex == 1
                            ? "Requer conclusão na fase 3D · Cenário B (Caverna dos 4 Pilares)"
                            : $"Requer conclusão na fase 3D de {ch.WorldName}";
                        var reqLbl = new Label(reqText);
                        reqLbl.AddToClassList("pd-missions-card-subtitle");
                        reqLbl.style.color = new Color(245f / 255f, 206f / 255f, 120f / 255f, 1f);
                        reqLbl.style.marginTop = 2;
                        reqLbl.style.marginBottom = 4;
                        puzCard.Add(reqLbl);

                        var puzAct = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 4 } };
                        string hint = ch.ChapterIndex == 1
                            ? "Vá ao Cenário B (Caverna dos 4 Pilares) e ative: 1º NE (C) → 2º SE (◇) → 3º NW (^^) → 4º SW (C*)."
                            : $"Resolva o enigma '{ch.PuzzleTitle}' na fase 3D de {ch.WorldName} para liberar a Terceira Via.";
                        var puzBtn = CreateMissionsCtaButton("RESOLVER NA FASE 3D", "pd-missions-cta-amber-hint", () =>
                        {
                            SetMissionsToast(hint, isError: false);
                        });
                        puzBtn.name = "missions_solve_puzzle_btn";
                        puzAct.Add(puzBtn);
                        puzCard.Add(puzAct);
                    }
                    else
                    {
                        var puzAct = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 4 } };
                        var puzBtn = CreateMissionsCtaButton("DECIFRAR ENIGMA", "pd-missions-cta-cyan", () =>
                        {
                            var r = s.SolveCurrentMainStoryPuzzle();
                            SetMissionsToast(r.Message, !r.Ok);
                            _suppressMissionsToastClearOnNextDetach = true;
                            RefreshActiveTabContent();
                        });
                        puzBtn.name = "missions_solve_puzzle_btn";
                        puzAct.Add(puzBtn);
                        puzCard.Add(puzAct);
                    }
                }
                sideCol.Add(puzCard);
            }

            if (ch.AnchorSpec != null)
            {
                var dilCard = CreateMissionsCard(gold: true);
                dilCard.name = "missions_dilemma_card";
                string role = !string.IsNullOrWhiteSpace(ch.AnchorSpec.RoleTitle) ? ch.AnchorSpec.RoleTitle : "Personagem-Âncora";
                dilCard.Add(CreateMissionsTagRow("DILEMA DE PESO REAL", role));

                var dilRow = new VisualElement();
                dilRow.AddToClassList("pd-missions-story-header-row");
                dilRow.Add(CreateMissionsThumb(MissionsIconsFolder + "icon_story_dilemma", storySmall: true));
                var dilMeta = new VisualElement { style = { flexDirection = FlexDirection.Column, flexGrow = 1, flexShrink = 1, minWidth = 0 } };
                var dt = new Label(ch.AnchorSpec.AnchorNpcName);
                dt.AddToClassList("pd-missions-card-title");
                dt.style.fontSize = 15;
                dilMeta.Add(dt);
                var dd = new Label(ch.AnchorSpec.DilemmaSummary);
                dd.AddToClassList("pd-missions-card-subtitle");
                dilMeta.Add(dd);
                dilRow.Add(dilMeta);
                dilCard.Add(dilRow);

                AddMissionsStancePillar(
                    dilCard, s, ChapterConsequenceStance.ShortcutAtCost,
                    "Atalho Direto (1.0x Inimigos)",
                    !string.IsNullOrWhiteSpace(ch.AnchorSpec.ShortcutOptionLabel) ? ch.AnchorSpec.ShortcutOptionLabel : "Caminho rápido com sacrifício do personagem-âncora.",
                    "pd-missions-stance-shortcut");

                AddMissionsStancePillar(
                    dilCard, s, ChapterConsequenceStance.CompassionBrutalHorde,
                    "Provação da Compaixão (Horda Brutal)",
                    !string.IsNullOrWhiteSpace(ch.AnchorSpec.CompassionOptionLabel) ? ch.AnchorSpec.CompassionOptionLabel : "Enfrente uma horda brutal para salvar o personagem-âncora.",
                    "pd-missions-stance-compassion");

                AddMissionsStancePillar(
                    dilCard, s, ChapterConsequenceStance.AwakenedThirdWay,
                    "Terceira Via (Requer Enigma)",
                    !string.IsNullOrWhiteSpace(ch.AnchorSpec.ThirdWayOptionLabel) ? ch.AnchorSpec.ThirdWayOptionLabel : "Use o Enigma decifrado para vencer com maestria tática.",
                    "pd-missions-stance-thirdway",
                    locked: hasChapterPuzzle && !chapterPuzzleSolved);

                sideCol.Add(dilCard);
            }

            split.Add(sideCol);
            content.Add(split);

            // Linha do tempo de todos os capítulos da saga + Legado (Memorial, Vidas Salvas e Lições)
            BuildChapterTimelineStrip(content, s);
            BuildChroniclesLegacySummary(content, s);
        }

        private static string FormatMonumentLabel(string monumentId)
        {
            if (string.IsNullOrWhiteSpace(monumentId)) return "Não erguido";
            switch (monumentId.Trim().ToLowerInvariant())
            {
                case "mon_brasao_ponte": return "Brasão da Ponte";
                case "mon_circulo_dez": return "Círculo dos Dez Heróis";
                case "mon_flor_vyr": return "Flor Viva de Vyr";
                default: return monumentId;
            }
        }

        private static void BuildChroniclesLegacySummary(VisualElement content, GameSession s)
        {
            if (s?.MainStory == null) return;
            var ms = s.MainStory;
            int savedCount = ms.SavedAnchorNpcs != null ? ms.SavedAnchorNpcs.Count : 0;
            int fallenCount = ms.FallenAnchorMemorial != null ? ms.FallenAnchorMemorial.Count : 0;
            int lessonsCount = ms.UnlockedLifeLessons != null ? ms.UnlockedLifeLessons.Count : 0;
            if (savedCount == 0 && fallenCount == 0 && lessonsCount == 0 && string.IsNullOrWhiteSpace(ms.EpilogueMonumentId))
                return;

            var card = CreateMissionsCard();
            card.name = "missions_legacy_summary_card";
            card.style.marginTop = 8;
            card.Add(CreateMissionsTagRow(
                "LEGADO DA ESPIRAL",
                $"CÓDICE {lessonsCount}/11 · SALVOS {savedCount} · MEMORIAL {fallenCount}",
                cyan: true));

            if (!string.IsNullOrWhiteSpace(ms.EpilogueMonumentId))
            {
                var mon = new Label($"Monumento do Porto Livre: {FormatMonumentLabel(ms.EpilogueMonumentId)}");
                mon.AddToClassList("pd-missions-card-subtitle");
                mon.style.color = new Color(1.00f, 0.88f, 0.54f, 1f);
                card.Add(mon);
            }

            if (savedCount > 0)
            {
                var names = new List<string>(savedCount);
                for (int i = 0; i < savedCount; i++)
                    if (ms.SavedAnchorNpcs[i] != null) names.Add(ms.SavedAnchorNpcs[i].AnchorNpcName);
                var savedLbl = new Label("Vidas Salvas no Porto Livre: " + string.Join(", ", names));
                savedLbl.AddToClassList("pd-missions-card-subtitle");
                savedLbl.style.color = new Color(0.56f, 0.98f, 0.78f, 1f);
                card.Add(savedLbl);
            }

            if (fallenCount > 0)
            {
                var names = new List<string>(fallenCount);
                for (int i = 0; i < fallenCount; i++)
                    if (ms.FallenAnchorMemorial[i] != null) names.Add(ms.FallenAnchorMemorial[i].AnchorNpcName);
                var memLbl = new Label("Memorial de Pedra de ANU: " + string.Join(", ", names));
                memLbl.AddToClassList("pd-missions-card-subtitle");
                memLbl.style.color = new Color(0.98f, 0.66f, 0.58f, 1f);
                card.Add(memLbl);
            }

            if (lessonsCount > 0)
            {
                var titles = new List<string>(lessonsCount);
                for (int i = 0; i < lessonsCount; i++)
                {
                    var l = ms.UnlockedLifeLessons[i];
                    if (l != null)
                        titles.Add(l.AwakenedViaThirdWay ? $"{l.LessonTitle} [DESPERTO]" : l.LessonTitle);
                }
                var lesLbl = new Label("Códice da Borboleta: " + string.Join(" · ", titles));
                lesLbl.AddToClassList("pd-missions-card-subtitle");
                lesLbl.style.color = new Color(0.66f, 0.88f, 1.00f, 1f);
                card.Add(lesLbl);
            }

            content.Add(card);
        }

        private void BuildActivePlanetExpeditionCard(VisualElement content, GameSession s)
        {
            if (s == null) return;

            bool phase1Done = (s.Journey != null && s.Journey.Chapter01Completed)
                || (s.Chapter01Trilogy != null && s.Chapter01Trilogy.Phase1Completed);
            if (!phase1Done && s.Chapter01Trilogy != null && !string.IsNullOrWhiteSpace(s.Chapter01Trilogy.ActiveObjectiveText))
            {
                AddSimpleExpeditionCard(content, "missions_khardun_expedition_card",
                    MissionsIconsFolder + "icon_story_khardun",
                    "EXPEDIÇÃO · KHAR-DÛN", "CAPÍTULO I ATIVO",
                    s.Chapter01Trilogy.ActiveObjectiveText, null);
                return;
            }

            bool ch2Done = s.Journey != null && s.Journey.Chapter02Completed;
            if (!ch2Done && !string.IsNullOrWhiteSpace(s.VaelMoraProgressSerialized))
            {
                var vm = VaelMoraProgress.FromSaveString(s.VaelMoraProgressSerialized);
                if (vm != null && !vm.Chapter02Completed && !vm.VaelDefeated)
                {
                    var card = CreateMissionsCard(gold: true);
                    card.name = "missions_vaelmora_expedition_card";
                    card.style.paddingTop = 9;
                    card.style.paddingBottom = 9;

                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                    row.Add(CreateMissionsThumb(MissionsIconsFolder + "icon_story_vaelmora", storyLarge: true));
                    var meta = new VisualElement { style = { flexDirection = FlexDirection.Column, flexGrow = 1, flexShrink = 1, minWidth = 0 } };
                    meta.Add(CreateMissionsTagRow("EXPEDIÇÃO · VAEL-MORA", $"CHAVES {vm.KeysOwned}/3", cyan: vm.KeysOwned < 3, emerald: vm.KeysOwned >= 3));

                    var t = new Label(vm.GetChronologicalStepTitlePt());
                    t.AddToClassList("pd-missions-card-title");
                    t.style.fontSize = 14.5f;
                    meta.Add(t);

                    var sub = new Label(vm.GetChronologicalObjectiveSummaryPt());
                    sub.AddToClassList("pd-missions-card-subtitle");
                    meta.Add(sub);

                    var keysRow = new VisualElement();
                    keysRow.AddToClassList("pd-missions-keys-row");
                    AddKeyPill(keysRow, "Gigante Árvore", vm.HasKey(VaelMoraGuardian.GiganteArvore));
                    AddKeyPill(keysRow, "Serpente Tricéfala", vm.HasKey(VaelMoraGuardian.SerpenteTresCabecas));
                    AddKeyPill(keysRow, "Slime Cósmico", vm.HasKey(VaelMoraGuardian.SlimeCosmico));
                    meta.Add(keysRow);

                    row.Add(meta);
                    card.Add(row);
                    content.Add(card);
                    return;
                }
            }

            if ((s.Journey == null || !s.Journey.Chapter03Completed) && !string.IsNullOrWhiteSpace(s.FerrumIXProgressSerialized))
            {
                var p = FerrumIXProgress.FromSaveString(s.FerrumIXProgressSerialized);
                if (p != null && !p.Chapter03Completed)
                {
                    AddSimpleExpeditionCard(content, "missions_ferrum_expedition_card",
                        MissionsIconsFolder + "icon_daily_mine",
                        LocalizationCatalog.T("EXPEDIÇÃO · FERRUM-IX", "EXPEDITION · FERRUM-IX"),
                        p.PressureGridSolved ? LocalizationCatalog.T("PRESSÃO OK", "PRESSURE OK") : LocalizationCatalog.T("CAPÍTULO III", "CHAPTER III"),
                        LocalizationCatalog.T("Refinaria Cinética de Ferrum-IX", "Ferrum-IX Kinetic Refinery"),
                        LocalizationCatalog.T(p.GetChronologicalObjectiveSummaryPt(), p.GetChronologicalObjectiveSummaryEn()));
                    return;
                }
            }
            if ((s.Journey == null || !s.Journey.Chapter04Completed) && !string.IsNullOrWhiteSpace(s.NoZeroProgressSerialized))
            {
                var p = NoZeroProgress.FromSaveString(s.NoZeroProgressSerialized);
                if (p != null && !p.Chapter04Completed)
                {
                    AddSimpleExpeditionCard(content, "missions_nozero_expedition_card",
                        MissionsIconsFolder + "icon_story_enigma",
                        LocalizationCatalog.T("EXPEDIÇÃO · NÓ-ZERO", "EXPEDITION · NODE-ZERO"),
                        p.SymphonySolved ? LocalizationCatalog.T("SINFONIA OK", "SYMPHONY OK") : LocalizationCatalog.T("CAPÍTULO IV", "CHAPTER IV"),
                        LocalizationCatalog.T("Servidores do Loop de Nó-Zero", "Node-Zero Loop Servers"),
                        LocalizationCatalog.T(p.GetChronologicalObjectiveSummaryPt(), p.GetChronologicalObjectiveSummaryEn()));
                    return;
                }
            }
            if ((s.Journey == null || !s.Journey.Chapter05Completed) && !string.IsNullOrWhiteSpace(s.MiragemProgressSerialized))
            {
                var p = MiragemProgress.FromSaveString(s.MiragemProgressSerialized);
                if (p != null && !p.Chapter05Completed)
                {
                    AddSimpleExpeditionCard(content, "missions_miragem_expedition_card",
                        MissionsIconsFolder + "icon_story_enigma",
                        LocalizationCatalog.T("EXPEDIÇÃO · MIRAGEM DE VIDRO", "EXPEDITION · GLASS MIRAGE"),
                        p.ChessPuzzleSolved ? LocalizationCatalog.T("XADREZ OK", "CHESS OK") : LocalizationCatalog.T("CAPÍTULO V", "CHAPTER V"),
                        LocalizationCatalog.T("Mosteiro Espelhado de Miragem de Vidro", "Glass Mirage Mirror Monastery"),
                        LocalizationCatalog.T(p.GetChronologicalObjectiveSummaryPt(), p.GetChronologicalObjectiveSummaryEn()));
                    return;
                }
            }
            if ((s.Journey == null || !s.Journey.Chapter06Completed) && !string.IsNullOrWhiteSpace(s.SelvaVyrProgressSerialized))
            {
                var p = SelvaVyrProgress.FromSaveString(s.SelvaVyrProgressSerialized);
                if (p != null && !p.Chapter06Completed)
                {
                    AddSimpleExpeditionCard(content, "missions_selva_vyr_expedition_card",
                        MissionsIconsFolder + "icon_daily_monsters",
                        LocalizationCatalog.T("EXPEDIÇÃO · SELVA DE VYR", "EXPEDITION · VYR JUNGLE"),
                        p.CanopyBreathSolved ? LocalizationCatalog.T("COPA OK", "CANOPY OK") : LocalizationCatalog.T("CAPÍTULO VI", "CHAPTER VI"),
                        LocalizationCatalog.T("Copa-Mãe Venenosa de Vyr", "Venomous Mother-Canopy of Vyr"),
                        LocalizationCatalog.T(p.GetChronologicalObjectiveSummaryPt(), p.GetChronologicalObjectiveSummaryEn()));
                    return;
                }
            }
            if ((s.Journey == null || !s.Journey.Chapter07Completed) && !string.IsNullOrWhiteSpace(s.FendaDestrocosProgressSerialized))
            {
                var p = FendaDestrocosProgress.FromSaveString(s.FendaDestrocosProgressSerialized);
                if (p != null && !p.Chapter07Completed)
                {
                    AddSimpleExpeditionCard(content, "missions_fenda_expedition_card",
                        MissionsIconsFolder + "icon_daily_explore",
                        LocalizationCatalog.T("EXPEDIÇÃO · FENDA DOS DESTROÇOS", "EXPEDITION · DEBRIS RIFT"),
                        p.RealityAnchorsSolved ? LocalizationCatalog.T("ÂNCORAS OK", "ANCHORS OK") : LocalizationCatalog.T("CAPÍTULO VII", "CHAPTER VII"),
                        LocalizationCatalog.T("Cemitério Orbital · Kieran Ashvale", "Orbital Graveyard · Kieran Ashvale"),
                        LocalizationCatalog.T(p.GetChronologicalObjectiveSummaryPt(), p.GetChronologicalObjectiveSummaryEn()));
                    return;
                }
            }
            if ((s.Journey == null || !s.Journey.Chapter08Completed) && !string.IsNullOrWhiteSpace(s.EclipsePerpetuoProgressSerialized))
            {
                var p = EclipsePerpetuoProgress.FromSaveString(s.EclipsePerpetuoProgressSerialized);
                if (p != null && !p.Chapter08Completed)
                {
                    AddSimpleExpeditionCard(content, "missions_eclipse_expedition_card",
                        MissionsIconsFolder + "icon_story_dilemma",
                        LocalizationCatalog.T("EXPEDIÇÃO · SANTUÁRIO DO ECLIPSE", "EXPEDITION · ECLIPSE SANCTUARY"),
                        p.BalanceEnigmaSolved ? LocalizationCatalog.T("PENUMBRA OK", "PENUMBRA OK") : LocalizationCatalog.T("CAPÍTULO VIII", "CHAPTER VIII"),
                        LocalizationCatalog.T("Polaridade 7A+7B · Selene & Noxian", "Polarity 7A+7B · Selene & Noxian"),
                        LocalizationCatalog.T(p.GetChronologicalObjectiveSummaryPt(), p.GetChronologicalObjectiveSummaryEn()));
                    return;
                }
            }
            if ((s.Journey == null || !s.Journey.Chapter09Completed) && !string.IsNullOrWhiteSpace(s.MarDeNevoaProgressSerialized))
            {
                var p = MarDeNevoaProgress.FromSaveString(s.MarDeNevoaProgressSerialized);
                if (p != null && !p.Chapter09Completed)
                {
                    AddSimpleExpeditionCard(content, "missions_mar_nevoa_expedition_card",
                        MissionsIconsFolder + "icon_daily_explore",
                        LocalizationCatalog.T("EXPEDIÇÃO · MAR DE NÉVOA ÔMEGA", "EXPEDITION · OMEGA MIST SEA"),
                        p.GravitySextantSolved ? LocalizationCatalog.T("SEXTANTE OK", "SEXTANT OK") : LocalizationCatalog.T("CAPÍTULO IX", "CHAPTER IX"),
                        LocalizationCatalog.T("Tempestade Iônica · Darian Locke", "Ionic Storm · Darian Locke"),
                        LocalizationCatalog.T(p.GetChronologicalObjectiveSummaryPt(), p.GetChronologicalObjectiveSummaryEn()));
                    return;
                }
            }
            if ((s.Journey == null || !s.Journey.EpilogueCompleted) && !string.IsNullOrWhiteSpace(s.CoracaoAnuProgressSerialized))
            {
                var p = CoracaoAnuProgress.FromSaveString(s.CoracaoAnuProgressSerialized);
                if (p != null && !p.EpilogueCompleted)
                {
                    AddSimpleExpeditionCard(content, "missions_coracao_anu_expedition_card",
                        MissionsIconsFolder + "icon_story_dilemma",
                        p.Chapter10Completed
                            ? LocalizationCatalog.T("EPÍLOGO · PORTO LIVRE", "EPILOGUE · FREE PORT")
                            : LocalizationCatalog.T("EXPEDIÇÃO · CORAÇÃO DE ANU", "EXPEDITION · HEART OF ANU"),
                        p.ThreeVisionsSolved
                            ? LocalizationCatalog.T("TRÊS VISÕES OK", "THREE VISIONS OK")
                            : (p.Chapter10Completed
                                ? LocalizationCatalog.T("PORTO LIVRE", "FREE PORT")
                                : LocalizationCatalog.T("CAPÍTULO X", "CHAPTER X")),
                        p.Chapter10Completed
                            ? LocalizationCatalog.T("Celebração no Porto Livre de ANU", "Celebration at the Free Port of ANU")
                            : LocalizationCatalog.T("Trono da Convergência · Arquiteto Malakor", "Throne of Convergence · Architect Malakor"),
                        LocalizationCatalog.T(p.GetChronologicalObjectiveSummaryPt(), p.GetChronologicalObjectiveSummaryEn()));
                    return;
                }
            }
        }

        private static void AddSimpleExpeditionCard(
            VisualElement content,
            string cardName,
            string iconPath,
            string tagLeft,
            string tagRight,
            string titleText,
            string subtitleText)
        {
            var card = CreateMissionsCard(gold: true);
            card.name = cardName;
            card.style.paddingTop = 9;
            card.style.paddingBottom = 9;

            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            row.Add(CreateMissionsThumb(iconPath, storySmall: true));
            var meta = new VisualElement { style = { flexDirection = FlexDirection.Column, flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            meta.Add(CreateMissionsTagRow(tagLeft, tagRight, cyan: true));
            var t = new Label(titleText ?? "");
            t.AddToClassList("pd-missions-card-title");
            t.style.fontSize = 14.5f;
            meta.Add(t);
            if (!string.IsNullOrWhiteSpace(subtitleText))
            {
                var sub = new Label(subtitleText);
                sub.AddToClassList("pd-missions-card-subtitle");
                meta.Add(sub);
            }
            row.Add(meta);
            card.Add(row);
            content.Add(card);
        }

        private static void AddKeyPill(VisualElement row, string label, bool owned)
        {
            var pill = new Label(owned ? $"✓ {label}" : $"◇ {label}");
            pill.AddToClassList("pd-missions-key-pill");
            pill.AddToClassList(owned ? "pd-missions-key-owned" : "pd-missions-key-missing");
            row.Add(pill);
        }

        private void AddMissionsStancePillar(
            VisualElement parent,
            GameSession s,
            ChapterConsequenceStance stance,
            string title,
            string desc,
            string toneClass,
            bool locked = false)
        {
            bool selected = s.MainStory != null && s.MainStory.SelectedChapterStance == stance;
            var btn = new Button(() =>
            {
                var r = s.SelectMainStoryStance(stance);
                SetMissionsToast(r.Message, !r.Ok);
                _suppressMissionsToastClearOnNextDetach = true;
                RefreshActiveTabContent();
            })
            { text = "" };
            btn.AddToClassList("pd-missions-stance-btn");
            btn.AddToClassList(toneClass);
            if (locked) btn.AddToClassList("pd-missions-stance-locked");
            if (selected) btn.AddToClassList("pd-missions-stance-selected");

            var tLbl = new Label(selected ? $"✓ {title} (ATIVA)" : title) { pickingMode = PickingMode.Ignore };
            tLbl.AddToClassList("pd-missions-stance-title");
            btn.Add(tLbl);

            var dLbl = new Label(desc) { pickingMode = PickingMode.Ignore };
            dLbl.AddToClassList("pd-missions-stance-desc");
            btn.Add(dLbl);

            parent.Add(btn);
        }

        private static void BuildChapterTimelineStrip(VisualElement content, GameSession s)
        {
            var chapters = MainStoryChroniclesCatalog.Chapters;
            if (chapters == null || chapters.Count == 0) return;
            var currentCh = s?.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(s.MainStory) : null;
            int curIdx = currentCh != null ? currentCh.ChapterIndex : (s?.MainStory != null ? s.MainStory.CurrentChapterIndex : 0);
            bool allDone = s?.MainStory != null && (s.MainStory.ChroniclesCompleted || currentCh == null);

            var strip = new VisualElement { name = "missions_chapter_timeline" };
            strip.AddToClassList("pd-missions-timeline-bar");

            for (int i = 0; i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c == null) continue;
                bool doneById = s?.MainStory?.CompletedChapterIds != null && s.MainStory.CompletedChapterIds.Contains(c.ChapterId);
                bool done = allDone || doneById || i < curIdx;
                bool active = !allDone && !done && i == curIdx;
                string prefix = done ? "✓ " : (active ? "✦ " : "");
                var node = new Label($"{prefix}{c.ActLabel}");
                node.AddToClassList("pd-missions-timeline-node");
                node.AddToClassList(done ? "pd-missions-node-done" : (active ? "pd-missions-node-active" : "pd-missions-node-future"));
                node.tooltip = $"{c.ActLabel}: {c.Title} ({c.WorldName})";
                strip.Add(node);
            }
            content.Add(strip);
        }

        private void BuildMissionsDailiesSection(VisualElement content, GameSession s)
        {
            var board = s.DailyMissions;
            if (board == null || board.TodayMissions == null) return;

            // Baú Cósmico Diário com moldura 9-slice limpa e baú 92px (zero distorção!)
            var lang = UiLang;
            bool markPreLocalized = lang != GameLanguage.BR;
            int total = Math.Max(1, board.TodayMissions.Count);
            int claimed = board.ClaimedCountToday;
            int streakPct = Mathf.RoundToInt((board.StreakCrystalDustMultiplier - 1f) * 100f);

            // GameSession.ClaimDailyCompletionChest() increments DailyStreakDays before applying StreakCrystalDustMultiplier.
            int previewStreakDays = board.FullCompletionChestClaimed
                ? Math.Max(0, board.DailyStreakDays)
                : Math.Max(0, board.DailyStreakDays + 1);
            float previewStreakMult = 1.0f + Math.Min(0.50f, previewStreakDays * 0.10f);
            var leader = s.PlayerSquad != null && s.PlayerSquad.Count > 0 ? s.PlayerSquad[0] : null;
            float potionDustMult = leader != null ? leader.PotionCrystalDustMultiplier : 1.0f;
            float chestDustMult = previewStreakMult * potionDustMult;
            int previewChestDust = (int)Math.Round(DailyMissionSystem.DailyChestBaseCrystalDust * chestDustMult);
            int chestGold = DailyMissionSystem.DailyChestBaseGold;
            string bonusItemId = DailyMissionSystem.DailyChestBonusItemId;
            string bonusItemName = AureaNexoLocalizationCatalog.GetApothecaryItemName(bonusItemId, lang);
            if (string.IsNullOrEmpty(bonusItemName) || string.Equals(bonusItemName, bonusItemId, StringComparison.Ordinal))
            {
                var bonusDef = ItemCatalog.Get(bonusItemId);
                string fallbackPt = bonusDef != null ? bonusDef.Name : "Elixir Supremo";
                bonusItemName = LocalizationCatalog.T(fallbackPt, "Supreme Elixir", lang);
            }

            var vault = new VisualElement { name = "missions_daily_vault_card" };
            vault.AddToClassList("pd-missions-vault-card");
            ApplyMissionsFrame(vault, MissionsCardFrameResource);

            var vaultLeft = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexGrow = 1, flexShrink = 1, minWidth = 0, marginRight = 16 } };
            var chestIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            chestIcon.AddToClassList("pd-missions-vault-icon");
            ApplyMissionsFrame(chestIcon, MissionsVaultChestIconResource);
            vaultLeft.Add(chestIcon);

            var vaultMeta = new VisualElement { style = { flexDirection = FlexDirection.Column, flexGrow = 1, flexShrink = 1, minWidth = 0 } };
            var vaultTitleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 2 } };
            var vaultTitle = new Label($"{LocalizationCatalog.T("BAÚ CÓSMICO DIÁRIO", "DAILY COSMIC CHEST", lang)} ({claimed}/{total})");
            if (markPreLocalized) vaultTitle.userData = PreLocalizedText.Marker;
            vaultTitle.AddToClassList("pd-missions-card-title");
            vaultTitle.style.fontSize = 16.5f;
            vaultTitle.style.marginBottom = 0;
            vaultTitle.style.marginRight = 10;
            vaultTitleRow.Add(vaultTitle);
            var streakPill = new Label(string.Format(
                LocalizationCatalog.T("Sequência {0}d · +{1}% Pó", "Streak {0}d · +{1}% Dust", lang),
                board.DailyStreakDays,
                streakPct));
            if (markPreLocalized) streakPill.userData = PreLocalizedText.Marker;
            streakPill.AddToClassList("pd-missions-tag-pill");
            streakPill.AddToClassList("pd-missions-tag-gold");
            vaultTitleRow.Add(streakPill);
            vaultMeta.Add(vaultTitleRow);

            string chestBonusSuffix = chestDustMult > 1.001f
                ? string.Format(
                    LocalizationCatalog.T(" (+{0}% bônus)", " (+{0}% bonus)", lang),
                    Mathf.RoundToInt((chestDustMult - 1f) * 100f))
                : string.Empty;
            var vaultSub = new Label(string.Format(
                LocalizationCatalog.T(
                    "Conclua as {0} tarefas diárias para ganhar +{1} Pó de Estrela{2}, +{3} SOB e 1x {4}.",
                    "Complete all {0} daily tasks to earn +{1} Star Dust{2}, +{3} SOB, and 1x {4}.",
                    lang),
                total,
                previewChestDust,
                chestBonusSuffix,
                chestGold.ToString("N0"),
                bonusItemName));
            if (markPreLocalized) vaultSub.userData = PreLocalizedText.Marker;
            vaultSub.AddToClassList("pd-missions-vault-sub");
            vaultMeta.Add(vaultSub);

            var pipsRow = new VisualElement();
            pipsRow.AddToClassList("pd-missions-pips-row");
            for (int p = 0; p < total; p++)
            {
                var pip = new VisualElement();
                pip.AddToClassList("pd-missions-pip");
                pip.AddToClassList(p < claimed ? "pd-missions-pip-filled" : "pd-missions-pip-empty");
                if (p == total - 1) pip.style.marginRight = 0;
                pipsRow.Add(pip);
            }
            vaultMeta.Add(pipsRow);
            vaultLeft.Add(vaultMeta);
            vault.Add(vaultLeft);

            if (board.IsFullChestReady)
            {
                string openChestLabel = string.Format(
                    LocalizationCatalog.T("ABRIR BAÚ {0}/{0}", "OPEN CHEST {0}/{0}", lang),
                    total);
                var openNode = CreateCosmicNeonClaimButton(
                    openChestLabel,
                    "pd-missions-cta-gold",
                    () =>
                    {
                        var r = s.ClaimDailyCompletionChest();
                        SetMissionsToast(r.Message, !r.Ok);
                        _suppressMissionsToastClearOnNextDetach = true;
                        RefreshActiveTabContent();
                    },
                    glowActive: true,
                    neonPrimary: new Color(1.00f, 0.84f, 0.28f, 1f),
                    neonSecondary: new Color(0.28f, 0.90f, 1.00f, 1f),
                    neonAccent: new Color(1.00f, 0.96f, 0.72f, 1f),
                    buttonName: "missions_open_daily_chest_btn",
                    enabled: true);
                if (markPreLocalized)
                {
                    var openBtn = openNode is Button b ? b : openNode.Q<Button>("missions_open_daily_chest_btn");
                    if (openBtn != null) openBtn.userData = PreLocalizedText.Marker;
                }
                vault.Add(openNode);
            }
            else if (board.FullCompletionChestClaimed)
            {
                var donePill = new Label(LocalizationCatalog.T("✓ BAÚ RESGATADO", "✓ CHEST CLAIMED", lang));
                if (markPreLocalized) donePill.userData = PreLocalizedText.Marker;
                donePill.AddToClassList("pd-missions-tag-pill");
                donePill.AddToClassList("pd-missions-tag-emerald");
                vault.Add(donePill);
            }
            else
            {
                var remPill = new Label(string.Format(
                    LocalizationCatalog.T("FALTAM {0}", "{0} LEFT", lang),
                    Math.Max(0, total - claimed)));
                if (markPreLocalized) remPill.userData = PreLocalizedText.Marker;
                remPill.AddToClassList("pd-missions-tag-pill");
                vault.Add(remPill);
            }
            content.Add(vault);

            var secLbl = new Label(LocalizationCatalog.T("TAREFAS DE HOJE", "TODAY'S TASKS", lang));
            if (markPreLocalized) secLbl.userData = PreLocalizedText.Marker;
            secLbl.AddToClassList("pd-missions-section-label");
            content.Add(secLbl);

            // Lista horizontal compacta com miniatura ilustrada em cada missão (zero card gigante / zero buraco!)
            var list = new VisualElement { name = "missions_dailies_grid" };
            list.AddToClassList("pd-missions-list");

            for (int i = 0; i < board.TodayMissions.Count; i++)
            {
                var d = board.TodayMissions[i];
                if (d == null) continue;
                bool ready = d.IsReadyToClaim;

                var row = new VisualElement();
                row.AddToClassList("pd-missions-list-row");
                if (ready) row.AddToClassList("pd-missions-list-row-ready");
                else if (d.Claimed) row.AddToClassList("pd-missions-list-row-done");
                ApplyMissionsFrame(row, MissionsCardFrameResource);

                // Arte ilustrativa da tarefa (64x64)
                row.Add(CreateMissionsThumb(ResolveDailyMissionIconResource(d), gold: !d.Claimed && !ready, ready: ready));

                // Corpo central: Título + objetivo conciso + barra inline com X / Y
                var body = new VisualElement();
                body.AddToClassList("pd-missions-row-body");

                var titleLine = new VisualElement();
                titleLine.AddToClassList("pd-missions-row-title-line");
                var title = new Label(d.Title);
                title.AddToClassList("pd-missions-row-title");
                titleLine.Add(title);
                if (ready)
                {
                    var tag = new Label("PRONTA!");
                    tag.AddToClassList("pd-missions-tag-pill");
                    tag.AddToClassList("pd-missions-tag-emerald");
                    titleLine.Add(tag);
                }
                body.Add(titleLine);

                var desc = new Label(d.Description);
                desc.AddToClassList("pd-missions-row-desc");
                body.Add(desc);

                var progLine = new VisualElement();
                progLine.AddToClassList("pd-missions-row-progress-line");
                float ratio = d.TargetCount > 0 ? Mathf.Clamp01(d.CurrentCount / (float)d.TargetCount) : 1f;
                var rail = CreateMissionsProgressBar(ratio, ready || d.Claimed ? "pd-missions-progress-fill-emerald" : "pd-missions-progress-fill-cyan");
                rail.AddToClassList("pd-missions-progress-rail-inline");
                progLine.Add(rail);
                var countLbl = new Label($"{Math.Min(d.CurrentCount, d.TargetCount)} / {d.TargetCount}");
                countLbl.AddToClassList("pd-missions-row-progress-count");
                if (ready || d.Claimed) countLbl.AddToClassList("pd-missions-row-progress-count-done");
                progLine.Add(countLbl);
                body.Add(progLine);
                row.Add(body);

                // Direita: Recompensas compactas + Botão/Status
                var right = new VisualElement();
                right.AddToClassList("pd-missions-row-right");

                var rewRow = new VisualElement();
                rewRow.AddToClassList("pd-missions-row-rewards");
                int dust = Mathf.Max(1, Mathf.RoundToInt(d.RewardCrystalDust * board.StreakCrystalDustMultiplier));
                var cDust = CreateMissionsRewardChip($"+{dust} Pó", "pd-missions-chip-dust");
                cDust.AddToClassList("pd-missions-reward-chip-inline");
                rewRow.Add(cDust);
                if (d.RewardGold > 0)
                {
                    var cGold = CreateMissionsRewardChip($"+{d.RewardGold:N0} SOB", "pd-missions-chip-gold");
                    cGold.AddToClassList("pd-missions-reward-chip-inline");
                    rewRow.Add(cGold);
                }
                if (d.RewardJp > 0)
                {
                    var cJp = CreateMissionsRewardChip($"+{d.RewardJp} Classe", "pd-missions-chip-jp");
                    cJp.AddToClassList("pd-missions-reward-chip-inline");
                    rewRow.Add(cJp);
                }
                right.Add(rewRow);

                var act = new VisualElement();
                act.AddToClassList("pd-missions-row-action");
                if (ready)
                {
                    string tid = d.TemplateId;
                    act.Add(CreateCosmicNeonClaimButton(
                        "RESGATAR",
                        "pd-missions-cta-emerald",
                        () =>
                        {
                            var r = s.ClaimDailyMission(tid);
                            SetMissionsToast(r.Message, !r.Ok);
                            _suppressMissionsToastClearOnNextDetach = true;
                            RefreshActiveTabContent();
                        },
                        glowActive: true,
                        neonPrimary: new Color(0.24f, 1.00f, 0.84f, 1f),
                        neonSecondary: new Color(0.62f, 0.34f, 1.00f, 1f),
                        neonAccent: new Color(0.32f, 0.90f, 1.00f, 1f)));
                }
                else if (d.Claimed)
                {
                    var doneTag = new Label("✓ CONCLUÍDA");
                    doneTag.AddToClassList("pd-missions-tag-pill");
                    doneTag.AddToClassList("pd-missions-tag-emerald");
                    act.Add(doneTag);
                }
                else
                {
                    var wipTag = new Label("EM CURSO");
                    wipTag.AddToClassList("pd-missions-tag-pill");
                    wipTag.AddToClassList("pd-missions-tag-cyan");
                    act.Add(wipTag);
                }
                right.Add(act);
                row.Add(right);
                list.Add(row);
            }

            content.Add(list);
        }

        private void BuildMissionsSideQuestsSection(VisualElement content, GameSession s)
        {
            if (s.SideQuests == null) return;
            int chap = s.MainStory != null ? s.MainStory.CurrentChapterIndex : 0;
            var all = SideQuestCatalog.AllQuests;

            var classTrials = new List<SideQuestDefinition>();
            var worldContracts = new List<SideQuestDefinition>();
            var lockedQuests = new List<SideQuestDefinition>();
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                if (q == null) continue;
                var status = SideQuestCatalog.GetStatus(s.SideQuests, q.QuestId, chap);
                if (status == SideQuestStatus.Locked)
                {
                    lockedQuests.Add(q);
                    continue;
                }
                if (q.Category == SideQuestCategory.ClassUnlockTrial)
                    classTrials.Add(q);
                else
                    worldContracts.Add(q);
            }

            if (classTrials.Count == 0 && worldContracts.Count == 0 && lockedQuests.Count == 0)
            {
                var emptyCard = CreateMissionsCard();
                var emptyLbl = new Label("Avance na História Principal para desbloquear novas provas de classe e contratos.");
                emptyLbl.AddToClassList("pd-missions-card-subtitle");
                emptyCard.Add(emptyLbl);
                content.Add(emptyCard);
                return;
            }

            var container = new VisualElement { name = "missions_sidequests_grid" };
            container.AddToClassList("pd-missions-list");

            if (classTrials.Count > 0)
            {
                var lbl = new Label($"PROVAS DE DESBLOQUEIO DE CLASSE ({classTrials.Count})");
                lbl.AddToClassList("pd-missions-section-label");
                container.Add(lbl);
                for (int i = 0; i < classTrials.Count; i++)
                    container.Add(BuildSideQuestListRow(s, classTrials[i], chap));
            }

            if (worldContracts.Count > 0)
            {
                var lbl = new Label($"CONTRATOS DO MUNDO ({worldContracts.Count})");
                lbl.AddToClassList("pd-missions-section-label");
                if (classTrials.Count > 0) lbl.style.marginTop = 10;
                container.Add(lbl);
                for (int i = 0; i < worldContracts.Count; i++)
                    container.Add(BuildSideQuestListRow(s, worldContracts[i], chap));
            }

            if (lockedQuests.Count > 0)
            {
                var lbl = new Label($"PROVAS & CONTRATOS BLOQUEADOS ({lockedQuests.Count})");
                lbl.AddToClassList("pd-missions-section-label");
                lbl.style.marginTop = 10;
                container.Add(lbl);
                for (int i = 0; i < lockedQuests.Count; i++)
                    container.Add(BuildLockedSideQuestPreviewRow(lockedQuests[i]));
            }

            content.Add(container);
        }

        private static VisualElement BuildLockedSideQuestPreviewRow(SideQuestDefinition q)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-missions-list-row");
            row.style.opacity = 0.68f;
            ApplyMissionsFrame(row, MissionsCardFrameResource);

            string iconPath = ResolveSideQuestIconResource(q, out bool isClassPortrait);
            row.Add(CreateMissionsThumb(iconPath, gold: false, ready: false, portrait: isClassPortrait));

            var body = new VisualElement();
            body.AddToClassList("pd-missions-row-body");

            var titleLine = new VisualElement();
            titleLine.AddToClassList("pd-missions-row-title-line");
            var title = new Label(q.Title ?? "");
            title.AddToClassList("pd-missions-row-title");
            titleLine.Add(title);
            if (!string.IsNullOrWhiteSpace(q.UnlocksClassDisplayName))
            {
                var clsPill = new Label(q.UnlocksClassDisplayName);
                clsPill.AddToClassList("pd-missions-tag-pill");
                titleLine.Add(clsPill);
            }
            body.Add(titleLine);

            var desc = new Label($"Requer Capítulo {q.RequiredStoryChapter} · {q.ObjectiveSummary}");
            desc.AddToClassList("pd-missions-row-desc");
            body.Add(desc);
            row.Add(body);

            var right = new VisualElement();
            right.AddToClassList("pd-missions-row-right");
            var lockTag = new Label($"Requer Cap. {q.RequiredStoryChapter}");
            lockTag.AddToClassList("pd-missions-tag-pill");
            right.Add(lockTag);
            row.Add(right);
            return row;
        }

        private void BuildMissionsCrewScenesSection(VisualElement content, GameSession s)
        {
            var scenes = CrewDialogueAndBanterCatalog.Scenes;
            if (scenes == null || scenes.Count == 0) return;

            var ms = s.MainStory;
            string bearerShort = ms != null ? ms.GetBearerShortName() : "Kael";
            int watchedCount = 0;
            for (int i = 0; i < scenes.Count; i++)
                if (CrewDialogueAndBanterCatalog.HasWatchedScene(ms, scenes[i].SceneId)) watchedCount++;

            var headerCard = CreateMissionsCard(gold: true);
            headerCard.name = "missions_crew_header_card";
            headerCard.Add(CreateMissionsTagRow(
                "CONVÉS DA NAVE-MÃE · LIVRO II-B",
                $"ASSISTIDAS {watchedCount}/{scenes.Count}",
                cyan: watchedCount < scenes.Count,
                emerald: watchedCount >= scenes.Count));
            var hTitle = new Label("Conversas da Tripulação");
            hTitle.AddToClassList("pd-missions-card-title");
            headerCard.Add(hTitle);
            var hSub = new Label($"Todas as {scenes.Count} cenas oficiais substituem [Portador] por {bearerShort}. Primeira visualização concede +{CrewDialogueAndBanterCatalog.FirstWatchCrystalDustReward} Pó de Cristal e +{CrewDialogueAndBanterCatalog.FirstWatchJpReward} JP.");
            hSub.AddToClassList("pd-missions-card-subtitle");
            headerCard.Add(hSub);
            content.Add(headerCard);

            // Se alguma cena estiver selecionada e desbloqueada, renderiza o leitor completo no topo
            CrewDialogueSceneDefinition selected = !string.IsNullOrWhiteSpace(_selectedCrewSceneId)
                ? CrewDialogueAndBanterCatalog.GetScene(_selectedCrewSceneId)
                : null;
            if (selected != null && CrewDialogueAndBanterCatalog.IsSceneUnlocked(selected, ms))
            {
                bool alreadyWatched = CrewDialogueAndBanterCatalog.HasWatchedScene(ms, selected.SceneId);
                var reader = CreateMissionsCard(gold: !alreadyWatched, ready: alreadyWatched);
                reader.name = "missions_crew_scene_reader";
                reader.Add(CreateMissionsTagRow(
                    $"CENA {selected.OrderNumber:00} · {selected.LocationLabel}",
                    alreadyWatched ? "✓ VISTA" : $"✦ +{selected.RewardCrystalDust} Pó · +{selected.RewardJp} JP",
                    emerald: alreadyWatched,
                    cyan: !alreadyWatched));
                var rTitle = new Label(selected.Title);
                rTitle.AddToClassList("pd-missions-card-title");
                reader.Add(rTitle);

                for (int i = 0; i < selected.Lines.Count; i++)
                {
                    var line = selected.Lines[i];
                    var qBox = new VisualElement();
                    qBox.AddToClassList("pd-missions-quote-box");
                    qBox.style.marginBottom = 5;
                    string spk = CrewDialogueAndBanterCatalog.FormatLineForBearer(line.Speaker, bearerShort);
                    string spkHeader = string.IsNullOrWhiteSpace(line.StageNote) ? spk : $"{spk} ({line.StageNote})";
                    var spkLbl = new Label(spkHeader);
                    spkLbl.AddToClassList("pd-missions-quote-speaker");
                    spkLbl.style.marginTop = 0;
                    qBox.Add(spkLbl);
                    var txtLbl = new Label(CrewDialogueAndBanterCatalog.FormatLineForBearer(line.Text, bearerShort));
                    txtLbl.AddToClassList("pd-missions-quote-text");
                    qBox.Add(txtLbl);
                    reader.Add(qBox);
                }

                var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, justifyContent = Justify.FlexEnd, marginTop = 6 } };
                string sid = selected.SceneId;
                var watchBtn = CreateMissionsCtaButton(
                    alreadyWatched ? "REVISITAR CENA" : $"CONCLUIR E RESGATAR (+{selected.RewardCrystalDust} Pó · +{selected.RewardJp} JP)",
                    alreadyWatched ? "pd-missions-cta-cyan" : "pd-missions-cta-emerald",
                    () =>
                    {
                        var r = s.WatchCrewDialogueScene(sid);
                        SetMissionsToast(r.Message, !r.Ok);
                        _suppressMissionsToastClearOnNextDetach = true;
                        RefreshActiveTabContent();
                    });
                watchBtn.name = "missions_watch_crew_scene_btn";
                watchBtn.style.marginRight = 8;
                var closeReader = CreateMissionsCtaButton("FECHAR LEITURA", "pd-missions-cta-locked", () =>
                {
                    _selectedCrewSceneId = "";
                    RefreshActiveTabContent();
                });
                closeReader.SetEnabled(true);
                btnRow.Add(watchBtn);
                btnRow.Add(closeReader);
                reader.Add(btnRow);
                content.Add(reader);
            }

            var list = new VisualElement { name = "missions_crew_scenes_list" };
            list.AddToClassList("pd-missions-list");

            for (int i = 0; i < scenes.Count; i++)
            {
                var sc = scenes[i];
                bool unlocked = CrewDialogueAndBanterCatalog.IsSceneUnlocked(sc, ms);
                bool watched = CrewDialogueAndBanterCatalog.HasWatchedScene(ms, sc.SceneId);

                var row = new VisualElement();
                row.AddToClassList("pd-missions-list-row");
                if (watched) row.AddToClassList("pd-missions-list-row-done");
                else if (unlocked) row.AddToClassList("pd-missions-list-row-ready");
                else row.style.opacity = 0.68f;
                ApplyMissionsFrame(row, MissionsCardFrameResource);

                row.Add(CreateMissionsThumb(MissionsIconsFolder + "icon_story_dilemma", gold: unlocked && !watched, ready: watched));

                var body = new VisualElement();
                body.AddToClassList("pd-missions-row-body");
                var titleLine = new VisualElement();
                titleLine.AddToClassList("pd-missions-row-title-line");
                var title = new Label($"{sc.OrderNumber:00}. {sc.Title}");
                title.AddToClassList("pd-missions-row-title");
                titleLine.Add(title);
                body.Add(titleLine);

                string parts = sc.Participants != null && sc.Participants.Length > 0
                    ? CrewDialogueAndBanterCatalog.FormatLineForBearer(string.Join(", ", sc.Participants), bearerShort)
                    : "";
                var desc = new Label(string.IsNullOrEmpty(parts) ? sc.LocationLabel : $"{sc.LocationLabel} · {parts}");
                desc.AddToClassList("pd-missions-row-desc");
                body.Add(desc);
                row.Add(body);

                var right = new VisualElement();
                right.AddToClassList("pd-missions-row-right");
                if (unlocked)
                {
                    var rewRow = new VisualElement();
                    rewRow.AddToClassList("pd-missions-row-rewards");
                    if (!watched)
                    {
                        var cDust = CreateMissionsRewardChip($"+{sc.RewardCrystalDust} Pó", "pd-missions-chip-dust");
                        cDust.AddToClassList("pd-missions-reward-chip-inline");
                        rewRow.Add(cDust);
                        var cJp = CreateMissionsRewardChip($"+{sc.RewardJp} JP", "pd-missions-chip-jp");
                        cJp.AddToClassList("pd-missions-reward-chip-inline");
                        rewRow.Add(cJp);
                    }
                    right.Add(rewRow);

                    var act = new VisualElement();
                    act.AddToClassList("pd-missions-row-action");
                    string sid = sc.SceneId;
                    act.Add(CreateMissionsCtaButton(
                        watched ? "RELER" : "ASSISTIR",
                        watched ? "pd-missions-cta-cyan" : "pd-missions-cta-emerald",
                        () =>
                        {
                            _selectedCrewSceneId = sid;
                            RefreshActiveTabContent();
                        }));
                    right.Add(act);
                }
                else
                {
                    string reqText = sc.UnlockRule == CrewSceneUnlockRule.AnyAnchorSaved
                        ? "Salve 1 Âncora"
                        : (sc.UnlockRule == CrewSceneUnlockRule.AnyAnchorFallen
                            ? "Memorial"
                            : (sc.UnlockRule == CrewSceneUnlockRule.EpilogueCompleted
                                ? "Requer Epílogo"
                                : $"Requer Cap. {sc.RequiredChapterIndex}"));
                    var lockTag = new Label(reqText);
                    lockTag.AddToClassList("pd-missions-tag-pill");
                    right.Add(lockTag);
                }
                row.Add(right);
                list.Add(row);
            }

            content.Add(list);
        }

        private void BuildMissionsCosmosAndWorldsSection(VisualElement content, GameSession s)
        {
            // 1. 10 Atos Cósmicos (I..X)
            var allActs = CosmicStoryCampaignCatalog.GetAllActsWithExtended();
            int actsDone = 0;
            for (int i = 0; i < allActs.Count; i++)
                if (s.CosmicStory != null && s.CosmicStory.IsActCompleted(allActs[i].ActId)) actsDone++;

            var actsHeader = new Label($"ATOS CÓSMICOS DA FROTA ({actsDone}/{allActs.Count})");
            actsHeader.AddToClassList("pd-missions-section-label");
            content.Add(actsHeader);

            var actsList = new VisualElement { name = "missions_cosmic_acts_list" };
            actsList.AddToClassList("pd-missions-list");
            for (int i = 0; i < allActs.Count; i++)
            {
                var act = allActs[i];
                bool completed = s.CosmicStory != null && s.CosmicStory.IsActCompleted(act.ActId);
                bool unlocked = CosmicStoryCampaignCatalog.IsActUnlocked(s.CosmicStory, act.ActId);

                var row = new VisualElement();
                row.AddToClassList("pd-missions-list-row");
                if (completed) row.AddToClassList("pd-missions-list-row-done");
                else if (unlocked) row.AddToClassList("pd-missions-list-row-gold");
                else row.style.opacity = 0.68f;
                ApplyMissionsFrame(row, MissionsCardFrameResource);

                row.Add(CreateMissionsThumb(MissionsIconsFolder + "icon_daily_explore", gold: unlocked && !completed, ready: completed));

                var body = new VisualElement();
                body.AddToClassList("pd-missions-row-body");
                var titleLine = new VisualElement();
                titleLine.AddToClassList("pd-missions-row-title-line");
                var title = new Label($"{act.CodeLabel} · {act.TitlePt}");
                title.AddToClassList("pd-missions-row-title");
                titleLine.Add(title);
                body.Add(titleLine);

                var desc = new Label($"{act.SectorNamePt} · {act.BriefingPt}");
                desc.AddToClassList("pd-missions-row-desc");
                body.Add(desc);
                row.Add(body);

                var right = new VisualElement();
                right.AddToClassList("pd-missions-row-right");
                var rewRow = new VisualElement();
                rewRow.AddToClassList("pd-missions-row-rewards");
                if (act.RewardCrystalDust > 0)
                {
                    var cd = CreateMissionsRewardChip($"+{act.RewardCrystalDust} Pó", "pd-missions-chip-dust");
                    cd.AddToClassList("pd-missions-reward-chip-inline");
                    rewRow.Add(cd);
                }
                if (act.RewardSovereigns > 0)
                {
                    var cs = CreateMissionsRewardChip($"+{act.RewardSovereigns:N0} SOB", "pd-missions-chip-gold");
                    cs.AddToClassList("pd-missions-reward-chip-inline");
                    rewRow.Add(cs);
                }
                right.Add(rewRow);

                var tag = new Label(completed ? "✓ CONCLUÍDO" : (unlocked ? "DISPONÍVEL" : "BLOQUEADO"));
                tag.AddToClassList("pd-missions-tag-pill");
                if (completed) tag.AddToClassList("pd-missions-tag-emerald");
                else if (unlocked) tag.AddToClassList("pd-missions-tag-cyan");
                right.Add(tag);
                row.Add(right);
                actsList.Add(row);
            }
            content.Add(actsList);

            // 2. 5 Missões Pioneiras da Colônia
            var pioneerQuests = StoryCampaignCatalog.Quests;
            var curPioneer = s.Story != null ? StoryCampaignCatalog.GetCurrentQuest(s.Story) : null;
            var (pCur, pReq, pReady) = s.Story != null
                ? StoryCampaignCatalog.GetObjectiveProgress(s.Story, s.GetHighestBaseUpgradeLevel())
                : (0, 0, false);

            int pDoneCount = s.Story?.CompletedQuestIds != null ? s.Story.CompletedQuestIds.Count : 0;
            var pHeader = new Label($"MISSÕES PIONEIRAS DA COLÔNIA ({pDoneCount}/{pioneerQuests.Count})");
            pHeader.AddToClassList("pd-missions-section-label");
            pHeader.style.marginTop = 12;
            content.Add(pHeader);

            var pList = new VisualElement { name = "missions_pioneer_quests_list" };
            pList.AddToClassList("pd-missions-list");
            for (int i = 0; i < pioneerQuests.Count; i++)
            {
                var pq = pioneerQuests[i];
                bool isDone = s.Story?.CompletedQuestIds != null && s.Story.CompletedQuestIds.Contains(pq.QuestId);
                bool isCurrent = curPioneer != null && curPioneer.QuestId == pq.QuestId;

                var row = new VisualElement();
                row.AddToClassList("pd-missions-list-row");
                if (isDone) row.AddToClassList("pd-missions-list-row-done");
                else if (isCurrent && pReady) row.AddToClassList("pd-missions-list-row-ready");
                else if (isCurrent) row.AddToClassList("pd-missions-list-row-gold");
                else row.style.opacity = 0.68f;
                ApplyMissionsFrame(row, MissionsCardFrameResource);

                row.Add(CreateMissionsThumb(MissionsIconsFolder + "icon_daily_base", gold: isCurrent && !pReady, ready: isDone || (isCurrent && pReady)));

                var body = new VisualElement();
                body.AddToClassList("pd-missions-row-body");
                var titleLine = new VisualElement();
                titleLine.AddToClassList("pd-missions-row-title-line");
                var title = new Label($"{pq.ChapterNumber}. {pq.ChapterTitle}");
                title.AddToClassList("pd-missions-row-title");
                titleLine.Add(title);
                body.Add(titleLine);

                var desc = new Label($"{pq.SpeakerName}: {pq.ObjectiveSummary}");
                desc.AddToClassList("pd-missions-row-desc");
                body.Add(desc);

                if (isCurrent && pReq > 0)
                {
                    var progLine = new VisualElement();
                    progLine.AddToClassList("pd-missions-row-progress-line");
                    var rail = CreateMissionsProgressBar(Mathf.Clamp01(pCur / (float)pReq), pReady ? "pd-missions-progress-fill-emerald" : "pd-missions-progress-fill-cyan");
                    rail.AddToClassList("pd-missions-progress-rail-inline");
                    progLine.Add(rail);
                    var cnt = new Label($"{pCur} / {pReq}");
                    cnt.AddToClassList("pd-missions-row-progress-count");
                    if (pReady) cnt.AddToClassList("pd-missions-row-progress-count-done");
                    progLine.Add(cnt);
                    body.Add(progLine);
                }
                row.Add(body);

                var right = new VisualElement();
                right.AddToClassList("pd-missions-row-right");
                if (isDone)
                {
                    var dt = new Label("✓ CONCLUÍDA");
                    dt.AddToClassList("pd-missions-tag-pill");
                    dt.AddToClassList("pd-missions-tag-emerald");
                    right.Add(dt);
                }
                else if (isCurrent && pReady)
                {
                    right.Add(CreateMissionsCtaButton("RESGATAR", "pd-missions-cta-emerald", () =>
                    {
                        var r = s.ClaimCurrentStoryQuest();
                        SetMissionsToast(r.Message, !r.Ok);
                        _suppressMissionsToastClearOnNextDetach = true;
                        RefreshActiveTabContent();
                    }));
                }
                else
                {
                    var st = new Label(isCurrent ? "EM CURSO" : "AGUARDANDO");
                    st.AddToClassList("pd-missions-tag-pill");
                    if (isCurrent) st.AddToClassList("pd-missions-tag-cyan");
                    right.Add(st);
                }
                row.Add(right);
                pList.Add(row);
            }
            content.Add(pList);

            // 3. 22 Missões Planetárias & Escondidas (11 Mundos)
            var cosmos = s.FourLayerCosmos;
            if (cosmos?.Planets == null) return;
            var (secDone, hidDone, totalWorlds) = cosmos.GetProgressCounts();
            var wHeader = new Label($"11 MUNDOS · 22 MISSÕES PLANETÁRIAS & ESCONDIDAS (SEC {secDone}/{totalWorlds} · ESC {hidDone}/{totalWorlds})");
            wHeader.AddToClassList("pd-missions-section-label");
            wHeader.style.marginTop = 12;
            content.Add(wHeader);

            var wList = new VisualElement { name = "missions_planetary_22_list" };
            wList.AddToClassList("pd-missions-list");
            for (int i = 0; i < cosmos.Planets.Count; i++)
            {
                var pl = cosmos.Planets[i];
                bool bothDone = pl.IsSecondaryQuestCompleted && pl.IsHiddenMissionCompleted;

                var row = new VisualElement();
                row.AddToClassList("pd-missions-list-row");
                if (bothDone) row.AddToClassList("pd-missions-list-row-done");
                else if (pl.IsPlanetVisited) row.AddToClassList("pd-missions-list-row-gold");
                ApplyMissionsFrame(row, MissionsCardFrameResource);

                row.Add(CreateMissionsThumb(MissionsIconsFolder + "icon_daily_explore", gold: pl.IsPlanetVisited && !bothDone, ready: bothDone));

                var body = new VisualElement();
                body.AddToClassList("pd-missions-row-body");
                var titleLine = new VisualElement();
                titleLine.AddToClassList("pd-missions-row-title-line");
                var title = new Label(pl.PlanetName ?? pl.PlanetId);
                title.AddToClassList("pd-missions-row-title");
                titleLine.Add(title);
                if (!string.IsNullOrWhiteSpace(pl.UnlockableLegendaryHeroName))
                {
                    var legPill = new Label(pl.IsLegendaryHeroUnlocked
                        ? $"✓ {pl.UnlockableLegendaryHeroName}"
                        : $"Lendário: {pl.UnlockableLegendaryHeroName}");
                    legPill.AddToClassList("pd-missions-tag-pill");
                    legPill.AddToClassList(pl.IsLegendaryHeroUnlocked ? "pd-missions-tag-emerald" : "pd-missions-tag-gold");
                    titleLine.Add(legPill);
                }
                body.Add(titleLine);

                string secStatus = pl.IsSecondaryQuestCompleted ? "✓" : "◇";
                string hidStatus = pl.IsHiddenMissionCompleted ? "✓" : (pl.IsHiddenMissionDiscovered ? "✦" : "◇");
                var desc = new Label($"{secStatus} Secundária: {pl.SecondaryQuestTitle}   |   {hidStatus} Escondida: {pl.HiddenMissionTitle}");
                desc.AddToClassList("pd-missions-row-desc");
                body.Add(desc);
                row.Add(body);

                var right = new VisualElement();
                right.AddToClassList("pd-missions-row-right");
                var stTag = new Label(bothDone ? "✓ COMPLETO" : (pl.IsPlanetVisited ? "VISITADO" : "INEXPLORADO"));
                stTag.AddToClassList("pd-missions-tag-pill");
                if (bothDone) stTag.AddToClassList("pd-missions-tag-emerald");
                else if (pl.IsPlanetVisited) stTag.AddToClassList("pd-missions-tag-cyan");
                right.Add(stTag);
                row.Add(right);
                wList.Add(row);
            }
            content.Add(wList);
        }

        private VisualElement BuildSideQuestListRow(GameSession s, SideQuestDefinition q, int chap)
        {
            var status = SideQuestCatalog.GetStatus(s.SideQuests, q.QuestId, chap);
            var acc = s.SideQuests.AcceptedQuests?.Find(a => a.QuestId == q.QuestId);
            int prog = acc != null ? acc.Progress : 0;
            bool ready = status == SideQuestStatus.ReadyToClaim;
            bool completed = status == SideQuestStatus.Completed;
            bool hasClassUnlock = !string.IsNullOrWhiteSpace(q.UnlocksClassDisplayName);

            var row = new VisualElement();
            row.AddToClassList("pd-missions-list-row");
            if (ready) row.AddToClassList("pd-missions-list-row-ready");
            else if (completed) row.AddToClassList("pd-missions-list-row-done");
            else if (hasClassUnlock) row.AddToClassList("pd-missions-list-row-gold");
            ApplyMissionsFrame(row, MissionsCardFrameResource);

            string iconPath = ResolveSideQuestIconResource(q, out bool isClassPortrait);
            row.Add(CreateMissionsThumb(iconPath, gold: hasClassUnlock && !completed, ready: ready, portrait: isClassPortrait));

            var body = new VisualElement();
            body.AddToClassList("pd-missions-row-body");

            var titleLine = new VisualElement();
            titleLine.AddToClassList("pd-missions-row-title-line");
            string cleanTitle = q.Title ?? "";
            if (hasClassUnlock && cleanTitle.StartsWith("[Classe] ", StringComparison.OrdinalIgnoreCase))
                cleanTitle = cleanTitle.Substring("[Classe] ".Length).Trim();
            var title = new Label(cleanTitle);
            title.AddToClassList("pd-missions-row-title");
            titleLine.Add(title);

            if (hasClassUnlock)
            {
                var clsPill = new Label(q.UnlocksClassDisplayName);
                clsPill.AddToClassList("pd-missions-tag-pill");
                clsPill.AddToClassList("pd-missions-tag-gold");
                titleLine.Add(clsPill);
            }
            body.Add(titleLine);

            var desc = new Label(q.ObjectiveSummary);
            desc.AddToClassList("pd-missions-row-desc");
            body.Add(desc);

            if (status == SideQuestStatus.Active || ready || completed)
            {
                var progLine = new VisualElement();
                progLine.AddToClassList("pd-missions-row-progress-line");
                int curDisp = completed ? q.RequiredCount : Math.Min(prog, q.RequiredCount);
                float ratio = q.RequiredCount > 0 ? Mathf.Clamp01(curDisp / (float)q.RequiredCount) : 1f;
                var rail = CreateMissionsProgressBar(ratio, ready || completed ? "pd-missions-progress-fill-emerald" : "pd-missions-progress-fill-cyan");
                rail.AddToClassList("pd-missions-progress-rail-inline");
                progLine.Add(rail);
                var countLbl = new Label($"{curDisp} / {q.RequiredCount}");
                countLbl.AddToClassList("pd-missions-row-progress-count");
                if (ready || completed) countLbl.AddToClassList("pd-missions-row-progress-count-done");
                progLine.Add(countLbl);
                body.Add(progLine);
            }
            row.Add(body);

            var right = new VisualElement();
            right.AddToClassList("pd-missions-row-right");

            var rewRow = new VisualElement();
            rewRow.AddToClassList("pd-missions-row-rewards");
            if (q.RewardCrystalDust > 0)
            {
                var cDust = CreateMissionsRewardChip($"+{q.RewardCrystalDust} Pó", "pd-missions-chip-dust");
                cDust.AddToClassList("pd-missions-reward-chip-inline");
                rewRow.Add(cDust);
            }
            if (q.RewardGold > 0)
            {
                var cGold = CreateMissionsRewardChip($"+{q.RewardGold:N0} SOB", "pd-missions-chip-gold");
                cGold.AddToClassList("pd-missions-reward-chip-inline");
                rewRow.Add(cGold);
            }
            if (q.RewardXp > 0)
            {
                var cXp = CreateMissionsRewardChip($"+{q.RewardXp} XP", "pd-missions-chip-xp");
                cXp.AddToClassList("pd-missions-reward-chip-inline");
                rewRow.Add(cXp);
            }
            right.Add(rewRow);

            var act = new VisualElement();
            act.AddToClassList("pd-missions-row-action");
            string qid = q.QuestId;
            if (ready)
            {
                act.Add(CreateCosmicNeonClaimButton(
                    "RESGATAR",
                    "pd-missions-cta-emerald",
                    () =>
                    {
                        var r = s.ClaimSideQuest(qid);
                        SetMissionsToast(r.Message, !r.Ok);
                        _suppressMissionsToastClearOnNextDetach = true;
                        RefreshActiveTabContent();
                    },
                    glowActive: true,
                    neonPrimary: new Color(0.24f, 1.00f, 0.84f, 1f),
                    neonSecondary: new Color(0.62f, 0.34f, 1.00f, 1f),
                    neonAccent: new Color(0.32f, 0.90f, 1.00f, 1f)));
            }
            else if (status == SideQuestStatus.Available)
            {
                act.Add(CreateMissionsCtaButton("ACEITAR", "pd-missions-cta-cyan", () =>
                {
                    var r = s.AcceptSideQuest(qid);
                    SetMissionsToast(r.Message, !r.Ok);
                    _suppressMissionsToastClearOnNextDetach = true;
                    RefreshActiveTabContent();
                }));
            }
            else if (completed)
            {
                var doneTag = new Label("✓ CONCLUÍDA");
                doneTag.AddToClassList("pd-missions-tag-pill");
                doneTag.AddToClassList("pd-missions-tag-emerald");
                act.Add(doneTag);
            }
            else
            {
                var wipTag = new Label("EM CURSO");
                wipTag.AddToClassList("pd-missions-tag-pill");
                wipTag.AddToClassList("pd-missions-tag-cyan");
                act.Add(wipTag);
            }
            right.Add(act);
            row.Add(right);
            return row;
        }

        private static VisualElement CreateMissionsCard(bool gold = false, bool ready = false, bool done = false)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-missions-card");
            if (gold) card.AddToClassList("pd-missions-card-gold");
            if (ready) card.AddToClassList("pd-missions-card-ready");
            if (done) card.AddToClassList("pd-missions-card-done");
            ApplyMissionsFrame(card, MissionsCardFrameResource);
            return card;
        }

        private static VisualElement CreateMissionsTagRow(string leftText, string rightText, bool cyan = false, bool emerald = false)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-missions-card-header");
            var left = new Label(leftText ?? "");
            left.AddToClassList("pd-missions-tag-pill");
            row.Add(left);

            var right = new Label(rightText ?? "");
            right.AddToClassList("pd-missions-tag-pill");
            if (emerald) right.AddToClassList("pd-missions-tag-emerald");
            else if (cyan) right.AddToClassList("pd-missions-tag-cyan");
            row.Add(right);
            return row;
        }

        private static VisualElement CreateMissionsProgressBar(float ratio01, string fillToneClass = null)
        {
            var rail = new VisualElement();
            rail.AddToClassList("pd-missions-progress-rail");
            var fill = new VisualElement();
            fill.AddToClassList("pd-missions-progress-fill");
            if (!string.IsNullOrEmpty(fillToneClass))
                fill.AddToClassList(fillToneClass);
            fill.style.width = Length.Percent(Mathf.Clamp01(ratio01) * 100f);
            rail.Add(fill);
            return rail;
        }

        private static Label CreateMissionsRewardChip(string text, string toneClass)
        {
            var chip = new Label(text ?? "");
            chip.AddToClassList("pd-missions-reward-chip");
            chip.AddToClassList(toneClass);
            return chip;
        }

        private static Button CreateMissionsCtaButton(string text, string toneClass, Action onClick)
        {
            var btn = new Button(() => onClick?.Invoke()) { text = text };
            btn.AddToClassList("pd-missions-cta-btn");
            btn.AddToClassList(toneClass);
            return btn;
        }

        /// <summary>
        /// Envolve o botão de resgate em uma aura cósmica neon animada (~30 FPS enquanto visível no painel):
        /// bloom multicamadas pulsante (ciano/esmeralda + violeta cósmico ou ouro solar), dois cometas luminosos
        /// percorrendo a borda arredondada, faíscas estelares e feixe diagonal translúcido sobre o botão.
        /// Quando <paramref name="glowActive"/> é falso (bloqueado/em andamento), retorna apenas o botão normal.
        /// </summary>
        private static VisualElement CreateCosmicNeonClaimButton(
            string text,
            string toneClass,
            Action onClick,
            bool glowActive,
            Color neonPrimary,
            Color neonSecondary,
            Color neonAccent,
            string buttonName = null,
            bool enabled = true)
        {
            var btn = CreateMissionsCtaButton(text, toneClass, onClick);
            if (!string.IsNullOrEmpty(buttonName)) btn.name = buttonName;
            btn.SetEnabled(enabled);

            if (!glowActive)
                return btn;

            btn.AddToClassList("pd-missions-cta-cosmic-neon");

            var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
            wrap.AddToClassList("pd-missions-cta-neon-wrap");

            var halo = new VisualElement { pickingMode = PickingMode.Ignore };
            halo.AddToClassList("pd-missions-cta-neon-halo");

            var sheen = new VisualElement { pickingMode = PickingMode.Ignore };
            sheen.AddToClassList("pd-missions-cta-neon-sheen");

            wrap.Add(halo);
            wrap.Add(btn);
            btn.Add(sheen);

            float hoverBoost = 0f;
            bool isHovered = false;
            float phase = 0f;
            float lastTime = Time.realtimeSinceStartup;

            halo.generateVisualContent += ctx =>
            {
                PaintCosmicNeonHalo(ctx.painter2D, halo.contentRect, phase, hoverBoost, neonPrimary, neonSecondary, neonAccent);
            };
            sheen.generateVisualContent += ctx =>
            {
                PaintCosmicNeonSheen(ctx.painter2D, sheen.contentRect, phase, hoverBoost, neonPrimary, neonAccent);
            };

            btn.RegisterCallback<PointerEnterEvent>(_ => isHovered = true);
            btn.RegisterCallback<PointerLeaveEvent>(_ => isHovered = false);

            IVisualElementScheduledItem tick = null;
            void Step()
            {
                float now = Time.realtimeSinceStartup;
                float dt = Mathf.Clamp(now - lastTime, 0f, 0.1f);
                lastTime = now;
                phase += dt;
                hoverBoost = Mathf.MoveTowards(hoverBoost, isHovered ? 1f : 0f, dt * 7f);

                float pulse = 0.5f + 0.5f * Mathf.Sin(phase * 3.8f);
                Color rim = Color.Lerp(neonPrimary, neonAccent, pulse * 0.6f + hoverBoost * 0.4f);
                rim.a = Mathf.Clamp01(0.84f + 0.16f * pulse);
                btn.style.borderTopColor = rim;
                btn.style.borderBottomColor = rim;
                btn.style.borderLeftColor = rim;
                btn.style.borderRightColor = rim;

                halo.MarkDirtyRepaint();
                sheen.MarkDirtyRepaint();
            }

            wrap.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                lastTime = Time.realtimeSinceStartup;
                if (tick == null)
                    tick = wrap.schedule.Execute(Step).Every(33);
                else
                    tick.Resume();
            });
            wrap.RegisterCallback<DetachFromPanelEvent>(_ => tick?.Pause());

            return wrap;
        }

        private static void PaintCosmicNeonHalo(
            Painter2D p,
            Rect fullRect,
            float time,
            float hoverBoost,
            Color neonPrimary,
            Color neonSecondary,
            Color neonAccent)
        {
            if (p == null || fullRect.width < 40f || fullRect.height < 28f) return;

            const float padX = 18f;
            const float padY = 16f;
            var btnRect = new Rect(fullRect.x + padX, fullRect.y + padY,
                Mathf.Max(8f, fullRect.width - padX * 2f),
                Mathf.Max(8f, fullRect.height - padY * 2f));
            float radius = btnRect.height * 0.5f;

            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 3.6f);
            float intensity = 0.85f + 0.30f * pulse + 0.42f * hoverBoost;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            // 1) Bloom cósmico multicamadas respirando ao redor do botão
            (float expand, float width, Color col, float alpha)[] layers =
            {
                (10.5f + pulse * 2.0f, 10.0f, neonSecondary, 0.14f),
                (6.5f + pulse * 1.4f, 7.2f, Color.Lerp(neonSecondary, neonPrimary, 0.48f), 0.22f),
                (3.0f + pulse * 0.8f, 4.6f, neonPrimary, 0.36f),
                (0.5f, 2.2f, Color.Lerp(neonPrimary, neonAccent, 0.55f + 0.35f * pulse), 0.72f)
            };

            for (int i = 0; i < layers.Length; i++)
            {
                var l = layers[i];
                var rr = new Rect(btnRect.x - l.expand, btnRect.y - l.expand,
                    btnRect.width + l.expand * 2f, btnRect.height + l.expand * 2f);
                Color c = l.col;
                c.a = Mathf.Clamp01(l.alpha * intensity);
                p.strokeColor = c;
                p.lineWidth = l.width;
                TracePillPath(p, rr, radius + l.expand);
                p.Stroke();
            }

            // 2) Dois cometas neon percorrendo o perímetro em fases opostas (energia cósmica viva)
            float cometSpeed = 0.42f;
            float headA = Mathf.Repeat(time * cometSpeed, 1f);
            float headB = Mathf.Repeat(headA + 0.5f, 1f);
            PaintPillComet(p, btnRect, radius, headA, 0.20f, neonAccent, 3.2f, 0.92f * Mathf.Min(1.25f, intensity));
            PaintPillComet(p, btnRect, radius, headB, 0.18f, neonSecondary, 3.0f, 0.82f * Mathf.Min(1.25f, intensity));

            // 3) Faíscas estelares 4-pontas piscando suavemente na aura externa
            for (int s = 0; s < 5; s++)
            {
                float seed = s * 0.21f + 0.07f;
                float u = Mathf.Repeat(seed + time * 0.055f * (s % 2 == 0 ? 1f : -1f), 1f);
                float twinkle = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(time * (3.1f + s * 0.8f) + s * 2.1f)), 2.2f);
                if (twinkle < 0.08f) continue;

                float outward = 6.5f + 5.0f * (0.5f + 0.5f * Mathf.Sin(time * 2.2f + s * 1.7f));
                Vector2 pt = SamplePillPoint(btnRect, radius, u, out Vector2 nrm);
                pt += nrm * outward;

                Color sc = s % 2 == 0 ? neonAccent : Color.Lerp(neonPrimary, Color.white, 0.45f);
                sc.a = Mathf.Clamp01((0.35f + 0.65f * twinkle) * Mathf.Min(1.3f, intensity));
                float arm = 2.6f + 3.4f * twinkle + hoverBoost * 1.5f;
                PaintFourPointSpark(p, pt, arm, sc);
            }
        }

        private static void PaintCosmicNeonSheen(
            Painter2D p,
            Rect r,
            float time,
            float hoverBoost,
            Color neonPrimary,
            Color neonAccent)
        {
            if (p == null || r.width < 20f || r.height < 10f) return;

            // Reflexo superior cristalino interno
            float rimAlpha = 0.26f + 0.14f * (0.5f + 0.5f * Mathf.Sin(time * 3.6f)) + 0.18f * hoverBoost;
            p.strokeColor = new Color(
                Mathf.Lerp(neonAccent.r, 1f, 0.55f),
                Mathf.Lerp(neonAccent.g, 1f, 0.55f),
                Mathf.Lerp(neonAccent.b, 1f, 0.55f),
                Mathf.Clamp01(rimAlpha));
            p.lineWidth = 1.4f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(r.x + r.height * 0.45f, r.y + 2.5f));
            p.LineTo(new Vector2(r.xMax - r.height * 0.45f, r.y + 2.5f));
            p.Stroke();

            // Feixe diagonal de energia varrendo o botão periodicamente
            float sweepPeriod = 2.35f;
            float t = Mathf.Repeat(time / sweepPeriod, 1f);
            if (t <= 0.68f)
            {
                float norm = t / 0.68f;
                float cx = Mathf.Lerp(r.x - 42f, r.xMax + 42f, norm);
                float slant = 16f;
                float fade = Mathf.Sin(norm * Mathf.PI);

                p.fillColor = new Color(neonPrimary.r, neonPrimary.g, neonPrimary.b, (0.14f + 0.10f * hoverBoost) * fade);
                p.BeginPath();
                p.MoveTo(new Vector2(cx - 22f + slant, r.y));
                p.LineTo(new Vector2(cx + 22f + slant, r.y));
                p.LineTo(new Vector2(cx + 22f - slant, r.yMax));
                p.LineTo(new Vector2(cx - 22f - slant, r.yMax));
                p.ClosePath();
                p.Fill();

                p.fillColor = new Color(1f, 1f, 1f, (0.20f + 0.12f * hoverBoost) * fade);
                p.BeginPath();
                p.MoveTo(new Vector2(cx - 6f + slant, r.y));
                p.LineTo(new Vector2(cx + 6f + slant, r.y));
                p.LineTo(new Vector2(cx + 6f - slant, r.yMax));
                p.LineTo(new Vector2(cx - 6f - slant, r.yMax));
                p.ClosePath();
                p.Fill();
            }
        }

        private static void PaintPillComet(
            Painter2D p,
            Rect rect,
            float radius,
            float headU,
            float tailSpan,
            Color color,
            float headWidth,
            float alpha)
        {
            const int segs = 12;
            p.lineCap = LineCap.Round;
            for (int i = 0; i < segs; i++)
            {
                float f0 = i / (float)segs;
                float f1 = (i + 1) / (float)segs;
                float u0 = Mathf.Repeat(headU - tailSpan * (1f - f0), 1f);
                float u1 = Mathf.Repeat(headU - tailSpan * (1f - f1), 1f);
                Vector2 a = SamplePillPoint(rect, radius, u0, out _);
                Vector2 b = SamplePillPoint(rect, radius, u1, out _);

                float tail = f1 * f1;
                Color c = Color.Lerp(color, Color.white, tail * 0.45f);
                c.a = Mathf.Clamp01(alpha * tail);
                p.strokeColor = c;
                p.lineWidth = Mathf.Lerp(0.9f, headWidth, tail);
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(b);
                p.Stroke();
            }
        }

        private static void TracePillPath(Painter2D p, Rect r, float radius)
        {
            float rad = Mathf.Clamp(radius, 1f, Mathf.Min(r.width, r.height) * 0.5f);
            float straight = Mathf.Max(0f, r.width - rad * 2f);
            const int arcSteps = 7;

            p.BeginPath();
            p.MoveTo(new Vector2(r.x + rad, r.y));
            p.LineTo(new Vector2(r.x + rad + straight, r.y));

            Vector2 rc = new Vector2(r.xMax - rad, r.y + rad);
            for (int i = 1; i <= arcSteps; i++)
            {
                float ang = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / (float)arcSteps);
                p.LineTo(new Vector2(rc.x + Mathf.Cos(ang) * rad, rc.y + Mathf.Sin(ang) * rad));
            }

            p.LineTo(new Vector2(r.x + rad, r.yMax));

            Vector2 lc = new Vector2(r.x + rad, r.y + rad);
            for (int i = 1; i <= arcSteps; i++)
            {
                float ang = Mathf.Lerp(Mathf.PI * 0.5f, Mathf.PI * 1.5f, i / (float)arcSteps);
                p.LineTo(new Vector2(lc.x + Mathf.Cos(ang) * rad, lc.y + Mathf.Sin(ang) * rad));
            }
            p.ClosePath();
        }

        private static Vector2 SamplePillPoint(Rect r, float radius, float u01, out Vector2 outwardNormal)
        {
            float rad = Mathf.Clamp(radius, 1f, Mathf.Min(r.width, r.height) * 0.5f);
            float straight = Mathf.Max(0f, r.width - rad * 2f);
            float arcLen = Mathf.PI * rad;
            float total = Math.Max(0.001f, straight * 2f + arcLen * 2f);
            float d = Mathf.Repeat(u01, 1f) * total;

            if (d < straight)
            {
                outwardNormal = new Vector2(0f, -1f);
                return new Vector2(r.x + rad + d, r.y);
            }
            d -= straight;
            if (d < arcLen)
            {
                float ang = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, d / arcLen);
                outwardNormal = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                return new Vector2(r.xMax - rad + outwardNormal.x * rad, r.y + rad + outwardNormal.y * rad);
            }
            d -= arcLen;
            if (d < straight)
            {
                outwardNormal = new Vector2(0f, 1f);
                return new Vector2(r.xMax - rad - d, r.yMax);
            }
            d -= straight;
            float lAng = Mathf.Lerp(Mathf.PI * 0.5f, Mathf.PI * 1.5f, Mathf.Clamp01(d / Mathf.Max(0.001f, arcLen)));
            outwardNormal = new Vector2(Mathf.Cos(lAng), Mathf.Sin(lAng));
            return new Vector2(r.x + rad + outwardNormal.x * rad, r.y + rad + outwardNormal.y * rad);
        }

        private static void PaintFourPointSpark(Painter2D p, Vector2 c, float arm, Color col)
        {
            p.fillColor = col;
            float inner = arm * 0.24f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x, c.y - arm));
            p.LineTo(new Vector2(c.x + inner, c.y - inner));
            p.LineTo(new Vector2(c.x + arm, c.y));
            p.LineTo(new Vector2(c.x + inner, c.y + inner));
            p.LineTo(new Vector2(c.x, c.y + arm));
            p.LineTo(new Vector2(c.x - inner, c.y + inner));
            p.LineTo(new Vector2(c.x - arm, c.y));
            p.LineTo(new Vector2(c.x - inner, c.y - inner));
            p.ClosePath();
            p.Fill();
        }
    }
}
