using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.InputSystem;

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

        public bool IsAttackMoveModeActive => _mode == Mode.Target && _targetKind == TargetKind.AttackMove;
        public bool IsOrbitalStrikeModeActive => _mode == Mode.Target && _targetKind == TargetKind.OrbitalStrike;

        public void BeginAttackMoveMode()
        {
            if (_ended) return;
            var units = OwnedSelection(true);
            if (units.Count == 0)
            {
                _hud.SetCenterHint("Selecione unidades próprias para Atacar-Mover [A].");
                return;
            }
            BeginTarget(TargetKind.AttackMove, "ATACAR-MOVER [A]: clique esquerdo no chão ou minimapa (botão direito cancela).");
        }

        public void BeginOrbitalStrikeMode()
        {
            if (_ended) return;
            if (!Sim.CanCallOrbitalStrike(Human))
            {
                float rem = Sim.GetOrbitalStrikeCooldownRemaining(Human);
                _hud.SetCenterHint($"Ataque Orbital recarregando ({Mathf.CeilToInt(rem)}s).");
                return;
            }
            BeginTarget(TargetKind.OrbitalStrike, "ATAQUE ORBITAL [O]: clique esquerdo no alvo (chão ou minimapa) para disparar!");
        }

        private void RecallControlGroup(int g)
        {
            if (ActiveSelection.RecallGroup(Sim, g))
            {
                if (Time.unscaledTime - _groupTapTime[g] < 0.35f) CenterOnSelection();
                _groupTapTime[g] = Time.unscaledTime;
                _subgroup = 0;
                _panelTimer = 0f;
            }
            else if (g >= 1 && g <= 9)
            {
                _hud.SetCenterHint($"Grupo [{g}] vazio - selecione unidades e pressione Ctrl+{g}.");
            }
        }

        private void SelectAllCombatArmy()
        {
            if (_ended || Sim == null) return;
            var army = SquadTechTreeAndCounterRules.GetAllCombatUnitIds(Sim, Human);
            if (army == null || army.Count == 0)
            {
                _hud.SetCenterHint("Nenhuma unidade de combate disponível.");
                return;
            }
            ActiveSelection.ApplyBox(Sim, army, additive: false);
            _subgroup = 0;
            _buildMenu = false;
            _panelTimer = 0f;
            if (ActiveSelection.Selected.Count > 0)
            {
                if (Time.unscaledTime - _lastClickTime < 0.35f && _lastClickId == -999)
                    CenterOnSelection();
                _lastClickId = -999;
                _lastClickTime = Time.unscaledTime;
                _hud.SetCenterHint($"Todo Exército selecionado ({ActiveSelection.Selected.Count}/{army.Count} un.).");
            }
        }

        public void OpenQuickBuildMenu()
        {
            if (_ended || Sim == null) return;
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            if (prim == null || !prim.IsWorker || prim.Faction != Human || !prim.Alive)
            {
                Vector3 focus = _cam != null ? _cam.transform.position : Vector3.zero;
                var worker = BestBuilder(new Vec2(focus.x, focus.z));
                if (worker == null)
                {
                    _hud.SetCenterHint("Nenhum coletor disponível para construir.");
                    return;
                }
                ActiveSelection.SetSingle(worker.Id);
            }
            _buildMenu = true;
            _subgroup = 0;
            _panelTimer = 0f;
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
                    _hud.SetCenterHint($"Alerta ({_underAttackCycleOffset + 1}/{alerts.Count}): {entry.Text}");
                return;
            }
            if (_lastAlertPos.HasValue)
                _cam.FlyTo(_lastAlertPos.Value);
        }

        private static Vector2 MousePos() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        private static bool Shift => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
        private static bool Ctrl => Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;
        private static bool KeyDown(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;

        private void TickInput(float dt)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            ActiveSelection.Prune(Sim);
            Vector2 mp = MousePos();
            bool overHud = _hud.IsPointerOverHud(mp);
            bool overMini = MinimapPoint(mp, out Vector3 miniWorld);

            if (KeyDown(Key.Escape) || KeyDown(Key.F10))
            {
                if (_conquestModal != null && (_conquestModal.IsOpen || _conquestModalWasOpen))
                {
                    if (_conquestModal.IsOpen) _conquestModal.Close();
                    _conquestModalWasOpen = false;
                    return;
                }
                if (_hud.ModalOpen) { _hud.HideModal(); return; }
                if (_mode != Mode.None) { CancelMode(); return; }
                if (_buildMenu) { _buildMenu = false; _panelTimer = 0f; return; }
                OpenPauseMenu();
                return;
            }
            if (AnyModalOpen) { _dragging = false; _hud.SetSelectionBox(false, Vector2.zero, Vector2.zero); return; }
            if (KeyDown(Key.F11)) { ShowHelp(); return; }

            bool groundOk = _cam.ScreenToGround(mp, out Vector3 ground);
            if (overMini) { ground = miniWorld; groundOk = true; }
            UpdateGhost(groundOk && !overHud ? ground : (Vector3?)null);

            // ── Clique esquerdo ──
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (_mode != Mode.None && (!overHud || overMini))
                {
                    if (groundOk) ConfirmMode(ground, overMini ? 0 : PickEntity(mp));
                }
                else if (overMini) _cam.JumpTo(miniWorld);
                else if (!overHud) { _dragging = true; _dragStart = mp; }
            }
            if (mouse.leftButton.isPressed && overMini && _mode == Mode.None && !_dragging) _cam.JumpTo(miniWorld);
            if (_dragging)
            {
                bool big = (mp - _dragStart).sqrMagnitude > 64f;
                _hud.SetSelectionBox(big, _dragStart, mp);
                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    _dragging = false;
                    _hud.SetSelectionBox(false, Vector2.zero, Vector2.zero);
                    if (big) BoxSelect(_dragStart, mp);
                    else ClickSelect(mp);
                }
            }

            // ── Clique direito ──
            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (_mode != Mode.None) CancelMode();
                else if (_buildMenu && !overHud && !overMini) { _buildMenu = false; _panelTimer = 0f; }
                else if (groundOk && (!overHud || overMini)) SmartCommand(ground, overMini ? 0 : PickEntity(mp));
            }

            // ── Teclado (New Input System) ──
            if (Keyboard.current == null) return;
            bool altHeld = Keyboard.current.altKey.isPressed;
            // SquadBattleLauncher mantém UIInputBlocker.OpenModal("squad-battle") durante toda a partida RTS;
            // por isso, só aplicamos AreGameplayKeysBlocked puro quando fora desse dono e checamos modais externos acima do RTS.
            if (AnyModalOpen || IsExternalModalOpen()) return;
            if (altHeld && !Ctrl)
            {
                // Alt+1..4 conjura slots de habilidade do herói/unidade selecionada em qualquer modo.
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
            for (int g = 1; g <= 9; g++)
            {
                if (altHeld && g <= 4) continue;
                if (!KeyDown(Key.Digit1 + (g - 1))) continue;
                if (Ctrl)
                {
                    ActiveSelection.AssignGroup(g, Sim);
                    int cnt = ActiveSelection.Group(g).Count;
                    _hud.PushAlert(cnt > 0 ? $"Grupo [{g}] salvo ({cnt} un.)." : $"Grupo [{g}] limpo.", new Color(0.8f, 0.9f, 1f));
                }
                else if (Shift)
                {
                    ActiveSelection.AddToGroup(g, Sim);
                }
                else
                {
                    RecallControlGroup(g);
                }
            }
            for (int h = 0; h < 3; h++)
            {
                if (!KeyDown(Key.F1 + h) || h >= ActiveHeroIds.Count) continue;
                bool dbl = _lastHeroKey == h && Time.unscaledTime - _lastHeroKeyTime < 0.35f;
                OnHeroCard(ActiveHeroIds[h], dbl);
                _lastHeroKey = h; _lastHeroKeyTime = Time.unscaledTime;
            }
            if (KeyDown(Key.Tab))
            {
                int n = ActiveSelection.SubgroupKeys(Sim).Count;
                _subgroup = n > 0 ? (_subgroup + 1) % n : 0;
                _panelTimer = 0f;
            }
            if (_heroFreeMoveEnabled && !Ctrl && _mode == Mode.None && ActiveHeroIds.Count > 0)
            {
                var kb = Keyboard.current;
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
            if (KeyDown(Key.F4)) SelectAllCombatArmy();
            if (Ctrl) return; // Ctrl+letra fica livre para o SO/editor
            bool handledCommand = false;
            if (!altHeld)
            {
                foreach (var c in _currentCommands)
                {
                    if (c == null || string.IsNullOrEmpty(c.Hotkey) || c.Hotkey.Length != 1) continue;
                    if (!TryLetterKey(c.Hotkey[0], out Key k) || !KeyDown(k)) continue;
                    bool isMoveKey = k == Key.W || k == Key.A || k == Key.S || k == Key.D;
                    if (_heroFreeMoveEnabled && isMoveKey) continue;
                    if (c.Enabled) c.OnClick?.Invoke();
                    else if (!string.IsNullOrEmpty(c.Tooltip)) _hud.SetCenterHint(FirstLine(c.Tooltip));
                    handledCommand = true;
                    break;
                }
            }
            if (!handledCommand && !altHeld && !_buildMenu)
            {
                if (KeyDown(Key.V)) { ToggleHeroFreeMove(); handledCommand = true; }
                else if (KeyDown(Key.Y)) { ToggleCameraFollow(); handledCommand = true; }
                else if (KeyDown(Key.G)) { ToggleHeroGuardStance(); handledCommand = true; }
            }
            if (!handledCommand && KeyDown(Key.O))
            {
                BeginOrbitalStrikeMode();
                handledCommand = true;
            }
            if (!handledCommand && !altHeld)
            {
                if (KeyDown(Key.Z)) SelectAllCombatArmy();
                else if (KeyDown(Key.B)) OpenQuickBuildMenu();
                else if (KeyDown(Key.A) && !_heroFreeMoveEnabled) BeginAttackMoveMode();
                else if (KeyDown(Key.U)) OpenConquestCommandModal(0);
                else if (KeyDown(Key.T)) OpenConquestCommandModal(1);
                else if (KeyDown(Key.N)) OpenConquestCommandModal(2);
                else if (KeyDown(Key.I)) OpenConquestCommandModal(3);
                else if (KeyDown(Key.K)) OpenConquestCommandModal(4);
                else if (KeyDown(Key.L)) OpenConquestCommandModal(5);
            }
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
            var rt = _hud.MinimapRect;
            if (rt == null || !RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null)) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, null, out Vector2 local);
            var r = rt.rect;
            float u = Mathf.Clamp01((local.x - r.xMin) / r.width), v = Mathf.Clamp01((local.y - r.yMin) / r.height);
            float size = ActiveMap.WorldSize;
            world = new Vector3(u * size, 0f, v * size);
            return true;
        }

        // ── Seleção ──

        private int PickEntity(Vector2 screen)
        {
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
            var min = Vector2.Min(a, b); var max = Vector2.Max(a, b);
            var cands = new List<int>();
            foreach (var kv in _views)
            {
                var v = kv.Value;
                if (v == null || v.IsDying) continue;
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
            if (h.HeroDead) { _hud.SetCenterHint(h.NamePt + " renasce em " + Mathf.CeilToInt(h.ReviveTimer) + " s."); return; }
            if (Shift) ActiveSelection.Toggle(Sim, id); else ActiveSelection.SetSingle(id);
            if (dbl) _cam.FlyTo(ToWorld(h.Pos));
            _subgroup = 0; _buildMenu = false; _panelTimer = 0f;
        }

        private void OnQueueSlot(int index)
        {
            var b = ActiveSelection.Primary(Sim, _subgroup);
            if (b != null && b.IsBuilding && b.Faction == Human) { Sim.CancelProduction(b, index); _panelTimer = 0f; }
        }

        private int _idleCursor;
        private void SelectIdleWorker()
        {
            var idle = new List<SquadEntity>();
            foreach (var e in Sim.Entities) if (e.Faction == Human && e.IsWorker && e.Alive && e.Order.Type == SquadOrderType.None) idle.Add(e);
            if (idle.Count == 0) { _hud.SetCenterHint("Nenhum coletor ocioso."); return; }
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

        private void SmartCommand(Vector3 ground, int clickedId)
        {
            var owned = OwnedSelection(false);
            if (owned.Count == 0) return;
            var point = new Vec2(ground.x, ground.z);
            var type = SquadSmartCommand.Issue(Sim, owned, Human, point, clickedId, Shift);
            if (type == SquadOrderType.Attack || type == SquadOrderType.AttackMove)
            {
                if (Sim.TerraNovaTutorial?.Step == TerraNovaTutorialStep.Step4_CommandAttack)
                    Sim.TerraNovaTutorial.NotifyAttackCommandIssued();
            }
            var clicked = clickedId != 0 ? Sim.GetAlive(clickedId) : null;
            Color c = type == SquadOrderType.Attack ? new Color(1f, 0.3f, 0.3f) : type == SquadOrderType.Gather ? SquadVisualKit.CrystalColor : new Color(0.4f, 1f, 0.5f);
            SpawnOrderMarker(clicked != null ? ToWorld(clicked.Pos) : ground, c);
            if (clicked != null && _views.TryGetValue(clicked.Id, out var cv) && type == SquadOrderType.Attack)
            {
                SpawnRing(cv.transform.position, c, cv.PickRadius * 2.4f, 0.35f);
                if (cv.FlightAltitude > 1.5f) SpawnBurst(cv.CenterPosition, c, cv.PickRadius * 1.6f, 0.28f);
            }
            _panelTimer = 0f;
        }

        private void BeginTarget(TargetKind kind, string hint, int castHero = 0, int slot = 0)
        {
            _mode = Mode.Target; _targetKind = kind; _castHeroId = castHero; _castSlot = slot;
            _hud.SetCenterHint(hint);
        }

        private void BeginPlace(string buildingId)
        {
            var d = SquadCatalog.Building(buildingId);
            if (d == null) return;
            var p = Sim.Player(Human);
            if (p.Minerals < d.CostMinerals) { _hud.SetCenterHint(SquadCommandResultText.Pt(SquadCommandResult.NotEnoughMinerals)); return; }
            if (p.Metals < d.CostMetals) { _hud.SetCenterHint(SquadCommandResultText.Pt(SquadCommandResult.NotEnoughMetals)); return; }
            _mode = Mode.Place; _placeId = buildingId;
            _hud.SetCenterHint("Posicione: " + d.NamePt + "  (clique esquerdo confirma, Shift mantém, botão direito cancela)");
        }

        private void CancelMode()
        {
            _mode = Mode.None; _placeId = null;
            DestroyGhost();
            _hud.SetCenterHint("");
        }

        private void ConfirmMode(Vector3 ground, int clickedId)
        {
            var point = new Vec2(ground.x, ground.z);
            var units = OwnedSelection(true);
            bool keep = Shift;
            if (_mode == Mode.Place)
            {
                var worker = BestBuilder(point);
                if (worker == null) { _hud.SetCenterHint("Selecione um coletor para construir."); CancelMode(); return; }
                var eval = SquadPlacementRules.Evaluate(Sim, Human, _placeId, point);
                if (!eval.CanPlace)
                {
                    _hud.SetCenterHint(SquadPlacementRules.FailReasonTextPt(eval.OverallReason));
                    return;
                }
                var r = Sim.OrderBuild(worker, _placeId, eval.SnappedCenter, Shift);
                if (r != SquadCommandResult.Ok) { _hud.SetCenterHint(SquadCommandResultText.Pt(r)); return; }
                SpawnOrderMarker(ToWorld(eval.SnappedCenter), new Color(0.28f, 0.96f, 0.62f));
                RefreshQueuedBuildMarkers();
                if (!keep) CancelMode();
                return;
            }
            switch (_targetKind)
            {
                case TargetKind.OrbitalStrike:
                {
                    if (Sim.TryCallOrbitalStrike(Human, point, out string orbitalReason))
                    {
                        SpawnRing(ground, new Color(0.35f, 0.96f, 1f), SquadBattleSim.OrbitalStrikeRadius * 2f, SquadBattleSim.OrbitalStrikeTelegraphSeconds);
                        SpawnOrderMarker(ground, new Color(1f, 0.92f, 0.45f));
                        keep = false;
                    }
                    else
                    {
                        _hud.SetCenterHint(string.IsNullOrEmpty(orbitalReason) ? "Ataque Orbital indisponível." : orbitalReason);
                    }
                    break;
                }
                case TargetKind.Move: Sim.IssueGroupOrder(units, SquadOrder.Move(point), Shift); SpawnOrderMarker(ground, new Color(0.4f, 1f, 0.5f)); break;
                case TargetKind.Patrol: Sim.IssueGroupOrder(units, SquadOrder.Patrol(point), Shift); SpawnOrderMarker(ground, new Color(0.5f, 0.8f, 1f)); break;
                case TargetKind.AttackMove:
                    if (clickedId != 0 && Sim.GetAlive(clickedId) != null && SquadBattleSim.AreEnemies(Human, Sim.Get(clickedId).Faction)) Sim.IssueGroupOrder(units, SquadOrder.Attack(clickedId), Shift);
                    else Sim.IssueGroupOrder(units, SquadOrder.AttackMove(point), Shift);
                    if (Sim.TerraNovaTutorial?.Step == TerraNovaTutorialStep.Step4_CommandAttack)
                        Sim.TerraNovaTutorial.NotifyAttackCommandIssued();
                    SpawnOrderMarker(ground, new Color(1f, 0.3f, 0.3f));
                    break;
                case TargetKind.Gather:
                {
                    var node = clickedId != 0 ? Sim.GetAlive(clickedId) : null;
                    if (node == null || !node.IsResource) { _hud.SetCenterHint("Escolha um campo de cristal ou veio de metal."); return; }
                    var ws = new List<int>();
                    foreach (var id in units) if (Sim.Get(id).IsWorker) ws.Add(id);
                    Sim.IssueGroupOrder(ws, SquadOrder.Gather(node.Id), Shift);
                    SpawnOrderMarker(ToWorld(node.Pos), SquadVisualKit.CrystalColor);
                    break;
                }
                case TargetKind.Repair:
                {
                    var bldg = clickedId != 0 ? Sim.GetAlive(clickedId) : null;
                    if (bldg == null || !bldg.IsBuilding || bldg.Faction != Human)
                    {
                        _hud.SetCenterHint("Escolha uma estrutura aliada danificada ou em construção para reparar.");
                        return;
                    }
                    var ws = new List<int>();
                    foreach (var id in units) if (Sim.Get(id).IsWorker) ws.Add(id);
                    if (ws.Count == 0) { _hud.SetCenterHint("Selecione ao menos um coletor para reparar."); return; }
                    var rr = Sim.OrderRepair(ws, bldg.Id, Shift);
                    if (rr != SquadCommandResult.Ok) { _hud.SetCenterHint(SquadCommandResultText.Pt(rr)); return; }
                    SpawnOrderMarker(ToWorld(bldg.Pos), new Color(0.28f, 0.96f, 0.72f));
                    break;
                }
                case TargetKind.Rally:
                    foreach (var id in OwnedSelection(false)) { var b = Sim.Get(id); if (b.IsBuilding) Sim.SetRally(b, point, clickedId); }
                    SpawnOrderMarker(ground, SquadVisualKit.ExpeditionAccent);
                    UpdateRallyBeam();
                    break;
                case TargetKind.Cast:
                {
                    var caster = Sim.GetAlive(_castHeroId);
                    if (caster == null) break;
                    var r = caster.IsHero
                        ? Sim.OrderCast(caster, _castSlot, clickedId, point, Shift)
                        : Sim.OrderUnitCast(caster.Id, _castSlot, clickedId, point, Shift);
                    if (r != SquadCommandResult.Ok) { _hud.SetCenterHint(SquadCommandResultText.Pt(r)); if (r == SquadCommandResult.Invalid) return; }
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
            string s = minerals + " Cristais";
            if (metals > 0) s += "  |  " + metals + " Metal";
            if (supply > 0) s += "  |  " + supply + " Supr.";
            return s;
        }

        private List<SquadCommandButton> BuildCommands()
        {
            var cmds = new List<SquadCommandButton>();
            _currentCommands = cmds;
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            if (prim == null || prim.Faction != Human || !prim.Alive) { _buildMenu = false; return cmds; }

            if (prim.IsBuilding)
            {
                _buildMenu = false;
                if (prim.UnderConstruction)
                {
                    cmds.Add(Btn(
                        "Cancelar Obra",
                        "X",
                        PcIconPrefix + "icon_pc_cancel",
                        "Cancelar Obra (75%)\nInterrompe a construção atual e reembolsa 75% dos Cristais e Metal gastos.",
                        true,
                        () =>
                        {
                            var cr = Sim.CancelConstruction(prim, 0.75f);
                            _hud.SetCenterHint(cr == SquadCommandResult.Ok
                                ? "Obra cancelada (75% reembolsado)."
                                : SquadCommandResultText.Pt(cr));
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
                        ? "\n<color=#ff8080>Requer: " + (SquadCatalog.Building(u.RequiresBuilding)?.NamePt ?? u.RequiresBuilding) + "</color>"
                        : (r != SquadCommandResult.Ok && r != SquadCommandResult.QueueFull ? "\n<color=#ff8080>" + SquadCommandResultText.Pt(r) + "</color>" : "");
                    string counters = $"\n<color=#b8e8ff>{SquadTechTreeAndCounterRules.AttackCounterSummaryPt(u.AttackType)}</color>\n<color=#cde8b8>{SquadTechTreeAndCounterRules.ArmorStrengthSummaryPt(u.ArmorType)}</color>";
                    string tip = u.NamePt + "\n" + u.DescriptionPt + counters + reqStr;
                    string captured = uid;
                    cmds.Add(Btn(u.NamePt, u.Hotkey, u.IconKey, tip, r == SquadCommandResult.Ok || r == SquadCommandResult.NotEnoughMinerals || r == SquadCommandResult.NotEnoughMetals || r == SquadCommandResult.SupplyBlocked, () => TrainFrom(sameType, captured), Cost(u.CostMinerals, u.CostMetals, u.Supply)));
                }
                foreach (var upId in prim.Building.Researches)
                {
                    var up = SquadCatalog.Upgrade(upId);
                    int next = p.UpgradeLevel(upId) + 1;
                    bool maxed = next > up.MaxLevel;
                    var r = maxed ? SquadCommandResult.Invalid : Sim.CanResearch(prim, upId);
                    string tip = up.NamePt + (maxed ? " (máximo)" : " - nível " + next) + "\n" + up.DescriptionPt + (!maxed && r == SquadCommandResult.MissingRequirement ? "\n<color=#ff8080>" + SquadCommandResultText.Pt(r) + "</color>" : "");
                    string captured = upId;
                    cmds.Add(Btn(up.NamePt, up.Hotkey, up.IconKey, tip, !maxed && r != SquadCommandResult.MissingRequirement && r != SquadCommandResult.Invalid && !p.ResearchInProgress.Contains(upId),
                        () => { var rr = Sim.TryResearch(prim, captured); if (rr != SquadCommandResult.Ok) _hud.SetCenterHint(SquadCommandResultText.Pt(rr)); _panelTimer = 0f; },
                        maxed ? null : Cost(up.CostMineralsAt(next), up.CostMetalsAt(next))));
                }
                if (prim.Building.IsMain)
                {
                    int curLv = p.GetStructureLevel(SquadStructureBranch.Citadel);
                    if (curLv < prim.Building.MaxUpgradeLevel)
                    {
                        int nextLv = curLv + 1;
                        var upgSpec = SquadStructureUpgradeRules.GetUpgradeSpec(p, SquadStructureBranch.Citadel);
                        int costMin = upgSpec != null ? upgSpec.CostMinerals : 0;
                        int costMet = upgSpec != null ? upgSpec.CostMetals : 0;
                        var ur = Sim.CanUpgradeStructure(Human, SquadStructureBranch.Citadel);
                        string tierTip = $"Evoluir Centro de Comando (Tier {curLv} -> {nextLv})\nAumenta HP, blindagem, suprimento (+10) e desbloqueia tecnologia avançada.";
                        cmds.Add(Btn($"Tier {nextLv}", "U", PcIconPrefix + "icon_pc_upgrade", tierTip, ur == SquadCommandResult.Ok || ur == SquadCommandResult.NotEnoughMinerals || ur == SquadCommandResult.NotEnoughMetals,
                            () =>
                            {
                                var res = Sim.TryUpgradeStructure(Human, SquadStructureBranch.Citadel);
                                if (res == SquadCommandResult.Ok)
                                {
                                    Sim.TerraNovaTutorial?.NotifyBaseEstablished();
                                    SpawnPillar(ToWorld(prim.Pos), new Color(1f, 0.86f, 0.35f));
                                }
                                else _hud.SetCenterHint(SquadCommandResultText.Pt(res));
                                _panelTimer = 0f;
                            }, Cost(costMin, costMet)));
                    }
                }
                if (prim.Building.Trains.Length > 0)
                    cmds.Add(Btn("Encontro", "J", PcIconPrefix + "icon_pc_rally", "Ponto de encontro\nDefine para onde as unidades treinadas vão (botão direito também define).", true, () => BeginTarget(TargetKind.Rally, "Escolha o ponto de encontro.")));
                if (prim.Production.Count > 0)
                    cmds.Add(Btn("Cancelar", "X", PcIconPrefix + "icon_pc_cancel", "Cancelar último item da fila (reembolso 100%).", true, () => { Sim.CancelProduction(prim, prim.Production.Count - 1); _panelTimer = 0f; }));
                return cmds;
            }

            if (!prim.IsUnitLike) return cmds;

            if (_buildMenu && prim.IsWorker)
            {
                foreach (var bid in SquadCatalog.BuildMenuOf(Human))
                {
                    var d = SquadCatalog.Building(bid);
                    bool req = d.RequiresBuilding == null || Sim.HasCompleted(Human, d.RequiresBuilding);
                    string reqName = d.RequiresBuilding != null ? (SquadCatalog.Building(d.RequiresBuilding)?.NamePt ?? d.RequiresBuilding) : "";
                    string tip = d.NamePt + "\n" + d.DescriptionPt + $"\nArea: {d.FootprintTiles}x{d.FootprintTiles} tiles" + (!req ? $"\n<color=#ff8080>Requer: {reqName}</color>" : "");
                    string captured = bid;
                    cmds.Add(Btn(d.NamePt, d.Hotkey, PcIconPrefix + "icon_pc_build", tip, req, () => BeginPlace(captured), Cost(d.CostMinerals, d.CostMetals)));
                }
                while (cmds.Count < 11) cmds.Add(null);
                cmds.Add(Btn("Voltar", "V", PcIconPrefix + "icon_pc_close", "Voltar aos comandos.", true, () => { _buildMenu = false; _panelTimer = 0f; }));
                return cmds;
            }

            var units = OwnedSelection(true);
            cmds.Add(Btn("Mover", "M", PcIconPrefix + "icon_pc_move", "Mover\nAnda até o ponto ignorando inimigos.", true, () => BeginTarget(TargetKind.Move, "Mover: clique no destino.")));
            cmds.Add(Btn("Parar", "S", PcIconPrefix + "icon_pc_stop", "Parar\nCancela as ordens atuais.", true, () => { Sim.IssueGroupOrder(units, SquadOrder.Stop(), false); _panelTimer = 0f; }));
            cmds.Add(Btn("Segurar", "H", PcIconPrefix + "icon_pc_hold", "Segurar posição\nNão persegue inimigos.", true, () => { Sim.IssueGroupOrder(units, SquadOrder.Hold(), Shift); _panelTimer = 0f; }));
            cmds.Add(Btn("Atacar", "A", PcIconPrefix + "icon_pc_attack_move", "Atacar-mover\nAvança atacando tudo no caminho.", true, () => BeginTarget(TargetKind.AttackMove, "Atacar: clique no alvo ou no terreno.")));
            cmds.Add(Btn("Patrulhar", "P", PcIconPrefix + "icon_pc_patrol", "Patrulhar\nVai e volta atacando inimigos.", true, () => BeginTarget(TargetKind.Patrol, "Patrulhar: clique no ponto.")));

            if (prim.IsWorker)
            {
                cmds.Add(Btn("Coletar", "E", PcIconPrefix + "icon_pc_worker", "Coletar\nExtrai cristais, metal ou orgânica e leva ao Bastião.", true, () => BeginTarget(TargetKind.Gather, "Coletar: clique num recurso.")));
                cmds.Add(Btn("Devolver", "C", PcIconPrefix + "icon_pc_crystal", "Devolver carga ao depósito mais próximo.", true, () =>
                {
                    var ws = new List<int>(); foreach (var id in units) if (Sim.Get(id).IsWorker) ws.Add(id);
                    Sim.IssueGroupOrder(ws, SquadOrder.Return(), Shift); _panelTimer = 0f;
                }));
                cmds.Add(Btn("Reparar", "R", PcIconPrefix + "icon_pc_repair", "Reparar Estrutura [R]\nConserta prédios aliados danificados ou acelera obras em andamento.", true, () => BeginTarget(TargetKind.Repair, "REPARAR [R]: clique numa estrutura aliada.")));
                cmds.Add(Btn("Construir", "B", PcIconPrefix + "icon_pc_build", "Construir [B]\nAbre o menu de estruturas com Ghost Placement 3D.", true, () => { _buildMenu = true; _panelTimer = 0f; }));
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
                    string tip = a.NamePt + (a.IsUltimate ? " (Suprema)" : "") + "\nMana " + a.ManaCost + "   Recarga " + a.Cooldown.ToString("0") + " s" + (a.Range > 0 ? "   Alcance " + a.Range.ToString("0.#") : "") + (a.Radius > 0 ? "   Raio " + a.Radius.ToString("0.#") : "") +
                        "\n" + AbilityText(a) + (locked ? "\n<color=#ff8080>Requer campeão nível " + a.RequiredHeroLevel + "</color>" : "");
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
                        ? (prim.SiegeModeActive ? "\n<color=#ffd670>MODO CERCO ATIVO (clique para recolher)</color>" : "\nClique para ativar Modo de Cerco.")
                        : ("\nAutocast: " + (autoOn ? "<color=#6effa8>ATIVO</color>" : "<color=#ffb070>DESATIVADO</color>") + " (clique direito alterna)");
                    string tip = a.NamePt + "\nMana " + a.ManaCost + "   Recarga " + a.Cooldown.ToString("0") + " s" + (a.Range > 0 ? "   Alcance " + a.Range.ToString("0.#") : "") + (a.Radius > 0 ? "   Raio " + a.Radius.ToString("0.#") : "") +
                        "\n" + AbilityText(a) + stateStr;
                    int slot = s; int unitId = prim.Id;
                    string capturedName = a.NamePt;
                    ResolveAbilityIcon(a, out string unitIconKey, out Texture2D unitIconTex);
                    var btn = Btn(
                        isSiege ? (prim.SiegeModeActive ? "Recolher" : "Cerco") : a.NamePt,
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
                            _hud.SetCenterHint(capturedName + (next ? ": Autocast ATIVADO." : ": Autocast DESATIVADO."));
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
                case SquadAbilityKind.AreaDamage: return "Causa " + a.Power + " de dano em área.";
                case SquadAbilityKind.Heal: return "Cura aliados próximos em " + a.Power + ".";
                case SquadAbilityKind.Rally:
                    return "Grito de guerra: aliados próximos causam mais dano por " + SquadBattleSim.GetAbilityDuration(a, 8f).ToString("0.#") + " s.";
                case SquadAbilityKind.Stun:
                    return "Atordoa o alvo por " + SquadBattleSim.GetAbilityDuration(a, 1.5f).ToString("0.#") + " s e causa " + a.Power + " de dano.";
                case SquadAbilityKind.Slow:
                    return "Reduz velocidade de movimento/ataque por " + SquadBattleSim.GetAbilityDuration(a, 4f).ToString("0.#") + " s" + (a.Power > 0 ? " e causa " + a.Power + " de dano." : ".");
                case SquadAbilityKind.ArmorShred:
                {
                    float dur = SquadBattleSim.GetAbilityDuration(a, 6f);
                    float shred = a.EffectValue > 0f ? Mathf.Abs(a.EffectValue) : (a.Power > 0 ? Mathf.Min(12f, Mathf.Max(2f, a.Power * 0.1f)) : 4f);
                    string bonusDmg = a.Power > 0 && a.EffectValue > 0f ? " e causa " + a.Power + " de dano" : "";
                    return "Quebra a armadura inimiga por " + dur.ToString("0.#") + " s (-" + shred.ToString("0.#") + " de proteção)" + bonusDmg + ".";
                }
                case SquadAbilityKind.Silence:
                    return "Silencia inimigos em área por " + SquadBattleSim.GetAbilityDuration(a, 3.5f).ToString("0.#") + " s, bloqueando conjurações.";
                case SquadAbilityKind.Shield:
                {
                    float dur = SquadBattleSim.GetAbilityDuration(a, 8f);
                    float shieldAmt = a.EffectValue > 0f ? a.EffectValue : Mathf.Max(40f, a.Power);
                    return "Concede escudo protetor absorvendo até " + shieldAmt.ToString("0") + " de dano por " + dur.ToString("0.#") + " s.";
                }
                case SquadAbilityKind.Taunt:
                    return "Provoca inimigos próximos por " + SquadBattleSim.GetAbilityDuration(a, 3.0f).ToString("0.#") + " s para focarem esta unidade.";
                case SquadAbilityKind.Ensnare:
                    return "Prende o alvo (traz voadores ao solo) por " + SquadBattleSim.GetAbilityDuration(a, 4.5f).ToString("0.#") + " s.";
                case SquadAbilityKind.Reveal:
                    return "Pulso detector: revela unidades furtivas na área por " + SquadBattleSim.GetAbilityDuration(a, 8f).ToString("0.#") + " s.";
                case SquadAbilityKind.Dispel: return "Purifica efeitos negativos em aliados e remove escudos/buffs inimigos.";
                case SquadAbilityKind.ManaBurn:
                {
                    float burnAmt = a.EffectValue > 0f ? a.EffectValue : Mathf.Max(20f, a.Power);
                    return "Queima até " + burnAmt.ToString("0") + " de mana do alvo e converte em dano.";
                }
                case SquadAbilityKind.Summon:
                    return "Invoca reforço aliado por " + SquadBattleSim.GetAbilityDuration(a, 25f).ToString("0.#") + " s.";
                case SquadAbilityKind.BlinkStrike: return "Salta até o alvo e desfere golpe surpresa de " + a.Power + " de dano.";
                case SquadAbilityKind.SuicideDetonate:
                {
                    int blastDmg = a.Power > 0 ? a.Power : Mathf.RoundToInt(a.EffectValue);
                    return "Detona em sacrifício causando " + blastDmg + " de dano explosivo em área.";
                }
                case SquadAbilityKind.SiegeToggle: return "Alterna Modo de Cerco: imobiliza para ganhar longo alcance e dano em área.";
                case SquadAbilityKind.PoisonDoT:
                {
                    float dur = SquadBattleSim.GetAbilityDuration(a, 6f);
                    float dps = a.EffectValue > 0f ? a.EffectValue : Mathf.Max(4f, a.Power / Mathf.Max(1f, dur));
                    string bonusDmg = a.Power > 0 && a.EffectValue > 0f ? " e causa " + a.Power + " de dano inicial" : "";
                    return "Aplica veneno causando " + dps.ToString("0.#") + " de dano/s por " + dur.ToString("0.#") + " s" + bonusDmg + ".";
                }
                case SquadAbilityKind.Stimpack:
                    return "Sobrecarga: aumenta velocidade de ataque e movimento por " + SquadBattleSim.GetAbilityDuration(a, 8f).ToString("0.#") + " s.";
                case SquadAbilityKind.GravityPull:
                    return "Feixe gravitacional: puxa naves Cósmicas para camada Aérea por " + SquadBattleSim.GetAbilityDuration(a, 5.5f).ToString("0.#") + " s.";
                case SquadAbilityKind.Damage:
                default: return "Causa " + a.Power + " de dano ao alvo.";
            }
        }

        private void CastAbility(int heroId, int slot)
        {
            var hero = Sim.GetAlive(heroId);
            if (hero == null) return;
            var r = Sim.CanCast(hero, slot);
            if (r != SquadCommandResult.Ok) { _hud.SetCenterHint(r == SquadCommandResult.NotReady ? "Habilidade recarregando ou sem mana." : SquadCommandResultText.Pt(r)); return; }
            var a = hero.Hero.Abilities[slot];
            if (a.NeedsTarget || a.NeedsPoint) BeginTarget(TargetKind.Cast, a.NamePt + ": escolha o " + (a.NeedsTarget ? "alvo." : "ponto."), heroId, slot);
            else { Sim.OrderCast(hero, slot, 0, hero.Pos, Shift); _panelTimer = 0f; }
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
                _hud.SetCenterHint(sr == SquadCommandResult.Ok
                    ? (unit.SiegeModeActive ? "Modo de Cerco ATIVADO." : "Modo de Cerco DESATIVADO (móvel).")
                    : SquadCommandResultText.Pt(sr));
                _panelTimer = 0f;
                return;
            }
            var r = Sim.CanUnitCast(unit, slot);
            if (r != SquadCommandResult.Ok) { _hud.SetCenterHint(r == SquadCommandResult.NotReady ? "Habilidade recarregando ou sem mana." : SquadCommandResultText.Pt(r)); return; }
            if (a.NeedsTarget || a.NeedsPoint) BeginTarget(TargetKind.Cast, a.NamePt + ": escolha o " + (a.NeedsTarget ? "alvo." : "ponto."), unitId, slot);
            else
            {
                var or = Sim.OrderUnitCast(unitId, slot, 0, unit.Pos, Shift);
                if (or != SquadCommandResult.Ok) _hud.SetCenterHint(SquadCommandResultText.Pt(or));
                _panelTimer = 0f;
            }
        }

        private void TrainFrom(List<SquadEntity> buildings, string unitId)
        {
            SquadEntity best = null;
            foreach (var b in buildings) if (b.Alive && (best == null || b.Production.Count < best.Production.Count)) best = b;
            if (best == null) return;
            var r = Sim.TryTrain(best, unitId);
            if (r != SquadCommandResult.Ok) _hud.SetCenterHint(SquadCommandResultText.Pt(r));
            _panelTimer = 0f;
        }
    }
}
