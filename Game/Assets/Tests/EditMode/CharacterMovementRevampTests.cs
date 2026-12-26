using System;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Regressao completa da revisao de movimentacao, bloqueio de input, animacao,
    /// padrao multi-cena (14 controladores fora de Khar-Dun), mascaras faciais (18)
    /// e shader PD_ModularBodyPBR.
    /// </summary>
    [TestFixture]
    public sealed class CharacterMovementRevampTests
    {
        private static readonly string[] NonKharDunControllers =
        {
            "AureaNexo/AureaNexoRuntimeController.cs",
            "CoracaoAnu/CoracaoAnuRuntimeController.cs",
            "CoracaoAnu/PortoLivreAnuRuntimeController.cs",
            "Dream/DreamWorldSceneRuntimeController.cs",
            "EclipsePerpetuo/EclipsePerpetuoRuntimeController.cs",
            "FendaDestrocos/FendaDestrocosRuntimeController.cs",
            "FerrumIX/FerrumIXRuntimeController.cs",
            "HangarInteriorRuntimeController.cs",
            "MarDeNevoa/MarDeNevoaRuntimeController.cs",
            "MiragemDeVidro/MiragemRuntimeController.cs",
            "MotherShipInteriorRuntimeController.cs",
            "NoZero/NoZeroRuntimeController.cs",
            "SelvaVyr/SelvaVyrRuntimeController.cs",
            "VaelMora/VaelMoraSceneRuntimeController.cs"
        };

        private static readonly string[] All18FaceMaskRelativePaths =
        {
            "Resources/Models/Characters/Avatars/Textures/Avatar_F01_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_F02_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_F03_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_F04_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_F05_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_F06_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_F07_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_M01_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_M02_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_M03_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_M04_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_M05_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_M06_face_mask.png",
            "Resources/Models/Characters/Avatars/Textures/Avatar_M07_face_mask.png",
            "Resources/Models/Characters/Classes/Textures/Class_17_TecelaNeon_face_mask.png",
            "Resources/Models/Characters/Legendaries/Textures/Legendary_09_DarianLocke_face_mask.png",
            "Resources/Textures/HeroPBR_V2/hero_female_v2_face_mask.png",
            "Resources/Textures/HeroPBR_V2/hero_male_v2_face_mask.png"
        };

        private static string ResolveGameAssetsRoot()
        {
            string dataPath = Application.dataPath;
            if (!string.IsNullOrEmpty(dataPath) &&
                Directory.Exists(Path.Combine(dataPath, "Scripts", "Presentation")))
            {
                return dataPath;
            }

            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                string dir = starts[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts", "Presentation")))
                        return candidate;
                    var parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not resolve Game/Assets root directory.");
            return string.Empty;
        }

        [Test]
        public void UIInputGateState_SwallowUntilRelease_ExpiresAfterMaxSecondsAndTwoFrames()
        {
            var g = new UIInputGateState();
            const float start = 1.0f;
            g.RequestSwallow(10, start, pointerHeld: true, seconds: 0.15f, swallowKeys: true);

            // Antes do limite de seguranca: continua travando enquanto soltura nao chega.
            Assert.IsTrue(g.IsSwallowing(11, start + 0.5f));
            Assert.IsTrue(g.IsSwallowing(11, start + UIInputGateState.MaxSwallowReleaseSeconds + 0.1f),
                "Exige >= 2 frames decorridos para expirar swallowUntilRelease.");

            // Com >= 2 frames decorridos e tempo >= MaxSwallowReleaseSeconds, destrava automaticamente.
            Assert.IsFalse(g.IsSwallowing(12, start + UIInputGateState.MaxSwallowReleaseSeconds + 0.1f),
                "Swallow preso por soltura perdida deve expirar apos MaxSwallowReleaseSeconds e >= 2 frames.");
        }

        [Test]
        public void UIInputGateState_ClosedWhileHeld_StillWaitsForReleasePlusOneFrame()
        {
            var g = new UIInputGateState();
            g.Set("modal_teste", true, 10, 5.0f, pointerHeld: true);
            g.Set("modal_teste", false, 20, 5.0f, pointerHeld: true);

            // Enquanto o botao segue segurado dentro do timeout, continua bloqueado.
            Assert.IsTrue(g.IsWorldPointerBlocked(21, 5.10f, false, held: true, overUi: false));
            Assert.IsTrue(g.IsWorldPointerBlocked(22, 5.25f, false, held: true, overUi: false));

            // Ao soltar no frame 23, segura +1 frame (frame 24) e libera no frame 25.
            Assert.IsTrue(g.IsWorldPointerBlocked(23, 5.30f, false, held: false, overUi: false));
            Assert.IsTrue(g.IsWorldPointerBlocked(24, 5.31f, false, held: false, overUi: false));
            Assert.IsFalse(g.IsWorldPointerBlocked(25, 5.32f, false, held: false, overUi: false));
        }

        [Test]
        public void UIInputGateState_ResetTransientSwallow_ClearsSwallowWithoutClearingActiveModals()
        {
            var g = new UIInputGateState();
            g.Open("inventario");
            g.SetSoft("mapa", true, 10, 2.0f, pointerHeld: false);
            g.RequestSwallow(10, 2.0f, pointerHeld: true, seconds: 0.5f, swallowKeys: true);
            Assert.IsTrue(g.IsSwallowing(11, 2.05f));

            g.ResetTransientSwallow();

            Assert.IsFalse(g.IsSwallowing(12, 2.06f), "Swallow transitorio deve ser limpo imediatamente.");
            Assert.IsTrue(g.IsModalOpen, "Modal duro ativo nao pode ser apagado.");
            Assert.IsTrue(g.IsOpenBy("inventario"));
            Assert.IsTrue(g.IsSoftMenuOpen, "Menu mole ativo nao pode ser apagado.");
            Assert.IsTrue(g.IsWorldPointerBlocked(12, 2.06f, true, true, false));
        }

        [Test]
        public void HeroRuntimeSpawnAndLocomotion_TryMoveWithSlide_UsesAngularSidestepOnDiagonalBarrier()
        {
            Vector3 origin = Vector3.zero;
            Vector3 delta = new Vector3(1.0f, 0f, 1.0f);
            float requestedFlatLen = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);

            // Barreira diagonal x + z >= 0.9 bloqueia (1,1), (1,0), (0,1) e +-28 deg; apenas +-52 deg passa.
            HeroRuntimeSpawnAndLocomotion.WalkableQuery diagonalWall = (Vector3 pt, out float gy) =>
            {
                gy = 0f;
                return (pt.x + pt.z) < 0.9f;
            };

            Assert.IsFalse(diagonalWall(origin + delta, out _));
            Assert.IsFalse(diagonalWall(origin + new Vector3(delta.x, 0f, 0f), out _));
            Assert.IsFalse(diagonalWall(origin + new Vector3(0f, 0f, delta.z), out _));

            bool moved = HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(
                origin, delta, diagonalWall, out Vector3 nextPos, out float groundY);

            Assert.IsTrue(moved, "Fallback angular deve contornar barreira diagonal.");
            Assert.AreEqual(0f, groundY, 1e-4f);
            Assert.Less(nextPos.x + nextPos.z, 0.9f);
            float stepFlatLen = Mathf.Sqrt(nextPos.x * nextPos.x + nextPos.z * nextPos.z);
            Assert.Greater(stepFlatLen, 0.1f);
            Assert.LessOrEqual(stepFlatLen, requestedFlatLen + 1e-4f, "Sidestep angular nao pode inflar velocidade.");
        }

        [Test]
        public void HeroRuntimeSpawnAndLocomotion_TryMoveWithSlide_HandlesNonFinitePosAndDelta()
        {
            HeroRuntimeSpawnAndLocomotion.WalkableQuery alwaysOpen = (Vector3 pt, out float gy) =>
            {
                gy = 0f;
                return true;
            };

            Assert.IsFalse(HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(
                new Vector3(float.NaN, 0f, 0f), Vector3.forward, alwaysOpen, out _, out _));
            Assert.IsFalse(HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(
                new Vector3(0f, float.PositiveInfinity, 0f), Vector3.forward, alwaysOpen, out _, out _));
            Assert.IsFalse(HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(
                Vector3.zero, new Vector3(float.NaN, 0f, 1f), alwaysOpen, out _, out _));
            Assert.IsFalse(HeroRuntimeSpawnAndLocomotion.TryMoveWithSlide(
                Vector3.zero, new Vector3(0f, 0f, float.NegativeInfinity), alwaysOpen, out _, out _));

            Assert.IsFalse(HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                new Vector3(float.NaN, 0f, 0f), alwaysOpen, out _, out _, 24f));
        }

        [Test]
        public void HeroRuntimeSpawnAndLocomotion_SnapToNearestWalkable_WideRadiusRecoversBeyond10m()
        {
            Vector3 targetCenter = new Vector3(14.5f, 2.0f, 0f);
            HeroRuntimeSpawnAndLocomotion.WalkableQuery islandQuery = (Vector3 pt, out float gy) =>
            {
                gy = targetCenter.y;
                float dx = pt.x - targetCenter.x;
                float dz = pt.z - targetCenter.z;
                return (dx * dx + dz * dz) <= 1.5f * 1.5f;
            };

            bool foundShort = HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                Vector3.zero, islandQuery, out _, out _, 9.6f);
            Assert.IsFalse(foundShort, "Raio 9.6m nao deve alcancar ilha a 14.5m.");

            bool foundWide = HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                Vector3.zero, islandQuery, out Vector3 snapped, out float groundY, 24.0f);
            Assert.IsTrue(foundWide, "Raio amplo de 24m deve recuperar ponto andavel alem de 10m.");
            Assert.AreEqual(targetCenter.y, groundY, 1e-4f);
            Assert.Greater(Mathf.Sqrt(snapped.x * snapped.x + snapped.z * snapped.z), 10.0f);
        }

        [Test]
        public void CharacterCollisionSweep_SourceContract_SupportsCornerEscapeWithoutEnteringNewColliders()
        {
            string path = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation", "CharacterCollisionSweep.cs");
            string src = File.ReadAllText(path);

            Assert.IsTrue(src.Contains("FromBlockingFlags"));
            Assert.IsTrue(src.Contains("ToBlockingFlags"));
            Assert.IsTrue(src.Contains("IsFiniteXZ"));
            Assert.IsTrue(src.Contains("ComputeOverlapPenetrationXZ"));
            Assert.IsTrue(src.Contains("ComputeEscapeDirectionFromBoundsXZ"));
            Assert.IsTrue(src.Contains("public static bool TryGetOverlapEscapeDirectionXZ("));
            Assert.IsTrue(src.Contains("if (!wasBlockingFrom) return true;"), "Nao pode entrar em collider novo ao escapar.");
            Assert.IsTrue(src.Contains("sumPenTo < sumPenFrom - 1e-4f"));
            Assert.IsTrue(src.Contains("allFurtherFromCenter"));
            Assert.IsTrue(src.Contains("escapeSum.normalized"));
        }

        [Test]
        public void InputGating_SourceContract_EnforcesListenReset_HiddenTextFieldFilter_AndLifecycleCleanup()
        {
            string pres = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation");

            string gib = File.ReadAllText(Path.Combine(pres, "Input", "GameInputBindings.cs"));
            Assert.IsTrue(gib.Contains("RuntimeInitializeLoadType.SubsystemRegistration"));
            Assert.IsTrue(gib.Contains("IsListening = false;"));
            Assert.IsTrue(gib.Contains("_textFocusFrame = -1;"));
            Assert.IsTrue(gib.Contains("_textFocusCached = false;"));
            Assert.IsTrue(gib.Contains("SceneManager.sceneUnloaded"));
            Assert.IsTrue(gib.Contains("ClearStuckListenIfNoSettings"));
            Assert.IsTrue(gib.Contains("DisplayStyle.None"));
            Assert.IsTrue(gib.Contains("Visibility.Hidden"));
            Assert.IsTrue(gib.Contains("opacity <= 0.01f"));
            Assert.IsTrue(gib.Contains("enabledInHierarchy"));
            Assert.IsTrue(gib.Contains("isReadOnly"));
            Assert.IsTrue(gib.Contains("PickingMode.Ignore"));

            string router = File.ReadAllText(Path.Combine(pres, "DesktopInputRouter.cs"));
            Assert.IsTrue(router.Contains("!GameInputBindings.IsListening && !GameInputBindings.IsTextInputFocused()"));
            Assert.IsTrue(router.Contains("kb.leftArrowKey.isPressed"));
            Assert.IsTrue(router.Contains("kb.rightArrowKey.isPressed"));
            Assert.IsTrue(router.Contains("kb.downArrowKey.isPressed"));
            Assert.IsTrue(router.Contains("kb.upArrowKey.isPressed"));

            string partyKit = File.ReadAllText(Path.Combine(pres, "Party", "PartyUiKit.cs"));
            Assert.IsTrue(partyKit.Contains("ClearOwner("));
            Assert.IsTrue(partyKit.Contains("ResetAll("));
            Assert.IsTrue(partyKit.Contains("SceneManager.sceneUnloaded"));

            string shortcuts = File.ReadAllText(Path.Combine(pres, "UI", "HudShortcutsMenu.cs"));
            Assert.IsTrue(shortcuts.Contains("void OnDisable()"));
            Assert.IsTrue(shortcuts.Contains("_open = false;"));

            string tutorial = File.ReadAllText(Path.Combine(pres, "UI", "GameplayTutorialOverlay.cs"));
            Assert.IsTrue(tutorial.Contains("Flow.IsAwaitingSkipConfirm"));
            Assert.IsTrue(tutorial.Contains("_spotlight?.ClearFocus();"));
        }

        [Test]
        public void HeroAnimationController_SourceContract_SingleOverrideTick_ResetAlive_AndDirectionalBlendSafeNorm()
        {
            string pres = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation");

            string anim = File.ReadAllText(Path.Combine(pres, "HeroAnimationController.cs"));
            Assert.IsTrue(anim.Contains("TickActionOverrideIfNotTickedThisFrame("));
            Assert.IsTrue(anim.Contains("_lastOverrideTickFrame == frame"));
            Assert.IsTrue(anim.Contains("_pendingReturnToIdleAfterOverride"));
            Assert.IsTrue(anim.Contains("SetPlaybackFrozen(false)"));
            Assert.IsTrue(anim.Contains("_actionOverrideTimer > 8.0f"));

            string directional = File.ReadAllText(Path.Combine(pres, "HeroAnimationController.Directional.cs"));
            Assert.IsTrue(directional.Contains("TickActionOverrideIfNotTickedThisFrame(stepDt);"));
            Assert.IsTrue(directional.Contains("clip.length <= 0.05f"));

            string blend = File.ReadAllText(Path.Combine(pres, "HeroAnimationController.DirectionalBlend.cs"));
            Assert.IsTrue(blend.Contains("_loadedClips.TryGetValue(DirStates[i]"));
            Assert.IsTrue(blend.Contains("targetSum <= 1e-5f"));
            Assert.IsTrue(blend.Contains("if (sum <= 1e-5f)"));
            Assert.IsTrue(blend.Contains("_dirW[i] /= sum;"));
        }

        [Test]
        public void NonKharDunSceneControllers_All14_UseUnifiedMovement_PointerBlock_AndLifecycleCleanup()
        {
            string pres = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation");
            var hardcodedMoveJumpRx = new Regex(@"\bkb\.(?:wKey|aKey|sKey|dKey|qKey|cKey)\b");

            Assert.AreEqual(14, NonKharDunControllers.Length);
            for (int i = 0; i < NonKharDunControllers.Length; i++)
            {
                string rel = NonKharDunControllers[i];
                string full = Path.Combine(pres, rel.Replace('/', Path.DirectorySeparatorChar));
                Assert.IsTrue(File.Exists(full), "Missing controller: " + rel);
                string src = File.ReadAllText(full);

                Assert.IsTrue(src.Contains("DesktopInputRouter.GetMoveVector"), rel + " must use DesktopInputRouter.GetMoveVector()");
                Assert.IsTrue(src.Contains("UIInputBlocker.IsWorldPointerBlocked"), rel + " must use UIInputBlocker.IsWorldPointerBlocked");
                Assert.IsTrue(src.Contains("void OnDisable("), rel + " must implement OnDisable()");
                Assert.IsTrue(src.Contains("void OnDestroy("), rel + " must implement OnDestroy()");
                Assert.IsFalse(src.Contains("Physics.CheckCapsule"), rel + " must not use raw Physics.CheckCapsule");
                Assert.IsFalse(hardcodedMoveJumpRx.IsMatch(src), rel + " must not hardcode kb.wKey/aKey/sKey/dKey/qKey/cKey");
            }
        }

        [Test]
        public void FaceMasks_All18_Exist_Are2048x2048_WithNonZeroEyeGreen_AndShaderRetainsKeywords()
        {
            string assets = ResolveGameAssetsRoot();
            Assert.AreEqual(18, All18FaceMaskRelativePaths.Length);

            for (int i = 0; i < All18FaceMaskRelativePaths.Length; i++)
            {
                string rel = All18FaceMaskRelativePaths[i];
                string path = Path.Combine(assets, rel.Replace('/', Path.DirectorySeparatorChar));
                Assert.IsTrue(File.Exists(path), "Missing face mask: " + rel);

                byte[] png = File.ReadAllBytes(path);
                VerifyPng2048AndNonZeroGreenEyeRegion(png, rel, out int width, out int height, out int greenEyePixels, out int maxGreen);
                Assert.AreEqual(2048, width, rel + " width");
                Assert.AreEqual(2048, height, rel + " height");
                Assert.Greater(greenEyePixels, 500, rel + " green eye region pixel count too small");
                Assert.GreaterOrEqual(maxGreen, 200, rel + " max green eye mask value too low");
            }

            string shaderPath = Path.Combine(assets, "Resources", "Shaders", "PD_ModularBodyPBR.shader");
            Assert.IsTrue(File.Exists(shaderPath), "Missing PD_ModularBodyPBR.shader");
            string shader = File.ReadAllText(shaderPath);

            Assert.IsTrue(shader.Contains("nonMetalFace"));
            Assert.IsTrue(shader.Contains("eyeAmbBoost"));
            Assert.IsTrue(shader.Contains("eyeSoftShadow"));
            Assert.IsTrue(shader.Contains("PDBeamClip"));
            Assert.IsTrue(shader.Contains("ApplyModularDiscard"));
            Assert.IsTrue(shader.Contains("_CoveredZones"));
            Assert.IsTrue(shader.Contains("_DiscardMask"));
            Assert.IsTrue(shader.Contains("_HeadClipY"));
        }

        private static void VerifyPng2048AndNonZeroGreenEyeRegion(
            byte[] png, string label, out int width, out int height, out int greenEyePixels, out int maxGreen)
        {
            Assert.Greater(png.Length, 33, label + " PNG too short");
            Assert.AreEqual(0x89, png[0], label + " PNG signature");
            Assert.AreEqual((byte)'P', png[1], label + " PNG signature");
            Assert.AreEqual((byte)'N', png[2], label + " PNG signature");
            Assert.AreEqual((byte)'G', png[3], label + " PNG signature");

            width = 0;
            height = 0;
            int bitDepth = 0;
            int colorType = 0;
            int interlace = 0;

            using (var idat = new MemoryStream())
            {
                int pos = 8;
                while (pos + 12 <= png.Length)
                {
                    int len = ReadBigEndianInt32(png, pos);
                    string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
                    int dataOffset = pos + 8;
                    Assert.LessOrEqual(dataOffset + len + 4, png.Length, label + " truncated chunk " + type);

                    if (type == "IHDR")
                    {
                        width = ReadBigEndianInt32(png, dataOffset);
                        height = ReadBigEndianInt32(png, dataOffset + 4);
                        bitDepth = png[dataOffset + 8];
                        colorType = png[dataOffset + 9];
                        interlace = png[dataOffset + 12];
                    }
                    else if (type == "IDAT")
                    {
                        idat.Write(png, dataOffset, len);
                    }
                    else if (type == "IEND")
                    {
                        break;
                    }

                    pos = dataOffset + len + 4;
                }

                Assert.AreEqual(8, bitDepth, label + " expected 8-bit PNG");
                Assert.AreEqual(0, interlace, label + " expected non-interlaced PNG");
                Assert.IsTrue(colorType == 2 || colorType == 6, label + " expected RGB or RGBA PNG");

                int bpp = colorType == 6 ? 4 : 3;
                int stride = width * bpp;
                byte[] zlib = idat.ToArray();
                Assert.Greater(zlib.Length, 6, label + " missing IDAT payload");

                byte[] prev = new byte[stride];
                byte[] cur = new byte[stride];
                greenEyePixels = 0;
                maxGreen = 0;

                using (var deflateSrc = new MemoryStream(zlib, 2, zlib.Length - 2))
                using (var deflate = new DeflateStream(deflateSrc, CompressionMode.Decompress))
                {
                    for (int y = 0; y < height; y++)
                    {
                        int filter = deflate.ReadByte();
                        Assert.GreaterOrEqual(filter, 0, label + " unexpected EOF reading filter byte");
                        ReadExact(deflate, cur, stride);

                        for (int x = 0; x < stride; x++)
                        {
                            int raw = cur[x];
                            int a = x >= bpp ? cur[x - bpp] : 0;
                            int b = prev[x];
                            int c = x >= bpp ? prev[x - bpp] : 0;
                            int recon;
                            switch (filter)
                            {
                                case 0: recon = raw; break;
                                case 1: recon = raw + a; break;
                                case 2: recon = raw + b; break;
                                case 3: recon = raw + ((a + b) >> 1); break;
                                case 4: recon = raw + PaethPredictor(a, b, c); break;
                                default:
                                    Assert.Fail(label + " unsupported PNG filter " + filter);
                                    return;
                            }
                            cur[x] = (byte)(recon & 0xFF);
                        }

                        for (int px = 1; px < stride; px += bpp)
                        {
                            int g = cur[px];
                            if (g > 16) greenEyePixels++;
                            if (g > maxGreen) maxGreen = g;
                        }

                        var tmp = prev;
                        prev = cur;
                        cur = tmp;
                    }
                }
            }
        }

        private static int ReadBigEndianInt32(byte[] buf, int offset) =>
            (buf[offset] << 24) | (buf[offset + 1] << 16) | (buf[offset + 2] << 8) | buf[offset + 3];

        private static void ReadExact(Stream s, byte[] buf, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = s.Read(buf, read, count - read);
                Assert.Greater(n, 0, "Unexpected EOF decompressing PNG IDAT");
                read += n;
            }
        }

        private static int PaethPredictor(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return a;
            if (pb <= pc) return b;
            return c;
        }

        [Test]
        public void BiomeColliderSanitizer_PreventsDoubleScaleBlowup_AndGuardsSpawnClearance()
        {
            // Dimensoes normais com shrinkXZ = 0.82f.
            Vector3 normal = KharDunPhase1BiomeEnvironmentBuilder.ComputeSanitizedWorldBoxSize(
                new Vector3(10f, 4f, 8f), 0.82f);
            Assert.AreEqual(8.2f, normal.x, 1e-3f);
            Assert.AreEqual(4.0f, normal.y, 1e-3f);
            Assert.AreEqual(6.56f, normal.z, 1e-3f);

            // Blowup simulado de dupla escala (S^2): todos os eixos ficam limitados ao teto de 60m.
            float maxExtent = KharDunPhase1BiomeEnvironmentBuilder.MaxSanitizedColliderExtentMeters;
            Assert.AreEqual(60f, maxExtent, 1e-3f);
            Vector3 blowup = KharDunPhase1BiomeEnvironmentBuilder.ComputeSanitizedWorldBoxSize(
                new Vector3(7900f, 2500f, 2300f), 0.82f);
            Assert.IsTrue(!float.IsNaN(blowup.x) && !float.IsInfinity(blowup.x) && blowup.x <= maxExtent);
            Assert.IsTrue(!float.IsNaN(blowup.y) && !float.IsInfinity(blowup.y) && blowup.y <= maxExtent);
            Assert.IsTrue(!float.IsNaN(blowup.z) && !float.IsInfinity(blowup.z) && blowup.z <= maxExtent);

            // Entradas invalidas (NaN, Infinity, negativo): retorna eixos finitos >= 0.25f.
            Vector3 invalidA = KharDunPhase1BiomeEnvironmentBuilder.ComputeSanitizedWorldBoxSize(
                new Vector3(float.NaN, float.PositiveInfinity, -5f), 0.82f);
            Assert.IsTrue(!float.IsNaN(invalidA.x) && !float.IsInfinity(invalidA.x) && invalidA.x >= 0.25f);
            Assert.IsTrue(!float.IsNaN(invalidA.y) && !float.IsInfinity(invalidA.y) && invalidA.y >= 0.25f);
            Assert.IsTrue(!float.IsNaN(invalidA.z) && !float.IsInfinity(invalidA.z) && invalidA.z >= 0.25f);

            Vector3 invalidB = KharDunPhase1BiomeEnvironmentBuilder.ComputeSanitizedWorldBoxSize(
                new Vector3(float.NegativeInfinity, -1f, float.NaN), float.NaN);
            Assert.IsTrue(!float.IsNaN(invalidB.x) && !float.IsInfinity(invalidB.x) && invalidB.x >= 0.25f);
            Assert.IsTrue(!float.IsNaN(invalidB.y) && !float.IsInfinity(invalidB.y) && invalidB.y >= 0.25f);
            Assert.IsTrue(!float.IsNaN(invalidB.z) && !float.IsInfinity(invalidB.z) && invalidB.z >= 0.25f);

            // Spawn clearance: bloqueia sobreposicao direta, permite caixa distante e laje abaixo do pe.
            Vector3 spawn = new Vector3(36.8f, 0.45f, 72.0f);
            Assert.IsTrue(KharDunPhase1BiomeEnvironmentBuilder.IsColliderOverlappingSpawnClearance(
                new Bounds(new Vector3(36.8f, 1.0f, 72.0f), new Vector3(2f, 2f, 2f)), spawn));
            Assert.IsFalse(KharDunPhase1BiomeEnvironmentBuilder.IsColliderOverlappingSpawnClearance(
                new Bounds(new Vector3(50.0f, 1.0f, 72.0f), new Vector3(2f, 2f, 2f)), spawn));
            Assert.IsFalse(KharDunPhase1BiomeEnvironmentBuilder.IsColliderOverlappingSpawnClearance(
                new Bounds(new Vector3(36.8f, -0.3f, 72.0f), new Vector3(2f, 1.0f, 2f)), spawn));
        }

        [Test]
        public void Phase1BiomeColliders_NeverParentWithLocalScaleOneUnderScaledProp_AndBuildBeforeHeroSpawn()
        {
            string pres = Path.Combine(ResolveGameAssetsRoot(), "Scripts", "Presentation");

            // KharDunPhase1BiomeEnvironmentBuilder: zero-shear 1:1 em Biome_PhysicalColliders + ColliderVisualRootLink.
            string builderSrc = File.ReadAllText(Path.Combine(pres, "Environment", "KharDunPhase1BiomeEnvironmentBuilder.cs"));
            Assert.IsTrue(builderSrc.Contains("Biome_PhysicalColliders"));
            Assert.IsTrue(builderSrc.Contains("ColliderVisualRootLink"));
            Assert.IsFalse(builderSrc.Contains("child.transform.SetParent(go.transform"),
                "Colliders do bioma nao podem ser parenteados sob prop escalado.");

            string[] colliderMethods =
            {
                "AddYawAlignedBoxCollider",
                "AddOpenArchJambColliders",
                "AddTrunkOrPoleCollider",
                "AddCrystalCapsuleCollider"
            };
            for (int i = 0; i < colliderMethods.Length; i++)
            {
                string methodName = colliderMethods[i];
                string body = ExtractMethodBody(builderSrc, "private static bool " + methodName + "(");
                Assert.IsTrue(body.Contains("SetParent(collidersRoot, false)"),
                    methodName + " deve usar SetParent(collidersRoot, false).");
                Assert.IsFalse(body.Contains("child.transform.SetParent(go.transform"),
                    methodName + " nao pode usar child.transform.SetParent(go.transform.");
            }

            // KharDunSceneRuntimeController: builder roda antes de FindSceneActors().
            string runtimeSrc = File.ReadAllText(Path.Combine(pres, "KharDunSceneRuntimeController.cs"));
            int buildIdx = runtimeSrc.IndexOf("KharDunPhase1BiomeEnvironmentBuilder.EnsureBuiltForCurrentScene(_gridA)", StringComparison.Ordinal);
            int findActorsIdx = runtimeSrc.IndexOf("FindSceneActors();", StringComparison.Ordinal);
            Assert.GreaterOrEqual(buildIdx, 0, "EnsureBuiltForCurrentScene(_gridA) nao encontrado.");
            Assert.GreaterOrEqual(findActorsIdx, 0, "FindSceneActors(); nao encontrado.");
            Assert.Less(buildIdx, findActorsIdx,
                "KharDunPhase1BiomeEnvironmentBuilder.EnsureBuiltForCurrentScene(_gridA) deve rodar antes de FindSceneActors().");

            // SolidWorldPropColliders: skip do builder + sculptedsoil como Ground.
            string solidSrc = File.ReadAllText(Path.Combine(pres, "SolidWorldPropColliders.cs"));
            Match skipMatch = Regex.Match(solidSrc, @"SkipNameTokens\s*=\s*\{(?<body>[^}]*)\}");
            Assert.IsTrue(skipMatch.Success, "SkipNameTokens nao encontrado.");
            Assert.IsTrue(skipMatch.Groups["body"].Value.Contains("\"KharDun_Phase1_BiomeEnvironments\""),
                "SkipNameTokens deve incluir KharDun_Phase1_BiomeEnvironments.");

            Match groundMatch = Regex.Match(solidSrc, @"StrongGroundTokens\s*=\s*\{(?<body>[^}]*)\}");
            Assert.IsTrue(groundMatch.Success, "StrongGroundTokens nao encontrado.");
            Assert.IsTrue(groundMatch.Groups["body"].Value.Contains("\"sculptedsoil\""),
                "StrongGroundTokens deve incluir sculptedsoil.");

            Assert.AreEqual(
                SolidWorldPropColliders.PropCollisionCategory.Ground,
                SolidWorldPropColliders.CategoryFor("KharDun_Phase1_SculptedSoil_Ground_00", new Vector3(30f, 5f, 30f)));

            // CameraCollisionRules: ResolveVisualRoot respeita ColliderVisualRootLink.
            string camSrc = File.ReadAllText(Path.Combine(pres, "CameraCollisionRules.cs"));
            string resolveBody = ExtractMethodBody(camSrc, "private static Transform ResolveVisualRoot(");
            Assert.IsTrue(resolveBody.Contains("ColliderVisualRootLink"),
                "ResolveVisualRoot deve consultar ColliderVisualRootLink.");

            // CharacterCollisionSweep: OverlapCapacity >= 64 e diagnostico FindFirstBlockingColliderAt.
            string sweepSrc = File.ReadAllText(Path.Combine(pres, "CharacterCollisionSweep.cs"));
            Match capMatch = Regex.Match(sweepSrc, @"OverlapCapacity\s*=\s*(\d+)");
            Assert.IsTrue(capMatch.Success, "OverlapCapacity nao encontrado.");
            Assert.GreaterOrEqual(int.Parse(capMatch.Groups[1].Value), 64,
                "OverlapCapacity deve ser >= 64.");
            Assert.IsTrue(sweepSrc.Contains("FindFirstBlockingColliderAt"));
        }

        private static string ExtractMethodBody(string src, string signaturePrefix)
        {
            int start = src.IndexOf(signaturePrefix, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "Assinatura nao encontrada: " + signaturePrefix);
            int openBrace = src.IndexOf('{', start);
            Assert.GreaterOrEqual(openBrace, 0, "Chave de abertura nao encontrada para: " + signaturePrefix);
            int depth = 0;
            for (int i = openBrace; i < src.Length; i++)
            {
                if (src[i] == '{') depth++;
                else if (src[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return src.Substring(openBrace, i - openBrace + 1);
                }
            }
            Assert.Fail("Chave de fechamento nao encontrada para: " + signaturePrefix);
            return string.Empty;
        }
    }
}
