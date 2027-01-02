using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Camada AAA de UI-UX para:
    /// 1) Barra Dinâmica de 2 a 6 Habilidades Únicas exclusivas da Nave Pilotada (todas as 13 naves AAA),
    ///    com ícones gerados, recarga, barra de duração, tooltip de atributos e disparo via clique ou [1..6].
    /// 2) Assinatura visual cinematográfica em <see cref="Painter2D"/> personalizada para cada um dos 15 arquétipos
    ///    de <see cref="ShipSkillUxArchetype"/> (anéis aceleradores de Railgun, esfera armilar, radar de 18 mísseis,
    ///    horizonte de eventos de singularidade, 5 lanças abissais do Devorador de Mundos, etc.).
    /// 3) HUD ao vivo do Modo História Cósmico (Time ANU vs Time Arconte, Onda, Barra de Chefe Cósmico, Rádio da Ponte e Banner de Vitória/Derrota).
    /// </summary>
    public sealed class SpaceShipSkillUxOverlay
    {
        private sealed class ArchetypeCanvasElement : VisualElement
        {
            public ShipSkillUxArchetype Archetype;
            public Color Primary = new Color(0.26f, 0.90f, 1.00f);
            public Color Secondary = new Color(1.00f, 0.82f, 0.30f);
            public float Progress01;
            public float Alpha;

            public ArchetypeCanvasElement()
            {
                pickingMode = PickingMode.Ignore;
                Alpha = 0f;
                Progress01 = 1f;
                style.position = Position.Absolute;
                style.left = 0;
                style.right = 0;
                style.top = 0;
                style.bottom = 0;
                style.display = DisplayStyle.None;
                style.opacity = 0f;
                generateVisualContent += OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                // Efeitos fullscreen de arquétipo desativados para manter a visão da nave e da mira limpa.
                return;
#pragma warning disable CS0162
                float w = contentRect.width;
                float h = contentRect.height;
                if (w < 40f || h < 40f || Progress01 >= 0.99f) return;

                var p = ctx.painter2D;
                float alpha = Progress01 < 0.14f
                    ? (Progress01 / 0.14f)
                    : (Progress01 > 0.72f ? Mathf.Clamp01(1f - (Progress01 - 0.72f) / 0.28f) : 1f);
                float cx = w * 0.5f;
                float cy = h * 0.5f;
                float minDim = Mathf.Min(w, h);
                float t = Progress01;

                Color c1 = new Color(Primary.r, Primary.g, Primary.b, alpha * 0.72f);
                Color c2 = new Color(Secondary.r, Secondary.g, Secondary.b, alpha * 0.58f);

                switch (Archetype)
                {
                    case ShipSkillUxArchetype.RailgunChargeConduit:
                    {
                        // 3 anéis aceleradores dourados + vetor de raio central
                        for (int r = 0; r < 3; r++)
                        {
                            float rad = minDim * (0.14f + r * 0.085f) * (0.75f + t * 0.45f);
                            p.lineWidth = 3.0f - r * 0.5f;
                            p.strokeColor = r == 1 ? c2 : c1;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, 0f, 360f);
                            p.Stroke();
                        }
                        p.lineWidth = 2.4f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.MoveTo(new Vector2(cx - minDim * 0.34f, cy));
                        p.LineTo(new Vector2(cx + minDim * 0.34f, cy));
                        p.Stroke();
                        break;
                    }
                    case ShipSkillUxArchetype.ArmillaryShieldHalo:
                    case ShipSkillUxArchetype.PlanetaryArkCommand:
                    case ShipSkillUxArchetype.FleetResonanceBeacon:
                    {
                        // Esfera armilar rotatória / ressonância de frota
                        float baseRad = minDim * (0.24f + t * 0.10f);
                        for (int k = 0; k < 4; k++)
                        {
                            float angOff = (t * 140f + k * 90f);
                            p.lineWidth = 2.6f;
                            p.strokeColor = (k % 2 == 0) ? c1 : c2;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), baseRad - k * 14f, angOff, angOff + 68f);
                            p.Stroke();
                        }
                        break;
                    }
                    case ShipSkillUxArchetype.MissileSalvoRadar:
                    {
                        // Radar tático AAA estilo Ace Combat / Macross: anéis segmentados, varredura giratória,
                        // vetores curvos de lançamento e 12 retículos diamante com trava ciano/dourada
                        float outerRad = minDim * (0.29f + t * 0.04f);
                        float midRad = minDim * 0.21f;
                        float innerRad = minDim * 0.11f;
                        Color cWhite = new Color(0.88f, 0.98f, 1.00f, alpha * 0.86f);
                        Color cSoft = new Color(Primary.r, Primary.g, Primary.b, alpha * 0.26f);

                        // 1. Anel externo segmentado em 4 quadrantes contra-rotativos
                        for (int q = 0; q < 4; q++)
                        {
                            float startA = q * 90f + t * 55f;
                            p.lineWidth = 2.6f;
                            p.strokeColor = (q % 2 == 0) ? c1 : c2;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), outerRad, startA, startA + 58f);
                            p.Stroke();

                            // Trilha fina de telemetria
                            p.lineWidth = 1.2f;
                            p.strokeColor = cSoft;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), outerRad + 11f, startA + 12f, startA + 76f);
                            p.Stroke();
                        }

                        // 2. Anel intermediário tracejado (12 arcos) + anel interno de mira
                        for (int d = 0; d < 12; d++)
                        {
                            float sa = d * 30f - t * 42f;
                            p.lineWidth = 1.5f;
                            p.strokeColor = cSoft;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), midRad, sa, sa + 16f);
                            p.Stroke();
                        }
                        p.lineWidth = 1.8f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), innerRad, -t * 95f, -t * 95f + 260f);
                        p.Stroke();

                        // 3. Varredura cônica luminosa girando (3 camadas de persistência)
                        float sweepDeg = t * 420f;
                        for (int trail = 0; trail < 3; trail++)
                        {
                            float ta = (sweepDeg - trail * 14f) * Mathf.Deg2Rad;
                            float tailAlpha = alpha * (0.72f - trail * 0.22f);
                            p.lineWidth = 3.0f - trail * 0.8f;
                            p.strokeColor = new Color(Primary.r, Primary.g, Primary.b, tailAlpha);
                            p.BeginPath();
                            p.MoveTo(new Vector2(cx + Mathf.Cos(ta) * (innerRad * 0.5f), cy + Mathf.Sin(ta) * (innerRad * 0.5f)));
                            p.LineTo(new Vector2(cx + Mathf.Cos(ta) * outerRad, cy + Mathf.Sin(ta) * outerRad));
                            p.Stroke();
                        }

                        // 4. Miras cardeais (cruz central vazada) + ticks radiais
                        for (int k = 0; k < 8; k++)
                        {
                            float a = k * (Mathf.PI * 0.25f);
                            float r0 = (k % 2 == 0) ? innerRad * 0.35f : outerRad - 7f;
                            float r1 = (k % 2 == 0) ? innerRad * 0.90f : outerRad + 7f;
                            p.lineWidth = (k % 2 == 0) ? 2.0f : 1.4f;
                            p.strokeColor = (k % 2 == 0) ? cWhite : c1;
                            p.BeginPath();
                            p.MoveTo(new Vector2(cx + Mathf.Cos(a) * r0, cy + Mathf.Sin(a) * r0));
                            p.LineTo(new Vector2(cx + Mathf.Cos(a) * r1, cy + Mathf.Sin(a) * r1));
                            p.Stroke();
                        }

                        // 5. 12 alvos em retículo diamante com arco de trajetória Itano saindo do centro
                        float arcSpread = Mathf.Clamp01(t * 2.2f);
                        for (int m = 0; m < 12; m++)
                        {
                            float baseA = (m / 12f) * Mathf.PI * 2f + t * 0.55f;
                            float pulse = 0.82f + 0.28f * Mathf.Sin(t * 14f + m * 1.15f);
                            float targetRad = (m % 2 == 0) ? outerRad * 0.88f : midRad * 1.06f;
                            Vector2 pt = new Vector2(cx + Mathf.Cos(baseA) * targetRad, cy + Mathf.Sin(baseA) * targetRad);

                            // Curva de vetor de lançamento do míssil (centro -> flanco -> trava)
                            if (m % 2 == 0)
                            {
                                float ctrlAng = baseA + (m % 4 == 0 ? 0.34f : -0.34f);
                                Vector2 ctrlPt = new Vector2(cx + Mathf.Cos(ctrlAng) * (midRad * 0.72f), cy + Mathf.Sin(ctrlAng) * (midRad * 0.72f));
                                Vector2 launchEnd = Vector2.Lerp(new Vector2(cx, cy), pt, arcSpread);
                                p.lineWidth = 1.4f;
                                p.strokeColor = new Color(Secondary.r, Secondary.g, Secondary.b, alpha * 0.36f);
                                p.BeginPath();
                                p.MoveTo(new Vector2(cx + Mathf.Cos(baseA) * 14f, cy + Mathf.Sin(baseA) * 14f));
                                p.QuadraticCurveTo(ctrlPt, launchEnd);
                                p.Stroke();
                            }

                            // Retículo diamante rotativo de trava (Cyan <-> Gold)
                            float dSize = ((m % 2 == 0) ? 9.5f : 6.8f) * pulse;
                            bool lockGold = (m % 3 == 0);
                            p.lineWidth = lockGold ? 2.2f : 1.7f;
                            p.strokeColor = lockGold ? c2 : c1;
                            p.BeginPath();
                            p.MoveTo(new Vector2(pt.x, pt.y - dSize));
                            p.LineTo(new Vector2(pt.x + dSize, pt.y));
                            p.LineTo(new Vector2(pt.x, pt.y + dSize));
                            p.LineTo(new Vector2(pt.x - dSize, pt.y));
                            p.ClosePath();
                            p.Stroke();

                            // Núcleo de trava brilhante
                            if (lockGold)
                            {
                                p.fillColor = cWhite;
                                p.BeginPath();
                                p.Arc(pt, 2.2f * pulse, 0f, 360f);
                                p.Fill();
                            }
                        }
                        break;
                    }
                    case ShipSkillUxArchetype.VoidScytheSlashArc:
                    {
                        // Lâminas gêmeas crescentes cortando a tela
                        float rad = minDim * (0.28f + t * 0.08f);
                        p.lineWidth = 5.0f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), rad, -45f + t * 35f, 75f + t * 35f);
                        p.Stroke();
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), rad, 135f - t * 35f, 255f - t * 35f);
                        p.Stroke();
                        break;
                    }
                    case ShipSkillUxArchetype.ArchonTeslaConduit:
                    case ShipSkillUxArchetype.WorldEaterCataclysm:
                    {
                        // 5 vetores de lanças / relâmpagos convergentes
                        int spokes = Archetype == ShipSkillUxArchetype.WorldEaterCataclysm ? 5 : 4;
                        for (int s = 0; s < spokes; s++)
                        {
                            float a = -Mathf.PI * 0.5f + (s / (float)spokes) * Mathf.PI * 2f + t * 0.5f;
                            Vector2 p0 = new Vector2(cx + Mathf.Cos(a) * minDim * 0.42f, cy + Mathf.Sin(a) * minDim * 0.42f);
                            Vector2 p1 = new Vector2(cx + Mathf.Cos(a + 0.14f) * minDim * 0.25f, cy + Mathf.Sin(a + 0.14f) * minDim * 0.25f);
                            Vector2 p2 = new Vector2(cx + Mathf.Cos(a) * minDim * 0.12f, cy + Mathf.Sin(a) * minDim * 0.12f);
                            p.lineWidth = 3.2f;
                            p.strokeColor = (s % 2 == 0) ? c1 : c2;
                            p.BeginPath();
                            p.MoveTo(p0);
                            p.LineTo(p1);
                            p.LineTo(p2);
                            p.Stroke();
                        }
                        break;
                    }
                    case ShipSkillUxArchetype.SingularityEventHorizon:
                    case ShipSkillUxArchetype.GravityCrushRings:
                    {
                        // Anéis colapsando rumo ao horizonte de eventos
                        for (int r = 0; r < 4; r++)
                        {
                            float phase = Mathf.Repeat(1f - t * 1.6f + r * 0.25f, 1f);
                            float rad = minDim * (0.08f + phase * 0.30f);
                            p.lineWidth = 3.2f * (1f - phase * 0.5f);
                            p.strokeColor = (r % 2 == 0) ? c1 : c2;
                            p.BeginPath();
                            p.Arc(new Vector2(cx, cy), rad, r * 40f, r * 40f + 290f);
                            p.Stroke();
                        }
                        break;
                    }
                    default:
                    {
                        // Prisma / Nanita / Ziggurat / Catedral / Dobra: duplo octógono/halo geométrico
                        float rad = minDim * (0.19f + t * 0.12f);
                        p.lineWidth = 2.8f;
                        p.strokeColor = c1;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), rad, t * 90f, t * 90f + 280f);
                        p.Stroke();
                        p.lineWidth = 2.0f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy), rad * 0.78f, -t * 120f, -t * 120f + 240f);
                        p.Stroke();
                        break;
                    }
                }
