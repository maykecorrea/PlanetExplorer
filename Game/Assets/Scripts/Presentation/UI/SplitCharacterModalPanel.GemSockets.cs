using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Presentation.Audio;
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
        private static readonly Color GemPanelSolidBg = new Color(0f, 0f, 0f, 1f);
        private static readonly Color GemCardSolidBg = new Color(0.024f, 0.024f, 0.024f, 1f);
        private static readonly Color GemCardHoverBg = new Color(0.065f, 0.065f, 0.065f, 1f);
        private static readonly Color GemStatusSolidBg = new Color(0f, 0f, 0f, 1f);

        private VisualElement _gemOverlayBackdrop;
        private VisualElement _gemOverlayPanel;
        private EquipmentSlot _gemOverlaySlot = EquipmentSlot.None;
        private int _gemOverlaySocket;
        private string _gemOverlayGemId;
        private string _gemOverlayStatusText;
        private bool _gemOverlayStatusIsError;
        private float _gemOverlayLastGemClickTime;
        private string _gemOverlayLastGemClickId;
        private bool _gemOverlayDestiny;

        /// <summary>Janela aberta no modo "Cristais do Destino" (7 encaixes dedicados da Espada do Destino).</summary>
        public bool GemSocketOverlayIsDestiny => IsGemSocketOverlayOpen && _gemOverlayDestiny;

        private List<CombatUnitState> GemPartyUnits()
        {
            var list = new List<CombatUnitState>();
            var ses = ResolveSession();
            if (ses != null)
            {
                foreach (var u in ses.PlayerSquad) if (u != null && !list.Contains(u)) list.Add(u);
                foreach (var u in ses.ReserveSquad) if (u != null && !list.Contains(u)) list.Add(u);
            }
            if (_unit != null && !list.Contains(_unit)) list.Add(_unit);
            return list;
        }

        private List<GemSocketView> OverlayViews() => _gemOverlayDestiny
            ? GemSocketRules.GetDestinySocketViews(_unit, _inventory, GemPartyUnits())
            : GemSocketRules.GetSocketViews(_unit, _gemOverlaySlot);

        /// <summary>Índice real do encaixe selecionado (0..4 comuns; 100..106 do destino).</summary>
        private int OverlayRealSocketIndex()
        {
            var v = OverlayViews();
            if (v.Count == 0) return _gemOverlaySocket;
            return v[Mathf.Clamp(_gemOverlaySocket, 0, v.Count - 1)].Index;
        }

        private static bool IsSocketSelectable(GemSocketView v) => v != null && v.Unlocked && (!v.IsDestiny || v.DestinyObtained);

        public bool IsGemSocketOverlayOpen => _gemOverlayBackdrop != null && _gemOverlayBackdrop.style.display == DisplayStyle.Flex;
        public VisualElement GemSocketOverlayElement => _gemOverlayPanel;
        public EquipmentSlot GemSocketOverlaySlot => _gemOverlaySlot;
        public int GemSocketOverlaySocketIndex => OverlayRealSocketIndex();
        public string GemSocketOverlaySelectedGemId => _gemOverlayGemId;
        public string GemSocketOverlayStatusText => _gemOverlayStatusText;

        private static bool GemUiPt => LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);
        private static string GT(string pt, string en)
        {
            var lang = GameSettingsManager.CurrentLanguage;
            if (lang == GameLanguage.BR) return pt;
            if (lang == GameLanguage.EN) return en;
            return MultiLanguageTextCatalog.Translate(pt, lang, enHint: en);
        }

        private static string PickGemLang(string br, string pt, string en, string fr, string al, string ch, string ar)
        {
            switch (UiLang)
            {
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        private static string LocalizedDestinyCrystalName(string crystalId)
        {
            var def = ItemCatalog.Get(crystalId);
            return def != null ? HistoricalInventoryLocalization.GetItemName(def, UiLang) : DestinyCrystalGems.NameOf(crystalId, GemUiPt);
        }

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
            if (v.IsDestiny)
            {
                string cn = LocalizedDestinyCrystalName(v.DestinyCrystalId);
                if (!v.DestinyObtained)
                    return PickGemLang(
                        $"Encaixe do destino {v.DisplayNumber}/7 — {cn}: ainda não obtido (Fragmento {v.DestinyFragmentNumber}/7 da história).",
                        $"Encaixe do destino {v.DisplayNumber}/7 — {cn}: ainda não obtido (Fragmento {v.DestinyFragmentNumber}/7 da história).",
                        $"Destiny socket {v.DisplayNumber}/7 — {cn}: not obtained yet (story Fragment {v.DestinyFragmentNumber}/7).",
                        $"Châsse du destin {v.DisplayNumber}/7 — {cn} : pas encore obtenu (Fragment {v.DestinyFragmentNumber}/7 de l'histoire).",
                        $"Schicksalsfassung {v.DisplayNumber}/7 — {cn}: noch nicht erhalten (Story-Fragment {v.DestinyFragmentNumber}/7).",
                        $"命运镶孔 {v.DisplayNumber}/7 — {cn}：尚未获得（剧情碎片 {v.DestinyFragmentNumber}/7）。",
                        $"مقبس القدر {v.DisplayNumber}/7 — {cn}: لم يُحصل عليه بعد (شظية القصة {v.DestinyFragmentNumber}/7).");
                if (v.IsEmpty)
                    return PickGemLang(
                        $"Encaixe do destino {v.DisplayNumber}/7 — vazio: clique para engastar o {cn}.",
                        $"Encaixe do destino {v.DisplayNumber}/7 — vazio: clique para engastar o {cn}.",
                        $"Destiny socket {v.DisplayNumber}/7 — empty: click to socket {cn}.",
                        $"Châsse du destin {v.DisplayNumber}/7 — vide : cliquez pour sertir {cn}.",
                        $"Schicksalsfassung {v.DisplayNumber}/7 — leer: klicken zum Einsetzen von {cn}.",
                        $"命运镶孔 {v.DisplayNumber}/7 — 空闲：点击镶嵌{cn}。",
                        $"مقبس القدر {v.DisplayNumber}/7 — فارغ: انقر لتركيب {cn}.");
                return $"{cn}\n{string.Join(" · ", HistoricalInventoryLocalization.GetCrystalEffectLines(v.DestinyCrystalId, UiLang))}";
            }
            if (!v.Unlocked)
                return GT($"Encaixe {v.Index + 1} bloqueado — desperta no Nv. {v.UnlockLevel}", $"Socket {v.Index + 1} locked — awakens at Lv. {v.UnlockLevel}");
            if (v.IsEmpty) return GT($"Encaixe {v.Index + 1} vazio — clique para engastar uma gema", $"Socket {v.Index + 1} empty — click to socket a gem");
            var d = ItemCatalog.Get(v.GemItemId);
            return $"{GemSocketRules.GemName(v.GemItemId, GemUiPt)}\n{(d != null ? GemSocketManager.BuildGemShortBonusText(d) : "")}";
        }

        /// <summary>Encaixe circular neon: vazio (◇), gema (arte) ou bloqueado (🔒).</summary>
        private VisualElement BuildSocketPip(GemSocketView v, float size, bool selected)
        {
            if (v != null && v.IsDestiny) return BuildDestinySocketPip(v, size, selected);
            var pip = new VisualElement();
            pip.style.width = size;
            pip.style.height = size;
            pip.style.marginRight = Mathf.Max(3f, size * 0.18f);
            pip.style.flexShrink = 0;
            pip.style.justifyContent = Justify.Center;
            pip.style.alignItems = Align.Center;
            pip.style.backgroundColor = v.Unlocked ? new Color(0f, 0f, 0f, 1f) : new Color(0.09f, 0.08f, 0.07f, 1f);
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
                var lockWrap = new VisualElement { pickingMode = PickingMode.Ignore };
                lockWrap.style.flexDirection = FlexDirection.Column;
                lockWrap.style.alignItems = Align.Center;
                lockWrap.style.justifyContent = Justify.Center;
                var lockImg = CosmicUi.CreateInlineImageIcon("Textures/UI/Login/icon_login_lock", Mathf.Max(12f, size * (size >= 40f ? 0.36f : 0.52f)), "gem_socket_lock_icon");
                if (lockImg != null) lockWrap.Add(lockImg);
                if (size >= 40f)
                {
                    var lk = new Label($"Nv.{v.UnlockLevel}") { pickingMode = PickingMode.Ignore };
                    lk.style.fontSize = Mathf.Max(9f, size * 0.2f);
                    lk.style.unityTextAlign = TextAnchor.MiddleCenter;
                    lk.style.color = new Color(0.86f, 0.74f, 0.50f, 1f);
                    lk.style.unityFontStyleAndWeight = FontStyle.Bold;
                    lockWrap.Add(lk);
                }
                pip.Add(lockWrap);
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
                img.style.width = size * 0.92f;
                img.style.height = size * 0.92f;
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

        /// <summary>
        /// Encaixe do destino em forma de cristal (losango neon na cor do cristal). Não obtido = silhueta escura bloqueada;
        /// obtido e vazio = cristal fantasma com "+"; engastado = arte do cristal acesa.
        /// </summary>
        private VisualElement BuildDestinySocketPip(GemSocketView v, float size, bool selected)
        {
            var cd = PlanetDiscover.Core.Story.DestinyCrystalCatalog.GetById(v.DestinyCrystalId);
            var glow = cd != null ? new Color(cd.GlowR, cd.GlowG, cd.GlowB, 1f) : CosmicTheme.Gold;
            var outer = new VisualElement { name = $"destiny_socket_{v.DisplayNumber}" };
            outer.style.width = size; outer.style.height = size;
            outer.style.flexShrink = 0;
            outer.style.marginRight = Mathf.Max(3f, size * 0.14f);
            outer.style.justifyContent = Justify.Center;
            outer.style.alignItems = Align.Center;

            float d = size * 0.74f;
            var diamond = new VisualElement { pickingMode = PickingMode.Ignore };
            diamond.style.position = Position.Absolute;
            diamond.style.width = d; diamond.style.height = d;
            diamond.style.left = (size - d) * 0.5f; diamond.style.top = (size - d) * 0.5f;
            diamond.style.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            diamond.style.backgroundColor = v.DestinyObtained ? new Color(0f, 0f, 0f, 1f) : new Color(0.030f, 0.030f, 0.030f, 1f);
            SetBorderRadius(diamond.style, size * 0.08f);
            SetBorderWidth(diamond.style, selected ? Mathf.Max(2.2f, size * 0.07f) : Mathf.Max(1.5f, size * 0.05f));
            SetBorderColor(diamond.style, selected ? CosmicTheme.Gold
                : (!v.DestinyObtained ? new Color(0.32f, 0.33f, 0.38f, 0.9f)
                    : (v.IsEmpty ? new Color(glow.r, glow.g, glow.b, 0.65f) : glow)));
            outer.Add(diamond);

            var tex = cd != null ? Resources.Load<Texture2D>(cd.IconResourcePath) : null;
            var img = new VisualElement { name = "destiny_socket_icon", pickingMode = PickingMode.Ignore };
            img.style.width = size * 0.66f; img.style.height = size * 0.66f;
            if (tex != null)
            {
                img.style.backgroundImage = new StyleBackground(tex);
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                // silhueta (não obtido) · fantasma (obtido, vazio) · aceso (engastado)
                img.style.unityBackgroundImageTintColor = !v.DestinyObtained
                    ? new Color(0.05f, 0.05f, 0.07f, 0.92f)
                    : (v.IsEmpty ? new Color(1f, 1f, 1f, 0.32f) : Color.white);
            }
            outer.Add(img);

            if (!v.DestinyObtained)
            {
                var lkIcon = CosmicUi.CreateInlineImageIcon("Textures/UI/Login/icon_login_lock", Mathf.Max(12f, size * 0.36f), "destiny_socket_lock_icon");
                if (lkIcon != null)
                {
                    lkIcon.style.position = Position.Absolute;
                    outer.Add(lkIcon);
                }
            }
            else if (v.IsEmpty)
            {
                var plus = new Label("+") { pickingMode = PickingMode.Ignore };
                plus.style.position = Position.Absolute;
                plus.style.fontSize = size * 0.42f;
                plus.style.unityFontStyleAndWeight = FontStyle.Bold;
                plus.style.color = new Color(glow.r, glow.g, glow.b, 1f);
                plus.style.unityTextAlign = TextAnchor.MiddleCenter;
                outer.Add(plus);
            }
            return outer;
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
                    ? GT($"{maxSlots} encaixes de gema (despertam nos Nv. 15/30/50/70/85) — equipe para engastar", $"{maxSlots} gem sockets (awaken at Lv. 15/30/50/70/85) — equip to socket")
                    : GT($"{maxSlots} encaixe(s) de gema — equipe o item para engastar", $"{maxSlots} gem socket(s) — equip the item to socket gems"), cosmicCol, false));
                return;
            }

            var views = GemSocketRules.GetSocketViews(_unit, hostSlot);
            var parts = new List<string>(views.Count);
            int filled = 0;
            foreach (var v in views)
            {
                if (!v.Unlocked) parts.Add($"Nv.{v.UnlockLevel}");
                else if (v.IsEmpty) parts.Add(GT("◇ vazio", "◇ empty"));
                else { filled++; parts.Add("◆ " + GemSocketRules.GemName(v.GemItemId, GemUiPt)); }
            }
            lines.Add((GT($"Encaixes ({filled}/{views.Count}): ", $"Sockets ({filled}/{views.Count}): ") + string.Join(" · ", parts), cosmicCol, true));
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
            var premiumLock = BuildMenuGemPremiumLockBanner();
            if (premiumLock != null) parent.Add(premiumLock);
            bool menuLocked = premiumLock != null;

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
                row.style.paddingLeft = 10; row.style.paddingRight = 10; row.style.paddingTop = 8; row.style.paddingBottom = 8;
                row.style.marginBottom = 6;
                SetBorderWidth(row.style, 1f);
                SetBorderColor(row.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.45f));
                SetBorderRadius(row.style, 8f);
                row.Add(BuildMiniEquipIcon(itemId, def, 64f));

                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.marginLeft = 4;
                string rawSlotName = EquipmentManager.GetSlotDisplayName(slot);
                string hostSlotText = def.IsHistorical
                    ? HistoricalInventoryLocalization.FormatEquipmentCategoryLabel(def, UiLang)
                    : (UiLang == GameLanguage.BR ? rawSlotName : MultiLanguageTextCatalog.Translate(rawSlotName, UiLang));
                string hostItemName = def.IsHistorical
                    ? HistoricalInventoryLocalization.GetItemName(def, UiLang)
                    : def.Name;
                var nm = new Label($"{hostSlotText} — {hostItemName}") { pickingMode = PickingMode.Ignore };
                if (def.IsHistorical) nm.userData = PreLocalizedText.Marker;
                nm.style.fontSize = 14f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = def.IsHistorical
                    ? new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f)
                    : GetTierHighlightColor(def.RarityTier);
                nm.style.whiteSpace = WhiteSpace.Normal;
                col.Add(nm);
                if (def.IsHistorical)
                    SetBorderColor(row.style, new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 0.72f));
                var pips = new VisualElement { pickingMode = PickingMode.Ignore };
                pips.style.flexDirection = FlexDirection.Row;
                pips.style.marginTop = 5;
                foreach (var v in views)
                {
                    var p = BuildSocketPip(v, 30f, false);
                    p.pickingMode = PickingMode.Ignore;
                    pips.Add(p);
                }
                col.Add(pips);
                row.Add(col);

                var btn = new Button(() => OpenGemSocketOverlay(slot, -1))
                {
                    text = menuLocked ? GT("VER PREMIUM", "VIEW PREMIUM") : GT("ENGASTAR", "SOCKET"),
                    tooltip = menuLocked ? GT(GemWorkbenchAccess.DwarfHintPt, GemWorkbenchAccess.DwarfHintEn) : null,
                };
                StyleGemButton(btn, menuLocked ? new Color(0.84f, 0.68f, 1f, 1f) : CosmicTheme.Cyan, false, isPremium: menuLocked);
                row.Add(btn);
                row.RegisterCallback<PointerEnterEvent>(_ => row.style.backgroundColor = GemCardHoverBg);
                row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = GemCardSolidBg);
                parent.Add(row);
                if (slot == EquipmentSlot.Weapon && DestinyCrystalGems.IsSwordOfDestiny(itemId))
                    parent.Add(BuildDestinySocketsRow());
            }

            if (!DestinyCrystalGems.IsSwordOfDestiny(EquipmentManager.GetEquippedItemId(_unit, EquipmentSlot.Weapon)))
            {
                int owned = 0;
                var party = GemPartyUnits();
                foreach (var cd in PlanetDiscover.Core.Story.DestinyCrystalCatalog.All)
                    if (DestinyCrystalGems.IsObtained(cd.CrystalId, _inventory, party)) owned++;
                if (owned > 0)
                {
                    var hint = new Label(GT($"◆ Você possui {owned}/7 Cristais do Destino. Equipe a Espada do Destino neste herói para engastá-los nos 7 encaixes do destino.",
                                            $"◆ You own {owned}/7 Destiny Crystals. Equip the Sword of Destiny on this hero to socket them into its 7 Destiny sockets."));
                    hint.name = "destiny_needs_sword_hint";
                    hint.style.whiteSpace = WhiteSpace.Normal;
                    hint.style.fontSize = 12.5f;
                    hint.style.color = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
                    hint.style.backgroundColor = GemCardSolidBg;
                    hint.style.paddingLeft = 8; hint.style.paddingRight = 8; hint.style.paddingTop = 6; hint.style.paddingBottom = 6;
                    hint.style.marginBottom = 5;
                    SetBorderWidth(hint.style, 1f);
                    SetBorderColor(hint.style, new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 0.60f));
                    SetBorderRadius(hint.style, 6f);
                    parent.Add(hint);
                }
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

        /// <summary>Fileira dos 7 encaixes do destino (em forma de cristal) logo abaixo da Espada do Destino.</summary>
        private VisualElement BuildDestinySocketsRow()
        {
            var views = GemSocketRules.GetDestinySocketViews(_unit, _inventory, GemPartyUnits());
            int filled = 0, obtained = 0;
            foreach (var v in views) { if (!v.IsEmpty) filled++; if (v.DestinyObtained) obtained++; }

            var histRose = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            var histGold = new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 1f);

            var box = new VisualElement { name = "destiny_sockets_row" };
            box.style.backgroundColor = new Color(0.028f, 0.028f, 0.028f, 1f);
            box.style.paddingLeft = 10; box.style.paddingRight = 10; box.style.paddingTop = 7; box.style.paddingBottom = 8;
            box.style.marginTop = -2; box.style.marginBottom = 7; box.style.marginLeft = 18;
            SetBorderWidth(box.style, 1.5f);
            SetBorderColor(box.style, new Color(histRose.r, histRose.g, histRose.b, 0.78f));
            SetBorderRadius(box.style, 8f);

            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.alignItems = Align.Center;
            var t = new Label(GT($"◆ CRISTAIS DO DESTINO — {filled}/7 engastados · {obtained}/7 obtidos", $"◆ DESTINY CRYSTALS — {filled}/7 socketed · {obtained}/7 obtained"));
            t.name = "destiny_sockets_title";
            t.style.fontSize = 13f;
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            t.style.color = histGold;
            t.style.whiteSpace = WhiteSpace.Normal;
            t.style.flexShrink = 1;
            head.Add(t);
            var btn = new Button(() => OpenDestinySocketOverlay(-1)) { name = "destiny_sockets_open", text = GT("CRISTAIS ▸", "CRYSTALS ▸") };
            StyleGemButton(btn, histRose, false);
            head.Add(btn);
            box.Add(head);

            var pips = new VisualElement { name = "destiny_sockets_pips" };
            pips.style.flexDirection = FlexDirection.Row;
            pips.style.flexWrap = Wrap.Wrap;
            pips.style.marginTop = 5;
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                var p = BuildSocketPip(v, 38f, false);
                p.tooltip = DescribeSocketView(v);
                int pos = i;
                p.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    evt.StopPropagation();
                    OpenDestinySocketOverlay(pos);
                });
                pips.Add(p);
            }
            box.Add(pips);

            if (filled > 0)
            {
                var m = DestinyCrystalGems.EvaluateActive(_unit);
                var eff = new Label(GT($"Ressonância ativa: {m.ActiveCount} cristal(is)", $"Active resonance: {m.ActiveCount} crystal(s)")
                                    + (m.FullAwakening ? GT(" · DESPERTAR COMPLETO", " · FULL AWAKENING") : ""));
                eff.style.fontSize = 11.5f;
                eff.style.color = CosmicTheme.Cyan;
                eff.style.marginTop = 3;
                box.Add(eff);
            }
            return box;
        }

        /// <summary>Cristais do Destino na bolsa (históricos, únicos, ligados à história — 0 kg, 0 espaços, não combinam, não vendem, não descartam).</summary>
        private void BuildDestinyCrystalBagSection(VisualElement parent)
        {
            if (parent == null || _inventory == null) return;
            var owned = new List<PlanetDiscover.Core.Story.DestinyCrystalDefinition>();
            foreach (var cd in DestinyCrystalGems.OrderedBySocket())
                if (_inventory.GetCount(cd.CrystalId) > 0) owned.Add(cd);
            if (owned.Count == 0) return;

            var histRose = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            var histGold = new Color(HistoricalItemRules.AccentR, HistoricalItemRules.AccentG, HistoricalItemRules.AccentB, 1f);

            var header = new Label(GT($"◆ CRISTAIS DO DESTINO NA BOLSA ({owned.Count})", $"◆ DESTINY CRYSTALS IN BAG ({owned.Count})"));
            header.name = "destiny_bag_title";
            header.style.fontSize = 13.5f;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = histRose;
            header.style.marginTop = 10;
            header.style.marginBottom = 4;
            parent.Add(header);

            bool hasSword = DestinyCrystalGems.IsSwordOfDestiny(EquipmentManager.GetEquippedItemId(_unit, EquipmentSlot.Weapon));
            foreach (var cd in owned)
            {
                bool isSelected = string.Equals(_selectedGemIdForSocket, cd.CrystalId, StringComparison.OrdinalIgnoreCase);
                var glow = new Color(cd.GlowR, cd.GlowG, cd.GlowB, 1f);
                var row = new VisualElement { name = $"destiny_bag_{cd.CrystalId}" };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.backgroundColor = isSelected ? GemCardHoverBg : GemCardSolidBg;
                row.style.paddingLeft = 10; row.style.paddingRight = 12; row.style.paddingTop = 9; row.style.paddingBottom = 9;
                row.style.marginBottom = 7;
                SetBorderWidth(row.style, isSelected ? 2f : 1.5f);
                SetBorderColor(row.style, isSelected ? CosmicTheme.Gold : new Color(histRose.r, histRose.g, histRose.b, 0.78f));
                SetBorderRadius(row.style, 9f);

                var tex = Resources.Load<Texture2D>(cd.IconResourcePath);
                var vitrine = BuildGemShowcaseVitrine(tex, 92f, glow, selected: isSelected, tierBadge: "★", qtyBadge: "×1");
                vitrine.style.marginRight = 12;
                row.Add(vitrine);

                var col = new VisualElement();
                col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0; col.style.marginRight = 10;
                var nm = new Label(LocalizedDestinyCrystalName(cd.CrystalId)) { userData = PreLocalizedText.Marker };
                nm.style.fontSize = 15f; nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = histRose;
                nm.style.whiteSpace = WhiteSpace.Normal;
                col.Add(nm);
                int socketPos = cd.SwordSocketSlotIndex + 1;
                var kind = new Label(HistoricalInventoryLocalization.FormatCrystalSocketedBadge(socketPos, DestinyCrystalGems.SocketCount, UiLang))
                {
                    userData = PreLocalizedText.Marker
                };
                kind.style.fontSize = 11.5f; kind.style.color = histGold; kind.style.marginTop = 2; kind.style.whiteSpace = WhiteSpace.Normal;
                col.Add(kind);
                var eff = new Label(string.Join(" · ", HistoricalInventoryLocalization.GetCrystalEffectLines(cd.CrystalId, UiLang)))
                {
                    userData = PreLocalizedText.Marker
                };
                eff.style.fontSize = 12.5f; eff.style.unityFontStyleAndWeight = FontStyle.Bold; eff.style.whiteSpace = WhiteSpace.Normal; eff.style.color = CosmicTheme.Cyan; eff.style.marginTop = 4;
                col.Add(eff);
                row.Add(col);

                if (hasSword)
                {
                    int pos = cd.SwordSocketSlotIndex;
                    var btn = new Button(() => OpenDestinySocketOverlay(pos)) { text = GT("ENGASTAR ▸", "SOCKET ▸") };
                    StyleGemButton(btn, histGold, false);
                    row.Add(btn);
                }
                parent.Add(row);
            }
        }

        // =========================================================================
        // 4) Janela de engaste
        // =========================================================================
        public void OpenGemSocketOverlay(EquipmentSlot slot, int socketIndex = -1) => OpenGemOverlayInternal(slot, socketIndex, false);

        /// <summary>Abre a janela nos 7 encaixes do destino da Espada do Destino (posição 0..6 na ordem SwordSocketSlotIndex).</summary>
        public void OpenDestinySocketOverlay(int destinySocketPosition = -1) => OpenGemOverlayInternal(EquipmentSlot.Weapon, destinySocketPosition, true);

        private void OpenGemOverlayInternal(EquipmentSlot slot, int socketIndex, bool destiny)
        {
            if (_overlay == null || _unit == null) return;
            CloseItemContextMenu();
            HideHoverComparisonTooltip();
            _gemOverlaySlot = slot;
            _gemOverlayDestiny = destiny;
            var views = OverlayViews();
            if (socketIndex < 0 || socketIndex >= views.Count)
            {
                socketIndex = 0;
                for (int i = 0; i < views.Count; i++) if (IsSocketSelectable(views[i]) && views[i].IsEmpty) { socketIndex = i; break; }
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
                _gemOverlayBackdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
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
            _gemOverlayDestiny = false;
        }

        public void SelectGemSocketInOverlay(int socketIndex)
        {
            if (!IsGemSocketOverlayOpen) return;
            var views = OverlayViews();
            if (views.Count == 0) return;
            _gemOverlaySocket = Mathf.Clamp(socketIndex, 0, views.Count - 1);
            var gemsForSocket = CollectBagGems();
            if (!gemsForSocket.Exists(g => string.Equals(g.itemId, _gemOverlayGemId, StringComparison.OrdinalIgnoreCase)))
                _gemOverlayGemId = gemsForSocket.Count > 0 ? gemsForSocket[0].itemId : null;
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
            if (!PassMenuGemGate(GemWorkbenchOperation.Socket)) return false;
            var r = GemSocketRules.TrySocket(_unit, _gemOverlaySlot, OverlayRealSocketIndex(), _gemOverlayGemId, _inventory);
            if (r.Success) GemWorkbenchAccess.RecordMutation(GemWorkbenchVenue.MenuAnywhere);
            ApplyGemResult(r);
            return r.Success;
        }

        /// <summary>REMOVER: devolve a gema do encaixe selecionado à bolsa.</summary>
        public bool RemoveGemInOverlay()
        {
            if (!IsGemSocketOverlayOpen || _unit == null) return false;
            if (!PassMenuGemGate(GemWorkbenchOperation.Unsocket)) return false;
            var r = GemSocketRules.TryUnsocket(_unit, _gemOverlaySlot, OverlayRealSocketIndex(), _inventory);
            if (r.Success) GemWorkbenchAccess.RecordMutation(GemWorkbenchVenue.MenuAnywhere);
            ApplyGemResult(r);
            return r.Success;
        }

        /// <summary>
        /// Regra Premium: engastar/remover/fundir pelo menu do herói é exclusivo Premium; sem Premium,
        /// só no Anão (Oficina do Anão, Sala de Máquinas, Deck 02). Mostra o motivo e não mexe em nada.
        /// </summary>
        private bool PassMenuGemGate(GemWorkbenchOperation op)
        {
            var d = GemWorkbenchAccess.Check(GemWorkbenchVenue.MenuAnywhere, op);
            if (d.Allowed) return true;
            string msg = d.Message(GemUiPt);
            if (IsGemSocketOverlayOpen)
            {
                SetGemOverlayStatus(msg, true);
                RebuildGemSocketOverlay();
            }
            _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 3.2f);
            return false;
        }

        /// <summary>Faixa "Engaste pelo menu · exclusivo Premium" com a dica do Anão (só para quem não é Premium).</summary>
        private VisualElement BuildMenuGemPremiumLockBanner()
        {
            if (!GemWorkbenchAccess.IsMenuLocked()) return null;
            var box = new VisualElement { name = "gem_menu_premium_lock" };
            box.style.backgroundColor = new Color(0.050f, 0.050f, 0.050f, 1f);
            box.style.paddingLeft = 12; box.style.paddingRight = 12; box.style.paddingTop = 8; box.style.paddingBottom = 9;
            box.style.marginBottom = 8;
            SetBorderWidth(box.style, 1f);
            SetBorderColor(box.style, new Color(0.85f, 0.66f, 1f, 0.75f));
            SetBorderRadius(box.style, 8f);
            box.style.borderLeftWidth = 4f;
            box.style.borderLeftColor = CosmicTheme.Gold;
            var t = new Label(GT(GemWorkbenchAccess.LockedTitlePt, GemWorkbenchAccess.LockedTitleEn));
            t.style.fontSize = 13.5f;
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            t.style.color = CosmicTheme.Gold;
            t.style.whiteSpace = WhiteSpace.Normal;
            box.Add(t);
            var d = new Label(GT(GemWorkbenchAccess.DwarfHintPt, GemWorkbenchAccess.DwarfHintEn));
            d.style.fontSize = 12.5f;
            d.style.color = new Color(0.90f, 0.86f, 1f, 1f);
            d.style.whiteSpace = WhiteSpace.Normal;
            d.style.marginTop = 3;
            box.Add(d);
            return box;
        }

        private void ApplyGemResult(GemSocketResult r)
        {
            string msg = GemSocketRules.FormatResult(r, GameSettingsManager.CurrentLanguage);
            SetGemOverlayStatus(msg, !r.Success);
            if (r.Success)
            {
                if (r.Code == GemSocketResultCode.Removed)
                {
                    GameAudioManager.PlaySfxResourceGlobal("Audio/SFX/mystic_general/gen_ui_gem_unsocket", 0.85f);
                }
                else
                {
                    GameAudioManager.PlaySfxResourceGlobal(
                        DestinyCrystalGems.IsDestinySocketIndex(r.SocketIndex)
                            ? "Audio/SFX/mystic_general/gen_ui_gem_destiny_socket"
                            : "Audio/SFX/mystic_general/gen_ui_gem_socket",
                        0.90f);
                }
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
                    var views = OverlayViews();
                    for (int i = 0; i < views.Count; i++)
                        if (IsSocketSelectable(views[i]) && views[i].IsEmpty) { _gemOverlaySocket = i; break; }
                    var nextGems = CollectBagGems();
                    _gemOverlayGemId = nextGems.Count > 0 ? nextGems[0].itemId : null;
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
            if (_inventory == null) return list;
            if (_gemOverlayDestiny)
            {
                // Encaixe do destino: só o cristal correspondente (se estiver na bolsa / compartimento histórico).
                var dv = OverlayViews();
                if (dv.Count > 0)
                {
                    var v = dv[Mathf.Clamp(_gemOverlaySocket, 0, dv.Count - 1)];
                    int q = _inventory.GetCount(v.DestinyCrystalId);
                    var cdef = ItemCatalog.Get(v.DestinyCrystalId);
                    if (q > 0 && cdef != null) list.Add((v.DestinyCrystalId, cdef, q, 7));
                }
                return list;
            }
            if (_inventory.Stacks == null) return list;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var st in _inventory.Stacks)
            {
                if (st == null || st.Quantity <= 0 || string.IsNullOrEmpty(st.ItemId) || !GemSocketManager.TryParseGemId(st.ItemId, out _, out int tier)) continue;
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
            var views = OverlayViews();
            if (views.Count > 0) _gemOverlaySocket = Mathf.Clamp(_gemOverlaySocket, 0, views.Count - 1);
            var sel = views.Count > 0 ? views[_gemOverlaySocket] : null;
            int selRealIndex = sel != null ? sel.Index : -1;
            bool destinyMode = _gemOverlayDestiny;
            var gems = CollectBagGems();

            var panel = new VisualElement { name = "gem_socket_overlay_panel" };
            _gemOverlayPanel = panel;
            panel.style.width = Length.Percent(94);
            panel.style.maxWidth = 1320;
            panel.style.maxHeight = Length.Percent(92);
            panel.style.backgroundColor = GemPanelSolidBg;
            panel.style.paddingLeft = 18; panel.style.paddingRight = 18; panel.style.paddingTop = 14; panel.style.paddingBottom = 14;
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
            var title = new Label(destinyMode
                ? GT("◆ CRISTAIS DO DESTINO — ESPADA DO DESTINO", "◆ DESTINY CRYSTALS — SWORD OF DESTINY")
                : GT("✦ ENGASTE DE GEMAS", "✦ GEM SOCKETING"));
            title.name = "gem_overlay_title";
            title.style.fontSize = 20f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = destinyMode
                ? new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f)
                : CosmicTheme.Gold;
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
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;
            body.style.marginTop = 8;

            // Coluna 1: item + encaixes
            var colItem = BuildGemOverlayColumn("gem_overlay_col_item", 275f, 1f);
            var itemHead = new VisualElement();
            itemHead.style.flexDirection = FlexDirection.Row;
            itemHead.style.alignItems = Align.Center;
            if (hostDef != null) itemHead.Add(BuildMiniEquipIcon(hostId, hostDef, 100f));
            var itemTxt = new VisualElement();
            itemTxt.style.flexShrink = 1;
            itemTxt.style.flexGrow = 1;
            var itemName = new Label(hostDef != null
                ? (hostDef.IsHistorical ? HistoricalInventoryLocalization.GetItemName(hostDef, UiLang) : hostDef.Name)
                : GT("Nenhum item equipado", "No item equipped"));
            if (hostDef != null && hostDef.IsHistorical) itemName.userData = PreLocalizedText.Marker;
            itemName.style.fontSize = 16f;
            itemName.style.unityFontStyleAndWeight = FontStyle.Bold;
            itemName.style.whiteSpace = WhiteSpace.Normal;
            itemName.style.color = hostDef != null
                ? (hostDef.IsHistorical
                    ? new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f)
                    : GetTierHighlightColor(hostDef.RarityTier))
                : CosmicTheme.TextMuted;
            itemTxt.Add(itemName);
            var slotLbl = new Label(hostDef != null && hostDef.IsHistorical
                ? HistoricalInventoryLocalization.FormatEquipmentCategoryLabel(hostDef, UiLang)
                : EquipmentManager.GetSlotDisplayName(_gemOverlaySlot));
            if (hostDef != null && hostDef.IsHistorical) slotLbl.userData = PreLocalizedText.Marker;
            slotLbl.style.fontSize = 12.5f;
            slotLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            slotLbl.style.color = CosmicTheme.TextBody;
            itemTxt.Add(slotLbl);
            int freeCount = 0, filledCount = 0;
            foreach (var v in views) { if (v.Unlocked && v.IsEmpty) freeCount++; if (!v.IsEmpty) filledCount++; }
            int obtainedCount = 0;
            foreach (var v in views) if (v.DestinyObtained) obtainedCount++;
            var sockCount = new Label(destinyMode
                ? PickGemLang(
                    $"Encaixes do destino: {filledCount}/7 engastados · {obtainedCount}/7 obtidos",
                    $"Encaixes do destino: {filledCount}/7 engastados · {obtainedCount}/7 obtidos",
                    $"Destiny sockets: {filledCount}/7 socketed · {obtainedCount}/7 obtained",
                    $"Châsses du destin : {filledCount}/7 serties · {obtainedCount}/7 obtenus",
                    $"Schicksalsfassungen: {filledCount}/7 eingesetzt · {obtainedCount}/7 erhalten",
                    $"命运镶孔：已镶嵌 {filledCount}/7 · 已获得 {obtainedCount}/7",
                    $"مقابس القدر: {filledCount}/7 مركّبة · {obtainedCount}/7 تم الحصول عليها")
                : GT($"Encaixes: {filledCount} ocupado(s) · {freeCount} livre(s)", $"Sockets: {filledCount} filled · {freeCount} free"));
            if (destinyMode) sockCount.userData = PreLocalizedText.Marker;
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
            for (int vi = 0; vi < views.Count; vi++)
            {
                var v = views[vi];
                var wrap = new VisualElement();
                wrap.style.alignItems = Align.Center;
                wrap.style.marginLeft = 4; wrap.style.marginRight = 4; wrap.style.marginBottom = 4;
                var pip = BuildSocketPip(v, destinyMode ? 48f : 56f, v.Index == selRealIndex);
                pip.name = $"gem_overlay_socket_{v.Index}";
                pip.style.marginRight = 0;
                pip.tooltip = DescribeSocketView(v);
                int pos = vi;
                pip.RegisterCallback<PointerDownEvent>(evt => { if (evt.button == 0) { evt.StopPropagation(); SelectGemSocketInOverlay(pos); } });
                wrap.Add(pip);
                var num = new Label($"{v.DisplayNumber}") { pickingMode = PickingMode.Ignore };
                num.style.fontSize = 12f;
                num.style.unityFontStyleAndWeight = FontStyle.Bold;
                num.style.color = v.Index == selRealIndex ? CosmicTheme.Gold : CosmicTheme.TextMuted;
                wrap.Add(num);
                sockRow.Add(wrap);
            }
            colItem.Add(sockRow);

            var selInfo = new Label(sel != null && sel.IsDestiny
                ? DescribeDestinySelection(sel)
                : sel == null
                ? (destinyMode ? PickGemLang(
                        "Equipe a Espada do Destino para usar os encaixes do destino.",
                        "Equipa a Espada do Destino para usar os encaixes do destino.",
                        "Equip the Sword of Destiny to use its Destiny sockets.",
                        "Équipez l'Épée du Destin pour utiliser ses châsses du destin.",
                        "Rüste das Schwert des Schicksals aus, um seine Schicksalsfassungen zu nutzen.",
                        "请装备命运之剑以使用命运镶孔。",
                        "جهّز سيف القدر لاستخدام مقابس القدر الخاصة به.")
                               : GT("Este item não possui encaixes.", "This item has no sockets."))
                : (!sel.Unlocked
                    ? GT($"Encaixe {sel.Index + 1} desperta no Nv. {sel.UnlockLevel} (atual: Nv.{_unit.Level}).", $"Socket {sel.Index + 1} awakens at Lv. {sel.UnlockLevel} (current: Lv.{_unit.Level}).")
                    : (sel.IsEmpty
                        ? GT($"Encaixe {sel.Index + 1}: vazio", $"Socket {sel.Index + 1}: empty")
                        : GT($"Encaixe {sel.Index + 1}: ", $"Socket {sel.Index + 1}: ") + GemSocketRules.GemName(sel.GemItemId, GemUiPt))));
            if (destinyMode) selInfo.userData = PreLocalizedText.Marker;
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
                var curBonus = new Label(sel.IsDestiny
                    ? string.Join(" · ", HistoricalInventoryLocalization.GetCrystalEffectLines(sel.GemItemId, UiLang))
                    : (gd != null ? GemSocketManager.BuildGemShortBonusText(gd) : ""));
                if (sel.IsDestiny) curBonus.userData = PreLocalizedText.Marker;
                curBonus.style.whiteSpace = WhiteSpace.Normal;
                curBonus.style.fontSize = 12.5f;
                curBonus.style.color = CosmicTheme.Gold;
                curBonus.style.unityTextAlign = TextAnchor.MiddleCenter;
                colItem.Add(curBonus);
            }
            var rule = new Label(destinyMode
                ? PickGemLang(
                    "Cada encaixe do destino aceita só o seu cristal. Remover é grátis e devolve o cristal à bolsa. Cristais do Destino são únicos e não entram em encaixes comuns.",
                    "Cada encaixe do destino aceita só o seu cristal. Remover é grátis e devolve o cristal à bolsa. Cristais do Destino são únicos e não entram em encaixes comuns.",
                    "Each Destiny socket only accepts its own crystal. Removing is free and returns the crystal to your bag. Destiny Crystals are unique and never fit normal sockets.",
                    "Chaque châsse du destin n'accepte que son propre cristal. Le retrait est gratuit et renvoie le cristal dans votre sac. Les Cristaux du Destin sont uniques et ne s'insèrent jamais dans des châsses ordinaires.",
                    "Jede Schicksalsfassung akzeptiert nur ihren eigenen Kristall. Das Entfernen ist kostenlos und legt den Kristall zurück in den Rucksack. Schicksalskristalle sind einzigartig und passen nie in normale Fassungen.",
                    "每个命运镶孔仅接受对应水晶。卸下免费且水晶会回到背包。命运水晶为唯一物品，无法放入普通镶孔。",
                    "كل مقبس قدر يقبل بلورته الخاصة فقط. الإزالة مجانية وتعيد البلورة إلى الحقيبة. بلورات القدر فريدة ولا تركب في المقابس العادية.")
                : GT("Remover devolve a gema intacta à bolsa. Trocar devolve a anterior. Desequipar o item devolve todas as gemas dele.",
                     "Removing returns the gem intact to your bag. Replacing returns the previous gem. Unequipping the item returns all its gems."));
            if (destinyMode) rule.userData = PreLocalizedText.Marker;
            rule.style.whiteSpace = WhiteSpace.Normal;
            rule.style.fontSize = 11.5f;
            rule.style.color = CosmicTheme.TextMuted;
            rule.style.marginTop = 10;
            colItem.Add(rule);
            body.Add(colItem);

            // Coluna 2: gemas da bolsa (layout adaptativo AAA para máximo aproveitamento do espaço e arte da gema bem grande)
            var colGems = BuildGemOverlayColumn("gem_overlay_col_gems", 345f, 1.45f);
            var gTitle = new Label(destinyMode
                ? PickGemLang(
                    $"CRISTAL PARA ESTE ENCAIXE ({gems.Count})",
                    $"CRISTAL PARA ESTE ENCAIXE ({gems.Count})",
                    $"CRYSTAL FOR THIS SOCKET ({gems.Count})",
                    $"CRISTAL POUR CETTE CHÂSSE ({gems.Count})",
                    $"KRISTALL FÜR DIESE FASSUNG ({gems.Count})",
                    $"此镶孔可用水晶 ({gems.Count})",
                    $"البلورة لهذا المقبس ({gems.Count})")
                : GT($"GEMAS NA BOLSA ({gems.Count})", $"GEMS IN BAG ({gems.Count})"));
            if (destinyMode) gTitle.userData = PreLocalizedText.Marker;
            gTitle.style.fontSize = 14.5f;
            gTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            gTitle.style.color = CosmicTheme.Cyan;
            gTitle.style.letterSpacing = 0.6f;
            gTitle.style.marginBottom = 8;
            colGems.Add(gTitle);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "gem_overlay_gem_list" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 140;
            scroll.style.maxHeight = 450;
            if (gems.Count == 1)
                scroll.contentContainer.style.flexGrow = 1;
            if (gems.Count == 0)
            {
                var none = new Label(destinyMode
                    ? DescribeDestinyBagEmpty(sel)
                    : GT("Você não tem gemas na bolsa. Gemas caem de baús, chefes e da Forja (combinação 2→1). Cristais do Destino vão nos encaixes do destino da Espada do Destino.",
                         "You have no gems in your bag. Gems drop from chests, bosses and the Forge (2→1 fusion). Destiny Crystals go into the Sword of Destiny's Destiny sockets."));
                none.name = "gem_overlay_gem_list_empty";
                none.style.whiteSpace = WhiteSpace.Normal;
                none.style.fontSize = 13f;
                none.style.color = CosmicTheme.TextBody;
                scroll.Add(none);
            }
            foreach (var g in gems)
                scroll.Add(BuildOverlayGemCard(g.itemId, g.def, g.qty, g.tier, gems.Count));
            colGems.Add(scroll);
            body.Add(colGems);

            // Coluna 3: prévia + ações
            var colPrev = BuildGemOverlayColumn("gem_overlay_col_preview", 265f, 1f);
            var pTitle = new Label(PickGemLang(
                "PRÉVIA DE ATRIBUTOS",
                "PRÉVIA DE ATRIBUTOS",
                "STAT PREVIEW",
                "APERÇU DES STATS",
                "WERTEVORSCHAU",
                "属性预览",
                "معاينة الإحصائيات"))
            {
                userData = PreLocalizedText.Marker
            };
            pTitle.style.fontSize = 14f;
            pTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            pTitle.style.color = CosmicTheme.Cyan;
            pTitle.style.marginBottom = 6;
            colPrev.Add(pTitle);

            bool canSocket = IsSocketSelectable(sel) && !string.IsNullOrEmpty(_gemOverlayGemId)
                             && !string.Equals(sel.GemItemId, _gemOverlayGemId, StringComparison.OrdinalIgnoreCase)
                             && gems.Exists(g => string.Equals(g.itemId, _gemOverlayGemId, StringComparison.OrdinalIgnoreCase));
            bool canRemove = sel != null && sel.Unlocked && !sel.IsEmpty;
            if (canSocket)
            {
                var lines = GemSocketRules.PreviewChange(_unit, _gemOverlaySlot, selRealIndex, _gemOverlayGemId);
                colPrev.Add(BuildGemPreviewTable(lines, "gem_overlay_preview_table"));
                if (DestinyCrystalGems.IsDestinyCrystal(_gemOverlayGemId)) colPrev.Add(BuildDestinyEffectBox(_gemOverlayGemId, true));
            }
            else if (canRemove)
            {
                var lab = new Label(PickGemLang(
                    "Se remover:",
                    "Se remover:",
                    "If removed:",
                    "Si retiré :",
                    "Bei Entfernung:",
                    "若卸下：",
                    "عند الإزالة:"))
                {
                    userData = PreLocalizedText.Marker
                };
                lab.style.fontSize = 12.5f; lab.style.color = CosmicTheme.TextMuted; lab.style.unityFontStyleAndWeight = FontStyle.Bold;
                colPrev.Add(lab);
                colPrev.Add(BuildGemPreviewTable(GemSocketRules.PreviewChange(_unit, _gemOverlaySlot, selRealIndex, null), "gem_overlay_preview_table"));
                if (sel.IsDestiny) colPrev.Add(BuildDestinyEffectBox(sel.GemItemId, false));
            }
            else
            {
                var hint = new Label(destinyMode
                    ? PickGemLang(
                        "Escolha um encaixe livre e um cristal para ver o ganho de atributos.",
                        "Escolha um encaixe livre e um cristal para ver o ganho de atributos.",
                        "Pick a free socket and a crystal to preview the stat gain.",
                        "Choisissez une châsse libre et un cristal pour voir le gain de stats.",
                        "Wähle eine freie Fassung und einen Kristall für die Wertevorschau.",
                        "选择一个空闲镶孔和水晶以预览属性加成。",
                        "اختر مقبساً فارغاً وبلورة لمعاينة زيادة الإحصائيات.")
                    : PickGemLang(
                        "Escolha um encaixe livre e uma gema para ver o ganho de atributos.",
                        "Escolha um encaixe livre e uma gema para ver o ganho de atributos.",
                        "Pick a free socket and a gem to preview the stat gain.",
                        "Choisissez une châsse libre et une gemme pour voir le gain de stats.",
                        "Wähle eine freie Fassung und einen Edelstein für die Wertevorschau.",
                        "选择一个空闲镶孔和宝石以预览属性加成。",
                        "اختر مقبساً فارغاً وجوهرة لمعاينة زيادة الإحصائيات."))
                {
                    userData = PreLocalizedText.Marker
                };
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.fontSize = 13f;
                hint.style.color = CosmicTheme.TextBody;
                colPrev.Add(hint);
            }

            var actions = new VisualElement { name = "gem_overlay_actions" };
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.flexWrap = Wrap.Wrap;
            actions.style.marginTop = 12;
            string confirmText = sel != null && !sel.IsEmpty && !sel.IsDestiny
                ? PickGemLang(
                    "CONFIRMAR TROCA [Enter]",
                    "CONFIRMAR TROCA [Enter]",
                    "CONFIRM SWAP [Enter]",
                    "CONFIRMER ÉCHANGE [Entrée]",
                    "TAUSCH BESTÄTIGEN [Enter]",
                    "确认替换 [Enter]",
                    "تأكيد الاستبدال [Enter]")
                : PickGemLang(
                    "ENGASTAR [Enter]",
                    "ENGASTAR [Enter]",
                    "SOCKET [Enter]",
                    "SERTIR [Entrée]",
                    "EINSETZEN [Enter]",
                    "镶嵌 [Enter]",
                    "تركيب [Enter]");
            var confirm = new Button(() => ConfirmGemSocketOverlay())
            {
                name = "gem_overlay_confirm",
                text = confirmText,
                userData = PreLocalizedText.Marker
            };
            StyleGemButton(confirm, CosmicTheme.Gold, true);
            confirm.SetEnabled(canSocket);
            actions.Add(confirm);
            var remove = new Button(() => RemoveGemInOverlay())
            {
                name = "gem_overlay_remove",
                text = PickGemLang(
                    "REMOVER [Del]",
                    "REMOVER [Del]",
                    "REMOVE [Del]",
                    "RETIRER [Suppr]",
                    "ENTFERNEN [Entf]",
                    "卸下 [Del]",
                    "إزالة [Del]"),
                userData = PreLocalizedText.Marker
            };
            StyleGemButton(remove, new Color(1f, 0.55f, 0.55f, 1f), false);
            remove.SetEnabled(canRemove);
            actions.Add(remove);
            colPrev.Add(actions);
            var keys = new Label(PickGemLang(
                "←/→ encaixe · ↑/↓ gema · Enter engasta · Del remove · Esc fecha · duplo clique engasta",
                "←/→ encaixe · ↑/↓ gema · Enter engasta · Del remove · Esc fecha · duplo clique engasta",
                "←/→ socket · ↑/↓ gem · Enter socket · Del remove · Esc close · double-click sockets",
                "←/→ châsse · ↑/↓ gemme · Entrée sertit · Suppr retire · Échap ferme · double-clic sertit",
                "←/→ Fassung · ↑/↓ Edelstein · Enter setzt ein · Entf entfernt · Esc schließt · Doppelklick setzt ein",
                "←/→ 镶孔 · ↑/↓ 宝石 · Enter 镶嵌 · Del 卸下 · Esc 关闭 · 双击镶嵌",
                "←/→ المقبس · ↑/↓ الجوهرة · Enter تركيب · Del إزالة · Esc إغلاق · النقر المزدوج يركّب"))
            {
                userData = PreLocalizedText.Marker
            };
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

        /// <summary>
        /// Card adaptativo AAA da coluna GEMAS NA BOLSA:
        /// - 1 gema: Vitrine Hero Spotlight panorâmica vertical (100% × 236px) ocupando toda a coluna sem espaço morto.
        /// - 2 gemas: 2 cards horizontais amplos com vitrine 148×148.
        /// - 3+ gemas: lista generosa com vitrine 104×104 (>6x área visual do antigo ícone 42×42).
        /// </summary>
        private VisualElement BuildOverlayGemCard(string itemId, ItemDefinition def, int qty, int tier, int totalCount)
        {
            bool isSel = string.Equals(itemId, _gemOverlayGemId, StringComparison.OrdinalIgnoreCase);
            bool isDestiny = DestinyCrystalGems.IsDestinyCrystal(itemId);
            bool singleSpotlight = totalCount == 1;
            bool dualLarge = totalCount == 2;

            Color rarityColor = def != null
                ? (def.IsHistorical
                    ? new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f)
                    : GetTierHighlightColor(def.RarityTier))
                : CosmicTheme.Gold;
            Color gemAccent = ResolveGemVisualAccent(itemId, def);
            Color activeAccent = isSel ? CosmicTheme.Gold : gemAccent;
            float vitrineHeight = singleSpotlight ? 236f : (dualLarge ? 148f : 104f);
            string tierBadge = isDestiny ? "★" : $"T{Mathf.Clamp(tier, 1, 6)}";
            string qtyBadge = $"×{qty}";
            string bonusText = isDestiny
                ? string.Join(" · ", HistoricalInventoryLocalization.GetCrystalEffectLines(itemId, UiLang))
                : (def != null ? GemSocketManager.BuildGemShortBonusText(def) : "");

            var row = new VisualElement { name = $"gem_overlay_gem_{itemId}" };
            row.style.backgroundColor = isSel ? GemCardHoverBg : GemCardSolidBg;
            SetBorderWidth(row.style, isSel ? 2f : 1.5f);
            SetBorderColor(row.style, isSel ? CosmicTheme.Gold : CosmicTheme.WithAlpha(gemAccent, 0.62f));
            SetBorderRadius(row.style, singleSpotlight ? 11f : 9f);

            var tex = ResolveItemIconTexture(itemId);
            var vitrine = BuildGemShowcaseVitrine(tex, vitrineHeight, gemAccent, isSel, tierBadge, qtyBadge, fullWidthBanner: singleSpotlight);
            vitrine.name = "gem_overlay_gem_vitrine";

            if (singleSpotlight)
            {
                row.style.flexDirection = FlexDirection.Column;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.Center;
                row.style.flexGrow = 1;
                row.style.minHeight = 368;
                row.style.paddingLeft = 14; row.style.paddingRight = 14;
                row.style.paddingTop = 14; row.style.paddingBottom = 14;
                row.style.marginBottom = 2;

                vitrine.style.marginBottom = 12;
                row.Add(vitrine);

                var nm = new Label(isDestiny ? LocalizedDestinyCrystalName(itemId) : GemSocketRules.GemName(itemId, GemUiPt)) { pickingMode = PickingMode.Ignore };
                if (isDestiny) nm.userData = PreLocalizedText.Marker;
                nm.style.fontSize = 18.5f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = rarityColor;
                nm.style.textShadow = CosmicUi.Glow(gemAccent, 6f, 0.42f);
                nm.style.unityTextAlign = TextAnchor.MiddleCenter;
                nm.style.whiteSpace = WhiteSpace.Normal;
                nm.style.marginBottom = 8;
                row.Add(nm);

                var bonusBox = BuildGemBonusPlate(bonusText, activeAccent, 14.5f, centered: true, preLocalized: isDestiny);
                bonusBox.style.width = Length.Percent(100);
                bonusBox.style.marginBottom = 8;
                row.Add(bonusBox);

                var hint = new Label(PickGemLang(
                    "✦ Duplo clique ou [Enter] para engastar",
                    "✦ Duplo clique ou [Enter] para engastar",
                    "✦ Double-click or [Enter] to socket",
                    "✦ Double-clic ou [Entrée] pour sertir",
                    "✦ Doppelklick oder [Enter] zum Einsetzen",
                    "✦ 双击或按 [Enter] 镶嵌",
                    "✦ انقر مرتين أو اضغط [Enter] للتركيب"))
                {
                    pickingMode = PickingMode.Ignore,
                    userData = PreLocalizedText.Marker
                };
                hint.style.fontSize = 11.5f;
                hint.style.unityFontStyleAndWeight = FontStyle.Bold;
                hint.style.color = isSel ? CosmicTheme.Gold : CosmicTheme.Cyan;
                hint.style.unityTextAlign = TextAnchor.MiddleCenter;
                hint.style.whiteSpace = WhiteSpace.Normal;
                row.Add(hint);
            }
            else
            {
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.minHeight = dualLarge ? 176 : 118;
                row.style.paddingLeft = dualLarge ? 12 : 10;
                row.style.paddingRight = dualLarge ? 14 : 12;
                row.style.paddingTop = dualLarge ? 12 : 8;
                row.style.paddingBottom = dualLarge ? 12 : 8;
                row.style.marginBottom = dualLarge ? 10 : 8;

                vitrine.style.marginRight = dualLarge ? 14 : 12;
                row.Add(vitrine);

                var txt = new VisualElement { pickingMode = PickingMode.Ignore };
                txt.style.flexGrow = 1;
                txt.style.flexShrink = 1;
                txt.style.minWidth = 0;
                txt.style.justifyContent = Justify.Center;

                var nm = new Label(isDestiny ? LocalizedDestinyCrystalName(itemId) : GemSocketRules.GemName(itemId, GemUiPt)) { pickingMode = PickingMode.Ignore };
                if (isDestiny) nm.userData = PreLocalizedText.Marker;
                nm.style.fontSize = dualLarge ? 16.5f : 15f;
                nm.style.unityFontStyleAndWeight = FontStyle.Bold;
                nm.style.color = rarityColor;
                nm.style.textShadow = CosmicUi.Glow(gemAccent, 5f, 0.35f);
                nm.style.whiteSpace = WhiteSpace.Normal;
                nm.style.marginBottom = dualLarge ? 8 : 6;
                txt.Add(nm);

                var bonusBox = BuildGemBonusPlate(bonusText, activeAccent, dualLarge ? 14f : 13f, centered: false, preLocalized: isDestiny);
                txt.Add(bonusBox);

                if (isSel)
                {
                    var selTag = new Label(PickGemLang(
                        "✦ SELECIONADA · DUPLO CLIQUE ENGASTA",
                        "✦ SELECIONADA · DUPLO CLIQUE ENGASTA",
                        "✦ SELECTED · DOUBLE-CLICK SOCKETS",
                        "✦ SÉLECTIONNÉE · DOUBLE-CLIC SERTIT",
                        "✦ AUSGEWÄHLT · DOPPELKLICK SETZT EIN",
                        "✦ 已选中 · 双击镶嵌",
                        "✦ محددة · النقر المزدوج يركّب"))
                    {
                        pickingMode = PickingMode.Ignore,
                        userData = PreLocalizedText.Marker
                    };
                    selTag.style.fontSize = 10.5f;
                    selTag.style.unityFontStyleAndWeight = FontStyle.Bold;
                    selTag.style.color = CosmicTheme.Gold;
                    selTag.style.marginTop = 6;
                    selTag.style.whiteSpace = WhiteSpace.Normal;
                    txt.Add(selTag);
                }

                row.Add(txt);
            }

            if (!isSel)
            {
                row.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    row.style.backgroundColor = GemCardHoverBg;
                    SetBorderColor(row.style, CosmicTheme.WithAlpha(gemAccent, 0.95f));
                });
                row.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    row.style.backgroundColor = GemCardSolidBg;
                    SetBorderColor(row.style, CosmicTheme.WithAlpha(gemAccent, 0.62f));
                });
            }

            string capId = itemId;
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
            return row;
        }

        private static VisualElement BuildGemBonusPlate(string bonusText, Color accent, float fontSize, bool centered, bool preLocalized = false)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
            box.style.paddingLeft = 10;
            box.style.paddingRight = 10;
            box.style.paddingTop = 6;
            box.style.paddingBottom = 6;
            box.style.borderLeftWidth = 3f;
            box.style.borderLeftColor = CosmicTheme.WithAlpha(accent, 0.92f);
            SetBorderRadius(box.style, 6f);

            var lbl = new Label(bonusText) { pickingMode = PickingMode.Ignore };
            if (preLocalized) lbl.userData = PreLocalizedText.Marker;
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = CosmicTheme.TextTitle;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            if (centered) lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            box.Add(lbl);
            return box;
        }

        /// <summary>
        /// Vitrine obsidiana AAA para gemas e Cristais do Destino:
        /// fundo preto puro (para contorno da gema fundir 100% limpo) + linha cristalina e cantoneiras tech nos cantos livres + arte nítida ScaleToFit + selos de Tier e Quantidade.
        /// </summary>
        private static VisualElement BuildGemShowcaseVitrine(
            Texture2D tex, float size, Color accent, bool selected, string tierBadge, string qtyBadge, bool fullWidthBanner = false)
        {
            float pad = size >= 180f ? 8f : (size >= 130f ? 7f : 5f);
            float radius = size >= 180f ? 11f : (size >= 130f ? 9f : 8f);

            var vitrine = new VisualElement { pickingMode = PickingMode.Ignore };
            if (fullWidthBanner)
            {
                vitrine.style.width = Length.Percent(100);
                vitrine.style.maxWidth = 360f;
            }
            else
            {
                vitrine.style.width = size;
            }
            vitrine.style.height = size;
            vitrine.style.flexShrink = 0;
            vitrine.style.position = Position.Relative;
            vitrine.style.justifyContent = Justify.Center;
            vitrine.style.alignItems = Align.Center;
            vitrine.style.backgroundColor = Color.black;
            vitrine.style.paddingLeft = pad;
            vitrine.style.paddingRight = pad;
            vitrine.style.paddingTop = pad;
            vitrine.style.paddingBottom = pad;
            vitrine.style.overflow = Overflow.Hidden;
            SetBorderWidth(vitrine.style, selected ? 2.2f : 1.6f);
            SetBorderColor(vitrine.style, selected ? CosmicTheme.Gold : CosmicTheme.WithAlpha(accent, 0.88f));
            SetBorderRadius(vitrine.style, radius);

            var glowLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            glowLayer.style.position = Position.Absolute;
            glowLayer.style.left = 0; glowLayer.style.right = 0;
            glowLayer.style.top = 0; glowLayer.style.bottom = 0;
            Color paintAccent = accent;
            bool paintSelected = selected;
            glowLayer.generateVisualContent += ctx => PaintGemVitrineBackdrop(ctx.painter2D, glowLayer.contentRect, paintAccent, paintSelected);
            vitrine.Add(glowLayer);

            if (tex != null)
            {
                var img = new Image { image = tex, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.style.width = Length.Percent(100);
                img.style.height = Length.Percent(100);
                vitrine.Add(img);
            }

            if (!string.IsNullOrEmpty(tierBadge))
            {
                var tPill = new Label(tierBadge) { pickingMode = PickingMode.Ignore };
                tPill.style.position = Position.Absolute;
                tPill.style.top = 6;
                tPill.style.left = 6;
                tPill.style.fontSize = size >= 180f ? 12.5f : (size >= 130f ? 11f : 10f);
                tPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                tPill.style.color = CosmicTheme.TextTitle;
                tPill.style.backgroundColor = new Color(0f, 0f, 0f, 0.92f);
                tPill.style.paddingLeft = 6; tPill.style.paddingRight = 6;
                tPill.style.paddingTop = 2; tPill.style.paddingBottom = 2;
                SetBorderWidth(tPill.style, 1f);
                SetBorderColor(tPill.style, CosmicTheme.WithAlpha(accent, 0.88f));
                SetBorderRadius(tPill.style, 4f);
                vitrine.Add(tPill);
            }

            if (!string.IsNullOrEmpty(qtyBadge))
            {
                var qPill = new Label(qtyBadge) { pickingMode = PickingMode.Ignore };
                qPill.style.position = Position.Absolute;
                qPill.style.bottom = 6;
                qPill.style.right = 6;
                qPill.style.fontSize = size >= 180f ? 13.5f : (size >= 130f ? 12f : 11f);
                qPill.style.unityFontStyleAndWeight = FontStyle.Bold;
                qPill.style.color = CosmicTheme.Gold;
                qPill.style.backgroundColor = new Color(0f, 0f, 0f, 0.94f);
                qPill.style.paddingLeft = 7; qPill.style.paddingRight = 7;
                qPill.style.paddingTop = 2; qPill.style.paddingBottom = 2;
                SetBorderWidth(qPill.style, 1f);
                SetBorderColor(qPill.style, CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.88f));
                SetBorderRadius(qPill.style, 4f);
                vitrine.Add(qPill);
            }

            return vitrine;
        }

        private static Color ResolveGemVisualAccent(string itemId, ItemDefinition def)
        {
            if (DestinyCrystalGems.IsDestinyCrystal(itemId))
            {
                var cd = PlanetDiscover.Core.Story.DestinyCrystalCatalog.GetById(itemId);
                return cd != null ? new Color(cd.GlowR, cd.GlowG, cd.GlowB, 1f) : new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            }
            if (def != null && def.IsHistorical)
                return new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            if (GemSocketManager.TryParseGemId(itemId, out var family, out _))
            {
                switch (family)
                {
                    case GemFamily.Rubi:      return new Color(1.00f, 0.24f, 0.30f, 1f);
                    case GemFamily.Safira:    return new Color(0.24f, 0.72f, 1.00f, 1f);
                    case GemFamily.Esmeralda: return new Color(0.20f, 0.94f, 0.56f, 1f);
                    case GemFamily.Diamante:  return new Color(0.76f, 0.94f, 1.00f, 1f);
                    case GemFamily.Ametista:  return new Color(0.74f, 0.42f, 1.00f, 1f);
                    case GemFamily.Opala:     return new Color(1.00f, 0.78f, 0.30f, 1f);
                }
            }
            return def != null ? GetTierHighlightColor(def.RarityTier) : CosmicTheme.Cyan;
        }

        private static void PaintGemVitrineBackdrop(Painter2D p, Rect r, Color accent, bool selected)
        {
            if (r.width < 12f || r.height < 12f) return;
            Vector2 center = new Vector2(r.width * 0.5f, r.height * 0.5f);
            float half = Mathf.Min(r.width, r.height) * 0.5f;

            // Aura escura ultra-sutil (mantém preto obsidiana profundo para o recorte da gema fundir sem bordas)
            p.fillColor = CosmicTheme.WithAlpha(accent, selected ? 0.08f : 0.05f);
            p.BeginPath(); p.Arc(center, half * 0.84f, 0f, 360f); p.Fill();

            // Losango fino geométrico ao redor do eixo da gema
            float dm = half * 0.78f;
            p.strokeColor = CosmicTheme.WithAlpha(selected ? CosmicTheme.Gold : accent, 0.22f);
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(center.x, center.y - dm));
            p.LineTo(new Vector2(center.x + dm, center.y));
            p.LineTo(new Vector2(center.x, center.y + dm));
            p.LineTo(new Vector2(center.x - dm, center.y));
            p.ClosePath();
            p.Stroke();

            // Cantoneiras tech neon nos 2 cantos livres (superior-direito e inferior-esquerdo, sem sobrepor os selos T / ×N)
            float pad = 5f;
            float arm = Mathf.Clamp(half * 0.22f, 8f, 16f);
            p.strokeColor = CosmicTheme.WithAlpha(selected ? CosmicTheme.Gold : accent, 0.72f);
            p.lineWidth = 1.6f;

            p.BeginPath(); p.MoveTo(new Vector2(r.width - pad - arm, pad)); p.LineTo(new Vector2(r.width - pad, pad)); p.LineTo(new Vector2(r.width - pad, pad + arm)); p.Stroke();
            p.BeginPath(); p.MoveTo(new Vector2(pad, r.height - pad - arm)); p.LineTo(new Vector2(pad, r.height - pad)); p.LineTo(new Vector2(pad + arm, r.height - pad)); p.Stroke();
        }

        private VisualElement BuildGemOverlayColumn(string name, float minWidth, float grow)
        {
            var col = new VisualElement { name = name };
            col.style.flexGrow = grow;
            col.style.flexShrink = 1;
            col.style.flexBasis = minWidth;
            col.style.minWidth = Mathf.Min(minWidth, 240f);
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

        private static void StyleGemButton(Button b, Color accent, bool primary, bool isPremium = false)
        {
            b.AddToClassList("pd-gem-action-btn");
            if (isPremium) b.AddToClassList("pd-gem-action-btn--premium");
            else if (primary) b.AddToClassList("pd-gem-action-btn--primary");
            b.style.marginRight = 6;
            b.style.marginBottom = 4;
            if (!isPremium && !primary && accent != CosmicTheme.Cyan)
                SetBorderColor(b.style, CosmicTheme.WithAlpha(accent, 0.72f));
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
            else if (kb.digit6Key.wasPressedThisFrame) SelectGemSocketInOverlay(5);
            else if (kb.digit7Key.wasPressedThisFrame) SelectGemSocketInOverlay(6);
        }

        private string DescribeDestinySelection(GemSocketView v)
        {
            string cn = LocalizedDestinyCrystalName(v.DestinyCrystalId);
            if (!v.DestinyObtained)
                return PickGemLang(
                    $"Encaixe do destino {v.DisplayNumber}/7 — {cn}: ainda não obtido.",
                    $"Encaixe do destino {v.DisplayNumber}/7 — {cn}: ainda não obtido.",
                    $"Destiny socket {v.DisplayNumber}/7 — {cn}: not obtained yet.",
                    $"Châsse du destin {v.DisplayNumber}/7 — {cn} : pas encore obtenu.",
                    $"Schicksalsfassung {v.DisplayNumber}/7 — {cn}: noch nicht erhalten.",
                    $"命运镶孔 {v.DisplayNumber}/7 — {cn}：尚未获得。",
                    $"مقبس القدر {v.DisplayNumber}/7 — {cn}: لم يُحصل عليه بعد.");
            if (v.IsEmpty)
                return PickGemLang(
                    $"Encaixe do destino {v.DisplayNumber}/7 — vazio (aceita o {cn})",
                    $"Encaixe do destino {v.DisplayNumber}/7 — vazio (aceita o {cn})",
                    $"Destiny socket {v.DisplayNumber}/7 — empty (accepts {cn})",
                    $"Châsse du destin {v.DisplayNumber}/7 — vide (accepte {cn})",
                    $"Schicksalsfassung {v.DisplayNumber}/7 — leer (nimmt {cn} auf)",
                    $"命运镶孔 {v.DisplayNumber}/7 — 空闲（可镶嵌{cn}）",
                    $"مقبس القدر {v.DisplayNumber}/7 — فارغ (يقبل {cn})");
            return PickGemLang(
                $"Encaixe do destino {v.DisplayNumber}/7: {cn}",
                $"Encaixe do destino {v.DisplayNumber}/7: {cn}",
                $"Destiny socket {v.DisplayNumber}/7: {cn}",
                $"Châsse du destin {v.DisplayNumber}/7 : {cn}",
                $"Schicksalsfassung {v.DisplayNumber}/7: {cn}",
                $"命运镶孔 {v.DisplayNumber}/7：{cn}",
                $"مقبس القدر {v.DisplayNumber}/7: {cn}");
        }

        private string DescribeDestinyBagEmpty(GemSocketView v)
        {
            if (v == null)
                return PickGemLang(
                    "Equipe a Espada do Destino para engastar os Cristais do Destino.",
                    "Equipa a Espada do Destino para engastar os Cristais do Destino.",
                    "Equip the Sword of Destiny to socket Destiny Crystals.",
                    "Équipez l'Épée du Destin pour sertir les Cristaux du Destin.",
                    "Rüste das Schwert des Schicksals aus, um Schicksalskristalle einzusetzen.",
                    "请装备命运之剑以镶嵌命运水晶。",
                    "جهّز سيف القدر لتركيب بلورات القدر.");
            string cn = LocalizedDestinyCrystalName(v.DestinyCrystalId);
            string origin = HistoricalInventoryLocalization.FormatStoryOriginLabel(v.DestinyCrystalId, UiLang);
            if (!v.DestinyObtained)
                return PickGemLang(
                    $"O {cn} ainda não foi obtido. Ele é concedido pela história ({origin}).",
                    $"O {cn} ainda não foi obtido. Ele é concedido pela história ({origin}).",
                    $"{cn} has not been obtained yet. The story grants it ({origin}).",
                    $"{cn} n'a pas encore été obtenu. L'histoire l'octroie ({origin}).",
                    $"{cn} wurde noch nicht erhalten. Die Geschichte gewährt ihn ({origin}).",
                    $"{cn} 尚未获得。主线剧情将授予该水晶（{origin}）。",
                    $"لم يتم الحصول على {cn} بعد. تمنحه القصة ({origin}).");
            if (!v.IsEmpty)
                return PickGemLang(
                    $"O {cn} já está engastado neste encaixe.",
                    $"O {cn} já está engastado neste encaixe.",
                    $"{cn} is already socketed here.",
                    $"{cn} est déjà serti dans cette châsse.",
                    $"{cn} ist bereits in dieser Fassung eingesetzt.",
                    $"{cn} 已镶嵌于此镶孔中。",
                    $"{cn} مركّب بالفعل في هذا المقبس.");
            return PickGemLang(
                $"O {cn} não está na bolsa (está engastado na espada de outro herói?).",
                $"O {cn} não está na bolsa (está engastado na espada de outro herói?).",
                $"{cn} is not in your bag (is it socketed on another hero's sword?).",
                $"{cn} n'est pas dans votre sac (est-il serti sur l'épée d'un autre héros ?).",
                $"{cn} ist nicht im Rucksack (in der Klinge eines anderen Helden eingesetzt?).",
                $"{cn} 不在背包中（是否镶嵌在其他英雄的剑上？）。",
                $"{cn} غير موجود في الحقيبة (هل هو مركّب في سيف بطل آخر؟).");
        }

        /// <summary>Quadro com os efeitos concretos do cristal (ganho ao engastar / perda ao remover).</summary>
        private VisualElement BuildDestinyEffectBox(string crystalId, bool gain)
        {
            var box = new VisualElement { name = "destiny_effect_box" };
            box.style.backgroundColor = GemStatusSolidBg;
            box.style.marginTop = 8;
            box.style.paddingLeft = 8; box.style.paddingRight = 8; box.style.paddingTop = 6; box.style.paddingBottom = 6;
            SetBorderWidth(box.style, 1f);
            SetBorderColor(box.style, CosmicTheme.WithAlpha(CosmicTheme.Gold, 0.7f));
            SetBorderRadius(box.style, 6f);
            var t = new Label(gain
                ? PickGemLang(
                    "EFEITOS DE COMBATE DO CRISTAL",
                    "EFEITOS DE COMBATE DO CRISTAL",
                    "CRYSTAL COMBAT EFFECTS",
                    "EFFETS DE COMBAT DU CRISTAL",
                    "KAMPFEFFEKTE DES KRISTALLS",
                    "水晶战斗效果",
                    "تأثيرات البلورة القتالية")
                : PickGemLang(
                    "EFEITOS QUE SERÃO PERDIDOS",
                    "EFEITOS QUE SERÃO PERDIDOS",
                    "EFFECTS THAT WILL BE LOST",
                    "EFFETS QUI SERONT PERDUS",
                    "EFFEKTE, DIE VERLOREN GEHEN",
                    "将失去的效果",
                    "التأثيرات التي ستُفقد"))
            {
                userData = PreLocalizedText.Marker
            };
            t.style.fontSize = 12f;
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            t.style.color = CosmicTheme.Gold;
            box.Add(t);
            foreach (var line in HistoricalInventoryLocalization.GetCrystalEffectLines(crystalId, UiLang))
            {
                var l = new Label((gain ? "▲ " : "▼ ") + line) { userData = PreLocalizedText.Marker };
                l.style.fontSize = 12f;
                l.style.whiteSpace = WhiteSpace.Normal;
                l.style.color = gain ? new Color(0.45f, 1f, 0.55f, 1f) : new Color(1f, 0.55f, 0.55f, 1f);
                box.Add(l);
            }
            var lore = new Label(HistoricalInventoryLocalization.GetCrystalLoreSummary(crystalId, UiLang))
            {
                userData = PreLocalizedText.Marker
            };
            lore.style.fontSize = 11f;
            lore.style.whiteSpace = WhiteSpace.Normal;
            lore.style.color = CosmicTheme.TextMuted;
            lore.style.marginTop = 3;
            box.Add(lore);
            return box;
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
