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

        private static bool IsEn => LocalizationCatalog.IsEnglishActive;

        /// <summary>Textos e estilo dos 7 passos completos (PT-BR e Inglês, com teclas reais do jogo).</summary>
        public static StepContent GetStep(int step)
        {
            string y = PartyCompanionDirector.AiPanelKeyLabel;
            bool en = IsEn;
            Color cyan = new Color(0.32f, 0.88f, 1.00f, 1f);
            Color gold = new Color(0.98f, 0.84f, 0.36f, 1f);
            Color emerald = new Color(0.30f, 0.94f, 0.68f, 1f);
            Color violet = new Color(0.76f, 0.56f, 1.00f, 1f);

            switch (step)
            {
                case 0:
                    return new StepContent
                    {
                        Category = en ? "NEW HERO IN PARTY" : "NOVO HERÓI NA PARTY",
                        Title = en ? "Your Partner Fights With You" : "Seu Parceiro Luta ao Seu Lado",
                        Body = en
                            ? "Your new companion follows you across every map, fights beside you and teleports back if left behind. Press [TAB] anytime to take direct control of another hero in your party."
                            : "Seu novo companheiro acompanha você por todo o mapa, luta ao seu lado e se aproxima se ficar para trás. Aperte [TAB] a qualquer momento para controlar diretamente outro herói do grupo.",
                        CalloutPath = en
                            ? "▸ [TAB] Switch active hero  ·  Portraits on top-left HUD"
                            : "▸ [TAB] Trocar herói controlado  ·  Retratos no topo esquerdo",
                        IconResourcePath = "Textures/UI/party/icon_ai_mode_follow",
                        AccentColor = cyan,
                        Keys = new[] { "W", "A", "S", "D", "TAB" }
                    };
                case 1:
                    return new StepContent
                    {
                        Category = en ? "PARTNER AI SETUP" : "CONFIGURAÇÃO DA IA",
                        Title = en ? "Open AI Control Panel" : "Abra o Controle da IA",
                        Body = en
                            ? $"Press [{y}] or click your partner's portrait under your hero card to open the AI Control Panel. There you monitor HP, MP and customize how each ally behaves in battle."
                            : $"Aperte [{y}] ou clique no retrato do parceiro abaixo do seu cartão para abrir o Controle da IA. Lá você acompanha HP, MP e ajusta como cada aliado age em batalha.",
                        CalloutPath = en
                            ? $"▸ Press [{y}] or click partner portrait on the left HUD"
                            : $"▸ Aperte [{y}] ou clique no retrato do parceiro na esquerda",
                        IconResourcePath = "Textures/UI/party/icon_ai_mode_defensive",
                        AccentColor = cyan,
                        Keys = new[] { y }
                    };
                case 2:
                    return new StepContent
                    {
                        Category = en ? "AI BEHAVIOR & POTIONS" : "MODOS DA IA & POÇÕES",
                        Title = en ? "Modes, Targets & Auto-Potions" : "Modos, Alvos & Poções da IA",
                        Body = en
                            ? "Choose Aggressive (engages nearby foes), Defensive (protects the party), Passive (only counters) or Follow (avoids combat). You can also set target focus, save Ultimates for bosses, and choose the HP% to auto-drink potions."
                            : "Escolha Agressivo (ataca inimigos próximos), Defensivo (protege o grupo), Passivo (só revida) ou Seguir (evita luta). Também dá para definir prioridade de alvo, guardar a Suprema para chefes e o % de HP para beber poções.",
                        CalloutPath = en
                            ? "▸ AI Panel: Behavior Mode · Target · Ultimates · Auto-Potion HP%"
                            : "▸ Painel IA: Modo · Alvo · Supremas · Poção automática por HP%",
                        IconResourcePath = "Textures/UI/party/icon_ai_mode_aggressive",
                        AccentColor = gold,
                        Keys = new[] { "1", "2", "3", "4" }
                    };
                case 3:
                    return new StepContent
                    {
                        Category = en ? "COMPANION EQUIPMENT" : "EQUIPAMENTOS DO PARCEIRO",
                        Title = en ? "Where to Equip Gear & Gems" : "Onde Equipar Itens & Gemas Nele",
                        Body = en
                            ? "Open the Character Sheet with [I] and click your partner's name pill in the PARTY (2/5 ACTIVE) bar at the top. Then open the GEAR tab to equip weapons, armor, accessories and socket Gems across all 11 slots!"
                            : "Abra a Ficha do Personagem com [I] e clique no nome do parceiro na barra PARTY (2/5 ATIVOS) no topo. Depois abra a aba EQUIPAMENTOS para equipar armas, armaduras, anéis e encaixar Gemas nos 11 slots!",
                        CalloutPath = en
                            ? "▸ [I] Sheet → Top bar: PARTY → Select Partner → GEAR (11 slots)"
                            : "▸ [I] Ficha → Barra topo: PARTY → Clique no Parceiro → EQUIPAMENTOS",
                        IconResourcePath = "Textures/UI/Tabs/tab_equipment_icon",
                        AccentColor = gold,
                        Keys = new[] { "I" }
                    };
                case 4:
                    return new StepContent
                    {
                        Category = en ? "AUTO LEVEL-UP" : "AUTO UPGRADE DE NÍVEL",
                        Title = en ? "Enable Automatic Level-Up" : "Como Ativar Auto Upgrade de Nível",
                        Body = en
                            ? "Inside the Character Sheet ([I]), look at the top-right button 'AUTO LVL UP: MANUAL'. Click it to switch to AUTO so your hero and party automatically invest attribute points on every level-up — or keep MANUAL to spend them in the LEVEL tab."
                            : "Dentro da Ficha ([I]), veja o botão no canto superior direito 'AUTO LVL UP: MANUAL'. Clique nele para ativar AUTO e distribuir pontos de atributo automaticamente ao subir de nível — ou deixe MANUAL para distribuir na aba NÍVEL.",
                        CalloutPath = en
                            ? "▸ [I] Sheet → Top-right button: [AUTO LVL UP: MANUAL / AUTO]"
                            : "▸ [I] Ficha → Botão topo direito: [AUTO LVL UP: MANUAL / AUTO]",
                        IconResourcePath = "Textures/UI/Tabs/tab_attributes_icon",
                        AccentColor = emerald,
                        Keys = new[] { "I" }
                    };
                case 5:
                    return new StepContent
                    {
                        Category = en ? "SKILLS & HOTBAR" : "MAGIAS & BARRA RÁPIDA",
                        Title = en ? "Unlock Skills & Quick-Equip" : "Habilitar Magias & Barra Rápida",
                        Body = en
                            ? "In the SKILLS tab ([I]), spend JP to unlock new abilities for any party hero. The first time you learn a new active skill it enters the first empty hotbar slot automatically — and right-click or double-click assigns skills straight to your bar!"
                            : "Na aba MAGIAS ([I]), gaste JP para habilitar novas habilidades para qualquer herói. Na 1ª vez que habilitar uma magia nova ela entra automaticamente no 1º espaço vazio da barra — e clique direito ou duplo clique equipa direto!",
                        CalloutPath = en
                            ? "▸ [I] Sheet → SKILLS tab → Learn (auto-equips) · Right/2× Click"
                            : "▸ [I] Ficha → Aba MAGIAS → Aprender (vai pra barra) · Dir./2× Clique",
                        IconResourcePath = "Textures/UI/Tabs/tab_skilltree_icon",
                        AccentColor = violet,
                        Keys = new[] { "I", "1", "8" }
                    };
                default:
                    return new StepContent
                    {
                        Category = en ? "PARTY AFFINITY" : "AFINIDADE & EQUIPE",
                        Title = en ? "Grow Stronger Together" : "Afinidade & Combate em Equipe",
                        Body = en
                            ? "Every battle fought together grants Affinity XP to all active party members simultaneously, unlocking permanent combat bonuses (+5% to +25%). You can revisit AI Control ([Y]) or Character Sheet ([I]) whenever you want!"
                            : "Cada batalha lutada em grupo gera XP de Afinidade para todos os membros ativos ao mesmo tempo, liberando bônus permanentes de combate (+5% até +25%). Você pode abrir o Controle da IA ([Y]) ou a Ficha ([I]) quando quiser!",
                        CalloutPath = en
                            ? $"▸ [{y}] AI Control  ·  [I] Gear & Auto Lvl Up  ·  [TAB] Switch Hero"
                            : $"▸ [{y}] Controle IA  ·  [I] Equipar & Auto Lvl Up  ·  [TAB] Trocar Herói",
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

            // Cartão principal AAA à direita (540 × 630) com moldura de vidro cósmico + faixa neon superior + caixa de caminho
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
            bool en = IsEn;
            bool isLast = step >= PartnerAiTutorialFlow.StepCount - 1;

            if (_kickerText != null)
            {
                _kickerText.text = $"✦  {c.Category}  ✦";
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

            _stepText.text = en
                ? $"PARTY GUIDE  ·  STEP {step + 1} / {PartnerAiTutorialFlow.StepCount}"
                : $"GUIA DA PARTY  ·  PASSO {step + 1} / {PartnerAiTutorialFlow.StepCount}";
            _title.text = c.Title;
            _body.text = c.Body;
            if (_calloutText != null) _calloutText.text = c.CalloutPath ?? "";
            if (_skipLabel != null) _skipLabel.text = en ? "Skip" : "Pular";
            _nextLabel.text = isLast ? (en ? "Finish" : "Concluir") : (en ? "Next" : "Próximo");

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
