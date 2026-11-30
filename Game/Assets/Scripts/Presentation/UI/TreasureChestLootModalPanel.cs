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
        private VisualElement _superBadge;
        private Label _superBadgeLabel;
        private Label _titleLabel;
        private VisualElement _bracketBadge;
        private Label _bracketBadgeLabel;
        private Label _subtitleLabel;
        private ScrollView _itemsContainer;
        private Label _sovereignsLabel;
        private Label _dustLabel;
        private VisualElement _modalCard;
        private Button _collectButton;

        /// <summary>Painel compacto no TOPO: o jogador vê o baú 3D abrindo no mundo (sem escurecer o centro).</summary>
        public const float TopOffset = 16f;
        public const float CardWidth = 600f;
        public const float ItemIconSize = 100f;
        public const float ResourceIconSize = 36f;
        public const int MaxVisibleRows = 3;
        public VisualElement ModalCard => _modalCard;
        public VisualElement PanelRoot => _panelRoot;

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
            Color bracketCol = GetBracketColor(result.RolledBracket);

            // Super Baú: aura ouro solar; comum: ciano cósmico com destaque da faixa sorteada.
            var cardSkin = CosmicSkin.Get(_modalCard);
            if (cardSkin != null)
            {
                cardSkin.Accent = isSuper ? CosmicTheme.Gold : CosmicTheme.Cyan;
                cardSkin.Accent2 = isSuper ? CosmicTheme.Ember : Color.Lerp(CosmicTheme.Violet, bracketCol, 0.35f);
            }

            if (_superBadge != null)
            {
                _superBadge.style.display = isSuper ? DisplayStyle.Flex : DisplayStyle.None;
                if (_superBadgeLabel != null) _superBadgeLabel.text = "★ SUPER BAÚ DO TESOURO · DROP 3×";
            }

            if (_titleLabel != null)
            {
                _titleLabel.text = string.IsNullOrWhiteSpace(result.ChestDisplayName)
                    ? (isSuper ? "SUPER BAÚ DO TESOURO" : "BAÚ DO TESOURO")
                    : result.ChestDisplayName.ToUpperInvariant();
                Color tc = isSuper ? CosmicTheme.Gold : CosmicTheme.TextTitle;
                _titleLabel.style.color = tc;
                _titleLabel.style.textShadow = CosmicUi.Glow(isSuper ? CosmicTheme.Gold : CosmicTheme.Cyan, 10f, 0.7f);
            }

            if (_bracketBadgeLabel != null)
            {
                _bracketBadgeLabel.text = BadgeDisplayText(FormatBracketBadge(result.RolledBracket, isSuper));
                CosmicUi.RecolorBadge(_bracketBadge, bracketCol);
            }

            if (_subtitleLabel != null)
            {
                _subtitleLabel.text = isSuper
                    ? "Relíquia de Chefe/General · 3× chance de Lendário, Épico, Raro e Normal + 2,5× Soberanos e Pó."
                    : "Tudo foi enviado direto para a sua Mochila.";
            }

            if (_sovereignsLabel != null)
                _sovereignsLabel.text = $"+{result.GoldEarned:N0} Soberanos";
            if (_dustLabel != null)
                _dustLabel.text = $"+{result.CrystalDustEarned:N0} Pó de Cristal";

            RebuildItemCards(result.DroppedItems);

            _theme?.OpenExclusive(ExclusivePanelId.TreasureChestLootModal);
            CosmicUi.EnterAnimation(_modalCard, 0f, -28f);
            GameAudioManager.Instance?.PlaySfx(isSuper ? GameSfxKind.LevelUp : GameSfxKind.UiOpenModal, 0.8f);
        }

        public void Close()
        {
            if (_theme != null && _theme.ActivePanel == ExclusivePanelId.TreasureChestLootModal)
                _theme.CloseAll();
        }

        private void BuildModal()
        {
            // Raiz em tela cheia SÓ para posicionar: transparente e sem pegar clique (não escurece nem cobre o centro;
            // o baú 3D abrindo no mundo continua visível). O cartão fica ancorado no topo, compacto.
            _panelRoot = new VisualElement { name = "TreasureChestLootModal" };
            _theme.RegisterPanel(ExclusivePanelId.TreasureChestLootModal, _panelRoot);
            _panelRoot.pickingMode = PickingMode.Ignore;
            _panelRoot.style.position = Position.Absolute;
            _panelRoot.style.left = 0;
            _panelRoot.style.right = 0;
            _panelRoot.style.top = 0;
            _panelRoot.style.bottom = 0;
            _panelRoot.style.justifyContent = Justify.FlexStart;
            _panelRoot.style.alignItems = Align.Center;
            _panelRoot.style.paddingTop = TopOffset;
            _panelRoot.style.backgroundColor = new Color(0f, 0f, 0f, 0f);

            _modalCard = new VisualElement { name = "TreasureChestCard" };
            _modalCard.style.width = CardWidth;
            _modalCard.style.maxWidth = Length.Percent(92);
            _modalCard.style.paddingTop = CosmicTheme.Space16;
            _modalCard.style.paddingBottom = CosmicTheme.Space16;
            _modalCard.style.paddingLeft = CosmicTheme.Space16;
            _modalCard.style.paddingRight = CosmicTheme.Space16;
            _modalCard.style.alignItems = Align.Stretch;
            CosmicSkin.Attach(_modalCard, CosmicSurface.Panel, CosmicTheme.Cyan);

            // Selo do Super Baú (só aparece no Super).
            _superBadge = CosmicUi.Badge("SUPER BAÚ DO TESOURO · DROP 3×", CosmicTheme.Gold, out _superBadgeLabel, 11);
            _superBadge.style.alignSelf = Align.Center;
            _superBadge.style.marginBottom = CosmicTheme.Space8;
            _superBadge.style.display = DisplayStyle.None;
            _modalCard.Add(_superBadge);

            // Título + selo da faixa sorteada LADO A LADO.
            var header = new VisualElement { name = "ChestHeader" };
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.Center;
            header.style.flexWrap = Wrap.Wrap;
            _titleLabel = CosmicUi.Title("BAÚ DO TESOURO", CosmicTheme.TextTitle, CosmicTheme.FontTitle);
            _titleLabel.style.marginRight = CosmicTheme.Space12;
            header.Add(_titleLabel);
            _bracketBadge = CosmicUi.Badge("LOOT COMUM", GetBracketColor(TreasureChestRewardTier.Normal), out _bracketBadgeLabel, 12);
            header.Add(_bracketBadge);
            _modalCard.Add(header);

            _subtitleLabel = new Label { name = "ChestSubtitle" };
            _subtitleLabel.style.fontSize = 12;
            _subtitleLabel.style.color = CosmicTheme.TextMuted;
            _subtitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _subtitleLabel.style.whiteSpace = WhiteSpace.Normal;
            _subtitleLabel.style.marginTop = CosmicTheme.Space8;
            _subtitleLabel.style.marginBottom = 0;
            _modalCard.Add(_subtitleLabel);

            // Recursos em linha, com as imagens reais (moedas de Soberano / frasco de Pó de Cristal).
            var currencyRow = new VisualElement { name = "ChestCurrencies" };
            currencyRow.style.flexDirection = FlexDirection.Row;
            currencyRow.style.justifyContent = Justify.Center;
            currencyRow.style.alignItems = Align.Center;
            currencyRow.style.marginTop = CosmicTheme.Space12;
            var sov = CosmicUi.ResourceChip(CosmicTheme.IconSovereigns, "+0 Soberanos", "Soberanos", CosmicTheme.Gold, out _sovereignsLabel, ResourceIconSize);
            sov.style.marginRight = CosmicTheme.Space12;
            currencyRow.Add(sov);
            currencyRow.Add(CosmicUi.ResourceChip(CosmicTheme.IconCrystalDust, "+0 Pó de Cristal", "Pó de Cristal", CosmicTheme.Cyan, out _dustLabel, ResourceIconSize));
            _modalCard.Add(currencyRow);

            // Itens: até 3 linhas visíveis; acima disso rola (o painel não cresce para o centro da tela).
            _itemsContainer = new ScrollView(ScrollViewMode.Vertical) { name = "ChestItems" };
            _itemsContainer.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _itemsContainer.style.marginTop = CosmicTheme.Space12;
            _itemsContainer.style.maxHeight = MaxVisibleRows * (ItemIconSize + 2f * CosmicTheme.Space8 + CosmicTheme.Space8);
            _itemsContainer.contentContainer.style.paddingLeft = 10;
            _itemsContainer.contentContainer.style.paddingRight = 10;
            _itemsContainer.contentContainer.style.paddingTop = 8;
            _itemsContainer.contentContainer.style.paddingBottom = 2;
            _itemsContainer.contentViewport.style.overflow = Overflow.Visible;
            _modalCard.Add(_itemsContainer);

            _collectButton = CosmicUi.EnergyButton("✓ COLETAR LOOT E CONTINUAR", CosmicTheme.Gold, () =>
            {
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.7f);
                Close();
            }, 42f);
            _collectButton.name = "ChestCollect";
            _collectButton.style.alignSelf = Align.Center;
            _collectButton.style.minWidth = 280;
            _collectButton.style.marginTop = CosmicTheme.Space12;
            _modalCard.Add(_collectButton);

            _panelRoot.Add(_modalCard);
        }

        private void RebuildItemCards(List<RolledDropResult> drops)
        {
            if (_itemsContainer == null) return;
            _itemsContainer.Clear();
            if (drops == null || drops.Count == 0) { _itemsContainer.style.display = DisplayStyle.None; return; }
            _itemsContainer.style.display = DisplayStyle.Flex;

            int row = 0;
            for (int i = 0; i < drops.Count; i++)
            {
                var d = drops[i];
                if (d == null) continue;
                var def = ItemCatalog.Get(d.ItemId);
                string itemName = def != null ? def.Name : d.ItemId;
                string itemDesc = def != null && !string.IsNullOrWhiteSpace(def.SpecialEffect)
                    ? def.SpecialEffect
                    : (def?.Description ?? "Item obtido do Baú do Tesouro.");
                Color rarityCol = CosmicTheme.RarityColor(d.RarityTier);

                var card = new VisualElement { name = "ChestItemRow" };
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.paddingTop = CosmicTheme.Space8;
                card.style.paddingBottom = CosmicTheme.Space8;
                card.style.paddingLeft = CosmicTheme.Space8;
                card.style.paddingRight = CosmicTheme.Space12;
                card.style.marginBottom = CosmicTheme.Space8;
                var rowSkin = CosmicSkin.Attach(card, CosmicSurface.Badge, rarityCol);
                rowSkin.Chamfer = 12f;
                rowSkin.GlowPad = 8f;

                // Miniatura 2D real do item, grande, num slot mágico com o brilho da raridade.
                var slot = CosmicUi.ItemSlot(LoadItemThumbnail(def, d.ItemId), d.RarityTier, ItemIconSize);
                slot.style.marginRight = CosmicTheme.Space12;
                card.Add(slot);

                var infoCol = new VisualElement();
                infoCol.style.flexGrow = 1;
                infoCol.style.flexShrink = 1;
                infoCol.style.flexDirection = FlexDirection.Column;

                var topLine = new VisualElement();
                topLine.style.flexDirection = FlexDirection.Row;
                topLine.style.alignItems = Align.Center;
                topLine.style.flexWrap = Wrap.Wrap;

                var nameLbl = new Label(d.Quantity > 1 ? $"{d.Quantity}× {itemName}" : itemName);
                nameLbl.style.fontSize = 16;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = Color.Lerp(rarityCol, Color.white, 0.25f);
                nameLbl.style.textShadow = CosmicUi.Glow(rarityCol, 7f, 0.6f);
                nameLbl.style.marginRight = CosmicTheme.Space8;
                nameLbl.style.marginTop = nameLbl.style.marginBottom = 0;
                topLine.Add(nameLbl);

                var tier = CosmicUi.Badge(MonsterBestiaryCodex.GetRarityTierLabel(d.RarityTier), rarityCol, out _, 10);
                tier.style.paddingTop = tier.style.paddingBottom = 2;
                tier.style.paddingLeft = tier.style.paddingRight = 8;
                topLine.Add(tier);
                infoCol.Add(topLine);

                var descLbl = new Label(itemDesc);
                descLbl.style.fontSize = 12;
                descLbl.style.color = CosmicTheme.TextBody;
                descLbl.style.whiteSpace = WhiteSpace.Normal;
                descLbl.style.marginTop = CosmicTheme.Space4;
                infoCol.Add(descLbl);

                card.Add(infoCol);
                _itemsContainer.Add(card);
                CosmicUi.EnterAnimation(card, 120f + row * CosmicTheme.StaggerMs, -10f);
                row++;
            }
            // Até 3 linhas a aura das linhas pode vazar; acima disso o viewport recorta para rolar.
            var ov = row <= MaxVisibleRows ? Overflow.Visible : Overflow.Hidden;
            _itemsContainer.style.overflow = ov;
            _itemsContainer.contentViewport.style.overflow = ov;
            // Sem barra de rolagem quando tudo cabe (nada de trilho neon solto ao lado de 2–3 itens).
            _itemsContainer.verticalScrollerVisibility = row <= MaxVisibleRows ? ScrollerVisibility.Hidden : ScrollerVisibility.Auto;
        }

        /// <summary>Texto do selo sem o símbolo de texto inicial (★ ✦ ◆ ● ○): o selo já tem cor/brilho da faixa.</summary>
        public static string BadgeDisplayText(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.TrimStart('★', '✦', '◆', '●', '○', ' ');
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
