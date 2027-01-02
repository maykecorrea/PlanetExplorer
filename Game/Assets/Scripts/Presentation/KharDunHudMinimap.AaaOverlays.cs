using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    public sealed partial class KharDunHudMinimap
    {
        private static readonly Color TagTextBossColor = new Color(1.000f, 0.894f, 0.682f, 1f); // #FFE4AE
        private static readonly Color TagTextBaseColor = new Color(0.740f, 1.000f, 0.855f, 1f);
        private static readonly Color TagTextJackpotColor = new Color(1.000f, 0.910f, 0.580f, 1f);
        private static readonly Color TagOutlineObsidian = new Color(0.035f, 0.024f, 0.020f, 0.94f);
        private static readonly Color TagPillBossTint = new Color(0.14f, 0.05f, 0.06f, 0.92f);
        private static readonly Color TagPillBaseTint = new Color(0.05f, 0.16f, 0.11f, 0.92f);
        private static readonly Color TagPillJackpotTint = new Color(0.18f, 0.12f, 0.03f, 0.92f);
        private static readonly Color SubLabelAntiqueGold = new Color(0.965f, 0.886f, 0.627f, 0.58f);
        private static readonly Color SubLabelOutlineColor = new Color(0.030f, 0.026f, 0.020f, 0.88f);
        private static readonly Color RouteGoldA = new Color(0.965f, 0.816f, 0.447f, 0.64f); // #F6D072
        private static readonly Color RouteGoldB = new Color(1.000f, 0.949f, 0.761f, 0.98f); // #FFF2C2
        private static readonly Color TooltipTextColor = new Color(0.965f, 0.886f, 0.627f, 0.96f);

        private RectTransform _storyPoiRoot;
        private readonly List<Image> _storyPoiPool = new List<Image>(8);
        private int _lastTooltipX = int.MinValue;
        private int _lastTooltipZ = int.MinValue;
        private string _lastTooltipPoi = string.Empty;
        private bool _tooltipRaised;
        private readonly List<string> _subLabelRawCache = new List<string>(12);
        private readonly List<string> _subLabelUpperCache = new List<string>(12);

        private void BuildAaaOverlayLayers()
        {
            if (_maskRt != null)
            {
                if (_specialPoiRoot == null)
                {
                    var spGo = new GameObject("SpecialPois", typeof(RectTransform));
                    spGo.transform.SetParent(_maskRt, false);
                    _specialPoiRoot = (RectTransform)spGo.transform;
                    HudRightRailStyle.Stretch(_specialPoiRoot);
                    _specialPoiRoot.gameObject.SetActive(false);
                }

                if (_storyPoiRoot == null)
                {
                    var stGo = new GameObject("StoryPois", typeof(RectTransform));
                    stGo.transform.SetParent(_maskRt, false);
                    _storyPoiRoot = (RectTransform)stGo.transform;
                    HudRightRailStyle.Stretch(_storyPoiRoot);
                    _storyPoiRoot.gameObject.SetActive(false);
                }

                if (_subLabelRoot == null)
                {
                    var slGo = new GameObject("ZoneSubLabels", typeof(RectTransform));
                    slGo.transform.SetParent(_maskRt, false);
                    _subLabelRoot = (RectTransform)slGo.transform;
                    HudRightRailStyle.Stretch(_subLabelRoot);
                    _subLabelRoot.gameObject.SetActive(false);
                }

                SyncOverlayLayerOrder();
            }

            if (_well != null && _coordTooltipBg == null)
            {
                var pill = ResolveTagPillSprite(out float ppuMult);
                _coordTooltipBg = HudRightRailStyle.AddImage(_well, "CoordTooltip", pill, Color.white, sliced: true);
                _coordTooltipBg.raycastTarget = false;
                _coordTooltipBg.type = pill != null ? Image.Type.Sliced : Image.Type.Simple;
                _coordTooltipBg.pixelsPerUnitMultiplier = ppuMult;
                var trt = (RectTransform)_coordTooltipBg.transform;
                trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(1f, 0f);
                trt.anchoredPosition = new Vector2(-14f, 44f);
                trt.sizeDelta = new Vector2(138f, 22f);

                var tipFont = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
                _coordTooltipText = HudRightRailStyle.AddText(
                    _coordTooltipBg.transform,
                    "Label",
                    tipFont,
                    "",
                    10,
                    TooltipTextColor,
                    TextAnchor.MiddleCenter);
                _coordTooltipText.raycastTarget = false;
                _coordTooltipText.horizontalOverflow = HorizontalWrapMode.Overflow;
                _coordTooltipText.verticalOverflow = VerticalWrapMode.Truncate;
                var tipOut = _coordTooltipText.gameObject.AddComponent<Outline>();
                tipOut.effectColor = TagOutlineObsidian;
                tipOut.effectDistance = new Vector2(1f, -1f);
                HudRightRailStyle.Stretch(_coordTooltipText, 8f);
                _coordTooltipBg.gameObject.SetActive(false);
                _tooltipRaised = false;
            }

            ApplyRouteChevronSprites();
        }

        private void EnsureAaaTagBackdrops()
        {
            SyncOverlayLayerOrder();
            ApplyRouteChevronSprites();
            if (_coordTooltipBg != null) _coordTooltipBg.transform.SetAsLastSibling();

            if (_markers == null) return;

            var pill = ResolveTagPillSprite(out float ppuMult);

            while (_alwaysVisibleTagBgs.Count < _alwaysVisibleTags.Count)
                _alwaysVisibleTagBgs.Add(null);

            for (int i = 0; i < _alwaysVisibleTags.Count; i++)
            {
                var tag = _alwaysVisibleTags[i];
                if (tag == null) continue;

                tag.fontSize = 10;
                tag.resizeTextForBestFit = true;
                tag.resizeTextMinSize = 8;
                tag.resizeTextMaxSize = 10;
                tag.color = TagTextBossColor;
                tag.raycastTarget = false;
                EnsureTextOutline(tag, TagOutlineObsidian);

                if (_alwaysVisibleTagBgs[i] == null)
                {
                    _alwaysVisibleTagBgs[i] = CreateTagBackdrop(
                        "BossTagBg_" + i,
                        tag,
                        pill,
                        ppuMult,
                        TagPillBossTint);
                }
            }

            if (_baseTag != null)
            {
                // Preserva BaseTag como filho direto de Well/Mask/Markers (contrato de teste).
                _baseTag.fontSize = 10;
                _baseTag.color = TagTextBaseColor;
                _baseTag.raycastTarget = false;
                EnsureTextOutline(_baseTag, TagOutlineObsidian);

                if (_baseTagBg == null)
                {
                    _baseTagBg = CreateTagBackdrop(
                        "BaseTagBg",
                        _baseTag,
                        pill,
                        ppuMult,
                        TagPillBaseTint);
                }
            }

            if (_jackpotTag != null)
            {
                _jackpotTag.fontSize = 10;
                _jackpotTag.color = TagTextJackpotColor;
                _jackpotTag.raycastTarget = false;
                EnsureTextOutline(_jackpotTag, TagOutlineObsidian);

                if (_jackpotTagBg == null)
                {
                    _jackpotTagBg = CreateTagBackdrop(
                        "JackpotTagBg",
                        _jackpotTag,
                        pill,
                        ppuMult,
                        TagPillJackpotTint);
                }
            }
        }

        private void PositionTagPill(
            Text tag,
            Image bg,
            Vector2 anchorPos,
            float halfW,
            float halfH,
            Color pillTint,
            bool expanded)
        {
            if (tag == null)
            {
                if (bg != null && bg.gameObject.activeSelf) bg.gameObject.SetActive(false);
                return;
            }

            bool active = tag.gameObject.activeSelf && !string.IsNullOrEmpty(tag.text);
            if (!active)
            {
                if (bg != null && bg.gameObject.activeSelf) bg.gameObject.SetActive(false);
                return;
            }

            float maxW = Mathf.Max(48f, halfW * 2f - 8f);
            float minW = expanded ? 48f : 40f;
            float pillH = expanded ? 18f : 15f;

            var trt = (RectTransform)tag.transform;
            if (tag.horizontalOverflow == HorizontalWrapMode.Wrap)
                trt.sizeDelta = new Vector2(Mathf.Max(32f, maxW - 10f), pillH);

            float measuredW = tag.preferredWidth;
            if (float.IsNaN(measuredW) || measuredW < 1f)
                measuredW = tag.text.Length * 5.6f;

            float pillW = Mathf.Clamp(measuredW + 16f, minW, maxW);
            float maxX = Mathf.Max(0f, halfW - pillW * 0.5f - 2f);
            float maxY = Mathf.Max(0f, halfH - pillH * 0.5f - 2f);
            Vector2 clamped = new Vector2(
                Mathf.Clamp(anchorPos.x, -maxX, maxX),
                Mathf.Clamp(anchorPos.y, -maxY, maxY));

            trt.sizeDelta = new Vector2(Mathf.Max(28f, pillW - 10f), pillH);
            trt.anchoredPosition = clamped;

            if (bg != null)
            {
                var brt = (RectTransform)bg.transform;
                brt.sizeDelta = new Vector2(pillW, pillH);
                brt.anchoredPosition = clamped;
                bg.color = ResolveTagPillTint(pillTint, bg.sprite);
                if (!bg.gameObject.activeSelf) bg.gameObject.SetActive(true);
            }
        }

        private void UpdateAaaSpecialPois(
            WalkGridNavGraph nav,
            Func<float, float, Vector2> toLocal,
            float pxPerCell,
            float halfW,
            float halfH,
            bool expanded)
        {
            if (_specialPoiRoot == null && _storyPoiRoot == null) return;

            if (!expanded || nav == null || _src == null)
            {
                DeactivatePoiLayer(_specialPoiRoot, _specialPoiPool);
                DeactivatePoiLayer(_storyPoiRoot, _storyPoiPool);
                return;
            }

            SyncOverlayLayerOrder();

            KharDunMinimapCrateraLandmarks.CollectSpecialPois(_src.ZoneTitle, _src.IsCave, _specialPois);
            if (_specialPois.Count == 0)
            {
                DeactivatePoiLayer(_specialPoiRoot, _specialPoiPool);
                DeactivatePoiLayer(_storyPoiRoot, _storyPoiPool);
                return;
            }

            if (_specialPoiRoot != null && !_specialPoiRoot.gameObject.activeSelf)
                _specialPoiRoot.gameObject.SetActive(true);
            if (_storyPoiRoot != null && !_storyPoiRoot.gameObject.activeSelf)
                _storyPoiRoot.gameObject.SetActive(true);

            float pxPerMeter = pxPerCell / Mathf.Max(0.01f, nav.TileSize);
            int usedTerrain = 0;
            int usedStory = 0;

            for (int i = 0; i < _specialPois.Count; i++)
            {
                var poi = _specialPois[i];
                var sp = ResolveSpecialPoiSprite(poi.Kind);
                if (sp == null) continue;

                bool isStory = IsStorySpecialPoi(poi.Kind);
                bool revealed = IsRevealed(nav, poi.WorldX, poi.WorldZ);
                if (!isStory && !revealed) continue;

                float widthM = poi.WidthMeters > 0.1f ? poi.WidthMeters : 16f;
                float heightM = poi.HeightMeters > 0.1f ? poi.HeightMeters : widthM;
                float w = Mathf.Clamp(widthM * pxPerMeter, 22f, 128f);
                float h = Mathf.Clamp(heightM * pxPerMeter, 22f, 128f);

                Vector2 p = toLocal(poi.WorldX, poi.WorldZ);
                if (p.x < -halfW - w || p.x > halfW + w || p.y < -halfH - h || p.y > halfH + h)
                    continue;

                Image img;
                if (isStory && _storyPoiRoot != null)
                {
                    img = GetOrCreatePoiImage(_storyPoiRoot, _storyPoiPool, "StoryPoi_" + usedStory, usedStory);
                    usedStory++;
                }
                else if (_specialPoiRoot != null)
                {
                    img = GetOrCreatePoiImage(_specialPoiRoot, _specialPoiPool, "SpecialPoi_" + usedTerrain, usedTerrain);
                    usedTerrain++;
                }
                else
                {
                    continue;
                }

                if (img.sprite != sp) img.sprite = sp;

                var rt = (RectTransform)img.transform;
                float pivX = sp.rect.width > 1f ? sp.pivot.x / sp.rect.width : 0.5f;
                float pivY = sp.rect.height > 1f ? sp.pivot.y / sp.rect.height : 0.5f;
                rt.pivot = new Vector2(pivX, pivY);
                rt.anchoredPosition = p;
                rt.sizeDelta = new Vector2(w, h);
                rt.localEulerAngles = new Vector3(0f, 0f, poi.RotationDeg);

                Color c = Color.white;
                if (poi.Kind == KharDunSpecialPoiKind.Mesa)
                    c.a = 0.92f;
                else
                    c.a = revealed ? 1.0f : 0.88f;
                img.color = c;

                if (!img.gameObject.activeSelf) img.gameObject.SetActive(true);
            }

            DisableUnusedImages(_specialPoiPool, usedTerrain);
            DisableUnusedImages(_storyPoiPool, usedStory);
        }

        private void UpdateAaaZoneSubLabels(
            Func<float, float, Vector2> toLocal,
            float halfW,
            float halfH,
            bool expanded)
        {
            if (_subLabelRoot == null) return;

            if (!expanded || _src == null)
            {
                if (_subLabelRoot.gameObject.activeSelf) _subLabelRoot.gameObject.SetActive(false);
                DisableUnusedTexts(_subLabelPool, 0);
                return;
            }

            KharDunMinimapCrateraLandmarks.CollectZoneSubLabels(_src.ZoneTitle, _src.IsCave, _subLabels);
            if (_subLabels.Count == 0)
            {
                if (_subLabelRoot.gameObject.activeSelf) _subLabelRoot.gameObject.SetActive(false);
                DisableUnusedTexts(_subLabelPool, 0);
                return;
            }

            SyncOverlayLayerOrder();
            if (!_subLabelRoot.gameObject.activeSelf) _subLabelRoot.gameObject.SetActive(true);

            Font labelFont = PartyUiKit.TitleFont != null ? PartyUiKit.TitleFont : _font;
            int fontSize = Mathf.Clamp(Mathf.RoundToInt(10.5f + _userZoom * 0.65f), 11, 13);
            int used = 0;

            for (int i = 0; i < _subLabels.Count; i++)
            {
                var item = _subLabels[i];
                if (string.IsNullOrWhiteSpace(item.Text)) continue;

                Vector2 p = toLocal(item.WorldX, item.WorldZ);
                if (p.x < -halfW + 46f || p.x > halfW - 46f || p.y < -halfH + 26f || p.y > halfH - 36f)
                    continue;

                string raw = item.Text;
                while (_subLabelRawCache.Count <= i)
                {
                    _subLabelRawCache.Add(null);
                    _subLabelUpperCache.Add(null);
                }
                string upper;
                if (string.Equals(_subLabelRawCache[i], raw, StringComparison.Ordinal) && _subLabelUpperCache[i] != null)
                {
                    upper = _subLabelUpperCache[i];
                }
                else
                {
                    upper = raw.Trim().ToUpperInvariant();
                    _subLabelRawCache[i] = raw;
                    _subLabelUpperCache[i] = upper;
                }

                var lbl = GetOrCreateSubLabel(used, labelFont);
                used++;
                lbl.supportRichText = true;
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                lbl.verticalOverflow = VerticalWrapMode.Overflow;
                string lvlLine = TryFormatRegionalSubZoneLevelLine(item.WorldX, item.WorldZ);
                string finalText = string.IsNullOrEmpty(lvlLine) ? upper : string.Concat(upper, "\n", lvlLine);
                if (!string.Equals(lbl.text, finalText, StringComparison.Ordinal))
                    lbl.text = finalText;
                lbl.fontSize = fontSize;
                lbl.color = SubLabelAntiqueGold;
                ((RectTransform)lbl.transform).anchoredPosition = p;
                if (!lbl.gameObject.activeSelf) lbl.gameObject.SetActive(true);
            }

            DisableUnusedTexts(_subLabelPool, used);
        }

        private void UpdateAaaRouteRibbon(
            WalkGridNavGraph nav,
            Func<float, float, Vector2> toLocal,
            Vector2 missionLocalPos,
            float halfW,
            float halfH)
        {
            int used = 0;
            if (_hasActiveMission && _missionPathPoints.Count >= 2 && _missionPathDots.Count > 0)
            {
                bool expanded = _mode == KharDunMinimapMode.Expanded;
                float minGoalDist = expanded ? 28f : 24f;
                if (missionLocalPos.magnitude >= minGoalDist)
                {
                    float now = Application.isPlaying ? Time.unscaledTime : 0.35f;
                    int maxDots = _missionPathDots.Count;
                    float limW = Mathf.Max(8f, halfW - 9f);
                    float limH = Mathf.Max(8f, halfH - 11f);
                    float spacingPx = expanded ? 16f : 12f;
                    float heroClearancePx = expanded ? 18f : 14f;
                    float missionClearancePx = expanded ? 20f : 16f;
                    float flowSpeedPx = expanded ? 22f : 18f;

                    var chevronSp = KharDunMapVisualAssets.RouteChevron;
                    bool hasChevron = chevronSp != null;
                    var sprite = hasChevron ? chevronSp : HudRightRailStyle.GlowDot;
                    float baseSize = hasChevron
                        ? (expanded ? 11.5f : 9.0f)
                        : (expanded ? 5.6f : 4.6f);
                    float pulseAmp = hasChevron
                        ? (expanded ? 2.2f : 1.5f)
                        : 1.2f;

                    float carry = (now * flowSpeedPx) % spacingPx;
                    Vector2 prev = toLocal(_missionPathPoints[0].X, _missionPathPoints[0].Z);

                    for (int i = 1; i < _missionPathPoints.Count && used < maxDots; i++)
                    {
                        Vector2 curr = toLocal(_missionPathPoints[i].X, _missionPathPoints[i].Z);
                        Vector2 seg = curr - prev;
                        float segLen = seg.magnitude;
                        if (segLen < 0.25f)
                        {
                            prev = curr;
                            continue;
                        }

                        Vector2 dir = seg / segLen;
                        float angleDeg = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                        float d = carry;

                        while (d <= segLen && used < maxDots)
                        {
                            Vector2 p = prev + dir * d;
                            float heroDist = p.magnitude;
                            float goalDist = Vector2.Distance(p, missionLocalPos);
                            if (Mathf.Abs(p.x) <= limW && Mathf.Abs(p.y) <= limH
                                && heroDist >= heroClearancePx
                                && goalDist >= missionClearancePx)
                            {
                                var dot = _missionPathDots[used];
                                if (dot.sprite != sprite) dot.sprite = sprite;
                                dot.preserveAspect = true;
                                dot.raycastTarget = false;
                                if (!dot.gameObject.activeSelf) dot.gameObject.SetActive(true);

                                var rt = (RectTransform)dot.transform;
                                rt.anchoredPosition = p;
                                rt.localEulerAngles = hasChevron ? new Vector3(0f, 0f, -angleDeg) : Vector3.zero;

                                float wave = 0.5f + 0.5f * Mathf.Sin(now * 5.2f - used * 0.60f);
                                float sz = baseSize + wave * pulseAmp;
                                rt.sizeDelta = new Vector2(sz, sz);

                                float fadeHero = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(heroClearancePx, heroClearancePx + 26f, heroDist));
                                float fadeGoal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(missionClearancePx, missionClearancePx + 30f, goalDist));
                                Color c = Color.Lerp(RouteGoldA, RouteGoldB, wave);
                                c.a *= fadeHero * fadeGoal;
                                dot.color = c;
                                used++;
                            }
                            d += spacingPx;
                        }

                        carry = d - segLen;
                        prev = curr;
                    }
                }
            }

            ActiveMissionPathDotCount = used;
            DisableUnusedImages(_missionPathDots, used);
        }

        private void UpdateAaaHoverTooltip(
            WalkGridNavGraph nav,
            Vector2 localPos,
            bool inside,
            bool expanded)
        {
            if (_coordTooltipBg == null || _coordTooltipText == null) return;

            bool show = expanded && inside && !_dragging && nav != null;
            if (!show)
            {
                if (_coordTooltipBg.gameObject.activeSelf) _coordTooltipBg.gameObject.SetActive(false);
                return;
            }
            if (!_tooltipRaised)
            {
                _tooltipRaised = true;
                _coordTooltipBg.transform.SetAsLastSibling();
            }

            float ppc = Mathf.Max(0.01f, _expFit * _userZoom);
            float centerCellX = nav.Width * 0.5f + _pan.x;
            float centerCellY = nav.Height * 0.5f + _pan.y;
            float worldX = nav.OriginX + (centerCellX + localPos.x / ppc) * nav.TileSize;
            float worldZ = nav.OriginZ + (centerCellY + localPos.y / ppc) * nav.TileSize;

            string nearestPoi = string.Empty;
            float bestDistSq = 18f * 18f;
            for (int i = 0; i < _specialPois.Count; i++)
            {
                var poi = _specialPois[i];
                if (string.IsNullOrWhiteSpace(poi.Label)) continue;
                float dx = poi.WorldX - worldX;
                float dz = poi.WorldZ - worldZ;
                float d2 = dx * dx + dz * dz;
                if (d2 <= bestDistSq)
                {
                    bestDistSq = d2;
                    nearestPoi = poi.Label.Trim().ToUpperInvariant();
                }
            }

            int rx = Mathf.RoundToInt(worldX);
            int rz = Mathf.RoundToInt(worldZ);
            if (rx != _lastTooltipX || rz != _lastTooltipZ || !string.Equals(nearestPoi, _lastTooltipPoi, StringComparison.Ordinal))
            {
                _lastTooltipX = rx;
                _lastTooltipZ = rz;
                _lastTooltipPoi = nearestPoi;

                _coordTooltipText.text = string.IsNullOrEmpty(nearestPoi)
                    ? string.Concat("X: ", rx, "m  Z: ", rz, "m")
                    : string.Concat(nearestPoi, "  |  ", rx, "m, ", rz, "m");

                float prefW = _coordTooltipText.preferredWidth;
                float boxW = Mathf.Clamp(prefW + 24f, 122f, 280f);
                var trt = (RectTransform)_coordTooltipBg.transform;
                trt.sizeDelta = new Vector2(boxW, 22f);
            }

            if (!_coordTooltipBg.gameObject.activeSelf)
                _coordTooltipBg.gameObject.SetActive(true);
        }

        private void SyncOverlayLayerOrder()
        {
            if (_maskRt == null) return;

            if (_specialPoiRoot != null && _lmRoot != null)
            {
                int targetIdx = _lmRoot.GetSiblingIndex() + 1;
                if (_fog != null)
                {
                    int fogIdx = _fog.transform.GetSiblingIndex();
                    if (targetIdx > fogIdx) targetIdx = fogIdx;
                }
                if (_specialPoiRoot.GetSiblingIndex() != targetIdx)
                    _specialPoiRoot.SetSiblingIndex(targetIdx);
            }

            if (_storyPoiRoot != null && _fog != null)
            {
                int afterFog = _fog.transform.GetSiblingIndex() + 1;
                if (_storyPoiRoot.GetSiblingIndex() < afterFog)
                    _storyPoiRoot.SetSiblingIndex(afterFog);
                if (_markers != null)
                {
                    int markersIdx = _markers.GetSiblingIndex();
                    if (_storyPoiRoot.GetSiblingIndex() >= markersIdx)
                        _storyPoiRoot.SetSiblingIndex(Mathf.Max(0, markersIdx - 1));
                }
            }

            if (_subLabelRoot != null && _markers != null)
            {
                int desired = _markers.GetSiblingIndex();
                if (_subLabelRoot.GetSiblingIndex() > desired)
                    _subLabelRoot.SetSiblingIndex(Mathf.Max(0, desired - 1));
                else if (_fog != null && _subLabelRoot.GetSiblingIndex() <= _fog.transform.GetSiblingIndex())
                    _subLabelRoot.SetSiblingIndex(Mathf.Max(0, desired - 1));
            }
        }

        private void ApplyRouteChevronSprites()
        {
            var chevron = KharDunMapVisualAssets.RouteChevron;
            if (chevron == null) return;
            for (int i = 0; i < _missionPathDots.Count; i++)
            {
                var dot = _missionPathDots[i];
                if (dot == null) continue;
                if (dot.sprite != chevron) dot.sprite = chevron;
                dot.preserveAspect = true;
                dot.raycastTarget = false;
            }
        }

        private Image CreateTagBackdrop(
            string name,
            Text tag,
            Sprite pillSprite,
            float ppuMult,
            Color tint)
        {
            var bg = HudRightRailStyle.AddImage(
                _markers,
                name,
                pillSprite,
                ResolveTagPillTint(tint, pillSprite),
                sliced: true);
            bg.raycastTarget = false;
            bg.type = pillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = ppuMult;
            var brt = (RectTransform)bg.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(64f, 16f);
            brt.SetSiblingIndex(tag.transform.GetSiblingIndex());
            bg.gameObject.SetActive(false);
            return bg;
        }

        private Image GetOrCreatePoiImage(RectTransform parent, List<Image> pool, string name, int index)
        {
            while (pool.Count <= index)
            {
                var img = HudRightRailStyle.AddImage(parent, name, null, Color.white, sliced: false);
                img.raycastTarget = false;
                img.preserveAspect = true;
                var rt = (RectTransform)img.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                img.gameObject.SetActive(false);
                pool.Add(img);
            }
            return pool[index];
        }

        private Text GetOrCreateSubLabel(int index, Font font)
        {
            while (_subLabelPool.Count <= index)
            {
                var lbl = HudRightRailStyle.AddText(
                    _subLabelRoot,
                    "ZoneSubLbl_" + _subLabelPool.Count,
                    font,
                    "",
                    12,
                    SubLabelAntiqueGold,
                    TextAnchor.MiddleCenter,
                    FontStyle.Normal);
                lbl.raycastTarget = false;
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                lbl.verticalOverflow = VerticalWrapMode.Overflow;
                EnsureTextOutline(lbl, SubLabelOutlineColor);
                var rt = (RectTransform)lbl.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(220f, 22f);
                lbl.gameObject.SetActive(false);
                _subLabelPool.Add(lbl);
            }
            var target = _subLabelPool[index];
            if (font != null && target.font != font) target.font = font;
            return target;
        }

        private static Sprite ResolveTagPillSprite(out float ppuMult)
        {
            var pill = KharDunMapVisualAssets.PillBadge;
            if (pill != null)
            {
                ppuMult = 3.2f;
                return pill;
            }
            var fallback = KharDunMapVisualAssets.RoundedPillBackdrop();
            if (fallback != null)
            {
                ppuMult = 1.6f;
                return fallback;
            }
            ppuMult = 1f;
            return HudRightRailStyle.Chip;
        }

        private static Color ResolveTagPillTint(Color requested, Sprite sprite)
        {
            // PillBadge e RoundedPillBackdrop ja possuem interior obsidiana escuro e aro dourado;
            // multiplicar por RGB muito baixo apagaria o aro metalico, entao preservamos o brilho da moldura.
            bool isPreDarkened = sprite != null
                && (sprite == KharDunMapVisualAssets.PillBadge
                    || sprite == KharDunMapVisualAssets.RoundedPillBackdrop());
            if (!isPreDarkened) return requested;

            float maxC = Mathf.Max(requested.r, Mathf.Max(requested.g, requested.b));
            if (maxC >= 0.65f) return requested;
            if (maxC <= 0.001f) return new Color(1f, 1f, 1f, requested.a);

            Color normalized = new Color(requested.r / maxC, requested.g / maxC, requested.b / maxC, 1f);
            Color lifted = Color.Lerp(Color.white, normalized, 0.36f);
            lifted.a = requested.a;
            return lifted;
        }

        private static Sprite ResolveSpecialPoiSprite(KharDunSpecialPoiKind kind)
        {
            switch (kind)
            {
                case KharDunSpecialPoiKind.CrashedShip: return KharDunMapVisualAssets.ShipStamp;
                case KharDunSpecialPoiKind.Oasis: return KharDunMapVisualAssets.OasisStamp;
                case KharDunSpecialPoiKind.CaveGate: return KharDunMapVisualAssets.CaveGateStamp;
                case KharDunSpecialPoiKind.Camp: return KharDunMapVisualAssets.CampStamp;
                case KharDunSpecialPoiKind.RuinTower: return KharDunMapVisualAssets.RuinTowerStamp;
                case KharDunSpecialPoiKind.Mesa: return KharDunMapVisualAssets.MesaStamp;
                default: return null;
            }
        }

        private static bool IsStorySpecialPoi(KharDunSpecialPoiKind kind)
        {
            return kind == KharDunSpecialPoiKind.CrashedShip
                || kind == KharDunSpecialPoiKind.Oasis
                || kind == KharDunSpecialPoiKind.CaveGate
                || kind == KharDunSpecialPoiKind.Camp;
        }

        private static void EnsureTextOutline(Text text, Color color)
        {
            if (text == null) return;
            var outline = text.GetComponent<Outline>();
            if (outline == null) outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(1f, -1f);
        }

        private static void DeactivatePoiLayer(RectTransform root, List<Image> pool)
        {
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            DisableUnusedImages(pool, 0);
        }

        private static void DisableUnusedImages(List<Image> pool, int startIndex)
        {
            for (int i = startIndex; i < pool.Count; i++)
            {
                if (pool[i] != null && pool[i].gameObject.activeSelf)
                    pool[i].gameObject.SetActive(false);
            }
        }

        private static void DisableUnusedTexts(List<Text> pool, int startIndex)
        {
            for (int i = startIndex; i < pool.Count; i++)
            {
                if (pool[i] != null && pool[i].gameObject.activeSelf)
                    pool[i].gameObject.SetActive(false);
            }
        }
    }
}
