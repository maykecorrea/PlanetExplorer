using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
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

        private readonly VisualElement _avatarFrame;
        private readonly VisualElement _avatarImg;
        private readonly Label _nameLbl;
        private readonly Label _lineLbl;
        private string _lastAudioKey;
        private AnuAiCompanionTutorialId _lastTutorial;
        private int _lastStepIndex;
        private bool _hasSpoken;

        public AnuAiGuidePresenterStrip(string elementName = "AnuAiGuidePresenterStrip")
        {
            name = elementName;
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.backgroundColor = new Color(0.024f, 0.060f, 0.138f, 0.90f);
            style.borderTopWidth = style.borderBottomWidth = style.borderRightWidth = 1f;
            style.borderLeftWidth = 3f;
            style.borderTopColor = style.borderBottomColor = style.borderRightColor = new Color(0.32f, 0.86f, 1.00f, 0.34f);
            style.borderLeftColor = new Color(0.94f, 0.78f, 0.34f, 0.82f);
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
            _avatarFrame.style.backgroundColor = new Color(0.015f, 0.036f, 0.088f, 0.94f);
            _avatarFrame.style.borderTopWidth = _avatarFrame.style.borderBottomWidth =
                _avatarFrame.style.borderLeftWidth = _avatarFrame.style.borderRightWidth = 1.2f;
            _avatarFrame.style.borderTopColor = _avatarFrame.style.borderBottomColor =
                _avatarFrame.style.borderLeftColor = _avatarFrame.style.borderRightColor = new Color(0.94f, 0.78f, 0.34f, 0.65f);
            _avatarFrame.style.borderTopLeftRadius = _avatarFrame.style.borderTopRightRadius =
                _avatarFrame.style.borderBottomLeftRadius = _avatarFrame.style.borderBottomRightRadius = 7f;
            _avatarFrame.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                ReplayCurrentLine();
            });

            _avatarImg = new VisualElement { pickingMode = PickingMode.Ignore };
            _avatarImg.style.width = Length.Percent(100);
            _avatarImg.style.height = Length.Percent(100);
            _avatarImg.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            _avatarFrame.Add(_avatarImg);

            var replayTex = LoadPortrait(AudioReplayIconPath);
            if (replayTex != null)
            {
                var replayChip = new VisualElement
                {
                    name = "AudioReplayBadge",
                    pickingMode = PickingMode.Ignore
                };
                replayChip.style.position = Position.Absolute;
                replayChip.style.right = 2f;
                replayChip.style.bottom = 2f;
                replayChip.style.width = 18f;
                replayChip.style.height = 18f;
                replayChip.style.alignItems = Align.Center;
                replayChip.style.justifyContent = Justify.Center;
                replayChip.style.backgroundColor = new Color(0.015f, 0.036f, 0.088f, 0.86f);
                replayChip.style.borderTopWidth = replayChip.style.borderBottomWidth =
                    replayChip.style.borderLeftWidth = replayChip.style.borderRightWidth = 1f;
                replayChip.style.borderTopColor = replayChip.style.borderBottomColor =
                    replayChip.style.borderLeftColor = replayChip.style.borderRightColor = new Color(0.94f, 0.78f, 0.34f, 0.72f);
                replayChip.style.borderTopLeftRadius = replayChip.style.borderTopRightRadius =
                    replayChip.style.borderBottomLeftRadius = replayChip.style.borderBottomRightRadius = 5f;

                var replayIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                replayIcon.style.width = 14f;
                replayIcon.style.height = 14f;
                replayIcon.style.backgroundImage = new StyleBackground(replayTex);
                replayIcon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                replayChip.Add(replayIcon);

                _avatarFrame.Add(replayChip);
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
            _nameLbl.style.color = new Color(0.98f, 0.84f, 0.40f);
            _nameLbl.style.marginBottom = 1f;
            _nameLbl.style.whiteSpace = WhiteSpace.Normal;
            textCol.Add(_nameLbl);

            _lineLbl = new Label { pickingMode = PickingMode.Ignore };
            _lineLbl.userData = PreLocalizedText.Marker;
            _lineLbl.style.fontSize = 11.5f;
            _lineLbl.style.color = new Color(0.76f, 0.93f, 1.00f);
            _lineLbl.style.whiteSpace = WhiteSpace.Normal;
            textCol.Add(_lineLbl);

            Add(textCol);
        }

        public void UpdateForTutorial(AnuAiCompanionTutorialId tutorial, int stepIndex, bool playVoice = false)
        {
            _lastTutorial = tutorial;
            _lastStepIndex = stepIndex;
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
                _lastAudioKey = audioKey;
                var voiceSvc = VoiceLineService.EnsureGlobal();
                if (voiceSvc != null)
                {
                    _hasSpoken = true;
                    voiceSvc.PlayLine(AnuAiGuideTutorialCatalog.GuideId, info.SpokenLine, info.AudioId);
                }
            }
        }

        public void ReplayCurrentLine()
        {
            _lastAudioKey = null;
            UpdateForTutorial(_lastTutorial, _lastStepIndex, playVoice: true);
        }

        public void StopVoiceAndReset()
        {
            _lastAudioKey = null;
            if (_hasSpoken)
            {
                _hasSpoken = false;
                VoiceLineService.Instance?.Stop();
            }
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
