using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Trilho direito do HUD (espaço lógico 1920×1080, mesmo scaler/match 0,5 do HUD):
    /// - minimapa holográfico ampliado no topo-direita (com botão Star Trek e Câmera ao lado esquerdo);
    /// - rastreador cósmico AAA de Missões / Crônicas de ANU logo abaixo do minimapa;
    /// - medalhão de Ataque Automático e dock de itens/consumíveis com aba » / « no canto inferior-direito.
    /// Escala de espaçamento 8/12/16. Tudo dimensionado com folga limpa e zero sobreposição.
    /// Também gera os sprites procedurais do visual cósmico (vidro escuro + aro neon fino),
    /// sem depender de arte nova nem do kit de molduras de outro branch.
    /// </summary>
    public static class HudRightRailStyle
    {
        // ===== Escala de espaçamento =====
        /// <summary>
        /// Com a sidebar do inventário aberta (recuo à direita) o trilho iria parar em cima do modal do baú
        /// e da skill bar: minimapa, rastreador de missões e dock somem (atalhos seguem ativos),
        /// como no Diablo IV.
        /// </summary>
        public static bool YieldsToSidebar(float rightInset) => rightInset > 0.5f;

        public const float PadS = 8f;
        public const float PadM = 12f;
        public const float PadL = 16f;

        // ===== Topo-direita: espaço do toggle Atalhos (não é nosso) =====
        public const float TopToggleTop = 16f;
        public const float TopToggleHeight = 44f;
        public const float RightMargin = PadL;

        // ===== Minimapa ampliado (colado no topo da página, +60% área útil de mapa) =====
        public const float MinimapWellSize = 320f;                                                       // 232 -> 320 (+38% largura útil)
        public const float MinimapWellHeight = 326f;                                                     // 268 -> 326 (base em 380, folga limpa acima das Missões)
        public const float MinimapHeaderHeight = 22f;
        public const float MinimapWidth = PadS + MinimapWellSize + PadS;                                 // 336 (antes 248)
        public const float MinimapHeight = PadS + MinimapHeaderHeight + PadS + MinimapWellHeight + PadS; // 372 (antes 312)
        public const float MinimapTop = PadS;                                                            // 8 (topo da página, sem vão morto)
        public const float BeamButtonSize = 48f;                                                         // botão compacto ao lado esquerdo do minimapa
        public const float BeamButtonGap = 8f;                                                           // folga entre o botão e a borda do minimapa
        public const string BeamToShipIconResource = "Textures/UI/Hud/icon_beam_to_ship";
        public const string GoldenCrystalIconResource = "Textures/UI/Hud/icon_minimap_golden_crystal";

        // ===== Botão AAA de Modo de Câmera (ao lado esquerdo do minimapa, logo abaixo do BeamToShip) =====
        public const float CameraToggleGapFromMinimap = BeamButtonGap + 6f;                              // 14 (pílula CAM AUTO/LIVRE fica 8 px livre do minimapa)
        public const float CameraToggleRightOffset = RightMargin + MinimapWidth + CameraToggleGapFromMinimap; // 366
        public const float CameraToggleTop = MinimapTop + 2f + BeamButtonSize + 14f;                     // 72 (14 px abaixo do BeamToShip 10..58)

        // ===== Rastreador Cósmico AAA de Missões / Crônicas de ANU (logo abaixo do minimapa) =====
        public const float QuestRailGapFromMinimap = PadS;                                               // 8 px abaixo do minimapa (base 380 -> topo 388)
        public const float QuestRailTop = MinimapTop + MinimapHeight + QuestRailGapFromMinimap;          // 388
        public const float QuestRailWidth = MinimapWidth;                                                // 336 (alinhado 1:1 com o minimapa ampliado)
        public const float QuestRailCollapsedHeight = 52f;                                               // faixa AAA recolhida (título + status + [J] + ▸)
        public const float QuestRailMinHeight = 148f;                                                    // altura mínima expandida
        public const float QuestRailMaxHeight = 216f;                                                    // 388 + 216 = 604 -> 14 px livre acima do AutoAttack (618) e 108 px acima do Dock (712)

        // ===== Constantes legadas de layout do feed de loot (mantidas apenas para compatibilidade de testes/modelos) =====
        public const float LootTop = MinimapTop + MinimapHeight + PadL;                                  // 396
        public const float LootWidth = 480f;
        public const float LootTabHeight = 34f;

        // ===== Dock de itens =====
        public const float DockSlotSize = HudUiKit.ActionSlotSize;     // 58
        public const int DockSlotCount = 4;
        public const float DockTitleHeight = 16f;
        public const float DockBagHeight = 40f;
        public const float DockTabWidth = 20f;
        public const float DockTabHeight = 56f;
        public const float DockBottom = 24f;
        public const float DockWidth = PadS + DockSlotSize + PadS;                                     // 74
        public const float DockHeight = PadS + DockTitleHeight + PadS
                                        + DockSlotCount * DockSlotSize + (DockSlotCount - 1) * PadS
                                        + PadS + DockBagHeight + PadS;                                   // 344

        // ===== Paleta cósmica (UI_STYLE_PLAN §5: neon do trilho direito = tokens únicos do tema) =====
        public static readonly Color NeonCyan = CosmicTheme.Cyan;     // #36E0FF
        public static readonly Color NeonViolet = CosmicTheme.Violet; // #8A5CFF
        public static readonly Color GlassTop = new Color(0.035f, 0.050f, 0.105f, 0.86f);
        public static readonly Color GlassBottom = new Color(0.016f, 0.024f, 0.062f, 0.90f);
        public static readonly Color TextBright = CosmicTheme.TextTitle; // #EAF7FF
        public static readonly Color TextMuted = new Color(0.62f, 0.72f, 0.84f, 0.95f);

        public struct RailRect
        {
            public float Left, Top, Width, Height;
            public float Right => Left + Width;
            public float Bottom => Top + Height;
            public bool Overlaps(RailRect o) => Left < o.Right && Right > o.Left && Top < o.Bottom && Bottom > o.Top;
        }

        /// <summary>Retângulos em coordenadas lógicas com Y para baixo a partir do topo.</summary>
        public static RailRect TopToggleRect(float logicalW, float rightInset) =>
            new RailRect { Left = logicalW - RightMargin - rightInset - TopToggleHeight, Top = TopToggleTop, Width = TopToggleHeight, Height = TopToggleHeight };

        public static RailRect MinimapRect(float logicalW, float rightInset) =>
            new RailRect { Left = logicalW - RightMargin - rightInset - MinimapWidth, Top = MinimapTop, Width = MinimapWidth, Height = MinimapHeight };

        public static RailRect BeamButtonRect(float logicalW, float rightInset) =>
            new RailRect
            {
                Left = logicalW - RightMargin - rightInset - MinimapWidth - BeamButtonGap - BeamButtonSize,
                Top = MinimapTop + 2f,
                Width = BeamButtonSize,
                Height = BeamButtonSize
            };

        public static RailRect CameraToggleRect(float logicalW, float rightInset)
        {
            float sz = HudCameraModeToggleButton.Size;
            return new RailRect
            {
                Left = logicalW - CameraToggleRightOffset - rightInset - sz,
                Top = CameraToggleTop,
                Width = sz,
                Height = sz
            };
        }

        /// <summary>Retângulo do Rastreador Cósmico AAA de Missões abaixo do minimapa (limitado acima do botão AutoAttack/Dock).</summary>
        public static RailRect QuestTrackerRailRect(float logicalW, float logicalH, float rightInset, bool expanded = true)
        {
            float reservedBottom = DockBottom + DockHeight + PlanetDiscover.Presentation.AutoAttackToggleButton.ReservedHeight;
            float maxAvailable = Mathf.Max(QuestRailCollapsedHeight, logicalH - reservedBottom - QuestRailTop);
            float h = expanded ? Mathf.Min(QuestRailMaxHeight, maxAvailable) : QuestRailCollapsedHeight;
            return new RailRect
            {
                Left = logicalW - RightMargin - rightInset - QuestRailWidth,
                Top = QuestRailTop,
                Width = QuestRailWidth,
                Height = h
            };
        }

        public static RailRect AutoAttackRect(float logicalW, float logicalH, float rightInset)
        {
            float sz = PlanetDiscover.Presentation.AutoAttackToggleButton.Size;
            float cx = RightMargin + rightInset + Mathf.Max(DockWidth, sz) * 0.5f;
            float bottomFromScreenBottom = DockBottom + DockHeight + PlanetDiscover.Presentation.AutoAttackToggleButton.GapAboveDock + 6f;
            return new RailRect
            {
                Left = logicalW - cx - sz * 0.5f,
                Top = logicalH - bottomFromScreenBottom - sz,
                Width = sz,
                Height = sz
            };
        }

        public static RailRect LootRect(float logicalW, float rightInset, int maxRows) =>
            new RailRect
            {
                Left = logicalW - RightMargin - rightInset - LootWidth,
                Top = LootTop,
                Width = LootWidth,
                Height = LootTabHeight + PadS + maxRows * LootFeedLayout.RowHeight + Mathf.Max(0, maxRows - 1) * LootFeedLayout.RowGap
            };

        public static RailRect DockRect(float logicalW, float logicalH, float rightInset) =>
            new RailRect
            {
                Left = logicalW - RightMargin - rightInset - DockWidth - DockTabWidth,
                Top = logicalH - DockBottom - DockHeight,
                Width = DockWidth + DockTabWidth,
                Height = DockHeight
            };

        // ===== Sprites procedurais (cache) =====
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Painel de vidro escuro com aro neon ciano fino, linha interna violeta e halo suave (9-slice).</summary>
        public static Sprite GlassPanel => Rounded("glass", 64, 10f, 6f, 1.3f, GlassTop, GlassBottom, NeonCyan, new Color(NeonCyan.r, NeonCyan.g, NeonCyan.b, 0.30f), new Color(NeonViolet.r, NeonViolet.g, NeonViolet.b, 0.38f));
        /// <summary>Poço do slot: vidro mais fechado, aro ciano discreto.</summary>
        public static Sprite SlotWell => Rounded("slot", 48, 6f, 3f, 1f, new Color(0.03f, 0.05f, 0.10f, 0.92f), new Color(0.015f, 0.02f, 0.05f, 0.95f), new Color(0.44f, 0.82f, 1f, 0.70f), new Color(0.36f, 0.90f, 1f, 0.16f), new Color(0, 0, 0, 0));
        /// <summary>Keycap/chip: pastilha escura com aro ciano.</summary>
        public static Sprite Chip => Rounded("chip", 32, 4f, 0f, 1f, new Color(0.02f, 0.03f, 0.07f, 0.92f), new Color(0.01f, 0.015f, 0.04f, 0.95f), new Color(0.52f, 0.90f, 1f, 0.90f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0));
        /// <summary>Contorno neon sem preenchimento (moldura interna do poço do mapa).</summary>
        public static Sprite RimOnly => Rounded("rim", 48, 6f, 0f, 1f, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0.40f, 0.86f, 1f, 0.55f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0));
        /// <summary>Halo branco (tingido pela Image) para o pulso do aro.</summary>
        public static Sprite GlowRim => Rounded("glowrim", 64, 10f, 6f, 1.6f, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Color.white, new Color(1f, 1f, 1f, 0.55f), new Color(0, 0, 0, 0));
        /// <summary>Pílula escura com aro dourado solar para o cabeçalho do Norte de Missão no minimapa.</summary>
        public static Sprite MissionPill => Rounded(
            "mission_pill", 48, 5f, 2f, 1.15f,
            new Color(0.11f, 0.085f, 0.025f, 0.90f),
            new Color(0.045f, 0.032f, 0.012f, 0.94f),
            CosmicTheme.Gold,
            new Color(1f, 0.78f, 0.25f, 0.35f),
            new Color(0, 0, 0, 0));

        public static Sprite Rounded(string key, int size, float radius, float glow, float rim,
            Color fillTop, Color fillBottom, Color rimColor, Color glowColor, Color innerLine)
        {
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_Rail_" + key
            };
            var px = new Color[size * size];
            float half = size * 0.5f;
            float boxHalf = half - glow;            // meia-largura do retângulo arredondado
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f - half, fy = y + 0.5f - half;
                    float d = RoundedBoxSdf(fx, fy, boxHalf, boxHalf, radius); // <0 dentro
                    Color c = new Color(0, 0, 0, 0);
                    if (d < 0f)
                    {
                        float t = Mathf.Clamp01((fy + boxHalf) / (2f * boxHalf)); // 0 base, 1 topo
                        c = Color.Lerp(fillBottom, fillTop, t);
                        // linha interna (2,5 px para dentro)
                        if (innerLine.a > 0f)
                        {
                            float li = 1f - Mathf.Clamp01(Mathf.Abs(d + 3.0f) - 0.35f);
                            if (li > 0f) c = Over(c, new Color(innerLine.r, innerLine.g, innerLine.b, innerLine.a * li));
                        }
                    }
                    else if (glow > 0f && glowColor.a > 0f)
                    {
                        float g = Mathf.Exp(-d * 2.6f / Mathf.Max(0.5f, glow)) * glowColor.a;
                        c = new Color(glowColor.r, glowColor.g, glowColor.b, g);
                    }
                    // aro (antialias)
                    float r = 1f - Mathf.Clamp01(Mathf.Abs(d + rim * 0.5f) - rim * 0.5f);
                    if (r > 0f) c = Over(c, new Color(rimColor.r, rimColor.g, rimColor.b, rimColor.a * r));
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            float b = Mathf.Min(half - 1f, glow + radius + 2f);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
            sp.name = tex.name;
            Cache[key] = sp;
            return sp;
        }

        public static float RoundedBoxSdf(float px, float py, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(px) - (hx - r);
            float qy = Mathf.Abs(py) - (hy - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static Color Over(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 1e-5f) return new Color(0, 0, 0, 0);
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / a,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / a,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / a,
                a);
        }

        /// <summary>Seta do herói: ponta com entalhe, núcleo branco e halo ciano.</summary>
        public static Sprite PlayerArrow
        {
            get
            {
                if (Cache.TryGetValue("arrow", out var s) && s != null) return s;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "PD_Rail_arrow" };
                var px = new Color[n * n];
                Vector2 tip = new Vector2(32f, 58f), l = new Vector2(12f, 8f), r = new Vector2(52f, 8f), notch = new Vector2(32f, 20f);
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(SdTri(p, tip, l, notch), SdTri(p, tip, notch, r));
                    Color c = new Color(0, 0, 0, 0);
                    if (d <= 0f)
                    {
                        float edge = Mathf.Clamp01(-d / 2.2f);
                        c = Color.Lerp(NeonCyan, Color.white, edge);
                        c.a = 1f;
                    }
                    else
                    {
                        float aa = 1f - Mathf.Clamp01(d);
                        float g = Mathf.Exp(-d / 3.2f) * 0.75f;
                        c = new Color(NeonCyan.r, NeonCyan.g, NeonCyan.b, Mathf.Max(aa, g));
                    }
                    px[y * n + x] = c;
                }
                tex.SetPixels(px);
                tex.Apply(false, true);
                s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                Cache["arrow"] = s;
                return s;
            }
        }

        /// <summary>Ponto com halo suave (marcadores), branco para tingir — borda 100% transparente (zero caixa quadrada).</summary>
        public static Sprite GlowDot
        {
            get
            {
                if (Cache.TryGetValue("dot", out var s) && s != null) return s;
                const int n = 48;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "PD_Rail_dot" };
                var px = new Color[n * n];
                float c0 = n * 0.5f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c0, c0));
                    float core = Mathf.Clamp01((8.5f - r) / 2.2f);
                    float halo = r > 7.5f ? Mathf.Exp(-(r - 7.5f) / 3.4f) * 0.45f : 0.45f;
                    float edgeFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c0 - 2.0f - r) / 6.5f));
                    float a = Mathf.Clamp01(Mathf.Max(core, halo) * edgeFade);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px);
                tex.Apply(false, true);
                s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                Cache["dot"] = s;
                return s;
            }
        }

        /// <summary>Losango com halo suave (baús / chefe / objetivo), branco para tingir — borda 100% transparente.</summary>
        public static Sprite GlowDiamond
        {
            get
            {
                if (Cache.TryGetValue("diamond", out var s) && s != null) return s;
                const int n = 48;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "PD_Rail_diamond" };
                var px = new Color[n * n];
                float c0 = n * 0.5f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c0, c0));
                    float d = Mathf.Abs(x + 0.5f - c0) + Mathf.Abs(y + 0.5f - c0) - 10.5f;
                    float raw = d <= 0f ? 1f : Mathf.Max(1f - Mathf.Clamp01(d / 1.4f), Mathf.Exp(-d / 3.2f) * 0.48f);
                    float edgeFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c0 - 2.0f - r) / 6.5f));
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(raw * edgeFade));
                }
                tex.SetPixels(px);
                tex.Apply(false, true);
                s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                Cache["diamond"] = s;
                return s;
            }
        }

        /// <summary>Seta dourada solar do Norte de Missão (aponta para +Y, núcleo claro + halo âmbar).</summary>
        public static Sprite MissionArrow
        {
            get
            {
                if (Cache.TryGetValue("mission_arrow", out var s) && s != null) return s;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "PD_Rail_mission_arrow"
                };
                var px = new Color[n * n];
                Color gold = CosmicTheme.Gold;
                Color core = new Color(1f, 0.98f, 0.86f, 1f);
                Color halo = new Color(1f, 0.68f, 0.14f, 1f);
                Vector2 tip = new Vector2(32f, 60f), l = new Vector2(10f, 10f), r = new Vector2(54f, 10f), notch = new Vector2(32f, 23f);
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(SdTri(p, tip, l, notch), SdTri(p, tip, notch, r));
                    Color c;
                    if (d <= 0f)
                    {
                        float edge = Mathf.Clamp01(-d / 3.2f);
                        c = Color.Lerp(gold, core, edge);
                        c.a = 1f;
                    }
                    else
                    {
                        float aa = 1f - Mathf.Clamp01(d);
                        float g = Mathf.Exp(-d / 4.2f) * 0.88f;
                        c = new Color(halo.r, halo.g, halo.b, Mathf.Max(aa, g));
                    }
                    px[y * n + x] = c;
                }
                tex.SetPixels(px);
                tex.Apply(false, true);
                s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                Cache["mission_arrow"] = s;
                return s;
            }
        }

        /// <summary>Anel luminoso oco (radar pulsante ao redor do marcador de missão), branco para tingir — borda 100% limpa sem recorte quadrado.</summary>
        public static Sprite GlowRing
        {
            get
            {
                if (Cache.TryGetValue("ring", out var s) && s != null) return s;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "PD_Rail_ring"
                };
                var px = new Color[n * n];
                float c0 = n * 0.5f;
                float ringR = 19.5f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c0, c0));
                    float d = Mathf.Abs(r - ringR);
                    float core = 1f - Mathf.Clamp01((d - 1.15f) / 1.35f);
                    float glow = Mathf.Exp(-d / 2.6f) * 0.48f;
                    // Máscara radial suave que zera 100% o alpha antes da borda da textura (elimina o quadrado recortado!)
                    float outerMask = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c0 - 2.0f - r) / 7.5f));
                    float a = Mathf.Clamp01(Mathf.Max(core, glow) * outerMask);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px);
                tex.Apply(false, true);
                s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                Cache["ring"] = s;
                return s;
            }
        }

        private static float SdTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            // distância com sinal aproximada (negativa dentro), em px
            float d1 = EdgeDist(p, a, b), d2 = EdgeDist(p, b, c), d3 = EdgeDist(p, c, a);
            bool inside = (Cross(b - a, p - a) <= 0f) == (Cross(c - b, p - b) <= 0f) && (Cross(c - b, p - b) <= 0f) == (Cross(a - c, p - c) <= 0f);
            float m = Mathf.Min(d1, Mathf.Min(d2, d3));
            return inside ? -m : m;
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        private static float EdgeDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        // ===== Fábricas uGUI =====
        public static Image AddImage(Transform parent, string name, Sprite sprite, Color color, bool sliced = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static RectTransform Place(Component c, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(Component c, float inset = 0f)
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static Text AddText(Transform parent, string name, Font font, string text, int size, Color color, TextAnchor align, FontStyle style = FontStyle.Bold)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font != null ? font : PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        /// <summary>Keycap neon (chip escuro + letra ciano clara).</summary>
        public static Text AddKeycap(Transform parent, string name, Font font, string key, Vector2 anchor, Vector2 pos, float height = 16f)
        {
            float w = Mathf.Max(height, 7f * Mathf.Max(1, key.Length) + 8f);
            var chip = AddImage(parent, name, Chip, Color.white);
            Place(chip, anchor, anchor, anchor, pos, new Vector2(w, height));
            var t = AddText(chip.transform, "Key", font, key, Mathf.RoundToInt(height * 0.68f), new Color(0.80f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter);
            Stretch(t);
            return t;
        }

        /// <summary>
        /// Ícone AAA de silhueta humana sendo desmaterializada em feixes verticais estilo Star Trek
        /// (carrega Textures/UI/Hud/icon_beam_to_ship.png; gera fallback procedural nítido caso indisponível).
        /// </summary>
        public static Sprite BeamToShipIcon
        {
            get
            {
                const string key = "beam_to_ship_icon";
                if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

                var tex = Resources.Load<Texture2D>(BeamToShipIconResource);
                if (tex != null)
                {
                    var loaded = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    loaded.name = "PD_Rail_BeamToShipIcon";
                    Cache[key] = loaded;
                    return loaded;
                }

                // Fallback procedural: silhueta humana em ciano neon + feixes verticais + pernas desmaterializando
                const int n = 64;
                var proc = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "PD_Rail_BeamToShipIcon_Proc"
                };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                {
                    float ny = (y + 0.5f) / n; // 0 base, 1 topo
                    for (int x = 0; x < n; x++)
                    {
                        float nx = ((x + 0.5f) / n) * 2f - 1f; // -1..1
                        float ax = Mathf.Abs(nx);
                        // Silhueta humana: cabeça + tronco + braços + pernas
                        float dHead = Vector2.Distance(new Vector2(nx, (ny - 0.78f) * 1.15f), Vector2.zero) - 0.135f;
                        bool inTorso = ny >= 0.42f && ny <= 0.66f && ax <= Mathf.Lerp(0.17f, 0.27f, (ny - 0.42f) / 0.24f);
                        bool inArms = ny >= 0.38f && ny <= 0.62f && ax >= 0.20f && ax <= 0.34f;
                        bool inLegs = ny >= 0.10f && ny < 0.43f && ax >= 0.035f && ax <= 0.17f;
                        bool inBody = dHead <= 0f || inTorso || inArms || inLegs;

                        float alpha = 0f;
                        if (inBody)
                        {
                            // Desmaterialização estilo Star Trek da cintura para baixo (faixas + partículas)
                            if (ny < 0.46f)
                            {
                                float dissolve = Mathf.Clamp01((ny - 0.08f) / 0.38f);
                                float hash = Mathf.Abs(Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f) % 1f;
                                bool scanGap = (y % 3 == 0) && ny < 0.32f;
                                if (!scanGap && hash < dissolve * 1.15f)
                                    alpha = Mathf.Lerp(0.45f, 1f, dissolve);
                            }
                            else
                            {
                                alpha = 0.95f;
                            }
                        }

                        // Feixes verticais quânticos atravessando a silhueta
                        float beamX = Mathf.Exp(-Mathf.Pow(ax / 0.42f, 2f));
                        float streak = (x % 5 == 0 || x % 7 == 2) ? 0.34f : 0.08f;
                        float beam = beamX * streak * (1f - Mathf.Abs(ny - 0.50f) * 1.35f);
                        float totalA = Mathf.Clamp01(Mathf.Max(alpha, beam));
                        Color col = Color.Lerp(NeonCyan, Color.white, alpha > 0.7f ? 0.45f : 0.15f);
                        px[y * n + x] = new Color(col.r, col.g, col.b, totalA);
                    }
                }
                proc.SetPixels(px);
                proc.Apply(false, true);
                var sp = Sprite.Create(proc, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                sp.name = proc.name;
                Cache[key] = sp;
                return sp;
            }
        }

        /// <summary>
        /// Ícone PNG real de cristal dourado facetado para marcar o Coletor Dourado (Jackpot) no minimapa
        /// (carrega Textures/UI/Hud/icon_minimap_golden_crystal.png; gera fallback hexagonal dourado caso indisponível).
        /// </summary>
        public static Sprite GoldenCrystalIcon
        {
            get
            {
                const string key = "golden_crystal_icon";
                if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

                var tex = Resources.Load<Texture2D>(GoldenCrystalIconResource);
                if (tex != null)
                {
                    var loaded = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    loaded.name = "PD_Rail_GoldenCrystalIcon";
                    Cache[key] = loaded;
                    return loaded;
                }

                // Fallback procedural nítido: cristal hexagonal vertical dourado com contorno escuro
                const int n = 64;
                var proc = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "PD_Rail_GoldenCrystalIcon_Proc"
                };
                var px = new Color[n * n];
                Color darkRim = new Color(0.28f, 0.14f, 0.02f, 1f);
                Color deepGold = new Color(0.95f, 0.62f, 0.10f, 1f);
                Color brightGold = new Color(1f, 0.88f, 0.34f, 1f);
                Color coreWhite = new Color(1f, 0.99f, 0.82f, 1f);
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float nx = ((x + 0.5f) / n - 0.5f) * 2f;
                    float ny = ((y + 0.5f) / n - 0.5f) * 2f;
                    float ax = Mathf.Abs(nx);
                    float ay = Mathf.Abs(ny);
                    // Hexágono alongado: ponta em y=±0.86, ombros em y=±0.42 e x=±0.42
                    float dSide = ax - 0.42f;
                    float dTip = (ax / 0.42f) * 0.44f + (ay - 0.42f) - 0.44f;
                    float d = ay <= 0.42f ? dSide : Mathf.Max(dSide, dTip);
                    if (d <= 0.06f)
                    {
                        float alpha = d <= 0f ? 1f : Mathf.Clamp01(1f - d / 0.06f);
                        Color col;
                        if (d > -0.055f)
                            col = darkRim;
                        else
                        {
                            float centerGlow = Mathf.Clamp01(1f - (ax * 1.4f + ay * 0.95f));
                            float facet = (nx < 0f ? 0.16f : -0.08f) + (ny > 0f ? 0.12f : -0.10f);
                            col = Color.Lerp(deepGold, brightGold, Mathf.Clamp01(centerGlow + facet));
                            if (centerGlow > 0.52f)
                                col = Color.Lerp(col, coreWhite, (centerGlow - 0.52f) * 1.9f);
                        }
                        col.a = alpha;
                        px[y * n + x] = col;
                    }
                    else
                    {
                        px[y * n + x] = new Color(0f, 0f, 0f, 0f);
                    }
                }
                proc.SetPixels(px);
                proc.Apply(false, true);
                var sp = Sprite.Create(proc, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                sp.name = proc.name;
                Cache[key] = sp;
                return sp;
            }
        }
    }
}
