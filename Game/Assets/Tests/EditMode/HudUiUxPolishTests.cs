using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Lógica pura do polimento de HUD (feat/uiux-hud): barra com perda atrasada, cooldown radial e afins.</summary>
    public class HudUiUxPolishTests
    {
        private static void Run(DelayedVitalBarModel bar, float seconds, float dt = 1f / 60f)
        {
            for (float t = 0f; t < seconds; t += dt) bar.Step(dt);
        }

        [Test]
        public void DelayedBar_Loss_GhostHoldsThenDrainsToFront()
        {
            var bar = new DelayedVitalBarModel(1f);
            bar.SetTarget(0.6f);

            Run(bar, 0.30f); // dentro da espera (0,45 s)
            Assert.AreEqual(1f, bar.Ghost, 0.0001f, "Rastro deve ficar parado durante a espera.");
            Assert.Less(bar.Front, 0.62f, "Barra principal deve chegar perto do valor real rápido.");

            Run(bar, 2.0f);
            Assert.AreEqual(0.6f, bar.Front, 0.001f);
            Assert.AreEqual(0.6f, bar.Ghost, 0.001f, "Rastro deve escorrer até a barra principal.");
            Assert.IsFalse(bar.IsAnimating);
        }

        [Test]
        public void DelayedBar_ConsecutiveHits_RestartHold_AndGhostKeepsHighestPoint()
        {
            var bar = new DelayedVitalBarModel(1f);
            bar.SetTarget(0.8f);
            Run(bar, 0.30f);
            bar.SetTarget(0.5f); // 2º golpe ainda na espera
            Run(bar, 0.30f);     // 0,60 s desde o 1º golpe, mas só 0,30 s desde o 2º
            Assert.AreEqual(1f, bar.Ghost, 0.0001f, "Golpes seguidos somam o rastro e reiniciam a espera.");
        }

        [Test]
        public void DelayedBar_GhostNeverBelowFront_AndValuesClamped()
        {
            var bar = new DelayedVitalBarModel(1f);
            bar.SetTarget(-3f);
            Assert.AreEqual(0f, bar.Target, 0.0001f);
            for (int i = 0; i < 240; i++)
            {
                bar.Step(1f / 60f);
                Assert.GreaterOrEqual(bar.Ghost + 0.00001f, bar.Front);
            }
            bar.SetTarget(float.NaN);
            Assert.AreEqual(0f, bar.Target, 0.0001f);
            bar.SetTarget(7f);
            Assert.AreEqual(1f, bar.Target, 0.0001f);
        }

        [Test]
        public void DelayedBar_Heal_ShowsPreviewThenFrontFills()
        {
            var bar = new DelayedVitalBarModel(0.3f);
            bar.SetTarget(0.9f);
            bar.Step(1f / 60f);
            Assert.AreEqual(0.9f, bar.Ghost, 0.0001f, "Na cura o rastro marca o novo valor (prévia).");
            Assert.IsTrue(bar.HealPreviewActive);
            Assert.Less(bar.Front, 0.9f);
            Run(bar, 1.5f);
            Assert.AreEqual(0.9f, bar.Front, 0.001f);
            Assert.IsFalse(bar.HealPreviewActive);
        }

        [Test]
        public void DelayedBar_CheapMode_FrontSnaps_GhostStillDelayed()
        {
            var bar = new DelayedVitalBarModel(1f) { Cheap = true };
            bar.SetTarget(0.4f);
            bar.Step(1f / 30f);
            Assert.AreEqual(0.4f, bar.Front, 0.0001f, "Modo leve: principal salta direto.");
            Assert.AreEqual(1f, bar.Ghost, 0.0001f, "Modo leve mantém o rastro atrasado (custo de 1 fillAmount).");
        }

        [Test]
        public void DelayedBar_Snap_ResetsEverything_AndZeroOrNegativeDtIsIgnored()
        {
            var bar = new DelayedVitalBarModel(1f);
            bar.SetTarget(0.2f);
            bar.Step(0f);
            bar.Step(-1f);
            Assert.AreEqual(1f, bar.Front, 0.0001f);
            bar.Snap(0.5f);
            Assert.AreEqual(0.5f, bar.Front, 0.0001f);
            Assert.AreEqual(0.5f, bar.Ghost, 0.0001f);
            Assert.AreEqual(0f, bar.HoldRemaining, 0.0001f);
        }

        [Test]
        public void Cooldown_FillIsRemainingFraction_AndFlashesOnceWhenReady()
        {
            var cd = new SkillCooldownRadialModel();
            cd.Update(6f, 8f, 0.016f, cheap: false);
            Assert.IsTrue(cd.IsOnCooldown);
            Assert.AreEqual(0.75f, cd.Fill, 0.0001f);
            Assert.AreEqual(0f, cd.ReadyFlash, 0.0001f);

            cd.Update(0f, 8f, 0.016f, cheap: false); // acabou a recarga
            Assert.IsFalse(cd.IsOnCooldown);
            Assert.AreEqual(0f, cd.Fill, 0.0001f);
            Assert.Greater(cd.ReadyFlash, 0.9f, "Deve piscar no quadro em que fica pronto.");

            for (int i = 0; i < 60; i++) cd.Update(0f, 8f, 0.016f, cheap: false);
            Assert.AreEqual(0f, cd.ReadyFlash, 0.0001f, "O brilho apaga sozinho e não repete.");
        }

        [Test]
        public void Cooldown_NoFlash_InCheapMode_OnLockedSlot_OrAfterReset()
        {
            var cheap = new SkillCooldownRadialModel();
            cheap.Update(3f, 5f, 0.033f, cheap: true);
            cheap.Update(0f, 5f, 0.033f, cheap: true);
            Assert.AreEqual(0f, cheap.ReadyFlash, 0.0001f);

            var locked = new SkillCooldownRadialModel();
            locked.Update(3f, 5f, 0.016f, cheap: false, available: false);
            Assert.IsFalse(locked.IsOnCooldown);
            Assert.AreEqual(0f, locked.Fill, 0.0001f);

            var swapped = new SkillCooldownRadialModel();
            swapped.Update(3f, 5f, 0.016f, cheap: false);
            swapped.Reset(); // troca de classe
            swapped.Update(0f, 5f, 0.016f, cheap: false);
            Assert.AreEqual(0f, swapped.ReadyFlash, 0.0001f);
        }

        [Test]
        public void Cooldown_ThresholdMatchesSlotData_AndFormatting()
        {
            var cd = new SkillCooldownRadialModel();
            cd.Update(0.04f, 5f, 0.016f, cheap: false);
            var data = new ClassSkillBarSlotData { HasSkill = true, CooldownTotalSeconds = 5f, CooldownRemainingSeconds = 0.04f };
            Assert.AreEqual(data.IsOnCooldown, cd.IsOnCooldown, "Mesmo limiar do ClassSkillBarSlotData.IsOnCooldown.");

            Assert.AreEqual("12s", SkillCooldownRadialModel.FormatRemaining(11.2f));
            Assert.AreEqual("", SkillCooldownRadialModel.FormatRemaining(0f));
            string small = SkillCooldownRadialModel.FormatRemaining(3.4f);
            Assert.IsTrue(small.StartsWith("3") && small.EndsWith("s") && small.Length == 4, small);
        }

        [Test]
        public void Tooltip_ShowsNameCostsRulesAndState()
        {
            var d = new ClassSkillBarSlotData
            {
                HasSkill = true, DisplayName = "Corte Soberano", ShortLabel = "Corte",
                MpCost = 12, CooldownTotalSeconds = 8f, RangeMax = 3, Element = ElementType.Fire,
                IsAreaOfEffect = true, IsUnlocked = false, RequiredLevel = 7
            };
            Assert.AreEqual("Corte Soberano", SkillTooltipFormatter.Title(d));
            string meta = SkillTooltipFormatter.MetaLine(d);
            StringAssert.Contains("12 MP", meta);
            StringAssert.Contains("Recarga 8s", meta);
            StringAssert.Contains("Alcance 3", meta);
            StringAssert.Contains("Fogo", meta);
            StringAssert.Contains("Área", meta);
            Assert.AreEqual("Libera no Nv.7", SkillTooltipFormatter.StateLine(d));

            d.IsUnlocked = true;
            Assert.AreEqual("", SkillTooltipFormatter.StateLine(d));
            var empty = new ClassSkillBarSlotData { HasSkill = false };
            Assert.AreEqual("", SkillTooltipFormatter.Title(empty));
            Assert.AreEqual("", SkillTooltipFormatter.MetaLine(empty));
        }

        [Test]
        public void DamagePopupStyle_ClassifiesByType_AndKeepsLegacyNormalValues()
        {
            Assert.AreEqual(DamagePopupCategory.Normal, DamagePopupStyleCatalog.Classify(DamagePopupKind.Fire, false, false));
            Assert.AreEqual(DamagePopupCategory.Critical, DamagePopupStyleCatalog.Classify(DamagePopupKind.Fire, true, false));
            Assert.AreEqual(DamagePopupCategory.Critical, DamagePopupStyleCatalog.Classify(DamagePopupKind.Physical, false, true));
            Assert.AreEqual(DamagePopupCategory.Heal, DamagePopupStyleCatalog.Classify(DamagePopupKind.Heal, true, false));
            Assert.AreEqual(DamagePopupCategory.Status, DamagePopupStyleCatalog.Classify(DamagePopupKind.Status, false, false));
            Assert.AreEqual(DamagePopupCategory.Defensive, DamagePopupStyleCatalog.Classify(DamagePopupKind.Dodge, true, false));

            var normal = DamagePopupStyleCatalog.Resolve(DamagePopupKind.Physical, false, false, cheap: false);
            Assert.AreEqual(1.05f, normal.Scale, 0.0001f);
            Assert.AreEqual(1.68f, normal.RiseSpeed, 0.0001f);
            Assert.AreEqual(1.24f, normal.PopPeak, 0.0001f);
            Assert.AreEqual(8, normal.OutlineLayers);

            var crit = DamagePopupStyleCatalog.Resolve(DamagePopupKind.Physical, true, false, cheap: false);
            var heal = DamagePopupStyleCatalog.Resolve(DamagePopupKind.Heal, false, false, cheap: false);
            var status = DamagePopupStyleCatalog.Resolve(DamagePopupKind.Status, false, false, cheap: false);
            Assert.Greater(crit.Scale, normal.Scale);
            Assert.Greater(crit.PopPeak, normal.PopPeak);
            Assert.Greater(crit.ShakeAmplitude, 0f);
            Assert.Less(heal.RiseSpeed, normal.RiseSpeed, "Cura sobe mais devagar.");
            Assert.Less(status.Scale, normal.Scale, "Status é texto menor.");
        }

        [Test]
        public void DamagePopupStyle_CheapMode_HalvesOutlines_AndRemovesShake()
        {
            var crit = DamagePopupStyleCatalog.Resolve(DamagePopupKind.Ice, true, false, cheap: true);
            Assert.AreEqual(4, crit.OutlineLayers);
            Assert.AreEqual(0f, crit.ShakeAmplitude, 0.0001f);
        }

        [Test]
        public void DamagePopup_Critical_KeepsSameHueBrighter_PhysicalStaysWhite()
        {
            var crit = FloatingDamageNumberSystem.Spawn(Vector3.zero, 99, DamagePopupKind.Physical, isCritical: true);
            var norm = FloatingDamageNumberSystem.Spawn(Vector3.zero, 99, DamagePopupKind.Physical);
            var fireCrit = FloatingDamageNumberSystem.Spawn(Vector3.zero, 99, DamagePopupKind.Fire, isCritical: true);
            Color fireBase = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Fire);
            try
            {
                Assert.AreEqual(DamagePopupCategory.Critical, crit.Category);
                Assert.AreEqual(FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Physical), crit.MainColor, "Crítico físico permanece branco.");
                Assert.AreEqual(FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Physical), norm.MainColor);
                Assert.AreEqual("99!", crit.DisplayedText);
                Assert.Greater(fireCrit.MainColor.g, fireBase.g, "Crítico elemental clareia o mesmo matiz.");
                Assert.Greater(fireCrit.MainColor.b, fireBase.b);
                Color.RGBToHSV(fireBase, out float h0, out _, out _);
                Color.RGBToHSV(fireCrit.MainColor, out float h1, out _, out _);
                float hueDelta = Mathf.Abs(h0 - h1);
                hueDelta = Mathf.Min(hueDelta, 1f - hueDelta);
                Assert.Less(hueDelta, 0.04f, "Crítico não pode trocar o matiz do elemento (ex.: puxar para ouro).");
            }
            finally
            {
                Object.DestroyImmediate(crit.gameObject);
                Object.DestroyImmediate(norm.gameObject);
                Object.DestroyImmediate(fireCrit.gameObject);
            }
        }

        [Test]
        public void PanelOpenTransition_OnlyInPlay_OutsideLowSpec_AndFromHidden()
        {
            Assert.IsTrue(PanelTransitionAnimator.ShouldAnimate(isPlaying: true, lowSpec: false, wasHidden: true));
            Assert.IsFalse(PanelTransitionAnimator.ShouldAnimate(isPlaying: false, lowSpec: false, wasHidden: true), "EditMode: instantâneo.");
            Assert.IsFalse(PanelTransitionAnimator.ShouldAnimate(isPlaying: true, lowSpec: true, wasHidden: true), "Modo leve: instantâneo.");
            Assert.IsFalse(PanelTransitionAnimator.ShouldAnimate(isPlaying: true, lowSpec: false, wasHidden: false), "Já aberto: não pisca.");
        }

        [Test]
        public void SwordCursor_FallsBackToArrowUntilFlowArtExists_AndHotspotMath()
        {
            var tex = GameCursorTheme.LoadSoftwareCursorTexture();
            Assert.IsNotNull(tex, "Deve achar a espada ou, sem ela, a seta icon_cursor_arrow que já existe.");
            if (!GameCursorTheme.HasSwordArt)
                Assert.AreEqual(GameCursorTheme.ArrowSoftwarePivot, GameCursorTheme.SoftwarePivotFor(tex));

            Assert.AreEqual("Textures/UI/panels/icon_cursor_sword", GameCursorTheme.SwordCursorPath);
            Assert.IsFalse(GameCursorTheme.SwordCursorPath.EndsWith(".png"));

            Assert.AreEqual(new Vector2(4f, 4f), GameCursorTheme.SwordHotspot);
            Assert.AreEqual(new Vector2(4f, 4f), GameCursorTheme.HotspotPixels(128, 128, GameCursorTheme.SwordTipUv));

            Assert.AreEqual(new Vector2(0f, 0f), GameCursorTheme.HotspotPixels(64, 64, Vector2.zero));
            Assert.AreEqual(new Vector2(63f, 63f), GameCursorTheme.HotspotPixels(64, 64, Vector2.one));
            Assert.AreEqual(new Vector2(0f, 0f), GameCursorTheme.HotspotPixels(64, 64, new Vector2(-1f, -5f)));
        }

        [Test]
        public void ClickableModals_RequireUnlockedSystemCursor_AndRestorePreviousState()
        {
            GameCursorTheme.ResetUiPointerForTests();
            try
            {
                Assert.IsTrue(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.TreasureChestLootModal));
                Assert.IsTrue(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.SplitCharacterModal));
                Assert.IsTrue(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.DwarfMerchantAndBlacksmith));
                Assert.IsTrue(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.Settings));
                Assert.IsTrue(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.StoryDialogue));
                Assert.IsTrue(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.BestiaryCodex));
                Assert.IsTrue(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.Login));
                Assert.IsFalse(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.None));
                Assert.IsFalse(UIThemeAndPanelManager.RequiresClickCursor(ExclusivePanelId.FFXICombatHUD));

                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
                // Em batch/headless o SO pode recusar o Locked: o contrato é restaurar o estado que de fato existia.
                bool visibleBefore = Cursor.visible;
                CursorLockMode lockBefore = Cursor.lockState;
                GameCursorTheme.SetUiPointerRequired("treasure-chest", true);
                Assert.IsTrue(GameCursorTheme.IsUiPointerRequired);
                Assert.IsTrue(Cursor.visible, "O cursor do sistema deve aparecer no baú / modal clicável.");
                Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "O cursor deve estar destrancado para clicar.");

                GameCursorTheme.SetUiPointerRequired("settings", true);
                GameCursorTheme.SetUiPointerRequired("treasure-chest", false);
                Assert.IsTrue(GameCursorTheme.IsUiPointerRequired, "Outro modal ainda aberto mantém o cursor.");

                GameCursorTheme.SetUiPointerRequired("settings", false);
                Assert.IsFalse(GameCursorTheme.IsUiPointerRequired);
                Assert.AreEqual(visibleBefore, Cursor.visible, "Fecha o último modal: volta o estado anterior (combate esconde o cursor do SO).");
                Assert.AreEqual(lockBefore, Cursor.lockState);
            }
            finally
            {
                GameCursorTheme.ResetUiPointerForTests();
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        [Test]
        public void SkillTooltip_HasOpaqueModalBackdrop_AndFrameArtIgnoresLayoutGroup()
        {
            var canvasGo = new GameObject("TooltipTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new PlanetDiscover.Backend.GameSession(4242);
                session.ConfigureNewGameHero("Kael", false, PlanetDiscover.Core.Story.CharacterPortraitCatalog.DefaultMalePortraitId);
                var hud = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
                hud.Initialize(canvasGo.transform, session, showSkillSlots: true);

                var dock = canvasGo.transform.Find("CompactVitalsAndClassDock");
                Assert.IsNotNull(dock);
                var tip = dock.Find("SkillTooltip") as RectTransform;
                Assert.IsNotNull(tip, "SkillTooltip deve existir no dock.");

                var bg = tip.GetComponent<UnityEngine.UI.Image>();
                Assert.IsNotNull(bg);
                Assert.GreaterOrEqual(bg.color.a, 0.90f, "Tooltip precisa de fundo modal escuro por trás do texto.");

                var frame = tip.Find("FrameArt") as RectTransform;
                Assert.IsNotNull(frame, "Tooltip precisa manter a moldura FrameArt.");
                var le = frame.GetComponent<UnityEngine.UI.LayoutElement>();
                Assert.IsNotNull(le, "FrameArt precisa de LayoutElement para não ser esmagado pelo VerticalLayoutGroup.");
                Assert.IsTrue(le.ignoreLayout, "FrameArt precisa ignorar o VerticalLayoutGroup para cobrir o modal inteiro.");

                tip.gameObject.SetActive(true);
                var title = tip.Find("Title")?.GetComponent<UnityEngine.UI.Text>();
                if (title != null) title.text = "[Espécie] Gel Ácido Simbiótico";
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(tip);

                Assert.Greater(tip.rect.height, 40f, "Tooltip deve expandir para acomodar o texto.");
                Assert.AreEqual(tip.rect.height, frame.rect.height, 0.5f, "Moldura deve cobrir 100% da altura do modal.");
                Assert.AreEqual(tip.rect.width, frame.rect.width, 0.5f, "Moldura deve cobrir 100% da largura do modal.");

                var tray = canvasGo.transform.Find("HeroStatusEffectsTray");
                var effectTip = tray != null ? tray.Find("HeroEffectTooltip") : null;
                var tipAura = effectTip != null ? effectTip.Find("TipAura") : null;
                if (tipAura != null)
                {
                    var auraLe = tipAura.GetComponent<UnityEngine.UI.LayoutElement>();
                    Assert.IsNotNull(auraLe);
                    Assert.IsTrue(auraLe.ignoreLayout, "TipAura em tooltip com VerticalLayoutGroup deve ignorar o layout.");
                }
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void GlobalCosmicChatTheme_LoadsAssets_AndStylesBothUguiAndUitkCleanly()
        {
            Assert.IsNotNull(GlobalCosmicChatTheme.LoadStyleSheet(),
                "GlobalCosmicChat.uss deve existir em Resources/UI/.");
            Assert.IsNotNull(GlobalCosmicChatTheme.BalloonFrameTexture,
                "Moldura global 9-slice dialogue_balloon_cosmic_frame.png deve existir em Resources/Textures/UI/Dialogue/.");
            Assert.IsNotNull(GlobalCosmicChatTheme.PortraitFrameTexture,
                "Moldura global de retrato dialogue_portrait_cosmic_frame.png deve existir em Resources/Textures/UI/Dialogue/.");
            Assert.IsNotNull(GlobalCosmicChatTheme.BalloonFrameSprite);
            Assert.IsNotNull(GlobalCosmicChatTheme.PortraitFrameSprite);

            // Valida UGUI decorator + retrato
            var go = new GameObject("GlobalChatUguiTest", typeof(RectTransform));
            try
            {
                var rt = (RectTransform)go.transform;
                var chrome = GlobalCosmicChatTheme.ApplyToUguiBox(rt, accent: GlobalCosmicChatTheme.HeroAccentCyan);
                Assert.IsNotNull(chrome.OuterDepthShadow);
                Assert.IsNotNull(chrome.OuterNeonHalo);
                Assert.IsNotNull(chrome.BodyBg);
                Assert.IsNotNull(chrome.CustomFrameOverlay);
                chrome.SetAccent(GlobalCosmicChatTheme.MentorAccentGold);
                chrome.TickPulse(1.25f);
                chrome.SetVisible(false);
                Assert.IsFalse(chrome.CustomFrameOverlay.enabled);

                var portrait = GlobalCosmicChatTheme.ApplyToUguiPortrait(
                    rt, "TestPortrait", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
                Assert.IsNotNull(portrait.Photo);
                Assert.IsNotNull(portrait.CustomRim);
                portrait.SetVisible(false);
                Assert.IsFalse(portrait.Container.gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }

            // Valida UI Toolkit decorator + retrato
            var root = new UnityEngine.UIElements.VisualElement();
            var box = new UnityEngine.UIElements.VisualElement();
            var uitkChrome = GlobalCosmicChatTheme.ApplyToUitkBox(box, root);
            Assert.IsNotNull(uitkChrome.VfxLayer);
            Assert.IsNotNull(uitkChrome.FrameArtOverlay);
            Assert.IsTrue(box.ClassListContains("pd-cosmic-chat-box"));
            var pHost = new UnityEngine.UIElements.VisualElement();
            GlobalCosmicChatTheme.ApplyToUitkPortrait(pHost, root);
            Assert.IsTrue(pHost.ClassListContains("pd-cosmic-chat-portrait-shell"));
            Assert.IsNotNull(pHost.Q<UnityEngine.UIElements.VisualElement>("GlobalCosmicPortraitRim"));
        }

        [Test]
        public void CompactHud_PlacesCosmicExpBar_InBottomLeftLateral_WithArtAndShader()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(CosmicExpBarView.FrameResource), "Moldura 9-slice hud_cosmic_exp_bar_frame ausente");
            Assert.IsNotNull(Resources.Load<Material>(CosmicExpBarView.MaterialResource), "Material UI/CosmicExpBar ausente");

            var canvasGo = new GameObject("TestLateralExpCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new PlanetDiscover.Backend.GameSession(4242);
                session.ConfigureNewGameHero("Aelira", true, PlanetDiscover.Core.Story.CharacterPortraitCatalog.DefaultFemalePortraitId);
                var hud = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
                hud.Initialize(canvasGo.transform, session, showSkillSlots: true);

                var dock = canvasGo.transform.Find("CompactVitalsAndClassDock");
                Assert.IsNotNull(dock);
                Assert.IsNull(dock.Find("ExpTrack"), "A barra antiga de EXP não deve ficar espremida no dock central.");

                var exp = hud.ExpBarView;
                Assert.IsNotNull(exp, "CosmicExpBarView deve ser criado na lateral esquerda inferior.");
                Assert.IsTrue(exp.IsBottomLeftLateral, "Barra de EXP deve ficar ancorada no canto inferior esquerdo.");
                Assert.IsTrue(exp.HasFrameArt, "Barra de EXP deve carregar a arte dedicada hud_cosmic_exp_bar_frame.");
                Assert.GreaterOrEqual(exp.BarHeight, 40f, "Barra de EXP deve ter altura encorpada AAA.");

                float w1920 = CosmicExpBarView.ComputeResponsiveWidth(1920f);
                Assert.Less(CosmicExpBarView.LeftMargin + w1920, 1920f * 0.5f - 260f, "Barra lateral de EXP não pode sobrepor o plinto central de skills.");

                var hero = session.PlayerSquad[0];
                int req = PlanetDiscover.Core.Combat.ExperienceSystem.XpForNextLevel(hero.Level);
                exp.SetExperience(hero.Level, 0, req, snap: true);
                Assert.AreEqual(0f, exp.DisplayedFill, 0.001f);
                exp.SetExperience(hero.Level, req / 2, req, snap: false);
                exp.Step(0.05f, cheap: false);
                Assert.Greater(exp.DisplayedFill, 0.01f);
                Assert.Less(exp.DisplayedFill, 0.49f, "EXP deve deslizar suavemente até o novo valor.");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
