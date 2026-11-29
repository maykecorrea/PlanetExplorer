using System;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Tutorial curto (4 passos, pulável) do Controle da IA, no mesmo estilo do cartão do tutorial de jogabilidade
    /// (feat/tutorial-intro: moldura frame_login_glass_card = pd-frame-card, teclas no frame_card_slot = pd-frame-keycap,
    /// botões btn_login_gold_primary / input_login_field_bar). Fica do lado direito da tela para não cobrir o painel.
    /// Flag no save: Chapter01TrilogyProgressState.PartnerAiTutorialSeen.
    /// </summary>
    public sealed class PartnerAiTutorialOverlay : MonoBehaviour
    {
        public const int SortingOrder = 290; // acima do painel da IA (275): o passo aponta para ele
        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }

        /// <summary>Algum tutorial da IA aberto (o painel não fecha com Esc/Y por baixo dele).</summary>
        public static bool AnyOpen => _openCount > 0;
        private static int _openCount;
        public int CurrentStep { get; private set; } = -1;

        public event Action NextClicked;
        public event Action SkipClicked;

        private RectTransform _card, _keys;
        private Text _stepText, _title, _body, _nextLabel;
        private CanvasGroup _group;
        private float _anim;

        public struct StepContent
        {
            public string Title;
            public string Body;
            public string[] Keys;
        }

        /// <summary>Textos dos 4 passos (teclas reais do jogo; a do painel vem de PartyCompanionDirector).</summary>
        public static StepContent GetStep(int step)
        {
            string y = PartyCompanionDirector.AiPanelKeyLabel;
            switch (step)
            {
                case 0:
                    return new StepContent
                    {
                        Title = "Seu parceiro te acompanha",
                        Body = "Valerius segue você pelo mapa: anda quando você anda, corre quando fica para trás e reaparece ao seu lado se ficar muito longe. Ele também luta junto.",
                        Keys = new[] { "W", "A", "S", "D" }
                    };
                case 1:
                    return new StepContent
                    {
                        Title = "Controle da IA",
                        Body = $"Aperte [{y}] ou clique no retrato dele, abaixo do seu cartão, para abrir o painel. Lá aparecem o HP e o modo de cada parceiro.",
                        Keys = new[] { y }
                    };
                case 2:
                    return new StepContent
                    {
                        Title = "Modos de comportamento",
                        Body = "Agressivo ataca qualquer inimigo perto. Defensivo só luta contra quem ataca o grupo. Passivo só revida. Seguir ignora os inimigos e fica do seu lado.",
                        Keys = new[] { "1", "2", "3", "4" }
                    };
                default:
                    return new StepContent
                    {
                        Title = "Alvo, habilidades e poções",
                        Body = "Escolha quem ele ataca, se guarda o Corte Solar Supremo para o chefe, abaixo de quanto HP ele bebe poção e a distância que mantém. Tudo fica salvo no seu save.",
                        Keys = new string[0]
                    };
            }
        }

        public void Build(Transform host)
        {
            if (Canvas != null) return;
            Canvas = PartyUiKit.CreateCanvas(host, "PartnerAiTutorialCanvas", SortingOrder);
            var root = PartyUiKit.Stretch(PartyUiKit.Rect(Canvas.transform, "TutorialRoot"));
            _group = root.gameObject.AddComponent<CanvasGroup>();

            _card = PartyUiKit.Place(PartyUiKit.Rect(root, "TutorialCard"), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-40f, -20f), new Vector2(470f, 560f));
            PartyUiKit.Frame(_card, PartyUiKit.TexGlassCard, PartyUiKit.BorderGlass, 1.25f);

            _stepText = PartyUiKit.Label(_card, "Step", "", PartyUiKit.BodyFont, 15, PartyUiKit.GoldDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Place((RectTransform)_stepText.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(-120, 24));
            _title = PartyUiKit.Label(_card, "Title", "", PartyUiKit.TitleFont, 26, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Place((RectTransform)_title.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -94), new Vector2(-110, 68));
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 15;
            _title.resizeTextMaxSize = 26;
            var div = PartyUiKit.Solid(_card, "Div", new Color(1f, 0.82f, 0.45f, 0.4f));
            PartyUiKit.Place((RectTransform)div.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -168), new Vector2(-150, 2));
            _body = PartyUiKit.Label(_card, "Body", "", PartyUiKit.BodyFont, 19, PartyUiKit.TextMain, TextAnchor.UpperCenter);
            PartyUiKit.Place((RectTransform)_body.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -184), new Vector2(-120, 190));
            _body.lineSpacing = 1.12f;

            _keys = PartyUiKit.Place(PartyUiKit.Rect(_card, "Keys"), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 168), new Vector2(-110, 60));
            var hl = _keys.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = false; hl.childControlHeight = false;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;

            var skip = PartyUiKit.Button(_card, "BtnSkip", "Pular", PartyUiKit.ButtonStyle.Ghost, () => SkipClicked?.Invoke(), out _);
            PartyUiKit.Place((RectTransform)skip.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(58, 72), new Vector2(160, 60));
            var next = PartyUiKit.Button(_card, "BtnNext", "Próximo", PartyUiKit.ButtonStyle.Gold, () => NextClicked?.Invoke(), out _nextLabel);
            PartyUiKit.Place((RectTransform)next.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-58, 68), new Vector2(196, 68));

            Canvas.gameObject.SetActive(false);
        }

        public void ShowStep(int step)
        {
            if (Canvas == null) return;
            CurrentStep = step;
            var c = GetStep(step);
            _stepText.text = $"CONTROLE DA IA  ·  {step + 1}/{PartnerAiTutorialFlow.StepCount}";
            _title.text = c.Title;
            _body.text = c.Body;
            _nextLabel.text = step >= PartnerAiTutorialFlow.StepCount - 1 ? "Concluir" : "Próximo";
            for (int i = _keys.childCount - 1; i >= 0; i--)
            {
                var ch = _keys.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(ch); else DestroyImmediate(ch);
            }
            if (c.Keys != null) foreach (var k in c.Keys) PartyUiKit.Keycap(_keys, k, 54f);
            if (!IsOpen)
            {
                IsOpen = true;
                _openCount++;
                Canvas.gameObject.SetActive(true);
                PartyUiInputGate.Set("ai-tutorial", true);
            }
            _anim = 0f;
            ApplyAnim(0f);
        }

        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _openCount = Mathf.Max(0, _openCount - 1);
            CurrentStep = -1;
            Canvas.gameObject.SetActive(false);
            PartyUiInputGate.Set("ai-tutorial", false);
        }

        public void ApplyAnim(float dt)
        {
            _anim += dt;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_anim / 0.22f), 3f);
            if (_group != null) _group.alpha = e;
            if (_card != null) _card.anchoredPosition = new Vector2(-40f + (1f - e) * 40f, -20f);
        }

        /// <summary>Teclas do tutorial (Enter/F avança, Esc pula). Chamado pelo diretor quando o painel não está aberto por cima.</summary>
        private void Update()
        {
            if (!IsOpen) return;
            ApplyAnim(Time.unscaledDeltaTime);
            if (_anim < 0.15f) return;
            if (DesktopInputRouter.WasInteractOrConfirmPressed()) NextClicked?.Invoke();
            else if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
                SkipClicked?.Invoke();
        }

        private void OnDisable()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _openCount = Mathf.Max(0, _openCount - 1);
            PartyUiInputGate.Set("ai-tutorial", false);
        }
    }
}
