using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Interface Completa In-Game no Padrão Visual Aion 2 AAA (1920x1080 Responsivo):
    /// 1. Esquerda-Superior: Lista Vertical da Party (1–5 membros) com HP esmeralda, MP azul, ícone de classe/papel e buffs.
    /// 2. Direita-Meio (abaixo do Minimapa): Rastreador de Missão Ativa (◆ História Principal + Diárias/Secundárias).
    /// 3. Inferior-Esquerda: Log Translúcido de Chat, Banter da Tripulação, Combate e Loot em Soberanos.
    /// 4. Inferior-Direita: Medidor de DPS / Dano do Grupo ao vivo (visível em combate, recolhível).
    /// 5. Inferior-Central: Dock Simétrico Icônico — Brasão Losango Central (Nível + TP/Poder), Asas de HP (Esq.) e MP (Dir.),
    ///    4 Tiles de Buff/Combo acima, Linha Mini de Consumíveis/Utilidades, 8 Slots Grandes de Skills 256px e 2 Orbes Laterais [V] / [C].
    /// Suporta carregamento automático de molduras opcionais geradas no Flow em Resources/Textures/UI/hud_header/.
    /// </summary>
    public sealed class AionStyleGameHudOverlay : MonoBehaviour
    {
        private sealed class PartyRowUi
        {
            public GameObject Root;
            public Text RoleBadge;
            public Text NameText;
            public Image HpFill;
            public Image MpFill;
            public Text BuffsText;
            public Button RowButton;
        }

        private sealed class DpsRowUi
        {
            public GameObject Root;
            public Image BarFill;
            public Text NameText;
            public Text ValueText;
        }

        private sealed class ActionSlotUi
        {
            public Button Button;
            public Image BorderBg;
            public RawImage IconImg;
            public Image CooldownOverlay;
            public Text CooldownText;
            public Text CostText;
            public Text HotkeyText;
            public Text LabelText;
            public string TooltipTitle;
            public string TooltipBody;
            public Action OnClick;
        }

        private sealed class BuffTileUi
        {
            public GameObject Root;
            public Image Bg;
            public Text TimerText;
            public Text TagText;
        }

        private GameBootstrapController _ctrl;
        private GameHUDController _hud;
        private Font _font;

        // 1. Lista Vertical da Party (Esquerda)
        private GameObject _partyPanel;
        private Text _partyHeaderText;
        private readonly List<PartyRowUi> _partyRows = new List<PartyRowUi>(5);

        // 2. Rastreador de Missões (Direita, logo abaixo do Minimapa)
        private GameObject _questTrackerPanel;
        private Text _questTitleText;
        private Text _questBodyText;

        // 3. Log / Chat Translúcido (Inferior-Esquerda)
        private GameObject _chatPanel;
        private Text _chatLogText;

        // 4. Medidor de DPS / Dano do Grupo (Inferior-Direita)
        private GameObject _dpsPanel;
        private GameObject _dpsRowsContainer;
        private Text _dpsHeaderTotalText;
        private bool _dpsCollapsed;
        private readonly List<DpsRowUi> _dpsRows = new List<DpsRowUi>(5);
        private float _combatElapsedSeconds;
        private bool _wasInCombat;

        // 5. Dock Simétrico Inferior Central (Estilo Aion 2)
        private GameObject _centerDockRoot;
        private readonly List<BuffTileUi> _buffTiles = new List<BuffTileUi>(4);
        private Image _heroHpFill;
        private Image _heroHpFlashOverlay;
        private Text _heroHpText;
        private Image _heroMpFill;
        private Text _heroMpText;
        private Image _heroTpExpFill;
        private Image _heroExpFill;
        private Text _heroExpText;
        private Text _activeClassBadgeText;
        private Text _centerLevelText;
        private Text _centerTpPowerText;
        private GameSession _lastSession;

        private readonly List<ActionSlotUi> _miniSlots = new List<ActionSlotUi>(8);
        private readonly List<ActionSlotUi> _mainSkillSlots = new List<ActionSlotUi>(8);
        private Text _leftOrbLabel;
        private Text _rightOrbLabel;
        private Button _leftOrbBtn;
        private Button _rightOrbBtn;
        private Action _leftOrbAction;
        private Action _rightOrbAction;

        // Faixa discreta exclusiva da Arena Whitebox (oculta fora do Cenário Branco)
        private GameObject _whiteboxHelperBar;

        // Tooltip rico ao passar o mouse sobre os slots de skills/consumíveis do Dock
        private GameObject _skillTooltipBox;
        private Text _skillTooltipTitle;
        private Text _skillTooltipBody;

        // Animação suave de HP/MP do Herói + Hit Flash
        private float _heroHpTargetPct = 1f;
        private float _heroHpDisplayPct = 1f;
        private float _heroMpTargetPct = 1f;
        private float _heroMpDisplayPct = 1f;
        private int _lastHeroHp = -1;
        private float _heroHitFlashTimer;

        private static readonly Color ObsidianGlass = new Color(0.03f, 0.05f, 0.08f, 0.68f);
        private static readonly Color GoldBorder = new Color(0.76f, 0.62f, 0.34f, 0.86f);
        private static readonly Color SilverBorder = new Color(0.62f, 0.68f, 0.78f, 0.72f);

        public bool IsInitialized { get; private set; }
        public int VisiblePartyRowCount { get; private set; }
        public bool IsDpsMeterVisible => _dpsPanel != null && _dpsPanel.activeSelf;
        public string DisplayedQuestTitle => _questTitleText != null ? _questTitleText.text : "";
        public string DisplayedCenterLevel => _centerLevelText != null ? _centerLevelText.text : "";

        public void Initialize(GameBootstrapController controller, GameHUDController hud, Transform canvasRoot, Font font)
        {
            if (IsInitialized) return;
            _ctrl = controller;
            _hud = hud;
            _font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            BuildPartyListPanel(canvasRoot);
            BuildQuestTrackerPanel(canvasRoot);
            BuildBottomLeftChatLog(canvasRoot);
            BuildBottomRightDpsMeter(canvasRoot);
            BuildBottomCenterAionDock(canvasRoot);

            IsInitialized = true;
            HudSafeArea.Changed -= ApplyRightHudInset;
            HudSafeArea.Changed += ApplyRightHudInset;
            ApplyRightHudInset();
        }

        private void OnDestroy()
        {
            HudSafeArea.Changed -= ApplyRightHudInset;
        }

        private void ApplyRightHudInset()
        {
            float inset = HudSafeArea.RightInset;
            if (_questTrackerPanel != null)
            {
                var rt = (RectTransform)_questTrackerPanel.transform;
                rt.anchoredPosition = new Vector2(-12f - inset, -326f);
            }
            if (_dpsPanel != null)
            {
                var rt = (RectTransform)_dpsPanel.transform;
                rt.anchoredPosition = new Vector2(-12f - inset, 12f);
            }
        }

        // =========================================================================
        // 1. LISTA VERTICAL DA PARTY (ESQUERDA-SUPERIOR, 1–5 MEMBROS)
        // =========================================================================
        private void BuildPartyListPanel(Transform root)
        {
            _partyPanel = CreatePanel(root, "AionPartyListPanel",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(12f, -54f), new Vector2(276f, 246f), new Color(0.03f, 0.04f, 0.07f, 0.44f));

            // Cabeçalho do Grupo + botões compactos [-][+][Grupo]
            var header = CreatePanel(_partyPanel.transform, "PartyHeader",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 24f), new Color(0.04f, 0.06f, 0.11f, 0.72f));
            _partyHeaderText = CreateLabel(header.transform, "PartyHdrTxt", "Grupo (1/5)", 12, FontStyle.Bold,
                new Color(0.88f, 0.92f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.60f, 1f), new Vector2(8f, 0f), Vector2.zero);

            CreateMicroHeaderBtn(header.transform, "−", new Vector2(-70f, 0f), 22f, () => _ctrl?.AdjustPartySize(-1));
            CreateMicroHeaderBtn(header.transform, "+", new Vector2(-45f, 0f), 22f, () => _ctrl?.AdjustPartySize(+1));
            CreateMicroHeaderBtn(header.transform, "⚙", new Vector2(-18f, 0f), 26f, () => _ctrl?.OpenPartyManagementPanel());

            // 5 linhas de membros
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var rowGo = CreatePanel(_partyPanel.transform, $"PartyRow_{i + 1}",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -28f - i * 42f), new Vector2(-4f, 38f), new Color(0.04f, 0.06f, 0.10f, 0.62f));
                var rowBtn = rowGo.AddComponent<Button>();
                rowBtn.targetGraphic = rowGo.GetComponent<Image>();

                // Emblema de classe/papel
                var roleGo = CreatePanel(rowGo.transform, "RoleBadge",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(4f, 0f), new Vector2(28f, 28f), new Color(0.10f, 0.16f, 0.28f, 0.92f));
                var rOut = roleGo.AddComponent<Outline>();
                rOut.effectColor = GoldBorder;
                rOut.effectDistance = new Vector2(1f, -1f);
                var roleTxt = CreateLabel(roleGo.transform, "RoleTxt", "★", 12, FontStyle.Bold,
                    new Color(0.98f, 0.86f, 0.42f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                // Nome do aliado
                var nameTxt = CreateLabel(rowGo.transform, "NameTxt", "Herói", 12, FontStyle.Bold,
                    new Color(0.94f, 0.96f, 1f), TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.52f), new Vector2(0.72f, 1f), new Vector2(38f, 0f), Vector2.zero);
                AddShadow(nameTxt.gameObject);

                // Barra HP Esmeralda
                var hpBg = CreatePanel(rowGo.transform, "HpBg",
                    new Vector2(0f, 0.24f), new Vector2(0.72f, 0.50f), new Vector2(0f, 0.5f),
                    new Vector2(38f, 0f), new Vector2(-38f, 0f), new Color(0.06f, 0.12f, 0.08f, 0.94f));
                var hpFill = CreateFillImage(hpBg.transform, "HpFill", new Color(0.22f, 0.76f, 0.42f, 1f));

                // Barra MP Azul-Ciano
                var mpBg = CreatePanel(rowGo.transform, "MpBg",
                    new Vector2(0f, 0.08f), new Vector2(0.72f, 0.21f), new Vector2(0f, 0.5f),
                    new Vector2(38f, 0f), new Vector2(-38f, 0f), new Color(0.04f, 0.09f, 0.18f, 0.94f));
                var mpFill = CreateFillImage(mpBg.transform, "MpFill", new Color(0.18f, 0.62f, 0.98f, 1f));

                // Buffs / status resumidos à direita da barra (como os mini-ícones +1/+4 do print)
                var buffsTxt = CreateLabel(rowGo.transform, "BuffsTxt", "", 10, FontStyle.Bold,
                    new Color(0.72f, 0.90f, 1f), TextAnchor.MiddleRight,
                    new Vector2(0.72f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-6f, 0f));

                rowBtn.onClick.AddListener(() => OnPartyRowClicked(idx));
                rowGo.SetActive(false);

                _partyRows.Add(new PartyRowUi
                {
                    Root = rowGo,
                    RoleBadge = roleTxt,
                    NameText = nameTxt,
                    HpFill = hpFill,
                    MpFill = mpFill,
                    BuffsText = buffsTxt,
                    RowButton = rowBtn
                });
            }
        }

        private void OnPartyRowClicked(int index)
        {
            if (_ctrl == null || _ctrl.Session == null) return;
            var s = _ctrl.Session;

            // Ao clicar num aliado da lista da Party, FOCA esse aliado para exibir a lifebar dele EM AZUL
            // ao lado da vida do monstro no topo! (Em exploração sem combate, abre a Ficha do aliado.)
            if (s.CurrentMode == GameModeState.FreeRoamArenaCombat && s.ArenaCombat != null)
            {
                var allies = s.ArenaCombat.Combatants.FindAll(c => c.IsPlayerTeam);
                if (index >= 0 && index < allies.Count)
                {
                    _hud?.TargetHeaderHud?.SetFocusedAlly(allies[index].UnitId);
                    _hud?.RefreshAll();
                    return;
                }
            }
            else if (s.CurrentMode == GameModeState.TacticalCombat || s.CurrentMode == GameModeState.PvPArena)
            {
                var squad = s.PlayerSquad;
                if (squad != null && index >= 0 && index < squad.Count)
                {
                    _hud?.TargetHeaderHud?.SetFocusedAlly(squad[index].UnitId);
                    _hud?.RefreshAll();
                    return;
                }
            }

            var squadFallback = s.PlayerSquad;
            if (squadFallback != null && index >= 0 && index < squadFallback.Count)
                _ctrl.OpenCharacterModal(squadFallback[index].UnitId);
        }

        // =========================================================================
        // 2. RASTREADOR DE MISSÃO ATIVA (DIREITA-MEIO, LOGO ABAIXO DO MINIMAPA)
        // =========================================================================
        private void BuildQuestTrackerPanel(Transform root)
        {
            _questTrackerPanel = CreatePanel(root, "AionQuestTrackerPanel",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -326f), new Vector2(216f, 138f), new Color(0.03f, 0.04f, 0.08f, 0.48f));
            var btn = _questTrackerPanel.AddComponent<Button>();
            btn.targetGraphic = _questTrackerPanel.GetComponent<Image>();
            btn.onClick.AddListener(() => _hud?.ToggleTab(HudTab.StoryCampaign));

            var topBar = CreatePanel(_questTrackerPanel.transform, "QuestAccentLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), new Color(0.96f, 0.56f, 0.22f, 0.85f));
            topBar.GetComponent<Image>().raycastTarget = false;

            _questTitleText = CreateLabel(_questTrackerPanel.transform, "QuestTitle", "◆ Crônicas de ANU", 12, FontStyle.Bold,
                new Color(1.0f, 0.72f, 0.34f), TextAnchor.UpperLeft,
                new Vector2(0f, 0.74f), new Vector2(1f, 1f), new Vector2(8f, 0f), new Vector2(-8f, -6f));
            AddShadow(_questTitleText.gameObject);

            _questBodyText = CreateLabel(_questTrackerPanel.transform, "QuestBody", "Explore o mundo...", 11, FontStyle.Normal,
                new Color(0.88f, 0.91f, 0.96f), TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0.74f), new Vector2(8f, 6f), new Vector2(-8f, -2f));
            AddShadow(_questBodyText.gameObject);
        }

        // =========================================================================
        // 3. CHAT / LOG TRANSLÚCIDO (INFERIOR-ESQUERDA, IGUAL AO PRINT)
        // =========================================================================
        private void BuildBottomLeftChatLog(Transform root)
        {
            _chatPanel = CreatePanel(root, "AionBottomLeftChatLog",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(12f, 12f), new Vector2(410f, 152f), new Color(0.02f, 0.03f, 0.06f, 0.42f));
            _chatPanel.GetComponent<Image>().raycastTarget = false;

            _chatLogText = CreateLabel(_chatPanel.transform, "ChatLogTxt", "", 12, FontStyle.Normal,
                new Color(0.92f, 0.90f, 0.86f), TextAnchor.LowerLeft,
                Vector2.zero, Vector2.one, new Vector2(8f, 6f), new Vector2(-8f, -6f));
            AddShadow(_chatLogText.gameObject);
        }

        // =========================================================================
        // 4. MEDIDOR DE DPS / DANO DO GRUPO (INFERIOR-DIREITA, IGUAL AO PRINT)
        // =========================================================================
        private void BuildBottomRightDpsMeter(Transform root)
        {
            _dpsPanel = CreatePanel(root, "AionBottomRightDpsMeter",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 12f), new Vector2(286f, 154f), new Color(0.03f, 0.05f, 0.08f, 0.68f));
            var outl = _dpsPanel.AddComponent<Outline>();
            outl.effectColor = new Color(0.32f, 0.54f, 0.72f, 0.45f);
            outl.effectDistance = new Vector2(1f, -1f);

            var hdr = CreatePanel(_dpsPanel.transform, "DpsHeader",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 26f), new Color(0.05f, 0.09f, 0.16f, 0.85f));
            _dpsHeaderTotalText = CreateLabel(hdr.transform, "DpsTotal", "DANO DO GRUPO · 0 DPS", 12, FontStyle.Bold,
                new Color(0.45f, 0.86f, 1.0f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.84f, 1f), new Vector2(8f, 0f), Vector2.zero);

            CreateMicroHeaderBtn(hdr.transform, "−", new Vector2(-16f, 0f), 22f, () =>
            {
                _dpsCollapsed = !_dpsCollapsed;
                if (_dpsRowsContainer != null) _dpsRowsContainer.SetActive(!_dpsCollapsed);
            });

            _dpsRowsContainer = new GameObject("DpsRows", typeof(RectTransform));
            _dpsRowsContainer.transform.SetParent(_dpsPanel.transform, false);
            var crt = (RectTransform)_dpsRowsContainer.transform;
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(6f, 6f);
            crt.offsetMax = new Vector2(-6f, -30f);

            Color[] barColors =
            {
                new Color(0.76f, 0.46f, 0.18f, 0.88f),
                new Color(0.24f, 0.62f, 0.76f, 0.88f),
                new Color(0.24f, 0.72f, 0.46f, 0.88f),
                new Color(0.56f, 0.34f, 0.78f, 0.88f),
                new Color(0.74f, 0.26f, 0.36f, 0.88f)
            };

            for (int i = 0; i < 5; i++)
            {
                var rowGo = CreatePanel(_dpsRowsContainer.transform, $"DpsRow_{i + 1}",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -i * 23f), new Vector2(0f, 20f), new Color(0.08f, 0.10f, 0.14f, 0.80f));
                var fill = CreateFillImage(rowGo.transform, "Fill", barColors[i]);
                var nameT = CreateLabel(rowGo.transform, "Name", "", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(6f, 0f), Vector2.zero);
                AddShadow(nameT.gameObject);
                var valT = CreateLabel(rowGo.transform, "Val", "", 11, FontStyle.Bold, new Color(0.98f, 0.94f, 0.80f), TextAnchor.MiddleRight,
                    new Vector2(0.52f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-6f, 0f));
                AddShadow(valT.gameObject);

                rowGo.SetActive(false);
                _dpsRows.Add(new DpsRowUi { Root = rowGo, BarFill = fill, NameText = nameT, ValueText = valT });
            }

            _dpsPanel.SetActive(false);
        }

        // =========================================================================
        // 5. DOCK SIMÉTRICO INFERIOR CENTRAL (AION 2 CENTERPIECE!)
        // =========================================================================
        private void BuildBottomCenterAionDock(Transform root)
        {
            _centerDockRoot = new GameObject("AionBottomCenterDock", typeof(RectTransform));
            _centerDockRoot.transform.SetParent(root, false);
            var drt = (RectTransform)_centerDockRoot.transform;
            drt.anchorMin = new Vector2(0.5f, 0f);
            drt.anchorMax = new Vector2(0.5f, 0f);
            drt.pivot = new Vector2(0.5f, 0f);
            drt.anchoredPosition = new Vector2(0f, 10f);
            drt.sizeDelta = new Vector2(760f, 168f);

            // Arte opcional do Google Flow p/ a moldura das asas
            var wingArt = LoadHudSprite("Textures/UI/hud_header/hud_action_wing_frame");
            if (wingArt != null)
            {
                var artGo = new GameObject("AionWingArtBg", typeof(RectTransform), typeof(Image));
                artGo.transform.SetParent(_centerDockRoot.transform, false);
                var artRt = (RectTransform)artGo.transform;
                artRt.anchorMin = Vector2.zero;
                artRt.anchorMax = new Vector2(1f, 0.78f);
                artRt.offsetMin = new Vector2(-18f, -6f);
                artRt.offsetMax = new Vector2(18f, 6f);
                var artImg = artGo.GetComponent<Image>();
                artImg.sprite = wingArt;
                artImg.raycastTarget = false;
            }

            // A. Faixa de 4 Tiles de Buff / Cooldown / Combo no topo central (igual aos 4 ícones 11/16/18/1min do print!)
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * 44f;
                var tileGo = CreatePanel(_centerDockRoot.transform, $"BuffTile_{i}",
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(x, -2f), new Vector2(38f, 38f), new Color(0.08f, 0.14f, 0.24f, 0.88f));
                var tout = tileGo.AddComponent<Outline>();
                tout.effectColor = new Color(0.45f, 0.76f, 0.98f, 0.85f);
                tout.effectDistance = new Vector2(1.1f, -1.1f);
                var timerTxt = CreateLabel(tileGo.transform, "Timer", "", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0.34f), Vector2.one, Vector2.zero, Vector2.zero);
                AddShadow(timerTxt.gameObject);
                var tagTxt = CreateLabel(tileGo.transform, "Tag", "", 8, FontStyle.Bold, new Color(0.86f, 0.94f, 1f), TextAnchor.LowerCenter,
                    Vector2.zero, new Vector2(1f, 0.42f), Vector2.zero, new Vector2(0f, 2f));
                tileGo.SetActive(false);
                _buffTiles.Add(new BuffTileUi { Root = tileGo, Bg = tileGo.GetComponent<Image>(), TimerText = timerTxt, TagText = tagTxt });
            }

            // B. Asas Simétricas de Vida (Esquerda) e Mana (Direita)
            // Asa Esquerda: HP Carmesim
            var hpFrame = CreatePanel(_centerDockRoot.transform, "HeroHpWingFrame",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0f),
                new Vector2(-38f, 92f), new Vector2(248f, 19f), new Color(0.11f, 0.03f, 0.04f, 0.94f));
            var hpOut = hpFrame.AddComponent<Outline>();
            hpOut.effectColor = GoldBorder;
            hpOut.effectDistance = new Vector2(1.1f, -1.1f);
            _heroHpFill = CreateFillImage(hpFrame.transform, "HpFill", new Color(0.84f, 0.16f, 0.19f, 1f));
            // Overlay de flash quando o herói toma dano
            var hpFlashGo = CreatePanel(hpFrame.transform, "HpHitFlash", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(1f, 0.92f, 0.82f, 0f));
            _heroHpFlashOverlay = hpFlashGo.GetComponent<Image>();
            _heroHpFlashOverlay.raycastTarget = false;
            _heroHpText = CreateLabel(hpFrame.transform, "HpTxt", "100 / 100", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleRight,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-10f, 0f));
            AddShadow(_heroHpText.gameObject);

            // Asa Direita: MP Azul-Ciano
            var mpFrame = CreatePanel(_centerDockRoot.transform, "HeroMpWingFrame",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(38f, 92f), new Vector2(248f, 19f), new Color(0.03f, 0.08f, 0.16f, 0.94f));
            var mpOut = mpFrame.AddComponent<Outline>();
            mpOut.effectColor = new Color(0.32f, 0.68f, 0.94f, 0.86f);
            mpOut.effectDistance = new Vector2(1.1f, -1.1f);
            _heroMpFill = CreateFillImage(mpFrame.transform, "MpFill", new Color(0.14f, 0.60f, 0.96f, 1f));
            _heroMpText = CreateLabel(mpFrame.transform, "MpTxt", "40 / 40", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-6f, 0f));
            AddShadow(_heroMpText.gameObject);

            // Barra fina Dourada de TP correndo sob as asas
            var tpFrame = CreatePanel(_centerDockRoot.transform, "HeroTpExpStrip",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 86f), new Vector2(560f, 4f), new Color(0.06f, 0.06f, 0.09f, 0.90f));
            _heroTpExpFill = CreateFillImage(tpFrame.transform, "TpExpFill", new Color(0.95f, 0.78f, 0.28f, 0.96f));

            // Etiqueta limpa da Classe Ativa do Personagem Principal (logo acima das asas!)
            var classBadge = CreatePanel(_centerDockRoot.transform, "ActiveClassBadge",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 114f), new Vector2(210f, 18f), new Color(0.03f, 0.05f, 0.10f, 0.78f));
            classBadge.GetComponent<Image>().raycastTarget = false;
            var cbOut = classBadge.AddComponent<Outline>();
            cbOut.effectColor = new Color(0.76f, 0.62f, 0.34f, 0.65f);
            cbOut.effectDistance = new Vector2(1f, -1f);
            _activeClassBadgeText = CreateLabel(classBadge.transform, "ClassTxt", "✦ HERDEIRO DE ANU", 10, FontStyle.Bold,
                new Color(0.98f, 0.86f, 0.44f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddShadow(_activeClassBadgeText.gameObject);

            // Barra dedicada de EXP na base do Dock (sempre visível para acompanhar evolução Lv.1 → 100!)
            var expFrame = CreatePanel(_centerDockRoot.transform, "HeroExpBottomBar",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, -10f), new Vector2(560f, 9f), new Color(0.04f, 0.05f, 0.10f, 0.92f));
            var expOut = expFrame.AddComponent<Outline>();
            expOut.effectColor = new Color(0.55f, 0.45f, 0.88f, 0.55f);
            expOut.effectDistance = new Vector2(1f, -1f);
            _heroExpFill = CreateFillImage(expFrame.transform, "ExpFill", new Color(0.54f, 0.36f, 0.96f, 0.96f));
            _heroExpText = CreateLabel(expFrame.transform, "ExpTxt", "EXP 0 / 90 (0%)", 8, FontStyle.Bold,
                new Color(0.92f, 0.90f, 1f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddShadow(_heroExpText.gameObject);

            // C. Linha Superior Mini-Slots (8 slots compactos 32x32: 4 à esquerda + 4 à direita do Brasão!)
            for (int i = 0; i < 8; i++)
            {
                bool left = i < 4;
                int localIdx = left ? i : (i - 4);
                float x = left ? (-196f + localIdx * 38f) : (82f + localIdx * 38f);
                _miniSlots.Add(CreateActionSlot(_centerDockRoot.transform, $"MiniSlot_{i}",
                    new Vector2(x, 52f), new Vector2(34f, 32f), left ? $"F{i + 1}" : $"N{localIdx + 1}", 9, false));
            }

            // D. Linha Principal de Skills (8 slots grandes 52x50: 4 à esquerda + 4 à direita do Brasão!)
            string[] mainKeys = { "1", "2", "3", "4", "5", "6", "7", "8" };
            for (int i = 0; i < 8; i++)
            {
                bool left = i < 4;
                int localIdx = left ? i : (i - 4);
                float x = left ? (-244f + localIdx * 56f) : (76f + localIdx * 56f);
                _mainSkillSlots.Add(CreateActionSlot(_centerDockRoot.transform, $"MainSkill_{i}",
                    new Vector2(x, 0f), new Vector2(52f, 50f), mainKeys[i], 10, true));
            }

            // E. 2 Orbes Laterais Circulares ([V] Esquerda: Esquiva/Pausa · [C] Direita: Ficha/Recuar)
            BuildSideOrb(_centerDockRoot.transform, "LeftSideOrb", new Vector2(-306f, 4f), "V", "PAUSA",
                new Color(0.12f, 0.42f, 0.36f, 0.92f), out _leftOrbBtn, out _leftOrbLabel, () => _leftOrbAction?.Invoke());
            BuildSideOrb(_centerDockRoot.transform, "RightSideOrb", new Vector2(306f, 4f), "C", "FICHA",
                new Color(0.18f, 0.28f, 0.48f, 0.92f), out _rightOrbBtn, out _rightOrbLabel, () => _rightOrbAction?.Invoke());

            // F. BRASÃO LOSANGO CENTRAL (Nível + TP/Poder — por cima das asas para fechar a simetria!)
            BuildCenterDiamondCrest(_centerDockRoot.transform);

            // G. Mini-barra de teste exclusiva da Arena Whitebox (oculta durante o jogo normal!)
            BuildWhiteboxHelperStrip(_centerDockRoot.transform);

            // H. Tooltip flutuante rico ao passar o mouse nos slots de skills/consumíveis
            _skillTooltipBox = CreatePanel(_centerDockRoot.transform, "DockSkillTooltip",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 36f), new Vector2(360f, 64f), new Color(0.03f, 0.05f, 0.10f, 0.94f));
            var ttOut = _skillTooltipBox.AddComponent<Outline>();
            ttOut.effectColor = GoldBorder;
            ttOut.effectDistance = new Vector2(1.2f, -1.2f);
            _skillTooltipBox.GetComponent<Image>().raycastTarget = false;

            _skillTooltipTitle = CreateLabel(_skillTooltipBox.transform, "TtTitle", "", 13, FontStyle.Bold,
                new Color(1f, 0.86f, 0.42f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.52f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, -2f));
            _skillTooltipBody = CreateLabel(_skillTooltipBox.transform, "TtBody", "", 11, FontStyle.Normal,
                new Color(0.86f, 0.92f, 1f), TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0.54f), new Vector2(10f, 4f), new Vector2(-10f, 0f));
            _skillTooltipBox.SetActive(false);
        }

        private void BuildCenterDiamondCrest(Transform parent)
        {
            var holder = new GameObject("CenterDiamondCrest", typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            var hrt = (RectTransform)holder.transform;
            hrt.anchorMin = new Vector2(0.5f, 0f);
            hrt.anchorMax = new Vector2(0.5f, 0f);
            hrt.pivot = new Vector2(0.5f, 0f);
            hrt.anchoredPosition = new Vector2(0f, 34f);
            hrt.sizeDelta = new Vector2(82f, 82f);

            var flowCrest = LoadHudSprite("Textures/UI/hud_header/hud_center_diamond_crest");
            if (flowCrest != null)
            {
                var artGo = new GameObject("FlowCrestImg", typeof(RectTransform), typeof(Image));
                artGo.transform.SetParent(holder.transform, false);
                var artRt = (RectTransform)artGo.transform;
                artRt.anchorMin = Vector2.zero;
                artRt.anchorMax = Vector2.one;
                artRt.offsetMin = new Vector2(-6f, -6f);
                artRt.offsetMax = new Vector2(6f, 6f);
                var img = artGo.GetComponent<Image>();
                img.sprite = flowCrest;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            else
            {
                // Losango procedural elegante rotacionado 45° (Obsidiana + Prata/Ouro)
                var diamond = CreatePanel(holder.transform, "DiamondBg",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(58f, 58f), new Color(0.06f, 0.09f, 0.14f, 0.98f));
                diamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var dOut = diamond.AddComponent<Outline>();
                dOut.effectColor = new Color(0.84f, 0.88f, 0.96f, 0.92f);
                dOut.effectDistance = new Vector2(2f, -2f);

                var inner = CreatePanel(diamond.transform, "DiamondInner",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(46f, 46f), new Color(0.11f, 0.15f, 0.24f, 0.96f));
                var iOut = inner.AddComponent<Outline>();
                iOut.effectColor = GoldBorder;
                iOut.effectDistance = new Vector2(1.2f, -1.2f);
            }

            // Botão clicável no Brasão abre a Ficha do Personagem
            var crestBtn = holder.AddComponent<Button>();
            crestBtn.onClick.AddListener(() => _ctrl?.ToggleCharacterModal());

            _centerLevelText = CreateLabel(holder.transform, "CenterLvTxt", "1", 21, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.34f), new Vector2(1f, 0.86f), Vector2.zero, Vector2.zero);
            AddShadow(_centerLevelText.gameObject);

            _centerTpPowerText = CreateLabel(holder.transform, "CenterTpTxt", "TP 0", 10, FontStyle.Bold,
                new Color(0.45f, 0.92f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.04f), new Vector2(1f, 0.36f), Vector2.zero, Vector2.zero);
            AddShadow(_centerTpPowerText.gameObject);
        }

        private void BuildSideOrb(Transform parent, string name, Vector2 pos, string keyTag, string label, Color tint,
            out Button btn, out Text labelTxt, Action onClick)
        {
            var orb = CreatePanel(parent, name,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                pos, new Vector2(54f, 54f), tint);

            var flowOrb = LoadHudSprite("Textures/UI/hud_header/hud_side_orb_frame");
            if (flowOrb != null)
            {
                orb.GetComponent<Image>().sprite = flowOrb;
                orb.GetComponent<Image>().color = Color.white;
            }
            else
            {
                var outl = orb.AddComponent<Outline>();
                outl.effectColor = GoldBorder;
                outl.effectDistance = new Vector2(1.6f, -1.6f);
            }

            btn = orb.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            labelTxt = CreateLabel(orb.transform, "OrbLbl", label, 9, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.24f), new Vector2(1f, 0.92f), new Vector2(2f, 0f), new Vector2(-2f, 0f));
            AddShadow(labelTxt.gameObject);

            var keyBg = CreatePanel(orb.transform, "KeyBadge",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 2f), new Vector2(20f, 16f), new Color(0.05f, 0.07f, 0.11f, 0.95f));
            CreateLabel(keyBg.transform, "KeyTxt", keyTag, 10, FontStyle.Bold, new Color(1f, 0.88f, 0.45f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private void BuildWhiteboxHelperStrip(Transform parent)
        {
            _whiteboxHelperBar = CreatePanel(parent, "WhiteboxSandboxStrip",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(460f, 26f), new Color(0.06f, 0.10f, 0.18f, 0.82f));
            var hl = _whiteboxHelperBar.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(4, 4, 2, 2);
            hl.spacing = 4f;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            CreateStripBtn(_whiteboxHelperBar.transform, "Cubo +3m", () => _ctrl?.TeleportLeaderToWhiteboxCubeHill(6.8f, 2.5f, "Colina Cubo Leste (+3.0m)"));
            CreateStripBtn(_whiteboxHelperBar.transform, "Torre +4.5m", () => _ctrl?.TeleportLeaderToWhiteboxCubeHill(-7.5f, 6.5f, "Torre Cubo Alta (+4.5m)"));
            CreateStripBtn(_whiteboxHelperBar.transform, "Monk / Espada", () => _ctrl?.ToggleArenaLeaderMonkMode());
            CreateStripBtn(_whiteboxHelperBar.transform, "Reset 3 Monstros", () => _ctrl?.EnterWhiteboxCombatTestArena());
            _whiteboxHelperBar.SetActive(false);
        }

        private ActionSlotUi CreateActionSlot(Transform parent, string name, Vector2 anchoredPos, Vector2 size, string hotkey, int fontSize, bool showLabel)
        {
            var go = CreatePanel(parent, name,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                anchoredPos, size, new Color(0.06f, 0.09f, 0.15f, 0.92f));
            var outl = go.AddComponent<Outline>();
            outl.effectColor = SilverBorder;
            outl.effectDistance = new Vector2(1.1f, -1.1f);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(go.transform, false);
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(2f, 2f);
            irt.offsetMax = new Vector2(-2f, -2f);
            var rawImg = iconGo.GetComponent<RawImage>();
            rawImg.raycastTarget = false;

            // Sombra escura na base para legibilidade do nome curto
            var gradGo = CreatePanel(go.transform, "BottomShade",
                new Vector2(0f, 0f), new Vector2(1f, 0.36f), new Vector2(0.5f, 0f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.06f, 0.68f));
            gradGo.GetComponent<Image>().raycastTarget = false;
            gradGo.SetActive(showLabel);

            // Cortina visual de Cooldown / Bloqueio por Nível (escurece de cima para baixo conforme o CD zera!)
            var cdGo = new GameObject("CooldownOverlay", typeof(RectTransform), typeof(Image));
            cdGo.transform.SetParent(go.transform, false);
            var cdrt = (RectTransform)cdGo.transform;
            cdrt.anchorMin = Vector2.zero;
            cdrt.anchorMax = Vector2.one;
            cdrt.offsetMin = new Vector2(2f, 2f);
            cdrt.offsetMax = new Vector2(-2f, -2f);
            var cdImg = cdGo.GetComponent<Image>();
            cdImg.color = new Color(0.02f, 0.03f, 0.07f, 0.78f);
            cdImg.type = Image.Type.Filled;
            cdImg.fillMethod = Image.FillMethod.Vertical;
            cdImg.fillOrigin = (int)Image.OriginVertical.Bottom;
            cdImg.fillAmount = 0f;
            cdImg.raycastTarget = false;

            var cdTxt = CreateLabel(go.transform, "CooldownTxt", "", showLabel ? 14 : 10, FontStyle.Bold,
                new Color(1f, 0.88f, 0.42f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddShadow(cdTxt.gameObject);

            var costTxt = CreateLabel(go.transform, "CostTxt", "", 8, FontStyle.Bold,
                new Color(0.45f, 0.88f, 1f), TextAnchor.UpperRight,
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-3f, -2f));
            AddShadow(costTxt.gameObject);

            var keyTxt = CreateLabel(go.transform, "Hotkey", hotkey, 9, FontStyle.Bold, new Color(1f, 0.90f, 0.56f), TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(3f, 0f), new Vector2(0f, -2f));
            AddShadow(keyTxt.gameObject);

            var lblTxt = CreateLabel(go.transform, "Label", "", fontSize, FontStyle.Bold, Color.white, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, 0f));
            AddShadow(lblTxt.gameObject);

            var slot = new ActionSlotUi
            {
                Button = go.AddComponent<Button>(),
                BorderBg = go.GetComponent<Image>(),
                IconImg = rawImg,
                CooldownOverlay = cdImg,
                CooldownText = cdTxt,
                CostText = costTxt,
                HotkeyText = keyTxt,
                LabelText = lblTxt
            };
            slot.Button.onClick.AddListener(() =>
            {
                GameAudioManager.PlaySfxGlobal(GameSfxKind.UiClick);
                slot.OnClick?.Invoke();
            });

            var trigger = go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowSkillTooltip(slot));
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideSkillTooltip());
            trigger.triggers.Add(enter);
            trigger.triggers.Add(exit);
            return slot;
        }

        private void ShowSkillTooltip(ActionSlotUi slot)
        {
            if (_skillTooltipBox == null || slot == null || string.IsNullOrEmpty(slot.TooltipTitle)) return;
            _skillTooltipTitle.text = $"[{slot.HotkeyText.text}]  {slot.TooltipTitle}";
            _skillTooltipBody.text = slot.TooltipBody ?? "";
            _skillTooltipBox.SetActive(true);
        }

        private void HideSkillTooltip()
        {
            if (_skillTooltipBox != null) _skillTooltipBox.SetActive(false);
        }

        // =========================================================================
        // ATUALIZAÇÃO EM TEMPO REAL (CHAMADA PELO GameHUDController.RefreshAll)
        // =========================================================================
        public void Refresh(GameSession session)
        {
            if (!IsInitialized || session == null) return;
            _lastSession = session;

            bool isFreeArena = session.CurrentMode == GameModeState.FreeRoamArenaCombat && session.ArenaCombat != null;
            bool isTactical = session.CurrentMode == GameModeState.TacticalCombat || session.CurrentMode == GameModeState.PvPArena;
            bool inCombat = isFreeArena || isTactical;
            bool hideForStarOrOrbital = session.CurrentMode == GameModeState.StarMap || session.CurrentMode == GameModeState.OrbitalCombat;

            if (_centerDockRoot != null) _centerDockRoot.SetActive(!hideForStarOrOrbital);
            if (_partyPanel != null) _partyPanel.SetActive(!hideForStarOrOrbital);
            if (_questTrackerPanel != null) _questTrackerPanel.SetActive(!hideForStarOrOrbital);
            if (_whiteboxHelperBar != null) _whiteboxHelperBar.SetActive(session.IsWhiteboxSandboxArena);

            if (inCombat)
            {
                if (!_wasInCombat) _combatElapsedSeconds = 0.5f;
                _wasInCombat = true;
            }
            else
            {
                _wasInCombat = false;
            }

            RefreshPartyList(session, isFreeArena, isTactical);
            RefreshQuestTracker(session);
            RefreshBottomLeftChat(session);
            RefreshDpsMeter(session, isFreeArena, isTactical);
            RefreshCenterDock(session, isFreeArena, isTactical);
        }

        private void RefreshPartyList(GameSession session, bool isFreeArena, bool isTactical)
        {
            VisiblePartyRowCount = 0;
            if (isFreeArena && session.ArenaCombat != null)
            {
                var allies = session.ArenaCombat.Combatants.FindAll(c => c.IsPlayerTeam);
                if (_partyHeaderText != null) _partyHeaderText.text = $"Grupo ({allies.Count}/5)";
                for (int i = 0; i < _partyRows.Count; i++)
                {
                    var row = _partyRows[i];
                    if (i >= allies.Count) { row.Root.SetActive(false); continue; }
                    var a = allies[i];
                    row.Root.SetActive(true);
                    VisiblePartyRowCount++;
                    bool isLeader = a.UnitId == session.ArenaLeaderUnitId;
                    row.RoleBadge.text = isLeader ? "★" : RoleGlyph(a.Role);
                    row.NameText.text = isLeader ? $"★ {a.Name}" : a.Name;
                    row.NameText.color = a.IsAlive ? new Color(0.94f, 0.96f, 1f) : new Color(0.55f, 0.36f, 0.38f);
                    row.HpFill.fillAmount = a.MaxHp > 0 ? Mathf.Clamp01((float)a.CurrentHp / a.MaxHp) : 0f;
                    row.MpFill.fillAmount = a.MaxMp > 0 ? Mathf.Clamp01((float)a.CurrentMp / a.MaxMp) : 0f;
                    int statusCount = (a.Statuses != null ? a.Statuses.Count : 0) + (a.UtsusemiShadows > 0 ? 1 : 0) + (a.QuantumRollback.IsActive ? 1 : 0);
                    row.BuffsText.text = statusCount > 0 ? $"+{statusCount}" : $"TP {a.Tp / 100}";
                }
                return;
            }

            var squad = session.PlayerSquad;
            int count = squad != null ? Math.Min(5, squad.Count) : 0;
            if (_partyHeaderText != null) _partyHeaderText.text = $"Grupo ({count}/5)";
            for (int i = 0; i < _partyRows.Count; i++)
            {
                var row = _partyRows[i];
                if (i >= count) { row.Root.SetActive(false); continue; }
                var u = squad[i];
                row.Root.SetActive(true);
                VisiblePartyRowCount++;
                row.RoleBadge.text = i == 0 ? "★" : "✦";
                row.NameText.text = i == 0 ? $"★ {u.Name}" : u.Name;
                row.NameText.color = u.IsAlive ? new Color(0.94f, 0.96f, 1f) : new Color(0.55f, 0.36f, 0.38f);
                row.HpFill.fillAmount = u.MaxHp > 0 ? Mathf.Clamp01((float)u.CurrentHp / u.MaxHp) : 0f;
                row.MpFill.fillAmount = u.MaxMp > 0 ? Mathf.Clamp01((float)u.CurrentMp / u.MaxMp) : 0f;
                int buffs = u.Statuses != null ? u.Statuses.Count : 0;
                row.BuffsText.text = isTactical ? $"CT {(int)u.ChargeTime}%" : (buffs > 0 ? $"+{buffs}" : $"Nv.{u.Level}");
            }
        }

        private void RefreshQuestTracker(GameSession session)
        {
            if (_questTitleText == null || _questBodyText == null) return;
            var ch = session.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(session.MainStory) : null;
            if (ch != null)
            {
                _questTitleText.text = $"◆ {ch.ActLabel}: {ch.Title}";
                var (curr, req, ready) = MainStoryChroniclesCatalog.GetChapterProgress(
                    session.MainStory, session.GetHighestBaseUpgradeLevel(), session.Story.VisitedPlanetIds);
                string fragInfo = !string.IsNullOrEmpty(ch.SwordFragmentName)
                    ? $"\n• Fragmento: {ch.SwordFragmentName}"
                    : "";
                string dailyInfo = session.DailyMissions != null
                    ? $"\n• Diárias: {session.DailyMissions.ClaimedCountToday}/{session.DailyMissions.TodayMissions.Count} (Pó: {session.CrystalDust})"
                    : "";
                _questBodyText.text = $"• Mundo: {ch.WorldName}\n• Progresso: {curr}/{req}{(ready ? " [PRONTO!]" : "")}{fragInfo}{dailyInfo}";
            }
            else
            {
                _questTitleText.text = "◆ Crônicas de ANU";
                _questBodyText.text = $"• Planeta: {session.ActivePlanet?.Name}\n• Soberanos: {session.Inventory.Gold:N0}\n• Pó de Cristal: {session.CrystalDust}";
            }
        }

        private void RefreshBottomLeftChat(GameSession session)
        {
            if (_chatLogText == null || session.RecentLogs == null) return;
            int total = session.RecentLogs.Count;
            int take = Math.Min(7, total);
            if (take <= 0)
            {
                _chatLogText.text = "";
                return;
            }

            var lines = new List<string>(take);
            for (int i = total - take; i < total; i++)
            {
                string raw = session.RecentLogs[i] ?? "";
                string hex = "#D8DCE6";
                if (raw.Contains("CRÍTICO") || raw.Contains("CABECA") || raw.Contains("⚠")) hex = "#FF8B7A";
                else if (raw.Contains("MAGIC BURST") || raw.Contains("SKILLCHAIN") || raw.Contains("COMBO")) hex = "#78E4FF";
                else if (raw.Contains("Soberano") || raw.Contains("Cristal") || raw.Contains("★")) hex = "#FFD972";
                else if (raw.Contains("\"") || raw.Contains(":")) hex = "#F2CFA2";
                lines.Add($"<color={hex}>{raw}</color>");
            }
            _chatLogText.text = string.Join("\n", lines);
        }

        private void RefreshDpsMeter(GameSession session, bool isFreeArena, bool isTactical)
        {
            if (_dpsPanel == null) return;
            if (!isFreeArena)
            {
                _dpsPanel.SetActive(false);
                return;
            }

            _dpsPanel.SetActive(true);
            var allies = session.ArenaCombat.Combatants.FindAll(c => c.IsPlayerTeam);
            allies.Sort((a, b) => b.TotalDamageDealt.CompareTo(a.TotalDamageDealt));

            int totalDmg = 0;
            int topDmg = 1;
            for (int i = 0; i < allies.Count; i++)
            {
                totalDmg += Math.Max(0, allies[i].TotalDamageDealt);
                if (allies[i].TotalDamageDealt > topDmg) topDmg = allies[i].TotalDamageDealt;
            }

            float elapsed = Mathf.Max(1f, _combatElapsedSeconds);
            float totalDps = totalDmg / elapsed;
            if (_dpsHeaderTotalText != null)
                _dpsHeaderTotalText.text = $"DANO DO GRUPO · {FormatCompactNumber(totalDps)} DPS";

            for (int i = 0; i < _dpsRows.Count; i++)
            {
                var row = _dpsRows[i];
                if (i >= allies.Count) { row.Root.SetActive(false); continue; }
                var a = allies[i];
                row.Root.SetActive(true);
                float pct = topDmg > 0 ? Mathf.Clamp01((float)a.TotalDamageDealt / topDmg) : 0f;
                float dps = a.TotalDamageDealt / elapsed;
                row.BarFill.fillAmount = Math.Max(0.05f, pct);
                row.NameText.text = a.Name;
                row.ValueText.text = $"{FormatCompactNumber(dps)}/s  ({FormatCompactNumber(a.TotalDamageDealt)})";
            }
        }

        private void RefreshCenterDock(GameSession session, bool isFreeArena, bool isTactical)
        {
            // 1. Vitais do Herói (Asas HP/MP + Brasão Central Nível/TP + Barra dedicada de EXP)
            int curHp, maxHp, curMp, maxMp, heroLv, tpValue;
            string heroClassId = "";
            CombatUnitState activeUnit = isTactical
                ? (session.Combat.Units.Find(u => u.UnitId == _ctrl?.ActiveCombatUnitId && u.IsAlive) ?? (session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : null))
                : (session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : null);

            if (isFreeArena && session.ArenaCombat != null)
            {
                var hero = session.ArenaCombat.Get(session.ArenaLeaderUnitId)
                           ?? session.ArenaCombat.Combatants.Find(c => c.IsPlayerTeam);
                curHp = hero != null ? hero.CurrentHp : 1;
                maxHp = hero != null ? Math.Max(1, hero.MaxHp) : 1;
                curMp = hero != null ? hero.CurrentMp : 0;
                maxMp = hero != null ? Math.Max(1, hero.MaxMp) : 1;
                heroLv = activeUnit != null ? Math.Max(1, activeUnit.Level) : (hero != null ? Math.Max(1, hero.Level) : 1);
                tpValue = hero != null ? hero.Tp : 0;
                heroClassId = ClassSkillBarAndCooldownSystem.ResolveEffectiveClassId(activeUnit, hero?.ArcanaClassId);

                RefreshArenaBuffTiles(session.ArenaCombat, hero);
            }
            else
            {
                curHp = activeUnit != null ? activeUnit.CurrentHp : 1;
                maxHp = activeUnit != null ? Math.Max(1, activeUnit.MaxHp) : 1;
                curMp = activeUnit != null ? activeUnit.CurrentMp : 0;
                maxMp = activeUnit != null ? Math.Max(1, activeUnit.MaxMp) : 1;
                heroLv = activeUnit != null ? Math.Max(1, activeUnit.Level) : 1;
                tpValue = activeUnit != null ? (int)(activeUnit.ChargeTime * 30f) : 0;
                heroClassId = ClassSkillBarAndCooldownSystem.ResolveEffectiveClassId(activeUnit);

                RefreshStandardBuffTiles(activeUnit);
            }

            // REGRA ABSOLUTA: SOMENTE habilidades conectadas à classe ativa do personagem principal (com Cooldown real!)
            BindActiveClassSkillsToDock(session, activeUnit, isFreeArena, isTactical);

            // Atualiza Barra de EXP dedicada
            if (activeUnit != null)
            {
                int expNeeded = Math.Max(1, ExperienceSystem.XpForNextLevel(activeUnit.Level));
                float expPct = Mathf.Clamp01((float)activeUnit.Experience / expNeeded);
                if (_heroExpFill != null) _heroExpFill.fillAmount = expPct;
                if (_heroExpText != null) _heroExpText.text = $"EXP {activeUnit.Experience:N0} / {expNeeded:N0} ({Mathf.RoundToInt(expPct * 100f)}%)";
            }

            // Detecta dano no herói -> flash suave na barra de HP do herói!
            if (_lastHeroHp > curHp && _lastHeroHp > 0)
                _heroHitFlashTimer = 0.20f;
            _lastHeroHp = curHp;

            _heroHpTargetPct = Mathf.Clamp01((float)curHp / maxHp);
            _heroMpTargetPct = Mathf.Clamp01((float)curMp / maxMp);
            if (!Application.isPlaying)
            {
                _heroHpDisplayPct = _heroHpTargetPct;
                _heroMpDisplayPct = _heroMpTargetPct;
                if (_heroHpFill != null) _heroHpFill.fillAmount = _heroHpDisplayPct;
                if (_heroMpFill != null) _heroMpFill.fillAmount = _heroMpDisplayPct;
            }

            if (_heroHpText != null) _heroHpText.text = $"{curHp:N0} / {maxHp:N0}";
            if (_heroMpText != null) _heroMpText.text = $"{curMp:N0} / {maxMp:N0}";
            if (_centerLevelText != null) _centerLevelText.text = heroLv.ToString();
            if (_centerTpPowerText != null) _centerTpPowerText.text = isFreeArena ? $"TP {tpValue}" : $"Nv.{heroLv}";
            if (_heroTpExpFill != null) _heroTpExpFill.fillAmount = Mathf.Clamp01(tpValue / 3000f);

            // 2. Mini-slots de Consumíveis & Utilidades (8 slots superiores limpos e contextuais)
            BindMiniUtilityRow(session, isFreeArena, heroClassId);
        }

        private void RefreshArenaBuffTiles(RealTimeTacticalCombatEngine arena, FFXICombatant hero)
        {
            var items = new List<(string timer, string tag, Color bg)>(4);
            if (hero != null && hero.UtsusemiShadows > 0)
                items.Add(($"{hero.UtsusemiShadows}x", "SOMBRAS", new Color(0.14f, 0.34f, 0.56f, 0.92f)));
            if (hero != null && hero.QuantumRollback.IsActive)
                items.Add(($"{hero.QuantumRollback.RemainingSeconds:0}s", "ROLLBACK", new Color(0.14f, 0.48f, 0.48f, 0.92f)));
            if (arena.FieldEntities.HasDetonatableOrbForTeam(true, out _))
                items.Add(("ORBE", "DETONAR", new Color(0.24f, 0.42f, 0.72f, 0.92f)));
            if (hero != null && arena.FieldEntities.IsUnitEmpoweredByField(hero, out _))
                items.Add(("+35%", "CAMPO", new Color(0.46f, 0.24f, 0.68f, 0.92f)));
            var target = arena.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            if (target != null && target.SkillchainState != null && target.SkillchainState.IsMagicBurstOpen && items.Count < 4)
                items.Add(($"{target.SkillchainState.MagicBurstWindowRemaining:0}s", "M.BURST", new Color(0.76f, 0.48f, 0.12f, 0.95f)));

            ApplyBuffTiles(items);
        }

        private void RefreshStandardBuffTiles(CombatUnitState unit)
        {
            var items = new List<(string timer, string tag, Color bg)>(4);
            if (unit != null && unit.Statuses != null)
            {
                for (int i = 0; i < unit.Statuses.Count && items.Count < 4; i++)
                {
                    var st = unit.Statuses[i];
                    if (st.Type == StatusEffectType.None || st.RemainingSeconds <= 0f) continue;
                    string dur = $"{st.RemainingSeconds:0}s";
                    items.Add((dur, st.Type.ToString().Substring(0, Math.Min(6, st.Type.ToString().Length)).ToUpperInvariant(),
                        new Color(0.14f, 0.32f, 0.52f, 0.90f)));
                }
            }
            ApplyBuffTiles(items);
        }

        private void ApplyBuffTiles(List<(string timer, string tag, Color bg)> items)
        {
            for (int i = 0; i < _buffTiles.Count; i++)
            {
                var tile = _buffTiles[i];
                if (i >= items.Count) { tile.Root.SetActive(false); continue; }
                tile.Root.SetActive(true);
                tile.TimerText.text = items[i].timer;
                tile.TagText.text = items[i].tag;
                tile.Bg.color = items[i].bg;
            }
        }

        private void BindMiniUtilityRow(GameSession session, bool isFreeArena, string heroClassId)
        {
            string heroId = session.PlayerSquad.Count > 0 ? session.PlayerSquad[0].UnitId : "hero_captain";
            SetSlot(_miniSlots[0], "action_potion_bag", "VIDA", heroClassId, () => _ctrl?.UseMedicalItemOnUnit(heroId, "pot_heal"),
                "Poção de Vida", "Restaura HP do personagem principal.");
            SetSlot(_miniSlots[1], "arc_bliz", "MANA", heroClassId, () => _ctrl?.UseMedicalItemOnUnit(heroId, "pot_mana"),
                "Poção de Mana", "Restaura MP do personagem principal.");
            SetSlot(_miniSlots[2], "action_wait", "BUFF", heroClassId, () => _ctrl?.DrinkBuffPotionOnUnit(heroId, "pot_fury_t1"),
                "Poção de Buff", "Bebe uma poção de fortalecimento ativa.");
            SetSlot(_miniSlots[3], "action_gearswap_dt", isFreeArena ? "DT-50%" : "BOLSA", heroClassId,
                () =>
                {
                    if (isFreeArena) _ctrl?.SwapArenaGearSet(EquipsetContext.DamageTaken);
                    else _ctrl?.ExclusiveUI?.SplitCharacterModal?.Toggle(CharacterModalTab.Inventory);
                },
                isFreeArena ? "Set Defensivo (DT -50%)" : "Inventário [I]",
                isFreeArena ? "Troca para o set de mitigação (-50% dano recebido)." : "Abre o inventário em grade 10×8.");

            SetSlot(_miniSlots[4], "action_gearswap_tp", isFreeArena ? "TP SET" : "SKILLS", heroClassId,
                () =>
                {
                    if (isFreeArena) _ctrl?.SwapArenaGearSet(EquipsetContext.TpEngaged);
                    else _ctrl?.ExclusiveUI?.SplitCharacterModal?.Toggle(CharacterModalTab.SkillTree);
                },
                isFreeArena ? "Set Ofensivo (TP)" : "Árvore de Skills [K]",
                isFreeArena ? "Troca para o set de geração de TP." : "Abre a árvore de habilidades e classes.");
            SetSlot(_miniSlots[5], "lum_shell", "BEST.", heroClassId,
                () => _ctrl?.ExclusiveUI?.ToggleBestiaryCodex(),
                "Códice Bestiário [B]", "Consulta os 45 monstros, conceitos 3D e loots.");
            SetSlot(_miniSlots[6], "action_high_jump", "MISSÃO", heroClassId,
                () => _hud?.ToggleTab(HudTab.StoryCampaign),
                "Missões & Crônicas", "Acompanha História Principal, Diárias e Conversas.");
            bool baseUnlocked = session.CanAccessPlanetaryBase(DevModeController.IsDevModeEnabled);
            SetSlot(_miniSlots[7], "action_monk_toggle", isFreeArena ? "LÓGICA" : (baseUnlocked ? "BASE" : "NAVE"), heroClassId,
                () =>
                {
                    if (isFreeArena) _ctrl?.OpenCombatLogicSettings();
                    else if (baseUnlocked) _hud?.ToggleTab(HudTab.BaseUpgrades);
                    else _ctrl?.EnterMotherShipHub();
                },
                isFreeArena ? "Lógica de Combate" : (baseUnlocked ? "Base Planetária" : "Nave-Mãe"),
                isFreeArena ? "Ajusta regras e ritmo do combate 360°." : "Acessa a Nave-Mãe ou a Base Planetária.");
        }

        /// <summary>
        /// Vincula EXCLUSIVAMENTE as habilidades da classe ativa do personagem principal nos 8 slots [1..8],
        /// exibindo Cooldown real (cortina + segundos), custo MP/TP e trava de nível nos slots futuros.
        /// ZERO mistura com habilidades de outras classes!
        /// </summary>
        private void BindActiveClassSkillsToDock(GameSession session, CombatUnitState activeUnit, bool isFreeArena, bool isTactical)
        {
            var slots = session.GetActiveHeroSkillBarSlots(activeUnit);
            string classDisplay = (slots.Count > 0 && !string.IsNullOrEmpty(slots[0].OwnerClassName))
                ? slots[0].OwnerClassName
                : ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayName;
            if (_activeClassBadgeText != null)
                _activeClassBadgeText.text = $"✦ {classDisplay.ToUpperInvariant()}";

            int curMp = 0;
            int curTp = 0;
            if (isFreeArena && session.ArenaCombat != null)
            {
                var arenaHero = session.ArenaCombat.Get(session.ArenaLeaderUnitId)
                                ?? session.ArenaCombat.Combatants.Find(c => c.IsPlayerTeam);
                if (arenaHero != null) { curMp = arenaHero.CurrentMp; curTp = arenaHero.Tp; }
            }
            else if (activeUnit != null)
            {
                curMp = activeUnit.CurrentMp;
                curTp = (int)(activeUnit.ChargeTime * 30f);
            }

            for (int i = 0; i < _mainSkillSlots.Count; i++)
            {
                var uiSlot = _mainSkillSlots[i];
                var data = i < slots.Count ? slots[i] : null;
                if (data == null || !data.HasSkill)
                {
                    SetEmptySkillSlot(uiSlot, classDisplay);
                    continue;
                }

                int capturedIdx = i;
                string cdInfo = data.IsBasicFreeSkill
                    ? "CD: 0s (Básica — livre)"
                    : $"CD: {data.CooldownTotalSeconds:0}s" + (data.IsOnCooldown ? $" (restam {data.CooldownRemainingSeconds:0.0}s)" : " (Pronta)");
                string costInfo = data.MpCost > 0
                    ? (data.TpCost > 0 ? $"{data.MpCost} MP · {data.TpCost} TP" : $"{data.MpCost} MP")
                    : "0 MP (Livre)";
                string lockLine = data.IsUnlocked
                    ? $"{costInfo}  |  {cdInfo}\n{data.Description}"
                    : $"🔒 Desbloqueia no Nível {data.RequiredLevel} ({classDisplay})  |  {cdInfo}\n{data.Description}";

                SetSlot(uiSlot, data.IconKey, data.ShortLabel, data.OwnerClassId, () =>
                {
                    if (isFreeArena || isTactical)
                        _ctrl?.TriggerActiveClassBarSlot(capturedIdx);
                    else if (!data.IsUnlocked)
                        _ctrl?.ExclusiveUI?.Feedback?.ShowToast($"{data.DisplayName} desbloqueia no Nível {data.RequiredLevel}.", CombatFeedbackStyle.NormalDamage, 1.8f);
                    else
                        _ctrl?.ExclusiveUI?.Feedback?.ShowToast($"{data.DisplayName} ({classDisplay}) — pronta para combate ({cdInfo}).", CombatFeedbackStyle.AchievementToast, 1.8f);
                }, $"{data.DisplayName} ({classDisplay})", lockLine);

                // Visual de Custo, Trava de Nível, Falta de MP/TP e Cooldown ao vivo!
                int reqMp = isFreeArena ? data.MpCost * 2 : data.MpCost;
                bool canAfford = curMp >= reqMp && (!isFreeArena || data.TpCost <= 0 || curTp >= data.TpCost);

                if (uiSlot.CostText != null)
                {
                    if (!data.IsUnlocked)
                    {
                        uiSlot.CostText.text = $"Nv.{data.RequiredLevel}";
                        uiSlot.CostText.color = new Color(0.86f, 0.72f, 0.42f);
                    }
                    else if (data.TpCost > 0)
                    {
                        uiSlot.CostText.text = $"{data.TpCost / 1000f:0.#}k";
                        uiSlot.CostText.color = new Color(1f, 0.84f, 0.32f);
                    }
                    else if (data.MpCost > 0)
                    {
                        uiSlot.CostText.text = $"{data.MpCost}m";
                        uiSlot.CostText.color = canAfford ? new Color(0.45f, 0.88f, 1f) : new Color(0.95f, 0.35f, 0.38f);
                    }
                    else
                    {
                        uiSlot.CostText.text = "";
                    }
                }

                ApplySkillSlotCooldownVisual(uiSlot, data, canAfford);
            }

            // Orbes Laterais contextuais [V] e [C]
            if (isFreeArena && session.ArenaCombat != null)
            {
                if (_leftOrbLabel != null) _leftOrbLabel.text = session.ArenaCombat.IsTacticalPaused ? "PAUSA" : "ATIVO";
                _leftOrbAction = () => _ctrl?.ToggleFreeRoamArenaPause();
                if (_rightOrbLabel != null) _rightOrbLabel.text = "RECUAR";
                _rightOrbAction = () => _ctrl?.RetreatFromFreeRoamArena();
            }
            else if (isTactical)
            {
                if (_leftOrbLabel != null) _leftOrbLabel.text = session.Combat.IsTacticalPaused ? "PAUSA" : "TURNO";
                _leftOrbAction = () => _ctrl?.ToggleTacticalPause();
                if (_rightOrbLabel != null) _rightOrbLabel.text = session.CurrentMode == GameModeState.PvPArena ? "SAIR" : "UNID.";
                _rightOrbAction = () => { if (session.CurrentMode == GameModeState.PvPArena) _ctrl?.ForfeitPvP(); else _ctrl?.CycleActiveCombatUnit(); };
            }
            else
            {
                if (_leftOrbLabel != null) _leftOrbLabel.text = "INTER.";
                _leftOrbAction = () => _ctrl?.InteractWithNearbyBuilding();
                if (_rightOrbLabel != null) _rightOrbLabel.text = "FICHA";
                _rightOrbAction = () => _ctrl?.ToggleCharacterModal();
            }
        }

        private static void SetEmptySkillSlot(ActionSlotUi uiSlot, string classDisplay)
        {
            if (uiSlot == null) return;
            uiSlot.IconImg.texture = null;
            uiSlot.IconImg.color = new Color(1f, 1f, 1f, 0.0f);
            uiSlot.LabelText.text = "";
            if (uiSlot.CostText != null) uiSlot.CostText.text = "";
            if (uiSlot.CooldownOverlay != null) uiSlot.CooldownOverlay.fillAmount = 0f;
            if (uiSlot.CooldownText != null) uiSlot.CooldownText.text = "";
            uiSlot.TooltipTitle = $"Slot Livre ({classDisplay})";
            uiSlot.TooltipBody = "Somente habilidades conectadas à sua classe ativa aparecem nesta barra.";
            uiSlot.OnClick = null;
        }

        private static void ApplySkillSlotCooldownVisual(ActionSlotUi uiSlot, ClassSkillBarSlotData data, bool canAfford)
        {
            if (uiSlot == null || data == null) return;
            if (!data.IsUnlocked)
            {
                uiSlot.IconImg.color = new Color(0.35f, 0.38f, 0.44f, 0.65f);
                if (uiSlot.CooldownOverlay != null) uiSlot.CooldownOverlay.fillAmount = 1f;
                if (uiSlot.CooldownText != null)
                {
                    uiSlot.CooldownText.text = $"Nv.{data.RequiredLevel}";
                    uiSlot.CooldownText.fontSize = 11;
                    uiSlot.CooldownText.color = new Color(0.86f, 0.78f, 0.52f);
                }
                return;
            }

            if (data.IsOnCooldown)
            {
                uiSlot.IconImg.color = new Color(0.48f, 0.50f, 0.58f, 0.90f);
                if (uiSlot.CooldownOverlay != null) uiSlot.CooldownOverlay.fillAmount = data.CooldownFraction;
                if (uiSlot.CooldownText != null)
                {
                    uiSlot.CooldownText.text = data.CooldownRemainingSeconds >= 10f
                        ? $"{Mathf.CeilToInt(data.CooldownRemainingSeconds)}s"
                        : $"{data.CooldownRemainingSeconds:0.0}s";
                    uiSlot.CooldownText.fontSize = 14;
                    uiSlot.CooldownText.color = new Color(1f, 0.88f, 0.36f);
                }
            }
            else
            {
                uiSlot.IconImg.color = canAfford ? Color.white : new Color(0.55f, 0.58f, 0.68f, 0.85f);
                if (uiSlot.CooldownOverlay != null) uiSlot.CooldownOverlay.fillAmount = 0f;
                if (uiSlot.CooldownText != null) uiSlot.CooldownText.text = "";
            }
        }

        private void SetSlot(ActionSlotUi slot, string iconKey, string label, string classId, Action onClick, string tooltipTitle = null, string tooltipBody = null)
        {
            if (slot == null) return;
            slot.IconImg.texture = CombatSkillIconResolver.Resolve(iconKey, classId);
            slot.IconImg.color = Color.white;
            slot.LabelText.text = label;
            if (slot.CostText != null) slot.CostText.text = "";
            if (slot.CooldownOverlay != null) slot.CooldownOverlay.fillAmount = 0f;
            if (slot.CooldownText != null) slot.CooldownText.text = "";
            slot.TooltipTitle = !string.IsNullOrEmpty(tooltipTitle) ? tooltipTitle : label;
            slot.TooltipBody = !string.IsNullOrEmpty(tooltipBody) ? tooltipBody : $"Ação rápida [{slot.HotkeyText.text}] · Clique ou pressione o atalho.";
            slot.OnClick = onClick;
        }

        private void Update()
        {
            if (!IsInitialized) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            if (_wasInCombat)
            {
                _combatElapsedSeconds += dt;
                // Atualiza em 60 FPS a cortina de Cooldown nos 8 slots da barra de skills da classe ativa!
                if (_lastSession != null && _mainSkillSlots.Count == ClassSkillBarAndCooldownSystem.MaxBarSlots)
                {
                    bool isArena = _lastSession.CurrentMode == GameModeState.FreeRoamArenaCombat && _lastSession.ArenaCombat != null;
                    var liveSlots = _lastSession.GetActiveHeroSkillBarSlots();
                    int liveMp = 0, liveTp = 0;
                    if (isArena)
                    {
                        var h = _lastSession.ArenaCombat.Get(_lastSession.ArenaLeaderUnitId) ?? _lastSession.ArenaCombat.Combatants.Find(c => c.IsPlayerTeam);
                        if (h != null) { liveMp = h.CurrentMp; liveTp = h.Tp; }
                    }
                    else if (_lastSession.PlayerSquad.Count > 0)
                    {
                        liveMp = _lastSession.PlayerSquad[0].CurrentMp;
                    }
                    for (int i = 0; i < _mainSkillSlots.Count && i < liveSlots.Count; i++)
                    {
                        var d = liveSlots[i];
                        if (d == null || !d.HasSkill) continue;
                        int reqMp = isArena ? d.MpCost * 2 : d.MpCost;
                        bool canAfford = liveMp >= reqMp && (!isArena || d.TpCost <= 0 || liveTp >= d.TpCost);
                        ApplySkillSlotCooldownVisual(_mainSkillSlots[i], d, canAfford);
                    }
                }
            }

            // Transição suave estilo CSS ease-out nas asas de HP/MP do herói
            float speed = Mathf.Clamp01(dt * 10f);
            _heroHpDisplayPct = Mathf.Lerp(_heroHpDisplayPct, _heroHpTargetPct, speed);
            _heroMpDisplayPct = Mathf.Lerp(_heroMpDisplayPct, _heroMpTargetPct, speed);
            if (_heroHpFill != null) _heroHpFill.fillAmount = _heroHpDisplayPct;
            if (_heroMpFill != null) _heroMpFill.fillAmount = _heroMpDisplayPct;

            if (_heroHitFlashTimer > 0f && _heroHpFlashOverlay != null)
            {
                _heroHitFlashTimer = Mathf.Max(0f, _heroHitFlashTimer - dt);
                float a = (_heroHitFlashTimer / 0.20f) * 0.72f;
                _heroHpFlashOverlay.color = new Color(1f, 0.92f, 0.84f, a);
            }
            else if (_heroHpFlashOverlay != null && _heroHpFlashOverlay.color.a > 0f)
            {
                _heroHpFlashOverlay.color = new Color(1f, 0.92f, 0.84f, 0f);
            }
        }

        private static string RoleGlyph(TrustAiRole role)
        {
            switch (role)
            {
                case TrustAiRole.Tank: return "🛡";
                case TrustAiRole.Healer: return "✚";
                case TrustAiRole.Support: return "♪";
                case TrustAiRole.MagicBurster: return "✦";
                default: return "⚔";
            }
        }

        private static string FormatCompactNumber(float val)
        {
            if (val >= 1000000f) return $"{val / 1000000f:0.0}M";
            if (val >= 1000f) return $"{val / 1000f:0.0}K";
            return $"{Mathf.RoundToInt(val)}";
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = bgColor;
            return go;
        }

        private Image CreateFillImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(1f, 1f);
            rt.offsetMax = new Vector2(-1f, -1f);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 1f;
            img.raycastTarget = false;
            return img;
        }

        private Text CreateLabel(Transform parent, string name, string text, int fontSize, FontStyle style, Color color,
            TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        private void CreateMicroHeaderBtn(Transform parent, string label, Vector2 rightPos, float width, Action onClick)
        {
            var go = CreatePanel(parent, $"MicroBtn_{label}",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                rightPos, new Vector2(width, 18f), new Color(0.14f, 0.22f, 0.36f, 0.90f));
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateLabel(go.transform, "Txt", label, 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private void CreateStripBtn(Transform parent, string label, Action onClick)
        {
            var go = new GameObject($"StripBtn_{label}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0.16f, 0.26f, 0.42f, 0.92f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            CreateLabel(go.transform, "Txt", label, 10, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private static Sprite LoadHudSprite(string resourcePath)
        {
            var sp = Resources.Load<Sprite>(resourcePath);
            if (sp != null) return sp;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void AddShadow(GameObject go)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.92f);
            s.effectDistance = new Vector2(1.2f, -1.2f);
        }
    }
}
