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
        private PanelSettings _ownedPanelSettings;
        private VisualElement _root;
        private VisualElement _bannerCard;
        private VisualElement _emblemRing;
        private VisualElement _skillIcon;
        private VisualElement _crownBadge;
        private VisualElement _edgeFractureLayer;
        private Label _modeTagLabel;
        private Label _titleLabel;
        private Label _stageLabel;
        private VisualElement _progressTrack;
        private VisualElement _progressFill;

        private Texture2D _frameTex;
        private Texture2D _ringTex;
        private Texture2D _crownTex;
        private string _lastSkillIconId;
        private float _ringAngleDeg;
        private bool _lastWasLegendary;
        private float _edgePulse;
        private ActiveSkillStageSnapshot _renderSnap;

        private VisualElement _cachedSpaceHostRoot;
        private VisualElement _cachedSpaceHudRoot;
        private VisualElement _cachedStoryUxRoot;
        private VisualElement _cachedStoryHudWrap;
        private VisualElement _cachedStoryHudCard;
        private VisualElement _cachedCosmicStrip;
        private VisualElement _cachedAutopilotPill;
        private VisualElement _cachedBossBar;
        private VisualElement _cachedKillHudModal;
        private VisualElement _cachedWarningPill;
        private int _lastSpaceHudChildCount = -1;
        private float _nextSpaceHostLookupTime;

        private const float BannerWidthPx = 500f;
        private const float BannerHeightPx = 93f;
        private const float SocketCenterX = 84f;   // 241 / 1440 * 500
        private const float SocketCenterY = 46.5f; // 134 / 268 * 93
        private const float SpaceStoryFallbackBottomPx = 264f;
        private const float SpaceTopObstacleGapPx = 12f;
        private const float SpaceNonLegendaryMaxTopPx = 365f;
        private const float SpaceLegendaryMaxTopPx = 385f;

        public static bool IsBannerVisible { get; private set; }
        public static float ActiveBannerBottomPx { get; private set; }

        public static float ComputeBannerTopPx(bool targetHeaderVisible, float targetHeaderBottomY)
        {
            if (!targetHeaderVisible) return 18f;
            return Mathf.Max(92f, targetHeaderBottomY + 8f);
        }

        public static float ComputeBannerTopPx(
            bool targetHeaderVisible,
            float targetHeaderBottomY,
            bool spaceStoryHudVisible,
            float spaceTopObstacleBottomY = 0f)
        {
            float top = ComputeBannerTopPx(targetHeaderVisible, targetHeaderBottomY);
            if (spaceStoryHudVisible)
            {
                float storyClearTop = Mathf.Max(
                    SpaceStoryFallbackBottomPx + SpaceTopObstacleGapPx,
                    spaceTopObstacleBottomY + SpaceTopObstacleGapPx);
                top = Mathf.Max(top, storyClearTop);
            }
            else if (spaceTopObstacleBottomY > 0f)
            {
                top = Mathf.Max(top, spaceTopObstacleBottomY + SpaceTopObstacleGapPx);
            }
            return top;
        }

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
            IsBannerVisible = false;
            ActiveBannerBottomPx = 0f;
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
            _crownTex = Resources.Load<Texture2D>(SkillAscensionConstants.CrownIconResourcePath);
            BuildUi();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                IsBannerVisible = false;
                ActiveBannerBottomPx = 0f;
            }
            if (_ownedPanelSettings != null)
            {
                if (Application.isPlaying) Destroy(_ownedPanelSettings);
                else DestroyImmediate(_ownedPanelSettings);
                _ownedPanelSettings = null;
            }
        }

        private PanelSettings AcquirePanelSettings()
        {
            if (_ownedPanelSettings != null) return _ownedPanelSettings;
            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            if (sharedPs == null)
            {
                var found = Resources.FindObjectsOfTypeAll<PanelSettings>();
                if (found != null && found.Length > 0) sharedPs = found[0];
            }
            _ownedPanelSettings = sharedPs != null
                ? Instantiate(sharedPs)
                : ScriptableObject.CreateInstance<PanelSettings>();
            _ownedPanelSettings.name = "SkillStageLegendaryHud_PanelSettings";
            if (_ownedPanelSettings.themeStyleSheet == null)
            {
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null) _ownedPanelSettings.themeStyleSheet = defaultTheme;
            }
            _ownedPanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _ownedPanelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _ownedPanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _ownedPanelSettings.match = 0.5f;
            _ownedPanelSettings.sortingOrder = 190;
            return _ownedPanelSettings;
        }

        private void BuildUi()
        {
            var panelSettings = AcquirePanelSettings();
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

            // Moldura PNG chanfrada real (1440x268 -> 500x93, proporção 1:1) SEM borda retangular externa
            _bannerCard = new VisualElement { name = "skill_stage_hud_banner" };
            _bannerCard.pickingMode = PickingMode.Ignore;
            _bannerCard.style.position = Position.Absolute;
            _bannerCard.style.top = ComputeBannerTopPx(CombatTargetHeaderHud.AnyHeaderVisible, CombatTargetHeaderHud.ActiveHeaderBottomReferenceY);
            _bannerCard.style.left = Length.Percent(50);
            _bannerCard.style.translate = new Translate(Length.Percent(-50), 0);
            _bannerCard.style.width = BannerWidthPx;
            _bannerCard.style.height = BannerHeightPx;
            _bannerCard.style.backgroundColor = _frameTex != null ? Color.clear : new Color(0.03f, 0.05f, 0.11f, 0.86f);
            _bannerCard.style.borderTopWidth = 0;
            _bannerCard.style.borderBottomWidth = 0;
            _bannerCard.style.borderLeftWidth = 0;
            _bannerCard.style.borderRightWidth = 0;
            _bannerCard.style.display = DisplayStyle.None;
            if (_frameTex != null)
            {
                _bannerCard.style.backgroundImage = new StyleBackground(_frameTex);
                _bannerCard.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }

            // Encaixe circular exato à esquerda da moldura: ícone real da skill PNG + anel giratório (ou coroa no Modo Lendário)
            var iconWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            iconWrap.style.position = Position.Absolute;
            iconWrap.style.width = 48;
            iconWrap.style.height = 48;
            iconWrap.style.left = SocketCenterX - 24f;
            iconWrap.style.top = SocketCenterY - 24f;
            iconWrap.style.alignItems = Align.Center;
            iconWrap.style.justifyContent = Justify.Center;

            _skillIcon = new VisualElement { name = "skill_stage_icon", pickingMode = PickingMode.Ignore };
            _skillIcon.style.position = Position.Absolute;
            _skillIcon.style.width = 36;
            _skillIcon.style.height = 36;
            _skillIcon.style.borderTopLeftRadius = 18;
            _skillIcon.style.borderTopRightRadius = 18;
            _skillIcon.style.borderBottomLeftRadius = 18;
            _skillIcon.style.borderBottomRightRadius = 18;
            _skillIcon.style.overflow = Overflow.Hidden;
            _skillIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            iconWrap.Add(_skillIcon);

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

            // Coluna de texto + barra de progresso alinhada à cavidade escura interna (334..1257 / 1440 * 500)
            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.position = Position.Absolute;
            textCol.style.left = 122;
            textCol.style.right = 70;
            textCol.style.top = 12;
            textCol.style.bottom = 14;
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.justifyContent = Justify.Center;

            _modeTagLabel = new Label { pickingMode = PickingMode.Ignore };
            _modeTagLabel.style.fontSize = 10;
            _modeTagLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _modeTagLabel.style.color = new Color(1f, 0.85f, 0.42f);
            _modeTagLabel.style.letterSpacing = 1.2f;
            _modeTagLabel.style.marginBottom = 0;
            _modeTagLabel.style.overflow = Overflow.Hidden;
            _modeTagLabel.style.textOverflow = TextOverflow.Ellipsis;
            _modeTagLabel.style.whiteSpace = WhiteSpace.NoWrap;
            textCol.Add(_modeTagLabel);

            _titleLabel = new Label { pickingMode = PickingMode.Ignore };
            _titleLabel.style.fontSize = 15;
            _titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLabel.style.color = Color.white;
            _titleLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _titleLabel.style.overflow = Overflow.Hidden;
            _titleLabel.style.textOverflow = TextOverflow.Ellipsis;
            _titleLabel.style.marginTop = -1;
            textCol.Add(_titleLabel);

            _stageLabel = new Label { pickingMode = PickingMode.Ignore };
            _stageLabel.style.fontSize = 11;
            _stageLabel.style.color = new Color(0.76f, 0.90f, 1f);
            _stageLabel.style.marginBottom = 4;
            _stageLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _stageLabel.style.overflow = Overflow.Hidden;
            _stageLabel.style.textOverflow = TextOverflow.Ellipsis;
            textCol.Add(_stageLabel);

            _progressTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            _progressTrack.style.height = 5;
            _progressTrack.style.borderTopLeftRadius = 3;
            _progressTrack.style.borderTopRightRadius = 3;
            _progressTrack.style.borderBottomLeftRadius = 3;
            _progressTrack.style.borderBottomRightRadius = 3;
            _progressTrack.style.backgroundColor = new Color(0.06f, 0.11f, 0.20f, 0.92f);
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
                IsBannerVisible = false;
                ActiveBannerBottomPx = 0f;
                return;
            }

            _renderSnap = snap;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool leg = snap.IsAscendedLegendary;

            ProbeSpaceTopHudClearance(out bool storyHudVisible, out float spaceTopObstacleBottomY);
            float bannerTopPx = ComputeBannerTopPx(
                CombatTargetHeaderHud.AnyHeaderVisible,
                CombatTargetHeaderHud.ActiveHeaderBottomReferenceY,
                storyHudVisible,
                spaceTopObstacleBottomY);

            // Fade suave de entrada e saída
            float u = Mathf.Clamp01(snap.TotalProgress01);
            float fade = u < 0.08f ? (u / 0.08f) : (u > 0.88f ? (1f - u) / 0.12f : 1f);
            fade = Mathf.Clamp01(fade);

            // Se ATO I + banners de combate empilharem demais no topo central, evita invadir a mira com banner rotineiro
            if (storyHudVisible && !leg && bannerTopPx > SpaceNonLegendaryMaxTopPx)
            {
                if (_bannerCard.style.display != DisplayStyle.None)
                    _bannerCard.style.display = DisplayStyle.None;
                if (_edgeFractureLayer.style.display != DisplayStyle.None)
                    _edgeFractureLayer.style.display = DisplayStyle.None;
                IsBannerVisible = false;
                ActiveBannerBottomPx = 0f;
                return;
            }

            if (storyHudVisible && leg && bannerTopPx > SpaceLegendaryMaxTopPx)
                bannerTopPx = SpaceLegendaryMaxTopPx;

            _bannerCard.style.display = DisplayStyle.Flex;
            _bannerCard.style.opacity = fade;
            _bannerCard.style.top = bannerTopPx;
            IsBannerVisible = fade > 0.02f;
            ActiveBannerBottomPx = IsBannerVisible ? (bannerTopPx + BannerHeightPx) : 0f;

            Color accent = leg
                ? ParseColor(snap.AccentColorHex, new Color(1f, 0.84f, 0.36f))
                : snap.PrimaryColor;
            Color secondary = snap.SecondaryColor;

            if (leg != _lastWasLegendary)
            {
                _lastWasLegendary = leg;
                if (_frameTex != null)
                {
                    _bannerCard.style.unityBackgroundImageTintColor = leg
                        ? new Color(1.18f, 1.02f, 0.72f, 1f)
                        : Color.white;
                }
            }

            string skillId = snap.Profile.SkillId;
            if (!string.Equals(_lastSkillIconId, skillId, StringComparison.Ordinal))
            {
                _lastSkillIconId = skillId;
                var iconTex = CombatSkillIconResolver.Resolve(skillId);
                _skillIcon.style.backgroundImage = iconTex != null ? new StyleBackground(iconTex) : StyleKeyword.None;
            }

            _skillIcon.style.display = leg ? DisplayStyle.None : DisplayStyle.Flex;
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

        private void ProbeSpaceTopHudClearance(out bool storyHudVisible, out float topObstacleBottomY)
        {
            storyHudVisible = false;
            topObstacleBottomY = 0f;

            EnsureSpaceHudRefs();
            if (_cachedSpaceHudRoot == null || !IsElementVisibleInHierarchy(_cachedSpaceHudRoot, _cachedSpaceHostRoot))
                return;

            float rootTopY = float.IsNaN(_cachedSpaceHudRoot.worldBound.yMin) ? 0f : _cachedSpaceHudRoot.worldBound.yMin;
            storyHudVisible = _cachedStoryHudWrap != null
                && _cachedStoryHudWrap.style.display != DisplayStyle.None
                && (_cachedStoryUxRoot == null || _cachedStoryUxRoot.style.display != DisplayStyle.None)
                && IsElementVisibleInHierarchy(_cachedStoryHudWrap, _cachedSpaceHudRoot);

            float ownPanelH = _root != null ? _root.resolvedStyle.height : float.NaN;
            if (storyHudVisible)
            {
                float storyBottom = MeasureElementBottomY(_cachedStoryHudCard, _cachedSpaceHudRoot, rootTopY, ownPanelH);
                if (storyBottom <= 0f)
                    storyBottom = MeasureElementBottomY(_cachedStoryHudWrap, _cachedSpaceHudRoot, rootTopY, ownPanelH);
                topObstacleBottomY = Mathf.Max(topObstacleBottomY, storyBottom > 0f ? storyBottom : SpaceStoryFallbackBottomPx);
            }

            AccumulateElementBottomY(_cachedCosmicStrip, _cachedSpaceHudRoot, rootTopY, ownPanelH, ref topObstacleBottomY);
            AccumulateElementBottomY(_cachedAutopilotPill, _cachedSpaceHudRoot, rootTopY, ownPanelH, ref topObstacleBottomY);
            AccumulateElementBottomY(_cachedBossBar, _cachedSpaceHudRoot, rootTopY, ownPanelH, ref topObstacleBottomY);
            AccumulateElementBottomY(_cachedKillHudModal, _cachedSpaceHudRoot, rootTopY, ownPanelH, ref topObstacleBottomY);
            AccumulateElementBottomY(_cachedWarningPill, _cachedSpaceHudRoot, rootTopY, ownPanelH, ref topObstacleBottomY);
        }

        private void EnsureSpaceHudRefs()
        {
            if (_cachedSpaceHostRoot == null || _cachedSpaceHostRoot.panel == null)
            {
                if (Time.unscaledTime < _nextSpaceHostLookupTime)
                    return;
                _nextSpaceHostLookupTime = Time.unscaledTime + 0.5f;

                var uiMgr = FindFirstObjectByType<UIThemeAndPanelManager>();
                _cachedSpaceHostRoot = uiMgr != null ? uiMgr.Root : null;
                if (_cachedSpaceHostRoot == null)
                {
                    var standaloneGo = GameObject.Find("SpaceFlightHud_UIDoc");
                    var standaloneDoc = standaloneGo != null ? standaloneGo.GetComponent<UIDocument>() : null;
                    _cachedSpaceHostRoot = standaloneDoc != null ? standaloneDoc.rootVisualElement : null;
                }
                _cachedSpaceHudRoot = null;
                _lastSpaceHudChildCount = -1;
            }

            if (_cachedSpaceHostRoot == null)
            {
                ClearSpaceHudRefs();
                return;
            }

            if (_cachedSpaceHudRoot == null || _cachedSpaceHudRoot.parent != _cachedSpaceHostRoot)
            {
                _cachedSpaceHudRoot = _cachedSpaceHostRoot.Q("space_flight_hud_root");
                _lastSpaceHudChildCount = -1;
            }

            if (_cachedSpaceHudRoot == null)
            {
                ClearSpaceHudRefs();
                return;
            }

            if (_cachedSpaceHudRoot.childCount == _lastSpaceHudChildCount)
                return;

            _lastSpaceHudChildCount = _cachedSpaceHudRoot.childCount;
            _cachedStoryUxRoot = _cachedSpaceHudRoot.Q("ArmadaUniqueSkillUxRoot");
            _cachedStoryHudWrap = _cachedStoryUxRoot?.Q(className: "story-hud-wrap");
            _cachedStoryHudCard = _cachedStoryHudWrap?.Q(className: "story-hud-card");
            _cachedCosmicStrip = _cachedSpaceHudRoot.Q("CosmicActTacticalStrip");
            _cachedAutopilotPill = _cachedSpaceHudRoot.Q("SpaceAutopilotPill");
            _cachedBossBar = _cachedSpaceHudRoot.Q("SpaceOrbitalBossBar");
            _cachedKillHudModal = _cachedSpaceHudRoot.Q("SpaceHardcoreKillHudModal");
            _cachedWarningPill = _cachedSpaceHudRoot.Q("SpaceWarningPill");
        }

        private void ClearSpaceHudRefs()
        {
            _cachedSpaceHudRoot = null;
            _cachedStoryUxRoot = null;
            _cachedStoryHudWrap = null;
            _cachedStoryHudCard = null;
            _cachedCosmicStrip = null;
            _cachedAutopilotPill = null;
            _cachedBossBar = null;
            _cachedKillHudModal = null;
            _cachedWarningPill = null;
            _lastSpaceHudChildCount = -1;
        }

        private static bool IsElementVisibleInHierarchy(VisualElement el, VisualElement stopAt)
        {
            VisualElement cur = el;
            while (cur != null)
            {
                if (cur.style.display == DisplayStyle.None)
                    return false;
                if (cur.panel != null && cur.resolvedStyle.display == DisplayStyle.None)
                    return false;
                if (cur == stopAt)
                    break;
                cur = cur.parent;
            }
            return true;
        }

        private static void AccumulateElementBottomY(
            VisualElement el,
            VisualElement spaceRoot,
            float rootTopY,
            float ownPanelH,
            ref float maxBottomY)
        {
            if (el == null || !IsElementVisibleInHierarchy(el, spaceRoot)) return;
            float bottom = MeasureElementBottomY(el, spaceRoot, rootTopY, ownPanelH);
            if (bottom > maxBottomY)
                maxBottomY = bottom;
        }

        private static float MeasureElementBottomY(
            VisualElement el,
            VisualElement spaceRoot,
            float rootTopY,
            float ownPanelH)
        {
            if (el == null || el.panel == null) return 0f;
            Rect wb = el.worldBound;
            if (float.IsNaN(wb.yMax) || float.IsNaN(wb.height) || wb.height < 8f) return 0f;
            float bottom = wb.yMax - rootTopY;
            if (bottom <= 0f) return 0f;

            float spacePanelH = spaceRoot.resolvedStyle.height;
            if (!float.IsNaN(ownPanelH) && ownPanelH > 200f && !float.IsNaN(spacePanelH) && spacePanelH > 200f)
                return bottom * (ownPanelH / spacePanelH);
            return bottom;
        }

        private static Color ParseColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }
    }
}
