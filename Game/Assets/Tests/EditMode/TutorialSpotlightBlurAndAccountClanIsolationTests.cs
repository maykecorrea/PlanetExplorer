using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Online;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes EditMode AAA para:
    /// 1. Isolamento total de Clã e Chat por conta (memória + PlayerPrefs escopado, zero vazamento entre contas ou chave legada);
    /// 2. Chat Global sempre minimizado por padrão ao começar um jogo ou trocar de sessão/conta;
    /// 3. Layout AAA dos tutoriais (artes 9-slice, shader Blur+Spotlight, card no quadrante oposto e ponteiro sem sobrepor texto).
    /// </summary>
    public sealed class TutorialSpotlightBlurAndAccountClanIsolationTests
    {
        private const string TestAccountA = "qa_alpha_account@planetdiscover.test";
        private const string TestAccountB = "qa_vespera_new_account@planetdiscover.test";
        private const string LegacyGlobalKey = "PD_OnlineSocial_LocalFallback_v1";

        private sealed class OfflineTransport : IVpsHttpTransport
        {
            public VpsHttpResponse SendBlocking(VpsHttpRequest request, int timeoutSeconds)
                => new VpsHttpResponse { Status = 0, Error = "offline" };

            public void SendAsync(VpsHttpRequest request, int timeoutSeconds, Action<VpsHttpResponse> onDone)
                => onDone?.Invoke(SendBlocking(request, timeoutSeconds));
        }

        [SetUp]
        public void SetUp()
        {
            OnlineSocialService.ClearLocalStateForAccount(TestAccountA);
            OnlineSocialService.ClearLocalStateForAccount(TestAccountB);
            HudSafeArea.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            OnlineSocialService.ClearLocalStateForAccount(TestAccountA);
            OnlineSocialService.ClearLocalStateForAccount(TestAccountB);
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
        }

        // =========================================================================
        // 1. ISOLAMENTO DE CLÃ E CHAT POR CONTA
        // =========================================================================
        [Test]
        public void AccountClanIsolation_AccountAJoinsAnu_AccountBStartsCleanWithNoClan_ReturningToAccountARecoversClan()
        {
            string prevLegacy = PlayerPrefs.GetString(LegacyGlobalKey, "");
            try
            {
                // Simula uma chave global legada poluída com [ANU] para provar que NUNCA é herdada por conta nova
                PlayerPrefs.SetString(LegacyGlobalKey, "{\"ClanState\":{\"InClan\":true,\"Clan\":{\"ClanId\":\"local_clan_anu\",\"Tag\":\"ANU\",\"Name\":\"Ordem de Anu\"}}}");
                PlayerPrefs.Save();

                string activeAcc = TestAccountA;
                var api = new OnlineSocialApiClient("https://offline.test", new OfflineTransport());
                var svc = new OnlineSocialService(api, () => null, () => activeAcc, blockingForTests: true)
                {
                    PersistLocalStateInEditModeForTests = true
                };

                int clanEventCount = 0;
                int chatEventCount = 0;
                svc.OnClanStateUpdated += _ => clanEventCount++;
                svc.OnChatMessagesUpdated += _ => chatEventCount++;

                // 1) Conta A entra no clã [ANU] e envia mensagem no Chat Global + Clã
                bool joinedA = false;
                svc.JoinClan("local_clan_anu", done: (ok, _) => joinedA = ok);
                Assert.IsTrue(joinedA, "Conta A deve entrar no clã [ANU].");
                Assert.IsNotNull(svc.CurrentClan);
                Assert.AreEqual("ANU", svc.CurrentClan.Tag);
                Assert.IsTrue(svc.CurrentClanState.InClan);

                bool msgSentA = false;
                svc.SendChatMessage(OnlineChatChannel.Chat, "Mensagem exclusiva da Conta A", done: (ok, _) => msgSentA = ok);
                Assert.IsTrue(msgSentA);

                string keyA = OnlineSocialService.BuildScopedLocalStatePrefsKey(TestAccountA);
                string keyB = OnlineSocialService.BuildScopedLocalStatePrefsKey(TestAccountB);
                Assert.AreNotEqual(keyA, keyB, "Chaves de PlayerPrefs de contas diferentes devem ser estritamente distintas.");
                Assert.IsTrue(PlayerPrefs.HasKey(keyA), "Estado da Conta A deve ser persistido na sua chave escopada.");
                Assert.IsFalse(PlayerPrefs.HasKey(keyB), "Conta B ainda não deve possuir estado gravado.");

                // 2) Troca para Conta B (nova conta): deve começar SEM clã, SEM [ANU] e SEM mensagens da Conta A
                int clanEventsBeforeSwitch = clanEventCount;
                int chatEventsBeforeSwitch = chatEventCount;
                activeAcc = TestAccountB;
                svc.ResetOrSwitchAccountContext(TestAccountB);

                Assert.IsNull(svc.CurrentClan, "Nova Conta B DEVE começar sem clã (CurrentClan == null).");
                Assert.IsFalse(svc.CurrentClanState.InClan, "Nova Conta B não pode herdar InClan da Conta A nem da chave legada.");
                Assert.IsNull(svc.CurrentClanState.Clan, "ClanSummary da Conta B deve ser nulo.");
                Assert.Greater(clanEventCount, clanEventsBeforeSwitch, "ResetOrSwitchAccountContext deve notificar a UI do clã imediatamente.");
                Assert.Greater(chatEventCount, chatEventsBeforeSwitch, "ResetOrSwitchAccountContext deve notificar a UI do chat imediatamente.");

                var chatMsgsB = svc.GetMessages(OnlineChatChannel.Chat);
                for (int i = 0; i < chatMsgsB.Count; i++)
                {
                    Assert.AreNotEqual("Mensagem exclusiva da Conta A", chatMsgsB[i].Message, "Mensagens da Conta A nunca podem vazar para a Conta B.");
                    Assert.AreNotEqual("ANU", chatMsgsB[i].SenderClanTag, "Tag [ANU] da Conta A nunca pode vazar para a Conta B.");
                }
                Assert.AreEqual(0, svc.GetMessages(OnlineChatChannel.Clan).Count, "Canal de Clã da Conta B deve iniciar vazio.");

                // 3) Volta para Conta A: recupera intacto seu clã [ANU] e sua mensagem salva
                activeAcc = TestAccountA;
                svc.ResetOrSwitchAccountContext(TestAccountA);

                Assert.IsNotNull(svc.CurrentClan, "Ao voltar para Conta A, ela deve recuperar seu clã salvo.");
                Assert.IsTrue(svc.CurrentClanState.InClan);
                Assert.AreEqual("ANU", svc.CurrentClan.Tag);
                bool foundMsgA = false;
                var chatMsgsA = svc.GetMessages(OnlineChatChannel.Chat);
                for (int i = 0; i < chatMsgsA.Count; i++)
                {
                    if (chatMsgsA[i].Message == "Mensagem exclusiva da Conta A")
                        foundMsgA = true;
                }
                Assert.IsTrue(foundMsgA, "Conta A deve recuperar suas próprias mensagens salvas ao retornar.");

                // 4) Logout (null): limpa imediatamente a memória e o clã ativo
                svc.ResetOrSwitchAccountContext(null);
                Assert.IsNull(svc.CurrentClan, "Logout deve limpar CurrentClan imediatamente.");
                Assert.IsFalse(svc.CurrentClanState.InClan);
                Assert.AreEqual(0, svc.GetMessages(OnlineChatChannel.Chat).Count);
            }
            finally
            {
                if (string.IsNullOrEmpty(prevLegacy)) PlayerPrefs.DeleteKey(LegacyGlobalKey);
                else PlayerPrefs.SetString(LegacyGlobalKey, prevLegacy);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void AccountClanIsolation_SimilarEmailsProduceDistinctNonCollidingPrefsKeys()
        {
            string k1 = OnlineSocialService.BuildScopedLocalStatePrefsKey("vespera.player@mail.com");
            string k2 = OnlineSocialService.BuildScopedLocalStatePrefsKey("vespera_player@mail.com");
            Assert.IsFalse(string.IsNullOrEmpty(k1));
            Assert.IsFalse(string.IsNullOrEmpty(k2));
            Assert.AreNotEqual(k1, k2, "Hash anticolisão garante chaves únicas mesmo para e-mails quase idênticos.");
            StringAssert.StartsWith(OnlineSocialService.ScopedLocalStatePrefsPrefix, k1);

            // Identificadores sentinela/não autenticados (incluindo GameSession.ActiveAccountId padrão "DEFAULT_ACC")
            // jamais podem gerar chave compartilhada no PlayerPrefs!
            Assert.AreEqual("", OnlineSocialService.BuildScopedLocalStatePrefsKey("DEFAULT_ACC"));
            Assert.AreEqual("", OnlineSocialService.BuildScopedLocalStatePrefsKey("default_acc"));
            Assert.AreEqual("", OnlineSocialService.BuildScopedLocalStatePrefsKey("local_player"));
            Assert.AreEqual("", OnlineSocialService.BuildScopedLocalStatePrefsKey("guest"));
            Assert.AreEqual("", OnlineSocialService.BuildScopedLocalStatePrefsKey("default"));
            Assert.AreEqual("", OnlineSocialService.BuildScopedLocalStatePrefsKey(""));
            Assert.AreEqual("", OnlineSocialService.BuildScopedLocalStatePrefsKey(null));
        }

        // =========================================================================
        // 2. CHAT GLOBAL SEMPRE MINIMIZADO POR PADRÃO AO INICIAR O JOGO
        // =========================================================================
        [Test]
        public void GlobalOnlineChatOverlay_AlwaysStartsMinimizedByDefault_AndResetsMinimizedOnNewGameSession()
        {
            Assert.IsTrue(GlobalOnlineChatOverlay.DefaultCollapsedOnGameStart, "Padrão oficial do chat ao iniciar jogo deve ser minimizado.");

            var api = new OnlineSocialApiClient("https://offline.test", new OfflineTransport());
            var svc = new OnlineSocialService(api, () => null, () => TestAccountA, blockingForTests: true);
            var sessionA = new GameSession(101) { ActiveAccountId = TestAccountA };
            var sessionB = new GameSession(202) { ActiveAccountId = TestAccountB };

            var overlay = GlobalOnlineChatOverlay.EnsureActive(sessionA, svc);
            try
            {
                // 1) Ao iniciar o jogo, o chat começa minimizado
                Assert.IsTrue(overlay.IsCollapsed, "Chat Global DEVE iniciar minimizado por padrão ao começar o jogo.");
                Assert.IsNotNull(overlay.CollapseButton);
                Assert.AreEqual("▲", overlay.CollapseButton.text, "Botão do chat minimizado deve exibir seta de expandir ▲.");

                // 2) Jogador expande manualmente o chat durante a sessão A
                overlay.SetCollapsed(false);
                Assert.IsFalse(overlay.IsCollapsed);
                Assert.AreEqual("▼", overlay.CollapseButton.text);

                // 3) Ao iniciar nova sessão / trocar para Conta B, o chat volta automaticamente minimizado!
                GlobalOnlineChatOverlay.EnsureActive(sessionB, svc);
                Assert.IsTrue(overlay.IsCollapsed, "Ao entrar em nova sessão/conta, o chat deve voltar minimizado por padrão.");
                Assert.IsFalse(overlay.IsExpandedWide);
                Assert.AreEqual("▲", overlay.CollapseButton.text);
            }
            finally
            {
                if (overlay != null)
                    UnityEngine.Object.DestroyImmediate(overlay.gameObject);
            }
        }

        // =========================================================================
        // 3. TUTORIAIS AAA: ARTES, SHADER BLUR+SPOTLIGHT & ZERO SOBREPOSIÇÃO DO PONTEIRO
        // =========================================================================
        [Test]
        public void TutorialAaaAssetsAndBlurShader_LoadCleanlyFromResources()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(TutorialAaaTheme.ModalFramePath), "frame_tutorial_modal_aaa.png deve existir em Resources/Textures/UI/Tutorial/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(TutorialAaaTheme.StepBadgePath), "badge_tutorial_step_aaa.png deve existir em Resources/Textures/UI/Tutorial/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(TutorialAaaTheme.NextButtonPath), "btn_tutorial_next_aaa.png deve existir em Resources/Textures/UI/Tutorial/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(TutorialAaaTheme.SkipButtonPath), "btn_tutorial_skip_aaa.png deve existir em Resources/Textures/UI/Tutorial/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(TutorialAaaTheme.PointerBeaconPath), "pointer_tutorial_beacon_aaa.png deve existir em Resources/Textures/UI/Tutorial/.");
            Assert.IsNotNull(Resources.Load<Shader>(TutorialAaaTheme.SpotlightBlurShaderPath), "UI_TutorialSpotlightBlur.shader deve existir em Resources/Shaders/UI/.");
        }

        [Test]
        public void TutorialLayoutAndPointer_NeverOverlapTextCard_AndSpotlightStaysInsideViewportAcrossAllSteps()
        {
            var resolutions = new[] { (1920f, 1080f), (1280f, 720f), (2560f, 1080f), (1680f, 1050f) };
            var steps = (GameplayTutorialStep[])Enum.GetValues(typeof(GameplayTutorialStep));

            for (int r = 0; r < resolutions.Length; r++)
            {
                float vw = resolutions[r].Item1;
                float vh = resolutions[r].Item2;

                for (int s = 0; s < steps.Length; s++)
                {
                    var step = steps[s];
                    if (!GameplayTutorialOverlay.TryResolveStepSpotlight(step, vw, vh, 0f, out Rect rawSpot, out _))
                        continue;

                    Rect hole = TutorialSpotlightCoach.ClampSpotlightRect(TutorialSpotlightCoach.ExpandRect(rawSpot, 8f), vw, vh);

                    // 1) Spotlight fica 100% dentro da viewport e produz UV válido para o shader Blur+Spotlight
                    Assert.GreaterOrEqual(hole.xMin, 0f, $"Spotlight xMin fora em {step} @ {vw}x{vh}");
                    Assert.GreaterOrEqual(hole.yMin, 0f, $"Spotlight yMin fora em {step} @ {vw}x{vh}");
                    Assert.LessOrEqual(hole.xMax, vw, $"Spotlight xMax fora em {step} @ {vw}x{vh}");
                    Assert.LessOrEqual(hole.yMax, vh, $"Spotlight yMax fora em {step} @ {vw}x{vh}");

                    Vector4 uv = TutorialSpotlightCoach.ToShaderFocusUv(hole, vw, vh);
                    Assert.GreaterOrEqual(uv.x, 0f);
                    Assert.GreaterOrEqual(uv.y, 0f);
                    Assert.LessOrEqual(uv.z, 1f);
                    Assert.LessOrEqual(uv.w, 1f);
                    Assert.Greater(uv.z, uv.x, "UV xMax deve ser maior que xMin.");
                    Assert.Greater(uv.w, uv.y, "UV yMax deve ser maior que yMin.");

                    // 2) Card evita o spotlight e áreas reservadas do HUD
                    var cardLayout = GameplayTutorialLayout.ComputeCardAvoidingSpotlight(vw, vh, 0f, summary: false, rawSpot, hasSpotlight: true);
                    Assert.IsFalse(
                        GameplayTutorialLayout.OverlapsAnyReserved(cardLayout, vw, vh, 0f),
                        $"Cartão sobrepôs área reservada do HUD em {step} @ {vw}x{vh}");

                    Rect cardTopDown = GameplayTutorialLayout.ToTopDownRect(cardLayout, vh);

                    // 3) Ponteiro holográfico fica fora do alvo, dentro da viewport e JAMAIS intersecta o cartão de texto
                    var placement = TutorialSpotlightCoach.ComputePointerPlacement(hole, cardTopDown, vw, vh);
                    Assert.IsFalse(
                        placement.Bounds.Overlaps(cardTopDown),
                        $"Ponteiro holográfico sobrepôs o cartão de texto em {step} @ {vw}x{vh}: pointer={placement.Bounds}, card={cardTopDown}");
                    Assert.GreaterOrEqual(placement.Bounds.xMin, 0f, $"Ponteiro saiu à esquerda em {step} @ {vw}x{vh}");
                    Assert.GreaterOrEqual(placement.Bounds.yMin, 0f, $"Ponteiro saiu no topo em {step} @ {vw}x{vh}");
                    Assert.LessOrEqual(placement.Bounds.xMax, vw, $"Ponteiro saiu à direita em {step} @ {vw}x{vh}");
                    Assert.LessOrEqual(placement.Bounds.yMax, vh, $"Ponteiro saiu embaixo em {step} @ {vw}x{vh}");
                }
            }
        }

        // =========================================================================
        // 4. TUT-1: BACKDROP TRANSLÚCIDO PRESERVA HUD/UI (NUNCA OPACO = 1.0)
        // =========================================================================
        [Test]
        public void TutorialSpotlightBackdropAlpha_NeverOpaque_PreservesUnderlyingHudForBothSourceModes()
        {
            float[] dims = new[] { 0f, 0.42f, 0.62f, 0.68f, 0.72f, 0.92f };
            float[] vignettes = new[] { 0f, 0.22f, 0.44f, 1.0f };
            bool[] sourceModes = new[] { false, true };

            for (int d = 0; d < dims.Length; d++)
            {
                for (int v = 0; v < vignettes.Length; v++)
                {
                    for (int s = 0; s < sourceModes.Length; s++)
                    {
                        float alphaOutside = TutorialSpotlightCoach.ComputeOutsideBackdropAlpha(
                            dims[d], vignettes[v], sourceModes[s], outsideMask01: 1f);
                        Assert.LessOrEqual(alphaOutside, TutorialSpotlightCoach.MaxBackdropAlpha + 1e-4f,
                            $"Alpha periférico jamais pode exceder MaxBackdropAlpha (dim={dims[d]}, vig={vignettes[v]}, src={sourceModes[s]}).");
                        Assert.Less(alphaOutside, 0.92f,
                            $"Alpha periférico jamais pode ser opaco (1.0), senão apaga HUD/UI (dim={dims[d]}, vig={vignettes[v]}, src={sourceModes[s]}).");

                        if (dims[d] <= 0f)
                            Assert.AreEqual(0f, alphaOutside, 1e-5f, "DimAlpha == 0 deve produzir alpha 0.");

                        float alphaInsideHole = TutorialSpotlightCoach.ComputeOutsideBackdropAlpha(
                            dims[d], vignettes[v], sourceModes[s], outsideMask01: 0f);
                        Assert.AreEqual(0f, alphaInsideHole, 1e-5f, "Dentro do furo do spotlight o alpha do backdrop deve ser estritamente 0.");
                    }
                }
            }

            float a42 = TutorialSpotlightCoach.ComputeOutsideBackdropAlpha(0.42f, 0.20f, hasSourceTex: true);
            float a62 = TutorialSpotlightCoach.ComputeOutsideBackdropAlpha(0.62f, 0.20f, hasSourceTex: true);
            float a72 = TutorialSpotlightCoach.ComputeOutsideBackdropAlpha(0.72f, 0.20f, hasSourceTex: true);
            Assert.Less(a42, a62, "Opacidade translúcida deve crescer monotonicamente com DimAlpha (0.42 < 0.62).");
            Assert.Less(a62, a72, "Opacidade translúcida deve crescer monotonicamente com DimAlpha (0.62 < 0.72).");

            var shader = Resources.Load<Shader>(TutorialAaaTheme.SpotlightBlurShaderPath);
            Assert.IsNotNull(shader, "UI_TutorialSpotlightBlur.shader precisa carregar de Resources.");
            var mat = new Material(shader);
            try
            {
                Assert.IsTrue(mat.HasProperty("_MaxOutsideAlpha"), "Shader precisa expor propriedade _MaxOutsideAlpha.");
                Assert.IsTrue(mat.HasProperty("_FlipFocusY"), "Shader precisa expor propriedade _FlipFocusY.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mat);
            }

            string shaderPath = Path.Combine(Application.dataPath, "Resources", "Shaders", "UI", "UI_TutorialSpotlightBlur.shader");
            Assert.IsTrue(File.Exists(shaderPath), "Arquivo fonte UI_TutorialSpotlightBlur.shader deve existir no disco.");
            string shaderSrc = File.ReadAllText(shaderPath);
            StringAssert.Contains("_MaxOutsideAlpha", shaderSrc);
            StringAssert.Contains("_FlipFocusY", shaderSrc);
            StringAssert.Contains("UNITY_UV_STARTS_AT_TOP", shaderSrc);
            StringAssert.Contains("abs(_MainTex_TexelSize.xy)", shaderSrc);
            StringAssert.DoesNotContain("1.0, _HasSourceTex", shaderSrc, "Shader não pode forçar outsideAlpha = 1.0 quando _HasSourceTex == 1.");
            StringAssert.DoesNotContain("0.97, _HasSourceTex", shaderSrc, "Shader não pode forçar fullAlpha = 0.97 quando _HasSourceTex == 1.");

            // DEF-1: proíbe pow() sobre expressões signed-distance (negativas geram NaN em D3D11/DX12/Vulkan/OpenGL/Metal)
            StringAssert.DoesNotContain("pow(sd", shaderSrc, "Shader jamais pode chamar pow() sobre signed-distance negativo (gera NaN no GPU).");
            StringAssert.DoesNotContain("pow((sd", shaderSrc, "Shader jamais pode chamar pow() sobre (sd - ...) (gera NaN no anel e na onda de sucesso).");
            StringAssert.Contains("uCore * uCore", shaderSrc, "Núcleo do anel spotlight deve usar quadratura explícita (uCore * uCore).");
            StringAssert.Contains("uHalo * uHalo", shaderSrc, "Halo do anel spotlight deve usar quadratura explícita (uHalo * uHalo).");
            StringAssert.Contains("uWave * uWave", shaderSrc, "Onda de sucesso deve usar quadratura explícita (uWave * uWave).");
        }

        // =========================================================================
        // 5. TUT-2: SIMETRIA DE UV ENTRE D3D11/DX12/VULKAN E OPENGL (Y-FLIP)
        // =========================================================================
        [Test]
        public void TutorialSpotlightFocusUv_AlignsSymmetricallyAcrossGraphicsApis_UvStartsAtTopTrueAndFalse()
        {
            Assert.IsFalse(TutorialSpotlightCoach.ShouldFlipFocusUvY(false, false));
            Assert.IsFalse(TutorialSpotlightCoach.ShouldFlipFocusUvY(false, true));
            Assert.IsFalse(TutorialSpotlightCoach.ShouldFlipFocusUvY(true, false));
            Assert.IsTrue(TutorialSpotlightCoach.ShouldFlipFocusUvY(true, true));

            var resolutions = new[] { (1920f, 1080f), (2560f, 1080f), (1680f, 1050f), (1024f, 768f) };
            var apiModes = new[] { (false, false), (false, true), (true, false), (true, true) };

            for (int r = 0; r < resolutions.Length; r++)
            {
                float vw = resolutions[r].Item1;
                float vh = resolutions[r].Item2;
                Rect[] holes = new[]
                {
                    new Rect(vw - 240f, 20f, 220f, 200f),              // Minimapa canto superior direito
                    new Rect((vw - 600f) * 0.5f, vh - 190f, 600f, 160f), // Barra de skills na base central
                    new Rect(16f, 16f, 360f, 116f),                    // Cartão do herói no topo esquerdo
                    new Rect(vw * 0.17f, vh * 0.29f, vw * 0.23f, vh * 0.19f) // Retângulo assimétrico arbitrário
                };

                for (int h = 0; h < holes.Length; h++)
                {
                    Rect hole = holes[h];
                    Vector4 canonical = TutorialSpotlightCoach.ToShaderFocusUv(hole, vw, vh);
                    Vector4 openGl = TutorialSpotlightCoach.ToShaderFocusUv(hole, vw, vh, uvStartsAtTop: false, sourceTexelYNegative: false);
                    Vector4 d3d11NonMsaa = TutorialSpotlightCoach.ToShaderFocusUv(hole, vw, vh, uvStartsAtTop: true, sourceTexelYNegative: false);
                    Vector4 d3d11Flipped = TutorialSpotlightCoach.ToShaderFocusUv(hole, vw, vh, uvStartsAtTop: true, sourceTexelYNegative: true);

                    Assert.AreEqual(openGl, canonical, "Sobrecarga 3-args deve coincidir com o UV canônico bottom-up.");
                    Assert.AreEqual(openGl, d3d11NonMsaa, "RT blit não-MSAA em D3D11/DX12/Vulkan não deve sofrer double-flip.");

                    // Espelhamento vertical exato quando UNITY_UV_STARTS_AT_TOP && _MainTex_TexelSize.y < 0
                    Assert.AreEqual(openGl.x, d3d11Flipped.x, 1e-4f);
                    Assert.AreEqual(openGl.z, d3d11Flipped.z, 1e-4f);
                    Assert.AreEqual(1f - openGl.w, d3d11Flipped.y, 1e-4f, "yMin invertido deve corresponder a 1 - yMax canônico.");
                    Assert.AreEqual(1f - openGl.y, d3d11Flipped.w, 1e-4f, "yMax invertido deve corresponder a 1 - yMin canônico.");

                    // Round-trip exato nas 4 combinações de API
                    for (int m = 0; m < apiModes.Length; m++)
                    {
                        bool uvTop = apiModes[m].Item1;
                        bool negTexel = apiModes[m].Item2;
                        Vector4 uv = TutorialSpotlightCoach.ToShaderFocusUv(hole, vw, vh, uvTop, negTexel);

                        Assert.GreaterOrEqual(uv.x, 0f);
                        Assert.GreaterOrEqual(uv.y, 0f);
                        Assert.LessOrEqual(uv.z, 1f);
                        Assert.LessOrEqual(uv.w, 1f);
                        Assert.Greater(uv.z, uv.x);
                        Assert.Greater(uv.w, uv.y);

                        Rect roundTrip = TutorialSpotlightCoach.ShaderFocusUvToTopDownViewportRect(uv, vw, vh, uvTop, negTexel);
                        Assert.AreEqual(hole.xMin, roundTrip.xMin, 0.05f, $"Round-trip xMin falhou ({uvTop},{negTexel})");
                        Assert.AreEqual(hole.xMax, roundTrip.xMax, 0.05f, $"Round-trip xMax falhou ({uvTop},{negTexel})");
                        Assert.AreEqual(hole.yMin, roundTrip.yMin, 0.05f, $"Round-trip yMin falhou ({uvTop},{negTexel})");
                        Assert.AreEqual(hole.yMax, roundTrip.yMax, 0.05f, $"Round-trip yMax falhou ({uvTop},{negTexel})");
                    }
                }
            }

            // DEF-2: bordas degeneradas (x=vw, y=0, offscreen) e NaN jamais colapsam span < 0.004 ou propagam NaN
            var edgeCases = new (Rect Rect, float W, float H)[]
            {
                (new Rect(1920f, 0f, 0f, 0f), 1920f, 1080f),
                (new Rect(2000f, 100f, 100f, 100f), 1920f, 1080f),
                (new Rect(0f, 0f, 0f, 0f), 1920f, 1080f),
                (new Rect(100f, 100f, 200f, 100f), float.NaN, 1080f),
                (new Rect(float.NaN, float.PositiveInfinity, 50f, 50f), 1920f, float.NaN)
            };
            for (int e = 0; e < edgeCases.Length; e++)
            {
                for (int m = 0; m < apiModes.Length; m++)
                {
                    Vector4 uv = TutorialSpotlightCoach.ToShaderFocusUv(
                        edgeCases[e].Rect, edgeCases[e].W, edgeCases[e].H, apiModes[m].Item1, apiModes[m].Item2);
                    Assert.IsFalse(float.IsNaN(uv.x) || float.IsNaN(uv.y) || float.IsNaN(uv.z) || float.IsNaN(uv.w), $"UV NaN no edge case #{e}.");
                    Assert.GreaterOrEqual(uv.x, 0f);
                    Assert.GreaterOrEqual(uv.y, 0f);
                    Assert.LessOrEqual(uv.z, 1f);
                    Assert.LessOrEqual(uv.w, 1f);
                    Assert.GreaterOrEqual(uv.z - uv.x, 0.004f - 1e-5f, $"Span horizontal degenerado no edge case #{e}: {uv}.");
                    Assert.GreaterOrEqual(uv.w - uv.y, 0.004f - 1e-5f, $"Span vertical degenerado no edge case #{e}: {uv}.");
                }
            }
        }

        // =========================================================================
        // 6. TUT-3: CAPTURA URP NÃO-REENTRANTE (ZERO Camera.Render SÍNCRONO)
        // =========================================================================
        [Test]
        public void TutorialSpotlightCoach_EditModeAndHeadlessFallback_NeverThrowsAndUsesUrpSafeCapture()
        {
            var coach = new TutorialSpotlightCoach(blockOutside: false, dimAlpha: 0.62f);
            Assert.DoesNotThrow(() =>
            {
                coach.FocusRect(new Rect(40f, 40f, 320f, 140f), 8f);
                coach.SyncImmediate();
                coach.SetBackdropBlurOnly(true);
                coach.SyncImmediate();
                coach.ClearFocus();
                coach.DisposeBlurResources();
            });

            Assert.IsFalse(coach.IsCaptureArmed, "Em EditMode/após Dispose a câmera de captura não pode ficar armada.");
            Assert.IsFalse(coach.HasActiveSpotlight, "ClearFocus deve limpar o spotlight.");
            Assert.IsFalse(coach.HasCapturedBackdrop, "DisposeBlurResources deve limpar o estado de captura.");

            string coachPath = Path.Combine(Application.dataPath, "Scripts", "Presentation", "UI", "TutorialSpotlightCoach.cs");
            Assert.IsTrue(File.Exists(coachPath), "TutorialSpotlightCoach.cs deve existir no disco.");
            string coachSrc = File.ReadAllText(coachPath);
            StringAssert.DoesNotContain("_captureCam.Render(", coachSrc, "TutorialSpotlightCoach não pode chamar _captureCam.Render() de forma síncrona na URP.");
            StringAssert.Contains("RenderPipelineManager.endCameraRendering", coachSrc, "Captura deve usar hook não-reentrante endCameraRendering da URP.");
            StringAssert.Contains("CameraRenderType.Base", coachSrc, "Câmera de captura deve forçar CameraRenderType.Base.");
        }

        // =========================================================================
        // 7. TUT-4: DIMENSIONAMENTO DINÂMICO DE RT PRESERVANDO ASPECTO DA VIEWPORT
        // =========================================================================
        [Test]
        public void TutorialSpotlightDynamicRtSize_PreservesAspectRatioAcrossViewports_AndGuardsInvalidInputs()
        {
            var viewports = new[]
            {
                (1920f, 1080f), // 16:9 FHD
                (1280f, 720f),  // 16:9 HD
                (2560f, 1080f), // 21:9 Ultrawide
                (3440f, 1440f), // 21:9 UWQHD
                (1680f, 1050f), // 16:10
                (1024f, 768f),  // 4:3
                (1080f, 1920f), // 9:16 Portrait
                (7680f, 4320f)  // 8K Huge
            };

            for (int i = 0; i < viewports.Length; i++)
            {
                float vw = viewports[i].Item1;
                float vh = viewports[i].Item2;
                float vpAspect = vw / vh;

                Assert.IsTrue(TutorialSpotlightCoach.TryComputeBlurRtSize(vw, vh, out int compW, out int compH),
                    $"TryComputeBlurRtSize (composite) deve aceitar {vw}x{vh}.");
                AssertRtSizeValid(compW, compH, TutorialSpotlightCoach.MinBlurRtDimension, TutorialSpotlightCoach.MaxCompositeRtLongEdge, vpAspect, $"composite {vw}x{vh}");

                Assert.IsTrue(TutorialSpotlightCoach.TryComputeBlurRtSize(
                    vw, vh, 0.25f, TutorialSpotlightCoach.MinBlurRtDimension, TutorialSpotlightCoach.MaxCaptureRtLongEdge, out int capW, out int capH),
                    $"TryComputeBlurRtSize (capture) deve aceitar {vw}x{vh}.");
                AssertRtSizeValid(capW, capH, TutorialSpotlightCoach.MinBlurRtDimension, TutorialSpotlightCoach.MaxCaptureRtLongEdge, vpAspect, $"capture {vw}x{vh}");

                Assert.IsTrue(TutorialSpotlightCoach.TryComputeBlurRtSize(
                    vw, vh, 0.125f, TutorialSpotlightCoach.MinBlurRtDimension, TutorialSpotlightCoach.MaxBlurRtLongEdge, out int blurW, out int blurH),
                    $"TryComputeBlurRtSize (blur) deve aceitar {vw}x{vh}.");
                AssertRtSizeValid(blurW, blurH, TutorialSpotlightCoach.MinBlurRtDimension, TutorialSpotlightCoach.MaxBlurRtLongEdge, vpAspect, $"blur {vw}x{vh}");
            }

            // Entradas inválidas jamais produzem RTs degenerados
            AssertInvalidRtSize(0f, 1080f, 0.5f);
            AssertInvalidRtSize(1920f, 0f, 0.5f);
            AssertInvalidRtSize(-10f, 1080f, 0.5f);
            AssertInvalidRtSize(1920f, -10f, 0.5f);
            AssertInvalidRtSize(float.NaN, 1080f, 0.5f);
            AssertInvalidRtSize(1920f, float.NaN, 0.5f);
            AssertInvalidRtSize(float.PositiveInfinity, 1080f, 0.5f);
            AssertInvalidRtSize(1920f, float.NegativeInfinity, 0.5f);
            AssertInvalidRtSize(1920f, 1080f, 0f);
            AssertInvalidRtSize(1920f, 1080f, -0.5f);
            AssertInvalidRtSize(1920f, 1080f, float.NaN);
            AssertInvalidRtSize(1920f, 1080f, float.PositiveInfinity);

            // DEF-3: limites ímpares customizados continuam retornando dimensões pares e produto extremo não sofre overflow para NaN
            Assert.IsTrue(TutorialSpotlightCoach.TryComputeBlurRtSize(1920f, 1080f, 0.5f, 65, 511, out int oddW, out int oddH));
            Assert.AreEqual(0, oddW % 2, "Largura deve ser par mesmo com limites customizados ímpares.");
            Assert.AreEqual(0, oddH % 2, "Altura deve ser par mesmo com limites customizados ímpares.");
            Assert.GreaterOrEqual(oddW, 65);
            Assert.LessOrEqual(oddW, 511);

            Assert.IsTrue(TutorialSpotlightCoach.TryComputeBlurRtSize(10000f, 50f, 0.5f, 65, 511, out int oddExtW, out int oddExtH));
            Assert.AreEqual(0, oddExtW % 2);
            Assert.AreEqual(0, oddExtH % 2);
            Assert.GreaterOrEqual(oddExtH, 65);
            Assert.LessOrEqual(oddExtW, 511);

            Assert.IsTrue(TutorialSpotlightCoach.TryComputeBlurRtSize(1e38f, 1080f, 100f, 64, 1024, out int hugeW, out int hugeH));
            Assert.AreEqual(1024, hugeW, "Cálculo em double deve preservar teto 1024 sem overflow float -> NaN.");
            Assert.AreEqual(64, hugeH, "Cálculo em double deve preservar piso 64 sem colapsar largura.");
        }

        private static void AssertRtSizeValid(int w, int h, int minDim, int maxLongEdge, float expectedAspect, string label)
        {
            Assert.AreEqual(0, w % 2, $"Largura do RT deve ser par ({label}: {w}x{h}).");
            Assert.AreEqual(0, h % 2, $"Altura do RT deve ser par ({label}: {w}x{h}).");
            Assert.GreaterOrEqual(w, minDim, $"Largura abaixo do mínimo ({label}: {w}x{h}).");
            Assert.GreaterOrEqual(h, minDim, $"Altura abaixo do mínimo ({label}: {w}x{h}).");
            Assert.LessOrEqual(w, maxLongEdge, $"Largura acima do teto ({label}: {w}x{h}).");
            Assert.LessOrEqual(h, maxLongEdge, $"Altura acima do teto ({label}: {w}x{h}).");

            float rtAspect = (float)w / h;
            float relError = Mathf.Abs(rtAspect - expectedAspect) / expectedAspect;
            Assert.LessOrEqual(relError, 0.02f, $"Erro de proporção > 2% ({label}: rt={w}x{h} [{rtAspect:F4}] vs vp [{expectedAspect:F4}]).");
        }

        private static void AssertInvalidRtSize(float vw, float vh, float scale)
        {
            bool ok = TutorialSpotlightCoach.TryComputeBlurRtSize(
                vw, vh, scale, TutorialSpotlightCoach.MinBlurRtDimension, TutorialSpotlightCoach.MaxCompositeRtLongEdge, out int w, out int h);
            Assert.IsFalse(ok, $"Entrada inválida ({vw}, {vh}, scale={scale}) deve retornar false.");
            Assert.AreEqual(0, w);
            Assert.AreEqual(0, h);
        }

        // =========================================================================
        // 8. TUT-5: PARTNER AI TUTORIAL OVERLAY MIGRADO PARA UI TOOLKIT AAA
        // =========================================================================
        [Test]
        public void PartnerAiTutorialOverlay_UsesAaaUiToolkitAndSpotlightCoach_WithZeroLegacyUgui()
        {
            PartyUiInputGate.ResetForTests();
            UIInputBlocker.ResetForTests();
            var host = new GameObject("PartnerAiTutorialAaaTestHost");
            try
            {
                var overlay = host.AddComponent<PartnerAiTutorialOverlay>();
                overlay.Build(host.transform);

                Assert.IsTrue(overlay.UsesUiToolkit, "PartnerAiTutorialOverlay deve rodar 100% em UI Toolkit.");
                Assert.IsNotNull(overlay.Document, "UIDocument dedicado deve ser criado no objeto filho.");
                Assert.IsNotNull(overlay.PanelSettings, "PanelSettings dedicado deve estar configurado.");
                Assert.AreEqual(PartnerAiTutorialOverlay.SortingOrder, overlay.PanelSettings.sortingOrder, "SortingOrder deve permanecer 290.");
                Assert.IsNotNull(overlay.SpotlightCoach, "TutorialSpotlightCoach unificado deve estar acoplado.");
                Assert.IsFalse(overlay.SpotlightCoach.BlockOutside, "Tutorial da Party deve permanecer não-bloqueante.");

                Assert.IsNotNull(overlay.CardElement);
                Assert.IsTrue(overlay.CardElement.ClassListContains("pd-has-art-bg"), "Cartão deve usar TutorialAaaTheme.ApplyModalFrame.");
                Assert.IsTrue(overlay.CardElement.ClassListContains(CosmicThemeApplier.SkipClass));
                Assert.IsTrue(overlay.CardElement.ClassListContains(SolidTextBackdrop.SkipClass));

                Assert.IsNotNull(overlay.SkipButton);
                Assert.IsNotNull(overlay.NextButton);
                Assert.IsTrue(overlay.SkipButton.ClassListContains("pd-has-art-bg"));
                Assert.IsTrue(overlay.NextButton.ClassListContains("pd-has-art-bg"));
                Assert.IsFalse(overlay.SkipButton.focusable, "Botão Pular não deve roubar foco do teclado.");
                Assert.IsFalse(overlay.NextButton.focusable, "Botão Próximo não deve roubar foco do teclado.");

                // Zero componentes legados uGUI na hierarquia
                Assert.AreEqual(0, host.GetComponentsInChildren<Canvas>(true).Length, "Não deve existir nenhum Canvas uGUI legado.");
                Assert.AreEqual(0, host.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Length, "Não deve existir nenhum Graphic uGUI legado.");

                int nextCount = 0;
                int skipCount = 0;
                overlay.NextClicked += () => nextCount++;
                overlay.SkipClicked += () => skipCount++;

                for (int i = 0; i < PartnerAiTutorialFlow.StepCount; i++)
                {
                    var step = PartnerAiTutorialOverlay.GetStep(i);
                    overlay.ShowStep(i);

                    Assert.IsTrue(overlay.IsOpen, $"Passo {i} deve abrir o overlay.");
                    Assert.IsTrue(PartnerAiTutorialOverlay.AnyOpen, $"AnyOpen deve ficar true no passo {i}.");
                    Assert.AreEqual(i, overlay.CurrentStep);
                    Assert.IsFalse(PartyUiInputGate.IsBlocking, $"Passo {i} jamais pode travar PartyUiInputGate.");
                    Assert.IsFalse(UIInputBlocker.IsModalOpen, $"Passo {i} jamais pode travar UIInputBlocker.IsModalOpen.");
                    Assert.AreEqual(step.Keys.Length, overlay.KeysRowElement.childCount, $"Passo {i} deve renderizar todos os keycaps.");

                    overlay.ApplyAnim(2f);
                    Assert.AreEqual(1f, overlay.CardElement.style.opacity.value, 1e-3f, $"ApplyAnim(2f) deve concluir opacidade em 1 no passo {i}.");
                    Assert.AreEqual(StyleKeyword.Auto, overlay.CardElement.style.height.keyword, "Altura do card deve respeitar maxHeight via Auto.");
                    Assert.Greater(overlay.CardElement.style.maxHeight.value.value, 0f, "Relayout deve aplicar teto explícito em style.maxHeight.");
                }

                overlay.TriggerNextForTests();
                overlay.TriggerSkipForTests();
                Assert.AreEqual(1, nextCount, "NextClicked deve disparar via botão UI Toolkit.");
                Assert.AreEqual(1, skipCount, "SkipClicked deve disparar via botão UI Toolkit.");

                overlay.Hide();
                Assert.IsFalse(overlay.IsOpen);
                Assert.IsFalse(PartnerAiTutorialOverlay.AnyOpen);
                Assert.AreEqual(-1, overlay.CurrentStep);
                Assert.IsFalse(overlay.SpotlightCoach.HasActiveSpotlight);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                PartyUiInputGate.ResetForTests();
                UIInputBlocker.ResetForTests();
            }
        }

        [Test]
        public void PartnerAiTutorialOverlay_LayoutAndSpotlight_NeverOverlapCardOrLeaveViewport_AcrossAllSteps()
        {
            // 1) Resoluções padrão: todos os passos 0..5 mantêm spotlight ativo com 0% de sobreposição
            var standardResolutions = new[]
            {
                (1024f, 768f), (1280f, 720f), (1366f, 768f), (1680f, 1050f),
                (1920f, 1080f), (2560f, 1080f), (3440f, 1440f), (3840f, 2160f)
            };

            // Garante folga >= +29px com PartnerAiControlPanel acoplado à esquerda (xMax = 1351 em 1920x1080)
            Rect card1080 = PartnerAiTutorialOverlay.ComputeCardRect(1920f, 1080f, 0f);
            Assert.GreaterOrEqual(card1080.xMin, 1380f - 0.1f, "Cartão em 1920x1080 deve manter >= 29px de folga do painel da IA (xMax=1351).");

            for (int r = 0; r < standardResolutions.Length; r++)
            {
                float vw = standardResolutions[r].Item1;
                float vh = standardResolutions[r].Item2;

                for (int step = 0; step < PartnerAiTutorialFlow.StepCount; step++)
                {
                    PartnerAiTutorialOverlay.ComputeStepLayout(
                        step, vw, vh, 0f,
                        out Rect cardRect,
                        out bool hasSpot,
                        out Rect rawSpot,
                        out _);

                    Assert.GreaterOrEqual(cardRect.xMin, 0f, $"Card xMin fora em passo {step} @ {vw}x{vh}");
                    Assert.GreaterOrEqual(cardRect.yMin, 0f, $"Card yMin fora em passo {step} @ {vw}x{vh}");
                    Assert.LessOrEqual(cardRect.xMax, vw, $"Card xMax fora em passo {step} @ {vw}x{vh}");
                    Assert.LessOrEqual(cardRect.yMax, vh, $"Card yMax fora em passo {step} @ {vw}x{vh}");

                    if (step < PartnerAiTutorialFlow.StepCount - 1)
                    {
                        Assert.IsTrue(hasSpot, $"Passo {step} deve possuir foco spotlight em {vw}x{vh}.");
                        Rect hole = TutorialSpotlightCoach.ClampSpotlightRect(
                            TutorialSpotlightCoach.ExpandRect(rawSpot, PartnerAiTutorialOverlay.SpotlightPadding),
                            vw,
                            vh);

                        Assert.GreaterOrEqual(hole.xMin, 0f);
                        Assert.GreaterOrEqual(hole.yMin, 0f);
                        Assert.LessOrEqual(hole.xMax, vw);
                        Assert.LessOrEqual(hole.yMax, vh);
                        Assert.IsFalse(rawSpot.Overlaps(cardRect), $"Spotlight sobrepôs o cartão no passo {step} @ {vw}x{vh}: spot={rawSpot}, card={cardRect}");
                        Assert.IsFalse(hole.Overlaps(cardRect), $"Spotlight expandido sobrepôs o cartão no passo {step} @ {vw}x{vh}: hole={hole}, card={cardRect}");

                        var placement = TutorialSpotlightCoach.ComputePointerPlacement(hole, cardRect, vw, vh);
                        Assert.IsFalse(placement.Bounds.Overlaps(cardRect),
                            $"Ponteiro holográfico sobrepôs o cartão no passo {step} @ {vw}x{vh}: ptr={placement.Bounds}, card={cardRect}");
                        Assert.IsFalse(placement.Bounds.Overlaps(hole),
                            $"Ponteiro holográfico sobrepôs o recorte spotlight no passo {step} @ {vw}x{vh}: ptr={placement.Bounds}, hole={hole}");
                        Assert.GreaterOrEqual(placement.Bounds.xMin, 0f);
                        Assert.GreaterOrEqual(placement.Bounds.yMin, 0f);
                        Assert.LessOrEqual(placement.Bounds.xMax, vw);
                        Assert.LessOrEqual(placement.Bounds.yMax, vh);
                    }
                    else
                    {
                        Assert.IsFalse(hasSpot, "Passo final (resumo de afinidade) usa backdrop blur sutil sem furo spotlight.");
                    }
                }
            }

            // 2) B2: estresse em viewports estreitas (640x480, 800x600, portrait) com rightInset até 300px e passos fora da faixa
            var stressResolutions = new[] { (640f, 480f), (800f, 600f), (1280f, 720f), (1080f, 1920f) };
            float[] stressInsets = new[] { 0f, 40f, 120f, 300f };
            int[] stressSteps = new[] { -5, 0, 1, 2, 3, 4, 5, 6, 99 };
            for (int r = 0; r < stressResolutions.Length; r++)
            {
                float vw = stressResolutions[r].Item1;
                float vh = stressResolutions[r].Item2;
                for (int ins = 0; ins < stressInsets.Length; ins++)
                {
                    for (int si = 0; si < stressSteps.Length; si++)
                    {
                        PartnerAiTutorialOverlay.ComputeStepLayout(
                            stressSteps[si], vw, vh, stressInsets[ins],
                            out Rect cardRect, out bool hasSpot, out Rect rawSpot, out _);

                        Assert.IsFalse(float.IsNaN(cardRect.x) || float.IsNaN(cardRect.y) || float.IsNaN(cardRect.width) || float.IsNaN(cardRect.height));
                        Assert.Greater(cardRect.width, 0f);
                        Assert.Greater(cardRect.height, 0f);
                        Assert.GreaterOrEqual(cardRect.xMin, 0f);
                        Assert.GreaterOrEqual(cardRect.yMin, 0f);
                        Assert.LessOrEqual(cardRect.xMax, vw);
                        Assert.LessOrEqual(cardRect.yMax, vh);

                        if (hasSpot)
                        {
                            Rect hole = TutorialSpotlightCoach.ClampSpotlightRect(
                                TutorialSpotlightCoach.ExpandRect(rawSpot, PartnerAiTutorialOverlay.SpotlightPadding),
                                vw, vh);
                            var ptr = TutorialSpotlightCoach.ComputePointerPlacement(hole, cardRect, vw, vh);
                            Assert.IsFalse(hole.Overlaps(cardRect), $"Overlap hole/card @ {vw}x{vh} inset={stressInsets[ins]} step={stressSteps[si]}");
                            Assert.IsFalse(ptr.Bounds.Overlaps(cardRect), $"Overlap ptr/card @ {vw}x{vh} inset={stressInsets[ins]} step={stressSteps[si]}");
                            Assert.IsFalse(ptr.Bounds.Overlaps(hole), $"Overlap ptr/hole @ {vw}x{vh} inset={stressInsets[ins]} step={stressSteps[si]}");
                        }
                    }
                }
            }

            // 3) B2: viewports degeneradas (0x0, -100x-100, NaN) jamais geram NaN ou dimensões negativas
            var badViewports = new[] { (0f, 0f), (-100f, -100f), (float.NaN, 1080f), (1920f, float.NaN), (float.NaN, float.NaN) };
            for (int b = 0; b < badViewports.Length; b++)
            {
                Rect clamped = TutorialSpotlightCoach.ClampSpotlightRect(new Rect(10f, 10f, 100f, 100f), badViewports[b].Item1, badViewports[b].Item2);
                Assert.IsFalse(float.IsNaN(clamped.x) || float.IsNaN(clamped.y) || float.IsNaN(clamped.width) || float.IsNaN(clamped.height));
                Assert.Greater(clamped.width, 0f, $"ClampSpotlightRect deve retornar largura positiva em {badViewports[b]}.");
                Assert.Greater(clamped.height, 0f, $"ClampSpotlightRect deve retornar altura positiva em {badViewports[b]}.");

                PartnerAiTutorialOverlay.ComputeStepLayout(
                    2, badViewports[b].Item1, badViewports[b].Item2, float.NaN,
                    out Rect cardRect, out bool hasSpot, out Rect rawSpot, out _);
                Assert.IsFalse(float.IsNaN(cardRect.x) || float.IsNaN(cardRect.y) || float.IsNaN(cardRect.width) || float.IsNaN(cardRect.height));
                Assert.Greater(cardRect.width, 0f);
                Assert.Greater(cardRect.height, 0f);
                if (hasSpot)
                {
                    Assert.IsFalse(float.IsNaN(rawSpot.x) || float.IsNaN(rawSpot.y) || float.IsNaN(rawSpot.width) || float.IsNaN(rawSpot.height));
                    Assert.Greater(rawSpot.width, 0f);
                    Assert.Greater(rawSpot.height, 0f);
                }
            }
        }

        [Test]
        public void PartnerAiTutorialOverlay_SourceHasZeroLegacyUguiImportsOrTypes()
        {
            string path = Path.Combine(Application.dataPath, "Scripts", "Presentation", "Party", "PartnerAiTutorialOverlay.cs");
            Assert.IsTrue(File.Exists(path), "PartnerAiTutorialOverlay.cs deve existir no disco.");
            string src = File.ReadAllText(path);

            StringAssert.Contains("using UnityEngine.UIElements;", src);
            StringAssert.Contains("TutorialAaaTheme", src);
            StringAssert.Contains("TutorialSpotlightCoach", src);

            StringAssert.DoesNotContain("using UnityEngine.UI;", src);
            StringAssert.DoesNotContain("UnityEngine.EventSystems", src);
            StringAssert.DoesNotContain("CanvasScaler", src);
            StringAssert.DoesNotContain("GraphicRaycaster", src);
            StringAssert.DoesNotContain("RawImage", src);
            StringAssert.DoesNotContain("HorizontalLayoutGroup", src);
            StringAssert.DoesNotContain("PartyUiKit.", src);
        }

        // =========================================================================
        // 9. RESOLVE TARGET SCENE FOR SESSION: ÁUREA-NEXO & HANGAR 360°
        // =========================================================================
        [Test]
        public void ResolveTargetSceneForSession_ExplicitAureaNexoAndHangar360_ReturnCanonicalScenesAndLoadingArt()
        {
            string[] aureaInputs = new[] { AureaNexoWorldData.SceneName, "  scene_aureanexo  " };
            for (int i = 0; i < aureaInputs.Length; i++)
            {
                var session = new GameSession(401 + i)
                {
                    CurrentSaveSceneName = aureaInputs[i]
                };
                bool resolved = GameBootstrapController.ResolveTargetSceneForSession(session, out string targetScene, out string loadingMapId);
                Assert.IsTrue(resolved, $"Scene_AureaNexo explícita ('{aureaInputs[i]}') deve resolver.");
                Assert.AreEqual(AureaNexoWorldData.SceneName, targetScene);
                Assert.AreEqual(AureaNexoWorldData.MapLoadingId, loadingMapId);
                Assert.AreNotEqual("mothership_hub", loadingMapId);

                var meta = MapTransitionLoadingController.GetMetadataForMap(loadingMapId);
                Assert.AreEqual(AureaNexoWorldData.MapLoadingId, meta.MapId);
                Assert.AreEqual("Textures/UI/Loading/loading_aurea_nexo", meta.BackgroundResourcePath);
                Assert.IsNotNull(Resources.Load<Texture2D>(meta.BackgroundResourcePath),
                    "Arte de loading de Áurea-Nexo deve carregar de Resources.");
            }

            string[] hangarInputs = new[] { HangarInteriorGridData.SceneName, "  scene_hangar_360  " };
            for (int i = 0; i < hangarInputs.Length; i++)
            {
                var session = new GameSession(501 + i)
                {
                    CurrentSaveSceneName = hangarInputs[i]
                };
                bool resolved = GameBootstrapController.ResolveTargetSceneForSession(session, out string targetScene, out string loadingMapId);
                Assert.IsTrue(resolved, $"Scene_Hangar_360 explícita ('{hangarInputs[i]}') deve resolver.");
                Assert.AreEqual(HangarInteriorGridData.SceneName, targetScene);
                Assert.AreEqual(HangarInteriorGridData.LoadingMapId, loadingMapId);
                Assert.AreNotEqual("mothership_hub", loadingMapId);

                var meta = MapTransitionLoadingController.GetMetadataForMap(loadingMapId);
                Assert.AreEqual(HangarInteriorGridData.LoadingMapId, meta.MapId);
                Assert.AreEqual("Textures/UI/Hangar/hangar_360_banner_art", meta.BackgroundResourcePath);
                Assert.IsNotNull(Resources.Load<Texture2D>(meta.BackgroundResourcePath),
                    "Arte de loading do Hangar 360° deve carregar de Resources.");
            }
        }

        [Test]
        public void ResolveTargetSceneForSession_LegacyLabelsAndCollisionGuards_RouteCorrectlyWithoutMisrouting()
        {
            // 1) Saves legados de Áurea-Nexo (mesmo com IsInsideMotherShip == true e sem CurrentSaveSceneName)
            string[] aureaLabels = new[]
            {
                AureaNexoWorldData.ConfederatedPlanetNamePt + " · Áurea-Nexo",
                "Áurea-Nexo · Cidade Estelar",
                "Áurea Nexo",
                "ÁUREA NEXO",
                "Aurea-Nexo · Capital City",
                "Aurea Nexo",
                AureaNexoWorldData.ConfederatedPlanetNameEn
            };
            for (int i = 0; i < aureaLabels.Length; i++)
            {
                var session = new GameSession(601 + i);
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);
                session.Journey.CurrentStage = PlayerJourneyStage.MotherShipHub;
                session.CurrentSaveSceneName = "";
                session.CurrentSaveLocationLabel = aureaLabels[i];

                bool resolved = GameBootstrapController.ResolveTargetSceneForSession(session, out string targetScene, out string loadingMapId);
                Assert.IsTrue(resolved, $"Label legado de Áurea-Nexo ('{aureaLabels[i]}') deve resolver.");
                Assert.AreEqual(AureaNexoWorldData.SceneName, targetScene);
                Assert.AreEqual(AureaNexoWorldData.MapLoadingId, loadingMapId);
            }

            // 2) Saves legados do Hangar 360° (mesmo com IsInsideMotherShip == true ao entrar pelo elevador da Nave-Mãe)
            string[] hangarLabels = new[]
            {
                "Hangar Espacial 360°",
                "Hangar 360°",
                "360° Space Hangar",
                "Hangar das Naves",
                "Ship Hangar"
            };
            for (int i = 0; i < hangarLabels.Length; i++)
            {
                var session = new GameSession(701 + i);
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level2_EngineRoom);
                session.Journey.CurrentStage = PlayerJourneyStage.MotherShipHub;
                session.CurrentSaveSceneName = "";
                session.CurrentSaveLocationLabel = hangarLabels[i];

                bool resolved = GameBootstrapController.ResolveTargetSceneForSession(session, out string targetScene, out string loadingMapId);
                Assert.IsTrue(resolved, $"Label legado do Hangar 360° ('{hangarLabels[i]}') deve resolver.");
                Assert.AreEqual(HangarInteriorGridData.SceneName, targetScene);
                Assert.AreEqual(HangarInteriorGridData.LoadingMapId, loadingMapId);
            }

            // 3) Guarda anti-colisão: "Hangar Orbital" em Terra Nova NÃO pode ser sequestrado por Scene_Hangar_360
            var terraNovaSession = new GameSession(801);
            terraNovaSession.Journey.CurrentStage = PlayerJourneyStage.ConqueredPlanetBase;
            terraNovaSession.Journey.FirstPlanetConquered = true;
            terraNovaSession.CurrentSaveSceneName = "";
            terraNovaSession.CurrentSaveLocationLabel = "Base — Terra Nova · Hangar Orbital";
            Assert.IsFalse(
                GameBootstrapController.ResolveTargetSceneForSession(terraNovaSession, out string tnScene, out _),
                $"Terra Nova com 'Hangar Orbital' não pode rotear para Scene_Hangar_360 (recebeu '{tnScene}').");

            // 4) Não-regressão: Scene_MotherShip_Base, PlanetDiscover e sessão nula
            var shipSession = new GameSession(802) { CurrentSaveSceneName = "Scene_MotherShip_Base" };
            Assert.IsTrue(GameBootstrapController.ResolveTargetSceneForSession(shipSession, out string shipScene, out string shipMap));
            Assert.AreEqual("Scene_MotherShip_Base", shipScene);
            Assert.AreEqual("mothership_hub", shipMap);

            var pdSession = new GameSession(803) { CurrentSaveSceneName = "PlanetDiscover" };
            Assert.IsFalse(GameBootstrapController.ResolveTargetSceneForSession(pdSession, out _, out _));

            Assert.IsFalse(GameBootstrapController.ResolveTargetSceneForSession(null, out string nullScene, out string nullMap));
            Assert.IsNull(nullScene);
            Assert.AreEqual("mothership_hub", nullMap);
        }
    }
}
