using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel Oficial do Livro Bestiário (Códice de Criaturas — 100% 2D ultra-leve):
    /// - Exibe os 44 monstros organizados pelos 11 planetas do jogo
    /// - Monstro NÃO descoberto (Kills == 0): exibe a silhueta escura exclusiva daquele monstro
    ///   (tirando as cores da imagem real em `<speciesId>_silhouette` ou tint preto + `?` luminoso)
    ///   e oculta TODAS as informações (`???`)
    /// - Monstro DESCOBERTO (Kills >= 1): revela a imagem 2D real colorida, nome, planeta, nível médio,
    ///   Tier com destaque colorido, fraquezas/vantagens, abates e tabela completa de drops com `%`!
    /// </summary>
    public sealed class BestiaryCodexPanel : MonoBehaviour
    {
        private UIThemeAndPanelManager _ui;
        private BestiaryDiscoveryState _bestiaryState;

        private Label _progressLabel;
        private VisualElement _gridContainer;
        private VisualElement _detailContainer;
        private readonly Dictionary<string, Button> _filterButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private string _activePlanetFilter = "ALL";
        private string _selectedSpeciesId = "";
        private bool _showConcept3D = true;

        private static readonly Dictionary<string, Texture2D> BestiaryTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public void Initialize(UIThemeAndPanelManager uiManager, BestiaryDiscoveryState discoveryState = null)
        {
            _ui = uiManager;
            _ui.EnsureInitialized();
            _bestiaryState = discoveryState ?? new BestiaryDiscoveryState();
            BuildPanel();
        }

        public void BindDiscoveryState(BestiaryDiscoveryState discoveryState)
        {
            _bestiaryState = discoveryState ?? new BestiaryDiscoveryState();
            RefreshAll();
        }

        public void RefreshAll()
        {
            if (_gridContainer == null || _detailContainer == null) return;

            MonsterBestiaryCodex.EnsureInitialized();
            int total = MonsterBestiaryCodex.AllMonsters.Count;
            int found = _bestiaryState != null ? _bestiaryState.DiscoveredCount : 0;
            if (_progressLabel != null)
                _progressLabel.text = $"LIVRO BESTIÁRIO DE ANU · DESCOBERTOS: {found} / {total} ({(total > 0 ? Mathf.RoundToInt((found * 100f) / total) : 0)}%)";

            RebuildGrid();
            RebuildDetailPanel();
        }

        private void BuildPanel()
        {
            var overlay = new VisualElement();
            overlay.AddToClassList("pd-modal-backdrop");
            overlay.pickingMode = PickingMode.Position;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;

            var window = new VisualElement();
            window.AddToClassList("pd-glass");
            window.style.width = Length.Percent(94);
            window.style.maxWidth = 1280;
            window.style.height = Length.Percent(90);
            window.style.maxHeight = 790;
            _ui.ApplyArtIfPresent(window, "frame_panel_main");

            // Cabeçalho com Ícone Oficial do Livro Bestiário
            var header = new VisualElement();
            header.AddToClassList("pd-panel-header");

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;

            Texture2D bookIconTex = LoadBestiaryTexture(MonsterBestiaryCodex.BestiaryBookIconPath);
            if (bookIconTex != null)
            {
                var bookIcon = new Image { image = bookIconTex, scaleMode = ScaleMode.ScaleToFit };
                bookIcon.style.width = 48;
                bookIcon.style.height = 48;
                bookIcon.style.marginRight = 12;
                titleRow.Add(bookIcon);
            }

            var titleBox = new VisualElement();
            var title = new Label("CÓDICE BESTIÁRIO — CRIATURAS, CONCEITOS 3D & DROPS");
            title.AddToClassList("pd-title");
            title.style.fontSize = 21;
            _progressLabel = new Label($"LIVRO BESTIÁRIO DE ANU · DESCOBERTOS: 0 / {MonsterBestiaryCodex.AllMonsters.Count}");
            _progressLabel.AddToClassList("pd-subtitle");
            titleBox.Add(title);
            titleBox.Add(_progressLabel);
            titleRow.Add(titleBox);

            var closeBtn = new Button(() => _ui.CloseAll()) { text = "FECHAR ✕" };
            closeBtn.AddToClassList("pd-btn-neutral");
            header.Add(titleRow);
            header.Add(closeBtn);
            window.Add(header);

            // Barra de Filtros por Planeta
            var filterRow = new ScrollView(ScrollViewMode.Horizontal);
            filterRow.style.height = 38;
            filterRow.style.marginBottom = 10;
            filterRow.contentContainer.style.flexDirection = FlexDirection.Row;

            MonsterBestiaryCodex.EnsureInitialized();
            var filters = new (string id, string label)[]
            {
                ("ALL", $"Todos ({MonsterBestiaryCodex.AllMonsters.Count})"),
                ("planet_terra_verde", "01. Terra Nova"),
                ("planet_khardun", "02. Khar-Dûn"),
                ("planet_oceania", "03. Vael-Mora"),
                ("planet_ferrum", "04. Ferrum-IX"),
                ("planet_cristal", "05. Aetherion"),
                ("planet_vulcan", "06. Pyros IV"),
                ("planet_duna", "07. Kharak Duna"),
                ("planet_vyr", "08. Selva Vyr"),
                ("planet_fenda", "09. Fenda"),
                ("planet_eclipse", "10. Eclipse"),
                ("planet_anu_core", "11. Coração ANU")
            };

            _filterButtons.Clear();
            foreach (var f in filters)
            {
                string fid = f.id;
                var fBtn = new Button(() =>
                {
                    _activePlanetFilter = fid;
                    RefreshFilterButtonStyles();
                    RebuildGrid();
                }) { text = f.label };
                fBtn.AddToClassList(fid == "ALL" ? "pd-btn-gold" : "pd-btn-neutral");
                fBtn.style.height = 28;
                fBtn.style.fontSize = 11;
                fBtn.style.marginRight = 5;
                _filterButtons[fid] = fBtn;
                filterRow.Add(fBtn);
            }
            window.Add(filterRow);

            // Corpo Dividido: Esquerda = Grade 2D de Monstros | Direita = Conceito 3D, Ficha Detalhada & Tabela de Drops
            var split = new VisualElement();
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;

            var leftScroll = new ScrollView(ScrollViewMode.Vertical);
            leftScroll.style.flexGrow = 1;
            leftScroll.style.marginRight = 14;
            _gridContainer = new VisualElement();
            _gridContainer.style.flexDirection = FlexDirection.Row;
            _gridContainer.style.flexWrap = Wrap.Wrap;
            leftScroll.Add(_gridContainer);

            var rightScroll = new ScrollView(ScrollViewMode.Vertical);
            rightScroll.style.width = 450;
            rightScroll.style.flexShrink = 0;
            rightScroll.AddToClassList("pd-card");
            rightScroll.style.paddingLeft = 14;
            rightScroll.style.paddingRight = 14;
            rightScroll.style.paddingTop = 12;
            rightScroll.style.paddingBottom = 12;
            _detailContainer = new VisualElement();
            rightScroll.Add(_detailContainer);

            split.Add(leftScroll);
            split.Add(rightScroll);
            window.Add(split);

            overlay.Add(window);
            _ui.RegisterPanel(ExclusivePanelId.BestiaryCodex, overlay);
            RefreshAll();
        }

        private void RefreshFilterButtonStyles()
        {
            foreach (var kv in _filterButtons)
            {
                bool active = string.Equals(kv.Key, _activePlanetFilter, StringComparison.OrdinalIgnoreCase);
                kv.Value.RemoveFromClassList("pd-btn-gold");
                kv.Value.RemoveFromClassList("pd-btn-neutral");
                kv.Value.AddToClassList(active ? "pd-btn-gold" : "pd-btn-neutral");
            }
        }

        private void RebuildGrid()
        {
            if (_gridContainer == null) return;
            _gridContainer.Clear();

            var list = string.Equals(_activePlanetFilter, "ALL", StringComparison.OrdinalIgnoreCase)
                ? MonsterBestiaryCodex.AllMonsters
                : MonsterBestiaryCodex.GetMonstersForPlanet(_activePlanetFilter);

            if (string.IsNullOrEmpty(_selectedSpeciesId) && list.Count > 0)
                _selectedSpeciesId = list[0].SpeciesId;

            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                bool discovered = _bestiaryState != null && _bestiaryState.IsDiscovered(m.SpeciesId);
                bool selected = string.Equals(_selectedSpeciesId, m.SpeciesId, StringComparison.OrdinalIgnoreCase);

                Color borderColor = selected
                    ? new Color(0.28f, 0.96f, 1.00f, 1f)
                    : (discovered ? SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier) : new Color(0.26f, 0.31f, 0.40f, 0.85f));

                var cardBtn = new Button(() =>
                {
                    _selectedSpeciesId = m.SpeciesId;
                    RebuildGrid();
                    RebuildDetailPanel();
                });
                cardBtn.style.width = 166;
                cardBtn.style.height = 178;
                cardBtn.style.marginRight = 8;
                cardBtn.style.marginBottom = 8;
                cardBtn.style.paddingLeft = 6;
                cardBtn.style.paddingRight = 6;
                cardBtn.style.paddingTop = 8;
                cardBtn.style.paddingBottom = 6;
                cardBtn.style.flexDirection = FlexDirection.Column;
                cardBtn.style.alignItems = Align.Center;
                cardBtn.style.justifyContent = Justify.FlexStart;
                cardBtn.style.backgroundColor = discovered
                    ? new Color(0.06f, 0.10f, 0.18f, 0.94f)
                    : new Color(0.03f, 0.04f, 0.07f, 0.96f);
                cardBtn.style.borderTopLeftRadius = 8;
                cardBtn.style.borderTopRightRadius = 8;
                cardBtn.style.borderBottomLeftRadius = 8;
                cardBtn.style.borderBottomRightRadius = 8;
                float bw = selected ? 3f : (discovered ? 2f : 1.5f);
                cardBtn.style.borderTopWidth = bw; cardBtn.style.borderBottomWidth = bw;
                cardBtn.style.borderLeftWidth = bw; cardBtn.style.borderRightWidth = bw;
                cardBtn.style.borderTopColor = borderColor; cardBtn.style.borderBottomColor = borderColor;
                cardBtn.style.borderLeftColor = borderColor; cardBtn.style.borderRightColor = borderColor;

                // Retrato 2D (ou Silhueta Escura exclusiva + ? se não descoberto!)
                var portrait = BuildMonsterPortraitElement(m, discovered, 96);
                portrait.style.marginBottom = 6;
                cardBtn.Add(portrait);

                var nameLbl = new Label(discovered ? m.Name : "???");
                nameLbl.style.fontSize = 11;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.color = discovered ? Color.white : new Color(0.50f, 0.56f, 0.66f);
                nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                nameLbl.style.whiteSpace = WhiteSpace.Normal;
                cardBtn.Add(nameLbl);

                var subLbl = new Label(discovered ? $"{m.LevelRangeLabel} · {MonsterBestiaryCodex.GetMonsterTierLabel(m.Tier)}" : "???");
                subLbl.style.fontSize = 9;
                subLbl.style.color = discovered ? SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier) : new Color(0.38f, 0.44f, 0.54f);
                subLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                cardBtn.Add(subLbl);

                _gridContainer.Add(cardBtn);
            }
        }

        private void RebuildDetailPanel()
        {
            if (_detailContainer == null) return;
            _detailContainer.Clear();

            var m = MonsterBestiaryCodex.GetMonster(_selectedSpeciesId);
            if (m == null)
            {
                _detailContainer.Add(new Label("Selecione uma criatura para inspecionar."));
                return;
            }

            bool discovered = (_bestiaryState != null && _bestiaryState.IsDiscovered(m.SpeciesId))
                              || DevModeController.IsDevModeEnabled;
            int kills = _bestiaryState != null ? _bestiaryState.GetKillCount(m.SpeciesId) : 0;

            // Ao clicar no monstro: exibe o Conceito 3D oficial (referencias_3d) com alternância p/ Retrato 2D!
            Texture2D concept3DTex = discovered ? LoadBestiaryTexture(m.Concept3DResourcePath) : null;
            bool showingConcept3D = discovered && _showConcept3D && concept3DTex != null;

            if (showingConcept3D)
            {
                var conceptFrame = new VisualElement();
                conceptFrame.style.width = Length.Percent(100);
                conceptFrame.style.height = 286;
                conceptFrame.style.marginBottom = 8;
                conceptFrame.style.alignItems = Align.Center;
                conceptFrame.style.justifyContent = Justify.Center;
                conceptFrame.style.overflow = Overflow.Hidden;
                conceptFrame.style.backgroundColor = new Color(0.05f, 0.08f, 0.14f, 0.96f);
                PDDesignSystem.SetUniformBorder(conceptFrame, 1.5f, PDDesignSystem.GoldBorder);
                PDDesignSystem.SetUniformRadius(conceptFrame, 10);

                var cImg = new Image { image = concept3DTex, scaleMode = ScaleMode.ScaleToFit };
                cImg.style.width = Length.Percent(100);
                cImg.style.height = Length.Percent(100);
                conceptFrame.Add(cImg);

                var badge3d = new Label("CONCEITO 3D OFICIAL");
                badge3d.style.position = Position.Absolute;
                badge3d.style.top = 8;
                badge3d.style.left = 8;
                badge3d.style.fontSize = 10;
                badge3d.style.unityFontStyleAndWeight = FontStyle.Bold;
                badge3d.style.color = PDDesignSystem.GoldTitle;
                badge3d.style.backgroundColor = new Color(0.03f, 0.05f, 0.11f, 0.88f);
                PDDesignSystem.SetPadding(badge3d, 3, 8);
                PDDesignSystem.SetUniformRadius(badge3d, 5);
                PDDesignSystem.SetUniformBorder(badge3d, 1f, PDDesignSystem.GoldBorder);
                conceptFrame.Add(badge3d);

                _detailContainer.Add(conceptFrame);
            }
            else
            {
                var bigPortrait = BuildMonsterPortraitElement(m, discovered, 220);
                bigPortrait.style.alignSelf = Align.Center;
                bigPortrait.style.marginBottom = 8;
                _detailContainer.Add(bigPortrait);
            }

            // Botões de alternância Conceito 3D ↔ Retrato 2D (quando a criatura possui conceito 3D instalado)
            if (discovered && concept3DTex != null)
            {
                var viewToggleRow = new VisualElement();
                viewToggleRow.style.flexDirection = FlexDirection.Row;
                viewToggleRow.style.justifyContent = Justify.Center;
                viewToggleRow.style.marginBottom = 10;

                var btn3d = new Button(() =>
                {
                    _showConcept3D = true;
                    RebuildDetailPanel();
                }) { text = "✦ CONCEITO 3D" };
                btn3d.AddToClassList(_showConcept3D ? "pd-btn-gold" : "pd-btn-neutral");
                btn3d.style.height = 28;
                btn3d.style.fontSize = 11;
                btn3d.style.marginRight = 6;

                var btn2d = new Button(() =>
                {
                    _showConcept3D = false;
                    RebuildDetailPanel();
                }) { text = "RETRATO 2D" };
                btn2d.AddToClassList(!_showConcept3D ? "pd-btn-gold" : "pd-btn-neutral");
                btn2d.style.height = 28;
                btn2d.style.fontSize = 11;

                viewToggleRow.Add(btn3d);
                viewToggleRow.Add(btn2d);
                _detailContainer.Add(viewToggleRow);
            }

            if (!discovered)
            {
                var unkTitle = new Label("CRIATURA DESCONHECIDA (???)");
                unkTitle.AddToClassList("pd-title");
                unkTitle.style.fontSize = 18;
                unkTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
                _detailContainer.Add(unkTitle);

                var unkMeta = new Label("Planeta: ???   ·   Nível: ???   ·   Tier: ???");
                unkMeta.AddToClassList("pd-subtitle");
                unkMeta.style.unityTextAlign = TextAnchor.MiddleCenter;
                unkMeta.style.marginBottom = 12;
                _detailContainer.Add(unkMeta);

                var lockBox = new VisualElement();
                lockBox.style.paddingLeft = 12; lockBox.style.paddingRight = 12;
                lockBox.style.paddingTop = 10; lockBox.style.paddingBottom = 10;
                lockBox.style.backgroundColor = new Color(0.05f, 0.08f, 0.14f, 0.92f);
                lockBox.style.borderTopLeftRadius = 8; lockBox.style.borderTopRightRadius = 8;
                lockBox.style.borderBottomLeftRadius = 8; lockBox.style.borderBottomRightRadius = 8;
                var lockTxt = new Label("Nenhuma informação revelada ainda.\n\nDerrote esta criatura pelo menos 1 vez em combate para desbloquear sua imagem, fraquezas elementais e tabela completa de drops!");
                lockTxt.style.fontSize = 12;
                lockTxt.style.color = new Color(0.70f, 0.80f, 0.92f);
                lockTxt.style.whiteSpace = WhiteSpace.Normal;
                lockTxt.style.unityTextAlign = TextAnchor.MiddleCenter;
                lockBox.Add(lockTxt);
                _detailContainer.Add(lockBox);
                return;
            }

            // Criatura DESCOBERTA (Kills >= 1): revela TUDO!
            Color tierCol = SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier);

            var title = new Label(m.IsBoss ? $"★ {m.Name} (CHEFE)" : m.Name);
            title.AddToClassList("pd-title");
            title.style.fontSize = 19;
            title.style.color = tierCol;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            _detailContainer.Add(title);

            var meta = new Label($"{m.PlanetDisplayName}  ·  {m.LevelRangeLabel}  ·  {MonsterBestiaryCodex.GetMonsterTierLabel(m.Tier)}");
            meta.style.fontSize = 11;
            meta.style.unityFontStyleAndWeight = FontStyle.Bold;
            meta.style.color = Color.white;
            meta.style.unityTextAlign = TextAnchor.MiddleCenter;
            meta.style.marginBottom = 6;
            _detailContainer.Add(meta);

            var statsRow = new Label($"Resistência: {m.StrongElement} (-30%)   |   Fraqueza: {m.WeakElement} (+45%)   |   Abatidos: {kills}×");
            statsRow.style.fontSize = 11;
            statsRow.style.color = new Color(0.45f, 0.90f, 1.00f);
            statsRow.style.unityTextAlign = TextAnchor.MiddleCenter;
            statsRow.style.marginBottom = 8;
            _detailContainer.Add(statsRow);

            var lore = new Label(m.HabitatNote);
            lore.style.fontSize = 11;
            lore.style.color = new Color(0.76f, 0.84f, 0.92f);
            lore.style.whiteSpace = WhiteSpace.Normal;
            lore.style.unityTextAlign = TextAnchor.MiddleCenter;
            lore.style.marginBottom = 12;
            _detailContainer.Add(lore);

            var dropTitle = new Label("TABELA DE POSSÍVEIS DROPS (CHANCE REAL %)");
            dropTitle.style.fontSize = 12;
            dropTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            dropTitle.style.color = new Color(1.00f, 0.85f, 0.36f);
            dropTitle.style.marginBottom = 6;
            _detailContainer.Add(dropTitle);

            foreach (var d in m.Drops)
            {
                var def = ItemCatalog.Get(d.ItemId);
                EquipmentRarityTier dTier = MonsterBestiaryCodex.ResolveDropTier(d);
                Color dCol = SplitCharacterModalPanel.GetTierHighlightColor(dTier);

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 5;
                row.style.paddingLeft = 6; row.style.paddingRight = 8;
                row.style.paddingTop = 4; row.style.paddingBottom = 4;
                row.style.borderTopLeftRadius = 5; row.style.borderTopRightRadius = 5;
                row.style.borderBottomLeftRadius = 5; row.style.borderBottomRightRadius = 5;
                row.style.backgroundColor = new Color(dCol.r * 0.14f, dCol.g * 0.14f, dCol.b * 0.14f, 0.90f);
                row.style.borderLeftWidth = 3f; row.style.borderLeftColor = dCol;
                row.style.borderTopWidth = 1f; row.style.borderTopColor = dCol;
                row.style.borderRightWidth = 1f; row.style.borderRightColor = dCol;
                row.style.borderBottomWidth = 1f; row.style.borderBottomColor = dCol;

                var leftPart = new VisualElement();
                leftPart.style.flexDirection = FlexDirection.Row;
                leftPart.style.alignItems = Align.Center;
                Texture2D itemTex = SplitCharacterModalPanel.ResolveItemIconTexture(d.ItemId);
                if (itemTex != null)
                {
                    var ic = new Image { image = itemTex, scaleMode = ScaleMode.ScaleToFit };
                    ic.style.width = 24;
                    ic.style.height = 24;
                    ic.style.marginRight = 6;
                    leftPart.Add(ic);
                }

                string qtyLabel = d.MaxQty > d.MinQty ? $"{d.MinQty}–{d.MaxQty}× " : "";
                var itemLbl = new Label($"{qtyLabel}{(def != null ? def.Name : d.ItemId)}");
                itemLbl.style.fontSize = 11;
                itemLbl.style.color = Color.white;
                leftPart.Add(itemLbl);

                var pctLbl = new Label($"{Mathf.RoundToInt(d.DropChance * 100f)}%");
                pctLbl.style.fontSize = 11;
                pctLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                pctLbl.style.color = dCol;

                row.Add(leftPart);
                row.Add(pctLbl);
                _detailContainer.Add(row);
            }
        }

        /// <summary>
        /// Constrói o retrato 2D leve de qualquer monstro:
        /// - Se DESCOBERTO: mostra a imagem 2D real colorida (`Textures/UI/Bestiary/<speciesId>`)
        /// - Se NÃO DESCOBERTO: usa a silhueta 1-para-1 exata daquele monstro (`<speciesId>_silhouette`
        ///   ou a própria imagem real escurecida em silhueta preta pura) + `?` luminoso centralizado!
        /// </summary>
        public static VisualElement BuildMonsterPortraitElement(BestiaryMonsterEntry monster, bool discovered, float size)
        {
            var box = new VisualElement();
            box.style.width = size;
            box.style.height = size;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.position = Position.Relative;
            box.style.overflow = Overflow.Hidden;
            box.style.borderTopLeftRadius = 8;
            box.style.borderTopRightRadius = 8;
            box.style.borderBottomLeftRadius = 8;
            box.style.borderBottomRightRadius = 8;
            box.style.backgroundColor = new Color(0.02f, 0.04f, 0.08f, 0.96f);

            if (monster == null) return box;

            if (discovered)
            {
                Texture2D realTex = LoadBestiaryTexture(monster.PortraitResourcePath);
                if (realTex != null)
                {
                    var img = new Image { image = realTex, scaleMode = ScaleMode.ScaleToFit };
                    img.style.width = Length.Percent(100);
                    img.style.height = Length.Percent(100);
                    box.Add(img);
                }
                else
                {
                    // Fallback limpo em 2D enquanto a imagem do monstro ainda está sendo gerada
                    var badge = new Label(monster.IsBoss ? "★" : "◆");
                    badge.style.fontSize = Mathf.Max(18, Mathf.RoundToInt(size * 0.42f));
                    badge.style.color = SplitCharacterModalPanel.GetTierHighlightColor(monster.AsEquipmentTier);
                    badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                    box.Add(badge);
                }
                return box;
            }

            // NÃO DESCOBERTO: 1-para-1 Silhueta Escura exclusiva daquele monstro + "?" luminoso!
            Texture2D perMonsterSil = LoadBestiaryTexture($"{monster.PortraitResourcePath}_silhouette");
            if (perMonsterSil != null)
            {
                var silImg = new Image { image = perMonsterSil, scaleMode = ScaleMode.ScaleToFit };
                silImg.style.width = Length.Percent(100);
                silImg.style.height = Length.Percent(100);
                box.Add(silImg);
            }
            else
            {
                Texture2D realTex = LoadBestiaryTexture(monster.PortraitResourcePath);
                if (realTex != null)
                {
                    // Tira 100% das cores da imagem real transformando o próprio monstro em silhueta escura!
                    var darkImg = new Image { image = realTex, scaleMode = ScaleMode.ScaleToFit };
                    darkImg.style.width = Length.Percent(100);
                    darkImg.style.height = Length.Percent(100);
                    darkImg.tintColor = new Color(0.04f, 0.05f, 0.09f, 1.0f);
                    box.Add(darkImg);
                }
                else
                {
                    Texture2D fallbackSil = LoadBestiaryTexture(MonsterBestiaryCodex.UnknownSilhouettePath);
                    if (fallbackSil != null)
                    {
                        var fbImg = new Image { image = fallbackSil, scaleMode = ScaleMode.ScaleToFit };
                        fbImg.style.width = Length.Percent(100);
                        fbImg.style.height = Length.Percent(100);
                        box.Add(fbImg);
                    }
                }
            }

            // Ponto de Interrogação "?" ciano-dourado centralizado dentro da silhueta escura
            var qMark = new Label("?");
            qMark.style.position = Position.Absolute;
            qMark.style.fontSize = Mathf.Max(22, Mathf.RoundToInt(size * 0.48f));
            qMark.style.unityFontStyleAndWeight = FontStyle.Bold;
            qMark.style.color = new Color(0.32f, 0.90f, 1.00f, 0.95f);
            qMark.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 0f),
                blurRadius = 8f,
                color = new Color(0.98f, 0.82f, 0.32f, 0.85f)
            };
            qMark.pickingMode = PickingMode.Ignore;
            box.Add(qMark);
            return box;
        }

        private static Texture2D LoadBestiaryTexture(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (BestiaryTexCache.TryGetValue(path, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(path);
            BestiaryTexCache[path] = tex;
            return tex;
        }
    }
}
