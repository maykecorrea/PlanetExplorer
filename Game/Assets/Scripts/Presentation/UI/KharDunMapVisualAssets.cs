using System;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Carregador estatico em cache e paleta compartilhada para os ativos AAA do minimapa
    /// e mapa de area (carimbos ilustrados transparentes, icones de marcador, rosa dos ventos
    /// e molduras obsidiana + ouro envelhecido reutilizadas do HUD).
    /// </summary>
    /// <remarks>
    /// Usa <see cref="Resources.Load{T}"/> de <see cref="Texture2D"/> seguido de
    /// <see cref="Sprite.Create(Texture2D, Rect, Vector2, float, uint, SpriteMeshType, Vector4)"/>
    /// para funcionar mesmo quando <c>isReadable == 0</c>.
    /// </remarks>
    public static class KharDunMapVisualAssets
    {
        // =====================================================================
        // Paleta Solon / XP / Chronicles
        // =====================================================================

        /// <summary>#F6E2A0 - Texto principal dourado suave.</summary>
        public static readonly Color GoldText = new Color(0.965f, 0.886f, 0.627f, 1f);
        /// <summary>#D6B05C - Borda fina em ouro escovado envelhecido.</summary>
        public static readonly Color GoldBorder = new Color(0.839f, 0.690f, 0.361f, 0.90f);
        /// <summary>#F6D072 - Destaque dourado brilhante.</summary>
        public static readonly Color GoldBright = new Color(0.965f, 0.816f, 0.447f, 1f);
        /// <summary>#F2F6FC - Texto claro em alto contraste.</summary>
        public static readonly Color SlateText = new Color(0.949f, 0.965f, 0.988f, 1f);
        /// <summary>#B4C6DE - Texto secundario / legendas discretas.</summary>
        public static readonly Color MutedText = new Color(0.706f, 0.776f, 0.871f, 1f);
        /// <summary>#0D0D0D - Fundo obsidiana profundo.</summary>
        public static readonly Color ObsidianFill = new Color(0.050f, 0.050f, 0.050f, 0.96f);
        /// <summary>#161616 - Fundo obsidiana suave (gradiente superior / hover).</summary>
        public static readonly Color ObsidianSoft = new Color(0.085f, 0.085f, 0.085f, 0.94f);
        /// <summary>#69B9C7 - Filigrana verde-agua / ciano fosco.</summary>
        public static readonly Color TealInlay = new Color(0.412f, 0.725f, 0.780f, 0.85f);
        /// <summary>Carmim de chefe / perigo.</summary>
        public static readonly Color CrimsonBoss = new Color(0.94f, 0.28f, 0.32f, 1f);
        /// <summary>Texto escuro sobre placa dourada.</summary>
        public static readonly Color DarkOnGold = new Color(0.086f, 0.055f, 0.008f, 1f);

        private const string MinimapFolder = "Textures/UI/Minimap/";

        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 BottomPivot = new Vector2(0.5f, 0.0f);

        // =====================================================================
        // Cache - Novos PNGs do Minimapa
        // =====================================================================

        private static Sprite _shipStamp;
        private static Sprite _oasisStamp;
        private static Sprite _caveGateStamp;
        private static Sprite _campStamp;
        private static Sprite _ruinTowerStamp;
        private static Sprite _crystalStamp;
        private static Sprite _pillarStamp;
        private static Sprite _statueStamp;
        private static Sprite _treeStamp;
        private static Sprite _mesaStamp;
        private static Sprite _compassRose;
        private static Sprite _bossSkullIcon;
        private static Sprite _waypointIcon;
        private static Sprite _questStarIcon;
        private static Sprite _chestIcon;
        private static Sprite _exitPortalIcon;
        private static Sprite _playerArrowIcon;
        private static Sprite _allyIcon;
        private static Sprite _enemyIcon;
        private static Sprite _baseCrestIcon;
        private static Sprite _routeChevron;
        private static Sprite _walkDestinationPinIcon;
        private static Sprite _walkDestinationReticleIcon;

        // =====================================================================
        // Cache - Molduras Obsidiana + Ouro Envelhecido Existentes
        // =====================================================================

        private static Sprite _frameChroniclesTracker;
        private static Sprite _headerChroniclesBar;
        private static Sprite _modalCleanBacking;
        private static Sprite _pillBadge;
        private static Sprite _buttonGoldPlate;
        private static Sprite _buttonSlatePlate;
        private static Sprite _closeButtonX;
        private static Sprite _waypointRowSelected;
        private static Sprite _waypointRowIdle;
        private static Sprite _crestEmblem;

        // =====================================================================
        // Cache - Fallbacks Procedurais
        // =====================================================================

        private static Sprite _roundedPillBackdrop;
        private static Sprite _subtleLineSprite;

        // =====================================================================
        // Novos PNGs do Minimapa (Textures/UI/Minimap/)
        // =====================================================================

        public static Sprite ShipStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_ship", CenterPivot, Vector4.zero, ref _shipStamp); }
        }

        public static Sprite OasisStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_oasis", CenterPivot, Vector4.zero, ref _oasisStamp); }
        }

        public static Sprite CaveGateStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_cave_gate", BottomPivot, Vector4.zero, ref _caveGateStamp); }
        }

        public static Sprite CampStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_camp", CenterPivot, Vector4.zero, ref _campStamp); }
        }

        public static Sprite RuinTowerStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_ruin_tower", BottomPivot, Vector4.zero, ref _ruinTowerStamp); }
        }

        public static Sprite CrystalStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_crystal", BottomPivot, Vector4.zero, ref _crystalStamp); }
        }

        public static Sprite PillarStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_pillar", BottomPivot, Vector4.zero, ref _pillarStamp); }
        }

        public static Sprite StatueStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_statue", BottomPivot, Vector4.zero, ref _statueStamp); }
        }

        public static Sprite TreeStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_tree", BottomPivot, Vector4.zero, ref _treeStamp); }
        }

        public static Sprite MesaStamp
        {
            get { return LoadCached(MinimapFolder + "minimap_stamp_mesa", CenterPivot, Vector4.zero, ref _mesaStamp); }
        }

        public static Sprite CompassRose
        {
            get { return LoadCached(MinimapFolder + "minimap_compass_rose", CenterPivot, Vector4.zero, ref _compassRose); }
        }

        public static Sprite BossSkullIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_boss_skull", CenterPivot, Vector4.zero, ref _bossSkullIcon); }
        }

        public static Sprite WaypointIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_waypoint", CenterPivot, Vector4.zero, ref _waypointIcon); }
        }

        public static Sprite QuestStarIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_quest_star", CenterPivot, Vector4.zero, ref _questStarIcon); }
        }

        public static Sprite ChestIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_chest", CenterPivot, Vector4.zero, ref _chestIcon); }
        }

        public static Sprite ExitPortalIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_exit_portal", CenterPivot, Vector4.zero, ref _exitPortalIcon); }
        }

        public static Sprite PlayerArrowIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_player_arrow", CenterPivot, Vector4.zero, ref _playerArrowIcon); }
        }

        public static Sprite AllyIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_ally", CenterPivot, Vector4.zero, ref _allyIcon); }
        }

        public static Sprite EnemyIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_enemy", CenterPivot, Vector4.zero, ref _enemyIcon); }
        }

        public static Sprite BaseCrestIcon
        {
            get { return LoadCached(MinimapFolder + "minimap_icon_base_crest", CenterPivot, Vector4.zero, ref _baseCrestIcon); }
        }

        public static Sprite RouteChevron
        {
            get { return LoadCached(MinimapFolder + "minimap_route_chevron", CenterPivot, Vector4.zero, ref _routeChevron); }
        }

        public static Sprite WalkDestinationPinIcon
        {
            get { return LoadCached("Textures/UI/ConquestHud/Icons/icon_pc_ping", CenterPivot, Vector4.zero, ref _walkDestinationPinIcon); }
        }

        public static Sprite WalkDestinationReticleIcon
        {
            get { return LoadCached("Textures/UI/Hud/Overhead/hud_target_lock_reticle", CenterPivot, Vector4.zero, ref _walkDestinationReticleIcon); }
        }

        // =====================================================================
        // Molduras Reutilizaveis Obsidiana + Ouro Envelhecido (somente leitura)
        // =====================================================================

        public static Sprite FrameChroniclesTracker
        {
            get
            {
                return LoadCached(
                    "Textures/UI/Hud/hud_frame_chronicles_tracker",
                    CenterPivot,
                    new Vector4(68f, 68f, 68f, 68f),
                    ref _frameChroniclesTracker);
            }
        }

        public static Sprite HeaderChroniclesBar
        {
            get
            {
                return LoadCached(
                    "Textures/UI/Hud/hud_header_chronicles_bar",
                    CenterPivot,
                    new Vector4(96f, 28f, 96f, 28f),
                    ref _headerChroniclesBar);
            }
        }

        public static Sprite ModalCleanBacking
        {
            get
            {
                return LoadCached(
                    "Textures/UI/Tutorial/frame_tut_modal_clean_9s",
                    CenterPivot,
                    new Vector4(64f, 64f, 64f, 64f),
                    ref _modalCleanBacking);
            }
        }

        public static Sprite PillBadge
        {
            get
            {
                return LoadCached(
                    "Textures/UI/Hud/AnuTopLeft/hud_anu_pill_badge",
                    CenterPivot,
                    new Vector4(52f, 14f, 52f, 14f),
                    ref _pillBadge);
            }
        }

        public static Sprite ButtonGoldPlate
        {
            get
            {
                return LoadCached(
                    "Textures/UI/Tutorial/btn_tut_plate_gold_aaa",
                    CenterPivot,
                    new Vector4(50f, 30f, 50f, 30f),
                    ref _buttonGoldPlate);
            }
        }

        public static Sprite ButtonSlatePlate
        {
            get
            {
                return LoadCached(
                    "Textures/UI/Tutorial/btn_tut_plate_slate_aaa",
                    CenterPivot,
                    new Vector4(46f, 30f, 46f, 30f),
                    ref _buttonSlatePlate);
            }
        }

        public static Sprite CloseButtonX
        {
            get
            {
                return LoadCached(
                    "Textures/UI/Tutorial/btn_tut_close_x_aaa",
                    CenterPivot,
                    Vector4.zero,
                    ref _closeButtonX);
            }
        }

        public static Sprite WaypointRowSelected
        {
            get
            {
                return LoadCached(
                    "Textures/UI/SaveSlots/frame_saveslot_card_selected",
                    CenterPivot,
                    new Vector4(48f, 20f, 48f, 20f),
                    ref _waypointRowSelected);
            }
        }

        public static Sprite WaypointRowIdle
        {
            get
            {
                return LoadCached(
                    "Textures/UI/SaveSlots/frame_saveslot_card_idle",
                    CenterPivot,
                    new Vector4(48f, 20f, 48f, 20f),
                    ref _waypointRowIdle);
            }
        }

        public static Sprite CrestEmblem
        {
            get
            {
                return LoadCached(
                    "Textures/UI/SpaceCombat/StarAtlas/star_atlas_crest_emblem",
                    CenterPivot,
                    Vector4.zero,
                    ref _crestEmblem);
            }
        }

        // =====================================================================
        // Auxiliares
        // =====================================================================

        /// <summary>Retorna o carimbo ilustrado correspondente ao tipo de marco do mapa.</summary>
        public static Sprite SpriteForLandmark(KharDunLandmarkKind kind)
        {
            switch (kind)
            {
                case KharDunLandmarkKind.Crystal:
                    return CrystalStamp;
                case KharDunLandmarkKind.Pillar:
                    return PillarStamp;
                case KharDunLandmarkKind.Gate:
                    return CaveGateStamp;
                case KharDunLandmarkKind.Statue:
                    return StatueStamp;
                case KharDunLandmarkKind.Tree:
                    return TreeStamp;
                case KharDunLandmarkKind.Building:
                    return RuinTowerStamp;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Retorna o icone PNG do marcador; faz fallback limpo para <see cref="HudRightRailStyle"/>
        /// caso o ativo ainda nao esteja disponivel em <c>Resources</c>.
        /// </summary>
        public static Sprite MarkerSprite(KharDunHudMinimap.MarkerKind kind)
        {
            switch (kind)
            {
                case KharDunHudMinimap.MarkerKind.Enemy:
                    return EnemyIcon != null ? EnemyIcon : HudRightRailStyle.GlowDot;
                case KharDunHudMinimap.MarkerKind.Boss:
                    return BossSkullIcon != null ? BossSkullIcon : HudRightRailStyle.GlowDiamond;
                case KharDunHudMinimap.MarkerKind.Chest:
                    return ChestIcon != null ? ChestIcon : HudRightRailStyle.GlowDiamond;
                case KharDunHudMinimap.MarkerKind.Ally:
                    return AllyIcon != null ? AllyIcon : HudRightRailStyle.GlowDot;
                case KharDunHudMinimap.MarkerKind.Exit:
                    return ExitPortalIcon != null ? ExitPortalIcon : HudRightRailStyle.GlowDiamond;
                case KharDunHudMinimap.MarkerKind.Base:
                    return BaseCrestIcon != null ? BaseCrestIcon : HudRightRailStyle.GlowDiamond;
                case KharDunHudMinimap.MarkerKind.Mission:
                    return QuestStarIcon != null ? QuestStarIcon : HudRightRailStyle.GlowDiamond;
                case KharDunHudMinimap.MarkerKind.Checkpoint:
                    return WaypointIcon != null ? WaypointIcon : HudRightRailStyle.GlowDiamond;
                case KharDunHudMinimap.MarkerKind.JackpotCollector:
                    return HudRightRailStyle.GoldenCrystalIcon != null
                        ? HudRightRailStyle.GoldenCrystalIcon
                        : (ChestIcon != null ? ChestIcon : HudRightRailStyle.GlowDiamond);
                default:
                    return HudRightRailStyle.GlowDot;
            }
        }

        /// <summary>
        /// Pilula chanfrada procedural 64x32 (9-slice) em obsidiana com borda fina em ouro escovado.
        /// Fallback para <c>BossTag</c> / <c>BaseTag</c> / <c>JackpotTag</c> e tooltips.
        /// </summary>
        public static Sprite RoundedPillBackdrop()
        {
            if (_roundedPillBackdrop != null) return _roundedPillBackdrop;
            try
            {
                const int w = 64;
                const int h = 32;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "PD_Minimap_RoundedPillBackdrop"
                };

                var px = new Color[w * h];
                const float cx = w * 0.5f;
                const float cy = h * 0.5f;
                const float hx = 31.0f;
                const float hy = 15.0f;
                const float chamfer = 6.5f;
                const float invSqrt2 = 0.70710678f;
                const float rimThickness = 1.65f;
                const float grooveThickness = 1.0f;

                Color goldDeep = new Color(0.565f, 0.431f, 0.196f, 0.94f);
                Color grooveColor = new Color(0.016f, 0.016f, 0.016f, 0.72f);

                for (int y = 0; y < h; y++)
                {
                    float vy = (y + 0.5f) / h;
                    Color fillBase = Color.Lerp(ObsidianFill, ObsidianSoft, vy);
                    Color rimColor = vy >= 0.5f
                        ? Color.Lerp(GoldBorder, GoldBright, (vy - 0.5f) * 1.45f)
                        : Color.Lerp(goldDeep, GoldBorder, vy * 2.0f);
                    rimColor.a = 0.94f;

                    for (int x = 0; x < w; x++)
                    {
                        float sumR = 0f;
                        float sumG = 0f;
                        float sumB = 0f;
                        float sumA = 0f;

                        // 2x2 supersampling para suavizar os chanfros diagonais.
                        for (int sy = 0; sy < 2; sy++)
                        {
                            float py = y + 0.25f + sy * 0.5f;
                            float ay = Mathf.Abs(py - cy);

                            for (int sx = 0; sx < 2; sx++)
                            {
                                float pxx = x + 0.25f + sx * 0.5f;
                                float ax = Mathf.Abs(pxx - cx);

                                float dChamfer = ((ax - (hx - chamfer)) + (ay - hy)) * invSqrt2;
                                float d = Mathf.Max(Mathf.Max(ax - hx, ay - hy), dChamfer);

                                if (d > 0f) continue;

                                Color sample = fillBase;
                                if (d >= -rimThickness)
                                {
                                    sample = rimColor;
                                }
                                else if (d >= -(rimThickness + grooveThickness))
                                {
                                    sample = BlendOver(fillBase, grooveColor);
                                }
                                else if (py > cy + 2f && d >= -(rimThickness + grooveThickness + 2.0f))
                                {
                                    float sheen = 0.07f * Mathf.Clamp01((py - (cy + 2f)) / 10f);
                                    sample = BlendOver(fillBase, new Color(GoldText.r, GoldText.g, GoldText.b, sheen));
                                }

                                sumR += sample.r * sample.a;
                                sumG += sample.g * sample.a;
                                sumB += sample.b * sample.a;
                                sumA += sample.a;
                            }
                        }

                        if (sumA <= 1e-5f)
                        {
                            px[y * w + x] = new Color(0f, 0f, 0f, 0f);
                        }
                        else
                        {
                            px[y * w + x] = new Color(sumR / sumA, sumG / sumA, sumB / sumA, sumA * 0.25f);
                        }
                    }
                }

                tex.SetPixels(px);
                tex.Apply(false, true);

                var sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, w, h),
                    CenterPivot,
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(12f, 9f, 12f, 9f));
                sprite.name = tex.name;
                _roundedPillBackdrop = sprite;
                return _roundedPillBackdrop;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Barra branca arredondada procedural 16x16 (9-slice) para divisores e barra de escala.
        /// </summary>
        public static Sprite SubtleLineSprite()
        {
            if (_subtleLineSprite != null) return _subtleLineSprite;
            try
            {
                const int n = 16;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "PD_Minimap_SubtleLine"
                };

                var px = new Color[n * n];
                const float half = n * 0.5f;
                const float extent = 7.25f;
                const float radius = 3.0f;

                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float hits = 0f;
                        for (int sy = 0; sy < 2; sy++)
                        {
                            float py = y + 0.25f + sy * 0.5f - half;
                            for (int sx = 0; sx < 2; sx++)
                            {
                                float pxx = x + 0.25f + sx * 0.5f - half;
                                float d = HudRightRailStyle.RoundedBoxSdf(pxx, py, extent, extent, radius);
                                if (d <= 0f) hits += 1f;
                            }
                        }
                        px[y * n + x] = new Color(1f, 1f, 1f, hits * 0.25f);
                    }
                }

                tex.SetPixels(px);
                tex.Apply(false, true);

                var sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, n, n),
                    CenterPivot,
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(4f, 4f, 4f, 4f));
                sprite.name = tex.name;
                _subtleLineSprite = sprite;
                return _subtleLineSprite;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // =====================================================================
        // Carregamento interno seguro
        // =====================================================================

        private static Sprite LoadCached(string resourcePath, Vector2 pivot, Vector4 border, ref Sprite cache)
        {
            if (cache != null) return cache;
            try
            {
                var tex = Resources.Load<Texture2D>(resourcePath);
                if (tex == null || tex.width <= 0 || tex.height <= 0) return null;

                float maxBx = tex.width * 0.45f;
                float maxBy = tex.height * 0.45f;
                var safeBorder = new Vector4(
                    Mathf.Clamp(border.x, 0f, maxBx),
                    Mathf.Clamp(border.y, 0f, maxBy),
                    Mathf.Clamp(border.z, 0f, maxBx),
                    Mathf.Clamp(border.w, 0f, maxBy));

                var sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    pivot,
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    safeBorder);
                sprite.name = tex.name;
                cache = sprite;
                return cache;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Color BlendOver(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a <= 1e-5f) return new Color(0f, 0f, 0f, 0f);
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / a,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / a,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / a,
                a);
        }
    }
}
