using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>O que o clique direito num nó da árvore faz.</summary>
    public enum SkillTreeRightClickAction
    {
        /// <summary>Não aprendida: abre a confirmação de aprender (mesma de APRENDER / duplo clique).</summary>
        OpenLearnConfirm = 0,
        /// <summary>Aprendida e lançável: abre o modal de atalho (slots 1–8).</summary>
        OpenHotkeyPicker = 1,
        /// <summary>Aprendida mas passiva/sem slot de barra: só avisa.</summary>
        NotOnHotbar = 2
    }

    /// <summary>
    /// ÁRVORE DE HABILIDADES — atalho livre: clique direito numa habilidade aprendida abre um modal com os 8 slots
    /// da barra (arte atual de cada um). Escolher um slot ocupado troca/substitui; Esc, clique fora ou CANCELAR não mudam nada.
    /// A skill aprendida já entra sozinha no próximo slot livre (SkillHotbarBindings.Sync).
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private VisualElement _hotbarPickerBackdrop;

        public bool IsSkillHotbarPickerOpen => _hotbarPickerBackdrop != null && _hotbarPickerBackdrop.parent != null;

        /// <summary>Regra pura do clique direito no nó (testável): rank 0 → confirmar aprender; aprendida → atalho.</summary>
        public static SkillTreeRightClickAction DecideRightClick(int rank, bool isHotbarSkill)
        {
            if (rank <= 0) return SkillTreeRightClickAction.OpenLearnConfirm;
            return isHotbarSkill ? SkillTreeRightClickAction.OpenHotkeyPicker : SkillTreeRightClickAction.NotOnHotbar;
        }

        private static string HL(string key, params object[] args)
        {
            string fmt = LocalizationCatalog.Get(key, UiLang);
            return args == null || args.Length == 0 ? fmt : string.Format(fmt, args);
        }

        private void OnSkillNodeRightClicked(SkillTreeNodeDefinition node)
        {
            if (node == null || _unit == null) return;
            int rank = SkillTreeSystem.GetRank(_unit, node.SkillId);
            var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(_unit, null, out _, out _, out int primaryCount);
            bool inPool = SkillHotbarBindings.IndexOfSkill(pool, node.SkillId) >= 0;
            switch (DecideRightClick(rank, inPool))
            {
                case SkillTreeRightClickAction.OpenHotkeyPicker:
                    SkillHotbarBindings.Sync(_unit, pool, primaryCount);
                    // Se ainda não está na barra e existe espaço vazio, vai direto para o 1º slot livre!
                    if (SkillHotbarBindings.FindSlot(_unit, node.SkillId) < 0)
                    {
                        int freeSlot = SkillHotbarBindings.FirstFreeSlot(_unit);
                        if (freeSlot >= 0)
                        {
                            AssignSkillToHotbarSlot(node, freeSlot);
                            return;
                        }
                    }
                    RefreshActiveTabContent();
                    ShowSkillHotbarPicker(node);
                    break;
                case SkillTreeRightClickAction.NotOnHotbar:
                    _feedback?.ShowToast(HL("hotbar.assign.passive"), CombatFeedbackStyle.NormalDamage, 1.5f);
                    break;
                default:
                    TryUpgradeSkillFromTree(node);
                    break;
            }
        }

        /// <summary>
        /// Duplo clique rápido (2×) em um nó da árvore:
        /// - Se a habilidade pode ser aprendida ou evoluída: faz o upgrade IMEDIATAMENTE (sem modal de confirmação)
        ///   com efeito visual next-gen direto no nó.
        /// - Se já estiver no nível máximo (ou sem evolução disponível): vincula ao 1º slot livre ou abre o seletor de atalho.
        /// </summary>
        public void OnSkillNodeDoubleClicked(SkillTreeNodeDefinition node)
        {
            if (node == null || _unit == null) return;

            if (SkillTreeSystem.CanUnlockOrUpgrade(_unit, node.SkillId, UiLang, out _))
            {
                TryInstantUpgradeSkillFromTree(node);
                return;
            }

            int rank = SkillTreeSystem.GetRank(_unit, node.SkillId);
            var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(_unit, null, out _, out _, out int primaryCount);
            bool inPool = SkillHotbarBindings.IndexOfSkill(pool, node.SkillId) >= 0;
            if (rank > 0 && inPool)
            {
                SkillHotbarBindings.Sync(_unit, pool, primaryCount);
                if (SkillHotbarBindings.FindSlot(_unit, node.SkillId) < 0)
                {
                    int freeSlot = SkillHotbarBindings.FirstFreeSlot(_unit);
                    if (freeSlot >= 0)
                    {
                        AssignSkillToHotbarSlot(node, freeSlot);
                        return;
                    }
                    RefreshActiveTabContent();
                    ShowSkillHotbarPicker(node);
                    return;
                }
                if (rank >= node.MaxRank)
                {
                    RefreshActiveTabContent();
                    ShowSkillHotbarPicker(node);
                    return;
                }
            }

            // Mostra motivo claro (JP insuficiente / pré-requisito) + feedback tátil no nó
            TryInstantUpgradeSkillFromTree(node);
        }

        private CombatUnitState _hotbarBadgePoolUnit;
        private int _hotbarBadgePoolFrame = -1;
        private List<ArcanaSkillEntry> _hotbarBadgePool;

        private List<ArcanaSkillEntry> GetCachedHotbarPoolForBadges()
        {
            int frame = Time.frameCount;
            if (!ReferenceEquals(_hotbarBadgePoolUnit, _unit) || _hotbarBadgePoolFrame != frame || _hotbarBadgePool == null)
            {
                _hotbarBadgePoolUnit = _unit;
                _hotbarBadgePoolFrame = frame;
                _hotbarBadgePool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(_unit, null, out _, out _, out _);
            }
            return _hotbarBadgePool;
        }

        /// <summary>Selo da hotkey (1–8) no canto do nó aprendido + dica no tooltip.</summary>
        private void AddSkillNodeHotkeyBadge(VisualElement nodeBox, SkillTreeNodeDefinition node)
        {
            if (nodeBox == null || node == null || _unit == null) return;
            if (SkillTreeSystem.GetRank(_unit, node.SkillId) <= 0) return;
            var pool = GetCachedHotbarPoolForBadges();
            if (SkillHotbarBindings.IndexOfSkill(pool, node.SkillId) < 0) return;
            nodeBox.tooltip = (nodeBox.tooltip ?? "") + "\n" + HL("hotbar.assign.hint");

            int slot = SkillHotbarBindings.FindSlot(_unit, node.SkillId);
            if (slot < 0) return;
            var badge = new Label((slot + 1).ToString()) { pickingMode = PickingMode.Ignore, name = $"skill_node_hotkey_{node.SkillId}" };
            badge.style.position = Position.Absolute;
            badge.style.left = 4;
            badge.style.top = 4;
            badge.style.minWidth = 20;
            badge.style.height = 20;
            badge.style.fontSize = 12;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.unityTextAlign = TextAnchor.MiddleCenter;
            badge.style.color = new Color(1f, 0.93f, 0.62f, 1f);
            badge.style.backgroundColor = new Color(0f, 0f, 0f, 0.94f);
            SetBorderWidth(badge.style, 1f);
            SetBorderColor(badge.style, CosmicTheme.Gold);
            SetBorderRadius(badge.style, 5f);
            nodeBox.Add(badge);
        }

        public void CloseSkillHotbarPicker()
        {
            if (_hotbarPickerBackdrop != null)
            {
                _hotbarPickerBackdrop.RemoveFromHierarchy();
                _hotbarPickerBackdrop = null;
            }
        }

        public void ShowSkillHotbarPicker(SkillTreeNodeDefinition node)
        {
            if (node == null || _unit == null || _overlay == null) return;
            CloseSkillHotbarPicker();

            var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(_unit, null, out string classId, out _, out int primaryCount);
            SkillHotbarBindings.Sync(_unit, pool, primaryCount);
            int currentSlot = SkillHotbarBindings.FindSlot(_unit, node.SkillId);
            string skillName = SkillTreeSystem.GetLocalizedSkillTitle(node, UiLang);
            Color accent = CosmicTheme.Gold;

            var backdrop = new VisualElement { name = "skill_hotbar_picker_backdrop" };
            backdrop.pickingMode = PickingMode.Position;
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0; backdrop.style.top = 0; backdrop.style.right = 0; backdrop.style.bottom = 0;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.alignItems = Align.Center;
            backdrop.style.backgroundColor = new Color(0f, 0f, 0f, 0.76f);
            backdrop.style.opacity = 0f;
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop) { evt.StopPropagation(); CloseSkillHotbarPicker(); }
            });

            var card = new VisualElement { name = "skill_hotbar_picker_card" };
            card.pickingMode = PickingMode.Position;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Center;
            card.style.width = 760;
            card.style.maxWidth = Length.Percent(96);
            card.style.paddingTop = 22; card.style.paddingBottom = 20;
            card.style.paddingLeft = 26; card.style.paddingRight = 26;
            card.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.97f);
            SetBorderWidth(card.style, 1.5f);
            SetBorderColor(card.style, new Color(accent.r, accent.g, accent.b, 0.72f));
            card.style.borderTopWidth = 2.5f;
            card.style.borderTopColor = accent;
            SetBorderRadius(card.style, 12f);

            var kicker = new Label("✦  " + HL("hotbar.assign.title") + "  ✦") { userData = PreLocalizedText.Marker };
            kicker.style.fontSize = 10;
            kicker.style.letterSpacing = 2.2f;
            kicker.style.unityFontStyleAndWeight = FontStyle.Bold;
            kicker.style.color = CosmicTheme.Cyan;
            kicker.style.marginBottom = 8;
            card.Add(kicker);

            // Skill escolhida: arte grande + nome
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.marginBottom = 14;
            var bigIcon = new VisualElement { pickingMode = PickingMode.Ignore, name = "skill_hotbar_picker_icon" };
            bigIcon.style.width = 84; bigIcon.style.height = 84;
            bigIcon.style.marginRight = 14;
            SetBorderWidth(bigIcon.style, 2f);
            SetBorderColor(bigIcon.style, accent);
            SetBorderRadius(bigIcon.style, 10f);
            var bigTex = ResolveSkillIconTexture(node);
            if (bigTex != null)
            {
                bigIcon.style.backgroundImage = new StyleBackground(bigTex);
                bigIcon.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            }
            head.Add(bigIcon);
            var titleCol = new VisualElement { pickingMode = PickingMode.Ignore };
            var title = new Label(skillName) { userData = PreLocalizedText.Marker };
            title.style.fontSize = 22;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(1f, 0.93f, 0.66f, 1f);
            title.style.whiteSpace = WhiteSpace.Normal;
            titleCol.Add(title);
            var sub = new Label(HL("hotbar.assign.subtitle", skillName)) { userData = PreLocalizedText.Marker };
            sub.style.fontSize = 12;
            sub.style.whiteSpace = WhiteSpace.Normal;
            sub.style.maxWidth = 520;
            sub.style.color = new Color(0.62f, 0.78f, 0.95f, 1f);
            sub.style.marginTop = 4;
            titleCol.Add(sub);
            head.Add(titleCol);
            card.Add(head);

            // 8 slots da barra (arte atual de cada um)
            var row = new VisualElement { name = "skill_hotbar_picker_slots" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.marginBottom = 16;
            for (int i = 0; i < SkillHotbarBindings.SlotCount; i++)
                row.Add(BuildHotbarPickerSlotTile(i, node, pool, classId, currentSlot));
            card.Add(row);

            var cancel = new Button(CloseSkillHotbarPicker) { text = HL("hotbar.assign.cancel"), name = "skill_hotbar_picker_cancel" };
            cancel.userData = PreLocalizedText.Marker;
            cancel.style.height = 34; cancel.style.minWidth = 170;
            cancel.style.fontSize = 12;
            cancel.style.unityFontStyleAndWeight = FontStyle.Bold;
            cancel.style.color = new Color(0.80f, 0.90f, 1f, 1f);
            cancel.style.backgroundColor = new Color(0.055f, 0.055f, 0.055f, 0.95f);
            SetBorderWidth(cancel.style, 1f);
            SetBorderColor(cancel.style, new Color(0.40f, 0.62f, 0.95f, 0.8f));
            SetBorderRadius(cancel.style, 8f);
            card.Add(cancel);

            backdrop.Add(card);
            _overlay.Add(backdrop);
            backdrop.BringToFront();
            _hotbarPickerBackdrop = backdrop;

            // entrada suave (fade ~0,14 s)
            float t0 = Time.unscaledTime;
            backdrop.schedule.Execute(() =>
            {
                float k = Mathf.Clamp01((Time.unscaledTime - t0) / 0.14f);
                backdrop.style.opacity = 1f - (1f - k) * (1f - k);
            }).Every(16).Until(() => Time.unscaledTime - t0 >= 0.16f);
        }

        private VisualElement BuildHotbarPickerSlotTile(int slot, SkillTreeNodeDefinition node,
            List<ArcanaSkillEntry> pool, string classId, int currentSlot)
        {
            string boundId = SkillHotbarBindings.GetBoundId(_unit, slot);
            bool occupied = !string.IsNullOrEmpty(boundId);
            bool isThis = slot == currentSlot;

            var tile = new VisualElement { name = $"skill_hotbar_picker_slot_{slot + 1}" };
            tile.pickingMode = PickingMode.Position;
            tile.style.width = 78;
            tile.style.marginLeft = 4; tile.style.marginRight = 4;
            tile.style.alignItems = Align.Center;

            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.width = 72; box.style.height = 72;
            box.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
            Color idle = isThis ? CosmicTheme.Gold : new Color(0.30f, 0.46f, 0.72f, 0.85f);
            SetBorderWidth(box.style, isThis ? 2.5f : 1.5f);
            SetBorderColor(box.style, idle);
            SetBorderRadius(box.style, 8f);
            box.style.justifyContent = Justify.Center;
            box.style.alignItems = Align.Center;

            int bi = SkillHotbarBindings.IndexOfSkill(pool, boundId);
            if (occupied && bi >= 0)
            {
                // arte preenche o quadrado, sem disco
                var art = new VisualElement { pickingMode = PickingMode.Ignore };
                art.style.position = Position.Absolute;
                art.style.left = 0; art.style.top = 0; art.style.right = 0; art.style.bottom = 0;
                var tex = CombatSkillIconResolver.Resolve(ClassSkillBarAndCooldownSystem.ResolveIconKey(boundId), classId);
                if (tex != null)
                {
                    art.style.backgroundImage = new StyleBackground(tex);
                    art.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                }
                SetBorderRadius(art.style, 6f);
                box.Add(art);
            }
            else
            {
                var free = new Label(HL("hotbar.assign.empty")) { pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
                free.style.fontSize = 11;
                free.style.color = new Color(0.55f, 0.66f, 0.82f, 0.8f);
                box.Add(free);
            }

            var key = new Label((slot + 1).ToString()) { pickingMode = PickingMode.Ignore };
            key.style.position = Position.Absolute;
            key.style.left = 3; key.style.top = 2;
            key.style.fontSize = 12;
            key.style.unityFontStyleAndWeight = FontStyle.Bold;
            key.style.color = new Color(1f, 0.93f, 0.62f, 1f);
            key.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 2f, color = Color.black };
            box.Add(key);
            tile.Add(box);

            string label = "";
            if (occupied && bi >= 0)
            {
                bool en = LocalizationCatalog.IsEnglishLike(UiLang);
                label = ClassSkillBarAndCooldownSystem.ShortLabelFor(boundId, pool[bi].Name, en);
            }
            var cap = new Label(label) { pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            cap.style.fontSize = 10;
            cap.style.marginTop = 3;
            cap.style.unityTextAlign = TextAnchor.UpperCenter;
            cap.style.color = isThis ? CosmicTheme.Gold : CosmicTheme.TextTitle;
            tile.Add(cap);

            tile.RegisterCallback<PointerEnterEvent>(_ => SetBorderColor(box.style, CosmicTheme.Cyan));
            tile.RegisterCallback<PointerLeaveEvent>(_ => SetBorderColor(box.style, idle));
            tile.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.button != 0) return;
                evt.StopPropagation();
                AssignSkillToHotbarSlot(node, slot);
            });
            return tile;
        }

        private void AssignSkillToHotbarSlot(SkillTreeNodeDefinition node, int slot)
        {
            if (node == null || _unit == null) return;
            var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(_unit, null, out _, out _, out int primaryCount);
            bool ok = SkillHotbarBindings.Assign(_unit, pool, slot, node.SkillId, primaryCount);
            CloseSkillHotbarPicker();
            if (ok)
                _feedback?.ShowToast(HL("hotbar.assign.done", SkillTreeSystem.GetLocalizedSkillTitle(node, UiLang), slot + 1),
                    CombatFeedbackStyle.AchievementToast, 1.6f);
            RefreshActiveTabContent();
        }
    }
}
