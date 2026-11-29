using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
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
    }

    /// <summary>
    /// Painel "Controle da IA dos Parceiros": lista o grupo (retrato, HP, modo) e as opções da IA do parceiro:
    /// Modo (Agressivo/Defensivo/Passivo/Seguir), Alvo, Habilidades, Poção e Distância. Muda a
    /// <see cref="PartnerAiSettings"/> do save na hora — a IA do combate lê a mesma instância.
    /// </summary>
    public sealed class PartnerAiControlPanel : MonoBehaviour
    {
        public const int SortingOrder = 275;
        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }
        public event Action Closed;
        public event Action<PartnerAiSettings> SettingsChanged;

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
        }

        public void Build(Transform host)
        {
            if (Canvas != null) return;
            Canvas = PartyUiKit.CreateCanvas(host, "PartnerAiPanelCanvas", SortingOrder);
            var root = PartyUiKit.Stretch(PartyUiKit.Rect(Canvas.transform, "AiRoot"));
            _group = root.gameObject.AddComponent<CanvasGroup>();
            var dim = PartyUiKit.Solid(root, "Backdrop", new Color(0.01f, 0.015f, 0.03f, 0.62f));
            dim.raycastTarget = true;

            // 1306×980: a arte nativa é 1306×694; a altura extra estica só o poço de metal (9-slice),
            // a placa do título no topo não deforma. Título é texto na placa em branco.
            _card = PartyUiKit.Place(PartyUiKit.Rect(root, "AiCard"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(PartyUiKit.AiPanelNativeWidth, 1020f));
            PartyUiKit.Frame(_card, PartyUiKit.TexAiPanel, PartyUiKit.BorderAiPanel, 1f);

            var titleRt = PartyUiKit.Place(PartyUiKit.Rect(_card, "TitlePlate"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -65f), new Vector2(330f, 56f));
            var title = PartyUiKit.Label(titleRt, "Title", "IA DO GRUPO", PartyUiKit.TitleFont, 22,
                new Color(0.18f, 0.11f, 0.03f), TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false);
            PartyUiKit.Stretch((RectTransform)title.transform, 12, 2, 12, 2);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 14;
            title.resizeTextMaxSize = 22;
            title.alignByGeometry = true;

            // ---------- Coluna do grupo (dentro do poço, longe das gemas e da linha ciano) ----------
            var left = PartyUiKit.Place(PartyUiKit.Rect(_card, "Members"), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            left.offsetMin = new Vector2(128f, 150f);
            left.offsetMax = new Vector2(128f + 380f, -130f);
            _memberList = left;
            var lh = PartyUiKit.Label(left, "Hdr", "GRUPO", PartyUiKit.BodyFont, 16, PartyUiKit.GoldDim, TextAnchor.UpperLeft, FontStyle.Bold);
            Row((RectTransform)lh.transform, 0, 24);

            // ---------- Opções ----------
            var right = PartyUiKit.Place(PartyUiKit.Rect(_card, "Options"), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            right.offsetMin = new Vector2(528f, 150f);
            right.offsetMax = new Vector2(-128f, -130f);

            float y = 0f;
            ModeGroupRect = Group(right, "MODO DE COMPORTAMENTO", ref y, 4, _modeChips,
                new[] { PartnerAiLabels.Mode(PartnerAiMode.Aggressive), PartnerAiLabels.Mode(PartnerAiMode.Defensive),
                        PartnerAiLabels.Mode(PartnerAiMode.Passive), PartnerAiLabels.Mode(PartnerAiMode.Follow) },
                new[] { "1", "2", "3", "4" }, v => Mutate(s => s.Mode = (PartnerAiMode)v), modeGrid: true);
            _modeDesc = PartyUiKit.Label(right, "ModeDesc", "", PartyUiKit.BodyFont, 17, PartyUiKit.TextSoft, TextAnchor.UpperLeft, FontStyle.Italic);
            Row((RectTransform)_modeDesc.transform, y, 26); y += 38f;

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

            // ---------- Rodapé ----------
            var reset = PartyUiKit.Button(_card, "BtnReset", "Restaurar padrão", PartyUiKit.ButtonStyle.Ghost, () => Mutate(s =>
            {
                var d = new PartnerAiSettings { MemberId = s.MemberId };
                s.Mode = d.Mode; s.Target = d.Target; s.Skill = d.Skill; s.PotionThresholdPercent = d.PotionThresholdPercent; s.KeepDistance = d.KeepDistance;
            }), out _);
            PartyUiKit.Place((RectTransform)reset.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(132f, 140f), new Vector2(300f, 58f));
            var close = PartyUiKit.Button(_card, "BtnClose", "Fechar", PartyUiKit.ButtonStyle.Gold, Close, out _);
            PartyUiKit.Place((RectTransform)close.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-132f, 136f), new Vector2(260f, 62f));

            var hints = PartyUiKit.Place(PartyUiKit.Rect(_card, "Hints"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(30f, 148f), new Vector2(520f, 34f));
            var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = false; hl.childControlHeight = false;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            PartyUiKit.AiPanelKeycap(hints, 32f);
            Hint(hints, "/");
            PartyUiKit.Keycap(hints, "Esc", 32f);
            Hint(hints, "Fechar");
            PartyUiKit.Keycap(hints, "1-4", 32f);
            Hint(hints, "Modo");

            Canvas.gameObject.SetActive(false);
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
            float groupH = modeGrid ? 300f : 84f;
            Row(g, y, groupH);
            var h = PartyUiKit.Label(g, "Hdr", header, PartyUiKit.BodyFont, 15, PartyUiKit.GoldDim, TextAnchor.UpperLeft, FontStyle.Bold);
            Row((RectTransform)h.transform, 0f, 22f);

            if (modeGrid)
            {
                // 2×2 para os botões quase quadrados do Flow (normal / selecionado com brilho ciano).
                var grid = PartyUiKit.Rect(g, "Chips");
                Row(grid, 26f, 268f);
                var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
                gl.cellSize = new Vector2(280f, 126f);
                gl.spacing = new Vector2(12f, 10f);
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
                        iconImg.sprite = Sprite.Create(iconTex, new Rect(0, 0, iconTex.width, iconTex.height), new Vector2(0.5f, 0.5f));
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
                y += 312f;
                return g;
            }

            var rowRt = PartyUiKit.Rect(g, "Chips");
            Row(rowRt, 26f, 54f);
            var hl = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            for (int i = 0; i < count; i++)
            {
                int v = i;
                string label = keys != null ? $"{labels[i]}" : labels[i];
                var btn = PartyUiKit.Button(rowRt, "Chip" + i, label, PartyUiKit.ButtonStyle.Ghost, () => onPick(v), out var txt);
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
            y += 92f;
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

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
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
        }

        private static void DestroyNow(GameObject go)
        {
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        private MemberRow BuildRow(RectTransform parent, int index)
        {
            var r = new MemberRow();
            r.Root = PartyUiKit.Rect(parent, "Member" + index);
            Row(r.Root, 32f + index * 132f, 122f);
            PartyUiKit.Frame(r.Root, PartyUiKit.TexDeityGold, PartyUiKit.BorderDeity, 1.4f);
            var slot = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "Slot"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(100f, 100f));
            var inner = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "Inner"), 9, 9, 9, 9);
            r.Portrait = inner.gameObject.AddComponent<RawImage>();
            r.Portrait.raycastTarget = false;
            r.Initial = PartyUiKit.Label(inner, "I", "", PartyUiKit.TitleFont, 40, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)r.Initial.transform);
            var sf = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "F"));
            PartyUiKit.Frame(sf, PartyUiKit.TexCardSlot, PartyUiKit.BorderSlot, 3.2f).fillCenter = false;
            sf.SetAsLastSibling();

            r.Name = PartyUiKit.Label(r.Root, "Name", "", PartyUiKit.TitleFont, 20, PartyUiKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            PartyUiKit.Place((RectTransform)r.Name.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(124, -12), new Vector2(-212, 30));
            r.Name.resizeTextForBestFit = true;
            r.Name.resizeTextMinSize = 14;
            r.Name.resizeTextMaxSize = r.Name.fontSize;
            r.Role = PartyUiKit.Label(r.Root, "Role", "", PartyUiKit.BodyFont, 13, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            // termina antes do selo do modo (64 px + margem) e encolhe para caber ("Grão-Arquiteto da Lâmina")
            PartyUiKit.Place((RectTransform)r.Role.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(124, -42), new Vector2(-212, 22));
            r.Role.resizeTextForBestFit = true;
            r.Role.resizeTextMinSize = 10;
            r.Role.resizeTextMaxSize = 13;
            var hpRt = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "Hp"), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(124, 38), new Vector2(-206, 20));
            r.HpFill = PartyUiKit.HpBar(hpRt, out r.HpText);
            var gem = PartyUiKit.Place(PartyUiKit.Rect(r.Root, "ModeGem"), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, -4), new Vector2(64, 64));
            PartyUiKit.Frame(gem, PartyUiKit.TexCardSlot, PartyUiKit.BorderSlot, 4f);
            r.ModeGem = PartyUiKit.Solid(gem, "Gem", Color.white);
            PartyUiKit.Stretch((RectTransform)r.ModeGem.transform, 10, 10, 10, 10);
            r.Mode = PartyUiKit.Label(gem, "M", "", PartyUiKit.BodyFont, 15, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)r.Mode.transform);
            return r;
        }

        /// <summary>
        /// Retrato 2D do catálogo (feat/char-portraits). Kael = bb900844, Valerius = ae48e026.
        /// Se o membro já trouxer uma textura (rig 3D, etc.), ela prevalece.
        /// </summary>
        public static Texture2D LoadCatalogPortrait(PartyMemberView m)
        {
            string asset = CharacterPortraitCatalog.ResolveForPartyMember(
                m.IsLeader, m.MemberId, null, m.Name, null);
            if (string.IsNullOrEmpty(asset)) return null;
            return Resources.Load<Texture2D>(CharacterPortraitCatalog.ResourceFolder + asset)
                   ?? Resources.Load<Texture2D>("Textures/UI/Portraits/" + asset);
        }

        private static Texture ResolvePortrait(PartyMemberView m)
        {
            return m.Portrait != null ? m.Portrait : LoadCatalogPortrait(m);
        }

        private void FillRow(MemberRow r, PartyMemberView m)
        {
            var portrait = ResolvePortrait(m);
            r.Portrait.texture = portrait;
            r.Portrait.color = portrait != null ? Color.white : new Color(0.06f, 0.09f, 0.14f, 1f);
            r.Initial.text = portrait != null ? "" : (string.IsNullOrEmpty(m.Name) ? "?" : m.Name.Substring(0, 1));
            r.Name.text = m.Name;
            r.Role.text = m.IsDowned ? "CAÍDO — levanta no checkpoint" : m.Role;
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
                gem.sprite = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), new Vector2(0.5f, 0.5f));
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
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Mutate(s => s.Mode = PartnerAiMode.Aggressive);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Mutate(s => s.Mode = PartnerAiMode.Defensive);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Mutate(s => s.Mode = PartnerAiMode.Passive);
                else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Mutate(s => s.Mode = PartnerAiMode.Follow);
            }
            if (PartnerAiTutorialOverlay.AnyOpen) return; // Esc/Enter pertencem ao tutorial por cima
            if (PartyCompanionDirector.WasAiPanelKeyPressed() || DesktopInputRouter.WasCloseModalPressed())
                Close();
        }

        /// <summary>Atalho de teste/tutorial: escolhe o modo como se o jogador clicasse.</summary>
        public void PickMode(PartnerAiMode mode) => Mutate(s => s.Mode = mode);

        private void OnDisable()
        {
            if (IsOpen) PartyUiInputGate.Set("ai-panel", false);
        }
    }
}
