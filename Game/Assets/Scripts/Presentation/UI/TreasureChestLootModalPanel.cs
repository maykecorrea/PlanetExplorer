using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tela Exclusiva de Loot do Baú do Tesouro (Comum 1x e Super Baú do Tesouro 3x):
    /// - Abre automaticamente no clímax do balanço + brilho do baú 3D clicado!
    /// - Exibe a faixa sorteada (Jackpot Lendário / Épico / Raro / Normal / Comum),
    ///   os cards dos itens com miniatura 2D real, quantidade, raridade e descrição,
    ///   além de Soberanos e Pó de Cristal obtidos.
    /// </summary>
    public sealed class TreasureChestLootModalPanel : MonoBehaviour
    {
        private UIThemeAndPanelManager _theme;
        private VisualElement _panelRoot;
        private Label _superBadgeLabel;
        private Label _titleLabel;
        private Label _bracketBadgeLabel;
        private Label _subtitleLabel;
        private VisualElement _itemsContainer;
        private Label _sovereignsLabel;
        private Label _dustLabel;
        private VisualElement _modalCard;

        public TreasureChestOpenResult LastShownResult { get; private set; }
        public bool IsOpen => _theme != null && _theme.ActivePanel == ExclusivePanelId.TreasureChestLootModal;
        /// <summary>Aberto ou ainda fazendo a animação de saída: use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _theme != null && _theme.IsPanelVisibleOrClosing(ExclusivePanelId.TreasureChestLootModal);

        public void Initialize(UIThemeAndPanelManager theme)
        {
            _theme = theme;
            if (_theme == null) return;
            _theme.EnsureInitialized();
            BuildModal();
        }

        public void ShowLoot(TreasureChestOpenResult result)
        {
            if (result == null) return;
            LastShownResult = result;
            if (_panelRoot == null && _theme != null) BuildModal();
            if (_panelRoot == null) return;

            bool isSuper = result.IsSuperChest;

            // Estilização dinâmica: Super Baú recebe borda ouro solar radiante + destaque 3x
            if (_modalCard != null)
            {
                Color borderCol = isSuper
                    ? new Color(1.00f, 0.82f, 0.24f, 0.98f)
                    : new Color(0.28f, 0.84f, 0.98f, 0.92f);
                _modalCard.style.borderTopColor = borderCol;
                _modalCard.style.borderBottomColor = borderCol;
                _modalCard.style.borderLeftColor = borderCol;
                _modalCard.style.borderRightColor = borderCol;
            }

            if (_superBadgeLabel != null)
            {
                _superBadgeLabel.style.display = isSuper ? DisplayStyle.Flex : DisplayStyle.None;
                _superBadgeLabel.text = "👑 SUPER BAÚ DO TESOURO · PROBABILIDADE DE DROP 3×!";
            }

            if (_titleLabel != null)
            {
                _titleLabel.text = string.IsNullOrWhiteSpace(result.ChestDisplayName)
                    ? (isSuper ? "SUPER BAÚ DO TESOURO ABERTO!" : "BAÚ DO TESOURO ABERTO!")
                    : result.ChestDisplayName.ToUpperInvariant();
                _titleLabel.style.color = isSuper
                    ? new Color(1.00f, 0.88f, 0.36f)
                    : new Color(0.84f, 0.96f, 1.00f);
            }

            if (_bracketBadgeLabel != null)
            {
                _bracketBadgeLabel.text = FormatBracketBadge(result.RolledBracket, isSuper);
                Color bCol = GetBracketColor(result.RolledBracket);
                _bracketBadgeLabel.style.color = bCol;
                _bracketBadgeLabel.style.borderTopColor = bCol;
                _bracketBadgeLabel.style.borderBottomColor = bCol;
                _bracketBadgeLabel.style.borderLeftColor = bCol;
                _bracketBadgeLabel.style.borderRightColor = bCol;
            }

            if (_subtitleLabel != null)
            {
                _subtitleLabel.text = isSuper
                    ? "Relíquia de Chefe/General · Triplo de chance de itens Lendários, Épicos, Raros e Normais + 2,5× Soberanos e Pó!"
                    : "Todos os tesouros abaixo foram enviados diretamente para a sua Mochila.";
            }

            if (_sovereignsLabel != null)
                _sovereignsLabel.text = $"🪙 +{result.GoldEarned:N0} Soberanos";
            if (_dustLabel != null)
                _dustLabel.text = $"✦ +{result.CrystalDustEarned:N0} Pó de Cristal";

            RebuildItemCards(result.DroppedItems);

            _theme?.OpenExclusive(ExclusivePanelId.TreasureChestLootModal);
            GameAudioManager.Instance?.PlaySfx(isSuper ? GameSfxKind.LevelUp : GameSfxKind.UiOpenModal, 0.8f);
        }

        public void Close()
        {
            if (_theme != null && _theme.ActivePanel == ExclusivePanelId.TreasureChestLootModal)
                _theme.CloseAll();
        }

        private void BuildModal()
        {
            _panelRoot = new VisualElement { name = "TreasureChestLootModal" };
            _theme.RegisterPanel(ExclusivePanelId.TreasureChestLootModal, _panelRoot);
            _panelRoot.style.position = Position.Absolute;
            _panelRoot.style.left = 0;
            _panelRoot.style.right = 0;
            _panelRoot.style.top = 0;
            _panelRoot.style.bottom = 0;
            _panelRoot.style.justifyContent = Justify.Center;
            _panelRoot.style.alignItems = Align.Center;
            _panelRoot.style.backgroundColor = new Color(0.01f, 0.02f, 0.05f, 0.78f);

            _modalCard = new VisualElement();
            _modalCard.style.width = 640;
            _modalCard.style.maxWidth = Length.Percent(92);
            _modalCard.style.paddingTop = 22;
            _modalCard.style.paddingBottom = 20;
            _modalCard.style.paddingLeft = 24;
            _modalCard.style.paddingRight = 24;
            _modalCard.style.backgroundColor = new Color(0.04f, 0.06f, 0.11f, 0.97f);
            _modalCard.style.borderTopWidth = 2;
            _modalCard.style.borderBottomWidth = 2;
            _modalCard.style.borderLeftWidth = 2;
            _modalCard.style.borderRightWidth = 2;
            _modalCard.style.borderTopLeftRadius = 10;
            _modalCard.style.borderTopRightRadius = 10;
            _modalCard.style.borderBottomLeftRadius = 10;
            _modalCard.style.borderBottomRightRadius = 10;
            _modalCard.style.alignItems = Align.Center;

            _superBadgeLabel = new Label("👑 SUPER BAÚ DO TESOURO · PROBABILIDADE 3×!");
            _superBadgeLabel.style.fontSize = 12;
            _superBadgeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _superBadgeLabel.style.color = new Color(0.06f, 0.04f, 0.02f);
            _superBadgeLabel.style.backgroundColor = new Color(1.00f, 0.80f, 0.24f, 0.98f);
            _superBadgeLabel.style.paddingTop = 4;
            _superBadgeLabel.style.paddingBottom = 4;
            _superBadgeLabel.style.paddingLeft = 14;
            _superBadgeLabel.style.paddingRight = 14;
            _superBadgeLabel.style.borderTopLeftRadius = 12;
            _superBadgeLabel.style.borderTopRightRadius = 12;
            _superBadgeLabel.style.borderBottomLeftRadius = 12;
            _superBadgeLabel.style.borderBottomRightRadius = 12;
            _superBadgeLabel.style.marginBottom = 8;
            _modalCard.Add(_superBadgeLabel);

            _titleLabel = new Label("BAÚ DO TESOURO ABERTO!");
            _titleLabel.style.fontSize = 22;
            _titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _titleLabel.style.marginBottom = 8;
            _modalCard.Add(_titleLabel);

            _bracketBadgeLabel = new Label("◆ TESOURO RARO");
            _bracketBadgeLabel.style.fontSize = 13;
            _bracketBadgeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bracketBadgeLabel.style.paddingTop = 4;
            _bracketBadgeLabel.style.paddingBottom = 4;
            _bracketBadgeLabel.style.paddingLeft = 14;
            _bracketBadgeLabel.style.paddingRight = 14;
            _bracketBadgeLabel.style.borderTopWidth = 1;
            _bracketBadgeLabel.style.borderBottomWidth = 1;
            _bracketBadgeLabel.style.borderLeftWidth = 1;
            _bracketBadgeLabel.style.borderRightWidth = 1;
            _bracketBadgeLabel.style.borderTopLeftRadius = 6;
            _bracketBadgeLabel.style.borderTopRightRadius = 6;
            _bracketBadgeLabel.style.borderBottomLeftRadius = 6;
            _bracketBadgeLabel.style.borderBottomRightRadius = 6;
            _bracketBadgeLabel.style.backgroundColor = new Color(0.08f, 0.11f, 0.18f, 0.92f);
            _bracketBadgeLabel.style.marginBottom = 8;
            _modalCard.Add(_bracketBadgeLabel);

            _subtitleLabel = new Label();
            _subtitleLabel.style.fontSize = 12;
            _subtitleLabel.style.color = new Color(0.72f, 0.80f, 0.90f);
            _subtitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _subtitleLabel.style.whiteSpace = WhiteSpace.Normal;
            _subtitleLabel.style.marginBottom = 14;
            _modalCard.Add(_subtitleLabel);

            // Faixa de Moedas (Soberanos + Pó de Cristal)
            var currencyRow = new VisualElement();
            currencyRow.style.flexDirection = FlexDirection.Row;
            currencyRow.style.justifyContent = Justify.Center;
            currencyRow.style.width = Length.Percent(100);
            currencyRow.style.marginBottom = 14;

            _sovereignsLabel = MakeCurrencyPill(new Color(1.00f, 0.84f, 0.34f));
            _dustLabel = MakeCurrencyPill(new Color(0.45f, 0.88f, 1.00f));
            currencyRow.Add(_sovereignsLabel);
            currencyRow.Add(_dustLabel);
            _modalCard.Add(currencyRow);

            // Lista de itens dropados
            _itemsContainer = new VisualElement();
            _itemsContainer.style.width = Length.Percent(100);
            _itemsContainer.style.flexDirection = FlexDirection.Column;
            _itemsContainer.style.marginBottom = 18;
            _modalCard.Add(_itemsContainer);

            // Botão Coletar e Fechar
            var closeBtn = new Button(() =>
            {
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.7f);
                Close();
            })
            {
                text = "✓ COLETAR LOOT E CONTINUAR"
            };
            closeBtn.style.height = 42;
            closeBtn.style.minWidth = 260;
            closeBtn.style.fontSize = 14;
            closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtn.style.color = new Color(0.05f, 0.06f, 0.10f);
            closeBtn.style.backgroundColor = new Color(0.96f, 0.78f, 0.28f, 0.98f);
            closeBtn.style.borderTopLeftRadius = 8;
            closeBtn.style.borderTopRightRadius = 8;
            closeBtn.style.borderBottomLeftRadius = 8;
            closeBtn.style.borderBottomRightRadius = 8;
            _modalCard.Add(closeBtn);

            _panelRoot.Add(_modalCard);
        }

        private void RebuildItemCards(List<RolledDropResult> drops)
        {
            if (_itemsContainer == null) return;
            _itemsContainer.Clear();
            if (drops == null || drops.Count == 0) return;

            for (int i = 0; i < drops.Count; i++)
            {
                var d = drops[i];
                if (d == null) continue;
                var def = ItemCatalog.Get(d.ItemId);
                string itemName = def != null ? def.Name : d.ItemId;
                string itemDesc = def != null && !string.IsNullOrWhiteSpace(def.SpecialEffect)
                    ? def.SpecialEffect
                    : (def?.Description ?? "Item obtido do Baú do Tesouro.");

                Color rarityCol = GetRarityColor(d.RarityTier);

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.paddingTop = 8;
                row.style.paddingBottom = 8;
                row.style.paddingLeft = 10;
                row.style.paddingRight = 12;
                row.style.marginBottom = 8;
                row.style.backgroundColor = new Color(0.07f, 0.10f, 0.17f, 0.94f);
                row.style.borderLeftWidth = 4;
                row.style.borderLeftColor = rarityCol;
                row.style.borderTopWidth = 1;
                row.style.borderBottomWidth = 1;
                row.style.borderRightWidth = 1;
                row.style.borderTopColor = new Color(rarityCol.r, rarityCol.g, rarityCol.b, 0.35f);
                row.style.borderBottomColor = new Color(rarityCol.r, rarityCol.g, rarityCol.b, 0.35f);
                row.style.borderRightColor = new Color(rarityCol.r, rarityCol.g, rarityCol.b, 0.35f);
                row.style.borderTopLeftRadius = 6;
                row.style.borderTopRightRadius = 6;
                row.style.borderBottomLeftRadius = 6;
                row.style.borderBottomRightRadius = 6;

                // Miniatura 2D real do item
                var iconBox = new VisualElement();
                iconBox.style.width = 52;
                iconBox.style.height = 52;
                iconBox.style.marginRight = 12;
                iconBox.style.backgroundColor = new Color(0.03f, 0.04f, 0.08f, 0.96f);
                iconBox.style.borderTopWidth = 1;
                iconBox.style.borderBottomWidth = 1;
                iconBox.style.borderLeftWidth = 1;
                iconBox.style.borderRightWidth = 1;
                iconBox.style.borderTopColor = rarityCol;
                iconBox.style.borderBottomColor = rarityCol;
                iconBox.style.borderLeftColor = rarityCol;
                iconBox.style.borderRightColor = rarityCol;
                iconBox.style.borderTopLeftRadius = 6;
                iconBox.style.borderTopRightRadius = 6;
                iconBox.style.borderBottomLeftRadius = 6;
                iconBox.style.borderBottomRightRadius = 6;
                iconBox.style.justifyContent = Justify.Center;
                iconBox.style.alignItems = Align.Center;

                var tex = LoadItemThumbnail(def, d.ItemId);
                if (tex != null)
                {
                    iconBox.style.backgroundImage = new StyleBackground(tex);
                    iconBox.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                }
                else
                {
                    var fallback = new Label("✦");
                    fallback.style.fontSize = 22;
                    fallback.style.color = rarityCol;
                    iconBox.Add(fallback);
                }
                row.Add(iconBox);

                // Textos
                var infoCol = new VisualElement();
                infoCol.style.flexGrow = 1;
                infoCol.style.flexDirection = FlexDirection.Column;

                var topLine = new VisualElement();
                topLine.style.flexDirection = FlexDirection.Row;
                topLine.style.alignItems = Align.Center;

                var nameLbl = new Label(d.Quantity > 1 ? $"{d.Quantity}× {itemName}" : itemName);
                nameLbl.style.fontSize = 14;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = rarityCol;
                nameLbl.style.marginRight = 8;
                topLine.Add(nameLbl);

                var tierLbl = new Label(MonsterBestiaryCodex.GetRarityTierLabel(d.RarityTier));
                tierLbl.style.fontSize = 10;
                tierLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                tierLbl.style.color = new Color(0.88f, 0.92f, 0.98f);
                tierLbl.style.backgroundColor = new Color(rarityCol.r * 0.35f, rarityCol.g * 0.35f, rarityCol.b * 0.35f, 0.85f);
                tierLbl.style.paddingLeft = 6;
                tierLbl.style.paddingRight = 6;
                tierLbl.style.paddingTop = 2;
                tierLbl.style.paddingBottom = 2;
                tierLbl.style.borderTopLeftRadius = 4;
                tierLbl.style.borderTopRightRadius = 4;
                tierLbl.style.borderBottomLeftRadius = 4;
                tierLbl.style.borderBottomRightRadius = 4;
                topLine.Add(tierLbl);

                infoCol.Add(topLine);

                var descLbl = new Label(itemDesc);
                descLbl.style.fontSize = 11;
                descLbl.style.color = new Color(0.76f, 0.82f, 0.90f);
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                descLbl.style.marginTop = 3;
                infoCol.Add(descLbl);

                row.Add(infoCol);
                _itemsContainer.Add(row);
            }
        }

        private static Texture2D LoadItemThumbnail(ItemDefinition def, string itemId)
        {
            if (!string.IsNullOrWhiteSpace(itemId))
            {
                var direct = Resources.Load<Texture2D>($"Textures/UI/Items/{itemId}");
                if (direct != null) return direct;
            }
            if (def != null && !string.IsNullOrWhiteSpace(def.ThumbnailResourcePath))
            {
                var thumb = Resources.Load<Texture2D>(def.ThumbnailResourcePath);
                if (thumb != null) return thumb;
            }
            return null;
        }

        private static Label MakeCurrencyPill(Color textColor)
        {
            var lbl = new Label();
            lbl.style.fontSize = 14;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = textColor;
            lbl.style.backgroundColor = new Color(0.08f, 0.11f, 0.18f, 0.95f);
            lbl.style.paddingTop = 6;
            lbl.style.paddingBottom = 6;
            lbl.style.paddingLeft = 14;
            lbl.style.paddingRight = 14;
            lbl.style.marginLeft = 6;
            lbl.style.marginRight = 6;
            lbl.style.borderTopLeftRadius = 8;
            lbl.style.borderTopRightRadius = 8;
            lbl.style.borderBottomLeftRadius = 8;
            lbl.style.borderBottomRightRadius = 8;
            lbl.style.borderTopWidth = 1;
            lbl.style.borderBottomWidth = 1;
            lbl.style.borderLeftWidth = 1;
            lbl.style.borderRightWidth = 1;
            lbl.style.borderTopColor = new Color(textColor.r, textColor.g, textColor.b, 0.45f);
            lbl.style.borderBottomColor = new Color(textColor.r, textColor.g, textColor.b, 0.45f);
            lbl.style.borderLeftColor = new Color(textColor.r, textColor.g, textColor.b, 0.45f);
            lbl.style.borderRightColor = new Color(textColor.r, textColor.g, textColor.b, 0.45f);
            return lbl;
        }

        public static string FormatBracketBadge(TreasureChestRewardTier bracket, bool isSuper)
        {
            return bracket switch
            {
                TreasureChestRewardTier.LegendaryJackpot => isSuper ? "★ JACKPOT LENDÁRIO (0,3% · 3× SUPER)" : "★ JACKPOT LENDÁRIO (0,1%)",
                TreasureChestRewardTier.Epic             => isSuper ? "✦ TESOURO ÉPICO (3% · 3× SUPER)" : "✦ TESOURO ÉPICO (1%)",
                TreasureChestRewardTier.Rare             => isSuper ? "◆ TESOURO RARO (15% · 3× SUPER)" : "◆ TESOURO RARO (5%)",
                TreasureChestRewardTier.Normal           => isSuper ? "● TESOURO NORMAL (75% · 3× SUPER)" : "● TESOURO NORMAL (25%)",
                _                                        => isSuper ? "○ LOOT COMUM (6,7% · SUPER)" : "○ LOOT COMUM (68,9%)"
            };
        }

        private static Color GetBracketColor(TreasureChestRewardTier bracket)
        {
            return bracket switch
            {
                TreasureChestRewardTier.LegendaryJackpot => new Color(1.00f, 0.84f, 0.24f),
                TreasureChestRewardTier.Epic             => new Color(0.78f, 0.46f, 1.00f),
                TreasureChestRewardTier.Rare             => new Color(0.32f, 0.78f, 1.00f),
                TreasureChestRewardTier.Normal           => new Color(0.38f, 0.94f, 0.62f),
                _                                        => new Color(0.80f, 0.86f, 0.92f)
            };
        }

        private static Color GetRarityColor(EquipmentRarityTier tier)
        {
            return tier switch
            {
                EquipmentRarityTier.Unique         => new Color(1.00f, 0.82f, 0.22f),
                EquipmentRarityTier.UltraLegendary => new Color(1.00f, 0.56f, 0.24f),
                EquipmentRarityTier.Legendary      => new Color(0.98f, 0.76f, 0.28f),
                EquipmentRarityTier.Epic           => new Color(0.78f, 0.46f, 1.00f),
                EquipmentRarityTier.Rare           => new Color(0.32f, 0.78f, 1.00f),
                _                                  => new Color(0.84f, 0.90f, 0.96f)
            };
        }
    }
}
