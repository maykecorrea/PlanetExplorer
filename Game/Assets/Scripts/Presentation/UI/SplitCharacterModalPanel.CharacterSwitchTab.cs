using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class SplitCharacterModalPanel
    {
        private string _lastObservedSwitchUnitId;
        private bool _hasObservedOpenUnit;
        private VisualElement _tabBlockerOverlayRef;
        private VisualElement _characterSwitchBanner;
        private Label _characterSwitchBannerTitle;
        private Label _characterSwitchBannerHint;
        private float _characterSwitchBannerTimer;

        internal void TickCharacterSwitchBannerAndTabKey()
        {
            if (!IsOpen)
            {
                ResetCharacterSwitchObservationOnClosed();
                return;
            }

            EnsureTabKeyBlockerRegisteredOnOverlay();
            TickCharacterSwitchBannerTimer();

            // Unit-change observer covers roster chips, "Selecionar" buttons, and TAB cycling.
            string currentUnitId = _unit != null ? _unit.UnitId : null;
            if (!_hasObservedOpenUnit)
            {
                if (!string.IsNullOrEmpty(currentUnitId))
                {
                    _lastObservedSwitchUnitId = currentUnitId;
                    _hasObservedOpenUnit = true;
                }
            }
            else if (InventoryCharacterSwitchRules.ShouldEmitSwitchNotice(_lastObservedSwitchUnitId, currentUnitId))
            {
                _lastObservedSwitchUnitId = currentUnitId;
                ShowCharacterSelectedNotice(_unit);
            }

            if (IsCharacterSwitchTabBlocked())
                return;

            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame)
            {
                bool reverse = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                CycleRosterUnitByTab(reverse);
            }
        }

        public bool CycleRosterUnitByTab(bool reverse = false)
        {
            var session = ResolveSession();
            session?.SyncStoryPartySquadForChapter01();

            var rawRoster = session != null ? session.GetAllRosterUnits() : null;
            var roster = new List<CombatUnitState>();
            if (rawRoster != null)
            {
                for (int i = 0; i < rawRoster.Count; i++)
                {
                    if (rawRoster[i] != null)
                        roster.Add(rawRoster[i]);
                }
            }

            int currentIndex = -1;
            if (_unit != null)
            {
                for (int i = 0; i < roster.Count; i++)
                {
                    CombatUnitState candidate = roster[i];
                    if (ReferenceEquals(candidate, _unit)
                        || (!string.IsNullOrEmpty(_unit.UnitId)
                            && string.Equals(candidate.UnitId, _unit.UnitId, StringComparison.OrdinalIgnoreCase)))
                    {
                        currentIndex = i;
                        break;
                    }
                }
            }

            int nextIndex = InventoryCharacterSwitchRules.ResolveNextRosterIndex(currentIndex, roster.Count, reverse);
            if (nextIndex < 0)
                return false;

            CombatUnitState nextUnit = roster[nextIndex];
            bool switched = SelectRosterUnit(nextUnit);
            if (switched)
            {
                _lastObservedSwitchUnitId = nextUnit.UnitId;
                _hasObservedOpenUnit = true;
                ShowCharacterSelectedNotice(nextUnit);
            }

            return switched;
        }

        public void ShowCharacterSelectedNotice(CombatUnitState unit)
        {
            if (unit == null)
                return;

            var session = ResolveSession();
            bool isActive = session == null || session.IsUnitActiveInParty(unit.UnitId);
            bool isLeader = session != null
                && session.PlayerSquad != null
                && session.PlayerSquad.Count > 0
                && (ReferenceEquals(session.PlayerSquad[0], unit)
                    || (!string.IsNullOrEmpty(unit.UnitId)
                        && string.Equals(session.PlayerSquad[0]?.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase)));

            string msg = InventoryCharacterSwitchRules.FormatCharacterSelectedNotice(
                unit.Name,
                unit.Level,
                isActive,
                isLeader,
                UiLang);

            if (_feedback == null)
                _feedback = UnityEngine.Object.FindFirstObjectByType<CombatFloatingFeedbackController>();

            _feedback?.ShowToast(
                msg,
                CombatFeedbackStyle.AchievementToast,
                InventoryCharacterSwitchRules.NoticeDurationSeconds);

            if (_overlay == null)
                return;

            EnsureCharacterSwitchBanner();

            Color accent = isActive ? CosmicTheme.Gold : CosmicTheme.Violet;
            SetBorderColor(_characterSwitchBanner.style, accent);

            if (_characterSwitchBannerTitle != null)
            {
                _characterSwitchBannerTitle.text = msg;
                _characterSwitchBannerTitle.style.color = isActive ? CosmicTheme.Gold : CosmicTheme.TextTitle;
            }

            if (_characterSwitchBannerHint != null)
                _characterSwitchBannerHint.text = InventoryCharacterSwitchRules.FormatTabHintBadge(UiLang);

            _characterSwitchBanner.BringToFront();
            _characterSwitchBanner.style.display = DisplayStyle.Flex;
            _characterSwitchBanner.style.opacity = 1f;
            _characterSwitchBannerTimer = InventoryCharacterSwitchRules.NoticeDurationSeconds;
        }

        internal void ResetCharacterSwitchObservationOnClosed()
        {
            _hasObservedOpenUnit = false;
            _lastObservedSwitchUnitId = null;
            _characterSwitchBannerTimer = 0f;

            if (_characterSwitchBanner != null)
            {
                _characterSwitchBanner.style.display = DisplayStyle.None;
                _characterSwitchBanner.style.opacity = 0f;
            }
        }

        private void EnsureCharacterSwitchBanner()
        {
            if (_overlay == null)
                return;

            if (_characterSwitchBanner != null && ReferenceEquals(_characterSwitchBanner.parent, _overlay))
                return;

            _characterSwitchBanner?.RemoveFromHierarchy();

            var banner = new VisualElement
            {
                name = "character_switch_notice_banner",
                pickingMode = PickingMode.Ignore
            };
            var s = banner.style;
            s.position = Position.Absolute;
            s.top = 54f;
            s.alignSelf = Align.Center;
            s.flexDirection = FlexDirection.Row;
            s.alignItems = Align.Center;
            s.paddingLeft = 18f;
            s.paddingRight = 18f;
            s.paddingTop = 8f;
            s.paddingBottom = 8f;
            s.backgroundColor = new Color(0.05f, 0.11f, 0.19f, 0.96f);
            s.display = DisplayStyle.None;
            s.opacity = 0f;
            SetBorderWidth(s, 1.6f);
            SetBorderRadius(s, 10f);
            SetBorderColor(s, CosmicTheme.Gold);

            var title = new Label
            {
                name = "character_switch_notice_title",
                pickingMode = PickingMode.Ignore
            };
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.fontSize = 13f;
            title.style.color = CosmicTheme.Gold;
            banner.Add(title);

            var hint = new Label
            {
                name = "character_switch_notice_hint",
                pickingMode = PickingMode.Ignore
            };
            hint.style.marginLeft = 12f;
            hint.style.fontSize = 11f;
            hint.style.color = CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.85f);
            banner.Add(hint);

            _overlay.Add(banner);
            _characterSwitchBanner = banner;
            _characterSwitchBannerTitle = title;
            _characterSwitchBannerHint = hint;
        }

        private void EnsureTabKeyBlockerRegisteredOnOverlay()
        {
            if (_overlay == null || ReferenceEquals(_tabBlockerOverlayRef, _overlay))
                return;

            if (_tabBlockerOverlayRef != null)
                _tabBlockerOverlayRef.UnregisterCallback<KeyDownEvent>(OnOverlayKeyDownBlockTab, TrickleDown.TrickleDown);

            _tabBlockerOverlayRef = _overlay;
            _overlay.RegisterCallback<KeyDownEvent>(OnOverlayKeyDownBlockTab, TrickleDown.TrickleDown);
        }

        private void OnOverlayKeyDownBlockTab(KeyDownEvent evt)
        {
            if (evt != null
                && evt.keyCode == KeyCode.Tab
                && IsOpen
                && !PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused()
                && !(_overlay?.focusController?.focusedElement is TextField))
            {
                evt.StopPropagation();
                evt.PreventDefault();
            }
        }

        private bool IsCharacterSwitchTabBlocked()
        {
            return Item3DFullInspectorModal.IsOpenOrClosedThisFrame
                || PotionActivationAlertModal.IsAnyOpen
                || Time.frameCount <= PotionActivationAlertModal.LastDismissedFrame
                || IsProfessionActivatedModalOpen
                || IsSkillHotbarPickerOpen
                || IsSkillLevelUpModalOpen
                || IsProfessionUnlockPopupOpen
                || IsGemSocketOverlayOpen
                || IsSpeedStatModalOpen
                || IsItemContextMenuOpen
                || PlanetDiscover.Presentation.Input.GameInputBindings.IsListening
                || PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused()
                || _overlay?.focusController?.focusedElement is TextField;
        }

        private void TickCharacterSwitchBannerTimer()
        {
            if (_characterSwitchBannerTimer <= 0f)
                return;

            _characterSwitchBannerTimer -= Time.unscaledDeltaTime;
            if (_characterSwitchBanner == null)
                return;

            if (_characterSwitchBannerTimer <= 0f)
            {
                _characterSwitchBannerTimer = 0f;
                _characterSwitchBanner.style.display = DisplayStyle.None;
                _characterSwitchBanner.style.opacity = 0f;
            }
            else if (_characterSwitchBannerTimer < 0.45f)
            {
                _characterSwitchBanner.style.opacity = Mathf.Clamp01(_characterSwitchBannerTimer / 0.45f);
            }
        }
    }
}
