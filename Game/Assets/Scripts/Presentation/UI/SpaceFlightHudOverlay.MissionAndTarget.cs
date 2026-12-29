using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Camada tática dedicada para separar visualmente:
    /// - ALVO ativo de combate (pill com ícone PNG <c>icon_space_target_lock</c> ou <c>icon_space_mission_bounty</c>,
    ///   borda carmesim / ouro / magenta-ouro e leitura numérica ESC/CASCO sob a barra de vida);
    /// - Marcadores 3D→2D de MISSÃO (<c>minimap_icon_quest_star</c> / <c>icon_space_mission_bounty</c>)
    ///   em pool reutilizável, ocultando automaticamente a nave já exibida como ALVO ativo.
    /// </summary>
    public sealed partial class SpaceFlightHudOverlay
    {
        private const string TargetBadgeIconResource = "Textures/UI/SpaceCombat/Icons/icon_space_target_lock";
        private const string MissionMarkerStarIconResource = "Textures/UI/Minimap/minimap_icon_quest_star";
        private const string MissionBadgeBountyIconResource = "Textures/UI/SpaceCombat/Icons/icon_space_mission_bounty";
        private const int MaxProjectedMissionMarkers = 8;

        private sealed class MissionMarkerSlot
        {
            public VisualElement Root;
            public VisualElement BorderFrame;
            public Image IconImg;
            public VisualElement PillWrap;
            public Label PillLbl;
            public Label DistLbl;
            public int LastDistInt = -1;
            public bool LastIsBoss;
            public bool LastInitialized;
            public string LastPillText;
        }

        private Texture2D _targetBadgeTex;
        private Texture2D _missionStarTex;
        private Texture2D _missionBountyTex;

        private VisualElement _missionMarkersLayer;
        private readonly List<MissionMarkerSlot> _missionMarkerPool = new List<MissionMarkerSlot>(MaxProjectedMissionMarkers);
        private VisualElement _lockRolePillHost;
        private VisualElement _lockRolePillWrap;
        private Image _lockRoleIconImg;
        private Label _lockHpNumericLbl;

        private bool _hasLastLockTarget;
        private SpaceMissileTargetKind _lastLockTargetKind;
        private int _lastLockTargetIndex = -1;
        private string _lastLockTargetId;
        private bool _lastLockIsMission;
        private bool _lastLockIsBoss;
        private int _lastLockHpInt = -1;
        private int _lastLockMaxHpInt = -1;
        private int _lastLockShieldInt = -1;
        private int _lastLockMaxShieldInt = -1;
        private bool _lastLockHasShield;
        private string _lastLockBadgeText;

        private bool _hudTargetLangInitialized;
        private GameLanguage _lastHudTargetLang;
        private bool _isPortugueseHudLang;
        private string _lblTarget;
        private string _lblTargetMission;
        private string _lblTargetBoss;
        private string _lblTargetMissionBoss;
        private string _lblMission;
        private string _lblMissionBoss;

        private bool EnsureTargetAndMissionLocalizedLabels()
        {
            GameLanguage activeLang = LocalizationCatalog.ActiveLanguage;
            if (_hudTargetLangInitialized && _lastHudTargetLang == activeLang)
                return false;

            _hudTargetLangInitialized = true;
            _lastHudTargetLang = activeLang;
            _isPortugueseHudLang = LocalizationCatalog.IsPortuguese(activeLang);
            _lblTarget = LocalizationCatalog.T("ALVO", "TARGET");
            _lblTargetMission = LocalizationCatalog.T("ALVO · MISSÃO", "TARGET · MISSION");
            _lblTargetBoss = LocalizationCatalog.T("ALVO · BOSS", "TARGET · BOSS");
            _lblTargetMissionBoss = LocalizationCatalog.T("ALVO · MISSÃO · BOSS", "TARGET · MISSION · BOSS");
            _lblMission = LocalizationCatalog.T("MISSÃO", "MISSION");
            _lblMissionBoss = LocalizationCatalog.T("MISSÃO · BOSS", "MISSION · BOSS");
            return true;
        }

        internal void ResetTargetLockDisplayState()
        {
            _hasLastLockTarget = false;
        }

        private bool EvaluateTargetLockSwitched(SpaceTargetLockSnapshot lockInfo)
        {
            string targetId = lockInfo.TargetId ?? string.Empty;
            string targetName = lockInfo.TargetName ?? string.Empty;

            bool switched = !_hasLastLockTarget
                || _lastLockTargetKind != lockInfo.TargetKind
                || _lastLockTargetIndex != lockInfo.TargetIndex
                || _lastLockIsMission != lockInfo.IsMissionTarget
                || _lastLockIsBoss != lockInfo.IsBoss
                || !string.Equals(_lastLockTargetId, targetId, StringComparison.Ordinal)
                || !string.Equals(_lastLockTargetName, targetName, StringComparison.Ordinal);

            if (switched)
            {
                _hasLastLockTarget = true;
                _lastLockTargetKind = lockInfo.TargetKind;
                _lastLockTargetIndex = lockInfo.TargetIndex;
                _lastLockTargetId = targetId;
                _lastLockTargetName = targetName;
                _lastLockIsMission = lockInfo.IsMissionTarget;
                _lastLockIsBoss = lockInfo.IsBoss;
            }

            return switched;
        }

        private void BuildEnhancedTargetLockElements()
        {
            if (_lockBoxRoot == null || _lockRoleBadge == null || _lockMetaStack == null) return;

            EnsureTargetAndMissionLocalizedLabels();
            _targetBadgeTex = LoadSpaceArt(TargetBadgeIconResource);
            _missionBountyTex = LoadSpaceArt(MissionBadgeBountyIconResource);

            _lockRoleBadge.RemoveFromHierarchy();

            _lockRolePillHost = new VisualElement { name = "SpaceTargetLockRolePillHost" };
            _lockRolePillHost.pickingMode = PickingMode.Ignore;
            _lockRolePillHost.style.position = Position.Absolute;
            _lockRolePillHost.style.top = -24;
            _lockRolePillHost.style.left = -86;
            _lockRolePillHost.style.width = 284;
            _lockRolePillHost.style.alignItems = Align.Center;
            _lockRolePillHost.style.justifyContent = Justify.Center;
            _lockBoxRoot.Add(_lockRolePillHost);

            _lockRolePillWrap = new VisualElement { name = "SpaceTargetLockRolePill" };
            _lockRolePillWrap.pickingMode = PickingMode.Ignore;
            _lockRolePillWrap.style.flexDirection = FlexDirection.Row;
            _lockRolePillWrap.style.alignItems = Align.Center;
            _lockRolePillWrap.style.justifyContent = Justify.Center;
            _lockRolePillWrap.style.paddingLeft = 6;
            _lockRolePillWrap.style.paddingRight = 7;
            _lockRolePillWrap.style.paddingTop = 2;
            _lockRolePillWrap.style.paddingBottom = 2;
            _lockRolePillWrap.style.borderTopLeftRadius = 5;
            _lockRolePillWrap.style.borderTopRightRadius = 5;
            _lockRolePillWrap.style.borderBottomLeftRadius = 5;
            _lockRolePillWrap.style.borderBottomRightRadius = 5;
            _lockRolePillWrap.style.borderTopWidth = 1f;
            _lockRolePillWrap.style.borderRightWidth = 1f;
            _lockRolePillWrap.style.borderBottomWidth = 1f;
            _lockRolePillWrap.style.borderLeftWidth = 1f;
            _lockRolePillWrap.style.borderTopColor = new Color(1.00f, 84f / 255f, 88f / 255f, 0.90f);
            _lockRolePillWrap.style.borderRightColor = new Color(1.00f, 84f / 255f, 88f / 255f, 0.90f);
            _lockRolePillWrap.style.borderBottomColor = new Color(1.00f, 84f / 255f, 88f / 255f, 0.90f);
            _lockRolePillWrap.style.borderLeftColor = new Color(1.00f, 84f / 255f, 88f / 255f, 0.90f);
            _lockRolePillWrap.style.backgroundColor = new Color(6f / 255f, 8f / 255f, 12f / 255f, 0.88f);
            _lockRolePillHost.Add(_lockRolePillWrap);

            _lockRoleIconImg = new Image
            {
                name = "SpaceTargetLockRoleIcon",
                image = _targetBadgeTex,
                scaleMode = ScaleMode.ScaleToFit,
                tintColor = Color.white
            };
            _lockRoleIconImg.pickingMode = PickingMode.Ignore;
            _lockRoleIconImg.style.width = 13;
            _lockRoleIconImg.style.height = 13;
            _lockRoleIconImg.style.marginRight = 4;
            _lockRoleIconImg.style.flexShrink = 0;
            _lockRolePillWrap.Add(_lockRoleIconImg);

            _lockRoleBadge.text = _lblTarget;
            _lockRoleBadge.style.position = Position.Relative;
            _lockRoleBadge.style.top = StyleKeyword.Auto;
            _lockRoleBadge.style.left = StyleKeyword.Auto;
            _lockRoleBadge.style.width = StyleKeyword.Auto;
            _lockRoleBadge.style.whiteSpace = WhiteSpace.NoWrap;
            _lockRoleBadge.style.flexShrink = 0;
            _lockRoleBadge.style.fontSize = 10;
            _lockRoleBadge.style.letterSpacing = 0.6f;
            _lockRoleBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _lockRoleBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
            _lockRoleBadge.style.color = new Color(1.00f, 84f / 255f, 88f / 255f, 0.98f);
            _lockRolePillWrap.Add(_lockRoleBadge);

            _lockHpNumericLbl = new Label { name = "SpaceTargetLockHpNumeric" };
            _lockHpNumericLbl.pickingMode = PickingMode.Ignore;
            _lockHpNumericLbl.style.fontSize = 9;
            _lockHpNumericLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _lockHpNumericLbl.style.color = Color.white;
            _lockHpNumericLbl.style.whiteSpace = WhiteSpace.NoWrap;
            _lockHpNumericLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            _lockHpNumericLbl.style.backgroundColor = new Color(4f / 255f, 4f / 255f, 6f / 255f, 0.84f);
            _lockHpNumericLbl.style.marginTop = 2;
            _lockHpNumericLbl.style.paddingLeft = 6;
            _lockHpNumericLbl.style.paddingRight = 6;
            _lockHpNumericLbl.style.paddingTop = 1;
            _lockHpNumericLbl.style.paddingBottom = 1;
            _lockHpNumericLbl.style.borderTopLeftRadius = 3;
            _lockHpNumericLbl.style.borderTopRightRadius = 3;
            _lockHpNumericLbl.style.borderBottomLeftRadius = 3;
            _lockHpNumericLbl.style.borderBottomRightRadius = 3;
            _lockHpNumericLbl.style.borderTopWidth = 0.8f;
            _lockHpNumericLbl.style.borderRightWidth = 0.8f;
            _lockHpNumericLbl.style.borderBottomWidth = 0.8f;
            _lockHpNumericLbl.style.borderLeftWidth = 0.8f;
            _lockHpNumericLbl.style.borderTopColor = new Color(1.00f, 1.00f, 1.00f, 0.16f);
            _lockHpNumericLbl.style.borderRightColor = new Color(1.00f, 1.00f, 1.00f, 0.16f);
            _lockHpNumericLbl.style.borderBottomColor = new Color(1.00f, 1.00f, 1.00f, 0.16f);
            _lockHpNumericLbl.style.borderLeftColor = new Color(1.00f, 1.00f, 1.00f, 0.16f);
            _lockHpNumericLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2.5f, color = new Color(0, 0, 0, 0.96f) };
            _lockMetaStack.Add(_lockHpNumericLbl);
        }

        private void RefreshEnhancedTargetLockBadgeAndHp(SpaceTargetLockSnapshot lockInfo, bool targetSwitched)
        {
            if (_lockRoleBadge == null) return;

            bool langChanged = EnsureTargetAndMissionLocalizedLabels();
            bool isMission = lockInfo.IsMissionTarget;
            bool isBoss = lockInfo.IsBoss;

            string badgeText;
            if (isMission && isBoss)
                badgeText = _lblTargetMissionBoss;
            else if (isMission)
                badgeText = _lblTargetMission;
            else if (isBoss)
                badgeText = _lblTargetBoss;
            else
                badgeText = _lblTarget;

            if (targetSwitched || langChanged || !string.Equals(_lastLockBadgeText, badgeText, StringComparison.Ordinal))
            {
                _lastLockBadgeText = badgeText;
                _lockRoleBadge.text = badgeText;

                Color borderColor;
                Color textColor;
                Color bgColor;
                if (isMission && isBoss)
                {
                    borderColor = new Color(1.00f, 0.84f, 0.36f, 0.94f);
                    textColor = new Color(1.00f, 0.88f, 0.42f, 1.00f);
                    bgColor = new Color(0.16f, 0.05f, 0.12f, 0.90f);
                }
                else if (isMission)
                {
                    borderColor = new Color(1.00f, 214f / 255f, 92f / 255f, 0.92f);
                    textColor = new Color(1.00f, 214f / 255f, 92f / 255f, 1.00f);
                    bgColor = new Color(0.08f, 0.06f, 0.02f, 0.90f);
                }
                else if (isBoss)
                {
                    borderColor = new Color(1.00f, 0.44f, 0.72f, 0.92f);
                    textColor = new Color(1.00f, 0.82f, 0.42f, 1.00f);
                    bgColor = new Color(0.14f, 0.04f, 0.10f, 0.90f);
                }
                else
                {
                    borderColor = new Color(1.00f, 84f / 255f, 88f / 255f, 0.90f);
                    textColor = new Color(1.00f, 84f / 255f, 88f / 255f, 0.98f);
                    bgColor = new Color(6f / 255f, 8f / 255f, 12f / 255f, 0.88f);
                }

                _lockRoleBadge.style.color = textColor;
                if (_lockRolePillWrap != null)
                {
                    _lockRolePillWrap.style.borderTopColor = borderColor;
                    _lockRolePillWrap.style.borderRightColor = borderColor;
                    _lockRolePillWrap.style.borderBottomColor = borderColor;
                    _lockRolePillWrap.style.borderLeftColor = borderColor;
                    _lockRolePillWrap.style.backgroundColor = bgColor;
                }

                if (_lockRoleIconImg != null)
                {
                    if (_targetBadgeTex == null) _targetBadgeTex = LoadSpaceArt(TargetBadgeIconResource);
                    if (_missionBountyTex == null) _missionBountyTex = LoadSpaceArt(MissionBadgeBountyIconResource);
                    Texture2D desiredTex = isMission ? (_missionBountyTex ?? _targetBadgeTex) : _targetBadgeTex;
                    if (_lockRoleIconImg.image != desiredTex)
                        _lockRoleIconImg.image = desiredTex;
                    _lockRoleIconImg.style.display = desiredTex != null ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }

            if (_lockHpNumericLbl != null)
            {
                int hpInt = Mathf.Max(0, Mathf.CeilToInt(lockInfo.Hp));
                int maxHpInt = Mathf.Max(1, Mathf.CeilToInt(lockInfo.MaxHp));
                bool hasShield = lockInfo.MaxShield > 0.1f;
                int shInt = hasShield ? Mathf.Max(0, Mathf.CeilToInt(lockInfo.Shield)) : 0;
                int maxShInt = hasShield ? Mathf.Max(1, Mathf.CeilToInt(lockInfo.MaxShield)) : 0;

                if (targetSwitched
                    || langChanged
                    || hpInt != _lastLockHpInt
                    || maxHpInt != _lastLockMaxHpInt
                    || shInt != _lastLockShieldInt
                    || maxShInt != _lastLockMaxShieldInt
                    || hasShield != _lastLockHasShield)
                {
                    _lastLockHpInt = hpInt;
                    _lastLockMaxHpInt = maxHpInt;
                    _lastLockShieldInt = shInt;
                    _lastLockMaxShieldInt = maxShInt;
                    _lastLockHasShield = hasShield;
                    if (hasShield)
                    {
                        _lockHpNumericLbl.text = _isPortugueseHudLang
                            ? $"ESC {shInt}/{maxShInt} · CASCO {hpInt}/{maxHpInt}"
                            : $"SHD {shInt}/{maxShInt} · HULL {hpInt}/{maxHpInt}";
                    }
                    else
                    {
                        _lockHpNumericLbl.text = _isPortugueseHudLang
                            ? $"CASCO {hpInt}/{maxHpInt}"
                            : $"HULL {hpInt}/{maxHpInt}";
                    }
                }
            }
        }

        private void BuildMissionMarkersLayer()
        {
            if (_tacticalLayer == null) return;

            EnsureTargetAndMissionLocalizedLabels();
            _missionStarTex = LoadSpaceArt(MissionMarkerStarIconResource);
            _missionBountyTex = LoadSpaceArt(MissionBadgeBountyIconResource);

            _missionMarkersLayer = new VisualElement { name = "SpaceMissionMarkersLayer" };
            _missionMarkersLayer.pickingMode = PickingMode.Ignore;
            _missionMarkersLayer.style.position = Position.Absolute;
            _missionMarkersLayer.style.left = 0;
            _missionMarkersLayer.style.right = 0;
            _missionMarkersLayer.style.top = 0;
            _missionMarkersLayer.style.bottom = 0;
            _missionMarkersLayer.style.overflow = Overflow.Hidden;
            _tacticalLayer.Add(_missionMarkersLayer);

            _missionMarkerPool.Clear();
            Color goldBorder = new Color(232f / 255f, 192f / 255f, 90f / 255f, 0.86f);
            Color goldFrame = new Color(232f / 255f, 192f / 255f, 90f / 255f, 0.62f);
            Color goldText = new Color(1.00f, 226f / 255f, 120f / 255f, 1.00f);
            Color goldBg = new Color(18f / 255f, 14f / 255f, 4f / 255f, 0.84f);

            for (int i = 0; i < MaxProjectedMissionMarkers; i++)
            {
                var root = new VisualElement { name = $"SpaceMissionMarker_{i}" };
                root.pickingMode = PickingMode.Ignore;
                root.style.position = Position.Absolute;
                root.style.width = 96;
                root.style.alignItems = Align.Center;
                root.style.overflow = Overflow.Visible;
                root.style.display = DisplayStyle.None;

                var iconWrap = new VisualElement();
                iconWrap.pickingMode = PickingMode.Ignore;
                iconWrap.style.width = 40;
                iconWrap.style.height = 40;
                iconWrap.style.alignItems = Align.Center;
                iconWrap.style.justifyContent = Justify.Center;
                root.Add(iconWrap);

                var borderFrame = new VisualElement();
                borderFrame.pickingMode = PickingMode.Ignore;
                borderFrame.style.position = Position.Absolute;
                borderFrame.style.width = 28;
                borderFrame.style.height = 28;
                borderFrame.style.rotate = new Rotate(Angle.Degrees(45f));
                borderFrame.style.borderTopWidth = 1f;
                borderFrame.style.borderRightWidth = 1f;
                borderFrame.style.borderBottomWidth = 1f;
                borderFrame.style.borderLeftWidth = 1f;
                borderFrame.style.borderTopColor = goldFrame;
                borderFrame.style.borderRightColor = goldFrame;
                borderFrame.style.borderBottomColor = goldFrame;
                borderFrame.style.borderLeftColor = goldFrame;
                borderFrame.style.backgroundColor = new Color(18f / 255f, 14f / 255f, 4f / 255f, 0.24f);
                borderFrame.style.borderTopLeftRadius = 3;
                borderFrame.style.borderTopRightRadius = 3;
                borderFrame.style.borderBottomLeftRadius = 3;
                borderFrame.style.borderBottomRightRadius = 3;
                iconWrap.Add(borderFrame);

                var iconImg = new Image
                {
                    image = _missionStarTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    tintColor = Color.white
                };
                iconImg.pickingMode = PickingMode.Ignore;
                iconImg.style.width = 28;
                iconImg.style.height = 28;
                iconWrap.Add(iconImg);

                var pillWrap = new VisualElement();
                pillWrap.pickingMode = PickingMode.Ignore;
                pillWrap.style.marginTop = 2;
                pillWrap.style.paddingLeft = 6;
                pillWrap.style.paddingRight = 6;
                pillWrap.style.paddingTop = 1;
                pillWrap.style.paddingBottom = 1;
                pillWrap.style.borderTopLeftRadius = 4;
                pillWrap.style.borderTopRightRadius = 4;
                pillWrap.style.borderBottomLeftRadius = 4;
                pillWrap.style.borderBottomRightRadius = 4;
                pillWrap.style.borderTopWidth = 1f;
                pillWrap.style.borderRightWidth = 1f;
                pillWrap.style.borderBottomWidth = 1f;
                pillWrap.style.borderLeftWidth = 1f;
                pillWrap.style.borderTopColor = goldBorder;
                pillWrap.style.borderRightColor = goldBorder;
                pillWrap.style.borderBottomColor = goldBorder;
                pillWrap.style.borderLeftColor = goldBorder;
                pillWrap.style.backgroundColor = goldBg;
                root.Add(pillWrap);

                var pillLbl = new Label(_lblMission);
                pillLbl.pickingMode = PickingMode.Ignore;
                pillLbl.style.fontSize = 10;
                pillLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                pillLbl.style.letterSpacing = 0.6f;
                pillLbl.style.color = goldText;
                pillLbl.style.whiteSpace = WhiteSpace.NoWrap;
                pillLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                pillLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2.5f, color = new Color(0, 0, 0, 0.96f) };
                pillWrap.Add(pillLbl);

                var distLbl = new Label();
                distLbl.pickingMode = PickingMode.Ignore;
                distLbl.style.marginTop = 1;
                distLbl.style.paddingLeft = 4;
                distLbl.style.paddingRight = 4;
                distLbl.style.fontSize = 9;
                distLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                distLbl.style.color = new Color(0.96f, 0.90f, 0.72f, 0.96f);
                distLbl.style.backgroundColor = new Color(4f / 255f, 4f / 255f, 6f / 255f, 0.74f);
                distLbl.style.borderTopLeftRadius = 3;
                distLbl.style.borderTopRightRadius = 3;
                distLbl.style.borderBottomLeftRadius = 3;
                distLbl.style.borderBottomRightRadius = 3;
                distLbl.style.whiteSpace = WhiteSpace.NoWrap;
                distLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                distLbl.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 2f, color = new Color(0, 0, 0, 0.95f) };
                root.Add(distLbl);

                _missionMarkersLayer.Add(root);
                _missionMarkerPool.Add(new MissionMarkerSlot
                {
                    Root = root,
                    BorderFrame = borderFrame,
                    IconImg = iconImg,
                    PillWrap = pillWrap,
                    PillLbl = pillLbl,
                    DistLbl = distLbl
                });
            }
        }

        private void RefreshMissionMarkersLayer(Camera cam, SpaceTargetLockSnapshot activeTarget)
        {
            if (_missionMarkersLayer == null || _flightCtrl == null) return;

            EnsureTargetAndMissionLocalizedLabels();
            var markers = _flightCtrl.ActiveMissionMarkers;
            int used = 0;

            if (cam != null && markers != null && markers.Count > 0)
            {
                if (_missionStarTex == null) _missionStarTex = LoadSpaceArt(MissionMarkerStarIconResource);
                if (_missionBountyTex == null) _missionBountyTex = LoadSpaceArt(MissionBadgeBountyIconResource);

                float pulse = 1.00f + 0.06f * Mathf.Sin(Time.unscaledTime * 3.8f);

                for (int i = 0; i < markers.Count && used < _missionMarkerPool.Count; i++)
                {
                    var marker = markers[i];
                    bool sameId = string.IsNullOrEmpty(marker.Id)
                        || string.IsNullOrEmpty(activeTarget.TargetId)
                        || string.Equals(marker.Id, activeTarget.TargetId, StringComparison.Ordinal);
                    if (activeTarget.HasTarget
                        && marker.Kind == activeTarget.TargetKind
                        && marker.Index == activeTarget.TargetIndex
                        && sameId)
                    {
                        continue;
                    }

                    if (!TryProjectWorldToPanel(cam, marker.WorldPos, out Vector2 px))
                        continue;

                    var slot = _missionMarkerPool[used++];
                    slot.Root.style.display = DisplayStyle.Flex;
                    slot.Root.style.left = px.x - 48f;
                    slot.Root.style.top = px.y - 20f;
                    slot.BorderFrame.style.scale = new Scale(new Vector3(pulse, pulse, 1f));

                    string desiredPillText = marker.IsBoss ? _lblMissionBoss : _lblMission;

                    if (!slot.LastInitialized || slot.LastIsBoss != marker.IsBoss)
                    {
                        slot.LastInitialized = true;
                        slot.LastIsBoss = marker.IsBoss;

                        Texture2D desiredTex = marker.IsBoss ? (_missionBountyTex ?? _missionStarTex) : _missionStarTex;
                        if (slot.IconImg.image != desiredTex)
                            slot.IconImg.image = desiredTex;

                        Color frameCol = marker.IsBoss
                            ? new Color(1.00f, 0.78f, 0.32f, 0.88f)
                            : new Color(232f / 255f, 192f / 255f, 90f / 255f, 0.62f);
                        slot.BorderFrame.style.borderTopColor = frameCol;
                        slot.BorderFrame.style.borderRightColor = frameCol;
                        slot.BorderFrame.style.borderBottomColor = frameCol;
                        slot.BorderFrame.style.borderLeftColor = frameCol;

                        Color pillBorder = marker.IsBoss
                            ? new Color(1.00f, 0.78f, 0.32f, 0.94f)
                            : new Color(232f / 255f, 192f / 255f, 90f / 255f, 0.86f);
                        slot.PillWrap.style.borderTopColor = pillBorder;
                        slot.PillWrap.style.borderRightColor = pillBorder;
                        slot.PillWrap.style.borderBottomColor = pillBorder;
                        slot.PillWrap.style.borderLeftColor = pillBorder;
                    }

                    if (!string.Equals(slot.LastPillText, desiredPillText, StringComparison.Ordinal))
                    {
                        slot.LastPillText = desiredPillText;
                        slot.PillLbl.text = desiredPillText;
                    }

                    int distInt = Mathf.Max(0, Mathf.RoundToInt(marker.DistanceMeters));
                    if (distInt != slot.LastDistInt)
                    {
                        slot.LastDistInt = distInt;
                        slot.DistLbl.text = $"{distInt} m";
                    }
                }
            }

            for (int i = used; i < _missionMarkerPool.Count; i++)
                _missionMarkerPool[i].Root.style.display = DisplayStyle.None;
        }
    }
}
