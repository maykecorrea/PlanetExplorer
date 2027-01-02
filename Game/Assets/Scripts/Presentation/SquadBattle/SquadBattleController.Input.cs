using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>Input estilo WC3/SC2: seleção, comandos contextuais, card de comandos, posicionamento e alvos.</summary>
    public sealed partial class SquadBattleController
    {
        private enum Mode { None, Target, Place }
        private enum TargetKind { Move, AttackMove, Patrol, Cast, Gather, Rally, OrbitalStrike, Repair }

        private Mode _mode;
        private TargetKind _targetKind;
        private int _castSlot, _castHeroId;
        private string _placeId;
        private int _shiftBuildWorkerId;
        private bool _buildMenu;
        private int _subgroup;
        private bool _dragging;
        private Vector2 _dragStart;
        private float _lastClickTime;
        private int _lastClickId;
        private readonly float[] _groupTapTime = new float[10];
        private int _lastHeroKey = -1;
        private float _lastHeroKeyTime;
        private int _underAttackCycleOffset;
        private float _lastAlertCycleTime = -99f;
        private List<SquadCommandButton> _currentCommands = new List<SquadCommandButton>();
        private bool _heroFreeMoveEnabled;
        private bool _gamepadCursorActive;
        private Vector2 _gamepadCursorOffset;
        private Vector2 _lastMousePos;
        private bool _hasLastMousePos;
        private float _timeSinceMouseInput;
        private int _gamepadCommandIndex = -1;
        private int _lastGamepadSelVersion = -1;
        private float _lastGpSelectTime;
        private int _lastGpSelectId;
        private int _gamepadHeroCycle;
        private GameObject _gamepadReticleGo;
        private Material _gamepadReticleMat;
        private RectTransform _gamepadHudReticleRt;
        private RawImage _gamepadHudReticleImg;
        private Image _gamepadHudReticleDotImg;
        private SquadHud _cachedSelBoxHud;
        private Image _selBoxImg;
        private Outline _selBoxOutline;
        private Color _selBoxBaseFill = new Color(0.3f, 1f, 0.5f, 0.12f);
        private Color _selBoxBaseOutline = new Color(0.4f, 1f, 0.6f, 0.9f);
        private bool _hasSelBoxBaseColors;

        private static readonly Color MarqueeShiftFillColor = new Color(0.35f, 0.85f, 1f, 0.18f);
        private static readonly Color MarqueeShiftOutlineColor = new Color(0.48f, 0.95f, 1f, 0.96f);
        private static readonly Color PingCyanColor = new Color(0.35f, 0.88f, 1f, 1f);

        internal bool IsEdgePanSuppressed => _dragging || (_fog != null && _fog.IsDragging);

        public bool IsAttackMoveModeActive => _mode == Mode.Target && _targetKind == TargetKind.AttackMove;
        public bool IsOrbitalStrikeModeActive => _mode == Mode.Target && _targetKind == TargetKind.OrbitalStrike;
        private string AttackMoveHotkey => _heroFreeMoveEnabled ? "X" : "A";
        private string StopHotkey => _heroFreeMoveEnabled ? "J" : "S";

        public void BeginAttackMoveMode()
        {
            if (_ended) return;
            var units = OwnedSelection(true);
            string hk = AttackMoveHotkey;
            if (units.Count == 0)
            {
                _audio?.PlayError();
                string msg = ConquestLocalization.T("ctrl.select_units_attack_move",
                    "Selecione unidades próprias para Atacar-Mover [A].",
                    "Select friendly units to Attack-Move [A].");
                if (hk != "A") msg = msg.Replace("[A]", "[" + hk + "]");
                _hud.SetCenterHint(msg);
                return;
            }
            _audio?.PlayUiClick();
            string hint = ConquestLocalization.T("ctrl.attack_move_hint",
                "ATACAR-MOVER [A]: clique esquerdo no chão ou minimapa (botão direito cancela).",
                "ATTACK-MOVE [A]: left-click ground or minimap (right-click cancels).");
            if (hk != "A") hint = hint.Replace("[A]", "[" + hk + "]");
            BeginTarget(TargetKind.AttackMove, hint);
        }

        public void BeginOrbitalStrikeMode()
        {
            if (_ended) return;
            if (!Sim.CanCallOrbitalStrike(Human))
            {
                float rem = Sim.GetOrbitalStrikeCooldownRemaining(Human);
                _audio?.PlayError();
                _hud.SetCenterHint(ConquestLocalization.Format("ctrl.orbital_cooldown",
                    "Ataque Orbital recarregando ({0}s).",
                    "Orbital Strike recharging ({0}s).",
                    Mathf.CeilToInt(rem)));
                return;
            }
            _audio?.PlayUiClick();
            BeginTarget(TargetKind.OrbitalStrike, ConquestLocalization.T("ctrl.orbital_hint",
                "ATAQUE ORBITAL [O]: clique esquerdo no alvo (chão ou minimapa) para disparar!",
                "ORBITAL STRIKE [O]: left-click target (ground or minimap) to fire!"));
        }

        private void RecallControlGroup(int g)
        {
            if (g < 0 || g > 9) return;
            if (ActiveSelection.RecallGroup(Sim, g))
            {
                _audio?.PlayUiClick();
                if (Time.unscaledTime - _groupTapTime[g] < 0.35f) CenterOnSelection();
                _groupTapTime[g] = Time.unscaledTime;
                _subgroup = 0;
                _panelTimer = 0f;
            }
            else
            {
                _hud.SetCenterHint(ConquestLocalization.Format("ctrl.group_empty",
                    "Grupo [{0}] vazio - selecione unidades e pressione Ctrl+{0}.",
                    "Group [{0}] empty - select units and press Ctrl+{0}.",
                    g));
            }
        }

        private void SelectAllCombatArmy()
        {
            if (_ended || Sim == null) return;
            var army = SquadTechTreeAndCounterRules.GetAllCombatUnitIds(Sim, Human);
            if (army == null || army.Count == 0)
            {
                _audio?.PlayError();
                _hud.SetCenterHint(ConquestLocalization.T("ctrl.no_combat_units",
                    "Nenhuma unidade de combate disponível.",
                    "No combat units available."));
                return;
            }
            ActiveSelection.ApplyBox(Sim, army, additive: false);
            _subgroup = 0;
            _buildMenu = false;
            _panelTimer = 0f;
            if (ActiveSelection.Selected.Count > 0)
            {
                _audio?.PlayUiClick();
                if (Time.unscaledTime - _lastClickTime < 0.35f && _lastClickId == -999)
                    CenterOnSelection();
                _lastClickId = -999;
                _lastClickTime = Time.unscaledTime;
                _hud.SetCenterHint(ConquestLocalization.Format("ctrl.all_army_selected",
                    "Todo Exército selecionado ({0}/{1} un.).",
                    "All Army selected ({0}/{1} units).",
                    ActiveSelection.Selected.Count, army.Count));
            }
        }

        public void OpenQuickBuildMenu()
        {
            if (_ended || Sim == null) return;
            if (_buildMenu)
            {
                _buildMenu = false;
                _panelTimer = 0f;
                _audio?.PlayUiClick();
                return;
            }
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            if (prim == null || !prim.IsWorker || prim.Faction != Human || !prim.Alive)
            {
                Vector3 focus = _cam != null ? _cam.Focus : Vector3.zero;
                var worker = BestBuilder(new Vec2(focus.x, focus.z));
                if (worker == null)
                {
                    _audio?.PlayError();
                    _hud.SetCenterHint(ConquestLocalization.T("ctrl.no_worker_build",
                        "Nenhum coletor disponível para construir.",
                        "No worker available to build."));
                    return;
                }
                ActiveSelection.SetSingle(worker.Id);
            }
            _buildMenu = true;
            _subgroup = 0;
            _panelTimer = 0f;
            _audio?.PlayUiClick();
        }

        private void CycleUnderAttackAlert()
        {
            if (_cam == null || Sim == null) return;
            var alerts = Sim.UnderAttackAlerts;
            if (alerts != null && alerts.Count > 0)
            {
                if (Time.unscaledTime - _lastAlertCycleTime > 4.0f)
                    _underAttackCycleOffset = 0;
                else
                    _underAttackCycleOffset = (_underAttackCycleOffset + 1) % alerts.Count;
                _lastAlertCycleTime = Time.unscaledTime;

                int idx = alerts.Count - 1 - _underAttackCycleOffset;
                var entry = alerts[idx];
                _cam.FlyTo(ToWorld(entry.Pos));
                if (!string.IsNullOrEmpty(entry.Text))
                    _hud.SetCenterHint(ConquestLocalization.Format("ctrl.alert_cycle",
                        "Alerta ({0}/{1}): {2}",
                        "Alert ({0}/{1}): {2}",
                        _underAttackCycleOffset + 1, alerts.Count, entry.Text));
                return;
            }
            if (_lastAlertPos.HasValue)
            {
                _cam.FlyTo(_lastAlertPos.Value);
                return;
            }
            Vector3? heroPos = GetFollowHeroWorldPosition();
            if (heroPos.HasValue)
            {
                _cam.FlyTo(heroPos.Value);
                _hud.SetCenterHint(ConquestLocalization.T("ctrl.space_focus_hero",
                    "Câmera focada no herói principal.",
                    "Camera focused on primary hero."));
                return;
            }
            var mainBase = Sim.GetMainBase(Human);
            if (mainBase != null && mainBase.Alive)
            {
                _cam.FlyTo(ToWorld(mainBase.Pos));
                _hud.SetCenterHint(ConquestLocalization.T("cmd.focus_base",
                    "Focar Base",
                    "Focus Base"));
            }
        }

        private static Vector2 MousePos() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        private static bool Shift => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
        private static bool Ctrl => Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;
        private static bool KeyDown(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;

        private static void EnsureModalCursorVisible()
        {
            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible)
                Cursor.visible = true;
        }

        private void TickInput(float dt)
        {
            if (_ended || Sim == null)
            {
                _mode = Mode.None;
                _placeId = null;
                _buildMenu = false;
                _shiftBuildWorkerId = 0;
                EnsureModalCursorVisible();
                HideTransientInputVisuals();
                return;
            }

            ActiveSelection.Prune(Sim);

            // External modals (chat, inspector, clan, shortcuts, key-rebinding, text input) block ALL RTS input including Esc/F10/mouse/gamepad.
            if (IsExternalModalOpen())
            {
                _dragging = false;
                _fog?.EndDrag();
                _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero);
                SetTargetReticleVisible(false);
                SetGamepadCursorVisible(false);
                EnsureModalCursorVisible();
                UpdateGhost(null);
                return;
            }

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool hasMouse = mouse != null;
            bool hasKb = kb != null;
            bool hasGp = gp != null;
            bool altKeyHeld = hasKb && kb.altKey.isPressed;

            if (ActiveSelection.Version != _lastGamepadSelVersion)
            {
                _lastGamepadSelVersion = ActiveSelection.Version;
                _gamepadCommandIndex = -1;
            }

            bool middleDragActive = hasMouse && mouse.middleButton.isPressed;
            bool mouseDragActive = hasMouse && (_dragging || (_fog != null && _fog.IsDragging) || middleDragActive);
            bool mouseUsedThisFrame = false;
            if (hasMouse)
            {
                Vector2 curMp = mouse.position.ReadValue();
                bool mouseClicked = mouse.leftButton.wasPressedThisFrame
                    || mouse.rightButton.wasPressedThisFrame
                    || mouse.middleButton.wasPressedThisFrame;
                bool mouseScrolled = mouse.scroll.ReadValue().sqrMagnitude > 0.01f;
                if (!_hasLastMousePos)
                {
                    _lastMousePos = curMp;
                    _hasLastMousePos = true;
                    if (mouseClicked || mouseScrolled || mouseDragActive)
                        mouseUsedThisFrame = true;
                }
                else if ((curMp - _lastMousePos).sqrMagnitude > 4f || mouseClicked || mouseScrolled || mouseDragActive)
                {
                    _lastMousePos = curMp;
                    mouseUsedThisFrame = true;
                }
            }
            else
            {
                if (_dragging)
                {
                    _dragging = false;
                    _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero);
                }
                if (_fog != null && _fog.IsDragging)
                    _fog.EndDrag();
            }

            if (mouseUsedThisFrame)
            {
                _timeSinceMouseInput = 0f;
                _gamepadCursorActive = false;
            }
            else
            {
                _timeSinceMouseInput += Mathf.Max(0f, Time.unscaledDeltaTime);
            }

            float gpStickMag = 0f;
            bool gpStickPastDeadzone = false;
            if (hasGp)
            {
                if (!mouseUsedThisFrame && !mouseDragActive)
                {
                    Vector2 dpad = gp.dpad.ReadValue();
                    Vector2 leftStick = gp.leftStick.ReadValue();
                    Vector2 rightStick = gp.rightStick.ReadValue();
                    gpStickMag = Mathf.Max(leftStick.magnitude, rightStick.magnitude);
                    if (dpad.sqrMagnitude > 0.02f)
                    {
                        gpStickPastDeadzone = true;
                        gpStickMag = Mathf.Max(gpStickMag, dpad.magnitude);
                        float cursorSpeed = Mathf.Max(220f, Screen.height * 0.55f);
                        _gamepadCursorOffset += dpad * cursorSpeed * Mathf.Max(0f, dt);
                        ClampGamepadCursorOffset();
                    }
                    if (gpStickMag > RtsCursorStateRules.GamepadStickRadialDeadzone)
                        gpStickPastDeadzone = true;
                    if (gp.rightStickButton.wasPressedThisFrame)
                    {
                        gpStickPastDeadzone = true;
                        gpStickMag = Mathf.Max(gpStickMag, 1f);
                        _gamepadCursorOffset = Vector2.zero;
                    }
                }
            }
            else
            {
                _gamepadCursorActive = false;
            }

            // Internal Escape / F10 / Gamepad B / Start handling (closes internal RTS modals or opens Pause).
            bool cancelPressed = (hasKb && (KeyDown(Key.Escape) || KeyDown(Key.F10)))
                || (hasGp && gp.startButton.wasPressedThisFrame);
            bool gpBackPressed = hasGp && gp.buttonEast.wasPressedThisFrame;

            if (cancelPressed)
            {
                _fog?.EndDrag();
                _dragging = false;
                _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero);
                SetTargetReticleVisible(false);
                SetGamepadCursorVisible(false);
                if (_conquestModal != null && (_conquestModal.IsOpen || _conquestModalWasOpen))
                {
                    EnsureModalCursorVisible();
                    if (_conquestModal.IsOpen) _conquestModal.Close();
                    _conquestModalWasOpen = false;
                    return;
                }
                if (_hud != null && _hud.ModalOpen)
                {
                    EnsureModalCursorVisible();
                    _hud.HideModal();
                    return;
                }
                if (_mode != Mode.None) { CancelMode(); return; }
                if (_buildMenu) { _buildMenu = false; _panelTimer = 0f; return; }
                EnsureModalCursorVisible();
                OpenPauseMenu();
                return;
            }
            if (AnyModalOpen)
            {
                if (gpBackPressed)
                {
                    if (_conquestModal != null && (_conquestModal.IsOpen || _conquestModalWasOpen))
                    {
                        EnsureModalCursorVisible();
                        if (_conquestModal.IsOpen) _conquestModal.Close();
                        _conquestModalWasOpen = false;
                        return;
                    }
                    if (_hud != null && _hud.ModalOpen)
                    {
                        EnsureModalCursorVisible();
                        _hud.HideModal();
                        return;
                    }
                }
                _dragging = false;
                _fog?.EndDrag();
                _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero);
                SetTargetReticleVisible(false);
                SetGamepadCursorVisible(false);
                EnsureModalCursorVisible();
                UpdateGhost(null);
                return;
            }
            if (hasKb && KeyDown(Key.F11))
            {
                SetGamepadCursorVisible(false);
                EnsureModalCursorVisible();
                ShowHelp();
                return;
            }

            var devState = RtsCursorStateRules.ResolveDeviceAndVisibility(
                mouseMovedOrClickedOrScrolled: mouseUsedThisFrame,
                gamepadStickMovedPastDeadzone: gpStickPastDeadzone,
                stickMagnitude: gpStickMag,
                timeSinceMouseInputSeconds: _timeSinceMouseInput,
                isAnyModalOpen: false,
                currentUsingGamepad: hasGp && _gamepadCursorActive);
            _gamepadCursorActive = hasGp && devState.UseGamepadVirtualCursor;
            if (Cursor.visible != devState.HardwareCursorVisible)
                Cursor.visible = devState.HardwareCursorVisible;

            bool useGamepadPointer = hasGp && !mouseDragActive && (_gamepadCursorActive || !hasMouse);
            Vector2 gpScreenPos = GetGamepadScreenPos();
            Vector2 mp = useGamepadPointer
                ? gpScreenPos
                : (hasMouse ? MousePos() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            bool overHud = _hud != null && _hud.IsPointerOverHud(mp);
            bool overMini = MinimapPoint(mp, out Vector3 miniWorld);
            Vector3 ground = Vector3.zero;
            bool groundOk = _cam != null && _cam.ScreenToGround(mp, out ground);
            if (!groundOk) ground = Vector3.zero;
            if (overMini) { ground = miniWorld; groundOk = true; }

            bool showWorldCursor = !overHud || (overMini && _mode == Mode.Target);
            UpdateGhost(groundOk && showWorldCursor ? ground : (Vector3?)null);
            UpdateGamepadReticle(useGamepadPointer && _mode == Mode.None && groundOk, useGamepadPointer, ground, gpScreenPos, overHud || overMini);

            // -- Mouse (left click / drag / box select / right click on ground, units, relays & minimap) --
            if (hasMouse && !useGamepadPointer)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (_mode != Mode.None && (!overHud || overMini))
                    {
                        if (groundOk) ConfirmMode(ground, overMini ? 0 : PickEntity(mp));
                    }
                    else if (overMini && altKeyHeld)
                    {
                        EmitManualPing(miniWorld);
                    }
                    else if (overMini)
                    {
                        if (_fog != null && _hud != null) _fog.BeginDragIfInside(_hud.MinimapRect, mp, null);
                        _cam?.JumpTo(miniWorld);
                    }
                    else if (altKeyHeld && !overHud && groundOk)
                    {
                        EmitManualPing(ground);
                    }
                    else if (!overHud) { _dragging = true; _dragStart = mp; }
                }
                if (mouse.leftButton.isPressed && _fog != null && _fog.IsDragging && _mode == Mode.None && !_dragging)
                {
                    if (_hud != null && _fog.TryGetWorldPointFromMinimap(_hud.MinimapRect, mp, out Vector3 dragWorld, null, clampWhenDragging: true))
                        _cam?.JumpTo(dragWorld);
                }
                if (mouse.leftButton.wasReleasedThisFrame && _fog != null && _fog.IsDragging)
                {
                    _fog.EndDrag();
                }
                if (_dragging)
                {
                    bool big = (mp - _dragStart).sqrMagnitude > 64f;
                    bool shiftHeld = Shift;
                    _hud?.SetSelectionBox(big, _dragStart, mp);
                    ApplySelectionBoxTint(big, shiftHeld);
                    if (mouse.leftButton.wasReleasedThisFrame)
                    {
                        _dragging = false;
                        _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero);
                        if (big) BoxSelect(_dragStart, mp);
                        else ClickSelect(mp);
                    }
                }

                if (mouse.rightButton.wasPressedThisFrame)
                {
                    if (_mode != Mode.None) CancelMode();
                    else if (_buildMenu && !overHud && !overMini) { _buildMenu = false; _panelTimer = 0f; }
                    else if (groundOk && (!overHud || overMini)) HandleSmartRightClick(mp, ground, overMini, miniWorld);
                }
            }

            // -- Gamepad (virtual cursor, A=select/confirm, B=cancel/back, X=right-click, Y/LB/RB=command card/abilities, Start=pause) --
            if (hasGp)
                HandleGamepadActions(gp, gpScreenPos);

            // -- Keyboard (New Input System) --
            if (!hasKb) return;
            bool altHeld = kb.altKey.isPressed;
            if (altHeld && !Ctrl)
            {
                // Alt+1..4 conjura slots de habilidade do heroi/unidade selecionada em qualquer modo.
                for (int s = 0; s < 4; s++)
                {
                    if (!KeyDown(Key.Digit1 + s)) continue;
                    var primAlt = ActiveSelection.Primary(Sim, _subgroup);
                    if (primAlt != null && primAlt.Alive && primAlt.Faction == Human)
                    {
                        if (primAlt.IsHero && primAlt.Hero != null && s < primAlt.Hero.Abilities.Count)
                            CastAbility(primAlt.Id, s);
                        else if (primAlt.Unit != null && primAlt.Unit.UnitAbilities != null && s < primAlt.Unit.UnitAbilities.Length)
                            CastUnitAbility(primAlt.Id, s);
                    }
                }
            }
            for (int g = 0; g <= 9; g++)
            {
                if (altHeld && g >= 1 && g <= 4) continue;
                Key digitKey = g == 0 ? Key.Digit0 : (Key.Digit1 + (g - 1));
                if (!KeyDown(digitKey)) continue;
                if (Ctrl)
                {
                    ActiveSelection.AssignGroup(g, Sim);
                    int cnt = ActiveSelection.Group(g).Count;
                    _audio?.PlayUiClick();
                    _hud?.PushAlert(cnt > 0
                        ? ConquestLocalization.Format("ctrl.group_saved", "Grupo [{0}] salvo ({1} un.).", "Group [{0}] saved ({1} units).", g, cnt)
                        : ConquestLocalization.Format("ctrl.group_cleared", "Grupo [{0}] limpo.", "Group [{0}] cleared.", g),
                        new Color(0.8f, 0.9f, 1f));
                }
                else if (Shift)
                {
                    ActiveSelection.AddToGroup(g, Sim);
                    _audio?.PlayUiClick();
                }
                else
                {
                    RecallControlGroup(g);
                }
            }
            bool heroHotkeyHandled = false;
            for (int h = 0; h < 5; h++)
            {
                if (!KeyDown(Key.F1 + h) || h >= ActiveHeroIds.Count) continue;
                bool dbl = _lastHeroKey == h && Time.unscaledTime - _lastHeroKeyTime < 0.35f;
                OnHeroCard(ActiveHeroIds[h], dbl);
                _lastHeroKey = h; _lastHeroKeyTime = Time.unscaledTime;
                heroHotkeyHandled = true;
            }
            if (KeyDown(Key.Tab))
            {
                int n = ActiveSelection.SubgroupKeys(Sim).Count;
                _subgroup = n > 0 ? (_subgroup + 1) % n : 0;
                _panelTimer = 0f;
            }
            var primForHotkeys = ActiveSelection.Primary(Sim, _subgroup);
            bool buildingSelected = primForHotkeys != null && primForHotkeys.Alive && primForHotkeys.Faction == Human && primForHotkeys.IsBuilding;
            bool suppressWasdFreeMove = _buildMenu || buildingSelected;
            if (_heroFreeMoveEnabled && !suppressWasdFreeMove && !Ctrl && _mode == Mode.None && ActiveHeroIds.Count > 0)
            {
                Vector3 heroIn = Vector3.zero;
                if (kb.wKey.isPressed) heroIn.z += 1f;
                if (kb.sKey.isPressed) heroIn.z -= 1f;
                if (kb.dKey.isPressed) heroIn.x += 1f;
                if (kb.aKey.isPressed) heroIn.x -= 1f;
                if (heroIn.sqrMagnitude > 0.01f)
                {
                    var rot = Quaternion.Euler(0f, _cam != null ? _cam.Yaw : 45f, 0f);
                    Vector3 worldDir = rot * heroIn.normalized;
                    Sim.MoveHeroSquadFreely(Human, ActiveHeroIds, ActiveSelection?.Selected, new Vec2(worldDir.x, worldDir.z), dt);
                }
            }
            if (KeyDown(Key.Space)) CycleUnderAttackAlert();
            if (KeyDown(Key.Period)) SelectIdleWorker();
            if (!heroHotkeyHandled && ActiveHeroIds.Count < 4 && KeyDown(Key.F4)) SelectAllCombatArmy();
            if (Ctrl) return; // Ctrl+letra fica livre para o SO/editor
            bool handledCommand = false;
            // Despacha _currentCommands ANTES de fechar _buildMenu com [B], evitando conflito com ExpMain (Hotkey="B")!
            if (!altHeld)
            {
                if (buildingSelected && KeyDown(Key.U))
                {
                    foreach (var c in _currentCommands)
                    {
                        if (c == null || c.Hotkey != "U" || c.IconKey != PcIconPrefix + "icon_pc_upgrade") continue;
                        if (c.Enabled) c.OnClick?.Invoke();
                        else
                        {
                            _audio?.PlayError();
                            if (!string.IsNullOrEmpty(c.Tooltip)) _hud?.SetCenterHint(FirstLine(c.Tooltip));
                        }
                        handledCommand = true;
                        break;
                    }
                }
                if (!handledCommand && buildingSelected && KeyDown(Key.Z))
                {
                    foreach (var c in _currentCommands)
                    {
                        if (c == null || c.Hotkey != "Z" || c.IconKey != PcIconPrefix + "icon_pc_cancel") continue;
                        if (c.Enabled) c.OnClick?.Invoke();
                        else
                        {
                            _audio?.PlayError();
                            if (!string.IsNullOrEmpty(c.Tooltip)) _hud?.SetCenterHint(FirstLine(c.Tooltip));
                        }
                        handledCommand = true;
                        break;
                    }
                }
                if (!handledCommand)
                {
                    foreach (var c in _currentCommands)
                    {
                        if (c == null || string.IsNullOrEmpty(c.Hotkey) || c.Hotkey.Length != 1) continue;
                        if (!TryLetterKey(c.Hotkey[0], out Key k) || !KeyDown(k)) continue;
                        bool isMoveKey = k == Key.W || k == Key.A || k == Key.S || k == Key.D;
                        if (_heroFreeMoveEnabled && !suppressWasdFreeMove && isMoveKey) continue;
                        if (c.Enabled) c.OnClick?.Invoke();
                        else
                        {
                            _audio?.PlayError();
                            if (!string.IsNullOrEmpty(c.Tooltip)) _hud?.SetCenterHint(FirstLine(c.Tooltip));
                        }
                        handledCommand = true;
                        break;
                    }
                }
            }
            if (!handledCommand && _buildMenu && !altHeld && KeyDown(Key.B))
            {
                _buildMenu = false;
                _panelTimer = 0f;
                _audio?.PlayUiClick();
                handledCommand = true;
            }
            if (!handledCommand && !altHeld && !_buildMenu)
            {
                if (KeyDown(Key.V)) { ToggleHeroFreeMove(); handledCommand = true; }
                else if (KeyDown(Key.Y)) { ToggleCameraFollow(); handledCommand = true; }
                else if (KeyDown(Key.G)) { ToggleHeroGuardStance(); handledCommand = true; }
                else if (KeyDown(Key.O)) { BeginOrbitalStrikeMode(); handledCommand = true; }
            }
            if (!handledCommand && !altHeld)
            {
                Key attackKey = _heroFreeMoveEnabled ? Key.X : Key.A;
                if (KeyDown(Key.B)) OpenQuickBuildMenu();
                else if (!_buildMenu && !buildingSelected && KeyDown(attackKey)) BeginAttackMoveMode();
                else if (!_buildMenu)
                {
                    if (KeyDown(Key.Z)) SelectAllCombatArmy();
                    else if (KeyDown(Key.U)) OpenConquestCommandModal(0);
                    else if (KeyDown(Key.T)) OpenConquestCommandModal(1);
                    else if (KeyDown(Key.N)) OpenConquestCommandModal(2);
                    else if (KeyDown(Key.I)) OpenConquestCommandModal(3);
                    else if (KeyDown(Key.K)) OpenConquestCommandModal(4);
                    else if (KeyDown(Key.L)) OpenConquestCommandModal(5);
                }
            }
        }

        private void HideTransientInputVisuals()
        {
            _dragging = false;
            _fog?.EndDrag();
            _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero);
            SetTargetReticleVisible(false);
            SetGamepadCursorVisible(false);
            DestroyGhost();
        }

        private Vector2 GetGamepadScreenPos()
        {
            float w = Mathf.Max(1f, Screen.width);
            float h = Mathf.Max(1f, Screen.height);
            Vector2 p = new Vector2(w * 0.5f, h * 0.5f) + _gamepadCursorOffset;
            p.x = Mathf.Clamp(p.x, 8f, Mathf.Max(8f, w - 8f));
            p.y = Mathf.Clamp(p.y, 8f, Mathf.Max(8f, h - 8f));
            return p;
        }

        private void ClampGamepadCursorOffset()
        {
            float halfW = Mathf.Max(0f, Screen.width * 0.5f - 8f);
            float halfH = Mathf.Max(0f, Screen.height * 0.5f - 8f);
            _gamepadCursorOffset.x = Mathf.Clamp(_gamepadCursorOffset.x, -halfW, halfW);
            _gamepadCursorOffset.y = Mathf.Clamp(_gamepadCursorOffset.y, -halfH, halfH);
        }

        private void SetGamepadCursorVisible(bool visible)
        {
            if (_gamepadReticleGo != null && _gamepadReticleGo.activeSelf != visible)
                _gamepadReticleGo.SetActive(visible);
            if (_gamepadHudReticleRt != null && _gamepadHudReticleRt.gameObject.activeSelf != visible)
                _gamepadHudReticleRt.gameObject.SetActive(visible);
        }

        private void EnsureGamepadHudReticle()
        {
            if (_hud == null || _hud.Root == null) return;
            if (_gamepadHudReticleRt != null)
            {
                if (_gamepadHudReticleRt.transform.parent != _hud.Root)
                    _gamepadHudReticleRt.SetParent(_hud.Root, false);
                return;
            }
            var go = new GameObject("GamepadHudReticle", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(_hud.Root, false);
            _gamepadHudReticleRt = (RectTransform)go.transform;
            _gamepadHudReticleRt.anchorMin = new Vector2(0.5f, 0.5f);
            _gamepadHudReticleRt.anchorMax = new Vector2(0.5f, 0.5f);
            _gamepadHudReticleRt.pivot = new Vector2(0.5f, 0.5f);
            _gamepadHudReticleRt.sizeDelta = new Vector2(28f, 28f);
            _gamepadHudReticleImg = go.GetComponent<RawImage>();
            _gamepadHudReticleImg.texture = SquadVisualKit.RingTexture;
            _gamepadHudReticleImg.color = new Color(0.36f, 0.96f, 1f, 0.92f);
            _gamepadHudReticleImg.raycastTarget = false;

            var dotGo = new GameObject("CenterDot", typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(_gamepadHudReticleRt, false);
            var dotRt = (RectTransform)dotGo.transform;
            dotRt.anchorMin = new Vector2(0.5f, 0.5f);
            dotRt.anchorMax = new Vector2(0.5f, 0.5f);
            dotRt.pivot = new Vector2(0.5f, 0.5f);
            dotRt.sizeDelta = new Vector2(5f, 5f);
            _gamepadHudReticleDotImg = dotGo.GetComponent<Image>();
            _gamepadHudReticleDotImg.color = new Color(1f, 0.86f, 0.42f, 0.96f);
            _gamepadHudReticleDotImg.raycastTarget = false;
            go.SetActive(false);
        }

        private void UpdateGamepadReticle(bool showWorld, bool showHud, Vector3 ground, Vector2 gpScreenPos, bool overUi)
        {
            if (_ended || Sim == null)
            {
                SetGamepadCursorVisible(false);
                return;
            }
            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f);

            if (showWorld && _world != null)
            {
                if (_gamepadReticleMat == null)
                    _gamepadReticleMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.36f, 0.96f, 1f, 0.85f), SquadVisualKit.RingTexture, true, 18);
                if (_gamepadReticleGo == null)
                {
                    _gamepadReticleGo = SquadVisualKit.GroundQuad("GamepadCursorReticle", _world, 2.2f, _gamepadReticleMat, 0.42f);
                    SetLayerRecursive(_gamepadReticleGo, WorldLayer);
                }
                float diam = 2.2f * pulse;
                if (!_gamepadReticleGo.activeSelf) _gamepadReticleGo.SetActive(true);
                _gamepadReticleGo.transform.position = new Vector3(ground.x, 0.42f, ground.z);
                _gamepadReticleGo.transform.localScale = new Vector3(diam, diam, 1f);
            }
            else if (_gamepadReticleGo != null && _gamepadReticleGo.activeSelf)
            {
                _gamepadReticleGo.SetActive(false);
            }

            if (showHud)
            {
                EnsureGamepadHudReticle();
                if (_gamepadHudReticleRt != null && _hud != null && _hud.Root != null)
                {
                    if (!_gamepadHudReticleRt.gameObject.activeSelf)
                        _gamepadHudReticleRt.gameObject.SetActive(true);
                    _gamepadHudReticleRt.SetAsLastSibling();
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_hud.Root, gpScreenPos, null, out Vector2 localPt))
                        _gamepadHudReticleRt.anchoredPosition = localPt;
                    float hudSize = (overUi ? 28f : 22f) * pulse;
                    _gamepadHudReticleRt.sizeDelta = new Vector2(hudSize, hudSize);
                    if (_gamepadHudReticleImg != null)
                        _gamepadHudReticleImg.color = new Color(0.36f, 0.96f, 1f, overUi ? 0.95f : 0.62f);
                    if (_gamepadHudReticleDotImg != null)
                        _gamepadHudReticleDotImg.color = new Color(1f, 0.86f, 0.42f, overUi ? 0.98f : 0.85f);
                }
            }
            else if (_gamepadHudReticleRt != null && _gamepadHudReticleRt.gameObject.activeSelf)
            {
                _gamepadHudReticleRt.gameObject.SetActive(false);
            }
        }

        private void ApplySelectionBoxTint(bool visible, bool shiftHeld)
        {
            if (_hud == null || _hud.Root == null) return;
            if (_cachedSelBoxHud != _hud || _selBoxImg == null)
            {
                _cachedSelBoxHud = _hud;
                _selBoxImg = null;
                _selBoxOutline = null;
                _hasSelBoxBaseColors = false;
                var boxTr = _hud.Root.Find("SelectionBox");
                if (boxTr != null)
                {
                    _selBoxImg = boxTr.GetComponent<Image>();
                    _selBoxOutline = boxTr.GetComponent<Outline>();
                    if (_selBoxImg != null) _selBoxBaseFill = _selBoxImg.color;
                    if (_selBoxOutline != null) _selBoxBaseOutline = _selBoxOutline.effectColor;
                    _hasSelBoxBaseColors = _selBoxImg != null;
                }
            }
            if (!visible || !_hasSelBoxBaseColors) return;
            if (_selBoxImg != null)
                _selBoxImg.color = shiftHeld ? MarqueeShiftFillColor : _selBoxBaseFill;
            if (_selBoxOutline != null)
                _selBoxOutline.effectColor = shiftHeld ? MarqueeShiftOutlineColor : _selBoxBaseOutline;
        }

        private void EmitManualPing(Vector3 worldPos)
        {
            if (_fog == null) return;
            if (_fog.TryManualPing(new Vector2(worldPos.x, worldPos.z), true))
            {
                SpawnOrderMarker(worldPos, PingCyanColor);
                SpawnRing(worldPos, PingCyanColor, 4.4f, 0.72f);
                _lastAlertPos = worldPos;
            }
        }

        private void DestroyGamepadReticle()
        {
            if (_gamepadReticleGo != null)
            {
                SquadVisualKit.SafeDestroy(_gamepadReticleGo);
                _gamepadReticleGo = null;
            }
            if (_gamepadHudReticleRt != null)
            {
                SquadVisualKit.SafeDestroy(_gamepadHudReticleRt.gameObject);
                _gamepadHudReticleRt = null;
                _gamepadHudReticleImg = null;
                _gamepadHudReticleDotImg = null;
            }
            if (_gamepadReticleMat != null)
            {
                SquadVisualKit.SafeDestroy(_gamepadReticleMat);
                _gamepadReticleMat = null;
            }
        }

        internal void DisposeGamepadReticle()
        {
            DestroyGamepadReticle();
        }

        private void HandleGamepadActions(Gamepad gp, Vector2 gpScreenPos)
        {
            if (gp == null) return;

            bool gpOverHud = _hud != null && _hud.IsPointerOverHud(gpScreenPos);
            bool gpOverMini = MinimapPoint(gpScreenPos, out Vector3 gpMiniWorld);
            Vector3 gpGround = Vector3.zero;
            bool gpGroundOk = _cam != null && _cam.ScreenToGround(gpScreenPos, out gpGround);
            if (!gpGroundOk) gpGround = Vector3.zero;
            if (gpOverMini) { gpGround = gpMiniWorld; gpGroundOk = true; }

            if (gp.buttonEast.wasPressedThisFrame)
            {
                if (_mode != Mode.None) CancelMode();
                else if (_buildMenu) { _buildMenu = false; _panelTimer = 0f; _audio?.PlayUiClick(); }
                else if (_dragging) { _dragging = false; _hud?.SetSelectionBox(false, Vector2.zero, Vector2.zero); }
                else if (ActiveSelection.Selected.Count > 0) { ActiveSelection.Clear(); _subgroup = 0; _panelTimer = 0f; _audio?.PlayUiClick(); }
                return;
            }

            if (gp.buttonSouth.wasPressedThisFrame)
            {
                _gamepadCursorActive = true;
                if (_mode != Mode.None && (!gpOverHud || gpOverMini))
                {
                    if (gpGroundOk) ConfirmMode(gpGround, gpOverMini ? 0 : PickEntity(gpScreenPos));
                }
                else if (gpOverMini)
                {
                    _cam?.JumpTo(gpMiniWorld);
                }
                else if (!gpOverHud)
                {
                    int id = PickEntity(gpScreenPos);
                    bool dbl = id != 0 && id == _lastGpSelectId && Time.unscaledTime - _lastGpSelectTime < 0.35f;
                    _lastGpSelectId = id;
                    _lastGpSelectTime = Time.unscaledTime;
                    if (id == 0) ActiveSelection.Clear();
                    else if (dbl) ActiveSelection.SelectSameType(Sim, id, OnScreenIds(), additive: false);
                    else ActiveSelection.SetSingle(id);
                    _subgroup = 0;
                    _buildMenu = false;
                    _panelTimer = 0f;
                    if (id != 0) _audio?.PlayUiClick();
                }
                return;
            }

            if (gp.buttonWest.wasPressedThisFrame)
            {
                _gamepadCursorActive = true;
                if (_mode != Mode.None) CancelMode();
                else if (_buildMenu && !gpOverHud && !gpOverMini) { _buildMenu = false; _panelTimer = 0f; _audio?.PlayUiClick(); }
                else if (gpGroundOk && (!gpOverHud || gpOverMini)) HandleSmartRightClick(gpScreenPos, gpGround, gpOverMini, gpMiniWorld);
                return;
            }

            if (gp.leftShoulder.wasPressedThisFrame)
            {
                _gamepadCursorActive = true;
                CycleGamepadCommand(-1);
                return;
            }

            if (gp.rightShoulder.wasPressedThisFrame)
            {
                _gamepadCursorActive = true;
                CycleGamepadCommand(1);
                return;
            }

            if (gp.buttonNorth.wasPressedThisFrame)
            {
                _gamepadCursorActive = true;
                ExecuteGamepadCommand();
                return;
            }

            if (gp.leftStickButton.wasPressedThisFrame)
            {
                CycleUnderAttackAlert();
                return;
            }

            if (gp.selectButton.wasPressedThisFrame)
            {
                SelectAllCombatArmy();
                return;
            }
        }

        private void CycleGamepadCommand(int delta)
        {
            if (_currentCommands == null || _currentCommands.Count == 0)
            {
                if (ActiveHeroIds.Count > 0)
                {
                    _gamepadHeroCycle = ((_gamepadHeroCycle + delta) % ActiveHeroIds.Count + ActiveHeroIds.Count) % ActiveHeroIds.Count;
                    OnHeroCard(ActiveHeroIds[_gamepadHeroCycle], dbl: true);
                }
                return;
            }

            var valid = new List<int>(_currentCommands.Count);
            for (int i = 0; i < _currentCommands.Count; i++)
                if (_currentCommands[i] != null) valid.Add(i);
            if (valid.Count == 0) return;

            int pos = valid.IndexOf(_gamepadCommandIndex);
            if (pos < 0) pos = delta > 0 ? 0 : valid.Count - 1;
            else pos = (pos + delta + valid.Count) % valid.Count;

            _gamepadCommandIndex = valid[pos];
            var cmd = _currentCommands[_gamepadCommandIndex];
            _audio?.PlayUiClick();
            string hk = string.IsNullOrEmpty(cmd.Hotkey) ? "" : " [" + cmd.Hotkey + "]";
            string state = cmd.Enabled ? "" : " (" + ConquestLocalization.T("ctrl.unavailable", "indisponível", "unavailable") + ")";
            _hud?.SetCenterHint(ConquestLocalization.Format("ctrl.gp_cmd_hint",
                "Comando {0}/{1}: {2}{3}{4} (Y ativa)",
                "Command {0}/{1}: {2}{3}{4} (Y activates)",
                pos + 1, valid.Count, cmd.Label, hk, state));
        }

        private void ExecuteGamepadCommand()
        {
            if (_currentCommands != null && _gamepadCommandIndex >= 0 && _gamepadCommandIndex < _currentCommands.Count)
            {
                var cmd = _currentCommands[_gamepadCommandIndex];
                if (cmd != null)
                {
                    if (cmd.Enabled) cmd.OnClick?.Invoke();
                    else
                    {
                        _audio?.PlayError();
                        if (!string.IsNullOrEmpty(cmd.Tooltip)) _hud?.SetCenterHint(FirstLine(cmd.Tooltip));
                    }
                    return;
                }
            }
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            if (prim != null && prim.Alive && prim.Faction == Human && !prim.IsBuilding && !_buildMenu)
                BeginAttackMoveMode();
            else
                CycleGamepadCommand(1);
        }

        private SquadControlRelay PickRelayAtScreen(Vector2 screen)
        {
            if (Sim == null || Sim.Relays == null || _cam == null || _cam.Cam == null) return null;
            SquadControlRelay best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < Sim.Relays.Count; i++)
            {
                var r = Sim.Relays[i];
                if (r == null) continue;
                Vector3 basePos = ToWorld(r.Pos);
                Vector3 midPos = basePos + Vector3.up * 2.2f;
                Vector3 spBase = _cam.Cam.WorldToScreenPoint(basePos);
                Vector3 spMid = _cam.Cam.WorldToScreenPoint(midPos);
                if (spBase.z < 0f && spMid.z < 0f) continue;

                float d = float.MaxValue;
                if (spBase.z > 0f)
                {
                    Vector3 spEdge = _cam.Cam.WorldToScreenPoint(basePos + _cam.transform.right * Mathf.Max(2.2f, r.CaptureRadius * 0.45f));
                    float rad = Mathf.Max(28f, Mathf.Abs(spEdge.x - spBase.x));
                    float db = Vector2.Distance(screen, new Vector2(spBase.x, spBase.y));
                    if (db <= rad) d = Mathf.Min(d, db / rad);
                }
                if (spMid.z > 0f)
                {
                    float dm = Vector2.Distance(screen, new Vector2(spMid.x, spMid.y));
                    if (dm <= 30f) d = Mathf.Min(d, dm / 30f);
                }
                if (d < bestD)
                {
                    bestD = d;
                    best = r;
                }
            }
            return best;
        }

        private SquadControlRelay TryPickRelayOnMinimap(Vector2 screenPos)
        {
            if (Sim == null || Sim.Relays == null || _hud == null || _hud.MinimapRect == null || ActiveMap == null) return null;
            float worldSize = ActiveMap.WorldSize;
            if (worldSize <= 0.01f) return null;
            var rt = _hud.MinimapRect;
            if (!RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null)) return null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out Vector2 local)) return null;
            var r = rt.rect;
            if (r.width <= 0.001f || r.height <= 0.001f) return null;
            Vector2 localFromOrigin = new Vector2(local.x - r.xMin, local.y - r.yMin);

            SquadControlRelay best = null;
            float bestDistSq = 14f * 14f;
            for (int i = 0; i < Sim.Relays.Count; i++)
            {
                var relay = Sim.Relays[i];
                if (relay == null) continue;
                float u = Mathf.Clamp01(relay.Pos.X / worldSize);
                float v = Mathf.Clamp01(relay.Pos.Z / worldSize);
                Vector2 dotPos = new Vector2(u * r.width, v * r.height);
                float dSq = (localFromOrigin - dotPos).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = relay;
                }
            }
            return best;
        }

        private void HandleSmartRightClick(Vector2 screenPos, Vector3 ground, bool overMini, Vector3 miniWorld)
        {
            int entityId = overMini ? 0 : PickEntity(screenPos);
            SquadControlRelay targetRelay = null;
            if (overMini)
            {
                ground = miniWorld;
                targetRelay = TryPickRelayOnMinimap(screenPos);
            }
            else if (entityId == 0)
            {
                targetRelay = PickRelayAtScreen(screenPos);
            }
            if (targetRelay != null)
                ground = ToWorld(targetRelay.Pos);
            SmartCommand(ground, entityId, targetRelay, emitMinimapPing: overMini);
        }

        private int CountCombatTroops(IList<int> entityIds)
        {
            if (Sim == null || entityIds == null) return 0;
            int count = 0;
            for (int i = 0; i < entityIds.Count; i++)
            {
                var e = Sim.GetAlive(entityIds[i]);
                if (e != null && e.Faction == Human && e.IsUnitLike
                    && !e.IsWorker && !e.IsWaveUnit && !e.IsSummoned && (e.Tags & SquadUnitTags.Summoned) == 0)
                    count++;
            }
            return count;
        }

        internal static bool IsExternalModalOpen() =>
            PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor("split-character-item-context-menu")
            || PlanetDiscover.Presentation.UI.Item3DFullInspectorModal.IsAnyOpen
            || PlanetDiscover.Presentation.UI.PotionActivationAlertModal.IsAnyOpen
            || Time.frameCount <= PlanetDiscover.Presentation.UI.PotionActivationAlertModal.LastDismissedFrame
            || PlanetDiscover.Presentation.UI.ClanManagementModalPanel.IsAnyOpen
            || PlanetDiscover.Presentation.UI.DeathRewindNoticeDriver.ConsumesCancelNow
            || PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor(PlanetDiscover.Presentation.UI.SpaceDeathModalOverlay.InputGateOwner)
            || PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor(PlanetDiscover.Presentation.UI.CosmicMapPathMinigameOverlay.ModalOwnerKey)
            || PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor("GlobalOnlineChatInput")
            || PlanetDiscover.Presentation.UI.HudShortcutsMenu.IsAnyBlockingInput
            || (!PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor(SquadBattleLauncher.InputOwner)
                && PlanetDiscover.Presentation.Input.UIInputBlocker.AreGameplayKeysBlocked)
            || PlanetDiscover.Presentation.Input.GameInputBindings.IsListening
            || PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused();

        private static string FirstLine(string s) { int i = s.IndexOf('\n'); return i < 0 ? s : s.Substring(0, i); }

        private static bool TryLetterKey(char ch, out Key key)
        {
            ch = char.ToUpperInvariant(ch);
            if (ch >= 'A' && ch <= 'Z') { key = Key.A + (ch - 'A'); return true; }
            key = Key.None; return false;
        }

        private bool MinimapPoint(Vector2 screen, out Vector3 world)
        {
            world = Vector3.zero;
            if (_hud == null || _hud.MinimapRect == null) return false;
            if (_fog != null)
                return _fog.TryGetWorldPointFromMinimap(_hud.MinimapRect, screen, out world, null, clampWhenDragging: false);
            var rt = _hud.MinimapRect;
            if (!RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null)) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, null, out Vector2 local);
            var r = rt.rect;
            if (r.width <= 0.001f || r.height <= 0.001f) return false;
            float u = Mathf.Clamp01((local.x - r.xMin) / r.width), v = Mathf.Clamp01((local.y - r.yMin) / r.height);
            float size = ActiveMap != null ? ActiveMap.WorldSize : 0f;
            if (size <= 0.01f) return false;
            world = new Vector3(u * size, 0f, v * size);
            return true;
        }

        // ── Seleção ──

        internal int PickHoverCandidate(Vector2 screen)
        {
            if (_ended || Sim == null || _cam == null || _cam.Cam == null || AnyModalOpen || IsExternalModalOpen())
                return 0;
            if (_hud != null && _hud.IsPointerOverHud(screen))
                return 0;
            return PickEntity(screen);
        }

        private int PickEntity(Vector2 screen)
        {
            if (Sim == null || _cam == null || _cam.Cam == null) return 0;
            int best = 0; float bestD = float.MaxValue;
            foreach (var kv in _views)
            {
                var v = kv.Value;
                if (v == null || v.IsDying || !v.gameObject.activeInHierarchy) continue;
                var e = Sim.GetAlive(kv.Key);
                if (e == null) continue;
                if (!Sim.IsVisibleTo(Human, e)) continue;
                var center = v.CenterPosition;
                var sp = _cam.Cam.WorldToScreenPoint(center);
                if (sp.z < 0f) continue;
                var edge = _cam.Cam.WorldToScreenPoint(center + _cam.transform.right * v.PickRadius);
                float rad = Mathf.Max(18f, Mathf.Abs(edge.x - sp.x) * 1.15f);
                float d = Vector2.Distance(screen, new Vector2(sp.x, sp.y));
                if (d > rad) continue;
                float score = d / rad + (e.IsUnitLike ? 0f : 0.35f);
                if (score < bestD) { bestD = score; best = e.Id; }
            }
            return best;
        }

        private List<int> OnScreenIds()
        {
            var list = new List<int>();
            foreach (var e in Sim.Entities)
            {
                if (!e.Alive || !Sim.IsVisibleTo(Human, e)) continue;
                Vector3 worldPos = _views.TryGetValue(e.Id, out var v) && v != null
                    ? v.CenterPosition
                    : ResolveEntityCenter(e.Id, e.Pos, 0.8f);
                var sp = _cam.Cam.WorldToScreenPoint(worldPos);
                if (sp.z > 0f && sp.x >= 0 && sp.y >= 0 && sp.x <= Screen.width && sp.y <= Screen.height) list.Add(e.Id);
            }
            return list;
        }

        private void ClickSelect(Vector2 mp)
        {
            int id = PickEntity(mp);
            bool dbl = id != 0 && id == _lastClickId && Time.unscaledTime - _lastClickTime < 0.35f;
            _lastClickId = id; _lastClickTime = Time.unscaledTime;
            if (id == 0) { if (!Shift) ActiveSelection.Clear(); }
            else if (dbl || Ctrl) ActiveSelection.SelectSameType(Sim, id, OnScreenIds(), Shift);
            else if (Shift) ActiveSelection.Toggle(Sim, id);
            else ActiveSelection.SetSingle(id);
            _subgroup = 0; _buildMenu = false; _panelTimer = 0f;
        }

        private void BoxSelect(Vector2 a, Vector2 b)
        {
            if (Sim == null || _cam == null || _cam.Cam == null) return;
            var min = Vector2.Min(a, b); var max = Vector2.Max(a, b);
            var cands = new List<int>();
            foreach (var kv in _views)
            {
                var v = kv.Value;
                if (v == null || v.IsDying || !v.gameObject.activeInHierarchy) continue;
                var e = Sim.GetAlive(kv.Key);
                if (e == null || !Sim.IsVisibleTo(Human, e)) continue;
                var sp = _cam.Cam.WorldToScreenPoint(v.CenterPosition);
                if (sp.z < 0f) continue;
                if (sp.x >= min.x && sp.x <= max.x && sp.y >= min.y && sp.y <= max.y) cands.Add(e.Id);
            }
            ActiveSelection.ApplyBox(Sim, cands, Shift);
            _subgroup = 0; _buildMenu = false; _panelTimer = 0f;
        }

        private void CenterOnSelection()
        {
            var sel = ActiveSelection.Selected;
            if (sel.Count == 0) return;
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var id in sel) { var e = Sim.GetAlive(id); if (e != null) { sum += ToWorld(e.Pos); n++; } }
            if (n > 0) _cam.FlyTo(sum / n);
        }

        private void OnHeroCard(int id, bool dbl)
        {
            var h = Sim.Get(id);
            if (h == null) return;
            if (h.HeroDead)
            {
                _audio?.PlayError();
                _hud.SetCenterHint(ConquestLocalization.Format("ctrl.hero_reviving",
                    "{0} renasce em {1} s.",
                    "{0} revives in {1} s.",
                    h.NamePt, Mathf.CeilToInt(h.ReviveTimer)));
                return;
            }
            _audio?.PlayUiClick();
            if (Shift) ActiveSelection.Toggle(Sim, id); else ActiveSelection.SetSingle(id);
            if (dbl) _cam.FlyTo(ToWorld(h.Pos));
            _subgroup = 0; _buildMenu = false; _panelTimer = 0f;
        }

        private void OnQueueSlot(int index)
        {
            var b = ActiveSelection.Primary(Sim, _subgroup);
            if (b != null && b.IsBuilding && b.Faction == Human) { _audio?.PlayUiClick(); Sim.CancelProduction(b, index); _panelTimer = 0f; }
        }

        private int _idleCursor;
        private void SelectIdleWorker()
        {
            var idle = new List<SquadEntity>();
            foreach (var e in Sim.Entities) if (e.Faction == Human && e.IsWorker && e.Alive && e.Order.Type == SquadOrderType.None) idle.Add(e);
            if (idle.Count == 0)
            {
                _audio?.PlayError();
                _hud.SetCenterHint(ConquestLocalization.T("ctrl.no_idle_workers",
                    "Nenhum coletor ocioso.",
                    "No idle workers."));
                return;
            }
            _audio?.PlayUiClick();
            var w = idle[_idleCursor++ % idle.Count];
            if (Shift) ActiveSelection.Toggle(Sim, w.Id); else ActiveSelection.SetSingle(w.Id);
            _cam.FlyTo(ToWorld(w.Pos));
            _panelTimer = 0f;
        }

        // ── Comandos ──

        private List<int> OwnedSelection(bool unitsOnly)
        {
            var list = new List<int>();
            foreach (var id in ActiveSelection.Selected)
            {
                var e = Sim.GetAlive(id);
                if (e != null && e.Faction == Human && (!unitsOnly || e.IsUnitLike)) list.Add(id);
            }
            return list;
        }

        private static SquadOrderSfxKind ToOrderSfxKind(SquadOrderType type)
        {
            switch (type)
            {
                case SquadOrderType.Attack:
                case SquadOrderType.AttackMove:
                    return SquadOrderSfxKind.Attack;
                case SquadOrderType.Gather:
                case SquadOrderType.ReturnCargo:
                    return SquadOrderSfxKind.Gather;
                case SquadOrderType.Build:
                    return SquadOrderSfxKind.Build;
                case SquadOrderType.Repair:
                    return SquadOrderSfxKind.Repair;
                case SquadOrderType.Hold:
                    return SquadOrderSfxKind.Hold;
                case SquadOrderType.Stop:
                    return SquadOrderSfxKind.Stop;
                case SquadOrderType.Patrol:
                    return SquadOrderSfxKind.Patrol;
                case SquadOrderType.Cast:
                    return SquadOrderSfxKind.Ability;
                default:
                    return SquadOrderSfxKind.Move;
            }
        }

        private static string LocalizedCommandResult(SquadCommandResult r)
        {
            switch (r)
            {
                case SquadCommandResult.NotEnoughMinerals:
                    return ConquestLocalization.T("err.insufficient_resources", "Recursos insuficientes.", "Insufficient resources.");
                case SquadCommandResult.NotEnoughMetals:
                    return ConquestLocalization.T("err.insufficient_metals", "Metal insuficiente.", "Insufficient metals.");
                case SquadCommandResult.NotEnoughOrganic:
                    return ConquestLocalization.T("err.insufficient_organic", "Orgânico insuficiente.", "Not enough Organic.");
                case SquadCommandResult.SupplyBlocked:
                    return ConquestLocalization.T("err.insufficient_supply", "Suprimento insuficiente.", "Insufficient supply.");
                case SquadCommandResult.MissingRequirement:
                    return ConquestLocalization.T("err.no_building", "Estrutura necessária ausente.", "Required building missing.");
                case SquadCommandResult.InvalidPlacement:
                    return ConquestLocalization.T("err.blocked_tile", "Posição bloqueada.", "Blocked position.");
                case SquadCommandResult.NotReady:
                    return ConquestLocalization.T("err.cooldown_active", "Ainda não está pronto.", "Not ready yet.");
                case SquadCommandResult.QueueFull:
                    return ConquestLocalization.T("hud.queue_full", "Fila de produção cheia.", "Production queue is full.");
                case SquadCommandResult.Invalid:
                    return ConquestLocalization.T("err.invalid_target", "Comando inválido.", "Invalid command.");
                default:
                    return "";
            }
        }

        private static string LocalizedAttackCounterSummary(SquadAttackType t)
        {
            var lang = LocalizationCatalog.ActiveLanguage;
            if (lang == GameLanguage.BR || lang == GameLanguage.PT)
                return SquadTechTreeAndCounterRules.AttackCounterSummaryPt(t);
            string atk = AttackTypePt(t);
            switch (t)
            {
                case SquadAttackType.Pierce: return atk + " (+ vs " + ArmorTypePt(SquadArmorType.Light) + " / " + ArmorTypePt(SquadArmorType.Unarmored) + ")";
                case SquadAttackType.Siege: return atk + " (+ vs " + ArmorTypePt(SquadArmorType.Fortified) + ")";
                case SquadAttackType.Magic: return atk + " (+ vs " + ArmorTypePt(SquadArmorType.Heavy) + ")";
                case SquadAttackType.Chaos: return atk + " (100% vs " + ArmorTypePt(SquadArmorType.Divine) + " / " + ArmorTypePt(SquadArmorType.Fortified) + ")";
                case SquadAttackType.Hero: return atk + " (100% vs " + ArmorTypePt(SquadArmorType.Hero) + ")";
                default: return atk;
            }
        }

        private static string LocalizedArmorStrengthSummary(SquadArmorType t)
        {
            var lang = LocalizationCatalog.ActiveLanguage;
            if (lang == GameLanguage.BR || lang == GameLanguage.PT)
                return SquadTechTreeAndCounterRules.ArmorStrengthSummaryPt(t);
            return ConquestLocalization.T("hud.armor", "Armadura", "Armor") + ": " + ArmorTypePt(t);
        }

        private static readonly Color OrderColorAttack = new Color(1f, 0.26f, 0.30f);      // crimson
        private static readonly Color OrderColorMove = new Color(0.30f, 0.98f, 0.52f);       // emerald
        private static readonly Color OrderColorGather = new Color(1f, 0.86f, 0.28f);        // gold
        private static readonly Color OrderColorReturnCargo = new Color(1f, 0.58f, 0.16f);   // amber
        private static readonly Color OrderColorRepair = new Color(0.36f, 0.94f, 0.86f);     // cyan-gold primary
        private static readonly Color OrderColorRepairGold = new Color(1f, 0.84f, 0.30f);    // cyan-gold accent
        private static readonly Color OrderColorRally = new Color(0.32f, 0.88f, 1f);         // cyan

        private static Color ResolveRightClickFeedbackColor(SquadOrderType type, bool isRally)
        {
            if (isRally) return OrderColorRally;
            switch (type)
            {
                case SquadOrderType.Attack:
                case SquadOrderType.AttackMove:
                    return OrderColorAttack;
                case SquadOrderType.Gather:
                    return OrderColorGather;
                case SquadOrderType.ReturnCargo:
                    return OrderColorReturnCargo;
                case SquadOrderType.Repair:
                    return OrderColorRepair;
                case SquadOrderType.Move:
                default:
                    return OrderColorMove;
            }
        }

        private void SmartCommand(Vector3 ground, int clickedId, SquadControlRelay targetRelay = null, bool emitMinimapPing = false)
        {
            var owned = OwnedSelection(false);
            if (owned.Count == 0) return;
            bool hasOwnedBuilding = false;
            for (int i = 0; i < owned.Count; i++)
            {
                var oe = Sim.GetAlive(owned[i]);
                if (oe != null && oe.IsBuilding) { hasOwnedBuilding = true; break; }
            }
            var point = new Vec2(ground.x, ground.z);
            var type = SquadSmartCommand.Issue(Sim, owned, Human, point, clickedId, Shift);
            bool isRally = type == SquadOrderType.None && hasOwnedBuilding;
            if (type == SquadOrderType.None && !isRally)
            {
                _panelTimer = 0f;
                return;
            }
            _audio?.PlayOrderAck(isRally ? SquadOrderSfxKind.Rally : ToOrderSfxKind(type));
            if (type == SquadOrderType.Attack || type == SquadOrderType.AttackMove)
            {
                if (Sim.TerraNovaTutorial?.Step == TerraNovaTutorialStep.Step4_CommandAttack)
                    Sim.TerraNovaTutorial.NotifyAttackCommandIssued(CountCombatTroops(owned));
            }
            var clicked = clickedId != 0 ? Sim.GetAlive(clickedId) : null;
            Color c = ResolveRightClickFeedbackColor(type, isRally);
            Vector3 markerPos = clicked != null ? ToWorld(clicked.Pos) : (targetRelay != null ? ToWorld(targetRelay.Pos) : ground);
            SpawnOrderMarker(markerPos, c);
            if (type == SquadOrderType.Repair)
                SpawnRing(markerPos + Vector3.up * 0.04f, OrderColorRepairGold, 2.0f, 0.42f);
            if (isRally)
                UpdateRallyBeam();
            if (emitMinimapPing && _fog != null)
                _fog.Ping(new Vector2(markerPos.x, markerPos.z), c, invokeSfx: false);
            if (targetRelay != null)
            {
                SpawnRing(markerPos, c, 4.2f, 0.4f);
                if (type == SquadOrderType.Move)
                    _hud?.SetCenterHint(ConquestLocalization.Format("ctrl.move_relay", "Avançando para {0}.", "Moving to {0}.", targetRelay.NamePt));
                else if (isRally)
                    _hud?.SetCenterHint(ConquestLocalization.Format("ctrl.rally_relay", "Ponto de encontro em {0}.", "Rally point at {0}.", targetRelay.NamePt));
            }
            if (clicked != null && _views.TryGetValue(clicked.Id, out var cv) && cv != null && type == SquadOrderType.Attack)
            {
                SpawnRing(cv.transform.position, c, cv.PickRadius * 2.4f, 0.35f);
                if (cv.FlightAltitude > 1.5f) SpawnBurst(cv.CenterPosition, c, cv.PickRadius * 1.6f, 0.28f);
            }
            _panelTimer = 0f;
        }

        private void BeginTarget(TargetKind kind, string hint, int castHero = 0, int slot = 0)
        {
            _mode = Mode.Target; _targetKind = kind; _castHeroId = castHero; _castSlot = slot;
            _hud?.SetCenterHint(hint);
        }

        private void BeginPlace(string buildingId)
        {
            var d = SquadCatalog.Building(buildingId);
            if (d == null) return;
            var p = Sim.Player(Human);
            if (p.Minerals < d.CostMinerals) { _audio?.PlayError(); _hud?.SetCenterHint(LocalizedCommandResult(SquadCommandResult.NotEnoughMinerals)); return; }
            if (p.Metals < d.CostMetals) { _audio?.PlayError(); _hud?.SetCenterHint(LocalizedCommandResult(SquadCommandResult.NotEnoughMetals)); return; }
            _audio?.PlayUiClick();
            _shiftBuildWorkerId = 0;
            _mode = Mode.Place; _placeId = buildingId;
            _hud?.SetCenterHint(ConquestLocalization.Format("ctrl.place_hint",
                "Posicione: {0}  (clique esquerdo confirma, Shift mantém, botão direito cancela)",
                "Place: {0}  (left-click confirms, Shift queues, right-click cancels)",
                d.NamePt));
        }

        private void CancelMode()
        {
            _mode = Mode.None; _placeId = null;
            _shiftBuildWorkerId = 0;
            DestroyGhost();
            SetTargetReticleVisible(false);
            _hud?.SetCenterHint("");
        }

        private void ConfirmMode(Vector3 ground, int clickedId)
        {
            var point = new Vec2(ground.x, ground.z);
            var units = OwnedSelection(true);
            bool keep = Shift;
            if (_mode == Mode.Place)
            {
                SquadEntity worker = null;
                if (keep && _shiftBuildWorkerId != 0)
                {
                    var chained = Sim.GetAlive(_shiftBuildWorkerId);
                    if (chained != null && chained.Faction == Human && chained.IsWorker && chained.Queue.Count < SquadBattleSim.MaxOrderQueue)
                        worker = chained;
                }
                if (worker == null)
                    worker = BestBuilder(point);
                if (worker == null)
                {
                    _audio?.PlayError();
                    _hud?.SetCenterHint(ConquestLocalization.T("ctrl.select_worker_build",
                        "Selecione um coletor para construir.",
                        "Select a worker to build."));
                    CancelMode();
                    return;
                }
                var eval = SquadPlacementRules.Evaluate(Sim, Human, _placeId, point);
                if (!eval.CanPlace)
                {
                    _audio?.PlayError();
                    _hud?.SetCenterHint(LocalizedPlacementFailReason(eval.OverallReason));
                    return;
                }
                var r = Sim.OrderBuild(worker, _placeId, eval.SnappedCenter, Shift);
                if (r != SquadCommandResult.Ok)
                {
                    _audio?.PlayError();
                    _hud?.SetCenterHint(LocalizedCommandResult(r));
                    return;
                }
                if (keep) _shiftBuildWorkerId = worker.Id;
                _audio?.PlayBuildPlaced();
                SpawnOrderMarker(ToWorld(eval.SnappedCenter), new Color(0.28f, 0.96f, 0.62f));
                MarkQueuedBuildMarkersDirty();
                RefreshQueuedBuildMarkers(force: true);
                if (!keep) CancelMode();
                return;
            }
            switch (_targetKind)
            {
                case TargetKind.OrbitalStrike:
                {
                    if (Sim.TryCallOrbitalStrike(Human, point, out string orbitalReason))
                    {
                        _audio?.PlayOrderAck(SquadOrderSfxKind.Ability);
                        // Ring + vertical beam are rendered once by HandleTacticalEvent(OrbitalStrikeTelegraph).
                        SpawnOrderMarker(ground, new Color(1f, 0.92f, 0.45f));
                        keep = false;
                    }
                    else
                    {
                        _audio?.PlayError();
                        _hud?.SetCenterHint(string.IsNullOrEmpty(orbitalReason)
                            ? ConquestLocalization.T("ctrl.orbital_unavailable", "Ataque Orbital indisponível.", "Orbital Strike unavailable.")
                            : orbitalReason);
                    }
                    break;
                }
                case TargetKind.Move:
                    Sim.IssueGroupOrder(units, SquadOrder.Move(point), Shift);
                    _audio?.PlayOrderAck(SquadOrderSfxKind.Move);
                    SpawnOrderMarker(ground, OrderColorMove);
                    break;
                case TargetKind.Patrol:
                    Sim.IssueGroupOrder(units, SquadOrder.Patrol(point), Shift);
                    _audio?.PlayOrderAck(SquadOrderSfxKind.Patrol);
                    SpawnOrderMarker(ground, new Color(0.5f, 0.8f, 1f));
                    break;
                case TargetKind.AttackMove:
                {
                    var atkTarget = clickedId != 0 ? Sim.GetAlive(clickedId) : null;
                    if (atkTarget != null && SquadBattleSim.AreEnemies(Human, atkTarget.Faction))
                    {
                        Sim.IssueGroupOrder(units, SquadOrder.Attack(clickedId), Shift);
                        Vector3 atkPos = ToWorld(atkTarget.Pos);
                        SpawnOrderMarker(atkPos, OrderColorAttack);
                        if (_views.TryGetValue(atkTarget.Id, out var av) && av != null)
                        {
                            SpawnRing(av.transform.position, OrderColorAttack, av.PickRadius * 2.4f, 0.35f);
                            if (av.FlightAltitude > 1.5f) SpawnBurst(av.CenterPosition, OrderColorAttack, av.PickRadius * 1.6f, 0.28f);
                        }
                    }
                    else
                    {
                        Sim.IssueGroupOrder(units, SquadOrder.AttackMove(point), Shift);
                        SpawnOrderMarker(ground, OrderColorAttack);
                    }
                    if (Sim.TerraNovaTutorial?.Step == TerraNovaTutorialStep.Step4_CommandAttack)
                        Sim.TerraNovaTutorial.NotifyAttackCommandIssued(CountCombatTroops(units));
                    _audio?.PlayOrderAck(SquadOrderSfxKind.Attack);
                    break;
                }
                case TargetKind.Gather:
                {
                    var node = clickedId != 0 ? Sim.GetAlive(clickedId) : null;
                    if (node == null || !node.IsResource)
                    {
                        _audio?.PlayError();
                        _hud?.SetCenterHint(ConquestLocalization.T("ctrl.choose_resource",
                            "Escolha um campo de cristal ou veio de metal.",
                            "Select a crystal field or metal vein."));
                        return;
                    }
                    var ws = new List<int>();
                    foreach (var id in units)
                    {
                        var u = Sim.GetAlive(id);
                        if (u != null && u.IsWorker) ws.Add(id);
                    }
                    if (ws.Count == 0)
                    {
                        _audio?.PlayError();
                        _hud?.SetCenterHint(ConquestLocalization.T("ctrl.select_worker_gather",
                            "Selecione ao menos um coletor para coletar.",
                            "Select at least one worker to gather."));
                        return;
                    }
                    Sim.IssueGroupOrder(ws, SquadOrder.Gather(node.Id), Shift);
                    _audio?.PlayOrderAck(SquadOrderSfxKind.Gather);
                    SpawnOrderMarker(ToWorld(node.Pos), OrderColorGather);
                    break;
                }
                case TargetKind.Repair:
                {
                    var bldg = clickedId != 0 ? Sim.GetAlive(clickedId) : null;
                    if (bldg == null || !bldg.IsBuilding || bldg.Faction != Human)
                    {
                        _audio?.PlayError();
                        _hud?.SetCenterHint(ConquestLocalization.T("ctrl.choose_repair_target",
                            "Escolha uma estrutura aliada danificada ou em construção para reparar.",
                            "Select a damaged or unfinished allied structure to repair."));
                        return;
                    }
                    var ws = new List<int>();
                    foreach (var id in units)
                    {
                        var u = Sim.GetAlive(id);
                        if (u != null && u.IsWorker) ws.Add(id);
                    }
                    if (ws.Count == 0)
                    {
                        _audio?.PlayError();
                        _hud?.SetCenterHint(ConquestLocalization.T("ctrl.select_worker_repair",
                            "Selecione ao menos um coletor para reparar.",
                            "Select at least one worker to repair."));
                        return;
                    }
                    var rr = Sim.OrderRepair(ws, bldg.Id, Shift);
                    if (rr != SquadCommandResult.Ok)
                    {
                        _audio?.PlayError();
                        _hud?.SetCenterHint(LocalizedCommandResult(rr));
                        return;
                    }
                    _audio?.PlayOrderAck(SquadOrderSfxKind.Repair);
                    Vector3 repPos = ToWorld(bldg.Pos);
                    SpawnOrderMarker(repPos, OrderColorRepair);
                    SpawnRing(repPos + Vector3.up * 0.04f, OrderColorRepairGold, 2.0f, 0.42f);
                    break;
                }
                case TargetKind.Rally:
                    foreach (var id in OwnedSelection(false)) { var b = Sim.Get(id); if (b != null && b.IsBuilding) Sim.SetRally(b, point, clickedId); }
                    _audio?.PlayOrderAck(SquadOrderSfxKind.Rally);
                    SpawnOrderMarker(ground, OrderColorRally);
                    UpdateRallyBeam();
                    break;
                case TargetKind.Cast:
                {
                    var caster = Sim.GetAlive(_castHeroId);
                    if (caster == null) break;
                    var r = caster.IsHero
                        ? Sim.OrderCast(caster, _castSlot, clickedId, point, Shift)
                        : Sim.OrderUnitCast(caster.Id, _castSlot, clickedId, point, Shift);
                    if (r != SquadCommandResult.Ok)
                    {
                        _audio?.PlayError();
                        _hud?.SetCenterHint(LocalizedCommandResult(r));
                        if (r == SquadCommandResult.Invalid) return;
                    }
                    else
                    {
                        _audio?.PlayOrderAck(SquadOrderSfxKind.Ability);
                    }
                    break;
                }
            }
            if (!keep) CancelMode();
            _panelTimer = 0f;
        }

        private SquadEntity BestBuilder(Vec2 at)
        {
            SquadEntity best = null; float bd = float.MaxValue;
            foreach (var id in OwnedSelection(true))
            {
                var e = Sim.GetAlive(id);
                if (e == null || !e.IsWorker) continue;
                float d = Vec2.SqrDistance(e.Pos, at) + (e.Order.Type == SquadOrderType.Build ? 10000f : 0f);
                if (d < bd) { bd = d; best = e; }
            }
            if (best != null) return best;
            // Fallback RTS: recruta o coletor ocioso/disponivel mais proximo
            foreach (var e in Sim.Entities)
            {
                if (!e.Alive || e.Faction != Human || !e.IsWorker) continue;
                float penalty = e.Order.Type == SquadOrderType.Build ? 25000f : (e.Order.Type == SquadOrderType.None ? 0f : 400f);
                float d = Vec2.SqrDistance(e.Pos, at) + penalty;
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        // ── Card de comandos (Ghost Placement agora vive em SquadBattleController.PlacementGhost.cs) ──

        private const string PcIconPrefix = "Textures/UI/PlanetaryConquest/Icons/";

        private SquadCommandButton Btn(string label, string hotkey, string iconKey, string tooltip, bool enabled, Action click, string cost = null, float cd = 0f, bool hl = false)
            => new SquadCommandButton { Label = label, Hotkey = hotkey, IconKey = iconKey, Tooltip = tooltip, Enabled = enabled, OnClick = click, CostText = cost, Cooldown01 = cd, Highlight = hl };

        private static string Cost(int minerals, int metals, int supply = 0)
        {
            string s = minerals + " " + ConquestLocalization.T("res.minerals", "Minerais", "Minerals");
            if (metals > 0) s += "  |  " + metals + " " + ConquestLocalization.T("res.metals", "Metais", "Metals");
            if (supply > 0) s += "  |  " + supply + " " + ConquestLocalization.T("res.supply", "Supr.", "Sup.");
            return s;
        }

        private static string FormatUpgradeDuration(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            if (total < 60) return total + "s";
            int mins = total / 60;
            int secs = total % 60;
            return secs > 0 ? $"{mins}m {secs}s" : $"{mins}m";
        }

        private void ExecuteStructureUpgrade(SquadStructureBranch branch, string branchLabel, int targetLv, float durationSec)
        {
            var res = Sim.TryUpgradeStructure(Human, branch);
            if (res == SquadCommandResult.Ok)
            {
                _audio?.PlayStructureUpgradeStarted();
                var active = Sim.GetStructureUpgradeOrder(Human, branch);
                int lv = active != null ? active.TargetLevel : targetLv;
                string durText = FormatUpgradeDuration(active != null ? active.RemainingSeconds : durationSec);
                _hud?.PushAlert(
                    ConquestLocalization.Format(
                        "pc.upgrade_started_fmt",
                        "Evoluindo {0} para Nv.{1} ({2})...",
                        "Upgrading {0} to Lv.{1} ({2})...",
                        branchLabel, lv, durText),
                    new Color(1f, 0.88f, 0.42f));
            }
            else
            {
                _audio?.PlayError();
                _hud?.SetCenterHint(res == SquadCommandResult.NotReady
                    ? ConquestLocalization.T(
                        "pc.err.upgrade_in_progress",
                        "Esta estrutura já está em evolução.",
                        "Already upgrading this structure.")
                    : LocalizedCommandResult(res));
            }
            _panelTimer = 0f;
        }

        private static int StructureCancelRefundPercent =>
            (int)Math.Round(SquadStructureUpgradeTimerRules.CancelRefundRatio * 100f);

        private static string ApplyRefundPercent(string text, int pct)
        {
            if (string.IsNullOrEmpty(text) || pct == 75) return text;
            return text.Replace("75 %", pct + "%").Replace("75%", pct + "%");
        }

        private void ExecuteCancelStructureUpgrade(SquadStructureBranch branch, string branchLabel)
        {
            var res = Sim.TryCancelStructureUpgrade(Human, branch, out int crRef, out int mtRef);
            if (res == SquadCommandResult.Ok)
            {
                int refundPct = StructureCancelRefundPercent;
                _audio?.PlayStructureUpgradeCanceled();
                string refundDetail = crRef > 0 || mtRef > 0
                    ? $" (+{crRef} {ConquestLocalization.T("res.minerals", "Minerais", "Minerals")}"
                        + (mtRef > 0 ? $", +{mtRef} {ConquestLocalization.T("res.metals", "Metais", "Metals")}" : "")
                        + ")"
                    : "";
                _hud?.PushAlert(
                    ApplyRefundPercent(ConquestLocalization.Format(
                        "pc.upgrade_canceled_fmt",
                        $"Evolução cancelada: {{0}} (reembolso +{refundPct}%)",
                        $"Upgrade canceled: {{0}} (+{refundPct}% refund)",
                        branchLabel), refundPct) + refundDetail,
                    new Color(1f, 0.72f, 0.42f));
            }
            else
            {
                _audio?.PlayError();
                _hud?.SetCenterHint(LocalizedCommandResult(res));
            }
            _panelTimer = 0f;
        }

        private List<SquadCommandButton> BuildCommands()
        {
            var cmds = new List<SquadCommandButton>();
            _currentCommands = cmds;
            if (_ended || Sim == null)
            {
                _mode = Mode.None;
                _placeId = null;
                _buildMenu = false;
                _shiftBuildWorkerId = 0;
                HideTransientInputVisuals();
                return cmds;
            }
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            if (prim == null || prim.Faction != Human || !prim.Alive) { _buildMenu = false; return cmds; }

            if (prim.IsBuilding)
            {
                _buildMenu = false;
                if (prim.UnderConstruction)
                {
                    int buildRefundPct = StructureCancelRefundPercent;
                    string cancelLbl = ConquestLocalization.T("cmd.cancel_build", "Cancelar Obra", "Cancel Build");
                    cmds.Add(Btn(
                        cancelLbl,
                        "X",
                        PcIconPrefix + "icon_pc_cancel",
                        ApplyRefundPercent(ConquestLocalization.T("ctrl.cancel_build_tip",
                            $"Cancelar Obra ({buildRefundPct}%)\nInterrompe a construção atual e reembolsa {buildRefundPct}% dos Minerais e Metais gastos.",
                            $"Cancel Build ({buildRefundPct}%)\nStops construction and refunds {buildRefundPct}% of spent Minerals and Metals."), buildRefundPct),
                        true,
                        () =>
                        {
                            var cr = Sim.CancelConstruction(prim, SquadStructureUpgradeTimerRules.CancelRefundRatio);
                            if (cr == SquadCommandResult.Ok) _audio?.PlayUiClick();
                            else _audio?.PlayError();
                            _hud.SetCenterHint(cr == SquadCommandResult.Ok
                                ? ApplyRefundPercent(ConquestLocalization.T("ctrl.build_cancelled_refund",
                                    $"Obra cancelada ({buildRefundPct}% reembolsado).",
                                    $"Construction cancelled ({buildRefundPct}% refunded)."), buildRefundPct)
                                : LocalizedCommandResult(cr));
                            _panelTimer = 0f;
                        }));
                    return cmds;
                }
                var p = Sim.Player(Human);
                var sameType = new List<SquadEntity>();
                foreach (var id in ActiveSelection.Selected) { var b = Sim.GetAlive(id); if (b != null && b.Faction == Human && b.DefId == prim.DefId && b.IsCompleteBuilding) sameType.Add(b); }
                foreach (var uid in prim.Building.Trains)
                {
                    var u = SquadCatalog.Unit(uid);
                    var r = Sim.CanTrain(prim, uid);
                    string reqStr = r == SquadCommandResult.MissingRequirement && u.RequiresBuilding != null
                        ? "\n<color=#ff8080>" + ConquestLocalization.Format("ctrl.requires_fmt", "Requer: {0}", "Requires: {0}", SquadCatalog.Building(u.RequiresBuilding)?.NamePt ?? u.RequiresBuilding) + "</color>"
                        : (r != SquadCommandResult.Ok ? "\n<color=#ff8080>" + LocalizedCommandResult(r) + "</color>" : "");
                    string counters = $"\n<color=#b8e8ff>{LocalizedAttackCounterSummary(u.AttackType)}</color>\n<color=#cde8b8>{LocalizedArmorStrengthSummary(u.ArmorType)}</color>";
                    string tip = u.NamePt + "\n" + u.DescriptionPt + counters + reqStr;
                    string captured = uid;
                    cmds.Add(Btn(u.NamePt, u.Hotkey, u.IconKey, tip, r == SquadCommandResult.Ok, () => TrainFrom(sameType, captured), Cost(u.CostMinerals, u.CostMetals, u.Supply)));
                }
                foreach (var upId in prim.Building.Researches)
                {
                    var up = SquadCatalog.Upgrade(upId);
                    int next = p.UpgradeLevel(upId) + 1;
                    bool maxed = next > up.MaxLevel;
                    bool inProg = p.ResearchInProgress.Contains(upId);
                    var r = maxed ? SquadCommandResult.Invalid : Sim.CanResearch(prim, upId);
                    string suffix = maxed
                        ? " (" + ConquestLocalization.T("ctrl.max_label", "máx.", "max") + ")"
                        : " - " + ConquestLocalization.Format("hud.level_fmt", "Nv.{0}", "Lv.{0}", next);
                    string errLine = !maxed && r != SquadCommandResult.Ok && !inProg
                        ? "\n<color=#ff8080>" + LocalizedCommandResult(r) + "</color>"
                        : (inProg ? "\n<color=#ffe080>" + ConquestLocalization.T("hud.training", "Pesquisando", "Researching") + "</color>" : "");
                    string tip = up.NamePt + suffix + "\n" + up.DescriptionPt + errLine;
                    string captured = upId;
                    bool canResearch = !maxed && !inProg && r == SquadCommandResult.Ok;
                    cmds.Add(Btn(up.NamePt, up.Hotkey, up.IconKey, tip, canResearch,
                        () =>
                        {
                            var rr = Sim.TryResearch(prim, captured);
                            if (rr == SquadCommandResult.Ok) _audio?.PlayOrderAck(SquadOrderSfxKind.Ability);
                            else { _audio?.PlayError(); _hud.SetCenterHint(LocalizedCommandResult(rr)); }
                            _panelTimer = 0f;
                        },
                        maxed ? null : Cost(up.CostMineralsAt(next), up.CostMetalsAt(next))));
                }
                var branch = prim.Building.StructureBranch;
                if (branch != SquadStructureBranch.None && prim.Building.MaxUpgradeLevel > 1)
                {
                    var activeOrder = Sim.GetStructureUpgradeOrder(Human, branch);
                    bool isUpgrading = prim.Upgrading || activeOrder != null;
                    int curLv = p.GetStructureLevel(branch);
                    var upgSpec = SquadStructureUpgradeRules.GetUpgradeSpec(p, branch, Human);
                    string branchLabel = upgSpec != null && !string.IsNullOrEmpty(upgSpec.TitlePt)
                        ? upgSpec.TitlePt
                        : SquadStructureUpgradeRules.BranchNamePt(branch, Human);

                    if (isUpgrading)
                    {
                        int targetLv = activeOrder != null ? activeOrder.TargetLevel : prim.UpgradeTargetLevel;
                        float totalSec = activeOrder != null ? activeOrder.TotalSeconds : prim.UpgradeTotalSeconds;
                        float remSec = activeOrder != null ? activeOrder.RemainingSeconds : prim.UpgradeRemainingSeconds;
                        float progress01 = activeOrder != null ? activeOrder.Progress01 : Mathf.Clamp01(prim.UpgradeProgress);
                        int pct = Mathf.RoundToInt(progress01 * 100f);
                        int cancelRefundPct = StructureCancelRefundPercent;
                        string remText = FormatUpgradeDuration(remSec);
                        int refCr = activeOrder != null
                            ? (int)Math.Floor(Math.Max(0, activeOrder.PaidCrystals) * (double)SquadStructureUpgradeTimerRules.CancelRefundRatio)
                            : 0;
                        int refMt = activeOrder != null
                            ? (int)Math.Floor(Math.Max(0, activeOrder.PaidMetals) * (double)SquadStructureUpgradeTimerRules.CancelRefundRatio)
                            : 0;
                        string statusLine = ConquestLocalization.Format(
                            "pc.upgrading_status_fmt",
                            "Evoluindo Nv.{0} · {1}% · {2}",
                            "Upgrading Lv.{0} · {1}% · {2}",
                            targetLv, pct, remText);
                        string cancelTipLine = ConquestLocalization.Format(
                            "pc.upgrade_cancel_tip_fmt",
                            "Cancelar evolução de {0} (reembolsa {1} cristais, {2} metais)",
                            "Cancel upgrade of {0} (refunds {1} crystals, {2} metals)",
                            branchLabel, refCr, refMt);
                        string cancelTip = statusLine + "\n" + cancelTipLine + " [Z]";
                        var capturedBranch = branch;
                        string capturedLabel = branchLabel;
                        var cancelBtn = Btn(
                            ApplyRefundPercent(ConquestLocalization.T("cmd.cancel_upgrade",
                                $"Cancelar Evolução ({cancelRefundPct}%)",
                                $"Cancel Upgrade ({cancelRefundPct}%)"), cancelRefundPct),
                            "Z",
                            PcIconPrefix + "icon_pc_cancel",
                            cancelTip,
                            true,
                            () => ExecuteCancelStructureUpgrade(capturedBranch, capturedLabel),
                            null,
                            Mathf.Clamp01(1f - progress01),
                            true);
                        cancelBtn.CooldownRemaining = Mathf.Max(0f, remSec);
                        cancelBtn.CooldownDuration = Mathf.Max(0.01f, totalSec);
                        cancelBtn.CooldownRemainingGetter = () =>
                        {
                            if (Sim == null) return 0f;
                            var ord = Sim.GetStructureUpgradeOrder(Human, capturedBranch);
                            return ord != null ? Mathf.Max(0f, ord.RemainingSeconds) : 0f;
                        };
                        cmds.Add(cancelBtn);
                    }
                    else if (upgSpec != null && !upgSpec.IsMaxed && curLv < prim.Building.MaxUpgradeLevel)
                    {
                        int nextLv = upgSpec.NextLevel;
                        int costMin = upgSpec.CostMinerals;
                        int costMet = upgSpec.CostMetals;
                        float durationSec = Sim.GetStructureUpgradeDurationSeconds(branch, nextLv);
                        string durText = FormatUpgradeDuration(durationSec);
                        var ur = Sim.CanUpgradeStructure(Human, branch);
                        string cmdTitle = ConquestLocalization.Format(
                            "cmd.upgrade_structure_fmt",
                            "Evoluir {0} -> Nv.{1} ({2})",
                            "Upgrade {0} -> Lv.{1} ({2})",
                            branchLabel, nextLv, durText);
                        string bodyLine = branch == SquadStructureBranch.Citadel
                            ? ConquestLocalization.Format("ctrl.upgrade_citadel_tip",
                                "Evoluir Centro de Comando (Tier {0} -> {1})\nAumenta HP, blindagem, suprimento (+10) e desbloqueia tecnologia avançada.",
                                "Upgrade Command Center (Tier {0} -> {1})\nIncreases HP, armor, supply (+10) and unlocks advanced tech.",
                                curLv, nextLv)
                            : upgSpec.BenefitSummaryPt;
                        if (branch != SquadStructureBranch.Citadel && !string.IsNullOrEmpty(upgSpec.UnlockSummaryPt))
                            bodyLine += "\n" + upgSpec.UnlockSummaryPt;
                        string reqLine = "";
                        if (branch != SquadStructureBranch.Citadel && p.GetStructureLevel(SquadStructureBranch.Citadel) < upgSpec.RequiredCitadelLevel)
                        {
                            string citadelLabel = SquadStructureUpgradeRules.BranchNamePt(SquadStructureBranch.Citadel, Human);
                            string reqLvLabel = ConquestLocalization.Format("hud.level_fmt", "Nv.{0}", "Lv.{0}", upgSpec.RequiredCitadelLevel);
                            reqLine = "\n<color=#ff8080>" + ConquestLocalization.Format(
                                "ctrl.requires_fmt",
                                "Requer: {0}",
                                "Requires: {0}",
                                $"{citadelLabel} {reqLvLabel}") + "</color>";
                        }
                        string errLine = "";
                        if (ur == SquadCommandResult.NotReady)
                        {
                            errLine = "\n<color=#ff8080>" + ConquestLocalization.T(
                                "pc.err.upgrade_in_progress",
                                "Esta estrutura já está em evolução.",
                                "Already upgrading this structure.") + "</color>";
                        }
                        else if (ur != SquadCommandResult.Ok && string.IsNullOrEmpty(reqLine))
                        {
                            errLine = "\n<color=#ff8080>" + LocalizedCommandResult(ur) + "</color>";
                        }
                        string tip = cmdTitle + "\n" + bodyLine + reqLine + errLine;
                        var capturedBranch = branch;
                        string capturedLabel = branchLabel;
                        cmds.Add(Btn(
                            cmdTitle,
                            "U",
                            PcIconPrefix + "icon_pc_upgrade",
                            tip,
                            ur == SquadCommandResult.Ok,
                            () => ExecuteStructureUpgrade(capturedBranch, capturedLabel, nextLv, durationSec),
                            Cost(costMin, costMet)));
                    }
                }
                if (prim.Building.Trains.Length > 0)
                    cmds.Add(Btn(
                        ConquestLocalization.T("hud.rally", "Encontro", "Rally"),
                        "J",
                        PcIconPrefix + "icon_pc_rally",
                        ConquestLocalization.T("ctrl.rally_tip",
                            "Ponto de encontro\nDefine para onde as unidades treinadas vão (botão direito também define).",
                            "Rally point\nSets where trained units move (right-click also sets it)."),
                        true,
                        () => BeginTarget(TargetKind.Rally, ConquestLocalization.T("ctrl.rally_hint",
                            "Escolha o ponto de encontro.",
                            "Select rally point."))));
                if (prim.Production.Count > 0)
                    cmds.Add(Btn(
                        ConquestLocalization.T("hud.cancel", "Cancelar", "Cancel"),
                        "X",
                        PcIconPrefix + "icon_pc_cancel",
                        ConquestLocalization.T("ctrl.cancel_queue_tip",
                            "Cancelar último item da fila (reembolso 100%).",
                            "Cancel last queue item (100% refund)."),
                        true,
                        () => { _audio?.PlayUiClick(); Sim.CancelProduction(prim, prim.Production.Count - 1); _panelTimer = 0f; }));
                return cmds;
            }

            if (!prim.IsUnitLike) return cmds;

            if (_buildMenu && prim.IsWorker)
            {
                var pBuild = Sim.Player(Human);
                _hud?.SetBuildPaletteContext(pBuild.Minerals, pBuild.Metals, pBuild.Faction == SquadFaction.Void);
                foreach (var bid in SquadCatalog.BuildMenuOf(Human))
                {
                    var d = SquadCatalog.Building(bid);
                    bool req = d.RequiresBuilding == null || Sim.HasCompleted(Human, d.RequiresBuilding);
                    bool canAfford = pBuild.Minerals >= d.CostMinerals && pBuild.Metals >= d.CostMetals;
                    string reqName = d.RequiresBuilding != null ? (SquadCatalog.Building(d.RequiresBuilding)?.NamePt ?? d.RequiresBuilding) : "";
                    string errLine = !req
                        ? "\n<color=#ff8080>" + ConquestLocalization.Format("ctrl.requires_fmt", "Requer: {0}", "Requires: {0}", reqName) + "</color>"
                        : (!canAfford ? "\n<color=#ff8080>" + ConquestLocalization.T("err.insufficient_resources", "Recursos insuficientes.", "Insufficient resources.") + "</color>" : "");
                    string tip = d.NamePt + "\n" + d.DescriptionPt + $"\nArea: {d.FootprintTiles}x{d.FootprintTiles} tiles" + errLine;
                    string captured = bid;
                    var b = Btn(
                        d.NamePt,
                        d.Hotkey,
                        SquadBuildPaletteRules.ResolveBuildingIconPath(bid, d.IconKey, d.ThumbnailPath),
                        tip,
                        req && canAfford,
                        () => BeginPlace(captured),
                        Cost(d.CostMinerals, d.CostMetals));
                    b.IsBuildItem = true;
                    b.BuildingId = bid;
                    b.CostMinerals = d.CostMinerals;
                    b.CostMetals = d.CostMetals;
                    b.SupplyProvided = d.SupplyProvided;
                    b.FootprintTiles = d.FootprintTiles;
                    b.MissingReqLabel = !req ? reqName : null;
                    b.CanAffordMinerals = pBuild.Minerals >= d.CostMinerals;
                    b.CanAffordMetals = pBuild.Metals >= d.CostMetals;
                    cmds.Add(b);
                }
                while (cmds.Count < 11) cmds.Add(null);
                cmds.Add(Btn(
                    ConquestLocalization.T("cmd.back", "Voltar", "Back"),
                    "V",
                    PcIconPrefix + "icon_pc_close",
                    ConquestLocalization.T("ctrl.back_commands_tip", "Voltar aos comandos.", "Back to commands."),
                    true,
                    () => { _audio?.PlayUiClick(); _buildMenu = false; _panelTimer = 0f; }));
                return cmds;
            }

            var units = OwnedSelection(true);
            string stopHk = StopHotkey;
            string atkHk = AttackMoveHotkey;
            cmds.Add(Btn(ConquestLocalization.T("cmd.move", "Mover", "Move"), "M", PcIconPrefix + "icon_pc_move",
                ConquestLocalization.T("ctrl.cmd_move_tip", "Mover\nAnda até o ponto ignorando inimigos.", "Move\nMoves to target point ignoring enemies."),
                true, () => BeginTarget(TargetKind.Move, ConquestLocalization.T("ctrl.move_hint", "Mover: clique no destino.", "Move: click destination."))));
            cmds.Add(Btn(ConquestLocalization.T("cmd.stop", "Parar", "Stop"), stopHk, PcIconPrefix + "icon_pc_stop",
                ConquestLocalization.T("ctrl.cmd_stop_tip", "Parar\nCancela as ordens atuais.", "Stop\nCancels current orders."),
                true, () => { _audio?.PlayOrderAck(SquadOrderSfxKind.Stop); Sim.IssueGroupOrder(units, SquadOrder.Stop(), false); _panelTimer = 0f; }));
            cmds.Add(Btn(ConquestLocalization.T("cmd.hold", "Segurar", "Hold"), "H", PcIconPrefix + "icon_pc_hold",
                ConquestLocalization.T("ctrl.cmd_hold_tip", "Segurar posição\nNão persegue inimigos.", "Hold Position\nDoes not chase enemies."),
                true, () => { _audio?.PlayOrderAck(SquadOrderSfxKind.Hold); Sim.IssueGroupOrder(units, SquadOrder.Hold(), Shift); _panelTimer = 0f; }));
            cmds.Add(Btn(ConquestLocalization.T("cmd.attack", "Atacar", "Attack"), atkHk, PcIconPrefix + "icon_pc_attack_move",
                ConquestLocalization.T("ctrl.cmd_attack_tip", "Atacar-mover\nAvança atacando tudo no caminho.", "Attack-Move\nAdvances attacking enemies along the way."),
                true, () => BeginTarget(TargetKind.AttackMove, ConquestLocalization.T("ctrl.attack_hint", "Atacar: clique no alvo ou no terreno.", "Attack: click target or ground."))));
            cmds.Add(Btn(ConquestLocalization.T("cmd.patrol", "Patrulhar", "Patrol"), "P", PcIconPrefix + "icon_pc_patrol",
                ConquestLocalization.T("ctrl.cmd_patrol_tip", "Patrulhar\nVai e volta atacando inimigos.", "Patrol\nMoves back and forth engaging enemies."),
                true, () => BeginTarget(TargetKind.Patrol, ConquestLocalization.T("ctrl.patrol_hint", "Patrulhar: clique no ponto.", "Patrol: click destination."))));

            if (prim.IsWorker)
            {
                cmds.Add(Btn(ConquestLocalization.T("cmd.gather", "Coletar", "Gather"), "E", PcIconPrefix + "icon_pc_worker",
                    ConquestLocalization.T("ctrl.cmd_gather_tip", "Coletar\nExtrai minerais, metal ou orgânica e leva ao Bastião.", "Gather\nHarvests minerals, metal or organic matter to the Base."),
                    true, () => BeginTarget(TargetKind.Gather, ConquestLocalization.T("ctrl.gather_hint", "Coletar: clique num recurso.", "Gather: click a resource node."))));
                cmds.Add(Btn(ConquestLocalization.T("ctrl.cmd_return", "Devolver", "Return"), "C", PcIconPrefix + "icon_pc_crystal",
                    ConquestLocalization.T("ctrl.cmd_return_tip", "Devolver carga ao depósito mais próximo.", "Return carried cargo to nearest drop-off."),
                    true, () =>
                    {
                        var ws = new List<int>();
                        foreach (var id in units)
                        {
                            var u = Sim.GetAlive(id);
                            if (u != null && u.IsWorker) ws.Add(id);
                        }
                        if (ws.Count == 0)
                        {
                            _audio?.PlayError();
                            _hud?.SetCenterHint(ConquestLocalization.T("ctrl.select_worker_gather",
                                "Selecione ao menos um coletor para coletar.",
                                "Select at least one worker to gather."));
                            return;
                        }
                        _audio?.PlayOrderAck(SquadOrderSfxKind.Gather);
                        Sim.IssueGroupOrder(ws, SquadOrder.Return(), Shift); _panelTimer = 0f;
                    }));
                cmds.Add(Btn(ConquestLocalization.T("cmd.repair", "Reparar", "Repair"), "R", PcIconPrefix + "icon_pc_repair",
                    ConquestLocalization.T("ctrl.cmd_repair_tip", "Reparar Estrutura [R]\nConserta prédios aliados danificados ou acelera obras em andamento.", "Repair Structure [R]\nRepairs damaged allied buildings or speeds construction."),
                    true, () => BeginTarget(TargetKind.Repair, ConquestLocalization.T("ctrl.repair_hint", "REPARAR [R]: clique numa estrutura aliada.", "REPAIR [R]: click an allied structure."))));
                cmds.Add(Btn(ConquestLocalization.T("cmd.build", "Construir", "Build"), "B", PcIconPrefix + "icon_pc_build",
                    ConquestLocalization.T("ctrl.cmd_build_tip", "Construir [B]\nAbre o menu de estruturas com Ghost Placement 3D.", "Build [B]\nOpens the structure menu with 3D Ghost Placement."),
                    true, () => { _audio?.PlayUiClick(); _buildMenu = true; _panelTimer = 0f; }));
            }
            else if (prim.IsHero && prim.Hero != null)
            {
                while (cmds.Count < 8) cmds.Add(null);
                string[] keys = _heroFreeMoveEnabled ? new[] { "Q", "E", "R", "F" } : new[] { "Q", "W", "E", "R" };
                for (int s = 0; s < prim.Hero.Abilities.Count && s < 4; s++)
                {
                    var a = prim.Hero.Abilities[s];
                    var r = Sim.CanCast(prim, s);
                    bool locked = prim.Level < a.RequiredHeroLevel;
                    float cdRem = prim.AbilityCooldowns != null && s < prim.AbilityCooldowns.Length ? Mathf.Max(0f, prim.AbilityCooldowns[s]) : 0f;
                    float cdDur = Mathf.Max(0f, a.Cooldown);
                    float cd = cdDur > 0f ? Mathf.Clamp01(cdRem / cdDur) : 0f;
                    ResolveAbilityIcon(a, out string iconKey, out Texture2D iconTex);
                    string ultTag = a.IsUltimate ? " (" + ConquestLocalization.T("ctrl.ultimate", "Suprema", "Ultimate") + ")" : "";
                    string statLine = ConquestLocalization.Format("ctrl.ability_stats",
                        "Mana {0}   Recarga {1} s",
                        "Mana {0}   CD {1} s",
                        a.ManaCost, a.Cooldown.ToString("0"))
                        + (a.Range > 0 ? "   " + ConquestLocalization.T("hud.range", "Alcance", "Range") + " " + a.Range.ToString("0.#") : "")
                        + (a.Radius > 0 ? "   " + ConquestLocalization.T("ctrl.radius", "Raio", "Radius") + " " + a.Radius.ToString("0.#") : "");
                    string lockedLine = locked ? "\n<color=#ff8080>" + ConquestLocalization.Format("ctrl.requires_hero_lv", "Requer campeão nível {0}", "Requires hero level {0}", a.RequiredHeroLevel) + "</color>" : "";
                    string tip = a.NamePt + ultTag + "\n" + statLine + "\n" + AbilityText(a) + lockedLine;
                    int slot = s; int heroId = prim.Id;
                    var btn = Btn(a.NamePt, keys[s], iconKey, tip, !locked, () => CastAbility(heroId, slot), null, cd, r == SquadCommandResult.Ok);
                    btn.Icon = iconTex;
                    btn.CooldownRemaining = cdRem;
                    btn.CooldownDuration = cdDur;
                    btn.CooldownRemainingGetter = () =>
                    {
                        if (Sim == null) return 0f;
                        var h = Sim.GetAlive(heroId);
                        return h != null && h.AbilityCooldowns != null && slot < h.AbilityCooldowns.Length ? Mathf.Max(0f, h.AbilityCooldowns[slot]) : 0f;
                    };
                    cmds.Add(btn);
                }
            }
            else if (prim.Unit != null && prim.Unit.UnitAbilities != null && prim.Unit.UnitAbilities.Length > 0)
            {
                while (cmds.Count < 8) cmds.Add(null);
                string[] keys = _heroFreeMoveEnabled ? new[] { "Q", "E", "R", "F" } : new[] { "Q", "W", "E", "R" };
                for (int s = 0; s < prim.Unit.UnitAbilities.Length && s < 4; s++)
                {
                    var a = prim.Unit.UnitAbilities[s];
                    if (a == null) continue;
                    bool isSiege = a.Kind == SquadAbilityKind.SiegeToggle;
                    var r = isSiege ? SquadCommandResult.Ok : Sim.CanUnitCast(prim, s);
                    float cdRem = prim.AbilityCooldowns != null && s < prim.AbilityCooldowns.Length ? Mathf.Max(0f, prim.AbilityCooldowns[s]) : 0f;
                    float cdDur = isSiege ? Mathf.Max(1f, a.Cooldown) : Mathf.Max(0f, a.Cooldown);
                    float cd = cdDur > 0f ? Mathf.Clamp01(cdRem / cdDur) : 0f;
                    bool supportsAuto = !isSiege;
                    bool autoOn = supportsAuto && prim.AbilityAutocast != null && s < prim.AbilityAutocast.Length && prim.AbilityAutocast[s];
                    string stateStr = isSiege
                        ? (prim.SiegeModeActive
                            ? "\n<color=#ffd670>" + ConquestLocalization.T("ctrl.siege_active_tip", "MODO CERCO ATIVO (clique para recolher)", "SIEGE MODE ON (click to undeploy)") + "</color>"
                            : "\n" + ConquestLocalization.T("ctrl.siege_inactive_tip", "Clique para ativar Modo de Cerco.", "Click to deploy Siege Mode."))
                        : ("\n" + (autoOn
                            ? "<color=#6effa8>" + ConquestLocalization.T("cmd.autocast_on", "Auto-Conjurar: ON", "Autocast: ON") + "</color>"
                            : "<color=#ffb070>" + ConquestLocalization.T("cmd.autocast_off", "Auto-Conjurar: OFF", "Autocast: OFF") + "</color>")
                            + " (" + ConquestLocalization.T("ctrl.right_click_toggle", "clique direito alterna", "right-click toggles") + ")");
                    string statLine = ConquestLocalization.Format("ctrl.ability_stats",
                        "Mana {0}   Recarga {1} s",
                        "Mana {0}   CD {1} s",
                        a.ManaCost, a.Cooldown.ToString("0"))
                        + (a.Range > 0 ? "   " + ConquestLocalization.T("hud.range", "Alcance", "Range") + " " + a.Range.ToString("0.#") : "")
                        + (a.Radius > 0 ? "   " + ConquestLocalization.T("ctrl.radius", "Raio", "Radius") + " " + a.Radius.ToString("0.#") : "");
                    string tip = a.NamePt + "\n" + statLine + "\n" + AbilityText(a) + stateStr;
                    int slot = s; int unitId = prim.Id;
                    string capturedName = a.NamePt;
                    ResolveAbilityIcon(a, out string unitIconKey, out Texture2D unitIconTex);
                    var btn = Btn(
                        isSiege
                            ? (prim.SiegeModeActive ? ConquestLocalization.T("ctrl.undeploy", "Recolher", "Undeploy") : ConquestLocalization.T("cmd.siege", "Cerco", "Siege"))
                            : a.NamePt,
                        keys[s],
                        unitIconKey,
                        tip,
                        true,
                        () => CastUnitAbility(unitId, slot),
                        null,
                        cd,
                        isSiege ? prim.SiegeModeActive : r == SquadCommandResult.Ok);
                    btn.Icon = unitIconTex;
                    btn.CooldownRemaining = cdRem;
                    btn.CooldownDuration = cdDur;
                    btn.CooldownRemainingGetter = () =>
                    {
                        if (Sim == null) return 0f;
                        var u = Sim.GetAlive(unitId);
                        return u != null && u.AbilityCooldowns != null && slot < u.AbilityCooldowns.Length ? Mathf.Max(0f, u.AbilityCooldowns[slot]) : 0f;
                    };
                    btn.SupportsAutocast = supportsAuto;
                    btn.AutocastEnabled = autoOn;
                    if (supportsAuto)
                    {
                        btn.OnRightClick = () =>
                        {
                            var u = Sim.GetAlive(unitId);
                            if (u == null || u.AbilityAutocast == null || slot >= u.AbilityAutocast.Length) return;
                            bool next = !u.AbilityAutocast[slot];
                            Sim.SetUnitAutocast(unitId, slot, next);
                            _audio?.PlayUiClick();
                            _hud.SetCenterHint(capturedName + ": " + (next
                                ? ConquestLocalization.T("cmd.autocast_on", "Auto-Conjurar: ON", "Autocast: ON")
                                : ConquestLocalization.T("cmd.autocast_off", "Auto-Conjurar: OFF", "Autocast: OFF")));
                            _panelTimer = 0f;
                        };
                    }
                    cmds.Add(btn);
                }
            }
            return cmds;
        }

        private const string PcUnitsPrefix = "Textures/UI/PlanetaryConquest/Units/";
        private const string PcModulesPrefix = "Textures/UI/PlanetaryConquest/Modules/";
        private const string BasicStrikeFallbackPath = "Textures/UI/Skills/skill_basic_strike";

        private static readonly Dictionary<string, Texture2D> AbilityIconTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, (string path, Texture2D tex)> AbilityKeyResolveCache =
            new Dictionary<string, (string path, Texture2D tex)>(StringComparer.OrdinalIgnoreCase);

        private static Texture2D LoadCachedResourceTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (AbilityIconTexCache.TryGetValue(resourcePath, out var cached) && (ReferenceEquals(cached, null) || cached != null))
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            AbilityIconTexCache[resourcePath] = tex;
            return tex;
        }

        private static bool IsGenericFallbackSkillPath(string path, string rawKey)
        {
            if (string.IsNullOrEmpty(path)) return true;
            if (string.Equals(path, SkillTreeSystem.DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase)) return true;
            bool explicitBasicStrike = string.Equals(rawKey, "skill_basic_strike", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rawKey, BasicStrikeFallbackPath, StringComparison.OrdinalIgnoreCase);
            return !explicitBasicStrike && string.Equals(path, BasicStrikeFallbackPath, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryResolveRealAbilityKeyAndTexture(string rawKey, out string resolvedPath, out Texture2D tex)
        {
            resolvedPath = null;
            tex = null;
            if (string.IsNullOrEmpty(rawKey)) return false;

            if (AbilityKeyResolveCache.TryGetValue(rawKey, out var cached))
            {
                if (ReferenceEquals(cached.tex, null)) return false;
                if (cached.tex != null)
                {
                    resolvedPath = cached.path;
                    tex = cached.tex;
                    return true;
                }
            }

            bool TryCandidate(string candidatePath, out string hitPath, out Texture2D hitTex)
            {
                hitPath = null;
                hitTex = null;
                if (IsGenericFallbackSkillPath(candidatePath, rawKey)) return false;
                var loaded = LoadCachedResourceTexture(candidatePath);
                if (loaded == null) return false;
                hitPath = candidatePath;
                hitTex = loaded;
                return true;
            }

            bool found = false;
            if (rawKey.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase) || rawKey.StartsWith("UI/", StringComparison.OrdinalIgnoreCase))
            {
                found = TryCandidate(rawKey, out resolvedPath, out tex);
            }
            else if (rawKey.StartsWith("icon_pc_", StringComparison.OrdinalIgnoreCase))
            {
                found = TryCandidate(PcIconPrefix + rawKey, out resolvedPath, out tex);
            }
            else if (rawKey.StartsWith("icon_mod_", StringComparison.OrdinalIgnoreCase))
            {
                found = TryCandidate(PcModulesPrefix + rawKey, out resolvedPath, out tex);
            }
            else if (rawKey.StartsWith("arc_", StringComparison.OrdinalIgnoreCase)
                || rawKey.StartsWith("anu_", StringComparison.OrdinalIgnoreCase)
                || rawKey.StartsWith("archon_", StringComparison.OrdinalIgnoreCase)
                || rawKey.StartsWith("sum_", StringComparison.OrdinalIgnoreCase)
                || rawKey.StartsWith("creep_", StringComparison.OrdinalIgnoreCase))
            {
                found = TryCandidate(PcUnitsPrefix + rawKey, out resolvedPath, out tex)
                    || TryCandidate(PcIconPrefix + rawKey, out resolvedPath, out tex)
                    || TryCandidate(PcModulesPrefix + rawKey, out resolvedPath, out tex);
            }

            if (!found)
            {
                string resolvedKey = ClassSkillBarAndCooldownSystem.ResolveIconKey(rawKey);
                string uniquePath = SkillTreeSystem.ResolveUniqueSkillThumbnailPath(resolvedKey, null, null);
                found = TryCandidate(uniquePath, out resolvedPath, out tex);
                if (!found)
                {
                    var node = SkillTreeSystem.GetNode(rawKey) ?? SkillTreeSystem.GetNode(resolvedKey);
                    if (node != null)
                        found = TryCandidate(node.ThumbnailResourcePath, out resolvedPath, out tex);
                }
                if (!found)
                    found = TryCandidate("Textures/UI/Skills/" + resolvedKey, out resolvedPath, out tex)
                        || (!string.Equals(resolvedKey, rawKey, StringComparison.OrdinalIgnoreCase)
                            && TryCandidate("Textures/UI/Skills/" + rawKey, out resolvedPath, out tex));
            }

            AbilityKeyResolveCache[rawKey] = found ? (resolvedPath, tex) : (null, null);
            return found;
        }

        private static string AbilityKindIconPath(SquadAbilityKind kind)
        {
            switch (kind)
            {
                case SquadAbilityKind.Slow: return PcIconPrefix + "icon_pc_cmd_slow";
                case SquadAbilityKind.ArmorShred: return PcIconPrefix + "icon_pc_cmd_armor_shred";
                case SquadAbilityKind.Silence: return PcIconPrefix + "icon_pc_cmd_silence";
                case SquadAbilityKind.Shield: return PcIconPrefix + "icon_pc_cmd_shield";
                case SquadAbilityKind.Taunt: return PcIconPrefix + "icon_pc_cmd_taunt";
                case SquadAbilityKind.Ensnare: return PcIconPrefix + "icon_pc_cmd_ensnare";
                case SquadAbilityKind.Reveal: return PcIconPrefix + "icon_pc_cmd_reveal";
                case SquadAbilityKind.Dispel: return PcIconPrefix + "icon_pc_cmd_dispel";
                case SquadAbilityKind.ManaBurn: return PcIconPrefix + "icon_pc_cmd_mana_burn";
                case SquadAbilityKind.Summon: return PcIconPrefix + "icon_pc_cmd_summon";
                case SquadAbilityKind.BlinkStrike: return PcIconPrefix + "icon_pc_cmd_blink_strike";
                case SquadAbilityKind.SuicideDetonate: return PcIconPrefix + "icon_pc_cmd_suicide_detonate";
                case SquadAbilityKind.SiegeToggle: return PcIconPrefix + "icon_pc_cmd_siege_toggle";
                case SquadAbilityKind.PoisonDoT: return PcIconPrefix + "icon_pc_cmd_poison_dot";
                case SquadAbilityKind.Stimpack: return PcIconPrefix + "icon_pc_cmd_stimpack";
                case SquadAbilityKind.GravityPull: return PcIconPrefix + "icon_pc_cmd_gravity_pull";
                case SquadAbilityKind.AreaDamage: return PcIconPrefix + "icon_pc_orbital";
                case SquadAbilityKind.Damage: return PcIconPrefix + "icon_pc_attack_move";
                case SquadAbilityKind.Heal: return "Textures/UI/Skills/alq_panacea_nova";
                case SquadAbilityKind.Rally: return PcIconPrefix + "icon_pc_army";
                case SquadAbilityKind.Stun: return "Textures/UI/Skills/mon_shock";
                default: return PcIconPrefix + "icon_pc_star";
            }
        }

        private static void ResolveAbilityIcon(SquadAbilityDef a, out string iconKey, out Texture2D iconTex)
        {
            if (a == null)
            {
                iconKey = PcIconPrefix + "icon_pc_attack_move";
                iconTex = LoadCachedResourceTexture(iconKey);
                return;
            }
            if (TryResolveRealAbilityKeyAndTexture(a.IconKey, out iconKey, out iconTex))
                return;
            if (!string.IsNullOrEmpty(a.SkillId)
                && !string.Equals(a.SkillId, a.IconKey, StringComparison.OrdinalIgnoreCase)
                && TryResolveRealAbilityKeyAndTexture(a.SkillId, out iconKey, out iconTex))
                return;

            iconKey = AbilityKindIconPath(a.Kind);
            iconTex = LoadCachedResourceTexture(iconKey);
            if (iconTex == null)
            {
                iconKey = PcIconPrefix + "icon_pc_star";
                iconTex = LoadCachedResourceTexture(iconKey);
            }
        }

        private static string ResolveAbilityIconKey(SquadAbilityDef a)
        {
            ResolveAbilityIcon(a, out string iconKey, out _);
            return iconKey;
        }

        private static string AbilityText(SquadAbilityDef a)
        {
            if (a == null) return "";
            switch (a.Kind)
            {
                case SquadAbilityKind.AreaDamage:
                    return ConquestLocalization.Format("ab.area_dmg", "Causa {0} de dano em área.", "Deals {0} area damage.", a.Power);
                case SquadAbilityKind.Heal:
                    return ConquestLocalization.Format("ab.heal", "Cura aliados próximos em {0}.", "Heals nearby allies for {0}.", a.Power);
                case SquadAbilityKind.Rally:
                    return ConquestLocalization.Format("ab.rally", "Grito de guerra: aliados próximos causam mais dano por {0} s.", "War cry: nearby allies deal bonus damage for {0} s.", SquadBattleSim.GetAbilityDuration(a, 8f).ToString("0.#"));
                case SquadAbilityKind.Stun:
                    return ConquestLocalization.Format("ab.stun", "Atordoa o alvo por {0} s e causa {1} de dano.", "Stuns target for {0} s and deals {1} damage.", SquadBattleSim.GetAbilityDuration(a, 1.5f).ToString("0.#"), a.Power);
                case SquadAbilityKind.Slow:
                    return a.Power > 0
                        ? ConquestLocalization.Format("ab.slow_dmg", "Reduz velocidade de movimento/ataque por {0} s e causa {1} de dano.", "Slows move/attack speed for {0} s and deals {1} damage.", SquadBattleSim.GetAbilityDuration(a, 4f).ToString("0.#"), a.Power)
                        : ConquestLocalization.Format("ab.slow", "Reduz velocidade de movimento/ataque por {0} s.", "Slows move/attack speed for {0} s.", SquadBattleSim.GetAbilityDuration(a, 4f).ToString("0.#"));
                case SquadAbilityKind.ArmorShred:
                {
                    float dur = SquadBattleSim.GetAbilityDuration(a, 6f);
                    float shred = a.EffectValue > 0f ? Mathf.Abs(a.EffectValue) : (a.Power > 0 ? Mathf.Min(12f, Mathf.Max(2f, a.Power * 0.1f)) : 4f);
                    return (a.Power > 0 && a.EffectValue > 0f)
                        ? ConquestLocalization.Format("ab.armor_shred_dmg", "Quebra a armadura inimiga por {0} s (-{1} de proteção) e causa {2} de dano.", "Shreds enemy armor for {0} s (-{1} armor) and deals {2} damage.", dur.ToString("0.#"), shred.ToString("0.#"), a.Power)
                        : ConquestLocalization.Format("ab.armor_shred", "Quebra a armadura inimiga por {0} s (-{1} de proteção).", "Shreds enemy armor for {0} s (-{1} armor).", dur.ToString("0.#"), shred.ToString("0.#"));
                }
                case SquadAbilityKind.Silence:
                    return ConquestLocalization.Format("ab.silence", "Silencia inimigos em área por {0} s, bloqueando conjurações.", "Silences enemies in area for {0} s, blocking casts.", SquadBattleSim.GetAbilityDuration(a, 3.5f).ToString("0.#"));
                case SquadAbilityKind.Shield:
                {
                    float dur = SquadBattleSim.GetAbilityDuration(a, 8f);
                    float shieldAmt = a.EffectValue > 0f ? a.EffectValue : Mathf.Max(40f, a.Power);
                    return ConquestLocalization.Format("ab.shield", "Concede escudo protetor absorvendo até {0} de dano por {1} s.", "Grants a shield absorbing up to {0} damage for {1} s.", shieldAmt.ToString("0"), dur.ToString("0.#"));
                }
                case SquadAbilityKind.Taunt:
                    return ConquestLocalization.Format("ab.taunt", "Provoca inimigos próximos por {0} s para focarem esta unidade.", "Taunts nearby enemies for {0} s to focus this unit.", SquadBattleSim.GetAbilityDuration(a, 3.0f).ToString("0.#"));
                case SquadAbilityKind.Ensnare:
                    return ConquestLocalization.Format("ab.ensnare", "Prende o alvo (traz voadores ao solo) por {0} s.", "Ensnares target (grounds flyers) for {0} s.", SquadBattleSim.GetAbilityDuration(a, 4.5f).ToString("0.#"));
                case SquadAbilityKind.Reveal:
                    return ConquestLocalization.Format("ab.reveal", "Pulso detector: revela unidades furtivas na área por {0} s.", "Detector pulse: reveals cloaked units in area for {0} s.", SquadBattleSim.GetAbilityDuration(a, 8f).ToString("0.#"));
                case SquadAbilityKind.Dispel:
                    return ConquestLocalization.T("ab.dispel", "Purifica efeitos negativos em aliados e remove escudos/buffs inimigos.", "Cleanses debuffs on allies and removes enemy shields/buffs.");
                case SquadAbilityKind.ManaBurn:
                {
                    float burnAmt = a.EffectValue > 0f ? a.EffectValue : Mathf.Max(20f, a.Power);
                    return ConquestLocalization.Format("ab.mana_burn", "Queima até {0} de mana do alvo e converte em dano.", "Burns up to {0} target mana and converts it into damage.", burnAmt.ToString("0"));
                }
                case SquadAbilityKind.Summon:
                    return ConquestLocalization.Format("ab.summon", "Invoca reforço aliado por {0} s.", "Summons an allied reinforcement for {0} s.", SquadBattleSim.GetAbilityDuration(a, 25f).ToString("0.#"));
                case SquadAbilityKind.BlinkStrike:
                    return ConquestLocalization.Format("ab.blink_strike", "Salta até o alvo e desfere golpe surpresa de {0} de dano.", "Blinks to target and strikes for {0} damage.", a.Power);
                case SquadAbilityKind.SuicideDetonate:
                {
                    int blastDmg = a.Power > 0 ? a.Power : Mathf.RoundToInt(a.EffectValue);
                    return ConquestLocalization.Format("ab.detonate", "Detona em sacrifício causando {0} de dano explosivo em área.", "Detonates dealing {0} explosive area damage.", blastDmg);
                }
                case SquadAbilityKind.SiegeToggle:
                    return ConquestLocalization.T("ab.siege_toggle", "Alterna Modo de Cerco: imobiliza para ganhar longo alcance e dano em área.", "Toggles Siege Mode: immobilizes for long range and splash damage.");
                case SquadAbilityKind.PoisonDoT:
                {
                    float dur = SquadBattleSim.GetAbilityDuration(a, 6f);
                    float dps = a.EffectValue > 0f ? a.EffectValue : Mathf.Max(4f, a.Power / Mathf.Max(1f, dur));
                    return (a.Power > 0 && a.EffectValue > 0f)
                        ? ConquestLocalization.Format("ab.poison_dmg", "Aplica veneno causando {0} de dano/s por {1} s e causa {2} de dano inicial.", "Applies poison for {0} dmg/s over {1} s plus {2} initial damage.", dps.ToString("0.#"), dur.ToString("0.#"), a.Power)
                        : ConquestLocalization.Format("ab.poison", "Aplica veneno causando {0} de dano/s por {1} s.", "Applies poison for {0} dmg/s over {1} s.", dps.ToString("0.#"), dur.ToString("0.#"));
                }
                case SquadAbilityKind.Stimpack:
                    return ConquestLocalization.Format("ab.stimpack", "Sobrecarga: aumenta velocidade de ataque e movimento por {0} s.", "Overdrive: boosts attack and move speed for {0} s.", SquadBattleSim.GetAbilityDuration(a, 8f).ToString("0.#"));
                case SquadAbilityKind.GravityPull:
                    return ConquestLocalization.Format("ab.gravity_pull", "Feixe gravitacional: puxa naves Cósmicas para camada Aérea por {0} s.", "Gravity beam: pulls Cosmic ships down to Air layer for {0} s.", SquadBattleSim.GetAbilityDuration(a, 5.5f).ToString("0.#"));
                case SquadAbilityKind.Damage:
                default:
                    return ConquestLocalization.Format("ab.damage", "Causa {0} de dano ao alvo.", "Deals {0} damage to target.", a.Power);
            }
        }

        private void CastAbility(int heroId, int slot)
        {
            var hero = Sim.GetAlive(heroId);
            if (hero == null) return;
            var r = Sim.CanCast(hero, slot);
            if (r != SquadCommandResult.Ok)
            {
                _audio?.PlayError();
                _hud.SetCenterHint(r == SquadCommandResult.NotReady
                    ? ConquestLocalization.T("err.cooldown_active", "Habilidade em recarga.", "Ability on cooldown.")
                    : LocalizedCommandResult(r));
                return;
            }
            var a = hero.Hero.Abilities[slot];
            if (a.NeedsTarget || a.NeedsPoint)
            {
                _audio?.PlayUiClick();
                BeginTarget(TargetKind.Cast,
                    a.NamePt + ": " + (a.NeedsTarget
                        ? ConquestLocalization.T("ctrl.choose_target", "escolha o alvo.", "select target.")
                        : ConquestLocalization.T("ctrl.choose_point", "escolha o ponto.", "select point.")),
                    heroId, slot);
            }
            else
            {
                _audio?.PlayOrderAck(SquadOrderSfxKind.Ability);
                Sim.OrderCast(hero, slot, 0, hero.Pos, Shift);
                _panelTimer = 0f;
            }
        }

        private void CastUnitAbility(int unitId, int slot)
        {
            var unit = Sim.GetAlive(unitId);
            if (unit == null || unit.Unit == null || unit.Unit.UnitAbilities == null || slot < 0 || slot >= unit.Unit.UnitAbilities.Length) return;
            var a = unit.Unit.UnitAbilities[slot];
            if (a == null) return;
            if (a.Kind == SquadAbilityKind.SiegeToggle)
            {
                var sr = Sim.ToggleSiege(unitId);
                if (sr == SquadCommandResult.Ok) _audio?.PlayOrderAck(SquadOrderSfxKind.Ability);
                else _audio?.PlayError();
                _hud.SetCenterHint(sr == SquadCommandResult.Ok
                    ? (unit.SiegeModeActive
                        ? ConquestLocalization.T("ctrl.siege_on", "Modo de Cerco ATIVADO.", "Siege Mode ON.")
                        : ConquestLocalization.T("ctrl.siege_off", "Modo de Cerco DESATIVADO (móvel).", "Siege Mode OFF (mobile)."))
                    : LocalizedCommandResult(sr));
                _panelTimer = 0f;
                return;
            }
            var r = Sim.CanUnitCast(unit, slot);
            if (r != SquadCommandResult.Ok)
            {
                _audio?.PlayError();
                _hud.SetCenterHint(r == SquadCommandResult.NotReady
                    ? ConquestLocalization.T("err.cooldown_active", "Habilidade em recarga.", "Ability on cooldown.")
                    : LocalizedCommandResult(r));
                return;
            }
            if (a.NeedsTarget || a.NeedsPoint)
            {
                _audio?.PlayUiClick();
                BeginTarget(TargetKind.Cast,
                    a.NamePt + ": " + (a.NeedsTarget
                        ? ConquestLocalization.T("ctrl.choose_target", "escolha o alvo.", "select target.")
                        : ConquestLocalization.T("ctrl.choose_point", "escolha o ponto.", "select point.")),
                    unitId, slot);
            }
            else
            {
                var or = Sim.OrderUnitCast(unitId, slot, 0, unit.Pos, Shift);
                if (or != SquadCommandResult.Ok) { _audio?.PlayError(); _hud.SetCenterHint(LocalizedCommandResult(or)); }
                else _audio?.PlayOrderAck(SquadOrderSfxKind.Ability);
                _panelTimer = 0f;
            }
        }

        private void TrainFrom(List<SquadEntity> buildings, string unitId)
        {
            SquadEntity best = null;
            foreach (var b in buildings) if (b.Alive && (best == null || b.Production.Count < best.Production.Count)) best = b;
            if (best == null) return;
            var r = Sim.TryTrain(best, unitId);
            if (r != SquadCommandResult.Ok) { _audio?.PlayError(); _hud.SetCenterHint(LocalizedCommandResult(r)); }
            else _audio?.PlayOrderAck(SquadOrderSfxKind.Build);
            _panelTimer = 0f;
        }
    }
}
