using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class DwarfMerchantAndBlacksmithModal
    {
        private const string ShipDwarfTutorialInvulnOwnerId = "ship-dwarf-workshop-tutorial";
        private const string ShipDwarfTutorialCheckIconPath = "Textures/UI/Tutorial/icon_tut_check_ok";

        private static Font _shipDwarfTutorialCjkFont;
        private static Font _shipDwarfTutorialArabicFont;

        private VisualElement _shipDwarfTutorialOverlay;
        private int _shipDwarfTutorialStepIndex;
        private bool _shipDwarfTutorialInvulnActive;

        private void OpenShipDwarfTutorialIfEligible(bool force)
        {
            if (_overlay == null) return;

            if (!force)
            {
                if (!OpenedFromShip || _session?.Journey == null || _session.Journey.ShipDwarfWorkshopTutorialCompleted)
                    return;

                if (UserTutorialPersistence.HasSeen(UserTutorialId.ShipDwarfWorkshop, _session.ActiveAccountId))
                {
                    _session.Journey.CompleteShipDwarfWorkshopTutorial();
                    _session.NotifyStateChanged();
                    return;
                }

                UserTutorialPersistence.MarkSeen(UserTutorialId.ShipDwarfWorkshop, _session.ActiveAccountId);
            }
            else
            {
                if (_session == null)
                    return;
            }

            _shipDwarfTutorialStepIndex = 0;
            if (!_shipDwarfTutorialInvulnActive)
            {
                _shipDwarfTutorialInvulnActive = true;
                InvulnerabilityGuard.SetActive(ShipDwarfTutorialInvulnOwnerId, true, InvulnerabilityReason.Tutorial);
            }

            RenderShipDwarfTutorialStep();
        }

        private void CloseShipDwarfTutorialOverlay(bool markCompleted)
        {
            if (_shipDwarfTutorialOverlay != null)
            {
                var toRemove = _shipDwarfTutorialOverlay;
                _shipDwarfTutorialOverlay = null;
                toRemove.RemoveFromHierarchy();
            }

            if (_shipDwarfTutorialInvulnActive)
            {
                _shipDwarfTutorialInvulnActive = false;
                InvulnerabilityGuard.Release(ShipDwarfTutorialInvulnOwnerId);
            }

            if (markCompleted)
            {
                UserTutorialPersistence.MarkSeen(UserTutorialId.ShipDwarfWorkshop, _session?.ActiveAccountId);
                if (_session?.Journey != null)
                {
                    _session.Journey.CompleteShipDwarfWorkshopTutorial();
                    _session.NotifyStateChanged();
                }
            }
        }

        private void RenderShipDwarfTutorialStep()
        {
            if (_overlay == null) return;

            GameLanguage lang = LocalizationCatalog.ActiveLanguage;
            bool nonLatin = lang == GameLanguage.CH || lang == GameLanguage.AR;
            int stepIdx = Mathf.Clamp(_shipDwarfTutorialStepIndex, 0, ShipDwarfWorkshopTutorialCatalog.StepCount - 1);
            _shipDwarfTutorialStepIndex = stepIdx;
            bool isLastStep = stepIdx >= ShipDwarfWorkshopTutorialCatalog.StepCount - 1;
            ShipDwarfTutorialStep step = ShipDwarfWorkshopTutorialCatalog.GetStep(stepIdx, lang);

            Font osFallbackFont = ResolveShipDwarfTutorialOsFont(lang);
            Font titleFont = osFallbackFont != null ? osFallbackFont : CosmicNameStyle.DisplayFont;
            Font bodyFont = osFallbackFont != null ? osFallbackFont : PartyUiKit.BodyFont;

            // Palette: neutral obsidian surfaces (|b - r| <= 0.01f) with champagne-gold and emerald/cyan accents
            var scrimColor = new Color(0.01f, 0.01f, 0.01f, 0.78f);
            var cardObsidian = new Color(0.04f, 0.04f, 0.04f, 0.98f);
            var wellObsidian = new Color(0.02f, 0.02f, 0.02f, 0.96f);
            var goldPrimary = new Color(0.95f, 0.80f, 0.42f, 1.00f);
            var goldBorder = new Color(0.88f, 0.72f, 0.38f, 0.90f);
            var goldBorderSoft = new Color(0.90f, 0.74f, 0.40f, 0.28f);
            var goldMuted = new Color(0.80f, 0.70f, 0.50f, 0.94f);
            var emeraldText = new Color(0.38f, 0.92f, 0.76f, 1.00f);
            var emeraldBorder = new Color(0.28f, 0.86f, 0.68f, 0.78f);
            var emeraldBg = new Color(0.04f, 0.10f, 0.04f, 0.96f);
            var emeraldHeaderBorder = new Color(0.28f, 0.86f, 0.68f, 0.46f);
            var emeraldHeaderBg = new Color(0.03f, 0.07f, 0.03f, 0.92f);
            var bodyNeutral = new Color(0.918f, 0.918f, 0.918f, 1.00f);
            var subtleNeutral = new Color(0.76f, 0.76f, 0.76f, 0.90f);
            var neutralDivider = new Color(0.90f, 0.90f, 0.90f, 0.12f);
            var idleDotBg = new Color(0.20f, 0.20f, 0.20f, 1.00f);
            var idleDotBorder = new Color(0.46f, 0.46f, 0.46f, 0.38f);
            var slateBg = new Color(0.10f, 0.10f, 0.10f, 0.96f);
            var slateBorder = new Color(0.40f, 0.40f, 0.40f, 0.65f);
            var slateHoverBg = new Color(0.16f, 0.16f, 0.16f, 0.98f);
            var goldBtnBg = new Color(0.58f, 0.44f, 0.16f, 1.00f);
            var goldBtnHoverBg = new Color(0.68f, 0.52f, 0.20f, 1.00f);
            var goldBtnBorder = new Color(0.98f, 0.86f, 0.48f, 1.00f);
            var goldBtnText = new Color(1.00f, 0.96f, 0.86f, 1.00f);

            if (_shipDwarfTutorialOverlay == null)
            {
                _shipDwarfTutorialOverlay = new VisualElement
                {
                    name = "ShipDwarfTutorialOverlay",
                    pickingMode = PickingMode.Position
                };
                _shipDwarfTutorialOverlay.AddToClassList(CosmicThemeApplier.SkipClass);
                _shipDwarfTutorialOverlay.style.position = Position.Absolute;
                _shipDwarfTutorialOverlay.style.left = 0;
                _shipDwarfTutorialOverlay.style.top = 0;
                _shipDwarfTutorialOverlay.style.right = 0;
                _shipDwarfTutorialOverlay.style.bottom = 0;
                _shipDwarfTutorialOverlay.style.alignItems = Align.Center;
                _shipDwarfTutorialOverlay.style.justifyContent = Justify.Center;
                _shipDwarfTutorialOverlay.style.paddingLeft = 24;
                _shipDwarfTutorialOverlay.style.paddingRight = 24;
                _shipDwarfTutorialOverlay.style.paddingTop = 24;
                _shipDwarfTutorialOverlay.style.paddingBottom = 24;
                _shipDwarfTutorialOverlay.style.backgroundColor = scrimColor;
                _shipDwarfTutorialOverlay.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
                _shipDwarfTutorialOverlay.RegisterCallback<PointerDownEvent>(evt => evt.StopPropagation());
                _shipDwarfTutorialOverlay.RegisterCallback<DetachFromPanelEvent>(_ =>
                {
                    if (_shipDwarfTutorialInvulnActive)
                    {
                        _shipDwarfTutorialInvulnActive = false;
                        InvulnerabilityGuard.Release(ShipDwarfTutorialInvulnOwnerId);
                    }
                });
                _overlay.Add(_shipDwarfTutorialOverlay);
            }
            else
            {
                _shipDwarfTutorialOverlay.style.backgroundColor = scrimColor;
                _shipDwarfTutorialOverlay.Clear();
            }

            _shipDwarfTutorialOverlay.BringToFront();

            // Centered obsidian card
            var card = new VisualElement
            {
                name = "ShipDwarfTutorialCard",
                pickingMode = PickingMode.Position
            };
            card.AddToClassList(CosmicThemeApplier.SkipClass);
            card.style.width = Length.Percent(92);
            card.style.maxWidth = 640;
            card.style.maxHeight = Length.Percent(92);
            card.style.backgroundColor = cardObsidian;
            card.style.flexDirection = FlexDirection.Column;
            card.style.paddingLeft = 26;
            card.style.paddingRight = 26;
            card.style.paddingTop = 22;
            card.style.paddingBottom = 20;
            card.style.overflow = Overflow.Hidden;
            SetForgeBorder(card, 1.5f, goldBorder, 12f);
            card.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());

            // Subtle top champagne shimmer bar
            var topAccent = new VisualElement { pickingMode = PickingMode.Ignore };
            topAccent.style.position = Position.Absolute;
            topAccent.style.left = 48;
            topAccent.style.right = 48;
            topAccent.style.top = 0;
            topAccent.style.height = 2;
            topAccent.style.backgroundColor = new Color(0.98f, 0.85f, 0.46f, 0.72f);
            card.Add(topAccent);

            // Header row: portrait + speaker/title/subtitle/subtle zero-organic pill + close button
            var headerRow = new VisualElement
            {
                name = "ShipDwarfTutorialHeader",
                pickingMode = PickingMode.Ignore
            };
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;

            var portraitFrame = new VisualElement
            {
                name = "ShipDwarfTutorialPortraitFrame",
                pickingMode = PickingMode.Ignore
            };
            portraitFrame.style.width = 62;
            portraitFrame.style.height = 62;
            portraitFrame.style.flexShrink = 0;
            portraitFrame.style.overflow = Overflow.Hidden;
            portraitFrame.style.backgroundColor = wellObsidian;
            SetForgeBorder(portraitFrame, 1.8f, goldPrimary, 31f);

            var portraitImg = new VisualElement
            {
                name = "ShipDwarfTutorialPortraitImg",
                pickingMode = PickingMode.Ignore
            };
            portraitImg.style.width = Length.Percent(100);
            portraitImg.style.height = Length.Percent(100);
            portraitImg.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            var portraitTex = Resources.Load<Texture2D>(ShipDwarfWorkshopTutorialCatalog.PortraitResourcePath);
            if (portraitTex != null)
                portraitImg.style.backgroundImage = new StyleBackground(portraitTex);
            portraitFrame.Add(portraitImg);
            headerRow.Add(portraitFrame);

            var headerTextCol = new VisualElement { pickingMode = PickingMode.Ignore };
            headerTextCol.style.flexDirection = FlexDirection.Column;
            headerTextCol.style.flexGrow = 1;
            headerTextCol.style.minWidth = 0;
            headerTextCol.style.marginLeft = 14;
            headerTextCol.style.marginRight = 10;

            var speakerLbl = new Label(ShipDwarfWorkshopTutorialCatalog.SpeakerName)
            {
                name = "ShipDwarfTutorialSpeakerLabel",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            speakerLbl.style.fontSize = 10.5f;
            speakerLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            speakerLbl.style.letterSpacing = nonLatin ? 0f : 1.5f;
            speakerLbl.style.color = goldPrimary;
            speakerLbl.style.marginBottom = 1;
            ApplyHubFont(speakerLbl, bodyFont);
            headerTextCol.Add(speakerLbl);

            var headerTitleLbl = new Label(ShipDwarfWorkshopTutorialCatalog.GetHeaderTitle(lang))
            {
                name = "ShipDwarfTutorialHeaderTitle",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            headerTitleLbl.style.fontSize = 19;
            headerTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            headerTitleLbl.style.letterSpacing = nonLatin ? 0f : 0.4f;
            headerTitleLbl.style.color = bodyNeutral;
            headerTitleLbl.style.whiteSpace = WhiteSpace.Normal;
            ApplyHubFont(headerTitleLbl, titleFont);
            headerTextCol.Add(headerTitleLbl);

            var headerSubtitleLbl = new Label(ShipDwarfWorkshopTutorialCatalog.GetHeaderSubtitle(lang))
            {
                name = "ShipDwarfTutorialHeaderSubtitle",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            headerSubtitleLbl.style.fontSize = 11.5f;
            headerSubtitleLbl.style.letterSpacing = nonLatin ? 0f : 0.2f;
            headerSubtitleLbl.style.color = goldMuted;
            headerSubtitleLbl.style.whiteSpace = WhiteSpace.Normal;
            headerSubtitleLbl.style.marginTop = 1;
            ApplyHubFont(headerSubtitleLbl, bodyFont);
            headerTextCol.Add(headerSubtitleLbl);

            // Subtle persistent zero-organic badge in header strip
            var headerBadgePill = new VisualElement
            {
                name = "ShipDwarfTutorialHeaderZeroOrganicPill",
                pickingMode = PickingMode.Ignore
            };
            headerBadgePill.style.flexDirection = FlexDirection.Row;
            headerBadgePill.style.alignItems = Align.Center;
            headerBadgePill.style.alignSelf = Align.FlexStart;
            headerBadgePill.style.backgroundColor = emeraldHeaderBg;
            headerBadgePill.style.paddingLeft = 8;
            headerBadgePill.style.paddingRight = 8;
            headerBadgePill.style.paddingTop = 2;
            headerBadgePill.style.paddingBottom = 2;
            headerBadgePill.style.marginTop = 5;
            SetForgeBorder(headerBadgePill, 1f, emeraldHeaderBorder, 99f);

            var headerBadgeLbl = new Label(ShipDwarfWorkshopTutorialCatalog.GetZeroOrganicBadge(lang))
            {
                name = "ShipDwarfTutorialHeaderZeroOrganicLabel",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            headerBadgeLbl.style.fontSize = 10;
            headerBadgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            headerBadgeLbl.style.letterSpacing = nonLatin ? 0f : 0.3f;
            headerBadgeLbl.style.color = emeraldText;
            headerBadgeLbl.style.whiteSpace = WhiteSpace.Normal;
            ApplyHubFont(headerBadgeLbl, bodyFont);
            headerBadgePill.Add(headerBadgeLbl);
            headerTextCol.Add(headerBadgePill);

            headerRow.Add(headerTextCol);

            var closeBtn = new Button(() => CloseShipDwarfTutorialOverlay(markCompleted: true))
            {
                name = "btn_ship_dwarf_tutorial_close",
                text = "✕",
                userData = PreLocalizedText.Marker
            };
            closeBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            closeBtn.style.width = 32;
            closeBtn.style.height = 32;
            closeBtn.style.flexShrink = 0;
            closeBtn.style.alignSelf = Align.FlexStart;
            closeBtn.style.fontSize = 14;
            closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            closeBtn.style.color = subtleNeutral;
            closeBtn.style.backgroundColor = slateBg;
            closeBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            closeBtn.style.paddingLeft = 0;
            closeBtn.style.paddingRight = 0;
            closeBtn.style.paddingTop = 0;
            closeBtn.style.paddingBottom = 0;
            SetForgeBorder(closeBtn, 1f, slateBorder, 7f);
            closeBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                closeBtn.style.backgroundColor = slateHoverBg;
                closeBtn.style.color = goldPrimary;
                SetForgeBorder(closeBtn, 1f, goldBorder, 7f);
            });
            closeBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                closeBtn.style.backgroundColor = slateBg;
                closeBtn.style.color = subtleNeutral;
                SetForgeBorder(closeBtn, 1f, slateBorder, 7f);
            });
            headerRow.Add(closeBtn);
            card.Add(headerRow);

            // Subtle inner top divider
            var innerDivider = new VisualElement { pickingMode = PickingMode.Ignore };
            innerDivider.style.height = 1;
            innerDivider.style.backgroundColor = goldBorderSoft;
            innerDivider.style.marginTop = 14;
            innerDivider.style.marginBottom = 16;
            card.Add(innerDivider);

            // Content body area
            var contentArea = new VisualElement
            {
                name = "ShipDwarfTutorialContent",
                pickingMode = PickingMode.Ignore
            };
            contentArea.style.flexDirection = FlexDirection.Column;
            contentArea.style.justifyContent = Justify.Center;
            contentArea.style.minHeight = 142;

            if (stepIdx == 2)
            {
                // Highlighted emerald/cyan zero-organic callout badge on Step 2
                var zeroOrgCard = new VisualElement
                {
                    name = "ShipDwarfTutorialZeroOrganicBadge",
                    pickingMode = PickingMode.Ignore
                };
                zeroOrgCard.style.flexDirection = FlexDirection.Row;
                zeroOrgCard.style.alignItems = Align.Center;
                zeroOrgCard.style.alignSelf = Align.FlexStart;
                zeroOrgCard.style.backgroundColor = emeraldBg;
                zeroOrgCard.style.paddingLeft = 12;
                zeroOrgCard.style.paddingRight = 14;
                zeroOrgCard.style.paddingTop = 7;
                zeroOrgCard.style.paddingBottom = 7;
                zeroOrgCard.style.marginBottom = 12;
                SetForgeBorder(zeroOrgCard, 1.2f, emeraldBorder, 8f);
                zeroOrgCard.style.borderLeftWidth = 3f;
                zeroOrgCard.style.borderLeftColor = emeraldText;

                var checkIcon = CosmicUi.CreateInlineImageIcon(
                    ShipDwarfTutorialCheckIconPath, 15f, "ShipDwarfTutorialZeroOrganicIcon");
                if (checkIcon != null)
                {
                    checkIcon.style.marginRight = 8;
                    zeroOrgCard.Add(checkIcon);
                }

                var zeroOrgLbl = new Label(ShipDwarfWorkshopTutorialCatalog.GetZeroOrganicBadge(lang))
                {
                    name = "ShipDwarfTutorialZeroOrganicText",
                    pickingMode = PickingMode.Ignore,
                    userData = PreLocalizedText.Marker
                };
                zeroOrgLbl.style.fontSize = 12.5f;
                zeroOrgLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                zeroOrgLbl.style.letterSpacing = nonLatin ? 0f : 0.4f;
                zeroOrgLbl.style.color = emeraldText;
                zeroOrgLbl.style.whiteSpace = WhiteSpace.Normal;
                ApplyHubFont(zeroOrgLbl, bodyFont);
                zeroOrgCard.Add(zeroOrgLbl);
                contentArea.Add(zeroOrgCard);
            }
            else if (!string.IsNullOrEmpty(step.HighlightTag))
            {
                var tagPill = new VisualElement
                {
                    name = "ShipDwarfTutorialHighlightTag",
                    pickingMode = PickingMode.Ignore
                };
                tagPill.style.alignSelf = Align.FlexStart;
                tagPill.style.backgroundColor = wellObsidian;
                tagPill.style.paddingLeft = 10;
                tagPill.style.paddingRight = 10;
                tagPill.style.paddingTop = 3;
                tagPill.style.paddingBottom = 3;
                tagPill.style.marginBottom = 10;
                SetForgeBorder(tagPill, 1f, goldBorderSoft, 6f);

                var tagLbl = new Label(step.HighlightTag)
                {
                    name = "ShipDwarfTutorialHighlightTagLabel",
                    pickingMode = PickingMode.Ignore,
                    userData = PreLocalizedText.Marker
                };
                tagLbl.style.fontSize = 10.5f;
                tagLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                tagLbl.style.letterSpacing = nonLatin ? 0f : 1.0f;
                tagLbl.style.color = goldPrimary;
                tagLbl.style.whiteSpace = WhiteSpace.Normal;
                ApplyHubFont(tagLbl, bodyFont);
                tagPill.Add(tagLbl);
                contentArea.Add(tagPill);
            }

            var stepTitleLbl = new Label(step.Title)
            {
                name = "ShipDwarfTutorialStepTitle",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            stepTitleLbl.style.fontSize = 17;
            stepTitleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            stepTitleLbl.style.letterSpacing = nonLatin ? 0f : 0.25f;
            stepTitleLbl.style.color = goldPrimary;
            stepTitleLbl.style.whiteSpace = WhiteSpace.Normal;
            stepTitleLbl.style.marginBottom = 9;
            ApplyHubFont(stepTitleLbl, titleFont);
            contentArea.Add(stepTitleLbl);

            var stepBodyLbl = new Label(step.Body)
            {
                name = "ShipDwarfTutorialStepBody",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            stepBodyLbl.style.fontSize = 14;
            stepBodyLbl.style.letterSpacing = 0f;
            stepBodyLbl.style.color = bodyNeutral;
            stepBodyLbl.style.whiteSpace = WhiteSpace.Normal;
            ApplyHubFont(stepBodyLbl, bodyFont);
            contentArea.Add(stepBodyLbl);

            card.Add(contentArea);

            // Step dots bar (plain VisualElements, zero Unicode circles)
            var dotsRow = new VisualElement
            {
                name = "ShipDwarfTutorialDotsRow",
                pickingMode = PickingMode.Ignore
            };
            dotsRow.style.flexDirection = FlexDirection.Row;
            dotsRow.style.alignItems = Align.Center;
            dotsRow.style.justifyContent = Justify.Center;
            dotsRow.style.marginTop = 18;
            dotsRow.style.marginBottom = 14;

            for (int i = 0; i < ShipDwarfWorkshopTutorialCatalog.StepCount; i++)
            {
                bool active = i == stepIdx;
                var dot = new VisualElement
                {
                    name = $"ShipDwarfTutorialDot_{i}",
                    pickingMode = PickingMode.Ignore
                };
                dot.style.width = active ? 26 : 9;
                dot.style.height = 7;
                dot.style.marginLeft = i > 0 ? 7 : 0;
                dot.style.backgroundColor = active ? goldPrimary : idleDotBg;
                SetForgeBorder(dot, 1f, active ? goldBtnBorder : idleDotBorder, 4f);
                dotsRow.Add(dot);
            }

            var counterLbl = new Label(ShipDwarfWorkshopTutorialCatalog.GetStepCounter(lang, stepIdx))
            {
                name = "ShipDwarfTutorialStepCounter",
                pickingMode = PickingMode.Ignore,
                userData = PreLocalizedText.Marker
            };
            counterLbl.style.fontSize = 11;
            counterLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            counterLbl.style.letterSpacing = nonLatin ? 0f : 0.6f;
            counterLbl.style.color = goldMuted;
            counterLbl.style.marginLeft = 10;
            ApplyHubFont(counterLbl, bodyFont);
            dotsRow.Add(counterLbl);
            card.Add(dotsRow);

            // Footer divider
            var footerDivider = new VisualElement { pickingMode = PickingMode.Ignore };
            footerDivider.style.height = 1;
            footerDivider.style.backgroundColor = neutralDivider;
            footerDivider.style.marginBottom = 14;
            card.Add(footerDivider);

            // Footer buttons row: Skip | [Previous] Next/Finish
            var footerRow = new VisualElement
            {
                name = "ShipDwarfTutorialFooter",
                pickingMode = PickingMode.Ignore
            };
            footerRow.style.flexDirection = FlexDirection.Row;
            footerRow.style.justifyContent = Justify.SpaceBetween;
            footerRow.style.alignItems = Align.Center;

            var skipBtn = new Button(() => CloseShipDwarfTutorialOverlay(markCompleted: true))
            {
                name = "btn_ship_dwarf_tutorial_skip",
                text = ShipDwarfWorkshopTutorialCatalog.GetSkipLabel(lang),
                userData = PreLocalizedText.Marker
            };
            ApplyShipDwarfTutorialSlateButtonStyle(skipBtn, slateBg, slateHoverBg, slateBorder, goldBorder, subtleNeutral, bodyNeutral, bodyFont, nonLatin);
            footerRow.Add(skipBtn);

            var rightButtons = new VisualElement { pickingMode = PickingMode.Ignore };
            rightButtons.style.flexDirection = FlexDirection.Row;
            rightButtons.style.alignItems = Align.Center;

            if (stepIdx > 0)
            {
                var prevBtn = new Button(() =>
                {
                    if (_shipDwarfTutorialStepIndex > 0)
                    {
                        _shipDwarfTutorialStepIndex--;
                        RenderShipDwarfTutorialStep();
                    }
                })
                {
                    name = "btn_ship_dwarf_tutorial_prev",
                    text = ShipDwarfWorkshopTutorialCatalog.GetPrevLabel(lang),
                    userData = PreLocalizedText.Marker
                };
                ApplyShipDwarfTutorialSlateButtonStyle(prevBtn, slateBg, slateHoverBg, slateBorder, goldBorder, subtleNeutral, bodyNeutral, bodyFont, nonLatin);
                prevBtn.style.marginRight = 10;
                rightButtons.Add(prevBtn);
            }

            var nextBtn = new Button(() =>
            {
                if (_shipDwarfTutorialStepIndex + 1 < ShipDwarfWorkshopTutorialCatalog.StepCount)
                {
                    _shipDwarfTutorialStepIndex++;
                    RenderShipDwarfTutorialStep();
                }
                else
                {
                    CloseShipDwarfTutorialOverlay(markCompleted: true);
                }
            })
            {
                name = "btn_ship_dwarf_tutorial_next",
                userData = PreLocalizedText.Marker
            };
            nextBtn.AddToClassList(CosmicThemeApplier.SkipClass);
            nextBtn.style.minWidth = 128;
            nextBtn.style.height = 36;
            nextBtn.style.paddingLeft = 18;
            nextBtn.style.paddingRight = 18;
            nextBtn.style.backgroundColor = goldBtnBg;
            nextBtn.style.color = goldBtnText;
            nextBtn.style.fontSize = 13;
            nextBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            nextBtn.style.letterSpacing = nonLatin ? 0f : 0.4f;
            SetForgeBorder(nextBtn, 1.4f, goldBtnBorder, 8f);
            nextBtn.RegisterCallback<PointerEnterEvent>(_ => nextBtn.style.backgroundColor = goldBtnHoverBg);
            nextBtn.RegisterCallback<PointerLeaveEvent>(_ => nextBtn.style.backgroundColor = goldBtnBg);

            if (isLastStep)
            {
                CosmicUi.SetButtonIconAndText(
                    nextBtn,
                    ShipDwarfTutorialCheckIconPath,
                    ShipDwarfWorkshopTutorialCatalog.GetFinishLabel(lang),
                    15f,
                    6f);
                var btnLbl = nextBtn.Q<Label>("pd_btn_png_label");
                if (btnLbl != null)
                {
                    btnLbl.userData = PreLocalizedText.Marker;
                    btnLbl.style.color = goldBtnText;
                    btnLbl.style.fontSize = 13;
                    btnLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    btnLbl.style.letterSpacing = nonLatin ? 0f : 0.4f;
                    ApplyHubFont(btnLbl, bodyFont);
                }
            }
            else
            {
                nextBtn.text = ShipDwarfWorkshopTutorialCatalog.GetNextLabel(lang);
                ApplyHubFont(nextBtn, bodyFont);
            }

            rightButtons.Add(nextBtn);
            footerRow.Add(rightButtons);
            card.Add(footerRow);

            _shipDwarfTutorialOverlay.Add(card);
        }

        private static void ApplyShipDwarfTutorialSlateButtonStyle(
            Button btn,
            Color restBg,
            Color hoverBg,
            Color restBorder,
            Color hoverBorder,
            Color restText,
            Color hoverText,
            Font font,
            bool nonLatin)
        {
            btn.AddToClassList(CosmicThemeApplier.SkipClass);
            btn.style.minWidth = 96;
            btn.style.height = 36;
            btn.style.paddingLeft = 16;
            btn.style.paddingRight = 16;
            btn.style.backgroundColor = restBg;
            btn.style.color = restText;
            btn.style.fontSize = 12.5f;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.letterSpacing = nonLatin ? 0f : 0.3f;
            SetForgeBorder(btn, 1f, restBorder, 8f);
            ApplyHubFont(btn, font);
            btn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                btn.style.backgroundColor = hoverBg;
                btn.style.color = hoverText;
                SetForgeBorder(btn, 1f, hoverBorder, 8f);
            });
            btn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                btn.style.backgroundColor = restBg;
                btn.style.color = restText;
                SetForgeBorder(btn, 1f, restBorder, 8f);
            });
        }

        private static Font ResolveShipDwarfTutorialOsFont(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (_shipDwarfTutorialCjkFont == null)
                    _shipDwarfTutorialCjkFont = TryCreateShipDwarfOsFont(
                        new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" },
                        24);
                return _shipDwarfTutorialCjkFont;
            }
            if (lang == GameLanguage.AR)
            {
                if (_shipDwarfTutorialArabicFont == null)
                    _shipDwarfTutorialArabicFont = TryCreateShipDwarfOsFont(
                        new[] { "Segoe UI", "Tahoma", "Noto Sans Arabic", "DejaVu Sans", "Arial" },
                        24);
                return _shipDwarfTutorialArabicFont;
            }
            return null;
        }

        private static Font TryCreateShipDwarfOsFont(string[] candidates, int size)
        {
            try
            {
                return Font.CreateDynamicFontFromOSFont(candidates, size);
            }
            catch
            {
                // Headless/EditMode fallback when OS fonts are unavailable.
                return null;
            }
        }
    }
}
