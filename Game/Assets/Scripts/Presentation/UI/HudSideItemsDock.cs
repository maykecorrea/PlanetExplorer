using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Dock lateral de itens/consumíveis (canto inferior-direito) das cenas de Khar-Dûn.
    /// Vidro escuro + aro neon, 4 slots com ícone, quantidade e keycap (R · T · G · V) e o atalho da bolsa (I).
    /// A aba neon à esquerda recolhe/expande o dock: » recolhe (desliza para a borda), « traz de volta.
    /// Os atalhos de teclado continuam funcionando com o dock recolhido. Estado lembrado em PlayerPrefs.
    /// </summary>
    public sealed class HudSideItemsDock : MonoBehaviour
    {
        public const string RootName = "PD_SideItemsDock";
        public const string PrefKeyCollapsed = "pd.hud.itemsDock.collapsed";
        public const string BagIconPath = "Textures/UI/Items/eq_backpack_t1";
        public const float SlideSeconds = 0.22f;

        private Font _font;
        private GameSession _session;
        private Func<GameplayShortcutHost> _hostFactory;
        private RectTransform _root;
        private RectTransform _panel;
        private Text _tabGlyph;
        private Image _tabImg;
        private bool _collapsed;
        private float _slide01;           // 0 = aberto, 1 = recolhido
        private float _refreshTimer;
        private readonly string[] _assigned = new string[HudRightRailStyle.DockSlotCount];
        private readonly bool[] _pinned = new bool[HudRightRailStyle.DockSlotCount];
        private int _nextPinReplaceSlot;
        private readonly float[] _cooldown = new float[HudRightRailStyle.DockSlotCount];
        private readonly float[] _flash = new float[HudRightRailStyle.DockSlotCount];
        private readonly Color[] _flashColor = new Color[HudRightRailStyle.DockSlotCount];
        private readonly Slot[] _slots = new Slot[HudRightRailStyle.DockSlotCount];
        private Action<string> _toastCallback;

        private sealed class Slot
        {
            public RawImage Icon;
            public Image Cd;
            public Image Flash;
            public Text Count;
            public GameObject CountChip;
            public Text Key;
            public GameObject Empty;
        }

        public bool IsCollapsed => _collapsed;
        public bool IsShown => _rootGroup == null || _rootGroup.alpha > 0.5f;
        public RectTransform Root => _root;
        public RectTransform Panel => _panel;
        public string TabGlyph => _tabGlyph != null ? _tabGlyph.text : "";
        public string ItemAt(int i) => i >= 0 && i < _assigned.Length ? _assigned[i] : null;
        public string KeycapAt(int i) => i >= 0 && i < _slots.Length && _slots[i] != null ? _slots[i].Key.text : "";
        public string CountTextAt(int i) => i >= 0 && i < _slots.Length && _slots[i] != null ? _slots[i].Count.text : "";

        private CanvasGroup _panelGroup;

        public static HudSideItemsDock Build(Transform canvasRoot, Font font, GameSession session, Func<GameplayShortcutHost> hostFactory = null, Action<string> toastCallback = null)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.GetComponentInChildren<HudSideItemsDock>(true);
            if (existing != null) { existing.Bind(session, hostFactory, toastCallback); return existing; }
            var go = new GameObject(RootName, typeof(RectTransform), typeof(HudSideItemsDock));
            go.transform.SetParent(canvasRoot, false);
            var dock = go.GetComponent<HudSideItemsDock>();
            dock._font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            dock.BuildUi();
            dock._collapsed = PlayerPrefs.GetInt(PrefKeyCollapsed, 0) == 1;
            dock._slide01 = dock._collapsed ? 1f : 0f;
            dock.Bind(session, hostFactory, toastCallback);
            dock.ApplyLayout();
            AutoAttackToggleButton.EnsureAbovePotionDock(canvasRoot, dock._font); // t823u: espada cósmica acima dos atalhos de poção
            HudCameraModeToggleButton.EnsureBelowLootTab(canvasRoot, dock._font); // ícone de Câmera Fluida Auto ↔ Câmera Livre abaixo de « SAQUE
            HudSafeArea.Changed -= dock.OnInsetChanged;
            HudSafeArea.Changed += dock.OnInsetChanged; // OnEnable não roda em edit mode
            return dock;
        }

        public void Bind(GameSession session, Func<GameplayShortcutHost> hostFactory, Action<string> toastCallback = null)
        {
            _session = session;
            if (hostFactory != null) _hostFactory = hostFactory;
            if (toastCallback != null) _toastCallback = toastCallback;
            Refresh();
        }

        public void SetCollapsed(bool collapsed, bool instant = false)
        {
            _collapsed = collapsed;
            PlayerPrefs.SetInt(PrefKeyCollapsed, collapsed ? 1 : 0);
            if (instant) _slide01 = collapsed ? 1f : 0f;
            ApplyLayout();
        }

        public void ToggleCollapsed() => SetCollapsed(!_collapsed);

        private void OnEnable()
        {
            HudSafeArea.Changed -= OnInsetChanged;
            HudSafeArea.Changed += OnInsetChanged;
        }

        private void OnDisable() => HudSafeArea.Changed -= OnInsetChanged;

        private void OnInsetChanged()
        {
            if (this == null) { HudSafeArea.Changed -= OnInsetChanged; return; }
            ApplyLayout();
        }

        // ================== UI ==================
        private void BuildUi()
        {
            _root = (RectTransform)transform;
            _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(1f, 0f);
            _root.sizeDelta = new Vector2(HudRightRailStyle.DockWidth + HudRightRailStyle.DockTabWidth, HudRightRailStyle.DockHeight);

            var panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(_root, false);
            _panel = (RectTransform)panelGo.transform;
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(1f, 0f);
            _panel.sizeDelta = new Vector2(HudRightRailStyle.DockWidth, HudRightRailStyle.DockHeight);
            var glass = HudRightRailStyle.AddImage(_panel, "Glass", HudRightRailStyle.GlassPanel, Color.white);
            HudRightRailStyle.Stretch(glass, -6f);

            float pad = HudRightRailStyle.PadS;
            var title = HudRightRailStyle.AddText(_panel, "Title", _font, "ITENS", 11, HudRightRailStyle.NeonCyan, TextAnchor.MiddleCenter);
            HudRightRailStyle.Place(title, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -pad), new Vector2(HudRightRailStyle.DockSlotSize, HudRightRailStyle.DockTitleHeight));

            float y = -(pad + HudRightRailStyle.DockTitleHeight + pad);
            for (int i = 0; i < HudRightRailStyle.DockSlotCount; i++)
            {
                _slots[i] = BuildSlot(i, y);
                y -= HudRightRailStyle.DockSlotSize + pad;
            }

            // Bolsa (I): abre o Inventário da ficha (onde ficam poções, alimentos e consumíveis)
            var bag = HudRightRailStyle.AddImage(_panel, "Bag", HudRightRailStyle.SlotWell, Color.white);
            bag.raycastTarget = true;
            HudRightRailStyle.Place(bag, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, pad), new Vector2(HudRightRailStyle.DockSlotSize, HudRightRailStyle.DockBagHeight));
            var bagBtn = bag.gameObject.AddComponent<Button>();
            bagBtn.targetGraphic = bag;
            bagBtn.onClick.AddListener(OpenBag);
            var bagIcon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            bagIcon.transform.SetParent(bag.transform, false);
            HudRightRailStyle.Place((RectTransform)bagIcon.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(28f, 28f));
            var bi = bagIcon.GetComponent<RawImage>();
            bi.raycastTarget = false;
            bi.texture = HudUiKit.LoadTexture(BagIconPath);
            bi.enabled = bi.texture != null;
            HudRightRailStyle.AddKeycap(bag.transform, "KeyI", _font, ShortKey(GameInputAction.Inventory, "I"), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), 16f);

            // Aba neon à esquerda do painel
            _tabImg = HudRightRailStyle.AddImage(_root, "Tab", HudRightRailStyle.Chip, Color.white);
            _tabImg.raycastTarget = true;
            var tabRt = (RectTransform)_tabImg.transform;
            tabRt.anchorMin = tabRt.anchorMax = new Vector2(1f, 0.5f);
            tabRt.pivot = new Vector2(1f, 0.5f);
            tabRt.sizeDelta = new Vector2(HudRightRailStyle.DockTabWidth, HudRightRailStyle.DockTabHeight);
            var tabBtn = _tabImg.gameObject.AddComponent<Button>();
            tabBtn.targetGraphic = _tabImg;
            var cb = tabBtn.colors; cb.highlightedColor = new Color(0.75f, 0.96f, 1f, 1f); cb.pressedColor = new Color(0.55f, 0.82f, 1f, 1f); tabBtn.colors = cb;
            tabBtn.onClick.AddListener(ToggleCollapsed);
            _tabGlyph = HudRightRailStyle.AddText(_tabImg.transform, "Glyph", _font, "»", 18, HudRightRailStyle.NeonCyan, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_tabGlyph);
        }

        private Slot BuildSlot(int index, float top)
        {
            var well = HudRightRailStyle.AddImage(_panel, "Slot_" + (index + 1), HudRightRailStyle.SlotWell, Color.white);
            well.raycastTarget = true;
            HudRightRailStyle.Place(well, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, top), new Vector2(HudRightRailStyle.DockSlotSize, HudRightRailStyle.DockSlotSize));
            var btn = well.gameObject.AddComponent<Button>();
            btn.targetGraphic = well;
            var cb = btn.colors; cb.highlightedColor = new Color(0.80f, 0.96f, 1f, 1f); cb.pressedColor = new Color(0.55f, 0.82f, 1f, 1f); btn.colors = cb;
            int idx = index;
            btn.onClick.AddListener(() => TryUse(idx));

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(well.transform, false);
            HudRightRailStyle.Stretch((RectTransform)iconGo.transform, 5f);
            var icon = iconGo.GetComponent<RawImage>();
            icon.raycastTarget = false;

            var cd = HudRightRailStyle.AddImage(well.transform, "Cd", HudUiKit.WhiteSprite, new Color(0.01f, 0.02f, 0.06f, 0.72f), sliced: false);
            HudRightRailStyle.Stretch(cd, 5f);
            cd.type = Image.Type.Filled;
            cd.fillMethod = Image.FillMethod.Radial360;
            cd.fillOrigin = (int)Image.Origin360.Top;
            cd.fillClockwise = false;
            cd.fillAmount = 0f;

            var flash = HudRightRailStyle.AddImage(well.transform, "Flash", HudRightRailStyle.GlowRim, new Color(0.45f, 0.95f, 1f, 0f));
            HudRightRailStyle.Stretch(flash, -4f);

            var empty = HudRightRailStyle.AddText(well.transform, "Empty", _font, "·", 22, new Color(0.45f, 0.62f, 0.80f, 0.55f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(empty);

            var key = HudRightRailStyle.AddKeycap(well.transform, "Key", _font, KeycapFor(index), new Vector2(0f, 1f), new Vector2(3f, -3f), 15f);

            var countChip = HudRightRailStyle.AddImage(well.transform, "CountChip", HudRightRailStyle.Chip, Color.white);
            HudRightRailStyle.Place(countChip, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-3f, 3f), new Vector2(22f, 14f));
            var count = HudRightRailStyle.AddText(countChip.transform, "Count", _font, "", 10, Color.white, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(count);

            return new Slot { Icon = icon, Cd = cd, Flash = flash, Count = count, CountChip = countChip.gameObject, Key = key, Empty = empty.gameObject };
        }

        public static string KeycapFor(int index)
        {
            if (index == 0) return ShortKey(GameInputAction.Potion, "R");
            if (index == 1) return ShortKey(GameInputAction.ManaPotion, "T");
            return index < HudConsumableQuickBar.DefaultKeycaps.Length ? HudConsumableQuickBar.DefaultKeycaps[index] : (index + 1).ToString();
        }

        private static string ShortKey(GameInputAction action, string fallback)
        {
            try
            {
                string k = GameInputBindings.KeycapOf(action);
                if (!string.IsNullOrEmpty(k) && k.Length <= 5) return k;
            }
            catch (Exception) { }
            return fallback;
        }

        private CanvasGroup _rootGroup;

        private void ApplyLayout()
        {
            if (_root != null)
            {
                if (_rootGroup == null)
                {
                    _rootGroup = _root.GetComponent<CanvasGroup>();
                    if (_rootGroup == null) _rootGroup = _root.gameObject.AddComponent<CanvasGroup>();
                }
                bool yield = HudRightRailStyle.YieldsToSidebar(HudSafeArea.RightInset);
                _rootGroup.alpha = yield ? 0f : 1f;          // some com o inventário aberto; teclas R/T/G/V seguem ativas
                _rootGroup.blocksRaycasts = !yield;
            }
            if (_root == null) return;
            _root.anchoredPosition = new Vector2(-HudRightRailStyle.RightMargin - HudSafeArea.RightInset, HudRightRailStyle.DockBottom);
            ApplySlide();
        }

        private void ApplySlide()
        {
            if (_panel == null) return;
            // Recolhido: o painel sai pela borda direita; a aba encosta na borda da tela.
            float hidden = HudRightRailStyle.DockWidth + HudRightRailStyle.RightMargin + HudSafeArea.RightInset;
            float e = _slide01 * _slide01 * (3f - 2f * _slide01);
            _panel.anchoredPosition = new Vector2(hidden * e, 0f);
            var tabRt = (RectTransform)_tabImg.transform;
            float tabOpenX = -HudRightRailStyle.DockWidth - 2f;
            float tabClosedX = HudRightRailStyle.RightMargin + HudSafeArea.RightInset - 2f;
            tabRt.anchoredPosition = new Vector2(Mathf.Lerp(tabOpenX, tabClosedX, e), 0f);
            if (_tabGlyph != null) _tabGlyph.text = _collapsed ? "«" : "»";
            if (_panelGroup == null)
            {
                _panelGroup = _panel.GetComponent<CanvasGroup>();
                if (_panelGroup == null) _panelGroup = _panel.gameObject.AddComponent<CanvasGroup>(); // sem "??": Unity fake-null
            }
            var cg = _panelGroup;
            cg.alpha = 1f - e * 0.9f;
            cg.interactable = cg.blocksRaycasts = e < 0.5f;
        }

        // ================== Dados ==================
        public void Refresh()
        {
            AutoFill();
            for (int i = 0; i < _slots.Length; i++) BindSlot(i);
        }

        /// <summary>Anexa (fixa) um item consumível ao próximo slot disponível do menu de Uso Rápido (R/T/G/V).</summary>
        public bool AssignToQuickUse(string itemId, out int assignedSlot, out string keycap)
        {
            assignedSlot = -1;
            keycap = "";
            if (string.IsNullOrEmpty(itemId) || !HudConsumableQuickBar.IsUsableConsumable(itemId)) return false;

            for (int i = 0; i < _assigned.Length; i++)
            {
                if (string.Equals(_assigned[i], itemId, StringComparison.OrdinalIgnoreCase))
                {
                    _pinned[i] = true;
                    assignedSlot = i;
                    keycap = KeycapFor(i);
                    _flash[i] = 1f;
                    Refresh();
                    return true;
                }
            }

            int target = -1;
            for (int i = 0; i < _assigned.Length; i++)
            {
                if (string.IsNullOrEmpty(_assigned[i])) { target = i; break; }
            }
            if (target < 0)
            {
                for (int i = 0; i < _assigned.Length; i++)
                {
                    if (!_pinned[i]) { target = i; break; }
                }
            }
            if (target < 0)
            {
                target = _nextPinReplaceSlot % _assigned.Length;
                _nextPinReplaceSlot = (target + 1) % _assigned.Length;
            }

            _assigned[target] = itemId;
            _pinned[target] = true;
            assignedSlot = target;
            keycap = KeycapFor(target);
            _flash[target] = 1f;
            if (_collapsed) SetCollapsed(false);
            Refresh();
            return true;
        }

        /// <summary>Anexa (fixa) um item consumível em um slot específico (0..3: R/T/G/V), substituindo o que estava lá.</summary>
        public bool AssignSlot(int index, string itemId, out string replacedItemId, out string keycap)
        {
            replacedItemId = "";
            keycap = "";
            if (index < 0 || index >= _assigned.Length || string.IsNullOrEmpty(itemId) || !HudConsumableQuickBar.IsUsableConsumable(itemId)) return false;

            string previous = _assigned[index];
            if (!string.IsNullOrEmpty(previous) && !string.Equals(previous, itemId, StringComparison.OrdinalIgnoreCase))
                replacedItemId = previous;

            for (int i = 0; i < _assigned.Length; i++)
            {
                if (i == index) continue;
                if (string.Equals(_assigned[i], itemId, StringComparison.OrdinalIgnoreCase))
                {
                    _assigned[i] = null;
                    _pinned[i] = false;
                }
            }

            _assigned[index] = itemId;
            _pinned[index] = true;
            keycap = KeycapFor(index);
            _flash[index] = 1f;
            if (_collapsed) SetCollapsed(false);
            Refresh();
            return true;
        }

        private void AutoFill()
        {
            if (_session == null) return;
            var available = HudConsumableQuickBar.ListUsableConsumables(_session);
            for (int i = 0; i < _assigned.Length; i++)
            {
                if (!string.IsNullOrEmpty(_assigned[i])
                    && (!HudConsumableQuickBar.IsUsableConsumable(_assigned[i]) || HudConsumableQuickBar.CountOf(_session, _assigned[i]) <= 0))
                {
                    _assigned[i] = null;
                    _pinned[i] = false;
                }
            }
            for (int i = 0; i < _assigned.Length; i++)
            {
                if (!string.IsNullOrEmpty(_assigned[i])) continue;
                for (int a = 0; a < available.Count; a++)
                {
                    if (Array.IndexOf(_assigned, available[a]) >= 0) continue;
                    _assigned[i] = available[a];
                    break;
                }
            }
        }

        private void BindSlot(int i)
        {
            var s = _slots[i];
            if (s == null) return;
            string id = _assigned[i];
            int count = string.IsNullOrEmpty(id) || _session == null ? 0 : HudConsumableQuickBar.CountOf(_session, id);
            bool empty = count <= 0;
            s.Empty.SetActive(empty);
            s.Icon.enabled = !empty;
            if (!empty)
            {
                var def = ItemCatalog.Get(id);
                string path = def != null ? def.GetThumbnailResourcePath() : null;
                s.Icon.texture = string.IsNullOrEmpty(path) ? null : HudUiKit.LoadTexture(path);
                s.Icon.enabled = s.Icon.texture != null;
            }
            s.Count.text = empty ? "" : (count > 99 ? "99+" : count.ToString());
            s.CountChip.SetActive(!empty && count > 0);
            s.Key.text = KeycapFor(i);
            s.Cd.fillAmount = _cooldown[i] / HudConsumableQuickBar.UseCooldownSeconds;
        }

        public bool TryUse(int index)
        {
            if (index < 0 || index >= _assigned.Length || _session == null) return false;
            if (_cooldown[index] > 0.05f) return false;
            string id = _assigned[index];
            if (string.IsNullOrEmpty(id))
            {
                _toastCallback?.Invoke($"Slot [{KeycapFor(index)}] vazio.");
                return false;
            }
            var squad = _session.PlayerSquad;
            CombatUnitState hero = squad != null && squad.Count > 0 ? squad[0] : null;
            if (hero == null) return false;

            bool ok;
            string msg = null;
            if (PotionBuffSystem.IsBuffPotion(id))
            {
                var res = _session.DrinkBuffPotion(hero.UnitId, id);
                ok = res != null && res.Ok;
                msg = res != null ? res.Message : null;
            }
            else if (ItemCatalog.Get(id)?.Category == ItemCategory.Food)
            {
                ok = ConsumableAndFoodRules.EatBuffFood(hero, id, _session.Inventory, out msg);
            }
            else
            {
                ok = ConsumableAndFoodRules.UseMedicalItem(id, hero, _session.MedicalBackpack, _session.Inventory, false, out msg);
                if (ok) _session.NotifyWorldPotionUsed(1);
            }

            HudConsumableQuickBar.MarkInputConsumedThisFrame();
            if (ok)
            {
                var liquid = PotionLiquidPalette.Resolve(id);
                _cooldown[index] = HudConsumableQuickBar.UseCooldownSeconds;
                _flash[index] = 1f;
                _flashColor[index] = liquid.Primary;
                PotionLiquidAuraController.PlayPotionDrinkSfxOncePerFrame();
                if (!string.IsNullOrEmpty(msg)) _toastCallback?.Invoke(msg);
                Refresh();
            }
            else
            {
                _flash[index] = 0.65f;
                _flashColor[index] = new Color(1.00f, 0.36f, 0.32f, 1f);
                if (!string.IsNullOrEmpty(msg)) _toastCallback?.Invoke(msg);
            }
            return ok;
        }

        private void OpenBag()
        {
            var host = _hostFactory?.Invoke();
            if (host != null) GameplayShortcutRouter.TryInvokeSafe(host, GameInputAction.Inventory);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float target = _collapsed ? 1f : 0f;
            if (!Mathf.Approximately(_slide01, target))
            {
                _slide01 = Mathf.MoveTowards(_slide01, target, dt / SlideSeconds);
                ApplySlide();
            }
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_cooldown[i] > 0f)
                {
                    _cooldown[i] = Mathf.Max(0f, _cooldown[i] - dt);
                    if (_slots[i] != null) _slots[i].Cd.fillAmount = _cooldown[i] / HudConsumableQuickBar.UseCooldownSeconds;
                }
                if (_flash[i] > 0f)
                {
                    _flash[i] = Mathf.Max(0f, _flash[i] - dt / 0.55f);
                    var fc = _flashColor[i].a > 0.01f ? _flashColor[i] : new Color(0.45f, 0.95f, 1f, 1f);
                    if (_slots[i] != null) _slots[i].Flash.color = new Color(fc.r, fc.g, fc.b, _flash[i] * 0.95f);
                }
            }
            _refreshTimer -= dt;
            if (_refreshTimer <= 0f) { _refreshTimer = 0.5f; Refresh(); }

            if (_session == null || Time.timeScale <= 0f || HudShortcutsMenu.IsAnyBlockingInput) return;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() != null) return;
            if (DesktopInputRouter.WasUsePotionPressed())
            {
                HudConsumableQuickBar.MarkInputConsumedThisFrame();
                TryUse(0);
                return;
            }
            if (DesktopInputRouter.WasUseManaPotionPressed())
            {
                HudConsumableQuickBar.MarkInputConsumedThisFrame();
                TryUseManaPotionShortcut();
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            for (int i = 2; i < _slots.Length && i < HudConsumableQuickBar.DefaultKeys.Length; i++)
            {
                if (kb[HudConsumableQuickBar.DefaultKeys[i]].wasPressedThisFrame)
                {
                    HudConsumableQuickBar.MarkInputConsumedThisFrame();
                    TryUse(i);
                }
            }
        }

        private void TryUseManaPotionShortcut()
        {
            if (_session == null) return;
            // Prioridade 1: o próprio item atribuído no slot [T] (índice 1) — respeita o que o jogador vê no dock!
            if (_assigned.Length > 1 && !string.IsNullOrEmpty(_assigned[1]))
            {
                TryUse(1);
                return;
            }
            // Prioridade 2: se slot [T] estiver vazio, procura poção de mana em outro slot ou mochila/inventário.
            for (int i = 0; i < _assigned.Length; i++)
            {
                if (!string.IsNullOrEmpty(_assigned[i]) && VitalCrystalHintRules.IsManaCrystalItem(_assigned[i]))
                {
                    TryUse(i);
                    return;
                }
            }
            var squad = _session.PlayerSquad;
            CombatUnitState hero = squad != null && squad.Count > 0 ? squad[0] : null;
            if (hero == null) return;
            string msg = null;
            bool ok = ConsumableAndFoodRules.UseMedicalItem("pot_mana", hero, _session.MedicalBackpack, _session.Inventory, false, out msg)
                      || ConsumableAndFoodRules.UseMedicalItem("pot_mana_rare", hero, _session.MedicalBackpack, _session.Inventory, false, out msg);
            if (ok)
            {
                _session.NotifyWorldPotionUsed(1);
                HudConsumableQuickBar.MarkInputConsumedThisFrame();
                if (_slots.Length > 1)
                {
                    _flash[1] = 1f;
                    _flashColor[1] = PotionLiquidPalette.Resolve("pot_mana").Primary;
                }
                PotionLiquidAuraController.PlayPotionDrinkSfxOncePerFrame();
                if (!string.IsNullOrEmpty(msg)) _toastCallback?.Invoke(msg);
                Refresh();
            }
            else if (!string.IsNullOrEmpty(msg))
            {
                _toastCallback?.Invoke(msg);
            }
        }
    }
}
