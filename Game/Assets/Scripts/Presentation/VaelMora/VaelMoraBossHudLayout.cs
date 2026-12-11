using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Utilitário compartilhado de layout AAA para todos os HUDs de Boss de Vael-Mora
    /// (Árvore Ancestral, Serpente Cósmica, Rei Glob e Vael):
    /// - Corredor superior central seguro (nunca colide com o Cartão da Party à esquerda nem com o Minimapa à direita);
    /// - Máscara hexagonal/pontiaguda (&lt;=====&gt;) casada ao pixel com o recorte interno das molduras do Mayke
    ///   (zero cantos quadrados vazando para fora da moldura ornamentada);
    /// - Tipografia de título nítida com contorno escuro + sombra e brilho sutil de vidro sobre o preenchimento.
    /// </summary>
    internal static class VaelMoraBossHudLayout
    {
        private static readonly Dictionary<int, Sprite> ChevronMaskCache = new Dictionary<int, Sprite>();
        private static Sprite _glassSheenSprite;

        /// <summary>
        /// Gera um sprite de máscara horizontal com pontas chanfradas (&lt;=====&gt;) e anti-aliasing suave nas bordas,
        /// para que o preenchimento de HP acompanhe exatamente o recorte pontiagudo das molduras de boss.
        /// </summary>
        public static Sprite GetChevronMaskSprite(float tipWidthFraction)
        {
            int key = Mathf.Clamp(Mathf.RoundToInt(tipWidthFraction * 1000f), 0, 200);
            if (ChevronMaskCache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 256;
            const int h = 64;
            float tipPx = Mathf.Clamp(tipWidthFraction, 0f, 0.22f) * w;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = $"vm_boss_chevron_mask_{key}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var px = new Color32[w * h];
            float halfH = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float dy = Mathf.Abs(y - halfH) / Mathf.Max(1f, halfH); // 0 no centro vertical, 1 no topo/base
                float inset = tipPx * dy;
                float left = inset + 0.5f;
                float right = (w - 1) - inset - 0.5f;
                float vFade = Mathf.Clamp01(Mathf.Min(y + 0.5f, (h - 0.5f) - y) * 1.4f);
                for (int x = 0; x < w; x++)
                {
                    float hFade = Mathf.Clamp01(Mathf.Min(x - left + 1f, right - x + 1f) * 1.25f);
                    byte a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(hFade * vFade));
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            ChevronMaskCache[key] = sp;
            return sp;
        }

        /// <summary>Gradiente vertical sutil de brilho especular de vidro para dar volume AAA às barras de boss.</summary>
        public static Sprite GetGlassSheenSprite()
        {
            if (_glassSheenSprite != null) return _glassSheenSprite;
            const int h = 32;
            var tex = new Texture2D(2, h, TextureFormat.RGBA32, false)
            {
                name = "vm_boss_glass_sheen",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 = base, 1 = topo
                float a = v > 0.52f
                    ? Mathf.Lerp(0.03f, 0.30f, (v - 0.52f) / 0.48f)
                    : Mathf.Lerp(0.14f, 0.0f, v / 0.52f);
                var c = v > 0.52f ? new Color(1f, 1f, 1f, a) : new Color(0f, 0f, 0f, a);
                tex.SetPixel(0, y, c);
                tex.SetPixel(1, y, c);
            }
            tex.Apply(false, true);
            _glassSheenSprite = Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 100f);
            return _glassSheenSprite;
        }

        /// <summary>Cria um container mascarado em formato pontiagudo (&lt;=====&gt;) para recortar o preenchimento da barra.</summary>
        public static RectTransform CreateMaskedCavity(RectTransform parent, Vector2 size, float tipWidthFraction, Vector2 offset = default)
        {
            var go = new GameObject("CavityMask", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = GetChevronMaskSprite(tipWidthFraction);
            img.color = Color.white;
            img.raycastTarget = false;
            var mask = go.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            return rt;
        }

        /// <summary>Aplica contorno escuro e sombra suave ao texto de título do boss para leitura nítida sobre qualquer céu.</summary>
        public static void StyleBossTitle(Text txt, Color accentOutline)
        {
            if (txt == null) return;
            var ol = txt.gameObject.GetComponent<Outline>() ?? txt.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.02f, 0.03f, 0.05f, 0.94f);
            ol.effectDistance = new Vector2(1.4f, -1.4f);

            var sh = txt.gameObject.GetComponent<Shadow>() ?? txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(accentOutline.r * 0.25f, accentOutline.g * 0.25f, accentOutline.b * 0.25f, 0.85f);
            sh.effectDistance = new Vector2(0f, -2.5f);
        }
    }
}
