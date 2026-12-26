using System;
using System.Collections.Generic;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modelo puro do menu Atalhos (testável em EditMode, sem Canvas).
    /// A lista é o catálogo inteiro de <see cref="InputBindingMap"/>, com a tecla atual de
    /// <see cref="GameInputBindings"/> (respeita o rebind da conta).
    /// </summary>
    public static class HudShortcutsMenuModel
    {
        public readonly struct Row
        {
            public readonly bool IsGroupHeader;
            public readonly string Group;
            public readonly GameInputAction Action;
            public readonly string Label;
            public readonly string Keycap;
            public readonly string Description;
            public readonly bool CanInvoke;

            public Row(string group)
            {
                IsGroupHeader = true;
                Group = group ?? "";
                Action = default;
                Label = group ?? "";
                Keycap = "";
                Description = "";
                CanInvoke = false;
            }

            public Row(GameInputActionInfo info, string keycap)
            {
                IsGroupHeader = false;
                Group = info.Group ?? "";
                Action = info.Action;
                Label = info.Label ?? "";
                Keycap = keycap ?? "";
                Description = info.TooltipText;
                CanInvoke = GameplayShortcutRouter.IsSafeToInvokeFromMenu(info.Action);
            }
        }

        public static List<Row> BuildRows(InputBindingMap map = null)
        {
            var rows = new List<Row>(InputBindingMap.Catalog.Length + 8);
            string lastGroup = null;
            for (int i = 0; i < InputBindingMap.Catalog.Length; i++)
            {
                var info = InputBindingMap.Catalog[i];
                if (!string.Equals(info.Group, lastGroup, StringComparison.Ordinal))
                {
                    rows.Add(new Row(info.Group));
                    lastGroup = info.Group;
                }
                string cap = map != null ? map.KeycapOf(info.Action) : GameInputBindings.KeycapOf(info.Action);
                rows.Add(new Row(info, cap));
            }
            return rows;
        }

        public static bool CoversEveryAction(IList<Row> rows)
        {
            if (rows == null) return false;
            foreach (GameInputAction action in Enum.GetValues(typeof(GameInputAction)))
            {
                bool found = false;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (!rows[i].IsGroupHeader && rows[i].Action.Equals(action)) { found = true; break; }
                }
                if (!found) return false;
            }
            return true;
        }

        public static int IndexOfAction(IList<Row> rows, GameInputAction action)
        {
            if (rows == null) return -1;
            for (int i = 0; i < rows.Count; i++)
                if (!rows[i].IsGroupHeader && rows[i].Action.Equals(action)) return i;
            return -1;
        }

        /// <summary>Próxima linha clicável (pula cabeçalhos de grupo), com wrap.</summary>
        public static int StepSelectable(IList<Row> rows, int from, int direction)
        {
            if (rows == null || rows.Count == 0) return -1;
            int dir = direction >= 0 ? 1 : -1;
            int i = from;
            for (int n = 0; n < rows.Count; n++)
            {
                i = (i + dir + rows.Count) % rows.Count;
                if (!rows[i].IsGroupHeader) return i;
            }
            return from;
        }

        /// <summary>
        /// Coluna esquerda: Movimento, Câmera e Combate (WASD, Shift, Q/E, Space, 1–8, R).
        /// Coluna direita: Mundo, Geral, Superfície e Interface. Toda ação aparece em uma das duas.
        /// </summary>
        public static bool IsLeftColumnGroup(string group)
        {
            return group == "Movimento"
                || group == "Câmera"
                || group == "Combate";
        }

        public static void SplitColumns(IList<Row> rows, List<int> leftIndices, List<int> rightIndices)
        {
            if (leftIndices == null) throw new ArgumentNullException(nameof(leftIndices));
            if (rightIndices == null) throw new ArgumentNullException(nameof(rightIndices));
            leftIndices.Clear();
            rightIndices.Clear();
            if (rows == null) return;
            for (int i = 0; i < rows.Count; i++)
            {
                if (IsLeftColumnGroup(rows[i].Group)) leftIndices.Add(i);
                else rightIndices.Add(i);
            }
        }

        // ===================== Blocos de ícone (painel neon) =====================

        /// <summary>Um bloco do painel: ícone + tecla. WASD e Habilidades 1–8 viram um bloco só (menos ruído).</summary>
        public readonly struct Tile
        {
            public readonly string Group;
            public readonly GameInputAction Action;
            public readonly GameInputAction[] Actions;
            public readonly string Label;
            public readonly string Keycap;
            public readonly string Description;
            public readonly string IconId;
            public readonly bool CanInvoke;

            public Tile(string group, GameInputAction action, GameInputAction[] actions, string label, string keycap,
                string description, string iconId, bool canInvoke)
            {
                Group = group ?? "";
                Action = action;
                Actions = actions ?? new[] { action };
                Label = label ?? "";
                Keycap = keycap ?? "";
                Description = description ?? "";
                IconId = iconId ?? CosmicNeonIcons.Interact;
                CanInvoke = canInvoke;
            }

            public bool Covers(GameInputAction a)
            {
                for (int i = 0; i < Actions.Length; i++) if (Actions[i] == a) return true;
                return false;
            }
        }

        /// <summary>Ordem das seções no painel (empacotadas em linhas por <see cref="PackSections"/>).</summary>
        public static readonly string[] SectionOrder = { "Movimento", "Câmera", "Combate", "Superfície", "Mundo", "Interface", "Geral" };

        static readonly GameInputAction[] MoveActions =
            { GameInputAction.MoveForward, GameInputAction.MoveLeft, GameInputAction.MoveBack, GameInputAction.MoveRight };
        static readonly GameInputAction[] SkillActions =
        {
            GameInputAction.Skill1, GameInputAction.Skill2, GameInputAction.Skill3, GameInputAction.Skill4,
            GameInputAction.Skill5, GameInputAction.Skill6, GameInputAction.Skill7, GameInputAction.Skill8
        };

        public static string IconFor(GameInputAction a)
        {
            switch (a)
            {
                case GameInputAction.MoveForward:
                case GameInputAction.MoveLeft:
                case GameInputAction.MoveBack:
                case GameInputAction.MoveRight: return CosmicNeonIcons.Move;
                case GameInputAction.Walk: return CosmicNeonIcons.Walk;
                case GameInputAction.Sprint: return CosmicNeonIcons.Sprint;
                case GameInputAction.SprintDodge: return CosmicNeonIcons.Dodge;
                case GameInputAction.CameraLeft: return CosmicNeonIcons.CameraLeft;
                case GameInputAction.CameraRight: return CosmicNeonIcons.CameraRight;
                case GameInputAction.CameraReset: return CosmicNeonIcons.CameraLeft;
                case GameInputAction.Interact: return CosmicNeonIcons.Interact;
                case GameInputAction.Confirm: return CosmicNeonIcons.Confirm;
                case GameInputAction.Cancel: return CosmicNeonIcons.Menu;
                case GameInputAction.Attack: return CosmicNeonIcons.Attack;
                case GameInputAction.Potion: return CosmicNeonIcons.Potion;
                case GameInputAction.ManaPotion: return CosmicNeonIcons.Potion;
                case GameInputAction.Jump: return CosmicNeonIcons.Jump;
                case GameInputAction.SurfaceDodge: return CosmicNeonIcons.Dodge;
                case GameInputAction.Crouch: return CosmicNeonIcons.Crouch;
                case GameInputAction.WeaponCombo: return CosmicNeonIcons.Combo;
                case GameInputAction.ShipLanding: return CosmicNeonIcons.Ship;
                case GameInputAction.Inventory: return CosmicNeonIcons.Inventory;
                case GameInputAction.CharacterSheet: return CosmicNeonIcons.Sheet;
                case GameInputAction.SkillTree: return CosmicNeonIcons.SkillTree;
                case GameInputAction.Attributes: return CosmicNeonIcons.Attributes;
                case GameInputAction.Equipment: return CosmicNeonIcons.Equipment;
                case GameInputAction.Consumables: return CosmicNeonIcons.Consumables;
                case GameInputAction.Bestiary: return CosmicNeonIcons.Bestiary;
                case GameInputAction.Journal: return CosmicNeonIcons.Journal;
                case GameInputAction.Map: return CosmicNeonIcons.Map;
                case GameInputAction.Minimap: return CosmicNeonIcons.Minimap;
                case GameInputAction.QuickSave: return CosmicNeonIcons.Save;
                case GameInputAction.PartyAI: return CosmicNeonIcons.PartyAI;
                case GameInputAction.CycleUnit: return CosmicNeonIcons.Cycle;
                case GameInputAction.CycleNearestTarget: return CosmicNeonIcons.Attack;
                default: return CosmicNeonIcons.Skills;
            }
        }

        static string Cap(InputBindingMap map, GameInputAction a) =>
            map != null ? map.KeycapOf(a) : GameInputBindings.KeycapOf(a);

        /// <summary>Todos os blocos, na ordem do catálogo; cada ação aparece em exatamente um bloco.</summary>
        public static List<Tile> BuildTiles(InputBindingMap map = null)
        {
            var tiles = new List<Tile>(InputBindingMap.Catalog.Length);
            bool moveDone = false, skillsDone = false;
            for (int i = 0; i < InputBindingMap.Catalog.Length; i++)
            {
                var info = InputBindingMap.Catalog[i];
                if (Array.IndexOf(MoveActions, info.Action) >= 0)
                {
                    if (moveDone) continue;
                    moveDone = true;
                    var caps = new string[MoveActions.Length];
                    bool single = true;
                    for (int k = 0; k < caps.Length; k++) { caps[k] = Cap(map, MoveActions[k]); single &= caps[k].Length == 1; }
                    string cap = single ? string.Concat(caps) : string.Join("/", caps);
                    tiles.Add(new Tile(info.Group, GameInputAction.MoveForward, MoveActions, "Mover",
                        cap, "Anda para frente, esquerda, trás e direita (" + string.Join(" ", caps) + ").",
                        CosmicNeonIcons.Move, false));
                    continue;
                }
                if (Array.IndexOf(SkillActions, info.Action) >= 0)
                {
                    if (skillsDone) continue;
                    skillsDone = true;
                    string first = Cap(map, GameInputAction.Skill1), last = Cap(map, GameInputAction.Skill8);
                    tiles.Add(new Tile(info.Group, GameInputAction.Skill1, SkillActions, "Habilidades 1–8",
                        first + "–" + last,
                        "Usa as habilidades dos slots 1 a 8 da barra da classe. No mundo, o botão direito do mouse também usa a habilidade 2.",
                        CosmicNeonIcons.Skills, false));
                    continue;
                }
                tiles.Add(new Tile(info.Group, info.Action, null, info.Label, Cap(map, info.Action), info.TooltipText,
                    IconFor(info.Action), GameplayShortcutRouter.IsSafeToInvokeFromMenu(info.Action)));
            }
            return tiles;
        }

        public static bool TilesCoverEveryAction(IList<Tile> tiles)
        {
            if (tiles == null) return false;
            foreach (GameInputAction action in Enum.GetValues(typeof(GameInputAction)))
            {
                int hits = 0;
                for (int i = 0; i < tiles.Count; i++) if (tiles[i].Covers(action)) hits++;
                if (hits != 1) return false;
            }
            return true;
        }

        /// <summary>
        /// Empacota seções (na ordem dada) em linhas de no máximo <paramref name="maxColumns"/> blocos — first-fit,
        /// seção nunca é partida se couber numa linha. Devolve a linha de cada seção (seção maior que a linha ocupa linhas próprias).
        /// </summary>
        public static int PackSections(IList<int> sectionCounts, int maxColumns, List<int> lineOfSection)
        {
            if (lineOfSection == null) throw new ArgumentNullException(nameof(lineOfSection));
            lineOfSection.Clear();
            if (sectionCounts == null || maxColumns <= 0) return 0;
            var used = new List<int>(8);
            for (int s = 0; s < sectionCounts.Count; s++)
            {
                int c = Mathf.Max(0, sectionCounts[s]);
                int line = -1;
                if (c <= maxColumns)
                {
                    for (int l = 0; l < used.Count; l++)
                        if (used[l] + c <= maxColumns) { line = l; break; }
                }
                if (line < 0)
                {
                    line = used.Count;
                    int rows = Mathf.Max(1, Mathf.CeilToInt(c / (float)maxColumns));
                    for (int r = 0; r < rows; r++) used.Add(r == rows - 1 ? (c - r * maxColumns) : maxColumns);
                    if (rows > 1) { lineOfSection.Add(line); continue; }
                    used[line] = 0;
                }
                used[line] += c;
                lineOfSection.Add(line);
            }
            return used.Count;
        }
    }

    /// <summary>
    /// Atalhos em painel cósmico neon: botão compacto «/» no fim da barra de skills (logo após o slot 8) que abre
    /// um painel de blocos de ÍCONE + tecla, agrupados por seção, subindo da ponta direita da barra com fade/slide e
    /// revelação escalonada dos blocos. O nome e a descrição do bloco em foco aparecem na barra de informação
    /// do rodapé (sem parede de texto, sem tooltip padrão do Unity). Tudo sob medida: o painel abraça o conteúdo
    /// (escala 8/12/16) até 85% da altura da tela e só rola se precisar.
    /// </summary>
    public sealed class HudShortcutsMenu : MonoBehaviour
    {
        public const string RootName = "HudShortcutsMenu";
        public const string ButtonName = "AtalhosToggleButton";
        public const string ListName = "AtalhosDropdownList";
        public const string TooltipName = "AtalhosInfoBar";
        public const string TitleLabel = "ATALHOS";
        public const string SubtitleLabel = "Passe o mouse num ícone para ver o que ele faz";

        // Bloco de ícone e grade (unidades do canvas 1920×1080)
        public const float TileWidth = 56f;
        public const float TileHeight = 64f;
        public const float TileGap = 6f;
        public const float SectionGap = 14f;
        public const int MaxColumns = 16;
        public const float SectionHeaderHeight = 18f;
        public const float InfoBarHeight = 50f;
        public const float MaxScreenHeightFraction = 0.85f;
        /// <summary>Largura de referência do painel (16 colunas + seções + padding). O valor real é calculado do conteúdo.</summary>
        public const float PanelWidth = MaxColumns * TileWidth + (MaxColumns - 1) * TileGap + 4f * (SectionGap - TileGap) + 2f * CosmicNeonTheme.PadL;
        public const float TooltipMinWidth = 400f;
        public const float TooltipPad = 12f;

        // Botão no fim da barra de skills (slots: x = -224 + i·64, 58 px; plinto ±260)
        public const float ToggleWidth = 40f;
        public static float ToggleHeight => HudUiKit.ActionSlotSize;
        public const float SlotPitch = 64f;
        public const float LastSlotCenterX = -224f + 7f * SlotPitch;
        public const float ToggleGapAfterSlot8 = 16f;
        public const float SlotRowBottom = 16f;
        public static float ToggleLeftX => LastSlotCenterX + HudUiKit.ActionSlotSize * 0.5f + ToggleGapAfterSlot8;
        public static float PanelBottomY => InventorySidebarLayout.SkillBarBottom + InventorySidebarLayout.SkillBarHeight + CosmicNeonTheme.PadS;

        const float OpenDuration = 0.22f;
        const float CloseDuration = 0.13f;
        const float TileRevealDelay = 0.07f;
        const float TileStagger = 0.016f;
        const float TileRevealDuration = 0.20f;

        public static HudShortcutsMenu Instance { get; private set; }
        public static bool IsAnyOpen => Instance != null && Instance.IsOpen;
        public static bool IsAnyBlockingInput => IsAnyOpen;

        /// <summary>Se o menu está aberto, fecha e devolve true (Esc / B do controle não abrem as configurações).</summary>
        public static bool TryConsumeCancel()
        {
            if (Instance == null || !Instance.IsOpen) return false;
            if (GameInputBindings.IsListening) return false;
            if (!GameInputBindings.WasPressed(GameInputAction.Cancel)
                && (Gamepad.current == null || !Gamepad.current.buttonEast.wasPressedThisFrame))
                return false;
            Instance.SetOpen(false);
            return true;
        }

        Font _font;
        Func<GameplayShortcutHost> _hostFactory;

        RectTransform _toggleRt;
        CosmicNeonGraphic _toggleFrame;
        RawImage _toggleIcon;
        GameObject _listGo;
        RectTransform _listRt;
        CanvasGroup _listGroup;
        RectTransform _viewportRt;
        RectTransform _contentRt;
        ScrollRect _scroll;
        GameObject _scrollbarGo;
        Text _infoTitle;
        Text _infoBody;
        Text _infoHint;
        Text _infoKey;
        RectTransform _infoKeyRt;
        CosmicNeonGraphic _infoKeyFrame;

        readonly List<HudShortcutsMenuModel.Row> _rows = new List<HudShortcutsMenuModel.Row>();
        readonly List<HudShortcutsMenuModel.Tile> _tiles = new List<HudShortcutsMenuModel.Tile>();
        readonly List<RectTransform> _tileRts = new List<RectTransform>();
        readonly List<CanvasGroup> _tileGroups = new List<CanvasGroup>();
        readonly List<CosmicNeonGraphic> _tileFrames = new List<CosmicNeonGraphic>();
        readonly List<CosmicNeonGraphic> _tileKeyFrames = new List<CosmicNeonGraphic>();
        readonly List<Vector2> _tileBasePos = new List<Vector2>();
        readonly List<int> _tileLine = new List<int>();
        readonly List<GameObject> _dynamic = new List<GameObject>();
        readonly List<int> _scratchCounts = new List<int>(8);
        readonly List<int> _scratchLines = new List<int>(8);

        int _highlightTile = -1;
        bool _built;
        bool _open;
        bool _animating;
        float _animT;
        float _panelH;
        float _panelW;

        public bool IsOpen => _open && _listGo != null;
        /// <summary>Índice em <see cref="Rows"/> da ação em foco (ação principal do bloco).</summary>
        public int HighlightedIndex => _highlightTile >= 0 && _highlightTile < _tiles.Count
            ? HudShortcutsMenuModel.IndexOfAction(_rows, _tiles[_highlightTile].Action) : -1;
        public int HighlightedTile => _highlightTile;
        public IReadOnlyList<HudShortcutsMenuModel.Row> Rows => _rows;
        public IReadOnlyList<HudShortcutsMenuModel.Tile> Tiles => _tiles;
        // Encaixe na barra de skills (padrão = HUD compacto de Khar-Dûn/Nave-Mãe; o mundo aberto chama DockAfter)
        float _dockLeftX = ToggleLeftX;
        float _dockBottomY = InventorySidebarLayout.SkillBarBottom + SlotRowBottom;
        float _dockHeight = -1f;
        float _panelBottomY = PanelBottomY;
        float DockHeight => _dockHeight > 0f ? _dockHeight : ToggleHeight;
        float PanelRightX => _dockLeftX + ToggleWidth;

        /// <summary>
        /// Retângulo (x esquerda, y base, largura, altura) de um filho ancorado em ponto fixo de uma doca ancorada em ponto fixo,
        /// em coordenadas "base-centro" do canvas (as mesmas do botão e do painel). Puro — testável sem cena.
        /// </summary>
        public static Rect ChildRectInCanvas(Vector2 dockAnchor, Vector2 dockPos, Vector2 dockPivot, Vector2 dockSize,
            Vector2 childAnchor, Vector2 childPos, Vector2 childPivot, Vector2 childSize, Vector2 canvasSize)
        {
            float dockLeft = (dockAnchor.x - 0.5f) * canvasSize.x + dockPos.x - dockPivot.x * dockSize.x;
            float dockBottom = dockAnchor.y * canvasSize.y + dockPos.y - dockPivot.y * dockSize.y;
            float x = dockLeft + childAnchor.x * dockSize.x + childPos.x - childPivot.x * childSize.x;
            float y = dockBottom + childAnchor.y * dockSize.y + childPos.y - childPivot.y * childSize.y;
            return new Rect(x, y, childSize.x, childSize.y);
        }

        static bool TryRectInCanvas(RectTransform child, Vector2 canvasSize, out Rect r)
        {
            r = default;
            if (child == null) return false;
            var dock = child.parent as RectTransform;
            if (dock == null || child.anchorMin != child.anchorMax || dock.anchorMin != dock.anchorMax) return false;
            r = ChildRectInCanvas(dock.anchorMin, dock.anchoredPosition, dock.pivot, dock.sizeDelta,
                child.anchorMin, child.anchoredPosition, child.pivot, child.sizeDelta, canvasSize);
            return true;
        }

        /// <summary>
        /// Encaixa o botão logo depois do último elemento da barra (<paramref name="endOfBar"/>), com folga,
        /// na altura e na base do slot de skill (<paramref name="slotForHeight"/>); o painel sobe acima do topo da doca.
        /// </summary>
        public void DockAfter(RectTransform endOfBar, RectTransform slotForHeight, float gap = ToggleGapAfterSlot8)
        {
            var parent = transform as RectTransform;
            var canvasSize = parent != null && parent.rect.width > 1f ? parent.rect.size : new Vector2(1920f, 1080f);
            if (!TryRectInCanvas(endOfBar, canvasSize, out var end) || !TryRectInCanvas(slotForHeight, canvasSize, out var slot)) return;
            _dockLeftX = end.xMax + gap;
            _dockBottomY = slot.yMin;
            _dockHeight = slot.height;
            var dock = slotForHeight.parent as RectTransform;
            float dockTop = dock.anchorMin.y * canvasSize.y + dock.anchoredPosition.y + (1f - dock.pivot.y) * dock.sizeDelta.y;
            _panelBottomY = dockTop + CosmicNeonTheme.PadS;
            if (_toggleRt != null)
            {
                _toggleRt.anchoredPosition = new Vector2(_dockLeftX, _dockBottomY);
                float tw = _toggleFrame == null ? 58f : ToggleWidth;
                _toggleRt.sizeDelta = new Vector2(tw, DockHeight);
            }
            if (_built) RebuildRows();
        }

        public RectTransform PanelRect => _listRt;
        public RectTransform ToggleRect => _toggleRt;

        public static HudShortcutsMenu Install(Transform canvasRoot, Font font, Func<GameplayShortcutHost> hostFactory = null)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.GetComponentInChildren<HudShortcutsMenu>(true);
            if (existing != null)
            {
                existing._hostFactory = hostFactory ?? existing._hostFactory;
                existing._font = font ?? existing._font;
                if (!existing._built) existing.Build();
                else existing.RebuildRows();
                return existing;
            }

            var go = new GameObject(RootName, typeof(RectTransform));
            go.transform.SetParent(canvasRoot, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var menu = go.AddComponent<HudShortcutsMenu>();
            menu._font = font ?? PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            menu._hostFactory = hostFactory;
            menu.Build();
            return menu;
        }

        public void SetHostFactory(Func<GameplayShortcutHost> hostFactory) => _hostFactory = hostFactory;

        void OnEnable()
        {
            Instance = this;
            GameInputBindings.Changed += RebuildRows;
        }

        void OnDisable()
        {
            GameInputBindings.Changed -= RebuildRows;
            _open = false;
            _animating = false;
            SetToggleGlyph(false);
            if (_listGo != null)
            {
                _listGo.SetActive(false);
                if (_listGroup != null)
                {
                    _listGroup.alpha = 0f;
                    _listGroup.blocksRaycasts = false;
                    _listGroup.interactable = false;
                }
            }
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (_animating) StepAnimation(Time.unscaledDeltaTime);
            if (!IsOpen) return;
            if (GameInputBindings.IsTextInputFocused()) return;
            HandleGamepadNavigation();
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (_listGo == null) return;
            if (open == _open && (_listGo.activeSelf == open)) return;
            _open = open;
            SetToggleGlyph(open);
            if (open)
            {
                _listGo.SetActive(true);
                RebuildRows();
                if (_highlightTile < 0 || _highlightTile >= _tiles.Count) _highlightTile = 0;
                ApplyHighlight();
                ShowInfoFor(_highlightTile);
                _animT = 0f;
                _animating = true;
                StepAnimation(0f);
                if (!Application.isPlaying) CompleteAnimation();
            }
            else
            {
                _animT = 0f;
                _animating = true;
                if (!Application.isPlaying) CompleteAnimation();
            }
        }

        /// <summary>Pula para o estado final da animação (capturas/edição).</summary>
        public void CompleteAnimation()
        {
            _animT = 10f;
            StepAnimation(0f);
        }

        /// <summary>Avança a animação para o instante <paramref name="t"/> (segundos desde abrir/fechar). Para capturas.</summary>
        public void DebugSetAnimationTime(float t)
        {
            _animT = Mathf.Max(0f, t);
            _animating = true;
            StepAnimation(0f);
        }

        public void HighlightRow(int index)
        {
            if (index < 0 || index >= _rows.Count) return;
            if (_rows[index].IsGroupHeader)
                index = HudShortcutsMenuModel.StepSelectable(_rows, index, 1);
            HighlightAction(_rows[index].Action);
        }

        public void HighlightAction(GameInputAction action)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                if (!_tiles[i].Covers(action)) continue;
                HighlightTile(i);
                return;
            }
        }

        public void HighlightTile(int tile)
        {
            if (tile < 0 || tile >= _tiles.Count) return;
            _highlightTile = tile;
            ApplyHighlight();
            ShowInfoFor(tile);
            ScrollToHighlighted();
        }

        // ------------------------------------------------------------------ construção

        void Build()
        {
            if (_font == null) _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            BuildToggle();
            BuildPanel();
            RebuildRows();
            _listGo.SetActive(false);
            _built = true;
        }

        void BuildToggle()
        {
            var go = new GameObject(ButtonName, typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(transform, false);
            _toggleRt = (RectTransform)go.transform;
            _toggleRt.anchorMin = _toggleRt.anchorMax = new Vector2(0.5f, 0f);
            _toggleRt.pivot = new Vector2(0f, 0f);
            _toggleRt.anchoredPosition = new Vector2(_dockLeftX, _dockBottomY);
            _toggleRt.sizeDelta = new Vector2(58f, DockHeight);

            var wingTex = Resources.Load<Texture2D>(HudUiKit.TexActionCollapseWing);
            if (wingTex != null)
            {
                var wingImg = go.AddComponent<RawImage>();
                wingImg.texture = wingTex;
                wingImg.color = Color.white;
                wingImg.raycastTarget = true;
                var btnWing = go.AddComponent<Button>();
                btnWing.transition = Selectable.Transition.ColorTint;
                var colors = btnWing.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.08f, 1.14f, 1.22f, 1f);
                colors.pressedColor = new Color(0.84f, 0.96f, 1f, 1f);
                colors.fadeDuration = 0.08f;
                btnWing.colors = colors;
                btnWing.targetGraphic = wingImg;
                btnWing.onClick.AddListener(Toggle);
            }
            else
            {
                _toggleFrame = go.AddComponent<CosmicNeonGraphic>();
                _toggleFrame.Style = CosmicNeonStyle.Button;
                _toggleFrame.Seed = 0.37f;
                _toggleFrame.raycastTarget = true;
                var btn = go.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.targetGraphic = _toggleFrame;
                btn.onClick.AddListener(Toggle);
                go.AddComponent<HudShortcutsHoverState>().Target = _toggleFrame;
            }

            var ico = new GameObject("Glyph", typeof(RectTransform), typeof(RawImage));
            ico.transform.SetParent(go.transform, false);
            var irt = (RectTransform)ico.transform;
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(26f, 26f);
            irt.anchoredPosition = new Vector2(-4f, 0f);
            _toggleIcon = ico.GetComponent<RawImage>();
            _toggleIcon.color = new Color(0.42f, 0.94f, 1.00f, 0.98f);
            _toggleIcon.raycastTarget = false;

            SetToggleGlyph(false);
        }

        void SetToggleGlyph(bool open)
        {
            if (_toggleIcon != null)
            {
                _toggleIcon.texture = CosmicNeonIcons.Get(open ? CosmicNeonIcons.ChevronsRight : CosmicNeonIcons.ChevronsLeft);
                _toggleIcon.color = open ? new Color(1f, 0.88f, 0.48f, 1f) : new Color(0.46f, 0.95f, 1f, 0.98f);
            }
            if (_toggleFrame != null) _toggleFrame.State = open ? CosmicNeonState.Selected : CosmicNeonState.Normal;
        }

        void BuildPanel()
        {
            _listGo = new GameObject(ListName, typeof(RectTransform), typeof(CanvasGroup));
            _listGo.transform.SetParent(transform, false);
            _listRt = (RectTransform)_listGo.transform;
            _listRt.anchorMin = _listRt.anchorMax = new Vector2(0.5f, 0f);
            _listRt.pivot = new Vector2(1f, 0f);
            _listGroup = _listGo.GetComponent<CanvasGroup>();

            var frame = CosmicNeonGraphic.Create(_listRt, "NeonFrame", CosmicNeonStyle.Panel, 0.12f);
            frame.raycastTarget = true; // bloqueia clique no mundo atrás do painel

            float pad = CosmicNeonTheme.PadL;
            var title = CreateText(_listRt, "PanelTitle", TitleLabel, 17, FontStyle.Bold, CosmicNeonTheme.TextTitle, TextAnchor.MiddleLeft);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0f, 1f);
            trt.offsetMin = new Vector2(pad + 20f, -(CosmicNeonTheme.PadM + 26f));
            trt.offsetMax = new Vector2(-pad - 40f, -CosmicNeonTheme.PadM);
            var titleIcon = new GameObject("TitleIcon", typeof(RectTransform), typeof(RawImage));
            titleIcon.transform.SetParent(_listRt, false);
            var tirt = (RectTransform)titleIcon.transform;
            tirt.anchorMin = tirt.anchorMax = tirt.pivot = new Vector2(0f, 1f);
            tirt.sizeDelta = new Vector2(18f, 18f);
            tirt.anchoredPosition = new Vector2(pad, -(CosmicNeonTheme.PadM + 4f));
            var tri = titleIcon.GetComponent<RawImage>();
            tri.texture = CosmicNeonIcons.Get(CosmicNeonIcons.Skills);
            tri.raycastTarget = false;

            var sub = CreateText(_listRt, "PanelSubtitle", "", 11, FontStyle.Normal, CosmicNeonTheme.TextMuted, TextAnchor.MiddleRight);
            var srt = sub.rectTransform;
            srt.anchorMin = new Vector2(0f, 1f); srt.anchorMax = new Vector2(1f, 1f); srt.pivot = new Vector2(1f, 1f);
            srt.offsetMin = new Vector2(pad + 140f, -(CosmicNeonTheme.PadM + 26f));
            srt.offsetMax = new Vector2(-pad - 40f, -CosmicNeonTheme.PadM);
            sub.text = "Clique num ícone de painel para abrir";

            var underline = CosmicNeonGraphic.Create(_listRt, "TitleUnderline", CosmicNeonStyle.TitleUnderline, 0.4f);
            var urt = underline.rectTransform;
            urt.anchorMin = new Vector2(0f, 1f); urt.anchorMax = new Vector2(1f, 1f); urt.pivot = new Vector2(0.5f, 0.5f);
            urt.sizeDelta = new Vector2(-2f * pad, 2f);
            urt.anchoredPosition = new Vector2(0f, -(CosmicNeonTheme.PadM + 30f));

            // botão » (fecha) no canto do título
            var close = new GameObject("CloseChevrons", typeof(RectTransform), typeof(CanvasRenderer));
            close.transform.SetParent(_listRt, false);
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 1f);
            crt.sizeDelta = new Vector2(30f, 24f);
            crt.anchoredPosition = new Vector2(-pad, -(CosmicNeonTheme.PadM + 1f));
            var cg = close.AddComponent<CosmicNeonGraphic>();
            cg.Style = CosmicNeonStyle.Keycap;
            cg.raycastTarget = true;
            var cbtn = close.AddComponent<Button>();
            cbtn.transition = Selectable.Transition.None;
            cbtn.targetGraphic = cg;
            cbtn.onClick.AddListener(() => SetOpen(false));
            close.AddComponent<HudShortcutsHoverState>().Target = cg;
            var cico = new GameObject("Glyph", typeof(RectTransform), typeof(RawImage));
            cico.transform.SetParent(close.transform, false);
            var cirt = (RectTransform)cico.transform;
            cirt.anchorMin = cirt.anchorMax = cirt.pivot = new Vector2(0.5f, 0.5f);
            cirt.sizeDelta = new Vector2(18f, 18f);
            var craw = cico.GetComponent<RawImage>();
            craw.texture = CosmicNeonIcons.Get(CosmicNeonIcons.ChevronsRight);
            craw.raycastTarget = false;

            // área dos blocos (RectMask2D: rola só se não couber)
            var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vp.transform.SetParent(_listRt, false);
            _viewportRt = (RectTransform)vp.transform;
            _viewportRt.anchorMin = new Vector2(0f, 1f); _viewportRt.anchorMax = new Vector2(1f, 1f);
            _viewportRt.pivot = new Vector2(0.5f, 1f);
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(_viewportRt, false);
            _contentRt = (RectTransform)content.transform;
            _contentRt.anchorMin = new Vector2(0f, 1f); _contentRt.anchorMax = new Vector2(1f, 1f);
            _contentRt.pivot = new Vector2(0.5f, 1f);
            _contentRt.anchoredPosition = Vector2.zero;
            _scroll = _listGo.AddComponent<ScrollRect>();
            _scroll.viewport = _viewportRt;
            _scroll.content = _contentRt;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 28f;
            BuildScrollbar();

            // barra de informação (nome + tecla + descrição do bloco em foco)
            var info = new GameObject(TooltipName, typeof(RectTransform));
            info.transform.SetParent(_listRt, false);
            var irt = (RectTransform)info.transform;
            irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(1f, 0f); irt.pivot = new Vector2(0.5f, 0f);
            irt.offsetMin = new Vector2(pad, CosmicNeonTheme.PadM);
            irt.offsetMax = new Vector2(-pad, CosmicNeonTheme.PadM + InfoBarHeight);
            CosmicNeonGraphic.Create(irt, "InfoGlass", CosmicNeonStyle.Bar, 0.6f);

            var keyGo = new GameObject("InfoKey", typeof(RectTransform), typeof(CanvasRenderer));
            keyGo.transform.SetParent(irt, false);
            _infoKeyRt = (RectTransform)keyGo.transform;
            _infoKeyRt.anchorMin = _infoKeyRt.anchorMax = _infoKeyRt.pivot = new Vector2(0f, 1f);
            _infoKeyRt.anchoredPosition = new Vector2(CosmicNeonTheme.PadM, -CosmicNeonTheme.PadS);
            _infoKeyRt.sizeDelta = new Vector2(34f, 20f);
            _infoKeyFrame = keyGo.AddComponent<CosmicNeonGraphic>();
            _infoKeyFrame.Style = CosmicNeonStyle.Keycap;
            _infoKeyFrame.State = CosmicNeonState.Selected;
            _infoKey = CreateText(_infoKeyRt, "Key", "", 12, FontStyle.Bold, CosmicNeonTheme.TextKey, TextAnchor.MiddleCenter);

            _infoTitle = CreateText(irt, "InfoTitle", "", 14, FontStyle.Bold, CosmicNeonTheme.TextTitle, TextAnchor.MiddleLeft);
            _infoHint = CreateText(irt, "InfoHint", "", 11, FontStyle.Italic, CosmicNeonTheme.TextAccent, TextAnchor.MiddleRight);
            var hrt = _infoHint.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f); hrt.pivot = new Vector2(1f, 1f);
            hrt.offsetMin = new Vector2(0f, -(CosmicNeonTheme.PadS + 20f));
            hrt.offsetMax = new Vector2(-CosmicNeonTheme.PadM, -CosmicNeonTheme.PadS);
            _infoBody = CreateText(irt, "InfoBody", SubtitleLabel, 12, FontStyle.Normal, CosmicNeonTheme.TextBody, TextAnchor.UpperLeft);
            _infoBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            var brt = _infoBody.rectTransform;
            brt.anchorMin = new Vector2(0f, 0f); brt.anchorMax = new Vector2(1f, 1f);
            brt.offsetMin = new Vector2(CosmicNeonTheme.PadM, 2f);
            brt.offsetMax = new Vector2(-CosmicNeonTheme.PadM, -(CosmicNeonTheme.PadS + 22f));
        }

        void BuildScrollbar()
        {
            _scrollbarGo = new GameObject("NeonScrollbar", typeof(RectTransform), typeof(CanvasRenderer));
            _scrollbarGo.transform.SetParent(_listRt, false);
            var trt = (RectTransform)_scrollbarGo.transform;
            trt.anchorMin = new Vector2(1f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(1f, 1f);
            var track = _scrollbarGo.AddComponent<CosmicNeonGraphic>();
            track.Style = CosmicNeonStyle.ScrollTrack;
            track.raycastTarget = true;
            var area = new GameObject("SlidingArea", typeof(RectTransform));
            area.transform.SetParent(trt, false);
            var art = (RectTransform)area.transform;
            Stretch(art);
            var thumb = CosmicNeonGraphic.Create(art, "Thumb", CosmicNeonStyle.ScrollThumb);
            thumb.raycastTarget = true;
            var sb = _scrollbarGo.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = thumb.rectTransform;
            sb.targetGraphic = thumb;
            sb.transition = Selectable.Transition.None;
            _scroll.verticalScrollbar = sb;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            _scrollbarGo.SetActive(false);
        }

        /// <summary>Recria os blocos (tecla atual de cada ação) e recalcula o tamanho sob medida do painel.</summary>
        public void RebuildRows()
        {
            _rows.Clear();
            _rows.AddRange(HudShortcutsMenuModel.BuildRows());
            for (int i = 0; i < _dynamic.Count; i++) DestroyGo(_dynamic[i]);
            _dynamic.Clear();
            _tiles.Clear();
            _tileRts.Clear();
            _tileGroups.Clear();
            _tileFrames.Clear();
            _tileKeyFrames.Clear();
            _tileBasePos.Clear();
            _tileLine.Clear();
            if (_contentRt == null) return;

            var all = HudShortcutsMenuModel.BuildTiles();
            // agrupa por seção na ordem de exibição
            var order = HudShortcutsMenuModel.SectionOrder;
            _scratchCounts.Clear();
            var sectionNames = new List<string>(order.Length + 2);
            for (int s = 0; s < order.Length; s++) AddSection(all, order[s], sectionNames);
            for (int i = 0; i < all.Count; i++)
                if (Array.IndexOf(order, all[i].Group) < 0 && !sectionNames.Contains(all[i].Group)) AddSection(all, all[i].Group, sectionNames);

            int lines = HudShortcutsMenuModel.PackSections(_scratchCounts, MaxColumns, _scratchLines);

            // largura natural de cada linha → justifica as linhas mais curtas distribuindo a sobra entre as seções
            var lineW = new float[Mathf.Max(1, lines)];
            var lineSections = new int[Mathf.Max(1, lines)];
            for (int s = 0; s < _scratchCounts.Count; s++)
            {
                int l = _scratchLines[s];
                int c = Mathf.Min(_scratchCounts[s], MaxColumns);
                if (lineSections[l] > 0) lineW[l] += SectionGap;
                lineW[l] += c * TileWidth + Mathf.Max(0, c - 1) * TileGap;
                lineSections[l]++;
            }
            float innerW = 0f;
            for (int l = 0; l < lineW.Length; l++) innerW = Mathf.Max(innerW, lineW[l]);

            float lineH = SectionHeaderHeight + CosmicNeonTheme.PadS * 0.75f + TileHeight;
            var cursorX = new float[lineW.Length];
            int tileIndex = 0;
            for (int s = 0; s < _scratchCounts.Count; s++)
            {
                int l = _scratchLines[s];
                float extra = lineSections[l] > 1 ? (innerW - lineW[l]) / (lineSections[l] - 1) : 0f;
                if (cursorX[l] > 0f) cursorX[l] += SectionGap + extra;
                int c = _scratchCounts[s];
                int cols = Mathf.Min(c, MaxColumns);
                float secW = cols * TileWidth + Mathf.Max(0, cols - 1) * TileGap;
                float y0 = l * (lineH + CosmicNeonTheme.PadM);
                AddSectionHeader(sectionNames[s], cursorX[l], y0, secW);
                for (int k = 0; k < c; k++)
                {
                    int col = k % MaxColumns, rowInSec = k / MaxColumns;
                    float x = cursorX[l] + col * (TileWidth + TileGap);
                    float y = y0 + SectionHeaderHeight + CosmicNeonTheme.PadS * 0.75f + rowInSec * (TileHeight + TileGap);
                    AddTile(FindTileOfSection(all, sectionNames[s], k), new Vector2(x, -y), l + rowInSec, tileIndex++);
                }
                cursorX[l] += secW;
            }

            float contentH = lines * lineH + Mathf.Max(0, lines - 1) * CosmicNeonTheme.PadM;
            LayoutPanel(innerW, contentH);
            ApplyHighlight();
            if (_open) ShowInfoFor(_highlightTile);
            if (!_animating) ApplyRevealState(1f, 0f);
        }

        void AddSection(List<HudShortcutsMenuModel.Tile> all, string group, List<string> names)
        {
            int n = 0;
            for (int i = 0; i < all.Count; i++) if (all[i].Group == group) n++;
            if (n == 0) return;
            names.Add(group);
            _scratchCounts.Add(n);
        }

        static HudShortcutsMenuModel.Tile FindTileOfSection(List<HudShortcutsMenuModel.Tile> all, string group, int k)
        {
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Group != group) continue;
                if (k == 0) return all[i];
                k--;
            }
            return all[0];
        }

        void LayoutPanel(float innerW, float contentH)
        {
            float pad = CosmicNeonTheme.PadL;
            float headerH = CosmicNeonTheme.PadM + 30f + CosmicNeonTheme.PadM;   // título + sublinhado
            float footerH = InfoBarHeight + CosmicNeonTheme.PadM * 2f;              // barra de info + respiro
            var parent = transform as RectTransform;
            float screenH = parent != null && parent.rect.height > 1f ? parent.rect.height : 1080f;
            float maxH = Mathf.Min(screenH * MaxScreenHeightFraction, screenH - _panelBottomY - CosmicNeonTheme.PadL);
            float viewH = contentH;
            bool scroll = headerH + contentH + footerH > maxH;
            if (scroll) viewH = Mathf.Max(TileHeight, maxH - headerH - footerH);
            float scrollW = scroll ? 6f + CosmicNeonTheme.PadS : 0f;

            _panelW = innerW + pad * 2f + scrollW;
            _panelH = headerH + viewH + footerH;
            _listRt.sizeDelta = new Vector2(_panelW, _panelH);
            _listRt.anchoredPosition = new Vector2(PanelRightX, _panelBottomY);

            // margem de 8 no viewport para o glow dos blocos não ser cortado
            float glow = CosmicNeonTheme.PadS;
            _viewportRt.offsetMin = new Vector2(pad - glow, 0f);
            _viewportRt.offsetMax = new Vector2(-(pad - glow) - scrollW, 0f);
            _viewportRt.sizeDelta = new Vector2(_viewportRt.sizeDelta.x, viewH + glow * 2f);
            _viewportRt.anchoredPosition = new Vector2(_viewportRt.anchoredPosition.x, -(headerH - glow));
            _contentRt.sizeDelta = new Vector2(0f, contentH + glow * 2f);
            _scroll.enabled = scroll;
            _scrollbarGo.SetActive(scroll);
            if (scroll)
            {
                var srt = (RectTransform)_scrollbarGo.transform;
                srt.sizeDelta = new Vector2(5f, viewH);
                srt.anchoredPosition = new Vector2(-pad * 0.5f, -headerH);
            }
            _contentRt.anchoredPosition = Vector2.zero;
        }

        void AddSectionHeader(string group, float x, float y, float w)
        {
            var go = new GameObject("Section_" + group, typeof(RectTransform));
            go.transform.SetParent(_contentRt, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x + CosmicNeonTheme.PadS, -(y + CosmicNeonTheme.PadS));
            rt.sizeDelta = new Vector2(w, SectionHeaderHeight);
            var bar = CosmicNeonGraphic.Create(rt, "HeaderBar", CosmicNeonStyle.Bar, x * 0.001f);
            bar.Intensity = 0.85f;
            string up = group.ToUpperInvariant();
            string sp = Spaced(up);
            var t = CreateText(rt, "Label", MeasureText(sp, 10) <= w - 12f ? sp : up, 10, FontStyle.Bold, CosmicNeonTheme.TextAccent, TextAnchor.MiddleLeft);
            t.rectTransform.offsetMin = new Vector2(6f, 1f);
            _dynamic.Add(go);
        }

        void AddTile(HudShortcutsMenuModel.Tile tile, Vector2 pos, int line, int index)
        {
            var go = new GameObject("Tile_" + tile.Action, typeof(RectTransform), typeof(CanvasRenderer), typeof(CanvasGroup));
            go.transform.SetParent(_contentRt, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            var basePos = new Vector2(pos.x + CosmicNeonTheme.PadS, pos.y - CosmicNeonTheme.PadS);
            rt.anchoredPosition = basePos;
            rt.sizeDelta = new Vector2(TileWidth, TileHeight);
            var frame = go.AddComponent<CosmicNeonGraphic>();
            frame.Style = CosmicNeonStyle.Tile;
            frame.Seed = index * 0.137f;
            frame.raycastTarget = true;
            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = frame;
            int idx = index;
            btn.onClick.AddListener(() => OnTileClicked(idx));
            var ev = go.AddComponent<HudShortcutsRowPointer>();
            ev.Index = idx;
            ev.Owner = this;

            var ico = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            ico.transform.SetParent(rt, false);
            var irt = (RectTransform)ico.transform;
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 1f);
            irt.sizeDelta = new Vector2(30f, 30f);
            irt.anchoredPosition = new Vector2(0f, -7f);
            var raw = ico.GetComponent<RawImage>();
            raw.texture = CosmicNeonIcons.Get(tile.IconId);
            raw.raycastTarget = false;

            float capW = Mathf.Clamp(MeasureText(tile.Keycap, 10) + 10f, 20f, TileWidth - 6f);
            var cap = new GameObject("Keycap", typeof(RectTransform), typeof(CanvasRenderer));
            cap.transform.SetParent(rt, false);
            var crt = (RectTransform)cap.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(capW, 17f);
            crt.anchoredPosition = new Vector2(0f, 6f);
            var capFrame = cap.AddComponent<CosmicNeonGraphic>();
            capFrame.Style = CosmicNeonStyle.Keycap;
            CreateText(crt, "CapTxt", tile.Keycap, 10, FontStyle.Bold, CosmicNeonTheme.TextKey, TextAnchor.MiddleCenter);

            _tiles.Add(tile);
            _tileRts.Add(rt);
            _tileGroups.Add(go.GetComponent<CanvasGroup>());
            _tileFrames.Add(frame);
            _tileKeyFrames.Add(capFrame);
            _tileBasePos.Add(basePos);
            _tileLine.Add(line);
            _dynamic.Add(go);
        }

        float MeasureText(string s, int size)
        {
            if (string.IsNullOrEmpty(s) || _font == null) return 0f;
            _font.RequestCharactersInTexture(s, size, FontStyle.Bold);
            float w = 0f;
            for (int i = 0; i < s.Length; i++)
                if (_font.GetCharacterInfo(s[i], out var ci, size, FontStyle.Bold)) w += ci.advance;
            return w;
        }

        static string Spaced(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var chars = new char[s.Length * 2 - 1];
            for (int i = 0, j = 0; i < s.Length; i++)
            {
                chars[j++] = s[i];
                if (i < s.Length - 1) chars[j++] = ' ';
            }
            return new string(chars);
        }

        // ------------------------------------------------------------------ animação

        static float EaseOutCubic(float x) { x = Mathf.Clamp01(x); float k = 1f - x; return 1f - k * k * k; }

        void StepAnimation(float dt)
        {
            if (_listGo == null) { _animating = false; return; }
            _animT += dt;
            if (_open)
            {
                float e = EaseOutCubic(_animT / OpenDuration);
                _listGroup.alpha = e;
                _listRt.localScale = new Vector3(0.96f + 0.04f * e, 0.96f + 0.04f * e, 1f);
                _listRt.anchoredPosition = new Vector2(PanelRightX, _panelBottomY - (1f - e) * 18f);
                float last = TileRevealDelay + Mathf.Max(0, _tiles.Count - 1) * TileStagger + TileRevealDuration;
                ApplyRevealState(1f, _animT);
                if (_animT >= Mathf.Max(OpenDuration, last)) { _animating = false; ApplyRevealState(1f, 99f); }
                _listGroup.interactable = true;
                _listGroup.blocksRaycasts = true;
            }
            else
            {
                float e = 1f - Mathf.Clamp01(_animT / CloseDuration);
                _listGroup.alpha = e;
                _listRt.localScale = new Vector3(0.98f + 0.02f * e, 0.98f + 0.02f * e, 1f);
                _listRt.anchoredPosition = new Vector2(PanelRightX, _panelBottomY - (1f - e) * 10f);
                _listGroup.interactable = false;
                _listGroup.blocksRaycasts = false;
                if (_animT >= CloseDuration)
                {
                    _animating = false;
                    _listGo.SetActive(false);
                    _listRt.localScale = Vector3.one;
                    _listRt.anchoredPosition = new Vector2(PanelRightX, _panelBottomY);
                }
            }
        }

        /// <summary>Revelação escalonada: cada bloco sobe 8u e acende em sequência (delay por índice).</summary>
        void ApplyRevealState(float _, float t)
        {
            for (int i = 0; i < _tileRts.Count; i++)
            {
                float local = (t - TileRevealDelay - i * TileStagger) / TileRevealDuration;
                float e = EaseOutCubic(local);
                if (_tileGroups[i] != null) _tileGroups[i].alpha = e;
                if (_tileRts[i] != null) _tileRts[i].anchoredPosition = _tileBasePos[i] + new Vector2(0f, -(1f - e) * 8f);
            }
        }

        // ------------------------------------------------------------------ interação

        internal void OnRowHover(int index) => HighlightTile(index);
        internal void OnTileHover(int index) => HighlightTile(index);

        internal void OnTileClicked(int index)
        {
            if (index < 0 || index >= _tiles.Count) return;
            HighlightTile(index);
            var tile = _tiles[index];
            if (!tile.CanInvoke) return;
            var host = _hostFactory != null ? _hostFactory() : ResolveHostFallback();
            if (GameplayShortcutRouter.TryInvokeSafe(host, tile.Action))
                SetOpen(false);
        }

        /// <summary>Compat: clique por índice de <see cref="Rows"/>.</summary>
        internal void OnRowClicked(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _rows.Count || _rows[rowIndex].IsGroupHeader) return;
            var a = _rows[rowIndex].Action;
            for (int i = 0; i < _tiles.Count; i++)
                if (_tiles[i].Covers(a)) { OnTileClicked(i); return; }
        }

        GameplayShortcutHost ResolveHostFallback()
        {
            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null) return boot.BuildShortcutHost();
            var khar = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (khar != null) return khar.BuildShortcutHost();
            var ship = FindFirstObjectByType<MotherShipInteriorRuntimeController>();
            if (ship != null) return ship.BuildShortcutHost();
            return null;
        }

        void HandleGamepadNavigation()
        {
            if (_tiles.Count == 0) return;
            var gp = Gamepad.current;
            int cur = Mathf.Clamp(_highlightTile, 0, _tiles.Count - 1);
            int next = cur;
            if (GameInputBindings.WasPressed(GameInputAction.MoveLeft) || (gp != null && gp.dpad.left.wasPressedThisFrame))
                next = (cur - 1 + _tiles.Count) % _tiles.Count;
            else if (GameInputBindings.WasPressed(GameInputAction.MoveRight) || (gp != null && gp.dpad.right.wasPressedThisFrame))
                next = (cur + 1) % _tiles.Count;
            else if (GameInputBindings.WasPressed(GameInputAction.MoveForward) || (gp != null && gp.dpad.up.wasPressedThisFrame))
                next = NearestInLine(cur, -1);
            else if (GameInputBindings.WasPressed(GameInputAction.MoveBack) || (gp != null && gp.dpad.down.wasPressedThisFrame))
                next = NearestInLine(cur, 1);
            if (next != cur)
            {
                HighlightTile(next);
                return;
            }
            if (GameInputBindings.WasPressed(GameInputAction.Interact)
                || GameInputBindings.WasPressed(GameInputAction.Confirm)
                || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.buttonWest.wasPressedThisFrame)))
                OnTileClicked(cur);
        }

        int NearestInLine(int from, int dir)
        {
            int target = _tileLine[from] + dir;
            float x = _tileBasePos[from].x;
            int best = from;
            float bestD = float.MaxValue;
            for (int i = 0; i < _tiles.Count; i++)
            {
                if (_tileLine[i] != target) continue;
                float d = Mathf.Abs(_tileBasePos[i].x - x);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        void ApplyHighlight()
        {
            for (int i = 0; i < _tileFrames.Count; i++)
            {
                bool on = i == _highlightTile;
                if (_tileFrames[i] != null) _tileFrames[i].State = on ? CosmicNeonState.Selected : CosmicNeonState.Normal;
                if (_tileKeyFrames[i] != null) _tileKeyFrames[i].State = on ? CosmicNeonState.Selected : CosmicNeonState.Normal;
            }
        }

        void ScrollToHighlighted()
        {
            if (_scroll == null || !_scroll.enabled || _highlightTile < 0 || _highlightTile >= _tileRts.Count) return;
            float contentH = _contentRt.rect.height;
            float viewH = _viewportRt.rect.height;
            if (contentH <= viewH + 1f) { _scroll.verticalNormalizedPosition = 1f; return; }
            float range = contentH - viewH;
            float viewTop = (1f - _scroll.verticalNormalizedPosition) * range;
            float top = -_tileBasePos[_highlightTile].y - SectionHeaderHeight;
            float bottom = -_tileBasePos[_highlightTile].y + TileHeight + CosmicNeonTheme.PadS;
            if (top < viewTop) viewTop = top;
            else if (bottom > viewTop + viewH) viewTop = bottom - viewH;
            _scroll.verticalNormalizedPosition = 1f - Mathf.Clamp(viewTop, 0f, range) / range;
        }

        void ShowInfoFor(int index)
        {
            if (_infoTitle == null) return;
            if (index < 0 || index >= _tiles.Count)
            {
                _infoTitle.text = "";
                _infoBody.text = SubtitleLabel;
                _infoHint.text = "";
                _infoKeyRt.gameObject.SetActive(false);
                return;
            }
            var t = _tiles[index];
            _infoKeyRt.gameObject.SetActive(true);
            _infoKey.text = t.Keycap;
            float kw = Mathf.Max(26f, MeasureText(t.Keycap, 12) + 14f);
            _infoKeyRt.sizeDelta = new Vector2(kw, 20f);
            _infoTitle.text = t.Label.ToUpperInvariant();
            var trt = _infoTitle.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0f, 1f);
            trt.offsetMin = new Vector2(CosmicNeonTheme.PadM + kw + CosmicNeonTheme.PadS, -(CosmicNeonTheme.PadS + 20f));
            trt.offsetMax = new Vector2(-180f, -CosmicNeonTheme.PadS);
            _infoBody.text = t.Description;
            _infoHint.text = t.CanInvoke ? "Clique ou [A] para abrir" : "Só consulta";
        }

        // ------------------------------------------------------------------ util

        Text CreateText(Transform parent, string name, string content, int size, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.font = _font != null ? _font : PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.text = content ?? "";
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0.02f, 0.08f, 0.9f);
            sh.effectDistance = new Vector2(0f, -1f);
            return t;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void DestroyGo(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
    }

    /// <summary>Hover do mouse num bloco do menu Atalhos (não usa o tooltip padrão do Unity).</summary>
    public sealed class HudShortcutsRowPointer : MonoBehaviour, IPointerEnterHandler
    {
        public int Index;
        public HudShortcutsMenu Owner;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Owner?.OnTileHover(Index);
        }
    }

    /// <summary>Acende o neon (estado Hover) enquanto o mouse está em cima; preserva Selected.</summary>
    public sealed class HudShortcutsHoverState : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public CosmicNeonGraphic Target;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Target != null && Target.State == CosmicNeonState.Normal) Target.State = CosmicNeonState.Hover;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Target != null && Target.State == CosmicNeonState.Hover) Target.State = CosmicNeonState.Normal;
        }
    }
}
