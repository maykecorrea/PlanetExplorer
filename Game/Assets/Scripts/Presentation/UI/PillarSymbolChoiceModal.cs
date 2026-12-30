using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal emoldurado do Pilar do Enigma: mostra os 4 símbolos e pergunta "Qual você quer ativar?".
    /// Molduras do Mayke já no projeto, carregadas por OrnateUiFrames.Load (as mesmas do login/HUD): frame_login_glass_card, frame_card_slot, btn_login_gold_primary,
    /// btn_primary_9slice e tema global AAA (<see cref="GlobalCosmicChatTheme"/> + layout <see cref="PartyDialogueBoxPanel"/>).
    /// Ícones: icon_pillar_* (feat/hud-art) ou glifo desenhado por código.
    /// uGUI próprio (não usa ExclusivePanelId). Teclas: 1–4 escolhe, Esc/Botão Dir. fecha, clique nos cartões.
    /// Também mostra a fala do parceiro Valerius Korr ("Deixa que eu resolvo.") na nova barra de diálogo AAA.
    /// </summary>
    public sealed class PillarSymbolChoiceModal : MonoBehaviour
    {
        public const string ArtTabletBg = "Textures/UI/Puzzle/bg_cavern_tablet_modal";
        public const string ArtPedestalFrame = "Textures/UI/Puzzle/frame_tablet_pillar_pedestal";
        public const string ArtCtaButton = "Textures/UI/Puzzle/btn_tablet_cta_gold";
        public const string ArtStepArrow = "Textures/UI/Puzzle/icon_tablet_step_arrow";
        public const string ArtGlassCard = "Textures/UI/Login/frame_login_glass_card";
        public const string ArtCardSlot = "Textures/UI/panels/frame_card_slot";
        public const string ArtGoldButton = "Textures/UI/Login/btn_login_gold_primary";
        public const string ArtCancelButton = "Textures/UI/panels/btn_primary_9slice";
        public const string ArtDialogueBox = "Textures/UI/panels/bg_dialogue_box";
        public const string ArtPartnerPortrait = "Textures/UI/Portraits/grao_arquiteto_lamina";
        public const float DialogueCharsPerSecond = PartyDialogueBoxPanel.CharsPerSecond;

        private const int ParticlesPerCard = 18;
        private const float CardBaseY = -16f;
        private const float CardHoverLiftPx = 8f;

        private struct CosmicMote
        {
            public RawImage Graphic;
            public RectTransform Rect;
            public float Phase;
            public float Speed;
            public float BaseX;
            public float SwayAmp;
            public float SwayFreq;
            public float BaseSize;
            public float BurstAngle;
            public float BurstSpeed;
            public Color Tint;
            public bool IsStar;
        }

        private sealed class CardCosmicRig
        {
            public RectTransform SlotRect;
            public Vector2 BasePos;
            public Graphic PedestalFrame;
            public RawImage OuterHalo;
            public Image RimGlow;
            public RawImage SweepBeam;
            public RectTransform SweepRect;
            public RawImage MedallionAura;
            public RectTransform MedallionAuraRect;
            public RawImage MedallionRing;
            public RectTransform MedallionRingRect;
            public RawImage Icon;
            public RectTransform IconRect;
            public Text ActionTag;
            public Text NameText;
            public Text KeyText;
            public RawImage CrestFlare;
            public RectTransform CrestFlareRect;
            public RawImage[] OrbitNodes;
            public RectTransform[] OrbitRects;
            public RawImage ClickShockwave;
            public RectTransform ClickShockwaveRect;
            public CosmicMote[] Motes;
        }

        private static Texture2D _sOuterBloomTex;
        private static Sprite _sCosmicRimSprite;
        private static Texture2D _sRadialGlowTex;
        private static Texture2D _sRuneRingTex;
        private static Texture2D _sStarFlareTex;
        private static Texture2D _sOrbParticleTex;
        private static Texture2D _sSweepBeamTex;

        private static readonly Color HoverCyan = new Color(0.38f, 0.94f, 1.00f, 1f);
        private static readonly Color HoverIceWhite = new Color(0.92f, 0.99f, 1.00f, 1f);
        private static readonly Color HoverViolet = new Color(0.56f, 0.50f, 1.00f, 1f);
        private static readonly Color ActiveGold = new Color(1.00f, 0.82f, 0.36f, 1f);
        private static readonly Color IdleActionColor = new Color(0.45f, 0.91f, 1f, 1f);
        private static readonly Color IdleNameColor = new Color(1f, 0.89f, 0.64f, 1f);
        private static readonly Color IdleKeyColor = new Color(0.50f, 0.89f, 1f, 1f);

        private Canvas _canvas;
        private GameObject _modalRoot, _tabletRoot, _dialogueRoot;
        private RectTransform _dialogueBox, _dialogueNamePlate, _dialoguePortraitRoot;
        private CanvasGroup _dialogueGroup;
        private GlobalCosmicChatTheme.UguiChatChrome _dialogueChrome;
        private RawImage _dialoguePortraitRaw;
        private Text _dialoguePortraitFallback;
        private Text _title, _attempts, _dialogueName, _dialogueText;
        private readonly Image[] _cardHighlights = new Image[4];
        private readonly RawImage[] _icons = new RawImage[4];
        private readonly CardCosmicRig[] _cardRigs = new CardCosmicRig[4];
        private readonly PillarCardSelectionState _selectionState = new PillarCardSelectionState();
        private Action<CavernPillarSymbol> _onChoose;
        private Action _onCancel;
        private Action _onTabletClose;
        private float _dialogueTimer;
        private float _dialogueOpenedAt;
        private float _dialogueFade;
        private string _dialogueFullText = "";
        private float _dialogueVisibleChars;
        private Action _onDialogueDone;
        private Font _font;
        private float _vfxClock;
        private float _openedAt;
        private float _tabletOpenedAt;

        public bool IsOpen => (_modalRoot != null && _modalRoot.activeSelf) || (_tabletRoot != null && _tabletRoot.activeSelf);
        public bool IsTabletOpen => _tabletRoot != null && _tabletRoot.activeSelf;
        public bool IsDialogueShowing => _dialogueRoot != null && _dialogueRoot.activeSelf;
        public bool IsDialogueTyping => _dialogueVisibleChars < _dialogueFullText.Length;
        public Canvas Canvas => _canvas;
        public PillarCardSelectionState SelectionState => _selectionState;

        public float GetCardHighlightAlpha(int index)
        {
            if (index < 0 || index >= _cardHighlights.Length || _cardHighlights[index] == null) return 0f;
            return _cardHighlights[index].color.a;
        }

        public void EnsureBuilt()
        {
            if (_canvas != null) return;
            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            var cgo = new GameObject("PillarPuzzleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            _canvas = cgo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 320;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            BuildModal(cgo.transform);
            BuildTabletModal(cgo.transform);
            BuildDialogue(cgo.transform);
            _modalRoot.SetActive(false);
            _tabletRoot.SetActive(false);
            _dialogueRoot.SetActive(false);
        }

        private static Texture2D LoadArt(string path) => OrnateUiFrames.Load(path);

        private void BuildModal(Transform parent)
        {
            EnsureCosmicVfxAssets();

            _modalRoot = NewRect("PillarModal", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = _modalRoot.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.045f, 0.78f);

            var card = NewRect("Card", _modalRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1220f, 648f));
            AddFrame(card, ArtTabletBg, new Color(0.03f, 0.055f, 0.095f, 0.98f));

            _title = AddText(card.transform, "Title", "PILAR DO ENIGMA", 20, FontStyle.Bold, new Color(0.93f, 0.81f, 0.49f), new Vector2(0f, 250f), new Vector2(1020f, 34f));
            AddText(card.transform, "Question", KharDunPillarPuzzleData.ModalQuestion, 32, FontStyle.Bold, new Color(0.71f, 0.94f, 1f), new Vector2(0f, 208f), new Vector2(1020f, 44f));
            _attempts = AddText(card.transform, "Attempts", "", 16, FontStyle.Normal, new Color(0.64f, 0.75f, 0.85f), new Vector2(0f, 170f), new Vector2(1040f, 26f));

            for (int i = 0; i < 4; i++)
            {
                var sym = (CavernPillarSymbol)i;
                float x = -420f + i * 280f;
                var basePos = new Vector2(x, CardBaseY);
                var slot = NewRect("Symbol_" + i, card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), basePos, new Vector2(224f, 354f));

                // 1. Halo cósmico externo atrás da moldura (radiância volumétrica ao passar o mouse)
                var outerHaloGo = NewRect("OuterCosmicHalo", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(296f, 424f));
                var outerHalo = outerHaloGo.AddComponent<RawImage>();
                outerHalo.texture = _sOuterBloomTex;
                outerHalo.color = new Color(HoverCyan.r, HoverCyan.g, HoverCyan.b, 0f);
                outerHalo.raycastTarget = false;

                // 2. Moldura oficial do pedestal (preserva o interior obsidiana escuro intacto)
                var frameGo = NewRect("PedestalFrame", slot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var frameGraphic = AddFrame(frameGo, ArtPedestalFrame, new Color(0.045f, 0.075f, 0.125f, 1f));
                frameGraphic.raycastTarget = false;

                // 3. Feixe de luz cósmica diagonal mascarado dentro do cartão
                var sweepMaskGo = NewRect("CosmicSweepMask", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(194f, 322f));
                sweepMaskGo.AddComponent<RectMask2D>();
                var sweepGo = NewRect("LightSweep", sweepMaskGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220f, -140f), new Vector2(310f, 88f));
                sweepGo.transform.localRotation = Quaternion.Euler(0f, 0f, -30f);
                var sweepImg = sweepGo.AddComponent<RawImage>();
                sweepImg.texture = _sSweepBeamTex;
                sweepImg.color = new Color(HoverIceWhite.r, HoverIceWhite.g, HoverIceWhite.b, 0f);
                sweepImg.raycastTarget = false;

                // 4. Aura nebulosa radial + anel rúnico giratório atrás do medalhão
                var auraGo = NewRect("MedallionAura", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(218f, 218f));
                var auraImg = auraGo.AddComponent<RawImage>();
                auraImg.texture = _sRadialGlowTex;
                auraImg.color = new Color(HoverCyan.r, HoverCyan.g, HoverCyan.b, 0f);
                auraImg.raycastTarget = false;

                var ringGo = NewRect("MedallionRing", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(186f, 186f));
                var ringImg = ringGo.AddComponent<RawImage>();
                ringImg.texture = _sRuneRingTex;
                ringImg.color = new Color(HoverCyan.r, HoverCyan.g, HoverCyan.b, 0f);
                ringImg.raycastTarget = false;

                // 5. Borda luminosa cósmica oca (substitui o antigo retângulo ciano chapado)
                var hiGo = NewRect("HoverGlow", slot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var hi = hiGo.AddComponent<Image>();
                hi.sprite = _sCosmicRimSprite;
                hi.type = Image.Type.Simple;
                hi.preserveAspect = false;
                hi.color = new Color(HoverCyan.r, HoverCyan.g, HoverCyan.b, 0f);
                hi.raycastTarget = false;
                _cardHighlights[i] = hi;

                var actionTag = AddText(slot.transform, "ActionTag", "ESCOLHER", 13, FontStyle.Bold, IdleActionColor, new Vector2(0f, 114f), new Vector2(180f, 22f));
                AddText(slot.transform, "HintTag", "NE · SE · NW · SW", 10, FontStyle.Normal, new Color(0.58f, 0.68f, 0.78f), new Vector2(0f, 94f), new Vector2(180f, 18f));

                var iconGo = NewRect("Icon", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(152f, 152f));
                var icon = iconGo.AddComponent<RawImage>();
                var art = PillarSymbolArt.Icon(sym);
                icon.texture = art != null ? art : PillarSymbolArt.Glyph(sym);
                icon.color = art != null ? Color.white : PillarActivationGlow.CyanWhite;
                icon.raycastTarget = false;
                _icons[i] = icon;

                var nameText = AddText(slot.transform, "Name", KharDunPillarPuzzleData.SymbolName(sym), 18, FontStyle.Bold, IdleNameColor, new Vector2(0f, -96f), new Vector2(190f, 26f));
                var keyText = AddText(slot.transform, "Key", "TECLA  [" + (i + 1) + "]", 12, FontStyle.Bold, IdleKeyColor, new Vector2(0f, -138f), new Vector2(180f, 22f));

                // 6. Dois cometas estelares orbitando o medalhão (com cauda luminosa de 2 pontos cada)
                var orbitLayer = NewRect("OrbitComets", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(200f, 200f));
                var orbitNodes = new RawImage[6];
                var orbitRects = new RectTransform[6];
                for (int o = 0; o < 6; o++)
                {
                    bool isHead = (o % 3 == 0);
                    float sz = isHead ? 28f : (o % 3 == 1 ? 16f : 10f);
                    var oGo = NewRect("Orbit_" + o, orbitLayer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sz, sz));
                    var oImg = oGo.AddComponent<RawImage>();
                    oImg.texture = isHead ? _sStarFlareTex : _sOrbParticleTex;
                    oImg.color = new Color(HoverIceWhite.r, HoverIceWhite.g, HoverIceWhite.b, 0f);
                    oImg.raycastTarget = false;
                    orbitNodes[o] = oImg;
                    orbitRects[o] = (RectTransform)oGo.transform;
                }

                // 7. Brilho estelar na gema diamante do topo do cartão
                var crestGo = NewRect("CrestFlare", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 155f), new Vector2(68f, 68f));
                var crestImg = crestGo.AddComponent<RawImage>();
                crestImg.texture = _sStarFlareTex;
                crestImg.color = new Color(HoverIceWhite.r, HoverIceWhite.g, HoverIceWhite.b, 0f);
                crestImg.raycastTarget = false;

                // 8. Partículas cósmicas ascendentes + explosão estelar ao clicar
                var particlesRoot = NewRect("CosmicParticles", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(256f, 388f));
                var motes = BuildCardMotes(particlesRoot.transform, i);

                // 9. Onda de choque cósmica ao clicar no cartão
                var shockGo = NewRect("ClickShockwave", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(180f, 180f));
                var shockImg = shockGo.AddComponent<RawImage>();
                shockImg.texture = _sRuneRingTex;
                shockImg.color = new Color(HoverIceWhite.r, HoverIceWhite.g, HoverIceWhite.b, 0f);
                shockImg.raycastTarget = false;

                // 10. Hitbox limpa no topo com raycast exclusivo (zero interferência dos efeitos)
                var hitGo = NewRect("Hit", slot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var hitImg = hitGo.AddComponent<Image>();
                hitImg.color = new Color(1f, 1f, 1f, 0f);
                hitImg.raycastTarget = true;

                var btn = hitGo.AddComponent<Button>();
                btn.targetGraphic = hitImg;
                btn.transition = Selectable.Transition.None;
                int idx = i;
                btn.onClick.AddListener(() => Pick(idx));

                var trig = hitGo.AddComponent<EventTrigger>();
                AddTrigger(trig, EventTriggerType.PointerEnter, _ => _selectionState.OnPointerEnter(idx));
                AddTrigger(trig, EventTriggerType.PointerExit, _ => _selectionState.OnPointerExit(idx));
                AddTrigger(trig, EventTriggerType.PointerDown, data =>
                {
                    if (data is PointerEventData ped && ped.button != PointerEventData.InputButton.Left) return;
                    _selectionState.OnPointerDown(idx);
                });
                AddTrigger(trig, EventTriggerType.PointerUp, _ => _selectionState.OnPointerUp(idx));

                _cardRigs[i] = new CardCosmicRig
                {
                    SlotRect = (RectTransform)slot.transform,
                    BasePos = basePos,
                    PedestalFrame = frameGraphic,
                    OuterHalo = outerHalo,
                    RimGlow = hi,
                    SweepBeam = sweepImg,
                    SweepRect = (RectTransform)sweepGo.transform,
                    MedallionAura = auraImg,
                    MedallionAuraRect = (RectTransform)auraGo.transform,
                    MedallionRing = ringImg,
                    MedallionRingRect = (RectTransform)ringGo.transform,
                    Icon = icon,
                    IconRect = (RectTransform)iconGo.transform,
                    ActionTag = actionTag,
                    NameText = nameText,
                    KeyText = keyText,
                    CrestFlare = crestImg,
                    CrestFlareRect = (RectTransform)crestGo.transform,
                    OrbitNodes = orbitNodes,
                    OrbitRects = orbitRects,
                    ClickShockwave = shockImg,
                    ClickShockwaveRect = (RectTransform)shockGo.transform,
                    Motes = motes
                };
            }

            var cancel = NewRect("Cancel", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -246f), new Vector2(360f, 69f));
            var cimg = AddFrame(cancel, ArtCtaButton, new Color(0.10f, 0.14f, 0.21f, 1f));
            cimg.color = new Color(0.86f, 0.90f, 0.96f, 1f);
            AddText(cancel.transform, "Label", "CANCELAR   [Esc]", 17, FontStyle.Bold, new Color(0.88f, 0.94f, 1f), Vector2.zero, new Vector2(310f, 48f));
            var cb = cancel.AddComponent<Button>();
            cb.targetGraphic = cimg;
            cb.onClick.AddListener(Cancel);
        }

        private void BuildTabletModal(Transform parent)
        {
            _tabletRoot = NewRect("TabletInscriptionModal", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = _tabletRoot.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.045f, 0.78f);

            var card = NewRect("Card", _tabletRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1220f, 648f));
            AddFrame(card, ArtTabletBg, new Color(0.03f, 0.055f, 0.095f, 0.98f));

            AddText(card.transform, "Title", "PLACA DA CAVERNA  ·  SÍMBOLOS DOS PILARES", 20, FontStyle.Bold, new Color(0.93f, 0.81f, 0.49f), new Vector2(0f, 250f), new Vector2(1020f, 34f));
            AddText(card.transform, "OrderInstruction", KharDunPillarPuzzleData.TabletOrderInstruction, 32, FontStyle.Bold, new Color(0.71f, 0.94f, 1f), new Vector2(0f, 208f), new Vector2(1020f, 44f));
            AddText(card.transform, "Subtitle", "Ative os 4 pilares da praça exatamente nesta sequência para materializar a Ponte de Cristal:", 16, FontStyle.Normal, new Color(0.64f, 0.75f, 0.85f), new Vector2(0f, 170f), new Vector2(1040f, 26f));

            string[] headerLabels = { "1º · NORDESTE", "2º · SUDESTE", "3º · NOROESTE", "4º · SUDOESTE" };
            string[] compassCodes = { "PILAR NE", "PILAR SE", "PILAR NW", "PILAR SW" };
            string[] stepBadges = { "PASSO I", "PASSO II", "PASSO III", "PASSO IV" };
            var solution = KharDunPillarPuzzleData.Solution;
            var arrowTex = LoadArt(ArtStepArrow);

            for (int i = 0; i < 4; i++)
            {
                var sym = solution[i];
                float x = -420f + i * 280f;
                var slot = NewRect("Step_" + i, card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -16f), new Vector2(224f, 354f));
                AddFrame(slot, ArtPedestalFrame, new Color(0.045f, 0.075f, 0.125f, 1f));

                AddText(slot.transform, "OrderTag", headerLabels[i], 13, FontStyle.Bold, new Color(0.45f, 0.91f, 1f), new Vector2(0f, 114f), new Vector2(190f, 22f));
                AddText(slot.transform, "CompassTag", compassCodes[i], 11, FontStyle.Normal, new Color(0.59f, 0.69f, 0.79f), new Vector2(0f, 94f), new Vector2(180f, 18f));

                var iconGo = NewRect("Icon", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(152f, 152f));
                var icon = iconGo.AddComponent<RawImage>();
                var art = PillarSymbolArt.Icon(sym);
                icon.texture = art != null ? art : PillarSymbolArt.Glyph(sym);
                icon.color = art != null ? Color.white : PillarActivationGlow.CyanWhite;
                icon.raycastTarget = false;

                AddText(slot.transform, "Name", KharDunPillarPuzzleData.SymbolName(sym), 18, FontStyle.Bold, new Color(1f, 0.89f, 0.64f), new Vector2(0f, -96f), new Vector2(190f, 26f));
                AddText(slot.transform, "StepBadge", stepBadges[i], 12, FontStyle.Bold, new Color(0.50f, 0.89f, 1f), new Vector2(0f, -138f), new Vector2(180f, 22f));

                if (i < 3)
                {
                    var arrowGo = NewRect("Arrow_" + i, card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x + 140f, -16f), new Vector2(44f, 44f));
                    if (arrowTex != null)
                    {
                        var aImg = arrowGo.AddComponent<RawImage>();
                        aImg.texture = arrowTex;
                        aImg.color = Color.white;
                        aImg.raycastTarget = false;
                    }
                    else
                    {
                        AddText(arrowGo.transform, "Fallback", ">", 26, FontStyle.Bold, new Color(0.95f, 0.82f, 0.48f), Vector2.zero, new Vector2(40f, 40f));
                    }
                }
            }

            var okBtn = NewRect("CloseTablet", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -246f), new Vector2(390f, 74f));
            var bImg = AddFrame(okBtn, ArtCtaButton, new Color(0.10f, 0.16f, 0.24f, 1f));
            AddText(okBtn.transform, "Label", "ENTENDIDO   [Esc / F]", 18, FontStyle.Bold, new Color(1f, 0.93f, 0.74f), Vector2.zero, new Vector2(330f, 52f));
            var btn = okBtn.AddComponent<Button>();
            btn.targetGraphic = bImg;
            btn.onClick.AddListener(CloseTabletInscription);
        }

        private int _lastDialogueAdvanceFrame = -1;

        private void BuildDialogue(Transform parent)
        {
            // Raiz em tela cheia com CanvasGroup (mesma linguagem cinematográfica do PartyDialogueBoxPanel)
            _dialogueRoot = NewRect("PartnerLine", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _dialogueGroup = _dialogueRoot.AddComponent<CanvasGroup>();

            // Clique em qualquer lugar completa a digitação e depois avança (com trava de frame contra disparo duplo)
            var clickCatcher = PartyUiKit.Solid(_dialogueRoot.transform, "ClickCatcher", new Color(0f, 0f, 0f, 0.001f));
            clickCatcher.raycastTarget = true;
            var catcherBtn = clickCatcher.gameObject.AddComponent<Button>();
            catcherBtn.transition = Selectable.Transition.None;
            catcherBtn.onClick.AddListener(HandleDialogueAdvanceInput);

            // Faixa escura inferior sutil para destacar a caixa acima do HUD de combate
            var bottomShade = PartyUiKit.Solid(_dialogueRoot.transform, "LetterboxBottom", new Color(0f, 0f, 0f, 0.62f));
            PartyUiKit.Place((RectTransform)bottomShade.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 300f));

            // Caixa principal — Tema Global AAA Cósmico-Obsidiana (mesmo padrão da nova barra PartyDialogueBoxPanel)
            _dialogueBox = PartyUiKit.Place(
                PartyUiKit.Rect(_dialogueRoot.transform, "DialogueBox"),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 52f), new Vector2(1180f, 232f));
            _dialogueChrome = GlobalCosmicChatTheme.ApplyToUguiBox(
                _dialogueBox,
                existingBgImage: null,
                accent: GlobalCosmicChatTheme.MentorAccentGold,
                frameInset: -12f,
                framePpuMultiplier: 2.8f,
                compact: false,
                insertBehindChildren: false);

            // Corpo do texto com fonte oficial e suporte a typewriter sem pulo de linha
            _dialogueText = PartyUiKit.Label(_dialogueBox, "Line", "", PartyUiKit.BodyFont, 26,
                GlobalCosmicChatTheme.BodyWhiteText, TextAnchor.MiddleLeft);
            _dialogueText.resizeTextForBestFit = true;
            _dialogueText.resizeTextMinSize = 18;
            _dialogueText.resizeTextMaxSize = 26;
            _dialogueText.lineSpacing = 1.15f;
            PartyUiKit.Stretch((RectTransform)_dialogueText.transform, 256f, 58f, 64f, 48f);
            GlobalCosmicChatTheme.StyleUguiText(_dialogueText, isSpeaker: false, isHint: false, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);

            // Dicas de tecla estilizadas (keycaps pd-frame-keycap iguais ao PartyDialogueBoxPanel)
            var hints = PartyUiKit.Place(
                PartyUiKit.Rect(_dialogueBox, "Hints"),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(440f, 40f));
            var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = false;
            hl.childControlHeight = false;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            PartyUiKit.Keycap(hints, "F", 34f);
            AddDialogueHintLabel(hints, "Avançar");
            PartyUiKit.Keycap(hints, "Clique", 34f);

            // Retrato SEM moldura do Valerius Korr (recorte oficial com alpha + borda inferior suave)
            _dialoguePortraitRoot = PartyUiKit.Place(
                PartyUiKit.Rect(_dialogueBox, "PortraitLeft"),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(118f, 30f), new Vector2(236f, 252f));
            var portraitMask = _dialoguePortraitRoot.gameObject.AddComponent<RectMask2D>();
            portraitMask.softness = new Vector2Int(10, 46);
            var portraitInner = PartyUiKit.Stretch(PartyUiKit.Rect(_dialoguePortraitRoot, "Inner"));
            _dialoguePortraitRaw = portraitInner.gameObject.AddComponent<RawImage>();
            _dialoguePortraitRaw.raycastTarget = false;
            _dialoguePortraitRaw.color = Color.white;
            _dialoguePortraitFallback = PartyUiKit.Label(portraitInner, "Initial", "", PartyUiKit.TitleFont, 72,
                PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_dialoguePortraitFallback.transform);
            RefreshPartnerPortrait();

            // Placa flutuante obsidiana-ouro com o nome do falante na borda superior esquerda (padrão PartyDialogueBoxPanel)
            _dialogueNamePlate = PartyUiKit.Place(
                PartyUiKit.Rect(_dialogueBox, "NamePlate"),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(240f, 0f), new Vector2(380f, 52f));
            GlobalCosmicChatTheme.CreateSlicedLayer(_dialogueNamePlate, "NamePlateShadow", GlobalCosmicChatTheme.DeepShadowSprite, new Color(0f, 0f, 0f, 0.85f), -12f);
            GlobalCosmicChatTheme.CreateSlicedLayer(_dialogueNamePlate, "NamePlateBorder", GlobalCosmicChatTheme.RoundedSprite,
                new Color(GlobalCosmicChatTheme.MentorAccentGold.r, GlobalCosmicChatTheme.MentorAccentGold.g, GlobalCosmicChatTheme.MentorAccentGold.b, 0.90f), -2f);
            GlobalCosmicChatTheme.CreateSlicedLayer(_dialogueNamePlate, "NamePlateBody", GlobalCosmicChatTheme.DeepBlackCssBodySprite, Color.white, 0f);
            _dialogueName = PartyUiKit.Label(_dialogueNamePlate, "Name", KharDunPillarPuzzleData.PartnerName,
                PartyUiKit.TitleFont, 22, GlobalCosmicChatTheme.SpeakerGoldText, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_dialogueName.transform, 24f, 2f, 24f, 2f);
            GlobalCosmicChatTheme.StyleUguiText(_dialogueName, isSpeaker: true);
        }

        private static void AddDialogueHintLabel(Transform parent, string label)
        {
            var t = PartyUiKit.Label(parent, "H", label, PartyUiKit.BodyFont, 15, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            ((RectTransform)t.transform).sizeDelta = new Vector2(12f + label.Length * 9f, 34f);
        }

        private void RefreshPartnerPortrait()
        {
            if (_dialoguePortraitRaw == null) return;
            Texture2D faceTex = CharacterPortraitView.LoadPreferred(PartyDialogueBoxPanel.ValeriusStoryPortraitKey)
                ?? CharacterPortraitView.LoadForDialogueSpeaker(PartyDialogueBoxPanel.ValeriusStoryPortraitKey, KharDunPillarPuzzleData.PartnerName, fallbackToHero: false)
                ?? Resources.Load<Texture2D>(CharacterPortraitCatalog.ResourcePathForPortraitId(CharacterPortraitCatalog.ValeriusPortraitId))
                ?? LoadArt(ArtPartnerPortrait);
            CharacterPortraitView.ApplyUnstretched(_dialoguePortraitRaw, faceTex);
            _dialoguePortraitRaw.color = faceTex != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            if (_dialoguePortraitFallback != null)
                _dialoguePortraitFallback.text = faceTex != null ? "" : "V";
        }

        public void Open(int pillarIndex, int currentSymbol, int wrongAttempts, Action<CavernPillarSymbol> onChoose, Action onCancel)
        {
            EnsureBuilt();
            UguiEventSystemBootstrap.Ensure();
            if (_tabletRoot != null) _tabletRoot.SetActive(false);
            _onChoose = onChoose;
            _onCancel = onCancel;
            string[] names = { "1º Nordeste (NE)", "2º Sudeste (SE)", "3º Noroeste (NW)", "4º Sudoeste (SW)" };
            _title.text = "PILAR DO ENIGMA · " + (pillarIndex >= 0 && pillarIndex < 4 ? names[pillarIndex] : "");
            _attempts.text = wrongAttempts > 0
                ? $"Combinações erradas: {wrongAttempts}/{KharDunPillarPuzzleData.AttemptsBeforePartnerSolves}"
                : "Escolha o símbolo deste pilar. Ative os 4 na ordem para desbloquear o caminho.";
            _selectionState.Reset(currentSymbol);
            _vfxClock = 0f;
            ApplyAllCardVisuals();
            _openedAt = Time.unscaledTime;
            _modalRoot.SetActive(true);
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiOpenModal, 0.7f);
        }

        public void OpenTabletInscription(Action onClosed = null)
        {
            EnsureBuilt();
            UguiEventSystemBootstrap.Ensure();
            if (_modalRoot != null) _modalRoot.SetActive(false);
            _onTabletClose = onClosed;
            _tabletOpenedAt = Time.unscaledTime;
            _tabletRoot.SetActive(true);
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiOpenModal, 0.7f);
        }

        public void CloseTabletInscription()
        {
            if (_tabletRoot != null) _tabletRoot.SetActive(false);
            var cb = _onTabletClose;
            _onTabletClose = null;
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.65f);
            cb?.Invoke();
        }

        public void Close()
        {
            _selectionState.Reset(-1);
            ApplyAllCardVisuals();
            if (_modalRoot != null) _modalRoot.SetActive(false);
            if (_tabletRoot != null) _tabletRoot.SetActive(false);
            if (_dialogueRoot != null && _dialogueRoot.activeSelf)
            {
                _dialogueRoot.SetActive(false);
                if (Application.isPlaying) VoiceLineService.Instance?.Stop();
            }
            _onChoose = null;
            _onCancel = null;
            _onTabletClose = null;
            _onDialogueDone = null;
        }

        /// <summary>Helpers públicos para validação em EditMode e capturas determinísticas.</summary>
        public void SimulateCardHoverEnter(int idx)
        {
            EnsureBuilt();
            _selectionState.OnPointerEnter(idx);
        }

        public void SimulateCardHoverExit(int idx)
        {
            EnsureBuilt();
            _selectionState.OnPointerExit(idx);
        }

        public void SimulateCardClick(int idx)
        {
            Pick(idx);
        }

        private void Pick(int idx)
        {
            if (_modalRoot == null || !_modalRoot.activeSelf) return;
            if (idx < 0 || idx >= PillarCardSelectionState.CardCount) return;

            if (Application.isPlaying)
            {
                if (!_selectionState.TryBeginConfirm(idx)) return;
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiClick, 0.85f);
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.MagicCast, 0.38f);
                ApplyAllCardVisuals();
                return;
            }

            CompletePick(idx);
        }

        private void CompletePick(int idx)
        {
            var cb = _onChoose;
            Close();
            if (!Application.isPlaying)
                GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiClick, 0.8f);
            cb?.Invoke((CavernPillarSymbol)idx);
        }

        private void Cancel()
        {
            if (!IsOpen || _selectionState.IsConfirming) return;
            var cb = _onCancel;
            Close();
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.UiCloseModal, 0.7f);
            cb?.Invoke();
        }

        public void ShowPartnerLine(string line, float seconds, Action onDone)
        {
            EnsureBuilt();
            UguiEventSystemBootstrap.Ensure();
            RefreshPartnerPortrait();
            _dialogueFullText = "“" + (line ?? "") + "”";
            _dialogueTimer = Mathf.Max(0.4f, seconds);
            _dialogueOpenedAt = Time.unscaledTime;
            _onDialogueDone = onDone;
            _dialogueRoot.SetActive(true);

            if (Application.isPlaying)
            {
                _dialogueFade = 0f;
                if (_dialogueGroup != null) _dialogueGroup.alpha = 0f;
                _dialogueVisibleChars = 0f;
                _dialogueText.text = "<color=#00000000>" + _dialogueFullText + "</color>";
                string charId = VoiceLineService.ResolveCharacterId(
                    KharDunPillarPuzzleData.PartnerName,
                    PartyDialogueBoxPanel.ValeriusStoryPortraitKey,
                    heroIsFemale: false);
                VoiceLineService.EnsureGlobal()?.PlayLine(charId, line ?? "", null);
            }
            else
            {
                // EditMode / capturas em batch: visível e completo no mesmo frame sem depender de Update()
                _dialogueFade = 1f;
                if (_dialogueGroup != null) _dialogueGroup.alpha = 1f;
                _dialogueVisibleChars = _dialogueFullText.Length;
                _dialogueText.text = _dialogueFullText;
            }
        }

        /// <summary>Avança o typewriter em EditMode/testes ou em runtime.</summary>
        public void TickDialogueVisuals(float dt)
        {
            if (!IsDialogueShowing) return;
            if (_dialogueFade < 1f)
            {
                _dialogueFade = Mathf.Min(1f, _dialogueFade + dt / 0.18f);
                if (_dialogueGroup != null) _dialogueGroup.alpha = _dialogueFade;
            }
            _dialogueChrome?.TickPulse(Time.unscaledTime, _dialogueFade);
            if (_dialogueVisibleChars < _dialogueFullText.Length)
            {
                _dialogueVisibleChars = Mathf.Min(_dialogueFullText.Length, _dialogueVisibleChars + dt * DialogueCharsPerSecond);
                int n = Mathf.FloorToInt(_dialogueVisibleChars);
                _dialogueText.text = n >= _dialogueFullText.Length
                    ? _dialogueFullText
                    : _dialogueFullText.Substring(0, n) + "<color=#00000000>" + _dialogueFullText.Substring(n) + "</color>";
            }
        }

        /// <summary>Avança animações de luz cósmica, partículas e confirmação dos cartões (runtime e EditMode).</summary>
        public void TickModalVisuals(float dt)
        {
            if (_modalRoot == null || !_modalRoot.activeSelf) return;

            // Trava extra anti-hover-preso: se o ponteiro saiu do cartão sem disparar PointerExit (ex.: foco perdido / janela), limpa na hora.
            if (Application.isPlaying && !_selectionState.IsConfirming && _selectionState.HoveredIndex >= 0 && Mouse.current != null)
            {
                int hovered = _selectionState.HoveredIndex;
                var rig = _cardRigs[hovered];
                if (rig != null && rig.SlotRect != null)
                {
                    Camera uiCam = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
                    Vector2 pointerPos = Mouse.current.position.ReadValue();
                    if (!RectTransformUtility.RectangleContainsScreenPoint(rig.SlotRect, pointerPos, uiCam))
                        _selectionState.ClearHoverIfOutside(hovered);
                }
            }

            _vfxClock += Mathf.Max(0f, dt);
            bool finishedConfirm = _selectionState.Tick(dt, out int completedIdx);
            ApplyAllCardVisuals();
            if (finishedConfirm && completedIdx >= 0)
                CompletePick(completedIdx);
        }

        private void ApplyAllCardVisuals()
        {
            if (_cardRigs[0] == null) return;

            bool anyHovered = _selectionState.HoveredIndex >= 0 || _selectionState.IsConfirming;
            for (int i = 0; i < PillarCardSelectionState.CardCount; i++)
            {
                var rig = _cardRigs[i];
                if (rig == null) continue;

                float hover = _selectionState.GetHoverIntensity(i);
                float press = _selectionState.GetPressIntensity(i);
                bool isActive = _selectionState.IsCurrentActiveSymbol(i);
                bool isConfirmingThis = _selectionState.IsConfirming && _selectionState.ConfirmingIndex == i;
                float confirmT = isConfirmingThis ? _selectionState.ConfirmProgress : 0f;
                float confirmFlash = isConfirmingThis ? Mathf.Sin(confirmT * Mathf.PI) : 0f;
                float activeBase = isActive ? 1f : 0f;

                float pulse = 0.5f + 0.5f * Mathf.Sin(_vfxClock * 3.4f + i * 1.15f);
                float fastShimmer = 0.5f + 0.5f * Mathf.Sin(_vfxClock * 7.2f + i * 2.1f);

                // Paleta: ciano-estelar / branco-gelo no hover; ouro celestial discreto no símbolo já gravado no pilar; branco-ouro no clique.
                Color baseTint = Color.Lerp(isActive ? ActiveGold : HoverCyan, HoverCyan, hover);
                Color brightTint = Color.Lerp(baseTint, HoverIceWhite, 0.35f * hover + 0.65f * confirmFlash);

                // 1. Elevação suave e escala tátil do cartão
                float hoverEase = SmoothStep01(hover);
                float scale = 1f + 0.048f * hoverEase - 0.028f * press + 0.036f * confirmFlash;
                if (rig.SlotRect != null)
                {
                    rig.SlotRect.localScale = new Vector3(scale, scale, 1f);
                    rig.SlotRect.anchoredPosition = rig.BasePos + new Vector2(0f, CardHoverLiftPx * hoverEase - 2.5f * press + 4f * confirmFlash);
                }

                // Foco sutil: escurece levemente os cartões não focados quando outro cartão está em hover
                if (rig.PedestalFrame != null)
                {
                    float dimFactor = (anyHovered && hover < 0.01f && !isActive) ? 0.84f : 1f;
                    float boost = Mathf.Lerp(dimFactor, 1.0f, hoverEase);
                    rig.PedestalFrame.color = new Color(boost, boost, boost, 1f);
                }

                // 2. Halo cósmico externo (atrás da moldura)
                if (rig.OuterHalo != null)
                {
                    float haloAlpha = hoverEase * (0.76f + 0.16f * pulse) + (1f - hoverEase) * activeBase * (0.34f + 0.08f * pulse) + 0.30f * confirmFlash;
                    Color haloCol = Color.Lerp(isActive ? ActiveGold : HoverViolet, HoverCyan, 0.72f * hoverEase + 0.25f * pulse);
                    haloCol = Color.Lerp(haloCol, HoverIceWhite, 0.55f * confirmFlash);
                    haloCol.a = Mathf.Clamp01(haloAlpha);
                    rig.OuterHalo.color = haloCol;
                }

                // 3. Borda luminosa cósmica oca (HoverGlow) — ZERADA (0f) quando inativo!
                if (rig.RimGlow != null)
                {
                    float rimAlpha = hoverEase * (0.82f + 0.16f * pulse) + (1f - hoverEase) * activeBase * (0.42f + 0.08f * pulse) + 0.25f * confirmFlash;
                    Color rimCol = brightTint;
                    rimCol.a = Mathf.Clamp01(rimAlpha);
                    rig.RimGlow.color = rimCol;
                }

                // 4. Feixe diagonal holográfico dentro do cartão (somente no hover/confirmação)
                if (rig.SweepBeam != null && rig.SweepRect != null)
                {
                    float sweepStrength = Mathf.Max(hoverEase, confirmFlash);
                    if (sweepStrength > 0.005f)
                    {
                        float cycle = Mathf.Repeat(_vfxClock * 0.62f + i * 0.23f, 1.35f);
                        float u = Mathf.Clamp01(cycle);
                        float sweepEnv = Mathf.Sin(u * Mathf.PI);
                        float pos = Mathf.Lerp(-235f, 235f, u);
                        rig.SweepRect.anchoredPosition = new Vector2(pos * 0.65f, pos);
                        rig.SweepBeam.color = new Color(HoverIceWhite.r, HoverIceWhite.g, HoverIceWhite.b, 0.28f * sweepStrength * sweepEnv + 0.35f * confirmFlash);
                    }
                    else
                    {
                        rig.SweepBeam.color = new Color(1f, 1f, 1f, 0f);
                    }
                }

                // 5. Aura nebulosa radial + anel rúnico giratório atrás do medalhão
                if (rig.MedallionAura != null && rig.MedallionAuraRect != null)
                {
                    float auraAlpha = hoverEase * (0.64f + 0.18f * pulse) + (1f - hoverEase) * activeBase * (0.30f + 0.08f * pulse) + 0.42f * confirmFlash;
                    Color auraCol = Color.Lerp(baseTint, HoverViolet, 0.24f * (1f - pulse) * hoverEase);
                    auraCol = Color.Lerp(auraCol, HoverIceWhite, 0.55f * confirmFlash);
                    auraCol.a = Mathf.Clamp01(auraAlpha);
                    rig.MedallionAura.color = auraCol;
                    float auraScale = 0.88f + 0.16f * hoverEase + 0.04f * pulse * hoverEase + 0.26f * confirmFlash;
                    rig.MedallionAuraRect.localScale = new Vector3(auraScale, auraScale, 1f);
                }

                if (rig.MedallionRing != null && rig.MedallionRingRect != null)
                {
                    float ringAlpha = hoverEase * (0.78f + 0.18f * fastShimmer) + (1f - hoverEase) * activeBase * (0.38f + 0.08f * pulse) + 0.25f * confirmFlash;
                    Color ringCol = Color.Lerp(baseTint, HoverIceWhite, 0.30f * fastShimmer + 0.55f * confirmFlash);
                    ringCol.a = Mathf.Clamp01(ringAlpha);
                    rig.MedallionRing.color = ringCol;
                    float ringSpeed = hoverEase > 0.05f ? 46f : 16f;
                    float ringAngle = (_vfxClock * ringSpeed + i * 55f) % 360f;
                    rig.MedallionRingRect.localRotation = Quaternion.Euler(0f, 0f, -ringAngle);
                    float ringScale = 0.94f + 0.08f * hoverEase + 0.10f * confirmFlash;
                    rig.MedallionRingRect.localScale = new Vector3(ringScale, ringScale, 1f);
                }

                // 6. Medalhão central (escala e brilho suave)
                if (rig.IconRect != null)
                {
                    float iconScale = 1f + 0.075f * hoverEase - 0.03f * press + 0.12f * confirmFlash;
                    rig.IconRect.localScale = new Vector3(iconScale, iconScale, 1f);
                }

                // 7. Tipografia reativa (sem emojis Unicode)
                if (rig.ActionTag != null)
                {
                    if (isConfirmingThis)
                    {
                        rig.ActionTag.text = "ATIVANDO";
                        rig.ActionTag.color = HoverIceWhite;
                    }
                    else if (hoverEase > 0.35f)
                    {
                        rig.ActionTag.text = "ATIVAR";
                        rig.ActionTag.color = Color.Lerp(HoverIceWhite, ActiveGold, 0.45f * pulse);
                    }
                    else if (isActive)
                    {
                        rig.ActionTag.text = "ATIVO";
                        rig.ActionTag.color = ActiveGold;
                    }
                    else
                    {
                        rig.ActionTag.text = "ESCOLHER";
                        rig.ActionTag.color = IdleActionColor;
                    }
                }
                if (rig.NameText != null)
                    rig.NameText.color = Color.Lerp(IdleNameColor, HoverIceWhite, 0.45f * hoverEase + 0.55f * confirmFlash);
                if (rig.KeyText != null)
                    rig.KeyText.color = Color.Lerp(isActive ? ActiveGold : IdleKeyColor, HoverIceWhite, 0.65f * hoverEase + 0.35f * confirmFlash);

                // 8. Cometas estelares orbitando o medalhão
                if (rig.OrbitNodes != null && rig.OrbitRects != null)
                {
                    float orbitVis = Mathf.Max(hoverEase, activeBase * 0.48f);
                    float baseAng = _vfxClock * (hoverEase > 0.05f ? 2.35f : 0.95f) + i * 1.4f;
                    float radius = 78f + 5f * hoverEase + 14f * confirmT;
                    for (int c = 0; c < 2; c++)
                    {
                        float cometAng = baseAng + c * Mathf.PI;
                        for (int t = 0; t < 3; t++)
                        {
                            int nIdx = c * 3 + t;
                            var img = rig.OrbitNodes[nIdx];
                            var rt = rig.OrbitRects[nIdx];
                            if (img == null || rt == null) continue;
                            if (orbitVis <= 0.005f && confirmFlash <= 0.005f)
                            {
                                img.color = new Color(1f, 1f, 1f, 0f);
                                continue;
                            }
                            float lag = t * 0.16f;
                            float a = cometAng - lag;
                            rt.anchoredPosition = new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
                            if (t == 0)
                                rt.localRotation = Quaternion.Euler(0f, 0f, _vfxClock * 90f * (c == 0 ? 1f : -1f));
                            float trailFalloff = t == 0 ? 1f : (t == 1 ? 0.58f : 0.30f);
                            float tw = 0.78f + 0.22f * Mathf.Sin(_vfxClock * 9.5f + nIdx * 1.7f);
                            Color cCol = t == 0 ? HoverIceWhite : Color.Lerp(baseTint, HoverCyan, 0.5f);
                            cCol.a = Mathf.Clamp01((orbitVis * trailFalloff * tw) + 0.45f * confirmFlash * trailFalloff);
                            img.color = cCol;
                        }
                    }
                }

                // 9. Estrela de luz na gema diamante do topo da moldura
                if (rig.CrestFlare != null && rig.CrestFlareRect != null)
                {
                    float crestVis = hoverEase * (0.85f + 0.15f * fastShimmer) + (1f - hoverEase) * activeBase * 0.42f + 0.35f * confirmFlash;
                    Color crestCol = Color.Lerp(baseTint, HoverIceWhite, 0.65f);
                    crestCol.a = Mathf.Clamp01(crestVis);
                    rig.CrestFlare.color = crestCol;
                    float cs = 0.68f + 0.42f * hoverEase + 0.14f * fastShimmer * hoverEase + 0.45f * confirmFlash;
                    rig.CrestFlareRect.localScale = new Vector3(cs, cs, 1f);
                    rig.CrestFlareRect.localRotation = Quaternion.Euler(0f, 0f, _vfxClock * 24f + i * 35f);
                }

                // 10. Partículas cósmicas ascendentes (ou explosão radial no clique)
                if (rig.Motes != null)
                {
                    float moteVis = Mathf.Max(hoverEase, isConfirmingThis ? 1f : 0f);
                    for (int m = 0; m < rig.Motes.Length; m++)
                    {
                        ref CosmicMote mote = ref rig.Motes[m];
                        if (mote.Graphic == null || mote.Rect == null) continue;
                        if (moteVis <= 0.005f)
                        {
                            mote.Graphic.color = new Color(mote.Tint.r, mote.Tint.g, mote.Tint.b, 0f);
                            continue;
                        }

                        if (isConfirmingThis)
                        {
                            float radial = Mathf.Lerp(26f, 155f, 1f - (1f - confirmT) * (1f - confirmT)) * mote.BurstSpeed;
                            mote.Rect.anchoredPosition = new Vector2(
                                Mathf.Cos(mote.BurstAngle) * radial,
                                4f + Mathf.Sin(mote.BurstAngle) * radial);
                            float s = mote.BaseSize * (1.35f - 0.65f * confirmT);
                            mote.Rect.sizeDelta = new Vector2(s, s);
                            if (mote.IsStar)
                                mote.Rect.localRotation = Quaternion.Euler(0f, 0f, confirmT * 180f + m * 27f);
                            Color bCol = Color.Lerp(mote.Tint, HoverIceWhite, 0.55f * (1f - confirmT));
                            bCol.a = Mathf.Clamp01((1f - confirmT) * 1.15f);
                            mote.Graphic.color = bCol;
                        }
                        else
                        {
                            float life = Mathf.Repeat(_vfxClock * mote.Speed + mote.Phase, 1f);
                            float y = Mathf.Lerp(-166f, 174f, life);
                            float x = mote.BaseX + Mathf.Sin(_vfxClock * mote.SwayFreq + mote.Phase * 6.28318f) * mote.SwayAmp;
                            mote.Rect.anchoredPosition = new Vector2(x, y);
                            float env = Mathf.Sin(life * Mathf.PI);
                            float twinkle = 0.65f + 0.35f * Mathf.Sin(_vfxClock * (6f + mote.SwayFreq) + m * 2.3f);
                            float s = mote.BaseSize * (0.65f + 0.55f * env);
                            mote.Rect.sizeDelta = new Vector2(s, s);
                            if (mote.IsStar)
                                mote.Rect.localRotation = Quaternion.Euler(0f, 0f, _vfxClock * 38f + m * 31f);
                            Color mCol = mote.Tint;
                            mCol.a = Mathf.Clamp01(hoverEase * env * twinkle * 0.96f);
                            mote.Graphic.color = mCol;
                        }
                    }
                }

                // 11. Onda de choque cósmica expansiva no clique
                if (rig.ClickShockwave != null && rig.ClickShockwaveRect != null)
                {
                    if (isConfirmingThis)
                    {
                        float easeOut = 1f - (1f - confirmT) * (1f - confirmT);
                        float shockScale = Mathf.Lerp(0.65f, 2.25f, easeOut);
                        rig.ClickShockwaveRect.localScale = new Vector3(shockScale, shockScale, 1f);
                        rig.ClickShockwaveRect.localRotation = Quaternion.Euler(0f, 0f, confirmT * 95f);
                        Color sCol = Color.Lerp(HoverIceWhite, ActiveGold, confirmT * 0.45f);
                        sCol.a = Mathf.Clamp01((1f - confirmT) * 1.1f);
                        rig.ClickShockwave.color = sCol;
                    }
                    else
                    {
                        rig.ClickShockwave.color = new Color(1f, 1f, 1f, 0f);
                    }
                }
            }
        }

        private void HandleDialogueAdvanceInput()
        {
            if (!IsDialogueShowing) return;
            if (Time.frameCount == _lastDialogueAdvanceFrame) return;
            if (Application.isPlaying && Time.unscaledTime - _dialogueOpenedAt < 0.22f) return;
            _lastDialogueAdvanceFrame = Time.frameCount;

            if (IsDialogueTyping)
            {
                _dialogueVisibleChars = _dialogueFullText.Length;
                _dialogueText.text = _dialogueFullText;
                return;
            }
            FinishPartnerDialogue();
        }

        private void FinishPartnerDialogue()
        {
            if (!IsDialogueShowing) return;
            _dialogueRoot.SetActive(false);
            if (Application.isPlaying) VoiceLineService.Instance?.Stop();
            var cb = _onDialogueDone;
            _onDialogueDone = null;
            cb?.Invoke();
        }

        private void OnDisable()
        {
            if (Application.isPlaying && IsDialogueShowing)
                VoiceLineService.Instance?.Stop();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (_tabletRoot != null && _tabletRoot.activeSelf)
            {
                if (Time.unscaledTime - _tabletOpenedAt > 0.16f)
                {
                    bool close = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                                 || (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame);
                    if (close) CloseTabletInscription();
                }
                return;
            }
            if (_modalRoot != null && _modalRoot.activeSelf)
            {
                TickModalVisuals(Time.unscaledDeltaTime);

                if (_modalRoot.activeSelf && !_selectionState.IsConfirming)
                {
                    // Não usa UIInputBlocker.AreGameplayKeysBlocked puro aqui: em Khar-Dûn o próprio PillarPuzzle
                    // ativa khardun-scene-modals via MenuWorldRules.PillarPuzzle, o que bloquearia suas próprias teclas 1..4/ESC.
                    bool blockedByHigherModalOrText =
                        PlanetDiscover.Presentation.Input.GameInputBindings.IsListening
                        || PlanetDiscover.Presentation.Input.GameInputBindings.IsTextInputFocused()
                        || PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor("split-character-item-context-menu")
                        || Item3DFullInspectorModal.IsAnyOpen
                        || PotionActivationAlertModal.IsAnyOpen
                        || Time.frameCount <= PotionActivationAlertModal.LastDismissedFrame
                        || ClanManagementModalPanel.IsAnyOpen
                        || DeathRewindNoticeDriver.ConsumesCancelNow
                        || PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor(SpaceDeathModalOverlay.InputGateOwner)
                        || PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor(CosmicMapPathMinigameOverlay.ModalOwnerKey)
                        || PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpenFor("GlobalOnlineChatInput")
                        || HudShortcutsMenu.IsAnyBlockingInput;
                    if (!blockedByHigherModalOrText)
                    {
                        if (kb != null && Time.unscaledTime - _openedAt > 0.1f)
                        {
                            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick(0);
                            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick(1);
                            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Pick(2);
                            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Pick(3);
                            else if (kb.escapeKey.wasPressedThisFrame) Cancel();
                        }
                        var ms = Mouse.current;
                        if (ms != null && ms.rightButton.wasPressedThisFrame) Cancel();
                    }
                }
            }
            if (IsDialogueShowing)
            {
                float dt = Time.unscaledDeltaTime;
                TickDialogueVisuals(dt);
                _dialogueTimer -= dt;
                bool advanceKey = kb != null && (kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame);
                if (advanceKey)
                    HandleDialogueAdvanceInput();
                else if (_dialogueTimer <= 0f)
                    FinishPartnerDialogue();
            }
        }

        // ===== VFX procedurais AAA (partículas + luz cósmica) =====
        private static CosmicMote[] BuildCardMotes(Transform parent, int cardIdx)
        {
            var motes = new CosmicMote[ParticlesPerCard];
            Color[] palette =
            {
                HoverIceWhite,
                HoverCyan,
                new Color(0.55f, 0.88f, 1.00f, 1f),
                ActiveGold,
                HoverViolet
            };

            for (int m = 0; m < ParticlesPerCard; m++)
            {
                int seed = cardIdx * 97 + m * 31 + 13;
                float r0 = Hash01(seed);
                float r1 = Hash01(seed + 7);
                float r2 = Hash01(seed + 19);
                float r3 = Hash01(seed + 41);

                bool isStar = (m % 2 == 0);
                // Distribui faíscas pelas laterais, coroa superior e órbita externa sem cobrir a leitura do texto
                float edgeSide = (m % 3 == 0) ? -1f : (m % 3 == 1 ? 1f : (r0 < 0.5f ? -1f : 1f));
                float baseX = (m % 4 == 3)
                    ? Mathf.Lerp(-92f, 92f, r0)
                    : edgeSide * Mathf.Lerp(84f, 126f, r0);

                float baseSize = isStar ? Mathf.Lerp(20f, 34f, r1) : Mathf.Lerp(11f, 20f, r1);
                var go = NewRect("Mote_" + m, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(baseSize, baseSize));
                var img = go.AddComponent<RawImage>();
                img.texture = isStar ? _sStarFlareTex : _sOrbParticleTex;
                Color tint = palette[(m + cardIdx) % palette.Length];
                img.color = new Color(tint.r, tint.g, tint.b, 0f);
                img.raycastTarget = false;

                motes[m] = new CosmicMote
                {
                    Graphic = img,
                    Rect = (RectTransform)go.transform,
                    Phase = (m / (float)ParticlesPerCard) + r2 * 0.08f,
                    Speed = Mathf.Lerp(0.24f, 0.48f, r3),
                    BaseX = baseX,
                    SwayAmp = Mathf.Lerp(8f, 18f, r2),
                    SwayFreq = Mathf.Lerp(1.8f, 3.6f, r1),
                    BaseSize = baseSize,
                    BurstAngle = (m / (float)ParticlesPerCard) * Mathf.PI * 2f + r0 * 0.35f,
                    BurstSpeed = Mathf.Lerp(0.82f, 1.30f, r1),
                    Tint = tint,
                    IsStar = isStar
                };
            }
            return motes;
        }

        private static float Hash01(int n)
        {
            uint x = (uint)n * 747796405u + 2891336453u;
            x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0x00FFFFFFu) / 16777215f;
        }

        private static float SmoothStep01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static void EnsureCosmicVfxAssets()
        {
            if (_sOuterBloomTex == null) _sOuterBloomTex = BuildOuterBloomTexture();
            if (_sCosmicRimSprite == null) _sCosmicRimSprite = BuildCosmicRimSprite();
            if (_sRadialGlowTex == null) _sRadialGlowTex = BuildRadialGlowTexture();
            if (_sRuneRingTex == null) _sRuneRingTex = BuildRuneRingTexture();
            if (_sStarFlareTex == null) _sStarFlareTex = BuildStarFlareTexture();
            if (_sOrbParticleTex == null) _sOrbParticleTex = BuildOrbParticleTexture();
            if (_sSweepBeamTex == null) _sSweepBeamTex = BuildSweepBeamTexture();
        }

        private static Texture2D CreateUiTex(int w, int h, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            return tex;
        }

        /// <summary>Halo externo volumétrico atrás da moldura com brilho extra na gema superior.</summary>
        private static Texture2D BuildOuterBloomTexture()
        {
            const int w = 128, h = 192;
            var tex = CreateUiTex(w, h, "PillarCosmicOuterBloom");
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float cy = (v - 0.485f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float cx = (u - 0.5f) * 2f;

                    float dx = Mathf.Max(0f, Mathf.Abs(cx) - 0.64f);
                    float dy = Mathf.Max(0f, Mathf.Abs(cy) - 0.72f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edgeFade = Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(cx), Mathf.Abs((v - 0.5f) * 2f)));
                    edgeFade = SmoothStep01(edgeFade * 3.8f);

                    float coreGlow = Mathf.Exp(-d * 9.0f);
                    float nebulaVeil = 0.55f * Mathf.Exp(-d * 3.8f);

                    // Destaque radiante ao redor da gema diamante do topo
                    float gx = (u - 0.5f) / 0.25f;
                    float gy = (v - 0.88f) / 0.14f;
                    float topGem = 0.68f * Mathf.Exp(-(gx * gx + gy * gy) * 2.5f);

                    float alpha = Mathf.Clamp01((coreGlow * 0.70f + nebulaVeil * 0.48f + topGem) * edgeFade);
                    float hot = Mathf.Clamp01(coreGlow * 0.65f + topGem);
                    px[y * w + x] = new Color(
                        Mathf.Lerp(0.42f, 1.00f, hot),
                        Mathf.Lerp(0.84f, 1.00f, hot),
                        1.00f,
                        alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>
        /// Moldura luminosa cósmica OCA (centro 100% transparente) acompanhando exatamente o contorno chanfrado
        /// da arte frame_tablet_pillar_pedestal.png, os condutos rúnicos laterais e a gema diamante do topo.
        /// </summary>
        private static Sprite BuildCosmicRimSprite()
        {
            const int w = 256, h = 384;
            var tex = CreateUiTex(w, h, "PillarCosmicRimFrame");
            var px = new Color[w * h];

            // Geometria exata do contorno metálico do pedestal (em coordenadas normalizadas u,v)
            const float halfW = 0.458f;   // bordas laterais ~ u=0.042 e u=0.958
            const float midY = 0.476f;    // centro vertical do corpo retangular chanfrado
            const float halfH = 0.448f;   // base ~ v=0.028, topo metálico ~ v=0.924 (abaixo do pico da gema)
            const float aspect = (float)w / h;
            const float chamferCut = 0.088f;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float ay = Mathf.Abs(v - midY);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float ax = Mathf.Abs(u - 0.5f);

                    // Distância assinada (em escala vertical) para o octógono chanfrado do pedestal
                    float dx = (ax - halfW) * aspect;
                    float dy = ay - halfH;
                    float boxSdf = Mathf.Max(dx, dy);
                    float cornerSdf = ((ax - halfW) * aspect + (ay - halfH) + chamferCut) * 0.70710678f;
                    float sdf = Mathf.Max(boxSdf, cornerSdf);

                    // Filamento principal bem sobre o filete dourado (sdf == 0)
                    float rimLine = Mathf.Exp(-(sdf * sdf) / (0.0085f * 0.0085f));
                    float rimBloom = 0.50f * Mathf.Exp(-(sdf * sdf) / (0.028f * 0.028f));

                    // Zera rigorosamente o interior para nunca cobrir a arte obsidiana com retângulo chapado
                    float interiorCut = SmoothStep01((sdf + 0.055f) / 0.032f);

                    // Condutos rúnicos laterais (faixa vertical de energia ciano da moldura)
                    float sideDist = Mathf.Abs(ax - (halfW - 0.008f));
                    float sideBand = SmoothStep01(1f - Mathf.Abs(v - 0.48f) / 0.28f);
                    float sideConduit = 0.72f * sideBand * Mathf.Exp(-(sideDist * sideDist) / (0.018f * 0.018f));

                    // Gema diamante no topo (u=0.5, v=0.938)
                    float tx = (u - 0.5f) / 0.11f;
                    float ty = (v - 0.938f) / 0.068f;
                    float topCrystal = 0.95f * Mathf.Exp(-(tx * tx + ty * ty) * 2.4f);

                    // Filamento luminoso inferior (abaixo do TECLA [n])
                    float bx = (u - 0.5f) / 0.30f;
                    float by = (v - 0.038f) / 0.018f;
                    float bottomGleam = 0.55f * Mathf.Exp(-(bx * bx * 0.9f + by * by * 3.0f));

                    // Borda externa suave para evitar recorte duro na beirada da textura
                    float outerFade = SmoothStep01((0.5f - Mathf.Max(ax, Mathf.Abs(v - 0.5f))) / 0.025f);

                    float energy = ((rimLine + rimBloom) * interiorCut + sideConduit + topCrystal + bottomGleam) * outerFade;
                    float alpha = Mathf.Clamp01(energy);
                    float hot = Mathf.Clamp01(rimLine * interiorCut + topCrystal * 0.85f);
                    px[y * w + x] = new Color(
                        Mathf.Lerp(0.42f, 1.00f, hot),
                        Mathf.Lerp(0.90f, 1.00f, hot),
                        1.00f,
                        alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Aura nebulosa radial suave atrás do medalhão do símbolo.</summary>
        private static Texture2D BuildRadialGlowTexture()
        {
            const int sz = 128;
            var tex = CreateUiTex(sz, sz, "PillarCosmicRadialAura");
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float fade = SmoothStep01(1f - r);
                    float core = Mathf.Exp(-r * r * 5.2f);
                    float corona = 0.62f * Mathf.Exp(-((r - 0.54f) * (r - 0.54f)) / (0.18f * 0.18f));
                    float alpha = Mathf.Clamp01((core * 0.82f + corona * 0.65f) * fade);
                    float hot = Mathf.Clamp01(core * 0.8f + corona * 0.4f);
                    px[y * sz + x] = new Color(
                        Mathf.Lerp(0.45f, 1.00f, hot),
                        Mathf.Lerp(0.88f, 1.00f, hot),
                        1.00f,
                        alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Anel energético cósmico duplo giratório com 4 nodos estelares cardeais e arcos astrais.</summary>
        private static Texture2D BuildRuneRingTexture()
        {
            const int sz = 192;
            var tex = CreateUiTex(sz, sz, "PillarCosmicRuneRing");
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);
                    float outerFade = SmoothStep01((1f - r) / 0.08f);

                    // Anel principal luminoso (r = 0.78)
                    float d1 = r - 0.78f;
                    float mainRing = Mathf.Exp(-(d1 * d1) / (0.014f * 0.014f));
                    float mainGlow = 0.45f * Mathf.Exp(-(d1 * d1) / (0.055f * 0.055f));

                    // Arcos astrais externos segmentados (r = 0.88)
                    float d2 = r - 0.88f;
                    float arcMask = SmoothStep01((Mathf.Sin(ang * 4f) + 0.35f) * 2.4f);
                    float outerArc = 0.72f * arcMask * Mathf.Exp(-(d2 * d2) / (0.011f * 0.011f));

                    // 4 nodos diamante nos pontos cardeais do anel principal
                    float nodeGlow = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        float ka = k * Mathf.PI * 0.5f;
                        float gx = nx - Mathf.Cos(ka) * 0.78f;
                        float gy = ny - Mathf.Sin(ka) * 0.78f;
                        float manhattan = Mathf.Abs(gx) + Mathf.Abs(gy);
                        nodeGlow = Mathf.Max(nodeGlow, Mathf.Exp(-(manhattan * manhattan) / (0.065f * 0.065f)));
                    }

                    float alpha = Mathf.Clamp01((mainRing + mainGlow + outerArc + nodeGlow * 0.95f) * outerFade);
                    float hot = Mathf.Clamp01(mainRing + nodeGlow);
                    px[y * sz + x] = new Color(
                        Mathf.Lerp(0.50f, 1.00f, hot),
                        Mathf.Lerp(0.92f, 1.00f, hot),
                        1.00f,
                        alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Estrela de difração cósmica de 4 pontas + núcleo luminoso suave.</summary>
        private static Texture2D BuildStarFlareTexture()
        {
            const int sz = 64;
            var tex = CreateUiTex(sz, sz, "PillarCosmicStarFlare");
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float ax = Mathf.Abs(nx);
                    float ay = Mathf.Abs(ny);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = SmoothStep01(1f - r);

                    float core = Mathf.Exp(-r * r * 18f);
                    float halo = 0.42f * Mathf.Exp(-r * r * 4.5f);
                    float spikeH = Mathf.Exp(-ay * 18f - ax * 2.8f);
                    float spikeV = Mathf.Exp(-ax * 18f - ay * 2.8f);

                    // Micro-pontas diagonais 45° para brilho cinematográfico
                    float d1 = Mathf.Abs(nx + ny) * 0.7071f;
                    float d2 = Mathf.Abs(nx - ny) * 0.7071f;
                    float diag = 0.35f * (Mathf.Exp(-d1 * 20f - d2 * 5.2f) + Mathf.Exp(-d2 * 20f - d1 * 5.2f));

                    float alpha = Mathf.Clamp01((core + halo + (spikeH + spikeV) * 0.85f + diag) * edge);
                    float hot = Mathf.Clamp01(core + (spikeH + spikeV) * 0.55f);
                    px[y * sz + x] = new Color(
                        Mathf.Lerp(0.65f, 1.00f, hot),
                        Mathf.Lerp(0.94f, 1.00f, hot),
                        1.00f,
                        alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Partícula esférica de energia cósmica suave.</summary>
        private static Texture2D BuildOrbParticleTexture()
        {
            const int sz = 48;
            var tex = CreateUiTex(sz, sz, "PillarCosmicOrbMote");
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = SmoothStep01(1f - r);
                    float core = Mathf.Exp(-r * r * 9.5f);
                    float halo = 0.50f * Mathf.Exp(-r * r * 3.0f);
                    float alpha = Mathf.Clamp01((core + halo) * edge);
                    px[y * sz + x] = new Color(
                        Mathf.Lerp(0.62f, 1.00f, core),
                        Mathf.Lerp(0.94f, 1.00f, core),
                        1.00f,
                        alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Feixe sedoso de luz cósmica diagonal para varredura holográfica no cartão.</summary>
        private static Texture2D BuildSweepBeamTexture()
        {
            const int w = 128, h = 64;
            var tex = CreateUiTex(w, h, "PillarCosmicSweepBeam");
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float dv = (v - 0.5f) * 2f;
                float coreBand = Mathf.Exp(-dv * dv * 18f);
                float softBand = 0.55f * Mathf.Exp(-dv * dv * 4.2f);
                float vEdge = SmoothStep01(1f - Mathf.Abs(dv));
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float hEdge = Mathf.Sin(u * Mathf.PI);
                    float alpha = Mathf.Clamp01((coreBand + softBand) * vEdge * hEdge);
                    px[y * w + x] = new Color(
                        Mathf.Lerp(0.55f, 1.00f, coreBand),
                        Mathf.Lerp(0.92f, 1.00f, coreBand),
                        1.00f,
                        alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static void AddTrigger(EventTrigger trig, EventTriggerType eventId, UnityEngine.Events.UnityAction<BaseEventData> cb)
        {
            var entry = new EventTrigger.Entry { eventID = eventId };
            entry.callback.AddListener(cb);
            trig.triggers.Add(entry);
        }

        // ===== helpers uGUI =====
        private static GameObject NewRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return go;
        }

        /// <summary>Arte da moldura (RawImage esticada) ou cor sólida se a PNG não estiver no projeto.</summary>
        private static Graphic AddFrame(GameObject go, string artPath, Color fallback)
        {
            var tex = LoadArt(artPath);
            if (tex != null)
            {
                var raw = go.AddComponent<RawImage>();
                raw.texture = tex;
                raw.color = Color.white;
                return raw;
            }
            var img = go.AddComponent<Image>();
            img.color = fallback;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(1f, 0.8f, 0.35f, 0.85f);
            o.effectDistance = new Vector2(2f, -2f);
            return img;
        }

        private Text AddText(Transform parent, string name, string text, int size, FontStyle style, Color color, Vector2 pos, Vector2 dims)
        {
            var go = NewRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, dims);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        /// <summary>Capturas: troca para câmera (renderizável num RenderTexture em batchmode).</summary>
        public void UseCameraForCapture(Camera cam)
        {
            EnsureBuilt();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = cam;
            _canvas.planeDistance = 1f;
        }
    }
}
