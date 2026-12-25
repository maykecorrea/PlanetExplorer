using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>Input estilo WC3/SC2: seleção, comandos contextuais, card de comandos, posicionamento e alvos.</summary>
    public sealed partial class SquadBattleController
    {
        private enum Mode { None, Target, Place }
        private enum TargetKind { Move, AttackMove, Patrol, Cast, Gather, Rally, OrbitalStrike }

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
        private GameObject _ghost;
        private string _ghostId;
        private readonly List<GameObject> _ghostTiles = new List<GameObject>();
        private Material _tileOk, _tileBad, _ghostOkMat, _ghostBadMat;
        private readonly List<Renderer> _ghostRenderers = new List<Renderer>();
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
            else if (g >= 1 && g <= 4)
            {
                _hud.SetCenterHint($"Grupo [{g}] vazio — selecione unidades e pressione Ctrl+{g}.");
            }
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
            for (int g = 1; g <= 9; g++)
            {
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
            if (KeyDown(Key.V))
            {
                _heroFreeMoveEnabled = !_heroFreeMoveEnabled;
                _hud.PushAlert(_heroFreeMoveEnabled ? "[WASD] Movimento Livre do Esquadrão de Heróis ATIVADO!" : "Modo Clássico RTS para Heróis ativado.", new Color(0.55f, 1f, 0.78f));
            }
            if (_heroFreeMoveEnabled && !Ctrl && ActiveHeroIds.Count > 0)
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
                    Sim.MoveHeroSquadFreely(Human, ActiveHeroIds, new Vec2(worldDir.x, worldDir.z), dt);
                }
            }
            if (KeyDown(Key.Space) && _lastAlertPos.HasValue) _cam.FlyTo(_lastAlertPos.Value);
            if (KeyDown(Key.Period)) SelectIdleWorker();
            if (Ctrl) return; // Ctrl+letra fica livre para o SO/editor
            bool handledCommand = false;
            if (KeyDown(Key.O))
            {
                BeginOrbitalStrikeMode();
                handledCommand = true;
            }
            if (!handledCommand)
            {
                foreach (var c in _currentCommands)
                {
                    if (c == null || string.IsNullOrEmpty(c.Hotkey) || c.Hotkey.Length != 1) continue;
                    if (!TryLetterKey(c.Hotkey[0], out Key k) || !KeyDown(k)) continue;
                    if (_heroFreeMoveEnabled && (k == Key.W || k == Key.A || k == Key.S || k == Key.D)) continue;
                    if (c.Enabled) c.OnClick?.Invoke();
                    else if (!string.IsNullOrEmpty(c.Tooltip)) _hud.SetCenterHint(FirstLine(c.Tooltip));
                    handledCommand = true;
                    break;
                }
            }
            if (!handledCommand)
            {
                if (KeyDown(Key.A) && !_heroFreeMoveEnabled) BeginAttackMoveMode();
                else if (KeyDown(Key.U)) OpenConquestCommandModal(0);
                else if (KeyDown(Key.T)) OpenConquestCommandModal(1);
                else if (KeyDown(Key.Y)) OpenConquestCommandModal(2);
                else if (KeyDown(Key.G)) OpenConquestCommandModal(3);
            }
        }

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
                var center = v.transform.position + Vector3.up * (v.VisualHeight * 0.5f);
                var sp = _cam.Cam.WorldToScreenPoint(center);
                if (sp.z < 0f) continue;
                var edge = _cam.Cam.WorldToScreenPoint(center + _cam.transform.right * v.PickRadius);
                float rad = Mathf.Max(16f, Mathf.Abs(edge.x - sp.x) * 1.1f);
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
                var sp = _cam.Cam.WorldToScreenPoint(ToWorld(e.Pos));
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
                var sp = _cam.Cam.WorldToScreenPoint(v.transform.position + Vector3.up * (v.VisualHeight * 0.4f));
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
                Sim.TerraNovaTutorial?.NotifyAttackCommandIssued();
            var clicked = clickedId != 0 ? Sim.GetAlive(clickedId) : null;
            Color c = type == SquadOrderType.Attack ? new Color(1f, 0.3f, 0.3f) : type == SquadOrderType.Gather ? SquadVisualKit.CrystalColor : new Color(0.4f, 1f, 0.5f);
            SpawnOrderMarker(clicked != null ? ToWorld(clicked.Pos) : ground, c);
            if (clicked != null && _views.TryGetValue(clicked.Id, out var cv) && type == SquadOrderType.Attack) SpawnRing(cv.transform.position, c, cv.PickRadius * 2.4f, 0.35f);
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
                var d = SquadCatalog.Building(_placeId);
                var center = Sim.Grid.SnapBuildingCenter(point, d.FootprintTiles);
                var r = Sim.OrderBuild(worker, _placeId, center, Shift);
                if (r != SquadCommandResult.Ok) { _hud.SetCenterHint(SquadCommandResultText.Pt(r)); return; }
                SpawnOrderMarker(ToWorld(center), new Color(0.4f, 0.8f, 1f));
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
                    Sim.TerraNovaTutorial?.NotifyAttackCommandIssued();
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
                case TargetKind.Rally:
                    foreach (var id in OwnedSelection(false)) { var b = Sim.Get(id); if (b.IsBuilding) Sim.SetRally(b, point, clickedId); }
                    SpawnOrderMarker(ground, SquadVisualKit.ExpeditionAccent);
                    break;
                case TargetKind.Cast:
                {
                    var hero = Sim.GetAlive(_castHeroId);
                    if (hero == null) break;
                    var r = Sim.OrderCast(hero, _castSlot, clickedId, point, Shift);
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
            // Fallback RTS: se nenhum coletor estiver selecionado (ex.: menu Construir no HUD), recruta o robô ocioso/disponível mais próximo!
            foreach (var e in Sim.Entities)
            {
                if (!e.Alive || e.Faction != Human || !e.IsWorker) continue;
                float penalty = e.Order.Type == SquadOrderType.Build ? 25000f : (e.Order.Type == SquadOrderType.None ? 0f : 400f);
                float d = Vec2.SqrDistance(e.Pos, at) + penalty;
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        // ── Fantasma de construção ──

        private void UpdateGhost(Vector3? ground)
        {
            if (_mode != Mode.Place || !ground.HasValue) { if (_mode != Mode.Place) DestroyGhost(); else if (_ghost != null) _ghost.SetActive(false); return; }
            var d = SquadCatalog.Building(_placeId);
            if (_ghost == null || _ghostId != _placeId)
            {
                DestroyGhost();
                _ghostId = _placeId;
                _ghost = new GameObject("PlacementGhost");
                _ghost.transform.SetParent(_world, false);
                var vis = SquadVisualKit.BuildBuildingVisual(d, _ghost.transform);
                _ghostOkMat = SquadVisualKit.Transparent(new Color(0.22f, 0.98f, 0.45f, 0.50f), null, false, 10);
                _ghostBadMat = SquadVisualKit.Transparent(new Color(1f, 0.22f, 0.22f, 0.55f), null, false, 10);
                var holoPrefab = Resources.Load<GameObject>(SquadVisualKit.TnBuildGhostHoloPath);
                if (holoPrefab != null)
                {
                    var holo = Instantiate(holoPrefab, _ghost.transform);
                    holo.name = "GhostHoloBase";
                    foreach (var col in holo.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    float fpSize = d.FootprintTiles * SquadGrid.TileSize;
                    SquadVisualKit.FitToFootprint(holo.transform, fpSize * 1.05f, 0.9f);
                }
                _ghostRenderers.Clear();
                foreach (var r in _ghost.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var mats = new Material[Math.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = _ghostOkMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _ghostRenderers.Add(r);
                }
                _tileOk = SquadVisualKit.Transparent(new Color(0.25f, 1f, 0.45f, 0.45f), null, false, 11);
                _tileBad = SquadVisualKit.Transparent(new Color(1f, 0.25f, 0.25f, 0.52f), null, false, 11);
                int n = d.FootprintTiles * d.FootprintTiles;
                for (int i = 0; i < n; i++)
                    _ghostTiles.Add(SquadVisualKit.GroundQuad("T" + i, _world, SquadGrid.TileSize * 0.92f, _tileOk, 0.08f));
                SetLayerRecursive(_ghost, WorldLayer);
                foreach (var t in _ghostTiles) SetLayerRecursive(t, WorldLayer);
            }
            _ghost.SetActive(true);
            var p = new Vec2(ground.Value.x, ground.Value.z);
            var center = Sim.Grid.SnapBuildingCenter(p, d.FootprintTiles);
            _ghost.transform.position = ToWorld(center);
            Sim.Grid.AnchorFor(center, d.FootprintTiles, out int ax, out int az);
            bool allTilesOk = true;
            int k = 0;
            for (int z = 0; z < d.FootprintTiles; z++)
            for (int x = 0; x < d.FootprintTiles; x++)
            {
                int tx = ax + x, tz = az + z;
                bool ok = Sim.Grid.InBounds(tx, tz) && Sim.Grid.IsWalkable(tx, tz) && (!Sim.FogEnabled || Sim.Fog.IsExplored(Human, tx, tz));
                if (!ok) allTilesOk = false;
                var q = _ghostTiles[k++];
                var c = Sim.Grid.TileCenter(tx, tz);
                q.transform.position = new Vector3(c.X, 0.08f, c.Z);
                q.GetComponent<MeshRenderer>().sharedMaterial = ok ? _tileOk : _tileBad;
            }
            var player = Sim.Player(Human);
            bool canPlace = allTilesOk && player.Minerals >= d.CostMinerals && player.Metals >= d.CostMetals && Sim.CanPlace(Human, _placeId, center) == SquadCommandResult.Ok;
            var activeMat = canPlace ? _ghostOkMat : _ghostBadMat;
            for (int ri = 0; ri < _ghostRenderers.Count; ri++)
            {
                var r = _ghostRenderers[ri];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats.Length > 0 && mats[0] == activeMat) continue;
                for (int mi = 0; mi < mats.Length; mi++) mats[mi] = activeMat;
                r.sharedMaterials = mats;
            }
        }

        private void DestroyGhost()
        {
            if (_ghost != null) SquadVisualKit.SafeDestroy(_ghost);
            _ghost = null; _ghostId = null;
            _ghostRenderers.Clear();
            foreach (var t in _ghostTiles) if (t != null) SquadVisualKit.SafeDestroy(t);
            _ghostTiles.Clear();
        }

        // ── Card de comandos ──

        private SquadCommandButton Btn(string label, string hotkey, string iconKey, string tooltip, bool enabled, Action click, string cost = null, float cd = 0f, bool hl = false)
            => new SquadCommandButton { Label = label, Hotkey = hotkey, IconKey = iconKey, Tooltip = tooltip, Enabled = enabled, OnClick = click, CostText = cost, Cooldown01 = cd, Highlight = hl };

        private static string Cost(int minerals, int metals, int supply = 0)
        {
            string s = minerals + " Cristais";
            if (metals > 0) s += "  " + metals + " Metal";
            if (supply > 0) s += "  " + supply + " Supr.";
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
                if (prim.UnderConstruction) return cmds;
                var p = Sim.Player(Human);
                var sameType = new List<SquadEntity>();
                foreach (var id in ActiveSelection.Selected) { var b = Sim.GetAlive(id); if (b != null && b.Faction == Human && b.DefId == prim.DefId && b.IsCompleteBuilding) sameType.Add(b); }
                foreach (var uid in prim.Building.Trains)
                {
                    var u = SquadCatalog.Unit(uid);
                    var r = Sim.CanTrain(prim, uid);
                    string tip = u.NamePt + "\n" + u.DescriptionPt + (r != SquadCommandResult.Ok && r != SquadCommandResult.QueueFull ? "\n<color=#ff8080>" + SquadCommandResultText.Pt(r) + (r == SquadCommandResult.MissingRequirement && u.RequiresBuilding != null ? ": " + SquadCatalog.Building(u.RequiresBuilding)?.NamePt : "") + "</color>" : "");
                    string captured = uid;
                    cmds.Add(Btn(u.NamePt, u.Hotkey, u.IconKey, tip, r == SquadCommandResult.Ok || r == SquadCommandResult.NotEnoughMinerals || r == SquadCommandResult.NotEnoughMetals || r == SquadCommandResult.SupplyBlocked, () => TrainFrom(sameType, captured), Cost(u.CostMinerals, u.CostMetals, u.Supply)));
                }
                foreach (var upId in prim.Building.Researches)
                {
                    var up = SquadCatalog.Upgrade(upId);
                    int next = p.UpgradeLevel(upId) + 1;
                    bool maxed = next > up.MaxLevel;
                    var r = maxed ? SquadCommandResult.Invalid : Sim.CanResearch(prim, upId);
                    string tip = up.NamePt + (maxed ? " (máximo)" : " — nível " + next) + "\n" + up.DescriptionPt + (!maxed && r == SquadCommandResult.MissingRequirement ? "\n<color=#ff8080>" + SquadCommandResultText.Pt(r) + "</color>" : "");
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
                        string tierTip = $"Evoluir Centro de Comando (Tier {curLv} → {nextLv})\nAumenta HP, blindagem e desbloqueia tecnologia avançada.";
                        cmds.Add(Btn($"Tier {nextLv}", "U", "squad_exp_bastiao", tierTip, ur == SquadCommandResult.Ok || ur == SquadCommandResult.NotEnoughMinerals || ur == SquadCommandResult.NotEnoughMetals,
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
                    cmds.Add(Btn("Ponto de encontro", "Y", "squad_cmd_rally", "Ponto de encontro\nDefine para onde as unidades treinadas vão (botão direito também define).", true, () => BeginTarget(TargetKind.Rally, "Escolha o ponto de encontro.")));
                if (prim.Production.Count > 0)
                    cmds.Add(Btn("Cancelar", "X", "squad_cmd_cancel", "Cancelar último item da fila (reembolso total).", true, () => { Sim.CancelProduction(prim, prim.Production.Count - 1); _panelTimer = 0f; }));
                return cmds;
            }

            if (!prim.IsUnitLike) return cmds;

            if (_buildMenu && prim.IsWorker)
            {
                foreach (var bid in SquadCatalog.BuildMenuOf(Human))
                {
                    var d = SquadCatalog.Building(bid);
                    bool req = d.RequiresBuilding == null || Sim.HasCompleted(Human, d.RequiresBuilding);
                    string tip = d.NamePt + "\n" + d.DescriptionPt + (!req ? "\n<color=#ff8080>Requer: " + SquadCatalog.Building(d.RequiresBuilding)?.NamePt + "</color>" : "");
                    string captured = bid;
                    cmds.Add(Btn(d.NamePt, d.Hotkey, d.IconKey, tip, req, () => BeginPlace(captured), Cost(d.CostMinerals, d.CostMetals)));
                }
                while (cmds.Count < 11) cmds.Add(null);
                cmds.Add(Btn("Voltar", "V", "squad_cmd_back", "Voltar aos comandos.", true, () => { _buildMenu = false; _panelTimer = 0f; }));
                return cmds;
            }

            var units = OwnedSelection(true);
            cmds.Add(Btn("Mover", "M", "squad_cmd_move", "Mover\nAnda até o ponto ignorando inimigos.", true, () => BeginTarget(TargetKind.Move, "Mover: clique no destino.")));
            cmds.Add(Btn("Parar", "S", "squad_cmd_stop", "Parar\nCancela as ordens atuais.", true, () => { Sim.IssueGroupOrder(units, SquadOrder.Stop(), false); _panelTimer = 0f; }));
            cmds.Add(Btn("Segurar", "H", "squad_cmd_hold", "Segurar posição\nNão persegue inimigos.", true, () => { Sim.IssueGroupOrder(units, SquadOrder.Hold(), Shift); _panelTimer = 0f; }));
            cmds.Add(Btn("Atacar", "A", "squad_cmd_attack", "Atacar-mover\nAvança atacando tudo no caminho.", true, () => BeginTarget(TargetKind.AttackMove, "Atacar: clique no alvo ou no terreno.")));
            cmds.Add(Btn("Patrulhar", "P", "squad_cmd_patrol", "Patrulhar\nVai e volta atacando inimigos.", true, () => BeginTarget(TargetKind.Patrol, "Patrulhar: clique no ponto.")));

            if (prim.IsWorker)
            {
                cmds.Add(Btn("Coletar", "G", "squad_cmd_gather", "Coletar\nExtrai cristais ou metal e leva ao Bastião.", true, () => BeginTarget(TargetKind.Gather, "Coletar: clique num recurso.")));
                cmds.Add(Btn("Devolver", "C", "squad_cmd_return", "Devolver carga ao depósito mais próximo.", true, () =>
                {
                    var ws = new List<int>(); foreach (var id in units) if (Sim.Get(id).IsWorker) ws.Add(id);
                    Sim.IssueGroupOrder(ws, SquadOrder.Return(), Shift); _panelTimer = 0f;
                }));
                cmds.Add(Btn("Construir", "B", "squad_cmd_build", "Construir\nAbre o menu de construções.", true, () => { _buildMenu = true; _panelTimer = 0f; }));
            }
            else if (prim.IsHero && prim.Hero != null)
            {
                while (cmds.Count < 8) cmds.Add(null);
                string[] keys = { "Q", "W", "E", "R" };
                for (int s = 0; s < prim.Hero.Abilities.Count && s < 4; s++)
                {
                    var a = prim.Hero.Abilities[s];
                    var r = Sim.CanCast(prim, s);
                    bool locked = prim.Level < a.RequiredHeroLevel;
                    float cd = a.Cooldown > 0f ? Mathf.Clamp01(prim.AbilityCooldowns[s] / a.Cooldown) : 0f;
                    string tip = a.NamePt + (a.IsUltimate ? " (Suprema)" : "") + "\nMana " + a.ManaCost + "   Recarga " + a.Cooldown.ToString("0") + " s" + (a.Range > 0 ? "   Alcance " + a.Range.ToString("0.#") : "") + (a.Radius > 0 ? "   Raio " + a.Radius.ToString("0.#") : "") +
                        "\n" + AbilityText(a) + (locked ? "\n<color=#ff8080>Requer campeão nível " + a.RequiredHeroLevel + "</color>" : "");
                    int slot = s; int heroId = prim.Id;
                    cmds.Add(Btn(a.NamePt, keys[s], a.IconKey, tip, !locked, () => CastAbility(heroId, slot), null, cd, r == SquadCommandResult.Ok));
                }
            }
            return cmds;
        }

        private static string AbilityText(SquadAbilityDef a)
        {
            switch (a.Kind)
            {
                case SquadAbilityKind.AreaDamage: return "Causa " + a.Power + " de dano em área.";
                case SquadAbilityKind.Heal: return "Cura aliados próximos em " + a.Power + ".";
                case SquadAbilityKind.Rally: return "Grito de guerra: aliados próximos causam mais dano por " + a.Duration.ToString("0") + " s.";
                case SquadAbilityKind.Stun: return "Atordoa o alvo por " + a.Duration.ToString("0.#") + " s e causa " + a.Power + " de dano.";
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
