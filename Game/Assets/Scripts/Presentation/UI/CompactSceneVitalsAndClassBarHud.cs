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
    /// - Topo-Esquerdo: cartão ornamentado (frame_deity_gold) com retrato do herói,
    ///   nome, classe ativa (`✦ HERDEIRO DE ANU`) e Soberanos / Metais / Minerais.
    /// - Inferior-Central: card 760×168 (Asas + barras líquidas oficiais de HP/MP + trilha de EXP + 8 slots em frame_card_slot).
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
        private RectTransform _identityCardRt;
        private LiquidVitalBarView _hpView;
        private LiquidVitalBarView _mpView;
        private readonly DelayedVitalBarModel _hpBar = new DelayedVitalBarModel(1f);
        private readonly DelayedVitalBarModel _mpBar = new DelayedVitalBarModel(1f);
        private readonly LiquidVitalFxModel _hpFx = new LiquidVitalFxModel();
        private readonly LiquidVitalFxModel _mpFx = new LiquidVitalFxModel();
        private object _barsHeroRef;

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
            Canvas.ForceUpdateCanvases();
            _hpView?.RefreshInsets();
            _mpView?.RefreshInsets();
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
            _hpFx.Step(_hpBar, dt, cheap);
            _mpFx.Step(_mpBar, dt, cheap);
            _hpView?.Apply(_hpBar, _hpFx, null, cheap);
            _mpView?.Apply(_mpBar, _mpFx, null, cheap);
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
            bool female = session.Journey != null && session.Journey.HeroIsFemale;

            if (hero != null)
            {
                if (_headerText != null) _headerText.text = hero.Name;
                if (_levelBadgeText != null) _levelBadgeText.text = "Nv. " + hero.Level.ToString();
                if (_classBadgeText != null) _classBadgeText.text = ClassSkillBarAndCooldownSystem.ClassBadgeText(className, female);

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
                    _hpFx.Snap(hpPct);
                    _mpFx.Snap(mpPct);
                }
                else
                {
                    _hpBar.SetTarget(hpPct);
                    _mpBar.SetTarget(mpPct);
                }
                string hpLabel = $"{hero.CurrentHp:N0} / {hero.MaxHp:N0}";
                string mpLabel = $"{hero.CurrentMp:N0} / {hero.MaxMp:N0}";
                if (_hpView != null && _hpView.ValueText != null) _hpView.ValueText.text = hpLabel;
                if (_mpView != null && _mpView.ValueText != null) _mpView.ValueText.text = mpLabel;
                if (_expFill != null) _expFill.fillAmount = expPct;
                if (_expText != null) _expText.text = $"EXP {hero.Experience:N0} / {expReq:N0} ({Mathf.RoundToInt(expPct * 100f)}%)";
            }

            if (_currencyText != null && session.Inventory != null)
            {
                int met = session.ResourceMine != null ? session.ResourceMine.Metals : 0;
                int min = session.ResourceMine != null ? session.ResourceMine.Minerals : 0;
                _currencyText.text = $"Soberanos: {session.Inventory.Gold:N0} · Metais: {met:N0} · Minerais: {min:N0}";
            }

            if (_portraitFrame != null)
            {
                session.BindActiveHeroPortrait();
                CharacterPortraitView.SetUguiPhoto(_portraitFrame, CharacterPortraitView.LoadPreferred("hero"));
            }

            FitIdentityCard();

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
                new Vector2(HudTopLeftLayout.Margin, -HudTopLeftLayout.Margin),
                new Vector2(HudTopLeftLayout.CurrentCardWidth, HudTopLeftLayout.CardHeight),
                HudUiKit.TexDeityGold);
            _identityCardRt = (RectTransform)card.transform;

            // Retrato limpo (recorte com alpha), sem anel nem losango, à esquerda do cartão.
            _portraitFrame = CharacterPortraitView.CreateFramedUgui(
                card.transform, "HeroPortraitFrame",
                new Vector2(HudTopLeftLayout.Pad, -HudTopLeftLayout.Pad),
                new Vector2(HudTopLeftLayout.PortraitSize, HudTopLeftLayout.PortraitSize),
                CharacterPortraitView.LoadPreferred("hero"),
                () => CharacterPortraitView.RaisePickerRequest());

            _headerText = CreateLeftLabel(card.transform, "HeroHdr", "Kael", 16, FontStyle.Bold, Color.white);
            _levelBadgeText = CreateLeftLabel(card.transform, "LvTxt", "Nv. 1", 12, FontStyle.Bold,
                new Color(1f, 0.92f, 0.62f));
            _classBadgeText = CreateLeftLabel(card.transform, "ClassHdr", "✦ HERDEIRO DE ANU", 12, FontStyle.Bold,
                new Color(0.98f, 0.85f, 0.40f));
            _currencyText = CreateLeftLabel(card.transform, "CurrHdr", "Soberanos: 0 · Metais: 0 · Minerais: 0", 11, FontStyle.Bold,
                new Color(0.78f, 0.90f, 1f));
            FitIdentityCard();
        }

        /// <summary>
        /// Largura = conteúdo + padding. "Nv. N" vai logo após o nome, na mesma linha —
        /// sem área vazia à direita dos minerais / debaixo do nível.
        /// </summary>
        private void FitIdentityCard()
        {
            if (_identityCardRt == null) return;
            float nameW = HudTopLeftLayout.Preferred(_headerText);
            float lvW = HudTopLeftLayout.Preferred(_levelBadgeText);
            float classW = HudTopLeftLayout.Preferred(_classBadgeText);
            float curW = HudTopLeftLayout.Preferred(_currencyText);
            float line1 = nameW + HudTopLeftLayout.NameLevelGap + lvW;
            float textW = Mathf.Max(line1, classW, curW);
            float width = HudTopLeftLayout.WidthForTextColumn(textW);
            _identityCardRt.sizeDelta = new Vector2(width, HudTopLeftLayout.CardHeight);
            HudTopLeftLayout.SetCurrentCardWidth(width);

            float x = HudTopLeftLayout.TextLeft;
            float y = -HudTopLeftLayout.Pad;
            PlaceLeft(_headerText, x, y, nameW + 2f, HudTopLeftLayout.NameLineH);
            PlaceLeft(_levelBadgeText, x + nameW + HudTopLeftLayout.NameLevelGap, y - 2f, lvW + 2f, HudTopLeftLayout.NameLineH);
            y -= HudTopLeftLayout.NameLineH + HudTopLeftLayout.LineGap;
            PlaceLeft(_classBadgeText, x, y, classW + 2f, HudTopLeftLayout.ClassLineH);
            y -= HudTopLeftLayout.ClassLineH + HudTopLeftLayout.LineGap;
            PlaceLeft(_currencyText, x, y, curW + 2f, HudTopLeftLayout.CurrencyLineH);
        }

        private Text CreateLeftLabel(Transform parent, string name, string text, int size, FontStyle style, Color col)
        {
            var t = CreateLabel(parent, name, text, size, style, col, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = t.rectTransform;
            rt.pivot = new Vector2(0f, 1f);
            return t;
        }

        private static void PlaceLeft(Text t, float x, float y, float w, float h)
        {
            if (t == null) return;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(Mathf.Max(8f, w), h);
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
                new Vector2(0f, 4f), new Vector2(_showSkillSlots ? 520f : 420f, _showSkillSlots ? 102f : 44f),
                HudUiKit.TexPanelMain);

            // Barras líquidas oficiais de HP (esq.) e MP (dir.) — tubo de vidro com líquido, no topo do card,
            // entre as asas; EXP logo abaixo e os 8 slots no plinto.
            float baseY = _showSkillSlots ? 70f : 12f;
            const float barGap = LiquidVitalBarView.BarGapPx;
            float barW = (dockW - 20f - barGap) * 0.5f;
            Vector2 barSize = LiquidVitalBarView.SizeForWidth(barW);
            float barY = baseY + 36f;
            _hpView = LiquidVitalBarView.Build(dock.transform, "HpBar",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0f),
                new Vector2(-barGap * 0.5f, barY), barSize, LiquidVitalKind.Health, _font, 11);
            _mpView = LiquidVitalBarView.Build(dock.transform, "MpBar",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(barGap * 0.5f, barY), barSize, LiquidVitalKind.Mana, _font, 11);

            // Trilha de EXP com a moldura de HP de monstro (trilho estreito ornamentado)
            var expGo = HudUiKit.CreateFramedRect(dock.transform, "ExpTrack",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, baseY), new Vector2(420f, 34f), HudUiKit.TexSlimRow);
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
                    new Vector2(x, 16f), new Vector2(HudUiKit.ActionSlotSize, HudUiKit.ActionSlotSize), HudUiKit.TexLootSlotCommon);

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

                CreateLabel(iconHost, "Key", (i + 1).ToString(), 10, FontStyle.Bold,
                    new Color(1f, 0.92f, 0.55f), TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(0f, -1f));
                var cost = CreateLabel(iconHost, "Cost", "", 8, FontStyle.Bold,
                    new Color(0.45f, 0.88f, 1f), TextAnchor.UpperRight, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-2f, -1f));
                var cdTxt = CreateLabel(iconHost, "CdTxt", "", 11, FontStyle.Bold,
                    new Color(1f, 0.88f, 0.42f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var lbl = CreateLabel(slotGo.transform, "Lbl", "", 8, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
                var lrt = (RectTransform)lbl.transform;
                lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0f);
                lrt.pivot = new Vector2(0.5f, 1f);
                lrt.anchoredPosition = new Vector2(0f, 1f);
                lrt.sizeDelta = new Vector2(62f, 12f);

                _slots.Add(new MiniSkillSlot
                {
                    Icon = ico, CdFill = cdImg, CdText = cdTxt, Label = lbl, CostText = cost,
                    Root = (RectTransform)slotGo.transform, Flash = flImg
                });
            }

            BuildSkillTooltip(dock.transform);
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
