using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// HUD Unificado Compacto para cenas autônomas (Fase 1 Khar-Dûn e Nave-Mãe), com as molduras 2D
    /// já importadas em Resources/Textures/UI (sem caixas planas e sem arte gerada):
    /// - Topo-Esquerdo: cartão ornamentado (frame_deity_gold) com brasão de nível (hud_center_diamond_crest),
    ///   nome, classe ativa (`✦ HERDEIRO DE ANU`) e Soberanos / Metais / Minerais.
    /// - Inferior-Central: card 760×168 (Asas + orbes HP/MP + trilha de EXP + 8 slots em frame_card_slot).
    ///   A faixa solta de prompt [F] foi removida (o prompt flutuante no mundo cuida da interação).
    /// </summary>
    public sealed class CompactSceneVitalsAndClassBarHud : MonoBehaviour
    {
        private sealed class MiniSkillSlot
        {
            public RawImage Icon;
            public Image CdFill;
            public Text CdText;
            public Text Label;
            public Text CostText;
            public RectTransform Root;
            public Image Flash;
            public ClassSkillBarSlotData Data;
            public string LastSkillId = "";
            public readonly SkillCooldownRadialModel Cd = new SkillCooldownRadialModel();
        }

        private GameSession _session;
        private Font _font;
        private bool _showSkillSlots = true;

        private Text _headerText;
        private Text _currencyText;
        private Text _classBadgeText;
        private Text _levelBadgeText;
        private GameObject _portraitFrame;
        private Image _hpFill;
        private Image _hpGhost;
        private Text _hpText;
        private Image _mpFill;
        private Image _mpGhost;
        private Text _mpText;
        private readonly DelayedVitalBarModel _hpBar = new DelayedVitalBarModel(1f);
        private readonly DelayedVitalBarModel _mpBar = new DelayedVitalBarModel(1f);
        private object _barsHeroRef;

        // Cores do rastro: perda = âmbar quente (lê bem sobre carmesim e ciano); cura = branco-esverdeado.
        private static readonly Color HpLossGhost = new Color(1.00f, 0.80f, 0.46f, 0.95f);
        private static readonly Color MpLossGhost = new Color(0.78f, 0.93f, 1.00f, 0.90f);
        private static readonly Color HealGhost = new Color(0.62f, 1.00f, 0.74f, 0.80f);
        private Image _expFill;
        private Text _expText;
        private readonly List<MiniSkillSlot> _slots = new List<MiniSkillSlot>(8);
        private float _frameDt;

        // Tooltip das skills (hover do mouse sobre o slot; nenhum raycast: o HUD continua sem bloquear cliques)
        private Canvas _canvas;
        private RectTransform _tooltipRt;
        private CanvasGroup _tooltipGroup;
        private Text _ttTitle;
        private Text _ttMeta;
        private Text _ttDesc;
        private Text _ttState;
        private int _tooltipSlot = -1;
        private float _tooltipAlpha;
        private static readonly Color ReadyFlashColor = new Color(1f, 0.86f, 0.46f, 1f);

        public void Initialize(Transform canvasRoot, GameSession session, Font font = null, bool showSkillSlots = true)
        {
            _session = session;
            _font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _showSkillSlots = showSkillSlots;
            _canvas = canvasRoot != null ? canvasRoot.GetComponentInParent<Canvas>() : null;

            BuildTopLeftIdentityCard(canvasRoot);
            BuildBottomVitalsAndSkillsDock(canvasRoot);
            HudShortcutsMenu.Install(canvasRoot, _font);
            Refresh(_session);
        }

        public void BindSession(GameSession session)
        {
            _session = session ?? _session;
            Refresh(_session);
        }

        private void Update()
        {
            _frameDt = Time.unscaledDeltaTime;
            if (_session != null)
                Refresh(_session);
            _frameDt = 0f;
            StepVitalBars(Time.unscaledDeltaTime);
            UpdateSkillTooltip(Time.unscaledDeltaTime);
        }

        private void StepVitalBars(float dt)
        {
            bool cheap = HudUiKit.CheapMotion;
            _hpBar.Cheap = cheap;
            _mpBar.Cheap = cheap;
            _hpBar.Step(dt);
            _mpBar.Step(dt);
            ApplyBar(_hpBar, _hpFill, _hpGhost, HpLossGhost);
            ApplyBar(_mpBar, _mpFill, _mpGhost, MpLossGhost);
        }

        private static void ApplyBar(DelayedVitalBarModel bar, Image fill, Image ghost, Color lossColor)
        {
            if (fill != null) fill.fillAmount = bar.Front;
            if (ghost != null)
            {
                ghost.fillAmount = bar.Ghost;
                ghost.color = bar.HealPreviewActive ? HealGhost : lossColor;
            }
        }

        public void Refresh(GameSession session)
        {
            if (session == null) return;
            _session = session;

            var hero = (session.PlayerSquad != null && session.PlayerSquad.Count > 0) ? session.PlayerSquad[0] : null;
            var slotsData = session.GetActiveHeroSkillBarSlots(hero);
            string className = (slotsData.Count > 0 && !string.IsNullOrEmpty(slotsData[0].OwnerClassName))
                ? slotsData[0].OwnerClassName
                : ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayName;

            if (hero != null)
            {
                if (_headerText != null) _headerText.text = hero.Name;
                if (_levelBadgeText != null) _levelBadgeText.text = hero.Level.ToString();
                if (_classBadgeText != null) _classBadgeText.text = $"✦ {className.ToUpperInvariant()}";

                float hpPct = hero.MaxHp > 0 ? Mathf.Clamp01((float)hero.CurrentHp / hero.MaxHp) : 0f;
                float mpPct = hero.MaxMp > 0 ? Mathf.Clamp01((float)hero.CurrentMp / hero.MaxMp) : 0f;
                int expReq = Math.Max(1, ExperienceSystem.XpForNextLevel(hero.Level));
                float expPct = Mathf.Clamp01((float)hero.Experience / expReq);

                // Troca de herói (ou 1ª leitura): sem animação. Depois, a barra principal suaviza e o rastro escorre atrasado.
                if (!ReferenceEquals(_barsHeroRef, hero))
                {
                    _barsHeroRef = hero;
                    _hpBar.Snap(hpPct);
                    _mpBar.Snap(mpPct);
                    ApplyBar(_hpBar, _hpFill, _hpGhost, HpLossGhost);
                    ApplyBar(_mpBar, _mpFill, _mpGhost, MpLossGhost);
                }
                else
                {
                    _hpBar.SetTarget(hpPct);
                    _mpBar.SetTarget(mpPct);
                }
                if (_hpText != null) _hpText.text = $"HP {hero.CurrentHp:N0} / {hero.MaxHp:N0}";
                if (_mpText != null) _mpText.text = $"MP {hero.CurrentMp:N0} / {hero.MaxMp:N0}";
                if (_expFill != null) _expFill.fillAmount = expPct;
                if (_expText != null) _expText.text = $"EXP {hero.Experience:N0} / {expReq:N0} ({Mathf.RoundToInt(expPct * 100f)}%)";
            }

            if (_currencyText != null && session.Inventory != null)
            {
                int met = session.ResourceMine != null ? session.ResourceMine.Metals : 0;
                int min = session.ResourceMine != null ? session.ResourceMine.Minerals : 0;
                _currencyText.text = $"Soberanos: {session.Inventory.Gold:N0}   ·   Metais: {met:N0}   ·   Minerais: {min:N0}";
            }

            if (_portraitFrame != null)
            {
                session.BindActiveHeroPortrait();
                CharacterPortraitView.SetUguiPhoto(_portraitFrame, CharacterPortraitView.LoadForCharacter("hero"));
            }

            if (!_showSkillSlots) return;
            bool cheap = HudUiKit.CheapMotion;
            for (int i = 0; i < _slots.Count; i++)
            {
                var ui = _slots[i];
                var d = i < slotsData.Count ? slotsData[i] : null;
                ui.Data = d;
                string sid = d != null && d.HasSkill ? (d.SkillId ?? "") : "";
                if (sid != ui.LastSkillId)
                {
                    ui.LastSkillId = sid;
                    ui.Cd.Reset(); // troca de classe/skill não pisca "pronto"
                }
                if (d == null || !d.HasSkill)
                    ui.Cd.Reset();
                else
                    ui.Cd.Update(d.CooldownRemainingSeconds, d.CooldownTotalSeconds, _frameDt, cheap, d.IsUnlocked);
                ApplyReadyFlash(ui);

                if (d == null || !d.HasSkill)
                {
                    ui.Icon.texture = null;
                    ui.Icon.color = new Color(1f, 1f, 1f, 0f);
                    ui.Label.text = "";
                    ui.CostText.text = "";
                    ui.CdFill.fillAmount = 0f;
                    ui.CdText.text = "";
                    continue;
                }

                ui.Icon.texture = CombatSkillIconResolver.Resolve(d.IconKey, d.OwnerClassId);
                ui.Label.text = d.ShortLabel;
                if (!d.IsUnlocked)
                {
                    ui.Icon.color = new Color(0.35f, 0.38f, 0.44f, 0.65f);
                    ui.CdFill.fillAmount = 1f;
                    ui.CdText.text = $"Nv.{d.RequiredLevel}";
                    ui.CostText.text = "";
                }
                else if (d.IsOnCooldown)
                {
                    ui.Icon.color = new Color(0.50f, 0.52f, 0.60f, 0.90f);
                    ui.CdFill.fillAmount = ui.Cd.Fill; // véu radial: some no sentido horário a partir do topo
                    ui.CdText.text = SkillCooldownRadialModel.FormatRemaining(d.CooldownRemainingSeconds);
                    ui.CostText.text = d.MpCost > 0 ? $"{d.MpCost}m" : "";
                }
                else
                {
                    ui.Icon.color = Color.white;
                    ui.CdFill.fillAmount = 0f;
                    ui.CdText.text = "";
                    ui.CostText.text = d.TpCost > 0 ? $"{d.TpCost / 1000f:0.#}k" : (d.MpCost > 0 ? $"{d.MpCost}m" : "");
                }
            }
        }

        private static void ApplyReadyFlash(MiniSkillSlot ui)
        {
            float f = ui.Cd.ReadyFlash;
            if (ui.Flash != null)
            {
                var c = ReadyFlashColor;
                c.a = 0.55f * f * f; // queda quadrática: acende forte e apaga macio
                ui.Flash.color = c;
            }
            if (ui.Root != null)
            {
                float s = 1f + 0.08f * f;
                ui.Root.localScale = new Vector3(s, s, 1f);
            }
        }

        private void UpdateSkillTooltip(float dt)
        {
            if (_tooltipRt == null) return;

            int hovered = -1;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && _showSkillSlots)
            {
                Vector2 mp = mouse.position.ReadValue();
                Camera cam = (_canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : _canvas.worldCamera;
                for (int i = 0; i < _slots.Count; i++)
                {
                    var ui = _slots[i];
                    if (ui.Root == null || ui.Data == null || !ui.Data.HasSkill) continue;
                    if (RectTransformUtility.RectangleContainsScreenPoint(ui.Root, mp, cam)) { hovered = i; break; }
                }
            }

            if (hovered >= 0)
            {
                var ui = _slots[hovered];
                var d = ui.Data;
                _ttTitle.text = SkillTooltipFormatter.Title(d);
                _ttMeta.text = SkillTooltipFormatter.MetaLine(d);
                string desc = d.Description ?? "";
                _ttDesc.text = desc;
                _ttDesc.gameObject.SetActive(desc.Length > 0);
                string state = SkillTooltipFormatter.StateLine(d);
                _ttState.text = state;
                _ttState.gameObject.SetActive(state.Length > 0);
                if (hovered != _tooltipSlot)
                {
                    _tooltipSlot = hovered;
                    _tooltipRt.anchoredPosition = new Vector2(ui.Root.anchoredPosition.x, 10f);
                }
            }
            else
            {
                _tooltipSlot = -1;
            }

            float target = hovered >= 0 ? 1f : 0f;
            _tooltipAlpha = HudUiKit.CheapMotion ? target : Mathf.MoveTowards(_tooltipAlpha, target, dt * 9f);
            bool visible = _tooltipAlpha > 0.001f;
            if (_tooltipRt.gameObject.activeSelf != visible) _tooltipRt.gameObject.SetActive(visible);
            if (visible)
            {
                _tooltipGroup.alpha = _tooltipAlpha;
                float s = 0.96f + 0.04f * _tooltipAlpha; // leve "pop" ao abrir
                _tooltipRt.localScale = new Vector3(s, s, 1f);
            }
        }

        private void BuildSkillTooltip(Transform dock)
        {
            var go = new GameObject("SkillTooltip", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(dock, false);
            _tooltipRt = (RectTransform)go.transform;
            _tooltipRt.anchorMin = _tooltipRt.anchorMax = new Vector2(0.5f, 1f);
            _tooltipRt.pivot = new Vector2(0.5f, 0f);
            _tooltipRt.sizeDelta = new Vector2(300f, 60f);
            var bg = go.GetComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0f);
            bg.raycastTarget = false;
            HudUiKit.AddFrame(go.transform, HudUiKit.TexDeityGold);
            _tooltipGroup = go.GetComponent<CanvasGroup>();
            _tooltipGroup.alpha = 0f;
            _tooltipGroup.interactable = false;
            _tooltipGroup.blocksRaycasts = false;

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(22, 22, 16, 16);
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = go.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _ttTitle = CreateTooltipLine(go.transform, "Title", 15, new Color(1f, 0.86f, 0.46f));
            _ttMeta = CreateTooltipLine(go.transform, "Meta", 11, new Color(0.55f, 0.88f, 1f));
            _ttDesc = CreateTooltipLine(go.transform, "Desc", 12, new Color(0.90f, 0.92f, 0.96f));
            _ttDesc.fontStyle = FontStyle.Normal;
            _ttState = CreateTooltipLine(go.transform, "State", 11, new Color(1f, 0.52f, 0.42f));
            go.SetActive(false);
        }

        private Text CreateTooltipLine(Transform parent, string name, int size, Color col)
        {
            var t = CreateLabel(parent, name, "", size, FontStyle.Bold, col, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private void BuildTopLeftIdentityCard(Transform root)
        {
            var card = HudUiKit.CreateFramedRect(root, "CompactHeroIdentityCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -16f), new Vector2(440f, 112f), HudUiKit.TexDeityGold);

            // Retrato do herói (moldura circular ornamentada) dentro do cartão de identidade, à esquerda.
            _portraitFrame = CharacterPortraitView.CreateFramedUgui(
                card.transform, "HeroPortraitFrame",
                new Vector2(10f, -10f), new Vector2(92f, 92f),
                CharacterPortraitView.LoadForCharacter("hero"),
                () => CharacterPortraitView.RaisePickerRequest());

            // Losango de nível sobreposto no canto inferior direito do retrato.
            var badge = HudUiKit.CreateFramedRect(card.transform, "LevelBadge",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(88f, 24f), new Vector2(46f, 46f), HudUiKit.TexCrest);
            badge.transform.SetAsLastSibling();
            _levelBadgeText = CreateLabel(badge.transform, "LvTxt", "1", 13, FontStyle.Bold,
                new Color(1f, 0.92f, 0.62f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // o número fica na joia interna do losango
            var lvRt = (RectTransform)_levelBadgeText.transform;
            HudUiKit.PadWithNormalizedInsets(lvRt, HudUiKit.InsetCrest);

            _headerText = CreateLabel(card.transform, "HeroHdr", "Kael", 16, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.62f), new Vector2(1f, 1f), new Vector2(118f, 0f), new Vector2(-16f, -4f));

            _classBadgeText = CreateLabel(card.transform, "ClassHdr", "✦ HERDEIRO DE ANU", 12, FontStyle.Bold,
                new Color(0.98f, 0.85f, 0.40f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.36f), new Vector2(1f, 0.68f), new Vector2(118f, 0f), new Vector2(-16f, 0f));

            _currencyText = CreateLabel(card.transform, "CurrHdr", "Soberanos: 0", 11, FontStyle.Bold,
                new Color(0.78f, 0.90f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.08f), new Vector2(1f, 0.40f), new Vector2(118f, 4f), new Vector2(-16f, 4f));
        }

        private void BuildBottomVitalsAndSkillsDock(Transform root)
        {
            float dockW = InventorySidebarLayout.SkillBarWidth;
            float dockH = _showSkillSlots ? InventorySidebarLayout.SkillBarHeight : 120f;
            float dockY = InventorySidebarLayout.SkillBarBottom;

            var dock = new GameObject("CompactVitalsAndClassDock", typeof(RectTransform));
            dock.transform.SetParent(root, false);
            var dockRt = (RectTransform)dock.transform;
            dockRt.anchorMin = new Vector2(0.5f, 0f);
            dockRt.anchorMax = new Vector2(0.5f, 0f);
            dockRt.pivot = new Vector2(0.5f, 0f);
            dockRt.anchoredPosition = new Vector2(0f, dockY);
            dockRt.sizeDelta = new Vector2(dockW, dockH);

            // Asas ornamentadas atrás do card (arte já existente; RawImage, sem Sprite.Create)
            var wing = HudUiKit.CreateFramedRect(dock.transform, "DockWingArt",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, HudUiKit.TexWing);
            var wingRt = (RectTransform)wing.transform;
            wingRt.anchorMin = Vector2.zero;
            wingRt.anchorMax = Vector2.one;
            wingRt.offsetMin = new Vector2(-80f, -10f);
            wingRt.offsetMax = new Vector2(80f, 24f);

            // Plinto central sob barras/slots
            var plinth = HudUiKit.CreateFramedRect(dock.transform, "DockPlinth",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(_showSkillSlots ? 520f : 420f, _showSkillSlots ? 92f : 44f),
                HudUiKit.TexPanelMain);

            // Orbes de HP (esq.) e MP (dir.)
            BuildVitalOrb(dock.transform, "HpOrb", new Vector2(-306f, 22f),
                new Color(0.84f, 0.16f, 0.20f, 1f), HpLossGhost, "HP 130 / 130",
                out _hpFill, out _hpGhost, out _hpText);
            BuildVitalOrb(dock.transform, "MpOrb", new Vector2(306f, 22f),
                new Color(0.14f, 0.60f, 0.96f, 1f), MpLossGhost, "MP 40 / 40",
                out _mpFill, out _mpGhost, out _mpText);

            // Trilha de EXP com a moldura de HP de monstro (trilho estreito ornamentado)
            float expY = _showSkillSlots ? 96f : 70f;
            var expGo = HudUiKit.CreateFramedRect(dock.transform, "ExpTrack",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, expY), new Vector2(420f, 44f), HudUiKit.TexSlimRow);
            var expHost = HudUiKit.CreateInsetHost(expGo.transform, "ExpInner", HudUiKit.InsetSlimRow);
            _expFill = CreateFill(expHost, new Color(0.54f, 0.36f, 0.96f, 0.96f));
            _expText = CreateLabel(expHost, "ExpTxt", "EXP 0 / 90 (0%)", 9, FontStyle.Bold,
                new Color(0.94f, 0.92f, 1f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            if (!_showSkillSlots)
            {
                BuildSkillTooltip(dock.transform);
                return;
            }

            // 8 slots em moldura de carta (ícone, recarga radial, tecla e trava Nv.X)
            for (int i = 0; i < 8; i++)
            {
                float x = -224f + i * 64f;
                var slotGo = HudUiKit.CreateFramedRect(dock.transform, $"ClassSlot_{i + 1}",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(x, 10f), new Vector2(58f, 58f), HudUiKit.TexLootSlotCommon);

                var iconHost = HudUiKit.CreateInsetHost(slotGo.transform, "IconHost", HudUiKit.InsetLootSlot);
                var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icoGo.transform.SetParent(iconHost, false);
                var irt = (RectTransform)icoGo.transform;
                irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
                irt.offsetMin = Vector2.zero; irt.offsetMax = Vector2.zero;
                var ico = icoGo.GetComponent<RawImage>();
                ico.raycastTarget = false;

                var cdGo = new GameObject("CdFill", typeof(RectTransform), typeof(Image));
                cdGo.transform.SetParent(iconHost, false);
                var cdrt = (RectTransform)cdGo.transform;
                cdrt.anchorMin = Vector2.zero; cdrt.anchorMax = Vector2.one;
                cdrt.offsetMin = Vector2.zero; cdrt.offsetMax = Vector2.zero;
                var cdImg = cdGo.GetComponent<Image>();
                cdImg.color = new Color(0.02f, 0.03f, 0.07f, 0.78f);
                cdImg.sprite = HudUiKit.WhiteSprite;
                cdImg.type = Image.Type.Filled;
                cdImg.fillMethod = Image.FillMethod.Radial360;
                cdImg.fillOrigin = (int)Image.Origin360.Top;
                cdImg.fillClockwise = false;
                cdImg.fillAmount = 0f;
                cdImg.raycastTarget = false;

                var flGo = new GameObject("ReadyFlash", typeof(RectTransform), typeof(Image));
                flGo.transform.SetParent(iconHost, false);
                var flrt = (RectTransform)flGo.transform;
                flrt.anchorMin = Vector2.zero; flrt.anchorMax = Vector2.one;
                flrt.offsetMin = Vector2.zero; flrt.offsetMax = Vector2.zero;
                var flImg = flGo.GetComponent<Image>();
                flImg.color = new Color(ReadyFlashColor.r, ReadyFlashColor.g, ReadyFlashColor.b, 0f);
                flImg.raycastTarget = false;

                CreateLabel(slotGo.transform, "Key", (i + 1).ToString(), 9, FontStyle.Bold,
                    new Color(1f, 0.90f, 0.50f), TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(5f, 0f), new Vector2(0f, -3f));
                var cost = CreateLabel(slotGo.transform, "Cost", "", 8, FontStyle.Bold,
                    new Color(0.45f, 0.88f, 1f), TextAnchor.UpperRight, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-5f, -3f));
                var cdTxt = CreateLabel(iconHost, "CdTxt", "", 11, FontStyle.Bold,
                    new Color(1f, 0.88f, 0.42f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var lbl = CreateLabel(slotGo.transform, "Lbl", "", 8, FontStyle.Bold,
                    Color.white, TextAnchor.LowerCenter, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, 0f));

                _slots.Add(new MiniSkillSlot
                {
                    Icon = ico, CdFill = cdImg, CdText = cdTxt, Label = lbl, CostText = cost,
                    Root = (RectTransform)slotGo.transform, Flash = flImg
                });
            }

            BuildSkillTooltip(dock.transform);
        }

        private void BuildVitalOrb(Transform parent, string name, Vector2 pos, Color fillCol, Color ghostCol, string label,
            out Image fill, out Image ghost, out Text text)
        {
            var orb = HudUiKit.CreateFramedRect(parent, name,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                pos, new Vector2(118f, 118f), HudUiKit.TexOrb);
            var inner = HudUiKit.CreateInsetHost(orb.transform, "OrbInner", HudUiKit.InsetOrb);

            var bgGo = new GameObject("OrbBg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(inner, false);
            var bgRt = (RectTransform)bgGo.transform;
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(fillCol.r * 0.18f, fillCol.g * 0.18f, fillCol.b * 0.18f, 0.95f);
            bgImg.raycastTarget = false;

            ghost = CreateFill(inner, ghostCol);
            ghost.gameObject.name = "Ghost";
            ghost.fillMethod = Image.FillMethod.Radial360;
            ghost.fillOrigin = (int)Image.Origin360.Bottom;
            ghost.fillClockwise = false;
            fill = CreateFill(inner, fillCol);
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Bottom;
            fill.fillClockwise = false;
            // o fill do orbe não precisa da folga de 1px das barras
            var frt = (RectTransform)fill.transform;
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var grt = (RectTransform)ghost.transform;
            grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;

            text = CreateLabel(inner, "OrbTxt", label, 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos; rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = col;
            go.GetComponent<Image>().raycastTarget = false;
            return go;
        }

        private Image CreateFill(Transform parent, Color col)
        {
            var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(1f, 1f); rt.offsetMax = new Vector2(-1f, -1f);
            var img = go.GetComponent<Image>();
            img.color = col;
            img.sprite = HudUiKit.WhiteSprite; // sem sprite o Filled ignora fillAmount e a barra fica sempre cheia
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 1f;
            img.raycastTarget = false;
            return img;
        }

        private Text CreateLabel(Transform parent, string name, string text, int size, FontStyle style, Color col,
            TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }
    }
}
