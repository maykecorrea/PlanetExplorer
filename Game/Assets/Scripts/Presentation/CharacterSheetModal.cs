using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    public enum CharacterModalTab
    {
        Equipment = 0,
        SkillsAndClasses = 1,
        BackpackAndFood = 2
    }

    /// <summary>
    /// Modal completo de Configuração do Personagem (abre ao clicar no personagem 3D, no botão "Ficha (C)" ou tecla C):
    /// - Seletor de Esquadrão no topo + Painel Esquerdo de Status 100% em tempo real
    /// - Aba 1: Equipamentos (Arma, Escudo, 6 Armaduras, 4 Acessórios, Mochila 20/50/150) com troca 3D imediata
    /// - Aba 2: Habilidades, Passivas, Estudo (24h/48h/78h ★) e Árvore de Classes (Primária/Secundária)
    /// - Aba 3: Mochila Médica, Poção Rara de Mana, Magia de Cura e Comidas de Buff + Especiais da Base
    /// </summary>
    public class CharacterSheetModal : MonoBehaviour
    {
        private GameBootstrapController _ctrl;
        private Font _font;

        private GameObject _modalRoot;
        private Text _headerTitle;
        private Text _statsSummaryText;
        private Transform _squadRow;
        private Transform _bodyContent;

        private CharacterModalTab _activeTab = CharacterModalTab.Equipment;
        public string SelectedUnitId { get; private set; }
        public bool IsOpen => _modalRoot != null && _modalRoot.activeSelf;

        public void Initialize(GameBootstrapController controller, Transform canvasRoot, Font font)
        {
            _ctrl = controller;
            _font = font;
            BuildModalUI(canvasRoot);
            _modalRoot.SetActive(false);
        }

        public void OpenForUnit(string unitId = null)
        {
            if (!string.IsNullOrEmpty(unitId))
                SelectedUnitId = unitId;
            else if (string.IsNullOrEmpty(SelectedUnitId) && _ctrl?.Session?.PlayerSquad.Count > 0)
                SelectedUnitId = _ctrl.Session.PlayerSquad[0].UnitId;

            if (_modalRoot != null)
            {
                _modalRoot.SetActive(true);
                Refresh();
            }
            GameCursorTheme.SetUiPointerRequired("character-sheet-legacy", true);
        }

        public void Close()
        {
            if (_modalRoot != null)
                _modalRoot.SetActive(false);
            GameCursorTheme.SetUiPointerRequired("character-sheet-legacy", false);
        }

        public void Toggle(string unitId = null)
        {
            if (IsOpen && (string.IsNullOrEmpty(unitId) || unitId == SelectedUnitId))
                Close();
            else
                OpenForUnit(unitId);
        }

        private void BuildModalUI(Transform canvasRoot)
        {
            // Posicionado no centro-direita para deixar o personagem 3D visível na lateral esquerda enquanto equipa itens!
            _modalRoot = CreatePanel(canvasRoot, "CharacterSheetModal",
                new Vector2(0.56f, 0.50f), new Vector2(0.56f, 0.50f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1120f, 760f), new Color(0.05f, 0.08f, 0.14f, 0.96f));

            // Borda superior decorativa
            CreatePanel(_modalRoot.transform, "ModalTopAccent",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 5f), new Color(0.22f, 0.78f, 0.96f, 0.95f));

            // Cabeçalho + Botão Fechar
            _headerTitle = CreateText(_modalRoot.transform, "ModalHeader", "Ficha do Personagem", 22, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.86f, 1f), new Vector2(20f, -54f), new Vector2(0f, -8f));

            var closeBtn = CreateButton(_modalRoot.transform, "Fechar (C / Esc)", new Color(0.54f, 0.16f, 0.20f), Close,
                new Vector2(0.86f, 1f), new Vector2(1f, 1f), new Vector2(4f, -52f), new Vector2(-14f, -10f));
            Destroy(closeBtn.GetComponent<LayoutElement>());

            // Linha de seleção do Esquadrão
            var squadBar = CreatePanel(_modalRoot.transform, "SquadRow",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -58f), new Vector2(-28f, 40f), new Color(0.08f, 0.12f, 0.20f, 0.9f));
            var hlSquad = squadBar.AddComponent<HorizontalLayoutGroup>();
            hlSquad.padding = new RectOffset(6, 6, 4, 4);
            hlSquad.spacing = 6f;
            hlSquad.childForceExpandWidth = true;
            hlSquad.childForceExpandHeight = true;
            _squadRow = squadBar.transform;

            // Abas do Modal
            var tabsBar = CreatePanel(_modalRoot.transform, "ModalTabs",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -104f), new Vector2(-28f, 40f), new Color(0.07f, 0.10f, 0.17f, 0.9f));
            var hlTabs = tabsBar.AddComponent<HorizontalLayoutGroup>();
            hlTabs.padding = new RectOffset(4, 4, 4, 4);
            hlTabs.spacing = 8f;
            hlTabs.childForceExpandWidth = true;
            hlTabs.childForceExpandHeight = true;

            CreateButton(tabsBar.transform, "1. Equipamentos (3D) & Mochila", new Color(0.20f, 0.36f, 0.56f), () => SwitchTab(CharacterModalTab.Equipment));
            CreateButton(tabsBar.transform, "2. Habilidades, Passivas & Classes", new Color(0.28f, 0.26f, 0.52f), () => SwitchTab(CharacterModalTab.SkillsAndClasses));
            CreateButton(tabsBar.transform, "3. Cura, Mana & Comidas (Buffs)", new Color(0.20f, 0.42f, 0.30f), () => SwitchTab(CharacterModalTab.BackpackAndFood));

            // Coluna Esquerda Fixa: Resumo Completo dos Status em Tempo Real
            var leftStats = CreatePanel(_modalRoot.transform, "StatsPanel",
                new Vector2(0f, 0f), new Vector2(0.32f, 1f), new Vector2(0f, 0f),
                Vector2.zero, Vector2.zero, new Color(0.07f, 0.11f, 0.18f, 0.92f));
            var rtLeft = (RectTransform)leftStats.transform;
            rtLeft.offsetMin = new Vector2(14f, 14f);
            rtLeft.offsetMax = new Vector2(-6f, -152f);

            _statsSummaryText = CreateText(leftStats.transform, "StatsSummary", "", 15, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(12f, 12f), new Vector2(-12f, -12f));

            // Coluna Direita Scrollável: Conteúdo da Aba Ativa
            var rightArea = CreatePanel(_modalRoot.transform, "BodyScrollPanel",
                new Vector2(0.32f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0f),
                Vector2.zero, Vector2.zero, new Color(0.06f, 0.09f, 0.15f, 0.85f));
            var rtRight = (RectTransform)rightArea.transform;
            rtRight.offsetMin = new Vector2(6f, 14f);
            rtRight.offsetMax = new Vector2(-14f, -152f);

            var scroll = rightArea.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 32f;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(rightArea.transform, false);
            var vpRt = (RectTransform)viewport.transform;
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(6f, 6f);
            vpRt.offsetMax = new Vector2(-6f, -6f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.02f);
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var cRt = (RectTransform)content.transform;
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = new Vector2(0f, 0f);
            var vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.padding = new RectOffset(6, 10, 6, 6);
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = vpRt;
            scroll.content = cRt;
            _bodyContent = content.transform;
        }

        private void SwitchTab(CharacterModalTab tab)
        {
            _activeTab = tab;
            Refresh();
        }

        public void Refresh()
        {
            if (!IsOpen || _ctrl == null || _ctrl.Session == null) return;
            var s = _ctrl.Session;
            if (s.PlayerSquad.Count == 0) return;

            var unit = s.PlayerSquad.Find(u => u.UnitId == SelectedUnitId) ?? s.PlayerSquad[0];
            SelectedUnitId = unit.UnitId;

            var activeJobDef = JobCatalog.Get(unit.ActiveJob);
            var subJobDef = JobCatalog.Get(unit.SecondaryJob);
            _headerTitle.text = $"{unit.DisplayNameWithStars} · Nv.{unit.Level} · {activeJobDef.Name} (Sub: {subJobDef.Name})";

            // Atualiza botões do esquadrão no topo
            foreach (Transform c in _squadRow) Destroy(c.gameObject);
            foreach (var member in s.PlayerSquad)
            {
                string uid = member.UnitId;
                bool sel = uid == unit.UnitId;
                CreateButton(_squadRow, $"{(sel ? "▶ " : "")}{member.DisplayNameWithStars} (Nv.{member.Level})",
                    sel ? new Color(0.22f, 0.50f, 0.72f) : new Color(0.16f, 0.22f, 0.30f),
                    () => { SelectedUnitId = uid; Refresh(); });
            }

            RefreshStatsColumn(s, unit);
            RefreshBodyColumn(s, unit);
        }

        private void RefreshStatsColumn(GameSession s, CombatUnitState unit)
        {
            string passiveName = string.IsNullOrEmpty(unit.EquippedPassiveId)
                ? "Nenhuma"
                : (JobCatalog.GetSkill(unit.EquippedPassiveId)?.Name ?? unit.EquippedPassiveId);
            string wName = string.IsNullOrEmpty(unit.EquippedWeaponId)
                ? "Desarmado"
                : (ItemCatalog.Get(unit.EquippedWeaponId)?.Name ?? unit.EquippedWeaponId);
            string sName = string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId)
                ? "Livre"
                : (ItemCatalog.Get(unit.EquippedShieldOrOffhandId)?.Name ?? unit.EquippedShieldOrOffhandId);

            string buffLines = "";
            if (unit.ActiveFoodBuffs != null && unit.ActiveFoodBuffs.Count > 0)
            {
                foreach (var b in unit.ActiveFoodBuffs)
                    buffLines += $"\n  ★ {b.Name} ({b.RemainingCombats} lutas)";
            }
            else
            {
                buffLines = "\n  (Nenhum buff ativo)";
            }

            _statsSummaryText.text =
                $"═══ STATUS DO PERSONAGEM ═══\n" +
                $"HP: {unit.CurrentHp} / {unit.MaxHp}\n" +
                $"Mana (MP): {unit.CurrentMp} / {unit.MaxMp}\n" +
                $"  (HP/MP só ao dormir no acampamento ou na nave, ou com poção/cura)\n" +
                $"EXP: {unit.Experience} / {ExperienceSystem.XpForNextLevel(unit.Level)}\n" +
                $"Mestrados: {unit.MasteredJobCount} ★ Formatura: {unit.GraduationStars}\n\n" +
                $"── Atributos Efetivos ──\n" +
                $"• Força (ATK): {unit.EffectiveAtk}\n" +
                $"• Inteligência (MAG): {unit.EffectiveMag}\n" +
                $"• Defesa (DEF): {unit.EffectiveDef}\n" +
                $"• Velocidade (SPD): {unit.EffectiveSpeed}\n" +
                $"• {AttackSpeedRules.NamePt}: {AttackSpeedRules.Format(AttackSpeedRules.AttacksPerSecond(unit), PlanetDiscover.Core.GameLanguage.BR)}\n" +
                $"• Crítico: +{(int)(unit.BonusCritChance * 100)}% | Acerto: +{(int)(unit.BonusHitChance * 100)}%\n" +
                $"• Mover: {unit.MoveRange} | Pulo: {unit.JumpHeight} | Alcance+: {unit.EquippedWeaponBonusRange}\n\n" +
                $"── Combate & Equip ──\n" +
                $"• Mão Dir.: {wName}\n" +
                $"• Mão Esq.: {sName}\n" +
                $"• Passiva: {passiveName}\n" +
                $"• Mochila Cura: Nv.{s.MedicalBackpack.Tier} ({s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity})\n\n" +
                $"── Buffs de Comida ──{buffLines}";
        }

        private void RefreshBodyColumn(GameSession s, CombatUnitState unit)
        {
            foreach (Transform c in _bodyContent) Destroy(c.gameObject);

            switch (_activeTab)
            {
                case CharacterModalTab.Equipment:
                    BuildEquipmentTab(s, unit);
                    break;
                case CharacterModalTab.SkillsAndClasses:
                    BuildSkillsAndClassesTab(unit);
                    break;
                case CharacterModalTab.BackpackAndFood:
                    BuildBackpackAndFoodTab(s, unit);
                    break;
            }
        }

        private void BuildEquipmentTab(GameSession s, CombatUnitState unit)
        {
            AddBodyHeader("Slots Equipados no Personagem (Muda o 3D em tempo real!)");

            // Mochila de Cura (20 / 50 / 150)
            var bpDef = ItemCatalog.Get(s.MedicalBackpack.EquippedBackpackItemId);
            AddBodyLabel($"• Mochila de Cura: {bpDef?.Name ?? "Mochila Nv.1"} — Uso {s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity}");

            foreach (var slot in EquipmentManager.CharacterArmorAndAccessorySlots)
            {
                string eqId = EquipmentManager.GetEquippedItemId(unit, slot);
                string slotLabel = EquipmentManager.GetSlotDisplayName(slot);
                if (string.IsNullOrEmpty(eqId))
                {
                    AddBodyLabel($"• {slotLabel}: [Vazio]");
                }
                else
                {
                    var def = ItemCatalog.Get(eqId);
                    EquipmentSlot captured = slot;
                    CreateButton(_bodyContent, $"[{slotLabel}] {def?.Name ?? eqId}  — Clique p/ Desequipar",
                        new Color(0.36f, 0.28f, 0.20f),
                        () => { _ctrl.UnequipUnitSlot(unit.UnitId, captured); Refresh(); });
                }
            }

            AddBodyHeader("Equipar do Inventário (Armas, Armaduras, Acessórios & Mochilas)");
            bool anyEquipFound = false;
            foreach (var st in s.Inventory.Stacks)
            {
                var def = ItemCatalog.Get(st.ItemId);
                if (def == null || def.Category != ItemCategory.Equipment) continue;
                if (def.EquipSlot == EquipmentSlot.ShipWeapon || def.EquipSlot == EquipmentSlot.ShipArmor || def.EquipSlot == EquipmentSlot.ShipModule)
                    continue;

                anyEquipFound = true;
                string itemId = st.ItemId;
                if (def.EquipSlot == EquipmentSlot.Backpack)
                {
                    CreateButton(_bodyContent, $"Equipar {def.Name} ({def.BackpackCapacity} espaços de cura)",
                        new Color(0.24f, 0.44f, 0.26f),
                        () => { _ctrl.EquipBackpack(itemId); Refresh(); });
                }
                else
                {
                    string bonusTxt = FormatEquipmentBonuses(def);
                    CreateButton(_bodyContent, $"Equipar [{EquipmentManager.GetSlotDisplayName(def.EquipSlot)}] {def.Name} ({bonusTxt}) ×{st.Quantity}",
                        new Color(0.20f, 0.38f, 0.58f),
                        () => { _ctrl.EquipUnitItem(unit.UnitId, itemId); Refresh(); });
                }
            }
            if (!anyEquipFound)
            {
                AddBodyLabel("Nenhum equipamento disponível no inventário. Fabrique na aba Itens / Forja!");
            }
        }

        private void BuildSkillsAndClassesTab(CombatUnitState unit)
        {
            AddBodyHeader("Árvore de Classes (Primária & Secundária / Sub-Job)");
            foreach (JobType jt in Enum.GetValues(typeof(JobType)))
            {
                var jDef = JobCatalog.Get(jt);
                var prog = unit.GetOrCreateJobProgress(jt);
                bool unlocked = ExperienceSystem.IsJobUnlocked(unit, jt, out string missing);
                string badge = prog.IsMastered ? " [MESTRE]" : "";
                string line = unlocked
                    ? $"T{jDef.Tier} {jDef.Name} · Nv.{prog.JobLevel} · {prog.AvailableJp} JP{badge}"
                    : $"[BLOQUEADO] T{jDef.Tier} {jDef.Name} — {missing}";
                AddBodyLabel(line);

                if (unlocked)
                {
                    JobType cap = jt;
                    if (unit.ActiveJob != jt)
                    {
                        CreateButton(_bodyContent, $"  Definir Classe Primária: {jDef.Name}",
                            new Color(0.22f, 0.36f, 0.58f),
                            () => { _ctrl.SwitchUnitJob(unit.UnitId, cap); Refresh(); });
                    }
                    if (unit.ActiveJob != jt && unit.SecondaryJob != jt)
                    {
                        CreateButton(_bodyContent, $"  Definir Sub-Classe: {jDef.Name}",
                            new Color(0.30f, 0.24f, 0.50f),
                            () => { _ctrl.SetUnitSecondaryJob(unit.UnitId, cap); Refresh(); });
                    }
                    if (!unit.IsCurrentlyStudying && jt != JobType.Colonist)
                    {
                        CreateButton(_bodyContent, $"  Estudar Especialidade na Academia (24h/48h/78h ★): {jDef.Name}",
                            new Color(0.36f, 0.30f, 0.16f),
                            () => { _ctrl.Session.StartUnitClassStudy(unit.UnitId, cap); _ctrl.RefreshHudOnly(); Refresh(); });
                    }
                }
            }

            if (unit.IsCurrentlyStudying)
            {
                AddBodyLabel($"⏳ Estudando {JobCatalog.Get(unit.PendingStudyTargetJob).Name} (Tier {unit.StudyTierRolled}): {unit.StudyHoursRemaining:0.0}h restantes");
            }

            AddBodyHeader($"Habilidades & Passivas ({JobCatalog.Get(unit.ActiveJob).Name} / {JobCatalog.Get(unit.SecondaryJob).Name})");
            foreach (var sk in JobCatalog.Skills)
            {
                bool relevant = sk.OwnerJob == unit.ActiveJob || sk.OwnerJob == unit.SecondaryJob || unit.UnlockedSkillIds.Contains(sk.Id);
                if (!relevant) continue;

                string sid = sk.Id;
                bool learned = unit.UnlockedSkillIds.Contains(sid);
                if (!learned && sk.JpCost > 0)
                {
                    CreateButton(_bodyContent, $"Aprender {sk.Name} ({JobCatalog.Get(sk.OwnerJob).Name}) — {sk.JpCost} JP | {sk.Description}",
                        new Color(0.26f, 0.38f, 0.22f),
                        () => { _ctrl.UnlockSkillForUnit(unit.UnitId, sid); Refresh(); });
                }
                else if (learned && sk.Kind == SkillKind.Passive)
                {
                    bool eq = unit.EquippedPassiveId == sid;
                    CreateButton(_bodyContent, eq ? $"★ Passiva Equipada: {sk.Name}" : $"Equipar Passiva: {sk.Name} — {sk.Description}",
                        eq ? new Color(0.20f, 0.50f, 0.32f) : new Color(0.26f, 0.32f, 0.44f),
                        () => { _ctrl.EquipPassiveForUnit(unit.UnitId, sid); Refresh(); });
                }
                else if (learned)
                {
                    AddBodyLabel($"  ✓ {sk.Name} (MP {sk.MpCost} | Alc {sk.RangeMin}-{sk.RangeMax}) — {sk.Description}");
                }
            }
        }

        private void BuildBackpackAndFoodTab(GameSession s, CombatUnitState unit)
        {
            AddBodyHeader($"Mochila de Cura Nv.{s.MedicalBackpack.Tier} ({s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity} itens)");

            if (s.MedicalBackpack.StoredItems.Count == 0)
            {
                AddBodyLabel("Mochila vazia. Guarde poções do inventário abaixo para levar às expedições!");
            }
            else
            {
                foreach (var mb in s.MedicalBackpack.StoredItems)
                {
                    var def = ItemCatalog.Get(mb.ItemId);
                    string mid = mb.ItemId;
                    CreateButton(_bodyContent, $"Usar da Mochila: {def?.Name ?? mid} (×{mb.Quantity})",
                        new Color(0.18f, 0.46f, 0.32f),
                        () => { _ctrl.UseMedicalItemOnUnit(unit.UnitId, mid); Refresh(); });
                }
            }

            foreach (var st in s.Inventory.Stacks)
            {
                var def = ItemCatalog.Get(st.ItemId);
                if (def == null || !def.IsMedicalSupply) continue;
                string mid = st.ItemId;
                CreateButton(_bodyContent, $"Guardar na Mochila (+1): {def.Name} (Inv: ×{st.Quantity})",
                    new Color(0.20f, 0.36f, 0.48f),
                    () => { _ctrl.StoreMedicalItem(mid, 1); Refresh(); });
            }

            AddBodyHeader("Cura por Magia (Consome Mana / MP)");
            CreateButton(_bodyContent, $"Conjurar Bio-Cura em {unit.Name} (Gasta 8 MP)",
                new Color(0.28f, 0.28f, 0.56f),
                () => { _ctrl.CastFieldHealOnUnit(unit.UnitId, unit.UnitId); Refresh(); });

            AddBodyHeader("Comidas de Buff & Comidas Especiais (Base Principal)");
            bool anyFood = false;
            foreach (var st in s.Inventory.Stacks)
            {
                var def = ItemCatalog.Get(st.ItemId);
                if (def == null || def.Category != ItemCategory.Food) continue;
                anyFood = true;
                string fid = st.ItemId;
                CreateButton(_bodyContent, $"Comer Buff: {def.Name} (×{st.Quantity}) — {def.Description}",
                    def.IsSpecialFood ? new Color(0.48f, 0.24f, 0.52f) : new Color(0.46f, 0.32f, 0.16f),
                    () => { _ctrl.EatFoodBuffOnUnit(unit.UnitId, fid); Refresh(); });
            }
            if (!anyFood)
                AddBodyLabel("Nenhuma comida no inventário. Cozinhe na aba Itens / Forja!");
        }

        private static string FormatEquipmentBonuses(ItemDefinition d)
        {
            var p = new List<string>();
            if (d.BonusAtk != 0) p.Add($"ATK {(d.BonusAtk > 0 ? "+" : "")}{d.BonusAtk}");
            if (d.BonusMag != 0) p.Add($"MAG {(d.BonusMag > 0 ? "+" : "")}{d.BonusMag}");
            if (d.BonusDef != 0) p.Add($"DEF {(d.BonusDef > 0 ? "+" : "")}{d.BonusDef}");
            if (d.BonusSpeed != 0) p.Add($"SPD {(d.BonusSpeed > 0 ? "+" : "")}{d.BonusSpeed}");
            if (d.BonusMaxHp != 0) p.Add($"HP +{d.BonusMaxHp}");
            if (d.BonusMaxMp != 0) p.Add($"MP +{d.BonusMaxMp}");
            if (d.BonusRange != 0) p.Add($"Alc +{d.BonusRange}");
            if (d.BonusCritChance > 0f) p.Add($"Crit +{(int)(d.BonusCritChance * 100)}%");
            return p.Count > 0 ? string.Join(", ", p) : "Utilitário";
        }

        private void AddBodyHeader(string text)
        {
            var go = new GameObject("Hdr", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(_bodyContent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 28f;
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = 16;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.45f, 0.88f, 1.0f);
            txt.text = "══ " + text + " ══";
            txt.alignment = TextAnchor.MiddleLeft;
        }

        private void AddBodyLabel(string text)
        {
            var go = new GameObject("Lbl", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(_bodyContent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 24f;
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = 14;
            txt.color = new Color(0.86f, 0.90f, 0.96f);
            txt.text = text;
            txt.alignment = TextAnchor.MiddleLeft;
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = bgColor;
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var txt = go.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = Color.white;
            txt.text = content;
            return txt;
        }

        private Button CreateButton(Transform parent, string label, Color bgColor, Action onClick,
            Vector2? anchorMin = null, Vector2? anchorMax = null, Vector2? offsetMin = null, Vector2? offsetMax = null)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 32f;

            if (anchorMin.HasValue)
            {
                var rt = (RectTransform)go.transform;
                rt.anchorMin = anchorMin.Value;
                rt.anchorMax = anchorMax.Value;
                rt.offsetMin = offsetMin.Value;
                rt.offsetMax = offsetMax.Value;
            }

            go.GetComponent<Image>().color = bgColor;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText(go.transform, "Label", label, 14, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                new Vector2(6f, 2f), new Vector2(-6f, -2f));
            return btn;
        }
    }
}
