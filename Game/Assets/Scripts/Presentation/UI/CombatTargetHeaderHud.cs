using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Barra de Vida do Monstro / Chefe no Topo Central da Tela (Estilo Aion 2 AAA):
    /// - Fica fixada no topo central (0, -8) com moldura alada dourada/obsidiana (auto-carrega arte Flow 'hud_boss_hp_frame' se existir).
    /// - Emblema circular de Nível à esquerda + Nome do Monstro + Distância em metros ('2,4 m') + Estrela de Chefe à direita.
    /// - Efeitos estilo CSS/Tailwind ao tomar dano:
    ///     * Tremidinha amortecida (micro-shake multi-eixo mais forte em Crítico)
    ///     * Piscar branco-dourado/carmesim (flash overlay + brilho da borda + micro-punch de escala)
    ///     * Trilha fantasma de dano recente (ease-out suave) + pulso de perigo quando HP <= 25%.
    /// - Mini-barra "Alvo do Alvo" (Target-of-Target / Top Aggro) colada à direita (ex.: '(45) Kael'), ligada direto à EnmityTable!
    /// - Funciona na Arena 360°, no Combate Tático/PvP e em alvos de Exploração/Cavernas.
    /// </summary>
    public sealed class CombatTargetHeaderHud : MonoBehaviour
    {
        private GameObject _rootPanel;
        private RectTransform _shakeContainerRect;
        private Vector2 _shakeBaseAnchoredPos;

        private Image _ornateFrameOverlay;
        private Sprite _monsterFrameSprite;
        private Sprite _bossFrameSprite;
        private GameObject _leftProceduralWing;
        private GameObject _rightProceduralWing;
        private Image _levelBadgeBg;
        private Text _levelBadgeText;
        private Text _nameText;
        private Text _distText;
        private Text _bossStarText;
        private RawImage _targetPortrait;
        private Image _targetPortraitMask;
        private RectTransform _targetPortraitRt;
        private string _portraitBoundId;

        private Outline _barFrameOutline;
        private Image _hpFillImage;
        private Image _damageTrailImage;
        private Image _hitFlashOverlayImage;
        private Text _hpNumbersText;

        private GameObject _telegraphBarBg;
        private Image _telegraphFillImage;
        private Text _telegraphLabelText;
        private Text _statusSummaryText;

        // Fileira de quadradinhos de Debuffs com ícone 256px + contador de segundos logo abaixo da vida do monstro (estilo do print!)
        private sealed class StatusSquareSlot
        {
            public GameObject Root;
            public Image BorderBg;
            public RawImage IconImg;
            public Text TimerText;
        }
        private readonly List<StatusSquareSlot> _statusSquareSlots = new List<StatusSquareSlot>(8);
        private static readonly Dictionary<StatusEffectType, Texture2D> _debuffHudTexCache = new Dictionary<StatusEffectType, Texture2D>();

        // Aliado Focado / Target-of-Target colado à direita da vida do monstro (EM AZUL igual ao print "(45) Judgement [Lum]")
        private GameObject _totPanel;
        private Outline _totPanelOutline;
        private Text _totLevelText;
        private Text _totNameText;
        private Image _totHpTrailImage;
        private Image _totHpFillImage;
        private Image _totHitFlashOverlay;
        private Text _totHpNumbersText;
        private Text _totCrestBadgeText;

        private string _lastTargetId;
        private int _lastTargetHp = -1;
        private float _displayedTrailPct = 1f;
        private float _targetHpPct = 1f;
        private bool _isBossStyle;

        // Estado suave + flash da lifebar azul do aliado focado
        private string _lastAllyId;
        private int _lastAllyHp = -1;
        private float _allyDisplayedTrailPct = 1f;
        private float _allyTargetHpPct = 1f;
        private float _allyHitFlashTimer;

        // Estado das animações CSS/Tailwind-like (Tremidinha + Piscar)
        private float _hitShakeTimer;
        private float _hitShakeDuration = 0.26f;
        private float _hitShakeAmplitude = 5.5f;
        private float _hitFlashTimer;
        private float _hitFlashDuration = 0.20f;
        private Color _hitFlashColor = new Color(1f, 0.94f, 0.78f, 0.85f);

        private static readonly Color BaseGoldOutline = new Color(0.76f, 0.62f, 0.34f, 0.90f);
        private static readonly Color AllyBlueBorder = new Color(0.32f, 0.76f, 1.00f, 0.92f);
        private static readonly Color AllyBlueNameColor = new Color(0.56f, 0.88f, 1.00f, 1f);
        private static readonly Color AllyBlueBarColor = new Color(0.14f, 0.62f, 0.98f, 1f);
        private static readonly Color BossHpColor = new Color(0.84f, 0.56f, 0.16f, 1f);
        private static readonly Color NormalHpColor = new Color(0.78f, 0.14f, 0.18f, 1f);
        private static readonly Color LowHpDangerColor = new Color(0.95f, 0.16f, 0.18f, 1f);

        public bool IsVisible => _rootPanel != null && _rootPanel.activeSelf;
        public bool IsHitShaking => _hitShakeTimer > 0.001f;
        public bool IsHitFlashing => _hitFlashTimer > 0.001f;
        public bool TargetOfTargetVisible => _totPanel != null && _totPanel.activeSelf;
        public int ActiveDebuffBadgeCount { get; private set; }
        public Color FocusedAllyBarColor => _totHpFillImage != null ? _totHpFillImage.color : Color.clear;
        public string DisplayedTargetName => _nameText != null ? _nameText.text : "";
        public string DisplayedAggroHolderName => _totNameText != null ? _totNameText.text : "";
        public string FocusedAllyUnitId { get; private set; }

        public void SetFocusedAlly(string allyUnitId)
        {
            FocusedAllyUnitId = allyUnitId ?? "";
        }

        public void Initialize(Transform canvasRoot, Font font)
        {
            if (_rootPanel != null) return;
            font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Container mestre fixo no topo central (sem obstruir o centro da tela)
            var rootGo = new GameObject("CombatTargetHeaderHud", typeof(RectTransform));
            rootGo.transform.SetParent(canvasRoot, false);
            var rt = (RectTransform)rootGo.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -8f);
            rt.sizeDelta = new Vector2(560f, 82f);
            _rootPanel = rootGo;

            // Sub-container que recebe a tremidinha (animate-hit-shake) e micro-punch de escala
            var shakeGo = new GameObject("TargetShakeContainer", typeof(RectTransform));
            shakeGo.transform.SetParent(rootGo.transform, false);
            _shakeContainerRect = (RectTransform)shakeGo.transform;
            _shakeContainerRect.anchorMin = Vector2.zero;
            _shakeContainerRect.anchorMax = Vector2.one;
            _shakeContainerRect.offsetMin = Vector2.zero;
            _shakeContainerRect.offsetMax = Vector2.zero;
            _shakeBaseAnchoredPos = _shakeContainerRect.anchoredPosition;

            // Fundo escuro translúcido discreto (estilo vidro Aion 2)
            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(_shakeContainerRect, false);
            var bdRt = (RectTransform)backdrop.transform;
            bdRt.anchorMin = new Vector2(0.04f, 0.24f);
            bdRt.anchorMax = new Vector2(0.96f, 0.98f);
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            var bdImg = backdrop.GetComponent<Image>();
            bdImg.color = new Color(0.04f, 0.05f, 0.08f, 0.62f);
            bdImg.raycastTarget = false;

            // Carrega as duas artes oficiais do Flow em Resources/Textures/UI/hud_header/:
            // - hud_monster_hp_frame (1º: Bichos / Monstros Normais)
            // - hud_boss_hp_frame    (2º: Chefes / Bosses)
            _monsterFrameSprite = LoadSpriteOrTexture("Textures/UI/hud_header/hud_monster_hp_frame");
            _bossFrameSprite = LoadSpriteOrTexture("Textures/UI/hud_header/hud_boss_hp_frame");

            // 1. Linha de cabeçalho: [Nível]  Nome do Monstro  [Distância] [★]
            var badgeGo = new GameObject("LevelBadge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(_shakeContainerRect, false);
            var brt = (RectTransform)badgeGo.transform;
            brt.anchorMin = new Vector2(0f, 1f);
            brt.anchorMax = new Vector2(0f, 1f);
            brt.pivot = new Vector2(0f, 1f);
            brt.anchoredPosition = new Vector2(28f, -4f);
            brt.sizeDelta = new Vector2(26f, 24f);
            _levelBadgeBg = badgeGo.GetComponent<Image>();
            _levelBadgeBg.color = new Color(0.10f, 0.13f, 0.20f, 0.96f);
            _levelBadgeBg.raycastTarget = false;
            var bOut = badgeGo.AddComponent<Outline>();
            bOut.effectColor = BaseGoldOutline;
            bOut.effectDistance = new Vector2(1.1f, -1.1f);
            _levelBadgeText = CreateLabel(badgeGo.transform, "LvTxt", "1", font, 13, TextAnchor.MiddleCenter, new Color(0.98f, 0.94f, 0.80f));
            _levelBadgeText.fontStyle = FontStyle.Bold;

            var portraitGo = new GameObject("TargetPortrait", typeof(RectTransform), typeof(Image), typeof(Mask));
            portraitGo.transform.SetParent(_shakeContainerRect, false);
            _targetPortraitRt = (RectTransform)portraitGo.transform;
            _targetPortraitRt.anchorMin = new Vector2(0f, 1f);
            _targetPortraitRt.anchorMax = new Vector2(0f, 1f);
            _targetPortraitRt.pivot = new Vector2(0f, 1f);
            _targetPortraitRt.anchoredPosition = new Vector2(10f, -2f);
            _targetPortraitRt.sizeDelta = new Vector2(56f, 56f);
            _targetPortraitMask = portraitGo.GetComponent<Image>();
            _targetPortraitMask.sprite = MakeCircleSprite();
            _targetPortraitMask.color = Color.white;
            _targetPortraitMask.raycastTarget = false;
            var mask = portraitGo.GetComponent<Mask>();
            mask.showMaskGraphic = false;
            var picGo = new GameObject("Pic", typeof(RectTransform), typeof(RawImage));
            picGo.transform.SetParent(portraitGo.transform, false);
            var prt = (RectTransform)picGo.transform;
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;
            _targetPortrait = picGo.GetComponent<RawImage>();
            _targetPortrait.raycastTarget = false;
            _targetPortrait.color = Color.white;
            portraitGo.SetActive(false);

            var nameGo = new GameObject("TargetName", typeof(RectTransform));
            nameGo.transform.SetParent(_shakeContainerRect, false);
            var nrt = (RectTransform)nameGo.transform;
            nrt.anchorMin = new Vector2(0f, 1f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0f, -2f);
            nrt.sizeDelta = new Vector2(-130f, 26f);
            _nameText = CreateLabel(nameGo.transform, "NameTxt", "Alvo", font, 17, TextAnchor.MiddleCenter, new Color(1.0f, 0.84f, 0.42f));
            _nameText.fontStyle = FontStyle.Bold;
            AddShadow(_nameText.gameObject);

            var distGo = new GameObject("TargetDistance", typeof(RectTransform));
            distGo.transform.SetParent(_shakeContainerRect, false);
            var drt = (RectTransform)distGo.transform;
            drt.anchorMin = new Vector2(1f, 1f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.pivot = new Vector2(1f, 1f);
            drt.anchoredPosition = new Vector2(-56f, -4f);
            drt.sizeDelta = new Vector2(72f, 22f);
            _distText = CreateLabel(distGo.transform, "DistTxt", "0m", font, 12, TextAnchor.MiddleRight, new Color(0.84f, 0.90f, 0.98f));
            AddShadow(_distText.gameObject);

            var starGo = new GameObject("BossStar", typeof(RectTransform));
            starGo.transform.SetParent(_shakeContainerRect, false);
            var strt = (RectTransform)starGo.transform;
            strt.anchorMin = new Vector2(1f, 1f);
            strt.anchorMax = new Vector2(1f, 1f);
            strt.pivot = new Vector2(1f, 1f);
            strt.anchoredPosition = new Vector2(-26f, -3f);
            strt.sizeDelta = new Vector2(24f, 24f);
            _bossStarText = CreateLabel(starGo.transform, "StarTxt", "★", font, 15, TextAnchor.MiddleCenter, new Color(1.0f, 0.78f, 0.28f));

            // 2. Barra Principal de HP (com trilha de dano, ticks 25/50/75% e overlay de Flash ao tomar dano!)
            var barFrame = new GameObject("HpBarFrame", typeof(RectTransform), typeof(Image));
            barFrame.transform.SetParent(_shakeContainerRect, false);
            var frt = (RectTransform)barFrame.transform;
            frt.anchorMin = new Vector2(0f, 1f);
            frt.anchorMax = new Vector2(1f, 1f);
            frt.pivot = new Vector2(0.5f, 1f);
            frt.anchoredPosition = new Vector2(0f, -30f);
            frt.sizeDelta = new Vector2(-52f, 16f);
            var fImg = barFrame.GetComponent<Image>();
            fImg.color = new Color(0.08f, 0.04f, 0.05f, 0.96f);
            fImg.raycastTarget = false;
            _barFrameOutline = barFrame.AddComponent<Outline>();
            _barFrameOutline.effectColor = BaseGoldOutline;
            _barFrameOutline.effectDistance = new Vector2(1.3f, -1.3f);

            // Asas metálicas procedurais nas extremidades esquerda/direita (usadas apenas se não houver arte Flow)
            _leftProceduralWing = CreateWingAccent(barFrame.transform, "LeftWing", true);
            _rightProceduralWing = CreateWingAccent(barFrame.transform, "RightWing", false);

            var trailGo = new GameObject("DamageTrailFill", typeof(RectTransform), typeof(Image));
            trailGo.transform.SetParent(barFrame.transform, false);
            Stretch(trailGo.transform, 1f, 1f);
            _damageTrailImage = trailGo.GetComponent<Image>();
            _damageTrailImage.color = new Color(1.0f, 0.94f, 0.68f, 0.94f);
            _damageTrailImage.type = Image.Type.Filled;
            _damageTrailImage.fillMethod = Image.FillMethod.Horizontal;
            _damageTrailImage.fillAmount = 1f;
            _damageTrailImage.raycastTarget = false;

            var fillGo = new GameObject("HpFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barFrame.transform, false);
            Stretch(fillGo.transform, 1f, 1f);
            _hpFillImage = fillGo.GetComponent<Image>();
            _hpFillImage.color = NormalHpColor;
            _hpFillImage.type = Image.Type.Filled;
            _hpFillImage.fillMethod = Image.FillMethod.Horizontal;
            _hpFillImage.fillAmount = 1f;
            _hpFillImage.raycastTarget = false;

            // Brilho superior sutil estilo barra metálica AAA
            var glossGo = new GameObject("HpTopGloss", typeof(RectTransform), typeof(Image));
            glossGo.transform.SetParent(barFrame.transform, false);
            var grt = (RectTransform)glossGo.transform;
            grt.anchorMin = new Vector2(0f, 0.55f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.offsetMin = new Vector2(1f, 0f);
            grt.offsetMax = new Vector2(-1f, -1f);
            var gImg = glossGo.GetComponent<Image>();
            gImg.color = new Color(1f, 1f, 1f, 0.14f);
            gImg.raycastTarget = false;

            // Divisórias sutis em 25%, 50%, 75% (leitura rápida de fases de Chefe!)
            CreateBarTick(barFrame.transform, 0.25f);
            CreateBarTick(barFrame.transform, 0.50f);
            CreateBarTick(barFrame.transform, 0.75f);

            // Overlay de piscar (animate-hit-flash estilo CSS/Tailwind)
            var flashGo = new GameObject("HitFlashOverlay", typeof(RectTransform), typeof(Image));
            flashGo.transform.SetParent(barFrame.transform, false);
            Stretch(flashGo.transform, 0f, 0f);
            _hitFlashOverlayImage = flashGo.GetComponent<Image>();
            _hitFlashOverlayImage.color = new Color(1f, 1f, 1f, 0f);
            _hitFlashOverlayImage.raycastTarget = false;

            _hpNumbersText = CreateLabel(barFrame.transform, "HpNumTxt", "", font, 11, TextAnchor.MiddleCenter, new Color(1f, 0.98f, 0.94f, 0.96f));
            _hpNumbersText.fontStyle = FontStyle.Bold;
            AddShadow(_hpNumbersText.gameObject);

            // Moldura Ornamental do Flow envolvendo a barra por cima (centro oco transparente deixa o fill brilhar por dentro!)
            var artGo = new GameObject("OrnateFlowFrame", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(barFrame.transform, false);
            var artRt = (RectTransform)artGo.transform;
            artRt.anchorMin = Vector2.zero;
            artRt.anchorMax = Vector2.one;
            artRt.offsetMin = new Vector2(-38f, -14f);
            artRt.offsetMax = new Vector2(38f, 14f);
            _ornateFrameOverlay = artGo.GetComponent<Image>();
            _ornateFrameOverlay.preserveAspect = false;
            _ornateFrameOverlay.raycastTarget = false;
            _ornateFrameOverlay.gameObject.SetActive(false);
            // Garante que os números de HP continuem 100% legíveis acima da moldura
            _hpNumbersText.transform.SetAsLastSibling();

            // 3. Sub-barra Âmbar de Telegrafia / Cast do Monstro
            _telegraphBarBg = new GameObject("TelegraphBar", typeof(RectTransform), typeof(Image));
            _telegraphBarBg.transform.SetParent(_shakeContainerRect, false);
            var tbrt = (RectTransform)_telegraphBarBg.transform;
            tbrt.anchorMin = new Vector2(0f, 1f);
            tbrt.anchorMax = new Vector2(1f, 1f);
            tbrt.pivot = new Vector2(0.5f, 1f);
            tbrt.anchoredPosition = new Vector2(0f, -49f);
            tbrt.sizeDelta = new Vector2(-88f, 10f);
            var tbImg = _telegraphBarBg.GetComponent<Image>();
            tbImg.color = new Color(0.14f, 0.08f, 0.03f, 0.94f);
            tbImg.raycastTarget = false;

            var tfGo = new GameObject("TelegraphFill", typeof(RectTransform), typeof(Image));
            tfGo.transform.SetParent(_telegraphBarBg.transform, false);
            Stretch(tfGo.transform, 0f, 0f);
            _telegraphFillImage = tfGo.GetComponent<Image>();
            _telegraphFillImage.color = new Color(1.0f, 0.72f, 0.18f, 0.98f);
            _telegraphFillImage.type = Image.Type.Filled;
            _telegraphFillImage.fillMethod = Image.FillMethod.Horizontal;
            _telegraphFillImage.raycastTarget = false;
            _telegraphLabelText = CreateLabel(_telegraphBarBg.transform, "TelegraphTxt", "", font, 10, TextAnchor.MiddleCenter, Color.white);
            _telegraphBarBg.SetActive(false);

            // 4. Linha limpa de quadradinhos de Debuffs (ícone 256px + contador de segundos, igual "2 5 6 3 5" no print!)
            var badgesRow = new GameObject("DebuffSquareBadgesRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            badgesRow.transform.SetParent(_shakeContainerRect, false);
            var bdrt = (RectTransform)badgesRow.transform;
            bdrt.anchorMin = new Vector2(0.5f, 0f);
            bdrt.anchorMax = new Vector2(0.5f, 0f);
            bdrt.pivot = new Vector2(0.5f, 1f);
            bdrt.anchoredPosition = new Vector2(0f, 16f);
            bdrt.sizeDelta = new Vector2(280f, 28f);
            var bhl = badgesRow.GetComponent<HorizontalLayoutGroup>();
            bhl.spacing = 4f;
            bhl.childAlignment = TextAnchor.MiddleCenter;
            bhl.childControlWidth = false;
            bhl.childControlHeight = false;

            for (int i = 0; i < 8; i++)
            {
                var sq = new GameObject($"DebuffSq_{i}", typeof(RectTransform), typeof(Image));
                sq.transform.SetParent(badgesRow.transform, false);
                var sqrt = (RectTransform)sq.transform;
                sqrt.sizeDelta = new Vector2(26f, 26f);
                var sqBg = sq.GetComponent<Image>();
                sqBg.color = new Color(0.06f, 0.05f, 0.10f, 0.92f);
                sqBg.raycastTarget = false;
                var sqOut = sq.AddComponent<Outline>();
                sqOut.effectColor = new Color(0.86f, 0.34f, 0.36f, 0.88f);
                sqOut.effectDistance = new Vector2(1f, -1f);

                var icGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icGo.transform.SetParent(sq.transform, false);
                Stretch(icGo.transform, 1f, 1f);
                var rImg = icGo.GetComponent<RawImage>();
                rImg.raycastTarget = false;

                var tmTxt = CreateLabel(sq.transform, "Sec", "", font, 11, TextAnchor.MiddleCenter, Color.white);
                tmTxt.fontStyle = FontStyle.Bold;
                AddShadow(tmTxt.gameObject);

                sq.SetActive(false);
                _statusSquareSlots.Add(new StatusSquareSlot { Root = sq, BorderBg = sqBg, IconImg = rImg, TimerText = tmTxt });
            }

            // Linha de sinergias/alertas (Magic Burst / Orbe Detonável / Campo +35%) abaixo dos quadradinhos
            var stGo = new GameObject("DebuffSummary", typeof(RectTransform));
            stGo.transform.SetParent(_shakeContainerRect, false);
            var srt = (RectTransform)stGo.transform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(0.5f, 1f);
            srt.anchoredPosition = new Vector2(0f, -14f);
            srt.sizeDelta = new Vector2(-40f, 18f);
            _statusSummaryText = CreateLabel(stGo.transform, "StatusTxt", "", font, 11, TextAnchor.MiddleCenter, new Color(0.84f, 0.92f, 1.0f));
            AddShadow(_statusSummaryText.gameObject);

            // 5. Mini-Painel "Alvo do Alvo" (Target-of-Target / Quem segura o Aggro) colado à direita!
            BuildTargetOfTargetPanel(rootGo.transform, font);

            _rootPanel.SetActive(false);
        }

        private void BuildTargetOfTargetPanel(Transform parent, Font font)
        {
            // Lifebar do Aliado Focado (ou alvo de Aggro) colada à direita da vida do monstro EM AZUL igual ao print!
            _totPanel = new GameObject("FocusedAllyBluePanel", typeof(RectTransform), typeof(Image));
            _totPanel.transform.SetParent(parent, false);
            var trt = (RectTransform)_totPanel.transform;
            trt.anchorMin = new Vector2(1f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(14f, -4f);
            trt.sizeDelta = new Vector2(226f, 52f);
            var bg = _totPanel.GetComponent<Image>();
            bg.color = new Color(0.03f, 0.06f, 0.12f, 0.76f);
            bg.raycastTarget = false;
            _totPanelOutline = _totPanel.AddComponent<Outline>();
            _totPanelOutline.effectColor = AllyBlueBorder;
            _totPanelOutline.effectDistance = new Vector2(1.2f, -1.2f);

            // Medalhão de nível do aliado à esquerda
            var lvGo = new GameObject("TotLvBadge", typeof(RectTransform), typeof(Image));
            lvGo.transform.SetParent(_totPanel.transform, false);
            var lrt = (RectTransform)lvGo.transform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(0f, 1f);
            lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(8f, -5f);
            lrt.sizeDelta = new Vector2(24f, 20f);
            lvGo.GetComponent<Image>().color = new Color(0.08f, 0.14f, 0.24f, 0.96f);
            var lvOut = lvGo.AddComponent<Outline>();
            lvOut.effectColor = AllyBlueBorder;
            lvOut.effectDistance = new Vector2(1f, -1f);
            _totLevelText = CreateLabel(lvGo.transform, "TotLv", "1", font, 11, TextAnchor.MiddleCenter, Color.white);
            _totLevelText.fontStyle = FontStyle.Bold;

            // Nome do aliado em azul-celeste nítido (igual "Judgement [Lum]" no print!)
            var nameGo = new GameObject("TotName", typeof(RectTransform));
            nameGo.transform.SetParent(_totPanel.transform, false);
            var nrt = (RectTransform)nameGo.transform;
            nrt.anchorMin = new Vector2(0f, 1f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.pivot = new Vector2(0f, 1f);
            nrt.anchoredPosition = new Vector2(36f, -4f);
            nrt.sizeDelta = new Vector2(-42f, 22f);
            _totNameText = CreateLabel(nameGo.transform, "TotNameTxt", "Aliado", font, 13, TextAnchor.MiddleLeft, AllyBlueNameColor);
            _totNameText.fontStyle = FontStyle.Bold;
            AddShadow(_totNameText.gameObject);

            // Barra de Vida AZUL metálica do aliado focado (com asas laterais + trilha fantasma + flash de dano!)
            var barBg = new GameObject("TotHpBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(_totPanel.transform, false);
            var bgrt = (RectTransform)barBg.transform;
            bgrt.anchorMin = new Vector2(0f, 0f);
            bgrt.anchorMax = new Vector2(1f, 0f);
            bgrt.pivot = new Vector2(0.5f, 0f);
            bgrt.anchoredPosition = new Vector2(0f, 9f);
            bgrt.sizeDelta = new Vector2(-16f, 14f);
            barBg.GetComponent<Image>().color = new Color(0.04f, 0.09f, 0.18f, 0.96f);
            var barOut = barBg.AddComponent<Outline>();
            barOut.effectColor = new Color(0.52f, 0.82f, 1.0f, 0.85f);
            barOut.effectDistance = new Vector2(1f, -1f);

            var trail = new GameObject("TotHpTrail", typeof(RectTransform), typeof(Image));
            trail.transform.SetParent(barBg.transform, false);
            Stretch(trail.transform, 1f, 1f);
            _totHpTrailImage = trail.GetComponent<Image>();
            _totHpTrailImage.color = new Color(0.76f, 0.94f, 1.0f, 0.92f);
            _totHpTrailImage.type = Image.Type.Filled;
            _totHpTrailImage.fillMethod = Image.FillMethod.Horizontal;
            _totHpTrailImage.fillAmount = 1f;
            _totHpTrailImage.raycastTarget = false;

            var fill = new GameObject("TotHpFill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(barBg.transform, false);
            Stretch(fill.transform, 1f, 1f);
            _totHpFillImage = fill.GetComponent<Image>();
            _totHpFillImage.color = AllyBlueBarColor;
            _totHpFillImage.type = Image.Type.Filled;
            _totHpFillImage.fillMethod = Image.FillMethod.Horizontal;
            _totHpFillImage.fillAmount = 1f;
            _totHpFillImage.raycastTarget = false;

            // Brilho superior na barra azul
            var gloss = new GameObject("TotGloss", typeof(RectTransform), typeof(Image));
            gloss.transform.SetParent(barBg.transform, false);
            var grt = (RectTransform)gloss.transform;
            grt.anchorMin = new Vector2(0f, 0.55f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.offsetMin = new Vector2(1f, 0f);
            grt.offsetMax = new Vector2(-1f, -1f);
            gloss.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.22f);
            gloss.GetComponent<Image>().raycastTarget = false;

            // Flash branco-ciano ao aliado tomar dano
            var flash = new GameObject("TotHitFlash", typeof(RectTransform), typeof(Image));
            flash.transform.SetParent(barBg.transform, false);
            Stretch(flash.transform, 0f, 0f);
            _totHitFlashOverlay = flash.GetComponent<Image>();
            _totHitFlashOverlay.color = new Color(0.85f, 0.98f, 1f, 0f);
            _totHitFlashOverlay.raycastTarget = false;

            _totHpNumbersText = CreateLabel(barBg.transform, "TotHpNum", "", font, 10, TextAnchor.MiddleCenter, Color.white);
            _totHpNumbersText.fontStyle = FontStyle.Bold;
            AddShadow(_totHpNumbersText.gameObject);

            // Escudinho centralizado na borda inferior da barra azul (igual ao brasão sob a barra no print!)
            var crestGo = new GameObject("TotCenterCrest", typeof(RectTransform), typeof(Image));
            crestGo.transform.SetParent(_totPanel.transform, false);
            var crt = (RectTransform)crestGo.transform;
            crt.anchorMin = new Vector2(0.5f, 0f);
            crt.anchorMax = new Vector2(0.5f, 0f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(0f, 2f);
            crt.sizeDelta = new Vector2(20f, 20f);
            crestGo.GetComponent<Image>().color = new Color(0.06f, 0.12f, 0.22f, 0.98f);
            var cOut = crestGo.AddComponent<Outline>();
            cOut.effectColor = AllyBlueBorder;
            cOut.effectDistance = new Vector2(1f, -1f);
            _totCrestBadgeText = CreateLabel(crestGo.transform, "CrestGlyph", "🛡", font, 10, TextAnchor.MiddleCenter, AllyBlueNameColor);

            _totPanel.SetActive(false);
        }

        /// <summary>
        /// Dispara imediatamente a tremidinha + flash branco/carmesim estilo CSS/Tailwind na barra do monstro!
        /// </summary>
        public void TriggerHitFeedback(int damageAmount, bool isCritical = false)
        {
            _hitShakeDuration = isCritical ? 0.34f : 0.24f;
            _hitShakeTimer = _hitShakeDuration;
            _hitShakeAmplitude = isCritical ? 8.5f : Mathf.Clamp(3.6f + damageAmount * 0.004f, 4.0f, 7.0f);

            _hitFlashDuration = isCritical ? 0.26f : 0.18f;
            _hitFlashTimer = _hitFlashDuration;
            _hitFlashColor = isCritical
                ? new Color(1.0f, 0.88f, 0.38f, 0.92f)
                : new Color(1.0f, 0.96f, 0.92f, 0.82f);

            if (_hitFlashOverlayImage != null)
                _hitFlashOverlayImage.color = _hitFlashColor;
        }

        public void RefreshForArena(RealTimeTacticalCombatEngine arena, string leaderUnitId, string selectedTargetId = null)
        {
            if (_rootPanel == null) return;
            if (arena == null)
            {
                _rootPanel.SetActive(false);
                return;
            }

            var leader = arena.Get(leaderUnitId);
            FFXICombatant target = null;
            if (!string.IsNullOrEmpty(selectedTargetId))
                target = arena.Get(selectedTargetId);
            if ((target == null || !target.IsAlive || target.IsPlayerTeam) && leader != null && !string.IsNullOrEmpty(leader.EngagedTargetId))
                target = arena.Get(leader.EngagedTargetId);
            if (target == null || !target.IsAlive || target.IsPlayerTeam)
                target = arena.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);

            if (target == null)
            {
                _rootPanel.SetActive(false);
                return;
            }

            float distM = leader != null ? RealTimeTacticalCombatEngine.Distance2D(leader, target) * PlanetSurfaceRenderer.TileScale : 0f;
            float elevDelta = leader != null ? (target.ElevationY - leader.ElevationY) : 0f;
            bool isBoss = target.MaxHp >= 10000 || target.HasTailSpikeFlail || (!string.IsNullOrEmpty(target.Name) && (target.Name.Contains("Chefe") || target.Name.Contains("Colosso") || target.Name.Contains("Hidra") || target.Name.Contains("Wyrm") || target.Name.Contains("Arquiteto")));

            // Resolve o Aliado Focado (prioridade: aliado clicado/focado pelo jogador -> senão Top Aggro da EnmityTable -> senão líder)
            FFXICombatant allyToShow = null;
            if (!string.IsNullOrEmpty(FocusedAllyUnitId))
                allyToShow = arena.Get(FocusedAllyUnitId);
            if (allyToShow == null || !allyToShow.IsPlayerTeam)
            {
                string topHateId = target.Enmity != null ? target.Enmity.GetTopHateUnitId() : null;
                allyToShow = !string.IsNullOrEmpty(topHateId) ? arena.Get(topHateId) : leader;
            }

            string allyId = allyToShow != null ? allyToShow.UnitId : null;
            string aggroName = allyToShow != null ? allyToShow.Name : null;
            int aggroLv = allyToShow != null ? Mathf.Max(1, allyToShow.Level) : 1;
            int allyCurHp = allyToShow != null ? allyToShow.CurrentHp : 0;
            int allyMaxHp = allyToShow != null ? Math.Max(1, allyToShow.MaxHp) : 1;

            ApplyCoreTargetVisuals(target.UnitId, target.Name, Mathf.Max(1, target.Level), target.CurrentHp, target.MaxHp, distM, elevDelta, isBoss,
                allyId, aggroName, aggroLv, allyCurHp, allyMaxHp);

            if (target.ActiveTelegraph != null && target.ActiveTelegraph.RemainingSeconds > 0f && target.ActiveTelegraph.Skill != null)
            {
                _telegraphBarBg.SetActive(true);
                float totalSec = Mathf.Max(0.2f, target.ActiveTelegraph.Skill.TelegraphSeconds);
                float castPct = 1f - Mathf.Clamp01(target.ActiveTelegraph.RemainingSeconds / totalSec);
                _telegraphFillImage.fillAmount = castPct;
                _telegraphLabelText.text = $"⚠ {target.ActiveTelegraph.Skill.DisplayName} ({target.ActiveTelegraph.RemainingSeconds:0.1}s)";
            }
            else
            {
                _telegraphBarBg.SetActive(false);
            }

            RefreshStatusSquareBadges(target.Statuses);

            var tags = new List<string>(4);
            if (target.SkillchainState != null && target.SkillchainState.IsMagicBurstOpen)
                tags.Add("<color=#FFE066>[⚡ MAGIC BURST!]</color>");
            if (arena.FieldEntities.HasDetonatableOrbForTeam(true, out _))
                tags.Add("<color=#7CC8FF>[🌀 ORBE DETONÁVEL!]</color>");
            if (leader != null && arena.FieldEntities.IsUnitEmpoweredByField(leader, out _))
                tags.Add("<color=#C699FF>[⚡ CAMPO +35%!]</color>");

            _statusSummaryText.text = tags.Count > 0 ? string.Join("  ", tags) : "";
        }

        public void RefreshForTacticalCombat(TacticalCombatEngine combat, string selectedEnemyId = null, string activeAllyId = null)
        {
            if (_rootPanel == null) return;
            if (combat == null || combat.Units == null)
            {
                _rootPanel.SetActive(false);
                return;
            }

            CombatUnitState target = null;
            if (!string.IsNullOrEmpty(selectedEnemyId))
                target = combat.Units.Find(u => u.UnitId == selectedEnemyId && !u.IsPlayerTeam && u.IsAlive);
            if (target == null)
                target = combat.Units.Find(u => !u.IsPlayerTeam && u.IsAlive);

            if (target == null)
            {
                _rootPanel.SetActive(false);
                return;
            }

            CombatUnitState ally = null;
            if (!string.IsNullOrEmpty(FocusedAllyUnitId))
                ally = combat.Units.Find(u => u.UnitId == FocusedAllyUnitId && u.IsPlayerTeam);
            if (ally == null)
                ally = combat.Units.Find(u => u.UnitId == activeAllyId && u.IsPlayerTeam && u.IsAlive)
                       ?? combat.Units.Find(u => u.IsPlayerTeam && u.IsAlive);
            float distM = ally != null
                ? Vector2.Distance(new Vector2(ally.Position.X, ally.Position.Z), new Vector2(target.Position.X, target.Position.Z)) * PlanetSurfaceRenderer.TileScale
                : 0f;
            bool isBoss = target.MaxHp >= 500 || target.UnitId.Contains("boss");

            ApplyCoreTargetVisuals(target.UnitId, target.Name, Mathf.Max(1, target.Level), target.CurrentHp, target.MaxHp, distM, 0f, isBoss,
                ally?.UnitId, ally?.Name, ally != null ? Mathf.Max(1, ally.Level) : 1,
                ally != null ? ally.CurrentHp : 0, ally != null ? Math.Max(1, ally.MaxHp) : 1);
            _telegraphBarBg.SetActive(false);

            RefreshStatusSquareBadges(target.Statuses);
            _statusSummaryText.text = "";
        }

        private void RefreshStatusSquareBadges(List<ActiveStatusEffect> statuses)
        {
            ActiveDebuffBadgeCount = 0;
            int slotIdx = 0;
            if (statuses != null)
            {
                for (int i = 0; i < statuses.Count && slotIdx < _statusSquareSlots.Count; i++)
                {
                    var st = statuses[i];
                    if (st.Type == StatusEffectType.None || st.RemainingSeconds <= 0f) continue;

                    var sq = _statusSquareSlots[slotIdx++];
                    sq.Root.SetActive(true);
                    ActiveDebuffBadgeCount++;

                    Texture2D tex = LoadDebuffSigilTexture(st.Type);
                    sq.IconImg.texture = tex;
                    Color tint = AetherStatusVfx3DController.GetDebuffOverheadColor(st.Type);
                    sq.IconImg.color = tex != null ? Color.white : new Color(tint.r * 0.55f, tint.g * 0.55f, tint.b * 0.55f, 0.90f);
                    sq.BorderBg.color = new Color(tint.r * 0.22f, tint.g * 0.22f, tint.b * 0.22f, 0.94f);
                    sq.TimerText.text = Mathf.CeilToInt(Mathf.Max(1f, st.RemainingSeconds)).ToString();
                }
            }
            for (int i = slotIdx; i < _statusSquareSlots.Count; i++)
                _statusSquareSlots[i].Root.SetActive(false);
        }

        public static Texture2D LoadDebuffSigilTexture(StatusEffectType type)
        {
            if (_debuffHudTexCache.TryGetValue(type, out var cached))
                return cached;
            string low = type.ToString().ToLowerInvariant();
            var tex = StatusEffectIconCatalog.LoadTexture(type)
                   ?? Resources.Load<Texture2D>($"Textures/VFX/Debuffs/sigil_{low}")
                   ?? Resources.Load<Texture2D>($"Textures/UI/StatusEffects/sigil_{low}");
            _debuffHudTexCache[type] = tex;
            return tex;
        }

        public void RefreshForWorldTarget(
            string targetId,
            string targetName,
            int level,
            int currentHp,
            int maxHp,
            float distanceMeters,
            bool isBoss,
            string aggroHolderName = null,
            int aggroHolderLevel = 1,
            float aggroHolderHpPct = 1f,
            List<ActiveStatusEffect> statuses = null)
        {
            if (_rootPanel == null) return;
            if (string.IsNullOrEmpty(targetId) || maxHp <= 0)
            {
                _rootPanel.SetActive(false);
                return;
            }
            int allyMax = 100;
            int allyCur = Mathf.RoundToInt(Mathf.Clamp01(aggroHolderHpPct) * allyMax);
            ApplyCoreTargetVisuals(targetId, targetName, Mathf.Max(1, level), currentHp, maxHp, distanceMeters, 0f, isBoss,
                aggroHolderName, aggroHolderName, aggroHolderLevel, allyCur, allyMax);
            _telegraphBarBg.SetActive(false);
            RefreshStatusSquareBadges(statuses);
            _statusSummaryText.text = "";
        }

        private void ApplyCoreTargetVisuals(
            string targetId,
            string targetName,
            int level,
            int currentHp,
            int maxHp,
            float distanceMeters,
            float elevDelta,
            bool isBoss,
            string allyId,
            string aggroName,
            int aggroLv,
            int allyCurHp,
            int allyMaxHp)
        {
            _rootPanel.SetActive(true);
            _isBossStyle = isBoss;

            float hpPct = maxHp > 0 ? Mathf.Clamp01((float)currentHp / maxHp) : 0f;
            if (_lastTargetId != targetId)
            {
                _lastTargetId = targetId;
                _lastTargetHp = currentHp;
                _displayedTrailPct = hpPct;
            }
            else if (_lastTargetHp > currentHp && currentHp >= 0)
            {
                int dmgTaken = _lastTargetHp - currentHp;
                bool bigHit = maxHp > 0 && (float)dmgTaken / maxHp >= 0.08f;
                TriggerHitFeedback(dmgTaken, bigHit);
                _lastTargetHp = currentHp;
            }
            else
            {
                _lastTargetHp = currentHp;
            }

            _levelBadgeText.text = level.ToString();
            _nameText.text = targetName;
            BindTargetPortrait(targetId, targetName);
            // Nome do monstro/chefe em vermelho-carmesim vibrante igual "Ludra da Eternidade" no print!
            _nameText.color = isBoss ? new Color(1.0f, 0.34f, 0.30f) : new Color(0.98f, 0.56f, 0.48f);

            string elevTag = Mathf.Abs(elevDelta) >= 0.4f ? (elevDelta > 0f ? $" ↑{elevDelta:0.0}m" : $" ↓{Mathf.Abs(elevDelta):0.0}m") : "";
            _distText.text = $"{distanceMeters:0.0}m{elevTag}";
            if (_bossStarText != null) _bossStarText.gameObject.SetActive(isBoss);

            _targetHpPct = hpPct;
            _hpFillImage.fillAmount = hpPct;
            _hpFillImage.color = hpPct <= 0.25f ? LowHpDangerColor : (isBoss ? BossHpColor : NormalHpColor);
            int pctInt = Mathf.RoundToInt(hpPct * 100f);
            _hpNumbersText.text = $"{currentHp:N0} / {maxHp:N0}  ({pctInt}%)";

            // Alterna automaticamente a moldura do Flow: 1º (hud_monster_hp_frame) p/ Bichos vs 2º (hud_boss_hp_frame) p/ Bosses!
            if (_ornateFrameOverlay != null)
            {
                Sprite activeFrame = isBoss ? (_bossFrameSprite ?? _monsterFrameSprite) : (_monsterFrameSprite ?? _bossFrameSprite);
                bool hasCustomArt = activeFrame != null;
                _ornateFrameOverlay.gameObject.SetActive(hasCustomArt);
                if (hasCustomArt)
                {
                    _ornateFrameOverlay.sprite = activeFrame;
                    var artRt = (RectTransform)_ornateFrameOverlay.transform;
                    artRt.offsetMin = isBoss ? new Vector2(-46f, -18f) : new Vector2(-36f, -13f);
                    artRt.offsetMax = isBoss ? new Vector2(46f, 18f) : new Vector2(36f, 13f);
                }
                if (_leftProceduralWing != null) _leftProceduralWing.SetActive(!hasCustomArt);
                if (_rightProceduralWing != null) _rightProceduralWing.SetActive(!hasCustomArt);
                if (_barFrameOutline != null) _barFrameOutline.enabled = !hasCustomArt;
            }

            if (_totPanel != null)
            {
                bool showTot = !string.IsNullOrEmpty(aggroName);
                _totPanel.SetActive(showTot);
                if (showTot)
                {
                    float allyPct = allyMaxHp > 0 ? Mathf.Clamp01((float)allyCurHp / allyMaxHp) : 0f;
                    if (_lastAllyId != allyId)
                    {
                        _lastAllyId = allyId;
                        _lastAllyHp = allyCurHp;
                        _allyDisplayedTrailPct = allyPct;
                    }
                    else if (_lastAllyHp > allyCurHp && allyCurHp >= 0)
                    {
                        _allyHitFlashTimer = 0.20f;
                        _lastAllyHp = allyCurHp;
                    }
                    else
                    {
                        _lastAllyHp = allyCurHp;
                    }

                    _allyTargetHpPct = allyPct;
                    _totLevelText.text = aggroLv.ToString();
                    _totNameText.text = aggroName;
                    _totNameText.color = AllyBlueNameColor;
                    _totHpFillImage.color = AllyBlueBarColor;
                    _totHpFillImage.fillAmount = allyPct;
                    if (_totHpNumbersText != null)
                        _totHpNumbersText.text = $"{Mathf.RoundToInt(allyPct * 100f)}%";
                    if (_totCrestBadgeText != null)
                        _totCrestBadgeText.text = !string.IsNullOrEmpty(FocusedAllyUnitId) && FocusedAllyUnitId == allyId ? "★" : "🛡";
                }
            }
        }

        public void Hide()
        {
            if (_rootPanel != null) _rootPanel.SetActive(false);
        }

        private void Update()
        {
            if (_rootPanel == null || !_rootPanel.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            // 1. Trilha fantasma de dano do Monstro e do Aliado Focado (ease-out suave estilo Tailwind)
            if (_damageTrailImage != null)
            {
                if (_displayedTrailPct > _targetHpPct)
                    _displayedTrailPct = Mathf.MoveTowards(_displayedTrailPct, _targetHpPct, dt * 0.42f);
                else
                    _displayedTrailPct = _targetHpPct;
                _damageTrailImage.fillAmount = _displayedTrailPct;
            }
            if (_totHpTrailImage != null)
            {
                if (_allyDisplayedTrailPct > _allyTargetHpPct)
                    _allyDisplayedTrailPct = Mathf.MoveTowards(_allyDisplayedTrailPct, _allyTargetHpPct, dt * 0.42f);
                else
                    _allyDisplayedTrailPct = _allyTargetHpPct;
                _totHpTrailImage.fillAmount = _allyDisplayedTrailPct;
            }
            if (_allyHitFlashTimer > 0f && _totHitFlashOverlay != null)
            {
                _allyHitFlashTimer = Mathf.Max(0f, _allyHitFlashTimer - dt);
                float ap = _allyHitFlashTimer / 0.20f;
                _totHitFlashOverlay.color = new Color(0.86f, 0.98f, 1.0f, ap * 0.78f);
            }
            else if (_totHitFlashOverlay != null && _totHitFlashOverlay.color.a > 0f)
            {
                _totHitFlashOverlay.color = new Color(0.86f, 0.98f, 1.0f, 0f);
            }

            // 2. Tremidinha (animate-hit-shake com amortecimento exponencial + micro-punch de escala)
            if (_shakeContainerRect != null)
            {
                if (_hitShakeTimer > 0f)
                {
                    _hitShakeTimer = Mathf.Max(0f, _hitShakeTimer - dt);
                    float progress = _hitShakeDuration > 0f ? (_hitShakeTimer / _hitShakeDuration) : 0f;
                    float decay = progress * progress; // ease-out quadrático
                    float t = (_hitShakeDuration - _hitShakeTimer) * 58f;
                    float dx = Mathf.Sin(t) * _hitShakeAmplitude * decay;
                    float dy = Mathf.Cos(t * 1.45f) * (_hitShakeAmplitude * 0.45f) * decay;
                    _shakeContainerRect.anchoredPosition = _shakeBaseAnchoredPos + new Vector2(dx, dy);

                    float punch = 1f + 0.026f * decay;
                    _shakeContainerRect.localScale = new Vector3(punch, punch, 1f);
                }
                else
                {
                    _shakeContainerRect.anchoredPosition = _shakeBaseAnchoredPos;
                    _shakeContainerRect.localScale = Vector3.one;
                }
            }

            // 3. Piscar de impacto (animate-hit-flash branco/dourado + borda acendendo) + pulso de perigo <25% HP
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
                float p = _hitFlashDuration > 0f ? (_hitFlashTimer / _hitFlashDuration) : 0f;
                // Piscada rápida dupla (estilo CSS keyframes 0%->45%->100%)
                float blink = Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2.0f)) * p;
                if (_hitFlashOverlayImage != null)
                {
                    Color c = _hitFlashColor;
                    c.a = Mathf.Clamp01(blink * 0.92f + p * 0.35f);
                    _hitFlashOverlayImage.color = c;
                }
                if (_barFrameOutline != null)
                {
                    _barFrameOutline.effectColor = Color.Lerp(BaseGoldOutline, new Color(1f, 0.95f, 0.72f, 1f), p);
                }
            }
            else
            {
                if (_hitFlashOverlayImage != null)
                    _hitFlashOverlayImage.color = new Color(1f, 1f, 1f, 0f);
                if (_barFrameOutline != null)
                {
                    if (_targetHpPct <= 0.25f)
                    {
                        float warn = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8.5f);
                        _barFrameOutline.effectColor = Color.Lerp(BaseGoldOutline, new Color(1f, 0.22f, 0.22f, 1f), warn);
                    }
                    else
                    {
                        _barFrameOutline.effectColor = _isBossStyle ? BaseGoldOutline : new Color(0.66f, 0.64f, 0.62f, 0.85f);
                    }
                }
            }
        }

        private static Sprite LoadSpriteOrTexture(string resourcePath)
        {
            var sp = Resources.Load<Sprite>(resourcePath);
            if (sp != null) return sp;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private void BindTargetPortrait(string targetId, string targetName)
        {
            if (_targetPortrait == null || _targetPortraitRt == null) return;
            string key = (targetId ?? "") + "|" + (targetName ?? "");
            if (_portraitBoundId != key)
            {
                _portraitBoundId = key;
                _targetPortrait.texture = ResolveTargetPortrait(targetId, targetName);
            }
            bool has = _targetPortrait.texture != null;
            _targetPortraitRt.gameObject.SetActive(has);
            if (_levelBadgeBg != null)
            {
                var brt = (RectTransform)_levelBadgeBg.transform;
                brt.anchoredPosition = has ? new Vector2(72f, -4f) : new Vector2(28f, -4f);
            }
        }

        /// <summary>
        /// Retrato do monstro no quadro de alvo/chefe: bestiário por id ou nome, ou
        /// <c>Textures/UI/Bestiary/khardun_lava_crab</c> quando o alvo é o caranguejo de lava
        /// (a entrada do códice vive em fix/crab-alive e entra no merge).
        /// </summary>
        public static Texture2D ResolveTargetPortrait(string targetId, string targetName)
        {
            MonsterBestiaryCodex.EnsureInitialized();
            if (!string.IsNullOrEmpty(targetId))
            {
                var entry = MonsterBestiaryCodex.GetMonster(targetId);
                var tex = LoadBestiaryPortrait(entry);
                if (tex != null) return tex;
                tex = Resources.Load<Texture2D>("Textures/UI/Bestiary/" + targetId);
                if (tex != null) return tex;
            }
            if (!string.IsNullOrEmpty(targetName))
            {
                var all = MonsterBestiaryCodex.AllMonsters;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!string.Equals(all[i].Name, targetName, StringComparison.OrdinalIgnoreCase)) continue;
                    var tex = LoadBestiaryPortrait(all[i]);
                    if (tex != null) return tex;
                }
            }
            if (LooksLikeLavaCrab(targetId, targetName))
                return Resources.Load<Texture2D>("Textures/UI/Bestiary/khardun_lava_crab");
            return null;
        }

        private static Texture2D LoadBestiaryPortrait(BestiaryMonsterEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.PortraitResourcePath)) return null;
            return Resources.Load<Texture2D>(entry.PortraitResourcePath);
        }

        public static bool LooksLikeLavaCrab(string targetId, string targetName)
        {
            string s = ((targetId ?? "") + " " + (targetName ?? "")).ToLowerInvariant();
            return s.Contains("khardun_lava_crab")
                || s.Contains("caranguejo de lava")
                || s.Contains("monster_devorador_crosta")
                || s.Contains("devorador_crosta");
        }

        private static Sprite _circleSprite;
        private static Sprite MakeCircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var cx = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cx) * (y - cx));
                float a = Mathf.Clamp01((cx - 0.6f - d) + 1f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, false);
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
            return _circleSprite;
        }


        private static GameObject CreateWingAccent(Transform parent, string name, bool left)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(left ? 0f : 1f, 0.5f);
            rt.anchorMax = new Vector2(left ? 0f : 1f, 0.5f);
            rt.pivot = new Vector2(left ? 1f : 0f, 0.5f);
            rt.anchoredPosition = new Vector2(left ? -2f : 2f, 0f);
            rt.sizeDelta = new Vector2(16f, 10f);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.78f, 0.64f, 0.34f, 0.88f);
            img.raycastTarget = false;
            return go;
        }

        private static void CreateBarTick(Transform parent, float normX)
        {
            var go = new GameObject($"Tick_{Mathf.RoundToInt(normX * 100)}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(normX, 0f);
            rt.anchorMax = new Vector2(normX, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1.2f, -2f);
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.38f);
            img.raycastTarget = false;
        }

        private static void Stretch(Transform tr, float padX, float padY)
        {
            var rt = (RectTransform)tr;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static void AddShadow(GameObject go)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.92f);
            s.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private static Text CreateLabel(Transform parent, string name, string text, Font font, int fontSize, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch(go.transform, 0f, 0f);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = anchor;
            t.color = color;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
