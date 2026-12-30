using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>Dados de um membro mostrado no painel/HUD (lidos do GameSession a cada abertura/quadro).</summary>
    public struct PartyMemberView
    {
        public string MemberId;
        public string Name;
        public string Role;
        public int Hp, MaxHp;
        public bool IsLeader;
        public bool IsDowned;
        public Texture Portrait;
        public int Mp, MaxMp;
        /// <summary>Chave do retrato no catálogo (ex.: "valerius_korr"); vazio = usa o MemberId.</summary>
        public string PortraitKey;
        /// <summary>Ícone de papel na barra lateral: "tank", "dps", "healer" ou "mage"; vazio = deduz pelo id.</summary>
        public string RoleIcon;
        /// <summary>Fome e Sede normalizados (0..1) do personagem secundário/líder; valores <= 0 com HasSurvivalData indicam esgotado.</summary>
        public float Hunger01;
        public float Thirst01;
        public bool HasSurvivalData;
        public bool DiedFromSurvival;
        /// <summary>Nível do membro (selo "Nv. X" no card da party); &lt;= 0 = sem dado (selo oculto).</summary>
        public int Level;
        /// <summary>Buffs/poções ativos do membro (ícones pequenos com duração logo abaixo do retrato); null/vazio = nenhum.</summary>
        public System.Collections.Generic.List<PlanetDiscover.Presentation.UI.HeroActiveEffectViewData> Buffs;
    }

    /// <summary>
    /// Painel "Controle da IA dos Parceiros": lista o grupo (retrato, HP, modo) e as opções da IA do parceiro:
    /// Modo (Agressivo/Defensivo/Passivo/Seguir), Alvo, Habilidades, Poção e Distância. Muda a
    /// <see cref="PartnerAiSettings"/> do save na hora — a IA do combate lê a mesma instância.
    /// </summary>
    public sealed class PartnerAiControlPanel : MonoBehaviour
    {
        public const int SortingOrder = 275;
        public const float Space8 = 8f;
        public const float Space12 = 12f;
        public const float Space16 = 16f;
        public const float MemberRowHeight = 112f;
        public const float MemberRowGap = 8f;
        public const float MemberTextLeft = 124f;
        public const float MemberTextRightPad = 212f;
        public const float MemberRowPadTop = 16f;
        public const float MemberNameHeight = 24f;
        public const float MemberNameToRoleGap = 2f;
        public const float MemberRoleHeight = 18f;
        public const float MemberRoleToHpGap = 6f;
        public const float MemberHpHeight = 20f;
        public const float ChipHeight = 44f;
        public const float ChipSpacing = 8f;
        public const float GroupTitleHeight = 20f;
        public const float ModeCellWidth = 280f;
        public const float ModeCellHeight = 88f;
        public const float WellLeft = 128f;
        public const float WellRight = 128f;
        public const float WellTop = 120f;
        public const float WellBottom = 118f;
        public const float FooterHeight = 48f;
        public const float ResetHeight = 48f;
        public const float PortraitSize = 88f;

        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }
        public event Action Closed;
        public event Action<PartnerAiSettings> SettingsChanged;
        /// <summary>Card de um membro clicado na coluna GRUPO (MemberId). O líder atual também dispara; quem ouve decide.</summary>
        public event Action<string> MemberCardClicked;

        private PartnerAiSettings _settings;
        private readonly List<Chip> _modeChips = new List<Chip>();
        private readonly List<Chip> _targetChips = new List<Chip>();
        private readonly List<Chip> _skillChips = new List<Chip>();
        private readonly List<Chip> _potionChips = new List<Chip>();
        private readonly List<Chip> _distChips = new List<Chip>();
        private Text _modeDesc;
        private RectTransform _memberList;
        private readonly List<MemberRow> _rows = new List<MemberRow>();
        private RectTransform _card;
        private RectTransform _leftCol;
        private RectTransform _rightCol;
        private RectTransform _resetRt;
        private RectTransform _closeRt;
        private RectTransform _hintsRt;
        private float _optionsContentH;
        private CanvasGroup _group;
        private float _anim;

        public RectTransform CardRect => _card;
        public RectTransform ModeGroupRect { get; private set; }
        public RectTransform OptionsGroupRect { get; private set; }
        public RectTransform MembersRect => _memberList;

        private sealed class Chip
        {
            public Button Button;
            public Image Frame;
            public Image Icon;
            public Outline IconGlow;
            public Text Label;
            public int Value;
        }

        private sealed class MemberRow
        {
            public RectTransform Root;
            public RawImage Portrait;
            public Text Initial, Name, Role, Mode;
            public Image HpFill, ModeGem;
            public Text HpText;
            public string MemberId;
            public bool IsLeader;
        }

        public void Build(Transform host)
        {
            if (Canvas != null) return;
            Canvas = PartyUiKit.CreateCanvas(host, "PartnerAiPanelCanvas", SortingOrder);
            var root = PartyUiKit.Stretch(PartyUiKit.Rect(Canvas.transform, "AiRoot"));
            _group = root.gameObject.AddComponent<CanvasGroup>();
            var dim = PartyUiKit.Solid(root, "Backdrop", new Color(0.01f, 0.015f, 0.03f, 0.62f));
            dim.raycastTarget = true;

            // Moldura 9-slice (arte nativa 1306×694). A altura acompanha o conteúdo, não fica presa em 1020.
            _card = PartyUiKit.Place(PartyUiKit.Rect(root, "AiCard"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(PartyUiKit.AiPanelNativeWidth, PartyUiKit.AiPanelNativeHeight));
            PartyUiKit.Frame(_card, PartyUiKit.TexAiPanel, PartyUiKit.BorderAiPanel, 1f);

            var titleRt = PartyUiKit.Place(PartyUiKit.Rect(_card, "TitlePlate"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -58f), new Vector2(440f, 68f));
            var title = PartyUiKit.Label(titleRt, "Title", "IA DO GRUPO", PartyUiKit.BodyFont, 34,
                new Color(1.00f, 0.95f, 0.78f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false);
            PartyUiKit.Stretch((RectTransform)title.transform, 10, 2, 10, 2);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 24;
            title.resizeTextMaxSize = 36;
            title.alignByGeometry = true;
            var titleOutline = title.gameObject.AddComponent<Outline>();
            titleOutline.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.98f);
            titleOutline.effectDistance = new Vector2(2.2f, -2.2f);
            var titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.92f);
            titleShadow.effectDistance = new Vector2(2.5f, -3.0f);

            // ---------- Coluna do grupo (altura no conteúdo; Restaurar padrão logo abaixo da lista) ----------
            _leftCol = PartyUiKit.Place(PartyUiKit.Rect(_card, "Members"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(WellLeft, -WellTop), new Vector2(380f, 200f));
            _memberList = _leftCol;
            var lh = PartyUiKit.Label(_leftCol, "Hdr", "GRUPO", PartyUiKit.BodyFont, 16, PartyUiKit.GoldDim, TextAnchor.UpperLeft, FontStyle.Bold);
            Row((RectTransform)lh.transform, 0, 24);

            // ---------- Opções ----------
            float rightW = PartyUiKit.AiPanelNativeWidth - 528f - WellRight;
            _rightCol = PartyUiKit.Place(PartyUiKit.Rect(_card, "Options"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(528f, -WellTop), new Vector2(rightW, 200f));
            var right = _rightCol;

            float y = 0f;
            ModeGroupRect = Group(right, "MODO DE COMPORTAMENTO", ref y, 4, _modeChips,
                new[] { PartnerAiLabels.Mode(PartnerAiMode.Aggressive), PartnerAiLabels.Mode(PartnerAiMode.Defensive),
                        PartnerAiLabels.Mode(PartnerAiMode.Passive), PartnerAiLabels.Mode(PartnerAiMode.Follow) },
                new[] { "1", "2", "3", "4" }, v => Mutate(s => s.Mode = (PartnerAiMode)v), modeGrid: true);
            _modeDesc = PartyUiKit.Label(right, "ModeDesc", "", PartyUiKit.BodyFont, 17, PartyUiKit.TextSoft, TextAnchor.UpperLeft, FontStyle.Italic);
            Row((RectTransform)_modeDesc.transform, y, 24); y += 24f + Space12;

            float optTop = y;
            Group(right, "ALVO", ref y, 3, _targetChips,
                new[] { PartnerAiLabels.Target(PartnerTargetPolicy.AssistHero), PartnerAiLabels.Target(PartnerTargetPolicy.Nearest), PartnerAiLabels.Target(PartnerTargetPolicy.Weakest) },
                null, v => Mutate(s => s.Target = (PartnerTargetPolicy)v));
            Group(right, "HABILIDADES (Corte Solar Supremo)", ref y, 2, _skillChips,
                new[] { PartnerAiLabels.Skill(PartnerSkillPolicy.Auto), PartnerAiLabels.Skill(PartnerSkillPolicy.SaveForBoss) },
                null, v => Mutate(s => s.Skill = (PartnerSkillPolicy)v));
            var potLabels = new string[PartnerAiSettings.PotionThresholdOptions.Length];
            for (int i = 0; i < potLabels.Length; i++) potLabels[i] = PartnerAiLabels.Potion(PartnerAiSettings.PotionThresholdOptions[i]);
            Group(right, "BEBER POÇÃO ABAIXO DE", ref y, potLabels.Length, _potionChips, potLabels, null,
                v => Mutate(s => s.PotionThresholdPercent = PartnerAiSettings.PotionThresholdOptions[v]));
            Group(right, "DISTÂNCIA DO HERÓI", ref y, 3, _distChips,
                new[] { PartnerAiLabels.Distance(PartnerKeepDistance.Close), PartnerAiLabels.Distance(PartnerKeepDistance.Medium), PartnerAiLabels.Distance(PartnerKeepDistance.Far) },
                null, v => Mutate(s => s.KeepDistance = (PartnerKeepDistance)v));
            OptionsGroupRect = PartyUiKit.Rect(right, "OptionsArea");
            Row(OptionsGroupRect, optTop, y - optTop);

            // ---------- Restaurar padrão (vai para logo abaixo da lista no FitLayout) ----------
            var reset = PartyUiKit.Button(_leftCol, "BtnReset", "Restaurar padrão", PartyUiKit.ButtonStyle.Ghost, () => Mutate(s =>
            {
                var d = new PartnerAiSettings { MemberId = s.MemberId };
                s.Mode = d.Mode; s.Target = d.Target; s.Skill = d.Skill; s.PotionThresholdPercent = d.PotionThresholdPercent; s.KeepDistance = d.KeepDistance;
            }), out _);
            _resetRt = (RectTransform)reset.transform;
            PartyUiKit.Place(_resetRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -200f), new Vector2(300f, ResetHeight));

            var close = PartyUiKit.Button(_card, "BtnClose", "Fechar", PartyUiKit.ButtonStyle.Gold, Close, out _);
            _closeRt = (RectTransform)close.transform;
            PartyUiKit.Place(_closeRt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-WellRight, WellBottom), new Vector2(220f, FooterHeight));

            _hintsRt = PartyUiKit.Place(PartyUiKit.Rect(_card, "Hints"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-40f, WellBottom), new Vector2(560f, FooterHeight));
            var hl = _hintsRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = Space8;
            hl.padding = new RectOffset(0, 0, 8, 8);
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = false;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            string closeKey = GameInputBindings.KeycapOf(GameInputAction.Cancel);
            if (string.IsNullOrWhiteSpace(closeKey)) closeKey = "Esc";
            PartyUiKit.MenuKeycap(_hintsRt, closeKey, 26f);
            Hint(_hintsRt, "Fechar");
            var spacer = PartyUiKit.Rect(_hintsRt, "HintSpacer");
            spacer.sizeDelta = new Vector2(Space16, 26f);
            var spLe = spacer.gameObject.AddComponent<LayoutElement>();
            spLe.preferredWidth = Space16;
            spLe.minWidth = Space16;
            PartyUiKit.MenuKeycap(_hintsRt, "1-4", 26f);
            Hint(_hintsRt, "Modo");

            _optionsContentH = y;
            FitLayout(_rows.Count);

            Canvas.gameObject.SetActive(false);
        }


        public const float GroupHeaderHeight = 24f;

        private void FitLayout(int memberCount)
        {
            if (_card == null) return;
            int n = Mathf.Max(0, memberCount);
            // BuildRow começa os membros em y=32 (cabeçalho GRUPO + folga de 8).
            float listH = 32f + n * MemberRowHeight + Mathf.Max(0, n - 1) * MemberRowGap;
            float leftH = listH + Space12 + ResetHeight;
            if (_resetRt != null)
            {
                _resetRt.anchorMin = _resetRt.anchorMax = _resetRt.pivot = new Vector2(0f, 1f);
                _resetRt.anchoredPosition = new Vector2(0f, -(listH + Space12));
                _resetRt.sizeDelta = new Vector2(300f, ResetHeight);
            }
            if (_leftCol != null)
                _leftCol.sizeDelta = new Vector2(380f, leftH);

            float rightH = Mathf.Max(120f, _optionsContentH);
            if (_rightCol != null)
                _rightCol.sizeDelta = new Vector2(_rightCol.sizeDelta.x, rightH);

            float wellH = Mathf.Max(leftH, rightH) + Space16;
            float cardH = WellTop + wellH + Space12 + FooterHeight + WellBottom;
            cardH = Mathf.Clamp(cardH, 640f, 960f);
            _card.sizeDelta = new Vector2(PartyUiKit.AiPanelNativeWidth, cardH);

            if (_closeRt != null)
                PartyUiKit.Place(_closeRt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-WellRight, WellBottom), new Vector2(220f, FooterHeight));
            if (_hintsRt != null)
                PartyUiKit.Place(_hintsRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(-80f, WellBottom), new Vector2(620f, FooterHeight));
        }

        private static void Hint(Transform p, string s)
        {
            var t = PartyUiKit.Label(p, "H", s, PartyUiKit.BodyFont, 14, PartyUiKit.TextSoft, TextAnchor.MiddleCenter);
            ((RectTransform)t.transform).sizeDelta = new Vector2(10 + s.Length * 8.5f, 32);
        }

        private static void Row(RectTransform rt, float top, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(0f, -top);
            rt.sizeDelta = new Vector2(0f, h);
        }

        private RectTransform Group(RectTransform parent, string header, ref float y, int count, List<Chip> chips, string[] labels, string[] keys, Action<int> onPick, bool modeGrid = false)
        {
            var g = PartyUiKit.Rect(parent, "Grp_" + header);
            float groupH = modeGrid ? (GroupTitleHeight + Space8 + ModeCellHeight * 2f + ChipSpacing) : (GroupTitleHeight + Space8 + ChipHeight);
            Row(g, y, groupH);
            var h = PartyUiKit.Label(g, "Hdr", header, PartyUiKit.BodyFont, 15, PartyUiKit.GoldDim, TextAnchor.UpperLeft, FontStyle.Bold);
            Row((RectTransform)h.transform, 0f, 22f);

            if (modeGrid)
            {
                // 2×2 para os botões quase quadrados do Flow (normal / selecionado com brilho ciano).
                var grid = PartyUiKit.Rect(g, "Chips");
                Row(grid, GroupTitleHeight + Space8, ModeCellHeight * 2f + ChipSpacing);
                var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
                gl.cellSize = new Vector2(ModeCellWidth, ModeCellHeight);
                gl.spacing = new Vector2(ChipSpacing, ChipSpacing);
                gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gl.constraintCount = 2;
                gl.childAlignment = TextAnchor.UpperLeft;
                for (int i = 0; i < count; i++)
                {
                    int v = i;
                    var btn = PartyUiKit.Button(grid, "Chip" + i, labels[i], PartyUiKit.ButtonStyle.Ghost, () => onPick(v), out var txt);
                    var start = PartyUiKit.SlicedSprite(PartyUiKit.TexAiModeBtnNormal, PartyUiKit.BorderAiModeBtn);
                    if (start != null)
                    {
                        var img = (Image)btn.targetGraphic;
                        img.sprite = start;
                        img.type = Image.Type.Sliced;
                        img.pixelsPerUnitMultiplier = 2.4f;
                    }
                    var chip = new Chip { Button = btn, Frame = (Image)btn.targetGraphic, Label = txt, Value = v };
                    var iconRt = PartyUiKit.Place(PartyUiKit.Rect(btn.transform, "ModeIcon"),
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(32f, 0f), new Vector2(44f, 44f));
                    var iconImg = iconRt.gameObject.AddComponent<Image>();
                    iconImg.raycastTarget = false;
                    iconImg.preserveAspect = true;
                    var iconTex = PlanetDiscover.Presentation.UI.OrnateUiFrames.Load(PartyUiKit.ModeIconPath((PartnerAiMode)v));
                    if (iconTex != null)
                    {
                        iconImg.sprite = Sprite.Create(iconTex, new Rect(0, 0, iconTex.width, iconTex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                        iconImg.color = Color.white;
                    }
                    var glow = iconRt.gameObject.AddComponent<Outline>();
                    glow.effectColor = new Color(0.45f, 0.96f, 1f, 0f);
                    glow.effectDistance = new Vector2(2.4f, -2.4f);
                    glow.enabled = false;
                    chip.Icon = iconImg;
                    chip.IconGlow = glow;
                    var lrt = (RectTransform)txt.transform;
                    PartyUiKit.Stretch(lrt, 62, 8, 30, 8);
                    txt.alignment = TextAnchor.MiddleLeft;
                    txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                    txt.resizeTextMinSize = 12;
                    txt.resizeTextMaxSize = 18;
                    if (keys != null)
                    {
                        var kc = PartyUiKit.Keycap(btn.transform, keys[i], 22f);
                        PartyUiKit.Place(kc, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(22f, 22f));
                    }
                    chips.Add(chip);
                }
                y += groupH + Space12;
                return g;
            }

            var rowRt = PartyUiKit.Rect(g, "Chips");
            Row(rowRt, GroupTitleHeight + Space8, ChipHeight);
            var hl = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = ChipSpacing; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            for (int i = 0; i < count; i++)
            {
                int v = i;
                string label = keys != null ? $"{labels[i]}" : labels[i];
                var btn = PartyUiKit.Button(rowRt, "Chip" + i, label, PartyUiKit.ButtonStyle.Ghost, () => onPick(v), out var txt);
                var le = btn.gameObject.GetComponent<LayoutElement>() ?? btn.gameObject.AddComponent<LayoutElement>();
                le.minHeight = ChipHeight;
                le.preferredHeight = ChipHeight;
                le.flexibleHeight = 0f;
                var chip = new Chip { Button = btn, Frame = (Image)btn.targetGraphic, Label = txt, Value = v };
                if (keys != null)
                {
                    var kc = PartyUiKit.Keycap(btn.transform, keys[i], 26f);
                    PartyUiKit.Place(kc, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(26f, 26f));
                    var lrt = (RectTransform)txt.transform;
                    lrt.offsetMin = new Vector2(34f, lrt.offsetMin.y);
                }
                chips.Add(chip);
            }
            y += groupH + Space12;
            return g;
        }

        private void Mutate(Action<PartnerAiSettings> change)
        {
            if (_settings == null) return;
            change(_settings);
            _settings.Sanitize();
            RefreshChips();
            SettingsChanged?.Invoke(_settings);
        }

        public void Open(PartnerAiSettings settings, IList<PartyMemberView> members)
        {
            _settings = settings ?? new PartnerAiSettings();
            _settings.Sanitize();
            RebuildMembers(members);
            RefreshChips();
            IsOpen = true;
            _anim = 0f;
            Canvas.gameObject.SetActive(true);
            ApplyAnim(0f);
            PartyUiInputGate.Set("ai-panel", true);
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("party_ai", true);
        }

        public int ClosedOnFrame { get; private set; } = -1;

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ClosedOnFrame = Time.frameCount;
            Canvas.gameObject.SetActive(false);
            PartyUiInputGate.Set("ai-panel", false);
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("party_ai", false);
            Closed?.Invoke();
        }

        public void RefreshMembers(IList<PartyMemberView> members)
        {
            if (members == null) return;
            if (members.Count != _rows.Count) { RebuildMembers(members); return; }
            for (int i = 0; i < members.Count; i++) FillRow(_rows[i], members[i]);
        }

        private void RebuildMembers(IList<PartyMemberView> members)
        {
            foreach (var r in _rows) if (r.Root != null) DestroyNow(r.Root.gameObject);
            _rows.Clear();
            if (members == null) return;
            for (int i = 0; i < members.Count; i++)
            {
                var r = BuildRow(_memberList, i);
                FillRow(r, members[i]);
                _rows.Add(r);
            }
            FitLayout(_rows.Count);
        }

        private static void DestroyNow(GameObject go)
        {
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        private MemberRow BuildRow(RectTransform parent, int index)
        {
            var r = new MemberRow();
            r.Root = PartyUiKit.Rect(parent, "Member" + index);
            Row(r.Root, 32f + index * (MemberRowHeight + MemberRowGap), MemberRowHeight);
            PartyUiKit.Frame(r.Root, PartyUiKit.TexDeityGold, PartyUiKit.BorderDeity, 1.4f);
            // Retrato limpo (recorte com alpha), sem caixa nem moldura em volta do rosto.
            var slot = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "Slot"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12f + PortraitSize * 0.5f, 0f), new Vector2(PortraitSize, PortraitSize));
            r.Portrait = slot.gameObject.AddComponent<RawImage>();
            r.Portrait.raycastTarget = false;
            r.Portrait.color = Color.clear;
            r.Initial = PartyUiKit.Label(slot, "I", "", PartyUiKit.TitleFont, 40, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)r.Initial.transform);

            // Coluna de texto, de cima para baixo: nome, subtítulo (1 linha) e barra de HP com folga de 6 px.
            float nameY = -MemberRowPadTop;
            float roleY = nameY - MemberNameHeight - MemberNameToRoleGap;
            float hpY = roleY - MemberRoleHeight - MemberRoleToHpGap;
            r.Name = PartyUiKit.Label(r.Root, "Name", "", PartyUiKit.TitleFont, 20, PartyUiKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            PartyUiKit.Place((RectTransform)r.Name.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
                new Vector2(MemberTextLeft, nameY), new Vector2(-MemberTextRightPad, MemberNameHeight));
            r.Name.resizeTextForBestFit = true;
            r.Name.resizeTextMinSize = 14;
            r.Name.resizeTextMaxSize = r.Name.fontSize;
            r.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            r.Name.verticalOverflow = VerticalWrapMode.Truncate;
            r.Role = PartyUiKit.Label(r.Root, "Role", "", PartyUiKit.BodyFont, 13, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            PartyUiKit.Place((RectTransform)r.Role.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
                new Vector2(MemberTextLeft, roleY), new Vector2(-MemberTextRightPad, MemberRoleHeight));
            r.Role.resizeTextForBestFit = false;
            r.Role.horizontalOverflow = HorizontalWrapMode.Overflow;
            r.Role.verticalOverflow = VerticalWrapMode.Truncate;
            var hpRt = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "Hp"), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1),
                new Vector2(MemberTextLeft, hpY), new Vector2(-MemberTextRightPad, MemberHpHeight));
            r.HpFill = PartyUiKit.HpBar(hpRt, out r.HpText);
            var gem = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "ModeGem"), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, -4), new Vector2(64, 64));
            PartyUiKit.Frame(gem, PartyUiKit.TexCardSlot, PartyUiKit.BorderSlot, 4f);
            r.ModeGem = PartyUiKit.Solid(gem, "Gem", Color.white);
            PartyUiKit.Stretch((RectTransform)r.ModeGem.transform, 10, 10, 10, 10);
            r.Mode = PartyUiKit.Label(gem, "M", "", PartyUiKit.BodyFont, 15, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)r.Mode.transform);

            // Card clicável: assume o controle do herói (mesmo efeito do [TAB]). Hover/press no mesmo tom dourado dos botões do painel.
            var hit = r.Root.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;
            var frame = r.Root.Find("Frame");
            var frameImg = frame != null ? frame.GetComponent<Image>() : null;
            var btn = r.Root.gameObject.AddComponent<Button>();
            btn.targetGraphic = frameImg != null ? frameImg : hit;
            if (frameImg != null) frameImg.raycastTarget = false;
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.08f, 0.96f, 1f);
            colors.pressedColor = new Color(0.82f, 0.78f, 0.70f, 1f);
            colors.selectedColor = Color.white;
            colors.colorMultiplier = 1.25f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            var row = r;
            btn.onClick.AddListener(() =>
            {
                if (!IsOpen || string.IsNullOrEmpty(row.MemberId)) return;
                MemberCardClicked?.Invoke(row.MemberId);
            });
            return r;
        }

        /// <summary>
        /// Recorte 2D (*_cut) do catálogo. O líder usa <see cref="PartyMemberView.PortraitKey"/>
        /// (Journey.HeroPortraitId). O rig 3D não substitui o retrato escolhido.
        /// </summary>
        public static Texture2D LoadCatalogPortrait(PartyMemberView m)
        {
            if (!string.IsNullOrWhiteSpace(m.PortraitKey))
            {
                var byKey = CharacterPortraitView.LoadPreferred(m.PortraitKey)
                            ?? CharacterPortraitView.LoadPreferredPlayer(m.PortraitKey, false);
                if (byKey != null) return byKey;
            }
            if (m.IsLeader)
            {
                var hero = CharacterPortraitView.LoadPreferred("hero")
                           ?? CharacterPortraitView.LoadPreferredPlayer(
                               CharacterPortraitCatalog.ActivePlayerPortraitId,
                               CharacterPortraitCatalog.ActiveHeroIsFemale);
                if (hero != null) return hero;
            }
            if (!string.IsNullOrWhiteSpace(m.MemberId))
            {
                var byId = CharacterPortraitView.LoadPreferred(m.MemberId);
                if (byId != null) return byId;
            }
            string asset = CharacterPortraitCatalog.ResolveForPartyMember(
                m.IsLeader, m.MemberId, null, m.Name, null);
            if (string.IsNullOrEmpty(asset)) return null;
            return CharacterPortraitView.LoadPreferred(asset)
                   ?? Resources.Load<Texture2D>(CharacterPortraitCatalog.ResourceFolder + asset)
                   ?? Resources.Load<Texture2D>("Textures/UI/Portraits/" + asset);
        }

        private static Texture ResolvePortrait(PartyMemberView m)
        {
            var cut = LoadCatalogPortrait(m);
            return cut != null ? cut : m.Portrait;
        }


        /// <summary>Subtítulo em uma linha só; se não couber, corta com reticências.</summary>
        public static void SetSingleLineEllipsis(Text t, string value)
        {
            if (t == null) return;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = false;
            string s = value ?? "";
            t.text = s;
            var rt = (RectTransform)t.transform;
            float maxW = rt.rect.width;
            if (maxW <= 1f)
            {
                var parent = rt.parent as RectTransform;
                float parentW = parent != null ? parent.rect.width : 0f;
                if (parentW <= 1f) parentW = 380f;
                maxW = Mathf.Max(8f, parentW + rt.sizeDelta.x);
            }
            if (string.IsNullOrEmpty(s) || t.preferredWidth <= maxW + 0.5f) return;
            const string ell = "…";
            int lo = 0, hi = s.Length, best = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                t.text = s.Substring(0, mid) + ell;
                if (t.preferredWidth <= maxW + 0.5f) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            t.text = best > 0 ? s.Substring(0, best) + ell : ell;
        }

        private void FillRow(MemberRow r, PartyMemberView m)
        {
            r.MemberId = m.MemberId;
            r.IsLeader = m.IsLeader;
            var portrait = ResolvePortrait(m);
            r.Portrait.texture = portrait;
            r.Portrait.color = portrait != null ? Color.white : Color.clear;
            r.Portrait.uvRect = new Rect(0f, 0f, 1f, 1f);
            r.Initial.text = portrait != null ? "" : (string.IsNullOrEmpty(m.Name) ? "?" : m.Name.Substring(0, 1));
            r.Name.text = m.Name;
            SetSingleLineEllipsis(r.Role, m.IsDowned ? "CAÍDO — levanta no checkpoint" : m.Role);
            PartyUiKit.SetHp(r.HpFill, r.HpText, m.Hp, m.MaxHp);
            if (m.IsLeader)
            {
                r.ModeGem.color = new Color(0.20f, 0.30f, 0.42f, 0.9f);
                r.Mode.text = "LÍDER";
                r.Mode.fontSize = 11;
            }
            else
            {
                var mode = _settings != null ? _settings.Mode : PartnerAiMode.Aggressive;
                ApplyModeGem(r.ModeGem, r.Mode, mode);
            }
        }

        public static void ApplyModeGem(Image gem, Text label, PartnerAiMode mode)
        {
            var icon = PlanetDiscover.Presentation.UI.OrnateUiFrames.Load(PartyUiKit.ModeIconPath(mode));
            if (icon != null)
            {
                gem.sprite = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                gem.color = Color.white;
                label.text = "";
                return;
            }
            var c = PartyUiKit.ModeColor(mode);
            gem.sprite = PlanetDiscover.Presentation.UI.HudUiKit.WhiteSprite;
            gem.color = new Color(c.r * 0.38f, c.g * 0.38f, c.b * 0.38f, 0.95f);
            label.text = PartnerAiLabels.ModeShort(mode);
            label.color = c;
            label.fontSize = 14;
        }

        private void RefreshChips()
        {
            if (_settings == null) return;
            Style(_modeChips, (int)_settings.Mode, modeButtons: true);
            Style(_targetChips, (int)_settings.Target);
            Style(_skillChips, (int)_settings.Skill);
            Style(_potionChips, Array.IndexOf(PartnerAiSettings.PotionThresholdOptions, _settings.PotionThresholdPercent));
            Style(_distChips, (int)_settings.KeepDistance);
            if (_modeDesc != null) _modeDesc.text = PartnerAiLabels.ModeDescription(_settings.Mode);
            bool fightOptions = _settings.Mode != PartnerAiMode.Follow;
            SetInteractable(_targetChips, fightOptions && _settings.Mode != PartnerAiMode.Passive);
            SetInteractable(_skillChips, fightOptions);
            foreach (var r in _rows)
                if (r.Mode != null && r.Mode.text != "LÍDER") ApplyModeGem(r.ModeGem, r.Mode, _settings.Mode);
        }

        private static void SetInteractable(List<Chip> chips, bool on)
        {
            foreach (var c in chips)
            {
                c.Button.interactable = on;
                var g = c.Label.color; g.a = on ? 1f : 0.45f; c.Label.color = g;
            }
        }

        private static void Style(List<Chip> chips, int selected, bool modeButtons = false)
        {
            if (modeButtons)
            {
                var onSp = PartyUiKit.SlicedSprite(PartyUiKit.TexAiModeBtnSelected, PartyUiKit.BorderAiModeBtn);
                var offSp = PartyUiKit.SlicedSprite(PartyUiKit.TexAiModeBtnNormal, PartyUiKit.BorderAiModeBtn);
                foreach (var c in chips)
                {
                    bool on = c.Value == selected;
                    var sp = on ? onSp : offSp;
                    if (sp != null)
                    {
                        c.Frame.sprite = sp;
                        c.Frame.type = Image.Type.Sliced;
                        c.Frame.pixelsPerUnitMultiplier = 2.4f;
                    }
                    c.Label.color = on ? new Color(0.75f, 0.98f, 1f) : PartyUiKit.Gold;
                    var sh = c.Label.GetComponent<Shadow>();
                    if (sh != null) sh.enabled = !on;
                    if (c.Icon != null)
                        c.Icon.color = on ? Color.white : new Color(1f, 1f, 1f, 0.92f);
                    if (c.IconGlow != null)
                    {
                        c.IconGlow.enabled = on;
                        c.IconGlow.effectColor = on ? new Color(0.55f, 0.98f, 1f, 0.9f) : new Color(0.45f, 0.96f, 1f, 0f);
                    }
                }
                return;
            }

            var gold = PartyUiKit.SlicedSprite(PartyUiKit.TexGoldButton, PartyUiKit.BorderGoldBtn);
            var ghost = PartyUiKit.SlicedSprite(PartyUiKit.TexGhostRow, PartyUiKit.BorderGhost);
            foreach (var c in chips)
            {
                bool on = c.Value == selected;
                if (on && gold != null) { c.Frame.sprite = gold; c.Frame.pixelsPerUnitMultiplier = 5.2f; }
                else if (!on && ghost != null) { c.Frame.sprite = ghost; c.Frame.pixelsPerUnitMultiplier = 3.6f; }
                c.Label.color = on ? new Color(0.17f, 0.11f, 0.03f) : PartyUiKit.Gold;
                var sh = c.Label.GetComponent<Shadow>();
                if (sh != null) sh.enabled = !on;
            }
        }

        public void ApplyAnim(float dt)
        {
            _anim += dt;
            float t = Mathf.Clamp01(_anim / 0.22f);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            if (_group != null) _group.alpha = e;
            if (_card != null)
            {
                _card.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, e);
                // com o tutorial aberto à direita, o painel desliza para a esquerda (nada fica coberto)
                float targetX = PartnerAiTutorialOverlay.AnyOpen ? DockedLeftX : 0f;
                var p = _card.anchoredPosition;
                p.x = dt >= 0.5f ? targetX : Mathf.MoveTowards(p.x, targetX, dt * 2200f);
                _card.anchoredPosition = p;
            }
        }

        /// <summary>Deslocamento do painel quando o tutorial (470 px à direita) está aberto.</summary>
        public const float DockedLeftX = -262f;

        private void Update()
        {
            if (!IsOpen) return;
            ApplyAnim(Time.unscaledDeltaTime);
            if (_anim < 0.12f) return;
            // Não usa UIInputBlocker.AreGameplayKeysBlocked puro aqui: em Khar-Dûn o próprio PartnerAiPanel
            // ativa khardun-scene-modals via MenuWorldRules.PartyAiPanel, o que bloquearia suas próprias teclas 1..4.
            bool modeHotkeysBlocked =
                GameInputBindings.IsListening
                || GameInputBindings.IsTextInputFocused()
                || UIInputBlocker.IsModalOpenFor("split-character-item-context-menu")
                || Item3DFullInspectorModal.IsAnyOpen
                || PotionActivationAlertModal.IsAnyOpen
                || Time.frameCount <= PotionActivationAlertModal.LastDismissedFrame
                || ClanManagementModalPanel.IsAnyOpen
                || DeathRewindNoticeDriver.ConsumesCancelNow
                || UIInputBlocker.IsModalOpenFor(SpaceDeathModalOverlay.InputGateOwner)
                || UIInputBlocker.IsModalOpenFor(CosmicMapPathMinigameOverlay.ModalOwnerKey)
                || UIInputBlocker.IsModalOpenFor("GlobalOnlineChatInput")
                || HudShortcutsMenu.IsAnyBlockingInput
                || SkillHotbarPickerModal.IsOpen;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && !modeHotkeysBlocked)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Mutate(s => s.Mode = PartnerAiMode.Aggressive);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Mutate(s => s.Mode = PartnerAiMode.Defensive);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Mutate(s => s.Mode = PartnerAiMode.Passive);
                else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Mutate(s => s.Mode = PartnerAiMode.Follow);
            }
            if (PartyCompanionDirector.WasAiPanelKeyPressed())
            {
                Close();
                return;
            }
            if (DesktopInputRouter.WasCloseModalPressed())
            {
                Close();
                PartyCompanionDirector.Active?.TutorialOverlay?.SuppressCancelThisFrame();
                return;
            }
            // Permite apertar [I] / [C] / [E] / [K] diretamente mesmo com o painel da IA aberto (ex.: passos 4–6 do tutorial).
            for (int i = 0; i < GameplayShortcutRouter.CharacterTabActions.Length; i++)
            {
                var action = GameplayShortcutRouter.CharacterTabActions[i];
                if (!GameInputBindings.WasPressed(action)) continue;
                Close();
                var host = PartyCompanionDirector.Active != null && PartyCompanionDirector.Active.Scene != null
                    ? PartyCompanionDirector.Active.Scene.BuildShortcutHost()
                    : GameplayShortcutRouter.LastPolledHost;
                GameplayShortcutRouter.TryInvokeSafe(host, action);
                return;
            }
        }

        /// <summary>Atalho de teste/tutorial: escolhe o modo como se o jogador clicasse.</summary>
        public void PickMode(PartnerAiMode mode) => Mutate(s => s.Mode = mode);

        private void OnDisable()
        {
            if (IsOpen) PartyUiInputGate.Set("ai-panel", false);
        }
    }
}
