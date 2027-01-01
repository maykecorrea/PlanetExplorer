using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel Oficial do Livro Bestiário (Códice de Criaturas — 100% 2D ultra-leve), na moldura cósmica neon:
    /// - Exibe os monstros organizados pelos 11 planetas do jogo (abas numa linha só; setas neon se faltar espaço)
    /// - Grade sob medida: 5 colunas e só linhas INTEIRAS visíveis (rolagem de uma linha por vez)
    /// - Monstro NÃO descoberto (Kills == 0): silhueta escura exclusiva + `?` luminoso e `???`
    /// - Monstro DESCOBERTO (Kills >= 1): imagem 2D real, nome, planeta, nível, Tier, fraquezas, abates e drops com `%`
    /// </summary>
    public sealed class BestiaryCodexPanel : MonoBehaviour
    {
        // Layout 100% responsivo: a janela ocupa uma fração da tela (com teto), a grade calcula as colunas
        // pela largura real do viewport e os cartões se esticam para preencher (uniformes, sem sobras).
        public const float MinCardWidth = 120f;
        public const float MaxCardWidth = 190f;
        public const float CardGap = 10f;
        public const float Pad = 16f;
        public const float HeaderHeight = 44f;
        public const float WindowWidthFraction = 0.92f;
        public const float WindowHeightFraction = 0.90f;
        public const float WindowMaxWidth = 1560f;
        public const float WindowMaxHeight = 1000f;
        /// <summary>Abaixo desta largura de janela a ficha da criatura vai para BAIXO da grade (layout empilhado).</summary>
        public const float StackedBelowWidth = 860f;
        public const float DetailMinWidth = 300f;
        public const float DetailMaxWidth = 470f;
        public const float CardExtraHeight = 62f;

        /// <summary>Quantas colunas cabem na largura útil da grade (mínimo 2).</summary>
        public static int ColumnsThatFit(float gridWidth)
        {
            int cols = Mathf.FloorToInt((gridWidth + CardGap) / (MinCardWidth + CardGap));
            return Mathf.Max(2, cols);
        }

        /// <summary>Largura de cada cartão para preencher exatamente a linha (limitada a <see cref="MaxCardWidth"/>).</summary>
        public static float CardWidthFor(float gridWidth, int columns)
        {
            if (columns < 1) columns = 1;
            float w = (gridWidth - (columns - 1) * CardGap) / columns;
            return Mathf.Clamp(Mathf.Floor(w), 64f, MaxCardWidth);
        }

        public static float CardHeightFor(float cardWidth) => Mathf.Round(Mathf.Clamp(cardWidth - 16f, 56f, 160f) + CardExtraHeight);

        /// <summary>Largura da ficha (lado a lado): ~34% da janela, entre o mínimo e o máximo.</summary>
        public static float DetailWidthFor(float windowWidth) => Mathf.Clamp(windowWidth * 0.34f, DetailMinWidth, DetailMaxWidth);

        private UIThemeAndPanelManager _ui;
        private BestiaryDiscoveryState _bestiaryState;

        private Label _progressLabel;
        private VisualElement _window;
        private ScrollView _gridScroll;
        private VisualElement _gridContainer;
        private ScrollView _detailScroll;
        private VisualElement _detailHost;
        private VisualElement _detailContainer;
        private VisualElement _tabsRow;
        private VisualElement _split;
        private readonly Dictionary<string, Button> _filterButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private string _activePlanetFilter = "ALL";
        private string _selectedSpeciesId = "";
        private bool _showConcept3D = true;
        private int _cols = -1;
        private float _cardW = -1f;
        private float _detailW = DetailMinWidth;
        private bool _stacked;
        private bool _responsiveApplied;

        public int VisibleColumns => _cols;
        public VisualElement Window => _window;

        private static readonly Dictionary<string, Texture2D> BestiaryTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public static readonly (string id, string label)[] PlanetFilters =
        {
            ("planet_terra_verde", "TERRA NOVA"),
            ("planet_khardun", "KHAR-DÛN"),
            ("planet_oceania", "VAEL-MORA"),
            ("planet_ferrum", "FERRUM-IX"),
            ("planet_cristal", "AETHERION"),
            ("planet_vulcan", "PYROS IV"),
            ("planet_duna", "KHARAK DUNA"),
            ("planet_vyr", "SELVA VYR"),
            ("planet_fenda", "FENDA"),
            ("planet_eclipse", "ECLIPSE"),
            ("planet_anu_core", "CORAÇÃO ANU")
        };

        public const string FilterStrategicMiniBosses = "STRATEGIC_MINIBOSSES";
        public const string FilterPlanetaryAaa = "PLANETARY_AAA";
        public const string FilterSpaceCosmic = "SPACE_COSMIC";

        public void Initialize(UIThemeAndPanelManager uiManager, BestiaryDiscoveryState discoveryState = null, bool deferBuild = false)
        {
            _ui = uiManager;
            _ui?.EnsureInitialized();
            _bestiaryState = discoveryState ?? new BestiaryDiscoveryState();
            if (!deferBuild)
                EnsurePanelBuilt();
        }

        public void EnsurePanelBuilt()
        {
            if (_gridContainer != null && _detailContainer != null) return;
            if (_ui == null) return;
            _ui.EnsureInitialized();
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
            var allCodex = MonsterBestiaryCodex.AllCodexEntries;
            int total = allCodex.Count;
            int found = Mathf.Clamp(MonsterBestiaryCodex.CountDiscoveredIn(_bestiaryState, allCodex), 0, total);
            int pct = Mathf.Clamp(MonsterBestiaryCodex.ComputeDiscoveryPercent(found, total), 0, 100);
            if (_progressLabel != null)
                _progressLabel.text = $"Livro Bestiário de ANU  ·  Descobertos: {found} / {total} ({pct}%)";

            RebuildGrid();
            RebuildDetailPanel();
        }

        private static Label NeonLabel(string text, float size, Color color, bool bold = false)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color;
            if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            return l;
        }

        private void BuildPanel()
        {
            var overlay = new VisualElement();
            overlay.AddToClassList("pd-modal-backdrop");
            overlay.pickingMode = PickingMode.Position;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.58f);
            var neonUss = Resources.Load<StyleSheet>(CosmicNeonTheme.UssResource);
            if (neonUss != null) overlay.styleSheets.Add(neonUss);

            // Janela: fração da tela com teto. Nada aqui tem altura/largura fixa em px → a moldura sempre abraça o conteúdo.
            var window = new VisualElement();
            _window = window;
            window.AddToClassList("pd-zoom-target");
            window.style.flexDirection = FlexDirection.Column;
            window.style.flexShrink = 1;
            window.style.width = Length.Percent(WindowWidthFraction * 100f);
            window.style.height = Length.Percent(WindowHeightFraction * 100f);
            window.style.maxWidth = WindowMaxWidth;
            window.style.maxHeight = WindowMaxHeight;
            window.style.minWidth = 320;
            window.style.minHeight = 300;
            CosmicNeonFrameElement.Wrap(window, CosmicNeonFrameElement.Mode.Panel);

            // ---------- cabeçalho: ícone + título/subtítulo à esquerda, FECHAR à direita ----------
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.minHeight = HeaderHeight;
            header.style.flexShrink = 0;

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.flexShrink = 1;
            titleRow.style.minWidth = 0;
            Texture2D bookIconTex = LoadBestiaryTexture(MonsterBestiaryCodex.BestiaryBookIconPath);
            if (bookIconTex != null)
            {
                var bookIcon = new Image { image = bookIconTex, scaleMode = ScaleMode.ScaleToFit };
                bookIcon.style.width = 40;
                bookIcon.style.height = 40;
                bookIcon.style.marginRight = 12;
                bookIcon.style.flexShrink = 0;
                titleRow.Add(bookIcon);
            }
            var titleBox = new VisualElement();
            titleBox.style.flexShrink = 1;
            titleBox.style.minWidth = 0;
            var title = NeonLabel("CÓDICE BESTIÁRIO", 20, CosmicNeonTheme.TextTitle, true);
            title.AddToClassList("pd-neon-title");
            _progressLabel = NeonLabel($"Livro Bestiário de ANU  ·  Descobertos: 0 / {MonsterBestiaryCodex.AllCodexEntries.Count} (0%)", 12, CosmicNeonTheme.TextMuted);
            _progressLabel.AddToClassList("pd-neon-subtitle");
            _progressLabel.style.marginTop = 2;
            _progressLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _progressLabel.style.overflow = Overflow.Hidden;
            _progressLabel.style.textOverflow = TextOverflow.Ellipsis;
            titleBox.Add(title);
            titleBox.Add(_progressLabel);
            titleRow.Add(titleBox);

            var closeBtn = new Button(() => _ui.CloseAll()) { text = "FECHAR  ✕" };
            closeBtn.AddToClassList("pd-neon-btn");
            closeBtn.style.color = new Color(0.89f, 0.93f, 1f);
            closeBtn.style.flexShrink = 0;
            closeBtn.style.marginLeft = 12;
            header.Add(titleRow);
            header.Add(closeBtn);
            window.Add(header);

            var underline = new CosmicNeonLineElement(10f);
            underline.style.marginTop = 12;
            underline.style.marginBottom = 10;
            underline.style.flexShrink = 0;
            window.Add(underline);

            // ---------- abas de planeta: quebram em 2+ linhas quando a janela é estreita (nunca vazam da moldura) ----------
            var tabsRow = new VisualElement();
            _tabsRow = tabsRow;
            tabsRow.style.flexDirection = FlexDirection.Row;
            tabsRow.style.flexWrap = Wrap.Wrap;
            tabsRow.style.alignItems = Align.Stretch;
            tabsRow.style.flexShrink = 0;
            tabsRow.style.marginBottom = 6;

            MonsterBestiaryCodex.EnsureInitialized();
            _filterButtons.Clear();
            AddTab("ALL", $"TODOS ({MonsterBestiaryCodex.AllCodexEntries.Count})");
            foreach (var f in PlanetFilters) AddTab(f.id, f.label);
            AddTab(FilterStrategicMiniBosses, $"MINI-BOSSES ({MonsterBestiaryCodex.StrategicMiniBossCodexEntries.Count})");
            AddTab(FilterPlanetaryAaa, $"PLANETÁRIOS ({MonsterBestiaryCodex.PlanetaryMonsterCodexEntries.Count})");
            AddTab(FilterSpaceCosmic, $"ESPACIAIS ({MonsterBestiaryCodex.SpaceMonsterCodexEntries.Count})");
            window.Add(tabsRow);

            // ---------- corpo: grade (rolagem recortada pela moldura) | ficha da criatura em vidro neon ----------
            var split = new VisualElement();
            _split = split;
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.flexShrink = 1;
            split.style.flexBasis = 0;
            split.style.minHeight = 0;
            split.style.overflow = Overflow.Hidden;

            _gridScroll = new ScrollView(ScrollViewMode.Vertical);
            _gridScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _gridScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _gridScroll.style.flexGrow = 1;
            _gridScroll.style.flexShrink = 1;
            _gridScroll.style.flexBasis = 0;
            _gridScroll.style.minWidth = 0;
            _gridScroll.style.minHeight = 0;
            _gridScroll.style.marginRight = Pad;
            _gridScroll.mouseWheelScrollSize = 70f;
            _gridContainer = new VisualElement();
            _gridContainer.style.flexDirection = FlexDirection.Row;
            _gridContainer.style.flexWrap = Wrap.Wrap;
            _gridContainer.style.alignContent = Align.FlexStart;
            _gridContainer.style.paddingTop = 2;
            _gridScroll.Add(_gridContainer);
            _gridScroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => OnGridGeometry());

            _detailHost = new VisualElement();
            _detailHost.style.width = _detailW;
            _detailHost.style.flexShrink = 0;
            _detailHost.style.minHeight = 0;
            _detailHost.style.overflow = Overflow.Hidden;
            CosmicNeonFrameElement.Wrap(_detailHost, CosmicNeonFrameElement.Mode.Card);
            _detailScroll = new ScrollView(ScrollViewMode.Vertical);
            _detailScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _detailScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _detailScroll.style.flexGrow = 1;
            _detailScroll.style.flexShrink = 1;
            _detailScroll.style.flexBasis = 0;
            _detailScroll.style.minHeight = 0;
            _detailScroll.style.paddingLeft = 18; _detailScroll.style.paddingRight = 12;
            _detailScroll.style.paddingTop = 18; _detailScroll.style.paddingBottom = 16;
            _detailContainer = new VisualElement();
            _detailContainer.style.flexShrink = 0;
            _detailScroll.Add(_detailContainer);
            _detailHost.Add(_detailScroll);

            split.Add(_gridScroll);
            split.Add(_detailHost);
            window.Add(split);

            overlay.Add(window);
            window.RegisterCallback<GeometryChangedEvent>(evt => ApplyResponsive(evt.newRect.width));
            _ui.RegisterPanel(ExclusivePanelId.BestiaryCodex, overlay);
            ApplyResponsive(1500f);
            RefreshFilterButtonStyles();
            RefreshAll();
        }

        private void AddTab(string fid, string label)
        {
            var fBtn = new Button(() =>
            {
                _activePlanetFilter = fid;
                if (_gridScroll != null) _gridScroll.scrollOffset = Vector2.zero;
                RefreshFilterButtonStyles();
                RebuildGrid();
                RebuildDetailPanel();
            }) { text = label };
            fBtn.AddToClassList("pd-neon-tab");
            fBtn.style.flexGrow = 1;
            fBtn.style.flexShrink = 0;
            fBtn.style.minHeight = 30;
            fBtn.style.paddingLeft = 10; fBtn.style.paddingRight = 10;
            fBtn.style.marginRight = 5;
            fBtn.style.marginBottom = 5;
            fBtn.style.letterSpacing = 0.5f;
            fBtn.style.whiteSpace = WhiteSpace.NoWrap;
            _filterButtons[fid] = fBtn;
            _tabsRow.Add(fBtn);
        }

        /// <summary>Adapta a ficha (lado a lado ou empilhada) e o tamanho do texto à largura real da janela.</summary>
        private void ApplyResponsive(float windowWidth)
        {
            if (_window == null || _split == null) return;
            if (windowWidth < 50f) windowWidth = 1500f;
            bool stacked = windowWidth < StackedBelowWidth;
            float dw = DetailWidthFor(windowWidth);
            bool changed = stacked != _stacked || (!stacked && !Mathf.Approximately(dw, _detailW));
            _stacked = stacked;
            _detailW = dw;
            if (!changed && _responsiveApplied) return;
            _responsiveApplied = true;

            if (stacked)
            {
                _split.style.flexDirection = FlexDirection.Column;
                _gridScroll.style.marginRight = 0;
                _gridScroll.style.marginBottom = 10;
                _gridScroll.style.flexBasis = 0;
                _gridScroll.style.flexGrow = 1.4f;
                _detailHost.style.width = Length.Percent(100);
                _detailHost.style.flexGrow = 1;
                _detailHost.style.flexBasis = 0;
                _detailHost.style.flexShrink = 1;
            }
            else
            {
                _split.style.flexDirection = FlexDirection.Row;
                _gridScroll.style.marginRight = Pad;
                _gridScroll.style.marginBottom = 0;
                _gridScroll.style.flexGrow = 1;
                _detailHost.style.width = dw;
                _detailHost.style.flexGrow = 0;
                _detailHost.style.flexBasis = StyleKeyword.Auto;
                _detailHost.style.flexShrink = 0;
            }
            RebuildDetailPanel();
        }

        /// <summary>Recalcula colunas/largura dos cartões quando o viewport da grade muda (qualquer resolução).</summary>
        private void OnGridGeometry()
        {
            if (_gridScroll == null) return;
            float vw = _gridScroll.contentViewport.layout.width;
            if (float.IsNaN(vw) || vw < 40f) return;
            int cols = ColumnsThatFit(vw);
            float cw = CardWidthFor(vw, cols);
            if (cols == _cols && Mathf.Abs(cw - _cardW) < 0.5f) return;
            _cols = cols;
            _cardW = cw;
            RebuildGrid();
        }

        private void RefreshFilterButtonStyles()
        {
            foreach (var kv in _filterButtons)
            {
                bool active = string.Equals(kv.Key, _activePlanetFilter, StringComparison.OrdinalIgnoreCase);
                kv.Value.EnableInClassList("pd-neon-tab--selected", active);
                kv.Value.style.color = active ? new Color(1f, 1f, 1f) : new Color(0.66f, 0.74f, 0.89f);
            }
        }

        private static IReadOnlyList<BestiaryMonsterEntry> ResolveFilteredMonsters(string filterId)
        {
            MonsterBestiaryCodex.EnsureInitialized();
            if (string.IsNullOrEmpty(filterId) || string.Equals(filterId, "ALL", StringComparison.OrdinalIgnoreCase))
                return MonsterBestiaryCodex.AllCodexEntries;
            if (string.Equals(filterId, FilterStrategicMiniBosses, StringComparison.OrdinalIgnoreCase))
                return MonsterBestiaryCodex.StrategicMiniBossCodexEntries;
            if (string.Equals(filterId, FilterPlanetaryAaa, StringComparison.OrdinalIgnoreCase))
                return MonsterBestiaryCodex.PlanetaryMonsterCodexEntries;
            if (string.Equals(filterId, FilterSpaceCosmic, StringComparison.OrdinalIgnoreCase))
                return MonsterBestiaryCodex.SpaceMonsterCodexEntries;

            var all = MonsterBestiaryCodex.AllCodexEntries;
            var filtered = new List<BestiaryMonsterEntry>();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i].PlanetId, filterId, StringComparison.OrdinalIgnoreCase))
                    filtered.Add(all[i]);
            }
            return filtered;
        }

        private void RebuildGrid()
        {
            if (_gridContainer == null) return;
            _gridContainer.Clear();

            var list = ResolveFilteredMonsters(_activePlanetFilter);

            bool selectedInList = false;
            if (!string.IsNullOrEmpty(_selectedSpeciesId))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (string.Equals(list[i].SpeciesId, _selectedSpeciesId, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedInList = true;
                        break;
                    }
                }
            }
            if (!selectedInList && list.Count > 0)
                _selectedSpeciesId = list[0].SpeciesId;

            float cardW = _cardW > 0f ? _cardW : MinCardWidth;
            int cols = _cols > 0 ? _cols : 5;
            float cardH = CardHeightFor(cardW);
            float portraitSize = Mathf.Clamp(cardW - 16f, 56f, 160f);
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                bool discovered = _bestiaryState != null && _bestiaryState.IsDiscovered(m.SpeciesId);
                bool selected = string.Equals(_selectedSpeciesId, m.SpeciesId, StringComparison.OrdinalIgnoreCase);

                var cardBtn = new Button(() =>
                {
                    _selectedSpeciesId = m.SpeciesId;
                    RebuildGrid();
                    RebuildDetailPanel();
                });
                cardBtn.AddToClassList("pd-neon-cell");
                cardBtn.EnableInClassList("pd-neon-cell--selected", selected);
                cardBtn.style.width = cardW;
                cardBtn.style.height = cardH;
                cardBtn.style.flexShrink = 0;
                cardBtn.style.overflow = Overflow.Hidden;
                cardBtn.style.marginRight = (i % cols) == cols - 1 ? 0f : CardGap;
                cardBtn.style.marginBottom = CardGap;
                cardBtn.style.paddingLeft = 8; cardBtn.style.paddingRight = 8;
                cardBtn.style.paddingTop = 8; cardBtn.style.paddingBottom = 8;
                cardBtn.style.color = Color.white;
                if (selected)
                {
                    // inline: o tema/Harmonize do botão não pode apagar o estado selecionado
                    var cy = CosmicNeonTheme.NeonCyan;
                    cardBtn.style.borderTopColor = cardBtn.style.borderBottomColor = cy;
                    cardBtn.style.borderLeftColor = cardBtn.style.borderRightColor = cy;
                    cardBtn.style.borderTopWidth = cardBtn.style.borderBottomWidth = 2f;
                    cardBtn.style.borderLeftWidth = cardBtn.style.borderRightWidth = 2f;
                    cardBtn.style.backgroundColor = new Color(0.068f, 0.068f, 0.068f, 0.94f);
                }

                var portrait = BuildMonsterPortraitElement(m, discovered, portraitSize);
                portrait.style.marginBottom = 6;
                portrait.style.flexShrink = 0;
                portrait.pickingMode = PickingMode.Ignore;
                cardBtn.Add(portrait);

                var nameLbl = NeonLabel(discovered ? m.Name : "???", 12, discovered ? Color.white : new Color(0.55f, 0.62f, 0.78f), true);
                nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
                nameLbl.style.overflow = Overflow.Hidden;
                nameLbl.style.textOverflow = TextOverflow.Ellipsis;
                nameLbl.style.alignSelf = Align.Stretch;
                nameLbl.style.minWidth = 0;
                nameLbl.pickingMode = PickingMode.Ignore;
                cardBtn.Add(nameLbl);

                var subLbl = NeonLabel(discovered ? $"{m.LevelRangeLabel} · {MonsterBestiaryCodex.GetMonsterTierLabel(m.Tier)}" : "não descoberto", 10,
                    discovered ? SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier) : new Color(0.36f, 0.44f, 0.60f));
                subLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                subLbl.style.marginTop = 2;
                subLbl.style.alignSelf = Align.Stretch;
                subLbl.style.whiteSpace = WhiteSpace.NoWrap;
                subLbl.style.overflow = Overflow.Hidden;
                subLbl.style.textOverflow = TextOverflow.Ellipsis;
                subLbl.pickingMode = PickingMode.Ignore;
                cardBtn.Add(subLbl);

                // filete de tier na base (só descobertos) — cor do raridade, sem poluir
                if (discovered)
                {
                    var tierLine = new VisualElement { pickingMode = PickingMode.Ignore };
                    tierLine.style.position = Position.Absolute;
                    tierLine.style.left = 12; tierLine.style.right = 12; tierLine.style.bottom = 0;
                    tierLine.style.height = 2;
                    tierLine.style.backgroundColor = SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier);
                    cardBtn.Add(tierLine);
                }

                _gridContainer.Add(cardBtn);
            }
        }

        private static VisualElement NeonChip(string text, Color color)
        {
            var chip = new VisualElement();
            chip.AddToClassList("pd-neon-chip");
            chip.style.marginRight = 6; chip.style.marginBottom = 6;
            chip.style.paddingLeft = 9; chip.style.paddingRight = 9;
            chip.style.paddingTop = 4; chip.style.paddingBottom = 4;
            var l = NeonLabel(text, 12, color, true);
            l.style.whiteSpace = WhiteSpace.Normal;
            chip.Add(l);
            return chip;
        }

        private static VisualElement SectionTitle(string text)
        {
            var box = new VisualElement();
            box.style.marginTop = 8;
            box.style.marginBottom = 10;
            var l = NeonLabel(text, 12, CosmicNeonTheme.TextAccent, true);
            l.AddToClassList("pd-neon-section");
            l.style.letterSpacing = 1.5f;
            box.Add(l);
            var line = new CosmicNeonLineElement(6f);
            line.style.marginTop = 4;
            box.Add(line);
            return box;
        }

        private void RebuildDetailPanel()
        {
            if (_detailContainer == null) return;
            _detailContainer.Clear();

            var m = MonsterBestiaryCodex.GetCodexEntry(_selectedSpeciesId);
            if (m == null)
            {
                _detailContainer.Add(NeonLabel("Selecione uma criatura para inspecionar.", 12, CosmicNeonTheme.TextBody));
                return;
            }

            bool discovered = (_bestiaryState != null && _bestiaryState.IsDiscovered(m.SpeciesId))
                              || DevModeController.IsDevModeEnabled;
            int kills = _bestiaryState != null ? _bestiaryState.GetKillCount(m.SpeciesId) : 0;

            Texture2D concept3DTex = discovered ? LoadBestiaryTexture(m.Concept3DResourcePath) : null;
            bool showingConcept3D = discovered && _showConcept3D && concept3DTex != null;

            var art = new VisualElement();
            float artH = Mathf.Clamp((_stacked ? 200f : _detailW * 0.62f), 150f, 300f);
            art.style.alignSelf = Align.Stretch;
            art.style.height = artH;
            art.style.flexShrink = 0;
            art.style.marginBottom = 14;
            art.style.alignItems = Align.Center;
            art.style.justifyContent = Justify.Center;
            art.style.overflow = Overflow.Hidden;
            art.style.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
            PDDesignSystem.SetUniformBorder(art, 1f, new Color(0.21f, 0.88f, 1f, 0.30f));
            PDDesignSystem.SetUniformRadius(art, 6);
            if (showingConcept3D)
            {
                var cImg = new Image { image = concept3DTex, scaleMode = ScaleMode.ScaleToFit };
                cImg.style.width = Length.Percent(100);
                cImg.style.height = Length.Percent(100);
                art.Add(cImg);
                var badge3d = NeonLabel("CONCEITO 3D OFICIAL", 9, CosmicNeonTheme.TextAccent, true);
                badge3d.style.position = Position.Absolute;
                badge3d.style.top = 8;
                badge3d.style.left = 8;
                badge3d.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 0.88f);
                PDDesignSystem.SetPadding(badge3d, 3, 8);
                PDDesignSystem.SetUniformRadius(badge3d, 4);
                PDDesignSystem.SetUniformBorder(badge3d, 1f, new Color(0.21f, 0.88f, 1f, 0.55f));
                art.Add(badge3d);
            }
            else
            {
                var bigPortrait = BuildMonsterPortraitElement(m, discovered, artH - 12f);
                art.Add(bigPortrait);
            }
            _detailContainer.Add(art);

            if (discovered && concept3DTex != null)
            {
                var viewToggleRow = new VisualElement();
                viewToggleRow.style.flexDirection = FlexDirection.Row;
                viewToggleRow.style.justifyContent = Justify.Center;
                viewToggleRow.style.marginBottom = 14;
                viewToggleRow.style.flexWrap = Wrap.Wrap;

                var btn3d = new Button(() => { _showConcept3D = true; RebuildDetailPanel(); }) { text = "CONCEITO 3D" };
                btn3d.AddToClassList("pd-neon-btn");
                btn3d.EnableInClassList("pd-neon-btn--on", _showConcept3D);
                btn3d.style.marginRight = 8;
                btn3d.style.marginBottom = 4;
                btn3d.style.color = Color.white;
                var btn2d = new Button(() => { _showConcept3D = false; RebuildDetailPanel(); }) { text = "RETRATO 2D" };
                btn2d.AddToClassList("pd-neon-btn");
                btn2d.EnableInClassList("pd-neon-btn--on", !_showConcept3D);
                btn2d.style.color = Color.white;
                viewToggleRow.Add(btn3d);
                viewToggleRow.Add(btn2d);
                _detailContainer.Add(viewToggleRow);
            }

            if (!discovered)
            {
                var unkTitle = NeonLabel("CRIATURA DESCONHECIDA", 18, CosmicNeonTheme.TextTitle, true);
                unkTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
                unkTitle.style.letterSpacing = 2f;
                unkTitle.style.whiteSpace = WhiteSpace.Normal;
                _detailContainer.Add(unkTitle);

                var chips = new VisualElement();
                chips.style.flexDirection = FlexDirection.Row;
                chips.style.justifyContent = Justify.Center;
                chips.style.flexWrap = Wrap.Wrap;
                chips.style.marginTop = 10;
                chips.style.marginBottom = 6;
                chips.Add(NeonChip("Planeta ???", CosmicNeonTheme.TextMuted));
                chips.Add(NeonChip("Nível ???", CosmicNeonTheme.TextMuted));
                chips.Add(NeonChip("Raridade ???", CosmicNeonTheme.TextMuted));
                _detailContainer.Add(chips);

                var lockTxt = NeonLabel("Nenhuma informação revelada ainda. Derrote esta criatura pelo menos 1 vez em combate para desbloquear a imagem, as fraquezas elementais e a tabela completa de drops.", 13, CosmicNeonTheme.TextBody);
                lockTxt.style.whiteSpace = WhiteSpace.Normal;
                lockTxt.style.paddingLeft = 8; lockTxt.style.paddingRight = 8;
                lockTxt.style.unityTextAlign = TextAnchor.MiddleCenter;
                lockTxt.style.marginTop = 10;
                _detailContainer.Add(lockTxt);
                return;
            }

            Color tierCol = SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier);
            var title = NeonLabel(m.IsBoss ? $"★ {m.Name} (CHEFE)" : m.Name, 20, tierCol, true);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.whiteSpace = WhiteSpace.Normal;
            _detailContainer.Add(title);

            var metaChips = new VisualElement();
            metaChips.style.flexDirection = FlexDirection.Row;
            metaChips.style.justifyContent = Justify.Center;
            metaChips.style.flexWrap = Wrap.Wrap;
            metaChips.style.marginTop = 10;
            metaChips.style.marginBottom = 8;
            metaChips.Add(NeonChip(m.PlanetDisplayName, Color.white));
            metaChips.Add(NeonChip(m.LevelRangeLabel, Color.white));
            metaChips.Add(NeonChip(MonsterBestiaryCodex.GetMonsterTierLabel(m.Tier), tierCol));
            if (m.Rank != MonsterCombatRank.Soldier)
                metaChips.Add(NeonChip(MonsterBestiaryCodex.GetMonsterRankLabel(m.Rank), tierCol));
            metaChips.Add(NeonChip($"Resiste: {ElementDisplayNames.Pt(m.StrongElement)} −30%", new Color(0.62f, 0.78f, 1f)));
            metaChips.Add(NeonChip($"Fraco: {ElementDisplayNames.Pt(m.WeakElement)} +45%", new Color(1f, 0.62f, 0.55f)));
            metaChips.Add(NeonChip($"Abatidos: {kills}×", CosmicNeonTheme.TextAccent));
            _detailContainer.Add(metaChips);

            var lore = NeonLabel(m.HabitatNote, 13, CosmicNeonTheme.TextBody);
            lore.style.paddingLeft = 6; lore.style.paddingRight = 6;
            lore.style.whiteSpace = WhiteSpace.Normal;
            lore.style.unityTextAlign = TextAnchor.MiddleCenter;
            lore.style.marginBottom = 16;
            _detailContainer.Add(lore);

            var skills = MonsterBestiaryCodex.GetSkillsForSpecies(m.SpeciesId);
            if (skills != null && skills.Count > 0)
            {
                _detailContainer.Add(SectionTitle("HABILIDADES · RECARGA & DICA"));
                for (int i = 0; i < skills.Count; i++)
                {
                    var sk = skills[i];
                    if (sk == null) continue;
                    Color skCol = tierCol;
                    if (!string.IsNullOrEmpty(sk.PrimaryHex) && ColorUtility.TryParseHtmlString(sk.PrimaryHex, out var parsedCol))
                        skCol = parsedCol;

                    var skRow = new VisualElement();
                    skRow.style.flexDirection = FlexDirection.Row;
                    skRow.style.alignItems = Align.FlexStart;
                    skRow.style.marginBottom = 7;
                    skRow.style.paddingLeft = 10; skRow.style.paddingRight = 10;
                    skRow.style.paddingTop = 6; skRow.style.paddingBottom = 6;
                    PDDesignSystem.SetUniformRadius(skRow, 4);
                    skRow.style.backgroundColor = new Color(0.024f + skCol.r * 0.06f, 0.024f + skCol.g * 0.06f, 0.024f + skCol.b * 0.06f, 0.88f);
                    skRow.style.borderLeftWidth = sk.IsUltimate ? 3f : 2f;
                    skRow.style.borderLeftColor = skCol;

                    Texture2D skTex = LoadBestiaryTexture(sk.IconResourcePath);
                    if (skTex != null)
                    {
                        var icWrap = new VisualElement();
                        icWrap.style.width = 30;
                        icWrap.style.height = 30;
                        icWrap.style.marginRight = 10;
                        icWrap.style.flexShrink = 0;
                        icWrap.style.overflow = Overflow.Hidden;
                        PDDesignSystem.SetUniformRadius(icWrap, 4);
                        PDDesignSystem.SetUniformBorder(icWrap, 1f, new Color(skCol.r, skCol.g, skCol.b, 0.72f));
                        var skImg = new Image { image = skTex, scaleMode = ScaleMode.ScaleToFit };
                        skImg.style.width = Length.Percent(100);
                        skImg.style.height = Length.Percent(100);
                        icWrap.Add(skImg);
                        skRow.Add(icWrap);
                    }

                    var skBody = new VisualElement();
                    skBody.style.flexGrow = 1;
                    skBody.style.flexShrink = 1;
                    skBody.style.minWidth = 0;

                    var skTop = new VisualElement();
                    skTop.style.flexDirection = FlexDirection.Row;
                    skTop.style.justifyContent = Justify.SpaceBetween;
                    skTop.style.alignItems = Align.Center;

                    string skTitle = sk.IsUltimate ? $"{sk.Name}  [SUPREMA]" : sk.Name;
                    var skNameLbl = NeonLabel(skTitle, 12, sk.IsUltimate ? new Color(1f, 0.86f, 0.42f) : Color.white, true);
                    skNameLbl.style.whiteSpace = WhiteSpace.Normal;
                    skNameLbl.style.flexShrink = 1;
                    skNameLbl.style.minWidth = 0;
                    skTop.Add(skNameLbl);

                    string cdTxt = sk.CastTimeSec > 0.05f
                        ? $"CD {sk.CooldownSec:0.#}s · {sk.CastTimeSec:0.0}s"
                        : $"CD {sk.CooldownSec:0.#}s";
                    var cdLbl = NeonLabel(cdTxt, 10, skCol, true);
                    cdLbl.style.marginLeft = 8;
                    cdLbl.style.flexShrink = 0;
                    skTop.Add(cdLbl);
                    skBody.Add(skTop);

                    if (!string.IsNullOrWhiteSpace(sk.CounterplayHint))
                    {
                        var hintLbl = NeonLabel($"Dica: {sk.CounterplayHint}", 11, CosmicNeonTheme.TextMuted);
                        hintLbl.style.whiteSpace = WhiteSpace.Normal;
                        hintLbl.style.marginTop = 2;
                        skBody.Add(hintLbl);
                    }

                    skRow.Add(skBody);
                    _detailContainer.Add(skRow);
                }
            }

            _detailContainer.Add(SectionTitle("POSSÍVEIS DROPS · CHANCE REAL"));

            if (m.Drops == null || m.Drops.Count == 0)
            {
                var emptyDrop = NeonLabel("Nenhum drop específico cadastrado para esta criatura.", 12, CosmicNeonTheme.TextMuted);
                emptyDrop.style.whiteSpace = WhiteSpace.Normal;
                emptyDrop.style.marginBottom = 8;
                _detailContainer.Add(emptyDrop);
                return;
            }

            foreach (var d in m.Drops)
            {
                var def = ItemCatalog.Get(d.ItemId);
                EquipmentRarityTier dTier = MonsterBestiaryCodex.ResolveDropTier(d);
                bool isBossDrop = dTier == EquipmentRarityTier.BossUnique || BossUniqueItemRules.IsBossExclusive(def);
                Color dCol = isBossDrop
                    ? new Color(BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB, 1f)
                    : SplitCharacterModalPanel.GetTierHighlightColor(dTier);
                Color bossGold = new Color(BossUniqueItemRules.GoldAccentR, BossUniqueItemRules.GoldAccentG, BossUniqueItemRules.GoldAccentB, 1f);

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 7;
                row.style.paddingLeft = 10; row.style.paddingRight = 10;
                row.style.paddingTop = 6; row.style.paddingBottom = 6;
                PDDesignSystem.SetUniformRadius(row, 4);
                row.style.backgroundColor = isBossDrop
                    ? new Color(BossUniqueItemRules.BgR, BossUniqueItemRules.BgG, BossUniqueItemRules.BgB, 0.92f)
                    : new Color(0.024f + dCol.r * 0.06f, 0.024f + dCol.g * 0.06f, 0.024f + dCol.b * 0.06f, 0.85f);
                row.style.borderLeftWidth = isBossDrop ? 3f : 2f; row.style.borderLeftColor = dCol;

                var leftPart = new VisualElement();
                leftPart.style.flexDirection = FlexDirection.Row;
                leftPart.style.alignItems = Align.Center;
                leftPart.style.flexShrink = 1;
                leftPart.style.minWidth = 0;
                Texture2D itemTex = SplitCharacterModalPanel.ResolveItemIconTexture(d.ItemId);
                if (itemTex != null)
                {
                    var ic = new Image { image = itemTex, scaleMode = ScaleMode.ScaleToFit };
                    ic.style.width = 28;
                    ic.style.height = 28;
                    ic.style.marginRight = 10;
                    ic.style.flexShrink = 0;
                    leftPart.Add(ic);
                }

                string qtyLabel = d.MaxQty > d.MinQty ? $"{d.MinQty}–{d.MaxQty}× " : "";
                string itemLabel = isBossDrop
                    ? $"{qtyLabel}{(def != null ? def.Name : d.ItemId)}  [{BossUniqueItemRules.TierBadgePt}]"
                    : $"{qtyLabel}{(def != null ? def.Name : d.ItemId)}";
                var dropName = NeonLabel(itemLabel, 12, isBossDrop ? bossGold : Color.white, isBossDrop);
                dropName.style.whiteSpace = WhiteSpace.Normal;
                dropName.style.flexShrink = 1;
                dropName.style.minWidth = 0;
                leftPart.Add(dropName);
                var pctLbl = NeonLabel($"{Mathf.RoundToInt(d.DropChance * 100f)}%", 13, isBossDrop ? bossGold : dCol, true);
                pctLbl.style.marginLeft = 8;
                pctLbl.style.flexShrink = 0;

                row.Add(leftPart);
                row.Add(pctLbl);
                _detailContainer.Add(row);
            }
        }

        /// <summary>
        /// Constrói o retrato 2D leve de qualquer monstro sem nunca deixar caixa vazia ou branca:
        /// - Se DESCOBERTO: imagem dedicada, fallback real da criatura, ou brasão tintado do Bestiário
        /// - Se NÃO DESCOBERTO: silhueta dedicada, arte real/fallback escurecida ou silhueta do brasão + `?` luminoso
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
            box.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);

            if (monster == null) return box;

            Color tierCol = SplitCharacterModalPanel.GetTierHighlightColor(monster.AsEquipmentTier);
            Texture2D realTex = LoadBestiaryTexture(monster.PortraitResourcePath);
            Texture2D speciesFallbackTex = realTex == null
                ? LoadBestiaryTexture(MonsterBestiaryCodex.ResolvePortraitFallbackPath(monster.SpeciesId))
                : null;

            if (discovered)
            {
                Texture2D displayTex = realTex ?? speciesFallbackTex;
                if (displayTex != null)
                {
                    var img = new Image { image = displayTex, scaleMode = ScaleMode.ScaleToFit };
                    img.style.width = Length.Percent(100);
                    img.style.height = Length.Percent(100);
                    if (realTex == null)
                    {
                        if (string.Equals(monster.SpeciesId, "monster_besouro_cristal_alfa", StringComparison.OrdinalIgnoreCase))
                            img.tintColor = new Color(1.00f, 0.86f, 1.00f, 1.0f);
                        else if (string.Equals(monster.SpeciesId, "monster_besouro_cristal_filhote", StringComparison.OrdinalIgnoreCase))
                            img.tintColor = new Color(0.84f, 0.96f, 1.00f, 1.0f);
                    }
                    box.Add(img);
                }
                else
                {
                    bool isLavaWolf = string.Equals(monster.SpeciesId, "khardun_lava_wolf", StringComparison.OrdinalIgnoreCase);
                    Color accent = isLavaWolf ? new Color(1.00f, 0.50f, 0.18f, 0.95f) : tierCol;
                    box.style.backgroundColor = new Color(0.024f + accent.r * 0.10f, 0.024f + accent.g * 0.08f, 0.024f + accent.b * 0.08f, 0.96f);
                    PDDesignSystem.SetUniformBorder(box, 1.5f, new Color(accent.r, accent.g, accent.b, 0.65f));

                    Texture2D crestTex = LoadBestiaryTexture(MonsterBestiaryCodex.BestiaryBookIconPath);
                    if (crestTex != null)
                    {
                        var fbCrest = new Image { image = crestTex, scaleMode = ScaleMode.ScaleToFit };
                        fbCrest.style.width = Length.Percent(72);
                        fbCrest.style.height = Length.Percent(72);
                        fbCrest.tintColor = accent;
                        box.Add(fbCrest);
                    }
                    else
                    {
                        var badge = new Label(monster.IsBoss ? "★" : BuildMonogram(monster.Name));
                        badge.style.fontSize = Mathf.Max(16, Mathf.RoundToInt(size * 0.34f));
                        badge.style.color = accent;
                        badge.style.unityFontStyleAndWeight = FontStyle.Bold;
                        box.Add(badge);
                    }
                }
                return box;
            }

            // NÃO DESCOBERTO: silhueta dedicada, arte real/fallback escurecida ou brasão sombrio + "?" luminoso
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
                Texture2D silSource = realTex ?? speciesFallbackTex;
                if (silSource != null)
                {
                    var darkImg = new Image { image = silSource, scaleMode = ScaleMode.ScaleToFit };
                    darkImg.style.width = Length.Percent(100);
                    darkImg.style.height = Length.Percent(100);
                    darkImg.tintColor = new Color(0.05f, 0.07f, 0.12f, 1.0f);
                    box.Add(darkImg);
                }
                else
                {
                    Texture2D fallbackSil = LoadBestiaryTexture(MonsterBestiaryCodex.UnknownSilhouettePath)
                                            ?? LoadBestiaryTexture(MonsterBestiaryCodex.BestiaryBookIconPath);
                    PDDesignSystem.SetUniformBorder(box, 1f, new Color(0.21f, 0.88f, 1f, 0.35f));
                    box.style.backgroundColor = new Color(0f, 0f, 0f, 0.96f);
                    if (fallbackSil != null)
                    {
                        var fbImg = new Image { image = fallbackSil, scaleMode = ScaleMode.ScaleToFit };
                        fbImg.style.width = Length.Percent(76);
                        fbImg.style.height = Length.Percent(76);
                        fbImg.tintColor = new Color(0.14f, 0.28f, 0.44f, 0.72f);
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

        private static string BuildMonogram(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            string[] parts = name.Trim().Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
            return parts[0].Length >= 2
                ? parts[0].Substring(0, 2).ToUpperInvariant()
                : parts[0].ToUpperInvariant();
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
