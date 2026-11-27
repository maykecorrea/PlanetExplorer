using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat.FFXI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painéis exclusivos do Menu RPG Pré-Luta (UI Toolkit USS/CSS):
    /// - Painel 3: Grupo &amp; Trusts IA (Herói + até 5 Trusts com papel Tank/Healer/Support/DD/MagicBurster)
    /// - Painel 4: Classes (1-100), Subjob (até 59 via Master Levels) &amp; 22 Supremas Divindades (Lv. 100)
    /// - Painel 5: Personagem 3D Real em Idle + Armas Únicas (5 Tiers / 100 Níveis com Pó de Cristal) &amp; GearSwap
    /// </summary>
    public sealed class RpgPreBattlePanels : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private Hero3DInspectionStage _heroStage;
        private CombatFloatingFeedbackController _feedback;
        private FFXIProgressionState _progression;
        private WeaponEvolutionState _activeWeapon;
        private int _crystalDust = 1200;

        // Referências dinâmicas
        private Label _classSummaryLabel;
        private Label _deityStatusLabel;
        private Button _activateDeityBtn;
        private Label _weaponHeaderLabel;
        private Label _weaponTierInfoLabel;
        private Label _crystalDustLabel;
        private Label _gearSwapActiveLabel;
        private PartyGroupState _partyGroup;
        private Action _onPartyChanged;
        private Label _partyHeaderLabel;
        private VisualElement _trustListContainer;
        private VisualElement _recruitListContainer;

        public event Action<string> OnBodyPartClicked;
        public event Action<EquipsetContext> OnGearSwapContextSelected;

        public void BindPartyGroup(PartyGroupState partyGroup, Action onPartyChanged = null)
        {
            _partyGroup = partyGroup ?? new PartyGroupState();
            _onPartyChanged = onPartyChanged;
            RefreshTrustList();
        }

        public void Initialize(
            UIThemeAndPanelManager uiManager,
            FFXIProgressionState progression = null,
            WeaponEvolutionState starterWeapon = null,
            Hero3DInspectionStage heroStage = null,
            CombatFloatingFeedbackController feedback = null)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _heroStage = heroStage;
            _feedback = feedback;
            _progression = progression ?? new FFXIProgressionState { CharacterLevel = 99, EquippedItemLevel = 119 };
            _activeWeapon = starterWeapon ?? WeaponTierAndCrystalLootSystem.CreateStarterWeaponForClass(_progression.MainArcanaClassId);

            SeedDefaultTrusts();
            BuildPartyAndTrustsPanel();
            BuildClassesAndDeitiesPanel();
            BuildEquipmentAndWeaponTierPanel();
        }

        private void SeedDefaultTrusts()
        {
            if (_partyGroup == null)
                _partyGroup = new PartyGroupState();
        }

        private void BuildPartyAndTrustsPanel()
        {
            var overlay = CreateModalShell("SISTEMA DE PARTY — GRUPO DE ATÉ 5 MEMBROS", "bg_panel_clean_dark", 1040, 680, out var body);

            var info = new Label("Monte sua Party de 1 até 5 membros (1 Líder + até 4 Aliados). As alterações entram imediatamente na Arena Branca e nas Batalhas!");
            info.AddToClassList("pd-subtitle");
            info.style.whiteSpace = WhiteSpace.Normal;
            info.style.marginBottom = 8;
            body.Add(info);

            var quickRow = new VisualElement();
            quickRow.style.flexDirection = FlexDirection.Row;
            quickRow.style.alignItems = Align.Center;
            quickRow.style.marginBottom = 10;

            _partyHeaderLabel = new Label("PARTY ATIVA: 5 / 5 MEMBROS");
            _partyHeaderLabel.AddToClassList("pd-status-pill");
            _partyHeaderLabel.style.marginRight = 12;
            quickRow.Add(_partyHeaderLabel);

            for (int n = 1; n <= PartyGroupState.MaxPartySize; n++)
            {
                int targetN = n;
                var qBtn = new Button(() =>
                {
                    _partyGroup.SetPartySizeQuick(targetN);
                    RefreshTrustList();
                    _onPartyChanged?.Invoke();
                }) { text = $"{targetN} Membro{(targetN > 1 ? "s" : "")}" };
                qBtn.AddToClassList("pd-btn-secondary");
                qBtn.style.height = 28;
                qBtn.style.marginRight = 6;
                quickRow.Add(qBtn);
            }
            body.Add(quickRow);

            var activeTitle = new Label("MEMBROS NA PARTY ATUAL (MÁX. 5)");
            activeTitle.AddToClassList("pd-gold-accent");
            activeTitle.style.marginBottom = 4;
            body.Add(activeTitle);

            _trustListContainer = new VisualElement();
            body.Add(_trustListContainer);

            var recruitTitle = new Label("BANCO DE RECRUTÁVEIS — ADICIONAR AO GRUPO");
            recruitTitle.AddToClassList("pd-subtitle");
            recruitTitle.style.marginTop = 10;
            recruitTitle.style.marginBottom = 4;
            body.Add(recruitTitle);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            _recruitListContainer = new VisualElement();
            _recruitListContainer.style.flexDirection = FlexDirection.Row;
            _recruitListContainer.style.flexWrap = Wrap.Wrap;
            scroll.Add(_recruitListContainer);
            body.Add(scroll);

            RefreshTrustList();

            _ui.RegisterPanel(ExclusivePanelId.PartyAndTrusts, overlay);
        }

        private void RefreshTrustList()
        {
            if (_trustListContainer == null || _partyGroup == null) return;
            _trustListContainer.Clear();
            if (_partyHeaderLabel != null)
                _partyHeaderLabel.text = $"PARTY ATIVA: {_partyGroup.Count} / {PartyGroupState.MaxPartySize} MEMBROS";

            for (int i = 0; i < _partyGroup.Members.Count; i++)
            {
                var m = _partyGroup.Members[i];
                string memberId = m.MemberId;
                var card = new VisualElement();
                card.AddToClassList("pd-card");
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.justifyContent = Justify.SpaceBetween;
                card.style.marginBottom = 4;
                _ui.ApplyArtIfPresent(card, "frame_card_slot");

                string badge = m.IsLeader ? "★ LÍDER" : $"SLOT {i + 1}";
                var leftRow = new VisualElement();
                leftRow.style.flexDirection = FlexDirection.Row;
                leftRow.style.alignItems = Align.Center;

                var avatar = new VisualElement();
                avatar.style.width = 40;
                avatar.style.height = 40;
                avatar.style.marginRight = 10;
                avatar.style.borderTopLeftRadius = 20;
                avatar.style.borderTopRightRadius = 20;
                avatar.style.borderBottomLeftRadius = 20;
                avatar.style.borderBottomRightRadius = 20;
                string portraitKey = m.IsLeader
                    ? "hero_male"
                    : (!string.IsNullOrEmpty(m.ArcanaClassId) ? m.ArcanaClassId : "hero_male");
                _ui.ApplyArtIfPresent(avatar, portraitKey);
                leftRow.Add(avatar);

                var left = new Label($"[{badge}] {m.DisplayName}  ·  Papel: [{m.Role}]  ·  Salto: {m.JumpHeight:0.1}m");
                left.style.fontSize = 13;
                left.style.unityFontStyleAndWeight = FontStyle.Bold;
                leftRow.Add(left);
                card.Add(leftRow);

                var btns = new VisualElement();
                btns.style.flexDirection = FlexDirection.Row;
                if (!m.IsLeader)
                {
                    var cycleBtn = new Button(() =>
                    {
                        _partyGroup.TryCycleAllyRole(memberId, out _);
                        RefreshTrustList();
                        _onPartyChanged?.Invoke();
                    }) { text = "TROCAR PAPEL" };
                    cycleBtn.AddToClassList("pd-btn-secondary");
                    cycleBtn.style.height = 26;
                    cycleBtn.style.marginRight = 6;
                    btns.Add(cycleBtn);

                    var remBtn = new Button(() =>
                    {
                        _partyGroup.TryRemoveMember(memberId, out _);
                        RefreshTrustList();
                        _onPartyChanged?.Invoke();
                    }) { text = "REMOVER" };
                    remBtn.AddToClassList("pd-btn-secondary");
                    remBtn.style.height = 26;
                    btns.Add(remBtn);
                }
                card.Add(btns);
                _trustListContainer.Add(card);
            }

            if (_recruitListContainer == null) return;
            _recruitListContainer.Clear();
            foreach (var cand in PartyRosterCatalog.All)
            {
                if (cand.IsLeader || _partyGroup.Contains(cand.MemberId)) continue;
                string cid = cand.MemberId;
                var btn = new Button(() =>
                {
                    if (_partyGroup.TryAddMember(cid, out string msg))
                    {
                        RefreshTrustList();
                        _onPartyChanged?.Invoke();
                        _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast);
                    }
                    else
                    {
                        _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage);
                    }
                }) { text = $"+ {cand.DisplayName}" };
                btn.AddToClassList(_partyGroup.IsFull ? "pd-btn-secondary" : "pd-btn-primary");
                btn.style.width = 240;
                btn.style.height = 28;
                btn.style.fontSize = 11;
                btn.style.marginRight = 6;
                btn.style.marginBottom = 6;
                _recruitListContainer.Add(btn);
            }
        }

        private void BuildClassesAndDeitiesPanel()
        {
            var overlay = CreateModalShell("CLASSES (1–100), SUBJOB & 22 SUPREMAS DIVINDADES", "bg_classes_sanctuary", 1180, 720, out var body);

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.marginBottom = 12;

            _classSummaryLabel = new Label();
            _classSummaryLabel.AddToClassList("pd-status-pill");
            topRow.Add(_classSummaryLabel);

            var deityCard = new VisualElement();
            deityCard.AddToClassList("pd-panel");
            deityCard.style.paddingTop = 10;
            deityCard.style.paddingBottom = 10;
            deityCard.style.flexDirection = FlexDirection.Row;
            deityCard.style.alignItems = Align.Center;
            _ui.ApplyArtIfPresent(deityCard, "frame_deity_gold");

            _deityStatusLabel = new Label("Suprema Divindade: alcance Lv. 100 nesta Classe Arcana");
            _deityStatusLabel.AddToClassList("pd-gold-accent");
            _deityStatusLabel.style.marginRight = 14;
            deityCard.Add(_deityStatusLabel);

            _activateDeityBtn = new Button(() =>
            {
                _progression.TryActivateSupremeDeity(_progression.MainArcanaClassId);
                RefreshClassSummary();
            }) { text = "ATIVAR SUPREMA DIVINDADE" };
            _activateDeityBtn.AddToClassList("pd-btn-gold");
            deityCard.Add(_activateDeityBtn);

            body.Add(topRow);
            body.Add(deityCard);

            // Grade limpa das 22 Classes Arcanas
            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            scroll.style.marginTop = 12;

            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;

            foreach (var deity in SupremeDeityCatalog.All)
            {
                string cid = deity.ArcanaClassId;
                var slot = new VisualElement();
                slot.AddToClassList("pd-card");
                slot.style.width = 255;
                slot.style.marginRight = 10;

                var portraitRow = new VisualElement();
                portraitRow.style.flexDirection = FlexDirection.Row;
                portraitRow.style.alignItems = Align.Center;
                portraitRow.style.marginBottom = 6;

                var baseIcon = new VisualElement();
                baseIcon.style.width = 48;
                baseIcon.style.height = 48;
                baseIcon.style.marginRight = 8;
                baseIcon.style.borderTopLeftRadius = 8;
                baseIcon.style.borderTopRightRadius = 8;
                baseIcon.style.borderBottomLeftRadius = 8;
                baseIcon.style.borderBottomRightRadius = 8;
                _ui.ApplyArtIfPresent(baseIcon, cid);
                portraitRow.Add(baseIcon);

                var deityIcon = new VisualElement();
                deityIcon.style.width = 48;
                deityIcon.style.height = 48;
                deityIcon.style.borderTopLeftRadius = 8;
                deityIcon.style.borderTopRightRadius = 8;
                deityIcon.style.borderBottomLeftRadius = 8;
                deityIcon.style.borderBottomRightRadius = 8;
                _ui.ApplyArtIfPresent(deityIcon, cid + "_lv100");
                portraitRow.Add(deityIcon);
                slot.Add(portraitRow);

                var title = new Label($"{cid.Replace('_', ' ').ToUpperInvariant()}  (Lv.{_progression.GetClassLevel(cid)}/100)");
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.fontSize = 13;
                var sub = new Label($"Lv.100 → {deity.DeityTitle}");
                sub.AddToClassList("pd-subtitle");
                sub.style.fontSize = 11;

                var rowBtns = new VisualElement();
                rowBtns.style.flexDirection = FlexDirection.Row;
                rowBtns.style.marginTop = 6;

                var btnMain = new Button(() =>
                {
                    _progression.MainArcanaClassId = cid;
                    _progression.SupremeDeityActive = false;
                    _activeWeapon = WeaponTierAndCrystalLootSystem.CreateStarterWeaponForClass(cid);
                    var mp = CharacterActionProfileCatalog.GetProfile(cid);
                    if (_heroStage != null && mp != null)
                        _heroStage.SpawnOrRefreshHeroModelForProfile(mp.ModelResourcePath, cid);
                    RefreshClassSummary();
                    RefreshWeaponPanel();
                }) { text = "MAIN" };
                btnMain.AddToClassList("pd-btn-secondary");
                btnMain.style.marginRight = 6;

                var btnSub = new Button(() =>
                {
                    _progression.SubArcanaClassId = cid;
                    RefreshClassSummary();
                }) { text = "SUB" };
                btnSub.AddToClassList("pd-btn-secondary");

                rowBtns.Add(btnMain);
                rowBtns.Add(btnSub);

                slot.Add(title);
                slot.Add(sub);
                slot.Add(rowBtns);
                grid.Add(slot);
            }

            scroll.Add(grid);
            body.Add(scroll);
            RefreshClassSummary();

            _ui.RegisterPanel(ExclusivePanelId.ClassesAndDeities, overlay);
        }

        private void RefreshClassSummary()
        {
            if (_classSummaryLabel == null) return;
            int lv = _progression.GetClassLevel(_progression.MainArcanaClassId);
            int subLv = _progression.GetEffectiveSubjobLevel();
            int jp = _progression.GetJobPoints(_progression.MainArcanaClassId);
            int ml = _progression.GetMasterLevel(_progression.MainArcanaClassId);
            _classSummaryLabel.text = $"Main: {_progression.MainArcanaClassId} (Lv.{lv}/100)  |  Sub: {_progression.SubArcanaClassId} (Lv.{subLv})  |  iLvl {_progression.EffectiveLevel}/119  |  JP {jp}/2100 · ML {ml}/50";

            var deity = SupremeDeityCatalog.GetByArcanaClass(_progression.MainArcanaClassId);
            bool unlocked = !_progression.IsLegendaryArchetype && _progression.UnlockedSupremeDeities.Contains(_progression.MainArcanaClassId);
            _deityStatusLabel.text = _progression.SupremeDeityActive && deity != null
                ? $"SUPREMA DIVINDADE ATIVA: {deity.DeityTitle}"
                : unlocked && deity != null
                    ? $"DESBLOQUEADA: {deity.DeityTitle} (Pronta para ativar!)"
                    : $"Suprema Divindade ({deity?.DeityTitle ?? "—"}): requer Lv. 100 nesta classe";
            _activateDeityBtn.SetEnabled(unlocked && !_progression.SupremeDeityActive);
        }

        private void BuildEquipmentAndWeaponTierPanel()
        {
            var overlay = CreateModalShell("PERSONAGEM 3D, ARMAS (5 TIERS / PÓ DE CRISTAL) & GEARSWAP", "bg_panel_clean_dark", 1220, 740, out var body);

            var split = new VisualElement();
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;

            // Esquerda: Palco para o Personagem 3D Real em Idle + zonas clicáveis do corpo
            var stageCol = new VisualElement();
            stageCol.AddToClassList("pd-card");
            stageCol.style.width = 420;
            stageCol.style.marginRight = 16;
            stageCol.style.justifyContent = Justify.SpaceBetween;
            _ui.ApplyArtIfPresent(stageCol, "bg_equipment_silhouette");

            var stageTitle = new Label("PERSONAGEM 3D REAL (IDLE)\nClique na parte do corpo ou gire 360°:");
            stageTitle.AddToClassList("pd-subtitle");
            stageCol.Add(stageTitle);

            // RenderTexture ao vivo do Personagem 3D Real em cima do pedestal
            if (_heroStage != null)
            {
                _heroStage.EnsureBuilt();
                var rtView = new VisualElement();
                rtView.style.height = 250;
                rtView.style.backgroundImage = Background.FromRenderTexture(_heroStage.StageTexture);
                stageCol.Add(rtView);

                var rotRow = new VisualElement();
                rotRow.style.flexDirection = FlexDirection.Row;
                rotRow.style.justifyContent = Justify.SpaceBetween;
                var rotL = new Button(() => _heroStage.RotateCharacter(-30f)) { text = "⟲ GIRAR ESQ" };
                rotL.AddToClassList("pd-btn-secondary");
                var rotR = new Button(() => _heroStage.RotateCharacter(30f)) { text = "GIRAR DIR ⟳" };
                rotR.AddToClassList("pd-btn-secondary");
                rotRow.Add(rotL);
                rotRow.Add(rotR);
                stageCol.Add(rotRow);
            }

            string[] bodyParts = { "Cabeça / Acessório", "Arma Única (Evolui 5 Tiers)", "Mão Secundária / Escudo", "Anel / Colar", "Pet Companheiro (1 Ativo)", "Mochila Médica" };
            foreach (var part in bodyParts)
            {
                string captured = part;
                var b = new Button(() =>
                {
                    _feedback?.ShowToast($"Inspecionando: {captured}", CombatFeedbackStyle.NormalDamage, 1.8f);
                    OnBodyPartClicked?.Invoke(captured);
                }) { text = captured };
                b.AddToClassList("pd-btn-secondary");
                stageCol.Add(b);
            }

            // Direita: Evolução da Arma Única com Pó de Cristal + 5 Abas de GearSwap
            var rightCol = new VisualElement();
            rightCol.style.flexGrow = 1;

            // Card de Evolução de Arma (5 Tiers / 100 Níveis)
            var wpnCard = new VisualElement();
            wpnCard.AddToClassList("pd-card");
            _weaponHeaderLabel = new Label();
            _weaponHeaderLabel.style.fontSize = 18;
            _weaponHeaderLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _weaponTierInfoLabel = new Label();
            _weaponTierInfoLabel.AddToClassList("pd-subtitle");

            var dustRow = new VisualElement();
            dustRow.style.flexDirection = FlexDirection.Row;
            dustRow.style.alignItems = Align.Center;
            dustRow.style.marginTop = 6;
            var dustIcon = new VisualElement();
            dustIcon.style.width = 28;
            dustIcon.style.height = 28;
            dustIcon.style.marginRight = 8;
            _ui.ApplyArtIfPresent(dustIcon, "icon_crystal_dust");
            _crystalDustLabel = new Label();
            _crystalDustLabel.AddToClassList("pd-gold-accent");
            dustRow.Add(dustIcon);
            dustRow.Add(_crystalDustLabel);

            var btnUpgrade = new Button(() =>
            {
                int prevTier = _activeWeapon.Tier;
                if (_activeWeapon.TryUpgradeOneLevel(ref _crystalDust, out _))
                {
                    if (_activeWeapon.Tier > prevTier)
                        _feedback?.ShowToast($"ARMA EVOLUIU PARA TIER {_activeWeapon.Tier}!", CombatFeedbackStyle.AchievementToast);
                }
                RefreshWeaponPanel();
            }) { text = "UPAR NÍVEL DA ARMA (GASTAR PÓ DE CRISTAL)" };
            btnUpgrade.AddToClassList("pd-btn-primary");
            _ui.ApplyArtIfPresent(btnUpgrade, "btn_primary_9slice");

            wpnCard.Add(_weaponHeaderLabel);
            wpnCard.Add(_weaponTierInfoLabel);
            wpnCard.Add(dustRow);
            wpnCard.Add(btnUpgrade);
            rightCol.Add(wpnCard);

            // Card das 5 Abas de GearSwap FFXI
            var gsCard = new VisualElement();
            gsCard.AddToClassList("pd-card");
            var gsTitle = new Label("EQUIPSETS AUTOMÁTICOS (GEARSWAP FFXI)");
            gsTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _gearSwapActiveLabel = new Label("Set Ativo: Idle (-DT% / Refresh MP)");
            _gearSwapActiveLabel.AddToClassList("pd-cyan-accent");

            var gsRow = new VisualElement();
            gsRow.style.flexDirection = FlexDirection.Row;
            gsRow.style.flexWrap = Wrap.Wrap;
            gsRow.style.marginTop = 8;

            foreach (EquipsetContext ctx in Enum.GetValues(typeof(EquipsetContext)))
            {
                EquipsetContext captured = ctx;
                var tabBtn = new Button(() =>
                {
                    _gearSwapActiveLabel.text = $"Set Ativo: {captured}";
                    OnGearSwapContextSelected?.Invoke(captured);
                }) { text = captured.ToString().ToUpperInvariant() };
                tabBtn.AddToClassList("pd-btn-secondary");
                tabBtn.style.marginRight = 6;
                gsRow.Add(tabBtn);
            }

            gsCard.Add(gsTitle);
            gsCard.Add(_gearSwapActiveLabel);
            gsCard.Add(gsRow);
            rightCol.Add(gsCard);

            split.Add(stageCol);
            split.Add(rightCol);
            body.Add(split);
            RefreshWeaponPanel();

            _ui.RegisterPanel(ExclusivePanelId.EquipmentAndGearSwap, overlay);
        }

        private void RefreshWeaponPanel()
        {
            if (_weaponHeaderLabel == null || _activeWeapon == null) return;
            var def = WeaponTierAndCrystalLootSystem.GetWeaponForOwner(_activeWeapon.OwnerClassOrHeroId);
            string tierText = _activeWeapon.IsLegendaryUniqueTier ? "TIER ÚNICO LENDÁRIO" : $"TIER {_activeWeapon.Tier}/5 · NÍVEL {_activeWeapon.Level}/100";
            _weaponHeaderLabel.text = $"{def?.Name ?? _activeWeapon.WeaponId}  [{tierText}]";
            int cost = _activeWeapon.GetCrystalDustCostForNextLevel();
            int dmg = _activeWeapon.ComputeEffectiveWeaponDamage(def != null ? def.BaseDamage : 42);
            _weaponTierInfoLabel.text = _activeWeapon.IsLegendaryUniqueTier
                ? $"Dano Base Efetivo: {dmg} · Arma Lendária de Tier Único (roupa fixa; evolução visual exclusiva de armas)"
                : $"Dano Base Efetivo: {dmg} · Próximo nível custa {cost} Pó de Cristal (T3 +150%, T4 +250%, T5 +500%)";
            _crystalDustLabel.text = $"Seu Pó de Cristal disponível: {_crystalDust}";
        }

        private VisualElement CreateModalShell(string titleText, string bgAsset, float width, float height, out VisualElement body)
        {
            var overlay = new VisualElement();
            overlay.AddToClassList("pd-overlay");

            var panel = new VisualElement();
            panel.AddToClassList("pd-panel");
            panel.style.width = width;
            panel.style.height = height;
            _ui.ApplyArtIfPresent(panel, bgAsset);

            var header = new VisualElement();
            header.AddToClassList("pd-panel-header");

            var title = new Label(titleText);
            title.AddToClassList("pd-title");
            title.style.fontSize = 20;

            var closeBtn = new Button(() => _ui.CloseAll()) { text = "FECHAR (ESC)" };
            closeBtn.AddToClassList("pd-btn-secondary");

            header.Add(title);
            header.Add(closeBtn);
            panel.Add(header);

            body = new VisualElement();
            body.style.flexGrow = 1;
            panel.Add(body);

            overlay.Add(panel);
            return overlay;
        }
    }
}
