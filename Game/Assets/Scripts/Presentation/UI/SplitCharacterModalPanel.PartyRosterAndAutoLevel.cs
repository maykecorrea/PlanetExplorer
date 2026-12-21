using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class SplitCharacterModalPanel
    {
        private VisualElement _partyRosterBar;
        private VisualElement _partyRosterChipsHost;
        private Label _partyRosterSummaryLabel;
        private Button _partyActiveToggleBtn;
        private Button _autoLevelUpOpenBtn;
        private VisualElement _autoLevelUpModalBackdrop;

        public bool IsAutoLevelUpModalOpen =>
            _autoLevelUpModalBackdrop != null && _autoLevelUpModalBackdrop.style.display == DisplayStyle.Flex;

        // =========================================================================
        // 1. FAIXA DE SELEÇÃO DO GRUPO (ATÉ 5 ATIVOS + VÁRIOS EM RESERVA) + AUTO EVOLUÇÃO
        // =========================================================================
        private VisualElement BuildPartyRosterSwitcherBar()
        {
            _partyRosterBar = new VisualElement { name = "party_roster_switcher_bar" };
            _partyRosterBar.style.flexDirection = FlexDirection.Row;
            _partyRosterBar.style.alignItems = Align.Center;
            _partyRosterBar.style.justifyContent = Justify.SpaceBetween;
            _partyRosterBar.style.flexShrink = 0;
            _partyRosterBar.style.minHeight = 36;
            _partyRosterBar.style.marginBottom = 8;
            _partyRosterBar.style.paddingLeft = 10;
            _partyRosterBar.style.paddingRight = 10;
            _partyRosterBar.style.paddingTop = 4;
            _partyRosterBar.style.paddingBottom = 4;
            _partyRosterBar.style.backgroundColor = new Color(0.030f, 0.048f, 0.098f, 0.88f);
            SetBorderWidth(_partyRosterBar.style, 1f);
            SetBorderColor(_partyRosterBar.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.34f));
            SetBorderRadius(_partyRosterBar.style, 8f);

            var leftGroup = new VisualElement();
            leftGroup.style.flexDirection = FlexDirection.Row;
            leftGroup.style.alignItems = Align.Center;
            leftGroup.style.flexGrow = 1;
            leftGroup.style.flexShrink = 1;
            leftGroup.style.minWidth = 0;

            _partyRosterSummaryLabel = new Label("GRUPO (1/5 ATIVOS)") { name = "party_roster_summary_label" };
            _partyRosterSummaryLabel.style.fontSize = 11f;
            _partyRosterSummaryLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _partyRosterSummaryLabel.style.color = CosmicTheme.Cyan;
            _partyRosterSummaryLabel.style.marginRight = 8;
            _partyRosterSummaryLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _partyRosterSummaryLabel.style.flexShrink = 0;
            leftGroup.Add(_partyRosterSummaryLabel);

            var chipsScroll = new ScrollView(ScrollViewMode.Horizontal) { name = "party_roster_chips_scroll" };
            chipsScroll.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            chipsScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            chipsScroll.style.flexGrow = 1;
            chipsScroll.style.flexShrink = 1;
            chipsScroll.style.minWidth = 0;

            _partyRosterChipsHost = new VisualElement { name = "party_roster_chips_host" };
            _partyRosterChipsHost.style.flexDirection = FlexDirection.Row;
            _partyRosterChipsHost.style.alignItems = Align.Center;
            chipsScroll.Add(_partyRosterChipsHost);
            leftGroup.Add(chipsScroll);

            var rightGroup = new VisualElement();
            rightGroup.style.flexDirection = FlexDirection.Row;
            rightGroup.style.alignItems = Align.Center;
            rightGroup.style.flexShrink = 0;
            rightGroup.style.marginLeft = 8;

            _partyActiveToggleBtn = new Button(() => ToggleSelectedUnitActiveInParty())
            {
                name = "btn_party_toggle_active",
                text = "COLOCAR EM RESERVA"
            };
            PDDesignSystem.ApplyButtonStyle(_partyActiveToggleBtn, PDButtonStyle.Neutral, height: 28f);
            _partyActiveToggleBtn.style.fontSize = 10.5f;
            _partyActiveToggleBtn.style.paddingLeft = 10;
            _partyActiveToggleBtn.style.paddingRight = 10;
            _partyActiveToggleBtn.style.marginRight = 8;
            _partyActiveToggleBtn.style.display = DisplayStyle.None;
            rightGroup.Add(_partyActiveToggleBtn);

            // Ordenar o inventário por tier/raridade (só visível na aba Inventário)
            _inventorySortBtn = new Button(CycleInventorySortMode) { name = "btn_inventory_sort_tier" };
            PDDesignSystem.ApplyButtonStyle(_inventorySortBtn, PDButtonStyle.Sapphire, height: 28f);
            _inventorySortBtn.style.fontSize = 11f;
            _inventorySortBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _inventorySortBtn.style.paddingLeft = 12;
            _inventorySortBtn.style.paddingRight = 12;
            _inventorySortBtn.style.marginRight = 8;
            _inventorySortBtn.style.display = DisplayStyle.None;
            UpdateInventorySortButtonLabel();
            rightGroup.Add(_inventorySortBtn);

            _autoLevelUpOpenBtn = new Button(() => OpenAutoLevelUpDestinyModal())
            {
                name = "btn_open_auto_levelup_modal",
                text = "AUTO EVOLUÇÃO: MANUAL"
            };
            PDDesignSystem.ApplyButtonStyle(_autoLevelUpOpenBtn, PDButtonStyle.Gold, height: 28f);
            _autoLevelUpOpenBtn.style.fontSize = 10.5f;
            _autoLevelUpOpenBtn.style.paddingLeft = 10;
            _autoLevelUpOpenBtn.style.paddingRight = 10;
            _autoLevelUpOpenBtn.tooltip = "Configurar evolução automática deste personagem (1º Agressivo, 2º Equilibrado ou 3º Defensivo).";
            rightGroup.Add(_autoLevelUpOpenBtn);

            _partyRosterBar.Add(leftGroup);
            _partyRosterBar.Add(rightGroup);
            return _partyRosterBar;
        }

        private Button _inventorySortBtn;
        private bool _inventorySortAppliedThisOpen;

        public Button InventorySortButton => _inventorySortBtn;

        public static string InventorySortLabel(InventorySortMode mode)
        {
            switch (mode)
            {
                case InventorySortMode.TierDescending: return "▼ TIER: MAIOR → MENOR";
                case InventorySortMode.TierAscending: return "▲ TIER: MENOR → MAIOR";
                default: return "ORDEM: MANUAL";
            }
        }

        private void UpdateInventorySortButtonLabel()
        {
            if (_inventorySortBtn == null) return;
            var mode = GameSettingsManager.InventorySort;
            _inventorySortBtn.text = InventorySortLabel(mode);
            _inventorySortBtn.tooltip = "Ordenar a mochila por tier/raridade (estável dentro do mesmo tier). Clique para alternar: manual → maior→menor → menor→maior.";
        }

        /// <summary>Alterna Manual → Maior→Menor → Menor→Maior → Manual, aplica e persiste a escolha.</summary>
        public void CycleInventorySortMode()
        {
            var cur = GameSettingsManager.InventorySort;
            var next = cur == InventorySortMode.Manual ? InventorySortMode.TierDescending
                : cur == InventorySortMode.TierDescending ? InventorySortMode.TierAscending
                : InventorySortMode.Manual;
            GameSettingsManager.SetInventorySortMode(next);
            UpdateInventorySortButtonLabel();
            if (next != InventorySortMode.Manual && _inventory != null)
                ApplyInventorySort(next);
            _inventorySortAppliedThisOpen = true;
            if (IsOpen && _activeTab == CharacterModalTab.Inventory) RefreshActiveTabContent();
        }

        private void ApplyInventorySort(InventorySortMode mode)
        {
            if (_inventory == null || mode == InventorySortMode.Manual) return;
            _inventory.SortByRarityTier(mode == InventorySortMode.TierDescending);
        }

        /// <summary>Mostra o botão só na aba Inventário e reaplica a ordenação salva uma vez a cada abertura.</summary>
        private void SyncInventorySortForActiveTab()
        {
            if (_inventorySortBtn != null)
                _inventorySortBtn.style.display = _activeTab == CharacterModalTab.Inventory ? DisplayStyle.Flex : DisplayStyle.None;
            if (_activeTab != CharacterModalTab.Inventory) return;
            UpdateInventorySortButtonLabel();
            if (!_inventorySortAppliedThisOpen)
            {
                _inventorySortAppliedThisOpen = true;
                ApplyInventorySort(GameSettingsManager.InventorySort);
            }
        }

        private void RefreshPartyRosterSwitcherBar()
        {
            if (_partyRosterChipsHost == null) return;

            var session = ResolveSession();
            session?.SyncStoryPartySquadForChapter01();
            var roster = session != null ? session.GetAllRosterUnits() : null;
            if (roster == null || roster.Count == 0)
            {
                roster = new List<CombatUnitState>();
                if (_unit != null) roster.Add(_unit);
            }

            if (_unit != null && !roster.Contains(_unit))
            {
                if (string.Equals(_unit.UnitId, "hero_aria", StringComparison.OrdinalIgnoreCase) && roster.Count > 0)
                {
                    _unit = roster.Find(u => u != null && string.Equals(u.UnitId, "party_valerius", StringComparison.OrdinalIgnoreCase)) ?? roster[0];
                    SyncHeroStageToCurrentUnit();
                }
                else
                {
                    roster.Insert(0, _unit);
                }
            }

            int activeCount = session != null ? session.PlayerSquad.Count : (roster.Count > 0 ? 1 : 0);
            int reserveCount = session != null ? session.ReserveSquad.Count : 0;

            if (_partyRosterSummaryLabel != null)
            {
                _partyRosterSummaryLabel.text = reserveCount > 0
                    ? $"GRUPO ({activeCount}/{GameSession.MaxActivePartySize} ATIVOS · {reserveCount} RESERVA)"
                    : $"GRUPO ({activeCount}/{GameSession.MaxActivePartySize} ATIVOS)";
            }

            _partyRosterChipsHost.Clear();
            CombatUnitState leader = session != null && session.PlayerSquad.Count > 0
                ? session.PlayerSquad[0]
                : (roster.Count > 0 ? roster[0] : null);

            for (int i = 0; i < roster.Count; i++)
            {
                var u = roster[i];
                if (u == null) continue;
                bool isSelected = ReferenceEquals(u, _unit) || (!string.IsNullOrEmpty(u.UnitId) && _unit != null && u.UnitId == _unit.UnitId);
                bool isActive = session == null || session.IsUnitActiveInParty(u.UnitId);
                bool isLeader = ReferenceEquals(u, leader);

                string prefix = isLeader ? "★ " : (isActive ? "● " : "○ ");
                string statusTag = isActive ? "" : " [RESERVA]";
                string seasonalTag = u.IsSeasonalEventMember ? " [EVENTO]" : "";
                string pendingBadge = u.UnspentAttributePoints > 0 ? $" (+{u.UnspentAttributePoints})" : "";
                string autoIcon = u.AutoLevelUpEnabled ? " [AUTO]" : "";

                var capturedUnit = u;
                // Corrige eventual typo legado "Koor" -> "Korr" (Valerius Korr) nas abas de heróis
                string displayName = string.Equals(u.Name, "Koor", StringComparison.OrdinalIgnoreCase)
                    ? "Korr"
                    : (u.Name != null && u.Name.Contains("Valerius Koor") ? u.Name.Replace("Valerius Koor", "Valerius Korr") : u.Name);
                var chipBtn = new Button(() => SelectRosterUnit(capturedUnit))
                {
                    name = $"party_roster_chip_{u.UnitId}",
                    text = $"{prefix}{displayName} · Nv.{u.Level}{seasonalTag}{statusTag}{pendingBadge}{autoIcon}"
                };
                chipBtn.style.height = 28;
                chipBtn.style.paddingTop = 0;
                chipBtn.style.paddingBottom = 0;
                chipBtn.style.paddingLeft = 10;
                chipBtn.style.paddingRight = 10;
                chipBtn.style.marginRight = 6;
                chipBtn.style.fontSize = 11f;
                chipBtn.style.unityFontStyleAndWeight = isSelected ? FontStyle.Bold : FontStyle.Normal;
                chipBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
                chipBtn.style.alignItems = Align.Center;
                chipBtn.style.justifyContent = Justify.Center;
                chipBtn.style.whiteSpace = WhiteSpace.NoWrap;
                chipBtn.style.flexShrink = 0;
                SetBorderWidth(chipBtn.style, isSelected ? 1.6f : 1f);
                SetBorderRadius(chipBtn.style, 6f);

                if (isSelected)
                {
                    chipBtn.style.backgroundColor = isActive
                        ? new Color(0.11f, 0.24f, 0.38f, 0.98f)
                        : new Color(0.22f, 0.16f, 0.34f, 0.98f);
                    SetBorderColor(chipBtn.style, isActive ? CosmicTheme.Gold : CosmicTheme.Violet);
                    chipBtn.style.color = CosmicTheme.Gold;
                }
                else if (isActive)
                {
                    chipBtn.style.backgroundColor = new Color(0.055f, 0.095f, 0.18f, 0.90f);
                    SetBorderColor(chipBtn.style, CosmicTheme.WithAlpha(CosmicTheme.Cyan, 0.55f));
                    chipBtn.style.color = CosmicTheme.TextTitle;
                }
                else
                {
                    chipBtn.style.backgroundColor = new Color(0.06f, 0.06f, 0.11f, 0.78f);
                    SetBorderColor(chipBtn.style, new Color(0.45f, 0.42f, 0.62f, 0.48f));
                    chipBtn.style.color = CosmicTheme.TextMuted;
                }

                chipBtn.tooltip = isActive
                    ? $"Editar {u.Name} (Ativo no grupo · clique para equipar, evoluir atributos e habilidades)"
                    : $"Editar {u.Name} (Em Reserva · clique para editar tudo ou ativar no grupo)";
                _partyRosterChipsHost.Add(chipBtn);
            }

            // Botão Ativar no Grupo / Colocar em Reserva (somente para aliados, líder fica sempre ativo)
            if (_partyActiveToggleBtn != null)
            {
                bool showToggle = session != null && _unit != null && !ReferenceEquals(_unit, leader);
                _partyActiveToggleBtn.style.display = showToggle ? DisplayStyle.Flex : DisplayStyle.None;
                if (showToggle)
                {
                    bool selectedIsActive = session.IsUnitActiveInParty(_unit.UnitId);
                    float remCd = 0f;
                    bool lockedByCooldown = selectedIsActive && _unit.GetLongestActiveCooldown(out _, out remCd);
                    if (lockedByCooldown)
                    {
                        string cdStr = CombatUnitState.FormatCooldownDuration(remCd);
                        _partyActiveToggleBtn.text = $"EM RECARGA ({cdStr})";
                        _partyActiveToggleBtn.tooltip = $"Não é possível retirar do grupo enquanto houver magia em recarga ({cdStr}).";
                    }
                    else
                    {
                        _partyActiveToggleBtn.text = selectedIsActive ? "COLOCAR EM RESERVA" : "ATIVAR NO GRUPO";
                        _partyActiveToggleBtn.tooltip = selectedIsActive
                            ? "Move este personagem para a reserva (OFF)."
                            : "Ativa este personagem na party.";
                    }
                    PDDesignSystem.ApplyButtonStyle(
                        _partyActiveToggleBtn,
                        selectedIsActive ? PDButtonStyle.Neutral : PDButtonStyle.Sapphire,
                        height: 28f);
                    _partyActiveToggleBtn.style.fontSize = 10.5f;
                    _partyActiveToggleBtn.style.paddingLeft = 10;
                    _partyActiveToggleBtn.style.paddingRight = 10;
                }
            }

            // Botão Auto Evolução com destino ativo
            if (_autoLevelUpOpenBtn != null && _unit != null)
            {
                if (_unit.AutoLevelUpEnabled)
                {
                    string modeShort = ExperienceSystem.GetAutoLevelUpDestinyTitle(_unit.AutoLevelUpDestiny, GameLanguage.BR);
                    _autoLevelUpOpenBtn.text = $"AUTO: {modeShort}";
                    PDDesignSystem.ApplyButtonStyle(_autoLevelUpOpenBtn, PDButtonStyle.Gold, height: 28f);
                }
                else
                {
                    _autoLevelUpOpenBtn.text = "AUTO EVOLUÇÃO: MANUAL";
                    PDDesignSystem.ApplyButtonStyle(_autoLevelUpOpenBtn, PDButtonStyle.Sapphire, height: 28f);
                }
                _autoLevelUpOpenBtn.style.fontSize = 10.5f;
                _autoLevelUpOpenBtn.style.paddingLeft = 10;
                _autoLevelUpOpenBtn.style.paddingRight = 10;
            }
        }

        /// <summary>Alterna o personagem sendo editado na ficha (qualquer dos 5 ativos ou qualquer personagem em reserva).</summary>
        public bool SelectRosterUnit(CombatUnitState targetUnit)
        {
            if (targetUnit == null) return false;
            if (ReferenceEquals(targetUnit, _unit)) return true;

            // Reverte rascunho não salvo do personagem anterior antes de trocar
            if (_unit != null && _unit.HasPendingAttributeDraft)
                RevertPendingAttributeDraft(silent: true);

            _unit = targetUnit;
            _selectedSkillId = "";
            _inspectingProfessionClassId = "";
            _equipDrawerErrorMessage = "";
            _heroStagePreviewingOtherClass = false;
            SyncHeroStageToCurrentUnit();

            if (IsOpen)
                RefreshActiveTabContent();
            return true;
        }

        /// <summary>Ativa no grupo (até 5 ativos) ou move para Reserva (OFF) o personagem atualmente selecionado na ficha.</summary>
        public bool ToggleSelectedUnitActiveInParty()
        {
            var session = ResolveSession();
            if (session == null || _unit == null) return false;

            bool currentlyActive = session.IsUnitActiveInParty(_unit.UnitId);
            var res = session.SetUnitActiveInParty(_unit.UnitId, !currentlyActive);
            if (!string.IsNullOrEmpty(res.Message))
            {
                _feedback?.ShowToast(
                    res.Message,
                    res.Ok ? CombatFeedbackStyle.AchievementToast : CombatFeedbackStyle.NormalDamage,
                    2.6f);
            }
            if (IsOpen)
            {
                if (res.Ok && currentlyActive && session.PlayerSquad != null && session.PlayerSquad.Count > 0)
                {
                    _unit = session.PlayerSquad[0];
                    SyncHeroStageToCurrentUnit();
                }
                RefreshPartyRosterSwitcherBar();
                if (_activeTab == CharacterModalTab.Party)
                    RefreshPartyManagementUI();
            }
            return res.Ok;
        }

        private void ResolveHeroStageTargetForCurrentUnit(out string modelPath, out string profileId, out string expectedIdleId)
        {
            var session = ResolveSession();
            bool isFemale = session != null && session.Journey != null && session.Journey.HeroIsFemale;
            CombatUnitState leader = session != null && session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : _unit;
            bool hasDistinctIdentity = CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(_unit);
            bool isMainHero = PlanetDiscover.Core.Story.PartyLeaderSwitchRules.IsProtagonistUnit(_unit)
                || (!hasDistinctIdentity && (ReferenceEquals(_unit, leader)
                    || (!string.IsNullOrEmpty(_unit.UnitId) && leader != null && _unit.UnitId == leader.UnitId)));

            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                _unit,
                session?.Avatar,
                isMainHero: isMainHero,
                isFemaleHero: isFemale,
                out modelPath,
                out profileId);

            expectedIdleId = profileId;
            string bodyPreset = _unit != null && !string.IsNullOrWhiteSpace(_unit.BodyPresetId)
                ? _unit.BodyPresetId
                : (session?.Avatar != null && session.Avatar.IsConfigured ? session.Avatar.BodyPresetId : null);
            if (!Hero3DInspectionStage.ShowWeaponsOnStage
                && !string.IsNullOrWhiteSpace(bodyPreset)
                && !string.IsNullOrEmpty(modelPath)
                && modelPath.IndexOf("Avatars/Avatar_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string avIdle = CharacterIdlePersonalityCatalog.ResolveId(bodyPreset);
                if (!string.IsNullOrEmpty(avIdle))
                    expectedIdleId = avIdle;
            }
        }

        private void EnsureHeroStageSyncedToCurrentUnitIfNeeded()
        {
            if (_heroStage == null || _unit == null || _heroStagePreviewingOtherClass) return;
            _heroStage.ResetDefaultViewportFraming();
            ResolveHeroStageTargetForCurrentUnit(out string modelPath, out string profileId, out string expectedIdleId);
            if (!_heroStage.MatchesUnitModel(modelPath, expectedIdleId))
            {
                SyncHeroStageToCurrentUnit();
            }
            else
            {
                if (_hero3DImage != null && _heroStage.StageTexture != null && _hero3DImage.image != _heroStage.StageTexture)
                    _hero3DImage.image = _heroStage.StageTexture;
                _heroStage.RefreshEquippedLoadout(_unit);
            }
        }

        private void SyncHeroStageToCurrentUnit()
        {
            if (_heroStage == null || _unit == null) return;
            _heroStage.ResetDefaultViewportFraming();
            ResolveHeroStageTargetForCurrentUnit(out string modelPath, out string profileId, out _);

            _heroStage.SpawnOrRefreshHeroModelForProfile(modelPath, profileId, _unit);
            _heroStage.RefreshEquippedLoadout(_unit);
            if (_hero3DImage != null && _heroStage.StageTexture != null)
                _hero3DImage.image = _heroStage.StageTexture;
            if (IsOpen && _activeTab == CharacterModalTab.Equipment)
            {
                _heroStage.SetStageVisible(true);
                _heroStage.RenderSingleFrame();
            }
        }

        private static StyleSheet _autoEvolutionDestinySheet;

        private static void EnsureAutoEvolutionDestinyStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_autoEvolutionDestinySheet == null)
                _autoEvolutionDestinySheet = Resources.Load<StyleSheet>("UI/AutoEvolutionDestinyModal");
            if (_autoEvolutionDestinySheet != null && !target.styleSheets.Contains(_autoEvolutionDestinySheet))
                target.styleSheets.Add(_autoEvolutionDestinySheet);
        }

        // =========================================================================
        // 2. MODAL DOS 3 DESTINOS DE AUTO EVOLUÇÃO (1º AGRESSIVO · 2º EQUILIBRADO · 3º DEFENSIVO)
        // =========================================================================
        public void OpenAutoLevelUpDestinyModal()
        {
            if (_overlay == null || _unit == null) return;
            CloseAutoLevelUpDestinyModal();

            var backdrop = new VisualElement { name = "auto_levelup_destiny_modal" };
            EnsureAutoEvolutionDestinyStylesheet(backdrop);
            backdrop.AddToClassList("pd-destiny-backdrop");
            backdrop.style.display = DisplayStyle.Flex;
            backdrop.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == backdrop)
                    CloseAutoLevelUpDestinyModal();
            });

            var shell = new VisualElement { name = "auto_levelup_destiny_shell" };
            shell.AddToClassList("pd-destiny-shell");
            PDDesignSystem.AttachSoftModalBacklight(backdrop, shell);

            // Moldura imperial 9-slice AAA com coroa astrolábio no topo
            var frameArt = new VisualElement { name = "auto_levelup_frame_art", pickingMode = PickingMode.Ignore };
            frameArt.AddToClassList("pd-destiny-frame-art");
            shell.Add(frameArt);

            var kickerLbl = new Label("SISTEMA DE AUTO EVOLUÇÃO · PILARES DE ANU")
            {
                name = "auto_levelup_modal_kicker",
                pickingMode = PickingMode.Ignore
            };
            kickerLbl.AddToClassList("pd-destiny-kicker");
            shell.Add(kickerLbl);

            var titleLbl = new Label($"AUTO EVOLUÇÃO — DESTINO DE {_unit.Name.ToUpperInvariant()}")
            {
                name = "auto_levelup_modal_title",
                pickingMode = PickingMode.Ignore
            };
            titleLbl.AddToClassList("pd-destiny-title");

            var subLbl = new Label(
                "Escolha o pilar astral que guiará automaticamente atributos e habilidades deste personagem ao subir de nível (e nos pontos pendentes agora):")
            {
                name = "auto_levelup_modal_subtitle",
                pickingMode = PickingMode.Ignore
            };
            subLbl.AddToClassList("pd-destiny-subtitle");

            shell.Add(titleLbl);
            shell.Add(subLbl);

            // 3 Cartões/Pilares AAA lado a lado: 1º AGRESSIVO · 2º EQUILIBRADO · 3º DEFENSIVO
            var cardsRow = new VisualElement { name = "auto_levelup_destiny_cards_row" };
            cardsRow.AddToClassList("pd-destiny-cards-row");

            cardsRow.Add(BuildAutoLevelDestinyCard(
                AutoLevelUpDestinyMode.Aggressive,
                "auto_destiny_card_aggressive",
                "1º AGRESSIVO",
                "OFENSIVA & CRÍTICO",
                "Textures/UI/Destiny/crest_destiny_aggressive",
                new Color(1.00f, 0.38f, 0.36f, 1f),
                "• Atributos: Força/Inteligência, Destreza e Darma (Crítico)\n• Habilidades: prioriza ataques ativos de maior multiplicador e Supremas\n• Ideal para: explodir chefes e limpar ondas rápido",
                marginRight: 16f));

            cardsRow.Add(BuildAutoLevelDestinyCard(
                AutoLevelUpDestinyMode.Balanced,
                "auto_destiny_card_balanced",
                "2º EQUILIBRADO",
                "VERSÁTIL & COMPLETO",
                "Textures/UI/Destiny/crest_destiny_balanced",
                CosmicTheme.Cyan,
                "• Atributos: equilíbrio entre Ataque, Vitalidade, Destreza, Sabedoria e Resistência\n• Habilidades: evolui a constelação inteira entre ativas e passivas\n• Ideal para: exploração longa e confrontos variados",
                marginRight: 16f));

            cardsRow.Add(BuildAutoLevelDestinyCard(
                AutoLevelUpDestinyMode.Defensive,
                "auto_destiny_card_defensive",
                "3º DEFENSIVO",
                "VANGUARDA & SUPORTE",
                "Textures/UI/Destiny/crest_destiny_defensive",
                new Color(0.24f, 0.92f, 0.64f, 1f),
                "• Atributos: Vitalidade (HP/DEF), Resistência Elemental e Sabedoria (MP/Cura)\n• Habilidades: prioriza passivas, escudos, curas e proteção\n• Ideal para: segurar linha de frente e proteger o grupo",
                marginRight: 0f));

            shell.Add(cardsRow);

            // Rodapé moderno: Manual / Fechar
            var footerRow = new VisualElement();
            footerRow.AddToClassList("pd-destiny-footer");

            var manualBtn = new Button(() =>
            {
                ApplyAutoLevelUpDestiny(enabled: false, _unit.AutoLevelUpDestiny, applyImmediately: false);
                CloseAutoLevelUpDestinyModal();
            })
            {
                name = "btn_auto_levelup_disable",
                text = "DESLIGAR AUTO EVOLUÇÃO (MANUAL)"
            };
            PDDesignSystem.ApplyButtonStyle(manualBtn, PDButtonStyle.Neutral, height: 36f);
            manualBtn.style.paddingLeft = manualBtn.style.paddingRight = 18;
            manualBtn.SetEnabled(_unit.AutoLevelUpEnabled);
            manualBtn.style.opacity = _unit.AutoLevelUpEnabled ? 1f : 0.55f;

            var closeBtn = new Button(() => CloseAutoLevelUpDestinyModal())
            {
                name = "btn_auto_levelup_close",
                text = "FECHAR (ESC)"
            };
            PDDesignSystem.ApplyButtonStyle(closeBtn, PDButtonStyle.Neutral, height: 36f);
            closeBtn.style.paddingLeft = closeBtn.style.paddingRight = 20;

            footerRow.Add(manualBtn);
            footerRow.Add(closeBtn);
            shell.Add(footerRow);

            backdrop.Add(shell);
            _overlay.Add(backdrop);
            _autoLevelUpModalBackdrop = backdrop;
            PDDesignSystem.BoostMenuTypography(shell);
        }

        private VisualElement BuildAutoLevelDestinyCard(
            AutoLevelUpDestinyMode mode,
            string cardName,
            string shortTitle,
            string tag,
            string crestResourcePath,
            Color accent,
            string bulletLines,
            float marginRight)
        {
            bool isCurrent = _unit != null && _unit.AutoLevelUpEnabled && _unit.AutoLevelUpDestiny == mode;

            var card = new VisualElement { name = cardName };
            card.AddToClassList("pd-destiny-card");
            if (isCurrent) card.AddToClassList("pd-destiny-card--active");
            card.style.marginRight = marginRight;
            card.style.backgroundColor = isCurrent
                ? new Color(accent.r * 0.16f + 0.04f, accent.g * 0.16f + 0.06f, accent.b * 0.16f + 0.11f, 0.97f)
                : new Color(accent.r * 0.04f + 0.036f, accent.g * 0.04f + 0.058f, accent.b * 0.05f + 0.125f, 0.94f);
            SetBorderColor(card.style, CosmicTheme.WithAlpha(accent, isCurrent ? 0.98f : 0.48f));

            // Moldura octogonal tarô AAA por cima da base de obsidiana
            var pillarFrame = new VisualElement { name = $"{cardName}_frame", pickingMode = PickingMode.Ignore };
            pillarFrame.AddToClassList("pd-destiny-card-frame");
            pillarFrame.style.unityBackgroundImageTintColor = isCurrent
                ? Color.Lerp(Color.white, accent, 0.35f)
                : new Color(0.88f, 0.90f, 0.96f, 0.85f);
            card.Add(pillarFrame);

            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Column;

            // Brasão AAA do Pilar no topo
            var crestWrap = new VisualElement { name = $"{cardName}_crest_wrap", pickingMode = PickingMode.Ignore };
            crestWrap.AddToClassList("pd-destiny-crest-wrap");
            SetBorderColor(crestWrap.style, CosmicTheme.WithAlpha(accent, isCurrent ? 0.95f : 0.56f));
            var crestTex = Resources.Load<Texture2D>(crestResourcePath);
            if (crestTex != null)
            {
                var crestImg = new VisualElement { name = $"{cardName}_crest", pickingMode = PickingMode.Ignore };
                crestImg.AddToClassList("pd-destiny-crest-img");
                crestImg.style.backgroundImage = new StyleBackground(crestTex);
                crestWrap.Add(crestImg);
            }
            top.Add(crestWrap);

            // Pílula de arquétipo / estado ativo
            var badge = new Label(isCurrent ? $"★ ATIVO · {tag}" : tag) { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("pd-destiny-pill");
            badge.style.color = isCurrent ? Color.white : accent;
            badge.style.backgroundColor = new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.24f, isCurrent ? 0.85f : 0.42f);
            SetBorderColor(badge.style, CosmicTheme.WithAlpha(accent, isCurrent ? 0.96f : 0.58f));

            var head = new Label(shortTitle) { pickingMode = PickingMode.Ignore };
            head.AddToClassList("pd-destiny-card-title");

            var desc = new Label(bulletLines) { pickingMode = PickingMode.Ignore };
            desc.AddToClassList("pd-destiny-card-desc");

            top.Add(badge);
            top.Add(head);
            top.Add(desc);
            card.Add(top);

            var selectBtn = new Button(() =>
            {
                ApplyAutoLevelUpDestiny(enabled: true, mode, applyImmediately: true);
                CloseAutoLevelUpDestinyModal();
            })
            {
                name = $"btn_select_{cardName}",
                text = isCurrent ? "APLICAR NOVAMENTE" : $"ESCOLHER {shortTitle}"
            };
            selectBtn.AddToClassList("pd-destiny-select-btn");
            selectBtn.style.backgroundColor = isCurrent
                ? new Color(accent.r * 0.42f, accent.g * 0.42f, accent.b * 0.42f, 0.96f)
                : new Color(accent.r * 0.22f + 0.05f, accent.g * 0.22f + 0.07f, accent.b * 0.22f + 0.14f, 0.96f);
            selectBtn.style.color = Color.white;
            SetBorderColor(selectBtn.style, CosmicTheme.WithAlpha(accent, 0.88f));
            card.Add(selectBtn);

            return card;
        }

        public void CloseAutoLevelUpDestinyModal()
        {
            if (_autoLevelUpModalBackdrop == null) return;
            _autoLevelUpModalBackdrop.RemoveFromHierarchy();
            _autoLevelUpModalBackdrop = null;
        }

        public bool ApplyAutoLevelUpDestiny(bool enabled, AutoLevelUpDestinyMode destiny, bool applyImmediately = true)
        {
            if (_unit == null) return false;
            var session = ResolveSession();
            string msg;
            if (session != null)
            {
                var res = session.ConfigureUnitAutoLevelUp(_unit.UnitId, enabled, destiny, applyImmediately);
                msg = res.Message;
            }
            else
            {
                _unit.AutoLevelUpEnabled = enabled;
                _unit.AutoLevelUpDestiny = destiny;
                if (enabled && applyImmediately)
                    ExperienceSystem.ApplyAutoLevelUp(_unit, GameSettingsManager.CurrentLanguage, out _, out _, out msg);
                else
                    msg = enabled
                        ? $"Auto Evolução ({ExperienceSystem.GetAutoLevelUpDestinyTitle(destiny)}) ativada!"
                        : "Auto Evolução desligada (controle manual).";
            }

            if (!string.IsNullOrEmpty(msg))
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 3.0f);

            RefreshHeroInfo();
            RefreshHeaderResourceIndicators();
            RefreshPartyRosterSwitcherBar();
            if (IsOpen)
                RefreshActiveTabContent();
            return true;
        }
    }
}
