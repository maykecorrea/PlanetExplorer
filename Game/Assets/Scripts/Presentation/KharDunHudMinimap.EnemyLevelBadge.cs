using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Selo superior direito com o nivel medio dos inimigos vivos do mapa expandido
    /// (obsidiana + filigrana em ouro escovado + icone PNG real) e linha regional
    /// de nivel para os rotulos de sub-zona.
    /// </summary>
    public sealed partial class KharDunHudMinimap
    {
        private RectTransform _enemyAvgBadgeHost;
        private Image _enemyAvgBadgeBg;
        private Image _enemyAvgBadgeHalo;
        private Image _enemyAvgBadgeIcon;
        private Text _enemyAvgBadgeText;
        private readonly List<MapEnemyLevelSample> _enemyLevelSamples = new List<MapEnemyLevelSample>(64);
        private MapEnemyLevelSummary _enemyLevelSummary;
        private MapEnemyThreatTier _enemyThreatTier = MapEnemyThreatTier.Neutral;
        private string _lastEnemyBadgeRichText = string.Empty;
        private bool _enemyLevelBadgeDirty = true;
        private int _enemySamplesVersion;
        private Color _enemyAvgBadgeAccent = KharDunMapVisualAssets.GoldBright;

        public MapEnemyLevelSummary CurrentEnemyLevelSummary => _enemyLevelSummary;
        public RectTransform EnemyAvgLevelBadgeHost => _enemyAvgBadgeHost;

        private void BuildAaaEnemyLevelBadge()
        {
            if (_well == null || _enemyAvgBadgeHost != null) return;

            var hostGo = new GameObject("AaaEnemyAvgLevelBadge", typeof(RectTransform));
            hostGo.transform.SetParent(_well, false);
            _enemyAvgBadgeHost = (RectTransform)hostGo.transform;
            _enemyAvgBadgeHost.anchorMin = _enemyAvgBadgeHost.anchorMax = _enemyAvgBadgeHost.pivot = new Vector2(1f, 1f);
            _enemyAvgBadgeHost.anchoredPosition = new Vector2(-98f, -12f);
            _enemyAvgBadgeHost.sizeDelta = new Vector2(174f, 30f);

            var pillSp = KharDunMapVisualAssets.PillBadge != null
                ? KharDunMapVisualAssets.PillBadge
                : KharDunMapVisualAssets.RoundedPillBackdrop();
            _enemyAvgBadgeBg = HudRightRailStyle.AddImage(
                _enemyAvgBadgeHost,
                "Backdrop",
                pillSp,
                new Color(1f, 1f, 1f, 0.88f),
                sliced: pillSp != null);
            _enemyAvgBadgeBg.raycastTarget = false;
            if (pillSp != null)
            {
                _enemyAvgBadgeBg.type = Image.Type.Sliced;
                _enemyAvgBadgeBg.pixelsPerUnitMultiplier = 2.4f;
                _enemyAvgBadgeBg.fillCenter = true;
                _enemyAvgBadgeBg.color = new Color(1f, 1f, 1f, 0.88f);
            }
            else
            {
                _enemyAvgBadgeBg.type = Image.Type.Simple;
                _enemyAvgBadgeBg.color = new Color(
                    KharDunMapVisualAssets.ObsidianFill.r,
                    KharDunMapVisualAssets.ObsidianFill.g,
                    KharDunMapVisualAssets.ObsidianFill.b,
                    0.88f);
            }
            HudRightRailStyle.Stretch(_enemyAvgBadgeBg, 0f);

            var lineSp = KharDunMapVisualAssets.SubtleLineSprite();
            var goldHairline = new Color(
                KharDunMapVisualAssets.GoldBorder.r,
                KharDunMapVisualAssets.GoldBorder.g,
                KharDunMapVisualAssets.GoldBorder.b,
                0.34f);

            var topLine = HudRightRailStyle.AddImage(
                _enemyAvgBadgeHost,
                "TopFiligree",
                lineSp,
                goldHairline,
                sliced: lineSp != null);
            topLine.raycastTarget = false;
            var tlRt = (RectTransform)topLine.transform;
            tlRt.anchorMin = new Vector2(0f, 1f);
            tlRt.anchorMax = new Vector2(1f, 1f);
            tlRt.pivot = new Vector2(0.5f, 1f);
            tlRt.offsetMin = new Vector2(14f, -2f);
            tlRt.offsetMax = new Vector2(-14f, -1f);

            var bottomLine = HudRightRailStyle.AddImage(
                _enemyAvgBadgeHost,
                "BottomFiligree",
                lineSp,
                goldHairline,
                sliced: lineSp != null);
            bottomLine.raycastTarget = false;
            var blRt = (RectTransform)bottomLine.transform;
            blRt.anchorMin = new Vector2(0f, 0f);
            blRt.anchorMax = new Vector2(1f, 0f);
            blRt.pivot = new Vector2(0.5f, 0f);
            blRt.offsetMin = new Vector2(14f, 1f);
            blRt.offsetMax = new Vector2(-14f, 2f);

            _enemyAvgBadgeHalo = HudRightRailStyle.AddImage(
                _enemyAvgBadgeHost,
                "ThreatHalo",
                HudRightRailStyle.GlowDot,
                new Color(KharDunMapVisualAssets.GoldBright.r, KharDunMapVisualAssets.GoldBright.g, KharDunMapVisualAssets.GoldBright.b, 0.22f),
                sliced: false);
            _enemyAvgBadgeHalo.raycastTarget = false;
            HudRightRailStyle.Place(
                _enemyAvgBadgeHalo,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(18f, 0f),
                new Vector2(22f, 22f));

            var enemySp = KharDunMapVisualAssets.EnemyIcon != null
                ? KharDunMapVisualAssets.EnemyIcon
                : HudRightRailStyle.GlowDot;
            _enemyAvgBadgeIcon = HudRightRailStyle.AddImage(
                _enemyAvgBadgeHost,
                "EnemyIcon",
                enemySp,
                Color.white,
                sliced: false);
            _enemyAvgBadgeIcon.preserveAspect = true;
            _enemyAvgBadgeIcon.raycastTarget = false;
            HudRightRailStyle.Place(
                _enemyAvgBadgeIcon,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(18f, 0f),
                new Vector2(14f, 14f));

            var divider = HudRightRailStyle.AddImage(
                _enemyAvgBadgeHost,
                "VerticalDivider",
                lineSp,
                goldHairline,
                sliced: lineSp != null);
            divider.raycastTarget = false;
            HudRightRailStyle.Place(
                divider,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(33f, 0f),
                new Vector2(1f, 14f));

            var bodyFont = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
            _enemyAvgBadgeText = HudRightRailStyle.AddText(
                _enemyAvgBadgeHost,
                "Label",
                bodyFont,
                string.Empty,
                11,
                KharDunMapVisualAssets.GoldText,
                TextAnchor.MiddleLeft,
                FontStyle.Normal);
            _enemyAvgBadgeText.supportRichText = true;
            _enemyAvgBadgeText.alignment = TextAnchor.MiddleLeft;
            _enemyAvgBadgeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _enemyAvgBadgeText.verticalOverflow = VerticalWrapMode.Overflow;
            _enemyAvgBadgeText.raycastTarget = false;
            EnsureOutlineAndShadow(
                _enemyAvgBadgeText,
                new Color(0.012f, 0.016f, 0.032f, 0.94f),
                new Vector2(1f, -1f),
                new Color(0f, 0f, 0f, 0.88f),
                new Vector2(1f, -1f));
            var labelRt = (RectTransform)_enemyAvgBadgeText.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.pivot = new Vector2(0.5f, 0.5f);
            labelRt.offsetMin = new Vector2(40f, 0f);
            labelRt.offsetMax = new Vector2(-12f, 0f);

            _enemyAvgBadgeHost.gameObject.SetActive(false);
        }

        private void RefreshEnemyAvgLevelSnapshot()
        {
            _enemyLevelSamples.Clear();
            if (_scratch != null)
            {
                for (int i = 0; i < _scratch.Count; i++)
                {
                    var m = _scratch[i];
                    if ((m.Kind == MarkerKind.Enemy || m.Kind == MarkerKind.Boss) && m.Level > 0)
                        _enemyLevelSamples.Add(new MapEnemyLevelSample(m.WorldX, m.WorldZ, m.Level));
                }
            }

            var nextSummary = MapEnemyLevelRules.SummarizeLevels(_enemyLevelSamples);
            int heroLevel = (_src is IKharDunHeroLevelSource hls) ? hls.HeroLevel : 0;
            var nextTier = MapEnemyLevelRules.ClassifyThreatTier(nextSummary.AverageLevel, heroLevel);

            _enemyLevelSummary = nextSummary;
            _enemyThreatTier = nextTier;
            _enemySamplesVersion++;
            _enemyLevelBadgeDirty = true;
        }

        private void ApplyAaaEnemyLevelBadgeMode(bool expanded)
        {
            _enemyLevelBadgeDirty = true;
            SyncEnemyAvgLevelBadgeVisual(expanded);
        }

        private void UpdateAaaEnemyLevelBadgeTick(float tNow, bool expanded)
        {
            if (_enemyLevelBadgeDirty)
                SyncEnemyAvgLevelBadgeVisual(expanded);

            if (_enemyAvgBadgeHost != null && _enemyAvgBadgeHost.gameObject.activeSelf && _enemyAvgBadgeHalo != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(tNow * 1.6f);
                Color haloColor = _enemyAvgBadgeAccent;
                haloColor.a = Mathf.Lerp(0.15f, 0.28f, pulse);
                _enemyAvgBadgeHalo.color = haloColor;
            }
        }

        private void SyncEnemyAvgLevelBadgeVisual(bool expanded)
        {
            _enemyLevelBadgeDirty = false;
            if (_enemyAvgBadgeHost == null) return;

            bool show = expanded && _enemyLevelSummary.HasData;
            if (_enemyAvgBadgeHost.gameObject.activeSelf != show)
                _enemyAvgBadgeHost.gameObject.SetActive(show);
            if (!show) return;

            string rich = MapEnemyLevelRules.FormatMapBadgeRichText(
                _enemyLevelSummary,
                _enemyThreatTier,
                GameSettingsManager.CurrentLanguage);
            if (_enemyAvgBadgeText != null && !string.Equals(rich, _lastEnemyBadgeRichText, StringComparison.Ordinal))
            {
                _lastEnemyBadgeRichText = rich;
                _enemyAvgBadgeText.text = rich;
                float prefW = _enemyAvgBadgeText.preferredWidth;
                if (float.IsNaN(prefW) || prefW < 1f) prefW = 90f;
                _enemyAvgBadgeHost.sizeDelta = new Vector2(Mathf.Clamp(prefW + 54f, 144f, 254f), 30f);
            }

            if (!ColorUtility.TryParseHtmlString(MapEnemyLevelRules.GetAccentHex(_enemyThreatTier), out Color accent))
                accent = KharDunMapVisualAssets.GoldBright;
            _enemyAvgBadgeAccent = accent;

            if (_enemyAvgBadgeHalo != null)
                _enemyAvgBadgeHalo.color = new Color(accent.r, accent.g, accent.b, 0.22f);

            if (_enemyAvgBadgeIcon != null)
            {
                _enemyAvgBadgeIcon.color = KharDunMapVisualAssets.EnemyIcon != null
                    ? Color.Lerp(Color.white, accent, 0.22f)
                    : accent;
            }

            if (_coordTooltipBg != null)
                _coordTooltipBg.transform.SetAsLastSibling();
        }

        private string TryFormatRegionalSubZoneLevelLine(float worldX, float worldZ)
        {
            if (_enemyLevelSamples.Count == 0) return string.Empty;
            var regional = MapEnemyLevelRules.SummarizeRegionalLevels(_enemyLevelSamples, worldX, worldZ);
            if (!regional.HasData) return string.Empty;
            return MapEnemyLevelRules.FormatSubZoneLevelLineRichText(regional, GameSettingsManager.CurrentLanguage);
        }
    }
}
