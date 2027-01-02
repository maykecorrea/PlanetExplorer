using System;
using System.Globalization;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class SaveSlotsModalPanel
    {
        /// <summary>
        /// Abre o modal em modo Catálogo Cronológico ("CARREGAR JOGO" no Menu Principal),
        /// listando todos os saves da conta (slots manuais e auto-checkpoints) ordenados da data mais recente para a mais antiga.
        /// </summary>
        public void OpenLoadGameCatalog(
            GameSession session,
            Action<string, int, SaveSlotSummary> onLoadSelected,
            Action onClosed = null)
        {
            if (session == null) return;
            _modalMode = ModalMode.LoadGameCatalog;
            _session = session;
            _onCatalogLoadSelected = onLoadSelected;
            _onClosed = onClosed;

            EnsureUi();
            if (_backdrop == null) return;

            ClearPendingConfirm();
            _openedFrame = Time.frameCount;
            _isClosing = false;
            _closeTimer = 0f;
            _isOpen = true;
            _burstRowIndex = -1;
            _burstTimer = -1f;

            VpsSaveSync.AnySyncCompleted -= HandleCloudSyncCompleted;
            VpsSaveSync.AnySyncCompleted += HandleCloudSyncCompleted;

            _backdrop.RemoveFromClassList("pd-save-backdrop--closing");
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            UIInputBlocker.RegisterPickArea(_backdrop);

            if (_window != null)
            {
                _window.RemoveFromClassList("pd-save-window--closing");
                if (Application.isPlaying && !PerformanceProfile.IsLowSpec)
                {
                    _window.AddToClassList("pd-save-window--entering");
                    _window.schedule.Execute(() => _window?.RemoveFromClassList("pd-save-window--entering")).ExecuteLater(16);
                }
                else
                {
                    _window.RemoveFromClassList("pd-save-window--entering");
                }
            }

            if (_kickerLabel != null)
                _kickerLabel.text = "✦  ARQUIVO CRONOMÉTRICO  ·  JOGOS SALVOS POR DATA  ✦";
            if (_titleLabel != null)
                _titleLabel.text = "CARREGAR JOGO";

            string accountDisplay = LocalAccountDatabaseService.ActiveLoggedInAccount?.Username;
            if (string.IsNullOrWhiteSpace(accountDisplay))
                accountDisplay = session.ActiveAccountId;
            if (_activeLocLabel != null)
            {
                _activeLocLabel.text = !string.IsNullOrWhiteSpace(accountDisplay)
                    ? $"CONTA: {accountDisplay.ToUpperInvariant()}  ·  ESCOLHA UMA JORNADA SALVA"
                    : "SELECIONE UM JOGO SALVO DE QUALQUER DATA";
            }

            RefreshLoadGameCatalog(pickDefaultSelection: true);

            if (_cardBindings.Count == 0)
                SetStatus("Nenhum jogo salvo encontrado para esta conta.", StatusTone.Info);
            else if (_cardBindings.Count == 1)
                SetStatus("1 jogo salvo encontrado  ·  ENTER ou clique em CARREGAR", StatusTone.Info);
            else
                SetStatus($"{_cardBindings.Count} jogos salvos ordenados por data  ·  ENTER carrega o selecionado", StatusTone.Info);

            GameCursorTheme.SetUiPointerRequired("save-slots", true);
            SfxBus.RaisePanel("save-slots", true);
            StartVfxLoop();
        }

        private void RefreshLoadGameCatalog(bool pickDefaultSelection = false)
        {
            if (_session == null || _slotsList == null) return;

            _slotsList.Clear();
            _slotIndexByRow.Clear();
            _slotExistsByRow.Clear();
            _slotNameByRow.Clear();
            _cardBindings.Clear();

            var saves = _session.ListAllSavedGamesByDate();
            if (_counterLabel != null)
            {
                _counterLabel.text = saves.Count == 0
                    ? "NENHUM SAVE"
                    : (saves.Count == 1 ? "1 JOGO SALVO" : $"{saves.Count} JOGOS SALVOS");
            }

            if (saves.Count == 0)
            {
                _selection.PickDefault(new[] { true });
                _slotsList.Add(BuildEmptyCatalogCard());
                ApplySelectionVisual();
                UpdateSelectedKeyHint();
                return;
            }

            var allExist = new bool[saves.Count];
            for (int i = 0; i < saves.Count; i++)
                allExist[i] = true;

            if (pickDefaultSelection)
            {
                _selection.PickDefault(allExist);
            }
            else
            {
                int previousIndex = _selection.Index;
                _selection.PickDefault(allExist);
                _selection.Select(previousIndex);
            }

            for (int rowIndex = 0; rowIndex < saves.Count; rowIndex++)
            {
                var s = saves[rowIndex];
                if (s == null) continue;

                int capturedRow = _cardBindings.Count;
                string sourceTag = SaveSlotTextFormatter.FormatSaveSourceTag(s.SlotName, s.SlotIndex);

                var card = new VisualElement { name = $"LoadCatalogRow_{capturedRow}", pickingMode = PickingMode.Position };
                card.AddToClassList("pd-save-card");
                if (capturedRow == 0)
                    card.AddToClassList("pd-save-card--active-campaign");

                var cardBg = new VisualElement { pickingMode = PickingMode.Ignore };
                cardBg.AddToClassList("pd-save-card-bg");
                card.Add(cardBg);

                var vfxLayer = new VisualElement { pickingMode = PickingMode.Ignore };
                vfxLayer.AddToClassList("pd-save-card-vfx");
                vfxLayer.generateVisualContent += ctx => OnGenerateCardVfx(ctx, capturedRow);
                card.Add(vfxLayer);

                var indexCol = new VisualElement { pickingMode = PickingMode.Ignore };
                indexCol.AddToClassList("pd-save-slot-index-col");
                indexCol.style.width = 76f;
                var orderLbl = new Label($"{capturedRow + 1:00}") { pickingMode = PickingMode.Ignore };
                orderLbl.AddToClassList("pd-save-slot-roman");
                ApplyTitleFont(orderLbl);
                indexCol.Add(orderLbl);
                var codeLbl = new Label(sourceTag) { pickingMode = PickingMode.Ignore };
                codeLbl.AddToClassList("pd-save-slot-code");
                codeLbl.style.whiteSpace = WhiteSpace.NoWrap;
                codeLbl.style.letterSpacing = 0.4f;
                indexCol.Add(codeLbl);
                card.Add(indexCol);

                var indicatorBar = new VisualElement { pickingMode = PickingMode.Ignore };
                indicatorBar.AddToClassList("pd-save-slot-indicator-bar");
                card.Add(indicatorBar);

                card.Add(BuildPortraitMedallion(s));
                card.Add(BuildCatalogInfoColumn(s, capturedRow == 0, sourceTag));

                var actionsCol = new VisualElement { pickingMode = PickingMode.Ignore };
                actionsCol.AddToClassList("pd-save-actions-col");

                var btnLoad = new Button(() =>
                {
                    if (_selection.Index != capturedRow)
                    {
                        _selection.Select(capturedRow);
                        ApplySelectionVisual();
                        UpdateSelectedKeyHint();
                    }
                    _onCatalogLoadSelected?.Invoke(s.SlotName, s.SlotIndex, s);
                })
                {
                    name = "BtnLoad",
                    text = "✦  CARREGAR",
                    focusable = false
                };
                btnLoad.AddToClassList("pd-save-btn");
                btnLoad.AddToClassList("pd-save-btn--save");
                actionsCol.Add(btnLoad);

                var btnDelete = new Button(() => RequestDeleteCatalogEntry(s))
                {
                    name = "BtnDelete",
                    text = "✕",
                    tooltip = s.SlotIndex >= 1 ? $"Apagar Slot {s.SlotIndex}" : "Apagar save",
                    focusable = false
                };
                btnDelete.AddToClassList("pd-save-btn");
                btnDelete.AddToClassList("pd-save-btn--delete");
                actionsCol.Add(btnDelete);

                card.Add(actionsCol);

                var frameArt = new VisualElement { pickingMode = PickingMode.Ignore };
                frameArt.AddToClassList("pd-save-card-frame-art");
                if (_cardIdleFrameTex != null)
                    frameArt.style.backgroundImage = new StyleBackground(_cardIdleFrameTex);
                card.Add(frameArt);

                card.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    if (_selection.Index != capturedRow)
                    {
                        _selection.Select(capturedRow);
                        ApplySelectionVisual();
                        UpdateSelectedKeyHint();
                    }
                });

                _slotsList.Add(card);
                _slotIndexByRow.Add(s.SlotIndex);
                _slotExistsByRow.Add(true);
                _slotNameByRow.Add(s.SlotName ?? string.Empty);
                _cardBindings.Add(new SlotCardBinding
                {
                    SlotIndex = s.SlotIndex,
                    Summary = s,
                    Card = card,
                    FrameArt = frameArt,
                    VfxLayer = vfxLayer,
                    SaveButton = null,
                    LoadButton = btnLoad,
                    DeleteButton = btnDelete
                });
            }

            ApplySelectionVisual();
            UpdateSelectedKeyHint();
        }

        private VisualElement BuildEmptyCatalogCard()
        {
            var card = new VisualElement { name = "LoadCatalogEmpty", pickingMode = PickingMode.Ignore };
            card.AddToClassList("pd-save-card");
            card.AddToClassList("pd-save-card--empty");

            var cardBg = new VisualElement { pickingMode = PickingMode.Ignore };
            cardBg.AddToClassList("pd-save-card-bg");
            card.Add(cardBg);

            var portraitWrap = new VisualElement { pickingMode = PickingMode.Ignore };
            portraitWrap.AddToClassList("pd-save-portrait-wrap");
            if (_emblemTex != null)
            {
                var emptyIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                emptyIcon.AddToClassList("pd-save-portrait-empty-icon");
                emptyIcon.style.backgroundImage = new StyleBackground(_emblemTex);
                portraitWrap.Add(emptyIcon);
            }
            card.Add(portraitWrap);

            var info = new VisualElement { pickingMode = PickingMode.Ignore };
            info.AddToClassList("pd-save-info-col");

            var title = new Label("NENHUM JOGO SALVO ENCONTRADO") { pickingMode = PickingMode.Ignore };
            title.AddToClassList("pd-save-hero-name--empty");
            ApplyTitleFont(title);
            info.Add(title);

            var desc = new Label("Jornadas criadas e salvas em diferentes datas aparecerão aqui automaticamente.")
            {
                pickingMode = PickingMode.Ignore
            };
            desc.AddToClassList("pd-save-empty-desc");
            info.Add(desc);
            card.Add(info);

            var frameArt = new VisualElement { pickingMode = PickingMode.Ignore };
            frameArt.AddToClassList("pd-save-card-frame-art");
            if (_cardIdleFrameTex != null)
                frameArt.style.backgroundImage = new StyleBackground(_cardIdleFrameTex);
            card.Add(frameArt);

            return card;
        }

        private static VisualElement BuildCatalogInfoColumn(SaveSlotSummary s, bool isMostRecent, string sourceTag)
        {
            var col = new VisualElement { name = "Info", pickingMode = PickingMode.Ignore };
            col.AddToClassList("pd-save-info-col");

            var nameRow = new VisualElement { pickingMode = PickingMode.Ignore };
            nameRow.AddToClassList("pd-save-name-row");

            string heroDisplay = string.IsNullOrWhiteSpace(s.HeroName) ? "Viajante Cósmico" : s.HeroName;
            var nameLbl = new Label(heroDisplay) { pickingMode = PickingMode.Ignore };
            nameLbl.AddToClassList("pd-save-hero-name");
            ApplyTitleFont(nameLbl);
            nameRow.Add(nameLbl);

            if (s.HeroLevel > 0)
            {
                var lvPill = new VisualElement { name = "SlotLevelBadge", pickingMode = PickingMode.Ignore };
                lvPill.AddToClassList("pd-save-level-pill");
                var lvText = new Label($"NV.{s.HeroLevel}") { pickingMode = PickingMode.Ignore };
                lvText.AddToClassList("pd-save-level-pill-text");
                lvPill.Add(lvText);
                nameRow.Add(lvPill);
            }

            if (isMostRecent)
                nameRow.Add(BuildCrestPill("✦ MAIS RECENTE", "pd-save-crest-pill--active", "pd-save-crest-text--active"));

            nameRow.Add(BuildCrestPill(sourceTag, "pd-save-crest-pill--empty", "pd-save-crest-text--empty"));

            if (s.KorrLoyaltyEarned)
                nameRow.Add(BuildCrestPill("★ LEALDADE KORR", "pd-save-crest-pill--loyalty", "pd-save-crest-text--loyalty"));
            else if (s.KorrCityAbandoned)
                nameRow.Add(BuildCrestPill("◆ CIDADE ABANDONADA", "pd-save-crest-pill--abandoned", "pd-save-crest-text--abandoned"));

            col.Add(nameRow);

            var locRow = new VisualElement { pickingMode = PickingMode.Ignore };
            locRow.AddToClassList("pd-save-location-row");
            var glyph = CosmicUi.CosmicOurosIcon(16f, "save_slot_location_ouros");
            glyph.AddToClassList("pd-save-location-glyph");
            locRow.Add(glyph);
            var locLbl = new Label(SaveSlotTextFormatter.FormatLocation(s.LocationLabel)) { pickingMode = PickingMode.Ignore };
            locLbl.AddToClassList("pd-save-location-text");
            locRow.Add(locLbl);
            col.Add(locRow);

            var metaRow = new VisualElement { pickingMode = PickingMode.Ignore };
            metaRow.AddToClassList("pd-save-meta-row");

            metaRow.Add(BuildMetaChip($"◆  {SaveSlotTextFormatter.FormatTimestamp(s.SavedAtIso)}", isGold: true));

            if (s.SquadCount > 0)
                metaRow.Add(BuildMetaChip(s.SquadCount == 1 ? "✦  1 HERÓI" : $"✦  {s.SquadCount} HERÓIS", isGold: false));

            if (s.CosmicDay > 0)
                metaRow.Add(BuildMetaChip($"✦  DIA {s.CosmicDay}", isGold: false));

            if (s.Gold > 0)
                metaRow.Add(BuildMetaChip($"✦  {s.Gold.ToString("N0", CultureInfo.InvariantCulture)}", isGold: true));

            col.Add(metaRow);
            return col;
        }

        private void RequestDeleteCatalogEntry(SaveSlotSummary s)
        {
            if (s == null || !s.Exists) return;

            int row = -1;
            for (int i = 0; i < _cardBindings.Count; i++)
            {
                var summary = _cardBindings[i].Summary;
                if (summary == null) continue;
                if (!string.IsNullOrEmpty(s.SlotName)
                    && string.Equals(summary.SlotName, s.SlotName, StringComparison.OrdinalIgnoreCase))
                {
                    row = i;
                    break;
                }
                if (string.IsNullOrEmpty(s.SlotName) && summary.SlotIndex == s.SlotIndex)
                {
                    row = i;
                    break;
                }
            }

            if (row >= 0)
            {
                _selection.Select(row);
                ApplySelectionVisual();
            }

            if (_overwrite.IsOpen) _overwrite.Cancel();
            _confirmMode = ConfirmMode.Delete;
            _pendingDeleteSlot = s.SlotIndex;
            _pendingDeleteSlotName = s.SlotName;
            ShowConfirmDialog(s.SlotIndex, ConfirmMode.Delete, s.SlotName);
        }

        private void CommitDeleteCatalogEntry(string slotName, int slotIndex)
        {
            if (_session == null) return;
            ClearPendingConfirm();
            var res = _session.DeleteNamedSaveSlot(slotName, slotIndex);
            bool ok = res != null && res.Ok;
            RefreshLoadGameCatalog(pickDefaultSelection: false);
            SetStatus(res != null ? res.Message : "Registro salvo removido.", ok ? StatusTone.Success : StatusTone.Warning);
            SfxBus.RaiseSaved(ok);
        }
    }
}
