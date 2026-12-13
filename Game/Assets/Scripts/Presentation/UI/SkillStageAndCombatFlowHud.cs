using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Snapshot ao vivo da fluidez de combate exibido no widget de Fluxo &amp; Input Buffer.
    /// </summary>
    public struct CombatFlowHudSnapshot
    {
        public bool Visible;
        public float Flow01;
        public string RankLabel;
        public int ComboChain;
        public bool PerfectDodgeCounterActive;
        public float DodgeCooldownRemaining;
        public float DodgeCooldownTotal;
        public bool DodgeInvulnerable;
        public string BufferedActionLabel;
    }

    /// <summary>
    /// HUD AAA Criativo em Unity 6 UI Toolkit + Painter2D (zero alocação por frame, não bloqueia cliques):
    /// 1. Teatro Vivo de 5 a 7 Estágios por Skill — muda completamente a estética visual, geometria Painter2D,
    ///    moldura 9-slice, miniatura da arte do estágio atual e chips de CLIMA / SOLO / AMBIENTE / GRAVIDADE-TEMPO
    ///    conforme os 17 arquétipos exclusivos de UI-UX (<see cref="SkillUiUxStyle"/>).
    /// 2. Véu Periférico Full-Screen de Atmosfera &amp; Distorção Temporal (Astrolábio girando + ponteiro de gravidade
    ///    em Magias de Tempo, Retículo Orbital em Atirador/Lançador, Sismógrafo em Terraformador, Equalizador 32-Bandas
    ///    em Sintetizador/Tecelã, Asas de Borboleta em ANU, Flash de Esquiva Perfeita, etc.).
    /// 3. Widget de Fluxo de Combate (Rank D→ANU, Combo, Esquiva/i-frames e indicador do Input Buffer ativo).
    /// </summary>
    public sealed class SkillStageAndCombatFlowHud : MonoBehaviour
    {
        private static SkillStageAndCombatFlowHud _instance;
        private static CombatFlowHudSnapshot _flowSnapshot;
        private static float _perfectDodgeFlashTimer;
        private static bool _useEnglish;

        private UIDocument _doc;
        private PanelSettings _panelSettings;
        private VisualElement _root;
        private VisualElement _screenVeil;
        private VisualElement _stageCard;
        private VisualElement _artThumb;
        private VisualElement _sigilPainter;
        private VisualElement _stepperCanvas;
        private Label _titleLabel;
        private Label _archetypeLabel;
        private Label _stepCaption;
        private Label _chipWeather;
        private Label _chipGround;
        private Label _chipEnv;
        private Label _chipTemporal;

        private VisualElement _flowWidget;
        private Label _flowRankBadge;
        private Label _flowComboLabel;
        private VisualElement _flowBarCanvas;
        private Label _flowStatusLine;
        private Label _flowBufferPill;

        private readonly Dictionary<string, Texture2D> _thumbCache = new Dictionary<string, Texture2D>(24);
        private string _lastArtKey = "";
        private int _lastStageIndex = -1;
        private int _lastSeqId = -1;
        private float _animTime;
        private float _cardAlpha;

        public static bool IsActive => _instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _flowSnapshot = default;
            _perfectDodgeFlashTimer = 0f;
        }

        public static SkillStageAndCombatFlowHud EnsureActive()
        {
            if (_instance != null) return _instance;
            if (!Application.isPlaying) return null;
            var go = new GameObject("_PlanetDiscover_SkillStageAndCombatFlowHud");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SkillStageAndCombatFlowHud>();
            _instance.BuildUi();
            return _instance;
        }

        public static void PublishCombatFlow(CombatFlowHudSnapshot snapshot, bool english = false)
        {
            _flowSnapshot = snapshot;
            _useEnglish = english;
            if (Application.isPlaying && (snapshot.Visible || snapshot.ComboChain > 0 || !string.IsNullOrEmpty(snapshot.BufferedActionLabel)))
                EnsureActive();
        }

        public static void NotifyPerfectDodgeFlash()
        {
            _perfectDodgeFlashTimer = 0.72f;
            if (Application.isPlaying) EnsureActive();
        }

        private void BuildUi()
        {
            _doc = gameObject.AddComponent<UIDocument>();
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = 9350;
            _doc.panelSettings = _panelSettings;

            _root = _doc.rootVisualElement;
            _root.name = "SkillStageHudRoot";
            _root.pickingMode = PickingMode.Ignore;

            var uss = Resources.Load<StyleSheet>("UI/SkillStageAndCombatFlow");
            if (uss != null) _root.styleSheets.Add(uss);

            // 1. Véu Periférico Full-Screen (Painter2D exclusivo por arquétipo de UI-UX + Flash Esquiva Perfeita)
            _screenVeil = new VisualElement { name = "SkillScreenAtmosphereVeil", pickingMode = PickingMode.Ignore };
            _screenVeil.generateVisualContent += PaintScreenAtmosphereVeil;
            _root.Add(_screenVeil);

            // 2. Cartão de Teatro dos 5..7 Estágios da Skill
            _stageCard = new VisualElement { name = "SkillStageTheaterCard", pickingMode = PickingMode.Ignore };
            var frameTex = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.HudFrameResourcePath);
            if (frameTex != null)
                _stageCard.style.backgroundImage = new StyleBackground(frameTex);

            var emblemHost = new VisualElement { name = "SkillStageEmblemHost", pickingMode = PickingMode.Ignore };
            _artThumb = new VisualElement { name = "SkillStageArtThumb", pickingMode = PickingMode.Ignore };
            _sigilPainter = new VisualElement { name = "SkillStageSigilPainter", pickingMode = PickingMode.Ignore };
            _sigilPainter.generateVisualContent += PaintActiveArchetypeSigil;
            emblemHost.Add(_artThumb);
            emblemHost.Add(_sigilPainter);
            _stageCard.Add(emblemHost);

            var col = new VisualElement { name = "SkillStageContentCol", pickingMode = PickingMode.Ignore };
            var topRow = new VisualElement { name = "SkillStageTopRow", pickingMode = PickingMode.Ignore };
            _titleLabel = new Label { name = "SkillStageTitleLabel", pickingMode = PickingMode.Ignore };
            _archetypeLabel = new Label { name = "SkillStageArchetypeLabel", pickingMode = PickingMode.Ignore };
            topRow.Add(_titleLabel);
            topRow.Add(_archetypeLabel);
            col.Add(topRow);

            _stepCaption = new Label { name = "SkillStageStepCaption", pickingMode = PickingMode.Ignore };
            col.Add(_stepCaption);

            _stepperCanvas = new VisualElement { name = "SkillStageStepperCanvas", pickingMode = PickingMode.Ignore };
            _stepperCanvas.generateVisualContent += PaintStageStepper;
            col.Add(_stepperCanvas);

            var teleRow = new VisualElement { name = "SkillStageTelemetryRow", pickingMode = PickingMode.Ignore };
            _chipWeather = MakeChip(teleRow, false);
            _chipGround = MakeChip(teleRow, false);
            _chipEnv = MakeChip(teleRow, false);
            _chipTemporal = MakeChip(teleRow, true);
            col.Add(teleRow);

            _stageCard.Add(col);
            _stageCard.style.opacity = 0f;
            _stageCard.style.display = DisplayStyle.None;
            _root.Add(_stageCard);

            // 3. Widget de Fluidez & Fluxo de Combate
            _flowWidget = new VisualElement { name = "CombatFlowFluidityWidget", pickingMode = PickingMode.Ignore };
            var fHead = new VisualElement { name = "CombatFlowHeaderRow", pickingMode = PickingMode.Ignore };
            _flowRankBadge = new Label("RANK D") { name = "CombatFlowRankBadge", pickingMode = PickingMode.Ignore };
            _flowComboLabel = new Label("0 COMBO") { name = "CombatFlowComboLabel", pickingMode = PickingMode.Ignore };
            fHead.Add(_flowRankBadge);
            fHead.Add(_flowComboLabel);
            _flowWidget.Add(fHead);

            _flowBarCanvas = new VisualElement { name = "CombatFlowBarCanvas", pickingMode = PickingMode.Ignore };
            _flowBarCanvas.generateVisualContent += PaintFlowMeterBar;
            _flowWidget.Add(_flowBarCanvas);

            _flowStatusLine = new Label { name = "CombatFlowStatusLine", pickingMode = PickingMode.Ignore };
            _flowBufferPill = new Label { name = "CombatFlowBufferPill", pickingMode = PickingMode.Ignore };
            _flowWidget.Add(_flowStatusLine);
            _flowWidget.Add(_flowBufferPill);
            _flowWidget.style.display = DisplayStyle.None;
            _root.Add(_flowWidget);
        }

        private static Label MakeChip(VisualElement parent, bool temporal)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList("pd-stage-chip");
            if (temporal) l.AddToClassList("pd-stage-chip--temporal");
            parent.Add(l);
            return l;
        }

        private void Update()
        {
            if (_root == null) return;
            float dt = Time.unscaledDeltaTime;
            _animTime += dt;

            if (_perfectDodgeFlashTimer > 0f)
                _perfectDodgeFlashTimer = Mathf.Max(0f, _perfectDodgeFlashTimer - dt);

            var snap = SkillMultiStageChoreographyDirector.FeaturedSnapshot;
            bool showCard = snap.IsActive && snap.Profile != null;
            float targetAlpha = showCard ? 1f : 0f;
            _cardAlpha = Mathf.MoveTowards(_cardAlpha, targetAlpha, dt * (showCard ? 6.5f : 3.2f));

            if (_cardAlpha > 0.01f && snap.Profile != null)
            {
                if (_stageCard.style.display != DisplayStyle.Flex)
                    _stageCard.style.display = DisplayStyle.Flex;
                _stageCard.style.opacity = _cardAlpha;

                var p = snap.Profile;
                int sIdx = Mathf.Clamp(snap.CurrentStageIndex, 0, p.StageCount - 1);
                var st = p.Stages[sIdx];

                if (_lastSeqId != snap.CastSequenceId || _lastStageIndex != sIdx)
                {
                    _lastSeqId = snap.CastSequenceId;
                    _lastStageIndex = sIdx;

                    _titleLabel.text = (_useEnglish ? p.DisplayNameEn : p.DisplayNamePt).ToUpperInvariant();
                    _archetypeLabel.text = SkillCinematicsAndUxCatalog.GetUiUxArchetypeNamePt(p.UiUxStyle).ToUpperInvariant();
                    _archetypeLabel.style.color = snap.PrimaryColor;
                    _stageCard.style.borderTopColor = snap.PrimaryColor;
                    _stageCard.style.borderBottomColor = snap.SecondaryColor;

                    string stagePrefix = _useEnglish ? $"STAGE {st.StageIndex}/{p.StageCount}" : $"ESTÁGIO {st.StageIndex}/{p.StageCount}";
                    _stepCaption.text = $"{stagePrefix}  ▸  {(_useEnglish ? st.TitleEn : st.TitlePt)}";
                    _stepCaption.style.color = Color.Lerp(snap.SecondaryColor, Color.white, 0.25f);

                    _chipWeather.text = (_useEnglish ? "CLIMATE: " : "CLIMA: ") + (_useEnglish ? p.Weather.LabelEn : p.Weather.LabelPt);
                    _chipGround.text = (_useEnglish ? "GROUND: " : "SOLO: ") + (_useEnglish ? p.Ground.LabelEn : p.Ground.LabelPt);
                    _chipEnv.text = (_useEnglish ? "ENV: " : "AMBIENTE: ") + (_useEnglish ? p.Environment.LabelEn : p.Environment.LabelPt);

                    bool hasTemp = p.TemporalGravity != null && p.TemporalGravity.HasTemporalOrGravityEffect;
                    _chipTemporal.style.display = hasTemp ? DisplayStyle.Flex : DisplayStyle.None;
                    if (hasTemp)
                        _chipTemporal.text = "✦ " + (_useEnglish ? p.TemporalGravity.StatusLabelEn : p.TemporalGravity.StatusLabelPt);

                    if (!string.Equals(_lastArtKey, st.StageArtKey, StringComparison.Ordinal))
                    {
                        _lastArtKey = st.StageArtKey;
                        var tex = LoadThumb(st.StageArtKey);
                        _artThumb.style.backgroundImage = tex != null ? new StyleBackground(tex) : StyleKeyword.None;
                    }
                }

                _sigilPainter.MarkDirtyRepaint();
                _stepperCanvas.MarkDirtyRepaint();
            }
            else if (_stageCard.style.display != DisplayStyle.None)
            {
                _stageCard.style.display = DisplayStyle.None;
            }

            if (_cardAlpha > 0.01f || _perfectDodgeFlashTimer > 0.01f)
                _screenVeil.MarkDirtyRepaint();

            UpdateFlowWidget();
        }

        private void UpdateFlowWidget()
        {
            var f = _flowSnapshot;
            bool show = f.Visible && (f.ComboChain > 0 || f.Flow01 > 0.02f || f.PerfectDodgeCounterActive || f.DodgeCooldownRemaining > 0.05f || !string.IsNullOrEmpty(f.BufferedActionLabel));
            if (!show)
            {
                if (_flowWidget.style.display != DisplayStyle.None)
                    _flowWidget.style.display = DisplayStyle.None;
                return;
            }

            if (_flowWidget.style.display != DisplayStyle.Flex)
                _flowWidget.style.display = DisplayStyle.Flex;

            string rk = string.IsNullOrEmpty(f.RankLabel) ? "D" : f.RankLabel;
            _flowRankBadge.text = $"FLUXO {rk}";
            _flowRankBadge.style.color = rk == "ANU" || rk == "SS"
                ? new Color(1f, 0.86f, 0.36f)
                : (rk == "S" || rk == "A" ? new Color(0.28f, 0.96f, 1f) : new Color(0.85f, 0.94f, 1f));
            _flowComboLabel.text = f.ComboChain > 0 ? $"×{f.ComboChain} COMBO" : "PRONTO";

            if (f.PerfectDodgeCounterActive)
                _flowStatusLine.text = _useEnglish ? "✦ PERFECT DODGE COUNTER (+25%)" : "✦ CONTRA-ATAQUE PERFEITO (+25%)";
            else if (f.DodgeInvulnerable)
                _flowStatusLine.text = _useEnglish ? "◈ I-FRAMES ACTIVE" : "◈ ESQUIVA INVULNERÁVEL";
            else if (f.DodgeCooldownRemaining > 0.05f)
                _flowStatusLine.text = _useEnglish ? $"DODGE CD: {f.DodgeCooldownRemaining:0.0}s" : $"ESQUIVA: {f.DodgeCooldownRemaining:0.0}s";
            else
                _flowStatusLine.text = _useEnglish ? "◈ DODGE-CANCEL READY [SHIFT]" : "◈ ESQUIVA-CANCEL PRONTA [SHIFT]";

            bool hasBuf = !string.IsNullOrEmpty(f.BufferedActionLabel);
            _flowBufferPill.style.display = hasBuf ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasBuf) _flowBufferPill.text = "▸ " + f.BufferedActionLabel;

            _flowBarCanvas.MarkDirtyRepaint();
        }

        // ==================== PAINTER2D: 17 ARQUÉTIPOS CRIATIVOS ÚNICOS ====================

        private void PaintActiveArchetypeSigil(MeshGenerationContext ctx)
        {
            var snap = SkillMultiStageChoreographyDirector.FeaturedSnapshot;
            if (!snap.IsActive || snap.Profile == null) return;
            Rect r = _sigilPainter.contentRect;
            if (r.width < 16f || r.height < 16f) return;

            var p = ctx.painter2D;
            Vector2 c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.45f;
            Color c1 = snap.PrimaryColor;
            Color c2 = snap.SecondaryColor;
            float spin = _animTime * 1.45f;
            float prog = snap.TotalProgress01;

            // Anel base de progresso radial da skill
            p.lineWidth = 2.4f;
            p.strokeColor = new Color(c1.r, c1.g, c1.b, 0.92f);
            p.BeginPath();
            p.Arc(c, rad, -90f, -90f + 360f * Mathf.Max(0.05f, prog));
            p.Stroke();

            switch (snap.Profile.UiUxStyle)
            {
                case SkillUiUxStyle.ChronoAstrolabeDial:
                {
                    var tg = snap.Profile.TemporalGravity;
                    float dir = tg != null && tg.LocalTimeScale < 0f ? -1f : 1f;
                    // Engrenagem com 12 dentes + 2 ponteiros de relógio + agulha de gravidade!
                    p.lineWidth = 1.4f;
                    p.strokeColor = c2;
                    for (int k = 0; k < 12; k++)
                    {
                        float a = (k * 30f + _animTime * 42f * dir) * Mathf.Deg2Rad;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.78f));
                        p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.96f));
                        p.Stroke();
                    }
                    // Ponteiros
                    float hAng = (_animTime * 160f * dir - 90f) * Mathf.Deg2Rad;
                    float mAng = (_animTime * 420f * dir - 90f) * Mathf.Deg2Rad;
                    p.lineWidth = 2.2f;
                    p.strokeColor = Color.white;
                    p.BeginPath(); p.MoveTo(c); p.LineTo(c + new Vector2(Mathf.Cos(hAng), Mathf.Sin(hAng)) * (rad * 0.50f)); p.Stroke();
                    p.lineWidth = 1.5f;
                    p.strokeColor = c1;
                    p.BeginPath(); p.MoveTo(c); p.LineTo(c + new Vector2(Mathf.Cos(mAng), Mathf.Sin(mAng)) * (rad * 0.72f)); p.Stroke();
                    // Seta vertical de gravidade manipulada (para cima = -G antigravidade, para baixo = +G esmagamento)
                    float gSign = tg != null && tg.GravityMultiplier < -0.1f ? -1f : (tg != null && tg.GravityMultiplier > 1.3f ? 1f : 0f);
                    if (Mathf.Abs(gSign) > 0.1f)
                    {
                        Vector2 tip = c + new Vector2(0f, gSign * rad * 0.58f);
                        p.lineWidth = 2.2f;
                        p.strokeColor = c2;
                        p.BeginPath();
                        p.MoveTo(tip + new Vector2(-6f, -gSign * 6f));
                        p.LineTo(tip);
                        p.LineTo(tip + new Vector2(6f, -gSign * 6f));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.AnuSovereignButterfly:
                {
                    // Asas simétricas da Borboleta + Losango do 3º Olho
                    float flap = 0.82f + 0.18f * Mathf.Sin(_animTime * 9f);
                    p.lineWidth = 1.8f;
                    p.strokeColor = c2;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        p.BeginPath();
                        p.MoveTo(c);
                        p.LineTo(c + new Vector2(side * rad * 0.85f * flap, -rad * 0.45f));
                        p.LineTo(c + new Vector2(side * rad * 0.65f * flap, rad * 0.48f));
                        p.ClosePath();
                        p.Stroke();
                    }
                    p.strokeColor = c1;
                    DrawPolygon(p, c, rad * 0.38f, 4, 0f);
                    break;
                }
                case SkillUiUxStyle.OrbitalBallisticHud:
                {
                    // Retículo de mira orbital com 4 colchetes e cruz de precisão
                    p.lineWidth = 1.6f;
                    p.strokeColor = c1;
                    DrawPolygon(p, c, rad * 0.72f, 8, spin * 0.4f);
                    p.strokeColor = c2;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rad * 0.85f, 0f)); p.LineTo(c + new Vector2(-rad * 0.25f, 0f));
                    p.MoveTo(c + new Vector2(rad * 0.25f, 0f));  p.LineTo(c + new Vector2(rad * 0.85f, 0f));
                    p.MoveTo(c + new Vector2(0f, -rad * 0.85f)); p.LineTo(c + new Vector2(0f, -rad * 0.25f));
                    p.MoveTo(c + new Vector2(0f, rad * 0.25f));  p.LineTo(c + new Vector2(0f, rad * 0.85f));
                    p.Stroke();
                    break;
                }
                case SkillUiUxStyle.NeonSynthEqualizer:
                {
                    // Equalizador radial de 16 barras pulsantes
                    p.lineWidth = 2.0f;
                    for (int k = 0; k < 16; k++)
                    {
                        float a = (k / 16f) * Mathf.PI * 2f + spin * 0.3f;
                        float h = 0.22f + 0.42f * Mathf.Abs(Mathf.Sin(_animTime * 8.5f + k * 0.7f));
                        p.strokeColor = k % 2 == 0 ? c1 : c2;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.42f));
                        p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * (0.42f + h)));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.TectonicSeismograph:
                {
                    // Onda sísmica Richter cruzando o medalhão
                    p.lineWidth = 2.0f;
                    p.strokeColor = c2;
                    p.BeginPath();
                    for (int k = 0; k <= 12; k++)
                    {
                        float t = k / 12f;
                        float x = c.x + (t - 0.5f) * rad * 1.65f;
                        float amp = (k == 0 || k == 12) ? 0f : Mathf.Sin(_animTime * 22f + k * 1.9f) * rad * 0.48f;
                        Vector2 pt = new Vector2(x, c.y + amp);
                        if (k == 0) p.MoveTo(pt); else p.LineTo(pt);
                    }
                    p.Stroke();
                    break;
                }
                case SkillUiUxStyle.CelestialSummonGrimoire:
                case SkillUiUxStyle.PrimordialGenesisCrown:
                {
                    // Estrela de 7 pontas conectando cada estágio da constelação
                    p.lineWidth = 1.6f;
                    p.strokeColor = c2;
                    DrawPolygon(p, c, rad * 0.76f, 7, spin * 0.35f);
                    p.strokeColor = c1;
                    DrawStar(p, c, rad * 0.74f, rad * 0.34f, 7, -spin * 0.5f);
                    break;
                }
                default:
                {
                    // Geometria dupla contra-rotativa estilizada pelas cores do arquétipo
                    p.lineWidth = 1.6f;
                    p.strokeColor = c2;
                    DrawPolygon(p, c, rad * 0.76f, 6, spin * 0.5f);
                    p.strokeColor = c1;
                    DrawPolygon(p, c, rad * 0.54f, 3, -spin * 0.9f);
                    break;
                }
            }
        }

        private void PaintStageStepper(MeshGenerationContext ctx)
        {
            var snap = SkillMultiStageChoreographyDirector.FeaturedSnapshot;
            if (!snap.IsActive || snap.Profile == null) return;
            Rect r = _stepperCanvas.contentRect;
            if (r.width < 40f || r.height < 8f) return;

            var p = ctx.painter2D;
            int n = snap.Profile.StageCount;
            float y = r.center.y;
            float pad = 12f;
            float span = Mathf.Max(20f, r.width - pad * 2f);

            // Trilha de fundo
            p.lineWidth = 3.0f;
            p.strokeColor = new Color(0.18f, 0.26f, 0.42f, 0.78f);
            p.BeginPath();
            p.MoveTo(new Vector2(pad, y));
            p.LineTo(new Vector2(pad + span, y));
            p.Stroke();

            // Preenchimento vivo de progresso contínuo
            p.lineWidth = 3.2f;
            p.strokeColor = snap.PrimaryColor;
            p.BeginPath();
            p.MoveTo(new Vector2(pad, y));
            p.LineTo(new Vector2(pad + span * snap.TotalProgress01, y));
            p.Stroke();

            // Nós dos 5..7 estágios (losangos luminosos)
            for (int i = 0; i < n; i++)
            {
                float x = pad + (n > 1 ? span * (i / (float)(n - 1)) : span * 0.5f);
                bool done = i < snap.CurrentStageIndex;
                bool active = i == snap.CurrentStageIndex;
                float sz = active ? 7.5f + Mathf.Sin(_animTime * 14f) * 1.2f : (done ? 5.6f : 4.6f);

                p.fillColor = active ? snap.SecondaryColor : (done ? snap.PrimaryColor : new Color(0.14f, 0.20f, 0.34f, 0.95f));
                p.BeginPath();
                p.MoveTo(new Vector2(x, y - sz));
                p.LineTo(new Vector2(x + sz, y));
                p.LineTo(new Vector2(x, y + sz));
                p.LineTo(new Vector2(x - sz, y));
                p.ClosePath();
                p.Fill();

                p.lineWidth = active ? 1.8f : 1.0f;
                p.strokeColor = active ? Color.white : new Color(snap.PrimaryColor.r, snap.PrimaryColor.g, snap.PrimaryColor.b, 0.65f);
                p.Stroke();
            }
        }

        private void PaintScreenAtmosphereVeil(MeshGenerationContext ctx)
        {
            Rect r = _screenVeil.contentRect;
            if (r.width < 100f || r.height < 100f) return;
            var p = ctx.painter2D;

            // 1. Flash Circular Temporal de Esquiva Perfeita!
            if (_perfectDodgeFlashTimer > 0.01f)
            {
                float k = 1f - (_perfectDodgeFlashTimer / 0.72f);
                float a = (1f - k) * 0.58f;
                float ringR = Mathf.Lerp(120f, Mathf.Max(r.width, r.height) * 0.62f, k);
                p.lineWidth = Mathf.Lerp(10f, 2f, k);
                p.strokeColor = new Color(0.28f, 0.96f, 1.0f, a);
                p.BeginPath();
                p.Arc(r.center, ringR, 0f, 360f);
                p.Stroke();

                p.lineWidth = Mathf.Lerp(5f, 1f, k);
                p.strokeColor = new Color(1.0f, 0.86f, 0.36f, a * 0.85f);
                p.BeginPath();
                p.Arc(r.center, ringR * 0.88f, 0f, 360f);
                p.Stroke();
            }

            // 2. Assinatura periférica criativa exclusiva do arquétipo da skill ativa
            var snap = SkillMultiStageChoreographyDirector.FeaturedSnapshot;
            if (!snap.IsActive || snap.Profile == null || _cardAlpha <= 0.02f) return;

            Color c1 = snap.PrimaryColor;
            Color c2 = snap.SecondaryColor;
            float env = _cardAlpha * (0.28f + 0.16f * Mathf.Sin(_animTime * 6f));

            switch (snap.Profile.UiUxStyle)
            {
                case SkillUiUxStyle.ChronoAstrolabeDial:
                {
                    // Arco astrolábico gigante sutil nos cantos da tela + marcações de relógio
                    float bigR = Mathf.Min(r.width, r.height) * 0.47f;
                    p.lineWidth = 1.6f;
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, env * 0.85f);
                    p.BeginPath(); p.Arc(r.center, bigR, -36f, 36f); p.Stroke();
                    p.BeginPath(); p.Arc(r.center, bigR, 144f, 216f); p.Stroke();
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.72f);
                    for (int t = -3; t <= 3; t++)
                    {
                        float a1 = (t * 10f + _animTime * 8f) * Mathf.Deg2Rad;
                        float a2 = (180f + t * 10f + _animTime * 8f) * Mathf.Deg2Rad;
                        p.BeginPath();
                        p.MoveTo(r.center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (bigR - 10f));
                        p.LineTo(r.center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (bigR + 8f));
                        p.MoveTo(r.center + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * (bigR - 10f));
                        p.LineTo(r.center + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * (bigR + 8f));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.OrbitalBallisticHud:
                {
                    // Cantoneiras táticas de mira nos 4 cantos da tela
                    float m = 44f, len = 46f;
                    p.lineWidth = 2.0f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.95f);
                    DrawCornerBracket(p, new Vector2(m, m), len, 1, 1);
                    DrawCornerBracket(p, new Vector2(r.width - m, m), len, -1, 1);
                    DrawCornerBracket(p, new Vector2(m, r.height - m), len, 1, -1);
                    DrawCornerBracket(p, new Vector2(r.width - m, r.height - m), len, -1, -1);
                    break;
                }
                case SkillUiUxStyle.NeonSynthEqualizer:
                {
                    // Barras de equalizador nas laterais esquerda e direita
                    p.lineWidth = 3.0f;
                    for (int i = 0; i < 16; i++)
                    {
                        float y = r.height * 0.28f + i * 24f;
                        float wBar = 14f + 34f * Mathf.Abs(Mathf.Sin(_animTime * 9f + i * 0.55f));
                        p.strokeColor = i % 2 == 0
                            ? new Color(c1.r, c1.g, c1.b, env * 0.85f)
                            : new Color(c2.r, c2.g, c2.b, env * 0.85f);
                        p.BeginPath();
                        p.MoveTo(new Vector2(18f, y)); p.LineTo(new Vector2(18f + wBar, y));
                        p.MoveTo(new Vector2(r.width - 18f, y)); p.LineTo(new Vector2(r.width - 18f - wBar, y));
                        p.Stroke();
                    }
                    break;
                }
                default:
                {
                    // Vinheta fina luminosa dupla nas bordas laterais
                    p.lineWidth = 2.2f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.70f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(16f, r.height * 0.22f)); p.LineTo(new Vector2(16f, r.height * 0.78f));
                    p.MoveTo(new Vector2(r.width - 16f, r.height * 0.22f)); p.LineTo(new Vector2(r.width - 16f, r.height * 0.78f));
                    p.Stroke();
                    break;
                }
            }
        }

        private void PaintFlowMeterBar(MeshGenerationContext ctx)
        {
            Rect r = _flowBarCanvas.contentRect;
            if (r.width < 20f || r.height < 4f) return;
            var p = ctx.painter2D;
            float fillW = r.width * Mathf.Clamp01(_flowSnapshot.Flow01);

            p.fillColor = new Color(0.10f, 0.16f, 0.28f, 0.90f);
            p.BeginPath();
            p.MoveTo(new Vector2(0f, 0f)); p.LineTo(new Vector2(r.width, 0f));
            p.LineTo(new Vector2(r.width, r.height)); p.LineTo(new Vector2(0f, r.height));
            p.ClosePath(); p.Fill();

            if (fillW > 1f)
            {
                Color barCol = _flowSnapshot.PerfectDodgeCounterActive
                    ? new Color(1f, 0.86f, 0.36f, 1f)
                    : Color.Lerp(new Color(0.24f, 0.88f, 1f, 1f), new Color(1f, 0.82f, 0.32f, 1f), _flowSnapshot.Flow01);
                p.fillColor = barCol;
                p.BeginPath();
                p.MoveTo(new Vector2(0f, 0f)); p.LineTo(new Vector2(fillW, 0f));
                p.LineTo(new Vector2(fillW, r.height)); p.LineTo(new Vector2(0f, r.height));
                p.ClosePath(); p.Fill();
            }
        }

        private static void DrawPolygon(Painter2D p, Vector2 c, float radius, int sides, float rotRad)
        {
            p.BeginPath();
            for (int i = 0; i < sides; i++)
            {
                float a = rotRad + (i / (float)sides) * Mathf.PI * 2f;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();
        }

        private static void DrawStar(Painter2D p, Vector2 c, float rOut, float rIn, int points, float rotRad)
        {
            p.BeginPath();
            int total = points * 2;
            for (int i = 0; i < total; i++)
            {
                float a = rotRad + (i / (float)total) * Mathf.PI * 2f;
                float r = (i % 2 == 0) ? rOut : rIn;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Stroke();
        }

        private static void DrawCornerBracket(Painter2D p, Vector2 origin, float len, int sx, int sy)
        {
            p.BeginPath();
            p.MoveTo(origin + new Vector2(sx * len, 0f));
            p.LineTo(origin);
            p.LineTo(origin + new Vector2(0f, sy * len));
            p.Stroke();
        }

        private Texture2D LoadThumb(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_thumbCache.TryGetValue(key, out var t)) return t;
            t = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.StageArtResourceFolder + key);
            _thumbCache[key] = t;
            return t;
        }

        private void OnDestroy()
        {
            if (_panelSettings != null)
            {
                Destroy(_panelSettings);
                _panelSettings = null;
            }
            if (_instance == this) _instance = null;
        }
    }
}
