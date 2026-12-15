using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Barra lateral da party no HUD (canto superior esquerdo, logo abaixo do cartão de identidade, mesma largura).
    /// Linhas limpas, sem moldura: busto recortado (alpha, sem fundo) com o ícone de papel no canto, nome em branco,
    /// HP vermelho e MP azul em paralelogramo com acento dourado no fim inclinado e um fio dourado separando as linhas.
    /// Clique em qualquer linha abre o Controle da IA (o atalho continua sendo o da ação PartyAI).
    /// </summary>
    public sealed class HudPartyFrame
    {
        public static float Left => HudTopLeftLayout.Margin;
        public static float Top => HudTopLeftLayout.PartyTop;
        public static float Width => HudTopLeftLayout.PartyWidth;
        public const float RowHeight = 62f;
        public const float RowGap = 4f;
        public const int MaxRows = 4;
        public const float Height = RowHeight;   // altura de uma linha (compat.)

        public const string ArtFolder = "Textures/UI/party/sidebar/";
        public const string CutoutFolder = "Textures/UI/Portraits/Cutout/";

        private const float FaceSize = 64f;
        private const float BarLeft = 76f;
        private const float BarWidth = 220f;
        private const float HpBarHeight = 14f;
        private const float MpBarHeight = 5f;
        private const float NeedsBarHeight = 6f;

        private static readonly Color HpColor = new Color(0.86f, 0.20f, 0.17f);
        private static readonly Color HpLowColor = new Color(1f, 0.42f, 0.16f);
        private static readonly Color MpColor = new Color(0.22f, 0.56f, 1f);
        private static readonly Color HungerColor = new Color(0.96f, 0.62f, 0.14f);
        private static readonly Color ThirstColor = new Color(0.18f, 0.82f, 0.98f);
        private static readonly Color NeedCritColor = new Color(0.98f, 0.22f, 0.20f);
        private static readonly Color TrackColor = new Color(0.03f, 0.03f, 0.05f, 0.82f);
        private static readonly Color NumberColor = new Color(1f, 0.96f, 0.86f);

        public RectTransform Root { get; private set; }
        public event Action Clicked;
        public int VisibleRows { get; private set; }

        private readonly List<Row> _rows = new List<Row>();

        private sealed class Row
        {
            public RectTransform Root;
            public RawImage Face;
            public Text Initial, Name, HpText;
            public RectTransform HpFill, MpFill, MpTrack;
            public RectTransform NeedsRow;
            public Image HungerFillImg, ThirstFillImg;
            public Image HpFillImg, Role, Mode;
            public string LastPortraitKey;
            public RectTransform Body;
            public Text LevelText;
            public RectTransform LevelBadge;
            public RectTransform BuffStrip;
            public readonly List<BuffIcon> BuffIcons = new List<BuffIcon>();
            public int BuffCount;
            public float Height = RowHeight;
        }

        private sealed class BuffIcon
        {
            public RectTransform Root;
            public RawImage Icon;
            public Image Frame;
            public Text Timer;
            public string Key;
        }

        public const float BuffIconSize = 22f;
        public const float BuffIconGap = 3f;
        public const float BuffStripHeight = BuffIconSize + 4f;
        public const int MaxBuffIcons = 6;

        public static HudPartyFrame Build(Transform canvasRoot)
        {
            var f = new HudPartyFrame();
            f.BuildInternal(canvasRoot);
            return f;
        }

        private void BuildInternal(Transform canvasRoot)
        {
            Root = PartyUiKit.Place(PartyUiKit.Rect(canvasRoot, "HudPartyFrame"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(Left, -Top), new Vector2(Width, RowHeight));
            for (int i = 0; i < MaxRows; i++) _rows.Add(BuildRow(i));
            SetRowCount(1);
        }

        private Row BuildRow(int index)
        {
            var r = new Row();
            r.Root = PartyUiKit.Place(PartyUiKit.Rect(Root, "PartyRow" + index), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -index * (RowHeight + RowGap)), new Vector2(Width, RowHeight));

            // Fundo escuro translúcido que some para a direita (sem caixa).
            var bg = r.Root.gameObject.AddComponent<RawImage>();
            bg.texture = Resources.Load<Texture2D>(ArtFolder + "party_row_bg");
            bg.color = bg.texture != null ? Color.white : new Color(0.04f, 0.05f, 0.08f, 0.55f);
            bg.raycastTarget = true;
            var btn = r.Root.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => Clicked?.Invoke());

            // Corpo (62 px, topo): retrato + barras. Abaixo dele vive a faixa de buffs (só aparece com buffs).
            var body = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "Body"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(Width, RowHeight));
            r.Body = body;

            // Busto recortado (sem fundo, sem moldura): um pouco mais alto que a linha para "sair" por cima.
            var face = PartyUiKit.Place(PartyUiKit.Rect(body, "Face"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(4f, 2f), new Vector2(FaceSize, FaceSize));
            r.Face = face.gameObject.AddComponent<RawImage>();
            r.Face.raycastTarget = false;
            r.Initial = PartyUiKit.Label(face, "I", "", PartyUiKit.TitleFont, 26, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)r.Initial.transform);

            // Ícone de papel no canto inferior esquerdo do rosto.
            var role = PartyUiKit.Place(PartyUiKit.Rect(body, "Role"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 1f), new Vector2(22f, 22f));
            r.Role = role.gameObject.AddComponent<Image>();
            r.Role.raycastTarget = false;
            r.Role.preserveAspect = true;

            // Nome (branco, sombra leve) e o ícone pequeno do modo da IA à direita.
            r.Name = PartyUiKit.Label(body, "Name", "", PartyUiKit.BodyFont, 14, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, shadow: true);
            r.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            PartyUiKit.Place((RectTransform)r.Name.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(BarLeft, -4f), new Vector2(BarWidth - 26f, 18f));
            var mode = PartyUiKit.Place(PartyUiKit.Rect(body, "Mode"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(BarLeft + BarWidth - 22f, -4f), new Vector2(18f, 18f));
            r.Mode = mode.gameObject.AddComponent<Image>();
            r.Mode.raycastTarget = false;
            r.Mode.preserveAspect = true;

            // HP: paralelogramo vermelho com o número alinhado à direita por cima.
            float hpY = 23f;
            BuildSlantBar(body, "Hp", new Vector2(BarLeft, hpY), new Vector2(BarWidth, HpBarHeight), HpColor, out r.HpFill, out r.HpFillImg);
            r.HpText = PartyUiKit.Label(body, "HpTxt", "", PartyUiKit.LegacyFont, 11, NumberColor, TextAnchor.MiddleRight, FontStyle.Bold, shadow: false);
            var ol = r.HpText.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.9f);
            ol.effectDistance = new Vector2(1f, -1f);
            PartyUiKit.Place((RectTransform)r.HpText.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(BarLeft, hpY - 1f), new Vector2(BarWidth - 18f, HpBarHeight + 2f));

            // MP: fio azul fino abaixo do HP.
            r.MpTrack = BuildSlantBar(body, "Mp", new Vector2(BarLeft, hpY - MpBarHeight - 3f), new Vector2(BarWidth - 8f, MpBarHeight), MpColor, out r.MpFill, out _);

            // Fome (âmbar) e Sede (ciano) do personagem secundário logo abaixo do MP.
            r.NeedsRow = PartyUiKit.Place(PartyUiKit.Rect(body, "NeedsRow"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(BarLeft, 5f), new Vector2(BarWidth - 10f, NeedsBarHeight));
            r.HungerFillImg = BuildMiniNeedBar(r.NeedsRow, "Hunger", 0f, 0.48f, HungerColor);
            r.ThirstFillImg = BuildMiniNeedBar(r.NeedsRow, "Thirst", 0.52f, 1f, ThirstColor);

            BuildLevelBadge(r, body);
            BuildBuffStrip(r);

            // Fio dourado separando as linhas.
            var sep = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "Separator"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(2f, 0f), new Vector2(Width - 20f, 2f));
            var sepImg = sep.gameObject.AddComponent<RawImage>();
            sepImg.texture = Resources.Load<Texture2D>(ArtFolder + "party_row_separator");
            sepImg.color = sepImg.texture != null ? Color.white : new Color(0.84f, 0.69f, 0.38f, 0.6f);
            sepImg.raycastTarget = false;
            return r;
        }

        /// <summary>Selo "Nv. X" no canto inferior direito do retrato (sempre visível quando há nível).</summary>
        private static void BuildLevelBadge(Row r, RectTransform body)
        {
            var badge = PartyUiKit.Place(PartyUiKit.Rect(body, "LevelBadge"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(30f, 0f), new Vector2(40f, 16f));
            var bg = badge.gameObject.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.04f, 0.08f, 0.94f);
            bg.raycastTarget = false;
            var ol = badge.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.96f, 0.80f, 0.38f, 0.95f);
            ol.effectDistance = new Vector2(1f, -1f);
            r.LevelText = PartyUiKit.Label(badge, "LevelTxt", "", PartyUiKit.LegacyFont, 11, new Color(1f, 0.92f, 0.62f), TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false);
            PartyUiKit.Stretch((RectTransform)r.LevelText.transform);
            r.LevelBadge = badge;
            badge.gameObject.SetActive(false);
        }

        /// <summary>Faixa de ícones pequenos (com duração) logo abaixo do retrato.</summary>
        private static void BuildBuffStrip(Row r)
        {
            r.BuffStrip = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "BuffStrip"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(4f, -(RowHeight + 1f)), new Vector2(MaxBuffIcons * (BuffIconSize + BuffIconGap), BuffIconSize));
            for (int i = 0; i < MaxBuffIcons; i++)
            {
                var root = PartyUiKit.Place(PartyUiKit.Rect(r.BuffStrip, "Buff" + i), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * (BuffIconSize + BuffIconGap), 0f), new Vector2(BuffIconSize, BuffIconSize));
                var frame = root.gameObject.AddComponent<Image>();
                frame.color = new Color(0.04f, 0.07f, 0.14f, 0.92f);
                frame.raycastTarget = false;
                var outline = root.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.45f, 0.96f, 1f, 0.85f);
                outline.effectDistance = new Vector2(1f, -1f);
                var iconRt = PartyUiKit.Place(PartyUiKit.Rect(root, "Icon"), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                PartyUiKit.Stretch(iconRt, 1.5f, 1.5f, 1.5f, 1.5f);
                var icon = iconRt.gameObject.AddComponent<RawImage>();
                icon.raycastTarget = false;
                var timer = PartyUiKit.Label(root, "Timer", "", PartyUiKit.LegacyFont, 9, Color.white, TextAnchor.LowerCenter, FontStyle.Bold, shadow: false);
                PartyUiKit.Stretch((RectTransform)timer.transform, 0f, -1f, 0f, 0f);
                var tol = timer.gameObject.AddComponent<Outline>();
                tol.effectColor = new Color(0f, 0f, 0f, 0.95f);
                tol.effectDistance = new Vector2(1f, -1f);
                root.gameObject.SetActive(false);
                r.BuffIcons.Add(new BuffIcon { Root = root, Icon = icon, Frame = frame, Timer = timer });
            }
            r.BuffStrip.gameObject.SetActive(false);
        }

        private static void PaintBuffs(Row r, PartyMemberView m)
        {
            int n = m.Buffs == null ? 0 : Mathf.Min(MaxBuffIcons, m.Buffs.Count);
            r.BuffCount = n;
            if (r.BuffStrip != null && r.BuffStrip.gameObject.activeSelf != (n > 0)) r.BuffStrip.gameObject.SetActive(n > 0);
            for (int i = 0; i < r.BuffIcons.Count; i++)
            {
                var ic = r.BuffIcons[i];
                bool on = i < n;
                if (ic.Root.gameObject.activeSelf != on) ic.Root.gameObject.SetActive(on);
                if (!on) continue;
                var d = m.Buffs[i];
                if (!string.Equals(ic.Key, d.Key, StringComparison.Ordinal))
                {
                    ic.Key = d.Key;
                    var tex = HeroStatusEffectsTray.LoadEffectTexture(d);
                    ic.Icon.texture = tex;
                    ic.Icon.color = tex != null ? Color.white : new Color(d.Accent.r, d.Accent.g, d.Accent.b, 0.85f);
                    var ol = ic.Root.GetComponent<Outline>();
                    if (ol != null) ol.effectColor = new Color(d.Accent.r, d.Accent.g, d.Accent.b, 0.9f);
                }
                string t = d.FormatBadgeTimer();
                if (ic.Timer.text != t) ic.Timer.text = t;
            }
            r.Height = RowHeight + (n > 0 ? BuffStripHeight : 0f);
        }

        /// <summary>Empilha as linhas visíveis (altura variável quando há buffs) e ajusta a altura da raiz.</summary>
        private void LayoutRows()
        {
            if (Root == null) return;
            float y = 0f;
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (!r.Root.gameObject.activeSelf) continue;
                r.Root.anchoredPosition = new Vector2(0f, -y);
                r.Root.sizeDelta = new Vector2(r.Root.sizeDelta.x, r.Height);
                y += r.Height + RowGap;
            }
            float total = Mathf.Max(RowHeight, y - RowGap);
            Root.sizeDelta = new Vector2(Root.sizeDelta.x, total);
        }

        private static readonly Dictionary<string, KeyValuePair<float, List<HeroActiveEffectViewData>>> BuffCache =
            new Dictionary<string, KeyValuePair<float, List<HeroActiveEffectViewData>>>(8);
        private static readonly List<HeroActiveEffectViewData> NegScratch = new List<HeroActiveEffectViewData>(8);

        /// <summary>
        /// Buffs/poções/comidas ativos do membro para os ícones do card (cache de 0,2 s por unidade; null quando não há nenhum).
        /// </summary>
        public static List<HeroActiveEffectViewData> CollectBuffs(CombatUnitState u)
        {
            if (u == null) return null;
            string key = u.UnitId ?? "";
            float now = Time.unscaledTime;
            if (BuffCache.TryGetValue(key, out var hit) && now - hit.Key < 0.2f && now >= hit.Key)
                return hit.Value;
            var list = new List<HeroActiveEffectViewData>(4);
            NegScratch.Clear();
            HeroStatusEffectsTray.CollectEffects(u, null, null, list, NegScratch);
            if (list.Count == 0) list = null;
            BuffCache[key] = new KeyValuePair<float, List<HeroActiveEffectViewData>>(now, list);
            return list;
        }

        /// <summary>Altura total atual da lista (linhas + buffs).</summary>
        public float CurrentHeight => Root != null ? Root.sizeDelta.y : 0f;

        private static Image BuildMiniNeedBar(RectTransform parent, string name, float leftAnchor, float rightAnchor, Color fillColor)
        {
            var track = PartyUiKit.Rect(parent, name + "Track");
            track.anchorMin = new Vector2(leftAnchor, 0f);
            track.anchorMax = new Vector2(rightAnchor, 1f);
            track.offsetMin = Vector2.zero;
            track.offsetMax = Vector2.zero;
            var bg = track.gameObject.AddComponent<Image>();
            bg.color = TrackColor;
            bg.raycastTarget = false;

            var fillRt = PartyUiKit.Rect(track, name + "Fill");
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(1f, 1f);
            fillRt.offsetMax = new Vector2(-1f, -1f);
            var fill = fillRt.gameObject.AddComponent<Image>();
            fill.sprite = HudUiKit.WhiteSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 1f;
            fill.color = fillColor;
            fill.raycastTarget = false;
            return fill;
        }

        private static RectTransform BuildSlantBar(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color,
            out RectTransform fillRt, out Image fillImg)
        {
            var trackSprite = PartyUiKit.SlicedSprite(ArtFolder + "party_bar_track", new Vector4(4, 0, 18, 0));
            var fillSprite = PartyUiKit.SlicedSprite(ArtFolder + "party_bar_fill", new Vector4(4, 0, 18, 0));
            float ppu = 32f / Mathf.Max(4f, size.y); // fim inclinado na mesma proporção em qualquer altura

            var track = PartyUiKit.Place(PartyUiKit.Rect(parent, name + "Track"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), pos, size);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = trackSprite;
            trackImg.type = trackSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            trackImg.pixelsPerUnitMultiplier = ppu;
            trackImg.color = TrackColor;
            trackImg.raycastTarget = false;

            fillRt = PartyUiKit.Place(PartyUiKit.Rect(track, name + "Fill"), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(size.x, 0f));
            fillImg = fillRt.gameObject.AddComponent<Image>();
            fillImg.sprite = fillSprite;
            fillImg.type = fillSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            fillImg.pixelsPerUnitMultiplier = ppu;
            fillImg.color = color;
            fillImg.raycastTarget = false;

            // Acento dourado fino no fim inclinado do trilho.
            var acc = PartyUiKit.Place(PartyUiKit.Rect(track, name + "Accent"), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(2f, 0f), new Vector2(size.y * 0.75f + 4f, size.y + 4f));
            var accImg = acc.gameObject.AddComponent<RawImage>();
            accImg.texture = Resources.Load<Texture2D>(ArtFolder + "party_bar_accent");
            accImg.color = accImg.texture != null ? Color.white : new Color(0, 0, 0, 0);
            accImg.raycastTarget = false;
            return track;
        }

        public void SetVisible(bool v)
        {
            if (Root != null && Root.gameObject.activeSelf != v) Root.gameObject.SetActive(v);
        }

        /// <summary>Compat.: só o 1º parceiro.</summary>
        public void Refresh(PartyMemberView m, PartnerAiMode mode)
        {
            Refresh(new List<PartyMemberView> { m }, mode);
        }

        /// <summary>Uma linha por membro (até <see cref="MaxRows"/>), na ordem recebida.</summary>
        public void Refresh(IList<PartyMemberView> members, PartnerAiMode mode)
        {
            if (Root == null) return;
            int n = members == null ? 0 : Mathf.Min(MaxRows, members.Count);
            SetRowCount(n);
            var modeSprite = LoadSprite(PartyUiKit.ModeIconPath(mode));
            for (int i = 0; i < n; i++) Paint(_rows[i], members[i], modeSprite, mode);
            LayoutRows();
        }

        private void SetRowCount(int n)
        {
            VisibleRows = n;
            for (int i = 0; i < _rows.Count; i++)
                if (_rows[i].Root.gameObject.activeSelf != (i < n)) _rows[i].Root.gameObject.SetActive(i < n);
            ApplyWidth(Width);
        }

        private void ApplyWidth(float width)
        {
            if (Root == null) return;
            float h = Mathf.Max(1, VisibleRows) * RowHeight + Mathf.Max(0, VisibleRows - 1) * RowGap;
            Root.anchoredPosition = new Vector2(Left, -Top);
            Root.sizeDelta = new Vector2(width, h);
            float barW = Mathf.Max(80f, width - BarLeft - HudTopLeftLayout.Space8);
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                r.Root.sizeDelta = new Vector2(width, r.Height);
                if (r.Body != null) r.Body.sizeDelta = new Vector2(width, RowHeight);
                if (r.Name != null)
                    PartyUiKit.Place((RectTransform)r.Name.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(BarLeft, -4f), new Vector2(barW - 26f, 18f));
                if (r.Mode != null)
                    PartyUiKit.Place((RectTransform)r.Mode.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(BarLeft + barW - 22f, -4f), new Vector2(18f, 18f));
                var hpTrack = r.HpFill != null ? (RectTransform)r.HpFill.parent : null;
                if (hpTrack != null) hpTrack.sizeDelta = new Vector2(barW, HpBarHeight);
                if (r.HpText != null)
                    PartyUiKit.Place((RectTransform)r.HpText.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(BarLeft, 22f), new Vector2(barW - 18f, HpBarHeight + 2f));
                if (r.MpTrack != null) r.MpTrack.sizeDelta = new Vector2(Mathf.Max(40f, barW - 8f), MpBarHeight);
                if (r.NeedsRow != null) r.NeedsRow.sizeDelta = new Vector2(Mathf.Max(40f, barW - 10f), NeedsBarHeight);
                var sep = r.Root.Find("Separator") as RectTransform;
                if (sep != null) sep.sizeDelta = new Vector2(Mathf.Max(40f, width - 20f), 2f);
            }
        }

        private static void Paint(Row r, PartyMemberView m, Sprite modeSprite, PartnerAiMode mode)
        {
            string key = !string.IsNullOrEmpty(m.PortraitKey) ? m.PortraitKey : m.MemberId;
            if (r.LastPortraitKey != key || r.Face.texture == null)
            {
                r.LastPortraitKey = key;
                var cut = LoadCutout(key);
                r.Face.texture = cut != null ? cut : m.Portrait;
            }
            bool hasFace = r.Face.texture != null;
            r.Face.color = hasFace ? (m.IsDowned ? new Color(0.45f, 0.45f, 0.5f, 0.85f) : Color.white) : new Color(0, 0, 0, 0);
            r.Initial.text = hasFace ? "" : (string.IsNullOrEmpty(m.Name) ? "?" : m.Name.Substring(0, 1));

            r.Role.sprite = LoadSprite(ArtFolder + "role_" + RoleKey(m));
            r.Role.enabled = r.Role.sprite != null;

            r.Name.text = m.Name ?? "";
            bool hasLevel = m.Level > 0;
            if (r.LevelBadge != null)
            {
                if (r.LevelBadge.gameObject.activeSelf != hasLevel) r.LevelBadge.gameObject.SetActive(hasLevel);
                if (hasLevel) r.LevelText.text = "Nv. " + m.Level;
            }
            PaintBuffs(r, m);
            r.Mode.sprite = m.IsLeader ? null : modeSprite;
            r.Mode.enabled = r.Mode.sprite != null;
            r.Mode.color = PartyUiKit.ModeColor(mode);

            float hp = m.MaxHp > 0 ? Mathf.Clamp01(m.Hp / (float)m.MaxHp) : 0f;
            SetFill(r.HpFill, hp);
            r.HpFillImg.color = hp <= 0.25f ? HpLowColor : HpColor;
            r.HpText.text = m.DiedFromSurvival ? "MORTO (FOME/SEDE)" : (m.IsDowned ? "CAÍDO" : Mathf.Max(0, m.Hp).ToString());

            bool hasMp = m.MaxMp > 0;
            r.MpTrack.gameObject.SetActive(hasMp);
            if (hasMp) SetFill(r.MpFill, Mathf.Clamp01(m.Mp / (float)m.MaxMp));

            float hunger = m.HasSurvivalData ? Mathf.Clamp01(m.Hunger01) : 1f;
            float thirst = m.HasSurvivalData ? Mathf.Clamp01(m.Thirst01) : 1f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
            if (r.HungerFillImg != null)
            {
                r.HungerFillImg.fillAmount = hunger;
                r.HungerFillImg.color = hunger <= 0.25f ? Color.Lerp(HungerColor, NeedCritColor, 0.45f + 0.55f * pulse) : HungerColor;
            }
            if (r.ThirstFillImg != null)
            {
                r.ThirstFillImg.fillAmount = thirst;
                r.ThirstFillImg.color = thirst <= 0.25f ? Color.Lerp(ThirstColor, NeedCritColor, 0.45f + 0.55f * pulse) : ThirstColor;
            }
        }

        private static void SetFill(RectTransform fill, float f)
        {
            var track = (RectTransform)fill.parent;
            float w = track.sizeDelta.x;
            // Abaixo da largura do fim inclinado a forma vira só um fio; esconde no zero.
            fill.gameObject.SetActive(f > 0.001f);
            fill.sizeDelta = new Vector2(Mathf.Max(8f, w * f), 0f);
        }

        public static string RoleKey(PartyMemberView m)
        {
            if (!string.IsNullOrEmpty(m.RoleIcon)) return m.RoleIcon;
            string id = (m.MemberId ?? "").ToLowerInvariant();
            if (id.Contains("valerius") || id.Contains("koor") || id.Contains("dwarf")) return "tank";
            if (id.Contains("aria") || id.Contains("angelica") || id.Contains("selene")) return "healer";
            if (id.Contains("nyra") || id.Contains("lucien") || id.Contains("cibermonge")) return "mage";
            return "dps";
        }

        public static Texture2D LoadCutout(string characterOrKey)
        {
            if (string.IsNullOrEmpty(characterOrKey)) return null;
            return CharacterPortraitView.LoadCutout(characterOrKey)
                ?? CharacterPortraitView.LoadPreferred(characterOrKey);
        }

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
        private static Sprite LoadSprite(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (SpriteCache.TryGetValue(path, out var s) && s != null) return s;
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            SpriteCache[path] = s;
            return s;
        }
    }
}
