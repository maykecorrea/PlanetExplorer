using System;
using PlanetDiscover.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Barra Lateral Cósmica AAA de Experiência (EXP) posicionada no canto inferior esquerdo da tela
    /// (simétrica ao player de música/dock da direita, liberando o dock central de HP/MP/Skills).
    /// - Moldura 9-slice dedicada (<c>hud_cosmic_exp_bar_frame</c>) em ouro escovado + obsidiana + gemas ciano.
    /// - Shader vivo dedicado (<c>UI/CosmicExpBar</c>) com fluxo astral violeta → ciano → ponta estrela-dourada,
    ///   partículas estelares, divisórias sutis de 10%, prévia de ganho luminoso, pop "+X EXP" e explosão de Level Up.
    /// - Largura responsiva garantindo folga limpa antes do plinto central de skills em qualquer proporção de tela.
    /// </summary>
    public sealed class CosmicExpBarView : MonoBehaviour
    {
        public const string FrameResource = "Textures/UI/hud_header/hud_cosmic_exp_bar_frame";
        public const string MaterialResource = "UI/CosmicExpBar";
        public const string ShaderName = "UI/CosmicExpBar";

        // Dimensões nativas de hud_cosmic_exp_bar_frame.png (1024×132, padY=20, cavity inset=14)
        private const float NativeWidth = 1024f;
        private const float NativeHeight = 132f;
        private const float BorderLeft = 114f;
        private const float BorderRight = 114f;
        private const float BorderTop = 36f;
        private const float BorderBottom = 36f;
        private const float CavityInsetL = 34f;
        private const float CavityInsetR = 34f;
        private const float CavityInsetT = 34f;
        private const float CavityInsetB = 34f;

        public const float LeftMargin = 18f;
        public const float BottomMargin = 16f;
        public const float TotalHeight = 72f;
        public const float FrameBarHeight = 52f;
        public const float MinWidth = 340f;
        public const float MaxWidth = 616f;

        public RectTransform Root { get; private set; }
        public RectTransform BarRect { get; private set; }
        public Text HeaderText { get; private set; }
        public Text PercentText { get; private set; }
        public Text ValueText { get; private set; }
        public Text GainPopText { get; private set; }
        public Material CosmicMaterial { get; private set; }

        public bool HasFrameArt => _frameImage != null && _frameImage.sprite != null;
        public bool HasCosmicShader => CosmicMaterial != null;
        public float DisplayedFill => _displayedFill;
        public float ConsolidatedFill => _displayedConsolidatedFill;
        public long UnconsolidatedXp => _unconsolidatedXp;
        public float BarHeight => BarRect != null ? BarRect.sizeDelta.y : 0f;
        public bool IsBottomLeftLateral => Root != null && Root.anchorMin.x <= 0.01f && Root.anchorMin.y <= 0.01f;

        private Image _frameImage;
        private RectTransform _cavityRect;
        private Image _cosmicImage;
        private Image _fallbackFill;
        private Image _fallbackGain;
        private Image _fallbackUnconsolidatedShade;
        private Canvas _parentCanvas;

        private float _targetFill;
        private float _displayedFill;
        private float _targetConsolidatedFill = 1f;
        private float _displayedConsolidatedFill = 1f;
        private long _unconsolidatedXp;
        private float _gainPreviewFill;
        private float _surge;
        private float _levelUpBurst;
        private float _animTime;
        private float _gainPopTimer;
        private int _gainAccumulated;
        private int _lastLevel = -1;
        private int _lastXp = -1;
        private float _lastCanvasWidth = -1f;

        private static Sprite _cachedFrameSprite;

        private static readonly int IdFill = Shader.PropertyToID("_Fill");
        private static readonly int IdGainFill = Shader.PropertyToID("_GainFill");
        private static readonly int IdConsolidatedFill = Shader.PropertyToID("_ConsolidatedFill");
        private static readonly int IdSurge = Shader.PropertyToID("_Surge");
        private static readonly int IdLevelUpBurst = Shader.PropertyToID("_LevelUpBurst");
        private static readonly int IdAnimTime = Shader.PropertyToID("_AnimTime");
        private static readonly int IdCheap = Shader.PropertyToID("_Cheap");
        private static readonly int IdRectAspect = Shader.PropertyToID("_RectAspect");

        public static float ComputeResponsiveWidth(float canvasWidth)
        {
            if (canvasWidth <= 1f) canvasWidth = 1920f;
            // Dock central unificado tem meia-largura de 380 px (incluindo medalhão lateral); mantém 24 px de folga limpa à esquerda.
            float avail = canvasWidth * 0.5f - (InventorySidebarLayout.SkillBarWidth * 0.5f) - 24f - LeftMargin;
            return Mathf.Clamp(Mathf.Round(avail), MinWidth, MaxWidth);
        }

        public static CosmicExpBarView Build(Transform parent, Font font)
        {
            var go = new GameObject("CosmicExpLateralBar", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(LeftMargin, BottomMargin);

            var view = go.AddComponent<CosmicExpBarView>();
            view.Root = rt;
            view._parentCanvas = parent != null ? parent.GetComponentInParent<Canvas>() : null;
            float initWidth = ComputeResponsiveWidth(view.ResolveCanvasWidth());
            rt.sizeDelta = new Vector2(initWidth, TotalHeight);
            view.BuildVisuals(font ?? PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont, initWidth);
            return view;
        }

        private void BuildVisuals(Font font, float width)
        {
            // 1. Micro-cabeçalho flutuante limpo acima da barra (sem caixa escura ao fundo!)
            var hdrRow = new GameObject("ExpHeaderRow", typeof(RectTransform));
            hdrRow.transform.SetParent(transform, false);
            var hrt = (RectTransform)hdrRow.transform;
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, 0f);
            hrt.sizeDelta = new Vector2(-28f, 18f);

            var cosmicDisplayFont = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont ?? font;
            HeaderText = CreateLabel(hdrRow.transform, "ExpHeaderTxt", "✦ NV. 1  ·  EXP", cosmicDisplayFont, 13,
                TextAnchor.MiddleLeft, new Color(0.97f, 0.86f, 0.56f, 0.98f));
            HeaderText.fontStyle = FontStyle.Bold;
            AddCrispContour(HeaderText.gameObject, 1.0f);

            // Pop flutuante "+142 EXP" / "★ SUBIU DE NÍVEL!" que surge suavemente à direita quando ganha experiência
            var popGo = new GameObject("ExpGainPop", typeof(RectTransform));
            popGo.transform.SetParent(hdrRow.transform, false);
            var prt = (RectTransform)popGo.transform;
            prt.anchorMin = new Vector2(0.45f, 0f);
            prt.anchorMax = new Vector2(0.84f, 1f);
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;
            GainPopText = CreateLabel(popGo.transform, "GainPopTxt", "", cosmicDisplayFont, 12,
                TextAnchor.MiddleRight, new Color(0.42f, 0.96f, 1.00f, 0f));
            GainPopText.fontStyle = FontStyle.Bold;
            AddCrispContour(GainPopText.gameObject, 0.95f);

            var pctGo = new GameObject("ExpPctHost", typeof(RectTransform));
            pctGo.transform.SetParent(hdrRow.transform, false);
            var pctRt = (RectTransform)pctGo.transform;
            pctRt.anchorMin = new Vector2(0.58f, 0f);
            pctRt.anchorMax = new Vector2(1f, 1f);
            pctRt.offsetMin = Vector2.zero;
            pctRt.offsetMax = Vector2.zero;
            PercentText = CreateLabel(pctGo.transform, "ExpPctTxt", "0/315 · 0%", cosmicDisplayFont, 13,
                TextAnchor.MiddleRight, new Color(0.84f, 0.92f, 0.98f, 0.96f));
            PercentText.fontStyle = FontStyle.Bold;
            AddCrispContour(PercentText.gameObject, 1.0f);

            // 2. Barra Cósmica 9-slice encorpada (52 px de altura total)
            var barGo = new GameObject("ExpBarBody", typeof(RectTransform));
            barGo.transform.SetParent(transform, false);
            BarRect = (RectTransform)barGo.transform;
            BarRect.anchorMin = new Vector2(0f, 0f);
            BarRect.anchorMax = new Vector2(1f, 0f);
            BarRect.pivot = new Vector2(0.5f, 0f);
            BarRect.anchoredPosition = new Vector2(0f, 0f);
            BarRect.sizeDelta = new Vector2(0f, FrameBarHeight);

            // Cavidade recortada exatamente na abertura hexagonal (< >) da moldura
            var cavGo = new GameObject("ExpCavityMask", typeof(RectTransform), typeof(RectMask2D));
            cavGo.transform.SetParent(barGo.transform, false);
            _cavityRect = (RectTransform)cavGo.transform;
            _cavityRect.anchorMin = Vector2.zero;
            _cavityRect.anchorMax = Vector2.one;

            // Fallbacks seguros para modo headless / sem shader
            var fbBgGo = new GameObject("FallbackTrough", typeof(RectTransform), typeof(Image));
            fbBgGo.transform.SetParent(cavGo.transform, false);
            Stretch(fbBgGo.transform, 0f, 0f);
            var fbBg = fbBgGo.GetComponent<Image>();
            fbBg.color = new Color(0.024f, 0.048f, 0.088f, 0.94f);
            fbBg.raycastTarget = false;

            var fbGainGo = new GameObject("FallbackGain", typeof(RectTransform), typeof(Image));
            fbGainGo.transform.SetParent(cavGo.transform, false);
            Stretch(fbGainGo.transform, 0f, 0f);
            _fallbackGain = fbGainGo.GetComponent<Image>();
            _fallbackGain.sprite = HudUiKit.WhiteSprite;
            _fallbackGain.type = Image.Type.Filled;
            _fallbackGain.fillMethod = Image.FillMethod.Horizontal;
            _fallbackGain.fillAmount = 0f;
            _fallbackGain.color = new Color(0.55f, 0.95f, 1.00f, 0.72f);
            _fallbackGain.raycastTarget = false;

            var fbFillGo = new GameObject("FallbackFill", typeof(RectTransform), typeof(Image));
            fbFillGo.transform.SetParent(cavGo.transform, false);
            Stretch(fbFillGo.transform, 0f, 0f);
            _fallbackFill = fbFillGo.GetComponent<Image>();
            _fallbackFill.sprite = HudUiKit.WhiteSprite;
            _fallbackFill.type = Image.Type.Filled;
            _fallbackFill.fillMethod = Image.FillMethod.Horizontal;
            _fallbackFill.fillAmount = 0f;
            _fallbackFill.color = new Color(0.10f, 0.70f, 0.98f, 0.98f);
            _fallbackFill.raycastTarget = false;

            var fbUnconsGo = new GameObject("FallbackUnconsolidatedShade", typeof(RectTransform), typeof(Image));
            fbUnconsGo.transform.SetParent(cavGo.transform, false);
            Stretch(fbUnconsGo.transform, 0f, 0f);
            _fallbackUnconsolidatedShade = fbUnconsGo.GetComponent<Image>();
            _fallbackUnconsolidatedShade.sprite = HudUiKit.WhiteSprite;
            _fallbackUnconsolidatedShade.type = Image.Type.Simple;
            _fallbackUnconsolidatedShade.color = new Color(0.03f, 0.06f, 0.14f, 0.48f);
            _fallbackUnconsolidatedShade.raycastTarget = false;
            _fallbackUnconsolidatedShade.enabled = false;

            // Camada principal com shader AAA UI/CosmicExpBar
            var cosmicGo = new GameObject("CosmicExpShaderFill", typeof(RectTransform), typeof(Image));
            cosmicGo.transform.SetParent(cavGo.transform, false);
            Stretch(cosmicGo.transform, 0f, 0f);
            _cosmicImage = cosmicGo.GetComponent<Image>();
            _cosmicImage.sprite = HudUiKit.WhiteSprite;
            _cosmicImage.type = Image.Type.Simple;
            _cosmicImage.color = Color.white;
            _cosmicImage.raycastTarget = false;

            CosmicMaterial = CreateCosmicMaterial();
            if (CosmicMaterial != null)
            {
                _cosmicImage.material = CosmicMaterial;
                fbBg.enabled = false;
                _fallbackGain.enabled = false;
                _fallbackFill.enabled = false;
                _fallbackUnconsolidatedShade.enabled = false;
            }
            else
            {
                _cosmicImage.gameObject.SetActive(false);
            }

            // Moldura metálica 9-slice dourado/obsidiana/ciano sobre a cavidade
            var frameGo = new GameObject("ExpFrameArt", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(barGo.transform, false);
            Stretch(frameGo.transform, 0f, 0f);
            _frameImage = frameGo.GetComponent<Image>();
            _frameImage.raycastTarget = false;
            var sp = LoadFrameSprite();
            if (sp != null)
            {
                _frameImage.sprite = sp;
                _frameImage.type = Image.Type.Sliced;
                _frameImage.pixelsPerUnitMultiplier = NativeHeight / FrameBarHeight;
                _frameImage.color = Color.white;
            }
            else
            {
                _frameImage.color = new Color(0.76f, 0.62f, 0.34f, 0.88f);
            }

            // Fecho ornamental central com diamantes ciano sem distorção (sobreposto ao centro da moldura 9-slice)
            var claspTex = Resources.Load<Texture2D>(HudUiKit.TexExpCenterClasp);
            if (claspTex != null)
            {
                var claspGo = new GameObject("ExpCenterClaspArt", typeof(RectTransform), typeof(RawImage));
                claspGo.transform.SetParent(barGo.transform, false);
                var clRt = (RectTransform)claspGo.transform;
                clRt.anchorMin = clRt.anchorMax = new Vector2(0.5f, 0.5f);
                clRt.pivot = new Vector2(0.5f, 0.5f);
                clRt.anchoredPosition = Vector2.zero;
                clRt.sizeDelta = new Vector2(FrameBarHeight * (256f / 132f), FrameBarHeight);
                var clRaw = claspGo.GetComponent<RawImage>();
                clRaw.texture = claspTex;
                clRaw.color = Color.white;
                clRaw.raycastTarget = false;
            }

            // ValueText mantido sincronizado (texto agora exibido limpo no cabeçalho direito, deixando o cristal puro!)
            var valGo = new GameObject("ExpValHost", typeof(RectTransform));
            valGo.transform.SetParent(barGo.transform, false);
            var vrt = (RectTransform)valGo.transform;
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(24f, 2f);
            vrt.offsetMax = new Vector2(-24f, -2f);
            ValueText = CreateLabel(valGo.transform, "ExpTxt", "0 / 315", font, 12,
                TextAnchor.MiddleCenter, new Color(1.00f, 0.99f, 1.00f, 0f));
            ValueText.enabled = false;

            ApplyCavityInsets(width);
            PushShaderValues(HudUiKit.CheapMotion);
        }

        public void SetExperience(
            int level,
            int currentXp,
            int requiredXp,
            bool snap,
            float consolidatedFill01 = -1f,
            long unconsolidatedXp = 0L)
        {
            int safeLevel = Math.Max(1, level);
            int safeReq = Math.Max(1, requiredXp);
            int safeXp = Math.Max(0, currentXp);
            float pct = Mathf.Clamp01((float)safeXp / safeReq);
            float consPct = consolidatedFill01 < 0f ? pct : Mathf.Clamp(consolidatedFill01, 0f, pct);
            _unconsolidatedXp = Math.Max(0L, unconsolidatedXp);

            if (snap || _lastLevel < 0)
            {
                _targetFill = pct;
                _displayedFill = pct;
                _targetConsolidatedFill = consPct;
                _displayedConsolidatedFill = consPct;
                _gainPreviewFill = pct;
                _surge = 0f;
                _levelUpBurst = 0f;
                _gainPopTimer = 0f;
                _gainAccumulated = 0;
            }
            else if (safeLevel > _lastLevel)
            {
                // Level Up! Explosão dourada cósmica pela barra inteira
                _levelUpBurst = 1.0f;
                _surge = 1.25f;
                _displayedFill = 0f;
                _targetFill = pct;
                _targetConsolidatedFill = consPct;
                _displayedConsolidatedFill = consPct;
                _gainPreviewFill = pct;
                _gainAccumulated = 0;
                _gainPopTimer = 2.4f;
                if (GainPopText != null)
                    GainPopText.text = LocalizationCatalog.IsEnglishActive ? "★ LEVEL UP!" : "★ SUBIU DE NÍVEL!";
            }
            else if (safeXp > _lastXp)
            {
                int gained = safeXp - _lastXp;
                _gainAccumulated = _gainPopTimer > 0.05f ? (_gainAccumulated + gained) : gained;
                _gainPopTimer = 2.1f;
                _surge = Mathf.Min(1.35f, _surge + Mathf.Clamp(0.45f + (float)gained / safeReq * 2.2f, 0.45f, 1.1f));
                _targetFill = pct;
                _targetConsolidatedFill = consPct;
                _gainPreviewFill = pct;
                if (GainPopText != null)
                    GainPopText.text = $"+{_gainAccumulated:N0} EXP";
            }
            else
            {
                _targetFill = pct;
                _targetConsolidatedFill = consPct;
                if (pct < _displayedFill)
                {
                    _displayedFill = pct;
                    _displayedConsolidatedFill = consPct;
                    _gainPreviewFill = pct;
                }
            }

            _lastLevel = safeLevel;
            _lastXp = safeXp;

            if (HeaderText != null)
            {
                string lvPrefix = LocalizationCatalog.IsEnglishActive ? "LV." : "NV.";
                string riskSuffix = _unconsolidatedXp > 0L
                    ? (LocalizationCatalog.IsEnglishActive ? $"  ·  +{_unconsolidatedXp:N0} UNSAVED" : $"  ·  +{_unconsolidatedXp:N0} PENDENTE")
                    : "";
                string hdr = $"✦ {lvPrefix} {safeLevel}  ·  EXP{riskSuffix}";
                if (!string.Equals(HeaderText.text, hdr, StringComparison.Ordinal))
                    HeaderText.text = hdr;
            }
            if (PercentText != null)
            {
                string pctTxt = $"{safeXp:N0}/{safeReq:N0} · {Mathf.RoundToInt(pct * 100f)}%";
                if (!string.Equals(PercentText.text, pctTxt, StringComparison.Ordinal))
                    PercentText.text = pctTxt;
            }
            if (ValueText != null)
            {
                string valTxt = $"{safeXp:N0} / {safeReq:N0}  ·  {Mathf.RoundToInt(pct * 100f)}%";
                if (!string.Equals(ValueText.text, valTxt, StringComparison.Ordinal))
                    ValueText.text = valTxt;
            }

            if (snap)
                PushShaderValues(HudUiKit.CheapMotion);
        }

        public void Step(float dt, bool cheap)
        {
            if (dt <= 0f) return;
            _animTime += dt;

            // Atualiza largura responsiva se o viewport/canvas mudou de proporção
            float cw = ResolveCanvasWidth();
            if (Mathf.Abs(cw - _lastCanvasWidth) > 2f)
                RefreshLayout(cw);

            // Deslizamento suave e orgânico da barra principal até o novo EXP ganho
            if (cheap)
            {
                _displayedFill = _targetFill;
                _displayedConsolidatedFill = Mathf.Min(_targetConsolidatedFill, _displayedFill);
                _gainPreviewFill = _targetFill;
            }
            else
            {
                float k = 1f - Mathf.Exp(-6.8f * dt);
                _displayedFill = Mathf.Lerp(_displayedFill, _targetFill, k);
                if (Mathf.Abs(_targetFill - _displayedFill) < 0.0005f)
                    _displayedFill = _targetFill;
                float clampedConsTarget = Mathf.Min(_targetConsolidatedFill, _displayedFill);
                _displayedConsolidatedFill = Mathf.Lerp(_displayedConsolidatedFill, clampedConsTarget, k);
                if (Mathf.Abs(clampedConsTarget - _displayedConsolidatedFill) < 0.0005f)
                    _displayedConsolidatedFill = clampedConsTarget;
                _gainPreviewFill = Mathf.Max(_displayedFill, _targetFill);
            }

            if (_surge > 0f)
                _surge = Mathf.Max(0f, _surge - dt * 1.45f);
            if (_levelUpBurst > 0f)
                _levelUpBurst = Mathf.Max(0f, _levelUpBurst - dt * 0.95f);

            if (GainPopText != null)
            {
                if (_gainPopTimer > 0f)
                {
                    _gainPopTimer = Mathf.Max(0f, _gainPopTimer - dt);
                    float a = _gainPopTimer < 0.45f ? (_gainPopTimer / 0.45f) : 1f;
                    Color baseCol = _levelUpBurst > 0.05f
                        ? new Color(1.00f, 0.88f, 0.36f, a)
                        : new Color(0.45f, 0.96f, 1.00f, a);
                    GainPopText.color = baseCol;
                }
                else if (GainPopText.color.a > 0f)
                {
                    GainPopText.color = new Color(0.45f, 0.96f, 1.00f, 0f);
                    _gainAccumulated = 0;
                }
            }

            PushShaderValues(cheap);
        }

        public void RefreshLayout(float canvasWidth)
        {
            _lastCanvasWidth = canvasWidth;
            float w = ComputeResponsiveWidth(canvasWidth);
            if (Root != null)
                Root.sizeDelta = new Vector2(w, TotalHeight);
            ApplyCavityInsets(w);
        }

        private float ResolveCanvasWidth()
        {
            if (_parentCanvas != null)
            {
                var crt = _parentCanvas.transform as RectTransform;
                if (crt != null && crt.rect.width > 100f)
                    return crt.rect.width;
            }
            return 1920f;
        }

        private void ApplyCavityInsets(float totalWidth)
        {
            if (_cavityRect == null) return;
            float scale = FrameBarHeight / NativeHeight;
            float inL = CavityInsetL * scale;
            float inR = CavityInsetR * scale;
            float inT = CavityInsetT * scale;
            float inB = CavityInsetB * scale;
            _cavityRect.offsetMin = new Vector2(inL, inB);
            _cavityRect.offsetMax = new Vector2(-inR, -inT);

            if (_frameImage != null && _frameImage.type == Image.Type.Sliced)
                _frameImage.pixelsPerUnitMultiplier = NativeHeight / FrameBarHeight;

            if (CosmicMaterial != null)
            {
                float innerW = Mathf.Max(32f, totalWidth - inL - inR);
                float innerH = Mathf.Max(8f, FrameBarHeight - inT - inB);
                CosmicMaterial.SetFloat(IdRectAspect, innerW / innerH);
            }
        }

        private void PushShaderValues(bool cheap)
        {
            float safeCons = Mathf.Min(_displayedConsolidatedFill, _displayedFill);
            if (_fallbackFill != null) _fallbackFill.fillAmount = _displayedFill;
            if (_fallbackGain != null) _fallbackGain.fillAmount = _gainPreviewFill;
            if (_fallbackUnconsolidatedShade != null && CosmicMaterial == null)
            {
                bool showDark = _unconsolidatedXp > 0L && _displayedFill > safeCons + 0.002f;
                _fallbackUnconsolidatedShade.enabled = showDark;
                if (showDark)
                {
                    var rt = (RectTransform)_fallbackUnconsolidatedShade.transform;
                    rt.anchorMin = new Vector2(safeCons, 0f);
                    rt.anchorMax = new Vector2(_displayedFill, 1f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }

            if (CosmicMaterial != null)
            {
                CosmicMaterial.SetFloat(IdFill, _displayedFill);
                CosmicMaterial.SetFloat(IdGainFill, _gainPreviewFill);
                CosmicMaterial.SetFloat(IdConsolidatedFill, _unconsolidatedXp > 0L ? safeCons : _displayedFill);
                CosmicMaterial.SetFloat(IdSurge, _surge);
                CosmicMaterial.SetFloat(IdLevelUpBurst, _levelUpBurst);
                CosmicMaterial.SetFloat(IdAnimTime, _animTime);
                CosmicMaterial.SetFloat(IdCheap, cheap ? 1f : 0f);
            }
        }

        public static Sprite LoadFrameSprite()
        {
            if (_cachedFrameSprite != null) return _cachedFrameSprite;
            var tex = Resources.Load<Texture2D>(FrameResource);
            if (tex != null)
            {
                _cachedFrameSprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(BorderLeft, BorderBottom, BorderRight, BorderTop));
                _cachedFrameSprite.name = "PD_CosmicExpBarFrame9Slice";
                return _cachedFrameSprite;
            }
            return Resources.Load<Sprite>(FrameResource);
        }

        public static Material CreateCosmicMaterial()
        {
            var src = Resources.Load<Material>(MaterialResource);
            if (src != null) return new Material(src) { name = "PD_CosmicExpBar_Inst" };

            var sh = Resources.Load<Shader>("Shaders/UI/UI_CosmicExpBar")
                     ?? Shader.Find(ShaderName);
            if (sh == null) return null;
            return new Material(sh) { name = "PD_CosmicExpBar_Inst" };
        }

        private void OnDestroy()
        {
            if (CosmicMaterial == null) return;
            if (Application.isPlaying) Destroy(CosmicMaterial);
            else DestroyImmediate(CosmicMaterial);
            CosmicMaterial = null;
        }

        private static void Stretch(Transform tr, float padX, float padY)
        {
            var rt = (RectTransform)tr;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void AddCrispContour(GameObject go, float dist)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0.02f, 0.02f, 0.06f, 0.90f);
            ol.effectDistance = new Vector2(dist, -dist);
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(0f, -dist);
        }

        private static Text CreateLabel(Transform parent, string name, string text, Font font, int size, TextAnchor align, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch(go.transform, 0f, 0f);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            return t;
        }
    }
}
