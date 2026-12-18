using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Regressões AAA para:
    /// 1) Zoom-out perfeito na aba EQUIP. (fundo full-bleed >= 1.04 sem margens pretas, RT 100% transparente sem caixa fantasma).
    /// 2) Vídeo cósmico em loop contínuo na aba GRUPO (arquivo real em StreamingAssets, VideoPlayer mudo/loop/fade-in/fallback/cleanup sem leak).
    /// </summary>
    public sealed class HeroZoomAndPartyVideoStageTests
    {
        [Test]
        public void EquipStage_ZoomOutToMaximum_KeepsSanctuaryBackdropFullBleedAndTransparent3DCamera()
        {
            var holder = new GameObject("EquipZoomOutAAATestHost");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var inv = new InventorySystem(180f);
                var heroStage = holder.AddComponent<Hero3DInspectionStage>();
                heroStage.EnsureBuilt();

                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, heroStage: heroStage, inventory: inv);
                modal.Open(CharacterModalTab.Equipment);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                var stage = panel.Q("hero_preview_stage");
                var box = panel.Q("hero_preview_box");
                var host = panel.Q("hero_showcase_stage_host");
                var sanctuaryBg = stage.Q("hero_stage_sanctuary_bg");
                var atmoScrim = stage.Q("hero_stage_atmo_scrim");
                var envBack = stage.Q("hero_stage_env_back");
                var heroRt = stage.Q<Image>("hero_preview_rt");

                Assert.IsNotNull(stage);
                Assert.IsNotNull(box);
                Assert.IsNotNull(host);
                Assert.IsNotNull(sanctuaryBg);
                Assert.IsNotNull(atmoScrim);
                Assert.IsNotNull(envBack);
                Assert.IsNotNull(heroRt);

                // 1) Containers com overflow: hidden garantem clipping limpo full-bleed
                Assert.AreEqual(Overflow.Hidden, stage.style.overflow.value, "hero_preview_stage deve manter overflow: hidden.");
                Assert.AreEqual(Overflow.Hidden, box.style.overflow.value, "hero_preview_box deve manter overflow: hidden.");
                Assert.AreEqual(Overflow.Hidden, host.style.overflow.value, "hero_showcase_stage_host deve manter overflow: hidden.");

                // 2) Fundo e véu atmosférico vivem direto em stage (desacoplados de envBack -> zero caixa retangular fantasma!)
                Assert.AreSame(stage, sanctuaryBg.parent, "hero_stage_sanctuary_bg deve ficar direto em stage para nunca encolher com envBack.");
                Assert.AreSame(stage, atmoScrim.parent, "hero_stage_atmo_scrim deve ficar direto em stage para nunca formar caixa interna no zoom-out.");
                Assert.Less(stage.IndexOf(sanctuaryBg), stage.IndexOf(envBack));
                Assert.Less(stage.IndexOf(atmoScrim), stage.IndexOf(envBack));

                // 3) RenderTexture 3D 100% transparente sem esticar nem bordas (mantém contrato ScaleToFit do InventorySidebarLayoutTests + aspecto 1:1 via ResizeToViewport)
                Assert.AreEqual(ScaleMode.ScaleToFit, heroRt.scaleMode, "hero_preview_rt deve usar ScaleToFit sem esticar, com RT casado 1:1 ao aspecto do viewport.");
                Assert.AreEqual(0f, heroRt.style.backgroundColor.value.a, 0.001f, "hero_preview_rt deve ter fundo 100% transparente.");
                Assert.AreEqual(0f, heroRt.style.borderTopWidth.value, 0.001f);
                Assert.AreEqual(0f, heroRt.style.borderBottomWidth.value, 0.001f);
                Assert.AreEqual(0f, heroRt.style.borderLeftWidth.value, 0.001f);
                Assert.AreEqual(0f, heroRt.style.borderRightWidth.value, 0.001f);

                Assert.IsNotNull(heroStage.StageCamera);
                Assert.AreEqual(CameraClearFlags.SolidColor, heroStage.StageCamera.clearFlags, "Câmera 3D deve limpar com SolidColor transparente.");
                Assert.AreEqual(0f, heroStage.StageCamera.backgroundColor.a, 0.0001f, "Alpha da câmera 3D deve ser exatamente 0.");
                Assert.IsFalse(heroStage.StageCamera.allowHDR, "RT ARGB32 LDR deve desativar HDR para evitar alpha opaco/borda fantasma da URP.");
                var urpCam = heroStage.StageCamera.GetComponent<UniversalAdditionalCameraData>();
                Assert.IsNotNull(urpCam);
                Assert.IsFalse(urpCam.renderPostProcessing, "Post-processing global deve ficar desligado no palco transparente.");

                // 4) Zoom-out agressivo ao máximo + órbita horizontal/vertical extrema
                for (int i = 0; i < 12; i++)
                    heroStage.ZoomCamera(10f);
                heroStage.OrbitCamera(135f, 30f);
                modal.ForceSyncHeroStageEnvironment();

                Assert.LessOrEqual(heroStage.ZoomFactor, Hero3DInspectionStage.EquipStageZoomOutLimit + 0.001f,
                    "Zoom-out na aba EQUIP. deve respeitar o limite seguro de corpo inteiro.");
                Assert.LessOrEqual(heroStage.ZoomFactor, Hero3DInspectionStage.MaxZoomFactor + 0.001f);

                Vector3 appliedBgScale = sanctuaryBg.style.scale.value.value;
                Assert.GreaterOrEqual(appliedBgScale.x, 1.04f, "Escala horizontal do fundo cósmico jamais pode cair abaixo de 1.04 no zoom-out máximo.");
                Assert.GreaterOrEqual(appliedBgScale.y, 1.04f, "Escala vertical do fundo cósmico jamais pode cair abaixo de 1.04 no zoom-out máximo.");
                Assert.GreaterOrEqual(appliedBgScale.x, SplitCharacterModalPanel.MinSanctuaryBgScale - 0.0001f);

                modal.Close();
            }
            finally
            {
                var stageRoot = GameObject.Find("Hero3DInspectionStageRoot");
                if (stageRoot != null) UnityEngine.Object.DestroyImmediate(stageRoot);
                UnityEngine.Object.DestroyImmediate(holder);
                PlanetDiscover.Presentation.HudSafeArea.ResetForTests();
                PlanetDiscover.Presentation.GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void ComputeHeroSanctuaryBackgroundTransform_AlwaysGuaranteesFullBleedAcrossAllZoomsAndAngles()
        {
            float[] zoomScales = { 0.35f, 0.65f, 0.85f, 1.0f, 1.35f, 2.2f, 3.5f };
            float[] yaws = { -180f, -90f, -25f, 0f, 45f, 90f, 180f };
            float[] pitches = { -30f, -15f, 0f, 15f, 34f };
            Vector2[] viewports =
            {
                new Vector2(640f, 720f),
                new Vector2(960f, 900f),
                new Vector2(1280f, 1080f),
                new Vector2(1920f, 1080f)
            };

            foreach (var vp in viewports)
            {
                foreach (float zs in zoomScales)
                {
                    foreach (float yaw in yaws)
                    {
                        foreach (float pitch in pitches)
                        {
                            SplitCharacterModalPanel.ComputeHeroSanctuaryBackgroundTransform(
                                zs,
                                envOffsetViewportY: zs > 1f ? 0.25f : -0.10f,
                                yawDeltaDeg: yaw,
                                pitchDeg: pitch,
                                stageWidthPx: vp.x,
                                stageHeightPx: vp.y,
                                out float bgScale,
                                out float tx,
                                out float ty);

                            Assert.GreaterOrEqual(bgScale, 1.04f, $"bgScale caiu abaixo de 1.04 (zoom={zs}, vp={vp}).");
                            Assert.GreaterOrEqual(bgScale, SplitCharacterModalPanel.MinSanctuaryBgScale - 0.0001f);
                            Assert.IsFalse(float.IsNaN(tx) || float.IsInfinity(tx));
                            Assert.IsFalse(float.IsNaN(ty) || float.IsInfinity(ty));

                            // Verifica cobertura geométrica exata: nenhuma borda do fundo entra no retângulo [0..W, 0..H]
                            float halfScaledW = 0.5f * vp.x * bgScale;
                            float halfScaledH = 0.5f * vp.y * bgScale;
                            float leftEdge = 0.5f * vp.x - halfScaledW + tx;
                            float rightEdge = 0.5f * vp.x + halfScaledW + tx;
                            float topEdge = 0.5f * vp.y - halfScaledH + ty;
                            float bottomEdge = 0.5f * vp.y + halfScaledH + ty;

                            Assert.LessOrEqual(leftEdge, 0f, $"Margem esquerda exposta (zoom={zs}, yaw={yaw}, vp={vp}).");
                            Assert.GreaterOrEqual(rightEdge, vp.x, $"Margem direita exposta (zoom={zs}, yaw={yaw}, vp={vp}).");
                            Assert.LessOrEqual(topEdge, 0f, $"Margem superior exposta (zoom={zs}, pitch={pitch}, vp={vp}).");
                            Assert.GreaterOrEqual(bottomEdge, vp.y, $"Margem inferior exposta (zoom={zs}, pitch={pitch}, vp={vp}).");
                        }
                    }
                }
            }
        }

        [Test]
        public void Hero3DInspectionStage_TryComputeStageTextureSize_PreservesExactViewportAspect()
        {
            Assert.IsFalse(Hero3DInspectionStage.TryComputeStageTextureSize(float.NaN, 800f, out _, out _));
            Assert.IsFalse(Hero3DInspectionStage.TryComputeStageTextureSize(32f, 32f, out _, out _));

            Vector2[] sizes =
            {
                new Vector2(720f, 960f),
                new Vector2(960f, 960f),
                new Vector2(1280f, 720f),
                new Vector2(1920f, 900f)
            };

            foreach (var sz in sizes)
            {
                Assert.IsTrue(Hero3DInspectionStage.TryComputeStageTextureSize(sz.x, sz.y, out int tw, out int th));
                float expectedAspect = Mathf.Clamp(sz.x / sz.y, 0.42f, 2.40f);
                Assert.AreEqual(expectedAspect, (float)tw / th, 0.015f, $"Aspecto do RT divergiu para viewport {sz}.");
                Assert.LessOrEqual(tw, 1920);
                Assert.LessOrEqual(th, 1440);
            }
        }

        [Test]
        public void PartyTab_BackdropVideoFile_ExistsInStreamingAssetsAndResolvesValidCandidates()
        {
            string streamingRoot = Application.streamingAssetsPath;
            Assert.IsTrue(Directory.Exists(streamingRoot), $"StreamingAssets não encontrado em '{streamingRoot}'.");

            string primaryFullPath = Path.Combine(streamingRoot, PartyFormation3DStage.PrimaryBackdropVideoRelativePath);
            Assert.IsTrue(File.Exists(primaryFullPath),
                $"Vídeo primário da aba GRUPO ausente: '{primaryFullPath}'.");
            Assert.Greater(new FileInfo(primaryFullPath).Length, 100_000L,
                "Vídeo primário da aba GRUPO parece corrompido ou vazio.");

            string officialPartyRelPath = PartyFormation3DStage.CustomBackdropVideoRelativePaths[0];
            string officialPartyFullPath = Path.Combine(streamingRoot, officialPartyRelPath);
            Assert.IsTrue(File.Exists(officialPartyFullPath),
                $"Vídeo oficial da aba GRUPO ausente: '{officialPartyFullPath}'.");
            Assert.Greater(new FileInfo(officialPartyFullPath).Length, 100_000L,
                "Vídeo oficial da aba GRUPO parece corrompido ou vazio.");

            string resolvedPath = PartyFormation3DStage.ResolveExistingBackdropVideoFullPath(streamingRoot);
            Assert.IsFalse(string.IsNullOrEmpty(resolvedPath));
            Assert.IsTrue(File.Exists(resolvedPath));
            Assert.IsTrue(
                resolvedPath.EndsWith("party_formation_bg.mp4", StringComparison.OrdinalIgnoreCase),
                $"Vídeo resolvido deveria priorizar party_formation_bg.mp4, mas retornou: '{resolvedPath}'.");

            var candidates = PartyFormation3DStage.ResolveBackdropVideoCandidates(streamingRoot);
            Assert.GreaterOrEqual(candidates.Count, 4, "Deve resolver URI + caminho bruto de party_formation_bg.mp4 e fallbacks em StreamingAssets/Videos.");
            Assert.IsTrue(
                candidates[0].IndexOf("party_formation_bg.mp4", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Candidato primário esperado era party_formation_bg.mp4, mas retornou: '{candidates[0]}'.");

            int bridgeFallbackIndex = candidates.FindIndex(
                c => c.IndexOf("mothership_bridge_space_bg.mp4", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.Greater(bridgeFallbackIndex, 0,
                "mothership_bridge_space_bg.mp4 deve permanecer preservado como fallback após party_formation_bg.mp4.");
        }

        [Test]
        public void PartyTab_OfficialPartyFormationVideo_ExistsAndResolvesAsFirstCandidate()
        {
            string streamingRoot = Application.streamingAssetsPath;
            Assert.IsTrue(Directory.Exists(streamingRoot), $"StreamingAssets não encontrado em '{streamingRoot}'.");

            Assert.IsNotNull(PartyFormation3DStage.CustomBackdropVideoRelativePaths);
            Assert.GreaterOrEqual(PartyFormation3DStage.CustomBackdropVideoRelativePaths.Length, 1);
            Assert.AreEqual("Videos/party_formation_bg.mp4", PartyFormation3DStage.CustomBackdropVideoRelativePaths[0]);

            string officialFullPath = Path.Combine(streamingRoot, PartyFormation3DStage.CustomBackdropVideoRelativePaths[0]);
            Assert.IsTrue(File.Exists(officialFullPath), $"Vídeo oficial party_formation_bg.mp4 ausente em '{officialFullPath}'.");
            Assert.Greater(new FileInfo(officialFullPath).Length, 100_000L,
                "Vídeo oficial party_formation_bg.mp4 deve ser um MP4 real acima de 100 KB.");

            string resolvedPath = PartyFormation3DStage.ResolveExistingBackdropVideoFullPath(streamingRoot);
            Assert.IsTrue(
                resolvedPath.EndsWith("party_formation_bg.mp4", StringComparison.OrdinalIgnoreCase),
                $"ResolveExistingBackdropVideoFullPath deve apontar para party_formation_bg.mp4, mas retornou '{resolvedPath}'.");

            var candidates = PartyFormation3DStage.ResolveBackdropVideoCandidates(streamingRoot);
            Assert.GreaterOrEqual(candidates.Count, 4, "Lista de candidatos deve incluir party_formation_bg.mp4 e fallbacks.");
            Assert.IsTrue(
                candidates[0].IndexOf("party_formation_bg.mp4", StringComparison.OrdinalIgnoreCase) >= 0,
                $"candidates[0] deve apontar para party_formation_bg.mp4, mas retornou '{candidates[0]}'.");

            int bridgeIndex = candidates.FindIndex(
                c => c.IndexOf("mothership_bridge_space_bg.mp4", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.Greater(bridgeIndex, 0,
                "mothership_bridge_space_bg.mp4 deve permanecer presente na cadeia de fallback após o índice 0.");

            var holder = new GameObject("PartyOfficialVideoPriorityTestHost");
            try
            {
                var stage = holder.AddComponent<PartyFormation3DStage>();
                stage.EnsureBuilt();
                Assert.IsTrue(stage.EnsureBackdropVideoInitialized(allowInEditMode: true),
                    "PartyFormation3DStage deve inicializar com party_formation_bg.mp4.");
                Assert.IsTrue(
                    stage.ActiveBackdropVideoUrl.IndexOf("party_formation_bg.mp4", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"ActiveBackdropVideoUrl deveria apontar para party_formation_bg.mp4, mas retornou '{stage.ActiveBackdropVideoUrl}'.");
                stage.ReleaseBackdropVideoResources();
            }
            finally
            {
                var pStage = GameObject.Find("PartyFormation3DStageRoot");
                if (pStage != null) UnityEngine.Object.DestroyImmediate(pStage);
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void PartyFormation3DStage_BackdropVideoLifecycle_LoopMuteFadeFallbackAndZeroLeakCleanup()
        {
            var holder = new GameObject("PartyVideoLifecycleTestHost");
            try
            {
                var stage = holder.AddComponent<PartyFormation3DStage>();
                stage.EnsureBuilt();

                // Câmera 3D transparente limpa para compor sobre o vídeo ao vivo
                Assert.IsNotNull(stage.StageCamera);
                Assert.AreEqual(CameraClearFlags.SolidColor, stage.StageCamera.clearFlags);
                Assert.AreEqual(0f, stage.StageCamera.backgroundColor.a, 0.0001f);
                Assert.IsFalse(stage.StageCamera.allowHDR);
                var urpCam = stage.StageCamera.GetComponent<UniversalAdditionalCameraData>();
                Assert.IsNotNull(urpCam);
                Assert.IsFalse(urpCam.renderPostProcessing);

                // Inicializa VideoPlayer apontando para StreamingAssets real
                Assert.IsTrue(stage.EnsureBackdropVideoInitialized(allowInEditMode: true),
                    "VideoPlayer da aba GRUPO deve inicializar com o vídeo real de StreamingAssets.");

                var vp = stage.BackdropVideoPlayer;
                var rt = stage.BackdropVideoTexture;
                Assert.IsNotNull(vp, "VideoPlayer dedicado deve ser criado.");
                Assert.IsNotNull(rt, "RenderTexture dedicado do vídeo de fundo deve ser criado.");
                Assert.AreEqual(PartyFormation3DStage.BackdropVideoWidth, rt.width);
                Assert.AreEqual(PartyFormation3DStage.BackdropVideoHeight, rt.height);
                Assert.AreEqual(TextureWrapMode.Clamp, rt.wrapMode);

                Assert.IsFalse(vp.playOnAwake, "VideoPlayer não deve disparar automaticamente em playOnAwake.");
                Assert.IsTrue(stage.IsBackdropVideoLooping, "Vídeo de fundo deve rodar em loop contínuo.");
                Assert.IsTrue(vp.isLooping);
                Assert.IsTrue(stage.IsBackdropVideoMuted, "Vídeo de fundo deve ser 100% mudo para preservar a BGM.");
                Assert.AreEqual(VideoAudioOutputMode.None, vp.audioOutputMode);
                Assert.AreEqual(VideoRenderMode.RenderTexture, vp.renderMode);
                Assert.AreSame(rt, vp.targetTexture);
                Assert.AreEqual(VideoAspectRatio.FitOutside, vp.aspectRatio, "FitOutside evita barras pretas no RenderTexture.");
                Assert.IsFalse(string.IsNullOrEmpty(stage.ActiveBackdropVideoUrl));
                Assert.IsTrue(
                    stage.ActiveBackdropVideoUrl.IndexOf("party_formation_bg.mp4", StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Vídeo ativo da aba GRUPO deveria usar party_formation_bg.mp4, mas retornou '{stage.ActiveBackdropVideoUrl}'.");

                // Antes de prepareCompleted: mantém fallback estático visível (opacity == 0, zero flash preto)
                Assert.IsTrue(stage.IsUsingStaticBackdropFallback);
                Assert.AreEqual(0f, stage.BackdropVideoOpacity, 0.0001f);

                // Após prepareCompleted: fade-in suave de 0 -> 1 e flag preparing limpa
                stage.NotifyBackdropVideoPreparedForTests(0f);
                Assert.IsFalse(stage.IsBackdropVideoPreparing);
                Assert.IsFalse(stage.IsUsingStaticBackdropFallback);
                float midOpacity = stage.AdvanceBackdropVideoFade(PartyFormation3DStage.BackdropVideoFadeDurationSec * 0.5f);
                Assert.Greater(midOpacity, 0.1f);
                Assert.Less(midOpacity, 0.99f);
                float fullOpacity = stage.AdvanceBackdropVideoFade(PartyFormation3DStage.BackdropVideoFadeDurationSec);
                Assert.AreEqual(1f, fullOpacity, 0.001f);

                // Erro de vídeo ativa fallback estático automático imediatamente (opacity volta a 0)
                stage.SimulateBackdropVideoFailureForTests();
                Assert.IsFalse(stage.IsBackdropVideoPreparing);
                Assert.IsTrue(stage.IsUsingStaticBackdropFallback, "Em erro de carregamento, deve ativar fallback estático.");
                Assert.AreEqual(0f, stage.BackdropVideoOpacity, 0.0001f);

                // Cleanup limpo sem vazamento de VRAM ou objetos órfãos
                stage.ReleaseBackdropVideoResources();
                Assert.IsFalse(stage.IsBackdropVideoPreparing);
                Assert.IsNull(stage.BackdropVideoPlayer, "VideoPlayer deve ser destruído no cleanup.");
                Assert.IsNull(stage.BackdropVideoTexture, "RenderTexture do vídeo deve ser liberado e zerado no cleanup.");
                Assert.IsNull(GameObject.Find("PartyFormationBackdropVideoPlayer"), "Objeto do VideoPlayer não pode vazar na cena.");
            }
            finally
            {
                var pStage = GameObject.Find("PartyFormation3DStageRoot");
                if (pStage != null) UnityEngine.Object.DestroyImmediate(pStage);
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void PartyTab_UiLayers_MountFullBleedVideoBehindTransparent3DStage_WithStaticFallback()
        {
            var holder = new GameObject("PartyTabVideoUiTestHost");
            try
            {
                var session = new GameSession(9941);
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, starterUnit: session.PlayerSquad[0], inventory: session.Inventory);
                modal.SetSession(session);

                modal.Open(CharacterModalTab.Party);
                var panel = uiMgr.Root.Q("character_sidebar_panel");
                var viewport = panel.Q("party_formation_3d_viewport");
                var staticBg = viewport.Q("party_formation_bg_art");
                var videoBg = viewport.Q<Image>("party_formation_bg_video");
                var stage3DRt = viewport.Q<Image>("party_formation_3d_rt");

                Assert.IsNotNull(viewport);
                Assert.IsNotNull(staticBg, "Camada estática de fallback deve existir.");
                Assert.IsNotNull(videoBg, "Camada de vídeo de fundo da aba GRUPO deve existir.");
                Assert.IsNotNull(stage3DRt, "Camada 3D transparente da formação deve existir.");

                // Z-order correto: fallback estático -> vídeo full-bleed -> palco 3D transparente
                Assert.Less(viewport.IndexOf(staticBg), viewport.IndexOf(videoBg), "Vídeo deve ficar sobre o fallback estático.");
                Assert.Less(viewport.IndexOf(videoBg), viewport.IndexOf(stage3DRt), "Vídeo de fundo deve ficar ATRÁS do palco 3D transparente.");
                Assert.AreEqual(ScaleMode.ScaleAndCrop, videoBg.scaleMode, "Vídeo deve preencher 100% full-bleed sem barras pretas.");
                Assert.IsTrue(videoBg.ClassListContains("pd-party-stage-video"));

                // Simula prepareCompleted + fade-in e verifica propagação para UI Toolkit
                var stage = modal.PartyFormationStage;
                Assert.IsNotNull(stage);
                Assert.IsTrue(stage.EnsureBackdropVideoInitialized(allowInEditMode: true));
                stage.NotifyBackdropVideoPreparedForTests(0f);
                stage.AdvanceBackdropVideoFade(PartyFormation3DStage.BackdropVideoFadeDurationSec);
                modal.ForceSyncPartyBackdropVideoVisuals();

                Assert.AreSame(stage.BackdropVideoTexture, videoBg.image, "Image de fundo deve apontar para o RenderTexture do VideoPlayer.");
                Assert.AreEqual(1f, videoBg.style.opacity.value, 0.01f, "Vídeo pronto deve concluir fade-in até opacidade 1.");

                // Falha de vídeo volta a exibir fallback estático (opacity == 0)
                stage.SimulateBackdropVideoFailureForTests();
                modal.ForceSyncPartyBackdropVideoVisuals();
                Assert.AreEqual(0f, videoBg.style.opacity.value, 0.01f, "Em falha do vídeo, opacidade deve ir a 0 expondo o fallback estático.");

                modal.Close();
                Assert.IsFalse(stage.IsStageVisible, "Fechar a ficha deve pausar o vídeo e ocultar o palco.");
            }
            finally
            {
                var pStage = GameObject.Find("PartyFormation3DStageRoot");
                if (pStage != null) UnityEngine.Object.DestroyImmediate(pStage);
                var hStage = GameObject.Find("Hero3DInspectionStageRoot");
                if (hStage != null) UnityEngine.Object.DestroyImmediate(hStage);
                UnityEngine.Object.DestroyImmediate(holder);
                PlanetDiscover.Presentation.HudSafeArea.ResetForTests();
                PlanetDiscover.Presentation.GameCursorTheme.ResetUiPointerForTests();
            }
        }
    }
}
