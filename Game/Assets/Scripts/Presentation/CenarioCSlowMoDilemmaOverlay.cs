using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Overlay Cinematográfico em Câmera Lenta (Time.timeScale = 0.25×) com Contagem Regressiva de 7,0s Reais
    /// disparado logo após o vídeo do tremor do Colosso Subterrâneo (Cenário C):
    /// - Opção [1]: Ajudar Korr a salvar a Cidade do Koor (saída direta fecha -> volta tudo pela entrada -> GANHA LEALDADE DE KORR!)
    /// - Opção [2]: Não salvar a cidade e ir direto (escape rápido -> efeito negativo com Korr lá no futuro!)
    /// - Se estourar os 7 segundos -> MORRE no desabamento e volta ao Auto-Checkpoint da entrada do Boss (precisa matar o Boss de novo!).
    /// </summary>
    public sealed class CenarioCSlowMoDilemmaOverlay : MonoBehaviour
    {
        private GameSession _session;
        private Canvas _canvas;
        private Text _timerText;
        private Image _timerFill;
        private Text _statusText;
        private bool _active;
        private float _savedTimeScale = 1f;

        public bool IsActive => _active;

        public void BeginSlowMoDecision(GameSession session)
        {
            if (session == null) return;
            _session = session;
            EnsureUi();

            // Se o dilema abrir no meio de um hit-stop (0,04×), encerra o hit-stop antes de salvar a escala;
            // senão o jogo voltava em 0,04× (quase congelado) ao fechar o dilema.
            HD2DCameraRig.CancelGlobalHitStop();
            _savedTimeScale = Time.timeScale > 0.05f ? Time.timeScale : 1f;
            Time.timeScale = KharDunCenarioCBossDilemmaState.SlowMotionTimeScale; // 0.25× câmera lenta!
            _active = true;
            _canvas.gameObject.SetActive(true);
            _statusText.text = "O TETO ESTÁ DESABANDO! DECIDA EM MENOS DE 7 SEGUNDOS!";
            UpdateTimerVisuals(KharDunCenarioCBossDilemmaState.DecisionTimeLimitSeconds);
        }

        private void Update()
        {
            if (!_active || _session == null) return;

            if (DesktopInputRouter.WasDilemmaOption1Pressed())
            {
                Choose(CenarioCDilemmaChoice.SaveCidadeDoKoor);
                return;
            }
            if (DesktopInputRouter.WasDilemmaOption2Pressed())
            {
                Choose(CenarioCDilemmaChoice.AbandonCityGoDirect);
                return;
            }

            bool died = _session.TickCenarioCSlowMoDecision(Time.unscaledDeltaTime);
            float remaining = _session.CenarioCBossDilemma != null
                ? _session.CenarioCBossDilemma.RemainingDecisionSeconds
                : 0f;
            UpdateTimerVisuals(remaining);

            if (died)
            {
                _statusText.text = "VOCÊ MORREU NO DESABAMENTO — VOLTANDO AO CHECKPOINT DO BOSS!";
                CloseOverlay();
            }
        }

        private void Choose(CenarioCDilemmaChoice choice)
        {
            if (!_active || _session == null) return;
            var res = _session.ChooseCenarioCDilemmaOption(choice);
            if (_statusText != null) _statusText.text = res.Message;
            CloseOverlay();
        }

        private void CloseOverlay()
        {
            _active = false;
            HD2DCameraRig.CancelGlobalHitStop();
            Time.timeScale = _savedTimeScale;
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_active)
            {
                HD2DCameraRig.CancelGlobalHitStop();
                Time.timeScale = _savedTimeScale;
            }
        }

        private void UpdateTimerVisuals(float remainingSeconds)
        {
            float ratio = Mathf.Clamp01(remainingSeconds / KharDunCenarioCBossDilemmaState.DecisionTimeLimitSeconds);
            if (_timerText != null)
                _timerText.text = $"{remainingSeconds:0.0}s";
            if (_timerFill != null)
            {
                _timerFill.fillAmount = ratio;
                _timerFill.color = Color.Lerp(new Color(1f, 0.16f, 0.12f), new Color(1f, 0.82f, 0.22f), ratio);
            }
        }

        private void EnsureUi()
        {
            if (_canvas != null) return;

            var canvasGo = new GameObject("CenarioCSlowMoDilemmaCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9985;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Vinheta dramática de câmera lenta
            var bgGo = new GameObject("SlowMoVignette");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bg = bgGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.02f, 0.03f, 0.72f);
            StretchFull(bgGo.GetComponent<RectTransform>());

            // Painel central
            var panelGo = new GameObject("DecisionPanel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            var pRt = panelGo.AddComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(980f, 470f);
            var pImg = panelGo.AddComponent<Image>();
            pImg.color = new Color(0.06f, 0.05f, 0.09f, 0.94f);

            // Título + Cronômetro Gigante
            _statusText = CreateText(panelGo.transform, "Title", "O TETO ESTÁ DESABANDO! DECIDA EM MENOS DE 7 SEGUNDOS!",
                font, 24, new Color(1f, 0.84f, 0.36f), new Vector2(0f, 185f), new Vector2(900f, 46f));

            _timerText = CreateText(panelGo.transform, "TimerText", "7.0s",
                font, 52, new Color(1f, 0.32f, 0.22f), new Vector2(0f, 122f), new Vector2(300f, 68f));

            // Barra de progresso regressiva
            var barBg = new GameObject("TimerBarBg");
            barBg.transform.SetParent(panelGo.transform, false);
            var barBgRt = barBg.AddComponent<RectTransform>();
            barBgRt.anchoredPosition = new Vector2(0f, 70f);
            barBgRt.sizeDelta = new Vector2(820f, 18f);
            barBg.AddComponent<Image>().color = new Color(0.18f, 0.14f, 0.20f, 1f);

            var barFill = new GameObject("TimerBarFill");
            barFill.transform.SetParent(barBg.transform, false);
            _timerFill = barFill.AddComponent<Image>();
            _timerFill.type = Image.Type.Filled;
            _timerFill.fillMethod = Image.FillMethod.Horizontal;
            _timerFill.color = new Color(1f, 0.82f, 0.22f);
            StretchFull(barFill.GetComponent<RectTransform>());

            // Botão Opção 1 — Salvar Cidade do Koor
            CreateChoiceButton(
                panelGo.transform,
                "BtnSaveCidadeDoKoor",
                "[1] AJUDAR KORR A SALVAR A CIDADE DO KOOR\n(A saída direta fecha — volte tudo pela entrada · GANHA LEALDADE DE KORR)",
                new Color(0.16f, 0.38f, 0.26f, 0.96f),
                new Vector2(0f, -20f),
                font,
                () => Choose(CenarioCDilemmaChoice.SaveCidadeDoKoor));

            // Botão Opção 2 — Não salvar e ir direto
            CreateChoiceButton(
                panelGo.transform,
                "BtnAbandonGoDirect",
                "[2] NÃO SALVAR A CIDADE E IR DIRETO\n(Escape imediato sem voltar · Terá consequência grave com Korr no futuro)",
                new Color(0.42f, 0.16f, 0.18f, 0.96f),
                new Vector2(0f, -145f),
                font,
                () => Choose(CenarioCDilemmaChoice.AbandonCityGoDirect));
        }

        private static Text CreateText(Transform parent, string name, string content, Font font, int size, Color color, Vector2 pos, Vector2 dims)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            var txt = go.AddComponent<Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            return txt;
        }

        private static void CreateChoiceButton(Transform parent, string name, string label, Color bgCol, Vector2 pos, Font font, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(840f, 102f);
            var img = go.AddComponent<Image>();
            img.color = bgCol;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var lbl = CreateText(go.transform, "Label", label, font, 20, Color.white, Vector2.zero, new Vector2(810f, 92f));
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 14;
            lbl.resizeTextMaxSize = 22;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
