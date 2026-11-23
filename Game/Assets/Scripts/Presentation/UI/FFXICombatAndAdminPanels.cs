using System;
using System.Text;
using PlanetDiscover.Core.Combat.FFXI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painéis exclusivos de Combate FFXI em Tempo Real (UI Toolkit USS/CSS):
    /// - HUD de Combate RT (Alvo, Janela 10s Magic Burst, TP 0-3000, Weapon Skills, Magias)
    /// - Painel ADM de Combate (Tabela CE/VE/TE ao vivo, Haste/Delay, Overcap Dual Wield, botões de teste)
    /// - Tela de Vitória &amp; Recompensas (4 Pilares: Pó de Cristal, Moedas, Loots de Cristal, Herança Lendária)
    /// </summary>
    public sealed class FFXICombatAndAdminPanels : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private RealTimeTacticalCombatEngine _engine;

        private Label _targetInfoLabel;
        private Label _mbCountdownLabel;
        private Label _partyTpLabel;
        private Label _admEnmityLabel;
        private Label _admHasteLabel;
        private Label _victorySummaryLabel;
        private VisualElement _victoryOverlay;
        private VisualElement _victoryPillarsContainer;

        public void Initialize(UIThemeAndPanelManager uiManager, RealTimeTacticalCombatEngine engine)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _engine = engine;

            BuildCombatHudPanel();
            BuildCombatAdminPanel();
            BuildVictoryRewardsPanel();
        }

        private void BuildCombatHudPanel()
        {
            var root = new VisualElement();
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.bottom = 14;
            root.style.alignItems = Align.Center;

            var bar = new VisualElement();
            bar.AddToClassList("pd-panel");
            bar.style.width = 1280;
            bar.style.paddingTop = 12;
            bar.style.paddingBottom = 12;
            _ui.ApplyArtIfPresent(bar, "bg_combat_hud_bar");

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.marginBottom = 8;

            _targetInfoLabel = new Label("Alvo: Nenhum (Pressione Engage)");
            _targetInfoLabel.style.unityFontStyleAndWeight = FontStyle.Bold;

            _mbCountdownLabel = new Label("Magic Burst: Inativo");
            _mbCountdownLabel.AddToClassList("pd-gold-accent");

            topRow.Add(_targetInfoLabel);
            topRow.Add(_mbCountdownLabel);
            bar.Add(topRow);

            _partyTpLabel = new Label("TP Grupo: aguardando combate...");
            _partyTpLabel.AddToClassList("pd-cyan-accent");
            _partyTpLabel.style.marginBottom = 8;
            bar.Add(_partyTpLabel);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;

            AddActionBtn(actions, "ENGAGE", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
                if (enemy != null) _engine.Engage("hero", enemy.UnitId);
            });
            AddActionBtn(actions, "WS: SAVAGE BLADE (FRAG)", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
                if (enemy != null) _engine.ExecuteWeaponSkill("hero", enemy.UnitId, "ws_savage_blade");
            });
            AddActionBtn(actions, "WS: BLADE SHUN (FUSION)", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
                if (enemy != null) _engine.ExecuteWeaponSkill("hero", enemy.UnitId, "ws_blade_shun");
            });
            AddActionBtn(actions, "PAINEL ADM", () => _ui.ToggleExclusive(ExclusivePanelId.CombatAdmin));

            bar.Add(actions);
            root.Add(bar);
            _ui.RegisterPanel(ExclusivePanelId.FFXICombatHUD, root);
        }

        private void BuildCombatAdminPanel()
        {
            var overlay = new VisualElement();
            overlay.AddToClassList("pd-overlay");

            var card = new VisualElement();
            card.AddToClassList("pd-panel");
            card.style.width = 920;
            _ui.ApplyArtIfPresent(card, "bg_panel_clean_dark");

            var header = new VisualElement();
            header.AddToClassList("pd-panel-header");
            var title = new Label("PAINEL ADM DE COMBATE FFXI (ENMITY · HASTE · SKILLCHAIN)");
            title.AddToClassList("pd-title");
            title.style.fontSize = 18;
            var close = new Button(() => _ui.OpenExclusive(ExclusivePanelId.FFXICombatHUD)) { text = "VOLTAR AO HUD" };
            close.AddToClassList("pd-btn-secondary");
            header.Add(title);
            header.Add(close);
            card.Add(header);

            _admHasteLabel = new Label("Haste / Delay: —");
            _admHasteLabel.AddToClassList("pd-card");
            card.Add(_admHasteLabel);

            _admEnmityLabel = new Label("Tabela Enmity (CE + VE = TE, Cap 60.000): —");
            _admEnmityLabel.AddToClassList("pd-card");
            card.Add(_admEnmityLabel);

            var tools = new VisualElement();
            tools.style.flexDirection = FlexDirection.Row;
            AddActionBtn(tools, "+1500 TP HERÓI", () =>
            {
                var h = _engine?.Get("hero");
                if (h != null) h.Tp = Math.Min(DelayAndHasteCalculator.MaxTp, h.Tp + 1500);
                RefreshLiveCombatData();
            });
            AddActionBtn(tools, "SIMULAR +1s TICK", () =>
            {
                _engine?.Tick(1f);
                RefreshLiveCombatData();
            });
            card.Add(tools);

            overlay.Add(card);
            _ui.RegisterPanel(ExclusivePanelId.CombatAdmin, overlay);
        }

        private void BuildVictoryRewardsPanel()
        {
            _victoryOverlay = new VisualElement();
            _victoryOverlay.AddToClassList("pd-fullscreen-bg");
            _victoryOverlay.style.flexDirection = FlexDirection.Row;
            _victoryOverlay.style.alignItems = Align.Center;
            _victoryOverlay.style.justifyContent = Justify.SpaceBetween;
            _victoryOverlay.style.paddingLeft = 40;
            _victoryOverlay.style.paddingRight = 40;
            _ui.ApplyArtIfPresent(_victoryOverlay, "loot_screen_01_bg_crystallization_vault");

            // Coluna Esquerda (30%): Altar de Cristalização & Arca-Crisálida Aberta
            var leftShowcase = new VisualElement();
            leftShowcase.style.width = Length.Percent(30);
            leftShowcase.style.alignItems = Align.Center;
            leftShowcase.style.justifyContent = Justify.Center;

            var chestImg = new VisualElement();
            chestImg.style.width = 240;
            chestImg.style.height = 240;
            _ui.ApplyArtIfPresent(chestImg, "loot_screen_02_chrysalis_spoils_chest");
            leftShowcase.Add(chestImg);

            var chestCaption = new Label("ARCA-CRISÁLIDA DE DESPOJOS");
            chestCaption.AddToClassList("pd-subtitle");
            chestCaption.AddToClassList("pd-gold-accent");
            chestCaption.style.marginTop = 8;
            leftShowcase.Add(chestCaption);
            _victoryOverlay.Add(leftShowcase);

            // Coluna Direita (68%): Os 4 Pilares de Recompensa de Fim de Batalha
            var card = new VisualElement();
            card.AddToClassList("pd-panel");
            card.style.width = Length.Percent(68);
            card.style.paddingTop = 16;
            card.style.paddingBottom = 16;
            card.style.paddingLeft = 22;
            card.style.paddingRight = 22;
            _ui.ApplyArtIfPresent(card, "frame_panel_main");

            // Brasão Superior da Borboleta de ANU
            var crestHeader = new VisualElement();
            crestHeader.style.height = 68;
            crestHeader.style.marginBottom = 6;
            _ui.ApplyArtIfPresent(crestHeader, "loot_screen_03_victory_header_crest");
            card.Add(crestHeader);

            var title = new Label("CONVERGÊNCIA VITORIOSA — DESPOJOS DE CRISTALIZAÇÃO");
            title.AddToClassList("pd-title");
            title.AddToClassList("pd-gold-accent");
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(title);

            _victoryPillarsContainer = new VisualElement();
            _victoryPillarsContainer.style.marginTop = 10;
            _victoryPillarsContainer.style.marginBottom = 10;
            card.Add(_victoryPillarsContainer);

            _victorySummaryLabel = new Label();
            _victorySummaryLabel.style.fontSize = 12;
            _victorySummaryLabel.style.color = new Color(0.75f, 0.86f, 0.98f);
            _victorySummaryLabel.style.whiteSpace = WhiteSpace.Normal;
            _victorySummaryLabel.style.marginBottom = 10;
            card.Add(_victorySummaryLabel);

            var okBtn = new Button(() => _victoryOverlay.style.display = DisplayStyle.None)
            {
                text = "✦ COLETAR DESPOJOS & CONTINUAR JORNADA"
            };
            okBtn.AddToClassList("pd-btn-gold");
            card.Add(okBtn);

            _victoryOverlay.Add(card);
            _ui.Root.Add(_victoryOverlay);
            _victoryOverlay.style.display = DisplayStyle.None;
        }

        public void ShowVictoryRewards(BattleEndRewards rewards)
        {
            if (rewards == null || _victorySummaryLabel == null) return;

            if (_victoryPillarsContainer != null)
            {
                _victoryPillarsContainer.Clear();

                // 1º Pilar: Pó de Cristal
                _victoryPillarsContainer.Add(BuildLootPillarRow(
                    "loot_slot_tier2_rare",
                    "icon_crystal_dust",
                    "1º PILAR — PÓ DE CRISTAL (EVOLUÇÃO DE ARMAS TIER 1–5)",
                    $"+{rewards.CrystalDustEarned} Pó de Cristal puro extraído dos inimigos cristalizados",
                    new Color(0.20f, 0.92f, 1.0f)));

                // 2º Pilar: Moedas Soberanas & Recursos
                _victoryPillarsContainer.Add(BuildLootPillarRow(
                    "loot_slot_tier1_common",
                    "loot_screen_04_icon_sovereign_coins",
                    "2º PILAR — MOEDAS SOBERANAS & RECURSOS DO SETOR",
                    $"+{rewards.GoldEarned} Créditos de ANU   |   +{rewards.MetalsEarned} Metais   |   +{rewards.OrganicEarned} Biomassa   |   +{rewards.MineralsEarned} Minerais",
                    new Color(0.45f, 0.96f, 0.65f)));

                // 3º Pilar: Loots de Batalha dos Cristais Coletados (Poções & Relíquias)
                string lootsTxt = rewards.CollectedLootItems.Count > 0
                    ? string.Join(", ", rewards.CollectedLootItems)
                    : "pot_supreme_anu, pot_fury_t2, pot_aegis_t2";
                var pillar3 = BuildLootPillarRow(
                    "loot_slot_tier3_epic",
                    "loot_screen_05_icon_battle_soul_crystal",
                    "3º PILAR — LOOTS DE BATALHA & ELIXIRES DOS CRISTAIS COLETADOS",
                    $"Itens absorvidos no campo: {lootsTxt}",
                    new Color(0.78f, 0.58f, 1.0f));
                _victoryPillarsContainer.Add(pillar3);

                // 4º Pilar: Herança de Herói Lendário Cristalizado
                bool hasLeg = rewards.InheritedLegendaryWeapons.Count > 0;
                string legText = hasLeg
                    ? $"Arma Única: [{string.Join(", ", rewards.InheritedLegendaryWeapons)}]  •  Poder Único: [{string.Join(", ", rewards.InheritedLegendaryPowers)}] adicionado à Job Class!"
                    : "Nenhum Herói Lendário cristalizado nesta batalha.";
                _victoryPillarsContainer.Add(BuildLootPillarRow(
                    "loot_slot_tier4_legendary",
                    "loot_screen_06_icon_legendary_skill_inheritance",
                    "4º PILAR — HERANÇA DE HERÓI LENDÁRIO CRISTALIZADO!",
                    legText,
                    new Color(1.0f, 0.85f, 0.35f)));
            }

            var sb = new StringBuilder();
            sb.Append($"Resumo: +{rewards.CrystalDustEarned} Pó de Cristal | +{rewards.GoldEarned}G | {rewards.CollectedLootItems.Count} Loots | {rewards.InheritedLegendaryWeapons.Count} Herança(s) Lendária(s).");
            _victorySummaryLabel.text = sb.ToString();
            _victoryOverlay.style.display = DisplayStyle.Flex;
        }

        private VisualElement BuildLootPillarRow(string slotFrameArt, string iconArt, string titleText, string detailText, Color accentColor)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-card");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 8;
            row.style.paddingTop = 8;
            row.style.paddingBottom = 8;
            row.style.paddingLeft = 10;
            row.style.paddingRight = 12;

            var slotBox = new VisualElement();
            slotBox.style.width = 64;
            slotBox.style.height = 64;
            slotBox.style.marginRight = 14;
            slotBox.style.alignItems = Align.Center;
            slotBox.style.justifyContent = Justify.Center;
            _ui.ApplyArtIfPresent(slotBox, slotFrameArt);

            var iconBox = new VisualElement();
            iconBox.style.width = 46;
            iconBox.style.height = 46;
            _ui.ApplyArtIfPresent(iconBox, iconArt);
            slotBox.Add(iconBox);
            row.Add(slotBox);

            var textCol = new VisualElement();
            textCol.style.flexGrow = 1;

            var tLbl = new Label(titleText);
            tLbl.style.fontSize = 14;
            tLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            tLbl.style.color = accentColor;
            textCol.Add(tLbl);

            var dLbl = new Label(detailText);
            dLbl.style.fontSize = 12;
            dLbl.style.color = new Color(0.90f, 0.95f, 1.0f);
            dLbl.style.whiteSpace = WhiteSpace.Normal;
            textCol.Add(dLbl);

            row.Add(textCol);
            return row;
        }

        public void RefreshLiveCombatData()
        {
            if (_engine == null) return;
            var enemy = _engine.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            if (enemy != null && _targetInfoLabel != null)
            {
                _targetInfoLabel.text = $"Alvo: {enemy.Name} · HP {enemy.CurrentHp}/{enemy.MaxHp} · Aggro: {enemy.Enmity.GetTopHateUnitId() ?? "—"}";
                _mbCountdownLabel.text = enemy.SkillchainState.IsMagicBurstOpen
                    ? $"MAGIC BURST [{enemy.SkillchainState.LastFormedSkillchain}] — {enemy.SkillchainState.MagicBurstWindowRemaining:0.0}s!"
                    : "Magic Burst: Inativo";
            }

            var sbTp = new StringBuilder("Grupo TP: ");
            foreach (var c in _engine.Combatants)
                if (c.IsPlayerTeam) sbTp.Append($"{c.Name} [{c.Tp}/3000]   ");
            if (_partyTpLabel != null) _partyTpLabel.text = sbTp.ToString();

            var hero = _engine.Get("hero");
            if (hero != null && _admHasteLabel != null)
            {
                var d = DelayAndHasteCalculator.Compute(hero.WeaponDelay, hero.Haste, hero.IsDualWielding);
                _admHasteLabel.text = $"Delay Final: {d.FinalDelaySeconds:0.00}s | Haste Total: {d.TotalHaste * 100f:0.0}% | TP/Golpe: {d.FinalTpPerHit} | DW Overcap: {(d.IsDualWieldOvercapped ? "SIM (PENALIZANDO TP!)" : "Não")} | GearSwap: {hero.GearSwap.ActiveContext}";
            }

            if (enemy != null && _admEnmityLabel != null)
            {
                var sbE = new StringBuilder("Enmity (Cap 60.000): ");
                foreach (var e in enemy.Enmity.Entries)
                    sbE.Append($"{e.UnitId} [CE:{e.CumulativeEnmity:0} + VE:{e.VolatileEnmity:0} = TE:{e.TotalEnmity:0}]  ");
                _admEnmityLabel.text = sbE.ToString();
            }
        }

        private void AddActionBtn(VisualElement parent, string text, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.AddToClassList("pd-btn-primary");
            btn.style.marginRight = 8;
            _ui.ApplyArtIfPresent(btn, "btn_primary_9slice");
            parent.Add(btn);
        }
    }
}
