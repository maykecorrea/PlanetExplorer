using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Paleta cromática reativa, catálogo dos 94 sprites reais do Santuário das Gemas
    /// e motor de efeitos neon AAA (condutos 45°, atmosfera viva, glint especular e VFX
    /// dos modais cinematográficos de Sucesso/Falha de fusão).
    /// </summary>
    public static class GemSanctuaryArt
    {
        public const string ResourceFolder = "Textures/UI/GemSanctuary/";

        // --- Palco 16:9 ---
        public const string TexAltarBg            = "altar_clean_bg";

        // --- Molduras 9-Slice ---
        public const string TexFramePanelVertical = "frame_panel_vertical";
        public const string TexFrameTopPlaque     = "frame_top_plaque";
        public const string TexFrameVault4Slots   = "frame_vault_4slots";
        public const string TexFrameBannerHoriz   = "frame_banner_horiz";
        public const string TexFrameEquipCard     = "frame_equip_card";

        // --- Botões & Pills ---
        public const string TexBtnGoldCta         = "btn_gold_cta";
        public const string TexBtnGoldTab         = "btn_gold_tab";
        public const string TexBtnDarkTab         = "btn_dark_tab";
        public const string TexBtnDropdown        = "btn_dropdown";
        public const string TexPillGreenNeon      = "pill_green_neon";
        public const string TexPillDark           = "pill_dark";

        // --- Sockets Hexagonais & Ícones de Equipamento ---
        public const string TexHexSocketGold      = "hex_socket_gold";
        public const string TexHexSocketIron      = "hex_socket_iron";
        public const string TexIconEquipArmor     = "icon_equip_armor";
        public const string TexIconEquipNecklace  = "icon_equip_necklace";
        public const string TexIconEquipRing      = "icon_equip_ring";

        // --- Manômetro Analógico de Bronze (3 peças) ---
        public const string TexGaugeHousing       = "gauge_housing";
        public const string TexGaugeArc           = "gauge_arc";
        public const string TexGaugeNeedle        = "gauge_needle";

        // --- 8 Ícones de Moedas & Oficina ---
        public const string TexIconSob            = "icon_sob";
        public const string TexIconStardust       = "icon_stardust";
        public const string TexIconMetal          = "icon_metal";
        public const string TexIconMineral        = "icon_mineral";
        public const string TexIconTabForge       = "icon_tab_forge";
        public const string TexIconTabGems        = "icon_tab_gems";
        public const string TexIconTabDismantle   = "icon_tab_dismantle";
        public const string TexIconReactorEmblem  = "icon_reactor_emblem";

        // --- 6 Gemas Mestras & Núcleo Rubi ---
        public const string TexGemMasterRubi      = "gem_master_rubi";
        public const string TexGemMasterSafira    = "gem_master_safira";
        public const string TexGemMasterEsmeralda = "gem_master_esmeralda";
        public const string TexGemMasterDiamante  = "gem_master_diamante";
        public const string TexGemMasterAmetista  = "gem_master_ametista";
        public const string TexGemMasterOpala     = "gem_master_opala";
        public const string TexGemCoreRubi        = "gem_core_rubi";

        // --- Condutos, Flares & Auras Hexagonais ---
        public const string TexConduitStraight    = "aether_conduit_straight";
        public const string TexConduitZigzag      = "aether_conduit_zigzag";
        public const string TexBeamThin           = "aether_beam_thin";
        public const string TexSegmentShort       = "aether_segment_short";
        public const string TexSegmentThin        = "aether_segment_thin";
        public const string TexElbow90            = "aether_elbow_90";
        public const string TexElbow90Alt         = "aether_elbow_90_alt";
        public const string TexElbow45            = "aether_elbow_45";
        public const string TexElbow45Alt         = "aether_elbow_45_alt";
        public const string TexJunctionT          = "aether_junction_t";
        public const string TexJunctionCross      = "aether_junction_cross";
        public const string TexSegmentDiag        = "aether_segment_diag";
        public const string TexElbow90Right       = "aether_elbow_90_right";
        public const string TexSocketRing         = "aether_socket_ring";
        public const string TexSocketCompass      = "aether_socket_compass";
        public const string TexSocketVortex       = "aether_socket_vortex";
        public const string TexSocketVortexStar   = "aether_socket_vortex_star";
        public const string TexFlareCore          = "aether_flare_core";
        public const string TexFlareRing          = "aether_flare_ring";
        public const string TexFlareBurst         = "aether_flare_burst";
        public const string TexFlareStar          = "aether_flare_star";
        public const string TexAuraHexGold        = "aura_hex_burst_gold";
        public const string TexAuraHexCrimson     = "aura_hex_burst_crimson";

        // Coordenadas percentuais milimétricas sobre altar_clean_bg.png (16:9)
        public static readonly Vector2[] AltarArchAnchors =
        {
            new Vector2(0.308f, 0.325f), // Rubi
            new Vector2(0.383f, 0.281f), // Safira
            new Vector2(0.459f, 0.258f), // Esmeralda
            new Vector2(0.541f, 0.258f), // Diamante
            new Vector2(0.617f, 0.281f), // Ametista
            new Vector2(0.692f, 0.325f), // Opala
        };

        public static readonly Vector2 AltarCoreAnchor = new Vector2(0.500f, 0.556f);

        public static readonly Vector2[] AltarPedestalAnchors =
        {
            new Vector2(0.367f, 0.794f), // T1
            new Vector2(0.420f, 0.802f), // T2
            new Vector2(0.473f, 0.806f), // T3
            new Vector2(0.527f, 0.806f), // T4
            new Vector2(0.580f, 0.802f), // T5
            new Vector2(0.633f, 0.794f), // T6
        };

        public static readonly Color GoldBright = new Color(0.98f, 0.85f, 0.48f, 1f);
        public static readonly Color GoldMid    = new Color(0.82f, 0.64f, 0.30f, 1f);
        public static readonly Color GoldDeep   = new Color(0.42f, 0.31f, 0.14f, 1f);

        private static readonly Dictionary<string, Texture2D> SpriteCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        public static Texture2D LoadSprite(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName)) return null;
            if (SpriteCache.TryGetValue(spriteName, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(ResourceFolder + spriteName);
            if (tex != null) SpriteCache[spriteName] = tex;
            return tex;
        }

        public static string GetFamilyKey(GemFamily family)
        {
            switch (family)
            {
                case GemFamily.Safira: return "safira";
                case GemFamily.Esmeralda: return "esmeralda";
                case GemFamily.Diamante: return "diamante";
                case GemFamily.Ametista: return "ametista";
                case GemFamily.Opala: return "opala";
                case GemFamily.Rubi:
                default: return "rubi";
            }
        }

        public static Texture2D LoadMasterGemTexture(GemFamily family) =>
            LoadSprite("gem_master_" + GetFamilyKey(family));

        public static Texture2D LoadTierGemTexture(GemFamily family, int tier)
        {
            int t = Mathf.Clamp(tier, 1, 6);
            var tex = LoadSprite($"gem_sanctuary_{GetFamilyKey(family)}_t{t}");
            if (tex != null) return tex;
            return SplitCharacterModalPanel.ResolveItemIconTexture(GemSocketCatalog.BuildGemId(family, t));
        }

        public static Texture2D LoadCoreGemTexture(GemFamily family, int tier)
        {
            if (family == GemFamily.Rubi && tier >= 6)
            {
                var core = LoadSprite(TexGemCoreRubi);
                if (core != null) return core;
            }
            return LoadTierGemTexture(family, tier);
        }

        public static Texture2D LoadFallbackEquipIcon(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Necklace: return LoadSprite(TexIconEquipNecklace);
                case EquipmentSlot.Ring: return LoadSprite(TexIconEquipRing);
                default: return LoadSprite(TexIconEquipArmor);
            }
        }

        public readonly struct GemSanctuaryPalette
        {
            public readonly GemFamily Family;
            public readonly string DisplayName;
            public readonly string StatSummary;
            public readonly string BracketSummary;
            public readonly Color Primary;
            public readonly Color Secondary;
            public readonly Color Glow;
            public readonly Color Conduit;
            public readonly bool IsIridescent;

            public GemSanctuaryPalette(
                GemFamily family,
                string displayName,
                string statSummary,
                string bracketSummary,
                Color primary,
                Color secondary,
                Color glow,
                Color conduit,
                bool isIridescent = false)
            {
                Family = family;
                DisplayName = displayName;
                StatSummary = statSummary;
                BracketSummary = bracketSummary;
                Primary = primary;
                Secondary = secondary;
                Glow = glow;
                Conduit = conduit;
                IsIridescent = isIridescent;
            }
        }

        public static readonly GemFamily[] ArcOrder =
        {
            GemFamily.Rubi,
            GemFamily.Safira,
            GemFamily.Esmeralda,
            GemFamily.Diamante,
            GemFamily.Ametista,
            GemFamily.Opala
        };

        public static GemSanctuaryPalette GetPalette(GemFamily family)
        {
            switch (family)
            {
                case GemFamily.Safira:
                    return new GemSanctuaryPalette(
                        GemFamily.Safira, "SAFIRA",
                        "MAG · INT · MP Máx", "[ MAG · INT · MP MÁX ]",
                        new Color(0.22f, 0.66f, 1.00f, 1f),
                        new Color(0.45f, 0.92f, 1.00f, 1f),
                        new Color(0.26f, 0.74f, 1.00f, 1f),
                        new Color(0.52f, 0.90f, 1.00f, 1f));
                case GemFamily.Esmeralda:
                    return new GemSanctuaryPalette(
                        GemFamily.Esmeralda, "ESMERALDA",
                        "SPD · DEX · ASPD · Precisão", "[ SPD · DEX · ASPD · PRECISÃO ]",
                        new Color(0.16f, 0.94f, 0.52f, 1f),
                        new Color(0.54f, 1.00f, 0.74f, 1f),
                        new Color(0.20f, 0.96f, 0.58f, 1f),
                        new Color(0.50f, 1.00f, 0.72f, 1f));
                case GemFamily.Diamante:
                    return new GemSanctuaryPalette(
                        GemFamily.Diamante, "DIAMANTE",
                        "DEF · MDEF · HP · STA", "[ DEF · MDEF · HP · STA ]",
                        new Color(0.84f, 0.94f, 1.00f, 1f),
                        new Color(0.58f, 0.84f, 1.00f, 1f),
                        new Color(0.90f, 0.96f, 1.00f, 1f),
                        new Color(0.92f, 0.97f, 1.00f, 1f));
                case GemFamily.Ametista:
                    return new GemSanctuaryPalette(
                        GemFamily.Ametista, "AMETISTA",
                        "Res. Elem · Res. Debuff · MAG", "[ RES. ELEM · RES. DEBUFF · MAG ]",
                        new Color(0.78f, 0.40f, 1.00f, 1f),
                        new Color(0.96f, 0.56f, 1.00f, 1f),
                        new Color(0.80f, 0.44f, 1.00f, 1f),
                        new Color(0.88f, 0.62f, 1.00f, 1f));
                case GemFamily.Opala:
                    return new GemSanctuaryPalette(
                        GemFamily.Opala, "OPALA",
                        "Híbrida Cósmica Completa", "[ HÍBRIDA CÓSMICA COMPLETA ]",
                        new Color(0.96f, 0.86f, 1.00f, 1f),
                        new Color(0.42f, 0.96f, 1.00f, 1f),
                        new Color(0.94f, 0.84f, 1.00f, 1f),
                        new Color(1.00f, 0.92f, 0.74f, 1f),
                        isIridescent: true);
                case GemFamily.Rubi:
                default:
                    return new GemSanctuaryPalette(
                        GemFamily.Rubi, "RUBI",
                        "ATK · STR · Crítico%", "[ ATK · STR · CRÍTICO% ]",
                        new Color(1.00f, 0.28f, 0.30f, 1f),
                        new Color(1.00f, 0.70f, 0.34f, 1f),
                        new Color(1.00f, 0.36f, 0.30f, 1f),
                        new Color(1.00f, 0.84f, 0.48f, 1f));
            }
        }

        public static Color ResolveReactivePrimary(GemSanctuaryPalette pal, float time)
        {
            if (!pal.IsIridescent) return pal.Primary;
            return Color.HSVToRGB(Mathf.Repeat(time * 0.125f, 1f), 0.62f, 1.0f);
        }

        public static Color ResolveReactiveSecondary(GemSanctuaryPalette pal, float time)
        {
            if (!pal.IsIridescent) return pal.Secondary;
            return Color.HSVToRGB(Mathf.Repeat(time * 0.125f + 0.38f, 1f), 0.56f, 1.0f);
        }

        public static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        // =====================================================================
        // CAMADA 10 — ATMOSFERA VIVA NEON SOBRE O ALTAR ILUSTRADO 16:9
        // =====================================================================
        public static void PaintAltarAtmosphereNeon(
            MeshGenerationContext ctx,
            Rect r,
            GemSanctuaryPalette pal,
            float time,
            float charge01)
        {
            if (ctx == null || r.width < 64f || r.height < 64f || float.IsNaN(r.width)) return;

            var p = ctx.painter2D;
            Color primary = ResolveReactivePrimary(pal, time);
            Color secondary = ResolveReactiveSecondary(pal, time);

            float cx = r.xMin + r.width * AltarCoreAnchor.x;
            float cy = r.yMin + r.height * AltarCoreAnchor.y;
            float minDim = Mathf.Min(r.width, r.height);

            // 1. Halo radial neon reativo pulsante emanando do engaste central do altar
            float pulse = 0.86f + 0.14f * Mathf.Sin(time * 2.4f) + charge01 * 0.45f;
            for (int i = 5; i >= 1; i--)
            {
                float rad = minDim * (0.09f + i * 0.068f);
                float alpha = (0.036f + charge01 * 0.038f) * (6 - i) * 0.35f * pulse;
                p.fillColor = WithA(i % 2 == 0 ? secondary : primary, alpha);
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), rad, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // 2. Feixes neon nos canais em Y do altar apontando para o núcleo
            float beamAlpha = 0.14f + 0.08f * Mathf.Sin(time * 3.1f) + charge01 * 0.32f;
            p.lineCap = LineCap.Round;
            p.lineWidth = 7f + charge01 * 5f;
            p.strokeColor = WithA(primary, beamAlpha);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + r.width * 0.335f, r.yMin + r.height * 0.365f));
            p.LineTo(new Vector2(cx, cy));
            p.LineTo(new Vector2(r.xMin + r.width * 0.665f, r.yMin + r.height * 0.365f));
            p.Stroke();

            p.BeginPath();
            p.MoveTo(new Vector2(cx, cy + minDim * 0.10f));
            p.LineTo(new Vector2(cx, r.yMin + r.height * 0.77f));
            p.Stroke();

            // 3. 18 Brasas neon / fagulhas quentes subindo da base da forja
            const int emberCount = 18;
            for (int i = 0; i < emberCount; i++)
            {
                float seed = i * 1.73205f;
                float speed = 0.085f + (i % 5) * 0.024f + charge01 * 0.16f;
                float life = Mathf.Repeat(time * speed + seed * 0.37f, 1f);
                float ex = r.xMin + r.width * (0.20f + 0.60f * Mathf.Repeat(seed * 0.618f, 1f))
                           + Mathf.Sin(time * 1.8f + seed) * 16f;
                float ey = Mathf.Lerp(r.yMax - 10f, r.yMin + r.height * 0.18f, life);
                float alpha = Mathf.Sin(life * Mathf.PI) * (0.55f + charge01 * 0.35f);
                float rad = (1.6f + (i % 3) * 0.95f) * (1f - life * 0.32f);
                Color ec = (i % 3 == 0) ? primary : Color.Lerp(GoldBright, secondary, 0.25f);
                // Halo externo
                p.fillColor = WithA(ec, alpha * 0.32f);
                p.BeginPath(); p.Arc(new Vector2(ex, ey), rad * 2.4f, 0f, 360f); p.ClosePath(); p.Fill();
                // Núcleo brilhante
                p.fillColor = WithA(Color.Lerp(ec, Color.white, 0.55f), alpha);
                p.BeginPath(); p.Arc(new Vector2(ex, ey), rad, 0f, 360f); p.ClosePath(); p.Fill();
            }

            // 4. Vinheta cinematográfica escura nas bordas
            p.lineWidth = 34f;
            p.strokeColor = new Color(0.008f, 0.012f, 0.024f, 0.54f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Stroke();
        }

        /// <summary>
        /// Atmosfera ambiente limpa e discreta para a oficina de 3 colunas do Santuário das Gemas
        /// (brilho radial suave, brasas lentas e vinheta sutil, sem feixes em Y sobre o texto).
        /// </summary>
        public static void PaintWorkshopBackdropGlow(
            MeshGenerationContext ctx,
            Rect r,
            GemSanctuaryPalette pal,
            float time,
            float charge01)
        {
            if (ctx == null || r.width < 64f || r.height < 64f || float.IsNaN(r.width)) return;

            var p = ctx.painter2D;
            Color primary = ResolveReactivePrimary(pal, time);
            Color secondary = ResolveReactiveSecondary(pal, time);

            Vector2 center = new Vector2(r.center.x, r.yMin + r.height * 0.44f);
            float minDim = Mathf.Min(r.width, r.height);
            float charge = Mathf.Clamp01(charge01);
            float pulse = 0.90f + 0.10f * Mathf.Sin(time * 2.0f) + charge * 0.35f;

            // 1. Halo radial ambiente suave (6 círculos concêntricos de baixo alfa)
            const int ringCount = 6;
            for (int i = ringCount; i >= 1; i--)
            {
                float rad = minDim * (0.12f + i * 0.085f);
                float baseAlpha = Mathf.Lerp(0.035f, 0.015f, (i - 1f) / (ringCount - 1f));
                float alpha = baseAlpha * pulse;
                p.fillColor = WithA((i % 2 == 0) ? secondary : primary, alpha);
                p.BeginPath();
                p.Arc(center, rad, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // 2. 14 brasas sutis e lentas distribuídas pelo fundo do painel
            const int emberCount = 14;
            for (int i = 0; i < emberCount; i++)
            {
                float seed = i * 1.9137f;
                float speed = 0.038f + (i % 4) * 0.011f + charge * 0.075f;
                float life = Mathf.Repeat(time * speed + seed * 0.31f, 1f);
                float rawX = r.xMin + r.width * (0.06f + 0.88f * Mathf.Repeat(seed * 0.618f, 1f))
                             + Mathf.Sin(time * 1.1f + seed) * 12f;
                float ex = Mathf.Clamp(rawX, r.xMin + 8f, r.xMax - 8f);
                float ey = Mathf.Lerp(r.yMax - 12f, r.yMin + r.height * 0.08f, life);
                float alpha = Mathf.Sin(life * Mathf.PI) * (0.38f + charge * 0.26f);
                float rad = (1.25f + (i % 3) * 0.65f) * (1f - life * 0.30f);
                Color ec = (i % 3 == 0) ? primary : Color.Lerp(GoldBright, secondary, 0.28f);

                // Halo externo suave
                p.fillColor = WithA(ec, alpha * 0.26f);
                p.BeginPath();
                p.Arc(new Vector2(ex, ey), rad * 2.3f, 0f, 360f);
                p.ClosePath();
                p.Fill();

                // Núcleo discreto
                p.fillColor = WithA(Color.Lerp(ec, Color.white, 0.48f), alpha);
                p.BeginPath();
                p.Arc(new Vector2(ex, ey), rad, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            // 3. Vinheta escura sutil nas bordas do painel
            p.lineWidth = 28f;
            p.strokeColor = new Color(0.008f, 0.012f, 0.024f, 0.34f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Stroke();
        }

        // =====================================================================
        // CAMADA 20 — CONDUTOS DINÂMICOS DE ÉTER NEON EM 45° (TRIPLA CAMADA)
        // =====================================================================
        public struct ConduitEndpoint
        {
            public Vector2 Start;
            public bool IsActive;
            public bool IsFilled;
        }

        public static void PaintAetherConduitsNeon(
            MeshGenerationContext ctx,
            Rect stageRect,
            IReadOnlyList<ConduitEndpoint> endpoints,
            Vector2 coreCenter,
            GemSanctuaryPalette pal,
            float time,
            float charge01)
        {
            if (ctx == null || endpoints == null || endpoints.Count == 0 || stageRect.width < 60f) return;

            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            Color primary = ResolveReactivePrimary(pal, time);
            Color secondary = ResolveReactiveSecondary(pal, time);
            Color beamColor = Color.Lerp(GoldBright, primary, 0.42f + charge01 * 0.45f);
            float pulseSpeed = 0.52f + charge01 * 2.10f;

            for (int i = 0; i < endpoints.Count; i++)
            {
                var ep = endpoints[i];
                Vector2 s = ep.Start;
                float ySpread = (i - (endpoints.Count - 1) * 0.5f) * 18f;
                Vector2 e = new Vector2(coreCenter.x - 58f, coreCenter.y + ySpread);

                float dy = e.y - s.y;
                float diag = Mathf.Min(Mathf.Abs(dy), Mathf.Max(20f, (e.x - s.x) * 0.45f));
                float bendX1 = s.x + Mathf.Max(22f, (e.x - s.x - diag) * 0.46f);
                float bendX2 = bendX1 + diag;

                Vector2 p0 = s;
                Vector2 p1 = new Vector2(bendX1, s.y);
                Vector2 p2 = new Vector2(bendX2, e.y);
                Vector2 p3 = e;

                float intensity = ep.IsActive ? 1.0f : (ep.IsFilled ? 0.80f : 0.46f);
                intensity = Mathf.Clamp01(intensity + charge01 * 0.45f);
                float shimmer = 0.88f + 0.12f * Mathf.Sin(time * 5.2f + i * 1.4f);

                // Camada Neon 1: Halo externo largo (bloom CSS-style)
                p.lineWidth = (ep.IsActive ? 14.0f : 9.0f) + charge01 * 6.0f;
                p.strokeColor = WithA(primary, 0.14f * intensity * shimmer);
                StrokePolyline4(p, p0, p1, p2, p3);

                // Camada Neon 2: Aura média vibrante
                p.lineWidth = (ep.IsActive ? 6.4f : 4.2f) + charge01 * 3.0f;
                p.strokeColor = WithA(beamColor, 0.46f * intensity * shimmer);
                StrokePolyline4(p, p0, p1, p2, p3);

                // Camada Neon 3: Filamento central incandescente
                p.lineWidth = ep.IsActive ? 2.0f : 1.2f;
                p.strokeColor = WithA(Color.white, 0.86f * intensity);
                StrokePolyline4(p, p0, p1, p2, p3);

                // Nós luminosos nos cotovelos de 45°
                DrawNeonNode(p, p1, 3.2f, beamColor, primary, 0.72f * intensity);
                DrawNeonNode(p, p2, 3.2f, beamColor, primary, 0.72f * intensity);

                // Dois pacotes de pulso neon viajando ao longo do conduto
                for (int k = 0; k < 2; k++)
                {
                    float u = Mathf.Repeat(time * pulseSpeed + i * 0.27f + k * 0.50f, 1f);
                    Vector2 pulsePos = EvalPolyline4(p0, p1, p2, p3, u);
                    DrawNeonNode(p, pulsePos, 4.4f + charge01 * 2.2f, Color.white, k == 0 ? primary : secondary, intensity);
                }

                // Nó de origem no socket hexagonal e nó de entrada no núcleo
                DrawNeonNode(p, p0, 4.0f, GoldBright, primary, 0.85f * intensity);
                DrawNeonNode(p, p3, 4.2f, Color.white, primary, 0.82f * intensity);
            }
        }

        private static void DrawNeonNode(Painter2D p, Vector2 pos, float coreRad, Color coreCol, Color haloCol, float alpha)
        {
            p.fillColor = WithA(haloCol, alpha * 0.26f);
            p.BeginPath(); p.Arc(pos, coreRad * 2.5f, 0f, 360f); p.ClosePath(); p.Fill();

            p.fillColor = WithA(haloCol, alpha * 0.55f);
            p.BeginPath(); p.Arc(pos, coreRad * 1.45f, 0f, 360f); p.ClosePath(); p.Fill();

            p.fillColor = WithA(coreCol, alpha);
            p.BeginPath(); p.Arc(pos, coreRad * 0.75f, 0f, 360f); p.ClosePath(); p.Fill();
        }

        private static void StrokePolyline4(Painter2D p, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
        {
            p.BeginPath();
            p.MoveTo(p0);
            p.LineTo(p1);
            p.LineTo(p2);
            p.LineTo(p3);
            p.Stroke();
        }

        private static Vector2 EvalPolyline4(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float u)
        {
            float l0 = Vector2.Distance(p0, p1);
            float l1 = Vector2.Distance(p1, p2);
            float l2 = Vector2.Distance(p2, p3);
            float total = Mathf.Max(0.001f, l0 + l1 + l2);
            float d = Mathf.Clamp01(u) * total;
            if (d <= l0) return Vector2.Lerp(p0, p1, l0 > 0.001f ? d / l0 : 0f);
            d -= l0;
            if (d <= l1) return Vector2.Lerp(p1, p2, l1 > 0.001f ? d / l1 : 0f);
            d -= l1;
            return Vector2.Lerp(p2, p3, l2 > 0.001f ? d / l2 : 0f);
        }

        // =====================================================================
        // SHOCKWAVE / FRATURA NO NÚCLEO CENTRAL
        // =====================================================================
        public static void PaintCentralCoreVfx(
            MeshGenerationContext ctx,
            Rect r,
            GemSanctuaryPalette pal,
            float time,
            float charge01,
            float shockwave01,
            float fail01)
        {
            if (ctx == null || r.width < 32f || r.height < 32f || float.IsNaN(r.width)) return;

            var p = ctx.painter2D;
            Vector2 c = r.center;
            float baseRad = Mathf.Min(r.width, r.height) * 0.42f;
            Color primary = ResolveReactivePrimary(pal, time);

            // Anel neon pulsante na carga
            if (charge01 > 0.01f)
            {
                p.lineWidth = 3.5f + charge01 * 4.5f;
                p.strokeColor = WithA(Color.Lerp(primary, Color.white, charge01 * 0.6f), 0.55f + charge01 * 0.45f);
                TraceHexagon(p, c, baseRad * (1.0f - charge01 * 0.14f), 30f + time * 40f);
                p.Stroke();
            }

            // Onda de choque expansiva no sucesso
            if (shockwave01 > 0.001f && shockwave01 < 1f)
            {
                float swRad = baseRad * Mathf.Lerp(0.55f, 2.65f, shockwave01);
                float swAlpha = (1f - shockwave01) * 0.95f;
                p.lineWidth = Mathf.Lerp(8f, 1.2f, shockwave01);
                p.strokeColor = WithA(Color.Lerp(primary, Color.white, 0.55f), swAlpha);
                p.BeginPath(); p.Arc(c, swRad, 0f, 360f); p.ClosePath(); p.Stroke();

                p.lineWidth = Mathf.Lerp(4.2f, 0.8f, shockwave01);
                p.strokeColor = WithA(GoldBright, swAlpha * 0.85f);
                TraceHexagon(p, c, swRad * 0.86f, 30f + shockwave01 * 28f);
                p.Stroke();
            }

            // Fratura vermelha na falha
            if (fail01 > 0.001f && fail01 < 1f)
            {
                float fa = (1f - fail01) * 0.78f;
                p.lineWidth = 3.2f;
                p.strokeColor = WithA(new Color(1f, 0.26f, 0.22f, 1f), fa);
                TraceHexagon(p, c, baseRad * (1f + fail01 * 0.20f), 30f);
                p.Stroke();
            }
        }

        private static void TraceHexagon(Painter2D p, Vector2 center, float radius, float angleOffsetDeg)
        {
            p.BeginPath();
            for (int i = 0; i < 6; i++)
            {
                float rad = (angleOffsetDeg + i * 60f) * Mathf.Deg2Rad;
                var pt = new Vector2(center.x + Mathf.Cos(rad) * radius, center.y + Mathf.Sin(rad) * radius);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
        }

        // =====================================================================
        // VARREDURA ESPECULAR CRISTALINA (FACET GLINT) SOBRE BOTÕES / PEDESTAIS
        // =====================================================================
        public static void PaintSpecularGlintOverlay(
            MeshGenerationContext ctx, Rect r, float progress01, Color neonBorder, bool isSelected, float maxAlpha = 0.48f)
        {
            if (ctx == null || r.width < 12f || r.height < 12f || float.IsNaN(r.width)) return;
            var p = ctx.painter2D;

            if (isSelected)
            {
                p.lineWidth = 2.0f;
                p.strokeColor = WithA(neonBorder, 0.82f);
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + 6f, r.yMax - 2f));
                p.LineTo(new Vector2(r.xMax - 6f, r.yMax - 2f));
                p.Stroke();
            }

            if (progress01 <= 0.01f || progress01 >= 0.99f) return;

            float bandW = Mathf.Max(18f, r.width * 0.26f);
            float x = Mathf.Lerp(r.xMin - bandW, r.xMax + bandW, progress01);
            float skew = r.height * 0.42f;
            float a = Mathf.Sin(progress01 * Mathf.PI) * maxAlpha;

            p.fillColor = WithA(Color.white, a);
            p.BeginPath();
            p.MoveTo(new Vector2(Mathf.Clamp(x, r.xMin, r.xMax), r.yMin));
            p.LineTo(new Vector2(Mathf.Clamp(x + bandW, r.xMin, r.xMax), r.yMin));
            p.LineTo(new Vector2(Mathf.Clamp(x + bandW - skew, r.xMin, r.xMax), r.yMax));
            p.LineTo(new Vector2(Mathf.Clamp(x - skew, r.xMin, r.xMax), r.yMax));
            p.ClosePath();
            p.Fill();
        }

        // =====================================================================
        // VFX CINEMATOGRÁFICO AAA — MODAIS DE SUCESSO E FALHA DA FUSÃO
        // =====================================================================
        /// <summary>
        /// Bloom atmosférico feathered suave atrás do card (zero polígonos chapados ou bordas duras).
        /// </summary>
        public static void PaintFusionResultModalBackdropGlow(
            MeshGenerationContext ctx,
            Rect r,
            GemSanctuaryPalette pal,
            bool isSuccess,
            float elapsed,
            float time)
        {
            if (ctx == null || r.width < 80f || r.height < 80f || float.IsNaN(r.width)) return;

            var p = ctx.painter2D;
            Vector2 c = r.center;
            float minDim = Mathf.Min(r.width, r.height);
            float fadeIn = Mathf.Clamp01(elapsed / 0.35f);

            Color primary = isSuccess
                ? ResolveReactivePrimary(pal, time)
                : new Color(0.78f, 0.14f, 0.12f, 1f);
            Color warm = isSuccess
                ? GoldBright
                : new Color(0.48f, 0.10f, 0.08f, 1f);

            float breathe = 0.90f + 0.10f * Mathf.Sin(time * (isSuccess ? 1.8f : 3.2f));

            // 14 anéis concêntricos com decaimento suave gaussiano (zero borda visível)
            const int rings = 14;
            float maxR = minDim * 0.44f;
            for (int i = rings; i >= 1; i--)
            {
                float u = i / (float)rings; // 1 = externo, 0 = centro
                float falloff = Mathf.Pow(1f - u, 2.4f);
                float a = falloff * (isSuccess ? 0.048f : 0.042f) * fadeIn * breathe;
                if (a <= 0.001f) continue;
                Color col = Color.Lerp(warm, primary, u * 0.65f);
                p.fillColor = WithA(col, a);
                p.BeginPath();
                p.Arc(c, maxR * u, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }
        }

        /// <summary>
        /// VFX focado estritamente no palco da GEMA dentro do modal:
        /// - Sucesso: bloom radial gaussiano suave + micro-faíscas de poeira estelar subindo.
        /// - Falha: névoa abissal carmesim suave + trincas energéticas finas orgânicas ao redor da gema + micro-brasas caindo.
        /// </summary>
        public static void PaintFusionResultGemStageVfx(
            MeshGenerationContext ctx,
            Rect r,
            GemSanctuaryPalette pal,
            bool isSuccess,
            float elapsed,
            float time)
        {
            if (ctx == null || r.width < 40f || r.height < 40f || float.IsNaN(r.width)) return;

            var p = ctx.painter2D;
            Vector2 c = r.center;
            float half = Mathf.Min(r.width, r.height) * 0.5f;
            float fadeIn = Mathf.Clamp01(elapsed / 0.28f);
            Color primary = ResolveReactivePrimary(pal, time);

            // 1. Bloom radial gaussiano suave atrás da gema (12 camadas feathered)
            const int bloomRings = 12;
            float bloomMax = half * 1.08f;
            float pulse = 0.92f + 0.08f * Mathf.Sin(time * (isSuccess ? 2.4f : 4.2f));
            for (int i = bloomRings; i >= 1; i--)
            {
                float u = i / (float)bloomRings;
                float falloff = Mathf.Pow(1f - u, 2.2f);
                Color col = isSuccess
                    ? Color.Lerp(Color.white, Color.Lerp(GoldBright, primary, 0.45f), u)
                    : Color.Lerp(new Color(0.95f, 0.34f, 0.18f, 1f), new Color(0.55f, 0.08f, 0.08f, 1f), u);
                float a = falloff * (isSuccess ? 0.095f : 0.080f) * fadeIn * pulse;
                p.fillColor = WithA(col, a);
                p.BeginPath();
                p.Arc(c, bloomMax * u, 0f, 360f);
                p.ClosePath();
                p.Fill();
            }

            if (isSuccess)
            {
                // 2. Micro-faíscas de poeira estelar subindo suavemente ao redor da gema
                const int sparkCount = 24;
                for (int i = 0; i < sparkCount; i++)
                {
                    float seed = i * 2.39996f;
                    float life = Mathf.Repeat(time * (0.24f + (i % 5) * 0.055f) + seed * 0.17f, 1f);
                    float spreadX = Mathf.Sin(seed * 3.1f) * half * 0.78f + Mathf.Sin(time * 1.4f + seed) * 6f;
                    float y = Mathf.Lerp(c.y + half * 0.70f, c.y - half * 0.85f, life);
                    float a = Mathf.Sin(life * Mathf.PI) * (0.35f + 0.45f * (0.5f + 0.5f * Mathf.Sin(time * 4.5f + seed))) * fadeIn;
                    float rad = 1.0f + (i % 3) * 0.65f;
                    Color sc = (i % 3 == 0) ? primary : GoldBright;
                    DrawNeonNode(p, new Vector2(c.x + spreadX, y), rad, Color.white, sc, a);
                }
            }
            else
            {
                // 2. Trincas energéticas finas e orgânicas restritas ao halo imediato da gema (NUNCA fora do card!)
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                Color ember = new Color(1.00f, 0.42f, 0.20f, 1f);
                Color crimson = new Color(0.92f, 0.16f, 0.16f, 1f);

                for (int i = 0; i < 5; i++)
                {
                    float ang = (i * 72f + 19f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    float flick = (0.38f + 0.35f * Mathf.Sin(time * 7.5f + i * 1.9f)) * fadeIn;

                    Vector2 q0 = c + dir * (half * 0.34f);
                    Vector2 q1 = c + dir * (half * 0.54f) + perp * ((i % 2 == 0 ? 1f : -1f) * 7f);
                    Vector2 q2 = c + dir * (half * 0.72f) - perp * ((i % 2 == 0 ? 1f : -1f) * 5f);
                    Vector2 q3 = c + dir * (half * 0.86f) + perp * ((i % 2 == 0 ? 1f : -1f) * 4f);

                    p.lineWidth = 3.2f;
                    p.strokeColor = WithA(crimson, 0.22f * flick);
                    StrokePolyline4(p, q0, q1, q2, q3);

                    p.lineWidth = 1.0f;
                    p.strokeColor = WithA(ember, 0.68f * flick);
                    StrokePolyline4(p, q0, q1, q2, q3);

                    // Ramificação orgânica curta
                    Vector2 br = q2 + (dir * 0.7f + perp * (i % 2 == 0 ? 0.7f : -0.7f)) * (half * 0.14f);
                    p.lineWidth = 0.8f;
                    p.strokeColor = WithA(ember, 0.45f * flick);
                    p.BeginPath(); p.MoveTo(q2); p.LineTo(br); p.Stroke();
                }

                // 3. Micro-brasas e estilhaços sutis caindo delicadamente
                const int shardCount = 18;
                for (int i = 0; i < shardCount; i++)
                {
                    float seed = i * 1.913f;
                    float life = Mathf.Repeat(time * (0.28f + (i % 4) * 0.06f) + seed * 0.23f, 1f);
                    float sx = Mathf.Sin(seed * 4.3f) * half * 0.72f;
                    float sy = Mathf.Lerp(c.y - half * 0.35f, c.y + half * 0.92f, life * life);
                    float a = (1f - life) * Mathf.Clamp01(life * 4f) * 0.72f * fadeIn;
                    float rad = 1.1f + (i % 3) * 0.6f;
                    DrawNeonNode(p, new Vector2(c.x + sx, sy), rad, new Color(1f, 0.86f, 0.78f, 1f), i % 2 == 0 ? crimson : ember, a);
                }
            }
        }
    }
}
