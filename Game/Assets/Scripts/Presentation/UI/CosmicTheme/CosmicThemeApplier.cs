using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Migração automática das telas UI Toolkit legadas (estilo inline "caixa reta") para o tema cósmico:
    /// - Botões: energia (ouro / vida / esmeralda / mana) conforme a cor original, ou vidro neon nos neutros.
    /// - Cartão de nível superior (escuro, ≥220×120): painel de vidro cósmico com nebulosa, estrelas, cometas e gemas.
    /// - Caixas internas com borda (linhas, selos, pílulas): vidro tingido com a cor da própria borda (preserva raridade/estado).
    /// Não cria nem remove filhos (pele via generateVisualContent), então Clear()/índices das telas continuam valendo.
    /// Chamado por <see cref="UIThemeAndPanelManager"/> ao registrar e ao abrir cada painel.
    /// Telas em outra branch agora ficam em <see cref="Deferred"/> até adotarem o tema (ver UI_STYLE_PLAN.md).
    /// Opt-out por elemento: classe <c>pd-cosmic-skip</c>.
    /// </summary>
    public static class CosmicThemeApplier
    {
        public const string SoftClass = "pd-cosmic-soft";
        public const string SkipClass = "pd-cosmic-skip";
        public const string AppliedRootClass = "pd-cosmic-applied";

        /// <summary>Painéis que outra branch está refazendo agora (não mexer até a integração).</summary>
        public static readonly HashSet<ExclusivePanelId> Deferred = new HashSet<ExclusivePanelId>
        {
            ExclusivePanelId.SplitCharacterModal, // fix/ficha-inventario
            ExclusivePanelId.BestiaryCodex,       // feat/cosmic-neon-frame
            ExclusivePanelId.Login,               // fix/login-signup
            ExclusivePanelId.MainMenu,            // fix/login-signup
            ExclusivePanelId.HeroCreation,        // fix/login-signup
            ExclusivePanelId.PrologueIntro,       // fix/login-signup
            ExclusivePanelId.Settings,            // feat/cursor-mana-aura + feat/skill1-mana-hints
            ExclusivePanelId.LanguageSelection,   // construído nativamente com CosmicUi/CosmicSkin (preserva destaque ativo)
            ExclusivePanelId.MountShowcase,       // estilizado via MountShowcaseModal.uss dedicado (Obsidian puro)
            ExclusivePanelId.GlobalMarket         // estilizado via GlobalMarketModal.uss dedicado (Obsidian puro)
        };

        public static bool Enabled = true;

        private sealed class RootState { public readonly List<VisualElement> Skinned = new List<VisualElement>(64); public IVisualElementScheduledItem Resync; }
        private static readonly ConditionalWeakTable<VisualElement, RootState> _roots = new ConditionalWeakTable<VisualElement, RootState>();
        private static readonly ConditionalWeakTable<VisualElement, object> _pending = new ConditionalWeakTable<VisualElement, object>();
        private static readonly object PendingMarker = new object();
        // Elementos já avaliados pelo estilo resolvido (USS) e recusados: não reavaliar a cada resync.
        private static readonly ConditionalWeakTable<VisualElement, object> _rejected = new ConditionalWeakTable<VisualElement, object>();

        public static bool ShouldApply(ExclusivePanelId id) => Enabled && id != ExclusivePanelId.None && !Deferred.Contains(id);

        public static void ApplyToPanel(ExclusivePanelId id, VisualElement root)
        {
            if (root == null || !ShouldApply(id)) return;
            ApplyTree(root);
        }

        /// <summary>Aplica numa árvore qualquer (também usado pelos testes e telas fora do gerenciador).</summary>
        public static void ApplyTree(VisualElement root)
        {
            if (root == null) return;
            root.AddToClassList(AppliedRootClass);
            if (!_roots.TryGetValue(root, out var state)) { state = new RootState(); _roots.Add(root, state); }
            var all = root.Query<VisualElement>().ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e == root) continue;
                Visit(e, root, state);
            }
            if (state.Resync == null)
                state.Resync = root.schedule.Execute(() => Resync(root, state)).Every(250);
        }

        public static int SkinnedCount(VisualElement root) => root != null && _roots.TryGetValue(root, out var s) ? s.Skinned.Count : 0;

        private static void Visit(VisualElement e, VisualElement root, RootState state)
        {
            if (CosmicSkin.Get(e) != null) return;
            if (IsSkipped(e, root)) return;
            if (e is Button)
            {
                Defer(e, () => SkinButton((Button)e, state));
                return;
            }
            if (e is TextField || e is BaseField<string>) return;
            if (HasUnityInternalClass(e)) return;
            if (HasInlineBackgroundImage(e))
            {
                // Janela com arte de fundo: mantém a arte, troca a borda reta por moldura neon chanfrada.
                if (e.childCount >= 2) Defer(e, () => SkinImagePanel(e, root, state));
                return;
            }
            if (HasInlineOpaqueBackground(e)) { Defer(e, () => SkinBox(e, root, state)); return; }
            // Caixa desenhada por USS (classe), não inline: decide pelo estilo resolvido depois do layout.
            if (e is Image || e is ScrollView || (e.childCount == 0 && !(e is TextElement))) return;
            if (_rejected.TryGetValue(e, out _)) return;
            Defer(e, () =>
            {
                if (HasResolvedBox(e)) SkinBox(e, root, state);
                else if (!_rejected.TryGetValue(e, out _)) _rejected.Add(e, PendingMarker);
            });
        }

        private static void Defer(VisualElement e, System.Action decide)
        {
            if (LayoutReady(e)) { decide(); return; }
            if (_pending.TryGetValue(e, out _)) return;
            _pending.Add(e, PendingMarker);
            EventCallback<GeometryChangedEvent> cb = null;
            cb = _ =>
            {
                if (!LayoutReady(e)) return;
                e.UnregisterCallback(cb);
                _pending.Remove(e);
                if (CosmicSkin.Get(e) == null) decide();
            };
            e.RegisterCallback(cb);
        }

        private static bool LayoutReady(VisualElement e)
        {
            var l = e.layout;
            return !float.IsNaN(l.width) && !float.IsNaN(l.height) && l.width > 1f && l.height > 1f;
        }

        private static bool IsSkipped(VisualElement e, VisualElement root)
        {
            for (var p = e; p != null && p != root.parent; p = p.parent)
                if (p.ClassListContains(SkipClass)) return true;
            return false;
        }

        private static bool HasUnityInternalClass(VisualElement e)
        {
            foreach (var c in e.GetClasses())
                if (c.StartsWith("unity-")) return true;
            return false;
        }

        private static bool HasInlineOpaqueBackground(VisualElement e)
        {
            var bg = e.style.backgroundColor;
            return bg.keyword == StyleKeyword.Undefined && bg.value.a >= 0.55f;
        }

        /// <summary>Caixa "plana" vinda de USS: fundo opaco ou borda visível (≥1 px).</summary>
        public static bool HasResolvedBox(VisualElement e)
        {
            var rs = e.resolvedStyle;
            if (rs.backgroundImage.texture != null || rs.backgroundImage.sprite != null) return false;
            float bw = Mathf.Max(Mathf.Max(rs.borderTopWidth, rs.borderLeftWidth), Mathf.Max(rs.borderBottomWidth, rs.borderRightWidth));
            bool border = bw >= 0.9f && Mathf.Max(rs.borderTopColor.a, rs.borderLeftColor.a) > 0.15f;
            if (e is TextElement) return border; // rótulo com caixa (ex.: "PARTY ATIVA 5/5") vira selo
            return border || rs.backgroundColor.a >= 0.55f;
        }

        private static Color CurrentBorder(VisualElement e)
        {
            if (e.style.borderTopColor.keyword == StyleKeyword.Undefined) return e.style.borderTopColor.value;
            if (e.style.borderLeftColor.keyword == StyleKeyword.Undefined) return e.style.borderLeftColor.value;
            var rs = e.resolvedStyle;
            return rs.borderTopColor.a >= rs.borderLeftColor.a ? rs.borderTopColor : rs.borderLeftColor;
        }

        private static bool HasInlineBackgroundImage(VisualElement e)
        {
            var bi = e.style.backgroundImage;
            if (bi.keyword != StyleKeyword.Undefined) return false;
            var v = bi.value;
            return v.texture != null || v.sprite != null || v.renderTexture != null || v.vectorImage != null;
        }

        private static float Luma(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        private static float Saturation(Color c)
        {
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return mx <= 0.001f ? 0f : (mx - mn) / mx;
        }

        /// <summary>Cor de destaque a partir de uma cor de fundo/borda da tela original.</summary>
        public static Color AccentFrom(Color c, Color fallback)
        {
            if (c.a < 0.1f || Saturation(c) < 0.28f || Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 0.18f) return fallback;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Clamp(s, 0.55f, 0.85f), Mathf.Clamp(v, 0.72f, 0.86f));
        }

        /// <summary>Classifica um botão: superfície + cor (público para testes).</summary>
        public static CosmicSurface ClassifyButton(VisualElement b, Color bg, out Color accent)
        {
            if (b.ClassListContains("pd-btn-gold") || b.ClassListContains("pd-btn-primary")) { accent = CosmicTheme.Gold; return CosmicSurface.Energy; }
            if (b.ClassListContains("pd-btn-danger")) { accent = CosmicTheme.Life; return CosmicSurface.Energy; }
            if (b.ClassListContains("pd-btn-sapphire")) { accent = CosmicTheme.Mana; return CosmicSurface.Energy; }
            if (bg.a >= 0.5f && Saturation(bg) >= 0.35f && Mathf.Max(bg.r, Mathf.Max(bg.g, bg.b)) >= 0.45f)
            {
                Color.RGBToHSV(bg, out float h, out _, out _);
                float deg = h * 360f;
                if (deg >= 25f && deg < 70f) accent = CosmicTheme.Gold;
                else if (deg < 25f || deg >= 330f) accent = CosmicTheme.Life;
                else if (deg >= 70f && deg < 170f) accent = CosmicTheme.Hex(0x3DFFA8);
                else if (deg >= 170f && deg < 250f) accent = CosmicTheme.Cyan;
                else accent = CosmicTheme.Magenta;
                return CosmicSurface.Energy;
            }
            accent = CosmicTheme.Cyan;
            return CosmicSurface.Badge;
        }

        private static Color CurrentBackground(VisualElement e)
        {
            var bg = e.style.backgroundColor;
            if (bg.keyword == StyleKeyword.Undefined) return bg.value;
            return e.resolvedStyle.backgroundColor;
        }

        private static void SkinButton(Button b, RootState state)
        {
            var l = b.layout;
            if (l.width < 18f || l.height < 14f) return;
            var surf = ClassifyButton(b, CurrentBackground(b), out var accent);
            var skin = CosmicSkin.Attach(b, surf, accent);
            skin.Chamfer = surf == CosmicSurface.Energy ? CosmicTheme.ChamferButton : 7f;
            skin.GlowPad = surf == CosmicSurface.Energy ? 8f : 4.5f;
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 0;
            if (surf == CosmicSurface.Energy && Luma(accent) > 0.55f)
            {
                Color curCol = b.style.color.keyword != StyleKeyword.Undefined ? b.style.color.value : b.resolvedStyle.color;
                if (Luma(curCol) > 0.52f)
                    b.style.color = CosmicTheme.TextOnGold; // texto claro sobre ouro/amarelo ficaria ilegível
                var childLabels = b.Query<Label>().ToList();
                for (int ci = 0; ci < childLabels.Count; ci++)
                {
                    var cl = childLabels[ci];
                    Color lc = cl.style.color.keyword != StyleKeyword.Undefined ? cl.style.color.value : cl.resolvedStyle.color;
                    if (Luma(lc) > 0.52f)
                        cl.style.color = CosmicTheme.TextOnGold;
                }
            }
            CosmicUi.AddHoverAura(b, pressScale: true);
            state.Skinned.Add(b);
        }

        private static void SkinBox(VisualElement e, VisualElement root, RootState state)
        {
            var l = e.layout;
            if (l.width < 20f || l.height < 14f) return;
            var rootL = root.layout;
            if (!float.IsNaN(rootL.width) && l.width >= rootL.width * 0.9f && l.height >= rootL.height * 0.8f) return; // fundo/backdrop de tela cheia
            Color bg = CurrentBackground(e);
            Color border = CurrentBorder(e);
            float bw = Mathf.Max(e.resolvedStyle.borderTopWidth, e.resolvedStyle.borderLeftWidth);
            bool bordered = bw >= 0.9f && border.a > 0.15f;
            bool hasPanelAncestor = false;
            for (var p = e.parent; p != null && p != root.parent; p = p.parent)
            {
                var ps = CosmicSkin.Get(p);
                if (ps != null && ps.Surface == CosmicSurface.Panel) { hasPanelAncestor = true; break; }
            }

            CosmicSkin skin;
            if (!hasPanelAncestor && l.width >= 220f && l.height >= 120f && Luma(bg) < 0.35f)
            {
                skin = CosmicSkin.Attach(e, CosmicSurface.Panel, AccentFrom(border, CosmicTheme.Cyan));
            }
            else if (bordered || (bg.a >= 0.45f && Luma(bg) >= 0.35f))
            {
                Color src = bordered ? border : bg;
                skin = CosmicSkin.Attach(e, CosmicSurface.Badge, AccentFrom(src, CosmicTheme.Cyan));
                skin.Chamfer = Mathf.Min(10f, Mathf.Min(l.width, l.height) * 0.3f);
                skin.GlowPad = l.height < 40f ? 4f : 6f;
            }
            else
            {
                // Caixa escura sem borda dentro de um painel: nada de retângulo chapado — vira vidro "facetado"
                // (cantos assimétricos 10/3, padrão das peças neon) e mais translúcido, deixando o fundo profundo aparecer.
                e.AddToClassList(SoftClass);
                e.style.borderTopLeftRadius = 10; e.style.borderBottomRightRadius = 10;
                e.style.borderTopRightRadius = 3; e.style.borderBottomLeftRadius = 3;
                bg.a = Mathf.Min(bg.a, 0.45f);
                e.style.backgroundColor = bg;
                return;
            }
            state.Skinned.Add(e);
        }

        private static void SkinImagePanel(VisualElement e, VisualElement root, RootState state)
        {
            var l = e.layout;
            if (l.width < 300f || l.height < 160f) return;
            var rootL = root.layout;
            if (!float.IsNaN(rootL.width) && l.width >= rootL.width * 0.9f && l.height >= rootL.height * 0.8f) return;
            for (var p = e.parent; p != null && p != root.parent; p = p.parent)
            {
                var ps = CosmicSkin.Get(p);
                if (ps != null && ps.Surface == CosmicSurface.Panel) return;
            }
            Color border = e.style.borderTopColor.keyword == StyleKeyword.Undefined ? e.style.borderTopColor.value : new Color(0, 0, 0, 0);
            var skin = CosmicSkin.Attach(e, CosmicSurface.Panel, AccentFrom(border, CosmicTheme.Cyan));
            skin.FrameOnly = true;
            skin.Chamfer = 8f;      // canto da arte arredondado em 10 fica por baixo do chanfro 8 + traço/aura
            skin.GlowPad = 9f;
            e.style.borderTopLeftRadius = 10; e.style.borderBottomRightRadius = 10;
            e.style.borderTopRightRadius = 10; e.style.borderBottomLeftRadius = 10;
            state.Skinned.Add(e);
        }

        /// <summary>Telas que repintam o fundo inline depois (aba ativa, seleção): recolore e tira a caixa de novo.</summary>
        private static void Resync(VisualElement root, RootState state)
        {
            if (root.panel == null || root.resolvedStyle.display == DisplayStyle.None) return;
            for (int i = state.Skinned.Count - 1; i >= 0; i--)
            {
                var e = state.Skinned[i];
                if (e == null || e.panel == null) { state.Skinned.RemoveAt(i); continue; }
                var bg = e.style.backgroundColor;
                if (bg.keyword == StyleKeyword.Undefined && bg.value.a > 0.02f)
                {
                    var skin = CosmicSkin.Get(e);
                    if (skin != null)
                    {
                        if (e is Button) { ClassifyButton(e, bg.value, out var acc); skin.Accent = acc; }
                        else skin.Accent = AccentFrom(bg.value, skin.Accent);
                    }
                    CosmicSkin.StripFlatBox(e);
                }
            }
            // Elementos criados depois (listas reconstruídas) também entram no tema.
            var all = root.Query<VisualElement>().ToList();
            for (int i = 0; i < all.Count; i++)
                if (all[i] != root && CosmicSkin.Get(all[i]) == null) Visit(all[i], root, state);
        }
    }
}
