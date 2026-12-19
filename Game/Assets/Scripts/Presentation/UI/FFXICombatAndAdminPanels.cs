using System;
using System.Text;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painéis exclusivos de Combate FFXI em Tempo Real (UI Toolkit USS/CSS):
    /// - HUD de Combate RT (Alvo, Janela 10s Magic Burst, TP 0-3000, Weapon Skills, Magias)
    /// - Painel ADM de Combate (Tabela CE/VE/TE ao vivo, Haste/Delay, Overcap Dual Wield, botões de teste)
    /// - Tela de Vitória &amp; Recompensas (4 Pilares: Pó de Estrela, Moedas, Loots de Cristal, Herança Lendária)
    /// </summary>
    public sealed class FFXICombatAndAdminPanels : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private RealTimeTacticalCombatEngine _engine;

        private Label _targetInfoLabel;
        private VisualElement _topBossFrame;
        private VisualElement _topBossHpFill;
        private VisualElement _topBossFlashOverlay;
        private Label _topBossTitleLabel;
        private int _lastBossHp = -1;
        private Label _mbCountdownLabel;
        private Label _partyTpLabel;
        private Label _admEnmityLabel;
        private Label _admHasteLabel;
        private Label _victorySummaryLabel;
        private VisualElement _victoryOverlay;
        private VisualElement _victoryPillarsContainer;
        private Button _adminPanelDevBtn;
        private Action _onVictoryContinueCallback;

        // bg_combat_hud_bar.png é 1024×147. No painel de 1280 px a altura proporcional é 183.75.
        private const float CombatHudBarWidth = 1280f;
        private const float CombatHudBarArtWidth = 1024f;
        private const float CombatHudBarArtHeight = 147f;
        private const float CombatHudBarHeight = CombatHudBarWidth * CombatHudBarArtHeight / CombatHudBarArtWidth;

        public void Initialize(UIThemeAndPanelManager uiManager, RealTimeTacticalCombatEngine engine)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _engine = engine;

            BuildCombatHudPanel();
            BuildCombatAdminPanel();
            BuildVictoryRewardsPanel();

            DevModeController.OnDevModeChanged -= HandleDevModeChanged;
            DevModeController.OnDevModeChanged += HandleDevModeChanged;
            DevModeController.ApplyDevVisibility(_adminPanelDevBtn);
        }

        private void OnDestroy()
        {
            DevModeController.OnDevModeChanged -= HandleDevModeChanged;
        }

        private void HandleDevModeChanged(bool _)
        {
            DevModeController.ApplyDevVisibility(_adminPanelDevBtn);
        }

        private void BuildCombatHudPanel()
        {
            var root = new VisualElement();
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.top = 0;
            root.style.bottom = 0;
            root.style.justifyContent = Justify.SpaceBetween;
            root.style.alignItems = Align.Center;
            root.pickingMode = PickingMode.Ignore;

            // Barra de Vida do Monstro no TOPO com classes USS/CSS estilo Tailwind (.pd-boss-hit-shake / .pd-boss-hit-flash)
            _topBossFrame = new VisualElement();
            _topBossFrame.AddToClassList("pd-boss-target-frame");
            _topBossFrame.style.width = 560;
            _topBossFrame.style.marginTop = 10;
            _topBossFrame.style.paddingLeft = 14;
            _topBossFrame.style.paddingRight = 14;
            _topBossFrame.style.paddingTop = 6;
            _topBossFrame.style.paddingBottom = 8;
            var headerBossTex = Resources.Load<Texture2D>("Textures/UI/hud_header/hud_boss_hp_frame");
            if (headerBossTex != null) _topBossFrame.style.backgroundImage = new StyleBackground(headerBossTex);
            else _ui.ApplyArtIfPresent(_topBossFrame, "hud_boss_hp_frame");

            _topBossTitleLabel = new Label("Alvo: Aguardando inimigo...");
            _topBossTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _topBossTitleLabel.style.fontSize = 15;
            _topBossTitleLabel.style.color = new Color(1.0f, 0.85f, 0.42f);
            _topBossTitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _topBossTitleLabel.style.marginBottom = 4;
            _topBossFrame.Add(_topBossTitleLabel);

            var hpTrack = new VisualElement();
            hpTrack.style.height = 16;
            hpTrack.style.backgroundColor = new Color(0.10f, 0.03f, 0.04f, 0.94f);
            hpTrack.style.borderTopLeftRadius = 3;
            hpTrack.style.borderTopRightRadius = 3;
            hpTrack.style.borderBottomLeftRadius = 3;
            hpTrack.style.borderBottomRightRadius = 3;
            hpTrack.style.overflow = Overflow.Hidden;
            hpTrack.style.position = Position.Relative;

            _topBossHpFill = new VisualElement();
            _topBossHpFill.AddToClassList("pd-hp-bar-smooth");
            _topBossHpFill.style.height = Length.Percent(100);
            _topBossHpFill.style.width = Length.Percent(100);
            _topBossHpFill.style.backgroundColor = new Color(0.84f, 0.16f, 0.20f, 1f);
            hpTrack.Add(_topBossHpFill);

            _topBossFlashOverlay = new VisualElement();
            _topBossFlashOverlay.AddToClassList("pd-boss-hit-flash");
            _topBossFlashOverlay.style.position = Position.Absolute;
            _topBossFlashOverlay.style.left = 0;
            _topBossFlashOverlay.style.right = 0;
            _topBossFlashOverlay.style.top = 0;
            _topBossFlashOverlay.style.bottom = 0;
            _topBossFlashOverlay.style.opacity = 0;
            hpTrack.Add(_topBossFlashOverlay);

            _topBossFrame.Add(hpTrack);
            root.Add(_topBossFrame);

            var bar = new VisualElement();
            bar.name = "ffxi_combat_hud_bar";
            bar.AddToClassList("pd-panel");
            bar.style.width = CombatHudBarWidth;
            bar.style.minHeight = CombatHudBarHeight;
            bar.style.marginBottom = 14;
            bar.style.paddingTop = 12;
            bar.style.paddingBottom = 12;
            bar.style.position = Position.Relative;
            // A arte 1024×147 fica num elemento de fundo com a proporção certa
            // (scale-to-fit). Se os rótulos/botões precisarem de mais altura, o painel
            // cresce e os caps das pontas não esticam.
            bar.style.backgroundColor = Color.clear;
            bar.style.backgroundImage = StyleKeyword.None;
            bar.style.borderTopWidth = 0;
            bar.style.borderBottomWidth = 0;
            bar.style.borderLeftWidth = 0;
            bar.style.borderRightWidth = 0;

            var barArt = new VisualElement();
            barArt.name = "ffxi_combat_hud_bar_art";
            barArt.pickingMode = PickingMode.Ignore;
            barArt.style.position = Position.Absolute;
            barArt.style.left = 0;
            barArt.style.right = 0;
            barArt.style.top = 0;
            barArt.style.bottom = 0;
            barArt.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            _ui.ApplyArtIfPresent(barArt, "bg_combat_hud_bar");
            bar.Add(barArt);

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
            actions.name = "ffxi_combat_actions_bar";
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.flexWrap = Wrap.Wrap;
            actions.style.alignItems = Align.Center;

            AddActionBtn(actions, "ENGAGE", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));
                if (enemy != null) _engine.Engage("hero", enemy.UnitId);
            }, "action_engage");
            AddActionBtn(actions, "SAVAGE BLADE", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));
                if (enemy != null) _engine.ExecuteWeaponSkill("hero", enemy.UnitId, "ws_savage_blade");
            }, "ws_savage_blade");
            AddActionBtn(actions, "BLADE SHUN", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));
                if (enemy != null) _engine.ExecuteWeaponSkill("hero", enemy.UnitId, "ws_blade_shun");
            }, "ws_blade_shun");
            AddActionBtn(actions, "FOGO (MB)", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));
                if (enemy != null) _engine.CastElementalMagic("hero", enemy.UnitId, ElementType.Fire, 220, 24);
            }, "arc_fire");
            AddActionBtn(actions, "GELO (MB)", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));
                if (enemy != null) _engine.CastElementalMagic("hero", enemy.UnitId, ElementType.Ice, 220, 24);
            }, "arc_bliz");
            AddActionBtn(actions, "RAIO (MB)", () =>
            {
                var enemy = _engine?.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));
                if (enemy != null) _engine.CastElementalMagic("hero", enemy.UnitId, ElementType.Lightning, 220, 24);
            }, "arc_thun");
            AddActionBtn(actions, "UTSUSEMI", () =>
            {
                _engine?.CastUtsusemiShadows("hero", 4);
            }, "action_utsusemi");
            AddActionBtn(actions, "ROLLBACK", () =>
            {
                _engine?.CastQuantumRollback("hero", "hero", 45f);
            }, "action_rollback");
            _adminPanelDevBtn = AddActionBtn(actions, "[DEV] PAINEL ADM", () => _ui.ToggleExclusive(ExclusivePanelId.CombatAdmin), "action_admin_panel");
            DevModeController.ApplyDevVisibility(_adminPanelDevBtn);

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
            AddActionBtn(tools, "[QA] CLASSES + MOCHILA ∞ + EQUIPES", () =>
            {
                var boot = FindFirstObjectByType<GameBootstrapController>();
                if (boot != null && boot.Session != null)
                {
                    var s = boot.Session.ApplyQaSandboxGrant(autoPersist: true);
                    if (_admHasteLabel != null)
                        _admHasteLabel.text = $"[QA OK] +{s.ClassesUnlocked} classes · +{s.EquipmentAdded}/{s.TotalEquipmentCatalogCount} equipamentos · Mochila ∞ · {s.Gold:N0} SOB · {s.StatPoints:N0} Status · {s.JobPoints:N0} JB";
                }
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

            // Brasão Superior Orbital Cósmico de ANU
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

            var okBtn = new Button(() =>
            {
                PanelTransitionAnimator.Hide(_victoryOverlay); // fade + zoom 1→0,975 (instantâneo no modo leve)
                var cb = _onVictoryContinueCallback;
                _onVictoryContinueCallback = null;
                cb?.Invoke();
            })
            {
                text = "✦ COLETAR DESPOJOS & CONTINUAR JORNADA"
            };
            okBtn.AddToClassList("pd-btn-gold");
            card.Add(okBtn);

            _victoryOverlay.Add(card);
            _ui.Root.Add(_victoryOverlay);
            PanelTransitionAnimator.SetZoomTarget(_victoryOverlay, card); // fundo só faz fade; o cartão faz zoom/subida
            PanelTransitionAnimator.ForceHidden(_victoryOverlay);
        }

        public void ShowVictoryRewards(BattleEndRewards rewards, Action onContinue = null)
        {
            if (rewards == null || _victorySummaryLabel == null) return;
            _onVictoryContinueCallback = onContinue;

            if (_victoryPillarsContainer != null)
            {
                _victoryPillarsContainer.Clear();

                // 1º Pilar: Pó de Estrela
                _victoryPillarsContainer.Add(BuildLootPillarRow(
                    "loot_slot_tier2_rare",
                    "icon_crystal_dust",
                    "1º PILAR — PÓ DE ESTRELA (EVOLUÇÃO DE ARMAS TIER 1–5)",
                    $"+{rewards.CrystalDustEarned} Pó de Estrela puro extraído dos inimigos cristalizados",
                    new Color(0.20f, 0.92f, 1.0f)));

                // 2º Pilar: Moedas Soberanas & Recursos
                _victoryPillarsContainer.Add(BuildLootPillarRow(
                    "loot_slot_tier1_common",
                    "loot_screen_04_icon_sovereign_coins",
                    "2º PILAR — SOB & RECURSOS DO SETOR",
                    $"+{rewards.GoldEarned:N0} SOB   |   +{rewards.MetalsEarned} Metais   |   +{rewards.OrganicEarned} Biomassa   |   +{rewards.MineralsEarned} Minerais",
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
            sb.Append($"Resumo: +{rewards.CrystalDustEarned} Pó de Estrela | +{rewards.GoldEarned:N0} SOB | {rewards.CollectedLootItems.Count} Loots | {rewards.InheritedLegendaryWeapons.Count} Herança(s) Lendária(s).");
            _victorySummaryLabel.text = sb.ToString();
            PanelTransitionAnimator.Show(_victoryOverlay);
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
            var enemy = _engine.Combatants.Find(c => !c.IsPlayerTeam && ArenaHpDisplay.IsDisplayedAlive(c));
            if (enemy != null && _targetInfoLabel != null)
            {
                string aggroHolder = enemy.Enmity.GetTopHateUnitId() ?? "—";
                _targetInfoLabel.text = $"Alvo: {enemy.Name} · HP {ArenaHpDisplay.Displayed(enemy):N0}/{enemy.MaxHp:N0} · Aggro: {aggroHolder}";
                _mbCountdownLabel.text = enemy.SkillchainState.IsMagicBurstOpen
                    ? $"MAGIC BURST [{enemy.SkillchainState.LastFormedSkillchain}] — {enemy.SkillchainState.MagicBurstWindowRemaining:0.0}s!"
                    : "Magic Burst: Inativo";

                if (_topBossTitleLabel != null && _topBossHpFill != null)
                {
                    float pct = enemy.MaxHp > 0 ? Mathf.Clamp01((float)ArenaHpDisplay.Displayed(enemy) / enemy.MaxHp) * 100f : 0f;
                    _topBossTitleLabel.text = $"Nv.{enemy.Level}  {enemy.Name}  ·  {ArenaHpDisplay.Displayed(enemy):N0} / {enemy.MaxHp:N0} ({pct:0}%)  [Aggro: {aggroHolder}]";
                    _topBossHpFill.style.width = Length.Percent(pct);

                    // Efeito CSS/Tailwind USS: tremidinha + flash branco-dourado quando o monstro toma dano!
                    if (_lastBossHp > ArenaHpDisplay.Displayed(enemy) && _lastBossHp > 0)
                        TriggerUssBossHitShakeAndFlash();
                    _lastBossHp = ArenaHpDisplay.Displayed(enemy);
                }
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

        private void TriggerUssBossHitShakeAndFlash()
        {
            if (_topBossFrame == null) return;
            _topBossFrame.RemoveFromClassList("pd-boss-hit-shake-right");
            _topBossFrame.AddToClassList("pd-boss-hit-shake-left");
            if (_topBossFlashOverlay != null) _topBossFlashOverlay.style.opacity = 0.90f;

            _topBossFrame.schedule.Execute(() =>
            {
                _topBossFrame.RemoveFromClassList("pd-boss-hit-shake-left");
                _topBossFrame.AddToClassList("pd-boss-hit-shake-right");
                if (_topBossFlashOverlay != null) _topBossFlashOverlay.style.opacity = 0.40f;
            }).StartingIn(65);

            _topBossFrame.schedule.Execute(() =>
            {
                _topBossFrame.RemoveFromClassList("pd-boss-hit-shake-right");
                if (_topBossFlashOverlay != null) _topBossFlashOverlay.style.opacity = 0f;
            }).StartingIn(145);
        }

        private Button AddActionBtn(VisualElement parent, string text, Action onClick, string skillIconId = null)
        {
            var btn = new Button(onClick);
            btn.AddToClassList("pd-btn-primary");
            btn.style.marginRight = 6;
            btn.style.marginBottom = 4;
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.paddingLeft = 6;
            btn.style.paddingRight = 10;
            btn.style.paddingTop = 4;
            btn.style.paddingBottom = 4;
            _ui.ApplyArtIfPresent(btn, "btn_primary_9slice");

            if (!string.IsNullOrEmpty(skillIconId))
            {
                Texture2D iconTex = CombatSkillIconResolver.Resolve(skillIconId);
                if (iconTex != null)
                {
                    var iconBox = new VisualElement();
                    iconBox.name = "skill_icon_" + skillIconId;
                    iconBox.style.width = 32;
                    iconBox.style.height = 32;
                    iconBox.style.marginRight = 7;
                    iconBox.style.backgroundColor = new Color(0.05f, 0.08f, 0.14f, 0.90f);
                    iconBox.style.borderTopWidth = 1;
                    iconBox.style.borderBottomWidth = 1;
                    iconBox.style.borderLeftWidth = 1;
                    iconBox.style.borderRightWidth = 1;
                    iconBox.style.borderTopColor = new Color(0.28f, 0.78f, 0.98f, 0.75f);
                    iconBox.style.borderBottomColor = new Color(0.28f, 0.78f, 0.98f, 0.75f);
                    iconBox.style.borderLeftColor = new Color(0.28f, 0.78f, 0.98f, 0.75f);
                    iconBox.style.borderRightColor = new Color(0.28f, 0.78f, 0.98f, 0.75f);
                    iconBox.style.borderTopLeftRadius = 4;
                    iconBox.style.borderTopRightRadius = 4;
                    iconBox.style.borderBottomLeftRadius = 4;
                    iconBox.style.borderBottomRightRadius = 4;

                    var img = new Image { image = iconTex, scaleMode = ScaleMode.ScaleToFit };
                    img.style.width = Length.Percent(100);
                    img.style.height = Length.Percent(100);
                    iconBox.Add(img);
                    btn.Add(iconBox);
                }
            }

            var lbl = new Label(text);
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.fontSize = 12;
            lbl.style.color = new Color(0.96f, 0.98f, 1.0f);
            btn.Add(lbl);

            parent.Add(btn);
            return btn;
        }
    }
}
