using System;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Overlay cinematográfico em tempo real para o Teatro de Estágios de Habilidades e Modo Lendário (Ascensão).
    /// Consome SkillMultiStageChoreographyDirector.FeaturedSnapshot + molduras PNG reais em
    /// Resources/Textures/UI/SkillStages/ + icon_skill_ascension_crown.png (ZERO Unicode/emoji).
    /// Zero bloqueio de raycast (PickingMode.Ignore em toda a hierarquia).
    /// </summary>
    public sealed class SkillStageLegendaryHudOverlay : MonoBehaviour
    {
        private static SkillStageLegendaryHudOverlay _instance;
        private UIDocument _uiDoc;
        private VisualElement _root;
        private VisualElement _bannerCard;
        private VisualElement _emblemRing;
        private VisualElement _crownBadge;
        private VisualElement _edgeFractureLayer;
        private Label _modeTagLabel;
        private Label _titleLabel;
        private Label _stageLabel;
        private VisualElement _progressTrack;
        private VisualElement _progressFill;

        private Texture2D _frameTex;
        private Texture2D _ringTex;
        private Texture2D _flowTex;
        private Texture2D _crownTex;
        private float _ringAngleDeg;
        private bool _lastWasLegendary;
        private float _edgePulse;
        private ActiveSkillStageSnapshot _renderSnap;

        public static SkillStageLegendaryHudOverlay EnsureMounted(Transform parentHint = null)
        {
            if (_instance != null) return _instance;
            var go = new GameObject("_PlanetDiscover_SkillStageLegendaryHud");
            if (parentHint != null) go.transform.SetParent(parentHint, false);
            else if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<SkillStageLegendaryHudOverlay>();
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            _instance = null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            _frameTex = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.HudFrameResourcePath);
            _ringTex = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.HudEmblemRingResourcePath);
            _flowTex = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.CombatFlowFrameResourcePath);
            _crownTex = Resources.Load<Texture2D>(SkillAscensionConstants.CrownIconResourcePath);
            BuildUi();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void BuildUi()
        {
            var panelSettings = Resources.Load<PanelSettings>("UI/PlanetDiscoverPanelSettings");
            if (panelSettings == null)
            {
                var found = Resources.FindObjectsOfTypeAll<PanelSettings>();
                if (found != null && found.Length > 0) panelSettings = found[0];
            }
            if (panelSettings == null) return;

            _uiDoc = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            _uiDoc.panelSettings = panelSettings;
            _uiDoc.sortingOrder = 190;

            _root = _uiDoc.rootVisualElement;
            if (_root == null) return;
            _root.Clear();
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = 0; _root.style.right = 0; _root.style.top = 0; _root.style.bottom = 0;

            // Fratura cromática sutil nas bordas da tela exclusiva do Modo Lendário
            _edgeFractureLayer = new VisualElement { name = "legendary_edge_fracture" };
            _edgeFractureLayer.pickingMode = PickingMode.Ignore;
            _edgeFractureLayer.style.position = Position.Absolute;
            _edgeFractureLayer.style.left = 0; _edgeFractureLayer.style.right = 0;
            _edgeFractureLayer.style.top = 0; _edgeFractureLayer.style.bottom = 0;
            _edgeFractureLayer.style.display = DisplayStyle.None;
            _edgeFractureLayer.generateVisualContent += DrawLegendaryEdgeFracture;
            _root.Add(_edgeFractureLayer);

            // Banner elegante no topo-centro abaixo da borda segura
            _bannerCard = new VisualElement { name = "skill_stage_hud_banner" };
            _bannerCard.pickingMode = PickingMode.Ignore;
            _bannerCard.style.position = Position.Absolute;
            _bannerCard.style.top = 66;
            _bannerCard.style.alignSelf = Align.Center;
            _bannerCard.style.left = Length.Percent(50);
            _bannerCard.style.translate = new Translate(Length.Percent(-50), 0);
            _bannerCard.style.minWidth = 340;
            _bannerCard.style.maxWidth = 540;
            _bannerCard.style.paddingLeft = 18;
            _bannerCard.style.paddingRight = 22;
            _bannerCard.style.paddingTop = 10;
            _bannerCard.style.paddingBottom = 10;
            _bannerCard.style.flexDirection = FlexDirection.Row;
            _bannerCard.style.alignItems = Align.Center;
            _bannerCard.style.backgroundColor = new Color(0.03f, 0.05f, 0.11f, 0.84f);
            _bannerCard.style.borderTopWidth = 1.5f;
            _bannerCard.style.borderBottomWidth = 1.5f;
            _bannerCard.style.borderLeftWidth = 1.5f;
            _bannerCard.style.borderRightWidth = 1.5f;
            _bannerCard.style.borderTopLeftRadius = 10;
            _bannerCard.style.borderTopRightRadius = 10;
            _bannerCard.style.borderBottomLeftRadius = 10;
            _bannerCard.style.borderBottomRightRadius = 10;
            _bannerCard.style.display = DisplayStyle.None;
            if (_frameTex != null)
            {
                _bannerCard.style.backgroundImage = new StyleBackground(_frameTex);
            }

            // Anel giratório + Coroa de Ascensão PNG
            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.style.width = 48;
            iconWrap.style.height = 48;
            iconWrap.style.marginRight = 12;
            iconWrap.style.flexShrink = 0;
            iconWrap.style.alignItems = Align.Center;
            iconWrap.style.justifyContent = Justify.Center;

            _emblemRing = new VisualElement { pickingMode = PickingMode.Ignore };
            _emblemRing.style.position = Position.Absolute;
            _emblemRing.style.width = 48;
            _emblemRing.style.height = 48;
            if (_ringTex != null)
                _emblemRing.style.backgroundImage = new StyleBackground(_ringTex);
            iconWrap.Add(_emblemRing);

            _crownBadge = new VisualElement { pickingMode = PickingMode.Ignore };
            _crownBadge.style.width = 30;
            _crownBadge.style.height = 30;
            if (_crownTex != null)
                _crownBadge.style.backgroundImage = new StyleBackground(_crownTex);
            _crownBadge.style.display = DisplayStyle.None;
            iconWrap.Add(_crownBadge);
            _bannerCard.Add(iconWrap);

            // Coluna de texto + barra de progresso de estágio
            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.flexGrow = 1;
            textCol.style.flexDirection = FlexDirection.Column;

            _modeTagLabel = new Label { pickingMode = PickingMode.Ignore };
            _modeTagLabel.style.fontSize = 10;
            _modeTagLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _modeTagLabel.style.color = new Color(1f, 0.85f, 0.42f);
            _modeTagLabel.style.letterSpacing = 1.4f;
            _modeTagLabel.style.marginBottom = 1;
            textCol.Add(_modeTagLabel);

            _titleLabel = new Label { pickingMode = PickingMode.Ignore };
            _titleLabel.style.fontSize = 16;
            _titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLabel.style.color = Color.white;
            _titleLabel.style.whiteSpace = WhiteSpace.NoWrap;
            textCol.Add(_titleLabel);

            _stageLabel = new Label { pickingMode = PickingMode.Ignore };
            _stageLabel.style.fontSize = 11;
            _stageLabel.style.color = new Color(0.76f, 0.90f, 1f);
            _stageLabel.style.marginBottom = 4;
            textCol.Add(_stageLabel);

            _progressTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            _progressTrack.style.height = 5;
            _progressTrack.style.borderTopLeftRadius = 3;
            _progressTrack.style.borderTopRightRadius = 3;
            _progressTrack.style.borderBottomLeftRadius = 3;
            _progressTrack.style.borderBottomRightRadius = 3;
            _progressTrack.style.backgroundColor = new Color(0.08f, 0.14f, 0.24f, 0.9f);
            _progressTrack.style.overflow = Overflow.Hidden;

            _progressFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _progressFill.style.height = Length.Percent(100);
            _progressFill.style.width = Length.Percent(0);
            _progressFill.style.backgroundColor = new Color(0.32f, 0.92f, 1f);
            _progressTrack.Add(_progressFill);
            textCol.Add(_progressTrack);

            _bannerCard.Add(textCol);
            _root.Add(_bannerCard);
        }

        private void Update()
        {
            if (_bannerCard == null)
            {
                if (_root == null) BuildUi();
                if (_bannerCard == null) return;
            }

            var snap = SkillMultiStageChoreographyDirector.FeaturedSnapshot;
            if (!snap.IsActive || snap.Profile == null)
            {
                if (_bannerCard.style.display != DisplayStyle.None)
                {
                    _bannerCard.style.display = DisplayStyle.None;
                    _edgeFractureLayer.style.display = DisplayStyle.None;
                }
                return;
            }

            _renderSnap = snap;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool leg = snap.IsAscendedLegendary;

            // Fade suave de entrada e saída
            float u = Mathf.Clamp01(snap.TotalProgress01);
            float fade = u < 0.08f ? (u / 0.08f) : (u > 0.88f ? (1f - u) / 0.12f : 1f);
            fade = Mathf.Clamp01(fade);

            _bannerCard.style.display = DisplayStyle.Flex;
            _bannerCard.style.opacity = fade;

            Color accent = leg
                ? ParseColor(snap.AccentColorHex, new Color(1f, 0.84f, 0.36f))
                : snap.PrimaryColor;
            Color secondary = snap.SecondaryColor;

            _bannerCard.style.borderTopColor = accent;
            _bannerCard.style.borderBottomColor = accent;
            _bannerCard.style.borderLeftColor = secondary;
            _bannerCard.style.borderRightColor = secondary;

            if (leg != _lastWasLegendary)
            {
                _lastWasLegendary = leg;
                if (leg && _flowTex != null)
                    _bannerCard.style.backgroundImage = new StyleBackground(_flowTex);
                else if (_frameTex != null)
                    _bannerCard.style.backgroundImage = new StyleBackground(_frameTex);
            }

            _crownBadge.style.display = leg ? DisplayStyle.Flex : DisplayStyle.None;
            _ringAngleDeg = (_ringAngleDeg + (leg ? 135f : 68f) * dt) % 360f;
            _emblemRing.style.rotate = new Rotate(new Angle(_ringAngleDeg, AngleUnit.Degree));
            _emblemRing.style.unityBackgroundImageTintColor = accent;

            string title = leg && !string.IsNullOrEmpty(snap.LegendaryModeTitle)
                ? snap.LegendaryModeTitle
                : snap.Profile.DisplayNamePt;
            string tag = leg
                ? (string.IsNullOrEmpty(snap.RealityEffectTag) ? "MODO LENDÁRIO · REALIDADE FRATURADA" : $"MODO LENDÁRIO · {snap.RealityEffectTag.ToUpperInvariant()}")
                : (string.IsNullOrEmpty(snap.Profile.OwnerLabelPt) ? "COREOGRAFIA CÓSMICA" : snap.Profile.OwnerLabelPt.ToUpperInvariant());

            int totalStages = Math.Max(1, snap.Profile.StageCount);
            int curStage = Mathf.Clamp(snap.CurrentStageIndex, 0, totalStages - 1);
            string stageTitle = snap.Profile.Stages != null && curStage < snap.Profile.Stages.Length
                ? snap.Profile.Stages[curStage].TitlePt
                : "Ressonância";

            _modeTagLabel.text = tag;
            _modeTagLabel.style.color = leg ? new Color(1f, 0.87f, 0.44f) : secondary;
            _titleLabel.text = title;
            _stageLabel.text = $"Estágio {curStage + 1}/{totalStages} · {stageTitle}";
            _progressFill.style.width = Length.Percent(Mathf.Clamp01(u) * 100f);
            _progressFill.style.backgroundColor = accent;

            // Fratura cromática de tela inteira somente para habilidades Ascendidas!
            if (leg)
            {
                _edgePulse = (float)Math.Sin(Time.unscaledTime * 8.5f) * 0.5f + 0.5f;
                _edgeFractureLayer.style.display = DisplayStyle.Flex;
                _edgeFractureLayer.style.opacity = fade * (0.45f + 0.35f * _edgePulse);
                _edgeFractureLayer.MarkDirtyRepaint();
            }
            else if (_edgeFractureLayer.style.display != DisplayStyle.None)
            {
                _edgeFractureLayer.style.display = DisplayStyle.None;
            }
        }

        private void DrawLegendaryEdgeFracture(MeshGenerationContext mgc)
        {
            var r = _edgeFractureLayer.contentRect;
            if (r.width < 10f || r.height < 10f) return;
            var p = mgc.painter2D;
            Color gold = new Color(1f, 0.84f, 0.36f, 0.42f);
            Color cyan = new Color(0.28f, 0.92f, 1f, 0.30f);

            // Cantos prismáticos estilo "vidro espacial rachando"
            p.lineWidth = 2.4f;
            p.strokeColor = gold;
            DrawCornerCrack(p, 0, 0, 1, 1, r.width * 0.14f, r.height * 0.14f);
            DrawCornerCrack(p, r.width, 0, -1, 1, r.width * 0.14f, r.height * 0.14f);
            DrawCornerCrack(p, 0, r.height, 1, -1, r.width * 0.14f, r.height * 0.14f);
            DrawCornerCrack(p, r.width, r.height, -1, -1, r.width * 0.14f, r.height * 0.14f);

            p.lineWidth = 1.4f;
            p.strokeColor = cyan;
            DrawCornerCrack(p, 8, 6, 1, 1, r.width * 0.10f, r.height * 0.11f);
            DrawCornerCrack(p, r.width - 8, 6, -1, 1, r.width * 0.10f, r.height * 0.11f);
        }

        private static void DrawCornerCrack(Painter2D p, float ox, float oy, float dx, float dy, float sx, float sy)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(ox, oy));
            p.LineTo(new Vector2(ox + dx * sx * 0.42f, oy + dy * sy * 0.28f));
            p.LineTo(new Vector2(ox + dx * sx * 0.72f, oy + dy * sy * 0.18f));
            p.MoveTo(new Vector2(ox + dx * sx * 0.42f, oy + dy * sy * 0.28f));
            p.LineTo(new Vector2(ox + dx * sx * 0.34f, oy + dy * sy * 0.75f));
            p.LineTo(new Vector2(ox + dx * sx * 0.58f, oy + dy * sy * 0.96f));
            p.Stroke();
        }

        private static Color ParseColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }
    }
}
