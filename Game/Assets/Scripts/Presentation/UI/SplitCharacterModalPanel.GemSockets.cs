using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// ENGASTE DE GEMAS (aba Equipamentos + detalhes do item):
    /// - Cada linha de equipamento mostra os encaixes do item (vazio ◇ / gema / 🔒 Nv.X); clique abre o engaste.
    /// - Janela de engaste: encaixes do item → gemas da bolsa → prévia de atributos (+/-) → CONFIRMAR.
    /// - Remover devolve a gema à bolsa; trocar devolve a anterior. Regras em GemSocketRules (Core).
    /// - Teclado: ←/→ encaixe · ↑/↓ gema · Enter confirma · Delete remove · 1..5 escolhe encaixe · Esc fecha.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private static readonly Color GemPanelSolidBg = new Color(0.031f, 0.043f, 0.094f, 1f);
        private static readonly Color GemCardSolidBg = new Color(0.047f, 0.066f, 0.140f, 1f);
        private static readonly Color GemCardHoverBg = new Color(0.070f, 0.100f, 0.200f, 1f);
        private static readonly Color GemStatusSolidBg = new Color(0.020f, 0.030f, 0.070f, 1f);

        private VisualElement _gemOverlayBackdrop;
        private VisualElement _gemOverlayPanel;
        private EquipmentSlot _gemOverlaySlot = EquipmentSlot.None;
        private int _gemOverlaySocket;
        private string _gemOverlayGemId;
        private string _gemOverlayStatusText;
        private bool _gemOverlayStatusIsError;
        private float _gemOverlayLastGemClickTime;
        private string _gemOverlayLastGemClickId;

        public bool IsGemSocketOverlayOpen => _gemOverlayBackdrop != null && _gemOverlayBackdrop.style.display == DisplayStyle.Flex;
        public VisualElement GemSocketOverlayElement => _gemOverlayPanel;
        public EquipmentSlot GemSocketOverlaySlot => _gemOverlaySlot;
        public int GemSocketOverlaySocketIndex => _gemOverlaySocket;
        public string GemSocketOverlaySelectedGemId => _gemOverlayGemId;
        public string GemSocketOverlayStatusText => _gemOverlayStatusText;

        private static bool GemUiPt => LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
        private static string GT(string pt, string en) => GemUiPt ? pt : en;

        // =========================================================================
        // 1) Encaixes na linha do equipamento (aba Equipamentos)
        // =========================================================================
        private void AppendGemSocketPipsToEquipRow(VisualElement textCol, EquipmentSlot slot, ItemDefinition equippedDef, VisualElement row = null)
        {
            if (textCol == null || _unit == null || equippedDef == null) return;
            var views = GemSocketRules.GetSocketViews(_unit, slot);
            if (views.Count == 0) return;

            var strip = new VisualElement { name = $"equip_gem_sockets_{slot}" };
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            strip.style.marginTop = 2;
            strip.style.flexWrap = Wrap.Wrap;

            foreach (var v in views)
            {
                var pip = BuildSocketPip(v, 20f, false);
                pip.name = $"equip_gem_socket_{slot}_{v.Index}";
                int idx = v.Index;
                pip.tooltip = DescribeSocketView(v);
                pip.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    evt.StopPropagation();
                    HideHoverComparisonTooltip();
                    OpenGemSocketOverlay(slot, idx);
                });
                strip.Add(pip);
            }

            int empty = 0;
            foreach (var v in views) if (v.Unlocked && v.IsEmpty) empty++;
            var hint = new Label(empty > 0
                ? GT($"✦ {empty} encaixe(s) livre(s) — clique para engastar", $"✦ {empty} free socket(s) — click to socket")
                : GT("✦ Gemas", "✦ Gems"));
            hint.pickingMode = PickingMode.Position;
            hint.style.fontSize = 10.5f;
            hint.style.unityFontStyleAndWeight = FontStyle.Bold;
            hint.style.color = empty > 0 ? CosmicTheme.Cyan : CosmicTheme.TextMuted;
            hint.style.marginLeft = 4;
            hint.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                evt.StopPropagation();
                OpenGemSocketOverlay(slot, -1);
            });
            strip.Add(hint);
            textCol.Add(strip);

            // A moldura ornamentada da linha tem uma faixa inferior desenhada na textura: com a fileira de
            // encaixes a linha cresce para os encaixes não ficarem por cima da borda.
            if (row != null)
            {
                row.style.minHeight = 112;
                row.style.paddingTop = 6;
                row.style.paddingBottom = 20;
            }
        }

        private string DescribeSocketView(GemSocketView v)
        {
            if (!v.Unlocked)
                return GT($"Encaixe {v.Index + 1} bloqueado — desperta no Nv. {v.UnlockLevel}", $"Socket {v.Index + 1} locked — awakens at Lv. {v.UnlockLevel}");
            if (v.IsEmpty) return GT($"Encaixe {v.Index + 1} vazio — clique para engastar uma gema", $"Socket {v.Index + 1} empty — click to socket a gem");
            var d = ItemCatalog.Get(v.GemItemId);
            return $"{GemSocketRules.GemName(v.GemItemId, GemUiPt)}\n{(d != null ? GemSocketManager.BuildGemShortBonusText(d) : "")}";
        }

        /// <summary>Encaixe circular neon: vazio (◇), gema (arte) ou bloqueado (🔒).</summary>
        private VisualElement BuildSocketPip(GemSocketView v, float size, bool selected)
        {
            var pip = new VisualElement();
            pip.style.width = size;
            pip.style.height = size;
            pip.style.marginRight = Mathf.Max(3f, size * 0.18f);
            pip.style.flexShrink = 0;
            pip.style.justifyContent = Justify.Center;
            pip.style.alignItems = Align.Center;
            pip.style.backgroundColor = v.Unlocked ? new Color(0.02f, 0.05f, 0.11f, 1f) : new Color(0.09f, 0.08f, 0.07f, 1f);
            SetBorderRadius(pip.style, size * 0.5f);
            Color ring;
            if (selected) ring = CosmicTheme.Gold;
            else if (!v.Unlocked) ring = new Color(0.55f, 0.46f, 0.30f, 0.9f);
            else if (v.IsEmpty) ring = CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.85f);
            else ring = GetTierHighlightColor(ItemCatalog.Get(v.GemItemId)?.RarityTier ?? EquipmentRarityTier.Normal);
            SetBorderWidth(pip.style, selected ? Mathf.Max(2f, size * 0.07f) : Mathf.Max(1.5f, size * 0.05f));
            SetBorderColor(pip.style, ring);

            if (!v.Unlocked)
            {
                var lk = new Label(size >= 40f ? $"🔒\nNv.{v.UnlockLevel}" : "🔒") { pickingMode = PickingMode.Ignore };
                lk.style.fontSize = Mathf.Max(9f, size * (size >= 40f ? 0.2f : 0.45f));
                lk.style.unityTextAlign = TextAnchor.MiddleCenter;
                lk.style.color = new Color(0.86f, 0.74f, 0.50f, 1f);
                lk.style.unityFontStyleAndWeight = FontStyle.Bold;
                pip.Add(lk);
            }
            else if (v.IsEmpty)
            {
                var plus = new Label("+") { pickingMode = PickingMode.Ignore };
                plus.style.fontSize = size * 0.55f;
                plus.style.unityFontStyleAndWeight = FontStyle.Bold;
                plus.style.color = CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.9f);
                plus.style.unityTextAlign = TextAnchor.MiddleCenter;
                plus.style.marginTop = -size * 0.06f;
                pip.Add(plus);
            }
            else
            {
                var tex = ResolveItemIconTexture(v.GemItemId);
                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.style.width = size * 0.82f;
                img.style.height = size * 0.82f;
                if (tex != null)
                {
                    img.style.backgroundImage = new StyleBackground(tex);
                    img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                }
                else
                {
                    img.style.backgroundColor = ring;
                    SetBorderRadius(img.style, size * 0.41f);
                }
                pip.Add(img);
            }
            return pip;
        }

        // =========================================================================
        // 2) Linhas do modal de detalhes do item
        // =========================================================================
        /// <summary>Herói cujo equipamento é exibido no modal de detalhes (o gerador de linhas é estático).</summary>
        private static CombatUnitState s_gemDetailsUnit;

        private static void AppendGemSocketDetailLines(List<(string Text, Color Color, bool Bold)> lines, ItemDefinition def, Color cosmicCol, Color neutral)
        {
            if (lines == null || def == null) return;
            var _unit = s_gemDetailsUnit;
            bool unique = UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(def);
            int maxSlots = unique ? GemSocketRules.MaxSocketsPerItem : def.GemSlots;
            if (maxSlots <= 0) return;

            EquipmentSlot hostSlot = EquipmentSlot.None;
            if (_unit != null)
            {
                foreach (var s in GemSocketRules.SocketableSlots)
                {
                    if (string.Equals(EquipmentManager.GetEquippedItemId(_unit, s), def.Id, StringComparison.OrdinalIgnoreCase)) { hostSlot = s; break; }
                }
            }

            if (hostSlot == EquipmentSlot.None)
            {
                lines.Add((unique
                    ? GT($"❖ {maxSlots} encaixes de gema (despertam nos Nv. 15/30/50/70/85) — equipe para engastar", $"❖ {maxSlots} gem sockets (awaken at Lv. 15/30/50/70/85) — equip to socket")
                    : GT($"❖ {maxSlots} encaixe(s) de gema — equipe o item para engastar", $"❖ {maxSlots} gem socket(s) — equip the item to socket gems"), cosmicCol, false));
                return;
            }

            var views = GemSocketRules.GetSocketViews(_unit, hostSlot);
            var parts = new List<string>(views.Count);
            int filled = 0;
            foreach (var v in views)
            {
                if (!v.Unlocked) parts.Add($"🔒 Nv.{v.UnlockLevel}");
                else if (v.IsEmpty) parts.Add(GT("◇ vazio", "◇ empty"));
                else { filled++; parts.Add("◆ " + GemSocketRules.GemName(v.GemItemId, GemUiPt)); }
            }
            lines.Add((GT($"❖ Encaixes ({filled}/{views.Count}): ", $"❖ Sockets ({filled}/{views.Count}): ") + string.Join(" · ", parts), cosmicCol, true));
            if (filled > 0)
                lines.Add((GT("▸ Gerencie as gemas na aba Equipamentos (clique nos encaixes).", "▸ Manage gems in the Equipment tab (click the sockets)."), neutral, false));
        }

        // =========================================================================
        // 3) Seção "itens com encaixe" no topo da sub-visão ✦ GEMAS
        // =========================================================================
        private void BuildGemSocketHostsSection(VisualElement parent)
        {
            if (parent == null || _unit == null) return;
            var title = new Label(GT("✦ ENGASTE — EQUIPAMENTOS COM ENCAIXES", "✦ SOCKETING — EQUIPMENT WITH SOCKETS"));
            title.style.fontSize = 14f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = CosmicTheme.Gold;
            title.style.marginBottom = 6;
            parent.Add(title);

            int count = 0;
            foreach (var slot in GemSocketRules.SocketableSlots)
            {
                var views = GemSocketRules.GetSocketViews(_unit, slot);
                if (views.Count == 0) continue;
                string itemId = EquipmentManager.GetEquippedItemId(_unit, slot);
                var def = ItemCatalog.Get(itemId);
                if (def == null) continue;
                count++;

                var row = new VisualElement { name = $"gem_host_row_{slot}" };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.backgroundColor = GemCardSolidBg;
                row.style.paddingLeft = 8; row.style.paddingRight = 8; row.style.paddingTop = 6; row.style.paddingBottom = 6;
                row.style.marginBottom = 5;
                SetBorderWidth(row.style, 1f);
                SetBorderColor(row.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.45f));
                SetBorderRadius(row.style, 7f);
                row.Add(BuildMiniEquipIcon(itemId, def, 44f));

                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.style.flexGrow = 1; col.style.flexShrink = 1;
                var nm = new Label($"{EquipmentManager.GetSlotDisplayName(slot)} — {def.Name}") { pickingMode = PickingMode.Ignore };
                nm.style.fontSize = 13f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = GetTierHighlightColor(def.RarityTier);
                nm.style.whiteSpace = WhiteSpace.Normal;
                col.Add(nm);
                var pips = new VisualElement { pickingMode = PickingMode.Ignore };
                pips.style.flexDirection = FlexDirection.Row;
                pips.style.marginTop = 3;
                foreach (var v in views)
                {
                    var p = BuildSocketPip(v, 24f, false);
                    p.pickingMode = PickingMode.Ignore;
                    pips.Add(p);
                }
                col.Add(pips);
                row.Add(col);

                var btn = new Button(() => OpenGemSocketOverlay(slot, -1)) { text = GT("ENGASTAR ▸", "SOCKET ▸") };
                StyleGemButton(btn, CosmicTheme.Cyan, false);
                row.Add(btn);
                row.RegisterCallback<PointerEnterEvent>(_ => row.style.backgroundColor = GemCardHoverBg);
                row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = GemCardSolidBg);
                parent.Add(row);
            }

            if (count == 0)
            {
                var none = new Label(GT("Nenhum equipamento equipado possui encaixes de gema. Itens com \"N Gema(s)\" na descrição aceitam gemas quando equipados.",
                                        "No equipped item has gem sockets. Items showing \"N Gem(s)\" accept gems once equipped."));
                none.style.whiteSpace = WhiteSpace.Normal;
                none.style.fontSize = 12.5f;
                none.style.color = CosmicTheme.TextBody;
                none.style.backgroundColor = GemCardSolidBg;
                none.style.paddingLeft = 8; none.style.paddingRight = 8; none.style.paddingTop = 6; none.style.paddingBottom = 6;
                SetBorderRadius(none.style, 6f);
                parent.Add(none);
            }
        }

        // =========================================================================
        // 4) Janela de engaste
        // =========================================================================
        public void OpenGemSocketOverlay(EquipmentSlot slot, int socketIndex = -1)
        {
            if (_overlay == null || _unit == null) return;
            CloseItemContextMenu();
            HideHoverComparisonTooltip();
            _gemOverlaySlot = slot;
            var views = GemSocketRules.GetSocketViews(_unit, slot);
            if (socketIndex < 0 || socketIndex >= views.Count)
            {
                socketIndex = 0;
                for (int i = 0; i < views.Count; i++) if (views[i].Unlocked && views[i].IsEmpty) { socketIndex = i; break; }
            }
            _gemOverlaySocket = Mathf.Max(0, socketIndex);
            _gemOverlayGemId = null;
            _gemOverlayStatusText = null;
            _gemOverlayStatusIsError = false;
            var gems = CollectBagGems();
            if (gems.Count > 0) _gemOverlayGemId = gems[0].itemId;

            if (_gemOverlayBackdrop == null)
            {
                _gemOverlayBackdrop = new VisualElement { name = "gem_socket_overlay_backdrop" };
                _gemOverlayBackdrop.style.position = Position.Absolute;
                _gemOverlayBackdrop.style.left = 0; _gemOverlayBackdrop.style.top = 0;
                _gemOverlayBackdrop.style.right = 0; _gemOverlayBackdrop.style.bottom = 0;
                _gemOverlayBackdrop.style.backgroundColor = new Color(0f, 0f, 0.02f, 0.78f);
                _gemOverlayBackdrop.style.justifyContent = Justify.Center;
                _gemOverlayBackdrop.style.alignItems = Align.Center;
                _gemOverlayBackdrop.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.target == _gemOverlayBackdrop) { evt.StopPropagation(); CloseGemSocketOverlay(); }
                });
                _overlay.Add(_gemOverlayBackdrop);
            }
            _gemOverlayBackdrop.style.display = DisplayStyle.Flex;
            _gemOverlayBackdrop.BringToFront();
            RebuildGemSocketOverlay();
        }

        public void CloseGemSocketOverlay()
        {
            if (_gemOverlayBackdrop != null) _gemOverlayBackdrop.style.display = DisplayStyle.None;
            _gemOverlaySlot = EquipmentSlot.None;
        }

        public void SelectGemSocketInOverlay(int socketIndex)
        {
            if (!IsGemSocketOverlayOpen) return;
            var views = GemSocketRules.GetSocketViews(_unit, _gemOverlaySlot);
            if (views.Count == 0) return;
            _gemOverlaySocket = Mathf.Clamp(socketIndex, 0, views.Count - 1);
            RebuildGemSocketOverlay();
        }

        public void SelectGemInOverlay(string gemItemId)
        {
            if (!IsGemSocketOverlayOpen) return;
            _gemOverlayGemId = gemItemId;
            RebuildGemSocketOverlay();
        }

        /// <summary>CONFIRMAR: engasta (ou troca) a gema selecionada no encaixe selecionado.</summary>
        public bool ConfirmGemSocketOverlay()
        {
            if (!IsGemSocketOverlayOpen || _unit == null) return false;
            if (string.IsNullOrEmpty(_gemOverlayGemId))
            {
                SetGemOverlayStatus(GT("Escolha uma gema da bolsa primeiro.", "Pick a gem from your bag first."), true);
                RebuildGemSocketOverlay();
                return false;
            }
            var r = GemSocketRules.TrySocket(_unit, _gemOverlaySlot, _gemOverlaySocket, _gemOverlayGemId, _inventory);
            ApplyGemResult(r);
            return r.Success;
        }

        /// <summary>REMOVER: devolve a gema do encaixe selecionado à bolsa.</summary>
        public bool RemoveGemInOverlay()
        {
            if (!IsGemSocketOverlayOpen || _unit == null) return false;
            var r = GemSocketRules.TryUnsocket(_unit, _gemOverlaySlot, _gemOverlaySocket, _inventory);
            ApplyGemResult(r);
            return r.Success;
        }

        private void ApplyGemResult(GemSocketResult r)
        {
            string msg = GemSocketRules.FormatResult(r, GameSettingsManager.CurrentLanguage);
            SetGemOverlayStatus(msg, !r.Success);
            if (r.Success)
            {
                _heroStage?.RefreshEquippedLoadout(_unit);
                TriggerPedestalEnergyPulse(_gemOverlaySlot);
                if (_gemOverlayGemId != null && _inventory != null && _inventory.GetCount(_gemOverlayGemId) <= 0)
                {
                    var gems = CollectBagGems();
                    _gemOverlayGemId = gems.Count > 0 ? gems[0].itemId : null;
                }
                // Avança para o próximo encaixe livre depois de engastar
                if (r.Code == GemSocketResultCode.Socketed)
                {
                    var views = GemSocketRules.GetSocketViews(_unit, _gemOverlaySlot);
                    for (int i = 0; i < views.Count; i++)
                        if (views[i].Unlocked && views[i].IsEmpty) { _gemOverlaySocket = i; break; }
                }
                RefreshActiveTabContent();
            }
            _feedback?.ShowToast(msg, r.Success ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage, 2.2f);
            if (IsGemSocketOverlayOpen) RebuildGemSocketOverlay();
        }

        private void SetGemOverlayStatus(string text, bool isError)
        {
            _gemOverlayStatusText = text;
            _gemOverlayStatusIsError = isError;
        }

        private List<(string itemId, ItemDefinition def, int qty, int tier)> CollectBagGems()
        {
            var list = new List<(string, ItemDefinition, int, int)>();
            if (_inventory?.Stacks == null) return list;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var st in _inventory.Stacks)
            {
                if (st == null || st.Quantity <= 0 || !GemSocketManager.TryParseGemId(st.ItemId, out _, out int tier)) continue;
                if (!seen.Add(st.ItemId)) continue;
                var def = ItemCatalog.Get(st.ItemId);
                if (def != null) list.Add((st.ItemId, def, _inventory.GetCount(st.ItemId), tier));
            }
            list.Sort((a, b) => b.Item4 != a.Item4 ? b.Item4.CompareTo(a.Item4) : string.CompareOrdinal(a.Item1, b.Item1));
            return list;
        }

        private void RebuildGemSocketOverlay()
        {
            if (_gemOverlayBackdrop == null || _unit == null) return;
            _gemOverlayBackdrop.Clear();

            string hostId = EquipmentManager.GetEquippedItemId(_unit, _gemOverlaySlot);
            var hostDef = ItemCatalog.Get(hostId);
            var views = GemSocketRules.GetSocketViews(_unit, _gemOverlaySlot);
            if (views.Count > 0) _gemOverlaySocket = Mathf.Clamp(_gemOverlaySocket, 0, views.Count - 1);
            var sel = views.Count > 0 ? views[_gemOverlaySocket] : null;
            var gems = CollectBagGems();

            var panel = new VisualElement { name = "gem_socket_overlay_panel" };
            _gemOverlayPanel = panel;
            panel.style.width = Length.Percent(92);
            panel.style.maxWidth = 1180;
            panel.style.maxHeight = Length.Percent(92);
            panel.style.backgroundColor = GemPanelSolidBg;
            panel.style.paddingLeft = 16; panel.style.paddingRight = 16; panel.style.paddingTop = 12; panel.style.paddingBottom = 12;
            SetBorderWidth(panel.style, 2f);
            SetBorderColor(panel.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.9f));
            SetBorderRadius(panel.style, 12f);
            panel.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());

            // ---- Cabeçalho ----
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 8;
            var title = new Label(GT("✦ ENGASTE DE GEMAS", "✦ GEM SOCKETING"));
            title.style.fontSize = 20f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = CosmicTheme.Gold;
            title.style.letterSpacing = 1.5f;
            header.Add(title);
            var close = new Button(CloseGemSocketOverlay) { name = "gem_overlay_close", text = GT("FECHAR [Esc]", "CLOSE [Esc]") };
            StyleGemButton(close, new Color(0.85f, 0.45f, 0.50f, 1f), false);
            header.Add(close);
            panel.Add(header);
            panel.Add(BuildAaaNotchedDivider(CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.75f), 8f));

            // ---- Corpo em 3 colunas (quebra em telas estreitas) ----
            var body = new VisualElement { name = "gem_overlay_body" };
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexWrap = Wrap.Wrap;
            body.style.alignItems = Align.Stretch;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;
            body.style.marginTop = 8;

            // Coluna 1: item + encaixes
            var colItem = BuildGemOverlayColumn("gem_overlay_col_item", 300f, 1f);
            var itemHead = new VisualElement();
            itemHead.style.flexDirection = FlexDirection.Row;
            itemHead.style.alignItems = Align.Center;
            if (hostDef != null) itemHead.Add(BuildMiniEquipIcon(hostId, hostDef, 84f));
            var itemTxt = new VisualElement();
            itemTxt.style.flexShrink = 1;
            itemTxt.style.flexGrow = 1;
            var itemName = new Label(hostDef != null ? hostDef.Name : GT("Nenhum item equipado", "No item equipped"));
            itemName.style.fontSize = 16f;
            itemName.style.unityFontStyleAndWeight = FontStyle.Bold;
            itemName.style.whiteSpace = WhiteSpace.Normal;
            itemName.style.color = hostDef != null ? GetTierHighlightColor(hostDef.RarityTier) : CosmicTheme.TextMuted;
            itemTxt.Add(itemName);
            var slotLbl = new Label(EquipmentManager.GetSlotDisplayName(_gemOverlaySlot));
            slotLbl.style.fontSize = 12.5f;
            slotLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            slotLbl.style.color = CosmicTheme.TextBody;
            itemTxt.Add(slotLbl);
            int freeCount = 0, filledCount = 0;
            foreach (var v in views) { if (v.Unlocked && v.IsEmpty) freeCount++; if (!v.IsEmpty) filledCount++; }
            var sockCount = new Label(GT($"Encaixes: {filledCount} ocupado(s) · {freeCount} livre(s)", $"Sockets: {filledCount} filled · {freeCount} free"));
            sockCount.style.fontSize = 12.5f;
            sockCount.style.color = CosmicTheme.Cyan;
            sockCount.style.unityFontStyleAndWeight = FontStyle.Bold;
            sockCount.style.whiteSpace = WhiteSpace.Normal;
            itemTxt.style.flexShrink = 1;
            itemTxt.style.minWidth = 0;
            itemTxt.Add(sockCount);
            itemHead.Add(itemTxt);
            colItem.Add(itemHead);

            var sockRow = new VisualElement { name = "gem_overlay_sockets" };
            sockRow.style.flexDirection = FlexDirection.Row;
            sockRow.style.flexWrap = Wrap.Wrap;
            sockRow.style.justifyContent = Justify.Center;
            sockRow.style.marginTop = 12;
            sockRow.style.marginBottom = 8;
            foreach (var v in views)
            {
                var wrap = new VisualElement();
                wrap.style.alignItems = Align.Center;
                wrap.style.marginLeft = 4; wrap.style.marginRight = 4; wrap.style.marginBottom = 4;
                var pip = BuildSocketPip(v, 52f, v.Index == _gemOverlaySocket);
                pip.name = $"gem_overlay_socket_{v.Index}";
                pip.style.marginRight = 0;
                pip.tooltip = DescribeSocketView(v);
                int idx = v.Index;
                pip.RegisterCallback<PointerDownEvent>(evt => { if (evt.button == 0) { evt.StopPropagation(); SelectGemSocketInOverlay(idx); } });
                wrap.Add(pip);
                var num = new Label($"{v.Index + 1}") { pickingMode = PickingMode.Ignore };
                num.style.fontSize = 12f;
                num.style.unityFontStyleAndWeight = FontStyle.Bold;
                num.style.color = v.Index == _gemOverlaySocket ? CosmicTheme.Gold : CosmicTheme.TextMuted;
                wrap.Add(num);
                sockRow.Add(wrap);
            }
            colItem.Add(sockRow);

            var selInfo = new Label(sel == null
                ? GT("Este item não possui encaixes.", "This item has no sockets.")
                : (!sel.Unlocked
                    ? GT($"Encaixe {sel.Index + 1} desperta no Nv. {sel.UnlockLevel} (atual: Nv.{_unit.Level}).", $"Socket {sel.Index + 1} awakens at Lv. {sel.UnlockLevel} (current: Lv.{_unit.Level}).")
                    : (sel.IsEmpty
                        ? GT($"Encaixe {sel.Index + 1}: vazio", $"Socket {sel.Index + 1}: empty")
                        : GT($"Encaixe {sel.Index + 1}: ", $"Socket {sel.Index + 1}: ") + GemSocketRules.GemName(sel.GemItemId, GemUiPt))));
            selInfo.name = "gem_overlay_selected_socket";
            selInfo.style.whiteSpace = WhiteSpace.Normal;
            selInfo.style.fontSize = 13.5f;
            selInfo.style.unityFontStyleAndWeight = FontStyle.Bold;
            selInfo.style.color = CosmicTheme.TextTitle;
            selInfo.style.unityTextAlign = TextAnchor.MiddleCenter;
            colItem.Add(selInfo);
            if (sel != null && !sel.IsEmpty)
            {
                var gd = ItemCatalog.Get(sel.GemItemId);
                var curBonus = new Label(gd != null ? GemSocketManager.BuildGemShortBonusText(gd) : "");
                curBonus.style.whiteSpace = WhiteSpace.Normal;
                curBonus.style.fontSize = 12.5f;
                curBonus.style.color = CosmicTheme.Gold;
                curBonus.style.unityTextAlign = TextAnchor.MiddleCenter;
                colItem.Add(curBonus);
            }
            var rule = new Label(GT("Remover devolve a gema intacta à bolsa. Trocar devolve a anterior. Desequipar o item devolve todas as gemas dele.",
                                    "Removing returns the gem intact to your bag. Replacing returns the previous gem. Unequipping the item returns all its gems."));
            rule.style.whiteSpace = WhiteSpace.Normal;
            rule.style.fontSize = 11.5f;
            rule.style.color = CosmicTheme.TextMuted;
            rule.style.marginTop = 10;
            colItem.Add(rule);
            body.Add(colItem);

            // Coluna 2: gemas da bolsa
            var colGems = BuildGemOverlayColumn("gem_overlay_col_gems", 320f, 1.25f);
            var gTitle = new Label(GT($"GEMAS NA BOLSA ({gems.Count})", $"GEMS IN BAG ({gems.Count})"));
            gTitle.style.fontSize = 14f;
            gTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            gTitle.style.color = CosmicTheme.Cyan;
            gTitle.style.marginBottom = 6;
            colGems.Add(gTitle);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "gem_overlay_gem_list" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 120;
            scroll.style.maxHeight = 420;
            if (gems.Count == 0)
            {
                var none = new Label(GT("Você não tem gemas na bolsa. Gemas caem de baús, chefes e da Forja (combinação 2→1).",
                                        "You have no gems in your bag. Gems drop from chests, bosses and the Forge (2→1 fusion)."));
                none.style.whiteSpace = WhiteSpace.Normal;
                none.style.fontSize = 13f;
                none.style.color = CosmicTheme.TextBody;
                scroll.Add(none);
            }
            foreach (var g in gems)
            {
                bool isSel = string.Equals(g.itemId, _gemOverlayGemId, StringComparison.OrdinalIgnoreCase);
                var row = new VisualElement { name = $"gem_overlay_gem_{g.itemId}" };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.backgroundColor = isSel ? GemCardHoverBg : GemCardSolidBg;
                row.style.paddingLeft = 6; row.style.paddingRight = 8; row.style.paddingTop = 5; row.style.paddingBottom = 5;
                row.style.marginBottom = 4;
                SetBorderWidth(row.style, isSel ? 2f : 1f);
                SetBorderColor(row.style, isSel ? CosmicTheme.Gold : CosmicTheme.WithAlpha(GetTierHighlightColor(g.def.RarityTier), 0.55f));
                SetBorderRadius(row.style, 7f);
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.style.width = 42; icon.style.height = 42; icon.style.marginRight = 8; icon.style.flexShrink = 0;
                var tex = ResolveItemIconTexture(g.itemId);
                if (tex != null)
                {
                    icon.style.backgroundImage = new StyleBackground(tex);
                    icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                }
                row.Add(icon);
                var txt = new VisualElement { pickingMode = PickingMode.Ignore };
                txt.style.flexGrow = 1; txt.style.flexShrink = 1;
                var nm = new Label($"{GemSocketRules.GemName(g.itemId, GemUiPt)}  x{g.qty}") { pickingMode = PickingMode.Ignore };
                nm.style.fontSize = 13.5f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = GetTierHighlightColor(g.def.RarityTier);
                nm.style.whiteSpace = WhiteSpace.Normal;
                txt.Add(nm);
                var bn = new Label(GemSocketManager.BuildGemShortBonusText(g.def)) { pickingMode = PickingMode.Ignore };
                bn.style.fontSize = 12f;
                bn.style.unityFontStyleAndWeight = FontStyle.Bold;
                bn.style.color = CosmicTheme.TextBody;
                bn.style.whiteSpace = WhiteSpace.Normal;
                txt.Add(bn);
                row.Add(txt);
                string capId = g.itemId;
                row.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    evt.StopPropagation();
                    bool dbl = _gemOverlayLastGemClickId == capId && Time.unscaledTime - _gemOverlayLastGemClickTime < 0.35f;
                    _gemOverlayLastGemClickId = capId;
                    _gemOverlayLastGemClickTime = Time.unscaledTime;
                    _gemOverlayGemId = capId;
                    if (dbl) ConfirmGemSocketOverlay(); else RebuildGemSocketOverlay();
                });
                scroll.Add(row);
            }
            colGems.Add(scroll);
            body.Add(colGems);

            // Coluna 3: prévia + ações
            var colPrev = BuildGemOverlayColumn("gem_overlay_col_preview", 280f, 1f);
            var pTitle = new Label(GT("PRÉVIA DE ATRIBUTOS", "STAT PREVIEW"));
            pTitle.style.fontSize = 14f;
            pTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            pTitle.style.color = CosmicTheme.Cyan;
            pTitle.style.marginBottom = 6;
            colPrev.Add(pTitle);

            bool canSocket = sel != null && sel.Unlocked && !string.IsNullOrEmpty(_gemOverlayGemId)
                             && !string.Equals(sel.GemItemId, _gemOverlayGemId, StringComparison.OrdinalIgnoreCase);
            bool canRemove = sel != null && sel.Unlocked && !sel.IsEmpty;
            if (canSocket)
            {
                var lines = GemSocketRules.PreviewChange(_unit, _gemOverlaySlot, _gemOverlaySocket, _gemOverlayGemId);
                colPrev.Add(BuildGemPreviewTable(lines, "gem_overlay_preview_table"));
            }
            else if (canRemove)
            {
                var lab = new Label(GT("Se remover:", "If removed:"));
                lab.style.fontSize = 12.5f; lab.style.color = CosmicTheme.TextMuted; lab.style.unityFontStyleAndWeight = FontStyle.Bold;
                colPrev.Add(lab);
                colPrev.Add(BuildGemPreviewTable(GemSocketRules.PreviewChange(_unit, _gemOverlaySlot, _gemOverlaySocket, null), "gem_overlay_preview_table"));
            }
            else
            {
                var hint = new Label(GT("Escolha um encaixe livre e uma gema para ver o ganho de atributos.", "Pick a free socket and a gem to preview the stat gain."));
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.fontSize = 13f;
                hint.style.color = CosmicTheme.TextBody;
                colPrev.Add(hint);
            }

            var actions = new VisualElement { name = "gem_overlay_actions" };
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.flexWrap = Wrap.Wrap;
            actions.style.marginTop = 12;
            string confirmText = sel != null && !sel.IsEmpty ? GT("CONFIRMAR TROCA [Enter]", "CONFIRM SWAP [Enter]") : GT("ENGASTAR [Enter]", "SOCKET [Enter]");
            var confirm = new Button(() => ConfirmGemSocketOverlay()) { name = "gem_overlay_confirm", text = confirmText };
            StyleGemButton(confirm, CosmicTheme.Gold, true);
            confirm.SetEnabled(canSocket);
            actions.Add(confirm);
            var remove = new Button(() => RemoveGemInOverlay()) { name = "gem_overlay_remove", text = GT("REMOVER [Del]", "REMOVE [Del]") };
            StyleGemButton(remove, new Color(1f, 0.55f, 0.55f, 1f), false);
            remove.SetEnabled(canRemove);
            actions.Add(remove);
            colPrev.Add(actions);
            var keys = new Label(GT("←/→ encaixe · ↑/↓ gema · Enter engasta · Del remove · Esc fecha · duplo clique engasta",
                                    "←/→ socket · ↑/↓ gem · Enter socket · Del remove · Esc close · double-click sockets"));
            keys.style.whiteSpace = WhiteSpace.Normal;
            keys.style.fontSize = 11f;
            keys.style.color = CosmicTheme.TextMuted;
            keys.style.marginTop = 8;
            colPrev.Add(keys);
            body.Add(colPrev);
            panel.Add(body);

            // ---- Barra de status (fundo sólido) ----
            if (!string.IsNullOrEmpty(_gemOverlayStatusText))
            {
                var status = new Label(_gemOverlayStatusText) { name = "gem_overlay_status" };
                status.style.whiteSpace = WhiteSpace.Normal;
                status.style.marginTop = 10;
                status.style.fontSize = 14f;
                status.style.unityFontStyleAndWeight = FontStyle.Bold;
                status.style.backgroundColor = GemStatusSolidBg;
                status.style.color = _gemOverlayStatusIsError ? new Color(1f, 0.55f, 0.55f, 1f) : new Color(0.55f, 1f, 0.72f, 1f);
                status.style.paddingLeft = 10; status.style.paddingRight = 10; status.style.paddingTop = 6; status.style.paddingBottom = 6;
                SetBorderWidth(status.style, 1.5f);
                SetBorderColor(status.style, _gemOverlayStatusIsError ? new Color(1f, 0.4f, 0.45f, 0.9f) : new Color(0.3f, 0.95f, 0.6f, 0.9f));
                SetBorderRadius(status.style, 7f);
                panel.Add(status);
            }

            _gemOverlayBackdrop.Add(panel);
        }

        private VisualElement BuildGemOverlayColumn(string name, float minWidth, float grow)
        {
            var col = new VisualElement { name = name };
            col.style.flexGrow = grow;
            col.style.flexShrink = 1;
            col.style.flexBasis = minWidth;
            col.style.minWidth = Mathf.Min(minWidth, 260f);
            col.style.backgroundColor = GemCardSolidBg;
            col.style.paddingLeft = 12; col.style.paddingRight = 12; col.style.paddingTop = 10; col.style.paddingBottom = 10;
            col.style.marginLeft = 4; col.style.marginRight = 4; col.style.marginBottom = 8;
            SetBorderWidth(col.style, 1f);
            SetBorderColor(col.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.40f));
            SetBorderRadius(col.style, 9f);
            return col;
        }

        private VisualElement BuildGemPreviewTable(List<GemStatPreviewLine> lines, string name)
        {
            var table = new VisualElement { name = name };
            foreach (var l in lines)
            {
                if (l.IsPercent && !l.HasChange) continue; // percentuais só aparecem quando mudam
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.backgroundColor = GemPanelSolidBg;
                row.style.paddingLeft = 8; row.style.paddingRight = 8; row.style.paddingTop = 3; row.style.paddingBottom = 3;
                row.style.marginBottom = 3;
                SetBorderRadius(row.style, 5f);
                string label = GemUiPt ? l.Label : TranslateStatLabel(l.Key, l.Label);
                var k = new Label(label);
                k.style.fontSize = 13f; k.style.unityFontStyleAndWeight = FontStyle.Bold; k.style.color = CosmicTheme.TextBody;
                k.style.minWidth = 80;
                string fmt(float v) => l.IsPercent ? $"{v:0.#}%" : $"{Mathf.RoundToInt(v)}";
                var vals = new Label($"{fmt(l.Current)} → {fmt(l.Projected)}");
                vals.style.fontSize = 13f; vals.style.unityFontStyleAndWeight = FontStyle.Bold; vals.style.color = CosmicTheme.TextTitle;
                vals.style.flexGrow = 1; vals.style.unityTextAlign = TextAnchor.MiddleCenter;
                float d = l.Delta;
                string dTxt = !l.HasChange ? "—" : (d > 0 ? "+" : "") + (l.IsPercent ? $"{d:0.#}%" : $"{Mathf.RoundToInt(d)}");
                var dl = new Label(dTxt);
                dl.style.fontSize = 13.5f; dl.style.unityFontStyleAndWeight = FontStyle.Bold; dl.style.minWidth = 52; dl.style.unityTextAlign = TextAnchor.MiddleRight;
                dl.style.color = !l.HasChange ? CosmicTheme.TextMuted : (d > 0 ? DeltaGainColor : DeltaLossColor);
                row.Add(k); row.Add(vals); row.Add(dl);
                table.Add(row);
            }
            return table;
        }

        private static string TranslateStatLabel(string key, string fallback)
        {
            switch (key)
            {
                case "atk": return "ATK";
                case "spd": return "SPD";
                case "crit": return "CRIT";
                case "aspd": return "ATK SPD";
                case "eres": return "ELEM RES";
                default: return fallback;
            }
        }

        private static void StyleGemButton(Button b, Color accent, bool primary)
        {
            b.style.height = 34;
            b.style.minWidth = 120;
            b.style.paddingLeft = 12; b.style.paddingRight = 12;
            b.style.marginRight = 6; b.style.marginBottom = 4;
            b.style.fontSize = 13.5f;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.color = primary ? CosmicTheme.TextOnGold : accent;
            b.style.backgroundColor = primary ? accent : new Color(0.04f, 0.06f, 0.13f, 1f);
            SetBorderWidth(b.style, 1.5f);
            SetBorderColor(b.style, accent);
            SetBorderRadius(b.style, 7f);
        }

        /// <summary>Teclado/controle quando a janela de engaste está aberta (chamado pelo Update da ficha).</summary>
        private void HandleGemSocketOverlayInput()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (DesktopInputRouter.WasCloseModalPressed()) { CloseGemSocketOverlay(); return; }
            if (kb == null) return;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) { SelectGemSocketInOverlay(_gemOverlaySocket - 1); return; }
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) { SelectGemSocketInOverlay(_gemOverlaySocket + 1); return; }
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) { StepOverlayGem(-1); return; }
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) { StepOverlayGem(1); return; }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { ConfirmGemSocketOverlay(); return; }
            if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { RemoveGemInOverlay(); return; }
            if (kb.digit1Key.wasPressedThisFrame) SelectGemSocketInOverlay(0);
            else if (kb.digit2Key.wasPressedThisFrame) SelectGemSocketInOverlay(1);
            else if (kb.digit3Key.wasPressedThisFrame) SelectGemSocketInOverlay(2);
            else if (kb.digit4Key.wasPressedThisFrame) SelectGemSocketInOverlay(3);
            else if (kb.digit5Key.wasPressedThisFrame) SelectGemSocketInOverlay(4);
        }

        private void StepOverlayGem(int dir)
        {
            var gems = CollectBagGems();
            if (gems.Count == 0) return;
            int cur = gems.FindIndex(g => string.Equals(g.itemId, _gemOverlayGemId, StringComparison.OrdinalIgnoreCase));
            int next = cur < 0 ? 0 : (cur + dir + gems.Count) % gems.Count;
            SelectGemInOverlay(gems[next].itemId);
        }
    }
}
