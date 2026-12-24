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
    /// Faixa compacta reutilizável da guia **SYRAA — IA Primordial de ANU** para acoplar nos demais
    /// tutoriais do jogo (Jogabilidade, Chat Global, Pontos de Nível e IA da Party), sem alterar
    /// recortes de spotlight nem bloquear cliques reais da interface.
    /// </summary>
    public sealed class AnuAiGuidePresenterStrip : VisualElement
    {
        private static readonly Dictionary<string, Texture2D> _cache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private readonly VisualElement _avatarImg;
        private readonly Label _nameLbl;
        private readonly Label _lineLbl;
        private string _lastAudioId;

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

            var avatarFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            avatarFrame.style.width = 48f;
            avatarFrame.style.height = 56f;
            avatarFrame.style.flexShrink = 0f;
            avatarFrame.style.marginRight = 9f;
            avatarFrame.style.overflow = Overflow.Hidden;
            avatarFrame.style.backgroundColor = new Color(0.015f, 0.036f, 0.088f, 0.94f);
            avatarFrame.style.borderTopWidth = avatarFrame.style.borderBottomWidth =
                avatarFrame.style.borderLeftWidth = avatarFrame.style.borderRightWidth = 1.2f;
            avatarFrame.style.borderTopColor = avatarFrame.style.borderBottomColor =
                avatarFrame.style.borderLeftColor = avatarFrame.style.borderRightColor = new Color(0.94f, 0.78f, 0.34f, 0.65f);
            avatarFrame.style.borderTopLeftRadius = avatarFrame.style.borderTopRightRadius =
                avatarFrame.style.borderBottomLeftRadius = avatarFrame.style.borderBottomRightRadius = 7f;

            _avatarImg = new VisualElement { pickingMode = PickingMode.Ignore };
            _avatarImg.style.width = Length.Percent(100);
            _avatarImg.style.height = Length.Percent(100);
            _avatarImg.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            avatarFrame.Add(_avatarImg);
            Add(avatarFrame);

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
            var lang = LocalizationCatalog.ActiveLanguage;
            var info = AnuAiGuideTutorialCatalog.GetCompanionLine(tutorial, stepIndex, lang);

            _nameLbl.text = $"{AnuAiGuideTutorialCatalog.GuideName}  ·  {AnuAiGuideTutorialCatalog.GetGuideRoleTitle(lang)}";
            _lineLbl.text = info.SpokenLine ?? string.Empty;

            var tex = LoadPortrait(AnuAiGuideTutorialCatalog.GetPortraitPath(info.Expression));
            if (tex != null)
                _avatarImg.style.backgroundImage = new StyleBackground(tex);

            if (playVoice && !string.Equals(_lastAudioId, info.AudioId, StringComparison.Ordinal))
            {
                _lastAudioId = info.AudioId;
                VoiceLineService.EnsureGlobal()?.PlayLine(AnuAiGuideTutorialCatalog.GuideId, info.SpokenLine, info.AudioId);
            }
        }

        public void ResetVoiceLatch()
        {
            _lastAudioId = null;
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
