using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// HUD Unificado Compacto para cenas autônomas (Fase 1 Khar-Dûn e Nave-Mãe):
    /// - Topo-Esquerdo: Nome do Protagonista, Nível, Classe Ativa (`✦ HERDEIRO DE ANU`) e Soberanos.
    /// - Inferior-Central (acima da faixa de prompt): Barras de HP (Carmesim), MP (Ciano), EXP (Violeta)
    ///   e os 8 Slots de Habilidades conectados EXCLUSIVAMENTE à classe ativa do personagem principal (com CD e trava de nível).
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
                if (_headerText != null) _headerText.text = $"{hero.Name}  ·  Nv.{hero.Level}";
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
            bg.color = new Color(0.02f, 0.03f, 0.07f, 0.94f);
            bg.raycastTarget = false;
            var outl = go.AddComponent<Outline>();
            outl.effectColor = new Color(0.86f, 0.70f, 0.38f, 0.85f);
            outl.effectDistance = new Vector2(1.2f, -1.2f);
            _tooltipGroup = go.GetComponent<CanvasGroup>();
            _tooltipGroup.alpha = 0f;
            _tooltipGroup.interactable = false;
            _tooltipGroup.blocksRaycasts = false;

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 9, 10);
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
            var card = CreatePanel(root, "CompactHeroIdentityCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, -14f), new Vector2(430f, 76f), new Color(0.03f, 0.05f, 0.10f, 0.78f));
            var outl = card.AddComponent<Outline>();
            outl.effectColor = new Color(0.76f, 0.62f, 0.34f, 0.72f);
            outl.effectDistance = new Vector2(1.1f, -1.1f);

            _portraitFrame = CharacterPortraitView.CreateFramedUgui(
                card.transform, "HeroPortraitFrame",
                new Vector2(6f, -6f), new Vector2(64f, 64f),
                CharacterPortraitView.LoadForCharacter("hero"),
                () => CharacterPortraitView.RaisePickerRequest());

            _headerText = CreateLabel(card.transform, "HeroHdr", "Kael · Nv.1", 14, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.52f), new Vector2(1f, 1f), new Vector2(74f, 0f), new Vector2(-10f, 0f));

            _classBadgeText = CreateLabel(card.transform, "ClassHdr", "✦ HERDEIRO DE ANU", 11, FontStyle.Bold,
                new Color(0.98f, 0.85f, 0.40f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.28f), new Vector2(1f, 0.56f), new Vector2(74f, 0f), new Vector2(-10f, 0f));

            _currencyText = CreateLabel(card.transform, "CurrHdr", "Soberanos: 0", 11, FontStyle.Bold,
                new Color(0.78f, 0.90f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0.32f), new Vector2(74f, 2f), new Vector2(-10f, 0f));
        }

        private void BuildBottomVitalsAndSkillsDock(Transform root)
        {
            float dockH = _showSkillSlots ? 98f : 48f;
            var dock = CreatePanel(root, "CompactVitalsAndClassDock",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 60f), new Vector2(540f, dockH), new Color(0.03f, 0.05f, 0.10f, 0.78f));
            var outl = dock.AddComponent<Outline>();
            outl.effectColor = new Color(0.76f, 0.62f, 0.34f, 0.65f);
            outl.effectDistance = new Vector2(1.1f, -1.1f);

            // Barras de HP (esq.) e MP (dir.) no topo do dock
            float barTopY = -8f;
            var hpBg = CreatePanel(dock.transform, "HpBg", new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, barTopY), new Vector2(-18f, 18f), new Color(0.14f, 0.04f, 0.05f, 0.95f));
            _hpGhost = CreateFill(hpBg.transform, HpLossGhost); // atrás da principal (criado antes = desenhado antes)
            _hpGhost.gameObject.name = "Ghost";
            _hpFill = CreateFill(hpBg.transform, new Color(0.84f, 0.16f, 0.20f, 1f));
            _hpText = CreateLabel(hpBg.transform, "HpTxt", "HP 130 / 130", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var mpBg = CreatePanel(dock.transform, "MpBg", new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, barTopY), new Vector2(-18f, 18f), new Color(0.04f, 0.09f, 0.18f, 0.95f));
            _mpGhost = CreateFill(mpBg.transform, MpLossGhost);
            _mpGhost.gameObject.name = "Ghost";
            _mpFill = CreateFill(mpBg.transform, new Color(0.14f, 0.60f, 0.96f, 1f));
            _mpText = CreateLabel(mpBg.transform, "MpTxt", "MP 40 / 40", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Barra de EXP logo abaixo de HP/MP
            var expBg = CreatePanel(dock.transform, "ExpBg", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -30f), new Vector2(-18f, 11f), new Color(0.05f, 0.05f, 0.12f, 0.94f));
            _expFill = CreateFill(expBg.transform, new Color(0.54f, 0.36f, 0.96f, 0.96f));
            _expText = CreateLabel(expBg.transform, "ExpTxt", "EXP 0 / 90 (0%)", 9, FontStyle.Bold,
                new Color(0.94f, 0.92f, 1f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            if (!_showSkillSlots) return;

            // 8 Slots compactos das habilidades EXCLUSIVAS da classe ativa
            for (int i = 0; i < 8; i++)
            {
                float x = -224f + i * 64f;
                var slotGo = CreatePanel(dock.transform, $"ClassSlot_{i + 1}",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(x, 6f), new Vector2(56f, 44f), new Color(0.06f, 0.09f, 0.16f, 0.94f));
                var so = slotGo.AddComponent<Outline>();
                so.effectColor = new Color(0.62f, 0.68f, 0.78f, 0.62f);
                so.effectDistance = new Vector2(1f, -1f);

                var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icoGo.transform.SetParent(slotGo.transform, false);
                var irt = (RectTransform)icoGo.transform;
                irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
                irt.offsetMin = new Vector2(2f, 2f); irt.offsetMax = new Vector2(-2f, -2f);
                var ico = icoGo.GetComponent<RawImage>();
                ico.raycastTarget = false;

                var cdGo = new GameObject("CdFill", typeof(RectTransform), typeof(Image));
                cdGo.transform.SetParent(slotGo.transform, false);
                var cdrt = (RectTransform)cdGo.transform;
                cdrt.anchorMin = Vector2.zero; cdrt.anchorMax = Vector2.one;
                cdrt.offsetMin = new Vector2(2f, 2f); cdrt.offsetMax = new Vector2(-2f, -2f);
                var cdImg = cdGo.GetComponent<Image>();
                cdImg.color = new Color(0.02f, 0.03f, 0.07f, 0.78f);
                cdImg.sprite = HudUiKit.WhiteSprite; // Filled exige sprite
                cdImg.type = Image.Type.Filled;
                cdImg.fillMethod = Image.FillMethod.Radial360;
                cdImg.fillOrigin = (int)Image.Origin360.Top;
                cdImg.fillClockwise = false; // a parte já recarregada cresce no sentido horário (padrão de ARPG)
                cdImg.fillAmount = 0f;
                cdImg.raycastTarget = false;

                // Brilho de "pronto" (pisca uma vez quando a recarga termina; desligado no modo leve)
                var flGo = new GameObject("ReadyFlash", typeof(RectTransform), typeof(Image));
                flGo.transform.SetParent(slotGo.transform, false);
                var flrt = (RectTransform)flGo.transform;
                flrt.anchorMin = Vector2.zero; flrt.anchorMax = Vector2.one;
                flrt.offsetMin = new Vector2(1f, 1f); flrt.offsetMax = new Vector2(-1f, -1f);
                var flImg = flGo.GetComponent<Image>();
                flImg.color = new Color(ReadyFlashColor.r, ReadyFlashColor.g, ReadyFlashColor.b, 0f);
                flImg.raycastTarget = false;

                CreateLabel(slotGo.transform, "Key", (i + 1).ToString(), 9, FontStyle.Bold,
                    new Color(1f, 0.90f, 0.50f), TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(3f, 0f), new Vector2(0f, -1f));
                var cost = CreateLabel(slotGo.transform, "Cost", "", 8, FontStyle.Bold,
                    new Color(0.45f, 0.88f, 1f), TextAnchor.UpperRight, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-3f, -1f));
                var cdTxt = CreateLabel(slotGo.transform, "CdTxt", "", 11, FontStyle.Bold,
                    new Color(1f, 0.88f, 0.42f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var lbl = CreateLabel(slotGo.transform, "Lbl", "", 8, FontStyle.Bold,
                    Color.white, TextAnchor.LowerCenter, Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, 0f));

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
