using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Coluna vertical de 4 atalhos de consumíveis (poções, elixires) na borda direita,
    /// abaixo do cartão de missões. Moldura loot_slot (mesma do skill bar / OrnateUiFrames).
    /// Teclas padrão: R (Poção — action name "Potion"), T, G, V (sem conflito com 1–4, WASD, Q/E, F, C/I, F5, Shift, Espaço).
    /// </summary>
    public sealed class HudConsumableQuickBar : MonoBehaviour
    {
        public const int SlotCount = 4;
        public const float SlotSize = HudUiKit.ActionSlotSize;
        public const float SlotGap = 8f;
        public const float RightMargin = 16f;
        public const float BottomMargin = 20f;
        public const float DpsClearance = 174f;
        public const float ColumnWidth = SlotSize;
        public const float ColumnHeight = SlotCount * SlotSize + (SlotCount - 1) * SlotGap;

        /// <summary>Nomes de ação do serviço de rebind (feat/rebind). Só "Potion" existe lá hoje.</summary>
        public const string ActionPotion = "Potion";
        public const string ActionConsumable2 = "Consumable2";
        public const string ActionConsumable3 = "Consumable3";
        public const string ActionConsumable4 = "Consumable4";

        public static readonly string[] DefaultKeycaps = { "R", "T", "G", "V" };
        public static readonly Key[] DefaultKeys = { Key.R, Key.T, Key.G, Key.V };

        public const float UseCooldownSeconds = 1.25f;

        private static int _consumedFrame = -1;

        private Font _font;
        private RectTransform _rt;
        private GameSession _session;
        private Func<CombatUnitState> _getHero;
        private readonly string[] _assigned = new string[SlotCount];
        private readonly bool[] _pinned = new bool[SlotCount];
        private int _nextPinReplaceSlot;
        private readonly float[] _cooldown = new float[SlotCount];
        private readonly SlotUi[] _slots = new SlotUi[SlotCount];

        private sealed class SlotUi
        {
            public GameObject Root;
            public RawImage Icon;
            public Image CdFill;
            public Text Count;
            public Text Keycap;
            public GameObject EmptyMark;
        }

        public RectTransform Rect => _rt;
        public static bool DidConsumeInputThisFrame => _consumedFrame == Time.frameCount;
        public static void MarkInputConsumedThisFrame() => _consumedFrame = Time.frameCount;

        public string ItemIdAt(int index)
        {
            if (index < 0 || index >= SlotCount) return null;
            return _assigned[index];
        }

        public static HudConsumableQuickBar Build(Transform canvasRoot, Font font)
        {
            var go = new GameObject("HudConsumableQuickBar", typeof(RectTransform), typeof(HudConsumableQuickBar));
            go.transform.SetParent(canvasRoot, false);
            var bar = go.GetComponent<HudConsumableQuickBar>();
            bar.Initialize(font);
            return bar;
        }

        public void Initialize(Font font)
        {
            _font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _rt = (RectTransform)transform;
            _rt.anchorMin = _rt.anchorMax = _rt.pivot = new Vector2(1f, 0f);
            _rt.sizeDelta = new Vector2(ColumnWidth, ColumnHeight);
            ApplyRightInset(dpsVisible: false);

            for (int i = 0; i < SlotCount; i++)
            {
                int index = i;
                float y = (SlotCount - 1 - i) * (SlotSize + SlotGap);
                var slotGo = HudUiKit.CreateFramedRect(transform, $"ConsumableSlot_{i + 1}",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, y), new Vector2(SlotSize, SlotSize), HudUiKit.TexLootSlotCommon);

                var hit = slotGo.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                hit.raycastTarget = true;
                var btn = slotGo.AddComponent<Button>();
                btn.targetGraphic = hit;
                btn.onClick.AddListener(() => TryUse(index));

                var iconHost = HudUiKit.CreateInsetHost(slotGo.transform, "IconHost", HudUiKit.InsetLootSlot);
                var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icoGo.transform.SetParent(iconHost, false);
                var irt = (RectTransform)icoGo.transform;
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = irt.offsetMax = Vector2.zero;
                var ico = icoGo.GetComponent<RawImage>();
                ico.raycastTarget = false;

                var cdGo = new GameObject("CdFill", typeof(RectTransform), typeof(Image));
                cdGo.transform.SetParent(iconHost, false);
                var cdrt = (RectTransform)cdGo.transform;
                cdrt.anchorMin = Vector2.zero;
                cdrt.anchorMax = Vector2.one;
                cdrt.offsetMin = cdrt.offsetMax = Vector2.zero;
                var cd = cdGo.GetComponent<Image>();
                cd.sprite = HudUiKit.WhiteSprite;
                cd.type = Image.Type.Filled;
                cd.fillMethod = Image.FillMethod.Radial360;
                cd.fillOrigin = (int)Image.Origin360.Top;
                cd.fillClockwise = false;
                cd.color = new Color(0.02f, 0.03f, 0.07f, 0.72f);
                cd.fillAmount = 0f;
                cd.raycastTarget = false;

                var empty = CreateLabel(iconHost, "Empty", "—", 16, FontStyle.Bold,
                    new Color(0.55f, 0.60f, 0.68f, 0.85f), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                // Tecla e pilha DENTRO do poço do ícone — a moldura loot_slot é opaca nos cantos
                // e engolia a tecla/contagem quando elas ficavam no canto externo.
                var keyChip = AddBadgeChip(iconHost, "KeyChip", new Vector2(0f, 1f), new Vector2(1f, -1f), new Vector2(13f, 12f));
                var key = CreateLabel(keyChip.transform, "Key", KeycapLabel(i), 10, FontStyle.Bold,
                    new Color(1f, 0.92f, 0.55f), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var countChip = AddBadgeChip(iconHost, "CountChip", new Vector2(1f, 0f), new Vector2(-1f, 1f), new Vector2(16f, 12f));
                var count = CreateLabel(countChip.transform, "Count", "", 10, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                _slots[i] = new SlotUi
                {
                    Root = slotGo, Icon = ico, CdFill = cd, Count = count, Keycap = key, EmptyMark = empty.gameObject
                };
            }
        }

        public void Bind(GameSession session, Func<CombatUnitState> getHero)
        {
            _session = session;
            _getHero = getHero;
            Refresh();
        }

        public void AssignSlot(int index, string itemId)
        {
            if (index < 0 || index >= SlotCount) return;
            if (!string.IsNullOrEmpty(itemId) && !IsUsableConsumable(itemId)) return;
            _assigned[index] = string.IsNullOrEmpty(itemId) ? null : itemId;
            _pinned[index] = !string.IsNullOrEmpty(itemId);
            // evite o mesmo item em dois slots
            for (int i = 0; i < SlotCount; i++)
            {
                if (i != index && _assigned[i] == _assigned[index])
                {
                    _assigned[i] = null;
                    _pinned[i] = false;
                }
            }
            Refresh();
        }

        public bool AssignToQuickUse(string itemId, out int assignedSlot, out string keycap)
        {
            assignedSlot = -1;
            keycap = "";
            if (string.IsNullOrEmpty(itemId) || !IsUsableConsumable(itemId)) return false;

            for (int i = 0; i < SlotCount; i++)
            {
                if (string.Equals(_assigned[i], itemId, StringComparison.OrdinalIgnoreCase))
                {
                    _pinned[i] = true;
                    assignedSlot = i;
                    keycap = KeycapLabel(i);
                    Refresh();
                    return true;
                }
            }

            int target = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (string.IsNullOrEmpty(_assigned[i])) { target = i; break; }
            }
            if (target < 0)
            {
                for (int i = 0; i < SlotCount; i++)
                {
                    if (!_pinned[i]) { target = i; break; }
                }
            }
            if (target < 0)
            {
                target = _nextPinReplaceSlot % SlotCount;
                _nextPinReplaceSlot = (target + 1) % SlotCount;
            }

            AssignSlot(target, itemId);
            assignedSlot = target;
            keycap = KeycapLabel(target);
            return true;
        }

        public void ApplyRightInset(bool dpsVisible)
        {
            if (_rt == null) return;
            float inset = HudSafeArea.RightInset;
            // Se a barra lateral cobrir a coluna, recua com o mesmo inset do minimapa.
            // Se ainda assim não houver folga (tela estreita + sidebar), esconde.
            float canvasW = HudUiKit.CanvasWidth(_rt);
            // Com inset, a âncora direita recua junto com o minimapa. Só esconde se não houver folga.
            bool hide = inset > 0f && canvasW - inset < ColumnWidth + RightMargin + 8f;
            gameObject.SetActive(!hide);
            float bottom = dpsVisible ? DpsClearance : BottomMargin;
            _rt.anchoredPosition = new Vector2(-RightMargin - inset, bottom);
        }

        public void Refresh()
        {
            AutoFill();
            for (int i = 0; i < SlotCount; i++)
                BindSlot(i);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_cooldown[i] > 0f)
                {
                    _cooldown[i] = Mathf.Max(0f, _cooldown[i] - dt);
                    if (_slots[i] != null && _slots[i].CdFill != null)
                        _slots[i].CdFill.fillAmount = _cooldown[i] / UseCooldownSeconds;
                }
            }

            if (DidConsumeInputThisFrame) return;
            if (_session == null) return;

            if (DesktopInputRouter.WasUsePotionPressed())
            {
                TryUse(0);
                return;
            }
            if (DesktopInputRouter.WasUseManaPotionPressed())
            {
                if (!string.IsNullOrEmpty(_assigned[1]))
                {
                    TryUse(1);
                    return;
                }
                for (int i = 0; i < SlotCount; i++)
                {
                    if (!string.IsNullOrEmpty(_assigned[i]) && VitalCrystalHintRules.IsManaCrystalItem(_assigned[i]))
                    {
                        TryUse(i);
                        return;
                    }
                }
                var hero = _getHero != null ? _getHero() : (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null);
                if (hero != null &&
                    (ConsumableAndFoodRules.UseMedicalItem("pot_mana", hero, _session.MedicalBackpack, _session.Inventory, false, out _)
                     || ConsumableAndFoodRules.UseMedicalItem("pot_mana_rare", hero, _session.MedicalBackpack, _session.Inventory, false, out _)))
                {
                    _session.NotifyWorldPotionUsed(1);
                    _consumedFrame = Time.frameCount;
                    PotionLiquidAuraController.PlayPotionDrinkSfxOncePerFrame();
                    Refresh();
                }
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            for (int i = 2; i < SlotCount; i++)
            {
                if (KeyPressed(kb, DefaultKeys[i]))
                    TryUse(i);
            }
        }

        public bool TryUse(int index)
        {
            if (index < 0 || index >= SlotCount) return false;
            if (_cooldown[index] > 0.05f) return false;
            string id = _assigned[index];
            if (string.IsNullOrEmpty(id) || _session == null) return false;
            var hero = _getHero != null ? _getHero() : (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null);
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

            _consumedFrame = Time.frameCount;
            if (ok)
            {
                _cooldown[index] = UseCooldownSeconds;
                PotionLiquidAuraController.PlayPotionDrinkSfxOncePerFrame();
                Refresh();
            }
            return ok;
        }

        private void AutoFill()
        {
            if (_session == null) return;
            var available = ListUsableConsumables(_session);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < SlotCount; i++)
            {
                if (string.IsNullOrEmpty(_assigned[i])) continue;
                if (!IsUsableConsumable(_assigned[i]) || CountOf(_session, _assigned[i]) <= 0)
                {
                    _assigned[i] = null;
                    _pinned[i] = false;
                }
                else
                {
                    used.Add(_assigned[i]);
                }
            }
            for (int i = 0; i < SlotCount; i++)
            {
                if (!string.IsNullOrEmpty(_assigned[i])) continue;
                for (int a = 0; a < available.Count; a++)
                {
                    if (used.Contains(available[a])) continue;
                    _assigned[i] = available[a];
                    used.Add(available[a]);
                    break;
                }
            }
        }

        private void BindSlot(int i)
        {
            var ui = _slots[i];
            if (ui == null) return;
            string id = _assigned[i];
            int count = string.IsNullOrEmpty(id) ? 0 : CountOf(_session, id);
            bool empty = count <= 0 || string.IsNullOrEmpty(id);
            if (ui.EmptyMark != null) ui.EmptyMark.SetActive(empty);
            if (ui.Icon != null)
            {
                ui.Icon.enabled = !empty;
                if (!empty)
                {
                    var def = ItemCatalog.Get(id);
                    string path = def != null ? def.GetThumbnailResourcePath() : null;
                    ui.Icon.texture = string.IsNullOrEmpty(path) ? null : HudUiKit.LoadTexture(path);
                    ui.Icon.color = Color.white;
                }
            }
            if (ui.Count != null)
            {
                ui.Count.text = empty || count <= 0 ? "" : count.ToString();
                if (ui.Count.transform.parent != null)
                    ui.Count.transform.parent.gameObject.SetActive(!empty && count > 0);
            }
            if (ui.Keycap != null)
                ui.Keycap.text = KeycapLabel(i);
            if (ui.CdFill != null)
                ui.CdFill.fillAmount = _cooldown[i] / UseCooldownSeconds;
        }

        public static List<string> ListUsableConsumables(GameSession session)
        {
            var ids = new List<string>();
            if (session == null) return ids;
            // Poção de Vida primeiro (atalho R), depois mana, depois o restante.
            AppendUnique(ids, "pot_heal", session);
            AppendUnique(ids, "pot_mana", session);
            CollectFrom(session.MedicalBackpack, ids, session);
            if (session.Inventory != null && session.Inventory.Stacks != null)
            {
                for (int i = 0; i < session.Inventory.Stacks.Count; i++)
                {
                    var s = session.Inventory.Stacks[i];
                    if (s == null || s.Quantity <= 0) continue;
                    AppendUnique(ids, s.ItemId, session);
                }
            }
            return ids;
        }

        private static void CollectFrom(MedicalBackpackState pack, List<string> ids, GameSession session)
        {
            if (pack == null || pack.StoredItems == null) return;
            for (int i = 0; i < pack.StoredItems.Count; i++)
            {
                var s = pack.StoredItems[i];
                if (s == null || s.Quantity <= 0) continue;
                AppendUnique(ids, s.ItemId, session);
            }
        }

        private static void AppendUnique(List<string> ids, string itemId, GameSession session)
        {
            if (string.IsNullOrEmpty(itemId) || !IsUsableConsumable(itemId)) return;
            if (CountOf(session, itemId) <= 0) return;
            for (int i = 0; i < ids.Count; i++)
                if (string.Equals(ids[i], itemId, StringComparison.OrdinalIgnoreCase)) return;
            ids.Add(itemId);
        }

        public static bool IsUsableConsumable(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            var def = ItemCatalog.Get(itemId);
            if (def == null || !def.CanAssignToQuickUse) return false;
            if (PotionBuffSystem.IsBuffPotion(itemId)) return true;
            // Apenas suprimentos médicos/poções e comidas de buff entram no dock rápido (R/T/G/V);
            // itens de fazenda/nave (ração, adubo, célula de dobra) e poções utilitárias (Poção do Esquecimento) não entram no Uso Rápido.
            return def.IsMedicalSupply || def.Category == ItemCategory.Food;
        }

        public static int CountOf(GameSession session, string itemId)
        {
            if (session == null || string.IsNullOrEmpty(itemId)) return 0;
            int n = 0;
            if (session.Inventory != null) n += session.Inventory.GetCount(itemId);
            if (session.MedicalBackpack != null) n += session.MedicalBackpack.GetItemCount(itemId);
            return n;
        }

        public static string KeycapLabel(int index)
        {
            if (index == 0)
            {
                // Preferir o rótulo do roteador (R no teclado; LT/↓ no gamepad). Sem glifo, a tecla real do InputBindingMap (ação Potion), não o literal DefaultKeycaps.
                string glyph = DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.UsePotion);
                if (!string.IsNullOrEmpty(glyph))
                {
                    glyph = glyph.Replace("[", "").Replace("]", "").Trim();
                    if (glyph.Length > 0 && glyph.Length <= 6) return glyph.Split('/')[0].Trim();
                }
                string pk = PlanetDiscover.Presentation.Input.GameInputBindings.KeycapOf(PlanetDiscover.Presentation.Input.GameInputAction.Potion);
                if (!string.IsNullOrEmpty(pk)) return pk;
            }
            if (index == 1)
            {
                string mk = PlanetDiscover.Presentation.Input.GameInputBindings.KeycapOf(PlanetDiscover.Presentation.Input.GameInputAction.ManaPotion);
                if (!string.IsNullOrEmpty(mk)) return mk;
            }
            if (index >= 0 && index < DefaultKeycaps.Length) return DefaultKeycaps[index];
            return (index + 1).ToString();
        }

        private static bool KeyPressed(Keyboard kb, Key key)
        {
            try
            {
                var ctrl = kb[key];
                return ctrl != null && ctrl.wasPressedThisFrame;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        private static Image AddBadgeChip(Transform parent, string name, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = new Color(0.02f, 0.03f, 0.07f, 0.78f);
            img.raycastTarget = false;
            return img;
        }

        private Text CreateLabel(Transform parent, string name, string text, int size, FontStyle style, Color col,
            TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }
    }
}
