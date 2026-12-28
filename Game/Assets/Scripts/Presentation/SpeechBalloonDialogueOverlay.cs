using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Overlay unificado de diálogo cinematográfico AAA no padrão oficial do diálogo do Koor
    /// (<see cref="PartyDialogueBoxPanel"/> + <see cref="GlobalCosmicChatTheme"/>):
    /// faixas de cinema, caixa cósmica inferior 1180×236 com fundo nebulosa + moldura 9-slice + crista estelar,
    /// placa flutuante com o nome do falante (NPC/Mentor/Anão à esquerda em ouro; Herói à direita em ciano; Narrador ao centro),
    /// retrato sem moldura com recorte suave (<c>RectMask2D</c>), máquina de escrever anti-pulo (52 chars/s),
    /// contador 1/N, dicas de teclas ([F] Avançar [Clique] · [Esc] Pular) e voz sincronizada.
    /// Mantém a API pública histórica (<c>Ensure</c>, <c>Begin</c>, <c>AdvanceLine</c>, <c>SkipAll</c>,
    /// <c>ForceLayoutForCapture</c>, <c>Simulate</c>, <c>AnyActive</c>) para compatibilidade com cenas e testes.
    /// </summary>
    public sealed class SpeechBalloonDialogueOverlay : MonoBehaviour
    {
        public const string RootName = "SpeechBalloonDialogueCanvas";
        public const string CustomBalloonFrameResourcePath = GlobalCosmicChatTheme.BalloonFrameResourcePath;
        public const string CustomPortraitFrameResourcePath = GlobalCosmicChatTheme.PortraitFrameResourcePath;
        public const int SortingOrder = PartyDialogueBoxPanel.SortingOrder;

        /// <summary>Algum diálogo cinematográfico está aberto (o mapa trava o input enquanto isso).</summary>
        public static bool AnyActive { get; private set; }

        public bool IsActive => _seq != null && !_seq.IsFinished;
        public SpeechBalloonSequence Sequence => _seq;

        /// <summary>Terminou (true = pulado com Esc). Dispara uma vez por diálogo.</summary>
        public event Action<bool> Finished;

        private SpeechBalloonSequence _seq;
        private Action<bool> _onFinished;
        private Canvas _canvas;
        private CanvasGroup _group;
        private RectTransform _root, _box, _leftPortrait, _rightPortrait, _namePlate;
        private RawImage _leftRaw, _rightRaw;
        private Text _nameText, _bodyText, _counterText, _leftFallback, _rightFallback;
        private GlobalCosmicChatTheme.UguiChatChrome _boxChrome;
        private Image _namePlateBorder;
        private RectTransform _barTop, _barBottom;

        private string _heroName = "Kael";
        private string _fullText = "";
        private int _shownIndex = -1;
        private float _fade;
        private float _barsT;
        private int _ignoreInputFrames;
        private string _invulnerableOwnerId;
        private string InvulnerableOwnerId => _invulnerableOwnerId ??= $"speech-balloon-dialogue-{Unity67IdCompat.LegacyInstanceId(this)}";

        private void ReleaseInvulnerability()
        {
            if (_invulnerableOwnerId != null)
                InvulnerabilityGuard.Release(_invulnerableOwnerId);
        }

        public static SpeechBalloonDialogueOverlay Ensure(Transform owner)
        {
            var existing = owner != null ? owner.GetComponentInChildren<SpeechBalloonDialogueOverlay>(true) : null;
            if (existing != null) return existing;
            var go = new GameObject(RootName);
            if (owner != null) go.transform.SetParent(owner, false);
            return go.AddComponent<SpeechBalloonDialogueOverlay>();
        }

        /// <summary>
        /// Abre o diálogo unificado no modal inferior cinematográfico do Koor.
        /// <paramref name="headAnchor"/> é aceito por compatibilidade de assinatura.
        /// </summary>
        public void Begin(IList<Chapter01DialogueLine> lines, Func<EncounterSpeakerRole, Vector3?> headAnchor, Camera cam,
            Action<bool> onFinished, bool captureCamera = false)
        {
            BuildUi(captureCamera ? cam : null);
            _onFinished = onFinished;
            _seq = new SpeechBalloonSequence(lines);
            _seq.Start();
            _shownIndex = -1;
            _ignoreInputFrames = 2;
            _fade = 0f;
            _barsT = 0f;
            _heroName = GameSettingsManager.HeroGender == HeroProtagonistGender.Female ? "Aelira" : "Kael";
            if (_seq.IsFinished) { Complete(false); return; }
            _canvas.gameObject.SetActive(true);
            AnyActive = true;
            PartyUiInputGate.Set("speech_dialogue", true);
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, true, InvulnerabilityReason.IntroDialogue, persistAcrossScenes: false);
            try
            {
                Refresh(0f);
            }
            catch
            {
                AnyActive = false;
                VoiceLineService.Instance?.Stop();
                PartyUiInputGate.Set("speech_dialogue", false);
                _seq?.Skip();
                if (_canvas != null) _canvas.gameObject.SetActive(false);
                ReleaseInvulnerability();
                throw;
            }
        }

        /// <summary>Avança em 2 passos (1º completa a digitação da fala; 2º vai para a próxima fala).</summary>
        public void AdvanceLine()
        {
            if (!IsActive) return;
            if (_seq.Advance()) Complete(false);
            else Refresh(0f);
        }

        public void SkipAll()
        {
            if (IsActive && _seq.Skip()) Complete(true);
        }

        /// <summary>Capturas em batch (sem player loop): reaplica o CanvasScaler e estabiliza o fade.</summary>
        public void ForceLayoutForCapture()
        {
            if (_canvas == null) return;
            _fade = 1f;
            if (_group != null) _group.alpha = 1f;
            var scaler = _canvas.GetComponent<CanvasScaler>();
            if (scaler != null) { scaler.enabled = false; scaler.enabled = true; }
            Canvas.ForceUpdateCanvases();
            if (IsActive) Refresh(0f);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Simula tempo (capturas em batch e testes EditMode).</summary>
        public void Simulate(float dt)
        {
            if (!IsActive) return;
            _seq.Tick(dt);
            _barsT += dt;
            Refresh(dt);
        }

        private void Update()
        {
            if (!IsActive) return;
            float dt = Time.unscaledDeltaTime;
            if (_ignoreInputFrames > 0) _ignoreInputFrames--;
            else
            {
                if (SkipPressed()) { SkipAll(); return; }
                if (AdvancePressed()) { AdvanceLine(); if (!IsActive) return; }
            }
            _seq.Tick(dt);
            _barsT += dt;
            Refresh(dt);
        }

        private static bool SkipPressed()
        {
            if (DesktopInputRouter.WasCloseModalPressed()) return true;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && (gp.buttonEast.wasPressedThisFrame || gp.startButton.wasPressedThisFrame);
        }

        private static bool AdvancePressed()
        {
            if (DesktopInputRouter.WasInteractOrConfirmPressed()) return true;
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                               kb.spaceKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasPressedThisFrame;
        }

        private void Complete(bool skipped)
        {
            AnyActive = false;
            VoiceLineService.Instance?.Stop();
            PartyUiInputGate.Set("speech_dialogue", false);
            ReleaseInvulnerability();
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            var cb = _onFinished;
            _onFinished = null;
            cb?.Invoke(skipped);
            Finished?.Invoke(skipped);
        }

        private void OnDisable()
        {
            if (IsActive)
            {
                AnyActive = false;
                VoiceLineService.Instance?.Stop();
                PartyUiInputGate.Set("speech_dialogue", false);
                _seq.Skip();
                if (_canvas != null) _canvas.gameObject.SetActive(false);
            }
            ReleaseInvulnerability();
        }

        private void OnDestroy()
        {
            if (IsActive)
            {
                AnyActive = false;
                VoiceLineService.Instance?.Stop();
                PartyUiInputGate.Set("speech_dialogue", false);
                _seq?.Skip();
            }
            ReleaseInvulnerability();
        }

        private static bool IsHeroRole(Chapter01DialogueLine line, EncounterSpeakerRole role)
        {
            if (line == null) return false;
            string key = (line.PortraitKey ?? "").Trim();
            if (string.Equals(key, "hero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "protagonist", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "player", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrEmpty(key)
                && !string.Equals(key, "narrator", StringComparison.OrdinalIgnoreCase))
                return false;
            return role == EncounterSpeakerRole.Hero;
        }

        private void Refresh(float dt)
        {
            var line = _seq?.Current;
            if (line == null) return;

            var role = ValeriusEncounterDialogue.RoleOf(line);
            bool narrator = role == EncounterSpeakerRole.Narrator
                || string.Equals(line.Speaker, "Crônicas de ANU", StringComparison.OrdinalIgnoreCase);
            bool isHero = !narrator && IsHeroRole(line, role);
            bool isNpcLeft = !narrator && !isHero;

            if (_shownIndex != _seq.Index)
            {
                _shownIndex = _seq.Index;
                _fullText = line.Text ?? "";
                int total = _seq.Count;
                _counterText.text = total > 0 ? $"{_seq.Index + 1}/{total}" : "";

                Texture leftTex = isNpcLeft
                    ? CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false)
                    : null;
                Texture rightTex = isHero
                    ? (CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false)
                        ?? CharacterPortraitView.LoadPreferred("hero"))
                    : null;

                _leftPortrait.gameObject.SetActive(isNpcLeft);
                _rightPortrait.gameObject.SetActive(isHero);
                string npcInitial = !string.IsNullOrWhiteSpace(line.Speaker) ? line.Speaker.Trim().Substring(0, 1).ToUpperInvariant() : "N";
                string heroInitial = !string.IsNullOrWhiteSpace(_heroName) ? _heroName.Substring(0, 1).ToUpperInvariant() : "K";
                ApplyPortrait(_leftRaw, _leftFallback, leftTex, npcInitial);
                ApplyPortrait(_rightRaw, _rightFallback, rightTex, heroInitial);

                _namePlate.gameObject.SetActive(true);
                _nameText.text = narrator ? LocalizationCatalog.T("Crônicas de ANU", "Chronicles of ANU") : (line.Speaker ?? "");
                Color accent = narrator
                    ? GlobalCosmicChatTheme.NarratorAccentIndigo
                    : (isNpcLeft ? GlobalCosmicChatTheme.MentorAccentGold : GlobalCosmicChatTheme.HeroAccentCyan);
                _boxChrome?.SetAccent(accent);
                if (_namePlateBorder != null)
                    _namePlateBorder.color = new Color(accent.r, accent.g, accent.b, 0.90f);
                _nameText.color = narrator
                    ? GlobalCosmicChatTheme.SpeakerGoldText
                    : (isNpcLeft ? GlobalCosmicChatTheme.SpeakerGoldText : GlobalCosmicChatTheme.SpeakerCyanText);

                if (isHero)
                {
                    _namePlate.anchorMin = _namePlate.anchorMax = new Vector2(1f, 1f);
                    _namePlate.pivot = new Vector2(1f, 0.5f);
                    _namePlate.anchoredPosition = new Vector2(-240f, 0f);
                }
                else if (isNpcLeft)
                {
                    _namePlate.anchorMin = _namePlate.anchorMax = new Vector2(0f, 1f);
                    _namePlate.pivot = new Vector2(0f, 0.5f);
                    _namePlate.anchoredPosition = new Vector2(240f, 0f);
                }
                else
                {
                    _namePlate.anchorMin = _namePlate.anchorMax = new Vector2(0.5f, 1f);
                    _namePlate.pivot = new Vector2(0.5f, 0.5f);
                    _namePlate.anchoredPosition = Vector2.zero;
                }

                var bodyRt = (RectTransform)_bodyText.transform;
                float l = isNpcLeft ? 250f : 70f;
                float r = isHero ? 250f : 70f;
                if (narrator) { l = 120f; r = 120f; }
                bodyRt.offsetMin = new Vector2(l, 58f);
                bodyRt.offsetMax = new Vector2(-r, -46f);
                _bodyText.fontStyle = narrator ? FontStyle.Italic : FontStyle.Normal;
                _bodyText.alignment = narrator ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
                _bodyText.color = GlobalCosmicChatTheme.BodyWhiteText;

                if (Application.isPlaying)
                {
                    bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                    string charId = VoiceLineService.ResolveCharacterId(line.Speaker, line.PortraitKey, heroIsFemale);
                    VoiceLineService.EnsureGlobal()?.PlayLine(charId, line.Text, line.VideoCueId);
                }
            }

            if (_fade < 1f)
            {
                _fade = Mathf.Min(1f, _fade + Mathf.Max(dt, 0.001f) / 0.18f);
                if (_group != null) _group.alpha = _fade;
            }
            _boxChrome?.TickPulse(Time.unscaledTime, _fade);

            float bars = Mathf.Clamp01(_barsT / 0.28f);
            if (_barTop != null) _barTop.sizeDelta = new Vector2(0f, 92f * bars);
            if (_barBottom != null) _barBottom.sizeDelta = new Vector2(0f, 330f * bars);

            // Typewriter anti-pulo idêntico ao diálogo do Koor (PartyDialogueBoxPanel)
            int vis = Mathf.Clamp(_seq.VisibleChars, 0, _fullText.Length);
            _bodyText.text = vis >= _fullText.Length
                ? _fullText
                : _fullText.Substring(0, vis) + "<color=#00000000>" + _fullText.Substring(vis) + "</color>";
        }

        private void BuildUi(Camera captureCam)
        {
            if (_canvas == null)
            {
                _canvas = PartyUiKit.CreateCanvas(transform, "UnifiedDialogueCanvas", SortingOrder);
                _root = PartyUiKit.Stretch(PartyUiKit.Rect(_canvas.transform, "DialogueRoot"));
                _group = _root.gameObject.AddComponent<CanvasGroup>();

                // Clique em qualquer lugar completa/avança a fala (mesma lógica do Koor)
                var clickCatcher = PartyUiKit.Solid(_root, "ClickCatcher", new Color(0f, 0f, 0f, 0.001f));
                clickCatcher.raycastTarget = true;
                var catcherBtn = clickCatcher.gameObject.AddComponent<Button>();
                catcherBtn.transition = Selectable.Transition.None;
                catcherBtn.onClick.AddListener(() =>
                {
                    if (_ignoreInputFrames <= 0) AdvanceLine();
                });

                // Faixas cinematográficas superior e inferior
                var top = PartyUiKit.Solid(_root, "LetterboxTop", new Color(0f, 0f, 0f, 0.86f));
                _barTop = PartyUiKit.Place((RectTransform)top.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 92));
                var bottom = PartyUiKit.Solid(_root, "LetterboxBottom", new Color(0f, 0f, 0f, 0.78f));
                _barBottom = PartyUiKit.Place((RectTransform)bottom.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 330));

                // Caixa principal — exatamente igual ao modal AAA do Koor (PartyDialogueBoxPanel)
                _box = PartyUiKit.Place(PartyUiKit.Rect(_root, "DialogueBox"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 46f), new Vector2(1180f, 236f));
                _boxChrome = GlobalCosmicChatTheme.ApplyToUguiBox(
                    _box,
                    existingBgImage: null,
                    accent: GlobalCosmicChatTheme.MentorAccentGold,
                    frameInset: -12f,
                    framePpuMultiplier: 2.8f,
                    compact: false,
                    insertBehindChildren: false);

                _bodyText = PartyUiKit.Label(_box, "Body", "", PartyUiKit.BodyFont, 25, GlobalCosmicChatTheme.BodyWhiteText, TextAnchor.UpperLeft);
                _bodyText.supportRichText = true;
                _bodyText.resizeTextForBestFit = true;
                _bodyText.resizeTextMinSize = 17;
                _bodyText.resizeTextMaxSize = 25;
                PartyUiKit.Stretch((RectTransform)_bodyText.transform, 250, 58, 250, 46);
                _bodyText.lineSpacing = 1.12f;
                GlobalCosmicChatTheme.StyleUguiText(_bodyText, isSpeaker: false, isHint: false, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);

                _counterText = PartyUiKit.Label(_box, "Counter", "", PartyUiKit.BodyFont, 15, GlobalCosmicChatTheme.HintIceText, TextAnchor.MiddleRight);
                PartyUiKit.Place((RectTransform)_counterText.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -18), new Vector2(120, 26));
                GlobalCosmicChatTheme.StyleUguiText(_counterText, isSpeaker: false, isHint: true);

                // Dicas de teclas no estilo keycap do Koor
                var hints = PartyUiKit.Place(PartyUiKit.Rect(_box, "Hints"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 14f), new Vector2(580f, 40f));
                var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.spacing = 8;
                hl.childAlignment = TextAnchor.MiddleCenter;
                hl.childControlWidth = false;
                hl.childControlHeight = false;
                hl.childForceExpandWidth = false;
                hl.childForceExpandHeight = false;
                PartyUiKit.Keycap(hints, "F", 34f);
                HintLabel(hints, LocalizationCatalog.T("Avançar", "Advance"));
                PartyUiKit.Keycap(hints, LocalizationCatalog.T("Clique", "Click"), 34f);
                HintLabel(hints, "  ");
                PartyUiKit.Keycap(hints, "Esc", 34f);
                HintLabel(hints, LocalizationCatalog.T("Pular", "Skip"));

                _leftPortrait = BuildPortrait(_box, "PortraitLeft", true, out _leftRaw, out _leftFallback);
                _rightPortrait = BuildPortrait(_box, "PortraitRight", false, out _rightRaw, out _rightFallback);

                _namePlate = PartyUiKit.Place(PartyUiKit.Rect(_box, "NamePlate"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(240f, 0f), new Vector2(380f, 52f));
                GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateShadow", GlobalCosmicChatTheme.DeepShadowSprite, new Color(0f, 0f, 0f, 0.85f), -12f);
                _namePlateBorder = GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateBorder", GlobalCosmicChatTheme.RoundedSprite,
                    new Color(GlobalCosmicChatTheme.MentorAccentGold.r, GlobalCosmicChatTheme.MentorAccentGold.g, GlobalCosmicChatTheme.MentorAccentGold.b, 0.90f), -2f);
                GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateBody", GlobalCosmicChatTheme.DeepBlackCssBodySprite, Color.white, 0f);
                _nameText = PartyUiKit.Label(_namePlate, "Name", "", PartyUiKit.TitleFont, 22, GlobalCosmicChatTheme.SpeakerGoldText, TextAnchor.MiddleCenter, FontStyle.Bold);
                PartyUiKit.Stretch((RectTransform)_nameText.transform, 24, 2, 24, 2);
                GlobalCosmicChatTheme.StyleUguiText(_nameText, isSpeaker: true);
            }

            if (captureCam != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = captureCam;
                _canvas.planeDistance = 1f;
            }
            else
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            _canvas.sortingOrder = SortingOrder;
        }

        private static void HintLabel(Transform parent, string s)
        {
            var t = PartyUiKit.Label(parent, "H", s, PartyUiKit.BodyFont, 15, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            ((RectTransform)t.transform).sizeDelta = new Vector2(s.Trim().Length == 0 ? 10 : 12 + s.Length * 9, 34);
        }

        private static RectTransform BuildPortrait(RectTransform box, string name, bool left, out RawImage raw, out Text fallback)
        {
            var rt = PartyUiKit.Place(PartyUiKit.Rect(box, name),
                new Vector2(left ? 0f : 1f, 0.5f), new Vector2(left ? 0f : 1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(left ? 118f : -118f, 30f), new Vector2(236f, 252f));
            var mask = rt.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(10, 46);
            var inner = PartyUiKit.Stretch(PartyUiKit.Rect(rt, "Inner"));
            raw = inner.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = Color.white;
            fallback = PartyUiKit.Label(inner, "Initial", "", PartyUiKit.TitleFont, 72, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)fallback.transform);
            return rt;
        }

        private static void ApplyPortrait(RawImage raw, Text fallback, Texture tex, string initial)
        {
            CharacterPortraitView.ApplyUnstretched(raw, tex);
            raw.color = tex != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            fallback.text = tex != null ? "" : initial;
        }
    }
}
