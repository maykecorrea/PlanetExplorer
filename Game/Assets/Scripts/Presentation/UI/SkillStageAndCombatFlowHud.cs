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

        // ==================== PAINTER2D: TODOS OS 17 ARQUÉTIPOS CRIATIVOS 100% ÚNICOS ====================

        private static float SkillPhaseOffset(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return 0f;
            unchecked
            {
                int h = 23;
                for (int i = 0; i < skillId.Length; i++) h = h * 31 + skillId[i];
                return ((h & 0xFF) / 255f) * Mathf.PI * 2f;
            }
        }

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
            Color c3 = snap.TertiaryColor;
            float phase = SkillPhaseOffset(snap.Profile.SkillId);
            float spin = _animTime * 1.45f + phase;
            float prog = snap.TotalProgress01;

            // Anel base de progresso radial da skill
            p.lineWidth = 2.4f;
            p.strokeColor = new Color(c1.r, c1.g, c1.b, 0.92f);
            p.BeginPath();
            p.Arc(c, rad, -90f, -90f + 360f * Mathf.Max(0.05f, prog));
            p.Stroke();

            switch (snap.Profile.UiUxStyle)
            {
                case SkillUiUxStyle.AnuSovereignButterfly:
                {
                    // Asas simétricas da Borboleta Cósmica + Losango do 3º Olho + Coroa de Raios
                    float flap = 0.80f + 0.20f * Mathf.Sin(_animTime * 9f + phase);
                    p.lineWidth = 1.8f;
                    p.strokeColor = c2;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        p.BeginPath();
                        p.MoveTo(c);
                        p.LineTo(c + new Vector2(side * rad * 0.88f * flap, -rad * 0.48f));
                        p.LineTo(c + new Vector2(side * rad * 0.66f * flap, rad * 0.48f));
                        p.ClosePath();
                        p.Stroke();
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(side * rad * 0.16f, 0f));
                        p.LineTo(c + new Vector2(side * rad * 0.56f * flap, -rad * 0.22f));
                        p.Stroke();
                    }
                    p.strokeColor = c1;
                    DrawPolygon(p, c, rad * 0.36f, 4, 0f);
                    p.fillColor = c3;
                    DrawFilledCircle(p, c, rad * 0.11f);
                    break;
                }
                case SkillUiUxStyle.ChronoAstrolabeDial:
                {
                    var tg = snap.Profile.TemporalGravity;
                    float dir = tg != null && tg.LocalTimeScale < 0f ? -1f : 1f;
                    p.lineWidth = 1.4f;
                    p.strokeColor = c2;
                    for (int k = 0; k < 12; k++)
                    {
                        float a = (k * 30f + _animTime * 42f * dir) * Mathf.Deg2Rad;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.76f));
                        p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.96f));
                        p.Stroke();
                    }
                    float hAng = (_animTime * 160f * dir - 90f) * Mathf.Deg2Rad;
                    float mAng = (_animTime * 420f * dir - 90f) * Mathf.Deg2Rad;
                    p.lineWidth = 2.2f;
                    p.strokeColor = Color.white;
                    p.BeginPath(); p.MoveTo(c); p.LineTo(c + new Vector2(Mathf.Cos(hAng), Mathf.Sin(hAng)) * (rad * 0.50f)); p.Stroke();
                    p.lineWidth = 1.5f;
                    p.strokeColor = c1;
                    p.BeginPath(); p.MoveTo(c); p.LineTo(c + new Vector2(Mathf.Cos(mAng), Mathf.Sin(mAng)) * (rad * 0.72f)); p.Stroke();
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
                case SkillUiUxStyle.SolarCathedralHalo:
                {
                    // Rosácea de Catedral Solar: 12 lancetas radiantes + halo ogival + núcleo solar
                    p.lineWidth = 1.4f;
                    p.strokeColor = c2;
                    for (int k = 0; k < 12; k++)
                    {
                        float a = spin * 0.25f + (k / 12f) * Mathf.PI * 2f;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.28f));
                        p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.86f));
                        p.Stroke();
                    }
                    p.lineWidth = 1.8f;
                    p.strokeColor = c1;
                    p.BeginPath(); p.Arc(c, rad * 0.62f, 0f, 360f); p.Stroke();
                    p.strokeColor = c3;
                    DrawStar(p, c, rad * 0.44f, rad * 0.20f, 8, -spin * 0.4f);
                    break;
                }
                case SkillUiUxStyle.PlasmaReactorOverload:
                {
                    // Reator de Fusão: hexágono de contenção + 3 elipses orbitais de plasma + núcleo pulsante
                    p.lineWidth = 1.7f;
                    p.strokeColor = c1;
                    DrawPolygon(p, c, rad * 0.80f, 6, spin * 0.6f);
                    p.lineWidth = 1.3f;
                    p.strokeColor = c2;
                    for (int k = 0; k < 3; k++)
                    {
                        float a0 = spin * 1.1f + k * 2.094f;
                        DrawPolygon(p, c, rad * 0.64f, 3, a0);
                    }
                    float coreR = rad * (0.20f + 0.08f * Mathf.Sin(_animTime * 14f));
                    p.fillColor = new Color(c3.r, c3.g, c3.b, 0.88f);
                    DrawFilledCircle(p, c, coreR);
                    break;
                }
                case SkillUiUxStyle.TectonicSeismograph:
                {
                    // Sismógrafo Richter + chevron de fratura sísmica
                    p.lineWidth = 1.3f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, 0.55f);
                    DrawPolygon(p, c, rad * 0.78f, 4, Mathf.PI * 0.25f);
                    p.lineWidth = 2.0f;
                    p.strokeColor = c2;
                    p.BeginPath();
                    for (int k = 0; k <= 12; k++)
                    {
                        float t = k / 12f;
                        float x = c.x + (t - 0.5f) * rad * 1.65f;
                        float amp = (k == 0 || k == 12) ? 0f : Mathf.Sin(_animTime * 22f + k * 1.9f + phase) * rad * 0.48f;
                        Vector2 pt = new Vector2(x, c.y + amp);
                        if (k == 0) p.MoveTo(pt); else p.LineTo(pt);
                    }
                    p.Stroke();
                    break;
                }
                case SkillUiUxStyle.OrbitalBallisticHud:
                {
                    // Retículo de mira orbital com octógono, cruz de precisão e anel de travamento pulsante
                    float lockR = rad * (0.42f + 0.14f * Mathf.Sin(_animTime * 10f));
                    p.lineWidth = 1.6f;
                    p.strokeColor = c1;
                    DrawPolygon(p, c, rad * 0.74f, 8, spin * 0.4f);
                    p.lineWidth = 1.3f;
                    p.strokeColor = c3;
                    p.BeginPath(); p.Arc(c, lockR, 0f, 360f); p.Stroke();
                    p.lineWidth = 1.8f;
                    p.strokeColor = c2;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rad * 0.88f, 0f)); p.LineTo(c + new Vector2(-rad * 0.24f, 0f));
                    p.MoveTo(c + new Vector2(rad * 0.24f, 0f));  p.LineTo(c + new Vector2(rad * 0.88f, 0f));
                    p.MoveTo(c + new Vector2(0f, -rad * 0.88f)); p.LineTo(c + new Vector2(0f, -rad * 0.24f));
                    p.MoveTo(c + new Vector2(0f, rad * 0.24f));  p.LineTo(c + new Vector2(0f, rad * 0.88f));
                    p.Stroke();
                    break;
                }
                case SkillUiUxStyle.BioAlchemyCentrifuge:
                {
                    // Centrífuga Hexagonal + 3 ampolas orbitais em rotação química
                    p.lineWidth = 1.6f;
                    p.strokeColor = c1;
                    DrawPolygon(p, c, rad * 0.46f, 6, -spin * 0.5f);
                    for (int k = 0; k < 3; k++)
                    {
                        float a = spin * 1.25f + k * (Mathf.PI * 2f / 3f);
                        Vector2 pod = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.62f);
                        p.lineWidth = 1.5f;
                        p.strokeColor = c2;
                        p.BeginPath(); p.MoveTo(c); p.LineTo(pod); p.Stroke();
                        p.fillColor = new Color(c1.r, c1.g, c1.b, 0.85f);
                        DrawFilledCircle(p, pod, rad * 0.16f);
                        p.strokeColor = c3;
                        p.BeginPath(); p.Arc(pod, rad * 0.17f, 0f, 360f); p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.KineticComboSlashCard:
                {
                    // Caligrafia de Lâmina & Chi: dois cortes diagonais crescentes + linhas de impacto
                    float slashShift = Mathf.Sin(_animTime * 12f + phase) * 3.5f;
                    p.lineWidth = 2.6f;
                    p.strokeColor = c1;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rad * 0.78f, rad * 0.56f + slashShift));
                    p.LineTo(c + new Vector2(rad * 0.82f, -rad * 0.62f + slashShift));
                    p.Stroke();
                    p.lineWidth = 1.9f;
                    p.strokeColor = c2;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rad * 0.54f, -rad * 0.66f - slashShift));
                    p.LineTo(c + new Vector2(rad * 0.66f, rad * 0.58f - slashShift));
                    p.Stroke();
                    p.lineWidth = 1.4f;
                    p.strokeColor = c3;
                    p.BeginPath(); p.Arc(c, rad * 0.68f, -145f + _animTime * 90f, -35f + _animTime * 90f); p.Stroke();
                    break;
                }
                case SkillUiUxStyle.NeonSynthEqualizer:
                {
                    // Equalizador radial de 16 barras pulsantes + anel harmônico
                    p.lineWidth = 2.0f;
                    for (int k = 0; k < 16; k++)
                    {
                        float a = (k / 16f) * Mathf.PI * 2f + spin * 0.3f;
                        float h = 0.22f + 0.42f * Mathf.Abs(Mathf.Sin(_animTime * 8.5f + k * 0.7f + phase));
                        p.strokeColor = k % 2 == 0 ? c1 : c2;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.40f));
                        p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * (0.40f + h)));
                        p.Stroke();
                    }
                    p.lineWidth = 1.2f;
                    p.strokeColor = c3;
                    p.BeginPath(); p.Arc(c, rad * 0.34f, 0f, 360f); p.Stroke();
                    break;
                }
                case SkillUiUxStyle.VoidSingularityHorizon:
                {
                    // Horizonte de Eventos Negro + Anel de Fótons + 4 braços de acreção sugando para o centro
                    p.fillColor = new Color(0.03f, 0.01f, 0.08f, 0.94f);
                    DrawFilledCircle(p, c, rad * 0.38f);
                    p.lineWidth = 2.2f;
                    p.strokeColor = c1;
                    p.BeginPath(); p.Arc(c, rad * 0.42f, 0f, 360f); p.Stroke();
                    p.lineWidth = 1.5f;
                    p.strokeColor = c2;
                    for (int arm = 0; arm < 4; arm++)
                    {
                        float baseA = -spin * 1.4f + arm * (Mathf.PI * 0.5f);
                        p.BeginPath();
                        for (int s = 0; s <= 6; s++)
                        {
                            float t = s / 6f;
                            float rr = Mathf.Lerp(rad * 0.88f, rad * 0.42f, t);
                            float aa = baseA + t * 1.35f;
                            Vector2 pt = c + new Vector2(Mathf.Cos(aa), Mathf.Sin(aa)) * rr;
                            if (s == 0) p.MoveTo(pt); else p.LineTo(pt);
                        }
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.CelestialSummonGrimoire:
                {
                    // Carta Estelar de Invocação: estrela de 7 pontas + nós luminosos de constelação
                    p.lineWidth = 1.5f;
                    p.strokeColor = c2;
                    DrawPolygon(p, c, rad * 0.78f, 7, spin * 0.35f);
                    p.strokeColor = c1;
                    DrawStar(p, c, rad * 0.74f, rad * 0.34f, 7, -spin * 0.5f);
                    p.fillColor = c3;
                    for (int k = 0; k < 7; k++)
                    {
                        float a = spin * 0.35f + (k / 7f) * Mathf.PI * 2f;
                        DrawFilledCircle(p, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.78f), 2.5f);
                    }
                    break;
                }
                case SkillUiUxStyle.PhaseGlitchHoloGrid:
                {
                    // Matriz Holográfica RGB deslocada + scanlines digitais
                    float jit = Mathf.Sin(_animTime * 28f + phase) * 3.2f;
                    p.lineWidth = 1.6f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, 0.90f);
                    DrawRectStroke(p, c + new Vector2(-jit, -1.5f), rad * 1.16f, rad * 1.16f);
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, 0.80f);
                    DrawRectStroke(p, c + new Vector2(jit, 1.5f), rad * 0.86f, rad * 0.86f);
                    p.lineWidth = 1.2f;
                    p.strokeColor = c3;
                    for (int k = -2; k <= 2; k++)
                    {
                        float y = c.y + k * (rad * 0.28f);
                        float w = rad * (0.45f + 0.30f * Mathf.Abs(Mathf.Sin(_animTime * 16f + k * 2.1f)));
                        p.BeginPath(); p.MoveTo(new Vector2(c.x - w, y)); p.LineTo(new Vector2(c.x + w, y)); p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.PsionicMindEye:
                {
                    // Íris Neural Psiônica: olho amendoado + pupila pulsante + 8 sinapses radiais
                    p.lineWidth = 1.9f;
                    p.strokeColor = c1;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rad * 0.84f, 0f));
                    p.LineTo(c + new Vector2(-rad * 0.38f, -rad * 0.44f));
                    p.LineTo(c + new Vector2(rad * 0.38f, -rad * 0.44f));
                    p.LineTo(c + new Vector2(rad * 0.84f, 0f));
                    p.LineTo(c + new Vector2(rad * 0.38f, rad * 0.44f));
                    p.LineTo(c + new Vector2(-rad * 0.38f, rad * 0.44f));
                    p.ClosePath();
                    p.Stroke();
                    float irisR = rad * (0.30f + 0.06f * Mathf.Sin(_animTime * 11f));
                    p.strokeColor = c2;
                    p.BeginPath(); p.Arc(c, irisR, 0f, 360f); p.Stroke();
                    p.fillColor = c3;
                    DrawFilledCircle(p, c, irisR * 0.42f);
                    p.lineWidth = 1.2f;
                    for (int k = 0; k < 8; k++)
                    {
                        float a = spin * 0.4f + (k / 8f) * Mathf.PI * 2f;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.56f));
                        p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.86f));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.DraconicScaleCrest:
                {
                    // Brasão Dracônico: chifres ascendentes + escama pontiaguda + fornalha central
                    p.lineWidth = 2.0f;
                    p.strokeColor = c1;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(side * rad * 0.25f, rad * 0.35f));
                        p.LineTo(c + new Vector2(side * rad * 0.82f, -rad * 0.15f));
                        p.LineTo(c + new Vector2(side * rad * 0.52f, -rad * 0.82f));
                        p.Stroke();
                    }
                    p.strokeColor = c2;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0f, -rad * 0.56f));
                    p.LineTo(c + new Vector2(rad * 0.48f, 0f));
                    p.LineTo(c + new Vector2(0f, rad * 0.72f));
                    p.LineTo(c + new Vector2(-rad * 0.48f, 0f));
                    p.ClosePath();
                    p.Stroke();
                    p.fillColor = c3;
                    DrawFilledCircle(p, c, rad * 0.14f);
                    break;
                }
                case SkillUiUxStyle.PrimordialGenesisCrown:
                {
                    // Coroa dos 7 Cristais da Origem + prisma central de criação
                    p.lineWidth = 1.8f;
                    p.strokeColor = c2;
                    p.BeginPath();
                    for (int k = 0; k < 7; k++)
                    {
                        float t = (k / 6f) - 0.5f;
                        float x = c.x + t * rad * 1.48f;
                        float peakH = (1f - Mathf.Abs(t) * 1.35f) * rad * 0.78f;
                        Vector2 baseL = new Vector2(x - 4f, c.y + rad * 0.35f);
                        Vector2 tip = new Vector2(x, c.y - peakH);
                        Vector2 baseR = new Vector2(x + 4f, c.y + rad * 0.35f);
                        p.MoveTo(baseL); p.LineTo(tip); p.LineTo(baseR);
                    }
                    p.Stroke();
                    p.strokeColor = c1;
                    DrawPolygon(p, c + new Vector2(0f, rad * 0.16f), rad * 0.36f, 3, -Mathf.PI * 0.5f);
                    break;
                }
                case SkillUiUxStyle.WeaponSkillChainPrism:
                {
                    // Prisma de Skillchain & Burst: 2 losangos entrelaçados + 3 nós orbitais ligados
                    p.lineWidth = 1.8f;
                    p.strokeColor = c1;
                    DrawPolygon(p, c, rad * 0.78f, 4, spin * 0.65f);
                    p.strokeColor = c2;
                    DrawPolygon(p, c, rad * 0.58f, 4, -spin * 0.85f + Mathf.PI * 0.25f);
                    p.fillColor = c3;
                    for (int k = 0; k < 3; k++)
                    {
                        float a = spin * 1.3f + k * (Mathf.PI * 2f / 3f);
                        Vector2 node = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.72f);
                        DrawFilledCircle(p, node, 3.0f);
                    }
                    break;
                }
                case SkillUiUxStyle.MothershipBridgeTelemetry:
                default:
                {
                    // Telemetria Sagrada Orbital: bússola da Nave-Mãe + varredura de radar + chevron de proa
                    p.lineWidth = 1.5f;
                    p.strokeColor = c1;
                    p.BeginPath(); p.Arc(c, rad * 0.76f, 0f, 360f); p.Stroke();
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, 0.75f);
                    DrawPolygon(p, c, rad * 0.54f, 6, spin * 0.35f);
                    // Linha de varredura de radar giratória
                    float sweep = _animTime * 3.4f + phase;
                    p.lineWidth = 2.0f;
                    p.strokeColor = c2;
                    p.BeginPath(); p.MoveTo(c); p.LineTo(c + new Vector2(Mathf.Cos(sweep), Mathf.Sin(sweep)) * (rad * 0.76f)); p.Stroke();
                    // Chevron da Nave-Mãe no centro
                    p.strokeColor = c3;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-rad * 0.26f, rad * 0.24f));
                    p.LineTo(c + new Vector2(0f, -rad * 0.30f));
                    p.LineTo(c + new Vector2(rad * 0.26f, rad * 0.24f));
                    p.Stroke();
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

            // Nós dos 5..7 estágios moldados conforme o arquétipo UI-UX da skill
            var style = snap.Profile.UiUxStyle;
            for (int i = 0; i < n; i++)
            {
                float x = pad + (n > 1 ? span * (i / (float)(n - 1)) : span * 0.5f);
                bool done = i < snap.CurrentStageIndex;
                bool active = i == snap.CurrentStageIndex;
                float sz = active ? 7.6f + Mathf.Sin(_animTime * 14f) * 1.2f : (done ? 5.6f : 4.6f);
                Color fill = active ? snap.SecondaryColor : (done ? snap.PrimaryColor : new Color(0.14f, 0.20f, 0.34f, 0.95f));
                Color stroke = active ? Color.white : new Color(snap.PrimaryColor.r, snap.PrimaryColor.g, snap.PrimaryColor.b, 0.72f);
                Vector2 pt = new Vector2(x, y);

                p.fillColor = fill;
                p.lineWidth = active ? 1.8f : 1.0f;
                p.strokeColor = stroke;

                if (style == SkillUiUxStyle.ChronoAstrolabeDial || style == SkillUiUxStyle.VoidSingularityHorizon || style == SkillUiUxStyle.PsionicMindEye)
                {
                    DrawFilledCircle(p, pt, sz * 0.85f);
                    p.BeginPath(); p.Arc(pt, sz * 0.92f, 0f, 360f); p.Stroke();
                }
                else if (style == SkillUiUxStyle.NeonSynthEqualizer || style == SkillUiUxStyle.PhaseGlitchHoloGrid || style == SkillUiUxStyle.OrbitalBallisticHud)
                {
                    float bw = sz * 0.78f;
                    float bh = style == SkillUiUxStyle.NeonSynthEqualizer ? sz * (active ? 1.25f : 0.95f) : sz * 0.78f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x - bw, y - bh)); p.LineTo(new Vector2(x + bw, y - bh));
                    p.LineTo(new Vector2(x + bw, y + bh)); p.LineTo(new Vector2(x - bw, y + bh));
                    p.ClosePath(); p.Fill(); p.Stroke();
                }
                else if (style == SkillUiUxStyle.KineticComboSlashCard || style == SkillUiUxStyle.TectonicSeismograph || style == SkillUiUxStyle.DraconicScaleCrest)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(x - sz * 0.45f, y - sz)); p.LineTo(new Vector2(x + sz, y - sz * 0.45f));
                    p.LineTo(new Vector2(x + sz * 0.45f, y + sz)); p.LineTo(new Vector2(x - sz, y + sz * 0.45f));
                    p.ClosePath(); p.Fill(); p.Stroke();
                }
                else if (style == SkillUiUxStyle.BioAlchemyCentrifuge || style == SkillUiUxStyle.PlasmaReactorOverload || style == SkillUiUxStyle.MothershipBridgeTelemetry)
                {
                    DrawFilledPolygon(p, pt, sz * 0.95f, 6, 0f);
                    DrawPolygon(p, pt, sz * 0.95f, 6, 0f);
                }
                else
                {
                    // Losango sagrado/estrela para ANU, Solar, Summon, Genesis e Skillchain
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, y - sz));
                    p.LineTo(new Vector2(x + sz, y));
                    p.LineTo(new Vector2(x, y + sz));
                    p.LineTo(new Vector2(x - sz, y));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();
                }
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

            // 2. Assinatura periférica criativa 100% exclusiva para TODOS os 17 arquétipos
            var snap = SkillMultiStageChoreographyDirector.FeaturedSnapshot;
            if (!snap.IsActive || snap.Profile == null || _cardAlpha <= 0.02f) return;

            Color c1 = snap.PrimaryColor;
            Color c2 = snap.SecondaryColor;
            Color c3 = snap.TertiaryColor;
            float phase = SkillPhaseOffset(snap.Profile.SkillId);
            float env = _cardAlpha * (0.28f + 0.16f * Mathf.Sin(_animTime * 6f + phase));

            switch (snap.Profile.UiUxStyle)
            {
                case SkillUiUxStyle.AnuSovereignButterfly:
                {
                    // Asas cósmicas simétricas envolvendo os flancos + 3º Olho no topo
                    float wFlap = 1f + 0.08f * Mathf.Sin(_animTime * 7f);
                    p.lineWidth = 2.0f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.88f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(18f, r.height * 0.50f));
                    p.LineTo(new Vector2(84f * wFlap, r.height * 0.24f));
                    p.LineTo(new Vector2(46f, r.height * 0.76f));
                    p.ClosePath();
                    p.MoveTo(new Vector2(r.width - 18f, r.height * 0.50f));
                    p.LineTo(new Vector2(r.width - 84f * wFlap, r.height * 0.24f));
                    p.LineTo(new Vector2(r.width - 46f, r.height * 0.76f));
                    p.ClosePath();
                    p.Stroke();
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, env * 0.90f);
                    DrawPolygon(p, new Vector2(r.center.x, 28f), 16f, 4, 0f);
                    break;
                }
                case SkillUiUxStyle.ChronoAstrolabeDial:
                {
                    float bigR = Mathf.Min(r.width, r.height) * 0.47f;
                    var tg = snap.Profile.TemporalGravity;
                    float dir = tg != null && tg.LocalTimeScale < 0f ? -1f : 1f;
                    p.lineWidth = 1.6f;
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, env * 0.85f);
                    p.BeginPath(); p.Arc(r.center, bigR, -38f, 38f); p.Stroke();
                    p.BeginPath(); p.Arc(r.center, bigR, 142f, 218f); p.Stroke();
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.74f);
                    for (int t = -3; t <= 3; t++)
                    {
                        float a1 = (t * 10f + _animTime * 9f * dir) * Mathf.Deg2Rad;
                        float a2 = (180f + t * 10f + _animTime * 9f * dir) * Mathf.Deg2Rad;
                        p.BeginPath();
                        p.MoveTo(r.center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (bigR - 10f));
                        p.LineTo(r.center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (bigR + 9f));
                        p.MoveTo(r.center + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * (bigR - 10f));
                        p.LineTo(r.center + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * (bigR + 9f));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.SolarCathedralHalo:
                {
                    // Raios crepusculares diagonais dos cantos superiores + arcos góticos nas laterais
                    p.lineWidth = 2.0f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.72f);
                    for (int i = 0; i < 5; i++)
                    {
                        float spread = 70f + i * 52f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(0f, 0f)); p.LineTo(new Vector2(spread, 140f + i * 26f));
                        p.MoveTo(new Vector2(r.width, 0f)); p.LineTo(new Vector2(r.width - spread, 140f + i * 26f));
                        p.Stroke();
                    }
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, env * 0.85f);
                    p.BeginPath(); p.Arc(new Vector2(r.center.x, -r.height * 0.12f), r.width * 0.24f, 45f, 135f); p.Stroke();
                    break;
                }
                case SkillUiUxStyle.PlasmaReactorOverload:
                {
                    // Arcos duplos de contenção térmica + segmentos de sobrecarga nas bordas superior/inferior
                    p.lineWidth = 2.4f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.86f);
                    p.BeginPath(); p.Arc(new Vector2(-40f, r.center.y), r.height * 0.38f, -45f, 45f); p.Stroke();
                    p.BeginPath(); p.Arc(new Vector2(r.width + 40f, r.center.y), r.height * 0.38f, 135f, 225f); p.Stroke();
                    p.lineWidth = 3.0f;
                    for (int i = 0; i < 8; i++)
                    {
                        float x = r.width * 0.32f + i * (r.width * 0.36f / 7f);
                        bool hot = ((int)(_animTime * 10f) + i) % 3 != 0;
                        p.strokeColor = hot ? new Color(c2.r, c2.g, c2.b, env * 0.90f) : new Color(c1.r, c1.g, c1.b, env * 0.45f);
                        p.BeginPath(); p.MoveTo(new Vector2(x - 10f, 16f)); p.LineTo(new Vector2(x + 10f, 16f)); p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.TectonicSeismograph:
                {
                    // Traçado sismográfico Richter nas laterais esquerda e direita + falhas tectônicas
                    p.lineWidth = 2.0f;
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, env * 0.90f);
                    for (int side = 0; side < 2; side++)
                    {
                        float bx = side == 0 ? 34f : r.width - 34f;
                        p.BeginPath();
                        for (int k = 0; k <= 18; k++)
                        {
                            float y = r.height * 0.22f + (k / 18f) * r.height * 0.56f;
                            float j = (k == 0 || k == 18) ? 0f : Mathf.Sin(_animTime * 24f + k * 1.7f + side) * 18f;
                            Vector2 pt = new Vector2(bx + j, y);
                            if (k == 0) p.MoveTo(pt); else p.LineTo(pt);
                        }
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.OrbitalBallisticHud:
                {
                    float m = 44f, len = 48f;
                    p.lineWidth = 2.0f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.95f);
                    DrawCornerBracket(p, new Vector2(m, m), len, 1, 1);
                    DrawCornerBracket(p, new Vector2(r.width - m, m), len, -1, 1);
                    DrawCornerBracket(p, new Vector2(m, r.height - m), len, 1, -1);
                    DrawCornerBracket(p, new Vector2(r.width - m, r.height - m), len, -1, -1);
                    p.lineWidth = 1.4f;
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, env * 0.72f);
                    for (int i = -3; i <= 3; i++)
                    {
                        float y = r.center.y + i * 28f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(24f, y)); p.LineTo(new Vector2(40f, y));
                        p.MoveTo(new Vector2(r.width - 40f, y)); p.LineTo(new Vector2(r.width - 24f, y));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.BioAlchemyCentrifuge:
                {
                    // Colmeias bio-alquímicas hexagonais crescendo nos 4 cantos
                    p.lineWidth = 1.6f;
                    Vector2[] corners = { new Vector2(46f, 46f), new Vector2(r.width - 46f, 46f), new Vector2(46f, r.height - 46f), new Vector2(r.width - 46f, r.height - 46f) };
                    for (int k = 0; k < corners.Length; k++)
                    {
                        p.strokeColor = k % 2 == 0 ? new Color(c1.r, c1.g, c1.b, env * 0.85f) : new Color(c2.r, c2.g, c2.b, env * 0.85f);
                        DrawPolygon(p, corners[k], 26f, 6, _animTime * 0.45f + k);
                        DrawPolygon(p, corners[k] + new Vector2(k % 2 == 0 ? 34f : -34f, 18f * (k < 2 ? 1f : -1f)), 16f, 6, -_animTime * 0.6f);
                    }
                    break;
                }
                case SkillUiUxStyle.KineticComboSlashCard:
                {
                    // Linhas cinéticas de velocidade cortando os 4 cantos + fitas diagonais de impacto
                    p.lineWidth = 2.2f;
                    for (int i = 0; i < 4; i++)
                    {
                        float off = i * 24f + Mathf.Sin(_animTime * 14f + i) * 8f;
                        p.strokeColor = i % 2 == 0 ? new Color(c1.r, c1.g, c1.b, env * 0.88f) : new Color(c2.r, c2.g, c2.b, env * 0.82f);
                        p.BeginPath();
                        p.MoveTo(new Vector2(0f, 120f + off)); p.LineTo(new Vector2(110f + off, 0f));
                        p.MoveTo(new Vector2(r.width, r.height - 120f - off)); p.LineTo(new Vector2(r.width - 110f - off, r.height));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.NeonSynthEqualizer:
                {
                    p.lineWidth = 3.0f;
                    for (int i = 0; i < 16; i++)
                    {
                        float y = r.height * 0.26f + i * 24f;
                        float wBar = 14f + 36f * Mathf.Abs(Mathf.Sin(_animTime * 9f + i * 0.55f + phase));
                        p.strokeColor = i % 2 == 0
                            ? new Color(c1.r, c1.g, c1.b, env * 0.88f)
                            : new Color(c2.r, c2.g, c2.b, env * 0.88f);
                        p.BeginPath();
                        p.MoveTo(new Vector2(18f, y)); p.LineTo(new Vector2(18f + wBar, y));
                        p.MoveTo(new Vector2(r.width - 18f, y)); p.LineTo(new Vector2(r.width - 18f - wBar, y));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.VoidSingularityHorizon:
                {
                    // Espirais de acreção nos cantos puxando a luz para dentro
                    p.lineWidth = 1.9f;
                    Vector2[] corners = { new Vector2(56f, 56f), new Vector2(r.width - 56f, 56f), new Vector2(56f, r.height - 56f), new Vector2(r.width - 56f, r.height - 56f) };
                    for (int k = 0; k < 4; k++)
                    {
                        p.strokeColor = k % 2 == 0 ? new Color(c1.r, c1.g, c1.b, env * 0.85f) : new Color(c2.r, c2.g, c2.b, env * 0.80f);
                        p.BeginPath();
                        for (int s = 0; s <= 10; s++)
                        {
                            float t = s / 10f;
                            float a = -_animTime * 2.4f + k * 1.57f + t * 3.8f;
                            float rr = Mathf.Lerp(42f, 6f, t);
                            Vector2 pt = corners[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                            if (s == 0) p.MoveTo(pt); else p.LineTo(pt);
                        }
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.CelestialSummonGrimoire:
                {
                    // Carta de constelações traçada no topo-esquerdo e topo-direito
                    p.lineWidth = 1.4f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.85f);
                    Vector2[] leftStars = { new Vector2(36f, 92f), new Vector2(88f, 44f), new Vector2(148f, 74f), new Vector2(118f, 134f), new Vector2(52f, 162f) };
                    p.BeginPath();
                    for (int i = 0; i < leftStars.Length; i++) { if (i == 0) p.MoveTo(leftStars[i]); else p.LineTo(leftStars[i]); }
                    p.Stroke();
                    p.BeginPath();
                    for (int i = 0; i < leftStars.Length; i++)
                    {
                        Vector2 ms = new Vector2(r.width - leftStars[i].x, leftStars[i].y);
                        if (i == 0) p.MoveTo(ms); else p.LineTo(ms);
                    }
                    p.Stroke();
                    p.fillColor = new Color(c2.r, c2.g, c2.b, env * 0.95f);
                    for (int i = 0; i < leftStars.Length; i++)
                    {
                        DrawFilledCircle(p, leftStars[i], 3.2f);
                        DrawFilledCircle(p, new Vector2(r.width - leftStars[i].x, leftStars[i].y), 3.2f);
                    }
                    break;
                }
                case SkillUiUxStyle.PhaseGlitchHoloGrid:
                {
                    // Scanlines holográficas quebradas e blocos RGB piscando nas bordas
                    p.lineWidth = 2.0f;
                    for (int i = 0; i < 10; i++)
                    {
                        float y = 72f + i * ((r.height - 144f) / 9f);
                        float seg = 18f + 42f * Mathf.Abs(Mathf.Sin(_animTime * 19f + i * 3.1f + phase));
                        float jit = Mathf.Sin(_animTime * 31f + i) * 8f;
                        p.strokeColor = i % 2 == 0 ? new Color(c1.r, c1.g, c1.b, env * 0.88f) : new Color(c2.r, c2.g, c2.b, env * 0.82f);
                        p.BeginPath();
                        p.MoveTo(new Vector2(12f + jit, y)); p.LineTo(new Vector2(12f + jit + seg, y));
                        p.MoveTo(new Vector2(r.width - 12f - jit, y)); p.LineTo(new Vector2(r.width - 12f - jit - seg, y));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.PsionicMindEye:
                {
                    // Ondas concêntricas de telepatia emanando das laterais
                    p.lineWidth = 1.6f;
                    for (int k = 0; k < 4; k++)
                    {
                        float rr = 65f + ((k * 42f + _animTime * 68f) % 168f);
                        float fade = 1f - (rr - 65f) / 168f;
                        p.strokeColor = k % 2 == 0 ? new Color(c1.r, c1.g, c1.b, env * fade * 0.9f) : new Color(c2.r, c2.g, c2.b, env * fade * 0.9f);
                        p.BeginPath(); p.Arc(new Vector2(0f, r.center.y), rr, -60f, 60f); p.Stroke();
                        p.BeginPath(); p.Arc(new Vector2(r.width, r.center.y), rr, 120f, 240f); p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.DraconicScaleCrest:
                {
                    // Escamas dracônicas serrilhadas nas laterais + marcas de garra nos cantos
                    p.lineWidth = 2.0f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.86f);
                    for (int i = 0; i < 6; i++)
                    {
                        float y = r.height * 0.24f + i * 54f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(12f, y - 16f)); p.LineTo(new Vector2(36f, y)); p.LineTo(new Vector2(12f, y + 16f));
                        p.MoveTo(new Vector2(r.width - 12f, y - 16f)); p.LineTo(new Vector2(r.width - 36f, y)); p.LineTo(new Vector2(r.width - 12f, y + 16f));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.PrimordialGenesisCrown:
                {
                    // 7 facetas de cristal coroando a borda superior da tela
                    p.lineWidth = 1.8f;
                    p.strokeColor = new Color(c2.r, c2.g, c2.b, env * 0.90f);
                    for (int k = 0; k < 7; k++)
                    {
                        float t = (k / 6f) - 0.5f;
                        float cx = r.center.x + t * 420f;
                        float h = (1f - Mathf.Abs(t) * 1.25f) * 34f + 12f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(cx - 12f, 8f));
                        p.LineTo(new Vector2(cx, 8f + h));
                        p.LineTo(new Vector2(cx + 12f, 8f));
                        p.Stroke();
                    }
                    break;
                }
                case SkillUiUxStyle.WeaponSkillChainPrism:
                {
                    // Prismas de Skillchain entrelaçados nos 4 cantos + feixes de ressonância
                    p.lineWidth = 1.9f;
                    Vector2[] pts = { new Vector2(48f, 48f), new Vector2(r.width - 48f, 48f), new Vector2(48f, r.height - 48f), new Vector2(r.width - 48f, r.height - 48f) };
                    for (int k = 0; k < 4; k++)
                    {
                        p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.88f);
                        DrawPolygon(p, pts[k], 24f, 4, _animTime * 0.8f);
                        p.strokeColor = new Color(c2.r, c2.g, c2.b, env * 0.82f);
                        DrawPolygon(p, pts[k], 15f, 4, -_animTime * 1.1f + Mathf.PI * 0.25f);
                    }
                    break;
                }
                case SkillUiUxStyle.MothershipBridgeTelemetry:
                default:
                {
                    // Cockpit da Nave-Mãe: escada de arfagem curva esquerda/direita + bússola de proa no topo
                    p.lineWidth = 1.6f;
                    p.strokeColor = new Color(c1.r, c1.g, c1.b, env * 0.85f);
                    for (int i = -4; i <= 4; i++)
                    {
                        float y = r.center.y + i * 32f;
                        float inset = 28f + Mathf.Abs(i) * 4f;
                        float tickLen = (i == 0) ? 28f : 14f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(inset, y)); p.LineTo(new Vector2(inset + tickLen, y));
                        p.MoveTo(new Vector2(r.width - inset, y)); p.LineTo(new Vector2(r.width - inset - tickLen, y));
                        p.Stroke();
                    }
                    p.strokeColor = new Color(c3.r, c3.g, c3.b, env * 0.80f);
                    for (int i = -5; i <= 5; i++)
                    {
                        float x = r.center.x + i * 34f;
                        p.BeginPath(); p.MoveTo(new Vector2(x, 10f)); p.LineTo(new Vector2(x, i == 0 ? 24f : 17f)); p.Stroke();
                    }
                    break;
                }
            }
        }

        private static void DrawFilledCircle(Painter2D p, Vector2 c, float radius)
        {
            p.BeginPath();
            p.Arc(c, radius, 0f, 360f);
            p.ClosePath();
            p.Fill();
        }

        private static void DrawFilledPolygon(Painter2D p, Vector2 c, float radius, int sides, float rotRad)
        {
            p.BeginPath();
            for (int i = 0; i < sides; i++)
            {
                float a = rotRad + (i / (float)sides) * Mathf.PI * 2f;
                Vector2 pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }

        private static void DrawRectStroke(Painter2D p, Vector2 c, float w, float h)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - hw, c.y - hh));
            p.LineTo(new Vector2(c.x + hw, c.y - hh));
            p.LineTo(new Vector2(c.x + hw, c.y + hh));
            p.LineTo(new Vector2(c.x - hw, c.y + hh));
            p.ClosePath();
            p.Stroke();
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
