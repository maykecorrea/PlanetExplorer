using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Camada parcial AAA de iluminacao viva do cristal de ametista do dock direito
    /// e VFX octogonal termico de sobrecarga / recarga para os 7 slots espaciais.
    /// 100% UI Toolkit (<see cref="Painter2D"/> + imagens RGBA transparentes), sem shaders extras,
    /// zero uGUI e zero alocacao de GC por frame apos inicializacao.
    /// </summary>
    public sealed partial class SpaceFlightHudOverlay
    {
        private const string DockCrystalAuraAmethystResource = "Textures/UI/SpaceCombat/fx_dock_crystal_aura_amethyst";
        private const string DockCrystalAuraOverloadResource = "Textures/UI/SpaceCombat/fx_dock_crystal_aura_overload";
        private const string DockCrystalFlareDiamondResource = "Textures/UI/SpaceCombat/fx_dock_crystal_flare_diamond";
        private const string SlotOverloadOctGlowResource = "Textures/UI/SpaceCombat/fx_slot_overload_oct_glow";
        private const string SlotOverloadPlasmaResource = "Textures/UI/SpaceCombat/fx_slot_overload_plasma";

        private const string OverloadPillStateClass = "pd-dock-name-pill--overload";

        private const float DockCrystalAuraWidthPx = 116f;
        private const float DockCrystalAuraHeightPx = 116f;
        private const float DockCrystalFlareSizePx = 82f;

        private const float SlotOctWidthPx = 60f;
        private const float SlotOctHeightPx = 62f;
        private const float SlotOuterBleedPx = 10f;
        private const float SlotCoronaSizePx = 108f;
        private const float SlotPlasmaSizePx = 74f;
        private const float SlotBezelRadiusX = 29.5f;
        private const float SlotBezelRadiusY = 30.5f;
        private const float SlotShroudRadiusX = 28.5f;
        private const float SlotShroudRadiusY = 29.5f;

        private const float ChargeFullEpsilon = 0.995f;
        private const float FlashVisibleThreshold = 0.01f;
        private const float AlphaCacheEpsilon = 0.004f;
        private const float AngleCacheEpsilon = 0.15f;
        private const float TimeRepaintEpsilon = 0.001f;

        private static readonly List<StylePropertyName> EmptyTransitionProperties =
            new List<StylePropertyName> { new StylePropertyName("none") };
        private static readonly List<TimeValue> ZeroTransitionTimes =
            new List<TimeValue> { new TimeValue(0f, TimeUnit.Second) };

        private static readonly Color NormalPillBgColor = new Color(0.020f, 0.020f, 0.020f, 0.92f);
        private static readonly Color NormalPillBorderColor = new Color(0.84f, 0.68f, 0.34f, 0.45f);
        private static readonly Color NormalPillTextColor = new Color(0.98f, 0.94f, 0.82f, 1.00f);

        private static readonly Color OverloadPillBgColor = new Color(8f / 255f, 2f / 255f, 2f / 255f, 0.96f);
        private static readonly Color OverloadPillBorderLow = new Color(0.96f, 0.16f, 0.14f, 0.92f);
        private static readonly Color OverloadPillBorderHigh = new Color(1.00f, 0.68f, 0.22f, 1.00f);
        private static readonly Color OverloadPillTextLow = new Color(1.00f, 0.82f, 0.56f, 1.00f);
        private static readonly Color OverloadPillTextHigh = new Color(1.00f, 0.96f, 0.86f, 1.00f);

        private static readonly Color CrystalAmethystCore = new Color(0.76f, 0.36f, 1.00f, 1.00f);
        private static readonly Color CrystalOverloadCore = new Color(1.00f, 0.22f, 0.20f, 1.00f);
        private static readonly Color CrystalLavenderTone = new Color(0.92f, 0.72f, 1.00f, 1.00f);
        private static readonly Color CrystalOverloadMagenta = new Color(1.00f, 0.42f, 0.58f, 1.00f);
        private static readonly Color CrystalPaleGoldTone = new Color(1.00f, 0.88f, 0.56f, 1.00f);
        private static readonly Color CrystalOverloadAmber = new Color(1.00f, 0.74f, 0.28f, 1.00f);
        private static readonly Color CrystalWhiteViolet = new Color(0.98f, 0.92f, 1.00f, 1.00f);
        private static readonly Color CrystalWhiteWarm = new Color(1.00f, 0.92f, 0.78f, 1.00f);

        private static readonly Color ShroudObsidianCrimson = new Color(0.038f, 0.008f, 0.012f, 1.00f);
        private static readonly Color ShroudInnerGlowCrimson = new Color(0.96f, 0.16f, 0.12f, 1.00f);
        private static readonly Color ShroudBackdropDisc = new Color(0.020f, 0.005f, 0.009f, 1.00f);
        private static readonly Color SweepTrackDark = new Color(0.045f, 0.012f, 0.014f, 1.00f);
        private static readonly Color SweepTrackHairline = new Color(0.38f, 0.09f, 0.09f, 1.00f);
        private static readonly Color SweepUnfilledEmber = new Color(0.88f, 0.14f, 0.10f, 1.00f);
        private static readonly Color ArcPlasmaGlow = new Color(1.00f, 0.28f, 0.40f, 1.00f);
        private static readonly Color ArcPlasmaCore = new Color(1.00f, 0.94f, 0.76f, 1.00f);
        private static readonly Color EmberHotColor = new Color(1.00f, 0.72f, 0.26f, 1.00f);
        private static readonly Color EmberDeepColor = new Color(1.00f, 0.28f, 0.14f, 1.00f);
        private static readonly Color CoolReadyCyan = new Color(0.32f, 0.96f, 1.00f, 1.00f);
        private static readonly Color CoolReadyGold = new Color(1.00f, 0.90f, 0.54f, 1.00f);

        private DockCrystalLightVfxWidgets _dockCrystalVfx;

        private sealed class DockCrystalLightVfxWidgets
        {
            public VisualElement LayerRoot;
            public Image AuraAmethyst;
            public Image AuraOverload;
            public Image FlareDiamond;
            public DockCrystalLightElement Canvas;

            public float LastAmethystAlpha = -1f;
            public float LastAmethystScale = -1f;
            public float LastOverloadAlpha = -1f;
            public float LastOverloadScale = -1f;
            public float LastFlareAlpha = -1f;
            public float LastFlareScale = -1f;
            public float LastFlareRotDeg = -999f;
            public float LastPaintedTime = -999f;
            public bool LastOverloaded;
            public bool LastFiring;
            public bool LastWarp;
        }

        private sealed class SlotOverloadVfxWidgets
        {
            public MothershipSkillId SkillId;
            public Image CoronaImg;
            public Image PlasmaImg;
            public SlotOverloadShroudElement ShroudCanvas;
            public OctagonOverloadVfxElement OctagonCanvas;
            public bool WasOverloaded;
            public float CoolReadyFlash01;

            public float LastCoronaAlpha = -1f;
            public float LastCoronaScale = -1f;
            public float LastPlasmaAlpha = -1f;
            public float LastPlasmaRotDeg = -999f;
            public float LastShroudAlpha = -1f;
            public bool LastShroudVisible;
            public bool LastOctVisualActive;
        }

        private static void NeutralizeDockButtonGlobalTransition(Button btn)
        {
            if (btn == null) return;
            btn.style.transitionProperty = EmptyTransitionProperties;
            btn.style.transitionDuration = ZeroTransitionTimes;
            btn.style.transitionDelay = ZeroTransitionTimes;
            btn.style.translate = new Translate(0f, 0f, 0f);
            btn.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 0f,
                color = Color.clear
            };
        }

        private void AttachDockCrystalLightVfx(VisualElement dockRoot)
        {
            if (dockRoot == null) return;

            var existing = dockRoot.Q<VisualElement>("SpaceDockCrystalLightLayer");
            if (existing != null) existing.RemoveFromHierarchy();

            var layer = new VisualElement { name = "SpaceDockCrystalLightLayer" };
            layer.pickingMode = PickingMode.Ignore;
            layer.style.position = Position.Absolute;
            layer.style.left = 0f;
            layer.style.right = 0f;
            layer.style.top = 0f;
            layer.style.bottom = 0f;
            layer.style.overflow = Overflow.Visible;
            dockRoot.Add(layer);

            float centerXPct = SpaceDockOverloadVfxRules.CrystalCenterNormX * 100f;
            float centerYPct = SpaceDockOverloadVfxRules.CrystalCenterNormY * 100f;
            float apexXPct = SpaceDockOverloadVfxRules.CrystalApexNormX * 100f;
            float apexYPct = SpaceDockOverloadVfxRules.CrystalApexNormY * 100f;

            var auraAmethyst = CreateCrystalOverlayImage(
                "SpaceDockCrystalAuraAmethyst",
                DockCrystalAuraAmethystResource,
                centerXPct,
                centerYPct,
                DockCrystalAuraWidthPx,
                DockCrystalAuraHeightPx,
                0.68f);
            layer.Add(auraAmethyst);

            var auraOverload = CreateCrystalOverlayImage(
                "SpaceDockCrystalAuraOverload",
                DockCrystalAuraOverloadResource,
                centerXPct,
                centerYPct,
                DockCrystalAuraWidthPx,
                DockCrystalAuraHeightPx,
                0f);
            layer.Add(auraOverload);

            var canvas = new DockCrystalLightElement();
            layer.Add(canvas);

            var flareDiamond = CreateCrystalOverlayImage(
                "SpaceDockCrystalFlareDiamond",
                DockCrystalFlareDiamondResource,
                apexXPct,
                apexYPct,
                DockCrystalFlareSizePx,
                DockCrystalFlareSizePx,
                0.60f);
            layer.Add(flareDiamond);

            _dockCrystalVfx = new DockCrystalLightVfxWidgets
            {
                LayerRoot = layer,
                AuraAmethyst = auraAmethyst,
                AuraOverload = auraOverload,
                FlareDiamond = flareDiamond,
                Canvas = canvas
            };
        }

        private void UpdateDockCrystalLightVfx(
            float timeSec,
            bool anyOverloaded,
            bool anyFiring,
            bool warpActive,
            float maxOverloadRemaining01)
        {
            var vfx = _dockCrystalVfx;
            if (vfx == null) return;

            var state = SpaceDockOverloadVfxRules.EvaluateCrystalLightState(
                timeSec,
                anyOverloaded,
                anyFiring,
                warpActive,
                maxOverloadRemaining01);

            if (vfx.AuraAmethyst != null)
            {
                if (Mathf.Abs(state.AmethystAuraAlpha - vfx.LastAmethystAlpha) > AlphaCacheEpsilon)
                {
                    vfx.LastAmethystAlpha = state.AmethystAuraAlpha;
                    vfx.AuraAmethyst.style.opacity = state.AmethystAuraAlpha;
                    vfx.AuraAmethyst.style.display = state.AmethystAuraAlpha > 0.004f ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (Mathf.Abs(state.AmethystAuraScale - vfx.LastAmethystScale) > AlphaCacheEpsilon)
                {
                    vfx.LastAmethystScale = state.AmethystAuraScale;
                    vfx.AuraAmethyst.style.scale = new Scale(new Vector3(state.AmethystAuraScale, state.AmethystAuraScale, 1f));
                }
            }

            if (vfx.AuraOverload != null)
            {
                if (Mathf.Abs(state.OverloadAuraAlpha - vfx.LastOverloadAlpha) > AlphaCacheEpsilon)
                {
                    vfx.LastOverloadAlpha = state.OverloadAuraAlpha;
                    vfx.AuraOverload.style.opacity = state.OverloadAuraAlpha;
                    vfx.AuraOverload.style.display = state.OverloadAuraAlpha > 0.004f ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (Mathf.Abs(state.OverloadAuraScale - vfx.LastOverloadScale) > AlphaCacheEpsilon)
                {
                    vfx.LastOverloadScale = state.OverloadAuraScale;
                    vfx.AuraOverload.style.scale = new Scale(new Vector3(state.OverloadAuraScale, state.OverloadAuraScale, 1f));
                }
            }

            if (vfx.FlareDiamond != null)
            {
                if (Mathf.Abs(state.FlareAlpha - vfx.LastFlareAlpha) > AlphaCacheEpsilon)
                {
                    vfx.LastFlareAlpha = state.FlareAlpha;
                    vfx.FlareDiamond.style.opacity = state.FlareAlpha;
                    vfx.FlareDiamond.style.display = state.FlareAlpha > 0.004f ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (Mathf.Abs(state.FlareScale - vfx.LastFlareScale) > AlphaCacheEpsilon)
                {
                    vfx.LastFlareScale = state.FlareScale;
                    vfx.FlareDiamond.style.scale = new Scale(new Vector3(state.FlareScale, state.FlareScale, 1f));
                }
                if (Mathf.Abs(state.FlareRotationDeg - vfx.LastFlareRotDeg) > AngleCacheEpsilon)
                {
                    vfx.LastFlareRotDeg = state.FlareRotationDeg;
                    vfx.FlareDiamond.style.rotate = new Rotate(Angle.Degrees(state.FlareRotationDeg));
                }
            }

            if (vfx.Canvas != null)
            {
                bool stateChanged = anyOverloaded != vfx.LastOverloaded
                    || anyFiring != vfx.LastFiring
                    || warpActive != vfx.LastWarp;
                bool timeMoved = Mathf.Abs(timeSec - vfx.LastPaintedTime) > TimeRepaintEpsilon;

                vfx.Canvas.State = state;
                vfx.Canvas.TimeSec = timeSec;
                if (stateChanged || timeMoved)
                {
                    vfx.LastOverloaded = anyOverloaded;
                    vfx.LastFiring = anyFiring;
                    vfx.LastWarp = warpActive;
                    vfx.LastPaintedTime = timeSec;
                    vfx.Canvas.MarkDirtyRepaint();
                }
            }
        }

        private static SlotOverloadVfxWidgets AttachSlotOverloadVfx(
            VisualElement slotAnchor,
            VisualElement btn,
            MothershipSkillId id)
        {
            var coronaTex = LoadSpaceArt(SlotOverloadOctGlowResource);
            var coronaImg = new Image
            {
                name = "SpaceSkillOverloadCorona_" + id,
                image = coronaTex,
                scaleMode = ScaleMode.ScaleToFit
            };
            coronaImg.pickingMode = PickingMode.Ignore;
            coronaImg.style.position = Position.Absolute;
            coronaImg.style.left = (SlotOctWidthPx - SlotCoronaSizePx) * 0.5f;
            coronaImg.style.top = (SlotOctHeightPx - SlotCoronaSizePx) * 0.5f;
            coronaImg.style.width = SlotCoronaSizePx;
            coronaImg.style.height = SlotCoronaSizePx;
            coronaImg.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
            coronaImg.style.opacity = 0f;
            coronaImg.style.display = DisplayStyle.None;

            var plasmaTex = LoadSpaceArt(SlotOverloadPlasmaResource);
            var plasmaImg = new Image
            {
                name = "SpaceSkillOverloadPlasma_" + id,
                image = plasmaTex,
                scaleMode = ScaleMode.ScaleToFit
            };
            plasmaImg.pickingMode = PickingMode.Ignore;
            plasmaImg.style.position = Position.Absolute;
            plasmaImg.style.left = (SlotOctWidthPx - SlotPlasmaSizePx) * 0.5f;
            plasmaImg.style.top = (SlotOctHeightPx - SlotPlasmaSizePx) * 0.5f;
            plasmaImg.style.width = SlotPlasmaSizePx;
            plasmaImg.style.height = SlotPlasmaSizePx;
            plasmaImg.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
            plasmaImg.style.opacity = 0f;
            plasmaImg.style.display = DisplayStyle.None;

            var shroudCanvas = new SlotOverloadShroudElement(id);
            var octagonCanvas = new OctagonOverloadVfxElement(id, GetSkillSignatureTone(id));

            if (slotAnchor != null)
            {
                // Corona octogonal oca (108px) abracando ambas as arestas da moldura dourada; centro permanece livre para o "%".
                int btnIdx = btn != null ? slotAnchor.IndexOf(btn) : -1;
                if (btnIdx >= 0)
                {
                    slotAnchor.Insert(btnIdx + 1, coronaImg);
                    slotAnchor.Insert(btnIdx + 2, octagonCanvas);
                }
                else
                {
                    slotAnchor.Add(coronaImg);
                    slotAnchor.Add(octagonCanvas);
                }
            }

            if (btn != null)
            {
                // Plasma giratorio fica logo acima da arte da gema, abaixo dos rotulos e pips.
                var artEl = btn.Q<Image>("SpaceSkillArt_" + id);
                int plasmaIdx = artEl != null ? btn.IndexOf(artEl) + 1 : Mathf.Min(1, btn.childCount);
                btn.Insert(Mathf.Clamp(plasmaIdx, 0, btn.childCount), plasmaImg);

                // Escudo octogonal + disco escuro de leitura ficam logo abaixo do cdBigLbl (topo da pilha).
                int shroudIdx = btn.childCount;
                for (int c = btn.childCount - 1; c >= 0; c--)
                {
                    if (btn[c] is Label)
                    {
                        shroudIdx = c;
                        break;
                    }
                }
                btn.Insert(Mathf.Clamp(shroudIdx, 0, btn.childCount), shroudCanvas);
            }

            return new SlotOverloadVfxWidgets
            {
                SkillId = id,
                CoronaImg = coronaImg,
                PlasmaImg = plasmaImg,
                ShroudCanvas = shroudCanvas,
                OctagonCanvas = octagonCanvas
            };
        }

        private static void UpdateSlotOverloadVfx(
            SlotOverloadVfxWidgets fx,
            MothershipSkillId id,
            float timeSec,
            float dt,
            bool isChargeWeapon,
            bool isOverloaded,
            float chargePercent,
            bool isActiveNow)
        {
            if (fx == null) return;

            var state = SpaceDockOverloadVfxRules.EvaluateSlotOverloadVfxState(
                timeSec,
                isChargeWeapon,
                isOverloaded,
                chargePercent,
                isActiveNow,
                fx.WasOverloaded,
                fx.CoolReadyFlash01,
                dt);

            fx.WasOverloaded = state.IsOverloaded;
            fx.CoolReadyFlash01 = state.CoolReadyFlash01;

            if (fx.CoronaImg != null)
            {
                if (Mathf.Abs(state.CoronaAlpha - fx.LastCoronaAlpha) > AlphaCacheEpsilon)
                {
                    fx.LastCoronaAlpha = state.CoronaAlpha;
                    fx.CoronaImg.style.opacity = state.CoronaAlpha;
                    fx.CoronaImg.style.display = state.CoronaAlpha > 0.004f ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (Mathf.Abs(state.CoronaScale - fx.LastCoronaScale) > AlphaCacheEpsilon)
                {
                    fx.LastCoronaScale = state.CoronaScale;
                    fx.CoronaImg.style.scale = new Scale(new Vector3(state.CoronaScale, state.CoronaScale, 1f));
                }
            }

            if (fx.PlasmaImg != null)
            {
                float plasmaAlpha = Mathf.Clamp01(state.PlasmaAlpha * 0.76f);
                if (Mathf.Abs(plasmaAlpha - fx.LastPlasmaAlpha) > AlphaCacheEpsilon)
                {
                    fx.LastPlasmaAlpha = plasmaAlpha;
                    fx.PlasmaImg.style.opacity = plasmaAlpha;
                    fx.PlasmaImg.style.display = plasmaAlpha > 0.004f ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (Mathf.Abs(state.PlasmaRotationDeg - fx.LastPlasmaRotDeg) > AngleCacheEpsilon)
                {
                    fx.LastPlasmaRotDeg = state.PlasmaRotationDeg;
                    fx.PlasmaImg.style.rotate = new Rotate(Angle.Degrees(state.PlasmaRotationDeg));
                }
            }

            if (fx.ShroudCanvas != null)
            {
                bool showShroud = state.IsOverloaded && state.ShroudAlpha > 0.004f;
                bool visChanged = showShroud != fx.LastShroudVisible;
                bool alphaChanged = showShroud && Mathf.Abs(state.ShroudAlpha - fx.LastShroudAlpha) > AlphaCacheEpsilon;
                if (visChanged || alphaChanged)
                {
                    fx.LastShroudVisible = showShroud;
                    fx.LastShroudAlpha = state.ShroudAlpha;
                    fx.ShroudCanvas.IsOverloaded = showShroud;
                    fx.ShroudCanvas.ShroudAlpha = state.ShroudAlpha;
                    fx.ShroudCanvas.Pulse01 = state.OverloadPulse01;
                    fx.ShroudCanvas.style.display = showShroud ? DisplayStyle.Flex : DisplayStyle.None;
                    fx.ShroudCanvas.MarkDirtyRepaint();
                }
            }

            if (fx.OctagonCanvas != null)
            {
                bool showPartialCharge = !state.IsOverloaded && isChargeWeapon && state.Charge01 < ChargeFullEpsilon;
                bool showFlash = state.CoolReadyFlash01 > FlashVisibleThreshold;
                bool activeVisual = state.IsOverloaded || showFlash || showPartialCharge;

                fx.OctagonCanvas.State = state;
                fx.OctagonCanvas.TimeSec = timeSec;
                fx.OctagonCanvas.IsChargeWeapon = isChargeWeapon;
                fx.OctagonCanvas.SignatureTone = GetSkillSignatureTone(id);

                if (activeVisual || fx.LastOctVisualActive)
                {
                    fx.LastOctVisualActive = activeVisual;
                    fx.OctagonCanvas.style.display = activeVisual ? DisplayStyle.Flex : DisplayStyle.None;
                    fx.OctagonCanvas.MarkDirtyRepaint();
                }
            }
        }

        private static void ApplySlotNamePillState(
            Label nameLbl,
            MothershipSkillId id,
            string baseShortTag,
            bool isOverloaded,
            float overloadPulse01)
        {
            if (nameLbl == null) return;

            if (isOverloaded)
            {
                string overloadTag = SpaceDockOverloadVfxRules.ResolveOverloadShortTag(
                    ResolveLanguageCode(GameSettingsManager.CurrentLanguage));
                float p = Mathf.Clamp01(overloadPulse01);

                nameLbl.EnableInClassList(OverloadPillStateClass, true);
                if (nameLbl.text != overloadTag)
                    nameLbl.text = overloadTag;
                nameLbl.style.top = SlotOctHeightPx - 1f;
                nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
                nameLbl.style.backgroundColor = OverloadPillBgColor;
                SetBorder(nameLbl, 1.25f, Color.Lerp(OverloadPillBorderLow, OverloadPillBorderHigh, p));
                nameLbl.style.color = Color.Lerp(OverloadPillTextLow, OverloadPillTextHigh, p);
                return;
            }

            string safeBaseTag = baseShortTag ?? string.Empty;
            bool hadOverload = nameLbl.ClassListContains(OverloadPillStateClass);
            if (hadOverload || nameLbl.text != safeBaseTag)
            {
                nameLbl.EnableInClassList(OverloadPillStateClass, false);
                nameLbl.text = safeBaseTag;
                nameLbl.style.top = SlotOctHeightPx - 3f;
                nameLbl.style.whiteSpace = WhiteSpace.NoWrap;
                nameLbl.style.backgroundColor = NormalPillBgColor;
                SetBorder(nameLbl, 1f, NormalPillBorderColor);
                nameLbl.style.color = NormalPillTextColor;
            }
        }

        private static string ResolveLanguageCode(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR: return "BR";
                case GameLanguage.PT: return "PT";
                case GameLanguage.FR: return "FR";
                case GameLanguage.AL: return "AL";
                case GameLanguage.AR: return "AR";
                case GameLanguage.CH: return "CH";
                default: return "EN";
            }
        }

        private static Image CreateCrystalOverlayImage(
            string elementName,
            string resourcePath,
            float centerXPct,
            float centerYPct,
            float widthPx,
            float heightPx,
            float initialOpacity)
        {
            var img = new Image
            {
                name = elementName,
                image = LoadSpaceArt(resourcePath),
                scaleMode = ScaleMode.ScaleToFit
            };
            img.pickingMode = PickingMode.Ignore;
            img.style.position = Position.Absolute;
            img.style.left = Length.Percent(centerXPct);
            img.style.top = Length.Percent(centerYPct);
            img.style.width = widthPx;
            img.style.height = heightPx;
            img.style.marginLeft = -widthPx * 0.5f;
            img.style.marginTop = -heightPx * 0.5f;
            img.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
            img.style.opacity = initialOpacity;
            img.style.display = initialOpacity > 0.004f ? DisplayStyle.Flex : DisplayStyle.None;
            return img;
        }

        private sealed class DockCrystalLightElement : VisualElement
        {
            private const int OrbitMoteCount = 8;
            private readonly Vector2[] _diamondPts = new Vector2[4];
            private readonly Vector2[] _wavePts = new Vector2[4];

            public SpaceDockOverloadVfxRules.CrystalLightVfxState State;
            public float TimeSec;

            public DockCrystalLightElement()
            {
                name = "SpaceDockCrystalLightCanvas";
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0f;
                style.right = 0f;
                style.top = 0f;
                style.bottom = 0f;
                style.overflow = Overflow.Visible;
                generateVisualContent += OnGenerateVisualContent;
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                float w = contentRect.width;
                float h = contentRect.height;
                if (float.IsNaN(w) || float.IsNaN(h) || w < 60f || h < 60f) return;

                float t = TimeSec;
                float ov = Mathf.Clamp01(State.OverloadBlend01);
                float act = Mathf.Clamp01(State.ActivityBoost01);
                float sheath = Mathf.Clamp01(State.SheathPulse01);
                float sweep = Mathf.Clamp01(State.SpecularSweep01);
                float breath = Mathf.Clamp01(State.Breathing01);

                float cx = w * SpaceDockOverloadVfxRules.CrystalCenterNormX;
                float cy = h * SpaceDockOverloadVfxRules.CrystalCenterNormY;
                float rx = w * SpaceDockOverloadVfxRules.CrystalWidthNorm * 0.5f;
                float ry = h * SpaceDockOverloadVfxRules.CrystalHeightNorm * 0.5f;
                float ax = w * SpaceDockOverloadVfxRules.CrystalApexNormX;
                float ay = h * SpaceDockOverloadVfxRules.CrystalApexNormY;

                Color primaryCol = Color.Lerp(CrystalAmethystCore, CrystalOverloadCore, ov);
                Color secondaryCol = Color.Lerp(CrystalLavenderTone, CrystalOverloadMagenta, ov);
                Color goldCol = Color.Lerp(CrystalPaleGoldTone, CrystalOverloadAmber, ov);
                Color specCol = Color.Lerp(CrystalWhiteViolet, CrystalWhiteWarm, ov);

                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;

                // 1. Ondas de ressonancia em forma de losango irradiando a partir do nucleo do cristal.
                float waveSpeed = Mathf.Lerp(0.32f, 0.95f, Mathf.Max(ov, act * 0.55f));
                for (int wIdx = 0; wIdx < 2; wIdx++)
                {
                    float phase = Mathf.Repeat(t * waveSpeed + wIdx * 0.5f, 1f);
                    float expand = Mathf.Lerp(0.96f, 2.35f + ov * 0.45f, phase);
                    float fade = Mathf.Sin(phase * Mathf.PI) * (1f - phase * 0.45f);
                    float waveAlpha = fade * Mathf.Lerp(0.24f, 0.52f, Mathf.Max(ov, act * 0.65f));
                    if (waveAlpha <= 0.01f) continue;

                    FillDiamondPoints(_wavePts, cx, cy, rx * expand, ry * expand);
                    StrokeClosedPoly(p, _wavePts, Mathf.Lerp(3.2f, 1.0f, phase), WithAlpha(primaryCol, waveAlpha * 0.55f));
                    StrokeClosedPoly(p, _wavePts, Mathf.Lerp(1.5f, 0.65f, phase), WithAlpha(secondaryCol, waveAlpha * 0.85f));
                }

                // 2. Contorno luminoso de alta precisao abracando as facetas do cristal lapidado.
                float rimExpand = Mathf.Lerp(0.94f, 1.05f, breath * 0.6f + sheath * 0.4f);
                FillDiamondPoints(_diamondPts, cx, cy, rx * rimExpand, ry * rimExpand);
                float contourAlpha = Mathf.Clamp01(0.42f + sheath * 0.34f + act * 0.16f + ov * 0.24f);
                StrokeClosedPoly(p, _diamondPts, 4.6f, WithAlpha(primaryCol, contourAlpha * 0.28f));
                StrokeClosedPoly(p, _diamondPts, 2.1f, WithAlpha(secondaryCol, contourAlpha * 0.56f));
                StrokeClosedPoly(p, _diamondPts, 1.05f, WithAlpha(specCol, contourAlpha * 0.88f));

                // Arestas internas de refracao ligando o nucleo da estrela as 4 pontas do cristal.
                var apexPt = new Vector2(ax, ay);
                float facetAlpha = Mathf.Clamp01(0.18f + sheath * 0.24f + ov * 0.22f);
                p.lineWidth = 0.9f;
                p.strokeColor = WithAlpha(specCol, facetAlpha);
                for (int i = 0; i < 4; i++)
                {
                    p.BeginPath();
                    p.MoveTo(apexPt);
                    p.LineTo(_diamondPts[i]);
                    p.Stroke();
                }

                // 3. Varredura diagonal prismatica recortada exatamente ao poligono do losango.
                DrawDiamondSheenSweep(p, cx, cy, rx * 0.98f, ry * 0.98f, sweep, secondaryCol, specCol, 0.26f + act * 0.16f + ov * 0.22f);

                // 4. Micro-cintilacao estelar de 4 pontas centrada no coracao optico do cristal.
                float starScale = Mathf.Lerp(4.5f, 9.5f, sheath * 0.7f + ov * 0.3f);
                float starAlpha = Mathf.Clamp01(State.FlareAlpha * (0.34f + 0.52f * sheath + ov * 0.18f));
                DrawFourPointGlint(p, apexPt, starScale, starScale * 0.68f, t * 0.35f, WithAlpha(specCol, starAlpha), WithAlpha(goldCol, starAlpha * 0.7f));

                // 5. 8 particulas orbitais delicadas de poeira estelar ao redor da moldura dourada.
                float orbitSpeed = Mathf.Lerp(0.75f, 1.95f, Mathf.Max(ov, act * 0.5f));
                for (int m = 0; m < OrbitMoteCount; m++)
                {
                    float baseAngle = (m / (float)OrbitMoteCount) * Mathf.PI * 2f;
                    float dir = (m % 2 == 0) ? 1f : -1f;
                    float ang = baseAngle + t * orbitSpeed * dir * (0.80f + (m % 3) * 0.16f);
                    float orbitRx = rx * (1.28f + (m % 3) * 0.26f);
                    float orbitRy = ry * (1.14f + ((m + 1) % 3) * 0.20f);
                    float tilt = (m % 2 == 0) ? 0.24f : -0.20f;

                    float ox = Mathf.Cos(ang) * orbitRx;
                    float oy = Mathf.Sin(ang) * orbitRy;
                    float rxRot = ox * Mathf.Cos(tilt) - oy * Mathf.Sin(tilt);
                    float ryRot = ox * Mathf.Sin(tilt) + oy * Mathf.Cos(tilt);
                    var pos = new Vector2(cx + rxRot, cy + ryRot);

                    float depth01 = 0.5f + 0.5f * Mathf.Sin(ang);
                    float flicker = 0.65f + 0.35f * Mathf.Sin(t * 5.2f + m * 1.9f);
                    float moteAlpha = Mathf.Clamp01((0.28f + 0.56f * depth01) * flicker * (0.78f + ov * 0.28f + act * 0.18f));
                    float coreR = Mathf.Lerp(1.05f, 2.05f, depth01) * (1f + ov * 0.18f);

                    Color moteCol = (m % 3 == 0)
                        ? goldCol
                        : ((m % 3 == 1) ? secondaryCol : primaryCol);

                    p.fillColor = WithAlpha(moteCol, moteAlpha * 0.28f);
                    p.BeginPath();
                    p.Arc(pos, coreR * 2.4f, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
                    p.ClosePath();
                    p.Fill();

                    p.fillColor = WithAlpha(Color.Lerp(moteCol, Color.white, 0.58f), moteAlpha);
                    p.BeginPath();
                    p.Arc(pos, coreR, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
                    p.ClosePath();
                    p.Fill();
                }
            }

            private static void FillDiamondPoints(Vector2[] pts, float cx, float cy, float rx, float ry)
            {
                pts[0] = new Vector2(cx, cy - ry);
                pts[1] = new Vector2(cx + rx, cy);
                pts[2] = new Vector2(cx, cy + ry);
                pts[3] = new Vector2(cx - rx, cy);
            }

            private static void DrawDiamondSheenSweep(
                Painter2D p,
                float cx,
                float cy,
                float rx,
                float ry,
                float sweep01,
                Color tint,
                Color core,
                float intensity)
            {
                // Faixa diagonal (x/rx + y/ry = c) recortada exatamente dentro do losango |x/rx| + |y/ry| <= 1.
                float c = Mathf.Lerp(-1.18f, 1.18f, sweep01);
                float halfBand = 0.20f;
                float c0 = c - halfBand;
                float c1 = c + halfBand;
                if (c1 <= -1f || c0 >= 1f) return;

                float bandVisibility = Mathf.Clamp01(1f - Mathf.Abs(c) * 0.82f) * intensity;
                if (bandVisibility <= 0.01f) return;

                DrawDiamondDiagonalBand(p, cx, cy, rx, ry, Mathf.Max(-1f, c0), Mathf.Min(1f, c1), WithAlpha(tint, bandVisibility * 0.52f));
                DrawDiamondDiagonalBand(p, cx, cy, rx, ry, Mathf.Max(-1f, c - 0.06f), Mathf.Min(1f, c + 0.06f), WithAlpha(core, bandVisibility * 0.90f));
            }

            private static void DrawDiamondDiagonalBand(
                Painter2D p,
                float cx,
                float cy,
                float rx,
                float ry,
                float uLow,
                float uHigh,
                Color color)
            {
                if (color.a <= 0.004f || uHigh <= uLow) return;

                // Para cada linha diagonal x/rx + y/ry = k no primeiro/terceiro octante, extremos ficam em +- (1+k)/2.
                GetDiamondDiagonalEndpoints(uLow, out Vector2 a0, out Vector2 b0);
                GetDiamondDiagonalEndpoints(uHigh, out Vector2 a1, out Vector2 b1);

                p.fillColor = color;
                p.BeginPath();
                p.MoveTo(new Vector2(cx + a0.x * rx, cy + a0.y * ry));
                p.LineTo(new Vector2(cx + b0.x * rx, cy + b0.y * ry));
                p.LineTo(new Vector2(cx + b1.x * rx, cy + b1.y * ry));
                p.LineTo(new Vector2(cx + a1.x * rx, cy + a1.y * ry));
                p.ClosePath();
                p.Fill();
            }

            private static void GetDiamondDiagonalEndpoints(float k, out Vector2 pMinX, out Vector2 pMaxX)
            {
                // Intersecao exata da reta X + Y = k (-1 <= k <= 1) com o losango |X| + |Y| = 1.
                float kc = Mathf.Clamp(k, -1f, 1f);
                pMinX = new Vector2((kc - 1f) * 0.5f, (1f + kc) * 0.5f);
                pMaxX = new Vector2((1f + kc) * 0.5f, (kc - 1f) * 0.5f);
            }
        }

        private sealed class SlotOverloadShroudElement : VisualElement
        {
            private readonly Vector2[] _outerVerts = new Vector2[8];
            private readonly Vector2[] _innerVerts = new Vector2[8];
            private bool _geometryReady;

            public bool IsOverloaded;
            public float ShroudAlpha;
            public float Pulse01;

            public SlotOverloadShroudElement(MothershipSkillId id)
            {
                name = "SpaceSkillOverloadShroud_" + id;
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0f;
                style.right = 0f;
                style.top = 0f;
                style.bottom = 0f;
                style.display = DisplayStyle.None;
                generateVisualContent += OnGenerateVisualContent;
            }

            private void EnsureGeometry()
            {
                if (_geometryReady) return;
                _geometryReady = true;

                float cx = SlotOctWidthPx * 0.5f;
                float cy = SlotOctHeightPx * 0.5f;
                PopulateOctagonVertices(_outerVerts, cx, cy, SlotShroudRadiusX, SlotShroudRadiusY);
                PopulateOctagonVertices(_innerVerts, cx, cy, SlotShroudRadiusX - 4.8f, SlotShroudRadiusY - 4.8f);
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                if (!IsOverloaded || ShroudAlpha <= 0.004f) return;
                EnsureGeometry();

                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;

                // Sombra octogonal real de 8 lados (zero retangulo horizontal atravessando os chanfros).
                p.fillColor = WithAlpha(ShroudObsidianCrimson, Mathf.Clamp01(ShroudAlpha * 0.92f));
                BuildClosedPolyPath(p, _outerVerts);
                p.Fill();

                // Vinheta termica sutil nas arestas internas da gema.
                float rimAlpha = Mathf.Clamp01(0.24f + 0.16f * Pulse01);
                StrokeClosedPoly(p, _outerVerts, 5.2f, WithAlpha(ShroudInnerGlowCrimson, rimAlpha * 0.45f));
                StrokeClosedPoly(p, _innerVerts, 1.4f, WithAlpha(ShroudInnerGlowCrimson, rimAlpha * 0.72f));

                // Disco escuro suave exatamente atras da porcentagem central ("16%") para contraste AAA.
                var center = new Vector2(SlotOctWidthPx * 0.5f, SlotOctHeightPx * 0.5f);
                FillDisc(p, center, 21.5f, WithAlpha(ShroudBackdropDisc, 0.28f));
                FillDisc(p, center, 17.0f, WithAlpha(ShroudBackdropDisc, 0.44f));
                FillDisc(p, center, 12.8f, WithAlpha(ShroudBackdropDisc, 0.52f));
            }
        }

        private sealed class OctagonOverloadVfxElement : VisualElement
        {
            private const int EmberCount = 6;
            private const int PlasmaBoltCount = 3;

            private readonly Vector2[] _bezelVerts = new Vector2[8];
            private readonly Vector2[] _sweepPath = new Vector2[10];
            private readonly float[] _segCumLen = new float[10];
            private readonly Vector2[] _flashVerts = new Vector2[8];
            private readonly Vector2[] _boltVerts = new Vector2[5];
            private float _totalPerimeter;
            private bool _geometryReady;

            public SpaceDockOverloadVfxRules.SlotOverloadVfxState State;
            public float TimeSec;
            public bool IsChargeWeapon;
            public Color SignatureTone;

            public OctagonOverloadVfxElement(MothershipSkillId id, Color signatureTone)
            {
                name = "SpaceSkillOverloadOctagon_" + id;
                SignatureTone = signatureTone;
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = -SlotOuterBleedPx;
                style.right = -SlotOuterBleedPx;
                style.top = -SlotOuterBleedPx;
                style.bottom = -SlotOuterBleedPx;
                style.overflow = Overflow.Visible;
                style.display = DisplayStyle.None;
                generateVisualContent += OnGenerateVisualContent;
            }

            private void EnsureGeometry()
            {
                if (_geometryReady) return;
                _geometryReady = true;

                float cx = SlotOctWidthPx * 0.5f + SlotOuterBleedPx;
                float cy = SlotOctHeightPx * 0.5f + SlotOuterBleedPx;
                PopulateOctagonVertices(_bezelVerts, cx, cy, SlotBezelRadiusX, SlotBezelRadiusY);

                // Inicia o sweep horario exatamente no meio do topo reto (12 horas) do octogono.
                Vector2 topMid = (_bezelVerts[0] + _bezelVerts[1]) * 0.5f;
                _sweepPath[0] = topMid;
                for (int i = 0; i < 7; i++)
                    _sweepPath[i + 1] = _bezelVerts[i + 1];
                _sweepPath[8] = _bezelVerts[0];
                _sweepPath[9] = topMid;

                _segCumLen[0] = 0f;
                for (int i = 1; i < _sweepPath.Length; i++)
                    _segCumLen[i] = _segCumLen[i - 1] + Vector2.Distance(_sweepPath[i - 1], _sweepPath[i]);
                _totalPerimeter = Mathf.Max(1f, _segCumLen[_sweepPath.Length - 1]);
            }

            private void OnGenerateVisualContent(MeshGenerationContext ctx)
            {
                bool showOverload = State.IsOverloaded;
                bool showFlash = State.CoolReadyFlash01 > FlashVisibleThreshold;
                bool showPartialCharge = !showOverload && IsChargeWeapon && State.Charge01 < ChargeFullEpsilon;
                if (!showOverload && !showFlash && !showPartialCharge) return;

                EnsureGeometry();
                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;

                float cx = SlotOctWidthPx * 0.5f + SlotOuterBleedPx;
                float cy = SlotOctHeightPx * 0.5f + SlotOuterBleedPx;

                if (showOverload)
                {
                    DrawOverloadOctagonEffects(p, cx, cy);
                }
                else if (showPartialCharge)
                {
                    DrawSubtlePartialChargeArc(p);
                }

                if (showFlash)
                {
                    DrawCoolReadyBurst(p, cx, cy, Mathf.Clamp01(State.CoolReadyFlash01));
                }
            }

            private void DrawOverloadOctagonEffects(Painter2D p, float cx, float cy)
            {
                float progress01 = Mathf.Clamp01(State.Charge01);
                float pulse01 = Mathf.Clamp01(State.OverloadPulse01);
                float arcIntensity = Mathf.Clamp01(State.ArcIntensity01);
                var rimCol = new Color(State.RimR, State.RimG, State.RimB, 1f);
                var glowCol = Color.Lerp(EmberDeepColor, rimCol, 0.55f);
                var coreCol = Color.Lerp(rimCol, Color.white, 0.42f);

                // Trilha escura octogonal contornando exatamente a moldura dourada do slot.
                StrokeClosedPoly(p, _bezelVerts, 4.8f, WithAlpha(SweepTrackDark, 0.78f));
                StrokeClosedPoly(p, _bezelVerts, 1.2f, WithAlpha(SweepTrackHairline, 0.65f));
                StrokeClosedPoly(p, _bezelVerts, 1.8f, WithAlpha(SweepUnfilledEmber, 0.16f + 0.14f * pulse01));

                // Sweep horario 360 graus (0% -> 100%) ao longo das 8 arestas chanfradas.
                float distEnd = progress01 * _totalPerimeter;
                Vector2 tipPos = _sweepPath[0];
                if (progress01 > 0.004f)
                {
                    StrokeSweepSubpath(p, distEnd, 9.2f, WithAlpha(glowCol, 0.17f + 0.08f * pulse01), out tipPos);
                    StrokeSweepSubpath(p, distEnd, 5.0f, WithAlpha(rimCol, 0.44f + 0.16f * pulse01), out tipPos);
                    StrokeSweepSubpath(p, distEnd, 2.35f, WithAlpha(coreCol, 0.98f), out tipPos);
                }

                // Centelha quente branco-ambar na ponta condutora da recarga.
                float sparkPulse = 0.86f + 0.14f * Mathf.Sin(TimeSec * 19f);
                FillDisc(p, tipPos, 6.2f * sparkPulse, WithAlpha(EmberDeepColor, 0.28f));
                FillDisc(p, tipPos, 3.6f * sparkPulse, WithAlpha(EmberHotColor, 0.72f));
                FillDisc(p, tipPos, 1.9f, WithAlpha(Color.white, 0.98f));
                DrawFourPointGlint(p, tipPos, 6.4f * sparkPulse, 4.2f * sparkPulse, TimeSec * 1.4f, WithAlpha(Color.white, 0.88f), WithAlpha(EmberHotColor, 0.65f));

                // Arcos eletricos crepitantes nas bordas (intensos perto de 0%, suavizam perto de 100%).
                if (arcIntensity > 0.04f)
                {
                    int timeBucket = Mathf.FloorToInt(TimeSec * 14f);
                    for (int b = 0; b < PlasmaBoltCount; b++)
                    {
                        float hash = Hash01(timeBucket * 17 + b * 53 + 11);
                        if (hash < 0.26f) continue;

                        int segIdx = Mathf.FloorToInt(Hash01(timeBucket * 31 + b * 19) * 8f) & 7;
                        Vector2 v0 = _bezelVerts[segIdx];
                        Vector2 v1 = _bezelVerts[(segIdx + 1) & 7];
                        Vector2 segDir = v1 - v0;
                        float segLen = segDir.magnitude;
                        if (segLen < 1f) continue;

                        Vector2 norm = new Vector2(segDir.y / segLen, -segDir.x / segLen);
                        _boltVerts[0] = v0;
                        _boltVerts[4] = v1;
                        for (int k = 1; k < 4; k++)
                        {
                            float frac = k * 0.25f;
                            float jitter = (Hash01(timeBucket * 43 + b * 29 + k * 13) - 0.5f) * 7.8f * arcIntensity;
                            _boltVerts[k] = Vector2.Lerp(v0, v1, frac) + norm * jitter;
                        }

                        float bAlpha = arcIntensity * (0.48f + 0.42f * hash);
                        StrokeOpenPoly(p, _boltVerts, 3.2f, WithAlpha(ArcPlasmaGlow, bAlpha * 0.44f));
                        StrokeOpenPoly(p, _boltVerts, 1.05f, WithAlpha(ArcPlasmaCore, bAlpha * 0.94f));
                    }
                }

                // 6 brasas ascendentes delicadas dentro e ao redor do octogono.
                for (int e = 0; e < EmberCount; e++)
                {
                    float seed = e * 0.173f;
                    float life = Mathf.Repeat(TimeSec * (0.52f + (e % 3) * 0.14f) + seed, 1f);
                    float driftX = Mathf.Sin(TimeSec * 3.1f + e * 2.2f) * 4.5f;
                    float xStart = (Hash01(e * 37 + 5) - 0.5f) * 46f;
                    float yPos = cy + 28f - life * 66f;
                    var emberPos = new Vector2(cx + xStart + driftX, yPos);

                    float fade = Mathf.Sin(life * Mathf.PI);
                    float emberAlpha = fade * (0.52f + 0.34f * arcIntensity);
                    float r = Mathf.Lerp(1.65f, 0.75f, life);
                    Color emberCol = Color.Lerp(EmberHotColor, EmberDeepColor, life);

                    FillDisc(p, emberPos, r * 2.3f, WithAlpha(emberCol, emberAlpha * 0.28f));
                    FillDisc(p, emberPos, r, WithAlpha(Color.Lerp(emberCol, Color.white, 0.55f), emberAlpha));
                }
            }

            private void DrawSubtlePartialChargeArc(Painter2D p)
            {
                float progress01 = Mathf.Clamp01(State.Charge01);
                if (progress01 <= 0.004f) return;

                Color tone = SignatureTone;
                Color core = Color.Lerp(tone, Color.white, 0.35f);
                StrokeClosedPoly(p, _bezelVerts, 2.4f, WithAlpha(SweepTrackDark, 0.34f));

                float distEnd = progress01 * _totalPerimeter;
                StrokeSweepSubpath(p, distEnd, 4.4f, WithAlpha(tone, 0.18f), out Vector2 tipPos);
                StrokeSweepSubpath(p, distEnd, 1.65f, WithAlpha(core, 0.88f), out tipPos);

                FillDisc(p, tipPos, 3.6f, WithAlpha(tone, 0.26f));
                FillDisc(p, tipPos, 1.65f, WithAlpha(Color.white, 0.94f));
            }

            private void DrawCoolReadyBurst(Painter2D p, float cx, float cy, float flash01)
            {
                float progress = 1f - flash01;
                float expand = progress * 11.5f;
                PopulateOctagonVertices(_flashVerts, cx, cy, SlotBezelRadiusX + expand, SlotBezelRadiusY + expand);

                StrokeClosedPoly(p, _flashVerts, 6.2f * flash01 + 1.4f, WithAlpha(CoolReadyCyan, flash01 * 0.42f));
                StrokeClosedPoly(p, _flashVerts, 2.3f * flash01 + 0.8f, WithAlpha(CoolReadyGold, flash01 * 0.92f));
            }

            private void StrokeSweepSubpath(Painter2D p, float targetDist, float width, Color color, out Vector2 tipPos)
            {
                tipPos = _sweepPath[0];
                if (color.a <= 0.004f || targetDist <= 0.1f) return;

                p.lineWidth = width;
                p.strokeColor = color;
                p.BeginPath();
                p.MoveTo(_sweepPath[0]);

                for (int i = 1; i < _sweepPath.Length; i++)
                {
                    float prevCum = _segCumLen[i - 1];
                    float nextCum = _segCumLen[i];
                    if (targetDist >= nextCum)
                    {
                        p.LineTo(_sweepPath[i]);
                        tipPos = _sweepPath[i];
                    }
                    else
                    {
                        float segLen = Mathf.Max(0.0001f, nextCum - prevCum);
                        float frac = Mathf.Clamp01((targetDist - prevCum) / segLen);
                        tipPos = Vector2.Lerp(_sweepPath[i - 1], _sweepPath[i], frac);
                        p.LineTo(tipPos);
                        break;
                    }
                }

                p.Stroke();
            }
        }

        private static void PopulateOctagonVertices(Vector2[] dest, float cx, float cy, float rx, float ry)
        {
            var pts = SpaceDockOverloadVfxRules.GetOctagonVertices(
                cx,
                cy,
                rx,
                ry,
                SpaceDockOverloadVfxRules.OctagonChamferRatio);
            int count = Mathf.Min(dest.Length, pts.Length);
            for (int i = 0; i < count; i++)
                dest[i] = new Vector2(pts[i].X, pts[i].Y);
        }

        private static void BuildClosedPolyPath(Painter2D p, Vector2[] pts)
        {
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++)
                p.LineTo(pts[i]);
            p.ClosePath();
        }

        private static void StrokeClosedPoly(Painter2D p, Vector2[] pts, float width, Color color)
        {
            if (color.a <= 0.004f) return;
            p.lineWidth = width;
            p.strokeColor = color;
            BuildClosedPolyPath(p, pts);
            p.Stroke();
        }

        private static void StrokeOpenPoly(Painter2D p, Vector2[] pts, float width, Color color)
        {
            if (color.a <= 0.004f) return;
            p.lineWidth = width;
            p.strokeColor = color;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++)
                p.LineTo(pts[i]);
            p.Stroke();
        }

        private static void FillDisc(Painter2D p, Vector2 center, float radius, Color color)
        {
            if (color.a <= 0.004f || radius <= 0.05f) return;
            p.fillColor = color;
            p.BeginPath();
            p.Arc(center, radius, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
            p.ClosePath();
            p.Fill();
        }

        private static void DrawFourPointGlint(
            Painter2D p,
            Vector2 center,
            float primaryLen,
            float diagLen,
            float rotRad,
            Color coreColor,
            Color haloColor)
        {
            if (coreColor.a <= 0.008f) return;

            for (int i = 0; i < 4; i++)
            {
                bool isMain = (i & 1) == 0;
                float a = rotRad + i * (Mathf.PI * 0.25f);
                float len = isMain ? primaryLen : diagLen;
                var dir = new Vector2(Mathf.Cos(a) * len, Mathf.Sin(a) * len);

                p.lineWidth = isMain ? 2.4f : 1.5f;
                p.strokeColor = haloColor;
                p.BeginPath();
                p.MoveTo(center - dir);
                p.LineTo(center + dir);
                p.Stroke();

                p.lineWidth = isMain ? 1.0f : 0.7f;
                p.strokeColor = coreColor;
                p.BeginPath();
                p.MoveTo(center - dir * 0.78f);
                p.LineTo(center + dir * 0.78f);
                p.Stroke();
            }
        }

        private static float Hash01(int seed)
        {
            unchecked
            {
                int n = (seed << 13) ^ seed;
                int m = (n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff;
                return m / 2147483647f;
            }
        }

        private static Color WithAlpha(Color col, float alpha)
        {
            col.a = Mathf.Clamp01(alpha);
            return col;
        }
    }
}
