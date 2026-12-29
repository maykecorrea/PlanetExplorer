using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Tutorial AAA unificado em UI Toolkit (<see cref="TutorialAaaTheme"/> + <see cref="TutorialSpotlightCoach"/>)
    /// — 7 passos, pulável, não bloqueante e bilíngue PT-BR/EN — exibido automaticamente na 1ª vez que um novo
    /// herói entra na Party:
    ///   1) Novo parceiro &amp; troca de líder ([TAB])
    ///   2) Abrir Controle da IA ([Y])
    ///   3) Modos de comportamento, alvo, habilidades &amp; poções da IA
    ///   4) Onde equipar armas, armaduras e gemas no parceiro ([I] → Barra PARTY → GEAR)
    ///   5) Atributos &amp; Auto Upgrade de Nível (AUTO LVL UP: MANUAL / AUTO)
    ///   6) Árvore de Habilidades &amp; envio automático para a barra (1–8)
    ///   7) Afinidade de grupo &amp; trabalho em equipe
    /// Mantém o mundo e todos os atalhos de gameplay/party jogáveis para o jogador poder apertar
    /// as próprias teclas explicadas em cada passo ([W/A/S/D], [TAB], [Y], [1–4], [I], [1–8]).
    /// Flag no save: Chapter01TrilogyProgressState.PartnerAiTutorialSeen.
    /// </summary>
    public sealed class PartnerAiTutorialOverlay : MonoBehaviour
    {
        public const int SortingOrder = 290; // acima do painel da IA (275) e da ficha (200): o passo aponta para eles
        public const string DocumentObjectName = "PartnerAiTutorialUIDoc";
        public const string LayerName = "PartnerAiTutorialLayer";
        public const string CardName = "PartnerAiTutorialCard";
        public const string StepBadgeName = "PartnerAiTutorialStepBadge";
        public const string StepIconName = "PartnerAiTutorialStepIcon";
        public const string KeysRowName = "PartnerAiTutorialKeysRow";
        public const string CalloutBoxName = "PartnerAiTutorialCalloutBox";
        public const string SkipButtonName = "PartnerAiTutorialSkipBtn";
        public const string NextButtonName = "PartnerAiTutorialNextBtn";

        public const float CardWidth = 516f; // mantém xMin=1380 em 1920x1080 (+29px de folga do PartnerAiControlPanel xMax=1351)
        public const float CardHeight = 600f;
        public const float RightMargin = 24f;
        public const float SpotlightPadding = 8f;

        private const string CursorOwnerId = "party-ai-tutorial";
        private string _invulnerableOwnerId;
        private string InvulnerableOwnerId => _invulnerableOwnerId ??= $"party-ai-tutorial-{Unity67IdCompat.LegacyInstanceId(this)}";

        private void ReleaseInvulnerability()
        {
            if (_invulnerableOwnerId != null)
                InvulnerabilityGuard.Release(_invulnerableOwnerId);
        }

        public bool IsOpen { get; private set; }

        /// <summary>Algum tutorial da IA aberto (ex.: o painel da IA desliza para a esquerda para não ficar coberto).</summary>
        public static bool AnyOpen => _openCount > 0;
        private static int _openCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnPlay()
        {
            _openCount = 0;
        }

        public int CurrentStep { get; private set; } = -1;
        public int ClosedOnFrame { get; private set; } = -1;

        public UIDocument Document { get; private set; }
        public PanelSettings PanelSettings => _panelSettings;
        public VisualElement RootElement => _root;
        public VisualElement LayerElement => _layer;
        public VisualElement CardElement => _card;
        public VisualElement KeysRowElement => _keysRow;
        public Image StepIconElement => _stepIconImg;
        public Button SkipButton => _skipBtn;
        public Button NextButton => _nextBtn;
        public TutorialSpotlightCoach SpotlightCoach => _spotlight;
        public bool UsesUiToolkit => Document != null && _layer != null && _card != null && _spotlight != null;

        public event Action NextClicked;
        public event Action SkipClicked;

        /// <summary>Permite avançar com Enter somente quando não há outro modal/ficha consumindo Enter.</summary>
        public Func<bool> CanHandleConfirmKey;
        /// <summary>Permite pular com Esc somente quando não há outro painel (IA/Ficha/Loja) para fechar primeiro.</summary>
        public Func<bool> CanHandleCancelKey;
        /// <summary>
        /// Resolvedor opcional em tempo de execução para focar elementos reais do HUD, painel da IA ou Ficha do Personagem
        /// (passos 0..5); retorna null para usar o fallback estático.
        /// </summary>
        public Func<int, VisualElement> LiveTargetResolver;

        private static readonly Color ObsidianBadgeFill = new Color(0.045f, 0.040f, 0.032f, 0.94f);
        private static readonly Color ObsidianPanelFill = new Color(0.045f, 0.040f, 0.032f, 0.96f);
        private static readonly Color ObsidianRecessFill = new Color(0.036f, 0.032f, 0.026f, 0.96f);
        private static readonly Color ObsidianKeycapFill = new Color(0.052f, 0.046f, 0.038f, 0.96f);
        private static readonly Color ObsidianProgressInactive = new Color(0.145f, 0.130f, 0.105f, 0.78f);
        private static readonly Color AntiqueGoldBorder = new Color(0.82f, 0.66f, 0.34f, 0.38f);
        private static readonly Color AntiqueGoldHairline = new Color(0.82f, 0.66f, 0.34f, 0.24f);

        private GameObject _docGo;
        private PanelSettings _panelSettings;
        private VisualElement _root;
        private VisualElement _layer;
        private TutorialSpotlightCoach _spotlight;
        private VisualElement _card;
        private VisualElement _accentTopBar;
        private Label _kickerText;
        private Label _stepCountBadge;
        private VisualElement _progressRow;
        private readonly List<VisualElement> _progressSegments = new List<VisualElement>();
        private VisualElement _stepIconFrame;
        private Image _stepIconImg;
        private Label _stepText;
        private Label _title;
        private Label _body;
        private AnuAiGuidePresenterStrip _syraaStrip;
        private VisualElement _calloutBox;
        private Label _calloutText;
        private VisualElement _keysRow;
        private Button _skipBtn;
        private Button _nextBtn;
        private Label _keysHint;

        private bool _built;
        private float _anim;
        private int _suppressCancelFrame = -1;
        private float _nextLiveSyncTime;
        private Rect _lastAppliedSpotRect;
        private bool _hadAppliedLiveSpot;

        public void SuppressCancelThisFrame() => _suppressCancelFrame = Time.frameCount;

        public struct StepContent
        {
            public string Category;
            public string Title;
            public string Body;
            public string CalloutPath;
            public string IconResourcePath;
            public Color AccentColor;
            public string[] Keys;
        }

        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en);

        private static void SetLocalizedText(TextElement el, string text)
        {
            if (el == null) return;
            el.userData = PreLocalizedText.Marker;
            el.text = text ?? "";
        }

        /// <summary>Textos e estilo dos 7 passos completos (7 idiomas via LocalizationCatalog.T, com teclas reais do jogo).</summary>
        public static StepContent GetStep(int step)
        {
            string y = PartyCompanionDirector.AiPanelKeyLabel;
            Color cyan = new Color(0.32f, 0.88f, 1.00f, 1f);
            Color gold = new Color(0.98f, 0.84f, 0.36f, 1f);
            Color emerald = new Color(0.30f, 0.94f, 0.68f, 1f);
            Color violet = new Color(0.76f, 0.56f, 1.00f, 1f);

            switch (step)
            {
                case 0:
                    return new StepContent
                    {
                        Category = T("NOVO HERÓI NA PARTY", "NEW HERO IN PARTY"),
                        Title = T("Seu Parceiro Luta ao Seu Lado", "Your Partner Fights With You"),
                        Body = T(
                            "Seu novo companheiro acompanha você por todo o mapa, luta ao seu lado e se aproxima se ficar para trás. Aperte [TAB] a qualquer momento para controlar diretamente outro herói do grupo.",
                            "Your new companion follows you across every map, fights beside you and teleports back if left behind. Press [TAB] anytime to take direct control of another hero in your party."),
                        CalloutPath = T(
                            "> [TAB] Trocar herói controlado  ·  Retratos no topo esquerdo",
                            "> [TAB] Switch active hero  ·  Portraits on top-left HUD"),
                        IconResourcePath = "Textures/UI/party/icon_ai_mode_follow",
                        AccentColor = cyan,
                        Keys = new[] { "W", "A", "S", "D", "TAB" }
                    };
                case 1:
                    return new StepContent
                    {
                        Category = T("CONFIGURAÇÃO DA IA", "PARTNER AI SETUP"),
                        Title = T("Abra o Controle da IA", "Open AI Control Panel"),
                        Body = T(
                            $"Aperte [{y}] ou clique no retrato do parceiro abaixo do seu cartão para abrir o Controle da IA. Lá você acompanha HP, MP e ajusta como cada aliado age em batalha.",
                            $"Press [{y}] or click your partner's portrait under your hero card to open the AI Control Panel. There you monitor HP, MP and customize how each ally behaves in battle."),
                        CalloutPath = T(
                            $"> Aperte [{y}] ou clique no retrato do parceiro na esquerda",
                            $"> Press [{y}] or click partner portrait on the left HUD"),
                        IconResourcePath = "Textures/UI/party/icon_ai_mode_defensive",
                        AccentColor = cyan,
                        Keys = new[] { y }
                    };
                case 2:
                    return new StepContent
                    {
                        Category = T("MODOS DA IA & POÇÕES", "AI BEHAVIOR & POTIONS"),
                        Title = T("Modos, Alvos & Poções da IA", "Modes, Targets & Auto-Potions"),
                        Body = T(
                            "Escolha Agressivo (ataca inimigos próximos), Defensivo (protege o grupo), Passivo (só revida) ou Seguir (evita luta). Também dá para definir prioridade de alvo, guardar a Suprema para chefes e o % de HP para beber poções.",
                            "Choose Aggressive (engages nearby foes), Defensive (protects the party), Passive (only counters) or Follow (avoids combat). You can also set target focus, save Ultimates for bosses, and choose the HP% to auto-drink potions."),
                        CalloutPath = T(
                            "> Painel IA: Modo · Alvo · Supremas · Poção automática por HP%",
                            "> AI Panel: Behavior Mode · Target · Ultimates · Auto-Potion HP%"),
                        IconResourcePath = "Textures/UI/party/icon_ai_mode_aggressive",
                        AccentColor = gold,
                        Keys = new[] { "1", "2", "3", "4" }
                    };
                case 3:
                    return new StepContent
                    {
                        Category = T("EQUIPAMENTOS DO PARCEIRO", "COMPANION EQUIPMENT"),
                        Title = T("Onde Equipar Itens & Gemas Nele", "Where to Equip Gear & Gems"),
                        Body = T(
                            "Abra a Ficha do Personagem com [I] (ou [O] direto em Equipamentos) e clique no nome do parceiro na barra do GRUPO (PARTY) no topo. Depois abra a aba EQUIP. para equipar armas, armaduras, anéis e encaixar Gemas nos 11 espaços!",
                            "Open the Character Sheet with [I] (or [O] for Gear) and click your partner's name in the PARTY bar at the top. Then open the GEAR (EQUIP.) tab to equip weapons, armor, accessories and socket Gems across all 11 slots!"),
                        CalloutPath = T(
                            "> [I] ou [O] → Barra PARTY no topo → Parceiro → Aba EQUIP. (11 espaços)",
                            "> [I] or [O] → Top PARTY bar → Select Partner → EQUIP. (11 slots)"),
                        IconResourcePath = "Textures/UI/Tabs/tab_equipment_icon",
                        AccentColor = gold,
                        Keys = new[] { "I", "O" }
                    };
                case 4:
                    return new StepContent
                    {
                        Category = T("AUTO EVOLUÇÃO DE NÍVEL", "AUTO EVOLUTION"),
                        Title = T("Como Ativar Auto Evolução de Nível", "Enable Automatic Level-Up"),
                        Body = T(
                            "Dentro da Ficha ([I] ou [C]), clique no botão no canto superior direito 'AUTO EVOLUÇÃO: MANUAL' para escolher um dos 3 destinos (Agressivo, Equilibrado ou Defensivo) — ou deixe MANUAL para distribuir na aba NÍVEL ([P]).",
                            "Inside the Character Sheet ([I] or [C]), click the top-right button 'AUTO EVOLUÇÃO: MANUAL' to choose between Aggressive, Balanced or Defensive auto-build — or keep MANUAL to distribute attribute points yourself in the LEVEL tab ([P])."),
                        CalloutPath = T(
                            "> [I] Ficha → Topo direito: [AUTO EVOLUÇÃO: MANUAL] → 3 Destinos",
                            "> [I] Sheet → Top-right button: [AUTO EVOLUÇÃO: MANUAL] → 3 Destinies"),
                        IconResourcePath = "Textures/UI/Tabs/tab_attributes_icon",
                        AccentColor = emerald,
                        Keys = new[] { "I", "P" }
                    };
                case 5:
                    return new StepContent
                    {
                        Category = T("MAGIAS & BARRA RÁPIDA", "SKILLS & HOTBAR"),
                        Title = T("Habilitar Magias & Barra (1–8)", "Unlock Skills & 8-Slot Hotbar"),
                        Body = T(
                            "Abra a aba MAGIAS com [K] (ou pelo [I]) e gaste JP para habilitar novas habilidades para qualquer herói. A 1ª magia ativa vai direto para a barra — e clique direito ou duplo clique posiciona em qualquer um dos 8 slots (1–8)!",
                            "Open the SKILLS (MAGIAS) tab with [K] (or via [I]) and spend JP to unlock abilities for any party hero. Your first newly learned active skill auto-equips to an empty hotbar slot — and right-click or double-click binds any of the 8 slots (1–8)!"),
                        CalloutPath = T(
                            "> [K] Aba MAGIAS → Aprender com JP · Dir./2× Clique escolhe slot 1–8",
                            "> [K] SKILLS tab → Learn with JP · Right/2× Click binds slots 1–8"),
                        IconResourcePath = "Textures/UI/Tabs/tab_skilltree_icon",
                        AccentColor = violet,
                        Keys = new[] { "K", "1", "8" }
                    };
                default:
                    return new StepContent
                    {
                        Category = T("AFINIDADE & EQUIPE", "PARTY AFFINITY"),
                        Title = T("Afinidade & Combate em Equipe", "Grow Stronger Together"),
                        Body = T(
                            $"Cada batalha lutada em grupo gera XP de Afinidade para todos os membros ativos ao mesmo tempo, liberando bônus permanentes de combate (+5% até +25%). Abra o Controle da IA ([{y}]) ou a Ficha ([I]) quando quiser!",
                            $"Every battle fought together grants Affinity XP to all active party members simultaneously, unlocking permanent combat bonuses (+5% to +25%). Revisit AI Control ([{y}]) or Character Sheet ([I]) whenever you want!"),
                        CalloutPath = T(
                            $"> [{y}] Controle IA  ·  [I] Equipar & Auto Evolução  ·  [TAB] Trocar Herói",
                            $"> [{y}] AI Control  ·  [I] Gear & Auto Evolution  ·  [TAB] Switch Hero"),
                        IconResourcePath = "Textures/UI/panels/loot_screen_05_icon_battle_soul_crystal",
                        AccentColor = gold,
                        Keys = new[] { y, "I", "TAB" }
                    };
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float SanitizeViewportDim(float value, float fallback)
        {
            if (!IsFinite(value) || value <= 0f)
                return fallback;
            return Mathf.Max(360f, value);
        }

        private static float SanitizeRightInset(float rightInset, float safeW)
        {
            if (!IsFinite(rightInset))
                return 0f;
            return Mathf.Clamp(rightInset, 0f, Mathf.Max(0f, safeW * 0.45f));
        }

        /// <summary>
        /// Calcula o retângulo top-down do cartão ancorado à direita (mantendo folga limpa para o painel da IA
        /// acoplado à esquerda em <c>DockedLeftX = -262</c> e para <see cref="HudSafeArea.RightInset"/>).
        /// </summary>
        public static Rect ComputeCardRect(float vw, float vh, float rightInset = 0f)
        {
            float safeW = SanitizeViewportDim(vw, GameplayTutorialLayout.ReferenceWidth);
            float safeH = SanitizeViewportDim(vh, GameplayTutorialLayout.ReferenceHeight);
            float inset = SanitizeRightInset(rightInset, safeW);

            float availW = Mathf.Max(220f, safeW - inset - 48f);
            float maxW = Mathf.Min(availW, Mathf.Max(280f, safeW * 0.38f));
            float w = Mathf.Min(CardWidth, maxW);
            float h = Mathf.Min(CardHeight, Mathf.Max(220f, safeH - 40f));
            float x = Mathf.Clamp(safeW - inset - RightMargin - w, 20f, Mathf.Max(20f, safeW - w - 16f));
            float y = Mathf.Clamp((safeH - h) * 0.5f - 12f, 20f, Mathf.Max(20f, safeH - h - 20f));
            return new Rect(x, y, w, h);
        }

        /// <summary>
        /// Resolve o retângulo de foco do <see cref="TutorialSpotlightCoach"/> para cada passo (0..5);
        /// o passo 6 (resumo de afinidade) retorna <c>false</c> para usar backdrop blur sutil em tela cheia.
        /// </summary>
        public static bool TryResolveStepSpotlight(
            int step,
            float vw,
            float vh,
            Rect cardRect,
            out Rect target,
            out Color accent)
        {
            float safeW = SanitizeViewportDim(vw, GameplayTutorialLayout.ReferenceWidth);
            float safeH = SanitizeViewportDim(vh, GameplayTutorialLayout.ReferenceHeight);
            float cardXMin = IsFinite(cardRect.xMin) ? cardRect.xMin : safeW * 0.65f;

            Color cyan = new Color(0.32f, 0.88f, 1.00f, 1f);
            Color gold = new Color(0.98f, 0.84f, 0.36f, 1f);
            Color emerald = new Color(0.30f, 0.94f, 0.68f, 1f);
            Color violet = new Color(0.76f, 0.56f, 1.00f, 1f);

            // Folga preferencial (96px = pad 8 + gap 12 + ponteiro 54 + curso 12 + margem 10) e limite duro sem sobreposição
            float preferredRight = cardXMin - 96f;
            float hardRight = cardXMin - SpotlightPadding - 8f;

            switch (step)
            {
                case 0:
                {
                    float left = HudTopLeftLayout.Margin;
                    float availW = (preferredRight - left >= 100f ? preferredRight : hardRight) - left;
                    if (availW < 80f)
                    {
                        target = default;
                        accent = cyan;
                        return false;
                    }
                    float top = HudTopLeftLayout.Margin;
                    float w = Mathf.Clamp(HudTopLeftLayout.CurrentCardWidth, 80f, availW);
                    float h = (HudTopLeftLayout.PartyTop + HudPartyFrame.RowHeight) - HudTopLeftLayout.Margin;
                    target = new Rect(left, top, w, Mathf.Min(h, Mathf.Max(80f, safeH - top - 16f)));
                    accent = cyan;
                    return true;
                }
                case 1:
                {
                    float left = HudTopLeftLayout.Margin;
                    float availW = (preferredRight - left >= 100f ? preferredRight : hardRight) - left;
                    if (availW < 80f)
                    {
                        target = default;
                        accent = cyan;
                        return false;
                    }
                    float w = Mathf.Clamp(HudTopLeftLayout.PartyWidth, 80f, availW);
                    float top = Mathf.Clamp(HudTopLeftLayout.PartyTop, 20f, Mathf.Max(20f, safeH - 80f));
                    float h = Mathf.Min(HudPartyFrame.RowHeight, Mathf.Max(40f, safeH - top - 16f));
                    target = new Rect(left, top, w, h);
                    accent = cyan;
                    return true;
                }
                case 2:
                {
                    // Dimensões reais do PartnerAiControlPanel (AiPanelNativeWidth = 1306; altura calculada por FitLayout(2) = 910)
                    // acoplado à esquerda em PartnerAiControlPanel.DockedLeftX (-262).
                    const float aiPanelW = 1306f;
                    const float aiPanelH = 910f;
                    float dockedCenterX = safeW * 0.5f + PartnerAiControlPanel.DockedLeftX;
                    float maxRight = Mathf.Min(cardXMin - 24f, safeW - 16f);
                    float left = Mathf.Clamp(dockedCenterX - aiPanelW * 0.5f, 16f, Mathf.Max(16f, maxRight - 80f));
                    float right = Mathf.Min(dockedCenterX + aiPanelW * 0.5f, maxRight);
                    if (right - left < 80f)
                    {
                        target = default;
                        accent = gold;
                        return false;
                    }
                    // Mantém >= 82px de margem superior para o ponteiro holográfico de 54px nunca colidir em viewports 640x480
                    float idealTop = Mathf.Max(82f, (safeH - aiPanelH) * 0.5f);
                    float top = Mathf.Clamp(idealTop, 82f, Mathf.Max(82f, safeH * 0.30f));
                    float maxH = Mathf.Max(140f, safeH - top - 32f);
                    float h = Mathf.Clamp(aiPanelH, 140f, maxH);
                    target = new Rect(left, top, Mathf.Min(right - left, safeW - left - 16f), h);
                    accent = gold;
                    return true;
                }
                case 3:
                {
                    float left = HudTopLeftLayout.Margin;
                    float availW = (preferredRight - left >= 100f ? preferredRight : hardRight) - left;
                    if (availW < 80f)
                    {
                        target = default;
                        accent = gold;
                        return false;
                    }
                    float w = Mathf.Clamp(HudTopLeftLayout.CurrentCardWidth, 80f, availW);
                    target = new Rect(left, HudTopLeftLayout.Margin, w, Mathf.Min(HudTopLeftLayout.CardHeight, safeH - 32f));
                    accent = gold;
                    return true;
                }
                case 4:
                {
                    float left = HudTopLeftLayout.Margin;
                    float availW = (preferredRight - left >= 100f ? preferredRight : hardRight) - left;
                    if (availW < 80f)
                    {
                        target = default;
                        accent = emerald;
                        return false;
                    }
                    float w = Mathf.Clamp(HudTopLeftLayout.CurrentCardWidth, 80f, availW);
                    target = new Rect(left, HudTopLeftLayout.Margin, w, Mathf.Min(HudTopLeftLayout.CardHeight, safeH - 32f));
                    accent = emerald;
                    return true;
                }
                case 5:
                {
                    Rect skillsRow = GameplayTutorialLayout.BottomSkillsRowRect(safeW, safeH);
                    float dockW = Mathf.Clamp(skillsRow.width, 80f, Mathf.Max(80f, safeW - 40f));
                    float dockH = Mathf.Clamp(skillsRow.height, 40f, Mathf.Max(40f, safeH - 40f));
                    float dockX = Mathf.Clamp(skillsRow.x, 20f, Mathf.Max(20f, safeW - dockW - 20f));
                    float dockY = Mathf.Clamp(skillsRow.y, 20f, Mathf.Max(20f, safeH - dockH - 12f));
                    target = new Rect(dockX, dockY, dockW, dockH);
                    accent = violet;
                    return true;
                }
                default:
                    target = default;
                    accent = gold;
                    return false;
            }
        }

        /// <summary>
        /// Calcula em conjunto o retângulo do cartão e o spotlight do passo, garantindo matematicamente
        /// 0% de sobreposição entre cartão, recorte expandido do spotlight e ponteiro em todas as resoluções.
        /// </summary>
        public static void ComputeStepLayout(
            int step,
            float vw,
            float vh,
            float rightInset,
            out Rect cardRect,
            out bool hasSpotlight,
            out Rect spotlightRect,
            out Color accent)
        {
            float safeW = SanitizeViewportDim(vw, GameplayTutorialLayout.ReferenceWidth);
            float safeH = SanitizeViewportDim(vh, GameplayTutorialLayout.ReferenceHeight);
            float safeInset = SanitizeRightInset(rightInset, safeW);

            cardRect = ComputeCardRect(safeW, safeH, safeInset);
            Rect initialCardRect = cardRect;
            hasSpotlight = TryResolveStepSpotlight(step, safeW, safeH, cardRect, out spotlightRect, out accent);
            if (!hasSpotlight)
                return;

            Rect expandedSpot = TutorialSpotlightCoach.ClampSpotlightRect(
                TutorialSpotlightCoach.ExpandRect(spotlightRect, SpotlightPadding),
                safeW,
                safeH);

            if (cardRect.Overlaps(expandedSpot))
            {
                float topY = 16f;
                float availAbove = expandedSpot.yMin - topY - 12f;
                if (availAbove >= 140f)
                {
                    float clampedH = Mathf.Min(cardRect.height, availAbove);
                    cardRect = new Rect(cardRect.x, topY, cardRect.width, clampedH);
                }
                else
                {
                    hasSpotlight = false;
                    spotlightRect = default;
                    return;
                }
            }

            // Invariante absoluta final: se por restrição extrema de viewport+inset ainda restar qualquer
            // interseção entre cartão, spotlight expandido e ponteiro, recua limpo para backdrop blur apenas.
            expandedSpot = TutorialSpotlightCoach.ClampSpotlightRect(
                TutorialSpotlightCoach.ExpandRect(spotlightRect, SpotlightPadding),
                safeW,
                safeH);
            TutorialPointerPlacement ptr = TutorialSpotlightCoach.ComputePointerPlacement(expandedSpot, cardRect, safeW, safeH);
            if (cardRect.Overlaps(expandedSpot)
                || cardRect.Overlaps(spotlightRect)
                || ptr.Bounds.Overlaps(cardRect)
                || ptr.Bounds.Overlaps(expandedSpot)
                || ptr.Bounds.xMin < 0f || ptr.Bounds.yMin < 0f
                || ptr.Bounds.xMax > safeW || ptr.Bounds.yMax > safeH)
            {
                cardRect = initialCardRect;
                hasSpotlight = false;
                spotlightRect = default;
            }
        }

        public void Build(Transform host)
        {
            if (_built && _layer != null) return;

            Transform parent = host != null ? host : transform;
            _docGo = new GameObject(DocumentObjectName);
            _docGo.transform.SetParent(parent, false);
            _docGo.SetActive(false);

            Document = _docGo.AddComponent<UIDocument>();

            var sharedPs = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            _panelSettings = sharedPs != null ? Instantiate(sharedPs) : ScriptableObject.CreateInstance<PanelSettings>();
            if (_panelSettings.themeStyleSheet == null)
            {
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null) _panelSettings.themeStyleSheet = defaultTheme;
            }
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = SortingOrder;

            Document.panelSettings = _panelSettings;
            Document.sortingOrder = SortingOrder;
            _docGo.SetActive(true);

            _root = Document.rootVisualElement;
            if (_root == null)
            {
                _root = new VisualElement { name = "PartnerAiTutorialFallbackRoot" };
            }
            ConfigureRootElement(_root);

            _layer = new VisualElement { name = LayerName, pickingMode = PickingMode.Ignore };
            _layer.AddToClassList("pd-tut-layer");
            _layer.style.position = Position.Absolute;
            _layer.style.left = 0;
            _layer.style.top = 0;
            _layer.style.right = 0;
            _layer.style.bottom = 0;
            _layer.style.display = DisplayStyle.None;

            // Coach AAA não bloqueante: mantém HUD, controles [W/A/S/D]/[TAB]/[Y]/[I]/[1-8] e painel da IA 100% interativos
            _spotlight = new TutorialSpotlightCoach(blockOutside: false, dimAlpha: 0.44f);
            _layer.Add(_spotlight);

            _card = new VisualElement { name = CardName, pickingMode = PickingMode.Position };
            _card.AddToClassList("pd-tut-card");
            _card.style.position = Position.Absolute;
            _card.style.flexDirection = FlexDirection.Column;
            TutorialAaaTheme.ApplyModalFrame(_card, TutorialAaaTheme.GoldWarm, compact: true);
            _card.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());
            _card.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());

            // Faixa luminosa superior na cor temática do passo
            _accentTopBar = new VisualElement { name = "PartnerAiTutorialAccentBar", pickingMode = PickingMode.Ignore };
            _accentTopBar.style.height = 3;
            _accentTopBar.style.width = Length.Percent(100);
            _accentTopBar.style.borderTopLeftRadius = _accentTopBar.style.borderTopRightRadius =
                _accentTopBar.style.borderBottomLeftRadius = _accentTopBar.style.borderBottomRightRadius = 2;
            _accentTopBar.style.marginBottom = 8;
            _accentTopBar.style.flexShrink = 0;
            _accentTopBar.style.backgroundColor = TutorialAaaTheme.GoldWarm;
            _card.Add(_accentTopBar);

            // Cabeçalho AAA: medalhão de passo + pílula de categoria + badge "X/7"
            var headerRow = new VisualElement { name = "PartnerAiTutorialHeaderRow", pickingMode = PickingMode.Ignore };
            headerRow.AddToClassList("pd-tut-header-row");
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.marginBottom = 8;
            headerRow.style.flexShrink = 0;

            var kickerCluster = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerCluster.style.flexDirection = FlexDirection.Row;
            kickerCluster.style.alignItems = Align.Center;
            kickerCluster.style.flexShrink = 1;

            var stepBadge = TutorialAaaTheme.CreateStepBadge(30f, StepBadgeName);
            kickerCluster.Add(stepBadge);

            _kickerText = new Label { name = "PartnerAiTutorialKicker", pickingMode = PickingMode.Ignore };
            _kickerText.AddToClassList("pd-tut-kicker");
            _kickerText.style.fontSize = 11f;
            _kickerText.style.unityFontStyleAndWeight = FontStyle.Bold;
            _kickerText.style.paddingLeft = 10;
            _kickerText.style.paddingRight = 10;
            _kickerText.style.paddingTop = 3;
            _kickerText.style.paddingBottom = 3;
            _kickerText.style.borderTopLeftRadius = _kickerText.style.borderTopRightRadius =
                _kickerText.style.borderBottomLeftRadius = _kickerText.style.borderBottomRightRadius = 10;
            _kickerText.style.borderTopWidth = _kickerText.style.borderBottomWidth =
                _kickerText.style.borderLeftWidth = _kickerText.style.borderRightWidth = 1f;
            kickerCluster.Add(_kickerText);
            headerRow.Add(kickerCluster);

            _stepCountBadge = new Label { name = "PartnerAiTutorialCountBadge", pickingMode = PickingMode.Ignore };
            _stepCountBadge.style.color = TutorialAaaTheme.GoldBright;
            _stepCountBadge.style.fontSize = 11f;
            _stepCountBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stepCountBadge.style.paddingLeft = 8;
            _stepCountBadge.style.paddingRight = 8;
            _stepCountBadge.style.paddingTop = 2;
            _stepCountBadge.style.paddingBottom = 2;
            _stepCountBadge.style.backgroundColor = ObsidianBadgeFill;
            _stepCountBadge.style.borderTopWidth = _stepCountBadge.style.borderBottomWidth =
                _stepCountBadge.style.borderLeftWidth = _stepCountBadge.style.borderRightWidth = 1f;
            _stepCountBadge.style.borderTopColor = _stepCountBadge.style.borderBottomColor =
                _stepCountBadge.style.borderLeftColor = _stepCountBadge.style.borderRightColor = new Color(0.92f, 0.74f, 0.30f, 0.55f);
            _stepCountBadge.style.borderTopLeftRadius = _stepCountBadge.style.borderTopRightRadius =
                _stepCountBadge.style.borderBottomLeftRadius = _stepCountBadge.style.borderBottomRightRadius = 8;
            _stepCountBadge.style.flexShrink = 0;
            headerRow.Add(_stepCountBadge);
            _card.Add(headerRow);

            // Barra segmentada de progresso (7 passos)
            _progressRow = new VisualElement { name = "PartnerAiTutorialProgress", pickingMode = PickingMode.Ignore };
            _progressRow.AddToClassList("pd-tut-progress");
            _progressRow.style.flexDirection = FlexDirection.Row;
            _progressRow.style.alignItems = Align.Center;
            _progressRow.style.width = Length.Percent(100);
            _progressRow.style.marginBottom = 8;
            _progressRow.style.flexShrink = 0;
            _progressSegments.Clear();
            for (int i = 0; i < PartnerAiTutorialFlow.StepCount; i++)
            {
                var seg = new VisualElement { name = "PartnerAiTutorialProgressSeg_" + i, pickingMode = PickingMode.Ignore };
                seg.AddToClassList("pd-tut-progress-seg");
                seg.style.flexGrow = 1;
                seg.style.width = StyleKeyword.Auto;
                seg.style.height = 6;
                seg.style.marginLeft = i == 0 ? 0 : 5;
                seg.style.borderTopLeftRadius = seg.style.borderTopRightRadius =
                    seg.style.borderBottomLeftRadius = seg.style.borderBottomRightRadius = 3;
                seg.style.borderTopWidth = seg.style.borderBottomWidth =
                    seg.style.borderLeftWidth = seg.style.borderRightWidth = 1f;
                seg.style.borderTopColor = seg.style.borderBottomColor =
                    seg.style.borderLeftColor = seg.style.borderRightColor = AntiqueGoldHairline;
                seg.style.backgroundColor = ObsidianProgressInactive;
                _progressSegments.Add(seg);
                _progressRow.Add(seg);
            }
            _card.Add(_progressRow);

            // Hero row: ícone do passo em moldura obsidiana + subtítulo "PASSO X / 7" + título dourado
            var heroRow = new VisualElement { name = "PartnerAiTutorialHeroRow", pickingMode = PickingMode.Ignore };
            heroRow.style.flexDirection = FlexDirection.Row;
            heroRow.style.alignItems = Align.Center;
            heroRow.style.marginTop = 4;
            heroRow.style.marginBottom = 8;
            heroRow.style.flexShrink = 0;

            _stepIconFrame = new VisualElement { name = "PartnerAiTutorialStepIconFrame", pickingMode = PickingMode.Ignore };
            _stepIconFrame.style.width = 52;
            _stepIconFrame.style.height = 52;
            _stepIconFrame.style.minWidth = 52;
            _stepIconFrame.style.minHeight = 52;
            _stepIconFrame.style.flexShrink = 0;
            _stepIconFrame.style.backgroundColor = ObsidianRecessFill;
            _stepIconFrame.style.borderTopWidth = _stepIconFrame.style.borderBottomWidth =
                _stepIconFrame.style.borderLeftWidth = _stepIconFrame.style.borderRightWidth = 1.5f;
            _stepIconFrame.style.borderTopColor = _stepIconFrame.style.borderBottomColor =
                _stepIconFrame.style.borderLeftColor = _stepIconFrame.style.borderRightColor = TutorialAaaTheme.GoldWarm;
            _stepIconFrame.style.borderTopLeftRadius = _stepIconFrame.style.borderTopRightRadius =
                _stepIconFrame.style.borderBottomLeftRadius = _stepIconFrame.style.borderBottomRightRadius = 10;
            _stepIconFrame.style.paddingLeft = _stepIconFrame.style.paddingRight =
                _stepIconFrame.style.paddingTop = _stepIconFrame.style.paddingBottom = 5;
            _stepIconFrame.style.alignItems = Align.Center;
            _stepIconFrame.style.justifyContent = Justify.Center;

            _stepIconImg = new Image
            {
                name = StepIconName,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            _stepIconImg.style.width = Length.Percent(100);
            _stepIconImg.style.height = Length.Percent(100);
            _stepIconFrame.Add(_stepIconImg);
            heroRow.Add(_stepIconFrame);

            var titleCol = new VisualElement { pickingMode = PickingMode.Ignore };
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            titleCol.style.marginLeft = 12;

            _stepText = new Label { name = "PartnerAiTutorialStepSubtitle", pickingMode = PickingMode.Ignore };
            _stepText.style.color = TutorialAaaTheme.GoldWarm;
            _stepText.style.fontSize = 11f;
            _stepText.style.unityFontStyleAndWeight = FontStyle.Bold;
            _stepText.style.marginBottom = 2;
            titleCol.Add(_stepText);

            _title = new Label { name = "PartnerAiTutorialTitle", pickingMode = PickingMode.Ignore };
            _title.AddToClassList("pd-tut-title");
            _title.style.color = TutorialAaaTheme.GoldBright;
            _title.style.fontSize = 20f;
            _title.style.unityFontStyleAndWeight = FontStyle.Bold;
            _title.style.whiteSpace = WhiteSpace.Normal;
            _title.style.marginBottom = 0;
            titleCol.Add(_title);

            heroRow.Add(titleCol);
            _card.Add(heroRow);

            // Divisor dourado
            var divider = new VisualElement { name = "PartnerAiTutorialDivider", pickingMode = PickingMode.Ignore };
            divider.AddToClassList("pd-tut-divider");
            divider.style.height = 1.5f;
            divider.style.backgroundColor = new Color(0.88f, 0.72f, 0.34f, 0.42f);
            divider.style.marginBottom = 8;
            divider.style.flexShrink = 0;
            _card.Add(divider);

            // Conteúdo rolável: mantém cabeçalho no topo e botões/dica no rodapé sem sobrepor nem cortar em 720p
            var contentScroll = new ScrollView(ScrollViewMode.Vertical) { name = "PartnerAiTutorialContentScroll" };
            contentScroll.style.flexGrow = 1;
            contentScroll.style.flexShrink = 1;
            contentScroll.style.minHeight = 0;
            contentScroll.style.marginBottom = 8;
            contentScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _syraaStrip = new AnuAiGuidePresenterStrip("PartnerAiTutorialSyraaStrip");
            contentScroll.Add(_syraaStrip);

            // Corpo explicativo
            _body = new Label { name = "PartnerAiTutorialBody", pickingMode = PickingMode.Ignore };
            _body.AddToClassList("pd-tut-body");
            _body.style.color = new Color(0.92f, 0.96f, 1.00f, 1f);
            _body.style.fontSize = 14f;
            _body.style.whiteSpace = WhiteSpace.Normal;
            _body.style.marginBottom = 10;
            _body.style.flexShrink = 0;
            contentScroll.Add(_body);

            // Caixa de destaque com caminho/atalho
            _calloutBox = new VisualElement { name = CalloutBoxName, pickingMode = PickingMode.Ignore };
            _calloutBox.style.backgroundColor = ObsidianPanelFill;
            _calloutBox.style.borderTopWidth = _calloutBox.style.borderBottomWidth =
                _calloutBox.style.borderRightWidth = 1f;
            _calloutBox.style.borderTopColor = _calloutBox.style.borderBottomColor =
                _calloutBox.style.borderRightColor = AntiqueGoldHairline;
            _calloutBox.style.borderLeftWidth = 3f;
            _calloutBox.style.borderLeftColor = TutorialAaaTheme.GoldWarm;
            _calloutBox.style.borderTopRightRadius = 6;
            _calloutBox.style.borderBottomRightRadius = 6;
            _calloutBox.style.paddingTop = 8;
            _calloutBox.style.paddingBottom = 8;
            _calloutBox.style.paddingLeft = 12;
            _calloutBox.style.paddingRight = 12;
            _calloutBox.style.marginBottom = 10;
            _calloutBox.style.flexShrink = 0;

            _calloutText = new Label { name = "PartnerAiTutorialCalloutText", pickingMode = PickingMode.Ignore };
            _calloutText.style.color = new Color(0.92f, 0.97f, 1.00f, 1f);
            _calloutText.style.fontSize = 12.5f;
            _calloutText.style.unityFontStyleAndWeight = FontStyle.Bold;
            _calloutText.style.whiteSpace = WhiteSpace.Normal;
            _calloutBox.Add(_calloutText);
            contentScroll.Add(_calloutBox);

            // Linha de keycaps esculpidos em UI Toolkit
            _keysRow = new VisualElement { name = KeysRowName, pickingMode = PickingMode.Ignore };
            _keysRow.AddToClassList("pd-tut-keys");
            _keysRow.style.flexDirection = FlexDirection.Row;
            _keysRow.style.flexWrap = Wrap.Wrap;
            _keysRow.style.justifyContent = Justify.Center;
            _keysRow.style.alignItems = Align.Center;
            _keysRow.style.backgroundColor = ObsidianRecessFill;
            _keysRow.style.borderTopWidth = _keysRow.style.borderBottomWidth =
                _keysRow.style.borderLeftWidth = _keysRow.style.borderRightWidth = 1f;
            _keysRow.style.borderTopColor = _keysRow.style.borderBottomColor =
                _keysRow.style.borderLeftColor = _keysRow.style.borderRightColor = AntiqueGoldBorder;
            _keysRow.style.borderTopLeftRadius = _keysRow.style.borderTopRightRadius =
                _keysRow.style.borderBottomLeftRadius = _keysRow.style.borderBottomRightRadius = 10;
            _keysRow.style.paddingTop = 8;
            _keysRow.style.paddingBottom = 4;
            _keysRow.style.paddingLeft = 10;
            _keysRow.style.paddingRight = 10;
            _keysRow.style.marginBottom = 4;
            _keysRow.style.flexShrink = 0;
            contentScroll.Add(_keysRow);
            _card.Add(contentScroll);

            // Rodapé de ações AAA (Pular secundário + Próximo/Concluir primário)
            var actionsRow = new VisualElement { name = "PartnerAiTutorialActionsRow", pickingMode = PickingMode.Ignore };
            actionsRow.AddToClassList("pd-tut-actions");
            actionsRow.style.flexDirection = FlexDirection.Row;
            actionsRow.style.justifyContent = Justify.SpaceBetween;
            actionsRow.style.alignItems = Align.Center;
            actionsRow.style.flexShrink = 0;

            _skipBtn = new Button(() => OnUiButtonClicked(SkipClicked))
            {
                name = SkipButtonName,
                focusable = false
            };
            _skipBtn.AddToClassList("pd-tw-btn");
            _skipBtn.AddToClassList("pd-tw-btn-slate");
            TutorialAaaTheme.ApplySecondaryButton(_skipBtn, height: 40f, minWidth: 136f, cyanTint: false);
            _skipBtn.style.fontSize = 12.5f;
            UIInputBlocker.AllowFreeCursorModifierClicks(_skipBtn);
            SetLocalizedText(_skipBtn, T("Pular", "Skip"));
            actionsRow.Add(_skipBtn);

            _nextBtn = new Button(() => OnUiButtonClicked(NextClicked))
            {
                name = NextButtonName,
                focusable = false
            };
            _nextBtn.AddToClassList("pd-tw-btn");
            _nextBtn.AddToClassList("pd-tw-btn-gold");
            TutorialAaaTheme.ApplyPrimaryButton(_nextBtn, height: 42f, minWidth: 184f);
            _nextBtn.style.fontSize = 13.5f;
            UIInputBlocker.AllowFreeCursorModifierClicks(_nextBtn);
            SetLocalizedText(_nextBtn, T("Próximo", "Next"));
            actionsRow.Add(_nextBtn);

            _card.Add(actionsRow);

            // Dica discreta de atalhos de teclado
            _keysHint = new Label { name = "PartnerAiTutorialKeysHint", pickingMode = PickingMode.Ignore };
            _keysHint.style.color = new Color(0.80f, 0.76f, 0.68f, 0.88f);
            _keysHint.style.fontSize = 10.5f;
            _keysHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _keysHint.style.marginTop = 6;
            _keysHint.style.flexShrink = 0;
            SetLocalizedText(_keysHint, T("[ENTER] Próximo  ·  [ESC] Pular", "[ENTER] Next  ·  [ESC] Skip"));
            _card.Add(_keysHint);

            _layer.Add(_card);
            _layer.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (IsOpen) Relayout();
            });
            _root.Add(_layer);

            UIInputBlocker.RegisterPickArea(_card);
            _built = true;
        }

        private static void ConfigureRootElement(VisualElement root)
        {
            if (root == null) return;
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.right = 0;
            root.style.bottom = 0;

            var ds = Resources.Load<StyleSheet>("UI/PlanetDiscoverDesignSystem");
            if (ds != null && !root.styleSheets.Contains(ds)) root.styleSheets.Add(ds);
            var cosmic = Resources.Load<StyleSheet>(CosmicTheme.UssResource);
            if (cosmic != null && !root.styleSheets.Contains(cosmic)) root.styleSheets.Add(cosmic);
            UIInputBlocker.RegisterPanelRoot(root);
        }

        private void EnsureAttachedToDocumentRoot()
        {
            if (Document == null || _layer == null) return;
            var docRoot = Document.rootVisualElement;
            if (docRoot == null || _layer.parent == docRoot) return;

            if (_root != null && _root != docRoot)
                UIInputBlocker.UnregisterPanelRoot(_root);

            _root = docRoot;
            ConfigureRootElement(_root);
            _layer.RemoveFromHierarchy();
            _root.Add(_layer);
        }

        private void OnUiButtonClicked(Action callback)
        {
            UIInputBlocker.SwallowPointer();
            var focused = _layer != null && _layer.panel != null && _layer.panel.focusController != null
                ? _layer.panel.focusController.focusedElement
                : null;
            if (focused != null) focused.Blur();
            callback?.Invoke();
        }

        public void TriggerNextForTests() => OnUiButtonClicked(NextClicked);
        public void TriggerSkipForTests() => OnUiButtonClicked(SkipClicked);

        public void ShowStep(int step)
        {
            if (!_built || _layer == null) return;
            EnsureAttachedToDocumentRoot();

            CurrentStep = Mathf.Clamp(step, 0, PartnerAiTutorialFlow.StepCount - 1);
            var c = GetStep(CurrentStep);
            bool isLast = CurrentStep >= PartnerAiTutorialFlow.StepCount - 1;

            if (_accentTopBar != null) _accentTopBar.style.backgroundColor = c.AccentColor;

            if (_kickerText != null)
            {
                SetLocalizedText(_kickerText, c.Category);
                _kickerText.style.color = c.AccentColor;
                _kickerText.style.backgroundColor = new Color(c.AccentColor.r * 0.14f, c.AccentColor.g * 0.14f, c.AccentColor.b * 0.14f, 0.94f);
                Color kickerBorder = CosmicTheme.WithAlpha(c.AccentColor, 0.56f);
                _kickerText.style.borderTopColor = _kickerText.style.borderBottomColor =
                    _kickerText.style.borderLeftColor = _kickerText.style.borderRightColor = kickerBorder;
            }

            int displayStep = CurrentStep + 1;
            int clampedStepIdx = CurrentStep;

            if (_stepCountBadge != null)
            {
                SetLocalizedText(_stepCountBadge, displayStep + "/" + PartnerAiTutorialFlow.StepCount);
            }

            if (_stepIconFrame != null)
            {
                _stepIconFrame.style.borderTopColor = _stepIconFrame.style.borderBottomColor =
                    _stepIconFrame.style.borderLeftColor = _stepIconFrame.style.borderRightColor = CosmicTheme.WithAlpha(c.AccentColor, 0.86f);
            }

            if (_stepIconImg != null)
            {
                var tex = !string.IsNullOrEmpty(c.IconResourcePath) ? Resources.Load<Texture2D>(c.IconResourcePath) : null;
                _stepIconImg.image = tex;
                _stepIconImg.tintColor = Color.white;
                if (_stepIconFrame != null)
                    _stepIconFrame.style.display = tex != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            for (int i = 0; i < _progressSegments.Count; i++)
            {
                var seg = _progressSegments[i];
                if (i < clampedStepIdx)
                {
                    seg.style.backgroundColor = TutorialAaaTheme.GoldWarm;
                    seg.style.borderTopColor = seg.style.borderBottomColor =
                        seg.style.borderLeftColor = seg.style.borderRightColor = Color.clear;
                }
                else if (i == clampedStepIdx)
                {
                    seg.style.backgroundColor = c.AccentColor;
                    seg.style.borderTopColor = seg.style.borderBottomColor =
                        seg.style.borderLeftColor = seg.style.borderRightColor = Color.clear;
                }
                else
                {
                    seg.style.backgroundColor = ObsidianProgressInactive;
                    seg.style.borderTopColor = seg.style.borderBottomColor =
                        seg.style.borderLeftColor = seg.style.borderRightColor = AntiqueGoldHairline;
                }
            }

            SetLocalizedText(_stepText, T(
                $"GUIA DA PARTY  ·  PASSO {displayStep} / {PartnerAiTutorialFlow.StepCount}",
                $"PARTY GUIDE  ·  STEP {displayStep} / {PartnerAiTutorialFlow.StepCount}"));
            SetLocalizedText(_title, c.Title);
            SetLocalizedText(_body, c.Body);
            _syraaStrip?.UpdateForTutorial(AnuAiCompanionTutorialId.PartnerAi, clampedStepIdx, playVoice: true);

            if (_calloutBox != null)
                _calloutBox.style.borderLeftColor = c.AccentColor;
            SetLocalizedText(_calloutText, c.CalloutPath ?? "");
            SetLocalizedText(_skipBtn, T("Pular", "Skip"));
            SetLocalizedText(_nextBtn, isLast ? T("Concluir", "Finish") : T("Próximo", "Next"));
            SetLocalizedText(_keysHint, isLast
                ? T("[ENTER] Concluir  ·  [ESC] Fechar", "[ENTER] Finish  ·  [ESC] Close")
                : T("[ENTER] Próximo  ·  [ESC] Pular", "[ENTER] Next  ·  [ESC] Skip"));

            RebuildKeycaps(c.Keys, c.AccentColor);

            if (!IsOpen)
            {
                IsOpen = true;
                _openCount++;
                _layer.style.display = DisplayStyle.Flex;
                // Não bloqueia PartyUiInputGate nem UIInputBlocker.SetModalOpen: o jogador precisa poder apertar
                // [W/A/S/D], [TAB], [Y], [1–4], [I] e clicar no HUD/painéis enquanto lê cada passo do tutorial!
                GameCursorTheme.SetUiPointerRequired(CursorOwnerId, true);
                InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.Tutorial);
            }

            Relayout();
            _anim = 0f;
            ApplyAnim(0f);
        }

        private void RebuildKeycaps(string[] keys, Color accent)
        {
            if (_keysRow == null) return;
            _keysRow.Clear();
            if (keys == null || keys.Length == 0)
            {
                _keysRow.style.display = DisplayStyle.None;
                return;
            }

            _keysRow.style.display = DisplayStyle.Flex;
            Color rimColor = CosmicTheme.WithAlpha(accent, 0.72f);
            for (int i = 0; i < keys.Length; i++)
            {
                var cap = new Label { name = "PartnerAiTutorialKeycap_" + i, pickingMode = PickingMode.Ignore };
                cap.AddToClassList("pd-keycap");
                cap.AddToClassList("pd-tut-keycap-modern");
                cap.style.minWidth = 42;
                cap.style.height = 36;
                cap.style.paddingLeft = 11;
                cap.style.paddingRight = 11;
                cap.style.marginLeft = 3;
                cap.style.marginRight = 3;
                cap.style.marginBottom = 4;
                cap.style.backgroundColor = ObsidianKeycapFill;
                cap.style.borderTopWidth = 1f;
                cap.style.borderLeftWidth = 1f;
                cap.style.borderRightWidth = 1f;
                cap.style.borderBottomWidth = 3f;
                cap.style.borderTopColor = new Color(1.00f, 0.94f, 0.74f, 0.72f);
                cap.style.borderLeftColor = rimColor;
                cap.style.borderRightColor = rimColor;
                cap.style.borderBottomColor = new Color(0.52f, 0.38f, 0.11f, 0.92f);
                cap.style.borderTopLeftRadius = cap.style.borderTopRightRadius =
                    cap.style.borderBottomLeftRadius = cap.style.borderBottomRightRadius = 8;
                cap.style.color = TutorialAaaTheme.GoldBright;
                cap.style.fontSize = 13f;
                cap.style.unityFontStyleAndWeight = FontStyle.Bold;
                cap.style.unityTextAlign = TextAnchor.MiddleCenter;
                cap.style.whiteSpace = WhiteSpace.NoWrap;
                SetLocalizedText(cap, keys[i] ?? "");
                _keysRow.Add(cap);
            }
        }

        private void Relayout()
        {
            if (!_built || !IsOpen || _card == null) return;

            float vw = (_layer != null && IsFinite(_layer.layout.width) && _layer.layout.width > 100f)
                ? _layer.layout.width
                : GameplayTutorialLayout.ReferenceWidth;
            float vh = (_layer != null && IsFinite(_layer.layout.height) && _layer.layout.height > 100f)
                ? _layer.layout.height
                : GameplayTutorialLayout.ReferenceHeight;

            ComputeStepLayout(
                CurrentStep,
                vw,
                vh,
                HudSafeArea.RightInset,
                out Rect cardRect,
                out bool hasSpotlight,
                out Rect spotlightRect,
                out Color spotAccent);

            _card.style.left = cardRect.x;
            _card.style.top = cardRect.y;
            _card.style.width = cardRect.width;
            _card.style.height = StyleKeyword.Auto;
            _card.style.minHeight = Mathf.Min(cardRect.height, 220f);
            _card.style.maxHeight = cardRect.height;
            _card.style.overflow = Overflow.Hidden;

            bool compactVertical = cardRect.height < 500f;
            if (_body != null)
            {
                _body.style.fontSize = compactVertical ? 13f : 14f;
                _body.style.marginBottom = compactVertical ? 6f : 10f;
            }
            if (_calloutBox != null)
                _calloutBox.style.marginBottom = compactVertical ? 6f : 10f;
            if (_keysRow != null)
                _keysRow.style.marginBottom = compactVertical ? 6f : 10f;

            if (_spotlight == null) return;
            if (hasSpotlight)
            {
                bool usedLive = false;
                if (LiveTargetResolver != null)
                {
                    VisualElement liveEl = null;
                    try { liveEl = LiveTargetResolver(CurrentStep); } catch { liveEl = null; }
                    if (TryGetLiveElementRect(liveEl, out Rect liveRect))
                    {
                        Rect clampedLive = TutorialSpotlightCoach.ClampSpotlightRect(liveRect, vw, vh);
                        Rect expandedLive = TutorialSpotlightCoach.ClampSpotlightRect(
                            TutorialSpotlightCoach.ExpandRect(clampedLive, SpotlightPadding),
                            vw,
                            vh);
                        var ptr = TutorialSpotlightCoach.ComputePointerPlacement(expandedLive, cardRect, vw, vh);
                        if (!cardRect.Overlaps(expandedLive)
                            && !cardRect.Overlaps(clampedLive)
                            && !ptr.Bounds.Overlaps(cardRect)
                            && !ptr.Bounds.Overlaps(expandedLive))
                        {
                            spotlightRect = clampedLive;
                            usedLive = true;
                        }
                    }
                }
                _hadAppliedLiveSpot = usedLive;
                _lastAppliedSpotRect = spotlightRect;
                _spotlight.SetAvoidCardRect(cardRect);
                _spotlight.FocusRect(spotlightRect, padding: SpotlightPadding, accent: spotAccent);
            }
            else
            {
                _hadAppliedLiveSpot = false;
                _lastAppliedSpotRect = default;
                _spotlight.ClearAvoidCardRect();
                _spotlight.SetBackdropBlurOnly(true);
            }
        }

        private bool TryGetLiveElementRect(VisualElement el, out Rect rect)
        {
            rect = default;
            if (el == null || el.panel == null || _spotlight == null || _spotlight.panel == null) return false;
            if (el.resolvedStyle.display == DisplayStyle.None) return false;
            Rect wb = el.worldBound;
            if (!IsFinite(wb.x) || !IsFinite(wb.y) || !IsFinite(wb.width) || !IsFinite(wb.height)) return false;
            if (wb.width < 4f || wb.height < 4f) return false;
            Vector2 tl = _spotlight.WorldToLocal(new Vector2(wb.xMin, wb.yMin));
            Vector2 br = _spotlight.WorldToLocal(new Vector2(wb.xMax, wb.yMax));
            rect = Rect.MinMaxRect(tl.x, tl.y, br.x, br.y);
            return IsFinite(rect.x) && IsFinite(rect.y) && IsFinite(rect.width) && IsFinite(rect.height)
                && rect.width >= 4f && rect.height >= 4f;
        }

        public void Hide()
        {
            CloseInternal();
        }

        private void CloseInternal()
        {
            bool wasOpen = IsOpen;
            if (wasOpen)
            {
                IsOpen = false;
                ClosedOnFrame = Time.frameCount;
                _openCount = Mathf.Max(0, _openCount - 1);
            }
            CurrentStep = -1;
            _hadAppliedLiveSpot = false;
            _lastAppliedSpotRect = default;
            _syraaStrip?.StopVoiceAndReset();
            _spotlight?.ClearFocus();
            if (_layer != null) _layer.style.display = DisplayStyle.None;
            PartyUiInputGate.Set("ai-tutorial", false);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
            ReleaseInvulnerability();
        }

        public void ApplyAnim(float dt)
        {
            _anim += Mathf.Max(0f, dt);
            float t = Mathf.Clamp01(_anim / 0.22f);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            if (_card != null)
            {
                _card.style.opacity = Mathf.Lerp(0.08f, 1f, e);
                float sc = Mathf.Lerp(0.95f, 1f, e);
                _card.style.scale = new Scale(new Vector3(sc, sc, 1f));
                _card.style.translate = new Translate((1f - e) * 42f, 0f, 0f);
            }
        }

        /// <summary>
        /// Teclas do tutorial: Enter avança (quando nenhum outro modal consome Enter) e Esc pula
        /// (quando nenhum outro painel como IA/Ficha está aberto para fechar primeiro).
        /// Todas as demais teclas do jogo ([W/A/S/D], [TAB], [Y], [1–4], [I], [1–8], [F]) seguem livres!
        /// </summary>
        private void Update()
        {
            if (!IsOpen) return;
            ApplyAnim(Time.unscaledDeltaTime);

            // Reavalia alvo vivo em todos os passos com spotlight (0..5) quando HUD, painel da IA ou Ficha mudam.
            if (LiveTargetResolver != null && CurrentStep >= 0 && CurrentStep <= 5
                && Time.realtimeSinceStartup >= _nextLiveSyncTime)
            {
                _nextLiveSyncTime = Time.realtimeSinceStartup + 0.15f;
                VisualElement liveEl = null;
                try { liveEl = LiveTargetResolver(CurrentStep); } catch { liveEl = null; }
                bool hasLiveNow = TryGetLiveElementRect(liveEl, out Rect liveRect);
                bool changed = hasLiveNow != _hadAppliedLiveSpot
                    || (hasLiveNow && (Mathf.Abs(liveRect.x - _lastAppliedSpotRect.x) > 1.5f
                        || Mathf.Abs(liveRect.y - _lastAppliedSpotRect.y) > 1.5f
                        || Mathf.Abs(liveRect.width - _lastAppliedSpotRect.width) > 1.5f
                        || Mathf.Abs(liveRect.height - _lastAppliedSpotRect.height) > 1.5f));
                if (changed) Relayout();
            }

            if (_anim < 0.15f) return;

            bool canConfirm = CanHandleConfirmKey == null || CanHandleConfirmKey();
            bool confirmPressed = GameInputBindings.WasPressed(GameInputAction.Confirm)
                || (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonSouth.wasPressedThisFrame);
            if (canConfirm && confirmPressed)
            {
                OnUiButtonClicked(NextClicked);
                return;
            }

            if (_suppressCancelFrame != Time.frameCount
                && (CanHandleCancelKey == null || CanHandleCancelKey())
                && DesktopInputRouter.WasCloseModalPressed())
            {
                OnUiButtonClicked(SkipClicked);
            }
        }

        private void OnEnable()
        {
            HudSafeArea.Changed -= Relayout;
            HudSafeArea.Changed += Relayout;
            if (IsOpen)
            {
                EnsureAttachedToDocumentRoot();
                Relayout();
            }
        }

        private void OnDisable()
        {
            HudSafeArea.Changed -= Relayout;
            if (IsOpen)
                CloseInternal();
            else
            {
                _syraaStrip?.StopVoiceAndReset();
                PartyUiInputGate.Set("ai-tutorial", false);
                GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
            }
            ReleaseInvulnerability();
        }

        private void OnDestroy()
        {
            HudSafeArea.Changed -= Relayout;
            if (IsOpen)
                CloseInternal();
            else
                _syraaStrip?.StopVoiceAndReset();
            _spotlight?.DisposeBlurResources();
            UIInputBlocker.UnregisterPickArea(_card);
            UIInputBlocker.UnregisterPanelRoot(_root);
            PartyUiInputGate.Set("ai-tutorial", false);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
            ReleaseInvulnerability();

            if (_docGo != null)
            {
                if (Application.isPlaying) Destroy(_docGo);
                else DestroyImmediate(_docGo);
                _docGo = null;
            }
            if (_panelSettings != null)
            {
                if (Application.isPlaying) Destroy(_panelSettings);
                else DestroyImmediate(_panelSettings);
                _panelSettings = null;
            }
            Document = null;
        }
    }
}