#pragma warning restore CS0162
            }
        }

        private sealed class SlotUi
        {
            public int Slot1To6;
            public ShipUniqueSkillDefinition Def;
            public Button Btn;
            public Image Icon;
            public VisualElement CdCurtain;
            public Label CdLbl;
            public Label KeyLbl;
            public Label CostLbl;
            public Label NameLbl;
            public VisualElement BuffFill;
        }

        private static readonly Dictionary<string, Texture2D> IconCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private SpaceFlightWorld3DController _flightCtrl;
        private GameSession _session;
        private Action _onOpenCosmicStory;

        private VisualElement _root;
        private ArchetypeCanvasElement _uxCanvas;
        private VisualElement _uxBanner;
        private Image _uxIcon;
        private Label _uxKicker;
        private Label _uxTitle;
        private Label _uxPhase;
        private VisualElement _uxProgressFill;

        private VisualElement _dockWrap;
        private Label _shipCallsignLbl;
        private Label _shipNameLbl;
        private Label _fleetCountPill;
        private Button _warpMiniBtn;
        private Button _storyMiniBtn;
        private VisualElement _skillsRow;
        private readonly List<SlotUi> _slots = new List<SlotUi>(6);
        private string _renderedShipId = "";
        private GameLanguage _renderedLang = GameLanguage.BR;
        private bool _renderedLangInitialized;
        private float _lastUxBannerTop = -1f;

        private VisualElement _tooltipCard;
        private Label _ttTitle;
        private Label _ttTag;
        private Label _ttDesc;
        private Label _ttStats;

        // Cosmic Story HUD
        private VisualElement _storyHudWrap;
        private Label _storyTitleLbl;
        private Label _storyWaveLbl;
        private Label _storyAnuLbl;
        private Label _storyArchonLbl;
        private VisualElement _storyTugFill;
        private VisualElement _storyTugArchonFill;
        private VisualElement _storyBossBox;
        private Label _storyBossLbl;
        private VisualElement _storyBossHpFill;
        private VisualElement _storyMsDefenseBox;
        private Label _storyMsShieldLbl;
        private VisualElement _storyMsShieldFill;
        private Label _storyMsHpLbl;
        private VisualElement _storyMsHpFill;
        private Label _storyPlayerKillsLbl;

        private VisualElement _radioCard;
        private Image _radioPortraitImg;
        private Label _radioSpeakerLbl;
        private Label _radioMsgLbl;
        private Texture2D _captainBustTex;
        private bool _captainBustLoadTried;

        private VisualElement _resultBackdrop;
        private Label _resultKicker;
        private Label _resultTitle;
        private Label _resultSummary;
        private Button _resultNextBtn;
        private bool _resultDismissed;

        /// <summary>Indica se o rastreador topo-central do Modo História está visível (permite ocultar faixas duplicadas no HUD).</summary>
        public bool IsStoryHudVisible =>
            _storyHudWrap != null
            && _storyHudWrap.style.display != DisplayStyle.None
            && (_root == null || _root.style.display != DisplayStyle.None);

        public void Mount(VisualElement parent, SpaceFlightWorld3DController flightCtrl, GameSession session, Action onOpenCosmicStory)
        {
            Dispose();
            if (parent == null) return;

            _flightCtrl = flightCtrl;
            _session = session;
            _onOpenCosmicStory = onOpenCosmicStory;

            _root = new VisualElement { name = "ArmadaUniqueSkillUxRoot", pickingMode = PickingMode.Ignore };
            _root.AddToClassList("armada-skill-root");

            var sheet = Resources.Load<StyleSheet>("UI/SpaceShipSkillUx");
            if (sheet != null) _root.styleSheets.Add(sheet);

            BuildUxCastOverlay();
            BuildDynamicUniqueSkillDock();
            BuildCosmicStoryHud();

            parent.Add(_root);
            RebuildSlotsForCurrentShip(force: true);
        }

        private void BuildUxCastOverlay()
        {
            var stage = new VisualElement { pickingMode = PickingMode.Ignore };
            stage.AddToClassList("armada-ux-stage");

            _uxCanvas = new ArchetypeCanvasElement();
            stage.Add(_uxCanvas);

            _uxBanner = new VisualElement { pickingMode = PickingMode.Ignore };
            _uxBanner.AddToClassList("armada-ux-banner");
            _uxBanner.style.display = DisplayStyle.None;

            _uxIcon = new Image { pickingMode = PickingMode.Ignore };
            _uxIcon.AddToClassList("armada-ux-icon");
            _uxBanner.Add(_uxIcon);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("armada-ux-info");
            _uxKicker = new Label(LocalizationCatalog.T("HABILIDADE ÚNICA", "UNIQUE SKILL", GameSettingsManager.CurrentLanguage)) { pickingMode = PickingMode.Ignore };
            _uxKicker.AddToClassList("armada-ux-kicker");
            _uxTitle = new Label("") { pickingMode = PickingMode.Ignore };
            _uxTitle.AddToClassList("armada-ux-title");
            _uxPhase = new Label("") { pickingMode = PickingMode.Ignore };
            _uxPhase.AddToClassList("armada-ux-phase");
            var progBg = new VisualElement { pickingMode = PickingMode.Ignore };
            progBg.AddToClassList("armada-ux-progress-bg");
            _uxProgressFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _uxProgressFill.AddToClassList("armada-ux-progress-fill");
            progBg.Add(_uxProgressFill);

            info.Add(_uxKicker);
            info.Add(_uxTitle);
            info.Add(_uxPhase);
            info.Add(progBg);
            _uxBanner.Add(info);

            stage.Add(_uxBanner);
            _root.Add(stage);
        }

        /// <summary>Dock flutuante de 2 a 6 habilidades únicas da nave pilotada acima da barra central de vitais.</summary>
        public static readonly bool ShowFloatingUniqueSkillDock = true;

        private void BuildDynamicUniqueSkillDock()
        {
            _dockWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            _dockWrap.AddToClassList("armada-dock-wrap");
            _dockWrap.style.bottom = 198;
            if (!ShowFloatingUniqueSkillDock)
                _dockWrap.style.display = DisplayStyle.None;

            _tooltipCard = new VisualElement { pickingMode = PickingMode.Ignore };
            _tooltipCard.AddToClassList("armada-skill-tooltip");
            _tooltipCard.style.display = DisplayStyle.None;
            _ttTitle = new Label("") { pickingMode = PickingMode.Ignore };
            _ttTitle.AddToClassList("armada-tt-title");
            _ttTag = new Label("") { pickingMode = PickingMode.Ignore };
            _ttTag.AddToClassList("armada-tt-tag");
            _ttDesc = new Label("") { pickingMode = PickingMode.Ignore };
            _ttDesc.AddToClassList("armada-tt-desc");
            _ttStats = new Label("") { pickingMode = PickingMode.Ignore };
            _ttStats.AddToClassList("armada-tt-stats");
            _tooltipCard.Add(_ttTitle);
            _tooltipCard.Add(_ttTag);
            _tooltipCard.Add(_ttDesc);
            _tooltipCard.Add(_ttStats);
            _dockWrap.Add(_tooltipCard);

            var strip = new VisualElement { pickingMode = PickingMode.Position };
            strip.AddToClassList("armada-ship-strip");

            _shipCallsignLbl = new Label("ANU-00");
            _shipCallsignLbl.AddToClassList("armada-ship-callsign");
            _shipNameLbl = new Label(LocalizationCatalog.T("Nave-Mãe ANU", "ANU MotherShip", GameSettingsManager.CurrentLanguage));
            _shipNameLbl.AddToClassList("armada-ship-name");
            _fleetCountPill = new Label(LocalizationCatalog.T("FROTA ANU: 0", "ANU FLEET: 0", GameSettingsManager.CurrentLanguage));
            _fleetCountPill.AddToClassList("armada-fleet-pill");

            _warpMiniBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _flightCtrl?.TriggerShipSkill(MothershipSkillId.QuantumWarp);
            }) { text = LocalizationCatalog.T("[TAB] DOBRA", "[TAB] WARP", GameSettingsManager.CurrentLanguage) };
            _warpMiniBtn.AddToClassList("armada-mini-btn");

            _storyMiniBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _onOpenCosmicStory?.Invoke();
            });
            _storyMiniBtn.AddToClassList("armada-mini-btn");
            CosmicUi.SetButtonIconAndText(_storyMiniBtn, "Textures/UI/SpaceCombat/Icons/icon_space_mission_bounty",
                LocalizationCatalog.T("[K] HISTÓRIA CÓSMICA", "[K] COSMIC STORY", GameSettingsManager.CurrentLanguage), 13f, 4f);

            strip.Add(_shipCallsignLbl);
            strip.Add(_shipNameLbl);
            strip.Add(_fleetCountPill);
            strip.Add(_warpMiniBtn);
            strip.Add(_storyMiniBtn);
            _dockWrap.Add(strip);

            _skillsRow = new VisualElement { pickingMode = PickingMode.Position };
            _skillsRow.AddToClassList("armada-skills-row");
            _dockWrap.Add(_skillsRow);

            _root.Add(_dockWrap);
        }

        private VisualElement _resultRewardsRow;
        private Image _resultAnuPortrait;
        private Image _resultArchonPortrait;
        private string _lastResultRewardsActId = "";

        private void BuildCosmicStoryHud()
        {
            var lang = GameSettingsManager.CurrentLanguage;
            _storyHudWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            _storyHudWrap.AddToClassList("story-hud-wrap");
            _storyHudWrap.style.display = DisplayStyle.None;

            var card = new VisualElement { pickingMode = PickingMode.Position };
            card.AddToClassList("story-hud-card");

            var trackerPanelTex = LoadSkillIcon("Textures/UI/SpaceCombat/hud_cosmic_story_tracker_panel");
            if (trackerPanelTex != null)
            {
                var cPanel = new Image
                {
                    pickingMode = PickingMode.Ignore,
                    image = trackerPanelTex,
                    scaleMode = ScaleMode.StretchToFill
                };
                cPanel.AddToClassList("story-card-panel-bg");
                card.Add(cPanel);
            }
            else
            {
                card.AddToClassList("story-hud-card--fallback");
                var fallbackFrameTex = LoadSkillIcon("Textures/UI/SpaceCombat/frame_orbital_combat_modal");
                if (fallbackFrameTex != null)
                {
                    var cFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                    cFrame.AddToClassList("story-card-frame-overlay");
                    cFrame.style.backgroundImage = new StyleBackground(fallbackFrameTex);
                    cFrame.style.unitySliceScale = 0.24f;
                    card.Add(cFrame);
                }
            }

            var topRow = new VisualElement();
            topRow.AddToClassList("story-hud-top-row");
            _storyTitleLbl = new Label(LocalizationCatalog.T("MODO HISTÓRIA CÓSMICO", "COSMIC STORY MODE", lang));
            _storyTitleLbl.AddToClassList("story-hud-title");
            _storyWaveLbl = new Label(LocalizationCatalog.T("ONDA 1/2", "WAVE 1/2", lang));
            _storyWaveLbl.AddToClassList("story-hud-wave");
            topRow.Add(_storyTitleLbl);
            topRow.Add(_storyWaveLbl);
            card.Add(topRow);

            var teamsRow = new VisualElement();
            teamsRow.AddToClassList("story-teams-row");

            var anuWrap = new VisualElement();
            anuWrap.AddToClassList("story-team-badge-wrap");
            var anuIcon = LoadSkillIcon("Textures/UI/SpaceCombat/Icons/icon_faction_anu");
            if (anuIcon != null)
            {
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.AddToClassList("story-team-icon");
                ic.style.backgroundImage = new StyleBackground(anuIcon);
                anuWrap.Add(ic);
            }
            _storyAnuLbl = new Label(LocalizationCatalog.T("TIME ANU: 0", "TEAM ANU: 0", lang));
            _storyAnuLbl.AddToClassList("story-team-anu");
            anuWrap.Add(_storyAnuLbl);

            var arcWrap = new VisualElement();
            arcWrap.AddToClassList("story-team-badge-wrap");
            _storyArchonLbl = new Label(LocalizationCatalog.T("ARMADA ARCONTE: 0", "ARCHON ARMADA: 0", lang));
            _storyArchonLbl.AddToClassList("story-team-archon");
            arcWrap.Add(_storyArchonLbl);
            var arcIcon = LoadSkillIcon("Textures/UI/SpaceCombat/Icons/icon_faction_archon");
            if (arcIcon != null)
            {
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.AddToClassList("story-team-icon");
                ic.style.marginRight = 0;
                ic.style.marginLeft = 6;
                ic.style.backgroundImage = new StyleBackground(arcIcon);
                arcWrap.Add(ic);
            }

            teamsRow.Add(anuWrap);
            teamsRow.Add(arcWrap);
            card.Add(teamsRow);

            var tugBg = new VisualElement();
            tugBg.AddToClassList("story-tug-bg");
            _storyTugFill = new VisualElement();
            _storyTugFill.AddToClassList("story-tug-fill");
            _storyTugArchonFill = new VisualElement();
            _storyTugArchonFill.AddToClassList("story-tug-archon-fill");
            tugBg.Add(_storyTugFill);
            tugBg.Add(_storyTugArchonFill);
            card.Add(tugBg);

            _storyBossBox = new VisualElement();
            _storyBossBox.AddToClassList("story-boss-box");
            _storyBossBox.style.display = DisplayStyle.None;
            _storyBossLbl = new Label("BOSS");
            _storyBossLbl.AddToClassList("story-boss-lbl");
            var bBg = new VisualElement();
            bBg.AddToClassList("story-boss-hp-bg");
            _storyBossHpFill = new VisualElement();
            _storyBossHpFill.AddToClassList("story-boss-hp-fill");
            bBg.Add(_storyBossHpFill);
            _storyBossBox.Add(_storyBossLbl);
            _storyBossBox.Add(bBg);
            card.Add(_storyBossBox);

            _storyMsDefenseBox = new VisualElement { pickingMode = PickingMode.Ignore };
            _storyMsDefenseBox.AddToClassList("story-ms-def-box");
            _storyMsDefenseBox.style.display = DisplayStyle.None;

            var msShieldRow = new VisualElement();
            msShieldRow.AddToClassList("story-ms-def-row");
            _storyMsShieldLbl = new Label(LocalizationCatalog.T("ESCUDO NAVE-MÃE: 2000/2000", "MOTHERSHIP SHIELD: 2000/2000", lang));
            _storyMsShieldLbl.AddToClassList("story-ms-def-lbl");
            _storyPlayerKillsLbl = new Label(LocalizationCatalog.T("SEUS ABATES: 0/10", "YOUR KILLS: 0/10", lang));
            _storyPlayerKillsLbl.AddToClassList("story-ms-kills-lbl");
            msShieldRow.Add(_storyMsShieldLbl);
            msShieldRow.Add(_storyPlayerKillsLbl);
            _storyMsDefenseBox.Add(msShieldRow);

            var msShieldBg = new VisualElement();
            msShieldBg.AddToClassList("story-ms-bar-bg");
            _storyMsShieldFill = new VisualElement();
            _storyMsShieldFill.AddToClassList("story-ms-shield-fill");
            msShieldBg.Add(_storyMsShieldFill);
            _storyMsDefenseBox.Add(msShieldBg);

            var msHpRow = new VisualElement();
            msHpRow.AddToClassList("story-ms-def-row");
            _storyMsHpLbl = new Label(LocalizationCatalog.T("VIDA NAVE-MÃE: 5000/5000", "MOTHERSHIP HULL: 5000/5000", lang));
            _storyMsHpLbl.AddToClassList("story-ms-def-lbl");
            msHpRow.Add(_storyMsHpLbl);
            _storyMsDefenseBox.Add(msHpRow);

            var msHpBg = new VisualElement();
            msHpBg.AddToClassList("story-ms-bar-bg");
            _storyMsHpFill = new VisualElement();
            _storyMsHpFill.AddToClassList("story-ms-hp-fill");
            msHpBg.Add(_storyMsHpFill);
            _storyMsDefenseBox.Add(msHpBg);

            card.Add(_storyMsDefenseBox);

            _storyHudWrap.Add(card);
            _root.Add(_storyHudWrap);

            _radioCard = new VisualElement { pickingMode = PickingMode.Ignore };
            _radioCard.AddToClassList("story-radio-card");
            _radioCard.style.display = DisplayStyle.None;
            _radioCard.style.flexDirection = FlexDirection.Row;
            _radioCard.style.alignItems = Align.Center;

            _radioPortraitImg = new Image { pickingMode = PickingMode.Ignore, name = "StoryRadioPortrait" };
            _radioPortraitImg.scaleMode = ScaleMode.ScaleToFit;
            _radioPortraitImg.style.width = 56;
            _radioPortraitImg.style.height = 56;
            _radioPortraitImg.style.flexShrink = 0;
            _radioPortraitImg.style.marginRight = 10;
            _radioPortraitImg.style.borderTopLeftRadius = 8;
            _radioPortraitImg.style.borderTopRightRadius = 8;
            _radioPortraitImg.style.borderBottomLeftRadius = 8;
            _radioPortraitImg.style.borderBottomRightRadius = 8;
            _radioPortraitImg.style.borderTopWidth = 1.5f;
            _radioPortraitImg.style.borderBottomWidth = 1.5f;
            _radioPortraitImg.style.borderLeftWidth = 1.5f;
            _radioPortraitImg.style.borderRightWidth = 1.5f;
            _radioPortraitImg.style.borderTopColor = new Color(0.95f, 0.80f, 0.36f, 0.82f);
            _radioPortraitImg.style.borderBottomColor = new Color(0.95f, 0.80f, 0.36f, 0.82f);
            _radioPortraitImg.style.borderLeftColor = new Color(0.95f, 0.80f, 0.36f, 0.82f);
            _radioPortraitImg.style.borderRightColor = new Color(0.95f, 0.80f, 0.36f, 0.82f);
            _radioPortraitImg.style.backgroundColor = new Color(0.035f, 0.035f, 0.035f, 0.94f);
            _radioPortraitImg.style.display = DisplayStyle.None;

            var radioTextCol = new VisualElement { pickingMode = PickingMode.Ignore };
            radioTextCol.style.flexGrow = 1;
            radioTextCol.style.flexShrink = 1;
            radioTextCol.style.minWidth = 0;

            _radioSpeakerLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _radioSpeakerLbl.AddToClassList("story-radio-speaker");
            _radioMsgLbl = new Label("") { pickingMode = PickingMode.Ignore };
            _radioMsgLbl.AddToClassList("story-radio-msg");
            radioTextCol.Add(_radioSpeakerLbl);
            radioTextCol.Add(_radioMsgLbl);

            _radioCard.Add(_radioPortraitImg);
            _radioCard.Add(radioTextCol);
            _root.Add(_radioCard);

            _resultBackdrop = new VisualElement { pickingMode = PickingMode.Position };
            _resultBackdrop.AddToClassList("story-result-backdrop");
            _resultBackdrop.style.display = DisplayStyle.None;

            var resCard = new VisualElement();
            resCard.AddToClassList("story-result-card");

            var resBgTex = LoadSkillIcon("Textures/UI/CosmicStory/bg_cosmic_story_result")
                           ?? LoadSkillIcon("Textures/UI/CosmicStory/bg_cosmic_story_campaign");
            if (resBgTex != null)
            {
                var rBg = new VisualElement { pickingMode = PickingMode.Ignore };
                rBg.AddToClassList("story-result-bg-art");
                rBg.style.backgroundImage = new StyleBackground(resBgTex);
                resCard.Add(rBg);
            }

            var cardFrameTex = LoadSkillIcon("Textures/UI/CosmicStory/frame_cosmic_story_modal")
                               ?? LoadSkillIcon("Textures/UI/SpaceCombat/frame_orbital_combat_modal");
            if (cardFrameTex != null)
            {
                var rFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                rFrame.AddToClassList("story-card-frame-overlay");
                rFrame.style.backgroundImage = new StyleBackground(cardFrameTex);
                rFrame.style.unitySliceScale = 0.24f;
                resCard.Add(rFrame);
            }

            _resultKicker = new Label(LocalizationCatalog.T("MODO HISTÓRIA CÓSMICO", "COSMIC STORY MODE", lang));
            _resultKicker.AddToClassList("story-result-kicker");
            _resultTitle = new Label(LocalizationCatalog.T("VITÓRIA ÉPICA", "EPIC VICTORY", lang));
            _resultTitle.AddToClassList("story-result-title");

            var portraitsRow = new VisualElement();
            portraitsRow.AddToClassList("story-result-portraits-row");
            _resultAnuPortrait = new Image { pickingMode = PickingMode.Ignore };
            _resultAnuPortrait.AddToClassList("story-result-portrait");
            var vsLbl = new Label("VS") { pickingMode = PickingMode.Ignore };
            vsLbl.AddToClassList("story-result-vs");
            _resultArchonPortrait = new Image { pickingMode = PickingMode.Ignore };
            _resultArchonPortrait.AddToClassList("story-result-portrait");
            _resultArchonPortrait.AddToClassList("story-result-portrait--archon");
            portraitsRow.Add(_resultAnuPortrait);
            portraitsRow.Add(vsLbl);
            portraitsRow.Add(_resultArchonPortrait);

            _resultSummary = new Label("");
            _resultSummary.AddToClassList("story-result-summary");

            _resultRewardsRow = new VisualElement();
            _resultRewardsRow.AddToClassList("story-result-rewards-row");

            var actions = new VisualElement();
            actions.AddToClassList("story-result-actions");

            _resultNextBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _resultDismissed = true;
                _resultBackdrop.style.display = DisplayStyle.None;
                if (IsAct1DockVictory())
                    _flightCtrl?.DockAndBoardMotherShipNow();
                else
                    _onOpenCosmicStory?.Invoke();
            });
            _resultNextBtn.AddToClassList("story-result-btn");
            CosmicUi.SetButtonIconAndText(_resultNextBtn, "Textures/UI/Icons/icon_ui_launch_ship",
                LocalizationCatalog.T("SELECIONAR PRÓXIMO ATO", "SELECT NEXT ACT", lang), 15f, 6f);

            var patrolBtn = new Button(() =>
            {
                UIInputBlocker.SwallowPointer();
                _resultDismissed = true;
                _resultBackdrop.style.display = DisplayStyle.None;
                _flightCtrl?.AbortCosmicStoryBattle();
            }) { text = LocalizationCatalog.T("CONTINUAR NO ESPAÇO", "CONTINUE IN SPACE", lang) };
            patrolBtn.AddToClassList("story-result-btn");
            patrolBtn.AddToClassList("story-result-btn--cyan");

            actions.Add(_resultNextBtn);
            actions.Add(patrolBtn);

            resCard.Add(_resultKicker);
            resCard.Add(_resultTitle);
            resCard.Add(portraitsRow);
            resCard.Add(_resultSummary);
            resCard.Add(_resultRewardsRow);
            resCard.Add(actions);
            _resultBackdrop.Add(resCard);
            _root.Add(_resultBackdrop);
        }

        private void RebuildSlotsForCurrentShip(bool force = false)
        {
            if (_skillsRow == null) return;
            var ship = _session != null ? _session.GetActivePilotShip() : PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);
            string shipId = ship != null ? ship.ShipId : PlayableShipCatalog.DefaultShipId;
            var lang = GameSettingsManager.CurrentLanguage;
            if (!force
                && _renderedLangInitialized
                && _renderedLang == lang
                && string.Equals(_renderedShipId, shipId, StringComparison.OrdinalIgnoreCase))
                return;

            _renderedShipId = shipId;
            _renderedLang = lang;
            _renderedLangInitialized = true;
            _skillsRow.Clear();
            _slots.Clear();

            bool en = LocalizationCatalog.IsEnglishLike(lang);
            if (_uxKicker != null)
                _uxKicker.text = LocalizationCatalog.T("HABILIDADE ÚNICA", "UNIQUE SKILL", lang);
            if (_warpMiniBtn != null)
                _warpMiniBtn.text = LocalizationCatalog.T("[TAB] DOBRA", "[TAB] WARP", lang);
            if (_storyMiniBtn != null)
            {
                CosmicUi.SetButtonIconAndText(_storyMiniBtn, "Textures/UI/SpaceCombat/Icons/icon_space_mission_bounty",
                    LocalizationCatalog.T("[K] HISTÓRIA CÓSMICA", "[K] COSMIC STORY", lang), 13f, 4f);
            }
            if (ship != null)
            {
                _shipCallsignLbl.text = ship.Callsign;
                _shipNameLbl.text = LocalizationCatalog.T(ship.NamePt, ship.NameEn, lang);
            }

            var skills = ShipUniqueSkillCatalog.GetSkillsForShip(shipId);
            for (int i = 0; i < skills.Count; i++)
            {
                var def = skills[i];
                int slotNum = def.KeySlot;
                Color accent = ParseHex(def.AccentHex, new Color(0.28f, 0.90f, 1.00f));

                var btn = new Button(() =>
                {
                    UIInputBlocker.SwallowPointer();
                    _flightCtrl?.TriggerUniqueShipSkill(slotNum);
                });
                btn.AddToClassList("armada-skill-slot");
                btn.style.borderTopColor = accent;
                btn.style.borderBottomColor = accent;
                btn.style.borderLeftColor = accent;
                btn.style.borderRightColor = accent;

                var iconBox = new VisualElement { pickingMode = PickingMode.Ignore };
                iconBox.AddToClassList("armada-skill-icon-box");

                var iconImg = new Image { pickingMode = PickingMode.Ignore, image = LoadSkillIcon(def.IconResourcePath) };
                iconImg.AddToClassList("armada-skill-icon");
                iconBox.Add(iconImg);

                var curtain = new VisualElement { pickingMode = PickingMode.Ignore };
                curtain.AddToClassList("armada-skill-cd-curtain");
                curtain.style.height = Length.Percent(0f);
                iconBox.Add(curtain);

                var cdLbl = new Label("") { pickingMode = PickingMode.Ignore };
                cdLbl.AddToClassList("armada-skill-cd-text");
                iconBox.Add(cdLbl);

                var keyLbl = new Label($"[SHIFT+{slotNum}]") { pickingMode = PickingMode.Ignore };
                keyLbl.AddToClassList("armada-skill-key");
                var costLbl = new Label($"{Mathf.RoundToInt(def.EnergyCost)}E") { pickingMode = PickingMode.Ignore };
                costLbl.AddToClassList("armada-skill-cost");

                var nameLbl = new Label(def.GetName(en)) { pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("armada-skill-name");

                var buffBg = new VisualElement { pickingMode = PickingMode.Ignore };
                buffBg.AddToClassList("armada-skill-buff-bg");
                var buffFill = new VisualElement { pickingMode = PickingMode.Ignore };
                buffFill.AddToClassList("armada-skill-buff-fill");
                buffFill.style.backgroundColor = accent;
                buffBg.Add(buffFill);

                btn.Add(iconBox);
                btn.Add(keyLbl);
                btn.Add(costLbl);
                btn.Add(nameLbl);
                btn.Add(buffBg);

                var capturedDef = def;
                btn.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(capturedDef));
                btn.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());

                _skillsRow.Add(btn);
                _slots.Add(new SlotUi
                {
                    Slot1To6 = slotNum,
                    Def = def,
                    Btn = btn,
                    Icon = iconImg,
                    CdCurtain = curtain,
                    CdLbl = cdLbl,
                    KeyLbl = keyLbl,
                    CostLbl = costLbl,
                    NameLbl = nameLbl,
                    BuffFill = buffFill
                });
            }
        }

        private void ShowTooltip(ShipUniqueSkillDefinition def)
        {
            if (def == null || _tooltipCard == null) return;
            var lang = GameSettingsManager.CurrentLanguage;
            bool en = LocalizationCatalog.IsEnglishLike(lang);
            _ttTitle.text = $"[SHIFT+{def.KeySlot}] {def.GetName(en)}";
            _ttTag.text = def.GetShortTag(en);
            _ttDesc.text = def.GetDescription(en);
            _ttStats.text = LocalizationCatalog.T(
                $"Energia: {def.EnergyCost:0} · Recarga: {def.CooldownSeconds:0.0}s · Dano x{def.DamageMultiplier:0.0} · Alcance: {def.RangeMeters:0}m",
                $"Energy: {def.EnergyCost:0} · CD: {def.CooldownSeconds:0.0}s · DMG x{def.DamageMultiplier:0.0} · Range: {def.RangeMeters:0}m",
                lang);
            _tooltipCard.style.display = DisplayStyle.Flex;
        }

        private void HideTooltip()
        {
            if (_tooltipCard != null)
                _tooltipCard.style.display = DisplayStyle.None;
        }

        public void Sync(float dt)
        {
            if (_root == null || _flightCtrl == null) return;

            RebuildSlotsForCurrentShip(force: false);

            var state = _flightCtrl.ActiveUniqueSkills;
            var lang = GameSettingsManager.CurrentLanguage;
            bool en = LocalizationCatalog.IsEnglishLike(lang);

            if (_fleetCountPill != null)
            {
                _fleetCountPill.text = LocalizationCatalog.T(
                    $"FROTA: {_flightCtrl.AliveAlliedFleetCount} NAVES ({_flightCtrl.DeployedPlayerHangarShipCount} DO HANGAR)",
                    $"FLEET: {_flightCtrl.AliveAlliedFleetCount} SHIPS ({_flightCtrl.DeployedPlayerHangarShipCount} HANGAR)",
                    lang);
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                float cd = state.GetCooldownForSlot1Based(s.Slot1To6);
                float maxCd = Mathf.Max(0.1f, s.Def.CooldownSeconds);
                float buffFrac = state.GetBuffNormalizedForSlot1Based(s.Slot1To6);

                if (cd > 0.05f)
                {
                    s.CdCurtain.style.height = Length.Percent(Mathf.Clamp01(cd / maxCd) * 100f);
                    s.CdLbl.text = cd >= 10f ? $"{cd:0}" : $"{cd:0.0}";
                    s.Btn.AddToClassList("armada-skill-slot--cd");
                }
                else
                {
                    s.CdCurtain.style.height = Length.Percent(0f);
                    s.CdLbl.text = "";
                    s.Btn.RemoveFromClassList("armada-skill-slot--cd");
                }

                s.BuffFill.style.width = Length.Percent(buffFrac * 100f);
                s.Btn.EnableInClassList("armada-skill-slot--active", buffFrac > 0.02f);
            }

            if (_uxCanvas != null)
            {
                _uxCanvas.style.display = DisplayStyle.None;
                _uxCanvas.style.opacity = 0f;
                _uxCanvas.Alpha = 0f;
                _uxCanvas.Progress01 = 1f;
            }

            var lastSkill = state.LastTriggeredSkill;
            float elapsed = state.LastTriggeredElapsed;
            float dispDur = Mathf.Max(0.5f, state.LastTriggeredDisplayDuration);
            if (lastSkill != null && elapsed < dispDur)
            {
                float progress = Mathf.Clamp01(elapsed / dispDur);
                Color pCol = ParseHex(lastSkill.AccentHex, new Color(0.28f, 0.90f, 1.00f));

                _uxBanner.style.display = DisplayStyle.Flex;
                float bannerTop = 278f;
                if (_root != null && _storyHudWrap != null && _storyHudWrap.style.display != DisplayStyle.None && !float.IsNaN(_storyHudWrap.worldBound.height) && _storyHudWrap.worldBound.height > 10f)
                {
                    float rootTop = float.IsNaN(_root.worldBound.yMin) ? 0f : _root.worldBound.yMin;
                    bannerTop = Mathf.Max(bannerTop, (_storyHudWrap.worldBound.yMax - rootTop) + 8f);
                }
                if (Mathf.Abs(bannerTop - _lastUxBannerTop) > 0.5f)
                {
                    _lastUxBannerTop = bannerTop;
                    _uxBanner.style.top = bannerTop;
                }
                _uxBanner.style.borderTopColor = pCol;
                _uxBanner.style.borderBottomColor = pCol;
                _uxBanner.style.borderLeftColor = pCol;
                _uxBanner.style.borderRightColor = pCol;
                _uxIcon.image = LoadSkillIcon(lastSkill.IconResourcePath);
                _uxKicker.text = $"[SHIFT+{lastSkill.KeySlot}] {lastSkill.GetShortTag(en)}";
                _uxTitle.text = lastSkill.GetName(en).ToUpperInvariant();

                var phases = lastSkill.GetPhaseNames(en);
                int pIdx = phases != null && phases.Length > 0
                    ? Mathf.Clamp(Mathf.FloorToInt(progress * phases.Length), 0, phases.Length - 1)
                    : 0;
                _uxPhase.text = (phases != null && phases.Length > 0)
                    ? $"{LocalizationCatalog.T("FASE", "PHASE", lang)} {pIdx + 1}/{phases.Length} · {phases[pIdx]}"
                    : "";
                _uxProgressFill.style.width = Length.Percent((1f - progress) * 100f);
                _uxProgressFill.style.backgroundColor = pCol;
            }
            else
            {
                if (_uxBanner.style.display != DisplayStyle.None)
                {
                    _uxBanner.style.display = DisplayStyle.None;
                }
            }

            SyncCosmicStoryHud(lang);
        }

        private void SyncCosmicStoryHud(GameLanguage lang)
        {
            bool storyOn = _flightCtrl.IsCosmicStoryBattleActive && _flightCtrl.ActiveCosmicStoryAct != null;
            _storyHudWrap.style.display = storyOn ? DisplayStyle.Flex : DisplayStyle.None;

            if (storyOn)
            {
                var act = _flightCtrl.ActiveCosmicStoryAct;
                _storyTitleLbl.text = $"{act.CodeLabel} · {LocalizationCatalog.T(act.TitlePt, act.TitleEn, lang)}";
                _storyWaveLbl.text = LocalizationCatalog.T(
                    $"ONDA {_flightCtrl.CosmicStoryCurrentWave}/{_flightCtrl.CosmicStoryTotalWaves}",
                    $"WAVE {_flightCtrl.CosmicStoryCurrentWave}/{_flightCtrl.CosmicStoryTotalWaves}", lang);
                _storyAnuLbl.text = LocalizationCatalog.T(
                    $"TIME ANU: {_flightCtrl.CosmicStoryTeamAnuAlive}",
                    $"TEAM ANU: {_flightCtrl.CosmicStoryTeamAnuAlive}", lang);
                _storyArchonLbl.text = LocalizationCatalog.T(
                    $"ARMADA ARCONTE: {_flightCtrl.CosmicStoryTeamArchonAlive}",
                    $"ARCHON ARMADA: {_flightCtrl.CosmicStoryTeamArchonAlive}", lang);

                int anuAlive = Mathf.Max(0, _flightCtrl.CosmicStoryTeamAnuAlive);
                int archonAlive = Mathf.Max(0, _flightCtrl.CosmicStoryTeamArchonAlive);
                int total = anuAlive + archonAlive;
                if (total <= 0)
                {
                    _storyTugFill.style.width = Length.Percent(0f);
                    if (_storyTugArchonFill != null) _storyTugArchonFill.style.display = DisplayStyle.None;
                }
                else
                {
                    _storyTugFill.style.width = Length.Percent(Mathf.Clamp01(anuAlive / (float)total) * 100f);
                    if (_storyTugArchonFill != null)
                        _storyTugArchonFill.style.display = archonAlive > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                }

                _storyBossBox.style.display = _flightCtrl.CosmicStoryBossAlive ? DisplayStyle.Flex : DisplayStyle.None;
                if (_flightCtrl.CosmicStoryBossAlive)
                {
                    _storyBossLbl.text = $"BOSS: {_flightCtrl.CosmicStoryActiveBossName} ({Mathf.RoundToInt(_flightCtrl.CosmicStoryActiveBossHpNormalized * 100f)}%)";
                    _storyBossHpFill.style.width = Length.Percent(_flightCtrl.CosmicStoryActiveBossHpNormalized * 100f);
                }

                bool msDef = _flightCtrl.IsMothershipDefenseMissionActive;
                if (_storyMsDefenseBox != null)
                {
                    _storyMsDefenseBox.style.display = msDef ? DisplayStyle.Flex : DisplayStyle.None;
                    if (msDef)
                    {
                        float sCur = Mathf.Ceil(_flightCtrl.MothershipDefenseShield);
                        float sMax = Mathf.Max(1f, _flightCtrl.MothershipDefenseMaxShield);
                        float hCur = Mathf.Ceil(_flightCtrl.MothershipDefenseHp);
                        float hMax = Mathf.Max(1f, _flightCtrl.MothershipDefenseMaxHp);
                        float hPct = _flightCtrl.MothershipDefenseHpNormalized;
                        _storyMsShieldLbl.text = LocalizationCatalog.T(
                            $"ESCUDO NAVE-MÃE: {sCur:0}/{sMax:0}",
                            $"MOTHERSHIP SHIELD: {sCur:0}/{sMax:0}", lang);
                        _storyMsShieldFill.style.width = Length.Percent(_flightCtrl.MothershipDefenseShieldNormalized * 100f);
                        _storyMsHpLbl.text = LocalizationCatalog.T(
                            $"VIDA NAVE-MÃE: {hCur:0}/{hMax:0}",
                            $"MOTHERSHIP HULL: {hCur:0}/{hMax:0}", lang);
                        _storyMsHpFill.style.width = Length.Percent(hPct * 100f);
                        _storyMsHpFill.style.backgroundColor = hPct < 0.30f
                            ? new Color(1.00f, 0.24f, 0.34f)
                            : (hPct < 0.60f ? new Color(1.00f, 0.72f, 0.22f) : new Color(0.28f, 0.91f, 0.64f));
                        bool hasKillQuota = _flightCtrl.CosmicStoryPlayerKillsRequired > 0;
                        _storyPlayerKillsLbl.style.display = hasKillQuota ? DisplayStyle.Flex : DisplayStyle.None;
                        if (hasKillQuota)
                        {
                            _storyPlayerKillsLbl.text = LocalizationCatalog.T(
                                $"SEUS ABATES: {_flightCtrl.CosmicStoryPlayerKills}/{_flightCtrl.CosmicStoryPlayerKillsRequired}",
                                $"YOUR KILLS: {_flightCtrl.CosmicStoryPlayerKills}/{_flightCtrl.CosmicStoryPlayerKillsRequired}", lang);
                        }
                    }
                }

                bool suppressedByCaptainModal = CaptainMissionModalOverlay.IsAnyOpen
                    || _flightCtrl.LastCosmicMissionCompletionEvent != null;
                if (_flightCtrl.CosmicStoryBattleResolved && !_flightCtrl.IsAct1CutscenePlaying && !_resultDismissed && !suppressedByCaptainModal)
                {
                    _resultBackdrop.style.display = DisplayStyle.Flex;
                    _resultTitle.text = _flightCtrl.CosmicStoryVictory
                        ? LocalizationCatalog.T("VITÓRIA CÓSMICA ÉPICA!", "EPIC COSMIC VICTORY!", lang)
                        : (msDef
                            ? LocalizationCatalog.T("NAVE-MÃE AVARIADA", "MOTHERSHIP DESTROYED", lang)
                            : LocalizationCatalog.T("NAVE-MÃE AVARIADA", "FLAGSHIP DISABLED", lang));
                    _resultSummary.text = LocalizationCatalog.TranslateText(_flightCtrl.LastCosmicStoryCompletion.SummaryMessage ?? "", lang);

                    if (_resultAnuPortrait != null)
                    {
                        var pShip = _session != null ? _session.GetActivePilotShip() : PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);
                        _resultAnuPortrait.image = LoadSkillIcon(pShip?.PortraitResourcePath);
                    }
                    if (_resultArchonPortrait != null)
                    {
                        _resultArchonPortrait.image = LoadSkillIcon("Textures/UI/Ships/Enemies/enemy_leviathan_dreadnought")
                                                      ?? LoadSkillIcon("Textures/UI/Ships/Enemies/enemy_archon_cruiser");
                    }

                    if (_resultRewardsRow != null && !string.Equals(_lastResultRewardsActId, act.ActId, StringComparison.Ordinal))
                    {
                        _lastResultRewardsActId = act.ActId;
                        _resultRewardsRow.Clear();
                        if (_flightCtrl.CosmicStoryVictory)
                        {
                            AddResultRewardChip(_resultRewardsRow, CosmicTheme.IconSovereignCoin3D, $"+{act.RewardSovereigns:N0} SOB");
                            AddResultRewardChip(_resultRewardsRow, "Textures/UI/Items/res_metals", $"+{act.RewardMetals} Met");
                            AddResultRewardChip(_resultRewardsRow, "Textures/UI/Items/res_minerals", $"+{act.RewardMinerals} Min");
                            AddResultRewardChip(_resultRewardsRow, "Textures/UI/Items/res_organic", $"+{act.RewardOrganic} Org");
                        }
                    }

                    if (_resultNextBtn != null)
                    {
                        CosmicUi.SetButtonIconAndText(
                            _resultNextBtn,
                            "Textures/UI/Icons/icon_ui_launch_ship",
                            IsAct1DockVictory()
                                ? LocalizationCatalog.T("EMBARCAR NA NAVE-MÃE [F]", "BOARD MOTHERSHIP [F]", lang)
                                : LocalizationCatalog.T("SELECIONAR PRÓXIMO ATO", "SELECT NEXT ACT", lang),
                            15f, 6f);
                    }
                }
                else if (!_flightCtrl.CosmicStoryBattleResolved || _flightCtrl.IsAct1CutscenePlaying || suppressedByCaptainModal)
                {
                    if (!_flightCtrl.CosmicStoryBattleResolved)
                    {
                        _resultDismissed = false;
                        _lastResultRewardsActId = "";
                    }
                    _resultBackdrop.style.display = DisplayStyle.None;
                }
            }
            else
            {
                if (_storyMsDefenseBox != null) _storyMsDefenseBox.style.display = DisplayStyle.None;
                _resultDismissed = false;
                _lastResultRewardsActId = "";
                _resultBackdrop.style.display = DisplayStyle.None;
            }

            bool showRadio = _flightCtrl.RadioDisplayTimer > 0.05f && !string.IsNullOrEmpty(_flightCtrl.LastRadioMessage);
            _radioCard.style.display = showRadio ? DisplayStyle.Flex : DisplayStyle.None;
            if (showRadio)
            {
                string speaker = _flightCtrl.LastRadioSpeaker ?? "";
                Color accentColor = ParseHex(_flightCtrl.LastRadioAccentHex, new Color(0.22f, 0.88f, 1.00f));
                bool isCaptain = CaptainAldenVanceCatalog.IsMothershipBridgeSpeaker(speaker);
                if (isCaptain && _captainBustTex == null && !_captainBustLoadTried)
                {
                    _captainBustLoadTried = true;
                    _captainBustTex = Resources.Load<Texture2D>(CaptainAldenVanceCatalog.PortraitBustResource);
                }
                bool showPortrait = isCaptain && _captainBustTex != null;
                if (_radioPortraitImg != null)
                {
                    _radioPortraitImg.style.display = showPortrait ? DisplayStyle.Flex : DisplayStyle.None;
                    if (showPortrait)
                    {
                        if (_radioPortraitImg.image != _captainBustTex)
                            _radioPortraitImg.image = _captainBustTex;
                        _radioPortraitImg.style.borderTopColor = accentColor;
                        _radioPortraitImg.style.borderBottomColor = accentColor;
                        _radioPortraitImg.style.borderLeftColor = accentColor;
                        _radioPortraitImg.style.borderRightColor = accentColor;
                    }
                    else
                    {
                        _radioPortraitImg.image = null;
                    }
                }
                _radioCard.style.width = showPortrait ? 396 : 340;
                _radioSpeakerLbl.text = isCaptain
                    ? CaptainAldenVanceCatalog.ResolveDisplayName(lang.ToString())
                    : speaker;
                _radioMsgLbl.text = _flightCtrl.LastRadioMessage;
                _radioCard.style.borderLeftColor = accentColor;
            }
        }

        private bool IsAct1DockVictory()
        {
            var act = _flightCtrl?.ActiveCosmicStoryAct;
            return _flightCtrl != null
                && _flightCtrl.CosmicStoryVictory
                && act != null
                && string.Equals(act.ActId, CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase);
        }

        private static void AddResultRewardChip(VisualElement parent, string iconPath, string text)
        {
            var chip = new VisualElement();
            chip.AddToClassList("story-result-reward-chip");
            var tex = LoadSkillIcon(iconPath);
            if (tex != null)
            {
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.AddToClassList("story-result-reward-icon");
                ic.style.backgroundImage = new StyleBackground(tex);
                chip.Add(ic);
            }
            var lbl = new Label(text);
            lbl.AddToClassList("story-result-reward-lbl");
            chip.Add(lbl);
            parent.Add(chip);
        }

        private static Texture2D LoadSkillIcon(string resPath)
        {
            if (string.IsNullOrEmpty(resPath)) return null;
            if (IconCache.TryGetValue(resPath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resPath);
            IconCache[resPath] = tex;
            return tex;
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }

        public void SetVisible(bool visible)
        {
            if (_root != null)
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Dispose()
        {
            if (_root != null)
            {
                _root.RemoveFromHierarchy();
                _root = null;
            }
            _slots.Clear();
            _renderedShipId = "";
            _renderedLangInitialized = false;
            _lastUxBannerTop = -1f;
            _flightCtrl = null;
            _session = null;
            _onOpenCosmicStory = null;
            _warpMiniBtn = null;
            _storyMiniBtn = null;
            _radioPortraitImg = null;
            _captainBustTex = null;
            _captainBustLoadTried = false;
        }
    }
}
