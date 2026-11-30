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
        // Medidas (unidades do painel 1920×1080; escala 8/12/16)
        public const int GridColumns = 5;
        public const float CardWidth = 128f;
        public const float CardHeight = 156f;
        public const float CardGap = 10f;
        public const float DetailWidth = 400f;
        public const float Pad = 16f;
        public const float ScrollGutter = 12f;
        public const float HeaderHeight = 44f;
        public const float TabsHeight = 30f;
        public const float MaxScreenHeightFraction = 0.85f;
        public const int MinRows = 2;
        public const int MaxRows = 6;

        public static float GridWidth => GridColumns * CardWidth + (GridColumns - 1) * CardGap;
        public static float WindowWidth => Pad * 2f + GridWidth + ScrollGutter + Pad + DetailWidth;
        /// <summary>Altura de tudo que não é a grade (padding, cabeçalho, linha neon, abas e respiros).</summary>
        public static float ChromeHeight => Pad + HeaderHeight + 12f + 1.5f + 12f + TabsHeight + 12f + Pad;
        public static float RowPitch => CardHeight + CardGap;

        /// <summary>Quantas linhas inteiras cabem até 85% da altura disponível.</summary>
        public static int RowsThatFit(float screenHeight)
        {
            float maxH = Mathf.Max(200f, screenHeight * MaxScreenHeightFraction);
            int rows = Mathf.FloorToInt((maxH - ChromeHeight + CardGap) / RowPitch);
            return Mathf.Clamp(rows, MinRows, MaxRows);
        }

        public static float GridViewHeight(int rows) => rows * CardHeight + (rows - 1) * CardGap;
        public static float WindowHeight(int rows) => ChromeHeight + GridViewHeight(rows);

        private UIThemeAndPanelManager _ui;
        private BestiaryDiscoveryState _bestiaryState;

        private Label _progressLabel;
        private VisualElement _window;
        private ScrollView _gridScroll;
        private VisualElement _gridContainer;
        private ScrollView _detailScroll;
        private VisualElement _detailHost;
        private VisualElement _detailContainer;
        private ScrollView _tabsScroll;
        private Button _tabLeft;
        private Button _tabRight;
        private readonly Dictionary<string, Button> _filterButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private string _activePlanetFilter = "ALL";
        private string _selectedSpeciesId = "";
        private bool _showConcept3D = true;
        private int _rows = -1;

        public int VisibleRows => _rows;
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
                _progressLabel.text = $"Livro Bestiário de ANU  ·  Descobertos: {found} / {total} ({(total > 0 ? Mathf.RoundToInt((found * 100f) / total) : 0)}%)";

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
            overlay.style.backgroundColor = new Color(0.01f, 0.02f, 0.06f, 0.58f);
            var neonUss = Resources.Load<StyleSheet>(CosmicNeonTheme.UssResource);
            if (neonUss != null) overlay.styleSheets.Add(neonUss);

            var window = new VisualElement();
            _window = window;
            window.AddToClassList("pd-zoom-target");
            window.style.flexShrink = 0;
            window.style.width = WindowWidth;
            window.style.height = WindowHeight(4);
            CosmicNeonFrameElement.Wrap(window, CosmicNeonFrameElement.Mode.Panel);

            // ---------- cabeçalho: ícone + título/subtítulo à esquerda, FECHAR à direita ----------
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.height = HeaderHeight;
            header.style.flexShrink = 0;

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            Texture2D bookIconTex = LoadBestiaryTexture(MonsterBestiaryCodex.BestiaryBookIconPath);
            if (bookIconTex != null)
            {
                var bookIcon = new Image { image = bookIconTex, scaleMode = ScaleMode.ScaleToFit };
                bookIcon.style.width = 40;
                bookIcon.style.height = 40;
                bookIcon.style.marginRight = 12;
                titleRow.Add(bookIcon);
            }
            var titleBox = new VisualElement();
            var title = NeonLabel("CÓDICE BESTIÁRIO", 20, CosmicNeonTheme.TextTitle, true);
            title.AddToClassList("pd-neon-title");
            _progressLabel = NeonLabel($"Livro Bestiário de ANU  ·  Descobertos: 0 / {MonsterBestiaryCodex.AllMonsters.Count}", 12, CosmicNeonTheme.TextMuted);
            _progressLabel.AddToClassList("pd-neon-subtitle");
            _progressLabel.style.marginTop = 2;
            titleBox.Add(title);
            titleBox.Add(_progressLabel);
            titleRow.Add(titleBox);

            var closeBtn = new Button(() => _ui.CloseAll()) { text = "FECHAR  ✕" };
            closeBtn.AddToClassList("pd-neon-btn");
            closeBtn.style.color = new Color(0.89f, 0.93f, 1f);
            header.Add(titleRow);
            header.Add(closeBtn);
            window.Add(header);

            var underline = new CosmicNeonLineElement(10f);
            underline.style.marginTop = 12;
            underline.style.marginBottom = 12;
            window.Add(underline);

            // ---------- abas de planeta: uma linha; setas neon só se não couber ----------
            var tabsRow = new VisualElement();
            tabsRow.style.flexDirection = FlexDirection.Row;
            tabsRow.style.alignItems = Align.Center;
            tabsRow.style.height = TabsHeight;
            tabsRow.style.flexShrink = 0;
            tabsRow.style.marginBottom = 12;

            _tabLeft = new Button(() => ScrollTabs(-1)) { text = "‹" };
            _tabLeft.AddToClassList("pd-neon-arrow");
            _tabLeft.style.color = CosmicNeonTheme.TextAccent;
            _tabLeft.style.marginRight = 6;
            _tabRight = new Button(() => ScrollTabs(1)) { text = "›" };
            _tabRight.AddToClassList("pd-neon-arrow");
            _tabRight.style.color = CosmicNeonTheme.TextAccent;
            _tabRight.style.marginLeft = 6;

            _tabsScroll = new ScrollView(ScrollViewMode.Horizontal);
            _tabsScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _tabsScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _tabsScroll.style.flexGrow = 1;
            _tabsScroll.style.height = TabsHeight;
            _tabsScroll.contentContainer.style.flexDirection = FlexDirection.Row;
            _tabsScroll.contentContainer.style.flexGrow = 1;

            MonsterBestiaryCodex.EnsureInitialized();
            _filterButtons.Clear();
            AddTab("ALL", $"TODOS ({MonsterBestiaryCodex.AllMonsters.Count})");
            foreach (var f in PlanetFilters) AddTab(f.id, f.label);

            tabsRow.Add(_tabLeft);
            tabsRow.Add(_tabsScroll);
            tabsRow.Add(_tabRight);
            window.Add(tabsRow);
            _tabsScroll.RegisterCallback<GeometryChangedEvent>(_ => UpdateTabArrows());

            // ---------- corpo: grade (linhas inteiras) | ficha da criatura em vidro neon ----------
            var split = new VisualElement();
            split.style.flexDirection = FlexDirection.Row;
            split.style.flexGrow = 1;
            split.style.flexShrink = 1;

            _gridScroll = new ScrollView(ScrollViewMode.Vertical);
            _gridScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _gridScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _gridScroll.style.width = GridWidth + ScrollGutter;
            _gridScroll.style.flexShrink = 0;
            _gridScroll.style.marginRight = Pad;
            _gridScroll.mouseWheelScrollSize = RowPitch;
            _gridScroll.RegisterCallback<WheelEvent>(OnGridWheel, TrickleDown.TrickleDown);
            _gridContainer = new VisualElement();
            _gridContainer.style.flexDirection = FlexDirection.Row;
            _gridContainer.style.flexWrap = Wrap.Wrap;
            _gridContainer.style.width = GridWidth;
            _gridScroll.Add(_gridContainer);

            _detailHost = new VisualElement();
            _detailHost.style.width = DetailWidth;
            _detailHost.style.flexShrink = 0;
            CosmicNeonFrameElement.Wrap(_detailHost, CosmicNeonFrameElement.Mode.Card);
            _detailScroll = new ScrollView(ScrollViewMode.Vertical);
            _detailScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _detailScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            _detailScroll.style.flexGrow = 1;
            _detailScroll.style.paddingLeft = Pad; _detailScroll.style.paddingRight = 10;
            _detailScroll.style.paddingTop = Pad; _detailScroll.style.paddingBottom = 12;
            _detailContainer = new VisualElement();
            _detailScroll.Add(_detailContainer);
            _detailHost.Add(_detailScroll);

            split.Add(_gridScroll);
            split.Add(_detailHost);
            window.Add(split);

            overlay.Add(window);
            overlay.RegisterCallback<GeometryChangedEvent>(evt => ApplySizing(evt.newRect.height));
            _ui.RegisterPanel(ExclusivePanelId.BestiaryCodex, overlay);
            ApplySizing(1080f);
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
            }) { text = label };
            fBtn.AddToClassList("pd-neon-tab");
            fBtn.style.flexGrow = 1;
            fBtn.style.paddingLeft = 8; fBtn.style.paddingRight = 8;
            fBtn.style.marginRight = 4;
            fBtn.style.letterSpacing = 0.5f;
            _filterButtons[fid] = fBtn;
            _tabsScroll.Add(fBtn);
        }

        /// <summary>Recalcula linhas inteiras que cabem e o tamanho exato da janela (sem espaço morto).</summary>
        private void ApplySizing(float screenHeight)
        {
            if (_window == null) return;
            if (screenHeight < 100f) screenHeight = 1080f;
            int rows = RowsThatFit(screenHeight);
            if (rows == _rows) return;
            _rows = rows;
            float gridH = GridViewHeight(rows);
            _window.style.width = WindowWidth;
            _window.style.height = WindowHeight(rows);
            _gridScroll.style.height = gridH;
            _detailHost.style.height = gridH;
        }

        private void OnGridWheel(WheelEvent evt)
        {
            if (_gridScroll == null) return;
            float dir = Mathf.Sign(evt.delta.y);
            if (Mathf.Approximately(evt.delta.y, 0f)) return;
            float contentH = _gridContainer.layout.height;
            float viewH = _gridScroll.contentViewport.layout.height;
            float max = Mathf.Max(0f, contentH - viewH);
            float y = _gridScroll.scrollOffset.y;
            float snapped = Mathf.Round(y / RowPitch) * RowPitch + dir * RowPitch;
            _gridScroll.scrollOffset = new Vector2(0f, Mathf.Clamp(snapped, 0f, max));
            evt.StopPropagation();
        }

        private void ScrollTabs(int dir)
        {
            if (_tabsScroll == null) return;
            float max = Mathf.Max(0f, _tabsScroll.contentContainer.layout.width - _tabsScroll.contentViewport.layout.width);
            float x = Mathf.Clamp(_tabsScroll.scrollOffset.x + dir * 240f, 0f, max);
            _tabsScroll.scrollOffset = new Vector2(x, 0f);
        }

        private void UpdateTabArrows()
        {
            if (_tabsScroll == null) return;
            bool overflow = _tabsScroll.contentContainer.layout.width > _tabsScroll.contentViewport.layout.width + 1f;
            var d = overflow ? DisplayStyle.Flex : DisplayStyle.None;
            if (_tabLeft.style.display != d) { _tabLeft.style.display = d; _tabRight.style.display = d; }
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

                var cardBtn = new Button(() =>
                {
                    _selectedSpeciesId = m.SpeciesId;
                    RebuildGrid();
                    RebuildDetailPanel();
                });
                cardBtn.AddToClassList("pd-neon-cell");
                cardBtn.EnableInClassList("pd-neon-cell--selected", selected);
                cardBtn.style.width = CardWidth;
                cardBtn.style.height = CardHeight;
                cardBtn.style.marginRight = (i % GridColumns) == GridColumns - 1 ? 0f : CardGap;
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
                    cardBtn.style.backgroundColor = new Color(0.08f, 0.17f, 0.38f, 0.94f);
                }

                var portrait = BuildMonsterPortraitElement(m, discovered, 96);
                portrait.style.marginBottom = 6;
                portrait.pickingMode = PickingMode.Ignore;
                cardBtn.Add(portrait);

                var nameLbl = NeonLabel(discovered ? m.Name : "???", 11, discovered ? Color.white : new Color(0.55f, 0.62f, 0.78f), true);
                nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
                nameLbl.style.overflow = Overflow.Hidden;
                nameLbl.style.textOverflow = TextOverflow.Ellipsis;
                nameLbl.style.width = CardWidth - 16f;
                nameLbl.pickingMode = PickingMode.Ignore;
                cardBtn.Add(nameLbl);

                var subLbl = NeonLabel(discovered ? $"{m.LevelRangeLabel} · {MonsterBestiaryCodex.GetMonsterTierLabel(m.Tier)}" : "não descoberto", 9,
                    discovered ? SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier) : new Color(0.36f, 0.44f, 0.60f));
                subLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                subLbl.style.marginTop = 2;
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
            var l = NeonLabel(text, 11, color, true);
            chip.Add(l);
            return chip;
        }

        private static VisualElement SectionTitle(string text)
        {
            var box = new VisualElement();
            box.style.marginTop = 4;
            box.style.marginBottom = 8;
            var l = NeonLabel(text, 11, CosmicNeonTheme.TextAccent, true);
            l.AddToClassList("pd-neon-section");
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

            var m = MonsterBestiaryCodex.GetMonster(_selectedSpeciesId);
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
            art.style.alignSelf = Align.Center;
            art.style.width = DetailWidth - Pad - 10f - 8f;
            art.style.height = 220;
            art.style.marginBottom = 12;
            art.style.alignItems = Align.Center;
            art.style.justifyContent = Justify.Center;
            art.style.overflow = Overflow.Hidden;
            art.style.backgroundColor = new Color(0.02f, 0.035f, 0.09f, 0.85f);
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
                badge3d.style.backgroundColor = new Color(0.03f, 0.05f, 0.13f, 0.88f);
                PDDesignSystem.SetPadding(badge3d, 3, 8);
                PDDesignSystem.SetUniformRadius(badge3d, 4);
                PDDesignSystem.SetUniformBorder(badge3d, 1f, new Color(0.21f, 0.88f, 1f, 0.55f));
                art.Add(badge3d);
            }
            else
            {
                var bigPortrait = BuildMonsterPortraitElement(m, discovered, 196);
                art.Add(bigPortrait);
            }
            _detailContainer.Add(art);

            if (discovered && concept3DTex != null)
            {
                var viewToggleRow = new VisualElement();
                viewToggleRow.style.flexDirection = FlexDirection.Row;
                viewToggleRow.style.justifyContent = Justify.Center;
                viewToggleRow.style.marginBottom = 12;

                var btn3d = new Button(() => { _showConcept3D = true; RebuildDetailPanel(); }) { text = "CONCEITO 3D" };
                btn3d.AddToClassList("pd-neon-btn");
                btn3d.EnableInClassList("pd-neon-btn--on", _showConcept3D);
                btn3d.style.marginRight = 8;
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
                var unkTitle = NeonLabel("CRIATURA DESCONHECIDA", 17, CosmicNeonTheme.TextTitle, true);
                unkTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
                unkTitle.style.letterSpacing = 2f;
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

                var lockTxt = NeonLabel("Nenhuma informação revelada ainda. Derrote esta criatura pelo menos 1 vez em combate para desbloquear a imagem, as fraquezas elementais e a tabela completa de drops.", 12, CosmicNeonTheme.TextBody);
                lockTxt.style.whiteSpace = WhiteSpace.Normal;
                lockTxt.style.unityTextAlign = TextAnchor.MiddleCenter;
                lockTxt.style.marginTop = 6;
                _detailContainer.Add(lockTxt);
                return;
            }

            Color tierCol = SplitCharacterModalPanel.GetTierHighlightColor(m.AsEquipmentTier);
            var title = NeonLabel(m.IsBoss ? $"★ {m.Name} (CHEFE)" : m.Name, 18, tierCol, true);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.whiteSpace = WhiteSpace.Normal;
            _detailContainer.Add(title);

            var metaChips = new VisualElement();
            metaChips.style.flexDirection = FlexDirection.Row;
            metaChips.style.justifyContent = Justify.Center;
            metaChips.style.flexWrap = Wrap.Wrap;
            metaChips.style.marginTop = 8;
            metaChips.style.marginBottom = 4;
            metaChips.Add(NeonChip(m.PlanetDisplayName, Color.white));
            metaChips.Add(NeonChip(m.LevelRangeLabel, Color.white));
            metaChips.Add(NeonChip(MonsterBestiaryCodex.GetMonsterTierLabel(m.Tier), tierCol));
            metaChips.Add(NeonChip($"Resiste: {ElementDisplayNames.Pt(m.StrongElement)} −30%", new Color(0.62f, 0.78f, 1f)));
            metaChips.Add(NeonChip($"Fraco: {ElementDisplayNames.Pt(m.WeakElement)} +45%", new Color(1f, 0.62f, 0.55f)));
            metaChips.Add(NeonChip($"Abatidos: {kills}×", CosmicNeonTheme.TextAccent));
            _detailContainer.Add(metaChips);

            var lore = NeonLabel(m.HabitatNote, 12, CosmicNeonTheme.TextBody);
            lore.style.whiteSpace = WhiteSpace.Normal;
            lore.style.unityTextAlign = TextAnchor.MiddleCenter;
            lore.style.marginBottom = 12;
            _detailContainer.Add(lore);

            _detailContainer.Add(SectionTitle("POSSÍVEIS DROPS · CHANCE REAL"));

            foreach (var d in m.Drops)
            {
                var def = ItemCatalog.Get(d.ItemId);
                EquipmentRarityTier dTier = MonsterBestiaryCodex.ResolveDropTier(d);
                Color dCol = SplitCharacterModalPanel.GetTierHighlightColor(dTier);

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 6;
                row.style.paddingLeft = 8; row.style.paddingRight = 8;
                row.style.paddingTop = 4; row.style.paddingBottom = 4;
                PDDesignSystem.SetUniformRadius(row, 4);
                row.style.backgroundColor = new Color(0.04f + dCol.r * 0.06f, 0.06f + dCol.g * 0.06f, 0.13f + dCol.b * 0.06f, 0.85f);
                row.style.borderLeftWidth = 2f; row.style.borderLeftColor = dCol;

                var leftPart = new VisualElement();
                leftPart.style.flexDirection = FlexDirection.Row;
                leftPart.style.alignItems = Align.Center;
                Texture2D itemTex = SplitCharacterModalPanel.ResolveItemIconTexture(d.ItemId);
                if (itemTex != null)
                {
                    var ic = new Image { image = itemTex, scaleMode = ScaleMode.ScaleToFit };
                    ic.style.width = 24;
                    ic.style.height = 24;
                    ic.style.marginRight = 8;
                    leftPart.Add(ic);
                }

                string qtyLabel = d.MaxQty > d.MinQty ? $"{d.MinQty}–{d.MaxQty}× " : "";
                leftPart.Add(NeonLabel($"{qtyLabel}{(def != null ? def.Name : d.ItemId)}", 11, Color.white));
                var pctLbl = NeonLabel($"{Mathf.RoundToInt(d.DropChance * 100f)}%", 11, dCol, true);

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
