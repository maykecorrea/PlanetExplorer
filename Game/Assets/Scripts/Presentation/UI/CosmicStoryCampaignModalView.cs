using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Sala de Guerra Full-Screen AAA do **MODO HISTÓRIA CÓSMICO (10 Atos · Batalhas Épicas de Times)**:
    /// - Acessível tanto no Hangar 360° quanto no Espaço 3D ([K] ou botão na barra de skills).
    /// - Exibe moldura 9-slice, arte de fundo, retratos reais ANU vs Armada Arconte, ícones PNG de recompensa
    ///   (`res_metals`/`res_minerals`/`res_organic`), ícones de status (sem `[BLOQUEADO]` texto puro) e
    ///   localização completa nos 7 idiomas via `LocalizationCatalog.T`.
    /// </summary>
    public sealed class CosmicStoryCampaignModalView : MonoBehaviour
    {
        private const string BgCampaignPath = "Textures/UI/CosmicStory/bg_cosmic_story_campaign";
        private const string BgResultPath = "Textures/UI/CosmicStory/bg_cosmic_story_result";
        private const string FrameStoryModalPath = "Textures/UI/CosmicStory/frame_cosmic_story_modal";
        private const string IconFactionAnuPath = "Textures/UI/SpaceCombat/Icons/icon_faction_anu";
        private const string IconFactionArchonPath = "Textures/UI/SpaceCombat/Icons/icon_faction_archon";
        private const string IconMissionPath = "Textures/UI/SpaceCombat/Icons/icon_space_mission_bounty";
        private const string IconLockPath = "Textures/UI/Login/icon_login_lock";
        private const string IconCheckPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_check";
        private const string IconClosePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        private const string IconResMetalsPath = "Textures/UI/Items/res_metals";
        private const string IconResMineralsPath = "Textures/UI/Items/res_minerals";
        private const string IconResOrganicPath = "Textures/UI/Items/res_organic";
        private const string EnemyVoidPath = "Textures/UI/Ships/Enemies/enemy_void_interceptor";
        private const string EnemyCruiserPath = "Textures/UI/Ships/Enemies/enemy_archon_cruiser";
        private const string EnemyBossPath = "Textures/UI/Ships/Enemies/enemy_leviathan_dreadnought";
        private const string EnemyFighterPath = "Textures/UI/Ships/Enemies/enemy_space_fighter";
        private const string EnemyHeavyPath = "Textures/UI/Ships/Enemies/enemy_space_heavy";
        private const string EnemySniperPath = "Textures/UI/Ships/Enemies/enemy_space_sniper";

        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDoc;
        private PanelSettings _standalonePs;

        private GameSession _session;
        private Action _onClose;
        private Action<string> _onLaunchStoryAct;
        private Action _onOpenFleetBuilder;

        private VisualElement _backdrop;
        private Label _kickerLbl;
        private Label _titleLbl;
        private Label _anuHdrLbl;
        private Label _archonHdrLbl;
        private Button _fleetBtn;
        private Label _progressPill;
        private ScrollView _actsScroll;

        private Label _dosTitleLbl;
        private Label _dosSectorLbl;
        private Label _dosMechanicBadgeLbl;
        private Label _dosMechanicSummaryLbl;
        private Label _dosPrereqLbl;
        private Label _dosBriefingLbl;
        private Label _dosRadioLbl;
        private VisualElement _anuTeamList;
        private VisualElement _archonTeamList;
        private VisualElement _rewardsChipsRow;
        private Label _rewardsLbl;
        private Button _startActBtn;
        private Button _closeBtn;

        private string _selectedActId = CosmicStoryCampaignCatalog.Act1Id;
        private bool _built;
        private bool _settingsSubscribed;

        public bool IsOpen => _built && _backdrop != null && _backdrop.style.display == DisplayStyle.Flex;

        private static GameLanguage ActiveLang => GameSettingsManager.CurrentLanguage;
        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en, ActiveLang);

        private static Texture2D LoadTex(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (TexCache.TryGetValue(path, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(path);
            TexCache[path] = tex;
            return tex;
        }

        public void Initialize(
            UIThemeAndPanelManager uiTheme,
            Action onClose,
            Action<string> onLaunchStoryAct,
            Action onOpenFleetBuilder = null)
        {
            _uiTheme = uiTheme != null ? uiTheme : (GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>());
            _onClose = onClose;
            _onLaunchStoryAct = onLaunchStoryAct;
            _onOpenFleetBuilder = onOpenFleetBuilder;
            EnsureBuilt();
            Hide();
        }

        public void Open(GameSession session)
        {
            _session = session;
            EnsureBuilt();
            if (_backdrop == null) return;

            SubscribeSettings();
            bool devAll = DevModeController.IsDevModeEnabled;
            var acts = CosmicStoryCampaignCatalog.GetAllActsWithExtended();
            if (acts != null && acts.Count > 0)
            {
                bool hasValidSelection = false;
                for (int i = 0; i < acts.Count; i++)
                {
                    if (string.Equals(acts[i].ActId, _selectedActId, StringComparison.OrdinalIgnoreCase))
                    {
                        hasValidSelection = true;
                        break;
                    }
                }
                if (!hasValidSelection)
                    _selectedActId = acts[0].ActId;

                if (_session?.CosmicStory != null)
                {
                    for (int i = 0; i < acts.Count; i++)
                    {
                        if (!_session.CosmicStory.IsActCompleted(acts[i].ActId)
                            && CosmicStoryCampaignCatalog.IsActUnlocked(_session.CosmicStory, acts[i].ActId, devAll))
                        {
                            _selectedActId = acts[i].ActId;
                            break;
                        }
                    }
                }
            }

            RefreshAll();
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("cosmic_story_campaign", true);
        }

        public void Hide()
        {
            UnsubscribeSettings();
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.style.display = DisplayStyle.None;
            }
        }

        private void OnEnable()
        {
            if (IsOpen) SubscribeSettings();
        }

        private void OnDisable()
        {
            UnsubscribeSettings();
        }

        private void SubscribeSettings()
        {
            if (_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            _settingsSubscribed = true;
        }

        private void UnsubscribeSettings()
        {
            if (!_settingsSubscribed) return;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            _settingsSubscribed = false;
        }

        private void HandleSettingsChanged()
        {
            if (IsOpen) RefreshAll();
        }

        private void Update()
        {
            if (!IsOpen) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                _onClose?.Invoke();
        }

        private void OnDestroy()
        {
            UnsubscribeSettings();
            Hide();
            if (_backdrop != null) _backdrop.RemoveFromHierarchy();
            if (_standaloneDocGo != null) Destroy(_standaloneDocGo);
            if (_standalonePs != null) Destroy(_standalonePs);
        }

        private VisualElement ResolveHostRoot()
        {
            if (_uiTheme != null)
            {
                _uiTheme.EnsureInitialized();
                if (_uiTheme.Root != null) return _uiTheme.Root;
            }

            if (_standaloneDocGo == null)
            {
                _standaloneDocGo = new GameObject("CosmicStoryModal_StandaloneUIDoc");
                _standaloneDocGo.transform.SetParent(transform, false);
                _standaloneDoc = _standaloneDocGo.AddComponent<UIDocument>();
                _standalonePs = ScriptableObject.CreateInstance<PanelSettings>();
                _standalonePs.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _standalonePs.referenceResolution = new Vector2Int(1920, 1080);
                _standalonePs.sortingOrder = 530;
                _standaloneDoc.panelSettings = _standalonePs;
            }
            return _standaloneDoc != null ? _standaloneDoc.rootVisualElement : null;
        }

        private void EnsureBuilt()
        {
            if (_built && _backdrop != null && _backdrop.parent != null) return;
            var host = ResolveHostRoot();
            if (host == null) return;

            _backdrop = new VisualElement { name = "CosmicStoryCampaignBackdrop", pickingMode = PickingMode.Position };
            _backdrop.AddToClassList("cstory-backdrop");
            var sheet = Resources.Load<StyleSheet>("UI/CosmicStoryCampaignModal");
            if (sheet != null) _backdrop.styleSheets.Add(sheet);

            var bgArt = new VisualElement { pickingMode = PickingMode.Ignore };
            bgArt.AddToClassList("cstory-bg-art");
            var bgTex = LoadTex(BgCampaignPath);
            if (bgTex != null) bgArt.style.backgroundImage = new StyleBackground(bgTex);
            _backdrop.Add(bgArt);

            BuildTopBar();
            BuildBody();

            var frameTex = LoadTex(FrameStoryModalPath);
            if (frameTex != null)
            {
                var frameEl = new VisualElement { pickingMode = PickingMode.Ignore };
                frameEl.AddToClassList("cstory-frame-overlay");
                frameEl.style.backgroundImage = new StyleBackground(frameTex);
                frameEl.style.unitySliceScale = 0.24f;
                _backdrop.Add(frameEl);
            }

            host.Add(_backdrop);
            _built = true;
        }

        private void BuildTopBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("cstory-topbar");

            var left = new VisualElement();
            _kickerLbl = new Label(T("CAMPANHA ESPACIAL · BATALHAS DE TIMES", "SPACE CAMPAIGN · TEAM FLEET BATTLES"));
            _kickerLbl.AddToClassList("cstory-kicker");
            _titleLbl = new Label(T("MODO HISTÓRIA CÓSMICO · GUERRA DE ANU", "COSMIC STORY MODE · WAR OF ANU"));
            _titleLbl.AddToClassList("cstory-title");
            left.Add(_kickerLbl);
            left.Add(_titleLbl);
            bar.Add(left);

            var right = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _progressPill = new Label(T("ATOS: 0 / 10", "ACTS: 0 / 10"));
            _progressPill.AddToClassList("cstory-progress-pill");
            right.Add(_progressPill);

            _closeBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onClose?.Invoke();
            });
            _closeBtn.AddToClassList("cstory-secondary-btn");
            CosmicUi.SetButtonIconAndText(_closeBtn, IconClosePath, T("FECHAR [ESC]", "CLOSE [ESC]"), 15f, 5f);
            right.Add(_closeBtn);

            bar.Add(right);
            _backdrop.Add(bar);
        }

        private void BuildBody()
        {
            var body = new VisualElement();
            body.AddToClassList("cstory-body");

            _actsScroll = new ScrollView(ScrollViewMode.Vertical);
            _actsScroll.AddToClassList("cstory-acts-col");
            body.Add(_actsScroll);

            var dos = new VisualElement();
            dos.AddToClassList("cstory-dossier-col");
            dos.style.overflow = Overflow.Hidden;

            var dosBgTex = LoadTex(BgResultPath);
            if (dosBgTex != null)
            {
                var dosBg = new VisualElement { pickingMode = PickingMode.Ignore };
                dosBg.AddToClassList("cstory-dos-bg-art");
                dosBg.style.backgroundImage = new StyleBackground(dosBgTex);
                dos.Add(dosBg);
            }

            _dosTitleLbl = new Label("");
            _dosTitleLbl.AddToClassList("cstory-dos-title");
            _dosSectorLbl = new Label("");
            _dosSectorLbl.AddToClassList("cstory-dos-sector");

            var mechRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap, marginBottom = 6 } };
            _dosMechanicBadgeLbl = new Label("");
            _dosMechanicBadgeLbl.AddToClassList("cstory-progress-pill");
            _dosMechanicBadgeLbl.style.marginBottom = 2;
            _dosMechanicBadgeLbl.style.color = new Color(1.00f, 0.88f, 0.42f);
            _dosMechanicBadgeLbl.style.borderTopColor = new Color(1.00f, 0.80f, 0.30f, 0.78f);
            _dosMechanicBadgeLbl.style.borderBottomColor = new Color(1.00f, 0.80f, 0.30f, 0.78f);
            _dosMechanicBadgeLbl.style.borderLeftColor = new Color(1.00f, 0.80f, 0.30f, 0.78f);
            _dosMechanicBadgeLbl.style.borderRightColor = new Color(1.00f, 0.80f, 0.30f, 0.78f);
            _dosPrereqLbl = new Label("");
            _dosPrereqLbl.style.fontSize = 10;
            _dosPrereqLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _dosPrereqLbl.style.color = new Color(0.68f, 0.90f, 1.00f);
            _dosPrereqLbl.style.marginLeft = 4;
            mechRow.Add(_dosMechanicBadgeLbl);
            mechRow.Add(_dosPrereqLbl);

            _dosMechanicSummaryLbl = new Label("");
            _dosMechanicSummaryLbl.style.fontSize = 11;
            _dosMechanicSummaryLbl.style.color = new Color(0.98f, 0.92f, 0.72f);
            _dosMechanicSummaryLbl.style.whiteSpace = WhiteSpace.Normal;
            _dosMechanicSummaryLbl.style.marginBottom = 6;

            _dosBriefingLbl = new Label("");
            _dosBriefingLbl.AddToClassList("cstory-dos-briefing");
            _dosRadioLbl = new Label("");
            _dosRadioLbl.AddToClassList("cstory-radio-quote");

            dos.Add(_dosTitleLbl);
            dos.Add(_dosSectorLbl);
            dos.Add(mechRow);
            dos.Add(_dosMechanicSummaryLbl);
            dos.Add(_dosBriefingLbl);
            dos.Add(_dosRadioLbl);

            var teams = new VisualElement();
            teams.AddToClassList("cstory-teams-grid");

            var anuBox = new VisualElement();
            anuBox.AddToClassList("cstory-team-box");
            var anuHdrRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            var anuIcon = CosmicUi.CreateInlineImageIcon(IconFactionAnuPath, 18f, "cstory_anu_icon");
            if (anuIcon != null) { anuIcon.style.marginRight = 6; anuHdrRow.Add(anuIcon); }
            _anuHdrLbl = new Label(T("TIME ALIANÇA ANU (SUA FROTA + ALIADOS)", "TEAM ANU ALLIANCE (YOUR FLEET + ALLIES)"));
            _anuHdrLbl.AddToClassList("cstory-team-hdr");
            _anuHdrLbl.style.marginBottom = 0;
            anuHdrRow.Add(_anuHdrLbl);
            _anuTeamList = new VisualElement();
            anuBox.Add(anuHdrRow);
            anuBox.Add(_anuTeamList);

            var arcBox = new VisualElement();
            arcBox.AddToClassList("cstory-team-box");
            arcBox.AddToClassList("cstory-team-box--archon");
            var arcHdrRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            var arcIcon = CosmicUi.CreateInlineImageIcon(IconFactionArchonPath, 18f, "cstory_archon_icon");
            if (arcIcon != null) { arcIcon.style.marginRight = 6; arcHdrRow.Add(arcIcon); }
            _archonHdrLbl = new Label(T("TIME ARMADA ARCONTE (ONDAS & CHEFES)", "TEAM ARCHON ARMADA (WAVES & BOSSES)"));
            _archonHdrLbl.AddToClassList("cstory-team-hdr");
            _archonHdrLbl.AddToClassList("cstory-team-hdr--archon");
            _archonHdrLbl.style.marginBottom = 0;
            arcHdrRow.Add(_archonHdrLbl);
            _archonTeamList = new VisualElement();
            arcBox.Add(arcHdrRow);
            arcBox.Add(_archonTeamList);

            teams.Add(anuBox);
            teams.Add(arcBox);
            dos.Add(teams);

            var rewBar = new VisualElement();
            rewBar.AddToClassList("cstory-rewards-bar");
            _rewardsChipsRow = new VisualElement();
            _rewardsChipsRow.AddToClassList("cstory-rewards-icons");
            rewBar.Add(_rewardsChipsRow);
            _rewardsLbl = new Label("");
            _rewardsLbl.AddToClassList("cstory-rewards-lbl");
            rewBar.Add(_rewardsLbl);
            dos.Add(rewBar);

            var footer = new VisualElement();
            footer.AddToClassList("cstory-footer");

            if (_onOpenFleetBuilder != null)
            {
                _fleetBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    _onClose?.Invoke();
                    Hide();
                    _onOpenFleetBuilder?.Invoke();
                }) { text = T("MONTAR FROTA NO HANGAR", "ASSEMBLE HANGAR FLEET") };
                _fleetBtn.AddToClassList("cstory-secondary-btn");
                footer.Add(_fleetBtn);
            }

            _startActBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                if (!CosmicStoryCampaignCatalog.IsActUnlocked(_session?.CosmicStory, _selectedActId, DevModeController.IsDevModeEnabled))
                    return;
                string actToRun = _selectedActId;
                Hide();
                _onLaunchStoryAct?.Invoke(actToRun);
            });
            _startActBtn.AddToClassList("cstory-start-btn");
            CosmicUi.SetButtonIconAndText(_startActBtn, "Textures/UI/Icons/icon_ui_launch_ship",
                T("INICIAR BATALHA ÉPICA", "LAUNCH EPIC BATTLE"), 17f, 7f);
            footer.Add(_startActBtn);

            dos.Add(footer);
            body.Add(dos);
            _backdrop.Add(body);
        }

        public void RefreshAll()
        {
            bool en = LocalizationCatalog.IsEnglishLike(ActiveLang);
            bool pt = !en;
            bool devAll = DevModeController.IsDevModeEnabled;
            var acts = CosmicStoryCampaignCatalog.GetAllActsWithExtended();
            var prog = _session?.CosmicStory;

            if (_kickerLbl != null)
                _kickerLbl.text = T("CAMPANHA ESPACIAL · BATALHAS DE TIMES", "SPACE CAMPAIGN · TEAM FLEET BATTLES");
            if (_titleLbl != null)
                _titleLbl.text = T("MODO HISTÓRIA CÓSMICO · GUERRA DE ANU", "COSMIC STORY MODE · WAR OF ANU");
            if (_anuHdrLbl != null)
                _anuHdrLbl.text = T("TIME ALIANÇA ANU (SUA FROTA + ALIADOS)", "TEAM ANU ALLIANCE (YOUR FLEET + ALLIES)");
            if (_archonHdrLbl != null)
                _archonHdrLbl.text = T("TIME ARMADA ARCONTE (ONDAS & CHEFES)", "TEAM ARCHON ARMADA (WAVES & BOSSES)");
            if (_fleetBtn != null)
                _fleetBtn.text = T("MONTAR FROTA NO HANGAR", "ASSEMBLE HANGAR FLEET");
            if (_closeBtn != null)
                CosmicUi.SetButtonIconAndText(_closeBtn, IconClosePath, T("FECHAR [ESC]", "CLOSE [ESC]"), 15f, 5f);

            int doneCount = 0;
            int totalActs = acts != null ? acts.Count : 0;
            for (int i = 0; i < totalActs; i++)
                if (prog != null && prog.IsActCompleted(acts[i].ActId)) doneCount++;
            _progressPill.text = T($"ATOS CONCLUÍDOS: {doneCount} / {totalActs}", $"ACTS CLEARED: {doneCount} / {totalActs}");

            _actsScroll.Clear();
            for (int i = 0; i < totalActs; i++)
            {
                var act = acts[i];
                if (act == null) continue;
                bool completed = prog != null && prog.IsActCompleted(act.ActId);
                bool unlocked = CosmicStoryCampaignCatalog.IsActUnlocked(prog, act.ActId, devAll);
                bool selected = string.Equals(_selectedActId, act.ActId, StringComparison.OrdinalIgnoreCase);

                string actId = act.ActId;
                var btn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    _selectedActId = actId;
                    RefreshAll();
                });
                btn.AddToClassList("cstory-act-btn");
                if (selected) btn.AddToClassList("cstory-act-btn--selected");
                if (completed) btn.AddToClassList("cstory-act-btn--done");
                if (!unlocked) btn.AddToClassList("cstory-act-btn--locked");

                string statusIconPath = completed ? IconCheckPath : (unlocked ? IconMissionPath : IconLockPath);
                string badge = completed
                    ? T("CONCLUÍDO", "CLEARED")
                    : (unlocked ? T("DISPONÍVEL", "AVAILABLE") : T("REQUER ATO ANTERIOR", "REQUIRES PREV. ACT"));
                string mechBadge = CosmicActMechanicsRules.GetBadgeLabel(act.ActId, pt);

                var codeRow = new VisualElement { pickingMode = PickingMode.Ignore };
                codeRow.AddToClassList("cstory-act-code-row");
                var stIconTex = LoadTex(statusIconPath);
                if (stIconTex != null)
                {
                    var stIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                    stIcon.AddToClassList("cstory-status-icon");
                    stIcon.style.backgroundImage = new StyleBackground(stIconTex);
                    codeRow.Add(stIcon);
                }
                var code = new Label($"{act.CodeLabel} · {badge}");
                code.AddToClassList("cstory-act-code");
                codeRow.Add(code);

                var name = new Label(T(act.TitlePt, act.TitleEn));
                name.AddToClassList("cstory-act-name");
                int waveCount = act.Waves != null ? act.Waves.Count : 0;
                var sec = new Label($"{T(act.SectorNamePt, act.SectorNameEn)} · {waveCount} {T("Ondas", "Waves")} · {mechBadge}");
                sec.AddToClassList("cstory-act-sector");

                btn.Add(codeRow);
                btn.Add(name);
                btn.Add(sec);
                _actsScroll.Add(btn);
            }

            var cur = CosmicStoryCampaignCatalog.GetAct(_selectedActId);
            if (cur == null && totalActs > 0)
                cur = acts[0];
            if (cur == null)
            {
                _dosTitleLbl.text = string.Empty;
                _dosSectorLbl.text = string.Empty;
                if (_dosMechanicBadgeLbl != null) _dosMechanicBadgeLbl.text = string.Empty;
                if (_dosMechanicSummaryLbl != null) _dosMechanicSummaryLbl.text = string.Empty;
                if (_dosPrereqLbl != null) _dosPrereqLbl.text = string.Empty;
                _dosBriefingLbl.text = string.Empty;
                _dosRadioLbl.text = string.Empty;
                _anuTeamList.Clear();
                _archonTeamList.Clear();
                _rewardsChipsRow.Clear();
                _rewardsLbl.text = string.Empty;
                _rewardsLbl.style.display = DisplayStyle.None;
                _startActBtn.SetEnabled(false);
                return;
            }
            _selectedActId = cur.ActId;

            bool curUnlocked = CosmicStoryCampaignCatalog.IsActUnlocked(prog, cur.ActId, devAll);
            _dosTitleLbl.text = $"{cur.CodeLabel} — {T(cur.TitlePt, cur.TitleEn)}";
            _dosSectorLbl.text = $"{T(cur.SectorNamePt, cur.SectorNameEn)} · {T("Frota Rec.", "Rec. Fleet")}: {cur.RecommendedFleetSize} {T("naves", "ships")} ({cur.RecommendedFleetPower:N0} {T("Poder", "Power")})";

            if (_dosMechanicBadgeLbl != null)
                _dosMechanicBadgeLbl.text = CosmicActMechanicsRules.GetBadgeLabel(cur.ActId, pt);
            if (_dosMechanicSummaryLbl != null)
                _dosMechanicSummaryLbl.text = CosmicActMechanicsRules.GetMechanicSummary(cur.ActId, pt);
            if (_dosPrereqLbl != null)
            {
                if (string.IsNullOrEmpty(cur.RequiredPreviousActId))
                {
                    _dosPrereqLbl.text = T("PRÉ-REQUISITO: NENHUM (ATO INICIAL)", "PREREQUISITE: NONE (INITIAL ACT)");
                }
                else
                {
                    var prevAct = CosmicStoryCampaignCatalog.GetAct(cur.RequiredPreviousActId);
                    bool prevDone = prog != null && prog.IsActCompleted(cur.RequiredPreviousActId);
                    string prevLabel = prevAct != null ? prevAct.CodeLabel : cur.RequiredPreviousActId;
                    _dosPrereqLbl.text = T(
                        $"PRÉ-REQUISITO: {prevLabel} ({(prevDone ? "OK" : "PENDENTE")})",
                        $"PREREQUISITE: {prevLabel} ({(prevDone ? "MET" : "PENDING")})");
                    _dosPrereqLbl.style.color = prevDone
                        ? new Color(0.48f, 0.96f, 0.78f)
                        : new Color(1.00f, 0.64f, 0.44f);
                }
            }

            _dosBriefingLbl.text = T(cur.BriefingPt, cur.BriefingEn);
            _dosRadioLbl.text = $"> {cur.OpeningRadioSpeaker}: \"{T(cur.OpeningRadioPt, cur.OpeningRadioEn)}\"";

            // Time ANU com retratos reais
            _anuTeamList.Clear();
            var activePilot = _session != null ? _session.GetActivePilotShip() : PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);
            string pilotName = activePilot != null ? T(activePilot.NamePt, activePilot.NameEn) : PlayableShipCatalog.DefaultShipId;
            AddTeamPortraitLine(_anuTeamList, activePilot?.PortraitResourcePath,
                $"★ {T("NAVE CAPITÂNIA (VOCÊ)", "FLAGSHIP (YOU)")}: {pilotName}", isArchon: false);

            var deployedFleet = _session != null ? _session.GetDeployedBattleFleet() : new List<CraftedBattleFleetShip>();
            AddTeamLine(_anuTeamList, T(
                $"SUA FROTA DO HANGAR: {deployedFleet.Count} naves embarcadas",
                $"YOUR HANGAR BATTLE FLEET: {deployedFleet.Count} active ships"));
            for (int i = 0; i < deployedFleet.Count && i < 6; i++)
            {
                var u = deployedFleet[i];
                var d = PlayableShipCatalog.Get(u.ShipCatalogId);
                string shipName = d != null ? T(d.NamePt, d.NameEn) : u.ShipCatalogId;
                AddTeamPortraitLine(_anuTeamList, d?.PortraitResourcePath,
                    $"{u.CustomCallsign} — {shipName} [Mk.{u.UpgradeLevel}]", isArchon: false);
            }
            if (deployedFleet.Count > 6)
                AddTeamLine(_anuTeamList, $"   • +{deployedFleet.Count - 6} ...");

            if (cur.InitialAlliedTeam != null)
            {
                for (int i = 0; i < cur.InitialAlliedTeam.Count; i++)
                {
                    var e = cur.InitialAlliedTeam[i];
                    if (e == null) continue;
                    var d = PlayableShipCatalog.Get(e.ShipCatalogId);
                    string allyName = d != null ? T(d.NamePt, d.NameEn) : e.ShipCatalogId;
                    AddTeamPortraitLine(_anuTeamList, d?.PortraitResourcePath,
                        $"{e.Count}x {allyName} (ANU NPC)", isArchon: false);
                }
            }

            // Time Arconte com retratos inimigos `Enemies/*` (fallback ao catálogo de naves)
            _archonTeamList.Clear();
            if (cur.Waves != null)
            {
                for (int w = 0; w < cur.Waves.Count; w++)
                {
                    var wave = cur.Waves[w];
                    if (wave == null) continue;
                    AddTeamLine(_archonTeamList, T($"— ONDA {wave.WaveIndex}/{cur.Waves.Count} —", $"— WAVE {wave.WaveIndex}/{cur.Waves.Count} —"));
                    if (wave.HostileShips == null) continue;
                    for (int h = 0; h < wave.HostileShips.Count; h++)
                    {
                        var hs = wave.HostileShips[h];
                        if (hs == null) continue;
                        var d = PlayableShipCatalog.Get(hs.ShipCatalogId);
                        string enemyArt = ResolveArchonPortraitPath(d, hs.IsBoss);
                        string bossTag = hs.IsBoss ? $" ★ BOSS ({T(hs.BossTitlePt, hs.BossTitleEn)})" : "";
                        string enemyName = d != null ? T(d.NamePt, d.NameEn) : hs.ShipCatalogId;
                        AddTeamPortraitLine(_archonTeamList, enemyArt,
                            $"{hs.Count}x {enemyName}{bossTag}", isArchon: true);
                    }
                }
            }

            // Recompensas com ícones PNG reais (res_metals, res_minerals, res_organic, Sovereign Coin, Crystal Dust)
            _rewardsChipsRow.Clear();
            AddRewardChip(_rewardsChipsRow, CosmicTheme.IconSovereignCoin3D, $"+{cur.RewardSovereigns:N0} SOB");
            AddRewardChip(_rewardsChipsRow, IconResMetalsPath, $"+{cur.RewardMetals} {T("Met", "Met")}");
            AddRewardChip(_rewardsChipsRow, IconResMineralsPath, $"+{cur.RewardMinerals} {T("Min", "Min")}");
            AddRewardChip(_rewardsChipsRow, IconResOrganicPath, $"+{cur.RewardOrganic} {T("Org", "Org")}");
            if (cur.RewardCrystalDust > 0)
                AddRewardChip(_rewardsChipsRow, CosmicTheme.IconCrystalDust, $"+{cur.RewardCrystalDust} {T("Pó", "Dust")}");

            string unlockedNames = "";
            if (cur.UnlockedShipCatalogIds != null)
            {
                for (int i = 0; i < cur.UnlockedShipCatalogIds.Count; i++)
                {
                    var d = PlayableShipCatalog.Get(cur.UnlockedShipCatalogIds[i]);
                    string unlockName = d != null ? T(d.NamePt, d.NameEn) : cur.UnlockedShipCatalogIds[i];
                    unlockedNames += (i > 0 ? ", " : "") + unlockName;
                }
            }
            string revealedId = PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetRevealedPlanetIdForCosmicAct(cur.ActId);
            string revealedSuffix = string.IsNullOrEmpty(revealedId)
                ? ""
                : $"ATLAS: {T(PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNamePt(revealedId), PlanetDiscover.Core.Story.PlayerJourneyProgressState.GetBodyDisplayNameEn(revealedId))}";
            string shipSuffix = string.IsNullOrEmpty(unlockedNames)
                ? ""
                : T($"LIBERA NAVES: {unlockedNames}", $"UNLOCKS: {unlockedNames}");
            string extra = string.Join("  ·  ", new List<string> { shipSuffix, revealedSuffix }.FindAll(x => !string.IsNullOrEmpty(x)));
            _rewardsLbl.text = string.IsNullOrEmpty(extra) ? "" : extra;
            _rewardsLbl.style.display = string.IsNullOrEmpty(extra) ? DisplayStyle.None : DisplayStyle.Flex;

            _startActBtn.SetEnabled(curUnlocked);
            CosmicUi.SetButtonIconAndText(
                _startActBtn,
                curUnlocked ? "Textures/UI/Icons/icon_ui_launch_ship" : IconLockPath,
                curUnlocked
                    ? T($"INICIAR {cur.CodeLabel} ({deployedFleet.Count + 1} SUAS NAVES)",
                        $"LAUNCH {cur.CodeLabel} ({deployedFleet.Count + 1} YOUR SHIPS)")
                    : T("COMPLETE O ATO ANTERIOR PRIMEIRO", "COMPLETE PREVIOUS ACT FIRST"),
                17f,
                7f);
        }

        private static string ResolveArchonPortraitPath(PlayableShipDefinition d, bool isBoss)
        {
            if (isBoss && LoadTex(EnemyBossPath) != null) return EnemyBossPath;
            if (d != null)
            {
                if (d.ShipClass == PlayableShipClass.Battlecruiser
                    || d.ShipClass == PlayableShipClass.SiegeDreadnought
                    || d.ShipClass == PlayableShipClass.PlanetaryCapital
                    || d.ShipClass == PlayableShipClass.CosmicFlagship)
                {
                    if (LoadTex(EnemyCruiserPath) != null) return EnemyCruiserPath;
                }
                else if (d.ShipClass == PlayableShipClass.MissileCruiser || d.ShipClass == PlayableShipClass.HeavyBomber)
                {
                    if (LoadTex(EnemyHeavyPath) != null) return EnemyHeavyPath;
                }
                else if (d.ShipClass == PlayableShipClass.SupportFrigate || d.ShipClass == PlayableShipClass.RailArtillery)
                {
                    if (LoadTex(EnemySniperPath) != null) return EnemySniperPath;
                }
                else
                {
                    if (LoadTex(EnemyVoidPath) != null) return EnemyVoidPath;
                    if (LoadTex(EnemyFighterPath) != null) return EnemyFighterPath;
                }
                if (!string.IsNullOrEmpty(d.PortraitResourcePath))
                    return d.PortraitResourcePath;
            }
            return EnemyFighterPath;
        }

        private static void AddRewardChip(VisualElement parent, string iconPath, string label)
        {
            var chip = new VisualElement();
            chip.AddToClassList("cstory-reward-chip");
            var tex = LoadTex(iconPath);
            if (tex != null)
            {
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.AddToClassList("cstory-reward-chip-icon");
                ic.style.backgroundImage = new StyleBackground(tex);
                chip.Add(ic);
            }
            var lbl = new Label(label);
            lbl.AddToClassList("cstory-reward-chip-lbl");
            chip.Add(lbl);
            parent.Add(chip);
        }

        private static void AddTeamPortraitLine(VisualElement parent, string portraitPath, string text, bool isArchon)
        {
            var row = new VisualElement();
            row.AddToClassList("cstory-team-row");
            var tex = LoadTex(portraitPath);
            if (tex != null)
            {
                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.AddToClassList("cstory-team-portrait");
                if (isArchon) img.AddToClassList("cstory-team-portrait--archon");
                img.style.backgroundImage = new StyleBackground(tex);
                row.Add(img);
            }
            var l = new Label(text);
            l.AddToClassList("cstory-team-line");
            l.style.flexShrink = 1;
            l.style.marginBottom = 0;
            row.Add(l);
            parent.Add(row);
        }

        private static void AddTeamLine(VisualElement parent, string text)
        {
            var l = new Label(text);
            l.AddToClassList("cstory-team-line");
            parent.Add(l);
        }
    }
}
