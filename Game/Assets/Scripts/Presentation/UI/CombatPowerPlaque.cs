using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// PLACA DE PODER DE COMBATE gravada na frente do pedestal da ficha (2ª tela do personagem — palco 3D do herói).
    /// Placa de ouro chanfrada com ranhura gravada, rebites e brilho passante; o número é grande, dourado e aceso.
    /// Comportamento:
    ///   • abre contando de 0 até o valor (ease-out, ≤ 1,1 s);
    ///   • quando o poder SOBE (ponto de atributo, equipamento, gema…): faísca dourada sobe do pedestal e corre pelos
    ///     dois lados do anel zodiacal até o topo, a placa dá um flash e um "+N" sobe da placa;
    ///   • quando desce (rascunho devolvido, desequipar) só reconta, sem faísca.
    /// Toda a lógica de estado é determinística e dirigida por <see cref="Tick"/> (testável sem scheduler).
    /// </summary>
    public sealed class CombatPowerPlaque : VisualElement
    {
        public const string RootName = "hero_combat_power_plaque";
        public const string SparkLayerName = "hero_combat_power_ring_spark";

        // Geometria do anel zodiacal (BuildHeroCosmicConstellationHalo: caixa 3%/2%/20% do palco quadrado, textura "contain").
        public const float RingCenterYFrac = 0.41f;
        public const float RingRadiusFrac = 0.305f; // anel dourado interno
        public const float PlaqueTopFrac = 0.835f;  // topo da placa: lábio frontal do pedestal

        public const float OpenCountSeconds = 1.1f;
        public const float FlashSeconds = 0.7f;
        public const float SparkSeconds = 1.5f;
        public const float GainSeconds = 1.35f;
        private const float PollSeconds = 0.2f;

        private static readonly Color GoldLight = new Color(1f, 0.914f, 0.659f, 1f);   // FFE9A8
        private static readonly Color GoldMid = new Color(0.788f, 0.635f, 0.243f, 1f);  // C9A23E
        private static readonly Color GoldDark = new Color(0.478f, 0.353f, 0.110f, 1f); // 7A5A1C
        private static readonly Color GoldDeep = new Color(0.290f, 0.204f, 0.063f, 1f); // 4A3410
        private static readonly Color Ink = new Color(0.024f, 0.043f, 0.086f, 0.97f);
        private static readonly Color NumberGold = new Color(1f, 0.953f, 0.769f, 1f);   // FFF3C4

        private readonly Func<CombatUnitState> _unitProvider;
        private readonly Func<int> _powerOverride;
        private readonly Label _kicker;
        private readonly Label _value;
        private readonly Label _gain;
        private readonly VisualElement _body;
        private readonly VisualElement _flash;
        private readonly VisualElement _spark;
        private IVisualElementScheduledItem _tickItem;
        private float _stageSize = 480f;
        private float _stageWidth = 480f;
        private float _stageHeight = 480f;

        // estado
        private string _unitKey;
        private int _baseline = -1;
        private int _shown;
        private int _countFrom, _countTo;
        private float _countStart, _countDur;
        private float _flashStart = -99f;
        private float _sparkStart = -99f;
        private float _gainStart = -99f;
        private int _gainValue;
        private float _glintStart = -99f;
        private float _nextGlint = 3.5f;
        private float _nextPoll;
        private bool _portuguese = true;

        public int DisplayedPower => _shown;
        public int TargetPower => Math.Max(0, _baseline);
        public string ValueText => _value.text;
        public string KickerText => _kicker.text;
        public string GainText => _gain.text;
        public bool IsCounting => _countDur > 0f && _shown != _countTo;
        public int LastGainValue => _gainValue;
        public VisualElement SparkLayer => _spark;
        public float FlashAlphaAt(float now) => Mathf.Clamp01(1f - (now - _flashStart) / FlashSeconds);
        public float SparkProgressAt(float now) => (now - _sparkStart) / SparkSeconds;
        public bool SparkActiveAt(float now) { float p = SparkProgressAt(now); return p >= 0f && p <= 1f; }
        public float GainProgressAt(float now) => (now - _gainStart) / GainSeconds;
        public bool GainVisibleAt(float now) { float g = GainProgressAt(now); return g >= 0f && g <= 1f; }

        public CombatPowerPlaque(Func<CombatUnitState> unitProvider, Func<int> powerOverrideForTests = null)
        {
            _unitProvider = unitProvider;
            _powerOverride = powerOverrideForTests;
            name = RootName;
            pickingMode = PickingMode.Position;
            style.position = Position.Absolute;
            style.overflow = Overflow.Visible;
            tooltip = "Poder de Combate: soma ponderada de vida, mana, ataque, magia, defesa, velocidade, crítico, regeneração e resistências.";

            // camada da faísca: cobre o palco inteiro, atrás da placa (adicionada antes pelo chamador)
            _spark = new VisualElement { name = SparkLayerName, pickingMode = PickingMode.Ignore };
            _spark.style.position = Position.Absolute;
            _spark.style.left = 0; _spark.style.right = 0; _spark.style.top = 0; _spark.style.bottom = 0;
            _spark.generateVisualContent += ctx => PaintSpark(ctx.painter2D, _spark.contentRect, _lastPaintNow);

            _body = new VisualElement { name = "hero_combat_power_body", pickingMode = PickingMode.Ignore };
            _body.style.position = Position.Absolute;
            _body.style.left = 0; _body.style.right = 0; _body.style.top = 0; _body.style.bottom = 0;
            _body.generateVisualContent += ctx => PaintPlate(ctx.painter2D, _body.contentRect);
            Add(_body);

            _kicker = new Label(KickerFor(true)) { name = "hero_combat_power_kicker", pickingMode = PickingMode.Ignore };
            _kicker.style.position = Position.Absolute;
            _kicker.style.left = 0; _kicker.style.right = 0;
            _kicker.style.unityTextAlign = TextAnchor.MiddleCenter;
            _kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            _kicker.style.color = new Color(1f, 0.85f, 0.50f, 0.95f);
            _kicker.style.textShadow = CosmicUi.Glow(CosmicTheme.Gold, 4f, 0.55f);
            _kicker.style.marginTop = _kicker.style.marginBottom = 0;
            _kicker.style.paddingTop = _kicker.style.paddingBottom = 0;
            Add(_kicker);

            _value = new Label("0") { name = "hero_combat_power_value", pickingMode = PickingMode.Ignore };
            _value.style.position = Position.Absolute;
            _value.style.left = 0; _value.style.right = 0;
            _value.style.unityTextAlign = TextAnchor.MiddleCenter;
            _value.style.unityFontStyleAndWeight = FontStyle.Bold;
            _value.style.color = NumberGold;
            _value.style.textShadow = CosmicUi.Glow(CosmicTheme.Gold, 10f, 0.85f);
            _value.style.marginTop = _value.style.marginBottom = 0;
            _value.style.paddingTop = _value.style.paddingBottom = 0;
            _value.style.letterSpacing = 1.5f;
            Add(_value);

            _flash = new VisualElement { name = "hero_combat_power_flash", pickingMode = PickingMode.Ignore };
            _flash.style.position = Position.Absolute;
            _flash.style.left = 0; _flash.style.right = 0; _flash.style.top = 0; _flash.style.bottom = 0;
            _flash.generateVisualContent += ctx => PaintFlash(ctx.painter2D, _flash.contentRect, _lastPaintNow);
            Add(_flash);

            _gain = new Label(string.Empty) { name = "hero_combat_power_gain", pickingMode = PickingMode.Ignore };
            _gain.style.position = Position.Absolute;
            _gain.style.left = 0; _gain.style.right = 0;
            _gain.style.unityTextAlign = TextAnchor.MiddleCenter;
            _gain.style.unityFontStyleAndWeight = FontStyle.Bold;
            _gain.style.color = new Color(0.55f, 1f, 0.78f, 1f);
            _gain.style.textShadow = CosmicUi.Glow(new Color(0.3f, 1f, 0.7f), 9f, 0.9f);
            _gain.style.display = DisplayStyle.None;
            Add(_gain);

            RegisterCallback<GeometryChangedEvent>(_ => LayoutText());
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                ApplyStageGeometry();
                _tickItem?.Pause();
                _tickItem = schedule.Execute(() => { if (!ExternalClock) Tick(Time.realtimeSinceStartup); }).Every(16);
            });
            RegisterCallback<DetachFromPanelEvent>(_ => _tickItem?.Pause());
        }

        /// <summary>Monta placa + camada de faísca no palco responsivo (a faísca fica ATRÁS da placa).</summary>
        public void AttachTo(VisualElement stage, VisualElement sparkBehind = null)
        {
            if (stage == null) return;
            int at = sparkBehind != null && sparkBehind.parent == stage ? stage.IndexOf(sparkBehind) : -1;
            if (at >= 0) stage.Insert(at, _spark); else stage.Add(_spark);
            stage.Add(this);
            stage.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float rw = stage.layout.width;
                float rh = stage.layout.height;
                float s = Mathf.Min(rw, rh);
                if (s > 8f && (Mathf.Abs(rw - _stageWidth) > 0.5f || Mathf.Abs(rh - _stageHeight) > 0.5f))
                {
                    _stageWidth = rw;
                    _stageHeight = rh;
                    _stageSize = s;
                    ApplyStageGeometry();
                }
            });
            float initW = stage.resolvedStyle.width;
            float initH = stage.resolvedStyle.height;
            if (initW > 8f && initH > 8f)
            {
                _stageWidth = initW;
                _stageHeight = initH;
                _stageSize = Mathf.Min(initW, initH);
            }
            else if (stage.style.width.keyword == StyleKeyword.Undefined && stage.style.width.value.unit == LengthUnit.Pixel)
            {
                _stageWidth = stage.style.width.value.value;
                _stageHeight = stage.style.height.value.unit == LengthUnit.Pixel ? stage.style.height.value.value : _stageWidth;
                _stageSize = Mathf.Min(_stageWidth, _stageHeight);
            }
            ApplyStageGeometry();
        }

        /// <summary>Tamanho/posição responsivos em px a partir do palco full-bleed: centralizado e acima dos controles de rotação.</summary>
        public void ApplyStageGeometry()
        {
            float sw = Mathf.Max(120f, _stageWidth);
            float sh = Mathf.Max(120f, _stageHeight);
            float s = Mathf.Max(120f, _stageSize);
            float h = Mathf.Clamp(s * 0.125f, 52f, 92f);
            float w = Mathf.Clamp(s * 0.52f, 210f, Mathf.Min(390f, sw - 24f));
            style.width = w;
            style.height = h;
            style.left = (sw - w) * 0.5f;
            float bottomReserve = sh > 340f ? 46f : 4f;
            style.top = Mathf.Min(sh * PlaqueTopFrac, sh - h - bottomReserve);
            LayoutText();
            _spark.MarkDirtyRepaint();
        }

        private void LayoutText()
        {
            float h = resolvedStyle.height > 1f ? resolvedStyle.height : style.height.value.value;
            if (h < 1f) h = 60f;
            _kicker.style.top = h * 0.095f;
            _kicker.style.height = h * 0.26f;
            _kicker.style.fontSize = Mathf.Max(8.5f, h * 0.165f);
            _kicker.style.letterSpacing = Mathf.Max(1.2f, h * 0.03f);
            _value.style.top = h * 0.30f;
            _value.style.height = h * 0.62f;
            _value.style.fontSize = Mathf.Max(18f, h * 0.46f);
            _gain.style.top = -h * 0.55f;
            _gain.style.height = h * 0.5f;
            _gain.style.fontSize = Mathf.Max(15f, h * 0.36f);
        }

        // ─────────────────────────────── estado / animação ───────────────────────────────

        private static string KickerFor(bool pt) => pt ? "PODER DE COMBATE" : "COMBAT POWER";

        private int ReadPower()
        {
            if (_powerOverride != null) return Math.Max(0, _powerOverride());
            return CombatPowerCalculator.Compute(_unitProvider?.Invoke());
        }

        private string ReadUnitKey()
        {
            var u = _unitProvider?.Invoke();
            return u != null ? u.UnitId ?? u.Name ?? "unit" : "none";
        }

        /// <summary>Capturas/testes: quando verdadeiro o relógio interno não anda sozinho (quem chama usa Tick(now)).</summary>
        public bool ExternalClock;

        /// <summary>Verdadeiro enquanto a coluna do herói está oculta (abas sem o palco 3D).</summary>
        public bool Suspended;

        /// <summary>Reconta de 0 (abrir a ficha / trocar de herói).</summary>
        public void PlayOpen(float now)
        {
            _baseline = -1;
            _nextPoll = now;
            Refresh(now);
        }

        /// <summary>Lê o poder atual; se subiu dispara faísca+flash+"+N"; se desceu só reconta.</summary>
        public void Refresh(float now)
        {
            if (Suspended) { _baseline = -1; return; } // oculta (outra aba): nada de animar às escondidas; ao voltar, reconta de 0
            int target = ReadPower();
            string key = ReadUnitKey();

            if (_baseline < 0 || key != _unitKey)
            {
                _unitKey = key;
                _baseline = target;
                StartCount(0, target, now, OpenCountSeconds);
                return;
            }
            if (target == _baseline) return;

            if (target > _baseline)
            {
                int gain = target - _baseline;
                _gainValue = gain;
                _gain.text = CombatPowerCalculator.FormatGain(_baseline, target, _portuguese);
                _gainStart = now;
                _flashStart = now;
                _sparkStart = now;
                StartCount(_shown, target, now, CombatPowerCalculator.CountUpDuration(_shown, target));
            }
            else
            {
                StartCount(_shown, target, now, CombatPowerCalculator.CountUpDuration(_shown, target) * 0.6f);
            }
            _baseline = target;
        }

        private void StartCount(int from, int to, float now, float duration)
        {
            _countFrom = from; _countTo = to; _countStart = now; _countDur = duration;
            if (duration <= 0f || from == to)
            {
                _shown = to;
                _countDur = 0f;
            }
            else
            {
                _shown = from;
            }
            _value.text = CombatPowerCalculator.Format(_shown, _portuguese);
        }

        private float _lastPaintNow;

        public void Tick(float now)
        {
            _lastPaintNow = now;

            bool pt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
            if (pt != _portuguese)
            {
                _portuguese = pt;
                _kicker.text = KickerFor(pt);
                _value.text = CombatPowerCalculator.Format(_shown, pt);
            }
            else if (_kicker.text != KickerFor(pt))
            {
                _kicker.text = KickerFor(pt);
            }

            if (now >= _nextPoll)
            {
                _nextPoll = now + PollSeconds;
                Refresh(now);
            }

            if (_countDur > 0f)
            {
                float t = (now - _countStart) / _countDur;
                int v = CombatPowerCalculator.CountUpValue(_countFrom, _countTo, t);
                if (t >= 1f) { v = _countTo; _countDur = 0f; }
                if (v != _shown)
                {
                    _shown = v;
                    _value.text = CombatPowerCalculator.Format(_shown, _portuguese);
                }
            }

            // flash
            float fa = FlashAlphaAt(now);
            bool glinting = (now - _glintStart) >= 0f && (now - _glintStart) <= 0.95f;
            if (now >= _nextGlint)
            {
                _glintStart = now;
                _nextGlint = now + 7.5f;
                glinting = true;
            }
            if (fa > 0f || glinting || (now - _flashStart) < FlashSeconds + 0.1f)
                _flash.MarkDirtyRepaint();

            // faísca
            if (SparkActiveAt(now) || (now - _sparkStart) < SparkSeconds + 0.1f)
                _spark.MarkDirtyRepaint();

            // "+N" subindo
            if (GainVisibleAt(now))
            {
                float g = GainProgressAt(now);
                float h = resolvedStyle.height > 1f ? resolvedStyle.height : 60f;
                float rise = (1f - (1f - g) * (1f - g)) * h * 0.95f;
                float op = g < 0.12f ? g / 0.12f : 1f - Mathf.Clamp01((g - 0.35f) / 0.65f);
                _gain.style.display = DisplayStyle.Flex;
                _gain.style.translate = new Translate(0f, -rise);
                _gain.style.opacity = Mathf.Clamp01(op);
                float pop = g < 0.18f ? 0.7f + 0.5f * (g / 0.18f) : 1.2f - 0.2f * Mathf.Clamp01((g - 0.18f) / 0.3f);
                _gain.style.scale = new Scale(new Vector3(pop, pop, 1f));
            }
            else if (_gain.style.display != DisplayStyle.None)
            {
                _gain.style.display = DisplayStyle.None;
            }

            // número "respira" aceso enquanto conta / logo depois do flash
            float glow = 0.75f + 0.25f * fa;
            _value.style.textShadow = CosmicUi.Glow(CosmicTheme.Gold, 10f + 8f * fa, Mathf.Clamp01(glow));
        }

        // ─────────────────────────────── pintura ───────────────────────────────

        private static Vector2[] Plate(float w, float h, float c, float inset)
        {
            float iw = Mathf.Max(4f, w - inset * 2f), ih = Mathf.Max(4f, h - inset * 2f);
            c = Mathf.Clamp(c, 0f, Mathf.Min(iw, ih) * 0.45f);
            return new[]
            {
                new Vector2(inset + c, inset), new Vector2(w - inset - c, inset),
                new Vector2(w - inset, inset + c), new Vector2(w - inset, h - inset - c),
                new Vector2(w - inset - c, h - inset), new Vector2(inset + c, h - inset),
                new Vector2(inset, h - inset - c), new Vector2(inset, inset + c)
            };
        }

        private static void Poly(Painter2D p, Vector2[] pts, bool fill)
        {
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.ClosePath();
            if (fill) p.Fill(); else p.Stroke();
        }

        private static void Line(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }

        private static void Dot(Painter2D p, Vector2 c, float r, Color col)
        {
            p.fillColor = col;
            p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Fill();
        }

        private static void PaintPlate(Painter2D p, Rect r)
        {
            float w = r.width, h = r.height;
            if (w < 24f || h < 16f) return;
            float c = h * 0.30f;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            // halo dourado externo (a placa "acende" o lábio do pedestal)
            var outer = Plate(w, h, c, 1.5f);
            p.strokeColor = new Color(1f, 0.78f, 0.28f, 0.16f); p.lineWidth = 7f; Poly(p, outer, false);
            p.strokeColor = new Color(1f, 0.82f, 0.36f, 0.30f); p.lineWidth = 3.5f; Poly(p, outer, false);

            // moldura: ouro escuro + chanfro claro em cima / escuro embaixo
            p.fillColor = GoldDark; Poly(p, outer, true);
            p.lineWidth = 2.4f;
            p.strokeColor = GoldLight;
            Line(p, outer[7], outer[0]); Line(p, outer[0], outer[1]); Line(p, outer[1], outer[2]);
            p.strokeColor = GoldDeep;
            Line(p, outer[3], outer[4]); Line(p, outer[4], outer[5]); Line(p, outer[5], outer[6]);

            // degrau de ouro médio + ranhura gravada
            p.fillColor = GoldMid; Poly(p, Plate(w, h, c, 4.5f), true);
            p.fillColor = GoldDeep; Poly(p, Plate(w, h, c, 7.5f), true);
            // miolo escuro (campo do número)
            var field = Plate(w, h, c, 9.5f);
            p.fillColor = Ink; Poly(p, field, true);

            // brilho de vidro no terço superior do campo
            float gy = 9.5f, gh = (h - 19f) * 0.42f;
            p.fillColor = new Color(1f, 0.92f, 0.65f, 0.07f);
            Poly(p, new[] { new Vector2(9.5f + c, gy), new Vector2(w - 9.5f - c, gy), new Vector2(w - 9.5f - c * 0.4f, gy + gh), new Vector2(9.5f + c * 0.4f, gy + gh) }, true);

            // borda interna acesa
            p.lineWidth = 1.3f;
            p.strokeColor = new Color(1f, 0.82f, 0.38f, 0.65f); Poly(p, field, false);
            p.strokeColor = new Color(0.30f, 0.90f, 1f, 0.20f); Poly(p, Plate(w, h, c, 12f), false);

            // régua dourada sob o título (degradê por segmentos)
            float ly = h * 0.30f, lx0 = w * 0.16f, lx1 = w * 0.84f;
            const int seg = 14;
            p.lineWidth = 1.2f;
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg, b = (i + 1) / (float)seg;
                float mid = 1f - Mathf.Abs((a + b) - 1f);
                p.strokeColor = new Color(1f, 0.85f, 0.45f, 0.10f + 0.65f * mid * mid);
                Line(p, new Vector2(Mathf.Lerp(lx0, lx1, a), ly), new Vector2(Mathf.Lerp(lx0, lx1, b), ly));
            }

            // rebites nos cantos e losangos laterais
            float rr = Mathf.Max(1.6f, h * 0.035f);
            Dot(p, new Vector2(9.5f + c * 0.55f, h * 0.5f), rr, GoldLight);
            Dot(p, new Vector2(w - 9.5f - c * 0.55f, h * 0.5f), rr, GoldLight);
            float d = h * 0.075f;
            foreach (float sx in new[] { w * 0.075f, w * 0.925f })
            {
                p.fillColor = new Color(1f, 0.82f, 0.38f, 0.85f);
                Poly(p, new[] { new Vector2(sx, h * 0.5f - d), new Vector2(sx + d, h * 0.5f), new Vector2(sx, h * 0.5f + d), new Vector2(sx - d, h * 0.5f) }, true);
            }
            // pregos nos 4 cantos da moldura
            Color nail = new Color(GoldDeep.r, GoldDeep.g, GoldDeep.b, 0.9f);
            Dot(p, new Vector2(c * 0.65f, h * 0.22f), rr * 0.8f, nail);
            Dot(p, new Vector2(w - c * 0.65f, h * 0.22f), rr * 0.8f, nail);
            Dot(p, new Vector2(c * 0.65f, h * 0.78f), rr * 0.8f, nail);
            Dot(p, new Vector2(w - c * 0.65f, h * 0.78f), rr * 0.8f, nail);
        }

        private void PaintFlash(Painter2D p, Rect r, float now)
        {
            float w = r.width, h = r.height;
            if (w < 24f || h < 16f) return;
            float c = h * 0.30f;
            float fa = FlashAlphaAt(now);
            if (fa > 0f)
            {
                p.fillColor = new Color(1f, 0.93f, 0.62f, 0.50f * fa * fa);
                Poly(p, Plate(w, h, c, 3f), true);
                p.strokeColor = new Color(1f, 0.97f, 0.80f, 0.9f * fa);
                p.lineWidth = 2.2f; Poly(p, Plate(w, h, c, 1.5f), false);
            }
            // brilho passante ocasional (faixa diagonal dentro do campo)
            float q = (now - _glintStart) / 0.95f;
            if (q >= 0f && q <= 1f)
            {
                float x0 = 9.5f, x1 = w - 9.5f;
                float cx = Mathf.Lerp(-w * 0.15f, w * 1.15f, q);
                float half = w * 0.05f, skew = h * 0.35f;
                float Cx(float x) => Mathf.Clamp(x, x0, x1);
                float a = Mathf.Sin(q * Mathf.PI);
                p.fillColor = new Color(1f, 0.96f, 0.78f, 0.22f * a);
                Poly(p, new[]
                {
                    new Vector2(Cx(cx - half + skew), 9.5f), new Vector2(Cx(cx + half + skew), 9.5f),
                    new Vector2(Cx(cx + half - skew), h - 9.5f), new Vector2(Cx(cx - half - skew), h - 9.5f)
                }, true);
            }
        }

        /// <summary>Ponto do anel zodiacal (coordenadas locais da camada) no ângulo em graus (0° = direita, 90° = embaixo).</summary>
        public static Vector2 RingPoint(float size, float angleDeg)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            float cx = size * 0.5f, cy = size * RingCenterYFrac, R = size * RingRadiusFrac;
            return new Vector2(cx + Mathf.Cos(a) * R, cy + Mathf.Sin(a) * R);
        }

        private static Vector2 RingPoint(Rect r, float s, float angleDeg)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            float cx = r.width * 0.5f, cy = r.height * RingCenterYFrac, R = s * RingRadiusFrac;
            return new Vector2(cx + Mathf.Cos(a) * R, cy + Mathf.Sin(a) * R);
        }

        private void PaintSpark(Painter2D p, Rect r, float now)
        {
            float s = Mathf.Min(r.width, r.height);
            if (s < 40f) return;
            float t = SparkProgressAt(now);
            if (t < 0f || t > 1f) return;

            Vector2 launchFrom = new Vector2(r.width * 0.5f, r.height * PlaqueTopFrac);
            Vector2 ringBottom = RingPoint(r, s, 90f);
            const float tLaunchEnd = 0.16f, tOrbitEnd = 0.84f;
            Color gold = new Color(1f, 0.84f, 0.38f, 1f);
            Color white = new Color(1f, 0.98f, 0.86f, 1f);
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;

            if (t <= tLaunchEnd)
            {
                float k = t / tLaunchEnd;
                float e = 1f - (1f - k) * (1f - k);
                Vector2 head = Vector2.Lerp(launchFrom, ringBottom, e);
                // rastro vertical
                p.lineWidth = 6.5f; p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.40f);
                Line(p, Vector2.Lerp(launchFrom, ringBottom, Mathf.Max(0f, e - 0.45f)), head);
                p.lineWidth = 2.4f; p.strokeColor = new Color(white.r, white.g, white.b, 0.95f);
                Line(p, Vector2.Lerp(launchFrom, ringBottom, Mathf.Max(0f, e - 0.35f)), head);
                Dot(p, head, s * 0.028f, new Color(gold.r, gold.g, gold.b, 0.55f));
                Dot(p, head, s * 0.012f, white);
                return;
            }

            float u = Mathf.Clamp01((t - tLaunchEnd) / (tOrbitEnd - tLaunchEnd));
            float ue = u * u * (3f - 2f * u); // ease in-out
            float fade = t > tOrbitEnd ? 1f - (t - tOrbitEnd) / (1f - tOrbitEnd) : 1f;

            for (int side = 0; side < 2; side++)
            {
                float dir = side == 0 ? -1f : 1f; // direita: ângulo diminui; esquerda: aumenta
                // arco já percorrido (acende o anel por onde a faísca passou)
                p.lineWidth = 5.0f;
                const int samples = 40;
                for (int i = 0; i < samples; i++)
                {
                    float a0 = i / (float)samples, a1 = (i + 1) / (float)samples;
                    if (a0 > ue) break;
                    float aa = Mathf.Min(a1, ue);
                    float ang0 = 90f + dir * 180f * a0, ang1 = 90f + dir * 180f * aa;
                    float age = ue - a0;
                    p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.80f * Mathf.Clamp01(1f - age * 1.35f) * fade);
                    Line(p, RingPoint(r, s, ang0), RingPoint(r, s, ang1));
                }
                // cometa: cabeça + 16 pontos de cauda
                for (int k = 16; k >= 0; k--)
                {
                    float uk = Mathf.Max(0f, ue - k * 0.0125f);
                    Vector2 pt = RingPoint(r, s, 90f + dir * 180f * uk);
                    float f = 1f - k / 17f;
                    float rad = s * (0.006f + 0.016f * f);
                    Dot(p, pt, rad * 2.6f, new Color(gold.r, gold.g, gold.b, 0.22f * f * fade));
                    Dot(p, pt, rad, k == 0 ? white : new Color(gold.r, gold.g, gold.b, 0.85f * f * f * fade));
                }
            }

            // estrela no topo quando as duas faíscas se encontram
            if (t > tOrbitEnd - 0.04f)
            {
                float b = Mathf.Clamp01((t - (tOrbitEnd - 0.04f)) / (1f - (tOrbitEnd - 0.04f)));
                Vector2 top = RingPoint(r, s, 270f);
                float rad = s * (0.015f + 0.05f * b);
                float al = (1f - b) * 0.95f;
                Dot(p, top, rad * 1.6f, new Color(gold.r, gold.g, gold.b, 0.18f * al));
                p.lineWidth = 2f; p.strokeColor = new Color(white.r, white.g, white.b, al);
                for (int i = 0; i < 8; i++)
                {
                    float ang = i * Mathf.PI / 4f;
                    float len = (i % 2 == 0 ? 1f : 0.55f) * rad * 1.5f;
                    Line(p, top + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad * 0.25f, top + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len);
                }
                Dot(p, top, rad * 0.35f, new Color(white.r, white.g, white.b, al));
            }
        }
    }
}
