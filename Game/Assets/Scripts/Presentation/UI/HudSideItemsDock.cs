using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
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
    /// Clique esquerdo usa o consumível; clique direito em qualquer slot (ocupado ou vazio) abre o menu
    /// rápido de seleção de poções/consumíveis para trocar ou colocar um item diretamente no slot.
    /// A aba neon à esquerda recolhe/expande o dock: » recolhe (desliza para a borda), « traz de volta.
    /// Os atalhos de teclado continuam funcionando com o dock recolhido. Estado lembrado em PlayerPrefs.
    /// </summary>
    public sealed class HudSideItemsDock : MonoBehaviour
    {
        public const string RootName = "PD_SideItemsDock";
        public const string QuickSelectMenuName = "QuickPotionSelectMenu";
        public const string PrefKeyCollapsed = "pd.hud.itemsDock.collapsed";
        public const string BagIconPath = "Textures/UI/Items/eq_backpack_t1";
        public const float SlideSeconds = 0.22f;
        public const int UnifiedSlotCount = 5;

        private Font _font;
        private GameSession _session;
        private Func<GameplayShortcutHost> _hostFactory;
        private RectTransform _root;
        private RectTransform _panel;
        private Text _tabGlyph;
        private Image _tabImg;
        private bool _unifiedBottomDocked;
        private bool _collapsed;
        private float _slide01;           // 0 = aberto, 1 = recolhido
        private float _refreshTimer;
        private string[] _assigned = new string[HudRightRailStyle.DockSlotCount];
        private bool[] _pinned = new bool[HudRightRailStyle.DockSlotCount];
        private bool[] _manuallyCleared = new bool[HudRightRailStyle.DockSlotCount];
        private int _nextPinReplaceSlot;
        private float[] _cooldown = new float[HudRightRailStyle.DockSlotCount];
        private float[] _flash = new float[HudRightRailStyle.DockSlotCount];
        private Color[] _flashColor = new Color[HudRightRailStyle.DockSlotCount];
        private Slot[] _slots = new Slot[HudRightRailStyle.DockSlotCount];
        private GameObject _bagSlotRoot;
        private Text _bagCountText;
        private GameObject _bagCountChip;
        private Action<string> _toastCallback;

        // Menu flutuante de seleção rápida (clique direito em qualquer slot R/T/G/V/F4)
        private RectTransform _quickSelectRoot;
        private RectTransform _quickSelectListContent;
        private Text _quickSelectTitle;
        private Text _quickSelectSubtitle;
        private Button _quickSelectClearBtn;
        private Text _quickSelectClearLbl;
        private int _quickSelectSlotIndex = -1;
        private int _quickSelectOpenedFrame = -1;
        private readonly List<string> _quickSelectOptionItemIds = new List<string>(16);

        private sealed class Slot
        {
            public GameObject Root;
            public RawImage Icon;
            public Image Cd;
            public Image Flash;
            public Text Count;
            public GameObject CountChip;
            public Text Key;
            public GameObject Empty;
        }

        private sealed class SlotRightClickHandler : MonoBehaviour, IPointerClickHandler
        {
            public Action OnRightClick;

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData != null && eventData.button == PointerEventData.InputButton.Right)
                    OnRightClick?.Invoke();
            }
        }

        public bool IsUnifiedBottomDocked => _unifiedBottomDocked;
        public int SlotCount => _assigned != null ? _assigned.Length : 0;
        public bool IsCollapsed => _collapsed;
        public bool IsShown => _rootGroup == null || _rootGroup.alpha > 0.5f;
        public RectTransform Root => _root;
        public RectTransform Panel => _panel;
        public string TabGlyph => _tabGlyph != null ? _tabGlyph.text : "";
        public string ItemAt(int i) => i >= 0 && i < _assigned.Length ? _assigned[i] : null;
        public string KeycapAt(int i) => i >= 0 && i < _slots.Length && _slots[i] != null ? _slots[i].Key.text : "";
        public string CountTextAt(int i) => i >= 0 && i < _slots.Length && _slots[i] != null ? _slots[i].Count.text : "";
        public GameObject SlotGameObjectAt(int i) => i >= 0 && i < _slots.Length && _slots[i] != null ? _slots[i].Root : null;
        public GameObject BagSlotGameObject => _bagSlotRoot;
        public bool IsQuickSelectMenuOpen => _quickSelectRoot != null && _quickSelectRoot.gameObject.activeSelf;
        public int QuickSelectSlotIndex => IsQuickSelectMenuOpen ? _quickSelectSlotIndex : -1;
        public int QuickSelectOptionCount => _quickSelectOptionItemIds.Count;
        public IReadOnlyList<string> QuickSelectOptionItemIds => _quickSelectOptionItemIds;
        public RectTransform QuickSelectMenuRect => _quickSelectRoot;

        private CanvasGroup _panelGroup;

        private static CompactSceneVitalsAndClassBarHud FindUnifiedCompactHud(Transform canvasRoot)
        {
            if (canvasRoot == null) return null;
            var hud = canvasRoot.GetComponent<CompactSceneVitalsAndClassBarHud>()
                      ?? canvasRoot.GetComponentInChildren<CompactSceneVitalsAndClassBarHud>(true)
                      ?? canvasRoot.GetComponentInParent<CompactSceneVitalsAndClassBarHud>();
            return (hud != null && hud.UnifiedPotionHost != null) ? hud : null;
        }

        private void AllocateSlotArrays(int count)
        {
            _assigned = new string[count];
            _pinned = new bool[count];
            _manuallyCleared = new bool[count];
            _cooldown = new float[count];
            _flash = new float[count];
            _flashColor = new Color[count];
            _slots = new Slot[count];
        }

        public static HudSideItemsDock Build(Transform canvasRoot, Font font, GameSession session, Func<GameplayShortcutHost> hostFactory = null, Action<string> toastCallback = null)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.GetComponentInChildren<HudSideItemsDock>(true);
            if (existing != null) { existing.Bind(session, hostFactory, toastCallback); return existing; }

            var compactHud = FindUnifiedCompactHud(canvasRoot);
            bool unified = compactHud != null;
            Transform parentTransform = unified ? (Transform)compactHud.UnifiedPotionHost : canvasRoot;

            var go = new GameObject(RootName, typeof(RectTransform), typeof(HudSideItemsDock));
            go.transform.SetParent(parentTransform, false);
            var dock = go.GetComponent<HudSideItemsDock>();
            dock._font = font != null ? font : PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            dock._unifiedBottomDocked = unified;
            dock.AllocateSlotArrays(unified ? UnifiedSlotCount : HudRightRailStyle.DockSlotCount);
            if (unified)
                dock.BuildUnifiedHorizontalUi();
            else
                dock.BuildUi();

            dock._collapsed = !unified && PlayerPrefs.GetInt(PrefKeyCollapsed, 0) == 1;
            dock._slide01 = dock._collapsed ? 1f : 0f;
            dock.Bind(session, hostFactory, toastCallback);
            dock.ApplyLayout();
            AutoAttackToggleButton.EnsureAbovePotionDock(canvasRoot, dock._font); // t823u: espada cósmica (encaixa no medalhão esquerdo quando unificado)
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
            if (_unifiedBottomDocked)
            {
                _collapsed = false;
                _slide01 = 0f;
                return;
            }
            _collapsed = collapsed;
            if (collapsed) CloseQuickSelectMenu();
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

        private void OnDisable()
        {
            CloseQuickSelectMenu();
            HudSafeArea.Changed -= OnInsetChanged;
        }

        private void OnInsetChanged()
        {
            if (this == null) { HudSafeArea.Changed -= OnInsetChanged; return; }
            if (!_unifiedBottomDocked && HudRightRailStyle.YieldsToSidebar(HudSafeArea.RightInset))
                CloseQuickSelectMenu();
            ApplyLayout();
        }

        // ================== UI ==================
        private void BuildUnifiedHorizontalUi()
        {
            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.pivot = new Vector2(0.5f, 0.5f);
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;

            var panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(_root, false);
            _panel = (RectTransform)panelGo.transform;
            _panel.anchorMin = Vector2.zero;
            _panel.anchorMax = Vector2.one;
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.offsetMin = Vector2.zero;
            _panel.offsetMax = Vector2.zero;

            float[] xs = CompactSceneVitalsAndClassBarHud.UnifiedPotionSlotCenterXs;
            for (int i = 0; i < UnifiedSlotCount && i < _slots.Length; i++)
                _slots[i] = BuildUnifiedPotionSlot(i, xs[i]);

            BuildUnifiedBagSlot(xs[UnifiedSlotCount]);
            BuildQuickSelectMenu();
        }

        private Slot BuildUnifiedPotionSlot(int index, float centerX)
        {
            float size = HudUiKit.UnifiedPotionSlotSize;
            var slotGo = HudUiKit.CreateFramedRect(_panel, "Slot_" + (index + 1),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(centerX, 6f), new Vector2(size, size), HudUiKit.TexActionSlotPotion);
            HudUiKit.ApplyCombatUiAlpha(slotGo);

            var hit = slotGo.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            var btn = slotGo.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            int idx = index;
            btn.onClick.AddListener(() => TryUse(idx));

            var rightClick = slotGo.AddComponent<SlotRightClickHandler>();
            rightClick.OnRightClick = () => ToggleQuickSelectMenu(idx);

            var iconHost = HudUiKit.CreateInsetHost(slotGo.transform, "IconHost", HudUiKit.InsetActionSlot);

            // Fundo vítreo obsidiana limpo atrás da poção
            var wellBg = new GameObject("WellBg", typeof(RectTransform), typeof(Image));
            wellBg.transform.SetParent(iconHost, false);
            HudRightRailStyle.Stretch((RectTransform)wellBg.transform, 0f);
            var wellImg = wellBg.GetComponent<Image>();
            wellImg.color = new Color(0.028f, 0.045f, 0.098f, 0.88f);
            wellImg.raycastTarget = false;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(iconHost, false);
            HudRightRailStyle.Stretch((RectTransform)iconGo.transform, 2f);
            var icon = iconGo.GetComponent<RawImage>();
            icon.raycastTarget = false;

            var cd = HudRightRailStyle.AddImage(iconHost, "Cd", HudUiKit.WhiteSprite, new Color(0.01f, 0.02f, 0.06f, 0.74f), sliced: false);
            HudRightRailStyle.Stretch(cd, 0f);
            cd.type = Image.Type.Filled;
            cd.fillMethod = Image.FillMethod.Radial360;
            cd.fillOrigin = (int)Image.Origin360.Top;
            cd.fillClockwise = false;
            cd.fillAmount = 0f;

            var flash = HudRightRailStyle.AddImage(slotGo.transform, "Flash", HudRightRailStyle.GlowRim, new Color(0.45f, 0.95f, 1f, 0f));
            HudRightRailStyle.Stretch(flash, -4f);

            var empty = HudRightRailStyle.AddText(iconHost, "Empty", _font, "✦", 16, new Color(0.54f, 0.78f, 0.94f, 0.44f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(empty);

            // Chip superior esquerdo de tecla (R / T / G / V / F4) com filete dourado limpo
            string keyLabel = KeycapFor(index);
            float keyW = keyLabel.Length > 1 ? 22f : 16f;
            var keyBgGo = new GameObject("KeyChip", typeof(RectTransform), typeof(Image));
            keyBgGo.transform.SetParent(iconHost, false);
            var krt = (RectTransform)keyBgGo.transform;
            krt.anchorMin = krt.anchorMax = new Vector2(0f, 1f);
            krt.pivot = new Vector2(0f, 1f);
            krt.anchoredPosition = new Vector2(1.5f, -1.5f);
            krt.sizeDelta = new Vector2(keyW, 13.5f);
            var kImg = keyBgGo.GetComponent<Image>();
            kImg.color = new Color(0.02f, 0.038f, 0.085f, 0.88f);
            kImg.raycastTarget = false;
            var kOl = keyBgGo.AddComponent<Outline>();
            kOl.effectColor = new Color(0.86f, 0.70f, 0.34f, 0.68f);
            kOl.effectDistance = new Vector2(0.8f, -0.8f);
            var key = HudRightRailStyle.AddText(keyBgGo.transform, "Key", _font, keyLabel, 9, new Color(1f, 0.92f, 0.58f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(key);

            // Chip inferior direito de quantidade
            var countChip = HudRightRailStyle.AddImage(iconHost, "CountChip", HudRightRailStyle.Chip, new Color(0.03f, 0.06f, 0.14f, 0.94f));
            HudRightRailStyle.Place(countChip, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1.5f, 1.5f), new Vector2(24f, 14f));
            var count = HudRightRailStyle.AddText(countChip.transform, "Count", _font, "", 10, Color.white, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(count);

            return new Slot { Root = slotGo, Icon = icon, Cd = cd, Flash = flash, Count = count, CountChip = countChip.gameObject, Key = key, Empty = empty.gameObject };
        }

        private void BuildUnifiedBagSlot(float centerX)
        {
            float size = HudUiKit.UnifiedPotionSlotSize;
            var bagGo = HudUiKit.CreateFramedRect(_panel, "Bag",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(centerX, 6f), new Vector2(size, size), HudUiKit.TexActionSlotPotion);
            HudUiKit.ApplyCombatUiAlpha(bagGo);
            _bagSlotRoot = bagGo;

            var hit = bagGo.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            var bagBtn = bagGo.AddComponent<Button>();
            bagBtn.targetGraphic = hit;
            bagBtn.transition = Selectable.Transition.None;
            bagBtn.onClick.AddListener(OpenBag);

            var iconHost = HudUiKit.CreateInsetHost(bagGo.transform, "IconHost", HudUiKit.InsetActionSlot);

            var wellBg = new GameObject("WellBg", typeof(RectTransform), typeof(Image));
            wellBg.transform.SetParent(iconHost, false);
            HudRightRailStyle.Stretch((RectTransform)wellBg.transform, 0f);
            var wellImg = wellBg.GetComponent<Image>();
            wellImg.color = new Color(0.028f, 0.045f, 0.098f, 0.88f);
            wellImg.raycastTarget = false;

            var bagIcon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            bagIcon.transform.SetParent(iconHost, false);
            HudRightRailStyle.Stretch((RectTransform)bagIcon.transform, 3f);
            var bi = bagIcon.GetComponent<RawImage>();
            bi.raycastTarget = false;
            bi.texture = HudUiKit.LoadTexture(BagIconPath);
            bi.enabled = bi.texture != null;

            string bagKey = ShortKey(GameInputAction.Inventory, "I");
            var keyBgGo = new GameObject("KeyIChip", typeof(RectTransform), typeof(Image));
            keyBgGo.transform.SetParent(iconHost, false);
            var krt = (RectTransform)keyBgGo.transform;
            krt.anchorMin = krt.anchorMax = new Vector2(0f, 1f);
            krt.pivot = new Vector2(0f, 1f);
            krt.anchoredPosition = new Vector2(1.5f, -1.5f);
            krt.sizeDelta = new Vector2(bagKey.Length > 1 ? 22f : 16f, 13.5f);
            var kImg = keyBgGo.GetComponent<Image>();
            kImg.color = new Color(0.02f, 0.038f, 0.085f, 0.88f);
            kImg.raycastTarget = false;
            var kOl = keyBgGo.AddComponent<Outline>();
            kOl.effectColor = new Color(0.86f, 0.70f, 0.34f, 0.68f);
            kOl.effectDistance = new Vector2(0.8f, -0.8f);
            var keyTxt = HudRightRailStyle.AddText(keyBgGo.transform, "KeyI", _font, bagKey, 9, new Color(1f, 0.92f, 0.58f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(keyTxt);

            var countChip = HudRightRailStyle.AddImage(iconHost, "BagCountChip", HudRightRailStyle.Chip, new Color(0.03f, 0.06f, 0.14f, 0.94f));
            HudRightRailStyle.Place(countChip, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1.5f, 1.5f), new Vector2(24f, 14f));
            _bagCountChip = countChip.gameObject;
            _bagCountText = HudRightRailStyle.AddText(countChip.transform, "Count", _font, "", 10, new Color(0.76f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_bagCountText);
        }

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
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = BuildSlot(i, y);
                y -= HudRightRailStyle.DockSlotSize + pad;
            }

            // Bolsa (I): abre o Inventário da ficha (onde ficam poções, alimentos e consumíveis)
            var bag = HudRightRailStyle.AddImage(_panel, "Bag", HudRightRailStyle.SlotWell, Color.white);
            bag.raycastTarget = true;
            _bagSlotRoot = bag.gameObject;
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

            BuildQuickSelectMenu();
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

            var rightClick = well.gameObject.AddComponent<SlotRightClickHandler>();
            rightClick.OnRightClick = () => ToggleQuickSelectMenu(idx);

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

            return new Slot { Root = well.gameObject, Icon = icon, Cd = cd, Flash = flash, Count = count, CountChip = countChip.gameObject, Key = key, Empty = empty.gameObject };
        }

        public static string KeycapFor(int index)
        {
            if (index == 0) return ShortKey(GameInputAction.Potion, "R");
            if (index == 1) return ShortKey(GameInputAction.ManaPotion, "T");
            if (index == 4) return "F4";
            return index < HudConsumableQuickBar.DefaultKeycaps.Length ? HudConsumableQuickBar.DefaultKeycaps[index] : (index + 1).ToString();
        }

        private static string ShortKey(GameInputAction action, string fallback)
        {
            try
            {
                string k = GameInputBindings.KeycapOf(action);
                if (!string.IsNullOrEmpty(k) && k.Length <= 5) return k;
            }
            catch (Exception)
            {
                // GameInputBindings pode não estar inicializado (ex.: preview/testes); usa o rótulo fallback da tecla.
            }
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
                if (_unifiedBottomDocked)
                {
                    _rootGroup.alpha = 1f;
                    _rootGroup.blocksRaycasts = true;
                    return;
                }
                bool yield = HudRightRailStyle.YieldsToSidebar(HudSafeArea.RightInset);
                _rootGroup.alpha = yield ? 0f : 1f;          // some com o inventário aberto; teclas R/T/G/V seguem ativas
                _rootGroup.blocksRaycasts = !yield;
            }
            if (_root == null || _unifiedBottomDocked) return;
            _root.anchoredPosition = new Vector2(-HudRightRailStyle.RightMargin - HudSafeArea.RightInset, HudRightRailStyle.DockBottom);
            ApplySlide();
        }

        private void ApplySlide()
        {
            if (_unifiedBottomDocked || _panel == null || _tabImg == null) return;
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
            RefreshBagCountBadge();
        }

        private void RefreshBagCountBadge()
        {
            if (_bagCountText == null || _bagCountChip == null) return;
            int used = 0;
            var stacks = _session?.Inventory?.Stacks;
            if (stacks != null)
            {
                for (int i = 0; i < stacks.Count; i++)
                {
                    var st = stacks[i];
                    if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId)) continue;
                    string cleanId = st.ItemId.Trim();
                    var def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
                    if (HistoricalItemRules.IsPet(def)
                        || InventorySystem.IsPetItem(cleanId)
                        || InventorySystem.IsFarmItem(def)
                        || InventorySystem.IsFarmItem(cleanId)
                        || InventorySystem.IsHistoricalItem(def)
                        || InventorySystem.IsHistoricalItem(cleanId))
                        continue;
                    used++;
                }
            }
            _bagCountChip.SetActive(used > 0);
            _bagCountText.text = used > 99 ? "99+" : (used > 0 ? used.ToString() : "");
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
            _manuallyCleared[target] = false;
            assignedSlot = target;
            keycap = KeycapFor(target);
            _flash[target] = 1f;
            if (_collapsed) SetCollapsed(false);
            Refresh();
            return true;
        }

        /// <summary>Anexa (fixa) um item consumível em um slot específico (0..3: R/T/G/V), substituindo ou trocando com o que estava lá.</summary>
        public bool AssignSlot(int index, string itemId, out string replacedItemId, out string keycap)
        {
            replacedItemId = "";
            keycap = "";
            if (index < 0 || index >= _assigned.Length || string.IsNullOrEmpty(itemId) || !HudConsumableQuickBar.IsUsableConsumable(itemId)) return false;

            string previous = _assigned[index];
            bool hadPrevious = !string.IsNullOrEmpty(previous) && !string.Equals(previous, itemId, StringComparison.OrdinalIgnoreCase);
            if (hadPrevious)
                replacedItemId = previous;

            for (int i = 0; i < _assigned.Length; i++)
            {
                if (i == index) continue;
                if (string.Equals(_assigned[i], itemId, StringComparison.OrdinalIgnoreCase))
                {
                    if (hadPrevious)
                    {
                        // Troca limpa entre os dois slots (o jogador não perde a poção anterior da barra)
                        _assigned[i] = previous;
                        _pinned[i] = true;
                        _manuallyCleared[i] = false;
                        _flash[i] = 0.75f;
                    }
                    else
                    {
                        _assigned[i] = null;
                        _pinned[i] = false;
                        _manuallyCleared[i] = true;
                    }
                }
            }

            _assigned[index] = itemId;
            _pinned[index] = true;
            _manuallyCleared[index] = false;
            keycap = KeycapFor(index);
            _flash[index] = 1f;
            _flashColor[index] = PotionLiquidPalette.Resolve(itemId).Primary;
            if (_collapsed) SetCollapsed(false);
            Refresh();
            return true;
        }

        /// <summary>Remove a poção/consumível de um slot específico, mantendo-o vazio até o jogador colocar outra.</summary>
        public bool ClearSlot(int index)
        {
            if (index < 0 || index >= _assigned.Length) return false;
            _assigned[index] = null;
            _pinned[index] = false;
            _manuallyCleared[index] = true;
            _flash[index] = 0.65f;
            _flashColor[index] = new Color(0.55f, 0.75f, 0.92f, 1f);
            Refresh();
            return true;
        }

        // ================== Menu de Seleção Rápida (Clique Direito) ==================
        private void BuildQuickSelectMenu()
        {
            const float menuWidth = 286f;
            const float defaultHeight = 290f;

            var go = new GameObject(QuickSelectMenuName, typeof(RectTransform));
            go.transform.SetParent(_root, false);
            _quickSelectRoot = (RectTransform)go.transform;
            if (_unifiedBottomDocked)
            {
                _quickSelectRoot.anchorMin = _quickSelectRoot.anchorMax = new Vector2(0.5f, 1f);
                _quickSelectRoot.pivot = new Vector2(0.5f, 0f);
                _quickSelectRoot.anchoredPosition = new Vector2(0f, 58f);
            }
            else
            {
                _quickSelectRoot.anchorMin = _quickSelectRoot.anchorMax = new Vector2(1f, 0f);
                _quickSelectRoot.pivot = new Vector2(1f, 0f);
                _quickSelectRoot.anchoredPosition = new Vector2(-(HudRightRailStyle.DockWidth + HudRightRailStyle.DockTabWidth + 10f), 0f);
            }
            _quickSelectRoot.sizeDelta = new Vector2(menuWidth, defaultHeight);

            var bg = HudRightRailStyle.AddImage(_quickSelectRoot, "Glass", HudRightRailStyle.GlassPanel, Color.white);
            bg.raycastTarget = true;
            HudRightRailStyle.Stretch(bg, -6f);

            var rim = HudRightRailStyle.AddImage(_quickSelectRoot, "Rim", HudRightRailStyle.RimOnly, new Color(0.32f, 0.90f, 1f, 0.85f));
            HudRightRailStyle.Stretch(rim, 0f);

            // Cabeçalho: Título + subtítulo + botão fechar
            _quickSelectTitle = HudRightRailStyle.AddText(_quickSelectRoot, "Title", _font, "SELEÇÃO RÁPIDA", 12, HudRightRailStyle.NeonCyan, TextAnchor.MiddleLeft);
            HudRightRailStyle.Place(_quickSelectTitle, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-42f, 18f));
            var titleRt = (RectTransform)_quickSelectTitle.transform;
            titleRt.offsetMin = new Vector2(12f, -26f);
            titleRt.offsetMax = new Vector2(-34f, -8f);

            _quickSelectSubtitle = HudRightRailStyle.AddText(_quickSelectRoot, "Subtitle", _font, "", 10, HudRightRailStyle.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            var subRt = (RectTransform)_quickSelectSubtitle.transform;
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.offsetMin = new Vector2(12f, -42f);
            subRt.offsetMax = new Vector2(-12f, -26f);

            var closeImg = HudRightRailStyle.AddImage(_quickSelectRoot, "CloseBtn", HudRightRailStyle.Chip, Color.white);
            closeImg.raycastTarget = true;
            HudRightRailStyle.Place(closeImg, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(22f, 20f));
            var closeBtn = closeImg.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.onClick.AddListener(CloseQuickSelectMenu);
            var closeTxt = HudRightRailStyle.AddText(closeImg.transform, "X", _font, "✕", 11, HudRightRailStyle.TextBright, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(closeTxt);

            // Área rolável das poções/consumíveis disponíveis
            var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(_quickSelectRoot, false);
            var scrollRt = (RectTransform)scrollGo.transform;
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(8f, 40f);
            scrollRt.offsetMax = new Vector2(-8f, -46f);

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            vpGo.transform.SetParent(scrollRt, false);
            var vpRt = (RectTransform)vpGo.transform;
            HudRightRailStyle.Stretch(vpRt);
            var vpImg = vpGo.GetComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0f);
            vpImg.raycastTarget = true;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpRt, false);
            _quickSelectListContent = (RectTransform)contentGo.transform;
            _quickSelectListContent.anchorMin = new Vector2(0f, 1f);
            _quickSelectListContent.anchorMax = new Vector2(1f, 1f);
            _quickSelectListContent.pivot = new Vector2(0.5f, 1f);
            _quickSelectListContent.anchoredPosition = Vector2.zero;
            _quickSelectListContent.sizeDelta = Vector2.zero;

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 5f;
            vlg.padding = new RectOffset(2, 2, 2, 2);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = _quickSelectListContent;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 28f;

            // Rodapé: botão "Remover do slot" (ou "Abrir Bolsa [I]")
            var clearImg = HudRightRailStyle.AddImage(_quickSelectRoot, "ClearSlotBtn", HudRightRailStyle.Chip, new Color(0.95f, 0.85f, 0.90f, 1f));
            clearImg.raycastTarget = true;
            var clearRt = (RectTransform)clearImg.transform;
            clearRt.anchorMin = new Vector2(0f, 0f);
            clearRt.anchorMax = new Vector2(1f, 0f);
            clearRt.pivot = new Vector2(0.5f, 0f);
            clearRt.offsetMin = new Vector2(10f, 8f);
            clearRt.offsetMax = new Vector2(-10f, 34f);
            _quickSelectClearBtn = clearImg.gameObject.AddComponent<Button>();
            _quickSelectClearBtn.targetGraphic = clearImg;
            var ccb = _quickSelectClearBtn.colors;
            ccb.highlightedColor = new Color(1f, 0.72f, 0.72f, 1f);
            ccb.pressedColor = new Color(0.85f, 0.45f, 0.48f, 1f);
            _quickSelectClearBtn.colors = ccb;
            _quickSelectClearLbl = HudRightRailStyle.AddText(clearImg.transform, "Label", _font, "", 11, new Color(1f, 0.82f, 0.62f, 1f), TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(_quickSelectClearLbl);

            _quickSelectRoot.gameObject.SetActive(false);
        }

        public void ToggleQuickSelectMenu(int slotIndex)
        {
            if (IsQuickSelectMenuOpen && _quickSelectSlotIndex == slotIndex)
                CloseQuickSelectMenu();
            else
                OpenQuickSelectMenu(slotIndex);
        }

        public void OpenQuickSelectMenu(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _assigned.Length || _quickSelectRoot == null) return;
            if (_collapsed) SetCollapsed(false, instant: true);

            _quickSelectSlotIndex = slotIndex;
            _quickSelectOpenedFrame = Time.frameCount;
            RebuildQuickSelectEntries();
            if (_unifiedBottomDocked)
            {
                float[] xs = CompactSceneVitalsAndClassBarHud.UnifiedPotionSlotCenterXs;
                float slotX = slotIndex >= 0 && slotIndex < xs.Length ? xs[slotIndex] : 0f;
                _quickSelectRoot.anchoredPosition = new Vector2(Mathf.Clamp(slotX, -220f, 220f), 58f);
            }
            _quickSelectRoot.gameObject.SetActive(true);
            _quickSelectRoot.SetAsLastSibling();
        }

        public void CloseQuickSelectMenu()
        {
            _quickSelectSlotIndex = -1;
            if (_quickSelectRoot != null && _quickSelectRoot.gameObject.activeSelf)
                _quickSelectRoot.gameObject.SetActive(false);
        }

        public bool SelectQuickPotionForSlot(int slotIndex, string itemId)
        {
            if (slotIndex < 0 || slotIndex >= _assigned.Length || string.IsNullOrEmpty(itemId)) return false;
            bool wasEmpty = string.IsNullOrEmpty(_assigned[slotIndex]);
            if (!AssignSlot(slotIndex, itemId, out _, out string keycap)) return false;

            var def = ItemCatalog.Get(itemId);
            string displayName = def != null ? LocalizationCatalog.TranslateText(def.Name) : itemId;
            string toast = wasEmpty
                ? LocalizationCatalog.T($"[{keycap}] {displayName} equipada no atalho rápido!", $"[{keycap}] {displayName} placed in quick slot!", GameSettingsManager.CurrentLanguage)
                : LocalizationCatalog.T($"[{keycap}] Trocado para {displayName}!", $"[{keycap}] Swapped to {displayName}!", GameSettingsManager.CurrentLanguage);
            _toastCallback?.Invoke(toast);
            CloseQuickSelectMenu();
            return true;
        }

        private void RebuildQuickSelectEntries()
        {
            if (_quickSelectListContent == null || _quickSelectSlotIndex < 0 || _quickSelectSlotIndex >= _assigned.Length)
                return;

            for (int i = _quickSelectListContent.childCount - 1; i >= 0; i--)
            {
                var child = _quickSelectListContent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            _quickSelectOptionItemIds.Clear();

            int slotIdx = _quickSelectSlotIndex;
            string keycap = KeycapFor(slotIdx);
            string currentId = _assigned[slotIdx];
            bool slotEmpty = string.IsNullOrEmpty(currentId);

            if (_quickSelectTitle != null)
                _quickSelectTitle.text = LocalizationCatalog.T($"SELEÇÃO RÁPIDA · SLOT [{keycap}]", $"QUICK SELECT · SLOT [{keycap}]", GameSettingsManager.CurrentLanguage);
            if (_quickSelectSubtitle != null)
            {
                _quickSelectSubtitle.text = slotEmpty
                    ? LocalizationCatalog.T("Slot vazio — clique numa poção para colocar", "Empty slot — click a potion to place it", GameSettingsManager.CurrentLanguage)
                    : LocalizationCatalog.T("Clique para trocar a poção deste atalho", "Click to swap the potion in this slot", GameSettingsManager.CurrentLanguage);
            }

            var available = HudConsumableQuickBar.ListUsableConsumables(_session);
            for (int i = 0; i < available.Count; i++)
            {
                string itemId = available[i];
                int count = HudConsumableQuickBar.CountOf(_session, itemId);
                if (count <= 0) continue;
                _quickSelectOptionItemIds.Add(itemId);
                BuildQuickSelectOptionRow(slotIdx, itemId, count, currentId);
            }

            if (_quickSelectOptionItemIds.Count == 0)
            {
                var emptyRow = new GameObject("EmptyNotice", typeof(RectTransform), typeof(LayoutElement));
                emptyRow.transform.SetParent(_quickSelectListContent, false);
                var le = emptyRow.GetComponent<LayoutElement>();
                le.preferredHeight = 56f;
                var msg = HudRightRailStyle.AddText(emptyRow.transform, "Msg", _font,
                    LocalizationCatalog.T("Nenhuma poção ou consumível na mochila.\nCompre ou encontre poções para equipar aqui.", "No potions or consumables in backpack.\nBuy or loot potions to equip here.", GameSettingsManager.CurrentLanguage),
                    11, HudRightRailStyle.TextMuted, TextAnchor.MiddleCenter, FontStyle.Normal);
                msg.horizontalOverflow = HorizontalWrapMode.Wrap;
                HudRightRailStyle.Stretch(msg, 6f);
            }

            if (_quickSelectClearBtn != null && _quickSelectClearLbl != null)
            {
                _quickSelectClearBtn.onClick.RemoveAllListeners();
                if (!slotEmpty)
                {
                    _quickSelectClearBtn.gameObject.SetActive(true);
                    _quickSelectClearLbl.text = LocalizationCatalog.T($"Remover poção do slot [{keycap}]", $"Clear slot [{keycap}]", GameSettingsManager.CurrentLanguage);
                    _quickSelectClearBtn.onClick.AddListener(() =>
                    {
                        ClearSlot(slotIdx);
                        _toastCallback?.Invoke(LocalizationCatalog.T($"Slot [{keycap}] esvaziado. Clique direito para equipar novamente.", $"Slot [{keycap}] cleared. Right-click to equip again.", GameSettingsManager.CurrentLanguage));
                        CloseQuickSelectMenu();
                    });
                }
                else
                {
                    _quickSelectClearBtn.gameObject.SetActive(true);
                    _quickSelectClearLbl.text = LocalizationCatalog.T($"Abrir Bolsa [{ShortKey(GameInputAction.Inventory, "I")}]", $"Open Bag [{ShortKey(GameInputAction.Inventory, "I")}]", GameSettingsManager.CurrentLanguage);
                    _quickSelectClearBtn.onClick.AddListener(() =>
                    {
                        CloseQuickSelectMenu();
                        OpenBag();
                    });
                }
            }

            // Altura adaptativa (até 6 opções visíveis sem cortar na tela)
            int visibleRows = Mathf.Clamp(Mathf.Max(1, _quickSelectOptionItemIds.Count), 1, 6);
            float listH = _quickSelectOptionItemIds.Count == 0 ? 64f : visibleRows * 48f + Mathf.Max(0, visibleRows - 1) * 5f + 8f;
            float menuH = Mathf.Clamp(46f + listH + 44f, 152f, 386f);
            _quickSelectRoot.sizeDelta = new Vector2(286f, menuH);
        }

        private void BuildQuickSelectOptionRow(int targetSlotIdx, string itemId, int count, string currentSlotItemId)
        {
            var def = ItemCatalog.Get(itemId);
            bool isCurrentInThisSlot = string.Equals(itemId, currentSlotItemId, StringComparison.OrdinalIgnoreCase);
            int otherSlotIndex = -1;
            for (int s = 0; s < _assigned.Length; s++)
            {
                if (s != targetSlotIdx && string.Equals(_assigned[s], itemId, StringComparison.OrdinalIgnoreCase))
                {
                    otherSlotIndex = s;
                    break;
                }
            }

            var rowBg = HudRightRailStyle.AddImage(_quickSelectListContent, "Option_" + itemId, HudRightRailStyle.SlotWell,
                isCurrentInThisSlot ? new Color(0.88f, 1f, 0.96f, 1f) : Color.white);
            rowBg.raycastTarget = true;
            var le = rowBg.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 46f;
            le.minHeight = 46f;

            var btn = rowBg.gameObject.AddComponent<Button>();
            btn.targetGraphic = rowBg;
            var cb = btn.colors;
            cb.highlightedColor = new Color(0.76f, 0.96f, 1f, 1f);
            cb.pressedColor = new Color(0.52f, 0.84f, 1f, 1f);
            btn.colors = cb;
            string capturedId = itemId;
            btn.onClick.AddListener(() => SelectQuickPotionForSlot(targetSlotIdx, capturedId));

            if (isCurrentInThisSlot)
            {
                var hi = HudRightRailStyle.AddImage(rowBg.transform, "ActiveRim", HudRightRailStyle.RimOnly, CosmicTheme.Gold);
                HudRightRailStyle.Stretch(hi, 0f);
            }

            // Ícone da poção (34x34)
            var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            icoGo.transform.SetParent(rowBg.transform, false);
            HudRightRailStyle.Place((RectTransform)icoGo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(34f, 34f));
            var ico = icoGo.GetComponent<RawImage>();
            ico.raycastTarget = false;
            string texPath = def != null ? def.GetThumbnailResourcePath() : null;
            ico.texture = string.IsNullOrEmpty(texPath) ? null : HudUiKit.LoadTexture(texPath);
            ico.enabled = ico.texture != null;

            // Nome + resumo curto do efeito
            string displayName = def != null ? LocalizationCatalog.TranslateText(def.Name) : itemId;
            var nameTxt = HudRightRailStyle.AddText(rowBg.transform, "Name", _font, displayName, 12,
                isCurrentInThisSlot ? CosmicTheme.Gold : HudRightRailStyle.TextBright, TextAnchor.MiddleLeft);
            var nrt = (RectTransform)nameTxt.transform;
            nrt.anchorMin = new Vector2(0f, 0.5f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.offsetMin = new Vector2(46f, 0f);
            nrt.offsetMax = new Vector2(-46f, -3f);

            string effectSummary = BuildShortConsumableEffectSummary(def, isCurrentInThisSlot, otherSlotIndex);
            var subTxt = HudRightRailStyle.AddText(rowBg.transform, "Sub", _font, effectSummary, 10,
                isCurrentInThisSlot ? new Color(0.55f, 0.96f, 0.78f, 1f) : HudRightRailStyle.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal);
            var srt = (RectTransform)subTxt.transform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0.5f);
            srt.offsetMin = new Vector2(46f, 3f);
            srt.offsetMax = new Vector2(-46f, 0f);

            // Quantidade (×N)
            var qtyChip = HudRightRailStyle.AddImage(rowBg.transform, "QtyChip", HudRightRailStyle.Chip, Color.white);
            HudRightRailStyle.Place(qtyChip, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(36f, 20f));
            var qtyTxt = HudRightRailStyle.AddText(qtyChip.transform, "Qty", _font, count > 99 ? "×99+" : $"×{count}", 10, Color.white, TextAnchor.MiddleCenter);
            HudRightRailStyle.Stretch(qtyTxt);
        }

        private static string BuildShortConsumableEffectSummary(ItemDefinition def, bool isCurrentInThisSlot, int otherSlotIndex)
        {
            string tag = "";
            if (isCurrentInThisSlot)
                tag = LocalizationCatalog.T("ATUAL", "EQUIPPED", GameSettingsManager.CurrentLanguage);
            else if (otherSlotIndex >= 0)
                tag = LocalizationCatalog.T($"Trocar com [{KeycapFor(otherSlotIndex)}]", $"Swap with [{KeycapFor(otherSlotIndex)}]", GameSettingsManager.CurrentLanguage);

            string stat = "";
            if (def != null)
            {
                if (def.HealHp > 0 && def.RestoreMp > 0) stat = $"+{def.HealHp} HP · +{def.RestoreMp} MP";
                else if (def.HealHp > 0) stat = $"+{def.HealHp} HP";
                else if (def.RestoreMp > 0) stat = $"+{def.RestoreMp} MP";
                else if (PotionBuffSystem.IsBuffPotion(def.Id)) stat = LocalizationCatalog.T("Buff de Combate", "Combat Buff", GameSettingsManager.CurrentLanguage);
                else if (def.Category == ItemCategory.Food) stat = LocalizationCatalog.T("Alimento · Buff", "Food · Buff", GameSettingsManager.CurrentLanguage);
                else stat = LocalizationCatalog.T("Consumível", "Consumable", GameSettingsManager.CurrentLanguage);
            }

            if (string.IsNullOrEmpty(tag)) return stat;
            return string.IsNullOrEmpty(stat) ? tag : $"{stat} · {tag}";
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
                if (!string.IsNullOrEmpty(_assigned[i]) || _manuallyCleared[i]) continue;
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
                _toastCallback?.Invoke(LocalizationCatalog.T(
                    $"Slot [{KeycapFor(index)}] vazio — clique com o botão direito para colocar uma poção.",
                    $"Slot [{KeycapFor(index)}] empty — right-click to place a potion.",
                    GameSettingsManager.CurrentLanguage));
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
            CloseQuickSelectMenu();
            var host = _hostFactory?.Invoke();
            if (host != null)
            {
                GameplayShortcutRouter.TryInvokeSafe(host, GameInputAction.Inventory);
                return;
            }
            var modal = FindFirstObjectByType<SplitCharacterModalPanel>(FindObjectsInactive.Include);
            if (modal != null)
                modal.Toggle(CharacterModalTab.Inventory);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (!_unifiedBottomDocked)
            {
                float target = _collapsed ? 1f : 0f;
                if (!Mathf.Approximately(_slide01, target))
                {
                    _slide01 = Mathf.MoveTowards(_slide01, target, dt / SlideSeconds);
                    ApplySlide();
                }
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

            if (IsQuickSelectMenuOpen)
            {
                var kbQuick = Keyboard.current;
                if (kbQuick != null && kbQuick.escapeKey.wasPressedThisFrame)
                {
                    CloseQuickSelectMenu();
                }
                else if (Time.frameCount > _quickSelectOpenedFrame && Mouse.current != null &&
                    (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame))
                {
                    Vector2 mp = Mouse.current.position.ReadValue();
                    var canvas = _root != null ? _root.GetComponentInParent<Canvas>() : null;
                    Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                    bool inMenu = _quickSelectRoot != null && RectTransformUtility.RectangleContainsScreenPoint(_quickSelectRoot, mp, cam);
                    bool inDock = _panel != null && RectTransformUtility.RectangleContainsScreenPoint(_panel, mp, cam);
                    if (!inMenu && !inDock)
                        CloseQuickSelectMenu();
                }
            }

            // Bloqueado apenas por modais duros / swallow de clique (ex.: menu de contexto de item, Configurações),
            // rebind ou campo de texto — menus moles (loja/inventário) seguem MenuWorldRules / NO_PAUSE_MENUS.
            if (_session == null || Time.timeScale <= 0f || HudShortcutsMenu.IsAnyBlockingInput
                || UIInputBlocker.AreGameplayKeysBlocked
                || GameInputBindings.IsListening || GameInputBindings.IsTextInputFocused()) return;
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
            if (_slots.Length > 4 && kb[Key.F4].wasPressedThisFrame)
            {
                HudConsumableQuickBar.MarkInputConsumedThisFrame();
                TryUse(4);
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
