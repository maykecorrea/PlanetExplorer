using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat.FFXI;
using UnityEngine;
using UnityEngine.UIElements;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painéis exclusivos do Menu RPG Pré-Luta (UI Toolkit USS/CSS):
    /// - Painel 3: Grupo &amp; Trusts IA (Herói + até 5 Trusts com papel Tank/Healer/Support/DD/MagicBurster)
    /// - Painel 4: Classes (1-100), Subjob (até 59 via Master Levels) &amp; 22 Supremas Divindades (Lv. 100)
    /// - Painel 5: Personagem 3D Real em Idle + Armas Únicas (5 Tiers / 100 Níveis com Pó de Estrela) &amp; GearSwap
    /// </summary>
    public sealed class RpgPreBattlePanels : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private Hero3DInspectionStage _heroStage;
        private CombatFloatingFeedbackController _feedback;
        private GameSession _session;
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
        private VisualElement _weaponUpgradeFxOverlay;
        private VisualElement _weaponUpgradeCard;
        private float _weaponUpgradeFxElapsed;
        private float _weaponUpgradeFxDuration = 1.25f;
        private bool _weaponUpgradeFxActive;
        private bool _weaponUpgradeFxSuccess;
        private NextGenUpgradeCssVfx.UpgradePalette _weaponUpgradeFxPalette;

        public event Action<string> OnBodyPartClicked;
        public event Action<EquipsetContext> OnGearSwapContextSelected;

        private void Update()
        {
            if (!_weaponUpgradeFxActive) return;
            _weaponUpgradeFxElapsed += Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.05f);
            float t = Mathf.Clamp01(_weaponUpgradeFxElapsed / Mathf.Max(0.01f, _weaponUpgradeFxDuration));
            if (_weaponUpgradeCard != null)
            {
                float s = NextGenUpgradeCssVfx.EvaluateElasticPopScale(t, _weaponUpgradeFxSuccess);
                float sx = _weaponUpgradeFxSuccess ? 0f : NextGenUpgradeCssVfx.EvaluateErrorShakeX(t);
                _weaponUpgradeCard.style.scale = new Scale(new Vector3(Mathf.Lerp(1f, s, 0.35f), Mathf.Lerp(1f, s, 0.35f), 1f));
                _weaponUpgradeCard.style.translate = new Translate(sx, 0f, 0f);
            }
            if (_weaponUpgradeFxOverlay != null)
            {
                _weaponUpgradeFxOverlay.style.display = DisplayStyle.Flex;
                _weaponUpgradeFxOverlay.MarkDirtyRepaint();
            }
            if (_weaponUpgradeFxElapsed >= _weaponUpgradeFxDuration)
            {
                _weaponUpgradeFxActive = false;
                if (_weaponUpgradeCard != null)
                {
                    _weaponUpgradeCard.style.scale = new Scale(Vector3.one);
                    _weaponUpgradeCard.style.translate = new Translate(0f, 0f, 0f);
                }
                if (_weaponUpgradeFxOverlay != null)
                    _weaponUpgradeFxOverlay.style.display = DisplayStyle.None;
            }
        }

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

        public const float PartyRowPortraitSize = 40f;

        /// <summary>Cor neon do papel (borda da linha e selo do papel).</summary>
        public static Color RoleAccent(TrustAiRole role)
        {
            switch (role)
            {
                case TrustAiRole.Tank: return CosmicTheme.Hex(0x4F9BFF);
                case TrustAiRole.DamageDealer: return CosmicTheme.Hex(0xFF6A3D);
                case TrustAiRole.Healer: return CosmicTheme.Hex(0x3DFFA8);
                case TrustAiRole.MagicBurster: return CosmicTheme.Hex(0xC27BFF);
                case TrustAiRole.Support: return CosmicTheme.Cyan;
                default: return CosmicTheme.Gold; // líder / controlado pelo jogador
            }
        }

        public static string RoleDisplayName(TrustAiRole role)
        {
            switch (role)
            {
                case TrustAiRole.Tank: return "TANK";
                case TrustAiRole.DamageDealer: return "DPS";
                case TrustAiRole.Healer: return "HEALER";
                case TrustAiRole.MagicBurster: return "MAGIC BURST";
                case TrustAiRole.Support: return "SUPORTE";
                case TrustAiRole.PlayerControlled: return "VOCÊ";
                default: return role.ToString().ToUpperInvariant();
            }
        }

        /// <summary>
        /// Linha de membro da Party no tema neon: vidro chanfrado com borda fina na cor do papel, retrato SEM moldura,
        /// nome + selos (slot/papel) e botões de vidro neon. Sem arte de fundo (a faixa antiga tinha blocos brancos).
        /// </summary>
        public static VisualElement BuildPartyMemberRow(string slotText, string displayName, TrustAiRole role, float jumpHeight,
            Texture2D portrait, Action onCycleRole, Action onRemove)
        {
            Color accent = RoleAccent(role);
            var card = new VisualElement { name = "PartyMemberRow" };
            card.AddToClassList("pd-party-row");
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.SpaceBetween;
            card.style.marginBottom = CosmicTheme.Space8;
            CosmicUi.SetPadding(card, CosmicTheme.Space8, CosmicTheme.Space12);
            var skin = CosmicSkin.Attach(card, CosmicSurface.Badge, accent);
            skin.Chamfer = 10f;
            skin.GlowPad = 8f;

            var leftRow = new VisualElement { name = "PartyMemberInfo" };
            leftRow.style.flexDirection = FlexDirection.Row;
            leftRow.style.alignItems = Align.Center;
            leftRow.style.flexShrink = 1;

            var avatar = CharacterPortraitView.CreateFramedUitk(PartyRowPortraitSize, portrait);
            avatar.style.marginRight = CosmicTheme.Space12;
            leftRow.Add(avatar);

            var textCol = new VisualElement();
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.justifyContent = Justify.Center;

            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            var name = new Label(displayName) { name = "PartyMemberName" };
            name.style.fontSize = 15;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.color = CosmicTheme.TextTitle;
            name.style.textShadow = CosmicUi.Glow(accent, 6f, 0.55f);
            name.style.marginRight = CosmicTheme.Space8;
            name.style.marginLeft = 0; name.style.paddingLeft = 0;
            top.Add(name);
            var slot = CosmicUi.Badge(slotText, slotText.StartsWith("★") ? CosmicTheme.Gold : CosmicTheme.TextMuted, out _, 10);
            slot.name = "PartyMemberSlot";
            slot.style.marginRight = CosmicTheme.Space8;
            top.Add(slot);
            // Uma linha só (compacta): nome · slot · papel · salto — sobra espaço para o banco de recrutáveis.
            var roleBadge = CosmicUi.Badge(RoleDisplayName(role), accent, out _, 10);
            roleBadge.name = "PartyMemberRole";
            roleBadge.style.marginRight = CosmicTheme.Space8;
            top.Add(roleBadge);
            var jump = new Label($"Salto {jumpHeight:0.#} m") { name = "PartyMemberJump" };
            jump.style.fontSize = 12;
            jump.style.color = CosmicTheme.TextMuted;
            jump.style.marginLeft = 0; jump.style.paddingLeft = 0;
            top.Add(jump);
            textCol.Add(top);
            leftRow.Add(textCol);
            card.Add(leftRow);

            var btns = new VisualElement { name = "PartyMemberActions" };
            btns.style.flexDirection = FlexDirection.Row;
            btns.style.alignItems = Align.Center;
            btns.style.flexShrink = 0;
            if (onCycleRole != null)
            {
                var cycle = PartyRowButton("TROCAR PAPEL", CosmicTheme.Cyan, onCycleRole);
                cycle.name = "PartyCycleRole";
                cycle.style.marginRight = CosmicTheme.Space8;
                btns.Add(cycle);
            }
            if (onRemove != null)
            {
                var rem = PartyRowButton("REMOVER", CosmicTheme.Life, onRemove);
                rem.name = "PartyRemove";
                btns.Add(rem);
            }
            card.Add(btns);
            return card;
        }

        private static Button PartyRowButton(string text, Color accent, Action onClick)
        {
            var b = new Button(() => onClick?.Invoke()) { text = text };
            b.style.height = 30;
            CosmicUi.SetPadding(b, 0f, CosmicTheme.Space12);
            b.style.marginLeft = 0; b.style.marginTop = 0; b.style.marginBottom = 0;
            b.style.fontSize = 12;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.letterSpacing = 1f;
            b.style.color = CosmicTheme.TextTitle;
            b.style.textShadow = CosmicUi.Glow(accent, 6f, 0.7f);
            b.style.backgroundImage = StyleKeyword.None;
            CosmicUi.ClearBorderWidth(b);
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 0;
            var skin = CosmicSkin.Attach(b, CosmicSurface.Badge, accent);
            skin.Chamfer = 7f;
            skin.GlowPad = 7f;
            CosmicUi.AddHoverAura(b, pressScale: true);
            return b;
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
                string portraitKey = CharacterPortraitCatalog.ResolveForPartyMember(
                    m.IsLeader, m.MemberId, null, m.DisplayName, m.ArcanaClassId);
                Action onCycle = m.IsLeader ? (Action)null : () =>
                {
                    _partyGroup.TryCycleAllyRole(memberId, out _);
                    RefreshTrustList();
                    _onPartyChanged?.Invoke();
                };
                Action onRemove = m.IsLeader ? (Action)null : () =>
                {
                    _partyGroup.TryRemoveMember(memberId, out _);
                    RefreshTrustList();
                    _onPartyChanged?.Invoke();
                };
                var card = BuildPartyMemberRow(m.IsLeader ? "★ LÍDER" : $"SLOT {i + 1}", m.DisplayName, m.Role, m.JumpHeight,
                    CharacterPortraitView.LoadTexture(portraitKey), onCycle, onRemove);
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
            var overlay = CreateModalShell("PERSONAGEM 3D, ARMAS (5 TIERS / PÓ DE ESTRELA) & GEARSWAP", "bg_panel_clean_dark", 1220, 740, out var body);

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
                rtView.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                rtView.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                rtView.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
                rtView.RegisterCallback<WheelEvent>(evt =>
                {
                    if (_heroStage == null || Mathf.Approximately(evt.delta.y, 0f)) return;
                    _heroStage.ZoomCamera(evt.delta.y);
                    evt.StopPropagation();
                }, TrickleDown.TrickleDown);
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

            // Direita: Evolução da Arma Única com Pó de Estrela + 5 Abas de GearSwap
            var rightCol = new VisualElement();
            rightCol.style.flexGrow = 1;

            // Card de Evolução de Arma (5 Tiers / 100 Níveis)
            var wpnCard = new VisualElement();
            wpnCard.AddToClassList("pd-card");
            wpnCard.style.position = Position.Relative;
            wpnCard.style.overflow = Overflow.Hidden;
            _weaponUpgradeCard = wpnCard;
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
                int availableDust = _session != null ? _session.CrystalDust : _crystalDust;
                bool ok = _activeWeapon.TryUpgradeOneLevel(ref availableDust, out _);
                if (_session != null) _session.CrystalDust = availableDust;
                _crystalDust = availableDust;
                _weaponUpgradeFxActive = true;
                _weaponUpgradeFxElapsed = 0f;
                _weaponUpgradeFxSuccess = ok;
                _weaponUpgradeFxDuration = ok ? (_activeWeapon.Tier > prevTier ? 1.65f : 1.15f) : 0.60f;
                _weaponUpgradeFxPalette = NextGenUpgradeCssVfx.GetWeaponEnhancePalette(Mathf.Min(11, _activeWeapon.Tier * 2));
                if (ok && _activeWeapon.Tier > prevTier)
                    _feedback?.ShowToast($"ARMA EVOLUIU PARA TIER {_activeWeapon.Tier}!", CombatFeedbackStyle.AchievementToast);
                RefreshWeaponPanel();
            }) { text = "UPAR NÍVEL DA ARMA (GASTAR PÓ DE ESTRELA)" };
            btnUpgrade.AddToClassList("pd-tw-btn");
            btnUpgrade.AddToClassList("pd-tw-btn-forge");

            var wpnFxOverlay = new VisualElement { name = "prebattle_weapon_upgrade_fx", pickingMode = PickingMode.Ignore };
            wpnFxOverlay.style.position = Position.Absolute;
            wpnFxOverlay.style.left = 0; wpnFxOverlay.style.right = 0;
            wpnFxOverlay.style.top = 0; wpnFxOverlay.style.bottom = 0;
            wpnFxOverlay.style.display = DisplayStyle.None;
            wpnFxOverlay.generateVisualContent += ctx =>
            {
                if (!_weaponUpgradeFxActive) return;
                Rect r = wpnFxOverlay.contentRect;
                if (r.width < 16f || r.height < 16f) return;
                float t = Mathf.Clamp01(_weaponUpgradeFxElapsed / Mathf.Max(0.01f, _weaponUpgradeFxDuration));
                NextGenUpgradeCssVfx.PaintUpgradeBurst(
                    ctx.painter2D,
                    r,
                    new Vector2(r.width * 0.5f, r.height * 0.45f),
                    Mathf.Min(r.width, r.height) * 0.36f,
                    t,
                    _weaponUpgradeFxPalette,
                    _weaponUpgradeFxSuccess,
                    1.0f);
            };
            _weaponUpgradeFxOverlay = wpnFxOverlay;

            wpnCard.Add(_weaponHeaderLabel);
            wpnCard.Add(_weaponTierInfoLabel);
            wpnCard.Add(dustRow);
            wpnCard.Add(btnUpgrade);
            wpnCard.Add(wpnFxOverlay);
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

        public void BindSession(GameSession session)
        {
            _session = session;
            if (_session != null) _crystalDust = _session.CrystalDust;
            RefreshWeaponPanel();
        }

        private void RefreshWeaponPanel()
        {
            if (_weaponHeaderLabel == null || _activeWeapon == null) return;
            int dust = _session != null ? _session.CrystalDust : _crystalDust;
            var def = WeaponTierAndCrystalLootSystem.GetWeaponForOwner(_activeWeapon.OwnerClassOrHeroId);
            string tierText = _activeWeapon.IsLegendaryUniqueTier ? "TIER ÚNICO LENDÁRIO" : $"TIER {_activeWeapon.Tier}/5 · NÍVEL {_activeWeapon.Level}/100";
            _weaponHeaderLabel.text = $"{def?.Name ?? _activeWeapon.WeaponId}  [{tierText}]";
            int cost = _activeWeapon.GetCrystalDustCostForNextLevel();
            int dmg = _activeWeapon.ComputeEffectiveWeaponDamage(def != null ? def.BaseDamage : 42);
            _weaponTierInfoLabel.text = _activeWeapon.IsLegendaryUniqueTier
                ? $"Dano Base Efetivo: {dmg} · Arma Lendária de Tier Único (roupa fixa; evolução visual exclusiva de armas)"
                : $"Dano Base Efetivo: {dmg} · Próximo nível custa {cost} Pó de Estrela (T3 +150%, T4 +250%, T5 +500%)";
            _crystalDustLabel.text = $"Seu Pó de Estrela disponível: {dust:N0}";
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
