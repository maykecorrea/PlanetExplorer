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
    /// Sala de Guerra Full-Screen AAA do **MODO HISTÓRIA CÓSMICO (6 Atos · Batalhas Épicas de Times)**:
    /// - Acessível tanto no Hangar 360° (seleciona Ato e decola com TODA a Frota de Batalha montada)
    ///   quanto diretamente no Espaço 3D ([K] ou botão na barra de skills).
    /// - Exibe os 6 Atos, preview lado-a-lado do Time Aliança ANU (Jogador + Frota Construída + Reforços NPC)
    ///   contra o Time Armada Arconte (Ondas + Bosses Capitânias), recompensas e projetos de naves liberados.
    /// </summary>
    public sealed class CosmicStoryCampaignModalView : MonoBehaviour
    {
        private UIThemeAndPanelManager _uiTheme;
        private GameObject _standaloneDocGo;
        private UIDocument _standaloneDoc;
        private PanelSettings _standalonePs;

        private GameSession _session;
        private Action _onClose;
        private Action<string> _onLaunchStoryAct;
        private Action _onOpenFleetBuilder;

        private VisualElement _backdrop;
        private Label _progressPill;
        private ScrollView _actsScroll;

        private Label _dosTitleLbl;
        private Label _dosSectorLbl;
        private Label _dosBriefingLbl;
        private Label _dosRadioLbl;
        private VisualElement _anuTeamList;
        private VisualElement _archonTeamList;
        private Label _rewardsLbl;
        private Button _startActBtn;

        private string _selectedActId = CosmicStoryCampaignCatalog.Act1Id;
        private bool _built;

        public bool IsOpen => _built && _backdrop != null && _backdrop.style.display == DisplayStyle.Flex;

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

            // Seleciona automaticamente o primeiro Ato ainda não completado!
            var acts = CosmicStoryCampaignCatalog.GetAllActs();
            _selectedActId = acts[0].ActId;
            if (_session?.CosmicStory != null)
            {
                for (int i = 0; i < acts.Count; i++)
                {
                    if (!_session.CosmicStory.IsActCompleted(acts[i].ActId)
                        && CosmicStoryCampaignCatalog.IsActUnlocked(_session.CosmicStory, acts[i].ActId))
                    {
                        _selectedActId = acts[i].ActId;
                        break;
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
            if (_backdrop != null)
            {
                UIInputBlocker.UnregisterPickArea(_backdrop);
                _backdrop.style.display = DisplayStyle.None;
            }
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

            // Backdrop de arte galáctica AAA gerada
            var bgArt = new VisualElement { pickingMode = PickingMode.Ignore };
            bgArt.AddToClassList("cstory-bg-art");
            var bgTex = Resources.Load<Texture2D>("Textures/UI/CosmicStory/bg_cosmic_story_campaign");
            if (bgTex != null) bgArt.style.backgroundImage = new StyleBackground(bgTex);
            _backdrop.Add(bgArt);

            BuildTopBar();
            BuildBody();

            host.Add(_backdrop);
            _built = true;
        }

        private void BuildTopBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("cstory-topbar");

            var left = new VisualElement();
            var kicker = new Label(LocalizationCatalog.T("CAMPANHA ESPACIAL · BATALHAS DE TIMES", "SPACE CAMPAIGN · TEAM FLEET BATTLES"));
            kicker.AddToClassList("cstory-kicker");
            var title = new Label(LocalizationCatalog.T("MODO HISTÓRIA CÓSMICO · GUERRA DE ANU", "COSMIC STORY MODE · WAR OF ANU"));
            title.AddToClassList("cstory-title");
            left.Add(kicker);
            left.Add(title);
            bar.Add(left);

            var right = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _progressPill = new Label("ATOS: 0 / 6");
            _progressPill.AddToClassList("cstory-progress-pill");
            right.Add(_progressPill);

            var closeBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onClose?.Invoke();
            }) { text = LocalizationCatalog.T("✕ FECHAR [ESC]", "✕ CLOSE [ESC]") };
            closeBtn.AddToClassList("cstory-secondary-btn");
            right.Add(closeBtn);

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

            _dosTitleLbl = new Label("");
            _dosTitleLbl.AddToClassList("cstory-dos-title");
            _dosSectorLbl = new Label("");
            _dosSectorLbl.AddToClassList("cstory-dos-sector");
            _dosBriefingLbl = new Label("");
            _dosBriefingLbl.AddToClassList("cstory-dos-briefing");
            _dosRadioLbl = new Label("");
            _dosRadioLbl.AddToClassList("cstory-radio-quote");

            dos.Add(_dosTitleLbl);
            dos.Add(_dosSectorLbl);
            dos.Add(_dosBriefingLbl);
            dos.Add(_dosRadioLbl);

            var teams = new VisualElement();
            teams.AddToClassList("cstory-teams-grid");

            var anuBox = new VisualElement();
            anuBox.AddToClassList("cstory-team-box");
            var anuHdr = new Label(LocalizationCatalog.T("🛡 TIME ALIANÇA ANU (SUA FROTA + ALIADOS)", "🛡 TEAM ANU ALLIANCE (YOUR FLEET + ALLIES)"));
            anuHdr.AddToClassList("cstory-team-hdr");
            _anuTeamList = new VisualElement();
            anuBox.Add(anuHdr);
            anuBox.Add(_anuTeamList);

            var arcBox = new VisualElement();
            arcBox.AddToClassList("cstory-team-box");
            arcBox.AddToClassList("cstory-team-box--archon");
            var arcHdr = new Label(LocalizationCatalog.T("☠ TIME ARMADA ARCONTE (ONDAS & CHEFES)", "☠ TEAM ARCHON ARMADA (WAVES & BOSSES)"));
            arcHdr.AddToClassList("cstory-team-hdr");
            arcHdr.AddToClassList("cstory-team-hdr--archon");
            _archonTeamList = new VisualElement();
            arcBox.Add(arcHdr);
            arcBox.Add(_archonTeamList);

            teams.Add(anuBox);
            teams.Add(arcBox);
            dos.Add(teams);

            var rewBar = new VisualElement();
            rewBar.AddToClassList("cstory-rewards-bar");
            _rewardsLbl = new Label("");
            _rewardsLbl.AddToClassList("cstory-rewards-lbl");
            rewBar.Add(_rewardsLbl);
            dos.Add(rewBar);

            var footer = new VisualElement();
            footer.AddToClassList("cstory-footer");

            if (_onOpenFleetBuilder != null)
            {
                var fleetBtn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    Hide();
                    _onOpenFleetBuilder?.Invoke();
                }) { text = LocalizationCatalog.T("⚙ MONTAR FROTA NO HANGAR", "⚙ ASSEMBLE HANGAR FLEET") };
                fleetBtn.AddToClassList("cstory-secondary-btn");
                footer.Add(fleetBtn);
            }

            _startActBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                if (!CosmicStoryCampaignCatalog.IsActUnlocked(_session?.CosmicStory, _selectedActId))
                    return;
                string actToRun = _selectedActId;
                Hide();
                _onLaunchStoryAct?.Invoke(actToRun);
            }) { text = LocalizationCatalog.T("✦ INICIAR BATALHA ÉPICA", "✦ LAUNCH EPIC BATTLE") };
            _startActBtn.AddToClassList("cstory-start-btn");
            footer.Add(_startActBtn);

            dos.Add(footer);
            body.Add(dos);
            _backdrop.Add(body);
        }

        public void RefreshAll()
        {
            bool en = GameSettingsManager.CurrentLanguage == GameLanguage.EN;
            var acts = CosmicStoryCampaignCatalog.GetAllActs();
            var prog = _session?.CosmicStory;

            int doneCount = 0;
            for (int i = 0; i < acts.Count; i++)
                if (prog != null && prog.IsActCompleted(acts[i].ActId)) doneCount++;
            _progressPill.text = en ? $"ACTS CLEARED: {doneCount} / {acts.Count}" : $"ATOS CONCLUÍDOS: {doneCount} / {acts.Count}";

            _actsScroll.Clear();
            for (int i = 0; i < acts.Count; i++)
            {
                var act = acts[i];
                bool completed = prog != null && prog.IsActCompleted(act.ActId);
                bool unlocked = CosmicStoryCampaignCatalog.IsActUnlocked(prog, act.ActId);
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

                string badge = completed ? "✓ CONCLUÍDO" : (unlocked ? "✦ DISPONÍVEL" : "◇ BLOQUEADO");
                var code = new Label($"{act.CodeLabel} · {badge}");
                code.AddToClassList("cstory-act-code");
                var name = new Label(en ? act.TitleEn : act.TitlePt);
                name.AddToClassList("cstory-act-name");
                var sec = new Label($"{(en ? act.SectorNameEn : act.SectorNamePt)} · {act.Waves.Count} Ondas");
                sec.AddToClassList("cstory-act-sector");

                btn.Add(code);
                btn.Add(name);
                btn.Add(sec);
                _actsScroll.Add(btn);
            }

            // Dossiê do Ato Selecionado
            var cur = CosmicStoryCampaignCatalog.GetAct(_selectedActId);
            bool curUnlocked = CosmicStoryCampaignCatalog.IsActUnlocked(prog, cur.ActId);
            _dosTitleLbl.text = $"{cur.CodeLabel} — {(en ? cur.TitleEn : cur.TitlePt)}";
            _dosSectorLbl.text = $"{(en ? cur.SectorNameEn : cur.SectorNamePt)} · {(en ? "Rec. Fleet" : "Frota Rec.")}: {cur.RecommendedFleetSize} naves ({cur.RecommendedFleetPower:N0} Poder)";
            _dosBriefingLbl.text = en ? cur.BriefingEn : cur.BriefingPt;
            _dosRadioLbl.text = $"▸ {cur.OpeningRadioSpeaker}: \"{(en ? cur.OpeningRadioEn : cur.OpeningRadioPt)}\"";

            // Time ANU
            _anuTeamList.Clear();
            var activePilot = _session != null ? _session.GetActivePilotShip() : PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);
            AddTeamLine(_anuTeamList, $"★ {(en ? "FLAGSHIP (YOU)" : "NAVE CAPITÂNIA (VOCÊ)")}: {(en ? activePilot.NameEn : activePilot.NamePt)}");

            var deployedFleet = _session != null ? _session.GetDeployedBattleFleet() : new List<CraftedBattleFleetShip>();
            AddTeamLine(_anuTeamList, en
                ? $"✦ YOUR HANGAR BATTLE FLEET: {deployedFleet.Count} active ships"
                : $"✦ SUA FROTA DO HANGAR: {deployedFleet.Count} naves embarcadas");
            for (int i = 0; i < deployedFleet.Count && i < 6; i++)
            {
                var u = deployedFleet[i];
                var d = PlayableShipCatalog.Get(u.ShipCatalogId);
                AddTeamLine(_anuTeamList, $"   • {u.CustomCallsign} — {(en ? d.NameEn : d.NamePt)} [Mk.{u.UpgradeLevel}]");
            }
            if (deployedFleet.Count > 6)
                AddTeamLine(_anuTeamList, $"   • +{deployedFleet.Count - 6} ...");

            for (int i = 0; i < cur.InitialAlliedTeam.Count; i++)
            {
                var e = cur.InitialAlliedTeam[i];
                var d = PlayableShipCatalog.Get(e.ShipCatalogId);
                AddTeamLine(_anuTeamList, $"◆ {e.Count}× {(en ? d.NameEn : d.NamePt)} (ANU NPC)");
            }

            // Time Arconte
            _archonTeamList.Clear();
            for (int w = 0; w < cur.Waves.Count; w++)
            {
                var wave = cur.Waves[w];
                AddTeamLine(_archonTeamList, en ? $"— WAVE {wave.WaveIndex}/{cur.Waves.Count} —" : $"— ONDA {wave.WaveIndex}/{cur.Waves.Count} —");
                for (int h = 0; h < wave.HostileShips.Count; h++)
                {
                    var hs = wave.HostileShips[h];
                    var d = PlayableShipCatalog.Get(hs.ShipCatalogId);
                    string bossTag = hs.IsBoss ? $" ★ BOSS ({(en ? hs.BossTitleEn : hs.BossTitlePt)})" : "";
                    AddTeamLine(_archonTeamList, $"   • {hs.Count}× {(en ? d.NameEn : d.NamePt)}{bossTag}");
                }
            }

            // Recompensas + Projetos de Naves Desbloqueados
            string unlockedNames = "";
            for (int i = 0; i < cur.UnlockedShipCatalogIds.Count; i++)
            {
                var d = PlayableShipCatalog.Get(cur.UnlockedShipCatalogIds[i]);
                unlockedNames += (i > 0 ? ", " : "") + (en ? d.NameEn : d.NamePt);
            }
            _rewardsLbl.text = en
                ? $"REWARDS: +{cur.RewardSovereigns:N0} SOB · +{cur.RewardMetals} Met · +{cur.RewardMinerals} Min · +{cur.RewardOrganic} Org · +{cur.RewardCrystalDust} Dust | ✦ UNLOCKS SHIPS: {unlockedNames}"
                : $"RECOMPENSAS: +{cur.RewardSovereigns:N0} SOB · +{cur.RewardMetals} Met · +{cur.RewardMinerals} Min · +{cur.RewardOrganic} Org · +{cur.RewardCrystalDust} Pó | ✦ LIBERA NAVES: {unlockedNames}";

            _startActBtn.SetEnabled(curUnlocked);
            _startActBtn.text = curUnlocked
                ? (en ? $"✦ LAUNCH {cur.CodeLabel} ({deployedFleet.Count + 1} YOUR SHIPS)" : $"✦ INICIAR {cur.CodeLabel} ({deployedFleet.Count + 1} SUAS NAVES)")
                : (en ? "◇ COMPLETE PREVIOUS ACT FIRST" : "◇ COMPLETE O ATO ANTERIOR PRIMEIRO");
        }

        private static void AddTeamLine(VisualElement parent, string text)
        {
            var l = new Label(text);
            l.AddToClassList("cstory-team-line");
            parent.Add(l);
        }
    }
}
