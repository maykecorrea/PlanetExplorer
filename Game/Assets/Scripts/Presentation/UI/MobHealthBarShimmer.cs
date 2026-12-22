using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Efeito de cor animado das barras de vida dos monstros (estilo "gradiente CSS animado"):
    /// uma onda de brilho flui ao longo do preenchimento e uma faixa de luz varre a barra, com volume vertical (gloss).
    /// A cor base continua sendo a cor de HP definida pelo combate (o efeito só modula o brilho).
    ///
    /// Implementação leve: um único <see cref="MobHealthBarShimmerGraphic"/> por barra, sem material/shader próprio
    /// (usa o material padrão de UI, então todas as barras entram no mesmo batch). O <see cref="Image"/> original
    /// continua guardando fillAmount/color — o resto do código não muda — mas deixa de desenhar.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobHealthBarShimmer : MonoBehaviour
    {
        private const int Columns = 12;

        private Image _source;
        private MobHealthBarShimmerGraphic _graphic;
        private float _phase;
        private float _lastFill = -1f;
        private Color _lastColor = new Color(0f, 0f, 0f, 0f);
        private float _nextRebuildAt;

        /// <summary>Redesenhos por segundo da animação de cor (cada redesenho refaz o lote do canvas das barras).</summary>
        public const float RebuildsPerSecond = 24f;

        /// <summary>Liga o efeito ao preenchimento de uma barra de monstro (idempotente).</summary>
        public static void Attach(Image fill)
        {
            if (fill == null) return;
            if (fill.GetComponent<MobHealthBarShimmer>() != null) return;
            var fx = fill.gameObject.AddComponent<MobHealthBarShimmer>();
            fx.Setup(fill);
        }

        private void Setup(Image fill)
        {
            _source = fill;
            var go = new GameObject("ShimmerFx", typeof(RectTransform));
            go.transform.SetParent(fill.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _graphic = go.AddComponent<MobHealthBarShimmerGraphic>();
            _graphic.raycastTarget = false;
            _graphic.Owner = this;
            _phase = CombatBarVisualRules.PhaseOffsetFor(Unity67IdCompat.LegacyInstanceId(fill));
            // O Image original só guarda os valores; quem desenha é o gráfico animado.
            fill.enabled = false;
            fill.canvasRenderer.SetAlpha(0f);
        }

        private void LateUpdate()
        {
            if (_source == null || _graphic == null) return;
            float f = _source.fillAmount;
            Color c = _source.color;
            bool changed = !Mathf.Approximately(f, _lastFill) || c != _lastColor;
            _lastFill = f; _lastColor = c;
            _graphic.Fill = f;
            _graphic.BaseColor = c;
            // Animação contínua, mas sem refazer o lote do canvas a cada quadro por barra (v107 travava com muitos bichos):
            // HP/cor mudou = redesenha já; senão ~24 Hz. Barra recortada/oculta não redesenha.
            float now = Time.unscaledTime;
            if (_graphic.canvasRenderer.cull || !_graphic.isActiveAndEnabled) return;
            if (!CombatBarVisualRules.ShimmerShouldRebuild(changed, now, _nextRebuildAt)) return;
            _nextRebuildAt = now + 1f / RebuildsPerSecond;
            _graphic.Time = now;
            _graphic.Phase = _phase;
            _graphic.SetVerticesDirty();
            if (changed) _graphic.SetMaterialDirty();
        }

        internal static int ColumnCount => Columns;
    }

    /// <summary>Malha da barra animada: grade de colunas × 3 linhas com cores por vértice.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MobHealthBarShimmerGraphic : MaskableGraphic
    {
        internal MobHealthBarShimmer Owner;
        public float Fill = 1f;
        public Color BaseColor = Color.red;
        public float Time;
        public float Phase;

        /// <summary>True = barra de Boss: mantém só o fluxo de brilho (a textura rica do Boss vem de EpicBossFillGraphic).</summary>
        public bool BrightnessOnly;
        private const int Rows = 5;
        private static readonly float[] RowV = { 0f, 0.25f, 0.55f, 0.8f, 1f };

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float fill = Mathf.Clamp01(Fill);
            if (fill <= 0.001f) return;
            Rect r = GetPixelAdjustedRect();
            float w = r.width * fill;
            int cols = BrightnessOnly ? MobHealthBarShimmer.ColumnCount : MobHealthBarShimmer.ColumnCount * 2;
            int rows = BrightnessOnly ? 3 : Rows;
            var baseCol = BaseColor;
            for (int cx = 0; cx <= cols; cx++)
            {
                float u = cx / (float)cols;            // 0..1 ao longo do preenchimento visível
                float x = r.xMin + w * u;
                // posição relativa à barra inteira para o fluxo não "encolher" com o HP
                float uBar = u * fill;
                float shimmer = CombatBarVisualRules.MobShimmer(uBar, Time, Phase);
                // ponta do preenchimento levemente acesa (leitura da borda do HP)
                float tip = u > 0.9f ? (u - 0.9f) / 0.1f * 0.18f : 0f;
                float hr = baseCol.r, hg = baseCol.g, hb = baseCol.b;
                if (!BrightnessOnly)
                {
                    float shift = CombatBarVisualRules.MobHueShift(uBar, Time, Phase);
                    CombatBarVisualRules.ShiftHue(baseCol.r, baseCol.g, baseCol.b, shift, out hr, out hg, out hb);
                }
                for (int ry = 0; ry < rows; ry++)
                {
                    float v = BrightnessOnly ? ry / 2f : RowV[ry];
                    if (BrightnessOnly && ry == 1) v = 0.62f;
                    float gloss = CombatBarVisualRules.VerticalGloss(v);
                    if (!BrightnessOnly)
                    {
                        // bisel: topo com brilho especular fino, base escurecida
                        gloss = v > 0.78f ? 0.22f * (v - 0.78f) / 0.22f + 0.06f : (v < 0.25f ? -0.10f * (1f - v / 0.25f) : 0.02f);
                    }
                    float k = shimmer + tip;
                    if (!BrightnessOnly && v < 0.25f) k *= 0.86f;
                    var c = new Color(
                        Mathf.Clamp01(hr * k + gloss),
                        Mathf.Clamp01(hg * k + gloss),
                        Mathf.Clamp01(hb * k + gloss),
                        baseCol.a);
                    vh.AddVert(new Vector3(x, r.yMin + r.height * v), c, new Vector2(u, v));
                }
            }
            for (int cx = 0; cx < cols; cx++)
            {
                int a = cx * rows, b = (cx + 1) * rows;
                for (int ry = 0; ry < rows - 1; ry++)
                {
                    vh.AddTriangle(a + ry, a + ry + 1, b + ry + 1);
                    vh.AddTriangle(a + ry, b + ry + 1, b + ry);
                }
            }
        }
    }
}
