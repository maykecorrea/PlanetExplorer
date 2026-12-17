using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aba CLÃ (Organização Galáctica AAA) integrada diretamente na 3ª aba da Ficha do Personagem
    /// (<see cref="SplitCharacterModalPanel"/>), substituindo a antiga aba de Itens/Poções.
    ///
    /// - Artes e molduras exclusivas em <c>Resources/Textures/UI/Clans/</c> + <c>Textures/UI/Tabs/tab_clan_icon.png</c>;
    /// - Folha de estilos dedicada <c>Resources/UI/ClanOrganizationTab.uss</c> com molduras 9-slice metálicas,
    ///   santuário cósmico de fundo, medalhão heráldico octogonal e hierarquia tipográfica AAA;
    /// - 100% conectado ao <see cref="OnlineSocialService"/> (Explorar/Buscar, Fundar Clã com prévia ao vivo,
    ///   Convites, Mural MOTD, Cofre &amp; Doações, Benefícios Passivos, Membros/Patentes, Conflito de Facções,
    ///   Setores Disputados, Guerras de Clã, Ranking Galáctico e Gestão do Estandarte).
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string ClanTabIconResource = "Textures/UI/Tabs/tab_clan_icon";
        public const string ClanStylesheetResource = "UI/ClanOrganizationTab";
        public const string ClanBackdropResource = "Textures/UI/Clans/bg_clan_citadel_sanctuary";
        public const string ClanWarRoomBackdropResource = "Textures/UI/Clans/bg_clan_war_room";
        public const string ClanHallOfLegendsBackdropResource = "Textures/UI/Clans/bg_clan_hall_of_legends";
        public const string ClanChancellorVaultBackdropResource = "Textures/UI/Clans/bg_clan_chancellor_vault";
        public const string ClanMedallionFrameResource = "Textures/UI/Clans/frame_clan_crest_medallion";
        public const string ClanBannerHeaderFrameResource = "Textures/UI/Clans/frame_clan_banner_header";
        public const string ClanOrnateCardFrameResource = "Textures/UI/Clans/frame_clan_card_ornate";
        public const string ClanActiveTabFrameResource = "Textures/UI/Clans/frame_clan_tab_active";
        public const string ClanPodiumGoldFrameResource = "Textures/UI/Clans/frame_clan_podium_gold";

        private enum ClanTabNoClanSection { Browse = 0, Create = 1, Invites = 2, Factions = 3, Ranking = 4 }
        private enum ClanTabInClanSection { Overview = 0, Members = 1, FactionWar = 2, Ranking = 3, Manage = 4 }

        private OnlineSocialService _clanTabService;
        private bool _clanTabEventsHooked;
        private bool _clanTabInitialRefreshSent;

        private ClanTabNoClanSection _clanNoClanSection = ClanTabNoClanSection.Browse;
        private ClanTabInClanSection _clanInClanSection = ClanTabInClanSection.Overview;

        // Estado persistente dos formulários da aba Clã
        private string _clanSearchQuery = "";
        private string _clanBrowseFactionFilter = "";
        private string _clanRankFactionFilter = "";
        private string _clanCreateName = "";
        private string _clanCreateTag = "";
        private string _clanCreateDesc = "";
        private string _clanCreateEmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        private string _clanCreateAccentHex = OnlineChatAndClanRules.BannerAccentPalette[0];
        private string _clanCreateFactionId = FactionConflictRules.DefaultFactionId;
        private ClanRecruitmentMode _clanCreateMode = ClanRecruitmentMode.Open;

        private string _clanEditDesc = "";
        private string _clanEditMotd = "";
        private string _clanEditEmblemId = OnlineChatAndClanRules.DefaultEmblemId;
        private string _clanEditAccentHex = OnlineChatAndClanRules.BannerAccentPalette[0];
        private string _clanEditFactionId = FactionConflictRules.DefaultFactionId;
        private ClanRecruitmentMode _clanEditMode = ClanRecruitmentMode.Open;
        private string _clanEditSyncedClanId = "";

        private string _clanInviteTarget = "";
        private string _clanWarTargetId = "";
        private int _clanWarWager;
        private bool _clanConfirmLeaveArmed;
        private bool _clanConfirmDisbandArmed;

        // Referências vivas do container, fundo contextual e toast da aba Clã
        private VisualElement _clanTabRoot;
        private VisualElement _clanTabBackdropEl;
        private VisualElement _clanTabShell;
        private Label _clanTabToastLabel;
        private float _clanTabToastHideAt;

        private static readonly Dictionary<string, Texture2D> ClanTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private bool ClanIsPt => LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

        private static Texture2D LoadClanArt(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (ClanTexCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            ClanTexCache[resourcePath] = tex;
            return tex;
        }

        private static Color ParseClanHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }

        private OnlineSocialService EnsureClanTabService()
        {
            var svc = _clanTabService ?? OnlineSocialService.Instance;
            var session = ResolveSession();
            if (session != null) svc.BindSession(session);

            if (_clanTabService != svc)
            {
                UnhookClanTabService();
                _clanTabService = svc;
            }
            if (!_clanTabEventsHooked && _clanTabService != null)
            {
                _clanTabService.OnClanStateUpdated += HandleClanTabStateUpdated;
                _clanTabService.OnClanDirectoryUpdated += HandleClanTabDirectoryUpdated;
                _clanTabService.OnFactionConflictUpdated += HandleClanTabFactionUpdated;
                _clanTabService.OnClanWarsUpdated += HandleClanTabWarsUpdated;
                _clanTabService.OnClanLeaderboardUpdated += HandleClanTabLeaderboardUpdated;
                _clanTabService.OnClanActivityUpdated += HandleClanTabActivityUpdated;
                _clanTabService.OnStatusToast += HandleClanTabStatusToast;
                _clanTabEventsHooked = true;
            }
            return _clanTabService;
        }

        private void UnhookClanTabService()
        {
            if (_clanTabEventsHooked && _clanTabService != null)
            {
                _clanTabService.OnClanStateUpdated -= HandleClanTabStateUpdated;
                _clanTabService.OnClanDirectoryUpdated -= HandleClanTabDirectoryUpdated;
                _clanTabService.OnFactionConflictUpdated -= HandleClanTabFactionUpdated;
                _clanTabService.OnClanWarsUpdated -= HandleClanTabWarsUpdated;
                _clanTabService.OnClanLeaderboardUpdated -= HandleClanTabLeaderboardUpdated;
                _clanTabService.OnClanActivityUpdated -= HandleClanTabActivityUpdated;
                _clanTabService.OnStatusToast -= HandleClanTabStatusToast;
            }
            _clanTabEventsHooked = false;
        }

        private void HandleClanTabStateUpdated(ClanDetailState _) => RefreshClanTabIfVisible(avoidWhileTyping: false);
        private void HandleClanTabDirectoryUpdated(IReadOnlyList<ClanSummary> _)
        {
            bool inClan = _clanTabService != null && _clanTabService.CurrentClanState.InClan;
            if ((!inClan && _clanNoClanSection == ClanTabNoClanSection.Browse) || (inClan && _clanInClanSection == ClanTabInClanSection.FactionWar))
                RefreshClanTabIfVisible(avoidWhileTyping: true);
        }
        private void HandleClanTabFactionUpdated(FactionConflictOverview _) => RefreshClanTabIfVisible(avoidWhileTyping: true);
        private void HandleClanTabWarsUpdated(IReadOnlyList<ClanWarInfo> _) => RefreshClanTabIfVisible(avoidWhileTyping: true);
        private void HandleClanTabLeaderboardUpdated(IReadOnlyList<ClanSummary> _)
        {
            bool inClan = _clanTabService != null && _clanTabService.CurrentClanState.InClan;
            if ((!inClan && _clanNoClanSection == ClanTabNoClanSection.Ranking) || (inClan && _clanInClanSection == ClanTabInClanSection.Ranking))
                RefreshClanTabIfVisible(avoidWhileTyping: true);
        }
        private void HandleClanTabActivityUpdated(IReadOnlyList<ClanActivityEntry> _)
        {
            if (_clanTabService != null && _clanTabService.CurrentClanState.InClan && _clanInClanSection == ClanTabInClanSection.Overview)
                RefreshClanTabIfVisible(avoidWhileTyping: true);
        }

        private void HandleClanTabStatusToast(string msg, bool isError)
        {
            if (!IsOpen || _activeTab != CharacterModalTab.Clan || string.IsNullOrEmpty(msg)) return;
            ShowClanTabToast(msg, isError);
        }

        private void ShowClanTabToast(string msg, bool isError)
        {
            if (_clanTabToastLabel == null || string.IsNullOrEmpty(msg)) return;
            _clanTabToastLabel.text = msg;
            _clanTabToastLabel.EnableInClassList("pd-clantab-toast--error", isError);
            _clanTabToastLabel.style.display = DisplayStyle.Flex;
            _clanTabToastHideAt = Time.realtimeSinceStartup + 4.5f;
            _feedback?.ShowToast(msg, isError ? CombatFeedbackStyle.NormalDamage : CombatFeedbackStyle.AchievementToast, 2.2f);
        }

        private void TickClanTabVisuals()
        {
            if (_clanTabToastLabel != null && _clanTabToastHideAt > 0f && Time.realtimeSinceStartup >= _clanTabToastHideAt)
            {
                _clanTabToastHideAt = 0f;
                _clanTabToastLabel.style.display = DisplayStyle.None;
            }
        }

        private void RefreshClanTabIfVisible(bool avoidWhileTyping)
        {
            if (!IsOpen || _activeTab != CharacterModalTab.Clan || _clanTabShell == null) return;
            if (avoidWhileTyping && _clanTabRoot?.panel?.focusController?.focusedElement is TextField) return;
            RebuildClanTabShell();
        }

        private void BuildClanOrganizationView(VisualElement container)
        {
            var svc = EnsureClanTabService();

            var uss = Resources.Load<StyleSheet>(ClanStylesheetResource);
            if (uss != null && !container.styleSheets.Contains(uss))
                container.styleSheets.Add(uss);

            _clanTabRoot = new VisualElement { name = "clan_organization_root" };
            _clanTabRoot.AddToClassList("pd-clantab-root");

            // Fundo monumental do Santuário Cósmico dos Clãs + véu obsidiana (alternado dinamicamente por aba)
            var backdrop = new VisualElement { name = "clan_tab_backdrop", pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("pd-clantab-backdrop");
            _clanTabBackdropEl = backdrop;
            var bgTex = LoadClanArt(ClanBackdropResource);
            if (bgTex != null) backdrop.style.backgroundImage = new StyleBackground(bgTex);
            _clanTabRoot.Add(backdrop);

            var scrim = new VisualElement { name = "clan_tab_scrim", pickingMode = PickingMode.Ignore };
            scrim.AddToClassList("pd-clantab-scrim");
            _clanTabRoot.Add(scrim);

            _clanTabShell = new VisualElement { name = "clan_tab_shell" };
            _clanTabShell.AddToClassList("pd-clantab-shell");
            _clanTabRoot.Add(_clanTabShell);

            container.Add(_clanTabRoot);

            if (!_clanTabInitialRefreshSent && svc != null)
            {
                _clanTabInitialRefreshSent = true;
                svc.RefreshMyClan();
                svc.SearchClans(_clanSearchQuery, factionId: _clanBrowseFactionFilter);
                svc.RefreshFactionConflict();
                svc.RefreshClanWars();
                svc.RefreshClanLeaderboard(_clanRankFactionFilter);
                svc.RefreshClanActivity();
            }

            RebuildClanTabShell();
        }

        private void ApplyClanTabContextualBackdrop(bool inClan)
        {
            if (_clanTabBackdropEl == null) return;
            string bgRes = ClanBackdropResource;
            if (inClan)
            {
                switch (_clanInClanSection)
                {
                    case ClanTabInClanSection.FactionWar: bgRes = ClanWarRoomBackdropResource; break;
                    case ClanTabInClanSection.Members:
                    case ClanTabInClanSection.Ranking:    bgRes = ClanHallOfLegendsBackdropResource; break;
                    case ClanTabInClanSection.Manage:     bgRes = ClanChancellorVaultBackdropResource; break;
                    default:                              bgRes = ClanBackdropResource; break;
                }
            }
            else
            {
                switch (_clanNoClanSection)
                {
                    case ClanTabNoClanSection.Factions:   bgRes = ClanWarRoomBackdropResource; break;
                    case ClanTabNoClanSection.Ranking:    bgRes = ClanHallOfLegendsBackdropResource; break;
                    case ClanTabNoClanSection.Create:     bgRes = ClanChancellorVaultBackdropResource; break;
                    default:                              bgRes = ClanBackdropResource; break;
                }
            }
            var tex = LoadClanArt(bgRes) ?? LoadClanArt(ClanBackdropResource);
            if (tex != null) _clanTabBackdropEl.style.backgroundImage = new StyleBackground(tex);
        }

        private void RebuildClanTabShell()
        {
            if (_clanTabShell == null) return;
            _clanTabShell.Clear();

            var svc = EnsureClanTabService();
            var state = svc.CurrentClanState ?? new ClanDetailState();
            bool inClan = state.InClan && state.Clan != null;

            ApplyClanTabContextualBackdrop(inClan);

            if (inClan && !string.Equals(_clanEditSyncedClanId, state.Clan.ClanId, StringComparison.Ordinal))
            {
                _clanEditSyncedClanId = state.Clan.ClanId ?? "";
                _clanEditDesc = state.Clan.Description ?? "";
                _clanEditMotd = state.Clan.Motd ?? "";
                _clanEditEmblemId = string.IsNullOrEmpty(state.Clan.EmblemId) ? OnlineChatAndClanRules.DefaultEmblemId : state.Clan.EmblemId;
                _clanEditAccentHex = string.IsNullOrEmpty(state.Clan.AccentHex) ? OnlineChatAndClanRules.BannerAccentPalette[0] : state.Clan.AccentHex;
                _clanEditFactionId = FactionConflictRules.NormalizeFactionId(state.Clan.FactionId);
                _clanEditMode = state.Clan.RecruitmentMode;
            }

            // 1) Cabeçalho Monumental do Clã (com Medalhão Heráldico + Moldura Metálica 9-Slice)
            _clanTabShell.Add(BuildClanHeroBanner(svc, state, inClan));

            // 2) Barra de Sub-Navegação Exclusiva
            _clanTabShell.Add(BuildClanSubNavigation(svc, state, inClan));

            // 3) Faixa de Feedback / Toast inline
            _clanTabToastLabel = new Label("") { name = "clan_tab_toast" };
            _clanTabToastLabel.AddToClassList("pd-clantab-toast");
            _clanTabShell.Add(_clanTabToastLabel);

            // 4) Área rolável da sub-seção ativa
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "clan_tab_content_scroll" };
            scroll.AddToClassList("pd-clantab-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _clanTabShell.Add(scroll);

            if (inClan)
            {
                switch (_clanInClanSection)
                {
                    case ClanTabInClanSection.Members:
                        BuildInClanMembersSection(scroll, svc, state);
                        break;
                    case ClanTabInClanSection.FactionWar:
                        BuildFactionAndWarSection(scroll, svc, state, inClan: true);
                        break;
                    case ClanTabInClanSection.Ranking:
                        BuildRankingSection(scroll, svc, state);
                        break;
                    case ClanTabInClanSection.Manage:
                        BuildInClanManageSection(scroll, svc, state);
                        break;
                    default:
                        BuildInClanOverviewSection(scroll, svc, state);
                        break;
                }
            }
            else
            {
                switch (_clanNoClanSection)
                {
                    case ClanTabNoClanSection.Create:
                        BuildCreateClanSection(scroll, svc);
                        break;
                    case ClanTabNoClanSection.Invites:
                        BuildInvitesSection(scroll, svc, state);
                        break;
                    case ClanTabNoClanSection.Factions:
                        BuildFactionAndWarSection(scroll, svc, state, inClan: false);
                        break;
                    case ClanTabNoClanSection.Ranking:
                        BuildRankingSection(scroll, svc, state);
                        break;
                    default:
                        BuildBrowseClansSection(scroll, svc);
                        break;
                }
            }
        }

        // =====================================================================
        // 1. CABEÇALHO MONUMENTAL + MEDALHÃO HERÁLDICO + SUB-NAVEGAÇÃO
        // =====================================================================
        private VisualElement BuildClanHeroBanner(OnlineSocialService svc, ClanDetailState state, bool inClan)
        {
            bool pt = ClanIsPt;
            var banner = new VisualElement { name = "clan_hero_banner" };
            banner.AddToClassList("pd-clantab-hero-banner");
            ApplyOrnateCardFrame(banner);

            var left = new VisualElement();
            left.AddToClassList("pd-clantab-hero-left");

            // Medalhão octogonal com Brasão do Clã (ou ícone da Ordem quando sem clã)
            string crestPath = inClan
                ? OnlineChatAndClanRules.GetEmblemResourcePath(state.Clan.EmblemId)
                : ClanTabIconResource;
            left.Add(BuildClanMedallionElement(crestPath, sizePx: 96f));

            var meta = new VisualElement();
            meta.AddToClassList("pd-clantab-hero-meta");

            var eyebrowRow = new VisualElement();
            eyebrowRow.AddToClassList("pd-clantab-eyebrow-row");
            var gem = new VisualElement { pickingMode = PickingMode.Ignore };
            gem.AddToClassList("pd-clantab-eyebrow-gem");
            var seasonTitle = svc.CurrentFactionOverview?.Season?.Title ?? (pt ? "Temporada I — Guerra do Éter" : "Season I — Aether War");
            var eyebrow = new Label(inClan
                ? (pt ? $"QUARTEL-GENERAL DO CLÃ · {seasonTitle.ToUpperInvariant()}" : $"CLAN HEADQUARTERS · {seasonTitle.ToUpperInvariant()}")
                : (pt ? $"ORGANIZAÇÃO GALÁCTICA DE CLÃS · {seasonTitle.ToUpperInvariant()}" : $"GALACTIC CLAN ORGANIZATION · {seasonTitle.ToUpperInvariant()}"));
            eyebrow.AddToClassList("pd-clantab-eyebrow");
            eyebrowRow.Add(gem);
            eyebrowRow.Add(eyebrow);
            meta.Add(eyebrowRow);

            var titleRow = new VisualElement();
            titleRow.AddToClassList("pd-clantab-title-row");

            if (inClan)
            {
                var clan = state.Clan;
                Color accent = ParseClanHex(clan.AccentHex, new Color(0.22f, 0.91f, 1f, 1f));
                var tagLbl = new Label($"[{clan.Tag}]");
                tagLbl.AddToClassList("pd-clantab-tag-pill");
                tagLbl.style.backgroundColor = accent;
                titleRow.Add(tagLbl);

                var nameLbl = new Label(clan.Name);
                nameLbl.AddToClassList("pd-clantab-title");
                titleRow.Add(nameLbl);

                titleRow.Add(BuildRolePill(state.MyRole, pt));

                var fac = FactionConflictRules.GetFaction(clan.FactionId);
                var facPill = new Label($"◈ {(pt ? fac.NamePt : fac.NameEn)}");
                facPill.AddToClassList("pd-clantab-role-pill");
                Color facCol = ParseClanHex(fac.AccentHex, CosmicTheme.Cyan);
                facPill.style.color = Color.Lerp(facCol, Color.white, 0.45f);
                facPill.style.borderTopColor = facPill.style.borderBottomColor = facPill.style.borderLeftColor = facPill.style.borderRightColor = facCol;
                facPill.style.backgroundColor = new Color(facCol.r * 0.20f, facCol.g * 0.20f, facCol.b * 0.20f, 0.85f);
                titleRow.Add(facPill);
                meta.Add(titleRow);

                // Barra de Nível & XP do Clã
                float progress01 = OnlineChatAndClanRules.ComputeLevelProgress01(clan.Level, clan.Xp);
                var xpRow = new VisualElement();
                xpRow.AddToClassList("pd-clantab-xp-row");
                var track = new VisualElement();
                track.AddToClassList("pd-clantab-xp-track");
                var fill = new VisualElement();
                fill.AddToClassList("pd-clantab-xp-fill");
                fill.style.width = Length.Percent(Mathf.Clamp(progress01 * 100f, 3f, 100f));
                fill.style.backgroundColor = accent;
                track.Add(fill);
                var xpLbl = new Label(pt
                    ? $"NÍVEL {clan.Level} · {clan.Xp:N0} / {Math.Max(clan.NextLevelXp, OnlineChatAndClanRules.XpRequiredForNextLevel(clan.Level)):N0} XP"
                    : $"LEVEL {clan.Level} · {clan.Xp:N0} / {Math.Max(clan.NextLevelXp, OnlineChatAndClanRules.XpRequiredForNextLevel(clan.Level)):N0} XP");
                xpLbl.AddToClassList("pd-clantab-xp-text");
                xpRow.Add(track);
                xpRow.Add(xpLbl);
                meta.Add(xpRow);

                // Chips de telemetria
                var metrics = new VisualElement();
                metrics.AddToClassList("pd-clantab-metrics-row");
                metrics.Add(BuildMetricChip(pt ? "MEMBROS" : "MEMBERS", $"{clan.MemberCount}/{clan.MaxMembers}", "pd-clantab-metric-val--cyan"));
                metrics.Add(BuildMetricChip("ONLINE", clan.OnlineCount.ToString(), "pd-clantab-metric-val--emerald"));
                metrics.Add(BuildMetricChip(pt ? "COFRE" : "TREASURY", $"{clan.TreasurySovereigns:N0} SOB", "pd-clantab-metric-val--gold"));
                metrics.Add(BuildMetricChip(pt ? "SETORES" : "SECTORS", clan.TerritoriesHeld.ToString(), "pd-clantab-metric-val--cyan"));
                metrics.Add(BuildMetricChip(pt ? "GUERRAS" : "WARS", $"{clan.WarWins}V / {clan.WarLosses}D", "pd-clantab-metric-val--gold"));
                meta.Add(metrics);
            }
            else
            {
                var titleLbl = new Label(pt ? "CENTRAL DE CLÃS & ALIANÇAS ESTELARES" : "GALACTIC CLAN & ALLIANCE HUB");
                titleLbl.AddToClassList("pd-clantab-title");
                titleRow.Add(titleLbl);
                meta.Add(titleRow);

                var sub = new Label(pt
                    ? "Alie-se a uma ordem existente ou funde seu próprio Clã com brasão exclusivo, cofre compartilhado, bônus permanentes de EXP/SOB/Forja e guerras territoriais."
                    : "Join an existing order or found your own Clan with custom crest, shared treasury, permanent EXP/SOB/Forge perks, and territory wars.");
                sub.AddToClassList("pd-clantab-subtitle");
                meta.Add(sub);

                var metrics = new VisualElement();
                metrics.AddToClassList("pd-clantab-metrics-row");
                int gold = _inventory != null ? _inventory.Gold : (ResolveSession()?.Inventory?.Gold ?? 0);
                metrics.Add(BuildMetricChip(pt ? "CLÃS ATIVOS" : "ACTIVE CLANS", svc.BrowsedClans.Count.ToString(), "pd-clantab-metric-val--cyan"));
                metrics.Add(BuildMetricChip(pt ? "CONVITES" : "INVITES", (state.MyPendingInvites?.Count ?? 0).ToString(), "pd-clantab-metric-val--gold"));
                metrics.Add(BuildMetricChip(pt ? "SEUS SOB" : "YOUR SOB", $"{gold:N0} SOB", "pd-clantab-metric-val--gold"));
                metrics.Add(BuildMetricChip(pt ? "CUSTO FUNDAÇÃO" : "FOUNDING COST", $"{OnlineChatAndClanRules.ClanCreationCostSovereigns:N0} SOB", "pd-clantab-metric-val--emerald"));
                meta.Add(metrics);
            }

            left.Add(meta);
            banner.Add(left);

            // Direita: selo Online/Local + ações rápidas (incluindo expansão para Quartel-General Full-Screen)
            var right = new VisualElement();
            right.AddToClassList("pd-clantab-hero-actions");

            var conn = new Label(svc.IsOnlineConnected
                ? (pt ? $"• REDE ONLINE ({Math.Max(1, state.GlobalOnlineCount)})" : $"• ONLINE ({Math.Max(1, state.GlobalOnlineCount)})")
                : (pt ? "◆ MODO LOCAL PERSISTIDO" : "◆ PERSISTED LOCAL MODE"));
            conn.AddToClassList("pd-clantab-status-badge");
            if (!svc.IsOnlineConnected) conn.AddToClassList("pd-clantab-status-badge--local");
            right.Add(conn);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("pd-clantab-hero-btn-row");

            var fullScreenBtn = MakeClanBtn(pt ? "✦ TELA CHEIA" : "✦ FULLSCREEN", "pd-clantab-btn--gold", () =>
            {
                var sess = ResolveSession();
                Close();
                ClanManagementModalPanel.EnsureInstance(svc).Open(sess, () =>
                {
                    var chatOverlay = GlobalOnlineChatOverlay.EnsureActive(sess, svc);
                    chatOverlay?.SwitchToChannel(OnlineChatChannel.Clan, expandIfCollapsed: true);
                });
            });
            btnRow.Add(fullScreenBtn);

            if (inClan)
            {
                var chatBtn = MakeClanBtn(pt ? "◆ CHAT DO CLÃ" : "◆ CLAN CHAT", "", () =>
                {
                    var chatOverlay = GlobalOnlineChatOverlay.EnsureActive(ResolveSession(), svc);
                    chatOverlay?.SwitchToChannel(OnlineChatChannel.Clan, expandIfCollapsed: true);
                    ShowClanTabToast(pt ? "Chat do Clã aberto no dock global!" : "Clan Chat opened on the global dock!", false);
                });
                btnRow.Add(chatBtn);
            }
            var refreshBtn = MakeClanBtn(pt ? "✦ ATUALIZAR" : "✦ REFRESH", "", () =>
            {
                svc.RefreshMyClan();
                svc.SearchClans(_clanSearchQuery, factionId: _clanBrowseFactionFilter);
                svc.RefreshFactionConflict();
                svc.RefreshClanWars();
                svc.RefreshClanLeaderboard(_clanRankFactionFilter);
                svc.RefreshClanActivity();
                RebuildClanTabShell();
                ShowClanTabToast(pt ? "Dados da Organização do Clã atualizados." : "Clan Organization data refreshed.", false);
            });
            btnRow.Add(refreshBtn);
            right.Add(btnRow);
            banner.Add(right);

            return banner;
        }

        private VisualElement BuildClanSubNavigation(OnlineSocialService svc, ClanDetailState state, bool inClan)
        {
            bool pt = ClanIsPt;
            var nav = new VisualElement { name = "clan_subnav_bar" };
            nav.AddToClassList("pd-clantab-subnav");

            var tabs = new VisualElement();
            tabs.AddToClassList("pd-clantab-subnav-tabs");

            if (inClan)
            {
                int reqCount = state.PendingRequests?.Count ?? 0;
                string membersLabel = reqCount > 0
                    ? (pt ? $"◆ MEMBROS ({state.Members.Count}) · +{reqCount}" : $"◆ MEMBERS ({state.Members.Count}) · +{reqCount}")
                    : (pt ? $"◆ MEMBROS ({state.Members.Count})" : $"◆ MEMBERS ({state.Members.Count})");

                tabs.Add(MakeSubTab(pt ? "✦ PAINEL & COFRE" : "✦ HQ & TREASURY", _clanInClanSection == ClanTabInClanSection.Overview, () => { _clanInClanSection = ClanTabInClanSection.Overview; RebuildClanTabShell(); }));
                tabs.Add(MakeSubTab(membersLabel, _clanInClanSection == ClanTabInClanSection.Members, () => { _clanInClanSection = ClanTabInClanSection.Members; RebuildClanTabShell(); }));
                tabs.Add(MakeSubTab(pt ? "◈ FACÇÕES & GUERRAS" : "◈ FACTIONS & WARS", _clanInClanSection == ClanTabInClanSection.FactionWar, () => { _clanInClanSection = ClanTabInClanSection.FactionWar; RebuildClanTabShell(); }));
                tabs.Add(MakeSubTab(pt ? "★ RANKING GALÁCTICO" : "★ LEADERBOARD", _clanInClanSection == ClanTabInClanSection.Ranking, () => { _clanInClanSection = ClanTabInClanSection.Ranking; RebuildClanTabShell(); }));
                tabs.Add(MakeSubTab(pt ? "◆ GESTÃO & ESTANDARTE" : "◆ MANAGE & BANNER", _clanInClanSection == ClanTabInClanSection.Manage, () => { _clanInClanSection = ClanTabInClanSection.Manage; RebuildClanTabShell(); }));
            }
            else
            {
                int invCount = state.MyPendingInvites?.Count ?? 0;
                tabs.Add(MakeSubTab(pt ? "✦ EXPLORAR CLÃS" : "✦ BROWSE CLANS", _clanNoClanSection == ClanTabNoClanSection.Browse, () => { _clanNoClanSection = ClanTabNoClanSection.Browse; RebuildClanTabShell(); }));
                tabs.Add(MakeSubTab(pt ? "★ FUNDAR CLÃ" : "★ FOUND CLAN", _clanNoClanSection == ClanTabNoClanSection.Create, () => { _clanNoClanSection = ClanTabNoClanSection.Create; RebuildClanTabShell(); }));
                tabs.Add(MakeSubTab(pt ? $"◆ CONVITES ({invCount})" : $"◆ INVITES ({invCount})", _clanNoClanSection == ClanTabNoClanSection.Invites, () => { _clanNoClanSection = ClanTabNoClanSection.Invites; RebuildClanTabShell(); }));
                tabs.Add(MakeSubTab(pt ? "◈ FACÇÕES GALÁCTICAS" : "◈ FACTIONS", _clanNoClanSection == ClanTabNoClanSection.Factions, () => { _clanNoClanSection = ClanTabNoClanSection.Factions; RebuildClanTabShell(); }));
                tabs.Add(MakeSubTab(pt ? "★ RANKING GALÁCTICO" : "★ LEADERBOARD", _clanNoClanSection == ClanTabNoClanSection.Ranking, () => { _clanNoClanSection = ClanTabNoClanSection.Ranking; RebuildClanTabShell(); }));
            }

            nav.Add(tabs);
            return nav;
        }

        // =====================================================================
        // 2. VISÃO COM CLÃ — PAINEL & COFRE + BENEFÍCIOS + ATIVIDADES
        // =====================================================================
        private void BuildInClanOverviewSection(VisualElement host, OnlineSocialService svc, ClanDetailState state)
        {
            bool pt = ClanIsPt;
            var clan = state.Clan;
            var split = new VisualElement();
            split.AddToClassList("pd-clantab-two-col");

            var left = new VisualElement();
            left.AddToClassList("pd-clantab-col-left");
            var right = new VisualElement();
            right.AddToClassList("pd-clantab-col-right");

            // Mural & Manifesto
            var motdCard = CreateOrnateClanCard(pt ? "✦ MURAL DO CLÃ & MANIFESTO" : "✦ CLAN MOTD & MANIFESTO", OnlineChatAndClanRules.GetRecruitmentLabel(clan.RecruitmentMode, pt).ToUpperInvariant());
            var motdBox = new VisualElement();
            motdBox.AddToClassList("pd-clantab-motd-box");
            string motdText = string.IsNullOrWhiteSpace(clan.Motd)
                ? (pt ? "\"Nenhum aviso fixado pelo Líder. Defina uma diretriz em Gestão & Estandarte.\"" : "\"No message of the day pinned yet. Set one under Manage & Banner.\"")
                : $"\"{clan.Motd}\"";
            var motdLbl = new Label(motdText);
            motdLbl.AddToClassList("pd-clantab-motd-text");
            motdBox.Add(motdLbl);
            motdCard.Add(motdBox);

            if (!string.IsNullOrWhiteSpace(clan.Description))
            {
                var descLbl = new Label(clan.Description);
                descLbl.AddToClassList("pd-clantab-body-text");
                motdCard.Add(descLbl);
            }
            left.Add(motdCard);

            // Cofre & Doações (card destaque ouro imperial)
            var vaultCard = CreateOrnateClanCard(pt ? "◈ COFRE IMPERIAL & DOAÇÕES" : "◈ IMPERIAL TREASURY & DONATIONS", $"{clan.TreasurySovereigns:N0} SOB", featuredGold: true);
            int playerGold = _inventory != null ? _inventory.Gold : (ResolveSession()?.Inventory?.Gold ?? 0);
            var vaultInfo = new Label(pt
                ? $"Seus Soberanos disponíveis: {playerGold:N0} SOB · Cada doação financia Guerras de Clã e gera +XP para evoluir o nível e liberar bônus permanentes."
                : $"Your available Sovereigns: {playerGold:N0} SOB · Donations fund Clan Wars and award Clan XP to unlock permanent perks.");
            vaultInfo.AddToClassList("pd-clantab-body-text");
            vaultCard.Add(vaultInfo);

            var donateRow = new VisualElement();
            donateRow.AddToClassList("pd-clantab-row");
            int[] amounts = { 100, 500, 1000, 5000 };
            for (int i = 0; i < amounts.Length; i++)
            {
                int amt = amounts[i];
                donateRow.Add(MakeClanBtn($"+{amt:N0} SOB", amt >= 1000 ? "pd-clantab-btn--gold" : "", () =>
                {
                    svc.DonateToClan(amt, (ok, msg) =>
                    {
                        ShowClanTabToast(msg, !ok);
                        if (ok)
                        {
                            RefreshHeaderResourceIndicators();
                            RebuildClanTabShell();
                        }
                    });
                }));
            }
            vaultCard.Add(donateRow);
            left.Add(vaultCard);

            // Registro Recente de Atividades
            var logCard = CreateOrnateClanCard(pt ? "▸ CRÔNICA DE ATIVIDADES" : "▸ RECENT ACTIVITY LOG", $"{svc.ClanActivityLog.Count}");
            if (svc.ClanActivityLog.Count == 0)
            {
                var emptyLog = new Label(pt ? "Nenhuma atividade registrada nesta temporada ainda." : "No clan activity recorded yet this season.");
                emptyLog.AddToClassList("pd-clantab-muted-text");
                logCard.Add(emptyLog);
            }
            else
            {
                int maxShow = Math.Min(8, svc.ClanActivityLog.Count);
                for (int i = 0; i < maxShow; i++)
                {
                    var entry = svc.ClanActivityLog[i];
                    var row = new VisualElement();
                    row.AddToClassList("pd-clantab-list-item");
                    var sumLbl = new Label($"{entry.ActorName}: {entry.Summary}");
                    sumLbl.AddToClassList("pd-clantab-body-text");
                    sumLbl.style.marginBottom = 0;
                    sumLbl.style.flexGrow = 1;
                    sumLbl.style.flexShrink = 1;
                    var timeLbl = new Label(OnlineChatAndClanRules.FormatTimestampHm(entry.CreatedAtUtc));
                    timeLbl.AddToClassList("pd-clantab-muted-text");
                    timeLbl.style.marginLeft = 8;
                    timeLbl.style.flexShrink = 0;
                    row.Add(sumLbl);
                    row.Add(timeLbl);
                    logCard.Add(row);
                }
            }
            left.Add(logCard);

            // Direita: Benefícios Passivos do Clã (5 patamares oficiais)
            var perksCard = CreateOrnateClanCard(pt ? "★ BENEFÍCIOS PERMANENTES DO CLÃ" : "★ PERMANENT CLAN PERKS", $"NV. {clan.Level}/{OnlineChatAndClanRules.MaxClanLevel}");
            var perks = OnlineChatAndClanRules.ClanPerks;
            for (int i = 0; i < perks.Length; i++)
            {
                var p = perks[i];
                bool unlocked = clan.Level >= p.RequiredLevel;
                var row = new VisualElement();
                row.AddToClassList("pd-clantab-perk-row");
                if (unlocked) row.AddToClassList("pd-clantab-perk-row--unlocked");

                var txtCol = new VisualElement();
                txtCol.style.flexDirection = FlexDirection.Column;
                txtCol.style.flexGrow = 1;
                txtCol.style.flexShrink = 1;
                txtCol.style.minWidth = 0;

                var pTitle = new Label($"{(unlocked ? "✓ " : "◇ ")}{(pt ? p.TitlePt : p.TitleEn)}  (Nv.{p.RequiredLevel})");
                pTitle.style.fontSize = 12.5f;
                pTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                pTitle.style.color = unlocked ? new Color(1f, 0.92f, 0.68f, 1f) : new Color(0.68f, 0.76f, 0.86f, 0.90f);
                var pDesc = new Label(pt ? p.DescriptionPt : p.DescriptionEn);
                pDesc.AddToClassList("pd-clantab-muted-text");
                txtCol.Add(pTitle);
                txtCol.Add(pDesc);

                var badge = new Label(p.BonusBadge);
                badge.AddToClassList("pd-clantab-perk-badge");
                if (unlocked) badge.AddToClassList("pd-clantab-perk-badge--unlocked");

                row.Add(txtCol);
                row.Add(badge);
                perksCard.Add(row);
            }
            right.Add(perksCard);

            split.Add(left);
            split.Add(right);
            host.Add(split);
        }

        // =====================================================================
        // 3. VISÃO COM CLÃ — MEMBROS, CONVITE & SOLICITAÇÕES PENDENTES
        // =====================================================================
        private void BuildInClanMembersSection(VisualElement host, OnlineSocialService svc, ClanDetailState state)
        {
            bool pt = ClanIsPt;
            bool canInvite = OnlineChatAndClanRules.CanInvite(state.MyRole);
            bool canApprove = OnlineChatAndClanRules.CanApproveRequests(state.MyRole);
            bool canManageRoles = OnlineChatAndClanRules.CanManageRoles(state.MyRole);

            if (canInvite)
            {
                var invCard = CreateOrnateClanCard(pt ? "◆ CONVIDAR COMANDANTE PARA O CLÃ" : "◆ INVITE COMMANDER TO CLAN", OnlineChatAndClanRules.GetRoleLabel(state.MyRole, pt).ToUpperInvariant());
                var row = new VisualElement();
                row.AddToClassList("pd-clantab-row");
                var input = new TextField { value = _clanInviteTarget };
                input.AddToClassList("pd-clantab-input");
                input.style.flexGrow = 1;
                input.style.minWidth = 220;
                input.style.marginRight = 8;
                input.style.marginBottom = 0;
                input.RegisterValueChangedCallback(e => _clanInviteTarget = e.newValue ?? "");
                row.Add(input);
                row.Add(MakeClanBtn(pt ? "ENVIAR CONVITE" : "SEND INVITE", "pd-clantab-btn--gold", () =>
                {
                    svc.InvitePlayer(_clanInviteTarget, (ok, msg) =>
                    {
                        ShowClanTabToast(msg, !ok);
                        if (ok) { _clanInviteTarget = ""; RebuildClanTabShell(); }
                    });
                }));
                invCard.Add(row);
                host.Add(invCard);
            }

            if (canApprove && state.PendingRequests != null && state.PendingRequests.Count > 0)
            {
                var reqCard = CreateOrnateClanCard(pt ? "✦ SOLICITAÇÕES DE ENTRADA PENDENTES" : "✦ PENDING JOIN REQUESTS", $"{state.PendingRequests.Count}");
                for (int i = 0; i < state.PendingRequests.Count; i++)
                {
                    var req = state.PendingRequests[i];
                    long reqId = req.RequestId;
                    var row = new VisualElement();
                    row.AddToClassList("pd-clantab-list-item");

                    var info = new Label($"{req.HeroName} (@{req.Username}) · Nv.{req.HeroLevel}  {(string.IsNullOrWhiteSpace(req.Note) ? "" : $"— \"{req.Note}\"")}");
                    info.AddToClassList("pd-clantab-body-text");
                    info.style.marginBottom = 0;
                    info.style.flexGrow = 1;
                    row.Add(info);

                    var act = new VisualElement();
                    act.AddToClassList("pd-clantab-row");
                    act.Add(MakeClanBtn(pt ? "✓ APROVAR" : "✓ APPROVE", "pd-clantab-btn--emerald pd-clantab-btn--small", () =>
                        svc.RespondJoinRequest(reqId, true, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                    act.Add(MakeClanBtn(pt ? "✕ RECUSAR" : "✕ DECLINE", "pd-clantab-btn--danger pd-clantab-btn--small", () =>
                        svc.RespondJoinRequest(reqId, false, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                    row.Add(act);
                    reqCard.Add(row);
                }
                host.Add(reqCard);
            }

            // Roster completo
            var rosterCard = CreateOrnateClanCard(
                pt ? "✦ ELENCO E HIERARQUIA DO CLÃ" : "✦ CLAN ROSTER & HIERARCHY",
                $"{state.Members.Count}/{state.Clan.MaxMembers}");

            for (int i = 0; i < state.Members.Count; i++)
            {
                var m = state.Members[i];
                bool isMe = string.Equals(m.AccountId, svc.CurrentAccountId, StringComparison.OrdinalIgnoreCase);
                var row = new VisualElement();
                row.AddToClassList("pd-clantab-list-item");
                if (isMe) row.AddToClassList("pd-clantab-list-item--highlight");

                var leftCol = new VisualElement();
                leftCol.style.flexDirection = FlexDirection.Row;
                leftCol.style.alignItems = Align.Center;
                leftCol.style.flexGrow = 1;
                leftCol.style.minWidth = 0;

                var dot = new VisualElement();
                dot.AddToClassList("pd-clantab-online-dot");
                if (m.IsOnline) dot.AddToClassList("pd-clantab-online-dot--on");
                leftCol.Add(dot);

                var textCol = new VisualElement();
                textCol.style.flexDirection = FlexDirection.Column;
                textCol.style.flexGrow = 1;
                textCol.style.minWidth = 0;

                var topLine = new VisualElement();
                topLine.AddToClassList("pd-clantab-row");
                var nm = new Label($"{m.HeroName}  (@{m.Username}){(isMe ? (pt ? " · VOCÊ" : " · YOU") : "")}");
                nm.style.fontSize = 13f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = isMe ? new Color(1f, 0.94f, 0.72f, 1f) : new Color(0.92f, 0.96f, 1f, 1f);
                nm.style.marginRight = 8;
                topLine.Add(nm);
                topLine.Add(BuildRolePill(m.Role, pt));
                textCol.Add(topLine);

                var subLine = new Label(pt
                    ? $"Nv.{m.HeroLevel} · Poder {m.PowerScore:N0} · Doou {m.DonatedSovereigns:N0} SOB · +{m.ContributionXp:N0} XP · {m.LocationLabel}"
                    : $"Lv.{m.HeroLevel} · Power {m.PowerScore:N0} · Donated {m.DonatedSovereigns:N0} SOB · +{m.ContributionXp:N0} XP · {m.LocationLabel}");
                subLine.AddToClassList("pd-clantab-muted-text");
                textCol.Add(subLine);

                leftCol.Add(textCol);
                row.Add(leftCol);

                if (!isMe)
                {
                    string accId = m.AccountId;
                    var actions = new VisualElement();
                    actions.AddToClassList("pd-clantab-row");
                    if (canManageRoles && m.Role < ClanRole.Officer)
                    {
                        var nextRole = m.Role == ClanRole.Member ? ClanRole.Veteran : ClanRole.Officer;
                        actions.Add(MakeClanBtn("▸ " + OnlineChatAndClanRules.GetRoleLabel(nextRole, pt), "pd-clantab-btn--small", () =>
                            svc.SetMemberRole(accId, nextRole, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                    }
                    if (canManageRoles && m.Role > ClanRole.Member && m.Role < ClanRole.Leader)
                    {
                        var prevRole = m.Role == ClanRole.Officer ? ClanRole.Veteran : ClanRole.Member;
                        actions.Add(MakeClanBtn("▼ " + OnlineChatAndClanRules.GetRoleLabel(prevRole, pt), "pd-clantab-btn--small", () =>
                            svc.SetMemberRole(accId, prevRole, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                    }
                    if (canManageRoles && m.Role != ClanRole.Leader)
                    {
                        actions.Add(MakeClanBtn(pt ? "★ LÍDER" : "★ LEADER", "pd-clantab-btn--gold pd-clantab-btn--small", () =>
                            svc.SetMemberRole(accId, ClanRole.Leader, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                    }
                    if (OnlineChatAndClanRules.CanKick(state.MyRole, m.Role))
                    {
                        actions.Add(MakeClanBtn(pt ? "✕ EXPULSAR" : "✕ KICK", "pd-clantab-btn--danger pd-clantab-btn--small", () =>
                            svc.KickMember(accId, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                    }
                    row.Add(actions);
                }

                rosterCard.Add(row);
            }
            host.Add(rosterCard);
        }

        // =====================================================================
        // 4. VISÃO SEM CLÃ — EXPLORAR DIRETÓRIO DE CLÃS
        // =====================================================================
        private void BuildBrowseClansSection(VisualElement host, OnlineSocialService svc)
        {
            bool pt = ClanIsPt;
            var filterCard = CreateOrnateClanCard(pt ? "✦ DIRETÓRIO GALÁCTICO DE CLÃS" : "✦ GALACTIC CLAN DIRECTORY", $"{svc.BrowsedClans.Count}");

            var searchRow = new VisualElement();
            searchRow.AddToClassList("pd-clantab-row");
            searchRow.style.marginBottom = 8;

            var searchField = new TextField { value = _clanSearchQuery };
            searchField.AddToClassList("pd-clantab-input");
            searchField.style.flexGrow = 1;
            searchField.style.minWidth = 220;
            searchField.style.marginRight = 8;
            searchField.style.marginBottom = 0;
            searchField.RegisterValueChangedCallback(e => _clanSearchQuery = e.newValue ?? "");
            searchRow.Add(searchField);
            searchRow.Add(MakeClanBtn(pt ? "BUSCAR" : "SEARCH", "pd-clantab-btn--gold", () =>
            {
                svc.SearchClans(_clanSearchQuery, _ => RebuildClanTabShell(), _clanBrowseFactionFilter);
            }));
            filterCard.Add(searchRow);

            // Filtro por Facção
            var facRow = new VisualElement();
            facRow.AddToClassList("pd-clantab-row");
            facRow.Add(MakeFilterChip(pt ? "TODAS AS FACÇÕES" : "ALL FACTIONS", string.IsNullOrEmpty(_clanBrowseFactionFilter), () =>
            {
                _clanBrowseFactionFilter = "";
                svc.SearchClans(_clanSearchQuery, _ => RebuildClanTabShell(), "");
            }));
            for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
            {
                var f = FactionConflictRules.Factions[i];
                string fid = f.FactionId;
                facRow.Add(MakeFilterChip(f.ShortTag + " · " + (pt ? f.NamePt : f.NameEn), string.Equals(_clanBrowseFactionFilter, fid, StringComparison.OrdinalIgnoreCase), () =>
                {
                    _clanBrowseFactionFilter = fid;
                    svc.SearchClans(_clanSearchQuery, _ => RebuildClanTabShell(), fid);
                }));
            }
            filterCard.Add(facRow);
            host.Add(filterCard);

            // Grade 2 colunas de cards de clãs
            var grid = new VisualElement();
            grid.AddToClassList("pd-clantab-dir-grid");

            if (svc.BrowsedClans.Count == 0)
            {
                var empty = CreateOrnateClanCard(pt ? "NENHUM CLÃ ENCONTRADO" : "NO CLANS FOUND", "0");
                var lbl = new Label(pt ? "Tente outro filtro ou funde sua própria ordem na aba FUNDAR CLÃ!" : "Try another filter or found your own order in the FOUND CLAN tab!");
                lbl.AddToClassList("pd-clantab-body-text");
                empty.Add(lbl);
                empty.Add(MakeClanBtn(pt ? "★ FUNDAR MEU CLÃ" : "★ FOUND MY CLAN", "pd-clantab-btn--gold", () => { _clanNoClanSection = ClanTabNoClanSection.Create; RebuildClanTabShell(); }));
                host.Add(empty);
                return;
            }

            for (int i = 0; i < svc.BrowsedClans.Count; i++)
            {
                var c = svc.BrowsedClans[i];
                string clanId = c.ClanId;
                var card = new VisualElement { name = "clan_dir_card_" + clanId };
                card.AddToClassList("pd-clantab-dir-card");
                ApplyOrnateCardFrame(card);

                var left = new VisualElement();
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                left.style.flexGrow = 1;
                left.style.flexShrink = 1;
                left.style.minWidth = 0;
                left.style.marginRight = 10;

                var crest = new VisualElement();
                crest.AddToClassList("pd-clantab-mini-crest");
                var crestTex = LoadClanArt(OnlineChatAndClanRules.GetEmblemResourcePath(c.EmblemId));
                if (crestTex != null) crest.style.backgroundImage = new StyleBackground(crestTex);
                left.Add(crest);

                var info = new VisualElement();
                info.style.flexDirection = FlexDirection.Column;
                info.style.flexGrow = 1;
                info.style.minWidth = 0;

                var head = new VisualElement();
                head.AddToClassList("pd-clantab-row");
                var tag = new Label($"[{c.Tag}]");
                tag.AddToClassList("pd-clantab-tag-pill");
                tag.style.fontSize = 10.5f;
                tag.style.backgroundColor = ParseClanHex(c.AccentHex, CosmicTheme.Gold);
                var nm = new Label(c.Name);
                nm.style.fontSize = 14f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = new Color(1f, 0.96f, 0.86f, 1f);
                head.Add(tag);
                head.Add(nm);
                info.Add(head);

                var fac = FactionConflictRules.GetFaction(c.FactionId);
                var meta = new Label($"Nv.{c.Level} · {c.MemberCount}/{c.MaxMembers} {(pt ? "membros" : "members")} · ◈ {(pt ? fac.NamePt : fac.NameEn)} · {OnlineChatAndClanRules.GetRecruitmentLabel(c.RecruitmentMode, pt)}");
                meta.AddToClassList("pd-clantab-muted-text");
                meta.style.marginTop = 2;
                info.Add(meta);

                if (!string.IsNullOrWhiteSpace(c.Description))
                {
                    var d = new Label(c.Description);
                    d.AddToClassList("pd-clantab-body-text");
                    d.style.marginTop = 3;
                    d.style.marginBottom = 0;
                    info.Add(d);
                }

                left.Add(info);
                card.Add(left);

                if (c.RecruitmentMode != ClanRecruitmentMode.InviteOnly)
                {
                    string btnText = c.RecruitmentMode == ClanRecruitmentMode.Open
                        ? (pt ? "ENTRAR" : "JOIN")
                        : (pt ? "SOLICITAR" : "APPLY");
                    var joinBtn = MakeClanBtn(btnText, "pd-clantab-btn--emerald", () =>
                    {
                        svc.JoinClan(clanId, "", (ok, msg) =>
                        {
                            ShowClanTabToast(msg, !ok);
                            if (ok) RebuildClanTabShell();
                        });
                    });
                    joinBtn.style.flexShrink = 0;
                    card.Add(joinBtn);
                }
                else
                {
                    var locked = new Label(pt ? "◇ CONVITE" : "◇ INVITE");
                    locked.AddToClassList("pd-clantab-muted-text");
                    locked.style.flexShrink = 0;
                    card.Add(locked);
                }

                grid.Add(card);
            }
            host.Add(grid);
        }

        // =====================================================================
        // 5. VISÃO SEM CLÃ — FUNDAR NOVO CLÃ (COM PRÉVIA AO VIVO DO ESTANDARTE)
        // =====================================================================
        private void BuildCreateClanSection(VisualElement host, OnlineSocialService svc)
        {
            bool pt = ClanIsPt;
            var split = new VisualElement();
            split.AddToClassList("pd-clantab-two-col");

            var formCol = new VisualElement();
            formCol.AddToClassList("pd-clantab-col-left");
            var prevCol = new VisualElement();
            prevCol.AddToClassList("pd-clantab-col-right");

            // Prévia monumental à direita (atualizada ao vivo a cada tecla/clique!)
            var prevCard = CreateOrnateClanCard(pt ? "★ PRÉVIA AO VIVO DO ESTANDARTE" : "★ LIVE BANNER PREVIEW", pt ? "EXCLUSIVO" : "EXCLUSIVE", featuredGold: true);
            var previewStage = new VisualElement { name = "clan_create_live_preview" };
            previewStage.AddToClassList("pd-clantab-preview-stage");
            var bannerFrameTex = LoadClanArt(ClanBannerHeaderFrameResource);
            if (bannerFrameTex != null) previewStage.style.backgroundImage = new StyleBackground(bannerFrameTex);

            var prevMedallion = BuildClanMedallionElement(OnlineChatAndClanRules.GetEmblemResourcePath(_clanCreateEmblemId), 104f, out var prevCrestEl);
            prevMedallion.style.marginRight = 0;
            prevMedallion.style.marginBottom = 8;
            previewStage.Add(prevMedallion);

            var prevTitleRow = new VisualElement();
            prevTitleRow.AddToClassList("pd-clantab-row");
            prevTitleRow.style.justifyContent = Justify.Center;
            var prevTagLbl = new Label("[TAG]");
            prevTagLbl.AddToClassList("pd-clantab-tag-pill");
            var prevNameLbl = new Label(pt ? "Nome do Seu Clã" : "Your Clan Name");
            prevNameLbl.AddToClassList("pd-clantab-title");
            prevNameLbl.style.fontSize = 20f;
            prevTitleRow.Add(prevTagLbl);
            prevTitleRow.Add(prevNameLbl);
            previewStage.Add(prevTitleRow);

            var prevFactionLbl = new Label("");
            prevFactionLbl.AddToClassList("pd-clantab-eyebrow");
            prevFactionLbl.style.marginTop = 4;
            previewStage.Add(prevFactionLbl);

            var prevDescLbl = new Label("");
            prevDescLbl.AddToClassList("pd-clantab-muted-text");
            prevDescLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            prevDescLbl.style.marginTop = 6;
            previewStage.Add(prevDescLbl);

            void SyncLivePreview()
            {
                string cleanTag = string.IsNullOrWhiteSpace(_clanCreateTag) ? "TAG" : _clanCreateTag.Trim().ToUpperInvariant();
                string cleanName = string.IsNullOrWhiteSpace(_clanCreateName) ? (pt ? "Nova Ordem Cósmica" : "New Cosmic Order") : _clanCreateName.Trim();
                Color col = ParseClanHex(_clanCreateAccentHex, CosmicTheme.Gold);
                prevTagLbl.text = $"[{cleanTag}]";
                prevTagLbl.style.backgroundColor = col;
                prevNameLbl.text = cleanName;
                var ct = LoadClanArt(OnlineChatAndClanRules.GetEmblemResourcePath(_clanCreateEmblemId));
                if (ct != null) prevCrestEl.style.backgroundImage = new StyleBackground(ct);
                var fac = FactionConflictRules.GetFaction(_clanCreateFactionId);
                prevFactionLbl.text = $"◈ {(pt ? fac.NamePt : fac.NameEn)} · {OnlineChatAndClanRules.GetRecruitmentLabel(_clanCreateMode, pt).ToUpperInvariant()}";
                prevDescLbl.text = string.IsNullOrWhiteSpace(_clanCreateDesc)
                    ? (pt ? "Forje sua legenda nas estrelas com seus aliados." : "Forge your legend across the stars with your allies.")
                    : _clanCreateDesc.Trim();
            }
            SyncLivePreview();

            prevCard.Add(previewStage);
            int playerGold = _inventory != null ? _inventory.Gold : (ResolveSession()?.Inventory?.Gold ?? 0);
            var costNote = new Label(pt
                ? $"Taxa de Fundação Imperial: {OnlineChatAndClanRules.ClanCreationCostSovereigns:N0} SOB · Seu saldo atual: {playerGold:N0} SOB"
                : $"Imperial Founding Fee: {OnlineChatAndClanRules.ClanCreationCostSovereigns:N0} SOB · Your balance: {playerGold:N0} SOB");
            costNote.AddToClassList("pd-clantab-body-text");
            costNote.style.unityTextAlign = TextAnchor.MiddleCenter;
            prevCard.Add(costNote);
            prevCol.Add(prevCard);

            // Formulário à esquerda
            var formCard = CreateOrnateClanCard(pt ? "✦ FUNDIR NOVA ORGANIZAÇÃO" : "✦ FOUND NEW CLAN", $"{OnlineChatAndClanRules.ClanCreationCostSovereigns} SOB");

            formCard.Add(MakeFieldLabel(pt ? "NOME DO CLÃ (3 A 28 CARACTERES)" : "CLAN NAME (3–28 CHARS)"));
            var nameField = new TextField { value = _clanCreateName, maxLength = OnlineChatAndClanRules.MaxClanNameLength };
            nameField.AddToClassList("pd-clantab-input");
            nameField.RegisterValueChangedCallback(e => { _clanCreateName = e.newValue ?? ""; SyncLivePreview(); });
            formCard.Add(nameField);

            formCard.Add(MakeFieldLabel(pt ? "TAG OFICIAL [2 A 5 LETRAS/NÚMEROS]" : "OFFICIAL TAG [2–5 LETTERS/DIGITS]"));
            var tagField = new TextField { value = _clanCreateTag, maxLength = OnlineChatAndClanRules.MaxClanTagLength };
            tagField.AddToClassList("pd-clantab-input");
            tagField.RegisterValueChangedCallback(e => { _clanCreateTag = (e.newValue ?? "").ToUpperInvariant(); SyncLivePreview(); });
            formCard.Add(tagField);

            formCard.Add(MakeFieldLabel(pt ? "MANIFESTO / DESCRIÇÃO" : "MANIFESTO / DESCRIPTION"));
            var descField = new TextField { value = _clanCreateDesc, maxLength = OnlineChatAndClanRules.MaxDescriptionLength };
            descField.AddToClassList("pd-clantab-input");
            descField.RegisterValueChangedCallback(e => { _clanCreateDesc = e.newValue ?? ""; SyncLivePreview(); });
            formCard.Add(descField);

            formCard.Add(MakeFieldLabel(pt ? "ESCOLHA O BRASÃO HERÁLDICO" : "CHOOSE HERALDIC CREST"));
            formCard.Add(BuildEmblemSelectorRow(_clanCreateEmblemId, id => { _clanCreateEmblemId = id; RebuildClanTabShell(); }));

            formCard.Add(MakeFieldLabel(pt ? "COR IMPERIAL DO ESTANDARTE" : "IMPERIAL BANNER ACCENT"));
            formCard.Add(BuildAccentPaletteRow(_clanCreateAccentHex, hex => { _clanCreateAccentHex = hex; RebuildClanTabShell(); }));

            formCard.Add(MakeFieldLabel(pt ? "ALINHAMENTO DE FACÇÃO GALÁCTICA (+25% SINERGIA)" : "GALACTIC FACTION ALIGNMENT (+25% SYNERGY)"));
            var facRow = new VisualElement();
            facRow.AddToClassList("pd-clantab-row");
            facRow.style.marginBottom = 8;
            for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
            {
                var f = FactionConflictRules.Factions[i];
                string fid = f.FactionId;
                facRow.Add(MakeFilterChip(f.ShortTag + " · " + (pt ? f.NamePt : f.NameEn), string.Equals(_clanCreateFactionId, fid, StringComparison.OrdinalIgnoreCase), () =>
                {
                    _clanCreateFactionId = fid;
                    RebuildClanTabShell();
                }));
            }
            formCard.Add(facRow);

            formCard.Add(MakeFieldLabel(pt ? "POLÍTICA DE RECRUTAMENTO" : "RECRUITMENT POLICY"));
            var modeRow = new VisualElement();
            modeRow.AddToClassList("pd-clantab-row");
            modeRow.style.marginBottom = 10;
            foreach (ClanRecruitmentMode m in new[] { ClanRecruitmentMode.Open, ClanRecruitmentMode.Approval, ClanRecruitmentMode.InviteOnly })
            {
                var captured = m;
                modeRow.Add(MakeFilterChip(OnlineChatAndClanRules.GetRecruitmentLabel(m, pt), _clanCreateMode == m, () =>
                {
                    _clanCreateMode = captured;
                    RebuildClanTabShell();
                }));
            }
            formCard.Add(modeRow);

            var createBtn = MakeClanBtn(pt ? $"★ FUNDAR CLÃ ({OnlineChatAndClanRules.ClanCreationCostSovereigns} SOB)" : $"★ FOUND CLAN ({OnlineChatAndClanRules.ClanCreationCostSovereigns} SOB)", "pd-clantab-btn--gold", () =>
            {
                svc.CreateClan(
                    _clanCreateName,
                    _clanCreateTag,
                    _clanCreateEmblemId,
                    _clanCreateAccentHex,
                    _clanCreateDesc,
                    _clanCreateMode,
                    (ok, msg) =>
                    {
                        ShowClanTabToast(msg, !ok);
                        if (ok)
                        {
                            _clanInClanSection = ClanTabInClanSection.Overview;
                            RefreshHeaderResourceIndicators();
                            RebuildClanTabShell();
                        }
                    },
                    _clanCreateFactionId);
            });
            createBtn.style.height = 38;
            formCard.Add(createBtn);

            formCol.Add(formCard);
            split.Add(formCol);
            split.Add(prevCol);
            host.Add(split);
        }

        // =====================================================================
        // 6. CONVITES PENDENTES (SEM CLÃ)
        // =====================================================================
        private void BuildInvitesSection(VisualElement host, OnlineSocialService svc, ClanDetailState state)
        {
            bool pt = ClanIsPt;
            var card = CreateOrnateClanCard(pt ? "◆ CONVITES OFICIAIS RECEBIDOS" : "◆ RECEIVED CLAN INVITES", $"{state.MyPendingInvites?.Count ?? 0}");
            if (state.MyPendingInvites == null || state.MyPendingInvites.Count == 0)
            {
                var empty = new Label(pt
                    ? "Você não tem convites de Clã pendentes no momento. Explore o Diretório para entrar em um clã aberto ou funde sua própria ordem!"
                    : "You have no pending Clan invitations right now. Browse the directory to join an open clan or found your own!");
                empty.AddToClassList("pd-clantab-body-text");
                card.Add(empty);
                card.Add(MakeClanBtn(pt ? "✦ EXPLORAR CLÃS" : "✦ BROWSE CLANS", "pd-clantab-btn--gold", () => { _clanNoClanSection = ClanTabNoClanSection.Browse; RebuildClanTabShell(); }));
                host.Add(card);
                return;
            }

            for (int i = 0; i < state.MyPendingInvites.Count; i++)
            {
                var inv = state.MyPendingInvites[i];
                long invId = inv.InviteId;
                var row = new VisualElement();
                row.AddToClassList("pd-clantab-list-item");

                var left = new VisualElement();
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                var crest = new VisualElement();
                crest.AddToClassList("pd-clantab-mini-crest");
                var ct = LoadClanArt(OnlineChatAndClanRules.GetEmblemResourcePath(inv.EmblemId));
                if (ct != null) crest.style.backgroundImage = new StyleBackground(ct);
                left.Add(crest);
                var lbl = new Label($"[{inv.ClanTag}] {inv.ClanName} (Nv.{inv.ClanLevel}) · {(pt ? "Convidado por" : "Invited by")} {inv.InvitedByName}");
                lbl.AddToClassList("pd-clantab-body-text");
                lbl.style.marginBottom = 0;
                left.Add(lbl);
                row.Add(left);

                var act = new VisualElement();
                act.AddToClassList("pd-clantab-row");
                act.Add(MakeClanBtn(pt ? "✓ ACEITAR" : "✓ ACCEPT", "pd-clantab-btn--emerald", () =>
                    svc.RespondInvite(invId, true, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                act.Add(MakeClanBtn(pt ? "✕ RECUSAR" : "✕ DECLINE", "pd-clantab-btn--danger", () =>
                    svc.RespondInvite(invId, false, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                row.Add(act);
                card.Add(row);
            }
            host.Add(card);
        }

        // =====================================================================
        // 7. CONFLITO DE FACÇÕES, SETORES DISPUTADOS & GUERRAS DE CLÃ
        // =====================================================================
        private void BuildFactionAndWarSection(VisualElement host, OnlineSocialService svc, ClanDetailState state, bool inClan)
        {
            bool pt = ClanIsPt;
            var ov = svc.CurrentFactionOverview ?? FactionConflictRules.CreateDefaultLocalOverview();
            var prof = ov.PlayerProfile ?? new PlayerFactionProfile();

            var split = new VisualElement();
            split.AddToClassList("pd-clantab-two-col");
            var left = new VisualElement();
            left.AddToClassList("pd-clantab-col-left");
            var right = new VisualElement();
            right.AddToClassList("pd-clantab-col-right");

            // Coluna Esquerda: 5 Facções Galácticas + Juramento
            var facCard = CreateOrnateClanCard(
                pt ? "◈ CONFLITO DAS 5 FACÇÕES GALÁCTICAS" : "◈ 5 GALACTIC FACTIONS CONFLICT",
                prof.HasClanSynergy ? "+25% SINERGIA" : prof.RankLabel.ToUpperInvariant());

            var profInfo = new Label(prof.HasPledged
                ? (pt
                    ? $"Patente Bélica: {prof.RankLabel} · Mérito na Temporada: {prof.SeasonMerit:N0} · Facção Atual: {prof.FactionName}{(prof.HasClanSynergy ? " · ★ SINERGIA CLÃ+FACÇÃO (+25%)" : "")}"
                    : $"War Rank: {prof.RankLabel} · Season Merit: {prof.SeasonMerit:N0} · Pledged: {prof.FactionName}{(prof.HasClanSynergy ? " · ★ CLAN+FACTION SYNERGY (+25%)" : "")}")
                : (pt
                    ? "Escolha uma das 5 Facções Galácticas para jurar lealdade, conquistar setores e ganhar bônus sazonais!"
                    : "Choose one of the 5 Galactic Factions to pledge allegiance, capture sectors, and earn seasonal perks!"));
            profInfo.AddToClassList("pd-clantab-body-text");
            facCard.Add(profInfo);

            for (int i = 0; i < ov.Factions.Count; i++)
            {
                var f = ov.Factions[i];
                string fid = f.FactionId;
                bool isMine = prof.HasPledged && string.Equals(prof.FactionId, fid, StringComparison.OrdinalIgnoreCase);
                Color fCol = ParseClanHex(f.AccentHex, CosmicTheme.Cyan);

                var row = new VisualElement();
                row.AddToClassList("pd-clantab-list-item");
                if (isMine) row.AddToClassList("pd-clantab-list-item--highlight");

                var fLeft = new VisualElement();
                fLeft.style.flexDirection = FlexDirection.Column;
                fLeft.style.flexGrow = 1;
                fLeft.style.minWidth = 0;
                fLeft.style.marginRight = 10;

                var fHead = new Label($"[{f.ShortTag}] {(pt ? f.Name : f.NameEn)} · {f.PerkBadge}");
                fHead.style.fontSize = 12.5f;
                fHead.style.unityFontStyleAndWeight = FontStyle.Bold;
                fHead.style.color = Color.Lerp(fCol, Color.white, 0.35f);
                fLeft.Add(fHead);

                var barRow = new VisualElement();
                barRow.style.flexDirection = FlexDirection.Row;
                barRow.style.alignItems = Align.Center;
                barRow.style.marginTop = 4;
                var track = new VisualElement();
                track.AddToClassList("pd-clantab-bar-track");
                var fill = new VisualElement();
                fill.AddToClassList("pd-clantab-bar-fill");
                fill.style.width = Length.Percent(Mathf.Clamp(f.DominancePercent, 4f, 100f));
                fill.style.backgroundColor = fCol;
                track.Add(fill);
                var pctLbl = new Label($"{f.DominancePercent:0.#}% · {f.ControlledSectors} {(pt ? "setor(es)" : "sector(s)")}");
                pctLbl.AddToClassList("pd-clantab-muted-text");
                pctLbl.style.marginLeft = 8;
                barRow.Add(track);
                barRow.Add(pctLbl);
                fLeft.Add(barRow);
                row.Add(fLeft);

                if (isMine)
                {
                    var badge = new Label(pt ? "✓ JURADA" : "✓ PLEDGED");
                    badge.AddToClassList("pd-clantab-perk-badge");
                    badge.AddToClassList("pd-clantab-perk-badge--unlocked");
                    row.Add(badge);
                }
                else
                {
                    row.Add(MakeClanBtn(pt ? "JURAR" : "PLEDGE", "pd-clantab-btn--small", () =>
                    {
                        svc.PledgeFaction(fid, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); });
                    }));
                }
                facCard.Add(row);
            }
            left.Add(facCard);

            // Setores Disputados (6 setores)
            var secCard = CreateOrnateClanCard(pt ? "◈ SETORES GALÁCTICOS DISPUTADOS" : "◈ CONTESTED GALACTIC SECTORS", $"{ov.Sectors.Count}");
            for (int i = 0; i < ov.Sectors.Count; i++)
            {
                var s = ov.Sectors[i];
                string sid = s.SectorId;
                var row = new VisualElement();
                row.AddToClassList("pd-clantab-list-item");

                var info = new VisualElement();
                info.style.flexDirection = FlexDirection.Column;
                info.style.flexGrow = 1;
                info.style.minWidth = 0;
                info.style.marginRight = 8;

                string ctrlTag = !string.IsNullOrEmpty(s.ControllingClanTag) ? $" [{s.ControllingClanTag}]" : "";
                var sTitle = new Label($"{s.Name}  ({s.RegionLabel}) · {s.BonusLabel}");
                sTitle.style.fontSize = 12f;
                sTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                sTitle.style.color = new Color(0.95f, 0.97f, 1f, 1f);
                var sSub = new Label($"{(pt ? "Domínio:" : "Control:")} {s.ControllingFactionName}{ctrlTag} · {(pt ? "Influência:" : "Influence:")} {s.TotalInfluence:N0}/{s.CaptureThreshold:N0}");
                sSub.AddToClassList("pd-clantab-muted-text");
                info.Add(sTitle);
                info.Add(sSub);
                row.Add(info);

                var act = new VisualElement();
                act.AddToClassList("pd-clantab-row");
                act.Add(MakeClanBtn(pt ? "✦ ESCARAMUÇA" : "✦ SKIRMISH", "pd-clantab-btn--small", () =>
                    svc.ContributeToSector(sid, FactionContributionActionType.Skirmish, 0, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                act.Add(MakeClanBtn(pt ? "◈ 500 SOB" : "◈ 500 SOB", "pd-clantab-btn--gold pd-clantab-btn--small", () =>
                    svc.ContributeToSector(sid, FactionContributionActionType.SupplyDrop, 500, (ok, msg) =>
                    {
                        ShowClanTabToast(msg, !ok);
                        if (ok) { RefreshHeaderResourceIndicators(); RebuildClanTabShell(); }
                    })));
                row.Add(act);
                secCard.Add(row);
            }
            left.Add(secCard);

            // Coluna Direita: Guerras de Clã
            var warCard = CreateOrnateClanCard(pt ? "✦ GUERRAS ENTRE CLÃS" : "✦ CLAN WARS", $"{svc.ClanWars.Count}");
            if (!inClan)
            {
                var info = new Label(pt
                    ? "Entre ou funde um Clã para declarar Guerras oficiais com aposta do Cofre em escrow e placar ao vivo!"
                    : "Join or found a Clan to declare official Clan Wars with escrowed Treasury wagers and live scoreboards!");
                info.AddToClassList("pd-clantab-body-text");
                warCard.Add(info);
            }
            else
            {
                bool canDeclare = OnlineChatAndClanRules.CanInvite(state.MyRole);
                if (svc.ClanWars.Count == 0)
                {
                    var noWar = new Label(pt ? "Nenhuma guerra ativa ou pendente no momento." : "No active or pending clan wars right now.");
                    noWar.AddToClassList("pd-clantab-muted-text");
                    noWar.style.marginBottom = 10;
                    warCard.Add(noWar);
                }
                else
                {
                    for (int i = 0; i < svc.ClanWars.Count; i++)
                    {
                        var w = svc.ClanWars[i];
                        long wid = w.WarId;
                        bool iAmDefender = string.Equals(w.DefenderClanId, state.Clan.ClanId, StringComparison.OrdinalIgnoreCase);

                        var wItem = new VisualElement();
                        wItem.AddToClassList("pd-clantab-list-item");
                        wItem.style.flexDirection = FlexDirection.Column;
                        wItem.style.alignItems = Align.Stretch;

                        var wHead = new Label($"[{w.AttackerTag}] {w.AttackerName}  ({w.AttackerScore})  VS  ({w.DefenderScore})  [{w.DefenderTag}] {w.DefenderName}");
                        wHead.style.fontSize = 12.5f;
                        wHead.style.unityFontStyleAndWeight = FontStyle.Bold;
                        wHead.style.color = new Color(1f, 0.92f, 0.68f, 1f);
                        wItem.Add(wHead);

                        var wMeta = new Label($"{w.Status} · {(pt ? "Meta" : "Target")}: {w.TargetScore} · {(pt ? "Aposta" : "Wager")}: {w.WagerSovereigns:N0} SOB");
                        wMeta.AddToClassList("pd-clantab-muted-text");
                        wMeta.style.marginBottom = 6;
                        wItem.Add(wMeta);

                        var wBtns = new VisualElement();
                        wBtns.AddToClassList("pd-clantab-row");
                        if (w.Status == ClanWarStatus.Pending && iAmDefender && canDeclare)
                        {
                            wBtns.Add(MakeClanBtn(pt ? "✓ ACEITAR GUERRA" : "✓ ACCEPT WAR", "pd-clantab-btn--emerald pd-clantab-btn--small", () =>
                                svc.RespondClanWar(wid, true, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                            wBtns.Add(MakeClanBtn(pt ? "✕ RECUSAR" : "✕ DECLINE", "pd-clantab-btn--danger pd-clantab-btn--small", () =>
                                svc.RespondClanWar(wid, false, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                        }
                        else if (w.Status == ClanWarStatus.Active)
                        {
                            wBtns.Add(MakeClanBtn(pt ? "✦ PONTUAR RAID (+85)" : "✦ SCORE RAID (+85)", "pd-clantab-btn--gold pd-clantab-btn--small", () =>
                                svc.SubmitClanWarScore(wid, FactionContributionActionType.Raid, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); })));
                        }
                        if (wBtns.childCount > 0) wItem.Add(wBtns);
                        warCard.Add(wItem);
                    }
                }

                // Declarar Nova Guerra contra um clã rival
                if (canDeclare)
                {
                    var declLbl = MakeFieldLabel(pt ? "DECLARAR GUERRA CONTRA CLÃ RIVAL" : "DECLARE WAR ON RIVAL CLAN");
                    declLbl.style.marginTop = 8;
                    warCard.Add(declLbl);

                    var rivalsRow = new VisualElement();
                    rivalsRow.AddToClassList("pd-clantab-row");
                    rivalsRow.style.marginBottom = 8;
                    int rivalCount = 0;
                    for (int i = 0; i < svc.BrowsedClans.Count && rivalCount < 6; i++)
                    {
                        var rc = svc.BrowsedClans[i];
                        if (string.Equals(rc.ClanId, state.Clan.ClanId, StringComparison.OrdinalIgnoreCase)) continue;
                        string rid = rc.ClanId;
                        if (string.IsNullOrEmpty(_clanWarTargetId)) _clanWarTargetId = rid;
                        rivalsRow.Add(MakeFilterChip($"[{rc.Tag}] {rc.Name}", string.Equals(_clanWarTargetId, rid, StringComparison.OrdinalIgnoreCase), () =>
                        {
                            _clanWarTargetId = rid;
                            RebuildClanTabShell();
                        }));
                        rivalCount++;
                    }
                    warCard.Add(rivalsRow);

                    var wagerRow = new VisualElement();
                    wagerRow.AddToClassList("pd-clantab-row");
                    foreach (int wg in new[] { 0, 500, 1500, 3000 })
                    {
                        int capturedW = wg;
                        wagerRow.Add(MakeFilterChip(wg == 0 ? (pt ? "SEM APOSTA" : "NO WAGER") : $"{wg:N0} SOB", _clanWarWager == wg, () =>
                        {
                            _clanWarWager = capturedW;
                            RebuildClanTabShell();
                        }));
                    }
                    warCard.Add(wagerRow);

                    warCard.Add(MakeClanBtn(pt ? "✦ DECLARAR GUERRA (META 500)" : "✦ DECLARE WAR (TARGET 500)", "pd-clantab-btn--danger", () =>
                    {
                        if (string.IsNullOrEmpty(_clanWarTargetId))
                        {
                            ShowClanTabToast(pt ? "Selecione um clã rival primeiro." : "Select a rival clan first.", true);
                            return;
                        }
                        svc.DeclareClanWar(_clanWarTargetId, _clanWarWager, 500, 24, (ok, msg) =>
                        {
                            ShowClanTabToast(msg, !ok);
                            if (ok) RebuildClanTabShell();
                        });
                    }));
                }
            }
            right.Add(warCard);

            split.Add(left);
            split.Add(right);
            host.Add(split);
        }

        // =====================================================================
        // 8. RANKING GALÁCTICO DE CLÃS
        // =====================================================================
        private void BuildRankingSection(VisualElement host, OnlineSocialService svc, ClanDetailState state)
        {
            bool pt = ClanIsPt;
            var card = CreateOrnateClanCard(pt ? "★ RANKING GALÁCTICO DE CLÃS" : "★ GALACTIC CLAN LEADERBOARD", $"TOP {svc.ClanLeaderboard.Count}");

            var filterRow = new VisualElement();
            filterRow.AddToClassList("pd-clantab-row");
            filterRow.style.marginBottom = 10;
            filterRow.Add(MakeFilterChip(pt ? "GLOBAL" : "GLOBAL", string.IsNullOrEmpty(_clanRankFactionFilter), () =>
            {
                _clanRankFactionFilter = "";
                svc.RefreshClanLeaderboard("", _ => RebuildClanTabShell());
            }));
            for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
            {
                var f = FactionConflictRules.Factions[i];
                string fid = f.FactionId;
                filterRow.Add(MakeFilterChip(f.ShortTag, string.Equals(_clanRankFactionFilter, fid, StringComparison.OrdinalIgnoreCase), () =>
                {
                    _clanRankFactionFilter = fid;
                    svc.RefreshClanLeaderboard(fid, _ => RebuildClanTabShell());
                }));
            }
            card.Add(filterRow);

            string myClanId = state.InClan && state.Clan != null ? state.Clan.ClanId : "";
            for (int i = 0; i < svc.ClanLeaderboard.Count; i++)
            {
                var c = svc.ClanLeaderboard[i];
                int rank = i + 1;
                bool isMine = !string.IsNullOrEmpty(myClanId) && string.Equals(c.ClanId, myClanId, StringComparison.OrdinalIgnoreCase);

                var row = new VisualElement();
                row.AddToClassList("pd-clantab-list-item");
                if (isMine) row.AddToClassList("pd-clantab-list-item--highlight");

                var left = new VisualElement();
                left.style.flexDirection = FlexDirection.Row;
                left.style.alignItems = Align.Center;
                left.style.flexGrow = 1;

                var medal = new VisualElement();
                medal.AddToClassList("pd-clantab-rank-medal");
                if (rank <= 3) medal.AddToClassList($"pd-clantab-rank-medal--{rank}");
                var rLbl = new Label($"#{rank}");
                rLbl.style.fontSize = 11.5f;
                rLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                rLbl.style.color = rank == 1 ? new Color(1f, 0.90f, 0.45f, 1f) : Color.white;
                medal.Add(rLbl);
                left.Add(medal);

                var crest = new VisualElement();
                crest.AddToClassList("pd-clantab-mini-crest");
                crest.style.width = 40;
                crest.style.height = 40;
                var ct = LoadClanArt(OnlineChatAndClanRules.GetEmblemResourcePath(c.EmblemId));
                if (ct != null) crest.style.backgroundImage = new StyleBackground(ct);
                left.Add(crest);

                var nmCol = new VisualElement();
                var nm = new Label($"[{c.Tag}] {c.Name}  · Nv.{c.Level}");
                nm.style.fontSize = 13.5f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = isMine ? new Color(1f, 0.94f, 0.68f, 1f) : new Color(0.95f, 0.97f, 1f, 1f);
                var sub = new Label($"◈ {FactionConflictRules.GetFactionDisplayName(c.FactionId, pt)} · {c.MemberCount}/{c.MaxMembers} {(pt ? "membros" : "members")}");
                sub.AddToClassList("pd-clantab-muted-text");
                nmCol.Add(nm);
                nmCol.Add(sub);
                left.Add(nmCol);
                row.Add(left);

                var stats = new Label(pt
                    ? $"{c.WarPoints:N0} PTS · {c.TerritoriesHeld} Setores · {c.WarWins}V/{c.WarLosses}D"
                    : $"{c.WarPoints:N0} PTS · {c.TerritoriesHeld} Sectors · {c.WarWins}W/{c.WarLosses}L");
                stats.AddToClassList("pd-clantab-metric-val");
                stats.AddToClassList("pd-clantab-metric-val--gold");
                row.Add(stats);

                card.Add(row);
            }
            host.Add(card);
        }

        // =====================================================================
        // 9. GESTÃO & ESTANDARTE (COM CLÃ)
        // =====================================================================
        private void BuildInClanManageSection(VisualElement host, OnlineSocialService svc, ClanDetailState state)
        {
            bool pt = ClanIsPt;
            bool canEdit = OnlineChatAndClanRules.CanEditSettings(state.MyRole);
            bool canDisband = OnlineChatAndClanRules.CanDisband(state.MyRole);

            var split = new VisualElement();
            split.AddToClassList("pd-clantab-two-col");
            var left = new VisualElement();
            left.AddToClassList("pd-clantab-col-left");
            var right = new VisualElement();
            right.AddToClassList("pd-clantab-col-right");

            if (canEdit)
            {
                var editCard = CreateOrnateClanCard(pt ? "◈ IDENTIDADE, MURAL & RECRUTAMENTO" : "◈ IDENTITY, MOTD & RECRUITMENT", OnlineChatAndClanRules.GetRoleLabel(state.MyRole, pt).ToUpperInvariant());

                editCard.Add(MakeFieldLabel(pt ? "MURAL DO CLÃ (MOTD)" : "CLAN MESSAGE OF THE DAY (MOTD)"));
                var motdField = new TextField { value = _clanEditMotd, maxLength = OnlineChatAndClanRules.MaxMotdLength };
                motdField.AddToClassList("pd-clantab-input");
                motdField.RegisterValueChangedCallback(e => _clanEditMotd = e.newValue ?? "");
                editCard.Add(motdField);

                editCard.Add(MakeFieldLabel(pt ? "DESCRIÇÃO PÚBLICA" : "PUBLIC DESCRIPTION"));
                var descField = new TextField { value = _clanEditDesc, maxLength = OnlineChatAndClanRules.MaxDescriptionLength };
                descField.AddToClassList("pd-clantab-input");
                descField.RegisterValueChangedCallback(e => _clanEditDesc = e.newValue ?? "");
                editCard.Add(descField);

                editCard.Add(MakeFieldLabel(pt ? "POLÍTICA DE RECRUTAMENTO" : "RECRUITMENT POLICY"));
                var modeRow = new VisualElement();
                modeRow.AddToClassList("pd-clantab-row");
                modeRow.style.marginBottom = 8;
                foreach (ClanRecruitmentMode m in new[] { ClanRecruitmentMode.Open, ClanRecruitmentMode.Approval, ClanRecruitmentMode.InviteOnly })
                {
                    var cap = m;
                    modeRow.Add(MakeFilterChip(OnlineChatAndClanRules.GetRecruitmentLabel(m, pt), _clanEditMode == m, () => { _clanEditMode = cap; RebuildClanTabShell(); }));
                }
                editCard.Add(modeRow);

                editCard.Add(MakeFieldLabel(pt ? "BRASÃO & COR DO ESTANDARTE" : "CREST & BANNER COLOR"));
                editCard.Add(BuildEmblemSelectorRow(_clanEditEmblemId, id => { _clanEditEmblemId = id; RebuildClanTabShell(); }));
                editCard.Add(BuildAccentPaletteRow(_clanEditAccentHex, hex => { _clanEditAccentHex = hex; RebuildClanTabShell(); }));

                editCard.Add(MakeClanBtn(pt ? "✦ SALVAR CONFIGURAÇÕES DO CLÃ" : "✦ SAVE CLAN SETTINGS", "pd-clantab-btn--gold", () =>
                {
                    svc.UpdateClanSettings(_clanEditDesc, _clanEditMotd, _clanEditMode, _clanEditEmblemId, _clanEditAccentHex, (ok, msg) =>
                    {
                        ShowClanTabToast(msg, !ok);
                        if (ok) RebuildClanTabShell();
                    });
                }));

                if (canDisband)
                {
                    var facLbl = MakeFieldLabel(pt ? "FACÇÃO OFICIAL DO CLÃ (APENAS LÍDER)" : "OFFICIAL CLAN FACTION (LEADER ONLY)");
                    facLbl.style.marginTop = 10;
                    editCard.Add(facLbl);
                    var fRow = new VisualElement();
                    fRow.AddToClassList("pd-clantab-row");
                    for (int i = 0; i < FactionConflictRules.Factions.Length; i++)
                    {
                        var f = FactionConflictRules.Factions[i];
                        string fid = f.FactionId;
                        fRow.Add(MakeFilterChip(f.ShortTag, string.Equals(_clanEditFactionId, fid, StringComparison.OrdinalIgnoreCase), () =>
                        {
                            _clanEditFactionId = fid;
                            svc.SetClanFaction(fid, (ok, msg) => { ShowClanTabToast(msg, !ok); RebuildClanTabShell(); });
                        }));
                    }
                    editCard.Add(fRow);
                }

                left.Add(editCard);
            }
            else
            {
                var roCard = CreateOrnateClanCard(pt ? "◈ GESTÃO DO CLÃ" : "◈ CLAN MANAGEMENT", pt ? "SOMENTE LEITURA" : "READ ONLY");
                var msg = new Label(pt
                    ? "Apenas o Líder e Oficiais podem alterar o estandarte, mural e política de recrutamento do Clã."
                    : "Only the Leader and Officers may edit the Clan banner, MOTD, and recruitment policy.");
                msg.AddToClassList("pd-clantab-body-text");
                roCard.Add(msg);
                left.Add(roCard);
            }

            // Direita: Estandarte em Moldura Exclusiva + Zona de Saída / Dissolução
            var showcaseCard = CreateOrnateClanCard(pt ? "★ ESTANDARTE OFICIAL DO CLÃ" : "★ OFFICIAL CLAN BANNER", $"[{state.Clan.Tag}]", featuredGold: true);
            var stage = new VisualElement();
            stage.AddToClassList("pd-clantab-preview-stage");
            var bTex = LoadClanArt(ClanBannerHeaderFrameResource);
            if (bTex != null) stage.style.backgroundImage = new StyleBackground(bTex);
            var med = BuildClanMedallionElement(OnlineChatAndClanRules.GetEmblemResourcePath(_clanEditEmblemId), 106f);
            med.style.marginRight = 0;
            med.style.marginBottom = 8;
            stage.Add(med);
            var title = new Label($"[{state.Clan.Tag}] {state.Clan.Name}");
            title.AddToClassList("pd-clantab-title");
            title.style.fontSize = 20f;
            stage.Add(title);
            showcaseCard.Add(stage);
            right.Add(showcaseCard);

            var dangerCard = CreateOrnateClanCard(pt ? "◆ ZONA CRÍTICA" : "◆ DANGER ZONE", pt ? "CONFIRMAÇÃO DUPLA" : "2-STEP CONFIRM");
            var dRow = new VisualElement();
            dRow.AddToClassList("pd-clantab-row");
            dRow.Add(MakeClanBtn(
                _clanConfirmLeaveArmed ? (pt ? "CONFIRMAR SAÍDA DO CLÃ" : "CONFIRM LEAVE CLAN") : (pt ? "SAIR DO CLÃ" : "LEAVE CLAN"),
                "pd-clantab-btn--danger",
                () =>
                {
                    if (!_clanConfirmLeaveArmed)
                    {
                        _clanConfirmLeaveArmed = true;
                        ShowClanTabToast(pt ? "Clique novamente em CONFIRMAR SAÍDA para sair do Clã." : "Click CONFIRM LEAVE again to leave the Clan.", true);
                        RebuildClanTabShell();
                        return;
                    }
                    _clanConfirmLeaveArmed = false;
                    svc.LeaveClan((ok, msg) => { ShowClanTabToast(msg, !ok); if (ok) RebuildClanTabShell(); });
                }));

            if (canDisband)
            {
                dRow.Add(MakeClanBtn(
                    _clanConfirmDisbandArmed ? (pt ? "CONFIRMAR DISSOLUÇÃO" : "CONFIRM DISBAND") : (pt ? "DISSOLVER CLÃ" : "DISBAND CLAN"),
                    "pd-clantab-btn--danger",
                    () =>
                    {
                        if (!_clanConfirmDisbandArmed)
                        {
                            _clanConfirmDisbandArmed = true;
                            ShowClanTabToast(pt ? "ATENÇÃO: clique novamente para dissolver o Clã permanentemente!" : "WARNING: click again to permanently disband the Clan!", true);
                            RebuildClanTabShell();
                            return;
                        }
                        _clanConfirmDisbandArmed = false;
                        svc.DisbandClan((ok, msg) => { ShowClanTabToast(msg, !ok); if (ok) RebuildClanTabShell(); });
                    }));
            }
            dangerCard.Add(dRow);
            right.Add(dangerCard);

            split.Add(left);
            split.Add(right);
            host.Add(split);
        }

        // =====================================================================
        // HELPERS VISUAIS EXCLUSIVOS DA ABA CLÃ
        // =====================================================================
        private static void ApplyOrnateCardFrame(VisualElement el, bool featuredGold = false)
        {
            var tex = LoadClanArt(featuredGold ? ClanPodiumGoldFrameResource : ClanOrnateCardFrameResource)
                      ?? LoadClanArt(ClanOrnateCardFrameResource);
            if (tex != null) el.style.backgroundImage = new StyleBackground(tex);
        }

        private static VisualElement CreateOrnateClanCard(string title, string rightTag, bool featuredGold = false)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-clantab-card");
            if (featuredGold) card.AddToClassList("pd-clantab-card--featured");
            ApplyOrnateCardFrame(card, featuredGold);

            var head = new VisualElement();
            head.AddToClassList("pd-clantab-section-head");
            var t = new Label(title);
            t.AddToClassList("pd-clantab-section-title");
            head.Add(t);
            if (!string.IsNullOrEmpty(rightTag))
            {
                var tag = new Label(rightTag);
                tag.AddToClassList("pd-clantab-section-tag");
                head.Add(tag);
            }
            card.Add(head);
            return card;
        }

        private static VisualElement BuildClanMedallionElement(string crestResourcePath, float sizePx)
        {
            return BuildClanMedallionElement(crestResourcePath, sizePx, out _);
        }

        private static VisualElement BuildClanMedallionElement(string crestResourcePath, float sizePx, out VisualElement crestEl)
        {
            var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
            wrap.AddToClassList("pd-clantab-medallion-wrap");
            wrap.style.width = sizePx;
            wrap.style.height = sizePx;

            crestEl = new VisualElement { pickingMode = PickingMode.Ignore };
            crestEl.AddToClassList("pd-clantab-medallion-crest");
            crestEl.style.width = sizePx * 0.70f;
            crestEl.style.height = sizePx * 0.70f;
            var crestTex = LoadClanArt(crestResourcePath);
            if (crestTex != null) crestEl.style.backgroundImage = new StyleBackground(crestTex);
            wrap.Add(crestEl);

            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("pd-clantab-medallion-frame");
            var medTex = LoadClanArt(ClanMedallionFrameResource);
            if (medTex != null) frame.style.backgroundImage = new StyleBackground(medTex);
            wrap.Add(frame);
            return wrap;
        }

        private static VisualElement BuildMetricChip(string label, string value, string valueModifierClass)
        {
            var chip = new VisualElement();
            chip.AddToClassList("pd-clantab-metric-chip");
            var l = new Label(label);
            l.AddToClassList("pd-clantab-metric-label");
            var v = new Label(value);
            v.AddToClassList("pd-clantab-metric-val");
            if (!string.IsNullOrEmpty(valueModifierClass)) v.AddToClassList(valueModifierClass);
            chip.Add(l);
            chip.Add(v);
            return chip;
        }

        private static Label BuildRolePill(ClanRole role, bool pt)
        {
            string icon = role == ClanRole.Leader ? "★ " : (role == ClanRole.Officer ? "◆ " : (role == ClanRole.Veteran ? "◈ " : "• "));
            var pill = new Label(icon + OnlineChatAndClanRules.GetRoleLabel(role, pt).ToUpperInvariant());
            pill.AddToClassList("pd-clantab-role-pill");
            switch (role)
            {
                case ClanRole.Leader:  pill.AddToClassList("pd-clantab-role-pill--leader"); break;
                case ClanRole.Officer: pill.AddToClassList("pd-clantab-role-pill--officer"); break;
                case ClanRole.Veteran: pill.AddToClassList("pd-clantab-role-pill--veteran"); break;
                default:               pill.AddToClassList("pd-clantab-role-pill--member"); break;
            }
            return pill;
        }

        private static Button MakeSubTab(string label, bool active, Action onClick)
        {
            var btn = new Button(onClick) { text = label };
            btn.AddToClassList("pd-clantab-subtab-btn");
            if (active)
            {
                btn.AddToClassList("pd-clantab-subtab-btn--active");
                var tabTex = LoadClanArt(ClanActiveTabFrameResource);
                if (tabTex != null) btn.style.backgroundImage = new StyleBackground(tabTex);
            }
            return btn;
        }

        private static Button MakeClanBtn(string label, string extraClasses, Action onClick)
        {
            var btn = new Button(onClick) { text = label };
            btn.AddToClassList("pd-clantab-btn");
            if (!string.IsNullOrEmpty(extraClasses))
            {
                foreach (var cls in extraClasses.Split(' '))
                {
                    if (!string.IsNullOrWhiteSpace(cls))
                        btn.AddToClassList(cls.Trim());
                }
            }
            return btn;
        }

        private static Button MakeFilterChip(string label, bool active, Action onClick)
        {
            var btn = new Button(onClick) { text = label };
            btn.AddToClassList("pd-clantab-btn");
            btn.AddToClassList("pd-clantab-btn--small");
            if (active) btn.AddToClassList("pd-clantab-btn--gold");
            return btn;
        }

        private static Label MakeFieldLabel(string text)
        {
            var l = new Label(text);
            l.AddToClassList("pd-clantab-field-label");
            return l;
        }

        private VisualElement BuildEmblemSelectorRow(string selectedId, Action<string> onPick)
        {
            bool pt = ClanIsPt;
            var row = new VisualElement();
            row.AddToClassList("pd-clantab-row");
            row.style.marginBottom = 8;
            for (int i = 0; i < OnlineChatAndClanRules.EmblemCatalog.Length; i++)
            {
                var opt = OnlineChatAndClanRules.EmblemCatalog[i];
                string id = opt.Id;
                bool sel = string.Equals(selectedId, id, StringComparison.OrdinalIgnoreCase);
                var btn = new Button(() => onPick(id)) { text = "" };
                btn.AddToClassList("pd-clantab-emblem-btn");
                if (sel) btn.AddToClassList("pd-clantab-emblem-btn--selected");

                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.style.width = 48;
                img.style.height = 48;
                var tex = LoadClanArt(opt.ResourcePath);
                if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                btn.Add(img);

                var lbl = new Label(pt ? opt.LabelPt : opt.LabelEn) { pickingMode = PickingMode.Ignore };
                lbl.style.fontSize = 9.5f;
                lbl.style.color = sel ? new Color(1f, 0.92f, 0.65f, 1f) : new Color(0.75f, 0.85f, 0.95f, 0.90f);
                lbl.style.marginTop = 3;
                btn.Add(lbl);
                row.Add(btn);
            }
            return row;
        }

        private static VisualElement BuildAccentPaletteRow(string selectedHex, Action<string> onPick)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-clantab-row");
            row.style.marginBottom = 8;
            for (int i = 0; i < OnlineChatAndClanRules.BannerAccentPalette.Length; i++)
            {
                string hex = OnlineChatAndClanRules.BannerAccentPalette[i];
                bool sel = string.Equals(selectedHex, hex, StringComparison.OrdinalIgnoreCase);
                var btn = new Button(() => onPick(hex)) { text = "" };
                btn.AddToClassList("pd-clantab-swatch");
                if (sel) btn.AddToClassList("pd-clantab-swatch--selected");
                btn.style.backgroundColor = ParseClanHex(hex, CosmicTheme.Cyan);
                row.Add(btn);
            }
            return row;
        }
    }
}
