using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Faixa compacta reutilizável do guia **SYRON — IA Primordial de ANU** para acoplar nos demais
    /// tutoriais do jogo (Jogabilidade, Chat Global, Pontos de Nível, IA da Party e TerraNovaRts),
    /// sem alterar recortes de spotlight nem bloquear cliques reais da interface.
    /// </summary>
    public sealed class AnuAiGuidePresenterStrip : VisualElement
    {
        private const string AudioReplayIconPath = "Textures/UI/Tutorial/icon_tut_audio_replay";

        private static readonly Dictionary<string, Texture2D> _cache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private static readonly Color StripBgColor = new Color(0.035f, 0.032f, 0.028f, 0.94f);
        private static readonly Color GoldHairlineColor = new Color(0.82f, 0.66f, 0.34f, 0.55f);
        private static readonly Color GoldAccentBarColor = new Color(0.94f, 0.78f, 0.34f, 0.85f);
        private static readonly Color GoldHoverBorderColor = new Color(0.98f, 0.84f, 0.44f, 0.95f);
        private static readonly Color AvatarBgRestColor = new Color(0.022f, 0.022f, 0.022f, 0.96f);
        private static readonly Color AvatarBgHoverColor = new Color(0.090f, 0.074f, 0.042f, 0.98f);
        private static readonly Color AvatarTintRestColor = Color.white;
        private static readonly Color AvatarTintHoverColor = new Color(1.00f, 0.94f, 0.80f, 1.00f);
        private static readonly Color NameTextColor = new Color(0.98f, 0.84f, 0.40f);
        private static readonly Color LineTextColor = new Color(0.92f, 0.90f, 0.85f);

        private readonly VisualElement _avatarFrame;
        private readonly VisualElement _avatarImg;
        private readonly VisualElement _replayChip;
        private readonly Label _nameLbl;
        private readonly Label _lineLbl;
        private string _lastAudioKey;
        private AnuAiCompanionTutorialId _lastTutorial;
        private int _lastStepIndex;
        private bool _hasShownStep;
        private bool _hasSpoken;
        private int _voiceRequestGen;

        public bool LastPlaySucceeded { get; private set; }
        public string LastPlayError { get; private set; } = string.Empty;

        public AnuAiGuidePresenterStrip(string elementName = "AnuAiGuidePresenterStrip")
        {
            name = elementName;
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.backgroundColor = StripBgColor;
            style.borderTopWidth = style.borderBottomWidth = style.borderRightWidth = 1f;
            style.borderLeftWidth = 3f;
            style.borderTopColor = style.borderBottomColor = style.borderRightColor = GoldHairlineColor;
            style.borderLeftColor = GoldAccentBarColor;
            style.borderTopLeftRadius = style.borderTopRightRadius =
                style.borderBottomLeftRadius = style.borderBottomRightRadius = 8f;
            style.paddingLeft = 8f;
            style.paddingRight = 10f;
            style.paddingTop = 5f;
            style.paddingBottom = 5f;
            style.marginBottom = 8f;
            style.flexShrink = 0f;

            _avatarFrame = new VisualElement
            {
                pickingMode = PickingMode.Position,
                tooltip = LocalizationCatalog.T("Clique para ouvir novamente", "Click to replay voice")
            };
            _avatarFrame.style.width = 48f;
            _avatarFrame.style.height = 56f;
            _avatarFrame.style.flexShrink = 0f;
            _avatarFrame.style.marginRight = 9f;
            _avatarFrame.style.overflow = Overflow.Hidden;
            _avatarFrame.style.backgroundColor = AvatarBgRestColor;
            _avatarFrame.style.borderTopWidth = _avatarFrame.style.borderBottomWidth =
                _avatarFrame.style.borderLeftWidth = _avatarFrame.style.borderRightWidth = 1.2f;
            _avatarFrame.style.borderTopColor = _avatarFrame.style.borderBottomColor =
                _avatarFrame.style.borderLeftColor = _avatarFrame.style.borderRightColor = GoldHairlineColor;
            _avatarFrame.style.borderTopLeftRadius = _avatarFrame.style.borderTopRightRadius =
                _avatarFrame.style.borderBottomLeftRadius = _avatarFrame.style.borderBottomRightRadius = 7f;
            _avatarFrame.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                ReplayCurrentLine();
            });
            _avatarFrame.RegisterCallback<PointerEnterEvent>(_ => SetAvatarHover(true));
            _avatarFrame.RegisterCallback<PointerLeaveEvent>(_ => SetAvatarHover(false));
            _avatarFrame.RegisterCallback<PointerCancelEvent>(_ => SetAvatarHover(false));
            _avatarFrame.RegisterCallback<DetachFromPanelEvent>(_ => SetAvatarHover(false));

            _avatarImg = new VisualElement { pickingMode = PickingMode.Ignore };
            _avatarImg.style.width = Length.Percent(100);
            _avatarImg.style.height = Length.Percent(100);
            _avatarImg.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            _avatarImg.style.unityBackgroundImageTintColor = AvatarTintRestColor;
            _avatarFrame.Add(_avatarImg);

            var replayTex = LoadPortrait(AudioReplayIconPath);
            if (replayTex != null)
            {
                _replayChip = new VisualElement
                {
                    name = "AudioReplayBadge",
                    pickingMode = PickingMode.Ignore
                };
                _replayChip.style.position = Position.Absolute;
                _replayChip.style.right = 2f;
                _replayChip.style.bottom = 2f;
                _replayChip.style.width = 18f;
                _replayChip.style.height = 18f;
                _replayChip.style.alignItems = Align.Center;
                _replayChip.style.justifyContent = Justify.Center;
                _replayChip.style.backgroundColor = AvatarBgRestColor;
                _replayChip.style.borderTopWidth = _replayChip.style.borderBottomWidth =
                    _replayChip.style.borderLeftWidth = _replayChip.style.borderRightWidth = 1f;
                _replayChip.style.borderTopColor = _replayChip.style.borderBottomColor =
                    _replayChip.style.borderLeftColor = _replayChip.style.borderRightColor = GoldHairlineColor;
                _replayChip.style.borderTopLeftRadius = _replayChip.style.borderTopRightRadius =
                    _replayChip.style.borderBottomLeftRadius = _replayChip.style.borderBottomRightRadius = 5f;

                var replayIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                replayIcon.style.width = 14f;
                replayIcon.style.height = 14f;
                replayIcon.style.backgroundImage = new StyleBackground(replayTex);
                replayIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                _replayChip.Add(replayIcon);

                _avatarFrame.Add(_replayChip);
            }

            Add(_avatarFrame);

            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.flexDirection = FlexDirection.Column;
            textCol.style.flexGrow = 1f;
            textCol.style.minWidth = 0f;

            _nameLbl = new Label { pickingMode = PickingMode.Ignore };
            _nameLbl.userData = PreLocalizedText.Marker;
            _nameLbl.style.fontSize = 10f;
            _nameLbl.style.letterSpacing = 1.2f;
            _nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            _nameLbl.style.color = NameTextColor;
            _nameLbl.style.marginBottom = 1f;
            _nameLbl.style.whiteSpace = WhiteSpace.Normal;
            textCol.Add(_nameLbl);

            _lineLbl = new Label { pickingMode = PickingMode.Ignore };
            _lineLbl.userData = PreLocalizedText.Marker;
            _lineLbl.style.fontSize = 11.5f;
            _lineLbl.style.color = LineTextColor;
            _lineLbl.style.whiteSpace = WhiteSpace.Normal;
            textCol.Add(_lineLbl);

            Add(textCol);
        }

        private void SetAvatarHover(bool hovered)
        {
            Color borderColor = hovered ? GoldHoverBorderColor : GoldHairlineColor;
            _avatarFrame.style.backgroundColor = hovered ? AvatarBgHoverColor : AvatarBgRestColor;
            _avatarFrame.style.borderTopColor = _avatarFrame.style.borderBottomColor =
                _avatarFrame.style.borderLeftColor = _avatarFrame.style.borderRightColor = borderColor;
            _avatarImg.style.unityBackgroundImageTintColor = hovered ? AvatarTintHoverColor : AvatarTintRestColor;

            if (_replayChip != null)
            {
                _replayChip.style.borderTopColor = _replayChip.style.borderBottomColor =
                    _replayChip.style.borderLeftColor = _replayChip.style.borderRightColor = borderColor;
            }
        }

        public void UpdateForTutorial(AnuAiCompanionTutorialId tutorial, int stepIndex, bool playVoice = false)
        {
            _lastTutorial = tutorial;
            _lastStepIndex = stepIndex;
            _hasShownStep = true;
            var lang = LocalizationCatalog.ActiveLanguage;
            var info = AnuAiGuideTutorialCatalog.GetCompanionLine(tutorial, stepIndex, lang);

            _nameLbl.text = $"{AnuAiGuideTutorialCatalog.GuideName}  ·  {AnuAiGuideTutorialCatalog.GetGuideRoleTitle(lang)}";
            _lineLbl.text = info.SpokenLine ?? string.Empty;
            _avatarFrame.tooltip = LocalizationCatalog.T("Clique para ouvir novamente", "Click to replay voice");

            var tex = LoadPortrait(AnuAiGuideTutorialCatalog.GetPortraitPath(info.Expression));
            if (tex != null)
                _avatarImg.style.backgroundImage = new StyleBackground(tex);

            string audioKey = $"{lang}:{info.AudioId}";
            if (playVoice && !string.Equals(_lastAudioKey, audioKey, StringComparison.Ordinal))
            {
                var voiceSvc = VoiceLineService.EnsureGlobal();
                if (voiceSvc != null)
                {
                    _lastAudioKey = audioKey;
                    _hasSpoken = true;
                    LastPlaySucceeded = false;
                    LastPlayError = string.Empty;
                    int reqGen = ++_voiceRequestGen;
                    string expectedKey = audioKey;
                    voiceSvc.PlayLine(
                        AnuAiGuideTutorialCatalog.GuideId,
                        info.SpokenLine,
                        info.AudioId,
                        onComplete: (ok, err) =>
                        {
                            if (reqGen != _voiceRequestGen) return;
                            LastPlaySucceeded = ok;
                            LastPlayError = ok ? string.Empty : (err ?? string.Empty);
                            if (!ok && VoicePlaybackRules.ShouldResetLatchOnFailure(
                                    _lastAudioKey,
                                    expectedKey,
                                    _voiceRequestGen,
                                    reqGen,
                                    VoicePlaybackRules.IsIntentionalCancelReason(err)))
                            {
                                _lastAudioKey = string.Empty;
                                _hasSpoken = false;
                            }
                        });
                }
            }
        }

        public void ReplayCurrentLine()
        {
            if (!_hasShownStep) return;
            _lastAudioKey = string.Empty;
            UpdateForTutorial(_lastTutorial, _lastStepIndex, playVoice: true);
        }

        public void StopVoiceAndReset()
        {
            _voiceRequestGen++;
            bool hadSpoken = _hasSpoken;
            _lastAudioKey = string.Empty;
            _hasSpoken = false;
            LastPlayError = string.Empty;
            LastPlaySucceeded = false;
            if (hadSpoken)
                VoiceLineService.Instance?.Stop();
        }

        public void ResetVoiceLatch()
        {
            _lastAudioKey = null;
        }

        private static Texture2D LoadPortrait(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (_cache.TryGetValue(path, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(path);
            if (tex != null) _cache[path] = tex;
            return tex;
        }
    }
}
