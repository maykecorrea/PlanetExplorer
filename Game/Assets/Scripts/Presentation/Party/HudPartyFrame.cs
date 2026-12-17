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

        private const float FaceSize = 58f;
        private const float BarLeft = 86f;
        private const float BarRightMargin = 26f;
        private const float BarWidth = 220f;
        private const float HpBarHeight = 13f;
        private const float MpBarHeight = 5f;
        private const float NeedsBarHeight = 5f;

        private static readonly Color HpColor = new Color(0.76f, 0.16f, 0.20f);
        private static readonly Color HpLowColor = new Color(0.95f, 0.38f, 0.16f);
        private static readonly Color MpColor = new Color(0.18f, 0.48f, 0.90f);
        private static readonly Color HungerColor = new Color(0.88f, 0.56f, 0.14f);
        private static readonly Color ThirstColor = new Color(0.14f, 0.72f, 0.90f);
        private static readonly Color NeedCritColor = new Color(0.98f, 0.22f, 0.20f);
        private static readonly Color TrackColor = new Color(0.025f, 0.04f, 0.075f, 0.92f);
        private static readonly Color NumberColor = new Color(0.99f, 0.96f, 0.88f);

        public RectTransform Root { get; private set; }
        public event Action Clicked;
        public int VisibleRows { get; private set; }

        private readonly List<Row> _rows = new List<Row>();

        private sealed class Row
        {
            public RectTransform Root;
            public RectTransform ConduitUp;
            public RectTransform PlateRt;
            public RawImage Face;
            public Text Initial, Name, HpText;
            public RectTransform HpFill, MpFill, MpTrack;
            public RectTransform NeedsRow;
            public Image HungerFillImg, ThirstFillImg;
            public Image HpFillImg, Role, Mode;
            public GameObject ModeSocketGo;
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
            public RawImage SocketArt;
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

            // Área clicável invisível em toda a linha (abre Controle da IA).
            var hit = r.Root.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            var btn = r.Root.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => Clicked?.Invoke());

            // Conduto vertical ANU (eixo X = 22px): une PartyRow0 ao Cartão/Buffs acima e cada aliado ao aliado anterior!
            float topBridgeH = index == 0 ? (HudTopLeftLayout.StackGap + 14f) : (RowGap + 12f);
            float topBridgeY = index == 0 ? (HudTopLeftLayout.StackGap + 5f) : (RowGap + 5f);
            r.ConduitUp = HudTopLeftLayout.CreateAnuConduitVertical(r.Root, "AnuConduitUp", HudTopLeftLayout.ConduitSpineX, topBridgeY, index == 0 ? 16f : 14f, topBridgeH);

            // Corpo (62 px, topo): placa esculpida Cósmica ANU + retrato + barras. Abaixo vive a faixa de buffs.
            var body = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "Body"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(Width, RowHeight));
            r.Body = body;

            // Placa esculpida Cósmica ANU (alinhada em X = 12px para que sua coluna ciano-dourada coincida com SpineX = 22px!)
            float plateX = HudTopLeftLayout.PartyPlateLeftOffset;
            r.PlateRt = PartyUiKit.Place(PartyUiKit.Rect(body, "AnuPlateArt"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(plateX, 0f), new Vector2(Mathf.Max(140f, Width - plateX), RowHeight));
            var plateImg = r.PlateRt.gameObject.AddComponent<Image>();
            var plateSp = HudTopLeftLayout.AnuPartyPlateSprite;
            if (plateSp != null)
            {
                plateImg.sprite = plateSp;
                plateImg.type = Image.Type.Sliced;
                plateImg.pixelsPerUnitMultiplier = 96f / RowHeight;
                plateImg.fillCenter = true;
                plateImg.color = Color.white;
            }
            else
            {
                plateImg.color = HudTopLeftLayout.AnuObsidianBg;
            }
            plateImg.raycastTarget = false;

            // Halo celeste astrolábio aberto atrás do busto recortado (mesma linguagem visual do Cartão do Herói)
            if (HudTopLeftLayout.AnuPortraitHaloTexture != null)
            {
                var haloRt = PartyUiKit.Place(PartyUiKit.Rect(body, "PortraitHalo"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(24f, 3f), new Vector2(56f, 56f));
                var haloRaw = haloRt.gameObject.AddComponent<RawImage>();
                haloRaw.texture = HudTopLeftLayout.AnuPortraitHaloTexture;
                haloRaw.color = new Color(1f, 1f, 1f, 0.56f);
                haloRaw.raycastTarget = false;
            }

            // Busto recortado (alpha, sem caixa pesada): posicionado à direita da espinha ciano para deixá-la 100% visível.
            var face = PartyUiKit.Place(PartyUiKit.Rect(body, "Face"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(23f, 5f), new Vector2(FaceSize, FaceSize));
            r.Face = face.gameObject.AddComponent<RawImage>();
            r.Face.raycastTarget = false;
            r.Initial = PartyUiKit.Label(face, "I", "", PartyUiKit.TitleFont, 24, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)r.Initial.transform);

            // Ícone de papel em micro-soquete escuro no canto inferior esquerdo do busto.
            var role = PartyUiKit.Place(PartyUiKit.Rect(body, "Role"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(18f, 3f), new Vector2(19f, 19f));
            r.Role = role.gameObject.AddComponent<Image>();
            r.Role.raycastTarget = false;
            r.Role.preserveAspect = true;

            // Nome em fonte cósmica oficial + soquete discreto do modo da IA à direita.
            r.Name = PartyUiKit.Label(body, "Name", "", PartyUiKit.TitleFont, 13, HudTopLeftLayout.AnuTitleIvory, TextAnchor.MiddleLeft, FontStyle.Bold, shadow: true);
            r.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            PartyUiKit.Place((RectTransform)r.Name.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(BarLeft, -6f), new Vector2(BarWidth - 26f, 18f));

            var modeSocket = PartyUiKit.Place(PartyUiKit.Rect(body, "ModeSocket"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(BarLeft + BarWidth - 20f, -6f), new Vector2(18f, 18f));
            var msBg = modeSocket.gameObject.AddComponent<Image>();
            msBg.color = new Color(0.03f, 0.05f, 0.09f, 0.88f);
            msBg.raycastTarget = false;
            var msOl = modeSocket.gameObject.AddComponent<Outline>();
            msOl.effectColor = HudTopLeftLayout.AnuGoldRim;
            msOl.effectDistance = new Vector2(1f, -1f);
            r.ModeSocketGo = modeSocket.gameObject;

            var mode = PartyUiKit.Place(PartyUiKit.Rect(modeSocket, "Mode"), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            PartyUiKit.Stretch(mode, 2f, 2f, 2f, 2f);
            r.Mode = mode.gameObject.AddComponent<Image>();
            r.Mode.raycastTarget = false;
            r.Mode.preserveAspect = true;

            // HP: barra cristalina ANU rubi com brilho vítreo superior e número alinhado à direita.
            float hpY = 23f;
            BuildAnuCrystalBar(body, "Hp", new Vector2(BarLeft, hpY), new Vector2(BarWidth, HpBarHeight), HpColor, HudTopLeftLayout.AnuGoldRim, out r.HpFill, out r.HpFillImg);
            r.HpText = PartyUiKit.Label(body, "HpTxt", "", PartyUiKit.BodyFont, 10, NumberColor, TextAnchor.MiddleRight, FontStyle.Bold, shadow: false);
            var ol = r.HpText.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.94f);
            ol.effectDistance = new Vector2(1f, -1f);
            PartyUiKit.Place((RectTransform)r.HpText.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(BarLeft, hpY - 1f), new Vector2(BarWidth - 6f, HpBarHeight + 2f));

            // MP: canal cristalino azul-éter fino abaixo do HP.
            r.MpTrack = BuildAnuCrystalBar(body, "Mp", new Vector2(BarLeft, hpY - MpBarHeight - 3f), new Vector2(BarWidth - 6f, MpBarHeight), MpColor, new Color(0.32f, 0.62f, 0.88f, 0.65f), out r.MpFill, out _);

            // Fome (âmbar) e Sede (ciano) do aliado logo abaixo do MP.
            r.NeedsRow = PartyUiKit.Place(PartyUiKit.Rect(body, "NeedsRow"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(BarLeft, 7f), new Vector2(BarWidth - 10f, NeedsBarHeight));
            r.HungerFillImg = BuildMiniNeedBar(r.NeedsRow, "Hunger", 0f, 0.485f, HungerColor);
            r.ThirstFillImg = BuildMiniNeedBar(r.NeedsRow, "Thirst", 0.515f, 1f, ThirstColor);

            BuildLevelBadge(r, body);
            BuildBuffStrip(r);
            return r;
        }

        /// <summary>Selo "Nv. X" em cápsula obsidiana-ouro Cósmica ANU (sempre visível quando há nível).</summary>
        private static void BuildLevelBadge(Row r, RectTransform body)
        {
            var badge = PartyUiKit.Place(PartyUiKit.Rect(body, "LevelBadge"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(36f, 1f), new Vector2(44f, 16f));
            var bg = badge.gameObject.AddComponent<Image>();
            var pill = HudTopLeftLayout.AnuPillBadgeSprite;
            if (pill != null)
            {
                bg.sprite = pill;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 64f / 16f;
                bg.fillCenter = true;
                bg.color = Color.white;
            }
            else
            {
                bg.color = HudTopLeftLayout.AnuObsidianBg;
                var ol = badge.gameObject.AddComponent<Outline>();
                ol.effectColor = HudTopLeftLayout.AnuGold;
                ol.effectDistance = new Vector2(1f, -1f);
            }
            bg.raycastTarget = false;
            r.LevelText = PartyUiKit.Label(badge, "LevelTxt", "", PartyUiKit.BodyFont, 10, HudTopLeftLayout.AnuGoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, shadow: true);
            PartyUiKit.Stretch((RectTransform)r.LevelText.transform);
            r.LevelBadge = badge;
            badge.gameObject.SetActive(false);
        }

        /// <summary>Faixa de ícones pequenos (com duração) logo abaixo do retrato, em soquetes Cósmicos ANU.</summary>
        private static void BuildBuffStrip(Row r)
        {
            r.BuffStrip = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "BuffStrip"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(32f, -(RowHeight + 2f)), new Vector2(MaxBuffIcons * (BuffIconSize + BuffIconGap), BuffIconSize));
            var socketTex = HudTopLeftLayout.AnuBuffSocketTexture;
            for (int i = 0; i < MaxBuffIcons; i++)
            {
                var root = PartyUiKit.Place(PartyUiKit.Rect(r.BuffStrip, "Buff" + i), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(i * (BuffIconSize + BuffIconGap), 0f), new Vector2(BuffIconSize, BuffIconSize));
                var frame = root.gameObject.AddComponent<Image>();
                frame.color = socketTex != null ? new Color(0f, 0f, 0f, 0f) : new Color(0.04f, 0.07f, 0.14f, 0.92f);
                frame.raycastTarget = false;
                if (socketTex == null)
                {
                    var outline = root.gameObject.AddComponent<Outline>();
                    outline.effectColor = HudTopLeftLayout.AnuGold;
                    outline.effectDistance = new Vector2(1f, -1f);
                }

                RawImage socketArt = null;
                if (socketTex != null)
                {
                    var sockRt = PartyUiKit.Stretch(PartyUiKit.Rect(root, "SocketArt"));
                    socketArt = sockRt.gameObject.AddComponent<RawImage>();
                    socketArt.texture = socketTex;
                    socketArt.color = Color.white;
                    socketArt.raycastTarget = false;
                }

                var iconRt = PartyUiKit.Place(PartyUiKit.Rect(root, "Icon"), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                PartyUiKit.Stretch(iconRt, 2.5f, 2.5f, 2.5f, 2.5f);
                var icon = iconRt.gameObject.AddComponent<RawImage>();
                icon.raycastTarget = false;
                var timer = PartyUiKit.Label(root, "Timer", "", PartyUiKit.BodyFont, 9, Color.white, TextAnchor.LowerCenter, FontStyle.Bold, shadow: false);
                PartyUiKit.Stretch((RectTransform)timer.transform, 0f, -1f, 0f, 0f);
                var tol = timer.gameObject.AddComponent<Outline>();
                tol.effectColor = new Color(0f, 0f, 0f, 0.95f);
                tol.effectDistance = new Vector2(1f, -1f);
                root.gameObject.SetActive(false);
                r.BuffIcons.Add(new BuffIcon { Root = root, Icon = icon, SocketArt = socketArt, Frame = frame, Timer = timer });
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
                    if (ic.SocketArt != null)
                        ic.SocketArt.color = d.Kind == HeroEffectKind.Debuff ? new Color(1f, 0.68f, 0.68f, 1f) : Color.white;
                }
                string t = d.FormatBadgeTimer();
                if (ic.Timer.text != t) ic.Timer.text = t;
            }
            r.Height = RowHeight + (n > 0 ? BuffStripHeight : 0f);
        }

        /// <summary>Empilha as linhas visíveis (altura variável quando há buffs), estende os condutos ANU e ajusta a altura da raiz.</summary>
        private void LayoutRows()
        {
            if (Root == null) return;
            float y = 0f;
            float prevExtraBuffH = 0f;
            int visibleIdx = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (!r.Root.gameObject.activeSelf) continue;
                r.Root.anchoredPosition = new Vector2(0f, -y);
                r.Root.sizeDelta = new Vector2(r.Root.sizeDelta.x, r.Height);

                if (r.ConduitUp != null)
                {
                    float gapAbove = visibleIdx == 0 ? HudTopLeftLayout.StackGap : (RowGap + prevExtraBuffH);
                    float bridgeH = gapAbove + 10f;
                    r.ConduitUp.anchoredPosition = new Vector2(HudTopLeftLayout.ConduitSpineX, gapAbove + 3f);
                    r.ConduitUp.sizeDelta = new Vector2(visibleIdx == 0 ? 16f : 14f, bridgeH);
                }

                prevExtraBuffH = r.BuffCount > 0 ? BuffStripHeight : 0f;
                y += r.Height + RowGap;
                visibleIdx++;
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
            var rim = track.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(fillColor.r, fillColor.g, fillColor.b, 0.36f);
            rim.effectDistance = new Vector2(1f, -1f);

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

        private static RectTransform BuildAnuCrystalBar(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color, Color rimColor,
            out RectTransform fillRt, out Image fillImg)
        {
            var track = PartyUiKit.Place(PartyUiKit.Rect(parent, name + "Track"), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), pos, size);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.color = TrackColor;
            trackImg.raycastTarget = false;
            var rim = track.gameObject.AddComponent<Outline>();
            rim.effectColor = rimColor;
            rim.effectDistance = new Vector2(1f, -1f);

            fillRt = PartyUiKit.Place(PartyUiKit.Rect(track, name + "Fill"), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(1f, 0f), new Vector2(Mathf.Max(2f, size.x - 2f), -2f));
            fillImg = fillRt.gameObject.AddComponent<Image>();
            fillImg.sprite = HudUiKit.WhiteSprite;
            fillImg.color = color;
            fillImg.raycastTarget = false;

            // Brilho vítreo superior (faixa especular AAA sobre a metade de cima da barra)
            var sheenRt = PartyUiKit.Rect(fillRt, "Sheen");
            sheenRt.anchorMin = new Vector2(0f, 0.52f);
            sheenRt.anchorMax = new Vector2(1f, 1f);
            sheenRt.offsetMin = Vector2.zero;
            sheenRt.offsetMax = Vector2.zero;
            var sheenImg = sheenRt.gameObject.AddComponent<Image>();
            sheenImg.color = new Color(1f, 0.98f, 0.94f, 0.24f);
            sheenImg.raycastTarget = false;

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
            float plateX = HudTopLeftLayout.PartyPlateLeftOffset;
            float plateW = Mathf.Max(140f, width - plateX);
            float barW = Mathf.Max(80f, width - BarLeft - BarRightMargin);
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                r.Root.sizeDelta = new Vector2(width, r.Height);
                if (r.Body != null) r.Body.sizeDelta = new Vector2(width, RowHeight);
                if (r.PlateRt != null)
                {
                    r.PlateRt.anchoredPosition = new Vector2(plateX, 0f);
                    r.PlateRt.sizeDelta = new Vector2(plateW, RowHeight);
                }
                if (r.Name != null)
                    PartyUiKit.Place((RectTransform)r.Name.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(BarLeft, -6f), new Vector2(barW - 24f, 18f));
                if (r.ModeSocketGo != null)
                    PartyUiKit.Place((RectTransform)r.ModeSocketGo.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(BarLeft + barW - 18f, -6f), new Vector2(18f, 18f));
                var hpTrack = r.HpFill != null ? (RectTransform)r.HpFill.parent : null;
                if (hpTrack != null) hpTrack.sizeDelta = new Vector2(barW, HpBarHeight);
                if (r.HpText != null)
                    PartyUiKit.Place((RectTransform)r.HpText.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(BarLeft, 22f), new Vector2(barW - 6f, HpBarHeight + 2f));
                if (r.MpTrack != null) r.MpTrack.sizeDelta = new Vector2(Mathf.Max(40f, barW - 6f), MpBarHeight);
                if (r.NeedsRow != null) r.NeedsRow.sizeDelta = new Vector2(Mathf.Max(40f, barW - 10f), NeedsBarHeight);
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
            bool showMode = r.Mode.sprite != null;
            r.Mode.enabled = showMode;
            if (r.ModeSocketGo != null && r.ModeSocketGo.activeSelf != showMode) r.ModeSocketGo.SetActive(showMode);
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
            float w = Mathf.Max(2f, track.sizeDelta.x - 2f);
            fill.gameObject.SetActive(f > 0.001f);
            fill.sizeDelta = new Vector2(Mathf.Max(2f, w * f), -2f);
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
