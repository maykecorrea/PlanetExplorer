using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Paleta cromática do efeito Metal Líquido Quântico.</summary>
    public enum QuantumLiquidMetalTheme
    {
        Blue = 0,
        Aqua = 1
    }

    /// <summary>
    /// Efeito AAA "Metal Líquido Quântico" (Azul Safira ou Verde-Água) reutilizável para qualquer <see cref="Button"/> do UI Toolkit.
    /// O UI Toolkit (USS) não tem gradientes nem @keyframes, então o efeito é composto por camadas com texturas
    /// procedurais geradas uma única vez (cache estático, zero arquivos externos) e animadas via <see cref="Tick"/>:
    /// 1. Aura externa 9-slice pulsante (halo de energia).
    /// 2. Base de metal cromado (gradiente vertical com linha de horizonte refletida) que "respira".
    /// 3. Duas camadas de metal líquido (cáusticas finas + ondas largas) fluindo em sentidos opostos, em loop perfeito.
    /// 4. Reflexo especular diagonal varrendo o botão.
    /// 5. Partículas quânticas que "tunelam" (somem e reaparecem em outra posição).
    /// 6. Vidro superior + filete de luz inferior + borda cromada animada (ouro no hover).
    /// </summary>
    public sealed class QuantumLiquidMetalButtonFx
    {
        public const string ActiveClass = "pd-qlm--active";
        public const string LabelName = "QlmLabel";
        public const int MoteCount = 12;

        private struct Mote
        {
            public VisualElement El;
            public float Rate;
            public float Phase;
            public float Size;
        }

        private static Texture2D _metalTex;
        private static Texture2D _causticTex;
        private static Texture2D _flowTex;
        private static Texture2D _sheenTex;
        private static Texture2D _glowTex;
        private static Texture2D _textScrimTex;

        private static Texture2D _aquaMetalTex;
        private static Texture2D _aquaCausticTex;
        private static Texture2D _aquaFlowTex;
        private static Texture2D _aquaGlowTex;
        private static Texture2D _aquaTextScrimTex;

        private static readonly Color BorderCyan = new Color(0.37f, 0.85f, 1.00f, 1f);
        private static readonly Color BorderWhite = new Color(0.90f, 0.98f, 1.00f, 1f);
        private static readonly Color BorderAqua = new Color(0.20f, 0.76f, 0.66f, 1f);
        private static readonly Color BorderAquaWhite = new Color(0.46f, 0.90f, 0.82f, 1f);
        private static readonly Color BorderGold = new Color(1.00f, 0.90f, 0.60f, 1f);

        private readonly List<Mote> _motes = new List<Mote>(MoteCount);
        private QuantumLiquidMetalTheme _theme;
        private VisualElement _glow;
        private VisualElement _clip;
        private VisualElement _base;
        private VisualElement _liquidFlow;
        private VisualElement _liquidCaustic;
        private VisualElement _sheen;
        private VisualElement _glass;
        private VisualElement _rim;
        private VisualElement _textScrim;

        private float _lastT = -1f;
        private float _phaseCaustic;
        private float _phaseFlow;
        private float _hover;
        private bool _hoverTarget;

        public Button Host { get; private set; }
        public Label Label { get; private set; }
        public bool IsActive { get; private set; }
        public QuantumLiquidMetalTheme Theme => _theme;

        public string Text
        {
            get => Label != null ? Label.text : string.Empty;
            set { if (Label != null) Label.text = value ?? string.Empty; }
        }

        /// <summary>Anexa as camadas do efeito ao botão (tema padrão Azul). O texto passa a ser renderizado por <see cref="Label"/> (acima das camadas).</summary>
        public static QuantumLiquidMetalButtonFx Attach(Button button)
        {
            return Attach(button, QuantumLiquidMetalTheme.Blue);
        }

        /// <summary>Anexa as camadas do efeito ao botão no tema escolhido (Azul Safira ou Verde-Água).</summary>
        public static QuantumLiquidMetalButtonFx Attach(Button button, QuantumLiquidMetalTheme theme)
        {
            if (button == null) return null;
            EnsureTextures(theme);

            bool aqua = theme == QuantumLiquidMetalTheme.Aqua;
            Texture2D metalTex = aqua ? _aquaMetalTex : _metalTex;
            Texture2D causticTex = aqua ? _aquaCausticTex : _causticTex;
            Texture2D flowTex = aqua ? _aquaFlowTex : _flowTex;
            Texture2D glowTex = aqua ? _aquaGlowTex : _glowTex;
            Texture2D scrimTex = aqua ? _aquaTextScrimTex : _textScrimTex;

            var fx = new QuantumLiquidMetalButtonFx { Host = button, _theme = theme };
            string initialText = button.text;
            button.text = string.Empty;
            button.style.justifyContent = Justify.Center;
            button.style.alignItems = Align.Center;
            button.style.overflow = Overflow.Visible;

            // 1) Aura externa (atrás de tudo; só aparece fora da área coberta pelo metal)
            fx._glow = Layer("QlmGlow");
            fx._glow.AddToClassList(SolidTextBackdrop.SkipClass);
            fx._glow.style.left = fx._glow.style.top = fx._glow.style.right = fx._glow.style.bottom = -18f;
            fx._glow.style.backgroundImage = new StyleBackground(glowTex);
            fx._glow.style.unitySliceLeft = fx._glow.style.unitySliceRight = 22;
            fx._glow.style.unitySliceTop = fx._glow.style.unitySliceBottom = 22;
            button.Add(fx._glow);

            // Container recortado com cantos arredondados para todas as camadas internas
            fx._clip = Layer("QlmClip");
            fx._clip.AddToClassList(SolidTextBackdrop.SkipClass);
            fx._clip.style.left = fx._clip.style.top = fx._clip.style.right = fx._clip.style.bottom = 0f;
            fx._clip.style.overflow = Overflow.Hidden;
            SetRadius(fx._clip, 8.5f);
            button.Add(fx._clip);

            // 2) Base metálica cromada
            fx._base = Layer("QlmMetalBase");
            Fill(fx._base);
            fx._base.style.backgroundImage = new StyleBackground(metalTex);
            fx._base.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            fx._clip.Add(fx._base);

            // 3) Metal líquido: ondas largas (profundidade) + cáusticas finas (reflexos vivos)
            fx._liquidFlow = LiquidLayer("QlmLiquidFlow", flowTex);
            fx._clip.Add(fx._liquidFlow);
            fx._liquidCaustic = LiquidLayer("QlmLiquidCaustic", causticTex);
            fx._clip.Add(fx._liquidCaustic);

            // 5) Partículas quânticas
            Color moteColor = aqua
                ? new Color(0.50f, 1.00f, 0.90f, 1f)
                : new Color(0.55f, 0.92f, 1f, 1f);
            for (int i = 0; i < MoteCount; i++)
            {
                float size = 2.2f + Hash01(i * 13 + 7) * 2.8f;
                var dot = Layer("QlmMote" + i);
                dot.style.width = size;
                dot.style.height = size;
                SetRadius(dot, size * 0.5f);
                dot.style.backgroundColor = i % 4 == 0
                    ? new Color(1f, 1f, 1f, 1f)
                    : moteColor;
                dot.style.opacity = 0f;
                fx._clip.Add(dot);
                fx._motes.Add(new Mote
                {
                    El = dot,
                    Rate = 0.35f + Hash01(i * 31 + 3) * 0.55f,
                    Phase = Hash01(i * 47 + 11),
                    Size = size
                });
            }

            // 4) Reflexo especular diagonal
            fx._sheen = Layer("QlmSheen");
            fx._sheen.style.width = Length.Percent(26);
            fx._sheen.style.top = Length.Percent(-60);
            fx._sheen.style.height = Length.Percent(220);
            fx._sheen.style.left = Length.Percent(-40);
            fx._sheen.style.rotate = new Rotate(Angle.Degrees(20f));
            fx._sheen.style.backgroundImage = new StyleBackground(_sheenTex);
            fx._sheen.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            fx._sheen.style.opacity = 0f;
            fx._clip.Add(fx._sheen);

            // 6) Vidro superior + filete inferior
            fx._glass = Layer("QlmGlass");
            fx._glass.style.left = 2f;
            fx._glass.style.right = 2f;
            fx._glass.style.top = 1f;
            fx._glass.style.height = Length.Percent(42);
            fx._glass.style.backgroundColor = aqua
                ? new Color(0.88f, 1f, 0.97f, 0.10f)
                : new Color(1f, 1f, 1f, 0.09f);
            fx._glass.style.borderTopLeftRadius = fx._glass.style.borderTopRightRadius = 7.5f;
            fx._glass.style.borderBottomLeftRadius = fx._glass.style.borderBottomRightRadius = 18f;
            fx._clip.Add(fx._glass);

            fx._rim = Layer("QlmRim");
            fx._rim.style.left = Length.Percent(8);
            fx._rim.style.right = Length.Percent(8);
            fx._rim.style.bottom = 1f;
            fx._rim.style.height = 1.5f;
            fx._rim.style.backgroundColor = aqua
                ? new Color(0.56f, 1.00f, 0.90f, 0.90f)
                : new Color(0.62f, 0.94f, 1f, 0.85f);
            fx._clip.Add(fx._rim);

            // 7) Lente central de contraste obsidiana-safira (suaviza cáusticas brancas sob o texto mantendo as bordas luminosas)
            fx._textScrim = Layer("QlmTextScrim");
            Fill(fx._textScrim);
            fx._textScrim.style.backgroundImage = new StyleBackground(scrimTex);
            fx._textScrim.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            fx._clip.Add(fx._textScrim);

            // Texto sempre por cima das camadas (herda fonte/tamanho/espaçamento do botão)
            fx.Label = new Label(initialText) { name = LabelName, pickingMode = PickingMode.Ignore };
            fx.Label.style.marginLeft = fx.Label.style.marginRight = 0f;
            fx.Label.style.marginTop = fx.Label.style.marginBottom = 0f;
            fx.Label.style.paddingLeft = fx.Label.style.paddingRight = 0f;
            fx.Label.style.paddingTop = fx.Label.style.paddingBottom = 0f;
            fx.Label.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.Add(fx.Label);

            button.RegisterCallback<PointerEnterEvent>(_ => fx._hoverTarget = true);
            button.RegisterCallback<PointerLeaveEvent>(_ => fx._hoverTarget = false);

            fx.SetActive(false);
            return fx;
        }

        /// <summary>Liga/desliga o efeito (desligado = botão volta ao estilo USS original, com o mesmo texto).</summary>
        public void SetActive(bool active)
        {
            IsActive = active;
            if (Host == null) return;
            Host.EnableInClassList(ActiveClass, active);
            var display = active ? DisplayStyle.Flex : DisplayStyle.None;
            _glow.style.display = display;
            _clip.style.display = display;

            if (active)
            {
                bool aqua = _theme == QuantumLiquidMetalTheme.Aqua;
                Label.style.color = aqua
                    ? new Color(0.96f, 1.00f, 0.99f, 1f)
                    : new Color(0.98f, 0.995f, 1.00f, 1f);
                Label.style.unityFontStyleAndWeight = FontStyle.Bold;
                Label.style.unityTextOutlineWidth = 1.25f;
                Label.style.unityTextOutlineColor = aqua
                    ? new Color(0.01f, 0.09f, 0.10f, 0.98f)
                    : new Color(0.01f, 0.04f, 0.12f, 0.98f);
                Label.style.textShadow = new TextShadow
                {
                    offset = new Vector2(0f, 2f),
                    blurRadius = 4f,
                    color = new Color(0.005f, 0.02f, 0.08f, 0.98f)
                };
                _lastT = -1f;
                Tick(0f);
            }
            else
            {
                Label.style.color = StyleKeyword.Null;
                Label.style.unityFontStyleAndWeight = StyleKeyword.Null;
                Label.style.unityTextOutlineWidth = StyleKeyword.Null;
                Label.style.unityTextOutlineColor = StyleKeyword.Null;
                Label.style.textShadow = StyleKeyword.Null;
                SetBorderColor(Host, null);
                Host.style.borderTopWidth = Host.style.borderBottomWidth = StyleKeyword.Null;
                Host.style.borderLeftWidth = Host.style.borderRightWidth = StyleKeyword.Null;
            }
        }

        /// <summary>Avança a animação. <paramref name="t"/> = tempo acumulado em segundos (ex.: relógio de VFX do modal).</summary>
        public void Tick(float t)
        {
            if (!IsActive || Host == null) return;

            bool aqua = _theme == QuantumLiquidMetalTheme.Aqua;
            float dt = _lastT < 0f ? 0f : Mathf.Clamp(t - _lastT, 0f, 0.1f);
            _lastT = t;
            _hover = Mathf.MoveTowards(_hover, _hoverTarget ? 1f : 0f, dt * 6f);
            float speed = 1f + _hover * 1.4f;

            // Metal líquido fluindo em sentidos opostos (loop perfeito: textura periódica em X, camada com 200% de largura)
            _phaseCaustic += dt * 0.090f * speed;
            _phaseFlow += dt * 0.050f * speed;
            float wobble = Mathf.Sin(t * 1.35f) * 1.6f;
            _liquidCaustic.style.translate = new Translate(Length.Percent(-50f * Mathf.Repeat(_phaseCaustic, 1f)), wobble);
            _liquidFlow.style.translate = new Translate(Length.Percent(-50f + 50f * Mathf.Repeat(_phaseFlow, 1f)), -wobble * 0.7f);
            float layerScale = aqua ? 0.45f : 1f;
            _liquidCaustic.style.opacity = Mathf.Clamp01((0.54f + 0.16f * Mathf.Sin(t * 2.1f) + _hover * 0.14f) * layerScale);
            _liquidFlow.style.opacity = Mathf.Clamp01((0.55f + 0.20f * Mathf.Sin(t * 0.95f + 1.3f) + _hover * 0.14f) * layerScale);

            // Base cromada "respirando"
            float breath = 0.5f + 0.5f * Mathf.Sin(t * 1.6f);
            Color breathLow = aqua
                ? new Color(0.76f, 0.96f, 0.92f, 1f)
                : new Color(0.76f, 0.85f, 1f, 1f);
            _base.style.unityBackgroundImageTintColor = Color.Lerp(
                breathLow,
                Color.white,
                Mathf.Clamp01(breath * 0.72f + _hover * 0.36f));

            // Reflexo especular diagonal
            float sweep = Mathf.Repeat(t * (0.36f + _hover * 0.22f), 1f);
            _sheen.style.left = Length.Percent(Mathf.Lerp(-40f, 125f, sweep));
            _sheen.style.opacity = sweep < 0.7f ? Mathf.Sin(sweep / 0.7f * Mathf.PI) * (0.58f + _hover * 0.16f) * layerScale : 0f;

            // Aura externa pulsante
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.4f);
            _glow.style.opacity = aqua
                ? Mathf.Clamp01(0.16f + 0.10f * pulse + _hover * 0.20f)
                : Mathf.Clamp01(0.42f + 0.28f * pulse + _hover * 0.30f);
            float gs = 1f + 0.018f * pulse + _hover * 0.02f;
            _glow.style.scale = new Scale(new Vector3(gs, gs, 1f));

            // Borda cromada viva (azul: ciano ↔ branco; verde-água: titânio anodizado suave; dourada no hover)
            Color border = aqua
                ? Color.Lerp(BorderAqua, BorderAquaWhite, pulse * 0.45f)
                : Color.Lerp(BorderCyan, BorderWhite, pulse);
            border = Color.Lerp(border, BorderGold, _hover);
            SetBorderColor(Host, border);
            _rim.style.opacity = aqua ? (0.32f + 0.22f * pulse) : (0.55f + 0.45f * pulse);

            // Partículas quânticas: cada ciclo surge num ponto novo (tunelamento), cintila e some
            for (int i = 0; i < _motes.Count; i++)
            {
                var m = _motes[i];
                float cyc = t * m.Rate * speed + m.Phase;
                int k = Mathf.FloorToInt(cyc);
                float u = cyc - k;
                float x = Hash01(k * 92821 + i * 31) * 96f + 2f;
                float y = Hash01(k * 68917 + i * 17) * 70f + 15f;
                float drift = u * (Hash01(k * 113 + i) * 10f - 5f);
                m.El.style.left = Length.Percent(x + drift);
                m.El.style.top = Length.Percent(y - u * 12f);
                float life = Mathf.Sin(u * Mathf.PI);
                m.El.style.opacity = life * life * (0.85f + _hover * 0.15f);
                float sc = 0.6f + 0.7f * life;
                m.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
            }
        }

        // ------------------------------------------------------------------ helpers de layout

        private static VisualElement Layer(string name)
        {
            var el = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            return el;
        }

        private static void Fill(VisualElement el)
        {
            el.style.left = el.style.top = el.style.right = el.style.bottom = 0f;
        }

        private static VisualElement LiquidLayer(string name, Texture2D tex)
        {
            var el = Layer(name);
            el.style.left = 0f;
            el.style.top = Length.Percent(-6);
            el.style.width = Length.Percent(200);
            el.style.height = Length.Percent(112);
            el.style.backgroundImage = new StyleBackground(tex);
            el.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.NoRepeat);
            el.style.backgroundSize = new BackgroundSize(Length.Percent(50), Length.Percent(100));
            return el;
        }

        private static void SetRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = el.style.borderBottomRightRadius = r;
        }

        private static void SetBorderColor(VisualElement el, Color? c)
        {
            if (c.HasValue)
            {
                el.style.borderTopColor = el.style.borderBottomColor = c.Value;
                el.style.borderLeftColor = el.style.borderRightColor = c.Value;
            }
            else
            {
                el.style.borderTopColor = el.style.borderBottomColor = StyleKeyword.Null;
                el.style.borderLeftColor = el.style.borderRightColor = StyleKeyword.Null;
            }
        }

        private static float Hash01(int seed)
        {
            unchecked
            {
                uint n = (uint)seed * 747796405u + 2891336453u;
                n = ((n >> ((int)((n >> 28) + 4u))) ^ n) * 277803737u;
                n = (n >> 22) ^ n;
                return (n & 0x00FFFFFFu) / 16777215f;
            }
        }

        // ------------------------------------------------------------------ texturas procedurais (geradas 1×)

        public static void EnsureTextures()
        {
            EnsureTextures(QuantumLiquidMetalTheme.Blue);
        }

        public static void EnsureTextures(QuantumLiquidMetalTheme theme)
        {
            if (_sheenTex == null) _sheenTex = BuildSheen();
            if (theme == QuantumLiquidMetalTheme.Aqua)
            {
                if (_aquaMetalTex == null) _aquaMetalTex = BuildMetalGradient(aqua: true);
                if (_aquaCausticTex == null) _aquaCausticTex = BuildCaustics(aqua: true);
                if (_aquaFlowTex == null) _aquaFlowTex = BuildFlow(aqua: true);
                if (_aquaGlowTex == null) _aquaGlowTex = BuildGlow(aqua: true);
                if (_aquaTextScrimTex == null) _aquaTextScrimTex = BuildTextScrim(aqua: true);
            }
            else
            {
                if (_metalTex == null) _metalTex = BuildMetalGradient(aqua: false);
                if (_causticTex == null) _causticTex = BuildCaustics(aqua: false);
                if (_flowTex == null) _flowTex = BuildFlow(aqua: false);
                if (_glowTex == null) _glowTex = BuildGlow(aqua: false);
                if (_textScrimTex == null) _textScrimTex = BuildTextScrim(aqua: false);
            }
        }

        private static Texture2D NewTex(string name, int w, int h, TextureWrapMode wrapU)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapModeU = wrapU,
                wrapModeV = TextureWrapMode.Clamp
            };
            return tex;
        }

        /// <summary>Cromo azul ou verde-água: aro brilhante no topo, corpo metálico, linha de horizonte escura no meio e rebote luminoso embaixo.</summary>
        private static Texture2D BuildMetalGradient(bool aqua)
        {
            const int h = 128;
            var tex = NewTex(aqua ? "PD_QLM_Aqua_MetalGradient" : "PD_QLM_MetalGradient", 4, h, TextureWrapMode.Clamp);
            float[] stops = { 0.00f, 0.06f, 0.30f, 0.49f, 0.515f, 0.62f, 0.86f, 1.00f };
            Color[] cols = aqua
                ? new[]
                {
                    new Color(0.18f, 0.62f, 0.56f, 1f),
                    new Color(0.085f, 0.44f, 0.40f, 1f),
                    new Color(0.04f, 0.34f, 0.32f, 1f),
                    new Color(0.010f, 0.14f, 0.145f, 1f),
                    new Color(0.006f, 0.085f, 0.095f, 1f),
                    new Color(0.024f, 0.24f, 0.23f, 1f),
                    new Color(0.048f, 0.36f, 0.33f, 1f),
                    new Color(0.12f, 0.50f, 0.45f, 1f),
                }
                : new[]
                {
                    new Color(0.82f, 0.94f, 1.00f, 1f),
                    new Color(0.42f, 0.70f, 0.98f, 1f),
                    new Color(0.13f, 0.38f, 0.80f, 1f),
                    new Color(0.06f, 0.20f, 0.50f, 1f),
                    new Color(0.02f, 0.09f, 0.28f, 1f),
                    new Color(0.07f, 0.29f, 0.70f, 1f),
                    new Color(0.10f, 0.42f, 0.88f, 1f),
                    new Color(0.34f, 0.66f, 0.99f, 1f),
                };
            var px = new Color[4 * h];
            for (int y = 0; y < h; y++)
            {
                float s = 1f - y / (float)(h - 1); // 0 = topo (a linha 0 da Texture2D é a de baixo)
                Color c = cols[cols.Length - 1];
                for (int i = 0; i < stops.Length - 1; i++)
                {
                    if (s <= stops[i + 1])
                    {
                        float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stops[i], stops[i + 1], s));
                        c = Color.Lerp(cols[i], cols[i + 1], u);
                        break;
                    }
                }
                for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Cáusticas finas de metal líquido (cristas brilhantes). Periódica em X (frequências inteiras) para loop sem emenda.</summary>
        private static Texture2D BuildCaustics(bool aqua)
        {
            const int w = 256, h = 64;
            var tex = NewTex(aqua ? "PD_QLM_Aqua_Caustics" : "PD_QLM_Caustics", w, h, TextureWrapMode.Repeat);
            var px = new Color[w * h];
            var baseCol = aqua ? new Color(0.30f, 1.00f, 0.88f) : new Color(0.45f, 0.86f, 1f);
            for (int y = 0; y < h; y++)
            {
                float fy = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float fx = x / (float)w * Mathf.PI * 2f;
                    float w1 = Mathf.Sin(fx * 2f + fy * 6.0f + Mathf.Sin(fx * 3f + fy * 4.0f) * 1.2f);
                    float w2 = Mathf.Sin(fx * 3f - fy * 5.0f + Mathf.Cos(fx * 1f + fy * 7.0f) * 1.5f);
                    float v = (w1 + w2) * 0.5f;
                    float ridge = Mathf.Pow(1f - Mathf.Abs(v), 7f);
                    float ridge2 = Mathf.Pow(1f - Mathf.Abs(w1 * w2), 18f) * 0.6f;
                    float a = Mathf.Clamp01(ridge * 0.85f + ridge2 * 0.5f);
                    Color c = Color.Lerp(baseCol, Color.white, Mathf.Clamp01(ridge * 1.2f));
                    c.a = a;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Ondas largas (profundidade do líquido). Periódica em X.</summary>
        private static Texture2D BuildFlow(bool aqua)
        {
            const int w = 256, h = 64;
            var tex = NewTex(aqua ? "PD_QLM_Aqua_Flow" : "PD_QLM_Flow", w, h, TextureWrapMode.Repeat);
            var px = new Color[w * h];
            var deep = aqua ? new Color(0.04f, 0.64f, 0.58f) : new Color(0.30f, 0.38f, 1.00f);
            var bright = aqua ? new Color(0.36f, 0.98f, 0.88f) : new Color(0.55f, 0.85f, 1.00f);
            var trough = aqua ? new Color(0.01f, 0.14f, 0.15f) : new Color(0.01f, 0.05f, 0.20f);
            for (int y = 0; y < h; y++)
            {
                float fy = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float fx = x / (float)w * Mathf.PI * 2f;
                    float v = Mathf.Sin(fx * 1f + fy * 3.2f + Mathf.Sin(fx * 2f - fy * 2.5f) * 1.8f);
                    float band = Mathf.SmoothStep(0.15f, 1f, v);
                    float dark = Mathf.SmoothStep(0.3f, 1f, -v);
                    Color c = Color.Lerp(deep, bright, band);
                    c.a = Mathf.Clamp01(band * 0.55f + dark * 0.35f);
                    if (dark > band) c = new Color(trough.r, trough.g, trough.b, c.a);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildSheen()
        {
            const int w = 64, h = 8;
            var tex = NewTex("PD_QLM_Sheen", w, h, TextureWrapMode.Clamp);
            var px = new Color[w * h];
            for (int x = 0; x < w; x++)
            {
                float d = (x - (w - 1) * 0.5f) / 11f;
                float core = Mathf.Exp(-d * d);
                float edge = Mathf.Exp(-d * d * 0.18f) * 0.25f;
                var c = new Color(0.92f, 0.98f, 1f, Mathf.Clamp01(core * 0.62f + edge));
                for (int y = 0; y < h; y++) px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Halo 9-slice: retângulo interno opaco com falloff gaussiano até as bordas.</summary>
        private static Texture2D BuildGlow(bool aqua)
        {
            const int s = 64;
            const float inner0 = 22f, inner1 = 42f;
            var tex = NewTex(aqua ? "PD_QLM_Aqua_Glow" : "PD_QLM_Glow", s, s, TextureWrapMode.Clamp);
            var px = new Color[s * s];
            Color glowRgb = aqua ? new Color(0.12f, 0.94f, 0.78f) : new Color(0.22f, 0.62f, 1f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(inner0 - x, x - inner1));
                    float dy = Mathf.Max(0f, Mathf.Max(inner0 - y, y - inner1));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Exp(-(d / 9f) * (d / 9f));
                    px[y * s + x] = new Color(glowRgb.r, glowRgb.g, glowRgb.b, a * 0.85f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>
        /// Lente central translúcida obsidiana-safira/verde-água atrás do texto:
        /// controla o brilho branco das cáusticas e do reflexo especular sob as letras
        /// (contraste AAA constante) sem apagar a moldura metálica viva nas bordas do botão.
        /// </summary>
        private static Texture2D BuildTextScrim(bool aqua)
        {
            const int w = 128, h = 64;
            var tex = NewTex(aqua ? "PD_QLM_Aqua_TextScrim" : "PD_QLM_TextScrim", w, h, TextureWrapMode.Clamp);
            var px = new Color[w * h];
            Color core = aqua ? new Color(0.012f, 0.11f, 0.13f, 1f) : new Color(0.012f, 0.055f, 0.16f, 1f);
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f; // -1..1
                float vy = 1f - Mathf.SmoothStep(0.32f, 0.96f, Mathf.Abs(ny));
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f; // -1..1
                    float vx = 1f - Mathf.SmoothStep(0.70f, 1.00f, Mathf.Abs(nx));
                    float mask = vy * vx;
                    float a = Mathf.Clamp01(0.10f + mask * (aqua ? 0.78f : 0.64f)); // ~0.88 no miolo (Aqua) / ~0.74 (Azul), ~0.10 nas bordas
                    px[y * w + x] = new Color(core.r, core.g, core.b, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
