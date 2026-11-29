using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Cores de raridade iguais às do modal do baú / inventário, mais XP (laranja) e moedas (verde).
    /// </summary>
    public static class LootFeedPalette
    {
        public static readonly Color RowBackground = new Color(0.05f, 0.06f, 0.09f, 0.82f);
        public static readonly Color AmountMuted = new Color(0.88f, 0.90f, 0.94f, 0.96f);
        public static readonly Color Experience = new Color(1.00f, 0.62f, 0.18f, 1f);
        public static readonly Color Sovereigns = new Color(0.38f, 0.92f, 0.46f, 1f);
        public static readonly Color CrystalDust = new Color(0.45f, 0.86f, 1.00f, 1f);
        public static readonly Color NormalName = new Color(0.84f, 0.90f, 0.96f, 1f);

        public static Color ForRarity(EquipmentRarityTier tier)
        {
            return tier switch
            {
                EquipmentRarityTier.Unique         => new Color(1.00f, 0.82f, 0.22f, 1f),
                EquipmentRarityTier.UltraLegendary => new Color(1.00f, 0.56f, 0.24f, 1f),
                EquipmentRarityTier.Legendary      => new Color(0.98f, 0.76f, 0.28f, 1f),
                EquipmentRarityTier.Epic           => new Color(0.78f, 0.46f, 1.00f, 1f),
                EquipmentRarityTier.Rare           => new Color(0.32f, 0.78f, 1.00f, 1f),
                _                                  => NormalName
            };
        }
    }

    /// <summary>
    /// Feed vertical de loot (estilo Ravendawn) em UI Toolkit, com pool de linhas e tempo unscaled.
    /// Cada linha usa a moldura <c>input_login_field_bar</c>; cada miniatura, um <c>loot_slot_tier*</c> com glow de raridade.
    /// </summary>
    public sealed class LootFeedOverlay : MonoBehaviour
    {
        private const int PoolSize = 12;
        private const float SlideLerpSpeed = 14f;
        private const float PulseDuration = 0.22f;

        private static LootFeedOverlay _instance;
        private static readonly List<LootFeedEntry> Scratch = new List<LootFeedEntry>(16);

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _stack;
        private readonly LootFeedModel _model = new LootFeedModel();
        private readonly RowView[] _pool = new RowView[PoolSize];
        private bool _built;

        public LootFeedModel Model => _model;
        public static LootFeedOverlay Instance => _instance;
        public static bool IsReady => _instance != null && _instance._built;

        private sealed class RowView
        {
            public VisualElement Root;
            public VisualElement Slot;
            public VisualElement Glow;
            public VisualElement Icon;
            public Label Fallback;
            public Label Name;
            public Label Amount;
            public LootFeedEntry Bound;
            public float DisplayY;
            public float PulseT;
            public bool InUse;
        }

        public static LootFeedOverlay Ensure()
        {
            if (_instance != null)
            {
                _instance.EnsureBuilt();
                return _instance;
            }

            var existing = FindFirstObjectByType<LootFeedOverlay>();
            if (existing != null)
            {
                _instance = existing;
                existing.EnsureBuilt();
                return existing;
            }

            var go = new GameObject("LootFeedOverlay");
            _instance = go.AddComponent<LootFeedOverlay>();
            _instance.EnsureBuilt();
            return _instance;
        }

        public static void ResetForTests()
        {
            if (_instance == null) return;
            _instance._model.Clear();
            if (_instance._built) _instance.RecycleAllRows();
        }

        public static void Present(IList<LootFeedEntry> entries)
        {
            var ov = Ensure();
            bool wasEmpty = ov._model.Count == 0;
            ov._model.Push(entries);
            ov.ReconcileRows(snap: wasEmpty);
        }

        public static void PresentKill(IList<RolledDropResult> drops, int xp, int gold, int crystalDust = 0)
        {
            Scratch.Clear();
            LootFeedFactory.CollectKillRewards(Scratch, drops, xp, gold, crystalDust);
            Present(Scratch);
            Scratch.Clear();
        }

        public static void PresentChest(TreasureChestOpenResult result)
        {
            Scratch.Clear();
            LootFeedFactory.CollectChestRewards(Scratch, result);
            Present(Scratch);
            Scratch.Clear();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (!_built) return;
            int before = _model.Count;
            _model.Tick(Time.unscaledDeltaTime);
            if (_model.Count != before)
                ReconcileRows(snap: false);
            ApplyPositions(Time.unscaledDeltaTime, snap: false);
        }

        private void EnsureBuilt()
        {
            if (_built) return;

            _document = GetComponent<UIDocument>();
            if (_document == null) _document = gameObject.AddComponent<UIDocument>();
            if (_document.panelSettings == null)
            {
                var ps = ScriptableObject.CreateInstance<PanelSettings>();
                var theme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (theme != null) ps.themeStyleSheet = theme;
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                // Acima do HUD (10–100), abaixo dos modais exclusivos (200), para não cobrir o baú.
                ps.sortingOrder = 150;
                _document.panelSettings = ps;
            }

            _root = _document.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.top = 0;
            _root.style.right = 0;
            _root.style.bottom = 0;
            var common = Resources.Load<StyleSheet>("UI/CommonPanels");
            if (common != null && !_root.styleSheets.Contains(common))
                _root.styleSheets.Add(common);
            var design = Resources.Load<StyleSheet>("UI/PlanetDiscoverDesignSystem");
            if (design != null && !_root.styleSheets.Contains(design))
                _root.styleSheets.Add(design);

            var place = LootFeedLayout.Compute(1920f, 1080f);
            _stack = new VisualElement { name = "loot_feed_stack", pickingMode = PickingMode.Ignore };
            _stack.style.position = Position.Absolute;
            _stack.style.left = place.Left;
            _stack.style.bottom = place.Bottom;
            _stack.style.width = place.Width;
            _stack.style.height = place.Height;
            _stack.style.overflow = Overflow.Visible;
            _root.Add(_stack);

            for (int i = 0; i < PoolSize; i++)
                _pool[i] = CreateRow(i);

            _built = true;
        }

        private RowView CreateRow(int index)
        {
            var root = new VisualElement { name = "loot_feed_row_" + index, pickingMode = PickingMode.Ignore };
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.flexDirection = FlexDirection.Row;
            root.style.alignItems = Align.Center;
            root.style.display = DisplayStyle.None;
            OrnateUiFrames.ApplySlimRowFrame(root);
            _stack.Add(root);

            var slot = new VisualElement { name = "slot", pickingMode = PickingMode.Ignore };
            slot.style.position = Position.Relative;
            slot.style.width = OrnateUiFrames.ItemSlotSize;
            slot.style.height = OrnateUiFrames.ItemSlotSize;
            slot.style.flexShrink = 0;
            slot.style.marginRight = 8;
            slot.style.overflow = Overflow.Hidden;
            root.Add(slot);

            var glow = new VisualElement { name = "glow", pickingMode = PickingMode.Ignore };
            glow.style.position = Position.Absolute;
            glow.style.left = OrnateUiFrames.ItemSlotGlowInset;
            glow.style.right = OrnateUiFrames.ItemSlotGlowInset;
            glow.style.top = OrnateUiFrames.ItemSlotGlowInset;
            glow.style.bottom = OrnateUiFrames.ItemSlotGlowInset;
            glow.style.borderTopWidth = 1;
            glow.style.borderBottomWidth = 1;
            glow.style.borderLeftWidth = 1;
            glow.style.borderRightWidth = 1;
            glow.style.borderTopLeftRadius = 2;
            glow.style.borderTopRightRadius = 2;
            glow.style.borderBottomLeftRadius = 2;
            glow.style.borderBottomRightRadius = 2;
            slot.Add(glow);

            var icon = new VisualElement { name = "icon", pickingMode = PickingMode.Ignore };
            icon.AddToClassList("pd-loot-feed-icon");
            icon.style.position = Position.Absolute;
            icon.style.left = OrnateUiFrames.ItemSlotIconInset;
            icon.style.right = OrnateUiFrames.ItemSlotIconInset;
            icon.style.top = OrnateUiFrames.ItemSlotIconInset;
            icon.style.bottom = OrnateUiFrames.ItemSlotIconInset;
            icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            icon.style.backgroundColor = Color.clear;
            slot.Add(icon);

            var fallback = new Label { name = "fallback", pickingMode = PickingMode.Ignore, text = "" };
            fallback.style.position = Position.Absolute;
            fallback.style.left = 0;
            fallback.style.right = 0;
            fallback.style.top = 0;
            fallback.style.bottom = 0;
            fallback.style.fontSize = 10;
            fallback.style.unityFontStyleAndWeight = FontStyle.Bold;
            fallback.style.unityTextAlign = TextAnchor.MiddleCenter;
            fallback.style.display = DisplayStyle.None;
            slot.Add(fallback);

            var name = new Label { name = "name", pickingMode = PickingMode.Ignore };
            name.style.flexGrow = 1;
            name.style.flexShrink = 1;
            name.style.fontSize = 15;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            name.style.unityTextAlign = TextAnchor.MiddleLeft;
            root.Add(name);

            var amount = new Label { name = "amount", pickingMode = PickingMode.Ignore };
            amount.style.flexShrink = 0;
            amount.style.marginLeft = 8;
            amount.style.fontSize = 15;
            amount.style.unityFontStyleAndWeight = FontStyle.Bold;
            amount.style.unityTextAlign = TextAnchor.MiddleRight;
            root.Add(amount);

            return new RowView
            {
                Root = root,
                Slot = slot,
                Glow = glow,
                Icon = icon,
                Fallback = fallback,
                Name = name,
                Amount = amount,
                DisplayY = 0f,
                InUse = false
            };
        }

        private void ReconcileRows(bool snap)
        {
            if (!_built) return;
            float step = LootFeedLayout.RowHeight + LootFeedLayout.RowGap;
            int n = _model.Count;

            for (int p = 0; p < PoolSize; p++)
            {
                var view = _pool[p];
                if (!view.InUse) continue;
                if (!ContainsModel(view.Bound))
                    RecycleView(view);
            }

            for (int i = 0; i < n; i++)
            {
                var entry = _model[i];
                var view = FindBound(entry);
                if (view == null)
                {
                    view = Rent();
                    if (view == null) continue;
                    Bind(view, entry);
                    view.DisplayY = TargetY(i, n, step);
                    if (!snap) view.DisplayY -= step * 0.35f;
                }
                else if (entry.WantsPulse)
                {
                    view.Amount.text = entry.FormatAmount();
                    view.PulseT = PulseDuration;
                    entry.WantsPulse = false;
                }
            }

            if (snap) ApplyPositions(0f, true);
        }

        private bool ContainsModel(LootFeedEntry entry)
        {
            if (entry == null) return false;
            for (int i = 0; i < _model.Count; i++)
                if (ReferenceEquals(_model[i], entry)) return true;
            return false;
        }

        private RowView FindBound(LootFeedEntry entry)
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var v = _pool[i];
                if (v.InUse && ReferenceEquals(v.Bound, entry)) return v;
            }
            return null;
        }

        private void ApplyPositions(float dt, bool snap)
        {
            if (!_built) return;
            float step = LootFeedLayout.RowHeight + LootFeedLayout.RowGap;
            int n = _model.Count;
            float t = snap ? 1f : 1f - Mathf.Exp(-SlideLerpSpeed * Mathf.Max(0f, dt));

            for (int i = 0; i < n; i++)
            {
                var entry = _model[i];
                var view = FindBound(entry);
                if (view == null) continue;

                float target = TargetY(i, n, step);
                view.DisplayY = snap ? target : Mathf.Lerp(view.DisplayY, target, t);

                float alpha = entry.IsFading ? Mathf.Clamp01(1f - entry.Fade01) : 1f;
                float slide = entry.IsFading ? LootFeedLayout.SlidePixels * entry.Fade01 : 0f;

                float scale = 1f;
                if (view.PulseT > 0f)
                {
                    view.PulseT -= dt;
                    if (view.PulseT < 0f) view.PulseT = 0f;
                    float p = 1f - (view.PulseT / PulseDuration);
                    scale = p < 0.45f
                        ? Mathf.Lerp(1f, 1.08f, p / 0.45f)
                        : Mathf.Lerp(1.08f, 1f, (p - 0.45f) / 0.55f);
                }

                var root = view.Root;
                root.style.display = DisplayStyle.Flex;
                root.style.bottom = view.DisplayY;
                root.style.left = slide;
                root.style.opacity = alpha;
                root.style.scale = new Scale(new Vector3(scale, scale, 1f));
            }
        }

        private static float TargetY(int indexFromTop, int count, float step)
        {
            int fromBottom = count - 1 - indexFromTop;
            return fromBottom * step;
        }

        private void Bind(RowView view, LootFeedEntry entry)
        {
            view.Bound = entry;
            view.InUse = true;
            view.PulseT = 0f;
            view.Root.style.display = DisplayStyle.Flex;
            view.Root.style.opacity = 1f;
            view.Root.style.left = 0;
            view.Root.style.scale = new Scale(Vector3.one);

            Color accent = AccentOf(entry);
            EquipmentRarityTier slotTier = entry.Kind == LootFeedEntryKind.Item
                ? entry.Rarity
                : EquipmentRarityTier.Normal;
            OrnateUiFrames.ApplyItemSlotFrame(view.Slot, view.Glow, slotTier, accent);

            var tex = LoadIcon(entry);
            if (tex != null)
            {
                view.Icon.style.backgroundImage = new StyleBackground(tex);
                view.Icon.style.backgroundColor = Color.clear;
                view.Fallback.style.display = DisplayStyle.None;
                view.Fallback.text = "";
            }
            else
            {
                view.Icon.style.backgroundImage = StyleKeyword.None;
                view.Icon.style.backgroundColor = Color.clear;
                bool placeholder = entry.Kind == LootFeedEntryKind.Experience;
                view.Fallback.style.display = placeholder ? DisplayStyle.Flex : DisplayStyle.None;
                view.Fallback.text = placeholder ? "XP" : "";
                view.Fallback.style.color = accent;
            }

            if (entry.Kind == LootFeedEntryKind.Item)
            {
                view.Name.text = entry.DisplayName ?? "";
                view.Name.style.color = accent;
                view.Name.style.display = DisplayStyle.Flex;
                view.Amount.style.flexGrow = 0;
                view.Amount.text = entry.FormatAmount();
                view.Amount.style.color = LootFeedPalette.AmountMuted;
            }
            else
            {
                view.Name.text = "";
                view.Name.style.display = DisplayStyle.None;
                view.Amount.style.flexGrow = 1;
                view.Amount.text = entry.FormatAmount();
                view.Amount.style.color = accent;
            }
        }

        private static Color AccentOf(LootFeedEntry entry)
        {
            if (entry.Kind == LootFeedEntryKind.Experience) return LootFeedPalette.Experience;
            if (entry.Kind == LootFeedEntryKind.Currency)
                return entry.Key == LootFeedKeys.CrystalDust ? LootFeedPalette.CrystalDust : LootFeedPalette.Sovereigns;
            return LootFeedPalette.ForRarity(entry.Rarity);
        }

        private Texture2D LoadIcon(LootFeedEntry entry)
        {
            if (entry == null) return null;
            string path = entry.IconResourcePath;
            if (entry.Kind == LootFeedEntryKind.Experience || path == LootFeedKeys.ExperienceIconPath)
                return OrnateUiFrames.Load(OrnateUiFrames.ExperienceIconResourcePath);
            if (string.IsNullOrEmpty(path)) return null;
            return Resources.Load<Texture2D>(path);
        }

        private RowView Rent()
        {
            for (int i = 0; i < PoolSize; i++)
                if (!_pool[i].InUse) return _pool[i];
            return null;
        }

        private void RecycleView(RowView view)
        {
            view.Bound = null;
            view.InUse = false;
            view.PulseT = 0f;
            view.Root.style.display = DisplayStyle.None;
            view.Root.style.opacity = 1f;
            view.Root.style.left = 0;
            view.Root.style.scale = new Scale(Vector3.one);
            view.Name.style.display = DisplayStyle.Flex;
            view.Amount.style.flexGrow = 0;
            view.Icon.style.backgroundImage = StyleKeyword.None;
            view.Fallback.style.display = DisplayStyle.None;
            view.Fallback.text = "";
        }

        private void RecycleAllRows()
        {
            for (int i = 0; i < PoolSize; i++)
                if (_pool[i] != null) RecycleView(_pool[i]);
        }

    }
}
