using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Regra global de tema: o FUNDO atrás de qualquer texto de UI é 100% opaco (sem transparência), mantendo a moldura
    /// ornamentada neon. Para cada texto visível sobe a árvore até o primeiro ancestral que pinta um fundo translúcido
    /// (cor sólida com alfa &lt; 1) e o torna opaco (mesma cor RGB). Não mexe em: elementos com arte de fundo
    /// (moldura 9-slice), cortinas/scrims que cobrem a tela, elementos de sistema do Unity (scrollbars) e
    /// qualquer subárvore com a classe <c>pd-solid-skip</c>.
    /// Chamado por <see cref="PDDesignSystem.HarmonizePanelTree"/> (todo painel registrado/aberto) e por overlays avulsos
    /// (toasts, tooltips) via <see cref="Watch"/>, que também reaplica a cada 300 ms para conteúdo criado depois.
    /// </summary>
    public static class SolidTextBackdrop
    {
        public const string SkipClass = "pd-solid-skip";
        public const float ScrimAreaFraction = 0.85f;
        private static readonly ConditionalWeakTable<VisualElement, object> _watched = new ConditionalWeakTable<VisualElement, object>();
        private static readonly object Marker = new object();

        /// <summary>Aplica agora e passa a reaplicar a cada 300 ms enquanto a árvore estiver visível.</summary>
        public static void Watch(VisualElement root)
        {
            if (root == null) return;
            EnforceTree(root);
            if (_watched.TryGetValue(root, out _)) return;
            _watched.Add(root, Marker);
            root.schedule.Execute(() =>
            {
                if (root.panel == null || root.resolvedStyle.display == DisplayStyle.None) return;
                EnforceTree(root);
            }).Every(300);
        }

        /// <summary>Torna opacos os fundos translúcidos atrás de texto. Retorna quantos elementos foram alterados.</summary>
        public static int EnforceTree(VisualElement root)
        {
            if (root == null) return 0;
            int changed = 0;
            float rw = root.layout.width, rh = root.layout.height;
            if (float.IsNaN(rw) || rw < 1f) { rw = Screen.width; rh = Screen.height; }
            var texts = root.Query<TextElement>().ToList();
            for (int i = 0; i < texts.Count; i++)
            {
                var te = texts[i];
                if (string.IsNullOrEmpty(te.text)) continue;
                // Botões têm cor própria com estados hover/pressed por USS: o alvo é o contêiner onde eles ficam.
                VisualElement start = te is Button ? te.parent : te;
                for (var n = start; n != null; n = n.parent)
                {
                    if (n.ClassListContains(SkipClass)) break;
                    if (HasUnityInternalClass(n)) continue;
                    if (HasBackgroundArt(n)) break;
                    Color bg = EffectiveBackground(n);
                    if (bg.a >= 0.999f) break;                 // já sólido: texto está sobre fundo opaco
                    if (bg.a <= 0.01f) { if (n == root) break; continue; }   // transparente: procura o ancestral que pinta o fundo
                    if (IsScrim(n, rw, rh)) break;             // cortina de modal: não é "fundo do texto"
                    n.style.backgroundColor = new Color(bg.r, bg.g, bg.b, 1f);
                    changed++;
                    break;
                }
            }
            return changed;
        }

        private static Color EffectiveBackground(VisualElement n)
        {
            var inline = n.style.backgroundColor;
            if (inline.keyword == StyleKeyword.Undefined) return inline.value;
            return n.resolvedStyle.backgroundColor;
        }

        private static bool HasBackgroundArt(VisualElement n)
        {
            var bi = n.style.backgroundImage;
            if (bi.keyword == StyleKeyword.Undefined)
            {
                var b = bi.value;
                if (b.texture != null || b.sprite != null || b.vectorImage != null || b.renderTexture != null) return true;
            }
            var rb = n.resolvedStyle.backgroundImage;
            return rb.texture != null || rb.sprite != null || rb.vectorImage != null || rb.renderTexture != null;
        }

        private static bool HasUnityInternalClass(VisualElement e)
        {
            foreach (var c in e.GetClasses())
                if (c.StartsWith("unity-")) return true;
            return false;
        }

        private static bool IsScrim(VisualElement n, float rootW, float rootH)
        {
            var l = n.layout;
            if (float.IsNaN(l.width) || float.IsNaN(l.height)) return false;
            return l.width >= rootW * ScrimAreaFraction && l.height >= rootH * ScrimAreaFraction;
        }
    }
}
