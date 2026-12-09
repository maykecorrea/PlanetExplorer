using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Tutorial AAA estilizado (7 passos, pulável, não bloqueante e bilíngue PT-BR/EN) exibido automaticamente
    /// na 1ª vez que um novo herói entra na Party:
    ///   1) Novo parceiro & troca de líder ([TAB])
    ///   2) Abrir Controle da IA ([Y])
    ///   3) Modos de comportamento, alvo, habilidades & poções da IA
    ///   4) Onde equipar armas, armaduras e gemas no parceiro ([I] → Barra PARTY → GEAR)
    ///   5) Atributos & Auto Upgrade de Nível (AUTO LVL UP: MANUAL / AUTO)
    ///   6) Árvore de Habilidades & envio automático para a barra (1–8)
    ///   7) Afinidade de grupo & trabalho em equipe
    /// Mantém o mundo e todos os atalhos de gameplay/party jogáveis para o jogador poder apertar
    /// as próprias teclas explicadas em cada passo ([W/A/S/D], [TAB], [Y], [1–4], [I], [1–8]).
    /// Flag no save: Chapter01TrilogyProgressState.PartnerAiTutorialSeen.
    /// </summary>
    public sealed class PartnerAiTutorialOverlay : MonoBehaviour
    {
        public const int SortingOrder = 290; // acima do painel da IA (275) e da ficha (200): o passo aponta para eles
        private const string CursorOwnerId = "party-ai-tutorial";

        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }

        /// <summary>Algum tutorial da IA aberto (ex.: o painel da IA desliza para a esquerda para não ficar coberto).</summary>
        public static bool AnyOpen => _openCount > 0;
        private static int _openCount;
        public int CurrentStep { get; private set; } = -1;
        public int ClosedOnFrame { get; private set; } = -1;

        public event Action NextClicked;
        public event Action SkipClicked;

        /// <summary>Permite avançar com Enter somente quando não há outro modal/ficha consumindo Enter.</summary>
        public Func<bool> CanHandleConfirmKey;
        /// <summary>Permite pular com Esc somente quando não há outro painel (IA/Ficha/Loja) para fechar primeiro.</summary>
        public Func<bool> CanHandleCancelKey;

        private RectTransform _card, _keys;
        private Text _kickerText, _stepText, _title, _body, _calloutText, _nextLabel, _skipLabel;
        private Image _accentTopBar, _calloutLeftBar, _badgeBg;
        private RawImage _stepIconImg;
        private readonly List<Image> _progressDots = new List<Image>();
        private CanvasGroup _group;
        private float _anim;
        private int _suppressCancelFrame = -1;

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

        public void Build(Transform host)
        {
            if (Canvas != null) return;
            Canvas = PartyUiKit.CreateCanvas(host, "PartnerAiTutorialCanvas", SortingOrder);
            var root = PartyUiKit.Stretch(PartyUiKit.Rect(Canvas.transform, "TutorialRoot"));
            _group = root.gameObject.AddComponent<CanvasGroup>();

            // Cartão principal AAA à direita (540 × 636) com moldura de vidro cósmico + faixa neon superior + caixa de caminho
            _card = PartyUiKit.Place(PartyUiKit.Rect(root, "TutorialCard"), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-34f, -12f), new Vector2(540f, 636f));

            // Fundo sólido escuro-obsidiana atrás da moldura para contraste 100% nítido
            var solidBg = PartyUiKit.Solid(_card, "CardSolidBg", new Color(0.022f, 0.036f, 0.072f, 0.97f));
            PartyUiKit.Stretch((RectTransform)solidBg.transform, 18f, 18f, 18f, 18f);
            solidBg.raycastTarget = true;

            PartyUiKit.Frame(_card, PartyUiKit.TexGlassCard, PartyUiKit.BorderGlass, 1.25f);

            // Faixa luminosa superior na cor do passo
            _accentTopBar = PartyUiKit.Solid(_card, "TopAccentBar", new Color(0.32f, 0.88f, 1f, 0.92f));
            PartyUiKit.Place((RectTransform)_accentTopBar.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -34f), new Vector2(-116f, 3f));

            // Kicker de categoria + contador de passos
            _badgeBg = PartyUiKit.Solid(_card, "CategoryPillBg", new Color(0.06f, 0.14f, 0.24f, 0.94f));
            var badgeRt = PartyUiKit.Place((RectTransform)_badgeBg.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(360f, 28f));
            _kickerText = PartyUiKit.Label(badgeRt, "Kicker", "", PartyUiKit.BodyFont, 12, new Color(0.46f, 0.94f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_kickerText.transform, 8f, 0f, 8f, 0f);

            // Barra segmentada de progresso (7 passos)
            var dotsHost = PartyUiKit.Place(PartyUiKit.Rect(_card, "ProgressDots"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(340f, 8f));
            var dotsLayout = dotsHost.gameObject.AddComponent<HorizontalLayoutGroup>();
            dotsLayout.spacing = 6f;
            dotsLayout.childAlignment = TextAnchor.MiddleCenter;
            dotsLayout.childControlWidth = true;
            dotsLayout.childControlHeight = true;
            dotsLayout.childForceExpandWidth = true;
            dotsLayout.childForceExpandHeight = true;
            _progressDots.Clear();
            for (int i = 0; i < PartnerAiTutorialFlow.StepCount; i++)
            {
                var seg = PartyUiKit.Solid(dotsHost, "Dot_" + i, new Color(0.20f, 0.28f, 0.42f, 0.72f));
                _progressDots.Add(seg);
            }

            // Brasão de ícone do passo + título em ouro solar
            var iconFrame = PartyUiKit.Solid(_card, "StepIconFrame", new Color(0.03f, 0.06f, 0.12f, 0.98f));
            var iconRt = PartyUiKit.Place((RectTransform)iconFrame.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(54f, 54f));
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(iconRt, false);
            PartyUiKit.Stretch((RectTransform)iconGo.transform, 6f, 6f, 6f, 6f);
            _stepIconImg = iconGo.GetComponent<RawImage>();
            _stepIconImg.raycastTarget = false;

            _stepText = PartyUiKit.Label(_card, "Step", "", PartyUiKit.BodyFont, 12, PartyUiKit.GoldDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Place((RectTransform)_stepText.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -162f), new Vector2(-120f, 20f));

            _title = PartyUiKit.Label(_card, "Title", "", PartyUiKit.TitleFont, 24, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Place((RectTransform)_title.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -184f), new Vector2(-96f, 44f));
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 15;
            _title.resizeTextMaxSize = 24;

            var div = PartyUiKit.Solid(_card, "Div", new Color(1f, 0.82f, 0.45f, 0.42f));
            PartyUiKit.Place((RectTransform)div.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -234f), new Vector2(-130f, 2f));

            _body = PartyUiKit.Label(_card, "Body", "", PartyUiKit.BodyFont, 17, PartyUiKit.TextMain, TextAnchor.UpperCenter);
            PartyUiKit.Place((RectTransform)_body.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -248f), new Vector2(-104f, 146f));
            _body.lineSpacing = 1.16f;

            // Caixa de destaque (onde clicar / qual atalho usar) com barra lateral neon
            var calloutBg = PartyUiKit.Solid(_card, "CalloutBox", new Color(0.04f, 0.08f, 0.15f, 0.96f));
            var calloutRt = PartyUiKit.Place((RectTransform)calloutBg.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 198f), new Vector2(-104f, 46f));
            _calloutLeftBar = PartyUiKit.Solid(calloutRt, "CalloutAccent", new Color(0.32f, 0.88f, 1f, 0.95f));
            PartyUiKit.Place((RectTransform)_calloutLeftBar.transform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(4f, 0f));
            _calloutText = PartyUiKit.Label(calloutRt, "CalloutText", "", PartyUiKit.BodyFont, 13, new Color(0.92f, 0.97f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_calloutText.transform, 14f, 4f, 10f, 4f);
            _calloutText.resizeTextForBestFit = true;
            _calloutText.resizeTextMinSize = 10;
            _calloutText.resizeTextMaxSize = 13;

            _keys = PartyUiKit.Place(PartyUiKit.Rect(_card, "Keys"), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 134f), new Vector2(-104f, 54f));
            var hl = _keys.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = false; hl.childControlHeight = false;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;

            var skip = PartyUiKit.Button(_card, "BtnSkip", "Pular", PartyUiKit.ButtonStyle.Ghost, () => OnUiButtonClicked(SkipClicked), out _skipLabel);
            PartyUiKit.Place((RectTransform)skip.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 56), new Vector2(170, 56));
            var next = PartyUiKit.Button(_card, "BtnNext", "Próximo", PartyUiKit.ButtonStyle.Gold, () => OnUiButtonClicked(NextClicked), out _nextLabel);
            PartyUiKit.Place((RectTransform)next.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-56, 52), new Vector2(214, 62));

            Canvas.gameObject.SetActive(false);
        }

        private static void OnUiButtonClicked(Action callback)
        {
            UIInputBlocker.SwallowPointer();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            callback?.Invoke();
        }

        public void ShowStep(int step)
        {
            if (Canvas == null) return;
            CurrentStep = step;
            var c = GetStep(step);
            bool isLast = step >= PartnerAiTutorialFlow.StepCount - 1;

            if (_kickerText != null)
            {
                _kickerText.text = c.Category;
                _kickerText.color = c.AccentColor;
            }
            if (_accentTopBar != null) _accentTopBar.color = c.AccentColor;
            if (_calloutLeftBar != null) _calloutLeftBar.color = c.AccentColor;
            if (_badgeBg != null) _badgeBg.color = new Color(c.AccentColor.r * 0.16f, c.AccentColor.g * 0.16f, c.AccentColor.b * 0.20f, 0.94f);
            if (_stepIconImg != null)
            {
                var tex = !string.IsNullOrEmpty(c.IconResourcePath) ? Resources.Load<Texture2D>(c.IconResourcePath) : null;
                _stepIconImg.texture = tex;
                _stepIconImg.enabled = tex != null;
                _stepIconImg.color = Color.white;
            }

            for (int i = 0; i < _progressDots.Count; i++)
            {
                if (i < step) _progressDots[i].color = PartyUiKit.Gold;
                else if (i == step) _progressDots[i].color = c.AccentColor;
                else _progressDots[i].color = new Color(0.20f, 0.28f, 0.42f, 0.65f);
            }

            _stepText.text = T(
                $"GUIA DA PARTY  ·  PASSO {step + 1} / {PartnerAiTutorialFlow.StepCount}",
                $"PARTY GUIDE  ·  STEP {step + 1} / {PartnerAiTutorialFlow.StepCount}");
            _title.text = c.Title;
            _body.text = c.Body;
            if (_calloutText != null) _calloutText.text = c.CalloutPath ?? "";
            if (_skipLabel != null) _skipLabel.text = T("Pular", "Skip");
            _nextLabel.text = isLast ? T("Concluir", "Finish") : T("Próximo", "Next");

            for (int i = _keys.childCount - 1; i >= 0; i--)
            {
                var ch = _keys.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(ch); else DestroyImmediate(ch);
            }
            if (c.Keys != null) foreach (var k in c.Keys) PartyUiKit.Keycap(_keys, k, 48f);
            if (!IsOpen)
            {
                IsOpen = true;
                _openCount++;
                Canvas.gameObject.SetActive(true);
                // Não bloqueia PartyUiInputGate: o jogador precisa poder apertar [W/A/S/D], [TAB], [Y], [1–4], [I]
                // e clicar no HUD/painéis enquanto lê cada passo do tutorial!
                GameCursorTheme.SetUiPointerRequired(CursorOwnerId, true);
            }
            _anim = 0f;
            ApplyAnim(0f);
        }

        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ClosedOnFrame = Time.frameCount;
            _openCount = Mathf.Max(0, _openCount - 1);
            CurrentStep = -1;
            Canvas.gameObject.SetActive(false);
            PartyUiInputGate.Set("ai-tutorial", false);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
        }

        public void ApplyAnim(float dt)
        {
            _anim += dt;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_anim / 0.22f), 3f);
            if (_group != null) _group.alpha = e;
            if (_card != null) _card.anchoredPosition = new Vector2(-34f + (1f - e) * 42f, -12f);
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
            if (_anim < 0.15f) return;

            bool canConfirm = CanHandleConfirmKey == null || CanHandleConfirmKey();
            bool confirmPressed = GameInputBindings.WasPressed(GameInputAction.Confirm)
                || (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonSouth.wasPressedThisFrame);
            if (canConfirm && confirmPressed)
            {
                NextClicked?.Invoke();
                return;
            }

            if (_suppressCancelFrame != Time.frameCount
                && (CanHandleCancelKey == null || CanHandleCancelKey())
                && DesktopInputRouter.WasCloseModalPressed())
            {
                SkipClicked?.Invoke();
            }
        }

        private void OnDisable()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ClosedOnFrame = Time.frameCount;
            _openCount = Mathf.Max(0, _openCount - 1);
            PartyUiInputGate.Set("ai-tutorial", false);
            GameCursorTheme.SetUiPointerRequired(CursorOwnerId, false);
        }
    }
}
