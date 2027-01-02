using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Camada AAA unificada de HUD sobre os personagens no mundo 3D (todas as 11 fases):
    /// 1. <b>Barra de Vida e Mana acima do Herói</b>: nome em ciano-galáctico, coroa dourada Anunnaki de líder
    ///    (<c>hud_hero_leader_crown.png</c>), barra carmesim de HP com brilho vítreo/shimmer e barra fina
    ///    azul-ciano de MP colada logo abaixo — limpa, compacta e sempre sincronizada ao herói ativo.
    /// 2. <b>Ícone &amp; Placa de Alvo Selecionado sobre o Inimigo</b>: asas cristalinas ciano luminosas
    ///    (<c>hud_target_lock_wing.png</c>, espelhadas à esquerda e à direita do nome do monstro), barra
    ///    carmesim de HP, selo de nível + seta ciano apontando para o alvo e retícula circular holográfica
    ///    no centro do inimigo (<c>hud_target_lock_reticle.png</c>) com distância em metros.
    /// </summary>
    public sealed class WorldOverheadVitalsAndTargetOverlay : MonoBehaviour
    {
        public const string RootName = "PD_WorldOverheadVitalsAndTargetOverlay";
        public const string TargetWingResource = "Textures/UI/Hud/Overhead/hud_target_lock_wing";
        public const string TargetReticleResource = "Textures/UI/Hud/Overhead/hud_target_lock_reticle";
        public const string LeaderCrownResource = "Textures/UI/Hud/Overhead/hud_hero_leader_crown";

        public const float HeroBarWidth = 114f;
        public const float HeroHpHeight = 8f;
        public const float HeroMpHeight = 4f;
        public const float TargetBarWidth = 134f;
        public const float TargetHpHeight = 9f;
        public const float TargetWingSize = 36f;
        public const float TargetReticleSize = 56f;

        private const int TargetStaleFrameLimit = 4;

        public static WorldOverheadVitalsAndTargetOverlay ActiveInstance { get; private set; }

        private static Transform _registeredHeroTransform;
        private static float _registeredHeroHeightOverride;

        private struct SelectedTargetSnapshot
        {
            public bool Active;
            public Transform TargetTransform;
            public Vector3 WorldBasePos;
            public bool UseExplicitWorldBase;
            public string DisplayName;
            public int Level;
            public float Hp01;
            public float HeightMeters;
            public float DistanceMeters;
            public bool IsBossOrElite;
            public bool GrayLevel;
            public int UpdatedFrame;
        }

        private static SelectedTargetSnapshot _selectedTarget;

        private Canvas _canvas;
        private RectTransform _overlayRoot;
        private Font _font;
        private GameSession _session;
        private Camera _cameraOverrideForTests;

        // ---- Hero Overhead HP + MP ----
        private RectTransform _heroRoot;
        private Text _heroNameText;
        private RawImage _heroCrownImg;
        private Image _heroHpFill;
        private Image _heroMpFill;
        private object _lastHeroUnitRef;
        private Transform _cachedHeroBoundsTransform;
        private float _cachedHeroHeight = 2.05f;
        private float _heroBoundsRefreshTimer;
        private float _displayedHeroHp = 1f;
        private float _displayedHeroMp = 1f;

        // ---- Selected Target Overhead Icon + Center Reticle ----
        private RectTransform _targetOverheadRoot;
        private RectTransform _targetNamePillRt;
        private RectTransform _targetWingLeftRt;
        private RectTransform _targetWingRightRt;
        private RawImage _targetWingLeftImg;
        private RawImage _targetWingRightImg;
        private Image _targetWingLeftHalo;
        private Image _targetWingRightHalo;
        private Text _targetNameText;
        private Image _targetHpFill;
        private Outline _targetHpOutline;
        private Text _targetLevelText;
        private RectTransform _targetDownArrowRt;
        private Text _targetDownArrowText;
        private string _lastMeasuredTargetName = "";
        private float _displayedTargetHp = 1f;
        private Transform _lastTargetTransformRef;

        private RectTransform _targetReticleRoot;
        private RawImage _targetReticleImg;
        private Text _targetDistanceText;

        // ---- Introspecção pública para QA / Testes EditMode ----
        public RectTransform HeroOverheadRoot => _heroRoot;
        public Text HeroNameText => _heroNameText;
        public RawImage HeroCrownImage => _heroCrownImg;
        public Image HeroHpFill => _heroHpFill;
        public Image HeroMpFill => _heroMpFill;
        public bool IsHeroOverheadVisible => _heroRoot != null && _heroRoot.gameObject.activeSelf;

        public RectTransform TargetOverheadRoot => _targetOverheadRoot;
        public RawImage TargetWingLeftImage => _targetWingLeftImg;
        public RawImage TargetWingRightImage => _targetWingRightImg;
        public Text TargetNameText => _targetNameText;
        public Image TargetHpFill => _targetHpFill;
        public Text TargetLevelText => _targetLevelText;
        public RectTransform TargetReticleRoot => _targetReticleRoot;
        public RawImage TargetReticleImage => _targetReticleImg;
        public Text TargetDistanceText => _targetDistanceText;
        public bool IsTargetOverheadVisible => _targetOverheadRoot != null && _targetOverheadRoot.gameObject.activeSelf;
        public bool IsTargetReticleVisible => _targetReticleRoot != null && _targetReticleRoot.gameObject.activeSelf;

        /// <summary>Retorna o retângulo em pixels de tela da placa de alvo selecionado para evitar sobreposição com barras de outros monstros.</summary>
        public static bool TryGetActiveTargetScreenRect(out Rect screenRect)
        {
            var inst = ActiveInstance;
            if (inst == null || inst._targetOverheadRoot == null || !inst._targetOverheadRoot.gameObject.activeInHierarchy)
            {
                screenRect = default;
                return false;
            }
            var corners = new Vector3[4];
            inst._targetOverheadRoot.GetWorldCorners(corners);
            float minX = Mathf.Min(corners[0].x, corners[2].x);
            float maxX = Mathf.Max(corners[0].x, corners[2].x);
            float minY = Mathf.Min(corners[0].y, corners[2].y);
            float maxY = Mathf.Max(corners[0].y, corners[2].y);
            // Ajusta levemente a caixa ao redor da pílula + barra de HP + asas
            screenRect = new Rect(minX, minY + 10f, Mathf.Max(120f, maxX - minX), Mathf.Max(42f, (maxY - minY) - 10f));
            return true;
        }

        public static Transform RegisteredHeroTransform => _registeredHeroTransform;

        /// <summary>Registra o Transform do herói vivo no mundo 3D para a barra aérea de HP e MP.</summary>
        public static void RegisterLiveHero(Transform heroTransform, float heightMeters = 0f)
        {
            if (heroTransform == null) return;
            bool changed = !ReferenceEquals(_registeredHeroTransform, heroTransform);
            _registeredHeroTransform = heroTransform;
            _registeredHeroHeightOverride = heightMeters > 0.25f ? heightMeters : 0f;
            if (changed && ActiveInstance != null)
            {
                ActiveInstance._cachedHeroBoundsTransform = null;
                ActiveInstance._heroBoundsRefreshTimer = 0f;
            }
        }

        /// <summary>Remove o registro do herói apenas se coincidir com o Transform informado.</summary>
        public static void UnregisterLiveHero(Transform heroTransform)
        {
            if (ReferenceEquals(_registeredHeroTransform, heroTransform))
            {
                _registeredHeroTransform = null;
                _registeredHeroHeightOverride = 0f;
            }
        }

        /// <summary>Define o monstro/chefe atualmente selecionado pelo jogador para exibir o ícone AAA de alvo selecionado.</summary>
        public static void SetActiveSelectedTarget(
            Transform targetTransform,
            string displayName,
            int level,
            float hp01,
            float heightMeters,
            float distanceMeters,
            bool isBossOrElite = false,
            bool grayLevel = false)
        {
            if (targetTransform == null)
            {
                ClearActiveSelectedTarget();
                return;
            }

            _selectedTarget = new SelectedTargetSnapshot
            {
                Active = true,
                TargetTransform = targetTransform,
                WorldBasePos = targetTransform.position,
                UseExplicitWorldBase = false,
                DisplayName = displayName ?? "",
                Level = Mathf.Max(1, level),
                Hp01 = Mathf.Clamp01(hp01),
                HeightMeters = Mathf.Clamp(heightMeters > 0.2f ? heightMeters : 1.9f, 0.7f, 12f),
                DistanceMeters = Mathf.Max(0f, distanceMeters),
                IsBossOrElite = isBossOrElite,
                GrayLevel = grayLevel,
                UpdatedFrame = Time.frameCount
            };
        }

        /// <summary>Define um alvo selecionado por posição no mundo (ex.: soldados procedurais sem Transform próprio).</summary>
        public static void SetActiveSelectedWorldPosTarget(
            Vector3 worldBasePos,
            string displayName,
            int level,
            float hp01,
            float heightMeters,
            float distanceMeters,
            bool isBossOrElite = false,
            bool grayLevel = false)
        {
            _selectedTarget = new SelectedTargetSnapshot
            {
                Active = true,
                TargetTransform = null,
                WorldBasePos = worldBasePos,
                UseExplicitWorldBase = true,
                DisplayName = displayName ?? "",
                Level = Mathf.Max(1, level),
                Hp01 = Mathf.Clamp01(hp01),
                HeightMeters = Mathf.Clamp(heightMeters > 0.2f ? heightMeters : 1.9f, 0.7f, 12f),
                DistanceMeters = Mathf.Max(0f, distanceMeters),
                IsBossOrElite = isBossOrElite,
                GrayLevel = grayLevel,
                UpdatedFrame = Time.frameCount
            };
        }

        /// <summary>Limpa o marcador de alvo selecionado (quando o inimigo morre ou o alvo é desmarcado).</summary>
        public static void ClearActiveSelectedTarget()
        {
            _selectedTarget = default;
            if (ActiveInstance != null)
            {
                if (ActiveInstance._targetOverheadRoot != null)
                    ActiveInstance._targetOverheadRoot.gameObject.SetActive(false);
                if (ActiveInstance._targetReticleRoot != null)
                    ActiveInstance._targetReticleRoot.gameObject.SetActive(false);
            }
        }

        /// <summary>Indica se este overlay já está renderizando a placa selecionada AAA para o Transform informado (evita barra duplicada).</summary>
        public static bool IsDisplayingTarget(Transform candidate)
        {
            if (candidate == null || ActiveInstance == null || !_selectedTarget.Active) return false;
            return ReferenceEquals(_selectedTarget.TargetTransform, candidate);
        }

        public static void ResetStaticStateForTests()
        {
            _registeredHeroTransform = null;
            _registeredHeroHeightOverride = 0f;
            _selectedTarget = default;
        }

        public static WorldOverheadVitalsAndTargetOverlay Build(Transform canvasRoot, Font font, GameSession session)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.GetComponentInChildren<WorldOverheadVitalsAndTargetOverlay>(true);
            if (existing != null)
            {
                existing.Bind(session);
                return existing;
            }

            var go = new GameObject(RootName, typeof(RectTransform), typeof(WorldOverheadVitalsAndTargetOverlay));
            go.transform.SetParent(canvasRoot, false);
            go.transform.SetAsFirstSibling(); // sempre atrás de painéis, modais e tooltips do HUD

            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var overlay = go.GetComponent<WorldOverheadVitalsAndTargetOverlay>();
            overlay._overlayRoot = rt;
            overlay._canvas = canvasRoot.GetComponentInParent<Canvas>();
            overlay._font = font ?? PartyUiKit.TitleFont ?? PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            overlay._session = session;
            overlay.BuildUi();
            ActiveInstance = overlay;
            return overlay;
        }

        public void Bind(GameSession session)
        {
            if (session != null) _session = session;
        }

        public void ForceRefreshForTests(Camera cam = null)
        {
            _cameraOverrideForTests = cam;
            RefreshFrame(0.016f, snap: true);
        }

        private void OnEnable()
        {
            ActiveInstance = this;
        }

        private void OnDisable()
        {
            HideAllVisuals();
            if (ActiveInstance == this)
            {
                _selectedTarget = default;
                ActiveInstance = null;
            }
        }

        private void OnDestroy()
        {
            HideAllVisuals();
            if (ActiveInstance == this)
            {
                _selectedTarget = default;
                ActiveInstance = null;
            }
        }

        private void HideAllVisuals()
        {
            if (_heroRoot != null && _heroRoot.gameObject.activeSelf)
                _heroRoot.gameObject.SetActive(false);
            if (_targetOverheadRoot != null && _targetOverheadRoot.gameObject.activeSelf)
                _targetOverheadRoot.gameObject.SetActive(false);
            if (_targetReticleRoot != null && _targetReticleRoot.gameObject.activeSelf)
                _targetReticleRoot.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            RefreshFrame(Time.unscaledDeltaTime, snap: false);
        }

        private void RefreshFrame(float dt, bool snap)
        {
            bool modalBlocking = UIInputBlocker.IsModalOpen;
            Camera cam = _cameraOverrideForTests != null ? _cameraOverrideForTests : Camera.main;

            UpdateHeroOverheadBar(cam, dt, snap, modalBlocking);
            UpdateSelectedTargetIndicator(cam, dt, snap, modalBlocking);
        }

        // =========================================================================
        // 1. BARRA AÉREA DE VIDA & MANA ACIMA DO PERSONAGEM (HERÓI)
        // =========================================================================
        private void BuildHeroOverheadUi()
        {
            var go = new GameObject("HeroOverheadVitals", typeof(RectTransform));
            go.transform.SetParent(_overlayRoot, false);
            _heroRoot = (RectTransform)go.transform;
            _heroRoot.anchorMin = _heroRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _heroRoot.pivot = new Vector2(0.5f, 0.5f);
            _heroRoot.sizeDelta = new Vector2(HeroBarWidth + 56f, 44f);

            // Nome do personagem em ciano-galáctico nítido acima da barra
            _heroNameText = CreateOutlinedLabel(_heroRoot, "HeroName", "", 13,
                new Color(0.39f, 0.93f, 0.98f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, 17f), new Vector2(210f, 20f));
            if (PartyUiKit.TitleFont != null) _heroNameText.font = PartyUiKit.TitleFont;

            // Coroa dourada Anunnaki de líder colada à esquerda das barras
            var crownGo = new GameObject("LeaderCrown", typeof(RectTransform), typeof(RawImage));
            crownGo.transform.SetParent(_heroRoot, false);
            var crt = (RectTransform)crownGo.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(-(HeroBarWidth * 0.5f + 13f), 0f);
            crt.sizeDelta = new Vector2(20f, 20f);
            _heroCrownImg = crownGo.GetComponent<RawImage>();
            _heroCrownImg.texture = HudUiKit.LoadTexture(LeaderCrownResource);
            _heroCrownImg.color = _heroCrownImg.texture != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            _heroCrownImg.raycastTarget = false;

            // Chassi duplo obsidiana com moldura fina ouro escovado (HP em cima + MP colada embaixo)
            float totalH = HeroHpHeight + HeroMpHeight + 3f; // 1px topo + 1px divisória + 1px base
            var chassis = CreateSolidRect(_heroRoot, "DualBarChassis",
                new Vector2(0f, 0f), new Vector2(HeroBarWidth + 2f, totalH),
                new Color(0.032f, 0.044f, 0.082f, 0.92f));
            var chassisOl = chassis.AddComponent<Outline>();
            chassisOl.effectColor = new Color(0.78f, 0.66f, 0.36f, 0.80f);
            chassisOl.effectDistance = new Vector2(1.1f, -1.1f);

            // Faixa HP (superior, 8px)
            float hpCenterY = (totalH * 0.5f) - 1f - (HeroHpHeight * 0.5f);
            var hpTrough = CreateSolidRect(chassis.transform, "HpTrough",
                new Vector2(0f, hpCenterY), new Vector2(HeroBarWidth, HeroHpHeight),
                new Color(0.11f, 0.035f, 0.055f, 0.92f));

            var hpFillGo = CreateSolidRect(hpTrough.transform, "HpFill",
                Vector2.zero, new Vector2(HeroBarWidth, HeroHpHeight),
                new Color(0.93f, 0.23f, 0.34f, 1f));
            _heroHpFill = SetupHorizontalFill(hpFillGo.GetComponent<Image>());
            MobHealthBarShimmer.Attach(_heroHpFill);

            var hpSheen = CreateSolidRect(hpTrough.transform, "HpSheen",
                new Vector2(0f, HeroHpHeight * 0.28f), new Vector2(HeroBarWidth, 2.5f),
                new Color(1f, 0.72f, 0.78f, 0.26f));
            hpSheen.GetComponent<Image>().raycastTarget = false;

            // Faixa MP (inferior, 4px, colada diretamente abaixo da vida)
            float mpCenterY = -(totalH * 0.5f) + 1f + (HeroMpHeight * 0.5f);
            var mpTrough = CreateSolidRect(chassis.transform, "MpTrough",
                new Vector2(0f, mpCenterY), new Vector2(HeroBarWidth, HeroMpHeight),
                new Color(0.03f, 0.08f, 0.14f, 0.92f));

            var mpFillGo = CreateSolidRect(mpTrough.transform, "MpFill",
                Vector2.zero, new Vector2(HeroBarWidth, HeroMpHeight),
                new Color(0.16f, 0.73f, 1.00f, 1f));
            _heroMpFill = SetupHorizontalFill(mpFillGo.GetComponent<Image>());

            var mpSheen = CreateSolidRect(mpTrough.transform, "MpSheen",
                new Vector2(0f, HeroMpHeight * 0.26f), new Vector2(HeroBarWidth, 1.4f),
                new Color(0.75f, 0.96f, 1.00f, 0.34f));
            mpSheen.GetComponent<Image>().raycastTarget = false;

            go.SetActive(false);
        }

        private void UpdateHeroOverheadBar(Camera cam, float dt, bool snap, bool modalBlocking)
        {
            if (_heroRoot == null) return;
            var hero = (_session != null && _session.PlayerSquad != null && _session.PlayerSquad.Count > 0)
                ? _session.PlayerSquad[0]
                : null;

            Transform heroT = _registeredHeroTransform;
            if (modalBlocking || cam == null || hero == null || heroT == null || !heroT.gameObject.activeInHierarchy)
            {
                if (_heroRoot.gameObject.activeSelf) _heroRoot.gameObject.SetActive(false);
                return;
            }

            float headHeight = ResolveHeroHeadHeight(heroT, dt);
            Vector3 worldHead = heroT.position + Vector3.up * (headHeight + 0.30f);
            Vector3 sp = cam.WorldToScreenPoint(worldHead);
            if (!EnemyCombatBarRules.IsScreenAnchorVisible(sp.x, sp.y, sp.z, Screen.width, Screen.height, marginPx: 48f, minDepth: 0.1f, maxDepth: 95f))
            {
                if (_heroRoot.gameObject.activeSelf) _heroRoot.gameObject.SetActive(false);
                return;
            }

            if (!_heroRoot.gameObject.activeSelf) _heroRoot.gameObject.SetActive(true);
            PlaceAtScreenPoint(_heroRoot, sp);

            string heroName = !string.IsNullOrEmpty(hero.Name) ? hero.Name : "Kael";
            if (_heroNameText != null && !string.Equals(_heroNameText.text, heroName, StringComparison.Ordinal))
                _heroNameText.text = heroName;

            float targetHp = hero.MaxHp > 0 ? Mathf.Clamp01((float)hero.CurrentHp / hero.MaxHp) : 0f;
            float targetMp = hero.MaxMp > 0 ? Mathf.Clamp01((float)hero.CurrentMp / hero.MaxMp) : 0f;

            bool heroChanged = !ReferenceEquals(_lastHeroUnitRef, hero);
            if (heroChanged || snap || HudUiKit.CheapMotion)
            {
                _lastHeroUnitRef = hero;
                _displayedHeroHp = targetHp;
                _displayedHeroMp = targetMp;
            }
            else
            {
                float step = Mathf.Clamp01(dt * 12f);
                _displayedHeroHp = Mathf.Lerp(_displayedHeroHp, targetHp, step);
                _displayedHeroMp = Mathf.Lerp(_displayedHeroMp, targetMp, step);
            }

            if (_heroHpFill != null)
            {
                _heroHpFill.fillAmount = _displayedHeroHp;
                if (targetHp <= 0.25f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
                    _heroHpFill.color = Color.Lerp(new Color(0.95f, 0.20f, 0.26f, 1f), new Color(1.00f, 0.38f, 0.32f, 1f), pulse);
                }
                else
                {
                    _heroHpFill.color = new Color(0.93f, 0.23f, 0.34f, 1f);
                }
            }

            if (_heroMpFill != null)
                _heroMpFill.fillAmount = _displayedHeroMp;
        }

        private float ResolveHeroHeadHeight(Transform heroT, float dt)
        {
            if (_registeredHeroHeightOverride > 0.25f) return _registeredHeroHeightOverride;
            _heroBoundsRefreshTimer -= dt;
            if (!ReferenceEquals(_cachedHeroBoundsTransform, heroT) || _heroBoundsRefreshTimer <= 0f)
            {
                _cachedHeroBoundsTransform = heroT;
                _heroBoundsRefreshTimer = 0.75f;
                if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(heroT, out var b) && b.size.y > 0.35f)
                    _cachedHeroHeight = Mathf.Clamp(b.max.y - heroT.position.y, 1.35f, 3.10f);
                else
                    _cachedHeroHeight = 1.98f;
            }
            return _cachedHeroHeight;
        }

        // =========================================================================
        // 2. ÍCONE DE ALVO SELECIONADO SOBRE O INIMIGO + RETÍCULA HOLOGRÁFICA
        // =========================================================================
        private void BuildSelectedTargetUi()
        {
            // ---- Grupo Aéreo (Asas Ciano ◀ [Nome] ▶ + Barra HP + Nível + Seta ▾) ----
            var go = new GameObject("SelectedTargetOverhead", typeof(RectTransform));
            go.transform.SetParent(_overlayRoot, false);
            _targetOverheadRoot = (RectTransform)go.transform;
            _targetOverheadRoot.anchorMin = _targetOverheadRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _targetOverheadRoot.pivot = new Vector2(0.5f, 0.5f);
            _targetOverheadRoot.sizeDelta = new Vector2(280f, 76f);

            // Pílula escura obsidiana translúcida (limpa, sem caixa grossa) com filetes ciano sutis topo/base
            var pillGo = CreateSolidRect(_targetOverheadRoot, "TargetNamePill",
                new Vector2(0f, 12f), new Vector2(156f, 24f),
                new Color(0.032f, 0.044f, 0.088f, 0.80f));
            _targetNamePillRt = (RectTransform)pillGo.transform;

            var topLine = CreateSolidRect(pillGo.transform, "TopGlowLine",
                Vector2.zero, Vector2.zero, new Color(0.38f, 0.88f, 1f, 0.45f));
            var tlRt = (RectTransform)topLine.transform;
            tlRt.anchorMin = new Vector2(0.06f, 1f); tlRt.anchorMax = new Vector2(0.94f, 1f);
            tlRt.pivot = new Vector2(0.5f, 1f); tlRt.sizeDelta = new Vector2(0f, 1.2f);

            var botLine = CreateSolidRect(pillGo.transform, "BotGlowLine",
                Vector2.zero, Vector2.zero, new Color(0.38f, 0.88f, 1f, 0.35f));
            var blRt = (RectTransform)botLine.transform;
            blRt.anchorMin = new Vector2(0.06f, 0f); blRt.anchorMax = new Vector2(0.94f, 0f);
            blRt.pivot = new Vector2(0.5f, 0f); blRt.sizeDelta = new Vector2(0f, 1.2f);

            // Halo luminoso suave + Asas Cristalinas Ciano Esquerda (◀) e Direita (▶ espelhada)
            var wingTex = HudUiKit.LoadTexture(TargetWingResource);
            BuildTargetWing(_targetOverheadRoot, "TargetWingLeft", wingTex, mirrored: false,
                out _targetWingLeftRt, out _targetWingLeftImg, out _targetWingLeftHalo);
            BuildTargetWing(_targetOverheadRoot, "TargetWingRight", wingTex, mirrored: true,
                out _targetWingRightRt, out _targetWingRightImg, out _targetWingRightHalo);

            // Nome do monstro selecionado
            _targetNameText = CreateOutlinedLabel(_targetOverheadRoot, "TargetName", "", 13,
                new Color(1.00f, 0.54f, 0.58f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, 12f), new Vector2(250f, 22f));
            if (PartyUiKit.TitleFont != null) _targetNameText.font = PartyUiKit.TitleFont;

            // Barra carmesim de HP diretamente abaixo do nome
            var hpChassis = CreateSolidRect(_targetOverheadRoot, "TargetHpChassis",
                new Vector2(0f, -6f), new Vector2(TargetBarWidth + 2f, TargetHpHeight + 2f),
                new Color(0.032f, 0.036f, 0.062f, 0.92f));
            _targetHpOutline = hpChassis.AddComponent<Outline>();
            _targetHpOutline.effectColor = new Color(1.00f, 0.78f, 0.34f, 0.88f);
            _targetHpOutline.effectDistance = new Vector2(1.1f, -1.1f);

            var hpTrough = CreateSolidRect(hpChassis.transform, "TargetHpTrough",
                Vector2.zero, new Vector2(TargetBarWidth, TargetHpHeight),
                new Color(0.11f, 0.03f, 0.045f, 0.92f));

            var hpFillGo = CreateSolidRect(hpTrough.transform, "TargetHpFill",
                Vector2.zero, new Vector2(TargetBarWidth, TargetHpHeight),
                new Color(0.92f, 0.20f, 0.28f, 1f));
            _targetHpFill = SetupHorizontalFill(hpFillGo.GetComponent<Image>());
            MobHealthBarShimmer.Attach(_targetHpFill);

            CreateSolidRect(hpTrough.transform, "TargetHpSheen",
                new Vector2(0f, TargetHpHeight * 0.28f), new Vector2(TargetBarWidth, 2.5f),
                new Color(1f, 0.70f, 0.74f, 0.26f));

            // Nível do alvo + ponteiro ciano inferior apontando para o monstro
            _targetLevelText = CreateOutlinedLabel(_targetOverheadRoot, "TargetLevel", "1", 11,
                new Color(0.96f, 0.92f, 0.82f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, -20f), new Vector2(68f, 16f));

            _targetDownArrowText = CreateOutlinedLabel(_targetOverheadRoot, "TargetDownArrow", "▾", 13,
                new Color(0.38f, 0.92f, 1.00f, 0.96f), TextAnchor.MiddleCenter,
                new Vector2(0f, -31f), new Vector2(24f, 16f));
            _targetDownArrowRt = (RectTransform)_targetDownArrowText.transform;

            go.SetActive(false);

            // ---- Retícula Circular Holográfica no Tronco do Inimigo + Distância ("4m") ----
            var retGo = new GameObject("SelectedTargetReticle", typeof(RectTransform));
            retGo.transform.SetParent(_overlayRoot, false);
            _targetReticleRoot = (RectTransform)retGo.transform;
            _targetReticleRoot.anchorMin = _targetReticleRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _targetReticleRoot.pivot = new Vector2(0.5f, 0.5f);
            _targetReticleRoot.sizeDelta = new Vector2(TargetReticleSize, TargetReticleSize);

            var retImgGo = new GameObject("ReticleRing", typeof(RectTransform), typeof(RawImage));
            retImgGo.transform.SetParent(_targetReticleRoot, false);
            var rrt = (RectTransform)retImgGo.transform;
            rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one;
            rrt.offsetMin = Vector2.zero; rrt.offsetMax = Vector2.zero;
            _targetReticleImg = retImgGo.GetComponent<RawImage>();
            _targetReticleImg.texture = HudUiKit.LoadTexture(TargetReticleResource);
            _targetReticleImg.color = _targetReticleImg.texture != null ? new Color(0.86f, 0.98f, 1f, 0.86f) : new Color(1f, 1f, 1f, 0f);
            _targetReticleImg.raycastTarget = false;

            _targetDistanceText = CreateOutlinedLabel(_targetReticleRoot, "TargetDist", "", 11,
                new Color(0.90f, 0.97f, 1f, 0.94f), TextAnchor.MiddleLeft,
                new Vector2(TargetReticleSize * 0.5f + 22f, 0f), new Vector2(44f, 18f));

            retGo.SetActive(false);
        }

        private void BuildTargetWing(
            Transform parent,
            string name,
            Texture2D wingTex,
            bool mirrored,
            out RectTransform wingRt,
            out RawImage wingImg,
            out Image haloImg)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            wingRt = (RectTransform)go.transform;
            wingRt.anchorMin = wingRt.anchorMax = wingRt.pivot = new Vector2(0.5f, 0.5f);
            wingRt.sizeDelta = new Vector2(TargetWingSize, TargetWingSize);
            wingRt.anchoredPosition = new Vector2(mirrored ? 84f : -84f, 12f);
            wingRt.localScale = mirrored ? new Vector3(-1f, 1f, 1f) : Vector3.one;

            // Halo radial ciano suave atrás da asa cristalina
            haloImg = HudRightRailStyle.AddImage(wingRt, "Halo", HudRightRailStyle.GlowDot,
                new Color(0.24f, 0.86f, 1.00f, 0.34f), sliced: false);
            HudRightRailStyle.Stretch(haloImg, -6f);

            var imgGo = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
            imgGo.transform.SetParent(wingRt, false);
            var irt = (RectTransform)imgGo.transform;
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = Vector2.zero; irt.offsetMax = Vector2.zero;
            wingImg = imgGo.GetComponent<RawImage>();
            wingImg.texture = wingTex;
            wingImg.color = wingTex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            wingImg.raycastTarget = false;
        }

        private void UpdateSelectedTargetIndicator(Camera cam, float dt, bool snap, bool modalBlocking)
        {
            if (_targetOverheadRoot == null) return;

            bool stale = !snap && _selectedTarget.Active && (Time.frameCount - _selectedTarget.UpdatedFrame) > TargetStaleFrameLimit;
            bool invalidTarget = !_selectedTarget.Active || stale ||
                                 (!_selectedTarget.UseExplicitWorldBase &&
                                  (_selectedTarget.TargetTransform == null || !_selectedTarget.TargetTransform.gameObject.activeInHierarchy));

            if (modalBlocking || cam == null || invalidTarget)
            {
                if (stale) _selectedTarget.Active = false;
                if (_targetOverheadRoot.gameObject.activeSelf) _targetOverheadRoot.gameObject.SetActive(false);
                if (_targetReticleRoot != null && _targetReticleRoot.gameObject.activeSelf) _targetReticleRoot.gameObject.SetActive(false);
                return;
            }

            Vector3 basePos = _selectedTarget.UseExplicitWorldBase
                ? _selectedTarget.WorldBasePos
                : _selectedTarget.TargetTransform.position;

            Vector3 overheadWorld = basePos + Vector3.up * (_selectedTarget.HeightMeters + 0.44f);
            Vector3 spTop = cam.WorldToScreenPoint(overheadWorld);
            if (!EnemyCombatBarRules.IsScreenAnchorVisible(spTop.x, spTop.y, spTop.z, Screen.width, Screen.height, marginPx: 48f, minDepth: 0.1f, maxDepth: 110f))
            {
                if (_targetOverheadRoot.gameObject.activeSelf) _targetOverheadRoot.gameObject.SetActive(false);
                if (_targetReticleRoot != null && _targetReticleRoot.gameObject.activeSelf) _targetReticleRoot.gameObject.SetActive(false);
                return;
            }

            if (!_targetOverheadRoot.gameObject.activeSelf) _targetOverheadRoot.gameObject.SetActive(true);
            PlaceAtScreenPoint(_targetOverheadRoot, spTop);

            string name = _selectedTarget.DisplayName;
            if (!string.Equals(_lastMeasuredTargetName, name, StringComparison.Ordinal))
            {
                _lastMeasuredTargetName = name;
                _targetNameText.text = name;
                float prefW = Mathf.Clamp(_targetNameText.preferredWidth + 26f, 114f, 248f);
                _targetNamePillRt.sizeDelta = new Vector2(prefW, 24f);
                float wingOffset = prefW * 0.5f + 7f;
                _targetWingLeftRt.anchoredPosition = new Vector2(-wingOffset, 12f);
                _targetWingRightRt.anchoredPosition = new Vector2(wingOffset, 12f);
            }

            _targetNameText.color = _selectedTarget.IsBossOrElite
                ? new Color(1.00f, 0.84f, 0.44f, 1f)
                : new Color(1.00f, 0.55f, 0.59f, 1f);

            bool targetSwapped = !ReferenceEquals(_lastTargetTransformRef, _selectedTarget.TargetTransform);
            if (targetSwapped || snap || HudUiKit.CheapMotion)
            {
                _lastTargetTransformRef = _selectedTarget.TargetTransform;
                _displayedTargetHp = _selectedTarget.Hp01;
            }
            else
            {
                _displayedTargetHp = Mathf.Lerp(_displayedTargetHp, _selectedTarget.Hp01, Mathf.Clamp01(dt * 14f));
            }

            _targetHpFill.fillAmount = _displayedTargetHp;
            _targetHpFill.color = _selectedTarget.Hp01 <= 0.25f
                ? new Color(1.00f, 0.22f, 0.18f, 1f)
                : (_selectedTarget.IsBossOrElite ? new Color(0.98f, 0.38f, 0.16f, 1f) : new Color(0.92f, 0.20f, 0.28f, 1f));

            if (_targetHpOutline != null)
            {
                _targetHpOutline.effectColor = _selectedTarget.IsBossOrElite
                    ? new Color(1.00f, 0.84f, 0.36f, 0.94f)
                    : new Color(0.45f, 0.90f, 1.00f, 0.82f);
            }

            string lvStr = _selectedTarget.Level.ToString();
            if (!string.Equals(_targetLevelText.text, lvStr, StringComparison.Ordinal))
                _targetLevelText.text = lvStr;
            _targetLevelText.color = _selectedTarget.GrayLevel
                ? new Color(0.66f, 0.68f, 0.72f, 0.92f)
                : new Color(0.96f, 0.92f, 0.82f, 1f);

            // Pulso vivo nas asas ciano e seta inferior apontando para o monstro
            float t = Time.unscaledTime;
            float wave = 0.5f + 0.5f * Mathf.Sin(t * 5.2f);
            float wingScale = 1.0f + 0.055f * wave;
            _targetWingLeftRt.localScale = new Vector3(wingScale, wingScale, 1f);
            _targetWingRightRt.localScale = new Vector3(-wingScale, wingScale, 1f);
            if (_targetWingLeftHalo != null)
                _targetWingLeftHalo.color = new Color(0.24f, 0.88f, 1.00f, 0.26f + 0.22f * wave);
            if (_targetWingRightHalo != null)
                _targetWingRightHalo.color = new Color(0.24f, 0.88f, 1.00f, 0.26f + 0.22f * wave);
            if (_targetDownArrowRt != null)
                _targetDownArrowRt.anchoredPosition = new Vector2(0f, -31f - 1.8f * wave);

            // Retícula circular holográfica no centro do corpo do monstro + distância
            if (_targetReticleRoot != null)
            {
                Vector3 centerWorld = basePos + Vector3.up * Mathf.Clamp(_selectedTarget.HeightMeters * 0.52f, 0.65f, 2.20f);
                Vector3 spMid = cam.WorldToScreenPoint(centerWorld);
                bool showRet = EnemyCombatBarRules.IsScreenAnchorVisible(spMid.x, spMid.y, spMid.z, Screen.width, Screen.height, marginPx: 48f, minDepth: 0.1f, maxDepth: 75f)
                    && _targetReticleImg != null && _targetReticleImg.texture != null;
                _targetReticleRoot.gameObject.SetActive(showRet);
                if (showRet)
                {
                    PlaceAtScreenPoint(_targetReticleRoot, spMid);
                    _targetReticleImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(t * 26f) % 360f);
                    float rScale = 0.97f + 0.045f * wave;
                    _targetReticleImg.rectTransform.localScale = new Vector3(rScale, rScale, 1f);
                    if (_targetDistanceText != null)
                    {
                        bool showDist = _selectedTarget.DistanceMeters >= 0.5f && _selectedTarget.DistanceMeters <= 120f;
                        _targetDistanceText.gameObject.SetActive(showDist);
                        if (showDist)
                        {
                            string dStr = Mathf.RoundToInt(_selectedTarget.DistanceMeters) + "m";
                            if (!string.Equals(_targetDistanceText.text, dStr, StringComparison.Ordinal))
                                _targetDistanceText.text = dStr;
                        }
                    }
                }
            }
        }

        private void BuildUi()
        {
            BuildHeroOverheadUi();
            BuildSelectedTargetUi();
        }

        private void PlaceAtScreenPoint(RectTransform rt, Vector3 screenPoint)
        {
            if (rt == null || _overlayRoot == null) return;
            Camera uiCam = (_canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : _canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRoot, screenPoint, uiCam, out Vector2 localPt))
                rt.anchoredPosition = localPt;
            else
                rt.position = new Vector3(screenPoint.x, screenPoint.y, 0f);
        }

        private static GameObject CreateSolidRect(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static Image SetupHorizontalFill(Image img)
        {
            img.sprite = HudUiKit.WhiteSprite;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
            img.fillAmount = 1f;
            img.raycastTarget = false;
            return img;
        }

        private Text CreateOutlinedLabel(Transform parent, string name, string text, int size, Color color,
            TextAnchor align, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0.01f, 0.02f, 0.05f, 0.94f);
            ol.effectDistance = new Vector2(1.1f, -1.1f);
            return t;
        }
    }
}
